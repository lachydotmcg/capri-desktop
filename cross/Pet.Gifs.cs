using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        internal const double GifWaits = 30;
        private int gifTicket = -1;
        private double gifSentAt = -1;

        private void SetUpGifs()
        {
            GifShelf.Folder = Path.Combine(folder, "gifs");
            Hands.SendGif = GifTool;
            Hands.GifNote = GifShelf.Note;
        }

        private string GifBlocked() { return away ? GifShelf.Away : null; }

        private string GifTool(string name)
        {
            if (!Dispatcher.UIThread.CheckAccess()) return Dispatcher.UIThread.Invoke(() => GifTool(name));
            if (Hands.Phoned) return GifShelf.OnPhone;
            string picked;
            string problem = GifShelf.Pick(name, out picked);
            if (problem != null) return problem;
            string blocked = GifBlocked();
            if (blocked != null) return blocked;
            GifFrames gif = GifFrames.Read(GifShelf.PathOf(picked) ?? "", Sheet.GifRoom);
            if (gif == null) return "Couldn't play \"" + picked + "\": it didn't open as a GIF.";
            Talk.ShowGif(gif);
            gifTicket = asking;
            gifSentAt = Now;
            GifShelf.Sent();
            return "Sent \"" + picked + "\". It plays in my speech bubble, right under what I say.";
        }

        private void KeepGif(double now)
        {
            if (!Talk.HasGif) return;
            if (gifTicket != asking || away || Talk.GifStarted < 0 && now - gifSentAt > GifWaits) Talk.DropGif();
        }

        internal void OpenGifsFolder()
        {
            Directory.CreateDirectory(GifShelf.Folder);
            if (Program.Smoke == null) Browse(GifShelf.Folder);
        }

        internal string AddGifs(IEnumerable<string> files)
        {
            int added = 0;
            string problem = null;
            foreach (string file in files)
            {
                string kept;
                string said = GifShelf.Add(file, null, out kept);
                if (said == null) added++;
                else if (problem == null) problem = said;
            }
            NotifySettings();
            if (added == 0) return problem ?? "No GIFs were added.";
            return "Added " + added + (added == 1 ? " GIF." : " GIFs.") + (problem == null ? "" : " " + problem);
        }

        internal async void PickGifs()
        {
            if (Program.Smoke != null) return;
            try
            {
                TopLevel top = (TopLevel)glassWindow ?? this;
                if (!top.StorageProvider.CanOpen) { Blurt("", "Couldn't open the GIF picker."); return; }
                IReadOnlyList<IStorageFile> picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = "Add GIFs for " + CompanionPack.Name,
                    AllowMultiple = true,
                    FileTypeFilter = new[] { new FilePickerFileType("GIFs") { Patterns = new[] { "*.gif" }, MimeTypes = new[] { "image/gif" } } }
                });
                List<string> paths = new List<string>();
                foreach (IStorageFile file in picked) { string path = file.TryGetLocalPath(); if (path != null) paths.Add(path); file.Dispose(); }
                if (paths.Count == 0) return;
                Blurt("", AddGifs(paths));
            }
            catch (Exception) { Blurt("", "Couldn't open the GIF picker."); }
        }

        private static byte[] SmokeGif(int width, int height, SKColor[] colours)
        {
            List<byte> made = new List<byte>();
            made.AddRange(System.Text.Encoding.ASCII.GetBytes("GIF89a"));
            made.AddRange(new[] { (byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8), (byte)0xF1, (byte)0, (byte)0 });
            for (int i = 0; i < 4; i++)
            {
                SKColor c = i < colours.Length ? colours[i] : SKColors.Black;
                made.AddRange(new[] { c.Red, c.Green, c.Blue });
            }
            made.AddRange(new byte[] { 0x21, 0xFF, 0x0B });
            made.AddRange(System.Text.Encoding.ASCII.GetBytes("NETSCAPE2.0"));
            made.AddRange(new byte[] { 3, 1, 0, 0, 0 });
            for (int frame = 0; frame < colours.Length; frame++)
            {
                made.AddRange(new byte[] { 0x21, 0xF9, 4, 0, 15, 0, 0, 0 });
                made.AddRange(new byte[] { 0x2C, 0, 0, 0, 0, (byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8), 0 });
                made.Add(2);
                List<byte> codes = Lzw(width * height, (byte)frame);
                for (int at = 0; at < codes.Count; at += 255)
                {
                    int run = Math.Min(255, codes.Count - at);
                    made.Add((byte)run);
                    made.AddRange(codes.GetRange(at, run));
                }
                made.Add(0);
            }
            made.Add(0x3B);
            return made.ToArray();
        }

        private static List<byte> Lzw(int pixels, byte index)
        {
            List<byte> bytes = new List<byte>();
            int bits = 0, held = 0;
            Action<int> put = delegate(int code) { held |= code << bits; bits += 3; while (bits >= 8) { bytes.Add((byte)held); held >>= 8; bits -= 8; } };
            for (int i = 0; i < pixels; i++)
            {
                if (i % 2 == 0) put(4);
                put(index);
            }
            put(5);
            if (bits > 0) bytes.Add((byte)held);
            return bytes;
        }

        internal void GifChecks(List<string> checks)
        {
            string shelfWas = GifShelf.Folder;
            string shelf = Path.Combine(Path.GetTempPath(), "capri-gifs-" + Guid.NewGuid().ToString("N"));
            Func<string> noteWas = Hands.GifNote;
            try
            {
                GifShelf.Folder = shelf;
                GifShelf.Rested();
                if (Hands.Do("send_gif", new ToolArguments { Name = "party" }) != GifShelf.Empty) throw new Exception("An empty GIF shelf didn't say how to add GIFs.");
                if (GifShelf.Note().Length != 0) throw new Exception("An empty GIF shelf still told her brain about GIFs.");
                string party = Path.Combine(Path.GetTempPath(), "party-" + Guid.NewGuid().ToString("N") + ".gif"), broken = party + ".broken.gif";
                File.WriteAllBytes(party, SmokeGif(64, 48, new[] { SKColors.Lime, SKColors.Blue }));
                File.WriteAllBytes(broken, new byte[] { (byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a', 1, 2, 3 });
                try
                {
                    string kept;
                    if (GifShelf.Add(broken, "broken", out kept) == null) throw new Exception("A broken GIF went onto her shelf.");
                    string added = AddGifs(new[] { party });
                    if (added != "Added 1 GIF." || GifShelf.PathOf("party") == null && GifShelf.Names().Count != 1) throw new Exception("Adding a GIF didn't put it on her shelf: " + added);
                    string name = GifShelf.Names()[0];
                    if (GifShelf.Rename(name, "party", out kept) != null || kept != "party") throw new Exception("Renaming her GIF didn't stick.");
                }
                finally
                {
                    try { File.Delete(party); } catch (Exception) { }
                    try { File.Delete(broken); } catch (Exception) { }
                }
                if (!Hands.Gifs.Contains("\"party\"")) throw new Exception("Her brain wasn't told about her GIF.");
                GifFrames read = GifFrames.Read(GifShelf.PathOf("party"), Sheet.GifRoom);
                if (read == null || read.Count != 2 || read.Shown.Width != 64 || read.Shown.Height != 48 || read.Loop != 300 || read.At(0) != 0 || read.At(0.2) != 1) throw new Exception("Her GIF didn't decode its two frames and timing.");
                read.Dispose();
                int ticket = ++asking;
                Talk.Thinking("send me a gif");
                string sent = Hands.Do("send_gif", new ToolArguments { Name = "party" });
                if (sent != "Sent \"party\". It plays in my speech bubble, right under what I say." || !Talk.HasGif || Talk.GifStarted >= 0) throw new Exception("send_gif didn't put the GIF in her bubble: " + sent);
                if (Hands.Do("send_gif", new ToolArguments { Name = "party" }) != GifShelf.Again) throw new Exception("A second GIF straight after the first wasn't held off.");
                Talk.Answer("send me a gif", "Party time.");
                Talk.Update(Now + 5);
                if (Talk.GifStarted < 0 || Talk.Bubble.Sheet.GifFrame < 0) throw new Exception("Her GIF didn't start once her line typed out.");
                Talk.Bubble.Sheet.Measure(new Avalonia.Size(Talk.Bubble.Width, Talk.Bubble.Height));
                Talk.Bubble.Sheet.Arrange(new Avalonia.Rect(0, 0, Talk.Bubble.Width, Talk.Bubble.Height));
                using (Avalonia.Media.Imaging.RenderTargetBitmap shot = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize((int)Math.Ceiling(Talk.Bubble.Width), (int)Math.Ceiling(Talk.Bubble.Height))))
                {
                    shot.Render(Talk.Bubble.Sheet);
                    Avalonia.Rect box = Talk.Bubble.Sheet.GifBox;
                    if (box.Width != 64 || box.Height != 48 || box.Bottom > Talk.Bubble.Sheet.Panel.Bottom) throw new Exception("Her GIF didn't sit inside her bubble under her line: " + box);
                }
                ++asking;
                KeepGif(Now);
                if (Talk.HasGif) throw new Exception("A new ask didn't let her last GIF go.");
                Talk.Dismiss();
                checks.Add("PASS her GIFs on Mac and Linux: an empty shelf says where to add them, a broken GIF is refused, added and renamed GIFs reach her brain, send_gif plays one in her bubble under her line once it types out, a second straight after is held off, and a new ask lets it go");
            }
            finally
            {
                Talk.Dismiss();
                GifShelf.Folder = shelfWas;
                GifShelf.Rested();
                Hands.GifNote = noteWas;
                try { Directory.Delete(shelf, true); } catch (Exception) { }
            }
        }
    }
}
