using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using CapriDesktop.Gdi;
using SkiaSharp;

namespace CapriDesktop
{
    internal interface ICapriIntro
    {
        double Seconds { get; }
        void Begin(Bitmap desktop, Rectangle screen, Rectangle her);
        void Draw(Graphics graphics, Rectangle screen, Rectangle her, double at);
    }

    internal sealed partial class ArtFrame
    {
        internal Bitmap Picture { get; private set; }

        internal static unsafe ArtFrame Load(string id, int frame, Size size, Rectangle part)
        {
            if (size.Width <= 0 || size.Height <= 0) return null;
            part = Rectangle.Intersect(part, new Rectangle(Point.Empty, size));
            if (part.Width <= 0 || part.Height <= 0) return null;
            using (Stream resource = id == Intros.Holocall ? HoloOpening.OpenFrame(frame) : typeof(ArtFrame).Assembly.GetManifestResourceStream(ArtIntro.Resource(id, frame)))
            {
                if (resource == null) return null;
                using (SKBitmap decoded = SKBitmap.Decode(resource))
                {
                    if (decoded == null) throw new InvalidDataException(id + " frame " + frame + " didn't decode.");
                    Rectangle drawn = new Rectangle(Point.Empty, size);
                    if (decoded.Width != ArtIntro.ArtWide || decoded.Height != ArtIntro.ArtHigh)
                    {
                        drawn = ArtIntro.Cut(id, new Rectangle(Point.Empty, size));
                        part = Rectangle.Intersect(part, drawn);
                        if (part.Width <= 0 || part.Height <= 0) throw new InvalidDataException(id + " frame " + frame + " has nothing in " + part + ".");
                    }
                    SKBitmap made = new SKBitmap(part.Width, part.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
                    using (SKCanvas canvas = new SKCanvas(made))
                    using (SKPaint paint = new SKPaint { FilterQuality = drawn.Width < decoded.Width ? SKFilterQuality.Medium : SKFilterQuality.High, IsAntialias = true })
                    {
                        canvas.Clear(SKColors.Transparent);
                        canvas.DrawBitmap(decoded, new SKRect(0, 0, decoded.Width, decoded.Height), new SKRect(drawn.X - part.X, drawn.Y - part.Y, drawn.Right - part.X, drawn.Bottom - part.Y), paint);
                    }
                    if (id == Intros.Holocall) ClearBlack((byte*)made.GetPixels(), made.Width, made.Height, made.RowBytes);
                    return new ArtFrame { Picture = new Bitmap(made) };
                }
            }
        }

        public void Dispose()
        {
            if (Picture != null) Picture.Dispose();
            Picture = null;
        }
    }

    internal sealed partial class DoorIntro
    {
        internal static Func<List<Rectangle>> Screens = delegate { return new List<Rectangle>(); };
        internal static Func<List<Rectangle>> WorkAreas = delegate { return new List<Rectangle>(); };
        private DispatcherTimer popupBeat;

        private sealed class Popup : Window
        {
            internal double Born, Closes, Rate, Phase;
            internal bool Hard, Open;
            private readonly PopupFace face;

            internal Popup(Bitmap picture, Rectangle at, string word)
            {
                Title = "Capri door";
                SystemDecorations = SystemDecorations.None;
                Background = Brushes.Transparent;
                TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
                Topmost = true;
                ShowActivated = false;
                ShowInTaskbar = false;
                CanResize = false;
                Focusable = false;
                face = new PopupFace(picture, word);
                Content = face;
                Position = new Avalonia.PixelPoint(at.X, at.Y);
                Avalonia.Platform.Screen spot = Screens.ScreenFromPoint(Position);
                double scaling = spot == null ? 1 : spot.Scaling;
                Width = at.Width / scaling;
                Height = at.Height / scaling;
                Opened += delegate { if (X11Through.Ready) { try { X11Through.Through(this, true); } catch (InvalidOperationException) { } } };
            }

            internal double Shown { set { face.Opacity = value; } }

            private sealed class PopupFace : Control
            {
                private readonly Avalonia.Media.Imaging.Bitmap art;
                private readonly string title;

                internal PopupFace(Bitmap picture, string word)
                {
                    title = word;
                    if (picture == null) return;
                    using (MemoryStream png = new MemoryStream())
                    {
                        picture.Save(png, ImageFormat.Png);
                        png.Position = 0;
                        art = new Avalonia.Media.Imaging.Bitmap(png);
                    }
                }

                public override void Render(DrawingContext g)
                {
                    double wide = Bounds.Width, high = Bounds.Height, bar = Math.Max(14, high / 9);
                    IBrush red = new SolidColorBrush(Avalonia.Media.Color.FromRgb(Alert.R, Alert.G, Alert.B));
                    g.DrawRectangle(Brushes.Black, null, new Avalonia.Rect(0, 0, wide, high));
                    if (art != null) g.DrawImage(art, new Avalonia.Rect(2, bar, Math.Max(1, wide - 4), Math.Max(1, high - bar - 2)));
                    Typeface mono = new Typeface(new FontFamily("monospace"), Avalonia.Media.FontStyle.Normal, FontWeight.Bold);
                    double size = Math.Max(8, bar * 0.62);
                    FormattedText name = new FormattedText(title, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, mono, size, red);
                    g.DrawText(name, new Avalonia.Point(5, (bar - name.Height) / 2));
                    FormattedText cross = new FormattedText("x", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, mono, size, red);
                    g.DrawText(cross, new Avalonia.Point(wide - bar, (bar - cross.Height) / 2));
                    g.DrawRectangle(null, new Avalonia.Media.Pen(red, 2), new Avalonia.Rect(1, 1, wide - 2, high - 2));
                    g.DrawLine(new Avalonia.Media.Pen(red, 1), new Avalonia.Point(2, bar - 1), new Avalonia.Point(wide - 3, bar - 1));
                }
            }
        }

        private void StartPopups(Rectangle screen, Rectangle her)
        {
            EndPopups();
            try
            {
                if (popupArt.Count == 0) foreach (string word in new[] { "ALERT", "DANGER", "WARNING" }) popupArt.Add(Panel(word));
                Rectangle doorScreen = DoorScreen(screen);
                float tall = Math.Max(60f, her.Height - 6);
                float doorWide = tall * PillWide * 1.1f, doorTall = tall * Circle * 2.2f;
                Rectangle keepOff = Rectangle.Round(new RectangleF(doorScreen.X + her.X + her.Width / 2f - doorWide / 2, doorScreen.Y + her.Y + her.Height / 2f - doorTall / 2, doorWide, doorTall));
                List<Rectangle> areas = WorkAreas();
                if (areas.Count == 0) return;
                Random luck = new Random();
                int many = PopupsPerScreen * areas.Count;
                List<double> times = new List<double>();
                for (int one = 0; one < many; one++) times.Add(0.4 + (Built - 0.8) * Math.Sqrt(luck.NextDouble()));
                times.Sort();
                for (int one = 0; one < many; one++)
                {
                    Rectangle area = areas[one % areas.Count];
                    Bitmap art = popupArt[luck.Next(popupArt.Count)];
                    int wide = (int)(area.Width * (0.11 + luck.NextDouble() * 0.1));
                    int bar = Math.Max(14, wide / 14);
                    int high = (int)(wide * (double)art.Height / art.Width) + bar + 2;
                    Rectangle at = Rectangle.Empty;
                    for (int tries = 0; tries < 24; tries++)
                    {
                        at = new Rectangle(area.X + luck.Next(Math.Max(1, area.Width - wide)), area.Y + luck.Next(Math.Max(1, area.Height - high)), wide, high);
                        if (!at.IntersectsWith(keepOff)) break;
                    }
                    if (at.IntersectsWith(keepOff)) continue;
                    Popup popup = new Popup(art, at, Alerts[luck.Next(Alerts.Length)]);
                    popup.Born = times[one];
                    popup.Closes = Built + luck.NextDouble() * (Opened - Built - 0.3);
                    popup.Rate = 4 + luck.NextDouble() * 8;
                    popup.Phase = luck.NextDouble() * Math.PI * 2;
                    popup.Hard = luck.Next(2) == 0;
                    popups.Add(popup);
                }
                popupClock.Restart();
                popupBeat = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
                popupBeat.Tick += delegate { PopupFrame(); };
                popupBeat.Start();
            }
            catch (Exception error) { Brain.Log("door intro", -1, error.Message); EndPopups(); }
        }

        internal int PopupsMade { get { return popups.Count; } }
        internal int PopupsOpen { get { int open = 0; foreach (Popup popup in popups) if (popup.Open && popup.IsVisible) open++; return open; } }

        private void PopupFrame()
        {
            double at = popupClock.Elapsed.TotalSeconds;
            if (at >= Length) { EndPopups(); return; }
            try
            {
                foreach (Popup popup in popups)
                {
                    if (popup.Open && !popup.IsVisible) continue;
                    if (at >= popup.Closes) { if (popup.IsVisible) popup.Close(); popup.Open = true; continue; }
                    if (at < popup.Born) continue;
                    if (!popup.Open) { popup.Open = true; popup.Show(); }
                    double turn = Math.Sin(at * popup.Rate + popup.Phase);
                    popup.Shown = popup.Hard ? (turn > 0 ? 1 : 0.3) : 0.45 + 0.55 * (0.5 + 0.5 * turn);
                }
            }
            catch (Exception error) { Brain.Log("door intro", -1, error.Message); EndPopups(); }
        }

        private void EndPopups()
        {
            if (popupBeat != null) { popupBeat.Stop(); popupBeat = null; }
            foreach (Popup popup in popups)
                try { if (popup.IsVisible) popup.Close(); }
                catch (InvalidOperationException error) { Brain.Log("door intro", -1, error.Message); }
            popups.Clear();
        }

        private static Rectangle DoorScreen(Rectangle screen)
        {
            List<Rectangle> all = Screens();
            foreach (Rectangle one in all) if (one.Size == screen.Size) return one;
            return all.Count > 0 ? all[0] : screen;
        }
    }

    internal sealed class IntroScreen
    {
        private readonly ICapriIntro intro;
        private readonly Rectangle her, whole, bounds;
        private readonly Point offset;
        private readonly double length;
        private readonly Action finished, waiting;
        private readonly ArtIntro art;
        private readonly System.Diagnostics.Stopwatch ran = new System.Diagnostics.Stopwatch();
        private readonly DispatcherTimer beat = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        private EffectWindow window;
        private bool over, drawn;
        private double playhead, lastWall, waited;
        internal int Frames;

        internal IntroScreen(ICapriIntro mod, Rectangle screen, Rectangle body, double seconds, Action done, Action wait)
        {
            intro = mod;
            art = mod as ArtIntro;
            her = body;
            length = seconds;
            finished = done;
            waiting = wait;
            whole = new Rectangle(0, 0, screen.Width, screen.Height);
            Rectangle area = art == null ? whole : Rectangle.Intersect(ArtIntro.Cut(art.Id, whole), whole);
            if (area.Width <= 0 || area.Height <= 0) area = whole;
            offset = area.Location;
            bounds = new Rectangle(screen.X + area.X, screen.Y + area.Y, area.Width, area.Height);
            beat.Tick += delegate { Program.Guard(Frame); };
        }

        internal bool Over { get { return over; } }
        internal bool Holding { get { return !over && art != null && art.Holding; } }
        internal EffectWindow Window { get { return window; } }

        internal void Begin()
        {
            try
            {
                window = new EffectWindow("Capri intro");
                window.Clicked = Click;
                intro.Begin(null, whole, her);
            }
            catch (Exception error)
            {
                Brain.Log("intro", -1, error.ToString());
                End();
                return;
            }
            ran.Start();
            beat.Start();
            Frame();
        }

        internal void Click()
        {
            if (over || art == null || !window.TakesClicks) return;
            playhead = art.Release(playhead);
            window.TakesClicks = false;
            Frame();
        }

        private void Frame()
        {
            if (over) return;
            double wall = ran.Elapsed.TotalSeconds, at = wall;
            if (art != null)
            {
                double step = Math.Max(0, wall - lastWall);
                lastWall = wall;
                if (window.TakesClicks) waited += step;
                if (art.Holding && waiting != null) waiting();
                playhead = art.Paced(playhead + step);
                at = playhead;
                if (art.Finished(at) || wall - waited >= length * 3 + 5) { End(); return; }
            }
            else if (at >= length) { End(); return; }
            if (drawn && art != null && !art.Changes(at)) return;
            try
            {
                Bitmap image = new Bitmap(bounds.Width, bounds.Height);
                using (Graphics graphics = Graphics.FromImage(image))
                {
                    graphics.Clear(System.Drawing.Color.Transparent);
                    graphics.TranslateTransform(-offset.X, -offset.Y);
                    intro.Draw(graphics, whole, her, at);
                }
                window.Present(image, bounds.Location);
                if (art != null) window.TakesClicks = art.ClickReady;
                drawn = true;
                Frames++;
            }
            catch (Exception error)
            {
                Brain.Log("intro", -1, error.ToString());
                End();
            }
        }

        internal void End()
        {
            if (over) return;
            over = true;
            beat.Stop();
            if (window != null) window.Close();
            finished();
        }
    }
}
