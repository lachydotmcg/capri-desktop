using System;
using System.Collections.Generic;
using System.Drawing;
using Avalonia.Threading;
using CapriDesktop.Gdi;

namespace CapriDesktop
{
    internal sealed class Shatter
    {
        internal sealed class Shard
        {
            internal float X;
            internal float Y;
            internal float Size;
            internal float Angle;
            internal float Spin;
            internal float Way;
            internal float Speed;
            internal float Rise;
            internal float Delay;
            internal Color Colour;
        }

        internal const double LeaveLength = 0.95;
        internal const double ArriveLength = 0.72;
        internal const double Handoff = 0.42;
        internal static readonly Color Violet = Color.FromArgb(122, 60, 255);
        internal static readonly Color Mint = Color.FromArgb(30, 240, 138);
        private static readonly Color Red = Color.FromArgb(232, 36, 64);
        private static readonly Color Pink = Color.FromArgb(255, 46, 136);
        private readonly DispatcherTimer ticks = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        private readonly Random random = new Random();
        private EffectWindow window;
        private Bitmap picture;
        private List<Shard> shards;
        private Rectangle area;
        private Point at;
        private bool leaving;
        private float scale;
        private int seed;

        internal Shatter() { ticks.Tick += delegate { Program.Guard(Step); }; }

        internal bool Playing { get { return picture != null; } }
        internal EffectWindow Window { get { return window; } }

        internal static Rectangle Room(Rectangle canvas) { return Rectangle.FromLTRB(canvas.Left - canvas.Width * 3 / 4, canvas.Top - canvas.Height, canvas.Right + canvas.Width * 3 / 4, canvas.Bottom + canvas.Height / 5); }

        internal void Play(Bitmap self, Point canvas, Rectangle screen, bool leave, int size)
        {
            Stop();
            area = Rectangle.Intersect(Room(new Rectangle(canvas, new Size(self.Width, self.Height))), screen);
            if (area.Width < 8 || area.Height < 8) { self.Dispose(); return; }
            picture = self;
            scale = size / 240f;
            at = new Point(canvas.X - area.Left, canvas.Y - area.Top);
            leaving = leave;
            seed = random.Next();
            shards = Cut(self, scale, leave, seed);
            watch.Reset();
            watch.Start();
            Step();
            ticks.Start();
        }

        internal void Stop()
        {
            ticks.Stop();
            if (window != null) window.Wipe();
            if (picture != null) { picture.Dispose(); picture = null; }
        }

        private void Step()
        {
            double t = watch.Elapsed.TotalSeconds;
            if (picture == null || t >= (leaving ? LeaveLength : ArriveLength)) { Stop(); return; }
            if (window == null) window = new EffectWindow("Capri shatter");
            window.Present(Frame(area.Size, picture, at, shards, t, leaving, scale, seed, (int)(t * 30)), area.Location);
        }

        private static double Smooth(double x)
        {
            x = Math.Max(0, Math.Min(1, x));
            return x * x * (3 - 2 * x);
        }

        internal static List<Shard> Cut(Bitmap self, float scale, bool leave, int seed)
        {
            Random pick = new Random(seed);
            List<Shard> made = new List<Shard>();
            int step = Math.Max(6, (int)Math.Round(9 * scale));
            float middleX = self.Width / 2f, middleY = self.Height / 2f;
            Color[] accents = { Violet, Mint, Color.White, Red, Pink };
            for (int y = step / 2; y < self.Height; y += step)
                for (int x = step / 2; x < self.Width; x += step)
                {
                    Color seen = self.GetPixel(x, y);
                    if (seen.A < 140) continue;
                    Shard shard = new Shard();
                    shard.X = x + (float)(pick.NextDouble() - 0.5) * step * 0.6f;
                    shard.Y = y + (float)(pick.NextDouble() - 0.5) * step * 0.6f;
                    shard.Size = step * (0.55f + 0.6f * (float)pick.NextDouble());
                    shard.Angle = (float)(pick.NextDouble() * Math.PI);
                    shard.Spin = (float)((pick.NextDouble() * 2 - 1) * 9);
                    shard.Way = (float)(Math.Atan2(y - middleY, x - middleX) + (pick.NextDouble() * 2 - 1) * 0.9);
                    shard.Speed = (float)((170 + pick.NextDouble() * 430) * scale);
                    shard.Rise = (float)((40 + pick.NextDouble() * 200) * scale);
                    shard.Delay = (float)(leave ? 0.1 + 0.12 * (1 - y / (double)self.Height) + pick.NextDouble() * 0.14 : 0.04 + pick.NextDouble() * 0.12);
                    bool chunk = pick.Next(100) < 9;
                    if (chunk) shard.Size *= 2.2f;
                    shard.Colour = chunk || pick.Next(10) < 3 ? accents[pick.Next(accents.Length)] : Color.FromArgb(255, seen.R, seen.G, seen.B);
                    made.Add(shard);
                }
            return made;
        }

        internal static Bitmap Frame(Size size, Bitmap self, Point at, List<Shard> shards, double t, bool leave, float scale, int seed, int flicker)
        {
            Bitmap image = new Bitmap(size.Width, size.Height);
            Random pick = new Random(seed + flicker * 7919);
            double length = leave ? LeaveLength : ArriveLength;
            float middleX = at.X + self.Width / 2f, middleY = at.Y + self.Height * 0.45f, feet = at.Y + self.Height * 0.9f;
            using (Graphics graphics = Graphics.FromImage(image))
            {
                graphics.Clear(Color.Transparent);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
                if (leave) Beam(graphics, middleX, 0, feet, t - 0.45, 0.06, 0.12, 0.33, true, scale, pick);
                else Beam(graphics, middleX, 0, feet, t, 0.08, 0.12, 0.26, false, scale, pick);
                double shown = leave ? 1 - Smooth((t - 0.14) / 0.2) : t < Handoff + 0.05 ? Smooth((t - 0.28) / 0.12) : 0;
                double glitch = leave ? Math.Min(1, 0.35 + t / 0.12) : 1 - Smooth((t - 0.34) / 0.1) * 0.6;
                if (shown > 0.01) Sliced(graphics, self, at, shown, glitch, scale, pick);
                PointF[] corners = new PointF[4];
                foreach (Shard shard in shards)
                {
                    float x, y, tall, alpha;
                    if (leave)
                    {
                        double life = t - shard.Delay;
                        if (life < 0) continue;
                        double travel = (1 - Math.Exp(-3 * life)) / 3;
                        x = shard.X + (float)(Math.Cos(shard.Way) * shard.Speed * travel);
                        y = shard.Y + (float)(Math.Sin(shard.Way) * shard.Speed * travel * 0.6 - shard.Rise * life);
                        tall = shard.Size * (float)(1 - 0.55 * Smooth(life / 0.7));
                        alpha = (float)(1 - Smooth((t - (length - 0.32)) / 0.32));
                    }
                    else
                    {
                        double land = 0.2 + shard.Delay, start = land - 0.24;
                        if (t < start) continue;
                        double left = 1 - Smooth((t - start) / 0.24);
                        x = shard.X + (float)(Math.Cos(shard.Way) * shard.Speed * 0.38 * left);
                        y = shard.Y + (float)(Math.Sin(shard.Way) * shard.Speed * 0.38 * left * 0.6 - shard.Rise * 0.5 * left);
                        tall = shard.Size * (float)(0.6 + 0.4 * (1 - left));
                        alpha = (float)(Smooth((t - start) / 0.1) * (1 - Smooth((t - Handoff) / 0.06)));
                    }
                    if (alpha <= 0.01 || tall <= 0.5f) continue;
                    double turn = shard.Angle + shard.Spin * t;
                    float c = (float)Math.Cos(turn), s = (float)Math.Sin(turn), wide = tall * 0.5f, px = at.X + x, py = at.Y + y;
                    corners[0] = new PointF(px + tall * s, py - tall * c);
                    corners[1] = new PointF(px + wide * c, py + wide * s);
                    corners[2] = new PointF(px - tall * s, py + tall * c);
                    corners[3] = new PointF(px - wide * c, py - wide * s);
                    using (Brush fill = new SolidBrush(Color.FromArgb((int)(255 * alpha), shard.Colour))) graphics.FillPolygon(fill, corners);
                }
                if (!leave) Lines(graphics, middleX, middleY, (t - 0.3) / 0.42, scale, seed);
            }
            return image;
        }

        private static void Beam(Graphics graphics, float middle, float top, float bottom, double b, double rise, double hold, double fall, bool up, float scale, Random pick)
        {
            if (b < 0 || b > rise + hold + fall) return;
            double grown = Smooth(b / rise);
            double wide = 30 * scale * (b < rise ? grown : 1 - Smooth((b - rise - hold) / fall));
            if (wide < 0.6) return;
            float upper = up ? (float)(bottom - (bottom - top) * grown) : top;
            float lower = up ? bottom : (float)(top + (bottom - top) * grown);
            if (lower - upper < 2) return;
            float w = (float)wide, rows = Math.Max(8, 14 * scale);
            List<PointF> left = new List<PointF>(), right = new List<PointF>();
            for (float y = upper; ; y += rows)
            {
                float row = Math.Min(y, lower);
                left.Add(new PointF(middle - w / 2 - (float)(pick.NextDouble() * w * 0.35), row));
                right.Add(new PointF(middle + w / 2 + (float)(pick.NextDouble() * w * 0.35), row));
                if (row >= lower) break;
            }
            right.Reverse();
            List<PointF> outline = new List<PointF>(left);
            outline.AddRange(right);
            RectangleF haze = new RectangleF(middle - w * 1.4f, upper, w * 2.8f, lower - upper);
            using (LinearGradientBrush glow = new LinearGradientBrush(haze, Color.Transparent, Color.Transparent, LinearGradientMode.Horizontal))
            {
                ColorBlend blend = new ColorBlend();
                blend.Colors = new[] { Color.FromArgb(0, Violet), Color.FromArgb(90, Violet), Color.FromArgb(0, Violet) };
                blend.Positions = new[] { 0f, 0.5f, 1f };
                glow.InterpolationColors = blend;
                graphics.FillRectangle(glow, haze);
            }
            using (Pen edge = new Pen(Violet, Math.Max(2, 3 * scale))) graphics.DrawPolygon(edge, outline.ToArray());
            using (Brush body = new SolidBrush(Red)) graphics.FillPolygon(body, outline.ToArray());
            using (Brush core = new SolidBrush(Color.FromArgb(245, 255, 255, 255))) graphics.FillRectangle(core, middle - w * 0.16f, upper, w * 0.32f, lower - upper);
            using (Brush flash = new SolidBrush(Color.FromArgb((int)(150 * Math.Min(1, wide / (30 * scale))), 255, 255, 255))) graphics.FillEllipse(flash, middle - w * 1.6f, lower - w * 0.35f, w * 3.2f, w * 0.7f);
        }

        internal static void Sliced(Graphics graphics, Bitmap self, Point at, double shown, double glitch, float scale, Random pick, Color? one = null, Color? other = null)
        {
            using (ImageAttributes plain = Tint(Color.Empty, shown))
            using (ImageAttributes green = Tint(one ?? Mint, shown * 0.6 * glitch))
            using (ImageAttributes violet = Tint(other ?? Violet, shown * 0.6 * glitch))
            {
                float shift = (float)(4 * scale * glitch);
                for (int top = 0; top < self.Height; )
                {
                    int tall = Math.Min(self.Height - top, Math.Max(3, (int)(self.Height * (0.03 + pick.NextDouble() * 0.13))));
                    float off = pick.Next(3) == 0 ? (float)((pick.NextDouble() * 2 - 1) * 18 * scale * glitch) : 0;
                    foreach (KeyValuePair<ImageAttributes, float> layer in new[] { new KeyValuePair<ImageAttributes, float>(green, off - shift), new KeyValuePair<ImageAttributes, float>(violet, off + shift), new KeyValuePair<ImageAttributes, float>(plain, off) })
                        graphics.DrawImage(self, new Rectangle(at.X + (int)Math.Round(layer.Value), at.Y + top, self.Width, tall), 0, top, self.Width, tall, GraphicsUnit.Pixel, layer.Key);
                    top += tall;
                }
            }
            Color[] bars = { Color.White, one ?? Mint, other ?? Red, other ?? Violet };
            for (int i = 0, count = (int)Math.Round(5 * glitch); i < count; i++)
            {
                int y = at.Y + (int)(self.Height * (0.1 + pick.NextDouble() * 0.8));
                int width = (int)(self.Width * (0.25 + pick.NextDouble() * 0.5));
                int x = at.X + (int)(self.Width * (0.5 + (pick.NextDouble() - 0.5) * 0.5)) - width / 2;
                using (Brush bar = new SolidBrush(Color.FromArgb((int)(210 * shown), bars[pick.Next(bars.Length)]))) graphics.FillRectangle(bar, x, y, width, Math.Max(2, (int)((1 + pick.Next(3)) * scale)));
            }
        }

        internal const float UnderReach = 34;

        internal static void Under(Graphics graphics, Bitmap strip, Rectangle cell, RectangleF target, double strength, int seed)
        {
            if (strength <= 0) return;
            Random pick = new Random(seed);
            float unit = target.Height / 384f;
            float shift = (float)((3 + 5 * strength) * unit);
            int w = Math.Max(1, (int)Math.Ceiling(target.Width)), h = Math.Max(1, (int)Math.Ceiling(target.Height));
            Bitmap own = new Bitmap(w, h), green = null, violet = null;
            try
            {
                Rectangle whole = new Rectangle(0, 0, w, h);
                using (Graphics paper = Graphics.FromImage(own))
                {
                    paper.Clear(Color.Transparent);
                    paper.CompositingMode = CompositingMode.SourceCopy;
                    paper.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    paper.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    paper.DrawImage(strip, new RectangleF(0, 0, target.Width, target.Height), cell, GraphicsUnit.Pixel);
                }
                green = new Bitmap(w, h);
                violet = new Bitmap(w, h);
                using (ImageAttributes tint = Tint(Mint, 0.15 + 0.75 * strength))
                using (Graphics paper = Graphics.FromImage(green)) { paper.Clear(Color.Transparent); paper.DrawImage(own, whole, 0, 0, w, h, GraphicsUnit.Pixel, tint); }
                using (ImageAttributes tint = Tint(Violet, 0.15 + 0.75 * strength))
                using (Graphics paper = Graphics.FromImage(violet)) { paper.Clear(Color.Transparent); paper.DrawImage(own, whole, 0, 0, w, h, GraphicsUnit.Pixel, tint); }
                GraphicsState kept = graphics.Save();
                graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                float left = (float)Math.Round(target.X), high = (float)Math.Round(target.Y);
                for (int top = 0; top < h; )
                {
                    int tall = Math.Min(h - top, Math.Max(3, (int)(h * (0.03 + pick.NextDouble() * 0.13))));
                    float off = pick.Next(3) == 0 ? (float)((pick.NextDouble() * 2 - 1) * 22 * unit * strength) : 0;
                    Rectangle from = new Rectangle(0, top, w, tall);
                    foreach (KeyValuePair<Bitmap, float> layer in new[] { new KeyValuePair<Bitmap, float>(green, off - shift), new KeyValuePair<Bitmap, float>(violet, off + shift), new KeyValuePair<Bitmap, float>(off != 0 ? own : null, off) })
                        if (layer.Key != null) graphics.DrawImage(layer.Key, new RectangleF(left + (float)Math.Round(layer.Value), high + top, w, tall), from, GraphicsUnit.Pixel);
                    top += tall;
                }
                graphics.Restore(kept);
            }
            finally
            {
                own.Dispose();
                if (green != null) green.Dispose();
                if (violet != null) violet.Dispose();
            }
            Color[] bars = { Color.White, Mint, Red, Violet };
            float middle = target.X + target.Width / 2, room = target.Width / 2 + (UnderReach - 2) * unit;
            for (int i = 0, count = (int)Math.Round(5 * strength); i < count; i++)
            {
                float y = target.Y + target.Height * (float)(0.1 + pick.NextDouble() * 0.8);
                float width = Math.Min(room * 2, target.Width * (float)(0.3 + pick.NextDouble() * 0.6));
                float x = Math.Max(middle - room, Math.Min(middle + room - width, middle + target.Width * (float)((pick.NextDouble() - 0.5) * 0.6) - width / 2));
                using (Brush bar = new SolidBrush(Color.FromArgb((int)(40 + 180 * strength), bars[pick.Next(bars.Length)]))) graphics.FillRectangle(bar, x, y, width, Math.Max(1.5f, (1 + pick.Next(3)) * 1.3f * unit));
            }
        }

        private static ImageAttributes Tint(Color colour, double alpha)
        {
            ImageAttributes tint = new ImageAttributes();
            float a = (float)Math.Max(0, Math.Min(1, alpha));
            ColorMatrix matrix = colour.IsEmpty
                ? new ColorMatrix(new[] { new float[] { 1, 0, 0, 0, 0 }, new float[] { 0, 1, 0, 0, 0 }, new float[] { 0, 0, 1, 0, 0 }, new float[] { 0, 0, 0, a, 0 }, new float[] { 0, 0, 0, 0, 1 } })
                : new ColorMatrix(new[] { new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, a, 0 }, new float[] { colour.R / 255f, colour.G / 255f, colour.B / 255f, 0, 1 } });
            tint.SetColorMatrix(matrix);
            return tint;
        }

        private static void Lines(Graphics graphics, float middleX, float middleY, double u, float scale, int seed)
        {
            if (u <= 0 || u >= 1) return;
            Random pick = new Random(seed);
            Color[] colours = { Color.White, Color.White, Color.White, Red, Violet };
            float near = 120 * scale * (float)(0.7 + 0.9 * Smooth(u));
            int alpha = (int)(235 * (1 - Smooth((u - 0.35) / 0.65)));
            for (int i = 0; i < 28; i++)
            {
                double angle = (i + pick.NextDouble() * 0.7) / 28 * 2 * Math.PI;
                float inner = near * (float)(0.85 + pick.NextDouble() * 0.5), outer = inner + 150 * scale * (float)(0.5 + pick.NextDouble());
                float thick = (float)((2 + pick.NextDouble() * 6) * scale);
                Color colour = colours[pick.Next(colours.Length)];
                float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
                PointF[] wedge = { new PointF(middleX + c * inner, middleY + s * inner * 0.8f), new PointF(middleX + c * outer - s * thick, middleY + (s * outer + c * thick) * 0.8f), new PointF(middleX + c * outer + s * thick, middleY + (s * outer - c * thick) * 0.8f) };
                using (Brush fill = new SolidBrush(Color.FromArgb(alpha, colour))) graphics.FillPolygon(fill, wedge);
            }
        }
    }
}
