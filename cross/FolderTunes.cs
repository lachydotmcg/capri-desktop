using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace CapriDesktop
{
    internal static class FolderTunes
    {
        private static readonly object gate = new object();
        private static Process player;
        private static string playing, socket;
        private static bool paused;
        private static double length, loud = 0.7;
        private static readonly Stopwatch clock = new Stopwatch();

        internal static bool Silent;
        internal static Func<string, string> Find = Which;

        internal static string Playing { get { lock (gate) return playing; } }

        private static string Which(string name)
        {
            foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "/usr/bin:/bin").Split(':'))
            {
                if (folder.Length == 0) continue;
                string path = Path.Combine(folder, name);
                if (File.Exists(path)) return path;
            }
            return null;
        }

        internal static string Player
        {
            get
            {
                if (OperatingSystem.IsMacOS() && File.Exists("/usr/bin/afplay")) return "/usr/bin/afplay";
                return Find("mpv") ?? Find("ffplay");
            }
        }

        internal static bool Start(string file)
        {
            Stop();
            string tool = Player;
            if (tool == null || !File.Exists(file)) return false;
            double want = Loudness;
            ProcessStartInfo start = new ProcessStartInfo(tool) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            string name = Path.GetFileName(tool);
            string ipc = null;
            if (name == "mpv")
            {
                ipc = Path.Combine(Path.GetTempPath(), "capri-tunes-" + Environment.ProcessId + ".sock");
                foreach (string arg in new[] { "--no-video", "--no-terminal", "--really-quiet", "--no-config", "--volume=" + Percent(want), "--input-ipc-server=" + ipc }) start.ArgumentList.Add(arg);
                if (Silent) start.ArgumentList.Add("--ao=null");
                start.ArgumentList.Add("--");
            }
            else if (name == "ffplay")
            {
                foreach (string arg in new[] { "-nodisp", "-autoexit", "-loglevel", "quiet", "-volume", Percent(want).ToString(CultureInfo.InvariantCulture) }) start.ArgumentList.Add(arg);
                if (Silent) start.Environment["SDL_AUDIODRIVER"] = "dummy";
            }
            else
            {
                start.ArgumentList.Add("-v");
                start.ArgumentList.Add((Silent ? 0 : want).ToString("0.00", CultureInfo.InvariantCulture));
            }
            start.ArgumentList.Add(file);
            Process opened;
            try { opened = Process.Start(start); }
            catch (Exception) { return false; }
            if (opened == null) return false;
            try { opened.StandardInput.Close(); } catch (Exception) { }
            opened.OutputDataReceived += delegate { };
            opened.ErrorDataReceived += delegate { };
            try { opened.BeginOutputReadLine(); opened.BeginErrorReadLine(); } catch (Exception) { }
            if (opened.WaitForExit(400) && opened.ExitCode != 0) { opened.Dispose(); return false; }
            lock (gate)
            {
                player = opened;
                playing = file;
                socket = ipc;
                paused = false;
                length = 0;
                clock.Restart();
            }
            ThreadPool.QueueUserWorkItem(delegate { double found = Measure(file); lock (gate) if (playing == file) length = found; });
            return true;
        }

        private static int Percent(double level) { return (int)Math.Round(Math.Clamp(level, 0, 1) * 100); }

        private static double Measure(string file)
        {
            string probe = Find("ffprobe");
            if (probe == null) return 0;
            try
            {
                ProcessStartInfo start = new ProcessStartInfo(probe) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                foreach (string arg in new[] { "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", file }) start.ArgumentList.Add(arg);
                using (Process run = Process.Start(start))
                {
                    if (run == null) return 0;
                    string said = run.StandardOutput.ReadToEnd();
                    if (!run.WaitForExit(5000)) { try { run.Kill(); } catch (Exception) { } return 0; }
                    double seconds;
                    return double.TryParse(said.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) && double.IsFinite(seconds) ? Math.Max(0, seconds) : 0;
                }
            }
            catch (Exception) { return 0; }
        }

        private static bool Signal(Process target, string which)
        {
            try
            {
                using (Process sent = Process.Start(new ProcessStartInfo("kill") { UseShellExecute = false, ArgumentList = { "-" + which, target.Id.ToString(CultureInfo.InvariantCulture) }, CreateNoWindow = true }))
                    return sent != null && sent.WaitForExit(2000) && sent.ExitCode == 0;
            }
            catch (Exception) { return false; }
        }

        internal static double At
        {
            get
            {
                lock (gate)
                {
                    if (playing == null) return 0;
                    double at = clock.Elapsed.TotalSeconds;
                    return length > 0 ? Math.Min(at, length) : at;
                }
            }
        }

        internal static double Seconds { get { lock (gate) return length; } }

        internal static void Stop()
        {
            Process ending;
            bool wasPaused;
            lock (gate)
            {
                ending = player;
                wasPaused = paused;
                player = null;
                playing = null;
                paused = false;
                socket = null;
                clock.Reset();
            }
            if (ending == null) return;
            try
            {
                if (!ending.HasExited)
                {
                    if (wasPaused) Signal(ending, "CONT");
                    ending.Kill();
                    ending.WaitForExit(2000);
                }
            }
            catch (Exception) { }
            ending.Dispose();
        }

        internal static double Loudness
        {
            get { lock (gate) return loud; }
            set
            {
                double want = Math.Clamp(value, 0, 1);
                string ipc;
                lock (gate) { loud = want; ipc = socket; }
                if (ipc != null) Send(ipc, "{\"command\":[\"set_property\",\"volume\"," + Percent(want).ToString(CultureInfo.InvariantCulture) + "]}\n");
            }
        }

        private static void Send(string ipc, string line)
        {
            try
            {
                using (Socket talk = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified))
                {
                    talk.Connect(new UnixDomainSocketEndPoint(ipc));
                    talk.Send(Encoding.UTF8.GetBytes(line));
                }
            }
            catch (Exception) { }
        }

        internal static void Pause()
        {
            Process target;
            lock (gate) { target = player; if (target == null || paused) return; }
            if (!Signal(target, "STOP")) return;
            lock (gate) if (player == target) { paused = true; clock.Stop(); }
        }

        internal static void Resume()
        {
            Process target;
            lock (gate) { target = player; if (target == null || !paused) return; }
            if (!Signal(target, "CONT")) return;
            lock (gate) if (player == target) { paused = false; clock.Start(); }
        }

        internal static bool Paused { get { lock (gate) return playing != null && paused && !Ended; } }

        private static bool Ended
        {
            get
            {
                try { return player == null || player.HasExited; }
                catch (Exception) { return true; }
            }
        }

        internal static string Mode
        {
            get
            {
                lock (gate)
                {
                    if (playing == null) return "";
                    if (Ended) return "stopped";
                    return paused ? "paused" : "playing";
                }
            }
        }

        internal static bool Busy { get { return Mode == "playing"; } }
    }
}
