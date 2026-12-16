using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// SmokeTouch: recorded finger paths fed straight into the touch handling (no touchscreen or window in front needed).
// With CAPRI_TOUCH_INJECT=1 it also drags real injected touches through Windows, which needs her windows in front.
// Capri.SmokeTests -> TouchChecks.Run -> TouchChecks.Gesture, GlassSettings.SmokeTouch, Mainframe.CheckTouchScroll, TouchChecks.Inject.
namespace CapriDesktop
{
    internal static class TouchChecks
    {
        internal static void Run(List<string> checks, Mainframe old, Action<Action> withClicks)
        {
            Gesture(checks);
            Nested(checks);
            GlassSettings.SmokeTouch(checks);
            old.CheckTouchScroll(checks);
            if (Environment.GetEnvironmentVariable("CAPRI_TOUCH_INJECT") == "1")
            {
                GlassSettings.SmokeTouchInjected(checks);
                old.CheckTouchInjected(checks, withClicks);
            }
        }

        // Like FirstRun's language list inside its page: the finger scrolls the inner list to its end before the page moves.
        private static void Nested(List<string> checks)
        {
            GlassUi ui = new GlassUi { Sound = delegate { }, Mouse = new PointF(100, 100) };
            GlassBlankCanvas blank = new GlassBlankCanvas();
            GlassAnim anim = new GlassAnim();
            Action<double> frame = delegate(double now)
            {
                ui.Begin(blank, anim, now);
                ui.BeginScroll("outer", new RectangleF(0, 0, 200, 200), 400);
                ui.BeginScroll("inner", new RectangleF(0, 50, 200, 100), 150);
                ui.EndScroll();
                ui.EndScroll();
                ui.End();
            };
            frame(0);
            ui.TouchLanded();
            frame(16);
            ui.TouchPan(-30);
            frame(32);
            if (ui.ScrollTarget("inner") != 30 || ui.ScrollTarget("outer") != 0) throw new Exception("A touch drag over a nested list moved the page before the list (" + ui.ScrollTarget("inner") + ", " + ui.ScrollTarget("outer") + ").");
            ui.TouchPan(-40);
            frame(48);
            if (ui.ScrollTarget("inner") != 50 || ui.ScrollTarget("outer") != 20) throw new Exception("A touch drag past a nested list's end didn't hand the rest to the page (" + ui.ScrollTarget("inner") + ", " + ui.ScrollTarget("outer") + ").");
            ui.TouchLift(0, 48);
            frame(64);
            checks.Add("PASS a touch drag over a list inside a page scrolls the list to its end first, then the page");
        }

        [StructLayout(LayoutKind.Sequential)] private struct Box { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct TouchInfo
        {
            public TouchPointer.Info Pointer;
            public int TouchFlags, Mask;
            public Box Contact, ContactRaw;
            public uint Orientation, Pressure;
        }

        [DllImport("user32.dll", SetLastError = true)] private static extern bool InitializeTouchInjection(uint most, int mode);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool InjectTouchInput(uint count, TouchInfo[] contacts);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);

        private const int InjectDown = 0x00010000 | 0x2 | 0x4, InjectMove = 0x00020000 | 0x2 | 0x4, InjectUp = 0x00040000;

        private static void Inject(Point screen, int flags)
        {
            TouchInfo contact = new TouchInfo();
            contact.Pointer.Type = 2;
            contact.Pointer.Flags = flags;
            contact.Pointer.Pixel.X = screen.X;
            contact.Pointer.Pixel.Y = screen.Y;
            contact.Mask = 0x7;
            contact.Orientation = 90;
            contact.Pressure = 32000;
            contact.Contact.Left = screen.X - 2;
            contact.Contact.Right = screen.X + 2;
            contact.Contact.Top = screen.Y - 2;
            contact.Contact.Bottom = screen.Y + 2;
            if (!InjectTouchInput(1, new[] { contact })) throw new Exception("Windows refused an injected touch (" + Marshal.GetLastWin32Error() + ").");
            Pump(20);
        }

        internal static void Pump(int ms)
        {
            System.Diagnostics.Stopwatch waited = System.Diagnostics.Stopwatch.StartNew();
            do { Application.DoEvents(); System.Threading.Thread.Sleep(2); } while (waited.ElapsedMilliseconds < ms);
        }

        internal static void InjectTap(Form front, Control target, Point at)
        {
            SetForegroundWindow(front.Handle);
            Pump(100);
            Control under = Control.FromChildHandle(WindowFromPoint(at));
            if (under == null || (under != target && !target.Contains(under))) throw new Exception("Something covers " + target.GetType().Name + " where the injected tap would land.");
            Inject(at, InjectDown);
            Pump(60);
            Inject(at, InjectUp);
            Pump(400);
        }

        // A slow drag up by distance from start in ten steps, held still before it lifts so it doesn't fling. The list follows
        // from the first step, which is past the slop, so it moves one step less than the finger.
        internal static string InjectDrag(Form front, Point start, int distance)
        {
            if (!InitializeTouchInjection(1, 1)) throw new Exception("Touch injection isn't available here (" + Marshal.GetLastWin32Error() + ").");
            SetForegroundWindow(front.Handle);
            Pump(100);
            // Injected touches land on whatever is on top, so they only go out over her own window.
            Control under = Control.FromChildHandle(WindowFromPoint(start));
            if (under == null || under.FindForm() != front) throw new Exception("Another window covers " + front.Text + " where the injected touch would land.");
            Inject(start, InjectDown);
            for (int i = 1; i <= 10; i++) Inject(new Point(start.X, start.Y - i * distance / 10), InjectMove);
            for (int i = 0; i < 6; i++) Inject(new Point(start.X, start.Y - distance), InjectMove);
            Inject(new Point(start.X, start.Y - distance), InjectUp);
            Pump(400);
            string path = "";
            for (Control at = under; at != null; at = at.Parent) path += (path.Length > 0 ? " in " : "") + at.GetType().Name;
            return path;
        }

        private static void Gesture(List<string> checks)
        {
            TouchGesture gesture = new TouchGesture();
            float dy;
            gesture.Down(new PointF(100, 100), 0, 9);
            if (gesture.Move(new PointF(104, 105), 16, out dy) || gesture.Moved) throw new Exception("A touch wobble inside the slop counted as a drag.");
            if (!gesture.Move(new PointF(100, 112), 32, out dy) || dy != 0) throw new Exception("Leaving the slop didn't start the drag on that move.");
            gesture.Move(new PointF(100, 140), 48, out dy);
            if (dy != 28) throw new Exception("A touch drag reported " + dy + " px instead of 28.");
            gesture.Down(new PointF(0, 500), 0, 9);
            for (int i = 1; i <= 10; i++) gesture.Move(new PointF(0, 500 - i * 16), i * 8, out dy);
            float speed = gesture.Up(new PointF(0, 340), 84);
            if (Math.Abs(speed + 2) > .05f) throw new Exception("A steady 2 px/ms swipe lifted at " + speed + " px/ms.");
            gesture.Down(new PointF(0, 500), 0, 9);
            for (int i = 1; i <= 10; i++) gesture.Move(new PointF(0, 500 - i * 16), i * 8, out dy);
            gesture.Move(new PointF(0, 340), 120, out dy);
            if (gesture.Up(new PointF(0, 340), 200) != 0) throw new Exception("A finger that stopped before it lifted still flung.");
            float far = TouchGesture.Glided(2, 100000);
            if (Math.Abs(far - 2 * TouchGesture.GlideMs) > 1) throw new Exception("A 2 px/ms fling glided " + far + " px.");
            if (!TouchGesture.GlideOver(2, 2000) || TouchGesture.GlideOver(2, 100)) throw new Exception("A fling ended at the wrong time.");
            checks.Add("PASS a touch stays a tap inside the slop, drags 1:1 past it, flings at the lift speed and doesn't fling after a pause");
        }
    }

    internal sealed partial class GlassSettings
    {
        private sealed class TouchScene : IGlassScene
        {
            internal readonly GlassUi Ui = new GlassUi { Mouse = new PointF(-10000, -10000), Sound = delegate { } };
            internal readonly GlassAnim Anim = new GlassAnim();
            internal readonly GlassSettings Page;

            internal TouchScene(GlassSettings page) { Page = page; }

            public SizeF Size { get { return GlassUi.Page; } }

            public void Draw(GlassCanvas g, double now)
            {
                Ui.Begin(g, Anim, now);
                Page.Draw(Ui, now);
                Ui.End();
            }

            public bool Moving(double now) { return Anim.Moving(now) || Ui.Dirty; }
        }

        // Takes the mouse the way MainframeGlass does, so a touch reaches the page through the same path.
        private sealed class TouchWindow : GlassWindow
        {
            internal readonly TouchScene Scene;

            internal TouchWindow(TouchScene scene) : base(scene) { Scene = scene; }

            protected override GlassUi TouchUi { get { return Scene.Ui; } }

            protected override void OnMouseMove(MouseEventArgs e) { Scene.Ui.Mouse = ToScene(e.Location); Redraw(); }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                Scene.Ui.Mouse = ToScene(e.Location);
                Scene.Ui.Pressed = Scene.Ui.Down = true;
                Redraw();
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                Scene.Ui.Mouse = ToScene(e.Location);
                Scene.Ui.Released = true;
                Scene.Ui.Down = false;
                Redraw();
            }

            protected override void OnMouseLeave(EventArgs e) { Scene.Ui.Mouse = new PointF(-10000, -10000); Redraw(); }
        }

        internal static void SmokeTouch(List<string> checks)
        {
            const int Rows = 30, Slider = 0, Button = 5;
            string[] amount = { "Off", "10%", "20%", "30%", "40%", "50%" };
            int[] state = new int[Rows];
            GlassSection section = new GlassSection { Id = "touch", Name = "TOUCH", Icon = "voice", Hue = "rs" };
            for (int i = 0; i < Rows; i++)
                section.Rows.Add(Fake(state, i, "touch_" + i, "Row " + i, i == Slider ? "slide" : "act", false, "", i == Slider ? amount : new string[0]));
            GlassSettings page = new GlassSettings(new List<GlassSection> { section }, delegate { return false; }, delegate { });
            page.OpenSection("touch");
            page.playAt = -100000;
            TouchScene scene = new TouchScene(page);
            GlassBlankCanvas blank = new GlassBlankCanvas();
            GlassMotionMode wasMotion = GlassMotion.Setting;
            GlassMotion.Setting = GlassMotionMode.Full;
            double now = 0;
            TouchWindow window = new TouchWindow(scene);
            try
            {
                Action draw = delegate { now += 16; scene.Draw(blank, now); window.TouchFrameDrawn(); };
                for (int i = 0; i < 4; i++) draw();
                const string list = "set.sc.touch";
                Func<float> scrolled = delegate { return scene.Ui.ScrollTarget(list); };
                Func<float, float> rowY = delegate(float row) { return 40 + row * RowH + 18 - scrolled(); };
                // Each finger step draws a 16 ms frame; a swipe takes 8 ms back so its steps come 8 ms apart, 2.5 px/ms.
                Action<TouchKind, float, float> finger = delegate(TouchKind kind, float x, float y) { window.Touch(kind, new Point((int)x, (int)y), now); draw(); };
                Action settle = delegate { for (int i = 0; i < 400 && (scene.Ui.TouchGliding || scene.Moving(now)); i++) draw(); };
                float slop = TouchPointer.Slop(window.DeviceDpi);

                float startY = rowY(8);
                finger(TouchKind.Down, 300, startY);
                finger(TouchKind.Move, 300, startY - slop - 1);
                float from = startY - slop - 1;
                for (int i = 1; i <= 12; i++) finger(TouchKind.Move, 300, from - i * 10);
                for (int i = 0; i < 6; i++) finger(TouchKind.Move, 300, from - 120);
                finger(TouchKind.Up, 300, from - 120);
                settle();
                if (Math.Abs(scrolled() - 120) > .5f) throw new Exception("A 120 px touch drag scrolled the glass Settings list " + scrolled() + " px.");
                if (scene.Ui.TouchGliding) throw new Exception("A drag that stopped before lifting still glided.");
                int pressed = 0;
                foreach (int one in state) pressed += one;
                if (pressed != 0) throw new Exception("A touch drag over glass Settings rows pressed a button.");
                checks.Add("PASS a touch drag scrolls the glass Settings list by the drag distance, from where it left the slop, and presses nothing");

                float before = scrolled();
                startY = 600;
                finger(TouchKind.Down, 300, startY);
                for (int i = 1; i <= 8; i++) { now -= 8; finger(TouchKind.Move, 300, startY - i * 20); }
                finger(TouchKind.Up, 300, startY - 160);
                if (!scene.Ui.TouchGliding) throw new Exception("A fast touch swipe didn't fling the glass Settings list.");
                float atLift = scrolled();
                draw();
                draw();
                if (scrolled() <= atLift) throw new Exception("A touch fling didn't keep the glass list moving after the lift.");
                settle();
                if (scene.Ui.TouchGliding) throw new Exception("A touch fling never settled.");
                float glided = scrolled() - before;
                if (glided <= 160 + 50) throw new Exception("A touch fling only moved the glass list " + glided + " px after a 160 px swipe.");
                checks.Add("PASS a fast touch swipe flings the glass Settings list, which keeps going after the lift and settles (" + Math.Round(glided) + " px)");

                page.Scroll(scene.Ui, list, 0);
                settle();
                window.Touch(TouchKind.Down, new Point(300, 400), now);
                window.Touch(TouchKind.Move, new Point(300, (int)(400 - slop - 1)), now);
                window.Touch(TouchKind.Move, new Point(300, (int)(400 - slop - 61)), now);
                window.Touch(TouchKind.Up, new Point(300, (int)(400 - slop - 61)), now);
                settle();
                if (Math.Abs(scrolled() - 60) > .5f) throw new Exception("A touch drag that lifted before a frame was drawn scrolled the glass list " + scrolled() + " px instead of 60.");
                float atRest = scrolled();
                finger(TouchKind.Down, 300, 12);
                for (int i = 1; i <= 8; i++) { now -= 8; finger(TouchKind.Move, 300, 12 + i * 20); }
                finger(TouchKind.Up, 300, 172);
                for (int i = 0; i < 3; i++) draw();
                if (scene.Ui.TouchGliding) throw new Exception("A touch flick over no list kept the glass window gliding.");
                if (scrolled() != atRest) throw new Exception("A touch flick over no list scrolled the list.");
                checks.Add("PASS a touch drag that lifts before the next frame still scrolls the list under it, and a flick over no list stops at once");

                page.Scroll(scene.Ui, list, 0);
                settle();
                float tapX = 400, tapY = rowY(Button);
                finger(TouchKind.Down, tapX, tapY);
                finger(TouchKind.Up, tapX, tapY);
                draw();
                if (state[Button] != 1) throw new Exception("A touch tap on a glass Settings row button didn't press it (" + state[Button] + ").");
                finger(TouchKind.Down, tapX, tapY);
                finger(TouchKind.Move, tapX + 3, tapY - 3);
                finger(TouchKind.Move, tapX - 2, tapY + 4);
                finger(TouchKind.Up, tapX - 2, tapY + 4);
                draw();
                if (state[Button] != 2) throw new Exception("A touch tap that wobbled inside the slop didn't press the button.");
                if (Math.Abs(scrolled()) > .01f) throw new Exception("A touch tap scrolled the glass list.");
                checks.Add("PASS a touch tap presses a glass Settings row button, and so does a tap that wobbles a few pixels");

                finger(TouchKind.Down, 300, 600);
                for (int i = 1; i <= 8; i++) { now -= 8; finger(TouchKind.Move, 300, 600 - i * 20); }
                finger(TouchKind.Up, 300, 440);
                if (!scene.Ui.TouchGliding) throw new Exception("The fling to catch never started.");
                finger(TouchKind.Down, tapX, rowY(Button + 2));
                finger(TouchKind.Up, tapX, rowY(Button + 2));
                draw();
                if (scene.Ui.TouchGliding) throw new Exception("A touch didn't stop a glass fling.");
                if (state[Button + 2] != 0) throw new Exception("The touch that stopped a glass fling also pressed a button.");
                checks.Add("PASS a touch stops a glass fling and doesn't click what it lands on");

                page.Scroll(scene.Ui, list, 0);
                settle();
                float sliderY = rowY(Slider);
                float listWidth = 428, rowRight = listWidth - 4, sliderLeft = rowRight - 220, arrow = 24;
                float trackLeft = sliderLeft + arrow + 4 + 6;
                finger(TouchKind.Down, trackLeft + 4, sliderY);
                for (int i = 1; i <= 10; i++) finger(TouchKind.Move, trackLeft + 4 + i * 12, sliderY + (i % 2));
                for (int i = 0; i < 8; i++) { now += 90; finger(TouchKind.Move, trackLeft + 124, sliderY); }
                finger(TouchKind.Up, trackLeft + 124, sliderY);
                draw();
                if (state[Slider] == 0) throw new Exception("A touch drag along a glass slider didn't move it.");
                if (Math.Abs(scrolled()) > .01f) throw new Exception("A touch drag along a glass slider scrolled the list.");
                checks.Add("PASS a touch drag on a glass slider moves the slider (to " + amount[Math.Min(amount.Length - 1, state[Slider])] + "), not the list");
            }
            finally
            {
                GlassMotion.Setting = wasMotion;
                window.Dispose();
            }
        }

        private void Scroll(GlassUi ui, string list, float y) { ui.ScrollTo(list, y); }

        internal static void SmokeTouchInjected(List<string> checks)
        {
            int[] state = new int[30];
            GlassSection section = new GlassSection { Id = "touch", Name = "TOUCH", Icon = "voice", Hue = "rs" };
            for (int i = 0; i < state.Length; i++) section.Rows.Add(Fake(state, i, "touch_" + i, "Row " + i, "act", false, "", new string[0]));
            GlassSettings page = new GlassSettings(new List<GlassSection> { section }, delegate { return false; }, delegate { });
            page.OpenSection("touch");
            page.playAt = -100000;
            TouchWindow window = new TouchWindow(new TouchScene(page));
            try
            {
                window.StartPosition = FormStartPosition.Manual;
                window.Location = new Point(Screen.PrimaryScreen.WorkingArea.Left + 40, Screen.PrimaryScreen.WorkingArea.Top + 40);
                window.TopMost = true;
                window.Show();
                TouchChecks.Pump(400);
                Point place = window.Location;
                Point start = window.PointToScreen(new Point(window.ClientSize.Width / 2, window.ClientSize.Height * 2 / 3));
                TouchChecks.InjectDrag(window, start, 200);
                float scrolled = window.Scene.Ui.ScrollTarget("set.sc.touch");
                float want = 180 / (window.ClientSize.Width / GlassUi.Page.Width);
                if (Math.Abs(scrolled - want) > 2) throw new Exception("An injected 200 px touch drag scrolled the glass list " + scrolled + " instead of about " + want + ".");
                int pressed = 0;
                foreach (int one in state) pressed += one;
                if (pressed != 0) throw new Exception("An injected touch drag on the glass list pressed a button.");
                if (window.Location != place) throw new Exception("An injected touch drag on the glass list moved the window.");
                window.Scene.Ui.ScrollTo("set.sc.touch", 0);
                window.Redraw();
                TouchChecks.Pump(400);
                float unit = window.ClientSize.Width / GlassUi.Page.Width;
                TouchChecks.InjectTap(window, window, window.PointToScreen(new Point((int)(400 * unit), (int)((40 + 5 * RowH + 18) * unit))));
                if (state[5] != 1) throw new Exception("An injected touch tap on a glass row button didn't press it.");
                checks.Add("PASS an injected touch drag reaches a glass window as WM_POINTER and scrolls its list " + Math.Round(scrolled) + " of " + Math.Round(want) + " px, with no click and no window drag, and an injected tap presses a button");
            }
            finally { window.Dispose(); }
        }
    }

    internal sealed partial class Mainframe
    {
        internal void CheckTouchScroll(List<string> checks)
        {
            FormWindowState wasState = WindowState;
            bool wasPaged = paged;
            int wasScroll = pageScroll;
            TouchPanFilter filter = TouchPanFilter.Watch();
            Action<IntPtr, int, Point> wasPost = filter.Post;
            List<int> clicks = new List<int>();
            filter.Post = delegate(IntPtr window, int message, Point at) { clicks.Add(message); };
            string problem = null;
            Restore();
            try
            {
                ShowSettings(true);
                Settle();
                ScrollPage(0);
                FinishPicture();
                if (pageView >= ScrollTall) problem = "Settings on her old Mainframe was too short to scroll.";
                else problem = TouchScrollProblem(filter, clicks);
            }
            finally
            {
                filter.Post = wasPost;
                Settle();
                ScrollPage(0);
                ShowSettings(wasPaged);
                ScrollPage(wasScroll);
                WindowState = wasState;
            }
            if (problem != null) throw new Exception(problem);
            checks.Add("PASS a touch drag scrolls her old Mainframe's Settings page by the drag distance without dragging her window, a fast swipe flings on PR 147's slide and settles, a tap clicks, a held tap right-clicks and a slider keeps its own touch drag");
        }

        internal void CheckTouchInjected(List<string> checks, Action<Action> withClicks)
        {
            FormWindowState wasState = WindowState;
            bool wasPaged = paged;
            int wasScroll = pageScroll;
            Restore();
            try
            {
                ShowSettings(true);
                Settle();
                ScrollPage(0);
                FinishPicture();
                Point place = Location;
                bool wasTop = TopMost;
                TopMost = true;
                string under;
                try { under = TouchChecks.InjectDrag(this, PointToScreen(new Point(ClientSize.Width / 2, ClientSize.Height * 2 / 3)), 200); }
                finally { TopMost = wasTop; }
                int want = (int)Math.Round(180 / Unit()), scrolled = pageScroll;
                if (Math.Abs(scrolled - want) > 2) throw new Exception("An injected 200 px touch drag scrolled her old Mainframe " + pageScroll + " units instead of about " + want + ", on " + under + ".");
                if (Location != place) throw new Exception("An injected touch drag on her old Mainframe's page moved her window.");
                ScrollPage(0);
                Toggle toggle = FindToggle(this);
                if (toggle == null) throw new Exception("Settings on her old Mainframe had no toggle in sight to tap.");
                bool wasOn = toggle.Checked;
                TopMost = true;
                // The switch's right half turns it on and anything left of that turns it off, so tap the side that changes it.
                Point side = new Point(wasOn ? 3 : toggle.Width - 3, toggle.Height / 2);
                try { withClicks(delegate { TouchChecks.InjectTap(this, toggle, toggle.PointToScreen(side)); }); }
                finally { TopMost = wasTop; }
                bool flipped = toggle.Checked != wasOn;
                toggle.Checked = wasOn;
                if (!flipped) throw new Exception("An injected touch tap on a toggle on her old Mainframe didn't flip it.");
                checks.Add("PASS an injected touch drag on her old Mainframe's page scrolls it " + scrolled + " of " + want + " units and leaves her window where it was, and an injected tap flips a toggle");
            }
            finally
            {
                Settle();
                ScrollPage(0);
                ShowSettings(wasPaged);
                ScrollPage(wasScroll);
                WindowState = wasState;
            }
        }

        private string TouchScrollProblem(TouchPanFilter filter, List<int> clicks)
        {
            double now = 0;
            Point middle = PointToScreen(new Point(ClientSize.Width / 2, ClientSize.Height / 2));
            Point place = Location;
            Func<TouchKind, int, bool> finger = delegate(TouchKind kind, int y)
            {
                bool mine = filter.Touch(kind, Handle, new Point(middle.X, y), now);
                Application.DoEvents();
                return mine;
            };
            int slop = (int)Math.Ceiling(TouchPointer.Slop(DeviceDpi));
            if (!finger(TouchKind.Down, middle.Y)) return "Her old Mainframe left a touch on its page to Windows, which drags the window.";
            now += 16;
            finger(TouchKind.Move, middle.Y - slop - 1);
            int from = middle.Y - slop - 1;
            for (int i = 1; i <= 10; i++) { now += 16; finger(TouchKind.Move, from - i * 12); }
            now += 200;
            finger(TouchKind.Move, from - 120);
            finger(TouchKind.Up, from - 120);
            Application.DoEvents();
            if (glide.Enabled) return "A drag that stopped before lifting glided her old Mainframe.";
            if (sliding) return "Her old Mainframe kept the slide picture up after a touch drag ended.";
            int want = (int)Math.Round(120 / Unit());
            if (Math.Abs(pageScroll - want) > 1) return "A 120 px touch drag scrolled her old Mainframe " + pageScroll + " units instead of " + want + ".";
            if (clicks.Count != 0) return "A touch drag on her old Mainframe clicked.";
            if (Location != place) return "A touch drag moved her old Mainframe window.";

            int before = pageScroll;
            finger(TouchKind.Down, middle.Y + 100);
            for (int i = 1; i <= 8; i++) { now += 8; finger(TouchKind.Move, middle.Y + 100 - i * 20); }
            finger(TouchKind.Up, middle.Y - 60);
            if (!glide.Enabled || !sliding) return "A fast touch swipe didn't fling her old Mainframe on its slide.";
            System.Diagnostics.Stopwatch waited = System.Diagnostics.Stopwatch.StartNew();
            while ((glide.Enabled || sliding) && waited.ElapsedMilliseconds < 5000) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
            if (glide.Enabled || sliding) return "Her old Mainframe's touch fling never settled.";
            int travelled = pageScroll - before;
            if (travelled * Unit() <= 160 && pageScroll < ScrollTall - pageView) return "A touch fling only moved her old Mainframe " + travelled + " units after a 160 px swipe.";

            finger(TouchKind.Down, middle.Y);
            now += 80;
            finger(TouchKind.Up, middle.Y);
            if (clicks.Count != 1 || clicks[0] != 0x0201) return "A touch tap on her old Mainframe didn't click.";
            finger(TouchKind.Down, middle.Y);
            now += TouchGesture.HoldMs + 10;
            finger(TouchKind.Up, middle.Y);
            if (clicks.Count != 2 || clicks[1] != 0x0204) return "A held touch on her old Mainframe didn't right-click.";
            Control slider = FindSlider(this);
            if (slider == null) return "Settings on her old Mainframe had no slider to touch.";
            if (filter.Touch(TouchKind.Down, slider.Handle, slider.PointToScreen(new Point(slider.Width / 2, slider.Height / 2)), now))
                return "Her old Mainframe took a touch on a slider for the page, so the slider couldn't be dragged.";
            finger(TouchKind.Down, middle.Y);
            finger(TouchKind.Move, middle.Y - slop - 20);
            Message lost = Message.Create(Handle, TouchPointer.CaptureChanged, IntPtr.Zero, IntPtr.Zero);
            filter.PreFilterMessage(ref lost);
            if (filter.Tracking || sliding) return "Losing pointer capture didn't cancel a touch drag on her old Mainframe.";
            return null;
        }

        private Toggle FindToggle(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                Toggle toggle = child as Toggle;
                if (toggle != null && toggle.Visible && toggle.Enabled && ClientRectangle.Contains(RectangleToClient(toggle.RectangleToScreen(toggle.ClientRectangle)))) return toggle;
                Toggle inside = FindToggle(child);
                if (inside != null) return inside;
            }
            return null;
        }

        private static Control FindSlider(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                if (child is Slider && child.Visible) return child;
                Control inside = FindSlider(child);
                if (inside != null) return inside;
            }
            return null;
        }
    }
}
