using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;

namespace CapriDesktop
{
    internal sealed class LinuxCallEars : IDisposable
    {
        private sealed class Tap
        {
            internal Process Process;
            internal readonly Queue<short> Heard = new Queue<short>();
            internal int Stream = -1;
        }

        private readonly object gate = new object();
        private readonly CallEcho echo = new CallEcho();
        private Tap mic, app;
        private Thread clock;
        private volatile bool running;
        private volatile string problem;
        private int generation, appPid;
        private double level, you;
        private int levelAt = Environment.TickCount - 100000;
        internal Action<CallChunk> Heard;
        internal Func<string> MicDevice = delegate { return null; };
        internal Func<string, string[], Process> Start = delegate(string file, string[] args)
        {
            ProcessStartInfo start = SpeechAudio.Start(file, args);
            start.RedirectStandardOutput = true;
            return Process.Start(start);
        };
        internal Func<int> Find = CallApps.Find;
        internal Func<int, AppSound> SoundOf = delegate(int pid) { return LinuxCallSounds.SoundOf(pid, CallApps.Sounds(), CallApps.Processes()); };
        internal Func<string, bool> Has = SpeechAudio.OnPath;

        internal bool Running { get { return running; } }
        internal string Problem { get { return running ? problem : null; } }
        internal bool HearsApp { get { lock (gate) return app != null; } }
        internal double Level { get { lock (gate) return Environment.TickCount - levelAt < 300 ? level : 0; } }
        internal double You { get { lock (gate) return Environment.TickCount - levelAt < 300 ? you : 0; } }

        internal static string[] Arguments(string device, int stream)
        {
            List<string> args = new List<string> { "--raw", "--format=s16le", "--rate=" + Ears.Rate.ToString(CultureInfo.InvariantCulture), "--channels=1", "--latency-msec=50" };
            if (stream >= 0) args.Add("--monitor-stream=" + stream.ToString(CultureInfo.InvariantCulture));
            else if (!string.IsNullOrEmpty(device)) args.Add("--device=" + device);
            return args.ToArray();
        }

        internal static string[] Recording(string target)
        {
            List<string> args = new List<string> { "--rate=" + Ears.Rate.ToString(CultureInfo.InvariantCulture), "--channels=1", "--format=s16", "--latency=50ms" };
            if (!string.IsNullOrEmpty(target)) args.Add("--target=" + target);
            args.Add("-");
            return args.ToArray();
        }

        private bool PipeWire { get { return Has("pw-record"); } }

        internal string Begin()
        {
            lock (gate)
            {
                if (running) return null;
                if (!PipeWire && !Has("parec")) return "Call mode needs PipeWire's pw-record or PulseAudio's parec to hear your call.";
                running = true;
                problem = CallApps.Current.NotOpen;
                int mine = ++generation;
                string device = MicDevice();
                mic = PipeWire ? Open("pw-record", Recording(device), mine) : Open("parec", Arguments(device, -1), mine);
                if (mic == null) { running = false; return "Call mode couldn't open your mic."; }
                echo.Clear();
                clock = new Thread(delegate() { Tick(mine); }) { IsBackground = true, Name = "Capri call ears" };
                clock.Start();
                return null;
            }
        }

        internal void Stop()
        {
            lock (gate)
            {
                running = false;
                generation++;
                Close(mic);
                Close(app);
                mic = app = null;
                appPid = 0;
                level = you = 0;
                echo.Clear();
            }
        }

        public void Dispose() { Stop(); }

        private Tap Open(string tool, string[] args, int mine)
        {
            Process process;
            try { process = Start(tool, args); }
            catch (Exception) { return null; }
            if (process == null) return null;
            Tap tap = new Tap { Process = process };
            process.StandardError.ReadToEndAsync();
            new Thread(delegate() { Read(tap, mine); }) { IsBackground = true, Name = "Capri call capture" }.Start();
            return tap;
        }

        private static void Close(Tap tap)
        {
            if (tap == null) return;
            try { if (!tap.Process.HasExited) tap.Process.Kill(true); }
            catch (Exception) { }
            tap.Process.Dispose();
        }

        private void Read(Tap tap, int mine)
        {
            byte[] buffer = new byte[3200];
            try
            {
                Stream source = tap.Process.StandardOutput.BaseStream;
                int carry = -1;
                for (;;)
                {
                    int read = source.Read(buffer, 0, buffer.Length);
                    if (read <= 0) break;
                    lock (gate)
                    {
                        if (generation != mine) return;
                        int i = 0;
                        if (carry >= 0) { tap.Heard.Enqueue((short)(carry | buffer[0] << 8)); i = 1; carry = -1; }
                        for (; i + 1 < read; i += 2) tap.Heard.Enqueue((short)(buffer[i] | buffer[i + 1] << 8));
                        if (i < read) carry = buffer[i];
                        while (tap.Heard.Count > Ears.Rate * 2) tap.Heard.Dequeue();
                    }
                }
            }
            catch (Exception) { }
            lock (gate)
            {
                if (tap == app) { app = null; appPid = 0; if (generation == mine) problem = CallApps.Current.NotOpen; }
                if (tap == mic) mic = null;
            }
            Close(tap);
        }

        private void Tick(int mine)
        {
            Stopwatch watch = Stopwatch.StartNew();
            long next = 0, looked = -1000;
            while (true)
            {
                lock (gate) if (!running || generation != mine) return;
                long now = watch.ElapsedMilliseconds;
                if (now - looked >= 1000) { looked = now; Look(mine); }
                if (now < next) { Thread.Sleep((int)Math.Min(20, next - now)); continue; }
                next += 100;
                short[] own = new short[Ears.Chunk], theirs = new short[Ears.Chunk];
                lock (gate)
                {
                    if (generation != mine) return;
                    if (mic != null && mic.Heard.Count >= Ears.Chunk) for (int i = 0; i < own.Length; i++) own[i] = mic.Heard.Dequeue();
                    if (app != null) for (int i = 0; i < theirs.Length && app.Heard.Count > 0; i++) theirs[i] = app.Heard.Dequeue();
                    level = Speaker.Loudness(theirs, 0, theirs.Length);
                    you = Speaker.Loudness(own, 0, own.Length);
                    levelAt = Environment.TickCount;
                }
                CallChunk chunk = echo.Split(own, theirs);
                Action<CallChunk> heard = Heard;
                if (heard != null) heard(chunk);
            }
        }

        private void Look(int mine)
        {
            int pid;
            try { pid = Find(); }
            catch (Exception) { pid = 0; }
            AppSound sound = pid > 0 ? SoundOf(pid) : null;
            int stream = sound == null ? -1 : sound.Stream;
            lock (gate)
            {
                if (generation != mine) return;
                if (pid == appPid && app != null && app.Stream == stream) return;
                if (stream < 0)
                {
                    if (app == null) problem = pid > 0 ? CallApps.Current.Name + " isn't making any sound yet." : CallApps.Current.NotOpen;
                    if (pid <= 0) { Close(app); app = null; appPid = 0; }
                    return;
                }
                Close(app);
                app = PipeWire && !string.IsNullOrEmpty(sound.Serial) ? Open("pw-record", Recording(sound.Serial), mine) : Open("parec", Arguments(null, stream), mine);
                if (app != null) { app.Stream = stream; appPid = pid; problem = null; CallApps.Heard(pid, this); }
                else problem = "Couldn't hear " + CallApps.Current.Name + ".";
            }
        }

        internal void Feed(short[] own, short[] theirs)
        {
            CallChunk chunk = echo.Split(own, theirs);
            Action<CallChunk> heard = Heard;
            if (heard != null) heard(chunk);
        }
    }
}
