using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace CapriDesktop
{
    // One Piper voice for a language her free voice can't speak, as sherpa-onnx's tts-models release packs it.
    internal sealed class PiperVoice
    {
        internal readonly string Code;
        internal readonly string Name;
        internal readonly long Size;
        internal readonly string Sha;
        internal readonly string Licence;
        internal readonly string Credit;
        internal readonly string Speaker;

        internal PiperVoice(string code, string name, long size, string sha, string licence, string credit, string speaker)
        {
            Code = code;
            Name = name;
            Size = size;
            Sha = sha;
            Licence = licence;
            Credit = credit;
            Speaker = speaker;
        }

        // Its folder on her models shelf, the name sherpa-onnx packs it under.
        internal string Folder { get { return "vits-piper-" + Name; } }

        internal string File { get { return Folder + ".tar.bz2"; } }

        internal string Url { get { return PiperVoices.Hosted + File; } }
    }

    // Her free voice is Kokoro, which speaks English, French, Spanish, Italian, Portuguese and Hindi. Her ears hear 25
    // languages and she replies in dozens, so for the rest a Piper voice can be fetched once, on its own, when they pick
    // that language (issue #211). It runs on the sherpa-onnx her free voice already ships, so there's no Piper program to
    // install. Only voices whose training data and base model are free to use are listed; each one's licence is beside it.
    internal static class PiperVoices
    {
        internal static string Hosted = "https://github.com/k2-fsa/sherpa-onnx/releases/download/tts-models/";

        // Fetched once on 29 Nov 2026 and hashed here. sherpa-onnx has re-uploaded files before, and a changed file can't pass.
        private static readonly PiperVoice[] Listed =
        {
            new PiperVoice("cs", "cs_CZ-jirka-medium", 67212775, "321aafd83dd89b3d5b2c36c5898e0710d4f472f3c191cb7f73901a89b7f8539f", "CC0", "Jirka (CC0)", null),
            new PiperVoice("nl", "nl_BE-nathalie-medium", 67226472, "c7484313abea395243e872196bc75181c07aad8120b8a61e0f6f4b3863b6a7c8", "CC0", "Nathalie (CC0)", null),
            new PiperVoice("fi", "fi_FI-harri-medium", 67205198, "a7fd608e73983c366a5e0bcd13382e6529a6749f67efc406b5a7f9021e3a8b1d", "CC0", "Harri (CC0)", null),
            new PiperVoice("de", "de_DE-thorsten-medium", 67214254, "50487d9c95fdf2191f31d2588569381063ba1591dcd4c7d4bdd30f12b2191714", "CC0", "Thorsten (CC0)", null),
            new PiperVoice("hu", "hu_HU-anna-medium", 67167701, "c67b13e57b71eca19098fe499afc35ebce8f63a0b524017c786af2025821216a", "CC0", "Anna (CC0)", null),
            new PiperVoice("lv", "lv_LV-aivars-medium", 67196173, "a0df58c9924761e201ef75d82473b90bde32c5372267e9b4c628fdd267cf2508", "CC0", "Aivars by Raivis Dejus (CC0)", null),
            new PiperVoice("pl", "pl_PL-gosia-medium", 67211182, "75bd34dcbdc4dd98d763954756b4b34b4208100497c836381542e4d73dcefa9c", "CC0", "Gosia (CC0)", null),
            new PiperVoice("ro", "ro_RO-mihai-medium", 67182137, "cfbee3cdc25cf063339f69e189f4d93cc3be6610d267567537323ced3cf87f4d", "CC0", "Mihai (CC0)", null),
            new PiperVoice("sk", "sk_SK-lili-medium", 67183092, "a00dfbca5d34733862a59d9e309f4e94a92fccc9337c2b124de9a241b604fc0d", "CC0", "Lili (CC0)", null),
            new PiperVoice("sl", "sl_SI-artur-medium", 67025668, "df805f31c4513864edebf7e287cf0b54d72788fc661ed73f88dc4e5aabc5efd5", "CC BY 4.0", "Artur by Peter Pisljar, from the ARTUR studio recordings (CC BY 4.0)", null),
            new PiperVoice("sv", "sv_SE-alma-medium", 67154700, "4ab8212595575e52595bc95c37d0b4f79450c0f00b63496346cdc5941d913edc", "CC BY 4.0", "Alma by yeagersthlm, from Spr\x00E5kbanken's NST recordings (CC BY 4.0)", null),
            new PiperVoice("ru", "ru_RU-denis-medium", 67190991, "efa4c18e0b5e32b81d1b6df36b9d312831e5d545200e27848ef926a4cd930300", "CC0", "Denis (CC0)", null),
            // The medium ukrainian_tts voice reads letters rather than espeak's sounds, and sherpa-onnx made half a second of
            // sound from a whole greeting with it, so Ukrainian gets Lada's smaller espeak voice.
            new PiperVoice("uk", "uk_UA-lada-x_low", 26520908, "7a2228f249299d19016cd6ca170bf6916f8664231bcbd9e61f447b861a039cf5", "Apache 2.0", "Lada from Yehor Smoliakov's ukrainian-tts-datasets (Apache 2.0)", null),
            new PiperVoice("ca", "ca_ES-upc_ona-medium", 67223188, "b6c50f22e13cfc72ce51c496d22b987adf6704047f6d342968197b4b0b3127a5", "CC BY-SA 3.0 ES", "Ona, from UPC's Festcat recordings (CC BY-SA 3.0 ES)", null),
            new PiperVoice("eu", "eu_ES-maider-medium", 67247291, "60493b81a7f117ea96b6efc841d7465c1d4107ea72ef553ff91f92f72fbd95c1", "CC BY 4.0", "Maider, from itzune's recordings (CC BY 4.0)", null),
            new PiperVoice("no", "no_NO-talesyntese-medium", 67194829, "dcb7c36b7222e290cca1fd4cdecb474e7fd651dc5b0d3d42c33d416a8e62018b", "CC0", "Talesyntese (CC0)", null),
            new PiperVoice("vi", "vi_VN-vais1000-medium", 67154040, "fa1367710767d36ed5cf13b4a449e20c35ffd12791c2e47c2e64142bfa55551a", "CC BY 4.0", "VAIS-1000 (CC BY 4.0)", null),
            new PiperVoice("zh", "zh_CN-chaowen-medium", 60443846, "1b69bdcf10bb6331c7f8a7591940febeb175c6bb86caa3802d96531f8e4ad211", "CC0", "Chaowen (CC0)", null),
            new PiperVoice("ne", "ne_NP-chitwan-medium", 67213467, "65fa157c090844bbe5b38c1c3e4321535f569fdbb526c08aaa2ad22c09d51279", "CC0", "Chitwan (CC0)", null),
            new PiperVoice("ur", "ur_PK-fasih-medium", 67227718, "de64e03109f3c896b7cf910db6d9ffd2703e3d665580d9a19bedbf3e0760d0e4", "MIT", "Fasih by Ihor Shevchuk (MIT)", null),
            new PiperVoice("fa", "fa_IR-ganji-medium", 67186157, "6eae2acccd1b4460159fa5acdad4bb5d2df6d64d8da3e4029dbdff4db14e7a7a", "CC0", "Ganji (CC0)", null)
        };

        private static PiperVoice[] voices = Listed;

        // The smoke test swaps in its own list, pointed at a fake server.
        internal static PiperVoice[] All { get { return voices; } set { voices = value ?? Listed; } }

        internal static PiperVoice For(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            foreach (PiperVoice voice in voices) if (voice.Code == code) return voice;
            return null;
        }

        // A language her own Kokoro voice already speaks never gets one.
        internal static PiperVoice Offered(string code) { return VoiceTongues.Knows(code) || code == "en" ? null : For(code); }

        internal static string Folder(PiperVoice voice) { return string.IsNullOrEmpty(ModelFile.Shelf) ? null : Path.Combine(ModelFile.Shelf, voice.Folder); }

        internal static bool Ready(string code)
        {
            PiperVoice voice = For(code);
            string folder = voice == null ? null : Folder(voice);
            return folder != null && ModelFile.Kind(folder) == "vits";
        }

        // One of these, on her shelf: it speaks in her free voice's pitch, speed, robot and glitch rather than a server's.
        internal static PiperVoice Owner(string folder)
        {
            string clean = ModelFile.Clean(folder).TrimEnd('\\', '/');
            foreach (PiperVoice voice in voices)
            {
                string ours = Folder(voice);
                if (ours != null && string.Equals(Path.GetFullPath(ours), Path.GetFullPath(clean), StringComparison.OrdinalIgnoreCase)) return voice;
            }
            return null;
        }

        internal static string Language(string code)
        {
            if (code == "zh") return "Chinese";
            for (int i = 0; i < Brain.Languages.GetLength(0); i++) if (Brain.Languages[i, 2] == code) return Brain.Languages[i, 1];
            return code;
        }

        internal static string Label(PiperVoice voice) { return "her " + Language(voice.Code) + " voice"; }

        // What VOICE says when it's missing. Clicking the note gets it.
        internal static string Offer(PiperVoice voice) { return "Click here to get a " + Language(voice.Code) + " voice, " + Engine.Amount(voice.Size) + "."; }

        internal static string Missing(PiperVoice voice) { return "Her free voice can't speak " + Language(voice.Code) + " yet. " + Offer(voice); }

        internal static string GetChoice(PiperVoice voice) { return "Get her " + Language(voice.Code) + " voice \x00B7 " + Engine.Amount(voice.Size); }

        internal static string RemoveChoice(PiperVoice voice) { return "Remove her " + Language(voice.Code) + " voice"; }

        internal static string Arrived(PiperVoice voice) { return "Her " + Language(voice.Code) + " voice is in: " + voice.Credit + "."; }

        internal static void Fetch(PiperVoice voice, Action<string, long, long> progress, Func<bool> stopped)
        {
            if (IntPtr.Size != 8) throw new IOException("Her " + Language(voice.Code) + " voice needs 64-bit Windows.");
            string shelf = ModelFile.Shelf;
            if (string.IsNullOrEmpty(shelf)) throw new IOException("Her voice models folder isn't set up yet.");
            Directory.CreateDirectory(shelf);
            // The archive, its unpacked copy and the voice itself can all be on disk at once.
            long needed = voice.Size * 3 + (64L << 20);
            string drive = Path.GetPathRoot(Path.GetFullPath(shelf));
            if (Room(drive) < needed) throw new IOException("Her " + Language(voice.Code) + " voice needs " + Engine.Amount(needed) + " free on " + drive.TrimEnd('\\') + ".");
            string archive = Path.Combine(shelf, voice.File);
            try
            {
                Engine.Fetch(voice.Url, archive, voice.Size, voice.Sha, Label(voice), progress, stopped);
                progress("Unpacking " + Label(voice), voice.Size, voice.Size);
                Place(voice, archive);
            }
            finally
            {
                try { if (System.IO.File.Exists(archive)) System.IO.File.Delete(archive); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        internal static Func<string, long> Room = delegate(string drive) { return new DriveInfo(drive).AvailableFreeSpace; };

        // An archive that's already here, checked against its pinned hash before anything is unpacked.
        internal static string Place(PiperVoice voice, string archive)
        {
            if (!string.Equals(Engine.Hash(archive), voice.Sha, StringComparison.OrdinalIgnoreCase)) throw new IOException(Engine.Unmatched(Label(voice)));
            string folder = ModelFile.Unpack(archive);
            if (!string.Equals(Path.GetFileName(folder), voice.Folder, StringComparison.OrdinalIgnoreCase) || ModelFile.Kind(folder) != "vits")
            {
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                throw new IOException("The download of " + Label(voice) + " held something else.");
            }
            return folder;
        }

        internal static long Remove(PiperVoice voice)
        {
            string folder = Folder(voice);
            if (folder == null || !Directory.Exists(folder)) return 0;
            ModelFile.Let(folder);
            long freed = 0;
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) freed += new FileInfo(file).Length;
            Directory.Delete(folder, true);
            return freed;
        }

        // Her free voice's sound for a line in this voice's language.
        internal static byte[] Speak(PiperVoice voice, string folder, string words)
        {
            int rate;
            short[] made = ModelFile.Speak(folder, null, voice.Speaker ?? "0", Voice.Sayable(Voice.Uncued(words)), out rate);
            if (made.Length == 0) throw new VoiceException("Her " + Language(voice.Code) + " voice sent back no sound.");
            if (rate != YourVoice.Rate) made = VoiceFx.Resample(made, rate / (double)YourVoice.Rate);
            return VoiceFx.Styled(Voice.Wave(made, YourVoice.Rate), words);
        }
    }

    internal sealed partial class Companion
    {
        private PiperVoice gettingTongue;
        private long tongueGot, tongueTotal;
        private volatile bool tongueCancel;
        // Her smoke test says whether her free voice is in, since it never downloads one.
        private bool? freeReadyTest;

        internal string GettingTongue { get { PiperVoice getting = gettingTongue; return getting == null ? null : getting.Code; } }

        // Her free voice speaks the reply: no ElevenLabs key, no voice server and not muted.
        private bool FreeSpeaks { get { return voice.Key == null && !preferences.ServerVoice && !preferences.Silent; } }

        // Picking a language her free voice can't speak says, once, that a voice for it is a click away.
        private void OfferTongueVoice()
        {
            string code = Brain.LanguageCode(Brain.Language);
            PiperVoice offered = PiperVoices.Offered(code);
            if (offered == null || PiperVoices.Ready(code) || gettingTongue != null || !FreeSpeaks || !(freeReadyTest ?? kokoro.Installed)) return;
            mainframe.VoiceOffer(PiperVoices.Missing(offered), code);
        }

        internal void GetTongueVoice(string code)
        {
            PiperVoice wanted = PiperVoices.Offered(code);
            if (wanted == null || gettingTongue != null || PiperVoices.Ready(code)) return;
            if (!(freeReadyTest ?? kokoro.Installed)) { mainframe.VoiceNote("Get her free voice first: her " + PiperVoices.Language(code) + " voice runs on it.", true); return; }
            gettingTongue = wanted;
            tongueGot = 0;
            tongueTotal = wanted.Size;
            tongueCancel = false;
            ShowInstall();
            ShowVoice(false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string problem = null;
                Action<string, long, long> progress = delegate(string text, long done, long total)
                {
                    Post(delegate { if (total > 0) { tongueGot = done; tongueTotal = total; } ShowInstall(); });
                };
                try { PiperVoices.Fetch(wanted, progress, delegate { return IsDisposed || tongueCancel; }); }
                catch (OperationCanceledException) { problem = "Cancelled."; }
                catch (Exception error) { problem = Voice.Short(error.Message, 120); }
                if (problem != null && !testing) Brain.Log("language voice", -1, problem);
                Post(delegate
                {
                    gettingTongue = null;
                    ShowInstall();
                    ShowVoice(false);
                    if (problem == null)
                    {
                        // The next line in that language finds it, and her notes about it can come up again if it ever goes.
                        Interlocked.Exchange(ref tongueNoted, 0);
                        Interlocked.Exchange(ref voiceLanguageNoted, 0);
                    }
                    mainframe.VoiceNote(problem == null ? PiperVoices.Arrived(wanted) : "Couldn't get " + PiperVoices.Label(wanted) + ": " + problem, problem != null);
                });
            });
        }

        internal void RemoveTongueVoice(string code)
        {
            PiperVoice gone = PiperVoices.For(code);
            if (gone == null || gettingTongue != null) return;
            string problem = null;
            long freed = 0;
            try { freed = PiperVoices.Remove(gone); }
            catch (IOException error) { problem = Voice.Short(error.Message); }
            catch (UnauthorizedAccessException error) { problem = Voice.Short(error.Message); }
            ShowVoice(false);
            mainframe.VoiceNote(problem != null ? "Some of " + PiperVoices.Label(gone) + " is still in use: " + problem + " Restart Capri and remove it again." : "Removed " + PiperVoices.Label(gone) + ", " + Engine.Amount(freed) + " freed.", problem != null);
        }
    }
}
