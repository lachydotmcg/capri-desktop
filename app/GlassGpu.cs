using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class GlassGpuException : Exception
    {
        internal readonly int Code;

        internal GlassGpuException(int hr, string operation)
            : base(operation + " failed (0x" + hr.ToString("X8", CultureInfo.InvariantCulture) + ").")
        {
            Code = HResult = hr;
        }
    }

    internal static class GlassGpu
    {
        internal const int Bgra = 87;
        internal const int Target = 1, CannotDraw = 2, CpuRead = 4;
        internal static readonly GlassMatrix Identity = new GlassMatrix(1, 0, 0, 1, 0, 0);
        internal static bool Available { get; private set; }
        internal static string Problem { get; private set; }
        internal static int Generation { get; private set; }
        internal static event Action Resetting;
        internal static IDXGIDevice Dxgi;
        internal static IDXGIFactory2 SwapFactory;
        internal static IDCompositionDevice Composition;
        internal static ID2D1Factory1 Factory;
        internal static ID2D1Device Device;
        internal static ID2D1DeviceContext Context;
        internal static GlassType Type;
        private static GlassD2D canvas;
        private static int thread;
        private static bool started;
        internal static bool Started { get { return started; } }
        // A device that could not start stays that way, so the old Mainframe is used without trying again.
        internal static bool Failed { get { return started && !Available; } }

        // The Direct3D device can be made on any thread, and it is most of the wait. Only the bare pointer crosses
        // to the UI thread: a wrapper made on another thread could not be used there.
        private static readonly object warmGate = new object();
        private static readonly List<Action> warmDone = new List<Action>();
        private static readonly ManualResetEvent warmDoneEvent = new ManualResetEvent(true);
        private static IntPtr warmed;
        private static bool warming;
        private static System.Threading.Timer warmSpare;
        private static bool warmBroken;
        internal static int SpareMs = 90000;

        // Start would not have to make the device itself.
        internal static bool Ready
        {
            get
            {
                if (started) return true;
                lock (warmGate) return warmed != IntPtr.Zero || warmBroken;
            }
        }

        // Called from the UI thread. done runs at once, or later on the warming thread.
        internal static void Warm(Action done = null)
        {
            if (started)
            {
                CountDown();
                if (done != null) done();
                return;
            }
            bool ready, begin = false;
            lock (warmGate)
            {
                ready = warmed != IntPtr.Zero || warmBroken;
                if (warmed != IntPtr.Zero) KeepSpare();
                else if (!ready)
                {
                    if (done != null) warmDone.Add(done);
                    begin = !warming;
                    if (begin)
                    {
                        warming = true;
                        warmDoneEvent.Reset();
                    }
                }
            }
            if (begin)
            {
                Thread worker = new Thread(WarmUp);
                worker.IsBackground = true;
                worker.Name = "Capri glass warm";
                worker.Start();
            }
            if (ready && done != null) done();
        }

        private static void WarmUp()
        {
            IntPtr native = IntPtr.Zero;
            Action[] waiting = new Action[0];
            try
            {
                LoadSystem("d2d1.dll");
                LoadSystem("dwrite.dll");
                LoadSystem("dcomp.dll");
                native = CreateNative();
            }
            catch (Exception) { }
            finally
            {
                lock (warmGate)
                {
                    warmed = native;
                    warmBroken = native == IntPtr.Zero;
                    if (native != IntPtr.Zero) KeepSpare();
                    waiting = warmDone.ToArray();
                    warmDone.Clear();
                    warming = false;
                    warmDoneEvent.Set();
                }
            }
            foreach (Action done in waiting) done();
        }

        private static void KeepSpare()
        {
            if (warmSpare == null) warmSpare = new System.Threading.Timer(delegate { DropSpare(); }, null, SpareMs, Timeout.Infinite);
            else warmSpare.Change(SpareMs, Timeout.Infinite);
        }

        private static void DropSpare()
        {
            lock (warmGate)
            {
                if (warmed != IntPtr.Zero) { Marshal.Release(warmed); warmed = IntPtr.Zero; }
                if (warmSpare != null) { warmSpare.Dispose(); warmSpare = null; }
            }
        }

        private static IntPtr TakeWarm()
        {
            bool wait;
            lock (warmGate) wait = warming;
            if (wait) warmDoneEvent.WaitOne();
            lock (warmGate)
            {
                IntPtr native = warmed;
                warmed = IntPtr.Zero;
                warmBroken = false;
                if (warmSpare != null) { warmSpare.Dispose(); warmSpare = null; }
                return native;
            }
        }

        // The windows on screen that draw with the device. With none for a while, it is all let go.
        private static readonly HashSet<object> shown = new HashSet<object>();
        private static System.Windows.Forms.Timer rest;
        internal static int RestMs = 60000;
        internal static event Action Resting;

        internal static void Showing(object window, bool on)
        {
            if (on ? shown.Add(window) : shown.Remove(window)) CountDown();
        }

        private static void CountDown()
        {
            if (rest != null) rest.Stop();
            if (shown.Count != 0 || !started || !Available || Thread.CurrentThread.ManagedThreadId != thread) return;
            if (rest == null)
            {
                rest = new System.Windows.Forms.Timer();
                rest.Tick += delegate { Rested(); };
            }
            rest.Interval = RestMs;
            rest.Start();
        }

        private static void Rested()
        {
            rest.Stop();
            if (shown.Count != 0 || !started || !Available) return;
            Action resting = Resting;
            if (resting != null) resting();
            Stop();
        }

        internal static void Check(int hr, string operation)
        {
            if (hr < 0) throw new GlassGpuException(hr, operation);
        }

        internal static void Release(object value)
        {
            if (value != null) Marshal.ReleaseComObject(value);
        }

        internal static bool Lost(int hr)
        {
            return hr == unchecked((int)0x8899000C) || hr == unchecked((int)0x887A0005) || hr == unchecked((int)0x887A0007);
        }

        internal static void Start()
        {
            int caller = Thread.CurrentThread.ManagedThreadId;
            if (thread != 0 && thread != caller) throw new InvalidOperationException("Glass needs its UI thread.");
            if (started) return;
            thread = caller;
            started = true;
            Generation++;
            Application.ApplicationExit += Exit;
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            IntPtr spare = TakeWarm();
            try
            {
                OpenDevice(spare);
                Guid iid = typeof(ID2D1Factory1).GUID;
                Check(GlassNative.D2D1CreateFactory(0, ref iid, IntPtr.Zero, out Factory), "Create the drawing factory");
                Check(Factory.CreateDevice(Dxgi, out Device), "Create the drawing device");
                Check(Device.CreateDeviceContext(0, out Context), "Create the drawing context");
                Type = new GlassType();
                canvas = new GlassD2D(Context);
            }
            catch (Exception error)
            {
                Problem = error.Message;
                ReleaseDevice();
                if (spare != IntPtr.Zero)
                {
                    started = false;
                    thread = 0;
                    Application.ApplicationExit -= Exit;
                    Start();
                }
                return;
            }
            try
            {
                Guid iid = typeof(IDCompositionDevice).GUID;
                Check(GlassNative.DCompositionCreateDevice(Dxgi, ref iid, out Composition), "Start desktop composition");
                Available = true;
                Problem = null;
            }
            catch (Exception error) { Problem = error.Message; }
            // A spare that sat through a driver reset is no good, so try once more from the start.
            if (!Available && spare != IntPtr.Zero)
            {
                ReleaseDevice();
                started = false;
                thread = 0;
                Application.ApplicationExit -= Exit;
                Start();
                return;
            }
            if (GlassWindow.Trace != null)
                GlassWindow.Trace("glass: device start " + ((System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("0.0", CultureInfo.InvariantCulture) + " ms" + (spare != IntPtr.Zero ? " with a warm device" : " from cold"));
            CountDown();
        }

        // On Windows Server 2025 a WARP device opened before Windows.Data.Pdf can crash
        // inside the system PDF renderer on process detach. Establish the same load
        // order as opening a PDF first. Even the hardware attempt can initialize WARP.
        // Keep a single process-lifetime system module reference, never a device or file.
        // If the optional component is missing the mainframe can still start.
        internal static class GraphicsLifetime
        {
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
            private static extern IntPtr LoadLibraryEx(string name, IntPtr reserved, uint flags);

            static GraphicsLifetime()
            {
                const uint SearchSystem32 = 0x800;
                LoadLibraryEx(System.IO.Path.Combine(Environment.SystemDirectory, "Windows.Data.Pdf.dll"), IntPtr.Zero, SearchSystem32);
            }

            internal static void Prepare() { }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadLibraryEx(string name, IntPtr reserved, uint flags);

        private static void LoadSystem(string name)
        {
            LoadLibraryEx(Path.Combine(Environment.SystemDirectory, name), IntPtr.Zero, 0x800);
        }

        private static IntPtr CreateNative()
        {
            IntPtr native;
            int level;
            GraphicsLifetime.Prepare();
            int hr = GlassNative.D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 32, IntPtr.Zero, 0, 7, out native, out level, IntPtr.Zero);
            if (hr < 0)
            {
                if (native != IntPtr.Zero) { Marshal.Release(native); native = IntPtr.Zero; }
                hr = GlassNative.D3D11CreateDevice(IntPtr.Zero, 5, IntPtr.Zero, 32, IntPtr.Zero, 0, 7, out native, out level, IntPtr.Zero);
            }
            if (hr < 0 && native != IntPtr.Zero) Marshal.Release(native);
            Check(hr, "Start Direct3D");
            return native;
        }

        private static void OpenDevice(IntPtr spare)
        {
            IntPtr native = spare, dxgi = IntPtr.Zero;
            IDXGIAdapter adapter = null;
            try
            {
                if (native == IntPtr.Zero) native = CreateNative();
                Guid iid = typeof(IDXGIDevice).GUID;
                Check(Marshal.QueryInterface(native, ref iid, out dxgi), "Get the DXGI device");
                Dxgi = (IDXGIDevice)Marshal.GetObjectForIUnknown(dxgi);
                Check(Dxgi.GetAdapter(out adapter), "Get the display adapter");
                iid = typeof(IDXGIFactory2).GUID;
                Check(adapter.GetParent(ref iid, out SwapFactory), "Get the swap chain factory");
            }
            finally
            {
                Release(adapter);
                if (dxgi != IntPtr.Zero) Marshal.Release(dxgi);
                if (native != IntPtr.Zero) Marshal.Release(native);
            }
        }

        internal static void Rebuild()
        {
            Stop();
            Start();
        }

        internal static void Shutdown()
        {
            DropSpare();
            if (started) Stop();
        }

        internal static void Stop()
        {
            DropSpare();
            if (!started) return;
            if (Thread.CurrentThread.ManagedThreadId != thread) throw new InvalidOperationException("Glass needs its UI thread.");
            Available = false;
            Application.ApplicationExit -= Exit;
            if (rest != null) rest.Stop();
            try
            {
                Action reset = Resetting;
                if (reset != null) reset();
            }
            finally
            {
                ReleaseDevice();
                started = false;
                thread = 0;
            }
        }

        private static void Exit(object sender, EventArgs e) { Stop(); }

        private static void ReleaseDevice()
        {
            if (canvas != null) { canvas.Dispose(); canvas = null; }
            GlassCache.Clear();
            if (Type != null) { Type.Dispose(); Type = null; }
            Release(Context); Context = null;
            Release(Device); Device = null;
            Release(Factory); Factory = null;
            Release(Composition); Composition = null;
            Release(SwapFactory); SwapFactory = null;
            Release(Dxgi); Dxgi = null;
        }

        internal static GlassSwap CreateWindowTarget(IntPtr hwnd, int width, int height)
        {
            Start();
            if (!Available) throw new InvalidOperationException(Problem);
            return new GlassSwap(hwnd, width, height);
        }

        internal static GlassBitmapProps Properties(float scale, int options)
        {
            GlassBitmapProps p = new GlassBitmapProps();
            p.PixelFormat = new GlassPixelFormat(Bgra, 1);
            p.DpiX = p.DpiY = 96 * scale;
            p.BitmapOptions = options;
            return p;
        }

        internal static ID2D1Bitmap1 Bitmap(ID2D1DeviceContext dc, int w, int h, float scale, int options)
        {
            GlassBitmapProps p = Properties(scale, options);
            ID2D1Bitmap1 bitmap;
            Check(dc.CreateBitmap(new GlassSizeU((uint)w, (uint)h), IntPtr.Zero, 0, ref p, out bitmap), "Create a drawing bitmap");
            return bitmap;
        }

        internal static void Draw(ID2D1Bitmap1 target, IGlassScene scene, double now, float scale)
        {
            canvas.Frame(target, scene, now, scale);
        }

        internal static void Detach(ID2D1Bitmap1 target)
        {
            if (canvas != null) canvas.Detach(target);
        }

        internal static void DropGlows()
        {
            if (canvas != null) canvas.DropGlows();
        }

        internal static void Shot(IGlassScene scene, double now, float scale, string png)
        {
            using (Bitmap pixels = FrameBitmap(scene, now, scale)) pixels.Save(png, ImageFormat.Png);
        }

        internal static Bitmap FrameBitmap(IGlassScene scene, double now, float scale)
        {
            if (!(scale > 0) || float.IsInfinity(scale)) throw new ArgumentOutOfRangeException("scale");
            Start();
            for (int attempt = 0; ; attempt++)
            {
                if (canvas == null) throw new InvalidOperationException(Problem);
                try
                {
                    Bitmap frame = ReadFrame(scene, now, scale);
                    CountDown();
                    return frame;
                }
                catch (GlassGpuException error)
                {
                    if (attempt != 0 || !Lost(error.Code)) throw;
                    Rebuild();
                }
            }
        }

        private static Bitmap ReadFrame(IGlassScene scene, double now, float scale)
        {
            int w = checked((int)Math.Ceiling(scene.Size.Width * (double)scale));
            int h = checked((int)Math.Ceiling(scene.Size.Height * (double)scale));
            if (w <= 0 || h <= 0) throw new ArgumentException("The scene has no area.");
            ID2D1Bitmap1 target = null, read = null;
            Bitmap pixels = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            try
            {
                target = Bitmap(Context, w, h, scale, Target);
                Draw(target, scene, now, scale);
                Detach(target);
                read = Bitmap(Context, w, h, scale, CpuRead | CannotDraw);
                Check(read.CopyFromBitmap(IntPtr.Zero, target, IntPtr.Zero), "Copy the frame");
                GlassMappedRect map;
                Check(read.Map(1, out map), "Read the frame");
                try
                {
                    pixels.SetResolution(96 * scale, 96 * scale);
                    BitmapData data = pixels.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                    try { CopyRows(map.Bits, checked((int)map.Pitch), data.Scan0, data.Stride, w, h); }
                    finally { pixels.UnlockBits(data); }
                }
                finally { Check(read.Unmap(), "Release the frame pixels"); }
                return pixels;
            }
            catch { pixels.Dispose(); throw; }
            finally { Detach(target); Release(read); Release(target); }
        }

        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")]
        private static extern void CopyBytes(IntPtr dest, IntPtr source, UIntPtr length);

        internal static void CopyRows(IntPtr source, int pitch, IntPtr dest, int stride, int w, int h)
        {
            UIntPtr bytes = new UIntPtr(checked((uint)w * 4));
            for (int y = 0; y < h; y++)
            {
                CopyBytes(dest, source, bytes);
                source = IntPtr.Add(source, pitch);
                dest = IntPtr.Add(dest, stride);
            }
        }
    }

    internal sealed class GlassSwap : IDisposable
    {
        private IDXGISwapChain1 chain;
        private IDCompositionTarget target;
        private IDCompositionVisual visual;
        private ID2D1Bitmap1 buffer;
        private uint flags = 64;
        internal IntPtr WaitHandle { get; private set; }

        internal GlassSwap(IntPtr hwnd, int width, int height)
        {
            try
            {
                GlassSwapDesc desc = new GlassSwapDesc();
                desc.Width = (uint)width;
                desc.Height = (uint)height;
                desc.Format = GlassGpu.Bgra;
                desc.SampleDesc.Count = 1;
                desc.BufferUsage = 32;
                desc.BufferCount = 2;
                desc.SwapEffect = 3;
                desc.AlphaMode = 1;
                desc.Flags = flags;
                int hr = GlassGpu.SwapFactory.CreateSwapChainForComposition(GlassGpu.Dxgi, ref desc, IntPtr.Zero, out chain);
                if (hr < 0 && !GlassGpu.Lost(hr))
                {
                    GlassGpu.Release(chain); chain = null;
                    desc.Flags = flags = 0;
                    hr = GlassGpu.SwapFactory.CreateSwapChainForComposition(GlassGpu.Dxgi, ref desc, IntPtr.Zero, out chain);
                }
                GlassGpu.Check(hr, "Create the composition swap chain");
                IDXGISwapChain2 paced = chain as IDXGISwapChain2;
                if (flags != 0 && paced != null)
                {
                    hr = paced.SetMaximumFrameLatency(1);
                    if (GlassGpu.Lost(hr)) GlassGpu.Check(hr, "Set the frame latency");
                    if (hr >= 0) WaitHandle = paced.GetFrameLatencyWaitableObject();
                }
                Bind();
                GlassGpu.Check(GlassGpu.Composition.CreateTargetForHwnd(hwnd, 1, out target), "Create the window target");
                GlassGpu.Check(GlassGpu.Composition.CreateVisual(out visual), "Create the window visual");
                GlassGpu.Check(visual.SetContent(chain), "Attach the swap chain");
                GlassGpu.Check(target.SetRoot(visual), "Attach the window visual");
                GlassGpu.Check(GlassGpu.Composition.Commit(), "Commit the window visual");
            }
            catch { Dispose(); throw; }
        }

        private void Bind()
        {
            IDXGISurface surface = null;
            try
            {
                Guid iid = typeof(IDXGISurface).GUID;
                GlassGpu.Check(chain.GetBuffer(0, ref iid, out surface), "Get the back buffer");
                GlassBitmapProps p = GlassGpu.Properties(1, GlassGpu.Target | GlassGpu.CannotDraw);
                GlassGpu.Check(GlassGpu.Context.CreateBitmapFromDxgiSurface(surface, ref p, out buffer), "Bind the back buffer");
            }
            finally { GlassGpu.Release(surface); }
        }

        internal void Resize(int width, int height)
        {
            GlassGpu.Detach(buffer);
            GlassGpu.Release(buffer); buffer = null;
            GlassGpu.Check(chain.ResizeBuffers(0, (uint)width, (uint)height, 0, flags), "Resize the back buffers");
            Bind();
        }

        internal void Draw(IGlassScene scene, double now, float scale)
        {
            GlassGpu.Draw(buffer, scene, now, scale);
            GlassGpu.Check(chain.Present(1, 0), "Present the frame");
        }

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        public void Dispose()
        {
            if (target != null) target.SetRoot(null);
            if (visual != null) visual.SetContent(null);
            if (target != null && GlassGpu.Composition != null) GlassGpu.Composition.Commit();
            GlassGpu.Release(target); target = null;
            GlassGpu.Release(visual); visual = null;
            GlassGpu.Detach(buffer);
            GlassGpu.Release(buffer); buffer = null;
            if (WaitHandle != IntPtr.Zero) { CloseHandle(WaitHandle); WaitHandle = IntPtr.Zero; }
            GlassGpu.Release(chain); chain = null;
        }
    }

    internal class GlassCache : IDisposable
    {
        private static readonly LinkedList<GlassCache> recent = new LinkedList<GlassCache>();
        private LinkedListNode<GlassCache> place;
        internal readonly int Generation;
        internal object Value;
        internal bool EvenOdd;

        internal GlassCache(object value)
        {
            Value = value;
            Generation = GlassGpu.Generation;
            place = recent.AddFirst(this);
            if (recent.Count > 1024) recent.Last.Value.Dispose();
        }

        internal static GlassCache Get(object slot)
        {
            GlassCache item = slot as GlassCache;
            if (item == null || item.place == null || item.Generation != GlassGpu.Generation) return null;
            if (item.place != recent.First)
            {
                recent.Remove(item.place);
                recent.AddFirst(item.place);
            }
            return item;
        }

        internal static void Clear()
        {
            while (recent.Count > 0) recent.Last.Value.Dispose();
        }

        public virtual void Dispose()
        {
            if (place == null) return;
            recent.Remove(place);
            place = null;
            GlassGpu.Release(Value); Value = null;
        }
    }

    internal sealed class GlassPaint : GlassCache
    {
        internal ID2D1GradientStopCollection Stops;
        internal readonly GlassStop[] Colors;
        internal int RampWidth;
        internal GlassPoint Direction;
        private RectangleF bounds;
        private PointF center;
        private SizeF radius;
        private bool positioned;

        internal GlassPaint(ID2D1Brush brush, GlassGradient g) : base(brush)
        {
            Colors = (GlassStop[])g.Stops.Clone();
            Look = GlassLook.Key;
            double angle = g.Angle * Math.PI / 180;
            Direction = new GlassPoint((float)Math.Sin(angle), -(float)Math.Cos(angle));
        }

        internal readonly int Look;

        internal bool Matches(GlassGradient g)
        {
            if (Look != GlassLook.Key) return false;
            for (int i = 0; i < Colors.Length; i++)
                if (Colors[i].At != g.Stops[i].At || Colors[i].Color != g.Stops[i].Color) return false;
            return true;
        }

        internal bool Positioned(GlassGradient g, RectangleF box)
        {
            bool same = positioned && bounds == box && center.X.Equals(g.At.X) && center.Y.Equals(g.At.Y) && radius == g.Radius;
            bounds = box;
            center = g.At;
            radius = g.Radius;
            positioned = true;
            return same;
        }

        public override void Dispose()
        {
            base.Dispose();
            GlassGpu.Release(Stops); Stops = null;
        }
    }

    internal sealed class GlassD2D : GlassCanvas, IDisposable
    {
        private readonly ID2D1DeviceContext dc;
        private readonly Stack<GlassMatrix> transforms = new Stack<GlassMatrix>();
        private readonly Stack<bool> clips = new Stack<bool>();
        private readonly LinkedList<GlassGlow> glows = new LinkedList<GlassGlow>();
        private long glowBytes;
        private ID2D1DeviceContext glowDc;
        private ID2D1Effect glowBlur;
        private ID2D1SolidColorBrush solid;
        private ID2D1StrokeStyle stroke;
        private ID2D1RectangleGeometry unitClip;
        private ID2D1Bitmap1 bound;
        private int solidColor, solidLook;
        private bool colored;
        private GlassMatrix transform;
        private SizeF size;
        private float scale;
        private bool drawing;

        internal GlassD2D(ID2D1DeviceContext context)
        {
            dc = context;
            GlassColor clear = new GlassColor();
            GlassStrokeProps style = new GlassStrokeProps();
            style.MiterLimit = 4;
            try
            {
                GlassGpu.Check(dc.CreateSolidColorBrush(ref clear, IntPtr.Zero, out solid), "Create the solid brush");
                GlassGpu.Check(GlassGpu.Factory.CreateStrokeStyle(ref style, IntPtr.Zero, 0, out stroke), "Create the stroke style");
                GlassRect unit = new GlassRect(0, 0, 1, 1);
                GlassGpu.Check(GlassGpu.Factory.CreateRectangleGeometry(ref unit, out unitClip), "Create the clip rectangle");
            }
            catch { Dispose(); throw; }
        }

        public override float Width { get { return size.Width; } }
        public override float Height { get { return size.Height; } }
        public override float Scale { get { return scale; } }

        internal void Detach(ID2D1Bitmap1 target)
        {
            if (target == null || bound != target) return;
            dc.SetTarget(null);
            bound = null;
        }

        internal void Frame(ID2D1Bitmap1 target, IGlassScene scene, double now, float deviceScale)
        {
            if (drawing) throw new InvalidOperationException("A glass frame is already drawing.");
            size = scene.Size;
            transform = GlassGpu.Identity;
            GlassColor clear = new GlassColor();
            if (bound != target)
            {
                dc.SetTarget(target);
                dc.SetTextAntialiasMode(2);
                dc.SetDpi(96 * deviceScale, 96 * deviceScale);
                bound = target;
            }
            else if (deviceScale != scale) dc.SetDpi(96 * deviceScale, 96 * deviceScale);
            scale = deviceScale;
            dc.SetTransform(ref transform);
            dc.BeginDraw();
            drawing = true;
            int hr;
            try
            {
                dc.Clear(ref clear);
                scene.Draw(this, now);
            }
            finally
            {
                while (clips.Count != 0) Pop();
                transforms.Clear();
                ulong tag1, tag2;
                hr = dc.EndDraw(out tag1, out tag2);
                if (hr < 0) Detach(target);
                drawing = false;
            }
            GlassGpu.Check(hr, "Finish drawing the frame");
        }

        public override void Save() { transforms.Push(transform); }

        public override void Restore()
        {
            transform = transforms.Pop();
            dc.SetTransform(ref transform);
        }

        private void Transform(float a, float b, float c, float d, float x, float y)
        {
            GlassMatrix m = transform;
            transform = new GlassMatrix(a * m.M11 + b * m.M21, a * m.M12 + b * m.M22,
                c * m.M11 + d * m.M21, c * m.M12 + d * m.M22,
                x * m.M11 + y * m.M21 + m.DX, x * m.M12 + y * m.M22 + m.DY);
            dc.SetTransform(ref transform);
        }

        public override void Translate(float dx, float dy) { Transform(1, 0, 0, 1, dx, dy); }

        public override void ScaleAt(float sx, float sy, float cx, float cy)
        {
            Transform(sx, 0, 0, sy, cx * (1 - sx), cy * (1 - sy));
        }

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

        private static GlassRect Rect(RectangleF r) { return new GlassRect(r.Left, r.Top, r.Right, r.Bottom); }

        private static GlassColor Rgba(Color c) { c = GlassLook.Map(c); return new GlassColor(c.R / 255f, c.G / 255f, c.B / 255f, c.A / 255f); }

        private ID2D1Brush Ink(Color color)
        {
            int argb = color.ToArgb();
            if (!colored || argb != solidColor || solidLook != GlassLook.Key)
            {
                GlassColor c = Rgba(color);
                solid.SetColor(ref c);
                colored = true;
                solidColor = argb;
                solidLook = GlassLook.Key;
            }
            return solid;
        }

        public override void PushClip(RectangleF r)
        {
            GlassRect bounds = Rect(r);
            if (transform.M12 == 0 && transform.M21 == 0)
            {
                dc.PushAxisAlignedClip(ref bounds, 0);
                clips.Push(false);
                return;
            }
            Layer(unitClip, new GlassMatrix(Math.Max(0, r.Width), 0, 0, Math.Max(0, r.Height), r.X, r.Y), 1);
        }

        public override void PushClip(GlassPath shape) { Layer(Geometry(shape), GlassGpu.Identity, 1); }
        public override void PushOpacity(float alpha) { Layer(null, GlassGpu.Identity, Math.Max(0, Math.Min(1, alpha))); }

        private void Layer(ID2D1Geometry mask, GlassMatrix maskTransform, float opacity)
        {
            GlassLayerParams p = new GlassLayerParams();
            p.ContentBounds = new GlassRect(-float.MaxValue, -float.MaxValue, float.MaxValue, float.MaxValue);
            p.MaskTransform = maskTransform;
            p.Opacity = opacity;
            if (mask != null) p.GeometricMask = Marshal.GetComInterfaceForObject(mask, typeof(ID2D1Geometry));
            try { dc.PushLayer(ref p, IntPtr.Zero); }
            finally { if (p.GeometricMask != IntPtr.Zero) Marshal.Release(p.GeometricMask); }
            clips.Push(true);
        }

        public override void Pop()
        {
            if (clips.Pop()) dc.PopLayer();
            else dc.PopAxisAlignedClip();
        }

        private static GlassPoint Next(List<float> args, ref int index)
        {
            GlassPoint point = new GlassPoint(args[index], args[index + 1]);
            index += 2;
            return point;
        }

        private static ID2D1PathGeometry Geometry(GlassPath shape)
        {
            GlassCache cached = GlassCache.Get(shape.Cache);
            if (cached != null && cached.EvenOdd == shape.EvenOdd) return (ID2D1PathGeometry)cached.Value;
            if (cached != null) cached.Dispose();
            ID2D1PathGeometry path = null;
            ID2D1GeometrySink sink = null;
            try
            {
                GlassGpu.Check(GlassGpu.Factory.CreatePathGeometry(out path), "Create the path");
                GlassGpu.Check(path.Open(out sink), "Open the path");
                sink.SetFillMode(shape.EvenOdd ? 0 : 1);
                int index = 0;
                bool open = false;
                GlassPoint start = new GlassPoint();
                List<float> args = shape.Args;
                foreach (GlassOp op in shape.Ops)
                {
                    if (op == GlassOp.Move)
                    {
                        if (open) sink.EndFigure(0);
                        start = Next(args, ref index);
                        sink.BeginFigure(start, 0);
                        open = true;
                    }
                    else if (op == GlassOp.Close)
                    {
                        if (open) sink.EndFigure(1);
                        open = false;
                    }
                    else
                    {
                        if (!open) { sink.BeginFigure(start, 0); open = true; }
                        switch (op)
                        {
                            case GlassOp.Line:
                                sink.AddLine(Next(args, ref index));
                                break;
                            case GlassOp.Cubic:
                                GlassBezier b = new GlassBezier();
                                b.Point1 = Next(args, ref index);
                                b.Point2 = Next(args, ref index);
                                b.Point3 = Next(args, ref index);
                                sink.AddBezier(ref b);
                                break;
                            case GlassOp.Quad:
                                GlassQuadratic q = new GlassQuadratic();
                                q.Point1 = Next(args, ref index);
                                q.Point2 = Next(args, ref index);
                                sink.AddQuadraticBezier(ref q);
                                break;
                            case GlassOp.Arc:
                                GlassArc arc = new GlassArc();
                                arc.Size = new GlassSizeF(Math.Abs(args[index]), Math.Abs(args[index + 1]));
                                arc.RotationAngle = args[index + 2];
                                arc.ArcSize = args[index + 3] != 0 ? 1 : 0;
                                arc.SweepDirection = args[index + 4] != 0 ? 1 : 0;
                                index += 5;
                                arc.Point = Next(args, ref index);
                                sink.AddArc(ref arc);
                                break;
                        }
                    }
                }
                if (open) sink.EndFigure(0);
                GlassGpu.Check(sink.Close(), "Finish the path");
                shape.Cache = new GlassCache(path) { EvenOdd = shape.EvenOdd };
                ID2D1PathGeometry result = path;
                path = null;
                return result;
            }
            finally { GlassGpu.Release(sink); GlassGpu.Release(path); }
        }

        public override void Fill(RectangleF r, Color c)
        {
            if (r.Width <= 0 || r.Height <= 0 || c.A == 0) return;
            GlassRect bounds = Rect(r);
            dc.FillRectangle(ref bounds, Ink(c));
        }

        public override void Fill(GlassPath shape, Color c)
        {
            if (c.A == 0) return;
            if (shape.IsEllipse)
            {
                GlassEllipse ellipse = new GlassEllipse(shape.EllipseRect);
                dc.FillEllipse(ref ellipse, Ink(c));
                return;
            }
            dc.FillGeometry(Geometry(shape), Ink(c), null);
        }

        public override void Fill(RectangleF r, GlassGradient g, RectangleF box)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            GlassRect bounds = Rect(r);
            dc.FillRectangle(ref bounds, Paint(g, box));
        }

        public override void Fill(GlassPath shape, GlassGradient g, RectangleF box)
        {
            if (shape.IsEllipse)
            {
                GlassEllipse ellipse = new GlassEllipse(shape.EllipseRect);
                dc.FillEllipse(ref ellipse, Paint(g, box));
                return;
            }
            dc.FillGeometry(Geometry(shape), Paint(g, box), null);
        }

        private ID2D1Brush Paint(GlassGradient g, RectangleF box)
        {
            if (g.Stops.Length == 0) return Ink(Color.Transparent);
            GlassStop last = g.Stops[g.Stops.Length - 1];
            if (g.Stops.Length == 1 || (g.Px && last.At <= 0)) return Ink(last.Color);
            if (box.Width <= 0 || box.Height <= 0) return Ink(last.Color);
            GlassPaint cached = GlassCache.Get(g.Cache) as GlassPaint;
            if (cached != null && !cached.Matches(g)) { cached.Dispose(); cached = null; }
            if (cached == null)
            {
                cached = MakePaint(g, g.Px ? last.At : 1);
                g.Cache = cached;
            }
            if (cached.Positioned(g, box)) return (ID2D1Brush)cached.Value;
            float cx = box.X + box.Width * .5f, cy = box.Y + box.Height * .5f;
            if (g.Radial)
            {
                ID2D1RadialGradientBrush brush = (ID2D1RadialGradientBrush)cached.Value;
                if (!float.IsNaN(g.At.X)) cx = box.X + g.At.X;
                if (!float.IsNaN(g.At.Y)) cy = box.Y + g.At.Y;
                float rx = g.Radius.Width, ry = g.Radius.Height;
                if (rx <= 0) rx = Math.Max(Math.Abs(cx - box.Left), Math.Abs(box.Right - cx)) * 1.41421356f;
                if (ry <= 0) ry = Math.Max(Math.Abs(cy - box.Top), Math.Abs(box.Bottom - cy)) * 1.41421356f;
                if (rx == 0 || ry == 0) return Ink(last.Color);
                brush.SetCenter(new GlassPoint(cx, cy));
                brush.SetRadiusX(rx);
                brush.SetRadiusY(ry);
                return brush;
            }
            float dx = cached.Direction.X, dy = cached.Direction.Y;
            float length = Math.Abs(box.Width * dx) + Math.Abs(box.Height * dy);
            float x = cx - dx * length / 2, y = cy - dy * length / 2;
            if (g.Px) length = last.At;
            if (length == 0) return Ink(last.Color);
            if (cached.RampWidth != 0)
            {
                ID2D1BitmapBrush ramp = (ID2D1BitmapBrush)cached.Value;
                float step = length / cached.RampWidth;
                GlassMatrix along = new GlassMatrix(dx * step, dy * step, -dy, dx, x, y);
                ramp.SetTransform(ref along);
                return ramp;
            }
            ID2D1LinearGradientBrush linear = (ID2D1LinearGradientBrush)cached.Value;
            linear.SetStartPoint(new GlassPoint(x, y));
            linear.SetEndPoint(new GlassPoint(x + dx * length, y + dy * length));
            return linear;
        }

        private GlassPaint MakePaint(GlassGradient g, float unit)
        {
            GlassGradientStop[] stops = new GlassGradientStop[g.Stops.Length];
            float previous = -float.MaxValue;
            bool hard = false;
            for (int i = 0; i < stops.Length; i++)
            {
                stops[i].Position = Math.Max(previous, g.Stops[i].At / unit);
                if (i != 0 && stops[i].Position == previous && g.Stops[i].Color.ToArgb() != g.Stops[i - 1].Color.ToArgb()) hard = true;
                previous = stops[i].Position;
                stops[i].Color = Rgba(g.Stops[i].Color);
            }
            int extend = g.Repeat ? 1 : 0;
            const int srgb = 1, unorm8 = 1, premultiplied = 1;
            ID2D1GradientStopCollection1 collection;
            GlassGpu.Check(dc.CreateGradientStopCollection1(stops, (uint)stops.Length, srgb, srgb, unorm8, extend, premultiplied, out collection), "Create the gradient stops");
            try
            {
                int rampWidth = 0;
                ID2D1Brush brush;
                if (g.Radial)
                {
                    GlassRadialProps props = new GlassRadialProps();
                    props.RadiusX = props.RadiusY = 1;
                    ID2D1RadialGradientBrush radial;
                    GlassGpu.Check(dc.CreateRadialGradientBrush(ref props, IntPtr.Zero, collection, out radial), "Create the radial gradient");
                    brush = radial;
                }
                else if (hard)
                {
                    rampWidth = 2048;
                    brush = MakeRamp(collection, extend, rampWidth);
                }
                else
                {
                    GlassLinearProps props = new GlassLinearProps();
                    props.EndPoint.X = 1;
                    ID2D1LinearGradientBrush linear;
                    GlassGpu.Check(dc.CreateLinearGradientBrush(ref props, IntPtr.Zero, collection, out linear), "Create the linear gradient");
                    brush = linear;
                }
                GlassPaint cached = new GlassPaint(brush, g);
                cached.Stops = collection;
                cached.RampWidth = rampWidth;
                collection = null;
                return cached;
            }
            finally { GlassGpu.Release(collection); }
        }

        private ID2D1BitmapBrush MakeRamp(ID2D1GradientStopCollection stops, int extend, int width)
        {
            ID2D1DeviceContext off = null;
            ID2D1Bitmap1 tile = null;
            ID2D1LinearGradientBrush linear = null;
            try
            {
                GlassGpu.Check(GlassGpu.Device.CreateDeviceContext(0, out off), "Create the gradient context");
                tile = GlassGpu.Bitmap(off, width, 1, 1, GlassGpu.Target);
                GlassLinearProps props = new GlassLinearProps();
                props.EndPoint.X = width;
                GlassGpu.Check(off.CreateLinearGradientBrush(ref props, IntPtr.Zero, stops, out linear), "Create the hard gradient");
                GlassColor clear = new GlassColor();
                GlassRect strip = new GlassRect(0, 0, width, 1);
                off.SetTarget(tile);
                off.SetDpi(96, 96);
                off.BeginDraw();
                ulong t1, t2;
                int hr;
                try { off.Clear(ref clear); off.FillRectangle(ref strip, linear); }
                finally { hr = off.EndDraw(out t1, out t2); off.SetTarget(null); }
                GlassGpu.Check(hr, "Draw the hard gradient");
                GlassBitmapBrushProps sample = new GlassBitmapBrushProps();
                sample.ExtendX = extend;
                ID2D1BitmapBrush brush;
                GlassGpu.Check(dc.CreateBitmapBrush(tile, ref sample, IntPtr.Zero, out brush), "Create the gradient brush");
                return brush;
            }
            finally { GlassGpu.Release(linear); GlassGpu.Release(tile); GlassGpu.Release(off); }
        }

        public override void Stroke(GlassPath shape, Color c, float width)
        {
            if (width <= 0 || c.A == 0) return;
            if (shape.IsEllipse)
            {
                GlassEllipse ellipse = new GlassEllipse(shape.EllipseRect);
                dc.DrawEllipse(ref ellipse, Ink(c), width, stroke);
                return;
            }
            dc.DrawGeometry(Geometry(shape), Ink(c), width, stroke);
        }

        public override void Line(float x1, float y1, float x2, float y2, Color c, float width)
        {
            if (width > 0 && c.A != 0) dc.DrawLine(new GlassPoint(x1, y1), new GlassPoint(x2, y2), Ink(c), width, stroke);
        }

        public override void Inset(RectangleF r, Color c, float width)
        {
            if (width <= 0 || c.A == 0) return;
            if (width * 2 >= Math.Min(r.Width, r.Height)) { Fill(r, c); return; }
            r.Inflate(-width / 2, -width / 2);
            GlassRect bounds = Rect(r);
            dc.DrawRectangle(ref bounds, Ink(c), width, stroke);
        }

        private sealed class GlassGlow
        {
            internal GlassOp[] Ops;
            internal float[] Args;
            internal int Color, Look;
            internal bool EvenOdd;
            internal float Sigma, Scale;
            internal ID2D1Bitmap1 Bitmap;
            internal GlassRect Dest, Source;
            internal long Bytes;
        }

        public override void Blur(GlassPath shape, Color c, float sigma)
        {
            if (c.A == 0) return;
            if (sigma <= 0) { Fill(shape, c); return; }
            int rgb = c.ToArgb() & 0x00FFFFFF;
            GlassGlow glow = null;
            for (LinkedListNode<GlassGlow> n = glows.First; n != null; n = n.Next)
            {
                GlassGlow item = n.Value;
                if (item.Color != rgb || item.Look != GlassLook.Key || item.Scale != scale || item.Sigma != sigma ||
                    item.EvenOdd != shape.EvenOdd || !SameShape(item, shape)) continue;
                glow = item;
                glows.Remove(n);
                glows.AddFirst(n);
                break;
            }
            if (glow == null)
            {
                glow = MakeGlow(Geometry(shape), Color.FromArgb(255, c.R, c.G, c.B), sigma);
                if (glow == null) return;
                glow.Ops = shape.Ops.ToArray();
                glow.Args = shape.Args.ToArray();
                glow.EvenOdd = shape.EvenOdd;
                glow.Color = rgb;
                glow.Look = GlassLook.Key;
                glow.Scale = scale;
                glow.Sigma = sigma;
                glows.AddFirst(glow);
                glowBytes += glow.Bytes;
                while (glows.Count > 1 && (glows.Count > 48 || glowBytes > 48L * 1024 * 1024)) DropGlow();
            }
            dc.DrawBitmap(glow.Bitmap, ref glow.Dest, c.A / 255f, 1, ref glow.Source, IntPtr.Zero);
        }

        private static bool SameShape(GlassGlow glow, GlassPath shape)
        {
            if (glow.Ops.Length != shape.Ops.Count || glow.Args.Length != shape.Args.Count) return false;
            for (int i = 0; i < glow.Ops.Length; i++) if (glow.Ops[i] != shape.Ops[i]) return false;
            for (int i = 0; i < glow.Args.Length; i++) if (glow.Args[i] != shape.Args[i]) return false;
            return true;
        }

        internal static long GlowsBuilt;

        internal void DropGlows()
        {
            while (glows.Count != 0) DropGlow();
        }

        private unsafe GlassGlow MakeGlow(ID2D1PathGeometry geometry, Color c, float sigma)
        {
            GlowsBuilt++;
            GlassRect bounds;
            GlassGpu.Check(geometry.GetBounds(IntPtr.Zero, out bounds), "Measure the glow");
            if (bounds.Right <= bounds.Left || bounds.Bottom <= bounds.Top) return null;
            float left = (float)Math.Floor((bounds.Left - 3 * sigma) * scale);
            float top = (float)Math.Floor((bounds.Top - 3 * sigma) * scale);
            int w = checked((int)(Math.Ceiling((bounds.Right + 3 * sigma) * scale) - left));
            int h = checked((int)(Math.Ceiling((bounds.Bottom + 3 * sigma) * scale) - top));
            left /= scale;
            top /= scale;
            ID2D1Bitmap1 input = null, blurred = null;
            ID2D1Image output = null;
            try
            {
                if (glowDc == null) GlassGpu.Check(GlassGpu.Device.CreateDeviceContext(0, out glowDc), "Create the glow context");
                if (glowBlur == null)
                {
                    Guid blur = new Guid("1feb6d69-2fe6-4ac9-8c58-1d7f93e7a6a5");
                    GlassGpu.Check(glowDc.CreateEffect(ref blur, out glowBlur), "Create the Gaussian blur");
                }
                ID2D1DeviceContext off = glowDc;
                input = GlassGpu.Bitmap(off, w, h, scale, GlassGpu.Target);
                blurred = GlassGpu.Bitmap(off, w, h, scale, GlassGpu.Target);
                GlassMatrix place = new GlassMatrix(1, 0, 0, 1, -left, -top);
                GlassColor clear = new GlassColor();
                off.SetDpi(96 * scale, 96 * scale);
                off.SetTarget(input);
                off.SetTransform(ref place);
                off.BeginDraw();
                ulong t1, t2;
                int hr;
                try { off.Clear(ref clear); off.FillGeometry(geometry, Ink(c), null); }
                finally { hr = off.EndDraw(out t1, out t2); off.SetTarget(null); }
                GlassGpu.Check(hr, "Draw the glow mask");
                GlassGpu.Check(glowBlur.SetValue(0, 5, ref sigma, 4), "Set the blur radius");
                glowBlur.SetInput(0, input, 1);
                glowBlur.GetOutput(out output);
                place = GlassGpu.Identity;
                GlassPoint origin = new GlassPoint();
                GlassRect source = new GlassRect(0, 0, w / scale, h / scale);
                off.SetTarget(blurred);
                off.SetTransform(ref place);
                off.BeginDraw();
                try { off.Clear(ref clear); off.DrawImage(output, ref origin, (IntPtr)(&source), 1, 0); }
                finally { hr = off.EndDraw(out t1, out t2); off.SetTarget(null); }
                GlassGpu.Check(hr, "Draw the Gaussian blur");
                GlassGlow result = new GlassGlow();
                result.Bitmap = blurred;
                result.Source = source;
                result.Dest = new GlassRect(left, top, left + source.Right, top + source.Bottom);
                result.Bytes = (long)w * h * 4;
                blurred = null;
                return result;
            }
            finally
            {
                if (glowBlur != null) glowBlur.SetInput(0, null, 1);
                GlassGpu.Release(output);
                GlassGpu.Release(blurred);
                GlassGpu.Release(input);
            }
        }

        private void DropGlow()
        {
            GlassGlow item = glows.Last.Value;
            glows.RemoveLast();
            glowBytes -= item.Bytes;
            GlassGpu.Release(item.Bitmap);
        }

        public override void Image(GlassImage image, RectangleF dest, RectangleF source, float alpha)
        {
            if (alpha <= 0 || dest.Width <= 0 || dest.Height <= 0 || source.Width <= 0 || source.Height <= 0) return;
            GlassCache cached = GlassCache.Get(image.Cache);
            if (cached == null || image.CachedVersion != image.Version)
            {
                if (cached != null) cached.Dispose();
                cached = new GlassCache(Upload(image.Bitmap));
                image.Cache = cached;
                image.CachedVersion = image.Version;
            }
            GlassRect d = Rect(dest), s = Rect(source);
            double sx = scale * Math.Sqrt(transform.M11 * transform.M11 + transform.M12 * transform.M12);
            double sy = scale * Math.Sqrt(transform.M21 * transform.M21 + transform.M22 * transform.M22);
            int mode = dest.Width * sx < source.Width || dest.Height * sy < source.Height ? 5 : 1;
            dc.DrawBitmap((ID2D1Bitmap1)cached.Value, ref d, Math.Min(1, alpha), mode, ref s, IntPtr.Zero);
        }

        private ID2D1Bitmap1 Upload(Bitmap bitmap)
        {
            int w = bitmap.Width, h = bitmap.Height;
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            IntPtr copy = IntPtr.Zero;
            try
            {
                IntPtr source = data.Scan0;
                int pitch = data.Stride;
                if (pitch < 0)
                {
                    pitch = checked(w * 4);
                    copy = Marshal.AllocHGlobal(checked(pitch * h));
                    GlassGpu.CopyRows(source, data.Stride, copy, pitch, w, h);
                    source = copy;
                }
                GlassBitmapProps props = GlassGpu.Properties(1, 0);
                ID2D1Bitmap1 result;
                GlassGpu.Check(dc.CreateBitmap(new GlassSizeU((uint)w, (uint)h), source, (uint)pitch, ref props, out result), "Upload the image");
                return result;
            }
            finally
            {
                if (copy != IntPtr.Zero) Marshal.FreeHGlobal(copy);
                bitmap.UnlockBits(data);
            }
        }

        public override void Text(string text, GlassFont font, Color c, RectangleF box, GlassAlign align, int lines, bool ellipsis)
        {
            if (string.IsNullOrEmpty(text) || c.A == 0 || box.Width <= 0) return;
            IDWriteTextLayout layout = GlassGpu.Type.Get(text, font, box.Width, lines, ellipsis, align);
            dc.DrawTextLayout(new GlassPoint(box.X, box.Y), layout, Ink(c), lines > 1 || ellipsis ? 2 : 0);
        }

        public override SizeF Measure(string text, GlassFont font, float width, int lines)
        {
            return GlassGpu.Type.Measure(text, font, width, lines);
        }

        public void Dispose()
        {
            Detach(bound);
            DropGlows();
            GlassGpu.Release(glowBlur); glowBlur = null;
            GlassGpu.Release(glowDc); glowDc = null;
            GlassGpu.Release(unitClip); unitClip = null;
            GlassGpu.Release(stroke); stroke = null;
            GlassGpu.Release(solid); solid = null;
        }
    }

    [ComImport, Guid("727cad4e-d6af-4c9e-8a08-d695b11caa49"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFontFileLoader
    {
        [PreserveSig] int CreateStreamFromKey(IntPtr fontFileReferenceKey, uint fontFileReferenceKeySize, out IntPtr fontFileStream);
    }

    [ComImport, Guid("739d886a-cef5-47dc-8769-1a8b41bebbb0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFontFile
    {
        [PreserveSig] int GetReferenceKey(out IntPtr fontFileReferenceKey, out uint fontFileReferenceKeySize);
        [PreserveSig] int GetLoader(out IDWriteFontFileLoader fontFileLoader);
        [PreserveSig] int Analyze(out int isSupportedFontType, out int fontFileType, out int fontFaceType, out uint numberOfFaces);
    }

    [ComImport, Guid("5f49804d-7024-4d43-bfa9-d25984f53849"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFontFace
    {
        [PreserveSig] int GetType();
        [PreserveSig] int GetFiles(ref uint numberOfFiles, IntPtr fontFiles);
        [PreserveSig] uint GetIndex();
        [PreserveSig] int GetSimulations();
        [PreserveSig] int IsSymbolFont();
        [PreserveSig] void GetMetrics(out GlassFontMetrics fontFaceMetrics);
        [PreserveSig] ushort GetGlyphCount();
        [PreserveSig] int GetDesignGlyphMetrics(IntPtr glyphIndices, uint glyphCount, IntPtr glyphMetrics, int isSideways);
        [PreserveSig] int GetGlyphIndices(IntPtr codePoints, uint codePointCount, IntPtr glyphIndices);
        [PreserveSig] int TryGetFontTable(uint openTypeTableTag, out IntPtr tableData, out uint tableSize, out IntPtr tableContext, out int exists);
        [PreserveSig] void ReleaseFontTable(IntPtr tableContext);
        [PreserveSig] int GetGlyphRunOutline(float emSize, IntPtr glyphIndices, IntPtr glyphAdvances, IntPtr glyphOffsets, uint glyphCount, int isSideways, int isRightToLeft, IntPtr geometrySink);
        [PreserveSig] int GetRecommendedRenderingMode(float emSize, float pixelsPerDip, int measuringMode, IntPtr renderingParams, IntPtr renderingMode);
        [PreserveSig] int GetGdiCompatibleMetrics(float emSize, float pixelsPerDip, IntPtr transformValue, out GlassFontMetrics fontFaceMetrics);
        [PreserveSig] int GetGdiCompatibleGlyphMetrics(float emSize, float pixelsPerDip, IntPtr transformValue, int useGdiNatural, IntPtr glyphIndices, uint glyphCount, IntPtr glyphMetrics, int isSideways);
    }

    [ComImport, Guid("08256209-099a-4b34-b86d-c22b110e7771"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteLocalizedStrings
    {
        [PreserveSig] uint GetCount();
        [PreserveSig] int FindLocaleName([MarshalAs(UnmanagedType.LPWStr)] string localeName, out uint index, out int exists);
        [PreserveSig] int GetLocaleNameLength(uint index, out uint length);
        [PreserveSig] int GetLocaleName(uint index, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder localeName, uint size);
        [PreserveSig] int GetStringLength(uint index, out uint length);
        [PreserveSig] int GetString(uint index, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder stringBuffer, uint size);
    }

    [ComImport, Guid("a84cee02-3eea-4eee-a827-87c1a02a0fcc"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFontCollection
    {
        [PreserveSig] uint GetFontFamilyCount();
        [PreserveSig] int GetFontFamily(uint index, out IDWriteFontFamily fontFamily);
        [PreserveSig] int FindFamilyName([MarshalAs(UnmanagedType.LPWStr)] string familyName, out uint index, out int exists);
        [PreserveSig] int GetFontFromFontFace(IDWriteFontFace fontFace, out IDWriteFont font);
    }

    [ComImport, Guid("1a0d8438-1d97-4ec1-aef9-a2fb86ed6acb"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFontList
    {
        [PreserveSig] int GetFontCollection(out IDWriteFontCollection fontCollection);
        [PreserveSig] uint GetFontCount();
        [PreserveSig] int GetFont(uint index, out IDWriteFont font);
    }

    [ComImport, Guid("da20d8ef-812a-4c43-9802-62ec4abd7add"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFontFamily
    {
        [PreserveSig] int GetFontCollection(out IDWriteFontCollection fontCollection);
        [PreserveSig] uint GetFontCount();
        [PreserveSig] int GetFont(uint index, out IDWriteFont font);
        [PreserveSig] int GetFamilyNames(out IDWriteLocalizedStrings names);
        [PreserveSig] int GetFirstMatchingFont(int weight, int stretch, int style, out IDWriteFont matchingFont);
        [PreserveSig] int GetMatchingFonts(int weight, int stretch, int style, out IDWriteFontList matchingFonts);
    }

    [ComImport, Guid("acd16696-8c14-4f5d-877e-fe3fc1d32737"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFont
    {
        [PreserveSig] int GetFontFamily(out IDWriteFontFamily fontFamily);
        [PreserveSig] int GetWeight();
        [PreserveSig] int GetStretch();
        [PreserveSig] int GetStyle();
        [PreserveSig] int IsSymbolFont();
        [PreserveSig] int GetFaceNames(out IDWriteLocalizedStrings names);
        [PreserveSig] int GetInformationalStrings(int informationalStringID, out IDWriteLocalizedStrings informationalStrings, out int exists);
        [PreserveSig] int GetSimulations();
        [PreserveSig] void GetMetrics(out GlassFontMetrics fontMetrics);
        [PreserveSig] int HasCharacter(uint unicodeValue, out int exists);
        [PreserveSig] int CreateFontFace(out IDWriteFontFace fontFace);
    }

    [ComImport, Guid("9c906818-31d7-4fd3-a151-7c5e225db55a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteTextFormat
    {
        [PreserveSig] int SetTextAlignment(int textAlignment);
        [PreserveSig] int SetParagraphAlignment(int paragraphAlignment);
        [PreserveSig] int SetWordWrapping(int wordWrapping);
        [PreserveSig] int SetReadingDirection(int readingDirection);
        [PreserveSig] int SetFlowDirection(int flowDirection);
        [PreserveSig] int SetIncrementalTabStop(float incrementalTabStop);
        [PreserveSig] int SetTrimming(ref GlassTextTrimming trimmingOptions, IntPtr trimmingSign);
        [PreserveSig] int SetLineSpacing(int lineSpacingMethod, float lineSpacing, float baseline);
        [PreserveSig] int GetTextAlignment();
        [PreserveSig] int GetParagraphAlignment();
        [PreserveSig] int GetWordWrapping();
        [PreserveSig] int GetReadingDirection();
        [PreserveSig] int GetFlowDirection();
        [PreserveSig] float GetIncrementalTabStop();
        [PreserveSig] int GetTrimming(out GlassTextTrimming trimmingOptions, out IntPtr trimmingSign);
        [PreserveSig] int GetLineSpacing(out int lineSpacingMethod, out float lineSpacing, out float baseline);
        [PreserveSig] int GetFontCollection(out IDWriteFontCollection fontCollection);
        [PreserveSig] uint GetFontFamilyNameLength();
        [PreserveSig] int GetFontFamilyName([MarshalAs(UnmanagedType.LPWStr)] StringBuilder fontFamilyName, uint nameSize);
        [PreserveSig] int GetFontWeight();
        [PreserveSig] int GetFontStyle();
        [PreserveSig] int GetFontStretch();
        [PreserveSig] float GetFontSize();
        [PreserveSig] uint GetLocaleNameLength();
        [PreserveSig] int GetLocaleName([MarshalAs(UnmanagedType.LPWStr)] StringBuilder localeName, uint nameSize);
    }

    [ComImport, Guid("53737037-6d14-410b-9bfe-0b182bb70961"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteTextLayout
    {
        [PreserveSig] int SetTextAlignment(int textAlignment);
        [PreserveSig] int SetParagraphAlignment(int paragraphAlignment);
        [PreserveSig] int SetWordWrapping(int wordWrapping);
        [PreserveSig] int SetReadingDirection(int readingDirection);
        [PreserveSig] int SetFlowDirection(int flowDirection);
        [PreserveSig] int SetIncrementalTabStop(float incrementalTabStop);
        [PreserveSig] int SetTrimming(ref GlassTextTrimming trimmingOptions, IntPtr trimmingSign);
        [PreserveSig] int SetLineSpacing(int lineSpacingMethod, float lineSpacing, float baseline);
        [PreserveSig] int GetTextAlignment();
        [PreserveSig] int GetParagraphAlignment();
        [PreserveSig] int GetWordWrapping();
        [PreserveSig] int GetReadingDirection();
        [PreserveSig] int GetFlowDirection();
        [PreserveSig] float GetIncrementalTabStop();
        [PreserveSig] int GetTrimming(out GlassTextTrimming trimmingOptions, out IntPtr trimmingSign);
        [PreserveSig] int GetLineSpacing(out int lineSpacingMethod, out float lineSpacing, out float baseline);
        [PreserveSig] int GetFontCollection(out IDWriteFontCollection fontCollection);
        [PreserveSig] uint GetFontFamilyNameLength();
        [PreserveSig] int GetFontFamilyName([MarshalAs(UnmanagedType.LPWStr)] StringBuilder fontFamilyName, uint nameSize);
        [PreserveSig] int GetFontWeight();
        [PreserveSig] int GetFontStyle();
        [PreserveSig] int GetFontStretch();
        [PreserveSig] float GetFontSize();
        [PreserveSig] uint GetLocaleNameLength();
        [PreserveSig] int GetLocaleName([MarshalAs(UnmanagedType.LPWStr)] StringBuilder localeName, uint nameSize);
        [PreserveSig] int SetMaxWidth(float maxWidth);
        [PreserveSig] int SetMaxHeight(float maxHeight);
        [PreserveSig] int SetFontCollection(IDWriteFontCollection fontCollection, GlassTextRange textRange);
        [PreserveSig] int SetFontFamilyName([MarshalAs(UnmanagedType.LPWStr)] string fontFamilyName, GlassTextRange textRange);
        [PreserveSig] int SetFontWeight(int fontWeight, GlassTextRange textRange);
        [PreserveSig] int SetFontStyle(int fontStyle, GlassTextRange textRange);
        [PreserveSig] int SetFontStretch(int fontStretch, GlassTextRange textRange);
        [PreserveSig] int SetFontSize(float fontSize, GlassTextRange textRange);
        [PreserveSig] int SetUnderline(int hasUnderline, GlassTextRange textRange);
        [PreserveSig] int SetStrikethrough(int hasStrikethrough, GlassTextRange textRange);
        [PreserveSig] int SetDrawingEffect(IntPtr drawingEffect, GlassTextRange textRange);
        [PreserveSig] int SetInlineObject(IntPtr inlineObject, GlassTextRange textRange);
        [PreserveSig] int SetTypography(IntPtr typography, GlassTextRange textRange);
        [PreserveSig] int SetLocaleName([MarshalAs(UnmanagedType.LPWStr)] string localeName, GlassTextRange textRange);
        [PreserveSig] float GetMaxWidth();
        [PreserveSig] float GetMaxHeight();
        [PreserveSig] int GetFontCollection1(uint currentPosition, out IDWriteFontCollection fontCollection, IntPtr textRange);
        [PreserveSig] int GetFontFamilyNameLength1(uint currentPosition, out uint nameLength, IntPtr textRange);
        [PreserveSig] int GetFontFamilyName1(uint currentPosition, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder fontFamilyName, uint nameSize, IntPtr textRange);
        [PreserveSig] int GetFontWeight1(uint currentPosition, out int fontWeight, IntPtr textRange);
        [PreserveSig] int GetFontStyle1(uint currentPosition, out int fontStyle, IntPtr textRange);
        [PreserveSig] int GetFontStretch1(uint currentPosition, out int fontStretch, IntPtr textRange);
        [PreserveSig] int GetFontSize1(uint currentPosition, out float fontSize, IntPtr textRange);
        [PreserveSig] int GetUnderline(uint currentPosition, out int hasUnderline, IntPtr textRange);
        [PreserveSig] int GetStrikethrough(uint currentPosition, out int hasStrikethrough, IntPtr textRange);
        [PreserveSig] int GetDrawingEffect(uint currentPosition, out IntPtr drawingEffect, IntPtr textRange);
        [PreserveSig] int GetInlineObject(uint currentPosition, out IntPtr inlineObject, IntPtr textRange);
        [PreserveSig] int GetTypography(uint currentPosition, out IntPtr typography, IntPtr textRange);
        [PreserveSig] int GetLocaleNameLength1(uint currentPosition, out uint nameLength, IntPtr textRange);
        [PreserveSig] int GetLocaleName1(uint currentPosition, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder localeName, uint nameSize, IntPtr textRange);
        [PreserveSig] int Draw(IntPtr clientDrawingContext, IntPtr renderer, float originX, float originY);
        [PreserveSig] int GetLineMetrics(IntPtr lineMetrics, uint maxLineCount, out uint actualLineCount);
        [PreserveSig] int GetMetrics(out GlassTextMetrics textMetrics);
        [PreserveSig] int GetOverhangMetrics(IntPtr overhangs);
        [PreserveSig] int GetClusterMetrics(IntPtr clusterMetrics, uint maxClusterCount, out uint actualClusterCount);
        [PreserveSig] int DetermineMinWidth(out float minWidth);
        [PreserveSig] int HitTestPoint(float pointX, float pointY, out int isTrailingHit, out int isInside, IntPtr hitTestMetrics);
        [PreserveSig] int HitTestTextPosition(uint textPosition, int isTrailingHit, out float pointX, out float pointY, IntPtr hitTestMetrics);
        [PreserveSig] int HitTestTextRange(uint textPosition, uint textLength, float originX, float originY, IntPtr hitTestMetrics, uint maxHitTestMetricsCount, out uint actualHitTestMetricsCount);
    }

    [ComImport, Guid("b859ee5a-d838-4b5b-a2e8-1adc7d93db48"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFactory
    {
        [PreserveSig] int GetSystemFontCollection(out IDWriteFontCollection fontCollection, int checkForUpdates);
        [PreserveSig] int CreateCustomFontCollection(IntPtr collectionLoader, IntPtr collectionKey, uint collectionKeySize, out IDWriteFontCollection fontCollection);
        [PreserveSig] int RegisterFontCollectionLoader(IntPtr fontCollectionLoader);
        [PreserveSig] int UnregisterFontCollectionLoader(IntPtr fontCollectionLoader);
        [PreserveSig] int CreateFontFileReference([MarshalAs(UnmanagedType.LPWStr)] string filePath, IntPtr lastWriteTime, out IDWriteFontFile fontFile);
        [PreserveSig] int CreateCustomFontFileReference(IntPtr fontFileReferenceKey, uint fontFileReferenceKeySize, IDWriteFontFileLoader fontFileLoader, out IDWriteFontFile fontFile);
        [PreserveSig] int CreateFontFace(int fontFaceType, uint numberOfFiles, IntPtr fontFiles, uint faceIndex, int fontFaceSimulationFlags, out IDWriteFontFace fontFace);
        [PreserveSig] int CreateRenderingParams(out IntPtr renderingParams);
        [PreserveSig] int CreateMonitorRenderingParams(IntPtr monitor, out IntPtr renderingParams);
        [PreserveSig] int CreateCustomRenderingParams(float gamma, float enhancedContrast, float clearTypeLevel, int pixelGeometry, int renderingMode, out IntPtr renderingParams);
        [PreserveSig] int RegisterFontFileLoader(IDWriteFontFileLoader fontFileLoader);
        [PreserveSig] int UnregisterFontFileLoader(IDWriteFontFileLoader fontFileLoader);
        [PreserveSig] int CreateTextFormat([MarshalAs(UnmanagedType.LPWStr)] string fontFamilyName, IDWriteFontCollection fontCollection, int fontWeight, int fontStyle, int fontStretch, float fontSize, [MarshalAs(UnmanagedType.LPWStr)] string localeName, out IDWriteTextFormat textFormat);
        [PreserveSig] int CreateTypography(out IntPtr typography);
        [PreserveSig] int GetGdiInterop(out IntPtr gdiInterop);
        [PreserveSig] int CreateTextLayout([MarshalAs(UnmanagedType.LPWStr)] string text, uint stringLength, IDWriteTextFormat textFormat, float maxWidth, float maxHeight, out IDWriteTextLayout textLayout);
        [PreserveSig] int CreateGdiCompatibleTextLayout([MarshalAs(UnmanagedType.LPWStr)] string text, uint stringLength, IDWriteTextFormat textFormat, float layoutWidth, float layoutHeight, float pixelsPerDip, IntPtr transformValue, int useGdiNatural, out IDWriteTextLayout textLayout);
        [PreserveSig] int CreateEllipsisTrimmingSign(IDWriteTextFormat textFormat, out IntPtr trimmingSign);
        [PreserveSig] int CreateTextAnalyzer(out IntPtr textAnalyzer);
        [PreserveSig] int CreateNumberSubstitution(int substitutionMethod, [MarshalAs(UnmanagedType.LPWStr)] string localeName, int ignoreUserOverride, out IntPtr numberSubstitution);
        [PreserveSig] int CreateGlyphRunAnalysis(IntPtr glyphRun, float pixelsPerDip, IntPtr transformValue, int renderingMode, int measuringMode, float baselineOriginX, float baselineOriginY, out IntPtr glyphRunAnalysis);
    }

    [ComImport, Guid("30572f99-dac6-41db-a16e-0486307e606a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFactory1
    {
        [PreserveSig] int GetSystemFontCollection(out IDWriteFontCollection fontCollection, int checkForUpdates);
        [PreserveSig] int CreateCustomFontCollection(IntPtr collectionLoader, IntPtr collectionKey, uint collectionKeySize, out IDWriteFontCollection fontCollection);
        [PreserveSig] int RegisterFontCollectionLoader(IntPtr fontCollectionLoader);
        [PreserveSig] int UnregisterFontCollectionLoader(IntPtr fontCollectionLoader);
        [PreserveSig] int CreateFontFileReference([MarshalAs(UnmanagedType.LPWStr)] string filePath, IntPtr lastWriteTime, out IDWriteFontFile fontFile);
        [PreserveSig] int CreateCustomFontFileReference(IntPtr fontFileReferenceKey, uint fontFileReferenceKeySize, IDWriteFontFileLoader fontFileLoader, out IDWriteFontFile fontFile);
        [PreserveSig] int CreateFontFace(int fontFaceType, uint numberOfFiles, IntPtr fontFiles, uint faceIndex, int fontFaceSimulationFlags, out IDWriteFontFace fontFace);
        [PreserveSig] int CreateRenderingParams(out IntPtr renderingParams);
        [PreserveSig] int CreateMonitorRenderingParams(IntPtr monitor, out IntPtr renderingParams);
        [PreserveSig] int CreateCustomRenderingParams(float gamma, float enhancedContrast, float clearTypeLevel, int pixelGeometry, int renderingMode, out IntPtr renderingParams);
        [PreserveSig] int RegisterFontFileLoader(IDWriteFontFileLoader fontFileLoader);
        [PreserveSig] int UnregisterFontFileLoader(IDWriteFontFileLoader fontFileLoader);
        [PreserveSig] int CreateTextFormat([MarshalAs(UnmanagedType.LPWStr)] string fontFamilyName, IDWriteFontCollection fontCollection, int fontWeight, int fontStyle, int fontStretch, float fontSize, [MarshalAs(UnmanagedType.LPWStr)] string localeName, out IDWriteTextFormat textFormat);
        [PreserveSig] int CreateTypography(out IntPtr typography);
        [PreserveSig] int GetGdiInterop(out IntPtr gdiInterop);
        [PreserveSig] int CreateTextLayout([MarshalAs(UnmanagedType.LPWStr)] string text, uint stringLength, IDWriteTextFormat textFormat, float maxWidth, float maxHeight, out IDWriteTextLayout textLayout);
        [PreserveSig] int CreateGdiCompatibleTextLayout([MarshalAs(UnmanagedType.LPWStr)] string text, uint stringLength, IDWriteTextFormat textFormat, float layoutWidth, float layoutHeight, float pixelsPerDip, IntPtr transformValue, int useGdiNatural, out IDWriteTextLayout textLayout);
        [PreserveSig] int CreateEllipsisTrimmingSign(IDWriteTextFormat textFormat, out IntPtr trimmingSign);
        [PreserveSig] int CreateTextAnalyzer(out IntPtr textAnalyzer);
        [PreserveSig] int CreateNumberSubstitution(int substitutionMethod, [MarshalAs(UnmanagedType.LPWStr)] string localeName, int ignoreUserOverride, out IntPtr numberSubstitution);
        [PreserveSig] int CreateGlyphRunAnalysis(IntPtr glyphRun, float pixelsPerDip, IntPtr transformValue, int renderingMode, int measuringMode, float baselineOriginX, float baselineOriginY, out IntPtr glyphRunAnalysis);
        [PreserveSig] int GetEudcFontCollection(out IDWriteFontCollection fontCollection, int checkForUpdates);
        [PreserveSig] int CreateCustomRenderingParams1(float gamma, float enhancedContrast, float enhancedContrastGrayscale, float clearTypeLevel, int pixelGeometry, int renderingMode, out IntPtr renderingParams);
    }

    [ComImport, Guid("9064D822-80A7-465C-A986-DF65F78B8FEB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteTextLayout1
    {
        [PreserveSig] int SetTextAlignment(int textAlignment);
        [PreserveSig] int SetParagraphAlignment(int paragraphAlignment);
        [PreserveSig] int SetWordWrapping(int wordWrapping);
        [PreserveSig] int SetReadingDirection(int readingDirection);
        [PreserveSig] int SetFlowDirection(int flowDirection);
        [PreserveSig] int SetIncrementalTabStop(float incrementalTabStop);
        [PreserveSig] int SetTrimming(ref GlassTextTrimming trimmingOptions, IntPtr trimmingSign);
        [PreserveSig] int SetLineSpacing(int lineSpacingMethod, float lineSpacing, float baseline);
        [PreserveSig] int GetTextAlignment();
        [PreserveSig] int GetParagraphAlignment();
        [PreserveSig] int GetWordWrapping();
        [PreserveSig] int GetReadingDirection();
        [PreserveSig] int GetFlowDirection();
        [PreserveSig] float GetIncrementalTabStop();
        [PreserveSig] int GetTrimming(out GlassTextTrimming trimmingOptions, out IntPtr trimmingSign);
        [PreserveSig] int GetLineSpacing(out int lineSpacingMethod, out float lineSpacing, out float baseline);
        [PreserveSig] int GetFontCollection(out IDWriteFontCollection fontCollection);
        [PreserveSig] uint GetFontFamilyNameLength();
        [PreserveSig] int GetFontFamilyName([MarshalAs(UnmanagedType.LPWStr)] StringBuilder fontFamilyName, uint nameSize);
        [PreserveSig] int GetFontWeight();
        [PreserveSig] int GetFontStyle();
        [PreserveSig] int GetFontStretch();
        [PreserveSig] float GetFontSize();
        [PreserveSig] uint GetLocaleNameLength();
        [PreserveSig] int GetLocaleName([MarshalAs(UnmanagedType.LPWStr)] StringBuilder localeName, uint nameSize);
        [PreserveSig] int SetMaxWidth(float maxWidth);
        [PreserveSig] int SetMaxHeight(float maxHeight);
        [PreserveSig] int SetFontCollection(IDWriteFontCollection fontCollection, GlassTextRange textRange);
        [PreserveSig] int SetFontFamilyName([MarshalAs(UnmanagedType.LPWStr)] string fontFamilyName, GlassTextRange textRange);
        [PreserveSig] int SetFontWeight(int fontWeight, GlassTextRange textRange);
        [PreserveSig] int SetFontStyle(int fontStyle, GlassTextRange textRange);
        [PreserveSig] int SetFontStretch(int fontStretch, GlassTextRange textRange);
        [PreserveSig] int SetFontSize(float fontSize, GlassTextRange textRange);
        [PreserveSig] int SetUnderline(int hasUnderline, GlassTextRange textRange);
        [PreserveSig] int SetStrikethrough(int hasStrikethrough, GlassTextRange textRange);
        [PreserveSig] int SetDrawingEffect(IntPtr drawingEffect, GlassTextRange textRange);
        [PreserveSig] int SetInlineObject(IntPtr inlineObject, GlassTextRange textRange);
        [PreserveSig] int SetTypography(IntPtr typography, GlassTextRange textRange);
        [PreserveSig] int SetLocaleName([MarshalAs(UnmanagedType.LPWStr)] string localeName, GlassTextRange textRange);
        [PreserveSig] float GetMaxWidth();
        [PreserveSig] float GetMaxHeight();
        [PreserveSig] int GetFontCollection1(uint currentPosition, out IDWriteFontCollection fontCollection, IntPtr textRange);
        [PreserveSig] int GetFontFamilyNameLength1(uint currentPosition, out uint nameLength, IntPtr textRange);
        [PreserveSig] int GetFontFamilyName1(uint currentPosition, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder fontFamilyName, uint nameSize, IntPtr textRange);
        [PreserveSig] int GetFontWeight1(uint currentPosition, out int fontWeight, IntPtr textRange);
        [PreserveSig] int GetFontStyle1(uint currentPosition, out int fontStyle, IntPtr textRange);
        [PreserveSig] int GetFontStretch1(uint currentPosition, out int fontStretch, IntPtr textRange);
        [PreserveSig] int GetFontSize1(uint currentPosition, out float fontSize, IntPtr textRange);
        [PreserveSig] int GetUnderline(uint currentPosition, out int hasUnderline, IntPtr textRange);
        [PreserveSig] int GetStrikethrough(uint currentPosition, out int hasStrikethrough, IntPtr textRange);
        [PreserveSig] int GetDrawingEffect(uint currentPosition, out IntPtr drawingEffect, IntPtr textRange);
        [PreserveSig] int GetInlineObject(uint currentPosition, out IntPtr inlineObject, IntPtr textRange);
        [PreserveSig] int GetTypography(uint currentPosition, out IntPtr typography, IntPtr textRange);
        [PreserveSig] int GetLocaleNameLength1(uint currentPosition, out uint nameLength, IntPtr textRange);
        [PreserveSig] int GetLocaleName1(uint currentPosition, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder localeName, uint nameSize, IntPtr textRange);
        [PreserveSig] int Draw(IntPtr clientDrawingContext, IntPtr renderer, float originX, float originY);
        [PreserveSig] int GetLineMetrics(IntPtr lineMetrics, uint maxLineCount, out uint actualLineCount);
        [PreserveSig] int GetMetrics(out GlassTextMetrics textMetrics);
        [PreserveSig] int GetOverhangMetrics(IntPtr overhangs);
        [PreserveSig] int GetClusterMetrics(IntPtr clusterMetrics, uint maxClusterCount, out uint actualClusterCount);
        [PreserveSig] int DetermineMinWidth(out float minWidth);
        [PreserveSig] int HitTestPoint(float pointX, float pointY, out int isTrailingHit, out int isInside, IntPtr hitTestMetrics);
        [PreserveSig] int HitTestTextPosition(uint textPosition, int isTrailingHit, out float pointX, out float pointY, IntPtr hitTestMetrics);
        [PreserveSig] int HitTestTextRange(uint textPosition, uint textLength, float originX, float originY, IntPtr hitTestMetrics, uint maxHitTestMetricsCount, out uint actualHitTestMetricsCount);
        [PreserveSig] int SetPairKerning(int isPairKerningEnabled, GlassTextRange textRange);
        [PreserveSig] int GetPairKerning(uint currentPosition, out int isPairKerningEnabled, IntPtr textRange);
        [PreserveSig] int SetCharacterSpacing(float leadingSpacing, float trailingSpacing, float minimumAdvanceWidth, GlassTextRange textRange);
        [PreserveSig] int GetCharacterSpacing(uint currentPosition, out float leadingSpacing, out float trailingSpacing, out float minimumAdvanceWidth, IntPtr textRange);
    }

    [ComImport, Guid("1093C18F-8D5E-43F0-B064-0917311B525E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteTextLayout2
    {
        [PreserveSig] int SetTextAlignment(int textAlignment);
        [PreserveSig] int SetParagraphAlignment(int paragraphAlignment);
        [PreserveSig] int SetWordWrapping(int wordWrapping);
        [PreserveSig] int SetReadingDirection(int readingDirection);
        [PreserveSig] int SetFlowDirection(int flowDirection);
        [PreserveSig] int SetIncrementalTabStop(float incrementalTabStop);
        [PreserveSig] int SetTrimming(ref GlassTextTrimming trimmingOptions, IntPtr trimmingSign);
        [PreserveSig] int SetLineSpacing(int lineSpacingMethod, float lineSpacing, float baseline);
        [PreserveSig] int GetTextAlignment();
        [PreserveSig] int GetParagraphAlignment();
        [PreserveSig] int GetWordWrapping();
        [PreserveSig] int GetReadingDirection();
        [PreserveSig] int GetFlowDirection();
        [PreserveSig] float GetIncrementalTabStop();
        [PreserveSig] int GetTrimming(out GlassTextTrimming trimmingOptions, out IntPtr trimmingSign);
        [PreserveSig] int GetLineSpacing(out int lineSpacingMethod, out float lineSpacing, out float baseline);
        [PreserveSig] int GetFontCollection(out IDWriteFontCollection fontCollection);
        [PreserveSig] uint GetFontFamilyNameLength();
        [PreserveSig] int GetFontFamilyName([MarshalAs(UnmanagedType.LPWStr)] StringBuilder fontFamilyName, uint nameSize);
        [PreserveSig] int GetFontWeight();
        [PreserveSig] int GetFontStyle();
        [PreserveSig] int GetFontStretch();
        [PreserveSig] float GetFontSize();
        [PreserveSig] uint GetLocaleNameLength();
        [PreserveSig] int GetLocaleName([MarshalAs(UnmanagedType.LPWStr)] StringBuilder localeName, uint nameSize);
        [PreserveSig] int SetMaxWidth(float maxWidth);
        [PreserveSig] int SetMaxHeight(float maxHeight);
        [PreserveSig] int SetFontCollection(IDWriteFontCollection fontCollection, GlassTextRange textRange);
        [PreserveSig] int SetFontFamilyName([MarshalAs(UnmanagedType.LPWStr)] string fontFamilyName, GlassTextRange textRange);
        [PreserveSig] int SetFontWeight(int fontWeight, GlassTextRange textRange);
        [PreserveSig] int SetFontStyle(int fontStyle, GlassTextRange textRange);
        [PreserveSig] int SetFontStretch(int fontStretch, GlassTextRange textRange);
        [PreserveSig] int SetFontSize(float fontSize, GlassTextRange textRange);
        [PreserveSig] int SetUnderline(int hasUnderline, GlassTextRange textRange);
        [PreserveSig] int SetStrikethrough(int hasStrikethrough, GlassTextRange textRange);
        [PreserveSig] int SetDrawingEffect(IntPtr drawingEffect, GlassTextRange textRange);
        [PreserveSig] int SetInlineObject(IntPtr inlineObject, GlassTextRange textRange);
        [PreserveSig] int SetTypography(IntPtr typography, GlassTextRange textRange);
        [PreserveSig] int SetLocaleName([MarshalAs(UnmanagedType.LPWStr)] string localeName, GlassTextRange textRange);
        [PreserveSig] float GetMaxWidth();
        [PreserveSig] float GetMaxHeight();
        [PreserveSig] int GetFontCollection1(uint currentPosition, out IDWriteFontCollection fontCollection, IntPtr textRange);
        [PreserveSig] int GetFontFamilyNameLength1(uint currentPosition, out uint nameLength, IntPtr textRange);
        [PreserveSig] int GetFontFamilyName1(uint currentPosition, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder fontFamilyName, uint nameSize, IntPtr textRange);
        [PreserveSig] int GetFontWeight1(uint currentPosition, out int fontWeight, IntPtr textRange);
        [PreserveSig] int GetFontStyle1(uint currentPosition, out int fontStyle, IntPtr textRange);
        [PreserveSig] int GetFontStretch1(uint currentPosition, out int fontStretch, IntPtr textRange);
        [PreserveSig] int GetFontSize1(uint currentPosition, out float fontSize, IntPtr textRange);
        [PreserveSig] int GetUnderline(uint currentPosition, out int hasUnderline, IntPtr textRange);
        [PreserveSig] int GetStrikethrough(uint currentPosition, out int hasStrikethrough, IntPtr textRange);
        [PreserveSig] int GetDrawingEffect(uint currentPosition, out IntPtr drawingEffect, IntPtr textRange);
        [PreserveSig] int GetInlineObject(uint currentPosition, out IntPtr inlineObject, IntPtr textRange);
        [PreserveSig] int GetTypography(uint currentPosition, out IntPtr typography, IntPtr textRange);
        [PreserveSig] int GetLocaleNameLength1(uint currentPosition, out uint nameLength, IntPtr textRange);
        [PreserveSig] int GetLocaleName1(uint currentPosition, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder localeName, uint nameSize, IntPtr textRange);
        [PreserveSig] int Draw(IntPtr clientDrawingContext, IntPtr renderer, float originX, float originY);
        [PreserveSig] int GetLineMetrics(IntPtr lineMetrics, uint maxLineCount, out uint actualLineCount);
        [PreserveSig] int GetMetrics(out GlassTextMetrics textMetrics);
        [PreserveSig] int GetOverhangMetrics(IntPtr overhangs);
        [PreserveSig] int GetClusterMetrics(IntPtr clusterMetrics, uint maxClusterCount, out uint actualClusterCount);
        [PreserveSig] int DetermineMinWidth(out float minWidth);
        [PreserveSig] int HitTestPoint(float pointX, float pointY, out int isTrailingHit, out int isInside, IntPtr hitTestMetrics);
        [PreserveSig] int HitTestTextPosition(uint textPosition, int isTrailingHit, out float pointX, out float pointY, IntPtr hitTestMetrics);
        [PreserveSig] int HitTestTextRange(uint textPosition, uint textLength, float originX, float originY, IntPtr hitTestMetrics, uint maxHitTestMetricsCount, out uint actualHitTestMetricsCount);
        [PreserveSig] int SetPairKerning(int isPairKerningEnabled, GlassTextRange textRange);
        [PreserveSig] int GetPairKerning(uint currentPosition, out int isPairKerningEnabled, IntPtr textRange);
        [PreserveSig] int SetCharacterSpacing(float leadingSpacing, float trailingSpacing, float minimumAdvanceWidth, GlassTextRange textRange);
        [PreserveSig] int GetCharacterSpacing(uint currentPosition, out float leadingSpacing, out float trailingSpacing, out float minimumAdvanceWidth, IntPtr textRange);
        [PreserveSig] int GetMetrics1(out GlassTextMetrics1 textMetrics);
        [PreserveSig] int SetVerticalGlyphOrientation(int glyphOrientation);
        [PreserveSig] int GetVerticalGlyphOrientation();
        [PreserveSig] int SetLastLineWrapping(int isLastLineWrappingEnabled);
        [PreserveSig] int GetLastLineWrapping();
        [PreserveSig] int SetOpticalAlignment(int opticalAlignment);
        [PreserveSig] int GetOpticalAlignment();
        [PreserveSig] int SetFontFallback(IDWriteFontFallback fontFallback);
        [PreserveSig] int GetFontFallback(out IDWriteFontFallback fontFallback);
    }

    [ComImport, Guid("EFA008F9-F7A1-48BF-B05C-F224713CC0FF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFontFallback
    {
        [PreserveSig] int MapCharacters(IntPtr analysisSource, uint textPosition, uint textLength, IDWriteFontCollection baseFontCollection, [MarshalAs(UnmanagedType.LPWStr)] string baseFamilyName, int baseWeight, int baseStyle, int baseStretch, out uint mappedLength, out IDWriteFont mappedFont, out float scale);
    }

    [ComImport, Guid("FD882D06-8ABA-4FB8-B849-8BE8B73E14DE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFontFallbackBuilder
    {
        [PreserveSig] int AddMapping(IntPtr ranges, uint rangesCount, IntPtr targetFamilyNames, uint targetFamilyNamesCount, IDWriteFontCollection fontCollection, [MarshalAs(UnmanagedType.LPWStr)] string localeName, [MarshalAs(UnmanagedType.LPWStr)] string baseFamilyName, float scale);
        [PreserveSig] int AddMappings(IDWriteFontFallback fontFallback);
        [PreserveSig] int CreateFontFallback(out IDWriteFontFallback fontFallback);
    }

    [ComImport, Guid("0439fc60-ca44-4994-8dee-3a9af7b732ec"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFactory2
    {
        [PreserveSig] int GetSystemFontCollection(out IDWriteFontCollection fontCollection, int checkForUpdates);
        [PreserveSig] int CreateCustomFontCollection(IntPtr collectionLoader, IntPtr collectionKey, uint collectionKeySize, out IDWriteFontCollection fontCollection);
        [PreserveSig] int RegisterFontCollectionLoader(IntPtr fontCollectionLoader);
        [PreserveSig] int UnregisterFontCollectionLoader(IntPtr fontCollectionLoader);
        [PreserveSig] int CreateFontFileReference([MarshalAs(UnmanagedType.LPWStr)] string filePath, IntPtr lastWriteTime, out IDWriteFontFile fontFile);
        [PreserveSig] int CreateCustomFontFileReference(IntPtr fontFileReferenceKey, uint fontFileReferenceKeySize, IDWriteFontFileLoader fontFileLoader, out IDWriteFontFile fontFile);
        [PreserveSig] int CreateFontFace(int fontFaceType, uint numberOfFiles, IntPtr fontFiles, uint faceIndex, int fontFaceSimulationFlags, out IDWriteFontFace fontFace);
        [PreserveSig] int CreateRenderingParams(out IntPtr renderingParams);
        [PreserveSig] int CreateMonitorRenderingParams(IntPtr monitor, out IntPtr renderingParams);
        [PreserveSig] int CreateCustomRenderingParams(float gamma, float enhancedContrast, float clearTypeLevel, int pixelGeometry, int renderingMode, out IntPtr renderingParams);
        [PreserveSig] int RegisterFontFileLoader(IDWriteFontFileLoader fontFileLoader);
        [PreserveSig] int UnregisterFontFileLoader(IDWriteFontFileLoader fontFileLoader);
        [PreserveSig] int CreateTextFormat([MarshalAs(UnmanagedType.LPWStr)] string fontFamilyName, IDWriteFontCollection fontCollection, int fontWeight, int fontStyle, int fontStretch, float fontSize, [MarshalAs(UnmanagedType.LPWStr)] string localeName, out IDWriteTextFormat textFormat);
        [PreserveSig] int CreateTypography(out IntPtr typography);
        [PreserveSig] int GetGdiInterop(out IntPtr gdiInterop);
        [PreserveSig] int CreateTextLayout([MarshalAs(UnmanagedType.LPWStr)] string text, uint stringLength, IDWriteTextFormat textFormat, float maxWidth, float maxHeight, out IDWriteTextLayout textLayout);
        [PreserveSig] int CreateGdiCompatibleTextLayout([MarshalAs(UnmanagedType.LPWStr)] string text, uint stringLength, IDWriteTextFormat textFormat, float layoutWidth, float layoutHeight, float pixelsPerDip, IntPtr transformValue, int useGdiNatural, out IDWriteTextLayout textLayout);
        [PreserveSig] int CreateEllipsisTrimmingSign(IDWriteTextFormat textFormat, out IntPtr trimmingSign);
        [PreserveSig] int CreateTextAnalyzer(out IntPtr textAnalyzer);
        [PreserveSig] int CreateNumberSubstitution(int substitutionMethod, [MarshalAs(UnmanagedType.LPWStr)] string localeName, int ignoreUserOverride, out IntPtr numberSubstitution);
        [PreserveSig] int CreateGlyphRunAnalysis(IntPtr glyphRun, float pixelsPerDip, IntPtr transformValue, int renderingMode, int measuringMode, float baselineOriginX, float baselineOriginY, out IntPtr glyphRunAnalysis);
        [PreserveSig] int GetEudcFontCollection(out IDWriteFontCollection fontCollection, int checkForUpdates);
        [PreserveSig] int CreateCustomRenderingParams1(float gamma, float enhancedContrast, float enhancedContrastGrayscale, float clearTypeLevel, int pixelGeometry, int renderingMode, out IntPtr renderingParams);
        [PreserveSig] int GetSystemFontFallback(out IDWriteFontFallback fontFallback);
        [PreserveSig] int CreateFontFallbackBuilder(out IDWriteFontFallbackBuilder fontFallbackBuilder);
        [PreserveSig] int TranslateColorGlyphRun(float baselineOriginX, float baselineOriginY, IntPtr glyphRun, IntPtr glyphRunDescription, int measuringMode, IntPtr worldToDeviceTransform, uint colorPaletteIndex, out IntPtr colorLayers);
        [PreserveSig] int CreateCustomRenderingParams2(float gamma, float enhancedContrast, float grayscaleEnhancedContrast, float clearTypeLevel, int pixelGeometry, int renderingMode, int gridFitMode, out IntPtr renderingParams);
        [PreserveSig] int CreateGlyphRunAnalysis1(IntPtr glyphRun, IntPtr transformValue, int renderingMode, int measuringMode, int gridFitMode, int antialiasMode, float baselineOriginX, float baselineOriginY, out IntPtr glyphRunAnalysis);
    }

    [ComImport, Guid("9A1B41C3-D3BB-466A-87FC-FE67556A3B65"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFactory3
    {
        [PreserveSig] int GetSystemFontCollection(out IDWriteFontCollection fontCollection, int checkForUpdates);
        [PreserveSig] int CreateCustomFontCollection(IntPtr collectionLoader, IntPtr collectionKey, uint collectionKeySize, out IDWriteFontCollection fontCollection);
        [PreserveSig] int RegisterFontCollectionLoader(IntPtr fontCollectionLoader);
        [PreserveSig] int UnregisterFontCollectionLoader(IntPtr fontCollectionLoader);
        [PreserveSig] int CreateFontFileReference([MarshalAs(UnmanagedType.LPWStr)] string filePath, IntPtr lastWriteTime, out IDWriteFontFile fontFile);
        [PreserveSig] int CreateCustomFontFileReference(IntPtr fontFileReferenceKey, uint fontFileReferenceKeySize, IDWriteFontFileLoader fontFileLoader, out IDWriteFontFile fontFile);
        [PreserveSig] int CreateFontFace(int fontFaceType, uint numberOfFiles, IntPtr fontFiles, uint faceIndex, int fontFaceSimulationFlags, out IDWriteFontFace fontFace);
        [PreserveSig] int CreateRenderingParams(out IntPtr renderingParams);
        [PreserveSig] int CreateMonitorRenderingParams(IntPtr monitor, out IntPtr renderingParams);
        [PreserveSig] int CreateCustomRenderingParams(float gamma, float enhancedContrast, float clearTypeLevel, int pixelGeometry, int renderingMode, out IntPtr renderingParams);
        [PreserveSig] int RegisterFontFileLoader(IDWriteFontFileLoader fontFileLoader);
        [PreserveSig] int UnregisterFontFileLoader(IDWriteFontFileLoader fontFileLoader);
        [PreserveSig] int CreateTextFormat([MarshalAs(UnmanagedType.LPWStr)] string fontFamilyName, IDWriteFontCollection fontCollection, int fontWeight, int fontStyle, int fontStretch, float fontSize, [MarshalAs(UnmanagedType.LPWStr)] string localeName, out IDWriteTextFormat textFormat);
        [PreserveSig] int CreateTypography(out IntPtr typography);
        [PreserveSig] int GetGdiInterop(out IntPtr gdiInterop);
        [PreserveSig] int CreateTextLayout([MarshalAs(UnmanagedType.LPWStr)] string text, uint stringLength, IDWriteTextFormat textFormat, float maxWidth, float maxHeight, out IDWriteTextLayout textLayout);
        [PreserveSig] int CreateGdiCompatibleTextLayout([MarshalAs(UnmanagedType.LPWStr)] string text, uint stringLength, IDWriteTextFormat textFormat, float layoutWidth, float layoutHeight, float pixelsPerDip, IntPtr transformValue, int useGdiNatural, out IDWriteTextLayout textLayout);
        [PreserveSig] int CreateEllipsisTrimmingSign(IDWriteTextFormat textFormat, out IntPtr trimmingSign);
        [PreserveSig] int CreateTextAnalyzer(out IntPtr textAnalyzer);
        [PreserveSig] int CreateNumberSubstitution(int substitutionMethod, [MarshalAs(UnmanagedType.LPWStr)] string localeName, int ignoreUserOverride, out IntPtr numberSubstitution);
        [PreserveSig] int CreateGlyphRunAnalysis(IntPtr glyphRun, float pixelsPerDip, IntPtr transformValue, int renderingMode, int measuringMode, float baselineOriginX, float baselineOriginY, out IntPtr glyphRunAnalysis);
        [PreserveSig] int GetEudcFontCollection(out IDWriteFontCollection fontCollection, int checkForUpdates);
        [PreserveSig] int CreateCustomRenderingParams1(float gamma, float enhancedContrast, float enhancedContrastGrayscale, float clearTypeLevel, int pixelGeometry, int renderingMode, out IntPtr renderingParams);
        [PreserveSig] int GetSystemFontFallback(out IDWriteFontFallback fontFallback);
        [PreserveSig] int CreateFontFallbackBuilder(out IDWriteFontFallbackBuilder fontFallbackBuilder);
        [PreserveSig] int TranslateColorGlyphRun(float baselineOriginX, float baselineOriginY, IntPtr glyphRun, IntPtr glyphRunDescription, int measuringMode, IntPtr worldToDeviceTransform, uint colorPaletteIndex, out IntPtr colorLayers);
        [PreserveSig] int CreateCustomRenderingParams2(float gamma, float enhancedContrast, float grayscaleEnhancedContrast, float clearTypeLevel, int pixelGeometry, int renderingMode, int gridFitMode, out IntPtr renderingParams);
        [PreserveSig] int CreateGlyphRunAnalysis1(IntPtr glyphRun, IntPtr transformValue, int renderingMode, int measuringMode, int gridFitMode, int antialiasMode, float baselineOriginX, float baselineOriginY, out IntPtr glyphRunAnalysis);
        [PreserveSig] int CreateGlyphRunAnalysis2(IntPtr glyphRun, IntPtr transformValue, int renderingMode, int measuringMode, int gridFitMode, int antialiasMode, float baselineOriginX, float baselineOriginY, out IntPtr glyphRunAnalysis);
        [PreserveSig] int CreateCustomRenderingParams3(float gamma, float enhancedContrast, float grayscaleEnhancedContrast, float clearTypeLevel, int pixelGeometry, int renderingMode, int gridFitMode, out IntPtr renderingParams);
        [PreserveSig] int CreateFontFaceReference(IDWriteFontFile fontFile, uint faceIndex, int fontSimulations, out IntPtr fontFaceReference);
        [PreserveSig] int CreateFontFaceReference1([MarshalAs(UnmanagedType.LPWStr)] string filePath, IntPtr lastWriteTime, uint faceIndex, int fontSimulations, out IntPtr fontFaceReference);
        [PreserveSig] int GetSystemFontSet(out IDWriteFontSet fontSet);
        [PreserveSig] int CreateFontSetBuilder(out IDWriteFontSetBuilder fontSetBuilder);
        [PreserveSig] int CreateFontCollectionFromFontSet(IDWriteFontSet fontSet, out IDWriteFontCollection1 fontCollection);
        [PreserveSig] int GetSystemFontCollection1(int includeDownloadableFonts, out IDWriteFontCollection1 fontCollection, int checkForUpdates);
        [PreserveSig] int GetFontDownloadQueue(out IntPtr fontDownloadQueue);
    }

    [ComImport, Guid("53585141-D9F8-4095-8321-D73CF6BD116B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFontSet
    {
        [PreserveSig] uint GetFontCount();
        [PreserveSig] int GetFontFaceReference(uint listIndex, out IntPtr fontFaceReference);
        [PreserveSig] int FindFontFaceReference(IntPtr fontFaceReference, out uint listIndex, out int exists);
        [PreserveSig] int FindFontFace(IDWriteFontFace fontFace, out uint listIndex, out int exists);
        [PreserveSig] int GetPropertyValues(int propertyID, out IntPtr values);
        [PreserveSig] int GetPropertyValues1(int propertyID, [MarshalAs(UnmanagedType.LPWStr)] string preferredLocaleNames, out IntPtr values);
        [PreserveSig] int GetPropertyValues2(uint listIndex, int propertyId, out int exists, out IDWriteLocalizedStrings values);
        [PreserveSig] int GetPropertyOccurrenceCount(IntPtr property, out uint propertyOccurrenceCount);
        [PreserveSig] int GetMatchingFonts([MarshalAs(UnmanagedType.LPWStr)] string familyName, int fontWeight, int fontStretch, int fontStyle, out IDWriteFontSet filteredSet);
        [PreserveSig] int GetMatchingFonts1(IntPtr properties, uint propertyCount, out IDWriteFontSet filteredSet);
    }

    [ComImport, Guid("2F642AFE-9C68-4F40-B8BE-457401AFCB3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFontSetBuilder
    {
        [PreserveSig] int AddFontFaceReference(IntPtr fontFaceReference, IntPtr properties, uint propertyCount);
        [PreserveSig] int AddFontFaceReference1(IntPtr fontFaceReference);
        [PreserveSig] int AddFontSet(IDWriteFontSet fontSet);
        [PreserveSig] int CreateFontSet(out IDWriteFontSet fontSet);
    }

    [ComImport, Guid("53585141-D9F8-4095-8321-D73CF6BD116C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFontCollection1
    {
        [PreserveSig] uint GetFontFamilyCount();
        [PreserveSig] int GetFontFamily(uint index, out IDWriteFontFamily fontFamily);
        [PreserveSig] int FindFamilyName([MarshalAs(UnmanagedType.LPWStr)] string familyName, out uint index, out int exists);
        [PreserveSig] int GetFontFromFontFace(IDWriteFontFace fontFace, out IDWriteFont font);
        [PreserveSig] int GetFontSet(out IDWriteFontSet fontSet);
        [PreserveSig] int GetFontFamily1(uint index, out IntPtr fontFamily);
    }

    [ComImport, Guid("4B0B5BD3-0797-4549-8AC5-FE915CC53856"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFactory4
    {
        [PreserveSig] int GetSystemFontCollection(out IDWriteFontCollection fontCollection, int checkForUpdates);
        [PreserveSig] int CreateCustomFontCollection(IntPtr collectionLoader, IntPtr collectionKey, uint collectionKeySize, out IDWriteFontCollection fontCollection);
        [PreserveSig] int RegisterFontCollectionLoader(IntPtr fontCollectionLoader);
        [PreserveSig] int UnregisterFontCollectionLoader(IntPtr fontCollectionLoader);
        [PreserveSig] int CreateFontFileReference([MarshalAs(UnmanagedType.LPWStr)] string filePath, IntPtr lastWriteTime, out IDWriteFontFile fontFile);
        [PreserveSig] int CreateCustomFontFileReference(IntPtr fontFileReferenceKey, uint fontFileReferenceKeySize, IDWriteFontFileLoader fontFileLoader, out IDWriteFontFile fontFile);
        [PreserveSig] int CreateFontFace(int fontFaceType, uint numberOfFiles, IntPtr fontFiles, uint faceIndex, int fontFaceSimulationFlags, out IDWriteFontFace fontFace);
        [PreserveSig] int CreateRenderingParams(out IntPtr renderingParams);
        [PreserveSig] int CreateMonitorRenderingParams(IntPtr monitor, out IntPtr renderingParams);
        [PreserveSig] int CreateCustomRenderingParams(float gamma, float enhancedContrast, float clearTypeLevel, int pixelGeometry, int renderingMode, out IntPtr renderingParams);
        [PreserveSig] int RegisterFontFileLoader(IDWriteFontFileLoader fontFileLoader);
        [PreserveSig] int UnregisterFontFileLoader(IDWriteFontFileLoader fontFileLoader);
        [PreserveSig] int CreateTextFormat([MarshalAs(UnmanagedType.LPWStr)] string fontFamilyName, IDWriteFontCollection fontCollection, int fontWeight, int fontStyle, int fontStretch, float fontSize, [MarshalAs(UnmanagedType.LPWStr)] string localeName, out IDWriteTextFormat textFormat);
        [PreserveSig] int CreateTypography(out IntPtr typography);
        [PreserveSig] int GetGdiInterop(out IntPtr gdiInterop);
        [PreserveSig] int CreateTextLayout([MarshalAs(UnmanagedType.LPWStr)] string text, uint stringLength, IDWriteTextFormat textFormat, float maxWidth, float maxHeight, out IDWriteTextLayout textLayout);
        [PreserveSig] int CreateGdiCompatibleTextLayout([MarshalAs(UnmanagedType.LPWStr)] string text, uint stringLength, IDWriteTextFormat textFormat, float layoutWidth, float layoutHeight, float pixelsPerDip, IntPtr transformValue, int useGdiNatural, out IDWriteTextLayout textLayout);
        [PreserveSig] int CreateEllipsisTrimmingSign(IDWriteTextFormat textFormat, out IntPtr trimmingSign);
        [PreserveSig] int CreateTextAnalyzer(out IntPtr textAnalyzer);
        [PreserveSig] int CreateNumberSubstitution(int substitutionMethod, [MarshalAs(UnmanagedType.LPWStr)] string localeName, int ignoreUserOverride, out IntPtr numberSubstitution);
        [PreserveSig] int CreateGlyphRunAnalysis(IntPtr glyphRun, float pixelsPerDip, IntPtr transformValue, int renderingMode, int measuringMode, float baselineOriginX, float baselineOriginY, out IntPtr glyphRunAnalysis);
        [PreserveSig] int GetEudcFontCollection(out IDWriteFontCollection fontCollection, int checkForUpdates);
        [PreserveSig] int CreateCustomRenderingParams1(float gamma, float enhancedContrast, float enhancedContrastGrayscale, float clearTypeLevel, int pixelGeometry, int renderingMode, out IntPtr renderingParams);
        [PreserveSig] int GetSystemFontFallback(out IDWriteFontFallback fontFallback);
        [PreserveSig] int CreateFontFallbackBuilder(out IDWriteFontFallbackBuilder fontFallbackBuilder);
        [PreserveSig] int TranslateColorGlyphRun(float baselineOriginX, float baselineOriginY, IntPtr glyphRun, IntPtr glyphRunDescription, int measuringMode, IntPtr worldToDeviceTransform, uint colorPaletteIndex, out IntPtr colorLayers);
        [PreserveSig] int CreateCustomRenderingParams2(float gamma, float enhancedContrast, float grayscaleEnhancedContrast, float clearTypeLevel, int pixelGeometry, int renderingMode, int gridFitMode, out IntPtr renderingParams);
        [PreserveSig] int CreateGlyphRunAnalysis1(IntPtr glyphRun, IntPtr transformValue, int renderingMode, int measuringMode, int gridFitMode, int antialiasMode, float baselineOriginX, float baselineOriginY, out IntPtr glyphRunAnalysis);
        [PreserveSig] int CreateGlyphRunAnalysis2(IntPtr glyphRun, IntPtr transformValue, int renderingMode, int measuringMode, int gridFitMode, int antialiasMode, float baselineOriginX, float baselineOriginY, out IntPtr glyphRunAnalysis);
        [PreserveSig] int CreateCustomRenderingParams3(float gamma, float enhancedContrast, float grayscaleEnhancedContrast, float clearTypeLevel, int pixelGeometry, int renderingMode, int gridFitMode, out IntPtr renderingParams);
        [PreserveSig] int CreateFontFaceReference(IDWriteFontFile fontFile, uint faceIndex, int fontSimulations, out IntPtr fontFaceReference);
        [PreserveSig] int CreateFontFaceReference1([MarshalAs(UnmanagedType.LPWStr)] string filePath, IntPtr lastWriteTime, uint faceIndex, int fontSimulations, out IntPtr fontFaceReference);
        [PreserveSig] int GetSystemFontSet(out IDWriteFontSet fontSet);
        [PreserveSig] int CreateFontSetBuilder(out IDWriteFontSetBuilder fontSetBuilder);
        [PreserveSig] int CreateFontCollectionFromFontSet(IDWriteFontSet fontSet, out IDWriteFontCollection1 fontCollection);
        [PreserveSig] int GetSystemFontCollection1(int includeDownloadableFonts, out IDWriteFontCollection1 fontCollection, int checkForUpdates);
        [PreserveSig] int GetFontDownloadQueue(out IntPtr fontDownloadQueue);
        [PreserveSig] int TranslateColorGlyphRun1(PointF baselineOrigin, IntPtr glyphRun, IntPtr glyphRunDescription, int desiredGlyphImageFormats, int measuringMode, IntPtr worldAndDpiTransform, uint colorPaletteIndex, out IntPtr colorLayers);
        [PreserveSig] int ComputeGlyphOrigins(IntPtr glyphRun, PointF baselineOrigin, IntPtr glyphOrigins);
        [PreserveSig] int ComputeGlyphOrigins1(IntPtr glyphRun, int measuringMode, PointF baselineOrigin, IntPtr worldAndDpiTransform, IntPtr glyphOrigins);
    }

    [ComImport, Guid("3FF7715F-3CDC-4DC6-9B72-EC5621DCCAFD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFontSetBuilder1
    {
        [PreserveSig] int AddFontFaceReference(IntPtr fontFaceReference, IntPtr properties, uint propertyCount);
        [PreserveSig] int AddFontFaceReference1(IntPtr fontFaceReference);
        [PreserveSig] int AddFontSet(IDWriteFontSet fontSet);
        [PreserveSig] int CreateFontSet(out IDWriteFontSet fontSet);
        [PreserveSig] int AddFontFile(IDWriteFontFile fontFile);
    }

    [ComImport, Guid("DC102F47-A12D-4B1C-822D-9E117E33043F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteInMemoryFontFileLoader
    {
        [PreserveSig] int CreateStreamFromKey(IntPtr fontFileReferenceKey, uint fontFileReferenceKeySize, out IntPtr fontFileStream);
        [PreserveSig] int CreateInMemoryFontFileReference(IDWriteFactory factory, IntPtr fontData, uint fontDataSize, IntPtr ownerObject, out IDWriteFontFile fontFile);
        [PreserveSig] uint GetFileCount();
    }

    [ComImport, Guid("958DB99A-BE2A-4F09-AF7D-65189803D1D3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDWriteFactory5
    {
        [PreserveSig] int GetSystemFontCollection(out IDWriteFontCollection fontCollection, int checkForUpdates);
        [PreserveSig] int CreateCustomFontCollection(IntPtr collectionLoader, IntPtr collectionKey, uint collectionKeySize, out IDWriteFontCollection fontCollection);
        [PreserveSig] int RegisterFontCollectionLoader(IntPtr fontCollectionLoader);
        [PreserveSig] int UnregisterFontCollectionLoader(IntPtr fontCollectionLoader);
        [PreserveSig] int CreateFontFileReference([MarshalAs(UnmanagedType.LPWStr)] string filePath, IntPtr lastWriteTime, out IDWriteFontFile fontFile);
        [PreserveSig] int CreateCustomFontFileReference(IntPtr fontFileReferenceKey, uint fontFileReferenceKeySize, IDWriteFontFileLoader fontFileLoader, out IDWriteFontFile fontFile);
        [PreserveSig] int CreateFontFace(int fontFaceType, uint numberOfFiles, IntPtr fontFiles, uint faceIndex, int fontFaceSimulationFlags, out IDWriteFontFace fontFace);
        [PreserveSig] int CreateRenderingParams(out IntPtr renderingParams);
        [PreserveSig] int CreateMonitorRenderingParams(IntPtr monitor, out IntPtr renderingParams);
        [PreserveSig] int CreateCustomRenderingParams(float gamma, float enhancedContrast, float clearTypeLevel, int pixelGeometry, int renderingMode, out IntPtr renderingParams);
        [PreserveSig] int RegisterFontFileLoader(IDWriteFontFileLoader fontFileLoader);
        [PreserveSig] int UnregisterFontFileLoader(IDWriteFontFileLoader fontFileLoader);
        [PreserveSig] int CreateTextFormat([MarshalAs(UnmanagedType.LPWStr)] string fontFamilyName, IDWriteFontCollection fontCollection, int fontWeight, int fontStyle, int fontStretch, float fontSize, [MarshalAs(UnmanagedType.LPWStr)] string localeName, out IDWriteTextFormat textFormat);
        [PreserveSig] int CreateTypography(out IntPtr typography);
        [PreserveSig] int GetGdiInterop(out IntPtr gdiInterop);
        [PreserveSig] int CreateTextLayout([MarshalAs(UnmanagedType.LPWStr)] string text, uint stringLength, IDWriteTextFormat textFormat, float maxWidth, float maxHeight, out IDWriteTextLayout textLayout);
        [PreserveSig] int CreateGdiCompatibleTextLayout([MarshalAs(UnmanagedType.LPWStr)] string text, uint stringLength, IDWriteTextFormat textFormat, float layoutWidth, float layoutHeight, float pixelsPerDip, IntPtr transformValue, int useGdiNatural, out IDWriteTextLayout textLayout);
        [PreserveSig] int CreateEllipsisTrimmingSign(IDWriteTextFormat textFormat, out IntPtr trimmingSign);
        [PreserveSig] int CreateTextAnalyzer(out IntPtr textAnalyzer);
        [PreserveSig] int CreateNumberSubstitution(int substitutionMethod, [MarshalAs(UnmanagedType.LPWStr)] string localeName, int ignoreUserOverride, out IntPtr numberSubstitution);
        [PreserveSig] int CreateGlyphRunAnalysis(IntPtr glyphRun, float pixelsPerDip, IntPtr transformValue, int renderingMode, int measuringMode, float baselineOriginX, float baselineOriginY, out IntPtr glyphRunAnalysis);
        [PreserveSig] int GetEudcFontCollection(out IDWriteFontCollection fontCollection, int checkForUpdates);
        [PreserveSig] int CreateCustomRenderingParams1(float gamma, float enhancedContrast, float enhancedContrastGrayscale, float clearTypeLevel, int pixelGeometry, int renderingMode, out IntPtr renderingParams);
        [PreserveSig] int GetSystemFontFallback(out IDWriteFontFallback fontFallback);
        [PreserveSig] int CreateFontFallbackBuilder(out IDWriteFontFallbackBuilder fontFallbackBuilder);
        [PreserveSig] int TranslateColorGlyphRun(float baselineOriginX, float baselineOriginY, IntPtr glyphRun, IntPtr glyphRunDescription, int measuringMode, IntPtr worldToDeviceTransform, uint colorPaletteIndex, out IntPtr colorLayers);
        [PreserveSig] int CreateCustomRenderingParams2(float gamma, float enhancedContrast, float grayscaleEnhancedContrast, float clearTypeLevel, int pixelGeometry, int renderingMode, int gridFitMode, out IntPtr renderingParams);
        [PreserveSig] int CreateGlyphRunAnalysis1(IntPtr glyphRun, IntPtr transformValue, int renderingMode, int measuringMode, int gridFitMode, int antialiasMode, float baselineOriginX, float baselineOriginY, out IntPtr glyphRunAnalysis);
        [PreserveSig] int CreateGlyphRunAnalysis2(IntPtr glyphRun, IntPtr transformValue, int renderingMode, int measuringMode, int gridFitMode, int antialiasMode, float baselineOriginX, float baselineOriginY, out IntPtr glyphRunAnalysis);
        [PreserveSig] int CreateCustomRenderingParams3(float gamma, float enhancedContrast, float grayscaleEnhancedContrast, float clearTypeLevel, int pixelGeometry, int renderingMode, int gridFitMode, out IntPtr renderingParams);
        [PreserveSig] int CreateFontFaceReference(IDWriteFontFile fontFile, uint faceIndex, int fontSimulations, out IntPtr fontFaceReference);
        [PreserveSig] int CreateFontFaceReference1([MarshalAs(UnmanagedType.LPWStr)] string filePath, IntPtr lastWriteTime, uint faceIndex, int fontSimulations, out IntPtr fontFaceReference);
        [PreserveSig] int GetSystemFontSet(out IDWriteFontSet fontSet);
        [PreserveSig] int CreateFontSetBuilder(out IDWriteFontSetBuilder fontSetBuilder);
        [PreserveSig] int CreateFontCollectionFromFontSet(IDWriteFontSet fontSet, out IDWriteFontCollection1 fontCollection);
        [PreserveSig] int GetSystemFontCollection1(int includeDownloadableFonts, out IDWriteFontCollection1 fontCollection, int checkForUpdates);
        [PreserveSig] int GetFontDownloadQueue(out IntPtr fontDownloadQueue);
        [PreserveSig] int TranslateColorGlyphRun1(PointF baselineOrigin, IntPtr glyphRun, IntPtr glyphRunDescription, int desiredGlyphImageFormats, int measuringMode, IntPtr worldAndDpiTransform, uint colorPaletteIndex, out IntPtr colorLayers);
        [PreserveSig] int ComputeGlyphOrigins(IntPtr glyphRun, PointF baselineOrigin, IntPtr glyphOrigins);
        [PreserveSig] int ComputeGlyphOrigins1(IntPtr glyphRun, int measuringMode, PointF baselineOrigin, IntPtr worldAndDpiTransform, IntPtr glyphOrigins);
        [PreserveSig] int CreateFontSetBuilder1(out IDWriteFontSetBuilder1 fontSetBuilder);
        [PreserveSig] int CreateInMemoryFontFileLoader(out IDWriteInMemoryFontFileLoader newLoader);
        [PreserveSig] int CreateHttpFontFileLoader([MarshalAs(UnmanagedType.LPWStr)] string referrerUrl, [MarshalAs(UnmanagedType.LPWStr)] string extraHeaders, out IntPtr newLoader);
        [PreserveSig] int AnalyzeContainerType(IntPtr fileData, uint fileDataSize);
        [PreserveSig] int UnpackFontFile(int containerType, IntPtr fileData, uint fileDataSize, out IntPtr unpackedFontStream);
    }


    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassFontMetrics
    {
        internal ushort DesignUnitsPerEm, Ascent, Descent;
        internal short LineGap;
        internal ushort CapHeight, XHeight;
        internal short UnderlinePosition;
        internal ushort UnderlineThickness;
        internal short StrikethroughPosition;
        internal ushort StrikethroughThickness;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassTextMetrics
    {
        internal float Left, Top, Width, WidthIncludingTrailingWhitespace, Height, LayoutWidth, LayoutHeight;
        internal uint MaxBidiReorderingDepth, LineCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassTextMetrics1
    {
        internal GlassTextMetrics Base;
        internal float HeightIncludingTrailingWhitespace;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassTextLineMetrics
    {
        internal uint Length, TrailingWhitespaceLength, NewlineLength;
        internal float Height, Baseline;
        internal int IsTrimmed;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassTextTrimming
    {
        internal int Granularity;
        internal uint Delimiter, DelimiterCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassTextRange
    {
        internal uint Start, Length;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassUnicodeRange
    {
        internal uint First, Last;
    }

    internal sealed class GlassType : IDisposable
    {
        private const int LayoutLimit = 512;
        private const int FormatLimit = 128;
        private const float Unbounded = 100000000f;
        private const string Locale = "en-us";

        private static readonly string[] ResourceNames = {
            "Title", "Mono", "Rajdhani-Medium", "Rajdhani-SemiBold", "Rajdhani-Bold", "Oxanium-SemiBold", "Oxanium-Bold"
        };

        private sealed class GlassTypeface
        {
            internal string Family;
            internal int Weight, Style, Stretch;
            internal GlassFontMetrics Metrics;
        }

        private sealed class GlassFormat
        {
            internal int Generation;
            internal GlassFont Font;
            internal LinkedListNode<GlassFormat> Node;
            internal IDWriteTextFormat Format;
            internal IntPtr Ellipsis;
            internal IDWriteFontFallback Fallback;
        }

        private struct GlassLayoutKey : IEquatable<GlassLayoutKey>
        {
            internal string Text;
            internal GlassFont Font;
            internal float Width;
            internal int Lines;
            internal bool Ellipsis;
            internal GlassAlign Align;

            public bool Equals(GlassLayoutKey other)
            {
                return Font == other.Font && Width.Equals(other.Width) && Lines == other.Lines
                    && Ellipsis == other.Ellipsis && Align == other.Align && Text == other.Text;
            }

            public override bool Equals(object other)
            {
                return other is GlassLayoutKey && Equals((GlassLayoutKey)other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = Text.GetHashCode() * 31 + Font.GetHashCode();
                    hash = hash * 31 + Width.GetHashCode();
                    hash = hash * 31 + Lines;
                    return hash * 31 + (int)Align * 2 + (Ellipsis ? 1 : 0);
                }
            }
        }

        private sealed class GlassLayoutEntry
        {
            internal GlassLayoutKey Key;
            internal IDWriteTextLayout Layout;
            internal SizeF Size;
        }

        [DllImport("dwrite.dll", ExactSpelling = true)]
        private static extern int DWriteCreateFactory(int factoryType, ref Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out IDWriteFactory factory);

        internal IDWriteFactory Factory { get; private set; }
        private IDWriteFontCollection collection;
        private IDWriteInMemoryFontFileLoader loader;
        private bool registered;
        private IDWriteFontFallback semiBoldFallback, boldFallback;
        private readonly GlassTypeface[] faces = new GlassTypeface[ResourceNames.Length];
        private readonly LinkedList<GlassFormat> formats = new LinkedList<GlassFormat>();
        private readonly Dictionary<GlassLayoutKey, LinkedListNode<GlassLayoutEntry>> layouts =
            new Dictionary<GlassLayoutKey, LinkedListNode<GlassLayoutEntry>>();
        private readonly LinkedList<GlassLayoutEntry> recent = new LinkedList<GlassLayoutEntry>();

        internal GlassType()
        {
            try
            {
                Guid iid = typeof(IDWriteFactory).GUID;
                IDWriteFactory factory;
                GlassGpu.Check(DWriteCreateFactory(0, ref iid, out factory), "DWriteCreateFactory");
                Factory = factory;
                LoadFonts();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private unsafe void LoadFonts()
        {
            IDWriteFactory5 modern = Factory as IDWriteFactory5;
            IDWriteFactory3 legacy = (IDWriteFactory3)Factory;
            IDWriteFontSetBuilder1 memoryBuilder = null;
            IDWriteFontSetBuilder diskBuilder = null;
            IDWriteFontSet set = null;
            IDWriteFontFile[] files = new IDWriteFontFile[ResourceNames.Length];

            try
            {
                string directory = null;
                if (modern != null)
                {
                    GlassGpu.Check(modern.CreateInMemoryFontFileLoader(out loader), "CreateInMemoryFontFileLoader");
                    GlassGpu.Check(Factory.RegisterFontFileLoader((IDWriteFontFileLoader)loader), "RegisterFontFileLoader");
                    registered = true;
                    GlassGpu.Check(modern.CreateFontSetBuilder1(out memoryBuilder), "CreateFontSetBuilder");
                }
                else
                {
                    directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Capri", "glass-fonts");
                    Directory.CreateDirectory(directory);
                    GlassGpu.Check(legacy.CreateFontSetBuilder(out diskBuilder), "CreateFontSetBuilder");
                }

                for (int i = 0; i < files.Length; i++)
                {
                    byte[] bytes;
                    using (Stream resource = typeof(GlassGpu).Assembly.GetManifestResourceStream(
                        "Capri.Font." + ResourceNames[i] + ".ttf"))
                    {
                        if (resource == null)
                            throw new InvalidOperationException("Missing embedded font " + ResourceNames[i] + ".");
                        using (MemoryStream data = new MemoryStream())
                        {
                            resource.CopyTo(data);
                            bytes = data.ToArray();
                        }
                    }

                    if (memoryBuilder != null)
                    {
                        fixed (byte* address = bytes)
                        {
                            GlassGpu.Check(loader.CreateInMemoryFontFileReference(Factory, (IntPtr)address,
                                (uint)bytes.Length, IntPtr.Zero, out files[i]), "CreateInMemoryFontFileReference");
                        }
                        GlassGpu.Check(memoryBuilder.AddFontFile(files[i]), "AddFontFile");
                    }
                    else
                    {
                        string path = SaveFont(directory, ResourceNames[i], bytes);
                        GlassGpu.Check(Factory.CreateFontFileReference(path, IntPtr.Zero, out files[i]), "CreateFontFileReference");
                        IntPtr reference = IntPtr.Zero;
                        try
                        {
                            GlassGpu.Check(legacy.CreateFontFaceReference(files[i], 0, 0, out reference), "CreateFontFaceReference");
                            GlassGpu.Check(diskBuilder.AddFontFaceReference1(reference), "AddFontFaceReference");
                        }
                        finally
                        {
                            if (reference != IntPtr.Zero) Marshal.Release(reference);
                        }
                    }
                }

                if (memoryBuilder != null)
                    GlassGpu.Check(memoryBuilder.CreateFontSet(out set), "CreateFontSet");
                else
                    GlassGpu.Check(diskBuilder.CreateFontSet(out set), "CreateFontSet");

                IDWriteFontCollection1 privateCollection;
                GlassGpu.Check(legacy.CreateFontCollectionFromFontSet(set, out privateCollection), "CreateFontCollectionFromFontSet");
                collection = (IDWriteFontCollection)privateCollection;
                for (int i = 0; i < files.Length; i++)
                    faces[i] = ReadTypeface(files[i]);
                semiBoldFallback = BuildFallback(faces[5].Family);
                boldFallback = faces[5].Family == faces[6].Family ? semiBoldFallback : BuildFallback(faces[6].Family);
            }
            finally
            {
                GlassGpu.Release(set);
                GlassGpu.Release(memoryBuilder);
                GlassGpu.Release(diskBuilder);
                foreach (IDWriteFontFile file in files)
                    GlassGpu.Release(file);
            }
        }

        private static string SaveFont(string directory, string name, byte[] bytes)
        {
            string hash;
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
            string path = Path.Combine(directory, name + "-" + hash + ".ttf");
            if (File.Exists(path)) return path;

            string temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllBytes(temporary, bytes);
                try { File.Move(temporary, path); }
                catch (IOException)
                {
                    if (!File.Exists(path)) throw;
                }
                return path;
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        private unsafe GlassTypeface ReadTypeface(IDWriteFontFile file)
        {
            int supported, fileType, faceType;
            uint faceCount;
            GlassGpu.Check(file.Analyze(out supported, out fileType, out faceType, out faceCount), "Analyze font file");
            if (supported == 0 || faceCount != 1)
                throw new InvalidOperationException("An embedded font does not contain one supported face.");

            IntPtr reference = Marshal.GetComInterfaceForObject(file, typeof(IDWriteFontFile));
            IDWriteFontFace face = null;
            IDWriteFont font = null;
            IDWriteFontFamily family = null;
            IDWriteLocalizedStrings names = null;
            try
            {
                GlassGpu.Check(Factory.CreateFontFace(faceType, 1, (IntPtr)(&reference), 0, 0, out face), "CreateFontFace");
                GlassGpu.Check(collection.GetFontFromFontFace(face, out font), "GetFontFromFontFace");
                GlassGpu.Check(font.GetFontFamily(out family), "GetFontFamily");
                GlassGpu.Check(family.GetFamilyNames(out names), "GetFamilyNames");
                uint index, length;
                int exists;
                GlassGpu.Check(names.FindLocaleName(Locale, out index, out exists), "FindLocaleName");
                if (exists == 0) index = 0;
                GlassGpu.Check(names.GetStringLength(index, out length), "GetStringLength");
                StringBuilder name = new StringBuilder(checked((int)length + 1));
                GlassGpu.Check(names.GetString(index, name, (uint)name.Capacity), "GetString");

                GlassTypeface result = new GlassTypeface();
                result.Family = name.ToString();
                result.Weight = font.GetWeight();
                result.Style = font.GetStyle();
                result.Stretch = font.GetStretch();
                font.GetMetrics(out result.Metrics);
                return result;
            }
            finally
            {
                GlassGpu.Release(names);
                GlassGpu.Release(family);
                GlassGpu.Release(font);
                GlassGpu.Release(face);
                Marshal.Release(reference);
            }
        }

        private unsafe IDWriteFontFallback BuildFallback(string family)
        {
            IDWriteFactory2 factory = (IDWriteFactory2)Factory;
            IDWriteFontFallbackBuilder builder = null;
            IDWriteFontFallback system = null;
            try
            {
                GlassGpu.Check(factory.CreateFontFallbackBuilder(out builder), "CreateFontFallbackBuilder");
                GlassUnicodeRange range = new GlassUnicodeRange { First = 0, Last = 0x10ffff };
                fixed (char* familyName = family)
                {
                    IntPtr target = (IntPtr)familyName;
                    GlassGpu.Check(builder.AddMapping((IntPtr)(&range), 1, (IntPtr)(&target), 1,
                        collection, null, faces[0].Family, 1), "AddMapping");
                }
                GlassGpu.Check(factory.GetSystemFontFallback(out system), "GetSystemFontFallback");
                GlassGpu.Check(builder.AddMappings(system), "AddMappings");
                IDWriteFontFallback result;
                GlassGpu.Check(builder.CreateFontFallback(out result), "CreateFontFallback");
                return result;
            }
            finally
            {
                GlassGpu.Release(system);
                GlassGpu.Release(builder);
            }
        }

        private GlassTypeface Nearest(int weight, int start, int end)
        {
            GlassTypeface best = faces[start];
            for (int i = start + 1; i <= end; i++)
            {
                if (Math.Abs((long)weight - faces[i].Weight) < Math.Abs((long)weight - best.Weight))
                    best = faces[i];
            }
            return best;
        }

        private GlassFormat FormatFor(GlassFont font)
        {
            GlassFormat cached = font.Cache as GlassFormat;
            if (cached != null && cached.Generation == GlassGpu.Generation && cached.Node != null && cached.Node.List == formats)
            {
                formats.Remove(cached.Node);
                formats.AddFirst(cached.Node);
                return cached;
            }

            GlassTypeface face;
            if (font.Face == GlassFace.Rajdhani) face = Nearest(font.Weight, 2, 4);
            else if (font.Face == GlassFace.Oxanium) face = Nearest(font.Weight, 5, 6);
            else face = faces[font.Face == GlassFace.Mono ? 1 : 0];

            int weight = face.Weight;
            GlassFormat record = new GlassFormat { Generation = GlassGpu.Generation, Font = font };
            if (font.Face == GlassFace.Title)
            {
                GlassTypeface fallbackFace = Nearest(font.Weight, 5, 6);
                record.Fallback = fallbackFace == faces[5] ? semiBoldFallback : boldFallback;
                weight = fallbackFace.Weight;
            }

            try
            {
                GlassGpu.Check(Factory.CreateTextFormat(face.Family, collection, weight, face.Style, face.Stretch,
                    font.Size, Locale, out record.Format), "CreateTextFormat");
                float factor = font.Size / face.Metrics.DesignUnitsPerEm;
                float ascent = face.Metrics.Ascent * factor;
                float descent = face.Metrics.Descent * factor;
                float baseline = (font.Line - ascent - descent) / 2 + ascent;
                GlassGpu.Check(record.Format.SetLineSpacing(1, font.Line, baseline), "SetLineSpacing");
            }
            catch
            {
                GlassGpu.Release(record.Format);
                throw;
            }

            record.Node = formats.AddFirst(record);
            font.Cache = record;
            if (formats.Count > FormatLimit)
            {
                GlassFormat oldest = formats.Last.Value;
                formats.RemoveLast();
                ReleaseFormat(oldest);
            }
            return record;
        }

        private static void ReleaseFormat(GlassFormat format)
        {
            if (ReferenceEquals(format.Font.Cache, format)) format.Font.Cache = null;
            if (format.Ellipsis != IntPtr.Zero) Marshal.Release(format.Ellipsis);
            GlassGpu.Release(format.Format);
            format.Ellipsis = IntPtr.Zero;
            format.Format = null;
            format.Fallback = null;
            format.Node = null;
        }

        internal SizeF Measure(string text, GlassFont font, float width, int lines)
        {
            if (string.IsNullOrEmpty(text)) return SizeF.Empty;
            return FindLayout(text, font, width, lines, false, GlassAlign.Left).Size;
        }

        internal IDWriteTextLayout Get(string text, GlassFont font, float width, int lines, bool ellipsis, GlassAlign align)
        {
            return FindLayout(text ?? string.Empty, font, width, lines, ellipsis, align).Layout;
        }

        private GlassLayoutEntry FindLayout(string text, GlassFont font, float width, int lines, bool ellipsis, GlassAlign align)
        {
            if (float.IsNaN(width) || float.IsPositiveInfinity(width)) width = Unbounded;
            GlassLayoutKey key = new GlassLayoutKey {
                Text = text, Font = font, Width = Math.Max(0, width), Lines = Math.Max(0, lines),
                Ellipsis = ellipsis, Align = align
            };
            LinkedListNode<GlassLayoutEntry> hit;
            if (layouts.TryGetValue(key, out hit))
            {
                recent.Remove(hit);
                recent.AddFirst(hit);
                return hit.Value;
            }

            GlassLayoutEntry entry = BuildLayout(key);
            layouts.Add(key, recent.AddFirst(entry));
            if (layouts.Count > LayoutLimit)
            {
                GlassLayoutEntry oldest = recent.Last.Value;
                recent.RemoveLast();
                layouts.Remove(oldest.Key);
                GlassGpu.Release(oldest.Layout);
            }
            return entry;
        }

        private GlassLayoutEntry BuildLayout(GlassLayoutKey key)
        {
            GlassFormat format = FormatFor(key.Font);
            float height = key.Lines == 0 ? Unbounded : key.Lines * key.Font.Line;
            string shown = key.Font.Shown(key.Text);
            IDWriteTextLayout layout = CreateLayout(key, format, shown, height, false);
            try
            {
                GlassTextMetrics metrics;
                GlassGpu.Check(layout.GetMetrics(out metrics), "GetMetrics");
                if (key.Lines > 0 && metrics.LineCount > (uint)key.Lines)
                {
                    bool hardBreak;
                    int length = CappedLength(layout, key.Lines, metrics.LineCount, out hardBreak);
                    if (!key.Ellipsis || hardBreak)
                    {
                        string text = shown.Substring(0, length);
                        if (key.Ellipsis) text = text.TrimEnd() + "\uFFFC";
                        IDWriteTextLayout capped = CreateLayout(key, format, text, height, key.Ellipsis);
                        GlassGpu.Release(layout);
                        layout = capped;
                        GlassGpu.Check(layout.GetMetrics(out metrics), "GetMetrics");
                    }
                }
                GlassLayoutEntry entry = new GlassLayoutEntry {
                    Key = key, Layout = layout,
                    Size = new SizeF(metrics.WidthIncludingTrailingWhitespace, Math.Min(height, metrics.Height))
                };
                layout = null;
                return entry;
            }
            finally { GlassGpu.Release(layout); }
        }

        private static unsafe int CappedLength(IDWriteTextLayout layout, int limit, uint count, out bool hardBreak)
        {
            IntPtr buffer = Marshal.AllocHGlobal(checked((int)count * sizeof(GlassTextLineMetrics)));
            try
            {
                uint actual;
                GlassGpu.Check(layout.GetLineMetrics(buffer, count, out actual), "GetLineMetrics");
                GlassTextLineMetrics* lines = (GlassTextLineMetrics*)buffer;
                uint length = 0;
                for (int i = 0; i < limit; i++) length += lines[i].Length;
                uint newlineLength = lines[limit - 1].NewlineLength;
                hardBreak = newlineLength != 0;
                return checked((int)(length - newlineLength));
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        private IDWriteTextLayout CreateLayout(GlassLayoutKey key, GlassFormat format, string text, float height, bool appendEllipsis)
        {
            IDWriteTextLayout layout = null;
            try
            {
                GlassGpu.Check(Factory.CreateTextLayout(text, (uint)text.Length, format.Format, key.Width, height, out layout),
                    "CreateTextLayout");
                GlassGpu.Check(layout.SetWordWrapping(key.Lines == 1 ? 1 : 0), "SetWordWrapping");
                int alignment = key.Align == GlassAlign.Center ? 2 : key.Align == GlassAlign.Right ? 1 : 0;
                GlassGpu.Check(layout.SetTextAlignment(alignment), "SetTextAlignment");
                if (key.Font.Spacing != 0 && text.Length != 0)
                {
                    GlassTextRange range = new GlassTextRange { Length = (uint)text.Length };
                    GlassGpu.Check(((IDWriteTextLayout1)layout).SetCharacterSpacing(0, key.Font.Spacing * key.Font.Size, 0, range),
                        "SetCharacterSpacing");
                }

                IDWriteTextLayout2 extended = (IDWriteTextLayout2)layout;
                if (format.Fallback != null)
                    GlassGpu.Check(extended.SetFontFallback(format.Fallback), "SetFontFallback");
                if (key.Ellipsis)
                {
                    if (format.Ellipsis == IntPtr.Zero)
                        GlassGpu.Check(Factory.CreateEllipsisTrimmingSign(format.Format, out format.Ellipsis), "CreateEllipsisTrimmingSign");
                    if (appendEllipsis)
                    {
                        GlassTextRange end = new GlassTextRange { Start = (uint)text.Length - 1, Length = 1 };
                        GlassGpu.Check(layout.SetInlineObject(format.Ellipsis, end), "SetInlineObject");
                    }
                    GlassTextTrimming trimming = new GlassTextTrimming { Granularity = 1 };
                    GlassGpu.Check(layout.SetTrimming(ref trimming, format.Ellipsis), "SetTrimming");
                    if (key.Lines > 0)
                        GlassGpu.Check(extended.SetLastLineWrapping(0), "SetLastLineWrapping");
                }
                IDWriteTextLayout result = layout;
                layout = null;
                return result;
            }
            finally { GlassGpu.Release(layout); }
        }

        public void Dispose()
        {
            foreach (GlassLayoutEntry entry in recent) GlassGpu.Release(entry.Layout);
            layouts.Clear();
            recent.Clear();
            foreach (GlassFormat format in formats) ReleaseFormat(format);
            formats.Clear();
            if (semiBoldFallback != boldFallback) GlassGpu.Release(boldFallback);
            GlassGpu.Release(semiBoldFallback);
            semiBoldFallback = boldFallback = null;
            GlassGpu.Release(collection);
            collection = null;
            if (registered)
            {
                Factory.UnregisterFontFileLoader((IDWriteFontFileLoader)loader);
                registered = false;
            }
            GlassGpu.Release(loader);
            loader = null;
            GlassGpu.Release(Factory);
            Factory = null;
        }
    }

    internal static partial class GlassNative
    {
        [DllImport("d3d11.dll", ExactSpelling = true)]
        internal static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, uint flags, IntPtr featureLevels, uint featureLevelsCount, uint sdkVersion, out IntPtr device, out int featureLevel, IntPtr immediateContext);

        [DllImport("d2d1.dll", ExactSpelling = true)]
        internal static extern int D2D1CreateFactory(int factoryType, ref Guid iid, IntPtr options, out ID2D1Factory1 factory);

        [DllImport("dcomp.dll", ExactSpelling = true)]
        internal static extern int DCompositionCreateDevice(IDXGIDevice device, ref Guid iid, out IDCompositionDevice composition);
    }

    [ComImport, Guid("ae1572f4-5dd0-4777-998b-9279472ae63b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1GradientStopCollection1 : ID2D1GradientStopCollection
    {
        [PreserveSig] new void UnusedGetFactory();
        [PreserveSig] new uint UnusedGetGradientStopCount();
        [PreserveSig] new void UnusedGetGradientStops();
        [PreserveSig] new int UnusedGetColorInterpolationGamma();
        [PreserveSig] new int UnusedGetExtendMode();
        [PreserveSig] void UnusedGetGradientStops1();
        [PreserveSig] int UnusedGetPreInterpolationSpace();
        [PreserveSig] int UnusedGetPostInterpolationSpace();
        [PreserveSig] int UnusedGetBufferPrecision();
        [PreserveSig] int UnusedGetColorInterpolationMode();
    }

    [ComImport, Guid("2cd906aa-12e2-11dc-9fed-001143a055f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1BitmapBrush : ID2D1Brush
    {
        [PreserveSig] new void UnusedGetFactory();
        [PreserveSig] new void SetOpacity(float opacity);
        [PreserveSig] new void SetTransform(ref GlassMatrix transform);
        [PreserveSig] new float UnusedGetOpacity();
        [PreserveSig] new void UnusedGetTransform();
        [PreserveSig] void UnusedSetExtendModeX();
        [PreserveSig] void UnusedSetExtendModeY();
        [PreserveSig] void UnusedSetInterpolationMode();
        [PreserveSig] void UnusedSetBitmap();
        [PreserveSig] int UnusedGetExtendModeX();
        [PreserveSig] int UnusedGetExtendModeY();
        [PreserveSig] int UnusedGetInterpolationMode();
        [PreserveSig] void UnusedGetBitmap();
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassBitmapBrushProps
    {
        internal int ExtendX, ExtendY, Interpolation;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassSampleDesc
    {
        internal uint Count, Quality;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassSwapDesc
    {
        internal uint Width, Height;
        internal int Format, Stereo;
        internal GlassSampleDesc SampleDesc;
        internal uint BufferUsage, BufferCount;
        internal int Scaling, SwapEffect, AlphaMode;
        internal uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassPoint
    {
        internal float X, Y;

        internal GlassPoint(float x, float y)
        {
            X = x;
            Y = y;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassSizeU
    {
        internal uint Width, Height;

        internal GlassSizeU(uint width, uint height)
        {
            Width = width;
            Height = height;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassSizeF
    {
        internal float Width, Height;

        internal GlassSizeF(float width, float height)
        {
            Width = width;
            Height = height;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassRect
    {
        internal float Left, Top, Right, Bottom;

        internal GlassRect(float left, float top, float right, float bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassMatrix
    {
        internal float M11, M12, M21, M22, DX, DY;

        internal GlassMatrix(float m11, float m12, float m21, float m22, float dx, float dy)
        {
            M11 = m11;
            M12 = m12;
            M21 = m21;
            M22 = m22;
            DX = dx;
            DY = dy;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassColor
    {
        internal float R, G, B, A;

        internal GlassColor(float r, float g, float b, float a)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassPixelFormat
    {
        internal int Format, AlphaMode;

        internal GlassPixelFormat(int format, int alphaMode)
        {
            Format = format;
            AlphaMode = alphaMode;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassBitmapProps
    {
        internal GlassPixelFormat PixelFormat;
        internal float DpiX, DpiY;
        internal int BitmapOptions;
        internal IntPtr ColorContext;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassMappedRect
    {
        internal uint Pitch;
        internal IntPtr Bits;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassLayerParams
    {
        internal GlassRect ContentBounds;
        internal IntPtr GeometricMask;
        internal int MaskAntialiasMode;
        internal GlassMatrix MaskTransform;
        internal float Opacity;
        internal IntPtr OpacityBrush;
        internal int LayerOptions;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassStrokeProps
    {
        internal int StartCap, EndCap, DashCap, LineJoin;
        internal float MiterLimit;
        internal int DashStyle;
        internal float DashOffset;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassGradientStop
    {
        internal float Position;
        internal GlassColor Color;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassLinearProps
    {
        internal GlassPoint StartPoint, EndPoint;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassRadialProps
    {
        internal GlassPoint Center, GradientOriginOffset;
        internal float RadiusX, RadiusY;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassBezier
    {
        internal GlassPoint Point1, Point2, Point3;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassQuadratic
    {
        internal GlassPoint Point1, Point2;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassEllipse
    {
        internal GlassPoint Center;
        internal float RadiusX, RadiusY;

        internal GlassEllipse(RectangleF r)
        {
            RadiusX = r.Width * 0.5f;
            RadiusY = r.Height * 0.5f;
            Center = new GlassPoint(r.X + RadiusX, r.Y + RadiusY);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GlassArc
    {
        internal GlassPoint Point;
        internal GlassSizeF Size;
        internal float RotationAngle;
        internal int SweepDirection, ArcSize;
    }

    [ComImport, Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDXGIDevice
    {
        [PreserveSig] int UnusedSetPrivateData();
        [PreserveSig] int UnusedSetPrivateDataInterface();
        [PreserveSig] int UnusedGetPrivateData();
        [PreserveSig] int GetParent(ref Guid iid, out IDXGIFactory2 parent);
        [PreserveSig] int GetAdapter(out IDXGIAdapter adapter);
        [PreserveSig] int UnusedCreateSurface();
        [PreserveSig] int UnusedQueryResourceResidency();
        [PreserveSig] int UnusedSetGPUThreadPriority();
        [PreserveSig] int UnusedGetGPUThreadPriority();
    }

    [ComImport, Guid("2411e7e1-12ac-4ccf-bd14-9798e8534dc0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDXGIAdapter
    {
        [PreserveSig] int UnusedSetPrivateData();
        [PreserveSig] int UnusedSetPrivateDataInterface();
        [PreserveSig] int UnusedGetPrivateData();
        [PreserveSig] int GetParent(ref Guid iid, out IDXGIFactory2 parent);
        [PreserveSig] int UnusedEnumOutputs();
        [PreserveSig] int UnusedGetDesc();
        [PreserveSig] int UnusedCheckInterfaceSupport();
    }

    [ComImport, Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDXGIFactory2
    {
        [PreserveSig] int UnusedSetPrivateData();
        [PreserveSig] int UnusedSetPrivateDataInterface();
        [PreserveSig] int UnusedGetPrivateData();
        [PreserveSig] int GetParent(ref Guid iid, out IDXGIFactory2 parent);
        [PreserveSig] int UnusedEnumAdapters();
        [PreserveSig] int UnusedMakeWindowAssociation();
        [PreserveSig] int UnusedGetWindowAssociation();
        [PreserveSig] int UnusedCreateSwapChain();
        [PreserveSig] int UnusedCreateSoftwareAdapter();
        [PreserveSig] int UnusedEnumAdapters1();
        [PreserveSig] int UnusedIsCurrent();
        [PreserveSig] int UnusedIsWindowedStereoEnabled();
        [PreserveSig] int UnusedCreateSwapChainForHwnd();
        [PreserveSig] int UnusedCreateSwapChainForCoreWindow();
        [PreserveSig] int UnusedGetSharedResourceAdapterLuid();
        [PreserveSig] int UnusedRegisterStereoStatusWindow();
        [PreserveSig] int UnusedRegisterStereoStatusEvent();
        [PreserveSig] void UnusedUnregisterStereoStatus();
        [PreserveSig] int UnusedRegisterOcclusionStatusWindow();
        [PreserveSig] int UnusedRegisterOcclusionStatusEvent();
        [PreserveSig] void UnusedUnregisterOcclusionStatus();
        [PreserveSig] int CreateSwapChainForComposition([MarshalAs(UnmanagedType.IUnknown)] object device, ref GlassSwapDesc desc, IntPtr restrictOutput, out IDXGISwapChain1 swapChain);
    }

    [ComImport, Guid("790a45f7-0d42-4876-983a-0a55cfe6f4aa"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDXGISwapChain1
    {
        [PreserveSig] int UnusedSetPrivateData();
        [PreserveSig] int UnusedSetPrivateDataInterface();
        [PreserveSig] int UnusedGetPrivateData();
        [PreserveSig] int GetParent(ref Guid iid, out IDXGIFactory2 parent);
        [PreserveSig] int UnusedGetDevice();
        [PreserveSig] int Present(uint syncInterval, uint flags);
        [PreserveSig] int GetBuffer(uint buffer, ref Guid iid, out IDXGISurface surface);
        [PreserveSig] int UnusedSetFullscreenState();
        [PreserveSig] int UnusedGetFullscreenState();
        [PreserveSig] int UnusedGetDesc();
        [PreserveSig] int ResizeBuffers(uint count, uint width, uint height, int format, uint flags);
        [PreserveSig] int UnusedResizeTarget();
        [PreserveSig] int UnusedGetContainingOutput();
        [PreserveSig] int UnusedGetFrameStatistics();
        [PreserveSig] int UnusedGetLastPresentCount();
        [PreserveSig] int UnusedGetDesc1();
        [PreserveSig] int UnusedGetFullscreenDesc();
        [PreserveSig] int UnusedGetHwnd();
        [PreserveSig] int UnusedGetCoreWindow();
        [PreserveSig] int UnusedPresent1();
        [PreserveSig] int UnusedIsTemporaryMonoSupported();
        [PreserveSig] int UnusedGetRestrictToOutput();
        [PreserveSig] int UnusedSetBackgroundColor();
        [PreserveSig] int UnusedGetBackgroundColor();
        [PreserveSig] int UnusedSetRotation();
        [PreserveSig] int UnusedGetRotation();
    }

    [ComImport, Guid("a8be2ac4-199f-4946-b331-79599fb98de7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDXGISwapChain2 : IDXGISwapChain1
    {
        [PreserveSig] new int UnusedSetPrivateData();
        [PreserveSig] new int UnusedSetPrivateDataInterface();
        [PreserveSig] new int UnusedGetPrivateData();
        [PreserveSig] new int GetParent(ref Guid iid, out IDXGIFactory2 parent);
        [PreserveSig] new int UnusedGetDevice();
        [PreserveSig] new int Present(uint syncInterval, uint flags);
        [PreserveSig] new int GetBuffer(uint buffer, ref Guid iid, out IDXGISurface surface);
        [PreserveSig] new int UnusedSetFullscreenState();
        [PreserveSig] new int UnusedGetFullscreenState();
        [PreserveSig] new int UnusedGetDesc();
        [PreserveSig] new int ResizeBuffers(uint count, uint width, uint height, int format, uint flags);
        [PreserveSig] new int UnusedResizeTarget();
        [PreserveSig] new int UnusedGetContainingOutput();
        [PreserveSig] new int UnusedGetFrameStatistics();
        [PreserveSig] new int UnusedGetLastPresentCount();
        [PreserveSig] new int UnusedGetDesc1();
        [PreserveSig] new int UnusedGetFullscreenDesc();
        [PreserveSig] new int UnusedGetHwnd();
        [PreserveSig] new int UnusedGetCoreWindow();
        [PreserveSig] new int UnusedPresent1();
        [PreserveSig] new int UnusedIsTemporaryMonoSupported();
        [PreserveSig] new int UnusedGetRestrictToOutput();
        [PreserveSig] new int UnusedSetBackgroundColor();
        [PreserveSig] new int UnusedGetBackgroundColor();
        [PreserveSig] new int UnusedSetRotation();
        [PreserveSig] new int UnusedGetRotation();
        [PreserveSig] int UnusedSetSourceSize();
        [PreserveSig] int UnusedGetSourceSize();
        [PreserveSig] int SetMaximumFrameLatency(uint maximumLatency);
        [PreserveSig] int UnusedGetMaximumFrameLatency();
        [PreserveSig] IntPtr GetFrameLatencyWaitableObject();
        [PreserveSig] int UnusedSetMatrixTransform();
        [PreserveSig] int UnusedGetMatrixTransform();
    }

    [ComImport, Guid("cafcb56c-6ac3-4889-bf47-9e23bbd260ec"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDXGISurface
    {
        [PreserveSig] int UnusedSetPrivateData();
        [PreserveSig] int UnusedSetPrivateDataInterface();
        [PreserveSig] int UnusedGetPrivateData();
        [PreserveSig] int GetParent(ref Guid iid, out IDXGIFactory2 parent);
        [PreserveSig] int UnusedGetDevice();
        [PreserveSig] int UnusedGetDesc();
        [PreserveSig] int UnusedMap();
        [PreserveSig] int UnusedUnmap();
    }

    [ComImport, Guid("bb12d362-daee-4b9a-aa1d-14ba401cfa1f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1Factory1
    {
        [PreserveSig] int UnusedReloadSystemMetrics();
        [PreserveSig] void UnusedGetDesktopDpi();
        [PreserveSig] int CreateRectangleGeometry(ref GlassRect rectangle, out ID2D1RectangleGeometry geometry);
        [PreserveSig] int UnusedCreateRoundedRectangleGeometry();
        [PreserveSig] int UnusedCreateEllipseGeometry();
        [PreserveSig] int UnusedCreateGeometryGroup();
        [PreserveSig] int UnusedCreateTransformedGeometry();
        [PreserveSig] int CreatePathGeometry(out ID2D1PathGeometry geometry);
        [PreserveSig] int CreateStrokeStyle(ref GlassStrokeProps properties, IntPtr dashes, uint count, out ID2D1StrokeStyle style);
        [PreserveSig] int UnusedCreateDrawingStateBlock();
        [PreserveSig] int UnusedCreateWicBitmapRenderTarget();
        [PreserveSig] int UnusedCreateHwndRenderTarget();
        [PreserveSig] int UnusedCreateDxgiSurfaceRenderTarget();
        [PreserveSig] int UnusedCreateDCRenderTarget();
        [PreserveSig] int CreateDevice(IDXGIDevice dxgiDevice, out ID2D1Device device);
        [PreserveSig] int UnusedCreateStrokeStyle();
        [PreserveSig] int UnusedCreatePathGeometry();
        [PreserveSig] int UnusedCreateDrawingStateBlock2();
        [PreserveSig] int UnusedCreateGdiMetafile();
        [PreserveSig] int UnusedRegisterEffectFromStream();
        [PreserveSig] int UnusedRegisterEffectFromString();
        [PreserveSig] int UnusedUnregisterEffect();
        [PreserveSig] int UnusedGetRegisteredEffects();
        [PreserveSig] int UnusedGetEffectProperties();
    }

    [ComImport, Guid("47dd575d-ac05-4cdd-8049-9b02cd16f44c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1Device
    {
        [PreserveSig] void UnusedGetFactory();
        [PreserveSig] int CreateDeviceContext(int options, out ID2D1DeviceContext context);
        [PreserveSig] int UnusedCreatePrintControl();
        [PreserveSig] void UnusedSetMaximumTextureMemory();
        [PreserveSig] ulong UnusedGetMaximumTextureMemory();
        [PreserveSig] void UnusedClearResources();
    }

    [ComImport, Guid("e8f7fe7a-191c-466d-ad95-975678bda998"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1DeviceContext
    {
        [PreserveSig] void UnusedGetFactory();
        [PreserveSig] int UnusedCreateBitmap();
        [PreserveSig] int UnusedCreateBitmapFromWicBitmap();
        [PreserveSig] int UnusedCreateSharedBitmap();
        [PreserveSig] int CreateBitmapBrush(ID2D1Bitmap bitmap, ref GlassBitmapBrushProps properties, IntPtr brushProperties, out ID2D1BitmapBrush brush);
        [PreserveSig] int CreateSolidColorBrush(ref GlassColor color, IntPtr brushProperties, out ID2D1SolidColorBrush brush);
        [PreserveSig] int CreateGradientStopCollection([In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)] GlassGradientStop[] stops, uint count, int gamma, int extendMode, out ID2D1GradientStopCollection collection);
        [PreserveSig] int CreateLinearGradientBrush(ref GlassLinearProps properties, IntPtr brushProperties, ID2D1GradientStopCollection stops, out ID2D1LinearGradientBrush brush);
        [PreserveSig] int CreateRadialGradientBrush(ref GlassRadialProps properties, IntPtr brushProperties, ID2D1GradientStopCollection stops, out ID2D1RadialGradientBrush brush);
        [PreserveSig] int UnusedCreateCompatibleRenderTarget();
        [PreserveSig] int UnusedCreateLayer();
        [PreserveSig] int UnusedCreateMesh();
        [PreserveSig] void DrawLine(GlassPoint start, GlassPoint end, ID2D1Brush brush, float width, ID2D1StrokeStyle style);
        [PreserveSig] void DrawRectangle(ref GlassRect rectangle, ID2D1Brush brush, float width, ID2D1StrokeStyle style);
        [PreserveSig] void FillRectangle(ref GlassRect rectangle, ID2D1Brush brush);
        [PreserveSig] void UnusedDrawRoundedRectangle();
        [PreserveSig] void UnusedFillRoundedRectangle();
        [PreserveSig] void DrawEllipse(ref GlassEllipse ellipse, ID2D1Brush brush, float width, ID2D1StrokeStyle style);
        [PreserveSig] void FillEllipse(ref GlassEllipse ellipse, ID2D1Brush brush);
        [PreserveSig] void DrawGeometry(ID2D1Geometry geometry, ID2D1Brush brush, float width, ID2D1StrokeStyle style);
        [PreserveSig] void FillGeometry(ID2D1Geometry geometry, ID2D1Brush brush, ID2D1Brush opacityBrush);
        [PreserveSig] void UnusedFillMesh();
        [PreserveSig] void UnusedFillOpacityMask();
        [PreserveSig] void UnusedDrawBitmap();
        [PreserveSig] void UnusedDrawText();
        [PreserveSig] void DrawTextLayout(GlassPoint origin, IDWriteTextLayout layout, ID2D1Brush brush, int options);
        [PreserveSig] void UnusedDrawGlyphRun();
        [PreserveSig] void SetTransform(ref GlassMatrix transform);
        [PreserveSig] void UnusedGetTransform();
        [PreserveSig] void UnusedSetAntialiasMode();
        [PreserveSig] int UnusedGetAntialiasMode();
        [PreserveSig] void SetTextAntialiasMode(int mode);
        [PreserveSig] int UnusedGetTextAntialiasMode();
        [PreserveSig] void UnusedSetTextRenderingParams();
        [PreserveSig] void UnusedGetTextRenderingParams();
        [PreserveSig] void UnusedSetTags();
        [PreserveSig] void UnusedGetTags();
        [PreserveSig] void UnusedPushLayer();
        [PreserveSig] void PopLayer();
        [PreserveSig] int UnusedFlush();
        [PreserveSig] void UnusedSaveDrawingState();
        [PreserveSig] void UnusedRestoreDrawingState();
        [PreserveSig] void PushAxisAlignedClip(ref GlassRect clip, int antialiasMode);
        [PreserveSig] void PopAxisAlignedClip();
        [PreserveSig] void Clear(ref GlassColor color);
        [PreserveSig] void BeginDraw();
        [PreserveSig] int EndDraw(out ulong tag1, out ulong tag2);
        [PreserveSig] GlassPixelFormat UnusedGetPixelFormat();
        [PreserveSig] void SetDpi(float dpiX, float dpiY);
        [PreserveSig] void UnusedGetDpi();
        [PreserveSig] GlassSizeF UnusedGetSize();
        [PreserveSig] GlassSizeU UnusedGetPixelSize();
        [PreserveSig] uint UnusedGetMaximumBitmapSize();
        [PreserveSig] int UnusedIsSupported();
        [PreserveSig] int CreateBitmap(GlassSizeU size, IntPtr source, uint pitch, ref GlassBitmapProps properties, out ID2D1Bitmap1 bitmap);
        [PreserveSig] int UnusedCreateBitmapFromWicBitmap2();
        [PreserveSig] int UnusedCreateColorContext();
        [PreserveSig] int UnusedCreateColorContextFromFilename();
        [PreserveSig] int UnusedCreateColorContextFromWicColorContext();
        [PreserveSig] int CreateBitmapFromDxgiSurface(IDXGISurface surface, ref GlassBitmapProps properties, out ID2D1Bitmap1 bitmap);
        [PreserveSig] int CreateEffect(ref Guid effectId, out ID2D1Effect effect);
        [PreserveSig] int CreateGradientStopCollection1([In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)] GlassGradientStop[] stops, uint count,
            int preSpace, int postSpace, int precision, int extend, int colorInterpolation, out ID2D1GradientStopCollection1 collection);
        [PreserveSig] int UnusedCreateImageBrush();
        [PreserveSig] int UnusedCreateBitmapBrush2();
        [PreserveSig] int UnusedCreateCommandList();
        [PreserveSig] int UnusedIsDxgiFormatSupported();
        [PreserveSig] int UnusedIsBufferPrecisionSupported();
        [PreserveSig] int UnusedGetImageLocalBounds();
        [PreserveSig] int UnusedGetImageWorldBounds();
        [PreserveSig] int UnusedGetGlyphRunWorldBounds();
        [PreserveSig] void UnusedGetDevice();
        [PreserveSig] void SetTarget(ID2D1Image image);
        [PreserveSig] void UnusedGetTarget();
        [PreserveSig] void UnusedSetRenderingControls();
        [PreserveSig] void UnusedGetRenderingControls();
        [PreserveSig] void UnusedSetPrimitiveBlend();
        [PreserveSig] int UnusedGetPrimitiveBlend();
        [PreserveSig] void UnusedSetUnitMode();
        [PreserveSig] int UnusedGetUnitMode();
        [PreserveSig] void UnusedDrawGlyphRun2();
        [PreserveSig] void DrawImage(ID2D1Image image, ref GlassPoint targetOffset, IntPtr imageRectangle, int interpolationMode, int compositeMode);
        [PreserveSig] void UnusedDrawGdiMetafile();
        [PreserveSig] void DrawBitmap(ID2D1Bitmap bitmap, ref GlassRect destination, float opacity, int interpolationMode, ref GlassRect source, IntPtr perspective);
        [PreserveSig] void PushLayer(ref GlassLayerParams parameters, IntPtr layer);
        [PreserveSig] int UnusedInvalidateEffectInputRectangle();
        [PreserveSig] int UnusedGetEffectInvalidRectangleCount();
        [PreserveSig] int UnusedGetEffectInvalidRectangles();
        [PreserveSig] int UnusedGetEffectRequiredInputRectangles();
        [PreserveSig] void UnusedFillOpacityMask2();
    }

    [ComImport, Guid("a2296057-ea42-4099-983b-539fb6505426"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1Bitmap : ID2D1Image
    {
        [PreserveSig] new void UnusedGetFactory();
        [PreserveSig] GlassSizeF UnusedGetSize();
        [PreserveSig] GlassSizeU UnusedGetPixelSize();
        [PreserveSig] GlassPixelFormat UnusedGetPixelFormat();
        [PreserveSig] void UnusedGetDpi();
        [PreserveSig] int CopyFromBitmap(IntPtr destination, ID2D1Bitmap bitmap, IntPtr source);
        [PreserveSig] int UnusedCopyFromRenderTarget();
        [PreserveSig] int CopyFromMemory(IntPtr destination, IntPtr source, uint pitch);
    }

    [ComImport, Guid("a898a84c-3873-4588-b08b-ebbf978df041"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1Bitmap1 : ID2D1Bitmap
    {
        [PreserveSig] new void UnusedGetFactory();
        [PreserveSig] new GlassSizeF UnusedGetSize();
        [PreserveSig] new GlassSizeU UnusedGetPixelSize();
        [PreserveSig] new GlassPixelFormat UnusedGetPixelFormat();
        [PreserveSig] new void UnusedGetDpi();
        [PreserveSig] new int CopyFromBitmap(IntPtr destination, ID2D1Bitmap bitmap, IntPtr source);
        [PreserveSig] new int UnusedCopyFromRenderTarget();
        [PreserveSig] new int CopyFromMemory(IntPtr destination, IntPtr source, uint pitch);
        [PreserveSig] void UnusedGetColorContext();
        [PreserveSig] int UnusedGetOptions();
        [PreserveSig] int UnusedGetSurface();
        [PreserveSig] int Map(int options, out GlassMappedRect mappedRect);
        [PreserveSig] int Unmap();
    }

    [ComImport, Guid("2cd906a8-12e2-11dc-9fed-001143a055f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1Brush
    {
        [PreserveSig] void UnusedGetFactory();
        [PreserveSig] void SetOpacity(float opacity);
        [PreserveSig] void SetTransform(ref GlassMatrix transform);
        [PreserveSig] float UnusedGetOpacity();
        [PreserveSig] void UnusedGetTransform();
    }

    [ComImport, Guid("2cd906a9-12e2-11dc-9fed-001143a055f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1SolidColorBrush : ID2D1Brush
    {
        [PreserveSig] new void UnusedGetFactory();
        [PreserveSig] new void SetOpacity(float opacity);
        [PreserveSig] new void SetTransform(ref GlassMatrix transform);
        [PreserveSig] new float UnusedGetOpacity();
        [PreserveSig] new void UnusedGetTransform();
        [PreserveSig] void SetColor(ref GlassColor color);
        [PreserveSig] GlassColor UnusedGetColor();
    }

    [ComImport, Guid("2cd906ab-12e2-11dc-9fed-001143a055f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1LinearGradientBrush : ID2D1Brush
    {
        [PreserveSig] new void UnusedGetFactory();
        [PreserveSig] new void SetOpacity(float opacity);
        [PreserveSig] new void SetTransform(ref GlassMatrix transform);
        [PreserveSig] new float UnusedGetOpacity();
        [PreserveSig] new void UnusedGetTransform();
        [PreserveSig] void SetStartPoint(GlassPoint point);
        [PreserveSig] void SetEndPoint(GlassPoint point);
        [PreserveSig] GlassPoint UnusedGetStartPoint();
        [PreserveSig] GlassPoint UnusedGetEndPoint();
        [PreserveSig] void UnusedGetGradientStopCollection();
    }

    [ComImport, Guid("2cd906ac-12e2-11dc-9fed-001143a055f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1RadialGradientBrush : ID2D1Brush
    {
        [PreserveSig] new void UnusedGetFactory();
        [PreserveSig] new void SetOpacity(float opacity);
        [PreserveSig] new void SetTransform(ref GlassMatrix transform);
        [PreserveSig] new float UnusedGetOpacity();
        [PreserveSig] new void UnusedGetTransform();
        [PreserveSig] void SetCenter(GlassPoint point);
        [PreserveSig] void SetGradientOriginOffset(GlassPoint point);
        [PreserveSig] void SetRadiusX(float radius);
        [PreserveSig] void SetRadiusY(float radius);
        [PreserveSig] GlassPoint UnusedGetCenter();
        [PreserveSig] GlassPoint UnusedGetGradientOriginOffset();
        [PreserveSig] float UnusedGetRadiusX();
        [PreserveSig] float UnusedGetRadiusY();
        [PreserveSig] void UnusedGetGradientStopCollection();
    }

    [ComImport, Guid("2cd906a1-12e2-11dc-9fed-001143a055f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1Geometry
    {
        [PreserveSig] void UnusedGetFactory();
        [PreserveSig] int GetBounds(IntPtr worldTransform, out GlassRect bounds);
        [PreserveSig] int UnusedGetWidenedBounds();
        [PreserveSig] int UnusedStrokeContainsPoint();
        [PreserveSig] int UnusedFillContainsPoint();
        [PreserveSig] int UnusedCompareWithGeometry();
        [PreserveSig] int UnusedSimplify();
        [PreserveSig] int UnusedTessellate();
        [PreserveSig] int UnusedCombineWithGeometry();
        [PreserveSig] int UnusedOutline();
        [PreserveSig] int UnusedComputeArea();
        [PreserveSig] int UnusedComputeLength();
        [PreserveSig] int UnusedComputePointAtLength();
        [PreserveSig] int UnusedWiden();
    }

    [ComImport, Guid("2cd906a5-12e2-11dc-9fed-001143a055f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1PathGeometry : ID2D1Geometry
    {
        [PreserveSig] new void UnusedGetFactory();
        [PreserveSig] new int GetBounds(IntPtr worldTransform, out GlassRect bounds);
        [PreserveSig] new int UnusedGetWidenedBounds();
        [PreserveSig] new int UnusedStrokeContainsPoint();
        [PreserveSig] new int UnusedFillContainsPoint();
        [PreserveSig] new int UnusedCompareWithGeometry();
        [PreserveSig] new int UnusedSimplify();
        [PreserveSig] new int UnusedTessellate();
        [PreserveSig] new int UnusedCombineWithGeometry();
        [PreserveSig] new int UnusedOutline();
        [PreserveSig] new int UnusedComputeArea();
        [PreserveSig] new int UnusedComputeLength();
        [PreserveSig] new int UnusedComputePointAtLength();
        [PreserveSig] new int UnusedWiden();
        [PreserveSig] int Open(out ID2D1GeometrySink sink);
        [PreserveSig] int UnusedStream();
        [PreserveSig] int UnusedGetSegmentCount();
        [PreserveSig] int UnusedGetFigureCount();
    }

    [ComImport, Guid("2cd906a2-12e2-11dc-9fed-001143a055f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1RectangleGeometry : ID2D1Geometry
    {
        [PreserveSig] new void UnusedGetFactory();
        [PreserveSig] new int GetBounds(IntPtr worldTransform, out GlassRect bounds);
        [PreserveSig] new int UnusedGetWidenedBounds();
        [PreserveSig] new int UnusedStrokeContainsPoint();
        [PreserveSig] new int UnusedFillContainsPoint();
        [PreserveSig] new int UnusedCompareWithGeometry();
        [PreserveSig] new int UnusedSimplify();
        [PreserveSig] new int UnusedTessellate();
        [PreserveSig] new int UnusedCombineWithGeometry();
        [PreserveSig] new int UnusedOutline();
        [PreserveSig] new int UnusedComputeArea();
        [PreserveSig] new int UnusedComputeLength();
        [PreserveSig] new int UnusedComputePointAtLength();
        [PreserveSig] new int UnusedWiden();
        [PreserveSig] void UnusedGetRect();
    }

    [ComImport, Guid("2cd9069f-12e2-11dc-9fed-001143a055f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1GeometrySink
    {
        [PreserveSig] void SetFillMode(int fillMode);
        [PreserveSig] void UnusedSetSegmentFlags();
        [PreserveSig] void BeginFigure(GlassPoint startPoint, int figureBegin);
        [PreserveSig] void UnusedAddLines();
        [PreserveSig] void UnusedAddBeziers();
        [PreserveSig] void EndFigure(int figureEnd);
        [PreserveSig] int Close();
        [PreserveSig] void AddLine(GlassPoint point);
        [PreserveSig] void AddBezier(ref GlassBezier bezier);
        [PreserveSig] void AddQuadraticBezier(ref GlassQuadratic bezier);
        [PreserveSig] void UnusedAddQuadraticBeziers();
        [PreserveSig] void AddArc(ref GlassArc arc);
    }

    [ComImport, Guid("2cd9069d-12e2-11dc-9fed-001143a055f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1StrokeStyle
    {
        [PreserveSig] void UnusedGetFactory();
        [PreserveSig] int UnusedGetStartCap();
        [PreserveSig] int UnusedGetEndCap();
        [PreserveSig] int UnusedGetDashCap();
        [PreserveSig] float UnusedGetMiterLimit();
        [PreserveSig] int UnusedGetLineJoin();
        [PreserveSig] float UnusedGetDashOffset();
        [PreserveSig] int UnusedGetDashStyle();
        [PreserveSig] uint UnusedGetDashesCount();
        [PreserveSig] void UnusedGetDashes();
    }

    [ComImport, Guid("2cd906a7-12e2-11dc-9fed-001143a055f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1GradientStopCollection
    {
        [PreserveSig] void UnusedGetFactory();
        [PreserveSig] uint UnusedGetGradientStopCount();
        [PreserveSig] void UnusedGetGradientStops();
        [PreserveSig] int UnusedGetColorInterpolationGamma();
        [PreserveSig] int UnusedGetExtendMode();
    }

    [ComImport, Guid("483473d7-cd46-4f9d-9d3a-3112aa80159d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1Properties
    {
        [PreserveSig] uint UnusedGetPropertyCount();
        [PreserveSig] int UnusedGetPropertyName();
        [PreserveSig] uint UnusedGetPropertyNameLength();
        [PreserveSig] int UnusedGetType();
        [PreserveSig] uint UnusedGetPropertyIndex();
        [PreserveSig] int UnusedSetValueByName();
        [PreserveSig] int SetValue(uint index, int type, ref float value, uint dataSize);
        [PreserveSig] int UnusedGetValueByName();
        [PreserveSig] int UnusedGetValue();
        [PreserveSig] uint UnusedGetValueSize();
        [PreserveSig] int UnusedGetSubProperties();
    }

    [ComImport, Guid("28211a43-7d89-476f-8181-2d6159b220ad"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1Effect : ID2D1Properties
    {
        [PreserveSig] new uint UnusedGetPropertyCount();
        [PreserveSig] new int UnusedGetPropertyName();
        [PreserveSig] new uint UnusedGetPropertyNameLength();
        [PreserveSig] new int UnusedGetType();
        [PreserveSig] new uint UnusedGetPropertyIndex();
        [PreserveSig] new int UnusedSetValueByName();
        [PreserveSig] new int SetValue(uint index, int type, ref float value, uint dataSize);
        [PreserveSig] new int UnusedGetValueByName();
        [PreserveSig] new int UnusedGetValue();
        [PreserveSig] new uint UnusedGetValueSize();
        [PreserveSig] new int UnusedGetSubProperties();
        [PreserveSig] void SetInput(uint index, ID2D1Image image, int invalidate);
        [PreserveSig] int UnusedSetInputCount();
        [PreserveSig] void UnusedGetInput();
        [PreserveSig] uint UnusedGetInputCount();
        [PreserveSig] void GetOutput(out ID2D1Image image);
    }

    [ComImport, Guid("65019f75-8da2-497c-b32c-dfa34e48ede6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID2D1Image
    {
        [PreserveSig] void UnusedGetFactory();
    }

    [ComImport, Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDCompositionDevice
    {
        [PreserveSig] int Commit();
        [PreserveSig] int WaitForCommitCompletion();
        [PreserveSig] int UnusedGetFrameStatistics();
        [PreserveSig] int CreateTargetForHwnd(IntPtr hwnd, int topmost, out IDCompositionTarget target);
        [PreserveSig] int CreateVisual(out IDCompositionVisual visual);
        [PreserveSig] int UnusedCreateSurface();
        [PreserveSig] int UnusedCreateVirtualSurface();
        [PreserveSig] int UnusedCreateSurfaceFromHandle();
        [PreserveSig] int UnusedCreateSurfaceFromHwnd();
        [PreserveSig] int UnusedCreateTranslateTransform();
        [PreserveSig] int UnusedCreateScaleTransform();
        [PreserveSig] int UnusedCreateRotateTransform();
        [PreserveSig] int UnusedCreateSkewTransform();
        [PreserveSig] int UnusedCreateMatrixTransform();
        [PreserveSig] int UnusedCreateTransformGroup();
        [PreserveSig] int UnusedCreateTranslateTransform3D();
        [PreserveSig] int UnusedCreateScaleTransform3D();
        [PreserveSig] int UnusedCreateRotateTransform3D();
        [PreserveSig] int UnusedCreateMatrixTransform3D();
        [PreserveSig] int UnusedCreateTransform3DGroup();
        [PreserveSig] int UnusedCreateEffectGroup();
        [PreserveSig] int UnusedCreateRectangleClip();
        [PreserveSig] int UnusedCreateAnimation();
        [PreserveSig] int UnusedCheckDeviceState();
    }

    [ComImport, Guid("eacdd04c-117e-4e17-88f4-d1b12b0e3d89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDCompositionTarget
    {
        [PreserveSig] int SetRoot(IDCompositionVisual visual);
    }

    [ComImport, Guid("4d93059d-097b-4651-9a60-f0f25116e2f3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDCompositionVisual
    {
        [PreserveSig] int UnusedSetOffsetX();
        [PreserveSig] int UnusedSetOffsetX2();
        [PreserveSig] int UnusedSetOffsetY();
        [PreserveSig] int UnusedSetOffsetY2();
        [PreserveSig] int UnusedSetTransform();
        [PreserveSig] int UnusedSetTransform2();
        [PreserveSig] int UnusedSetTransformParent();
        [PreserveSig] int UnusedSetEffect();
        [PreserveSig] int UnusedSetBitmapInterpolationMode();
        [PreserveSig] int UnusedSetBorderMode();
        [PreserveSig] int UnusedSetClip();
        [PreserveSig] int UnusedSetClip2();
        [PreserveSig] int SetContent([MarshalAs(UnmanagedType.IUnknown)] object content);
        [PreserveSig] int UnusedAddVisual();
        [PreserveSig] int UnusedRemoveVisual();
        [PreserveSig] int UnusedRemoveAllVisuals();
        [PreserveSig] int UnusedSetCompositeMode();
    }
}
