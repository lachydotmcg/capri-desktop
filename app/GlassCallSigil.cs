using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CapriDesktop
{
    internal static class GlassCallSigil
    {
        internal const int Count = 5;
        internal const float Top = 158;
        private const float Middle = 79, Radius = 88, Step = 19.5f, PlateHigh = 23, PlateWide = 178, Tip = 10, Lean = 5;
        private const float Left = -14, Lens = 430, Yaw = 17, Pop = 26, Inset = 24, Portal = Left - 8;
        internal static readonly Color Wine = Color.FromArgb(34, 14, 20), Rose = Color.FromArgb(240, 96, 90), Ink = Color.FromArgb(245, 128, 120);
        internal static readonly Color Bright = Color.FromArgb(255, 236, 232), Cyan = Color.FromArgb(68, 225, 240);

        private static PointF Project(float x, float y, float z)
        {
            double yaw = Yaw * Math.PI / 180;
            float wide = (float)(x * Math.Cos(yaw)), deep = (float)(z - x * Math.Sin(yaw));
            float lens = Lens / (Lens + deep);
            return new PointF(Left + wide * lens, Middle + y * lens);
        }

        private static PointF OnDrum(float x, float angle, float lift)
        {
            double a = angle * Math.PI / 180;
            return Project(x, (float)(Radius * Math.Sin(a)), (float)(Radius * (1 - Math.Cos(a))) - lift);
        }

        internal static PointF[] Plate(int index, float pop, float slide)
        {
            float angle = (index - (Count - 1) / 2f) * Step;
            float half = (float)(PlateHigh / 2 / Radius * 180 / Math.PI);
            float shift = -(1 - slide) * (PlateWide + Inset) + pop * 8, lift = pop * Pop, end = PlateWide + shift;
            return new[]
            {
                OnDrum(shift - Inset + Lean, angle - half, lift),
                OnDrum(end - Tip, angle - half, lift),
                OnDrum(end, angle, lift),
                OnDrum(end - Tip, angle + half, lift),
                OnDrum(shift - Inset, angle + half, lift)
            };
        }

        internal static bool Inside(PointF[] shape, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
                if ((shape[i].Y > y) != (shape[j].Y > y) && x < (shape[j].X - shape[i].X) * (y - shape[i].Y) / (shape[j].Y - shape[i].Y) + shape[i].X)
                    inside = !inside;
            return inside;
        }

        internal static int At(float x, float y)
        {
            if (x < Portal) return -1;
            for (int i = 0; i < Count; i++) if (Inside(Plate(i, 0, 1), x, y)) return i;
            return -1;
        }

        internal static PointF Centre(int index)
        {
            PointF[] shape = Plate(index, 0, 1);
            return new PointF((shape[0].X + shape[1].X + shape[3].X + shape[4].X) / 4, (shape[0].Y + shape[4].Y) / 2);
        }

        private static PointF[] Blade(float x, float top, float bottom, float wide, float grow)
        {
            float middle = (top + bottom) / 2, half = (bottom - top) / 2 * grow;
            const int steps = 24;
            PointF[] shape = new PointF[steps * 2];
            for (int i = 0; i < steps; i++)
            {
                float u = i / (float)(steps - 1), y = middle - half + 2 * half * u;
                float w = wide / 2 * (float)Math.Pow(Math.Sin(Math.PI * u), .7);
                shape[i] = new PointF(x - w, y);
                shape[steps * 2 - 1 - i] = new PointF(x + w, y);
            }
            return shape;
        }

        private static PointF[] Zigzag(PointF[] line, float wide, float reach)
        {
            List<PointF> points = new List<PointF>();
            List<float> widths = new List<float>();
            float total = 0;
            for (int i = 1; i < line.Length; i++) total += Distance(line[i - 1], line[i]);
            float want = total * Math.Max(0, Math.Min(1, reach)), walked = 0;
            points.Add(line[0]);
            for (int i = 1; i < line.Length && walked < want; i++)
            {
                float step = Distance(line[i - 1], line[i]);
                if (walked + step <= want) points.Add(line[i]);
                else points.Add(Lerp(line[i - 1], line[i], (want - walked) / step));
                walked += step;
            }
            if (points.Count < 2) return null;
            float along = 0;
            for (int i = 0; i < points.Count; i++)
            {
                if (i > 0) along += Distance(points[i - 1], points[i]);
                float u = along / total;
                widths.Add(wide * Math.Min(1, Math.Min(u / .16f, (1 - u) / .3f)));
            }
            PointF[] shape = new PointF[points.Count * 2];
            for (int i = 0; i < points.Count; i++)
            {
                PointF before = Normal(points[Math.Max(0, i - 1)], points[Math.Max(1, i)]);
                PointF after = Normal(points[Math.Min(points.Count - 2, i)], points[Math.Min(points.Count - 1, i + 1)]);
                PointF miter = new PointF(before.X + after.X, before.Y + after.Y);
                float length = (float)Math.Sqrt(miter.X * miter.X + miter.Y * miter.Y);
                if (length < .001f) miter = before; else miter = new PointF(miter.X / length, miter.Y / length);
                float scale = widths[i] / 2 / Math.Max(.3f, miter.X * before.X + miter.Y * before.Y);
                shape[i] = new PointF(points[i].X + miter.X * scale, points[i].Y + miter.Y * scale);
                shape[shape.Length - 1 - i] = new PointF(points[i].X - miter.X * scale, points[i].Y - miter.Y * scale);
            }
            return shape;
        }

        private static float Distance(PointF a, PointF b) { return (float)Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)); }

        private static PointF Normal(PointF a, PointF b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y, length = Math.Max(.0001f, (float)Math.Sqrt(dx * dx + dy * dy));
            return new PointF(-dy / length, dx / length);
        }

        private static float Grow(float t, float start, float length) { return Math.Max(0, Math.Min(1, (t - start) / length)); }

        private static float Out(float t) { return 1 - (1 - t) * (1 - t) * (1 - t); }

        internal static List<PointF[]> Shapes(float t)
        {
            List<PointF[]> shapes = new List<PointF[]>();
            float spine = Out(Grow(t, 0, .45f));
            if (spine <= 0) return shapes;
            float x = Left - 8;
            shapes.Add(Blade(x, Middle - 94, Middle + 94, 7.5f, spine));
            PointF[] line =
            {
                new PointF(x + 2, Middle - 70), new PointF(x - 38, Middle - 44), new PointF(x + 3, Middle - 18),
                new PointF(x - 46, Middle + 8), new PointF(x + 7, Middle + 44), new PointF(x - 14, Middle + 66), new PointF(x + 12, Middle + 100)
            };
            PointF[] zig = Zigzag(line, 6.5f, Out(Grow(t, .2f, .8f)));
            if (zig != null) shapes.Add(zig);
            float r = 5 * Out(Grow(t, .35f, .4f));
            if (r > 0) shapes.Add(new[] { new PointF(x - r * 1.3f, Middle + 30), new PointF(x, Middle + 30 - r * 1.6f), new PointF(x + r * 1.3f, Middle + 30), new PointF(x, Middle + 30 + r * 1.6f) });
            return shapes;
        }

        internal static void DrawSigil(Graphics g, float k, float t, float opacity)
        {
            if (opacity <= 0) return;
            List<PointF[]> shapes = Shapes(t);
            GraphicsState saved = g.Save();
            g.ScaleTransform(k, k);
            int glow = (int)Math.Round(46 * opacity), solid = (int)Math.Round(255 * opacity);
            using (Pen halo = new Pen(Color.FromArgb(glow, Rose), 5f) { LineJoin = LineJoin.Round })
            using (Pen haze = new Pen(Color.FromArgb(glow / 2, Rose), 10f) { LineJoin = LineJoin.Round })
            using (Brush fill = new SolidBrush(Color.FromArgb(solid, Rose)))
            {
                foreach (PointF[] shape in shapes) g.DrawPolygon(haze, shape);
                foreach (PointF[] shape in shapes) g.DrawPolygon(halo, shape);
                foreach (PointF[] shape in shapes) g.FillPolygon(fill, shape);
            }
            g.Restore(saved);
        }

        internal static void DrawPlate(Graphics g, float k, int index, string name, float light, float slide, bool live, Font font, Action<Graphics, RectangleF, Color, float> icon)
        {
            if (slide <= 0) return;
            float opacity = Math.Min(1, slide * 1.6f);
            PointF[] shape = Plate(index, light, slide);
            PointF[] scaled = new PointF[shape.Length];
            for (int i = 0; i < shape.Length; i++) scaled[i] = new PointF(shape[i].X * k, shape[i].Y * k);
            Color face = Mix(Wine, Rose, light), rim = Mix(Rose, Bright, light * .6f);
            Color words = live ? Mix(Cyan, Wine, light) : Mix(Ink, Wine, light);
            GraphicsState portal = g.Save();
            g.SetClip(new RectangleF(Portal * k, -100 * k, 320 * k, 400 * k), CombineMode.Intersect);
            using (Brush fill = new SolidBrush(Color.FromArgb((int)Math.Round((228 + 27 * light) * opacity), face)))
            using (Pen edge = new Pen(Color.FromArgb((int)Math.Round(255 * opacity), rim), Math.Max(1, 1.3f * k)) { LineJoin = LineJoin.Miter })
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddPolygon(scaled);
                g.FillPath(fill, path);
                GraphicsState clip = g.Save();
                g.SetClip(path, CombineMode.Intersect);
                using (Pen lines = new Pen(Color.FromArgb((int)Math.Round(22 * opacity), Bright), Math.Max(1, k)))
                    for (float y = scaled[0].Y; y < scaled[4].Y; y += 3 * k) g.DrawLine(lines, scaled[4].X - 40 * k, y, scaled[2].X + 4 * k, y);
                if (live)
                    using (Brush bar = new SolidBrush(Color.FromArgb((int)Math.Round(255 * opacity), Cyan)))
                        g.FillPolygon(bar, new[] { scaled[0], Lerp(scaled[0], scaled[1], .035f), Lerp(scaled[4], scaled[3], .035f), scaled[4] });
                g.Restore(clip);
                g.DrawPath(edge, path);
            }
            float wide = PlateWide + Inset - Tip - Lean;
            RectangleF box = new RectangleF(0, 0, wide, PlateHigh);
            using (Matrix plane = new Matrix(box, new[] { scaled[0], scaled[1], new PointF(scaled[4].X + (scaled[0].X - scaled[4].X), scaled[4].Y) }))
            {
                GraphicsState saved = g.Save();
                g.MultiplyTransform(plane);
                Color tone = Color.FromArgb((int)Math.Round(255 * opacity), words);
                icon(g, new RectangleF(12 + Inset, 3.5f, 16, 16), tone, opacity);
                using (StringFormat format = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center })
                using (Brush ink = new SolidBrush(tone))
                {
                    float x = 36 + Inset;
                    foreach (char letter in name.ToUpperInvariant())
                    {
                        string glyph = letter.ToString();
                        g.DrawString(glyph, font, ink, new PointF(x, PlateHigh / 2 + .5f), format);
                        x += (letter == ' ' ? 6 : g.MeasureString(glyph, font, PointF.Empty, StringFormat.GenericTypographic).Width) + .9f;
                    }
                }
                g.Restore(saved);
            }
            g.Restore(portal);
            float top = Math.Min(scaled[0].Y, scaled[1].Y), bottom = Math.Max(scaled[4].Y, scaled[3].Y);
            using (Pen seam = new Pen(Color.FromArgb((int)Math.Round(230 * opacity), Bright), Math.Max(1, 1.6f * k)))
                g.DrawLine(seam, Portal * k, top + k, Portal * k, bottom - k);
        }

        private static PointF Lerp(PointF a, PointF b, float t) { return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }

        internal static Color Mix(Color from, Color to, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)Math.Round(from.R + (to.R - from.R) * t), (int)Math.Round(from.G + (to.G - from.G) * t), (int)Math.Round(from.B + (to.B - from.B) * t));
        }
    }
}
