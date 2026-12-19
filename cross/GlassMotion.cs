using System;
using System.Collections.Generic;
using System.Drawing;

namespace CapriDesktop
{
    // Pure C# animation math from app/GlassMotion.cs: easing curves, interpolation, animation clocks.
    // Excludes Windows SystemParametersInfoW and touch/mouse input.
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
    internal enum GlassKind { Look, Move }

    // Motion state without Windows-specific platform detection.
    // ponytail: system motion preference query when Cross needs accessibility integration
    internal static class GlassMotion
    {
        private static GlassMotionMode setting = GlassMotionMode.Full;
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

        public static GlassMotionMode Effective { get { return Setting == GlassMotionMode.Auto ? GlassMotionMode.Full : Setting; } }
        internal static bool PointsReduced { get { return Effective != GlassMotionMode.Full; } }
    }
}
