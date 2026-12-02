using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CapriDesktop
{
    internal static class TalkGlass
    {
        internal static void Body(Graphics g, GraphicsPath shape, RectangleF box, float s, float cut)
        {
            using (Pen glow = new Pen(Color.FromArgb(38, GlassLook.Red), 7 * s)) g.DrawPath(glow, shape);
            using (LinearGradientBrush fade = new LinearGradientBrush(new RectangleF(box.Left, box.Top - 1, box.Width, box.Height + 2), Color.FromArgb(244, 34, 14, 20), Color.FromArgb(246, 22, 10, 14), LinearGradientMode.Vertical))
                g.FillPath(fade, shape);
            GlassLook.Stripes(g, shape, Color.FromArgb(20, GlassLook.Red), 2 * s, 7 * s);
            using (Pen rim = new Pen(Color.FromArgb(225, GlassLook.Edge), Math.Max(1, 1.5f * s))) g.DrawPath(rim, shape);
            using (Pen hot = new Pen(GlassLook.Red, 2.5f * s))
            {
                float inset = 1.2f * s;
                g.DrawLines(hot, new[] { new PointF(box.Left + inset, box.Top + cut + 18 * s), new PointF(box.Left + inset, box.Top + cut), new PointF(box.Left + cut, box.Top + inset), new PointF(box.Left + cut + 30 * s, box.Top + inset) });
            }
        }

        internal static Bitmap Faded(Bitmap image, int alpha)
        {
            Bitmap faded = new Bitmap(image.Width, image.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(faded))
            using (System.Drawing.Imaging.ImageAttributes tint = new System.Drawing.Imaging.ImageAttributes())
            {
                tint.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix(new[]
                {
                    new float[] { 1, 0, 0, 0, 0 },
                    new float[] { 0, 1, 0, 0, 0 },
                    new float[] { 0, 0, 1, 0, 0 },
                    new float[] { 0, 0, 0, alpha / 255f, 0 },
                    new float[] { 0, 0, 0, 0, 1 }
                }));
                g.DrawImage(image, new Rectangle(0, 0, image.Width, image.Height), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, tint);
            }
            image.Dispose();
            return faded;
        }
    }
}
