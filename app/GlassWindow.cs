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
        double WakeAt(double now);
    }

    internal sealed class GlassClock : IDisposable
    {
        private double dueAt, lastFrame = double.NegativeInfinity;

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
                dueAt = 0;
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
                if (value && !enabled) dueAt = 0;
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

        public void WakeSoon(double gap)
        {
            lock (gate)
            {
                if (disposed || !enabled) return;
                double at = lastFrame + gap;
                if (requested != 0 && dueAt <= at) return;
                dueAt = at;
                Interlocked.Exchange(ref requested, 1);
                pulse.Set();
            }
        }

        internal bool BeginFrame(int token)
        {
            lock (gate) return !disposed && !stopped && enabled && thread != null && token == binding;
        }

        internal void FinishFrame(int token, bool presented, bool moving, double cpuTime, int pace = 0, double wakeAt = double.PositiveInfinity)
        {
            lock (gate)
            {
                if (disposed) return;
                if (presented)
                {
                    lastFrame = Now;
                    RollSecond(lastFrame);
                    frames++;
                    frameCount++;
                    cpuTotal += cpuTime;
                    if (token == binding) ready = false;
                }
                if (moving && enabled)
                {
                    dueAt = pace > 0 ? Math.Min(Now + 1000.0 / pace - 2, wakeAt) : 0;
                    Interlocked.Exchange(ref requested, 1);
                }
                else if (enabled && wakeAt < double.PositiveInfinity)
                {
                    dueAt = requested == 0 ? wakeAt : Math.Min(dueAt, wakeAt);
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
                        if (pace && ready && wait <= 0)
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
            double started = Now;
            int minWait = Math.Max(4, 1000 / Math.Max(30, Math.Min(240, refreshHz > 0 ? refreshHz : 60)));
            if (!opened)
            {
                GlassWindowNative.OpenVBlank(display, ref blank);
                opened = true;
            }
            if (blank.Adapter != 0 && GlassWindowNative.D3DKMTWaitForVerticalBlankEvent(ref blank) == 0)
            {
                double spent = Now - started;
                if (spent < 2.0) pulse.WaitOne(Math.Max(1, minWait - (int)spent));
                return;
            }
            GlassWindowNative.CloseVBlank(ref blank);
            if (GlassWindowNative.DwmFlush() != 0)
            {
                pulse.WaitOne(minWait);
                return;
            }
            double flushSpent = Now - started;
            if (flushSpent < 2.0) pulse.WaitOne(Math.Max(1, minWait - (int)flushSpent));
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
        // Set by --bench, to time how long opening takes.
        internal static Action<string> Trace;
        private static long asked;

        internal static void Asked()
        {
            if (Trace != null) asked = Stopwatch.GetTimestamp();
        }

        internal static void TraceSinceAsked(string what, bool last)
        {
            if (asked == 0 || Trace == null) return;
            Trace("glass: " + what + " after " + ((Stopwatch.GetTimestamp() - asked) * 1000.0 / Stopwatch.Frequency).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms");
            if (last) asked = 0;
        }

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
        private static readonly bool smokeWorker = SmokeRun.Worker;
        internal static bool CoverInSmoke;
        private System.Windows.Forms.Timer coverWatch;
        private bool hidden;
        private double hiddenCheckedAt = double.NegativeInfinity;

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
            GlassGpu.Resetting += OnGpuResetting;
            subscribed = true;
            UpdateLayout(0);
            GlassWindowNative.NoRounding(Handle);
            ApplyShape();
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
            GlassGpu.Showing(this, false);
            ReleaseTarget();
            clock.ForgetFrame();
            RemoveBackdrop();
            StopCoverWatch();
            base.OnHandleDestroyed(e);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { StopCoverWatch(); clock.Dispose(); }
        }

        internal bool Hidden()
        {
            if (!IsHandleCreated || closingHandle || (smokeWorker && !CoverInSmoke)) return false;
            double now = GlassClock.Now;
            if (now - hiddenCheckedAt < 200) return hidden;
            hiddenCheckedAt = now;
            hidden = GlassWindowNative.Cloaked(Handle) || GlassWindowNative.Covered(Handle);
            if (hidden && coverWatch == null)
            {
                coverWatch = new System.Windows.Forms.Timer();
                coverWatch.Interval = 250;
                coverWatch.Tick += delegate { WatchCover(); };
                coverWatch.Start();
            }
            return hidden;
        }

        private void WatchCover()
        {
            hiddenCheckedAt = double.NegativeInfinity;
            if (CanDraw && Hidden()) return;
            StopCoverWatch();
            Redraw();
        }

        private void StopCoverWatch()
        {
            hidden = false;
            if (coverWatch == null) return;
            coverWatch.Dispose();
            coverWatch = null;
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
                Fit = FitsWork && info.Work.Bottom > info.Work.Top && size.Height > 0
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
            if (!CanDraw || swap != null) return;
            if (StartsBehind && !GlassGpu.Ready)
            {
                Waiting();
                GlassGpu.Warm(Warmed);
                return;
            }
            GlassGpu.Start();
            if (!GlassGpu.Available)
            {
                RenderProblem = GlassGpu.Problem;
                NoDevice();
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

        // A window that can show something else meanwhile opens without waiting for the device.
        protected virtual bool StartsBehind { get { return false; } }
        protected virtual void Waiting() { }
        protected virtual void FrameDrawn() { }
        protected virtual void NoDevice() { }

        private void Warmed()
        {
            try { if (IsHandleCreated && !closingHandle) BeginInvoke((Action)UpdateActivity); }
            catch (InvalidOperationException) { }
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
            clock.Enable(false);
            if (CanDraw)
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
            bool can = CanDraw;
            GlassGpu.Showing(this, can);
            if (can && swap == null) EnsureTarget();
            clock.Enable(can && swap != null);
        }

        public void Redraw()
        {
            if (!CanDraw) return;
            if (!layingOut && scene.Size != sceneSize) UpdateLayout(0);
            else clock.Wake();
        }

        public void RedrawSoon(int fps)
        {
            if (!CanDraw) return;
            if (!layingOut && scene.Size != sceneSize) UpdateLayout(0);
            else clock.WakeSoon(1000.0 / Math.Max(1, fps) - 2);
        }

        public PointF ToScene(Point client)
        {
            return new PointF(client.X / scale, client.Y / scale);
        }

        protected virtual bool FitsWork { get { return true; } }

        protected virtual int HitTest(PointF point) { return 1; }

        private void DrawFrame(int token)
        {
            bool presented = false;
            bool moving = false;
            int pace = 0;
            double cpu = 0, wakeAt = double.PositiveInfinity;
            try
            {
                if (!clock.BeginFrame(token) || !CanDraw || swap == null || generation != GlassGpu.Generation || Hidden()) return;
                if (scene.Size != sceneSize)
                {
                    UpdateLayout(0);
                    if (!clock.BeginFrame(token) || swap == null) return;
                }
                double now = GlassClock.Now;
                swap.Draw(scene, now, scale);
                cpu = GlassClock.Now - now;
                presented = true;
                if (this is MainframeGlass) TraceSinceAsked("first frame", true);
                FrameDrawn();
                recoveredSinceFrame = false;
                moving = scene.Moving(now);
                IGlassPaced paced = scene as IGlassPaced;
                if (paced != null)
                {
                    if (moving) pace = paced.Pace(now);
                    wakeAt = paced.WakeAt(now);
                }
            }
            catch (GlassGpuException error)
            {
                HandleGpuError(error);
            }
            finally
            {
                clock.FinishFrame(token, presented, moving, cpu, pace, wakeAt);
                if (presented && (tapWaiting || parkWaiting) && IsHandleCreated) BeginInvoke((Action)TouchFrameDrawn);
            }
        }

        private enum TouchUse { None, Waiting, Panning, Dragging, Passing }

        private readonly TouchGesture touch = new TouchGesture();
        private TouchUse touchUse;
        private bool touchCaught, tapWaiting, parkWaiting;
        private int touchFrames;
        private Point touchDownAt;

        // A window whose scene draws a GlassUi returns it here to take touch: drags scroll its lists, taps click.
        protected virtual GlassUi TouchUi { get { return null; } }

        // Where Windows should keep a touch for itself, as on a resize grip.
        protected virtual bool TouchPassesThrough(PointF scene) { return false; }

        private bool Pointer(ref Message message)
        {
            TouchKind kind = TouchPointer.Kind(message);
            if (kind == TouchKind.None || TouchPointer.NonClient(message.Msg)) return false;
            if (message.Msg == TouchPointer.CaptureChanged)
            {
                if (touchUse != TouchUse.None && touchUse != TouchUse.Passing) Touch(TouchKind.Cancel, touchDownAt, GlassClock.Now);
                return false;
            }
            if (!TouchPointer.IsTouch(message)) return false;
            if (touchUse == TouchUse.Passing)
            {
                if (kind == TouchKind.Up || kind == TouchKind.Cancel) touchUse = TouchUse.None;
                return false;
            }
            if (!TouchPointer.Primary(message)) return touchUse != TouchUse.None;
            return Touch(kind, PointToClient(TouchPointer.Screen(message)), GlassClock.Now);
        }

        private static MouseEventArgs Pointing(MouseButtons button, Point client)
        {
            return new MouseEventArgs(button, button == MouseButtons.None ? 0 : 1, client.X, client.Y, 0);
        }

        // The finger hovers where it lands first, so the press after it hits what was drawn under it.
        internal bool Touch(TouchKind kind, Point client, double ms)
        {
            GlassUi ui = TouchUi;
            if (ui == null) return false;
            float dy;
            switch (kind)
            {
                case TouchKind.Down:
                    if (TouchPassesThrough(ToScene(client))) { touchUse = TouchUse.Passing; return false; }
                    touchCaught = ui.TouchLanded();
                    tapWaiting = parkWaiting = false;
                    touchUse = TouchUse.Waiting;
                    touchDownAt = client;
                    touchFrames = ui.Frames;
                    touch.Down(client, ms, TouchPointer.Slop(DeviceDpi));
                    OnMouseMove(Pointing(MouseButtons.None, client));
                    Redraw();
                    return true;
                case TouchKind.Move:
                    if (touchUse == TouchUse.None) return false;
                    if (touch.Move(client, ms, out dy) && touchUse == TouchUse.Waiting)
                    {
                        if (ui.HotGrabs && !touchCaught) { touchUse = TouchUse.Dragging; OnMouseDown(Pointing(MouseButtons.Left, touchDownAt)); }
                        else touchUse = TouchUse.Panning;
                    }
                    if (touchUse == TouchUse.Dragging) OnMouseMove(Pointing(MouseButtons.Left, client));
                    else if (touchUse == TouchUse.Panning && dy != 0) { ui.TouchPan(dy / scale); Redraw(); }
                    return true;
                case TouchKind.Up:
                case TouchKind.Cancel:
                    if (touchUse == TouchUse.None) return false;
                    TouchUse was = touchUse;
                    touchUse = TouchUse.None;
                    if (kind == TouchKind.Up)
                    {
                        touch.Move(client, ms, out dy);
                        if (was == TouchUse.Panning && dy != 0) ui.TouchPan(dy / scale);
                    }
                    bool moved = touch.Moved;
                    float speed = kind == TouchKind.Up ? touch.Up(client, ms) : 0;
                    touch.Cancel();
                    if (was == TouchUse.Dragging) OnMouseUp(Pointing(MouseButtons.Left, client));
                    else if (was == TouchUse.Panning) ui.TouchLift(speed / scale, ms);
                    else if (kind == TouchKind.Up && !touchCaught && !moved)
                    {
                        if (ui.Frames == touchFrames) { tapWaiting = true; Redraw(); return true; }
                        Tap();
                    }
                    parkWaiting = true;
                    Redraw();
                    return true;
            }
            return false;
        }

        private void Tap()
        {
            OnMouseDown(Pointing(MouseButtons.Left, touchDownAt));
            OnMouseUp(Pointing(MouseButtons.Left, touchDownAt));
        }

        // After the frame that saw the press or the lift, the finger stops counting as a pointer over the window.
        internal void TouchFrameDrawn()
        {
            if (touchUse != TouchUse.None) return;
            if (tapWaiting)
            {
                tapWaiting = false;
                Tap();
                parkWaiting = true;
                Redraw();
                return;
            }
            if (!parkWaiting) return;
            parkWaiting = false;
            OnMouseLeave(EventArgs.Empty);
        }

        protected override void WndProc(ref Message message)
        {
            if (TouchPointer.IsPointer(message.Msg) && TouchUi != null && Pointer(ref message)) return;
            switch (message.Msg)
            {
                case FrameMessage:
                    DrawFrame(message.WParam.ToInt32());
                    return;
                case RecoverMessage:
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
            TryShape(parts);
        }

        // The quick tools use this to fail closed if a passive overlay cannot be clipped.
        internal bool TryShape(params GlassPath[] parts)
        {
            shape = parts == null || parts.Length == 0 ? null : (GlassPath[])parts.Clone();
            return ApplyShape();
        }

        private bool ApplyShape()
        {
            if (!IsHandleCreated || closingHandle) return true;
            return GlassWindowNative.SetShape(Handle, shape, scale);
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
            // Win32 SetWindowCompositionAttribute (Acrylic) ignores GDI SetWindowRgn on Windows 11, painting
            // a rectangular frosted sheet that bleeds grey triangles outside chamfered corners and notches.
            // Only attach the Win32 Acrylic backdrop for axis-aligned rectangles; chamfered glass windows
            // render directly through DirectComposition's per-pixel alpha swap chain instead.
            if (path == null || !GlassWindowNative.IsAxisAlignedRectangle(path)) return null;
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
            return GlassWindowNative.SetShape(Handle, new[] { path }, scale, false);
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
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out GlassRect value, int size);
        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr window, uint command);
        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out GlassRect rect);
        [DllImport("user32.dll")]
        private static extern int GetWindowRgnBox(IntPtr window, out GlassRect rect);
        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);
        private const int CloakedAttribute = 14, FrameBoundsAttribute = 9, ExtendedStyle = -20, SeeThroughStyles = 0x80000 | 0x20;
        private const int VirtualLeft = 76, VirtualTop = 77, VirtualWidth = 78, VirtualHeight = 79;
        private const uint WindowAbove = 3;
        private const int RegionDifference = 4, NoRegion = 0, EmptyRegion = 1;

        internal static bool Cloaked(IntPtr window)
        {
            try
            {
                int value;
                return DwmGetWindowAttribute(window, CloakedAttribute, out value, sizeof(int)) == 0 && value != 0;
            }
            catch (EntryPointNotFoundException) { return false; }
            catch (DllNotFoundException) { return false; }
        }

        // Only plain opaque windows count: layered, click-through and shaped windows may show what is under them.
        internal static bool Covered(IntPtr window)
        {
            GlassRect mine;
            if (!GetWindowRect(window, out mine)) return false;
            int screenLeft = GetSystemMetrics(VirtualLeft), screenTop = GetSystemMetrics(VirtualTop);
            int left = Math.Max(mine.Left, screenLeft), top = Math.Max(mine.Top, screenTop);
            int right = Math.Min(mine.Right, screenLeft + GetSystemMetrics(VirtualWidth)), bottom = Math.Min(mine.Bottom, screenTop + GetSystemMetrics(VirtualHeight));
            if (right <= left || bottom <= top) return false;
            IntPtr open = CreateRectRgn(left, top, right, bottom);
            try
            {
                IntPtr above = window;
                for (int i = 0; i < 4096; i++)
                {
                    above = GetWindow(above, WindowAbove);
                    if (above == IntPtr.Zero) return false;
                    if (!IsWindowVisible(above) || IsIconic(above) || Cloaked(above)) continue;
                    if ((GetWindowLong(above, ExtendedStyle) & SeeThroughStyles) != 0) continue;
                    GlassRect box;
                    if (GetWindowRgnBox(above, out box) != NoRegion) continue;
                    if (!FrameBounds(above, out box) || box.Right <= box.Left || box.Bottom <= box.Top) continue;
                    IntPtr cover = CreateRectRgn(box.Left, box.Top, box.Right, box.Bottom);
                    int rest;
                    try { rest = CombineRgn(open, open, cover, RegionDifference); }
                    finally { DeleteObject(cover); }
                    if (rest == EmptyRegion) return true;
                    if (rest == NoRegion) return false;
                }
                return false;
            }
            finally { DeleteObject(open); }
        }

        private static bool FrameBounds(IntPtr window, out GlassRect box)
        {
            try
            {
                if (DwmGetWindowAttribute(window, FrameBoundsAttribute, out box, Marshal.SizeOf(typeof(GlassRect))) == 0) return true;
            }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
            return GetWindowRect(window, out box);
        }

        internal static void NoRounding(IntPtr window)
        {
            try
            {
                int preference = 1; // DWMWCP_DONOTROUND
                DwmSetWindowAttribute(window, 33, ref preference, sizeof(int));
            }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
        }

        internal static bool IsAxisAlignedRectangle(GlassPath path)
        {
            if (path == null || path.Ops.Count < 4) return false;
            RectangleF box = path.Bounds();
            if (!(box.Width > 0) || !(box.Height > 0)) return false;
            List<PointF> vertices = new List<PointF>();
            int at = 0, figures = 0;
            foreach (GlassOp op in path.Ops)
            {
                if (op == GlassOp.Quad || op == GlassOp.Cubic || op == GlassOp.Arc) return false;
                if (op == GlassOp.Close) continue;
                if (op == GlassOp.Move)
                {
                    if (++figures > 1) return false;
                }
                PointF pt = new PointF(path.Args[at++], path.Args[at++]);
                if (vertices.Count == 0 || Math.Abs(vertices[vertices.Count - 1].X - pt.X) > 0.01f || Math.Abs(vertices[vertices.Count - 1].Y - pt.Y) > 0.01f)
                    vertices.Add(pt);
            }
            if (vertices.Count > 1 && Math.Abs(vertices[0].X - vertices[vertices.Count - 1].X) <= 0.01f && Math.Abs(vertices[0].Y - vertices[vertices.Count - 1].Y) <= 0.01f)
                vertices.RemoveAt(vertices.Count - 1);
            if (vertices.Count != 4) return false;
            int corners = 0;
            for (int i = 0; i < 4; i++)
            {
                PointF a = vertices[i], b = vertices[(i + 1) % 4];
                bool horiz = Math.Abs(a.Y - b.Y) <= 0.01f;
                bool vert = Math.Abs(a.X - b.X) <= 0.01f;
                if (!horiz && !vert) return false;
                bool left = Math.Abs(a.X - box.Left) <= 0.01f, right = Math.Abs(a.X - box.Right) <= 0.01f;
                bool top = Math.Abs(a.Y - box.Top) <= 0.01f, bottom = Math.Abs(a.Y - box.Bottom) <= 0.01f;
                if (!((left || right) && (top || bottom))) return false;
                corners |= 1 << ((left ? 0 : 1) | (top ? 0 : 2));
            }
            return corners == 0xF;
        }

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

        internal static bool SetShape(IntPtr window, GlassPath[] paths, float scale, bool outset = true)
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
                        if (!outset)
                        {
                            if (CombineRgn(combined, combined, region, 2) == 0) return false;
                            continue;
                        }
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
            Func<string, IGlassScene>[] pages = { MainframeGlass.Shot, GlassHome.Shot, GlassCalls.Shot, GlassMods.Shot, GlassSettings.Shot, GlassSheet.Shot, GlassQuick.Shot, GlassCasino.Shot, GlassPad.Shot, Mainframe.FirstRunView.Shot };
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

        internal static string[] TextScenes()
        {
            List<string> names = new List<string> { "frame", "home", "home-sort", "points-max", "points-treats", "points-daily", "points-onetime", "points-rewards", "pad",
                "calls", "calls-live", "mods", "settings", "settings-adv", "settings-setup", "settings-help" };
            foreach (string id in GlassSettings.Samples) names.Add("settings-" + id);
            foreach (string sheet in new[] { "resources", "spend", "remote", "security", "discord", "layers", "helpers", "errors" }) names.Add("sheet-" + sheet);
            names.AddRange(new[] { "quick", "quick-use", "quick-toast", "card", "capri" });
            for (int step = 1; step <= 16; step++) names.Add("setup-" + step);
            return names.ToArray();
        }

        internal static IGlassScene Make(string name)
        {
            Func<IGlassScene> make;
            if (!Scenes.TryGetValue(name, out make)) make = Find(name);
            return make == null ? null : make();
        }

        internal static GlassTextProbe Probe(IGlassScene scene, double settle)
        {
            GlassGpu.Start();
            if (GlassGpu.Type == null) throw new InvalidOperationException("The Glass fonts did not open.");
            GlassTextProbe probe = new GlassTextProbe(GlassGpu.Type, scene.Size);
            scene.Draw(probe, settle);
            return probe;
        }

        internal static int Scan(string[] names, double settle, System.Text.StringBuilder report)
        {
            int problems = 0;
            foreach (string name in names)
            {
                IGlassScene scene = Make(name);
                if (scene == null) { report.AppendLine("== " + name + ": no such scene"); problems++; continue; }
                try
                {
                    GlassTextProbe probe = Probe(scene, settle);
                    List<string> notes;
                    List<string> issues = probe.Issues(out notes);
                    report.AppendLine("== " + name + ": " + probe.Runs.Count + " texts, " + issues.Count + " problems, " + notes.Count + " notes");
                    foreach (string issue in issues) report.AppendLine("  " + issue);
                    foreach (string note in notes) report.AppendLine("  note " + note);
                    problems += issues.Count;
                }
                finally { IDisposable done = scene as IDisposable; if (done != null) done.Dispose(); }
            }
            return problems;
        }

        private static string Plain(string line) { return System.Text.RegularExpressions.Regex.Replace(line, @"\[[^\]]*\]", "[]"); }

        internal static int ScanScrolling(string name, IGlassScene scene, GlassUi ui, System.Text.StringBuilder report)
        {
            GlassGpu.Start();
            if (GlassGpu.Type == null) throw new InvalidOperationException("The Glass fonts did not open.");
            HashSet<string> seen = new HashSet<string>();
            List<string> issues = new List<string>(), notes = new List<string>();
            double at = 3000;
            int texts = 0, steps = 0;
            scene.Draw(new GlassTextProbe(GlassGpu.Type, scene.Size), at);
            for (; steps < 80; steps++)
            {
                bool more = ui.ScrollAllTo(steps * 240);
                scene.Draw(new GlassTextProbe(GlassGpu.Type, scene.Size), at += 50);
                GlassTextProbe probe = new GlassTextProbe(GlassGpu.Type, scene.Size);
                scene.Draw(probe, at += 1000);
                texts += probe.Runs.Count;
                List<string> found;
                foreach (string issue in probe.Issues(out found)) if (seen.Add(Plain(issue))) issues.Add(issue);
                foreach (string note in found) if (seen.Add(Plain(note))) notes.Add(note);
                if (!more) break;
            }
            ui.ScrollAllTo(0);
            report.AppendLine("== " + name + ": " + texts + " texts over " + (steps + 1) + " scroll steps, " + issues.Count + " problems, " + notes.Count + " notes");
            foreach (string issue in issues) report.AppendLine("  " + issue);
            foreach (string note in notes) report.AppendLine("  note " + note);
            return issues.Count;
        }

        internal static int TextRun(string[] args)
        {
            try
            {
                if (args.Length < 3 || args.Length > 4) throw new ArgumentException("Use --glass-text scene|all report.txt [now-ms].");
                double settle = 3000;
                if (args.Length > 3 && (!double.TryParse(args[3], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out settle) || double.IsNaN(settle) || double.IsInfinity(settle)))
                    throw new ArgumentException("Frame time must be a number.");
                string[] names = args[1] == "all" ? TextScenes() : args[1].Split(',');
                System.Text.StringBuilder report = new System.Text.StringBuilder();
                int problems = Scan(names, settle, report);
                report.AppendLine("TOTAL " + problems + " problems");
                System.IO.File.WriteAllText(args[2], report.ToString());
                return problems == 0 ? 0 : 2;
            }
            catch (Exception error) { Console.Error.WriteLine(error.ToString()); return 1; }
            finally { GlassGpu.Stop(); }
        }
    }

    internal sealed class GlassTextProbe : GlassBlankCanvas
    {
        internal sealed class Run
        {
            internal string Text;
            internal RectangleF Box, Ink, Seen;
            internal float Alpha, Spill;
            internal bool Turned, Cut, Trimmed;
        }

        private readonly List<string> tight = new List<string>();

        private readonly GlassType type;
        private readonly float width, height;
        private readonly Stack<GlassMatrix> saved = new Stack<GlassMatrix>();
        private readonly Stack<KeyValuePair<RectangleF, float>> pushed = new Stack<KeyValuePair<RectangleF, float>>();
        private GlassMatrix m = GlassGpu.Identity;
        private RectangleF clip;
        private float alpha = 1;
        internal readonly List<Run> Runs = new List<Run>();

        internal GlassTextProbe(GlassType type, SizeF size)
        {
            this.type = type;
            width = size.Width;
            height = size.Height;
            clip = new RectangleF(0, 0, width, height);
        }

        public override float Width { get { return width; } }
        public override float Height { get { return height; } }
        public override void Save() { saved.Push(m); }
        public override void Restore() { m = saved.Pop(); }

        private void Transform(float a, float b, float c, float d, float x, float y)
        {
            GlassMatrix o = m;
            m = new GlassMatrix(a * o.M11 + b * o.M21, a * o.M12 + b * o.M22, c * o.M11 + d * o.M21, c * o.M12 + d * o.M22,
                x * o.M11 + y * o.M21 + o.DX, x * o.M12 + y * o.M22 + o.DY);
        }

        public override void Translate(float dx, float dy) { Transform(1, 0, 0, 1, dx, dy); }
        public override void ScaleAt(float sx, float sy, float cx, float cy) { Transform(sx, 0, 0, sy, cx * (1 - sx), cy * (1 - sy)); }

        public override void RotateAt(float degrees, float cx, float cy)
        {
            double radians = degrees * Math.PI / 180;
            float s = (float)Math.Sin(radians), c = (float)Math.Cos(radians);
            Transform(c, s, -s, c, cx * (1 - c) + cy * s, cy * (1 - c) - cx * s);
        }

        public override void SkewAt(float degreesX, float degreesY, float cx, float cy)
        {
            float x = (float)Math.Tan(degreesX * Math.PI / 180), y = (float)Math.Tan(degreesY * Math.PI / 180);
            Transform(1, y, x, 1, -cy * x, -cx * y);
        }

        private RectangleF Map(RectangleF r)
        {
            float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
            foreach (PointF p in new[] { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Left, r.Bottom), new PointF(r.Right, r.Bottom) })
            {
                float x = p.X * m.M11 + p.Y * m.M21 + m.DX, y = p.X * m.M12 + p.Y * m.M22 + m.DY;
                left = Math.Min(left, x); right = Math.Max(right, x);
                top = Math.Min(top, y); bottom = Math.Max(bottom, y);
            }
            return RectangleF.FromLTRB(left, top, right, bottom);
        }

        private void Push() { pushed.Push(new KeyValuePair<RectangleF, float>(clip, alpha)); }
        public override void PushClip(RectangleF r) { Push(); clip = RectangleF.Intersect(clip, Map(r)); }
        public override void PushClip(GlassPath shape) { PushClip(shape.Bounds()); }
        public override void PushOpacity(float a) { Push(); alpha *= Math.Max(0, Math.Min(1, a)); }

        public override void Pop()
        {
            KeyValuePair<RectangleF, float> top = pushed.Pop();
            clip = top.Key;
            alpha = top.Value;
        }

        public override SizeF Measure(string text, GlassFont font, float w, int lines) { return type.Measure(text, font, w, lines); }

        public override void Text(string text, GlassFont font, Color c, RectangleF box, GlassAlign align, int lines, bool ellipsis)
        {
            if (string.IsNullOrEmpty(text) || c.A == 0 || box.Width <= 0) return;
            bool boxed = lines != 1 || ellipsis;
            SizeF natural = type.Measure(text, font, 100000, 1);
            SizeF laid = lines == 1 ? natural : type.Measure(text, font, box.Width, lines);
            float trail = Math.Max(0, font.Spacing * font.Size);
            float w = Math.Max(0, (boxed ? Math.Min(laid.Width, box.Width) : laid.Width) - trail);
            float h = lines == 1 ? font.Line : Math.Max(font.Line, laid.Height);
            float x = align == GlassAlign.Left ? box.X : align == GlassAlign.Right ? box.Right - trail - w : box.X + (box.Width - trail - w) / 2;
            float band = Math.Max(0, font.Line / 2 - font.Size * .4f);
            Run run = new Run { Text = text, Box = box, Alpha = alpha * c.A / 255f, Turned = Math.Abs(m.M12) > .001f || Math.Abs(m.M21) > .001f };
            run.Ink = Map(new RectangleF(x, box.Y + band, w, Math.Max(1, h - 2 * band)));
            run.Seen = RectangleF.Intersect(run.Ink, clip);
            if (boxed) run.Seen = RectangleF.Intersect(run.Seen, Map(new RectangleF(box.X, box.Y, box.Width, lines == 0 ? 100000 : lines * font.Line)));
            run.Trimmed = ellipsis && (lines == 1 ? natural.Width - trail > box.Width + .5f : type.Measure(text, font, box.Width, 0).Height > laid.Height + .5f);
            run.Spill = boxed || box.Width >= 50000 ? 0 : Math.Max(0, natural.Width - trail - box.Width);
            run.Cut = run.Seen.Width > 0 && run.Seen.Height > 0 && run.Seen.Width < run.Ink.Width - 1.5f;
            Runs.Add(run);
        }

        internal void Fit(string text, RectangleF button, float label)
        {
            float pad = (button.Width - label) / 2;
            if (pad < 5) tight.Add("tight " + Quote(text) + " leaves " + pad.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " each side in its button " + Box(Map(button)));
        }

        private static string Box(RectangleF r)
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "[{0:0.#},{1:0.#} {2:0.#}x{3:0.#}]", r.X, r.Y, r.Width, r.Height);
        }

        private static string Quote(string text) { return "\"" + text.Replace("\n", " ") + "\""; }

        internal List<string> Issues(out List<string> notes)
        {
            List<string> issues = new List<string>();
            notes = new List<string>();
            List<Run> shown = Runs.FindAll(delegate(Run r) { return r.Alpha >= .35f && !r.Turned && r.Seen.Width > 1 && r.Seen.Height > 1; });
            for (int i = 0; i < shown.Count; i++)
                for (int j = i + 1; j < shown.Count; j++)
                {
                    RectangleF a = shown[i].Seen, b = shown[j].Seen, both = RectangleF.Intersect(a, b);
                    if (both.Width <= 2 || both.Height <= 1.5f) continue;
                    if (shown[i].Text == shown[j].Text && both.Width * both.Height > .6f * Math.Min(a.Width * a.Height, b.Width * b.Height)) continue;
                    issues.Add("overlap " + Quote(shown[i].Text) + " " + Box(a) + " and " + Quote(shown[j].Text) + " " + Box(b));
                }
            issues.AddRange(tight);
            foreach (Run r in shown)
            {
                if (r.Cut) issues.Add("cut " + Quote(r.Text) + " " + Box(r.Ink) + " shows only " + Box(r.Seen));
                if (r.Spill > 1) notes.Add("spill " + Quote(r.Text) + " is " + r.Spill.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " wider than its box " + Box(r.Box));
                if (r.Trimmed) notes.Add("trimmed " + Quote(r.Text) + " ends in ... in " + Box(r.Box));
            }
            return issues;
        }
    }

    internal sealed class GlassCard : IGlassScene, IDisposable
    {
        internal static readonly Point Sample = new Point(75, 478);
        internal static readonly Color SampleColor = Color.FromArgb(94, 240, 246);

        private static readonly Color Ink = Color.FromArgb(255, 138, 132);
        private static readonly Color Red = Color.FromArgb(255, 95, 88);
        private static readonly Color Dim = Color.FromArgb(201, 116, 111);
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
