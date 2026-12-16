using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace CapriDesktop
{
    // Her glass look. The old windows (call panel, workspace, notices, her bubble) draw it from the palette and helpers
    // below while On, and fall back to Neon's look in Black, White and Grey. The glass Mainframe, her glass menu and her
    // sigil turn grey in Black, White and Grey through Map, and in Night City follow Neon's Night City palette through
    // Paint, so a code mod that rewrites it repaints them (issue #532); as shipped they draw exactly as before.
    // GlassD2D.Rgba, GlassCallMenu and GlassCallSigil > Map > Paint; Neon.UseLook > Capri.GlassPaletteUsed > Recolour;
    // SmokeMainframeColours > Unreadable; SmokeGlassPalette > PaletteUnreadable.
    internal static class GlassLook
    {
        internal static bool? Forced;

        internal static bool On
        {
            get
            {
                if (Forced.HasValue) return Forced.Value;
                return !MainframeGlass.Legacy && !Neon.Mono;
            }
        }

        internal static readonly Color Base = Color.FromArgb(22, 10, 14);
        internal static readonly Color Wine = Color.FromArgb(34, 14, 20);
        internal static readonly Color Well = Color.FromArgb(28, 12, 17);
        internal static readonly Color Border = Color.FromArgb(232, 66, 70);
        internal static readonly Color Ink = Color.FromArgb(245, 128, 120);
        internal static readonly Color Coral = Color.FromArgb(240, 96, 90);
        internal static readonly Color Red = Color.FromArgb(255, 95, 88);
        internal static readonly Color Dim = Color.FromArgb(181, 112, 107);
        internal static readonly Color Faint = Color.FromArgb(128, 84, 84);
        internal static readonly Color White = Color.FromArgb(242, 236, 238);
        internal static readonly Color Cyan = Color.FromArgb(94, 240, 246);
        internal static readonly Color Dark = Color.FromArgb(30, 12, 16);
        internal static readonly Color Gold = Color.FromArgb(244, 214, 70);


        private static readonly Dictionary<string, Font> made = new Dictionary<string, Font>();

        private static Font Make(string resource, float pixels, string fallback, FontStyle fallbackStyle)
        {
            string key = resource + "|" + pixels.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            Font font;
            if (made.TryGetValue(key, out font)) return font;
            FontFamily family = Look.Face(resource);
            if (family != null)
            {
                FontStyle style = family.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : family.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Italic;
                try { font = new Font(family, pixels, style, GraphicsUnit.Pixel); }
                catch (ArgumentException) { font = null; }
            }
            if (font == null) font = new Font(fallback, pixels, fallbackStyle, GraphicsUnit.Pixel);
            made[key] = font;
            return font;
        }

        internal static Font Title(float pixels) { return Make("Capri.Font.Title.ttf", pixels, "Bahnschrift", FontStyle.Bold); }
        internal static Font Label(float pixels) { return Make("Capri.Font.Rajdhani-Bold.ttf", pixels, "Bahnschrift", FontStyle.Bold); }
        internal static Font Semi(float pixels) { return Make("Capri.Font.Rajdhani-SemiBold.ttf", pixels, "Bahnschrift", FontStyle.Regular); }
        internal static Font Mono(float pixels) { return Make("Capri.Font.Mono.ttf", pixels, "Consolas", FontStyle.Regular); }

        internal static void Quality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }

        internal static float Measure(Graphics g, string text, Font font) { return g.MeasureString(text ?? "", font, PointF.Empty, StringFormat.GenericTypographic).Width; }

        internal static float Measure(Graphics g, string text, Font font, float track)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            float width = 0;
            foreach (char letter in text) width += Advance(g, letter, font);
            return width + track * (text.Length - 1);
        }

        private static float Advance(Graphics g, char letter, Font font)
        {
            if (letter == ' ') return Measure(g, "n", font) * 0.6f;
            return Measure(g, letter.ToString(), font);
        }

        internal static void Text(Graphics g, string text, Font font, RectangleF box, Color colour, StringAlignment align = StringAlignment.Near, float track = 0)
        {
            text = text ?? "";
            if (track > 0 && Measure(g, text, font, track) <= box.Width)
            {
                float width = Measure(g, text, font, track);
                float x = align == StringAlignment.Near ? box.Left : align == StringAlignment.Center ? box.Left + (box.Width - width) / 2 : box.Right - width;
                using (StringFormat format = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center })
                using (Brush ink = new SolidBrush(colour))
                    foreach (char letter in text)
                    {
                        if (letter != ' ') g.DrawString(letter.ToString(), font, ink, new RectangleF(x, box.Top, box.Width, box.Height), format);
                        x += Advance(g, letter, font) + track;
                    }
                return;
            }
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            using (Brush ink = new SolidBrush(colour))
            {
                format.Alignment = align;
                format.LineAlignment = StringAlignment.Center;
                format.FormatFlags |= StringFormatFlags.NoWrap;
                format.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(text, font, ink, box, format);
            }
        }


        internal static GraphicsPath Cut(RectangleF box, float topLeft, float topRight, float bottomRight, float bottomLeft) { return Neon.Cut(box, topLeft, topRight, bottomRight, bottomLeft); }

        internal static GraphicsPath Shape(RectangleF box, float s) { return Cut(box, 0, 22 * s, 10 * s, 0); }

        internal static void Stripes(Graphics g, GraphicsPath inside, Color colour, float width, float every)
        {
            if (colour.A == 0 || every <= 0) return;
            RectangleF box = inside.GetBounds();
            GraphicsState state = g.Save();
            g.SetClip(inside, CombineMode.Intersect);
            SmoothingMode was = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            using (Pen line = new Pen(colour, width))
                for (float x = box.Left - box.Height; x < box.Right; x += every)
                    g.DrawLine(line, x, box.Bottom, x + box.Height, box.Top);
            g.SmoothingMode = was;
            g.Restore(state);
        }

        internal static void Ground(Graphics g, Size size, float s)
        {
            RectangleF box = new RectangleF(0, 0, size.Width, size.Height);
            using (Brush fill = new SolidBrush(Base)) g.FillRectangle(fill, box);
            using (LinearGradientBrush glow = new LinearGradientBrush(new RectangleF(0, -1, 16, Math.Max(2, 220 * s)), Color.FromArgb(60, 110, 22, 34), Color.FromArgb(0, 110, 22, 34), LinearGradientMode.Vertical))
                g.FillRectangle(glow, 0, 0, size.Width, Math.Min(size.Height, 220 * s));
            float every = 32 * s;
            using (Pen grid = new Pen(Color.FromArgb(14, 255, 95, 88), Math.Max(1, s)))
            {
                for (float x = every; x < size.Width; x += every) g.DrawLine(grid, x, 0, x, size.Height);
                for (float y = every; y < size.Height; y += every) g.DrawLine(grid, 0, y, size.Width, y);
            }
            using (Pen scan = new Pen(Color.FromArgb(6, 255, 255, 255), 1))
                for (float y = 0; y < size.Height; y += Math.Max(2, 3 * s)) g.DrawLine(scan, 0, y, size.Width, y);
        }

        internal static void Rim(Graphics g, Size size, float s)
        {
            SmoothingMode was = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float half = Math.Max(1, 1.5f * s) / 2;
            RectangleF box = new RectangleF(half, half, size.Width - half * 2 - 0.5f, size.Height - half * 2 - 0.5f);
            using (GraphicsPath edge = Shape(box, s))
            using (Pen line = new Pen(Color.FromArgb(210, Border), Math.Max(1, 1.5f * s)))
                g.DrawPath(line, edge);
            using (Pen hot = new Pen(Red, 3 * s))
            {
                float cut = 22 * s, inset = 1.5f * s;
                g.DrawLines(hot, new[] { new PointF(box.Right - cut - 40 * s, box.Top + inset), new PointF(box.Right - cut, box.Top + inset), new PointF(box.Right - inset, box.Top + cut), new PointF(box.Right - inset, box.Top + cut + 26 * s) });
                g.DrawLine(hot, box.Left + inset, box.Bottom - 30 * s, box.Left + inset, box.Bottom - inset);
                g.DrawLine(hot, box.Left + inset, box.Bottom - inset, box.Left + 30 * s, box.Bottom - inset);
            }
            g.SmoothingMode = was;
        }

        internal static void Clip(Control window, float s)
        {
            Region old = window.Region;
            using (GraphicsPath hull = Shape(new RectangleF(0, 0, window.Width, window.Height), s)) window.Region = new Region(hull);
            if (old != null) old.Dispose();
        }

        internal static void Behind(Graphics g, Control control, float s)
        {
            Form window = control.FindForm();
            if (window == null) { Ground(g, control.Size, s); return; }
            int x = 0, y = 0;
            for (Control at = control; at != null && at != window; at = at.Parent) { x += at.Left; y += at.Top; }
            GraphicsState state = g.Save();
            g.TranslateTransform(-x, -y);
            Ground(g, window.ClientSize, s);
            g.Restore(state);
        }

        internal static void Heading(Graphics g, string text, string count, float x, float y, float s, float pixels = 20)
        {
            Font font = Title(pixels * s);
            float width = Measure(g, text, font, 1.2f * s);
            Text(g, text, font, new RectangleF(x, y, width + 4 * s, pixels * 1.4f * s), Ink, StringAlignment.Near, 1.2f * s);
            if (!string.IsNullOrEmpty(count)) Text(g, count, Label(12 * s), new RectangleF(x + width + 10 * s, y + 3 * s, 120 * s, pixels * 1.4f * s), Coral, StringAlignment.Near, 1.5f * s);
        }

        internal static void Plate(Graphics g, RectangleF box, float s, bool hot, bool lit, float cut = 8)
        {
            using (GraphicsPath shape = Cut(box, cut * s, 0, 0, 0))
            {
                using (LinearGradientBrush fade = new LinearGradientBrush(new RectangleF(box.Left, box.Top - 1, box.Width, box.Height + 2),
                    lit ? Color.FromArgb(235, 38, 26, 36) : Color.FromArgb(235, 52, 18, 26), lit ? Color.FromArgb(240, 18, 12, 18) : Color.FromArgb(240, 26, 10, 15), LinearGradientMode.Vertical))
                    g.FillPath(fade, shape);
                Stripes(g, shape, lit ? Color.FromArgb(20, Cyan) : Color.FromArgb(hot ? 34 : 24, Red), 2 * s, 7 * s);
                using (Pen rim = new Pen(lit ? Color.FromArgb(220, Cyan) : hot ? Color.FromArgb(230, Coral) : Color.FromArgb(120, Border), Math.Max(1, s)))
                    g.DrawPath(rim, shape);
            }
            if (lit) Brackets(g, RectangleF.Inflate(box, 3 * s, 3 * s), Cyan, s);
        }

        internal static void Brackets(Graphics g, RectangleF box, Color colour, float s)
        {
            float arm = 10 * s;
            using (Pen pen = new Pen(colour, 2 * s))
            {
                g.DrawLines(pen, new[] { new PointF(box.Left, box.Top + arm), new PointF(box.Left, box.Top), new PointF(box.Left + arm, box.Top) });
                g.DrawLines(pen, new[] { new PointF(box.Right - arm, box.Top), new PointF(box.Right, box.Top), new PointF(box.Right, box.Top + arm) });
                g.DrawLines(pen, new[] { new PointF(box.Right, box.Bottom - arm), new PointF(box.Right, box.Bottom), new PointF(box.Right - arm, box.Bottom) });
                g.DrawLines(pen, new[] { new PointF(box.Left + arm, box.Bottom), new PointF(box.Left, box.Bottom), new PointF(box.Left, box.Bottom - arm) });
            }
        }

        internal static void Field(Graphics g, RectangleF box, float s, Color rim, float topRight = 0)
        {
            using (GraphicsPath shape = Cut(box, 0, topRight * s, 8 * s, 0))
            {
                using (Brush fill = new SolidBrush(Color.FromArgb(235, 16, 8, 11))) g.FillPath(fill, shape);
                using (Pen line = new Pen(rim, Math.Max(1, s))) g.DrawPath(line, shape);
            }
        }

        internal static void Chip(Graphics g, RectangleF box, string text, Font font, float s, bool hot, Color? tint = null)
        {
            Color colour = tint ?? Coral;
            using (GraphicsPath shape = Cut(box, 0, 0, 6 * s, 0))
            {
                using (Brush fill = new SolidBrush(hot ? colour : Color.FromArgb(220, 30, 12, 17))) g.FillPath(fill, shape);
                using (Pen line = new Pen(colour, Math.Max(1, s))) g.DrawPath(line, shape);
            }
            if (!string.IsNullOrEmpty(text)) Text(g, text, font, box, hot ? Dark : colour == Coral ? Ink : colour, StringAlignment.Center, 1.2f * s);
        }

        internal static void Cta(Graphics g, RectangleF box, string text, Font font, float s, bool hot, Color? tint = null)
        {
            Color colour = tint ?? Cyan;
            using (GraphicsPath shape = Cut(box, 0, 0, Math.Min(12 * s, box.Height / 3), 0))
            {
                using (Brush fill = new SolidBrush(hot ? Lighter(colour) : colour)) g.FillPath(fill, shape);
            }
            if (!string.IsNullOrEmpty(text)) Text(g, text, font, box, Dark, StringAlignment.Center, 2 * s);
        }

        internal static Color Lighter(Color colour)
        {
            return Color.FromArgb(colour.A, colour.R + (255 - colour.R) / 3, colour.G + (255 - colour.G) / 3, colour.B + (255 - colour.B) / 3);
        }

        internal static void Meter(Graphics g, RectangleF box, float value, Color colour)
        {
            using (Brush track = new SolidBrush(Color.FromArgb(70, Border))) g.FillRectangle(track, box);
            float width = box.Width * Math.Max(0, Math.Min(1, value));
            if (width > 0) using (Brush lit = new SolidBrush(colour)) g.FillRectangle(lit, box.Left, box.Top, width, box.Height);
        }

        internal static void Rule(Graphics g, float x1, float x2, float y, float s, int alpha = 110)
        {
            using (Pen line = new Pen(Color.FromArgb(alpha, Border), Math.Max(1, s))) g.DrawLine(line, x1, y, x2, y);
        }

        internal static readonly Color Frost = Color.FromArgb(40, 52, 30, 36);
        // Turned-off rows: Night City keeps them as shipped, the grey looks draw them a little stronger so they still read.
        internal static float Off { get { return OffIn(Shade); } }

        internal static float OffIn(int look) { return look > 0 ? .62f : .45f; }
        [ThreadStatic] private static int exact;

        // The look the glass draws in now: Night City while her own picked colours, like a hair swatch, are drawn.
        internal static int Shade { get { return exact > 0 ? 0 : Neon.Shade; } }

        // What every glass colour cache is keyed on: the look, and in Night City the palette a mod may have rewritten.
        internal static int Key
        {
            get
            {
                if (exact > 0) return 0;
                if (Neon.Shade > 0) return -Neon.Shade;
                Refresh(false);
                return repainted ? (paintedStamp & 0x3FFFFFFF) | 0x40000000 : 0;
            }
        }

        internal static bool Painted { get { Refresh(false); return repainted; } }

        internal static Color Map(Color colour) { return exact > 0 ? colour : Map(colour, Neon.Shade); }

        internal static Exactly Exact() { exact++; return new Exactly(); }

        internal struct Exactly : IDisposable { public void Dispose() { exact--; } }

        internal static Color Map(Color colour, int look)
        {
            if (colour.A == 0) return colour;
            if (look <= 0) return Paint(colour);
            float luma = .299f * colour.R + .587f * colour.G + .114f * colour.B;
            bool surface = luma < 90;
            float lift = Math.Min(1, Math.Max(0, (luma - 90) / 116f));
            bool cyan = IsCyan(colour);
            float tone;
            if (look == 1) tone = surface ? luma * .55f : cyan ? 255 : 178 + 62 * lift;
            else if (look == 2) tone = surface ? 255 - luma * .45f : cyan ? 0 : 92 - 70 * lift;
            else tone = surface ? 50 + luma * .4f : cyan ? 255 : 190 + 36 * lift;
            int grey = (int)Math.Round(Math.Max(0, Math.Min(255, tone)));
            int alpha = surface && colour.A >= 190 ? Math.Max((int)colour.A, look == 2 ? 242 : 234) : colour.A;
            return Color.FromArgb(alpha, grey, grey, grey);
        }

        private static bool IsCyan(Color colour)
        {
            return colour.GetSaturation() > .35f && colour.GetHue() >= 160 && colour.GetHue() <= 200 && colour.GetBrightness() > .3f;
        }

        // Each Night City glass colour follows one of Neon's Night City roles: dark wine surfaces follow Glow, reds and
        // salmons follow Hot, cyan follows Cyan, gold follows Amber and near-whites follow White. A role still as shipped
        // leaves its colours exactly as they were; a changed one carries its hue, saturation and lightness change over.
        internal const int GlowRole = 1, WhiteRole = 5, HotRole = 11, CyanRole = 12, AmberRole = 21;
        internal const double ReadableText = 5;
        private static readonly object paintGate = new object();
        private static readonly Dictionary<int, Color> painted = new Dictionary<int, Color>();
        private static int paintedStamp, paintedTick;
        private static bool paintedOnce, repainted;

        internal static void Refresh(bool now)
        {
            int tick = Environment.TickCount;
            if (!now && paintedOnce && tick == paintedTick) return;
            int stamp = Neon.NightCityStamp;
            lock (paintGate)
            {
                paintedTick = tick;
                if (paintedOnce && stamp == paintedStamp) return;
                painted.Clear();
                paintedStamp = stamp;
                repainted = RolesMoved();
                paintedOnce = true;
            }
        }

        internal static Color Paint(Color colour)
        {
            Refresh(false);
            if (!repainted || colour.A == 0) return colour;
            int key = colour.ToArgb();
            Color done;
            int stamp;
            lock (paintGate)
            {
                if (painted.TryGetValue(key, out done)) return done;
                stamp = paintedStamp;
            }
            done = Repainted(colour);
            lock (paintGate) if (stamp == paintedStamp) painted[key] = done;
            return done;
        }

        internal static int RoleOf(Color colour)
        {
            float hue = colour.GetHue(), saturation = colour.GetSaturation(), light = colour.GetBrightness();
            if (IsCyan(colour)) return CyanRole;
            if (light > .85f && saturation < .3f) return WhiteRole;
            if (hue >= 35 && hue <= 65 && saturation > .5f && light > .4f) return AmberRole;
            if ((hue >= 330 || hue <= 20) && saturation > .15f) return Surface(colour) ? GlowRole : HotRole;
            return -1;
        }

        private static bool Surface(Color colour) { return .299f * colour.R + .587f * colour.G + .114f * colour.B < 90; }

        private static readonly int[] Roles = { GlowRole, WhiteRole, HotRole, CyanRole, AmberRole };

        private static bool Moved(int role)
        {
            Color[] night = Neon.LookColours(0);
            return role >= 0 && role < night.Length && role < Neon.NightCityShipped.Length && night[role].ToArgb() != Neon.NightCityShipped[role].ToArgb();
        }

        private static bool RolesMoved()
        {
            foreach (int role in Roles) if (Moved(role)) return true;
            return false;
        }

        // Only what a changed slot touches moves: its own colours, and the words and edges that sit on a changed ground.
        private static Color Repainted(Color colour)
        {
            int role = RoleOf(colour);
            bool own = Moved(role);
            Color moved = own ? Follow(colour, Neon.NightCityShipped[role], Neon.LookColours(0)[role]) : colour;
            if (Surface(colour)) return own ? Ground(moved) : colour;
            return own || Moved(GlowRole) ? Readable(moved) : colour;
        }

        private static Color Follow(Color colour, Color from, Color to)
        {
            float hue = colour.GetHue() + to.GetHue() - from.GetHue();
            float saturation = from.GetSaturation() > 0 ? colour.GetSaturation() * to.GetSaturation() / from.GetSaturation() : to.GetSaturation();
            float light = colour.GetBrightness(), fromLight = from.GetBrightness(), toLight = to.GetBrightness();
            if (light <= fromLight) light = fromLight > 0 ? light * toLight / fromLight : toLight;
            else light = fromLight < 1 ? 1 - (1 - light) * (1 - toLight) / (1 - fromLight) : toLight;
            return FromHsl(colour.A, hue, saturation, light);
        }

        // The glass is a dark design: no ink reads on a middle grey against both the tile and the darker help card, so a
        // palette's tiles end dark before her words are fitted to them.
        private static Color Ground(Color colour)
        {
            if (Luminance(colour) <= .06) return colour;
            float hue = colour.GetHue(), saturation = colour.GetSaturation(), light = colour.GetBrightness();
            for (int step = 1; step <= 34; step++)
            {
                Color tried = FromHsl(colour.A, hue, saturation, light - .03f * step);
                if (Luminance(tried) <= .06) return tried;
            }
            return Color.FromArgb(colour.A, 0, 0, 0);
        }

        // The guard against a palette that hides her words: ink and edges keep 5:1 against both Settings grounds they sit
        // on, the tile and the darker help card, over her own glass, moving lighter or darker by the least that reads, so a
        // mod can recolour her but not blank her out. Like Night City as shipped, it doesn't promise that over a white
        // desktop seen through the glass.
        private static Color Readable(Color colour)
        {
            Color panel = Panel(0, Paint(Base)), card = Over(Paint(GlassUi.CardFill), panel, 1);
            if (Reads(colour, panel, card)) return colour;
            float hue = colour.GetHue(), saturation = colour.GetSaturation(), light = colour.GetBrightness();
            for (int step = 1; step <= 25; step++)
                foreach (int way in new[] { 1, -1 })
                {
                    Color tried = FromHsl(colour.A, hue, saturation, light + way * .04f * step);
                    if (Reads(tried, panel, card)) return tried;
                }
            Color white = Color.FromArgb(colour.A, 255, 255, 255), black = Color.FromArgb(colour.A, 0, 0, 0);
            return Math.Min(Ratio(white, panel), Ratio(white, card)) >= Math.Min(Ratio(black, panel), Ratio(black, card)) ? white : black;
        }

        private static bool Reads(Color colour, Color panel, Color card)
        {
            float opacity = colour.A >= 128 ? 1 : 255f / Math.Max(1, (int)colour.A);
            return Ratio(Over(colour, panel, opacity), panel) >= ReadableText && Ratio(Over(colour, card, opacity), card) >= ReadableText;
        }

        private static Color FromHsl(int alpha, float hue, float saturation, float light)
        {
            hue = ((hue % 360) + 360) % 360 / 360f;
            saturation = Math.Max(0, Math.Min(1, saturation));
            light = Math.Max(0, Math.Min(1, light));
            if (saturation == 0) { int grey = (int)Math.Round(light * 255); return Color.FromArgb(alpha, grey, grey, grey); }
            float upper = light < .5f ? light * (1 + saturation) : light + saturation - light * saturation, lower = 2 * light - upper;
            return Color.FromArgb(alpha, HslChannel(lower, upper, hue + 1 / 3f), HslChannel(lower, upper, hue), HslChannel(lower, upper, hue - 1 / 3f));
        }

        private static int HslChannel(float lower, float upper, float at)
        {
            if (at < 0) at += 1;
            if (at > 1) at -= 1;
            float value = at < 1 / 6f ? lower + (upper - lower) * 6 * at : at < .5f ? upper : at < 2 / 3f ? lower + (upper - lower) * (2 / 3f - at) * 6 : lower;
            return (int)Math.Round(Math.Max(0, Math.Min(1, value)) * 255);
        }

        private sealed class Part
        {
            internal string Name;
            internal double Need;
            internal Color Ink;
            internal bool Dimmed, City;
            internal Func<int, Color, Color> Ground;
        }

        private static Color Over(Color top, Color under, float opacity)
        {
            float alpha = top.A / 255f * opacity;
            return Color.FromArgb((int)Math.Round(top.R * alpha + under.R * (1 - alpha)), (int)Math.Round(top.G * alpha + under.G * (1 - alpha)), (int)Math.Round(top.B * alpha + under.B * (1 - alpha)));
        }

        private static double Channel(int value)
        {
            double scaled = value / 255.0;
            return scaled <= .04045 ? scaled / 12.92 : Math.Pow((scaled + .055) / 1.055, 2.4);
        }

        internal static double Ratio(Color a, Color b)
        {
            double first = Luminance(a), second = Luminance(b);
            return (Math.Max(first, second) + .05) / (Math.Min(first, second) + .05);
        }

        private static double Luminance(Color colour)
        {
            return .2126 * Channel(colour.R) + .7152 * Channel(colour.G) + .0722 * Channel(colour.B);
        }

        private static Color Panel(int look, Color desk) { return Over(Map(GlassUi.Panel, look), Over(Map(Frost, look), desk, 1), 1); }

        private static Color Card(int look, Color desk) { return Over(Map(GlassUi.CardFill, look), Panel(look, desk), 1); }

        private static Color Lit(int look, Color desk) { return Over(Map(Color.FromArgb(13, GlassUi.Cyan), look), Panel(look, desk), 1); }

        // What a part of Settings > Capri sits on, from the desktop up: the acrylic tint, the panel, then a row or the
        // help card. The words above the glass sit on the bare desktop with no ground to promise, so they aren't checked.
        private static List<Part> Parts(int look)
        {
            Func<int, Color, Color> panel = Panel, card = Card, lit = Lit;
            return new List<Part>
            {
                new Part { Name = "Row label", Need = 4.5, Ink = GlassUi.Ink, Ground = panel },
                new Part { Name = "Value", Need = 4.5, Ink = GlassUi.Ink, Ground = panel },
                new Part { Name = "Highlighted value", Need = 4.5, Ink = GlassUi.Cyan, Ground = lit, City = true },
                new Part { Name = "Caption", Need = 4.5, Ink = GlassSettings.Mute, Ground = panel },
                new Part { Name = "Dim caption", Need = 4.5, Ink = GlassSheetKit.Dim, Ground = panel },
                new Part { Name = "Section name", Need = 3, Ink = GlassUi.Red, Ground = panel },
                new Part { Name = "Turned-off row", Need = 3, Ink = GlassUi.Ink, Dimmed = true, Ground = panel },
                new Part { Name = "Button text", Need = 4.5, Ink = GlassUi.Salmon, Ground = panel },
                new Part { Name = "Button rim", Need = 3, Ink = GlassUi.ButtonRim, Ground = panel },
                new Part { Name = "Arrows and checkbox", Need = 3, Ink = GlassUi.Red, Ground = panel },
                new Part { Name = "Help box title", Need = 4.5, Ink = GlassUi.Red, Ground = card },
                new Part { Name = "Help box tag", Need = 4.5, Ink = GlassSettings.Tag, Ground = card },
                new Part { Name = "Help box value", Need = 4.5, Ink = GlassUi.Gold, Ground = card, City = true },
                new Part { Name = "Help box text", Need = 4.5, Ink = GlassUi.Ink, Ground = card, City = true },
                new Part { Name = "Help box rim", Need = 3, Ink = GlassUi.CardRimIn(look), Ground = panel },
            };
        }

        // With a rewritten Night City palette: the first word of Settings > Capri under 4.5:1 against its own tile (the
        // tile over her own glass ground, as the guard in Readable sees it). Null when every word reads.
        internal static string PaletteUnreadable()
        {
            Color backing = Paint(Base);
            foreach (Part part in Parts(0))
            {
                if (part.Need < 4.5 || part.Dimmed) continue;
                Color ground = part.Ground(0, backing);
                double ratio = Ratio(Over(Map(part.Ink, 0), ground, 1), ground);
                if (ratio < part.Need) return part.Name + " is " + ratio.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ":1 on its tile";
            }
            return null;
        }

        // The first part of Settings > Capri that's too faint in this look over a white or a near-black desktop: 4.5:1 for
        // text, 3:1 for large text, edges and turned-off rows. Night City is checked only on the parts it already passed as
        // shipped. Null when every part reads.
        internal static string Unreadable(int look)
        {
            Color[] desks = { Color.White, Color.FromArgb(10, 10, 14) };
            foreach (Part part in Parts(look))
            {
                if (look == 0 && !part.City) continue;
                float opacity = part.Dimmed ? OffIn(look) : 1;
                foreach (Color desk in desks)
                {
                    Color ground = part.Ground(look, desk);
                    double ratio = Ratio(Over(Map(part.Ink, look), ground, opacity), ground);
                    if (ratio < part.Need)
                        return part.Name + " is " + ratio.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ":1 over a " + (desk.R > 128 ? "light" : "dark") + " desktop";
                }
            }
            return null;
        }
    }
}
