using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using Avalonia;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed class LinuxGame
    {
        internal string Title, AppId, Address;
        internal int Pid, X, Y, Width, Height;
    }

    internal static class LinuxGames
    {
        private static readonly Regex Launchers = new Regex(@"^(steam|steamwebhelper|lutris|heroic|bottles|com\.usebottles\.bottles|itch|minigalaxy|prismlauncher|org\.prismlauncher\.prismlauncher|multimc|discord|vesktop|webcord)$", RegexOptions.IgnoreCase);
        private static readonly Regex NotGames = new Regex(@"^(firefox|librewolf|waterfox|floorp|zen|zen-browser|chromium|google-chrome|chrome|brave-browser|brave|vivaldi|vivaldi-stable|opera|microsoft-edge|thorium|mpv|vlc|celluloid|io\.github\.celluloid_player\.celluloid|haruna|org\.kde\.haruna|totem|org\.gnome\.totem|smplayer|kodi|code|code-oss|codium|vscodium|jetbrains-.*|org\.gnome\.texteditor|gedit|kate|org\.kde\.kate|libreoffice.*|obsidian|kitty|alacritty|foot|wezterm|org\.wezfurlong\.wezterm|rio|ghostty|com\.mitchellh\.ghostty|konsole|org\.kde\.konsole|gnome-terminal.*|org\.gnome\.ptyxis|xterm|capri.*)$", RegexOptions.IgnoreCase);
        private static readonly Regex Played = new Regex(@"^(steam_app_\d+|gamescope|minecraft.*|java|javaw|org\.prismlauncher\..*|osu!?|osu-lazer|sh\.ppy\.osu|terraria|stardew valley|factorio|hollow_knight.*|celeste|roblox.*|org\.vinegarhq\.sober|sober|retroarch|dolphin-emu|pcsx2.*|rpcs3|yuzu|ryujinx|cemu|xemu|ppsspp.*|melonds|duckstation.*|veloren.*|supertuxkart|0ad|openttd|xonotic.*|minetest|net\.minetest\.minetest|luanti|org\.luanti\.luanti|.*\.exe)$", RegexOptions.IgnoreCase);

        internal static LinuxGame Read(string json)
        {
            try
            {
                using JsonDocument active = JsonDocument.Parse(json);
                JsonElement row = active.RootElement;
                if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty("address", out JsonElement address)) return null;
                string app = row.TryGetProperty("class", out JsonElement c) ? c.GetString() ?? "" : "", title = row.TryGetProperty("title", out JsonElement t) ? t.GetString() ?? "" : "";
                int full = row.TryGetProperty("fullscreen", out JsonElement f) && f.ValueKind == JsonValueKind.Number ? f.GetInt32() : 0;
                if (!IsGame(app, title, full)) return null;
                JsonElement at = row.GetProperty("at"), size = row.GetProperty("size");
                string shown = title.Trim().Length > 0 ? title.Trim() : app;
                return new LinuxGame
                {
                    Title = shown.Length > 60 ? shown.Substring(0, 60).TrimEnd() : shown, AppId = app, Address = address.GetString(),
                    Pid = row.TryGetProperty("pid", out JsonElement pid) && pid.ValueKind == JsonValueKind.Number ? pid.GetInt32() : 0,
                    X = at[0].GetInt32(), Y = at[1].GetInt32(), Width = size[0].GetInt32(), Height = size[1].GetInt32()
                };
            }
            catch (Exception error) when (error is JsonException || error is InvalidOperationException || error is FormatException || error is IndexOutOfRangeException || error is KeyNotFoundException) { return null; }
        }

        internal static bool IsGame(string app, string title, int fullscreen)
        {
            if (Launchers.IsMatch(app ?? "") || NotGames.IsMatch(app ?? "")) return false;
            if (Played.IsMatch(app ?? "")) return !Regex.IsMatch(title ?? "", @"^Minecraft\s+Launcher\b", RegexOptions.IgnoreCase) && !(Regex.IsMatch(app ?? "", "^javaw?$", RegexOptions.IgnoreCase) && !Regex.IsMatch(title ?? "", @"^Minecraft\b", RegexOptions.IgnoreCase));
            if (Computer.KnownGame(title)) return true;
            return fullscreen == 2;
        }

        internal static LinuxGame Front()
        {
            HyprlandDesktop hyprland = HyprlandDesktop.Current;
            if (hyprland == null)
            {
                FrontWindow front = DeskHands.Front(DeskHands.Current());
                if (front == null || !IsGame(front.App, front.Title, front.Fullscreen ? 2 : 0)) return null;
                string named = front.Title.Trim().Length > 0 ? front.Title.Trim() : front.App;
                return new LinuxGame { Title = named.Length > 60 ? named.Substring(0, 60).TrimEnd() : named, AppId = front.App, Address = front.Window.ToString(System.Globalization.CultureInfo.InvariantCulture), Pid = front.Pid, X = front.Bounds.X, Y = front.Bounds.Y, Width = front.Bounds.Width, Height = front.Bounds.Height };
            }
            try { return Read(hyprland.Query("j/activewindow")); }
            catch (Exception error) when (error is InvalidOperationException || error is IOException || error is OperationCanceledException) { return null; }
        }

        internal static string[] GrabArguments(LinuxGame game, int wide)
        {
            double scale = Math.Min(1, wide / (double)Math.Max(1, game.Width));
            return new[] { "-g", game.X + "," + game.Y + " " + game.Width + "x" + game.Height, "-s", scale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), "-t", "ppm", "-" };
        }

        internal static SKBitmap Grab(LinuxGame game, int wide)
        {
            if (HyprlandDesktop.Current == null) return Cut(game, wide);
            byte[] ppm = ComputerProcess.Bytes("grim", GrabArguments(game, wide), CancellationToken.None, 3000, 16 * 1024 * 1024);
            return Ppm(ppm);
        }

        internal static SKBitmap Cut(LinuxGame game, int wide)
        {
            Desk desk = DeskHands.Current();
            byte[] shot;
            try { shot = Eyes.Screenshot(Eyes.QuietTools(OperatingSystem.IsMacOS(), Eyes.Session, Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP")), OperatingSystem.IsMacOS()); }
            catch (InvalidOperationException) { return null; }
            if (shot == null) return null;
            using SKBitmap whole = SKBitmap.Decode(shot);
            if (whole == null) return null;
            PixelRect all = desk == null ? new PixelRect(0, 0, whole.Width, whole.Height) : DeskHands.Everything(desk);
            double sx = all.Width > 0 ? whole.Width / (double)all.Width : 1, sy = all.Height > 0 ? whole.Height / (double)all.Height : 1;
            SKRectI box = new SKRectI((int)Math.Round((game.X - all.X) * sx), (int)Math.Round((game.Y - all.Y) * sy), (int)Math.Round((game.X - all.X + game.Width) * sx), (int)Math.Round((game.Y - all.Y + game.Height) * sy));
            box.Intersect(new SKRectI(0, 0, whole.Width, whole.Height));
            if (box.Width <= 0 || box.Height <= 0) return null;
            double scale = Math.Min(1, wide / (double)box.Width);
            SKBitmap cut = new SKBitmap(new SKImageInfo(Math.Max(1, (int)(box.Width * scale)), Math.Max(1, (int)(box.Height * scale)), SKColorType.Bgra8888, SKAlphaType.Opaque));
            using (SKCanvas canvas = new SKCanvas(cut)) canvas.DrawBitmap(whole, box, new SKRect(0, 0, cut.Width, cut.Height));
            return cut;
        }

        internal static SKBitmap Ppm(byte[] data)
        {
            if (data == null || data.Length < 16 || data[0] != 'P' || data[1] != '6') return null;
            int at = 2, width = Number(data, ref at), height = Number(data, ref at), max = Number(data, ref at);
            at++;
            if (width <= 0 || height <= 0 || max != 255 || data.Length < at + width * height * 3) return null;
            SKBitmap bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque));
            byte[] bgra = new byte[width * height * 4];
            for (int i = 0, o = 0; i < width * height; i++, o += 4)
            {
                int p = at + i * 3;
                bgra[o] = data[p + 2]; bgra[o + 1] = data[p + 1]; bgra[o + 2] = data[p]; bgra[o + 3] = 255;
            }
            System.Runtime.InteropServices.Marshal.Copy(bgra, 0, bitmap.GetPixels(), bgra.Length);
            return bitmap;
        }

        private static int Number(byte[] data, ref int at)
        {
            while (at < data.Length && (data[at] == ' ' || data[at] == '\n' || data[at] == '\r' || data[at] == '\t')) at++;
            if (at < data.Length && data[at] == '#') { while (at < data.Length && data[at] != '\n') at++; return Number(data, ref at); }
            int value = 0, start = at;
            while (at < data.Length && data[at] >= '0' && data[at] <= '9') value = value * 10 + (data[at++] - '0');
            return at == start ? -1 : value;
        }

        internal static byte[] Bgra(SKBitmap frame, int width, int height)
        {
            using SKBitmap small = frame.Resize(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque), SKFilterQuality.Low);
            return small == null ? null : small.Bytes;
        }

        internal static byte[] Jpeg(SKBitmap frame, int longest)
        {
            if (frame == null) return null;
            double scale = Math.Min(1, longest / (double)Math.Max(frame.Width, frame.Height));
            using SKBitmap sized = scale < 1 ? frame.Resize(new SKImageInfo(Math.Max(1, (int)(frame.Width * scale)), Math.Max(1, (int)(frame.Height * scale))), SKFilterQuality.Medium) : null;
            using SKImage image = SKImage.FromBitmap(sized ?? frame);
            using SKData data = image.Encode(SKEncodedImageFormat.Jpeg, 80);
            return data == null ? null : data.ToArray();
        }

        internal static byte[] Shrink(byte[] jpeg, int longest)
        {
            try
            {
                using SKBitmap picture = SKBitmap.Decode(jpeg);
                if (picture == null || Math.Max(picture.Width, picture.Height) <= longest) return jpeg;
                return Jpeg(picture, longest) ?? jpeg;
            }
            catch (Exception) { return jpeg; }
        }

        internal static string StreamOf(int pid)
        {
            if (pid <= 0) return null;
            string listed = Music.Run("pactl", new[] { "-f", "json", "list", "sink-inputs" });
            if (listed == null) return null;
            try
            {
                using JsonDocument inputs = JsonDocument.Parse(listed);
                foreach (JsonElement input in inputs.RootElement.EnumerateArray())
                {
                    if (!input.TryGetProperty("properties", out JsonElement props) || !props.TryGetProperty("application.process.id", out JsonElement owner)) continue;
                    if (owner.GetString() == pid.ToString()) return input.GetProperty("index").GetRawText();
                }
            }
            catch (Exception) { }
            return null;
        }
    }

    internal sealed class LinuxGameEars : IDisposable
    {
        private readonly double[] recent = new double[60], sorted = new double[60];
        private int filled, next;
        private double previous, lastLoud = double.NegativeInfinity;
        private bool armed = true;
        private Process run;
        private volatile bool stopped;
        internal Func<int> Sensitivity = delegate { return 100; };
        internal event Action<double> Loud;

        internal void Start(string stream)
        {
            List<string> args = new List<string> { "--raw", "--format=s16le", "--rate=8000", "--channels=1", "--latency-msec=40", "--client-name=Capri game ears" };
            if (stream != null) args.Add("--monitor-stream=" + stream); else args.Add("--device=@DEFAULT_MONITOR@");
            ProcessStartInfo info = SpeechAudio.Start("parec", args);
            info.RedirectStandardOutput = true;
            try { run = Process.Start(info); }
            catch (Exception) { run = null; }
            if (run == null) return;
            Process started = run;
            started.StandardError.ReadToEndAsync();
            new Thread(delegate() { Read(started); }) { IsBackground = true, Name = "Capri game ears" }.Start();
        }

        private void Read(Process started)
        {
            byte[] chunk = new byte[8000 / 30 * 2];
            Stream input = started.StandardOutput.BaseStream;
            Stopwatch clock = Stopwatch.StartNew();
            try
            {
                while (!stopped)
                {
                    int got = 0;
                    while (got < chunk.Length) { int n = input.Read(chunk, got, chunk.Length - got); if (n <= 0) return; got += n; }
                    int peak = 0;
                    for (int i = 0; i + 1 < got; i += 2) { int v = Math.Abs((short)(chunk[i] | chunk[i + 1] << 8)); if (v > peak) peak = v; }
                    Hear(peak / 32768.0, clock.Elapsed.TotalSeconds);
                }
            }
            catch (Exception) { }
        }

        internal void Hear(double value, double at)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0) value = 0;
            Array.Copy(recent, sorted, filled);
            Array.Sort(sorted, 0, filled);
            double median = filled == 0 ? 0 : filled % 2 == 0 ? (sorted[filled / 2 - 1] + sorted[filled / 2]) * 0.5 : sorted[filled / 2];
            int sensitive = Math.Max(0, Math.Min(100, Sensitivity()));
            double deaf = (100 - sensitive) / 100.0;
            double threshold = Math.Max(0.04 + deaf * 0.5, median * (3 + deaf * 3) + 0.015);
            if (value < threshold * 0.6) armed = true;
            bool spike = sensitive > 0 && filled >= 6 && armed && value > threshold && value > previous * 1.3 + 0.01 && at - lastLoud >= 0.18;
            if (spike) { armed = false; lastLoud = at; }
            previous = value;
            recent[next] = value;
            next = (next + 1) % recent.Length;
            if (filled < recent.Length) filled++;
            if (spike) Loud?.Invoke(value);
        }

        public void Dispose()
        {
            stopped = true;
            Process started = run;
            run = null;
            if (started == null) return;
            try { if (!started.HasExited) started.Kill(); }
            catch (Exception) { }
            started.Dispose();
        }
    }
}
