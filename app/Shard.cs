using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
#if CROSS
using HerSettings = CapriDesktop.Settings;
#else
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using HerSettings = CapriDesktop.Preferences;
#endif

namespace CapriDesktop
{
    // Her shard: Capri as one .capri-shard file, to carry her to another PC or keep a copy (#120, #215). It's a zip with
    // shard.json saying what it is, and only the files named in Shard.Kinds. Nothing goes in unless it's on that list, so her
    // keys, tokens, relay and Discord secrets never get near it, and nothing else in her folder sneaks in when it's added later.
    [DataContract]
    internal sealed class ShardManifest
    {
        [DataMember(Name = "format")] public string Format;
        [DataMember(Name = "version")] public int Version;
        [DataMember(Name = "made")] public string Made;
        [DataMember(Name = "capri")] public string Capri;
    }

    // The settings that are her rather than this PC: what she calls them, how she talks, sounds and looks. Each one is copied
    // across by name. Her brain, voice service and key fields stay out on purpose, along with anything about this PC's devices.
    [DataContract]
    internal sealed class ShardSettings
    {
        [DataMember(Name = "nickname", EmitDefaultValue = false)] public string Nickname;
        [DataMember(Name = "wordiness")] public int Wordiness;
        [DataMember(Name = "reply_length")] public int ReplyLength;
        [DataMember(Name = "language", EmitDefaultValue = false)] public string Language;
        [DataMember(Name = "reply_language", EmitDefaultValue = false)] public string ReplyLanguage;
        [DataMember(Name = "size")] public int Size = 240;
        [DataMember(Name = "mainframe_colours")] public int MainframeColours;
        [DataMember(Name = "voice_style", EmitDefaultValue = false)] public string VoiceStyle;
        [DataMember(Name = "elevenlabs_voice", EmitDefaultValue = false)] public string VoiceId;
        [DataMember(Name = "volume")] public int Volume = 100;
        [DataMember(Name = "pitch")] public int VoicePitch;
        [DataMember(Name = "speed")] public int VoiceSpeed = 100;
        [DataMember(Name = "robot")] public int VoiceRobot;
        [DataMember(Name = "glitch")] public int VoiceGlitch;
        [DataMember(Name = "hd_robot")] public int HdRobot = VoiceFx.HdRobotDefault;
        [DataMember(Name = "hd_glitch")] public int HdVoiceGlitch;
        [DataMember(Name = "layers")] public bool VoiceLayers;
        [DataMember(Name = "layer_pitch_1")] public double LayerPitch1 = VoiceFx.Layering.HigherPitch;
        [DataMember(Name = "layer_delay_1")] public int LayerDelay1 = VoiceFx.Layering.Behind;
        [DataMember(Name = "layer_pitch_2")] public double LayerPitch2 = VoiceFx.Layering.LowerPitch;
        [DataMember(Name = "layer_delay_2")] public int LayerDelay2 = VoiceFx.Layering.Behind;

        private static readonly Regex GoodVoiceId = new Regex(@"^[A-Za-z0-9]{10,40}$");

#if CROSS
        private static readonly Regex StyleName = new Regex(@"^[A-Za-z][A-Za-z ]{0,23}$");

        // Mac and Linux hold a few of these their own way: replies are one slider, English is no language at all, and there's no
        // free voice style or HD voice yet. What the last shard brought is kept beside her settings, so a shard that goes from
        // Windows to a Mac and back still has what the Mac couldn't show, unless she changed it there.
        internal static ShardSettings From(HerSettings saved)
        {
            ShardSettings kept = saved.ShardKept == null ? new ShardSettings() : (ShardSettings)saved.ShardKept.MemberwiseClone();
            kept.Nickname = saved.Nickname;
            if (Replies(kept.Wordiness, kept.ReplyLength) != Replies(saved.Replies, saved.ReplyLength)) { kept.Wordiness = saved.Replies; kept.ReplyLength = saved.ReplyLength; }
            if (saved.Language != null || kept.Language != null && kept.Language != "English") kept.Language = saved.Language;
            kept.ReplyLanguage = saved.ReplyLanguage;
            kept.Size = (int)Math.Round(saved.Size);
            kept.MainframeColours = saved.MainframeColours;
            kept.VoiceId = saved.VoiceId;
            int volume = saved.Volume ?? 100;
            if (Math.Max(10, kept.Volume) != volume) kept.Volume = volume;
            kept.VoicePitch = saved.Pitch;
            kept.VoiceSpeed = saved.Pace ?? 100;
            kept.VoiceRobot = saved.Robot;
            kept.VoiceGlitch = saved.Glitch;
            kept.VoiceLayers = saved.Layers;
            kept.LayerPitch1 = saved.LayerPitch1 ?? VoiceFx.Layering.HigherPitch;
            kept.LayerDelay1 = saved.LayerDelay1 ?? VoiceFx.Layering.Behind;
            kept.LayerPitch2 = saved.LayerPitch2 ?? VoiceFx.Layering.LowerPitch;
            kept.LayerDelay2 = saved.LayerDelay2 ?? VoiceFx.Layering.Behind;
            kept.Tidy();
            return kept;
        }

        internal void Onto(HerSettings saved)
        {
            Tidy();
            saved.ShardKept = (ShardSettings)MemberwiseClone();
            saved.Nickname = Nickname;
            int step = Replies(Wordiness, ReplyLength);
            saved.Replies = Math.Min(2, step);
            saved.ReplyLength = step == 3 ? 3 : 0;
            saved.Language = Language == null || Brain.LanguageCode(Language) == "en" ? null : Language;
            saved.ReplyLanguage = ReplyLanguage;
            saved.Size = Size;
            saved.MainframeColours = MainframeColours;
            saved.VoiceId = VoiceId;
            saved.Volume = Math.Max(10, Volume);
            saved.Pitch = VoicePitch;
            saved.Pace = VoiceSpeed;
            saved.Robot = VoiceRobot;
            saved.Glitch = VoiceGlitch;
            saved.Layers = VoiceLayers;
            saved.LayerPitch1 = LayerPitch1;
            saved.LayerDelay1 = LayerDelay1;
            saved.LayerPitch2 = LayerPitch2;
            saved.LayerDelay2 = LayerDelay2;
        }

        // Where her Replies slider sits for a wordiness and reply length, the way she reads Windows' older settings when she starts.
        private static int Replies(int wordiness, int length) { return length >= 2 ? 3 : length == 1 ? 0 : Clamp(wordiness, 0, 2); }
#else
        internal static ShardSettings From(HerSettings saved)
        {
            ShardSettings kept = new ShardSettings
            {
                Nickname = saved.Nickname, Wordiness = saved.Wordiness, ReplyLength = saved.ReplyLength, Language = saved.Language, ReplyLanguage = saved.ReplyLanguage,
                Size = saved.Size, MainframeColours = saved.MainframeColours, VoiceStyle = saved.VoiceStyle, VoiceId = saved.VoiceId, Volume = saved.Volume,
                VoicePitch = saved.VoicePitch, VoiceSpeed = saved.VoiceSpeed, VoiceRobot = saved.VoiceRobot, VoiceGlitch = saved.VoiceGlitch, HdRobot = saved.HdRobot,
                HdVoiceGlitch = saved.HdVoiceGlitch, VoiceLayers = saved.VoiceLayers, LayerPitch1 = saved.LayerPitch1, LayerDelay1 = saved.LayerDelay1,
                LayerPitch2 = saved.LayerPitch2, LayerDelay2 = saved.LayerDelay2
            };
            kept.Tidy();
            return kept;
        }

        // Puts these on her settings, each held to what her own controls allow, so a hand-edited shard can't push past them.
        internal void Onto(HerSettings saved)
        {
            Tidy();
            saved.Nickname = Nickname;
            saved.Wordiness = Wordiness;
            saved.ReplyLength = ReplyLength;
            saved.Language = Language;
            saved.ReplyLanguage = ReplyLanguage;
            saved.Size = Size;
            saved.MainframeColours = MainframeColours;
            saved.VoiceStyle = VoiceStyle;
            saved.VoiceId = VoiceId;
            saved.Volume = Volume;
            saved.VoicePitch = VoicePitch;
            saved.VoiceSpeed = VoiceSpeed;
            saved.VoiceRobot = VoiceRobot;
            saved.VoiceGlitch = VoiceGlitch;
            saved.HdRobot = HdRobot;
            saved.HdVoiceGlitch = HdVoiceGlitch;
            saved.VoiceLayers = VoiceLayers;
            saved.LayerPitch1 = LayerPitch1;
            saved.LayerDelay1 = LayerDelay1;
            saved.LayerPitch2 = LayerPitch2;
            saved.LayerDelay2 = LayerDelay2;
        }
#endif

        private void Tidy()
        {
            string nick = Brain.Nick(Nickname);
            Nickname = nick.Length == 0 ? null : nick;
            Wordiness = Clamp(Wordiness, 0, 2);
            ReplyLength = Clamp(ReplyLength, 0, Brain.ReplySizes.Length - 1);
            Language = Language == "English" ? "English" : LanguagePair.Known(Language);
            ReplyLanguage = LanguagePair.Answers(ReplyLanguage);
#if CROSS
            Size = Clamp(Size, (int)Pet.Sizes[0], (int)Pet.Sizes[Pet.Sizes.Length - 1]);
            MainframeColours = MainframeTheme.ClampLook(MainframeColours);
            // Her free voice styles are Windows only so far, so here a style only rides along by its name.
            VoiceStyle = VoiceStyle != null && StyleName.IsMatch(VoiceStyle) ? VoiceStyle : null;
#else
            Size = Clamp(Size, Companion.MinSize, Companion.MaxSize);
            MainframeColours = Neon.ClampLook(MainframeColours);
            VoiceStyle = VoiceStyle == null || LocalVoice.Find(VoiceStyle) == LocalVoice.Styles[0] ? null : LocalVoice.Find(VoiceStyle).Name;
#endif
            VoiceId = VoiceId != null && GoodVoiceId.IsMatch(VoiceId) ? VoiceId : null;
            Volume = Clamp(Volume, 0, 150);
            VoicePitch = Clamp(VoicePitch, -VoiceFx.MostPitch, VoiceFx.MostPitch);
            VoiceSpeed = Clamp(VoiceSpeed, VoiceFx.Slowest, VoiceFx.Fastest);
            VoiceRobot = Clamp(VoiceRobot, 0, 100);
            VoiceGlitch = Clamp(VoiceGlitch, 0, 100);
            HdRobot = Clamp(HdRobot, 0, 100);
            HdVoiceGlitch = Clamp(HdVoiceGlitch, 0, 100);
            LayerPitch1 = Pitch(LayerPitch1, VoiceFx.Layering.HigherPitch);
            LayerPitch2 = Pitch(LayerPitch2, VoiceFx.Layering.LowerPitch);
            LayerDelay1 = VoiceFx.Layering.Wait(LayerDelay1);
            LayerDelay2 = VoiceFx.Layering.Wait(LayerDelay2);
        }

        private static int Clamp(int value, int low, int high) { return Math.Max(low, Math.Min(high, value)); }

        private static double Pitch(double value, double usual)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return usual;
            return Math.Max(-VoiceFx.Layering.MostPitch, Math.Min(VoiceFx.Layering.MostPitch, value));
        }
    }

    // One of her mods travelling in a shard: its file, its id and whether it was on.
    internal sealed class ShardMod
    {
        internal string File;
        internal string Id;
        internal bool On;
    }

    // Where a shard is read from or put back to. The checks point one at a sandbox folder; the app points it at her own.
    internal sealed class ShardPlace
    {
        // Her data folder: personality.md, memories.md, check-ins.md and personalSettings\sys.md live here.
        internal string Folder;
        // me.md, which can sit in their Obsidian vault instead.
        internal string NotesFile;
        internal HerSettings Settings;
        // Her mods that travel, with whether each is on.
        internal List<ShardMod> Mods = new List<ShardMod>();
        // Every key she has saved, so none can ride along inside a note or a mod.
        internal string[] Keys = new string[0];
        // Swaps her travelling mods for the shard's. The second list is every mod file her backup holds: one that isn't in it
        // must never be taken off. Gives back a line for each one that couldn't go in or come off.
        internal Func<List<ShardMod>, ICollection<string>, List<string>> WearMods;
    }

    // What a shard held, read and checked before anything of hers changes. Mod files wait in Staging until they go in.
    internal sealed class ShardContents
    {
        internal ShardManifest Manifest;
        internal ShardSettings Settings;
        internal readonly Dictionary<string, string> Texts = new Dictionary<string, string>(StringComparer.Ordinal);
        // The same texts as the bytes in the file, so a backup puts them back exactly, odd bytes and all.
        internal readonly Dictionary<string, byte[]> Raw = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        internal readonly List<ShardMod> Mods = new List<ShardMod>();
        internal string Staging;
    }

    internal sealed class ShardException : Exception
    {
        internal ShardException(string message) : base(message) { }
    }

    internal static class Shard
    {
        internal const string Extension = ".capri-shard";
        internal const string Format = "capri-shard";
        internal const int Version = 1;
        internal const string ManifestName = "shard.json";
        internal const string SettingsName = "settings.json";
        internal const string ModsOnName = "mods/on.txt";
        internal const string BackupFolder = "shards";
        internal const string LeftOut = "[key left out]";
        // Her own words that travel, by their name in the shard. me.md is found through ShardPlace.NotesFile.
        internal const string PersonalityName = "her/personality.md";
        internal const string NotesName = "her/me.md";
        internal const string MemoriesName = "her/memories.md";
        internal const string CheckInsName = "her/check-ins.md";
        internal const string SystemName = "her/sys.md";
        internal static readonly string[] TextNames = { PersonalityName, NotesName, MemoriesName, CheckInsName, SystemName };
        // The mod kinds that travel: settings mods, skins and companion packs. Code mods, tools and plug-ins can carry keys or
        // run code, so they stay on the PC they were added on.
        internal static readonly string[] ModKinds = { Mods.Extension, Mods.SkinExtension, Mods.CompanionExtension };
        private static readonly Regex ModName = new Regex(@"^mods/([a-z0-9][a-z0-9-]{0,47})(\.capri-mod|\.capri-skin|\.capri-companion)$");
        private const long LargestText = 8L * 1024 * 1024;
        private const long LargestMod = 100L * 1024 * 1024;
        private const long LargestShard = 512L * 1024 * 1024;
        private const int MostEntries = 200;
        // Her own backups hold this PC's words and mods whatever their size and however many, so a shard from her shards
        // folder gets roomier limits. They still stop somewhere, in case something else was dropped in there under her name.
        private const long LargestBackupText = 64L * 1024 * 1024;
        private const long LargestBackupMod = int.MaxValue;
        private const long LargestBackup = 16L * 1024 * 1024 * 1024;
        private const int MostBackupEntries = 20000;
        // Left free on the disk when a backup is unpacked, so opening one never fills it.
        private const long Headroom = 256L * 1024 * 1024;

        // Key shapes worth catching even when she never saved them, like one pasted into a chat she remembered.
        private static readonly Regex KeyShaped = new Regex(
            @"(?<![A-Za-z0-9])(?:sk-(?:ant-|proj-)?[A-Za-z0-9_-]{16,}|nvapi-[A-Za-z0-9_-]{16,}|gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|xox[abposr]-[A-Za-z0-9-]{10,}" +
            @"|AIza[0-9A-Za-z_-]{30,}|hf_[A-Za-z0-9]{20,}|gsk_[A-Za-z0-9]{20,}|AKIA[0-9A-Z]{16}|[MN][A-Za-z0-9]{23,25}\.[A-Za-z0-9_-]{6}\.[A-Za-z0-9_-]{27,})");

        internal static string Where(string folder, string name)
        {
            if (name == SystemName) return Path.Combine(Path.Combine(folder, PersonalSettings.FolderName), PersonalSettings.SysName);
            return Path.Combine(folder, name.Substring("her/".Length));
        }

        internal static string PathOf(ShardPlace place, string name) { return name == NotesName ? place.NotesFile : Where(place.Folder, name); }

        internal static bool Travels(string file)
        {
            string ending = Path.GetExtension(file ?? "");
            foreach (string kind in ModKinds) if (string.Equals(ending, kind, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // Her saved keys and anything shaped like one come out of a line before it goes in a shard.
        internal static string Clean(string text, string[] keys)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            foreach (string saved in keys ?? new string[0])
            {
                string key = (saved ?? "").Trim();
                if (key.Length < 8) continue;
                int at;
                while ((at = text.IndexOf(key, StringComparison.OrdinalIgnoreCase)) >= 0) text = text.Substring(0, at) + LeftOut + text.Substring(at + key.Length);
            }
            return KeyShaped.Replace(text, LeftOut);
        }

        internal static bool HoldsKey(string text, string[] keys) { return Clean(text, keys) != (text ?? ""); }

        // Whether a mod file holds one of her keys, looking inside it when it's a zip like a skin or companion pack.
        internal static bool ModHoldsKey(byte[] file, string[] keys)
        {
            if (file.Length > 1 && file[0] == 'P' && file[1] == 'K')
            {
                try
                {
                    using (ZipArchive zip = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read))
                        foreach (ZipArchiveEntry entry in zip.Entries)
                        {
                            string ending = Path.GetExtension(entry.FullName).ToLowerInvariant();
                            if (ending != ".md" && ending != ".json" && ending != ".txt" || entry.Length > LargestText) continue;
                            using (StreamReader reading = new StreamReader(entry.Open(), Encoding.UTF8)) if (HoldsKey(reading.ReadToEnd(), keys)) return true;
                        }
                    return false;
                }
                catch (InvalidDataException) { return true; }
            }
            return HoldsKey(Encoding.UTF8.GetString(file), keys);
        }

        internal static string Named(DateTime when) { return "Capri-" + when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + Extension; }

        // Writes her shard to file. Gives back what was left out and why, one line each, or nothing when everything went in.
        internal static List<string> Export(ShardPlace from, string file, string capri)
        {
            return Export(from, ShardSettings.From(from.Settings ?? new HerSettings()), file, capri);
        }

        // The same, with her settings already read off whichever app she's in. Windows, Mac and Linux all write it this way.
        internal static List<string> Export(ShardPlace from, ShardSettings settings, string file, string capri)
        {
            return Write(from, settings, file, capri, null);
        }

        // Her backup before an import: everything as it is on this PC, so going back loses nothing. Her texts go in byte for
        // byte with nothing cleaned out, and every travelling mod goes in whatever its size or what's inside it. It holds her
        // keys if her notes or mods do, so only Import makes one, and only in her shards folder. Gives back the mod files in it.
        internal static HashSet<string> Backup(ShardPlace from, string file, string capri)
        {
            HashSet<string> kept = new HashSet<string>(StringComparer.Ordinal);
            Write(from, ShardSettings.From(from.Settings ?? new HerSettings()), file, capri, kept);
            return kept;
        }

        // A full path the same way every time, so a mod the backup holds is known when it's taken off.
        internal static string Full(string path) { return Path.GetFullPath(path); }

        private static List<string> Write(ShardPlace from, ShardSettings settings, string file, string capri, HashSet<string> backup)
        {
            bool whole = backup != null;
            List<string> skipped = new List<string>();
            string writing = file + ".new";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
                using (FileStream stream = File.Create(writing))
                using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    ShardManifest manifest = new ShardManifest { Format = Format, Version = Version, Made = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture), Capri = capri };
                    Put(zip, ManifestName, Json(manifest));
                    Put(zip, SettingsName, Json(settings));
                    foreach (string name in TextNames)
                    {
                        string path = PathOf(from, name);
                        if (path == null || !File.Exists(path)) continue;
                        if (whole) { Put(zip, name, File.ReadAllBytes(path)); continue; }
                        if (new FileInfo(path).Length > LargestText) { skipped.Add(Path.GetFileName(path) + " is too big for a shard."); continue; }
                        Put(zip, name, Encoding.UTF8.GetBytes(Clean(File.ReadAllText(path, Encoding.UTF8), from.Keys)));
                    }
                    StringBuilder on = new StringBuilder();
                    HashSet<string> taken = new HashSet<string>(StringComparer.Ordinal);
                    int spare = 0;
                    foreach (ShardMod mod in from.Mods)
                    {
                        string id = mod.Id, ending = Path.GetExtension(mod.File).ToLowerInvariant();
                        string name = "mods/" + id + ending;
                        if (!ModName.IsMatch(name) || taken.Contains(id))
                        {
                            if (!whole) continue;
                            // Her backup can't leave one out over its name, so it gets a stand-in. Putting it back goes by the
                            // id inside the mod, not this.
                            do { id = "kept-" + (++spare).ToString(CultureInfo.InvariantCulture); } while (taken.Contains(id));
                            name = "mods/" + id + ending;
                            if (!ModName.IsMatch(name)) continue;
                        }
                        FileInfo info = new FileInfo(mod.File);
                        if (!info.Exists) continue;
                        if (!whole && info.Length > LargestMod) { skipped.Add(id + " is too big for a shard."); continue; }
                        byte[] bytes = File.ReadAllBytes(mod.File);
                        if (!whole && ModHoldsKey(bytes, from.Keys)) { skipped.Add(id + " has what looks like a key in it, so it stayed on this PC."); continue; }
                        taken.Add(id);
                        Put(zip, name, bytes);
                        if (whole) backup.Add(Full(mod.File));
                        if (mod.On) on.Append(id).Append('\n');
                    }
                    Put(zip, ModsOnName, Encoding.UTF8.GetBytes(on.ToString()));
                }
                if (File.Exists(file)) File.Delete(file);
                File.Move(writing, file);
                return skipped;
            }
            finally { try { if (File.Exists(writing)) File.Delete(writing); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        private static void Put(ZipArchive zip, string name, byte[] bytes)
        {
            using (Stream entry = zip.CreateEntry(name, CompressionLevel.Optimal).Open()) entry.Write(bytes, 0, bytes.Length);
        }

        private static byte[] Json<T>(T value)
        {
            using (MemoryStream body = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(body, value);
                return body.ToArray();
            }
        }

        private static T FromJson<T>(byte[] bytes, string what) where T : class
        {
            try
            {
                using (MemoryStream body = new MemoryStream(bytes))
                {
                    T read = new DataContractJsonSerializer(typeof(T)).ReadObject(body) as T;
                    if (read == null) throw new ShardException("Its " + what + " is empty.");
                    return read;
                }
            }
            catch (ShardException) { throw; }
            // Bad JSON can come back as a serialization, XML or format error depending on where it breaks.
            catch (Exception) { throw new ShardException("Its " + what + " is broken."); }
        }

        // Reads a shard and checks every part of it, without changing anything of hers. Mod files go into staging, which the
        // caller deletes when it's done. Anything off about the file refuses the whole shard, with the reason.
        internal static ShardContents Open(string file, string staging) { return Open(file, staging, null); }

        // The same, knowing her shards folder, so one of her own before-import backups there opens with a backup's limits.
        internal static ShardContents Open(string file, string staging, string backups)
        {
            ShardContents read = new ShardContents { Staging = staging };
            FileInfo info = new FileInfo(file);
            if (!info.Exists) throw new ShardException("That file isn't there any more.");
            bool own = IsBackup(file, backups);
            long room = own ? Math.Min(LargestBackup, RoomAt(staging) - Headroom) : LargestShard;
            if (!own && info.Length > LargestShard) throw new ShardException("That file is too big to be a shard.");
            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(file))
                {
                    if (zip.Entries.Count > (own ? MostBackupEntries : MostEntries)) throw new ShardException("It has more files in it than a shard can (" + zip.Entries.Count.ToString(CultureInfo.InvariantCulture) + ").");
                    ZipArchiveEntry head = zip.GetEntry(ManifestName);
                    if (head == null) throw new ShardException("It isn't a Capri shard.");
                    read.Manifest = FromJson<ShardManifest>(Bytes(head, 64 * 1024), "shard.json");
                    if (read.Manifest.Format != Format) throw new ShardException("It isn't a Capri shard.");
                    if (read.Manifest.Version > Version) throw new ShardException("It was made by a newer Capri. Update Capri, then import it again.");
                    if (read.Manifest.Version < 1) throw new ShardException("Its version doesn't make sense, so it may be damaged.");
                    HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    string onList = "";
                    long total = 0;
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        string name = entry.FullName;
                        if (!seen.Add(name)) throw new ShardException("It has " + name + " in it twice.");
                        total += entry.Length;
                        if (total > room)
                            throw new ShardException(own ? "There isn't room on this PC to open it. It ran out at " + Called(name) + "." : "It unpacks too big for a shard, from " + Called(name) + " on.");
                        if (name == ManifestName) continue;
                        if (name == SettingsName) { read.Settings = FromJson<ShardSettings>(Bytes(entry, 64 * 1024), "settings.json"); continue; }
                        if (name == ModsOnName) { onList = Encoding.UTF8.GetString(Bytes(entry, 64 * 1024)); continue; }
                        if (Array.IndexOf(TextNames, name) >= 0)
                        {
                            byte[] text = Bytes(entry, own ? LargestBackupText : LargestText);
                            read.Raw[name] = text;
                            read.Texts[name] = Encoding.UTF8.GetString(text);
                            continue;
                        }
                        Match mod = ModName.Match(name);
                        if (!mod.Success) throw new ShardException("It has a file Capri doesn't take in a shard: " + name + ".");
                        Directory.CreateDirectory(staging);
                        string kept = Path.Combine(staging, mod.Groups[1].Value + mod.Groups[2].Value);
                        Save(entry, kept, own ? LargestBackupMod : LargestMod);
                        read.Mods.Add(new ShardMod { File = kept, Id = mod.Groups[1].Value });
                    }
                    if (read.Settings == null) throw new ShardException("It's missing settings.json, so it may be damaged.");
                    HashSet<string> on = new HashSet<string>(onList.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
                    foreach (ShardMod mod in read.Mods) mod.On = on.Contains(mod.Id);
                }
            }
            catch (InvalidDataException) { throw new ShardException("It's damaged or isn't a Capri shard."); }
            return read;
        }

        // One of her own before-import backups: named the way she names them, straight in her shards folder.
        internal static bool IsBackup(string file, string backups)
        {
            if (string.IsNullOrEmpty(file) || string.IsNullOrEmpty(backups) || !BackupName.IsMatch(Path.GetFileName(file))) return false;
            try
            {
                char[] ends = { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
                string from = Path.GetDirectoryName(Path.GetFullPath(file)), folder = Path.GetFullPath(backups);
                return from != null && string.Equals(from.TrimEnd(ends), folder.TrimEnd(ends), StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (PathTooLongException) { return false; }
        }

        // Free space on the disk a folder is on, or the most a backup can unpack to when that can't be told.
        private static long RoomAt(string folder)
        {
            try
            {
                string full = Path.GetFullPath(folder);
                DriveInfo best = null;
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    string root = drive.RootDirectory.FullName;
                    bool under = full.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                        && (full.Length == root.Length || root.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) || full[root.Length] == Path.DirectorySeparatorChar);
                    if (under && (best == null || root.Length > best.RootDirectory.FullName.Length)) best = drive;
                }
                if (best != null && best.IsReady) return best.AvailableFreeSpace;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            return LargestBackup + Headroom;
        }

        // What an entry is, for saying which one stopped a shard: a mod by its id, anything else by its name.
        private static string Called(string name)
        {
            Match mod = ModName.Match(name ?? "");
            return mod.Success ? "the mod " + mod.Groups[1].Value : name;
        }

        // A mod straight from the shard into staging, refusing one that holds more than it says or more than a mod should.
        private static void Save(ZipArchiveEntry entry, string target, long most)
        {
            string too = Called(entry.FullName) + " is too big for a shard.";
            if (entry.Length > most) throw new ShardException(char.ToUpperInvariant(too[0]) + too.Substring(1));
            using (Stream from = entry.Open())
            using (FileStream into = File.Create(target))
            {
                byte[] buffer = new byte[81920];
                long written = 0;
                int got;
                while ((got = from.Read(buffer, 0, buffer.Length)) > 0)
                {
                    written += got;
                    if (written > most) throw new ShardException(char.ToUpperInvariant(too[0]) + too.Substring(1));
                    into.Write(buffer, 0, got);
                }
            }
        }

        // An entry's bytes, refusing one that holds more than it says or more than its kind should.
        private static byte[] Bytes(ZipArchiveEntry entry, long most)
        {
            if (entry.Length > most) throw new ShardException(entry.FullName + " is too big for a shard.");
            using (Stream from = entry.Open())
            using (MemoryStream into = new MemoryStream())
            {
                byte[] buffer = new byte[81920];
                int got;
                while ((got = from.Read(buffer, 0, buffer.Length)) > 0)
                {
                    into.Write(buffer, 0, got);
                    if (into.Length > most) throw new ShardException(entry.FullName + " is too big for a shard.");
                }
                return into.ToArray();
            }
        }

        // Replaces hers with the shard's. A part the shard doesn't have is cleared back to her default rather than kept, so
        // what she ends up as is exactly the shard. Her keys and the rest of her settings aren't touched, and nor are the apps
        // in sys.md that this PC never watches: the shard's are added to them. Mods go first, because a mod her backup doesn't
        // hold stops the whole import before anything of hers has changed.
        internal static List<string> Wear(ShardContents shard, ShardPlace to, ICollection<string> backedUp)
        {
            List<string> said = to.WearMods == null ? new List<string>() : to.WearMods(shard.Mods, backedUp);
            foreach (string name in TextNames)
            {
                string path = PathOf(to, name), text;
                if (path == null) continue;
                object gate = name == NotesName ? Brain.NotesGate : name == MemoriesName ? Brain.ChatGate : new object();
                lock (gate)
                {
                    if (name == SystemName)
                    {
                        // A shard without a sys.md leaves this PC's alone.
                        if (!shard.Texts.TryGetValue(name, out text)) continue;
                        string merged = PersonalSettings.KeepLists(text, File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null);
                        if (merged == text) Write(path, shard.Raw[name]); else Write(path, new UTF8Encoding(false).GetBytes(merged));
                    }
                    else if (shard.Raw.ContainsKey(name)) Write(path, shard.Raw[name]);
                    else if (File.Exists(path)) File.Delete(path);
                }
            }
            if (to.Settings != null) shard.Settings.Onto(to.Settings);
            return said;
        }

        private static void Write(string path, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string writing = path + ".new";
            File.WriteAllBytes(writing, bytes);
            if (File.Exists(path)) File.Replace(writing, path, null); else File.Move(writing, path);
        }

        internal const string Ask = "Put this shard on her?\n\nHer personality, memories, check-in lines, voice, looks, skins and companions are replaced with the shard's, and so is whether she asks about you. The apps she never watches and the sites Doomscroll guard keeps time on stay as this PC has them, with the shard's added. Who she is now is saved first in her shards folder, so you can go back. " + ListsStay + " Your keys and the rest of her settings stay as they are.";

        // Going back never takes an app off her never-watch list, since that would quietly let her watch it again.
        internal const string ListsStay = "Going back keeps anything a shard added to your never-watch and Doomscroll lists; take them off in sys.md in her personalSettings folder if you don't want them.";

        internal static string ExportSays(string file, List<string> skipped)
        {
            return "Saved her shard to " + file + ". Your keys stayed on this PC." + (skipped.Count == 0 ? "" : " Left out: " + string.Join(" ", skipped.ToArray()));
        }

        // The backup is everything as it was, keys in her notes or mods included, so it's said to be for this PC only.
        internal const string BackupIsLocal = "That backup is a full copy for this PC only, so don't share it. Use Export shard to make one to share.";

        internal static string ImportSays(Result done)
        {
            if (done.Problem != null) return "Only part of the shard went in: " + done.Problem + " Who she was before is saved in " + done.Backup + ". Import that to go back. " + BackupIsLocal;
            return "Her shard is in. Who she was before is saved in " + done.Backup + ". " + BackupIsLocal + (done.Skipped.Count == 0 ? "" : " " + string.Join(" ", done.Skipped.ToArray()));
        }

        internal static bool WentIn(string said) { return said.StartsWith("Her shard is in", StringComparison.Ordinal); }

        internal sealed class Result
        {
            internal string Backup;
            internal List<string> Skipped = new List<string>();
            // Set when something on the PC stopped the shard part way in, after the backup was made.
            internal string Problem;
        }

        // Reads the shard first, then saves her as she is now to her shards folder, and only then puts the shard on. If the
        // shard is no good or the backup can't be made, nothing of hers has changed.
        internal static Result Import(string file, ShardPlace place, string capri, DateTime now)
        {
            string backups = Path.Combine(place.Folder, BackupFolder);
            string staging = Path.Combine(backups, "opening-" + Guid.NewGuid().ToString("N"));
            try
            {
                ShardContents shard = Open(file, staging, backups);
                string stamp = BackupLead + now.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);
                Result done = new Result { Backup = Path.Combine(backups, stamp + Extension) };
                // A second import in the same second would write its backup over the first one, which can be the only copy of who
                // she was before either of them.
                for (int n = 2; File.Exists(done.Backup); n++) done.Backup = Path.Combine(backups, stamp + "-" + n.ToString(CultureInfo.InvariantCulture) + Extension);
                HashSet<string> backedUp = Backup(place, done.Backup, capri);
                // The backup is the only way back, so it has to open again as a shard before anything of hers changes.
                string checking = Path.Combine(backups, "checking-" + Guid.NewGuid().ToString("N"));
                try { Open(done.Backup, checking, backups); }
                catch (ShardException error)
                {
                    Gone(done.Backup);
                    throw new ShardException("Who she is now couldn't be saved in a backup that opens again (" + error.Message.TrimEnd('.') + ").");
                }
                finally { Tidy(checking); }
                try { done.Skipped = Wear(shard, place, backedUp); }
                catch (ShardException) { Gone(done.Backup); throw; }
                catch (IOException error) { done.Problem = error.Message; }
                catch (UnauthorizedAccessException error) { done.Problem = error.Message; }
                if (done.Problem == null) Prune(backups, done.Backup);
                return done;
            }
            finally { Tidy(staging); }
        }

        private static void Tidy(string folder)
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (IOException error) { Brain.Log("shard", -1, error.GetType().Name); }
            catch (UnauthorizedAccessException error) { Brain.Log("shard", -1, error.GetType().Name); }
        }

        // A backup for an import that didn't happen, which would only crowd out real ones.
        private static void Gone(string file)
        {
            try { if (File.Exists(file)) File.Delete(file); }
            catch (IOException error) { Brain.Log("shard", -1, error.GetType().Name); }
            catch (UnauthorizedAccessException error) { Brain.Log("shard", -1, error.GetType().Name); }
        }

        // Only the backups she makes herself are tidied: before-import-, the time, a -2 if two landed in the same second, then
        // .capri-shard, straight in her shards folder. A shard they saved there under any other name is theirs and stays.
        internal const string BackupLead = "before-import-";
        internal const int BackupsKept = 5;
        private static readonly Regex BackupName = new Regex(@"^before-import-(\d{4}-\d{2}-\d{2}-\d{6})(?:-(\d{1,4}))?\.capri-shard$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // Keeps her newest backups and deletes the rest. The one just made always stays, even if the clock went back. Gives back
        // what was deleted.
        internal static List<string> Prune(string backups, string keep)
        {
            List<string> gone = new List<string>();
            List<KeyValuePair<string, string>> found = new List<KeyValuePair<string, string>>();
            string fresh = keep == null ? null : Path.GetFullPath(keep);
            int room = BackupsKept;
            try
            {
                if (!Directory.Exists(backups)) return gone;
                foreach (string file in Directory.GetFiles(backups, BackupLead + "*" + Extension, SearchOption.TopDirectoryOnly))
                {
                    Match name = BackupName.Match(Path.GetFileName(file));
                    if (!name.Success) continue;
                    if (fresh != null && string.Equals(Path.GetFullPath(file), fresh, StringComparison.OrdinalIgnoreCase)) { room--; continue; }
                    int second = name.Groups[2].Success ? int.Parse(name.Groups[2].Value, CultureInfo.InvariantCulture) : 1;
                    found.Add(new KeyValuePair<string, string>(name.Groups[1].Value + "-" + second.ToString("D4", CultureInfo.InvariantCulture), file));
                }
            }
            catch (IOException error) { Brain.Log("shard", -1, error.GetType().Name); return gone; }
            catch (UnauthorizedAccessException error) { Brain.Log("shard", -1, error.GetType().Name); return gone; }
            found.Sort(delegate(KeyValuePair<string, string> one, KeyValuePair<string, string> other) { return string.CompareOrdinal(other.Key, one.Key); });
            for (int i = Math.Max(0, room); i < found.Count; i++)
            {
                try
                {
                    File.Delete(found[i].Value);
                    gone.Add(found[i].Value);
                }
                catch (IOException error) { Brain.Log("shard", -1, error.GetType().Name); }
                catch (UnauthorizedAccessException error) { Brain.Log("shard", -1, error.GetType().Name); }
            }
            return gone;
        }
    }

    internal sealed partial class Mods
    {
        // Her mods that travel in a shard: settings mods, skins and companion packs she was given, not the starters she comes with.
        internal List<ShardMod> Travelling()
        {
            List<ShardMod> going = new List<ShardMod>();
            foreach (Mod mod in All)
                if (!mod.Starter && !mod.Code && !mod.Tool && !mod.Plugin && !mod.Skill && Shard.Travels(mod.Path) && System.IO.File.Exists(mod.Path))
                    going.Add(new ShardMod { File = mod.Path, Id = mod.File.Id, On = mod.On });
            return going;
        }

        // Takes off every mod that travels and puts the shard's on in their place, each on or off as it was. The shard's go in
        // through the same import as any mod, so a broken skin or companion pack is refused the same way. Only a mod her backup
        // holds comes off, and one that its own import would turn down now stays, since going back couldn't put it in again.
        // Every other mod of hers stays on or off as it was, a colour set that stayed included, unless the shard turns on a
        // colour set or a companion of its own: then that's the only one on, as when one is imported by hand.
        internal List<string> Wear(List<ShardMod> shard, ICollection<string> backedUp)
        {
            List<string> problems = new List<string>();
            List<Mod> leaving = new List<Mod>(), staying = new List<Mod>();
            foreach (Mod mod in All)
                if (!mod.Starter && !mod.Code && !mod.Tool && !mod.Plugin && !mod.Skill && Shard.Travels(mod.Path) && File.Exists(mod.Path))
                {
                    if (backedUp == null || !backedUp.Contains(Shard.Full(mod.Path))) throw new ShardException(mod.File.Name + " isn't in the backup, so taking it off couldn't be undone.");
                    string why = WontComeBack(mod);
                    if (why == null) leaving.Add(mod);
                    else
                    {
                        staying.Add(mod);
                        problems.Add(mod.File.Name + " stayed on this PC, because it couldn't be put back from a backup: " + why);
                    }
                }
            HashSet<string> before = Off();
            foreach (Mod mod in leaving)
            {
                before.Remove(mod.File.Id);
                try { Remove(mod); }
                catch (IOException error) { problems.Add(mod.File.Name + " couldn't be taken off: " + error.Message); }
                catch (UnauthorizedAccessException error) { problems.Add(mod.File.Name + " couldn't be taken off: " + error.Message); }
            }
            List<KeyValuePair<ShardMod, Mod>> inNow = new List<KeyValuePair<ShardMod, Mod>>();
            foreach (ShardMod mod in shard)
            {
                // A mod that stayed comes back in her own backup just as it is; trying it again would only fail the same way.
                if (staying.Exists(kept => Same(kept.Path, mod.File))) continue;
                // A different mod of the same kind and id would go in over the one that stayed, and that one can't be put back.
                string kind = Path.GetExtension(mod.File), inside = IdInside(mod.File);
                Mod clash = staying.Find(kept => string.Equals(Path.GetExtension(kept.Path), kind, StringComparison.OrdinalIgnoreCase)
                    && (kept.File.Id == mod.Id || kept.File.Id == inside));
                if (clash != null)
                {
                    problems.Add("The shard's " + mod.Id + " didn't go in, because it would have replaced " + clash.File.Name + ", which stayed on this PC.");
                    continue;
                }
                try
                {
                    // The id inside the mod is the one its on or off goes by, whatever the file in the shard was called.
                    Mod made = Import(mod.File, null, new HashSet<string>());
                    if (made != null) inNow.Add(new KeyValuePair<ShardMod, Mod>(mod, made));
                }
                catch (ModException error) { problems.Add(mod.Id + " didn't go in: " + error.Message); }
            }
            // Importing turns on what came in and turns off every other colour set, so the rest go back to how they were.
            HashSet<string> off = before;
            string colours = null, companion = null;
            foreach (KeyValuePair<ShardMod, Mod> made in inNow)
            {
                string id = made.Value.File.Id;
                bool colourSet = made.Value.File.Colors != null, pack = made.Value.Pack != null;
                bool on = made.Key.On && !(colourSet && colours != null) && !(pack && companion != null);
                if (on && colourSet) colours = id;
                if (on && pack) companion = id;
                if (on) off.Remove(id); else off.Add(id);
            }
            if (colours != null) OnlyColours(colours, off);
            if (companion != null) OnlyCompanion(companion, off);
            WriteOff(off);
            Load();
            Reskin();
            return problems;
        }

        // Why her own import would turn this mod down now, or null when it would take it. It's checked the same way, so a
        // skin or pack whose file was damaged after it went in is caught.
        private string WontComeBack(Mod mod)
        {
            string trying = Path.Combine(folder, "shard-check-" + Guid.NewGuid().ToString("N"));
            try
            {
                long size = new FileInfo(mod.Path).Length;
                if (mod.Skin)
                {
                    if (size > LargestSkin) return "it's bigger than a skin can be.";
                    Directory.CreateDirectory(trying);
                    Unpack(mod.Path, trying);
                }
                else if (mod.Pack != null)
                {
                    if (size > LargestCompanion) return "it's bigger than a companion pack can be.";
                    Directory.CreateDirectory(trying);
                    UnpackCompanion(mod.Path, trying);
                }
                else
                {
                    if (size > Largest) return "it's bigger than a mod can be.";
                    Read(File.ReadAllText(mod.Path));
                }
                return null;
            }
            catch (ModException error) { return error.Message; }
            catch (IOException error) { return error.Message; }
            catch (UnauthorizedAccessException error) { return error.Message; }
            finally
            {
                try { if (Directory.Exists(trying)) Directory.Delete(trying, true); }
                catch (IOException error) { Brain.Log("mods", -1, error.Message); }
                catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
            }
        }

        // The id a travelling mod goes in under, read from it the way its import reads it, or null when it can't be read. A
        // mod that can't be read here is turned down by its import anyway.
        private static string IdInside(string file)
        {
            try
            {
                string kind = Path.GetExtension(file);
                if (string.Equals(kind, Extension, StringComparison.OrdinalIgnoreCase))
                    return new FileInfo(file).Length > Largest ? null : Read(File.ReadAllText(file)).Id;
                bool skin = string.Equals(kind, SkinExtension, StringComparison.OrdinalIgnoreCase);
                if (!skin && !IsCompanionFile(file)) return null;
                using (ZipArchive zip = ZipFile.OpenRead(file))
                {
                    ZipArchiveEntry details = zip.GetEntry(skin ? SkinDetails : CompanionDetails);
                    if (details == null || details.Length > Largest) return null;
                    string text;
                    using (StreamReader reading = new StreamReader(details.Open(), Encoding.UTF8)) text = reading.ReadToEnd();
                    return skin ? ReadSkin(text).Id : ReadCompanion(text).Id;
                }
            }
            catch (ModException) { return null; }
            catch (InvalidDataException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static bool Same(string one, string other)
        {
            try
            {
                FileInfo a = new FileInfo(one), b = new FileInfo(other);
                if (!a.Exists || !b.Exists || a.Length != b.Length) return false;
                byte[] x = File.ReadAllBytes(one), y = File.ReadAllBytes(other);
                for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return false;
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }

#if !CROSS
    internal sealed partial class Companion
    {
        private string CapriVersion { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

        private ShardPlace HerShardPlace()
        {
            return new ShardPlace { Folder = herFolder, NotesFile = HerNotesFile, Settings = preferences, Mods = ModList.Travelling(), Keys = SavedKeys(), WearMods = ModList.Wear };
        }

        // Her own me.md, or the note in their Obsidian vault, found the way she finds it when she starts. Not Brain.MemoryPath,
        // which a call points at a note of its own for a while.
        private string HerNotesFile
        {
            get
            {
                string chosen = NotesIn(preferences.Vault);
                return chosen != null && Directory.Exists(Path.GetDirectoryName(chosen)) ? chosen : Path.Combine(herFolder, "me.md");
            }
        }

        // Export shard in Settings. Gives back what to tell them.
        internal string ExportShard(string file)
        {
            try
            {
                return Shard.ExportSays(file, Shard.Export(HerShardPlace(), file, CapriVersion));
            }
            catch (IOException error) { return "Couldn't save her shard: " + error.Message; }
            catch (UnauthorizedAccessException error) { return "Couldn't save her shard: " + error.Message; }
        }

        // Import shard in Settings, after they've said yes. Her settings save and take effect straight away.
        internal string ImportShard(string file) { return ImportShard(file, DateTime.Now); }

        // Her checks pass the time, so two imports can land in the same second on purpose.
        internal string ImportShard(string file, DateTime now)
        {
            Shard.Result done;
            try { done = Shard.Import(file, HerShardPlace(), CapriVersion, now); }
            catch (ShardException error) { return "That shard can't go in. " + error.Message + " Nothing changed."; }
            catch (IOException error) { return "Couldn't put the shard on: " + error.Message + " Nothing changed."; }
            catch (UnauthorizedAccessException error) { return "Couldn't put the shard on: " + error.Message + " Nothing changed."; }
            WearShardSettings();
            return Shard.ImportSays(done);
        }

        // Her settings from the shard are already in preferences; this hands them to everything that reads them while she runs,
        // the same way she does when she starts.
        private void WearShardSettings()
        {
            PersonalSettings.Make();
            if (!File.Exists(Path.Combine(herFolder, "check-ins.md"))) careLines.Create();
            Brain.Nickname = preferences.Nickname;
            Brain.Wordiness = preferences.Wordiness;
            Brain.ReplyLength = preferences.ReplyLength;
            PointReplies();
            brain.Forget();
            PointEars();
            Said.Warm();
            if (!testing) Lingo.Use(Language == "English" ? null : Language);
            kokoro.Style = CompanionPack.Style ?? LocalVoice.Find(preferences.VoiceStyle);
            voice.VoiceId = preferences.VoiceId;
            Voice.Loudness = preferences.Volume;
            VoiceFx.Pitch = preferences.VoicePitch;
            VoiceFx.Speed = preferences.VoiceSpeed;
            VoiceFx.Robot = preferences.VoiceRobot;
            VoiceFx.Glitch = preferences.VoiceGlitch;
            VoiceFx.HdRobot = preferences.HdRobot;
            VoiceFx.HdGlitch = preferences.HdVoiceGlitch;
            VoiceFx.Layers = LayersOf(preferences);
            SetCharacterSize(preferences.Size);
            SetMainframeColours(preferences.MainframeColours);
            SavePreferences();
            ShowVoice(false);
            mainframe.Sync();
        }
    }

    internal sealed partial class Mainframe
    {
        internal const int ShardTall = 96;
        private Key exportShardKey, importShardKey;

        private void BuildShard(int y)
        {
            Section("SHARD >", 0, y);
            exportShardKey = Make("Export shard", 28, y + 24, 160, 22, delegate { ExportShard(); });
            exportShardKey.AccessibleName = "Export shard: save her personality, memories, voice and looks as one file, without your keys";
            importShardKey = Make("Import shard", 196, y + 24, 160, 22, delegate { ImportShard(); });
            importShardKey.AccessibleName = "Import shard: put a saved shard on her, after saving who she is now";
            Label hint = Caption("Carry her to another PC, or keep a copy.\nExports leave your keys out; backups don't.", 28, y + 54, Look.Mono(8.5f, FontStyle.Regular, GraphicsUnit.Point), Faint);
            hint.AutoSize = false;
            hint.Bounds = new Rectangle(28, y + 54, 328, 36);
        }

        internal string ShardShown { get { return exportShardKey == null || importShardKey == null ? "missing" : exportShardKey.Text + " | " + importShardKey.Text; } }

        private void ExportShard()
        {
            using (SaveFileDialog picker = new SaveFileDialog { Title = "Save her shard", Filter = "Capri shards (*" + Shard.Extension + ")|*" + Shard.Extension, DefaultExt = Shard.Extension.TrimStart('.'), AddExtension = true, FileName = Shard.Named(DateTime.Now), InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                string said = capri.ExportShard(picker.FileName);
                Notice.Tell(this, said, "Her shard", said.StartsWith("Couldn't", StringComparison.Ordinal));
            }
        }

        private void ImportShard()
        {
            using (OpenFileDialog picker = new OpenFileDialog { Title = "Pick her shard", Filter = "Capri shards (*" + Shard.Extension + ")|*" + Shard.Extension })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                if (!Question.Ask(this, Shard.Ask, "Import shard")) return;
                string said = capri.ImportShard(picker.FileName);
                Notice.Tell(this, said, "Her shard", !Shard.WentIn(said));
            }
        }
    }
#endif
}
