using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Runtime.Serialization.Json;
using System.Text;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // Her shard, in a sandbox profile of its own: a round trip from one profile to another, fake keys planted everywhere she
        // keeps keys that must never come out in the file, and shards that are newer, damaged or not shards at all refused with
        // nothing changed. Her own folder and settings aren't touched.
        internal void SmokeShard(List<string> checks, string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            string first = Path.Combine(folder, "first"), second = Path.Combine(folder, "second");
            // Saved keys, and things that only look like keys, as made up as can be.
            string savedPlain = "shardfake-elevenlabs-7Q2vX9mL4pR8tW1z", pastedShape = "sk-ant-api03-SHARDFAKEpastedIntoChat0000000000", nvidia = "nvapi-SHARDFAKEnvidiaKey000000000000000";
            string relay = "shardfake-relay-secret-Hj3kL9", discord = "MTAxshardfakeDiscordTok.GhIjKl.abcdefghijklmnopqrstuvwxyz0123", envKey = "shardfake-env-OPENAI-0099";
            string mcpToken = "shardfake-mcp-bearer-4455", password = "shardfake-mail-password-hunter3", github = "ghp_SHARDFAKEgithubTokenNeverSaved00000";
            string[] planted = { savedPlain, pastedShape, nvidia, relay, discord, envKey, mcpToken, password, github };

            Preferences one = new Preferences();
            one.Nickname = "Sam"; one.VoiceStyle = "Sly"; one.VoicePitch = 2; one.VoiceSpeed = 120; one.VoiceRobot = 40; one.Size = 300; one.MainframeColours = 1;
            one.VoiceId = "AbCdEfGhIj1234567890"; one.Wordiness = 2; one.VoiceLayers = true; one.LayerDelay1 = 60; one.Volume = 90;
            one.VoiceKey = Voice.Protect(savedPlain); one.NvidiaKey = Voice.Protect(nvidia); one.PaidKey = Voice.Protect(pastedShape);
            one.TextKey = Voice.Protect(envKey); one.ServerKey = Voice.Protect(mcpToken); one.AsideKey = Voice.Protect(password);
            one.ServerUrl = "https://voice.example.test/?token=" + mcpToken; one.BrainAddress = "https://brain.example.test/" + relay; one.Tier = 2;
            List<string> sealedKeys = new List<string> { one.VoiceKey, one.NvidiaKey, one.PaidKey, one.TextKey, one.ServerKey, one.AsideKey };
            string[] keys = { savedPlain, nvidia, pastedShape, envKey, mcpToken, password };

            Directory.CreateDirectory(Path.Combine(first, "mods"));
            Directory.CreateDirectory(Path.Combine(first, PersonalSettings.FolderName));
            Directory.CreateDirectory(Path.Combine(first, "discord-companion"));
            Directory.CreateDirectory(Path.Combine(first, "plugins"));
            using (FileStream stream = File.Create(Path.Combine(first, "settings.json"))) new DataContractJsonSerializer(typeof(Preferences)).WriteObject(stream, one);
            File.WriteAllText(Path.Combine(first, "keys.dpapi"), savedPlain + "\n" + nvidia);
            File.WriteAllText(Path.Combine(Path.Combine(first, "discord-companion"), "token.dat"), discord);
            File.WriteAllText(Path.Combine(first, ".env"), "OPENAI_API_KEY=" + envKey);
            File.WriteAllText(Path.Combine(first, "remote.json"), "{\"secret\":\"" + relay + "\"}");
            File.WriteAllText(Path.Combine(Path.Combine(first, "plugins"), "mail.json"), "{\"password\":\"" + password + "\",\"token\":\"" + mcpToken + "\"}");
            File.WriteAllText(Path.Combine(first, "errors.txt"), "a line with " + nvidia);
            File.WriteAllText(Path.Combine(first, "personality.md"), "You are Capri, but sleepier.\n");
            File.WriteAllText(Path.Combine(first, "me.md"), "- they main Sukuna\n- their eleven key is " + savedPlain + "\n");
            File.WriteAllText(Path.Combine(first, "memories.md"), "- 2026-11-28: they pasted " + pastedShape + " by mistake\n- 2026-11-28: they beat the boss\n");
            File.WriteAllText(Path.Combine(Path.Combine(first, PersonalSettings.FolderName), PersonalSettings.SysName), "never watch: bank\n");
            string goodMod = Path.Combine(Path.Combine(first, "mods"), "pal-names.capri-mod"), keyMod = Path.Combine(Path.Combine(first, "mods"), "leaky.capri-mod");
            File.WriteAllText(goodMod, "{\"format\":1,\"id\":\"pal-names\",\"name\":\"Pal names\",\"wake_names\":[\"Pal\"]}");
            File.WriteAllText(keyMod, "{\"format\":1,\"id\":\"leaky\",\"name\":\"Leaky\",\"description\":\"" + nvidia + "\",\"wake_names\":[\"Leaky\"]}");
            ShardPlace from = new ShardPlace { Folder = first, NotesFile = Path.Combine(first, "me.md"), Settings = one, Keys = keys };
            from.Mods.Add(new ShardMod { File = goodMod, Id = "pal-names", On = true });
            from.Mods.Add(new ShardMod { File = keyMod, Id = "leaky", On = true });

            // Export, then look at every byte of the file, every entry unpacked, and every zip inside it.
            string shardFile = Path.Combine(folder, Shard.Named(new DateTime(2026, 11, 29)));
            List<string> skipped = Shard.Export(from, shardFile, "9.9.9");
            List<string> seen = new List<string> { Encoding.UTF8.GetString(File.ReadAllBytes(shardFile)) };
            List<string> names = new List<string>();
            using (ZipArchive zip = ZipFile.OpenRead(shardFile))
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
            foreach (string text in seen)
            {
                foreach (string secret in planted) if (text.IndexOf(secret, StringComparison.OrdinalIgnoreCase) >= 0) throw new Exception("A planted secret got into the shard: " + secret.Substring(0, 14) + "...");
                foreach (string blob in sealedKeys) if (text.IndexOf(blob, StringComparison.Ordinal) >= 0) throw new Exception("An encrypted key from settings.json got into the shard.");
                foreach (string field in new[] { "VoiceKey", "TextKey", "NvidiaKey", "PaidKey", "ServerKey", "AsideKey", "ServerUrl", "BrainAddress", "Remote", "Tier", "password", "token" })
                    if (text.IndexOf("\"" + field + "\"", StringComparison.OrdinalIgnoreCase) >= 0) throw new Exception("The shard has a " + field + " field in it.");
            }
            List<string> allowed = new List<string>(Shard.TextNames) { Shard.ManifestName, Shard.SettingsName, Shard.ModsOnName, "mods/pal-names.capri-mod" };
            foreach (string name in names) if (!allowed.Contains(name)) throw new Exception("The shard has a file that isn't on its list: " + name);
            if (names.Contains("mods/leaky.capri-mod") || skipped.Count != 1 || skipped[0].IndexOf("leaky", StringComparison.Ordinal) < 0) throw new Exception("A mod holding a key went in, or wasn't said: " + string.Join(" / ", skipped.ToArray()));
            checks.Add("PASS Shard keeps keys out: fake ElevenLabs, NVIDIA, paid, voice server, aside and mail keys sealed in settings.json, keys.dpapi, a Discord token, a relay secret, .env, a plug-in's password and errors.txt never reach the file, raw, unpacked or inside a mod; a saved key and a pasted key-shaped line in her notes come out as " + Shard.LeftOut + ", and a mod with a key in it stays behind and is named");

            // Round trip onto a second profile that has its own self and its own keys.
            Preferences two = new Preferences();
            two.Nickname = "Alex"; two.VoicePitch = -3; two.Size = 200; two.Tier = 1; two.ServerUrl = "https://second.example.test/";
            two.VoiceKey = Voice.Protect("second-profile-own-key-000"); two.NvidiaKey = Voice.Protect("nvapi-second-profile-own-0000000000");
            string twoVoiceKey = two.VoiceKey, twoNvidia = two.NvidiaKey;
            Directory.CreateDirectory(Path.Combine(second, "mods"));
            File.WriteAllText(Path.Combine(second, "personality.md"), "You are Capri from the second PC.\n");
            File.WriteAllText(Path.Combine(second, "me.md"), "- they play Minecraft\n");
            File.WriteAllText(Path.Combine(second, "memories.md"), "- 2026-11-01: second PC\n");
            File.WriteAllText(Path.Combine(second, "check-ins.md"), "Drink some water.\n");
            File.WriteAllText(Path.Combine(Path.Combine(second, "mods"), "old-skin.capri-skin"), "pretend skin");
            List<ShardMod> worn = null;
            Func<List<ShardMod>, ICollection<string>, List<string>> wear = delegate(List<ShardMod> mods, ICollection<string> backedUp)
            {
                foreach (string old in Directory.GetFiles(Path.Combine(second, "mods"))) if (!backedUp.Contains(Shard.Full(old))) throw new ShardException(Path.GetFileName(old) + " isn't in the backup.");
                foreach (string old in Directory.GetFiles(Path.Combine(second, "mods"))) File.Delete(old);
                foreach (ShardMod mod in mods) File.Copy(mod.File, Path.Combine(Path.Combine(second, "mods"), Path.GetFileName(mod.File)));
                worn = mods;
                return new List<string>();
            };
            ShardPlace to = new ShardPlace { Folder = second, NotesFile = Path.Combine(second, "me.md"), Settings = two, Keys = new[] { "second-profile-own-key-000" }, WearMods = wear };
            to.Mods.Add(new ShardMod { File = Path.Combine(Path.Combine(second, "mods"), "old-skin.capri-skin"), Id = "old-skin", On = false });
            Shard.Result done = Shard.Import(shardFile, to, "9.9.9", new DateTime(2026, 11, 29, 3, 4, 5));
            Func<string, string> read = delegate(string path) { return File.Exists(path) ? File.ReadAllText(path) : null; };
            if (read(Path.Combine(second, "personality.md")) != "You are Capri, but sleepier.\n") throw new Exception("Her personality didn't come across.");
            if (read(Path.Combine(second, "me.md")) != "- they main Sukuna\n- their eleven key is " + Shard.LeftOut + "\n") throw new Exception("Her notes didn't come across cleaned: " + read(Path.Combine(second, "me.md")));
            if (read(Path.Combine(second, "memories.md")).IndexOf("they beat the boss", StringComparison.Ordinal) < 0 || read(Path.Combine(second, "memories.md")).IndexOf("second PC", StringComparison.Ordinal) >= 0) throw new Exception("Her memories were merged or lost instead of replaced.");
            if (File.Exists(Path.Combine(second, "check-ins.md"))) throw new Exception("Check-in lines the shard didn't have were kept, so the shard was merged.");
            if (read(Path.Combine(Path.Combine(second, PersonalSettings.FolderName), PersonalSettings.SysName)) != "never watch: bank\n") throw new Exception("Her sys.md didn't come across.");
            if (two.Nickname != "Sam" || two.VoiceStyle != "Sly" || two.VoicePitch != 2 || two.VoiceSpeed != 120 || two.VoiceRobot != 40 || two.Size != 300 || two.MainframeColours != 1
                || two.VoiceId != "AbCdEfGhIj1234567890" || two.Wordiness != 2 || !two.VoiceLayers || two.LayerDelay1 != 60 || two.Volume != 90) throw new Exception("Her voice, looks or wording didn't come across.");
            if (two.VoiceKey != twoVoiceKey || two.NvidiaKey != twoNvidia || two.Tier != 1 || two.ServerUrl != "https://second.example.test/" || two.PaidKey != null) throw new Exception("Importing a shard changed the second PC's keys or brain settings.");
            if (worn == null || worn.Count != 1 || worn[0].Id != "pal-names" || !worn[0].On || File.Exists(Path.Combine(Path.Combine(second, "mods"), "old-skin.capri-skin")) || !File.Exists(Path.Combine(Path.Combine(second, "mods"), "pal-names.capri-mod")))
                throw new Exception("Her mods didn't swap for the shard's, on as they were.");
            if (!File.Exists(done.Backup) || Path.GetFileName(done.Backup) != "before-import-2026-11-29-030405" + Shard.Extension || Directory.GetDirectories(Path.Combine(second, Shard.BackupFolder)).Length != 0) throw new Exception("No backup was made first, or her unpacking folder stayed.");
            ShardContents back = Shard.Open(done.Backup, Path.Combine(folder, "look-back"));
            string backPersonality;
            if (!back.Texts.TryGetValue(Shard.PersonalityName, out backPersonality) || backPersonality != "You are Capri from the second PC.\n" || back.Settings.Nickname != "Alex" || back.Mods.Count != 1 || back.Mods[0].Id != "old-skin")
                throw new Exception("The backup isn't who she was before the import.");
            checks.Add("PASS Shard round trip: personality, notes, memories, sys.md, nickname, wording, free voice style, ElevenLabs voice, pitch, speed, robot, layers, volume, size, Mainframe colours and mods on or off carry to a second profile; a part the shard lacks is cleared, not merged; that PC's keys, brain and voice service stay; and who she was is backed up first as a shard");

            BackupKeepsEverything(checks, folder, planted, keys);
            BigBackupOpens(checks, folder);

            // Shards she has to turn down, each leaving the second profile exactly as it was.
            string before = read(Path.Combine(second, "personality.md"));
            int backups = Directory.GetFiles(Path.Combine(second, Shard.BackupFolder)).Length;
            Action<string, string, string> refuses = delegate(string name, string file, string why)
            {
                try { Shard.Import(file, to, "9.9.9", DateTime.Now); }
                catch (ShardException error)
                {
                    if (error.Message.IndexOf(why, StringComparison.Ordinal) < 0) throw new Exception("A " + name + " shard was turned down for the wrong reason: " + error.Message);
                    if (read(Path.Combine(second, "personality.md")) != before || Directory.GetFiles(Path.Combine(second, Shard.BackupFolder)).Length != backups || Directory.GetDirectories(Path.Combine(second, Shard.BackupFolder)).Length != 0)
                        throw new Exception("A " + name + " shard changed her or left files behind.");
                    return;
                }
                throw new Exception("A " + name + " shard went in.");
            };
            Func<string, Action<ZipArchive>, string> made = delegate(string name, Action<ZipArchive> fill)
            {
                string path = Path.Combine(folder, name + Shard.Extension);
                using (FileStream stream = File.Create(path)) using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Create)) fill(zip);
                return path;
            };
            Action<ZipArchive, string, string> put = delegate(ZipArchive zip, string name, string text) { using (StreamWriter writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) writer.Write(text); };
            refuses("newer", made("newer", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, "{\"format\":\"capri-shard\",\"version\":2}"); put(zip, Shard.SettingsName, "{}"); }), "newer Capri");
            refuses("versionless", made("zero", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, "{\"format\":\"capri-shard\",\"version\":0}"); put(zip, Shard.SettingsName, "{}"); }), "version");
            refuses("other format", made("other", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, "{\"format\":\"capri-mod\",\"version\":1}"); put(zip, Shard.SettingsName, "{}"); }), "isn't a Capri shard");
            refuses("manifestless", made("bare", delegate(ZipArchive zip) { put(zip, Shard.SettingsName, "{}"); }), "isn't a Capri shard");
            refuses("settingless", made("nosettings", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, "{\"format\":\"capri-shard\",\"version\":1}"); }), "missing settings.json");
            refuses("broken manifest", made("badjson", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, "{format:"); put(zip, Shard.SettingsName, "{}"); }), "broken");
            refuses("stray file", made("stray", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, "{\"format\":\"capri-shard\",\"version\":1}"); put(zip, Shard.SettingsName, "{}"); put(zip, "keys.dpapi", "x"); }), "doesn't take");
            refuses("escaping", made("escape", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, "{\"format\":\"capri-shard\",\"version\":1}"); put(zip, Shard.SettingsName, "{}"); put(zip, "mods/../../evil.capri-mod", "x"); }), "doesn't take");
            refuses("code mod", made("code", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, "{\"format\":\"capri-shard\",\"version\":1}"); put(zip, Shard.SettingsName, "{}"); put(zip, "mods/run.capri-code", "x"); }), "doesn't take");
            string junk = Path.Combine(folder, "junk" + Shard.Extension);
            File.WriteAllBytes(junk, Encoding.ASCII.GetBytes("this is not a zip at all, just words pretending"));
            refuses("junk", junk, "damaged");
            byte[] whole = File.ReadAllBytes(shardFile);
            string cut = Path.Combine(folder, "cut" + Shard.Extension);
            byte[] half = new byte[whole.Length / 2];
            Array.Copy(whole, half, half.Length);
            File.WriteAllBytes(cut, half);
            refuses("cut short", cut, "damaged");
            checks.Add("PASS Shard refusals: a shard from a newer Capri, one with no or a nonsense version, another format, no shard.json or settings.json, broken JSON, a stray file like keys.dpapi, a path that climbs out, a code mod, junk bytes and a file cut in half are each turned down with a plain reason, before any backup, with nothing of hers changed");

            if (mainframe.ShardShown != "Export shard | Import shard" || SelfKnow.Setting("Mainframe.cs", "Export shard") == null || SelfKnow.Setting("Mainframe.cs", "Import shard") == null)
                throw new Exception("Settings lost its SHARD keys or their help: " + mainframe.ShardShown);
            checks.Add("PASS Shard in Settings: SHARD has Export shard and Import shard, each with her help text");
        }

        // Her backup before an import is everything as it was: words byte for byte with keys and odd bytes left in, and every
        // mod, even ones a shard to share would leave out for a key-shaped readme, a broken zip entry or a name it can't take.
        // A shard with an empty never-watch list can't empty this PC's, a mod the backup doesn't hold stops the import with
        // nothing changed, and importing the backup brings every word and mod back exactly.
        private static void BackupKeepsEverything(List<string> checks, string folder, string[] planted, string[] keys)
        {
            string third = Path.Combine(folder, "third"), thirdMods = Path.Combine(third, "mods");
            string thirdSys = Path.Combine(Path.Combine(third, PersonalSettings.FolderName), PersonalSettings.SysName);
            Directory.CreateDirectory(thirdMods);
            Directory.CreateDirectory(Path.GetDirectoryName(thirdSys));
            Func<string, byte[]> utf8 = delegate(string text) { return new UTF8Encoding(false).GetBytes(text); };
            Func<byte[], byte[], bool> same = delegate(byte[] one, byte[] other)
            {
                if (one == null || other == null || one.Length != other.Length) return false;
                for (int i = 0; i < one.Length; i++) if (one[i] != other[i]) return false;
                return true;
            };
            Func<string, byte[]> bytesOf = delegate(string path) { return File.Exists(path) ? File.ReadAllBytes(path) : null; };
            List<byte> odd = new List<byte>(utf8("- 2026-11-29: an odd byte "));
            odd.Add(0xFF);
            odd.AddRange(utf8(" from an old editor\r\n- they pasted " + planted[1] + "\r\n"));
            List<byte> marked = new List<byte>(Encoding.UTF8.GetPreamble());
            marked.AddRange(utf8("You are Capri on the third PC.\r\nShe hums.\r\n"));
            Dictionary<string, byte[]> wordsWere = new Dictionary<string, byte[]>
            {
                { Path.Combine(third, "personality.md"), marked.ToArray() },
                { Path.Combine(third, "me.md"), utf8("- their key is " + keys[0] + "\n") },
                { Path.Combine(third, "memories.md"), odd.ToArray() },
                { Path.Combine(third, "check-ins.md"), utf8("Drink some water, " + planted[2] + "\n") },
                { thirdSys, utf8("never watch: bank, Discord.exe\ndoomscroll sites: tiktok, twitch\nask about me: 0\n") }
            };
            foreach (KeyValuePair<string, byte[]> words in wordsWere) File.WriteAllBytes(words.Key, words.Value);

            Func<string, Dictionary<string, string>, byte[]> zipped = delegate(string details, Dictionary<string, string> more)
            {
                using (MemoryStream bytes = new MemoryStream())
                {
                    using (ZipArchive zip = new ZipArchive(bytes, ZipArchiveMode.Create, true))
                    {
                        using (Stream entry = zip.CreateEntry("skin.json").Open()) { byte[] text = utf8(details); entry.Write(text, 0, text.Length); }
                        foreach (KeyValuePair<string, string> file in more) using (Stream entry = zip.CreateEntry(file.Key).Open()) { byte[] text = utf8(file.Value); entry.Write(text, 0, text.Length); }
                    }
                    return bytes.ToArray();
                }
            };
            byte[] readme = zipped("{\"format\":1,\"id\":\"readme-key\",\"name\":\"Readme key\"}", new Dictionary<string, string> { { "readme.md", "Made with " + planted[1] + " pasted in by mistake." } });
            byte[] broken = zipped("{\"format\":1,\"id\":\"broken\",\"name\":\"Broken\"}", new Dictionary<string, string>());
            // Its first entry's header is damaged, so reading skin.json out of it fails while the zip itself still opens.
            broken[3] = 0x05;
            Dictionary<string, byte[]> modsWere = new Dictionary<string, byte[]>
            {
                { Path.Combine(thirdMods, "readme-key.capri-skin"), readme },
                { Path.Combine(thirdMods, "broken.capri-skin"), broken },
                { Path.Combine(thirdMods, "Odd_Name.capri-mod"), utf8("{\"format\":1,\"id\":\"Odd_Name\",\"name\":\"Odd\",\"wake_names\":[\"Odd\"]}") },
                { Path.Combine(thirdMods, "twin.capri-mod"), utf8("{\"format\":1,\"id\":\"twin\",\"name\":\"Twin\",\"wake_names\":[\"Twin\"]}") },
                { Path.Combine(thirdMods, "twin.capri-companion"), utf8("a pack that shares the names mod's id") }
            };
            foreach (KeyValuePair<string, byte[]> mod in modsWere) File.WriteAllBytes(mod.Key, mod.Value);
            if (!Shard.ModHoldsKey(readme, keys) || !Shard.ModHoldsKey(broken, keys)) throw new Exception("The readme or broken skin wouldn't be left out of a shard to share, so this check proves nothing.");

            Func<ShardPlace> thirdNow = delegate
            {
                ShardPlace place = new ShardPlace { Folder = third, NotesFile = Path.Combine(third, "me.md"), Settings = new Preferences { Nickname = "Tess" }, Keys = keys };
                foreach (string file in Directory.GetFiles(thirdMods))
                {
                    string id = Path.GetFileNameWithoutExtension(file);
                    place.Mods.Add(new ShardMod { File = file, Id = id, On = id != "broken" });
                }
                place.WearMods = delegate(List<ShardMod> mods, ICollection<string> backedUp)
                {
                    foreach (string old in Directory.GetFiles(thirdMods)) if (!backedUp.Contains(Shard.Full(old))) throw new ShardException(Path.GetFileName(old) + " isn't in the backup.");
                    foreach (string old in Directory.GetFiles(thirdMods)) File.Delete(old);
                    foreach (ShardMod mod in mods) File.Copy(mod.File, Path.Combine(thirdMods, Path.GetFileName(mod.File)));
                    return new List<string>();
                };
                return place;
            };

            // A shard from a PC whose never-watch list is empty, with no mods.
            string giver = Path.Combine(folder, "giver");
            Directory.CreateDirectory(Path.Combine(giver, PersonalSettings.FolderName));
            File.WriteAllText(Path.Combine(giver, "personality.md"), "You are the shard's Capri.\n");
            File.WriteAllText(Path.Combine(Path.Combine(giver, PersonalSettings.FolderName), PersonalSettings.SysName), "never watch: \n");
            string empty = Path.Combine(folder, "empty-list" + Shard.Extension);
            Shard.Export(new ShardPlace { Folder = giver, NotesFile = Path.Combine(giver, "me.md"), Settings = new Preferences { Nickname = "Giver" } }, empty, "9.9.9");

            // A mod the backup doesn't hold stops everything before anything changes.
            ShardPlace missing = thirdNow();
            missing.Mods.RemoveAll(mod => mod.Id == "broken");
            bool stopped = false;
            try { Shard.Import(empty, missing, "9.9.9", new DateTime(2026, 11, 29, 5, 0, 0)); }
            catch (ShardException error) { stopped = error.Message.IndexOf("broken", StringComparison.Ordinal) >= 0; }
            if (!stopped) throw new Exception("A shard went in though her backup didn't hold one of the mods it would take off.");
            foreach (KeyValuePair<string, byte[]> words in wordsWere) if (!same(bytesOf(words.Key), words.Value)) throw new Exception("A refused import still changed " + Path.GetFileName(words.Key) + ".");
            foreach (KeyValuePair<string, byte[]> mod in modsWere) if (!same(bytesOf(mod.Key), mod.Value)) throw new Exception("A refused import still took " + Path.GetFileName(mod.Key) + " off.");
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
                string name = Array.Find(Shard.TextNames, each => Shard.Where(third, each) == words.Key);
                byte[] held;
                if (name == null || !back.Raw.TryGetValue(name, out held) || !same(held, words.Value)) throw new Exception("Her backup didn't keep " + Path.GetFileName(words.Key) + " byte for byte.");
            }
            List<byte[]> heldMods = back.Mods.ConvertAll(mod => File.ReadAllBytes(mod.File));
            foreach (KeyValuePair<string, byte[]> mod in modsWere) if (!heldMods.Exists(held => same(held, mod.Value))) throw new Exception("Her backup left out " + Path.GetFileName(mod.Key) + ".");

            Shard.Import(done.Backup, thirdNow(), "9.9.9", new DateTime(2026, 11, 29, 5, 2, 0));
            foreach (KeyValuePair<string, byte[]> words in wordsWere) if (!same(bytesOf(words.Key), words.Value)) throw new Exception("Going back didn't bring " + Path.GetFileName(words.Key) + " back byte for byte.");
            List<byte[]> modsNow = new List<string>(Directory.GetFiles(thirdMods)).ConvertAll(file => File.ReadAllBytes(file));
            if (modsNow.Count != modsWere.Count) throw new Exception("Going back brought " + modsNow.Count + " mods back, not " + modsWere.Count + ".");
            foreach (KeyValuePair<string, byte[]> mod in modsWere) if (!modsNow.Exists(now => same(now, mod.Value))) throw new Exception("Going back lost " + Path.GetFileName(mod.Key) + ".");
            checks.Add("PASS Shard backup is whole: before an import her words go in byte for byte, keys, a byte-order mark, Windows line endings and an odd byte kept, with a skin whose readme has a key-shaped line, a skin with a broken zip entry, a mod named oddly and two sharing an id; a shard with an empty never-watch list keeps this PC's apps and Doomscroll sites; a mod the backup doesn't hold stops the import with nothing changed; the result says the backup is for this PC only; and importing it brings every word and mod back exactly");
        }

        // Her own backup holds this PC however big it is: a mod past a shard's 100 MB and more files than a shard's 200 go in
        // it, and it opens and goes back in, while a copy of it anywhere else is held to a shard's limits and a mod that's too
        // big is named. A memories.md past 8 MB opens from her backup but not from a shard from anywhere else. Going back keeps
        // what a shard added to her never-watch list, and her help says so, and that her backups are for this PC only.
        private static void BigBackupOpens(List<string> checks, string folder)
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
                // A file of zeros: it packs down to almost nothing, so the backup stays small and quick to make.
                string huge = Path.Combine(fourthMods, "huge.capri-skin");
                using (FileStream stream = File.Create(huge)) stream.SetLength(101L * 1024 * 1024);
                for (int i = 0; i < 210; i++)
                    File.WriteAllText(Path.Combine(fourthMods, "names-" + i + ".capri-mod"), "{\"format\":1,\"id\":\"names-" + i + "\",\"name\":\"Names\",\"wake_names\":[\"N" + i + "\"]}");
                int modsWere = Directory.GetFiles(fourthMods).Length;
                Func<ShardPlace> fourthNow = delegate
                {
                    ShardPlace place = new ShardPlace { Folder = fourth, NotesFile = Path.Combine(fourth, "me.md"), Settings = new Preferences { Nickname = "Quinn" } };
                    foreach (string file in Directory.GetFiles(fourthMods)) place.Mods.Add(new ShardMod { File = file, Id = Path.GetFileNameWithoutExtension(file), On = true });
                    place.WearMods = delegate(List<ShardMod> mods, ICollection<string> backedUp)
                    {
                        foreach (string old in Directory.GetFiles(fourthMods)) if (!backedUp.Contains(Shard.Full(old))) throw new ShardException(Path.GetFileName(old) + " isn't in the backup.");
                        foreach (string old in Directory.GetFiles(fourthMods)) File.Delete(old);
                        foreach (ShardMod mod in mods) File.Copy(mod.File, Path.Combine(fourthMods, Path.GetFileName(mod.File)));
                        return new List<string>();
                    };
                    return place;
                };

                // A shard that never watches Steam, with no mods.
                Directory.CreateDirectory(Path.Combine(adds, PersonalSettings.FolderName));
                File.WriteAllText(Path.Combine(adds, "personality.md"), "You are the Steam-shy Capri.\n");
                File.WriteAllText(Path.Combine(Path.Combine(adds, PersonalSettings.FolderName), PersonalSettings.SysName), "never watch: steam\n");
                Shard.Export(new ShardPlace { Folder = adds, NotesFile = Path.Combine(adds, "me.md"), Settings = new Preferences { Nickname = "Steamless" } }, addsShard, "9.9.9");
                Shard.Result done = Shard.Import(addsShard, fourthNow(), "9.9.9", new DateTime(2026, 11, 29, 7, 0, 0));
                if (Directory.GetFiles(fourthMods).Length != 0 || File.ReadAllText(Path.Combine(fourth, "personality.md")) != "You are the Steam-shy Capri.\n")
                    throw new Exception("A shard didn't go onto a PC with a mod past 100 MB and over 200 files.");

                // The same backup anywhere but her shards folder is only a shard, and a shard can't hold that much.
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
                checks.Add("PASS Shard backup opens however big: a PC with a mod past 100 MB and over 200 mods backs up, takes a shard and goes back from that backup with every mod; a copy of the backup outside her shards folder and a shard with a mod past 100 MB are held to a shard's limits, the mod named; going back keeps the app a shard added to her never-watch list");

                // A memories.md past 8 MB.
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
                checks.Add("PASS Shard text limits: a memories.md past 8 MB is turned down from a shard someone handed over, naming it, and goes back in from one of her own backups");

                string friend = SelfKnow.Matching("can I send the shard in my shards folder to a friend?") ?? "", export = SelfKnow.Matching("does export shard put my keys in?") ?? "";
                string import = SelfKnow.Matching("how do I import a shard?") ?? "";
                if (friend.IndexOf("for this PC only", StringComparison.Ordinal) < 0 || friend.IndexOf("Use Export shard", StringComparison.Ordinal) < 0 || export.IndexOf("Export shard never puts your keys in", StringComparison.Ordinal) < 0
                    || export.IndexOf("for this PC only", StringComparison.Ordinal) < 0 || import.IndexOf(Shard.ListsStay, StringComparison.Ordinal) < 0 || Shard.Ask.IndexOf(Shard.ListsStay, StringComparison.Ordinal) < 0)
                    throw new Exception("Her help doesn't say her backups are for this PC only, or that going back keeps what a shard added to her lists: " + friend + " / " + export + " / " + import);
                checks.Add("PASS Shard help: asked about sending a shard from her shards folder to a friend, she says her backups are full copies for this PC only and to use Export shard; Export shard still keeps keys out; and Import shard's help and question both say going back keeps what a shard added to her never-watch and Doomscroll lists");
            }
            finally
            {
                foreach (string gone in new[] { fourth, adds, outside, Path.Combine(folder, "look-outside"), Path.Combine(folder, "look-lone") }) if (Directory.Exists(gone)) Directory.Delete(gone, true);
                foreach (string gone in new[] { addsShard, wordy }) if (File.Exists(gone)) File.Delete(gone);
            }
        }

        // Whether a picture has been disposed: GDI+ turns down every question about one that has.
        private static bool Let(Bitmap picture)
        {
            try { return picture.Width <= 0; }
            catch (ArgumentException) { return true; }
        }

        // Her shard put on inside the running app, the way Import shard in Settings does it: her real mods swapped through the
        // normal mod import, her settings worn straight away like when she starts, and her shards folder kept to the newest
        // backups. It uses the smoke test's own data folder, then imports the backup to go back and puts the rest back by hand.
        internal void SmokeShardLive(List<string> checks, string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            string source = Path.Combine(folder, "source");
            Directory.CreateDirectory(source);
            Mods mods = ModList;
            string shards = Path.Combine(herFolder, Shard.BackupFolder);
            if (CompanionPack.On) throw new Exception("A companion was on before the live shard check.");
            if (Directory.Exists(shards) && Directory.GetFileSystemEntries(shards).Length != 0) throw new Exception("Her shards folder wasn't empty before the live shard check.");

            // Who she is now, to put back at the end whatever happens.
            ShardPlace here = HerShardPlace();
            Dictionary<string, string> textsWere = new Dictionary<string, string>();
            foreach (string name in Shard.TextNames)
            {
                string path = Shard.PathOf(here, name);
                if (path != null) textsWere[path] = File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
            }
            ShardSettings selfWas = ShardSettings.From(preferences);
            string voiceKeyWas = preferences.VoiceKey;
            Point anchorWas = anchor;
            int sizeWas = preferences.Size, pitchWas = selfWas.VoicePitch, travellingWas = mods.Travelling().Count;
            string nickWas = Brain.Nickname;
            bool wentBack = false;
            string rootDecoy = Path.Combine(herFolder, "before-import-2020-01-01-120000" + Shard.Extension);
            System.Drawing.Size art = ArtSize("Capri.Sprite.idle.png");
            Func<string, Color, string> skin = delegate(string id, Color paint)
            {
                string file = Path.Combine(source, id + Mods.SkinExtension);
                using (ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Create))
                {
                    Put(zip, "skin.json", Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"" + id + "\",\"name\":\"" + id + "\"}"));
                    Put(zip, "idle.png", Mods.SolidPng(art.Width, art.Height, paint.R, paint.G, paint.B));
                }
                return file;
            };
            Func<Color, bool> wearing = delegate(Color paint) { Color shown = idle.Strip.GetPixel(0, 0); return shown.R == paint.R && shown.G == paint.G && shown.B == paint.B; };
            Func<string> keysNow = delegate
            {
                return string.Join("|", new[] { preferences.VoiceKey, preferences.TextKey, preferences.NvidiaKey, preferences.PaidKey, preferences.ServerKey, preferences.AsideKey,
                    preferences.Tier.ToString(), preferences.BrainAddress, preferences.ServerUrl, preferences.ProviderOn.ToString(), preferences.ProviderModel });
            };
            Func<string[]> shardsNow = delegate
            {
                List<string> names = new List<string>();
                if (Directory.Exists(shards)) foreach (string file in Directory.GetFiles(shards)) names.Add(Path.GetFileName(file));
                names.Sort(StringComparer.OrdinalIgnoreCase);
                return names.ToArray();
            };
            Func<string[], string> listed = delegate(string[] names) { return string.Join(", ", names); };
            try
            {
                // Before: a skin of her own on, a key saved, and a personality and notes of hers, one line holding that key.
                string fakeKey = "shardlive-fake-voice-key-7Hq2Lm";
                preferences.VoiceKey = Voice.Protect(fakeKey);
                Color red = Color.FromArgb(230, 30, 40), teal = Color.FromArgb(20, 190, 170), plum = Color.FromArgb(120, 40, 140);
                Mod old = mods.Import(skin("smoke-shard-old", red), null);
                if (old == null || !old.On || !wearing(red)) throw new Exception("Her own skin didn't go on before the shard.");
                string herOwn = "You are Capri, as she was before the shard.\n";
                File.WriteAllText(Brain.PersonalityPath, herOwn, new UTF8Encoding(false));
                File.WriteAllText(here.NotesFile, "- they like the sea\n- their key is " + fakeKey + "\n", new UTF8Encoding(false));
                File.WriteAllText(Shard.PathOf(here, Shard.MemoriesName), "- 2026-11-29: they pasted " + fakeKey + " into chat\r\n", new UTF8Encoding(false));
                // This PC never watches two apps, and the shard's never-watch list is empty.
                string sysPath = Shard.PathOf(here, Shard.SystemName);
                Directory.CreateDirectory(Path.GetDirectoryName(sysPath));
                File.WriteAllText(sysPath, PersonalSettings.Stock().Replace(PersonalSettings.NeverWatchKey + ": \n", PersonalSettings.NeverWatchKey + ": smoke-shard-bank, smoke-shard-vault\n"), new UTF8Encoding(false));
                string keysBefore = keysNow();

                // Mods a shard to share would leave out, which her backup still has to hold: a names mod whose readme line is
                // shaped like a key, a skin whose kept zip was damaged after it went in, and a colour set too big for her own
                // import to take back, which stays on.
                string keyedFile = Path.Combine(source, "smoke-shard-keyed" + Mods.Extension);
                File.WriteAllText(keyedFile, "{\"format\":1,\"id\":\"smoke-shard-keyed\",\"name\":\"Keyed\",\"description\":\"Readme: nvapi-SHARDLIVEfakeReadmeKey000000\",\"wake_names\":[\"Keyed\"]}");
                Mod keyed = mods.Import(keyedFile, null);
                byte[] keyedWas = File.ReadAllBytes(keyed.Path);
                Mod broken = mods.Import(skin("smoke-shard-broken", Color.FromArgb(10, 60, 200)), null);
                mods.Set(broken, false, null);
                byte[] brokenWas = File.ReadAllBytes(broken.Path);
                brokenWas[3] = 0x05;
                File.WriteAllBytes(broken.Path, brokenWas);
                File.WriteAllText(Path.Combine(mods.Folder, "smoke-shard-big" + Mods.Extension), "{\"format\":1,\"id\":\"smoke-shard-big\",\"name\":\"Big colours\",\"colors\":{\"edges\":\"#123456\"}" + new string(' ', 70 * 1024) + "}");
                mods.Load();
                Func<string, Mod> find = delegate(string id) { return mods.All.Find(mod => mod.File.Id == id); };
                // Her big colour set tints her, so from here her skin is told by what's on top rather than by its pixels.
                Func<string, bool> topSkin = delegate(string id) { List<Mod> worn = mods.SkinStack; return worn.Count > 0 && worn[0].File.Id == id; };
                if (keyed == null || find("smoke-shard-broken") == null || find("smoke-shard-broken").On || find("smoke-shard-big") == null || !find("smoke-shard-big").On || !find("smoke-shard-old").On || !topSkin("smoke-shard-old"))
                    throw new Exception("Her keyed mod, damaged skin or big colour set didn't go in the way the check needs: keyed " + (keyed != null) + ", broken " + (find("smoke-shard-broken") == null ? "missing" : find("smoke-shard-broken").On ? "on" : "off")
                        + ", big " + (find("smoke-shard-big") == null ? "missing" : find("smoke-shard-big").On ? "on" : "off") + ", old " + (find("smoke-shard-old") != null && find("smoke-shard-old").On) + ", on top " + topSkin("smoke-shard-old") + "; " + string.Join(" / ", mods.Problems.ToArray()));
                if (!Shard.ModHoldsKey(keyedWas, new string[0]) || !Shard.ModHoldsKey(brokenWas, new string[0])) throw new Exception("A shard to share would have taken the keyed mod or the damaged skin, so this check proves nothing.");
                Dictionary<string, byte[]> wordsWere = new Dictionary<string, byte[]>();
                foreach (string name in Shard.TextNames)
                {
                    string path = Shard.PathOf(here, name);
                    if (path != null && File.Exists(path)) wordsWere[path] = File.ReadAllBytes(path);
                }
                Func<byte[], byte[], bool> same = delegate(byte[] one, byte[] other)
                {
                    if (one == null || other == null || one.Length != other.Length) return false;
                    for (int i = 0; i < one.Length; i++) if (one[i] != other[i]) return false;
                    return true;
                };

                // Taking off a mod her backup doesn't hold is refused before anything comes off.
                int travellingNow = mods.Travelling().Count;
                bool refused = false;
                try { mods.Wear(new List<ShardMod>(), new HashSet<string>()); }
                catch (ShardException) { refused = true; }
                if (!refused || mods.Travelling().Count != travellingNow || !find("smoke-shard-old").On) throw new Exception("Her mods came off though the backup didn't hold them.");

                // The shard: someone else's Capri with a companion, a skin on and one off, a names mod, and their voice and looks.
                Preferences theirs = new Preferences();
                selfWas.Onto(theirs);
                int pitch = pitchWas == 3 ? 4 : 3, size = sizeWas == 300 ? 320 : 300;
                theirs.Nickname = "Juno"; theirs.VoiceStyle = "Sly"; theirs.VoicePitch = pitch; theirs.VoiceSpeed = 115; theirs.VoiceRobot = 25; theirs.Volume = 80; theirs.Size = size;
                File.WriteAllText(Path.Combine(source, "personality.md"), "You are Capri, but from the shard.\n");
                File.WriteAllText(Path.Combine(source, "me.md"), "- they play chess\n");
                File.WriteAllText(Path.Combine(source, "memories.md"), "- 2026-11-29: they moved PCs\n");
                string names = Path.Combine(source, "smoke-shard-names" + Mods.Extension);
                File.WriteAllText(names, "{\"format\":1,\"id\":\"smoke-shard-names\",\"name\":\"Shard names\",\"wake_names\":[\"Pebble\"]}");
                ShardPlace from = new ShardPlace { Folder = source, NotesFile = Path.Combine(source, "me.md"), Settings = theirs };
                from.Mods.Add(new ShardMod { File = Mods.FacePack(source, "smoke-shard-pip", "Pipkin", "", Color.Empty), Id = "smoke-shard-pip", On = true });
                from.Mods.Add(new ShardMod { File = skin("smoke-shard-teal", teal), Id = "smoke-shard-teal", On = true });
                from.Mods.Add(new ShardMod { File = skin("smoke-shard-plum", plum), Id = "smoke-shard-plum", On = false });
                from.Mods.Add(new ShardMod { File = names, Id = "smoke-shard-names", On = true });
                // A colour set the shard has off, which her import would otherwise use to turn hers off.
                string tint = Path.Combine(source, "smoke-shard-tint" + Mods.Extension);
                File.WriteAllText(tint, "{\"format\":1,\"id\":\"smoke-shard-tint\",\"name\":\"Tint\",\"colors\":{\"edges\":\"#654321\"}}");
                from.Mods.Add(new ShardMod { File = tint, Id = "smoke-shard-tint", On = false });
                // Two of the shard's that would land on her damaged skin, which stays: one by its own id, and one under another
                // name with that id inside. Both are the skin before it was damaged, so neither is the same file as hers.
                string undamaged = Path.Combine(source, "smoke-shard-broken" + Mods.SkinExtension), alias = Path.Combine(source, "smoke-shard-alias" + Mods.SkinExtension);
                File.Copy(undamaged, alias);
                from.Mods.Add(new ShardMod { File = undamaged, Id = "smoke-shard-broken", On = true });
                from.Mods.Add(new ShardMod { File = alias, Id = "smoke-shard-alias", On = true });
                Directory.CreateDirectory(Path.Combine(source, PersonalSettings.FolderName));
                File.WriteAllText(Path.Combine(Path.Combine(source, PersonalSettings.FolderName), PersonalSettings.SysName), PersonalSettings.Stock());
                string shardFile = Path.Combine(folder, Shard.Named(new DateTime(2026, 11, 29)));
                List<string> skipped = Shard.Export(from, shardFile, "9.9.9");
                if (skipped.Count != 0) throw new Exception("The test shard left things out: " + string.Join(" ", skipped.ToArray()));
                // Hand-edited to try to bring keys and a brain along. Fields the shard doesn't know are read past.
                using (ZipArchive zip = ZipFile.Open(shardFile, ZipArchiveMode.Update))
                {
                    ZipArchiveEntry entry = zip.GetEntry(Shard.SettingsName);
                    string json;
                    using (StreamReader reading = new StreamReader(entry.Open(), Encoding.UTF8)) json = reading.ReadToEnd();
                    entry.Delete();
                    json = json.Substring(0, json.LastIndexOf('}')) + ",\"VoiceKey\":\"" + Voice.Protect("shardlive-planted-key-0000") + "\",\"voice_key\":\"shardlive-planted-key-0000\",\"Tier\":2,\"tier\":2"
                        + ",\"BrainAddress\":\"https://brain.example.test/shard\",\"brain_address\":\"https://brain.example.test/shard\",\"ServerUrl\":\"https://voice.example.test/shard\",\"ProviderOn\":true}";
                    Put(zip, Shard.SettingsName, Encoding.UTF8.GetBytes(json));
                }

                // Six old backups of hers, and shards that only look like them, which must all stay.
                Directory.CreateDirectory(Path.Combine(shards, "kept"));
                for (int day = 1; day <= 6; day++) File.WriteAllText(Path.Combine(shards, "before-import-2020-01-0" + day + "-120000" + Shard.Extension), "an old backup");
                string[] decoys = { "before-import-notes" + Shard.Extension, "my-own-copy" + Shard.Extension, "before-import-2020-01-01-120000" + Shard.Extension + ".txt" };
                foreach (string decoy in decoys) File.WriteAllText(Path.Combine(shards, decoy), "theirs");
                File.WriteAllText(Path.Combine(Path.Combine(shards, "kept"), "before-import-2020-01-01-120000" + Shard.Extension), "theirs");
                File.WriteAllText(rootDecoy, "theirs");

                DateTime when = new DateTime(2026, 11, 29, 3, 4, 5);
                string stamp = "before-import-2026-11-29-030405";
                Bitmap faceWas = Takeover.Face;
                string said = ImportShard(shardFile, when);
                if (!said.StartsWith("Her shard is in.", StringComparison.Ordinal)) throw new Exception("The shard didn't go in: " + said);
                Mod pip = mods.CompanionOn;
                if (!CompanionPack.On || CompanionPack.Name != "Pipkin" || pip == null || pip.File.Id != "smoke-shard-pip" || !Brain.Persona.StartsWith("You are Pipkin", StringComparison.Ordinal))
                    throw new Exception("The shard's companion isn't worn: " + CompanionPack.Name);
                List<Mod> stack = mods.SkinStack;
                Mod plumMod = mods.All.Find(mod => mod.File.Id == "smoke-shard-plum");
                if (stack.Count != 1 || stack[0].File.Id != "smoke-shard-teal" || plumMod == null || plumMod.On || SkinFolder == null || !SkinFolder.EndsWith("smoke-shard-teal-skin", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("The shard's skin isn't the one on her, or its off skin came on: " + stack.Count + " on, " + SkinFolder);
                if (mods.All.Exists(mod => mod.File.Id == "smoke-shard-old") || File.Exists(Path.Combine(mods.Folder, "smoke-shard-old" + Mods.SkinExtension)) || Directory.Exists(Path.Combine(mods.Folder, "smoke-shard-old-skin")))
                    throw new Exception("Her own skin stayed after the shard swapped her mods.");
                if (!Hands.AlsoHeard("hey pebble are you there")) throw new Exception("The shard's names mod didn't wake her.");
                checks.Add("PASS Shard live: Import shard swaps her mods through the normal import, so the shard's companion is worn, its skin is on and drawn with its other skin left off, its names mod wakes her, and her own skin is taken off");

                string never;
                PersonalSettings.Parse(File.ReadAllText(sysPath)).TryGetValue(PersonalSettings.NeverWatchKey, out never);
                if (never == null || never.IndexOf("smoke-shard-bank", StringComparison.Ordinal) < 0 || never.IndexOf("smoke-shard-vault", StringComparison.Ordinal) < 0)
                    throw new Exception("A shard with an empty never-watch list emptied this PC's: " + never);
                if (find("smoke-shard-keyed") != null || find("smoke-shard-broken") == null || find("smoke-shard-broken").On || !same(File.ReadAllBytes(find("smoke-shard-broken").Path), brokenWas)
                    || said.IndexOf("stayed on this PC", StringComparison.Ordinal) < 0)
                    throw new Exception("Her keyed mod wasn't swapped out, or her damaged skin was taken off though it couldn't come back: " + said);
                if (said.IndexOf("The shard's smoke-shard-broken didn't go in", StringComparison.Ordinal) < 0 || said.IndexOf("The shard's smoke-shard-alias didn't go in", StringComparison.Ordinal) < 0)
                    throw new Exception("A shard skin with the id of her damaged skin went in over it, or wasn't named: " + said);
                if (find("smoke-shard-big") == null || !find("smoke-shard-big").On || find("smoke-shard-tint") == null || find("smoke-shard-tint").On)
                    throw new Exception("The shard's colour set, off in the shard, turned her own colour set off or came on itself.");
                if (faceWas != null && !Let(faceWas)) throw new Exception("Her old takeover face wasn't let go when the shard's companion went on.");
                if (Takeover.Face != null && Let(Takeover.Face)) throw new Exception("Her new takeover face was let go while it's still worn.");
                if (said.IndexOf(Shard.BackupIsLocal, StringComparison.Ordinal) < 0) throw new Exception("Her result doesn't say the backup is for this PC only: " + said);
                checks.Add("PASS Shard live: a shard with an empty never-watch list keeps this PC's apps, a colour set the shard has off leaves hers on, a skin whose kept zip is damaged stays rather than being taken off for good and the shard's skins with its id, by name or inside, are named and kept off it, her old takeover face is let go once the new one is worn, and she says the backup is for this PC only");

                if (VoiceFx.Pitch != pitch || VoiceFx.Speed != 115 || VoiceFx.Robot != 25 || Voice.Loudness != 80 || kokoro.Style.Name != LocalVoice.Find("Sly").Name)
                    throw new Exception("The shard's voice isn't what she speaks with: pitch " + VoiceFx.Pitch + ", speed " + VoiceFx.Speed + ", robot " + VoiceFx.Robot + ", volume " + Voice.Loudness + ", " + kokoro.Style.Name);
                if (Brain.Nickname != "Juno" || preferences.Size != size || Size != CanvasSize(size)) throw new Exception("The shard's nickname or size didn't take: " + Brain.Nickname + ", " + preferences.Size + ", " + Size);
                if (File.ReadAllText(Brain.PersonalityPath, Encoding.UTF8) != "You are Capri, but from the shard.\n" || File.ReadAllText(here.NotesFile, Encoding.UTF8) != "- they play chess\n")
                    throw new Exception("The shard's personality or notes didn't come in.");
                if (keysNow() != keysBefore || Voice.Unprotect(preferences.VoiceKey) != fakeKey) throw new Exception("Importing a shard changed her keys or brain settings, even ones the shard was edited to carry.");
                checks.Add("PASS Shard live: its free voice style, pitch, speed, robot and volume are what she speaks with straight away, its nickname, personality, notes and size take, and her keys, brain and voice service stay exactly as they were even with a shard edited to carry others");

                string backup = Path.Combine(shards, stamp + Shard.Extension);
                if (!File.Exists(backup)) throw new Exception("No backup was made in her shards folder: " + listed(shardsNow()));
                string look = Path.Combine(folder, "look-back");
                ShardContents back = Shard.Open(backup, look);
                string notesBack, personalityBack;
                back.Texts.TryGetValue(Shard.NotesName, out notesBack);
                back.Texts.TryGetValue(Shard.PersonalityName, out personalityBack);
                if (back.Settings.Nickname != selfWas.Nickname || back.Settings.VoicePitch != pitchWas || back.Mods.Count != travellingWas + 4 || !back.Mods.Exists(mod => mod.Id == "smoke-shard-old" && mod.On)
                    || personalityBack != herOwn || notesBack == null || notesBack.IndexOf(fakeKey, StringComparison.Ordinal) < 0 || notesBack.IndexOf(Shard.LeftOut, StringComparison.Ordinal) >= 0)
                    throw new Exception("The backup isn't who she was before the import, or cleaned her notes.");
                foreach (KeyValuePair<string, byte[]> words in wordsWere)
                {
                    string name = Array.Find(Shard.TextNames, each => Shard.PathOf(here, each) == words.Key);
                    byte[] held;
                    if (name == null || !back.Raw.TryGetValue(name, out held) || !same(held, words.Value)) throw new Exception("Her backup didn't keep " + Path.GetFileName(words.Key) + " byte for byte.");
                }
                if (!back.Mods.Exists(mod => same(File.ReadAllBytes(mod.File), keyedWas)) || !back.Mods.Exists(mod => same(File.ReadAllBytes(mod.File), brokenWas)))
                    throw new Exception("Her backup left out the keyed mod or the damaged skin.");
                string[] kept = { "before-import-2020-01-03-120000" + Shard.Extension, "before-import-2020-01-04-120000" + Shard.Extension, "before-import-2020-01-05-120000" + Shard.Extension,
                    "before-import-2020-01-06-120000" + Shard.Extension, stamp + Shard.Extension };
                List<string> wanted = new List<string>(kept);
                wanted.AddRange(decoys);
                wanted.Sort(StringComparer.OrdinalIgnoreCase);
                if (listed(shardsNow()) != listed(wanted.ToArray()) || !File.Exists(Path.Combine(Path.Combine(shards, "kept"), "before-import-2020-01-01-120000" + Shard.Extension)) || !File.Exists(rootDecoy))
                    throw new Exception("Her shards folder wasn't kept to the newest " + Shard.BackupsKept + " backups with everything else left: " + listed(shardsNow()));
                checks.Add("PASS Shard live: who she was is backed up first, her own skin, personality, settings, a keyed mod and a damaged skin in it and her words byte for byte, keys and all, and only the oldest of her before-import backups are deleted to keep the newest " + Shard.BackupsKept + ", with shards of other names, ones in other folders and the unpacking folder left alone");

                // Going back, in the same second: the backup goes in like any shard and gets a backup of its own beside the first.
                said = ImportShard(backup, when);
                if (!said.StartsWith("Her shard is in.", StringComparison.Ordinal)) throw new Exception("Her backup didn't go back in: " + said);
                wentBack = true;
                string second = stamp + "-2" + Shard.Extension;
                if (!File.Exists(Path.Combine(shards, second))) throw new Exception("A second import in the same second didn't get a backup of its own: " + listed(shardsNow()));
                if (Directory.Exists(look)) Directory.Delete(look, true);
                if (Shard.Open(backup, look).Settings.Nickname != selfWas.Nickname) throw new Exception("A second import in the same second wrote over the first backup.");
                wanted = new List<string>(decoys) { "before-import-2020-01-04-120000" + Shard.Extension, "before-import-2020-01-05-120000" + Shard.Extension, "before-import-2020-01-06-120000" + Shard.Extension, stamp + Shard.Extension, second };
                wanted.Sort(StringComparer.OrdinalIgnoreCase);
                if (listed(shardsNow()) != listed(wanted.ToArray())) throw new Exception("Her shards folder wasn't kept to the newest " + Shard.BackupsKept + " after going back: " + listed(shardsNow()));
                old = mods.All.Find(mod => mod.File.Id == "smoke-shard-old");
                string[] hers = { "smoke-shard-old", "smoke-shard-keyed", "smoke-shard-broken", "smoke-shard-big" };
                if (CompanionPack.On || old == null || !old.On || !topSkin("smoke-shard-old") || mods.All.Exists(mod => mod.File.Id.StartsWith("smoke-shard-", StringComparison.Ordinal) && Array.IndexOf(hers, mod.File.Id) < 0))
                    throw new Exception("Importing her backup didn't bring her own skin back and take the shard's mods off.");
                if (find("smoke-shard-keyed") == null || !find("smoke-shard-keyed").On || !same(File.ReadAllBytes(find("smoke-shard-keyed").Path), keyedWas) || find("smoke-shard-broken") == null
                    || !same(File.ReadAllBytes(find("smoke-shard-broken").Path), brokenWas) || find("smoke-shard-big") == null || !find("smoke-shard-big").On || said.IndexOf("didn't go in", StringComparison.Ordinal) >= 0)
                    throw new Exception("Going back didn't bring her keyed mod back as it was, or lost her damaged skin or big colour set: " + said);
                foreach (KeyValuePair<string, byte[]> words in wordsWere) if (!same(File.Exists(words.Key) ? File.ReadAllBytes(words.Key) : null, words.Value)) throw new Exception("Going back didn't bring " + Path.GetFileName(words.Key) + " back byte for byte.");
                if (VoiceFx.Pitch != pitchWas || Brain.Nickname != nickWas || preferences.Size != sizeWas || File.ReadAllText(Brain.PersonalityPath, Encoding.UTF8) != herOwn || keysNow() != keysBefore)
                    throw new Exception("Importing her backup didn't bring her voice, nickname, size or personality back, or changed her keys.");
                checks.Add("PASS Shard live: importing her backup puts her own skin, voice, nickname, size and personality back with the shard's companion off, her keyed mod back as it was, her damaged skin and big colour set where they were, and every word of hers byte for byte, never-watch list included; and a second import in the same second gets its own backup instead of writing over the first");
            }
            finally
            {
                foreach (Mod mod in mods.All.FindAll(mod => mod.File.Id.StartsWith("smoke-shard-", StringComparison.Ordinal))) mods.Remove(mod);
                preferences.VoiceKey = voiceKeyWas;
                if (!wentBack)
                {
                    selfWas.Onto(preferences);
                    WearShardSettings();
                }
                foreach (KeyValuePair<string, string> text in textsWere)
                {
                    if (text.Value == null) { if (File.Exists(text.Key)) File.Delete(text.Key); }
                    else File.WriteAllText(text.Key, text.Value, new UTF8Encoding(false));
                }
                if (Directory.Exists(shards)) Directory.Delete(shards, true);
                if (File.Exists(rootDecoy)) File.Delete(rootDecoy);
                if (anchor != anchorWas) { anchor = anchorWas; Location = anchorWas; }
                SavePreferences();
            }
        }
    }
}
