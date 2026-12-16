using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Touchscreen drag-to-scroll with a fling, shared by every list she draws herself.
// Glass windows: GlassWindow.WndProc -> GlassWindow.Touch -> TouchGesture, then GlassUi.TouchPan / TouchLift.
// WinForms windows: TouchPanFilter.PreFilterMessage -> TouchPanFilter.Touch -> ITouchPannable.TouchScrollBy.
namespace CapriDesktop
{
    internal enum TouchKind { None, Down, Move, Up, Cancel }

    internal static class TouchPointer
    {
        internal const int NcUpdate = 0x0241, NcDown = 0x0242, NcUp = 0x0243, Update = 0x0245, Down = 0x0246, Up = 0x0247, CaptureChanged = 0x024C;
        private const int TouchType = 2, PrimaryFlag = 0x2000, CanceledFlag = 0x8000;

        [StructLayout(LayoutKind.Sequential)] internal struct Spot { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Info
        {
            public int Type;
            public uint Id, Frame;
            public int Flags;
            public IntPtr Device, Target;
            public Spot Pixel, Himetric, PixelRaw, HimetricRaw;
            public uint Time, History;
            public int Data;
            public uint Keys;
            public ulong Count;
            public int Button;
        }

        [DllImport("user32.dll")] private static extern bool GetPointerType(uint pointerId, out int pointerType);
        [DllImport("user32.dll")] private static extern bool GetPointerInfo(uint pointerId, out Info info);

        internal static bool IsPointer(int message) { return message >= NcUpdate && message <= Up && message != 0x0244 || message == CaptureChanged; }

        internal static bool NonClient(int message) { return message >= NcUpdate && message <= NcUp; }

        internal static TouchKind Kind(Message message)
        {
            int flags = Flags(message);
            switch (message.Msg)
            {
                case Down: case NcDown: return TouchKind.Down;
                case Update: case NcUpdate: return TouchKind.Move;
                case Up: case NcUp: return (flags & CanceledFlag) != 0 ? TouchKind.Cancel : TouchKind.Up;
                case CaptureChanged: return TouchKind.Cancel;
            }
            return TouchKind.None;
        }

        internal static bool Primary(Message message) { return (Flags(message) & PrimaryFlag) != 0; }

        // A client pointer message carries its flags in wParam; a non-client one carries the hit test there, so ask Windows.
        private static int Flags(Message message)
        {
            if (!NonClient(message.Msg)) return (int)((message.WParam.ToInt64() >> 16) & 0xFFFF);
            Info info;
            try { return GetPointerInfo((uint)(message.WParam.ToInt64() & 0xFFFF), out info) ? info.Flags & 0xFFFF : 0; }
            catch (EntryPointNotFoundException) { return 0; }
        }

        internal static bool IsTouch(Message message)
        {
            int type;
            try { return GetPointerType((uint)(message.WParam.ToInt64() & 0xFFFF), out type) && type == TouchType; }
            catch (EntryPointNotFoundException) { return false; }
        }

        internal static Point Screen(Message message)
        {
            long packed = message.LParam.ToInt64();
            return new Point(unchecked((short)(packed & 0xFFFF)), unchecked((short)((packed >> 16) & 0xFFFF)));
        }

        internal static float Slop(int dpi) { return TouchGesture.SlopAt96 * Math.Max(96, dpi) / 96f; }
    }

    // One finger's path: still a tap until it leaves the slop, then a drag whose lift speed starts a glide.
    internal sealed class TouchGesture
    {
        internal const float SlopAt96 = 9;
        internal const double HoldMs = 700;
        // Windows' own Direct Manipulation coasts slow with a 365 ms time constant in the trackpad flicks recorded for PR 147.
        internal const double GlideMs = 365;
        internal const float GlideStop = .03f, GlideStart = .25f, GlideCap = 8;
        private const double SpeedWindowMs = 80, StillMs = 60;

        private struct Sample
        {
            internal double At;
            internal float Y;
        }

        private readonly List<Sample> samples = new List<Sample>();
        private double downAt;
        private float slop;

        internal bool Active { get; private set; }
        internal bool Moved { get; private set; }
        internal PointF Start { get; private set; }
        internal PointF Last { get; private set; }

        internal void Down(PointF at, double ms, float slopPixels)
        {
            Active = true;
            Moved = false;
            Start = Last = at;
            downAt = ms;
            slop = slopPixels;
            samples.Clear();
            Note(at.Y, ms);
        }

        // True on the move that first leaves the slop; dy is how far the finger went down since the last move once it has.
        internal bool Move(PointF at, double ms, out float dy)
        {
            dy = 0;
            if (!Active) return false;
            if (!Moved)
            {
                float dx = at.X - Start.X, down = at.Y - Start.Y;
                if (dx * dx + down * down < slop * slop) return false;
                Moved = true;
                Last = at;
                Note(at.Y, ms);
                return true;
            }
            dy = at.Y - Last.Y;
            Last = at;
            Note(at.Y, ms);
            return false;
        }

        internal float Up(PointF at, double ms)
        {
            float dy;
            Move(at, ms, out dy);
            Active = false;
            return Moved ? Speed(ms) : 0;
        }

        internal double Held(double ms) { return ms - downAt; }

        internal void Cancel() { Active = false; }

        private void Note(float y, double ms)
        {
            Sample one = new Sample();
            one.At = ms;
            one.Y = y;
            samples.Add(one);
            while (samples.Count > 2 && ms - samples[0].At > SpeedWindowMs * 2) samples.RemoveAt(0);
        }

        private float Speed(double upAt)
        {
            if (samples.Count < 2) return 0;
            Sample last = samples[samples.Count - 1];
            int first = samples.Count - 1;
            for (int i = samples.Count - 2; i >= 0; i--)
            {
                if (last.At - samples[i].At > SpeedWindowMs) break;
                first = i;
            }
            // A finger that stopped before it lifted only reports the same spot again, so the speed comes from the last real move.
            int moving = samples.Count - 1;
            while (moving > first && samples[moving].Y == samples[moving - 1].Y) moving--;
            if (upAt - samples[moving].At > StillMs) return 0;
            double span = samples[moving].At - samples[first].At;
            if (span < 8) return 0;
            float speed = (float)((samples[moving].Y - samples[first].Y) / span);
            if (Math.Abs(speed) < GlideStart) return 0;
            return Math.Max(-GlideCap, Math.Min(GlideCap, speed));
        }

        internal static float Glided(float speed, double ms) { return (float)(speed * GlideMs * (1 - Math.Exp(-ms / GlideMs))); }

        internal static bool GlideOver(float speed, double ms) { return Math.Abs(speed) * Math.Exp(-ms / GlideMs) < GlideStop; }
    }

    // A list or page that a finger can drag. Pixels are screen pixels, positive when the finger moves down.
    internal interface ITouchPannable
    {
        bool TouchPans(Point screen);
        int TouchScrollBy(int pixels);
        // True when it glides by itself (the old Mainframe uses PR 147's slide); false lets the filter glide it through TouchScrollBy.
        bool TouchGlides(float pixelsPerMs);
        // A finger landed: stop any glide of its own, and say whether there was one, so that touch stops it and doesn't click.
        bool TouchLanded();
        void TouchDone();
    }

    // A plain list that scrolls by an offset of its own: it says where a finger can drag it and moves by pixels, returning how far it went.
    internal sealed class TouchPanList : ITouchPannable
    {
        private readonly Func<Point, bool> pans;
        private readonly Func<int, int> scrollBy;

        internal TouchPanList(Func<Point, bool> pans, Func<int, int> scrollBy)
        {
            this.pans = pans;
            this.scrollBy = scrollBy;
        }

        public bool TouchPans(Point screen) { return pans(screen); }
        public int TouchScrollBy(int pixels) { return scrollBy(pixels); }
        public bool TouchGlides(float pixelsPerMs) { return false; }
        public bool TouchLanded() { return false; }
        public void TouchDone() { }
    }

    // Controls that keep their own touch: Windows already pans or drags them, or they are a rail or a slider.
    internal interface ITouchKeepsDrag { }

    internal sealed class TouchPanFilter : IMessageFilter
    {
        [ThreadStatic] private static TouchPanFilter current;
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, ITouchPannable> lists = new System.Runtime.CompilerServices.ConditionalWeakTable<Control, ITouchPannable>();
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, int message, IntPtr wide, IntPtr low);
        [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr window, ref Point point);
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wide, IntPtr low);

        private readonly TouchGesture gesture = new TouchGesture();
        private readonly Timer glideTimer = new Timer();
        private readonly System.Diagnostics.Stopwatch glideClock = new System.Diagnostics.Stopwatch();
        private List<ITouchPannable> chain = new List<ITouchPannable>();
        private IntPtr target;
        private bool tracking, caught;
        private float glideSpeed, glideShown, carry;
        private ITouchPannable gliding;

        // Tests swap this to see the clicks a tap makes.
        internal Action<IntPtr, int, Point> Post;

        private TouchPanFilter()
        {
            glideTimer.Interval = 10;
            glideTimer.Tick += delegate { GlideStep(); };
            Post = PostMouse;
        }

        internal static TouchPanFilter Watch()
        {
            if (current == null)
            {
                current = new TouchPanFilter();
                Application.AddMessageFilter(current);
            }
            return current;
        }

        // Lets a finger drag a list that draws itself. scrollBy moves it by finger pixels and returns how far it really went.
        internal static void Pan(Control list, Func<Point, bool> pans, Func<int, int> scrollBy)
        {
            Watch();
            lists.Remove(list);
            lists.Add(list, new TouchPanList(delegate(Point screen) { return !list.IsDisposed && pans(screen); },
                delegate(int pixels) { return list.IsDisposed ? 0 : scrollBy(pixels); }));
        }

        private static ITouchPannable PannableOf(Control control)
        {
            ITouchPannable pannable = control as ITouchPannable;
            if (pannable == null) lists.TryGetValue(control, out pannable);
            return pannable;
        }

        internal bool Tracking { get { return tracking; } }
        internal bool Gliding { get { return glideTimer.Enabled || gliding != null; } }

        public bool PreFilterMessage(ref Message message)
        {
            if (!TouchPointer.IsPointer(message.Msg)) return false;
            TouchKind kind = TouchPointer.Kind(message);
            if (kind == TouchKind.None) return false;
            if (message.Msg == TouchPointer.CaptureChanged)
            {
                if (tracking && message.HWnd == target) Touch(TouchKind.Cancel, message.HWnd, Point.Empty, Now);
                return false;
            }
            if (!TouchPointer.IsTouch(message)) return false;
            if (!TouchPointer.Primary(message)) return tracking;
            return Touch(kind, message.HWnd, TouchPointer.Screen(message), Now);
        }

        private static double Now { get { return GlassClock.Now; } }

        // Returns true when this touch is hers to pan, so Windows makes no mouse clicks or window drags out of it.
        internal bool Touch(TouchKind kind, IntPtr window, Point screen, double ms)
        {
            if (kind == TouchKind.Down) return Begin(window, screen, ms);
            if (!tracking || window != target) return false;
            float dy;
            switch (kind)
            {
                case TouchKind.Move:
                    gesture.Move(screen, ms, out dy);
                    if (dy != 0) Scroll(dy);
                    return true;
                case TouchKind.Up:
                    gesture.Move(screen, ms, out dy);
                    if (dy != 0) Scroll(dy);
                    bool moved = gesture.Moved;
                    double held = gesture.Held(ms);
                    float speed = gesture.Up(screen, ms);
                    tracking = false;
                    if (!moved)
                    {
                        Done();
                        if (!caught) Post(window, held >= TouchGesture.HoldMs ? 0x0204 : 0x0201, screen);
                    }
                    else if (speed == 0 || !Glide(speed)) Done();
                    return true;
                case TouchKind.Cancel:
                    gesture.Cancel();
                    tracking = false;
                    Done();
                    return true;
            }
            return false;
        }

        private bool Begin(IntPtr window, Point screen, double ms)
        {
            bool unfinished = tracking || glideTimer.Enabled || gliding != null;
            caught = glideTimer.Enabled;
            glideTimer.Stop();
            gliding = null;
            tracking = false;
            List<ITouchPannable> found = new List<ITouchPannable>();
            Control over = Control.FromChildHandle(window);
            if (over != null && !KeepsOwnTouch(over))
                for (Control at = over; at != null; at = at.Parent)
                {
                    ITouchPannable pannable = PannableOf(at);
                    if (pannable != null && pannable.TouchPans(screen)) found.Add(pannable);
                }
            // A glide this touch stopped, or a touch Windows never finished, still has to settle the lists it moved.
            if (unfinished)
            {
                chain.RemoveAll(delegate(ITouchPannable one) { return found.Contains(one); });
                Done();
            }
            if (found.Count == 0) return false;
            chain = found;
            target = window;
            tracking = true;
            foreach (ITouchPannable one in chain) if (one.TouchLanded()) caught = true;
            gesture.Down(screen, ms, TouchPointer.Slop(over.DeviceDpi));
            return true;
        }

        private static bool KeepsOwnTouch(Control over)
        {
            for (Control at = over; at != null; at = at.Parent)
            {
                if (at is ITouchKeepsDrag) return true;
                if (PannableOf(at) != null) return false;
                if (at is TextBoxBase || at is ComboBox || at is ListControl || at is TrackBar || at is ScrollBar || at is UpDownBase
                    || at is WebBrowserBase || at is ListView || at is TreeView || at is DataGridView) return true;
            }
            return false;
        }

        // The innermost list takes the drag first, then hands what is left to the one around it, as at its end it can't move.
        // Returns false when the lists are all at their end and couldn't take a whole pixel.
        private bool Scroll(float pixels)
        {
            int whole = (int)Math.Round(pixels + carry);
            carry = pixels + carry - whole;
            int left = whole;
            foreach (ITouchPannable one in chain)
            {
                if (left == 0) break;
                left -= one.TouchScrollBy(left);
            }
            return whole == 0 || left != whole;
        }

        private bool Glide(float speed)
        {
            foreach (ITouchPannable one in chain)
                if (one.TouchGlides(speed)) { gliding = one; return true; }
            glideSpeed = speed;
            glideShown = 0;
            carry = 0;
            glideClock.Restart();
            glideTimer.Start();
            return true;
        }

        private void GlideStep()
        {
            double ms = glideClock.Elapsed.TotalMilliseconds;
            float at = TouchGesture.Glided(glideSpeed, ms);
            float step = at - glideShown;
            glideShown = at;
            bool stuck = !Scroll(step);
            if (stuck || TouchGesture.GlideOver(glideSpeed, ms))
            {
                glideTimer.Stop();
                Done();
            }
        }

        private void Done()
        {
            carry = 0;
            foreach (ITouchPannable one in chain) one.TouchDone();
            chain = new List<ITouchPannable>();
        }

        // A tap goes to whatever is under the finger once the lists have settled, the way a mouse click would, and not to
        // a window border or a spot that drags the window.
        private static void PostMouse(IntPtr landed, int down, Point screen)
        {
            IntPtr window = WindowFromPoint(screen);
            Control underNow = Control.FromChildHandle(window), landedOn = Control.FromChildHandle(landed);
            if (underNow == null || landedOn == null || underNow.FindForm() != landedOn.FindForm()) window = landed;
            IntPtr packed = new IntPtr((screen.Y << 16) | (screen.X & 0xFFFF));
            if (SendMessage(window, 0x0084, IntPtr.Zero, packed).ToInt64() != 1) return;
            Point spot = screen;
            ScreenToClient(window, ref spot);
            IntPtr at = new IntPtr((spot.Y << 16) | (spot.X & 0xFFFF));
            PostMessage(window, 0x0200, IntPtr.Zero, at);
            PostMessage(window, down, new IntPtr(down == 0x0201 ? 1 : 2), at);
            PostMessage(window, down + 1, IntPtr.Zero, at);
        }
    }
}
