using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace CapriDesktop
{
    internal sealed class ClipBuffer : IDisposable
    {
        internal const int History = 120;
        internal const int Piece = 2;
        private readonly object gate = new object();
        private readonly object saving = new object();
        private readonly AutoResetEvent changed = new AutoResetEvent(false);
        private readonly string pieces;
        private Thread pump;
        private Process recorder;
        private bool enabled, disposed;
        private string game, lastGame, problem;
        private DateTime gameGone = DateTime.MaxValue;
        private ClipSettings settings = new ClipSettings();

        internal static bool Silent;
        internal Func<string> Game = delegate { return Hands.GameOpen == null ? null : Hands.GameOpen(); };
        internal Func<string, string> Find = Which;
        internal Action<string, double, string> Saved;

        internal static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Capri Clips"); } }

        internal ClipBuffer(string scratch = null)
        {
            pieces = scratch ?? Path.Combine(Path.GetTempPath(), "capri-clips-" + Environment.ProcessId);
        }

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

        internal void Configure(ClipSettings chosen)
        {
            bool restart;
            lock (gate) { restart = !settings.Same(chosen); settings = chosen; }
            if (restart) { StopRecorder(); changed.Set(); }
        }

        internal ClipSettings Settings { get { lock (gate) return settings; } }
        internal bool Enabled { get { lock (gate) return enabled; } }
        internal bool Recording { get { lock (gate) return recorder != null && !Exited(recorder); } }
        internal string Problem { get { lock (gate) return problem; } }
        internal string Watching { get { lock (gate) return game; } }

        internal string Recorder
        {
            get
            {
                if (OperatingSystem.IsLinux() && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")) && Find("wf-recorder") != null && Find("ffmpeg") != null) return "wf-recorder";
                if (Find("ffmpeg") == null) return null;
                if (OperatingSystem.IsMacOS()) return "ffmpeg";
                return string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) ? null : "ffmpeg";
            }
        }

        internal void Enable(bool on)
        {
            lock (gate)
            {
                if (disposed) return;
                enabled = on;
                if (on && pump == null)
                {
                    pump = new Thread(Pump) { IsBackground = true, Name = "Capri clip buffer", Priority = ThreadPriority.BelowNormal };
                    pump.Start();
                }
            }
            if (!on) { StopRecorder(); Clear(); lock (gate) { game = null; lastGame = null; } }
            changed.Set();
        }

        private void Pump()
        {
            while (true)
            {
                lock (gate) if (disposed) return;
                try { Look(); }
                catch (Exception error) { lock (gate) problem = error.Message; }
                changed.WaitOne(2000);
            }
        }

        private void Look()
        {
            if (!Enabled) { StopRecorder(); return; }
            string front = null;
            try { front = Game(); } catch (Exception) { }
            DateTime now = DateTime.UtcNow;
            lock (gate)
            {
                if (front != null) { game = front; lastGame = front; gameGone = DateTime.MaxValue; }
                else if (game != null && gameGone == DateTime.MaxValue) gameGone = now;
                else if (game != null && (now - gameGone).TotalSeconds > 10) game = null;
            }
            if (Watching == null) { StopRecorder(); return; }
            if (!Recording) StartRecorder();
        }

        private static string Quote(string text) { return "'" + text.Replace("'", "'\\''") + "'"; }

        private string Sound()
        {
            if (Silent || OperatingSystem.IsMacOS() || Find("pactl") == null) return null;
            try
            {
                ProcessStartInfo ask = new ProcessStartInfo("pactl") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                ask.ArgumentList.Add("get-default-sink");
                using (Process run = Process.Start(ask))
                {
                    if (run == null) return null;
                    string sink = run.StandardOutput.ReadToEnd().Trim();
                    if (!run.WaitForExit(2000) || run.ExitCode != 0 || sink.Length == 0) return null;
                    return sink + ".monitor";
                }
            }
            catch (Exception) { return null; }
        }

        private static string Output()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HYPRLAND_INSTANCE_SIGNATURE"))) return null;
            try
            {
                ProcessStartInfo ask = new ProcessStartInfo("hyprctl") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                foreach (string arg in new[] { "-j", "activeworkspace" }) ask.ArgumentList.Add(arg);
                using (Process run = Process.Start(ask))
                {
                    if (run == null) return null;
                    string said = run.StandardOutput.ReadToEnd();
                    if (!run.WaitForExit(2000)) return null;
                    System.Text.RegularExpressions.Match found = System.Text.RegularExpressions.Regex.Match(said, "\"monitor\"\\s*:\\s*\"([^\"]+)\"");
                    return found.Success ? found.Groups[1].Value : null;
                }
            }
            catch (Exception) { return null; }
        }

        internal string Command(ClipSettings chosen, string kind, string sound, string output)
        {
            int keep = History / Piece + 2;
            int tall = chosen.Resolution == 0 ? 1080 : chosen.Resolution;
            int bits = chosen.Mbps == 0 ? 8000000 : chosen.Mbps * 1000000;
            string scale = "scale=-2:'min(" + tall + ",ih)'";
            string segments = "-f segment -segment_time " + Piece + " -segment_wrap " + keep + " -reset_timestamps 1 " + Quote(Path.Combine(pieces, "piece%03d.ts"));
            string bitrate = bits.ToString(CultureInfo.InvariantCulture);
            if (kind == "wf-recorder")
            {
                StringBuilder wf = new StringBuilder(Quote(Find("wf-recorder")) + " -y -r " + chosen.Fps + " -c libx264 -p preset=veryfast -p tune=zerolatency -p b=" + bitrate + " -F " + Quote(scale + ",format=yuv420p"));
                if (output != null) wf.Append(" -o ").Append(Quote(output));
                if (sound != null) wf.Append(" --audio=").Append(Quote(sound));
                wf.Append(" -m mpegts -f /dev/stdout");
                return wf + " 2>/dev/null | " + Quote(Find("ffmpeg")) + " -loglevel error -f mpegts -i - -c copy " + segments;
            }
            string grab = OperatingSystem.IsMacOS()
                ? "-f avfoundation -capture_cursor 1 -framerate " + chosen.Fps + " -i " + Quote("Capture screen 0:none")
                : "-f x11grab -framerate " + chosen.Fps + " -i " + Quote(Environment.GetEnvironmentVariable("DISPLAY") ?? ":0");
            return Quote(Find("ffmpeg")) + " -loglevel error -nostdin -y " + grab + (sound == null ? "" : " -f pulse -i " + Quote(sound)) + " -vf " + Quote(scale + ",format=yuv420p") + " -c:v libx264 -preset veryfast -tune zerolatency -g " + chosen.Fps * Piece + " -b:v " + bitrate + (sound == null ? "" : " -c:a aac -b:a 160k") + " " + segments;
        }

        private void StartRecorder()
        {
            string kind = Recorder;
            if (kind == null) { lock (gate) problem = "I need ffmpeg, plus wf-recorder on Wayland, to clip your games."; return; }
            ClipSettings chosen = Settings;
            Directory.CreateDirectory(pieces);
            string line = Command(chosen, kind, Sound(), kind == "wf-recorder" ? Output() : null);
            ProcessStartInfo start = new ProcessStartInfo(Find("setsid") ?? "/bin/sh") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            if (start.FileName != "/bin/sh") start.ArgumentList.Add("/bin/sh");
            start.ArgumentList.Add("-c");
            start.ArgumentList.Add("exec 0</dev/null; " + line);
            Process opened = Process.Start(start);
            if (opened == null) { lock (gate) problem = "Couldn't start the clip recorder."; return; }
            opened.OutputDataReceived += delegate { };
            StringBuilder said = new StringBuilder();
            opened.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) lock (said) if (said.Length < 2000) said.AppendLine(e.Data); };
            opened.BeginOutputReadLine();
            opened.BeginErrorReadLine();
            lock (gate) { recorder = opened; problem = null; }
            if (opened.WaitForExit(1500)) lock (gate) { problem = "The clip recorder stopped: " + said.ToString().Trim(); recorder = null; }
        }

        private static bool Exited(Process process)
        {
            try { return process.HasExited; }
            catch (Exception) { return true; }
        }

        private void StopRecorder()
        {
            Process ending;
            lock (gate) { ending = recorder; recorder = null; }
            if (ending == null) return;
            try
            {
                if (!Exited(ending))
                {
                    using (Process kill = Process.Start(new ProcessStartInfo("kill") { UseShellExecute = false, ArgumentList = { "-INT", "--", "-" + ending.Id.ToString(CultureInfo.InvariantCulture) }, CreateNoWindow = true })) if (kill != null) kill.WaitForExit(2000);
                    if (!ending.WaitForExit(3000))
                        using (Process kill = Process.Start(new ProcessStartInfo("kill") { UseShellExecute = false, ArgumentList = { "-KILL", "--", "-" + ending.Id.ToString(CultureInfo.InvariantCulture) }, CreateNoWindow = true })) if (kill != null) kill.WaitForExit(2000);
                }
            }
            catch (Exception) { }
            ending.Dispose();
        }

        private void Clear()
        {
            try { if (Directory.Exists(pieces)) Directory.Delete(pieces, true); } catch (Exception) { }
        }

        internal int Pieces { get { try { return Directory.Exists(pieces) ? Directory.GetFiles(pieces, "piece*.ts").Count(f => new FileInfo(f).Length > 0) : 0; } catch (Exception) { return 0; } } }

        internal string Clip(int seconds)
        {
            if (!Enabled) return "Turn on Clip my games in Mainframe > Settings > CLIPS, then I can clip that.";
            ClipSettings chosen = Settings;
            if (seconds <= 0) seconds = chosen.Seconds;
            seconds = Math.Min(seconds, History);
            string open = null;
            try { open = Game(); } catch (Exception) { }
            lock (gate) if (open == null) open = game ?? lastGame;
            if (open == null) return "I haven't buffered any game video yet.";
            lock (saving)
            {
                List<FileInfo> found;
                try { found = Directory.Exists(pieces) ? new DirectoryInfo(pieces).GetFiles("piece*.ts").Where(f => f.Length > 0).OrderBy(f => f.LastWriteTimeUtc).ToList() : new List<FileInfo>(); }
                catch (Exception) { found = new List<FileInfo>(); }
                if (found.Count == 0) return Problem ?? "I haven't buffered any game video yet.";
                int want = (int)Math.Ceiling((double)seconds / Piece) + 1;
                List<FileInfo> chosenPieces = found.Skip(Math.Max(0, found.Count - want)).ToList();
                string title = open;
                foreach (char bad in Path.GetInvalidFileNameChars()) title = title.Replace(bad, '_');
                title = title.Trim().TrimEnd('.');
                if (title.Length == 0) title = "Game";
                if (title.Length > 100) title = title.Substring(0, 100);
                Directory.CreateDirectory(chosen.Folder);
                string path = Path.Combine(chosen.Folder, title + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff", CultureInfo.InvariantCulture) + " " + Guid.NewGuid().ToString("N").Substring(0, 6) + ".mp4");
                string list = Path.Combine(pieces, "join-" + Guid.NewGuid().ToString("N") + ".txt");
                string copied = Path.Combine(pieces, "copy-" + Guid.NewGuid().ToString("N"));
                try
                {
                    Directory.CreateDirectory(copied);
                    StringBuilder lines = new StringBuilder();
                    for (int i = 0; i < chosenPieces.Count; i++)
                    {
                        string kept = Path.Combine(copied, i.ToString("000", CultureInfo.InvariantCulture) + ".ts");
                        File.Copy(chosenPieces[i].FullName, kept, true);
                        lines.Append("file '").Append(kept.Replace("'", "'\\''")).Append("'\n");
                    }
                    File.WriteAllText(list, lines.ToString());
                    string problemNow = Run(Find("ffmpeg"), new[] { "-loglevel", "error", "-nostdin", "-y", "-f", "concat", "-safe", "0", "-i", list, "-c", "copy", "-bsf:a", "aac_adtstoasc", "-movflags", "+faststart", path }, 60000);
                    if (problemNow != null || !File.Exists(path) || new FileInfo(path).Length == 0) { try { File.Delete(path); } catch (Exception) { } return "Couldn't save that clip: " + (problemNow ?? "nothing was written."); }
                }
                finally
                {
                    try { File.Delete(list); } catch (Exception) { }
                    try { Directory.Delete(copied, true); } catch (Exception) { }
                }
                double length = Length(path);
                Action<string, double, string> told = Saved;
                if (told != null) told(path, length, open);
                return "Saved " + length.ToString("0.#", CultureInfo.InvariantCulture) + " seconds of " + open + ": " + path;
            }
        }

        internal double Length(string path)
        {
            string probe = Find("ffprobe");
            if (probe == null) return 0;
            string said = null;
            try
            {
                ProcessStartInfo start = new ProcessStartInfo(probe) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                foreach (string arg in new[] { "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", path }) start.ArgumentList.Add(arg);
                using (Process run = Process.Start(start))
                {
                    if (run == null) return 0;
                    said = run.StandardOutput.ReadToEnd();
                    run.WaitForExit(10000);
                }
            }
            catch (Exception) { return 0; }
            double seconds;
            return double.TryParse((said ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) && double.IsFinite(seconds) ? seconds : 0;
        }

        private static string Run(string tool, string[] args, int wait)
        {
            if (tool == null) return "ffmpeg isn't installed.";
            ProcessStartInfo start = new ProcessStartInfo(tool) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            foreach (string arg in args) start.ArgumentList.Add(arg);
            using (Process run = Process.Start(start))
            {
                if (run == null) return "Couldn't start ffmpeg.";
                System.Threading.Tasks.Task<string> errors = run.StandardError.ReadToEndAsync();
                run.StandardOutput.ReadToEnd();
                if (!run.WaitForExit(wait)) { try { run.Kill(true); } catch (Exception) { } return "ffmpeg took too long."; }
                return run.ExitCode == 0 ? null : (errors.Result.Trim().Length == 0 ? "ffmpeg failed." : errors.Result.Trim());
            }
        }

        public void Dispose()
        {
            Thread ending;
            lock (gate)
            {
                if (disposed) return;
                disposed = true;
                enabled = false;
                ending = pump;
            }
            changed.Set();
            StopRecorder();
            if (ending != null) ending.Join(3000);
            Clear();
        }
    }
}
