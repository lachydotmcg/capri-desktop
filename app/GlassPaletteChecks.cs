using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace CapriDesktop
{
    // Issue #532's checks: a code mod rewrites Neon's Night City palette the way mods/MODDING.md shows, by reflection, and
    // the open glass Mainframe repaints from it without reopening, keeps its words readable, and comes back exactly as
    // shipped. Capri.RunSmokeSections > SmokeGlassPalette.
    internal sealed partial class MainframeGlass
    {
        internal static void SmokeGlassPalette(List<string> checks, Mainframe old, string output)
        {
            bool force = ForceOff, legacy = Legacy, oldShown = old.Visible;
            FormWindowState oldState = old.WindowState;
            Func<MainframeGlass, GlassPage> first = FirstRun;
            int lookWas = Neon.Shade;
            Color[] night = NightCityByReflection();
            ForceOff = false;
            Legacy = false;
            FirstRun = null;
            try
            {
                if (!On)
                {
                    checks.Add("LIMIT glass palette: the new Mainframe can't start here (" + (GlassGpu.Problem ?? "no reason given") + ")");
                    return;
                }
                Directory.CreateDirectory(output);
                UseLookByReflection(0);
                night[0] = Color.FromArgb(4, 4, 8);
                UseLookByReflection(0);
                if (GlassLook.Painted || GlassLook.Key != 0) throw new Exception("Changing a slot the glass doesn't follow repainted it.");
                night[0] = Neon.NightCityShipped[0];
                night[12] = Color.FromArgb(190, 120, 255);
                UseLookByReflection(0);
                if (GlassLook.Map(GlassUi.Cyan).ToArgb() == GlassUi.Cyan.ToArgb()) throw new Exception("Changing Cyan didn't move the glass's cyan.");
                foreach (Color untouched in new[] { GlassUi.Panel, GlassUi.Ink, GlassUi.ButtonRim, GlassUi.CardRim, GlassUi.Dim, GlassUi.Gold, GlassLook.Border, GlassLook.Faint, GlassLook.Base })
                    if (GlassLook.Map(untouched).ToArgb() != untouched.ToArgb()) throw new Exception("Changing only Cyan moved " + untouched + " to " + GlassLook.Map(untouched) + ".");
                night[12] = Neon.NightCityShipped[12];
                UseLookByReflection(0);
                checks.Add("PASS glass palette: changing one slot moves only that slot's glass colours, and a slot the glass doesn't follow changes nothing");
                if (!Neon.NightCityAsShipped || GlassLook.Painted || GlassLook.Key != 0) throw new Exception("Night City's palette didn't start as shipped.");
                foreach (Color shipped in new[] { GlassUi.Panel, GlassUi.Ink, GlassUi.ButtonRim, GlassUi.Gold, GlassUi.Cyan, GlassLook.Base, GlassLook.Frost })
                    if (GlassLook.Map(shipped).ToArgb() != shipped.ToArgb()) throw new Exception("Night City as shipped changed " + shipped + " to " + GlassLook.Map(shipped) + ".");
                string stockPng = Path.Combine(output, "glass-palette-stock.png");
                CheckColours(0, stockPng);
                checks.Add("PASS glass palette: Night City as shipped draws every glass colour unchanged, and its panel is main's");

                if (!Dock(old)) throw new Exception("The new Mainframe did not take its taskbar spot.");
                SmokePump(300);
                old.Restore();
                SmokePump(600);
                MainframeGlass w = instance;
                if (w == null || !w.Visible) throw new Exception("The new Mainframe did not show.");
                w.Go(Settings);
                SmokePump(800);
                string before = Path.Combine(output, "glass-palette-before.png");
                GlassGpu.Shot(new GlassLiveScene(w), GlassClock.Now, 1, before);
                int redBefore = Count(before, IsRed);

                night[1] = Color.FromArgb(12, 46, 30);
                night[11] = Color.FromArgb(70, 220, 120);
                night[12] = Color.FromArgb(190, 120, 255);
                UseLookByReflection(0);
                SmokePump(400);
                if (instance != w || !w.Visible) throw new Exception("Changing the palette reopened the glass Mainframe.");
                if (!GlassLook.Painted) throw new Exception("The glass didn't see the rewritten palette.");
                string after = Path.Combine(output, "glass-palette-green.png");
                GlassGpu.Shot(new GlassLiveScene(w), GlassClock.Now, 1, after);
                int redAfter = Count(after, IsRed), green = Count(after, IsGreen), purple = Count(after, IsPurple);
                if (redBefore < 2000 || redAfter * 50 > redBefore) throw new Exception("The glass kept its reds: " + redBefore + " red pixels before, " + redAfter + " after.");
                if (green < redBefore / 2) throw new Exception("Only " + green + " green pixels came out of " + redBefore + " red ones.");
                if (purple == 0) throw new Exception("No purple reached the glass from the Cyan slot.");
                foreach (Color shipped in new[] { GlassUi.Panel, GlassUi.ButtonRim, GlassUi.CardRim, GlassUi.Red, GlassLook.Frost, GlassCallMenu.Background })
                {
                    Color painted = GlassLook.Map(shipped);
                    if (painted.GetSaturation() > .1f && (painted.GetHue() < 90 || painted.GetHue() > 170)) throw new Exception(shipped + " came out " + painted + ", not green.");
                }
                if (GlassLook.Map(GlassUi.Gold).ToArgb() != GlassUi.Gold.ToArgb()) throw new Exception("Gold moved although Amber was left as shipped.");
                using (GlassLook.Exact())
                    if (GlassLook.Map(GlassUi.Panel).ToArgb() != GlassUi.Panel.ToArgb()) throw new Exception("Her own picked colours were repainted.");
                checks.Add("PASS glass palette: a code mod's green and purple Night City repaints the open glass Mainframe's tiles, outlines, buttons, tab boxes, badge rims and her menu at once, with no red left (" + redBefore + " red pixels to " + redAfter + ", glass-palette-green.png)");

                string faint = GlassLook.PaletteUnreadable();
                if (faint != null) throw new Exception("A green palette left " + faint + ".");
                night[1] = Color.FromArgb(150, 140, 150);
                night[11] = Color.FromArgb(160, 150, 156);
                night[12] = Color.FromArgb(170, 170, 170);
                night[21] = Color.FromArgb(160, 160, 150);
                UseLookByReflection(0);
                faint = GlassLook.PaletteUnreadable();
                if (faint != null) throw new Exception("A grey-on-grey palette left " + faint + ".");
                string bad = Path.Combine(output, "glass-palette-bad.png");
                GlassGpu.Shot(new GlassLiveScene(w), GlassClock.Now, 1, bad);
                double drawn = DrawnContrast(bad, new Rectangle(82, 932, 400, 30));
                if (drawn < 4.5) throw new Exception("The help box's words were drawn at " + drawn.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ":1 on a grey-on-grey palette.");
                checks.Add("PASS glass palette: a palette that puts her words on their own colour still reads at 4.5:1 on every Settings tile");

                for (int look = 1; look <= 3; look++)
                {
                    string grey = GlassLook.Unreadable(look);
                    if (grey != null) throw new Exception(Neon.LookNames[look] + " stopped reading with a rewritten Night City: " + grey + ".");
                }
                checks.Add("PASS glass palette: Black, White and Grey keep their readable greys while Night City is rewritten");

                for (int i = 0; i < night.Length; i++) night[i] = Neon.NightCityShipped[i];
                UseLookByReflection(0);
                if (GlassLook.Painted || GlassLook.Key != 0) throw new Exception("Putting the palette back left the glass painted.");
                string back = Path.Combine(output, "glass-palette-back.png");
                CheckColours(0, back);
                if (!SamePixels(stockPng, back)) throw new Exception("Putting the palette back didn't draw Night City exactly as before.");
                checks.Add("PASS glass palette: putting Night City's palette back draws the glass pixel for pixel as shipped");
            }
            finally
            {
                for (int i = 0; i < night.Length && i < Neon.NightCityShipped.Length; i++) night[i] = Neon.NightCityShipped[i];
                Neon.UseLook(lookWas);
                ForceOff = force;
                Legacy = legacy;
                FirstRun = first;
                if (instance != null && !instance.IsDisposed) instance.HideNow();
                if (!oldShown) { if (old.Visible) old.Hide(); }
                else
                {
                    if (!old.Visible) old.Show();
                    if (old.WindowState != oldState) old.WindowState = oldState;
                }
            }
        }

        private static Color[] NightCityByReflection()
        {
            FieldInfo looks = typeof(Neon).GetField("Looks", BindingFlags.NonPublic | BindingFlags.Static);
            return ((Color[][])looks.GetValue(null))[0];
        }

        private static void UseLookByReflection(int look)
        {
            typeof(Neon).GetMethod("UseLook", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { look });
        }

        private static bool IsRed(Color pixel) { return pixel.A > 128 && pixel.GetSaturation() > .3f && pixel.GetBrightness() > .15f && (pixel.GetHue() >= 330 || pixel.GetHue() <= 20); }

        private static bool IsGreen(Color pixel) { return pixel.A > 128 && pixel.GetSaturation() > .2f && pixel.GetHue() >= 90 && pixel.GetHue() <= 170; }

        private static bool IsPurple(Color pixel) { return pixel.A > 128 && pixel.GetSaturation() > .3f && pixel.GetHue() >= 250 && pixel.GetHue() <= 300; }

        private static int Count(string png, Func<Color, bool> wanted)
        {
            int found = 0;
            using (Bitmap picture = new Bitmap(png))
                for (int y = 0; y < picture.Height; y += 2)
                    for (int x = 0; x < picture.Width; x += 2)
                        if (wanted(picture.GetPixel(x, y))) found++;
            return found;
        }

        // The help box's words against their card, as drawn: the brightest and darkest pixels in that strip.
        private static double DrawnContrast(string png, Rectangle strip)
        {
            Color lightest = Color.Black, darkest = Color.White;
            using (Bitmap picture = new Bitmap(png))
                for (int y = strip.Top; y < strip.Bottom; y++)
                    for (int x = strip.Left; x < strip.Right; x++)
                    {
                        Color pixel = picture.GetPixel(x, y);
                        if (GlassLook.Ratio(pixel, Color.Black) > GlassLook.Ratio(lightest, Color.Black)) lightest = pixel;
                        if (GlassLook.Ratio(pixel, Color.Black) < GlassLook.Ratio(darkest, Color.Black)) darkest = pixel;
                    }
            return GlassLook.Ratio(lightest, darkest);
        }

        private static bool SamePixels(string first, string second)
        {
            using (Bitmap a = new Bitmap(first))
            using (Bitmap b = new Bitmap(second))
            {
                if (a.Size != b.Size) return false;
                for (int y = 0; y < a.Height; y++)
                    for (int x = 0; x < a.Width; x++)
                        if (a.GetPixel(x, y).ToArgb() != b.GetPixel(x, y).ToArgb()) return false;
            }
            return true;
        }
    }
}
