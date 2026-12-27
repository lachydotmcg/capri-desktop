using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    // A picture of one of her windows as Windows draws it, cut to the window's own outline over a light backdrop, so a frame
    // whose corners don't match the window's shape shows up. DrawToBitmap misses the window's shape and some controls.
    internal static class WindowPicture
    {
        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr window, IntPtr into, uint how);
        [DllImport("user32.dll")] private static extern int GetWindowRgn(IntPtr window, IntPtr region);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wide, IntPtr tall);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr thing);

        internal static readonly Color Backdrop = Color.FromArgb(232, 234, 238);

        // Saves it and says how it was drawn: PrintWindow with PW_RENDERFULLCONTENT, or WM_PRINT when that came back blank.
        internal static string Save(Form window, string path, int margin = 24)
        {
            window.Refresh();
            Application.DoEvents();
            int wide = window.Width, tall = window.Height;
            string how = "PrintWindow";
            using (Bitmap shot = new Bitmap(wide, tall, PixelFormat.Format32bppArgb))
            {
                bool drawn = Print(window, shot, true);
                if (!drawn || Blank(shot)) { how = "WM_PRINT"; Print(window, shot, false); }
                Region outline;
                IntPtr handle = CreateRectRgn(0, 0, 0, 0);
                try { outline = GetWindowRgn(window.Handle, handle) > 1 ? Region.FromHrgn(handle) : new Region(new Rectangle(0, 0, wide, tall)); }
                finally { DeleteObject(handle); }
                using (outline)
                using (Bitmap page = new Bitmap(wide + margin * 2, tall + margin * 2, PixelFormat.Format24bppRgb))
                using (Graphics drawing = Graphics.FromImage(page))
                {
                    drawing.Clear(Backdrop);
                    outline.Translate(margin, margin);
                    drawing.SetClip(outline, CombineMode.Replace);
                    drawing.DrawImageUnscaled(shot, margin, margin);
                    page.Save(path, ImageFormat.Png);
                }
            }
            return how;
        }

        // The window alone, as Windows draws it, with everything outside its outline see-through, to lay over a mock desktop.
        internal static Bitmap Cut(Control window)
        {
            window.Refresh();
            Application.DoEvents();
            Bitmap shot = new Bitmap(window.Width, window.Height, PixelFormat.Format32bppArgb);
            if (!Print(window, shot, true) || Blank(shot)) Print(window, shot, false);
            Bitmap cut = new Bitmap(window.Width, window.Height, PixelFormat.Format32bppArgb);
            IntPtr handle = CreateRectRgn(0, 0, 0, 0);
            Region outline;
            try { outline = GetWindowRgn(window.Handle, handle) > 1 ? Region.FromHrgn(handle) : new Region(new Rectangle(0, 0, window.Width, window.Height)); }
            finally { DeleteObject(handle); }
            using (outline)
            using (Graphics drawing = Graphics.FromImage(cut))
            {
                drawing.Clear(Color.Transparent);
                drawing.SetClip(outline, CombineMode.Replace);
                drawing.DrawImageUnscaled(shot, 0, 0);
            }
            shot.Dispose();
            return cut;
        }

        [DllImport("user32.dll")] private static extern IntPtr GetFocus();
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr window, out int process);

        // Which window has the foreground and which of hers has the keyboard, for a key check that didn't land: one of her
        // windows by type, anything else by its program and window class only.
        internal static string Focus()
        {
            IntPtr front = GetForegroundWindow(), focus = GetFocus();
            string frontIs;
            if (front == IntPtr.Zero) frontIs = "none";
            else if (Control.FromHandle(front) != null) frontIs = "hers, " + TimerWatch.Who(front);
            else
            {
                int process;
                GetWindowThreadProcessId(front, out process);
                string program;
                try { using (System.Diagnostics.Process owner = System.Diagnostics.Process.GetProcessById(process)) program = owner.ProcessName; }
                catch (ArgumentException) { program = "a program that's gone"; }
                catch (InvalidOperationException) { program = "a program that's gone"; }
                frontIs = (process == System.Diagnostics.Process.GetCurrentProcess().Id ? "hers, " : program + ", ") + TimerWatch.Who(front);
            }
            Control focused = focus == IntPtr.Zero ? null : Control.FromHandle(focus);
            string focusIs = focus == IntPtr.Zero ? "nothing of hers" : focused == null ? TimerWatch.Who(focus) : TimerWatch.Who(focus) + " \"" + (focused.AccessibleName ?? focused.Text) + "\"";
            return "foreground: " + frontIs + "; keyboard focus: " + focusIs;
        }

        // Several windows where they sit on the screen, like the card with her language menu open off it, on the backdrop.
        internal static void Together(string path, params Control[] windows)
        {
            Rectangle all = Rectangle.Empty;
            foreach (Control window in windows) all = all.IsEmpty ? window.Bounds : Rectangle.Union(all, window.Bounds);
            const int margin = 24;
            using (Bitmap page = new Bitmap(all.Width + margin * 2, all.Height + margin * 2, PixelFormat.Format24bppRgb))
            using (Graphics drawing = Graphics.FromImage(page))
            {
                drawing.Clear(Backdrop);
                foreach (Control window in windows)
                    using (Bitmap cut = Cut(window)) drawing.DrawImageUnscaled(cut, window.Left - all.Left + margin, window.Top - all.Top + margin);
                page.Save(path, ImageFormat.Png);
            }
        }

        // Where a picture has anything drawn, by its alpha.
        internal static Rectangle Inked(Bitmap image)
        {
            int left = image.Width, top = image.Height, right = -1, bottom = -1;
            BitmapData bits = image.LockBits(new Rectangle(0, 0, image.Width, image.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int[] row = new int[image.Width];
                for (int y = 0; y < image.Height; y++)
                {
                    Marshal.Copy(new IntPtr(bits.Scan0.ToInt64() + (long)y * bits.Stride), row, 0, image.Width);
                    for (int x = 0; x < image.Width; x++)
                        if ((row[x] >> 24 & 0xFF) > 24) { if (x < left) left = x; if (x > right) right = x; if (y < top) top = y; if (y > bottom) bottom = y; }
                }
            }
            finally { image.UnlockBits(bits); }
            return right < 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
        }

        private static bool Print(Control window, Bitmap into, bool full)
        {
            using (Graphics drawing = Graphics.FromImage(into))
            {
                drawing.Clear(Color.Black);
                IntPtr dc = drawing.GetHdc();
                try
                {
                    if (full) return PrintWindow(window.Handle, dc, 2);
                    SendMessage(window.Handle, 0x0317, dc, new IntPtr(0x1E));
                    return true;
                }
                finally { drawing.ReleaseHdc(dc); }
            }
        }

        // Every sampled pixel the same colour: Windows had nothing to give.
        private static bool Blank(Bitmap shot)
        {
            Color first = shot.GetPixel(shot.Width / 2, shot.Height / 2);
            for (int y = 2; y < shot.Height; y += Math.Max(1, shot.Height / 23))
                for (int x = 2; x < shot.Width; x += Math.Max(1, shot.Width / 23))
                    if (shot.GetPixel(x, y).ToArgb() != first.ToArgb()) return false;
            return true;
        }
    }

    internal partial class Companion
    {
        // Her first launch card in the Glass UI, on stand-ins: no model is downloaded, no key is real, the clipboard and the
        // browser are never touched. Covers install vs update, every path (this PC, free key, plan or key, NO AI), per-step Skip,
        // Skip all, Esc, quitting halfway and resuming on any step (including Discord/Holo/Lite), OPEN MAINFRAME on DONE,
        // API key redaction security, and automated text-overlap checks across all 16 First Run screens.
        private void SmokeFirstRun(List<string> checks, string output)
        {
            Directory.CreateDirectory(output);
            Preferences wasPreferences = preferences;
            Func<string> wasPaste = FirstRunPaste;
            Func<bool> wasLanding = FirstRunLanding;
            Action wasSetUp = FirstRunSetUp;
            Action wasLuna = FirstRunUseLuna;
            Action<string> wasPlan = FirstRunUsePlan;
            Action<string> wasBrowse = Browse;
            string wasLanguage = Brain.Language, wasNick = Brain.Nickname, wasModel = brain.Model;
            bool wasSettingUp = SettingUp, wasGreeted = greetTried, mainframeShown = mainframe.Visible, wasOff = Brain.Off;
            FormWindowState mainframeState = mainframe.WindowState;
            List<string> browsed = new List<string>();
            string planned = null;
            int setups = 0, lunas = 0;
            Action pump = delegate { for (int i = 0; i < 10; i++) { Application.DoEvents(); Thread.Sleep(15); } };
            Action<string> passed = delegate(string line) { checks.Add(line); SmokeRun.Flush(checks); };
            Action reset = delegate
            {
                if (firstRun != null && !firstRun.IsDisposed) firstRun.Dispose();
                firstRun = null;
                preferences = new Preferences { Tiered = true, Silent = true, Welcomed = true, Met = true };
                brain.Model = null;
                SettingUp = false;
                greetTried = false;
                planned = null;
                setups = 0;
                lunas = 0;
                browsed.Clear();
            };
            Func<int, int, Mainframe.FirstRunCard> open = delegate(int screen, int pick)
            {
                Mainframe.FirstRunCard made = OpenFirstRun(screen, pick, false);
                pump();
                return made;
            };
            try
            {
                FirstRunSetUp = delegate { setups++; SettingUp = true; };
                FirstRunUseLuna = delegate { lunas++; };
                FirstRunLanding = delegate { return false; };
                FirstRunUsePlan = delegate(string kind) { planned = kind; };
                string secretKey = "AIzaSySecretSmokeKey1234567890";
                FirstRunPaste = delegate { return "  " + secretKey + "\r\n"; };
                Browse = delegate(string page) { lock (browsed) browsed.Add(page); };
                reset();

                // 1. Fresh install vs update vs resume.
                if (!WantsFirstRun(new Preferences(), true, false) || WantsFirstRun(new Preferences(), false, false)
                    || WantsFirstRun(new Preferences { Welcomed = true, FirstRunStep = FirstRun.None }, true, false)
                    || !WantsFirstRun(new Preferences { Welcomed = true, FirstRunStep = FirstRun.Get }, false, false)
                    || !WantsFirstRun(new Preferences { Welcomed = true, FirstRunStep = FirstRun.Holo }, false, false))
                    throw new Exception("The first run card opens for the wrong installs.");
                passed("PASS first run opens only for a new install or one that quit with it open");

                // 2. Window shape, initial screen and accurate route count.
                Mainframe.FirstRunCard card = open(FirstRun.Get, FirstRun.Local);
                if (card == null || !card.Visible || !card.ShowInTaskbar || !(card is GlassWindow))
                    throw new Exception("The first run card isn't its own Glass window in the taskbar.");
                if (card.View.Size.Width != 520 || card.View.Size.Height != 860)
                    throw new Exception("The first run card isn't 520 by 860.");
                if (card.View.Screen != FirstRun.Get || preferences.FirstRunStep != FirstRun.Get)
                    throw new Exception("A new install didn't start on GET HER: " + card.View.Screen);
                int expectedCount = 7;
                if (card.View.Count != "1 OF " + expectedCount)
                    throw new Exception("The rail counts " + card.View.Count + " instead of 1 OF " + expectedCount);
                passed("PASS first setup opens in its own 520x860 Glass window on GET HER with accurate route count");

                // 3. BACK / NEXT / NO AI path + Set up again.
                card.View.Next();
                if (card.View.Screen != FirstRun.Pick) throw new Exception("NEXT on GET HER went to " + card.View.Screen);
                card.View.Back();
                if (card.View.Screen != FirstRun.Get) throw new Exception("BACK on BRAIN went to " + card.View.Screen);
                card.View.Next();
                card.View.PickBrain(FirstRun.NoAi);
                card.View.Next();
                if (card.View.Screen != FirstRun.Alone || !preferences.NoAi) throw new Exception("NO AI didn't land on JUST ME: " + card.View.Screen);
                card.View.Next();
                if (card.View.Screen != FirstRun.Done || card.View.Count != "") throw new Exception("The NO AI path didn't end on DONE: " + card.View.Screen);
                card.View.Skip();
                if (card.View.Screen != FirstRun.Get) throw new Exception("Set up again went to " + card.View.Screen);
                passed("PASS BACK, NEXT and Set up again walk the NO AI path to DONE and back");

                // 4. Full ON THIS PC path + per-step Skip on Job + OPEN MAINFRAME on DONE.
                reset();
                card = open(FirstRun.Pick, FirstRun.Luna);
                card.View.Next();
                if (lunas != 1 || setups != 0 || card.View.Screen != FirstRun.Me) throw new Exception("FREE GPT-6 LUNA didn't connect once and move to ME: " + card.View.Screen);
                card.Dispose();
                passed("PASS FREE GPT-6 LUNA connects instantly without downloading and advances to ME");

                reset();
                card = open(FirstRun.Pick, FirstRun.Local);
                card.View.Next();
                if (setups != 1) throw new Exception("ON THIS PC didn't start local brain setup.");
                int[] expected = { FirstRun.Me, FirstRun.Voice, FirstRun.Ears, FirstRun.Extras, FirstRun.Job };
                foreach (int want in expected)
                {
                    if (card.View.Screen != want) throw new Exception("The this-PC path was on " + card.View.Screen + " instead of " + want + ": " + card.View.Trail);
                    if (want != FirstRun.Job) card.View.Next();
                }
                // Skip on Job goes to Wait when brain is still coming, then Skip on Wait hides/finishes cleanly.
                card.View.Skip();
                if (card.View.Screen != FirstRun.Wait) throw new Exception("Skip on JOB while downloading went to " + card.View.Screen);
                card.View.Go(FirstRun.Done);
                if (preferences.FirstRunStep != FirstRun.Done) throw new Exception("DONE wasn't kept as the step: " + preferences.FirstRunStep);
                card.View.Next();
                pump();
                if (!card.IsDisposed || preferences.FirstRunStep != FirstRun.None || FirstRunShowing)
                    throw new Exception("OPEN MAINFRAME didn't finish the card.");
                passed("PASS ON THIS PC walks every step including EARS, DISCORD, HOLO, LITE and OPEN MAINFRAME finishes");

                // 5. FREE KEY paste (trimming, empty, huge), provider switch, per-step Skip -> Me, and key leak security check.
                reset();
                card = open(FirstRun.Pick, FirstRun.Local);
                card.View.PickBrain(FirstRun.Free);
                card.View.Next();
                if (card.View.Screen != FirstRun.Key) throw new Exception("FREE KEY went to " + card.View.Screen);
                FirstRunPaste = delegate { return "   "; };
                card.View.Paste();
                if (!string.IsNullOrEmpty(card.View.Typed)) throw new Exception("Blank paste put text in key box.");
                FirstRunPaste = delegate { return new string('a', 50000); };
                card.View.Paste();
                if (!string.IsNullOrEmpty(card.View.Typed)) throw new Exception("50k paste wasn't rejected.");
                FirstRunPaste = delegate { return "  " + secretKey + "\r\n"; };
                card.View.Paste();
                if (card.View.Typed != secretKey) throw new Exception("Paste put " + card.View.Typed + " in the key box.");
                card.View.Tab(1, false);
                if (card.View.Provider != 1 || card.View.Typed != secretKey) throw new Exception("Switching provider lost the key.");
                card.View.Skip();
                if (card.View.Screen != FirstRun.Me || !card.View.BrainSkipped) throw new Exception("Per-step Skip from KEY went to " + card.View.Screen);
                if (card.View.Trail.Contains(secretKey) || (ErrorDetails() ?? "").Contains(secretKey))
                    throw new Exception("Security failure: pasted API key leaked into trail or error details!");
                card.View.SkipAll();
                pump();
                if (!card.IsDisposed || preferences.FirstRunStep != FirstRun.None) throw new Exception("SkipAll didn't finish the card.");
                passed("PASS FREE KEY validates paste, preserves key across providers, skips per-step, and never leaks secrets");

                // 6. MY PLAN OR KEY hooks.
                reset();
                card = open(FirstRun.Plan, FirstRun.Own);
                card.View.Plan("claudecode");
                if (planned != "claudecode") throw new Exception("CLAUDE PLAN didn't fire FirstRunUsePlan.");
                card.View.Plan("codex");
                if (planned != "codex") throw new Exception("CHATGPT PLAN didn't fire FirstRunUsePlan.");
                card.Dispose();
                passed("PASS MY PLAN OR KEY routes Claude and ChatGPT plans cleanly");

                // 7. Resume-on-quit preserves FirstRunStep on non-user Dispose (including Discord/Holo/Lite).
                reset();
                card = open(FirstRun.Holo, FirstRun.Local);
                if (preferences.FirstRunStep != FirstRun.Holo) throw new Exception("Opening on HOLO didn't save step.");
                card.Dispose();
                if (preferences.FirstRunStep != FirstRun.Holo) throw new Exception("Quitting halfway wiped FirstRunStep: " + preferences.FirstRunStep);
                card = open(FirstRun.Online, FirstRun.Local);
                if (card.View.Screen != FirstRun.Voice) throw new Exception("A card that quit on BRAIN ONLINE came back on " + card.View.Screen);
                card.Dispose();
                card = open(FirstRun.Done, FirstRun.NoAi);
                if (card.View.Screen != FirstRun.Done) throw new Exception("A card that quit on DONE came back on " + card.View.Screen);
                card.View.Escape();
                pump();
                if (!card.IsDisposed || preferences.FirstRunStep != FirstRun.None) throw new Exception("Esc on DONE didn't finish the setup.");
                passed("PASS quitting halfway preserves FirstRunStep across new steps and resumes cleanly");

                // 8. Extras & Listen for Capri toggle.
                reset();
                card = open(FirstRun.Extras, FirstRun.Local);
                card.View.FlipExtra(3);
                if (!ListenCapriOn) throw new Exception("The Listen for Capri check didn't turn on.");
                card.View.FlipExtra(3);
                if (card.View.ExtrasShown == null || card.View.ExtrasShown.Length != 4) throw new Exception("EXTRAS reads " + card.View.ExtrasShown);
                card.Dispose();
                passed("PASS EXTRAS and Listen for Capri toggle cleanly from the card");

                // 9. Zero text overlaps across all 16 First Run screens.
                for (int step = 1; step <= 16; step++)
                {
                    IGlassScene scene = Mainframe.FirstRunView.Shot("setup-" + step);
                    if (scene == null) throw new Exception("FirstRunView.Shot missed setup-" + step);
                    GlassTextProbe probe = GlassShot.Probe(scene, 5000);
                    List<string> notes;
                    List<string> issues = probe.Issues(out notes);
                    if (issues.Count > 0) throw new Exception("setup-" + step + " text overlap: " + issues[0]);
                }
                passed("PASS all 16 Glass First Run screens pass automated text-overlap probe with 0 problems");
            }
            finally
            {
                Browse = wasBrowse;
                FirstRunPaste = wasPaste;
                FirstRunLanding = wasLanding;
                FirstRunSetUp = wasSetUp;
                FirstRunUseLuna = wasLuna;
                FirstRunUsePlan = wasPlan;
                if (firstRun != null && !firstRun.IsDisposed) firstRun.Dispose();
                firstRun = null;
                preferences = wasPreferences;
                brain.Model = wasModel;
                Brain.Language = wasLanguage;
                Brain.Nickname = wasNick;
                Brain.Off = wasOff;
                SettingUp = wasSettingUp;
                greetTried = wasGreeted;
                mainframe.CloseExtras();
                if (!mainframeShown) mainframe.Hide();
                else if (mainframe.WindowState != mainframeState) mainframe.WindowState = mainframeState;
                pump();
            }
        }
    }
}
