using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal enum GlassCapriCrop { Card, Portrait }

    internal sealed class GlassCapri : IDisposable
    {
        private struct GlassCapriFrame
        {
            internal HoloPose Pose;
            internal PointF Gaze, RightGaze;
            internal float Breath, Lean, Punch, Rim, Blink, Sweep;
            internal int Glitch;
        }

        private struct GlassCapriSlice { internal float Y, H, Shift; }

        private const int Down = 140, Up = 110, Signal = 300, Wave = 1200;
        private static readonly GlassCapriSlice[,] slices = MakeSlices();
        private static readonly Color cardRed = Color.FromArgb(240, 96, 90), callRed = Color.FromArgb(255, 95, 88);
        private static readonly GlassGradient holoLines = GlassGradient.Stripes(180, Color.FromArgb(22, Color.White), 1, 3);
        private static readonly GlassGradient cardLines = GlassGradient.Stripes(0, Color.FromArgb(51, 20, 8, 12), 1, 3);
        private static readonly GlassGradient callLines = GlassGradient.Stripes(0, Color.FromArgb(64, 10, 7, 9), 1, 3);
        private static readonly GlassGradient sweep = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(0, HoloInk.Green)), new GlassStop(1, Color.FromArgb(26, HoloInk.Green)));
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
        private static readonly HoloView idleView = new HoloView();
        private readonly GlassAnim anim = new GlassAnim();
        private int seenCall = -1;
        private double paintNow;
        private Random random = new Random();
        private readonly GlassCapriPlate[] plates = new GlassCapriPlate[2], spares = new GlassCapriPlate[2];
        private readonly Func<int> wearVersion;
        private HoloArt art;
        private GlassCapriEye[] eyes, speakingEyes;
        private readonly bool[] aligned = new bool[8];
        private Rectangle face;
        private Bitmap hand;
        private Form window;
        private Rectangle desktopBox;
        private bool onDesktop;
        private int worn;
        private string name = "CAPRI", clockText;
        private long clockSecond = -1;
        private bool still, visible, over, hasPoint, hasEyes, talks, disposed;
        private double clicked = double.NegativeInfinity, blinkAt = double.NegativeInfinity, nextBlink = double.NaN, gazeAt = double.NaN;
        private int clickVersion;
        private bool secondBlink, live;
        private PointF pointer, gaze, rightGaze, gazeTarget, rightGazeTarget;
        private double liveFrom = double.NaN, liveEnded, lookAt = double.NaN;
        private float gazeError;
        private readonly List<GlassCapriLook> looks = new List<GlassCapriLook>();
        internal static Func<Point> Pointer = delegate { return Cursor.Position; };
        private const double BreathMs = 4000;
        private const float SweepSpeed = .038f, SettledPixels = .25f, WakePixels = .5f;

        private struct GlassCapriLook
        {
            internal PointF Origin, Left, Right;
            internal RectangleF Box;
            internal float Scale, Reach;
        }

        internal GlassCapri(HoloArt art = null, Form window = null, Func<int> wearVersion = null)
        {
            this.art = art;
            this.window = window;
            this.wearVersion = wearVersion;
            anim.Value("rim", 0, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, 0);
        }

        private static GlassCapriSlice[,] MakeSlices()
        {
            GlassCapriSlice[,] result = new GlassCapriSlice[6, 4];
            for (int step = 0; step < 6; step++)
            {
                Random seed = new Random(1703 + step);
                for (int i = 0; i < 3; i++)
                    result[step, i] = new GlassCapriSlice { Y = (float)seed.NextDouble() * .9f, H = 3 + (float)seed.NextDouble() * 12, Shift = ((float)seed.NextDouble() * 2 - 1) * 12 };
                result[step, 3] = new GlassCapriSlice { Y = (float)seed.NextDouble(), Shift = seed.Next(2) };
            }
            return result;
        }

        private void Load()
        {
            int version = wearVersion == null ? 0 : wearVersion();
            if (eyes != null)
            {
                if (version == worn) return;
                ClearArt();
                nextBlink = gazeAt = double.NaN; clicked = blinkAt = double.NegativeInfinity;
                gaze = rightGaze = PointF.Empty; secondBlink = false;
            }
            worn = version;
            if (art == null) art = HoloArt.Worn();
            Bitmap idle = art.Pose(HoloPose.Idle), speaking = art.Pose(HoloPose.Speaking);
            still = idle == speaking;
            face = still ? new Rectangle((idle.Width - idle.Height) / 2, 0, idle.Height, idle.Height) :
                new Rectangle(idle.Width * 300 / 1920, idle.Height * 210 / 1080, Math.Max(1, idle.Width / 3), Math.Max(1, idle.Height * 512 / 1080));
            face = Rectangle.Intersect(new Rectangle(Point.Empty, idle.Size), face);
            eyes = GlassCapriEye.Find(idle, face, !still);
            speakingEyes = still ? new GlassCapriEye[0] : GlassCapriEye.Find(speaking, face, true);
            for (int i = 0; i < aligned.Length; i++)
            {
                HoloPose which = (HoloPose)i;
                Bitmap pose = art.Pose(which);
                bool voiced = !still && SpeakingPose(which);
                GlassCapriEye[] pair = voiced ? speakingEyes : eyes;
                Bitmap source = voiced ? speaking : idle;
                aligned[i] = pair.Length == 2 && pair[0].Matches(pose, source) && pair[1].Matches(pose, source);
            }
            if (!still) hand = GlassCapriPlate.Hand(art);
            name = still ? HoloInk.SubtitleLead.TrimEnd(':') : "CAPRI";
        }

        internal static bool SpeakingPose(HoloPose pose) { return pose == HoloPose.Speaking || pose == HoloPose.SpeakingHand; }

        private GlassCapriPlate Plate(GlassCapriCrop crop, RectangleF box, float scale)
        {
            Load();
            Size pixels = new Size(Math.Max(1, (int)Math.Ceiling(box.Width * scale)), Math.Max(1, (int)Math.Ceiling(box.Height * scale)));
            int i = (int)crop;
            if (plates[i] != null && plates[i].Pixels == pixels) return plates[i];
            if (spares[i] != null && spares[i].Pixels == pixels)
            {
                GlassCapriPlate last = plates[i];
                plates[i] = spares[i];
                spares[i] = last;
                return plates[i];
            }
            if (art == null) art = HoloArt.Worn();
            GlassCapriPlate next = new GlassCapriPlate(art, face, eyes, speakingEyes, aligned, hand, crop, pixels);
            if (spares[i] != null) spares[i].Dispose();
            spares[i] = plates[i];
            plates[i] = next;
            return next;
        }

        private bool Shown()
        {
            return visible && !disposed && (window == null || (!window.IsDisposed && window.Visible && window.WindowState != FormWindowState.Minimized));
        }

        private void Hide()
        {
            visible = over = hasPoint = hasEyes = talks = secondBlink = live = false;
            desktopBox = Rectangle.Empty;
            gaze = rightGaze = gazeTarget = rightGazeTarget = PointF.Empty; gazeAt = nextBlink = liveFrom = lookAt = double.NaN;
            clicked = blinkAt = double.NegativeInfinity;
            gazeError = 0;
            looks.Clear();
        }

        internal void Release()
        {
            if (art != null) { art.Dispose(); art = null; }
            Hide();
        }

        internal void ReleaseAll()
        {
            ClearArt();
            Hide();
        }

        internal double BlinkedAt { get { return blinkAt; } }

        internal bool HoldsArt { get { return art != null; } }

        internal void HoldArt()
        {
            Load();
            if (art == null) art = HoloArt.Worn();
        }

        internal bool Talks { get { return talks; } }

        internal bool WouldTalk(HoloView view)
        {
            return !still && view.Speaking && (!view.Expression.HasValue || view.Expression.Value == HoloPose.Hand);
        }

        internal void HoldBlinks(double until)
        {
            nextBlink = until;
            blinkAt = double.NegativeInfinity;
            secondBlink = false;
        }

        internal bool Hover(PointF scenePoint, RectangleF box, double now)
        {
            pointer = scenePoint; hasPoint = true;
            bool hit = box.Width > 0 && box.Height > 0 && box.Contains(scenePoint);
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
            clicked = now; clickVersion = GlassMotion.OffVersion;
        }

        internal bool Moving(double now)
        {
            if (!Shown() || GlassMotion.Effective == GlassMotionMode.Off) return false;
            double lead = GlassMotion.Effective == GlassMotionMode.Full ? Signal : 0;
            return anim.Moving(now) || gazeError > SettledPixels || !double.IsNaN(liveFrom) || ClickAge(now) < lead + (still ? 0 : Wave) ||
                (hasEyes && now >= blinkAt && now - blinkAt < Down + Up);
        }

        internal float AmbientFps(double now)
        {
            if (!Shown()) return 0;
            return talks || Moving(now) ? HoloArt.Fps : 0;
        }

        internal double WakeAt(double now)
        {
            if (!Shown() || GlassMotion.Effective == GlassMotionMode.Off || !hasEyes || double.IsNaN(nextBlink)) return double.PositiveInfinity;
            return nextBlink;
        }

        internal bool GazeWants(Point screen)
        {
            if (!Shown() || GlassMotion.Effective == GlassMotionMode.Off) return false;
            foreach (GlassCapriLook look in looks)
            {
                PointF at = new PointF((screen.X - look.Origin.X) / look.Scale, (screen.Y - look.Origin.Y) / look.Scale);
                float off = Math.Max(Apart(Aim(at, look.Left, look.Box.Width, look.Box.Height), gaze),
                    Apart(Aim(at, look.Right, look.Box.Width, look.Box.Height), rightGaze));
                if (off * look.Reach >= WakePixels) return true;
            }
            return false;
        }

        private static float Apart(PointF a, PointF b) { return Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)); }

        private void Live(bool on, double now)
        {
            if (on)
            {
                if (double.IsNaN(liveFrom)) liveFrom = now;
                live = true;
            }
            else if (live)
            {
                live = false;
                liveEnded = now;
            }
        }

        private double LiveStop(double period)
        {
            return liveFrom + Math.Ceiling((liveEnded - liveFrom) / period) * period;
        }

        private float Breathing(double now)
        {
            if (double.IsNaN(liveFrom) || (!live && now >= LiveStop(BreathMs))) return 0;
            return Breath(now - liveFrom);
        }

        private float Sweeping(double now, float height)
        {
            double period = (height + 60) / SweepSpeed;
            if (double.IsNaN(liveFrom) || (!live && now >= LiveStop(period))) return -30;
            return (float)(((now - liveFrom) * SweepSpeed) % (height + 60)) - 30;
        }

        private double ClickAge(double now)
        {
            return clickVersion == GlassMotion.OffVersion && now >= clicked ? now - clicked : double.PositiveInfinity;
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

        private static float Lid(double age)
        {
            if (age < 0 || age >= Down + Up) return 0;
            return age < Down ? GlassEase.Out.At((float)(age / Down)) : 1 - GlassEase.Out.At((float)((age - Down) / Up));
        }

        private float Blink(double now)
        {
            if (double.IsNaN(nextBlink)) nextBlink = now + random.Next(2500, 6001);
            if (now >= nextBlink)
            {
                blinkAt = now;
                secondBlink = !secondBlink && random.Next(5) == 0;
                nextBlink = now + (secondBlink ? Down + Up + random.Next(65, 121) : random.Next(2500, 6001));
            }
            return Lid(now - blinkAt);
        }

        private static PointF Aim(PointF at, PointF middle, float w, float h)
        {
            float x = (at.X - middle.X) / Math.Max(1, w * .42f), y = (at.Y - middle.Y) / Math.Max(1, h * .55f);
            float length = (float)Math.Max(1, Math.Sqrt(x * x + y * y));
            return new PointF(x / length, y / length);
        }

        private static PointF EyeMiddle(GlassCapriPlate plate, RectangleF box, HoloPose pose, int index)
        {
            PointF middle = new PointF(.5f, .5f);
            GlassCapriPlate.GlassCapriLayers[] pair = plate.EyesAt(pose);
            if (pair.Length == 2)
            {
                RectangleF eye = pair[index].Box;
                middle = new PointF((eye.Left + eye.Width * .5f) / plate.Width, (eye.Top + eye.Height * .5f) / plate.Height);
            }
            return new PointF(box.X + middle.X * box.Width, box.Y + middle.Y * box.Height);
        }

        private PointF Follow(GlassCapriPlate plate, RectangleF box, HoloPose pose, int index, PointF previous, float share, out PointF target)
        {
            target = hasPoint ? Aim(pointer, EyeMiddle(plate, box, pose, index), box.Width, box.Height) : PointF.Empty;
            return new PointF(previous.X + (target.X - previous.X) * share, previous.Y + (target.Y - previous.Y) * share);
        }

        // Device pixels her irises and lean move for one unit of gaze, so stillness is judged on screen.
        private static float Reach(GlassCapriPlate plate, RectangleF box, HoloPose pose, float scale, float rim)
        {
            float iris = 0;
            foreach (GlassCapriPlate.GlassCapriLayers eye in plate.EyesAt(pose))
                iris = Math.Max(iris, eye.Box.Width * Math.Max(.12f, eye.VerticalTravel));
            float lean = GlassMotion.Effective == GlassMotionMode.Full ? 1.7f * rim * (float)(Math.PI / 180) * plate.Height * .94f : 0;
            return (iris + lean) * Math.Max(box.Width / plate.Width, box.Height / plate.Height) * scale;
        }

        private void Remember(GlassCanvas g, GlassCapriPlate plate, RectangleF box, GlassCapriFrame f, double now)
        {
            if (now != lookAt) { looks.Clear(); gazeError = 0; lookAt = now; }
            if (GlassMotion.Effective == GlassMotionMode.Off) return;
            float reach = Reach(plate, box, f.Pose, g.Scale, f.Rim);
            gazeError = Math.Max(gazeError, Math.Max(Apart(gazeTarget, gaze), Apart(rightGazeTarget, rightGaze)) * reach);
            if (window == null || !window.IsHandleCreated) return;
            GlassCapriLook look = new GlassCapriLook();
            look.Origin = window.PointToScreen(Point.Empty);
            look.Scale = g.Scale;
            look.Box = box;
            look.Left = EyeMiddle(plate, box, f.Pose, 0);
            look.Right = EyeMiddle(plate, box, f.Pose, 1);
            look.Reach = reach;
            looks.Add(look);
        }

        private bool ReadPointer(GlassCanvas g, RectangleF box, RectangleF shown, double now)
        {
            if (window == null)
            {
                int w = (int)Math.Round(g.Width * g.Scale), h = (int)Math.Round(g.Height * g.Scale);
                foreach (Form form in Application.OpenForms)
                    if (form.Visible && Math.Abs(form.ClientSize.Width - w) <= 1 && Math.Abs(form.ClientSize.Height - h) <= 1)
                    { window = form; break; }
            }
            if (window != null && window.IsHandleCreated)
            {
                Point origin = window.PointToScreen(Point.Empty);
                Rectangle pixels = Rectangle.FromLTRB(origin.X + (int)Math.Floor(shown.Left * g.Scale), origin.Y + (int)Math.Floor(shown.Top * g.Scale),
                    origin.X + (int)Math.Ceiling(shown.Right * g.Scale), origin.Y + (int)Math.Ceiling(shown.Bottom * g.Scale));
                if (pixels != desktopBox)
                {
                    desktopBox = pixels;
                    onDesktop = Screen.FromRectangle(pixels).Bounds.IntersectsWith(pixels);
                }
                if (!onDesktop) return false;
                Point screen = Pointer();
                Hover(new PointF((screen.X - origin.X) / g.Scale, (screen.Y - origin.Y) / g.Scale), box, now);
            }
            return true;
        }

        private GlassCapriFrame Frame(GlassCapriPlate plate, RectangleF box, HoloView view, double now)
        {
            GlassMotionMode mode = GlassMotion.Effective;
            bool full = mode == GlassMotionMode.Full, off = mode == GlassMotionMode.Off;
            double age = off ? double.PositiveInfinity : ClickAge(now);
            double lead = full ? Signal : 0;
            bool waving = age >= lead && age < lead + Wave;
            GlassCapriFrame f = new GlassCapriFrame();
            f.Pose = waving ? (HoloInk.Flap(now / 1000) ? HoloPose.SpeakingHand : HoloPose.Hand) : HoloInk.PoseOf(view, now / 1000);
            talks = WouldTalk(view);
            hasEyes = aligned[(int)f.Pose];
            f.Rim = off ? 0 : anim.Value("rim", over ? 1 : 0, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, now);
            if (full) Live(over || talks || age < lead + Wave, now);
            else { live = false; liveFrom = double.NaN; }
            f.Breath = full ? Breathing(now) : 0;
            f.Punch = full ? Punch(age) : 1;
            f.Glitch = full && age < Signal ? (int)(age / 50) : -1;
            f.Sweep = full && view.Motion ? Sweeping(now, plate.Height) : -30;
            if (!live && !double.IsNaN(liveFrom) && now >= Math.Max(LiveStop(BreathMs), LiveStop((plate.Height + 60) / SweepSpeed))) liveFrom = double.NaN;
            if (off)
            {
                gaze = rightGaze = PointF.Empty; nextBlink = double.NaN; blinkAt = double.NegativeInfinity; secondBlink = false;
            }
            else
            {
                if (hasEyes) f.Blink = Blink(now);
                double dt = double.IsNaN(gazeAt) ? 16 : Math.Min(80, Math.Max(0, now - gazeAt));
                float follow = (float)(1 - Math.Exp(-dt / (over ? 52 : 88)));
                f.Gaze = gaze = Follow(plate, box, f.Pose, 0, gaze, follow, out gazeTarget);
                f.RightGaze = rightGaze = Follow(plate, box, f.Pose, 1, rightGaze, follow, out rightGazeTarget);
                f.Lean = full ? 1.7f * (gaze.X + rightGaze.X) * .5f * f.Rim : 0;
            }
            gazeAt = now;
            return f;
        }

        internal void Draw(GlassCanvas g, RectangleF box, GlassCapriCrop crop, HoloView view, double now, string award = null)
        {
            RectangleF shown = RectangleF.Intersect(box, new RectangleF(0, 0, g.Width, g.Height));
            visible = shown.Width > 0 && shown.Height > 0;
            if (!Shown() || !ReadPointer(g, box, shown, now)) { Hide(); return; }
            GlassCapriPlate plate = Plate(crop, box, g.Scale);
            view = view ?? idleView;
            paintNow = now;
            GlassCapriFrame f = Frame(plate, box, view, now);
            Paint(g, box, crop, plate, view, f, award);
            Remember(g, plate, box, f, now);
        }

        private void Figure(GlassCanvas g, GlassCapriPlate plate, GlassCapriFrame f)
        {
            g.Image(plate.Face[(int)f.Pose], plate.ImageBox, 1);
            if (aligned[(int)f.Pose])
            {
                GlassCapriPlate.GlassCapriLayers[] pair = plate.EyesAt(f.Pose);
                pair[0].Draw(g, f.Gaze, f.Blink);
                pair[1].Draw(g, f.RightGaze, f.Blink);
            }
        }

        private void Glitch(GlassCanvas g, GlassCapriPlate plate, GlassCapriFrame f)
        {
            float size = Math.Min(1, plate.Width / 352);
            GlassImage channels = plate.Split[(int)f.Pose];
            g.Image(channels, plate.ImageBox, .28f);
            for (int i = 0; i < 3; i++)
            {
                GlassCapriSlice cut = slices[f.Glitch, i];
                g.PushClip(new RectangleF(0, cut.Y * plate.Height, plate.Width, cut.H * size));
                RectangleF at = plate.ImageBox;
                at.X += cut.Shift * size;
                g.Image(channels, at, 1);
                g.Pop();
            }
            GlassCapriSlice line = slices[f.Glitch, 3];
            g.Fill(new RectangleF(0, line.Y * plate.Height, plate.Width, 1), Color.FromArgb(150, line.Shift == 0 ? HoloInk.Green : HoloInk.Rose));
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

        private void Paint(GlassCanvas g, RectangleF box, GlassCapriCrop crop, GlassCapriPlate plate, HoloView view, GlassCapriFrame f, string award = null)
        {
            float w = plate.Width, h = plate.Height;
            RectangleF all = new RectangleF(0, 0, w, h);
            bool card = crop == GlassCapriCrop.Card;
            g.Save();
            g.Translate(box.X, box.Y);
            g.ScaleAt(box.Width / w, box.Height / h, 0, 0);
            if (f.Punch != 1) g.ScaleAt(f.Punch, f.Punch, w / 2, h / 2);
            if (card) g.PushClip(cardClip); else g.PushClip(all);
            g.Fill(all, Color.FromArgb(10, 10, 16));
            g.Save();
            if (f.Lean != 0) g.RotateAt(f.Lean, w * .5f, h * .94f);
            if (f.Breath != 0) g.ScaleAt(1, 1 + f.Breath, w / 2, h);
            Figure(g, plate, f);
            if (f.Glitch >= 0) Glitch(g, plate, f);
            g.Restore();
            g.Fill(all, holoLines, all);
            if (f.Sweep > -30 && f.Sweep < h)
            {
                RectangleF band = new RectangleF(0, f.Sweep, w, 30);
                g.Fill(band, sweep, band);
            }
            g.Fill(all, card ? cardLines : callLines, all);
            if (card)
            {
                CardTag(g, name, award);
                g.Fill(cardRim, cardRed);
            }
            else Portrait(g, all, view);
            if (f.Rim > 0)
            {
                Color light = Color.FromArgb((int)(201 * f.Rim), GlassMoves.Cyan), edge = Color.FromArgb((int)(32 * f.Rim), GlassMoves.Cyan);
                if (card) { g.Fill(cardLight, edge); g.Fill(cardRim, light); }
                else { g.Inset(all, edge, 2.5f); g.Inset(all, light, 1); }
            }
            g.Pop();
            g.Restore();
        }

        internal string CallStatus;
        internal bool CallStatusLive;

        private void Portrait(GlassCanvas g, RectangleF all, HoloView view)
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
            g.Text(name, title, callRed, new RectangleF(17, 164, 342, 24), GlassAlign.Left, 1, true);
            bool liveNow = CallStatus != null ? CallStatusLive : view.InCall;
            string said = CallStatus ?? HoloInk.StatusOf(view);
            Color saidInk = liveNow ? GlassMoves.Cyan : Color.FromArgb(255, 93, 102);
            if (liveNow && seenCall == 0) anim.Play("glitch", paintNow);
            seenCall = liveNow ? 1 : 0;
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
            long second = (long)view.Elapsed.TotalSeconds;
            if (view.InCall && (second != clockSecond || clockText == null)) { clockSecond = second; clockText = HoloInk.Clock(view.Elapsed); }
            g.Text(view.InCall ? clockText : "--:--", clock, Color.FromArgb(244, 214, 70), new RectangleF(309, 190, 112, 15), GlassAlign.Right, 1, false);
        }

        internal void Sample(GlassCanvas g, RectangleF box, GlassCapriCrop crop, HoloView view, int sample, double now)
        {
            GlassCapriPlate plate = Plate(crop, box, g.Scale);
            GlassCapriFrame f = new GlassCapriFrame();
            f.Pose = sample == 7 ? (HoloInk.Flap(now / 1000) ? HoloPose.SpeakingHand : HoloPose.Hand) : HoloInk.PoseOf(view, now / 1000);
            f.Punch = sample == 5 ? Punch(125) : 1;
            f.Glitch = sample == 5 ? 2 : -1;
            f.Breath = Breath(now);
            f.Blink = sample == 1 ? Lid(62) : 0;
            f.Gaze = f.RightGaze = new PointF(sample == 2 ? -1 : sample == 3 || sample == 4 ? 1 : 0, 0);
            f.Lean = sample == 4 ? 1.7f : 0;
            f.Rim = sample == 4 ? 1 : 0;
            f.Sweep = (float)((now * .038) % (plate.Height + 60)) - 30;
            Paint(g, box, crop, plate, view, f);
        }

        internal static void Smoke(List<string> checks)
        {
            GlassMotionMode saved = GlassMotion.Setting;
            try
            {
                GlassMotion.Setting = GlassMotionMode.Full;
                using (GlassCapri capri = new GlassCapri(new HoloArt(typeof(GlassCapri).Assembly, false)))
                {
                    GlassCapriProbe g = new GlassCapriProbe();
                    RectangleF box = new RectangleF(20, 20, 438, 220);
                    GlassCapriPlate plate = capri.Plate(GlassCapriCrop.Portrait, box, 1);
                    for (int i = 0; i < capri.aligned.Length; i++)
                        if (capri.aligned[i] != (i == (int)HoloPose.Idle || i == (int)HoloPose.Hand || SpeakingPose((HoloPose)i)))
                            throw new Exception("Her eyelids do not match the expression.");
                    CheckEyes(capri.eyes);
                    CheckEyes(capri.speakingEyes);
                    checks.Add("PASS Glass Capri finds both resting and speaking eyes and keeps the other expression art.");
                    if (Lid(0) != 0 || Lid(Down) != 1 || Lid(Down + Up) != 0) throw new Exception("Her blink timing changed.");
                    checks.Add("PASS Glass Capri blinks at both lashes, keeps the lower slits connected, and has clean moving irises.");
                    foreach (GlassCapriPlate.GlassCapriLayers[] pair in new[] { plate.Eyes, plate.SpeakingEyes })
                        foreach (GlassCapriPlate.GlassCapriLayers eye in pair)
                        {
                            g.Watch = eye.Iris;
                            eye.Draw(g, Aim(new PointF(-900, 0), PointF.Empty, 438, 220), 0);
                            float left = g.At.X;
                            eye.Draw(g, Aim(new PointF(1700, 0), PointF.Empty, 438, 220), 0);
                            if (g.Mask != eye.Clip || left >= eye.Box.X || g.At.X <= eye.Box.X ||
                                Math.Abs(g.At.X - left - eye.Box.Width * .24f) > .01f || g.Depth != 0)
                                throw new Exception("Her iris escaped the almond or stopped following.");
                        }
                    checks.Add("PASS Glass Capri shifts each iris inside its almond clip.");
                    capri.visible = true;
                    capri.random = new Random(17);
                    GlassCapriFrame rest = capri.Frame(plate, box, idleView, 0);
                    if (capri.Moving(10) || capri.AmbientFps(10) != 0 || rest.Breath != 0 || rest.Sweep > -30 || Breath(100) != 0 || Breath(1850) <= 0 || Breath(1850) >= .015f)
                        throw new Exception("Her resting frame kept the clock ticking.");
                    double blink = capri.nextBlink;
                    if (blink < 2500 || blink > 6000) throw new Exception("Her blink started outside its interval.");
                    if (capri.WakeAt(10) != blink) throw new Exception("Her next blink did not set the next wake.");
                    capri.Frame(plate, box, idleView, blink);
                    if (!capri.Moving(blink + 20) || capri.Frame(plate, box, idleView, blink + Down).Blink != 1)
                        throw new Exception("Her blink did not wake the frame clock.");
                    capri.Hover(new PointF(box.X + box.Width * .5f, box.Y + box.Height * .5f), box, 6700);
                    GlassCapriFrame near = capri.Frame(plate, box, idleView, 6800);
                    if (near.Gaze.X <= 0 || near.RightGaze.X >= 0) throw new Exception("Her eyes did not meet the cursor between them.");
                    capri.Hover(new PointF(box.Right - 1, box.Top + 60), box, 7000);
                    GlassCapriFrame hover = capri.Frame(plate, box, idleView, 7150);
                    if (!capri.Moving(7150) || hover.Rim != 1 || hover.Lean <= 0) throw new Exception("Her hover did not light or lean.");
                    capri.Click(7200);
                    GlassCapriFrame punch = capri.Frame(plate, box, idleView, 7260);
                    if (punch.Punch != GlassMoves.TilePunch || punch.Glitch != 1 || Punch(7350 - 7200) <= 1)
                        throw new Exception("Her click lost its punch or stepped signal.");
                    GlassCapriFrame wave = capri.Frame(plate, box, idleView, 7520);
                    if (wave.Glitch >= 0 || capri.hand == null || (wave.Pose != HoloPose.Hand && wave.Pose != HoloPose.SpeakingHand))
                        throw new Exception("Her hand did not come up after the glitch.");
                    capri.Click(8000);
                    if (capri.Frame(plate, box, idleView, 9400).Pose != (HoloInk.Flap(9.4) ? HoloPose.SpeakingHand : HoloPose.Hand) ||
                        capri.Frame(plate, box, idleView, 9500).Pose != HoloPose.Idle) throw new Exception("Her second wave ended at the wrong time.");
                    checks.Add("PASS Glass Capri breathes, hovers, blinks and restarts the click wave.");
                    capri.Hover(new PointF(-10, -10), box, 9600);
                    GlassCapriFrame last = capri.Frame(plate, box, idleView, 9600);
                    double settled = double.NaN;
                    for (double ms = 9633; ms < 9600 + 9000; ms += 33)
                    {
                        GlassCapriFrame next = capri.Frame(plate, box, idleView, ms);
                        if (Math.Abs(next.Breath - last.Breath) > .002f) throw new Exception("Her breath jumped when the hover ended.");
                        last = next;
                        if (!capri.Moving(ms)) { settled = ms; break; }
                    }
                    if (double.IsNaN(settled) || last.Breath != 0 || last.Sweep > -30 || capri.AmbientFps(settled) != 0 || !(capri.WakeAt(settled) > settled))
                        throw new Exception("Her breath and scan line did not come to rest after the hover.");
                    checks.Add("PASS Glass Capri finishes her breath and scan line, then rests until her next blink.");
                    GlassMotion.Setting = GlassMotionMode.Reduced;
                    capri.blinkAt = double.NegativeInfinity; capri.nextBlink = 9800;
                    capri.Frame(plate, box, idleView, 9800);
                    if (capri.Frame(plate, box, idleView, 9800 + Down).Blink != 1) throw new Exception("Reduced motion lost her blink.");
                    capri.Click(10000);
                    for (int ms = 0; ms <= 1800; ms += 31)
                    {
                        GlassCapriFrame frame = capri.Frame(plate, box, idleView, 10000 + ms);
                        if (frame.Breath != 0 || frame.Lean != 0 || frame.Punch != 1 || frame.Glitch >= 0 || frame.Sweep > -30 ||
                            Math.Abs(frame.Gaze.X) > 1 || Math.Abs(frame.Gaze.Y) > 1) throw new Exception("Reduced motion moved her figure.");
                    }
                    capri.Hover(new PointF(-10, -10), box, 11900);
                    HoloView thinking = new HoloView { Thinking = true };
                    if (capri.Frame(plate, box, thinking, 12100).Pose != HoloPose.Thinking ||
                        capri.Moving(12100) || capri.AmbientFps(12100) != 0) throw new Exception("Her still thinking pose kept ticking.");
                    checks.Add("PASS Glass Capri holds the figure still in Reduced motion.");
                    GlassMotion.Setting = GlassMotionMode.Off;
                    g.Reset();
                    capri.Draw(g, box, GlassCapriCrop.Portrait, idleView, 13000);
                    int first = g.Print;
                    g.Reset();
                    capri.Click(16000);
                    capri.Draw(g, box, GlassCapriCrop.Portrait, idleView, 17500);
                    if (first != g.Print || g.Depth != 0 || capri.Moving(17500) || capri.AmbientFps(17500) != 0)
                        throw new Exception("Her still picture changed or kept ticking.");
                    HoloView speaking = new HoloView { Speaking = true };
                    for (int ms = 0; ms < 1400; ms += 37)
                        if (capri.Frame(plate, box, speaking, ms).Pose != (HoloInk.Flap(ms / 1000.0) ? HoloPose.Speaking : HoloPose.Idle))
                            throw new Exception("Her mouth missed a Holocall beat.");
                    if (capri.AmbientFps(1400) != 30) throw new Exception("Her speaking pose stopped ticking.");
                    speaking.Expression = HoloPose.Sad;
                    if (capri.Frame(plate, box, speaking, 1401).Pose != HoloPose.Sad || capri.AmbientFps(1401) != 0)
                        throw new Exception("Her expression did not settle.");
                    GlassMotion.Setting = GlassMotionMode.Full;
                    capri.Draw(g, new RectangleF(-500, 0, 438, 220), GlassCapriCrop.Portrait, speaking, 18500);
                    if (capri.Moving(18500) || capri.AmbientFps(18500) != 0) throw new Exception("Her hidden picture kept ticking.");
                    checks.Add("PASS Glass Capri repeats the Off picture, follows the mouth beats and sleeps out of view.");
                    capri.nextBlink = 20000;
                    bool twice = false;
                    for (int i = 0; i < 25; i++)
                    {
                        double at = capri.nextBlink;
                        capri.Blink(at);
                        double gap = capri.nextBlink - at;
                        if (gap >= Down + Up + 65 && gap <= Down + Up + 120) twice = true;
                        else if (gap < 2500 || gap > 6000) throw new Exception("Her next blink was mistimed.");
                    }
                    if (!twice) throw new Exception("Her double blink did not play.");
                    checks.Add("PASS Glass Capri spaces single and double blinks.");
                }
            }
            finally { GlassMotion.Setting = saved; }
        }

        private static void CheckEyes(GlassCapriEye[] pair)
        {
            if (pair.Length != 2 || pair[0].Box.IntersectsWith(pair[1].Box)) throw new Exception("Her eye layers do not match the pose.");
            foreach (GlassCapriEye eye in pair)
            {
                int w = eye.Box.Width, h = eye.Box.Height;
                Rectangle closed = new Rectangle(4 * (w + 2) + 1, 4 * (h + 2) + 1, w, h);
                int[] lid = GlassCapriEye.Read(eye.Lids, closed);
                int[] face = GlassCapriEye.Read(eye.Clean, new Rectangle(Point.Empty, eye.Clean.Size));
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < h; y++)
                    {
                        int p = lid[y * w + x];
                        bool inside = y >= eye.Top[x] && y <= eye.Bottom[x];
                        if (inside ? p != eye.Green && p != eye.Ink : p != 0) throw new Exception("Her lid missed the almond.");
                        if (inside && y == eye.Lash[x] && p != eye.Ink) throw new Exception("Her closed lid lost its lash.");
                        if (y >= eye.Lash[x] && GlassCapriEye.IrisColour(face[y * w + x])) throw new Exception("A second iris stayed below her lash.");
                    }
                bool left = eye == pair[0];
                int slit = (int)Math.Round(w * (left ? 44 / 129.0 : 101 / 148.0));
                int narrow = (int)Math.Round(h * (left ? 107 / 119.0 : 113 / 109.0));
                for (int y = eye.Lash[slit] + 2; y <= narrow; y++)
                    if (Color.FromArgb(face[y * w + slit]).G > 18) throw new Exception("Her lower slit broke away from her eyelid.");
                int[] moving = GlassCapriEye.Read(eye.Iris, new Rectangle(Point.Empty, eye.Iris.Size));
                int minX = eye.Iris.Width, maxX = -1, minY = eye.Iris.Height, maxY = -1;
                for (int i = 0; i < moving.Length; i++)
                {
                    Color pixel = Color.FromArgb(moving[i]);
                    if (pixel.A > 32 && pixel.G > pixel.R + 20 && pixel.G > pixel.B + 20) throw new Exception("A piece of her face moved with her iris.");
                    if (pixel.A < 180 || !GlassCapriEye.IrisColour(moving[i])) continue;
                    int x = i % eye.Iris.Width, y = i / eye.Iris.Width;
                    minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                }
                if (maxX < 0 || maxY - minY <= maxX - minX) throw new Exception("Her iris lost its taller shape.");
            }
        }

        private void ClearArt()
        {
            for (int i = 0; i < plates.Length; i++)
            {
                if (plates[i] != null) { plates[i].Dispose(); plates[i] = null; }
                if (spares[i] != null) { spares[i].Dispose(); spares[i] = null; }
            }
            if (eyes != null) { foreach (GlassCapriEye eye in eyes) eye.Dispose(); eyes = null; }
            if (speakingEyes != null) { foreach (GlassCapriEye eye in speakingEyes) eye.Dispose(); speakingEyes = null; }
            if (hand != null) { hand.Dispose(); hand = null; }
            if (art != null) { art.Dispose(); art = null; }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ClearArt();
        }
    }

    internal sealed class GlassCapriSheet : IGlassScene, IDisposable
    {
        private static readonly string[] labels = { "Rest", "Mid blink", "Eyes left", "Eyes right", "Hover", "Mid glitch", "Speaking", "Wave" };
        private static readonly GlassFont label = new GlassFont(GlassFace.Rajdhani, 700, 18, .1f, 24, true);
        private static readonly GlassFont heading = new GlassFont(GlassFace.Mono, 400, 12, .14f, 16, true);
        private readonly HoloView idle = new HoloView(), speaking = new HoloView { InCall = true, Speaking = true, Elapsed = TimeSpan.FromSeconds(27) };
        private GlassCapri capri;

        public SizeF Size { get { return new SizeF(1196, 1092); } }
        public bool Moving(double now) { return false; }

        public void Draw(GlassCanvas g, double now)
        {
            if (capri == null) capri = new GlassCapri(new HoloArt(typeof(GlassCapriSheet).Assembly, false));
            g.Fill(new RectangleF(0, 0, Size.Width, Size.Height), Color.FromArgb(12, 10, 16));
            for (int i = 0; i < labels.Length; i++)
            {
                float x = 20 + i % 2 * 588, y = 40 + (i / 2) * 262;
                if (i < 2)
                {
                    g.Text("HOME", heading, Color.FromArgb(94, 240, 246), x, 12);
                    g.Text("CALLS", heading, Color.FromArgb(94, 240, 246), x + 122, 12);
                }
                g.Text(labels[i], label, Color.FromArgb(245, 128, 120), x, y + 153);
                g.Fill(new RectangleF(x, y + 228, 560, 1), Color.FromArgb(66, 31, 43));
                HoloView view = i == 6 ? speaking : idle;
                capri.Sample(g, new RectangleF(x, y + 37, 100, 110), GlassCapriCrop.Card, view, i, now);
                capri.Sample(g, new RectangleF(x + 122, y, 438, 220), GlassCapriCrop.Portrait, view, i, now);
            }
        }

        public void Dispose() { if (capri != null) capri.Dispose(); }
    }

    internal sealed class GlassCapriProbe : GlassCanvas
    {
        internal GlassImage Watch;
        internal RectangleF At;
        internal GlassPath Mask;
        internal int Print, Depth;
        private readonly Stack<GlassPath> clips = new Stack<GlassPath>();
        internal void Reset() { Print = 17; }
        private void Add(int value) { Print = unchecked(Print * 31 + value); }
        private void Rect(RectangleF r) { Add(r.X.GetHashCode()); Add(r.Y.GetHashCode()); Add(r.Width.GetHashCode()); Add(r.Height.GetHashCode()); }
        public override float Width { get { return 911; } }
        public override float Height { get { return 509; } }
        public override float Scale { get { return 1; } }
        public override void Save() { Depth++; Add(1); }
        public override void Restore() { Depth--; Add(2); }
        public override void Translate(float x, float y) { Rect(new RectangleF(x, y, 0, 0)); }
        public override void ScaleAt(float x, float y, float cx, float cy) { Rect(new RectangleF(cx, cy, x, y)); }
        public override void RotateAt(float r, float cx, float cy) { Rect(new RectangleF(cx, cy, r, 0)); }
        public override void SkewAt(float x, float y, float cx, float cy) { Rect(new RectangleF(cx, cy, x, y)); }
        public override void PushClip(RectangleF r) { Depth++; clips.Push(null); Rect(r); }
        public override void PushClip(GlassPath p) { Depth++; clips.Push(p); Add(p.GetHashCode()); }
        public override void PushOpacity(float a) { Depth++; clips.Push(null); Add(a.GetHashCode()); }
        public override void Pop() { Depth--; clips.Pop(); Add(3); }
        public override void Fill(RectangleF r, Color c) { Rect(r); Add(c.ToArgb()); }
        public override void Fill(GlassPath p, Color c) { Add(p.GetHashCode()); Add(c.ToArgb()); }
        public override void Fill(RectangleF r, GlassGradient g, RectangleF box) { Rect(r); Rect(box); Add(g.GetHashCode()); }
        public override void Fill(GlassPath p, GlassGradient g, RectangleF box) { Add(p.GetHashCode()); Rect(box); Add(g.GetHashCode()); }
        public override void Stroke(GlassPath p, Color c, float w) { Fill(p, c); Add(w.GetHashCode()); }
        public override void Line(float x, float y, float endX, float endY, Color c, float w) { Fill(new RectangleF(x, y, endX, endY), c); Add(w.GetHashCode()); }
        public override void Inset(RectangleF r, Color c, float w) { Fill(r, c); Add(w.GetHashCode()); }
        public override void Blur(GlassPath p, Color c, float s) { Fill(p, c); Add(s.GetHashCode()); }
        public override void Image(GlassImage image, RectangleF dest, RectangleF source, float alpha)
        {
            Rect(dest); Rect(source); Add(image.GetHashCode()); Add(alpha.GetHashCode());
            if (Watch == image) { At = dest; Mask = clips.Peek(); }
        }
        public override void Text(string s, GlassFont f, Color c, RectangleF box, GlassAlign align, int lines, bool ellipsis)
        { Fill(box, c); Add(s.GetHashCode()); Add(f.GetHashCode()); Add((int)align); Add(lines); Add(ellipsis.GetHashCode()); }
        public override SizeF Measure(string s, GlassFont f, float w, int lines) { return SizeF.Empty; }
    }

    internal sealed class GlassCapriEye : IDisposable
    {
        internal const int Steps = 24, Across = 5;
        private static readonly Rectangle LeftEye = new Rectangle(429, 391, 129, 119), RightEye = new Rectangle(651, 407, 148, 109);
        private static readonly Rectangle LeftSpeakingEye = new Rectangle(426, 373, 130, 124), RightSpeakingEye = new Rectangle(649, 390, 148, 113);
        internal Rectangle Box;
        internal int[] Top, Bottom, Lash, IrisTop, IrisBottom;
        internal int Green, Ink;
        internal Bitmap Clean, Iris, Lids;
        internal GlassPath Shape;
        internal float VerticalTravel = .12f;

        internal static int[] Read(Bitmap image, Rectangle box)
        {
            int[] pixels = new int[box.Width * box.Height];
            BitmapData bits = image.LockBits(box, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < box.Height; y++)
                    Marshal.Copy(IntPtr.Add(bits.Scan0, y * bits.Stride), pixels, y * box.Width, box.Width);
            }
            finally { image.UnlockBits(bits); }
            return pixels;
        }

        internal static Bitmap Picture(int[] pixels, int w, int h)
        {
            Bitmap image = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            BitmapData bits = image.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < h; y++)
                    Marshal.Copy(pixels, y * w, IntPtr.Add(bits.Scan0, y * bits.Stride), w);
            }
            finally { image.UnlockBits(bits); }
            return image;
        }

        private static bool IsGreen(int p)
        {
            int g = (p >> 8) & 255, b = p & 255;
            return (uint)p >> 24 > 180 && ((p >> 16) & 255) < 75 && g > 150 && b >= 35 && b < 164 && g > b + 65;
        }

        private static int OnStage(int p)
        {
            int a = (int)((uint)p >> 24), rest = 255 - a;
            return Color.FromArgb((((p >> 16) & 255) * a + 10 * rest + 127) / 255,
                (((p >> 8) & 255) * a + 10 * rest + 127) / 255, ((p & 255) * a + 16 * rest + 127) / 255).ToArgb();
        }

        internal static bool IrisColour(int p)
        {
            int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
            return b > 155 && ((r + 70 < b && g + 40 < b) || Math.Min(r, g) > 150);
        }

        private static bool[] IrisArea(int[] pixels, int w, int h, int radius)
        {
            bool[] area = new bool[pixels.Length];
            for (int y = 0; y < h; y++)
            {
                int lo = w, hi = -1;
                for (int x = 0; x < w; x++)
                    if (IrisColour(pixels[y * w + x])) { lo = Math.Min(lo, x); hi = x; }
                if (hi < lo) continue;
                for (int off = -radius; off <= radius; off++)
                {
                    int row = y + off;
                    if (row < 0 || row >= h) continue;
                    int spread = (int)Math.Sqrt(radius * radius - off * off);
                    for (int x = Math.Max(0, lo - spread); x <= Math.Min(w - 1, hi + spread); x++) area[row * w + x] = true;
                }
            }
            return area;
        }

        private static void Visit(byte[] cells, int[] queue, ref int end, int i, byte from, byte to)
        {
            if (cells[i] != from) return;
            cells[i] = to;
            queue[end++] = i;
        }

        private static int Flood(byte[] cells, int w, int[] queue, int start, byte from, byte to)
        {
            int end = 0;
            Visit(cells, queue, ref end, start, from, to);
            for (int n = 0; n < end; n++)
            {
                int i = queue[n], x = i % w;
                if (x > 0) Visit(cells, queue, ref end, i - 1, from, to);
                if (x + 1 < w) Visit(cells, queue, ref end, i + 1, from, to);
                if (i >= w) Visit(cells, queue, ref end, i - w, from, to);
                if (i + w < cells.Length) Visit(cells, queue, ref end, i + w, from, to);
            }
            return end;
        }

        internal static GlassCapriEye[] Find(Bitmap idle, Rectangle face, bool stock)
        {
            int[] pixels = Read(idle, face), queue = new int[pixels.Length];
            byte[] cells = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++) if (IsGreen(pixels[i])) cells[i] = 1;
            List<GlassCapriEye> eyes = new List<GlassCapriEye>();
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i] != 1) continue;
                int n = Flood(cells, face.Width, queue, i, 1, 2);
                if (n < pixels.Length / 240) continue;
                int left = face.Width, top = face.Height, right = 0, bottom = 0;
                for (int j = 0; j < n; j++)
                {
                    int x = queue[j] % face.Width, y = queue[j] / face.Width;
                    left = Math.Min(left, x); right = Math.Max(right, x);
                    top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
                Rectangle patch = Rectangle.FromLTRB(left + face.X, top + face.Y, right + face.X + 1, bottom + face.Y + 1);
                if (patch.Width > face.Width / 2 || patch.Height > face.Height * .65f) continue;
                GlassCapriEye eye = Inside(idle, patch, stock);
                if (eye != null) eyes.Add(eye);
            }
            float cx = face.X + face.Width * .5f, cy = face.Y + face.Height * .5f;
            eyes.Sort(delegate(GlassCapriEye a, GlassCapriEye b) { return a.Distance(cx, cy).CompareTo(b.Distance(cx, cy)); });
            if (eyes.Count < 2) { foreach (GlassCapriEye eye in eyes) eye.Dispose(); return new GlassCapriEye[0]; }
            for (int i = 2; i < eyes.Count; i++) eyes[i].Dispose();
            GlassCapriEye first = eyes[0], second = eyes[1];
            return first.Box.X < second.Box.X ? new[] { first, second } : new[] { second, first };
        }

        private float Distance(float x, float y)
        {
            x -= Box.X + Box.Width * .5f; y -= Box.Y + Box.Height * .5f;
            return x * x + y * y;
        }

        private static GlassCapriEye Inside(Bitmap idle, Rectangle patch, bool stock)
        {
            int[] pixels = Read(idle, patch), queue = new int[pixels.Length];
            int w = patch.Width, h = patch.Height, green = HoloInk.Green.ToArgb(), ink = Color.Black.ToArgb();
            Dictionary<int, int> greens = new Dictionary<int, int>();
            int most = 0;
            byte[] cells = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                if (!IsGreen(pixels[i]) || ((pixels[i] >> 8) & 255) < 232) continue;
                cells[i] = 1;
                int count;
                greens.TryGetValue(pixels[i], out count);
                greens[pixels[i]] = ++count;
                if (count > most) { most = count; green = pixels[i]; }
            }
            for (int x = 0; x < w; x++)
            {
                Flood(cells, w, queue, x, 0, 2);
                Flood(cells, w, queue, (h - 1) * w + x, 0, 2);
            }
            for (int y = 0; y < h; y++)
            {
                Flood(cells, w, queue, y * w, 0, 2);
                Flood(cells, w, queue, y * w + w - 1, 0, 2);
            }
            int left = w, right = -1, top = h, bottom = -1, blue = 0, white = 0, dark = 0;
            int irisLeft = w, irisRight = -1;
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i] != 0) continue;
                int p = pixels[i], r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
                if (b > 165 && r + 80 < b && g + 60 < b) blue++;
                if (Math.Min(r, Math.Min(g, b)) > 185) white++;
                if ((p & 0xffffff) == 0 && (uint)p >> 24 > 200) { ink = p; dark++; }
                int x = i % w, y = i / w;
                if (IrisColour(p))
                {
                    irisLeft = Math.Min(irisLeft, x); irisRight = Math.Max(irisRight, x);
                }
                left = Math.Min(left, x); right = Math.Max(right, x);
                top = Math.Min(top, y); bottom = Math.Max(bottom, y);
            }
            if (blue < 5 || white < 5 || dark < 10 || right - left < 6 || bottom - top < 4) return null;
            GlassCapriEye eye = new GlassCapriEye();
            eye.Box = new Rectangle(patch.X + left, patch.Y + top, right - left + 1, bottom - top + 1);
            eye.Green = OnStage(green); eye.Ink = OnStage(ink);
            int width = eye.Box.Width, height = eye.Box.Height;
            eye.Top = new int[width]; eye.Bottom = new int[width]; eye.Lash = new int[width];
            for (int x = 0; x < width; x++)
            {
                int a = height, b = -1;
                for (int y = 0; y < height; y++)
                    if (cells[(top + y) * w + left + x] == 0) { a = Math.Min(a, y); b = y; }
                if (b < a) return null;
                eye.Top[x] = a; eye.Bottom[x] = b;
            }
            int x0 = width / 6, x1 = width - 1 - x0;
            float slope = (eye.Bottom[x1] - eye.Bottom[x0]) / (float)(x1 - x0);
            int band = Math.Max(3, (irisRight - irisLeft) / 5 + 2);
            int extra = (int)Math.Ceiling(width * .12f) + 2;
            int[] clean = Read(idle, eye.Box), iris = new int[width * (height + extra)];
            bool[] moving = IrisArea(clean, width, height, band);
            int startY = eye.Bottom[x0];
            int[] baselines = new int[width];
            for (int x = 0; x < width; x++)
                baselines[x] = Math.Max(0, Math.Min(height - 1, (int)Math.Round(startY + (x - x0) * slope)));
            bool[] socket = Socket(clean, cells, w, left, top, width, height, baselines, moving);
            int middle = 0, widest = -1;
            for (int y = 0; y < height; y++)
            {
                int lo = width, hi = -1;
                for (int x = 0; x < width; x++)
                    if (socket[y * width + x]) { lo = Math.Min(lo, x); hi = x; }
                if (hi - lo > widest) { widest = hi - lo; middle = y; }
            }
            eye.IrisTop = new int[width]; eye.IrisBottom = new int[width];
            for (int x = 0; x < width; x++)
            {
                int baseline = baselines[x];
                if (left + x >= irisLeft - band && left + x <= irisRight + band) eye.Bottom[x] = Math.Max(eye.Bottom[x], baseline);
                for (int y = baseline + 1; y <= eye.Bottom[x]; y++)
                    if (cells[(top + y) * w + left + x] == 1) { eye.Bottom[x] = y - 1; break; }
                eye.Top[x] = Math.Max(0, eye.Top[x] - 1);
                eye.Lash[x] = baseline;
                for (int y = baseline; y < height; y++)
                {
                    int i = y * width + x;
                    if (!moving[i]) continue;
                    int p = clean[i], r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
                    if (IrisColour(p) || (b > 55 && b > r + 16 && b > g + 16)) clean[i] = green;
                }
                int first = -1, last = -1;
                for (int y = 0; y < height; y++)
                    if (socket[y * width + x]) { if (first < 0) first = y; last = y; }
                eye.IrisTop[x] = first;
                eye.IrisBottom[x] = last;
                if (first < 0) continue;
                for (int y = first; y <= last; y++)
                {
                    int i = y * width + x;
                    iris[i] = clean[i];
                    clean[i] = ink;
                }
                for (int y = last + 1; y < height + extra; y++)
                {
                    int mirror = 2 * middle - y;
                    if (mirror >= first && mirror <= last) iris[y * width + x] = iris[mirror * width + x];
                }
            }
            bool leftEye = eye.Box == LeftEye || eye.Box == LeftSpeakingEye;
            bool rightEye = eye.Box == RightEye || eye.Box == RightSpeakingEye;
            if (stock && (leftEye || rightEye))
            {
                eye.JoinSlit(idle, clean, ink, leftEye);
                eye.Iris = eye.IrisFromArt(iris, socket, leftEye);
                eye.VerticalTravel = .05f;
            }
            else eye.Clean = Picture(clean, width, height);
            if (eye.Iris == null) eye.Iris = Picture(iris, width, height + extra);
            eye.MakeLids();
            return eye;
        }

        private void JoinSlit(Bitmap idle, int[] clean, int ink, bool left)
        {
            Rectangle guide = left ? LeftEye : RightEye;
            float across = Box.Width / (float)guide.Width, down = Box.Height / (float)guide.Height;
            PointF[] slit = left ? new[] { new PointF(39, 85), new PointF(65, 86), new PointF(41, 119) } :
                new[] { new PointF(75, 84), new PointF(102, 86), new PointF(111, 126) };
            Rectangle cheek = Box;
            cheek.Height = Math.Min(idle.Height - Box.Y, (int)Math.Ceiling((left ? 119 : 126) * down));
            int[] face = Read(idle, cheek);
            Array.Copy(clean, face, clean.Length);
            Clean = Picture(face, cheek.Width, cheek.Height);
            using (Graphics draw = Graphics.FromImage(Clean))
            using (Brush black = new SolidBrush(Color.FromArgb(ink)))
            {
                draw.SmoothingMode = SmoothingMode.AntiAlias;
                draw.ScaleTransform(across, down);
                draw.FillPolygon(black, slit);
            }
        }

        private Bitmap IrisFromArt(int[] source, bool[] socket, bool left)
        {
            Rectangle guide = left ? LeftEye : RightEye;
            int w = Box.Width, h = Box.Height;
            int middle = (int)Math.Round(h * (left ? 82.0 : 80.0) / guide.Height);
            int[] upper = new int[w * (middle + 1)], full = new int[w * (middle * 2 + 1)];
            for (int i = 0; i < upper.Length; i++)
            {
                if (!socket[i]) continue;
                int p = source[i], r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
                if (g <= r + 20 || g <= b + 20) upper[i] = p;
            }
            bool[] rim = IrisArea(upper, w, middle + 1, 4);
            int lo = w, hi = -1, top = middle * 2 + 1, bottom = -1;
            for (int y = 0; y <= middle * 2; y++)
            {
                int row = middle - Math.Abs(y - middle);
                int shift = (int)Math.Round((y - row) * (left ? .10f : -.16f));
                for (int x = Math.Max(0, -shift); x < Math.Min(w, w - shift); x++)
                {
                    int i = row * w + x;
                    if (!rim[i] || upper[i] == 0) continue;
                    int at = x + shift;
                    full[y * w + at] = upper[i];
                    lo = Math.Min(lo, at); hi = Math.Max(hi, at);
                    top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
            }
            if (hi < lo || bottom <= top) return null;
            Rectangle art = Rectangle.FromLTRB(lo, top, hi + 1, bottom + 1);
            float xScale = w / (float)guide.Width, yScale = h / (float)guide.Height;
            float high = 54 * yScale, wide = high * art.Width / art.Height;
            float centreX = (left ? 59 : 78) * xScale, centreY = (left ? 66 : 62) * yScale;
            Bitmap lens = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (Bitmap original = Picture(full, w, middle * 2 + 1))
            using (Graphics draw = Graphics.FromImage(lens))
            {
                draw.InterpolationMode = InterpolationMode.HighQualityBicubic;
                draw.PixelOffsetMode = PixelOffsetMode.Half;
                RectangleF fit = new RectangleF(centreX - wide / 2, centreY - high / 2, wide, high);
                draw.DrawImage(original, fit, art, GraphicsUnit.Pixel);
            }
            return lens;
        }

        private static bool[] Socket(int[] pixels, byte[] cells, int stride, int left, int top, int width, int height, int[] baselines, bool[] moving)
        {
            bool[] inner = new bool[width * height];
            int[] queue = new int[inner.Length];
            int end = 0, iris = 0;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    if (!IrisColour(pixels[i])) continue;
                    iris++;
                    if (y < baselines[x] && cells[(top + y) * stride + left + x] == 0) { inner[i] = true; queue[end++] = i; }
                }
            for (int n = 0; n < end; n++)
            {
                int i = queue[n], x = i % width, y = i / width;
                for (int k = 0; k < 4; k++)
                {
                    int jx = x + (k == 0 ? -1 : k == 1 ? 1 : 0), jy = y + (k == 2 ? -1 : k == 3 ? 1 : 0);
                    if (jx < 0 || jx >= width || jy < 0 || jy >= baselines[jx]) continue;
                    int j = jy * width + jx;
                    if (inner[j] || cells[(top + jy) * stride + left + jx] != 0 || IsGreen(pixels[j])) continue;
                    inner[j] = true;
                    queue[end++] = j;
                }
            }
            if (end > 0 && end <= iris * 3) return inner;
            for (int i = 0; i < inner.Length; i++) inner[i] = moving[i] && i / width < baselines[i % width] && cells[(top + i / width) * stride + left + i % width] == 0;
            return inner;
        }

        private GlassPath IrisShape()
        {
            int w = Box.Width;
            int[] above = IrisTop ?? Top, below = IrisBottom ?? Bottom;
            GlassPath shape = new GlassPath();
            for (int x = 0; x <= w; x++)
            {
                bool inside = x < w && above[x] >= 0 && below[x] >= above[x];
                if (inside)
                {
                    int start = x;
                    int stop = start;
                    while (stop + 1 < w && above[stop + 1] >= 0 && below[stop + 1] >= above[stop + 1]) stop++;
                    shape.Move(Box.X + start, Box.Y + above[start]);
                    for (int c = start; c <= stop; c++) shape.Line(Box.X + c + .5f, Box.Y + above[c]);
                    shape.Line(Box.X + stop + 1, Box.Y + above[stop]).Line(Box.X + stop + 1, Box.Y + below[stop] + 1);
                    for (int c = stop; c >= start; c--) shape.Line(Box.X + c + .5f, Box.Y + below[c] + 1);
                    shape.Line(Box.X + start, Box.Y + below[start] + 1).Close();
                    x = stop;
                }
            }
            return shape;
        }

        private void MakeLids()
        {
            int w = Box.Width, h = Box.Height, stride = Across * (w + 2);
            int[] atlas = new int[stride * Across * (h + 2)];
            Shape = IrisShape();
            int lash = Math.Max(2, (int)Math.Round(w * .022));
            for (int step = 1; step <= Steps; step++)
            {
                int ox = (step % Across) * (w + 2) + 1, oy = (step / Across) * (h + 2) + 1;
                for (int x = 0; x < w; x++)
                {
                    double open = 1 - step / (double)Steps;
                    double arch = .87 + .13 * Math.Sin(Math.PI * x / (w - 1));
                    int edge = Lash[x] - (int)Math.Round(open * h * arch);
                    bool closed = step == Steps;
                    if (closed) edge = Math.Min(edge, Bottom[x]);
                    int end = closed ? Bottom[x] : Math.Min(edge, Bottom[x]);
                    for (int y = Top[x]; y <= end; y++)
                        atlas[(oy + y) * stride + ox + x] = y <= edge && y > edge - lash ? Ink : Green;
                }
            }
            Lids = Picture(atlas, stride, Across * (h + 2));
        }

        internal bool Matches(Bitmap pose, Bitmap idle)
        {
            if (pose == idle) return true;
            if (pose.Size != idle.Size) return false;
            int[] a = Read(pose, Box), b = Read(idle, Box);
            int changed = 0;
            for (int i = 0; i < a.Length; i++)
            {
                if (Math.Abs((a[i] & 255) - (b[i] & 255)) > 12 ||
                    Math.Abs(((a[i] >> 8) & 255) - ((b[i] >> 8) & 255)) > 12)
                    if (++changed > a.Length / 100) return false;
            }
            return true;
        }

        public void Dispose()
        {
            if (Clean != null) Clean.Dispose();
            if (Iris != null) Iris.Dispose();
            if (Lids != null) Lids.Dispose();
        }
    }

    internal sealed class GlassCapriPlate : IDisposable
    {
        internal sealed class GlassCapriLayers : IDisposable
        {
            internal GlassImage Iris, Lids;
            internal RectangleF Box, IrisBox;
            internal GlassPath Clip;
            internal float TileW, TileH, GapX, GapY, VerticalTravel;

            internal RectangleF Shift(PointF gaze)
            {
                RectangleF at = IrisBox;
                at.Offset(gaze.X * Box.Width * .12f, gaze.Y * Box.Width * VerticalTravel);
                return at;
            }

            internal RectangleF Lid(int step)
            {
                return new RectangleF(step % GlassCapriEye.Across * TileW + GapX, step / GlassCapriEye.Across * TileH + GapY,
                    TileW - GapX * 2, TileH - GapY * 2);
            }

            internal void Draw(GlassCanvas g, PointF gaze, float blink)
            {
                int step = (int)Math.Round(blink * GlassCapriEye.Steps);
                if (step < GlassCapriEye.Steps)
                {
                    g.PushClip(Clip);
                    g.Image(Iris, Shift(gaze), 1);
                    g.Pop();
                }
                if (step > 0) g.Image(Lids, Box, Lid(step), 1);
            }

            public void Dispose()
            {
                if (Iris != null) Iris.Dispose();
                if (Lids != null) Lids.Dispose();
                IDisposable mask = Clip.Cache as IDisposable;
                if (mask != null) mask.Dispose();
                Clip.Cache = null;
            }
        }

        internal readonly GlassImage[] Face = new GlassImage[8], Split = new GlassImage[8];
        internal readonly GlassCapriLayers[] Eyes, SpeakingEyes;
        internal readonly float Width, Height;
        internal readonly Size Pixels;
        internal readonly RectangleF ImageBox;
        private readonly float zoom, dx, dy, densityX, densityY;

        internal GlassCapriPlate(HoloArt art, Rectangle face, GlassCapriEye[] eyes, GlassCapriEye[] speaking, bool[] aligned, Bitmap hand, GlassCapriCrop crop, Size pixels)
        {
            Width = crop == GlassCapriCrop.Card ? 100 : 438;
            Height = crop == GlassCapriCrop.Card ? 110 : 220;
            Pixels = pixels;
            densityX = pixels.Width / Width; densityY = pixels.Height / Height;
            RectangleF all = new RectangleF(0, 0, Width, Height);
            RectangleF covered = HoloInk.Cover(face.Size, all, .5f, crop == GlassCapriCrop.Card ? .42f : .38f);
            Bitmap idle = art.Pose(HoloPose.Idle);
            if (art.Pose(HoloPose.Speaking) == idle) covered = HoloInk.Fit(face.Size, all);
            zoom = covered.Width / face.Width;
            dx = covered.X - face.X * zoom; dy = covered.Y - face.Y * zoom;
            Rectangle region = Rectangle.Intersect(new Rectangle(Point.Empty, idle.Size), Rectangle.FromLTRB(
                (int)Math.Floor((-16 - dx) / zoom), (int)Math.Floor((-16 - dy) / zoom),
                (int)Math.Ceiling((Width + 16 - dx) / zoom), (int)Math.Ceiling((Height + 16 - dy) / zoom)));
            ImageBox = Map(region);
            Eyes = new GlassCapriLayers[eyes.Length];
            SpeakingEyes = new GlassCapriLayers[speaking.Length];
            try
            {
                for (int i = 0; i < eyes.Length; i++) Eyes[i] = Layers(eyes[i]);
                for (int i = 0; i < speaking.Length; i++) SpeakingEyes[i] = Layers(speaking[i]);
                for (int i = 0; i < Face.Length; i++)
                {
                    HoloPose which = (HoloPose)i;
                    Bitmap pose = art.Pose(which);
                    if (i != 0 && pose == idle) { Face[i] = Face[0]; Split[i] = Split[0]; continue; }
                    bool wave = hand != null && (which == HoloPose.Hand || which == HoloPose.SpeakingHand);
                    int offset = Math.Max(1, (int)Math.Round(densityX * Math.Min(1, Width / 352) * 3));
                    using (Bitmap area = pose.Clone(region, PixelFormat.Format32bppPArgb))
                    {
                        if (aligned[i])
                        {
                            using (Graphics clean = Graphics.FromImage(area))
                            {
                                clean.CompositingMode = CompositingMode.SourceCopy;
                                GlassCapriEye[] pair = GlassCapri.SpeakingPose(which) && speaking.Length == 2 ? speaking : eyes;
                                foreach (GlassCapriEye eye in pair) clean.DrawImageUnscaled(eye.Clean, eye.Box.X - region.X, eye.Box.Y - region.Y);
                            }
                        }
                        Face[i] = Resize(area, ImageBox.Width * densityX, ImageBox.Height * densityY);
                    }
                    if (wave) AddHand(Face[i].Bitmap, hand, crop);
                    Split[i] = Channels(Face[i].Bitmap, offset);
                }
            }
            catch { Dispose(); throw; }
        }

        internal GlassCapriLayers[] EyesAt(HoloPose pose)
        {
            return SpeakingEyes.Length == 2 && GlassCapri.SpeakingPose(pose) ? SpeakingEyes : Eyes;
        }

        private RectangleF Map(Rectangle r)
        {
            return new RectangleF(dx + r.X * zoom, dy + r.Y * zoom, r.Width * zoom, r.Height * zoom);
        }

        private GlassCapriLayers Layers(GlassCapriEye eye)
        {
            GlassCapriLayers layers = new GlassCapriLayers();
            layers.Box = Map(eye.Box);
            layers.IrisBox = Map(new Rectangle(eye.Box.Location, eye.Iris.Size));
            layers.VerticalTravel = eye.VerticalTravel;
            layers.Clip = eye.Shape.Placed(zoom, dx, dy);
            float sx = densityX * zoom, sy = densityY * zoom;
            layers.Iris = Resize(eye.Iris, eye.Iris.Width * sx, eye.Iris.Height * sy);
            layers.Lids = Resize(eye.Lids, eye.Lids.Width * sx, eye.Lids.Height * sy);
            layers.TileW = (float)layers.Lids.Width / GlassCapriEye.Across;
            layers.TileH = (float)layers.Lids.Height / GlassCapriEye.Across;
            layers.GapX = layers.TileW / (eye.Box.Width + 2); layers.GapY = layers.TileH / (eye.Box.Height + 2);
            return layers;
        }

        private static void Sampling(Graphics g)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
        }

        private static GlassImage Resize(Bitmap source, float width, float height)
        {
            int w = Math.Max(1, (int)Math.Ceiling(width)), h = Math.Max(1, (int)Math.Ceiling(height));
            Bitmap result = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(result))
            using (ImageAttributes edges = new ImageAttributes())
            {
                edges.SetWrapMode(WrapMode.TileFlipXY);
                Sampling(g);
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(source, new Rectangle(0, 0, w, h), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, edges);
            }
            return new GlassImage(result);
        }

        internal static Bitmap Hand(HoloArt art)
        {
            Bitmap wave = art.Pose(HoloPose.Hand), idle = art.Pose(HoloPose.Idle);
            if (wave == idle) return null;
            Rectangle far = Rectangle.FromLTRB(idle.Width / 2, idle.Height / 2, idle.Width, idle.Height);
            int[] raised = GlassCapriEye.Read(wave, far), rest = GlassCapriEye.Read(idle, far);
            int left = far.Width, top = far.Height, right = -1, bottom = -1;
            for (int i = 0; i < raised.Length; i++)
            {
                int a = raised[i], b = rest[i];
                if (Math.Abs((int)((uint)a >> 24) - (int)((uint)b >> 24)) < 12 &&
                    Math.Abs(((a >> 16) & 255) - ((b >> 16) & 255)) < 20 && Math.Abs((a & 255) - (b & 255)) < 20)
                { raised[i] = 0; continue; }
                int x = i % far.Width, y = i / far.Width;
                left = Math.Min(left, x); right = Math.Max(right, x);
                top = Math.Min(top, y); bottom = Math.Max(bottom, y);
            }
            if (right < left) return null;
            using (Bitmap found = GlassCapriEye.Picture(raised, far.Width, far.Height))
                return found.Clone(Rectangle.FromLTRB(left, top, right + 1, bottom + 1), PixelFormat.Format32bppPArgb);
        }

        private void AddHand(Bitmap target, Bitmap hand, GlassCapriCrop crop)
        {
            float h = Height * (crop == GlassCapriCrop.Card ? .42f : .58f);
            float w = h * hand.Width / hand.Height, bottom = crop == GlassCapriCrop.Card ? 96 : Height + 3;
            float sx = target.Width / ImageBox.Width, sy = target.Height / ImageBox.Height;
            using (Graphics g = Graphics.FromImage(target))
            {
                Sampling(g);
                g.DrawImage(hand, new RectangleF((Width - w - 2 - ImageBox.X) * sx, (bottom - h - ImageBox.Y) * sy, w * sx, h * sy));
            }
        }

        private static GlassImage Channels(Bitmap pose, int offset)
        {
            int w = pose.Width, h = pose.Height;
            int[] px = GlassCapriEye.Read(pose, new Rectangle(0, 0, w, h)), split = new int[px.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int red = px[y * w + Math.Min(w - 1, x + offset)], cyan = px[y * w + Math.Max(0, x - offset)];
                    int a = (int)((uint)red >> 24), b = (int)((uint)cyan >> 24), alpha = Math.Max(a, b);
                    if (alpha == 0) continue;
                    int r = ((red >> 16) & 255) * a / alpha, g = ((cyan >> 8) & 255) * b / alpha;
                    split[y * w + x] = (alpha << 24) | (r << 16) | (g << 8) | ((cyan & 255) * b / alpha);
                }
            return new GlassImage(GlassCapriEye.Picture(split, w, h));
        }

        public void Dispose()
        {
            for (int i = Face.Length - 1; i >= 0; i--)
            {
                if (Face[i] != null && (i == 0 || Face[i] != Face[0])) Face[i].Dispose();
                if (Split[i] != null && (i == 0 || Split[i] != Split[0])) Split[i].Dispose();
            }
            foreach (GlassCapriLayers eye in Eyes) if (eye != null) eye.Dispose();
            foreach (GlassCapriLayers eye in SpeakingEyes) if (eye != null) eye.Dispose();
        }
    }
}
