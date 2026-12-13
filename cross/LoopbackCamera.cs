using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using Avalonia.Threading;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed class LoopbackCamera : IDisposable
    {
        internal const int Wide = 640, High = 360;
        internal const string Setup = "Capri Camera needs v4l2loopback. Install it, then run: sudo modprobe v4l2loopback card_label=Capri-Camera exclusive_caps=1";
        private readonly GlassCapri portrait;
        private readonly DispatcherTimer tick;
        private readonly byte[] pixels = new byte[Wide * High * 4];
        private Process run;
        private bool writing;

        internal LoopbackCamera(GlassCapri portrait)
        {
            this.portrait = portrait;
            tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(66) };
            tick.Tick += delegate { Push(); };
        }

        internal bool On { get { return run != null; } }

        internal static string Device()
        {
            if (!Directory.Exists("/sys/class/video4linux")) return null;
            foreach (string path in Directory.GetDirectories("/sys/class/video4linux", "video*"))
            {
                string name = "";
                try { name = File.ReadAllText(Path.Combine(path, "name")).Trim(); }
                catch (Exception) { }
                if (name.IndexOf("loopback", StringComparison.OrdinalIgnoreCase) < 0 && name.IndexOf("Capri", StringComparison.OrdinalIgnoreCase) < 0) continue;
                string device = "/dev/" + Path.GetFileName(path);
                if (File.Exists(device)) return device;
            }
            return null;
        }

        internal static List<string> Arguments(string device)
        {
            return new List<string> { "-hide_banner", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgba", "-s", Wide + "x" + High, "-r", "15", "-i", "pipe:0", "-f", "v4l2", "-pix_fmt", "yuv420p", device };
        }

        internal string Start()
        {
            if (run != null) return null;
            string device = Device();
            if (device == null) return Setup;
            if (!SpeechAudio.OnPath("ffmpeg")) return "Capri Camera needs ffmpeg to feed her picture to your calls.";
            ProcessStartInfo info = SpeechAudio.Start("ffmpeg", Arguments(device));
            info.RedirectStandardInput = true;
            try { run = Process.Start(info); }
            catch (Exception error) { run = null; return "Capri Camera didn't start: " + error.Message; }
            if (run == null) return "Capri Camera didn't start.";
            run.StandardError.ReadToEndAsync();
            tick.Start();
            return null;
        }

        internal byte[] Render(double now)
        {
            SKImageInfo info = new SKImageInfo(Wide, High, SKColorType.Rgba8888, SKAlphaType.Premul);
            using (SKBitmap bitmap = new SKBitmap(info))
            using (SKCanvas canvas = new SKCanvas(bitmap))
            {
                float zoom = Wide / 438f;
                using (GlassSkia g = new GlassSkia(canvas, 438, High / zoom, zoom, zoom))
                {
                    g.Fill(new RectangleF(0, 0, 438, High / zoom), Color.FromArgb(11, 10, 17));
                    g.Save();
                    g.Translate(0, (High / zoom - 220) / 2);
                    portrait.Draw(g, new RectangleF(0, 0, 438, 220), GlassCapriCrop.Portrait, null, now);
                    g.Restore();
                }
                canvas.Flush();
                bitmap.GetPixelSpan().CopyTo(pixels);
            }
            return pixels;
        }

        private async void Push()
        {
            Process started = run;
            if (started == null || writing) return;
            if (started.HasExited) { Dispose(); return; }
            writing = true;
            try
            {
                byte[] frame = Render(GlassClock.Now);
                await started.StandardInput.BaseStream.WriteAsync(frame, 0, frame.Length);
                await started.StandardInput.BaseStream.FlushAsync();
            }
            catch (Exception) { Dispose(); }
            finally { writing = false; }
        }

        public void Dispose()
        {
            tick.Stop();
            Process started = run;
            run = null;
            if (started == null) return;
            try { started.StandardInput.Close(); }
            catch (Exception) { }
            try { if (!started.WaitForExit(500)) started.Kill(true); }
            catch (Exception) { }
            started.Dispose();
        }
    }
}
