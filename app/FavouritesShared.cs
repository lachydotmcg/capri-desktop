using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    internal static class FavouritesShared
    {
        internal const string FileName = "apps-used.txt";
        internal const double Fade = 0.95;
        internal const double Enough = 3.0;
        internal static readonly TimeSpan Spell = TimeSpan.FromMinutes(4);
        internal static readonly TimeSpan SaveInterval = TimeSpan.FromMinutes(5);

        internal sealed class Store
        {
            internal readonly object Gate = new object();
            internal readonly Dictionary<string, double> Counts = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            internal readonly Dictionary<string, string> Picks = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            internal readonly Dictionary<string, string> Refused = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            internal readonly List<string> Others = new List<string>();
            internal bool Read;
            internal string Marked;
            internal DateTime MarkedAt = DateTime.MinValue, Faded = DateTime.MinValue, Saved = DateTime.MinValue;
            internal bool KeepPicks;
        }

        internal static readonly Dictionary<string, string[]> Kinds = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "browser", new[] { "brave", "chrome", "firefox", "msedge", "edge", "opera", "vivaldi", "librewolf", "waterfox", "zen" } },
            { "calendar", new[] { "outlook", "calendar", "thunderbird", "em client", "emclient", "mailbird", "morgen", "notion" } },
            { "music", new[] { "spotify", "foobar", "musicbee", "winamp", "aimp", "itunes", "applemusic", "deezer", "tidal", "vlc" } },
            { "images", new[] { "qview", "irfanview", "xnview", "honeyview", "nomacs", "imageglass", "photos", "paint.net", "photoshop" } },
            { "editor", new[] { "code", "codium", "notepad++", "sublime", "rider", "devenv", "idea", "pycharm", "notepad" } },
            { "chat", new[] { "discord", "slack", "teams", "telegram", "signal", "whatsapp" } }
        };

        internal static readonly Dictionary<string, string> Called = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "browser", "browser" }, { "calendar", "calendar" }, { "music", "music player" },
            { "images", "image viewer" }, { "editor", "editor" }, { "chat", "chat app" }
        };

        internal static readonly Dictionary<string, string> Asked = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "browser", "browser" }, { "web browser", "browser" }, { "internet", "browser" },
            { "calendar", "calendar" }, { "diary", "calendar" }, { "schedule", "calendar" },
            { "music", "music" }, { "music player", "music" }, { "music app", "music" }, { "tunes", "music" },
            { "images", "images" }, { "image viewer", "images" }, { "photo viewer", "images" }, { "gallery", "images" },
            { "editor", "editor" }, { "code editor", "editor" }, { "text editor", "editor" }, { "ide", "editor" },
            { "chat", "chat" }, { "chat app", "chat" }, { "messenger", "chat" }
        };

        internal static string KindOf(string said)
        {
            if (string.IsNullOrWhiteSpace(said)) return null;
            string want = said.Trim().ToLowerInvariant();
            want = Regex.Replace(want, @"^(?:please\s+|open\s+|launch\s+|start\s+|run\s+)+", "");
            want = Regex.Replace(want, @"^(?:my|our|the|a|some)\s+", "");
            want = Regex.Replace(want, @"\s+(?:please|now|up|for me)$", "");
            want = Regex.Replace(want, @"[^a-z ]", "").Trim();
            string kind;
            return Asked.TryGetValue(want, out kind) ? kind : null;
        }

        internal static string Name(string kind)
        {
            string said;
            return Called.TryGetValue(kind ?? "", out said) ? said : kind;
        }

        internal static bool KnownKind(string kind)
        {
            return !string.IsNullOrEmpty(kind) && Kinds.ContainsKey(kind);
        }

        internal static List<string> Choices(string kind, Dictionary<string, double> counts)
        {
            List<string> found = new List<string>();
            string[] names;
            if (string.IsNullOrEmpty(kind) || !Kinds.TryGetValue(kind, out names) || counts == null) return found;
            List<KeyValuePair<string, double>> all = new List<KeyValuePair<string, double>>();
            foreach (KeyValuePair<string, double> one in counts)
                foreach (string name in names)
                    if (one.Key.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) { all.Add(one); break; }
            all.Sort(delegate(KeyValuePair<string, double> x, KeyValuePair<string, double> y) { return y.Value.CompareTo(x.Value); });
            foreach (KeyValuePair<string, double> one in all) found.Add(one.Key);
            return found;
        }

        internal static string KindForApp(string name, string id)
        {
            string plainId = Plain(id);
            string plainName = (name ?? "").Trim();
            foreach (KeyValuePair<string, string[]> one in Kinds)
            {
                foreach (string token in one.Value)
                {
                    string pattern = @"(?:^|[^a-z0-9])" + Regex.Escape(token) + @"(?:[^a-z0-9]|$)";
                    if ((plainId.Length > 0 && Regex.IsMatch(plainId, pattern, RegexOptions.IgnoreCase))
                        || (plainName.Length > 0 && Regex.IsMatch(plainName, pattern, RegexOptions.IgnoreCase)))
                        return one.Key;
                }
            }
            return null;
        }

        internal static string Best(string kind, Dictionary<string, double> counts)
        {
            string[] names;
            if (string.IsNullOrEmpty(kind) || !Kinds.TryGetValue(kind, out names) || counts == null) return null;
            string best = null;
            double most = Enough;
            foreach (KeyValuePair<string, double> one in counts)
            {
                if (one.Value < most) continue;
                foreach (string name in names)
                    if (one.Key.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) { best = one.Key; most = one.Value; break; }
            }
            return best;
        }

        internal static string Plain(string program)
        {
            string name = (program ?? "").Trim();
            if (name.Length == 0) return "";
            try { name = Path.GetFileNameWithoutExtension(name); }
            catch (Exception) { }
            return (name ?? "").Trim();
        }

        internal static void Decay(Store store, DateTime now)
        {
            if (store.Faded == DateTime.MinValue) { store.Faded = now.Date; return; }
            int days = (int)(now.Date - store.Faded).TotalDays;
            if (days <= 0) return;
            store.Faded = now.Date;
            List<string> gone = new List<string>();
            List<string> keys = new List<string>(store.Counts.Keys);
            foreach (string key in keys)
            {
                double left = store.Counts[key] * Math.Pow(Fade, Math.Min(days, 90));
                if (left < 0.2) gone.Add(key); else store.Counts[key] = left;
            }
            foreach (string key in gone) store.Counts.Remove(key);
        }

        internal static void Seen(Store store, string kept, string plain, DateTime now)
        {
            if (string.IsNullOrEmpty(plain)) return;
            lock (store.Gate)
            {
                Load(store, kept);
                Decay(store, now);
                if (string.Equals(plain, store.Marked, StringComparison.OrdinalIgnoreCase) && now - store.MarkedAt < Spell) return;
                store.Marked = plain;
                store.MarkedAt = now;
                double had;
                store.Counts[plain] = (store.Counts.TryGetValue(plain, out had) ? had : 0) + 1;
                if (now - store.Saved >= SaveInterval) { store.Saved = now; Write(store, kept); }
            }
        }

        internal static void SheOpened(Store store, string plain, DateTime now)
        {
            if (string.IsNullOrEmpty(plain)) return;
            lock (store.Gate) { store.Marked = plain; store.MarkedAt = now; }
        }

        internal static void Reset(Store store)
        {
            store.Counts.Clear();
            store.Picks.Clear();
            store.Refused.Clear();
            store.Others.Clear();
            store.Marked = null;
            store.MarkedAt = DateTime.MinValue;
            store.Faded = DateTime.MinValue;
            store.Saved = DateTime.MinValue;
            store.Read = false;
        }

        internal static void LoadLines(Store store, IEnumerable<string> rows)
        {
            if (rows == null) return;
            foreach (string row in rows)
            {
                string line = row ?? "";
                if (line.StartsWith("faded\t", StringComparison.OrdinalIgnoreCase))
                {
                    DateTime when;
                    if (DateTime.TryParse(line.Substring(6), CultureInfo.InvariantCulture, DateTimeStyles.None, out when)) store.Faded = when.Date;
                    continue;
                }
                if (line.StartsWith("pick:", StringComparison.OrdinalIgnoreCase))
                {
                    if (store.KeepPicks)
                    {
                        string[] parts = line.Substring(5).Split('\t');
                        if (parts.Length == 2) store.Picks[parts[0]] = parts[1];
                    }
                    else store.Others.Add(line);
                    continue;
                }
                if (line.StartsWith("notthat:", StringComparison.OrdinalIgnoreCase))
                {
                    if (store.KeepPicks)
                    {
                        string[] parts = line.Substring(8).Split('\t');
                        if (parts.Length == 2) store.Refused[parts[0]] = parts[1];
                    }
                    else store.Others.Add(line);
                    continue;
                }
                int tab = line.LastIndexOf('\t');
                double count;
                if (tab > 0 && double.TryParse(line.Substring(tab + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out count))
                {
                    store.Counts[line.Substring(0, tab)] = count;
                    continue;
                }
                if (!store.KeepPicks && line.Length > 0) store.Others.Add(line);
            }
        }

        internal static void Load(Store store, string kept)
        {
            if (store.Read) return;
            store.Read = true;
            store.Others.Clear();
            try
            {
                if (string.IsNullOrEmpty(kept) || !File.Exists(kept)) return;
                LoadLines(store, File.ReadAllLines(kept));
            }
            catch (Exception) { }
        }

        internal static string Format(Store store)
        {
            StringBuilder made = new StringBuilder();
            made.Append("faded\t").Append(store.Faded.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(Environment.NewLine);
            if (store.KeepPicks)
            {
                foreach (KeyValuePair<string, string> one in store.Picks)
                    made.Append("pick:").Append(one.Key).Append('\t').Append(one.Value).Append(Environment.NewLine);
                foreach (KeyValuePair<string, string> one in store.Refused)
                    made.Append("notthat:").Append(one.Key).Append('\t').Append(one.Value).Append(Environment.NewLine);
            }
            else
            {
                foreach (string one in store.Others)
                    made.Append(one).Append(Environment.NewLine);
            }
            foreach (KeyValuePair<string, double> one in store.Counts)
                made.Append(one.Key).Append('\t').Append(one.Value.ToString("0.##", CultureInfo.InvariantCulture)).Append(Environment.NewLine);
            return made.ToString();
        }

        internal static void Write(Store store, string kept)
        {
            try
            {
                if (string.IsNullOrEmpty(kept)) return;
                File.WriteAllText(kept, Format(store), new UTF8Encoding(false));
            }
            catch (Exception) { }
        }

        internal static void Save(Store store, string kept)
        {
            lock (store.Gate) { if (store.Read) Write(store, kept); }
        }

        private static void Assert(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        internal static void Checks(List<string> checks)
        {
            Assert(FileName == "apps-used.txt", "FavouritesShared FileName changed.");
            Assert(Kinds.Count == 6 && Called.Count == 6 && Asked.Count == 21, "FavouritesShared dictionaries lost entries.");
            Assert(KnownKind("browser") && KnownKind("CHAT") && !KnownKind(null) && !KnownKind("") && !KnownKind("games"), "KnownKind failed.");
            Assert(Name("music") == "music player" && Name("images") == "image viewer" && Name("chat") == "chat app" && Name("unknown") == "unknown" && Name(null) == null, "Name failed.");

            Assert(KindOf("please open my web browser now") == "browser", "KindOf failed on browser phrase.");
            Assert(KindOf("launch the tunes for me") == "music" && KindOf("start some gallery please") == "images", "KindOf failed on music/images.");
            Assert(KindOf("run a code editor") == "editor" && KindOf("open our messenger") == "chat" && KindOf("my diary") == "calendar", "KindOf failed on editor/chat/calendar.");
            Assert(KindOf(null) == null && KindOf("   ") == null && KindOf("what is my browser") == null && KindOf("firefox") == null, "KindOf accepted junk or null.");

            Assert(KindForApp("Mozilla Firefox", "firefox.exe") == "browser" && KindForApp("Visual Studio Code", "code") == "editor", "KindForApp failed.");
            Assert(KindForApp("Xcode", "xcode") == null && KindForApp(null, null) == null, "KindForApp failed boundary or null.");

            Assert(Plain(null) == "" && Plain("   ") == "" && Plain("firefox.exe") == "firefox" && Plain("/usr/bin/code") == "code", "Plain failed.");

            Dictionary<string, double> counts = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            counts["firefox"] = 2.99;
            counts["chrome"] = 2.5;
            Assert(Best("browser", counts) == null, "Best promoted count under Enough.");
            counts["firefox"] = 3.0;
            Assert(Best("browser", counts) == "firefox", "Best missed count at Enough.");
            counts["brave"] = 4.5;
            Assert(Best("browser", counts) == "brave", "Best missed higher count.");
            Assert(Best(null, counts) == null && Best("browser", null) == null && Best("unknown", counts) == null, "Best failed invalid input.");
            List<string> choices = Choices("browser", counts);
            Assert(choices.Count == 3 && choices[0] == "brave" && choices[1] == "firefox" && choices[2] == "chrome", "Choices sort failed.");
            Assert(Choices("unknown", counts).Count == 0 && Choices("browser", null).Count == 0, "Choices failed invalid input.");

            DateTime morning = new DateTime(2026, 11, 24, 9, 0, 0);
            string temp = Path.Combine(Path.GetTempPath(), "capri-fav-shared-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                Store crossStore = new Store { KeepPicks = false };
                Seen(crossStore, temp, "firefox", morning);
                Seen(crossStore, temp, "FIREFOX", morning.AddMinutes(3));
                Seen(crossStore, temp, "firefox", morning.AddMinutes(4));
                SheOpened(crossStore, "vlc", morning.AddMinutes(10));
                Seen(crossStore, temp, "vlc", morning.AddMinutes(12));
                Seen(crossStore, temp, "vlc", morning.AddMinutes(14));
                Assert(crossStore.Counts["firefox"] == 2 && crossStore.Counts["vlc"] == 1, "Seen or SheOpened spell failed.");
                Seen(crossStore, temp, "firefox", morning.AddDays(1));
                Assert(Math.Abs(crossStore.Counts["firefox"] - 2.9) < 0.0001 && Math.Abs(crossStore.Counts["vlc"] - 0.95) < 0.0001, "Decay 1 day failed.");
                Seen(crossStore, temp, "zen", morning.AddDays(92));
                Assert(!crossStore.Counts.ContainsKey("firefox") && !crossStore.Counts.ContainsKey("vlc") && crossStore.Counts["zen"] == 1, "Decay 90 days failed.");

                string crossInput = "faded\t2026-11-24\npick:browser\tfirefox\nnotthat:browser\tchromium\npick:editor\t4\n \t  \nfirefox\t3\n";
                File.WriteAllText(temp, crossInput, new UTF8Encoding(false));
                Reset(crossStore);
                Load(crossStore, temp);
                Assert(crossStore.Counts.Count == 1 && crossStore.Counts["firefox"] == 3 && crossStore.Others.Count == 4, "Cross LoadLines failed.");
                Save(crossStore, temp);
                Assert(File.ReadAllText(temp).Replace("\r\n", "\n") == crossInput, "Cross Save roundtrip dropped others.");

                Store winStore = new Store { KeepPicks = true };
                string winInput = "faded\t2026-11-24\npick:browser\tfirefox\nnotthat:browser\tchromium\n \t  \nfirefox\t3\n";
                File.WriteAllText(temp, winInput, new UTF8Encoding(false));
                Load(winStore, temp);
                Assert(winStore.Picks["browser"] == "firefox" && winStore.Refused["browser"] == "chromium" && winStore.Counts["firefox"] == 3 && winStore.Others.Count == 0, "Windows LoadLines failed.");
                Save(winStore, temp);
                Assert(File.ReadAllText(temp).Replace("\r\n", "\n") == "faded\t2026-11-24\npick:browser\tfirefox\nnotthat:browser\tchromium\nfirefox\t3\n", "Windows Save roundtrip failed.");
            }
            finally
            {
                try { File.Delete(temp); }
                catch (Exception) { }
            }

            checks.Add("PASS FavouritesShared constants, KindOf, Name, KindForApp, Choices, Best, Plain, Decay, Seen, SheOpened and apps-used.txt roundtrip");
        }
    }
}
