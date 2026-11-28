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
            Func<List<ShardMod>, List<string>> wear = delegate(List<ShardMod> mods)
            {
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
                string keysBefore = keysNow();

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
                string said = ImportShard(shardFile, when);
                if (!said.StartsWith("Her shard is in.", StringComparison.Ordinal)) throw new Exception("The shard didn't go in: " + said);
                Mod pip = mods.CompanionOn;
                if (!CompanionPack.On || CompanionPack.Name != "Pipkin" || pip == null || pip.File.Id != "smoke-shard-pip" || !Brain.Persona.StartsWith("You are Pipkin", StringComparison.Ordinal))
                    throw new Exception("The shard's companion isn't worn: " + CompanionPack.Name);
                List<Mod> stack = mods.SkinStack;
                Mod plumMod = mods.All.Find(mod => mod.File.Id == "smoke-shard-plum");
                if (stack.Count != 1 || stack[0].File.Id != "smoke-shard-teal" || plumMod == null || plumMod.On || !wearing(teal) || SkinFolder == null || !SkinFolder.EndsWith("smoke-shard-teal-skin", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("The shard's skin isn't the one on her, or its off skin came on: " + stack.Count + " on, " + SkinFolder);
                if (mods.All.Exists(mod => mod.File.Id == "smoke-shard-old") || File.Exists(Path.Combine(mods.Folder, "smoke-shard-old" + Mods.SkinExtension)) || Directory.Exists(Path.Combine(mods.Folder, "smoke-shard-old-skin")))
                    throw new Exception("Her own skin stayed after the shard swapped her mods.");
                if (!Hands.AlsoHeard("hey pebble are you there")) throw new Exception("The shard's names mod didn't wake her.");
                checks.Add("PASS Shard live: Import shard swaps her mods through the normal import, so the shard's companion is worn, its skin is on and drawn with its other skin left off, its names mod wakes her, and her own skin is taken off");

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
                if (back.Settings.Nickname != selfWas.Nickname || back.Settings.VoicePitch != pitchWas || back.Mods.Count != travellingWas + 1 || !back.Mods.Exists(mod => mod.Id == "smoke-shard-old" && mod.On)
                    || personalityBack != herOwn || notesBack == null || notesBack.IndexOf(fakeKey, StringComparison.Ordinal) >= 0 || notesBack.IndexOf(Shard.LeftOut, StringComparison.Ordinal) < 0)
                    throw new Exception("The backup isn't who she was before the import, or kept her key.");
                string[] kept = { "before-import-2020-01-03-120000" + Shard.Extension, "before-import-2020-01-04-120000" + Shard.Extension, "before-import-2020-01-05-120000" + Shard.Extension,
                    "before-import-2020-01-06-120000" + Shard.Extension, stamp + Shard.Extension };
                List<string> wanted = new List<string>(kept);
                wanted.AddRange(decoys);
                wanted.Sort(StringComparer.OrdinalIgnoreCase);
                if (listed(shardsNow()) != listed(wanted.ToArray()) || !File.Exists(Path.Combine(Path.Combine(shards, "kept"), "before-import-2020-01-01-120000" + Shard.Extension)) || !File.Exists(rootDecoy))
                    throw new Exception("Her shards folder wasn't kept to the newest " + Shard.BackupsKept + " backups with everything else left: " + listed(shardsNow()));
                checks.Add("PASS Shard live: who she was is backed up first, her own skin, personality and settings in it and her key left out of her notes, and only the oldest of her before-import backups are deleted to keep the newest " + Shard.BackupsKept + ", with shards of other names, ones in other folders and the unpacking folder left alone");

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
                if (CompanionPack.On || old == null || !old.On || !wearing(red) || mods.All.Exists(mod => mod.File.Id.StartsWith("smoke-shard-", StringComparison.Ordinal) && mod.File.Id != "smoke-shard-old"))
                    throw new Exception("Importing her backup didn't bring her own skin back and take the shard's mods off.");
                if (VoiceFx.Pitch != pitchWas || Brain.Nickname != nickWas || preferences.Size != sizeWas || File.ReadAllText(Brain.PersonalityPath, Encoding.UTF8) != herOwn || keysNow() != keysBefore)
                    throw new Exception("Importing her backup didn't bring her voice, nickname, size or personality back, or changed her keys.");
                checks.Add("PASS Shard live: importing her backup puts her own skin, voice, nickname, size and personality back with the shard's companion off, and a second import in the same second gets its own backup instead of writing over the first");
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
