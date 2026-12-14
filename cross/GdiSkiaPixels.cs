using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace CapriDesktop.Gdi
{
    internal enum ImageLockMode { ReadOnly = 1, WriteOnly = 2, ReadWrite = 3 }
    internal enum CompositingMode { SourceOver, SourceCopy }
    internal enum WrapMode { Tile, TileFlipX, TileFlipY, TileFlipXY, Clamp }
    internal enum MatrixOrder { Prepend, Append }

    internal sealed class ImageFormat
    {
        internal static readonly ImageFormat Png = new ImageFormat(SKEncodedImageFormat.Png), Jpeg = new ImageFormat(SKEncodedImageFormat.Jpeg);
        internal readonly SKEncodedImageFormat Kind;
        private ImageFormat(SKEncodedImageFormat kind) { Kind = kind; }
    }

    internal sealed class BitmapData
    {
        internal IntPtr Scan0;
        internal int Stride, Width, Height;
        internal Rectangle Area;
        internal ImageLockMode Mode;
    }

    internal sealed class Matrix : IDisposable
    {
        internal SKMatrix Value = SKMatrix.Identity;

        private void Add(SKMatrix step, MatrixOrder order) { Value = order == MatrixOrder.Append ? Value.PostConcat(step) : Value.PreConcat(step); }
        internal void Translate(float x, float y, MatrixOrder order = MatrixOrder.Prepend) { Add(SKMatrix.CreateTranslation(x, y), order); }
        internal void Scale(float x, float y, MatrixOrder order = MatrixOrder.Prepend) { Add(SKMatrix.CreateScale(x, y), order); }
        internal void Rotate(float degrees, MatrixOrder order = MatrixOrder.Prepend) { Add(SKMatrix.CreateRotationDegrees(degrees), order); }
        internal void RotateAt(float degrees, PointF at, MatrixOrder order = MatrixOrder.Prepend) { Add(SKMatrix.CreateRotationDegrees(degrees, at.X, at.Y), order); }
        public void Dispose() { }
    }

    internal partial class Image
    {
        internal void Save(Stream stream, ImageFormat format)
        {
            using (SKImage image = SKImage.FromBitmap(Picture))
            using (SKData data = image.Encode(format.Kind, 100))
                data.SaveTo(stream);
        }
    }

    internal sealed partial class Bitmap
    {
        private void Normal()
        {
            if (Picture.ColorType == SKColorType.Bgra8888 && Picture.AlphaType == SKAlphaType.Premul) return;
            SKBitmap normal = new SKBitmap(Picture.Width, Picture.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (SKCanvas canvas = new SKCanvas(normal))
            using (SKPaint copy = new SKPaint { BlendMode = SKBlendMode.Src })
            {
                canvas.Clear(SKColors.Transparent);
                canvas.DrawBitmap(Picture, 0, 0, copy);
            }
            Picture.Dispose();
            Picture = normal;
        }

        internal BitmapData LockBits(Rectangle area, ImageLockMode mode, PixelFormat format)
        {
            Normal();
            BitmapData data = new BitmapData { Area = area, Mode = mode, Width = area.Width, Height = area.Height, Stride = area.Width * 4 };
            data.Scan0 = Marshal.AllocHGlobal(Math.Max(4, area.Width * area.Height * 4));
            if (mode == ImageLockMode.WriteOnly) return data;
            int[] row = new int[Picture.Width];
            IntPtr pixels = Picture.GetPixels();
            int bytes = Picture.RowBytes;
            int[] cut = new int[area.Width];
            for (int y = 0; y < area.Height; y++)
            {
                Marshal.Copy(new IntPtr(pixels.ToInt64() + (long)(area.Y + y) * bytes), row, 0, Picture.Width);
                for (int x = 0; x < area.Width; x++) cut[x] = Straight(row[area.X + x]);
                Marshal.Copy(cut, 0, new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), area.Width);
            }
            return data;
        }

        internal void UnlockBits(BitmapData data)
        {
            try
            {
                if (data.Mode == ImageLockMode.ReadOnly) return;
                IntPtr pixels = Picture.GetPixels();
                int bytes = Picture.RowBytes;
                int[] cut = new int[data.Width];
                for (int y = 0; y < data.Height; y++)
                {
                    Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), cut, 0, data.Width);
                    for (int x = 0; x < data.Width; x++) cut[x] = Multiplied(cut[x]);
                    Marshal.Copy(cut, 0, new IntPtr(pixels.ToInt64() + (long)(data.Area.Y + y) * bytes + data.Area.X * 4L), data.Width);
                }
                Picture.NotifyPixelsChanged();
            }
            finally { Marshal.FreeHGlobal(data.Scan0); }
        }

        private static int Straight(int pixel)
        {
            int a = (pixel >> 24) & 255;
            if (a == 255 || a == 0) return a == 0 ? 0 : pixel;
            int r = Math.Min(255, ((pixel >> 16) & 255) * 255 / a), g = Math.Min(255, ((pixel >> 8) & 255) * 255 / a), b = Math.Min(255, (pixel & 255) * 255 / a);
            return (a << 24) | (r << 16) | (g << 8) | b;
        }

        private static int Multiplied(int pixel)
        {
            int a = (pixel >> 24) & 255;
            if (a == 255) return pixel;
            int r = (((pixel >> 16) & 255) * a + 127) / 255, g = (((pixel >> 8) & 255) * a + 127) / 255, b = ((pixel & 255) * a + 127) / 255;
            return (a << 24) | (r << 16) | (g << 8) | b;
        }

        internal Bitmap Clone(Rectangle area, PixelFormat format)
        {
            Bitmap cut = new Bitmap(area.Width, area.Height, format);
            using (SKCanvas canvas = new SKCanvas(cut.Picture))
            using (SKPaint copy = new SKPaint { BlendMode = SKBlendMode.Src })
            {
                canvas.Clear(SKColors.Transparent);
                canvas.DrawBitmap(Picture, new SKRect(area.X, area.Y, area.Right, area.Bottom), new SKRect(0, 0, area.Width, area.Height), copy);
            }
            return cut;
        }

        internal void RotateFlip(RotateFlipType type)
        {
            if (type == RotateFlipType.RotateNoneFlipNone) return;
            bool turned = type == RotateFlipType.Rotate90FlipNone || type == RotateFlipType.Rotate270FlipNone;
            int wide = turned ? Picture.Height : Picture.Width, high = turned ? Picture.Width : Picture.Height;
            SKBitmap result = new SKBitmap(wide, high, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (SKCanvas canvas = new SKCanvas(result))
            using (SKPaint copy = new SKPaint { BlendMode = SKBlendMode.Src })
            {
                canvas.Clear(SKColors.Transparent);
                if (type == RotateFlipType.Rotate90FlipNone) { canvas.Translate(wide, 0); canvas.RotateDegrees(90); }
                else if (type == RotateFlipType.Rotate180FlipNone) { canvas.Translate(wide, high); canvas.RotateDegrees(180); }
                else if (type == RotateFlipType.Rotate270FlipNone) { canvas.Translate(0, high); canvas.RotateDegrees(270); }
                else { canvas.Translate(wide, 0); canvas.Scale(-1, 1); }
                canvas.DrawBitmap(Picture, 0, 0, copy);
            }
            Picture.Dispose();
            Picture = result;
        }
    }

    internal sealed partial class ImageAttributes
    {
        internal WrapMode Wrap;
        internal void SetWrapMode(WrapMode mode) { Wrap = mode; }
    }

    internal sealed partial class Graphics
    {
        internal CompositingMode CompositingMode;

        internal SizeF MeasureString(string text, Font font, PointF at, StringFormat format) { return MeasureString(text, font); }

        internal void FillPolygon(Brush brush, PointF[] points, FillMode mode) { FillPolygon(brush, points); }

        internal void DrawImage(Image image, PointF[] corners, RectangleF from, GraphicsUnit unit)
        {
            if (image == null || image.Picture == null || corners == null || corners.Length < 3 || from.Width <= 0 || from.Height <= 0) return;
            SKMatrix place = new SKMatrix
            {
                ScaleX = (corners[1].X - corners[0].X) / from.Width, SkewX = (corners[2].X - corners[0].X) / from.Height, TransX = corners[0].X,
                SkewY = (corners[1].Y - corners[0].Y) / from.Width, ScaleY = (corners[2].Y - corners[0].Y) / from.Height, TransY = corners[0].Y,
                Persp2 = 1
            };
            Canvas.Save();
            Canvas.Concat(ref place);
            using (SKPaint paint = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.High })
                Canvas.DrawBitmap(image.Picture, new SKRect(from.Left, from.Top, from.Right, from.Bottom), new SKRect(0, 0, from.Width, from.Height), paint);
            Canvas.Restore();
        }

        internal Matrix Transform
        {
            get { return new Matrix { Value = Canvas.TotalMatrix }; }
            set { Canvas.SetMatrix(value == null ? SKMatrix.Identity : value.Value); }
        }

        internal void ResetTransform() { Canvas.ResetMatrix(); }

        internal void DrawBezier(Pen pen, float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4) { DrawBezier(pen, new PointF(x1, y1), new PointF(x2, y2), new PointF(x3, y3), new PointF(x4, y4)); }

        internal void DrawBezier(Pen pen, PointF a, PointF b, PointF c, PointF d)
        {
            using (SKPath path = new SKPath())
            using (SKPaint paint = new SKPaint { IsAntialias = SmoothingMode != SmoothingMode.None })
            {
                pen.Apply(paint);
                path.MoveTo(a.X, a.Y);
                path.CubicTo(b.X, b.Y, c.X, c.Y, d.X, d.Y);
                Canvas.DrawPath(path, paint);
            }
        }
    }

    internal sealed partial class StringFormat
    {
        internal static StringFormat GenericTypographic { get { return new StringFormat(); } }
    }

    internal sealed partial class Font
    {
        internal float GetHeight() { return Height; }
    }
}
