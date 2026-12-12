using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace CapriDesktop
{
    internal sealed class GlassCurve
    {
        private readonly double ax, bx, cx, ay, by, cy;
        private readonly int steps;
        private readonly bool start, linear;

        public GlassCurve(double x1, double y1, double x2, double y2)
        {
            if (!(x1 >= 0 && x1 <= 1)) throw new ArgumentOutOfRangeException("x1");
            if (!(x2 >= 0 && x2 <= 1)) throw new ArgumentOutOfRangeException("x2");
            cx = 3 * x1;
            bx = 3 * (x2 - x1) - cx;
            ax = 1 - bx - cx;
            cy = 3 * y1;
            by = 3 * (y2 - y1) - cy;
            ay = 1 - by - cy;
            linear = x1 == y1 && x2 == y2;
        }

        private GlassCurve(int n, bool start)
        {
            if (n < 1) throw new ArgumentOutOfRangeException("n");
            steps = n;
            this.start = start;
        }

        public static GlassCurve Steps(int n, bool start) { return new GlassCurve(n, start); }

        internal static float Step(float t, int n, bool start)
        {
            if (n < 1) throw new ArgumentOutOfRangeException("n");
            if (t >= 1) return 1;
            double jump = Math.Floor(Math.Max(0, t) * n);
            return (float)(Math.Min(n, jump + (start ? 1 : 0)) / n);
        }

        private double X(double u) { return ((ax * u + bx) * u + cx) * u; }
        private float Y(double u) { return (float)(((ay * u + by) * u + cy) * u); }

        public float At(float t)
        {
            if (steps != 0) return Step(t, steps, start);
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            if (linear) return t;
            double lo = 0, hi = 1, u = t;
            for (int i = 0; i < 8; i++)
            {
                double error = X(u) - t;
                if (error == 0) return Y(u);
                if (error < 0) lo = u; else hi = u;
                double slope = (3 * ax * u + 2 * bx) * u + cx;
                if (slope < 1e-8) break;
                double next = u - error / slope;
                if (next <= lo || next >= hi) break;
                if (Math.Abs(u - next) < 1e-10) return Y(next);
                u = next;
            }
            while (hi - lo > 1e-10)
            {
                u = (lo + hi) * .5;
                double x = X(u);
                if (x == t) return Y(u);
                if (x < t) lo = u; else hi = u;
            }
            return Y((lo + hi) * .5);
        }
    }

    internal static class GlassEase
    {
        public static readonly GlassCurve Out = new GlassCurve(.33, 1, .68, 1);
        public static readonly GlassCurve In = new GlassCurve(.11, 0, .5, 0);
        public static readonly GlassCurve Back = new GlassCurve(.34, 1.56, .64, 1);
        public static readonly GlassCurve Snap = new GlassCurve(.3, 1.32, .55, 1);
        public static readonly GlassCurve Linear = new GlassCurve(0, 0, 1, 1);
        public static readonly GlassCurve Steps1 = GlassCurve.Steps(1, false);
    }

    internal enum GlassMotionMode { Auto, Full, Reduced, Off }
    // Look: a colour, background, shadow or opacity that Reduced motion still fades, 120 ms linear. Move: a transform, and any
    // look Reduced doesn't list (an item's glow, the rail colour, the quick rows' filter): those snap in Reduced.
    internal enum GlassKind { Look, Move }

    internal static class GlassMotion
    {
        private static GlassMotionMode setting = GlassMotionMode.Auto;
        private static GlassMotionMode systemMode;
        internal static int OffVersion { get; private set; }

        public static GlassMotionMode Setting
        {
            get { return setting; }
            set
            {
                if (value == GlassMotionMode.Off && value != setting) OffVersion++;
                setting = value;
            }
        }

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", ExactSpelling = true)]
        private static extern bool SystemParametersInfo(uint action, uint param, out int value, uint flags);

        static GlassMotion() { Refresh(); }

        public static void Refresh()
        {
#if CROSS
            systemMode = GlassMotionMode.Full;
#else
            int enabled;
            bool read = SystemParametersInfo(0x1042, 0, out enabled, 0);
            systemMode = WindowsMode(read, enabled);
#endif
        }

        private static GlassMotionMode WindowsMode(bool read, int enabled) { return read && enabled == 0 ? GlassMotionMode.Reduced : GlassMotionMode.Full; }
        public static GlassMotionMode Effective { get { return Setting == GlassMotionMode.Auto ? systemMode : Setting; } }
        internal static bool PointsReduced { get { return Effective != GlassMotionMode.Full; } }

        private static void Near(double value, double expected, string name)
        {
            if (!(Math.Abs(value - expected) <= .0001)) throw new Exception(name + " was " + value + ", expected " + expected + ".");
        }

        private static void Samples(GlassCurve curve, string name, params double[] expected)
        {
            float[] times = { .1f, .25f, .5f, .75f, .9f };
            for (int i = 0; i < times.Length; i++) Near(curve.At(times[i]), expected[i], name + " at " + times[i]);
        }

        internal static void Smoke(List<string> checks)
        {
            GlassMotionMode saved = Setting;
            int savedVersion = OffVersion;
            try
            {
                Setting = GlassMotionMode.Auto;
                Refresh();
                if (Effective != GlassMotionMode.Full && Effective != GlassMotionMode.Reduced) throw new Exception("Auto did not pick a motion mode.");
                if (WindowsMode(true, 0) != GlassMotionMode.Reduced || WindowsMode(true, 1) != GlassMotionMode.Full || WindowsMode(false, 0) != GlassMotionMode.Full)
                    throw new Exception("Auto did not follow the Windows animation setting.");
                Setting = GlassMotionMode.Full;
                Samples(GlassEase.Out, "Out", .272092385, .577341808, .872201748, .983383975, .998900096);
                Samples(GlassEase.In, "In", .008330577, .061152508, .251265242, .563729381, .810312241);
                Samples(GlassEase.Back, "Back", .403933042, .816289199, 1.087400670, 1.059646860, 1.012615579);
                Samples(GlassEase.Snap, "Snap", .386999202, .774152087, 1.018631750, 1.022980557, 1.004751763);
                Samples(GlassEase.Linear, "Linear", .1, .25, .5, .75, .9);
                Samples(GlassEase.Steps1, "Steps1", 0, 0, 0, 0, 0);
                if (GlassEase.Back.At(.5f) <= 1 || GlassEase.Snap.At(.5f) <= 1) throw new Exception("Back or Snap lost its overshoot.");
                Near(GlassEase.Out.At(-1), 0, "Clamped start");
                Near(GlassEase.Back.At(2), 1, "Clamped end");
                GlassCurve flat = new GlassCurve(0, 1, 0, 1);
                Near(flat.At(.000001f), .029701, "Flat tangent");
                Near(GlassEase.Steps1.At(.99999994f), 0, "Last step before the end");
                Near(GlassEase.Steps1.At(1), 1, "Last step at the end");
                GlassCurve start = GlassCurve.Steps(4, true);
                Near(start.At(-1), .25, "First start step");
                Near(start.At(.25f), .5, "Start step at a boundary");
                Near(start.At(1), 1, "Last start step");
                checks.Add("PASS motion curves match the reference samples and steps jump at their boundaries");

                SmokeTransitions(checks);
                SmokeClocks(checks);
                SmokeModes(checks);
                SmokeMoves(checks);
            }
            finally
            {
                setting = saved;
                OffVersion = savedVersion;
            }
        }

        private static void SmokeTransitions(List<string> checks)
        {
            GlassAnim a = new GlassAnim();
            GlassCurve line = GlassEase.Linear;
            GlassKind move = GlassKind.Move;
            Near(a.Value("hover", 0, 100, line, move, 0), 0, "First target");
            if (a.Moving(0)) throw new Exception("The first target started a transition.");
            a.Value("hover", 1, 100, line, move, 0);
            Near(a.Value("hover", 0, 100, line, move, 50), .5, "Hover reversal");
            Near(a.Value("hover", 0, 100, line, move, 75), .25, "Return halfway");
            if (!a.Moving(99) || a.Moving(100)) throw new Exception("The return did not take 50 ms.");
            Near(a.Value("hover", 0, 100, line, move, 100), 0, "Return end");

            a.Value("hover", 1, 100, line, move, 100);
            a.Value("hover", 0, 100, line, move, 150);
            Near(a.Value("hover", 1, 100, line, move, 175), .25, "Second reversal");
            if (!a.Moving(249) || a.Moving(250)) throw new Exception("The second reversal lost the first one's distance.");
            a.Value("hover", 0, 100, GlassEase.Out, move, 300);
            Near(a.Value("hover", 1, 100, line, move, 325), 1 - .577341808, "Eased reversal");
            if (!a.Moving(382) || a.Moving(383)) throw new Exception("The reversal used elapsed time instead of eased progress.");
            a.Value("hover", 0, 100, GlassEase.Back, move, 400);
            Near(a.Value("hover", 1, 100, line, move, 450), 1 - 1.087400670, "Overshooting reversal");
            if (!a.Moving(549) || a.Moving(550)) throw new Exception("The return exceeded its full duration.");
            a.Value("hover", 5, 100, line, move, 600);
            Near(a.Value("hover", 8, 100, line, move, 625), 2, "New target mid-flight");
            Near(a.Value("hover", 8, 100, line, move, 675), 5, "New target halfway");
            a.Speed = 4;
            a.Value("hover", 0, 100, line, move, 800);
            Near(a.Value("hover", 0, 100, line, move, 1000), 4, "Slow transition");
            checks.Add("PASS motion retargets from the shown value and shortens repeated reversals");

            a = new GlassAnim();
            Color red = Color.FromArgb(0, 255, 0, 0), blue = Color.Blue;
            if (a.Value("ink", red, 100, line, GlassKind.Look, 0) != red) throw new Exception("The first colour changed.");
            a.Value("ink", blue, 100, line, GlassKind.Look, 0);
            Color half = a.Value("ink", red, 100, line, GlassKind.Look, 50);
            Color back = a.Value("ink", red, 100, line, GlassKind.Look, 75);
            if (half.ToArgb() != Color.FromArgb(128, 0, 0, 255).ToArgb() || back.ToArgb() != Color.FromArgb(64, 0, 0, 255).ToArgb() || a.Moving(100))
                throw new Exception("A transparent colour bled into the return.");
            a.Value("tint", Color.FromArgb(64, Color.Red), 100, line, GlassKind.Look, 0);
            a.Value("tint", Color.FromArgb(192, blue), 100, line, GlassKind.Look, 0);
            half = a.Value("tint", Color.FromArgb(192, blue), 100, line, GlassKind.Look, 50);
            if (half.ToArgb() != Color.FromArgb(128, 64, 0, 191).ToArgb()) throw new Exception("The tint lost its alpha weights.");
            Color clearBlue = Color.FromArgb(0, blue);
            a.Value("clear", red, 100, line, GlassKind.Look, 0);
            a.Value("clear", clearBlue, 100, line, GlassKind.Look, 0);
            if (a.Value("clear", clearBlue, 100, line, GlassKind.Look, 50).ToArgb() != 0) throw new Exception("An invisible mix retained colour.");
            checks.Add("PASS colour transitions mix premultiplied sRGB and reverse at the shown colour");
        }

        private static void SmokeClocks(List<string> checks)
        {
            GlassAnim a = new GlassAnim();
            if (a.Run("page", 25, 50, 10) != -1 || a.Playing("page", 10) || a.Moving(10)) throw new Exception("An unplayed key woke the window.");
            a.Speed = 4;
            a.Play("page", 10);
            if (!a.Moving(10) || !a.Playing("page", 10)) throw new Exception("Play did not wake the window.");
            Near(a.Run("page", 25, 50, 109), 0, "Backwards fill");
            Near(a.Run("page", 25, 50, 110), 0, "Slow delay");
            Near(a.Run("page", 25, 50, 210), .5, "Slow duration");
            Near(GlassEase.Steps1.At(a.Run("page", 25, 50, 309.999999)), 0, "Hold before the exact finish");
            if (!a.Playing("page", 309) || a.Playing("page", 310) || a.Moving(310)) throw new Exception("The slow clock ended at the wrong time.");
            Near(a.Run("page", 25, 50, 330), 1, "Forwards fill");
            a.Play("page", 400);
            Near(a.Run("page", 25, 50, 400), 0, "Replay");
            a.Speed = 1;
            Near(a.Run("page", 25, 50, 450), .5, "New animation speed");
            a.Play("instant", 450);
            Near(a.Run("instant", 30, 0, 479), 0, "Delayed instant");
            Near(a.Run("instant", 30, 0, 480), 1, "Delayed instant end");
            a.Play("scan", 500);
            Near(a.Run("scan", -20, 80, 500), .25, "Negative delay");
            a.Run("scan", 0, 100, 500);
            a.Run("scan", 0, 40, 500);
            if (!a.Moving(599) || a.Moving(600) || a.Moving(601)) throw new Exception("The last scan track did not set the idle time.");
            checks.Add("PASS animation clocks cover delays, slow motion, replay, both fills and idle");

            float[] at = { 0, .25f, 1 }, values = { 0, 10, 40 };
            Near(GlassAnim.Keys(.249f, at, values, GlassEase.Steps1), 0, "First held key");
            Near(GlassAnim.Keys(.25f, at, values, GlassEase.Steps1), 10, "Second held key");
            Near(GlassAnim.Keys(.9999f, at, values, GlassEase.Steps1), 10, "Last held key");
            Near(GlassAnim.Keys(1, at, values, GlassEase.Steps1), 40, "Final key");
            Near(GlassAnim.Keys(.625f, at, values, GlassEase.Out), 10 + 30 * .872201748, "Second segment easing");
            Near(GlassAnim.Keys(.25f, at, values, GlassCurve.Steps(2, true)), 25, "Start step on the second segment");
            checks.Add("PASS each keyframe segment runs its own timing function");
        }

        private static void SmokeModes(List<string> checks)
        {
            GlassAnim a = new GlassAnim();
            a.Value("x", 0, 400, GlassEase.Back, GlassKind.Move, 0);
            a.Value("x", 10, 400, GlassEase.Back, GlassKind.Move, 0);
            a.Value("ink", 0, 400, GlassEase.Linear, GlassKind.Look, 0);
            a.Value("ink", 1, 400, GlassEase.Linear, GlassKind.Look, 0);
            a.Play("scan", 0);
            a.Run("scan", 50, 460, 0);
            Setting = GlassMotionMode.Reduced;
            Near(a.Value("x", 10, 400, GlassEase.Back, GlassKind.Move, 100), 10, "Reduced running move");
            Near(a.Value("x", 20, 400, GlassEase.Back, GlassKind.Move, 100), 20, "Reduced move");
            Near(a.Value("ink", 1, 400, GlassEase.Linear, GlassKind.Look, 100), .25, "Reduced running look");
            Near(a.Value("ink", 1, 400, GlassEase.Linear, GlassKind.Look, 160), .4, "Reduced running look on its own timing");
            Near(a.Value("ink", 1, 400, GlassEase.Linear, GlassKind.Look, 400), 1, "Reduced running look at its end");
            if (!a.Playing("scan", 509) || a.Playing("scan", 510) || a.Moving(510)) throw new Exception("Reduced cut or stretched a running animation.");
            a.Value("ink", 0, 999, GlassEase.Back, GlassKind.Look, 600);
            Near(a.Value("ink", 0, 999, GlassEase.Back, GlassKind.Look, 660), .5, "Reduced look halfway");
            if (!a.Moving(719) || a.Moving(720)) throw new Exception("The reduced look did not take 120 ms.");
            a.Value("glow", 0, 200, GlassEase.Out, GlassKind.Move, 720);
            Near(a.Value("glow", .85f, 200, GlassEase.Out, GlassKind.Move, 730), .85, "Reduced snaps a look it doesn't list");
            a.Value("tint", 0, 0, GlassEase.Out, GlassKind.Look, 730);
            Near(a.Value("tint", 1, 0, GlassEase.Out, GlassKind.Look, 740), 1, "Reduced kept an instant look instant");
            a.Play("rest", 740);
            if (!a.Moving(740) || a.Moving(740 + GlassAnim.PlayGraceMs)) throw new Exception("A played key that was never run kept the window awake.");
            a.Play("fade", 800);
            Near(GlassMoves.FadeIn(a.Run("fade", 0, GlassMoves.ReducedInMs, 880)), .5, "Reduced page fade");
            Near(GlassMoves.FadeIn(a.Run("fade", 0, GlassMoves.ReducedQuickInMs, 870)), .5, "Reduced quick entrance");
            Near(GlassMoves.FadeOut(a.Run("fade", 0, GlassMoves.ReducedQuickOutMs, 860)), .5, "Reduced quick exit");
            a.Value("ink", 1, 999, GlassEase.Back, GlassKind.Look, 880);
            a.Value("colour", Color.Black, 999, GlassEase.Back, GlassKind.Look, 880);
            a.Value("colour", Color.White, 999, GlassEase.Back, GlassKind.Look, 880);
            Setting = GlassMotionMode.Off;
            if (a.Moving(890) || a.Playing("fade", 890) || a.Run("fade", 50, 160, 890) != 1) throw new Exception("Off left a clock running.");
            Near(a.Value("ink", 1, 999, GlassEase.Back, GlassKind.Look, 890), 1, "Off running look");
            Near(a.Value("x", 30, 400, GlassEase.Back, GlassKind.Move, 890), 30, "Off move");
            if (a.Value("colour", Color.White, 999, GlassEase.Back, GlassKind.Look, 890) != Color.White) throw new Exception("Off kept an intermediate colour.");
            a.Play("off", 890);
            if (a.Run("off", 500, 800, 890) != 1 || a.Moving(890)) throw new Exception("Off started an animation.");
            Setting = GlassMotionMode.Full;
            if (a.Run("off", 500, 800, 900) != 1 || a.Moving(900)) throw new Exception("An old animation resumed after Off.");
            a.Play("scan", 1000);
            a.Run("scan", 50, 460, 1000);
            a.Value("x", 0, 400, GlassEase.Back, GlassKind.Move, 1000);
            Setting = GlassMotionMode.Off;
            Setting = GlassMotionMode.Full;
            if (a.Moving(1001) || a.Playing("scan", 1001)) throw new Exception("A window missed Off between frames.");
            Near(a.Value("x", 0, 400, GlassEase.Back, GlassKind.Move, 1001), 0, "Off between frames");
            a.Value("gone", 0, 400, GlassEase.Out, GlassKind.Move, 1001);
            a.Value("gone", 5, 400, GlassEase.Out, GlassKind.Move, 1002);
            a.Play("gone-clock", 1002);
            a.Run("gone-clock", 0, 400, 1002);
            a.ForgetAll("gone");
            if (a.Moving(1003) || a.Playing("gone-clock", 1003) || a.Run("gone-clock", 0, 400, 1003) != -1) throw new Exception("A forgotten key kept its state.");
            checks.Add("PASS Reduced snaps moves, keeps running looks on their timing and fades new ones; Off finishes every played move");
        }

        private static void SmokeMoves(List<string> checks)
        {
            Near(GlassMoves.ChildDelay(0), 0, "First child");
            Near(GlassMoves.ChildDelay(5), 150, "Sixth child");
            Near(GlassMoves.ChildDelay(20, true), 480, "Last child on boot");
            Near(GlassMoves.RowDelay(10), 250, "Eleventh row");
            Near(GlassMoves.RowDelay(12, true), 570, "Capped boot row");
            Near(GlassMoves.RowDelay(0, false, 11), 270, "Twelfth child with its own index");
            Near(GlassMoves.ListDelay(12), 290, "Uncapped card");
            Near(GlassMoves.TileDelay(12, true), 492, "Boot item");
            Near(GlassMoves.MeterDelay(2, true), 600, "Boot meter");
            Near(GlassMoves.TitleDelay(true), 180, "Boot title");
            float[] nav = { 330, 280, 160, 190, 220, 250, 280 };
            float[] header = { 0, 40, 80, 140, 0 }, drop = { 0, 35, 70, 0 }, slice = { 0, 40, 20, 0 };
            for (int i = 0; i < nav.Length; i++) Near(GlassMoves.BootNavDelay(i), nav[i], "Boot nav child");
            for (int i = 0; i < header.Length; i++) Near(GlassMoves.HeaderDelay(i), header[i], "Header child");
            for (int i = 0; i < drop.Length; i++)
            {
                Near(GlassMoves.DropDelay(i), drop[i], "Dropdown child");
                Near(GlassMoves.SliceDelay(i), slice[i], "Slice child");
            }
            Near(GlassMoves.QuickDelay(0), 96, "Quick first row");
            Near(GlassMoves.QuickDelay(3), 0, "Quick centre row");
            Near(GlassMoves.QuickDelay(6), 96, "Quick last row");
            checks.Add("PASS page, settings, dropdown, boot and quick tool staggers match the boards");

            Near(GlassMoves.Rise(0, -1).X, -18, "Page entry");
            Near(GlassMoves.Up(.5f, .45f).Opacity, .45 * .872201748, "Dim row entry");
            Near(GlassMoves.Deal(0).Y, 10, "Item entry");
            Near(GlassMoves.Deal(0).ScaleY, .94, "Item scale");
            Near(GlassMoves.Deal(1, -2).Y, -2, "Hovered item at rest");
            Near(GlassMoves.Lock(0).ScaleX, 1.16, "Bracket scale");
            Near(GlassMoves.Lock(.5f).Opacity, 1, "Bracket opacity");
            Near(GlassMoves.Pop(0), .6, "Icon pop");
            Near(GlassMoves.Sweep(1, 20), 69, "Item sheen");
            Near(GlassMoves.Type(.4999f, 12), 5d / 12, "Twelve type steps");
            Near(GlassMoves.Type(.5f, 14), .5, "Fourteen type steps");
            Near(GlassMoves.Flick(.26f), .575, "Type flicker");
            Near(GlassMoves.Roll(.5f, 32).Y, 32 * (1 - .872201748), "Number roll");
            Near(GlassMoves.Wipe(0), 0, "Meter inset");
            Near(GlassMoves.Wipe(.25f), GlassEase.Out.At(.25f), "Meter wiping");
            Near(GlassMoves.Wipe(1), 1, "Meter at rest");
            Near(GlassMoves.ClipX(0), .5, "Navbar inset");
            Near(GlassMoves.ClipX(.25f), .5 * (1 - GlassEase.Out.At(.25f)), "Navbar opening");
            Near(GlassMoves.ClipX(1), 0, "Navbar at rest");
            Near(GlassMoves.Drop(0).Y, -6, "Dropdown entry");
            Near(GlassMoves.Drop(0).ScaleY, .6, "Dropdown scale");
            Near(GlassMoves.Tick(0), .55, "Tick scale");
            Near(GlassMoves.Radio(0).Rotation, -135, "Radio start");
            Near(GlassMoves.Radio(1).Rotation, 45, "Radio end");
            Near(GlassMoves.FromLeft(0).X, -16, "Left picker");
            Near(GlassMoves.FromRight(0).X, 16, "Right picker");
            checks.Add("PASS page entries, item picks, counts, clips, dropdowns and ticks match their keys");

            GlassPose g = GlassMoves.Glitch(.16f);
            if (g.X != -3 || g.SplitX != 2 || g.Opacity != 1) throw new Exception("The first glitch split changed.");
            g = GlassMoves.Glitch(.33f);
            if (g.X != 2 || g.SplitX != -2 || g.Opacity != 1) throw new Exception("The glitch did not swap sides.");
            g = GlassMoves.Glitch(.5f);
            if (g.X != 0 || g.SplitX != 0 || g.Opacity != .45f || GlassMoves.Glitch(.66f).Opacity != 1) throw new Exception("The glitch did not clear its shadow.");
            Near(GlassMoves.Slice(.249f, 10).X, 10, "First slice");
            Near(GlassMoves.Slice(.25f, 10).X, -6, "Second slice");
            Near(GlassMoves.Slice(.5f, 10).X, 4, "Third slice");
            Near(GlassMoves.Slice(.99f, 10).X, -2, "Last slice");
            Near(GlassMoves.Slice(1, 10).Opacity, 0, "Slice end");
            Near(GlassMoves.Flash(.075f), .14, "Flash");
            Near(GlassMoves.CallScan(.9f).Opacity, 1 - .872201748, "Call scan fade");
            Near(GlassMoves.CallScan(.5f).Y, 218 * .872201748, "Call scan travel");
            Near(GlassMoves.Charge(0, 20), -20, "Charge start");
            Near(GlassMoves.Charge(1, 20), 20, "Charge end");
            Near(GlassMoves.RiseLeft(0).X, -16, "Header rise");
            Near(GlassMoves.GrowX(.5f), .872201748, "Header rule");
            GlassPolygon panel = GlassMoves.Unfold(1), closed = GlassMoves.Unfold(0), spine = GlassMoves.Spine(1);
            float[] x = { 0, 462, 484, 484, 476, 476, 456, 0 }, y = { 0, 0, 22, 336, 344, 840, 860, 860 };
            if (panel.Count != 8 || spine.Count != 5) throw new Exception("The opening clip lost a point.");
            for (int i = 0; i < panel.Count; i++)
                if (panel[i] != new PointF(x[i], y[i]) || closed[i] != new PointF(x[i], 0)) throw new Exception("The panel folded from the wrong edge.");
            if (spine.P0.Y != 10 || spine.P1.X != 10 || spine.P3 != new PointF(30, 860)) throw new Exception("The spine clip changed.");
            Near(GlassMoves.Scan(380f / 460).Y, 858, "Panel scan end");
            Near(GlassMoves.Scan(.86f).Opacity, .5, "Panel scan fade");
            Near(GlassMoves.Trace(0), 2700, "Trace start");
            Near(GlassMoves.Trace(1), 0, "Trace end");
            checks.Add("PASS connect, glitch and boot use separate tracks for travel, opacity and clips");

            Near(GlassMoves.QuickIn(0).X, -56, "Quick entrance");
            Near(GlassMoves.QuickIn(0).SkewX, -10, "Quick skew");
            Near(GlassMoves.QuickInfo(0).X, -14, "Quick info");
            Near(GlassMoves.QuickTick(0), .2, "Quick tick");
            GlassPose use = GlassMoves.QuickUse(.3f);
            Near(use.X, 10, "Use shift");
            Near(use.Brightness, 2.2, "Use brightness");
            Near(use.Opacity, 1 - GlassEase.In.At(.3f), "Use opacity across the whole move");
            use = GlassMoves.QuickUse(.65f);
            Near(use.X, 10 + 24 * .251265242, "Use second shift");
            Near(use.Brightness, 2.2 - 1.2 * .251265242, "Use return to normal light");
            Near(GlassMoves.QuickOut(1).X, -40, "Quick close");
            Near(GlassMoves.QuickGone(.5f), 1 - .251265242, "Quick close fade");
            Near(GlassMoves.Toast(.5f).Y, -18 * (1 - 1.087400670), "Toast overshoot");
            Near(GlassMoves.ToastBar(.5f), .872201748, "Toast bar");
            Near(GlassMoves.Edge(.5f).X, 30 * (1 - 1.087400670), "Edge overshoot");
            checks.Add("PASS quick tool open, pick, use, close, toast and edge match their keys");
        }
    }

    internal sealed class GlassAnim
    {
        private struct GlassSample
        {
            public double A, R, G, B;

            public GlassSample(double a, double r, double g, double b) { A = a; R = r; G = g; B = b; }
            public bool Same(GlassSample s) { return A == s.A && R == s.R && G == s.G && B == s.B; }

            public GlassSample Mix(GlassSample to, float t)
            {
                if (t == 0) return this;
                if (t == 1) return to;
                double alpha = A + (to.A - A) * t;
                if (alpha <= 0) return new GlassSample();
                double weight = A == to.A ? t : to.A * t / alpha;
                return new GlassSample(alpha, R + (to.R - R) * weight, G + (to.G - G) * weight, B + (to.B - B) * weight);
            }

            private static int Channel(double n) { return (int)Math.Max(0, Math.Min(255, Math.Floor(n + .5))); }
            public Color Colour() { return Color.FromArgb(Channel(A), Channel(R), Channel(G), Channel(B)); }
        }

        private class GlassTrack
        {
            public double Start, End = double.NegativeInfinity;
            public bool Listed;
        }

        private sealed class GlassTween : GlassTrack
        {
            public GlassSample From, To, Reverse;
            public GlassCurve Curve;
            public GlassKind Kind;
            public float Factor;

            public float Progress(double now) { return Curve.At(BeforeEnd((now - Start) / (End - Start))); }
        }

        private sealed class GlassPlay : GlassTrack
        {
            public double SampleAt, Span;
            public bool Stopped;
        }

        private readonly Dictionary<string, GlassTween> numbers = new Dictionary<string, GlassTween>(StringComparer.Ordinal);
        private readonly Dictionary<string, GlassTween> colours = new Dictionary<string, GlassTween>(StringComparer.Ordinal);
        private readonly Dictionary<string, GlassPlay> plays = new Dictionary<string, GlassPlay>(StringComparer.Ordinal);
        private readonly List<GlassTrack> active = new List<GlassTrack>();
        private GlassMotionMode mode = GlassMotion.Effective;
        private int offVersion = GlassMotion.OffVersion;
        private float speed = GlassMoves.NormalSpeed;

        public float Speed
        {
            get { return speed; }
            set
            {
                if (!(value >= 0) || float.IsInfinity(value)) throw new ArgumentOutOfRangeException("value");
                if (value == speed) return;
                speed = value;
                foreach (GlassPlay p in plays.Values)
                {
                    if (p.Stopped) continue;
                    p.End = PlayEnd(p);
                    Track(p);
                }
            }
        }

        // A played key that no Run has timed yet ends after this, so an element drawn at rest never keeps the window awake.
        internal const float PlayGraceMs = 100;

        private double PlayEnd(GlassPlay p)
        {
            if (speed == 0) return double.NegativeInfinity;
            return p.Start + (double.IsNaN(p.Span) ? PlayGraceMs : p.Span) * speed;
        }

        private static float BeforeEnd(double t) { return Math.Min(.99999994f, (float)t); }

        private void Track(GlassTrack track)
        {
            if (track.Listed) return;
            track.Listed = true;
            active.Add(track);
        }

        private double syncedAt = double.NaN;

        // The mode is read once per frame time, so a setting that changes while a frame draws never mixes two modes in it.
        private void Sync(double now)
        {
            if (now == syncedAt) return;
            syncedAt = now;
            GlassMotionMode next = GlassMotion.Effective;
            bool stopped = offVersion != GlassMotion.OffVersion;
            if (next == mode && !stopped) return;
            offVersion = GlassMotion.OffVersion;
            mode = next;
            if (stopped)
            {
                foreach (GlassPlay p in plays.Values)
                {
                    p.SampleAt = double.NaN;
                    p.Span = p.End = double.NegativeInfinity;
                    p.Stopped = true;
                }
                foreach (GlassTrack track in active)
                {
                    track.End = double.NegativeInfinity;
                    track.Listed = false;
                }
                active.Clear();
            }
            else if (mode == GlassMotionMode.Reduced)
            {
                // As in CSS, a running look keeps its own timing; a transform Reduced no longer transitions jumps to its end.
                foreach (GlassTrack track in active)
                {
                    GlassTween tween = track as GlassTween;
                    if (tween != null && tween.Kind == GlassKind.Move) tween.End = double.NegativeInfinity;
                }
            }
        }

        // Drops a key's state once its element is gone for good: a removed mod, a rebuilt list, a closed toast.
        public void Forget(string key)
        {
            GlassTween tween;
            if (numbers.TryGetValue(key, out tween)) { tween.End = double.NegativeInfinity; numbers.Remove(key); }
            if (colours.TryGetValue(key, out tween)) { tween.End = double.NegativeInfinity; colours.Remove(key); }
            GlassPlay p;
            if (plays.TryGetValue(key, out p)) { p.End = double.NegativeInfinity; plays.Remove(key); }
        }

        // Every key that starts with prefix, for a page or list whose keys carry its name.
        public void ForgetAll(string prefix)
        {
            List<string> gone = new List<string>();
            foreach (string key in numbers.Keys) if (key.StartsWith(prefix, StringComparison.Ordinal)) gone.Add(key);
            foreach (string key in colours.Keys) if (key.StartsWith(prefix, StringComparison.Ordinal)) gone.Add(key);
            foreach (string key in plays.Keys) if (key.StartsWith(prefix, StringComparison.Ordinal)) gone.Add(key);
            foreach (string key in gone) Forget(key);
        }

        private GlassSample Value(Dictionary<string, GlassTween> entries, string key, GlassSample target, float ms, GlassCurve curve, GlassKind kind, double now)
        {
            Sync(now);
            GlassTween entry;
            if (!entries.TryGetValue(key, out entry))
            {
                entries.Add(key, new GlassTween { To = target });
                return target;
            }
            bool running = now < entry.End;
            if (!running && entry.To.Same(target)) return target;
            float progress = running ? entry.Progress(now) : 1;
            GlassSample shown = running ? entry.From.Mix(entry.To, progress) : entry.To;
            if (entry.To.Same(target))
            {
                Track(entry);
                return shown;
            }
            if (mode == GlassMotionMode.Reduced)
            {
                ms = kind == GlassKind.Look && ms > 0 ? GlassMoves.ReducedLookMs : 0;
                curve = GlassEase.Linear;
            }
            if (mode == GlassMotionMode.Off || ms <= 0 || speed == 0 || shown.Same(target))
            {
                entry.To = target;
                entry.End = double.NegativeInfinity;
                return target;
            }
            bool reversing = running && entry.Reverse.Same(target);
            entry.Factor = reversing ? Math.Min(1, Math.Abs(progress * entry.Factor + (1 - entry.Factor))) : 1;
            entry.Reverse = reversing ? entry.To : shown;
            entry.From = shown;
            entry.To = target;
            entry.Curve = curve;
            entry.Kind = kind;
            entry.Start = now;
            entry.End = now + ms * (double)speed * entry.Factor;
            if (entry.End <= now) return target;
            Track(entry);
            return shown.Mix(target, curve.At(0));
        }

        public float Value(string key, float target, float ms, GlassCurve curve, GlassKind kind, double now)
        {
            return (float)Value(numbers, key, new GlassSample(255, target, 0, 0), ms, curve, kind, now).R;
        }

        public Color Value(string key, Color target, float ms, GlassCurve curve, GlassKind kind, double now)
        {
            GlassSample end = new GlassSample(target.A, target.R, target.G, target.B);
            GlassSample shown = Value(colours, key, end, ms, curve, kind, now);
            return shown.Same(end) ? target : shown.Colour();
        }

        public void Play(string key, double now)
        {
            Sync(now);
            GlassPlay p;
            if (!plays.TryGetValue(key, out p)) plays.Add(key, p = new GlassPlay());
            p.Start = now;
            p.SampleAt = p.Span = double.NaN;
            p.Stopped = mode == GlassMotionMode.Off;
            p.End = p.Stopped ? double.NegativeInfinity : PlayEnd(p);
            if (now < p.End) Track(p);
        }

        public float Run(string key, float delay, float ms, double now)
        {
            Sync(now);
            GlassPlay p;
            if (!plays.TryGetValue(key, out p)) return -1;
            if (p.Stopped) return 1;
            double length = Math.Max(0, ms);
            double span = delay + length;
            p.Span = p.SampleAt == now ? Math.Max(p.Span, span) : span;
            p.SampleAt = now;
            p.End = PlayEnd(p);
            if (now < p.End) Track(p);
            if (speed == 0) return 1;
            double elapsed = now - (p.Start + delay * (double)speed);
            if (elapsed < 0) return 0;
            if (elapsed >= length * speed) return 1;
            return BeforeEnd(elapsed / (length * speed));
        }

        public bool Playing(string key, double now)
        {
            Sync(now);
            GlassPlay p;
            return plays.TryGetValue(key, out p) && !p.Stopped && now < p.End;
        }

        public bool Moving(double now)
        {
            Sync(now);
            while (active.Count != 0)
            {
                int i = active.Count - 1;
                if (now < active[i].End) return true;
                active[i].Listed = false;
                active.RemoveAt(i);
            }
            return false;
        }

        public static float Keys(float t, float[] offsets, float[] values, GlassCurve curve)
        {
            if (offsets.Length == 0 || values.Length != offsets.Length) throw new ArgumentException("Each offset needs a value.");
            t = Math.Max(0, Math.Min(1, t));
            if (t < offsets[0]) return values[0];
            for (int i = 1; i < offsets.Length; i++)
            {
                if (t >= offsets[i]) continue;
                float part = BeforeEnd(((double)t - offsets[i - 1]) / ((double)offsets[i] - offsets[i - 1]));
                return values[i - 1] + (values[i] - values[i - 1]) * curve.At(part);
            }
            return values[values.Length - 1];
        }
    }

    internal struct GlassPose
    {
        public float Opacity, X, Y, ScaleX, ScaleY, Rotation, SkewX, Brightness, SplitX;

        public GlassPose(float opacity)
        {
            this = new GlassPose();
            Opacity = Math.Max(0, Math.Min(1, opacity));
            ScaleX = ScaleY = Brightness = 1;
        }
    }

    internal struct GlassPolygon
    {
        public int Count;
        public PointF P0, P1, P2, P3, P4, P5, P6, P7;

        public PointF this[int index]
        {
            get
            {
                if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException("index");
                switch (index)
                {
                    case 0: return P0;
                    case 1: return P1;
                    case 2: return P2;
                    case 3: return P3;
                    case 4: return P4;
                    case 5: return P5;
                    case 6: return P6;
                    default: return P7;
                }
            }
        }
    }

    internal static class GlassMoves
    {
        public const float NormalSpeed = 1, SlowSpeed = 4;
        public const float ReducedLookMs = 120, ReducedInMs = 160, ReducedQuickInMs = 140, ReducedQuickOutMs = 120;

        public const float LightMs = 150, RowLightMs = 140, GlowMs = 200, GlowOpacity = .85f;
        public const float PunchMs = 60, BounceMs = 240, HoverY = -2, IconHoverX = 2;
        public const float SmallPunch = .94f, TilePunch = .965f, WidePunch = .985f;
        public const float NavPunchY = 1, NavPunchScale = .9f;
        public const float RailMs = 200, RailColourMs = 150, RailInset = 7, RailWidth = 2;
        public static readonly Color RailHover = Color.FromArgb(255, 95, 88), Cyan = Color.FromArgb(94, 240, 246);

        public const float NavSnapMs = 300, ChipSnapMs = 280, PopMs = 320, PopScale = .6f;
        public const float NavBarTop = 50, NavBarWidth = 54, NavBarHeight = 2, NavBarGlow = 12, NavBarGlowAlpha = .7f;
        public const float ChipWidth = 70, ChipHeight = 46, ChipRim = 1, ChipOnAlpha = .35f, ChipGlow = 10, ChipGlowAlpha = .25f;

        public const float BootMs = 300, BootEndMs = 1100, ReplayGapMs = 80;
        public const float RiseMs = 320, RiseX = 18, ChildStepMs = 30;
        public const int LastChildStep = 6, FirstCappedRow = 11;
        public const float UpMs = 260, UpY = 7, RowLeadMs = 50, RowStepMs = 20, RowCapMs = 270;
        public const float DealMs = 270, DealY = 10, DealScale = .94f, TileStepMs = 16;
        public const float LockMs = 280, LockScale = 1.16f, SweepMs = 480, SweepWidths = 3.45f;
        public const float SheenLeft = -.5f, SheenWidth = .45f, SheenAngle = 100, SheenMiddle = .5f, SheenAlpha = .3f;

        public const float TypeMs = 300, CountMs = 300, WipeMs = 560, RollMs = 380;
        public const float MeterLeadMs = 140, MeterStepMs = 80, ClipSide = .5f;
        public const int TypeSteps = 12;
        public const float FlickFirstAt = .2f, FlickDimAt = .32f, FlickOnAt = .48f, FlickFirst = .85f, FlickDim = .3f;

        public const float DropMs = 200, DropY = -6, DropScaleY = .6f, DropOriginX = .5f, DropOriginY = 0;
        public const float DropItemMs = 220, DropSecondMs = 35, DropThirdMs = 70, DropArrowMs = 220, DropAngle = 180;
        public const float TickMs = 300, TickScale = .55f, RadioMs = 340, RadioFrom = -135, RadioTo = 45, RadioScale = .3f;
        public const float SliderMs = 220, FromSideMs = 220, FromSideX = 16;
        public const float ArrowMs = 200, ArrowPunchMs = 60, ArrowX = 3;

        public const float SliceMs = 280, SliceSecondMs = 40, SliceThirdMs = 20, SliceTintAlpha = .22f;
        public const float SliceSecondAt = .25f, SliceThirdAt = .5f, SliceFourthAt = .75f;
        public const float SliceSecondX = -.6f, SliceThirdX = .4f, SliceFourthX = -.2f;
        public const float FlashMs = 300, FlashAt = .15f, FlashAlpha = .28f;
        public const float CallScanMs = 460, CallScanFadeAt = .8f, CallScanY = 218, CallScanHeight = 2, CallScanGlow = 14;
        public const float GlitchMs = 320, GlitchFirstAt = .16f, GlitchFlipAt = .33f, GlitchDimAt = .5f, GlitchOnAt = .66f;
        public const float GlitchFirstX = -3, GlitchFlipX = 2, GlitchSplitX = 2, GlitchDim = .45f;
        public static readonly Color GlitchPink = Color.FromArgb(255, 46, 136);
        public const float ChargeMs = 460, ChargeFrom = -1, ChargeTo = 1, ChargeAngle = 90, ChargeAlpha = .6f;

        public const float TitleMs = 340, TitleBootFraction = .6f, HeaderMs = 360, HeaderX = -16, GrowMs = 420;
        public const float HeaderSecondMs = 40, HeaderRuleMs = 80, HeaderFourthMs = 140, GrowOriginX = 0, GrowOriginY = .5f;
        public const float SpineMs = 320, SpineWidth = 30, SpineCut = 10, PanelHeight = 860;
        public const float UnfoldMs = 380, UnfoldDelayMs = 50, PanelTopX = 462, PanelWidth = 484, PanelCutY = 22;
        public const float PanelStepY = 336, PanelSideX = 476, PanelInsetY = 344, PanelFootY = 840, PanelFootX = 456;
        public const float ScanTravelMs = 380, ScanOpacityMs = 460, ScanDelayMs = 50, ScanFadeAt = .72f;
        public const float ScanStartY = -2, ScanEndY = 858, ScanHeight = 2, ScanGlow = 10, ScanWhiteGlow = 3;
        public const int ScanLayer = 6;
        public const float TraceMs = 620, TraceDelayMs = 90, TraceLength = 2700;
        public const float BootNavMs = 280, BootNavFirstMs = 160, BootNavStepMs = 30, BootNavKeyMs = 280;
        public const float BootBarMs = 300, BootBarDelayMs = 330;

        public const float QuickTintMs = 200, QuickInMs = 250, QuickInX = -56, QuickSkew = -10, QuickStepMs = 32;
        public const int QuickCentre = 3;
        public const float QuickInfoMs = 260, QuickInfoX = -14, QuickInfoDelayMs = 140, QuickHintMs = 260, QuickHintDelayMs = 180;
        public const float QuickRowMs = 240, QuickFilterMs = 200, QuickInfoTopMs = 260;
        public const float QuickLightMs = 160, QuickMoveMs = 220, QuickRimMs = 160, QuickMarkMs = 160;
        public const float QuickHoverX = 4, QuickPunchX = 2, QuickPunchScale = .98f, QuickPunchMs = 60;
        public const float QuickTickMs = 260, QuickTickScale = .2f, QuickGlitchMs = 300, QuickPopMs = 300, QuickTypeMs = 280;

        public const float QuickOutMs = 170, QuickOutX = -40, QuickUseMs = 200, QuickGoneMs = 150;
        public const float QuickCommitMs = 190, ReducedQuickCommitMs = 130;
        public const float QuickUsePeakAt = .3f, QuickUsePeakX = 10, QuickUseEndX = 34, QuickUsePeakLight = 2.2f;
        public const float ToastMs = 300, ToastY = -18, ToastBarMs = 900, ToastBarDelayMs = 120;
        public const float ToastPopMs = 320, ToastPopDelayMs = 80, ToastTypeMs = 320, ToastTypeDelayMs = 160;
        public const int ToastSteps = 14;
        public const float AgainMs = 200, AgainDelayMs = 200, EdgeMs = 420, EdgeX = 30, EdgeDelayMs = 500;

        public const float QuickSwitchLightMs = 160, QuickSwitchMoveMs = 220, QuickSettingLightMs = 140, QuickSettingMoveMs = 200;
        public const float QuickSettingX = 3, QuickSettingScale = .98f, QuickSettingPunchMs = 60, QuickButtonMs = 140;
        public const float OptionRim = 1, OptionAlpha = .08f, QuickButtonGap = 7, QuickButtonHeight = 24, QuickButtonPad = 9;
        public const float QuickLabelMargin = 8, QuickButtonTypeSize = 11, QuickButtonLine = 1, QuickButtonSpacing = .14f, QuickLabelSpacing = .18f;
        public const int QuickButtonWeight = 700;
        public const float QuickBoxSize = 12, QuickBoxRim = 1, QuickBoxInset = 3;
        public static readonly Color QuickButtonHover = Color.FromArgb(216, 254, 255), QuickBoxInside = Color.FromArgb(11, 10, 17);

        private static readonly float[] flickOffsets = { 0, FlickFirstAt, FlickDimAt, FlickOnAt, 1 };
        private static readonly float[] flickOpacity = { 0, FlickFirst, FlickDim, 1, 1 };
        private static readonly float[] glitchOpacityOffsets = { 0, GlitchFirstAt, GlitchDimAt, GlitchOnAt, 1 };
        private static readonly float[] glitchOpacity = { 0, 1, GlitchDim, 1, 1 };
        private static readonly float[] glitchShiftOffsets = { 0, GlitchFirstAt, GlitchFlipAt, GlitchDimAt, 1 };
        private static readonly float[] glitchX = { 0, GlitchFirstX, GlitchFlipX, 0, 0 };
        private static readonly float[] glitchSplit = { 0, GlitchSplitX, -GlitchSplitX, 0, 0 };
        private static readonly float[] sliceOffsets = { 0, SliceSecondAt, SliceThirdAt, SliceFourthAt, 1 };
        private static readonly float[] sliceX = { 1, SliceSecondX, SliceThirdX, SliceFourthX, 0 };
        private static readonly float[] flashOffsets = { 0, FlashAt, 1 }, flashOpacity = { 0, FlashAlpha, 0 };
        private static readonly float[] callScanOffsets = { 0, CallScanFadeAt, 1 }, scanOffsets = { 0, ScanFadeAt, 1 };
        private static readonly float[] scanOpacity = { 1, 1, 0 };

        public static float BootDelay(bool boot) { return boot ? BootMs : 0; }
        public static float TitleDelay(bool boot) { return BootDelay(boot) * TitleBootFraction; }
        public static float ChildDelay(int index, bool boot = false) { return BootDelay(boot) + Math.Min(index, LastChildStep) * ChildStepMs; }
        public static float ListDelay(int index, bool boot = false) { return BootDelay(boot) + RowLeadMs + index * RowStepMs; }
        public static float RowDelay(int index, bool boot = false, int childIndex = -1)
        {
            if (childIndex < 0) childIndex = index;
            return childIndex >= FirstCappedRow ? BootDelay(boot) + RowCapMs : ListDelay(index, boot);
        }
        public static float TileDelay(int index, bool boot = false) { return BootDelay(boot) + index * TileStepMs; }
        public static float MeterDelay(int index, bool boot = false) { return BootDelay(boot) + MeterLeadMs + index * MeterStepMs; }
        public static float DropDelay(int index) { return index == 1 ? DropSecondMs : index == 2 ? DropThirdMs : 0; }
        public static float SliceDelay(int index) { return index == 1 ? SliceSecondMs : index == 2 ? SliceThirdMs : 0; }
        public static float HeaderDelay(int index)
        {
            switch (index)
            {
                case 1: return HeaderSecondMs;
                case 2: return HeaderRuleMs;
                case 3: return HeaderFourthMs;
                default: return 0;
            }
        }
        public static float BootNavDelay(int index)
        {
            if (index == 0) return BootBarDelayMs;
            if (index == 1 || index == 6) return BootNavKeyMs;
            return index >= 2 && index <= 5 ? BootNavFirstMs + (index - 2) * BootNavStepMs : 0;
        }
        public static float QuickDelay(int index) { return Math.Abs(index - QuickCentre) * QuickStepMs; }

        private static GlassPose Enter(float p, float x, float y, float restOpacity = 1)
        {
            GlassPose pose = new GlassPose(restOpacity * p);
            pose.X = x * (1 - p);
            pose.Y = y * (1 - p);
            return pose;
        }

        private static float Mix(float from, float to, float p) { return from + (to - from) * p; }

        public static float FadeIn(float t, float restOpacity = 1) { return restOpacity * GlassEase.Linear.At(t); }
        public static float FadeOut(float t, float restOpacity = 1) { return restOpacity * (1 - GlassEase.Linear.At(t)); }
        public static GlassPose Up(float t, float restOpacity = 1) { return Enter(GlassEase.Out.At(t), 0, UpY, restOpacity); }
        public static float Pop(float t) { return Mix(PopScale, 1, GlassEase.Back.At(t)); }

        public static GlassPose Glitch(float t)
        {
            GlassPose pose = new GlassPose(GlassAnim.Keys(t, glitchOpacityOffsets, glitchOpacity, GlassEase.Steps1));
            pose.X = GlassAnim.Keys(t, glitchShiftOffsets, glitchX, GlassEase.Steps1);
            pose.SplitX = GlassAnim.Keys(t, glitchShiftOffsets, glitchSplit, GlassEase.Steps1);
            return pose;
        }

        public static float Type(float t, int chars = TypeSteps) { return GlassCurve.Step(t, chars, false); }
        public static float Flick(float t) { return GlassAnim.Keys(t, flickOffsets, flickOpacity, GlassEase.Linear); }
        // Chrome flips an inset() clip to none halfway; the bars and the underline open smoothly instead, as the board meant.
        public static float Wipe(float t) { return GlassEase.Out.At(t); }
        public static GlassPose Roll(float t, float height = 1) { return Enter(GlassEase.Out.At(t), 0, height); }
        public static float ClipX(float t) { return ClipSide * (1 - GlassEase.Out.At(t)); }
        public static GlassPose Rise(float t, float dir = 1) { return Enter(GlassEase.Out.At(t), dir * RiseX, 0); }

        public static GlassPose Deal(float t, float restY = 0, float restScale = 1)
        {
            float p = GlassEase.Out.At(t);
            GlassPose pose = new GlassPose(p);
            pose.Y = Mix(DealY, restY, p);
            pose.ScaleX = pose.ScaleY = Mix(DealScale, restScale, p);
            return pose;
        }

        public static GlassPose Lock(float t)
        {
            float p = GlassEase.Back.At(t);
            GlassPose pose = new GlassPose(p);
            pose.ScaleX = pose.ScaleY = Mix(LockScale, 1, p);
            return pose;
        }

        public static float Sweep(float t, float width = 1) { return SweepWidths * width * GlassEase.Out.At(t); }
        public static GlassPose Drop(float t)
        {
            float p = GlassEase.Out.At(t);
            GlassPose pose = Enter(p, 0, DropY);
            pose.ScaleY = Mix(DropScaleY, 1, p);
            return pose;
        }

        public static float Tick(float t) { return Mix(TickScale, 1, GlassEase.Back.At(t)); }
        public static GlassPose Radio(float t)
        {
            float p = GlassEase.Back.At(t);
            GlassPose pose = new GlassPose(1);
            pose.Rotation = Mix(RadioFrom, RadioTo, p);
            pose.ScaleX = pose.ScaleY = Mix(RadioScale, 1, p);
            return pose;
        }

        public static GlassPose FromRight(float t) { return Enter(GlassEase.Out.At(t), FromSideX, 0); }
        public static GlassPose FromLeft(float t) { return Enter(GlassEase.Out.At(t), -FromSideX, 0); }
        public static GlassPose Slice(float t, float x)
        {
            GlassPose pose = new GlassPose(1 - GlassEase.Steps1.At(t));
            pose.X = x * GlassAnim.Keys(t, sliceOffsets, sliceX, GlassEase.Steps1);
            return pose;
        }

        public static float Flash(float t) { return GlassAnim.Keys(t, flashOffsets, flashOpacity, GlassEase.Linear); }
        public static GlassPose CallScan(float t)
        {
            GlassPose pose = new GlassPose(GlassAnim.Keys(t, callScanOffsets, scanOpacity, GlassEase.Out));
            pose.Y = CallScanY * GlassEase.Out.At(t);
            return pose;
        }

        public static float Charge(float t, float width = 1) { return width * Mix(ChargeFrom, ChargeTo, GlassEase.Out.At(t)); }
        public static GlassPose RiseLeft(float t) { return Enter(GlassEase.Out.At(t), HeaderX, 0); }
        public static float GrowX(float t) { return GlassEase.Out.At(t); }
        public static GlassPolygon Spine(float t, float width = SpineWidth, float height = PanelHeight)
        {
            float p = GlassEase.Out.At(t);
            GlassPolygon poly = new GlassPolygon();
            poly.Count = 5;
            poly.P0 = new PointF(0, SpineCut * p);
            poly.P1 = new PointF(SpineCut, 0);
            poly.P2 = new PointF(width, 0);
            poly.P3 = new PointF(width, height * p);
            poly.P4 = new PointF(0, height * p);
            return poly;
        }

        public static GlassPolygon Unfold(float t)
        {
            float p = GlassEase.Out.At(t);
            GlassPolygon poly = new GlassPolygon();
            poly.Count = 8;
            poly.P0 = new PointF(0, 0);
            poly.P1 = new PointF(PanelTopX, 0);
            poly.P2 = new PointF(PanelWidth, PanelCutY * p);
            poly.P3 = new PointF(PanelWidth, PanelStepY * p);
            poly.P4 = new PointF(PanelSideX, PanelInsetY * p);
            poly.P5 = new PointF(PanelSideX, PanelFootY * p);
            poly.P6 = new PointF(PanelFootX, PanelHeight * p);
            poly.P7 = new PointF(0, PanelHeight * p);
            return poly;
        }

        public static float ScanY(float t) { return Mix(ScanStartY, ScanEndY, GlassEase.Out.At(t)); }
        public static float ScanOpacity(float t) { return GlassAnim.Keys(t, scanOffsets, scanOpacity, GlassEase.Linear); }
        public static GlassPose Scan(float t)
        {
            GlassPose pose = new GlassPose(ScanOpacity(t));
            pose.Y = ScanY(t * ScanOpacityMs / ScanTravelMs);
            return pose;
        }

        public static float Trace(float t) { return TraceLength * (1 - GlassEase.Out.At(t)); }
        public static GlassPose QuickIn(float t, float restX = 0, float restScale = 1)
        {
            float p = GlassEase.Out.At(t);
            GlassPose pose = new GlassPose(p);
            pose.X = Mix(QuickInX, restX, p);
            pose.SkewX = QuickSkew * (1 - p);
            pose.ScaleX = pose.ScaleY = Mix(1, restScale, p);
            return pose;
        }
        public static GlassPose QuickInfo(float t) { return Enter(GlassEase.Out.At(t), QuickInfoX, 0); }
        public static float QuickTick(float t) { return Mix(QuickTickScale, 1, GlassEase.Back.At(t)); }
        public static GlassPose QuickOut(float t, float restX = 0, float restScale = 1)
        {
            float p = GlassEase.In.At(t);
            GlassPose pose = new GlassPose(1 - p);
            pose.X = Mix(restX, QuickOutX, p);
            pose.ScaleX = pose.ScaleY = Mix(restScale, 1, p);
            return pose;
        }

        public static GlassPose QuickUse(float t, float restX = 0, float restScale = 1)
        {
            GlassPose pose = new GlassPose(1 - GlassEase.In.At(t));
            if (t < QuickUsePeakAt)
            {
                float p = GlassEase.In.At(t / QuickUsePeakAt);
                pose.X = Mix(restX, QuickUsePeakX, p);
                pose.ScaleX = pose.ScaleY = Mix(restScale, 1, p);
                pose.Brightness = Mix(1, QuickUsePeakLight, p);
            }
            else
            {
                float p = GlassEase.In.At((t - QuickUsePeakAt) / (1 - QuickUsePeakAt));
                pose.X = Mix(QuickUsePeakX, QuickUseEndX, p);
                pose.Brightness = Mix(QuickUsePeakLight, 1, p);
            }
            return pose;
        }

        public static float QuickGone(float t) { return 1 - GlassEase.In.At(t); }
        public static GlassPose Toast(float t) { return Enter(GlassEase.Back.At(t), 0, ToastY); }
        public static float ToastBar(float t) { return GlassEase.Out.At(t); }
        public static GlassPose Edge(float t) { return Enter(GlassEase.Back.At(t), EdgeX, 0); }
    }
}
