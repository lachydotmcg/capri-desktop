using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
#if !CROSS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
#endif
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    internal sealed class ModListing
    {
        internal string Folder, FileName, Sha, PreviewSha;
        internal string Commit;
        // The README in its folder, as the tree spells it (readme.md and README.md are different files on GitHub), or null.
        internal string ReadmeName;
        internal string Name = "", Author = "", About = "";
        // A checked download of this listing, kept from looking for updates so getting it doesn't download it again.
        internal string Fetched;
        internal long Size;
        internal int Downloads, Votes;
        internal double Rating;
        // A colour set, like Colors: Bubblegum: a settings mod the index files with skins, so it shows under Skins (Lachy, 6 Nov).
        internal bool Colours;
        internal string Title
        {
            get
            {
                if (Name.Length > 0) return Name;
                string[] words = Folder.Split(new[] { '-', '_', '.' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < words.Length; i++) words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
                return string.Join(" ", words);
            }
        }
        internal string Kind
        {
            get
            {
                string extension = Path.GetExtension(FileName);
                return string.Equals(extension, Mods.CodeExtension, StringComparison.OrdinalIgnoreCase) ? "RUNS CODE." : string.Equals(extension, Mods.SkinExtension, StringComparison.OrdinalIgnoreCase) ? "SKIN." : string.Equals(extension, Mods.SkillExtension, StringComparison.OrdinalIgnoreCase) ? "SKILL." : string.Equals(extension, Mods.CompanionExtension, StringComparison.OrdinalIgnoreCase) ? "COMPANION." : string.Equals(extension, Mods.PluginExtension, StringComparison.OrdinalIgnoreCase) ? "PLUG-IN." : Colours ? "COLOURS." : "SETTINGS.";
            }
        }
        internal string Id { get { return Path.GetFileNameWithoutExtension(FileName); } }
        internal int KindIndex
        {
            get
            {
                string extension = Path.GetExtension(FileName);
                return string.Equals(extension, Mods.CodeExtension, StringComparison.OrdinalIgnoreCase) ? 2 : string.Equals(extension, Mods.SkinExtension, StringComparison.OrdinalIgnoreCase) ? 3 : string.Equals(extension, Mods.SkillExtension, StringComparison.OrdinalIgnoreCase) ? 4 : string.Equals(extension, Mods.CompanionExtension, StringComparison.OrdinalIgnoreCase) ? 3 : string.Equals(extension, Mods.PluginExtension, StringComparison.OrdinalIgnoreCase) ? 5 : Colours ? 3 : 1;
            }
        }
    }

    internal sealed class ModStats
    {
        internal int Downloads, Votes;
        internal double Rating;
    }

    internal static class ModDirectory
    {
        internal const string Page = "https://github.com/lachydotmcg/capri-mods";
        internal static readonly string[] Kinds = { "All", "Settings", "Code", "Skins", "Skills", "Plug-ins" };
        internal static readonly string[] Sorts = { "A to Z", "Downloads", "Top rated" };
        private const string Api = "https://api.github.com/repos/lachydotmcg/capri-mods/git/";
        private const long Largest = 96L * 1024 * 1024;
        private const long LargestList = 16L * 1024 * 1024;
        private const long LargestPreview = 2L * 1024 * 1024;
        private const long LargestIndex = 2L * 1024 * 1024;
        private const long LargestReadme = 256L * 1024;
        private const int WidestPreview = 4096, PreviewWide = 444;
        private const string RawRoot = "https://raw.githubusercontent.com/lachydotmcg/capri-mods/";
        private const string Raw = RawRoot + "HEAD/";
        internal const string IndexPage = Raw + "index.json";
        internal const string TreePage = Raw + "tree.json";
        internal const string TreeApi = Api + "trees/HEAD?recursive=1";
        internal const string MirrorRoot = "https://capri-reactions.lachydotmcg.workers.dev/mods/raw/";
        internal const string TreeMirror = MirrorRoot + "HEAD/tree.json";
        private static long rawRestsUntil;
        internal static string KeptFolder = Path.Combine(Path.GetTempPath(), "capri-mod-directory");
        internal const string StatsPage = "https://capri-reactions.lachydotmcg.workers.dev/mods";
        private static readonly byte[] PngStart = { 137, 80, 78, 71, 13, 10, 26, 10 };
        private static readonly Regex PreviewFile = new Regex(@"^mods/([A-Za-z0-9][A-Za-z0-9._-]{0,63})/preview\.png$");
        private static readonly Regex ReadmeFile = new Regex(@"^mods/([A-Za-z0-9][A-Za-z0-9._-]{0,63})/((?i:README\.md))$");
        // The README lines View has read this session, by folder. Reads finish on worker threads, so it's locked.
        private static readonly Dictionary<string, List<string>> Readmes = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        internal static string PreviewFolder = Path.Combine(Path.GetTempPath(), "capri-mod-previews");
        internal static Func<string, string, byte[]> Post = Push;
        private static readonly Regex Listed = new Regex(@"^mods/([A-Za-z0-9][A-Za-z0-9._-]{0,63})/([A-Za-z0-9][A-Za-z0-9._-]{0,63}\.capri-(?:mod|code|skin|skill|companion|plugin))$");
        private static readonly Regex Blob = new Regex(@"^[0-9a-f]{40}$");
        internal static Func<string, long, byte[]> Get = delegate(string url, long most) { return Fetch(url, most, 15000, 30000); };
        // View's README waits 4 seconds at most, so a slow connection gets the mod's description instead of a long wait.
        internal static Func<string, long, byte[]> GetSoon = delegate(string url, long most) { return Fetch(url, most, 4000, 4000); };

        [DataContract]
        private sealed class Tree
        {
            [DataMember(Name = "tree")] public TreeEntry[] Entries;
            [DataMember(Name = "commit")] public string Commit;
        }

        [DataContract]
        private sealed class TreeEntry
        {
            [DataMember(Name = "path")] public string Path;
            [DataMember(Name = "type")] public string Type;
            [DataMember(Name = "sha")] public string Sha;
            [DataMember(Name = "size")] public long Size;
        }

        [DataContract]
        private sealed class IndexBody
        {
            [DataMember(Name = "format")] public int Format;
            [DataMember(Name = "mods")] public IndexEntry[] Mods;
        }

        [DataContract]
        private sealed class IndexEntry
        {
            [DataMember(Name = "folder")] public string Folder;
            [DataMember(Name = "file")] public string File;
            [DataMember(Name = "name")] public string Name;
            [DataMember(Name = "author")] public string Author;
            [DataMember(Name = "about")] public string About;
            [DataMember(Name = "kind")] public string Kind;
        }

        [DataContract]
        private sealed class StatsBody
        {
            [DataMember(Name = "mods")] public StatsEntry[] Mods;
        }

        [DataContract]
        private sealed class StatsEntry
        {
            [DataMember(Name = "folder")] public string Folder;
            [DataMember(Name = "downloads")] public int Downloads;
            [DataMember(Name = "rating")] public double Rating;
            [DataMember(Name = "votes")] public int Votes;
        }

        internal static List<ModListing> Browse()
        {
            string trouble;
            return Browse(out trouble);
        }

        internal static List<ModListing> BrowseNow()
        {
            string trouble;
            List<ModListing> found = Browse(out trouble);
            if (trouble != null) throw new ModException(trouble);
            return found;
        }

        internal static List<ModListing> Browse(out string trouble)
        {
            trouble = null;
            byte[] tree = null;
            List<ModListing> found = null;
            Exception failed = null;
            foreach (string page in new[] { TreePage, TreeMirror, TreeApi })
            {
                if (page == TreeMirror && !(failed is WebException && Unreachable((WebException)failed))) continue;
                try
                {
                    tree = Get(page, LargestList);
                    found = Parse(tree);
                    break;
                }
                catch (Exception error)
                {
                    tree = null;
                    if (page != TreeMirror) failed = error;
                }
            }
            byte[] index = null;
            if (found != null)
            {
                try { index = RawOrMirror("HEAD", "index.json", LargestIndex, Get, false); }
                catch (Exception) { }
                Keep(tree, index);
            }
            else
            {
                DateTime when;
                if (!Kept(out tree, out index, out when)) throw new ModException(Trouble(failed));
                try { found = Parse(tree); }
                catch (ModException) { throw new ModException(Trouble(failed)); }
                trouble = Trouble(failed) + " Showing the list from " + Ago(when) + ".";
            }
            try { ReadIndex(found, index); }
            catch (Exception) { }
            return found;
        }

        private static void Keep(byte[] tree, byte[] index)
        {
            try
            {
                Directory.CreateDirectory(KeptFolder);
                Save(Path.Combine(KeptFolder, "tree.json"), tree);
                if (index != null && index.Length <= LargestIndex) Save(Path.Combine(KeptFolder, "index.json"), index);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static void Save(string path, byte[] bytes)
        {
            string fresh = path + ".new";
            File.WriteAllBytes(fresh, bytes);
            if (File.Exists(path)) File.Replace(fresh, path, null);
            else File.Move(fresh, path);
        }

        private static bool Kept(out byte[] tree, out byte[] index, out DateTime when)
        {
            tree = index = null;
            when = DateTime.MinValue;
            try
            {
                string treeFile = Path.Combine(KeptFolder, "tree.json"), indexFile = Path.Combine(KeptFolder, "index.json");
                if (!File.Exists(treeFile) || new FileInfo(treeFile).Length > LargestList) return false;
                tree = File.ReadAllBytes(treeFile);
                when = File.GetLastWriteTime(treeFile);
                if (File.Exists(indexFile) && new FileInfo(indexFile).Length <= LargestIndex) index = File.ReadAllBytes(indexFile);
                return true;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            tree = index = null;
            return false;
        }

        internal static string Ago(DateTime when)
        {
            TimeSpan gone = DateTime.Now - when;
            if (gone < TimeSpan.FromMinutes(2)) return "a moment ago";
            if (gone < TimeSpan.FromHours(2)) return (int)gone.TotalMinutes + " minutes ago";
            if (gone < TimeSpan.FromDays(2)) return (int)gone.TotalHours + " hours ago";
            return (int)gone.TotalDays + " days ago";
        }

        internal static string Trouble(Exception error)
        {
            if (error == null) return "Couldn't reach the mods directory.";
            if (error is ModException) return error.Message;
            WebException web = error as WebException;
            HttpWebResponse answer = web != null ? web.Response as HttpWebResponse : null;
            if (answer != null)
            {
                int code = (int)answer.StatusCode;
                string left = answer.Headers["x-ratelimit-remaining"], reset = answer.Headers["x-ratelimit-reset"];
                if (code == 429 || code == 403 && left == "0")
                {
                    long at;
                    string again = long.TryParse(reset, NumberStyles.None, CultureInfo.InvariantCulture, out at) && at > 0 && at < 32503680000L
                        ? " It resets at " + DateTimeOffset.FromUnixTimeSeconds(at).ToLocalTime().ToString("t", CultureInfo.CurrentCulture) + "." : " It resets within the hour.";
                    return "GitHub's hourly limit for the mods directory is used up on your network." + again;
                }
                return "The mods directory couldn't be reached: GitHub answered " + code + " " + answer.StatusDescription + ".";
            }
            if (web != null && web.Status == WebExceptionStatus.Timeout) return "The mods directory took too long to answer.";
            if (web != null && (web.Status == WebExceptionStatus.NameResolutionFailure || web.Status == WebExceptionStatus.ConnectFailure || web.Status == WebExceptionStatus.ProxyNameResolutionFailure))
                return "Couldn't reach GitHub for the mods directory. Check your internet connection.";
            return "Couldn't reach the mods directory: " + error.Message;
        }

        private static void ReadIndex(List<ModListing> listings, byte[] json)
        {
            if (json == null || json.Length > LargestIndex) return;
            IndexBody index;
            using (MemoryStream body = new MemoryStream(json)) index = (IndexBody)new DataContractJsonSerializer(typeof(IndexBody)).ReadObject(body);
            if (index == null || index.Format != 1) return;
            Dictionary<string, ModListing> listed = new Dictionary<string, ModListing>(StringComparer.Ordinal);
            foreach (ModListing listing in listings) listed[listing.Folder + "/" + listing.FileName] = listing;
            foreach (IndexEntry entry in index.Mods ?? new IndexEntry[0])
            {
                if (entry == null || entry.Folder == null || entry.File == null) continue;
                ModListing listing;
                if (!listed.TryGetValue(entry.Folder + "/" + entry.File, out listing)) continue;
                listing.Name = Plain(entry.Name, 120);
                listing.Author = Plain(entry.Author, 80);
                listing.About = Plain(entry.About, 600);
                // Only a settings mod can move, and only to Skins: the index never makes code or a skill look like something else.
                listing.Colours = entry.Kind == "skin" && string.Equals(Path.GetExtension(listing.FileName), Mods.Extension, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static string Plain(string value, int most)
        {
            string line = Regex.Replace(value ?? "", @"[\p{Cc}\p{Cf}\s]+", " ").Trim();
            if (line.Length > most) line = line.Substring(0, char.IsHighSurrogate(line[most - 1]) ? most - 1 : most).TrimEnd();
            return line;
        }

        internal static List<ModListing> Parse(byte[] json)
        {
            Tree tree;
            try
            {
                using (MemoryStream body = new MemoryStream(json)) tree = (Tree)new DataContractJsonSerializer(typeof(Tree)).ReadObject(body);
            }
            catch (SerializationException) { throw new ModException("The mods directory sent something I can't read."); }
            List<ModListing> found = new List<ModListing>();
            string commit = tree.Commit != null && Blob.IsMatch(tree.Commit) ? tree.Commit : null;
            Dictionary<string, string> previews = new Dictionary<string, string>();
            Dictionary<string, string> readmes = new Dictionary<string, string>();
            foreach (TreeEntry entry in tree.Entries ?? new TreeEntry[0])
            {
                if (entry == null || entry.Type != "blob" || entry.Path == null || entry.Sha == null || entry.Size <= 0 || entry.Size > LargestPreview || !Blob.IsMatch(entry.Sha)) continue;
                Match picture = PreviewFile.Match(entry.Path);
                if (picture.Success && !picture.Groups[1].Value.Contains("..")) previews[picture.Groups[1].Value] = entry.Sha;
            }
            foreach (TreeEntry entry in tree.Entries ?? new TreeEntry[0])
            {
                if (entry == null || entry.Type != "blob" || entry.Path == null || entry.Sha == null || entry.Size <= 0 || entry.Size > LargestReadme || !Blob.IsMatch(entry.Sha)) continue;
                Match readme = ReadmeFile.Match(entry.Path);
                if (!readme.Success || readme.Groups[1].Value.Contains("..")) continue;
                string folder = readme.Groups[1].Value, name = readme.Groups[2].Value;
                if (!readmes.ContainsKey(folder) || name == "README.md") readmes[folder] = name;
            }
            foreach (TreeEntry entry in tree.Entries ?? new TreeEntry[0])
            {
                if (entry == null || entry.Type != "blob" || entry.Path == null || entry.Sha == null || entry.Size <= 0 || entry.Size > Largest || !Blob.IsMatch(entry.Sha)) continue;
                Match match = Listed.Match(entry.Path);
                if (!match.Success || match.Groups[1].Value.Contains("..") || match.Groups[2].Value.Contains("..")) continue;
                string previewSha, readmeName;
                previews.TryGetValue(match.Groups[1].Value, out previewSha);
                readmes.TryGetValue(match.Groups[1].Value, out readmeName);
                found.Add(new ModListing { Folder = match.Groups[1].Value, FileName = match.Groups[2].Value, Sha = entry.Sha, Size = entry.Size, PreviewSha = previewSha, ReadmeName = readmeName, Commit = commit });
            }
            found.Sort(delegate(ModListing a, ModListing b) { return Named(a, b); });
            return found;
        }

        // The first few useful lines of a mod's README for View (issue #221), read from raw.githubusercontent.com, which has
        // no API rate limit, once a session. Null when the mod has no README. A read that fails throws and keeps nothing, so
        // the next View tries again; a README with nothing useful is kept as no lines.
        internal static List<string> Readme(ModListing listing)
        {
            if (listing.ReadmeName == null) return null;
            List<string> kept = ReadmeKept(listing);
            if (kept != null) return kept;
            List<string> lines = ReadmeLines(Encoding.UTF8.GetString(RawOrMirror(At(listing), "mods/" + listing.Folder + "/" + listing.ReadmeName, LargestReadme, GetSoon, false)));
            lock (Readmes)
            {
                if (Readmes.TryGetValue(listing.Folder, out kept)) return kept;
                Readmes[listing.Folder] = lines;
            }
            return lines;
        }

        internal static List<string> ReadmeKept(ModListing listing)
        {
            lock (Readmes)
            {
                List<string> kept;
                return Readmes.TryGetValue(listing.Folder, out kept) ? kept : null;
            }
        }

        internal static void ForgetReadmes()
        {
            lock (Readmes) Readmes.Clear();
        }

        // A README's opening as plain lines, at most 5 and 400 characters: paragraphs and list items joined into one line each,
        // and headings only with a line under them. Badges, pictures, HTML, link-only lines, code, tables, comments, its own
        // title and the directory template's Kind and Made by lines are left out, since the window shows those already.
        internal static List<string> ReadmeLines(string text)
        {
            List<string> lines = new List<string>();
            text = text ?? "";
            if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
            string paragraph = "", heading = null;
            bool comment = false, titleSeen = false;
            char fenced = '\0';
            int fenceLength = 0;
            using (StringReader read = new StringReader(text))
            {
                string source;
                while ((source = read.ReadLine()) != null)
                {
                    // Only a line's start is read, so one giant line can't stall the patterns below.
                    if (source.Length > 1000) source = source.Substring(0, 1000);
                    bool skip = fenced != '\0';
                    if (skip)
                    {
                        // Code ends at a fence like the one that opened it, in a quote too.
                        Match end = Regex.Match(source, @"^\s*(?:>\s*)*(`{3,}|~{3,})\s*$");
                        if (end.Success && end.Groups[1].Value[0] == fenced && end.Groups[1].Length >= fenceLength) fenced = '\0';
                    }
                    else
                    {
                        StringBuilder outside = new StringBuilder();
                        int at = 0;
                        while (at < source.Length)
                        {
                            int mark = source.IndexOf(comment ? "-->" : "<!--", at, StringComparison.Ordinal);
                            if (mark < 0)
                            {
                                if (!comment) outside.Append(source, at, source.Length - at);
                                break;
                            }
                            if (!comment) outside.Append(source, at, mark - at);
                            at = mark + (comment ? 3 : 4);
                            comment = !comment;
                        }
                        source = Regex.Replace(outside.ToString(), @"^\s*(?:>\s*)+", "");
                        Match fence = Regex.Match(source, @"^\s*(`{3,}|~{3,})");
                        if (fence.Success)
                        {
                            fenced = fence.Groups[1].Value[0];
                            fenceLength = fence.Groups[1].Length;
                            // A "<!--" after the fence is code, not the start of a comment.
                            comment = false;
                            skip = true;
                        }
                    }
                    if (skip) source = "";
                    Match item = Regex.Match(source, @"^\s*(?:([-*+])|(\d+)[.)])\s+");
                    string prefix = "";
                    if (item.Success)
                    {
                        source = Regex.Replace(source.Substring(item.Length), @"^\[[ xX]\]\s*", "");
                        prefix = item.Groups[1].Success ? "\u2022 " : item.Groups[2].Value + ". ";
                    }
                    Match head = Regex.Match(source, @"^\s*(#{1,6})(?:\s+|$)(.*)$");
                    if (head.Success) source = Regex.Replace(head.Groups[2].Value, @"\s+#+\s*$", "");
                    skip = skip || Regex.IsMatch(source, @"^\s*\||^\s*\[[^\]]+\]:|^(?:\s*[-=*_]){3,}\s*$");
                    string clean = "";
                    if (!skip)
                    {
                        // With its links, addresses and tags taken out, a line needs words of its own: badges, pictures and
                        // lines like [Website](..) | [Discord](..) don't have any.
                        string words = ReadmeLinks(source, false);
                        words = Regex.Replace(words, @"<?https?://[^\s<>]+>?|</?[A-Za-z][^>]*>", "", RegexOptions.IgnoreCase);
                        clean = ReadmeText(source);
                        skip = !Regex.IsMatch(words, @"[\p{L}\p{N}]") || !Regex.IsMatch(clean, @"[\p{L}\p{N}]")
                            || (item.Success && Regex.IsMatch(clean, @"^(?:Kind|Made by)\s*:", RegexOptions.IgnoreCase));
                    }
                    if ((skip || item.Success || head.Success) && paragraph.Length > 0)
                    {
                        if (!KeepReadme(lines, heading, paragraph)) return lines;
                        paragraph = "";
                        heading = null;
                    }
                    if (skip)
                    {
                        // A heading with no words, or only a link, still ends the section before it.
                        if (head.Success) heading = null;
                        continue;
                    }
                    if (head.Success)
                    {
                        // Its first # heading before any line is the README's title, the mod's name, which the window shows.
                        bool title = head.Groups[1].Length == 1 && !titleSeen && lines.Count == 0;
                        if (head.Groups[1].Length == 1) titleSeen = true;
                        heading = title ? null : clean;
                        continue;
                    }
                    paragraph += (paragraph.Length > 0 ? " " : prefix) + clean;
                    // It can't fit whole anyway, so a giant paragraph isn't read any further.
                    if (paragraph.Length > 400)
                    {
                        KeepReadme(lines, heading, paragraph);
                        return lines;
                    }
                }
            }
            if (paragraph.Length > 0) KeepReadme(lines, heading, paragraph);
            return lines;
        }

        private static string ReadmeLinks(string text, bool words)
        {
            text = Regex.Replace(text, @"!\[[^\]]*\](?:\((?:[^()]|\([^()]*\))*\)|\[[^\]]*\])", "");
            return Regex.Replace(text, @"\[([^\]]*)\](?:\((?:[^()]|\([^()]*\))*\)|\[[^\]]*\])", words ? "$1" : "");
        }

        private static string ReadmeText(string text)
        {
            text = ReadmeLinks(text, true);
            text = Regex.Replace(text, @"<(https?://[^<>\s]+)>", "$1", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"<br\b[^>]*>", " ", RegexOptions.IgnoreCase);
            // Only tags: "1 < 2 and 3 > 2" stays as it is.
            text = Regex.Replace(text, @"</?[A-Za-z][^>]*>", "");
            text = WebUtility.HtmlDecode(text).Replace("**", "").Replace("__", "").Replace("~~", "").Replace("`", "");
            text = Regex.Replace(text, @"(?<![\w*])[*_](\S(?:.*?\S)?)[*_](?![\w*])", "$1");
            text = Regex.Replace(text, @"\\([\p{P}\p{S}])", "$1");
            text = Regex.Replace(text, @"\p{Cf}", "");
            return Regex.Replace(text, @"[\p{Cc}\s]+", " ").Trim();
        }

        // Adds a finished paragraph or item, with the heading above it, and says whether there's room for more. A line that
        // doesn't fit is cut after a word and ends in "...", unless fewer than 40 characters are left; a heading only goes in
        // with its line.
        private static bool KeepReadme(List<string> lines, string heading, string text)
        {
            int left = 400;
            foreach (string line in lines) left -= line.Length;
            if (heading != null)
            {
                int under = left - heading.Length;
                if (lines.Count >= 4 || under <= 0 || (text.Length > under && under < 40)) return false;
                lines.Add(heading);
                left = under;
            }
            if (text.Length > left)
            {
                if (left >= 40)
                {
                    string cut = text.Substring(0, left - 3);
                    int space = cut.LastIndexOf(' ');
                    if (space > 0) cut = cut.Substring(0, space);
                    cut = cut.TrimEnd();
                    if (cut.Length > 0 && char.IsHighSurrogate(cut[cut.Length - 1])) cut = cut.Substring(0, cut.Length - 1);
                    lines.Add(cut + "...");
                }
                return false;
            }
            lines.Add(text);
            return lines.Count < 5 && text.Length < left;
        }

        private static int Named(ModListing a, ModListing b)
        {
            return StringComparer.OrdinalIgnoreCase.Compare(a.Folder + "/" + a.FileName, b.Folder + "/" + b.FileName);
        }

        internal static List<ModListing> Filter(List<ModListing> listings, string search, int kind)
        {
            string[] words = (search ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            return listings.FindAll(delegate(ModListing listing)
            {
                if (kind != 0 && listing.KindIndex != kind) return false;
                string named = listing.Folder + " " + listing.FileName + " " + listing.Title + " " + listing.Author + " " + listing.About;
                foreach (string word in words) if (named.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) return false;
                return true;
            });
        }

        internal static List<ModListing> Sort(List<ModListing> listings, int order)
        {
            if (order <= 0 || order >= Sorts.Length) return listings;
            List<ModListing> sorted = new List<ModListing>(listings);
            if (order == 1) sorted.Sort(delegate(ModListing a, ModListing b)
            {
                int by = b.Downloads.CompareTo(a.Downloads);
                return by != 0 ? by : Named(a, b);
            });
            else sorted.Sort(delegate(ModListing a, ModListing b)
            {
                int by = (a.Votes > 0 ? 0 : 1).CompareTo(b.Votes > 0 ? 0 : 1);
                if (by == 0) by = b.Rating.CompareTo(a.Rating);
                if (by == 0) by = b.Votes.CompareTo(a.Votes);
                return by != 0 ? by : Named(a, b);
            });
            return sorted;
        }

        // The directory's listings for installed mods it now has a different file for: same id and kind, and the installed copy's
        // git fingerprint isn't the listing's. Settings and skill mods are saved as text without a byte order mark, so a copy
        // that only lost one still counts as the same. Mods that aren't in the directory, or can't be read, are left out.
        internal static List<ModListing> Updates(List<ModListing> listings, List<Mod> installed)
        {
            List<ModListing> found = new List<ModListing>();
            byte[] mark = { 0xEF, 0xBB, 0xBF };
            foreach (Mod mod in installed)
            {
                if (mod == null || mod.File == null || mod.Path == null || mod.Starter) continue;
                ModListing listing = listings.Find(delegate(ModListing each)
                {
                    return string.Equals(each.Id, mod.File.Id, StringComparison.OrdinalIgnoreCase) && string.Equals(Path.GetExtension(each.FileName), Path.GetExtension(mod.Path), StringComparison.OrdinalIgnoreCase);
                });
                if (listing == null) continue;
                byte[] bytes;
                try
                {
                    if (!File.Exists(mod.Path) || new FileInfo(mod.Path).Length > Largest) continue;
                    bytes = File.ReadAllBytes(mod.Path);
                }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                if (BlobSha(bytes) == listing.Sha) continue;
                bool text = !string.Equals(Path.GetExtension(mod.Path), Mods.CodeExtension, StringComparison.OrdinalIgnoreCase) && !string.Equals(Path.GetExtension(mod.Path), Mods.SkinExtension, StringComparison.OrdinalIgnoreCase) && !string.Equals(Path.GetExtension(mod.Path), Mods.CompanionExtension, StringComparison.OrdinalIgnoreCase) && !string.Equals(Path.GetExtension(mod.Path), Mods.PluginExtension, StringComparison.OrdinalIgnoreCase);
                if (text && listing.Size == bytes.Length + mark.Length)
                {
                    byte[] marked = new byte[bytes.Length + mark.Length];
                    Array.Copy(mark, marked, mark.Length);
                    Array.Copy(bytes, 0, marked, mark.Length, bytes.Length);
                    if (BlobSha(marked) == listing.Sha) continue;
                }
                found.Add(listing);
            }
            found.Sort(Named);
            return found;
        }

        // Of the listings Updates found, the ones that are really newer: each is downloaded and checked, and one whose version
        // isn't above the installed copy's, like someone's own mod that shares a directory mod's id, is dropped. When either
        // side has no version, a different file counts as newer. Each kept listing holds its download in Fetched.
        internal static List<ModListing> Newer(List<ModListing> candidates, List<Mod> installed, string under)
        {
            List<ModListing> newer = new List<ModListing>();
            foreach (ModListing listing in candidates)
            {
                Mod mine = installed.Find(mod => mod != null && mod.File != null && string.Equals(mod.File.Id, listing.Id, StringComparison.OrdinalIgnoreCase));
                string file;
                try { file = Download(listing, under); }
                catch (Exception error)
                {
                    if (!(error is ModException || error is IOException || error is UnauthorizedAccessException || error is WebException)) throw;
                    // Getting it will try again and say what went wrong.
                    newer.Add(listing);
                    continue;
                }
                int? order = Compare(Mods.VersionIn(file), mine != null ? mine.File.Version : null);
                if (order.HasValue && order.Value <= 0)
                {
                    Clean(file);
                    continue;
                }
                listing.Fetched = file;
                newer.Add(listing);
            }
            return newer;
        }

        // Which of two versions like 1.10.2 is higher, by their numbers in order, or null when either has no numbers.
        internal static int? Compare(string theirs, string mine)
        {
            MatchCollection a = Regex.Matches(theirs ?? "", @"\d+"), b = Regex.Matches(mine ?? "", @"\d+");
            if (a.Count == 0 || b.Count == 0) return null;
            for (int i = 0; i < Math.Max(a.Count, b.Count); i++)
            {
                decimal x = i < a.Count ? decimal.Parse(a[i].Value.Length > 20 ? a[i].Value.Substring(0, 20) : a[i].Value, CultureInfo.InvariantCulture) : 0;
                decimal y = i < b.Count ? decimal.Parse(b[i].Value.Length > 20 ? b[i].Value.Substring(0, 20) : b[i].Value, CultureInfo.InvariantCulture) : 0;
                if (x != y) return x > y ? 1 : -1;
            }
            return 0;
        }

        // Deletes the downloads kept for listings that won't be used now.
        internal static void Forget(List<ModListing> listings)
        {
            if (listings == null) return;
            foreach (ModListing listing in listings)
                if (listing.Fetched != null)
                {
                    Clean(listing.Fetched);
                    listing.Fetched = null;
                }
        }

        // "Galaxy", "Galaxy and Ember", "Galaxy, Ember and 3 more".
        internal static string Names(List<ModListing> listings)
        {
            List<string> titles = listings.ConvertAll(listing => listing.Title);
            if (titles.Count <= 2) return string.Join(" and ", titles.ToArray());
            if (titles.Count == 3) return titles[0] + ", " + titles[1] + " and " + titles[2];
            return titles[0] + ", " + titles[1] + " and " + (titles.Count - 2) + " more";
        }

        private static string At(ModListing listing)
        {
            return listing.Commit ?? "HEAD";
        }

        private static byte[] RawOrMirror(string at, string path, long most, Func<string, long, byte[]> get, bool rest)
        {
            string raw = RawRoot + at + "/" + path, mirror = MirrorRoot + at + "/" + path;
            if (rest && DateTime.UtcNow.Ticks < Interlocked.Read(ref rawRestsUntil))
            {
                try { return get(mirror, most); }
                catch (Exception) { }
                return get(raw, most);
            }
            try { return get(raw, most); }
            catch (WebException error)
            {
                if (!Unreachable(error)) throw;
                if (rest) Interlocked.Exchange(ref rawRestsUntil, DateTime.UtcNow.AddMinutes(10).Ticks);
                try { return get(mirror, most); }
                catch (Exception) { throw error; }
            }
        }

        private static bool Unreachable(WebException error)
        {
            HttpWebResponse answer = error.Response as HttpWebResponse;
            return answer == null || answer.StatusCode != HttpStatusCode.NotFound;
        }

        internal static void RawBack() { Interlocked.Exchange(ref rawRestsUntil, 0); }

        private static bool Matches(byte[] bytes, ModListing listing)
        {
            return bytes != null && bytes.Length == listing.Size && BlobSha(bytes) == listing.Sha;
        }

        private static readonly HashSet<string> fetched = new HashSet<string>(StringComparer.Ordinal);

        internal static bool Fetched(string hash) { lock (fetched) return hash != null && fetched.Contains(hash); }

        internal static string Download(ModListing listing, string under)
        {
            byte[] bytes = null;
            try { bytes = RawOrMirror(At(listing), "mods/" + listing.Folder + "/" + listing.FileName, Largest, Get, true); }
            catch (Exception) { }
            if (!Matches(bytes, listing)) bytes = Get(Api + "blobs/" + listing.Sha, Largest);
            if (!Matches(bytes, listing)) throw new ModException(listing.FileName + " didn't match what the directory listed, so it wasn't installed.");
            lock (fetched) fetched.Add(Mods.HashOf(bytes));
            string folder = Path.Combine(under, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, Path.GetFileName(listing.FileName));
            File.WriteAllBytes(file, bytes);
            return file;
        }

        internal static byte[] Preview(ModListing listing, string cache)
        {
            if (listing.PreviewSha == null) return null;
            string kept = Path.Combine(cache, listing.PreviewSha + ".png");
            try
            {
                if (File.Exists(kept))
                {
                    byte[] saved = File.ReadAllBytes(kept);
                    if (saved.Length <= LargestPreview && BlobSha(saved) == listing.PreviewSha) return saved;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            byte[] bytes = RawOrMirror(At(listing), "mods/" + listing.Folder + "/preview.png", LargestPreview, Get, true);
            if (BlobSha(bytes) != listing.PreviewSha || !IsPng(bytes)) throw new ModException(listing.Folder + "'s preview didn't match what the directory listed.");
            try
            {
                Directory.CreateDirectory(cache);
                File.WriteAllBytes(kept, bytes);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return bytes;
        }

        internal static bool IsPng(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 24) return false;
            for (int i = 0; i < PngStart.Length; i++) if (bytes[i] != PngStart[i]) return false;
            return true;
        }

        internal static long BigEndian(byte[] bytes, int at)
        {
            return ((long)bytes[at] << 24) | ((long)bytes[at + 1] << 16) | ((long)bytes[at + 2] << 8) | bytes[at + 3];
        }

#if !CROSS
        internal static Image Picture(byte[] bytes)
        {
            if (!IsPng(bytes)) return null;
            long wide = BigEndian(bytes, 16), tall = BigEndian(bytes, 20);
            if (wide < 1 || tall < 1 || wide > WidestPreview || tall > WidestPreview) return null;
            try
            {
                using (MemoryStream body = new MemoryStream(bytes))
                using (Image read = Image.FromStream(body))
                {
                    int width = Math.Min(PreviewWide, read.Width), height = Math.Max(1, (int)Math.Round(read.Height * (double)width / read.Width));
                    Bitmap small = new Bitmap(width, height);
                    using (Graphics paint = Graphics.FromImage(small))
                    {
                        paint.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        paint.DrawImage(read, 0, 0, width, height);
                    }
                    return small;
                }
            }
            catch (ArgumentException) { return null; }
            catch (ExternalException) { return null; }
            catch (OutOfMemoryException) { return null; }
        }
#else
        internal static Avalonia.Media.Imaging.Bitmap Picture(byte[] bytes)
        {
            if (!IsPng(bytes)) return null;
            long wide = BigEndian(bytes, 16), tall = BigEndian(bytes, 20);
            if (wide < 1 || tall < 1 || wide > WidestPreview || tall > WidestPreview) return null;
            try
            {
                using (MemoryStream body = new MemoryStream(bytes))
                    return Avalonia.Media.Imaging.Bitmap.DecodeToWidth(body, (int)Math.Min(PreviewWide, wide));
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (NotSupportedException) { return null; }
        }
#endif

        internal static Dictionary<string, ModStats> Stats()
        {
            StatsBody body;
            try
            {
                using (MemoryStream read = new MemoryStream(Get(StatsPage, LargestPreview))) body = (StatsBody)new DataContractJsonSerializer(typeof(StatsBody)).ReadObject(read);
            }
            catch (SerializationException) { throw new ModException("The mods directory's numbers couldn't be read."); }
            Dictionary<string, ModStats> found = new Dictionary<string, ModStats>(StringComparer.OrdinalIgnoreCase);
            foreach (StatsEntry entry in body.Mods ?? new StatsEntry[0])
                if (entry != null && entry.Folder != null) found[entry.Folder] = new ModStats { Downloads = Math.Max(0, entry.Downloads), Rating = Math.Max(0, Math.Min(5, entry.Rating)), Votes = Math.Max(0, entry.Votes) };
            return found;
        }

        internal static void Apply(List<ModListing> listings, Dictionary<string, ModStats> stats)
        {
            foreach (ModListing listing in listings)
            {
                ModStats found;
                if (!stats.TryGetValue(listing.Folder, out found)) continue;
                listing.Downloads = found.Downloads;
                listing.Rating = found.Rating;
                listing.Votes = found.Votes;
            }
        }

        internal static string RatingLine(ModListing listing)
        {
            return listing.Votes == 0 ? "No ratings" : listing.Rating.ToString("0.0", CultureInfo.InvariantCulture) + " (" + listing.Votes + ")";
        }

        internal static string DownloadLine(ModListing listing)
        {
            string count = listing.Downloads >= 1000000 ? (listing.Downloads / 1000000.0).ToString("0.#", CultureInfo.InvariantCulture) + "M" : listing.Downloads >= 1000 ? (listing.Downloads / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + "K" : listing.Downloads.ToString(CultureInfo.InvariantCulture);
            return count + (listing.Downloads == 1 ? " download" : " downloads");
        }

        internal static void CountDownload(string folder)
        {
            Post(StatsPage + "/download", "{\"folder\":\"" + folder + "\"}");
        }

        internal static ModStats Rate(string folder, int stars)
        {
            byte[] answer = Post(StatsPage + "/rate", "{\"folder\":\"" + folder + "\",\"stars\":" + stars + "}");
            StatsEntry entry;
            try
            {
                using (MemoryStream read = new MemoryStream(answer)) entry = (StatsEntry)new DataContractJsonSerializer(typeof(StatsEntry)).ReadObject(read);
            }
            catch (SerializationException) { throw new ModException("Your rating's answer couldn't be read."); }
            return new ModStats { Downloads = Math.Max(0, entry.Downloads), Rating = Math.Max(0, Math.Min(5, entry.Rating)), Votes = Math.Max(0, entry.Votes) };
        }

        internal sealed class ModSubmitResult
        {
            internal bool Ok;
            internal string PrUrl, Message;
            internal int PrNumber;
        }

        [DataContract]
        private sealed class SubmitReply
        {
            [DataMember(Name = "ok")] public bool Ok;
            [DataMember(Name = "pr_url")] public string PrUrl;
            [DataMember(Name = "pr_number")] public int PrNumber;
            [DataMember(Name = "message")] public string Message;
            [DataMember(Name = "error")] public string Error;
        }

        private static string JsonStr(string s)
        {
            if (s == null) return "\"\"";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\t') sb.Append("\\t");
                else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append('"');
            return sb.ToString();
        }

        internal static string SubmissionKind(Mod mod)
        {
            return mod.Pack != null ? "companion" : mod.Code ? "code" : mod.Skin ? "skin" : mod.Skill ? "skill" : mod.Plugin ? "plugin" : "settings";
        }

        internal static ModSubmitResult SubmitDirect(Mod mod, string username, string about, string previewPath)
        {
            if (mod == null || string.IsNullOrEmpty(mod.Path) || !File.Exists(mod.Path))
                return new ModSubmitResult { Ok = false, Message = "Couldn't find your mod file on disk." };
            string user = (username ?? "").Trim();
            if (!Regex.IsMatch(user, @"\A[A-Za-z0-9][A-Za-z0-9._ -]{1,31}\z"))
                return new ModSubmitResult { Ok = false, Message = "Start with a letter or number. Use 2–32 letters, numbers, spaces, dots, underscores or hyphens." };
            string id = (mod.File != null ? mod.File.Id : null) ?? Path.GetFileNameWithoutExtension(mod.Path);
            id = Regex.Replace(id.Trim().ToLowerInvariant(), @"[^a-z0-9-]+", "-").Trim('-');
            if (id.Length < 2) id = "mod-" + id;
            if (id.Length > 48) id = id.Substring(0, 48).TrimEnd('-');
            string name = (mod.File != null && !string.IsNullOrEmpty(mod.File.Name)) ? mod.File.Name.Trim() : id;
            string kind = SubmissionKind(mod);

            byte[] modBytes;
            try
            {
                if (new FileInfo(mod.Path).Length > 5 * 1024 * 1024)
                    return new ModSubmitResult { Ok = false, Message = "Mod file is over 5 MB. Use Fork capri-mods instead." };
                modBytes = File.ReadAllBytes(mod.Path);
            }
            catch (Exception error) { return new ModSubmitResult { Ok = false, Message = "Couldn't read mod file: " + error.Message }; }
            if (modBytes.Length > 5 * 1024 * 1024)
                return new ModSubmitResult { Ok = false, Message = "Mod file is over 5 MB — use Fork capri-mods instead." };

            string previewB64 = null;
            if (!string.IsNullOrEmpty(previewPath))
            {
                try
                {
                    if (!File.Exists(previewPath))
                        return new ModSubmitResult { Ok = false, Message = "Your preview moved. Pick it again or remove it." };
                    if (new FileInfo(previewPath).Length > 2 * 1024 * 1024)
                        return new ModSubmitResult { Ok = false, Message = "Preview image must be under 2 MB." };
                    byte[] pBytes = File.ReadAllBytes(previewPath);
                    if (pBytes.Length > 2 * 1024 * 1024)
                        return new ModSubmitResult { Ok = false, Message = "Preview image must be under 2 MB." };
                    previewB64 = Convert.ToBase64String(pBytes);
                }
                catch (Exception error) { return new ModSubmitResult { Ok = false, Message = "Couldn't read preview image: " + error.Message }; }
            }

            string fileName = Path.GetFileName(mod.Path);
            StringBuilder json = new StringBuilder(modBytes.Length * 4 / 3 + 512);
            json.Append("{\"username\":").Append(JsonStr(user))
                .Append(",\"id\":").Append(JsonStr(id))
                .Append(",\"name\":").Append(JsonStr(name))
                .Append(",\"about\":").Append(JsonStr((about ?? "").Trim()))
                .Append(",\"kind\":").Append(JsonStr(kind))
                .Append(",\"files\":[{\"path\":").Append(JsonStr(fileName))
                .Append(",\"content_base64\":\"").Append(Convert.ToBase64String(modBytes)).Append("\"}]");
            if (previewB64 != null) json.Append(",\"preview_base64\":\"").Append(previewB64).Append("\"");
            json.Append('}');

            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                HttpWebRequest req = (HttpWebRequest)NetGate.Open("https://capri-reactions.lachydotmcg.workers.dev/mods/submit");
                req.Method = "POST";
                req.UserAgent = "Capri-Desktop";
                req.ContentType = "application/json";
                req.Timeout = 30000;
                req.ReadWriteTimeout = 30000;
                byte[] body = Encoding.UTF8.GetBytes(json.ToString());
                req.ContentLength = body.Length;
                using (Stream s = NetGate.Stream(req)) s.Write(body, 0, body.Length);
                int status = 0;
                string raw = null;
                try
                {
                    using (HttpWebResponse resp = (HttpWebResponse)NetGate.Response(req))
                    {
                        status = (int)resp.StatusCode;
                        using (StreamReader r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) raw = r.ReadToEnd();
                    }
                }
                catch (WebException ex)
                {
                    HttpWebResponse err = ex.Response as HttpWebResponse;
                    if (err == null) return new ModSubmitResult { Ok = false, Message = "Couldn't reach the Capri marketplace server." };
                    using (err)
                    {
                        status = (int)err.StatusCode;
                        using (StreamReader r = new StreamReader(err.GetResponseStream(), Encoding.UTF8)) raw = r.ReadToEnd();
                    }
                }
                SubmitReply reply = null;
                if (!string.IsNullOrEmpty(raw))
                {
                    try
                    {
                        using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(raw)))
                            reply = (SubmitReply)new DataContractJsonSerializer(typeof(SubmitReply)).ReadObject(ms);
                    }
                    catch (Exception) { }
                }
                if (status == 200 && reply != null && reply.Ok && reply.PrNumber > 0
                    && reply.PrUrl == Page + "/pull/" + reply.PrNumber.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    return new ModSubmitResult { Ok = true, PrUrl = reply.PrUrl, PrNumber = reply.PrNumber };
                string msg = (reply != null && !string.IsNullOrEmpty(reply.Message)) ? reply.Message
                    : (reply != null && !string.IsNullOrEmpty(reply.Error)) ? reply.Error
                    : "Couldn't submit mod right now (HTTP " + status + ").";
                return new ModSubmitResult { Ok = false, Message = msg };
            }
            catch (Exception error)
            {
                return new ModSubmitResult { Ok = false, Message = "Couldn't submit mod: " + error.Message };
            }
        }

        internal static string PublishSteps(Mod mod)
        {
            string id = mod.File.Id, file = Path.GetFileName(mod.Path);
            return "1. Press Fork capri-mods and make your own copy on GitHub. You'll need a free account.\n\n"
                + "2. In your copy, add a folder called mods/" + id + "/.\n\n"
                + "3. Put in " + file + " and a short README.md that says what it does and who made it.\n\n"
                + "4. Add a picture called preview.png, around 16:9. It's what people see in the mods window.\n\n"
                + "5. Open a pull request to capri-mods. Every mod is checked for malware before it goes up."
                + (mod.Code ? "\n\nThis is a code mod, so Capri will ask people before running it." : "");
        }

        internal static string BlobSha(byte[] bytes)
        {
            byte[] head = Encoding.ASCII.GetBytes("blob " + bytes.Length + "\0");
            using (SHA1 sha = SHA1.Create())
            {
                sha.TransformBlock(head, 0, head.Length, null, 0);
                sha.TransformFinalBlock(bytes, 0, bytes.Length);
                return BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
            }
        }

        private static byte[] Fetch(string url, long most, int wait, int readWait)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            HttpWebRequest request = (HttpWebRequest)NetGate.Open(url, "mods");
            request.UserAgent = "Capri-Desktop";
            request.Accept = url.Contains("/blobs/") ? "application/vnd.github.raw+json" : "application/vnd.github+json";
            request.Timeout = wait;
            request.ReadWriteTimeout = readWait;
            using (WebResponse response = NetGate.Response(request))
            using (Stream body = response.GetResponseStream())
            using (MemoryStream kept = new MemoryStream())
            {
                byte[] chunk = new byte[81920];
                int read;
                while ((read = body.Read(chunk, 0, chunk.Length)) > 0)
                {
                    if (kept.Length + read > most) throw new ModException("That's too big to come from the mods directory.");
                    kept.Write(chunk, 0, read);
                }
                return kept.ToArray();
            }
        }

        private static byte[] Push(string url, string json)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            HttpWebRequest request = (HttpWebRequest)NetGate.Open(url, "mods");
            request.Method = "POST";
            request.UserAgent = "Capri-Desktop";
            request.ContentType = "application/json";
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            byte[] sent = Encoding.UTF8.GetBytes(json);
            using (Stream body = NetGate.Stream(request)) body.Write(sent, 0, sent.Length);
            using (WebResponse response = NetGate.Response(request))
            using (Stream body = response.GetResponseStream())
            using (MemoryStream kept = new MemoryStream())
            {
                body.CopyTo(kept);
                return kept.ToArray();
            }
        }

        internal static void Clean(string file)
        {
            try { Directory.Delete(Path.GetDirectoryName(file), true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
