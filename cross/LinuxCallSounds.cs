using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    internal sealed class AppSound
    {
        internal string App;
        internal int Id;
        internal float Level;
        internal bool Muted;
        internal bool Playing;
        internal float Peak;
        internal int Stream = -1;
        internal string Serial;
    }

    internal static class Speaker
    {
        internal static double Loudness(short[] samples, int start, int count)
        {
            if (count <= 0) return 0;
            double sum = 0;
            for (int i = start; i < start + count; i++) sum += (double)samples[i] * samples[i];
            return Math.Sqrt(sum / count) / 32768.0;
        }
    }

    internal static class Hearing
    {
        internal static Func<short[], string> Words = delegate { return ""; };

        internal static string Text(short[] samples) { return Clean(Words(samples)); }

        internal static string Clean(string text)
        {
            string plain = Regex.Replace(text ?? "", @"\s+", " ").Trim();
            return Regex.IsMatch(plain, @"[\p{L}\p{N}]") ? plain : "";
        }
    }

    internal static class LinuxCallSounds
    {
        internal static Func<string> Table = delegate { return Music.Run("pactl", new[] { "-f", "json", "list", "sink-inputs" }); };
        internal static string Proc = "/proc";

        internal static bool NameFits(string name) { return (name ?? "").Length <= 14; }

        internal static string AppName(int pid)
        {
            foreach (AppSound sound in Look() ?? new List<AppSound>()) if (sound.Id == pid) return sound.App.EndsWith(".exe", StringComparison.Ordinal) ? Named(sound.App.Substring(0, sound.App.Length - 4)) : null;
            return null;
        }

        private static string Named(string binary) { return string.IsNullOrEmpty(binary) ? null : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(binary.Replace('-', ' ').Replace('_', ' ')); }

        internal static List<AppSound> Look() { return Read(Table()); }

        internal static List<AppSound> Read(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            List<AppSound> sounds = new List<AppSound>();
            try
            {
                using (JsonDocument parsed = JsonDocument.Parse(json))
                {
                    if (parsed.RootElement.ValueKind != JsonValueKind.Array) return sounds;
                    foreach (JsonElement input in parsed.RootElement.EnumerateArray())
                    {
                        if (!input.TryGetProperty("properties", out JsonElement properties) || properties.ValueKind != JsonValueKind.Object) continue;
                        string binary = Text(properties, "application.process.binary"), pid = Text(properties, "application.process.id");
                        int id;
                        if (string.IsNullOrEmpty(binary) || !int.TryParse(pid, NumberStyles.Integer, CultureInfo.InvariantCulture, out id)) continue;
                        bool corked = input.TryGetProperty("corked", out JsonElement cork) && cork.ValueKind == JsonValueKind.True;
                        bool muted = input.TryGetProperty("mute", out JsonElement mute) && mute.ValueKind == JsonValueKind.True;
                        float level = 1;
                        if (input.TryGetProperty("volume", out JsonElement volume) && volume.ValueKind == JsonValueKind.Object)
                            foreach (JsonProperty channel in volume.EnumerateObject())
                                if (channel.Value.TryGetProperty("value_percent", out JsonElement percent) && float.TryParse((percent.GetString() ?? "").TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)) { level = value / 100f; break; }
                        int stream = input.TryGetProperty("index", out JsonElement index) && index.ValueKind == JsonValueKind.Number ? index.GetInt32() : -1;
                        sounds.Add(new AppSound { App = Path.GetFileName(binary) + ".exe", Id = id, Level = level, Muted = muted, Playing = !corked, Peak = corked ? 0 : 1, Stream = stream, Serial = Text(properties, "object.serial") });
                    }
                }
            }
            catch (JsonException) { return null; }
            return sounds;
        }

        private static string Text(JsonElement properties, string name)
        {
            return properties.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }

        internal static List<CallProcess> Processes()
        {
            List<CallProcess> found = new List<CallProcess>();
            string[] folders;
            try { folders = Directory.GetDirectories(Proc); }
            catch (IOException) { return found; }
            catch (UnauthorizedAccessException) { return found; }
            foreach (string folder in folders)
            {
                int id;
                if (!int.TryParse(Path.GetFileName(folder), NumberStyles.None, CultureInfo.InvariantCulture, out id)) continue;
                try
                {
                    string stat = File.ReadAllText(Path.Combine(folder, "stat"));
                    int open = stat.IndexOf('('), close = stat.LastIndexOf(')');
                    if (open < 0 || close < open) continue;
                    string[] rest = stat.Substring(close + 2).Split(' ');
                    int parent = rest.Length > 1 ? int.Parse(rest[1], CultureInfo.InvariantCulture) : 0;
                    long ticks = rest.Length > 19 ? long.Parse(rest[19], CultureInfo.InvariantCulture) : 0;
                    found.Add(new CallProcess { Id = id, Parent = parent, Name = stat.Substring(open + 1, close - open - 1), Started = new DateTime(2000, 1, 1).AddTicks(ticks * 100000) });
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (FormatException) { }
                catch (OverflowException) { }
            }
            return found;
        }

        internal static AppSound SoundOf(int pid, List<AppSound> sounds, List<CallProcess> processes)
        {
            int stream = StreamOf(pid, sounds, processes);
            return stream < 0 ? null : sounds.Find(sound => sound.Stream == stream);
        }

        internal static int StreamOf(int pid, List<AppSound> sounds, List<CallProcess> processes)
        {
            if (pid <= 0 || sounds == null) return -1;
            Dictionary<int, int> parents = new Dictionary<int, int>();
            if (processes != null) foreach (CallProcess process in processes) parents[process.Id] = process.Parent;
            int best = -1;
            foreach (AppSound sound in sounds)
            {
                if (sound.Stream < 0 || sound.Muted) continue;
                int at = sound.Id;
                HashSet<int> seen = new HashSet<int>();
                while (at > 0 && seen.Add(at))
                {
                    if (at == pid) { if (best < 0 || sound.Playing) best = sound.Stream; break; }
                    if (!parents.TryGetValue(at, out at)) break;
                }
            }
            return best;
        }
    }
}
