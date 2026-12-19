using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.Serialization.Json;
using System.Text;

namespace CapriDesktop
{
    internal static class ShardChecksShared
    {
        internal static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }

        internal static byte[] BytesOf(string path)
        {
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }

        internal static bool SameBytes(byte[] one, byte[] other)
        {
            if (one == null || other == null || one.Length != other.Length) return false;
            for (int i = 0; i < one.Length; i++) if (one[i] != other[i]) return false;
            return true;
        }

        internal static byte[] Utf8(string text)
        {
            return new UTF8Encoding(false).GetBytes(text);
        }

        internal static byte[] Json<T>(T value)
        {
            using (MemoryStream body = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(body, value);
                return body.ToArray();
            }
        }

        internal static T FromJson<T>(string text)
        {
            using (MemoryStream body = new MemoryStream(Encoding.UTF8.GetBytes(text)))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(body);
        }

        internal static void Put(ZipArchive zip, string name, byte[] bytes)
        {
            using (Stream entry = zip.CreateEntry(name).Open()) entry.Write(bytes, 0, bytes.Length);
        }

        internal static void PutText(ZipArchive zip, string name, string text)
        {
            using (StreamWriter writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) writer.Write(text);
        }

        internal static string MakeZip(string folder, string name, Action<ZipArchive> fill)
        {
            string path = Path.Combine(folder, name + Shard.Extension);
            using (FileStream stream = File.Create(path))
            using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Create))
                fill(zip);
            return path;
        }

        internal static byte[] ZippedSkin(string details, Dictionary<string, string> more)
        {
            using (MemoryStream bytes = new MemoryStream())
            {
                using (ZipArchive zip = new ZipArchive(bytes, ZipArchiveMode.Create, true))
                {
                    Put(zip, "skin.json", Utf8(details));
                    if (more != null)
                        foreach (KeyValuePair<string, string> file in more)
                            Put(zip, file.Key, Utf8(file.Value));
                }
                return bytes.ToArray();
            }
        }

        internal static List<string> Everything(string file, List<string> names)
        {
            List<string> seen = new List<string> { Encoding.UTF8.GetString(File.ReadAllBytes(file)) };
            using (ZipArchive zip = ZipFile.OpenRead(file))
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    names.Add(entry.FullName);
                    using (MemoryStream bytes = new MemoryStream())
                    {
                        using (Stream open = entry.Open()) open.CopyTo(bytes);
                        seen.Add(Encoding.UTF8.GetString(bytes.ToArray()));
                        seen.Add(Encoding.Unicode.GetString(bytes.ToArray()));
                    }
                }
            return seen;
        }

        internal static Func<List<ShardMod>, ICollection<string>, List<string>> Wearing(string home, Action<List<ShardMod>> worn)
        {
            return delegate(List<ShardMod> mods, ICollection<string> backedUp)
            {
                string folder = Path.Combine(home, "mods");
                Directory.CreateDirectory(folder);
                foreach (string old in Directory.GetFiles(folder))
                    if (backedUp == null || !backedUp.Contains(Shard.Full(old)))
                        throw new ShardException(Path.GetFileName(old) + " isn't in the backup.");
                foreach (string old in Directory.GetFiles(folder)) File.Delete(old);
                foreach (ShardMod mod in mods) File.Copy(mod.File, Path.Combine(folder, Path.GetFileName(mod.File)));
                if (worn != null) worn(mods);
                return new List<string>();
            };
        }

        internal static void PrepareFirstProfile(string first, string voiceKey, string pastedKey, string leakyKey, ShardPlace from)
        {
            Directory.CreateDirectory(Path.Combine(first, "mods"));
            Directory.CreateDirectory(Path.Combine(first, PersonalSettings.FolderName));
            File.WriteAllText(Path.Combine(first, "personality.md"), "You are Capri, but sleepier.\n");
            File.WriteAllText(Path.Combine(first, "me.md"), "- they main Sukuna\n- their eleven key is " + voiceKey + "\n");
            File.WriteAllText(Path.Combine(first, "memories.md"), "- 2026-11-28: they pasted " + pastedKey + " by mistake\n- 2026-11-28: they beat the boss\n");
            File.WriteAllText(Path.Combine(Path.Combine(first, PersonalSettings.FolderName), PersonalSettings.SysName), "never watch: bank\n");
            string goodMod = Path.Combine(Path.Combine(first, "mods"), "pal-names.capri-mod");
            string keyMod = Path.Combine(Path.Combine(first, "mods"), "leaky.capri-mod");
            File.WriteAllText(goodMod, "{\"format\":1,\"id\":\"pal-names\",\"name\":\"Pal names\",\"wake_names\":[\"Pal\"]}");
            File.WriteAllText(keyMod, "{\"format\":1,\"id\":\"leaky\",\"name\":\"Leaky\",\"description\":\"" + leakyKey + "\",\"wake_names\":[\"Leaky\"]}");
            from.Folder = first;
            from.NotesFile = Path.Combine(first, "me.md");
            from.Mods.Add(new ShardMod { File = goodMod, Id = "pal-names", On = true });
            from.Mods.Add(new ShardMod { File = keyMod, Id = "leaky", On = true });
        }

        internal static void VerifyExported(string shardFile, List<string> skipped, string[] planted, string[] sealedBlobs, string[] forbiddenFields, string[] extraAllowed, string skippedModId)
        {
            List<string> names = new List<string>();
            foreach (string text in Everything(shardFile, names))
            {
                if (planted != null)
                    foreach (string secret in planted)
                        if (text.IndexOf(secret, StringComparison.OrdinalIgnoreCase) >= 0)
                            throw new Exception("A planted secret got into the shard: " + secret.Substring(0, Math.Min(14, secret.Length)) + "...");
                if (sealedBlobs != null)
                    foreach (string blob in sealedBlobs)
                        if (text.IndexOf(blob, StringComparison.Ordinal) >= 0)
                            throw new Exception("An encrypted key from settings.json got into the shard.");
                if (forbiddenFields != null)
                    foreach (string field in forbiddenFields)
                        if (text.IndexOf("\"" + field + "\"", StringComparison.OrdinalIgnoreCase) >= 0)
                            throw new Exception("The shard has a " + field + " field in it.");
            }
            List<string> allowed = new List<string>(Shard.TextNames) { Shard.ManifestName, Shard.SettingsName, Shard.ModsOnName };
            if (extraAllowed != null) allowed.AddRange(extraAllowed);
            foreach (string name in names)
                if (!allowed.Contains(name) || name.IndexOf('\\') >= 0)
                    throw new Exception("The shard has a file that isn't on its list, or a Windows-style path: " + name);
            if (skippedModId != null)
                if (names.Contains("mods/" + skippedModId + ".capri-mod") || skipped == null || skipped.Count != 1 || skipped[0].IndexOf(skippedModId, StringComparison.Ordinal) < 0)
                    throw new Exception("A mod holding a key went in, or wasn't said: " + (skipped == null ? "" : string.Join(" / ", skipped.ToArray())));
        }

        internal static void PrepareSecondProfile(string second, ShardPlace to, Action<List<ShardMod>> worn)
        {
            Directory.CreateDirectory(Path.Combine(second, "mods"));
            File.WriteAllText(Path.Combine(second, "personality.md"), "You are Capri from the second PC.\n");
            File.WriteAllText(Path.Combine(second, "me.md"), "- they play Minecraft\n");
            File.WriteAllText(Path.Combine(second, "memories.md"), "- 2026-11-01: second PC\n");
            File.WriteAllText(Path.Combine(second, "check-ins.md"), "Drink some water.\n");
            string oldSkin = Path.Combine(Path.Combine(second, "mods"), "old-skin.capri-skin");
            File.WriteAllText(oldSkin, "pretend skin");
            to.Folder = second;
            to.NotesFile = Path.Combine(second, "me.md");
            to.WearMods = Wearing(second, worn);
            to.Mods.Add(new ShardMod { File = oldSkin, Id = "old-skin", On = false });
        }

        internal static void VerifyRoundtrip(string folder, string second, Shard.Result done, List<ShardMod> worn, string expectedOldNickname, Action<ShardSettings> checkBackupSettings)
        {
            if (Read(Path.Combine(second, "personality.md")) != "You are Capri, but sleepier.\n") throw new Exception("Her personality didn't come across.");
            if (Read(Path.Combine(second, "me.md")) != "- they main Sukuna\n- their eleven key is " + Shard.LeftOut + "\n") throw new Exception("Her notes didn't come across cleaned: " + Read(Path.Combine(second, "me.md")));
            string memories = Read(Path.Combine(second, "memories.md"));
            if (memories == null || memories.IndexOf("they beat the boss", StringComparison.Ordinal) < 0 || memories.IndexOf("second PC", StringComparison.Ordinal) >= 0) throw new Exception("Her memories were merged or lost instead of replaced.");
            if (File.Exists(Path.Combine(second, "check-ins.md"))) throw new Exception("Check-in lines the shard didn't have were kept, so the shard was merged.");
            if (Read(Path.Combine(Path.Combine(second, PersonalSettings.FolderName), PersonalSettings.SysName)) != "never watch: bank\n") throw new Exception("Her sys.md didn't come across.");
            if (worn == null || worn.Count != 1 || worn[0].Id != "pal-names" || !worn[0].On || File.Exists(Path.Combine(Path.Combine(second, "mods"), "old-skin.capri-skin")) || !File.Exists(Path.Combine(Path.Combine(second, "mods"), "pal-names.capri-mod")))
                throw new Exception("Her mods didn't swap for the shard's, on as they were.");
            if (!File.Exists(done.Backup) || Path.GetFileName(done.Backup) != "before-import-2026-11-29-030405" + Shard.Extension || Directory.GetDirectories(Path.Combine(second, Shard.BackupFolder)).Length != 0) throw new Exception("No backup was made first, or her unpacking folder stayed.");
            ShardContents back = Shard.Open(done.Backup, Path.Combine(folder, "look-back"));
            string backPersonality;
            if (!back.Texts.TryGetValue(Shard.PersonalityName, out backPersonality) || backPersonality != "You are Capri from the second PC.\n"
                || (expectedOldNickname != null && back.Settings.Nickname != expectedOldNickname)
                || back.Mods.Count != 1 || back.Mods[0].Id != "old-skin")
                throw new Exception("The backup isn't who she was before the import.");
            if (checkBackupSettings != null) checkBackupSettings(back.Settings);
        }

        internal static void CheckRefusals(string folder, string shardFile, ShardPlace to, string second, string strayFileName)
        {
            string before = Read(Path.Combine(second, "personality.md"));
            string backupsDir = Path.Combine(second, Shard.BackupFolder);
            int backups = Directory.Exists(backupsDir) ? Directory.GetFiles(backupsDir).Length : 0;
            Action<string, string, string> refuses = delegate(string name, string file, string why)
            {
                try { Shard.Import(file, to, "9.9.9", DateTime.Now); }
                catch (ShardException error)
                {
                    if (error.Message.IndexOf(why, StringComparison.Ordinal) < 0) throw new Exception("A " + name + " shard was turned down for the wrong reason: " + error.Message);
                    int nowFiles = Directory.Exists(backupsDir) ? Directory.GetFiles(backupsDir).Length : 0;
                    int nowDirs = Directory.Exists(backupsDir) ? Directory.GetDirectories(backupsDir).Length : 0;
                    if (Read(Path.Combine(second, "personality.md")) != before || nowFiles != backups || nowDirs != 0)
                        throw new Exception("A " + name + " shard changed her or left files behind.");
                    return;
                }
                throw new Exception("A " + name + " shard went in.");
            };
            const string head = "{\"format\":\"capri-shard\",\"version\":1}";
            refuses("newer", MakeZip(folder, "newer", delegate(ZipArchive zip) { PutText(zip, Shard.ManifestName, "{\"format\":\"capri-shard\",\"version\":2}"); PutText(zip, Shard.SettingsName, "{}"); }), "newer Capri");
            refuses("versionless", MakeZip(folder, "zero", delegate(ZipArchive zip) { PutText(zip, Shard.ManifestName, "{\"format\":\"capri-shard\",\"version\":0}"); PutText(zip, Shard.SettingsName, "{}"); }), "version");
            refuses("other format", MakeZip(folder, "other", delegate(ZipArchive zip) { PutText(zip, Shard.ManifestName, "{\"format\":\"capri-mod\",\"version\":1}"); PutText(zip, Shard.SettingsName, "{}"); }), "isn't a Capri shard");
            refuses("manifestless", MakeZip(folder, "bare", delegate(ZipArchive zip) { PutText(zip, Shard.SettingsName, "{}"); }), "isn't a Capri shard");
            refuses("settingless", MakeZip(folder, "nosettings", delegate(ZipArchive zip) { PutText(zip, Shard.ManifestName, head); }), "missing settings.json");
            refuses("broken manifest", MakeZip(folder, "badjson", delegate(ZipArchive zip) { PutText(zip, Shard.ManifestName, "{format:"); PutText(zip, Shard.SettingsName, "{}"); }), "broken");
            refuses("stray file", MakeZip(folder, "stray", delegate(ZipArchive zip) { PutText(zip, Shard.ManifestName, head); PutText(zip, Shard.SettingsName, "{}"); PutText(zip, strayFileName, "x"); }), "doesn't take");
            refuses("escaping", MakeZip(folder, "escape", delegate(ZipArchive zip) { PutText(zip, Shard.ManifestName, head); PutText(zip, Shard.SettingsName, "{}"); PutText(zip, "mods/../../evil.capri-mod", "x"); }), "doesn't take");
            refuses("rooted", MakeZip(folder, "rooted", delegate(ZipArchive zip) { PutText(zip, Shard.ManifestName, head); PutText(zip, Shard.SettingsName, "{}"); PutText(zip, "/etc/evil.capri-mod", "x"); }), "doesn't take");
            refuses("backslashed", MakeZip(folder, "backslash", delegate(ZipArchive zip) { PutText(zip, Shard.ManifestName, head); PutText(zip, Shard.SettingsName, "{}"); PutText(zip, "her\\personality.md", "x"); }), "doesn't take");
            refuses("code mod", MakeZip(folder, "code", delegate(ZipArchive zip) { PutText(zip, Shard.ManifestName, head); PutText(zip, Shard.SettingsName, "{}"); PutText(zip, "mods/run.capri-code", "x"); }), "doesn't take");
            string junk = Path.Combine(folder, "junk" + Shard.Extension);
            File.WriteAllBytes(junk, Encoding.ASCII.GetBytes("this is not a zip at all, just words pretending"));
            refuses("junk", junk, "damaged");
            byte[] whole = File.ReadAllBytes(shardFile);
            string cut = Path.Combine(folder, "cut" + Shard.Extension);
            byte[] half = new byte[whole.Length / 2];
            Array.Copy(whole, half, half.Length);
            File.WriteAllBytes(cut, half);
            refuses("cut short", cut, "damaged");
        }

        internal static Shard.Result CheckKeepsTheirLists(string folder, Func<string, ShardPlace> makePlace)
        {
            string giver = Path.Combine(folder, "lists-giver"), mac = Path.Combine(folder, "lists-mac");
            string giverSys = Path.Combine(Path.Combine(giver, PersonalSettings.FolderName), PersonalSettings.SysName);
            string macSys = Path.Combine(Path.Combine(mac, PersonalSettings.FolderName), PersonalSettings.SysName);
            Directory.CreateDirectory(Path.GetDirectoryName(giverSys));
            Directory.CreateDirectory(Path.GetDirectoryName(macSys));
            File.WriteAllText(Path.Combine(giver, "personality.md"), "You are Capri, from a PC that watches everything.\n");
            File.WriteAllText(giverSys, "never watch: \nask about me: 0\n");
            string empty = Path.Combine(folder, "lists-empty" + Shard.Extension);
            Shard.Export(new ShardPlace { Folder = giver, NotesFile = Path.Combine(giver, "me.md") }, new ShardSettings(), empty, "9.9.9");
            byte[] macWas = Utf8("never watch: 1password, Signal\r\ndoomscroll sites: reddit\r\nask about me: 1\r\n");
            File.WriteAllBytes(macSys, macWas);
            Func<ShardPlace> macPlace = delegate
            {
                ShardPlace place = makePlace != null ? makePlace(null) : new ShardPlace();
                place.Folder = mac;
                place.NotesFile = Path.Combine(mac, "me.md");
                place.WearMods = Wearing(mac, null);
                return place;
            };
            Shard.Result done = Shard.Import(empty, macPlace(), "9.9.9", new DateTime(2026, 11, 29, 6, 0, 0));
            Dictionary<string, string> now = PersonalSettings.Parse(Read(macSys));
            string never, doom, ask;
            now.TryGetValue(PersonalSettings.NeverWatchKey, out never);
            now.TryGetValue(Doomscroll.ListKey, out doom);
            now.TryGetValue(PersonalSettings.AskKey, out ask);
            if (never == null || never.IndexOf("1password", StringComparison.Ordinal) < 0 || never.IndexOf("Signal", StringComparison.Ordinal) < 0 || doom == null || doom.IndexOf("reddit", StringComparison.Ordinal) < 0 || ask != "0")
                throw new Exception("A shard with an empty never-watch list emptied the Mac's lists, or didn't bring its own ask-about-me: " + Read(macSys));
            if (Shard.ImportSays(done).IndexOf(Shard.BackupIsLocal, StringComparison.Ordinal) < 0) throw new Exception("Her result doesn't say the backup is for this PC only.");
            Shard.Import(done.Backup, macPlace(), "9.9.9", new DateTime(2026, 11, 29, 6, 1, 0));
            if (!SameBytes(File.ReadAllBytes(macSys), macWas))
                throw new Exception("Going back didn't bring the Mac's sys.md back byte for byte: " + Read(macSys));
            return done;
        }

        internal static void CheckBackupKeepsEverything(string folder, string[] planted, string[] keys, Func<string, ShardPlace> makePlace)
        {
            string third = Path.Combine(folder, "third"), thirdMods = Path.Combine(third, "mods");
            string thirdSys = Path.Combine(Path.Combine(third, PersonalSettings.FolderName), PersonalSettings.SysName);
            Directory.CreateDirectory(thirdMods);
            Directory.CreateDirectory(Path.GetDirectoryName(thirdSys));
            List<byte> odd = new List<byte>(Utf8("- 2026-11-29: an odd byte "));
            odd.Add(0xFF);
            odd.AddRange(Utf8(" from an old editor\r\n- they pasted " + planted[1] + "\r\n"));
            List<byte> marked = new List<byte>(Encoding.UTF8.GetPreamble());
            marked.AddRange(Utf8("You are Capri on the third PC.\r\nShe hums.\r\n"));
            Dictionary<string, byte[]> wordsWere = new Dictionary<string, byte[]>
            {
                { Path.Combine(third, "personality.md"), marked.ToArray() },
                { Path.Combine(third, "me.md"), Utf8("- their key is " + keys[0] + "\n") },
                { Path.Combine(third, "memories.md"), odd.ToArray() },
                { Path.Combine(third, "check-ins.md"), Utf8("Drink some water, " + planted[2] + "\n") },
                { thirdSys, Utf8("never watch: bank, Discord.exe\ndoomscroll sites: tiktok, twitch\nask about me: 0\n") }
            };
            foreach (KeyValuePair<string, byte[]> words in wordsWere) File.WriteAllBytes(words.Key, words.Value);

            byte[] readme = ZippedSkin("{\"format\":1,\"id\":\"readme-key\",\"name\":\"Readme key\"}", new Dictionary<string, string> { { "readme.md", "Made with " + planted[1] + " pasted in by mistake." } });
            byte[] broken = ZippedSkin("{\"format\":1,\"id\":\"broken\",\"name\":\"Broken\"}", new Dictionary<string, string>());
            broken[3] = 0x05;
            Dictionary<string, byte[]> modsWere = new Dictionary<string, byte[]>
            {
                { Path.Combine(thirdMods, "readme-key.capri-skin"), readme },
                { Path.Combine(thirdMods, "broken.capri-skin"), broken },
                { Path.Combine(thirdMods, "Odd_Name.capri-mod"), Utf8("{\"format\":1,\"id\":\"Odd_Name\",\"name\":\"Odd\",\"wake_names\":[\"Odd\"]}") },
                { Path.Combine(thirdMods, "twin.capri-mod"), Utf8("{\"format\":1,\"id\":\"twin\",\"name\":\"Twin\",\"wake_names\":[\"Twin\"]}") },
                { Path.Combine(thirdMods, "twin.capri-companion"), Utf8("a pack that shares the names mod's id") }
            };
            foreach (KeyValuePair<string, byte[]> mod in modsWere) File.WriteAllBytes(mod.Key, mod.Value);
            if (!Shard.ModHoldsKey(readme, keys) || !Shard.ModHoldsKey(broken, keys)) throw new Exception("The readme or broken skin wouldn't be left out of a shard to share, so this check proves nothing.");

            Func<ShardPlace> thirdNow = delegate
            {
                ShardPlace place = makePlace != null ? makePlace("Tess") : new ShardPlace();
                place.Folder = third;
                place.NotesFile = Path.Combine(third, "me.md");
                place.Keys = keys;
                foreach (string file in Directory.GetFiles(thirdMods))
                {
                    string id = Path.GetFileNameWithoutExtension(file);
                    place.Mods.Add(new ShardMod { File = file, Id = id, On = id != "broken" });
                }
                place.WearMods = Wearing(third, null);
                return place;
            };

            string giver = Path.Combine(folder, "giver");
            Directory.CreateDirectory(Path.Combine(giver, PersonalSettings.FolderName));
            File.WriteAllText(Path.Combine(giver, "personality.md"), "You are the shard's Capri.\n");
            File.WriteAllText(Path.Combine(Path.Combine(giver, PersonalSettings.FolderName), PersonalSettings.SysName), "never watch: \n");
            string empty = Path.Combine(folder, "empty-list" + Shard.Extension);
            Shard.Export(new ShardPlace { Folder = giver, NotesFile = Path.Combine(giver, "me.md") }, new ShardSettings { Nickname = "Giver" }, empty, "9.9.9");

            ShardPlace missing = thirdNow();
            missing.Mods.RemoveAll(delegate(ShardMod mod) { return mod.Id == "broken"; });
            bool stopped = false;
            try { Shard.Import(empty, missing, "9.9.9", new DateTime(2026, 11, 29, 5, 0, 0)); }
            catch (ShardException error) { stopped = error.Message.IndexOf("broken", StringComparison.Ordinal) >= 0; }
            if (!stopped) throw new Exception("A shard went in though her backup didn't hold one of the mods it would take off.");
            foreach (KeyValuePair<string, byte[]> words in wordsWere) if (!SameBytes(BytesOf(words.Key), words.Value)) throw new Exception("A refused import still changed " + Path.GetFileName(words.Key) + ".");
            foreach (KeyValuePair<string, byte[]> mod in modsWere) if (!SameBytes(BytesOf(mod.Key), mod.Value)) throw new Exception("A refused import still took " + Path.GetFileName(mod.Key) + " off.");
            if (Directory.Exists(Path.Combine(third, Shard.BackupFolder)) && Directory.GetFileSystemEntries(Path.Combine(third, Shard.BackupFolder)).Length != 0) throw new Exception("A refused import left a backup or a folder behind.");

            Shard.Result done = Shard.Import(empty, thirdNow(), "9.9.9", new DateTime(2026, 11, 29, 5, 1, 0));
            Dictionary<string, string> sys = PersonalSettings.Parse(File.ReadAllText(thirdSys));
            string never, doom;
            sys.TryGetValue(PersonalSettings.NeverWatchKey, out never);
            sys.TryGetValue(Doomscroll.ListKey, out doom);
            if (never == null || never.IndexOf("bank", StringComparison.Ordinal) < 0 || never.IndexOf("Discord.exe", StringComparison.Ordinal) < 0 || doom == null || doom.IndexOf("tiktok", StringComparison.Ordinal) < 0 || doom.IndexOf("twitch", StringComparison.Ordinal) < 0)
                throw new Exception("A shard with an empty never-watch list emptied this PC's lists: " + File.ReadAllText(thirdSys));
            if (File.ReadAllText(Path.Combine(third, "personality.md")) != "You are the shard's Capri.\n" || File.Exists(Path.Combine(third, "me.md")) || Directory.GetFiles(thirdMods).Length != 0)
                throw new Exception("The shard didn't replace her words and mods.");
            if (Shard.ImportSays(done).IndexOf(Shard.BackupIsLocal, StringComparison.Ordinal) < 0 || !Path.GetFileName(done.Backup).StartsWith(Shard.BackupLead, StringComparison.Ordinal))
                throw new Exception("Her result doesn't say the backup is for this PC only, or its name could pass for one to share: " + Shard.ImportSays(done));

            ShardContents back = Shard.Open(done.Backup, Path.Combine(folder, "look-third"));
            foreach (KeyValuePair<string, byte[]> words in wordsWere)
            {
                string name = Array.Find(Shard.TextNames, delegate(string each) { return Shard.Where(third, each) == words.Key; });
                byte[] held;
                if (name == null || !back.Raw.TryGetValue(name, out held) || !SameBytes(held, words.Value)) throw new Exception("Her backup didn't keep " + Path.GetFileName(words.Key) + " byte for byte.");
            }
            List<byte[]> heldMods = back.Mods.ConvertAll(delegate(ShardMod mod) { return File.ReadAllBytes(mod.File); });
            foreach (KeyValuePair<string, byte[]> mod in modsWere) if (!heldMods.Exists(delegate(byte[] held) { return SameBytes(held, mod.Value); })) throw new Exception("Her backup left out " + Path.GetFileName(mod.Key) + ".");

            Shard.Import(done.Backup, thirdNow(), "9.9.9", new DateTime(2026, 11, 29, 5, 2, 0));
            foreach (KeyValuePair<string, byte[]> words in wordsWere) if (!SameBytes(BytesOf(words.Key), words.Value)) throw new Exception("Going back didn't bring " + Path.GetFileName(words.Key) + " back byte for byte.");
            List<byte[]> modsNow = new List<string>(Directory.GetFiles(thirdMods)).ConvertAll(delegate(string file) { return File.ReadAllBytes(file); });
            if (modsNow.Count != modsWere.Count) throw new Exception("Going back brought " + modsNow.Count + " mods back, not " + modsWere.Count + ".");
            foreach (KeyValuePair<string, byte[]> mod in modsWere) if (!modsNow.Exists(delegate(byte[] now) { return SameBytes(now, mod.Value); })) throw new Exception("Going back lost " + Path.GetFileName(mod.Key) + ".");
        }

        internal static void CheckBigBackup(List<string> checks, string folder, Func<string, ShardPlace> makePlace)
        {
            string fourth = Path.Combine(folder, "fourth"), fourthMods = Path.Combine(fourth, "mods"), backups = Path.Combine(fourth, Shard.BackupFolder);
            string fourthSys = Path.Combine(Path.Combine(fourth, PersonalSettings.FolderName), PersonalSettings.SysName);
            string adds = Path.Combine(folder, "adds-giver"), addsShard = Path.Combine(folder, "adds-steam" + Shard.Extension);
            string outside = Path.Combine(folder, "outside"), wordy = Path.Combine(folder, "wordy" + Shard.Extension);
            try
            {
                Directory.CreateDirectory(fourthMods);
                Directory.CreateDirectory(Path.GetDirectoryName(fourthSys));
                Directory.CreateDirectory(outside);
                File.WriteAllText(Path.Combine(fourth, "personality.md"), "You are Capri on the fourth PC.\n");
                File.WriteAllText(fourthSys, "never watch: bank\n");
                string huge = Path.Combine(fourthMods, "huge.capri-skin");
                using (FileStream stream = File.Create(huge)) stream.SetLength(101L * 1024 * 1024);
                for (int i = 0; i < 210; i++)
                    File.WriteAllText(Path.Combine(fourthMods, "names-" + i + ".capri-mod"), "{\"format\":1,\"id\":\"names-" + i + "\",\"name\":\"Names\",\"wake_names\":[\"N" + i + "\"]}");
                int modsWere = Directory.GetFiles(fourthMods).Length;
                Func<ShardPlace> fourthNow = delegate
                {
                    ShardPlace place = makePlace != null ? makePlace("Quinn") : new ShardPlace();
                    place.Folder = fourth;
                    place.NotesFile = Path.Combine(fourth, "me.md");
                    foreach (string file in Directory.GetFiles(fourthMods)) place.Mods.Add(new ShardMod { File = file, Id = Path.GetFileNameWithoutExtension(file), On = true });
                    place.WearMods = Wearing(fourth, null);
                    return place;
                };

                Directory.CreateDirectory(Path.Combine(adds, PersonalSettings.FolderName));
                File.WriteAllText(Path.Combine(adds, "personality.md"), "You are the Steam-shy Capri.\n");
                File.WriteAllText(Path.Combine(Path.Combine(adds, PersonalSettings.FolderName), PersonalSettings.SysName), "never watch: steam\n");
                Shard.Export(new ShardPlace { Folder = adds, NotesFile = Path.Combine(adds, "me.md") }, new ShardSettings { Nickname = "Steamless" }, addsShard, "9.9.9");
                Shard.Result done = Shard.Import(addsShard, fourthNow(), "9.9.9", new DateTime(2026, 11, 29, 7, 0, 0));
                if (Directory.GetFiles(fourthMods).Length != 0 || File.ReadAllText(Path.Combine(fourth, "personality.md")) != "You are the Steam-shy Capri.\n")
                    throw new Exception("A shard didn't go onto a PC with a mod past 100 MB and over 200 files.");

                string copied = Path.Combine(outside, Path.GetFileName(done.Backup));
                File.Copy(done.Backup, copied);
                string refusal = null;
                try { Shard.Open(copied, Path.Combine(folder, "look-outside")); }
                catch (ShardException error) { refusal = error.Message; }
                if (refusal == null || refusal.IndexOf("more files", StringComparison.Ordinal) < 0) throw new Exception("A copy of her backup outside her shards folder opened with a backup's limits: " + refusal);
                File.Delete(copied);
                string lone = Path.Combine(outside, "lone-huge" + Shard.Extension);
                using (ZipArchive zip = ZipFile.Open(lone, ZipArchiveMode.Create))
                {
                    Put(zip, Shard.ManifestName, Encoding.UTF8.GetBytes("{\"format\":\"capri-shard\",\"version\":1}"));
                    Put(zip, Shard.SettingsName, Encoding.UTF8.GetBytes("{}"));
                    using (Stream entry = zip.CreateEntry("mods/huge.capri-skin").Open()) { byte[] zeros = new byte[1024 * 1024]; for (int i = 0; i < 101; i++) entry.Write(zeros, 0, zeros.Length); }
                }
                refusal = null;
                try { Shard.Open(lone, Path.Combine(folder, "look-lone")); }
                catch (ShardException error) { refusal = error.Message; }
                if (refusal == null || refusal.IndexOf("huge", StringComparison.Ordinal) < 0) throw new Exception("A shard with a mod past 100 MB went in, or didn't name it: " + refusal);
                File.Delete(lone);

                Shard.Result back = Shard.Import(done.Backup, fourthNow(), "9.9.9", new DateTime(2026, 11, 29, 7, 1, 0));
                if (back.Skipped.Count != 0 || Directory.GetFiles(fourthMods).Length != modsWere || new FileInfo(huge).Length != 101L * 1024 * 1024 || File.ReadAllText(Path.Combine(fourth, "personality.md")) != "You are Capri on the fourth PC.\n")
                    throw new Exception("Her backup with a mod past 100 MB and over 200 files didn't bring her back: " + Directory.GetFiles(fourthMods).Length + " of " + modsWere + " mods.");
                string never;
                PersonalSettings.Parse(File.ReadAllText(fourthSys)).TryGetValue(PersonalSettings.NeverWatchKey, out never);
                if (never == null || never.IndexOf("bank", StringComparison.Ordinal) < 0 || never.IndexOf("steam", StringComparison.Ordinal) < 0)
                    throw new Exception("Going back took an app the shard added off her never-watch list, or lost hers: " + never);
                if (checks != null)
                    checks.Add("PASS Shard backup opens however big: a PC with a mod past 100 MB and over 200 mods backs up, takes a shard and goes back from that backup with every mod; a copy of the backup outside her shards folder and a shard with a mod past 100 MB are held to a shard's limits, the mod named; going back keeps the app a shard added to her never-watch list");

                string longMemories = new string('a', 9 * 1024 * 1024);
                using (ZipArchive zip = ZipFile.Open(wordy, ZipArchiveMode.Create))
                {
                    Put(zip, Shard.ManifestName, Encoding.UTF8.GetBytes("{\"format\":\"capri-shard\",\"version\":1}"));
                    Put(zip, Shard.SettingsName, Encoding.UTF8.GetBytes("{}"));
                    Put(zip, Shard.MemoriesName, Encoding.UTF8.GetBytes(longMemories));
                }
                refusal = null;
                try { Shard.Import(wordy, fourthNow(), "9.9.9", new DateTime(2026, 11, 29, 8, 0, 0)); }
                catch (ShardException error) { refusal = error.Message; }
                if (refusal == null || refusal.IndexOf("memories.md", StringComparison.Ordinal) < 0 || File.Exists(Path.Combine(fourth, "memories.md")))
                    throw new Exception("A shard from outside her shards folder with a memories.md past 8 MB went in, or didn't say why: " + refusal);
                string ownWordy = Path.Combine(backups, Shard.BackupLead + "2026-11-29-080000" + Shard.Extension);
                File.Copy(wordy, ownWordy);
                Shard.Import(ownWordy, fourthNow(), "9.9.9", new DateTime(2026, 11, 29, 8, 1, 0));
                if (!File.Exists(Path.Combine(fourth, "memories.md")) || new FileInfo(Path.Combine(fourth, "memories.md")).Length != longMemories.Length)
                    throw new Exception("Her own backup with a memories.md past 8 MB didn't go back in.");
                if (checks != null)
                    checks.Add("PASS Shard text limits: a memories.md past 8 MB is turned down from a shard someone handed over, naming it, and goes back in from one of her own backups");
            }
            finally
            {
                foreach (string gone in new[] { fourth, adds, outside, Path.Combine(folder, "look-outside"), Path.Combine(folder, "look-lone") }) if (Directory.Exists(gone)) Directory.Delete(gone, true);
                foreach (string gone in new[] { addsShard, wordy }) if (File.Exists(gone)) File.Delete(gone);
            }
        }

        internal static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception("ShardChecksShared check failed: " + message);
        }

        internal static void Checks(List<string> checks)
        {
            if (checks == null) checks = new List<string>();
            string root = Path.Combine(Path.GetTempPath(), "capri-shard-shared-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string missing = Path.Combine(root, "missing.txt");
                Assert(Read(missing) == null && BytesOf(missing) == null, "Read/BytesOf missing file");
                byte[] utf8NoBom = Utf8("hello");
                Assert(utf8NoBom.Length == 5 && utf8NoBom[0] == (byte)'h', "Utf8 wrote unexpected bytes or BOM");
                Assert(!SameBytes(null, utf8NoBom) && !SameBytes(utf8NoBom, null) && !SameBytes(utf8NoBom, Utf8("hell")) && !SameBytes(utf8NoBom, Utf8("hellx")) && SameBytes(utf8NoBom, new byte[] { 104, 101, 108, 108, 111 }), "SameBytes edge cases failed");

                string samplePath = Path.Combine(root, "sample.txt");
                File.WriteAllBytes(samplePath, utf8NoBom);
                Assert(Read(samplePath) == "hello" && SameBytes(BytesOf(samplePath), utf8NoBom), "Read/BytesOf existing file");

                ShardSettings roundSettings = FromJson<ShardSettings>(Encoding.UTF8.GetString(Json(new ShardSettings { Nickname = "Sam", VoicePitch = 2, VoiceLayers = true, LayerDelay1 = 60 })));
                Assert(roundSettings.Nickname == "Sam" && roundSettings.VoicePitch == 2 && roundSettings.VoiceLayers && roundSettings.LayerDelay1 == 60, "Json/FromJson roundtrip failed");

                Assert(Shard.Named(new DateTime(2026, 11, 29)) == "Capri-2026-11-29.capri-shard", "Shard.Named mismatch");
                Assert(Shard.Where(root, Shard.SystemName) == Path.Combine(Path.Combine(root, PersonalSettings.FolderName), PersonalSettings.SysName), "Shard.Where sys.md mismatch");
                Assert(Shard.Where(root, Shard.PersonalityName) == Path.Combine(root, "personality.md"), "Shard.Where personality.md mismatch");
                Assert(Shard.Travels("a.capri-mod") && Shard.Travels("B.CAPRI-SKIN") && Shard.Travels("c.capri-companion") && !Shard.Travels("d.capri-code") && !Shard.Travels("e.capri-plugin") && !Shard.Travels(null), "Shard.Travels mismatch");
                Assert(Shard.WentIn("Her shard is in.") && !Shard.WentIn("Only part of the shard went in"), "Shard.WentIn mismatch");
                Assert(Shard.ExportSays("x.capri-shard", new List<string>()).IndexOf("x.capri-shard", StringComparison.Ordinal) >= 0, "Shard.ExportSays empty skipped");
                Assert(Shard.ExportSays("x.capri-shard", new List<string> { "skipped-mod" }).IndexOf("Left out: skipped-mod", StringComparison.Ordinal) >= 0, "Shard.ExportSays skipped");

                string[] keys = { "shardfake-key-123456", "short" };
                string dirty = "key=" + keys[0] + " SHARDFAKE-KEY-123456 pasted=sk-ant-api03-SHARDFAKE0000000000000000 short";
                string cleaned = Shard.Clean(dirty, keys);
                Assert(cleaned == "key=" + Shard.LeftOut + " " + Shard.LeftOut + " pasted=" + Shard.LeftOut + " short", "Shard.Clean mismatch: " + cleaned);
                Assert(Shard.Clean(null, null) == "" && Shard.HoldsKey(dirty, keys) && !Shard.HoldsKey("plain line short", keys), "Shard.HoldsKey mismatch");

                byte[] cleanZip = ZippedSkin("{\"format\":1,\"id\":\"ok\",\"name\":\"Ok\"}", new Dictionary<string, string> { { "preview.png", keys[0] } });
                byte[] keyedZip = ZippedSkin("{\"format\":1,\"id\":\"bad\",\"name\":\"Bad\"}", new Dictionary<string, string> { { "notes.txt", "token " + keys[0] } });
                byte[] damagedZip = ZippedSkin("{\"format\":1,\"id\":\"bad\",\"name\":\"Bad\"}", null);
                damagedZip[3] = 0x05;
                Assert(!Shard.ModHoldsKey(cleanZip, keys) && Shard.ModHoldsKey(keyedZip, keys) && Shard.ModHoldsKey(damagedZip, keys), "Shard.ModHoldsKey zip checks failed");
                Assert(Shard.ModHoldsKey(Utf8("nvapi-SHARDFAKE0000000000000000"), keys) && !Shard.ModHoldsKey(Utf8("clean mod"), keys), "Shard.ModHoldsKey raw checks failed");

                string wearHome = Path.Combine(root, "wear-home");
                Directory.CreateDirectory(Path.Combine(wearHome, "mods"));
                string oldModPath = Path.Combine(Path.Combine(wearHome, "mods"), "existing.capri-skin");
                File.WriteAllText(oldModPath, "old");
                bool wearBlocked = false;
                try { Wearing(wearHome, null)(new List<ShardMod>(), new HashSet<string>()); }
                catch (ShardException) { wearBlocked = true; }
                Assert(wearBlocked && File.Exists(oldModPath), "Wearing allowed taking off an unbacked mod");

                string first = Path.Combine(root, "first"), second = Path.Combine(root, "second");
                string voiceKey = "shardfake-elevenlabs-7Q2vX9mL4pR8tW1z", pastedKey = "sk-ant-api03-SHARDFAKEpastedIntoChat0000000000", leakyKey = "nvapi-SHARDFAKEnvidiaKey000000000000000";
                string[] planted = { voiceKey, pastedKey, leakyKey };
                ShardPlace from = new ShardPlace { Keys = new[] { voiceKey } };
                PrepareFirstProfile(first, voiceKey, pastedKey, leakyKey, from);
                string shardFile = Path.Combine(root, Shard.Named(new DateTime(2026, 11, 29)));
                List<string> skipped = Shard.Export(from, new ShardSettings { Nickname = "Sam", VoicePitch = 2, VoiceLayers = true, LayerDelay1 = 60 }, shardFile, "9.9.9");
                VerifyExported(shardFile, skipped, planted, null, new[] { "VoiceKey", "CloudModel", "password", "token" }, new[] { "mods/pal-names.capri-mod" }, "leaky");

                bool caughtLeak = false;
                try { VerifyExported(shardFile, skipped, new[] { "sleepier" }, null, null, new[] { "mods/pal-names.capri-mod" }, "leaky"); }
                catch (Exception) { caughtLeak = true; }
                Assert(caughtLeak, "VerifyExported missed planted leak");

                bool caughtBackslash = false;
                string backslashZip = MakeZip(root, "backslash-check", delegate(ZipArchive zip) { PutText(zip, "mods\\pal-names.capri-mod", "x"); });
                try { VerifyExported(backslashZip, new List<string>(), null, null, null, new[] { "mods\\pal-names.capri-mod" }, null); }
                catch (Exception) { caughtBackslash = true; }
                Assert(caughtBackslash, "VerifyExported missed backslash path");

                List<ShardMod> worn = null;
                ShardPlace to = new ShardPlace { Keys = new[] { "second-profile-own-key-000" } };
                PrepareSecondProfile(second, to, delegate(List<ShardMod> mods) { worn = mods; });
                Shard.Result done = Shard.Import(shardFile, to, "9.9.9", new DateTime(2026, 11, 29, 3, 4, 5));
                VerifyRoundtrip(root, second, done, worn, null, null);
                CheckRefusals(root, shardFile, to, second, "voice-key");
                CheckBackupKeepsEverything(root, planted, new[] { voiceKey, pastedKey, leakyKey }, null);
                CheckKeepsTheirLists(root, null);

                string pruneDir = Path.Combine(root, "prune"), keepSub = Path.Combine(pruneDir, "kept");
                Directory.CreateDirectory(keepSub);
                for (int day = 1; day <= 6; day++)
                    File.WriteAllText(Path.Combine(pruneDir, Shard.BackupLead + "2020-01-0" + day + "-120000" + Shard.Extension), "old");
                string keepFile = Path.Combine(pruneDir, Shard.BackupLead + "2020-01-07-120000" + Shard.Extension);
                string sameSecFile = Path.Combine(pruneDir, Shard.BackupLead + "2020-01-07-120000-2" + Shard.Extension);
                string decoyFile = Path.Combine(pruneDir, "my-copy" + Shard.Extension);
                string subBackup = Path.Combine(keepSub, Shard.BackupLead + "2020-01-01-120000" + Shard.Extension);
                File.WriteAllText(keepFile, "keep");
                File.WriteAllText(sameSecFile, "same-sec");
                File.WriteAllText(decoyFile, "decoy");
                File.WriteAllText(subBackup, "sub");
                Assert(Shard.IsBackup(keepFile, pruneDir) && Shard.IsBackup(sameSecFile, pruneDir) && !Shard.IsBackup(decoyFile, pruneDir) && !Shard.IsBackup(subBackup, pruneDir) && !Shard.IsBackup(null, pruneDir), "Shard.IsBackup checks failed");
                List<string> pruned = Shard.Prune(pruneDir, keepFile);
                Assert(pruned.Count == 3 && File.Exists(keepFile) && File.Exists(sameSecFile) && File.Exists(decoyFile) && File.Exists(subBackup)
                    && Directory.GetFiles(pruneDir, Shard.BackupLead + "*" + Shard.Extension).Length == Shard.BackupsKept, "Shard.Prune failed");

                checks.Add("PASS ShardChecksShared: zip helpers, key stripping, export/import roundtrip, refusals, backup preservation, list keeping and prune");
            }
            finally
            {
                try { if (Directory.Exists(root)) Directory.Delete(root, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
