using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Threading;
using SkiaSharp;
using Keys = System.Windows.Forms.Keys;

namespace CapriDesktop
{
    internal sealed class GlassHostWindow : Window
    {
        private readonly MainframeGlass scene;
        private readonly GlassSurface surface;
        private double zoom;

        internal GlassHostWindow(MainframeGlass scene, double zoom)
        {
            this.scene = scene;
            this.zoom = zoom;
            Title = "Capri Mainframe";
            NativeSurface.Register(this, NativeSurfaceRole.Mainframe);
            SystemDecorations = SystemDecorations.None;
            CanResize = false;
            ShowInTaskbar = true;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Focusable = true;
            surface = new GlassSurface(scene, () => this.zoom);
            Content = surface;
            Size();
            scene.Redraw = surface.Request;
            scene.Minimize = () => WindowState = WindowState.Minimized;
            scene.Stow = () => Hide();
            scene.Shown = () => this;
            surface.PointerMoved += (s, e) => scene.PointerMove(At(e));
            surface.PointerExited += (s, e) => scene.PointerLeave();
            surface.PointerPressed += Pressed;
            surface.PointerReleased += (s, e) => { if (e.InitialPressMouseButton == MouseButton.Left) scene.PointerUp(At(e)); };
            surface.PointerWheelChanged += Wheel;
            KeyDown += Down;
            TextInput += (s, e) => { if (!string.IsNullOrEmpty(e.Text)) foreach (char c in e.Text) scene.Char(c); };
        }

        internal double Zoom { get { return zoom; } }

        private void Size()
        {
            Width = MainframeGlass.WindowWidth * zoom;
            Height = MainframeGlass.WindowHeight * zoom;
        }

        internal void SetZoom(double value)
        {
            zoom = Math.Max(.6, Math.Min(2, value));
            Size();
            surface.Request();
        }

        private System.Drawing.PointF At(PointerEventArgs e)
        {
            Point p = e.GetPosition(surface);
            return new System.Drawing.PointF((float)(p.X / zoom), (float)(p.Y / zoom));
        }

        private void Pressed(object sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(surface).Properties.IsLeftButtonPressed)
            {
                if (e.GetCurrentPoint(surface).Properties.IsRightButtonPressed) scene.Key(Keys.Escape);
                return;
            }
            System.Drawing.PointF at = At(e);
            if (scene.Draggable(at)) { BeginMoveDrag(e); return; }
            scene.PointerDown(at, e.ClickCount == 2);
        }

        private void Wheel(object sender, PointerWheelEventArgs e)
        {
            if ((e.KeyModifiers & KeyModifiers.Control) != 0)
            {
                SetZoom(zoom + (e.Delta.Y > 0 ? .1 : -.1));
                e.Handled = true;
                return;
            }
            scene.Wheel((float)e.Delta.Y);
            e.Handled = true;
        }

        private void Down(object sender, KeyEventArgs e)
        {
            Keys code = Map(e.Key);
            if (code == Keys.None) return;
            if ((e.KeyModifiers & KeyModifiers.Control) != 0)
            {
                if (code == Keys.Oemplus || code == Keys.Add) { SetZoom(zoom + .1); e.Handled = true; return; }
                if (code == Keys.OemMinus || code == Keys.Subtract) { SetZoom(zoom - .1); e.Handled = true; return; }
                if (code == Keys.D0 || code == Keys.NumPad0) { SetZoom(1); e.Handled = true; return; }
            }
            Keys data = code;
            if ((e.KeyModifiers & KeyModifiers.Shift) != 0) data |= Keys.Shift;
            if ((e.KeyModifiers & KeyModifiers.Control) != 0) data |= Keys.Control;
            if ((e.KeyModifiers & KeyModifiers.Alt) != 0) data |= Keys.Alt;
            if (scene.Key(data)) e.Handled = true;
        }

        internal static Keys Map(Key key)
        {
            if (key >= Key.A && key <= Key.Z) return Keys.A + (key - Key.A);
            if (key >= Key.D0 && key <= Key.D9) return Keys.D0 + (key - Key.D0);
            if (key >= Key.NumPad0 && key <= Key.NumPad9) return Keys.NumPad0 + (key - Key.NumPad0);
            switch (key)
            {
                case Key.Back: return Keys.Back;
                case Key.Tab: return Keys.Tab;
                case Key.Enter: return Keys.Enter;
                case Key.Escape: return Keys.Escape;
                case Key.Space: return Keys.Space;
                case Key.PageUp: return Keys.PageUp;
                case Key.PageDown: return Keys.PageDown;
                case Key.End: return Keys.End;
                case Key.Home: return Keys.Home;
                case Key.Left: return Keys.Left;
                case Key.Up: return Keys.Up;
                case Key.Right: return Keys.Right;
                case Key.Down: return Keys.Down;
                case Key.Delete: return Keys.Delete;
                case Key.Add: return Keys.Add;
                case Key.Subtract: return Keys.Subtract;
                case Key.OemPlus: return Keys.Oemplus;
                case Key.OemMinus: return Keys.OemMinus;
                case Key.F1: return Keys.F1;
                default: return Keys.None;
            }
        }
    }

    internal sealed class GlassSurface : Control
    {
        private readonly MainframeGlass scene;
        private readonly Func<double> zoom;
        private SKPicture picture;
        private bool asked;
        private DispatcherTimer ambient;
        private Cursor hand;

        internal GlassSurface(MainframeGlass scene, Func<double> zoom)
        {
            this.scene = scene;
            this.zoom = zoom;
            ClipToBounds = false;
        }

        internal void Request()
        {
            if (asked) return;
            asked = true;
            TopLevel top = TopLevel.GetTopLevel(this);
            if (top != null) top.RequestAnimationFrame(delegate { Frame(); });
            else Dispatcher.UIThread.Post(Frame, DispatcherPriority.Render);
        }

        private void Frame()
        {
            asked = false;
            if (!IsVisible) return;
            double now = GlassClock.Now;
            Paint(now);
            IGlassScene s = scene;
            if (s.Moving(GlassClock.Now)) { Request(); return; }
            int fps = scene.Pace(GlassClock.Now);
            if (fps <= 0) return;
            if (ambient == null)
            {
                ambient = new DispatcherTimer();
                ambient.Tick += delegate { ambient.Stop(); Request(); };
            }
            ambient.Interval = TimeSpan.FromMilliseconds(1000.0 / fps);
            ambient.Stop();
            ambient.Start();
        }

        private void Paint(double now)
        {
            float z = (float)zoom();
            TopLevel top = TopLevel.GetTopLevel(this);
            float device = z * (float)(top == null ? 1 : top.RenderScaling);
            using (SKPictureRecorder recorder = new SKPictureRecorder())
            {
                SKCanvas canvas = recorder.BeginRecording(new SKRect(0, 0, MainframeGlass.WindowWidth * z, MainframeGlass.WindowHeight * z));
                using (GlassSkia g = new GlassSkia(canvas, MainframeGlass.WindowWidth, MainframeGlass.WindowHeight, z, device))
                {
                    try { ((IGlassScene)scene).Draw(g, now); }
                    catch (Exception error) { Brain.Log("glass", -1, error.GetType().Name + ": " + error.Message + " " + error.StackTrace); }
                }
                picture = recorder.EndRecording();
            }
            bool wantHand = scene.Ui.WantCursor != null;
            if (wantHand && hand == null) hand = new Cursor(StandardCursorType.Hand);
            Cursor = wantHand ? hand : null;
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            SKPicture shown = picture;
            if (shown == null) { Request(); return; }
            context.Custom(new GlassDraw(shown, new Rect(Bounds.Size)));
        }

        private sealed class GlassDraw : ICustomDrawOperation
        {
            private readonly SKPicture picture;

            internal GlassDraw(SKPicture picture, Rect bounds)
            {
                this.picture = picture;
                Bounds = bounds;
            }

            public Rect Bounds { get; }

            public void Dispose() { }

            public bool Equals(ICustomDrawOperation other) { return false; }

            public bool HitTest(Point p) { return true; }

            public void Render(ImmediateDrawingContext context)
            {
                ISkiaSharpApiLeaseFeature lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
                if (lease == null) return;
                using (ISkiaSharpApiLease l = lease.Lease())
                    l.SkCanvas.DrawPicture(picture);
            }
        }
    }
}
