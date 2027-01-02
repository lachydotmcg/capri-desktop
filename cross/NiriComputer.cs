using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using Avalonia;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed class NiriComputer : IComputerDesktop
    {
        internal const int MaxPngBytes = 64 * 1024 * 1024;
        internal const int MaxImageSide = 2048;
        private const int MaxSourceDimension = 16384;

        private readonly Func<NiriSnapshotData> snapshotSource;
        private readonly Func<int, string> processIdentity;
        private readonly Func<ComputerSnapshot, ComputerRect, bool, CancellationToken, byte[]> capturer;
        private readonly Action<ulong, CancellationToken> focusAction;
        private readonly Func<(double X, double Y)?> pointerReader;
        private readonly Func<bool?> lockReader;
        private readonly Func<string, bool> isOwnApp;
        private readonly Action<int, int, CancellationToken> moveAction;
        private readonly string sessionIdentity;
        private readonly object gate = new object();
        private (double X, double Y)? lastPointer;

        internal NiriComputer(
            NiriDesktop desktop,
            CancellationToken lifetime = default,
            Func<int, string> processIdentity = null,
            Action<int, int, CancellationToken> moveAction = null,
            Func<(double X, double Y)?> pointerReader = null)
            : this(
                desktop == null ? throw new ArgumentNullException(nameof(desktop)) : desktop.SnapshotData,
                processIdentity ?? HyprlandDesktop.ReadProcessIdentity,
                DefaultCapture,
                (id, token) =>
                {
                    using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, lifetime);
                    desktop.FocusWindow(id, linked.Token).GetAwaiter().GetResult();
                },
                pointerReader,
                Limbs.SessionLocked,
                desktop.IsOwnApp,
                moveAction,
                BuildSessionId())
        {
        }

        internal NiriComputer(
            Func<NiriSnapshotData> snapshotSource,
            Func<int, string> processIdentity,
            Func<ComputerSnapshot, ComputerRect, bool, CancellationToken, byte[]> capturer,
            Action<ulong, CancellationToken> focusAction,
            Func<(double X, double Y)?> pointerReader = null,
            Func<bool?> lockReader = null,
            Func<string, bool> isOwnApp = null,
            Action<int, int, CancellationToken> moveAction = null,
            string sessionIdentity = null)
        {
            this.snapshotSource = snapshotSource ?? throw new ArgumentNullException(nameof(snapshotSource));
            this.processIdentity = processIdentity ?? throw new ArgumentNullException(nameof(processIdentity));
            this.capturer = capturer ?? throw new ArgumentNullException(nameof(capturer));
            this.focusAction = focusAction;
            this.pointerReader = pointerReader ?? (() => null);
            this.lockReader = lockReader ?? (() => null);
            this.isOwnApp = isOwnApp;
            this.moveAction = moveAction;
            this.sessionIdentity = string.IsNullOrEmpty(sessionIdentity) ? BuildSessionId() : sessionIdentity;
        }

        internal bool HasPointer
        {
            get
            {
                if (pointerReader() is { X: var x, Y: var y } && double.IsFinite(x) && double.IsFinite(y)) return true;
                lock (gate) return lastPointer.HasValue;
            }
        }

        internal static string BuildSessionId()
        {
            return (Environment.GetEnvironmentVariable("NIRI_SOCKET") ?? "") + "|" +
                (Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") ?? "") + "|" +
                Environment.UserName;
        }

        internal static ComputerRect ToRect(Rect rect)
        {
            int x = (int)Math.Floor(rect.X), y = (int)Math.Floor(rect.Y);
            return new ComputerRect(x, y, Math.Max(0, (int)Math.Ceiling(rect.Right) - x), Math.Max(0, (int)Math.Ceiling(rect.Bottom) - y));
        }

        internal static ComputerRect WindowArea(NiriMap map, NiriWindow window)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            return WindowArea(map.Output, window);
        }

        internal static ComputerRect WindowArea(NiriOutput output, NiriWindow window)
        {
            if (output == null || window?.Layout?.Position == null || window.Layout.Tile.Width <= 0 || window.Layout.Tile.Height <= 0)
                return new ComputerRect(0, 0, 0, 0);
            Point tile = window.Layout.Position.Value;
            Rect logical = new Rect(output.Logical.X + tile.X, output.Logical.Y + tile.Y, window.Layout.Tile.Width, window.Layout.Tile.Height).Intersect(output.Logical);
            if (logical.Width <= 0 || logical.Height <= 0) return new ComputerRect(0, 0, 0, 0);
            return ToRect(logical);
        }

        internal static ComputerRect DesktopArea(NiriDesktop desktop)
        {
            return desktop == null ? new ComputerRect(0, 0, 0, 0) : UnionArea(desktop.SnapshotData());
        }

        internal static ComputerRect UnionArea(NiriSnapshotData data)
        {
            if (data?.Outputs == null || data.Outputs.Length == 0) return new ComputerRect(0, 0, 0, 0);
            ComputerRect[] areas = data.Outputs.Where(o => o != null).Select(o => ToRect(o.Logical)).Where(r => r.Width > 0 && r.Height > 0).ToArray();
            if (areas.Length == 0) return new ComputerRect(0, 0, 0, 0);
            int left = areas.Min(r => r.X);
            int top = areas.Min(r => r.Y);
            int right = areas.Max(r => r.X + r.Width);
            int bottom = areas.Max(r => r.Y + r.Height);
            return new ComputerRect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        }

        internal static string LayoutId(NiriSnapshotData data)
        {
            string canonical = JsonSerializer.Serialize(new
            {
                data.LayoutEpoch,
                Outputs = data.Outputs.OrderBy(o => o.Name, StringComparer.Ordinal).Select(o => new
                {
                    o.Name,
                    X = o.Logical.X,
                    Y = o.Logical.Y,
                    W = o.Logical.Width,
                    H = o.Logical.Height,
                    o.Scale,
                    o.Transform,
                    o.PixelWidth,
                    o.PixelHeight
                }),
                Workspaces = data.Workspaces.OrderBy(w => w.Id).Select(w => new { w.Id, w.Output, w.Active })
            });
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        }

        private bool IsOwnWindow(NiriWindow window)
        {
            if (window.Pid == Environment.ProcessId) return true;
            if (string.IsNullOrEmpty(window.App)) return false;
            if (window.App.Equals("Capri", StringComparison.OrdinalIgnoreCase)) return true;
            if (window.App.StartsWith("Capri.Niri." + Environment.ProcessId + ".", StringComparison.Ordinal)) return true;
            return isOwnApp != null && isOwnApp(window.App);
        }

        public ComputerSnapshot Snapshot(string output = null, bool focus = false)
        {
            if (lockReader() == true) throw new InvalidOperationException("Screen capture and input are unavailable while the session is locked.");
            NiriSnapshotData data = snapshotSource();
            if (data == null || !data.WindowsReady) throw new InvalidOperationException("niri window state is not ready yet.");
            NiriOutput[] orderedOutputs = data.Outputs.OrderBy(item => item.Name, StringComparer.Ordinal).ToArray();
            NiriOutput requestedOutput = output == null ? null : Array.Find(orderedOutputs, item => item.Name.Equals(output, StringComparison.OrdinalIgnoreCase));
            if (output != null && requestedOutput == null) throw new InvalidOperationException("The requested output is not connected.");

            NiriWindow picked = null;
            NiriOutput pickedOutput = null;
            int pickedMonitor = -1;
            int pickedRank = int.MaxValue;
            long focusedId = data.Focused?.Id ?? -1;

            foreach (NiriWindow window in data.Windows)
            {
                if (window == null || window.Id <= 0 || window.Pid <= 0 || IsOwnWindow(window)) continue;
                NiriWorkspace space = Array.Find(data.Workspaces, item => item.Id == window.Workspace);
                if (space == null || !space.Active) continue;
                int monitorIndex = Array.FindIndex(orderedOutputs, item => item.Name == space.Output);
                if (monitorIndex < 0) continue;
                NiriOutput display = orderedOutputs[monitorIndex];
                if (requestedOutput != null && !display.Name.Equals(requestedOutput.Name, StringComparison.OrdinalIgnoreCase)) continue;
                ComputerRect area = WindowArea(display, window);
                if (area.Width <= 0 || area.Height <= 0) continue;
                int rank = window.Focused ? 0 : window.Id == focusedId ? 1 : 2;
                if (rank < pickedRank)
                {
                    picked = window;
                    pickedOutput = display;
                    pickedMonitor = monitorIndex;
                    pickedRank = rank;
                }
            }

            if (picked == null) throw new InvalidOperationException("There is no recent application window to use.");
            string birth = processIdentity(picked.Pid);
            if (string.IsNullOrEmpty(birth)) throw new InvalidOperationException("The target process identity is unavailable.");
            ComputerRect pickedArea = WindowArea(pickedOutput, picked);
            int workspace = picked.Workspace >= int.MinValue && picked.Workspace <= int.MaxValue ? (int)picked.Workspace : 0;
            ComputerTarget target = new ComputerTarget("niri:" + picked.Id.ToString(CultureInfo.InvariantCulture), picked.Pid, birth, picked.App ?? "", pickedArea, pickedMonitor, workspace);
            ComputerOutput selected = new ComputerOutput(pickedOutput.Name, ToRect(pickedOutput.Logical), pickedOutput.Scale, pickedOutput.Transform, pickedOutput.PixelWidth, pickedOutput.PixelHeight);
            string layout = LayoutId(data);

            if (focus && !picked.Focused)
            {
                if (focusAction == null) throw new InvalidOperationException("Window focus is unavailable on this niri session.");
                focusAction((ulong)picked.Id, CancellationToken.None);
                ComputerSnapshot focused = Snapshot(output, false);
                if (focused.Target != target || focused.Layout != layout || !focused.Active)
                    throw new InvalidOperationException("The intended target changed while gaining focus.");
                return focused;
            }

            (double X, double Y) pointer = ReadPointer();
            bool hasPointer = double.IsFinite(pointer.X) && double.IsFinite(pointer.Y);
            return new ComputerSnapshot(sessionIdentity, layout, target, selected, pointer.X, pointer.Y, picked.Focused, data.FocusEpoch, data.LayoutEpoch, hasPointer);
        }

        private (double X, double Y) ReadPointer()
        {
            (double X, double Y)? read = pointerReader();
            if (read.HasValue && double.IsFinite(read.Value.X) && double.IsFinite(read.Value.Y)) return read.Value;
            lock (gate) return lastPointer ?? (double.NaN, double.NaN);
        }

        public ComputerFrame Capture(ComputerSnapshot source, bool crop, CancellationToken token)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            token.ThrowIfCancellationRequested();
            ComputerRect area = crop ? source.Target.Area.Intersect(source.Output.Area) : source.Output.Area;
            if (area.Width <= 0 || area.Height <= 0) throw new InvalidOperationException("The target is not visible on the selected output.");
            byte[] png = capturer(source, area, crop, token);
            if (png == null || png.Length == 0) throw new InvalidOperationException("niri returned no screenshot image.");
            if (png.Length > MaxPngBytes) throw new InvalidOperationException("niri screenshot exceeded its 64 MiB limit.");
            token.ThrowIfCancellationRequested();
            ComputerSnapshot after = Snapshot(source.Output.Name, false);
            ComputerJobs.Same(source, after, false);
            using SKData raw = SKData.CreateCopy(png);
            using SKCodec codec = SKCodec.Create(raw);
            if (codec == null || codec.Info.Width < 1 || codec.Info.Height < 1 || codec.Info.Width > MaxSourceDimension || codec.Info.Height > MaxSourceDimension)
                throw new InvalidOperationException("niri returned an unreadable or oversized image.");
            using SKBitmap decoded = SKBitmap.Decode(codec);
            if (decoded == null || decoded.Width < 1 || decoded.Height < 1)
                throw new InvalidOperationException("niri returned an unreadable or oversized image.");
            SKBitmap output = decoded;
            SKBitmap resized = null;
            try
            {
                if (Math.Max(decoded.Width, decoded.Height) > MaxImageSide)
                {
                    double factor = (double)MaxImageSide / Math.Max(decoded.Width, decoded.Height);
                    int width = Math.Max(1, (int)Math.Round(decoded.Width * factor));
                    int height = Math.Max(1, (int)Math.Round(decoded.Height * factor));
                    resized = decoded.Resize(new SKImageInfo(width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
                    if (resized == null) throw new InvalidOperationException("niri screenshot could not be resized.");
                    output = resized;
                }
                using SKImage image = SKImage.FromBitmap(output);
                using SKData encoded = image.Encode(SKEncodedImageFormat.Jpeg, 90);
                if (encoded == null) throw new InvalidOperationException("niri screenshot could not be encoded.");
                token.ThrowIfCancellationRequested();
                return new ComputerFrame { Source = after, Area = area, Png = png, Jpeg = encoded.ToArray(), Width = output.Width, Height = output.Height };
            }
            finally { resized?.Dispose(); }
        }

        public void Move(int x, int y, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (moveAction == null) throw new InvalidOperationException("Pointer movement requires a native input backend on niri.");
            moveAction(x, y, token);
            lock (gate) lastPointer = (x, y);
        }

        private static byte[] DefaultCapture(ComputerSnapshot source, ComputerRect area, bool crop, CancellationToken token)
        {
            string directory = Path.Combine(Path.GetTempPath(), "capri-niri-shot-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "shot.png");
            try
            {
                string[] args;
                if (crop && source.Target.Address != null && source.Target.Address.StartsWith("niri:", StringComparison.Ordinal) &&
                    ulong.TryParse(source.Target.Address.Substring(5), NumberStyles.None, CultureInfo.InvariantCulture, out ulong windowId) && windowId > 0)
                {
                    args = new[] { "msg", "action", "screenshot-window", "--id", windowId.ToString(CultureInfo.InvariantCulture), "--path", path };
                }
                else if (!crop)
                {
                    args = new[] { "msg", "action", "screenshot-screen", "--show-pointer", "false", "--path", path };
                }
                else
                {
                    throw new InvalidOperationException("niri window capture requires a valid window ID.");
                }
                RunCaptureCommand("niri", args, token);
                if (!File.Exists(path)) throw new InvalidOperationException("niri screenshot action did not write an image file.");
                FileInfo info = new FileInfo(path);
                if (info.Length <= 0) throw new InvalidOperationException("niri screenshot action wrote an empty image.");
                if (info.Length > MaxPngBytes) throw new InvalidOperationException("niri screenshot exceeded its 64 MiB limit.");
                return File.ReadAllBytes(path);
            }
            finally
            {
                try { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static void RunCaptureCommand(string executable, string[] arguments, CancellationToken token)
        {
            using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(10000);
            Process process;
            try
            {
                process = Process.Start(ComputerProcess.Start(executable, arguments));
            }
            catch (Win32Exception)
            {
                throw new InvalidOperationException("niri screenshot capture is unavailable because the niri command could not be started.");
            }
            if (process == null) throw new InvalidOperationException("niri screenshot capture could not be started.");
            using (process)
            using (CancellationTokenRegistration stopped = deadline.Token.Register(() => ComputerProcess.Stop(process)))
            {
                try
                {
                    try { process.StandardInput.Close(); }
                    catch (IOException) { }
                    catch (InvalidOperationException) { }
                    System.Threading.Tasks.Task outputTask = process.StandardOutput.BaseStream.CopyToAsync(Stream.Null, deadline.Token);
                    System.Threading.Tasks.Task<string> errorTask = ReadBoundedError(process.StandardError, deadline.Token);
                    process.WaitForExitAsync(deadline.Token).GetAwaiter().GetResult();
                    outputTask.GetAwaiter().GetResult();
                    string error = errorTask.GetAwaiter().GetResult().Trim();
                    if (process.ExitCode != 0)
                        throw new InvalidOperationException("niri screenshot action is unsupported or failed (exit " + process.ExitCode + ")" + (error.Length == 0 ? "." : ": " + error));
                }
                finally { ComputerProcess.Stop(process); }
            }
        }

        private static async System.Threading.Tasks.Task<string> ReadBoundedError(StreamReader stream, CancellationToken token)
        {
            StringBuilder message = new StringBuilder();
            char[] buffer = new char[1024];
            int count;
            while ((count = await stream.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
                if (message.Length < 500) message.Append(buffer, 0, Math.Min(count, 500 - message.Length));
            return message.ToString();
        }
    }
}
