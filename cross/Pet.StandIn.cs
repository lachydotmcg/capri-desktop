using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed partial class Body
    {
        internal double UnderLevel;
        internal int UnderSeed;
        private static readonly ConditionalWeakTable<Bitmap, CapriDesktop.Gdi.Bitmap> copies = new ConditionalWeakTable<Bitmap, CapriDesktop.Gdi.Bitmap>();

        internal static CapriDesktop.Gdi.Bitmap Copy(Bitmap art)
        {
            CapriDesktop.Gdi.Bitmap made;
            if (copies.TryGetValue(art, out made)) return made;
            using (MemoryStream stream = new MemoryStream())
            {
                art.Save(stream);
                stream.Position = 0;
                made = new CapriDesktop.Gdi.Bitmap(stream);
            }
            copies.AddOrUpdate(art, made);
            return made;
        }

        private void DrawUnder(DrawingContext context, Bitmap art, Clip shown, Rect place)
        {
            if (UnderLevel <= 0 || art == null) return;
            double scaling = VisualRoot is Avalonia.Controls.TopLevel top ? top.RenderScaling : 1;
            double reach = Shatter.UnderReach * place.Height / 384 + 2;
            int wide = Math.Max(1, (int)Math.Ceiling((place.Width + reach * 2) * scaling)), tall = Math.Max(1, (int)Math.Ceiling(place.Height * scaling));
            CapriDesktop.Gdi.Bitmap strip = Copy(art);
            int width = strip.Width / Math.Max(1, shown.Count);
            CapriDesktop.Gdi.Bitmap under = new CapriDesktop.Gdi.Bitmap(wide, tall);
            using (CapriDesktop.Gdi.Graphics graphics = CapriDesktop.Gdi.Graphics.FromImage(under))
            {
                graphics.Clear(System.Drawing.Color.Transparent);
                Shatter.Under(graphics, strip, new System.Drawing.Rectangle(Cell * width, 0, width, strip.Height), new System.Drawing.RectangleF((float)(reach * scaling), 0, (float)(place.Width * scaling), (float)(place.Height * scaling)), UnderLevel, UnderSeed);
            }
            context.Custom(new UnderDraw(under, new Rect(place.X - reach, place.Y, place.Width + reach * 2, place.Height)));
        }

        private sealed class UnderDraw : ICustomDrawOperation
        {
            private readonly SKImage image;
            internal UnderDraw(CapriDesktop.Gdi.Bitmap under, Rect bounds)
            {
                image = SKImage.FromPixelCopy(under.Picture.Info, under.Picture.GetPixels(), under.Picture.RowBytes);
                under.Dispose();
                Bounds = bounds;
            }
            public Rect Bounds { get; }
            public void Dispose() { image.Dispose(); }
            public bool Equals(ICustomDrawOperation other) { return false; }
            public bool HitTest(Point p) { return false; }
            public void Render(ImmediateDrawingContext context)
            {
                ISkiaSharpApiLeaseFeature lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
                if (lease == null || image == null) return;
                using (ISkiaSharpApiLease l = lease.Lease())
                using (SKPaint paint = new SKPaint { FilterQuality = SKFilterQuality.Low })
                    l.SkCanvas.DrawImage(image, new SKRect((float)Bounds.X, (float)Bounds.Y, (float)Bounds.Right, (float)Bounds.Bottom), paint);
            }
        }
    }

    internal sealed partial class Pet
    {
        private static readonly Dictionary<string, double[]> StandIns = new Dictionary<string, double[]>
        {
            { "glitch", new[] { 0.5, 1.0, 0.8, 1.0, 0.6, 0.9, 0.5, 0.7, 0.3, 0.1 } },
            { "arrive", new[] { 1.0, 1.0, 1.0, 1.0, 1.0, 0.9, 0.8, 0.9, 0.7, 0.6, 0.45, 0.3, 0.15, 0.05 } },
            { "leave", new[] { 0.1, 0.3, 0.5, 0.7, 0.9, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0 } },
            { "wake", new[] { 1.0, 0.9, 1.0, 0.8, 0.9, 0.7, 0.8, 0.6, 0.5, 0.4, 0.3, 0.2, 0.1 } },
            { "grin", new[] { 0.6, 0.3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 } },
            { "blink", new[] { 0.0 } },
            { "blink_glitch", new[] { 0.3, 0.5, 0.3, 0.1 } },
            { "mouth", new[] { 0.0 } }
        };
        private double underFrom;
        private int underSeed;

        internal static double UnderLevel(Clip of, int cell)
        {
            double[] levels;
            if (of == null || !StandIns.TryGetValue(of.Title, out levels)) return 0;
            return levels[Math.Max(0, cell) % levels.Length];
        }

        private bool StandsIn(Clip shown)
        {
            if (shown == null || shown == idle || idle.Old || !StandIns.ContainsKey(shown.Title)) return false;
            return !SkinShips(shown.Title);
        }

        private int UnderCell(double now) { return GlassMotion.Effective != GlassMotionMode.Off ? (int)(Math.Max(0, now - underFrom) * idle.Fps) % idle.Count : 0; }

        private void StandInPlay(Clip from, double fromStart, Clip next)
        {
            bool under = StandsIn(from);
            if (StandsIn(next) && !under)
            {
                double loop = idle.Count / idle.Fps;
                underFrom = from == idle && fromStart <= clipStart ? clipStart - (clipStart - fromStart) % loop : clipStart;
                underSeed = random.Next(1 << 20);
            }
            else if (next == idle && under) clipStart = underFrom;
        }

        private void StandIn(ref Clip shown, ref int cell, double now)
        {
            body.UnderLevel = 0;
            if (!StandsIn(shown)) return;
            double level = UnderLevel(shown, cell);
            body.UnderLevel = level;
            body.UnderSeed = underSeed * 16 + cell;
            shown = idle;
            cell = UnderCell(now);
        }

        internal void StandInChecks(List<string> checks)
        {
            if (idle.Old || SkinFolder != null) { checks.Add("LIMIT her glitch on her artist's standing set needs her own standing art"); return; }
            Clip was = clip;
            double wasStart = clipStart;
            try
            {
                Play(idle);
                Play(glitch);
                Clip shown = glitch;
                int cell = 1;
                StandIn(ref shown, ref cell, Now);
                if (shown != idle || body.UnderLevel != 1.0 || !StandsIn(arrive) || !StandsIn(leave) || StandsIn(idle) || StandsIn(perch)) throw new Exception("Her glitch didn't stand in on her own standing loop.");
                double under = underFrom;
                Play(idle);
                if (clipStart != under) throw new Exception("Her standing loop didn't pick up where it was after a glitch.");
                body.Shown = idle;
                body.Cell = 0;
                body.UnderLevel = 1;
                body.UnderSeed = 7;
                Rect place = body.Place(idle);
                PixelSize size = new PixelSize(Math.Max(1, (int)Math.Ceiling(body.Bounds.Width)), Math.Max(1, (int)Math.Ceiling(body.Bounds.Height)));
                int tinted = 0;
                using (RenderTargetBitmap shot = new RenderTargetBitmap(size))
                using (MemoryStream stream = new MemoryStream())
                {
                    shot.Render(body);
                    shot.Save(stream);
                    stream.Position = 0;
                    using (CapriDesktop.Gdi.Bitmap seen = new CapriDesktop.Gdi.Bitmap(stream))
                        for (int y = 0; y < seen.Height; y += 3)
                            for (int x = 0; x < seen.Width; x += 3)
                            {
                                System.Drawing.Color c = seen.GetPixel(x, y);
                                if (c.A > 40 && (c.G > c.R + 60 && c.G > c.B || c.B > c.G + 60 && c.R > c.G)) tinted++;
                            }
                }
                if (tinted < 5) throw new Exception("Her glitch's mint and violet underlay didn't draw under her: " + tinted + " tinted pixels.");
            }
            finally
            {
                body.UnderLevel = 0;
                clip = was;
                clipStart = wasStart;
            }
            checks.Add("PASS her glitch on her artist's standing set on Linux: glitch, arrive, leave, wake and grin stand in on her own loop with Windows' mint and violet underlay, and the loop picks up where it was");
        }
    }
}
