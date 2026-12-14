using System;
using System.Drawing;
using System.Threading;
#if CROSS
using CapriDesktop.Gdi;
#else
using System.Windows.Forms;
#endif

namespace CapriDesktop
{
    internal static class LocalVision
    {
        internal const string WindowText = "inspect my screen locally", ImageText = "inspect an image locally";

        internal static int Request(string text)
        {
            string line = (text ?? "").Trim().TrimEnd('.', '!', '?').TrimEnd();
            if (line.Equals(WindowText, StringComparison.OrdinalIgnoreCase)) return 1;
            return line.Equals(ImageText, StringComparison.OrdinalIgnoreCase) ? 2 : 0;
        }

        internal static Bitmap One(Func<bool> allowed, Func<Bitmap> get)
        {
            if (!allowed()) return null;
            using (Bitmap seen = get())
            {
                if (seen == null || !allowed()) return null;
                Bitmap small = PlacerEyes.Sample(seen);
                if (allowed()) return small;
                small.Dispose();
                return null;
            }
        }
    }

#if !CROSS
    internal sealed partial class Companion
    {
        private IntPtr typedWindow;

        private bool LocalVisionTyped(string words)
        {
            int request = LocalVision.Request(words);
            if (request == 0) return false;
            IntPtr window = typedWindow;
            int watch = Volatile.Read(ref watchTicket);
            typer.Hide();
            Post(delegate
            {
                if (quitting) return;
                if (request == 1) InspectWindow(window, watch);
                else OpenLocalVision();
            });
            return true;
        }

        internal void OpenLocalVision()
        {
            if (Brain.Off) { LocalVisionNote("Image inspection is paused while No AI is on."); return; }
            ShowLocalVision(null, null);
        }

        private bool WindowInspectionAllowed(int watch)
        {
            return watch == Volatile.Read(ref watchTicket) && Watching && !preferences.Lite && !Brain.Off && !quitting && !screenOff;
        }

        private void InspectWindow(IntPtr window, int watch)
        {
            if (!WindowInspectionAllowed(watch))
            {
                LocalVisionNote(Brain.Off ? "Screen inspection is paused while No AI is on." : preferences.Lite ? "Screen inspection is paused in Lite mode." : "Turn on Watch my screen in Mainframe to inspect a window once.");
                return;
            }
            if (window == IntPtr.Zero || Control.FromHandle(window) != null || Native.GetForegroundWindow() != window)
            {
                LocalVisionNote("Focus the app you want to inspect before opening Capri's type box.");
                return;
            }
            Sight sight = Computer.Glimpse();
            if (sight == null || sight.Window != window || string.IsNullOrWhiteSpace(sight.Program) || PersonalSettings.Skipped(sight.Program, sight.Title) || !ClearWindowFocus())
            {
                LocalVisionNote("Capri couldn't inspect this window with your current privacy settings.");
                return;
            }
            Rectangle bounds = Native.WindowBounds(window);
            Rectangle region = Rectangle.Intersect(CaptureArea(window), bounds);
            if (region.Width < 2 || region.Height < 2 || (long)region.Width * region.Height > 24000000)
            {
                LocalVisionNote("Capri couldn't get a bounded picture of this window.");
                return;
            }
            Bitmap picture;
            try
            {
                picture = LocalVision.One(delegate
                {
                    if (!WindowInspectionAllowed(watch) || Native.GetForegroundWindow() != window || Native.WindowBounds(window) != bounds) return false;
                    Sight current = Computer.Glimpse();
                    return current != null && current.Window == window && current.Program == sight.Program && current.Title == sight.Title && !PersonalSettings.Skipped(current.Program, current.Title);
                }, delegate { return CaptureScreen(region); });
            }
            catch (Exception) { LocalVisionNote("Capri couldn't capture this window."); return; }
            if (picture == null) { LocalVisionNote("The window changed or couldn't be read."); return; }
            ShowLocalVision(picture, delegate { return WindowInspectionAllowed(watch) && !PersonalSettings.Skipped(sight.Program, sight.Title); });
        }

        private static bool ClearWindowFocus()
        {
            bool clear = false;
            Thread probe = new Thread(delegate()
            {
                try { clear = !Computer.SecretFocus(); }
                catch (Exception) { }
            });
            probe.IsBackground = true;
            probe.Start();
            return probe.Join(650) && clear;
        }

        private void ShowLocalVision(Bitmap picture, Func<bool> stillAllowed)
        {
            string draft;
            using (BlockVisionWindow window = new BlockVisionWindow(true, picture, stillAllowed))
            {
                if (Icon != null) window.Icon = Icon;
                window.ShowDialog(this);
                draft = window.DraftRequested;
            }
            if (string.IsNullOrEmpty(draft) || quitting || Brain.Off || stillAllowed != null && !stillAllowed()) return;
            string old = typer.Draft.TrimEnd();
            typer.Draft = old.Length == 0 ? draft : old + " " + draft;
            followUp.Drop();
            StopExplore();
            ShowTyper(false);
        }

        private void LocalVisionNote(string text) { Notice.Tell(this, text, "Local vision", false); }
    }
#endif
}
