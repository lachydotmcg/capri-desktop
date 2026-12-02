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
        private const float Middle = 79, Radius = 88, Step = 19.5f, PlateHigh = 23, PlateWide = 196, Tip = 10, Lean = 5;
        private const float Left = -14, Lens = 430, Yaw = 17, Pop = 26, Thorns = 1;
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
            float shift = -(1 - slide) * PlateWide * .55f + pop * 8, lift = pop * Pop, end = PlateWide + shift;
            return new[]
            {
                OnDrum(shift + Lean, angle - half, lift),
                OnDrum(end - Tip, angle - half, lift),
                OnDrum(end, angle, lift),
                OnDrum(end - Tip, angle + half, lift),
                OnDrum(shift, angle + half, lift)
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
            for (int i = 0; i < Count; i++) if (Inside(Plate(i, 0, 1), x, y)) return i;
            return -1;
        }

        internal static PointF Centre(int index)
        {
            PointF[] shape = Plate(index, 0, 1);
            return new PointF((shape[0].X + shape[1].X + shape[3].X + shape[4].X) / 4, (shape[0].Y + shape[4].Y) / 2);
        }

        private static PointF Bezier(PointF a, PointF b, PointF c, PointF d, float t)
        {
            float u = 1 - t;
            return new PointF(u * u * u * a.X + 3 * u * u * t * b.X + 3 * u * t * t * c.X + t * t * t * d.X, u * u * u * a.Y + 3 * u * u * t * b.Y + 3 * u * t * t * c.Y + t * t * t * d.Y);
        }

        private static PointF[] Taper(PointF a, PointF b, PointF c, PointF d, float thick, float from, float to, float belly)
        {
            const int steps = 18;
            List<PointF> line = new List<PointF>();
            for (int i = 0; i <= steps; i++) line.Add(Bezier(a, b, c, d, from + (to - from) * i / (float)steps));
            PointF[] shape = new PointF[line.Count * 2];
            for (int i = 0; i < line.Count; i++)
            {
                PointF before = line[Math.Max(0, i - 1)], after = line[Math.Min(line.Count - 1, i + 1)];
                float dx = after.X - before.X, dy = after.Y - before.Y, length = (float)Math.Sqrt(dx * dx + dy * dy);
                if (length < .0001f) { dx = 1; dy = 0; length = 1; }
                float u = from + (to - from) * i / (float)steps;
                float w = thick * (float)Math.Pow(Math.Sin(Math.PI * Math.Max(0, Math.Min(1, u))), belly) / 2;
                shape[i] = new PointF(line[i].X - dy / length * w, line[i].Y + dx / length * w);
                shape[shape.Length - 1 - i] = new PointF(line[i].X + dy / length * w, line[i].Y - dx / length * w);
            }
            return shape;
        }

        private static float Grow(float t, float start, float length) { return Math.Max(0, Math.Min(1, (t - start) / length)); }

        private static float Out(float t) { return 1 - (1 - t) * (1 - t) * (1 - t); }

        private static PointF Mirror(PointF p) { return new PointF(p.X, Middle * 2 - p.Y); }

        internal static List<PointF[]> Shapes(float t)
        {
            List<PointF[]> shapes = new List<PointF[]>();
            float spine = Out(Grow(t, 0, .55f));
            if (spine <= 0) return shapes;
            PointF top = new PointF(Left - 2, Middle - 84), bottom = Mirror(top);
            PointF upper = OnDrum(-10, -50, 0), lower = OnDrum(-10, 50, 0);
            PointF a = top, b = new PointF(upper.X - 2, upper.Y), c = new PointF(lower.X - 2, lower.Y), d = bottom;
            shapes.Add(Taper(a, b, c, d, 5.6f, .5f - spine / 2, .5f + spine / 2, .5f));
            PointF hairTop = new PointF(Left - 30, Middle - 64);
            shapes.Add(Taper(hairTop, new PointF(Left - 8, Middle - 30), new PointF(Left - 8, Middle + 30), Mirror(hairTop), 1.7f, .5f - spine / 2, .5f + spine / 2, .9f));
            float[,] thorns =
            {
                { .04f, -40, -6, -4, -22, .10f, 3.8f },
                { .13f, -16, -18, -11, -5, .18f, 2.4f },
                { .21f, -46, 12, -20, -13, .22f, 3.6f },
                { .32f, -13, 9, -9, 0, .30f, 2.2f },
                { .41f, -32, 18, -14, 1, .34f, 3f },
                { .10f, 15, -15, 3, -10, .36f, 2f },
                { .29f, 13, -6, 7, -7, .42f, 1.8f }
            };
            for (int i = 0; i < thorns.GetLength(0); i++)
            {
                float grow = Out(Grow(t, thorns[i, 5], .4f)) * Thorns;
                if (grow <= 0) continue;
                PointF root = Bezier(a, b, c, d, thorns[i, 0]);
                PointF tip = new PointF(root.X + thorns[i, 1] * grow, root.Y + thorns[i, 2] * grow);
                PointF bend = new PointF(root.X + thorns[i, 3] * grow, root.Y + thorns[i, 4] * grow);
                PointF[] thorn = Taper(root, bend, new PointF((bend.X + tip.X) / 2, (bend.Y + tip.Y) / 2), tip, thorns[i, 6], 0, 1, .3f);
                shapes.Add(Half(thorn));
                PointF[] mirrored = new PointF[thorn.Length];
                for (int j = 0; j < thorn.Length; j++) mirrored[j] = Mirror(thorn[j]);
                shapes.Add(Half(mirrored));
            }
            PointF heart = Bezier(a, b, c, d, .5f);
            float r = 8 * Out(Grow(t, .2f, .5f));
            if (r > 0)
            {
                shapes.Add(new[] { new PointF(heart.X - r * 1.4f, heart.Y), new PointF(heart.X, heart.Y - r * 1.3f), new PointF(heart.X + r * .7f, heart.Y), new PointF(heart.X, heart.Y + r * 1.3f) });
                shapes.Add(Taper(new PointF(heart.X - r * 7.5f, heart.Y), new PointF(heart.X - r * 5, heart.Y - 1.5f), new PointF(heart.X - r * 2, heart.Y - 1), new PointF(heart.X - r, heart.Y), 2.6f, 0, 1, .25f));
            }
            return shapes;
        }

        private static PointF[] Half(PointF[] thorn)
        {
            int keep = thorn.Length / 2;
            PointF[] sharp = new PointF[thorn.Length];
            for (int i = 0; i < thorn.Length; i++)
            {
                int side = i < keep ? i : thorn.Length - 1 - i;
                float pinch = side / (float)Math.Max(1, keep - 1);
                PointF centre = new PointF((thorn[side].X + thorn[thorn.Length - 1 - side].X) / 2, (thorn[side].Y + thorn[thorn.Length - 1 - side].Y) / 2);
                float keepWide = pinch < .15f ? 1 : 1 - (pinch - .15f) / .85f;
                sharp[i] = new PointF(centre.X + (thorn[i].X - centre.X) * (.35f + .65f * keepWide), centre.Y + (thorn[i].Y - centre.Y) * (.35f + .65f * keepWide));
            }
            return sharp;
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
            float wide = PlateWide - Tip - Lean;
            RectangleF box = new RectangleF(0, 0, wide, PlateHigh);
            using (Matrix plane = new Matrix(box, new[] { scaled[0], scaled[1], new PointF(scaled[4].X + (scaled[0].X - scaled[4].X), scaled[4].Y) }))
            {
                GraphicsState saved = g.Save();
                g.MultiplyTransform(plane);
                Color tone = Color.FromArgb((int)Math.Round(255 * opacity), words);
                icon(g, new RectangleF(12, 3.5f, 16, 16), tone, opacity);
                using (StringFormat format = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center })
                using (Brush ink = new SolidBrush(tone))
                {
                    float x = 36;
                    foreach (char letter in name.ToUpperInvariant())
                    {
                        string glyph = letter.ToString();
                        g.DrawString(glyph, font, ink, new PointF(x, PlateHigh / 2 + .5f), format);
                        x += (letter == ' ' ? 6 : g.MeasureString(glyph, font, PointF.Empty, StringFormat.GenericTypographic).Width) + .9f;
                    }
                }
                g.Restore(saved);
            }
        }

        private static PointF Lerp(PointF a, PointF b, float t) { return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }

        internal static Color Mix(Color from, Color to, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)Math.Round(from.R + (to.R - from.R) * t), (int)Math.Round(from.G + (to.G - from.G) * t), (int)Math.Round(from.B + (to.B - from.B) * t));
        }
    }
}
