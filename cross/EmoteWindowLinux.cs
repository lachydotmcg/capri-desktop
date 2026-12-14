using System;
using System.Drawing;
using Avalonia.Threading;
using CapriDesktop.Gdi;

namespace CapriDesktop
{
    internal sealed partial class EmoteWindow
    {
        private readonly DispatcherTimer ticks = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(8) };
        private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        private EffectWindow window;
        private EmoteClip clip;
        private EmoteClock clock;
        private EmotePlace place, closePlace;
        private Rectangle screen;
        private double last, delay;
        private int shown = -2, leaveFrame = -1;
        private Func<bool> busy, here;
        private Action done, leave;
        internal int FramesShown, Plays;
        internal string Ended;

        internal EmoteWindow() { ticks.Tick += delegate { Step(); }; }

        internal bool Playing { get { return clip != null; } }
        internal string Name { get { return clip == null ? null : clip.Name; } }
        internal int At { get { return clock == null ? -1 : clock.Frame; } }
        internal bool Visible { get { return window != null && window.IsVisible; } }
        internal bool Through { get { return window != null && window.Through; } }

        internal void Play(EmoteClip what, EmotePlace where, EmotePlace closeup, Rectangle bounds, int holdAt, Func<bool> answering, Func<bool> still, Action finished, double wait = 0, int leaveAt = -1, Action leaving = null)
        {
            Stop();
            delay = wait;
            leaveFrame = leaveAt;
            leave = leaving;
            clip = what;
            place = where;
            closePlace = closeup;
            screen = bounds;
            clock = new EmoteClock(holdAt, HoldMost);
            busy = answering;
            here = still;
            done = finished;
            shown = -2;
            last = 0;
            FramesShown = 0;
            Plays++;
            Ended = null;
            clip.Ahead(0, Ahead + 1);
            watch.Reset();
            watch.Start();
            Step();
            ticks.Start();
        }

        internal void Stop()
        {
            ticks.Stop();
            watch.Stop();
            if (window != null) window.Wipe();
            EmoteClip was = clip;
            Action after = done;
            clip = null;
            clock = null;
            done = null;
            leave = null;
            busy = here = null;
            if (was != null) was.Release();
            if (after != null) after();
        }

        private void Step()
        {
            if (clip == null) { Stop(); return; }
            try
            {
                if (here != null && !here()) { Stop(); return; }
                double now = watch.Elapsed.TotalSeconds - delay;
                if (now < 0) return;
                int frame = clock.Advance(now - last, busy != null && busy());
                last = now;
                if (frame >= clip.Count) { Stop(); return; }
                if (leave != null && leaveFrame >= 0 && frame >= leaveFrame) { Action going = leave; leave = null; going(); }
                if (frame == shown) return;
                shown = frame;
                Draw(frame);
                FramesShown++;
                clip.Ahead(frame + 1, Ahead);
            }
            catch (Exception problem) { Ended = problem.GetType().Name + ": " + problem.Message; Stop(); }
        }

        private void Draw(int frame)
        {
            Point offset, closeAt;
            Bitmap picture = clip.Picture(frame, out offset), closeup = clip.Closeup(frame, out closeAt);
            Rectangle area = Covers(picture, offset, place, closeup, closeAt, closePlace, screen);
            if (area.Width < 2 || area.Height < 2) { if (window != null) window.Wipe(); return; }
            Bitmap image = new Bitmap(area.Width, area.Height);
            bool both = closePlace.Scale > 0 && closeup != null;
            using (Graphics graphics = Graphics.FromImage(image))
            {
                graphics.Clear(Color.Transparent);
                if (both) Paint(graphics, closeup, closeAt, closePlace, new Point(-area.X, -area.Y), true);
                Paint(graphics, picture, offset, place, new Point(-area.X, -area.Y), !both);
            }
            if (window == null) window = new EffectWindow("Capri emote");
            window.Present(image, area.Location);
        }
    }
}
