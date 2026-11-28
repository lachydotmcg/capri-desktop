using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

namespace CapriDesktop
{
    // The pictures of her outside her body: her face on the takeover badge, her call tiles and her HUD, her Holocall, her
    // sitting art in Mainframe and on her computer. While a companion pack is worn none of hers show: each place gets the
    // pack's own matching picture, or nothing when the pack has none. With her on, each gets what it always had.
    internal static class CompanionArt
    {
        internal static bool Hers { get { return !CompanionPack.On; } }

        // One of her pictures from the app, or null while a companion is worn.
        internal static Stream Own(string resource)
        {
            return Hers ? Assembly.GetExecutingAssembly().GetManifestResourceStream(resource) : null;
        }

        // A picture in the worn pack, or null when there's no pack on or it has no such file.
        internal static Bitmap Pack(string file)
        {
            CompanionInfo pack = CompanionPack.Active;
            if (pack == null || pack.Folder == null) return null;
            return Companion.SkinPicture(Path.Combine(pack.Folder, file), "companion " + file);
        }

        // Her face.png as her skin has it, or the pack's.
        internal static Bitmap Face() { return Hers ? Companion.LoadArt("Capri.Sprite.face.png") : Pack("face.png"); }

        // One of her body strips for a mod that asks for it: hers as she's dressed, or only the pack's own while one is worn.
        internal static Bitmap Sprite(string name)
        {
            if (Hers) return Companion.LoadArt(name);
            CompanionInfo pack = CompanionPack.Active;
            string file = name.StartsWith("Capri.Sprite.", StringComparison.Ordinal) ? name.Substring("Capri.Sprite.".Length) : null;
            if (pack == null || !pack.Art || file == null || !File.Exists(Path.Combine(pack.Folder, file))) return null;
            return Companion.LoadArt(name);
        }

        // The pack's first frame sitting (or standing, without a perch strip), in a clear square with its feet at the bottom, for
        // the places that show her whole. Null when the pack has neither.
        internal static Bitmap Sitting(int side)
        {
            foreach (string title in new[] { "perch", "idle" })
            {
                int count = Mods.OwnFramesOf(title);
                if (count <= 0) continue;
                Size own = Companion.ArtSize("Capri.Sprite." + title + ".png");
                using (Bitmap strip = Pack(title + ".png"))
                {
                    if (strip == null) continue;
                    int cell = Math.Min(strip.Width, own.Width / count);
                    Rectangle box = Opaque(strip, new Rectangle(0, 0, cell, strip.Height));
                    if (box.Width <= 0) continue;
                    Bitmap square = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
                    float fit = Math.Min(side / (float)box.Width, side / (float)box.Height);
                    float wide = box.Width * fit, tall = box.Height * fit;
                    using (Graphics g = Graphics.FromImage(square))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(strip, new RectangleF((side - wide) / 2, side - tall, wide, tall), box, GraphicsUnit.Pixel);
                    }
                    return square;
                }
            }
            return null;
        }

        private static Rectangle Opaque(Bitmap art, Rectangle within)
        {
            int left = within.Right, top = within.Bottom, right = within.Left - 1, bottom = within.Top - 1;
            BitmapData data = art.LockBits(within, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int[] row = new int[within.Width];
                for (int y = 0; y < within.Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), row, 0, row.Length);
                    for (int x = 0; x < row.Length; x++)
                    {
                        if (((row[x] >> 24) & 255) <= 16) continue;
                        left = Math.Min(left, within.Left + x);
                        right = Math.Max(right, within.Left + x);
                        top = Math.Min(top, within.Top + y);
                        bottom = Math.Max(bottom, within.Top + y);
                    }
                }
            }
            finally { art.UnlockBits(data); }
            return right < left ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
        }
    }
}
