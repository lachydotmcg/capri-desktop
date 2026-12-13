using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace CapriDesktop
{
    internal static class WaylandIdle
    {
        private const int Step = 1000;
        private static readonly object gate = new object();
        private static Process helper;
        private static bool ready, idle, failed;
        private static long idleSince, ownAt = long.MinValue;

        internal static string Helper { get { return Path.Combine(AppContext.BaseDirectory, "native", "capri-idle"); } }

        internal static bool Wanted { get { return OperatingSystem.IsLinux() && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")) && File.Exists(Helper); } }

        internal static double Seconds()
        {
            lock (gate)
            {
                if (failed || !Wanted) return -1;
                if (helper == null) Start();
                if (!ready) return -1;
                return idle ? (Stopwatch.GetTimestamp() - idleSince) / (double)Stopwatch.Frequency + Step / 1000.0 : 0;
            }
        }

        internal static void Own() { lock (gate) ownAt = Stopwatch.GetTimestamp(); }

        internal static void Heard(string line, long now)
        {
            lock (gate)
            {
                if (line == "ready") ready = true;
                else if (line == "idle") { if (!idle) idleSince = now; idle = true; }
                else if (line == "resumed")
                {
                    if (now - ownAt < Stopwatch.Frequency * 3 / 2) return;
                    idle = false;
                }
            }
        }

        private static void Start()
        {
            ProcessStartInfo start = new ProcessStartInfo(Helper) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            start.ArgumentList.Add(Step.ToString());
            try { helper = Process.Start(start); }
            catch (Exception) { helper = null; }
            if (helper == null) { failed = true; return; }
            Process running = helper;
            running.StandardError.ReadToEndAsync();
            new Thread(delegate()
            {
                try
                {
                    string line;
                    while ((line = running.StandardOutput.ReadLine()) != null) Heard(line.Trim(), Stopwatch.GetTimestamp());
                }
                catch (Exception) { }
                lock (gate) { if (helper == running) { helper = null; ready = idle = false; failed = true; } }
            }) { IsBackground = true, Name = "Capri idle" }.Start();
        }

        internal static void Stop()
        {
            lock (gate)
            {
                Process running = helper;
                helper = null;
                ready = idle = false;
                if (running == null) return;
                try { if (!running.HasExited) running.Kill(); }
                catch (Exception) { }
            }
        }
    }
}
