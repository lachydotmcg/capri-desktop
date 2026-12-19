using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using SkiaSharp;

namespace CapriDesktop
{
    // The drawing calls the new Mainframe's pages make, rebuilt for the cross app. Everything is in DIPs, the
    // boards' CSS pixels, and colours are straight sRGB with alpha the way the boards write them, the same
    // contract as the Windows GlassCanvas; GlassSkia in GlassSkia.cs draws them with Skia.
    internal abstract class GlassCanvas
    {
        public abstract float Width { get; }
        public abstract float Height { get; }
        // Device pixels per DIP, for snapping hairlines.
        public abstract float Scale { get; }

        public abstract void Save();
        public abstract void Restore();
        public abstract void Translate(float dx, float dy);
        public abstract void ScaleAt(float sx, float sy, float cx, float cy);
        public abstract void RotateAt(float degrees, float cx, float cy);
        public abstract void SkewAt(float degreesX, float degreesY, float cx, float cy);

        // Clips and opacity nest; each Push is matched by one Pop.
        public abstract void PushClip(RectangleF r);
        public abstract void PushClip(GlassPath shape);
        public abstract void PushOpacity(float alpha);
        public abstract void Pop();

        public abstract void Fill(RectangleF r, Color c);
        public abstract void Fill(GlassPath shape, Color c);
        // A CSS gradient laid out over box, the element's border box, then painted inside r or shape.
        public abstract void Fill(RectangleF r, GlassGradient g, RectangleF box);
        public abstract void Fill(GlassPath shape, GlassGradient g, RectangleF box);
        public abstract void Stroke(GlassPath shape, Color c, float width);
        public abstract void Line(float x1, float y1, float x2, float y2, Color c, float width);
        // CSS box-shadow: inset 0 0 0 Npx c.
        public abstract void Inset(RectangleF r, Color c, float width);
        // The shape blurred by a Gaussian with this sigma, without the shape itself: CSS filter: blur(Npx) is
        // sigma N, a box-shadow's blur radius N is sigma N / 2.
        public abstract void Blur(GlassPath shape, Color c, float sigma);

        public abstract void Image(GlassImage image, RectangleF dest, RectangleF source, float alpha);

        // Text in CSS line boxes: the first line box's top is at box.Y, each line is font.Line tall, and lines
        // wrap at box.Width when lines isn't 1. lines 0 is no limit. With ellipsis the last allowed line ends
        // in "...".
        public abstract void Text(string text, GlassFont font, Color c, RectangleF box, GlassAlign align, int lines, bool ellipsis);
        public abstract SizeF Measure(string text, GlassFont font, float width, int lines);

        public void Image(GlassImage image, RectangleF dest, float alpha) { Image(image, dest, new RectangleF(0, 0, image.Width, image.Height), alpha); }
        public void Text(string text, GlassFont font, Color c, float x, float y) { Text(text, font, c, new RectangleF(x, y, 100000, font.Line), GlassAlign.Left, 1, false); }
    }

    internal enum GlassAlign { Left, Center, Right }

    internal enum GlassFace { Title, Rajdhani, Mono, Oxanium }

    // CSS font shorthand: face, weight, size in px, letter-spacing in em, line-height in px, and
    // text-transform: uppercase. Title is her Capri Mainframe face, with Oxanium for the few marks it lacks.
    internal sealed class GlassFont
    {
        public readonly GlassFace Face;
        public readonly int Weight;
        public readonly float Size;
        public readonly float Spacing;
        public readonly float Line;
        public readonly bool Upper;
        internal object Cache;

        public GlassFont(GlassFace face, int weight, float size, float spacing, float line, bool upper)
        {
            Face = face;
            Weight = weight;
            Size = size;
            Spacing = spacing;
            Line = line;
            Upper = upper;
        }

        public string Shown(string text) { return Upper && text != null ? text.ToUpperInvariant() : text; }
    }

    internal struct GlassStop
    {
        public float At;
        public Color Color;
        public GlassStop(float at, Color color) { At = at; Color = color; }
    }
    // linear-gradient, repeating-linear-gradient and radial-gradient as CSS lays them out. Linear stops are
    // fractions of the gradient line, or px along it when Px is set (repeating gradients always use px).
    // Radial is an ellipse farthest-corner gradient from the box's centre, or from At when it's set, with
    // stops as fractions.
    internal sealed class GlassGradient
    {
        public readonly bool Radial;
        public readonly bool Repeat;
        public readonly bool Px;
        public readonly float Angle;
        public readonly GlassStop[] Stops;
        public PointF At = new PointF(float.NaN, float.NaN);
        public SizeF Radius;
        internal object Cache;

        private GlassGradient(bool radial, bool repeat, bool px, float angle, GlassStop[] stops)
        {
            Radial = radial;
            Repeat = repeat;
            Px = px;
            Angle = angle;
            Stops = stops;
        }

        public static GlassGradient Linear(float angle, params GlassStop[] stops) { return new GlassGradient(false, false, false, angle, stops); }
        public static GlassGradient LinearPx(float angle, params GlassStop[] stops) { return new GlassGradient(false, false, true, angle, stops); }
        public static GlassGradient Repeating(float angle, params GlassStop[] stops) { return new GlassGradient(false, true, true, angle, stops); }
        public static GlassGradient Ellipse(params GlassStop[] stops) { return new GlassGradient(true, false, false, 0, stops); }

        // repeating-linear-gradient(angle, c 0 on, transparent on period): the boards' hatches and scanlines.
        public static GlassGradient Stripes(float angle, Color c, float on, float period)
        {
            return Repeating(angle, new GlassStop(0, c), new GlassStop(on, c), new GlassStop(on, Color.FromArgb(0, c)), new GlassStop(period, Color.FromArgb(0, c)));
        }
    }

    // A picture the canvas draws. Change Pixels then bump Version, and the backend uploads it again.
    internal sealed class GlassImage : IDisposable
    {
        public SKBitmap Pixels;
        public int Version;
        internal object Cache;
        internal int CachedVersion = -1;

        public GlassImage(SKBitmap pixels) { Pixels = pixels; }

        public int Width { get { return Pixels != null ? Pixels.Width : 0; } }
        public int Height { get { return Pixels != null ? Pixels.Height : 0; } }

        public void Dispose()
        {
            IDisposable cached = Cache as IDisposable;
            if (cached != null) cached.Dispose();
            Cache = null;
            if (Pixels != null) { Pixels.Dispose(); Pixels = null; }
        }
    }

    internal enum GlassOp : byte { Move, Line, Cubic, Quad, Arc, Close }
    // A vector shape: figures of lines, curves and SVG arcs. EvenOdd is SVG's fill-rule: evenodd. The
    // backend keeps its geometry in Cache, so build a path once and draw it many times.
    internal sealed class GlassPath
    {
        internal readonly List<GlassOp> Ops = new List<GlassOp>();
        internal readonly List<float> Args = new List<float>();
        public bool EvenOdd;
        internal bool IsEllipse;
        internal RectangleF EllipseRect;
        internal object Cache;
        private float lastX, lastY, startX, startY;

        public GlassPath Move(float x, float y) { Ops.Add(GlassOp.Move); Args.Add(x); Args.Add(y); lastX = startX = x; lastY = startY = y; IsEllipse = false; Cache = null; return this; }

        public GlassPath Line(float x, float y) { Ops.Add(GlassOp.Line); Args.Add(x); Args.Add(y); lastX = x; lastY = y; IsEllipse = false; Cache = null; return this; }

        public GlassPath Cubic(float x1, float y1, float x2, float y2, float x, float y)
        {
            Ops.Add(GlassOp.Cubic);
            Args.Add(x1); Args.Add(y1); Args.Add(x2); Args.Add(y2); Args.Add(x); Args.Add(y);
            lastX = x;
            lastY = y;
            IsEllipse = false;
            Cache = null;
            return this;
        }

        public GlassPath Quad(float x1, float y1, float x, float y)
        {
            Ops.Add(GlassOp.Quad);
            Args.Add(x1); Args.Add(y1); Args.Add(x); Args.Add(y);
            lastX = x;
            lastY = y;
            IsEllipse = false;
            Cache = null;
            return this;
        }

        // SVG's A command: radii, x-axis rotation in degrees, large-arc and sweep flags, end point. Sweep is
        // clockwise on screen.
        public GlassPath Arc(float rx, float ry, float rotation, bool large, bool sweep, float x, float y)
        {
            Ops.Add(GlassOp.Arc);
            Args.Add(rx); Args.Add(ry); Args.Add(rotation); Args.Add(large ? 1 : 0); Args.Add(sweep ? 1 : 0); Args.Add(x); Args.Add(y);
            lastX = x;
            lastY = y;
            IsEllipse = false;
            Cache = null;
            return this;
        }

        public GlassPath Close() { Ops.Add(GlassOp.Close); lastX = startX; lastY = startY; IsEllipse = false; Cache = null; return this; }

        public GlassPath Add(GlassPath other)
        {
            Ops.AddRange(other.Ops);
            Args.AddRange(other.Args);
            lastX = other.lastX;
            lastY = other.lastY;
            startX = other.startX;
            startY = other.startY;
            IsEllipse = false;
            Cache = null;
            return this;
        }

        public static GlassPath Poly(params float[] xy)
        {
            GlassPath p = new GlassPath();
            for (int i = 0; i + 1 < xy.Length; i += 2) { if (i == 0) p.Move(xy[0], xy[1]); else p.Line(xy[i], xy[i + 1]); }
            return p.Close();
        }

        public static GlassPath Rect(RectangleF r) { return Poly(r.Left, r.Top, r.Right, r.Top, r.Right, r.Bottom, r.Left, r.Bottom); }

        public static GlassPath Ellipse(RectangleF r)
        {
            float rx = r.Width / 2, ry = r.Height / 2;
            GlassPath p = new GlassPath().Move(r.Left, r.Top + ry);
            p.Arc(rx, ry, 0, false, true, r.Right, r.Top + ry);
            p.Arc(rx, ry, 0, false, true, r.Left, r.Top + ry);
            p.Close();
            p.IsEllipse = true;
            p.EllipseRect = r;
            return p;
        }

        // clip-path: polygon(0 0,100% 0,100% calc(100% - c),calc(100% - c) 100%,0 100%), the boards' usual cut corner.
        public static GlassPath CutBottomRight(RectangleF r, float c) { return Poly(r.Left, r.Top, r.Right, r.Top, r.Right, r.Bottom - c, r.Right - c, r.Bottom, r.Left, r.Bottom); }

        // clip-path: polygon(c 0,100% 0,100% 100%,0 100%,0 c).
        public static GlassPath CutTopLeft(RectangleF r, float c) { return Poly(r.Left + c, r.Top, r.Right, r.Top, r.Right, r.Bottom, r.Left, r.Bottom, r.Left, r.Top + c); }

        // The 1 px rim the boards draw with an evenodd clip-path: the shape minus itself inset by w, with a corner cut c.
        public static GlassPath RimBottomRight(RectangleF r, float c, float w)
        {
            float d = c + w * 0.41f;
            GlassPath outer = CutBottomRight(r, c);
            GlassPath inner = Poly(r.Left + w, r.Top + w, r.Right - w, r.Top + w, r.Right - w, r.Bottom - d, r.Right - d, r.Bottom - w, r.Left + w, r.Bottom - w);
            GlassPath rim = outer.Add(inner);
            rim.EvenOdd = true;
            return rim;
        }

        public static GlassPath RimTopLeft(RectangleF r, float c, float w)
        {
            float d = c + w * 0.41f;
            GlassPath outer = CutTopLeft(r, c);
            GlassPath inner = Poly(r.Left + d, r.Top + w, r.Right - w, r.Top + w, r.Right - w, r.Bottom - w, r.Left + w, r.Bottom - w, r.Left + w, r.Top + d);
            GlassPath rim = outer.Add(inner);
            rim.EvenOdd = true;
            return rim;
        }
        // A copy scaled about the origin, then moved: icons are drawn in a 24 unit viewBox and placed with this.
        public GlassPath Placed(float scale, float dx, float dy)
        {
            GlassPath p = new GlassPath();
            p.EvenOdd = EvenOdd;
            p.Ops.AddRange(Ops);
            int a = 0;
            foreach (GlassOp op in Ops)
            {
                switch (op)
                {
                    case GlassOp.Move:
                    case GlassOp.Line:
                        p.Args.Add(Args[a] * scale + dx); p.Args.Add(Args[a + 1] * scale + dy); a += 2; break;
                    case GlassOp.Quad:
                        for (int i = 0; i < 4; i += 2) { p.Args.Add(Args[a + i] * scale + dx); p.Args.Add(Args[a + i + 1] * scale + dy); }
                        a += 4;
                        break;
                    case GlassOp.Cubic:
                        for (int i = 0; i < 6; i += 2) { p.Args.Add(Args[a + i] * scale + dx); p.Args.Add(Args[a + i + 1] * scale + dy); }
                        a += 6;
                        break;
                    case GlassOp.Arc:
                        p.Args.Add(Args[a] * scale); p.Args.Add(Args[a + 1] * scale); p.Args.Add(Args[a + 2]); p.Args.Add(Args[a + 3]); p.Args.Add(Args[a + 4]);
                        p.Args.Add(Args[a + 5] * scale + dx); p.Args.Add(Args[a + 6] * scale + dy);
                        a += 7;
                        break;
                }
            }
            return p;
        }

        public RectangleF Bounds()
        {
            float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
            int a = 0;
            foreach (GlassOp op in Ops)
            {
                int n = op == GlassOp.Move || op == GlassOp.Line ? 2 : op == GlassOp.Quad ? 4 : op == GlassOp.Cubic ? 6 : op == GlassOp.Arc ? 7 : 0;
                int from = op == GlassOp.Arc ? a + 5 : a;
                for (int i = from; i + 1 < a + n; i += 2)
                {
                    left = Math.Min(left, Args[i]); right = Math.Max(right, Args[i]);
                    top = Math.Min(top, Args[i + 1]); bottom = Math.Max(bottom, Args[i + 1]);
                }
                if (op == GlassOp.Arc)
                {
                    float r = Math.Max(Args[a], Args[a + 1]);
                    left -= r; top -= r; right += r; bottom += r;
                }
                a += n;
            }
            return left > right ? RectangleF.Empty : RectangleF.FromLTRB(left, top, right, bottom);
        }
        // SVG path data, the d attribute, with every command and its relative form.
        public static GlassPath Svg(string d) { return Svg(d, false); }

        public static GlassPath Svg(string d, bool evenOdd)
        {
            GlassPath p = new GlassPath();
            p.EvenOdd = evenOdd;
            int i = 0;
            char command = ' ';
            float x = 0, y = 0, sx = 0, sy = 0, cx = 0, cy = 0, qx = 0, qy = 0;
            char previous = ' ';
            while (true)
            {
                SkipGaps(d, ref i);
                if (i >= d.Length) break;
                char ch = d[i];
                if (char.IsLetter(ch) && ch != 'e' && ch != 'E') { command = ch; i++; }
                else if (command == ' ') throw new FormatException("Path data starts without a command.");
                bool rel = char.IsLower(command);
                switch (char.ToUpperInvariant(command))
                {
                    case 'M':
                        {
                            float nx = Number(d, ref i), ny = Number(d, ref i);
                            if (rel) { nx += x; ny += y; }
                            p.Move(nx, ny);
                            x = sx = nx; y = sy = ny;
                            command = rel ? 'l' : 'L';
                            break;
                        }
                    case 'L':
                        {
                            float nx = Number(d, ref i), ny = Number(d, ref i);
                            if (rel) { nx += x; ny += y; }
                            p.Line(nx, ny);
                            x = nx; y = ny;
                            break;
                        }
                    case 'H':
                        {
                            float nx = Number(d, ref i);
                            if (rel) nx += x;
                            p.Line(nx, y);
                            x = nx;
                            break;
                        }
                    case 'V':
                        {
                            float ny = Number(d, ref i);
                            if (rel) ny += y;
                            p.Line(x, ny);
                            y = ny;
                            break;
                        }
                    case 'C':
                        {
                            float x1 = Number(d, ref i), y1 = Number(d, ref i), x2 = Number(d, ref i), y2 = Number(d, ref i), nx = Number(d, ref i), ny = Number(d, ref i);
                            if (rel) { x1 += x; y1 += y; x2 += x; y2 += y; nx += x; ny += y; }
                            p.Cubic(x1, y1, x2, y2, nx, ny);
                            cx = x2; cy = y2; x = nx; y = ny;
                            break;
                        }
                    case 'S':
                        {
                            float x2 = Number(d, ref i), y2 = Number(d, ref i), nx = Number(d, ref i), ny = Number(d, ref i);
                            if (rel) { x2 += x; y2 += y; nx += x; ny += y; }
                            bool follows = "CcSs".IndexOf(previous) >= 0;
                            float x1 = follows ? 2 * x - cx : x, y1 = follows ? 2 * y - cy : y;
                            p.Cubic(x1, y1, x2, y2, nx, ny);
                            cx = x2; cy = y2; x = nx; y = ny;
                            break;
                        }
                    case 'Q':
                        {
                            float x1 = Number(d, ref i), y1 = Number(d, ref i), nx = Number(d, ref i), ny = Number(d, ref i);
                            if (rel) { x1 += x; y1 += y; nx += x; ny += y; }
                            p.Quad(x1, y1, nx, ny);
                            qx = x1; qy = y1; x = nx; y = ny;
                            break;
                        }
                    case 'T':
                        {
                            float nx = Number(d, ref i), ny = Number(d, ref i);
                            if (rel) { nx += x; ny += y; }
                            bool follows = "QqTt".IndexOf(previous) >= 0;
                            float x1 = follows ? 2 * x - qx : x, y1 = follows ? 2 * y - qy : y;
                            p.Quad(x1, y1, nx, ny);
                            qx = x1; qy = y1; x = nx; y = ny;
                            break;
                        }
                    case 'A':
                        {
                            float rx = Number(d, ref i), ry = Number(d, ref i), rotation = Number(d, ref i);
                            bool large = Flag(d, ref i), sweep = Flag(d, ref i);
                            float nx = Number(d, ref i), ny = Number(d, ref i);
                            if (rel) { nx += x; ny += y; }
                            if (rx == 0 || ry == 0) p.Line(nx, ny);
                            else p.Arc(Math.Abs(rx), Math.Abs(ry), rotation, large, sweep, nx, ny);
                            x = nx; y = ny;
                            break;
                        }
                    case 'Z':
                        p.Close();
                        x = sx; y = sy;
                        break;
                    default:
                        throw new FormatException("Unknown path command " + command + ".");
                }
                previous = command;
                if (char.ToUpperInvariant(command) == 'Z') command = ' ';
            }
            return p;
        }

        private static void SkipGaps(string d, ref int i)
        {
            while (i < d.Length && (char.IsWhiteSpace(d[i]) || d[i] == ',')) i++;
        }

        private static bool Flag(string d, ref int i)
        {
            SkipGaps(d, ref i);
            if (i >= d.Length || (d[i] != '0' && d[i] != '1')) throw new FormatException("An arc flag is missing.");
            return d[i++] == '1';
        }

        private static float Number(string d, ref int i)
        {
            SkipGaps(d, ref i);
            int start = i;
            if (i < d.Length && (d[i] == '-' || d[i] == '+')) i++;
            bool dot = false;
            while (i < d.Length && (char.IsDigit(d[i]) || (d[i] == '.' && !dot))) { if (d[i] == '.') dot = true; i++; }
            if (i < d.Length && (d[i] == 'e' || d[i] == 'E'))
            {
                int mark = i++;
                if (i < d.Length && (d[i] == '-' || d[i] == '+')) i++;
                if (i < d.Length && char.IsDigit(d[i])) { while (i < d.Length && char.IsDigit(d[i])) i++; }
                else i = mark;
            }
            if (i == start) throw new FormatException("A number is missing in path data at " + start + ".");
            return float.Parse(d.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }

    // What the window and the offscreen renderer draw: one frame of a scene at a time on its clock, in ms.
    internal interface IGlassScene
    {
        SizeF Size { get; }
        void Draw(GlassCanvas g, double now);
        bool Moving(double now);
    }
}