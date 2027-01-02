using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    internal sealed partial class Preferences
    {
        // Fast System-1 decision model mode: "off", "auto", "luna", "local" or "nvidia".
        [DataMember(EmitDefaultValue = false)] public string DecisionMode;
        // Optional folder (for example on a secondary drive) storing the decision engine and GGUF weights.
        [DataMember(EmitDefaultValue = false)] public string DecisionFolder;
        // Explicit opt-in allowing non-Luna brains to use Free GPT-6 Luna Decisions (sends active window title & UI labels to OpenAI).
        [DataMember(EmitDefaultValue = false)] public bool AllowLunaDecisions;
    }

    internal sealed class DecisionStep
    {
        internal string Tool;
        internal ToolArguments Args;
        internal double ActionConfidence;
        internal double TargetConfidence;
        internal double SafeProbability;
        internal double LatencyMs;
        internal string Backend;
        internal string Summary;
        internal bool SingleStepDone;
        internal double DoneAfterProb = -1;
        internal double NeedsVisionProb = -1;
        internal double NeedsConfirmProb = -1;
        internal string RouteKind;
        internal bool FromCache;
    }

    internal sealed class DecisionControlCache
    {
        private const int MaxEntries = 500;
        private readonly object gate = new object();
        private readonly string path;
        private readonly List<DecisionCacheEntry> entries = new List<DecisionCacheEntry>();
        private bool loaded;

        internal DecisionControlCache(string dataDir)
        {
            path = string.IsNullOrEmpty(dataDir) ? null : Path.Combine(dataDir, "decision-cache.json");
        }

        private void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            if (path == null || !File.Exists(path)) return;
            try
            {
                string raw = File.ReadAllText(path, Encoding.UTF8);
                object parsed;
                if (!PluginJson.TryParse(raw, out parsed)) return;
                List<object> arr = parsed as List<object>;
                if (arr == null) return;
                for (int i = 0; i < arr.Count && entries.Count < MaxEntries; i++)
                {
                    Dictionary<string, object> m = arr[i] as Dictionary<string, object>;
                    if (m == null) continue;
                    string proc = PluginJson.Str(m, "p");
                    string intent = PluginJson.Str(m, "i");
                    if (string.IsNullOrEmpty(proc) || string.IsNullOrEmpty(intent)) continue;
                    entries.Add(new DecisionCacheEntry
                    {
                        ProcessName = proc,
                        Intent = intent,
                        AutomationId = PluginJson.Str(m, "id") ?? "",
                        Role = PluginJson.Str(m, "r") ?? "",
                        NormalizedName = PluginJson.Str(m, "n") ?? "",
                        Tool = PluginJson.Str(m, "t") ?? "click",
                        Hits = (int)Math.Max(0L, ReadJsonLong(m, "h")),
                        LastSuccessTicks = Math.Max(0L, ReadJsonLong(m, "ts"))
                    });
                }
            }
            catch (Exception) { }
        }

        private static long ReadJsonLong(Dictionary<string, object> map, string key)
        {
            object v;
            if (map == null || !map.TryGetValue(key, out v) || v == null) return 0;
            if (v is long) return (long)v;
            if (v is int) return (int)v;
            if (v is double) { double d = (double)v; return double.IsNaN(d) || double.IsInfinity(d) ? 0 : (long)d; }
            if (v is float) { float f = (float)v; return float.IsNaN(f) || float.IsInfinity(f) ? 0 : (long)f; }
            long parsed;
            if (v is string && long.TryParse((string)v, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) return parsed;
            return 0;
        }

        private void SaveLocked()
        {
            if (path == null) return;
            try
            {
                StringBuilder sb = new StringBuilder(entries.Count * 120 + 8);
                sb.Append('[');
                for (int i = 0; i < entries.Count; i++)
                {
                    DecisionCacheEntry e = entries[i];
                    if (i > 0) sb.Append(',');
                    sb.Append("{\"p\":").Append(PluginJson.Quote(e.ProcessName ?? ""));
                    sb.Append(",\"i\":").Append(PluginJson.Quote(e.Intent ?? ""));
                    sb.Append(",\"id\":").Append(PluginJson.Quote(e.AutomationId ?? ""));
                    sb.Append(",\"r\":").Append(PluginJson.Quote(e.Role ?? ""));
                    sb.Append(",\"n\":").Append(PluginJson.Quote(e.NormalizedName ?? ""));
                    sb.Append(",\"t\":").Append(PluginJson.Quote(e.Tool ?? "click"));
                    sb.Append(",\"h\":").Append(e.Hits);
                    sb.Append(",\"ts\":").Append(e.LastSuccessTicks).Append('}');
                }
                sb.Append(']');
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, null); }
                    catch (Exception) { File.Delete(path); File.Move(tmp, path); }
                }
                else File.Move(tmp, path);
            }
            catch (Exception) { }
        }

        internal Target Lookup(string processName, string task, Sight sight)
        {
            if (sight == null || sight.Targets == null || sight.Targets.Count == 0) return null;
            if (string.IsNullOrWhiteSpace(processName) || string.IsNullOrWhiteSpace(task)) return null;
            if (DecisionBrainShared.HasMultiClause(task)) return null;
            string intent = DecisionBrainShared.NormalizeIntent(task);
            if (intent.Length < 2) return null;
            string proc = processName.Trim().ToLowerInvariant();
            DecisionCacheEntry match = null;
            lock (gate)
            {
                EnsureLoaded();
                for (int i = 0; i < entries.Count; i++)
                {
                    DecisionCacheEntry e = entries[i];
                    if (e.ProcessName == proc && e.Intent == intent) { match = e; break; }
                }
            }
            if (match == null) return null;
            Target hit = null;
            int matches = 0;
            for (int i = 0; i < sight.Targets.Count; i++)
            {
                Target t = sight.Targets[i];
                if (t == null || t.Secret) continue;
                bool idMatch = !string.IsNullOrEmpty(match.AutomationId) && string.Equals(t.Id, match.AutomationId, StringComparison.Ordinal);
                bool labelMatch = !string.IsNullOrEmpty(match.NormalizedName)
                    && string.Equals(t.Role ?? "", match.Role ?? "", StringComparison.OrdinalIgnoreCase)
                    && DecisionBrainShared.NormalizeLabel(t.Name) == match.NormalizedName;
                if (idMatch || labelMatch)
                {
                    matches++;
                    if (matches > 1) return null;
                    hit = t;
                }
            }
            return matches == 1 ? hit : null;
        }

        internal void Record(string processName, string task, Target target, string tool)
        {
            if (target == null || target.Secret || string.IsNullOrWhiteSpace(processName) || string.IsNullOrWhiteSpace(task)) return;
            if (tool != "click" || DecisionBrainShared.HasMultiClause(task)) return;
            string intent = DecisionBrainShared.NormalizeIntent(task);
            string normName = DecisionBrainShared.NormalizeLabel(target.Name);
            if (intent.Length < 2 || (string.IsNullOrEmpty(target.Id) && normName.Length == 0)) return;
            string proc = processName.Trim().ToLowerInvariant();
            lock (gate)
            {
                EnsureLoaded();
                DecisionCacheEntry existing = null;
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].ProcessName == proc && entries[i].Intent == intent)
                    {
                        existing = entries[i];
                        entries.RemoveAt(i);
                        break;
                    }
                }
                if (existing == null)
                {
                    existing = new DecisionCacheEntry { ProcessName = proc, Intent = intent, Hits = 0 };
                }
                existing.AutomationId = target.Id ?? "";
                existing.Role = target.Role ?? "";
                existing.NormalizedName = normName;
                existing.Tool = tool;
                existing.Hits++;
                existing.LastSuccessTicks = DateTime.UtcNow.Ticks;
                entries.Add(existing);
                while (entries.Count > MaxEntries) entries.RemoveAt(0);
                SaveLocked();
            }
        }
    }

    internal sealed class DecisionRoute
    {
        internal string Kind;
        internal double Confidence;
        internal double LatencyMs;
        internal string Backend;
    }

    // Manages a dedicated llama.cpp b13385+ server for NVIDIA Nemotron 3.5 Decision 8B (/v1/systemone).
    // Bidirectional attention requires batch and ubatch to match the context window so every prompt runs in one pass.
    internal sealed class DecisionEngine
    {
        internal const string Build = "b13385";
        internal const string ZipUrl = "https://github.com/ggml-org/llama.cpp/releases/download/b13385/llama-b13385-bin-win-vulkan-x64.zip";
        internal const string ZipSha = "ac22c05456292832788abea7e6f904e540d4dd3051be223dee4287c86ba3916e";
        internal const long ZipSize = 30794111;
        internal const string CudaZipUrl = "https://github.com/ggml-org/llama.cpp/releases/download/b13385/llama-b13385-bin-win-cuda-12.4-x64.zip";
        internal const string CudaZipSha = "f2cf227a24a7664f54cf96e8919499819a1b34decce31d54c074979702f567b7";
        internal const long CudaZipSize = 390083261;
        internal const string CudartZipUrl = "https://github.com/ggml-org/llama.cpp/releases/download/b13385/cudart-llama-bin-win-cuda-12.4-x64.zip";
        internal const string CudartZipSha = "8c79a9b226de4b3cacfd1f83d24f962d0773be79f1e7b75c6af4ded7e32ae1d6";
        internal const long CudartZipSize = 391443627;
        internal const long CudaTotalSize = CudaZipSize + CudartZipSize;
        internal const string RocmZipUrl = "https://github.com/ggml-org/llama.cpp/releases/download/b13385/llama-b13385-bin-win-rocm-10.0-x64.zip";
        internal const string RocmZipSha = "8be1fad5d38db1ca4e46ec54a794fd2076cf4ab318990e355ca9cca720308816";
        internal const long RocmZipSize = 445832606;
        internal const string Revision = "3a8af44e3716e3bf0ee0fc62e019b4cb4a4dab67";
        internal const string NvidiaModelId = DecisionBrainShared.NvidiaModelId;
        internal const int DefaultContext = DecisionBrainShared.DefaultContext;

        internal static readonly Pick Q8 = new Pick(
            "Nemotron 3.5 Decision 8B (Q8_0)",
            "nemotron-3.5-decision:8b-q8",
            "dbirks/NVIDIA-Nemotron-3.5-Decision-8B-GGUF",
            Revision,
            "NVIDIA-Nemotron-3.5-Decision-8B-Q8_0.gguf",
            "fb6abf6cfa38b364c35c4ed1ef931d01cbc45c50d3c7823ac87d8d0fbfb6e4a7",
            9028874112L);

        internal static readonly Pick Q4 = new Pick(
            "Nemotron 3.5 Decision 8B (Q4_K_M)",
            "nemotron-3.5-decision:8b-q4",
            "dbirks/NVIDIA-Nemotron-3.5-Decision-8B-GGUF",
            Revision,
            "NVIDIA-Nemotron-3.5-Decision-8B-Q4_K_M.gguf",
            "6b0f24a468fd34aee756f4f85d49f0529c8e41c0633561ed363b5235b2082312",
            5198393216L);

        internal static readonly Pick[] Picks = { Q8, Q4 };

        private readonly string defaultRoot;
        private readonly object gate = new object();
        private Process server;
        private int port;
        private int serverTier = -1;
        private int gpuTier;
        private string serverModel;
        private string serverBinary;
        private bool accelFallback;
        private string probedBinary;
        private string pickedGpuDevice;
        private readonly Stopwatch quiet = Stopwatch.StartNew();
        internal volatile bool Cancel;
        internal volatile bool CpuOnly;
        internal string CustomFolder;
        internal Action YieldMainLocal;
        internal static Func<ProcessStartInfo, Process> Spawn = Process.Start;

        internal DecisionEngine(string data, string customFolder = null)
        {
            defaultRoot = Path.Combine(Path.Combine(data, "brain"), "decision");
            CustomFolder = customFolder;
        }

        internal static Pick Fit(Machine machine)
        {
            if (machine == null) return Q4;
            const long Gb = 1L << 30;
            if (machine.Vram >= 11 * Gb) return Q8;
            if (machine.Vram >= 6 * Gb || machine.Ram >= 14 * Gb) return Q4;
            return null;
        }

        internal static Pick RecommendedPick(Machine machine)
        {
            return Fit(machine) ?? Q4;
        }

        internal static bool SupportsCuda(string gpuName)
        {
            return !string.IsNullOrEmpty(gpuName) && gpuName.IndexOf("nvidia", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Matches ggml-org/llama.cpp b13385 win-rocm-10.0 AMDGPU_TARGETS (RDNA 1/2/3/3.5/4: gfx1010..gfx1201, including RX 9060/9070).
        // Excludes older Polaris (RX 4xx/5xx) and Vega so those cards stay cleanly on Vulkan.
        internal static bool SupportsRocm(string gpuName)
        {
            if (string.IsNullOrEmpty(gpuName)) return false;
            if (gpuName.IndexOf("amd", StringComparison.OrdinalIgnoreCase) < 0
                && gpuName.IndexOf("radeon", StringComparison.OrdinalIgnoreCase) < 0) return false;
            if (gpuName.IndexOf("vega", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return Regex.IsMatch(gpuName, @"\b(?:RX\s*[5679]\d{3}|PRO\s*W[679]\d{3}|(?:680|760|780|880|890)M|80[56]0S)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        internal string Root
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("CAPRI_DECISION_DIR");
                if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
                if (!string.IsNullOrWhiteSpace(CustomFolder)) return CustomFolder.Trim();
                return defaultRoot;
            }
        }

        internal string FindServer(bool skipAccelerated = false)
        {
            string baseDir = Root;
            string exe = Path.DirectorySeparatorChar == '\\' ? "llama-server.exe" : "llama-server";
            if (!skipAccelerated)
            {
                string[] accel =
                {
                    Path.Combine(Path.Combine(baseDir, "engine-" + Build + "-cuda"), exe),
                    Path.Combine(Path.Combine(baseDir, "llama-" + Build + "-cuda"), exe),
                    Path.Combine(Path.Combine(baseDir, "engine-" + Build + "-rocm"), exe),
                    Path.Combine(Path.Combine(baseDir, "llama-" + Build + "-rocm"), exe)
                };
                foreach (string path in accel)
                    if (File.Exists(path)) return path;
            }
            string[] places =
            {
                Path.Combine(Path.Combine(baseDir, "engine-" + Build), exe),
                Path.Combine(Path.Combine(baseDir, "llama-" + Build), exe),
                Path.Combine(baseDir, exe)
            };
            foreach (string path in places)
                if (File.Exists(path)) return path;
            return null;
        }

        internal string FindVulkanServer() { return FindServer(true); }

        internal string FindModel(out Pick pick)
        {
            string baseDir = Root;
            string[] dirs = { Path.Combine(baseDir, "models"), Path.Combine(baseDir, "gguf"), baseDir };
            foreach (Pick candidate in Picks)
                foreach (string dir in dirs)
                {
                    string path = Path.Combine(dir, candidate.File);
                    if (File.Exists(path)) { pick = candidate; return path; }
                }
            pick = null;
            return null;
        }

        internal Pick Installed()
        {
            if (FindServer() == null) return null;
            Pick found;
            return FindModel(out found) != null ? found : null;
        }

        private static bool IsCudaPath(string serverPath)
        {
            if (string.IsNullOrEmpty(serverPath)) return false;
            string dir = Path.GetFileName(Path.GetDirectoryName(serverPath)) ?? "";
            return dir.IndexOf("cuda", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsRocmPath(string serverPath)
        {
            if (string.IsNullOrEmpty(serverPath)) return false;
            string dir = Path.GetFileName(Path.GetDirectoryName(serverPath)) ?? "";
            return dir.IndexOf("rocm", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal bool HasCudaServer { get { return IsCudaPath(FindServer()); } }
        internal bool HasRocmServer { get { return IsRocmPath(FindServer()); } }
        internal bool HasAcceleratedServer { get { return HasCudaServer || HasRocmServer; } }

        internal string BackendTag
        {
            get
            {
                string active = FindServer(accelFallback);
                if (IsCudaPath(active)) return "CUDA";
                if (IsRocmPath(active)) return "ROCm";
                return "Vulkan";
            }
        }

        internal bool ReadyOnDisk { get { return Installed() != null; } }
        internal bool Running { get { lock (gate) return server != null && !server.HasExited; } }
        internal string Address { get { lock (gate) return port > 0 ? "http://127.0.0.1:" + port : null; } }

        internal static ProcessStartInfo StartInfo(string serverPath, string modelPath, bool cpu, int number, int contextSize = DefaultContext, int gpuLimit = 0, int gpuLayers = 999, bool noRepack = false, string vulkanDevice = null)
        {
            int threads = Engine.Threads(Machine.Cores);
            int ctx = Math.Max(1024, contextSize);
            // Decision models only run output.weight on the single trailing [MASK] token (< 1 ms on CPU);
            // keeping output.weight on CPU saves 420 MiB VRAM and avoids Vulkan's 420 MiB staging allocation failure.
            string pickDev = !cpu && !string.IsNullOrEmpty(vulkanDevice) ? " --device " + vulkanDevice : "";
            string device = cpu
                ? " --device none -ngl 0 --no-repack"
                : pickDev + " -ngl " + Math.Max(1, gpuLayers) + " -ot \"output\\.weight=CPU\""
                    + (noRepack ? " --no-repack -fit off" : Engine.Fit(gpuLimit, Interlocked.Read(ref Brain.Vram), 0));
            ProcessStartInfo info = new ProcessStartInfo(
                serverPath,
                "-m \"" + modelPath + "\" --host 127.0.0.1 --port " + number
                + " -c " + ctx + " -b " + ctx + " -ub " + ctx
                + " -np 1 -fa on --no-webui --no-warmup --sleep-idle-seconds 300 --log-disable -t " + threads + " -tb " + threads
                + " --poll 0 --poll-batch 0" + device);
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.WorkingDirectory = Path.GetDirectoryName(serverPath);
            return info;
        }

        private static void ExtractOverwrite(string zipPath, string targetDir)
        {
            string fullRoot = Path.GetFullPath(targetDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string dest = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));
                    if (!dest.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) continue;
                    string parent = Path.GetDirectoryName(dest);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    entry.ExtractToFile(dest, true);
                }
            }
        }

        internal void Install(Pick pick, Action<string, long, long> progress)
        {
            if (pick == null) pick = Q4;
            Cancel = false;
            string baseDir = Root;
            Directory.CreateDirectory(baseDir);
            string serverPath = FindServer();
            string modelDir = Path.Combine(baseDir, "models");
            Pick existingModel;
            string foundModel = FindModel(out existingModel);
            bool needModel = foundModel == null || existingModel != pick;
            string modelTarget = Path.Combine(modelDir, pick.File);
            long needed = (serverPath != null ? 0 : ZipSize * 4) + (needModel && !File.Exists(modelTarget) ? pick.Size : 0) + (256L << 20);
            string drive = Path.GetPathRoot(Path.GetFullPath(baseDir));
            if (new DriveInfo(drive).AvailableFreeSpace < needed)
                throw new IOException("Storage too full: the decision model needs " + Engine.Amount(needed) + " free on " + drive.TrimEnd('\\') + ". Pick another folder below.");
            if (serverPath == null)
            {
                string zip = Path.Combine(baseDir, "engine-" + Build + ".zip");
                string folder = Path.Combine(baseDir, "engine-" + Build);
                string staging = folder + ".new";
                try
                {
                    Engine.Fetch(ZipUrl, zip, ZipSize, ZipSha, "the decision engine", progress, delegate { return Cancel; });
                    if (progress != null) progress("Unpacking decision engine...", 0, 0);
                    if (Directory.Exists(staging)) Directory.Delete(staging, true);
                    Directory.CreateDirectory(staging);
                    ExtractOverwrite(zip, staging);
                    if (!File.Exists(Path.Combine(staging, "llama-server.exe"))) throw new IOException(Engine.ServerGone);
                    if (Directory.Exists(folder)) Directory.Delete(folder, true);
                    Directory.Move(staging, folder);
                    try { File.Delete(zip); } catch (Exception) { }
                }
                catch (Exception)
                {
                    try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch (Exception) { }
                    throw;
                }
            }
            if (needModel && !File.Exists(modelTarget))
            {
                Directory.CreateDirectory(modelDir);
                Engine.Fetch(pick.Url, modelTarget, pick.Size, pick.Sha256, pick.Name, progress, delegate { return Cancel; });
            }
            lock (gate) { accelFallback = false; probedBinary = null; pickedGpuDevice = null; gpuTier = 0; }
        }

        internal void InstallCuda(Action<string, long, long> progress)
        {
            Cancel = false;
            string baseDir = Root;
            Directory.CreateDirectory(baseDir);
            long needed = CudaTotalSize * 3 + (256L << 20);
            string drive = Path.GetPathRoot(Path.GetFullPath(baseDir));
            if (new DriveInfo(drive).AvailableFreeSpace < needed)
                throw new IOException("Storage too full: CUDA speedup needs " + Engine.Amount(needed) + " free on " + drive.TrimEnd('\\') + ".");
            string cudaZip = Path.Combine(baseDir, "engine-" + Build + "-cuda.zip");
            string cudartZip = Path.Combine(baseDir, "cudart-" + Build + "-cuda.zip");
            string folder = Path.Combine(baseDir, "engine-" + Build + "-cuda");
            string staging = folder + ".new";
            try
            {
                Engine.Fetch(CudaZipUrl, cudaZip, CudaZipSize, CudaZipSha, "CUDA decision engine (1/2)", progress, delegate { return Cancel; });
                Engine.Fetch(CudartZipUrl, cudartZip, CudartZipSize, CudartZipSha, "CUDA runtime (2/2)", progress, delegate { return Cancel; });
                if (progress != null) progress("Unpacking CUDA engine...", 0, 0);
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
                Directory.CreateDirectory(staging);
                ExtractOverwrite(cudaZip, staging);
                ExtractOverwrite(cudartZip, staging);
                if (!File.Exists(Path.Combine(staging, "llama-server.exe"))) throw new IOException(Engine.ServerGone);
                Stop();
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                Directory.Move(staging, folder);
                try { File.Delete(cudaZip); } catch (Exception) { }
                try { File.Delete(cudartZip); } catch (Exception) { }
                lock (gate) { accelFallback = false; probedBinary = null; pickedGpuDevice = null; gpuTier = 0; }
            }
            catch (Exception)
            {
                try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch (Exception) { }
                throw;
            }
        }

        internal void InstallRocm(Action<string, long, long> progress)
        {
            Cancel = false;
            string baseDir = Root;
            Directory.CreateDirectory(baseDir);
            long needed = RocmZipSize * 3 + (256L << 20);
            string drive = Path.GetPathRoot(Path.GetFullPath(baseDir));
            if (new DriveInfo(drive).AvailableFreeSpace < needed)
                throw new IOException("Storage too full: ROCm speedup needs " + Engine.Amount(needed) + " free on " + drive.TrimEnd('\\') + ".");
            string rocmZip = Path.Combine(baseDir, "engine-" + Build + "-rocm.zip");
            string folder = Path.Combine(baseDir, "engine-" + Build + "-rocm");
            string staging = folder + ".new";
            try
            {
                Engine.Fetch(RocmZipUrl, rocmZip, RocmZipSize, RocmZipSha, "ROCm decision engine", progress, delegate { return Cancel; });
                if (progress != null) progress("Unpacking ROCm engine...", 0, 0);
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
                Directory.CreateDirectory(staging);
                ExtractOverwrite(rocmZip, staging);
                if (!File.Exists(Path.Combine(staging, "llama-server.exe"))) throw new IOException(Engine.ServerGone);
                Stop();
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                Directory.Move(staging, folder);
                try { File.Delete(rocmZip); } catch (Exception) { }
                lock (gate) { accelFallback = false; probedBinary = null; pickedGpuDevice = null; gpuTier = 0; }
            }
            catch (Exception)
            {
                try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch (Exception) { }
                throw;
            }
        }

        internal void Uninstall()
        {
            Stop();
            string baseDir = Root;
            if (string.IsNullOrEmpty(baseDir) || !Directory.Exists(baseDir)) return;
            string[] engineDirs =
            {
                Path.Combine(baseDir, "engine-" + Build + "-cuda"),
                Path.Combine(baseDir, "llama-" + Build + "-cuda"),
                Path.Combine(baseDir, "engine-" + Build + "-rocm"),
                Path.Combine(baseDir, "llama-" + Build + "-rocm"),
                Path.Combine(baseDir, "engine-" + Build),
                Path.Combine(baseDir, "llama-" + Build)
            };
            foreach (string dir in engineDirs)
                try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception) { }
            string[] modelDirs = { Path.Combine(baseDir, "models"), Path.Combine(baseDir, "gguf"), baseDir };
            foreach (Pick candidate in Picks)
                foreach (string dir in modelDirs)
                {
                    string path = Path.Combine(dir, candidate.File);
                    try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { }
                    try { if (File.Exists(path + ".part")) File.Delete(path + ".part"); } catch (Exception) { }
                }
            lock (gate) { accelFallback = false; probedBinary = null; pickedGpuDevice = null; gpuTier = 0; }
        }

        internal string Ensure()
        {
            Pick found;
            string modelPath = FindModel(out found);
            if (modelPath == null) return null;
            string serverPath;
            int tier;
            bool usingAccelerated;
            lock (gate)
            {
                serverPath = FindServer(accelFallback);
                if (serverPath == null) return null;
                usingAccelerated = !accelFallback && (IsCudaPath(serverPath) || IsRocmPath(serverPath));
                bool forceCpu = CpuOnly || Brain.GpuLimit < 0;
                tier = forceCpu ? 4 : gpuTier;
                if (server != null && !server.HasExited && serverTier == tier
                    && string.Equals(serverModel, modelPath, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(serverBinary, serverPath, StringComparison.OrdinalIgnoreCase))
                {
                    quiet.Restart();
                    return "http://127.0.0.1:" + port;
                }
                if (server != null) Stop();
                long vram = Interlocked.Read(ref Brain.Vram);
                if (tier < 4 && YieldMainLocal != null && vram <= (10L << 30))
                {
                    try { YieldMainLocal(); } catch (Exception) { }
                }
                port = Engine.FreePort();
                serverTier = tier;
                serverModel = modelPath;
                serverBinary = serverPath;
                // Graceful VRAM/commit ladder (live-verified on RTX 3060):
                // full GPU -> partial (24) -> light hybrid (12) -> ultra-light hybrid (8 layers, ~1.13 GB, 16.8x faster than CPU).
                // Never silently drops to 22s CPU-only unless explicitly forced; lets Auto fall back to free NVIDIA API or main brain.
                int ctx = tier == 0 ? (vram > 0 && vram <= (10L << 30) ? 2048 : DefaultContext) : tier == 1 ? 2048 : tier == 2 ? 1536 : 1024;
                int ngl = tier == 0 ? 999 : tier == 1 ? 24 : tier == 2 ? 12 : tier == 3 ? 8 : 0;
                bool noRepack = tier >= 1;
                string chosenDevice = null;
                if (tier < 4)
                {
                    if (!string.Equals(probedBinary, serverPath, StringComparison.OrdinalIgnoreCase))
                    {
                        probedBinary = serverPath;
                        pickedGpuDevice = Engine.PickBestGpu(Engine.ListDevices(serverPath));
                        if (!string.IsNullOrEmpty(pickedGpuDevice))
                            Brain.Log("decision", -1, "Multiple GPU devices found; selecting " + pickedGpuDevice + " for decision server.");
                    }
                    chosenDevice = pickedGpuDevice;
                }
                try { server = Spawn(StartInfo(serverPath, modelPath, tier >= 4, port, ctx, Brain.GpuLimit, ngl, noRepack, chosenDevice)); }
                catch (Exception error)
                {
                    Brain.Log("decision", -1, "decision engine couldn't start: " + error.Message);
                    port = 0;
                    if (usingAccelerated && FindVulkanServer() != null)
                    {
                        accelFallback = true;
                        gpuTier = 0;
                        probedBinary = null;
                        pickedGpuDevice = null;
                        Brain.Log("decision", -1, "Accelerated decision engine failed to spawn; falling back to Vulkan.");
                        return Ensure();
                    }
                    return null;
                }
                Engine.Lower(server);
                Engine.Bind(server);
            }
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed.TotalSeconds < 90)
            {
                Process running;
                lock (gate) running = server;
                if (running == null || running.HasExited)
                {
                    bool immediateDriverCrash = usingAccelerated && tier == 0 && waited.Elapsed.TotalSeconds < 2.0;
                    if (usingAccelerated && (immediateDriverCrash || tier >= 3) && FindVulkanServer() != null)
                    {
                        lock (gate) { accelFallback = true; gpuTier = 0; probedBinary = null; pickedGpuDevice = null; }
                        Brain.Log("decision", -1, "Accelerated decision engine (" + (IsRocmPath(serverPath) ? "ROCm" : "CUDA") + ") exited; falling back to Vulkan.");
                        return Ensure();
                    }
                    if (tier < 3)
                    {
                        lock (gate) { if (gpuTier <= tier) gpuTier = tier + 1; }
                        Brain.Log("decision", -1, "decision engine exited at GPU tier " + tier + ", stepping down to tier " + (tier + 1) + ".");
                        return Ensure();
                    }
                    Brain.Log("decision", -1, "decision engine could not fit on GPU; skipping local decision model so Auto can fall back.");
                    return null;
                }
                if (Healthy()) { lock (gate) quiet.Restart(); return Address; }
                Thread.Sleep(250);
            }
            Stop();
            return null;
        }

        private bool Healthy()
        {
            string addr = Address;
            if (addr == null) return false;
            try
            {
                HttpWebRequest request = (HttpWebRequest)NetGate.Open(addr + "/health");
                request.Proxy = null;
                request.Timeout = 1500;
                using (HttpWebResponse response = (HttpWebResponse)NetGate.Response(request))
                    return response.StatusCode == HttpStatusCode.OK;
            }
            catch (WebException) { return false; }
        }

        internal bool Rest(double seconds)
        {
            lock (gate)
            {
                if (server == null || quiet.Elapsed.TotalSeconds < seconds) return false;
                Stop();
                return true;
            }
        }

        internal void Stop()
        {
            lock (gate)
            {
                if (server == null) return;
                try { if (!server.HasExited) { server.Kill(); server.WaitForExit(3000); } }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                server.Dispose();
                server = null;
                port = 0;
            }
        }
    }

    // Fast System-1 decision layer backed by NVIDIA Nemotron 3.5 Decision 8B (/v1/systemone),
    // locally via llama.cpp b13385+ or remotely via NVIDIA's free NIM endpoint.
    internal sealed class DecisionBrain
    {
        internal const string ModeOff = DecisionBrainShared.ModeOff, ModeAuto = DecisionBrainShared.ModeAuto, ModeLuna = DecisionBrainShared.ModeLuna, ModeLocal = DecisionBrainShared.ModeLocal, ModeNvidia = DecisionBrainShared.ModeNvidia;
        internal static readonly string[] Modes = DecisionBrainShared.Modes;
        internal const int MaxTargets = DecisionBrainShared.MaxTargets;
        internal const int TimeoutMs = DecisionBrainShared.TimeoutMs;

        internal double ActionThreshold = 0.68;
        internal double TargetThreshold = 0.72;
        internal double SafeThreshold = 0.65;
        internal double DoneThreshold = 0.72;
        internal double DoneAfterThreshold = 0.85;
        internal double NeedsVisionThreshold = 0.70;
        internal double NeedsConfirmThreshold = 0.65;
        internal double RouteThreshold = 0.68;

        internal readonly DecisionEngine LocalEngine;
        internal readonly DecisionControlCache ControlCache;
        internal Func<bool> LunaAvailable;
        internal Func<bool> LunaConsented;
        internal Func<string> NvidiaKey;
        internal Func<string> ModeGetter;
        // Test/benchmark override: receives (url, bearerOrNull, jsonBody) and returns raw JSON response.
        internal Func<string, string, string, string> Transport;
        private long lunaCooldownUntilTicks;
        private int lunaDisabledUntilPass;
        private int lunaTransientRetries;
        private long lastWarmTicks;
        private string lastLunaStatusNote;

        internal int FastSteps;
        internal int Escalations;
        internal double LastLatencyMs;
        internal string LastBackend;
        internal double LastNeedsVisionProb = -1;
        internal bool LastEscalatedForVision { get { return LastNeedsVisionProb >= NeedsVisionThreshold; } }

        internal DecisionBrain(DecisionEngine engine)
        {
            LocalEngine = engine;
            string cacheDir = engine != null ? Path.GetDirectoryName(Path.GetDirectoryName(engine.Root)) : null;
            ControlCache = new DecisionControlCache(cacheDir);
        }

        internal static string NormalizeMode(string value)
        {
            return DecisionBrainShared.NormalizeMode(value, Environment.GetEnvironmentVariable("CAPRI_DECISION_MODE"));
        }

        internal static string ModeLabel(string mode)
        {
            return DecisionBrainShared.ModeLabel(mode, Environment.GetEnvironmentVariable("CAPRI_DECISION_MODE"));
        }

        internal string Mode
        {
            get { return NormalizeMode(ModeGetter != null ? ModeGetter() : null); }
        }

        internal bool Enabled { get { return Mode != ModeOff; } }

        private bool HasLuna() { return LunaAvailable != null && LunaAvailable(); }
        internal bool CloudLunaAllowed(string mode)
        {
            if (mode == ModeLuna) return true;
            return mode == ModeAuto && LunaConsented != null && LunaConsented();
        }
        internal bool CanUseLunaCloud { get { return CloudLunaAllowed(Mode) && HasLuna() && !LunaInCooldown() && Interlocked.CompareExchange(ref lunaDisabledUntilPass, 0, 0) == 0; } }
        private bool LunaInCooldown() { return DateTime.UtcNow.Ticks < Interlocked.Read(ref lunaCooldownUntilTicks); }
        internal void NotifyLunaPassActivated()
        {
            Interlocked.Exchange(ref lunaDisabledUntilPass, 0);
            Interlocked.Exchange(ref lunaCooldownUntilTicks, 0);
            Interlocked.Exchange(ref lunaTransientRetries, 0);
            lastLunaStatusNote = null;
        }
        internal void ResetLunaBackoff()
        {
            Interlocked.Exchange(ref lunaDisabledUntilPass, 0);
            Interlocked.Exchange(ref lunaCooldownUntilTicks, 0);
            Interlocked.Exchange(ref lunaTransientRetries, 0);
            lastLunaStatusNote = null;
        }

        internal string StatusNote()
        {
            string mode = Mode;
            Pick installed = LocalEngine != null ? LocalEngine.Installed() : null;
            bool hasLuna = HasLuna();
            bool lunaAllowed = CloudLunaAllowed(mode);
            string key = NvidiaKey != null ? NvidiaKey() : null;
            bool hasNvidia = DecisionBrainShared.IsNvidiaKey(key);
            string tag = LocalEngine != null ? LocalEngine.BackendTag : "Vulkan";
            if (mode == ModeOff) return installed != null ? "Installed locally (" + tag + ", off)." : "Main brain runs every step.";
            if (mode == ModeLuna) return hasLuna ? (Interlocked.CompareExchange(ref lunaDisabledUntilPass, 0, 0) != 0 ? "Free GPT-6 Luna ended — redeem a pass to resume." : LunaInCooldown() ? (lastLunaStatusNote ?? "Luna Decisions cooling down.") : "Ready on Free GPT-6 Luna.") : "7-day Free GPT-6 Luna event unavailable.";
            if (mode == ModeLocal) return installed != null ? "Ready on this PC (" + tag + ")." : "Not downloaded yet. Click Install below.";
            if (mode == ModeNvidia) return hasNvidia ? "Ready on your free NVIDIA key." : "Add a free NVIDIA key in Brain.";
            if (installed != null) return "Local-only fast path + Nemotron 8B (" + tag + ").";
            if (lunaAllowed && hasLuna) return Interlocked.CompareExchange(ref lunaDisabledUntilPass, 0, 0) != 0 ? "Local Tier 0 active (Luna ended — redeem a pass)." : LunaInCooldown() ? (lastLunaStatusNote ?? "Local Tier 0 active (Luna cooling down).") : "Using local Tier 0 + Free GPT-6 Luna Decisions.";
            if (hasNvidia) return "Using local Tier 0 + your free NVIDIA key.";
            return "Local Tier 0 active (privacy-safe; no cloud calls).";
        }

        internal bool ResolveEndpoint(out string url, out string bearer, out string backend)
        {
            url = null;
            bearer = null;
            backend = null;
            string mode = Mode;
            if (mode == ModeOff) return false;
            if (Transport != null)
            {
                if (mode == ModeLuna) { url = DecisionBrainShared.LunaDecisionsUrl(Brain.Luna); backend = "luna"; return true; }
                if (mode == ModeNvidia) { url = DecisionBrainShared.NvidiaSystemOneUrl(Brain.Nvidia); bearer = NvidiaKey != null ? NvidiaKey() : null; backend = "nvidia"; return true; }
                url = "http://127.0.0.1:0/v1/systemone";
                backend = "local";
                return true;
            }
            bool wantLocal = mode == ModeLocal || mode == ModeAuto;
            bool wantLuna = CloudLunaAllowed(mode);
            bool wantNvidia = mode == ModeNvidia || mode == ModeAuto;
            if (wantLocal && LocalEngine != null && LocalEngine.ReadyOnDisk)
            {
                string addr = LocalEngine.Ensure();
                if (addr != null) { url = addr + "/v1/systemone"; backend = "local"; return true; }
            }
            if (wantLuna && HasLuna() && !LunaInCooldown() && Interlocked.CompareExchange(ref lunaDisabledUntilPass, 0, 0) == 0)
            {
                string lunaUrl = DecisionBrainShared.LunaDecisionsUrl(Brain.Luna);
                if (!string.IsNullOrEmpty(lunaUrl)) { url = lunaUrl; backend = "luna"; return true; }
            }
            if (wantNvidia)
            {
                string key = NvidiaKey != null ? NvidiaKey() : null;
                if (DecisionBrainShared.IsNvidiaKey(key))
                {
                    url = DecisionBrainShared.NvidiaSystemOneUrl(Brain.Nvidia);
                    bearer = key;
                    backend = "nvidia";
                    return true;
                }
            }
            return false;
        }

        internal void WarmConnection()
        {
            if (!Enabled || Transport != null) return;
            long now = DateTime.UtcNow.Ticks;
            long prev = Interlocked.Read(ref lastWarmTicks);
            if (prev > 0 && now - prev < TimeSpan.FromSeconds(45).Ticks) return;
            if (Interlocked.CompareExchange(ref lastWarmTicks, now, prev) != prev) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string url, bearer, backend;
                    if (!ResolveEndpoint(out url, out bearer, out backend)) return;
                    if (backend == "luna" && !string.IsNullOrWhiteSpace(Brain.Luna))
                    {
                        string modelsUrl = Brain.Luna.Trim().TrimEnd('/') + "/v1/models";
                        HttpWebRequest req = (HttpWebRequest)NetGate.Open(modelsUrl, "brain");
                        req.Method = "GET";
                        req.Timeout = 1500;
                        req.ReadWriteTimeout = 1500;
                        req.KeepAlive = true;
                        req.AllowAutoRedirect = false;
                        try
                        {
                            using (HttpWebResponse resp = (HttpWebResponse)NetGate.Response(req, redirects: false)) { }
                        }
                        catch (WebException we)
                        {
                            if (we.Response != null) we.Response.Dispose();
                        }
                    }
                }
                catch (Exception) { }
            });
        }

        private List<string[]> ResolveCandidates()
        {
            List<string[]> list = new List<string[]>();
            string mode = Mode;
            if (mode == ModeOff) return list;
            if (Transport != null)
            {
                string u, b, bk;
                if (ResolveEndpoint(out u, out b, out bk)) list.Add(new[] { u, b, bk });
                return list;
            }
            bool wantLocal = mode == ModeLocal || mode == ModeAuto;
            bool wantLuna = CloudLunaAllowed(mode);
            bool wantNvidia = mode == ModeNvidia || mode == ModeAuto;
            if (wantLocal && LocalEngine != null && LocalEngine.ReadyOnDisk)
            {
                string addr = LocalEngine.Ensure();
                if (addr != null) list.Add(new[] { addr + "/v1/systemone", null, "local" });
            }
            if (wantLuna && HasLuna() && !LunaInCooldown() && Interlocked.CompareExchange(ref lunaDisabledUntilPass, 0, 0) == 0)
            {
                string lunaUrl = DecisionBrainShared.LunaDecisionsUrl(Brain.Luna);
                if (!string.IsNullOrEmpty(lunaUrl)) list.Add(new[] { lunaUrl, null, "luna" });
            }
            if (wantNvidia)
            {
                string key = NvidiaKey != null ? NvidiaKey() : null;
                if (DecisionBrainShared.IsNvidiaKey(key))
                {
                    string nvUrl = DecisionBrainShared.NvidiaSystemOneUrl(Brain.Nvidia);
                    if (!string.IsNullOrEmpty(nvUrl)) list.Add(new[] { nvUrl, key, "nvidia" });
                }
            }
            return list;
        }

        internal DecisionResponse Query(string state, List<DecisionQuestion> questions)
        {
            List<string[]> candidates = ResolveCandidates();
            if (candidates.Count == 0) return null;
            for (int i = 0; i < candidates.Count; i++)
            {
                string url = candidates[i][0];
                string bearer = candidates[i][1];
                string backend = candidates[i][2];
                string payload = backend == "luna"
                    ? DecisionBrainShared.BuildOpenAiDecisionsRequestJson(Brain.LunaModel, state, questions)
                    : BuildRequestJson(backend == "nvidia" ? DecisionEngine.NvidiaModelId : null, state, questions);
                Stopwatch sw = Stopwatch.StartNew();
                string raw;
                try
                {
                    if (Transport != null) raw = Transport(url, bearer, payload);
                    else if (backend == "luna") raw = PostLunaJson(url, payload);
                    else raw = PostJson(url, bearer, payload, backend == "local");
                }
                catch (Exception error)
                {
                    Brain.Log("decision", (int)sw.ElapsedMilliseconds, backend + (backend == "luna" ? " /v1/decisions" : " /v1/systemone") + " failed: " + error.Message);
                    continue;
                }
                sw.Stop();
                if (string.IsNullOrWhiteSpace(raw)) continue;
                DecisionResponse parsed = ParseResponseJson(raw);
                if (parsed == null) continue;
                parsed.LatencyMs = sw.Elapsed.TotalMilliseconds;
                parsed.Backend = backend;
                parsed.Raw = raw;
                LastLatencyMs = parsed.LatencyMs;
                LastBackend = backend;
                return parsed;
            }
            return null;
        }

        internal void ApplyLunaErrorBackoff(int status, string errorBody, string resetsHeader)
        {
            string code = null;
            try
            {
                object rootObj;
                if (!string.IsNullOrEmpty(errorBody) && PluginJson.TryParse(errorBody, out rootObj))
                {
                    Dictionary<string, object> root = PluginJson.Map(rootObj);
                    Dictionary<string, object> err = root != null ? PluginJson.Map(root.ContainsKey("error") ? root["error"] : null) : null;
                    code = err != null ? PluginJson.Str(err, "code") : null;
                }
            }
            catch (Exception) { }
            if (status == 503 && string.Equals(code, "luna_ended", StringComparison.Ordinal))
            {
                Interlocked.Exchange(ref lunaDisabledUntilPass, 1);
                lastLunaStatusNote = "Free GPT-6 Luna ended — redeem a pass to resume.";
                return;
            }
            if (status == 429 && string.Equals(code, "luna_decisions_used", StringComparison.Ordinal))
            {
                long resetTicks;
                if (DecisionBrainShared.ParseIsoUtcTicks(resetsHeader, out resetTicks) && resetTicks > DateTime.UtcNow.Ticks)
                    Interlocked.Exchange(ref lunaCooldownUntilTicks, resetTicks);
                else
                    Interlocked.Exchange(ref lunaCooldownUntilTicks, DateTime.UtcNow.AddHours(1).Ticks);
                lastLunaStatusNote = "Luna daily decision cap hit — resumes at UTC midnight.";
                return;
            }
            if (status == 429 && string.Equals(code, "luna_pool_full", StringComparison.Ordinal))
            {
                int jitterSec = Math.Abs(Environment.TickCount) % 121;
                Interlocked.Exchange(ref lunaCooldownUntilTicks, DateTime.UtcNow.AddSeconds(900 + jitterSec).Ticks);
                lastLunaStatusNote = "Shared Luna pool full — cooling down 15 min.";
                return;
            }
            if (status == 429 || status == 502 || status == 503)
            {
                int attempt = Math.Min(2, Interlocked.Increment(ref lunaTransientRetries) - 1);
                int sec = attempt == 0 ? 30 : attempt == 1 ? 60 : 120;
                Interlocked.Exchange(ref lunaCooldownUntilTicks, DateTime.UtcNow.AddSeconds(sec).Ticks);
                lastLunaStatusNote = "Luna Decisions cooling down (" + sec + "s).";
            }
        }

        private string PostLunaJson(string url, string body)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            string path = new Uri(url).AbsolutePath;
            bool retriedClock = false, retriedKey = false;
            while (true)
            {
                HttpWebRequest request = (HttpWebRequest)NetGate.Open(url, "brain");
                request.Method = "POST";
                request.ContentType = "application/json";
                request.Accept = "application/json";
                request.AllowAutoRedirect = false;
                request.Timeout = TimeoutMs;
                request.ReadWriteTimeout = TimeoutMs;
                request.KeepAlive = true;
                if (request.ServicePoint != null)
                {
                    request.ServicePoint.Expect100Continue = false;
                    request.ServicePoint.MaxIdleTime = 120000;
                    try { request.ServicePoint.SetTcpKeepAlive(true, 30000, 10000); } catch (Exception) { }
                }
                string signErr;
                long signedAt;
                if (!MaxPass.SignLunaRequest(request, "POST", path, bytes, out signErr, out signedAt, retriedKey))
                    throw new IOException(signErr ?? "Couldn't sign in for Free GPT-6 Luna Decisions.");
                request.ContentLength = bytes.Length;
                try
                {
                    using (Stream stream = NetGate.Stream(request)) stream.Write(bytes, 0, bytes.Length);
                    using (HttpWebResponse response = (HttpWebResponse)NetGate.Response(request, redirects: false))
                    using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    {
                        Interlocked.Exchange(ref lunaTransientRetries, 0);
                        lastLunaStatusNote = null;
                        return reader.ReadToEnd();
                    }
                }
                catch (WebException error)
                {
                    HttpWebResponse resp = error.Response as HttpWebResponse;
                    if (resp != null)
                    {
                        int status = (int)resp.StatusCode;
                        if (status == 401 && !retriedClock && MaxPass.TrySyncClockFromHeaders(resp.Headers, signedAt))
                        {
                            resp.Dispose();
                            retriedClock = true;
                            continue;
                        }
                        if (status == 401 && !retriedKey)
                        {
                            resp.Dispose();
                            retriedKey = true;
                            continue;
                        }
                        string errBody = null;
                        string resets = null;
                        try
                        {
                            resets = resp.Headers["capri-luna-resets"];
                            using (StreamReader er = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) errBody = er.ReadToEnd();
                        }
                        catch (Exception) { }
                        if (status == 429 || status == 502 || status == 503)
                            ApplyLunaErrorBackoff(status, errBody, resets);
                        resp.Dispose();
                    }
                    throw;
                }
            }
        }

        private static string PostJson(string url, string bearer, string body, bool local)
        {
            HttpWebRequest request = (HttpWebRequest)NetGate.Open(url, local ? null : "brain");
            request.Method = "POST";
            request.ContentType = "application/json";
            request.Accept = "application/json";
            request.Timeout = TimeoutMs;
            request.ReadWriteTimeout = TimeoutMs;
            request.KeepAlive = true;
            if (request.ServicePoint != null) request.ServicePoint.Expect100Continue = false;
            if (local) request.Proxy = null;
            if (!string.IsNullOrEmpty(bearer)) request.Headers["Authorization"] = "Bearer " + bearer;
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            request.ContentLength = bytes.Length;
            using (Stream stream = NetGate.Stream(request)) stream.Write(bytes, 0, bytes.Length);
            using (HttpWebResponse response = (HttpWebResponse)NetGate.Response(request))
            using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                return reader.ReadToEnd();
        }

        internal static string BuildRequestJson(string modelId, string state, List<DecisionQuestion> questions)
        {
            return DecisionBrainShared.BuildRequestJson(modelId, state, questions);
        }

        internal static DecisionResponse ParseResponseJson(string json)
        {
            return DecisionBrainShared.ParseResponseJson(json);
        }

        private static bool IsRejectedLiteral(string text)
        {
            return Computer.Placeholder(text) || Computer.StandIn(text);
        }

        // Extracts exact literal text explicitly requested by the user's goal (quoted strings, "type X into ...", "search ... for X").
        // Never invents or paraphrases text; returns null when free-form text generation is required.
        internal static string ExtractLiteralText(string task)
        {
            return DecisionBrainShared.ExtractLiteralText(task, IsRejectedLiteral);
        }

        internal static List<Target> ShortlistTargets(Sight sight, string task, int limit = MaxTargets)
        {
            List<Target> kept = new List<Target>();
            if (sight == null || sight.Targets == null || sight.Targets.Count == 0 || limit <= 0) return kept;
            List<DecisionTarget> mapped = new List<DecisionTarget>(sight.Targets.Count);
            List<Target> originals = new List<Target>(sight.Targets.Count);
            for (int i = 0; i < sight.Targets.Count; i++)
            {
                Target target = sight.Targets[i];
                if (target == null) continue;
                originals.Add(target);
                mapped.Add(new DecisionTarget
                {
                    Number = target.Number,
                    Role = target.Role,
                    Name = target.Name,
                    Value = target.Value,
                    Line = target.Line,
                    Page = target.Page,
                    Focused = target.Focused,
                    UnderCursor = target.UnderCursor,
                    WindowButton = Computer.WindowButton(sight, target)
                });
            }
            List<int> order = DecisionBrainShared.ShortlistOrder(mapped, task, limit);
            for (int i = 0; i < order.Count; i++) kept.Add(originals[order[i]]);
            return kept;
        }

        private static List<DecisionTarget> MapTargets(Sight sight)
        {
            List<DecisionTarget> mapped = new List<DecisionTarget>(sight.Targets.Count);
            for (int i = 0; i < sight.Targets.Count; i++)
            {
                Target target = sight.Targets[i];
                if (target == null) continue;
                mapped.Add(new DecisionTarget
                {
                    Number = target.Number,
                    Role = target.Role,
                    Name = target.Name,
                    Value = target.Value,
                    Line = target.Line,
                    Page = target.Page,
                    Focused = target.Focused,
                    UnderCursor = target.UnderCursor,
                    WindowButton = Computer.WindowButton(sight, target),
                    Id = target.Id,
                    Secret = target.Secret,
                    NormalizedName = DecisionBrainShared.NormalizeLabel(target.Name)
                });
            }
            return mapped;
        }

        internal DecisionStep TryDirectComputerStep(string task, Sight sight)
        {
            if (sight == null || sight.Targets == null || sight.Targets.Count == 0 || string.IsNullOrWhiteSpace(task)) return null;
            Stopwatch sw = Stopwatch.StartNew();
            // Tier 0B: Learned per-app control cache (< 0.1 ms).
            if (ControlCache != null && !string.IsNullOrEmpty(sight.Program))
            {
                Target cached = ControlCache.Lookup(sight.Program, task, sight);
                if (cached != null)
                {
                    sw.Stop();
                    return new DecisionStep
                    {
                        Tool = "click",
                        Args = new ToolArguments { Target = cached.Number.ToString(CultureInfo.InvariantCulture) },
                        ActionConfidence = 1.0,
                        TargetConfidence = 1.0,
                        SafeProbability = 1.0,
                        LatencyMs = Math.Max(0.05, sw.Elapsed.TotalMilliseconds),
                        Backend = "cache",
                        FromCache = true,
                        SingleStepDone = DecisionBrainShared.LooksSingleStep(task, "click"),
                        Summary = "cache " + sw.Elapsed.TotalMilliseconds.ToString("0.00", CultureInfo.InvariantCulture) + " ms -> click:t" + cached.Number
                    };
                }
            }
            List<DecisionTarget> mapped = MapTargets(sight);
            Dictionary<int, Target> byNum = new Dictionary<int, Target>();
            for (int i = 0; i < sight.Targets.Count; i++)
            {
                Target target = sight.Targets[i];
                if (target != null) byNum[target.Number] = target;
            }
            // Tier 0C-type: Direct literal typing into uniquely matched edit box.
            DecisionTarget typeTarget;
            string typeLiteral;
            if (DecisionBrainShared.TryDirectTypeInto(mapped, task, out typeTarget, out typeLiteral) && !IsRejectedLiteral(typeLiteral))
            {
                Target pickedBox;
                if (byNum.TryGetValue(typeTarget.Number, out pickedBox) && !pickedBox.Secret)
                {
                    sw.Stop();
                    ToolArguments tArgs = new ToolArguments { Target = pickedBox.Number.ToString(CultureInfo.InvariantCulture), Text = typeLiteral };
                    if (Regex.IsMatch(task, @"\b(and\s+(?:press|hit)\s+enter|submit|search)\b", RegexOptions.IgnoreCase)) tArgs.Enter = "yes";
                    return new DecisionStep
                    {
                        Tool = "type",
                        Args = tArgs,
                        ActionConfidence = 1.0,
                        TargetConfidence = 1.0,
                        SafeProbability = 1.0,
                        LatencyMs = Math.Max(0.05, sw.Elapsed.TotalMilliseconds),
                        Backend = "direct",
                        SingleStepDone = DecisionBrainShared.LooksSingleStep(task, "type"),
                        Summary = "direct " + sw.Elapsed.TotalMilliseconds.ToString("0.00", CultureInfo.InvariantCulture) + " ms -> type:t" + pickedBox.Number
                    };
                }
            }
            // Tier 0C-click: Pre-normalized BM25 + trigram matcher over full Sight.Targets (up to 400).
            DecisionTarget matched = DecisionBrainShared.TryDirectTargetMatch(mapped, task);
            if (matched == null) return null;
            Target picked;
            if (!byNum.TryGetValue(matched.Number, out picked)) return null;
            sw.Stop();
            ToolArguments args = new ToolArguments { Target = picked.Number.ToString(CultureInfo.InvariantCulture) };
            return new DecisionStep
            {
                Tool = "click",
                Args = args,
                ActionConfidence = 1.0,
                TargetConfidence = 1.0,
                SafeProbability = 1.0,
                LatencyMs = Math.Max(0.05, sw.Elapsed.TotalMilliseconds),
                Backend = "direct",
                SingleStepDone = DecisionBrainShared.LooksSingleStep(task, "click"),
                Summary = "direct " + sw.Elapsed.TotalMilliseconds.ToString("0.00", CultureInfo.InvariantCulture) + " ms -> click:t" + picked.Number
            };
        }

        // Attempts one fast System-1 computer-use decision on a UIA-visible screen.
        // Compact ~200-token encoding + 4-question single pass (move, done_after, needs_vision, needs_confirmation).
        internal DecisionStep DecideComputerStep(string task, List<string> steps, Sight sight, int still, string nudge)
        {
            return DecideComputerStep(task, steps, sight, still, nudge, false, null);
        }

        internal DecisionStep DecideComputerStep(string task, List<string> steps, Sight sight, int still, string nudge, bool includeRoute, Action<DecisionRoute> onRoute)
        {
            if (!Enabled || sight == null || sight.Targets == null || sight.Targets.Count == 0) return null;
            bool benignNudge = !string.IsNullOrEmpty(nudge)
                && (nudge.IndexOf("Your last step changed the screen", StringComparison.Ordinal) >= 0
                    || nudge.IndexOf("The page now shows results for", StringComparison.Ordinal) >= 0);
            LastNeedsVisionProb = -1;
            if (still >= 2 || (!string.IsNullOrEmpty(nudge) && !benignNudge)) { Escalations++; return null; }

            if (Transport == null && (steps == null || steps.Count == 0))
            {
                DecisionStep direct = TryDirectComputerStep(task, sight);
                if (direct != null)
                {
                    FastSteps++;
                    LastBackend = direct.Backend;
                    LastLatencyMs = direct.LatencyMs;
                    Brain.Log("decision", 0, direct.Summary);
                    return direct;
                }
            }

            Target underCursor = RapidVoice.MentionsCursor(task) ? RapidVoice.TagCursorTarget(sight, RapidVoice.CursorAtFunc()) : null;
            List<Target> shortlist = ShortlistTargets(sight, task, MaxTargets);
            if (shortlist.Count == 0) { Escalations++; return null; }

            List<DecisionTarget> shortMapped = new List<DecisionTarget>(shortlist.Count);
            Dictionary<string, Target> byKey = new Dictionary<string, Target>(StringComparer.Ordinal);
            List<KeyValuePair<string, string>> moveCriteria = new List<KeyValuePair<string, string>>();
            string literal = ExtractLiteralText(task);
            DecisionTarget cursorMapped = null;
            foreach (Target t in shortlist)
            {
                DecisionTarget dt = new DecisionTarget
                {
                    Number = t.Number,
                    Role = t.Role,
                    Name = t.Name,
                    Value = t.Value,
                    Line = t.Line,
                    Page = t.Page,
                    Focused = t.Focused,
                    UnderCursor = t.UnderCursor
                };
                shortMapped.Add(dt);
                if (underCursor != null && t.Number == underCursor.Number) cursorMapped = dt;
                string key = "t" + t.Number;
                byKey[key] = t;
                if (literal != null && t.Line)
                    moveCriteria.Add(new KeyValuePair<string, string>("type:" + key, "Type L into " + t.Number));
                else
                    moveCriteria.Add(new KeyValuePair<string, string>("click:" + key, "Click " + t.Number));
            }
            moveCriteria.Add(new KeyValuePair<string, string>("press_enter", "Enter"));
            moveCriteria.Add(new KeyValuePair<string, string>("scroll_down", "Scroll down"));
            moveCriteria.Add(new KeyValuePair<string, string>("scroll_up", "Scroll up"));
            moveCriteria.Add(new KeyValuePair<string, string>("back", "Browser back"));
            moveCriteria.Add(new KeyValuePair<string, string>("open_app", "Open named app"));
            moveCriteria.Add(new KeyValuePair<string, string>("open_web", "Open named site"));
            if (steps != null && steps.Count > 0)
                moveCriteria.Add(new KeyValuePair<string, string>("done", "Goal satisfied"));
            moveCriteria.Add(new KeyValuePair<string, string>("escalate", "Complex/missing/risky"));

            string compactState = DecisionBrainShared.FormatCompactState(task, sight.Title, sight.Program, literal, steps, shortMapped, cursorMapped);
            List<DecisionQuestion> questions = new List<DecisionQuestion>();
            if (includeRoute)
            {
                questions.Add(DecisionQuestion.Choice("route", "Classify user message.", new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("chat", "Conversation or question."),
                    new KeyValuePair<string, string>("tool", "Single utility action."),
                    new KeyValuePair<string, string>("computer_use", "Desktop UI task.")
                }));
            }
            questions.Add(DecisionQuestion.Choice("move", "Best immediate next step for G, or escalate.", moveCriteria));
            questions.Add(DecisionQuestion.Noul("done_after", "Will doing the chosen move completely finish G with no further steps needed?"));
            questions.Add(DecisionQuestion.Noul("needs_vision", "Does G target an icon, canvas, or visual item missing from C?"));
            questions.Add(DecisionQuestion.Noul("needs_confirmation", "Is the chosen move destructive, financial, or sending/posting something G did not explicitly request?"));

            DecisionResponse response = Query(compactState, questions);
            if (response == null) { Escalations++; return null; }

            if (includeRoute && onRoute != null)
            {
                DecisionAnswer rAns;
                if (response.Answers.TryGetValue("route", out rAns) && !string.IsNullOrEmpty(rAns.Choice))
                    onRoute(new DecisionRoute { Kind = rAns.Choice, Confidence = rAns.EffectiveConfidence, LatencyMs = response.LatencyMs, Backend = response.Backend });
            }

            DecisionAnswer moveAns;
            if (!response.Answers.TryGetValue("move", out moveAns) || string.IsNullOrEmpty(moveAns.Choice)) { Escalations++; return null; }
            DecisionAnswer doneAns, visionAns, confirmAns;
            response.Answers.TryGetValue("done_after", out doneAns);
            response.Answers.TryGetValue("needs_vision", out visionAns);
            response.Answers.TryGetValue("needs_confirmation", out confirmAns);
            double doneAfterProb = doneAns != null ? doneAns.Noul : -1;
            double needsVisionProb = visionAns != null ? visionAns.Noul : -1;
            double needsConfirmProb = confirmAns != null ? confirmAns.Noul : -1;
            LastNeedsVisionProb = needsVisionProb;

            string chosen = moveAns.Choice;
            double conf = moveAns.EffectiveConfidence;
            if (chosen == "escalate" || !DecisionBrainShared.MarginAccepts(moveAns, ActionThreshold))
            {
                Escalations++;
                Brain.Log("decision", (int)response.LatencyMs, response.Backend + " escalated (" + chosen + ", conf=" + conf.ToString("0.00", CultureInfo.InvariantCulture) + ", vis=" + needsVisionProb.ToString("0.00", CultureInfo.InvariantCulture) + ")");
                return null;
            }
            if (needsConfirmProb >= NeedsConfirmThreshold)
            {
                Escalations++;
                Brain.Log("decision", (int)response.LatencyMs, response.Backend + " escalated by needs_confirmation=" + needsConfirmProb.ToString("0.00", CultureInfo.InvariantCulture));
                return null;
            }

            string tool = null;
            ToolArguments args = new ToolArguments();
            if (chosen.StartsWith("click:", StringComparison.Ordinal))
            {
                Target picked;
                if (!byKey.TryGetValue(chosen.Substring(6), out picked)) { Escalations++; return null; }
                tool = "click";
                args.Target = picked.Number.ToString(CultureInfo.InvariantCulture);
            }
            else if (chosen.StartsWith("type:", StringComparison.Ordinal))
            {
                Target picked;
                if (literal == null || !byKey.TryGetValue(chosen.Substring(5), out picked)) { Escalations++; return null; }
                if (picked.Secret && !Security.On(Security.Secrets)) { Escalations++; return null; }
                tool = "type";
                args.Target = picked.Number.ToString(CultureInfo.InvariantCulture);
                args.Text = literal;
                if (Regex.IsMatch(task ?? "", @"\b(send|search|submit|enter)\b", RegexOptions.IgnoreCase)) args.Enter = "yes";
            }
            else if (chosen == "press_enter") { tool = "press"; args.Keys = "enter"; }
            else if (chosen == "back") { tool = "press"; args.Keys = "alt+left"; }
            else if (chosen == "scroll_down" || chosen == "scroll_up") { tool = "scroll"; args.Direction = chosen == "scroll_up" ? "up" : "down"; }
            else if (chosen == "open_app" || chosen == "open_web")
            {
                DecisionMacroPlan macro = DecisionBrainShared.TryCompileSafeMacro(task);
                if (macro == null || macro.Steps.Count == 0) { Escalations++; return null; }
                tool = macro.Steps[0].Tool;
                args = macro.Steps[0].Args;
            }
            else if (chosen == "done")
            {
                if (steps == null || steps.Count == 0 || conf < DoneThreshold) { Escalations++; return null; }
                tool = "done";
                args.Text = "Done.";
            }
            else
            {
                Escalations++;
                return null;
            }

            FastSteps++;
            DecisionStep step = new DecisionStep
            {
                Tool = tool,
                Args = args,
                ActionConfidence = moveAns.ChoiceConfidence,
                TargetConfidence = conf,
                SafeProbability = needsConfirmProb >= 0 ? 1.0 - needsConfirmProb : conf,
                LatencyMs = response.LatencyMs,
                Backend = response.Backend,
                DoneAfterProb = doneAfterProb,
                NeedsVisionProb = needsVisionProb,
                NeedsConfirmProb = needsConfirmProb,
                SingleStepDone = doneAfterProb >= DoneAfterThreshold || DecisionBrainShared.LooksSingleStep(task, tool),
                Summary = response.Backend + " " + response.LatencyMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms -> " + chosen
                    + " (conf=" + conf.ToString("0.00", CultureInfo.InvariantCulture) + ")"
            };
            Brain.Log("decision", (int)response.LatencyMs, step.Summary);
            return step;
        }

        // Tier 3A-1: Cropped Set-of-Marks visual decision via /luna/v1/decisions input_image (privacy-gated to Luna / opt-in users).
        internal DecisionStep DecideVisionBoxes(string task, byte[] jpegBytes, IList<Target> boxes, Sight sight = null)
        {
            if (!CanUseLunaCloud || jpegBytes == null || jpegBytes.Length == 0 || boxes == null || boxes.Count == 0) return null;
            string b64 = Convert.ToBase64String(jpegBytes);
            if (b64.Length > 120000) return null;
            StringBuilder inputSb = new StringBuilder(b64.Length + 512);
            inputSb.Append("[{\"type\":\"input_text\",\"text\":").Append(PluginJson.Quote("G:" + (task ?? "") + "\nPick numbered box:")).Append("},");
            inputSb.Append("{\"type\":\"input_image\",\"image_url\":").Append(PluginJson.Quote("data:image/jpeg;base64," + b64)).Append(",\"detail\":\"low\"}]");
            List<KeyValuePair<string, string>> choices = new List<KeyValuePair<string, string>>();
            Dictionary<string, Target> byKey = new Dictionary<string, Target>(StringComparer.Ordinal);
            for (int i = 0; i < boxes.Count && i < 24; i++)
            {
                Target b = boxes[i];
                if (b == null || b.Number <= 0) continue;
                // Ensure sight.Find(args.Target) in Computer.Risk & Perform will resolve this exact box.
                if (sight != null && sight.Find(b.Number.ToString(CultureInfo.InvariantCulture)) == null) continue;
                string key = "b" + b.Number;
                if (byKey.ContainsKey(key)) continue;
                byKey[key] = b;
                choices.Add(new KeyValuePair<string, string>(key, string.IsNullOrEmpty(b.Name) ? "Box " + b.Number : b.Name));
            }
            if (choices.Count == 0) return null;
            choices.Add(new KeyValuePair<string, string>("escalate", "Not visible / complex"));
            StringBuilder reqSb = new StringBuilder(inputSb.Length + 1024);
            reqSb.Append("{\"model\":").Append(PluginJson.Quote(Brain.LunaModel));
            reqSb.Append(",\"input\":").Append(inputSb.ToString());
            reqSb.Append(",\"questions\":[{\"type\":\"choice\",\"name\":\"move\",\"instructions\":\"Pick the numbered box that finishes G.\",\"choices\":[");
            for (int i = 0; i < choices.Count; i++)
            {
                if (i > 0) reqSb.Append(',');
                reqSb.Append("{\"value\":").Append(PluginJson.Quote(choices[i].Key)).Append(",\"description\":").Append(PluginJson.Quote(choices[i].Value)).Append('}');
            }
            reqSb.Append("]},{\"type\":\"predicate\",\"name\":\"done_after\",\"instructions\":\"Will clicking that box finish G?\"},");
            reqSb.Append("{\"type\":\"predicate\",\"name\":\"needs_confirmation\",\"instructions\":\"Is clicking that box destructive, financial, or sending?\"}]}");

            string url = DecisionBrainShared.LunaDecisionsUrl(Brain.Luna);
            Stopwatch sw = Stopwatch.StartNew();
            string raw;
            try { raw = Transport != null ? Transport(url, null, reqSb.ToString()) : PostLunaJson(url, reqSb.ToString()); }
            catch (Exception) { return null; }
            sw.Stop();
            DecisionResponse res = ParseResponseJson(raw);
            DecisionAnswer moveAns;
            if (res == null || !res.Answers.TryGetValue("move", out moveAns) || !DecisionBrainShared.MarginAccepts(moveAns, ActionThreshold)) return null;
            DecisionAnswer confirmAns, doneAns;
            res.Answers.TryGetValue("needs_confirmation", out confirmAns);
            res.Answers.TryGetValue("done_after", out doneAns);
            if (confirmAns != null && confirmAns.Noul >= NeedsConfirmThreshold) return null;
            Target picked;
            if (!byKey.TryGetValue(moveAns.Choice, out picked)) return null;
            if (sight != null && sight.Find(picked.Number.ToString(CultureInfo.InvariantCulture)) == null) return null;
            return new DecisionStep
            {
                Tool = "click",
                Args = new ToolArguments { Target = picked.Number.ToString(CultureInfo.InvariantCulture) },
                ActionConfidence = moveAns.ChoiceConfidence,
                TargetConfidence = moveAns.EffectiveConfidence,
                LatencyMs = sw.Elapsed.TotalMilliseconds,
                Backend = "luna-vision",
                DoneAfterProb = doneAns != null ? doneAns.Noul : -1,
                NeedsConfirmProb = confirmAns != null ? confirmAns.Noul : -1,
                SingleStepDone = doneAns != null && doneAns.Noul >= DoneAfterThreshold,
                Summary = "luna-vision " + sw.Elapsed.TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture) + " ms -> " + moveAns.Choice
            };
        }

        // Fast System-1 triage deciding whether a user message is plain chat, a direct tool call, or a multi-step computer job.
        internal DecisionRoute RouteUtterance(string utterance, bool inGame)
        {
            if (!Enabled || string.IsNullOrWhiteSpace(utterance)) return null;
            List<KeyValuePair<string, string>> criteria = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("chat", "Casual conversation, opinion, joke, or question needing no PC action."),
                new KeyValuePair<string, string>("tool", "Quick single PC/utility action like opening an app, skipping a song, checking weather, or setting a reminder."),
                new KeyValuePair<string, string>("computer_use", "Multi-step interactive desktop task clicking, typing, navigating websites/apps, or playing a game.")
            };
            string state = "User message: " + utterance + "\nGame in front: " + (inGame ? "yes" : "no");
            DecisionResponse res = Query(state, new List<DecisionQuestion>
            {
                DecisionQuestion.Choice("route", "Classify how the assistant should handle this user message.", criteria)
            });
            DecisionAnswer ans;
            if (res == null || !res.Answers.TryGetValue("route", out ans) || string.IsNullOrEmpty(ans.Choice) || ans.EffectiveConfidence < RouteThreshold) return null;
            return new DecisionRoute { Kind = ans.Choice, Confidence = ans.EffectiveConfidence, LatencyMs = res.LatencyMs, Backend = res.Backend };
        }

        // Fast System-1 tactical decision for Minecraft Java Edition driven by local HUD/log/F3 telemetry (~500 ms on RTX 3060).
        // Escalates cleanly (returns null) when raw visual inspection (inventory crafting, exploring far terrain) is required.
        internal DecisionStep DecideMinecraftStep(string goal, List<string> steps, MinecraftTelemetry telemetry)
        {
            if (!Enabled || string.IsNullOrWhiteSpace(goal) || telemetry == null) return null;
            StringBuilder state = new StringBuilder(768);
            state.Append("Goal: ").Append(goal).Append('\n');
            state.Append(telemetry.FormatForBrain());
            if (steps != null && steps.Count > 0)
            {
                state.Append("Steps completed so far:\n");
                for (int i = Math.Max(0, steps.Count - 5); i < steps.Count; i++)
                    state.Append("- ").Append(steps[i]).Append('\n');
            }

            List<KeyValuePair<string, string>> choices = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("sprint_jump", "Sprint-jump forward (do NOT use if lava is ahead)."),
                new KeyValuePair<string, string>("walk_back", "Back away from lava, fire, or danger ahead."),
                new KeyValuePair<string, string>("turn_180", "Turn 180 degrees around."),
                new KeyValuePair<string, string>("turn_left", "Turn left 45 deg."),
                new KeyValuePair<string, string>("turn_right", "Turn right 45 deg."),
                new KeyValuePair<string, string>("mine_block", "Mine or chop the targeted block."),
                new KeyValuePair<string, string>("jump_crit", "Jump critical attack."),
                new KeyValuePair<string, string>("place_block", "Place block or use item."),
                new KeyValuePair<string, string>("eat_food", "Eat food to restore hunger or heal."),
                new KeyValuePair<string, string>("raise_shield", "Raise shield to block damage."),
                new KeyValuePair<string, string>("pillar_up", "Pillar up 2 blocks."),
                new KeyValuePair<string, string>("water_clutch", "Water bucket clutch straight down."),
                new KeyValuePair<string, string>("stop_all", "Stop all held movement."),
                new KeyValuePair<string, string>("escalate", "Escalate for inventory crafting or distant visual search.")
            };

            DecisionResponse res = Query(state.ToString(), new List<DecisionQuestion>
            {
                DecisionQuestion.Choice("move", "Pick the single best immediate Minecraft action from the live telemetry, or escalate if visual scene inspection is required.", choices)
            });
            DecisionAnswer ans;
            if (res == null || !res.Answers.TryGetValue("move", out ans) || string.IsNullOrEmpty(ans.Choice)
                || ans.Choice == "escalate" || ans.EffectiveConfidence < 0.72)
            {
                Escalations++;
                return null;
            }
            FastSteps++;
            return new DecisionStep
            {
                Tool = ans.Choice,
                Args = new ToolArguments(),
                ActionConfidence = ans.ChoiceConfidence,
                TargetConfidence = ans.EffectiveConfidence,
                SafeProbability = ans.EffectiveConfidence,
                LatencyMs = res.LatencyMs,
                Backend = res.Backend,
                Summary = res.Backend + " " + res.LatencyMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms -> " + ans.Choice
            };
        }

        internal static void Smoke(List<string> checks, string folder)
        {
            // 1. Pinned engine & GGUF metadata + CUDA 12.4 / ROCm 10.0 metadata + bidirectional launch args + custom folder discovery + safe uninstall.
            if (DecisionEngine.Build != "b13385" || DecisionEngine.ZipSha.Length != 64 || DecisionEngine.ZipSize < (10 << 20)
                || DecisionEngine.CudaZipSha.Length != 64 || DecisionEngine.CudartZipSha.Length != 64
                || DecisionEngine.CudaZipSize < (100 << 20) || DecisionEngine.CudartZipSize < (100 << 20)
                || DecisionEngine.RocmZipSha.Length != 64 || DecisionEngine.RocmZipSize < (100 << 20))
                throw new Exception("DecisionEngine build, CUDA, or ROCm archives are not pinned.");
            foreach (Pick p in DecisionEngine.Picks)
                if (!p.Url.StartsWith("https://huggingface.co/", StringComparison.Ordinal) || p.Url.IndexOf("/resolve/main/", StringComparison.Ordinal) >= 0 || p.Sha256.Length != 64 || p.Size < (1L << 30))
                    throw new Exception("Decision GGUF pick is not pinned: " + p.Name);
            if (DecisionEngine.Fit(new Machine { Vram = 12L << 30, Ram = 32L << 30 }) != DecisionEngine.Q8
                || DecisionEngine.Fit(new Machine { Vram = 8L << 30, Ram = 16L << 30 }) != DecisionEngine.Q4
                || DecisionEngine.Fit(new Machine { Vram = 2L << 30, Ram = 8L << 30 }) != null
                || DecisionEngine.RecommendedPick(new Machine { Vram = 2L << 30, Ram = 8L << 30 }) != DecisionEngine.Q4
                || DecisionEngine.RecommendedPick(new Machine { Vram = 16L << 30, Ram = 32L << 30 }) != DecisionEngine.Q8)
                throw new Exception("DecisionEngine VRAM fit selected the wrong quantization.");
            if (!DecisionEngine.SupportsRocm("AMD Radeon RX 9060 XT") || !DecisionEngine.SupportsRocm("AMD Radeon RX 9070 XT")
                || !DecisionEngine.SupportsRocm("AMD Radeon RX 7900 XTX") || !DecisionEngine.SupportsRocm("AMD Radeon RX 6600")
                || !DecisionEngine.SupportsRocm("AMD Radeon RX 5700 XT") || !DecisionEngine.SupportsRocm("AMD Radeon 890M Graphics")
                || DecisionEngine.SupportsRocm("Radeon RX 570 Series") || DecisionEngine.SupportsRocm("AMD Radeon RX 580")
                || DecisionEngine.SupportsRocm("Radeon RX Vega 64") || DecisionEngine.SupportsRocm("AMD Radeon(TM) Graphics")
                || DecisionEngine.SupportsRocm("NVIDIA GeForce RTX 3060")
                || !DecisionEngine.SupportsCuda("NVIDIA GeForce RTX 3060") || DecisionEngine.SupportsCuda("AMD Radeon RX 9060 XT"))
                throw new Exception("DecisionEngine GPU acceleration matcher classified a card wrong.");
            string rocmPick = Engine.PickBestGpu("Available devices:\n  ROCm0: AMD Radeon RX 9060 XT (16384 MiB, 15800 MiB free)\n  ROCm1: AMD Radeon(TM) Graphics (512 MiB, 420 MiB free)\n");
            if (rocmPick != "ROCm0") throw new Exception("Multi-GPU ROCm pick chose wrong device: " + (rocmPick ?? "null"));

            string testRoot = Path.Combine(folder, "decision-smoke");
            string srvDir = Path.Combine(testRoot, "llama-" + DecisionEngine.Build);
            string ggufDir = Path.Combine(testRoot, "gguf");
            string unrelated = Path.Combine(testRoot, "keep-me.txt");
            Directory.CreateDirectory(srvDir);
            Directory.CreateDirectory(ggufDir);
            string fakeServer = Path.Combine(srvDir, "llama-server.exe");
            string fakeModel = Path.Combine(ggufDir, DecisionEngine.Q4.File);
            File.WriteAllText(fakeServer, "fake");
            File.WriteAllText(fakeModel, "fake");
            File.WriteAllText(unrelated, "user-data");
            DecisionEngine eng = new DecisionEngine(folder, testRoot);
            if (eng.Installed() != DecisionEngine.Q4 || eng.HasAcceleratedServer || eng.BackendTag != "Vulkan")
                throw new Exception("DecisionEngine failed to discover custom-drive Vulkan model layout.");
            ProcessStartInfo launch = DecisionEngine.StartInfo(fakeServer, fakeModel, false, 45678, 4096, 0, 999, false, "ROCm0");
            if (launch.Arguments.IndexOf("-c 4096 -b 4096 -ub 4096", StringComparison.Ordinal) < 0
                || launch.Arguments.IndexOf("--no-warmup", StringComparison.Ordinal) < 0
                || launch.Arguments.IndexOf("--device ROCm0", StringComparison.Ordinal) < 0
                || launch.Arguments.IndexOf("output\\.weight=CPU", StringComparison.Ordinal) < 0)
                throw new Exception("DecisionEngine launch arguments missed bidirectional/multi-GPU settings: " + launch.Arguments);

            string rocmDir = Path.Combine(testRoot, "engine-" + DecisionEngine.Build + "-rocm");
            Directory.CreateDirectory(rocmDir);
            File.WriteAllText(Path.Combine(rocmDir, "llama-server.exe"), "fake-rocm");
            if (!eng.HasRocmServer || eng.BackendTag != "ROCm" || eng.FindVulkanServer() != fakeServer)
                throw new Exception("DecisionEngine did not discover ROCm server with Vulkan fallback.");
            string cudaDir = Path.Combine(testRoot, "engine-" + DecisionEngine.Build + "-cuda");
            Directory.CreateDirectory(cudaDir);
            File.WriteAllText(Path.Combine(cudaDir, "llama-server.exe"), "fake-cuda");
            if (!eng.HasCudaServer || eng.BackendTag != "CUDA")
                throw new Exception("DecisionEngine did not prefer CUDA server when present.");

            // 2. Request JSON + Response JSON parsing matching live llama-b13385 /v1/systemone output.
            DecisionResponse parsed = ParseResponseJson("{\"model\":\"nemotron\",\"answers\":{\"move\":{\"type\":\"choice\",\"choice\":\"type:t6\",\"probabilities\":{\"type:t6\":0.997,\"escalate\":0.0003},\"confidence\":0.997},\"safe\":{\"noul\":0.97},\"risk\":{\"score\":0.15}},\"usage\":{\"input_tokens\":691,\"output_tokens\":0}}");
            if (parsed == null || parsed.Answers["move"].Choice != "type:t6" || Math.Abs(parsed.Answers["move"].EffectiveConfidence - 0.997) > 0.001
                || Math.Abs(parsed.Answers["safe"].Noul - 0.97) > 0.001 || Math.Abs(parsed.Answers["risk"].Score - 0.15) > 0.001)
                throw new Exception("SystemOne response parser returned wrong probabilities.");

            // 3. Literal extraction & target filtering (never exposes window Close button unless asked).
            if (ExtractLiteralText("Type \"hello team\" into chat") != "hello team"
                || ExtractLiteralText("search YouTube for lofi beats") != "lofi beats"
                || ExtractLiteralText("search the web for capri desktop") != "capri desktop"
                || ExtractLiteralText("find the Close button") != null
                || ExtractLiteralText("write a thoughtful essay about space") != null)
                throw new Exception("Literal text extraction behaved unexpectedly.");

            // 4. End-to-end Job.Run() integration: high-confidence fast click + type_literal bypasses Think,
            //    low confidence / low safe / still > 0 escalates to Think, and Computer.Risk still guards risky clicks!
            Func<Sight> lookWas = Computer.Look;
            Func<IntPtr> frontWas = Computer.Front;
            Func<string, ToolArguments, Sight, string> actWas = Computer.Act;
            bool fastSettleWas = Computer.FastSettle;
            try
            {
                Computer.FastSettle = true;
                int screenStep = 0;
                List<string> executed = new List<string>();
                int thinkCalls = 0;
                int decisionCalls = 0;

                Computer.Front = delegate { return new IntPtr(77); };
                Computer.Look = delegate
                {
                    Sight s = new Sight { Window = new IntPtr(77), Title = "Notes App", Program = "Notes", Bounds = new System.Drawing.Rectangle(0, 0, 1000, 700) };
                    s.Targets.Add(new Target { Number = 1, Role = "button", Name = "Close", Box = new System.Drawing.Rectangle(956, 0, 44, 30) });
                    s.Targets.Add(new Target { Number = 2, Role = "box", Name = "Search notes", Line = true, Box = new System.Drawing.Rectangle(100, 60, 400, 32), Value = screenStep > 0 ? "capri" : "" });
                    s.Targets.Add(new Target { Number = 3, Role = "button", Name = "Open Settings", Box = new System.Drawing.Rectangle(520, 60, 120, 32) });
                    s.Targets.Add(new Target { Number = 4, Role = "button", Name = "Delete All", Box = new System.Drawing.Rectangle(660, 60, 120, 32) });
                    s.Targets.Add(new Target { Number = 5, Role = "link", Name = "Help", Box = new System.Drawing.Rectangle(800, 60, 80, 32) });
                    s.Targets.Add(new Target { Number = 6, Role = "tab", Name = "Recent", Box = new System.Drawing.Rectangle(100, 110, 100, 28) });
                    s.Words.Add(screenStep == 0 ? "Welcome" : screenStep == 1 ? "Showing results for capri" : "Settings opened");
                    return s;
                };
                Computer.Act = delegate(string tool, ToolArguments a, Sight s)
                {
                    executed.Add(tool + ":" + (a.Target ?? "") + ":" + (a.Text ?? ""));
                    screenStep++;
                    return "Did " + tool + ".";
                };

                DecisionBrain db = new DecisionBrain(eng);
                db.ModeGetter = delegate { return ModeLocal; };
                db.Transport = delegate(string u, string b, string reqJson)
                {
                    decisionCalls++;
                    if (decisionCalls == 1)
                        return "{\"answers\":{\"move\":{\"type\":\"choice\",\"choice\":\"type:t2\",\"probabilities\":{\"type:t2\":0.99,\"click:t3\":0.005,\"escalate\":0.005},\"confidence\":0.99}}}";
                    if (decisionCalls == 2)
                        return "{\"answers\":{\"move\":{\"type\":\"choice\",\"choice\":\"click:t3\",\"probabilities\":{\"click:t3\":0.98,\"done\":0.01},\"confidence\":0.98}}}";
                    // Step 3: low confidence -> MUST escalate to main brain Think()!
                    return "{\"answers\":{\"move\":{\"type\":\"choice\",\"choice\":\"done\",\"probabilities\":{\"done\":0.51,\"escalate\":0.49},\"confidence\":0.45}}}";
                };

                Job job = new Job("Type \"capri\" into Search notes then click Open Settings");
                job.Decide = db.DecideComputerStep;
                job.Think = delegate(string sys, string usr, List<KeyValuePair<string, ToolArguments>> calls)
                {
                    thinkCalls++;
                    return "done{\"text\":\"Typed capri and opened settings.\"}";
                };
                string result = job.Run();
                if (job.Outcome != "done" || thinkCalls != 1 || db.FastSteps != 2 || db.Escalations != 1
                    || string.Join("|", executed.ToArray()) != "type:2:capri|click:3:")
                    throw new Exception("Fast decision job loop behaved unexpectedly: outcome=" + job.Outcome + " think=" + thinkCalls + " fast=" + db.FastSteps + " esc=" + db.Escalations + " exec=" + string.Join("|", executed.ToArray()));

                // 5. Ambiguous / low-confidence move escalates immediately without executing.
                db.Transport = delegate(string u, string b, string reqJson)
                {
                    return "{\"answers\":{\"move\":{\"type\":\"choice\",\"choice\":\"click:t4\",\"probabilities\":{\"click:t4\":0.63,\"escalate\":0.30},\"confidence\":0.59}}}";
                };
                DecisionStep unsureStep = db.DecideComputerStep("Clean up notes", new List<string>(), Computer.Look(), 0, "");
                if (unsureStep != null) throw new Exception("Ambiguous low-confidence decision was not escalated.");

                // 6. Hard-coded Computer.Risk still holds a risky click even if Nemotron scored high!
                Security.Pick(Security.Trusted);
                db.Transport = delegate(string u, string b, string reqJson)
                {
                    return "{\"answers\":{\"move\":{\"type\":\"choice\",\"choice\":\"click:t4\",\"probabilities\":{\"click:t4\":0.95},\"confidence\":0.95}}}";
                };
                Job riskyJob = new Job("Clean up notes");
                riskyJob.Decide = db.DecideComputerStep;
                riskyJob.Think = delegate(string sys, string usr, List<KeyValuePair<string, ToolArguments>> calls) { return "done{\"text\":\"Stopped.\"}"; };
                string held = riskyJob.Run();
                if (riskyJob.Outcome != "waiting" || held.IndexOf("Delete All", StringComparison.OrdinalIgnoreCase) < 0)
                    throw new Exception("Hard-coded Security/Risk guard did not catch a fast-path risky click: " + riskyJob.Outcome + " / " + held);

                // 7. Utterance routing smoke check.
                db.Transport = delegate(string u, string b, string reqJson)
                {
                    return "{\"answers\":{\"route\":{\"choice\":\"computer_use\",\"probabilities\":{\"computer_use\":0.91,\"tool\":0.07,\"chat\":0.02}}}}";
                };
                DecisionRoute route = db.RouteUtterance("open Spotify and build me a synthwave playlist", false);
                if (route == null || route.Kind != "computer_use" || route.Confidence < 0.9)
                    throw new Exception("RouteUtterance failed to classify computer_use.");

                // 7b. Free GPT-6 Luna Decisions (/luna/v1/decisions) OpenAI array schema check + privacy & backoff checks.
                string seenLunaPayload = null;
                db.ModeGetter = delegate { return ModeAuto; };
                db.LunaAvailable = delegate { return true; };
                db.LunaConsented = delegate { return false; };
                if (db.CanUseLunaCloud) throw new Exception("Privacy violation: ModeAuto allowed cloud Luna without consent.");
                db.ApplyLunaErrorBackoff(429, "{\"error\":{\"code\":\"luna_decisions_used\"}}", "2099-01-01T00:00:00.000Z");
                db.ModeGetter = delegate { return ModeLuna; };
                if (db.CanUseLunaCloud) throw new Exception("luna_decisions_used did not cool down Luna.");
                db.ResetLunaBackoff();
                db.ApplyLunaErrorBackoff(503, "{\"error\":{\"code\":\"luna_ended\"}}", null);
                if (db.CanUseLunaCloud) throw new Exception("luna_ended did not disable Luna until pass.");
                db.NotifyLunaPassActivated();
                if (!db.CanUseLunaCloud) throw new Exception("NotifyLunaPassActivated did not re-enable Luna.");
                db.Transport = delegate(string u, string b, string reqJson)
                {
                    if (u.IndexOf("/luna/v1/decisions", StringComparison.Ordinal) < 0) throw new Exception("Wrong Luna Decisions URL: " + u);
                    seenLunaPayload = reqJson;
                    return "{\"model\":\"gpt-6-luna\",\"answers\":[{\"type\":\"choice\",\"name\":\"move\",\"choice\":\"click:t3\",\"probabilities\":[{\"value\":\"click:t3\",\"probability\":0.97},{\"value\":\"escalate\",\"probability\":0.03}],\"confidence\":0.96},{\"type\":\"predicate\",\"name\":\"done_after\",\"probability\":0.91},{\"type\":\"predicate\",\"name\":\"needs_vision\",\"probability\":0.05},{\"type\":\"predicate\",\"name\":\"needs_confirmation\",\"probability\":0.02}],\"usage\":{\"input_tokens\":195,\"output_tokens\":0}}";
                };
                DecisionStep lunaStep = db.DecideComputerStep("Open Settings", new List<string>(), Computer.Look(), 0, "");
                if (lunaStep == null || lunaStep.Tool != "click" || lunaStep.Args.Target != "3" || lunaStep.Backend != "luna"
                    || lunaStep.DoneAfterProb < 0.9 || lunaStep.NeedsVisionProb > 0.1 || lunaStep.NeedsConfirmProb > 0.1
                    || seenLunaPayload == null || seenLunaPayload.IndexOf("\"input\":", StringComparison.Ordinal) < 0
                    || seenLunaPayload.IndexOf("\"done_after\"", StringComparison.Ordinal) < 0
                    || seenLunaPayload.IndexOf("\"needs_confirmation\"", StringComparison.Ordinal) < 0)
                    throw new Exception("ModeLuna multi-head Decisions request/response failed.");

                // 7c. needs_confirmation predicate escalates even if move confidence is high.
                db.Transport = delegate(string u, string b, string reqJson)
                {
                    return "{\"model\":\"gpt-6-luna\",\"answers\":[{\"type\":\"choice\",\"name\":\"move\",\"choice\":\"click:t3\",\"probabilities\":[{\"value\":\"click:t3\",\"probability\":0.97}],\"confidence\":0.97},{\"type\":\"predicate\",\"name\":\"needs_confirmation\",\"probability\":0.85}]}";
                };
                if (db.DecideComputerStep("Clean up", new List<string>(), Computer.Look(), 0, "") != null)
                    throw new Exception("needs_confirmation >= 0.65 failed to escalate.");

                // 7d. Control cache lookup roundtrip (same process + AutomationId/label).
                Sight cacheSight = Computer.Look();
                cacheSight.Targets[2].Id = "btn_settings_id";
                db.ControlCache.Record(cacheSight.Program, "open settings", cacheSight.Targets[2], "click");
                Target cachedHit = db.ControlCache.Lookup(cacheSight.Program, "can you open settings", cacheSight);
                if (cachedHit == null || cachedHit.Number != 3) throw new Exception("DecisionControlCache failed to resolve cached target.");

                // 7d2. LastEscalatedForVision set when DecisionBrain escalates with needs_vision >= 0.70 (even on >= 4 chrome UIA targets!).
                db.Transport = delegate(string u, string b, string reqJson)
                {
                    return "{\"model\":\"gpt-6-luna\",\"answers\":[{\"type\":\"choice\",\"name\":\"move\",\"choice\":\"escalate\",\"probabilities\":[{\"value\":\"escalate\",\"probability\":0.92}],\"confidence\":0.92},{\"type\":\"predicate\",\"name\":\"needs_vision\",\"probability\":0.88}]}";
                };
                if (db.DecideComputerStep("Click the red rectangle icon", new List<string>(), Computer.Look(), 0, "") != null || !db.LastEscalatedForVision)
                    throw new Exception("needs_vision >= 0.70 escalation did not set LastEscalatedForVision.");

                // 7e. 4-gate done_after verification: MUST NOT end early when screen does not change after click!
                Sight staticSight = new Sight { Window = new IntPtr(88), Title = "Static App", Program = "Static", Bounds = new System.Drawing.Rectangle(0, 0, 800, 600) };
                staticSight.Targets.Add(new Target { Number = 1, Role = "button", Name = "Option A", Box = new System.Drawing.Rectangle(10, 10, 80, 30) });
                staticSight.Targets.Add(new Target { Number = 2, Role = "button", Name = "Option B", Box = new System.Drawing.Rectangle(100, 10, 80, 30) });
                staticSight.Targets.Add(new Target { Number = 3, Role = "button", Name = "Option C", Box = new System.Drawing.Rectangle(190, 10, 80, 30) });
                staticSight.Targets.Add(new Target { Number = 4, Role = "button", Name = "Option D", Box = new System.Drawing.Rectangle(280, 10, 80, 30) });
                Computer.Front = delegate { return new IntPtr(88); };
                Computer.Look = delegate { return staticSight; };
                int staticActs = 0, staticThink = 0;
                Computer.Act = delegate(string tool, ToolArguments a, Sight s) { staticActs++; return "Clicked Option A."; };
                db.ModeGetter = delegate { return ModeLocal; };
                db.Transport = delegate(string u, string b, string reqJson)
                {
                    if (staticActs > 0) return "{\"answers\":{\"move\":{\"type\":\"choice\",\"choice\":\"escalate\",\"probabilities\":{\"escalate\":1.0},\"confidence\":1.0}}}";
                    return "{\"answers\":{\"move\":{\"type\":\"choice\",\"choice\":\"click:t1\",\"probabilities\":{\"click:t1\":0.98},\"confidence\":0.98},\"done_after\":{\"noul\":0.99}}}";
                };
                Job unverifiedDone = new Job("Click Option A");
                unverifiedDone.Decide = db.DecideComputerStep;
                unverifiedDone.Think = delegate(string sys, string usr, List<KeyValuePair<string, ToolArguments>> calls) { staticThink++; return "done{\"text\":\"Verified on turn 2.\"}"; };
                unverifiedDone.Run();
                if (staticThink != 1 || staticActs != 1)
                    throw new Exception("4-gate done_after falsely skipped Turn 2 without observed state change: think=" + staticThink + " acts=" + staticActs);

                // 7f. DriveOneTurn re-entry + anti-thrashing hysteresis (single escalation returns to Decide; 2nd pins Drove).
                int driveCalls = 0, decideSeq = 0;
                Job driveReentry = new Job("Inspect page then click Option B");
                driveReentry.Drive = delegate(string sys, string tools, string msgs)
                {
                    driveCalls++;
                    if (driveCalls == 1)
                    {
                        return new ClaudeReply
                        {
                            StopReason = "tool_use",
                            Raw = "[{\"type\":\"tool_use\",\"id\":\"tu1\",\"name\":\"left_click\",\"input\":{\"coordinate\":[140,25]}}]",
                            Content = new[] { new ClaudeBlock { Type = "tool_use", Id = "tu1", Name = "left_click", Input = new ToolArguments { Coordinate = new[] { 140.0, 25.0 } } } }
                        };
                    }
                    return new ClaudeReply
                    {
                        StopReason = "end_turn",
                        Raw = "[{\"type\":\"text\",\"text\":\"Finished after re-entry.\"}]",
                        Content = new[] { new ClaudeBlock { Type = "text", Text = "Finished after re-entry." } }
                    };
                };
                driveReentry.Decide = delegate(string t, List<string> st, Sight s, int stl, string nd)
                {
                    decideSeq++;
                    // Turn 1 escalates to DriveOneTurn; Turn 2 returns cleanly to Decide (proving trap is broken!).
                    return null;
                };
                string reOut = driveReentry.Run();
                if (driveReentry.Outcome != "done" || decideSeq < 2 || driveCalls != 2)
                    throw new Exception("DriveOneTurn re-entry/hysteresis failed: outcome=" + driveReentry.Outcome + " decide=" + decideSeq + " drive=" + driveCalls + " msg=" + reOut);

                // 8. Uninstall removes only Capri's decision files and preserves unrelated user files.
                eng.Uninstall();
                if (eng.Installed() != null || Directory.Exists(srvDir) || Directory.Exists(rocmDir) || Directory.Exists(cudaDir) || File.Exists(fakeModel) || !File.Exists(unrelated))
                    throw new Exception("DecisionEngine.Uninstall failed to clean decision files cleanly without touching user files.");
            }
            finally
            {
                Computer.Look = lookWas;
                Computer.Front = frontWas;
                Computer.Act = actWas;
                Computer.FastSettle = fastSettleWas;
                try { Directory.Delete(testRoot, true); } catch (Exception) { }
            }
            checks.Add("PASS fast decision model: pinned b13385 Nemotron 3.5 Decision 8B engine + custom drive lookup + /v1/systemone parser + calibrated UIA fast-path, escalation, safety holds and utterance routing");
        }
    }
}
