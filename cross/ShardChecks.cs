using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.Serialization.Json;
using System.Text;

namespace CapriDesktop
{
    // Her shard on Mac and Linux, in sandbox profiles of their own: fake keys planted in every file she keeps keys in here must
    // never come out in the file, a round trip from one profile to another, a shard written the way Windows writes it going in
    // and back out with what Windows had, and shards that are newer, damaged or not shards at all turned down with nothing
    // changed. Run needs no window, so it works anywhere Capri.dll loads; Live drives SHARD in her Mainframe.
    internal static class ShardChecks
    {
        private static string Read(string path) { return File.Exists(path) ? File.ReadAllText(path) : null; }

        private static byte[] Json<T>(T value)
        {
            using (MemoryStream body = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(body, value);
                return body.ToArray();
            }
        }

        private static T FromJson<T>(string text)
        {
            using (MemoryStream body = new MemoryStream(Encoding.UTF8.GetBytes(text))) return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(body);
        }

        // Every byte of a shard, every entry unpacked as UTF-8 and UTF-16, and each entry's name.
        private static List<string> Everything(string file, List<string> names)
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

        // Swaps a sandbox profile's mods for the shard's the way her own mod list does: a mod her backup doesn't hold stops it.
        private static Func<List<ShardMod>, ICollection<string>, List<string>> Wearing(string home, Action<List<ShardMod>> worn)
        {
            return delegate(List<ShardMod> mods, ICollection<string> backedUp)
            {
                string folder = Path.Combine(home, "mods");
                Directory.CreateDirectory(folder);
                foreach (string old in Directory.GetFiles(folder)) if (!backedUp.Contains(Shard.Full(old))) throw new ShardException(Path.GetFileName(old) + " isn't in the backup.");
                foreach (string old in Directory.GetFiles(folder)) File.Delete(old);
                foreach (ShardMod mod in mods) File.Copy(mod.File, Path.Combine(folder, Path.GetFileName(mod.File)));
                worn(mods);
                return new List<string>();
            };
        }

        internal static void Run(List<string> checks, string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            string first = Path.Combine(folder, "first"), second = Path.Combine(folder, "second");
            // Her keys as Mac and Linux keep them, each in a file of its own, and things that only look like keys, all made up.
            string voiceKey = "shardfake-elevenlabs-7Q2vX9mL4pR8tW1z", brainKey = "sk-ant-api03-SHARDFAKEcrossBrainKey0000000000", freeKey = "nvapi-SHARDFAKEfreeBrainKey00000000000";
            string paidKey = "shardfake-paid-openrouter-55667788", serverKey = "shardfake-server-bearer-77889900", customKey = "shardfake-custom-endpoint-99001122";
            string fishKey = "shardfake-fish-audio-11223344", openAiKey = "sk-proj-SHARDFAKEopenAiVoice0000000000", pasted = "ghp_SHARDFAKEpastedIntoChat000000000000";
            string relay = "shardfake-relay-secret-Hj3kL9", mail = "shardfake-mail-password-hunter3", owner = "shardfake-native-owner-4455";
            string[] planted = { voiceKey, brainKey, freeKey, paidKey, serverKey, customKey, fishKey, openAiKey, pasted, relay, mail, owner };
            string custom = Guid.NewGuid().ToString("N");

            Directory.CreateDirectory(Path.Combine(first, "mods"));
            Directory.CreateDirectory(Path.Combine(first, PersonalSettings.FolderName));
            Directory.CreateDirectory(Path.Combine(first, "plugins"));
            Directory.CreateDirectory(Path.Combine(first, "accounts-native"));
            File.WriteAllText(Path.Combine(first, "voice-key"), voiceKey);
            File.WriteAllText(Path.Combine(first, "brain-key"), brainKey);
            File.WriteAllText(Path.Combine(first, "brain-free-key"), freeKey);
            File.WriteAllText(Path.Combine(first, "brain-paid-key"), paidKey);
            File.WriteAllText(Path.Combine(first, "brain-server"), "https://brain.example.test/v1\n" + serverKey + "\n");
            File.WriteAllText(Path.Combine(first, "brain-custom-home-" + custom + "-key"), customKey);
            File.WriteAllText(Path.Combine(first, "voice-fish-key"), fishKey);
            File.WriteAllText(Path.Combine(first, "voice-openai-key"), openAiKey);
            File.WriteAllText(Path.Combine(first, "remote-state"), "{\"v\":1,\"host\":\"wss://relay.example.test\",\"state\":{\"secret\":\"" + relay + "\"}}");
            File.WriteAllText(Path.Combine(Path.Combine(first, "accounts-native"), "native-owner-v1"), owner);
            File.WriteAllText(Path.Combine(Path.Combine(first, "plugins"), "mail.json"), "{\"password\":\"" + mail + "\",\"token\":\"" + serverKey + "\"}");
            File.WriteAllText(Path.Combine(first, "errors.txt"), "a line with " + brainKey);

            Settings one = new Settings
            {
                Nickname = "Sam", Pitch = 2, Pace = 120, Robot = 40, Glitch = 10, Size = 300, MainframeColours = 1, VoiceId = "AbCdEfGhIj1234567890", Replies = 2,
                Layers = true, LayerDelay1 = 60, Volume = 90, ReplyLanguage = "German", CloudModel = "claude-haiku-5-5", BrainServer = "https://brain.example.test/" + relay,
                ServerModel = "server-model", VoiceProvider = "fish", FishVoiceId = "fish-voice-id", Permissions = "1111100000", RemoteOn = true, RemoteHost = "wss://relay.example.test",
                ProviderEndpoints = new[] { new ProviderEndpoint { Id = "home", Name = "Home", Address = "https://home.example.test/?token=" + serverKey, Credential = custom } }
            };
            using (FileStream stream = File.Create(Path.Combine(first, "cross.json"))) new DataContractJsonSerializer(typeof(Settings)).WriteObject(stream, one);
            File.WriteAllText(Path.Combine(first, "personality.md"), "You are Capri, but sleepier.\n");
            File.WriteAllText(Path.Combine(first, "me.md"), "- they main Sukuna\n- their eleven key is " + voiceKey + "\n");
            File.WriteAllText(Path.Combine(first, "memories.md"), "- 2026-11-28: they pasted " + pasted + " by mistake\n- 2026-11-28: they beat the boss\n");
            File.WriteAllText(Path.Combine(Path.Combine(first, PersonalSettings.FolderName), PersonalSettings.SysName), "never watch: bank\n");
            string goodMod = Path.Combine(Path.Combine(first, "mods"), "pal-names.capri-mod"), keyMod = Path.Combine(Path.Combine(first, "mods"), "leaky.capri-mod");
            File.WriteAllText(goodMod, "{\"format\":1,\"id\":\"pal-names\",\"name\":\"Pal names\",\"wake_names\":[\"Pal\"]}");
            File.WriteAllText(keyMod, "{\"format\":1,\"id\":\"leaky\",\"name\":\"Leaky\",\"description\":\"" + freeKey + "\",\"wake_names\":[\"Leaky\"]}");

            // Her key check reads every key file, so it knows the keys she keeps but hasn't loaded.
            List<string> found = Pet.KeysIn(first);
            foreach (string key in new[] { voiceKey, brainKey, freeKey, paidKey, serverKey, customKey, fishKey, openAiKey })
                if (!found.Contains(key)) throw new Exception("Her shard's key check missed a key file: " + key.Substring(0, 14) + "...");
            ShardPlace from = new ShardPlace { Folder = first, NotesFile = Path.Combine(first, "me.md"), Settings = one, Keys = found.ToArray() };
            from.Mods.Add(new ShardMod { File = goodMod, Id = "pal-names", On = true });
            from.Mods.Add(new ShardMod { File = keyMod, Id = "leaky", On = true });

            string shardFile = Path.Combine(folder, Shard.Named(new DateTime(2026, 11, 29)));
            List<string> skipped = Shard.Export(from, shardFile, "9.9.9");
            List<string> names = new List<string>();
            foreach (string text in Everything(shardFile, names))
            {
                foreach (string secret in planted) if (text.IndexOf(secret, StringComparison.OrdinalIgnoreCase) >= 0) throw new Exception("A planted secret got into the shard: " + secret.Substring(0, 14) + "...");
                foreach (string field in new[] { "CloudModel", "BrainServer", "ServerModel", "VoiceProvider", "FishVoiceId", "Permissions", "RemoteOn", "RemoteHost", "ProviderEndpoints", "Credential", "ShardKept", "password", "token", "secret" })
                    if (text.IndexOf("\"" + field + "\"", StringComparison.OrdinalIgnoreCase) >= 0) throw new Exception("The shard has a " + field + " field in it.");
            }
            List<string> allowed = new List<string>(Shard.TextNames) { Shard.ManifestName, Shard.SettingsName, Shard.ModsOnName, "mods/pal-names.capri-mod" };
            foreach (string name in names)
                if (!allowed.Contains(name) || name.IndexOf('\\') >= 0) throw new Exception("The shard has a file that isn't on its list, or a Windows-style path: " + name);
            if (names.Contains("mods/leaky.capri-mod") || skipped.Count != 1 || skipped[0].IndexOf("leaky", StringComparison.Ordinal) < 0) throw new Exception("A mod holding a key went in, or wasn't said: " + string.Join(" / ", skipped.ToArray()));
            checks.Add("PASS Shard keeps keys out on Mac and Linux: fake keys in voice-key, brain-key, brain-free-key, brain-paid-key, brain-server, a custom provider's key file, voice-fish-key and voice-openai-key, a Remote relay secret, her native account owner, a plug-in's password, errors.txt and her brain, provider and Remote settings in cross.json never reach the file, raw, unpacked or inside a mod; a saved key and a pasted key-shaped line in her notes come out as " + Shard.LeftOut + ", a mod with a key in it stays behind and is named, and every path in the zip has forward slashes");

            // Round trip onto a second profile with its own self and its own keys.
            Settings two = new Settings { Nickname = "Alex", Pitch = -3, Size = 200, CloudModel = "second-model", BrainServer = "https://second.example.test/", VoiceProvider = "openai", Permissions = "1110000000" };
            Directory.CreateDirectory(Path.Combine(second, "mods"));
            File.WriteAllText(Path.Combine(second, "voice-key"), "second-profile-own-key-000");
            File.WriteAllText(Path.Combine(second, "personality.md"), "You are Capri from the second PC.\n");
            File.WriteAllText(Path.Combine(second, "me.md"), "- they play Minecraft\n");
            File.WriteAllText(Path.Combine(second, "memories.md"), "- 2026-11-01: second PC\n");
            File.WriteAllText(Path.Combine(second, "check-ins.md"), "Drink some water.\n");
            File.WriteAllText(Path.Combine(Path.Combine(second, "mods"), "old-skin.capri-skin"), "pretend skin");
            List<ShardMod> worn = null;
            ShardPlace to = new ShardPlace { Folder = second, NotesFile = Path.Combine(second, "me.md"), Settings = two, Keys = Pet.KeysIn(second).ToArray(), WearMods = Wearing(second, mods => worn = mods) };
            to.Mods.Add(new ShardMod { File = Path.Combine(Path.Combine(second, "mods"), "old-skin.capri-skin"), Id = "old-skin", On = false });
            Shard.Result done = Shard.Import(shardFile, to, "9.9.9", new DateTime(2026, 11, 29, 3, 4, 5));
            if (Read(Path.Combine(second, "personality.md")) != "You are Capri, but sleepier.\n") throw new Exception("Her personality didn't come across.");
            if (Read(Path.Combine(second, "me.md")) != "- they main Sukuna\n- their eleven key is " + Shard.LeftOut + "\n") throw new Exception("Her notes didn't come across cleaned: " + Read(Path.Combine(second, "me.md")));
            if (Read(Path.Combine(second, "memories.md")).IndexOf("they beat the boss", StringComparison.Ordinal) < 0 || Read(Path.Combine(second, "memories.md")).IndexOf("second PC", StringComparison.Ordinal) >= 0) throw new Exception("Her memories were merged or lost instead of replaced.");
            if (File.Exists(Path.Combine(second, "check-ins.md"))) throw new Exception("Check-in lines the shard didn't have were kept, so the shard was merged.");
            if (Read(Path.Combine(Path.Combine(second, PersonalSettings.FolderName), PersonalSettings.SysName)) != "never watch: bank\n") throw new Exception("Her sys.md didn't come across.");
            if (two.Nickname != "Sam" || two.Pitch != 2 || two.Pace != 120 || two.Robot != 40 || two.Glitch != 10 || two.Size != 300 || two.MainframeColours != 1 || two.VoiceId != "AbCdEfGhIj1234567890"
                || two.Replies != 2 || two.ReplyLength != 0 || !two.Layers || two.LayerDelay1 != 60 || two.Volume != 90 || two.ReplyLanguage != "German" || two.Language != null) throw new Exception("Her voice, looks or wording didn't come across.");
            if (two.CloudModel != "second-model" || two.BrainServer != "https://second.example.test/" || two.VoiceProvider != "openai" || two.Permissions != "1110000000" || two.ProviderEndpoints != null
                || Read(Path.Combine(second, "voice-key")) != "second-profile-own-key-000" || Directory.GetFiles(second, "*-key").Length != 1) throw new Exception("Importing a shard changed the second profile's keys, brain or voice service.");
            if (worn == null || worn.Count != 1 || worn[0].Id != "pal-names" || !worn[0].On || File.Exists(Path.Combine(Path.Combine(second, "mods"), "old-skin.capri-skin")) || !File.Exists(Path.Combine(Path.Combine(second, "mods"), "pal-names.capri-mod")))
                throw new Exception("Her mods didn't swap for the shard's, on as they were.");
            if (!File.Exists(done.Backup) || Path.GetFileName(done.Backup) != "before-import-2026-11-29-030405" + Shard.Extension || Directory.GetDirectories(Path.Combine(second, Shard.BackupFolder)).Length != 0) throw new Exception("No backup was made first, or her unpacking folder stayed.");
            ShardContents back = Shard.Open(done.Backup, Path.Combine(folder, "look-back"));
            string backPersonality;
            if (!back.Texts.TryGetValue(Shard.PersonalityName, out backPersonality) || backPersonality != "You are Capri from the second PC.\n" || back.Settings.Nickname != "Alex" || back.Settings.VoicePitch != -3 || back.Mods.Count != 1 || back.Mods[0].Id != "old-skin")
                throw new Exception("The backup isn't who she was before the import.");
            checks.Add("PASS Shard round trip on Mac and Linux: personality, notes, memories, sys.md, nickname, replies, answer language, ElevenLabs voice, pitch, pace, robot, glitch, layers, volume, size, Mainframe colours and mods on or off carry to a second profile; a part the shard lacks is cleared, not merged; that profile's key files, brain, provider, voice service and Security stay; and who she was is backed up first as a shard");

            KeepsTheirLists(checks, folder);
            WindowsShard(checks, folder);
            Refusals(checks, folder, shardFile, to, second);
        }

        // A shard whose never-watch list is empty goes onto a Mac profile that never watches two apps and times its own
        // Doomscroll sites: both lists keep what the Mac had, and going back to the backup brings sys.md back byte for byte.
        private static void KeepsTheirLists(List<string> checks, string folder)
        {
            string giver = Path.Combine(folder, "lists-giver"), mac = Path.Combine(folder, "lists-mac");
            string giverSys = Path.Combine(Path.Combine(giver, PersonalSettings.FolderName), PersonalSettings.SysName), macSys = Path.Combine(Path.Combine(mac, PersonalSettings.FolderName), PersonalSettings.SysName);
            Directory.CreateDirectory(Path.GetDirectoryName(giverSys));
            Directory.CreateDirectory(Path.GetDirectoryName(macSys));
            File.WriteAllText(Path.Combine(giver, "personality.md"), "You are Capri, from a PC that watches everything.\n");
            File.WriteAllText(giverSys, "never watch: \nask about me: 0\n");
            string empty = Path.Combine(folder, "lists-empty" + Shard.Extension);
            Shard.Export(new ShardPlace { Folder = giver, NotesFile = Path.Combine(giver, "me.md"), Settings = new Settings() }, empty, "9.9.9");
            byte[] macWas = Encoding.UTF8.GetBytes("never watch: 1password, Signal\r\ndoomscroll sites: reddit\r\nask about me: 1\r\n");
            File.WriteAllBytes(macSys, macWas);
            ShardPlace place = new ShardPlace { Folder = mac, NotesFile = Path.Combine(mac, "me.md"), Settings = new Settings(), WearMods = Wearing(mac, mods => { }) };
            Shard.Result done = Shard.Import(empty, place, "9.9.9", new DateTime(2026, 11, 29, 6, 0, 0));
            Dictionary<string, string> now = PersonalSettings.Parse(Read(macSys));
            string never, doom, ask;
            now.TryGetValue(PersonalSettings.NeverWatchKey, out never);
            now.TryGetValue(Doomscroll.ListKey, out doom);
            now.TryGetValue(PersonalSettings.AskKey, out ask);
            if (never == null || never.IndexOf("1password", StringComparison.Ordinal) < 0 || never.IndexOf("Signal", StringComparison.Ordinal) < 0 || doom == null || doom.IndexOf("reddit", StringComparison.Ordinal) < 0 || ask != "0")
                throw new Exception("A shard with an empty never-watch list emptied the Mac's lists, or didn't bring its own ask-about-me: " + Read(macSys));
            if (Shard.ImportSays(done).IndexOf(Shard.BackupIsLocal, StringComparison.Ordinal) < 0) throw new Exception("Her result doesn't say the backup is for this PC only.");
            Shard.Import(done.Backup, new ShardPlace { Folder = mac, NotesFile = Path.Combine(mac, "me.md"), Settings = new Settings(), WearMods = Wearing(mac, mods => { }) }, "9.9.9", new DateTime(2026, 11, 29, 6, 1, 0));
            byte[] back = File.ReadAllBytes(macSys);
            bool same = back.Length == macWas.Length;
            for (int i = 0; same && i < back.Length; i++) same = back[i] == macWas[i];
            if (!same) throw new Exception("Going back didn't bring the Mac's sys.md back byte for byte: " + Read(macSys));
            checks.Add("PASS Shard keeps this PC's lists on Mac and Linux: a shard with an empty never-watch list keeps the apps the Mac never watches and its Doomscroll sites while its ask-about-me comes across, the result says the backup is for this PC only, and going back brings sys.md back byte for byte");
        }

        // A shard as Windows makes one: its settings.json is the one Windows' exporter wrote for its own smoke profile, with the
        // settings only Windows has set, and her words have Windows line endings. It goes onto a Mac profile, then comes back out
        // with everything Windows had, the parts a Mac doesn't use included.
        private static void WindowsShard(List<string> checks, string folder)
        {
            string windows = Path.Combine(folder, "windows"), mac = Path.Combine(folder, "mac");
            Directory.CreateDirectory(Path.Combine(windows, "mods"));
            Directory.CreateDirectory(Path.Combine(windows, PersonalSettings.FolderName));
            File.WriteAllText(Path.Combine(windows, "personality.md"), "You are Capri, on Windows.\r\nShe likes the rain.\r\n");
            File.WriteAllText(Path.Combine(windows, "me.md"), "- they main Gojo\r\n");
            File.WriteAllText(Path.Combine(windows, "memories.md"), "- 2026-11-28: they beat the boss on Windows\r\n");
            File.WriteAllText(Path.Combine(windows, "check-ins.md"), "Stretch, choom.\r\n");
            File.WriteAllText(Path.Combine(Path.Combine(windows, PersonalSettings.FolderName), PersonalSettings.SysName), "never watch: bank\r\n");
            string winMod = Path.Combine(Path.Combine(windows, "mods"), "win-names.capri-mod");
            File.WriteAllText(winMod, "{\"format\":1,\"id\":\"win-names\",\"name\":\"Win names\",\"wake_names\":[\"Win\"]}");
            ShardSettings wrote = FromJson<ShardSettings>("{\"elevenlabs_voice\":\"ZyXwVuTsRq0987654321\",\"glitch\":5,\"hd_glitch\":20,\"hd_robot\":30,\"language\":\"English\",\"layer_delay_1\":40,\"layer_delay_2\":25,\"layer_pitch_1\":1.5,\"layer_pitch_2\":-2.5,\"layers\":true,\"mainframe_colours\":2,\"nickname\":\"Kai\",\"pitch\":-2,\"reply_language\":\"German\",\"reply_length\":2,\"robot\":25,\"size\":280,\"speed\":90,\"voice_style\":\"Sly\",\"volume\":0,\"wordiness\":1}");
            ShardPlace pc = new ShardPlace { Folder = windows, NotesFile = Path.Combine(windows, "me.md") };
            pc.Mods.Add(new ShardMod { File = winMod, Id = "win-names", On = true });
            string made = Path.Combine(folder, "from-windows" + Shard.Extension);
            if (Shard.Export(pc, wrote, made, "0.9.9").Count != 0) throw new Exception("Windows' shard left something out.");

            Settings onMac = new Settings { Nickname = "Mo", BrainServer = "https://mac.example.test/", Replies = 0 };
            List<ShardMod> worn = null;
            ShardPlace place = new ShardPlace { Folder = mac, NotesFile = Path.Combine(mac, "me.md"), Settings = onMac, WearMods = Wearing(mac, mods => worn = mods) };
            Shard.Result done = Shard.Import(made, place, "0.9.9", new DateTime(2026, 11, 29, 4, 5, 6));
            if (done.Problem != null || Read(Path.Combine(mac, "personality.md")) != "You are Capri, on Windows.\r\nShe likes the rain.\r\n" || Read(Path.Combine(mac, "check-ins.md")) != "Stretch, choom.\r\n"
                || Read(Path.Combine(mac, "memories.md")) != "- 2026-11-28: they beat the boss on Windows\r\n" || Read(Path.Combine(mac, "me.md")) != "- they main Gojo\r\n" || worn == null || worn.Count != 1 || worn[0].Id != "win-names" || !worn[0].On)
                throw new Exception("Windows' words or mods didn't come across to the Mac profile: " + done.Problem);
            if (onMac.Nickname != "Kai" || onMac.Replies != 2 || onMac.ReplyLength != 3 || onMac.Language != null || onMac.ReplyLanguage != "German" || onMac.Volume != 10 || onMac.Pitch != -2 || onMac.Pace != 90
                || onMac.Robot != 25 || onMac.Glitch != 5 || !onMac.Layers || onMac.LayerPitch1 != 1.5 || onMac.LayerDelay1 != 40 || onMac.Size != 280 || onMac.MainframeColours != 2 || onMac.VoiceId != "ZyXwVuTsRq0987654321"
                || onMac.BrainServer != "https://mac.example.test/") throw new Exception("Windows' settings didn't land the way the Mac shows them.");

            // Untouched on the Mac, she goes back out as Windows had her.
            string again = Path.Combine(folder, "back-to-windows" + Shard.Extension);
            ShardPlace leaving = new ShardPlace { Folder = mac, NotesFile = Path.Combine(mac, "me.md"), Settings = onMac };
            leaving.Mods.Add(new ShardMod { File = Path.Combine(Path.Combine(mac, "mods"), "win-names.capri-mod"), Id = "win-names", On = true });
            Shard.Export(leaving, again, "0.9.9");
            List<string> names = new List<string>();
            foreach (string text in Everything(again, names)) if (text.IndexOf("ShardKept", StringComparison.Ordinal) >= 0 || text.IndexOf("mac.example.test", StringComparison.Ordinal) >= 0) throw new Exception("The Mac's own settings went out in her shard.");
            ShardContents home = Shard.Open(again, Path.Combine(folder, "look-home"));
            ShardSettings s = home.Settings;
            string personality;
            if (s.VoiceStyle != "Sly" || s.HdRobot != 30 || s.HdVoiceGlitch != 20 || s.Wordiness != 1 || s.ReplyLength != 2 || s.Language != "English" || s.Volume != 0 || s.Nickname != "Kai" || s.VoicePitch != -2
                || s.VoiceSpeed != 90 || s.LayerPitch1 != 1.5 || s.Size != 280 || s.VoiceId != "ZyXwVuTsRq0987654321" || s.ReplyLanguage != "German" || !home.Texts.TryGetValue(Shard.PersonalityName, out personality)
                || personality != "You are Capri, on Windows.\r\nShe likes the rain.\r\n" || home.Mods.Count != 1 || !home.Mods[0].On) throw new Exception("Her trip back to Windows lost what Windows had: " + Encoding.UTF8.GetString(Json(s)));
            // What she changes on the Mac wins over what came in.
            onMac.Replies = 0; onMac.ReplyLength = 0; onMac.Volume = 60;
            Shard.Export(leaving, again, "0.9.9");
            s = Shard.Open(again, Path.Combine(folder, "look-changed")).Settings;
            if (s.Wordiness != 0 || s.ReplyLength != 0 || s.Volume != 60 || s.VoiceStyle != "Sly") throw new Exception("A change made on the Mac didn't go out in her next shard.");
            checks.Add("PASS Shard from Windows: a shard written by the exporter with Windows' own settings.json and Windows line endings goes onto a Mac profile, her replies, English, volume, voice, layers, looks, words and mods landing the way the Mac shows them, and goes back out with Windows' free voice style, HD voice, reply length and silent volume as they were, while a change made on the Mac wins");
        }

        private static void Refusals(List<string> checks, string folder, string shardFile, ShardPlace to, string second)
        {
            string before = Read(Path.Combine(second, "personality.md"));
            int backups = Directory.GetFiles(Path.Combine(second, Shard.BackupFolder)).Length;
            Action<string, string, string> refuses = delegate(string name, string file, string why)
            {
                try { Shard.Import(file, to, "9.9.9", DateTime.Now); }
                catch (ShardException error)
                {
                    if (error.Message.IndexOf(why, StringComparison.Ordinal) < 0) throw new Exception("A " + name + " shard was turned down for the wrong reason: " + error.Message);
                    if (Read(Path.Combine(second, "personality.md")) != before || Directory.GetFiles(Path.Combine(second, Shard.BackupFolder)).Length != backups || Directory.GetDirectories(Path.Combine(second, Shard.BackupFolder)).Length != 0)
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
            const string head = "{\"format\":\"capri-shard\",\"version\":1}";
            refuses("newer", made("newer", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, "{\"format\":\"capri-shard\",\"version\":2}"); put(zip, Shard.SettingsName, "{}"); }), "newer Capri");
            refuses("versionless", made("zero", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, "{\"format\":\"capri-shard\",\"version\":0}"); put(zip, Shard.SettingsName, "{}"); }), "version");
            refuses("other format", made("other", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, "{\"format\":\"capri-mod\",\"version\":1}"); put(zip, Shard.SettingsName, "{}"); }), "isn't a Capri shard");
            refuses("manifestless", made("bare", delegate(ZipArchive zip) { put(zip, Shard.SettingsName, "{}"); }), "isn't a Capri shard");
            refuses("settingless", made("nosettings", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, head); }), "missing settings.json");
            refuses("broken manifest", made("badjson", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, "{format:"); put(zip, Shard.SettingsName, "{}"); }), "broken");
            refuses("stray key file", made("stray", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, head); put(zip, Shard.SettingsName, "{}"); put(zip, "voice-key", "x"); }), "doesn't take");
            refuses("escaping", made("escape", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, head); put(zip, Shard.SettingsName, "{}"); put(zip, "mods/../../evil.capri-mod", "x"); }), "doesn't take");
            refuses("rooted", made("rooted", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, head); put(zip, Shard.SettingsName, "{}"); put(zip, "/etc/evil.capri-mod", "x"); }), "doesn't take");
            refuses("backslashed", made("backslash", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, head); put(zip, Shard.SettingsName, "{}"); put(zip, "her\\personality.md", "x"); }), "doesn't take");
            refuses("code mod", made("code", delegate(ZipArchive zip) { put(zip, Shard.ManifestName, head); put(zip, Shard.SettingsName, "{}"); put(zip, "mods/run.capri-code", "x"); }), "doesn't take");
            string junk = Path.Combine(folder, "junk" + Shard.Extension);
            File.WriteAllBytes(junk, Encoding.ASCII.GetBytes("this is not a zip at all, just words pretending"));
            refuses("junk", junk, "damaged");
            byte[] whole = File.ReadAllBytes(shardFile);
            string cut = Path.Combine(folder, "cut" + Shard.Extension);
            byte[] half = new byte[whole.Length / 2];
            Array.Copy(whole, half, half.Length);
            File.WriteAllBytes(cut, half);
            refuses("cut short", cut, "damaged");
            checks.Add("PASS Shard refusals on Mac and Linux: a shard from a newer Capri, one with no or a nonsense version, another format, no shard.json or settings.json, broken JSON, a stray key file, a path that climbs out, starts at / or uses Windows' backslashes, a code mod, junk bytes and a file cut in half are each turned down with a plain reason, before any backup, with nothing of hers changed");
        }

        // SHARD in her Mainframe on her own smoke profile: Export shard saves her, Import shard asks first and a no changes
        // nothing, a yes puts a changed copy on her and takes effect at once, and importing the backup it made puts her back.
        internal static void Live(Pet pet, Mainframe frame, List<string> checks, string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            string home = Program.Smoke, mine = Path.Combine(folder, "mine" + Shard.Extension), changed = Path.Combine(folder, "changed" + Shard.Extension);
            string personality = Path.Combine(home, Brain.PersonalityName), personalityWas = Read(personality);
            string nickWas = Brain.Nickname, savedNick = pet.Saved.Nickname, nickBack = Brain.Nick(savedNick).Length == 0 ? null : Brain.Nick(savedNick);
            int pitchWas = VoiceFx.Pitch, savedPitch = pet.Saved.Pitch, speedWas = VoiceFx.Speed, robotWas = VoiceFx.Robot, glitchWas = VoiceFx.Glitch, loudWas = Voice.Loudness;
            int wordyWas = Brain.Wordiness, lengthWas = Brain.ReplyLength;
            VoiceFx.Layering layersWas = VoiceFx.Layers;
            ShardSettings keptWas = pet.Saved.ShardKept;
            List<string> modsWas = new List<string>();
            foreach (ShardMod mod in pet.ModList.Travelling()) modsWas.Add(mod.Id + (mod.On ? "+" : "-"));
            modsWas.Sort(StringComparer.Ordinal);
            Func<bool, string> pickWas = frame.ShardPick;
            Func<bool> answerWas = frame.ShardAnswer;
            try
            {
                frame.ShowSettings(true);
                frame.ShardPick = delegate { return mine; };
                frame.Press("Export shard");
                if (!File.Exists(mine) || frame.ShardSaid == null || !frame.ShardSaid.StartsWith("Saved her shard to " + mine + ".", StringComparison.Ordinal) || frame.ShardSaid.IndexOf("Left out", StringComparison.Ordinal) >= 0)
                    throw new Exception("Export shard didn't save her whole: " + frame.ShardSaid);

                // Her shard with a new personality, name and pitch, everything else as it was.
                using (ZipArchive source = ZipFile.OpenRead(mine))
                using (FileStream stream = File.Create(changed))
                using (ZipArchive copy = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    foreach (ZipArchiveEntry entry in source.Entries)
                    {
                        byte[] bytes;
                        using (MemoryStream body = new MemoryStream()) { using (Stream open = entry.Open()) open.CopyTo(body); bytes = body.ToArray(); }
                        if (entry.FullName == Shard.SettingsName)
                        {
                            ShardSettings settings = FromJson<ShardSettings>(Encoding.UTF8.GetString(bytes));
                            settings.Nickname = "Shardy";
                            settings.VoicePitch = pitchWas == 3 ? 4 : 3;
                            bytes = Json(settings);
                        }
                        if (entry.FullName == Shard.PersonalityName) continue;
                        using (Stream into = copy.CreateEntry(entry.FullName).Open()) into.Write(bytes, 0, bytes.Length);
                    }
                    byte[] words = Encoding.UTF8.GetBytes("You are Capri, from a shard.\n");
                    using (Stream into = copy.CreateEntry(Shard.PersonalityName).Open()) into.Write(words, 0, words.Length);
                }
                int pitchTo = pitchWas == 3 ? 4 : 3;
                string backups = Path.Combine(home, Shard.BackupFolder);
                int backedUp = Directory.Exists(backups) ? Directory.GetFiles(backups).Length : 0;
                string said = frame.ShardSaid;
                bool asked = false;
                frame.ShardPick = delegate { return changed; };
                frame.ShardAnswer = delegate { asked = true; return false; };
                frame.Press("Import shard");
                if (!asked) throw new Exception("Import shard didn't ask before putting a shard on her, or her mods were busy.");
                if (frame.ShardSaid != said || Read(personality) != personalityWas || Brain.Nickname != nickWas || (Directory.Exists(backups) ? Directory.GetFiles(backups).Length : 0) != backedUp)
                    throw new Exception("Saying no to Import shard changed her.");
                frame.ShardAnswer = delegate { return true; };
                frame.Press("Import shard");
                if (!Shard.WentIn(frame.ShardSaid ?? "") || Read(personality) != "You are Capri, from a shard.\n" || Brain.Nickname != "Shardy" || pet.Saved.Nickname != "Shardy" || VoiceFx.Pitch != pitchTo || pet.Saved.Pitch != pitchTo)
                    throw new Exception("Import shard didn't put the shard on her straight away: " + frame.ShardSaid);
                string[] made = Directory.GetFiles(backups, "before-import-*" + Shard.Extension);
                if (made.Length != backedUp + 1) throw new Exception("Import shard didn't save who she was first.");
                Array.Sort(made, StringComparer.Ordinal);
                string backup = made[made.Length - 1];
                frame.ShardPick = delegate { return backup; };
                frame.Press("Import shard");
                List<string> modsNow = new List<string>();
                foreach (ShardMod mod in pet.ModList.Travelling()) modsNow.Add(mod.Id + (mod.On ? "+" : "-"));
                modsNow.Sort(StringComparer.Ordinal);
                if (!Shard.WentIn(frame.ShardSaid ?? "") || Read(personality) != personalityWas || Brain.Nickname != nickBack || pet.Saved.Nickname != nickBack || VoiceFx.Pitch != Math.Max(-VoiceFx.MostPitch, Math.Min(VoiceFx.MostPitch, savedPitch))
                    || pet.Saved.Pitch != savedPitch || string.Join(",", modsNow) != string.Join(",", modsWas)) throw new Exception("Importing her backup didn't put her back: " + frame.ShardSaid + " / " + string.Join(",", modsNow) + " / " + string.Join(",", modsWas));
            }
            finally
            {
                frame.ShardPick = pickWas;
                frame.ShardAnswer = answerWas;
                pet.Saved.ShardKept = keptWas;
                pet.Saved.Nickname = savedNick;
                Brain.Nickname = nickWas; Brain.Wordiness = wordyWas; Brain.ReplyLength = lengthWas; Voice.Loudness = loudWas;
                VoiceFx.Pitch = pitchWas; VoiceFx.Speed = speedWas; VoiceFx.Robot = robotWas; VoiceFx.Glitch = glitchWas; VoiceFx.Layers = layersWas;
            }
            string export = SelfKnow.Matching("how do I export a shard?") ?? "", import = SelfKnow.Matching("how do I import a shard?") ?? "";
            string friend = SelfKnow.Matching("can I send the shard in my shards folder to a friend?") ?? "";
            if (export.IndexOf("Mainframe > Settings > SHARD > Export shard", StringComparison.Ordinal) < 0 || export.IndexOf("Windows, Mac and Linux", StringComparison.Ordinal) < 0 || export.IndexOf('\u2014') >= 0
                || export.IndexOf("Export shard never puts your keys in", StringComparison.Ordinal) < 0 || export.IndexOf("for this computer only", StringComparison.Ordinal) < 0
                || friend.IndexOf("for this computer only", StringComparison.Ordinal) < 0 || friend.IndexOf("Use Export shard", StringComparison.Ordinal) < 0
                || import.IndexOf(Shard.ListsStay, StringComparison.Ordinal) < 0 || Shard.Ask.IndexOf(Shard.ListsStay, StringComparison.Ordinal) < 0
                || import.IndexOf("Mainframe > Settings > SHARD > Import shard", StringComparison.Ordinal) < 0 || import.IndexOf("asks first", StringComparison.Ordinal) < 0 || import.IndexOf('\u2014') >= 0
                || SelfKnow.Matching("can you back up my files?") != null || MainframeTips.Facts("Export shard") == null || MainframeTips.Facts("Import shard") == null)
                throw new Exception("Her Mac and Linux help lost SHARD, or took over an ordinary ask: " + export + " / " + import);
            checks.Add("PASS Shard in her Mainframe: SHARD's Export shard saves her whole, Import shard asks first and a no changes nothing, a yes backs her up, then puts the shard's personality, name and pitch on her at once, and importing that backup puts her and her mods back; her help and tips know both keys, that her backups are for this computer only, and that going back keeps what a shard added to her lists");
        }
    }
}
