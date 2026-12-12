using System;
using System.Collections.Generic;
using System.Drawing;

namespace CapriDesktop
{
    internal static class GlassCallSigil
    {
        private const float Tip = 10, Lean = 5, Reach = 100;

        private static PointF Lerp(PointF a, PointF b, float t) { return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }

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
    }
}
