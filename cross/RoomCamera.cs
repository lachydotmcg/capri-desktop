using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed class RoomCamera : IDisposable
    {
        internal const int Wide = 640, High = 360;
        private readonly object gate = new object();
        private Process run;
        private SKImage latest;
        private string problem;
        private volatile bool closed;

        internal SKImage Frame { get { lock (gate) return latest; } }

        internal string Problem { get { lock (gate) return problem; } }

        internal static string Device()
        {
            foreach (string path in Directory.Exists("/sys/class/video4linux") ? Directory.GetDirectories("/sys/class/video4linux", "video*") : new string[0])
            {
                string name = "";
                try { name = File.ReadAllText(Path.Combine(path, "name")).Trim(); }
                catch (Exception) { }
                if (name.IndexOf("loopback", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Capri", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                string index = "";
                try { index = File.ReadAllText(Path.Combine(path, "index")).Trim(); }
                catch (Exception) { }
                if (index != "" && index != "0") continue;
                string device = "/dev/" + Path.GetFileName(path);
                if (File.Exists(device)) return device;
            }
            return null;
        }

        internal static List<string> Arguments(string device)
        {
            return new List<string> { "-hide_banner", "-loglevel", "error", "-f", "v4l2", "-i", device, "-vf", "hflip,scale=" + Wide + ":" + High + ":force_original_aspect_ratio=increase,crop=" + Wide + ":" + High + ",fps=15", "-pix_fmt", "rgba", "-f", "rawvideo", "pipe:1" };
        }

        internal void Start()
        {
            string device = Device();
            if (device == null) { lock (gate) problem = "NO WEBCAM FOUND. PLUG ONE IN AND OPEN ROOM AGAIN."; return; }
            if (!SpeechAudio.OnPath("ffmpeg")) { lock (gate) problem = "ROOM NEEDS FFMPEG TO OPEN YOUR WEBCAM."; return; }
            ProcessStartInfo info = SpeechAudio.Start("ffmpeg", Arguments(device));
            info.RedirectStandardOutput = true;
            try { run = Process.Start(info); }
            catch (Exception error) { lock (gate) problem = "YOUR WEBCAM DIDN'T OPEN: " + error.Message.ToUpperInvariant(); return; }
            Process started = run;
            Thread reader = new Thread(delegate() { Read(started); }) { IsBackground = true, Name = "Capri room camera" };
            reader.Start();
        }

        private void Read(Process started)
        {
            byte[] frame = new byte[Wide * High * 4];
            Stream input = started.StandardOutput.BaseStream;
            string errors = null;
            System.Threading.Tasks.Task<string> said = started.StandardError.ReadToEndAsync();
            int frames = 0;
            try
            {
                while (!closed)
                {
                    int got = 0;
                    while (got < frame.Length)
                    {
                        int n = input.Read(frame, got, frame.Length - got);
                        if (n <= 0) break;
                        got += n;
                    }
                    if (got < frame.Length) break;
                    SKImage image = SKImage.FromPixelCopy(new SKImageInfo(Wide, High, SKColorType.Rgba8888, SKAlphaType.Premul), frame, Wide * 4);
                    lock (gate) { latest = image; problem = null; }
                    frames++;
                }
            }
            catch (Exception) { }
            if (closed) return;
            try { errors = said.Wait(1000) ? said.Result : null; }
            catch (Exception) { }
            string line = string.IsNullOrWhiteSpace(errors) ? null : errors.Trim().Split('\n')[^1].Trim();
            lock (gate) problem = frames == 0 ? "YOUR WEBCAM DIDN'T OPEN" + (line == null ? "." : ": " + line.ToUpperInvariant()) : "YOUR WEBCAM STOPPED.";
        }

        public void Dispose()
        {
            closed = true;
            Process started = run;
            run = null;
            if (started == null) return;
            try { if (!started.HasExited) started.Kill(true); }
            catch (Exception) { }
            started.Dispose();
        }
    }
}
