using System;
using System.Collections.Generic;
using System.Drawing;
#if CROSS
using CapriDesktop.Gdi;
using Companion = CapriDesktop.Pet;
#else
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
#endif
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace CapriDesktop
{
    // One drawing for a companion: its background keyed out, trimmed to what's drawn, facing right like her art, with the
    // colours its strips are drawn in and where its eyes and mouth are.
    internal sealed class CompanionDrawing : IDisposable
    {
        internal const int Largest = 4096, Shortest = 64;
        internal const long LargestFile = 32L * 1024 * 1024;
        internal Bitmap Art;
        internal Color Ink, Accent, Accent2, Main;
        // In Art's pixels. No eyes means no blinks, and no mouth means no talking shapes. No feet means they stand on Art's
        // bottom row; below it, they float.
        internal RectangleF? Eyes;
        internal PointF? Mouth;
        internal float? Feet;
        internal const float FeetHighest = 0.25f, FeetLowest = 1.25f;
        // Where Art came from in the picture read, so marks can follow it when the picture is read again another way.
        internal Rectangle Cut;
        internal int SourceWide;
        internal bool Mirrored, Keyed;
        // From what's drawn, so the same drawing always glitches the same way, whatever it's called.
        internal int Seed;

        internal PointF MouthGuess { get { return new PointF(Art.Width / 2f, Art.Height * 0.22f); } }

        internal float FeetRow { get { return Feet ?? Art.Height; } }

        internal float FeetWithin(float row) { return Math.Max(Art.Height * FeetHighest, Math.Min(Art.Height * FeetLowest, row)); }

        internal static CompanionDrawing Read(string file, bool keepBackground, bool facesLeft)
        {
            if (new FileInfo(file).Length > LargestFile) throw new ModException("That picture is over 32 MB. Save a smaller copy and try again.");
            try
            {
                using (MemoryStream bytes = new MemoryStream(File.ReadAllBytes(file)))
                using (Bitmap read = new Bitmap(bytes))
                    return From(read, keepBackground, facesLeft);
            }
            catch (ArgumentException) { throw new ModException("That file isn't a picture Capri can read. Use a PNG or a JPG."); }
            catch (ExternalException) { throw new ModException("That file isn't a picture Capri can read. Use a PNG or a JPG."); }
        }

        internal static CompanionDrawing From(Bitmap source, bool keepBackground, bool facesLeft)
        {
            if (source.Width > Largest || source.Height > Largest) throw new ModException("That picture is bigger than " + Largest + " by " + Largest + ". Save a smaller copy and try again.");
            int wide = source.Width, high = source.Height;
            int[] pixels;
            using (Bitmap copy = new Bitmap(wide, high, PixelFormat.Format32bppArgb))
            {
                using (Graphics paper = Graphics.FromImage(copy))
                {
                    paper.CompositingMode = CompositingMode.SourceCopy;
                    paper.DrawImage(source, new Rectangle(0, 0, wide, high), 0, 0, wide, high, GraphicsUnit.Pixel);
                }
                pixels = CompanionBody.Pixels(copy);
            }
            bool keyed = !keepBackground && Key(pixels, wide, high);
            Rectangle cut = CompanionBody.AlphaBox(pixels, wide, high, new Rectangle(0, 0, wide, high));
            if (cut.Height < Shortest) throw new ModException("Draw them a bit bigger: once the background is gone the drawing has to be at least " + Shortest + " pixels tall.");
            int[] trimmed = new int[cut.Width * cut.Height];
            for (int y = 0; y < cut.Height; y++)
                for (int x = 0; x < cut.Width; x++)
                {
                    int from = (cut.Y + y) * wide + cut.X + (facesLeft ? cut.Width - 1 - x : x);
                    trimmed[y * cut.Width + x] = pixels[from];
                }
            CompanionDrawing made = new CompanionDrawing { Cut = cut, SourceWide = wide, Mirrored = facesLeft, Keyed = keyed };
            made.Art = new Bitmap(cut.Width, cut.Height, PixelFormat.Format32bppArgb);
            CompanionBody.Put(made.Art, trimmed, new Rectangle(0, 0, cut.Width, cut.Height));
            made.Colours(trimmed);
            unchecked
            {
                int hash = (int)2166136261;
                foreach (int pixel in trimmed) hash = (hash ^ pixel) * 16777619;
                made.Seed = (hash ^ cut.Width * 7919) & 0x7FFFFFFF;
            }
            return made;
        }

        internal CompanionDrawing Copy()
        {
            CompanionDrawing copy = (CompanionDrawing)MemberwiseClone();
            copy.Art = new Bitmap(Art);
            return copy;
        }

        // A point in Art and in the picture it was read from.
        internal PointF ToSource(PointF at) { return new PointF(Cut.X + (Mirrored ? Cut.Width - at.X : at.X), Cut.Y + at.Y); }

        internal PointF FromSource(PointF at) { return new PointF(Mirrored ? Cut.Width - (at.X - Cut.X) : at.X - Cut.X, at.Y - Cut.Y); }

        internal RectangleF ToSource(RectangleF box)
        {
            PointF one = ToSource(box.Location), other = ToSource(new PointF(box.Right, box.Bottom));
            return RectangleF.FromLTRB(Math.Min(one.X, other.X), Math.Min(one.Y, other.Y), Math.Max(one.X, other.X), Math.Max(one.Y, other.Y));
        }

        internal RectangleF FromSource(RectangleF box)
        {
            PointF one = FromSource(box.Location), other = FromSource(new PointF(box.Right, box.Bottom));
            return RectangleF.FromLTRB(Math.Min(one.X, other.X), Math.Min(one.Y, other.Y), Math.Max(one.X, other.X), Math.Max(one.Y, other.Y));
        }

        // Marks from another reading of the same picture, kept where they were on it.
        internal void MarksFrom(CompanionDrawing other)
        {
            if (other == null) return;
            Eyes = other.Eyes.HasValue ? Inside(FromSource(other.ToSource(other.Eyes.Value))) : (RectangleF?)null;
            Mouth = other.Mouth.HasValue ? (PointF?)Inside(FromSource(other.ToSource(other.Mouth.Value))) : null;
            Feet = other.Feet.HasValue ? (float?)FeetWithin(other.Feet.Value + other.Cut.Y - Cut.Y) : null;
            if (Eyes.HasValue && (Eyes.Value.Width < 2 || Eyes.Value.Height < 2)) Eyes = null;
        }

        internal RectangleF Inside(RectangleF box) { return RectangleF.Intersect(box, new RectangleF(0, 0, Art.Width, Art.Height)); }

        internal PointF Inside(PointF at) { return new PointF(Math.Max(0, Math.Min(Art.Width - 1, at.X)), Math.Max(0, Math.Min(Art.Height - 1, at.Y))); }

        // A plain background is taken away when all four corners are opaque and about the same colour: everything that
        // colour reaching in from the edges goes clear, with a soft pixel at the edge it leaves.
        private static bool Key(int[] pixels, int wide, int high)
        {
            int[] corners = { pixels[0], pixels[wide - 1], pixels[(high - 1) * wide], pixels[high * wide - 1] };
            foreach (int corner in corners) if (((corner >> 24) & 255) < 250) return false;
            double[][] labs = Array.ConvertAll(corners, Lab);
            for (int i = 0; i < 4; i++) for (int j = i + 1; j < 4; j++) if (Distance(labs[i], labs[j]) > 12) return false;
            double[] ground = { 0, 0, 0 };
            foreach (double[] lab in labs) for (int k = 0; k < 3; k++) ground[k] += lab[k] / 4;
            bool[] clear = new bool[wide * high];
            Queue<int> next = new Queue<int>();
            Action<int> reach = delegate(int at)
            {
                if (clear[at] || Distance(Lab(pixels[at]), ground) > 14) return;
                clear[at] = true;
                next.Enqueue(at);
            };
            for (int x = 0; x < wide; x++) { reach(x); reach((high - 1) * wide + x); }
            for (int y = 0; y < high; y++) { reach(y * wide); reach(y * wide + wide - 1); }
            while (next.Count > 0)
            {
                int at = next.Dequeue(), x = at % wide, y = at / wide;
                if (x > 0) reach(at - 1);
                if (x < wide - 1) reach(at + 1);
                if (y > 0) reach(at - wide);
                if (y < high - 1) reach(at + wide);
            }
            for (int at = 0; at < clear.Length; at++)
            {
                if (clear[at]) continue;
                int x = at % wide, y = at / wide;
                bool edge = (x > 0 && clear[at - 1]) || (x < wide - 1 && clear[at + 1]) || (y > 0 && clear[at - wide]) || (y < high - 1 && clear[at + wide]);
                if (edge) pixels[at] = (((pixels[at] >> 24) & 255) / 2 << 24) | (pixels[at] & 0xFFFFFF);
            }
            for (int at = 0; at < clear.Length; at++) if (clear[at]) pixels[at] = 0;
            return true;
        }

        internal static double[] Lab(int argb)
        {
            Func<int, double> linear = delegate(int channel)
            {
                double c = channel / 255.0;
                return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            };
            double r = linear((argb >> 16) & 255), g = linear((argb >> 8) & 255), b = linear(argb & 255);
            double x = (r * 0.4124 + g * 0.3576 + b * 0.1805) / 0.95047, y = r * 0.2126 + g * 0.7152 + b * 0.0722, z = (r * 0.0193 + g * 0.1192 + b * 0.9505) / 1.08883;
            Func<double, double> f = delegate(double t) { return t > 0.008856 ? Math.Pow(t, 1 / 3.0) : 7.787 * t + 16 / 116.0; };
            double fx = f(x), fy = f(y), fz = f(z);
            return new[] { 116 * fy - 16, 500 * (fx - fy), 200 * (fy - fz) };
        }

        internal static double Distance(double[] one, double[] other)
        {
            double l = one[0] - other[0], a = one[1] - other[1], b = one[2] - other[2];
            return Math.Sqrt(l * l + a * a + b * b);
        }

        // Ink is its darkest colour that's used a fair bit, for mouths, lashes and z's. The accents are its two commonest bright
        // colours, for glitch fringes, ribbons and the click ring.
        private void Colours(int[] pixels)
        {
            Dictionary<int, long[]> bins = new Dictionary<int, long[]>();
            long opaque = 0;
            foreach (int pixel in pixels)
            {
                if (((pixel >> 24) & 255) < 200) continue;
                int r = (pixel >> 16) & 255, g = (pixel >> 8) & 255, b = pixel & 255, key = (r >> 4) << 8 | (g >> 4) << 4 | b >> 4;
                long[] bin;
                if (!bins.TryGetValue(key, out bin)) bins[key] = bin = new long[5];
                bin[0]++; bin[1] += r; bin[2] += g; bin[3] += b; bin[4] = key;
                opaque++;
            }
            List<long[]> frequent = new List<long[]>(bins.Values);
            frequent.Sort(delegate(long[] one, long[] other) { int by = other[0].CompareTo(one[0]); return by != 0 ? by : one[4].CompareTo(other[4]); });
            List<Color> common = new List<Color>();
            foreach (long[] bin in frequent)
            {
                if (common.Count >= 24 || (common.Count >= 2 && bin[0] < opaque / 200)) break;
                common.Add(Color.FromArgb((int)(bin[1] / bin[0]), (int)(bin[2] / bin[0]), (int)(bin[3] / bin[0])));
            }
            if (common.Count == 0) common.Add(Color.FromArgb(200, 200, 210));
            Main = common[0];
            Color ink = common[0];
            foreach (Color colour in common) if (Light(colour) < Light(ink)) ink = colour;
            double light = Light(ink);
            if (light > 0.3) ink = Scale(ink, 0.3 / light);
            Ink = ink;
            Color? first = null, second = null;
            foreach (Color colour in common)
            {
                if (colour.GetSaturation() < 0.35f || colour.GetBrightness() < 0.25f || colour.GetBrightness() > 0.92f) continue;
                if (first == null) first = colour;
                else if (second == null && HueGap(first.Value, colour) > 30) second = colour;
            }
            Accent = first ?? Shift(Main, 0);
            Accent2 = second ?? Shift(Accent, 150);
        }

        private static double Light(Color colour) { return (colour.R * 0.299 + colour.G * 0.587 + colour.B * 0.114) / 255; }

        private static Color Scale(Color colour, double by) { return Color.FromArgb((int)(colour.R * by), (int)(colour.G * by), (int)(colour.B * by)); }

        private static float HueGap(Color one, Color other) { float gap = Math.Abs(one.GetHue() - other.GetHue()) % 360; return gap > 180 ? 360 - gap : gap; }

        // The same colour turned round the colour wheel and made bright enough to read as a glitch.
        private static Color Shift(Color colour, float degrees)
        {
            double hue = (colour.GetHue() + degrees) % 360 / 60, c = 0.75, x = c * (1 - Math.Abs(hue % 2 - 1)), m = 0.2;
            double[] rgb = hue < 1 ? new[] { c, x, 0 } : hue < 2 ? new[] { x, c, 0 } : hue < 3 ? new[] { 0, c, x } : hue < 4 ? new[] { 0, x, c } : hue < 5 ? new[] { x, 0, c } : new[] { c, 0, x };
            return Color.FromArgb((int)((rgb[0] + m) * 255), (int)((rgb[1] + m) * 255), (int)((rgb[2] + m) * 255));
        }

        public void Dispose() { if (Art != null) Art.Dispose(); Art = null; }
    }

    // Every strip her body draws, made from one drawing by moving it in code: fitted into the box her own frame fills, pinned
    // to the same feet, seat and ledge rows her code uses, then breathed, blinked, glitched and swayed frame by frame. The
    // same drawing, marks and seed always give the same bytes.
    internal static class CompanionBody
    {
        // What her code already covers when a pack leaves it out: facing left is mirrored, her old standing clips play the
        // pack's own idle with her glitch drawn under it, and Legacy stand and her dance never show over a pack's idle.
        internal static readonly string[] LeftOut = { "glitch", "arrive", "leave", "wake", "grin", "blink", "blink_glitch", "mouth", "idle_legacy", "dance" };
        internal static readonly string[] Strips =
        {
            "idle", "idle_blink", "idle_blink_glitch", "idle_mouth", "perch", "perch_talk", "perch_blink", "perch_blink_glitch", "perch_glitch", "perch_music",
            "perch_arrive", "perch_leave", "laydown", "laydown_talk", "laydown_blink", "laydown_blink_glitch", "laydown_sleep", "laydown_glitch", "laydown_leave",
            "dangle", "sleep", "walk", "form", "click"
        };
        internal const string Face = "face";
        internal static readonly string[] UseEyes = { "idle_blink", "idle_blink_glitch", "perch_blink", "perch_blink_glitch", "laydown_blink", "laydown_blink_glitch", "laydown_sleep", "sleep", Face };
        internal static readonly string[] UseMouth = { "idle_mouth", "perch_talk", "laydown_talk" };
        private static readonly double[] LidCurve = { 0, 0.5, 1, 1, 1, 0.6, 0.25, 0 };
        private static readonly double[] BlinkGlitch = { 0, 0.3, 0.6, 0.4, 0.6, 0.3, 0.15, 0 };
        private static readonly double[] GlitchCurve = { 0.5, 1, 0.8, 1, 0.6, 0.9, 0.5, 0.7, 0.3, 0.1 };
        private static readonly double[] ArriveCurve = { 1, 1, 1, 1, 1, 0.9, 0.8, 0.9, 0.7, 0.6, 0.45, 0.3, 0.15, 0.05 };
        private static readonly double[] LeaveCurve = { 0.1, 0.3, 0.5, 0.7, 0.9, 1, 1, 1, 1, 1, 1, 1 };
        // Her talking mouth over ten frames, and how open each shape is.
        private static readonly int[] TalkShapes = { 0, 1, 3, 3, 2, 0, 2, 4, 3, 1 };
        private static readonly double[] Open = { 0, 0.3, 0.5, 0.8, 1 };
        private const float LineHeight = 0.02f;

        internal static bool Covered(string title) { return title.EndsWith("_flipped", StringComparison.Ordinal) || Array.IndexOf(LeftOut, title) >= 0; }

        internal static bool Uses(string title, bool eyes, bool mouth) { return (eyes && Array.IndexOf(UseEyes, title) >= 0) || (mouth && Array.IndexOf(UseMouth, title) >= 0); }

        internal static int Seed(string id)
        {
            unchecked
            {
                int hash = (int)2166136261;
                foreach (char letter in id ?? "") hash = (hash ^ letter) * 16777619;
                return hash & 0x7FFFFFFF;
            }
        }

        // Her strip's size and frame count, from her own art in the build.
        internal static void HerSize(string title, out int count, out int wide, out int high)
        {
            count = Mods.OwnFramesOf(title);
            using (Stream art = Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.Sprite." + title + ".png"))
                if (!Mods.PngSize(art, out wide, out high)) throw new ModException("Capri's " + title + " art is missing from this build.");
            if (count <= 0 || wide % count != 0) throw new ModException("Capri's " + title + " strip isn't loaded yet.");
        }

        private static readonly Dictionary<string, Rectangle[]> herBoxes = new Dictionary<string, Rectangle[]>();

        // The box her own drawing fills in each frame of a strip, in the cell's pixels. Only measured: none of her art is copied.
        internal static Rectangle HerBox(string title, int frame)
        {
            Rectangle[] boxes;
            lock (herBoxes)
            {
                if (!herBoxes.TryGetValue(title, out boxes))
                {
                    int count, wide, high;
                    HerSize(title, out count, out wide, out high);
                    using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.Sprite." + title + ".png"))
                    using (Bitmap art = new Bitmap(stream))
                    {
                        int[] pixels = Pixels(art);
                        int cell = wide / count;
                        boxes = new Rectangle[count];
                        for (int i = 0; i < count; i++)
                        {
                            Rectangle box = AlphaBox(pixels, wide, high, new Rectangle(i * cell, 0, cell, high));
                            boxes[i] = box.IsEmpty ? box : new Rectangle(box.X - i * cell, box.Y, box.Width, box.Height);
                        }
                    }
                    herBoxes[title] = boxes;
                }
            }
            return boxes[Math.Max(0, Math.Min(boxes.Length - 1, frame))];
        }

        internal static int[] Pixels(Bitmap art)
        {
            Rectangle all = new Rectangle(0, 0, art.Width, art.Height);
            BitmapData data = art.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int[] pixels = new int[art.Width * art.Height];
                for (int y = 0; y < art.Height; y++) Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), pixels, y * art.Width, art.Width);
                return pixels;
            }
            finally { art.UnlockBits(data); }
        }

        internal static void Put(Bitmap art, int[] pixels, Rectangle into)
        {
            BitmapData data = art.LockBits(into, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { for (int y = 0; y < into.Height; y++) Marshal.Copy(pixels, y * into.Width, new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), into.Width); }
            finally { art.UnlockBits(data); }
        }

        // The smallest box around every pixel more than a little opaque, inside within.
        internal static Rectangle AlphaBox(int[] pixels, int wide, int high, Rectangle within)
        {
            int left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1;
            for (int y = within.Top; y < within.Bottom; y++)
                for (int x = within.Left; x < within.Right; x++)
                {
                    if (((pixels[y * wide + x] >> 24) & 255) <= 16) continue;
                    if (x < left) left = x;
                    if (x > right) right = x;
                    if (y < top) top = y;
                    if (y > bottom) bottom = y;
                }
            return right < 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
        }

        // How a strip's cells hold the drawing: how big it's drawn, which point of it sits where, and whether it lies down.
        private sealed class Family
        {
            internal float Scale;
            internal PointF Anchor;
            internal int CellWide;
            internal bool Lying, Hangs;
            internal PointF Support;
            internal readonly Dictionary<string, Bitmap> Looks = new Dictionary<string, Bitmap>();
        }

        // One frame: how the drawing is moved, and what's done to its face and on top of it.
        private sealed class Pose
        {
            internal float ScaleX = 1, ScaleY = 1, Angle, Dy, Alpha = 1;
            internal PointF? ScaleAt, TurnAt;
            internal double Lid, Glitch;
            internal int Mouth;
            internal bool HeadOnly;
            internal int Zs;
            internal double ZPhase;
            internal float CentreTo = -1, CentreBy;

            internal Pose With(Action<Pose> change) { Pose made = (Pose)MemberwiseClone(); change(made); return made; }
        }

        private sealed class Maker : IDisposable
        {
            private readonly CompanionDrawing drawing;
            private readonly int seed;
            private readonly Family stand, standOld, held, perch, lie;

            internal Maker(CompanionDrawing drawing, int seed)
            {
                this.drawing = drawing;
                this.seed = seed;
                int w = drawing.Art.Width, h = drawing.Art.Height, count, cellWide, high;
                Rectangle idleBox = HerBox("idle", 0), walkBox = HerBox("walk", 0), dangleBox = HerBox("dangle", 0), perchBox = HerBox("perch", 0), lieBox = HerBox("laydown", 0);
                HerSize("idle", out count, out cellWide, out high);
                int idleCell = cellWide / count;
                float idleScale = Math.Min(idleBox.Height / drawing.FeetRow, (idleCell - 8) / (float)w);
                stand = new Family { Scale = idleScale, Anchor = new PointF(idleBox.Left + idleBox.Width / 2f, idleBox.Bottom), CellWide = idleCell };
                HerSize("walk", out count, out cellWide, out high);
                standOld = new Family { Scale = idleScale, Anchor = new PointF(walkBox.Left + walkBox.Width / 2f, walkBox.Bottom), CellWide = cellWide / count };
                HerSize("dangle", out count, out cellWide, out high);
                held = new Family { Scale = idleScale, Anchor = new PointF(dangleBox.Left + dangleBox.Width / 2f, dangleBox.Top), CellWide = cellWide / count, Hangs = true };
                HerSize("perch", out count, out cellWide, out high);
                int perchCell = cellWide / count;
                perch = new Family { Scale = Math.Min(idleScale * perchBox.Height / idleBox.Height, (perchCell - 8) / (float)w), Anchor = new PointF(perchBox.Left + perchBox.Width / 2f, perchBox.Bottom), CellWide = perchCell };
                perch.Support = new PointF(perch.Anchor.X, Companion.SeatRow);
                HerSize("laydown", out count, out cellWide, out high);
                float underside = Companion.LedgeRow + 4;
                lie = new Family { Scale = Math.Min(Math.Min(idleScale * lieBox.Width / idleBox.Height, lieBox.Width / drawing.FeetRow), (underside - 4) / w), Anchor = new PointF(lieBox.Left + lieBox.Width / 2f, underside), CellWide = cellWide / count, Lying = true };
                foreach (Family family in new[] { stand, standOld, held, lie }) family.Support = family.Anchor;
            }

            internal Bitmap Strip(string title)
            {
                int count, wide, high;
                HerSize(title, out count, out wide, out high);
                Bitmap strip = new Bitmap(wide, high, PixelFormat.Format32bppArgb);
                int cell = wide / count;
                using (Bitmap paper = new Bitmap(cell, high, PixelFormat.Format32bppArgb))
                    for (int i = 0; i < count; i++)
                    {
                        int[] pixels = Frame(title, i, count, paper);
                        Put(strip, pixels, new Rectangle(i * cell, 0, cell, high));
                    }
                return strip;
            }

            private int[] Frame(string title, int i, int count, Bitmap paper)
            {
                switch (title)
                {
                    case "idle": return Draw(paper, stand, Idle(i), Seed(title, i));
                    case "idle_blink": return Draw(paper, stand, Idle(IdleFrom + i).With(p => p.Lid = LidCurve[i]), Seed(title, i));
                    case "idle_blink_glitch": return Draw(paper, stand, Idle(IdleFrom + i).With(p => { p.Lid = LidCurve[i]; p.Glitch = BlinkGlitch[i]; p.HeadOnly = true; }), Seed(title, i));
                    case "idle_mouth": return Lips(paper, i);
                    case "perch": return Draw(paper, perch, Sit(i), Seed(title, i));
                    case "perch_talk": return Draw(paper, perch, Talk(Sit(i), i, perch), Seed(title, i));
                    case "perch_blink": return Draw(paper, perch, Sit(PerchFrom + i).With(p => p.Lid = LidCurve[i]), Seed(title, i));
                    case "perch_blink_glitch": return Draw(paper, perch, Sit(PerchFrom + i).With(p => { p.Lid = LidCurve[i]; p.Glitch = BlinkGlitch[i]; p.HeadOnly = true; }), Seed(title, i));
                    case "perch_glitch": return Draw(paper, perch, Sit(0).With(p => p.Glitch = GlitchCurve[i % GlitchCurve.Length]), Seed(title, i));
                    case "perch_music": return Draw(paper, perch, Sit(i).With(p => { p.Angle = (float)(4 * Math.Sin(2 * Math.PI * i / count)); p.TurnAt = perch.Support; }), Seed(title, i));
                    case "perch_arrive": return Draw(paper, perch, Arrive(i, count, Companion.SeatRow), Seed(title, i));
                    case "perch_leave": return Draw(paper, perch, Leave(i, count, Companion.SeatRow), Seed(title, i));
                    case "laydown": return Draw(paper, lie, Lie(i), Seed(title, i));
                    case "laydown_talk": return Draw(paper, lie, Talk(Lie(i), i, lie), Seed(title, i));
                    case "laydown_blink": return Draw(paper, lie, Lie(PerchFrom + i).With(p => p.Lid = LidCurve[i]), Seed(title, i));
                    case "laydown_blink_glitch": return Draw(paper, lie, Lie(PerchFrom + i).With(p => { p.Lid = LidCurve[i]; p.Glitch = BlinkGlitch[i]; p.HeadOnly = true; }), Seed(title, i));
                    case "laydown_sleep": return Draw(paper, lie, Breathe(i, count, 0.03f).With(p => { p.Lid = 1; p.Zs = 2; p.ZPhase = i / (double)count; }), Seed(title, i));
                    case "laydown_glitch": return Draw(paper, lie, Lie(0).With(p => p.Glitch = GlitchCurve[i % GlitchCurve.Length]), Seed(title, i));
                    case "laydown_leave": return Draw(paper, lie, Leave(i, count, Companion.LedgeRow), Seed(title, i));
                    case "dangle":
                        return Draw(paper, held, new Pose { Angle = (float)(7 * Math.Sin(2 * Math.PI * i / count)), TurnAt = held.Anchor, ScaleY = 1.03f, ScaleX = 0.99f }, Seed(title, i));
                    case "sleep":
                        return Draw(paper, standOld, new Pose { Lid = 1, Angle = -6, TurnAt = standOld.Anchor, Dy = (float)(-3 * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / count))), Zs = 3, ZPhase = i / (double)count }, Seed(title, i));
                    case "walk":
                        {
                            bool step = i % (count / 2) == 0;
                            return Draw(paper, standOld, new Pose { Dy = (float)(-6 * Math.Abs(Math.Sin(Math.PI * i / (count / 2.0)))), Angle = 3, TurnAt = standOld.Anchor, ScaleY = step ? 0.98f : 1, ScaleX = step ? 1.02f : 1 }, Seed(title, i));
                        }
                    case "form": return Ribbons(paper, i, count);
                    case "click": return Ring(paper, i, count);
                }
                throw new ModException("The companion maker doesn't know how to draw " + title + ".");
            }

            private const int IdleFrom = Companion.IdleBlinkFrom, PerchFrom = Companion.PerchBlinkFrom;

            private int Seed(string title, int frame) { unchecked { return (seed * 31 + CompanionBody.Seed(title)) * 131 + frame; } }

            private static Pose Breathe(int i, int count, float depth)
            {
                double s = Math.Sin(2 * Math.PI * i / count);
                return new Pose { ScaleY = (float)(1 + depth * s), ScaleX = (float)(1 - depth / 2 * s) };
            }

            private static Pose Idle(int i) { return Breathe(i, 60, 0.006f); }

            private Pose Sit(int i) { return Breathe(i, 60, 0.008f).With(p => p.ScaleAt = perch.Support); }

            private static Pose Lie(int i) { return Breathe(i, 60, 0.015f); }

            private static Pose Talk(Pose loop, int i, Family family)
            {
                int shape = TalkShapes[i % TalkShapes.Length];
                return loop.With(p => { p.Mouth = shape; p.ScaleY *= (float)(1 - 0.02 * Open[shape]); p.ScaleAt = family.Support; });
            }

            private static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

            // Growing out of a line along the support row, glitching hard at first.
            private static Pose Arrive(int i, int count, int row)
            {
                double grown = Ease(i / 8.0);
                return new Pose { ScaleY = (float)(LineHeight + (1 - LineHeight) * grown), Alpha = (float)(0.45 + 0.55 * grown), CentreTo = row, CentreBy = (float)(1 - grown), Glitch = ArriveCurve[i % ArriveCurve.Length] };
            }

            // Glitching more and more, then squashed into that line and gone.
            private static Pose Leave(int i, int count, int row)
            {
                if (i >= count - 1) return new Pose { Alpha = 0 };
                double left = i < 5 ? 1 : 1 - Ease((i - 4) / (double)(count - 5));
                return new Pose { ScaleY = (float)(LineHeight + (1 - LineHeight) * left), Alpha = (float)(0.45 + 0.55 * left), CentreTo = row, CentreBy = (float)(1 - left), Glitch = LeaveCurve[i % LeaveCurve.Length] };
            }

            // The drawing at a family's size with its face for this frame, turned to lie down for the lying strips.
            private Bitmap Look(Family family, double lid, int mouth)
            {
                bool eyes = drawing.Eyes.HasValue && lid > 0.001, lips = drawing.Mouth.HasValue && mouth > 0;
                string key = (eyes ? Math.Round(lid, 3).ToString(System.Globalization.CultureInfo.InvariantCulture) : "0") + "/" + (lips ? mouth : 0);
                Bitmap look;
                if (family.Looks.TryGetValue(key, out look)) return look;
                int w = drawing.Art.Width, h = drawing.Art.Height, wide = Math.Max(1, (int)Math.Round(w * family.Scale)), high = Math.Max(1, (int)Math.Round(h * family.Scale));
                float sx = wide / (float)w, sy = high / (float)h;
                look = new Bitmap(wide, high, PixelFormat.Format32bppArgb);
                using (Graphics paper = Graphics.FromImage(look))
                {
                    paper.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    paper.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    paper.CompositingQuality = CompositingQuality.HighQuality;
                    using (ImageAttributes edges = new ImageAttributes())
                    {
                        edges.SetWrapMode(WrapMode.TileFlipXY);
                        paper.DrawImage(drawing.Art, new Rectangle(0, 0, wide, high), 0, 0, w, h, GraphicsUnit.Pixel, edges);
                    }
                }
                if (eyes)
                {
                    RectangleF box = drawing.Eyes.Value;
                    Lid(look, Rectangle.Round(new RectangleF(box.X * sx, box.Y * sy, box.Width * sx, box.Height * sy)), lid, drawing.Ink);
                }
                if (lips)
                {
                    PointF at = drawing.Mouth.Value;
                    Lips(look, new PointF(at.X * sx, at.Y * sy), Math.Max(4f, w * sx * 0.09f), mouth, drawing.Ink, drawing.Accent);
                }
                if (family.Lying) look.RotateFlip(RotateFlipType.Rotate270FlipNone);
                family.Looks[key] = look;
                return look;
            }

            // The eyelid comes down over the eye box in the colour just above it, with a lash line on its edge over the eyes.
            private static void Lid(Bitmap look, Rectangle eyes, double coverage, Color ink)
            {
                eyes.Intersect(new Rectangle(0, 1, look.Width, look.Height - 1));
                if (eyes.Width < 1 || eyes.Height < 1) return;
                int[] pixels = Pixels(look);
                int wide = look.Width, down = Math.Max(1, (int)Math.Round(eyes.Height * coverage)), edge = Math.Min(eyes.Bottom - 1, eyes.Top + down);
                int[] above = new int[eyes.Width];
                bool[] eye = new bool[eyes.Width];
                for (int x = 0; x < eyes.Width; x++)
                {
                    above[x] = pixels[(eyes.Top - 1) * wide + eyes.Left + x];
                    double[] lid = CompanionDrawing.Lab(above[x]);
                    for (int y = eyes.Top; y < eyes.Bottom && !eye[x]; y++)
                    {
                        int pixel = pixels[y * wide + eyes.Left + x];
                        eye[x] = ((pixel >> 24) & 255) > 128 && CompanionDrawing.Distance(CompanionDrawing.Lab(pixel), lid) > 25;
                    }
                }
                for (int y = eyes.Top; y < eyes.Top + down && y < eyes.Bottom; y++)
                    for (int x = 0; x < eyes.Width; x++)
                    {
                        int at = y * wide + eyes.Left + x, alpha = (pixels[at] >> 24) & 255;
                        if (alpha == 0 || ((above[x] >> 24) & 255) < 128) continue;
                        pixels[at] = alpha << 24 | (above[x] & 0xFFFFFF);
                    }
                int lash = Math.Max(1, eyes.Height / 10), colour = ink.ToArgb() & 0xFFFFFF;
                for (int y = edge; y < edge + lash && y < look.Height; y++)
                    for (int x = 0; x < eyes.Width; x++)
                    {
                        int at = y * wide + eyes.Left + x;
                        if (eye[x] && ((pixels[at] >> 24) & 255) > 0) pixels[at] = (int)(0xFF000000u | (uint)colour);
                    }
                Put(look, pixels, new Rectangle(0, 0, look.Width, look.Height));
            }

            // Mouth shapes 1 to 4 over the drawn mouth, on a patch of the face just above it. Shape 0 leaves the drawn mouth.
            private static void Lips(Bitmap look, PointF at, float wide, int shape, Color ink, Color tongue)
            {
                int[] pixels = Pixels(look);
                int above = (int)Math.Round(at.Y - wide * 0.6f), x0 = Math.Max(0, Math.Min(look.Width - 1, (int)Math.Round(at.X)));
                int face = pixels[Math.Max(0, Math.Min(look.Height - 1, above)) * look.Width + x0];
                float[] w = { 0, 0.5f, 0.45f, 1f, 1.15f }, h = { 0, 0.25f, 0.5f, 0.55f, 0.75f };
                using (Graphics paper = Graphics.FromImage(look))
                {
                    paper.SmoothingMode = SmoothingMode.AntiAlias;
                    paper.CompositingMode = CompositingMode.SourceOver;
                    RectangleF patch = new RectangleF(at.X - wide * 0.65f, at.Y - wide * 0.35f, wide * 1.3f, wide * 0.8f);
                    if (((face >> 24) & 255) > 128) using (Brush skin = new SolidBrush(Color.FromArgb(face | unchecked((int)0xFF000000)))) paper.FillEllipse(skin, patch);
                    float mw = wide * w[shape], mh = Math.Max(1.5f, wide * h[shape]);
                    RectangleF mouth = new RectangleF(at.X - mw / 2, at.Y - mh / 2, mw, mh);
                    using (Brush dark = new SolidBrush(ink)) paper.FillEllipse(dark, mouth);
                    if (shape == 4) using (Brush red = new SolidBrush(tongue)) paper.FillEllipse(red, at.X - mw * 0.18f, at.Y + mh * 0.05f, mw * 0.36f, mh * 0.35f);
                }
                // Keep the drawing's own outline: the patch never adds pixels where it was clear.
                int[] drawn = Pixels(look);
                for (int i = 0; i < drawn.Length; i++) if (((pixels[i] >> 24) & 255) == 0) drawn[i] = 0;
                Put(look, drawn, new Rectangle(0, 0, look.Width, look.Height));
            }

            private int[] Draw(Bitmap paper, Family family, Pose pose, int frameSeed)
            {
                int cellWide = paper.Width, high = paper.Height;
                float offset = (cellWide - family.CellWide) / 2f;
                using (Graphics g = Graphics.FromImage(paper))
                {
                    g.Clear(Color.Transparent);
                    if (pose.Alpha > 0.001f)
                    {
                        Bitmap look = Look(family, pose.Lid, pose.Mouth);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.CompositingQuality = CompositingQuality.HighQuality;
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        PointF anchor = new PointF(family.Anchor.X + offset, family.Anchor.Y);
                        float below = BelowFeet(family, look);
                        PointF pivot = family.Hangs ? new PointF(look.Width / 2f, 0) : family.Lying ? new PointF(look.Width / 2f - below / 2, look.Height) : new PointF(look.Width / 2f, look.Height - below);
                        PointF support = pose.ScaleAt ?? family.Support;
                        support = new PointF(support.X + offset, support.Y);
                        using (Matrix move = new Matrix())
                        {
                            move.Translate(anchor.X - pivot.X, anchor.Y - pivot.Y, MatrixOrder.Append);
                            if (pose.CentreTo >= 0)
                            {
                                // Squashed about its own middle, then carried towards the line it grows from.
                                float middle = anchor.Y + (family.Hangs ? look.Height / 2f : -look.Height / 2f) + (family.Lying ? 0 : below);
                                move.Translate(0, -middle, MatrixOrder.Append);
                                move.Scale(pose.ScaleX, pose.ScaleY, MatrixOrder.Append);
                                move.Translate(0, middle + (pose.CentreTo - middle) * pose.CentreBy, MatrixOrder.Append);
                            }
                            else
                            {
                                move.Translate(-support.X, -support.Y, MatrixOrder.Append);
                                move.Scale(pose.ScaleX, pose.ScaleY, MatrixOrder.Append);
                                move.Translate(support.X, support.Y, MatrixOrder.Append);
                            }
                            if (pose.Angle != 0)
                            {
                                PointF turn = pose.TurnAt ?? family.Support;
                                move.RotateAt(pose.Angle, new PointF(turn.X + offset, turn.Y), MatrixOrder.Append);
                            }
                            move.Translate(0, pose.Dy, MatrixOrder.Append);
                            g.Transform = move;
                            using (ImageAttributes fade = new ImageAttributes())
                            {
                                if (pose.Alpha < 0.999f) fade.SetColorMatrix(new ColorMatrix { Matrix33 = pose.Alpha });
                                g.DrawImage(look, new Rectangle(0, 0, look.Width, look.Height), 0, 0, look.Width, look.Height, GraphicsUnit.Pixel, fade);
                            }
                            g.ResetTransform();
                        }
                        if (pose.Zs > 0) Zs(g, family, anchor, look, pose);
                    }
                }
                int[] pixels = Pixels(paper);
                if (pose.Glitch > 0.001)
                {
                    Rectangle body = AlphaBox(pixels, cellWide, high, new Rectangle(0, 0, cellWide, high));
                    if (!body.IsEmpty)
                    {
                        int top = body.Top, bottom = body.Bottom;
                        if (pose.HeadOnly) Head(family, offset, body, out top, out bottom);
                        Glitch(pixels, cellWide, high, pose.Glitch, frameSeed, top, bottom, body);
                    }
                }
                return pixels;
            }

            private float BelowFeet(Family family, Bitmap look)
            {
                if (!drawing.Feet.HasValue || family.Hangs) return 0;
                return (family.Lying ? look.Width : look.Height) * (1 - drawing.Feet.Value / drawing.Art.Height);
            }

            // The rows a blink's glitch keeps to: around the eyes, or the top of the drawing when they aren't marked.
            private void Head(Family family, float offset, Rectangle body, out int top, out int bottom)
            {
                if (family.Lying)
                {
                    top = body.Top;
                    bottom = body.Bottom;
                    return;
                }
                if (drawing.Eyes.HasValue)
                {
                    RectangleF eyes = drawing.Eyes.Value;
                    float from = family.Anchor.Y - (drawing.FeetRow - eyes.Top) * family.Scale, to = family.Anchor.Y - (drawing.FeetRow - eyes.Bottom) * family.Scale;
                    if (family.Hangs) { from = family.Anchor.Y + eyes.Top * family.Scale; to = family.Anchor.Y + eyes.Bottom * family.Scale; }
                    float margin = Math.Max(6, (to - from) * 0.8f);
                    top = Math.Max(body.Top, (int)(from - margin));
                    bottom = Math.Min(body.Bottom, (int)(to + margin) + 1);
                    if (bottom > top) return;
                }
                top = body.Top;
                bottom = body.Top + Math.Max(1, (int)(body.Height * 0.45f));
            }

            // Rows slipped sideways in bands, a coloured fringe on each side, and a few bars, all from the frame's own seed.
            private void Glitch(int[] pixels, int wide, int high, double level, int frameSeed, int top, int bottom, Rectangle body)
            {
                Random roll = new Random(frameSeed);
                int[] source = (int[])pixels.Clone();
                int span = Math.Max(1, bottom - top);
                int[] shift = new int[high];
                int bands = 6 + roll.Next(9);
                for (int b = 0; b < bands; b++)
                {
                    int from = top + roll.Next(span), tall = 2 + roll.Next(Math.Max(2, span / 8)), by = (int)Math.Round((roll.NextDouble() * 2 - 1) * 12 * level);
                    for (int y = from; y < from + tall && y < bottom; y++) shift[y] = by;
                }
                for (int y = top; y < bottom; y++)
                {
                    if (shift[y] == 0) continue;
                    for (int x = 0; x < wide; x++)
                    {
                        int from = x - shift[y];
                        pixels[y * wide + x] = from >= 0 && from < wide ? source[y * wide + from] : 0;
                    }
                }
                int split = Math.Max(1, (int)Math.Round(4 * level));
                int one = drawing.Accent.ToArgb() & 0xFFFFFF, other = drawing.Accent2.ToArgb() & 0xFFFFFF;
                int[] shifted = (int[])pixels.Clone();
                for (int y = top; y < bottom; y++)
                    for (int x = 0; x < wide; x++)
                    {
                        int at = y * wide + x;
                        if (((shifted[at] >> 24) & 255) >= 128) continue;
                        int right = x + split < wide ? (shifted[at + split] >> 24) & 255 : 0, left = x - split >= 0 ? (shifted[at - split] >> 24) & 255 : 0;
                        if (right > 128) pixels[at] = (int)(0.6 * right) << 24 | one;
                        else if (left > 128) pixels[at] = (int)(0.6 * left) << 24 | other;
                    }
                int bars = roll.Next(4);
                for (int b = 0; b < bars; b++)
                {
                    int y0 = top + roll.Next(span), tall = 1 + roll.Next(3), x0 = Math.Max(0, body.Left - 6 + roll.Next(Math.Max(1, body.Width / 2))), length = Math.Max(4, (int)(body.Width * (0.2 + 0.5 * roll.NextDouble()) * level));
                    int colour = b % 2 == 0 ? one : other;
                    for (int y = y0; y < y0 + tall && y < bottom; y++)
                        for (int x = x0; x < x0 + length && x < wide; x++)
                        {
                            int at = y * wide + x;
                            pixels[at] = Over(pixels[at], 153 << 24 | colour);
                        }
                }
            }

            private static int Over(int under, int over)
            {
                double a = ((over >> 24) & 255) / 255.0, b = ((under >> 24) & 255) / 255.0, alpha = a + b * (1 - a);
                if (alpha <= 0) return 0;
                Func<int, double> mix = delegate(int s) { return (((over >> s) & 255) * a + ((under >> s) & 255) * b * (1 - a)) / alpha; };
                return (int)Math.Round(alpha * 255) << 24 | (int)Math.Round(mix(16)) << 16 | (int)Math.Round(mix(8)) << 8 | (int)Math.Round(mix(0));
            }

            // Small z's in the ink colour rising off the head, each a share of the loop behind the last so the loop joins up.
            private void Zs(Graphics g, Family family, PointF anchor, Bitmap look, Pose pose)
            {
                float below = BelowFeet(family, look);
                PointF head = family.Lying ? new PointF(anchor.X - look.Width / 2f + look.Width * 0.12f + below / 2, anchor.Y - look.Height * 0.9f) : new PointF(anchor.X + look.Width * 0.25f, anchor.Y - look.Height * 0.92f + below);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                for (int z = 0; z < pose.Zs; z++)
                {
                    double t = (pose.ZPhase + z / (double)pose.Zs) % 1;
                    float size = 7 + 6 * (float)t, x = head.X + 10 + 16 * (float)t + 4 * (float)Math.Sin(t * Math.PI * 2), y = head.Y - 4 - 46 * (float)t;
                    if (family.Lying) y = Math.Max(size + 1, y);
                    int alpha = (int)(255 * Math.Sin(Math.PI * t));
                    if (alpha <= 4) continue;
                    using (Pen pen = new Pen(Color.FromArgb(alpha, drawing.Ink), Math.Max(1.5f, size / 5)))
                        g.DrawLines(pen, new[] { new PointF(x, y), new PointF(x + size, y), new PointF(x, y + size), new PointF(x + size, y + size) });
                }
            }

            // Her standing mouth shapes are drawn over her standing loop, so these cells hold only what each shape changes on
            // the drawing standing still.
            private int[] Lips(Bitmap paper, int shape)
            {
                int[] plain = Draw(paper, stand, new Pose(), 0);
                if (shape == 0 || !drawing.Mouth.HasValue) return new int[plain.Length];
                int[] talking = Draw(paper, stand, new Pose { Mouth = shape }, 0);
                for (int i = 0; i < talking.Length; i++) if (talking[i] == plain[i]) talking[i] = 0;
                return talking;
            }

            // Ribbons in the drawing's colours where her own ribbons are in each frame: a ball pulling tight, then ribbons
            // loosening and fading as the body forms out of them.
            private int[] Ribbons(Bitmap paper, int i, int count)
            {
                Rectangle box = HerBox("form", i);
                using (Graphics g = Graphics.FromImage(paper))
                {
                    g.Clear(Color.Transparent);
                    if (!box.IsEmpty)
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        Color[] colours = { drawing.Accent, drawing.Main, drawing.Accent2, drawing.Ink };
                        PointF middle = new PointF(box.Left + box.Width / 2f, box.Top + box.Height / 2f);
                        float rx = box.Width / 2f, ry = box.Height / 2f, thick = Math.Max(3, Math.Min(box.Width, box.Height) / 12f);
                        bool ball = i < CapriDesktop.Ribbons.Ball;
                        float fade = ball ? 1 : 1 - (i - CapriDesktop.Ribbons.Ball + 1) / (float)(count - CapriDesktop.Ribbons.Ball + 1);
                        for (int k = 0; k < 7; k++)
                        {
                            Color colour = Color.FromArgb((int)(235 * fade), colours[k % colours.Length]);
                            using (Pen pen = new Pen(colour, thick * (ball ? 1 : fade + 0.3f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            {
                                float turn = k * 51.4f + i * 23;
                                GraphicsState kept = g.Save();
                                g.TranslateTransform(middle.X, middle.Y);
                                g.RotateTransform(turn);
                                if (ball) g.DrawArc(pen, -rx + thick, -ry * 0.55f, Math.Max(2, 2 * rx - 2 * thick), Math.Max(2, ry * 1.1f), 0, 250);
                                else
                                {
                                    float reach = Math.Max(rx, ry) - thick;
                                    g.DrawBezier(pen, new PointF(0, 0), new PointF(reach * 0.4f, -reach * 0.5f), new PointF(reach * 0.7f, reach * 0.4f), new PointF(reach, 0));
                                }
                                g.Restore(kept);
                            }
                        }
                    }
                }
                return Pixels(paper);
            }

            // A ring with six sparks where her own click art is in each frame, in the accent colours.
            private int[] Ring(Bitmap paper, int i, int count)
            {
                Rectangle box = HerBox("click", i);
                using (Graphics g = Graphics.FromImage(paper))
                {
                    g.Clear(Color.Transparent);
                    if (!box.IsEmpty)
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        float t = i / (float)Math.Max(1, count - 1), r = Math.Max(2, Math.Min(box.Width, box.Height) / 2f - 2);
                        PointF middle = new PointF(box.Left + box.Width / 2f, box.Top + box.Height / 2f);
                        using (Pen ring = new Pen(Color.FromArgb((int)(230 * (1 - 0.6f * t)), drawing.Accent), 1 + 3 * (1 - t)))
                            g.DrawEllipse(ring, middle.X - r * 0.8f, middle.Y - r * 0.8f, r * 1.6f, r * 1.6f);
                        using (Pen spark = new Pen(Color.FromArgb((int)(240 * (1 - 0.7f * t)), drawing.Accent2), 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            for (int k = 0; k < 6; k++)
                            {
                                double angle = Math.PI / 6 + k * Math.PI / 3;
                                float from = r * (0.85f + 0.1f * t), to = r;
                                g.DrawLine(spark, middle.X + (float)Math.Cos(angle) * from, middle.Y + (float)Math.Sin(angle) * from, middle.X + (float)Math.Cos(angle) * to, middle.Y + (float)Math.Sin(angle) * to);
                            }
                    }
                }
                return Pixels(paper);
            }

            // Their portrait: the top of the drawing, squared, with a small margin.
            internal Bitmap Portrait()
            {
                int wide, high;
                using (Stream art = Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.Sprite." + Face + ".png"))
                    if (!Mods.PngSize(art, out wide, out high)) throw new ModException("Capri's face art is missing from this build.");
                Bitmap face = new Bitmap(wide, high, PixelFormat.Format32bppArgb);
                int w = drawing.Art.Width, h = drawing.Art.Height;
                float side = Math.Max(h * 0.45f, Math.Min(w, h * 0.6f)), middle = drawing.Eyes.HasValue ? drawing.Eyes.Value.Left + drawing.Eyes.Value.Width / 2 : w / 2f;
                const int margin = 9;
                // Cut onto a clear square first, so a crop past the drawing's sides stays clear instead of smearing its edge.
                int square = Math.Max(1, (int)Math.Ceiling(side));
                using (Bitmap cut = new Bitmap(square, square, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(cut))
                    {
                        g.Clear(Color.Transparent);
                        g.DrawImage(drawing.Art, new Rectangle((int)Math.Round(square / 2f - middle), 0, w, h), 0, 0, w, h, GraphicsUnit.Pixel);
                    }
                    using (Graphics g = Graphics.FromImage(face))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        using (ImageAttributes edges = new ImageAttributes())
                        {
                            edges.SetWrapMode(WrapMode.TileFlipXY);
                            g.DrawImage(cut, new Rectangle(margin, margin, wide - 2 * margin, high - 2 * margin), 0, 0, square, square, GraphicsUnit.Pixel, edges);
                        }
                    }
                }
                return face;
            }

            public void Dispose()
            {
                foreach (Family family in new[] { stand, standOld, held, perch, lie })
                {
                    foreach (Bitmap look in family.Looks.Values) look.Dispose();
                    family.Looks.Clear();
                }
            }
        }

        internal static byte[] Png(Bitmap art)
        {
            using (MemoryStream bytes = new MemoryStream())
            {
                art.Save(bytes, ImageFormat.Png);
                return bytes.ToArray();
            }
        }

        // Every strip, or just the ones named in only, as PNG bytes under the names a pack holds them by.
        internal static Dictionary<string, byte[]> Make(CompanionDrawing drawing, int seed, Action<int, int, string> progress, ICollection<string> only)
        {
            Dictionary<string, byte[]> made = new Dictionary<string, byte[]>();
            List<string> wanted = new List<string>();
            foreach (string title in Strips) if (only == null || only.Contains(title)) wanted.Add(title);
            bool face = only == null || only.Contains(Face);
            int total = wanted.Count + (face ? 1 : 0), done = 0;
            using (Maker maker = new Maker(drawing, seed))
            {
                foreach (string title in wanted)
                {
                    if (progress != null) progress(done, total, title);
                    using (Bitmap strip = maker.Strip(title)) made[title + ".png"] = Png(strip);
                    done++;
                }
                if (face)
                {
                    if (progress != null) progress(done, total, Face);
                    using (Bitmap portrait = maker.Portrait()) made[Face + ".png"] = Png(portrait);
                    done++;
                }
            }
            if (progress != null) progress(done, total, null);
            return made;
        }
    }
}
