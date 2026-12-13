using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed class GlassCapri : IDisposable
    {
        private struct Slice { internal float Y, H, Shift; }

        private const int Signal = 300;
        private const int Idle = 0, Speaking = 1, Thinking = 2;
        private static readonly string[] poseNames = { "idle", "speaking", "thinking" };
        private static readonly Slice[,] slices = MakeSlices();
        private static readonly Color cardRed = Color.FromArgb(240, 96, 90), callRed = Color.FromArgb(255, 95, 88);
        private static readonly Color green = Color.FromArgb(5, 248, 103), rose = Color.FromArgb(248, 14, 64);
        private static readonly GlassGradient holoLines = GlassGradient.Stripes(180, Color.FromArgb(22, Color.White), 1, 3);
        private static readonly GlassGradient cardLines = GlassGradient.Stripes(0, Color.FromArgb(51, 20, 8, 12), 1, 3);
        private static readonly GlassGradient callLines = GlassGradient.Stripes(0, Color.FromArgb(64, 10, 7, 9), 1, 3);
        private static readonly GlassGradient sweep = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(0, green)), new GlassStop(1, Color.FromArgb(26, green)));
        private static readonly GlassGradient shade = GlassGradient.Linear(0, new GlassStop(0, Color.FromArgb(242, 10, 7, 9)), new GlassStop(1, Color.FromArgb(0, 10, 7, 9)));
        private static readonly GlassPath cardClip = GlassPath.CutBottomRight(new RectangleF(0, 0, 100, 110), 10);
        private static readonly GlassPath cardRim = GlassPath.RimBottomRight(new RectangleF(0, 0, 100, 110), 10, 1);
        private static readonly GlassPath cardLight = GlassPath.RimBottomRight(new RectangleF(0, 0, 100, 110), 10, 2.5f);
        private static readonly GlassFont tag = new GlassFont(GlassFace.Title, 700, 10, .18f, 12, true);
        private static readonly GlassFont cardTitle = new GlassFont(GlassFace.Rajdhani, 700, 9.5f, .02f, 12, true);
        private static readonly GlassFont sub = new GlassFont(GlassFace.Rajdhani, 600, 11, .18f, 12.1f, true);
        private static readonly GlassFont title = new GlassFont(GlassFace.Title, 700, 24, 0, 24, true);
        private static readonly GlassFont status = new GlassFont(GlassFace.Rajdhani, 700, 11, .18f, 11, true);
        private static readonly GlassFont clock = new GlassFont(GlassFace.Mono, 400, 14, 0, 15, false);

        private sealed class Plate
        {
            internal readonly GlassImage[] Face = new GlassImage[3];
            internal float Width, Height;
            internal RectangleF ImageBox;
        }

        private readonly GlassAnim anim = new GlassAnim();
        private readonly Plate[] plates = new Plate[2];
        private Task loading;
        private volatile bool ready;
        private bool over, disposed, seenLive;
        private double clicked = double.NegativeInfinity, paintNow;
        private int clickVersion;

        internal Func<HoloCallView> Live = delegate { return null; };
        internal Func<bool> Visible = delegate { return true; };
        internal Action Loaded = delegate { };
        internal string CallStatus;
        internal bool CallStatusLive;
        internal TimeSpan? CallClock;

        internal GlassCapri()
        {
            anim.Value("rim", 0, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, 0);
        }

        internal bool Ready { get { return ready; } }

        private static Slice[,] MakeSlices()
        {
            Slice[,] result = new Slice[6, 4];
            for (int step = 0; step < 6; step++)
            {
                Random seed = new Random(1703 + step);
                for (int i = 0; i < 3; i++)
                    result[step, i] = new Slice { Y = (float)seed.NextDouble() * .9f, H = 3 + (float)seed.NextDouble() * 12, Shift = ((float)seed.NextDouble() * 2 - 1) * 12 };
                result[step, 3] = new Slice { Y = (float)seed.NextDouble(), Shift = seed.Next(2) };
            }
            return result;
        }

        private void Load()
        {
            if (loading != null) return;
            loading = Task.Run(delegate
            {
                Plate card = new Plate { Width = 100, Height = 110 }, call = new Plate { Width = 438, Height = 220 };
                for (int pose = 0; pose < poseNames.Length; pose++)
                {
                    using (Stream stream = typeof(GlassCapri).Assembly.GetManifestResourceStream("Capri.Holocall." + poseNames[pose] + ".png"))
                    {
                        if (stream == null) continue;
                        using (SKBitmap art = SKBitmap.Decode(stream))
                        {
                            if (art == null) continue;
                            Cut(art, card, pose, .42f);
                            Cut(art, call, pose, .38f);
                        }
                    }
                }
                for (int pose = 1; pose < poseNames.Length; pose++)
                {
                    if (card.Face[pose] == null) card.Face[pose] = card.Face[Idle];
                    if (call.Face[pose] == null) call.Face[pose] = call.Face[Idle];
                }
                if (card.Face[Idle] == null || call.Face[Idle] == null || disposed) return;
                plates[(int)GlassCapriCrop.Card] = card;
                plates[(int)GlassCapriCrop.Portrait] = call;
                ready = true;
                Avalonia.Threading.Dispatcher.UIThread.Post(delegate { Loaded(); });
            });
        }

        private static void Cut(SKBitmap art, Plate plate, int pose, float focusY)
        {
            float w = art.Width, h = art.Height;
            RectangleF face = new RectangleF(w * 300 / 1920, h * 210 / 1080, w / 3, h * 512 / 1080);
            float scale = Math.Max(plate.Width / face.Width, plate.Height / face.Height);
            float cw = face.Width * scale, ch = face.Height * scale;
            float cx = (plate.Width - cw) * .5f, cy = (plate.Height - ch) * focusY;
            float dx = cx - face.X * scale, dy = cy - face.Y * scale;
            int left = Math.Max(0, (int)Math.Floor((-16 - dx) / scale)), top = Math.Max(0, (int)Math.Floor((-16 - dy) / scale));
            int right = Math.Min(art.Width, (int)Math.Ceiling((plate.Width + 16 - dx) / scale)), bottom = Math.Min(art.Height, (int)Math.Ceiling((plate.Height + 16 - dy) / scale));
            if (right <= left || bottom <= top) return;
            SKBitmap piece = new SKBitmap(right - left, bottom - top, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (SKCanvas canvas = new SKCanvas(piece))
                canvas.DrawBitmap(art, new SKRect(left, top, right, bottom), new SKRect(0, 0, piece.Width, piece.Height));
            plate.Face[pose] = new GlassImage(new GlassBitmap(piece));
            plate.ImageBox = new RectangleF(left * scale + dx, top * scale + dy, (right - left) * scale, (bottom - top) * scale);
        }

        internal bool Hover(PointF point, RectangleF box, double now)
        {
            bool hit = box.Width > 0 && box.Height > 0 && box.Contains(point);
            if (over != hit)
            {
                over = hit;
                anim.Value("rim", hit ? 1 : 0, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, now);
            }
            return hit;
        }

        internal void Click(double now)
        {
            if (GlassMotion.Effective == GlassMotionMode.Off || disposed) return;
            clicked = now;
            clickVersion = GlassMotion.OffVersion;
        }

        private double ClickAge(double now)
        {
            return clickVersion == GlassMotion.OffVersion && now >= clicked ? now - clicked : double.PositiveInfinity;
        }

        private bool Shown() { return !disposed && Visible(); }

        internal bool Moving(double now)
        {
            if (!Shown() || GlassMotion.Effective == GlassMotionMode.Off) return false;
            if (!ready) return loading != null && !loading.IsCompleted;
            return anim.Moving(now) || (GlassMotion.Effective == GlassMotionMode.Full && ClickAge(now) < Signal + GlassMoves.PunchMs + GlassMoves.BounceMs);
        }

        internal float AmbientFps(double now)
        {
            if (!Shown() || !ready) return 0;
            HoloCallView view = Live();
            if (view != null && view.Speaking) return 15;
            return GlassMotion.Effective == GlassMotionMode.Full ? 10 : 0;
        }

        private static float Punch(double age)
        {
            if (age >= GlassMoves.PunchMs + GlassMoves.BounceMs) return 1;
            if (age <= GlassMoves.PunchMs) return 1 + (GlassMoves.TilePunch - 1) * GlassEase.Out.At((float)(age / GlassMoves.PunchMs));
            return GlassMoves.TilePunch + (1 - GlassMoves.TilePunch) * GlassEase.Back.At((float)((age - GlassMoves.PunchMs) / GlassMoves.BounceMs));
        }

        private static float Breath(double now)
        {
            double ms = now % 4000;
            if (ms < 320) return 0;
            double phase = ms < 1850 ? (ms - 320) / 1530 : (4000 - ms) / 2150;
            return .012f * (float)(.5 - .5 * Math.Cos(Math.PI * phase));
        }

        private static int PoseOf(HoloCallView view, double now)
        {
            if (view == null) return Idle;
            if (view.Speaking) return HoloCallView.Flap(now / 1000) ? Speaking : Idle;
            return view.Thinking ? Thinking : Idle;
        }

        internal static void CardTag(GlassCanvas g, string name, string award)
        {
            Color ink = Color.FromArgb(30, 12, 16);
            g.Fill(new RectangleF(0, 92, 100, 18), cardRed);
            if (string.IsNullOrEmpty(award))
                g.Text(name, tag, ink, new RectangleF(8, 95, 84, 12), GlassAlign.Left, 1, true);
            else
            {
                float width = (float)Math.Ceiling(g.Measure(award, cardTitle, 100, 1).Width) + 1;
                float nameWidth = Math.Min(81 - width, (float)Math.Ceiling(g.Measure(name, cardTitle, 100, 1).Width) + 1);
                g.Text(name, cardTitle, ink, new RectangleF(7, 95, nameWidth, 12), GlassAlign.Left, 1, true);
                g.Text(award, cardTitle, ink, new RectangleF(12 + nameWidth, 95, width, 12), GlassAlign.Left, 1, false);
            }
        }

        internal void Draw(GlassCanvas g, RectangleF box, GlassCapriCrop crop, HoloView view, double now, string award = null)
        {
            Load();
            paintNow = now;
            Plate plate = ready ? plates[(int)crop] : null;
            bool card = crop == GlassCapriCrop.Card;
            float w = card ? 100 : 438, h = card ? 110 : 220;
            RectangleF all = new RectangleF(0, 0, w, h);
            GlassMotionMode mode = GlassMotion.Effective;
            bool full = mode == GlassMotionMode.Full, off = mode == GlassMotionMode.Off;
            double age = off ? double.PositiveInfinity : ClickAge(now);
            HoloCallView live = Live();
            float rim = off ? 0 : anim.Value("rim", over ? 1 : 0, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, now);
            float punch = full ? Punch(age) : 1;
            int glitch = full && age < Signal ? (int)(age / 50) : -1;
            float breath = full ? Breath(now) : 0;
            bool calling = CallStatus != null ? CallStatusLive : live != null;
            float sweepAt = full && calling ? (float)((now * .038) % (h + 60)) - 30 : -30;
            g.Save();
            g.Translate(box.X, box.Y);
            g.ScaleAt(box.Width / w, box.Height / h, 0, 0);
            if (punch != 1) g.ScaleAt(punch, punch, w / 2, h / 2);
            if (card) g.PushClip(cardClip); else g.PushClip(all);
            g.Fill(all, Color.FromArgb(10, 10, 16));
            if (plate != null)
            {
                GlassImage face = plate.Face[PoseOf(live, now)];
                g.Save();
                if (breath != 0) g.ScaleAt(1, 1 + breath, w / 2, h);
                g.Image(face, plate.ImageBox, 1);
                if (glitch >= 0 && glitch < 6) Glitch(g, plate, face, glitch);
                g.Restore();
            }
            g.Fill(all, holoLines, all);
            if (sweepAt > -30 && sweepAt < h)
            {
                RectangleF band = new RectangleF(0, sweepAt, w, 30);
                g.Fill(band, sweep, band);
            }
            g.Fill(all, card ? cardLines : callLines, all);
            if (card)
            {
                CardTag(g, "CAPRI", award);
                g.Fill(cardRim, cardRed);
            }
            else Portrait(g, all, live);
            if (rim > 0)
            {
                Color light = Color.FromArgb((int)(201 * rim), GlassMoves.Cyan), edge = Color.FromArgb((int)(32 * rim), GlassMoves.Cyan);
                if (card) { g.Fill(cardLight, edge); g.Fill(cardRim, light); }
                else { g.Inset(all, edge, 2.5f); g.Inset(all, light, 1); }
            }
            g.Pop();
            g.Restore();
        }

        private void Glitch(GlassCanvas g, Plate plate, GlassImage face, int step)
        {
            float size = Math.Min(1, plate.Width / 352);
            for (int i = 0; i < 3; i++)
            {
                Slice cut = slices[step, i];
                RectangleF band = new RectangleF(0, cut.Y * plate.Height, plate.Width, cut.H * size);
                g.PushClip(band);
                RectangleF at = plate.ImageBox;
                at.X += cut.Shift * size;
                g.Image(face, at, 1);
                g.Fill(band, Color.FromArgb(60, i == 1 ? rose : green));
                g.Pop();
            }
            Slice line = slices[step, 3];
            g.Fill(new RectangleF(0, line.Y * plate.Height, plate.Width, 1), Color.FromArgb(150, line.Shift == 0 ? green : rose));
        }

        private static string Status(HoloCallView view)
        {
            if (view == null) return "IDLE";
            return HoloCallView.StatusOf(view);
        }

        private void Portrait(GlassCanvas g, RectangleF all, HoloCallView view)
        {
            g.Inset(all, callRed, 1);
            for (int i = 0; i < 4; i++)
            {
                bool right = (i & 1) != 0, bottom = (i & 2) != 0;
                g.Fill(new RectangleF(right ? 414 : 8, bottom ? 210 : 8, 16, 2), callRed);
                g.Fill(new RectangleF(right ? 428 : 8, bottom ? 196 : 8, 2, 16), callRed);
            }
            RectangleF strip = new RectangleF(1, 116.9f, 436, 102.1f);
            g.Fill(strip, shade, strip);
            g.Text("HOLOCALL", sub, Color.FromArgb(232, 66, 63), 17, 146.9f);
            g.Text("CAPRI", title, callRed, new RectangleF(17, 164, 342, 24), GlassAlign.Left, 1, true);
            bool liveNow = CallStatus != null ? CallStatusLive : view != null;
            string said = CallStatus ?? Status(view);
            Color saidInk = liveNow ? GlassMoves.Cyan : Color.FromArgb(255, 93, 102);
            if (liveNow && !seenLive) anim.Play("glitch", paintNow);
            seenLive = liveNow;
            float gt = liveNow ? anim.Run("glitch", 0, GlassMoves.GlitchMs, paintNow) : -1;
            if (gt >= 0 && gt < 1 && GlassMotion.Effective == GlassMotionMode.Full)
            {
                GlassPose shake = GlassMoves.Glitch(gt);
                g.PushOpacity(shake.Opacity);
                if (shake.SplitX != 0)
                {
                    g.Text(said, status, GlassMoves.GlitchPink, 17 + shake.X + shake.SplitX, 194);
                    g.Text(said, status, GlassMoves.Cyan, 17 + shake.X - shake.SplitX, 194);
                }
                g.Text(said, status, saidInk, 17 + shake.X, 194);
                g.Pop();
            }
            else if (gt >= 0 && gt < 1 && GlassMotion.Effective == GlassMotionMode.Reduced)
            {
                g.PushOpacity(GlassMoves.FadeIn(gt));
                g.Text(said, status, saidInk, 17, 194);
                g.Pop();
            }
            else g.Text(said, status, saidInk, 17, 194);
            TimeSpan? length = CallClock ?? (view == null ? (TimeSpan?)null : view.Elapsed);
            string text = length.HasValue ? ((int)Math.Max(0, length.Value.TotalMinutes)).ToString("D2") + ":" + Math.Max(0, length.Value.Seconds).ToString("D2") : "--:--";
            g.Text(text, clock, Color.FromArgb(244, 214, 70), new RectangleF(309, 190, 112, 15), GlassAlign.Right, 1, false);
        }

        public void Dispose()
        {
            disposed = true;
            foreach (Plate plate in plates)
            {
                if (plate == null) continue;
                for (int i = 0; i < plate.Face.Length; i++)
                {
                    if (plate.Face[i] == null) continue;
                    if (i == 0 || plate.Face[i] != plate.Face[0]) plate.Face[i].Dispose();
                    plate.Face[i] = null;
                }
            }
        }

        internal static void ArtChecks(List<string> checks)
        {
            foreach (string pose in poseNames)
                using (Stream stream = typeof(GlassCapri).Assembly.GetManifestResourceStream("Capri.Holocall." + pose + ".png"))
                    if (stream == null) throw new Exception("Her Holocall picture " + pose + " isn't in this build.");
            checks.Add("PASS her Holocall pictures are in the Mac and Linux build, so her portrait shows in her Mainframe and calls");
        }
    }
}
