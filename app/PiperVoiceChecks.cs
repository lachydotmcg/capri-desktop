using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // What each Piper voice says in its real run.
        private static string PiperHello(string code)
        {
            switch (code)
            {
                case "cs": return "Ahoj, jsem Capri. Ráda tě poznávám.";
                case "nl": return "Hoi, ik ben Capri. Leuk je te ontmoeten.";
                case "fi": return "Hei, olen Capri. Hauska tavata.";
                case "de": return "Hallo, ich bin Capri. Schön, dich kennenzulernen.";
                case "hu": return "Szia, Capri vagyok. Örülök, hogy megismerhetlek.";
                case "lv": return "Sveiki, es esmu Kapri. Prieks iepazīties.";
                case "pl": return "Cześć, jestem Capri. Miło cię poznać.";
                case "ro": return "Salut, sunt Capri. Încântată de cunoștință.";
                case "sk": return "Ahoj, som Capri. Teší ma.";
                case "sl": return "Živjo, jaz sem Capri. Me veseli.";
                case "sv": return "Hej, jag är Capri. Trevligt att träffas.";
                case "ru": return "Привет, я Капри. Рада познакомиться.";
                case "uk": return "Привіт, я Капрі. Рада познайомитися.";
                case "ca": return "Hola, sóc la Capri. Encantada de conèixer-te.";
                case "eu": return "Kaixo, Capri naiz. Pozten naiz zu ezagutzeaz.";
                case "no": return "Hei, jeg er Capri. Hyggelig å treffe deg.";
                case "vi": return "Xin chào, mình là Capri. Rất vui được gặp bạn.";
                case "zh": return "你好，我是卡普里。很高兴认识你。";
                case "ne": return "नमस्ते, म काप्री हुँ। तपाईंलाई भेटेर खुसी लाग्यो।";
                case "ur": return "ہیلو، میں کیپری ہوں۔ آپ سے مل کر خوشی ہوئی۔";
                case "fa": return "سلام، من کاپری هستم. از آشنایی با شما خوشحالم.";
                default: return null;
            }
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static string PiperTar(string folder, string name, params string[] files)
        {
            string path = Path.Combine(folder, name);
            using (FileStream tar = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                for (int i = 0; i + 1 < files.Length; i += 2) TarEntry(tar, files[i], '0', Encoding.UTF8.GetBytes(files[i + 1]));
                tar.Write(new byte[1024], 0, 1024);
            }
            return path;
        }

        private void SmokePiperVoices(List<string> checks, string output)
        {
            Preferences preferencesWas = preferences;
            Func<string, byte[]> speakWas = Speak, freeWas = FreeSpeak;
            Func<string, string, byte[]> tongueWas = FreeTongue;
            Func<List<KeyValuePair<string, string>>> catalogWas = WindowsVoice.Catalog;
            Func<string, string, byte[]> windowsWas = WindowsVoice.Run;
            ModelFile.Generate modelWas = ModelFile.Run;
            string languageWas = Brain.Language, shelfWas = ModelFile.Shelf, keyWas = voice.Key, hostedWas = PiperVoices.Hosted;
            bool localWas = local, chattingWas = chatting, brokeWas = voiceBroke, brokenWas = voiceBroken;
            bool? readyWas = freeReadyTest;
            int notedWas = tongueNoted, languageNotedWas = voiceLanguageNoted;
            int pitchWas = VoiceFx.Pitch, speedWas = VoiceFx.Speed, robotWas = VoiceFx.Robot, glitchWas = VoiceFx.Glitch, serverRobotWas = VoiceFx.ServerRobot, serverGlitchWas = VoiceFx.ServerGlitch;
            VoiceFx.Layering layersWas = VoiceFx.Layers;
            List<string> notesWas = tongueNotesTest;
            System.Net.Sockets.TcpListener fake = null;
            string root = Path.Combine(output, "piper-voices"), shelf = Path.Combine(root, "models");
            try
            {
                CloseTalk();
                // Each voice is for one language she replies in that her own Kokoro voice doesn't speak, its download is pinned,
                // and its licence lets anyone use it.
                HashSet<string> codes = new HashSet<string>();
                string[] licences = { "CC0", "CC BY 4.0", "CC BY-SA 3.0 ES", "MIT", "Apache 2.0" };
                Directory.CreateDirectory(root);
                foreach (PiperVoice row in PiperVoices.All)
                {
                    bool spoken = false;
                    for (int i = 0; i < Brain.Languages.GetLength(0); i++) spoken |= Brain.Languages[i, 2] == row.Code;
                    if (!codes.Add(row.Code) || !spoken || row.Code == "en" || VoiceTongues.Knows(row.Code) || PiperVoices.Offered(row.Code) != row)
                        throw new Exception("The Piper voice for " + row.Code + " doubles up, isn't a language she replies in, or is one her free voice already speaks.");
                    if (!Regex.IsMatch(row.Name, "^" + row.Code + "_[A-Z]{2}-[a-z0-9_]+-(x_low|low|medium|high)$") || !Regex.IsMatch(row.Sha, "^[0-9a-f]{64}$") || row.Size < 20000000 || row.Size > 100000000)
                        throw new Exception("The Piper voice for " + row.Code + " has a name, hash or size that can't be its pinned download.");
                    if (Array.IndexOf(licences, row.Licence) < 0 || row.Credit.IndexOf("(" + row.Licence + ")", StringComparison.Ordinal) < 0)
                        throw new Exception("The Piper voice for " + row.Code + " has a licence that isn't on the free list, or its credit doesn't say it.");
                    if (row.Url != "https://github.com/k2-fsa/sherpa-onnx/releases/download/tts-models/vits-piper-" + row.Name + ".tar.bz2")
                        throw new Exception("The Piper voice for " + row.Code + " downloads from somewhere unexpected: " + row.Url);
                    // Her shelf tells voices apart by their folder's name when there's no Piper metadata, so each must name its own language.
                    string named = Path.Combine(root, row.Folder);
                    Directory.CreateDirectory(named);
                    File.WriteAllBytes(Path.Combine(named, row.Name + ".onnx"), new byte[] { 1 });
                    File.WriteAllText(Path.Combine(named, "tokens.txt"), "a 0");
                    if (ModelFile.Language(named, null) != row.Code) throw new Exception("Her shelf would read the Piper voice for " + row.Code + " as " + ModelFile.Language(named, null) + ".");
                }
                // Her ears hear 25 languages. These are the ones with no free voice yet, so a new gap or a new voice shows up here.
                List<string> gaps = new List<string>();
                foreach (string heard in LocalEars.European) if (!VoiceTongues.Knows(heard) && heard != "en" && PiperVoices.For(heard) == null) gaps.Add(heard);
                if (string.Join(" ", gaps.ToArray()) != "bg hr da et el lt mt")
                    throw new Exception("Her ears' languages without a free voice changed: " + string.Join(" ", gaps.ToArray()));
                if (PiperVoices.For("pl") == null || PiperVoices.For("pl").Name != "pl_PL-gosia-medium" || PiperVoices.Offered("fr") != null || PiperVoices.Offered("en") != null || PiperVoices.For("bg") != null || PiperVoices.For(null) != null)
                    throw new Exception("A language got the wrong Piper voice.");
                checks.Add("PASS a Piper voice per language: " + PiperVoices.All.Length + " languages her Kokoro voice can't speak each get one pinned sherpa-onnx download with a free licence and a credit, her shelf reads each one's language from its name, Kokoro's languages get none, and her ears' " + gaps.Count + " languages with no free voice are " + string.Join(", ", gaps.ToArray()));

                preferences = new Preferences();
                local = chatting = voiceBroke = false;
                Speak = null;
                voice.Key = null;
                Directory.CreateDirectory(shelf);
                ModelFile.Shelf = shelf;
                VoiceFx.Pitch = VoiceFx.Robot = VoiceFx.Glitch = VoiceFx.ServerRobot = VoiceFx.ServerGlitch = 0;
                VoiceFx.Speed = 100;
                VoiceFx.Layers = VoiceFx.Layering.Off;
                short[] tone = new short[4410];
                for (int i = 0; i < tone.Length; i++) tone[i] = (short)(6000 * Math.Sin(i * 0.07));
                byte[] wav = Voice.Wave(new short[4800], 24000);
                int ownCalls = 0, windowsCalls = 0, modelCalls = 0;
                string modelFolder = null, modelSpeaker = null;
                FreeSpeak = delegate(string words) { ownCalls++; return wav; };
                FreeTongue = delegate(string code, string words) { return null; };
                WindowsVoice.Catalog = delegate { return new List<KeyValuePair<string, string>>(); };
                WindowsVoice.Run = delegate(string name, string words) { windowsCalls++; return wav; };
                ModelFile.Run = delegate(string at, string lang, string speakerId, string words, out int madeRate)
                {
                    modelCalls++; modelFolder = at; modelSpeaker = speakerId; madeRate = 22050;
                    return tone;
                };
                tongueNotesTest = new List<string>();
                tongueNoted = voiceLanguageNoted = 0;
                Func<string, byte[]> free;
                string problem;
                PiperVoice polish = PiperVoices.For("pl"), russian = PiperVoices.For("ru");
                Brain.Language = "Polish";
                byte[] made = Voiced(PickVoice(false, out free), free, "Cześć, jak się masz?", out problem);
                string offered = Unspoken("Polish", false, polish);
                if (made != wav || problem != null || ownCalls != 1 || modelCalls != 0 || tongueNotesTest.Count != 1 || tongueNotesTest[0] != offered)
                    throw new Exception("Polish with no voice fetched didn't keep her English voice and offer the Polish one: " + string.Join(" | ", tongueNotesTest.ToArray()));
                Brain.Language = "Russian";
                mainframe.VoiceNote("", false);
                made = Voiced(PickVoice(false, out free), free, "Привет, как дела?", out problem);
                WaitVoice(delegate { return mainframe.VoiceOffered == "ru"; }, "A silent Russian line didn't offer the Russian voice: " + mainframe.VoiceNoteText);
                if (made != null || windowsCalls != 0 || mainframe.VoiceNoteText != PiperVoices.Missing(russian) || mainframe.VoiceNoteWarning) throw new Exception("Russian with no voice fetched didn't stay quiet with a plain offer.");
                voiceLanguageNoted = 0;
                Brain.Language = "Bulgarian";
                mainframe.VoiceNote("", false);
                made = Voiced(PickVoice(false, out free), free, "Здравей, как си?", out problem);
                WaitVoice(delegate { return mainframe.VoiceNoteText.Length > 0; }, "A silent Bulgarian line said nothing under VOICE.");
                if (made != null || mainframe.VoiceOffered != null || mainframe.VoiceNoteText != VoiceLanguage.Missing("bg", "Bulgarian")) throw new Exception("Bulgarian, which has no Piper voice, offered one or lost its CUSTOM LOCAL note.");
                // Picking a language offers its voice only when her free voice is the one that would speak it.
                freeReadyTest = true;
                Brain.Language = "Polish";
                mainframe.VoiceNote("", false);
                OfferTongueVoice();
                if (mainframe.VoiceOffered != "pl" || mainframe.VoiceNoteText != PiperVoices.Missing(polish)) throw new Exception("Picking Polish didn't offer its voice.");
                mainframe.VoiceNote("", false);
                if (mainframe.VoiceOffered != null) throw new Exception("A new note kept the old offer.");
                voice.Key = "smoke-not-a-key";
                OfferTongueVoice();
                voice.Key = null;
                Brain.Language = "Spanish";
                OfferTongueVoice();
                freeReadyTest = false;
                Brain.Language = "Polish";
                OfferTongueVoice();
                if (mainframe.VoiceOffered != null || mainframe.VoiceNoteText != "") throw new Exception("A voice was offered with ElevenLabs on, for Spanish, or with no free voice to run it on.");
                checks.Add("PASS a language with no voice fetched yet: Polish keeps her English voice and its note offers a Polish voice, a silent Russian line offers a Russian one under VOICE, Bulgarian keeps its CUSTOM LOCAL note, and picking Polish offers its voice only while her free voice would speak it");

                // Every offer fits in two lines under VOICE, so it never runs into CAPRI, and clicking it is what starts the download.
                mainframe.VoiceNote("Waiting.", false);
                Control noteBox = null;
                foreach (Control top in mainframe.Controls) if (top.Text == "Waiting.") noteBox = top;
                if (noteBox == null) throw new Exception("VOICE's note wasn't found.");
                int oneLine = noteBox.Height;
                foreach (PiperVoice row in PiperVoices.All)
                    foreach (string note in new[] { PiperVoices.Missing(row), Unspoken(PiperVoices.Language(row.Code), false, row), Unspoken(PiperVoices.Language(row.Code), true, row) })
                    {
                        mainframe.VoiceOffer(note, row.Code);
                        if (noteBox.Height > oneLine * 2 || noteBox.Cursor != Look.Hand) throw new Exception("VOICE's offer for " + row.Code + " runs past two lines or doesn't look clickable: " + note);
                    }
                Brain.Language = "Polish";
                mainframe.VoiceOffer(Unspoken("Polish", false, polish), "pl");
                VoiceNotePicture(Path.Combine(output, "piper-voices-pictures"), "polish-offer");
                mainframe.VoiceOffer(PiperVoices.Missing(russian), "ru");
                VoiceNotePicture(Path.Combine(output, "piper-voices-pictures"), "russian-offer");
                checks.Add("PASS every Piper voice's offer fits in two lines under VOICE and shows a hand; pictures in piper-voices-pictures");

                // A download that doesn't match its pinned hash is refused and leaves nothing on her shelf.
                byte[] body = Encoding.ASCII.GetBytes("this is not her voice");
                List<string> asked = new List<string>();
                string url = FakeServer(new[] { "this is not her voice" }, asked, out fake, contentType: "application/octet-stream");
                string wrong;
                using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create()) wrong = BitConverter.ToString(sha.ComputeHash(Encoding.ASCII.GetBytes("her real voice"))).Replace("-", "").ToLowerInvariant();
                PiperVoices.Hosted = url + "/voices/";
                PiperVoices.All = new[] { new PiperVoice("pl", polish.Name, body.Length, wrong, "CC0", "Gosia (CC0)", null) };
                polish = PiperVoices.For("pl");
                freeReadyTest = true;
                mainframe.ShowFree(true, LocalVoice.Styles[0].Name, false, HdMachine, false, false);
                if (!mainframe.PickFree(PiperVoices.GetChoice(polish)) || GettingTongue != "pl") throw new Exception("The free voice menu couldn't get the Polish voice.");
                string label = PiperVoices.Label(polish);
                WaitVoice(delegate { return GettingTongue == null && mainframe.VoiceNoteText.StartsWith("Couldn't get ", StringComparison.Ordinal); }, "A bad Polish download never finished: " + mainframe.VoiceNoteText);
                if (mainframe.VoiceNoteText != "Couldn't get " + label + ": " + Voice.Short(Engine.Unmatched(label), 120) || !mainframe.VoiceNoteWarning || asked.Count != 1 || !asked[0].StartsWith("GET /voices/" + polish.File + " ", StringComparison.Ordinal))
                    throw new Exception("A download with the wrong hash wasn't refused in plain words: " + mainframe.VoiceNoteText);
                if (Directory.GetFileSystemEntries(shelf).Length != 0 || PiperVoices.Ready("pl")) throw new Exception("A refused download left files on her shelf.");
                string stray = Path.Combine(root, polish.File);
                File.WriteAllBytes(stray, body);
                string placed = null;
                try { PiperVoices.Place(polish, stray); }
                catch (IOException error) { placed = error.Message; }
                if (placed != Engine.Unmatched(label) || Directory.GetFileSystemEntries(shelf).Length != 0) throw new Exception("An archive with the wrong hash was unpacked.");
                string inside = polish.Folder + "/";
                string empty = PiperTar(root, polish.Folder + ".tar", inside + "MODEL_CARD", "nothing to run");
                PiperVoices.All = new[] { new PiperVoice("pl", polish.Name, new FileInfo(empty).Length, Engine.Hash(empty), "CC0", "Gosia (CC0)", null) };
                placed = null;
                try { PiperVoices.Place(PiperVoices.For("pl"), empty); }
                catch (VoiceException error) { placed = error.Message; }
                if (placed != ModelFile.Empty || PiperVoices.Ready("pl")) throw new Exception("An archive with no voice in it was placed.");
                checks.Add("PASS a Piper voice that doesn't match its pinned hash is refused: the menu's download says so in plain words and leaves her shelf empty, an archive already here is checked before it's unpacked, and one with no model in it never lands");

                // One that does is unpacked onto her shelf, and her lines in that language use it with her free voice's effects.
                string good = PiperTar(root, polish.Folder + ".tar", inside + polish.Name + ".onnx", "m", inside + polish.Name + ".onnx.json", "{\"language\":{\"code\":\"pl_PL\"},\"espeak\":{\"voice\":\"pl\"}}", inside + "tokens.txt", "a 0");
                PiperVoices.All = new[] { new PiperVoice("pl", polish.Name, new FileInfo(good).Length, Engine.Hash(good), "CC0", "Gosia (CC0)", null) };
                polish = PiperVoices.For("pl");
                string folder = PiperVoices.Place(polish, good);
                if (folder != Path.Combine(shelf, polish.Folder) || !PiperVoices.Ready("pl") || PiperVoices.Owner(folder + "\\") != polish) throw new Exception("A checked Polish archive didn't land as her Polish voice.");
                tongueNotesTest.Clear();
                tongueNoted = 0;
                ownCalls = 0;
                string line = "Cześć, jak się masz?";
                byte[] plain = Voiced(PickVoice(false, out free), free, line, out problem);
                int rate;
                short[] heardBack = Voice.Samples(plain, out rate);
                if (plain == null || problem != null || modelCalls != 1 || modelFolder != folder || modelSpeaker != "0" || ownCalls != 0 || tongueNotesTest.Count != 0 || rate != YourVoice.Rate || Math.Abs(heardBack.Length - tone.Length * (double)YourVoice.Rate / 22050) > 60)
                    throw new Exception("Polish didn't speak through its fetched voice at her own rate.");
                VoiceFx.ServerRobot = 60;
                byte[] serverStyled = Voiced(PickVoice(false, out free), free, line, out problem);
                VoiceFx.ServerRobot = 0;
                VoiceFx.Robot = 60;
                byte[] herStyled = Voiced(PickVoice(false, out free), free, line, out problem);
                if (!SameBytes(serverStyled, plain) || SameBytes(herStyled, plain)) throw new Exception("Her fetched Polish voice took a voice server's robot rather than her free voice's.");
                preferences.ServerApi = VoiceServer.Files;
                preferences.ServerUrl = folder;
                preferences.ServerModel = "pl";
                byte[] picked = Voiced(PickVoice(false, out free), free, line, out problem);
                if (!SameBytes(picked, plain)) throw new Exception("Their own CUSTOM LOCAL pick of the same folder lost its own effects.");
                preferences.ServerApi = preferences.ServerUrl = preferences.ServerModel = null;
                VoiceFx.Robot = 0;
                mainframe.VoiceNote("", false);
                OfferTongueVoice();
                if (mainframe.VoiceOffered != null) throw new Exception("Picking Polish offered a voice that's already in.");
                mainframe.ShowFree(true, LocalVoice.Styles[0].Name, false, HdMachine, false, false);
                if (mainframe.PickFree(PiperVoices.GetChoice(polish)) || !mainframe.PickFree(PiperVoices.RemoveChoice(polish)) || PiperVoices.Ready("pl") || Directory.Exists(folder) || !mainframe.VoiceNoteText.StartsWith("Removed " + label, StringComparison.Ordinal))
                    throw new Exception("Her Polish voice couldn't be removed from the free voice menu: " + mainframe.VoiceNoteText);
                checks.Add("PASS a Piper voice that matches its hash lands on her shelf and speaks her Polish lines at her own rate with her free voice's robot, not a server's; their own CUSTOM LOCAL pick of it keeps its own effects, picking Polish offers nothing once it's in, and the free voice menu removes it");
            }
            finally
            {
                asking++;
                CloseTalk();
                if (fake != null) fake.Stop();
                preferences = preferencesWas;
                Speak = speakWas; FreeSpeak = freeWas; FreeTongue = tongueWas;
                WindowsVoice.Catalog = catalogWas; WindowsVoice.Run = windowsWas; ModelFile.Run = modelWas;
                Brain.Language = languageWas; ModelFile.Shelf = shelfWas; voice.Key = keyWas;
                PiperVoices.Hosted = hostedWas; PiperVoices.All = null;
                local = localWas; chatting = chattingWas; voiceBroke = brokeWas; voiceBroken = brokenWas;
                freeReadyTest = readyWas; tongueNoted = notedWas; voiceLanguageNoted = languageNotedWas; tongueNotesTest = notesWas;
                VoiceFx.Pitch = pitchWas; VoiceFx.Speed = speedWas; VoiceFx.Robot = robotWas; VoiceFx.Glitch = glitchWas; VoiceFx.ServerRobot = serverRobotWas; VoiceFx.ServerGlitch = serverGlitchWas;
                VoiceFx.Layers = layersWas;
                mainframe.VoiceNote("", false);
                SavePreferences();
                ShowVoice(false);
                try { Directory.Delete(root, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        // Each pinned voice for real, on her free voice's own sherpa-onnx: CAPRI_PIPER_CHECK names a folder holding her free
        // voice unpacked in engine\ and the voices' archives as downloaded. It needs about 2 GB and isn't part of a normal run.
        private void SmokePiperVoiceRun(List<string> checks, string output)
        {
            string from = Environment.GetEnvironmentVariable("CAPRI_PIPER_CHECK");
            if (string.IsNullOrEmpty(from) || !Directory.Exists(Path.Combine(from, "engine"))) { checks.Add("SKIP Piper voices run for real: CAPRI_PIPER_CHECK names no folder with her free voice in engine\\ and the voices' archives"); return; }
            string engineWas = ModelFile.Engine, shelfWas = ModelFile.Shelf;
            ModelFile.Generate runWas = ModelFile.Run;
            int pitchWas = VoiceFx.Pitch, speedWas = VoiceFx.Speed, robotWas = VoiceFx.Robot, glitchWas = VoiceFx.Glitch;
            VoiceFx.Layering layersWas = VoiceFx.Layers;
            string shelf = Path.Combine(output, "piper-run"), sounds = Path.Combine(output, "piper-sounds");
            try
            {
                Directory.CreateDirectory(shelf);
                Directory.CreateDirectory(sounds);
                ModelFile.Engine = Path.Combine(from, "engine");
                ModelFile.Shelf = shelf;
                ModelFile.Run = null;
                VoiceFx.Pitch = VoiceFx.Robot = VoiceFx.Glitch = 0;
                VoiceFx.Speed = 100;
                VoiceFx.Layers = VoiceFx.Layering.Off;
                List<string> said = new List<string>(), missing = new List<string>(), failed = new List<string>();
                foreach (PiperVoice voice in PiperVoices.All)
                {
                    string archive = Path.Combine(from, voice.File);
                    if (!File.Exists(archive)) { missing.Add(voice.Code); continue; }
                    // Unpacking one takes several seconds, so each voice gets its own time limit.
                    SmokeRun.Begin("section", "SmokePiperVoiceRun " + voice.Code, 120);
                    string folder = PiperVoices.Place(voice, archive), line = PiperHello(voice.Code);
                    try
                    {
                        Stopwatch took = Stopwatch.StartNew();
                        byte[] wav = PiperVoices.Speak(voice, folder, line);
                        double seconds = Voice.Seconds(wav);
                        File.WriteAllBytes(Path.Combine(sounds, voice.Code + ".wav"), wav);
                        // A greeting takes a second or two to say; far less is noise or a few phonemes, far more is spelling it out.
                        if (seconds < 1 || seconds > line.Length * 0.25) failed.Add(voice.Code + " (" + seconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s)");
                        else said.Add(voice.Code + " " + seconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s in " + took.ElapsedMilliseconds + " ms");
                    }
                    catch (VoiceException error) { failed.Add(voice.Code + " (" + error.Message + ")"); }
                    ModelFile.Let(folder);
                    Directory.Delete(folder, true);
                }
                if (missing.Count > 0 || failed.Count > 0) throw new Exception("Piper voices that didn't speak: " + string.Join(", ", failed.ToArray()) + (missing.Count > 0 ? "; no archive for " + string.Join(", ", missing.ToArray()) : ""));
                checks.Add("PASS Piper voices run for real on her free voice's sherpa-onnx, each archive matching its pinned hash: " + string.Join(", ", said.ToArray()));
            }
            finally
            {
                ModelFile.Engine = engineWas; ModelFile.Shelf = shelfWas; ModelFile.Run = runWas;
                VoiceFx.Pitch = pitchWas; VoiceFx.Speed = speedWas; VoiceFx.Robot = robotWas; VoiceFx.Glitch = glitchWas;
                VoiceFx.Layers = layersWas;
                try { Directory.Delete(shelf, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
