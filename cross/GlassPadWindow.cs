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

namespace CapriDesktop
{
    internal sealed class GlassPad : Window
    {
        private static GlassPad open;
        private readonly GlassPadView view;
        private readonly PadSurface surface;
        private readonly DispatcherTimer pulse;
        private string downId;

        private GlassPad(GlassPadView view)
        {
            this.view = view;
            Title = "Capri Neoni Pad";
            NativeSurface.Register(this, NativeSurfaceRole.Mainframe);
            SystemDecorations = SystemDecorations.None;
            CanResize = false;
            ShowInTaskbar = false;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Focusable = true;
            Width = GlassPadView.Wide;
            Height = GlassPadView.High;
            surface = new PadSurface(view);
            Content = surface;
            view.OnClose = Close;
            surface.PointerMoved += (s, e) => { view.Hover(At(e)); surface.Request(); };
            surface.PointerExited += (s, e) => { view.Hover(new System.Drawing.PointF(-10000, -10000)); surface.Request(); };
            surface.PointerPressed += Pressed;
            surface.PointerReleased += Released;
            KeyDown += (s, e) => { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
            pulse = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            pulse.Tick += delegate { if (IsVisible && !view.Moving(GlassClock.Now)) surface.Request(); };
            Closed += delegate
            {
                pulse.Stop();
                surface.Dead = true;
                if (open == this) open = null;
                view.OnChanged?.Invoke();
            };
        }

        private System.Drawing.PointF At(PointerEventArgs e)
        {
            Point p = e.GetPosition(surface);
            return new System.Drawing.PointF((float)p.X, (float)p.Y);
        }

        private void Pressed(object sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(surface).Properties.IsLeftButtonPressed) return;
            System.Drawing.PointF at = At(e);
            if (view.Dragging(at)) { BeginMoveDrag(e); return; }
            downId = view.HitAt(at);
        }

        private void Released(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left) return;
            string up = view.HitAt(At(e)), hit = downId;
            downId = null;
            if (hit != null && hit == up) view.Trigger(hit);
            surface.Request();
        }

        internal static void Poke()
        {
            GlassPad win = open;
            if (win != null) Dispatcher.UIThread.Post(() => win.surface.Request());
        }

        internal static void Open(PointsShop shop, CapriCare care, Func<int, string> onTreat, Action onChanged, Action<string, string> onReact = null, Action onChat = null)
        {
            if (open != null)
            {
                open.Activate();
                open.surface.Request();
                return;
            }
            GlassPadView view = new GlassPadView(shop, care) { OnTreat = onTreat, OnChanged = onChanged, OnReact = onReact, OnChat = onChat };
            GlassPad win = new GlassPad(view);
            open = win;
            win.Show();
            win.Activate();
            win.pulse.Start();
            win.surface.Request();
        }

        private sealed class PadSurface : Control
        {
            private readonly GlassPadView view;
            private SKPicture picture;
            private bool asked;
            private DispatcherTimer ambient;
            internal bool Dead;

            internal PadSurface(GlassPadView view) { this.view = view; ClipToBounds = false; }

            internal void Request()
            {
                if (asked || Dead) return;
                TopLevel top = TopLevel.GetTopLevel(this);
                if (top == null) return;
                asked = true;
                top.RequestAnimationFrame(delegate { Frame(); });
            }

            private void Frame()
            {
                asked = false;
                if (Dead || !IsEffectivelyVisible) { ambient?.Stop(); return; }
                Paint(GlassClock.Now);
                if (view.Moving(GlassClock.Now)) { Request(); return; }
                int fps = view.Pace(GlassClock.Now);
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
                TopLevel top = TopLevel.GetTopLevel(this);
                float device = (float)(top == null ? 1 : top.RenderScaling);
                using (SKPictureRecorder recorder = new SKPictureRecorder())
                {
                    SKCanvas canvas = recorder.BeginRecording(new SKRect(0, 0, GlassPadView.Wide, GlassPadView.High));
                    using (GlassSkia g = new GlassSkia(canvas, GlassPadView.Wide, GlassPadView.High, 1, device))
                    {
                        try { view.Draw(g, now); }
                        catch (Exception error) { Brain.Log("pad", -1, error.GetType().Name + ": " + error.Message + " " + error.StackTrace); }
                    }
                    picture = recorder.EndRecording();
                }
                InvalidateVisual();
            }

            public override void Render(DrawingContext context)
            {
                SKPicture shown = picture;
                if (shown == null) { Request(); return; }
                context.Custom(new PadDraw(shown, new Rect(Bounds.Size)));
            }

            private sealed class PadDraw : ICustomDrawOperation
            {
                private readonly SKPicture picture;
                internal PadDraw(SKPicture picture, Rect bounds) { this.picture = picture; Bounds = bounds; }
                public Rect Bounds { get; }
                public void Dispose() { }
                public bool Equals(ICustomDrawOperation other) { return false; }
                public bool HitTest(Point p) { return true; }
                public void Render(ImmediateDrawingContext context)
                {
                    ISkiaSharpApiLeaseFeature lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
                    if (lease == null) return;
                    using (ISkiaSharpApiLease l = lease.Lease()) l.SkCanvas.DrawPicture(picture);
                }
            }
        }
    }
}
