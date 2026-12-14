using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CapriDesktop
{
    internal static class PulseMix
    {
        internal const string Sink = "capri_voice_mix", Source = "capri_mic", Ears = "capri_call_ears";
        internal static Func<string, string[], string> Run = delegate(string file, string[] args) { return Music.Run(file, args); };
        private static readonly Regex Ours = new Regex(@"\b(sink_name|sink|source_name|master)=(" + Sink + @"|" + Source + @")\b");
        private static readonly Regex OurEars = new Regex(@"\b(sink_name|sink)=" + Ears + @"\b");
        private static readonly object gate = new object();
        private static readonly List<string> loaded = new List<string>(), hearing = new List<string>();
        private static Process echo;

        internal static bool On { get { lock (gate) return loaded.Count > 0; } }

        internal static string RealMic;

        internal static string CallMic()
        {
            string mic = (Run("pactl", new[] { "get-default-source" }) ?? "").Trim();
            if (mic == Source || mic.StartsWith(Sink, StringComparison.Ordinal) || mic.StartsWith(Ears, StringComparison.Ordinal)) mic = RealMic;
            return string.IsNullOrEmpty(mic) ? null : mic;
        }

        internal static string Start()
        {
            lock (gate)
            {
                if (loaded.Count > 0) return null;
                if (Run("pactl", new[] { "info" }) == null) return "Her voice in your mic needs PipeWire or PulseAudio with pactl.";
                Clear(Ours);
                string mic = (Run("pactl", new[] { "get-default-source" }) ?? "").Trim();
                if (mic.Length == 0 || mic == Source || mic.StartsWith(Sink, StringComparison.Ordinal)) mic = null;
                RealMic = mic;
                List<string[]> steps = new List<string[]>();
                steps.Add(new[] { "load-module", "module-null-sink", "sink_name=" + Sink, "sink_properties=device.description=Capri-Mix" });
                if (mic != null) steps.Add(new[] { "load-module", "module-loopback", "source=" + mic, "sink=" + Sink, "latency_msec=20", "source_dont_move=true", "sink_dont_move=true" });
                steps.Add(new[] { "load-module", "module-remap-source", "master=" + Sink + ".monitor", "source_name=" + Source, "source_properties=device.description=Capri-Mic" });
                foreach (string[] step in steps)
                {
                    string id = (Run("pactl", step) ?? "").Trim();
                    if (id.Length == 0) { Unload(); return "PipeWire wouldn't make her Capri Mic just now."; }
                    loaded.Add(id);
                }
                return null;
            }
        }

        internal static void Stop()
        {
            lock (gate)
            {
                Hush();
                Unload();
            }
        }

        internal static void Echo(byte[] samples, int rate)
        {
            lock (gate)
            {
                Hush();
                if (loaded.Count == 0 || samples == null || samples.Length == 0) return;
                var command = SpeechAudio.Command(rate, SpeechAudio.OnPath);
                List<string> args = new List<string>(command.Args);
                if (command.Tool == "pacat") args.Add("--device=" + Sink);
                else args.Insert(args.Count - 1, "--target=" + Sink);
                ProcessStartInfo info = SpeechAudio.Start(command.Tool, args);
                info.RedirectStandardInput = true;
                Process started;
                try { started = Process.Start(info); }
                catch (Exception) { return; }
                if (started == null) return;
                echo = started;
                Task.Run(async delegate
                {
                    try
                    {
                        Task errors = started.StandardError.ReadToEndAsync();
                        await started.StandardInput.BaseStream.WriteAsync(samples);
                        started.StandardInput.Close();
                        await started.WaitForExitAsync();
                    }
                    catch (Exception) { }
                    finally
                    {
                        lock (gate) if (echo == started) echo = null;
                        started.Dispose();
                    }
                });
            }
        }

        internal static void Hush()
        {
            lock (gate)
            {
                if (echo == null) return;
                try { if (!echo.HasExited) echo.Kill(true); }
                catch (Exception) { }
                echo = null;
            }
        }

        internal static string EarsDevice { get { lock (gate) return hearing.Count > 0 ? Ears + ".monitor" : null; } }

        internal static string StartEars()
        {
            lock (gate)
            {
                if (hearing.Count > 0) return null;
                if (Run("pactl", new[] { "info" }) == null) return "Call mode needs PipeWire or PulseAudio with pactl to hear your call.";
                Clear(OurEars);
                string mic = (Run("pactl", new[] { "get-default-source" }) ?? "").Trim();
                string speakers = (Run("pactl", new[] { "get-default-sink" }) ?? "").Trim();
                if (mic == Source || mic.StartsWith(Sink, StringComparison.Ordinal) || mic.StartsWith(Ears, StringComparison.Ordinal)) mic = "";
                if (speakers == Sink || speakers == Ears) speakers = "";
                if (speakers.Length == 0) return "Call mode couldn't find your speakers to hear your call.";
                List<string[]> steps = new List<string[]>();
                steps.Add(new[] { "load-module", "module-null-sink", "sink_name=" + Ears, "sink_properties=device.description=Capri-Call-Ears" });
                if (mic.Length > 0) steps.Add(new[] { "load-module", "module-loopback", "source=" + mic, "sink=" + Ears, "latency_msec=30", "source_dont_move=true", "sink_dont_move=true" });
                steps.Add(new[] { "load-module", "module-loopback", "source=" + speakers + ".monitor", "sink=" + Ears, "latency_msec=30", "source_dont_move=true", "sink_dont_move=true" });
                foreach (string[] step in steps)
                {
                    string id = (Run("pactl", step) ?? "").Trim();
                    if (id.Length == 0) { Unload(hearing); return "PipeWire wouldn't let her hear your call just now."; }
                    hearing.Add(id);
                }
                return null;
            }
        }

        internal static void StopEars() { lock (gate) Unload(hearing); }

        private static void Unload() { Unload(loaded); }

        private static void Unload(List<string> chain)
        {
            for (int i = chain.Count - 1; i >= 0; i--) Run("pactl", new[] { "unload-module", chain[i] });
            chain.Clear();
        }

        private static void Clear(Regex ours)
        {
            string modules = Run("pactl", new[] { "list", "short", "modules" });
            if (modules == null) return;
            List<string> stale = new List<string>();
            foreach (string line in modules.Split('\n'))
            {
                string[] parts = line.Split('\t');
                if (parts.Length >= 3 && ours.IsMatch(parts[2])) stale.Add(parts[0].Trim());
            }
            for (int i = stale.Count - 1; i >= 0; i--) Run("pactl", new[] { "unload-module", stale[i] });
        }

        internal static void Checks(List<string> checks)
        {
            Func<string, string[], string> real = Run;
            List<string> said = new List<string>();
            int next = 7;
            bool refuse = false;
            try
            {
                Run = delegate(string file, string[] args)
                {
                    string line = file + " " + string.Join(" ", args);
                    said.Add(line);
                    if (args[0] == "info") return "Server Name: PulseAudio (on PipeWire 1.6.5)\n";
                    if (args[0] == "get-default-source") return "alsa_input.test\n";
                    if (args[0] == "get-default-sink") return "alsa_output.test\n";
                    if (args[0] == "list") return "3\tmodule-null-sink\tsink_name=" + Sink + " sink_properties=device.description=Capri-Mix\n4\tmodule-alsa-card\tdevice_id=0\n";
                    if (args[0] == "load-module") return refuse && args[1] == "module-remap-source" ? null : (next++).ToString() + "\n";
                    return "";
                };
                string problem = Start();
                if (problem != null || !On) throw new Exception("Her Capri Mic did not start: " + problem);
                if (!said.Contains("pactl unload-module 3") || said.Contains("pactl unload-module 4"))
                    throw new Exception("Her Capri Mic did not clear only her own leftover modules.");
                if (!said.Exists(l => l.Contains("module-loopback source=alsa_input.test sink=" + Sink)) || !said.Exists(l => l.Contains("module-remap-source master=" + Sink + ".monitor source_name=" + Source)))
                    throw new Exception("Her Capri Mic did not mix your mic into her own source.");
                said.Clear();
                Stop();
                if (On || said.Count != 3 || said[0] != "pactl unload-module 9" || said[2] != "pactl unload-module 7") throw new Exception("Her Capri Mic did not unload in reverse.");
                said.Clear();
                refuse = true;
                if (Start() == null || On || !said.Contains("pactl unload-module 11") || !said.Contains("pactl unload-module 10")) throw new Exception("A half-made Capri Mic was left behind.");
                refuse = false;
                said.Clear();
                if (StartEars() != null || EarsDevice != Ears + ".monitor" || !said.Exists(l => l.Contains("module-loopback source=alsa_output.test.monitor sink=" + Ears)) || !said.Exists(l => l.Contains("module-loopback source=alsa_input.test sink=" + Ears)))
                    throw new Exception("Call mode did not mix your mic and your speakers for her ears.");
                if (said.Contains("pactl unload-module 3")) throw new Exception("Call mode cleared her Capri Mic's modules.");
                StopEars();
                if (EarsDevice != null) throw new Exception("Call mode left her ears on your call.");
                Run = delegate(string file, string[] args) { return null; };
                if (Start() == null || On) throw new Exception("Her Capri Mic started without pactl.");
            }
            finally
            {
                Stop();
                StopEars();
                Run = real;
            }
            checks.Add("PASS her voice in your mic on Linux: a PipeWire Capri Mic mixes your mic with her voice, clears her own leftovers only, unloads in reverse, and says so without pactl; call mode mixes your mic and speakers for her ears");
        }
    }
}
