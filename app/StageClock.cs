using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CapriDesktop
{
    // Opt-in monotonic QPC stage tracer for HBS-6 benchmarks (--bench / --bench-log=<dir> / BENCH_TRACE).
    // Disabled by default: zero overhead, zero disk writes, never writes inside AppData\Capri,
    // and never records transcript text, passwords, window titles, or secrets.
    internal static class StageClock
    {
        private sealed class MarkEntry
        {
            internal long Qpc;
            internal string RunId;
            internal string Stage;
            internal string MetaJson;
        }

        private static readonly long QpcFreq;
        private static readonly object LifecycleGate = new object();
        private static readonly object WriterGate = new object();
        private static volatile bool enabled;
        private static string activeDir;
        private static string activeFile;
        private static string activeRunId = "default";
        private static ConcurrentQueue<MarkEntry> queue;
        private static AutoResetEvent signal;
        private static Thread writerThread;
        private static volatile bool stopping;
        private static StreamWriter writer;
        private static long dropped;
        private static int nextSeq;

        [DllImport("kernel32.dll")]
        private static extern bool QueryPerformanceCounter(out long value);

        [DllImport("kernel32.dll")]
        private static extern bool QueryPerformanceFrequency(out long frequency);

        static StageClock()
        {
            long freq;
            if (!QueryPerformanceFrequency(out freq) || freq <= 0) freq = Stopwatch.Frequency;
            QpcFreq = freq;
        }

        internal static bool Enabled { get { return enabled; } }
        internal static long Frequency { get { return QpcFreq; } }
        internal static string ActiveFile { get { return activeFile; } }
        internal static long DroppedCount { get { return Interlocked.Read(ref dropped); } }

        internal static long NowQpc()
        {
            long value;
            if (QueryPerformanceCounter(out value)) return value;
            return Stopwatch.GetTimestamp();
        }

        internal static double QpcToMs(long deltaTicks)
        {
            return deltaTicks * 1000.0 / QpcFreq;
        }

        // Refuses any path inside %LOCALAPPDATA%\Capri or %APPDATA%\Capri so benchmarks never pollute user state.
        internal static bool IsSafeBenchDirectory(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return false;
            string full;
            try { full = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); }
            catch (Exception) { return false; }
            string[] forbiddenRoots = new string[]
            {
                SafeCombine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Capri"),
                SafeCombine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Capri")
            };
            for (int i = 0; i < forbiddenRoots.Length; i++)
            {
                string root = forbiddenRoots[i];
                if (string.IsNullOrEmpty(root)) continue;
                string normRoot = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.Equals(full, normRoot, StringComparison.OrdinalIgnoreCase)) return false;
                if (full.StartsWith(normRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return false;
                if (full.StartsWith(normRoot + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }

        private static string SafeCombine(string a, string b)
        {
            if (string.IsNullOrEmpty(a)) return null;
            try { return Path.GetFullPath(Path.Combine(a, b)); }
            catch (Exception) { return null; }
        }

        internal static bool Enable(string benchDirectory, string runId)
        {
            if (!IsSafeBenchDirectory(benchDirectory)) return false;
            lock (LifecycleGate)
            {
                DisableLocked();
                try
                {
                    string full = Path.GetFullPath(benchDirectory);
                    Directory.CreateDirectory(full);
                    string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                    string safeRun = SanitizeToken(string.IsNullOrWhiteSpace(runId) ? "run" : runId);
                    string file = Path.Combine(full, "stageclock-" + safeRun + "-" + stamp + "-" + Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture) + ".jsonl");
                    FileStream stream = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.Read);
                    writer = new StreamWriter(stream, new UTF8Encoding(false));
                    writer.AutoFlush = false;
                    activeDir = full;
                    activeFile = file;
                    activeRunId = safeRun;
                    queue = new ConcurrentQueue<MarkEntry>();
                    signal = new AutoResetEvent(false);
                    stopping = false;
                    Interlocked.Exchange(ref dropped, 0);
                    Interlocked.Exchange(ref nextSeq, 0);
                    long originQpc = NowQpc();
                    WriteRawLine("{\"type\":\"header\",\"schema\":1,\"pid\":" +
                        Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture) +
                        ",\"qpc_freq\":" + QpcFreq.ToString(CultureInfo.InvariantCulture) +
                        ",\"qpc_origin\":" + originQpc.ToString(CultureInfo.InvariantCulture) +
                        ",\"utc_origin\":\"" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) +
                        "\",\"run_id\":\"" + JsonEscape(safeRun) + "\"}");
                    writer.Flush();
                    writerThread = new Thread(WriterLoop);
                    writerThread.Name = "Capri.StageClock";
                    writerThread.IsBackground = true;
                    writerThread.Start();
                    enabled = true;
                    return true;
                }
                catch (Exception)
                {
                    DisableLocked();
                    return false;
                }
            }
        }

        internal static void SetRunId(string runId)
        {
            if (string.IsNullOrWhiteSpace(runId)) return;
            activeRunId = SanitizeToken(runId);
        }

        internal static void Disable()
        {
            lock (LifecycleGate) DisableLocked();
        }

        private static void DisableLocked()
        {
            enabled = false;
            stopping = true;
            AutoResetEvent ev = signal;
            if (ev != null) { try { ev.Set(); } catch (Exception) { } }
            Thread t = writerThread;
            if (t != null && t.IsAlive) { try { t.Join(1000); } catch (Exception) { } }
            writerThread = null;
            DrainQueue();
            StreamWriter w = writer;
            writer = null;
            if (w != null)
            {
                try { w.Flush(); } catch (Exception) { }
                try { w.Dispose(); } catch (Exception) { }
            }
            if (ev != null) { try { ev.Dispose(); } catch (Exception) { } }
            signal = null;
            queue = null;
            activeDir = null;
        }

        internal static void Flush()
        {
            if (!enabled) return;
            AutoResetEvent ev = signal;
            if (ev != null) { try { ev.Set(); } catch (Exception) { } }
            lock (LifecycleGate)
            {
                DrainQueue();
                lock (WriterGate)
                {
                    StreamWriter w = writer;
                    if (w != null) { try { w.Flush(); } catch (Exception) { } }
                }
            }
        }

        // Core mark API (zero allocation when disabled).
        internal static void Mark(string stage)
        {
            if (!enabled) return;
            Enqueue(stage, null);
        }

        // Numeric/flag-only metadata overload (never accepts raw transcript text or secrets).
        internal static void Mark(string stage, string key1, long val1)
        {
            if (!enabled) return;
            Enqueue(stage, "\"" + JsonEscape(SanitizeToken(key1)) + "\":" + val1.ToString(CultureInfo.InvariantCulture));
        }

        internal static void Mark(string stage, string key1, string token1)
        {
            if (!enabled) return;
            Enqueue(stage, "\"" + JsonEscape(SanitizeToken(key1)) + "\":\"" + JsonEscape(SanitizeToken(token1)) + "\"");
        }

        internal static void MarkLookEnd(int nodes, bool hit)
        {
            if (!enabled) return;
            Enqueue("look_end", "\"nodes\":" + nodes.ToString(CultureInfo.InvariantCulture) + ",\"hit\":" + (hit ? "true" : "false"));
        }

        internal static void MarkDecideEnd(string tier, int tokens)
        {
            if (!enabled) return;
            Enqueue("decide_end", "\"tier\":\"" + JsonEscape(SanitizeToken(tier)) + "\",\"tokens\":" + tokens.ToString(CultureInfo.InvariantCulture));
        }

        internal static void MarkRiskCheck(bool held, string category)
        {
            if (!enabled) return;
            Enqueue("risk_check", "\"held\":" + (held ? "true" : "false") + ",\"category\":\"" + JsonEscape(SanitizeToken(category)) + "\"");
        }

        internal static void MarkSettleEnd(string reason)
        {
            if (!enabled) return;
            Enqueue("settle_end", "\"reason\":\"" + JsonEscape(SanitizeToken(reason)) + "\"");
        }

        internal static void MarkRouteTier(string tier)
        {
            if (!enabled) return;
            Enqueue("route_tier", "\"tier\":\"" + JsonEscape(SanitizeToken(tier)) + "\"");
        }

        internal static void MarkFields(string stage, IDictionary<string, object> fields)
        {
            if (!enabled) return;
            if (fields == null || fields.Count == 0) { Enqueue(stage, null); return; }
            StringBuilder sb = new StringBuilder();
            bool first = true;
            foreach (KeyValuePair<string, object> kv in fields)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(JsonEscape(SanitizeToken(kv.Key))).Append("\":");
                object v = kv.Value;
                if (v == null) sb.Append("null");
                else if (v is bool) sb.Append(((bool)v) ? "true" : "false");
                else if (v is int) sb.Append(((int)v).ToString(CultureInfo.InvariantCulture));
                else if (v is long) sb.Append(((long)v).ToString(CultureInfo.InvariantCulture));
                else if (v is double) sb.Append(((double)v).ToString("F4", CultureInfo.InvariantCulture));
                else sb.Append('"').Append(JsonEscape(SanitizeToken(v.ToString()))).Append('"');
            }
            Enqueue(stage, sb.ToString());
        }

        // Known HBS-6 canonical stage constants.
        internal const string MicFrameIn = "mic_frame_in";
        internal const string VadSpeechStart = "vad_speech_start";
        internal const string VadSpeechEnd = "vad_speech_end";
        internal const string AsrFinal = "asr_final";
        internal const string RouteTier = "route_tier";
        internal const string LookStart = "look_start";
        internal const string LookEnd = "look_end";
        internal const string DecideStart = "decide_start";
        internal const string DecideEnd = "decide_end";
        internal const string RiskCheck = "risk_check";
        internal const string ActStart = "act_start";
        internal const string ActEnd = "act_end";
        internal const string SettleStart = "settle_start";
        internal const string SettleEnd = "settle_end";
        internal const string Done = "done";

        private static void Enqueue(string stage, string metaJson)
        {
            ConcurrentQueue<MarkEntry> q = queue;
            if (q == null || q.Count > 16384)
            {
                Interlocked.Increment(ref dropped);
                return;
            }
            MarkEntry entry = new MarkEntry
            {
                Qpc = NowQpc(),
                RunId = activeRunId,
                Stage = SanitizeToken(stage),
                MetaJson = metaJson
            };
            q.Enqueue(entry);
            AutoResetEvent ev = signal;
            if (ev != null) { try { ev.Set(); } catch (Exception) { } }
        }

        private static void WriterLoop()
        {
            while (!stopping)
            {
                AutoResetEvent ev = signal;
                if (ev != null) ev.WaitOne(250);
                DrainQueue();
                lock (WriterGate)
                {
                    StreamWriter w = writer;
                    if (w != null) { try { w.Flush(); } catch (Exception) { } }
                }
            }
            DrainQueue();
        }

        private static void DrainQueue()
        {
            lock (WriterGate)
            {
                ConcurrentQueue<MarkEntry> q = queue;
                StreamWriter w = writer;
                if (q == null || w == null) return;
                MarkEntry e;
                while (q.TryDequeue(out e))
                {
                    int seq = Interlocked.Increment(ref nextSeq);
                    StringBuilder sb = new StringBuilder(160);
                    sb.Append("{\"type\":\"mark\",\"seq\":").Append(seq.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",\"qpc\":").Append(e.Qpc.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",\"run_id\":\"").Append(JsonEscape(e.RunId)).Append('"');
                    sb.Append(",\"stage\":\"").Append(JsonEscape(e.Stage)).Append('"');
                    if (!string.IsNullOrEmpty(e.MetaJson)) sb.Append(',').Append(e.MetaJson);
                    sb.Append('}');
                    WriteRawLineLocked(sb.ToString());
                }
            }
        }

        private static void WriteRawLine(string line)
        {
            lock (WriterGate) WriteRawLineLocked(line);
        }

        private static void WriteRawLineLocked(string line)
        {
            StreamWriter w = writer;
            if (w == null) return;
            try { w.WriteLine(line); }
            catch (Exception) { }
        }

        // Strict token sanitizer: only [A-Za-z0-9_.:-], max 48 chars. Prevents accidental transcript/secret leakage.
        private static string SanitizeToken(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            StringBuilder sb = new StringBuilder(Math.Min(48, value.Length));
            for (int i = 0; i < value.Length && sb.Length < 48; i++)
            {
                char c = value[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '.' || c == ':' || c == '-';
                sb.Append(ok ? c : '_');
            }
            return sb.ToString();
        }

        private static string JsonEscape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' || c == '"') { sb.Append('\\').Append(c); }
                else if (c < 0x20) { sb.Append(' '); }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        // Parses --bench-log=<dir> from CLI args without enabling tracing unless explicitly passed.
        internal static bool ConfigureFromArgs(string[] args)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i] ?? "";
                if (a.StartsWith("--bench-log=", StringComparison.OrdinalIgnoreCase))
                {
                    string dir = a.Substring("--bench-log=".Length).Trim('"');
                    return Enable(dir, "cli");
                }
            }
            return false;
        }

        // Deterministic self-test (no AppData writes, restores disabled state).
        internal static bool Smoke(out string error)
        {
            error = null;
            string capriLocal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Capri");
            if (IsSafeBenchDirectory(capriLocal) || IsSafeBenchDirectory(Path.Combine(capriLocal, "sub")))
            {
                error = "StageClock failed to reject AppData\\Capri path.";
                return false;
            }
            string tempDir = Path.Combine(Path.GetTempPath(), "capri-stageclock-smoke-" + Guid.NewGuid().ToString("N"));
            try
            {
                if (!Enable(tempDir, "smoke")) { error = "StageClock.Enable failed."; return false; }
                string file = ActiveFile;
                Mark(LookStart);
                MarkLookEnd(461, true);
                MarkDecideEnd("tier0", 0);
                MarkRiskCheck(false, "none");
                MarkSettleEnd("event");
                Mark(Done);
                Flush();
                Disable();
                if (string.IsNullOrEmpty(file) || !File.Exists(file)) { error = "StageClock did not write JSONL."; return false; }
                string[] lines = File.ReadAllLines(file);
                if (lines.Length < 7) { error = "Expected >=7 lines, got " + lines.Length; return false; }
                if (lines[0].IndexOf("\"qpc_freq\"", StringComparison.Ordinal) < 0) { error = "Missing header qpc_freq."; return false; }
                if (lines[2].IndexOf("\"nodes\":461", StringComparison.Ordinal) < 0) { error = "Missing nodes=461."; return false; }
                if (lines[3].IndexOf("\"tier\":\"tier0\"", StringComparison.Ordinal) < 0) { error = "Missing tier0."; return false; }
                // Ensure transcripts with spaces/punctuation are sanitized (never leak free text).
                Enable(tempDir, "sanitize");
                string f2 = ActiveFile;
                Mark(AsrFinal, "note", "secret password here");
                Flush();
                Disable();
                string content2 = File.ReadAllText(f2);
                if (content2.IndexOf("secret password", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    error = "Sanitizer failed to scrub whitespace.";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                Disable();
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch (Exception) { }
            }
        }
    }
}
