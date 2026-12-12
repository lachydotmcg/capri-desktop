using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using Avalonia.Platform;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed class GlassSkia : GlassCanvas, IDisposable
    {
        private readonly SKCanvas canvas;
        private readonly float width, height, scale;
        private readonly SKMatrix basis;
        private readonly Stack<SKMatrix> saved = new Stack<SKMatrix>();
        private SKMatrix transform = SKMatrix.Identity;
        private readonly SKPaint paint = new SKPaint { IsAntialias = true };

        internal GlassSkia(SKCanvas canvas, float width, float height, float zoom, float device)
        {
            this.canvas = canvas;
            this.width = width;
            this.height = height;
            scale = device;
            basis = SKMatrix.CreateScale(zoom, zoom);
        }

        public override float Width { get { return width; } }
        public override float Height { get { return height; } }
        public override float Scale { get { return scale; } }

        public void Dispose() { paint.Dispose(); }

        private void Apply() { canvas.SetMatrix(basis.PreConcat(transform)); }

        private void Local(SKMatrix m) { transform = transform.PreConcat(m); }

        internal void Perspective(SKMatrix m) { Local(m); }

        internal static SKMatrix Turn(float degrees, float cx, float cy, float distance)
        {
            double radians = degrees * Math.PI / 180;
            float cos = (float)Math.Cos(radians), k = (float)Math.Sin(radians) / distance;
            return new SKMatrix { ScaleX = cos - k * cx, SkewX = 0, TransX = cx + k * cx * cx - cos * cx, SkewY = -k * cy, ScaleY = 1, TransY = k * cx * cy, Persp0 = -k, Persp1 = 0, Persp2 = 1 + k * cx };
        }

        public override void Save() { saved.Push(transform); }
        public override void Restore() { if (saved.Count > 0) transform = saved.Pop(); }
        public override void Translate(float dx, float dy) { Local(SKMatrix.CreateTranslation(dx, dy)); }
        public override void ScaleAt(float sx, float sy, float cx, float cy) { Local(SKMatrix.CreateScale(sx, sy, cx, cy)); }
        public override void RotateAt(float degrees, float cx, float cy) { Local(SKMatrix.CreateRotationDegrees(degrees, cx, cy)); }

        public override void SkewAt(float degreesX, float degreesY, float cx, float cy)
        {
            float x = (float)Math.Tan(degreesX * Math.PI / 180), y = (float)Math.Tan(degreesY * Math.PI / 180);
            Local(new SKMatrix { ScaleX = 1, SkewX = x, TransX = -cy * x, SkewY = y, ScaleY = 1, TransY = -cx * y, Persp2 = 1 });
        }

        public override void PushClip(RectangleF r)
        {
            canvas.Save();
            Apply();
            canvas.ClipRect(Rect(r), SKClipOperation.Intersect, true);
        }

        public override void PushClip(GlassPath shape)
        {
            canvas.Save();
            Apply();
            canvas.ClipPath(Path(shape), SKClipOperation.Intersect, true);
        }

        public override void PushOpacity(float alpha)
        {
            using (SKPaint layer = new SKPaint { Color = new SKColor(0, 0, 0, (byte)Math.Round(Math.Max(0, Math.Min(1, alpha)) * 255)) })
                canvas.SaveLayer(layer);
        }

        public override void Pop() { canvas.Restore(); }

        private static SKRect Rect(RectangleF r) { return new SKRect(r.Left, r.Top, r.Right, r.Bottom); }

        private static SKColor Ink(Color c) { return new SKColor(c.R, c.G, c.B, c.A); }

        private SKPaint Solid(Color c)
        {
            paint.Shader = null;
            paint.MaskFilter = null;
            paint.Style = SKPaintStyle.Fill;
            paint.Color = Ink(c);
            return paint;
        }

        internal static SKPath Path(GlassPath shape)
        {
            SKPath cached = shape.Cache as SKPath;
            if (cached != null)
            {
                cached.FillType = shape.EvenOdd ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
                return cached;
            }
            SKPath p = new SKPath();
            int a = 0;
            List<float> v = shape.Args;
            foreach (GlassOp op in shape.Ops)
            {
                switch (op)
                {
                    case GlassOp.Move: p.MoveTo(v[a], v[a + 1]); a += 2; break;
                    case GlassOp.Line: p.LineTo(v[a], v[a + 1]); a += 2; break;
                    case GlassOp.Quad: p.QuadTo(v[a], v[a + 1], v[a + 2], v[a + 3]); a += 4; break;
                    case GlassOp.Cubic: p.CubicTo(v[a], v[a + 1], v[a + 2], v[a + 3], v[a + 4], v[a + 5]); a += 6; break;
                    case GlassOp.Arc:
                        p.ArcTo(v[a], v[a + 1], v[a + 2], v[a + 3] != 0 ? SKPathArcSize.Large : SKPathArcSize.Small, v[a + 4] != 0 ? SKPathDirection.Clockwise : SKPathDirection.CounterClockwise, v[a + 5], v[a + 6]);
                        a += 7;
                        break;
                    case GlassOp.Close: p.Close(); break;
                }
            }
            p.FillType = shape.EvenOdd ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
            shape.Cache = p;
            return p;
        }

        public override void Fill(RectangleF r, Color c)
        {
            if (c.A == 0 || r.Width <= 0 || r.Height <= 0) return;
            Apply();
            canvas.DrawRect(Rect(r), Solid(c));
        }

        public override void Fill(GlassPath shape, Color c)
        {
            if (c.A == 0) return;
            Apply();
            canvas.DrawPath(Path(shape), Solid(c));
        }

        public override void Fill(RectangleF r, GlassGradient g, RectangleF box)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            Apply();
            using (SKShader shader = Shader(g, box))
            {
                SKPaint p = Solid(Color.Transparent);
                if (shader == null) p.Color = Ink(Last(g));
                else { p.Color = SKColors.Black; p.Shader = shader; }
                canvas.DrawRect(Rect(r), p);
                p.Shader = null;
            }
        }

        public override void Fill(GlassPath shape, GlassGradient g, RectangleF box)
        {
            Apply();
            using (SKShader shader = Shader(g, box))
            {
                SKPaint p = Solid(Color.Transparent);
                if (shader == null) p.Color = Ink(Last(g));
                else { p.Color = SKColors.Black; p.Shader = shader; }
                canvas.DrawPath(Path(shape), p);
                p.Shader = null;
            }
        }

        private static Color Last(GlassGradient g) { return g.Stops.Length == 0 ? Color.Transparent : g.Stops[g.Stops.Length - 1].Color; }

        private static SKShader Shader(GlassGradient g, RectangleF box)
        {
            if (g.Stops.Length < 2 || box.Width <= 0 || box.Height <= 0) return null;
            GlassStop last = g.Stops[g.Stops.Length - 1];
            if (g.Px && last.At <= 0) return null;
            float unit = g.Px ? last.At : 1;
            SKColor[] colors = new SKColor[g.Stops.Length];
            float[] at = new float[g.Stops.Length];
            float previous = float.MinValue;
            for (int i = 0; i < colors.Length; i++)
            {
                colors[i] = Ink(g.Stops[i].Color);
                at[i] = Math.Max(previous, Math.Max(0, Math.Min(1, g.Stops[i].At / unit)));
                previous = at[i];
            }
            float cx = box.X + box.Width * .5f, cy = box.Y + box.Height * .5f;
            if (g.Radial)
            {
                if (!float.IsNaN(g.At.X)) cx = box.X + g.At.X;
                if (!float.IsNaN(g.At.Y)) cy = box.Y + g.At.Y;
                float rx = g.Radius.Width, ry = g.Radius.Height;
                if (rx <= 0) rx = Math.Max(Math.Abs(cx - box.Left), Math.Abs(box.Right - cx)) * 1.41421356f;
                if (ry <= 0) ry = Math.Max(Math.Abs(cy - box.Top), Math.Abs(box.Bottom - cy)) * 1.41421356f;
                if (rx == 0 || ry == 0) return null;
                SKMatrix place = SKMatrix.CreateScale(rx, ry).PostConcat(SKMatrix.CreateTranslation(cx, cy));
                return SKShader.CreateRadialGradient(new SKPoint(0, 0), 1, colors, at, SKShaderTileMode.Clamp, place);
            }
            double radians = g.Angle * Math.PI / 180;
            float dx = (float)Math.Sin(radians), dy = (float)-Math.Cos(radians);
            float length = Math.Abs(box.Width * dx) + Math.Abs(box.Height * dy);
            float x = cx - dx * length / 2, y = cy - dy * length / 2;
            if (g.Px) length = last.At;
            if (length == 0) return null;
            return SKShader.CreateLinearGradient(new SKPoint(x, y), new SKPoint(x + dx * length, y + dy * length), colors, at, g.Repeat ? SKShaderTileMode.Repeat : SKShaderTileMode.Clamp);
        }

        public override void Stroke(GlassPath shape, Color c, float width)
        {
            if (width <= 0 || c.A == 0) return;
            Apply();
            SKPaint p = Solid(c);
            p.Style = SKPaintStyle.Stroke;
            p.StrokeWidth = width;
            p.StrokeJoin = SKStrokeJoin.Miter;
            p.StrokeCap = SKStrokeCap.Butt;
            canvas.DrawPath(Path(shape), p);
        }

        public override void Line(float x1, float y1, float x2, float y2, Color c, float width)
        {
            if (width <= 0 || c.A == 0) return;
            Apply();
            SKPaint p = Solid(c);
            p.Style = SKPaintStyle.Stroke;
            p.StrokeWidth = width;
            p.StrokeCap = SKStrokeCap.Butt;
            canvas.DrawLine(x1, y1, x2, y2, p);
        }

        public override void Inset(RectangleF r, Color c, float width)
        {
            if (width <= 0 || c.A == 0) return;
            if (width * 2 >= Math.Min(r.Width, r.Height)) { Fill(r, c); return; }
            r.Inflate(-width / 2, -width / 2);
            Apply();
            SKPaint p = Solid(c);
            p.Style = SKPaintStyle.Stroke;
            p.StrokeWidth = width;
            p.StrokeJoin = SKStrokeJoin.Miter;
            canvas.DrawRect(Rect(r), p);
        }

        public override void Blur(GlassPath shape, Color c, float sigma)
        {
            if (c.A == 0) return;
            if (sigma <= 0) { Fill(shape, c); return; }
            Apply();
            SKPaint p = Solid(c);
            using (SKMaskFilter blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, sigma))
            {
                p.MaskFilter = blur;
                canvas.DrawPath(Path(shape), p);
                p.MaskFilter = null;
            }
        }

        public override void Image(GlassImage image, RectangleF dest, RectangleF source, float alpha)
        {
            if (image == null || image.Bitmap == null || image.Bitmap.Picture == null || alpha <= 0) return;
            SKImage picture = image.Cache as SKImage;
            if (picture == null || image.CachedVersion != image.Version)
            {
                if (picture != null) picture.Dispose();
                picture = SKImage.FromBitmap(image.Bitmap.Picture);
                image.Cache = picture;
                image.CachedVersion = image.Version;
            }
            Apply();
            using (SKPaint p = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.High, Color = new SKColor(0, 0, 0, (byte)Math.Round(Math.Min(1, alpha) * 255)) })
                canvas.DrawImage(picture, Rect(source), Rect(dest), p);
        }

        public override void Text(string text, GlassFont font, Color c, RectangleF box, GlassAlign align, int lines, bool ellipsis)
        {
            if (string.IsNullOrEmpty(text) || c.A == 0 || box.Width <= 0) return;
            GlassLayout layout = GlassType.Lay(text, font, box.Width, lines, ellipsis);
            if (layout.Lines.Count == 0) return;
            Apply();
            bool clip = lines > 1 || ellipsis;
            if (clip)
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(box.X, box.Y, box.Right, box.Y + (lines == 0 ? 100000 : lines * font.Line)));
            }
            SKPaint p = Solid(c);
            for (int i = 0; i < layout.Lines.Count; i++)
            {
                GlassLine line = layout.Lines[i];
                if (line.Glyphs.Count == 0) continue;
                float x = box.X;
                if (align == GlassAlign.Center) x += (box.Width - line.Visible) / 2;
                else if (align == GlassAlign.Right) x += box.Width - line.Visible;
                float y = box.Y + i * font.Line;
                using (SKTextBlob blob = GlassType.Blob(line, font, x, y))
                    if (blob != null) canvas.DrawText(blob, 0, 0, p);
            }
            if (clip) canvas.Restore();
        }

        public override SizeF Measure(string text, GlassFont font, float width, int lines)
        {
            if (string.IsNullOrEmpty(text)) return SizeF.Empty;
            GlassLayout layout = GlassType.Lay(text, font, width, lines, false);
            float tall = layout.Lines.Count * font.Line;
            if (lines > 0) tall = Math.Min(tall, lines * font.Line);
            return new SizeF(layout.Width, tall);
        }
    }

    internal struct GlassGlyph
    {
        internal int Face;
        internal ushort Id;
        internal float X;
        internal float Advance;
        internal bool Space;
    }

    internal sealed class GlassLine
    {
        internal readonly List<GlassGlyph> Glyphs = new List<GlassGlyph>();
        internal float Width;
        internal float Visible;
    }

    internal sealed class GlassLayout
    {
        internal readonly List<GlassLine> Lines = new List<GlassLine>();
        internal float Width;
    }

    internal static class GlassType
    {
        private static readonly string[] files = { "CapriMainframe-Bold.ttf", "ShareTechMono-Regular.ttf", "Rajdhani-Medium.ttf", "Rajdhani-SemiBold.ttf", "Rajdhani-Bold.ttf", "Oxanium-SemiBold.ttf", "Oxanium-Bold.ttf" };
        private static readonly int[] weights = { 700, 400, 500, 600, 700, 600, 700 };
        private static List<SKTypeface> faces;
        private static List<float> ascents, descents;
        private static readonly Dictionary<GlassFont, int> named = new Dictionary<GlassFont, int>();
        private static SKTypeface fallback;
        private static readonly object gate = new object();
        private static readonly Dictionary<long, GlassGlyph> glyphs = new Dictionary<long, GlassGlyph>();
        private static readonly Dictionary<string, GlassLayout> layouts = new Dictionary<string, GlassLayout>(StringComparer.Ordinal);
        private static readonly LinkedList<string> recent = new LinkedList<string>();
        private const int LayoutLimit = 2048;

        private static void Load()
        {
            if (faces != null) return;
            SKTypeface[] loaded = new SKTypeface[files.Length];
            float[] up = new float[files.Length], down = new float[files.Length];
            for (int i = 0; i < files.Length; i++)
            {
                try
                {
                    using (Stream stream = AssetLoader.Open(new Uri("avares://Capri/Assets/" + files[i])))
                    using (SKData data = SKData.Create(stream))
                        loaded[i] = SKTypeface.FromData(data);
                }
                catch (Exception) { loaded[i] = null; }
                if (loaded[i] == null) loaded[i] = SKTypeface.Default;
                Metrics(loaded[i], out up[i], out down[i]);
            }
            fallback = SKTypeface.Default;
            ascents = new List<float>(up);
            descents = new List<float>(down);
            faces = new List<SKTypeface>(loaded);
        }

        private static void Metrics(SKTypeface face, out float ascent, out float descent)
        {
            ascent = .8f;
            descent = .2f;
            byte[] os2;
            float em = Math.Max(1, face.UnitsPerEm);
            if (face.TryGetTableData(0x4F532F32, out os2) && os2 != null && os2.Length >= 78)
            {
                int selection = os2[62] << 8 | os2[63];
                if ((selection & 0x80) != 0)
                {
                    ascent = (short)(os2[68] << 8 | os2[69]) / em;
                    descent = -(short)(os2[70] << 8 | os2[71]) / em;
                }
                else
                {
                    ascent = (os2[74] << 8 | os2[75]) / em;
                    descent = (os2[76] << 8 | os2[77]) / em;
                }
                return;
            }
            using (SKFont probe = new SKFont(face, 1))
            {
                SKFontMetrics m = probe.Metrics;
                ascent = -m.Ascent;
                descent = m.Descent;
            }
        }

        private static int Nearest(int weight, int from, int to)
        {
            int best = from;
            for (int i = from; i <= to; i++) if (Math.Abs(weights[i] - weight) < Math.Abs(weights[best] - weight)) best = i;
            return best;
        }

        internal static GlassFont Named(string family, int weight, float size, float spacing, float line, bool upper)
        {
            GlassFont font = new GlassFont(GlassFace.Title, weight, size, spacing, line, upper);
            lock (gate)
            {
                Load();
                SKTypeface face = SKTypeface.FromFamilyName(family, weight >= 600 ? SKFontStyle.Bold : SKFontStyle.Normal);
                if (face != null && string.Equals(face.FamilyName, family, StringComparison.OrdinalIgnoreCase))
                {
                    float up, down;
                    Metrics(face, out up, out down);
                    faces.Add(face);
                    ascents.Add(up);
                    descents.Add(down);
                    named[font] = faces.Count - 1;
                }
            }
            return font;
        }

        private static int Primary(GlassFont font)
        {
            int index;
            if (named.TryGetValue(font, out index)) return index;
            switch (font.Face)
            {
                case GlassFace.Mono: return 1;
                case GlassFace.Rajdhani: return Nearest(font.Weight, 2, 4);
                case GlassFace.Oxanium: return Nearest(font.Weight, 5, 6);
                default: return 0;
            }
        }

        internal static SKFont Font(int face, float size)
        {
            SKFont f = new SKFont(face < 0 ? fallback : faces[face], size);
            f.Edging = SKFontEdging.Antialias;
            f.Subpixel = true;
            f.LinearMetrics = true;
            f.Hinting = SKFontHinting.None;
            return f;
        }

        private static GlassGlyph Glyph(int primary, int second, int code, float size)
        {
            long key = ((long)primary << 56) ^ ((long)(second + 1) << 48) ^ ((long)BitConverter.SingleToInt32Bits(size) << 21) ^ code;
            GlassGlyph found;
            if (glyphs.TryGetValue(key, out found)) return found;
            int face = faces[primary].ContainsGlyph(code) ? primary : second >= 0 && faces[second].ContainsGlyph(code) ? second : -1;
            SKTypeface typeface = face < 0 ? fallback : faces[face];
            if (face < 0 && !fallback.ContainsGlyph(code))
            {
                SKTypeface matched = SKFontManager.Default.MatchCharacter(code);
                if (matched != null) typeface = matched;
            }
            using (SKFont f = new SKFont(typeface, size))
            {
                ushort id = f.GetGlyph(code);
                float[] widths = new float[1];
                f.GetGlyphWidths(new ushort[] { id }, widths, Span<SKRect>.Empty, null);
                found = new GlassGlyph { Face = face, Id = id, Advance = widths[0], Space = code == ' ' || code == '\t' || code == 0x3000 };
            }
            glyphs[key] = found;
            return found;
        }

        internal static GlassLayout Lay(string text, GlassFont font, float width, int lines, bool ellipsis)
        {
            lock (gate)
            {
                Load();
                if (float.IsNaN(width) || float.IsInfinity(width)) width = 100000;
                string key = text + "\u0001" + font.GetHashCode() + "\u0001" + width.ToString("R") + "\u0001" + lines + (ellipsis ? "e" : "");
                GlassLayout hit;
                if (layouts.TryGetValue(key, out hit)) return hit;
                GlassLayout made = Build(font.Shown(text), font, width, lines, ellipsis);
                layouts[key] = made;
                recent.AddFirst(key);
                if (recent.Count > LayoutLimit)
                {
                    layouts.Remove(recent.Last.Value);
                    recent.RemoveLast();
                }
                return made;
            }
        }

        private static List<GlassGlyph> Shape(string text, GlassFont font, int primary, int second, float spacing)
        {
            List<GlassGlyph> run = new List<GlassGlyph>();
            for (int i = 0; i < text.Length; i++)
            {
                int code = text[i];
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) { code = char.ConvertToUtf32(text[i], text[i + 1]); i++; }
                if (code == '\r') continue;
                if (code == '\n') { run.Add(new GlassGlyph { Face = -2 }); continue; }
                GlassGlyph g = Glyph(primary, second, code, font.Size);
                g.Advance += spacing;
                run.Add(g);
            }
            return run;
        }

        private static GlassLayout Build(string text, GlassFont font, float width, int lines, bool ellipsis)
        {
            int primary = Primary(font);
            int second = font.Face == GlassFace.Title && !named.ContainsKey(font) ? Nearest(font.Weight, 5, 6) : -1;
            float spacing = font.Spacing * font.Size;
            List<GlassGlyph> all = Shape(text, font, primary, second, spacing);
            GlassLayout layout = new GlassLayout();
            bool wrap = lines != 1;
            GlassLine line = new GlassLine();
            int i = 0;
            while (i < all.Count)
            {
                GlassGlyph g = all[i];
                if (g.Face == -2) { layout.Lines.Add(line); line = new GlassLine(); i++; continue; }
                if (!wrap || g.Space) { Put(line, g); i++; continue; }
                int end = i;
                float word = 0;
                while (end < all.Count && all[end].Face != -2 && !all[end].Space) { word += all[end].Advance; end++; }
                if (line.Glyphs.Count > 0 && Ending(line) + word > width + .01f)
                {
                    layout.Lines.Add(line);
                    line = new GlassLine();
                }
                for (int k = i; k < end; k++)
                {
                    if (line.Glyphs.Count > 0 && line.Width + all[k].Advance > width + .01f && Ending(line) == line.Width && word > width)
                    {
                        layout.Lines.Add(line);
                        line = new GlassLine();
                    }
                    Put(line, all[k]);
                }
                i = end;
            }
            layout.Lines.Add(line);
            if (lines > 0 && layout.Lines.Count > lines)
            {
                layout.Lines.RemoveRange(lines, layout.Lines.Count - lines);
                if (ellipsis) Trim(layout.Lines[lines - 1], width, primary, second, font, spacing, true);
            }
            else if (ellipsis)
            {
                GlassLine tail = layout.Lines[layout.Lines.Count - 1];
                if (tail.Visible > width + .01f) Trim(tail, width, primary, second, font, spacing, false);
            }
            if (ellipsis)
                foreach (GlassLine each in layout.Lines)
                    if (each.Visible > width + .01f) Trim(each, width, primary, second, font, spacing, false);
            foreach (GlassLine each in layout.Lines) layout.Width = Math.Max(layout.Width, each.Width);
            return layout;
        }

        private static float Ending(GlassLine line)
        {
            float w = line.Width;
            for (int k = line.Glyphs.Count - 1; k >= 0 && line.Glyphs[k].Space; k--) w -= line.Glyphs[k].Advance;
            return w;
        }

        private static void Put(GlassLine line, GlassGlyph g)
        {
            g.X = line.Width;
            line.Glyphs.Add(g);
            line.Width += g.Advance;
            if (!g.Space) line.Visible = line.Width;
        }

        private static void Trim(GlassLine line, float width, int primary, int second, GlassFont font, float spacing, bool always)
        {
            GlassGlyph dots = Glyph(primary, second, 0x2026, font.Size);
            dots.Advance += spacing;
            while (line.Glyphs.Count > 0 && (always || Ending(line) + dots.Advance > width + .01f))
            {
                GlassGlyph last = line.Glyphs[line.Glyphs.Count - 1];
                line.Glyphs.RemoveAt(line.Glyphs.Count - 1);
                line.Width -= last.Advance;
                always = false;
                if (Ending(line) + dots.Advance <= width + .01f) break;
            }
            while (line.Glyphs.Count > 0 && line.Glyphs[line.Glyphs.Count - 1].Space)
            {
                line.Width -= line.Glyphs[line.Glyphs.Count - 1].Advance;
                line.Glyphs.RemoveAt(line.Glyphs.Count - 1);
            }
            line.Visible = line.Width;
            Put(line, dots);
        }

        internal static SKTextBlob Blob(GlassLine line, GlassFont font, float x, float y)
        {
            lock (gate)
            {
                using (SKTextBlobBuilder builder = new SKTextBlobBuilder())
                {
                    int start = 0;
                    bool any = false;
                    while (start < line.Glyphs.Count)
                    {
                        int face = line.Glyphs[start].Face;
                        int end = start;
                        while (end < line.Glyphs.Count && line.Glyphs[end].Face == face) end++;
                        int index = face < 0 ? Primary(font) : face;
                        float baseline = y + (font.Line - (ascents[index] + descents[index]) * font.Size) / 2 + ascents[index] * font.Size;
                        using (SKFont f = Font(face, font.Size))
                        {
                            SKPositionedRunBuffer run = builder.AllocatePositionedRun(f, end - start);
                            Span<ushort> ids = run.GetGlyphSpan();
                            Span<SKPoint> at = run.GetPositionSpan();
                            for (int k = start; k < end; k++)
                            {
                                ids[k - start] = line.Glyphs[k].Id;
                                at[k - start] = new SKPoint(x + line.Glyphs[k].X, baseline);
                            }
                        }
                        any = true;
                        start = end;
                    }
                    return any ? builder.Build() : null;
                }
            }
        }
    }
}
