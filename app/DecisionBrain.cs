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
        // Fast System-1 decision model mode: "off", "auto", "local" or "nvidia".
        [DataMember(EmitDefaultValue = false)] public string DecisionMode;
        // Optional folder (for example on a secondary drive) storing the decision engine and GGUF weights.
        [DataMember(EmitDefaultValue = false)] public string DecisionFolder;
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
        internal double RouteThreshold = 0.68;

        internal readonly DecisionEngine LocalEngine;
        internal Func<bool> LunaAvailable;
        internal Func<string> NvidiaKey;
        internal Func<string> ModeGetter;
        // Test/benchmark override: receives (url, bearerOrNull, jsonBody) and returns raw JSON response.
        internal Func<string, string, string, string> Transport;
        private long lunaCooldownUntilTicks;
        private long lastWarmTicks;

        internal int FastSteps;
        internal int Escalations;
        internal double LastLatencyMs;
        internal string LastBackend;

        internal DecisionBrain(DecisionEngine engine)
        {
            LocalEngine = engine;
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
        private bool LunaInCooldown() { return DateTime.UtcNow.Ticks < Interlocked.Read(ref lunaCooldownUntilTicks); }

        internal string StatusNote()
        {
            string mode = Mode;
            Pick installed = LocalEngine != null ? LocalEngine.Installed() : null;
            bool hasLuna = HasLuna();
            string key = NvidiaKey != null ? NvidiaKey() : null;
            bool hasNvidia = DecisionBrainShared.IsNvidiaKey(key);
            string tag = LocalEngine != null ? LocalEngine.BackendTag : "Vulkan";
            if (mode == ModeOff) return installed != null ? "Installed locally (" + tag + ", off)." : "Main brain runs every step.";
            if (mode == ModeLuna) return hasLuna ? (LunaInCooldown() ? "Luna Decisions cooling down." : "Ready on Free GPT-6 Luna.") : "7-day Free GPT-6 Luna event unavailable.";
            if (mode == ModeLocal) return installed != null ? "Ready on this PC (" + tag + ")." : "Not downloaded yet. Click Install below.";
            if (mode == ModeNvidia) return hasNvidia ? "Ready on your free NVIDIA key." : "Add a free NVIDIA key in Brain.";
            if (installed != null) return "Using local Nemotron 8B (" + tag + ").";
            if (hasLuna) return LunaInCooldown() ? "Luna Decisions cooling down." : "Using Free GPT-6 Luna Decisions.";
            if (hasNvidia) return "Using your free NVIDIA key.";
            return "Click Install below or add a free NVIDIA key.";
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
            bool wantLuna = mode == ModeLuna || mode == ModeAuto;
            bool wantNvidia = mode == ModeNvidia || mode == ModeAuto;
            if (wantLocal && LocalEngine != null && LocalEngine.ReadyOnDisk)
            {
                string addr = LocalEngine.Ensure();
                if (addr != null) { url = addr + "/v1/systemone"; backend = "local"; return true; }
            }
            if (wantLuna && HasLuna() && !LunaInCooldown())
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
            bool wantLuna = mode == ModeLuna || mode == ModeAuto;
            bool wantNvidia = mode == ModeNvidia || mode == ModeAuto;
            if (wantLocal && LocalEngine != null && LocalEngine.ReadyOnDisk)
            {
                string addr = LocalEngine.Ensure();
                if (addr != null) list.Add(new[] { addr + "/v1/systemone", null, "local" });
            }
            if (wantLuna && HasLuna() && !LunaInCooldown())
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
                if (request.ServicePoint != null) request.ServicePoint.Expect100Continue = false;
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
                        return reader.ReadToEnd();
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
                        if (status == 429 || status == 503)
                        {
                            Interlocked.Exchange(ref lunaCooldownUntilTicks, DateTime.UtcNow.AddSeconds(30).Ticks);
                        }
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

        internal DecisionStep TryDirectComputerStep(string task, Sight sight)
        {
            if (sight == null || sight.Targets == null || sight.Targets.Count == 0 || string.IsNullOrWhiteSpace(task)) return null;
            List<DecisionTarget> mapped = new List<DecisionTarget>(sight.Targets.Count);
            Dictionary<int, Target> byNum = new Dictionary<int, Target>();
            for (int i = 0; i < sight.Targets.Count; i++)
            {
                Target target = sight.Targets[i];
                if (target == null) continue;
                byNum[target.Number] = target;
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
            DecisionTarget matched = DecisionBrainShared.TryDirectTargetMatch(mapped, task);
            if (matched == null) return null;
            Target picked;
            if (!byNum.TryGetValue(matched.Number, out picked)) return null;
            ToolArguments args = new ToolArguments { Target = picked.Number.ToString(CultureInfo.InvariantCulture) };
            return new DecisionStep
            {
                Tool = "click",
                Args = args,
                ActionConfidence = 1.0,
                TargetConfidence = 1.0,
                SafeProbability = 1.0,
                LatencyMs = 0.5,
                Backend = "direct",
                SingleStepDone = DecisionBrainShared.LooksSingleStep(task, "click"),
                Summary = "direct 0.5 ms -> click:t" + picked.Number
            };
        }

        // Attempts one fast System-1 computer-use decision on a UIA-visible screen.
        // Returns null whenever confidence is low, free-form generation is needed, or safety is uncertain,
        // so Job.Running() escalates seamlessly to the main brain on that exact turn.
        internal DecisionStep DecideComputerStep(string task, List<string> steps, Sight sight, int still, string nudge)
        {
            if (!Enabled || sight == null || sight.Targets == null || sight.Targets.Count == 0) return null;
            // If the screen failed to change twice or carries an error/trouble nudge, hand directly to the main reasoning brain.
            // Benign screen-changed transition hints from Job.Running() stay on the fast path so multi-step flows stay fast.
            bool benignNudge = !string.IsNullOrEmpty(nudge)
                && (nudge.IndexOf("Your last step changed the screen", StringComparison.Ordinal) >= 0
                    || nudge.IndexOf("The page now shows results for", StringComparison.Ordinal) >= 0);
            if (still >= 2 || (!string.IsNullOrEmpty(nudge) && !benignNudge)) { Escalations++; return null; }

            if (Transport == null && (steps == null || steps.Count == 0))
            {
                DecisionStep direct = TryDirectComputerStep(task, sight);
                if (direct != null)
                {
                    FastSteps++;
                    LastBackend = "direct";
                    LastLatencyMs = direct.LatencyMs;
                    Brain.Log("decision", 0, direct.Summary);
                    return direct;
                }
            }

            Target underCursor = RapidVoice.MentionsCursor(task) ? RapidVoice.TagCursorTarget(sight, RapidVoice.CursorAtFunc()) : null;
            List<Target> shortlist = ShortlistTargets(sight, task, MaxTargets);
            if (shortlist.Count == 0) { Escalations++; return null; }

            string literal = ExtractLiteralText(task);
            StringBuilder state = new StringBuilder(1024);
            state.Append("Goal: ").Append(task ?? "").Append('\n');
            if (underCursor != null)
                state.Append("Control under mouse cursor right now: [").Append(underCursor.Number).Append("] ")
                    .Append(underCursor.Role ?? "item")
                    .Append(string.IsNullOrEmpty(underCursor.Name) ? "" : " " + Voice.Quote(underCursor.Name)).Append('\n');
            if (literal != null) state.Append("Literal text available to type: ").Append(Voice.Quote(literal)).Append('\n');
            state.Append("Active window: ").Append(sight.Title ?? "").Append(" (").Append(sight.Program ?? "").Append(")\n");
            if (steps != null && steps.Count > 0)
            {
                state.Append("Steps completed so far:\n");
                int from = Math.Max(0, steps.Count - 6);
                for (int i = from; i < steps.Count; i++) state.Append("- ").Append(steps[i]).Append('\n');
            }
            else state.Append("Steps completed so far: none\n");

            if (sight.Words != null && sight.Words.Count > 0)
            {
                state.Append("Visible text snippet: ");
                int chars = 0;
                for (int i = 0; i < sight.Words.Count && chars < 220; i++)
                {
                    if (i > 0) state.Append(" | ");
                    state.Append(sight.Words[i]);
                    chars += sight.Words[i].Length;
                }
                state.Append('\n');
            }

            if (benignNudge) state.Append("Note: Screen updated.\n");
            state.Append("Controls:\n");
            // Unified 1-question joint choice schema: compact tokens cut RTX 3060 prefill nearly in half while keeping 100% accuracy.
            List<KeyValuePair<string, string>> moveCriteria = new List<KeyValuePair<string, string>>();
            Dictionary<string, Target> byKey = new Dictionary<string, Target>(StringComparer.Ordinal);
            foreach (Target t in shortlist)
            {
                string key = "t" + t.Number;
                string shortName = string.IsNullOrEmpty(t.Name) ? (t.Role ?? "item") : t.Name;
                string desc = "[" + t.Number + "] " + (t.Role ?? "item")
                    + (string.IsNullOrEmpty(t.Name) ? "" : " " + Voice.Quote(t.Name))
                    + (t.Line && !string.IsNullOrEmpty(t.Value) ? " val=" + Voice.Quote(t.Value) : "")
                    + (t.Focused ? " *" : "")
                    + (t.UnderCursor ? " [UNDER CURSOR]" : "");
                state.Append(desc).Append('\n');
                byKey[key] = t;
                if (literal != null && t.Line)
                    moveCriteria.Add(new KeyValuePair<string, string>("type:" + key, "Type " + Voice.Quote(literal) + " into [" + t.Number + "] " + shortName));
                else
                    moveCriteria.Add(new KeyValuePair<string, string>("click:" + key, "Click [" + t.Number + "] " + shortName));
            }
            moveCriteria.Add(new KeyValuePair<string, string>("press_enter", "Press Enter."));
            moveCriteria.Add(new KeyValuePair<string, string>("scroll_down", "Scroll down."));
            moveCriteria.Add(new KeyValuePair<string, string>("scroll_up", "Scroll up."));
            if (steps != null && steps.Count > 0)
                moveCriteria.Add(new KeyValuePair<string, string>("done", "Goal already satisfied on screen."));
            moveCriteria.Add(new KeyValuePair<string, string>("escalate", "Escalate for free-form writing, opening another app, or risky/ambiguous actions."));

            List<DecisionQuestion> questions = new List<DecisionQuestion>
            {
                DecisionQuestion.Choice("move", "Pick the single best immediate next desktop step to satisfy the Goal, or escalate if complex writing or risky/unclear action is required.", moveCriteria)
            };

            DecisionResponse response = Query(state.ToString(), questions);
            if (response == null) { Escalations++; return null; }

            DecisionAnswer moveAns;
            if (!response.Answers.TryGetValue("move", out moveAns) || string.IsNullOrEmpty(moveAns.Choice)) { Escalations++; return null; }

            string chosen = moveAns.Choice;
            double conf = moveAns.EffectiveConfidence;
            if (!DecisionBrainShared.MarginAccepts(moveAns, ActionThreshold))
            {
                Escalations++;
                Brain.Log("decision", (int)response.LatencyMs, response.Backend + " escalated (" + chosen + ", conf=" + conf.ToString("0.00", CultureInfo.InvariantCulture) + ")");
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
            else if (chosen == "press_enter")
            {
                tool = "press";
                args.Keys = "enter";
            }
            else if (chosen == "scroll_down" || chosen == "scroll_up")
            {
                tool = "scroll";
                args.Direction = chosen == "scroll_up" ? "up" : "down";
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
                SafeProbability = conf,
                LatencyMs = response.LatencyMs,
                Backend = response.Backend,
                SingleStepDone = DecisionBrainShared.LooksSingleStep(task, tool),
                Summary = response.Backend + " " + response.LatencyMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms -> " + chosen
                    + " (conf=" + conf.ToString("0.00", CultureInfo.InvariantCulture) + ")"
            };
            Brain.Log("decision", (int)response.LatencyMs, step.Summary);
            return step;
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

                // 7b. Free GPT-6 Luna Decisions (/luna/v1/decisions) OpenAI array schema check.
                string seenLunaPayload = null;
                db.ModeGetter = delegate { return ModeLuna; };
                db.LunaAvailable = delegate { return true; };
                db.Transport = delegate(string u, string b, string reqJson)
                {
                    if (u.IndexOf("/luna/v1/decisions", StringComparison.Ordinal) < 0) throw new Exception("Wrong Luna Decisions URL: " + u);
                    seenLunaPayload = reqJson;
                    return "{\"model\":\"gpt-6-luna\",\"answers\":[{\"type\":\"choice\",\"name\":\"move\",\"choice\":\"click:t3\",\"probabilities\":[{\"value\":\"click:t3\",\"probability\":0.97},{\"value\":\"escalate\",\"probability\":0.03}],\"confidence\":0.96}],\"usage\":{\"input_tokens\":320,\"output_tokens\":0}}";
                };
                DecisionStep lunaStep = db.DecideComputerStep("Open Settings", new List<string>(), Computer.Look(), 0, "");
                if (lunaStep == null || lunaStep.Tool != "click" || lunaStep.Args.Target != "3" || lunaStep.Backend != "luna"
                    || seenLunaPayload == null || seenLunaPayload.IndexOf("\"input\":", StringComparison.Ordinal) < 0 || seenLunaPayload.IndexOf("\"questions\":[", StringComparison.Ordinal) < 0)
                    throw new Exception("ModeLuna Decisions request/response failed.");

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
