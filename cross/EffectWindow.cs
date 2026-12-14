using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed class EffectWindow : Window
    {
        private readonly EffectSurface surface = new EffectSurface();
        private bool through, clicks;
        internal Action Clicked;

        internal EffectWindow(string title)
        {
            Title = title;
            SystemDecorations = SystemDecorations.None;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            Topmost = true;
            ShowActivated = false;
            ShowInTaskbar = false;
            CanResize = false;
            Focusable = false;
            Content = surface;
            surface.PointerPressed += delegate { if (clicks) Program.Guard(delegate { Action click = Clicked; if (click != null) click(); }); };
            Opened += delegate { ClickThrough(); };
        }

        internal bool Through { get { return through; } }
        internal int Shown { get; private set; }

        internal bool TakesClicks
        {
            get { return clicks; }
            set
            {
                if (clicks == value) return;
                clicks = value;
                if (!X11Through.Ready || !IsVisible) return;
                try { X11Through.Through(this, !value); through = !value; }
                catch (InvalidOperationException) { }
            }
        }

        private void ClickThrough()
        {
            if (clicks || through || !X11Through.Ready) return;
            try { X11Through.Through(this, true); through = true; }
            catch (InvalidOperationException) { }
        }

        internal void Present(CapriDesktop.Gdi.Bitmap frame, System.Drawing.Point at)
        {
            if (frame == null || frame.Picture == null) { if (frame != null) frame.Dispose(); return; }
            PixelPoint place = new PixelPoint(at.X, at.Y);
            double scaling = Screens.ScreenFromPoint(place) is Screen screen ? screen.Scaling : 1;
            surface.Set(frame);
            Width = Math.Max(1, frame.Width / scaling);
            Height = Math.Max(1, frame.Height / scaling);
            if (Position != place) Position = place;
            if (!IsVisible) Show();
            if (Position != place) Position = place;
            ClickThrough();
            Shown++;
        }

        internal void Wipe()
        {
            if (IsVisible) Hide();
            surface.Set(null);
        }

        private sealed class EffectSurface : Control
        {
            private CapriDesktop.Gdi.Bitmap frame;

            internal void Set(CapriDesktop.Gdi.Bitmap next)
            {
                CapriDesktop.Gdi.Bitmap was = frame;
                frame = next;
                if (was != null && was != next) was.Dispose();
                InvalidateVisual();
            }

            public override void Render(DrawingContext context)
            {
                CapriDesktop.Gdi.Bitmap shown = frame;
                if (shown == null || shown.Picture == null) return;
                context.Custom(new EffectDraw(SKImage.FromPixelCopy(shown.Picture.Info, shown.Picture.GetPixels(), shown.Picture.RowBytes), new Rect(Bounds.Size)));
            }

            private sealed class EffectDraw : ICustomDrawOperation
            {
                private readonly SKImage image;
                internal EffectDraw(SKImage image, Rect bounds) { this.image = image; Bounds = bounds; }
                public Rect Bounds { get; }
                public void Dispose() { image.Dispose(); }
                public bool Equals(ICustomDrawOperation other) { return false; }
                public bool HitTest(Point p) { return false; }
                public void Render(ImmediateDrawingContext context)
                {
                    ISkiaSharpApiLeaseFeature lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
                    if (lease == null || image == null) return;
                    using (ISkiaSharpApiLease l = lease.Lease())
                    using (SKPaint paint = new SKPaint { FilterQuality = SKFilterQuality.Medium })
                        l.SkCanvas.DrawImage(image, new SKRect(0, 0, (float)Bounds.Width, (float)Bounds.Height), paint);
                }
            }
        }
    }
}
