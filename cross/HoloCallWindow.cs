using System;
using System.Drawing;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Threading;
using SkiaSharp;
using Color = System.Drawing.Color;

namespace CapriDesktop
{
    internal enum HoloCallSize { Compact, Full, Room }

    internal sealed class HoloCallWindow : Window
    {
        internal const float Wide = 438, High = 268, RoomWide = 640, RoomHigh = 400;
        private static readonly GlassFont button = new GlassFont(GlassFace.Rajdhani, 700, 13, .14f, 16, true);
        private static readonly GlassFont note = new GlassFont(GlassFace.Mono, 500, 11, .04f, 14, false);
        private static readonly Color red = Color.FromArgb(255, 95, 88), cyan = Color.FromArgb(94, 240, 246), ink = Color.FromArgb(238, 241, 246), stage = Color.FromArgb(11, 10, 17);
        private readonly GlassCapri portrait = new GlassCapri();
        private readonly CallSurface surface;
        private readonly DispatcherTimer pulse;
        private PointF mouse = new PointF(-1000, -1000);
        private string down;
        internal Func<string> Status = delegate { return "ON CALL"; };
        internal Func<bool> Live = delegate { return true; };
        internal Func<TimeSpan?> Clock = delegate { return null; };
        internal Func<SKImage> Backdrop = delegate { return null; };
        internal Func<string> Note = delegate { return null; };
        internal Action EndPressed = delegate { }, SizePressed = delegate { };

        internal HoloCallSize Size { get; private set; }

        internal HoloCallWindow(HoloCallSize size, Func<HoloCallView> live)
        {
            Size = size;
            portrait.Live = live;
            Title = size == HoloCallSize.Room ? "Capri Room" : size == HoloCallSize.Full ? "Capri full size" : "Capri Holocall";
            NativeSurface.Register(this, NativeSurfaceRole.Mainframe);
            SystemDecorations = SystemDecorations.None;
            CanResize = false;
            ShowInTaskbar = false;
            Topmost = true;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            Focusable = true;
            Layout(size);
            surface = new CallSurface(this);
            Content = surface;
            surface.PointerMoved += (s, e) => { mouse = At(e); surface.Request(); };
            surface.PointerExited += (s, e) => { mouse = new PointF(-1000, -1000); surface.Request(); };
            surface.PointerPressed += Pressed;
            surface.PointerReleased += Released;
            KeyDown += (s, e) => { if (e.Key == Key.Escape) { EndPressed(); e.Handled = true; } };
            pulse = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(size == HoloCallSize.Room ? 66 : 250) };
            pulse.Tick += delegate { if (IsVisible) surface.Request(); };
            Opened += delegate { Place(); pulse.Start(); surface.Request(); };
            Closed += delegate { pulse.Stop(); surface.Dead = true; portrait.Dispose(); };
        }

        internal void Resize(HoloCallSize size)
        {
            Size = size;
            Title = size == HoloCallSize.Full ? "Capri full size" : "Capri Holocall";
            Layout(size);
            Place();
            surface.Request();
        }

        private float Zoom { get { return Size == HoloCallSize.Full ? 2 : 1; } }

        private float LogicalWide { get { return Size == HoloCallSize.Room ? RoomWide : Wide; } }

        private float LogicalHigh { get { return Size == HoloCallSize.Room ? RoomHigh : High; } }

        private void Layout(HoloCallSize size)
        {
            Width = (size == HoloCallSize.Room ? RoomWide : Wide) * (size == HoloCallSize.Full ? 2 : 1);
            Height = (size == HoloCallSize.Room ? RoomHigh : High) * (size == HoloCallSize.Full ? 2 : 1);
        }

        private void Place()
        {
            Screen screen = Screens.Primary;
            if (screen == null) return;
            PixelRect area = screen.WorkingArea;
            double scale = screen.Scaling;
            int w = (int)(Width * scale), h = (int)(Height * scale);
            Position = Size == HoloCallSize.Compact ? new PixelPoint(area.Right - w - (int)(24 * scale), area.Bottom - h - (int)(24 * scale))
                : new PixelPoint(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2);
        }

        private RectangleF PortraitBox { get { return Size == HoloCallSize.Room ? new RectangleF(RoomWide - 241 - 12, RoomHigh - 121 - 60, 241, 121) : new RectangleF(0, 0, 438, 220); } }

        private RectangleF SizeBox { get { return new RectangleF(0, LogicalHigh - 40, LogicalWide / 2 - 6, 32); } }

        private RectangleF EndBox { get { return new RectangleF(LogicalWide / 2 + 6, LogicalHigh - 40, LogicalWide / 2 - 6, 32); } }

        private PointF At(PointerEventArgs e)
        {
            Avalonia.Point p = e.GetPosition(surface);
            return new PointF((float)(p.X / Zoom), (float)(p.Y / Zoom));
        }

        internal string HitAt(PointF at)
        {
            if (EndBox.Contains(at)) return "end";
            if (Size != HoloCallSize.Room && SizeBox.Contains(at)) return "size";
            return null;
        }

        private void Pressed(object sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(surface).Properties.IsLeftButtonPressed) return;
            PointF at = At(e);
            down = HitAt(at);
            if (down == null) BeginMoveDrag(e);
        }

        private void Released(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left) return;
            string hit = down;
            down = null;
            if (hit == null || hit != HitAt(At(e))) return;
            if (hit == "end") EndPressed(); else SizePressed();
        }

        private void Draw(SKCanvas canvas, GlassCanvas g, double now)
        {
            float w = LogicalWide, h = LogicalHigh;
            g.Fill(new RectangleF(0, 0, w, h), stage);
            SKImage back = Size == HoloCallSize.Room ? Backdrop() : null;
            if (back != null)
            {
                canvas.Save();
                canvas.SetMatrix(SKMatrix.CreateScale(Zoom, Zoom));
                canvas.ClipRect(new SKRect(0, 0, w, h - 48));
                using (SKPaint paint = new SKPaint { FilterQuality = SKFilterQuality.Medium })
                    canvas.DrawImage(back, Cover(back.Width, back.Height, w, h - 48), paint);
                canvas.Restore();
            }
            else if (Size == HoloCallSize.Room)
                g.Text(Note() ?? "OPENING YOUR WEBCAM", note, Color.FromArgb(178, 188, 204), new RectangleF(16, 16, w - 32, 60), GlassAlign.Left, 3, true);
            portrait.CallStatus = Status();
            portrait.CallStatusLive = Live();
            portrait.CallClock = Clock();
            RectangleF box = PortraitBox;
            g.Save();
            g.Translate(box.X, box.Y);
            if (box.Width != 438) g.ScaleAt(box.Width / 438f, box.Height / 220f, 0, 0);
            portrait.Draw(g, new RectangleF(0, 0, 438, 220), GlassCapriCrop.Portrait, null, now);
            g.Restore();
            if (Size != HoloCallSize.Room) Button(g, SizeBox, Size == HoloCallSize.Full ? "SMALL" : "FULL SIZE", cyan, "size");
            Button(g, EndBox, Size == HoloCallSize.Room ? "LEAVE ROOM" : "END HOLOCALL", red, "end");
        }

        private void Button(GlassCanvas g, RectangleF box, string text, Color colour, string id)
        {
            bool hot = box.Contains(mouse);
            g.Fill(box, Color.FromArgb(hot ? 46 : 22, colour));
            g.Inset(box, Color.FromArgb(hot ? 230 : 150, colour), 1);
            g.Text(text, button, hot ? ink : colour, new RectangleF(box.X, box.Y + 8, box.Width, box.Height - 8), GlassAlign.Center, 1, true);
        }

        private static SKRect Cover(float sw, float sh, float w, float h)
        {
            float scale = Math.Max(w / sw, h / sh);
            float dw = sw * scale, dh = sh * scale;
            return new SKRect((w - dw) / 2, (h - dh) / 2, (w - dw) / 2 + dw, (h - dh) / 2 + dh);
        }

        private sealed class CallSurface : Control
        {
            private readonly HoloCallWindow owner;
            private SKPicture picture;
            private bool asked;
            internal bool Dead;

            internal CallSurface(HoloCallWindow owner) { this.owner = owner; ClipToBounds = true; }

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
                if (Dead || !IsEffectivelyVisible) return;
                double now = GlassClock.Now;
                Paint(now);
                if (owner.portrait.Moving(now)) Request();
            }

            private void Paint(double now)
            {
                float z = owner.Zoom, device = z * (float)owner.RenderScaling;
                float w = owner.LogicalWide, h = owner.LogicalHigh;
                using (SKPictureRecorder recorder = new SKPictureRecorder())
                {
                    SKCanvas canvas = recorder.BeginRecording(new SKRect(0, 0, w * device, h * device));
                    using (GlassSkia g = new GlassSkia(canvas, w, h, z, device))
                    {
                        try { owner.Draw(canvas, g, now); }
                        catch (Exception error) { Brain.Log("holocall", -1, error.GetType().Name + ": " + error.Message + " " + error.StackTrace); }
                    }
                    picture = recorder.EndRecording();
                }
                InvalidateVisual();
            }

            public override void Render(DrawingContext context)
            {
                SKPicture shown = picture;
                if (shown == null) { Request(); return; }
                context.Custom(new CallDraw(shown, new Rect(Bounds.Size)));
            }

            private sealed class CallDraw : ICustomDrawOperation
            {
                private readonly SKPicture picture;
                internal CallDraw(SKPicture picture, Rect bounds) { this.picture = picture; Bounds = bounds; }
                public Rect Bounds { get; }
                public void Dispose() { }
                public bool Equals(ICustomDrawOperation other) { return false; }
                public bool HitTest(Avalonia.Point p) { return true; }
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
