using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;

namespace CapriDesktop
{
    internal static class Chimes
    {
        internal const int Rate = ChimesShared.Rate;
        internal static readonly string[] Sets = ChimesShared.Sets;
        internal static readonly string[] Titles = ChimesShared.Titles;
        internal static readonly string[] Names = ChimesShared.Names;
        internal const int Glass = ChimesShared.Glass, Pulse = ChimesShared.Pulse, Air = ChimesShared.Air, Shard = ChimesShared.Shard, Burst = ChimesShared.Burst, Crush = ChimesShared.Crush;
        internal static readonly int[] Picked = ChimesShared.Picked;
        internal const int DefaultSet = ChimesShared.DefaultSet;
        internal const int DefaultVolume = ChimesShared.DefaultVolume;
        internal const int Gap = ChimesShared.Gap;
        internal const int Again = ChimesShared.Again;
        internal const int Echo = ChimesShared.Echo;
        internal const int After = ChimesShared.After;
        internal const string NoPulsePlayer = "Her chimes need pacat or pw-cat. Install pulseaudio-utils or pipewire-bin.";
        internal const string NoMacPlayer = "Her chimes need afplay, which comes with macOS.";

        internal static bool On { get { return ChimesShared.On; } set { ChimesShared.On = value; } }
        internal static int Volume { get { return ChimesShared.Volume; } set { ChimesShared.Volume = value; } }
        internal static int Set { get { return ChimesShared.Set; } set { ChimesShared.Set = value; } }
        internal static bool Testing, Tested;
        internal static Action BeforePlay;

        private static readonly object gate = ChimesShared.Gate;
        private static long leftUntil;
        private static int ticket, playTicket;
        private static Process current;
        private static bool warned;
        internal static int Played { get { return ChimesShared.Played; } set { ChimesShared.Played = value; } }

        internal static Func<short[], bool> Out = PlaySound;
        internal static Func<double> Left { get { return ChimesShared.Left; } set { ChimesShared.Left = value; } }
        internal static Func<long> Clock { get { return ChimesShared.Clock; } set { ChimesShared.Clock = value; } }

        static Chimes() { ChimesShared.Left = delegate { return Remaining(); }; }

        internal static bool Wanted(Chime chime) { return ChimesShared.Wanted(chime); }
        internal static void Want(Chime chime, bool on) { ChimesShared.Want(chime, on); }

        private static double Remaining()
        {
            long end = Interlocked.Read(ref leftUntil);
            long now = Clock();
            return end <= now ? 0 : (end - now) / 1000.0;
        }

        internal static bool Play(Chime chime, bool preview = false)
        {
            Action before = null;
            Func<short[], bool> output = Out;
            if (output == null || Testing && !Tested) return false;
            int mine = 0;
            short[] sound = ChimesShared.Begin(chime, preview, delegate(long now, short[] s)
            {
                mine = ++ticket;
                playTicket = mine;
                Interlocked.Exchange(ref leftUntil, now + s.Length * 1000L / Rate);
                before = BeforePlay;
            });
            if (sound == null) return false;
            try { if (before != null) before(); } catch (Exception) { }
            bool played;
            try { played = output(sound); }
            catch (Exception error) { Brain.Log("chime", -1, error.Message); played = false; }
            if (played) return true;
            lock (gate)
            {
                if (playTicket == mine)
                {
                    Interlocked.Exchange(ref leftUntil, 0);
                    ChimesShared.ClearMask(true);
                }
            }
            return false;
        }

        internal static bool Masking { get { return ChimesShared.Masking; } }

        internal static bool Holding { get { return ChimesShared.Holding; } }

        internal static bool Mask(out int which, out long since, out int body) { return ChimesShared.Mask(out which, out since, out body); }

        internal static void Reset() { ChimesShared.Reset(delegate { Interlocked.Exchange(ref leftUntil, 0); }); }

        internal static void Warm() { ChimesShared.Warm(); }

        internal static long Warmed { get { return ChimesShared.Warmed; } set { ChimesShared.Warmed = value; } }

        internal static double Gain(int volume) { return ChimesShared.Gain(volume); }

        internal static short[] Render(int set, Chime chime, int volume) { return ChimesShared.Render(set, chime, volume); }

        internal static bool Mac { get { return OperatingSystem.IsMacOS(); } }

        internal static string PlayerProblem(bool mac) { return mac ? NoMacPlayer : NoPulsePlayer; }

        internal static (string Tool, List<string> Args) Command(int rate, bool mac, string wav, Func<string, bool> onPath)
        {
            if (mac) return ("afplay", new List<string> { wav });
            bool pulse = onPath != null && onPath("pacat"), wire = onPath != null && onPath("pw-cat");
            if (!pulse && !wire) return (null, null);
            if (pulse)
                return ("pacat", new List<string> { "--playback", "--raw", "--format=s16le", "--channels=1", "--rate=" + rate, "--client-name=Capri", "--stream-name=Capri chime", "--latency-msec=40", "--process-time-msec=20" });
            return ("pw-cat", new List<string> { "--playback", "--raw", "--format=s16", "--channels=1", "--rate=" + rate, "--latency=40ms", "-P", "{ application.name = \"Capri\" media.name = \"Capri chime\" }", "-" });
        }

        private static void Note(bool mac)
        {
            if (warned) return;
            warned = true;
            Brain.Log("chime", -1, PlayerProblem(mac));
        }

        private static bool PlaySound(short[] samples)
        {
            bool mac = Mac;
            string wav = mac ? Path.Combine(Path.GetTempPath(), "capri-chime-" + Guid.NewGuid().ToString("N") + ".wav") : null;
            var command = Command(Rate, mac, wav, SpeechAudio.OnPath);
            if (command.Tool == null) { Note(mac); return false; }
            int mine = Volatile.Read(ref playTicket);
            string tool = command.Tool;
            List<string> args = command.Args;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Process process = null;
                try
                {
                    lock (gate) { if (mine != ticket) return; }
                    if (mac) File.WriteAllBytes(wav, Voice.Wave(samples, Rate));
                    var info = SpeechAudio.Start(tool, args);
                    if (!mac) info.RedirectStandardInput = true;
                    process = Process.Start(info);
                    if (process == null) { Note(mac); return; }
                    lock (gate) { if (mine != ticket) { try { process.Kill(true); } catch (Exception) { } return; } current = process; }
                    Task<string> errors = process.StandardError.ReadToEndAsync();
                    if (mac) { if (!process.WaitForExit(5000)) process.Kill(true); }
                    else
                    {
                        byte[] bytes = new byte[samples.Length * 2];
                        Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
                        process.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                        process.StandardInput.Close();
                        if (!process.WaitForExit(5000)) process.Kill(true);
                        if (process.ExitCode != 0) Brain.Log("chime", -1, "Audio playback failed: " + errors.GetAwaiter().GetResult());
                    }
                }
                catch (Exception error) { Brain.Log("chime", -1, error.Message); }
                finally
                {
                    lock (gate) { if (current == process) current = null; }
                    try { if (process != null) process.Dispose(); } catch (Exception) { }
                    if (wav != null) { try { File.Delete(wav); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
                }
            });
            return true;
        }

        internal static void Hush()
        {
            Process playing;
            lock (gate)
            {
                ticket++;
                playTicket = ticket;
                Interlocked.Exchange(ref leftUntil, 0);
                ChimesShared.ClearMask(false);
                playing = current;
                current = null;
            }
            try { if (playing != null && !playing.HasExited) playing.Kill(true); } catch (Exception) { }
        }

        internal static bool Same(short[] a, short[] b) { return ChimesShared.Same(a, b); }

        private static double Alike(short[] a, short[] b) { return ChimesShared.Alike(a, b); }

        internal static void Checks(Pet pet, Mainframe frame, List<string> checks)
        {
            List<string> table = new List<string>();
            for (int set = 0; set < Sets.Length; set++)
                for (int kind = 0; kind < 3; kind++)
                {
                    short[] full = Render(set, (Chime)kind, 100), soft = Render(set, (Chime)kind, DefaultVolume);
                    int peak = 0, softPeak = 0;
                    foreach (short sample in full) peak = Math.Max(peak, Math.Abs((int)sample));
                    foreach (short sample in soft) softPeak = Math.Max(softPeak, Math.Abs((int)sample));
                    int ms = full.Length * 1000 / Rate;
                    string name = Sets[set] + " " + Names[kind];
                    if (ms > 400 || peak >= 32000 || peak < 4000 || full[0] != 0 || full[full.Length - 1] != 0 || soft[soft.Length - 1] != 0)
                        throw new Exception("The " + name + " chime is too long, clips, is silent or clicks at an end: " + ms + " ms, peak " + peak);
                    double ratio = (double)softPeak / peak;
                    if (Math.Abs(ratio - Gain(DefaultVolume)) > 0.01) throw new Exception("The " + name + " chime's volume curve is off: " + ratio);
                    table.Add(name + " " + ms + " ms, peak " + (20 * Math.Log10(peak / 32768.0)).ToString("0.0", CultureInfo.InvariantCulture) + " dBFS");
                }
            for (int set = 0; set < Sets.Length; set++)
            {
                double alike = Alike(Render(set, Chime.Sent, 100), Render(set, Chime.Heard, 100));
                if (alike > 0.8) throw new Exception("The " + Sets[set] + " set's sent and heard chimes sound too alike: " + alike);
            }
            checks.Add("PASS her chimes: all six sets made in code, no sound files, none longer than 400 ms, none clips or starts or ends off zero, 40% is the volume curve's 12 dB down, and each set's sent and heard chimes differ (" + string.Join("; ", table.ToArray()) + ")");

            Settings fresh = new Settings();
            if (fresh.NoChimes || fresh.NoChimeSent || fresh.NoChimeHeard || fresh.NoChimeListening || fresh.ChimeVolume != 0 || fresh.ChimeSet != null)
                throw new Exception("Her chimes didn't start on Glass at 40% in new settings.");
            DataContractJsonSerializer reader = new DataContractJsonSerializer(typeof(Settings));
            Func<string, Settings> older = delegate(string text) { return (Settings)reader.ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(text))); };
            Settings legacy = older("{\"NoChimes\":true}");
            Pet.MigrateChimes(legacy);
            if (legacy.NoChimes || !legacy.NoChimeSent || !legacy.NoChimeHeard || !legacy.NoChimeListening)
                throw new Exception("Chimes off in older settings didn't become all three chimes off.");
            Settings recovered = Pet.Kept(new Settings(), Pet.Newest(new Settings { NoChimeHeard = true, ChimeVolume = 70, ChimeSet = "shard" }));
            if (!recovered.NoChimeHeard || recovered.ChimeVolume != 70 || recovered.ChimeSet != "shard")
                throw new Exception("Chimes didn't survive the older settings copy.");
            Settings kept = Pet.Kept(new Settings { ChimeVolume = 70, ChimeSet = "shard" }, Pet.Newest(new Settings { ChimeVolume = 20, ChimeSet = "glass" }));
            if (kept.ChimeVolume != 70 || kept.ChimeSet != "shard") throw new Exception("An older settings copy overwrote chimes that were already there.");
            string path = Path.Combine(Path.GetTempPath(), "capri-chime-settings-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                using (FileStream stream = File.Create(path)) reader.WriteObject(stream, new Settings { Sounds = 30, Typing = 2, ChimeVolume = 70, ChimeSet = "shard", NoChimeHeard = true });
                string notice;
                Settings saved = Pet.ReadSettings(path, out notice);
                if (notice != null || saved.Sounds != 30 || saved.Typing != 2 || saved.ChimeVolume != 70 || saved.ChimeSet != "shard" || !saved.NoChimeHeard)
                    throw new Exception("Her settings round-trip lost chimes or the sounds beside them: " + notice);
            }
            finally { try { File.Delete(path); } catch (Exception) { } }
            checks.Add("PASS chimes settings: new and older settings start on Glass at 40%, Chimes off in an older copy turns all three off, a newer copy keeps the chimes it saved, and the settings file round-trips the chimes beside Sounds and Typing sound");

            var pulse = Command(Rate, false, null, tool => true);
            var pipewire = Command(Rate, false, null, tool => tool == "pw-cat");
            var neither = Command(Rate, false, null, tool => false);
            var mac = Command(Rate, true, "/tmp/capri-chime-check.wav", tool => false);
            string pulseLine = pulse.Args == null ? "" : string.Join(" ", pulse.Args);
            string wireLine = pipewire.Args == null ? "" : string.Join(" ", pipewire.Args);
            if (pulse.Tool != "pacat" || pulseLine != "--playback --raw --format=s16le --channels=1 --rate=48000 --client-name=Capri --stream-name=Capri chime --latency-msec=40 --process-time-msec=20")
                throw new Exception("Her chimes picked the wrong PulseAudio player: " + pulse.Tool + " / " + pulseLine);
            if (pipewire.Tool != "pw-cat" || wireLine != "--playback --raw --format=s16 --channels=1 --rate=48000 --latency=40ms -P { application.name = \"Capri\" media.name = \"Capri chime\" } -")
                throw new Exception("Her chimes picked the wrong PipeWire player: " + pipewire.Tool + " / " + wireLine);
            if (neither.Tool != null) throw new Exception("Her chimes found a player that isn't there: " + neither.Tool);
            if (mac.Tool != "afplay" || mac.Args == null || mac.Args.Count != 1 || mac.Args[0] != "/tmp/capri-chime-check.wav")
                throw new Exception("Her Mac chimes picked the wrong player: " + mac.Tool);
            if (PlayerProblem(false) != "Her chimes need pacat or pw-cat. Install pulseaudio-utils or pipewire-bin." || PlayerProblem(true) != "Her chimes need afplay, which comes with macOS.")
                throw new Exception("Her chimes' missing-player message is wrong.");
            if (Mac != OperatingSystem.IsMacOS()) throw new Exception("Her chimes don't use afplay on this system: " + Mac);
            checks.Add("PASS chimes output: " + (OperatingSystem.IsMacOS() ? "she plays them through afplay on a temp wav" : "she plays them through pacat, or pw-cat on a PipeWire desktop without pulseaudio-utils") + ", and a computer with neither says exactly why instead of failing silently");

            Func<short[], bool> outWas = Out;
            Func<double> leftWas = Left;
            Func<long> clockWas = Clock;
            bool onWas = On, testingWas = Testing, testedWas = Tested;
            int volumeWas = Volume, setWas = Set;
            bool sentWas = Wanted(Chime.Sent), heardWas = Wanted(Chime.Heard), listeningWas = Wanted(Chime.Listening);
            bool noSentWas = pet.Saved.NoChimeSent, noHeardWas = pet.Saved.NoChimeHeard, noListeningWas = pet.Saved.NoChimeListening;
            int savedVolumeWas = pet.Saved.ChimeVolume;
            string savedSetWas = pet.Saved.ChimeSet;
            bool advancedWas = pet.Saved.AdvancedSettings;
            Func<Action, CancellationToken, Task<string>> listenWas = pet.Listen;
            bool silentWas = pet.Saved.Silent, nameWas = pet.Saved.ListenCapri;
            long now = 1000000;
            double ringing = 0;
            List<short[]> played = new List<short[]>();
            try
            {
                Testing = true;
                Tested = true;
                Clock = delegate { return now; };
                Left = delegate { return ringing; };
                Out = delegate(short[] sound) { played.Add(sound); return true; };
                Reset();
                pet.Saved.NoChimeSent = pet.Saved.NoChimeHeard = pet.Saved.NoChimeListening = false;
                pet.Saved.ChimeVolume = 0;
                pet.Saved.ChimeSet = null;
                pet.ShowChimes();
                frame.Sync();

                bool first = Play(Chime.Sent), twice = Play(Chime.Sent);
                now += 400;
                bool again = Play(Chime.Sent), other = Play(Chime.Heard);
                now += 100;
                bool crowded = Play(Chime.Listening);
                bool masking = Masking;
                now += played[played.Count - 1].Length * 1000L / Rate + Echo + 1;
                bool unmasked = !Masking;
                now += 2000;
                ringing = 0.2;
                bool stacked = Play(Chime.Listening);
                ringing = 0;
                bool free = Play(Chime.Listening);
                if (!first || twice || again || !other || crowded || !masking || !unmasked || stacked || !free || played.Count != 3)
                    throw new Exception("Her chimes stacked or repeated: first " + first + ", twice " + twice + ", again " + again + ", other " + other + ", crowded " + crowded + ", mask " + masking + "/" + unmasked + ", stacked " + stacked + ", free " + free);
                if (!Same(played[0], Render(Glass, Chime.Sent, 40)) || !Same(played[1], Render(Glass, Chime.Heard, 40)))
                    throw new Exception("A chime wasn't Glass at 40% out of the box.");
                checks.Add("PASS her chimes never stack or repeat fast: the same one waits 700 ms, any two 300 ms, one still ringing drops the next, and her ears' mask covers each chime and 700 ms after; Glass at 40% plays out of the box");

                now += 10000; played.Clear(); Reset();
                pet.Hear("stop");
                if (played.Count != 1 || !Same(played[0], Render(Glass, Chime.Sent, 40))) throw new Exception("A typed message didn't play Message sent once: " + played.Count);
                now += 10000; played.Clear(); Reset();
                pet.HearNotTyped("stop");
                if (played.Count != 0) throw new Exception("A dropped file played Message sent: " + played.Count);
                now += 10000; played.Clear(); Reset();
                pet.Listen = (decoding, stop) => Task.FromResult("stop");
                pet.Saved.ListenCapri = false;
                pet.Saved.Silent = true;
                pet.VoiceTurn();
                for (int i = 0; i < 500 && (pet.Listening || played.Count == 0); i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); Thread.Sleep(2); }
                if (played.Count != 1 || !Same(played[0], Render(Glass, Chime.Heard, 40))) throw new Exception("A TALK line didn't play Heard you once at its end: " + played.Count);
                pet.Talk.Dismiss();
                now += 10000; played.Clear(); Reset();
                pet.NameLineAccepted("hey capri");
                if (played.Count != 1 || !Same(played[0], Render(Glass, Chime.Listening, 40))) throw new Exception("Listen for Capri hearing its name didn't play Listening once: " + played.Count);
                now += 10000; played.Clear(); Reset();
                pet.NameLineAccepted("stop");
                if (played.Count != 1 || !Same(played[0], Render(Glass, Chime.Heard, 40))) throw new Exception("A name-listening line didn't play Heard you once: " + played.Count);
                now += 10000; played.Clear(); Reset();
                pet.NameLineAccepted("hey capri stop");
                if (played.Count != 1 || !Same(played[0], Render(Glass, Chime.Heard, 40)))
                    throw new Exception("An accepted request line with her name didn't play Heard you once: " + played.Count);
                now += 10000; played.Clear(); Reset();
                pet.NameLineAccepted("Hi, Capri!");
                if (played.Count != 1 || !Same(played[0], Render(Glass, Chime.Listening, 40)))
                    throw new Exception("A name-only greeting did not play Listening.");
                var originalCulture = CultureInfo.CurrentCulture;
                try
                {
                    foreach (var (locale, line) in new[] { ("tr-TR", "CAPRI"), ("en-US", "Capr\u0131!") })
                    {
                        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(locale);
                        if (!NameListeningText.NameAlone(line))
                            throw new Exception("Name-only classification differs from Python: " + locale + " / " + line);
                    }
            if (!NameListeningText.NameAlone("OK, Capri!")
                || NameListeningText.NameAlone("Hí, Capri!"))
                throw new Exception("Name-only classification differs from Python for Kelvin or accented text.");
                }
                finally { CultureInfo.CurrentCulture = originalCulture; }
                now += 10000; played.Clear(); Reset();
                typeof(Pet).GetMethod("SendFirstJob", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(pet, new object[] { "stop" });
                if (played.Count != 0)
                    throw new Exception("A canned onboarding choice played Message sent.");
                if (!NameListeningText.Named("hey capri") || NameListeningText.Named("stop")) throw new Exception("Her name check missed the name or found one that wasn't there.");
                checks.Add("PASS chimes play on their events: a typed message plays Message sent, a dropped file and a canned onboarding choice play none, a TALK line plays Heard you as it ends, Listen for Capri hearing her name on its own plays Listening, and an accepted request line plays Heard you");

                now += 10000; played.Clear(); Reset(); ringing = 0;
                MethodInfo stateMethod = typeof(Pet).GetMethod("NameState", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(bool?) }, null);
                FieldInfo earsField = typeof(Pet).GetField("nameEars", BindingFlags.Instance | BindingFlags.NonPublic);
                object earsWas = earsField.GetValue(pet);
                Func<short[], bool> collected = Out;
                var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var ears = new OwnedNameEars((_, _) =>
                {
                    release.Task.GetAwaiter().GetResult();
                    throw new OperationCanceledException();
                });
                var initial = new NameListeningState("chime-check", "check-node", "check-fingerprint", false, false, false);
                var pending = new NameTranscript("hey capri", 1, 1, null, "check-line");
                Task listener = null;
                try
                {
                    earsField.SetValue(pet, ears);
                    listener = ears.Start("unused", "unused", initial, null, null, null);
                    bool currentAtOutput = false;
                    Out = sound =>
                    {
                        currentAtOutput = ears.IsCurrent(pending);
                        return collected(sound);
                    };
                    if (!Play(Chime.Listening) || !currentAtOutput)
                        throw new Exception("A chime gated the name listener with Listen for Capri off.");
                    now += 10000; played.Clear(); Reset();
                    pet.Saved.ListenCapri = true;
                    if (!Play(Chime.Listening) || currentAtOutput)
                        throw new Exception("A chime didn't revoke the pending name transcript before output.");
                    var masked = (NameListeningState)stateMethod.Invoke(pet, new object[] { (bool?)false });
                    if (!masked.Speaking) throw new Exception("A chime didn't pause her name listening: " + masked);
                    now += played[played.Count - 1].Length * 1000L / Rate + Echo + 1;
                    var clear = (NameListeningState)stateMethod.Invoke(pet, new object[] { (bool?)false });
                    if (Masking || clear.Speaking && !SpeechAudio.MicrophoneHeld) throw new Exception("A chime kept her name listening paused after its mask: " + clear);
                    ears.Update(initial);
                    if (ears.IsCurrent(pending)) throw new Exception("A pending name transcript became current again after a chime.");
                }
                finally
                {
                    Out = collected;
                    pet.Saved.ListenCapri = false;
                    earsField.SetValue(pet, earsWas);
                    ears.Stop();
                    release.SetResult();
                    if (listener != null && !listener.Wait(TimeSpan.FromSeconds(3)))
                        throw new Exception("The chime check's idle listener didn't stop.");
                }
                checks.Add("PASS chimes stay out of her ears: before a chime plays she revokes the name listener's in-flight transcript, her name listening reports Speaking for the chime and 700 ms after, then comes back, so the chime is never transcribed");

                string help = SelfKnow.Matching("how do I turn off the chimes?") ?? "";
                if (!help.Contains("Mainframe > Settings > VOICE") || !help.Contains("when a TALK line ends") || !help.Contains("when Listen for Capri accepts a request line") || !help.Contains("a line that is just her name") || !help.Contains("not when her microphone opens") || !help.Contains("settings tool doesn't change") || help.Contains("on a call") || help.Contains("Ask her"))
                    throw new Exception("Her chimes help is missing, wrong about which Listen for Capri lines play Heard you or Listening, or claims more than this build does: " + help);
                checks.Add("PASS chimes help: it names the rows, says Heard you plays when a TALK line ends and on an accepted Listen for Capri request line, says Listening plays on a line that is just her name rather than when the mic opens, and doesn't claim her settings tool changes them or that calls behave as on Windows");

                pet.SetAdvancedSettings(true);
                frame.ShowSettings(true);
                frame.Sync();
                foreach (string label in new[] { "Sound set", "Chime volume", "Message sent", "Heard you", "Listening" })
                    if (frame.Row(label) == null || !frame.Row(label).IsVisible) throw new Exception("SOUNDS lost its row: " + label);
                if (frame.Overlap() != null || frame.Outside() != null || frame.TextFits() != null)
                    throw new Exception("The chime rows overlap or run past Settings: " + (frame.Overlap() ?? frame.Outside() ?? frame.TextFits()));
                pet.SetChime(Chime.Sent, true); pet.SetChime(Chime.Heard, true); pet.SetChime(Chime.Listening, true);
                pet.SetChimeVolume(40); pet.SetChimeSet(Glass); frame.Sync();
                if (frame.ChimesStatus != "on | 40% | sent heard listening | enabled") throw new Exception("SOUNDS didn't show her chimes on at 40%: " + frame.ChimesStatus);
                frame.Change("Message sent", 0); frame.Change("Heard you", 0); frame.Change("Listening", 0);
                if (frame.ChimesStatus != "off | 40% |  | disabled" || pet.ChimesOn) throw new Exception("All three chimes off didn't silence them or grey the rows: " + frame.ChimesStatus);
                frame.Change("Heard you", 1);
                if (frame.ChimesStatus != "on | 40% | heard | enabled" || !pet.ChimeOn(Chime.Heard)) throw new Exception("Heard you's switch didn't work on its own: " + frame.ChimesStatus);
                frame.Change("Chime volume", 8);
                if (pet.ChimeVolume != 90 || pet.Saved.ChimeVolume != 90 || frame.Value("Chime volume") != "90%") throw new Exception("Chime volume didn't move or save: " + frame.Value("Chime volume"));
                for (int i = 0; i < Picked.Length; i++)
                {
                    now += 10000; played.Clear(); Reset();
                    frame.Change("Sound set", i);
                    if (pet.ChimeSet != Picked[i] || ((NeonPicker)frame.Row("Sound set")).Selected != i) throw new Exception("Sound set didn't pick " + Titles[Picked[i]]);
                    if (played.Count != 1 || !Same(played[0], Render(Picked[i], Chime.Heard, pet.ChimeVolume))) throw new Exception("Sound set's " + Titles[Picked[i]] + " preview didn't play once: " + played.Count);
                }
                string accessible = AutomationProperties.GetName(frame.Row("Message sent"));
                if (accessible != "Message sent. A soft rising tick when your typed message goes to her") throw new Exception("Message sent lost its Windows accessible name: " + accessible);
                if ((ToolTip.GetTip(frame.Row("Sound set")) as string) != "Which set of chimes she plays" || (ToolTip.GetTip(frame.Row("Chime volume")) as string) != "How loud her chimes are")
                    throw new Exception("Sound set or Chime volume lost its Windows hint.");
                if (AutomationProperties.GetName(frame.Row("Sound set")) != "Which set of chimes she plays"
                    || AutomationProperties.GetName(frame.Row("Chime volume")) != "How loud her chimes are")
                    throw new Exception("Chime controls changed their Windows accessible names.");
                pet.SetAdvancedSettings(false);
                frame.ShowSettings(true);
                frame.Sync();
                foreach (string label in new[] { "Sound set", "Chime volume", "Message sent", "Heard you", "Listening" })
                    if (!frame.Row(label).IsVisible) throw new Exception("SOUNDS lost its row in Simple Settings: " + label);
                if (frame.Overlap() != null || frame.Outside() != null || frame.TextFits() != null)
                    throw new Exception("The chime rows overlap or run past Simple Settings: " + (frame.Overlap() ?? frame.Outside() ?? frame.TextFits()));
                checks.Add("PASS SOUNDS in Mainframe: Sound set, Chime volume, Message sent, Heard you and Listening sit in the VOICE section with Windows' exact names, hints and accessible names; all three off silences and greys them, each switch works alone, volume runs 10% to 100%, and every set previews its heard chime");
            }
            finally
            {
                Out = outWas;
                Left = leftWas;
                Clock = clockWas;
                On = onWas;
                Testing = testingWas;
                Tested = testedWas;
                Volume = volumeWas;
                Set = setWas;
                Want(Chime.Sent, sentWas);
                Want(Chime.Heard, heardWas);
                Want(Chime.Listening, listeningWas);
                pet.Saved.NoChimeSent = noSentWas;
                pet.Saved.NoChimeHeard = noHeardWas;
                pet.Saved.NoChimeListening = noListeningWas;
                pet.Saved.ChimeVolume = savedVolumeWas;
                pet.Saved.ChimeSet = savedSetWas;
                pet.SetAdvancedSettings(advancedWas);
                pet.Listen = listenWas;
                pet.Saved.Silent = silentWas;
                pet.Saved.ListenCapri = nameWas;
                pet.ShowChimes();
                pet.Talk.Dismiss();
                frame.Sync();
            }
        }
    }
}
