using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private readonly Ribbons ribbons = new Ribbons();
        private readonly Shatter shatter = new Shatter();
        private DispatcherTimer veil;
        private bool veiled;
        private double veiledAt, veilUntil = -1;
        private CapriDesktop.Gdi.Bitmap formStrip;
        internal static Func<bool> TravelEffects = delegate { return X11Through.Ready && Program.Smoke == null; };

        internal Ribbons TravelRibbons { get { return ribbons; } }
        internal Shatter TravelShatter { get { return shatter; } }
        internal bool Veiled { get { return veiled; } }

        private bool EffectsOn { get { return !Saved.PngOnly && IsVisible && GlassMotion.Effective != GlassMotionMode.Off && TravelEffects(); } }

        private static System.Drawing.Color ArtColour(string hex) { return System.Drawing.Color.FromArgb(255, Convert.ToInt32(hex.Substring(1, 2), 16), Convert.ToInt32(hex.Substring(3, 2), 16), Convert.ToInt32(hex.Substring(5, 2), 16)); }

        private CapriDesktop.Gdi.Bitmap Picture(Clip pose, int cell)
        {
            double scaling = DesktopScaling;
            PixelSize size = new PixelSize(Math.Max(1, (int)Math.Ceiling(body.Bounds.Width * scaling)), Math.Max(1, (int)Math.Ceiling(body.Bounds.Height * scaling)));
            Clip wasClip = body.Shown;
            int wasCell = body.Cell, wasTalking = body.Talking;
            double wasOpacity = body.Opacity;
            if (pose != null) { body.Shown = pose; body.Cell = cell; body.Talking = -1; }
            body.Opacity = 1;
            try
            {
                using (RenderTargetBitmap shot = new RenderTargetBitmap(size, new Vector(96 * scaling, 96 * scaling)))
                using (MemoryStream stream = new MemoryStream())
                {
                    shot.Render(body);
                    shot.Save(stream);
                    stream.Position = 0;
                    SKBitmap read = SKBitmap.Decode(stream);
                    return read == null ? null : new CapriDesktop.Gdi.Bitmap(read);
                }
            }
            finally
            {
                body.Shown = wasClip;
                body.Cell = wasCell;
                body.Talking = wasTalking;
                body.Opacity = wasOpacity;
            }
        }

        private CapriDesktop.Gdi.Bitmap TravelPicture()
        {
            if (!EffectsOn) return null;
            try { return Picture(null, 0); }
            catch (Exception error) when (error is InvalidOperationException || error is ArgumentException || error is IOException) { return null; }
        }

        private System.Drawing.Rectangle ScreenNow()
        {
            PixelRect area = Area;
            Avalonia.Platform.Screen screen = Screens == null ? null : Screens.ScreenFromPoint(new PixelPoint(Position.X + Px(body.Centre.X), Position.Y + Px(body.Centre.Y)));
            PixelRect bounds = screen == null ? area : screen.Bounds;
            return new System.Drawing.Rectangle(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        }

        private System.Drawing.PointF MiddleNow() { return new System.Drawing.PointF(Position.X + Px(body.Centre.X), Position.Y + Px(body.Centre.Y)); }

        private bool LeaveAs(CapriDesktop.Gdi.Bitmap self, bool trip)
        {
            if (self == null) return false;
            ribbons.Stop();
            shatter.Stop();
            System.Drawing.Point canvas = new System.Drawing.Point(Position.X, Position.Y);
            int size = Px(body.Size);
            if (trip)
            {
                System.Drawing.PointF middle = MiddleNow();
                System.Drawing.Rectangle around = new System.Drawing.Rectangle((int)middle.X - size / 4, (int)middle.Y - size / 2, size / 2, size);
                ribbons.Leave(self, canvas, around, ArtColour(ArtColors.Usual[ArtColors.Hair]), ArtColour(ArtColors.Usual[ArtColors.Accent]), size);
                Veil(-1);
                return ribbons.Running;
            }
            shatter.Play(self, canvas, ScreenNow(), true, size);
            Veil(-1);
            return false;
        }

        private void ArriveAs(bool sat)
        {
            if (ribbons.Waiting) { LandRibbons(); return; }
            if (!EffectsOn) { Unveil(); return; }
            CapriDesktop.Gdi.Bitmap target;
            try { target = Picture(sat ? perch : idle, 0); }
            catch (Exception error) when (error is InvalidOperationException || error is ArgumentException || error is IOException) { target = null; }
            if (target == null) { Unveil(); return; }
            shatter.Play(target, new System.Drawing.Point(Position.X, Position.Y), ScreenNow(), false, Px(body.Size));
            Veil(Now + Shatter.Handoff);
        }

        private void LandRibbons()
        {
            double wait = ribbons.Go(MiddleNow(), FormStrip(), Ribbons.FormInCell * Px(body.Size) / 384f, !body.FacingLeft);
            Veil(Now + wait + Ribbons.Handoff);
        }

        private CapriDesktop.Gdi.Bitmap FormStrip()
        {
            if (formStrip != null) return formStrip;
            try
            {
                using (Stream stream = typeof(Pet).Assembly.GetManifestResourceStream("Capri.Sprite.form.png"))
                    if (stream != null) formStrip = new CapriDesktop.Gdi.Bitmap(stream);
            }
            catch (ArgumentException) { formStrip = null; }
            return formStrip;
        }

        private void Veil(double until)
        {
            veiled = true;
            veiledAt = Now;
            veilUntil = until;
            body.Opacity = 0;
            if (veil == null)
            {
                veil = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
                veil.Tick += delegate { Program.Guard(CheckVeil); };
            }
            veil.Start();
        }

        private void CheckVeil()
        {
            if (!veiled) { veil.Stop(); return; }
            double end = veilUntil >= 0 ? veilUntil : veiledAt + Ribbons.Gather + Ribbons.Wait + Ribbons.GiveUp + 0.3;
            if (Now >= end) Unveil();
        }

        private void Unveil()
        {
            veiled = false;
            veilUntil = -1;
            body.Opacity = 1;
            if (veil != null) veil.Stop();
        }

        private void CancelTravel()
        {
            ribbons.Stop();
            shatter.Stop();
            Unveil();
        }

        private static void TravelPump(Func<bool> done, int ms)
        {
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            while (!done() && clock.ElapsedMilliseconds < ms) { Dispatcher.UIThread.RunJobs(); System.Threading.Thread.Sleep(10); }
        }

        internal void TravelChecks(List<string> checks)
        {
            Func<bool> effectsWas = TravelEffects;
            Action<CapriDesktop.Gdi.Bitmap, System.Drawing.Rectangle> paintedWas = Ribbons.Painted;
            int frames = 0, hairSeen = 0;
            System.Drawing.Color hair = ArtColour(ArtColors.Usual[ArtColors.Hair]);
            try
            {
                TravelEffects = delegate { return true; };
                if (!EffectsOn) { checks.Add("LIMIT her ribbons and shatter need her window shown with motion on"); return; }
                Ribbons.Painted = delegate(CapriDesktop.Gdi.Bitmap frame, System.Drawing.Rectangle area)
                {
                    frames++;
                    for (int y = 0; y < frame.Height; y += 7) for (int x = 0; x < frame.Width; x += 7) { System.Drawing.Color seen = frame.GetPixel(x, y); if (seen.A > 200 && Math.Abs(seen.R - hair.R) < 40 && seen.G < 90) { hairSeen++; return; } }
                };
                CapriDesktop.Gdi.Bitmap self = TravelPicture();
                if (self == null || self.Width < 8) throw new Exception("She couldn't take a picture of herself to leave as ribbons.");
                if (!LeaveAs(self, true) || !ribbons.Waiting || !Veiled || body.Opacity != 0) throw new Exception("She didn't come apart into her ribbons where she was.");
                TravelPump(() => frames >= 3, 2000);
                ArriveAs(false);
                if (!ribbons.Going || !Veiled) throw new Exception("Her ribbons weren't sent to where she landed.");
                TravelPump(() => !ribbons.Running && !Veiled, 4000);
                if (ribbons.Running || Veiled || body.Opacity != 1 || frames < 6 || hairSeen == 0 || ribbons.Window == null || !ribbons.Window.Through) throw new Exception("Her ribbons didn't wind, travel in her hair's red and hand back to her: " + frames + " frames, " + hairSeen + " red, running " + ribbons.Running + ", veiled " + Veiled);
                LeaveAs(TravelPicture(), false);
                if (!shatter.Playing || !Veiled) throw new Exception("Hiding didn't shatter her.");
                TravelPump(() => !shatter.Playing, 3000);
                TravelPump(() => !Veiled, 3000);
                if (shatter.Playing || Veiled || shatter.Window == null || shatter.Window.Shown < 3 || !shatter.Window.Through) throw new Exception("Her shatter didn't play click-through and let her go.");
                ArriveAs(false);
                if (!shatter.Playing || !Veiled) throw new Exception("She didn't shatter back in.");
                TravelPump(() => !Veiled, 3000);
                if (Veiled || body.Opacity != 1) throw new Exception("She stayed hidden after shattering back in.");
            }
            finally
            {
                Ribbons.Painted = paintedWas;
                TravelEffects = effectsWas;
                CancelTravel();
            }
            checks.Add("PASS her ribbons and shatter on Linux: she comes apart into red and green ribbons that wind, travel and hand back to her where she lands, and hiding shatters her out and back in, click-through");
        }
    }
}
