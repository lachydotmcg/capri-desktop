using System;
using System.Drawing;
#if CROSS
using CapriDesktop.Gdi;
#else
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
#endif

namespace CapriDesktop
{
    // Two sample companions of Capri's own, drawn here in code so the maker can be tried end to end with no file at all:
    // Pip, a small mint robot, and Bramble, a forest sprite in a bark cloak.
    internal static class CompanionSamples
    {
        internal const int Wide = 512, Tall = 1024;
        internal static readonly string[] Names = { "Pip", "Bramble" };
        internal static readonly Color PipInk = Color.FromArgb(31, 42, 51);

        internal sealed class Sample
        {
            internal string Name, Nickname, Description;
            internal int Template, Speaker;
            internal double Speed;
            // Where the eyes and mouth are on the canvas.
            internal RectangleF Eyes;
            internal PointF Mouth;
            internal Action<Graphics> Paint;
        }

        internal static readonly Sample Pip = new Sample
        {
            Name = "Pip",
            Nickname = "Pipster",
            Description = "A small mint-and-white robot sidekick. A sample made in Capri's companion maker.",
            Template = 0,
            Speaker = 2,
            Speed = 1.1,
            Eyes = RectangleF.FromLTRB(172, 290, 340, 362),
            Mouth = new PointF(256, 400),
            Paint = PaintPip
        };

        internal static readonly Sample Bramble = new Sample
        {
            Name = "Bramble",
            Nickname = "Bram",
            Description = "A sleepy forest sprite in a bark cloak. A sample made in Capri's companion maker.",
            Template = 3,
            Speaker = 6,
            Speed = 1.0,
            Eyes = RectangleF.FromLTRB(206, 186, 306, 230),
            Mouth = new PointF(256, 262),
            Paint = PaintBramble
        };

        internal static Sample Named(string name) { return string.Equals(name, Bramble.Name, StringComparison.OrdinalIgnoreCase) ? Bramble : Pip; }

        internal static Bitmap Draw(Sample sample)
        {
            Bitmap canvas = new Bitmap(Wide, Tall, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                sample.Paint(g);
            }
            return canvas;
        }

        // The whole form filled in from a sample, drawing and marks included, as a starting point.
        internal static void Load(CompanionDraft draft, Sample sample)
        {
            CompanionDrawing drawing;
            using (Bitmap canvas = Draw(sample)) drawing = CompanionDrawing.From(canvas, true, false);
            drawing.Eyes = drawing.Inside(drawing.FromSource(sample.Eyes));
            drawing.Mouth = drawing.Inside(drawing.FromSource(sample.Mouth));
            draft.Rename("");
            draft.UseTemplate(sample.Template);
            draft.Rename(sample.Name);
            draft.WakeNames = sample.Nickname;
            draft.Author = "Capri";
            draft.Version = "1.0.0";
            draft.Description = sample.Description;
            draft.ElevenLabs = false;
            draft.VoiceId = "";
            draft.Speaker = sample.Speaker;
            draft.Speed = sample.Speed;
            draft.British = false;
            draft.KeepBackground = true;
            draft.FacesLeft = false;
            draft.Picture = null;
            draft.UseDrawing(drawing, false);
        }

        private static GraphicsPath Rounded(RectangleF box, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(box.Width, box.Height));
            path.AddArc(box.Left, box.Top, d, d, 180, 90);
            path.AddArc(box.Right - d, box.Top, d, d, 270, 90);
            path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
            path.AddArc(box.Left, box.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void Fill(Graphics g, GraphicsPath path, Color fill, Color line, float width)
        {
            using (Brush brush = new SolidBrush(fill)) g.FillPath(brush, path);
            if (width > 0) using (Pen pen = new Pen(line, width) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
        }

        private static void Shape(Graphics g, RectangleF box, float radius, Color fill, Color line, float width)
        {
            using (GraphicsPath path = Rounded(box, radius)) Fill(g, path, fill, line, width);
        }

        private static void Ellipse(Graphics g, RectangleF box, Color fill, Color line, float width)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(box);
                Fill(g, path, fill, line, width);
            }
        }

        private static void PaintPip(Graphics g)
        {
            Color ink = PipInk, mint = Color.FromArgb(110, 214, 186), deep = Color.FromArgb(62, 160, 140), white = Color.FromArgb(244, 250, 248), amber = Color.FromArgb(246, 176, 58);
            const float line = 7;
            using (Pen stalk = new Pen(ink, 9) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(stalk, 256, 236, 256, 150);
            Ellipse(g, new RectangleF(228, 104, 56, 56), amber, ink, line);
            Ellipse(g, new RectangleF(240, 116, 16, 14), Color.FromArgb(255, 236, 190), ink, 0);
            // Legs and feet go behind the body.
            Shape(g, new RectangleF(196, 790, 44, 110), 16, deep, ink, line);
            Shape(g, new RectangleF(272, 790, 44, 110), 16, deep, ink, line);
            Shape(g, new RectangleF(178, 880, 74, 44), 20, ink, ink, line);
            Shape(g, new RectangleF(262, 880, 74, 44), 20, ink, ink, line);
            // Arms, angled out a little.
            GraphicsState kept = g.Save();
            g.TranslateTransform(160, 560);
            g.RotateTransform(6);
            Shape(g, new RectangleF(-22, 0, 44, 150), 22, mint, ink, line);
            Ellipse(g, new RectangleF(-26, 134, 52, 46), white, ink, line);
            g.Restore(kept);
            kept = g.Save();
            g.TranslateTransform(352, 560);
            g.RotateTransform(-6);
            Shape(g, new RectangleF(-22, 0, 44, 150), 22, mint, ink, line);
            Ellipse(g, new RectangleF(-26, 134, 52, 46), white, ink, line);
            g.Restore(kept);
            Shape(g, new RectangleF(152, 520, 208, 300), 90, mint, ink, line);
            Shape(g, new RectangleF(194, 572, 124, 170), 50, white, ink, 5);
            Ellipse(g, new RectangleF(238, 606, 36, 36), amber, ink, 5);
            using (Pen seam = new Pen(deep, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(seam, 224, 676, 288, 676);
                g.DrawLine(seam, 224, 702, 270, 702);
            }
            Shape(g, new RectangleF(232, 488, 48, 44), 12, deep, ink, line);
            Shape(g, new RectangleF(128, 232, 256, 264), 96, mint, ink, line);
            Shape(g, new RectangleF(156, 268, 200, 196), 80, white, ink, 5);
            Ellipse(g, new RectangleF(176, 294, 68, 64), ink, ink, 0);
            Ellipse(g, new RectangleF(268, 294, 68, 64), ink, ink, 0);
            Ellipse(g, new RectangleF(196, 306, 22, 20), white, ink, 0);
            Ellipse(g, new RectangleF(288, 306, 22, 20), white, ink, 0);
            Ellipse(g, new RectangleF(166, 378, 30, 18), Color.FromArgb(255, 176, 170), ink, 0);
            Ellipse(g, new RectangleF(316, 378, 30, 18), Color.FromArgb(255, 176, 170), ink, 0);
            using (Pen smile = new Pen(ink, 6) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(smile, 236, 382, 40, 26, 20, 140);
            Ellipse(g, new RectangleF(108, 330, 34, 70), deep, ink, line);
            Ellipse(g, new RectangleF(370, 330, 34, 70), deep, ink, line);
        }

        private static void PaintBramble(Graphics g)
        {
            Color ink = Color.FromArgb(38, 34, 28), moss = Color.FromArgb(122, 164, 82), leaf = Color.FromArgb(170, 204, 104), bark = Color.FromArgb(108, 74, 50), barkDark = Color.FromArgb(78, 52, 36), amber = Color.FromArgb(242, 170, 60), cap = Color.FromArgb(200, 74, 60), cream = Color.FromArgb(246, 236, 214);
            const float line = 7;
            // Leaf ears, pointing up and out.
            foreach (int side in new[] { -1, 1 })
            {
                GraphicsState kept = g.Save();
                g.TranslateTransform(256 + side * 70, 176);
                g.RotateTransform(side * 30);
                using (GraphicsPath ear = new GraphicsPath())
                {
                    ear.AddBezier(0, 0, -34, -40, -20, -110, 0, -140);
                    ear.AddBezier(0, -140, 20, -110, 34, -40, 0, 0);
                    ear.CloseFigure();
                    Fill(g, ear, leaf, ink, line);
                }
                using (Pen vein = new Pen(moss, 4) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(vein, 0, -10, 0, -118);
                g.Restore(kept);
            }
            // Feet peek out under the cloak.
            Ellipse(g, new RectangleF(194, 942, 60, 40), moss, ink, line);
            Ellipse(g, new RectangleF(258, 942, 60, 40), moss, ink, line);
            using (GraphicsPath cloak = new GraphicsPath())
            {
                cloak.AddBezier(256, 268, 196, 268, 170, 330, 168, 420);
                cloak.AddBezier(168, 420, 160, 640, 140, 860, 150, 960);
                cloak.AddLine(150, 960, 362, 960);
                cloak.AddBezier(362, 960, 372, 860, 352, 640, 344, 420);
                cloak.AddBezier(344, 420, 342, 330, 316, 268, 256, 268);
                cloak.CloseFigure();
                Fill(g, cloak, bark, ink, line);
            }
            using (Pen grain = new Pen(barkDark, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawBezier(grain, 214, 440, 206, 600, 200, 760, 204, 930);
                g.DrawBezier(grain, 298, 440, 306, 600, 312, 760, 308, 930);
                g.DrawBezier(grain, 256, 520, 258, 660, 254, 800, 256, 940);
            }
            Shape(g, new RectangleF(208, 470, 30, 120), 14, moss, ink, 5);
            Shape(g, new RectangleF(274, 470, 30, 120), 14, moss, ink, 5);
            Ellipse(g, new RectangleF(170, 90, 172, 200), moss, ink, line);
            Ellipse(g, new RectangleF(194, 150, 124, 126), Color.FromArgb(150, 188, 106), ink, 0);
            Ellipse(g, new RectangleF(210, 190, 38, 38), amber, ink, 5);
            Ellipse(g, new RectangleF(264, 190, 38, 38), amber, ink, 5);
            Ellipse(g, new RectangleF(222, 200, 16, 20), ink, ink, 0);
            Ellipse(g, new RectangleF(276, 200, 16, 20), ink, ink, 0);
            Ellipse(g, new RectangleF(226, 202, 6, 6), cream, ink, 0);
            Ellipse(g, new RectangleF(280, 202, 6, 6), cream, ink, 0);
            using (Pen smile = new Pen(ink, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(smile, 242, 248, 28, 18, 20, 140);
            // A hood rim round the face, and a little mushroom on the right shoulder.
            using (Pen hood = new Pen(barkDark, 9) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(hood, 176, 236, 160, 80, 20, 140);
            Shape(g, new RectangleF(318, 270, 22, 46), 8, cream, ink, 5);
            using (GraphicsPath top = new GraphicsPath())
            {
                top.AddArc(292, 236, 74, 64, 180, 180);
                top.CloseFigure();
                Fill(g, top, cap, ink, 5);
            }
            Ellipse(g, new RectangleF(308, 248, 12, 10), cream, ink, 0);
            Ellipse(g, new RectangleF(334, 244, 14, 12), cream, ink, 0);
            Ellipse(g, new RectangleF(350, 258, 9, 8), cream, ink, 0);
        }
    }
}
