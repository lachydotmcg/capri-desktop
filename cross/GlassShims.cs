using System;
using System.Diagnostics;
using System.IO;

namespace System.Windows.Forms
{
    [Flags]
    internal enum Keys
    {
        None = 0,
        Back = 8,
        Tab = 9,
        Enter = 13,
        Escape = 27,
        Space = 32,
        PageUp = 33,
        PageDown = 34,
        End = 35,
        Home = 36,
        Left = 37,
        Up = 38,
        Right = 39,
        Down = 40,
        Delete = 46,
        D0 = 48, D1 = 49, D2 = 50, D3 = 51, D4 = 52, D5 = 53, D6 = 54, D7 = 55, D8 = 56, D9 = 57,
        A = 65, B = 66, C = 67, D = 68, E = 69, F = 70, G = 71, H = 72, I = 73, J = 74, K = 75, L = 76, M = 77,
        N = 78, O = 79, P = 80, Q = 81, R = 82, S = 83, T = 84, U = 85, V = 86, W = 87, X = 88, Y = 89, Z = 90,
        NumPad0 = 96, NumPad1 = 97, NumPad2 = 98, NumPad3 = 99, NumPad4 = 100, NumPad5 = 101, NumPad6 = 102, NumPad7 = 103, NumPad8 = 104, NumPad9 = 105,
        Add = 107,
        Subtract = 109,
        F1 = 112,
        Oemplus = 187,
        OemMinus = 189,
        KeyCode = 0xFFFF,
        Shift = 0x10000,
        Control = 0x20000,
        Alt = 0x40000
    }

    internal sealed class Cursor
    {
    }

    internal static class Cursors
    {
        internal static readonly Cursor Hand = new Cursor();
    }

    internal static class Clipboard
    {
        internal static void SetText(string text)
        {
            try
            {
                using (Process copy = Process.Start(new ProcessStartInfo("wl-copy") { RedirectStandardInput = true, UseShellExecute = false }))
                {
                    copy.StandardInput.Write(text ?? "");
                    copy.StandardInput.Close();
                    copy.WaitForExit(1000);
                }
            }
            catch (Exception) { }
        }

        internal static string GetText()
        {
            try
            {
                using (Process paste = Process.Start(new ProcessStartInfo("wl-paste", "-n") { RedirectStandardOutput = true, UseShellExecute = false }))
                {
                    string text = paste.StandardOutput.ReadToEnd();
                    paste.WaitForExit(1000);
                    return text ?? "";
                }
            }
            catch (Exception) { return ""; }
        }

        internal static bool ContainsText() { return GetText().Length > 0; }
    }
}

namespace CapriDesktop
{
    internal sealed class GlassBitmap : IDisposable
    {
        internal SkiaSharp.SKBitmap Picture;

        internal GlassBitmap(Stream stream) { Picture = SkiaSharp.SKBitmap.Decode(stream); if (Picture == null) throw new ArgumentException("Not a picture."); }

        internal GlassBitmap(GlassBitmap other) { Picture = other.Picture == null ? null : other.Picture.Copy(); }

        internal GlassBitmap(SkiaSharp.SKBitmap picture) { Picture = picture; }

        internal GlassBitmap(int width, int height) { Picture = new SkiaSharp.SKBitmap(Math.Max(1, width), Math.Max(1, height), SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul); }

        internal void RotateFlip(RotateFlipType kind)
        {
            if (Picture == null || kind != RotateFlipType.RotateNoneFlipX) return;
            SkiaSharp.SKBitmap flipped = new SkiaSharp.SKBitmap(Picture.Info);
            using (SkiaSharp.SKCanvas canvas = new SkiaSharp.SKCanvas(flipped))
            {
                canvas.Clear(SkiaSharp.SKColors.Transparent);
                canvas.Scale(-1, 1, Picture.Width / 2f, 0);
                canvas.DrawBitmap(Picture, 0, 0);
            }
            Picture.Dispose();
            Picture = flipped;
        }

        internal int Width { get { return Picture == null ? 0 : Picture.Width; } }
        internal int Height { get { return Picture == null ? 0 : Picture.Height; } }

        public void Dispose()
        {
            if (Picture != null) Picture.Dispose();
            Picture = null;
        }
    }

    internal abstract class GlassTextProbe : GlassCanvas
    {
        internal abstract void Fit(string text, System.Drawing.RectangleF box, float width);
    }

    internal static class GlassSound
    {
        private static readonly System.Collections.Generic.Dictionary<string, short[]> cues = new System.Collections.Generic.Dictionary<string, short[]>(StringComparer.Ordinal);
        private static readonly System.Collections.Generic.Dictionary<string, long> last = new System.Collections.Generic.Dictionary<string, long>(StringComparer.Ordinal);
        internal static volatile bool Off;

        internal static void Play(PointsMoment moment, double now) { if (moment != null) moment.Sound(now, Play); }

        internal static void Play(string cue)
        {
            Action<short[]> output = Sfx.Out;
            if (Off || Sfx.Level <= 0 || output == null || string.IsNullOrEmpty(cue) || Program.Smoke != null) return;
            short[] samples;
            lock (cues)
            {
                long now = Environment.TickCount64;
                long then;
                if (last.TryGetValue(cue, out then) && now - then < 35) return;
                last[cue] = now;
                if (!cues.TryGetValue(cue, out samples)) cues[cue] = samples = Load(cue);
            }
            if (samples != null && samples.Length > 0) output(samples);
        }

        private static short[] Load(string cue)
        {
            using (Stream stream = typeof(GlassSound).Assembly.GetManifestResourceStream("Capri.Sfx." + cue + ".wav"))
            {
                if (stream == null) return null;
                using (MemoryStream bytes = new MemoryStream())
                {
                    stream.CopyTo(bytes);
                    int rate;
                    short[] pcm = Voice.Samples(bytes.ToArray(), out rate);
                    if (pcm == null) return null;
                    return rate == Sfx.Rate ? pcm : null;
                }
            }
        }
    }

    internal static class GlassClock
    {
        private static readonly Stopwatch time = Stopwatch.StartNew();
        internal static double Now { get { return time.Elapsed.TotalMilliseconds; } }
    }

    internal enum GlassCapriCrop { Card, Portrait }
    internal enum RotateFlipType { RotateNoneFlipNone = 0, Rotate90FlipNone = 1, Rotate180FlipNone = 2, Rotate270FlipNone = 3, RotateNoneFlipX = 4 }

    internal sealed class HoloCallView
    {
        internal bool Listening, Thinking, Speaking;
        internal double Level;
        internal string Caption;
        internal int Mouth = -1;
        internal TimeSpan Elapsed;

        internal static bool Flap(double time)
        {
            int beat = (int)Math.Floor(time * 7.5);
            return beat % 5 != 3 && beat % 2 == 0 || beat % 7 == 1;
        }

        internal static string StatusOf(HoloCallView view)
        {
            if (view.Speaking) return "SPEAKING";
            if (view.Thinking) return "THINKING";
            if (view.Listening) return "LISTENING";
            return "ON CALL";
        }
    }

    internal interface IGlassPaced
    {
        int Pace(double now);
    }

    internal sealed class HoloView
    {
    }
}
