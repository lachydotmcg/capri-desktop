using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;
using Avalonia.Controls;
using Avalonia.Platform;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private MainframeGlass glassScene;
        private GlassHostWindow glassWindow;

        internal MainframeGlass Glass { get { return glassScene; } }
        private static readonly string[] GlassPages = { "home", "calls", "mods", "settings" };
        private static readonly string[] GlassSheets = { "resources", "spend", "security", "layers", "remote", "memory", "vault", "uninstall", "server", "thinking" };

        internal void OpenGlassFirst()
        {
            if (Program.Smoke != null) { OpenMainframe(); return; }
            try { OpenGlass(null); }
            catch (Exception error) { Brain.Log("glass", -1, error.GetType().Name + ": " + error.Message); OpenMainframe(); }
        }

        internal bool GlassPage(string page)
        {
            if (Program.Smoke != null) return false;
            string name = (page ?? "").Trim().ToLowerInvariant();
            if (name == "" || name == "main") name = "home";
            if (name == "plugins") name = "mods";
            if (name == "personality" || name == "memories") name = "brain";
            try
            {
                if (name == "points" || Array.IndexOf(GlassPages, name) >= 0) { OpenGlass(name); return true; }
                if (Array.IndexOf(GlassSheets, name) >= 0) { OpenGlass("home"); glassScene.OpenSheet(name); return true; }
                OpenGlass("settings");
                GlassSettings settings = glassScene.Tabs[MainframeGlass.Settings] as GlassSettings;
                if (settings != null) settings.OpenSection(name);
                glassScene.Redraw();
                return true;
            }
            catch (Exception error)
            {
                Brain.Log("glass", -1, error.GetType().Name + ": " + error.Message);
                return false;
            }
        }

        internal Window GlassFrame(string page) { return GlassPage(page) ? glassWindow : null; }

        internal static void WireGlassHome()
        {
            if (GlassHome.SettingsAt != null) return;
            GlassHome.SettingsAt = delegate(MainframeGlass window, string section)
            {
                window.Go(MainframeGlass.Settings);
                GlassSettings settings = window.Tabs[MainframeGlass.Settings] as GlassSettings;
                if (settings != null) settings.OpenSection(section);
            };
        }

        internal void GlassHomeChecks(List<string> checks)
        {
            WireGlassHome();
            MainframeGlass window = new MainframeGlass(this, "0.0.0V");
            GlassHome.GoSettings(window, "clips");
            GlassSettings settings = window.Tabs[MainframeGlass.Settings] as GlassSettings;
            if (window.Tab != MainframeGlass.Settings || settings == null || settings.OpenId != "clips") throw new Exception("A Home tool didn't open its own settings page.");
            checks.Add("PASS her Home tools open their own settings page on Mac and Linux, like CLIPS opening CLIPS");
        }

        internal void OpenGlass(string page)
        {
            WireGlassHome();
            if (glassScene == null)
            {
                Version v = typeof(Pet).Assembly.GetName().Version;
                glassScene = new MainframeGlass(this, v.Major + "." + v.Minor + "." + Math.Max(0, v.Build) + "V");
            }
            if (glassWindow == null) glassWindow = new GlassHostWindow(glassScene, GlassZoom());
            bool hidden = !glassWindow.IsVisible;
            if (hidden) glassScene.Boot();
            int tab = Array.IndexOf(GlassPages, page);
            if (page == "points") glassScene.ShowPoints();
            else if (tab >= 0) { glassScene.Back(); glassScene.Go(tab); }
            glassWindow.Show();
            if (glassWindow.WindowState == WindowState.Minimized) glassWindow.WindowState = WindowState.Normal;
            glassWindow.Activate();
            glassScene.Redraw();
        }

        internal void GlassChecks(List<string> checks)
        {
            Version v = typeof(Pet).Assembly.GetName().Version;
            MainframeGlass scene = new MainframeGlass(this, v.Major + "." + v.Minor + "." + Math.Max(0, v.Build) + "V");
            for (int tab = 0; tab < GlassPages.Length; tab++)
            {
                scene.Back();
                scene.Go(tab);
                if (Lit(scene, MainframeGlass.WindowWidth, MainframeGlass.WindowHeight) < 1500) throw new Exception("The Glass " + GlassPages[tab].ToUpperInvariant() + " page drew almost nothing.");
            }
            scene.ShowPoints();
            for (int tab = 0; tab < 5; tab++)
            {
                scene.PointsTab(tab);
                if (Lit(scene, MainframeGlass.WindowWidth, MainframeGlass.WindowHeight) < 1500) throw new Exception("Glass POINTS tab " + tab + " drew almost nothing.");
            }
            GlassPadView pad = new GlassPadView(PointsShop.Sample(true), CapriCare.Sample()) { Sound = null };
            if (Lit(pad, GlassPadView.Wide, GlassPadView.High) < 1500) throw new Exception("The Neoni Pad drew almost nothing.");
            checks.Add("PASS the Glass Mainframe draws HOME, CALLS, MODS, SETTINGS, every POINTS tab and the Neoni Pad on Mac and Linux");
        }

        private static int Lit(IGlassScene scene, float wide, float high)
        {
            SKImageInfo info = new SKImageInfo((int)wide, (int)high, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (SKSurface surface = SKSurface.Create(info))
            {
                double now = GlassClock.Now;
                foreach (double at in new[] { now, now + 5000 })
                {
                    surface.Canvas.Clear(SKColors.Transparent);
                    using (GlassSkia g = new GlassSkia(surface.Canvas, wide, high, 1, 1))
                        scene.Draw(g, at);
                }
                using (SKBitmap shot = new SKBitmap(info))
                {
                    if (!surface.ReadPixels(info, shot.GetPixels(), info.RowBytes, 0, 0)) return 0;
                    int lit = 0;
                    for (int y = 0; y < shot.Height; y += 2)
                        for (int x = 0; x < shot.Width; x += 2)
                        {
                            SKColor c = shot.GetPixel(x, y);
                            if (c.Alpha > 0 && Math.Max(c.Red, Math.Max(c.Green, c.Blue)) > 140) lit++;
                        }
                    return lit;
                }
            }
        }

        private double GlassZoom()
        {
            Screen screen = Screens == null ? null : Screens.ScreenFromWindow(this) ?? Screens.Primary;
            if (screen == null) return 1;
            double tall = screen.WorkingArea.Height / screen.Scaling;
            return Math.Max(.6, Math.Min(1, (tall - 32) / MainframeGlass.WindowHeight));
        }
    }
}
