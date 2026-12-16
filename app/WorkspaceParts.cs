using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CapriDesktop
{
    // A control that paints what sits behind its children, so a key or a field on it reads as cut out of the same panel.
    internal interface WorkGround { void PaintGround(Graphics graphics, Rectangle area); }

    internal static class WorkPaint
    {
        internal static readonly Color FieldInterior = Color.FromArgb(16, 8, 11);

        internal static void GlassInput(Graphics graphics, RectangleF box, float s, Color rim)
        {
            GlassLook.Quality(graphics);
            using (GraphicsPath well = GlassLook.Cut(box, 0, 0, 8 * s, 0))
            using (Brush fill = new SolidBrush(FieldInterior)) graphics.FillPath(fill, well);
            GlassLook.Field(graphics, box, s, rim);
        }

        internal static float Scale(Control control)
        {
            for (Control at = control; at != null; at = at.Parent)
            {
                WorkspaceWindow window = at as WorkspaceWindow;
                if (window != null) return window.Zoom;
            }
            return control.DeviceDpi / 96f;
        }

        internal static void Behind(Graphics graphics, Control control)
        {
            int x = 0, y = 0;
            for (Control at = control; at.Parent != null; at = at.Parent)
            {
                x += at.Left; y += at.Top;
                WorkGround ground = at.Parent as WorkGround;
                if (ground == null) continue;
                GraphicsState state = graphics.Save();
                graphics.TranslateTransform(-x, -y);
                ground.PaintGround(graphics, new Rectangle(x, y, control.Width, control.Height));
                graphics.Restore(state);
                return;
            }
            if (GlassLook.On) GlassLook.Ground(graphics, control.ClientSize, Scale(control));
            else using (Brush fill = new SolidBrush(Neon.Ground)) graphics.FillRectangle(fill, control.ClientRectangle);
        }

        // A plate in her look: its fill, its rim, and its bottom right corner clipped.
        internal static void Plate(Graphics graphics, RectangleF box, float cut, Color fill, Color rim, float line)
        {
            SmoothingMode was = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath plate = Neon.Cut(box, 0, 0, cut, 0))
            {
                if (fill.A > 0) using (Brush brush = new SolidBrush(fill)) graphics.FillPath(brush, plate);
                if (rim.A > 0 && line > 0) using (Pen pen = new Pen(rim, line)) graphics.DrawPath(pen, plate);
            }
            graphics.SmoothingMode = was;
        }

        internal static void FolderMark(Graphics graphics, RectangleF box, Color colour, float s)
        {
            SmoothingMode was = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float w = box.Width, h = box.Height * 0.78f, top = box.Top + (box.Height - h) / 2;
            PointF[] outline =
            {
                new PointF(box.Left, top + h), new PointF(box.Left, top), new PointF(box.Left + w * 0.38f, top),
                new PointF(box.Left + w * 0.48f, top + h * 0.18f), new PointF(box.Right, top + h * 0.18f), new PointF(box.Right, top + h)
            };
            using (Pen pen = new Pen(colour, Math.Max(1f, 1.2f * s))) { pen.LineJoin = LineJoin.Miter; graphics.DrawPolygon(pen, outline); }
            graphics.SmoothingMode = was;
        }

        internal static void FileMark(Graphics graphics, RectangleF box, Color colour, float s)
        {
            SmoothingMode was = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float w = box.Height * 0.72f, left = box.Left + (box.Width - w) / 2, fold = w * 0.38f;
            PointF[] outline =
            {
                new PointF(left, box.Top), new PointF(left + w - fold, box.Top), new PointF(left + w, box.Top + fold),
                new PointF(left + w, box.Bottom), new PointF(left, box.Bottom)
            };
            using (Pen pen = new Pen(colour, Math.Max(1f, 1.2f * s)))
            {
                pen.LineJoin = LineJoin.Miter;
                graphics.DrawPolygon(pen, outline);
                graphics.DrawLines(pen, new[] { new PointF(left + w - fold, box.Top), new PointF(left + w - fold, box.Top + fold), new PointF(left + w, box.Top + fold) });
            }
            graphics.SmoothingMode = was;
        }

        // A tooltip in her look: her ground and edge, her type in her text colour, wrapped to a sensible width.
        internal static ToolTip Tips(Func<Font> font)
        {
            ToolTip tips = new ToolTip { OwnerDraw = true, InitialDelay = 400, ReshowDelay = 100, AutoPopDelay = 20000, UseAnimation = false, UseFading = false };
            tips.Popup += delegate(object sender, PopupEventArgs e) { e.ToolTipSize = TipSize(tips.GetToolTip(e.AssociatedControl), font()); };
            tips.Draw += delegate(object sender, DrawToolTipEventArgs e) { DrawTip(e.Graphics, e.Bounds, e.ToolTipText, font()); };
            return tips;
        }

        internal static Size TipSize(string text, Font font)
        {
            int pad = Math.Max(8, font.Height / 2);
            Size need = TextRenderer.MeasureText(text ?? "", font, new Size(font.Height * 26, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            return new Size(need.Width + pad * 2, need.Height + pad * 2 - 4);
        }

        internal static void DrawTip(Graphics graphics, Rectangle bounds, string text, Font font)
        {
            int pad = Math.Max(8, font.Height / 2);
            bool glass = GlassLook.On;
            using (Brush ground = new SolidBrush(glass ? GlassLook.Well : Neon.Ground)) graphics.FillRectangle(ground, bounds);
            using (Pen edge = new Pen(glass ? GlassLook.Border : Neon.Rule)) graphics.DrawRectangle(edge, bounds.Left, bounds.Top, bounds.Width - 1, bounds.Height - 1);
            TextRenderer.DrawText(graphics, text ?? "", font, new Rectangle(bounds.Left + pad, bounds.Top + pad - 2, bounds.Width - pad * 2, bounds.Height - pad * 2 + 4), glass ? GlassLook.White : Neon.White, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        // Which picture a tool's row gets: a prompt for commands, a magnifier for searches, a page for reads, a pencil for
        // edits, a globe for the web, a checklist for to-dos and tasks, a branch for agents, a plug for MCP tools, and a plain
        // dot for anything else.
        // Not a tool: the name the "Thinking" line draws its mark with. The space keeps it from ever matching a real tool.
        internal const string Thinking = " thinking";

        internal static string ToolKind(string name)
        {
            if (string.IsNullOrEmpty(name)) return "dot";
            if (name == Thinking) return "think";
            if (name == "Bash" || name == "PowerShell" || name == "BashOutput" || name == "KillShell" || name == "KillBash") return "terminal";
            if (name == "Grep" || name == "Glob" || name == "LS" || name == "ToolSearch") return "search";
            if (name == "Read" || name == "NotebookRead") return "page";
            if (name == "Edit" || name == "MultiEdit" || name == "Write" || name == "NotebookEdit") return "pencil";
            if (name == "WebFetch" || name == "WebSearch") return "globe";
            if (name == "Task" || name == "Agent") return "branch";
            if (name.StartsWith("Todo", StringComparison.Ordinal) || name.StartsWith("Task", StringComparison.Ordinal)) return "list";
            if (name.StartsWith("mcp__", StringComparison.Ordinal)) return "plug";
            return "dot";
        }

        // A tool's picture drawn from lines in a square box, so it stays sharp at every size.
        internal static void ToolMark(Graphics graphics, string name, RectangleF box, Color ink, float s)
        {
            SmoothingMode was = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float x = box.Left, y = box.Top, w = box.Width, h = box.Height;
            using (Pen pen = new Pen(ink, Math.Max(1f, 1.3f * s)))
            using (Brush fill = new SolidBrush(ink))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                switch (ToolKind(name))
                {
                    case "terminal":
                        using (GraphicsPath frame = Rounded(new RectangleF(x + w * 0.04f, y + h * 0.12f, w * 0.92f, h * 0.76f), w * 0.14f)) graphics.DrawPath(pen, frame);
                        graphics.DrawLines(pen, new[] { new PointF(x + w * 0.24f, y + h * 0.36f), new PointF(x + w * 0.42f, y + h * 0.5f), new PointF(x + w * 0.24f, y + h * 0.64f) });
                        graphics.DrawLine(pen, x + w * 0.5f, y + h * 0.66f, x + w * 0.74f, y + h * 0.66f);
                        break;
                    case "search":
                        graphics.DrawEllipse(pen, x + w * 0.1f, y + h * 0.1f, w * 0.56f, h * 0.56f);
                        graphics.DrawLine(pen, x + w * 0.6f, y + h * 0.6f, x + w * 0.9f, y + h * 0.9f);
                        break;
                    case "page":
                        {
                            float left = x + w * 0.18f, right = x + w * 0.82f, fold = w * 0.24f;
                            graphics.DrawPolygon(pen, new[] { new PointF(left, y + h * 0.06f), new PointF(right - fold, y + h * 0.06f), new PointF(right, y + h * 0.06f + fold), new PointF(right, y + h * 0.94f), new PointF(left, y + h * 0.94f) });
                            graphics.DrawLine(pen, left + w * 0.14f, y + h * 0.52f, right - w * 0.14f, y + h * 0.52f);
                            graphics.DrawLine(pen, left + w * 0.14f, y + h * 0.72f, right - w * 0.14f, y + h * 0.72f);
                        }
                        break;
                    case "pencil":
                        graphics.DrawPolygon(pen, new[] { new PointF(x + w * 0.1f, y + h * 0.9f), new PointF(x + w * 0.16f, y + h * 0.66f), new PointF(x + w * 0.66f, y + h * 0.16f), new PointF(x + w * 0.84f, y + h * 0.34f), new PointF(x + w * 0.34f, y + h * 0.84f) });
                        graphics.DrawLine(pen, x + w * 0.54f, y + h * 0.28f, x + w * 0.72f, y + h * 0.46f);
                        break;
                    case "globe":
                        graphics.DrawEllipse(pen, x + w * 0.08f, y + h * 0.08f, w * 0.84f, h * 0.84f);
                        graphics.DrawEllipse(pen, x + w * 0.32f, y + h * 0.08f, w * 0.36f, h * 0.84f);
                        graphics.DrawLine(pen, x + w * 0.1f, y + h * 0.5f, x + w * 0.9f, y + h * 0.5f);
                        break;
                    case "list":
                        foreach (float row in new[] { 0.28f, 0.72f })
                        {
                            graphics.DrawRectangle(pen, x + w * 0.06f, y + h * (row - 0.13f), w * 0.26f, h * 0.26f);
                            graphics.DrawLine(pen, x + w * 0.46f, y + h * row, x + w * 0.94f, y + h * row);
                        }
                        graphics.DrawLines(pen, new[] { new PointF(x + w * 0.11f, y + h * 0.28f), new PointF(x + w * 0.18f, y + h * 0.35f), new PointF(x + w * 0.3f, y + h * 0.17f) });
                        break;
                    case "branch":
                        {
                            float r = w * 0.11f;
                            graphics.DrawEllipse(pen, x + w * 0.28f - r, y + h * 0.18f - r, r * 2, r * 2);
                            graphics.DrawEllipse(pen, x + w * 0.28f - r, y + h * 0.82f - r, r * 2, r * 2);
                            graphics.DrawEllipse(pen, x + w * 0.74f - r, y + h * 0.34f - r, r * 2, r * 2);
                            graphics.DrawLine(pen, x + w * 0.28f, y + h * 0.18f + r, x + w * 0.28f, y + h * 0.82f - r);
                            graphics.DrawBezier(pen, new PointF(x + w * 0.74f, y + h * 0.34f + r), new PointF(x + w * 0.74f, y + h * 0.62f), new PointF(x + w * 0.4f, y + h * 0.56f), new PointF(x + w * 0.29f, y + h * 0.7f));
                        }
                        break;
                    case "plug":
                        using (GraphicsPath body = Rounded(new RectangleF(x + w * 0.24f, y + h * 0.3f, w * 0.52f, h * 0.36f), w * 0.1f)) graphics.DrawPath(pen, body);
                        graphics.DrawLine(pen, x + w * 0.4f, y + h * 0.08f, x + w * 0.4f, y + h * 0.3f);
                        graphics.DrawLine(pen, x + w * 0.6f, y + h * 0.08f, x + w * 0.6f, y + h * 0.3f);
                        graphics.DrawLine(pen, x + w * 0.5f, y + h * 0.66f, x + w * 0.5f, y + h * 0.94f);
                        break;
                    case "think":
                        for (int k = 0; k < 3; k++) graphics.FillEllipse(fill, x + w * (0.06f + k * 0.33f), y + h * 0.4f, w * 0.2f, h * 0.2f);
                        break;
                    default:
                        graphics.FillEllipse(fill, x + w * 0.34f, y + h * 0.34f, w * 0.32f, h * 0.32f);
                        break;
                }
            }
            graphics.SmoothingMode = was;
        }

        // The small mark at the end of a row: a tick when it was asked about and allowed, a cross when it was denied, and an
        // exclamation mark when it failed.
        internal static void StatusMark(Graphics graphics, string status, PointF middle, float half, Color colour, float s)
        {
            if (status == "denied") { Cross(graphics, middle, half * 0.8f, colour, s); return; }
            SmoothingMode was = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(colour, Math.Max(1f, 1.4f * s)))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                if (status == "failed")
                {
                    graphics.DrawLine(pen, middle.X, middle.Y - half, middle.X, middle.Y + half * 0.3f);
                    using (Brush dot = new SolidBrush(colour)) graphics.FillEllipse(dot, middle.X - 1.1f * s, middle.Y + half * 0.7f, 2.2f * s, 2.2f * s);
                }
                else if (status == "asked")
                    graphics.DrawLines(pen, new[] { new PointF(middle.X - half, middle.Y), new PointF(middle.X - half * 0.3f, middle.Y + half * 0.65f), new PointF(middle.X + half, middle.Y - half * 0.7f) });
            }
            graphics.SmoothingMode = was;
        }

        internal static GraphicsPath Rounded(RectangleF box, float r)
        {
            GraphicsPath path = new GraphicsPath();
            float d = r * 2;
            path.AddArc(box.Left, box.Top, d, d, 180, 90);
            path.AddArc(box.Right - d, box.Top, d, d, 270, 90);
            path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
            path.AddArc(box.Left, box.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static void Cross(Graphics graphics, PointF middle, float half, Color colour, float s)
        {
            SmoothingMode was = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(colour, Math.Max(1f, 1.3f * s)))
            {
                graphics.DrawLine(pen, middle.X - half, middle.Y - half, middle.X + half, middle.Y + half);
                graphics.DrawLine(pen, middle.X - half, middle.Y + half, middle.X + half, middle.Y - half);
            }
            graphics.SmoothingMode = was;
        }

        // A dropdown's ▽, like the Mainframe's: an outline, filled while the mouse is on it.
        internal static void Drop(Graphics graphics, float left, float middle, float s, Color colour, bool filled)
        {
            SmoothingMode was = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            PointF[] mark = { new PointF(left, middle - 3 * s), new PointF(left + 9 * s, middle - 3 * s), new PointF(left + 4.5f * s, middle + 3.5f * s) };
            if (filled) using (Brush brush = new SolidBrush(colour)) graphics.FillPolygon(brush, mark);
            using (Pen pen = new Pen(colour, 1.3f * s)) { pen.LineJoin = LineJoin.Miter; graphics.DrawPolygon(pen, mark); }
            graphics.SmoothingMode = was;
        }

        // The Mainframe's own scroll thumb, drawn the same way: a 2 px dim track 8 px in from the right edge and 18 px in from
        // the top and bottom, with a cyan thumb sized to how much of the content is in view. Area is the scrolling part.
        internal static RectangleF Track(Rectangle area, float s)
        {
            return new RectangleF(area.Right - 9 * s, area.Top + 18 * s, 6 * s, Math.Max(1, area.Height - 36 * s));
        }

        internal static RectangleF Thumb(RectangleF rail, int view, int content, int offset)
        {
            if (content <= view || view <= 0) return RectangleF.Empty;
            // Never shorter than four times its width (24 px at 100%), so a very long chat's thumb is still a bar to grab
            // and not a dot; dragging maps over the room left, so the whole conversation is still in reach.
            float tall = Math.Min(rail.Height, Math.Max(rail.Width * 4, rail.Height * view / content));
            float at = rail.Top + (rail.Height - tall) * offset / (float)(content - view);
            return new RectangleF(rail.Left, at, rail.Width, tall);
        }

        // The scroll bar: a dim track and a thumb halfway from her field to her cyan, full cyan while it's hovered or dragged.
        internal static void Rail(Graphics graphics, RectangleF rail, int view, int content, int offset, bool hot = false, bool glass = false)
        {
            RectangleF thumb = Thumb(rail, view, content, offset);
            if (thumb.IsEmpty) return;
            if (glass)
            {
                using (Brush track = new SolidBrush(Color.FromArgb(75, GlassLook.Border))) graphics.FillRectangle(track, rail);
                using (Brush lit = new SolidBrush(hot ? GlassLook.Cyan : Color.FromArgb(170, GlassLook.Coral))) graphics.FillRectangle(lit, thumb);
                return;
            }
            SmoothingMode was = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float round = Math.Min(rail.Width, thumb.Height) / 2f;
            using (Brush track = new SolidBrush(Neon.Dash)) using (GraphicsPath path = Rounded(rail, round)) graphics.FillPath(track, path);
            Color quiet = Color.FromArgb((Neon.Field.R + Neon.Cyan.R) / 2, (Neon.Field.G + Neon.Cyan.G) / 2, (Neon.Field.B + Neon.Cyan.B) / 2);
            using (Brush lit = new SolidBrush(hot ? Neon.Cyan : quiet)) using (GraphicsPath path = Rounded(thumb, round)) graphics.FillPath(lit, path);
            graphics.SmoothingMode = was;
        }

        internal const TextFormatFlags Line = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | Kept;
        // Text drawn by GDI ignores a Graphics' shift and clip unless told to keep them, and the conversation scrolls by shifting.
        internal const TextFormatFlags Kept = TextFormatFlags.PreserveGraphicsTranslateTransform | TextFormatFlags.PreserveGraphicsClipping;
        internal const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.ExpandTabs | Kept;

        // Measured on a drawing surface like the ones the words are drawn on. Measured against the screen, Capri's process got
        // her 13.5 px face 5% wider than it draws (153 px against 145 for one line), which left gaps between styled words and
        // wrapped lines early.
        // One memory surface a thread, kept for the life of the app: a Graphics there costs a lock and release on every
        // measure, which made a long reply take minutes.
        [ThreadStatic] private static Surface measurer;

        private sealed class Surface : IDeviceContext
        {
            private readonly IntPtr hdc = CreateCompatibleDC(IntPtr.Zero);
            public IntPtr GetHdc() { return hdc; }
            public void ReleaseHdc() { }
            public void Dispose() { }
        }

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        // Widths already measured, by font: a streaming reply is laid out again with every piece that arrives, and its
        // words are the same each time. Dropped whole when it grows past 40,000 or 64 fonts.
        [ThreadStatic] private static Dictionary<Font, Dictionary<string, int>> widths;
        [ThreadStatic] private static int widthCount;

        // Fonts told apart by which object they are: one closed and made again is a new font here.
        private sealed class Same : IEqualityComparer<Font>
        {
            public bool Equals(Font a, Font b) { return ReferenceEquals(a, b); }
            public int GetHashCode(Font font) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(font); }
        }

        internal static int Wide(string text, Font font)
        {
            if (widths == null) widths = new Dictionary<Font, Dictionary<string, int>>(new Same());
            Dictionary<string, int> known;
            if (!widths.TryGetValue(font, out known))
            {
                if (widths.Count >= 64) { widths.Clear(); widthCount = 0; }
                known = new Dictionary<string, int>(StringComparer.Ordinal);
                widths.Add(font, known);
            }
            int wide;
            if (known.TryGetValue(text, out wide)) return wide;
            wide = TextRenderer.MeasureText(MeasureSurface, text, font, Size.Empty, Line & ~Kept).Width;
            if (++widthCount > 40000) { widths.Clear(); widthCount = 1; widths.Add(font, known = new Dictionary<string, int>(StringComparer.Ordinal)); }
            known[text] = wide;
            return wide;
        }

        private static Surface MeasureSurface { get { return measurer ?? (measurer = new Surface()); } }

        internal static Graphics MeasureGraphics() { return Graphics.FromHdc(MeasureSurface.GetHdc()); }

        // A title cut to a width the one way everywhere: at a word, with the dots tight against it, and mid-word only when
        // the first word alone is too wide.
        internal static string Fit(string text, Font font, int width)
        {
            if (string.IsNullOrEmpty(text) || Wide(text, font) <= width) return text;
            string kept = text.TrimEnd('\u2026');
            while (kept.Length > 0)
            {
                int at = kept.LastIndexOf(' ');
                if (at <= 0) break;
                kept = kept.Substring(0, at).TrimEnd(' ', '.', ',', ';', ':', '-');
                if (Wide(kept + "\u2026", font) <= width) return kept + "\u2026";
            }
            kept = text.TrimEnd('\u2026');
            while (kept.Length > 1 && Wide(kept + "\u2026", font) > width) kept = kept.Substring(0, kept.Length - 1);
            return kept + "\u2026";
        }

        internal static int Tall(string text, Font font, int width)
        {
            if (string.IsNullOrEmpty(text)) return font.Height;
            return TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), int.MaxValue), Wrap).Height;
        }
    }

    // A key in her look, drawn like the Mainframe's: a dark box with a red rim and its bottom right corner clipped. Cyan is
    // the step to take, solid is the window's main step, red ends something. A chevron makes it a dropdown with its small
    // faint caption, like MODE, before its choice in cyan. Glyphs: 1 minimize, 2 close, 3 maximize, 4 plus.
    internal sealed class WorkKey : Button
    {
        internal Color Accent = Neon.Rose;
        internal bool Solid, Chevron;
        internal int Glyph;
        internal string Caption = "";
        internal Font CaptionFont;
        private bool hot, down;
        private string measuredText, measuredCaption;
        private Font measuredFont, measuredCaptionFont;
        private float measuredScale;
        private bool measuredSolid, measuredChevron;
        private int measuredWidth;

        private bool HasCaption { get { return Caption.Length > 0 && CaptionFont != null; } }
        private float Tracking(float s) { return (Solid ? 2 : 1.2f) * s; }

        internal WorkKey()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Neon.Ground;
            Cursor = Look.Hand;
            UseMnemonic = false;
        }

        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        // How wide the key needs to be for all its words.
        internal int Needs
        {
            get
            {
                float s = WorkPaint.Scale(this);
                if (GlassLook.On) return GlassWidth(s);
                int text = WorkPaint.Wide(Text, Font);
                if (Chevron) return (int)Math.Ceiling(10 * s + (Caption.Length > 0 && CaptionFont != null ? WorkPaint.Wide(Caption, CaptionFont) + 7 * s : 0) + text + 30 * s);
                return (int)Math.Ceiling(text + 24 * s);
            }
        }

        private int GlassWidth(float s)
        {
            string text = Text;
            Font font = Font;
            if (measuredText == text && ReferenceEquals(measuredFont, font) && measuredScale == s && measuredSolid == Solid && measuredChevron == Chevron &&
                (!Chevron || (measuredCaption == Caption && ReferenceEquals(measuredCaptionFont, CaptionFont)))) return measuredWidth;

            using (Graphics graphics = WorkPaint.MeasureGraphics())
            {
                GlassLook.Quality(graphics);
                float wide = GlassLook.Measure(graphics, text.ToUpperInvariant(), font, Tracking(s));
                if (Chevron && HasCaption) wide += GlassLook.Measure(graphics, Caption.ToUpperInvariant(), CaptionFont, 1.2f * s) + 7 * s;
                measuredWidth = (int)Math.Ceiling(wide + (Chevron ? 40 : 24) * s);
            }
            measuredText = text;
            measuredCaption = Chevron ? Caption : null;
            measuredFont = font;
            measuredCaptionFont = Chevron ? CaptionFont : null;
            measuredScale = s;
            measuredSolid = Solid;
            measuredChevron = Chevron;
            return measuredWidth;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            float s = WorkPaint.Scale(this);
            Graphics graphics = e.Graphics;
            WorkPaint.Behind(graphics, this);
            float line = Math.Max(1f, s);
            RectangleF box = new RectangleF(line / 2, line / 2, Width - line, Height - line);
            float x = Width / 2f, y = Height / 2f;
            bool lit = hot || (Focused && ShowFocusCues);
            bool glass = GlassLook.On;
            if (glass) GlassLook.Quality(graphics);
            if (Glyph != 0)
            {
                Color ink;
                if (glass)
                {
                    Color tone = GlassTone(Glyph == 2, lit);
                    if (Glyph == 4 || lit) GlassLook.Chip(graphics, box, null, Font, s, Enabled && lit && !down, tone);
                    ink = Enabled && lit && !down ? GlassLook.Dark : tone;
                }
                else
                {
                    if (hot) WorkPaint.Plate(graphics, box, 4 * s, down ? Neon.Pressed : Neon.Hover, Color.Empty, 0);
                    ink = !Enabled ? Neon.Tone(112, 94, 104) : lit ? (Glyph == 2 ? Neon.Hot : Neon.Cyan) : Glyph == 4 ? Neon.Cyan : Neon.Faint;
                    if (Glyph == 4) WorkPaint.Plate(graphics, box, 5 * s, hot ? (down ? Neon.Tone(18, 62, 67) : Neon.Tone(13, 45, 49)) : Neon.Deep, lit ? Neon.Cyan : Neon.Tone(28, 84, 92), line);
                }
                SmoothingMode was = graphics.SmoothingMode;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen pen = new Pen(ink, 1.5f * s))
                {
                    if (Glyph == 1) graphics.DrawLine(pen, x - 5 * s, y, x + 5 * s, y);
                    else if (Glyph == 2)
                    {
                        graphics.DrawLine(pen, x - 4.5f * s, y - 4.5f * s, x + 4.5f * s, y + 4.5f * s);
                        graphics.DrawLine(pen, x - 4.5f * s, y + 4.5f * s, x + 4.5f * s, y - 4.5f * s);
                    }
                    else if (Glyph == 3) graphics.DrawRectangle(pen, x - 4.5f * s, y - 4 * s, 9 * s, 8 * s);
                    else
                    {
                        graphics.DrawLine(pen, x - 5.5f * s, y, x + 5.5f * s, y);
                        graphics.DrawLine(pen, x, y - 5.5f * s, x, y + 5.5f * s);
                    }
                }
                graphics.SmoothingMode = was;
                return;
            }
            if (glass) { PaintGlass(graphics, box, s, lit); return; }
            Color face, rim, ink2;
            if (!Enabled) { face = Neon.Field; rim = Neon.Tone(52, 22, 32); ink2 = Neon.Tone(112, 94, 104); }
            else if (Solid) { face = down ? ControlPaint.Dark(Accent, 0.1f) : hot ? ControlPaint.Light(Accent, 0.35f) : Accent; rim = face; ink2 = Neon.OnInk; }
            else if (Accent == Neon.Cyan) { face = down ? Neon.Tone(18, 62, 67) : hot ? Neon.Tone(13, 45, 49) : Neon.Deep; rim = lit ? Neon.Cyan : Neon.Tone(28, 84, 92); ink2 = Neon.Cyan; }
            else if (Accent == Neon.Hot) { face = down ? Neon.Tone(72, 18, 30) : hot ? Neon.Tone(54, 16, 28) : Neon.Tone(34, 12, 22); rim = lit ? Neon.Hot : Neon.Tone(104, 34, 48); ink2 = Neon.Tone(255, 166, 162); }
            else { face = down ? Neon.Pressed : hot ? Neon.Hover : Neon.Field; rim = lit ? Neon.Hot : Neon.Border; ink2 = Chevron ? Neon.Cyan : Accent; }
            WorkPaint.Plate(graphics, box, 5 * s, face, rim, line);
            if (Chevron)
            {
                float left = 10 * s;
                if (Caption.Length > 0 && CaptionFont != null)
                {
                    int wide = WorkPaint.Wide(Caption, CaptionFont);
                    TextRenderer.DrawText(graphics, Caption, CaptionFont, new Rectangle((int)left, 0, wide + 2, Height), Enabled ? Neon.Faint : ink2, WorkPaint.Line);
                    left += wide + 7 * s;
                }
                WorkPaint.Drop(graphics, Width - 19 * s, y, s, Enabled ? Neon.Cyan : ink2, hot);
                TextRenderer.DrawText(graphics, Text, Font, new Rectangle((int)left, 0, Math.Max(1, (int)(Width - 24 * s - left)), Height), ink2, WorkPaint.Line | TextFormatFlags.EndEllipsis);
                return;
            }
            if (Solid && Enabled && Focused && ShowFocusCues)
                WorkPaint.Plate(graphics, RectangleF.Inflate(box, -3 * s, -3 * s), 4 * s, Color.Empty, Neon.OnInk, line);
            TextRenderer.DrawText(graphics, Text, Font, ClientRectangle, ink2, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        private void PaintGlass(Graphics graphics, RectangleF box, float s, bool lit)
        {
            string label = Text.ToUpperInvariant();
            bool active = Enabled && lit && !down;
            Color tone = GlassTone(Accent == Neon.Hot, Solid || lit);
            if (Solid && Enabled)
            {
                GlassLook.Cta(graphics, box, label, Font, s, active, down ? ControlPaint.Dark(tone, 0.1f) : tone);
                if (Focused && ShowFocusCues)
                    WorkPaint.Plate(graphics, RectangleF.Inflate(box, -3 * s, -3 * s), 4 * s, Color.Empty, GlassLook.Dark, Math.Max(1, s));
                return;
            }
            GlassLook.Chip(graphics, box, Chevron ? null : label, Font, s, active, tone);
            if (!Chevron) return;
            Color ink = active ? GlassLook.Dark : tone == GlassLook.Coral ? GlassLook.Ink : tone;
            float left = 10 * s;
            if (HasCaption)
            {
                string caption = Caption.ToUpperInvariant();
                float wide = GlassLook.Measure(graphics, caption, CaptionFont, 1.2f * s);
                GlassLook.Text(graphics, caption, CaptionFont, new RectangleF(left, 0, wide + 2 * s, Height), active ? ink : Enabled ? GlassLook.Dim : tone, StringAlignment.Near, 1.2f * s);
                left += wide + 7 * s;
            }
            WorkPaint.Drop(graphics, Width - 19 * s, Height / 2f, s, ink, active);
            GlassLook.Text(graphics, label, Font, new RectangleF(left, 0, Math.Max(1, Width - 24 * s - left), Height), ink, StringAlignment.Near, Tracking(s));
        }

        private Color GlassTone(bool dangerous, bool lit)
        {
            if (!Enabled) return GlassLook.Faint;
            if (dangerous) return GlassLook.Red;
            return lit ? GlassLook.Cyan : GlassLook.Coral;
        }
    }

    // A row in the Workspace's own menus, drawn like the Mainframe's BRAIN choices: a diamond (filled for the one in use),
    // or a folder or file mark, the name, and a short note in a column of its own. The menu around it keeps her menu look.
    internal sealed class WorkChoice : ToolStripMenuItem
    {
        internal int Mark = 1;
        internal bool On;
        internal string Note = "";
        internal int Column;
        internal float Unit = 1;
        internal Font LabelFont, NoteFont;

        internal WorkChoice(string text, EventHandler click) : base(text, null, click)
        {
            AutoSize = false;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
        }

        internal int NameWide { get { return WorkPaint.Wide(Text, LabelFont); } }
        internal int NoteWide { get { return Note.Length == 0 ? 0 : WorkPaint.Wide(Note, NoteFont); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            float s = Unit, line = Math.Max(1f, s);
            bool lit = Enabled && (Selected || Pressed);
            SmoothingMode was = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (lit)
                using (GraphicsPath plate = Neon.Cut(new RectangleF(line / 2, line / 2, Width - line, Height - line), 0, 0, 5 * s, 0))
                {
                    using (Brush wash = new SolidBrush(Color.FromArgb(24, Neon.Cyan))) graphics.FillPath(wash, plate);
                    using (Pen pen = new Pen(Color.FromArgb(190, Neon.Cyan), line)) graphics.DrawPath(pen, plate);
                }
            float x = 12 * s, y = Height / 2f, size = 4.5f * s;
            Color ink = !Enabled ? Neon.Tone(112, 94, 104) : lit || On ? Neon.Cyan : Neon.Faint;
            if (Mark == 1)
            {
                PointF[] diamond = { new PointF(x, y - size), new PointF(x + size, y), new PointF(x, y + size), new PointF(x - size, y) };
                if (On) using (Brush mark = new SolidBrush(Neon.Cyan)) graphics.FillPolygon(mark, diamond);
                else using (Pen pen = new Pen(ink, 1.2f * s)) graphics.DrawPolygon(pen, diamond);
            }
            graphics.SmoothingMode = was;
            if (Mark == 2) WorkPaint.FolderMark(graphics, new RectangleF(x - 6.5f * s, y - 5.5f * s, 13 * s, 11 * s), Enabled ? Neon.Cyan : ink, s);
            if (Mark == 3) WorkPaint.FileMark(graphics, new RectangleF(x - 4.5f * s, y - 6.5f * s, 9 * s, 13 * s), Enabled ? Neon.Cyan : ink, s);
            int left = (int)(24 * s);
            TextFormatFlags flags = WorkPaint.Line | TextFormatFlags.Left;
            Color words = !Enabled ? Neon.Tone(112, 94, 104) : On || lit ? Neon.Cyan : Neon.White;
            TextRenderer.DrawText(graphics, Text, LabelFont, new Rectangle(left, 0, Math.Max(1, Column - left), Height), words, flags);
            if (Note.Length > 0) TextRenderer.DrawText(graphics, Note, NoteFont, new Rectangle(Column, 0, Math.Max(1, Width - Column), Height), Enabled ? Neon.Faint : words, flags);
        }

        // Lays the rows out alike: one name column as wide as the widest name, one note column after it, even padding around.
        internal static void Arrange(ToolStripDropDown drop, float s)
        {
            int names = 0, notes = 0;
            foreach (ToolStripItem item in drop.Items)
            {
                WorkChoice choice = item as WorkChoice;
                if (choice == null) continue;
                names = Math.Max(names, choice.NameWide);
                notes = Math.Max(notes, choice.NoteWide);
            }
            int column = (int)(24 * s) + names + (notes > 0 ? (int)(18 * s) : 0);
            int wide = column + notes + (int)(14 * s), tall = (int)Math.Round(30 * s);
            foreach (ToolStripItem item in drop.Items)
            {
                WorkChoice choice = item as WorkChoice;
                if (choice == null) continue;
                choice.Column = column;
                choice.Size = new Size(wide, tall);
            }
        }
    }

    // A one-line text box in her look, like the Mainframe's: a borderless box in a dark well with a cut corner, cyan while
    // it has the cursor, and a faint cue while it's empty.
    internal sealed class WorkField : Control
    {
        internal readonly TextBox Box = new TextBox();
        private string cue = "";

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wide, string text);

        internal WorkField()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.IBeam;
            Box.BorderStyle = BorderStyle.None;
            Box.BackColor = GlassLook.On ? WorkPaint.FieldInterior : Neon.Well;
            Box.ForeColor = GlassLook.On ? GlassLook.White : Neon.White;
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
            Box.HandleCreated += delegate { ShowCue(); };
            Controls.Add(Box);
        }

        internal string Cue { get { return cue; } set { cue = value ?? ""; ShowCue(); } }

        private void ShowCue() { if (Box.IsHandleCreated) SendMessage(Box.Handle, 0x1501, new IntPtr(1), cue); }

        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Box.Font = Font; PerformLayout(); }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            float s = WorkPaint.Scale(this);
            int left = (int)(10 * s), height = Box.PreferredHeight;
            Box.SetBounds(left, (Height - height) / 2, Math.Max(1, Width - left * 2), height);
        }

        protected override void OnMouseDown(MouseEventArgs e) { Box.Focus(); base.OnMouseDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            float s = WorkPaint.Scale(this), line = Math.Max(1f, s);
            bool glass = GlassLook.On;
            Color well = glass ? WorkPaint.FieldInterior : Neon.Well;
            Color ink = glass ? GlassLook.White : Neon.White;
            if (Box.BackColor != well) Box.BackColor = well;
            if (Box.ForeColor != ink) Box.ForeColor = ink;
            WorkPaint.Behind(e.Graphics, this);
            RectangleF box = new RectangleF(line / 2, line / 2, Width - line, Height - line);
            if (glass) WorkPaint.GlassInput(e.Graphics, box, s, Box.Focused ? GlassLook.Cyan : Color.FromArgb(160, GlassLook.Border));
            else WorkPaint.Plate(e.Graphics, box, 5 * s, Neon.Well, Box.Focused ? Neon.Cyan : Neon.WellEdge, line);
        }
    }

    // The regular Explorer windows for adding folders and files: Windows' own folder picker (IFileOpenDialog with
    // FOS_PICKFOLDERS), which takes several folders at once, and the file picker with Multiselect.
    internal static class WorkPickers
    {
        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")] private class FileOpenDialogClass { }

        [ComImport, Guid("d57c7288-d4ad-4768-be02-9d969532d960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOpenDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint count, IntPtr types);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(IntPtr events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem folder);
            void SetFolder(IShellItem folder);
            void GetFolder(out IShellItem folder);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void GetResult(out IShellItem item);
            void AddPlace(IShellItem item, int place);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string extension);
            void Close(int result);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr filter);
            void GetResults(out IShellItemArray items);
            void GetSelectedItems(out IShellItemArray items);
        }

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr context, ref Guid handler, ref Guid id, out IntPtr result);
            void GetParent(out IShellItem parent);
            void GetDisplayName(uint kind, out IntPtr name);
            void GetAttributes(uint mask, out uint attributes);
            void Compare(IShellItem other, uint hint, out int order);
        }

        [ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemArray
        {
            void BindToHandler(IntPtr context, ref Guid handler, ref Guid id, out IntPtr result);
            void GetPropertyStore(int flags, ref Guid id, out IntPtr store);
            void GetPropertyDescriptionList(IntPtr key, ref Guid id, out IntPtr list);
            void GetAttributes(int how, uint mask, out uint attributes);
            void GetCount(out uint count);
            void GetItemAt(uint index, out IShellItem item);
            void EnumItems(out IntPtr items);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(string path, IntPtr context, ref Guid id, out IShellItem item);

        internal const uint PickFolders = 0x20, ForceFileSystem = 0x40, AllowMultiSelect = 0x200, PathMustExist = 0x800, NoChangeDir = 0x8;

        // What the last folder picker said its options were once they were set, so the smoke test can see them.
        internal static uint Opened;

        // Empty when they cancel.
        internal static string[] Folders(IWin32Window owner, string title, string start)
        {
            IFileOpenDialog dialog = (IFileOpenDialog)new FileOpenDialogClass();
            try
            {
                uint options;
                dialog.GetOptions(out options);
                dialog.SetOptions(options | PickFolders | ForceFileSystem | AllowMultiSelect | PathMustExist | NoChangeDir);
                dialog.GetOptions(out Opened);
                dialog.SetTitle(title);
                dialog.SetOkButtonLabel("Add");
                if (!string.IsNullOrEmpty(start) && Directory.Exists(start))
                {
                    try
                    {
                        Guid item = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");
                        IShellItem folder;
                        SHCreateItemFromParsingName(start, IntPtr.Zero, ref item, out folder);
                        dialog.SetFolder(folder);
                        Marshal.ReleaseComObject(folder);
                    }
                    catch (Exception) { }
                }
                int shown = dialog.Show(owner == null ? IntPtr.Zero : owner.Handle);
                if (shown != 0) return new string[0];
                IShellItemArray results;
                dialog.GetResults(out results);
                uint count;
                results.GetCount(out count);
                List<string> paths = new List<string>();
                for (uint i = 0; i < count; i++)
                {
                    IShellItem item;
                    results.GetItemAt(i, out item);
                    IntPtr name;
                    item.GetDisplayName(0x80058000, out name);
                    try { string path = Marshal.PtrToStringUni(name); if (!string.IsNullOrEmpty(path)) paths.Add(path); }
                    finally { Marshal.FreeCoTaskMem(name); Marshal.ReleaseComObject(item); }
                }
                Marshal.ReleaseComObject(results);
                return paths.ToArray();
            }
            finally { Marshal.ReleaseComObject(dialog); }
        }

        internal static string[] Files(IWin32Window owner, string title, string start)
        {
            using (OpenFileDialog picker = new OpenFileDialog { Multiselect = true, Title = title, CheckFileExists = true, RestoreDirectory = true, Filter = "All files (*.*)|*.*" })
            {
                if (!string.IsNullOrEmpty(start) && Directory.Exists(start)) picker.InitialDirectory = start;
                return picker.ShowDialog(owner) == DialogResult.OK ? picker.FileNames : new string[0];
            }
        }
    }
}
