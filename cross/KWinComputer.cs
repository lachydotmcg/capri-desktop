using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed record KWinSnapshotState(
        bool Live,
        bool Locked,
        string SessionId,
        double Width,
        IReadOnlyList<KWinWindow> Windows,
        IReadOnlyList<ComputerOutput> Outputs,
        long FocusEpoch,
        long LayoutEpoch);

    internal sealed class KWinComputer : IComputerDesktop
    {
        private const int MaxPngBytes = 64 * 1024 * 1024;
        private const int MaxDecodedDimension = 16384;
        private const int MaxSide = 2048;
        private readonly Func<KWinSnapshotState> snapshotSource;
        private readonly Func<int, string> processIdentity;
        private readonly Func<ComputerSnapshot, ComputerRect, bool, CancellationToken, byte[]> capturer;
        private readonly Func<long, bool> focusAction;
        private readonly Func<double[]> pointerReader;
        private readonly CancellationToken lifetime;
        private readonly bool allowDesktop;

        internal KWinComputer(CancellationToken lifetime = default, bool allowDesktop = false)
            : this(LiveState, HyprlandDesktop.ReadProcessIdentity, DefaultCapture, id => KWinBridge.Act(id, "activate"), KWinMouse.Ask, lifetime, allowDesktop) { }

        internal KWinComputer(
            Func<KWinSnapshotState> snapshotSource,
            Func<int, string> processIdentity,
            Func<ComputerSnapshot, ComputerRect, bool, CancellationToken, byte[]> capturer,
            Func<long, bool> focusAction,
            Func<double[]> pointerReader,
            CancellationToken lifetime = default,
            bool allowDesktop = false)
        {
            this.snapshotSource = snapshotSource;
            this.processIdentity = processIdentity;
            this.capturer = capturer;
            this.focusAction = focusAction;
            this.pointerReader = pointerReader;
            this.lifetime = lifetime;
            this.allowDesktop = allowDesktop;
        }

        private static KWinSnapshotState LiveState()
        {
            string session = (Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") ?? "") + "|" + Environment.UserName + "|kde";
            return new KWinSnapshotState(
                KWinBridge.Live,
                Limbs.SessionLocked() == true,
                session,
                KWinBridge.Width,
                KWinBridge.Stack(),
                KWinBridge.Outputs().Select(o => new ComputerOutput(o.Name, new ComputerRect(o.X, o.Y, o.Width, o.Height), o.Scale, o.Transform, (int)Math.Round(o.Width * o.Scale), (int)Math.Round(o.Height * o.Scale))).ToList(),
                KWinBridge.FocusEpoch,
                KWinBridge.LayoutEpoch);
        }

        internal static ComputerRect DesktopArea()
        {
            return UnionArea(BuildOutputs(LiveState()));
        }

        private static List<ComputerOutput> BuildOutputs(KWinSnapshotState state)
        {
            if (state.Outputs != null && state.Outputs.Count > 0) return state.Outputs.ToList();
            int right = state.Width > 0 ? (int)Math.Round(state.Width) : 0;
            int minX = 0, minY = 0, bottom = 0;
            bool any = false;
            if (state.Windows != null)
            {
                foreach (KWinWindow window in state.Windows)
                {
                    if (window.Bounds.Width <= 0 || window.Bounds.Height <= 0) continue;
                    if (!any) { minX = window.Bounds.X; minY = window.Bounds.Y; any = true; }
                    else { minX = Math.Min(minX, window.Bounds.X); minY = Math.Min(minY, window.Bounds.Y); }
                    right = Math.Max(right, window.Bounds.Right);
                    bottom = Math.Max(bottom, window.Bounds.Bottom);
                }
            }
            if (!any) { minX = 0; minY = 0; }
            int width = right - minX;
            int height = bottom - minY;
            if (width <= 0 || height <= 0) return new List<ComputerOutput>();
            return new List<ComputerOutput> { new ComputerOutput("desktop", new ComputerRect(minX, minY, width, height), 1, 0, width, height) };
        }

        private static ComputerRect UnionArea(IReadOnlyList<ComputerOutput> outputs)
        {
            if (outputs == null || outputs.Count == 0) return new ComputerRect(0, 0, 0, 0);
            int left = outputs.Min(o => o.Area.X);
            int top = outputs.Min(o => o.Area.Y);
            int right = outputs.Max(o => o.Area.X + o.Area.Width);
            int bottom = outputs.Max(o => o.Area.Y + o.Area.Height);
            return new ComputerRect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        }

        private static string LayoutKey(long epoch, IReadOnlyList<ComputerOutput> outputs)
        {
            return epoch + "|" + string.Join(";", outputs.OrderBy(o => o.Name, StringComparer.Ordinal).Select(o =>
                o.Name + ":" + o.Area.X + "," + o.Area.Y + "," + o.Area.Width + "," + o.Area.Height + "@" + o.Scale + "/" + o.Transform));
        }

        private static ComputerRect RectOf(Avalonia.PixelRect rect)
        {
            return new ComputerRect(rect.X, rect.Y, Math.Max(0, rect.Width), Math.Max(0, rect.Height));
        }

        private (double X, double Y, bool HasPointer) ReadPointer(ComputerRect desktop)
        {
            if (pointerReader == null || desktop.Width <= 1 || desktop.Height <= 1) return (double.NaN, double.NaN, false);
            double[] raw = pointerReader();
            if (raw == null || raw.Length < 2 || !double.IsFinite(raw[0]) || !double.IsFinite(raw[1]) || raw[0] < 0 || raw[0] > 1 || raw[1] < 0 || raw[1] > 1)
                return (double.NaN, double.NaN, false);
            return (desktop.X + raw[0] * (desktop.Width - 1), desktop.Y + raw[1] * (desktop.Height - 1), true);
        }

        private static int OutputIndex(IReadOnlyList<ComputerOutput> outputs, ComputerRect area, string requested)
        {
            if (requested != null)
            {
                for (int i = 0; i < outputs.Count; i++)
                    if (outputs[i].Name.Equals(requested, StringComparison.OrdinalIgnoreCase)) return i;
                return -1;
            }
            int best = 0;
            long bestArea = -1;
            for (int i = 0; i < outputs.Count; i++)
            {
                ComputerRect overlap = area.Intersect(outputs[i].Area);
                long size = (long)overlap.Width * overlap.Height;
                if (size > bestArea) { bestArea = size; best = i; }
            }
            return best;
        }

        public ComputerSnapshot Snapshot(string output = null, bool focus = false)
        {
            KWinSnapshotState state = snapshotSource();
            if (!state.Live) throw new InvalidOperationException("The KWin window bridge is not connected.");
            if (state.Locked) throw new InvalidOperationException("Screen capture and input are unavailable while the session is locked.");
            List<ComputerOutput> outputs = BuildOutputs(state);
            if (outputs.Count == 0) throw new InvalidOperationException("No KWin output geometry is available.");
            int requestedIndex = -1;
            if (output != null)
            {
                requestedIndex = OutputIndex(outputs, default, output);
                if (requestedIndex < 0) throw new InvalidOperationException("The requested output is not connected.");
            }
            ComputerRect desktop = UnionArea(outputs);
            int own = Environment.ProcessId;
            IEnumerable<KWinWindow> candidates = (state.Windows ?? Array.Empty<KWinWindow>())
                .Where(w => w != null && w.Pid > 0 && w.Pid != own && !w.Minimized && w.Shown && w.Bounds.Width > 0 && w.Bounds.Height > 0
                    && !string.Equals(w.Class, "Capri", StringComparison.OrdinalIgnoreCase));
            if (requestedIndex >= 0)
            {
                ComputerRect filter = outputs[requestedIndex].Area;
                candidates = candidates.Where(w =>
                {
                    ComputerRect overlap = RectOf(w.Bounds).Intersect(filter);
                    return overlap.Width > 0 && overlap.Height > 0;
                });
            }
            KWinWindow picked = candidates.OrderBy(w => w.Active ? 0 : 1).FirstOrDefault();
            string layout = LayoutKey(state.LayoutEpoch, outputs);
            (double px, double py, bool hasPointer) = ReadPointer(desktop);
            if (picked == null && !allowDesktop) throw new InvalidOperationException("There is no recent application window to use.");
            if (picked == null)
            {
                int index = requestedIndex >= 0 ? requestedIndex : 0;
                ComputerOutput display = outputs[index];
                string ownBirth = processIdentity(own);
                if (string.IsNullOrEmpty(ownBirth)) throw new InvalidOperationException("The target process identity is unavailable.");
                ComputerTarget background = new ComputerTarget("desktop", own, ownBirth, "desktop", display.Area, index, 0);
                return new ComputerSnapshot(state.SessionId, layout, background, display, px, py, false, state.FocusEpoch, state.LayoutEpoch, hasPointer);
            }
            string birth = processIdentity(picked.Pid);
            if (string.IsNullOrEmpty(birth)) throw new InvalidOperationException("The target process identity is unavailable.");
            ComputerRect area = RectOf(picked.Bounds);
            int monitor = requestedIndex >= 0 ? requestedIndex : OutputIndex(outputs, area, null);
            ComputerOutput selected = outputs[monitor];
            ComputerTarget target = new ComputerTarget(picked.Key, picked.Pid, birth, picked.Class ?? "", area, monitor, 0);
            if (focus && !picked.Active)
            {
                if (focusAction == null || !focusAction(picked.Id))
                    throw new InvalidOperationException("Couldn't focus the recent app.");
                ComputerSnapshot focused = Snapshot(output, false);
                if (focused.Target != target || focused.Layout != layout || !focused.Active)
                    throw new InvalidOperationException("The intended target changed while gaining focus.");
                return focused;
            }
            return new ComputerSnapshot(state.SessionId, layout, target, selected, px, py, picked.Active, state.FocusEpoch, state.LayoutEpoch, hasPointer);
        }

        public ComputerFrame Capture(ComputerSnapshot source, bool crop, CancellationToken token)
        {
            if (source == null) throw new InvalidOperationException("A target snapshot is required for capture.");
            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, lifetime);
            CancellationToken active = linked.Token;
            active.ThrowIfCancellationRequested();
            ComputerRect area = crop ? source.Target.Area.Intersect(source.Output.Area) : source.Output.Area;
            if (area.Width <= 0 || area.Height <= 0)
                throw new InvalidOperationException("The target is not visible on the selected output.");
            byte[] png = capturer(source, area, crop, active);
            if (png == null || png.Length == 0) throw new InvalidOperationException("No readable image was captured.");
            if (png.Length > MaxPngBytes) throw new InvalidOperationException("The captured screenshot exceeded its 64 MiB limit.");
            active.ThrowIfCancellationRequested();
            ComputerSnapshot after = Snapshot(source.Output.Name);
            ComputerJobs.Same(source, after, false);
            using SKBitmap decoded = DecodeBounded(png);
            using SKBitmap fitted = Fit(decoded, MaxSide);
            using SKImage image = SKImage.FromBitmap(fitted);
            using SKData encoded = image.Encode(SKEncodedImageFormat.Jpeg, 90);
            if (encoded == null || encoded.Size == 0)
                throw new InvalidOperationException("Failed to encode the captured screenshot.");
            active.ThrowIfCancellationRequested();
            return new ComputerFrame { Source = after, Area = area, Png = png, Jpeg = encoded.ToArray(), Width = fitted.Width, Height = fitted.Height };
        }

        internal static SKBitmap Fit(SKBitmap source, int maxSide)
        {
            int longest = Math.Max(source.Width, source.Height);
            if (longest <= maxSide) return source.Copy();
            double ratio = (double)maxSide / longest;
            int width = Math.Max(1, (int)Math.Round(source.Width * ratio));
            int height = Math.Max(1, (int)Math.Round(source.Height * ratio));
            var target = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
            using var canvas = new SKCanvas(target);
            canvas.DrawBitmap(source, new SKRect(0, 0, width, height));
            canvas.Flush();
            return target;
        }

        internal static SKBitmap DecodeBounded(byte[] png)
        {
            using var stream = new MemoryStream(png, writable: false);
            using SKCodec codec = SKCodec.Create(stream);
            if (codec == null) throw new InvalidOperationException("Screen capture returned an unreadable image.");
            SKImageInfo info = codec.Info;
            if (info.Width < 1 || info.Height < 1 || info.Width > MaxDecodedDimension || info.Height > MaxDecodedDimension)
                throw new InvalidOperationException("Screen capture returned invalid or oversized image dimensions.");
            SKBitmap bitmap = SKBitmap.Decode(codec);
            if (bitmap == null || bitmap.Width < 1 || bitmap.Height < 1)
                throw new InvalidOperationException("Screen capture returned an unreadable image.");
            return bitmap;
        }

        internal static byte[] CropPng(byte[] fullPng, ComputerRect desktop, ComputerRect area)
        {
            using SKBitmap decoded = DecodeBounded(fullPng);
            if (desktop.Width <= 0 || desktop.Height <= 0)
                throw new InvalidOperationException("Screen capture returned an unreadable image.");
            double scaleX = (double)decoded.Width / desktop.Width;
            double scaleY = (double)decoded.Height / desktop.Height;
            int x = Math.Clamp((int)Math.Floor((area.X - desktop.X) * scaleX), 0, decoded.Width - 1);
            int y = Math.Clamp((int)Math.Floor((area.Y - desktop.Y) * scaleY), 0, decoded.Height - 1);
            int w = Math.Clamp((int)Math.Ceiling(area.Width * scaleX), 1, decoded.Width - x);
            int h = Math.Clamp((int)Math.Ceiling(area.Height * scaleY), 1, decoded.Height - y);
            using var cropped = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
            using var canvas = new SKCanvas(cropped);
            canvas.DrawBitmap(decoded, new SKRect(x, y, x + w, y + h), new SKRect(0, 0, w, h));
            canvas.Flush();
            using SKImage image = SKImage.FromBitmap(cropped);
            using SKData png = image.Encode(SKEncodedImageFormat.Png, 100);
            return png.ToArray();
        }

        internal static byte[] SelectAreaPng(byte[] fullPng, ComputerRect desktop, ComputerRect area, bool crop)
        {
            return !crop && desktop == area ? fullPng : CropPng(fullPng, desktop, area);
        }

        private static byte[] DefaultCapture(ComputerSnapshot source, ComputerRect area, bool crop, CancellationToken token)
        {
            string spectacle = FindOnPath("spectacle");
            if (spectacle == null)
                throw new InvalidOperationException("Screen capture on KDE Wayland needs Spectacle (spectacle -b -n -f) or authorized org.kde.KWin.ScreenShot2.");
            string file = Path.Combine(Path.GetTempPath(), "capri-kwin-" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                ComputerProcess.Bytes(spectacle, new[] { "-b", "-n", "-f", "-o", file }, token, 10000, 1024 * 1024);
                if (!File.Exists(file))
                    throw new InvalidOperationException("Spectacle did not write a screenshot file.");
                var info = new FileInfo(file);
                if (info.Length <= 0 || info.Length > MaxPngBytes)
                    throw new InvalidOperationException("Spectacle returned an empty or oversized screenshot.");
                byte[] full = File.ReadAllBytes(file);
                return SelectAreaPng(full, DesktopArea(), area, crop);
            }
            catch (OperationCanceledException) { throw; }
            catch (InvalidOperationException) { throw; }
            catch (Exception error)
            {
                throw new InvalidOperationException("Screen capture on KDE Wayland failed (Spectacle or org.kde.KWin.ScreenShot2 unavailable): " + error.Message);
            }
            finally
            {
                try { if (File.Exists(file)) File.Delete(file); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static string FindOnPath(string name)
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = Path.Combine(dir, name);
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        public void Move(int x, int y, CancellationToken token)
        {
            ComputerRect desktop = UnionArea(BuildOutputs(snapshotSource()));
            (double nx, double ny) = FingersInput.Normalize(x, y, desktop);
            Fingers.MoveTo(nx, ny, () => !token.IsCancellationRequested);
        }
    }
}
