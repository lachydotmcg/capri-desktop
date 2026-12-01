using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace CapriDesktop
{
    // The pictures of her outside her body: her face on the takeover badge, her call tiles and her HUD, her Holocall, her
    // sitting art in Mainframe and on her computer. While a companion pack is worn none of hers show: each place gets the
    // pack's own matching picture, or nothing when the pack has none. With her on, each gets what it always had.
    internal static class CompanionArt
    {
        internal static bool Hers { get { return !CompanionPack.On; } }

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
                    Rectangle box = CompanionBody.AlphaBox(CompanionBody.Pixels(strip), strip.Width, strip.Height, new Rectangle(0, 0, cell, strip.Height));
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
    }
}
