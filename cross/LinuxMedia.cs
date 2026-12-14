using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    internal static class LinuxMedia
    {
        private const string Path = "/org/mpris/MediaPlayer2", Player = "org.mpris.MediaPlayer2.Player";
        internal static Func<string, string[], string> Run = delegate(string file, string[] args) { return Music.Run(file, args); };
        private static readonly object gate = new object();
        private static readonly float[] heard = new float[4096];
        private static Process listening;
        private static long lastAsk;
        private static int heardAt;

        internal static List<string> Players()
        {
            string names = Run("dbus-send", new[] { "--session", "--print-reply", "--dest=org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus.ListNames" });
            List<string> found = new List<string>();
            if (names == null) return found;
            foreach (Match player in Regex.Matches(names, @"org\.mpris\.MediaPlayer2\.[\w.\-]+")) if (!found.Contains(player.Value)) found.Add(player.Value);
            return found;
        }

        internal static string Name(string player)
        {
            string id = player.Substring("org.mpris.MediaPlayer2.".Length).Split('.')[0];
            id = Regex.Replace(id, @"_?instance\d*$", "");
            return id.Length == 0 ? "Player" : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(id.Replace('_', ' ').Replace('-', ' '));
        }

        internal static CapriTrack Read(string player)
        {
            string data = Run("dbus-send", new[] { "--session", "--print-reply", "--dest=" + player, Path, "org.freedesktop.DBus.Properties.GetAll", "string:" + Player });
            return Parse(player, data);
        }

        private static string Text(string data, string key)
        {
            Match found = Regex.Match(data, "\"" + Regex.Escape(key) + "\"\\s*variant\\s*(?:string|object path) \"([^\"]*)\"");
            return found.Success ? found.Groups[1].Value : null;
        }

        private static string Listed(string data, string key)
        {
            Match found = Regex.Match(data, "\"" + Regex.Escape(key) + "\"\\s*variant\\s*array \\[\\s*string \"([^\"]*)\"");
            return found.Success ? found.Groups[1].Value : null;
        }

        private static double Number(string data, string key)
        {
            Match found = Regex.Match(data, "\"" + Regex.Escape(key) + "\"\\s*variant\\s*(?:int64|uint64|int32|uint32|double) (-?[\\d.]+(?:e[-+]?\\d+)?)", RegexOptions.IgnoreCase);
            double value;
            return found.Success && double.TryParse(found.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? value : double.NaN;
        }

        private static bool? Flag(string data, string key)
        {
            Match found = Regex.Match(data, "\"" + Regex.Escape(key) + "\"\\s*variant\\s*boolean (true|false)");
            return found.Success ? found.Groups[1].Value == "true" : (bool?)null;
        }

        internal static CapriTrack Parse(string player, string data)
        {
            if (string.IsNullOrEmpty(data)) return null;
            string title = Text(data, "xesam:title"), artist = Listed(data, "xesam:artist") ?? Text(data, "xesam:artist");
            if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(artist)) return null;
            double length = Number(data, "mpris:length"), position = Number(data, "Position"), rate = Number(data, "Rate");
            string loop = Text(data, "LoopStatus"), state = Text(data, "PlaybackStatus"), url = Text(data, "xesam:url") ?? "";
            bool video = Regex.IsMatch(url, @"youtube\.com/watch|\.(mp4|mkv|webm|avi|mov)(\?|$)", RegexOptions.IgnoreCase) || Regex.IsMatch(player, @"\.(mpv|vlc|celluloid|haruna|totem)", RegexOptions.IgnoreCase);
            return new CapriTrack
            {
                Title = title ?? "", Artist = artist ?? "", Album = Text(data, "xesam:album") ?? "", App = Name(player), AppId = player,
                Playing = state == "Playing", Video = video, Music = !video,
                Position = double.IsNaN(position) ? 0 : position / 1000000.0, Length = double.IsNaN(length) ? 0 : length / 1000000.0, Rate = double.IsNaN(rate) ? 1 : rate,
                CanSeek = Flag(data, "CanSeek") == true, CanSkip = Flag(data, "CanGoNext") == true, CanBack = Flag(data, "CanGoPrevious") == true,
                Shuffle = Flag(data, "Shuffle"), Repeat = loop == "Track" ? "one" : loop == "Playlist" ? "all" : loop == "None" ? "off" : null,
                Key = player + "\n" + (artist ?? "") + "\n" + (title ?? ""), ReadAt = DateTime.UtcNow, Source = data
            };
        }

        internal static CapriTrack[] Sessions()
        {
            List<CapriTrack> found = new List<CapriTrack>();
            foreach (string player in Players())
            {
                CapriTrack track = Read(player);
                if (track != null) found.Add(track);
            }
            found.Sort(delegate(CapriTrack a, CapriTrack b) { return b.Playing.CompareTo(a.Playing); });
            return found.ToArray();
        }

        internal static CapriTrack Now(string following)
        {
            CapriTrack[] all = Sessions();
            if (following != null) foreach (CapriTrack track in all) if (track.AppId == following) return track;
            return all.Length == 0 ? null : all[0];
        }

        internal static bool Call(CapriTrack track, string method, params string[] args)
        {
            if (track == null || !Regex.IsMatch(track.AppId ?? "", @"^org\.mpris\.MediaPlayer2\.[\w.\-]+$")) return false;
            List<string> call = new List<string> { "--session", "--print-reply", "--dest=" + track.AppId, Path, Player + "." + method };
            call.AddRange(args);
            return Run("dbus-send", call.ToArray()) != null;
        }

        internal static bool Raise(CapriTrack track)
        {
            if (track == null || !Regex.IsMatch(track.AppId ?? "", @"^org\.mpris\.MediaPlayer2\.[\w.\-]+$")) return false;
            return Run("dbus-send", new[] { "--session", "--print-reply", "--dest=" + track.AppId, Path, "org.mpris.MediaPlayer2.Raise" }) != null;
        }

        internal static bool Set(CapriTrack track, string property, string value)
        {
            if (track == null || !Regex.IsMatch(track.AppId ?? "", @"^org\.mpris\.MediaPlayer2\.[\w.\-]+$")) return false;
            return Run("dbus-send", new[] { "--session", "--print-reply", "--dest=" + track.AppId, Path, "org.freedesktop.DBus.Properties.Set", "string:" + Player, "string:" + property, value }) != null;
        }

        internal static bool Seek(CapriTrack track, double seconds)
        {
            if (track == null || !track.CanSeek) return false;
            string id = Text(track.Source as string ?? "", "mpris:trackid");
            long micro = (long)Math.Round(Math.Max(0, seconds) * 1000000);
            return id != null ? Call(track, "SetPosition", "objpath:" + id, "int64:" + micro.ToString(CultureInfo.InvariantCulture)) : Call(track, "Seek", "int64:" + ((long)Math.Round((seconds - track.Position) * 1000000)).ToString(CultureInfo.InvariantCulture));
        }

        internal static byte[] Art(CapriTrack track)
        {
            string url = track == null ? null : Text(track.Source as string ?? "", "mpris:artUrl");
            if (url == null || !url.StartsWith("file://", StringComparison.Ordinal)) return null;
            try
            {
                string file = new Uri(url).LocalPath;
                FileInfo info = new FileInfo(file);
                return info.Exists && info.Length < 8 * 1024 * 1024 ? File.ReadAllBytes(file) : null;
            }
            catch (Exception) { return null; }
        }

        internal static double Volume(CapriTrack track)
        {
            double volume = track == null ? double.NaN : Number(track.Source as string ?? "", "Volume");
            return double.IsNaN(volume) ? -1 : Math.Max(0, Math.Min(1, volume));
        }

        internal static float[] Levels(int bands)
        {
            bands = Math.Max(1, Math.Min(512, bands));
            float[] levels = new float[bands];
            float[] window = new float[2048];
            lock (gate)
            {
                lastAsk = Environment.TickCount64;
                if (listening == null) Listen();
                for (int i = 0; i < window.Length; i++) window[i] = heard[(heardAt - window.Length + i + heard.Length) % heard.Length];
            }
            int n = window.Length;
            double low = Math.Log(40), high = Math.Log(16000);
            for (int b = 0; b < bands; b++)
            {
                double from = Math.Exp(low + (high - low) * b / bands), to = Math.Exp(low + (high - low) * (b + 1) / bands);
                int first = Math.Max(1, (int)(from * n / 48000)), last = Math.Max(first, Math.Min(n / 2 - 1, (int)(to * n / 48000)));
                double most = 0;
                for (int k = first; k <= last; k += Math.Max(1, (last - first) / 8))
                {
                    double re = 0, im = 0;
                    for (int t = 0; t < n; t += 2) { double w = 0.5 - 0.5 * Math.Cos(2 * Math.PI * t / n), angle = 2 * Math.PI * k * t / n; re += window[t] * w * Math.Cos(angle); im -= window[t] * w * Math.Sin(angle); }
                    most = Math.Max(most, Math.Sqrt(re * re + im * im) / (n / 4.0));
                }
                levels[b] = (float)Math.Max(0, Math.Min(1, Math.Sqrt(most) * 2));
            }
            return levels;
        }

        internal static float Loudness()
        {
            lock (gate)
            {
                lastAsk = Environment.TickCount64;
                if (listening == null) Listen();
                double sum = 0;
                for (int i = 0; i < 4800; i++) { float s = heard[(heardAt - 4800 + i + heard.Length) % heard.Length]; sum += s * s; }
                return (float)Math.Min(1, Math.Sqrt(sum / 4800) * 2);
            }
        }

        private static void Listen()
        {
            string speakers = (Run("pactl", new[] { "get-default-sink" }) ?? "").Trim();
            if (speakers.Length == 0) return;
            ProcessStartInfo start = SpeechAudio.Start(SpeechAudio.OnPath("pw-record") ? "pw-record" : "parec", SpeechAudio.OnPath("pw-record")
                ? new[] { "--target=" + speakers + ".monitor", "--rate=48000", "--channels=1", "--format=s16", "-" }
                : new[] { "--raw", "--format=s16le", "--rate=48000", "--channels=1", "--device=" + speakers + ".monitor" });
            start.RedirectStandardOutput = true;
            Process process;
            try { process = Process.Start(start); }
            catch (Exception) { return; }
            if (process == null) return;
            listening = process;
            process.StandardError.ReadToEndAsync();
            new Thread(delegate() { Hear(process); }) { IsBackground = true, Name = "Capri mod music levels" }.Start();
        }

        private static void Hear(Process process)
        {
            byte[] buffer = new byte[4800];
            try
            {
                Stream source = process.StandardOutput.BaseStream;
                for (;;)
                {
                    int read = source.Read(buffer, 0, buffer.Length);
                    if (read <= 1) break;
                    lock (gate)
                    {
                        for (int i = 0; i + 1 < read; i += 2) { heard[heardAt] = (short)(buffer[i] | buffer[i + 1] << 8) / 32768f; heardAt = (heardAt + 1) % heard.Length; }
                        if (Environment.TickCount64 - lastAsk > 4000) break;
                    }
                }
            }
            catch (Exception) { }
            lock (gate)
            {
                if (listening == process) listening = null;
                Array.Clear(heard, 0, heard.Length);
            }
            try { if (!process.HasExited) process.Kill(); }
            catch (Exception) { }
            process.Dispose();
        }
    }
}
