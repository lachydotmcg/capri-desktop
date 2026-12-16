using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;

namespace CapriDesktop
{
    internal sealed class HoloView
    {
        internal bool InCall, Speaking, Thinking, Listening, TalkOn, CanTalk, Muted, CanMute, CanEnd;
        internal bool Motion = true, Captions = true;
        internal bool CanCamera, CameraOn;
        internal string Caption, CallName;
        internal TimeSpan Elapsed;
        internal HoloPose? Expression;
    }

    internal enum HoloPose { Idle, Speaking, Thinking, Bored, Hand, Angry, Sad, SpeakingHand }

    internal sealed class HoloArt : IDisposable
    {
        internal const int Fps = 30;
        private Bitmap idle, speaking, thinking, opening;
        private readonly Func<string, Stream> open;
        private readonly Dictionary<HoloPose, Bitmap> expressions = new Dictionary<HoloPose, Bitmap>();
        private ZipArchive intro;
        private int shown = -1;
        private readonly bool still;

        internal HoloArt(Assembly source, bool withOpening = true) : this(delegate(string name) { return Open(source, name); }, withOpening) { }

        internal HoloArt(Func<string, Stream> open, bool withOpening = true)
        {
            this.open = open;
            try
            {
                idle = LoadPose(open, "idle");
                speaking = LoadPose(open, "speaking");
                thinking = LoadPose(open, "thinking");
                if (withOpening)
                {
                    Stream frames = open("intro-30.zip");
                    try { intro = new ZipArchive(frames, ZipArchiveMode.Read); }
                    catch { frames.Dispose(); throw; }
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        // Her Holocall, or while a companion is worn its face.png held still in every pose, with no opening, on a clear frame
        // her pictures' size. A companion with no face.png is just the frame.
        internal static HoloArt Worn()
        {
            return CompanionArt.Hers ? new HoloArt(typeof(HoloArt).Assembly) : new HoloArt(CompanionArt.Face());
        }

        private HoloArt(Bitmap face)
        {
            still = true;
            idle = new Bitmap(1920, 1080, PixelFormat.Format32bppPArgb);
            if (face == null) return;
            using (face)
            using (Graphics canvas = Graphics.FromImage(idle))
            {
                canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;
                canvas.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float side = idle.Height;
                canvas.DrawImage(face, new RectangleF((idle.Width - side) / 2, 0, side, side));
            }
        }

        private static Stream Open(Assembly source, string name)
        {
            Stream found = source.GetManifestResourceStream("Capri.Holo." + name);
            if (found == null) throw new InvalidDataException("Missing Holocall art " + name + ".");
            return found;
        }

        private static Bitmap LoadPose(Func<string, Stream> open, string pose)
        {
            using (Stream image = open(pose + ".png")) return Decode(image);
        }

        private static Bitmap Decode(Stream stream)
        {
            using (Image image = Image.FromStream(stream, false, false))
            {
                Bitmap copy = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppPArgb);
                using (Graphics canvas = Graphics.FromImage(copy))
                {
                    canvas.CompositingMode = CompositingMode.SourceCopy;
                    canvas.DrawImage(image, 0, 0, image.Width, image.Height);
                }
                return copy;
            }
        }

        internal int IntroFrames { get { return intro == null ? 0 : intro.Entries.Count; } }

        internal double IntroSeconds { get { return IntroFrames / (double)Fps; } }

        internal Bitmap Pose(HoloPose pose)
        {
            if (pose == HoloPose.Idle || still) return idle;
            if (pose == HoloPose.Speaking) return speaking;
            if (pose == HoloPose.Thinking) return thinking;
            Bitmap frame;
            if (expressions.TryGetValue(pose, out frame)) return frame;
            if (pose == HoloPose.Hand || pose == HoloPose.SpeakingHand)
            {
                Bitmap face = pose == HoloPose.SpeakingHand ? speaking : idle;
                using (Bitmap hand = LoadPose(open, "hand"))
                {
                    frame = new Bitmap(face.Width, face.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics canvas = Graphics.FromImage(frame))
                    {
                        canvas.DrawImageUnscaled(face, 0, 0);
                        canvas.DrawImageUnscaled(hand, 0, 0);
                    }
                }
            }
            else frame = LoadPose(open, pose.ToString().ToLowerInvariant());
            expressions.Add(pose, frame);
            return frame;
        }

        internal Bitmap Pose(HoloView view) { return Pose(HoloInk.PoseOf(view, 0)); }

        internal byte[] IntroJpeg(int index)
        {
            if (intro == null || index < 0 || index >= IntroFrames) return null;
            ZipArchiveEntry entry = intro.GetEntry(index.ToString("D3", CultureInfo.InvariantCulture) + ".jpg");
            if (entry == null) return null;
            using (Stream frame = entry.Open())
            using (MemoryStream copy = new MemoryStream())
            {
                frame.CopyTo(copy);
                return copy.ToArray();
            }
        }

        internal Bitmap Opening(double elapsed)
        {
            if (intro == null || elapsed < 0 || elapsed >= IntroSeconds) { ClearOpening(); return null; }
            int want = Math.Min(IntroFrames - 1, (int)(elapsed * Fps));
            if (want != shown)
            {
                byte[] jpeg = IntroJpeg(want);
                if (jpeg == null) return opening;
                Bitmap next;
                using (MemoryStream frame = new MemoryStream(jpeg)) next = Decode(frame);
                ClearOpening();
                opening = next;
                shown = want;
            }
            return opening;
        }

        private void ClearOpening()
        {
            if (opening != null) opening.Dispose();
            opening = null;
            shown = -1;
        }

        public void Dispose()
        {
            ClearOpening();
            if (intro != null) { intro.Dispose(); intro = null; }
            if (idle != null) { idle.Dispose(); idle = null; }
            if (speaking != null) { speaking.Dispose(); speaking = null; }
            if (thinking != null) { thinking.Dispose(); thinking = null; }
            foreach (Bitmap expression in expressions.Values) expression.Dispose();
            expressions.Clear();
        }
    }

    internal enum HoloAction { None, Exit, Talk, Type, Mic, FullSize, Camera, End }

    internal sealed class HoloScene
    {
        internal HoloView View = new HoloView();
        internal Image Face, Opening;
        internal float OpeningShare, Reveal = 1;
        internal double Time;
        internal int Glitch;
        internal HoloAction Hover;
        internal float ChipShare;
    }

    internal static class HoloInk
    {
        internal const int Width = 376, Height = 302;
        internal static readonly Rectangle Portrait = new Rectangle(12, 34, 352, 220);
        internal const float FocusX = 0.3f, FocusY = 0f;

        internal static readonly Color Rose = Color.FromArgb(248, 14, 64);
        internal static readonly Color Green = Color.FromArgb(5, 248, 103);
        internal static readonly Color Speaker = Color.FromArgb(255, 84, 92);
        internal static readonly Color Spoken = Color.FromArgb(98, 236, 244);
        internal static readonly Color Chalk = Color.FromArgb(238, 241, 246);
        internal static readonly Color Quiet = Color.FromArgb(178, 188, 204);
        internal static readonly Color Glass = Color.FromArgb(70, 8, 10, 18);
        internal static readonly Color Stage = Color.FromArgb(11, 12, 20);

        internal static Func<string, FontFamily> Family = delegate(string role) { return null; };

        private static readonly HoloAction[] Keys = { HoloAction.Talk, HoloAction.Type, HoloAction.Mic, HoloAction.FullSize };

        internal static HoloPose PoseOf(HoloView view, double time)
        {
            if (view.Expression.HasValue)
                return view.Expression == HoloPose.Hand && view.Speaking && Flap(time) ? HoloPose.SpeakingHand : view.Expression.Value;
            if (view.Speaking) return Flap(time) ? HoloPose.Speaking : HoloPose.Idle;
            return view.Thinking ? HoloPose.Thinking : HoloPose.Idle;
        }

        internal static bool Flap(double time)
        {
            int beat = (int)Math.Floor(time * 7.5);
            return beat % 5 != 3 && beat % 2 == 0 || beat % 7 == 1;
        }

        private static Font MakeFont(string role, float pixels, FontStyle style)
        {
            FontFamily family = null;
            try { family = Family(role); }
            catch (Exception) { family = null; }
            if (family != null)
            {
                try { return new Font(family, pixels, style, GraphicsUnit.Pixel); }
                catch (ArgumentException) { }
            }
            string fallback = role == "mono" ? "Consolas" : role == "title" || role == "subtitle" ? "Bahnschrift SemiBold SemiConden" : "Bahnschrift SemiCondensed";
            try { return new Font(fallback, pixels, style, GraphicsUnit.Pixel); }
            catch (ArgumentException) { return new Font(FontFamily.GenericSansSerif, pixels, style, GraphicsUnit.Pixel); }
        }

        internal static RectangleF Cover(Size source, RectangleF bounds, float focusX, float focusY)
        {
            float scale = Math.Max(bounds.Width / source.Width, bounds.Height / source.Height);
            float w = source.Width * scale, h = source.Height * scale;
            return new RectangleF(bounds.X + (bounds.Width - w) * focusX, bounds.Y + (bounds.Height - h) * focusY, w, h);
        }

        internal static RectangleF Fit(Size source, RectangleF bounds)
        {
            float scale = Math.Min(bounds.Width / source.Width, bounds.Height / source.Height);
            float w = source.Width * scale, h = source.Height * scale;
            return new RectangleF(bounds.X + (bounds.Width - w) / 2, bounds.Y + (bounds.Height - h) / 2, w, h);
        }

        internal static Bitmap Scaled(Image source, Size size, bool cover)
        {
            Bitmap result = new Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height), PixelFormat.Format32bppPArgb);
            using (Graphics canvas = Graphics.FromImage(result))
            {
                canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;
                canvas.PixelOffsetMode = PixelOffsetMode.HighQuality;
                canvas.CompositingQuality = CompositingQuality.HighQuality;
                RectangleF all = new RectangleF(0, 0, result.Width, result.Height);
                canvas.DrawImage(source, cover ? Cover(source.Size, all, FocusX, FocusY) : Fit(source.Size, all));
            }
            return result;
        }

        internal static RectangleF Unit(Rectangle box, float scale)
        {
            return new RectangleF(box.X * scale, box.Y * scale, box.Width * scale, box.Height * scale);
        }

        internal static Size CompactSize(float scale)
        {
            return new Size((int)Math.Ceiling(Width * scale), (int)Math.Ceiling(Height * scale));
        }

        internal static Size FaceSize(float scale)
        {
            return new Size((int)Math.Round(Portrait.Width * scale), (int)Math.Round(Portrait.Height * scale));
        }

        private static void Prepare(Graphics graphics)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
        }

        internal static void DrawCompact(Graphics graphics, float scale, HoloScene scene)
        {
            Prepare(graphics);
            if (GlassLook.On) { DrawCompactGlass(graphics, scale, scene); return; }
            HoloView view = scene.View;
            RectangleF face = Unit(Portrait, scale);
            float reveal = Math.Max(0, Math.Min(1, scene.Reveal));

            using (SolidBrush glass = new SolidBrush(Glass)) graphics.FillRectangle(glass, face);
            DrawFace(graphics, face, scene, scale);
            Scanlines(graphics, face, scale, scene.Time, view.Motion);
            if (view.Captions && !string.IsNullOrWhiteSpace(view.Caption)) DrawCaption(graphics, face, view.Caption, 14 * scale, scale);

            float arm = 24 * scale * Ease(reveal);
            RectangleF frame = RectangleF.Inflate(face, 6 * scale, 6 * scale);
            float stroke = Math.Max(1.5f, 2 * scale);
            Bracket(graphics, frame.Left, frame.Top, 1, 1, arm, stroke, Rose);
            Bracket(graphics, frame.Right, frame.Top, -1, 1, arm, stroke, Green);
            Bracket(graphics, frame.Left, frame.Bottom, 1, -1, arm, stroke, Green);
            Bracket(graphics, frame.Right, frame.Bottom, -1, -1, arm, stroke, Rose);

            using (Font mono = MakeFont("mono", 12.5f * scale, FontStyle.Regular))
            using (Font title = MakeFont("title", 15 * scale, FontStyle.Regular))
            {
                float rowY = 9 * scale, rowH = 18 * scale;
                Color dot = view.Speaking ? Rose : view.Listening ? Green : view.InCall ? Spoken : Quiet;
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(70, dot)))
                    graphics.FillEllipse(glow, 11 * scale, rowY + rowH / 2 - 6 * scale, 12 * scale, 12 * scale);
                using (SolidBrush core = new SolidBrush(dot))
                    graphics.FillEllipse(core, 14 * scale, rowY + rowH / 2 - 3 * scale, 6 * scale, 6 * scale);
                float right = ActionBox(HoloAction.Exit, scale, false, Size.Empty).Left - 6 * scale;
                string name = Reveal(Label(graphics, title, mono, scale), reveal * 1.6f);
                SizeF named = Write(graphics, name, title, Chalk, new PointF(26 * scale, rowY), rowH);
                string tag = Reveal(view.InCall ? "// HOLOCALL" : "// HOLO", reveal * 1.3f - 0.3f);
                Write(graphics, tag, mono, Quiet, new PointF(26 * scale + named.Width + 6 * scale, rowY), rowH);

                if (view.InCall)
                {
                    string clock = Clock(view.Elapsed);
                    SizeF size = graphics.MeasureString(clock, mono, PointF.Empty, StringFormat.GenericTypographic);
                    Write(graphics, clock, mono, Chalk, new PointF(right - size.Width, rowY), rowH);
                }

                RectangleF exitBox = ActionBox(HoloAction.Exit, scale, false, Size.Empty);
                using (SolidBrush hit = new SolidBrush(Color.FromArgb(1, Color.Black))) graphics.FillRectangle(hit, exitBox);
                DrawGlyph(graphics, HoloAction.Exit, exitBox, scene.Hover == HoloAction.Exit ? Speaker : Quiet, view);

                float baseY = (Portrait.Bottom + 12) * scale;
                string status = StatusOf(view);
                if (view.InCall && !string.IsNullOrEmpty(view.CallName)) status += "  " + view.CallName.ToUpperInvariant();
                float statusRight = ActionBox(Keys[0], scale, false, Size.Empty).Left - 10 * scale;
                WriteClipped(graphics, status, mono, Quiet, new RectangleF(14 * scale, baseY, statusRight - 14 * scale, 30 * scale));
            }

            foreach (HoloAction key in Keys)
            {
                RectangleF box = ActionBox(key, scale, false, Size.Empty);
                bool available = ActionAvailable(key, view);
                // Keep the padded hit target solid to Windows while drawing only the glyph.
                if (available)
                    using (SolidBrush hit = new SolidBrush(Color.FromArgb(1, Color.Black))) graphics.FillRectangle(hit, box);
                Color ink = !available ? Color.FromArgb(120, Quiet) : key == HoloAction.Mic && view.Muted ? Speaker
                    : key == HoloAction.Talk && view.TalkOn ? Green : scene.Hover == key ? Spoken : Chalk;
                DrawGlyph(graphics, key, box, ink, view);
            }
        }


        private static void DrawCompactGlass(Graphics graphics, float scale, HoloScene scene)
        {
            HoloView view = scene.View;
            RectangleF face = Unit(Portrait, scale);
            float reveal = Math.Max(0, Math.Min(1, scene.Reveal));

            using (SolidBrush tint = new SolidBrush(Color.FromArgb(78, 34, 14, 20))) graphics.FillRectangle(tint, face);
            DrawFace(graphics, face, scene, scale);
            Scanlines(graphics, face, scale, scene.Time, view.Motion);
            if (view.Captions && !string.IsNullOrWhiteSpace(view.Caption)) DrawCaption(graphics, face, view.Caption, 14 * scale, scale);

            float arm = 24 * scale * Ease(reveal);
            RectangleF frame = RectangleF.Inflate(face, 6 * scale, 6 * scale);
            float stroke = Math.Max(1.5f, 2 * scale);
            Bracket(graphics, frame.Left, frame.Top, 1, 1, arm, stroke, GlassLook.Border);
            Bracket(graphics, frame.Right, frame.Top, -1, 1, arm, stroke, GlassLook.Border);
            Bracket(graphics, frame.Left, frame.Bottom, 1, -1, arm, stroke, GlassLook.Border);
            Bracket(graphics, frame.Right, frame.Bottom, -1, -1, arm, stroke, GlassLook.Border);
            if (arm > 4 * scale)
                using (Pen hot = new Pen(view.Speaking ? GlassLook.Cyan : GlassLook.Red, stroke))
                {
                    graphics.DrawLine(hot, frame.Left + arm + 4 * scale, frame.Top, frame.Left + arm + 14 * scale, frame.Top);
                    graphics.DrawLine(hot, frame.Right - arm - 4 * scale, frame.Bottom, frame.Right - arm - 14 * scale, frame.Bottom);
                }

            Font mono = GlassLook.Mono(12.5f * scale), title = GlassLook.Title(15 * scale), label = GlassLook.Label(12.5f * scale);
            RectangleF exitBox = ActionBox(HoloAction.Exit, scale, false, Size.Empty);
            float track = 1.6f * scale, rowY = 9 * scale, rowH = 18 * scale, right = exitBox.Left - 6 * scale;
            RectangleF row = new RectangleF(0, rowY, right, rowH);
            string clock = view.InCall ? Clock(view.Elapsed) : "";
            float clockW = view.InCall ? GlassLook.Measure(graphics, clock, mono) : 0;
            string tag = view.InCall ? "HOLOCALL" : "HOLO";
            float tagW = GlassLook.Measure(graphics, tag, label, track);
            float room = right - 14 * scale - tagW - clockW - 38 * scale;
            string name = CallInk.Name(graphics, title, Math.Max(20 * scale, room));
            name = Reveal((name ?? "").ToUpperInvariant(), reveal * 1.6f);
            float x = 14 * scale;
            float nameW = GlassLook.Measure(graphics, name, title, 1.2f * scale);
            GlassLook.Text(graphics, name, title, new RectangleF(x, rowY, nameW + 4 * scale, rowH), GlassLook.Ink, StringAlignment.Near, 1.2f * scale);
            x += nameW + 10 * scale;
            string shownTag = Reveal(tag, reveal * 1.3f - 0.3f);
            if (shownTag.Length > 0)
            {
                using (Pen bar = new Pen(Color.FromArgb(170, GlassLook.Border), Math.Max(1, scale)))
                    graphics.DrawLine(bar, x, rowY + 3 * scale, x, rowY + rowH - 3 * scale);
                GlassLook.Text(graphics, shownTag, label, new RectangleF(x + 8 * scale, rowY, tagW + 4 * scale, rowH), GlassLook.Dim, StringAlignment.Near, track);
            }
            if (view.InCall)
                GlassLook.Text(graphics, clock, mono, new RectangleF(right - clockW - 4 * scale, rowY, clockW + 6 * scale, rowH), view.Speaking ? GlassLook.Cyan : GlassLook.White, StringAlignment.Near);

            using (SolidBrush hit = new SolidBrush(Color.FromArgb(1, Color.Black))) graphics.FillRectangle(hit, exitBox);
            bool exitHover = scene.Hover == HoloAction.Exit;
            Color exitInk = exitHover ? GlassLook.Red : GlassLook.Ink;
            Color exitRim = exitHover ? GlassLook.Red : Color.FromArgb(200, GlassLook.Border);
            RectangleF exitChip = RectangleF.Inflate(exitBox, -1f * scale, -1f * scale);
            using (GraphicsPath shape = GlassLook.Cut(exitChip, 0, 0, 5 * scale, 0))
            {
                using (SolidBrush fill = new SolidBrush(exitHover ? Color.FromArgb(230, 54, 16, 22) : Color.FromArgb(215, 30, 12, 17))) graphics.FillPath(fill, shape);
                using (Pen line = new Pen(exitRim, Math.Max(1, scale))) graphics.DrawPath(line, shape);
            }
            DrawGlyph(graphics, HoloAction.Exit, exitBox, exitInk, view);

            float baseY = (Portrait.Bottom + 12) * scale;
            string status = StatusOf(view);
            if (view.InCall && !string.IsNullOrEmpty(view.CallName)) status += "  " + view.CallName.ToUpperInvariant();
            float statusRight = ActionBox(Keys[0], scale, false, Size.Empty).Left - 10 * scale;
            Color statusInk = view.Muted ? GlassLook.Red : view.Speaking || view.Listening ? GlassLook.Cyan : GlassLook.Dim;
            GlassLook.Text(graphics, status, label, new RectangleF(14 * scale, baseY, Math.Max(0, statusRight - 14 * scale), 30 * scale), statusInk, StringAlignment.Near, track);

            foreach (HoloAction key in Keys)
            {
                RectangleF box = ActionBox(key, scale, false, Size.Empty);
                bool available = ActionAvailable(key, view);
                if (available)
                    using (SolidBrush hit = new SolidBrush(Color.FromArgb(1, Color.Black))) graphics.FillRectangle(hit, box);
                bool lit = key == HoloAction.Talk && view.TalkOn || key == HoloAction.Camera && view.CameraOn;
                bool hover = scene.Hover == key && available;
                bool muted = key == HoloAction.Mic && view.Muted;
                Color ink = !available ? Color.FromArgb(130, GlassLook.Faint) : muted ? GlassLook.Red : lit || hover ? GlassLook.Cyan : GlassLook.Ink;
                Color rim = !available ? Color.FromArgb(70, GlassLook.Border) : muted ? GlassLook.Red : lit || hover ? GlassLook.Cyan : Color.FromArgb(200, GlassLook.Border);
                RectangleF chip = RectangleF.Inflate(box, -1.5f * scale, -1.5f * scale);
                using (GraphicsPath shape = GlassLook.Cut(chip, 0, 0, 6 * scale, 0))
                {
                    using (SolidBrush fill = new SolidBrush(lit ? Color.FromArgb(215, 14, 44, 50) : hover ? Color.FromArgb(225, 22, 36, 42) : Color.FromArgb(215, 30, 12, 17))) graphics.FillPath(fill, shape);
                    using (Pen line = new Pen(rim, Math.Max(1, scale))) graphics.DrawPath(line, shape);
                }
                DrawGlyph(graphics, key, box, ink, view);
            }
        }

        private static void GlassExit(Graphics graphics, RectangleF chip, float unit, int alpha, bool hot)
        {
            Color rim = hot ? GlassLook.Cyan : GlassLook.Border;
            using (GraphicsPath shape = GlassLook.Cut(chip, 0, 0, 10 * unit, 0))
            {
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(alpha * (hot ? 235 : 210) / 255, 30, 12, 17))) graphics.FillPath(fill, shape);
                using (Pen line = new Pen(Color.FromArgb(alpha, rim), Math.Max(1, unit))) graphics.DrawPath(line, shape);
            }
            Color corner = Color.FromArgb(alpha, hot ? GlassLook.Cyan : GlassLook.Red);
            Bracket(graphics, chip.Left - 3 * unit, chip.Top - 3 * unit, 1, 1, 8 * unit, Math.Max(1.5f, 2 * unit), corner);
            Bracket(graphics, chip.Right + 3 * unit, chip.Bottom + 3 * unit, -1, -1, 8 * unit, Math.Max(1.5f, 2 * unit), corner);
            GlassLook.Text(graphics, "EXIT FULL SIZE  \u00b7  ESC", GlassLook.Label(15 * unit), chip, Color.FromArgb(alpha, hot ? GlassLook.Cyan : GlassLook.Ink), StringAlignment.Center, 1.6f * unit);
        }

        internal static void DrawFull(Graphics graphics, Size bounds, HoloScene scene)
        {
            Prepare(graphics);
            float unit = Math.Max(1f, bounds.Height / 1080f);
            RectangleF screen = new RectangleF(0, 0, bounds.Width, bounds.Height);
            DrawFace(graphics, screen, scene, unit);
            HoloView view = scene.View;
            bool glass = GlassLook.On;
            if (view.Captions && !string.IsNullOrWhiteSpace(view.Caption))
            {
                float width = Math.Min(bounds.Width - 80 * unit, 1200 * unit);
                RectangleF strip = new RectangleF((bounds.Width - width) / 2, bounds.Height - 170 * unit, width, 120 * unit);
                DrawCaption(graphics, strip, view.Caption, 34 * unit, unit);
            }
            if (scene.ChipShare > 0.01f)
            {
                RectangleF chip = ActionBox(HoloAction.Exit, unit, true, bounds);
                int alpha = (int)(255 * Math.Min(1, scene.ChipShare));
                bool hot = scene.Hover == HoloAction.Exit;
                if (glass) { GlassExit(graphics, chip, unit, alpha, hot); return; }
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(alpha * (hot ? 235 : 200) / 255, 8, 9, 16))) graphics.FillRectangle(fill, chip);
                using (Pen edge = new Pen(Color.FromArgb(alpha, hot ? Rose : Color.FromArgb(70, 80, 100)), Math.Max(1, unit)))
                    graphics.DrawRectangle(edge, chip.X + 0.5f, chip.Y + 0.5f, chip.Width - 1, chip.Height - 1);
                Bracket(graphics, chip.Left - 3 * unit, chip.Top - 3 * unit, 1, 1, 8 * unit, Math.Max(1.5f, 2 * unit), Color.FromArgb(alpha, Rose));
                Bracket(graphics, chip.Right + 3 * unit, chip.Bottom + 3 * unit, -1, -1, 8 * unit, Math.Max(1.5f, 2 * unit), Color.FromArgb(alpha, Green));
                using (Font mono = MakeFont("mono", 14 * unit, FontStyle.Regular))
                using (StringFormat centre = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                using (SolidBrush ink = new SolidBrush(Color.FromArgb(alpha, Chalk)))
                    graphics.DrawString("EXIT FULL SIZE  ·  ESC", mono, ink, chip, centre);
            }
        }

        private static void DrawFace(Graphics graphics, RectangleF box, HoloScene scene, float scale)
        {
            GraphicsState saved = graphics.Save();
            try
            {
                graphics.SetClip(box);
                float opening = Math.Max(0, Math.Min(1, scene.OpeningShare));
                if (scene.Face != null && opening < 1)
                {
                    RectangleF at = new RectangleF(box.X, box.Y, scene.Face.Width, scene.Face.Height);
                    if (Math.Abs(at.Width - box.Width) > 1 || Math.Abs(at.Height - box.Height) > 1)
                        at = Cover(scene.Face.Size, box, FocusX, FocusY);
                    Blit(graphics, scene.Face, at, 1 - opening);
                    if (scene.Glitch > 0) Glitch(graphics, scene.Face, at, box, scene.Glitch, scale);
                }
                if (scene.Opening != null && opening > 0)
                {
                    graphics.InterpolationMode = InterpolationMode.Bilinear;
                    RectangleF at = Cover(scene.Opening.Size, box, FocusX, FocusY);
                    Blit(graphics, scene.Opening, at, opening);
                }
            }
            finally { graphics.Restore(saved); }
        }

        private static void Blit(Graphics graphics, Image image, RectangleF at, float alpha)
        {
            if (alpha <= 0.01f) return;
            bool exact = Math.Abs(at.Width - image.Width) < 0.5f && Math.Abs(at.Height - image.Height) < 0.5f;
            if (alpha >= 0.99f)
            {
                if (exact) graphics.DrawImageUnscaled(image, (int)Math.Round(at.X), (int)Math.Round(at.Y));
                else graphics.DrawImage(image, at);
                return;
            }
            using (ImageAttributes fade = new ImageAttributes())
            {
                fade.SetColorMatrix(new ColorMatrix { Matrix33 = alpha });
                graphics.DrawImage(image, Rectangle.Round(at), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, fade);
            }
        }

        private static void Glitch(Graphics graphics, Image face, RectangleF at, RectangleF box, int seed, float scale)
        {
            Random random = new Random(seed);
            float sx = face.Width / at.Width, sy = face.Height / at.Height;
            for (int i = 0; i < 3; i++)
            {
                float y = box.Top + (float)random.NextDouble() * box.Height * 0.9f;
                float h = (3 + (float)random.NextDouble() * 12) * scale;
                float shift = ((float)random.NextDouble() * 2 - 1) * 12 * scale;
                RectangleF source = new RectangleF((box.Left - at.Left) * sx, (y - at.Top) * sy, box.Width * sx, h * sy);
                graphics.DrawImage(face, new RectangleF(box.Left + shift, y, box.Width, h), source, GraphicsUnit.Pixel);
            }
            float line = box.Top + (float)random.NextDouble() * box.Height;
            using (SolidBrush ink = new SolidBrush(Color.FromArgb(150, random.Next(2) == 0 ? Green : Rose)))
                graphics.FillRectangle(ink, box.Left, line, box.Width, Math.Max(1, scale));
        }

        private static void Scanlines(Graphics graphics, RectangleF box, float scale, double time, bool motion)
        {
            float step = Math.Max(2, 3 * scale);
            using (SolidBrush line = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
                for (float y = box.Top; y < box.Bottom; y += step) graphics.FillRectangle(line, box.Left, y, box.Width, Math.Max(1, (float)Math.Floor(scale)));
            if (!motion) return;
            float band = 30 * scale;
            float travel = box.Height + band * 2;
            float y0 = box.Top - band + (float)((time * 38 * scale) % travel);
            RectangleF glow = new RectangleF(box.Left, y0, box.Width, band);
            RectangleF shown = RectangleF.Intersect(glow, box);
            if (shown.Height <= 1) return;
            using (LinearGradientBrush sweep = new LinearGradientBrush(new RectangleF(glow.X, glow.Y - 1, glow.Width, glow.Height + 2),
                Color.FromArgb(0, 5, 248, 103), Color.FromArgb(26, 5, 248, 103), LinearGradientMode.Vertical))
                graphics.FillRectangle(sweep, shown);
        }

        private static void DrawCaption(Graphics graphics, RectangleF stage, string text, float pixels, float scale)
        {
            bool glass = GlassLook.On;
            Font made = glass ? null : MakeFont("subtitle", pixels, FontStyle.Regular);
            Font words = glass ? GlassLook.Semi(pixels * 1.12f) : made;
            using (made)
            using (StringFormat tight = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap })
            {
                float space = graphics.MeasureString("a a", words, PointF.Empty, tight).Width - graphics.MeasureString("aa", words, PointF.Empty, tight).Width;
                float limit = stage.Width - 28 * scale;
                List<string> body = new List<string>(text.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries));
                bool cut = false;
                List<List<string>> lines = SubtitleLines(graphics, words, tight, space, limit, body, cut);
                while (lines.Count > 2 && body.Count > 1)
                {
                    body.RemoveAt(0);
                    cut = true;
                    lines = SubtitleLines(graphics, words, tight, space, limit, body, cut);
                }
                float rowH = graphics.MeasureString("Ag", words).Height * 1.02f;
                float widest = 0;
                foreach (List<string> line in lines) widest = Math.Max(widest, LineWidth(graphics, words, tight, space, line));
                widest = Math.Min(widest, limit);
                float padX = 10 * scale, padY = 3 * scale;
                float height = rowH * lines.Count + padY * 2;
                RectangleF well = new RectangleF(stage.Left + (stage.Width - widest) / 2 - padX, stage.Bottom - height - 12 * scale, widest + padX * 2, height);
                using (SolidBrush fill = new SolidBrush(glass ? Color.FromArgb(130, 20, 8, 12) : Color.FromArgb(120, 4, 6, 10))) graphics.FillRectangle(fill, well);
                float lift = Math.Max(1, pixels / 16);
                using (SolidBrush shade = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
                using (SolidBrush name = new SolidBrush(glass ? GlassLook.Coral : Speaker))
                using (SolidBrush said = new SolidBrush(glass ? GlassLook.Cyan : Spoken))
                    for (int row = 0; row < lines.Count; row++)
                    {
                        float x = stage.Left + (stage.Width - LineWidth(graphics, words, tight, space, lines[row])) / 2;
                        float y = well.Top + padY + rowH * row;
                        for (int i = 0; i < lines[row].Count; i++)
                        {
                            string word = lines[row][i];
                            graphics.DrawString(word, words, shade, new PointF(x + lift, y + lift), tight);
                            graphics.DrawString(word, words, row == 0 && i == 0 ? name : said, new PointF(x, y), tight);
                            x += graphics.MeasureString(word, words, PointF.Empty, tight).Width + space;
                        }
                    }
            }
        }

        // Her name over the compact Holocall, or the worn companion's, stopping short of the tag, call clock and close button.
        internal static string Label(Graphics graphics, Font title, Font mono, float scale)
        {
            float room = ActionBox(HoloAction.Exit, scale, false, Size.Empty).Left - 6 * scale - 44 * scale - graphics.MeasureString("// HOLOCALL", mono, PointF.Empty, StringFormat.GenericTypographic).Width
                - graphics.MeasureString("00:00:00", mono, PointF.Empty, StringFormat.GenericTypographic).Width;
            return CallInk.Name(graphics, title, room);
        }

        internal static string Label(Graphics graphics, float scale)
        {
            using (Font mono = MakeFont("mono", 12.5f * scale, FontStyle.Regular))
            using (Font title = MakeFont("title", 15 * scale, FontStyle.Regular))
                return Label(graphics, title, mono, scale);
        }

        internal static string SubtitleLead { get { return CompanionPack.Name + ":"; } }

        private static List<List<string>> SubtitleLines(Graphics graphics, Font font, StringFormat tight, float space, float limit, List<string> body, bool cut)
        {
            List<string> all = new List<string>();
            all.Add(SubtitleLead);
            for (int i = 0; i < body.Count; i++) all.Add(i == 0 && cut ? "\u2026" + body[i] : body[i]);
            List<List<string>> lines = new List<List<string>>();
            List<string> current = new List<string>();
            float used = 0;
            foreach (string word in all)
            {
                float width = graphics.MeasureString(word, font, PointF.Empty, tight).Width;
                if (current.Count > 0 && used + space + width > limit)
                {
                    lines.Add(current);
                    current = new List<string>();
                    used = 0;
                }
                used += (current.Count > 0 ? space : 0) + width;
                current.Add(word);
            }
            if (current.Count > 0) lines.Add(current);
            return lines;
        }

        private static float LineWidth(Graphics graphics, Font font, StringFormat tight, float space, List<string> line)
        {
            float width = 0;
            for (int i = 0; i < line.Count; i++) width += graphics.MeasureString(line[i], font, PointF.Empty, tight).Width + (i > 0 ? space : 0);
            return width;
        }

        private static float Ease(float t) { return 1 - (1 - t) * (1 - t) * (1 - t); }

        private static string Reveal(string text, float share)
        {
            if (share >= 1) return text;
            if (share <= 0) return "";
            return text.Substring(0, Math.Max(0, Math.Min(text.Length, (int)Math.Ceiling(text.Length * share))));
        }

        private static void Bracket(Graphics graphics, float x, float y, int horizontal, int vertical, float arm, float stroke, Color colour)
        {
            if (arm < 1) return;
            using (Pen pen = new Pen(colour, stroke) { StartCap = LineCap.Square, EndCap = LineCap.Square, LineJoin = LineJoin.Miter })
                graphics.DrawLines(pen, new[] { new PointF(x, y + vertical * arm), new PointF(x, y), new PointF(x + horizontal * arm, y) });
        }

        private static SizeF Write(Graphics graphics, string text, Font font, Color ink, PointF at, float rowHeight)
        {
            if (string.IsNullOrEmpty(text)) return SizeF.Empty;
            SizeF size = graphics.MeasureString(text, font, PointF.Empty, StringFormat.GenericTypographic);
            PointF spot = new PointF(at.X, at.Y + (rowHeight - size.Height) / 2);
            float lift = Math.Max(1, font.Size / 12);
            using (SolidBrush shade = new SolidBrush(Color.FromArgb(170, 4, 5, 10)))
                graphics.DrawString(text, font, shade, new PointF(spot.X + lift, spot.Y + lift), StringFormat.GenericTypographic);
            using (SolidBrush brush = new SolidBrush(ink))
                graphics.DrawString(text, font, brush, spot, StringFormat.GenericTypographic);
            return size;
        }

        private static void WriteClipped(Graphics graphics, string text, Font font, Color ink, RectangleF box)
        {
            if (box.Width <= 4) return;
            using (SolidBrush brush = new SolidBrush(ink))
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                float lift = Math.Max(1, font.Size / 12);
                using (SolidBrush shade = new SolidBrush(Color.FromArgb(170, 4, 5, 10)))
                    graphics.DrawString(text, font, shade, new RectangleF(box.X + lift, box.Y + lift, box.Width, box.Height), format);
                graphics.DrawString(text, font, brush, box, format);
            }
        }

        internal static string Clock(TimeSpan elapsed)
        {
            return ((int)Math.Max(0, elapsed.TotalMinutes)).ToString("D2", CultureInfo.InvariantCulture)
                + ":" + Math.Max(0, elapsed.Seconds).ToString("D2", CultureInfo.InvariantCulture);
        }

        internal static string StatusOf(HoloView view)
        {
            if (view.Speaking) return "SPEAKING";
            if (view.Thinking) return "THINKING";
            if (view.Muted) return "MIC MUTED";
            if (view.Listening) return "LISTENING";
            return view.InCall ? "IN CALL" : "IDLE";
        }

        internal static RectangleF ActionBox(HoloAction action, float scale, bool fullSize, Size bounds)
        {
            if (fullSize)
            {
                if (action != HoloAction.Exit) return RectangleF.Empty;
                return new RectangleF(bounds.Width - 250 * scale, 26 * scale, 220 * scale, 36 * scale);
            }
            if (action == HoloAction.Exit) return new RectangleF((Width - 12 - 20) * scale, 6 * scale, 20 * scale, 20 * scale);
            int index = Array.IndexOf(Keys, action);
            if (index < 0) return RectangleF.Empty;
            int after = Keys.Length - 1 - index;
            float size = 30, gap = 6;
            float right = Portrait.Right + 1;
            float x = right - (after + 1) * size - after * gap;
            return new RectangleF(x * scale, (Portrait.Bottom + 12) * scale, size * scale, size * scale);
        }

        internal static HoloAction ActionAt(Point point, HoloView view, float scale, bool fullSize, Size bounds, float chip)
        {
            if (fullSize) return chip > 0.05f && ActionBox(HoloAction.Exit, scale, true, bounds).Contains(point) ? HoloAction.Exit : HoloAction.None;
            if (ActionBox(HoloAction.Exit, scale, false, bounds).Contains(point)) return HoloAction.Exit;
            foreach (HoloAction key in Keys)
                if (ActionAvailable(key, view) && ActionBox(key, scale, false, bounds).Contains(point)) return key;
            return HoloAction.None;
        }

        internal static string ActionText(HoloAction action, HoloView view, bool fullSize)
        {
            switch (action)
            {
                case HoloAction.Exit: return fullSize ? "Exit full size" : "Close Holocall";
                case HoloAction.Talk: return view.TalkOn ? "Stop voice chat" : "Start voice chat";
                case HoloAction.Type: return "Type to " + CompanionPack.Name;
                case HoloAction.Mic: return view.Muted ? "Unmute mic" : "Mute mic";
                case HoloAction.FullSize: return "Full size";
                case HoloAction.Camera: return view.CameraOn ? "Turn off Capri Camera" : "Turn on Capri Camera";
                case HoloAction.End: return "End call";
                default: return "";
            }
        }

        internal static bool ActionAvailable(HoloAction action, HoloView view)
        {
            if (action == HoloAction.Talk) return view.CanTalk;
            if (action == HoloAction.Mic) return view.CanMute;
            if (action == HoloAction.Camera) return view.CanCamera;
            if (action == HoloAction.End) return view.CanEnd;
            return action != HoloAction.None;
        }

        private static void DrawGlyph(Graphics graphics, HoloAction action, RectangleF box, Color ink, HoloView view)
        {
            float s = Math.Min(box.Width, box.Height) / 24f;
            float cx = box.X + box.Width / 2, cy = box.Y + box.Height / 2;
            Func<float, float, PointF> p = delegate(float x, float y) { return new PointF(cx + (x - 12) * s * 0.72f, cy + (y - 12) * s * 0.72f); };
            using (Pen pen = new Pen(ink, Math.Max(1.25f, 1.9f * s * 0.72f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (SolidBrush fill = new SolidBrush(ink))
            using (GraphicsPath path = new GraphicsPath())
            {
                switch (action)
                {
                    case HoloAction.Exit:
                        graphics.DrawLine(pen, p(6, 6), p(18, 18));
                        graphics.DrawLine(pen, p(18, 6), p(6, 18));
                        break;
                    case HoloAction.Talk:
                        graphics.DrawLine(pen, p(4, 10), p(4, 14));
                        graphics.DrawLine(pen, p(8, 7), p(8, 17));
                        graphics.DrawLine(pen, p(12, 4), p(12, 20));
                        graphics.DrawLine(pen, p(16, 7), p(16, 17));
                        graphics.DrawLine(pen, p(20, 10), p(20, 14));
                        break;
                    case HoloAction.Type:
                        graphics.DrawPolygon(pen, new[] { p(2, 6), p(22, 6), p(22, 18), p(2, 18) });
                        graphics.DrawLine(pen, p(6, 10), p(7, 10));
                        graphics.DrawLine(pen, p(11, 10), p(13, 10));
                        graphics.DrawLine(pen, p(17, 10), p(18, 10));
                        graphics.DrawLine(pen, p(7, 14), p(17, 14));
                        break;
                    case HoloAction.Mic:
                        path.AddArc(p(9, 3).X, p(9, 3).Y, 6 * s * 0.72f, 6 * s * 0.72f, 180, 180);
                        path.AddLine(p(15, 6), p(15, 11));
                        path.AddArc(p(9, 8).X, p(9, 8).Y, 6 * s * 0.72f, 6 * s * 0.72f, 0, 180);
                        path.CloseFigure();
                        graphics.DrawPath(pen, path);
                        path.Reset();
                        path.AddArc(p(5, 4).X, p(5, 4).Y, 14 * s * 0.72f, 14 * s * 0.72f, 0, 180);
                        graphics.DrawPath(pen, path);
                        graphics.DrawLine(pen, p(12, 18), p(12, 21));
                        if (view.Muted) graphics.DrawLine(pen, p(4, 3), p(20, 21));
                        break;
                    case HoloAction.Camera:
                        graphics.DrawRectangle(pen, p(3, 7).X, p(3, 7).Y, 12 * s * 0.72f, 10 * s * 0.72f);
                        graphics.DrawLines(pen, new[] { p(16, 11), p(21, 8), p(21, 16), p(16, 13) });
                        if (view.CameraOn) graphics.FillEllipse(fill, p(7.5f, 10.5f).X, p(7.5f, 10.5f).Y, 3 * s * 0.72f, 3 * s * 0.72f);
                        break;
                    case HoloAction.FullSize:
                        graphics.DrawLines(pen, new[] { p(4, 9), p(4, 4), p(9, 4) });
                        graphics.DrawLines(pen, new[] { p(15, 4), p(20, 4), p(20, 9) });
                        graphics.DrawLines(pen, new[] { p(4, 15), p(4, 20), p(9, 20) });
                        graphics.DrawLines(pen, new[] { p(15, 20), p(20, 20), p(20, 15) });
                        break;
                    case HoloAction.End:
                        path.AddBezier(p(2, 14), p(7, 8.5f), p(17, 8.5f), p(22, 14));
                        path.AddLine(p(22, 14), p(20, 17));
                        path.AddLine(p(20, 17), p(15.5f, 15.6f));
                        path.AddLine(p(15.5f, 15.6f), p(15.5f, 13));
                        path.AddBezier(p(15.5f, 13), p(13, 12.2f), p(11, 12.2f), p(8.5f, 13));
                        path.AddLine(p(8.5f, 13), p(8.5f, 15.6f));
                        path.AddLine(p(8.5f, 15.6f), p(4, 17));
                        path.CloseFigure();
                        graphics.FillPath(fill, path);
                        break;
                }
            }
        }

        internal static byte[] CameraFrame(Image portrait, bool label = true)
        {
            using (Bitmap frame = new Bitmap(1280, 720, PixelFormat.Format24bppRgb))
            using (Graphics canvas = Graphics.FromImage(frame))
            using (MemoryStream encoded = new MemoryStream())
            {
                DrawCamera(canvas, new Size(frame.Width, frame.Height), portrait, label);
                ImageCodecInfo jpeg = null;
                foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders()) if (codec.MimeType == "image/jpeg") jpeg = codec;
                if (jpeg == null) frame.Save(encoded, ImageFormat.Jpeg);
                else
                    using (EncoderParameters quality = new EncoderParameters(1))
                    {
                        quality.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L);
                        frame.Save(encoded, jpeg, quality);
                    }
                return encoded.ToArray();
            }
        }

        internal static void DrawCamera(Graphics canvas, Size size, Image portrait, bool label)
        {
            Prepare(canvas);
            RectangleF all = new RectangleF(0, 0, size.Width, size.Height);
            bool glass = GlassLook.On;
            using (LinearGradientBrush back = new LinearGradientBrush(all, glass ? Color.FromArgb(24, 10, 14) : Color.FromArgb(10, 12, 22), glass ? Color.FromArgb(40, 14, 22) : Color.FromArgb(24, 8, 18), LinearGradientMode.ForwardDiagonal))
                canvas.FillRectangle(back, all);
            canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;
            canvas.DrawImage(portrait, Fit(portrait.Size, all));
            float scale = size.Height / 360f;
            Scanlines(canvas, all, scale * 0.75f, 0, false);
            if (!label) return;
            RectangleF frame = RectangleF.Inflate(all, -14 * scale, -14 * scale);
            float stroke = 2.5f * scale * 0.6f, arm = 22 * scale;
            Bracket(canvas, frame.Left, frame.Top, 1, 1, arm, stroke, glass ? GlassLook.Border : Rose);
            Bracket(canvas, frame.Right, frame.Top, -1, 1, arm, stroke, glass ? GlassLook.Border : Green);
            Bracket(canvas, frame.Left, frame.Bottom, 1, -1, arm, stroke, glass ? GlassLook.Border : Green);
            Bracket(canvas, frame.Right, frame.Bottom, -1, -1, arm, stroke, glass ? GlassLook.Border : Rose);
            if (glass)
            {
                Font gtitle = GlassLook.Title(11.5f * scale), glabel = GlassLook.Label(9.5f * scale);
                float gx = frame.Left + 10 * scale, gy = frame.Bottom - 24 * scale, grow = 14 * scale, gtrack = 1.4f * scale;
                string gname = (CallInk.Name(canvas, gtitle, frame.Width / 2) ?? "").ToUpperInvariant();
                float nw = GlassLook.Measure(canvas, gname, gtitle, scale), tw = GlassLook.Measure(canvas, "HOLOCALL", glabel, gtrack);
                RectangleF plate = new RectangleF(gx - 6 * scale, gy - 4 * scale, nw + tw + 32 * scale, grow + 8 * scale);
                using (GraphicsPath shape = GlassLook.Cut(plate, 0, 0, 6 * scale, 0))
                {
                    using (SolidBrush fillGlass = new SolidBrush(Color.FromArgb(215, 24, 9, 13))) canvas.FillPath(fillGlass, shape);
                    using (Pen line = new Pen(Color.FromArgb(180, GlassLook.Border), Math.Max(1, scale * 0.8f))) canvas.DrawPath(line, shape);
                }
                GlassLook.Text(canvas, gname, gtitle, new RectangleF(gx, gy, nw + 4 * scale, grow), GlassLook.Ink, StringAlignment.Near, scale);
                GlassLook.Text(canvas, "HOLOCALL", glabel, new RectangleF(gx + nw + 14 * scale, gy, tw + 4 * scale, grow), GlassLook.Dim, StringAlignment.Near, gtrack);
                return;
            }
            using (Font mono = MakeFont("mono", 9.5f * scale, FontStyle.Regular))
            using (Font title = MakeFont("title", 11.5f * scale, FontStyle.Regular))
            {
                float x = frame.Left + 10 * scale, y = frame.Bottom - 24 * scale, row = 14 * scale;
                string name = CallInk.Name(canvas, title, frame.Width / 2);
                SizeF tag = canvas.MeasureString(name, title, PointF.Empty, StringFormat.GenericTypographic);
                SizeF sub = canvas.MeasureString("// HOLOCALL", mono, PointF.Empty, StringFormat.GenericTypographic);
                using (SolidBrush plate = new SolidBrush(Color.FromArgb(200, 8, 9, 16)))
                    canvas.FillRectangle(plate, x - 6 * scale, y - 4 * scale, tag.Width + sub.Width + 34 * scale, row + 8 * scale);
                using (SolidBrush dot = new SolidBrush(Green)) canvas.FillEllipse(dot, x, y + row / 2 - 2.5f * scale, 5 * scale, 5 * scale);
                Write(canvas, name, title, Chalk, new PointF(x + 10 * scale, y), row);
                Write(canvas, "// HOLOCALL", mono, Quiet, new PointF(x + 16 * scale + tag.Width, y), row);
            }
        }
    }
}
