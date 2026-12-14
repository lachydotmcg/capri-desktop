using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Avalonia.Platform;
using SkiaSharp;

namespace CapriDesktop.Gdi
{
    internal enum SmoothingMode { Default, AntiAlias, HighQuality, None }
    internal enum InterpolationMode { Default, HighQualityBicubic, HighQualityBilinear, Bilinear, NearestNeighbor }
    internal enum PixelOffsetMode { Default, HighQuality, Half, HighSpeed }
    internal enum TextRenderingHint { SystemDefault, AntiAliasGridFit, AntiAlias, ClearTypeGridFit }
    internal enum CompositingQuality { Default, HighQuality, HighSpeed }
    internal enum LineCap { Flat, Round, Square }
    internal enum LineJoin { Miter, Round, Bevel }
    internal enum CombineMode { Replace, Intersect }
    internal enum HatchStyle { DarkHorizontal }
    internal enum FillMode { Alternate, Winding }
    internal enum PixelFormat { Format32bppArgb, Format32bppPArgb, Format24bppRgb }
    internal enum GraphicsUnit { Pixel, Point }
    internal enum FontStyle { Regular = 0, Bold = 1 }
    internal enum StringAlignment { Near, Center, Far }
    internal enum StringTrimming { None, Character, EllipsisCharacter, Word }
    [Flags] internal enum StringFormatFlags { None = 0, NoWrap = 1 }
    internal enum LinearGradientMode { Horizontal, Vertical }
    internal enum DashStyle { Solid, Dash, Dot }

    internal partial class Image : IDisposable
    {
        internal SKBitmap Picture;
        internal Image(SKBitmap picture) { Picture = picture; }
        internal int Width { get { return Picture == null ? 0 : Picture.Width; } }
        internal int Height { get { return Picture == null ? 0 : Picture.Height; } }
        internal Size Size { get { return new Size(Width, Height); } }
        internal static Image FromStream(Stream stream)
        {
            SKBitmap decoded = SKBitmap.Decode(stream);
            if (decoded == null) throw new ArgumentException("Not a picture.");
            return new Bitmap(decoded);
        }
        public void Dispose() { if (Picture != null) Picture.Dispose(); Picture = null; }
    }

    internal sealed partial class Bitmap : Image
    {
        internal Bitmap(SKBitmap picture) : base(picture) { }
        internal Bitmap(int width, int height) : base(new SKBitmap(Math.Max(1, width), Math.Max(1, height), SKColorType.Bgra8888, SKAlphaType.Premul)) { }
        internal Bitmap(int width, int height, PixelFormat format) : this(width, height) { }
        internal Bitmap(Image source) : base(source.Picture.Copy()) { }
        internal Bitmap(Stream stream) : base(SKBitmap.Decode(stream)) { if (Picture == null) throw new ArgumentException("Not a picture."); }
        internal object Clone() { return new Bitmap(this); }
        internal Color GetPixel(int x, int y) { SKColor c = Picture.GetPixel(x, y); return Color.FromArgb(c.Alpha, c.Red, c.Green, c.Blue); }
    }

    internal abstract class Brush : IDisposable
    {
        internal abstract void Apply(SKPaint paint);
        public void Dispose() { }
    }

    internal sealed class SolidBrush : Brush
    {
        internal Color Color;
        internal SolidBrush(Color color) { Color = color; }
        internal override void Apply(SKPaint paint) { paint.Color = Gfx.Sk(Color); paint.Shader = null; }
    }

    internal sealed class ColorBlend
    {
        internal Color[] Colors;
        internal float[] Positions;
    }

    internal sealed class LinearGradientBrush : Brush
    {
        private readonly RectangleF box;
        private readonly Color from, to;
        private readonly float angle;
        internal ColorBlend InterpolationColors;
        internal LinearGradientBrush(RectangleF box, Color from, Color to, float angle) { this.box = box; this.from = from; this.to = to; this.angle = angle; }
        internal LinearGradientBrush(Rectangle box, Color from, Color to, float angle) : this((RectangleF)box, from, to, angle) { }
        internal LinearGradientBrush(RectangleF box, Color from, Color to, LinearGradientMode mode) : this(box, from, to, mode == LinearGradientMode.Vertical ? 90f : 0f) { }
        internal LinearGradientBrush(Rectangle box, Color from, Color to, LinearGradientMode mode) : this((RectangleF)box, from, to, mode) { }
        internal LinearGradientBrush(PointF start, PointF end, Color from, Color to) { box = RectangleF.FromLTRB(start.X, start.Y, end.X, end.Y); this.from = from; this.to = to; angle = (float)(Math.Atan2(end.Y - start.Y, end.X - start.X) * 180 / Math.PI); }
        internal override void Apply(SKPaint paint)
        {
            double radians = angle * Math.PI / 180;
            float cx = box.X + box.Width / 2, cy = box.Y + box.Height / 2;
            float reach = (float)(Math.Abs(box.Width / 2 * Math.Cos(radians)) + Math.Abs(box.Height / 2 * Math.Sin(radians)));
            SKPoint a = new SKPoint(cx - (float)Math.Cos(radians) * reach, cy - (float)Math.Sin(radians) * reach);
            SKPoint b = new SKPoint(cx + (float)Math.Cos(radians) * reach, cy + (float)Math.Sin(radians) * reach);
            SKColor[] colors;
            float[] stops;
            if (InterpolationColors != null && InterpolationColors.Colors != null)
            {
                colors = Array.ConvertAll(InterpolationColors.Colors, Gfx.Sk);
                stops = InterpolationColors.Positions;
            }
            else { colors = new[] { Gfx.Sk(from), Gfx.Sk(to) }; stops = null; }
            paint.Color = SKColors.White;
            paint.Shader = SKShader.CreateLinearGradient(a, b, colors, stops, SKShaderTileMode.Clamp);
        }
    }

    internal sealed class HatchBrush : Brush
    {
        private readonly Color fore, back;
        internal HatchBrush(HatchStyle style, Color fore, Color back) { this.fore = fore; this.back = back; }
        internal override void Apply(SKPaint paint)
        {
            using (SKBitmap tile = new SKBitmap(4, 4, SKColorType.Bgra8888, SKAlphaType.Premul))
            {
                for (int y = 0; y < 4; y++)
                    for (int x = 0; x < 4; x++) tile.SetPixel(x, y, y < 2 ? Gfx.Sk(fore) : Gfx.Sk(back));
                paint.Color = SKColors.White;
                paint.Shader = SKShader.CreateBitmap(tile, SKShaderTileMode.Repeat, SKShaderTileMode.Repeat);
            }
        }
    }

    internal sealed class Pen : IDisposable
    {
        internal Color Color;
        internal float Width = 1;
        internal LineCap StartCap, EndCap;
        internal LineJoin LineJoin;
        internal DashStyle DashStyle;
        internal Pen(Color color, float width = 1) { Color = color; Width = width; }
        internal Pen(Brush brush, float width = 1) { SolidBrush solid = brush as SolidBrush; Color = solid == null ? Color.White : solid.Color; Width = width; }
        internal void Apply(SKPaint paint)
        {
            paint.Color = Gfx.Sk(Color);
            paint.Shader = null;
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = Width;
            paint.StrokeCap = StartCap == LineCap.Round || EndCap == LineCap.Round ? SKStrokeCap.Round : StartCap == LineCap.Square ? SKStrokeCap.Square : SKStrokeCap.Butt;
            paint.StrokeJoin = LineJoin == LineJoin.Round ? SKStrokeJoin.Round : LineJoin == LineJoin.Bevel ? SKStrokeJoin.Bevel : SKStrokeJoin.Miter;
            if (DashStyle != DashStyle.Solid) paint.PathEffect = SKPathEffect.CreateDash(DashStyle == DashStyle.Dash ? new[] { 3 * Width, Width } : new[] { Width, Width }, 0);
        }
        public void Dispose() { }
    }

    internal sealed class GraphicsPath : IDisposable
    {
        internal readonly SKPath Path = new SKPath();
        internal GraphicsPath() { }
        internal GraphicsPath(FillMode mode) { Path.FillType = mode == FillMode.Winding ? SKPathFillType.Winding : SKPathFillType.EvenOdd; }
        internal void AddPolygon(PointF[] points)
        {
            if (points.Length == 0) return;
            Path.MoveTo(points[0].X, points[0].Y);
            for (int i = 1; i < points.Length; i++) Path.LineTo(points[i].X, points[i].Y);
            Path.Close();
        }
        internal void AddPolygon(Point[] points) { AddPolygon(Array.ConvertAll(points, p => new PointF(p.X, p.Y))); }
        internal void AddRectangle(RectangleF box) { Path.AddRect(Gfx.Sk(box)); }
        internal void AddRectangle(Rectangle box) { AddRectangle((RectangleF)box); }
        internal void AddEllipse(RectangleF box) { Path.AddOval(Gfx.Sk(box)); }
        internal void AddEllipse(Rectangle box) { AddEllipse((RectangleF)box); }
        internal void AddEllipse(float x, float y, float width, float height) { Path.AddOval(new SKRect(x, y, x + width, y + height)); }
        internal void AddArc(RectangleF box, float start, float sweep) { Path.ArcTo(Gfx.Sk(box), start, sweep, Path.PointCount == 0); }
        internal void AddArc(Rectangle box, float start, float sweep) { AddArc((RectangleF)box, start, sweep); }
        internal void AddArc(float x, float y, float width, float height, float start, float sweep) { AddArc(new RectangleF(x, y, width, height), start, sweep); }
        internal void AddLine(float x1, float y1, float x2, float y2)
        {
            if (Path.PointCount == 0) Path.MoveTo(x1, y1); else Path.LineTo(x1, y1);
            Path.LineTo(x2, y2);
        }
        internal void AddLine(PointF a, PointF b) { AddLine(a.X, a.Y, b.X, b.Y); }
        internal void AddLines(PointF[] points) { foreach (PointF point in points) { if (Path.PointCount == 0) Path.MoveTo(point.X, point.Y); else Path.LineTo(point.X, point.Y); } }
        internal void AddLines(Point[] points) { AddLines(Array.ConvertAll(points, p => new PointF(p.X, p.Y))); }
        internal void AddBezier(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
        {
            if (Path.PointCount == 0) Path.MoveTo(x1, y1); else Path.LineTo(x1, y1);
            Path.CubicTo(x2, y2, x3, y3, x4, y4);
        }
        internal void CloseFigure() { Path.Close(); }
        internal void CloseAllFigures() { Path.Close(); }
        internal void Reset() { Path.Reset(); }
        public void Dispose() { Path.Dispose(); }
    }

    internal sealed partial class StringFormat : IDisposable
    {
        internal StringAlignment Alignment, LineAlignment;
        internal StringTrimming Trimming;
        internal StringFormatFlags FormatFlags;
        internal StringFormat() { }
        internal StringFormat(StringFormatFlags flags) { FormatFlags = flags; }
        public void Dispose() { }
    }

    internal sealed partial class Font : IDisposable
    {
        internal readonly SKTypeface Face;
        internal readonly float Size;
        internal Font(SKTypeface face, float pixels) { Face = face; Size = pixels; }
        internal Font(string family, float size, FontStyle style = FontStyle.Regular, GraphicsUnit unit = GraphicsUnit.Point)
        {
            Face = Fonts.Named(family, style == FontStyle.Bold);
            Size = unit == GraphicsUnit.Point ? size * 96f / 72f : size;
        }
        internal float Height { get { using (SKPaint paint = Gfx.TextPaint(this)) return paint.FontSpacing; } }
        public void Dispose() { }
    }

    internal static class Fonts
    {
        private static readonly Dictionary<string, SKTypeface> loaded = new Dictionary<string, SKTypeface>();

        private static SKTypeface Asset(string file)
        {
            lock (loaded)
            {
                SKTypeface face;
                if (loaded.TryGetValue(file, out face)) return face;
                try
                {
                    using (Stream stream = AssetLoader.Open(new Uri("avares://Capri/Assets/" + file)))
                    using (SKData data = SKData.Create(stream))
                        face = SKTypeface.FromData(data);
                }
                catch (Exception) { face = null; }
                loaded[file] = face ?? SKTypeface.Default;
                return loaded[file];
            }
        }

        private static float Pixels(float size, GraphicsUnit unit) { return unit == GraphicsUnit.Point ? size * 96f / 72f : size; }
        internal static Font Type(float size, bool bold = false, GraphicsUnit unit = GraphicsUnit.Point) { return new Font(Asset(bold ? "BarlowSemiCondensed-SemiBold.ttf" : "BarlowSemiCondensed-Regular.ttf"), Pixels(size, unit)); }
        internal static Font Display(float size, GraphicsUnit unit = GraphicsUnit.Point) { return new Font(Asset("BarlowCondensed-SemiBold.ttf"), Pixels(size, unit)); }
        internal static Font Mono(float size, FontStyle style = FontStyle.Regular, GraphicsUnit unit = GraphicsUnit.Point) { return new Font(Asset("ShareTechMono-Regular.ttf"), Pixels(size, unit)); }
        internal static Font Title(float pixels) { return new Font(Asset("CapriMainframe-Bold.ttf"), pixels); }
        internal static SKTypeface Named(string family, bool bold) { return SKTypeface.FromFamilyName(family, bold ? SKFontStyle.Bold : SKFontStyle.Normal) ?? SKTypeface.Default; }
    }

    internal sealed class ColorMatrix
    {
        internal readonly float[][] Rows;
        internal ColorMatrix(float[][] rows) { Rows = rows; }
        internal ColorMatrix() { Rows = new[] { new float[] { 1, 0, 0, 0, 0 }, new float[] { 0, 1, 0, 0, 0 }, new float[] { 0, 0, 1, 0, 0 }, new float[] { 0, 0, 0, 1, 0 }, new float[] { 0, 0, 0, 0, 1 } }; }
        internal float Matrix33 { get { return Rows[3][3]; } set { Rows[3][3] = value; } }
    }

    internal sealed partial class ImageAttributes : IDisposable
    {
        internal SKColorFilter Filter;
        internal void SetColorMatrix(ColorMatrix matrix)
        {
            float[] m = new float[20];
            for (int output = 0; output < 4; output++)
            {
                for (int input = 0; input < 4; input++) m[output * 5 + input] = matrix.Rows[input][output];
                m[output * 5 + 4] = matrix.Rows[4][output] * 255;
            }
            Filter = SKColorFilter.CreateColorMatrix(m);
        }
        public void Dispose() { if (Filter != null) Filter.Dispose(); }
    }

    internal sealed class Region { internal int Count; }
    internal sealed class GraphicsState { internal int Count; }

    internal sealed partial class Graphics : IDisposable
    {
        internal readonly SKCanvas Canvas;
        private readonly SKCanvas owned;
        internal SmoothingMode SmoothingMode;
        internal InterpolationMode InterpolationMode;
        internal PixelOffsetMode PixelOffsetMode;
        internal TextRenderingHint TextRenderingHint;
        internal CompositingQuality CompositingQuality;

        internal Graphics(SKCanvas canvas) { Canvas = canvas; }
        private Graphics(SKCanvas canvas, bool own) { Canvas = canvas; owned = own ? canvas : null; }
        internal static Graphics FromImage(Image image) { return new Graphics(new SKCanvas(image.Picture), true); }

        internal Region Clip
        {
            get { return new Region { Count = Canvas.Save() }; }
            set { if (value != null) Canvas.RestoreToCount(value.Count); }
        }

        internal void SetClip(GraphicsPath path, CombineMode mode) { Canvas.ClipPath(path.Path, SKClipOperation.Intersect, true); }
        internal void SetClip(RectangleF box, CombineMode mode) { Canvas.ClipRect(Gfx.Sk(box), SKClipOperation.Intersect, true); }
        internal void SetClip(Rectangle box, CombineMode mode) { SetClip((RectangleF)box, mode); }
        internal void SetClip(GraphicsPath path) { SetClip(path, CombineMode.Intersect); }
        internal GraphicsState Save() { return new GraphicsState { Count = Canvas.Save() }; }
        internal void Restore(GraphicsState state) { if (state != null) Canvas.RestoreToCount(state.Count); }
        internal void TranslateTransform(float x, float y) { Canvas.Translate(x, y); }
        internal void ScaleTransform(float x, float y) { Canvas.Scale(x, y); }
        internal void RotateTransform(float degrees) { Canvas.RotateDegrees(degrees); }
        internal void Clear(Color color) { Canvas.Clear(Gfx.Sk(color)); }

        private SKPaint Fill(Brush brush)
        {
            SKPaint paint = new SKPaint { IsAntialias = SmoothingMode != SmoothingMode.None, Style = SKPaintStyle.Fill };
            brush.Apply(paint);
            if (CompositingMode == CompositingMode.SourceCopy) paint.BlendMode = SKBlendMode.Src;
            return paint;
        }

        private SKPaint Stroke(Pen pen)
        {
            SKPaint paint = new SKPaint { IsAntialias = SmoothingMode != SmoothingMode.None };
            pen.Apply(paint);
            return paint;
        }

        internal void FillPath(Brush brush, GraphicsPath path) { using (SKPaint p = Fill(brush)) Canvas.DrawPath(path.Path, p); }
        internal void DrawPath(Pen pen, GraphicsPath path) { using (SKPaint p = Stroke(pen)) Canvas.DrawPath(path.Path, p); }
        internal void FillRectangle(Brush brush, float x, float y, float width, float height) { using (SKPaint p = Fill(brush)) Canvas.DrawRect(new SKRect(x, y, x + width, y + height), p); }
        internal void FillRectangle(Brush brush, RectangleF box) { FillRectangle(brush, box.X, box.Y, box.Width, box.Height); }
        internal void FillRectangle(Brush brush, Rectangle box) { FillRectangle(brush, box.X, box.Y, box.Width, box.Height); }
        internal void DrawRectangle(Pen pen, float x, float y, float width, float height) { using (SKPaint p = Stroke(pen)) Canvas.DrawRect(new SKRect(x, y, x + width, y + height), p); }
        internal void DrawRectangle(Pen pen, Rectangle box) { DrawRectangle(pen, box.X, box.Y, box.Width, box.Height); }
        internal void DrawRectangle(Pen pen, RectangleF box) { DrawRectangle(pen, box.X, box.Y, box.Width, box.Height); }
        internal void FillEllipse(Brush brush, float x, float y, float width, float height) { using (SKPaint p = Fill(brush)) Canvas.DrawOval(new SKRect(x, y, x + width, y + height), p); }
        internal void FillEllipse(Brush brush, RectangleF box) { FillEllipse(brush, box.X, box.Y, box.Width, box.Height); }
        internal void FillEllipse(Brush brush, Rectangle box) { FillEllipse(brush, box.X, box.Y, box.Width, box.Height); }
        internal void DrawEllipse(Pen pen, float x, float y, float width, float height) { using (SKPaint p = Stroke(pen)) Canvas.DrawOval(new SKRect(x, y, x + width, y + height), p); }
        internal void DrawEllipse(Pen pen, RectangleF box) { DrawEllipse(pen, box.X, box.Y, box.Width, box.Height); }
        internal void DrawEllipse(Pen pen, Rectangle box) { DrawEllipse(pen, box.X, box.Y, box.Width, box.Height); }
        internal void DrawLine(Pen pen, float x1, float y1, float x2, float y2) { using (SKPaint p = Stroke(pen)) Canvas.DrawLine(x1, y1, x2, y2, p); }
        internal void DrawLine(Pen pen, PointF a, PointF b) { DrawLine(pen, a.X, a.Y, b.X, b.Y); }
        internal void DrawLine(Pen pen, int x1, int y1, int x2, int y2) { DrawLine(pen, (float)x1, y1, x2, y2); }
        internal void DrawLines(Pen pen, PointF[] points)
        {
            if (points.Length < 2) return;
            using (SKPath path = new SKPath())
            using (SKPaint p = Stroke(pen))
            {
                path.MoveTo(points[0].X, points[0].Y);
                for (int i = 1; i < points.Length; i++) path.LineTo(points[i].X, points[i].Y);
                Canvas.DrawPath(path, p);
            }
        }
        internal void DrawArc(Pen pen, float x, float y, float width, float height, float start, float sweep)
        {
            using (SKPath path = new SKPath())
            using (SKPaint p = Stroke(pen))
            {
                path.AddArc(new SKRect(x, y, x + width, y + height), start, sweep);
                Canvas.DrawPath(path, p);
            }
        }
        internal void DrawArc(Pen pen, RectangleF box, float start, float sweep) { DrawArc(pen, box.X, box.Y, box.Width, box.Height, start, sweep); }
        internal void FillPolygon(Brush brush, PointF[] points) { using (GraphicsPath path = new GraphicsPath()) { path.AddPolygon(points); FillPath(brush, path); } }
        internal void FillPolygon(Brush brush, Point[] points) { using (GraphicsPath path = new GraphicsPath()) { path.AddPolygon(points); FillPath(brush, path); } }
        internal void DrawPolygon(Pen pen, PointF[] points) { using (GraphicsPath path = new GraphicsPath()) { path.AddPolygon(points); DrawPath(pen, path); } }

        private SKPaint ImagePaint(float alpha = 1, ImageAttributes attributes = null)
        {
            SKPaint paint = new SKPaint { IsAntialias = true, FilterQuality = InterpolationMode == InterpolationMode.NearestNeighbor ? SKFilterQuality.None : SKFilterQuality.High };
            if (alpha < 1) paint.Color = new SKColor(255, 255, 255, (byte)Math.Max(0, Math.Min(255, alpha * 255)));
            if (attributes != null && attributes.Filter != null) paint.ColorFilter = attributes.Filter;
            if (CompositingMode == CompositingMode.SourceCopy) paint.BlendMode = SKBlendMode.Src;
            return paint;
        }

        internal void DrawImage(Image image, RectangleF place) { if (image == null || image.Picture == null) return; using (SKPaint p = ImagePaint()) Canvas.DrawBitmap(image.Picture, Gfx.Sk(place), p); }
        internal void DrawImage(Image image, Rectangle place) { DrawImage(image, (RectangleF)place); }
        internal void DrawImage(Image image, float x, float y, float width, float height) { DrawImage(image, new RectangleF(x, y, width, height)); }
        internal void DrawImage(Image image, int x, int y, int width, int height) { DrawImage(image, new RectangleF(x, y, width, height)); }
        internal void DrawImage(Image image, float x, float y) { if (image != null) DrawImage(image, new RectangleF(x, y, image.Width, image.Height)); }
        internal void DrawImage(Image image, PointF at) { DrawImage(image, at.X, at.Y); }
        internal void DrawImageUnscaled(Image image, int x, int y) { DrawImage(image, (float)x, (float)y); }
        internal void DrawImage(Image image, RectangleF place, float alpha) { if (image == null || image.Picture == null) return; using (SKPaint p = ImagePaint(alpha)) Canvas.DrawBitmap(image.Picture, Gfx.Sk(place), p); }
        internal void DrawImage(Image image, Rectangle place, int sx, int sy, int sw, int sh, GraphicsUnit unit, ImageAttributes attributes = null)
        {
            if (image == null || image.Picture == null) return;
            using (SKPaint p = ImagePaint(1, attributes)) Canvas.DrawBitmap(image.Picture, new SKRect(sx, sy, sx + sw, sy + sh), Gfx.Sk(place), p);
        }
        internal void DrawImage(Image image, RectangleF place, RectangleF from, GraphicsUnit unit)
        {
            if (image == null || image.Picture == null) return;
            using (SKPaint p = ImagePaint()) Canvas.DrawBitmap(image.Picture, Gfx.Sk(from), Gfx.Sk(place), p);
        }
        internal void DrawImage(Image image, Rectangle place, float sx, float sy, float sw, float sh, GraphicsUnit unit, ImageAttributes attributes)
        {
            if (image == null || image.Picture == null) return;
            using (SKPaint p = ImagePaint(1, attributes)) Canvas.DrawBitmap(image.Picture, new SKRect(sx, sy, sx + sw, sy + sh), Gfx.Sk(place), p);
        }

        internal SizeF MeasureString(string text, Font font) { return MeasureString(text, font, 100000); }
        internal SizeF MeasureString(string text, Font font, int width)
        {
            using (SKPaint paint = Gfx.TextPaint(font))
            {
                List<string> lines = Gfx.Wrap(text ?? "", paint, width, false);
                float wide = 0;
                foreach (string line in lines) wide = Math.Max(wide, paint.MeasureText(line));
                return new SizeF(Math.Min(width, wide), lines.Count * paint.FontSpacing);
            }
        }
        internal SizeF MeasureString(string text, Font font, SizeF room, StringFormat format) { return MeasureString(text, font, (int)room.Width); }

        internal void DrawString(string text, Font font, Brush brush, float x, float y) { DrawString(text, font, brush, new RectangleF(x, y, 100000, 100000), new StringFormat(StringFormatFlags.NoWrap)); }
        internal void DrawString(string text, Font font, Brush brush, PointF at) { DrawString(text, font, brush, at.X, at.Y); }
        internal void DrawString(string text, Font font, Brush brush, float x, float y, StringFormat format)
        {
            StringFormat flat = new StringFormat(StringFormatFlags.NoWrap) { Alignment = format == null ? StringAlignment.Near : format.Alignment };
            float left = flat.Alignment == StringAlignment.Center ? x - 50000 : flat.Alignment == StringAlignment.Far ? x - 100000 : x;
            DrawString(text, font, brush, new RectangleF(left, y, 100000, 100000), flat);
        }
        internal void DrawString(string text, Font font, Brush brush, RectangleF box) { DrawString(text, font, brush, box, null); }
        internal void DrawString(string text, Font font, Brush brush, Rectangle box, StringFormat format) { DrawString(text, font, brush, (RectangleF)box, format); }
        internal void DrawString(string text, Font font, Brush brush, RectangleF box, StringFormat format)
        {
            if (string.IsNullOrEmpty(text) || font == null) return;
            using (SKPaint paint = Gfx.TextPaint(font))
            {
                brush.Apply(paint);
                bool wrap = format == null || (format.FormatFlags & StringFormatFlags.NoWrap) == 0;
                bool ellipsis = format != null && format.Trimming == StringTrimming.EllipsisCharacter;
                bool bounded = box.Width < 99999;
                List<string> lines = Gfx.Wrap(text, paint, bounded ? box.Width : 100000, !wrap);
                float spacing = paint.FontSpacing;
                if (box.Height < 99999)
                {
                    int fit = Math.Max(1, (int)Math.Floor((box.Height + 0.5f) / spacing));
                    if (lines.Count > fit)
                    {
                        lines = lines.GetRange(0, fit);
                        if (ellipsis) lines[fit - 1] = Gfx.Ellipsis(lines[fit - 1] + "…", paint, box.Width);
                    }
                }
                if (ellipsis && bounded) for (int i = 0; i < lines.Count; i++) lines[i] = Gfx.Ellipsis(lines[i], paint, box.Width);
                float tall = lines.Count * spacing;
                StringAlignment vertical = format == null ? StringAlignment.Near : format.LineAlignment;
                float top = vertical == StringAlignment.Center ? box.Y + (box.Height - tall) / 2 : vertical == StringAlignment.Far ? box.Bottom - tall : box.Y;
                SKFontMetrics metrics = paint.FontMetrics;
                StringAlignment across = format == null ? StringAlignment.Near : format.Alignment;
                for (int i = 0; i < lines.Count; i++)
                {
                    float wide = paint.MeasureText(lines[i]);
                    float left = across == StringAlignment.Center ? box.X + (box.Width - wide) / 2 : across == StringAlignment.Far ? box.Right - wide : box.X;
                    Canvas.DrawText(lines[i], left, top + i * spacing - metrics.Ascent, paint);
                }
            }
        }

        public void Dispose() { if (owned != null) { owned.Flush(); owned.Dispose(); } }
    }

    internal static class Gfx
    {
        internal static SKColor Sk(Color color) { return new SKColor(color.R, color.G, color.B, color.A); }
        internal static SKRect Sk(RectangleF box) { return new SKRect(box.Left, box.Top, box.Right, box.Bottom); }

        internal static SKPaint TextPaint(Font font)
        {
            return new SKPaint { Typeface = font.Face, TextSize = font.Size, IsAntialias = true, SubpixelText = true, Color = SKColors.White };
        }

        internal static string Ellipsis(string line, SKPaint paint, float width)
        {
            if (paint.MeasureText(line) <= width) return line;
            string body = line.TrimEnd('…');
            while (body.Length > 0 && paint.MeasureText(body + "…") > width) body = body.Substring(0, body.Length - 1);
            return body + "…";
        }

        internal static List<string> Wrap(string text, SKPaint paint, float width, bool noWrap)
        {
            List<string> lines = new List<string>();
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                if (noWrap || width >= 99999 || paint.MeasureText(raw) <= width) { lines.Add(raw); continue; }
                string current = "";
                foreach (string word in raw.Split(' '))
                {
                    string tried = current.Length == 0 ? word : current + " " + word;
                    if (paint.MeasureText(tried) <= width) { current = tried; continue; }
                    if (current.Length > 0) lines.Add(current);
                    current = word;
                    while (current.Length > 1 && paint.MeasureText(current) > width)
                    {
                        int cut = current.Length - 1;
                        while (cut > 1 && paint.MeasureText(current.Substring(0, cut)) > width) cut--;
                        lines.Add(current.Substring(0, cut));
                        current = current.Substring(cut);
                    }
                }
                lines.Add(current);
            }
            return lines;
        }
    }
}
