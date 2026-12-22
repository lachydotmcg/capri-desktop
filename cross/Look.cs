using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;

namespace CapriDesktop
{
    internal static class Look
    {
        internal static readonly Color Panel = Color.FromRgb(9, 11, 15);
        internal static readonly Color Cyan = Color.FromRgb(58, 214, 235);
        internal static readonly Color Red = Color.FromRgb(232, 36, 64);
        internal static readonly Color Neon = Color.FromRgb(56, 176, 255);
        internal static readonly Color Ink = Color.FromRgb(232, 236, 240);
        internal static readonly Color Dim = Color.FromRgb(122, 128, 138);
        internal static readonly Color Edge = Color.FromRgb(70, 73, 82);
        internal static readonly Color Pink = Color.FromRgb(255, 46, 136);
        internal static readonly FontFamily Mono = new FontFamily("avares://Capri/Assets#Share Tech Mono");
        internal static readonly Typeface Regular = new Typeface(Mono);
        internal static readonly Typeface Italic = new Typeface(Mono, FontStyle.Italic);
        internal static readonly Typeface Bold = new Typeface(Mono, FontStyle.Normal, FontWeight.Bold);

        internal static FormattedText Text(string text, Typeface face, double size, Color colour)
        {
            return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, new SolidColorBrush(colour));
        }

        internal static double CharWidth(double size)
        {
            return Text(new string('M', 20), Regular, size, Ink).WidthIncludingTrailingWhitespace / 20;
        }

        internal static Geometry Plate(Rect box, double cut, double tipX, double tipY, double tail, bool both = false)
        {
            double right = both ? cut : 0;
            List<Point> points = new List<Point>();
            double near = Math.Max(box.Left + cut + 2, tipX - tail * 0.8);
            double far = Math.Min(box.Right - right - 2, tipX + tail * 0.2);
            points.Add(new Point(box.Left + cut, box.Top));
            if (tipY < box.Top) { points.Add(new Point(near, box.Top)); points.Add(new Point(tipX, tipY)); points.Add(new Point(far, box.Top)); }
            points.Add(new Point(box.Right - right, box.Top));
            if (both) points.Add(new Point(box.Right, box.Top + cut));
            if (both) points.Add(new Point(box.Right, box.Bottom - cut));
            points.Add(new Point(box.Right - right, box.Bottom));
            if (tipY > box.Bottom) { points.Add(new Point(far, box.Bottom)); points.Add(new Point(tipX, tipY)); points.Add(new Point(near, box.Bottom)); }
            points.Add(new Point(box.Left + cut, box.Bottom));
            points.Add(new Point(box.Left, box.Bottom - cut));
            points.Add(new Point(box.Left, box.Top + cut));
            StreamGeometry geometry = new StreamGeometry();
            using (StreamGeometryContext context = geometry.Open())
            {
                context.BeginFigure(points[0], true);
                for (int i = 1; i < points.Count; i++) context.LineTo(points[i]);
                context.EndFigure(true);
            }
            return geometry;
        }

        // How many columns a character takes in her mono bubbles: Chinese, Japanese and Korean characters and full-width forms
        // take two, Thai vowel and tone marks (they sit above or below a letter) none, everything else one. The same as on Windows.
        internal static int Cells(char c) { return LookShared.Cells(c); }

        internal static int Cells(string text) { return LookShared.Cells(text, Span); }

        // True when the text has an Indian script in it, Devanagari to Malayalam, or Ethiopic (Amharic), Lao, Khmer, Burmese,
        // Georgian or Armenian.
        internal static bool Indic(string text) { return LookShared.Indic(text); }

        // Indian scripts, Lao, Khmer and Burmese join letters and marks into one shape, and Tamil, Kannada, Malayalam, Ethiopic,
        // Georgian and Armenian draw wider than her columns, so their words are measured in her bubble's font instead of counted,
        // the same as on Windows. Burmese measures in whichever font the system draws it with.
        private static readonly Dictionary<string, double> measured = new Dictionary<string, double>();

        private static double Span(string text)
        {
            double cells = 0;
            string[] words = text.Split(' ');
            foreach (string word in words)
            {
                if (!Indic(word)) { foreach (char c in word) cells += Cells(c); continue; }
                lock (measured)
                {
                    double width;
                    if (!measured.TryGetValue(word, out width))
                    {
                        // A shade over, like Windows; a font that can't measure falls back to a column a letter.
                        try { width = Text(word, Regular, 14, Ink).WidthIncludingTrailingWhitespace / CharWidth(14) * 1.03; }
                        catch (Exception) { width = word.Length; }
                        if (measured.Count > 4000) measured.Clear();
                        measured[word] = width;
                    }
                    cells += width;
                }
            }
            return cells + words.Length - 1;
        }

        // True when the first letter is Arabic, Urdu, Persian or Hebrew, so the line reads right to left. Digits and
        // punctuation don't decide it.
        internal static bool RightToLeft(string text) { return LookShared.RightToLeft(text); }

        // The longest start of the text that fits in that many columns.
        internal static string Cut(string text, int columns) { return LookShared.Cut(text, columns, Span); }

        // True when the text has Thai in it.
        internal static bool Thai(string text) { return LookShared.Thai(text); }

        // True when the text has Thai, Lao, Khmer or Burmese in it, which write no spaces between words.
        internal static bool Unspaced(string text) { return LookShared.Unspaced(text); }

        // Thai, Lao, Khmer and Burmese write no spaces between words, and Mac and Linux have no word breaker she can call, so
        // their lines break between letters. A Thai or Lao line never breaks before a vowel or tone mark, or a vowel that
        // follows its letter, and never after a vowel written before its letter. Every script keeps each letter with its marks,
        // and with the next letter after a sign that joins them (a virama, or Khmer's coeng), and a Burmese line never breaks
        // before ါ, ာ or း (.NET counts them as letters of their own) or a letter that ends the syllable before it. Windows
        // breaks between words.
        internal static bool[] Letters(string word) { return LookShared.Letters(word); }

        // The longest start of a word with Thai, Lao, Khmer or Burmese in it that ends where a line may break and fits in that many columns.
        internal static string Fill(string word, int columns) { return LookShared.Fill(word, columns, Letters, Span); }

        // Lines by columns, so Chinese, Japanese and Korean fit the bubble too. They have no spaces to break at, so a run of
        // them fills the rest of a line and carries on below, the way they're written. Thai, Lao, Khmer and Burmese do the
        // same. Other words only break when they're longer than a whole line.
        internal static List<string> Wrap(string text, int columns) { return LookShared.Wrap(text, columns, Letters, Span); }

        // How much of each line shows once `revealed` characters of the text are out. A break between words used up spaces,
        // which count as revealed too; a word or a run of Chinese broken across lines used none.
        internal static int[] Takes(List<string> lines, string text, int revealed) { return LookShared.Takes(lines, text, revealed); }

        // On KDE an active full-screen window, like a game, goes over every "keep above" window, so she'd vanish under it.
        // Windows keeps her over games, so here her windows say they're critical notifications: KWin keeps those over a
        // full-screen window, where they stay put and still take clicks and typing. On only with Always on top, and only on
        // KDE, since other desktops may not let a notification take the keyboard.
        internal static bool OverGames;

        internal static void AboveGames(Window window)
        {
            if (!OverGames || !OperatingSystem.IsLinux() || (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").IndexOf("KDE", StringComparison.OrdinalIgnoreCase) < 0) return;
            try
            {
                IPlatformHandle handle = window.TryGetPlatformHandle();
                if (handle == null) return;
                IntPtr display = XOpenDisplay(IntPtr.Zero);
                if (display == IntPtr.Zero) return;
                IntPtr[] kinds = { XInternAtom(display, "_KDE_NET_WM_WINDOW_TYPE_CRITICAL_NOTIFICATION", false), XInternAtom(display, "_NET_WM_WINDOW_TYPE_NOTIFICATION", false) };
                XChangeProperty(display, handle.Handle, XInternAtom(display, "_NET_WM_WINDOW_TYPE", false), XInternAtom(display, "ATOM", false), 32, 0, kinds, kinds.Length);
                XFlush(display);
                XCloseDisplay(display);
            }
            catch (Exception) { }
        }

        [System.Runtime.InteropServices.DllImport("libX11.so.6")] private static extern IntPtr XOpenDisplay(IntPtr name);
        [System.Runtime.InteropServices.DllImport("libX11.so.6")] private static extern int XCloseDisplay(IntPtr display);
        [System.Runtime.InteropServices.DllImport("libX11.so.6")] private static extern int XFlush(IntPtr display);
        [System.Runtime.InteropServices.DllImport("libX11.so.6")] private static extern IntPtr XInternAtom(IntPtr display, string name, bool onlyIfExists);
        [System.Runtime.InteropServices.DllImport("libX11.so.6")] private static extern int XChangeProperty(IntPtr display, IntPtr window, IntPtr property, IntPtr type, int format, int mode, IntPtr[] data, int count);

        internal static void Position(Window window, PixelPoint position, HyprlandDisplayMap target = null, long sequence = 0, long sourceAt = 0, PixelSize? replySize = null)
        {
            if (!NativeSurface.TryMove(window, position, target, sequence, sourceAt, replySize)) window.Position = position;
        }

        internal static void Overlay(Window window, string title)
        {
            AboveGames(window);
            window.Title = title;
            window.WindowDecorations = WindowDecorations.None;
            window.Background = Brushes.Transparent;
            window.TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            window.Topmost = true;
            window.ShowInTaskbar = false;
            window.CanResize = false;
            window.ShowActivated = false;
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            NativeSurface.Register(window, window is Typer ? NativeSurfaceRole.Composer : NativeSurfaceRole.Passive,
                acceptsInput: window is not HerCursor && window is not ControlGlow);
        }

        // Linux forgets a window is on top once it hides, and setting Topmost to true again does nothing when it already is,
        // so a window that's back asks for it afresh (super-cr4SH's fix). Only while it should be: with Always on top off it
        // stays an ordinary window.
        internal static void OnTopAgain(Window window)
        {
            if (!window.Topmost) return;
            window.Topmost = false;
            window.Topmost = true;
        }

        internal static void HideOnClose(Window window, Action hide)
        {
            window.Closing += (_, e) =>
            {
                if (e.IsProgrammatic || e.CloseReason != WindowCloseReason.WindowClosing) return;
                e.Cancel = true;
                hide();
            };
        }
    }
}
