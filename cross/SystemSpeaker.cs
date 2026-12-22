using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CapriDesktop
{
    internal sealed class SystemSpeaker : ISpeaker
    {
        internal const string Say = "/usr/bin/say";
        internal const string Espeak = "espeak-ng";
        internal const int Rate = 22050;
        internal string Tool;
        internal string Scratch;
        internal bool OnMac = OperatingSystem.IsMacOS();
        internal Func<string> Language;
        internal int Patience = 30000;
        internal long Biggest = 32 << 20;
        private static readonly Regex MacRow = new Regex(@"^(.+?)\s+([a-z]{2,3})[_-][A-Za-z0-9]+\s+#", RegexOptions.None, TimeSpan.FromSeconds(1));

        public string Name { get { return "System voice"; } }
        public bool Ready { get { return Found() != null; } }

        internal string Label { get { return Ready ? Name : Name + " (" + (OnMac ? "needs macOS's own say program" : "needs the espeak-ng package") + ")"; } }

        internal static string Missing(bool mac)
        {
            return mac ? "Her system voice needs macOS's own say program, and this Mac doesn't have it."
                : "Her system voice needs the espeak-ng package. Install it with your package manager, then pick System voice again.";
        }

        private string Found()
        {
            if (Tool != null) return File.Exists(Tool) ? Tool : null;
            if (OnMac) return File.Exists(Say) ? Say : null;
            foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':'))
            {
                if (folder.Length == 0 || !Path.IsPathFullyQualified(folder)) continue;
                string path = Path.Combine(folder, Espeak);
                try { if (File.Exists(path) && (File.GetUnixFileMode(path) & UnixFileMode.UserExecute) != 0) return path; }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
            }
            return null;
        }

        public byte[] Speak(string text)
        {
            string said = Voice.Sayable(text);
            if (said.Length == 0) throw new VoiceException("There was nothing for the system voice to say.");
            string program = Found();
            if (program == null) throw new VoiceException(Missing(OnMac));
            string code = Code();
            return OnMac ? SpeakMac(program, said, code) : SpeakLinux(program, said, code);
        }

        private string Code()
        {
            Func<string> language = Language;
            string code = language == null ? null : (language() ?? "").Trim().ToLowerInvariant();
            return code != null && Regex.IsMatch(code, "^[a-z]{2,3}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && code != "en" ? code : null;
        }

        private byte[] SpeakLinux(string program, string said, string code)
        {
            string voice = null;
            if (code != null && Offers(Listing(program, new[] { "--voices=" + code }), code)) voice = code;
            return Sound(Run(program, EspeakArguments(voice), said, Patience, Biggest));
        }

        private byte[] SpeakMac(string program, string said, string code)
        {
            string voice = code == null ? null : MacVoice(Listing(program, new[] { "-v", "?" }), code);
            string root = Scratch ?? Path.GetTempPath();
            Directory.CreateDirectory(root);
            string folder = Path.Combine(root, "capri-say-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            try
            {
                string file = Path.Combine(folder, "voice.wav");
                Run(program, SayArguments(voice, file), said, Patience, 65536);
                FileInfo made = new FileInfo(file);
                if (!made.Exists || made.Length == 0) throw new VoiceException("The system voice made no sound.");
                if (made.Length > Biggest) throw new VoiceException("The system voice made more sound than one line needs.");
                return Sound(File.ReadAllBytes(file));
            }
            finally
            {
                try { Directory.Delete(folder, true); }
                catch (IOException error) { Brain.Log("system voice", -1, "Couldn't remove " + folder + ": " + error.Message); }
                catch (UnauthorizedAccessException error) { Brain.Log("system voice", -1, "Couldn't remove " + folder + ": " + error.Message); }
            }
        }

        private string Listing(string program, IList<string> args)
        {
            try { return Encoding.UTF8.GetString(Run(program, args, null, Math.Min(Patience, 5000), 1 << 20)); }
            catch (VoiceException) { return null; }
        }

        internal static List<string> EspeakArguments(string voice)
        {
            List<string> args = new List<string> { "--stdout" };
            if (voice != null) { args.Add("-v"); args.Add(voice); }
            return args;
        }

        internal static List<string> SayArguments(string voice, string file)
        {
            List<string> args = new List<string>();
            if (voice != null) { args.Add("-v"); args.Add(voice); }
            args.Add("-o"); args.Add(file);
            args.Add("--data-format=LEI16@" + Rate);
            args.Add("-f"); args.Add("-");
            return args;
        }

        internal static bool Offers(string listing, string code)
        {
            if (listing == null || string.IsNullOrEmpty(code)) return false;
            string[] rows = listing.Split('\n');
            for (int i = 1; i < rows.Length; i++)
            {
                string[] columns = rows[i].Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (columns.Length < 2) continue;
                if (columns[1] == code || columns[1].StartsWith(code + "-", StringComparison.Ordinal) || rows[i].Contains("(" + code + " ")) return true;
            }
            return false;
        }

        internal static string MacVoice(string listing, string code)
        {
            if (string.IsNullOrEmpty(listing) || string.IsNullOrEmpty(code)) return null;
            string want = code == "no" ? "nb" : code;
            foreach (string row in listing.Split('\n'))
            {
                Match found;
                try { found = MacRow.Match(row); }
                catch (RegexMatchTimeoutException) { continue; }
                if (found.Success && (found.Groups[2].Value == want || found.Groups[2].Value == code)) return found.Groups[1].Value.Trim();
            }
            return null;
        }

        internal static byte[] Sound(byte[] reply)
        {
            if (reply == null || reply.Length == 0) throw new VoiceException("The system voice made no sound.");
            int rate;
            short[] samples = LocalSpeaker.Pcm16(reply, out rate);
            if (samples == null) throw new VoiceException("Capri can't read the sound the system voice made.");
            if (samples.Length == 0) throw new VoiceException("The system voice made no sound.");
            return Voice.Wave(samples, rate);
        }

        internal static byte[] Run(string program, IList<string> args, string input, int patience, long limit)
        {
            ProcessStartInfo start = new ProcessStartInfo(program) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            foreach (string arg in args) start.ArgumentList.Add(arg);
            Process process;
            try { process = Process.Start(start); }
            catch (Win32Exception) { throw new VoiceException("The system voice couldn't start."); }
            if (process == null) throw new VoiceException("The system voice couldn't start.");
            using (process)
            {
                Stopwatch clock = Stopwatch.StartNew();
                Task<bool> feed = Task.Run(() => Feed(process, input));
                Task<byte[]> sound = Task.Run(() => Collect(process, limit));
                Task quiet = Task.Run(() => Drain(process));
                bool finished = process.WaitForExit(patience);
                if (finished) finished = Task.WaitAll(new Task[] { feed, sound, quiet }, (int)Math.Max(1000, patience - clock.ElapsedMilliseconds));
                if (!finished)
                {
                    Stop(process);
                    Task.WaitAll(new Task[] { feed, sound, quiet }, 2000);
                    if (sound.IsCompletedSuccessfully && sound.Result == null) throw new VoiceException("The system voice made more sound than one line needs.");
                    throw new VoiceException("The system voice took over " + Math.Max(1, patience / 1000) + " s to answer.");
                }
                if (sound.Result == null) throw new VoiceException("The system voice made more sound than one line needs.");
                if (process.ExitCode != 0) throw new VoiceException("The system voice stopped with an error (exit " + process.ExitCode + ").");
                return sound.Result;
            }
        }

        private static bool Feed(Process process, string input)
        {
            try
            {
                if (input != null)
                {
                    byte[] bytes = new UTF8Encoding(false).GetBytes(input);
                    process.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                    process.StandardInput.BaseStream.Flush();
                }
                process.StandardInput.Close();
                return true;
            }
            catch (IOException) { return false; }
        }

        private static byte[] Collect(Process process, long limit)
        {
            using (MemoryStream copy = new MemoryStream())
            {
                byte[] chunk = new byte[81920];
                Stream stream = process.StandardOutput.BaseStream;
                int got;
                try
                {
                    while ((got = stream.Read(chunk, 0, chunk.Length)) > 0)
                    {
                        if (copy.Length + got > limit) { Stop(process); return null; }
                        copy.Write(chunk, 0, got);
                    }
                }
                catch (IOException) { return copy.ToArray(); }
                return copy.ToArray();
            }
        }

        private static bool Drain(Process process)
        {
            byte[] chunk = new byte[4096];
            Stream stream = process.StandardError.BaseStream;
            try
            {
                while (stream.Read(chunk, 0, chunk.Length) > 0) { }
                return true;
            }
            catch (IOException) { return false; }
        }

        private static bool Stop(Process process)
        {
            try { process.Kill(true); return true; }
            catch (InvalidOperationException) { return false; }
            catch (Win32Exception) { return false; }
        }

        internal static void Checks(List<string> checks)
        {
            string[] shipped = { Speakers.ElevenLabs, Speakers.Fish, Speakers.OpenAi, Speakers.Local, Speakers.Owned, Speakers.SystemVoice, Speakers.Off };
            if (Speakers.Known("system") != Speakers.SystemVoice || Speakers.Known(null) != Speakers.ElevenLabs || !string.Join(",", Speakers.Pickable).Equals(string.Join(",", shipped))
                || Speakers.PickName(Speakers.SystemVoice, "a", "b") != "System voice" || Speakers.ShortName(Speakers.SystemVoice, "a", "b") != "System voice")
                throw new Exception("The system voice isn't in her voice menu the way the others are.");
            SystemSpeaker gone = new SystemSpeaker { Tool = Path.Combine(Path.GetTempPath(), "capri-no-such-voice") };
            SystemSpeaker linux = new SystemSpeaker { Tool = gone.Tool, OnMac = false }, mac = new SystemSpeaker { Tool = gone.Tool, OnMac = true };
            if (gone.Ready || linux.Label != "System voice (needs the espeak-ng package)" || !mac.Label.StartsWith("System voice (") || !Missing(false).Contains("espeak-ng package") || !Missing(true).Contains("say"))
                throw new Exception("The system voice didn't say what it still needs.");
            string problem = null;
            try { linux.Speak("Hello."); }
            catch (VoiceException error) { problem = error.Message; }
            if (problem == null || !problem.Contains("espeak-ng")) throw new Exception("The system voice didn't give a plain message when its program was missing.");
            string[] linuxArgs = EspeakArguments("fr").ToArray(), macArgs = SayArguments("Thomas", "/tmp/one.wav").ToArray();
            if (string.Join(" ", linuxArgs) != "--stdout -v fr" || string.Join(" ", EspeakArguments(null)) != "--stdout" || string.Join(" ", macArgs) != "-v Thomas -o /tmp/one.wav --data-format=LEI16@22050 -f -")
                throw new Exception("The system voice's program arguments changed.");
            if (MacVoice("Alex   en_US   # Hi\nThomas   fr_FR   # Salut\n", "fr") != "Thomas" || MacVoice("Alex   en_US   # Hi\n", "fr") != null || !Offers("Pty Language\n 5  fr-fr  --/M  French  roa/fr  (fr 5)\n", "fr") || Offers("Pty Language\n", "fr"))
                throw new Exception("The system voice picked the wrong voice for her language.");
            short[] samples = new short[2205];
            byte[] streamed = Voice.Wave(samples, Rate);
            BitConverter.GetBytes(0x7FFFF024).CopyTo(streamed, 4);
            BitConverter.GetBytes(0x7FFFF000).CopyTo(streamed, 40);
            byte[] fixedUp = Sound(streamed);
            if (BitConverter.ToInt32(fixedUp, 4) != fixedUp.Length - 8 || BitConverter.ToInt32(fixedUp, 40) != samples.Length * 2)
                throw new Exception("The system voice's streamed WAV wasn't made into a proper one.");
            checks.Add("PASS system voice: it joins her voice menu as System voice, is never picked for her, says what it still needs, runs say or espeak-ng with no shell and her words on standard input (only checked in code on a Mac)");
        }
    }
}
