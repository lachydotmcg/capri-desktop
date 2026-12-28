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
        private const float Tip = 10, Lean = 5, Lens = 430, Yaw = 17, Inset = 24, Gap = 8, Reach = 100;
        internal const float TailWide = 38;
        internal static readonly GlassRing Stack = new GlassRing(4, 20, 86, 26, 158), Modes = new GlassRing(5, 19.5f, 88, 26, 178);
        internal static Color Wine { get { return GlassLook.Map(Color.FromArgb(34, 14, 20)); } }
        internal static Color Rose { get { return GlassLook.Map(Color.FromArgb(240, 96, 90)); } }
        internal static Color Ink { get { return GlassLook.Map(Color.FromArgb(245, 128, 120)); } }
        internal static Color Bright { get { return GlassLook.Map(Color.FromArgb(255, 236, 232)); } }
        internal static Color Cyan { get { return BubbleLook.Cyan; } }
        internal static Color Red { get { return BubbleLook.Red; } }

        internal static float Middle(float top, float scale) { return top + 94 * scale; }

        internal static float Below(float scale) { return Reach * scale; }

        private static PointF Project(float ox, float oy, float x, float y, float z)
        {
            double yaw = Yaw * Math.PI / 180;
            float wide = (float)(x * Math.Cos(yaw)), deep = (float)(z - x * Math.Sin(yaw));
            float lens = Lens / (Lens + deep);
            return new PointF(ox + wide * lens, oy + y * lens);
        }

        private static PointF ProjectLeft(float ox, float oy, float x, float y, float z)
        {
            double yaw = Yaw * Math.PI / 180;
            float wide = (float)(x * Math.Cos(yaw)), deep = (float)(z - x * Math.Sin(yaw));
            float lens = Lens / (Lens + deep);
            return new PointF(ox - wide * lens, oy + y * lens);
        }

        private static PointF OnDrum(GlassRing ring, float ox, float oy, float x, float angle)
        {
            double a = angle * Math.PI / 180;
            return Project(ox, oy, x, (float)(ring.Radius * Math.Sin(a)), (float)(ring.Radius * (1 - Math.Cos(a))));
        }

        private static PointF OnDrumLeft(GlassRing ring, float ox, float oy, float x, float angle)
        {
            double a = angle * Math.PI / 180;
            return ProjectLeft(ox, oy, x, (float)(ring.Radius * Math.Sin(a)), (float)(ring.Radius * (1 - Math.Cos(a))));
        }

        internal static PointF[] Plate(GlassRing ring, float x, float y, int index, float slide, bool left = false)
        {
            float ox = left ? x - Gap : x + Gap, angle = (index - (ring.Count - 1) / 2f) * ring.Step;
            float half = (float)(ring.High / 2 / ring.Radius * 180 / Math.PI);
            float shift = -(1 - slide) * (ring.Wide + Inset), end = ring.Wide + shift;
            if (left)
            {
                return new[]
                {
                    OnDrumLeft(ring, ox, y, end - Tip, angle - half),
                    OnDrumLeft(ring, ox, y, shift - Inset + Lean, angle - half),
                    OnDrumLeft(ring, ox, y, shift - Inset, angle + half),
                    OnDrumLeft(ring, ox, y, end - Tip, angle + half),
                    OnDrumLeft(ring, ox, y, end, angle)
                };
            }
            return new[]
            {
                OnDrum(ring, ox, y, shift - Inset + Lean, angle - half),
                OnDrum(ring, ox, y, end - Tip, angle - half),
                OnDrum(ring, ox, y, end, angle),
                OnDrum(ring, ox, y, end - Tip, angle + half),
                OnDrum(ring, ox, y, shift - Inset, angle + half)
            };
        }

        private static float BoxWide(GlassRing ring) { return ring.Wide + Inset - Tip - Lean; }

        private static Matrix Plane(GlassRing ring, PointF[] shape, bool left = false)
        {
            return new Matrix(new RectangleF(0, 0, BoxWide(ring), ring.High), left ? new[] { shape[0], shape[1], shape[3] } : new[] { shape[0], shape[1], new PointF(shape[0].X, shape[4].Y) });
        }

        internal static bool Inside(PointF[] shape, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
                if ((shape[i].Y > y) != (shape[j].Y > y) && x < (shape[j].X - shape[i].X) * (y - shape[i].Y) / (shape[j].Y - shape[i].Y) + shape[i].X)
                    inside = !inside;
            return inside;
        }

        internal static bool OnTail(GlassRing ring, PointF[] shape, float px, float py, bool left = false)
        {
            using (Matrix plane = Plane(ring, shape, left))
            {
                if (!plane.IsInvertible) return false;
                plane.Invert();
                PointF[] point = { new PointF(px, py) };
                plane.TransformPoints(point);
                float wide = BoxWide(ring);
                float start = left ? wide - Inset - TailWide : wide - TailWide;
                return left ? point[0].X >= start && point[0].X <= wide - Inset : point[0].X >= start;
            }
        }

        internal static PointF Centre(GlassRing ring, float x, float y, int index, bool left = false)
        {
            PointF[] shape = Plate(ring, x, y, index, 1, left);
            if (left) return new PointF((shape[0].X + shape[1].X + shape[2].X + shape[3].X) / 4, (shape[0].Y + shape[3].Y) / 2);
            return new PointF((shape[0].X + shape[1].X + shape[3].X + shape[4].X) / 4, (shape[0].Y + shape[4].Y) / 2);
        }

        internal static PointF TailCentre(GlassRing ring, float x, float y, int index, bool left = false)
        {
            using (Matrix plane = Plane(ring, Plate(ring, x, y, index, 1, left), left))
            {
                float wide = BoxWide(ring);
                float start = left ? wide - Inset - TailWide : wide - TailWide;
                PointF[] point = { new PointF(start + TailWide / 2, ring.High / 2) };
                plane.TransformPoints(point);
                return point[0];
            }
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

        internal static void DrawSigil(Graphics g, float k, float x, float y, float scale, float t, float opacity, float glow = 0, bool left = false)
        {
            if (opacity <= 0 || scale <= 0) return;
            List<PointF[]> shapes = Shapes(t);
            GraphicsState saved = g.Save();
            g.TranslateTransform(x * k, y * k);
            g.ScaleTransform(left ? -k * scale : k * scale, k * scale);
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

        internal static void DrawPlate(Graphics g, float k, GlassRing ring, float x, float y, PointF[] shape, string name, float light, float slide, float opacity,
            Color tone, Color iconTone, bool live, string tail, Color tailTone, float tailLight, Font font, Action<Graphics, RectangleF, Color, float> icon,
            Action<Graphics, RectangleF, Color> tailIcon = null, float chevron = -1, bool leftSide = false)
        {
            if (slide <= 0 || opacity <= 0) return;
            opacity *= Math.Min(1, slide * 1.6f);
            light = Math.Max(0, Math.Min(1, light));
            PointF[] scaled = new PointF[shape.Length];
            for (int i = 0; i < shape.Length; i++) scaled[i] = new PointF(shape[i].X * k, shape[i].Y * k);
            Color words = Mix(tone, BubbleLook.Cyan, light), glyph = Mix(iconTone, BubbleLook.Cyan, light);
            float left = scaled[0].X, right = scaled[0].X, top = scaled[0].Y, bottom = scaled[0].Y;
            for (int i = 1; i < scaled.Length; i++)
            {
                if (scaled[i].X < left) left = scaled[i].X;
                if (scaled[i].X > right) right = scaled[i].X;
                if (scaled[i].Y < top) top = scaled[i].Y;
                if (scaled[i].Y > bottom) bottom = scaled[i].Y;
            }
            int step = Math.Max(1, (int)Math.Round(k)), glow = (int)Math.Round(3 * k);
            PointF from = new PointF(left - glow - 1, 0), to = new PointF(right + glow + 1, 0);
            GraphicsState portal = g.Save();
            RectangleF clipBox = leftSide
                ? new RectangleF((x - 340) * k, (y - 140) * k, 340 * k, 280 * k)
                : new RectangleF(x * k, (y - 140) * k, 340 * k, 280 * k);
            g.SetClip(clipBox, CombineMode.Intersect);
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddPolygon(scaled);
                Color rimA = GlassLook.Map(Color.FromArgb(232, 66, 70)), rimB = live ? BubbleLook.Cyan : GlassLook.Map(Color.FromArgb(255, 95, 88));
                using (LinearGradientBrush haze = new LinearGradientBrush(from, to, Color.FromArgb((int)Math.Round(34 * opacity), rimA), Color.FromArgb((int)Math.Round(34 * opacity), rimB)))
                using (Pen outer = new Pen(haze, glow * 2) { LineJoin = LineJoin.Round }) g.DrawPath(outer, path);
                using (LinearGradientBrush haze = new LinearGradientBrush(from, to, Color.FromArgb((int)Math.Round(70 * opacity), rimA), Color.FromArgb((int)Math.Round(70 * opacity), rimB)))
                using (Pen near = new Pen(haze, glow) { LineJoin = LineJoin.Round }) g.DrawPath(near, path);
                Color plate = GlassLook.Map(Color.FromArgb(246, 22, 9, 13));
                using (Brush fill = new SolidBrush(Color.FromArgb((int)Math.Round(plate.A * opacity), plate))) g.FillPath(fill, path);
                GraphicsState clip = g.Save();
                g.SetClip(path, CombineMode.Intersect);
                using (Pen lines = new Pen(Color.FromArgb((int)Math.Round(9 * opacity), 255, 255, 255), step))
                    for (float line = top; line < bottom; line += Math.Max(3, (int)Math.Round(3 * k))) g.DrawLine(lines, left - 40 * k, line, right + 4 * k, line);
                if (light > 0)
                    using (Brush wash = new SolidBrush(Color.FromArgb((int)Math.Round(40 * light * opacity), live ? BubbleLook.Cyan : rimB))) g.FillPath(wash, path);
                if (live)
                    using (Brush bar = new SolidBrush(Color.FromArgb((int)Math.Round(255 * opacity), BubbleLook.Cyan)))
                    {
                        if (leftSide) g.FillPolygon(bar, new[] { scaled[1], Lerp(scaled[1], scaled[0], .035f), Lerp(scaled[2], scaled[3], .035f), scaled[2] });
                        else g.FillPolygon(bar, new[] { scaled[0], Lerp(scaled[0], scaled[1], .035f), Lerp(scaled[4], scaled[3], .035f), scaled[4] });
                    }
                g.Restore(clip);
                using (LinearGradientBrush ink = new LinearGradientBrush(from, to, Color.FromArgb((int)Math.Round(255 * opacity), rimA), Color.FromArgb((int)Math.Round(255 * opacity), rimB)))
                using (Pen edge = new Pen(ink, Math.Max(1, (int)Math.Round(1.5f * k))) { LineJoin = LineJoin.Miter })
                    g.DrawPath(edge, path);
            }
            using (Brush sliver = new SolidBrush(Color.FromArgb((int)Math.Round(220 * opacity), live ? BubbleLook.Cyan : GlassLook.Map(Color.FromArgb(255, 95, 88)))))
                g.FillRectangle(sliver, leftSide ? left + 17 * k : scaled[2].X - 17 * k - 15 * k, top - 2 * k, 15 * k, step);
            using (Brush sliver = new SolidBrush(Color.FromArgb((int)Math.Round(220 * opacity), BubbleLook.Pink)))
                g.FillRectangle(sliver, leftSide ? right - 23 * k : scaled[4].X + 12 * k, bottom + 2 * k - step, 11 * k, step);
            float wide = BoxWide(ring);
            using (Matrix plane = Plane(ring, scaled, leftSide))
            {
                GraphicsState saved = g.Save();
                g.MultiplyTransform(plane);
                Color ink = Color.FromArgb((int)Math.Round(255 * opacity), words);
                float pad = leftSide ? 0 : Inset;
                float edgeEnd = leftSide ? wide - Inset : wide;
                icon(g, new RectangleF(12 + pad, ring.High / 2 - 8, 16, 16), Color.FromArgb((int)Math.Round(255 * opacity), glyph), opacity);
                using (StringFormat format = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center })
                using (Brush brush = new SolidBrush(ink))
                {
                    bool hasTail = tail != null || tailIcon != null;
                    float labelStart = 36 + pad, labelWidth = edgeEnd - labelStart - (hasTail ? TailWide : 0) - 7;
                    string label = name.ToUpperInvariant();
                    float labelText = g.MeasureString(label, font, PointF.Empty, format).Width, chevronWide = font.Size * .7f, chevronHigh = font.Size * .47f;
                    if (chevron >= 0) labelWidth -= chevronWide + chevronHigh;
                    float fit = Math.Min(1, labelWidth / labelText);
                    GraphicsState labelPlane = g.Save();
                    g.TranslateTransform(labelStart, 0);
                    g.ScaleTransform(fit, 1);
                    g.DrawString(label, font, brush, new PointF(0, ring.High / 2 + .5f), format);
                    g.Restore(labelPlane);
                    if (chevron >= 0)
                    {
                        float cx = labelStart + labelText * fit + chevronHigh + chevronWide / 2, cy = ring.High / 2;
                        GraphicsState turn = g.Save();
                        g.TranslateTransform(cx, cy);
                        g.RotateTransform(180 * chevron);
                        using (Brush point = new SolidBrush(Color.FromArgb((int)Math.Round(255 * opacity), Mix(BubbleLook.Dim, BubbleLook.Cyan, Math.Max(light, chevron)))))
                            g.FillPolygon(point, new[] { new PointF(-chevronWide / 2, -chevronHigh / 2), new PointF(chevronWide / 2, -chevronHigh / 2), new PointF(0, chevronHigh / 2) });
                        g.Restore(turn);
                    }
                    if (hasTail)
                    {
                        float start = edgeEnd - TailWide;
                        float glazeEnd = leftSide ? edgeEnd : wide + Tip;
                        Color hot = tail != null ? GlassLook.Map(Color.FromArgb(255, 84, 104)) : BubbleLook.Cyan, wash = tail != null ? BubbleLook.Red : BubbleLook.Cyan;
                        Color back = Color.FromArgb((int)Math.Round(255 * opacity), Mix(tailTone, hot, tailLight));
                        if (tailLight > 0)
                            using (Brush glaze = new SolidBrush(Color.FromArgb((int)Math.Round((tail != null ? 51 : 40) * tailLight * opacity), wash)))
                                g.FillPolygon(glaze, new[] { new PointF(start + 2, 0), new PointF(glazeEnd, 0), new PointF(glazeEnd, ring.High), new PointF(start - 2, ring.High) });
                        using (Pen slash = new Pen(Color.FromArgb((int)Math.Round(255 * opacity), Neon.Tone(66, 72, 86)), 1.33f))
                            g.DrawLine(slash, start + 2, 4, start - 2, ring.High - 4);
                        if (tailIcon != null) tailIcon(g, new RectangleF(start + (TailWide - 26) / 2, 0, 26, ring.High), back);
                        else
                            using (Brush red = new SolidBrush(back))
                            using (StringFormat centre = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                                g.DrawString(tail, font, red, new PointF(start + TailWide / 2, ring.High / 2 + .5f), centre);
                    }
                }
                g.Restore(saved);
            }
            g.Restore(portal);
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
