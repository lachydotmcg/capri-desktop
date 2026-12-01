using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    internal static class PersonalSettings
    {
        internal const string FolderName = "personalSettings";
        internal const string SysName = "sys.md";
        internal const string NeverWatchKey = "never watch";
        internal const string AskKey = "ask about me";

        internal static string Folder;

        private static readonly object gate = new object();
        private static readonly Dictionary<string, string> said = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static string readFrom;
        private static DateTime readAt = DateTime.MinValue;
        private static long readLength = -1;

        private const string Head =
            "# Her system settings\n" +
            "> Capri reads this while she runs. Change a line and save, and she uses it straight away.\n";

        private static readonly string[,] Sections =
        {
            {
                NeverWatchKey,
                "## Never watch these\n\n" +
                "> Programs Watch my screen skips. Comma separated, and part of a name is enough:\n" +
                "> \"discord\" covers Discord.exe. Matched on the program and on its window title.\n" +
                "> She doesn't look, and says nothing, while one of these is in front.\n\n" +
                NeverWatchKey + ": \n"
            },
            {
                AskKey,
                "## Getting to know you\n\n" +
                "> 1: now and then, after you've been chatting, she asks about you and keeps your answer in me.md.\n" +
                "> 0: she never asks.\n\n" +
                AskKey + ": 1\n"
            },
            {
                Doomscroll.ListKey,
                "## Doomscroll guard\n\n" +
                "> Sites and apps Doomscroll guard keeps time on, once it's on in Mainframe > Settings > DOOMSCROLL.\n" +
                "> Comma separated, matched on the window title: tiktok, youtube shorts, instagram, reddit and x\n" +
                "> are known, and any other word counts when it's in the title or the program's name.\n\n" +
                Doomscroll.ListKey + ": " + Doomscroll.Stock + "\n"
            }
        };

        internal static string SysPath { get { string folder = Folder; return folder == null ? null : Path.Combine(folder, SysName); } }

        internal static string Stock()
        {
            StringBuilder made = new StringBuilder(Head);
            for (int each = 0; each < Sections.GetLength(0); each++) made.Append("\n").Append(Sections[each, 1]);
            return made.ToString();
        }

        internal static string Make()
        {
            string path = SysPath;
            if (path == null) return null;
            lock (gate)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    if (!File.Exists(path)) { File.WriteAllText(path, Stock(), new UTF8Encoding(false)); Forget(); return path; }
                    string had = File.ReadAllText(path);
                    Dictionary<string, string> keys = Parse(had);
                    StringBuilder adding = new StringBuilder();
                    for (int each = 0; each < Sections.GetLength(0); each++)
                        if (!keys.ContainsKey(Sections[each, 0])) adding.Append("\n").Append(Sections[each, 1]);
                    if (adding.Length > 0)
                    {
                        string ending = had.Contains("\r\n") ? "\r\n" : "\n";
                        if (had.Length > 0 && !had.EndsWith("\n", StringComparison.Ordinal)) had += ending;
                        File.WriteAllText(path, had + adding.ToString().Replace("\n", ending), new UTF8Encoding(false));
                        Forget();
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return path;
        }

        private static void Forget() { readAt = DateTime.MinValue; readLength = -1; readFrom = null; }

        internal static Dictionary<string, string> Parse(string text)
        {
            Dictionary<string, string> found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string row = raw.TrimEnd('\r').Trim();
                if (row.Length == 0 || row.StartsWith("#", StringComparison.Ordinal) || row.StartsWith(">", StringComparison.Ordinal)) continue;
                Match pair = Regex.Match(row, @"^-?[ \t]*([A-Za-z][A-Za-z ]*?)[ \t]*[:=][ \t]*(.*)$");
                if (!pair.Success) continue;
                string key = Regex.Replace(pair.Groups[1].Value, @"\s+", " ").Trim();
                if (!found.ContainsKey(key)) found[key] = pair.Groups[2].Value.Trim();
            }
            return found;
        }

        internal static string Of(string key)
        {
            string path = SysPath;
            if (path == null) return null;
            lock (gate)
            {
                try
                {
                    FileInfo file = new FileInfo(path);
                    if (!file.Exists) { said.Clear(); Forget(); return null; }
                    if (readFrom != path || file.LastWriteTimeUtc != readAt || file.Length != readLength)
                    {
                        Dictionary<string, string> fresh = Parse(File.ReadAllText(path));
                        said.Clear();
                        foreach (KeyValuePair<string, string> pair in fresh) said[pair.Key] = pair.Value;
                        readFrom = path;
                        readAt = file.LastWriteTimeUtc;
                        readLength = file.Length;
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                string value;
                return said.TryGetValue(key, out value) ? value : null;
            }
        }

        // The lists in sys.md that are about this PC rather than about her: apps she never watches, and the sites Doomscroll guard
        // keeps time on.
        internal static readonly string[] OwnLists = { NeverWatchKey, Doomscroll.ListKey };

        // sys.md from a shard, with this PC's own lists kept: whatever this PC has on them stays and the shard's are added, so
        // a shard can never take an app off the never-watch list. Everything else is the shard's. When nothing needs adding the
        // shard's text comes back exactly as it was.
        internal static string KeepLists(string incoming, string here)
        {
            if (incoming == null || here == null) return incoming;
            Dictionary<string, string> mine = Parse(here);
            string text = incoming;
            foreach (string key in OwnLists)
            {
                string had;
                // No Doomscroll line means she uses the usual sites.
                if (!mine.TryGetValue(key, out had)) had = key == Doomscroll.ListKey ? Doomscroll.Stock : "";
                text = Widen(text, key, had);
            }
            return text;
        }

        private static readonly Regex Line = new Regex(@"^([ \t]*-?[ \t]*([A-Za-z][A-Za-z ]*?)[ \t]*[:=][ \t]*)(.*?)[ \t]*$");

        private static string Widen(string text, string key, string had)
        {
            List<string> adding = new List<string>(), seen = new List<string>();
            string[] lines = text.Split('\n');
            int at = -1;
            Match found = null;
            for (int i = 0; i < lines.Length && at < 0; i++)
            {
                string row = lines[i].TrimEnd('\r');
                if (row.Trim().StartsWith("#", StringComparison.Ordinal) || row.Trim().StartsWith(">", StringComparison.Ordinal)) continue;
                Match pair = Line.Match(row);
                if (pair.Success && string.Equals(Regex.Replace(pair.Groups[2].Value, @"\s+", " ").Trim(), key, StringComparison.OrdinalIgnoreCase)) { at = i; found = pair; }
            }
            if (found != null) foreach (string one in Entries(found.Groups[3].Value)) seen.Add(Plain(one));
            foreach (string one in Entries(had))
                if (!seen.Contains(Plain(one))) { seen.Add(Plain(one)); adding.Add(one); }
            if (adding.Count == 0) return text;
            string extra = string.Join(", ", adding.ToArray());
            if (found != null)
            {
                string value = found.Groups[3].Value.Trim().TrimEnd(',', ';').TrimEnd();
                bool cr = lines[at].EndsWith("\r", StringComparison.Ordinal);
                lines[at] = found.Groups[1].Value + (value.Length == 0 ? extra : value + ", " + extra) + (cr ? "\r" : "");
                return string.Join("\n", lines);
            }
            string ending = text.Contains("\r\n") ? "\r\n" : "\n";
            if (text.Length > 0 && !text.EndsWith("\n", StringComparison.Ordinal)) text += ending;
            return text + key + ": " + extra + ending;
        }

        private static List<string> Entries(string list)
        {
            List<string> found = new List<string>();
            foreach (string one in (list ?? "").Split(',', ';'))
            {
                string name = one.Trim();
                if (name.Length > 0) found.Add(name);
            }
            return found;
        }

        // How two entries are told apart: "Discord.exe" and "discord" are the same app.
        private static string Plain(string entry)
        {
            string name = Regex.Replace(entry.Trim().Trim('"', '\''), @"\s+", " ").ToLowerInvariant();
            return name.EndsWith(".exe", StringComparison.Ordinal) ? name.Substring(0, name.Length - 4) : name;
        }

        internal static string[] NeverWatch()
        {
            string list = Of(NeverWatchKey);
            List<string> found = new List<string>();
            if (string.IsNullOrWhiteSpace(list)) return found.ToArray();
            foreach (string one in list.Split(',', ';'))
            {
                string name = (one ?? "").Trim().Trim('"', '\'');
                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
                if (name.Length >= 2) found.Add(name);
            }
            return found.ToArray();
        }

        internal static bool Skipped(string program, string title)
        {
            foreach (string one in NeverWatch())
            {
                if (!string.IsNullOrEmpty(program) && program.IndexOf(one, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (!string.IsNullOrEmpty(title) && title.IndexOf(one, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        internal static bool AsksAboutThem
        {
            get
            {
                string value = (Of(AskKey) ?? "").Trim();
                return !Regex.IsMatch(value, @"^(0|off|no|false|never)$", RegexOptions.IgnoreCase);
            }
        }
    }
}
