using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal interface IGlassPaced
    {
        int Pace(double now);
    }

    internal sealed class GlassClock : IDisposable
    {
        private double dueAt;

        private static readonly Stopwatch time = Stopwatch.StartNew();
        private readonly object gate = new object();
        private readonly AutoResetEvent pulse = new AutoResetEvent(false);
        private Thread thread;
        private bool stopped, disposed, enabled, ready;
        private int requested, pending, binding;
        private long second, frames;
        private int frameCount, fps, refreshHz;
        private double cpuTotal, cpuMs;

        public static double Now { get { return time.Elapsed.TotalMilliseconds; } }
        public long Frames { get { lock (gate) return frames; } }
        public int RefreshHz { get { lock (gate) return refreshHz; } }
        public int Fps { get { lock (gate) { RollSecond(Now); return fps; } } }
        public double CpuMs { get { lock (gate) { RollSecond(Now); return cpuMs; } } }

        internal void Bind(IntPtr window, IntPtr latency, string display, bool wasReady)
        {
            Unbind();
            lock (gate)
            {
                if (disposed) return;
                stopped = false;
                ready = wasReady;
                refreshHz = GlassWindowNative.RefreshRate(display);
                thread = new Thread(delegate() { Run(window, latency, display); });
                thread.IsBackground = true;
                thread.Name = "Capri glass clock";
                thread.Start();
            }
        }

        internal bool Unbind()
        {
            Thread old;
            lock (gate)
            {
                old = thread;
                if (old == null) return false;
                stopped = true;
                pulse.Set();
            }
            old.Join();
            lock (gate)
            {
                thread = null;
                bool wasReady = ready;
                ready = false;
                binding++;
                return wasReady;
            }
        }

        internal void Enable(bool value)
        {
            lock (gate)
            {
                if (disposed) return;
                enabled = value;
                Interlocked.Exchange(ref requested, value ? 1 : 0);
                pulse.Set();
            }
        }

        public void Wake()
        {
            lock (gate)
            {
                if (disposed || !enabled) return;
                dueAt = 0;
                Interlocked.Exchange(ref requested, 1);
                pulse.Set();
            }
        }

        internal bool BeginFrame(int token)
        {
            lock (gate) return !disposed && !stopped && enabled && thread != null && token == binding;
        }

        internal void FinishFrame(int token, bool presented, bool moving, double cpuTime, int pace = 0)
        {
            lock (gate)
            {
                if (disposed) return;
                if (presented)
                {
                    RollSecond(Now);
                    frames++;
                    frameCount++;
                    cpuTotal += cpuTime;
                    if (token == binding) ready = false;
                }
                if (moving && enabled)
                {
                    dueAt = pace > 0 ? Now + 1000.0 / pace - 2 : 0;
                    Interlocked.Exchange(ref requested, 1);
                }
                Interlocked.Exchange(ref pending, 0);
                pulse.Set();
            }
        }

        internal void ForgetFrame()
        {
            lock (gate) Interlocked.Exchange(ref pending, 0);
        }

        private void RollSecond(double now)
        {
            long current = (long)(now / 1000);
            if (current == second) return;
            fps = current == second + 1 ? frameCount : 0;
            cpuMs = fps == 0 ? 0 : cpuTotal / fps;
            second = current;
            frameCount = 0;
            cpuTotal = 0;
        }

        private void Run(IntPtr window, IntPtr latency, string display)
        {
            IntPtr[] waits = { pulse.SafeWaitHandle.DangerousGetHandle(), latency };
            GlassWindowNative.GlassVBlank blank = new GlassWindowNative.GlassVBlank();
            bool triedAdapter = false;
            double period = refreshHz > 0 ? 1000.0 / refreshHz : 0, next = 0;
            try
            {
                for (;;)
                {
                    bool pace;
                    double wait = 0;
                    lock (gate)
                    {
                        if (stopped) return;
                        pace = enabled && requested != 0 && pending == 0;
                        if (pace && dueAt > Now) wait = dueAt - Now;
                        if (pace && ready)
                        {
                            Interlocked.Exchange(ref requested, 0);
                            Interlocked.Exchange(ref pending, 1);
                            if (!GlassWindowNative.PostMessage(window, GlassWindow.FrameMessage, new IntPtr(binding), IntPtr.Zero))
                                Interlocked.Exchange(ref pending, 0);
                            pace = false;
                        }
                    }
                    if (!pace)
                    {
                        pulse.WaitOne();
                        continue;
                    }
                    if (wait > 0)
                    {
                        pulse.WaitOne((int)Math.Ceiling(wait));
                        continue;
                    }
                    if (latency != IntPtr.Zero)
                    {
                        uint result = GlassWindowNative.WaitForMultipleObjects(2, waits, false, uint.MaxValue);
                        if (result == 0) continue;
                        if (result != 1)
                        {
                            latency = IntPtr.Zero;
                            continue;
                        }
                        if (period > 0)
                        {
                            double tick = Now;
                            if (next - tick >= period)
                            {
                                VerticalBlank(display, ref blank, ref triedAdapter);
                                tick = Now;
                            }
                            next = Math.Max(tick, next + period);
                        }
                    }
                    else
                    {
                        VerticalBlank(display, ref blank, ref triedAdapter);
                    }
                    lock (gate) ready = true;
                }
            }
            finally
            {
                GlassWindowNative.CloseVBlank(ref blank);
            }
        }

        private void VerticalBlank(string display, ref GlassWindowNative.GlassVBlank blank, ref bool opened)
        {
            if (!opened)
            {
                GlassWindowNative.OpenVBlank(display, ref blank);
                opened = true;
            }
            if (blank.Adapter != 0 && GlassWindowNative.D3DKMTWaitForVerticalBlankEvent(ref blank) == 0) return;
            GlassWindowNative.CloseVBlank(ref blank);
            if (GlassWindowNative.DwmFlush() != 0)
                pulse.WaitOne(Math.Max(1, 1000 / (refreshHz > 0 ? refreshHz : 60)));
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed) return;
                disposed = true;
            }
            Unbind();
            pulse.Dispose();
        }
    }

    internal class GlassWindow : Form
    {
        internal const int FrameMessage = 0x8001;
        private const int RecoverMessage = 0x8002;
        private const int PaintMessage = 0x000f;
        private const int EraseBackgroundMessage = 0x0014;
        private const int HitTestMessage = 0x0084;
        private const int DpiChangedMessage = 0x02e0;
        private const int DisplayChangedMessage = 0x007e;
        private const int SettingChangedMessage = 0x001a;
        private readonly IGlassScene scene;
        private readonly GlassClock clock = new GlassClock();
        private GlassSwap swap;
        private IntPtr monitor;
        private string display;
        private int generation;
        private Size bufferSize;
        private SizeF sceneSize;
        private float scale = 1;
        private bool layingOut, subscribed, closingHandle, recoveredSinceFrame;
        private GlassPath[] shape;
        private GlassPath backdropShape;
        private Color backdropTint;
        private GlassBackdrop backdrop;

        public GlassWindow(IGlassScene scene)
        {
            if (scene == null) throw new ArgumentNullException("scene");
            this.scene = scene;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
            Fit = 1;
            ClientSize = ScenePixels(scene.Size, 1);
        }

        private float zoom = 1;

        internal float Zoom
        {
            get { return zoom; }
            set
            {
                value = Math.Max(0.25f, Math.Min(4, value));
                if (value == zoom) return;
                zoom = value;
                if (IsHandleCreated) UpdateLayout(0);
            }
        }

        internal void ClearBackdrop()
        {
            backdropShape = null;
            RemoveBackdrop();
        }

        internal GlassClock Clock { get { return clock; } }
        internal float Fit { get; private set; }
        internal string RenderProblem { get; private set; }
        public bool BackdropWorking { get { return backdrop != null; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.Style |= unchecked((int)0x80000000);
                parameters.ExStyle |= 0x00200000;
                return parameters;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            closingHandle = false;
            recoveredSinceFrame = false;
            GlassGpu.Start();
            GlassGpu.Resetting += OnGpuResetting;
            subscribed = true;
            UpdateLayout(0);
            ApplyShape();
            EnsureTarget();
            SyncBackdrop(true);
            UpdateActivity();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            closingHandle = true;
            if (subscribed)
            {
                GlassGpu.Resetting -= OnGpuResetting;
                subscribed = false;
            }
            clock.Enable(false);
            ReleaseTarget();
            clock.ForgetFrame();
            RemoveBackdrop();
            base.OnHandleDestroyed(e);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) clock.Dispose();
        }

        private bool CanDraw
        {
            get { return IsHandleCreated && !closingHandle && Visible && WindowState != FormWindowState.Minimized; }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!IsHandleCreated || closingHandle) return;
            SyncBackdrop(false);
            UpdateActivity();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            if (!IsHandleCreated || closingHandle || layingOut) return;
            IntPtr next = GlassWindowNative.MonitorFromWindow(Handle, 2);
            if (monitor != next) UpdateLayout(0);
            else SyncBackdrop(false);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (!IsHandleCreated || closingHandle || layingOut) return;
            if (WindowState != FormWindowState.Minimized) UpdateLayout(0);
            SyncBackdrop(false);
            UpdateActivity();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void SetClientSizeCore(int x, int y)
        {
            if (scene != null && IsHandleCreated && !closingHandle && !layingOut && WindowState == FormWindowState.Normal)
            {
                Size desired = ScenePixels(scene.Size, scale);
                x = desired.Width;
                y = desired.Height;
            }
            base.SetClientSizeCore(x, y);
        }

        private static Size ScenePixels(SizeF size, float scale)
        {
            return new Size(Math.Max(1, (int)Math.Ceiling(size.Width * scale)),
                Math.Max(1, (int)Math.Ceiling(size.Height * scale)));
        }

        private void UpdateLayout(int dpi, bool refreshDisplay = false)
        {
            if (!IsHandleCreated || closingHandle || layingOut || WindowState == FormWindowState.Minimized) return;
            layingOut = true;
            try
            {
                IntPtr next = GlassWindowNative.MonitorFromWindow(Handle, 2);
                GlassWindowNative.GlassMonitor info = GlassWindowNative.MonitorInfo(next);
                string nextDisplay = info.DeviceName;
                bool monitorChanged = monitor != next || display != nextDisplay;
                monitor = next;
                display = nextDisplay;
                if (dpi <= 0) dpi = GlassWindowNative.WindowDpi(Handle);
                float dpiScale = dpi / 96f * zoom;
                SizeF size = scene.Size;
                sceneSize = size;
                Fit = info.Work.Bottom > info.Work.Top && size.Height > 0
                    ? Math.Min(1, (info.Work.Bottom - info.Work.Top - 16) / (size.Height * dpiScale))
                    : 1;
                float nextScale = dpiScale * Fit;
                bool scaleChanged = scale != nextScale;
                scale = nextScale;
                Size desired = ScenePixels(size, scale);
                if (ClientSize != desired) ClientSize = desired;
                if (scaleChanged) ApplyShape();
                bool resize = ClientSize != bufferSize || scaleChanged || monitorChanged;
                if (swap != null && (resize || refreshDisplay))
                {
                    IntPtr oldWait = swap.WaitHandle;
                    bool wasReady = clock.Unbind();
                    try
                    {
                        if (resize)
                        {
                            swap.Resize(ClientSize.Width, ClientSize.Height);
                            bufferSize = ClientSize;
                        }
                        IntPtr wait = swap.WaitHandle;
                        clock.Bind(Handle, wait, display, wasReady && wait != IntPtr.Zero && wait == oldWait);
                    }
                    catch (GlassGpuException error)
                    {
                        HandleGpuError(error);
                    }
                }
                SyncBackdrop(scaleChanged);
            }
            finally
            {
                layingOut = false;
            }
            Redraw();
        }

        private void EnsureTarget()
        {
            if (!IsHandleCreated || closingHandle || swap != null) return;
            if (!GlassGpu.Available)
            {
                RenderProblem = GlassGpu.Problem;
                return;
            }
            try
            {
                bufferSize = ClientSize;
                swap = GlassGpu.CreateWindowTarget(Handle, bufferSize.Width, bufferSize.Height);
                generation = GlassGpu.Generation;
                RenderProblem = null;
                clock.Bind(Handle, swap.WaitHandle, display, false);
            }
            catch (GlassGpuException error)
            {
                HandleGpuError(error);
            }
        }

        private void ReleaseTarget()
        {
            clock.Unbind();
            if (swap == null) return;
            swap.Dispose();
            swap = null;
        }

        private void OnGpuResetting()
        {
            ReleaseTarget();
            if (IsHandleCreated && !closingHandle)
                GlassWindowNative.PostMessage(Handle, RecoverMessage, IntPtr.Zero, IntPtr.Zero);
        }

        private void HandleGpuError(GlassGpuException error)
        {
            ReleaseTarget();
            RenderProblem = error.Message;
            if (!GlassGpu.Lost(error.Code) || recoveredSinceFrame) return;
            recoveredSinceFrame = true;
            GlassGpu.Rebuild();
        }

        private void UpdateActivity()
        {
            clock.Enable(CanDraw && swap != null);
        }

        public void Redraw()
        {
            if (!CanDraw) return;
            if (!layingOut && scene.Size != sceneSize) UpdateLayout(0);
            else clock.Wake();
        }

        public PointF ToScene(Point client)
        {
            return new PointF(client.X / scale, client.Y / scale);
        }

        protected virtual int HitTest(PointF point) { return 1; }

        private void DrawFrame(int token)
        {
            bool presented = false;
            bool moving = false;
            int pace = 0;
            double cpu = 0;
            try
            {
                if (!clock.BeginFrame(token) || !CanDraw || swap == null || generation != GlassGpu.Generation) return;
                if (scene.Size != sceneSize)
                {
                    UpdateLayout(0);
                    if (!clock.BeginFrame(token) || swap == null) return;
                }
                double now = GlassClock.Now;
                swap.Draw(scene, now, scale);
                cpu = GlassClock.Now - now;
                presented = true;
                recoveredSinceFrame = false;
                moving = scene.Moving(now);
                IGlassPaced paced = scene as IGlassPaced;
                if (moving && paced != null) pace = paced.Pace(now);
            }
            catch (GlassGpuException error)
            {
                HandleGpuError(error);
            }
            finally
            {
                clock.FinishFrame(token, presented, moving, cpu, pace);
            }
        }

        protected override void WndProc(ref Message message)
        {
            switch (message.Msg)
            {
                case FrameMessage:
                    DrawFrame(message.WParam.ToInt32());
                    return;
                case RecoverMessage:
                    EnsureTarget();
                    UpdateActivity();
                    return;
                case PaintMessage:
                    GlassWindowNative.ValidateRect(message.HWnd, IntPtr.Zero);
                    Redraw();
                    return;
                case EraseBackgroundMessage:
                    message.Result = new IntPtr(1);
                    return;
                case HitTestMessage:
                    long packed = message.LParam.ToInt64();
                    Point screen = new Point(unchecked((short)packed), unchecked((short)(packed >> 16)));
                    message.Result = new IntPtr(HitTest(ToScene(PointToClient(screen))));
                    return;
                case DpiChangedMessage:
                    if (IsHandleCreated && message.LParam != IntPtr.Zero)
                    {
                        GlassWindowNative.GlassRect rect = (GlassWindowNative.GlassRect)Marshal.PtrToStructure(
                            message.LParam, typeof(GlassWindowNative.GlassRect));
                        layingOut = true;
                        try { Location = new Point(rect.Left, rect.Top); }
                        finally { layingOut = false; }
                        UpdateLayout(message.WParam.ToInt32() & 0xffff);
                    }
                    return;
                case DisplayChangedMessage:
                case SettingChangedMessage:
                    base.WndProc(ref message);
                    UpdateLayout(0, message.Msg == DisplayChangedMessage);
                    return;
                default:
                    base.WndProc(ref message);
                    return;
            }
        }

        public void Shape(params GlassPath[] parts)
        {
            shape = parts == null || parts.Length == 0 ? null : (GlassPath[])parts.Clone();
            ApplyShape();
        }

        private void ApplyShape()
        {
            if (!IsHandleCreated || closingHandle) return;
            GlassWindowNative.SetShape(Handle, shape, scale);
        }

        public void Backdrop(GlassPath shape, Color tint)
        {
            RemoveBackdrop();
            backdropShape = shape;
            backdropTint = tint;
            SyncBackdrop(true);
        }

        public void Retint(Color tint)
        {
            if (backdropShape == null || tint.ToArgb() == backdropTint.ToArgb()) return;
            Backdrop(backdropShape, tint);
        }

        private void SyncBackdrop(bool reshape)
        {
            if (!IsHandleCreated || closingHandle || backdropShape == null) return;
            GlassPath local;
            Rectangle area = BackdropArea(out local);
            if (!CanDraw)
            {
                if (backdrop != null && !backdrop.Move(area, false)) RemoveBackdrop();
                return;
            }
            if (backdrop == null)
                backdrop = GlassBackdrop.TryCreate(Handle, area, local, backdropTint, scale);
            else if ((reshape && !backdrop.SetShape(local, scale)) || !backdrop.Move(area, true))
                RemoveBackdrop();
        }

        internal Rectangle BackdropArea(out GlassPath local)
        {
            local = backdropShape;
            if (backdropShape == null) return Bounds;
            RectangleF box = backdropShape.Bounds();
            if (!(box.Width > 0) || !(box.Height > 0)) return Bounds;
            int left = (int)Math.Floor(box.Left * scale), top = (int)Math.Floor(box.Top * scale);
            int right = (int)Math.Ceiling(box.Right * scale), bottom = (int)Math.Ceiling(box.Bottom * scale);
            Rectangle window = Bounds;
            Rectangle area = Rectangle.Intersect(new Rectangle(window.X + left, window.Y + top, right - left, bottom - top), window);
            if (area.Width <= 0 || area.Height <= 0) return window;
            local = backdropShape.Placed(1, -(area.X - window.X) / scale, -(area.Y - window.Y) / scale);
            return area;
        }

        private void RemoveBackdrop()
        {
            if (backdrop == null) return;
            backdrop.Dispose();
            backdrop = null;
        }
    }

    internal sealed class GlassBackdrop : NativeWindow, IDisposable
    {
        private readonly IntPtr owner;
        private IntPtr previousOwner;
        private bool attached;

        private GlassBackdrop(IntPtr owner) { this.owner = owner; }

        internal static GlassBackdrop TryCreate(IntPtr owner, Rectangle bounds, GlassPath path, Color tint, float scale)
        {
            GlassBackdrop result = new GlassBackdrop(owner);
            bool success = false;
            try
            {
                CreateParams parameters = new CreateParams();
                parameters.Style = unchecked((int)0x88000000);
                parameters.ExStyle = 0x080000a0;
                parameters.X = bounds.X;
                parameters.Y = bounds.Y;
                parameters.Width = bounds.Width;
                parameters.Height = bounds.Height;
                result.CreateHandle(parameters);
                if (!result.SetShape(path, scale) || !GlassWindowNative.Acrylic(result.Handle, tint)) return null;
                IntPtr previous;
                if (!GlassWindowNative.SetOwner(owner, result.Handle, out previous)) return null;
                result.previousOwner = previous;
                result.attached = true;
                if (previous != IntPtr.Zero)
                {
                    IntPtr ignored;
                    if (!GlassWindowNative.SetOwner(result.Handle, previous, out ignored)) return null;
                }
                if (!result.Move(bounds, true)) return null;
                success = true;
                return result;
            }
            catch (System.ComponentModel.Win32Exception) { return null; }
            catch (EntryPointNotFoundException) { return null; }
            finally
            {
                if (!success) result.Dispose();
            }
        }

        internal bool SetShape(GlassPath path, float scale)
        {
            return GlassWindowNative.SetShape(Handle, new[] { path }, scale);
        }

        internal bool Move(Rectangle bounds, bool visible)
        {
            uint flags = (uint)(0x0210 | (visible ? 0x0040 : 0x0084));
            return GlassWindowNative.SetWindowPos(Handle, owner, bounds.X, bounds.Y, bounds.Width, bounds.Height, flags);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0084) { message.Result = new IntPtr(-1); return; }
            if (message.Msg == 0x0021) { message.Result = new IntPtr(3); return; }
            base.WndProc(ref message);
        }

        public void Dispose()
        {
            if (Handle == IntPtr.Zero) return;
            if (attached && GlassWindowNative.IsWindow(owner))
            {
                IntPtr ignored;
                IntPtr restore = GlassWindowNative.IsWindow(previousOwner) ? previousOwner : IntPtr.Zero;
                GlassWindowNative.SetOwner(owner, restore, out ignored);
            }
            attached = false;
            DestroyHandle();
        }
    }

    internal static class GlassWindowNative
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct GlassRect
        {
            internal int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct GlassMonitor
        {
            internal int Size;
            internal GlassRect Bounds, Work;
            internal uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            internal string DeviceName;
        }

        [StructLayout(LayoutKind.Explicit, Size = 220)]
        private struct GlassDisplayMode
        {
            [FieldOffset(68)] internal ushort Size;
            [FieldOffset(184)] internal uint Frequency;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GlassAdapter
        {
            internal IntPtr Dc;
            internal uint Adapter, LuidLow;
            internal int LuidHigh;
            internal uint Source;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct GlassVBlank
        {
            internal uint Adapter, Device, Source;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GlassAccent
        {
            internal int State, Flags;
            internal uint Color, Animation;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GlassAttribute
        {
            internal int Attribute;
            internal IntPtr Data;
            internal UIntPtr Size;
        }

        [DllImport("user32.dll")]
        internal static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")]
        internal static extern uint WaitForMultipleObjects(uint count, IntPtr[] handles, bool all, uint timeout);
        [DllImport("user32.dll")]
        internal static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref GlassMonitor info);
        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettings(string display, int mode, ref GlassDisplayMode data);
        [DllImport("user32.dll")]
        internal static extern bool ValidateRect(IntPtr window, IntPtr rect);
        [DllImport("user32.dll")]
        internal static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")]
        internal static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        private static extern IntPtr SetWindowLong64(IntPtr window, int field, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
        private static extern int SetWindowLong32(IntPtr window, int field, int value);
        [DllImport("kernel32.dll")]
        private static extern void SetLastError(uint error);
        [DllImport("user32.dll")]
        private static extern bool SetWindowCompositionAttribute(IntPtr window, ref GlassAttribute attribute);
        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreatePolygonRgn(Point[] points, int count, int fillMode);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreatePolyPolygonRgn(Point[] points, int[] counts, int polygons, int fillMode);
        [DllImport("gdi32.dll")]
        private static extern int CombineRgn(IntPtr result, IntPtr left, IntPtr right, int mode);
        [DllImport("gdi32.dll")]
        private static extern int OffsetRgn(IntPtr region, int x, int y);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateDC(string driver, string device, string output, IntPtr data);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")]
        private static extern int D3DKMTOpenAdapterFromHdc(ref GlassAdapter adapter);
        [DllImport("gdi32.dll")]
        private static extern int D3DKMTCloseAdapter(ref uint adapter);
        [DllImport("gdi32.dll")]
        internal static extern int D3DKMTWaitForVerticalBlankEvent(ref GlassVBlank wait);
        [DllImport("dwmapi.dll")]
        internal static extern int DwmFlush();

        internal static int WindowDpi(IntPtr window)
        {
            try
            {
                uint dpi = GetDpiForWindow(window);
                if (dpi != 0) return (int)dpi;
            }
            catch (EntryPointNotFoundException) { }
            return 96;
        }

        internal static GlassMonitor MonitorInfo(IntPtr monitor)
        {
            GlassMonitor result = new GlassMonitor();
            result.Size = Marshal.SizeOf(typeof(GlassMonitor));
            GetMonitorInfo(monitor, ref result);
            return result;
        }

        internal static int RefreshRate(string display)
        {
            GlassDisplayMode mode = new GlassDisplayMode();
            mode.Size = (ushort)Marshal.SizeOf(typeof(GlassDisplayMode));
            return EnumDisplaySettings(display, -1, ref mode) && mode.Frequency > 1 ? (int)mode.Frequency : 0;
        }

        internal static void OpenVBlank(string display, ref GlassVBlank blank)
        {
            if (string.IsNullOrEmpty(display)) return;
            IntPtr dc = CreateDC("DISPLAY", display, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return;
            try
            {
                GlassAdapter adapter = new GlassAdapter();
                adapter.Dc = dc;
                if (D3DKMTOpenAdapterFromHdc(ref adapter) == 0)
                {
                    blank.Adapter = adapter.Adapter;
                    blank.Source = adapter.Source;
                }
            }
            finally
            {
                DeleteDC(dc);
            }
        }

        internal static void CloseVBlank(ref GlassVBlank blank)
        {
            if (blank.Adapter == 0) return;
            D3DKMTCloseAdapter(ref blank.Adapter);
            blank.Adapter = 0;
        }

        internal static bool SetOwner(IntPtr window, IntPtr owner, out IntPtr previous)
        {
            SetLastError(0);
            previous = IntPtr.Size == 8 ? SetWindowLong64(window, -8, owner)
                : new IntPtr(SetWindowLong32(window, -8, owner.ToInt32()));
            return previous != IntPtr.Zero || Marshal.GetLastWin32Error() == 0;
        }

        internal static unsafe bool Acrylic(IntPtr window, Color tint)
        {
            GlassAccent accent = new GlassAccent();
            accent.State = 4;
            accent.Color = (uint)tint.A << 24 | (uint)tint.B << 16 | (uint)tint.G << 8 | tint.R;
            GlassAttribute attribute = new GlassAttribute();
            attribute.Attribute = 19;
            attribute.Data = new IntPtr(&accent);
            attribute.Size = new UIntPtr((uint)sizeof(GlassAccent));
            return SetWindowCompositionAttribute(window, ref attribute);
        }

        internal static bool SetShape(IntPtr window, GlassPath[] paths, float scale)
        {
            if (paths == null) return SetWindowRgn(window, IntPtr.Zero, true) != 0;
            IntPtr combined = CreateRectRgn(0, 0, 0, 0);
            if (combined == IntPtr.Zero) return false;
            try
            {
                foreach (GlassPath part in paths)
                {
                    if (part == null) continue;
                    IntPtr region = Polygon(part, scale);
                    if (region == IntPtr.Zero) return false;
                    try
                    {
                        int lastX = 0, lastY = 0;
                        for (int y = -1; y <= 1; y++)
                        {
                            for (int x = -1; x <= 1; x++)
                            {
                                if (OffsetRgn(region, x - lastX, y - lastY) == 0 ||
                                    CombineRgn(combined, combined, region, 2) == 0) return false;
                                lastX = x;
                                lastY = y;
                            }
                        }
                    }
                    finally
                    {
                        DeleteObject(region);
                    }
                }
                if (SetWindowRgn(window, combined, true) == 0) return false;
                combined = IntPtr.Zero;
                return true;
            }
            finally
            {
                if (combined != IntPtr.Zero) DeleteObject(combined);
            }
        }

        private static IntPtr Polygon(GlassPath path, float scale)
        {
            List<Point> points = new List<Point>();
            List<Point> figure = new List<Point>();
            List<int> counts = new List<int>();
            int at = 0;
            Point start = Point.Empty;
            foreach (GlassOp op in path.Ops)
            {
                if (op == GlassOp.Move || op == GlassOp.Close)
                {
                    AddFigure(points, counts, figure);
                    if (op == GlassOp.Close) continue;
                }
                if (figure.Count == 0 && op != GlassOp.Move) figure.Add(start);
                if (op == GlassOp.Quad) at += 2;
                if (op == GlassOp.Cubic) at += 4;
                if (op == GlassOp.Arc) at += 5;
                Point end = new Point((int)Math.Round(path.Args[at++] * scale), (int)Math.Round(path.Args[at++] * scale));
                if (op == GlassOp.Move) start = end;
                if (figure.Count == 0 || figure[figure.Count - 1] != end) figure.Add(end);
            }
            AddFigure(points, counts, figure);
            int mode = path.EvenOdd ? 1 : 2;
            if (counts.Count == 0) return CreateRectRgn(0, 0, 0, 0);
            if (counts.Count == 1) return CreatePolygonRgn(points.ToArray(), points.Count, mode);
            return CreatePolyPolygonRgn(points.ToArray(), counts.ToArray(), counts.Count, mode);
        }

        private static void AddFigure(List<Point> points, List<int> counts, List<Point> figure)
        {
            if (figure.Count >= 3)
            {
                points.AddRange(figure);
                counts.Add(figure.Count);
            }
            figure.Clear();
        }
    }

    internal static class GlassShot
    {
        internal static readonly Dictionary<string, Func<IGlassScene>> Scenes = new Dictionary<string, Func<IGlassScene>>(StringComparer.OrdinalIgnoreCase)
        {
            { "card", delegate { return new GlassCard(); } },
            { "capri", delegate { return new GlassCapriSheet(); } },
        };

        private static Func<IGlassScene> Find(string name)
        {
            Func<string, IGlassScene>[] pages = { MainframeGlass.Shot, GlassHome.Shot, GlassCalls.Shot, GlassMods.Shot, GlassSettings.Shot, GlassSheet.Shot, GlassQuick.Shot };
            foreach (Func<string, IGlassScene> page in pages)
            {
                IGlassScene scene = page(name);
                if (scene != null) return delegate { return scene; };
            }
            return null;
        }

        internal static int Run(string[] args)
        {
            try
            {
                if (args.Length < 3 || args.Length > 5) throw new ArgumentException("Use --glass-shot scene file.png [now-ms] [scale].");
                Func<IGlassScene> make;
                if (!Scenes.TryGetValue(args[1], out make)) make = Find(args[1]);
                if (make == null) throw new ArgumentException("No glass scene named '" + args[1] + "'.");
                double now = 0;
                float scale = 1;
                if (args.Length > 3 && (!double.TryParse(args[3], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out now) || double.IsNaN(now) || double.IsInfinity(now)))
                    throw new ArgumentException("Frame time must be a number.");
                if (args.Length > 4 && (!float.TryParse(args[4], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out scale) || !(scale > 0) || float.IsInfinity(scale)))
                    throw new ArgumentException("Scale must be a positive number.");
                IGlassScene scene = make();
                try { GlassGpu.Shot(scene, now, scale, args[2]); }
                finally { IDisposable done = scene as IDisposable; if (done != null) done.Dispose(); }
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error.ToString()); return 1; }
            finally { GlassGpu.Stop(); }
        }
    }

    internal sealed class GlassCard : IGlassScene, IDisposable
    {
        internal static readonly Point Sample = new Point(75, 478);
        internal static readonly Color SampleColor = Color.FromArgb(94, 240, 246);

        private static readonly Color Ink = Color.FromArgb(255, 138, 132);
        private static readonly Color Red = Color.FromArgb(255, 95, 88);
        private static readonly Color Dim = Color.FromArgb(236, 152, 146);
        private static readonly Color Rim = Color.FromArgb(139, 50, 52);
        private static readonly Color Bed = Color.FromArgb(25, 12, 19);
        private static readonly Color Plate = Color.FromArgb(38, 15, 24);
        private static readonly Color Cyan = SampleColor;
        private readonly GlassFont title = new GlassFont(GlassFace.Title, 700, 28, 0.09f, 34, true);
        private readonly GlassFont label = new GlassFont(GlassFace.Rajdhani, 600, 14, 0.14f, 18, true);
        private readonly GlassFont mono = new GlassFont(GlassFace.Mono, 400, 13, 0.025f, 17, false);
        private readonly GlassFont oxanium = new GlassFont(GlassFace.Oxanium, 600, 15, 0.02f, 20, false);
        private readonly GlassFont marks = new GlassFont(GlassFace.Title, 700, 18, 0.1f, 24, false);
        private readonly GlassGradient scanlines = GlassGradient.Stripes(0, Color.FromArgb(5, 255, 255, 255), 1, 3);
        private readonly GlassGradient hatches = GlassGradient.Stripes(135, Color.FromArgb(23, 255, 95, 88), 2, 7);
        private readonly GlassGradient sweep = GlassGradient.Linear(110, new GlassStop(0, Color.FromArgb(125, 41, 47)), new GlassStop(1, Plate));
        private readonly GlassGradient heat = GlassGradient.Ellipse(new GlassStop(0, Color.FromArgb(248, 153, 134)), new GlassStop(0.34f, Color.FromArgb(173, 48, 59)), new GlassStop(1, Color.FromArgb(39, 14, 25)));
        private readonly GlassGradient gauge = GlassGradient.LinearPx(90, new GlassStop(0, Cyan), new GlassStop(118, Color.FromArgb(21, 51, 61)));
        private readonly GlassPath frame = GlassPath.CutBottomRight(new RectangleF(10, 10, 500, 620), 21);
        private readonly GlassPath frameRim = GlassPath.RimBottomRight(new RectangleF(10, 10, 500, 620), 21, 1);
        private readonly GlassPath gradientPanel = GlassPath.CutBottomRight(new RectangleF(272, 131, 212, 76), 15);
        private readonly GlassPath gate = GlassPath.CutBottomRight(new RectangleF(42, 286, 166, 83), 17);
        private readonly GlassPath curve = GlassPath.Svg("M -40 0 C -28 -29 -13 -22 0 -12 Q 28 -29 43 -4 A 22 22 0 0 1 19 19 L 1 12 L -21 20 Z M -7 1 A 7 7 0 1 0 7 1 A 7 7 0 1 0 -7 1 Z", true);
        private readonly GlassPath pulse = GlassPath.Poly(319, 335, 359, 335, 372, 309, 387, 353, 402, 335, 459, 335, 459, 337, 403, 337, 387, 358, 371, 315, 361, 337, 319, 337);
        private readonly GlassImage source;
        private string dimensions;
        private float lastScale;

        public GlassCard()
        {
            Bitmap pixels = new Bitmap(16, 16, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            for (int y = 0; y < pixels.Height; y++)
                for (int x = 0; x < pixels.Width; x++)
                {
                    bool center = x >= 4 && x < 12 && y >= 4 && y < 12;
                    Color color = ((x / 4 + y / 4) & 1) == 0 ? Color.FromArgb(34, 83, 98) : Color.FromArgb(107, 43, 53);
                    pixels.SetPixel(x, y, center ? SampleColor : color);
                }
            source = new GlassImage(pixels);
        }

        public SizeF Size { get { return new SizeF(520, 640); } }

        public bool Moving(double now) { return true; }

        public void Dispose() { source.Dispose(); }

        public void Draw(GlassCanvas g, double now)
        {
            RectangleF frameBox = new RectangleF(10, 10, 500, 620);
            g.Fill(frame, Bed);
            g.Fill(frame, scanlines, frameBox);
            g.Fill(frameRim, Rim);
            g.Text("Graphics diagnostics", title, Ink, 30, 39);
            g.Text("Direct2D  /  Composition", label, Dim, 31, 23);
            g.Text("Capri Mainframe / Rajdhani labels", label, Dim, 31, 73);
            g.Text("Share Tech Mono", mono, Cyan, new RectangleF(310, 73, 174, 17), GlassAlign.Right, 1, false);
            Rule(g, 98);
            DrawPaint(g);
            Rule(g, 253);
            DrawGeometry(g, now);
            Rule(g, 408);
            DrawBitmap(g);
            Rule(g, 539);
            DrawType(g);
            if (dimensions == null || lastScale != g.Scale)
            {
                lastScale = g.Scale;
                dimensions = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0} x {1:0} DIP   /   {2:0.00}x", g.Width, g.Height, g.Scale);
            }
            g.Text(dimensions, mono, Dim, new RectangleF(287, 600, 197, 17), GlassAlign.Right, 1, false);
        }

        private static void Rule(GlassCanvas g, float y)
        {
            float scale = g.Scale;
            float snapped = ((float)Math.Floor(y * scale) + 0.5f) / scale;
            g.Line(30, snapped, 490, snapped, Rim, 1 / scale);
        }

        private void DrawPaint(GlassCanvas g)
        {
            g.Text("Linear / hatch", label, Ink, 34, 107);
            RectangleF swatch = new RectangleF(34, 131, 212, 76);
            g.Fill(swatch, sweep, swatch);
            g.Fill(swatch, hatches, swatch);
            g.Inset(swatch, Red, 2);
            g.Text("Inset rim", mono, Ink, new RectangleF(swatch.Left, swatch.Top + 29, swatch.Width, mono.Line), GlassAlign.Center, 1, false);
            g.Text("Radial / cut corner", label, Ink, 272, 107);
            g.Fill(gradientPanel, heat, new RectangleF(272, 131, 212, 76));
            g.Stroke(gradientPanel, Rim, 1);
            RectangleF strip = new RectangleF(34, 221, 212, 8);
            g.Fill(strip, gauge, strip);
            g.Text("Pixel stops", mono, Dim, 34, 232);
            g.Text("Scanlines repeat every three pixels", mono, Dim, new RectangleF(272, 214, 182, 34), GlassAlign.Left, 2, false);
        }

        private void DrawGeometry(GlassCanvas g, double now)
        {
            g.Text("Nested clips / opacity", label, Ink, 34, 259);
            g.Text("Gaussian glow", label, Ink, 272, 259);
            RectangleF bounds = new RectangleF(34, 280, 212, 95);
            g.Fill(bounds, Plate);
            g.Inset(bounds, Rim, 1);
            g.Fill(gate, Bed);
            g.PushClip(gate);
            g.PushClip(new RectangleF(50, 294, 150, 68));
            g.PushOpacity(0.76f);
            g.Save();
            g.Translate(124, 327);
            g.ScaleAt(1.5f, 1.1f, 0, 0);
            g.RotateAt((float)(now % 3600 / 10.0), 0, 0);
            g.SkewAt(-13, 4, 0, 0);
            g.PushClip(new RectangleF(-47, -30, 94, 62));
            g.Fill(curve, Red);
            g.Stroke(curve, Cyan, 1.5f);
            g.Pop();
            g.Restore();
            g.Pop();
            g.Pop();
            g.Pop();
            g.Stroke(gate, Rim, 1);
            RectangleF scope = new RectangleF(272, 280, 212, 95);
            g.Fill(scope, Plate);
            g.Inset(scope, Rim, 1);
            g.Line(293, 337, 465, 337, Rim, 1);
            g.Blur(pulse, Red, 6);
            g.Fill(pulse, Ink);
            g.Text("Rotate / scale / skew", mono, Dim, 34, 381);
            g.Text("Sigma 6 DIP", mono, Dim, 272, 381);
        }

        private void DrawBitmap(GlassCanvas g)
        {
            g.Text("Bitmap / full source", label, Ink, 34, 416);
            g.Text("Bitmap / crop at 58%", label, Ink, 272, 416);
            RectangleF left = new RectangleF(34, 439, 212, 85);
            RectangleF right = new RectangleF(272, 439, 212, 85);
            g.Fill(left, Plate);
            g.Fill(right, Plate);
            g.Inset(left, Rim, 1);
            g.Inset(right, Rim, 1);
            g.Image(source, new RectangleF(43, 446, 64, 64), 1);
            g.Image(source, new RectangleF(282, 446, 64, 64), new RectangleF(2, 2, 10, 10), 0.58f);
            g.Text("16 x 16 source", mono, Cyan, 117, 458);
            g.Text("Opaque sample", mono, Dim, 117, 478);
            g.Text("10 x 10 crop", mono, Ink, 357, 458);
            g.Text("Composited alpha", mono, Dim, 357, 478);
            g.Image(source, new RectangleF(357, 504, 8, 8), 1);
            g.Text("Downsample", mono, Dim, 371, 499);
        }

        private void DrawType(GlassCanvas g)
        {
            g.Text("Oxanium & layout", label, Ink, 34, 546);
            g.Text("Title fallback", label, Ink, 272, 546);
            RectangleF textBox = new RectangleF(34, 568, 212, 40);
            const string specimen = "Centered text across line boxes, with a trimmed ending here.";
            g.Text(specimen, oxanium, Ink, textBox, GlassAlign.Center, 2, true);
            SizeF measured = g.Measure(specimen, oxanium, textBox.Width, 2);
            float length = Math.Min(textBox.Width, measured.Width);
            float margin = (textBox.Width - length) * 0.5f;
            g.Line(textBox.X + margin, 612, textBox.Right - margin, 612, Cyan, 1);
            g.Text("A$B < > \u00b7 \u03a9 \u2192", marks, Cyan, 272, 568);
        }
    }
}
