using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CapriDesktop
{
    internal sealed class GlassRing
    {
        internal readonly int Count;
        internal readonly float Step, Radius, High, Wide;

        internal GlassRing(int count, float step, float radius, float high, float wide)
        {
            Count = count;
            Step = step;
            Radius = radius;
            High = high;
            Wide = wide;
        }
    }

    internal static class GlassCallSigil
    {
        private const float Tip = 10, Lean = 5, Lens = 430, Yaw = 17, Pop = 26, Inset = 24, Gap = 8, Reach = 100;
        internal const float TailWide = 42;
        internal static readonly GlassRing Stack = new GlassRing(4, 20, 86, 24, 158), Modes = new GlassRing(5, 19.5f, 88, 23, 178);
        internal static Color Wine { get { return GlassLook.Map(Color.FromArgb(34, 14, 20)); } }
        internal static Color Rose { get { return GlassLook.Map(Color.FromArgb(240, 96, 90)); } }
        internal static Color Ink { get { return GlassLook.Map(Color.FromArgb(245, 128, 120)); } }
        internal static Color Bright { get { return GlassLook.Map(Color.FromArgb(255, 236, 232)); } }
        internal static Color Cyan { get { return GlassLook.Map(Color.FromArgb(68, 225, 240)); } }
        internal static Color Red { get { return GlassLook.Map(Color.FromArgb(255, 84, 104)); } }

        internal static float Middle(float top, float scale) { return top + 94 * scale; }

        internal static float Below(float scale) { return Reach * scale; }

        private static PointF Project(float ox, float oy, float x, float y, float z)
        {
            double yaw = Yaw * Math.PI / 180;
            float wide = (float)(x * Math.Cos(yaw)), deep = (float)(z - x * Math.Sin(yaw));
            float lens = Lens / (Lens + deep);
            return new PointF(ox + wide * lens, oy + y * lens);
        }

        private static PointF OnDrum(GlassRing ring, float ox, float oy, float x, float angle, float lift)
        {
            double a = angle * Math.PI / 180;
            return Project(ox, oy, x, (float)(ring.Radius * Math.Sin(a)), (float)(ring.Radius * (1 - Math.Cos(a))) - lift);
        }

        internal static PointF[] Plate(GlassRing ring, float x, float y, int index, float pop, float slide)
        {
            float ox = x + Gap, angle = (index - (ring.Count - 1) / 2f) * ring.Step;
            float half = (float)(ring.High / 2 / ring.Radius * 180 / Math.PI);
            float shift = -(1 - slide) * (ring.Wide + Inset) + pop * 8, lift = pop * Pop, end = ring.Wide + shift;
            return new[]
            {
                OnDrum(ring, ox, y, shift - Inset + Lean, angle - half, lift),
                OnDrum(ring, ox, y, end - Tip, angle - half, lift),
                OnDrum(ring, ox, y, end, angle, lift),
                OnDrum(ring, ox, y, end - Tip, angle + half, lift),
                OnDrum(ring, ox, y, shift - Inset, angle + half, lift)
            };
        }

        private static float BoxWide(GlassRing ring) { return ring.Wide + Inset - Tip - Lean; }

        private static Matrix Plane(GlassRing ring, PointF[] shape)
        {
            return new Matrix(new RectangleF(0, 0, BoxWide(ring), ring.High), new[] { shape[0], shape[1], new PointF(shape[0].X, shape[4].Y) });
        }

        internal static bool Inside(PointF[] shape, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
                if ((shape[i].Y > y) != (shape[j].Y > y) && x < (shape[j].X - shape[i].X) * (y - shape[i].Y) / (shape[j].Y - shape[i].Y) + shape[i].X)
                    inside = !inside;
            return inside;
        }

        internal static int At(GlassRing ring, float x, float y, float px, float py)
        {
            if (px < x) return -1;
            for (int i = 0; i < ring.Count; i++) if (Inside(Plate(ring, x, y, i, 0, 1), px, py)) return i;
            return -1;
        }

        internal static bool OnTail(GlassRing ring, float x, float y, int index, float px, float py)
        {
            using (Matrix plane = Plane(ring, Plate(ring, x, y, index, 0, 1)))
            {
                if (!plane.IsInvertible) return false;
                plane.Invert();
                PointF[] point = { new PointF(px, py) };
                plane.TransformPoints(point);
                return point[0].X >= BoxWide(ring) - TailWide;
            }
        }

        internal static PointF Centre(GlassRing ring, float x, float y, int index)
        {
            PointF[] shape = Plate(ring, x, y, index, 0, 1);
            return new PointF((shape[0].X + shape[1].X + shape[3].X + shape[4].X) / 4, (shape[0].Y + shape[4].Y) / 2);
        }

        internal static PointF TailCentre(GlassRing ring, float x, float y, int index)
        {
            using (Matrix plane = Plane(ring, Plate(ring, x, y, index, 0, 1)))
            {
                PointF[] point = { new PointF(BoxWide(ring) - TailWide / 2, ring.High / 2) };
                plane.TransformPoints(point);
                return point[0];
            }
        }

        internal static float Right(GlassRing ring, float x, float y)
        {
            float right = x;
            for (int i = 0; i < ring.Count; i++) foreach (PointF corner in Plate(ring, x, y, i, 1, 1)) right = Math.Max(right, corner.X);
            return right;
        }

        private static PointF[] Blade(float top, float bottom, float wide, float grow)
        {
            float middle = (top + bottom) / 2, half = (bottom - top) / 2 * grow;
            const int steps = 24;
            PointF[] shape = new PointF[steps * 2];
            for (int i = 0; i < steps; i++)
            {
                float u = i / (float)(steps - 1), y = middle - half + 2 * half * u;
                float w = wide / 2 * (float)Math.Pow(Math.Sin(Math.PI * u), .7);
                shape[i] = new PointF(-w, y);
                shape[steps * 2 - 1 - i] = new PointF(w, y);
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
            shapes.Add(Blade(-94, 94, 7.5f, spine));
            PointF[] line =
            {
                new PointF(2, -70), new PointF(-38, -44), new PointF(3, -18), new PointF(-46, 8), new PointF(7, 44), new PointF(-14, 66), new PointF(12, Reach)
            };
            PointF[] zig = Zigzag(line, 6.5f, Out(Grow(t, .2f, .8f)));
            if (zig != null) shapes.Add(zig);
            float r = 5 * Out(Grow(t, .35f, .4f));
            if (r > 0) shapes.Add(new[] { new PointF(-r * 1.3f, 30), new PointF(0, 30 - r * 1.6f), new PointF(r * 1.3f, 30), new PointF(0, 30 + r * 1.6f) });
            return shapes;
        }

        internal static void DrawSigil(Graphics g, float k, float x, float y, float scale, float t, float opacity, float glow = 0)
        {
            if (opacity <= 0 || scale <= 0) return;
            List<PointF[]> shapes = Shapes(t);
            GraphicsState saved = g.Save();
            g.TranslateTransform(x * k, y * k);
            g.ScaleTransform(k * scale, k * scale);
            float thin = Math.Max(.6f, 1 / scale);
            int halo = (int)Math.Round((46 + 60 * glow) * opacity), solid = (int)Math.Round(255 * opacity);
            Color fill = Mix(Rose, Bright, glow * .35f);
            using (Pen near = new Pen(Color.FromArgb(Math.Min(255, halo), Rose), 5f * thin) { LineJoin = LineJoin.Round })
            using (Pen haze = new Pen(Color.FromArgb(Math.Min(255, halo / 2), Rose), 10f * thin) { LineJoin = LineJoin.Round })
            using (Brush ink = new SolidBrush(Color.FromArgb(solid, fill)))
            {
                foreach (PointF[] shape in shapes) g.DrawPolygon(haze, shape);
                foreach (PointF[] shape in shapes) g.DrawPolygon(near, shape);
                foreach (PointF[] shape in shapes) g.FillPolygon(ink, shape);
            }
            g.Restore(saved);
        }

        internal static void DrawPlate(Graphics g, float k, GlassRing ring, float x, float y, int index, string name, float light, float slide, float opacity,
            Color tone, bool live, string tail, Color tailTone, float tailLight, Font font, Action<Graphics, RectangleF, Color, float> icon, Action<Graphics, RectangleF, Color> tailIcon = null)
        {
            if (slide <= 0 || opacity <= 0) return;
            opacity *= Math.Min(1, slide * 1.6f);
            light = Math.Max(0, Math.Min(1.3f, light));
            PointF[] shape = Plate(ring, x, y, index, light, slide);
            PointF[] scaled = new PointF[shape.Length];
            for (int i = 0; i < shape.Length; i++) scaled[i] = new PointF(shape[i].X * k, shape[i].Y * k);
            Color face = Mix(Wine, live ? Mix(Rose, Cyan, .5f) : Rose, light), rim = Mix(live ? Cyan : Rose, Bright, light * .6f);
            Color words = Mix(tone, Wine, light);
            GraphicsState portal = g.Save();
            g.SetClip(new RectangleF(x * k, (y - 140) * k, 340 * k, 280 * k), CombineMode.Intersect);
            using (Brush fill = new SolidBrush(Color.FromArgb((int)Math.Round(Math.Min(255, 228 + 27 * light) * opacity), face)))
            using (Pen edge = new Pen(Color.FromArgb((int)Math.Round(255 * opacity), rim), Math.Max(1, 1.3f * k)) { LineJoin = LineJoin.Miter })
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddPolygon(scaled);
                g.FillPath(fill, path);
                GraphicsState clip = g.Save();
                g.SetClip(path, CombineMode.Intersect);
                using (Pen lines = new Pen(Color.FromArgb((int)Math.Round(22 * opacity), Bright), Math.Max(1, k)))
                    for (float line = Math.Min(scaled[0].Y, scaled[1].Y); line < Math.Max(scaled[4].Y, scaled[3].Y); line += 3 * k) g.DrawLine(lines, scaled[4].X - 40 * k, line, scaled[2].X + 4 * k, line);
                if (live)
                    using (Brush bar = new SolidBrush(Color.FromArgb((int)Math.Round(255 * opacity), Cyan)))
                        g.FillPolygon(bar, new[] { scaled[0], Lerp(scaled[0], scaled[1], .035f), Lerp(scaled[4], scaled[3], .035f), scaled[4] });
                g.Restore(clip);
                g.DrawPath(edge, path);
            }
            float wide = BoxWide(ring);
            using (Matrix plane = Plane(ring, scaled))
            {
                GraphicsState saved = g.Save();
                g.MultiplyTransform(plane);
                Color ink = Color.FromArgb((int)Math.Round(255 * opacity), words);
                icon(g, new RectangleF(12 + Inset, ring.High / 2 - 8, 16, 16), ink, opacity);
                using (StringFormat format = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center })
                using (Brush brush = new SolidBrush(ink))
                {
                    float at = 36 + Inset;
                    foreach (char letter in name.ToUpperInvariant())
                    {
                        string glyph = letter.ToString();
                        g.DrawString(glyph, font, brush, new PointF(at, ring.High / 2 + .5f), format);
                        at += (letter == ' ' ? 6 : g.MeasureString(glyph, font, PointF.Empty, StringFormat.GenericTypographic).Width) + .9f;
                    }
                    if (tail != null || tailIcon != null)
                    {
                        float start = wide - TailWide;
                        Color back = Color.FromArgb((int)Math.Round(255 * opacity), Mix(tailTone, Wine, tailLight));
                        if (tailLight > 0)
                            using (Brush wash = new SolidBrush(Color.FromArgb((int)Math.Round(70 * tailLight * opacity), tailTone)))
                                g.FillPolygon(wash, new[] { new PointF(start + 2, 0), new PointF(wide + Tip, 0), new PointF(wide + Tip, ring.High), new PointF(start - 2, ring.High) });
                        using (Pen slash = new Pen(Color.FromArgb((int)Math.Round(200 * opacity), Mix(Ink, Bright, .3f)), 1.4f))
                            g.DrawLine(slash, start + 2, 4, start - 2, ring.High - 4);
                        if (tailIcon != null) tailIcon(g, new RectangleF(start + (TailWide - 16) / 2, ring.High / 2 - 8, 16, 16), back);
                        else
                            using (Brush red = new SolidBrush(back))
                            using (StringFormat centre = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                                g.DrawString(tail, font, red, new PointF(start + TailWide / 2, ring.High / 2 + .5f), centre);
                    }
                }
                g.Restore(saved);
            }
            g.Restore(portal);
            float top = Math.Min(scaled[0].Y, scaled[1].Y), bottom = Math.Max(scaled[4].Y, scaled[3].Y);
            using (Pen seam = new Pen(Color.FromArgb((int)Math.Round(230 * opacity), Bright), Math.Max(1, 1.6f * k)))
                g.DrawLine(seam, x * k, top + k, x * k, bottom - k);
        }

        private static PointF Lerp(PointF a, PointF b, float t) { return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }

        internal static Color Mix(Color from, Color to, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)Math.Round(from.R + (to.R - from.R) * t), (int)Math.Round(from.G + (to.G - from.G) * t), (int)Math.Round(from.B + (to.B - from.B) * t));
        }
    }
}
