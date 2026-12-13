using System;
using System.Collections.Generic;
using System.Diagnostics;
#if !CROSS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
#endif
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
#if !CROSS
using System.Windows.Forms;
#endif

namespace CapriDesktop
{
    internal static class GifShelf
    {
        internal const int Most = 60, Longest = 40, MostFrames = 300, MostSide = 4096, Listed = 30;
        internal const long MostBytes = 8L * 1024 * 1024;
        internal const double Rest = 45;
        internal const string Where = "Mainframe > Settings > HABITS > Her GIFs";
        internal const string Empty = "You haven't saved any GIFs for me yet. Add some in " + Where + ".";
        internal const string Again = "I just sent a GIF, so I'll hold off on another one for a bit.";
        internal const string OnPhone = "My GIFs play in my speech bubble on your PC screen, so I can't send one to your phone.";
        internal const string OnHolocall = "I'm on a Holocall right now, so there's no speech bubble for a GIF to show in.";
        internal const string Away = "I'm hidden right now, so there's nowhere for a GIF to show.";
        internal const string Docked = "I'm in Gaming Mode's HUD right now, so I won't cover your game with a GIF.";
        internal static string Folder;
        internal static Func<double> Now = delegate { return Clock.Elapsed.TotalSeconds; };
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static readonly object gate = new object();
        private static readonly Random random = new Random();
        private static readonly Regex Reserved = new Regex(@"\A(?:con|prn|aux|nul|com[0-9]|lpt[0-9])\z", RegexOptions.IgnoreCase);
        private static readonly Regex AnyOne = new Regex(@"\A(?:random|any|anything|any one|whatever|surprise me|you pick|your pick)\z", RegexOptions.IgnoreCase);
        private static double sent = double.NegativeInfinity;

        internal static List<string> Names()
        {
            List<string> names = new List<string>();
            string folder = Folder;
            if (string.IsNullOrEmpty(folder)) return names;
            try
            {
                if (!Directory.Exists(folder)) return names;
                foreach (string file in Directory.GetFiles(folder, "*.gif"))
                    if (string.Equals(Path.GetExtension(file), ".gif", StringComparison.OrdinalIgnoreCase)) names.Add(Path.GetFileNameWithoutExtension(file));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        internal static string PathOf(string name)
        {
            string folder = Folder;
            foreach (string kept in Names())
                if (string.Equals(kept, name, StringComparison.OrdinalIgnoreCase)) return Path.Combine(folder, kept + ".gif");
            return null;
        }

        internal static string Clean(string name)
        {
            StringBuilder kept = new StringBuilder();
            foreach (char c in (name ?? "").Normalize(NormalizationForm.FormC))
                kept.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '\'' ? c : ' ');
            string clean = Regex.Replace(kept.ToString(), @"\s+", " ").Trim(' ', '-', '_', '\'');
            if (clean.Length > Longest) clean = clean.Substring(0, Longest).TrimEnd(' ', '-', '_', '\'');
            if (clean.Length == 0) clean = "gif";
            if (Reserved.IsMatch(clean)) clean += " gif";
            return clean;
        }

        private static string Unique(string name, string except)
        {
            List<string> taken = Names();
            string tried = name;
            for (int n = 2; Taken(taken, tried, except); n++)
            {
                string tail = " " + n;
                tried = name.Substring(0, Math.Min(name.Length, Longest - tail.Length)).TrimEnd(' ', '-', '_', '\'') + tail;
            }
            return tried;
        }

        private static bool Taken(List<string> names, string name, string except)
        {
            foreach (string kept in names)
                if (string.Equals(kept, name, StringComparison.OrdinalIgnoreCase) && !string.Equals(kept, except, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

#if CROSS
        internal static string Check(byte[] bytes, string shown)
        {
            if (bytes.LongLength > MostBytes) return shown + " is over 8 MB.";
            string magic = bytes.Length < 6 ? "" : Encoding.ASCII.GetString(bytes, 0, 6);
            if (magic != "GIF87a" && magic != "GIF89a") return shown + " isn't a GIF.";
            using (SkiaSharp.SKCodec codec = SkiaSharp.SKCodec.Create(new MemoryStream(bytes, false)))
            {
                if (codec == null || codec.EncodedFormat != SkiaSharp.SKEncodedImageFormat.Gif) return shown + " is a broken GIF.";
                if (codec.Info.Width > MostSide || codec.Info.Height > MostSide) return shown + " is over " + MostSide + " pixels across.";
                if (Math.Max(1, codec.FrameCount) > MostFrames) return shown + " has over " + MostFrames + " frames.";
            }
            return null;
        }
#else
        internal static int FrameCount(Image image)
        {
            foreach (Guid dimension in image.FrameDimensionsList)
                if (dimension == FrameDimension.Time.Guid) return Math.Max(1, image.GetFrameCount(FrameDimension.Time));
            return 1;
        }

        internal static string Check(byte[] bytes, string shown)
        {
            if (bytes.LongLength > MostBytes) return shown + " is over 8 MB.";
            string magic = bytes.Length < 6 ? "" : Encoding.ASCII.GetString(bytes, 0, 6);
            if (magic != "GIF87a" && magic != "GIF89a") return shown + " isn't a GIF.";
            try
            {
                using (MemoryStream stream = new MemoryStream(bytes, false))
                using (Image image = Image.FromStream(stream, false, true))
                {
                    if (!image.RawFormat.Equals(ImageFormat.Gif)) return shown + " isn't a GIF.";
                    if (image.Width > MostSide || image.Height > MostSide) return shown + " is over " + MostSide + " pixels across.";
                    if (FrameCount(image) > MostFrames) return shown + " has over " + MostFrames + " frames.";
                }
            }
            catch (ArgumentException) { return shown + " is a broken GIF."; }
            catch (OutOfMemoryException) { return shown + " is a broken GIF."; }
            catch (ExternalException) { return shown + " is a broken GIF."; }
            return null;
        }
#endif

        private static string Read(string file, out byte[] bytes)
        {
            bytes = null;
            string shown = Path.GetFileName(file ?? "");
            try
            {
                FileInfo info = new FileInfo(file);
                if (!info.Exists) return "Couldn't find " + shown + ".";
                if (info.Length > MostBytes) return shown + " is over 8 MB.";
                bytes = File.ReadAllBytes(file);
                return Check(bytes, shown);
            }
            catch (IOException) { return "Couldn't read " + shown + "."; }
            catch (UnauthorizedAccessException) { return "Couldn't read " + shown + "."; }
            catch (ArgumentException) { return "Couldn't read " + shown + "."; }
            catch (NotSupportedException) { return "Couldn't read " + shown + "."; }
        }

        internal static string Add(string file, string name, out string kept)
        {
            kept = null;
            string folder = Folder;
            if (string.IsNullOrEmpty(folder)) return "Her GIF shelf isn't ready yet.";
            byte[] bytes;
            string problem = Read(file, out bytes);
            if (problem != null) return problem;
            lock (gate)
            {
                if (Names().Count >= Most) return "Her shelf is full at " + Most + " GIFs. Remove one to add another.";
                string wanted = Unique(Clean(string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(file) : name), null);
                string target = Path.Combine(folder, wanted + ".gif");
                bool made = false;
                try
                {
                    Directory.CreateDirectory(folder);
                    using (FileStream output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        made = true;
                        output.Write(bytes, 0, bytes.Length);
                    }
                }
                catch (Exception error)
                {
                    if (!(error is IOException) && !(error is UnauthorizedAccessException)) throw;
                    if (made) try { File.Delete(target); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    return "Couldn't save " + Path.GetFileName(file) + ".";
                }
                kept = wanted;
                return null;
            }
        }

        internal static string Rename(string name, string to, out string kept)
        {
            kept = null;
            if (string.IsNullOrWhiteSpace(to)) return "Give it a name first.";
            lock (gate)
            {
                string from = PathOf(name);
                if (from == null) return "There's no GIF called \"" + Cut(name) + "\" any more.";
                string current = Path.GetFileNameWithoutExtension(from);
                string wanted = Unique(Clean(to), current);
                if (wanted == current) { kept = current; return null; }
                try { File.Move(from, Path.Combine(Path.GetDirectoryName(from), wanted + ".gif")); }
                catch (IOException) { return "Couldn't rename \"" + current + "\"."; }
                catch (UnauthorizedAccessException) { return "Couldn't rename \"" + current + "\"."; }
                kept = wanted;
                return null;
            }
        }

        internal static string Remove(string name)
        {
            lock (gate)
            {
                string path = PathOf(name);
                if (path == null) return "There's no GIF called \"" + Cut(name) + "\" any more.";
                try { File.Delete(path); }
                catch (IOException) { return "Couldn't remove \"" + Cut(name) + "\"."; }
                catch (UnauthorizedAccessException) { return "Couldn't remove \"" + Cut(name) + "\"."; }
                return null;
            }
        }

        internal static string Pick(string asked, out string name)
        {
            name = null;
            List<string> names = Names();
            if (names.Count == 0) return Empty;
            lock (gate)
            {
                if (Now() - sent < Rest) return Again;
                string wanted = Regex.Replace((asked ?? "").Trim(), @"(?:\.gif|\s+gif)\s*\z", "", RegexOptions.IgnoreCase).Trim().Trim('"', '\'');
                name = wanted.Length == 0 ? null : Find(names, wanted);
                if (name != null) return null;
                if (wanted.Length > 0 && !AnyOne.IsMatch(wanted)) return "There's no GIF called \"" + Cut(wanted) + "\". Your GIFs: " + Quoted(names, Listed) + ".";
                name = names[random.Next(names.Count)];
                return null;
            }
        }

        internal static void Sent() { lock (gate) sent = Now(); }

        internal static void Rested() { lock (gate) sent = double.NegativeInfinity; }

        internal static string Note()
        {
            List<string> names = Names();
            return names.Count == 0 ? "" : "\nGIFs they saved for you to send with send_gif: " + Quoted(names, Most) + ".";
        }

        internal static string Quoted(List<string> names, int most)
        {
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < names.Count && i < most; i++) text.Append(i == 0 ? "\"" : ", \"").Append(names[i]).Append('"');
            if (names.Count > most) text.Append(" and ").Append(names.Count - most).Append(" more");
            return text.ToString();
        }

        private static string Find(List<string> names, string wanted)
        {
            foreach (string name in names) if (string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase)) return name;
            string plain = Plain(wanted);
            if (plain.Length == 0) return null;
            foreach (string name in names) if (Plain(name) == plain) return name;
            string found = null;
            foreach (string name in names)
            {
                string mine = Plain(name);
                if (!(mine.Length >= 3 && plain.Contains(mine)) && !(plain.Length >= 3 && mine.Contains(plain))) continue;
                if (found != null) return null;
                found = name;
            }
            return found;
        }

        private static string Plain(string text) { return Regex.Replace((text ?? "").ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", ""); }

        private static string Cut(string text)
        {
            string said = text ?? "";
            return said.Length > Longest ? said.Substring(0, Longest) + "..." : said;
        }
    }

#if !CROSS
    internal sealed class GifFrames : IDisposable
    {
        internal const long Budget = 48L * 1024 * 1024;
        private readonly Bitmap[] frames;
        private readonly int[] starts;
        internal readonly int Loop;
        internal readonly Size Shown;

        private GifFrames(Bitmap[] frames, int[] delays, Size shown)
        {
            this.frames = frames;
            starts = new int[delays.Length];
            int total = 0;
            for (int i = 0; i < delays.Length; i++)
            {
                starts[i] = total;
                total += delays[i];
            }
            Loop = Math.Max(1, total);
            Shown = shown;
        }

        internal int Count { get { return frames.Length; } }

        internal Bitmap Frame(int index) { return frames[index]; }

        internal int At(double seconds)
        {
            long into = (long)(Math.Max(0, seconds) * 1000) % Loop;
            int found = 0;
            for (int i = 1; i < starts.Length && starts[i] <= into; i++) found = i;
            return found;
        }

        internal static GifFrames Read(string path, Size room, float scale)
        {
            byte[] bytes;
            try { bytes = File.ReadAllBytes(path); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            return GifShelf.Check(bytes, "") == null ? Read(bytes, room, scale) : null;
        }

        internal static GifFrames Read(byte[] bytes, Size room, float scale)
        {
            Bitmap[] made = null;
            try
            {
                using (MemoryStream stream = new MemoryStream(bytes, false))
                using (Image image = Image.FromStream(stream, false, true))
                using (ImageAttributes wrap = new ImageAttributes())
                {
                    int count = GifShelf.FrameCount(image);
                    if (count > GifShelf.MostFrames) return null;
                    int[] delays = Delays(image, count);
                    float fit = Math.Min(scale, Math.Min(room.Width / (float)image.Width, room.Height / (float)image.Height));
                    Size shown = new Size(Math.Max(1, (int)Math.Round(image.Width * fit)), Math.Max(1, (int)Math.Round(image.Height * fit)));
                    double most = Math.Sqrt(Budget / 4.0 / count / ((double)shown.Width * shown.Height));
                    Size kept = most >= 1 ? shown : new Size(Math.Max(1, (int)(shown.Width * most)), Math.Max(1, (int)(shown.Height * most)));
                    wrap.SetWrapMode(WrapMode.TileFlipXY);
                    made = new Bitmap[count];
                    for (int i = 0; i < count; i++)
                    {
                        if (count > 1) image.SelectActiveFrame(FrameDimension.Time, i);
                        made[i] = new Bitmap(kept.Width, kept.Height, PixelFormat.Format32bppPArgb);
                        using (Graphics graphics = Graphics.FromImage(made[i]))
                        {
                            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            graphics.CompositingMode = CompositingMode.SourceCopy;
                            graphics.DrawImage(image, new Rectangle(Point.Empty, kept), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, wrap);
                        }
                    }
                    GifFrames read = new GifFrames(made, delays, shown);
                    made = null;
                    return read;
                }
            }
            catch (ArgumentException) { return null; }
            catch (OutOfMemoryException) { return null; }
            catch (ExternalException) { return null; }
            finally
            {
                if (made != null) foreach (Bitmap frame in made) if (frame != null) frame.Dispose();
            }
        }

        private static int[] Delays(Image image, int count)
        {
            byte[] raw = null;
            foreach (int id in image.PropertyIdList)
                if (id == 0x5100) { raw = image.GetPropertyItem(0x5100).Value; break; }
            int[] delays = new int[count];
            for (int i = 0; i < count; i++)
            {
                int hundredths = raw != null && raw.Length >= (i + 1) * 4 ? BitConverter.ToInt32(raw, i * 4) : 0;
                delays[i] = hundredths <= 0 ? 100 : (int)Math.Min(60000L, hundredths * 10L);
            }
            return delays;
        }

        public void Dispose()
        {
            foreach (Bitmap frame in frames) frame.Dispose();
        }
    }

    internal sealed partial class Companion
    {
        // A GIF waits this long for the line it was sent with, then it's let go.
        internal const double GifWaits = 30;
        private int gifTicket = -1;
        private double gifSentAt = -1;

        private string GifTool(string name)
        {
            if (remoteJobPhone != null || Hands.Phoned) return GifShelf.OnPhone;
            string picked;
            string problem = GifShelf.Pick(name, out picked);
            if (problem != null) return problem;
            float s = 1;
            string blocked = null;
            Action look = delegate { blocked = GifBlocked(); s = TalkScale(); };
            if (InvokeRequired) Invoke(look); else look();
            if (blocked != null) return blocked;
            GifFrames gif = GifFrames.Read(GifShelf.PathOf(picked) ?? "", SpeechBox.GifRoom(s), s);
            if (gif == null) return "Couldn't play \"" + picked + "\": it didn't open as a GIF.";
            try { return InvokeRequired ? (string)Invoke(new Func<GifFrames, string, string>(ShowGif), gif, picked) : ShowGif(gif, picked); }
            catch (Exception) { if (box.Gif != gif) gif.Dispose(); throw; }
        }

        private string GifBlocked() { return hidden ? GifShelf.Away : docked ? GifShelf.Docked : HoloShowing ? GifShelf.OnHolocall : null; }

        private static string PhoneTurn(Func<string, string> think, string text, bool phoned)
        {
            bool was = Hands.Phoned;
            Hands.Phoned = phoned;
            try { return think(text); }
            finally { Hands.Phoned = was; }
        }

        // The GIF goes in her bubble with the line she's working on, and plays once that line has typed out.
        private string ShowGif(GifFrames gif, string name)
        {
            string blocked = GifBlocked();
            if (blocked != null) { gif.Dispose(); return blocked; }
            box.ShowGif(gif, name);
            gifTicket = asking;
            gifSentAt = clock.Elapsed.TotalSeconds;
            GifShelf.Sent();
            frames.Start();
            return "Sent \"" + name + "\". It plays in my speech bubble, right under what I say.";
        }

        private void DropGif()
        {
            box.DropGif();
            gifTicket = -1;
            gifSentAt = -1;
        }

        // A GIF belongs to the ask it was sent in. A new ask, a hidden or docked Capri, or a line that never came lets it go.
        private void KeepGif(double now)
        {
            if (!box.HasGif) return;
            if (gifTicket != asking || hidden || docked || HoloShowing || box.GifStarted < 0 && now - gifSentAt > GifWaits) DropGif();
        }
    }
#endif
}
