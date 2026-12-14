using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember(EmitDefaultValue = false)] internal bool ScannerOn;
    }

    internal sealed partial class Pet
    {
        private static readonly int[][] ScanNav = SteeringKeys();
        private ScanWindow scanWindow;
        private DispatcherTimer scanTicks;
        private bool scanDown, scanPinned, scanning, scanMouseWas, scanPressedFull, scanGrabbed, scanEnter, scanFocusing, scanAsked;
        private double scanPressed = -1, scanCleared = -100, scanUsed, scanDigitAt, scanFrontAt = -1;
        private int scanTurn, scanMarked, scanDigit, scanRepeat;
        private IntPtr scanPressedOn;
        private volatile ScanResult scanShown;
        private volatile bool scanUp, scanSpent;
        private string scanNoteFor, scanNoteText;
        private ExplorePage scanFront;
        internal Func<bool> ScanHeld;
        internal Func<bool> ScanEsc = delegate { return HoldKeys.Route == HoldKeys.X11 ? HoldKeys.KeyDown(0xff1b) : X11Through.Ready && X11Through.Esc(); };
        internal Func<bool> ScanMouse = HoldKeys.Mouse;
        internal Func<System.Drawing.Point> ScanCursor;
        internal Func<ExplorePage> ScanFrontNow;
        internal Func<ScanResult> ScanSource;
        internal Func<int, bool> ScanKeyDown = delegate(int vk) { return HoldKeys.KeyDown(KeysymOf(vk)); };
        internal Func<bool> ScanOwnFront;

        internal bool ScannerOn { get { return Saved.ScannerOn; } }
        internal bool ScannerUp { get { return scanUp; } }
        internal string ScannerNote { get; private set; }
        internal ScanWindow ScanOverlay { get { return scanWindow; } }
        internal ScanResult ScanShown { get { return scanShown; } }
        internal int ScanMarked { get { return scanMarked; } }
        internal bool ScanKeysHeld { get { return scanGrabbed; } }
        internal string ScanKeyName { get { return HoldKeys.Scanner.Trigger ?? Scanner.KeyWords; } }
        internal string ScannerHint { get { return ScannerNote ?? (HoldKeys.Route == HoldKeys.Portal && HoldKeys.Scanner.Trigger == null ? "Give her Scanner shortcut a key in your desktop's shortcut settings,\nthen hold it to tag the window in front." : Scanner.Hint(ScanKeyName)); } }

        private static readonly long[][] ScanKeysyms = Array.ConvertAll(ScanNav, key => new long[] { key[0] == 4 ? HoldKey.Shift : 0, KeysymOf(key[1]) });

        private static int[][] SteeringKeys()
        {
            List<int[]> keys = new List<int[]> { new[] { 0, 0x09 }, new[] { 4, 0x09 }, new[] { 0, 0x25 }, new[] { 0, 0x26 }, new[] { 0, 0x27 }, new[] { 0, 0x28 }, new[] { 0, 0x0D } };
            for (int digit = 0; digit < 10; digit++) { keys.Add(new[] { 0, 0x30 + digit }); keys.Add(new[] { 0, 0x60 + digit }); }
            return keys.ToArray();
        }

        internal static long KeysymOf(int vk)
        {
            if (vk == 0x09) return 0xff09;
            if (vk == 0x0D) return 0xff0d;
            if (vk >= 0x25 && vk <= 0x28) return 0xff51 + vk - 0x25;
            if (vk >= 0x60 && vk <= 0x69) return 0xffb0 + vk - 0x60;
            return vk;
        }

        private double ScanNow { get { return clock.Elapsed.TotalSeconds; } }

        private void StartScanner()
        {
            if (scanTicks == null)
            {
                scanTicks = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
                scanTicks.Tick += delegate { Program.Guard(WatchScanner); };
                HoldKeys.Scanner.Pressed = ScannerPressed;
            }
            if (ScanCursor == null) ScanCursor = delegate { PixelPoint? at = Desk.Pointer(); return at == null ? new System.Drawing.Point(int.MinValue, int.MinValue) : new System.Drawing.Point(at.Value.X, at.Value.Y); };
            if (ScanFrontNow == null) ScanFrontNow = FrontPage;
            if (ScanOwnFront == null) ScanOwnFront = OwnWindowActive;
            if (Saved.ScannerOn && Program.Smoke == null && !scanAsked)
            {
                scanAsked = true;
                HoldKeys.WantLater(HoldKeys.Scanner).ContinueWith(done => Dispatcher.UIThread.Post(delegate { ScannerNote = done.IsCompletedSuccessfully ? done.Result : Scanner.Slow; NotifySettings(); }));
            }
        }

        private bool OwnWindowActive()
        {
            if (IsActive) return true;
            IClassicDesktopStyleApplicationLifetime life = Application.Current == null ? null : Application.Current.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
            if (life == null) return false;
            foreach (Window window in life.Windows) if (window.IsActive && !(window is ScanWindow)) return true;
            return false;
        }

        private ExplorePage ScanFrontCached()
        {
            double now = ScanNow;
            if (scanFrontAt >= 0 && now - scanFrontAt < 0.15) return scanFront;
            scanFrontAt = now;
            try { scanFront = ScanFrontNow(); }
            catch (Exception error) when (error is InvalidOperationException || error is System.IO.IOException) { scanFront = null; }
            return scanFront;
        }

        internal static IntPtr WindowOf(ExplorePage page)
        {
            if (page == null || string.IsNullOrEmpty(page.Address)) return IntPtr.Zero;
            long id;
            string address = page.Address.Trim();
            if (address.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? long.TryParse(address.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id) : long.TryParse(address, NumberStyles.Integer, CultureInfo.InvariantCulture, out id)) return id == 0 ? new IntPtr(1) : new IntPtr(id);
            return new IntPtr(address.GetHashCode() | 1);
        }

        private static System.Drawing.Rectangle BoundsOf(ExplorePage page) { return page == null ? System.Drawing.Rectangle.Empty : new System.Drawing.Rectangle(page.X, page.Y, page.Width, page.Height); }

        internal string SetScanner(bool on)
        {
            if (on == Saved.ScannerOn) return ScannerNote;
            string problem = null;
            if (on)
            {
                problem = Program.Smoke != null ? null : HoldKeys.Want(HoldKeys.Scanner);
                Saved.ScannerOn = problem == null;
            }
            else
            {
                Saved.ScannerOn = false;
                ClearScan(false);
                if (Program.Smoke == null) HoldKeys.Drop(HoldKeys.Scanner);
            }
            ScannerNote = problem;
            Save();
            NotifySettings();
            if (problem != null && scanWindow != null) { Reader.Forget(); Reader.Say(scanWindow, problem.Replace("\n", " ")); }
            return problem;
        }

        private ScanWindow Overlay()
        {
            if (scanWindow == null) scanWindow = new ScanWindow();
            return scanWindow;
        }

        internal void ScannerPressed()
        {
            if (!Saved.ScannerOn || quitting) return;
            StartScanner();
            if (scanPinned) { ClearScan(true); return; }
            if (scanDown) return;
            scanDown = true;
            scanPressed = ScanNow;
            scanFrontAt = -1;
            ExplorePage front = ScanFrontCached();
            scanPressedOn = WindowOf(front);
            scanPressedFull = front != null && front.Fullscreen != 0;
            scanSpent = false;
            scanning = true;
            int turn = ++scanTurn;
            System.Drawing.Point cursor = ScanCursor();
            Func<ScanResult> source = ScanSource ?? delegate { return ReadFront(front, cursor); };
            Task.Run(delegate
            {
                ScanResult scan;
                try { scan = source(); }
                catch (Exception) { scan = null; }
                Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { ScanRead(turn, scan); }); });
            });
            scanTicks.Start();
        }

        private void ScanRead(int turn, ScanResult scan)
        {
            if (turn != scanTurn) return;
            scanning = false;
            if (!scanDown && !scanPinned) return;
            if (scan == null)
            {
                Avalonia.Platform.Screen screen = ScreenAt(ScanCursor());
                System.Drawing.Rectangle room = screen == null ? new System.Drawing.Rectangle(0, 0, 1920, 1080) : new System.Drawing.Rectangle(screen.Bounds.X, screen.Bounds.Y, screen.Bounds.Width, screen.Bounds.Height);
                scan = new ScanResult { Room = room, Bounds = room, Problem = Scanner.Slow, Scale = screen == null ? 1 : (float)screen.Scaling };
            }
            scanShown = scan;
            ScanWindow overlay = Overlay();
            overlay.Motion = GlassMotion.Effective != GlassMotionMode.Off;
            try { overlay.Open(scan); }
            catch (Exception error) when (error is InvalidOperationException || error is ArgumentException) { overlay.Wipe(true); return; }
            scanUp = true;
            Reader.Forget();
            Reader.Say(overlay, Scanner.Announce(scan));
            if (ScanSteering) Reader.Say(overlay, Scanner.Steer);
        }

        private Avalonia.Platform.Screen ScreenAt(System.Drawing.Point at)
        {
            if (Screens == null) return null;
            return (at.X == int.MinValue ? null : Screens.ScreenFromPoint(new PixelPoint(at.X, at.Y))) ?? Screens.Primary;
        }

        private void WatchScanner()
        {
            double now = ScanNow;
            if (scanDown && !(ScanHeld != null ? ScanHeld() : HoldKeys.Scanner.Held))
            {
                scanDown = false;
                if ((now - scanPressed < Scanner.Tap || Talk.Typing) && !scanPressedFull)
                {
                    scanPinned = true;
                    scanUsed = now;
                    scanMouseWas = ScanMouse();
                    if (ScanSteering && scanWindow != null) Reader.Say(scanWindow, Scanner.Steer);
                }
                else { ClearScan(true); return; }
            }
            if (scanPinned)
            {
                if (ScanEsc()) { ClearScan(true); return; }
                ExplorePage front = ScanFrontCached();
                bool hers = ScanOwnFront();
                ScanResult scan = scanShown;
                bool mouse = ScanMouse(), clicked = mouse && !scanMouseWas;
                scanMouseWas = mouse;
                IntPtr frontId = hers ? IntPtr.Zero : WindowOf(front);
                if (clicked && (!hers || scan != null && frontId == scan.Window)) { ClearScan(true); return; }
                if (Talk.Typing && hers) scanUsed = now;
                if (now - scanUsed >= Scanner.Idle) { ClearScan(true); return; }
                if (scan != null && scan.Window != IntPtr.Zero && !scanning && !hers)
                {
                    if (frontId != scan.Window || BoundsOf(front) != scan.Bounds) { ClearScan(true); return; }
                }
                if (scanRepeat != 0 && !ScanKeyDown(scanRepeat)) scanRepeat = 0;
                if (scanDigit == 1 && now - scanDigitAt >= Scanner.NumberWait) ScanSettleDigit();
                if (scanEnter && !ScanKeyDown(0x0D)) { scanEnter = false; ScanFocus(); }
            }
            SyncScanKeys();
            if (!scanDown && !scanPinned && !scanning) scanTicks.Stop();
        }

        private void ClearScan(bool say)
        {
            bool was = ScannerUp;
            scanDown = scanPinned = false;
            scanning = false;
            scanTurn++;
            if (scanTicks != null) scanTicks.Stop();
            LetGoScanKeys();
            scanMarked = scanDigit = scanRepeat = 0;
            scanEnter = scanFocusing = false;
            if (scanWindow == null) return;
            if (was)
            {
                scanCleared = ScanNow;
                if (say) { Reader.Forget(); Reader.Say(scanWindow, Scanner.Cleared); }
            }
            scanWindow.Wipe(false);
            scanUp = false;
        }

        private bool ScanSteering
        {
            get
            {
                ScanResult scan = scanShown;
                if (!scanPinned || !scanUp || scanning || scan == null || scan.Tags.Count == 0 || scan.Window == IntPtr.Zero) return false;
                return !ScanOwnFront() && WindowOf(ScanFrontCached()) == scan.Window;
            }
        }

        private void SyncScanKeys()
        {
            if (ScanSteering) GrabScanKeys();
            else LetGoScanKeys();
        }

        private void GrabScanKeys()
        {
            if (scanGrabbed) return;
            HoldKeys.Steered = delegate(int index) { ScannerKey(index); };
            scanGrabbed = Program.Smoke != null || HoldKeys.TakeSteering(ScanKeysyms) > 0;
        }

        private void LetGoScanKeys()
        {
            if (!scanGrabbed) return;
            if (Program.Smoke == null) HoldKeys.LetGoSteering();
            scanGrabbed = false;
        }

        internal static int ScanKeyIndex(int mods, int vk)
        {
            for (int i = 0; i < ScanNav.Length; i++) if (ScanNav[i][0] == mods && ScanNav[i][1] == vk) return i;
            return -1;
        }

        internal bool ScannerKey(int index)
        {
            if (index < 0 || index >= ScanNav.Length) return false;
            if (!scanGrabbed || scanFocusing || !ScanSteering) return true;
            scanUsed = ScanNow;
            int mods = ScanNav[index][0], vk = ScanNav[index][1];
            if (vk == scanRepeat) return true;
            if (vk >= 0x30 && vk <= 0x39 || vk >= 0x60 && vk <= 0x69)
            {
                scanRepeat = vk;
                ScanDigit(vk >= 0x60 ? vk - 0x60 : vk - 0x30);
                return true;
            }
            ScanSettleDigit();
            if (vk == 0x0D)
            {
                scanRepeat = vk;
                if (!scanEnter) ScanEnterPressed();
                return true;
            }
            bool back = vk == 0x09 ? (mods & 4) != 0 : vk == 0x25 || vk == 0x26;
            ScanStep(back ? -1 : 1);
            return true;
        }

        private ScanTag ScanLit
        {
            get
            {
                ScanResult scan = scanShown;
                int marked = scanMarked;
                return scan == null || marked == 0 ? null : scan.Tags.Find(tag => tag.Number == marked);
            }
        }

        private void ScanStep(int by)
        {
            int count = scanShown.Tags.Count;
            int next = scanMarked == 0 ? (by > 0 ? 1 : count) : ((scanMarked - 1 + by) % count + count) % count + 1;
            ScanJump(next);
        }

        private void ScanJump(int number)
        {
            ScanResult scan = scanShown;
            ScanTag tag = scan == null ? null : scan.Tags.Find(one => one.Number == number);
            if (tag == null) return;
            scanMarked = number;
            scanWindow.Motion = GlassMotion.Effective != GlassMotionMode.Off;
            scanWindow.Mark(number);
            Reader.Forget();
            Reader.Say(scanWindow, tag.Heading(scan.Tags.Count));
        }

        private void ScanDigit(int digit)
        {
            int count = scanShown.Tags.Count;
            if (scanDigit == 1)
            {
                scanDigit = 0;
                if (10 + digit <= count) { ScanJump(10 + digit); return; }
                ScanJump(1);
            }
            if (digit == 1 && count >= 10) { scanDigit = 1; scanDigitAt = ScanNow; return; }
            if (digit >= 1 && digit <= count) { ScanJump(digit); return; }
            Reader.Forget();
            Reader.Say(scanWindow, "No tag " + digit + ". There " + (count == 1 ? "is 1." : "are " + count + "."));
        }

        private void ScanSettleDigit()
        {
            if (scanDigit != 1) return;
            scanDigit = 0;
            ScanJump(1);
        }

        private void ScanEnterPressed()
        {
            ScanTag tag = ScanLit;
            Reader.Forget();
            if (tag == null) { Reader.Say(scanWindow, Scanner.PickFirst); return; }
            if (tag.Element == null) { Reader.Say(scanWindow, "Tag " + tag.Number + " is text I read off the screen, so there's nothing there to focus."); return; }
            scanEnter = true;
        }

        private void ScanFocus()
        {
            ScanTag tag = ScanLit;
            if (tag == null || tag.Element == null) return;
            scanFocusing = true;
            int turn = scanTurn;
            Task.Run(delegate
            {
                bool done;
                try { done = Scanner.Focus(tag); }
                catch (Exception) { done = false; }
                Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { ScanFocused(turn, tag, done); }); });
            });
        }

        private void ScanFocused(int turn, ScanTag tag, bool done)
        {
            if (turn != scanTurn) return;
            scanFocusing = false;
            Reader.Forget();
            if (!done) { Reader.Say(scanWindow, "I couldn't put focus on " + tag.Name + "."); return; }
            Reader.Say(scanWindow, "Focus on " + tag.Name + (tag.Kind.Length > 0 ? " " + tag.Kind : "") + ".");
            ClearScan(false);
        }

        private ScanResult ReadFront(ExplorePage front, System.Drawing.Point cursor)
        {
            if (front == null || front.Width < 2 || front.Height < 2) return null;
            return ScanPage(front, cursor, true);
        }

        internal ScanResult ScanPage(ExplorePage page, System.Drawing.Point cursor, bool ocr, Func<string> tree = null)
        {
            System.Drawing.Rectangle bounds = BoundsOf(page);
            Avalonia.Platform.Screen screen = Screens == null ? null : Screens.ScreenFromBounds(new PixelRect(bounds.X, bounds.Y, Math.Max(1, bounds.Width), Math.Max(1, bounds.Height))) ?? Screens.Primary;
            System.Drawing.Rectangle room = screen == null ? new System.Drawing.Rectangle(0, 0, 1920, 1080) : new System.Drawing.Rectangle(screen.Bounds.X, screen.Bounds.Y, screen.Bounds.Width, screen.Bounds.Height);
            ScanResult scan = new ScanResult { Window = WindowOf(page), Title = page.Title ?? "", Program = page.AppId ?? "", Bounds = bounds, Room = room, Scale = screen == null ? 1 : (float)screen.Scaling };
            if (PersonalSettings.Skipped(scan.Program, scan.Title)) { scan.Problem = Scanner.Private; return scan; }
            PixelRect all = Screens == null ? new PixelRect(room.X, room.Y, room.Width, room.Height) : AllScreens();
            System.Drawing.Rectangle seen = System.Drawing.Rectangle.Intersect(bounds, new System.Drawing.Rectangle(all.X, all.Y, all.Width, all.Height));
            CapriDesktop.Gdi.Bitmap shot = null;
            try
            {
                if (ocr && seen.Width >= 16 && seen.Height >= 16 && PlacerWords.Ready)
                {
                    SKBitmap grabbed = LinuxGames.Grab(new LinuxGame { X = seen.X, Y = seen.Y, Width = seen.Width, Height = seen.Height }, seen.Width);
                    if (grabbed != null) shot = new CapriDesktop.Gdi.Bitmap(grabbed);
                }
            }
            catch (Exception error) when (error is InvalidOperationException || error is System.IO.IOException || error is ArgumentException) { shot = null; }
            using (shot)
            {
                List<string> words = new List<string>();
                List<ScanTag> found = null;
                string read = null;
                try { read = (tree ?? Scanner.Spi)(); }
                catch (Exception error) { scan.Trouble = error.GetType().Name + ": " + error.Message; }
                ScanFront head = Scanner.Head(read);
                if (head != null && SameWindow(head, page)) found = Scanner.ReadSpi(read, bounds, seen, words);
                List<ScanTag> picked = found == null ? new List<ScanTag>() : Scanner.Pick(found, cursor, room, scan.Scale);
                scan.Words.AddRange(words);
                if ((picked.Count < 3 || scan.Words.Count < 3) && shot != null)
                {
                    List<ReadWord> lines = PlacerWords.Phrases(shot);
                    double sx = seen.Width / (double)Math.Max(1, shot.Width), sy = seen.Height / (double)Math.Max(1, shot.Height);
                    foreach (ReadWord line in lines) line.Box = new System.Drawing.Rectangle(seen.X + (int)Math.Round(line.Box.X * sx), seen.Y + (int)Math.Round(line.Box.Y * sy), (int)Math.Round(line.Box.Width * sx), (int)Math.Round(line.Box.Height * sy));
                    foreach (ReadWord line in lines)
                        if (scan.Words.Count < 40 && !scan.Words.Contains(Scanner.Cut(line.Text, 160))) scan.Words.Add(Scanner.Cut(line.Text, 160));
                    if (picked.Count < 3)
                    {
                        List<ScanTag> both = new List<ScanTag>(found ?? new List<ScanTag>());
                        both.AddRange(Scanner.ReadText(lines));
                        picked = Scanner.Pick(both, cursor, room, scan.Scale);
                    }
                }
                scan.Tags.AddRange(picked);
                if (scan.Tags.Count > 0) scan.Problem = null;
                else if (scan.Problem == null) scan.Problem = Scanner.Nothing;
            }
            return scan;
        }

        private PixelRect AllScreens()
        {
            int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
            foreach (Avalonia.Platform.Screen one in Screens.All) { left = Math.Min(left, one.Bounds.X); top = Math.Min(top, one.Bounds.Y); right = Math.Max(right, one.Bounds.Right); bottom = Math.Max(bottom, one.Bounds.Bottom); }
            return left == int.MaxValue ? new PixelRect(0, 0, 1920, 1080) : new PixelRect(left, top, right - left, bottom - top);
        }

        internal static bool SameWindow(ScanFront head, ExplorePage page)
        {
            if (head == null || page == null) return false;
            if (head.Title.Length > 0 && (head.Title == page.Title || (page.Title ?? "").Contains(head.Title) || head.Title.Contains(page.Title ?? "\n"))) return true;
            return head.Frame.Width > 0 && Math.Abs(head.Frame.Width - page.Width) <= 32 && Math.Abs(head.Frame.Height - page.Height) <= 64;
        }

        private bool ScanFresh { get { return scanShown != null && (ScannerUp || scanning || ScanNow - scanCleared < Scanner.Fresh); } }

        private string ScannerAsk(string input)
        {
            scanNoteFor = scanNoteText = null;
            if (!ScanFresh) return null;
            ScanResult scan = scanShown;
            System.Drawing.Point cursor = ScanCursor == null ? new System.Drawing.Point(int.MinValue, int.MinValue) : ScanCursor();
            string answer = Scanner.Answer(scan, input, cursor, !Saved.NoAi && !Brain.Off && (Brain.Remote != null || Brain.Model != null));
            if (answer != null || scanSpent) return answer;
            ScanTag pointed = Scanner.Pointed(scan, cursor);
            scanNoteFor = Scanner.Context(scan, pointed == null ? 0 : pointed.Number);
            scanNoteText = input;
            return null;
        }

        private string TakeScanNote(string text)
        {
            string note = scanNoteFor;
            if (note == null || text != scanNoteText) return null;
            scanNoteFor = scanNoteText = null;
            scanSpent = true;
            return note;
        }

        private bool ScannerHeard(string text, ref Func<string, string> handed)
        {
            string line = ScannerAsk(text);
            if (line == null) return false;
            handed = delegate { return line; };
            return true;
        }

        private static class FakeKeys
        {
            [System.Runtime.InteropServices.DllImport("libX11.so.6")] internal static extern IntPtr XOpenDisplay(IntPtr name);
            [System.Runtime.InteropServices.DllImport("libX11.so.6")] internal static extern int XCloseDisplay(IntPtr display);
            [System.Runtime.InteropServices.DllImport("libX11.so.6")] internal static extern byte XKeysymToKeycode(IntPtr display, IntPtr keysym);
            [System.Runtime.InteropServices.DllImport("libX11.so.6")] internal static extern int XFlush(IntPtr display);
            [System.Runtime.InteropServices.DllImport("libXtst.so.6")] internal static extern int XTestFakeKeyEvent(IntPtr display, uint keycode, bool press, IntPtr delay);

            internal static void Send(IntPtr display, long[] keysyms, bool press)
            {
                foreach (long keysym in keysyms) XTestFakeKeyEvent(display, XKeysymToKeycode(display, new IntPtr(keysym)), press, IntPtr.Zero);
                XFlush(display);
            }
        }

        private static void ScanPump(Func<bool> done, int ms)
        {
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            while (!done() && watch.ElapsedMilliseconds < ms) { Dispatcher.UIThread.RunJobs(); System.Threading.Thread.Sleep(10); }
        }

        internal void ScannerChecks(List<string> checks)
        {
            const string spi = "{\"app\":\"gedit\",\"title\":\"notes.txt - gedit\",\"pid\":4242,\"box\":[0,0,800,600]}\n"
                + "{\"r\":\"push button\",\"n\":\"\",\"b\":[10,10,40,30],\"p\":\"3.0.1\",\"d\":\"Save\",\"k\":\"<Primary>s\"}\n"
                + "{\"r\":\"push button\",\"n\":\"Undo\",\"b\":[60,10,40,30],\"p\":\"3.0.2\",\"off\":1}\n"
                + "{\"r\":\"check box\",\"n\":\"Wrap lines\",\"b\":[10,160,120,24],\"p\":\"3.0.3\",\"c\":1}\n"
                + "{\"r\":\"password text\",\"n\":\"Passphrase\",\"b\":[10,300,200,24],\"p\":\"3.0.4\",\"ed\":1}\n"
                + "{\"r\":\"label\",\"n\":\"Ana, speaking\",\"b\":[400,10,120,20],\"p\":\"3.0.5\"}\n"
                + "{\"r\":\"page tab\",\"n\":\"Notes\",\"b\":[400,160,80,24],\"p\":\"3.0.6\",\"s\":1}\n"
                + "{\"r\":\"link\",\"n\":\"Help\",\"b\":[2000,2000,40,20],\"p\":\"3.0.7\"}\n";
            System.Drawing.Rectangle bounds = new System.Drawing.Rectangle(500, 300, 800, 600);
            List<string> words = new List<string>();
            List<ScanTag> read = Scanner.ReadSpi(spi, bounds, bounds, words);
            ScanTag save = read.Find(tag => tag.Name == "Save"), wrap = read.Find(tag => tag.Name == "Wrap lines"), pass = read.Find(tag => tag.Name == "Passphrase"), notes = read.Find(tag => tag.Name == "Notes");
            if (read.Count != 4 || save == null || wrap == null || pass == null || notes == null || save.Box != new System.Drawing.Rectangle(510, 310, 40, 30) || save.Keys != "Ctrl+S" || save.Kind != "button" || save.Does != ""
                || wrap.Kind != "check box, on" || pass.Kind != "password box" || !pass.Secret || notes.Kind != "tab, picked" || !words.Contains("Ana, speaking") || save.Element != "3.0.1\npush button\n")
                throw new Exception("Her Scanner read the accessibility tree wrong: " + string.Join(" | ", read.ConvertAll(tag => tag.Name + "/" + tag.Kind + "/" + tag.Box + "/" + tag.Keys)) + " words " + string.Join(", ", words));
            List<ScanTag> placed = Scanner.ReadSpi(spi.Replace("\"box\":[0,0,800,600]", "\"box\":[500,300,800,600]").Replace("[10,10,40,30]", "[510,310,40,30]"), bounds, bounds, new List<string>());
            if (placed.Find(tag => tag.Name == "Save") == null || placed.Find(tag => tag.Name == "Save").Box != new System.Drawing.Rectangle(510, 310, 40, 30)) throw new Exception("Her Scanner moved an X11 window's tags that were already on screen.");
            if (Scanner.KeysOf("<Alt>f;<Alt>f;<Control><Shift>n") != "Ctrl+Shift+N" || Scanner.KeysOf("") != "" || Scanner.KindOfRole("entry", true) != ControlType.Edit || Scanner.KindOfRole("text", false) != ControlType.Text || Scanner.KindOfRole("filler", false) != null)
                throw new Exception("Her Scanner named keys or roles wrong.");
            ExplorePage page = new ExplorePage { Address = "0x1234", AppId = "gedit", Title = "notes.txt - gedit", X = 500, Y = 300, Width = 800, Height = 600 };
            ScanResult scan = ScanPage(page, new System.Drawing.Point(520, 320), false, delegate { return spi; });
            if (scan.Window != new IntPtr(0x1234) || scan.Tags.Count != 4 || scan.Problem != null || scan.Tags.Exists(tag => tag.Plate.IsEmpty || !scan.Room.Contains(tag.Plate)) || scan.Tags[0].Number != 1 || scan.Tags[3].Number != 4)
                throw new Exception("Her Scanner didn't tag the window in front: " + scan.Problem + " " + scan.Tags.Count);
            for (int i = 0; i < scan.Tags.Count; i++) for (int j = i + 1; j < scan.Tags.Count; j++) if (scan.Tags[i].Plate.IntersectsWith(scan.Tags[j].Plate)) throw new Exception("Two of her Scanner plates overlap.");
            ScanResult elsewhere = ScanPage(new ExplorePage { Address = "0x99", AppId = "kitty", Title = "fish", X = 0, Y = 0, Width = 300, Height = 200 }, new System.Drawing.Point(int.MinValue, int.MinValue), false, delegate { return spi; });
            if (elsewhere.Tags.Count != 0 || elsewhere.Problem != Scanner.Nothing) throw new Exception("Her Scanner tagged a window that wasn't the one in front.");
            if (Scanner.Answer(scan, "who's talking", new System.Drawing.Point(0, 0), true) != "Ana is talking." || !Scanner.Answer(scan, "what does 1 do", new System.Drawing.Point(int.MinValue, int.MinValue), false).StartsWith("That's ", StringComparison.Ordinal))
                throw new Exception("Her Scanner didn't answer from its tags.");

            Mainframe frame = GlassModel;
            bool heldKey = false, focused = false;
            string focusedOn = null;
            Func<string, string, string, bool> focusWas = Scanner.FocusPath;
            try
            {
                frame.Change("Scanner", 1);
                if (!Saved.ScannerOn || !frame.ScannerShown.StartsWith("on | Hold " + Scanner.KeyWords, StringComparison.Ordinal)) throw new Exception("Her Scanner switch didn't turn it on: " + frame.ScannerShown);
                ScanHeld = delegate { return heldKey; };
                ScanSource = delegate { return scan; };
                ScanFrontNow = delegate { return page; };
                ScanOwnFront = delegate { return false; };
                ScanMouse = delegate { return false; };
                ScanEsc = delegate { return false; };
                ScanKeyDown = delegate { return false; };
                ScanCursor = delegate { return new System.Drawing.Point(int.MinValue, int.MinValue); };
                Scanner.FocusPath = delegate(string path, string role, string name) { focusedOn = path + "|" + role + "|" + name; focused = true; return true; };
                heldKey = true;
                ScannerPressed();
                ScanPump(() => ScannerUp, 3000);
                if (!ScannerUp || scanWindow == null || !scanWindow.IsVisible || scanWindow.Showing != scan || X11Through.Ready && !scanWindow.Through) throw new Exception("Her Scanner tags didn't come up over the window, click-through.");
                heldKey = false;
                scanPressed = ScanNow;
                WatchScanner();
                if (!scanPinned || !ScannerUp || !ScanKeysHeld) throw new Exception("A tap on her Scanner key didn't keep the tags up with the steering keys.");
                ScannerKey(ScanKeyIndex(0, 0x09));
                if (ScanMarked != 1 || scanWindow.Marked != 1) throw new Exception("Tab didn't pick her first Scanner tag.");
                ScannerKey(ScanKeyIndex(4, 0x09));
                if (ScanMarked != 4) throw new Exception("Shift+Tab didn't go round to her last Scanner tag.");
                scanRepeat = 0;
                ScannerKey(ScanKeyIndex(0, 0x32));
                if (ScanMarked != 2) throw new Exception("A number didn't pick its Scanner tag.");
                scanRepeat = 0;
                ScannerKey(ScanKeyIndex(0, 0x0D));
                WatchScanner();
                ScanPump(() => !ScannerUp, 3000);
                ScanTag second = scan.Tags.Find(tag => tag.Number == 2);
                if (!focused || ScannerUp || focusedOn != second.Element.Replace("\n", "|")) throw new Exception("Enter didn't put focus on the picked Scanner tag: " + focusedOn);
                heldKey = true;
                ScannerPressed();
                ScanPump(() => ScannerUp, 3000);
                scanPressed = ScanNow - 1;
                heldKey = false;
                WatchScanner();
                if (ScannerUp || scanWindow.IsVisible) throw new Exception("Letting go of a held Scanner key didn't clear the tags.");
                Func<string, string> handed = null;
                if (!ScannerHeard("who's talking", ref handed) || handed("") != "Ana is talking.") throw new Exception("She didn't answer who's talking from the Scanner's tags.");
                handed = null;
                bool answered = ScannerHeard("translate this", ref handed);
                string note = TakeScanNote("translate this");
                if (answered || note == null || !note.Contains("They just used your Scanner on the window") || !note.Contains("Ana, speaking") || TakeScanNote("translate this") != null) throw new Exception("Her Scanner's tags didn't go to her brain for one question: " + note);
                if (ScannerHeard("translate this", ref handed) || TakeScanNote("translate this") != null) throw new Exception("Her Scanner's tags went to her brain twice.");
                frame.Change("Scanner", 0);
                if (Saved.ScannerOn || !frame.ScannerShown.StartsWith("off", StringComparison.Ordinal)) throw new Exception("Her Scanner switch didn't turn it off.");
            }
            finally
            {
                Scanner.FocusPath = focusWas;
                ScanHeld = null;
                ScanSource = null;
                ScanFrontNow = FrontPage;
                ScanOwnFront = OwnWindowActive;
                ScanMouse = HoldKeys.Mouse;
                ScanKeyDown = delegate(int vk) { return HoldKeys.KeyDown(KeysymOf(vk)); };
                ScanCursor = null;
                ClearScan(false);
                scanShown = null;
                Saved.ScannerOn = false;
            }
            string keys = "no plain X11 display here";
            if (HoldKeys.PlainX11)
            {
                int pressed = 0;
                Action pressWas = HoldKeys.Scanner.Pressed;
                IntPtr fake = FakeKeys.XOpenDisplay(IntPtr.Zero);
                try
                {
                    HoldKeys.Scanner.Pressed = delegate { pressed++; };
                    string problem = HoldKeys.Want(HoldKeys.Scanner);
                    if (problem != null || HoldKeys.Route != HoldKeys.X11 || HoldKeys.Scanner.Trigger != Scanner.KeyWords) throw new Exception("Her Scanner key didn't take Ctrl + Alt + S on X11: " + problem);
                    long[] chord = { 0xffe3, 0xffe9, 0x73 };
                    FakeKeys.Send(fake, chord, true);
                    ScanPump(() => pressed > 0 && HoldKeys.Scanner.Held, 3000);
                    if (pressed != 1 || !HoldKeys.Scanner.Held) throw new Exception("Holding Ctrl + Alt + S didn't reach her Scanner.");
                    Array.Reverse(chord);
                    FakeKeys.Send(fake, chord, false);
                    ScanPump(() => !HoldKeys.Scanner.Held, 3000);
                    if (HoldKeys.Scanner.Held) throw new Exception("Letting go of Ctrl + Alt + S didn't reach her Scanner.");
                    if (HoldKeys.TakeSteering(ScanKeysyms) < 20) throw new Exception("Her Scanner couldn't take its steering keys on X11.");
                    HoldKeys.LetGoSteering();
                    keys = "Ctrl + Alt + S held and let go through XTest, and the steering keys taken and given back";
                }
                finally
                {
                    HoldKeys.Stop();
                    HoldKeys.Scanner.Pressed = pressWas;
                    if (fake != IntPtr.Zero) FakeKeys.XCloseDisplay(fake);
                }
            }
            checks.Add("PASS her Scanner on Linux: AT-SPI tags placed on Wayland and X11, OCR-free reading, the tags over the window click-through, a tap pins them, Tab, Shift+Tab and numbers pick, Enter focuses through AT-SPI, a held key clears on release, who's talking answered from the tags and one question takes them to her brain; " + keys);
        }
    }

    internal sealed partial class Mainframe
    {
        private NeonSwitch scannerSwitch;
        private NeonCaption scannerNote;

        private void BuildScanner(int y)
        {
            Section("SCANNER", 0, y);
            scannerSwitch = Toggle("Scanner", 0, y + 24, () => pet.ScannerOn, on => ShowScannerNote(pet.SetScanner(on)));
            Avalonia.Automation.AutomationProperties.SetName(scannerSwitch, Scanner.About(pet.ScanKeyName));
            scannerNote = Caption(pet.ScannerHint, 28, y + 52, 328, 36, MainframeTheme.Faint, 34.0 / 3);
            scannerNote.Wrap = true;
            scannerNote.Top = true;
            readers.Add(() => ShowScannerNote(pet.ScannerNote));
        }

        private void ShowScannerNote(string problem)
        {
            if (scannerNote == null) return;
            scannerNote.Text = problem ?? pet.ScannerHint;
            scannerNote.Ink = problem == null ? MainframeTheme.Faint : MainframeTheme.Hot;
            scannerNote.InvalidateVisual();
            Avalonia.Automation.AutomationProperties.SetName(scannerSwitch, Scanner.About(pet.ScanKeyName));
        }

        internal string ScannerShown { get { return scannerSwitch == null ? "missing" : (scannerSwitch.Checked ? "on" : "off") + " | " + scannerNote.Text.Replace("\n", " "); } }
    }
}
