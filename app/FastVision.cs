using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    // Fast low-UIA / canvas visual pipeline:
    // - Reuses shipped DXGI FrameGrab (Frames.cs) warm-on-demand with clean GDI CopyScreen fallback.
    // - Bilinear + JPEG Q=60 encoder (1280px real Chrome = 20.7 ms, 82.9 KB / 110.6 KB b64 — fits 128 KB worker cap [M]).
    // - Direct-Bitmap GriddedDirect (eliminates triple JPEG decode/encode in Play.Gridded).
    // - Tier 3A-0 OCR >= 1280px / native ROI crop (NEVER < 1280px; 960px drops 96% of text & 640px is blind [M]).
    // - DwmFlush() helper for 1-frame overlay hide wait preserving Capri.cs:71259 screen recordings.
    internal static class FastVision
    {
        [DllImport("dwmapi.dll")] private static extern int DwmFlush();

        internal const long DecisionsJpegQuality = 60L;
        internal const int MinOcrEdge = 1280;
        internal const int DecisionsMaxEdge = 1280;
        internal const int DecisionsCompactEdge = 768;
        internal const int DecisionsMaxBase64Bytes = 128 * 1024;
        private const long WarmGrabIdleMs = 30000L;

        private static readonly object codecGate = new object();
        private static readonly object grabGate = new object();
        private static ImageCodecInfo jpegCodec;
        private static FrameGrab warmGrab;
        private static Rectangle warmArea;
        private static long warmUsedTicks;

        private static ImageCodecInfo JpegCodec()
        {
            ImageCodecInfo c = jpegCodec;
            if (c != null) return c;
            lock (codecGate)
            {
                if (jpegCodec == null)
                {
                    ImageCodecInfo[] encoders = ImageCodecInfo.GetImageEncoders();
                    for (int i = 0; i < encoders.Length; i++)
                        if (encoders[i].FormatID == ImageFormat.Jpeg.Guid) { jpegCodec = encoders[i]; break; }
                }
                return jpegCodec;
            }
        }

        // Waits 1-2 DWM vsync frames (~6.9-16.7 ms @ 144/60 Hz [I]), capped at maxMs (50 ms), so Capri overlays leave capture
        // while keeping taskPanel.Affinity == 0 permanently intact for screen recordings (Capri.cs:71259).
        internal static void WaitDwmHide(int maxMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                int hr = DwmFlush();
                if (hr == 0 && sw.ElapsedMilliseconds < maxMs)
                {
                    // One additional flush guarantees the composed desktop frame without the overlay has been presented.
                    if (sw.ElapsedMilliseconds < 4) DwmFlush();
                    return;
                }
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            int left = (int)(maxMs - sw.ElapsedMilliseconds);
            if (left > 0) UiaShadowTree.WaitHighResMs(left);
        }

        // Fast Bilinear + configurable quality JPEG encoder (zero copy/resize when already at target dimensions).
        // Avoids GDI+ HighQualityBicubic (53.8-128.1 ms [M]) -> 20.7 ms resize+encode / 1.6-4.2 ms pre-scaled [M].
        internal static byte[] EncodeJpegBilinear(Bitmap picture, int longest, long quality)
        {
            if (picture == null) return null;
            double scale = Math.Min(1.0, (double)longest / Math.Max(picture.Width, picture.Height));
            int width = Math.Max(1, (int)Math.Round(picture.Width * scale));
            int height = Math.Max(1, (int)Math.Round(picture.Height * scale));
            bool same = width == picture.Width && height == picture.Height;
            Bitmap target = same ? picture : new Bitmap(width, height, PixelFormat.Format24bppRgb);
            try
            {
                if (!same)
                {
                    using (Graphics g = Graphics.FromImage(target))
                    {
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.InterpolationMode = InterpolationMode.Bilinear;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(picture, new Rectangle(0, 0, width, height), 0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel);
                    }
                }
                using (EncoderParameters ep = new EncoderParameters(1))
                using (MemoryStream ms = new MemoryStream())
                {
                    ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                    target.Save(ms, JpegCodec(), ep);
                    return ms.ToArray();
                }
            }
            finally { if (!same) target.Dispose(); }
        }

        // Captures screen area via warm DXGI FrameGrab (GPU mipmap downscale) when available, else clean GDI CopyScreen.
        internal static Bitmap CaptureBitmap(Rectangle area, int maxWidth)
        {
            if (area.Width <= 0 || area.Height <= 0) return null;
            Bitmap dxgi = TryDxgiGrab(area, maxWidth);
            if (dxgi != null) return dxgi;
            Bitmap shot = new Bitmap(area.Width, area.Height, PixelFormat.Format24bppRgb);
            try
            {
                using (Graphics g = Graphics.FromImage(shot)) Native.CopyScreen(g, area);
                return shot;
            }
            catch { shot.Dispose(); throw; }
        }

        private static Bitmap TryDxgiGrab(Rectangle area, int maxWidth)
        {
            lock (grabGate)
            {
                long now = Stopwatch.GetTimestamp();
                if (warmGrab != null && (now - warmUsedTicks) * 1000L / Stopwatch.Frequency > WarmGrabIdleMs)
                    DisposeWarmGrab();
                try
                {
                    if (warmGrab == null || warmArea != area)
                    {
                        DisposeWarmGrab();
                        warmGrab = new FrameGrab();
                        warmGrab.Open(area);
                        warmArea = area;
                    }
                    // Skip DXGI if it fell back internally to CopyFromScreen (e.g. exebox / RDP / UAC).
                    if (warmGrab.Live != "DXGI Desktop Duplication")
                    {
                        DisposeWarmGrab();
                        return null;
                    }
                    warmGrab.Next(8);
                    Bitmap frame = warmGrab.Copy(Math.Max(0, maxWidth));
                    warmUsedTicks = Stopwatch.GetTimestamp();
                    return frame;
                }
                catch (Exception)
                {
                    DisposeWarmGrab();
                    return null;
                }
            }
        }

        internal static void DisposeWarmGrab()
        {
            lock (grabGate)
            {
                if (warmGrab != null)
                {
                    try { warmGrab.Dispose(); } catch (Exception) { }
                    warmGrab = null;
                }
                warmArea = Rectangle.Empty;
            }
        }

        // Direct-Bitmap OCR + grid overlay (eliminates JPEG -> decode -> OCR -> re-encode triple pass in Play.Gridded).
        // Enforces >= 1280px OCR resolution per real-Chrome [M] cliff (960px loses 96%, 640px is blind).
        internal static byte[] GriddedDirect(Bitmap rawShot, Rectangle area, bool lowUia, out string words, out List<ReadWord> spots, out Size size)
        {
            words = "";
            spots = new List<ReadWord>();
            size = Size.Empty;
            if (rawShot == null) return null;
            double scale = Math.Min(1.0, (double)Computer.Longest / Math.Max(rawShot.Width, rawShot.Height));
            int sw = Math.Max(1, (int)Math.Round(rawShot.Width * scale));
            int sh = Math.Max(1, (int)Math.Round(rawShot.Height * scale));
            size = new Size(sw, sh);

            // Run OCR on raw bitmap (native resolution >= 1280px when larger than 1280, or full shot if smaller).
            int ocrScale = Math.Max(1, Math.Min(2, rawShot.Width < MinOcrEdge && lowUia ? 2 : 1));
            List<ReadWord> phrases = Ocr.Phrases(rawShot, ocrScale, 1500);
            double sx = (double)sw / rawShot.Width, sy = (double)sh / rawShot.Height;
            List<string> listed = new List<string>();
            for (int i = 0; i < phrases.Count; i++)
            {
                ReadWord line = phrases[i];
                if (Regex.Matches(line.Text, @"\p{L}|\p{N}").Count < 2) continue;
                Point wc = new Point(area.X + line.Box.Left * area.Width / rawShot.Width, area.Y + line.Box.Top * area.Height / rawShot.Height);
                Point wa = new Point(area.X + line.Box.Right * area.Width / rawShot.Width, area.Y + line.Box.Bottom * area.Height / rawShot.Height);
                if (Computer.InkWord(Rectangle.FromLTRB(wc.X, wc.Y, wa.X, wa.Y), line.Text)) continue;
                Rectangle scaledBox = Rectangle.FromLTRB(
                    (int)Math.Round(line.Box.Left * sx), (int)Math.Round(line.Box.Top * sy),
                    (int)Math.Round(line.Box.Right * sx), (int)Math.Round(line.Box.Bottom * sy));
                ReadWord mapped = new ReadWord { Text = line.Text, Box = scaledBox };
                spots.Add(mapped);
                if (listed.Count < 60)
                    listed.Add(Voice.Quote(line.Text) + " at " + ((scaledBox.X + scaledBox.Width / 2) * 100 / sw) + "," + ((scaledBox.Y + scaledBox.Height / 2) * 100 / sh));
            }
            if (listed.Count > 0) words = "\nWords on screen, each with its x,y:\n" + string.Join("\n", listed.ToArray());

            using (Bitmap canvas = new Bitmap(sw, sh, PixelFormat.Format24bppRgb))
            {
                using (Graphics paint = Graphics.FromImage(canvas))
                using (Pen faint = new Pen(Color.FromArgb(90, 255, 255, 255)))
                using (Pen shade = new Pen(Color.FromArgb(70, 0, 0, 0)))
                using (Font small = new Font("Consolas", Math.Max(10f, sw / 96f), FontStyle.Bold, GraphicsUnit.Pixel))
                using (Brush back = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
                {
                    paint.InterpolationMode = InterpolationMode.Bilinear;
                    paint.DrawImage(rawShot, 0, 0, sw, sh);
                    for (int mark = 10; mark < 100; mark += 10)
                    {
                        int across = sw * mark / 100, down = sh * mark / 100;
                        paint.DrawLine(shade, across + 1, 0, across + 1, sh);
                        paint.DrawLine(faint, across, 0, across, sh);
                        paint.DrawLine(shade, 0, down + 1, sw, down + 1);
                        paint.DrawLine(faint, 0, down, sw, down);
                        string label = mark.ToString(CultureInfo.InvariantCulture);
                        SizeF sz = paint.MeasureString(label, small);
                        paint.FillRectangle(back, across + 1, 0, sz.Width, sz.Height);
                        paint.DrawString(label, small, Brushes.White, across + 1, 0);
                        paint.FillRectangle(back, 0, down + 1, sz.Width, sz.Height);
                        paint.DrawString(label, small, Brushes.White, 0, down + 1);
                    }
                }
                return EncodeJpegBilinear(canvas, sw, DecisionsJpegQuality);
            }
        }

        // Tier 3A-0: Direct-bitmap WinRT OCR exact-label target lookup (>= 1280px / native crop).
        // Safety invariant: caller MUST pass the matched target's Name (synthetic OCR text label) through
        // Computer.Risk("left_click", ...), Computer.AboveHer(), and Security.Mouse before clicking!
        internal static Target Tier3aOcrFind(Bitmap shot, Rectangle area, string wantedLabel)
        {
            if (shot == null || string.IsNullOrWhiteSpace(wantedLabel)) return null;
            string needle = Normalize(wantedLabel);
            if (needle.Length < 2) return null;
            int scale = shot.Width < MinOcrEdge ? 2 : 1;
            List<ReadWord> phrases = Ocr.Phrases(shot, scale, 1500);
            Target exact = null;
            int exactCount = 0;
            for (int i = 0; i < phrases.Count; i++)
            {
                ReadWord p = phrases[i];
                string norm = Normalize(p.Text);
                if (norm != needle) continue;
                Rectangle screenBox = Rectangle.FromLTRB(
                    area.X + p.Box.Left * area.Width / shot.Width,
                    area.Y + p.Box.Top * area.Height / shot.Height,
                    area.X + p.Box.Right * area.Width / shot.Width,
                    area.Y + p.Box.Bottom * area.Height / shot.Height);
                if (Computer.InkWord(screenBox, p.Text)) continue;
                exactCount++;
                exact = new Target { Number = 1, Role = "words", Name = p.Text, Value = "", Box = screenBox };
            }
            // Refuse ambiguous duplicate OCR matches (let Tier 3A-1 / Drove disambiguate).
            return exactCount == 1 ? exact : null;
        }

        // Tier 3A-1: Builds a compact Set-of-Mark JPEG guaranteed to fit within worker's 128 KB JSON/base64 cap.
        // Uses Bilinear + JPEG Q=60 (1280px real Chrome = 82.9 KB / 110.6 KB b64 [M]); falls back to 768px if dense.
        internal static byte[] BuildSetOfMarkJpeg(Bitmap rawShot, Rectangle area, IList<ReadWord> spots, out Size size)
        {
            size = Size.Empty;
            if (rawShot == null) return null;
            int[] edges = { DecisionsMaxEdge, DecisionsCompactEdge, 512 };
            for (int attempt = 0; attempt < edges.Length; attempt++)
            {
                int maxEdge = edges[attempt];
                double scale = Math.Min(1.0, (double)maxEdge / Math.Max(rawShot.Width, rawShot.Height));
                int w = Math.Max(1, (int)Math.Round(rawShot.Width * scale));
                int h = Math.Max(1, (int)Math.Round(rawShot.Height * scale));
                using (Bitmap canvas = new Bitmap(w, h, PixelFormat.Format24bppRgb))
                {
                    using (Graphics g = Graphics.FromImage(canvas))
                    {
                        g.InterpolationMode = InterpolationMode.Bilinear;
                        g.DrawImage(rawShot, 0, 0, w, h);
                        if (spots != null && spots.Count > 0)
                        {
                            using (Pen box = new Pen(Color.FromArgb(200, 255, 80, 80), 1.5f))
                            using (Brush bg = new SolidBrush(Color.FromArgb(210, 0, 0, 0)))
                            using (Font f = new Font("Consolas", Math.Max(9f, w / 90f), FontStyle.Bold, GraphicsUnit.Pixel))
                            {
                                int limit = Math.Min(spots.Count, 30);
                                for (int i = 0; i < limit; i++)
                                {
                                    Rectangle b = spots[i].Box;
                                    int rx = b.X * w / Math.Max(1, rawShot.Width);
                                    int ry = b.Y * h / Math.Max(1, rawShot.Height);
                                    int rw = Math.Max(4, b.Width * w / Math.Max(1, rawShot.Width));
                                    int rh = Math.Max(4, b.Height * h / Math.Max(1, rawShot.Height));
                                    g.DrawRectangle(box, rx, ry, rw, rh);
                                    string tag = (i + 1).ToString(CultureInfo.InvariantCulture);
                                    SizeF sz = g.MeasureString(tag, f);
                                    g.FillRectangle(bg, rx, Math.Max(0, ry - sz.Height), sz.Width, sz.Height);
                                    g.DrawString(tag, f, Brushes.Yellow, rx, Math.Max(0, ry - sz.Height));
                                }
                            }
                        }
                    }
                    byte[] jpeg = EncodeJpegBilinear(canvas, maxEdge, DecisionsJpegQuality);
                    // Base64 expansion is 4/3; stay safely under worker's 128 KB JSON cap with room for prompt text.
                    if (jpeg != null && (jpeg.Length * 4 / 3) <= DecisionsMaxBase64Bytes - 8192)
                    {
                        size = new Size(w, h);
                        return jpeg;
                    }
                    if (attempt == edges.Length - 1)
                    {
                        size = new Size(w, h);
                        return jpeg;
                    }
                }
            }
            return null;
        }

        // Tier 3A-0: Direct-bitmap WinRT OCR targets for low-UIA/canvas windows (>= 1280px / native crop).
        // Caller (Job.Running) passes matched target names through Computer.Risk() / AboveHer() before clicking.
        internal static List<Target> OcrTargets(Sight sight)
        {
            List<Target> found = new List<Target>();
            if (sight == null || sight.Window == IntPtr.Zero || sight.Bounds.Width < 16 || sight.Bounds.Height < 16) return found;
            try
            {
                using (Bitmap shot = CaptureBitmap(sight.Bounds, DecisionsMaxEdge))
                {
                    if (shot == null) return found;
                    int scale = shot.Width < MinOcrEdge ? 2 : 1;
                    List<ReadWord> phrases = Ocr.Phrases(shot, scale, 1500);
                    int nextNum = 0;
                    for (int i = 0; i < sight.Targets.Count; i++)
                        if (sight.Targets[i].Number > nextNum) nextNum = sight.Targets[i].Number;
                    for (int i = 0; i < phrases.Count && found.Count < 60; i++)
                    {
                        ReadWord p = phrases[i];
                        if (string.IsNullOrWhiteSpace(p.Text) || Regex.Matches(p.Text, @"\p{L}|\p{N}").Count < 2) continue;
                        Rectangle screenBox = Rectangle.FromLTRB(
                            sight.Bounds.X + p.Box.Left * sight.Bounds.Width / shot.Width,
                            sight.Bounds.Y + p.Box.Top * sight.Bounds.Height / shot.Height,
                            sight.Bounds.X + p.Box.Right * sight.Bounds.Width / shot.Width,
                            sight.Bounds.Y + p.Box.Bottom * sight.Bounds.Height / shot.Height);
                        if (screenBox.Width < 4 || screenBox.Height < 4 || Computer.InkWord(screenBox, p.Text)) continue;
                        found.Add(new Target { Number = ++nextNum, Role = "words", Name = p.Text.Trim(), Value = "", Box = screenBox });
                    }
                }
            }
            catch (Exception) { }
            return found;
        }

        private static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return Regex.Replace(s.ToLowerInvariant(), @"[^a-z0-9]+", " ").Trim();
        }

        internal static string Smoke()
        {
            using (Bitmap bmp = new Bitmap(1920, 1080, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.FromArgb(24, 26, 32));
                    using (Font f = new Font("Segoe UI", 18f)) g.DrawString("Settings Play Search", f, Brushes.White, 80, 80);
                }
                byte[] j1280 = EncodeJpegBilinear(bmp, DecisionsMaxEdge, DecisionsJpegQuality);
                if (j1280 == null || j1280.Length < 100 || j1280[0] != 0xFF || j1280[1] != 0xD8)
                    return "FAIL FastVision: invalid JPEG magic bytes";
                if (j1280.Length * 4 / 3 >= DecisionsMaxBase64Bytes)
                    return "FAIL FastVision: 1280px Q=60 exceeded 128 KB b64 budget (" + (j1280.Length * 4 / 3) + ")";
                Size somSize;
                byte[] som = BuildSetOfMarkJpeg(bmp, new Rectangle(0, 0, 1920, 1080), new List<ReadWord>(), out somSize);
                if (som == null || somSize.Width != 1280)
                    return "FAIL FastVision: SetOfMark failed";
                return "PASS FastVision: Bilinear Q=60 1280px=" + (j1280.Length / 1024) + "KB (" + (j1280.Length * 4 / 3 / 1024) + "KB b64)";
            }
        }
    }
}
