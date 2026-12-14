using System;
using System.Collections.Generic;
using System.Drawing;
using Avalonia.Threading;
using CapriDesktop.Gdi;

namespace CapriDesktop
{
    internal sealed partial class Ribbons
    {
        private readonly DispatcherTimer ticks = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        private readonly Random random = new Random();
        private Trip trip;
        private bool landed;
        private EffectWindow window;
        internal static Action<Bitmap, Rectangle> Painted;
        internal Func<Rectangle> Everywhere = delegate { return new Rectangle(-(1 << 14), -(1 << 14), 1 << 15, 1 << 15); };

        internal Ribbons() { ticks.Tick += delegate { Program.Guard(Step); }; }

        internal bool Waiting { get { return trip != null && trip.Travel < 0 && watch.Elapsed.TotalSeconds < Gather + Wait; } }
        internal bool Going { get { return trip != null && trip.Travel >= 0; } }
        internal bool Running { get { return trip != null; } }
        internal bool Landed { get { return landed; } }
        internal EffectWindow Window { get { return window; } }

        internal void Leave(Bitmap self, Point canvas, Rectangle body, Color hair, Color accent, int size)
        {
            Stop();
            if (body.Width < 4 || body.Height < 4 || size < 8) { self.Dispose(); return; }
            trip = new Trip { Self = self, SelfAt = canvas, From = new PointF(body.Left + body.Width / 2f, body.Top + body.Height / 2f), Body = size * 0.85f, Scale = size / 240f, Seed = random.Next(), Hair = hair, Accent = accent };
            landed = false;
            watch.Reset();
            watch.Start();
            Step();
            ticks.Start();
        }

        internal double Go(PointF middle, Bitmap form, float scale, bool turned)
        {
            if (!Waiting) return 0;
            double now = watch.Elapsed.TotalSeconds;
            trip.To = middle;
            trip.Form = form;
            trip.FormScale = scale;
            trip.FormTurned = turned;
            trip.GoAt = Math.Max(now, Gather);
            trip.Travel = TravelTime(Math.Sqrt((trip.To.X - trip.From.X) * (double)(trip.To.X - trip.From.X) + (trip.To.Y - trip.From.Y) * (double)(trip.To.Y - trip.From.Y)));
            return Landing(trip) - now;
        }

        internal void Stop()
        {
            ticks.Stop();
            if (window != null) window.Wipe();
            if (trip == null) return;
            if (trip.Self != null) trip.Self.Dispose();
            trip = null;
        }

        private void Step()
        {
            if (trip == null) { Stop(); return; }
            double t = watch.Elapsed.TotalSeconds;
            if (t >= Length(trip) || trip.Travel >= 0 && trip.Form == null && t >= Landing(trip) + Handoff) { Stop(); return; }
            try
            {
                List<Shape> shapes = Shapes(trip, t);
                Rectangle area = Rectangle.Intersect(Reach(trip, t, shapes), Everywhere());
                if (area.Width < 2 || area.Height < 2) { if (window != null) window.Wipe(); return; }
                if (!landed && Drawing(trip, t) >= Ball) landed = true;
                Bitmap frame = new Bitmap(area.Width, area.Height);
                using (Graphics graphics = Graphics.FromImage(frame))
                {
                    graphics.Clear(Color.Transparent);
                    Paint(graphics, trip, t, shapes, new Point(-area.X, -area.Y));
                }
                if (Painted != null) Painted(frame, area);
                if (window == null) window = new EffectWindow("Capri ribbons");
                window.Present(frame, area.Location);
            }
            catch (Exception) { Stop(); }
        }
    }
}
