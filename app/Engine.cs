using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace CapriDesktop
{
    internal sealed class EngineDevice
    {
        internal int Id;
        internal bool RamOnly, Fallback, Pinned;
        internal string Reason;
    }

    internal sealed class Pick
    {
        internal readonly string Name;
        internal readonly string Ollama;
        internal readonly string File;
        internal readonly string Url;
        internal readonly string Sha256;
        internal readonly long Size;
        internal string EyesFile;
        internal string EyesUrl;
        internal string EyesSha256;
        internal long EyesSize;

        internal Pick(string name, string ollama, string repository, string revision, string file, string sha256, long size)
        {
            Name = name;
            Ollama = ollama;
            File = file;
            Url = "https://huggingface.co/" + repository + "/resolve/" + revision + "/" + file;
            Sha256 = sha256;
            Size = size;
        }

        internal string Download { get { return Engine.Amount(Size); } }

        internal Pick Eyes(string repository, string revision, string file, string sha256, long size)
        {
            EyesFile = file;
            EyesUrl = "https://huggingface.co/" + repository + "/resolve/" + revision + "/" + file;
            EyesSha256 = sha256;
            EyesSize = size;
            return this;
        }
    }

    internal sealed class Machine
    {
        internal long Ram;
        internal long Vram;
        internal string Gpu;
        internal int Threads;

        // The PC a smoke run with --machine stands in for, so the 8 GB lane sees a weak PC on any runner. Always null outside
        // smoke runs.
        internal static Machine Pretend;

        internal static int Cores { get { Machine pretend = Pretend; return pretend != null && pretend.Threads > 0 ? pretend.Threads : Environment.ProcessorCount; } }

        internal static long Physical(long real) { Machine pretend = Pretend; return pretend != null ? pretend.Ram : real; }

        [StructLayout(LayoutKind.Sequential)]
        private sealed class MemoryStatus
        {
            internal uint Length = 64;
            internal uint Load;
            internal ulong TotalPhysical;
            internal ulong AvailablePhysical;
            internal ulong TotalPageFile;
            internal ulong AvailablePageFile;
            internal ulong TotalVirtual;
            internal ulong AvailableVirtual;
            internal ulong AvailableExtended;
        }

        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus status);

        internal static Machine Read()
        {
            Machine pretend = Pretend;
            if (pretend != null) return new Machine { Ram = pretend.Ram, Vram = pretend.Vram, Gpu = pretend.Gpu, Threads = pretend.Threads };
            Machine machine = new Machine();
            MemoryStatus status = new MemoryStatus();
            if (GlobalMemoryStatusEx(status)) machine.Ram = (long)status.TotalPhysical;
            try
            {
                using (RegistryKey adapters = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                    if (adapters != null)
                        foreach (string name in adapters.GetSubKeyNames())
                        {
                            if (name.Length != 4) continue;
                            try
                            {
                                using (RegistryKey adapter = adapters.OpenSubKey(name))
                                {
                                    if (adapter == null) continue;
                                    long memory = Bytes(adapter.GetValue("HardwareInformation.qwMemorySize"));
                                    if (memory <= 0) memory = Bytes(adapter.GetValue("HardwareInformation.MemorySize"));
                                    if (memory > machine.Vram) { machine.Vram = memory; machine.Gpu = adapter.GetValue("DriverDesc") as string; }
                                }
                            }
                            catch (System.Security.SecurityException) { }
                            catch (UnauthorizedAccessException) { }
                            // A display driver can remove its registry key while her startup worker reads it.
                            catch (IOException error) { Brain.Log("machine", -1, error.Message); }
                        }
            }
            catch (System.Security.SecurityException) { }
            catch (UnauthorizedAccessException) { }
            catch (IOException error) { Brain.Log("machine", -1, error.Message); }
            return machine;
        }

        private static long Bytes(object value)
        {
            if (value is long) return (long)value;
            if (value is int) return (uint)(int)value;
            byte[] raw = value as byte[];
            if (raw != null && raw.Length >= 8) return BitConverter.ToInt64(raw, 0);
            if (raw != null && raw.Length >= 4) return BitConverter.ToUInt32(raw, 0);
            return 0;
        }

        internal string Describe()
        {
            string ram = Math.Round(Ram / (double)(1L << 30)) + " GB RAM";
            if (string.IsNullOrEmpty(Gpu) || Vram < (1L << 30)) return ram;
            return ram + " · " + Gpu.Replace("NVIDIA GeForce ", "").Replace("AMD Radeon ", "Radeon ") + " (" + Math.Round(Vram / (double)(1L << 30)) + " GB)";
        }
    }

    internal sealed partial class Engine
    {
        internal const string Build = "b11669";
        private const string ZipUrl = "https://github.com/ggml-org/llama.cpp/releases/download/b11669/llama-b11669-bin-win-vulkan-x64.zip";
        private const string ZipSha = "2c07574e7bde71321cb785282b20cc821e951132149eeceeea32ddebdbf0598e";
        private const long ZipSize = 32182350;
        internal static readonly Pick[] Picks =
        {
            new Pick("Gemma 4 E4B", "gemma4:e4b-it-qat", "ggml-org/gemma-4-E4B-it-GGUF", "a69f018d7678a2b9f5e705f8903d6fb29b9b25dc", "gemma-4-E4B-it-Q4_0.gguf", "a555b900214b477d8880e7832e0b8925e139b0159640036b09fe472b6f2097f2", 4590807392).Eyes("ggml-org/gemma-4-E4B-it-GGUF", "a69f018d7678a2b9f5e705f8903d6fb29b9b25dc", "mmproj-gemma-4-E4B-it-Q8_0.gguf", "197f49a93027f9843772bd24a6a9e0be2a32a788de5a3def330e9c585d86edd1", 559874816),
            new Pick("Gemma 4 E2B", "gemma4:e2b-it-qat", "unsloth/gemma-4-E2B-it-GGUF", "0314792d7f1f7e229411f620751375812bb9faf2", "gemma-4-E2B-it-Q4_K_M.gguf", "740185b21d22ceb83a11c3aa62ad5842ef32c70f6096d756bbee85a1e4ec34b8", 3106738272).Eyes("ggml-org/gemma-4-E2B-it-GGUF", "6938c58e698502037401a5f19f6905f2fb2f7dee", "mmproj-gemma-4-E2B-it-Q8_0.gguf", "9406f99c16d68cda4f1f0552192dcc99021ea1fc6d2fd50b1dc3ccf30d04b292", 557368064),
            new Pick("Qwen3 4B", "qwen3:4b-instruct-2507-q4_K_M", "unsloth/Qwen3-4B-Instruct-2507-GGUF", "a06e946bb6b655725eafa393f4a9745d460374c9", "Qwen3-4B-Instruct-2507-Q4_K_M.gguf", "3605803b982cb64aead44f6c1b2ae36e3acdb41d8e46c8a94c6533bc4c67e597", 2497281120)
        };
        private readonly string root;
        private readonly object gate = new object();
        private Process server;
        private static IntPtr job;
        private static readonly object jobs = new object();
        private int port;
        private bool serverEyes;
        private bool serverCpu;
        private int serverWindow;
        private int serverLimit;
        internal volatile bool Cancel;
        internal volatile bool CpuOnly;
        internal bool OnCpu { get { return CpuOnly || Brain.GpuLimit < 0; } }
        // The window an ask is growing her to past 16K, or 0. A load of that size that stops on the graphics card throws without
        // marking her for the CPU, so Brain can put back the size that worked.
        internal volatile int Careful;
        private int loading;
        private int busy;
        private readonly Stopwatch quiet = Stopwatch.StartNew();
        private bool retryGpu;
        private string fallbackReason;
        private bool fallbackPinned;
        private bool vulkanProbed;
        private string vulkanDevice;

        internal bool Loading { get { return Interlocked.CompareExchange(ref loading, 0, 0) > 0; } }

        internal Engine(string data)
        {
            root = Path.Combine(data, "brain");
            if (!File.Exists(CpuMark)) return;
            // A marker this version wrote, with its reason, keeps her brain on the CPU. One from an older version, or from before
            // markers had reasons, gets one more try on the graphics card: up to 0.8.9 a single garbled reply kept a PC on the CPU
            // for good, and minutes per reply (Mirit0, #226). A marker she can't read keeps the CPU, as it always did.
            CpuOnly = true;
            fallbackPinned = true;
            try
            {
                string[] lines = File.ReadAllLines(CpuMark);
                string reason = Array.Find(lines, line => line.StartsWith("Reason:", StringComparison.Ordinal) && line.Substring(7).Trim().Length > 0);
                bool reasoned = reason != null;
                retryGpu = !reasoned || !Array.Exists(lines, line => line == "Version: " + News.Version);
                CpuOnly = !retryGpu;
                fallbackPinned = CpuOnly;
                if (CpuOnly)
                {
                    string exit = Array.Find(lines, line => line.StartsWith("Exit code: ", StringComparison.Ordinal));
                    fallbackReason = DescribeFallback(reason.Substring(7).Trim(), exit == null ? null : exit.Substring(11));
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private string CpuMark { get { return Path.Combine(Folder, "cpu-only.txt"); } }

        private bool KeepCpu(string reason, string exit = null)
        {
            try
            {
                if (!Directory.Exists(Folder)) return false;
                File.WriteAllText(CpuMark, "Her brain runs on the CPU because the graphics card failed. After an update she tries the graphics card once more. Delete this file to try it now.\nReason: " + reason + "\nVersion: " + News.Version + "\n" + (exit == null ? "" : "Exit code: " + exit + "\n"));
                return true;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return false;
        }

        private static string DescribeFallback(string reason, string code = null)
        {
            if (reason.StartsWith("llama-server stopped while loading ", StringComparison.Ordinal))
            {
                Match exit = Regex.Match(reason, @" with exit code (0x[0-9A-F]{8}), restarting it on the CPU\z", RegexOptions.CultureInvariant);
                if (exit.Success) return "The local brain stopped while loading with graphics acceleration (exit code " + exit.Groups[1].Value + ").";
            }
            if (reason == "The brain crashed, restarting it on the CPU")
                return "The local brain stopped while answering with graphics acceleration" + (code != null && Regex.IsMatch(code, @"\A0x[0-9A-F]{8}\z", RegexOptions.CultureInvariant) ? " (exit code " + code + ")." : ".");
            if (reason == "The graphics card garbled the brain's reply, restarting it on the CPU") return "The local brain returned a garbled reply while using graphics acceleration.";
            if (reason == "Graphics card dropped the brain, restarting it on the CPU") return "The local brain lost access to its graphics device while answering.";
            if (reason == "trying the graphics card again") return "The last attempt to retry graphics acceleration didn't finish.";
            return null;
        }

        internal void FallBack(string reason, bool keep)
        {
            lock (gate)
            {
                string code = null;
                if (reason == "The brain crashed, restarting it on the CPU" && server != null && server.HasExited)
                    code = "0x" + ((uint)ExitCode(server)).ToString("X8");
                fallbackReason = DescribeFallback(reason, code);
                fallbackPinned = keep && KeepCpu(reason, code);
                retryGpu = false;
                CpuOnly = true;
            }
        }

        // Changing Brain VRAM back onto the graphics card clears a pinned CPU fallback for this version so the new limit gets a try.
        internal bool RetryGpu()
        {
            lock (gate)
            {
                bool hadMark = false;
                try { hadMark = File.Exists(CpuMark); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                if (!CpuOnly && !fallbackPinned && !hadMark) return false;
                CpuOnly = false;
                fallbackPinned = false;
                fallbackReason = null;
                retryGpu = true;
                vulkanProbed = false;
                try { if (hadMark) File.Delete(CpuMark); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                return true;
            }
        }

        internal EngineDevice Device()
        {
            lock (gate)
            {
                int id = ServerId;
                bool ram = (id != 0 ? serverLimit : Brain.GpuLimit) < 0;
                return new EngineDevice { Id = id, RamOnly = ram, Fallback = !ram && (id != 0 ? serverCpu : CpuOnly), Reason = fallbackReason, Pinned = fallbackPinned };
            }
        }

        internal static Pick Fit(Machine machine)
        {
            const long Gb = 1L << 30;
            if (machine.Vram >= 7 * Gb && machine.Ram >= 12 * Gb) return Picks[0];
            if (machine.Ram >= 7 * Gb || machine.Vram >= 4 * Gb) return Picks[1];
            return Picks[2];
        }

        internal static string Amount(long size) { return size < 1e9 ? Math.Round(size / 1e6) + " MB" : (size / 1e9).ToString("0.#") + " GB"; }

        private string Folder { get { return Path.Combine(root, "engine-" + Build); } }
        private string Server { get { return Path.Combine(Folder, Path.DirectorySeparatorChar == '\\' ? "llama-server.exe" : "llama-server"); } }
        private string ModelPath(Pick pick) { return Path.Combine(Path.Combine(root, "models"), pick.File); }
        private string EyesPath(Pick pick) { return pick.EyesFile == null ? null : Path.Combine(Path.Combine(root, "models"), pick.EyesFile); }

        internal bool HasEyes(Pick pick) { string path = EyesPath(pick); return path != null && File.Exists(path); }

        internal void InstallEyes(Pick pick, Action<string, long, long> progress)
        {
            if (pick.EyesFile == null || HasEyes(pick)) return;
            Cancel = false;
            string drive = Path.GetPathRoot(root);
            if (new DriveInfo(drive).AvailableFreeSpace < pick.EyesSize + (64L << 20)) throw new IOException("Storage too full: her eyes need " + Amount(pick.EyesSize) + " free on " + drive.TrimEnd('\\') + ".");
            Fetch(pick.EyesUrl, EyesPath(pick), pick.EyesSize, pick.EyesSha256, "her eyes", progress, delegate { return Cancel; });
        }

        internal Pick Installed()
        {
            if (!File.Exists(Server)) return null;
            foreach (Pick pick in Picks) if (File.Exists(ModelPath(pick))) return pick;
            return null;
        }

        internal string Address { get { lock (gate) return "http://127.0.0.1:" + port; } }

        internal bool Crashed { get { lock (gate) return server != null && server.HasExited; } }

        // The zip passed its checksum, so a missing server means antivirus took it (owner flag A14). Fits the BRAIN note.
        internal const string ServerGone = "Your antivirus likely took llama-server.exe. Allow it, then try again.";

        internal static string Refused { get { return "Windows won't let my brain's engine, llama-server.exe, run on this PC. To talk to me, " + Brain.FreeKeyHow + "."; } }

        internal static bool Barred(int code)
        {
            uint status = (uint)code;
            return code == 577 || code == 1260 || code >= 4550 && code < 4600 || status == 0xC0000428 || status >= 0xC0000361 && status <= 0xC0000364 || status == 0xC0000372;
        }

        internal static Func<string> Guards = ReadGuards;

        private static string ReadGuards()
        {
            System.Collections.Generic.List<string> found = new System.Collections.Generic.List<string>();
#if !CROSS
            if (Packaged.Is) found.Add("packaged");
            try
            {
                using (RegistryKey policy = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CI\Policy"))
                {
                    object state = policy == null ? null : policy.GetValue("VerifiedAndReputablePolicyState");
                    if (state is int) found.Add("Smart App Control " + ((int)state == 1 ? "on" : (int)state == 2 ? "evaluating" : "off"));
                }
            }
            catch (Exception) { }
            try
            {
                int mode;
                if (WldpQueryWindowsLockdownMode(out mode) == 0 && mode == 2) found.Add("S mode");
            }
            catch (Exception) { }
#endif
            return found.Count == 0 ? "" : " (" + string.Join(", ", found.ToArray()) + ")";
        }

#if !CROSS
        [DllImport("wldp.dll")] private static extern int WldpQueryWindowsLockdownMode(out int mode);
#endif

        internal void Install(Pick pick, Action<string, long, long> progress)
        {
            Directory.CreateDirectory(root);
            long needed = (File.Exists(Server) ? 0 : ZipSize * 4) + (File.Exists(ModelPath(pick)) ? 0 : pick.Size) + (256L << 20);
            string drive = Path.GetPathRoot(root);
            if (new DriveInfo(drive).AvailableFreeSpace < needed) throw new IOException("Storage too full: her brain needs " + Amount(needed) + " free on " + drive.TrimEnd('\\') + ".");
            if (!File.Exists(Server))
            {
                string zip = Path.Combine(root, "engine-" + Build + ".zip");
                Fetch(ZipUrl, zip, ZipSize, ZipSha, "the engine", progress, delegate { return Cancel; });
                string staging = Folder + ".new";
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
                ZipFile.ExtractToDirectory(zip, staging);
                if (!File.Exists(Path.Combine(staging, "llama-server.exe"))) throw new IOException(ServerGone);
                if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
                Directory.Move(staging, Folder);
                File.Delete(zip);
            }
            if (!File.Exists(ModelPath(pick)))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ModelPath(pick)));
                Fetch(pick.Url, ModelPath(pick), pick.Size, pick.Sha256, pick.Name, progress, delegate { return Cancel; });
            }
        }

        // A download's three ways to fail, in one place, so the lines that shorten them can tell which it was.
        internal static string Stalled(string label) { return "The download of " + label + " keeps stopping. Check your connection and try again."; }
        internal static string WrongSize(string label) { return "The download of " + label + " came out the wrong size. Try again."; }
        internal static string Unmatched(string label) { return "The download of " + label + " didn't match its checksum. Try again."; }

        internal static void Fetch(string url, string target, long size, string sha256, string label, Action<string, long, long> progress, Func<bool> stopped)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            string part = target + ".part";
            long have = File.Exists(part) ? new FileInfo(part).Length : 0;
            if (have > size) { File.Delete(part); have = 0; }
            bool resumed = have > 0;
            int stalls = 0, logged = 0;
            while (have < size)
            {
                long before = have;
                try
                {
                    HttpWebRequest request = (HttpWebRequest)NetGate.Open(url, "packs");
                    request.UserAgent = "Capri-Desktop";
                    request.Timeout = 30000;
                    request.ReadWriteTimeout = 60000;
                    if (have > 0) request.AddRange(have);
                    using (HttpWebResponse response = (HttpWebResponse)NetGate.Response(request))
                    {
                        if (have > 0 && response.StatusCode != HttpStatusCode.PartialContent) have = 0;
                        using (Stream body = response.GetResponseStream())
                        using (FileStream file = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write))
                        {
                            byte[] buffer = new byte[1 << 16];
                            long shown = 0;
                            int read;
                            while ((read = body.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                if (stopped()) throw new OperationCanceledException();
                                file.Write(buffer, 0, read);
                                have += read;
                                if (have - shown >= (4L << 20)) { shown = have; progress("Downloading " + label, have, size); }
                            }
                        }
                    }
                }
                catch (WebException error)
                {
                    if (NetGate.Problem(error) != null) throw;
                    using (HttpWebResponse response = error.Response as HttpWebResponse)
                    {
                        if (stopped()) throw new OperationCanceledException();
                        if (have <= before && logged < 8)
                        {
                            Brain.Log(url, -1, "Downloading " + label + ": " + error.Status + (response == null ? "" : " (HTTP " + (int)response.StatusCode + ")"));
                            logged++;
                        }
                    }
                }
                catch (IOException error)
                {
                    if (stopped()) throw new OperationCanceledException();
                    if (have <= before && logged < 8)
                    {
                        Brain.Log(url, -1, "Downloading " + label + ": " + error.GetType().Name + " (0x" + error.HResult.ToString("X8") + ")");
                        logged++;
                    }
                }
                if (have < size)
                {
                    stalls = have > before ? 0 : stalls + 1;
                    if (stalls >= 4) throw new IOException(Stalled(label));
                    Thread.Sleep(1500 * stalls);
                }
            }
            if (have != size) { File.Delete(part); throw new IOException(WrongSize(label)); }
            progress("Checking " + label, size, size);
            if (!string.Equals(Hash(part), sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(part);
                // The part it carried on from may have come from a different file, so it starts clean, once.
                if (resumed) { Fetch(url, target, size, sha256, label, progress, stopped); return; }
                throw new IOException(Unmatched(label));
            }
            if (File.Exists(target)) File.Delete(target);
            File.Move(part, target);
        }

        internal static string Hash(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
            {
                StringBuilder text = new StringBuilder();
                foreach (byte value in sha.ComputeHash(file)) text.Append(value.ToString("x2"));
                return text.ToString();
            }
        }

        internal static int Threads(int processors) { return Math.Max(1, Math.Min(4, processors / 2)); }

        internal static string Fit(int limit, long vram, long eyes)
        {
            if (limit <= 0 || vram < (1L << 30)) return "";
            long margin = (vram >> 20) - ((long)limit << 10) + (eyes >> 20);
            return margin > 1024 ? " -fitt " + margin : "";
        }

        internal static Func<string, string> ListDevices = RunListDevices;

        private static string RunListDevices(string exe)
        {
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return null;
            try
            {
                if (new FileInfo(exe).Length < 4096) return null;
                ProcessStartInfo info = new ProcessStartInfo(exe, "--list-devices")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(exe)
                };
                using (Process proc = Process.Start(info))
                {
                    if (proc == null) return null;
                    StringBuilder output = new StringBuilder();
                    proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) lock (output) output.AppendLine(e.Data); };
                    proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) lock (output) output.AppendLine(e.Data); };
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();
                    if (!proc.WaitForExit(3000))
                    {
                        try { proc.Kill(); } catch (Exception) { }
                        return null;
                    }
                    proc.WaitForExit();
                    lock (output) return output.ToString();
                }
            }
            catch (Exception) { return null; }
        }

        // On APU + discrete GPU systems (e.g. Ryzen 5600G + RX 570, Ryzen 9000 + RX 9060 XT, or Intel UHD + RTX),
        // llama-server without --device splits across the tiny iGPU and the discrete card. Pick the discrete device with the most VRAM.
        internal static string PickBestVulkan(string listed)
        {
            return PickBestGpu(listed, "Vulkan");
        }

        internal static string PickBestGpu(string listed, string backendPattern = "(?:Vulkan|ROCm|CUDA)")
        {
            if (string.IsNullOrEmpty(listed)) return null;
            System.Collections.Generic.List<string> ids = new System.Collections.Generic.List<string>();
            System.Collections.Generic.List<int> tiers = new System.Collections.Generic.List<int>();
            System.Collections.Generic.List<long> totals = new System.Collections.Generic.List<long>();
            System.Collections.Generic.List<long> frees = new System.Collections.Generic.List<long>();
            string pattern = @"\b(" + backendPattern + @"\d+):\s*(.+?)(?:\s*\((\d+)\s*MiB(?:,\s*(\d+)\s*MiB free)?\))?\s*\z";
            foreach (string raw in listed.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                Match m = Regex.Match(raw, pattern, RegexOptions.CultureInvariant);
                if (!m.Success) continue;
                string id = m.Groups[1].Value;
                string name = m.Groups[2].Value.Trim();
                long total = 0, free = 0;
                if (m.Groups[3].Success) long.TryParse(m.Groups[3].Value, out total);
                if (m.Groups[4].Success) long.TryParse(m.Groups[4].Value, out free);
                ids.Add(id);
                tiers.Add(VulkanTier(name, total));
                totals.Add(total);
                frees.Add(free);
            }
            if (ids.Count < 2) return null;
            int best = 0;
            for (int i = 1; i < ids.Count; i++)
            {
                if (tiers[i] > tiers[best]
                    || tiers[i] == tiers[best] && totals[i] > totals[best]
                    || tiers[i] == tiers[best] && totals[i] == totals[best] && frees[i] > frees[best])
                    best = i;
            }
            return tiers[best] > 0 ? ids[best] : null;
        }

        private static int VulkanTier(string name, long totalMiB)
        {
            string n = name ?? "";
            if (Regex.IsMatch(n, @"Microsoft Basic Render|llvmpipe|lavapipe|SwiftShader|WARP", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return 0;
            bool explicitDiscrete = Regex.IsMatch(n, @"\b(?:RTX|GTX|RX\s+\d|Radeon\s+(?:PRO|R9|R7|VII)|Arc\s+A|Arc\s+B|Quadro|Tesla|TITAN|GeForce|FIREPRO)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (explicitDiscrete) return 2;
            bool integrated = Regex.IsMatch(n, @"Intel\(R\)\s*(?:UHD|HD|Iris|Graphics)|Radeon\(TM\)\s+Graphics|\bAMD\s+Radeon\s+Graphics\b|\bVega\s+\d+\s+Graphics\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (integrated) return 1;
            return totalMiB >= 2048 ? 2 : 1;
        }

        internal ProcessStartInfo StartInfo(Pick pick, bool eyes, bool cpu, int number, int window = 4096, int limit = 0, string device = null)
        {
            int threads = Threads(Machine.Cores);
            string gpuArgs = (string.IsNullOrEmpty(device) ? "" : " --device " + device) + Fit(limit, Interlocked.Read(ref Brain.Vram), eyes ? pick.EyesSize : 0);
            ProcessStartInfo info = new ProcessStartInfo(Server, "-m \"" + ModelPath(pick) + "\"" + (eyes ? " --mmproj \"" + EyesPath(pick) + "\"" : "") + " --host 127.0.0.1 --port " + number + " -c " + window + " -np 1 -a capri --jinja --reasoning off --no-webui --sleep-idle-seconds 900 --log-disable -t " + threads + " -tb " + threads + " -b 256 -ub 128 --poll 0 --poll-batch 0" + (cpu ? " --device none -ngl 0 --no-mmproj-offload" : gpuArgs));
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.WorkingDirectory = Folder;
            return info;
        }

        internal static Func<ProcessStartInfo, Process> Spawn = Process.Start;

        internal static int ExitCode(Process process)
        {
            try { return process.ExitCode; }
            catch (InvalidOperationException) { return -1; }
        }

        internal static void Lower(Process child)
        {
            try { child.PriorityClass = ProcessPriorityClass.BelowNormal; }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        internal void Ensure(Pick pick)
        {
            Interlocked.Increment(ref loading);
            try { Load(pick); }
            finally { lock (gate) quiet.Restart(); Interlocked.Decrement(ref loading); }
        }

        internal void Begin() { Interlocked.Increment(ref busy); }

        internal void End()
        {
            lock (gate) quiet.Restart();
            Interlocked.Decrement(ref busy);
        }

        internal bool Running { get { lock (gate) return server != null && !server.HasExited; } }

        internal int ServerId
        {
            get
            {
                lock (gate)
                {
                    try { return server != null && !server.HasExited ? server.Id : 0; }
                    catch (InvalidOperationException) { return 0; }
                }
            }
        }

        internal double Unused { get { lock (gate) return quiet.Elapsed.TotalSeconds; } }

        internal bool Rest(double seconds, Func<bool> current = null)
        {
            lock (gate)
            {
                if (server == null || Loading || Interlocked.CompareExchange(ref busy, 0, 0) > 0 || quiet.Elapsed.TotalSeconds < seconds) return false;
                if (current != null && !current()) return false;
                Stop();
                return true;
            }
        }

        private void Load(Pick pick)
        {
            int window;
            bool careful;
            lock (gate)
            {
                bool eyes = HasEyes(pick);
                window = Brain.Window;
                careful = window == Careful;
                int limit = Brain.GpuLimit;
                bool cpu = CpuOnly || limit < 0;
                if (server != null && !server.HasExited && serverEyes == eyes && serverCpu == cpu && serverWindow == window && serverLimit == limit) return;
                if (server != null) Stop();
                if (!File.Exists(Server) || !File.Exists(ModelPath(pick))) throw new BrainException("Brain not downloaded. Press Set up her brain.");
                port = FreePort();
                serverEyes = eyes;
                serverCpu = cpu;
                serverWindow = window;
                serverLimit = limit;
                // The try is marked before it starts, so a load that takes Capri or the PC down with it leaves her on the CPU for
                // this version.
                if (retryGpu && !serverCpu) KeepCpu("trying the graphics card again");
                if (!serverCpu && !vulkanProbed)
                {
                    vulkanProbed = true;
                    vulkanDevice = PickBestVulkan(ListDevices(Server));
                    if (!string.IsNullOrEmpty(vulkanDevice)) Brain.Log("brain", -1, "Multiple Vulkan devices found; selecting " + vulkanDevice + " for llama-server.");
                }
                string chosenDevice = serverCpu ? null : vulkanDevice;
#if CROSS
                server = Spawn(StartInfo(pick, eyes, serverCpu, port, window, limit, chosenDevice));
#else
                try { server = Spawn(StartInfo(pick, eyes, serverCpu, port, window, limit, chosenDevice)); }
                catch (System.ComponentModel.Win32Exception error)
                {
                    Brain.Log("brain", -1, "llama-server couldn't start: Windows error " + error.NativeErrorCode + Guards());
                    if (Barred(error.NativeErrorCode)) throw new BrainException(Refused, true);
                    if (error.NativeErrorCode == 225 || error.NativeErrorCode == 226) throw new BrainException(ServerGone, true);
                    throw new BrainException("Couldn't start my brain: " + Brain.Plainly("brain", error));
                }
#endif
                Lower(server);
                Bind(server);
            }
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed.TotalSeconds < 180)
            {
                Process running;
                bool onGpu;
                lock (gate)
                {
                    running = server; onGpu = !serverCpu;
                    if (window != serverWindow) { window = serverWindow; careful = window == Careful; }
                    else careful = careful || window == Careful;
                }
                if (running == null || running.HasExited)
                {
                    // Its own log is off, so the exit code is the only clue Copy error details can carry. A graphics driver that crashes it while loading gets one try on the CPU, as a crash mid-chat does.
                    bool retry = running != null && onGpu;
                    int code = running == null ? 0 : ExitCode(running);
                    bool barred = running != null && Barred(code);
                    string reason = "llama-server stopped while loading " + pick.Name + (onGpu ? "" : " on the CPU") + (running == null ? "" : " with exit code 0x" + ((uint)code).ToString("X8")) + (barred ? Guards() : retry ? careful ? ", keeping its previous memory size" : ", restarting it on the CPU" : "");
                    Brain.Log("brain", -1, reason);
                    if (barred) throw new BrainException(Refused, true);
                    if (!retry || careful) throw new BrainException("Brain crashed loading. Close games, press Refresh.") { Careful = careful };
                    FallBack(reason, true);
                    Ensure(pick);
                    return;
                }
                if (Healthy()) { Proven(); return; }
                Thread.Sleep(400);
            }
            throw new BrainException("Brain loaded too slowly. Close games, press Refresh.");
        }

        private bool Healthy()
        {
            try
            {
                HttpWebRequest request = (HttpWebRequest)NetGate.Open(Address + "/health");
                request.Proxy = null;
                request.Timeout = 2000;
                using (HttpWebResponse response = (HttpWebResponse)NetGate.Response(request)) return response.StatusCode == HttpStatusCode.OK;
            }
            catch (WebException) { return false; }
        }

        // The graphics card loaded her brain or answered on the marked try, so the marker goes and later starts use the card.
        // A load slower than Load's wait still gets here, from Settle or her first reply.
        internal void Proven()
        {
            lock (gate)
            {
                if (!retryGpu || server == null || serverCpu || server.HasExited) return;
                retryGpu = false;
                try { File.Delete(CpuMark); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        // An ask that reaches her brain while it's still loading gets llama-server's 503 "Loading model": Ensure lets a second ask
        // through once the server is started, like one sent while another ask restarts it with more memory. It waits for the load.
        internal bool Settle()
        {
            Interlocked.Increment(ref loading);
            try { return Wait(); }
            finally { Interlocked.Decrement(ref loading); }
        }

        private bool Wait()
        {
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed.TotalSeconds < 180)
            {
                Process running;
                lock (gate) running = server;
                if (running == null || running.HasExited) return false;
                if (Healthy()) { Proven(); return true; }
                Thread.Sleep(400);
            }
            return false;
        }

        internal static bool Lost(string problem) { return Regex.IsMatch(problem ?? "", @"ErrorDeviceLost|DEVICE_LOST|device lost|vk::", RegexOptions.IgnoreCase); }

        internal void Stop()
        {
            lock (gate)
            {
                if (server == null) return;
                try { if (!server.HasExited) { server.Kill(); server.WaitForExit(3000); } } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                server.Dispose();
                server = null;
            }
        }

        internal static int FreePort()
        {
            TcpListener probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int value = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return value;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BasicLimits
        {
            internal long ProcessTime;
            internal long JobTime;
            internal uint Flags;
            internal UIntPtr MinimumWorkingSet;
            internal UIntPtr MaximumWorkingSet;
            internal uint ActiveProcesses;
            internal UIntPtr Affinity;
            internal uint Priority;
            internal uint Scheduling;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ExtendedLimits
        {
            internal BasicLimits Basic;
            internal ulong ReadOperations;
            internal ulong WriteOperations;
            internal ulong OtherOperations;
            internal ulong ReadBytes;
            internal ulong WriteBytes;
            internal ulong OtherBytes;
            internal UIntPtr ProcessMemory;
            internal UIntPtr JobMemory;
            internal UIntPtr PeakProcessMemory;
            internal UIntPtr PeakJobMemory;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll")] private static extern bool SetInformationJobObject(IntPtr job, int kind, ref ExtendedLimits limits, int size);
        [DllImport("kernel32.dll")] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        internal static void Bind(Process child)
        {
            if (Path.DirectorySeparatorChar != '\\') return;
            try
            {
                lock (jobs)
                {
                    if (job == IntPtr.Zero)
                    {
                        IntPtr created = CreateJobObject(IntPtr.Zero, null);
                        ExtendedLimits limits = new ExtendedLimits();
                        limits.Basic.Flags = 0x2000;
                        if (created != IntPtr.Zero && SetInformationJobObject(created, 9, ref limits, Marshal.SizeOf(typeof(ExtendedLimits)))) job = created;
                    }
                    if (job != IntPtr.Zero) AssignProcessToJobObject(job, child.Handle);
                }
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
    }
}
