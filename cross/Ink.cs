using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed class InkShape : InkShapeData
    {
        internal Point[] Points;
    }

    internal interface InkSurface : IDisposable
    {
        bool Open(InkPolicy policy);
        void Advance(double now);
    }

    internal sealed class InkPolicy
    {
        internal readonly bool Transparent = true, Topmost = true, ClickThrough = true;
        internal readonly bool Activate = false, Decorated = false;
    }

    internal sealed class Ink : IDisposable
    {
        internal const string Question = InkShared.Question;
        internal const string NoSpace = InkShared.NoSpace;
        internal const string NoOverlay = InkShared.NoOverlay;
        internal const string Note = InkShared.Note;
        internal const string Seen = InkShared.Seen;
        internal const string Description = InkShared.Description;
        internal const string Schema = InkShared.Schema;
        internal static readonly string ClaudeTools = InkShared.ClaudeTools;
        internal static readonly string Tools = InkShared.Tools;
        internal static readonly string Listing = InkShared.Listing;
        internal const string Teaching = InkShared.Teaching;
        internal const int TeachingBudget = InkShared.TeachingBudget;
        internal const string BadShapes = InkShared.BadShapes;
        internal const string Permission = "I can't read Esc. Say clear to wipe my drawing, or allow Capri in System Settings > Privacy & Security > Input Monitoring to use Esc.";
        internal const double EscHold = InkShared.EscHold;
        internal static Func<bool> Active = delegate { return false; };
        internal static Func<string> Layout = delegate { return ""; };
        internal Func<double> Time = delegate { return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; };
        internal Func<bool> Allowed = CGPreflightListenEventAccess;
        internal Func<bool> RequestAccess = CGRequestListenEventAccess;
        internal Func<bool> EscDown = delegate { return CGEventSourceKeyState(1, 53); };
        internal Func<List<InkStroke>, Func<double>, Action, InkSurface> Make;
        internal Action<string> Failed;
        internal Action<string> Notice;
        internal static Func<IntPtr, string, bool?, bool> Message = NativeMessage;
        private List<InkStroke> strokes = new List<InkStroke>();
        private InkSurface surface;
        private double escFrom = -1;
        private bool permissionSaid;
        internal bool Has { get { return strokes.Count != 0; } }
        internal int Count { get { return strokes.Count; } }
        internal bool Moving { get { double now = Time(); return strokes.Exists(stroke => now < stroke.Born + InkStroke.Seconds); } }

        internal static string Context() { return Layout(); }

        internal static ToolArguments Request(string text) { return InkShared.Request(text, Active); }
        internal static bool Teaches(string description) { return InkShared.Teaches(description); }
        internal static string Explained(string result, List<InkShape> shapes) { return InkShared.Explained(result, shapes); }

        internal static bool ScreenRequest(string text) { return InkShared.ScreenRequest(text, Active); }

        internal static bool Valid(ToolArguments args) { return InkShared.Valid(args); }

        internal static List<InkShape> Parse(string text) { return InkShared.Parse(text, Shape); }

        private static InkShape Shape(string kind, double[] coordinates, string text)
        {
            Point[] points = new Point[coordinates.Length / 2];
            for (int pointIndex = 0; pointIndex < points.Length; pointIndex++) points[pointIndex] = new Point((float)coordinates[pointIndex * 2], (float)coordinates[pointIndex * 2 + 1]);
            return new InkShape { Kind = kind, Points = points, Coordinates = coordinates, Text = text };
        }

        internal static List<InkStroke> Plan(List<InkShape> shapes, double born)
        {
            var plan = new List<InkStroke>();
            foreach (InkShape shape in shapes)
            {
                var stroke = new InkStroke(shape, born);
                if (stroke.Length > 0) plan.Add(stroke);
            }
            return plan;
        }

        private bool Access()
        {
            if (Allowed()) return true;
            if (!permissionSaid)
            {
                permissionSaid = true;
                try { RequestAccess(); }
                catch (Exception) { }
                if (Notice != null) Notice(Permission);
            }
            return false;
        }

        internal string Draw(List<InkShape> shapes, bool add)
        {
            if (shapes.Count == 0) return BadShapes;
            InkSurface opened = null;
            try
            {
                var fresh = Plan(shapes, Time());
                if (fresh.Count == 0) return BadShapes;
                var drawing = add ? new List<InkStroke>(strokes) : new List<InkStroke>();
                drawing.AddRange(fresh);
                opened = Make(drawing, Time, Broken);
                if (opened == null) return NoSpace;
                if (!opened.Open(new InkPolicy())) { opened.Dispose(); return NoOverlay; }
                if (surface != null) surface.Dispose();
                surface = opened;
                strokes = drawing;
                escFrom = -1;
                Access();
                return add ? InkShared.Added : InkShared.Drew;
            }
            catch (Exception)
            {
                if (opened != null) opened.Dispose();
                return NoOverlay;
            }
        }

        internal void Step(double now)
        {
            if (!Has) return;
            if (!Access() || !EscDown()) escFrom = -1;
            else
            {
                if (escFrom < 0) escFrom = now;
                if (now - escFrom >= EscHold) { Clear(); return; }
            }
            if (surface != null) surface.Advance(now);
        }

        private void Broken()
        {
            Clear();
            if (Failed != null) Failed(NoOverlay);
        }

        internal string Clear()
        {
            InkSurface old = surface;
            surface = null;
            strokes.Clear();
            escFrom = -1;
            if (old != null) old.Dispose();
            return InkShared.Cleared;
        }

        public void Dispose() { Clear(); }

        internal static bool Through(Window window, bool through = true)
        {
            return Through(window.TryGetPlatformHandle(), through);
        }

        internal static bool Through(IPlatformHandle handle, bool through = true)
        {
            IntPtr native = handle is IMacOSTopLevelPlatformHandle mac ? mac.NSWindow : handle != null && handle.HandleDescriptor == "NSWindow" ? handle.Handle : IntPtr.Zero;
            if (native == IntPtr.Zero) return false;
            Message(native, "setIgnoresMouseEvents:", through);
            if (through) Message(native, "setHidesOnDeactivate:", false);
            return Message(native, "ignoresMouseEvents", null) == through;
        }

        private static bool NativeMessage(IntPtr receiver, string selector, bool? value)
        {
            IntPtr name = sel_registerName(selector);
            if (value.HasValue) { SetBool(receiver, name, value.Value); return true; }
            return GetBool(receiver, name);
        }

        [DllImport("/usr/lib/libobjc.A.dylib")] private static extern IntPtr sel_registerName(string name);
        [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")] private static extern void SetBool(IntPtr receiver, IntPtr selector, [MarshalAs(UnmanagedType.I1)] bool value);
        [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
        [return: MarshalAs(UnmanagedType.I1)] private static extern bool GetBool(IntPtr receiver, IntPtr selector);
        [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
        [return: MarshalAs(UnmanagedType.I1)] private static extern bool CGPreflightListenEventAccess();
        [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
        [return: MarshalAs(UnmanagedType.I1)] private static extern bool CGRequestListenEventAccess();
        [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
        [return: MarshalAs(UnmanagedType.I1)] private static extern bool CGEventSourceKeyState(int state, ushort key);

        internal static void Check(List<string> checks)
        {
            var good = Parse("line 1 2 3 4; arrow(10,20,30,40); circle [10,20,50,60]; box 80 90 20 30; path 0 0 10 20 30 40; text 12 15 \"hi; choom\"");
            if (good.Count != 6 || good[4].Points.Length != 3 || good[5].Text != "hi; choom") throw new Exception("Ink lost a good shape or its text.");
            if (Parse("line 1 2 3 4; triangle 1 2 3 4; circle 1 1 1 9; path 1 2 3; line NaN 2 3 4; text 10 20 hi; arrow bad; box 10 20 30 40").Count != 3 || Parse("").Count != 0 || Parse("[]").Count != 0) throw new Exception("Bad ink spoiled good shapes.");
            if (Parse("LINE -1.5 +2 3e1 4\nbox (1, 2, 3, 4)\npath [1,2], [3,4], [5,6]").Count != 3) throw new Exception("Ink lost loose numbers.");
            var plan = Plan(good, 10);
            if (plan.Count != 6) throw new Exception("Ink lost a stroke.");
            foreach (InkStroke stroke in plan)
            {
                double before = -1;
                for (int step = 0; step <= 11; step++)
                {
                    double distance = stroke.Shown(10 + step * 0.05);
                    if (distance < before || distance > stroke.Length) throw new Exception("Ink clock moved backwards.");
                    before = distance;
                }
                if (Math.Abs(before - stroke.Length) > 0.001 || stroke.Tip(10 + InkStroke.Seconds + 0.01) != stroke.End) throw new Exception("Ink missed its last point.");
            }
            var path = new InkStroke(Parse("path 0 0 10 0 10 10")[0], 0);
            if (path.Tip(0.275) != new Point(10, 0) || path.Shown(0) != 0 || path.Shown(99) != 20) throw new Exception("Ink did not reveal by distance.");
            var bent = new InkStroke(Parse("path 0 0 1 0 1 7")[0], 0);
            if (bent.Length != 8 || bent.Tip(InkStroke.Seconds / 8) != new Point(1, 0)) throw new Exception("Ink skipped a path corner.");
            var monitor = new PixelRect(0, 0, 100, 100);
            if (!bent.Touches(monitor) || new InkStroke(Parse("box -50 -50 150 150")[0], 0).Touches(monitor) || !new InkStroke(Parse("line -20 50 120 50")[0], 0).Touches(monitor)) throw new Exception("Ink mistook blank monitor space for a stroke.");
            var messageWas = Message;
            try
            {
                var messages = new List<string>();
                bool ignores = false;
                Message = (receiver, selector, value) => { if (receiver != new IntPtr(12)) throw new Exception("Ink used the wrong native window."); messages.Add(selector + ":" + value); if (selector == "setIgnoresMouseEvents:") ignores = value.Value; return ignores; };
                if (!Through(new PlatformHandle(new IntPtr(12), "NSWindow")) || messages.Count != 3 || messages[0] != "setIgnoresMouseEvents::True" || messages[1] != "setHidesOnDeactivate::False" || messages[2] != "ignoresMouseEvents:") throw new Exception("Ink did not set and verify native click-through.");
                if (!Through(new PlatformHandle(new IntPtr(12), "NSWindow"), false) || ignores || messages.Count != 5 || messages[3] != "setIgnoresMouseEvents::False" || messages[4] != "ignoresMouseEvents:") throw new Exception("Native click-through did not restore clicks.");
                if (Through(new PlatformHandle(new IntPtr(12), "XID"))) throw new Exception("Ink treated a foreign handle as NSWindow.");
            }
            finally { Message = messageWas; }
            double now = 10;
            bool down = false, allowed = false;
            int requests = 0;
            var notices = new List<string>();
            var made = new List<Probe>();
            using (var ink = new Ink())
            {
                ink.Time = () => now;
                ink.Allowed = () => allowed;
                ink.RequestAccess = () => { requests++; return false; };
                ink.Notice = line => notices.Add(line);
                ink.EscDown = () => { if (!allowed) throw new Exception("Ink read Esc without listen access."); return down; };
                ink.Make = (drawing, time, broken) => { var probe = new Probe(); made.Add(probe); return probe; };
                if (ink.Draw(Parse("line NaN 0 0 0"), false) != BadShapes || made.Count != 0 || !Valid(new ToolArguments { Action = "ADD" }) || Valid(new ToolArguments { Action = "erase" })) throw new Exception("Ink accepted bad input.");
                if (ink.Draw(good, false) != "Drew on your screen." || ink.Count != 6 || !made[0].Safe || requests != 1 || notices.Count != 1 || notices[0] != Permission) throw new Exception("Ink did not draw without listen access and explain clear once.");
                down = true; ink.Step(20); ink.Step(22);
                if (!ink.Has || made[0].Steps != 2 || made[0].Closed || requests != 1 || notices.Count != 1) throw new Exception("Missing listen access stopped ink or repeated its request.");
                if (ink.Draw(Parse("line 0 0 1 1"), true) != "Added to my drawing." || ink.Count != 7 || !made[0].Closed) throw new Exception("Ink add lost its old drawing.");
                if (requests != 1 || notices.Count != 1) throw new Exception("Adding ink asked for listen access again.");
                if (ink.Clear() != "Cleared my drawing." || ink.Has || !made[1].Closed) throw new Exception("Clear needed listen access.");
                if (ink.Draw(good, false) != "Drew on your screen." || requests != 1 || notices.Count != 1) throw new Exception("Drawing after clear asked for listen access again.");
                allowed = true;
                down = true; ink.Step(20); ink.Step(20.5);
                down = false; ink.Step(20.6);
                if (!ink.Has) throw new Exception("An Esc tap cleared ink.");
                down = true; ink.Step(21); ink.Step(21.71);
                if (ink.Has || !made[2].Closed) throw new Exception("Holding Esc did not clear ink.");
                ink.Draw(good, false);
                if (ink.Clear() != "Cleared my drawing." || ink.Has || !made[3].Closed) throw new Exception("Clear left ink behind.");
                ink.Draw(good, false);
                now++;
                if (ink.Draw(Parse("line 0 0 2 2"), false) != "Drew on your screen." || ink.Count != 1 || !made[4].Closed) throw new Exception("Replace kept old ink.");
                string failure = null;
                ink.Failed = line => failure = line;
                down = true; ink.Step(now);
                allowed = false; ink.Step(now + 1);
                if (!ink.Has || failure != null || made[5].Closed || requests != 1 || notices.Count != 1) throw new Exception("Revoked listen access erased ink or repeated its request.");
                allowed = true; ink.Step(now + 2);
                if (!ink.Has) throw new Exception("Lost listen access kept an old Esc hold.");
                ink.Clear();
                allowed = true;
                ink.Make = (drawing, time, broken) => null;
                if (ink.Draw(good, false) != NoSpace || ink.Has) throw new Exception("Ink drew outside its screen.");
                ink.Make = (drawing, time, broken) => new Probe { Works = false };
                if (ink.Draw(good, false) != NoOverlay || ink.Has) throw new Exception("A broken overlay reported success.");
            }
            var first = new PixelRect(0, 0, 100, 100);
            var second = new PixelRect(-200, -50, 100, 100);
            var rooms = new List<PixelRect>();
            var overlays = new List<Probe>();
            using (var ink = new Ink())
            {
                ink.Time = () => now;
                ink.Allowed = () => true;
                ink.EscDown = () => false;
                ink.Make = (drawing, time, broken) =>
                {
                    var screens = new InkScreens();
                    foreach (PixelRect room in new[] { first, second })
                        screens.Add(room, drawing, () => { rooms.Add(room); var probe = new Probe(); overlays.Add(probe); return probe; });
                    return screens.Any ? screens : null;
                };
                if (ink.Draw(Parse("line -180 -25 -120 25"), false) != "Drew on your screen." || rooms.Count != 1 || rooms[0] != second || !overlays[0].Safe) throw new Exception("Ink dropped a second-monitor stroke.");
                ink.Step(now);
                if (overlays[0].Steps != 1) throw new Exception("Ink did not advance its second-monitor overlay.");
                if (ink.Draw(Parse("line 20 20 50 50"), true) != "Added to my drawing." || ink.Count != 2 || rooms.Count != 3 || rooms[1] != first || rooms[2] != second || !overlays[0].Closed || !overlays[1].Safe || !overlays[2].Safe) throw new Exception("Adding ink lost one monitor's overlay.");
                ink.Step(now);
                if (overlays[1].Steps != 1 || overlays[2].Steps != 1) throw new Exception("Ink did not advance every overlay.");
                ink.Clear();
                if (!overlays[1].Closed || !overlays[2].Closed || ink.Has) throw new Exception("Clear left a monitor's overlay open.");
                if (ink.Draw(Parse("line 300 300 320 320"), false) != NoSpace || ink.Has) throw new Exception("Ink reported a monitor outside its layout.");
                ink.Make = (drawing, time, broken) =>
                {
                    var screens = new InkScreens();
                    screens.Add(first, drawing, () => { var probe = new Probe(); overlays.Add(probe); return probe; });
                    screens.Add(second, drawing, () => { var probe = new Probe { Works = false }; overlays.Add(probe); return probe; });
                    return screens;
                };
                if (ink.Draw(Parse("line -120 25 20 25"), false) != NoOverlay || ink.Has || !overlays[3].Closed || !overlays[4].Closed) throw new Exception("A failed monitor left a partial drawing open.");
            }
            bool macWas = Hands.OnMac;
            var drawWas = Hands.Draw;
            var activeWas = Active;
            try
            {
                Hands.Draw = args => "ink seam";
                Hands.OnMac = true;
                if (Hands.Unable("draw", new ToolArguments()) != null || Hands.Do("draw", new ToolArguments()) != "ink seam" || !Hands.Note.Contains(Note) || !Hands.Tools.Contains("\"draw\"")) throw new Exception("Mac drawing stayed missing.");
                Active = () => true;
                string tool;
                ToolArguments args;
                if (!Hands.Heard("clear your drawing", out tool, out args) || tool != "draw" || args.Action != "clear" || Request("remove it").Action != "clear") throw new Exception("A clear request did not reach ink.");
                Hands.OnMac = false;
                if (Hands.Unable("draw", new ToolArguments()) == null || Hands.Note.Contains(Note) || Hands.Tools.Contains("\"draw\"")) throw new Exception("Linux drawing gap changed.");
            }
            finally { Hands.OnMac = macWas; Hands.Draw = drawWas; Active = activeWas; }
            checks.Add("PASS Mac ink: shapes, timed strokes, click-through, add, replace, clear, optional listen access, one permission request, held Esc and platform lists");
            checks.Add("PASS ink draws on the second monitor, keeps both monitors on add, advances and clears every overlay, and closes partial failures");
        }

        private sealed class Probe : InkSurface
        {
            internal bool Safe, Closed, Works = true;
            internal int Steps;
            public bool Open(InkPolicy policy) { Safe = policy.Transparent && policy.Topmost && policy.ClickThrough && !policy.Activate && !policy.Decorated; return Works && Safe; }
            public void Advance(double now) { Steps++; }
            public void Dispose() { Closed = true; }
        }
    }

    internal sealed class InkScreens : InkSurface
    {
        private readonly List<InkSurface> windows = new List<InkSurface>();
        private bool closed;
        internal bool Any { get { return windows.Count != 0; } }

        internal void Add(PixelRect room, List<InkStroke> drawing, Func<InkSurface> make)
        {
            if (drawing.Exists(stroke => stroke.Touches(room))) windows.Add(make());
        }

        public bool Open(InkPolicy policy)
        {
            foreach (InkSurface window in windows) if (!window.Open(policy)) return false;
            return Any;
        }

        public void Advance(double now) { foreach (InkSurface window in windows) { if (closed) break; window.Advance(now); } }
        public void Dispose() { if (closed) return; closed = true; foreach (InkSurface window in windows) window.Dispose(); }
    }

    internal sealed class InkStroke
    {
        internal const double Seconds = 0.55;
        internal readonly double Born, Length;
        internal readonly Rect Bounds;
        private readonly List<Point[]> contours = new List<Point[]>();
        internal Point End { get { var last = contours[contours.Count - 1]; return last[last.Length - 1]; } }

        internal InkStroke(InkShape shape, double born)
        {
            Born = born;
            using var path = new SKPath();
            Point first = shape.Points[0], last = shape.Points[shape.Points.Length - 1];
            if (shape.Kind == "text")
            {
                using var paint = new SKPaint { TextSize = 28, Typeface = SKTypeface.Default, IsAntialias = true };
                using var letters = paint.GetTextPath(shape.Text, (float)first.X, (float)first.Y - paint.FontMetrics.Top);
                path.AddPath(letters);
            }
            else if (shape.Kind == "box" || shape.Kind == "circle")
            {
                var box = new SKRect((float)Math.Min(first.X, last.X), (float)Math.Min(first.Y, last.Y), (float)Math.Max(first.X, last.X), (float)Math.Max(first.Y, last.Y));
                if (shape.Kind == "box") path.AddRect(box); else path.AddOval(box);
                if (shape.Kind == "box") contours.Add(new[] { new Point(box.Left, box.Top), new Point(box.Right, box.Top), new Point(box.Right, box.Bottom), new Point(box.Left, box.Bottom), new Point(box.Left, box.Top) });
            }
            else
            {
                path.MoveTo((float)first.X, (float)first.Y);
                for (int i = 1; i < shape.Points.Length; i++) path.LineTo((float)shape.Points[i].X, (float)shape.Points[i].Y);
                contours.Add(shape.Points);
                if (shape.Kind == "arrow")
                {
                    double angle = Math.Atan2(last.Y - first.Y, last.X - first.X), head = Math.Min(18, ((Avalonia.Vector)(last - first)).Length / 3);
                    path.MoveTo((float)(last.X - head * Math.Cos(angle - 0.5)), (float)(last.Y - head * Math.Sin(angle - 0.5)));
                    path.LineTo((float)last.X, (float)last.Y);
                    path.LineTo((float)(last.X - head * Math.Cos(angle + 0.5)), (float)(last.Y - head * Math.Sin(angle + 0.5)));
                    contours.Add(new[] { new Point(last.X - head * Math.Cos(angle - 0.5), last.Y - head * Math.Sin(angle - 0.5)), last, new Point(last.X - head * Math.Cos(angle + 0.5), last.Y - head * Math.Sin(angle + 0.5)) });
                }
            }
            if (shape.Kind == "text" || shape.Kind == "circle")
            {
                using var measure = new SKPathMeasure(path, false);
                do
                {
                    float length = measure.Length;
                    if (!float.IsFinite(length) || length <= 0) continue;
                    int count = (int)Math.Clamp(Math.Ceiling(length / 2), 1, 16384);
                    var points = new Point[count + 1];
                    for (int i = 0; i <= count; i++)
                    {
                        SKPoint point = measure.GetPosition(length * i / count);
                        points[i] = new Point(point.X, point.Y);
                    }
                    contours.Add(points);
                } while (measure.NextContour());
            }
            foreach (Point[] points in contours)
                for (int i = 1; i < points.Length; i++) Length += ((Avalonia.Vector)(points[i] - points[i - 1])).Length;
            SKRect bounds = path.Bounds;
            Bounds = new Rect(bounds.Left - 12, bounds.Top - 12, bounds.Width + 24, bounds.Height + 24);
        }

        internal double Shown(double now) { return Length * Math.Clamp((now - Born) / Seconds, 0, 1); }

        private static bool Edge(double direction, double distance, ref double from, ref double to)
        {
            if (direction == 0) return distance >= 0;
            double along = distance / direction;
            if (direction < 0) { if (along > to) return false; if (along > from) from = along; }
            else { if (along < from) return false; if (along < to) to = along; }
            return true;
        }

        internal bool Touches(PixelRect monitor)
        {
            var area = new Rect(monitor.X - 5, monitor.Y - 5, monitor.Width + 10, monitor.Height + 10);
            foreach (Point[] points in contours)
                for (int i = 1; i < points.Length; i++)
                {
                    Point first = points[i - 1], second = points[i];
                    double across = second.X - first.X, down = second.Y - first.Y, from = 0, to = 1;
                    if (Edge(-across, first.X - area.Left, ref from, ref to) && Edge(across, area.Right - first.X, ref from, ref to) && Edge(-down, first.Y - area.Top, ref from, ref to) && Edge(down, area.Bottom - first.Y, ref from, ref to)) return true;
                }
            return false;
        }

        internal Point Tip(double now)
        {
            double left = Shown(now);
            // Fully shown, the tip is the end itself: walking there by distance can land a rounding step short of it.
            if (left >= Length) return End;
            foreach (Point[] points in contours)
                for (int i = 1; i < points.Length; i++)
                {
                    double length = ((Avalonia.Vector)(points[i] - points[i - 1])).Length;
                    if (left <= length && length > 0) return points[i - 1] + (points[i] - points[i - 1]) * (left / length);
                    left -= length;
                }
            return End;
        }

        internal void Paint(DrawingContext graphics, double now)
        {
            double left = Shown(now);
            if (left <= 0) return;
            var geometry = new StreamGeometry();
            using (var pen = geometry.Open())
                foreach (Point[] points in contours)
                {
                    pen.BeginFigure(points[0], false);
                    for (int i = 1; i < points.Length && left > 0; i++)
                    {
                        double length = ((Avalonia.Vector)(points[i] - points[i - 1])).Length;
                        if (length <= 0) continue;
                        pen.LineTo(left < length ? points[i - 1] + (points[i] - points[i - 1]) * (left / length) : points[i]);
                        left -= length;
                    }
                    pen.EndFigure(false);
                }
            foreach (var layer in new[] { (24, 10.0), (65, 6.0), (255, 2.5) })
                graphics.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)layer.Item1, Look.Pink.R, Look.Pink.G, Look.Pink.B)), layer.Item2, null, PenLineCap.Round, PenLineJoin.Round), geometry);
        }
    }

    internal sealed class InkWindow : PassiveWindow, InkSurface
    {
        private readonly PixelRect room;
        private readonly double scale;
        private readonly Action broken;
        private readonly Canvas face;
        private bool finished;

        internal InkWindow(PixelRect room, double scale, List<InkStroke> drawing, Func<double> time, Action broken)
        {
            this.room = room;
            this.scale = scale;
            this.broken = broken;
            face = new Canvas(drawing, time, room, scale);
            Content = face;
        }

        public bool Open(InkPolicy policy)
        {
            Look.Overlay(this, "Capri drawing");
            Background = policy.Transparent ? Brushes.Transparent : Brushes.Black;
            Topmost = policy.Topmost;
            WindowDecorations = policy.Decorated ? Avalonia.Controls.WindowDecorations.Full : Avalonia.Controls.WindowDecorations.None;
            ShowActivated = policy.Activate;
            Focusable = false;
            IsHitTestVisible = false;
            Width = room.Width / scale;
            Height = room.Height / scale;
            if (!policy.ClickThrough || !Ink.Through(this)) return false;
            Position = room.Position;
            Show();
            Position = room.Position;
            if (ActualTransparencyLevel != WindowTransparencyLevel.Transparent || !Ink.Through(this)) { Close(); return false; }
            return IsVisible;
        }

        public void Advance(double now)
        {
            try
            {
                if (!IsVisible) broken();
                else if (!finished) { face.InvalidateVisual(); finished = !face.Moving(now); }
            }
            catch (Exception) { broken(); }
        }

        public void Dispose() { Close(); }

        private sealed class Canvas : Control
        {
            private readonly List<InkStroke> drawing;
            private readonly Func<double> time;
            private readonly PixelRect room;
            private readonly double scale;

            internal Canvas(List<InkStroke> drawing, Func<double> time, PixelRect room, double scale) { this.drawing = drawing; this.time = time; this.room = room; this.scale = scale; }
            internal bool Moving(double now) { return drawing.Exists(stroke => now < stroke.Born + InkStroke.Seconds); }

            public override void Render(DrawingContext graphics)
            {
                double now = time();
                using (graphics.PushTransform(new Matrix(1 / scale, 0, 0, 1 / scale, -room.X / scale, -room.Y / scale)))
                {
                    foreach (InkStroke stroke in drawing) stroke.Paint(graphics, now);
                    for (int i = drawing.Count - 1; i >= 0; i--)
                    {
                        InkStroke stroke = drawing[i];
                        if (now < stroke.Born || now >= stroke.Born + InkStroke.Seconds) continue;
                        Point tip = stroke.Tip(now);
                        var art = HerCursor.Art;
                        if (art != null) graphics.DrawImage(art, new Rect(0, 0, art.PixelSize.Width, art.PixelSize.Height), new Rect(tip.X - 2, tip.Y - 2, 36, 36));
                        else graphics.DrawEllipse(new SolidColorBrush(Look.Pink), null, tip, 4, 4);
                        break;
                    }
                }
            }
        }
    }

    internal sealed partial class Pet
    {
        private readonly Ink ink = new Ink();

        private void StartInk()
        {
            if (!OperatingSystem.IsMacOS()) return;
            var ticks = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
            Ink.Active = () => ink.Has;
            Ink.Layout = () => Dispatcher.UIThread.Invoke(() =>
            {
                var layout = new StringBuilder("\nFor drawing in chat, coordinates are desktop pixels, including negative positions. Monitor rectangles (left top right bottom):");
                foreach (Screen screen in Screens.All) layout.Append("\n" + screen.Bounds.X + " " + screen.Bounds.Y + " " + screen.Bounds.Right + " " + screen.Bounds.Bottom);
                Screen here = ScreenHere();
                if (here != null) layout.Append("\nThey're on " + here.Bounds.X + " " + here.Bounds.Y + " " + here.Bounds.Right + " " + here.Bounds.Bottom + ", so draw there unless they say otherwise.");
                return layout.ToString();
            });
            ink.Make = (drawing, time, broken) =>
            {
                var screens = new InkScreens();
                foreach (Screen screen in Screens.All)
                    screens.Add(screen.Bounds, drawing, () => new InkWindow(screen.Bounds, screen.Scaling > 0 ? screen.Scaling : 1, drawing, time, broken));
                return screens.Any ? screens : null;
            };
            ink.Notice = line => Talk.Notice("(drawing)", line);
            ink.Failed = line => { ticks.Stop(); Talk.Answer("(drawing)", line); };
            ticks.Tick += delegate { try { ink.Step(ink.Time()); ticks.Interval = TimeSpan.FromMilliseconds(ink.Moving ? 25 : 100); if (!ink.Has) ticks.Stop(); } catch (Exception) { ink.Clear(); ticks.Stop(); Talk.Answer("(drawing)", Ink.NoOverlay); } };
            Hands.Draw = args =>
            {
                args = args ?? new ToolArguments();
                if (!Ink.Valid(args)) return "Couldn't read that drawing action.";
                if (string.Equals(args.Action, "clear", StringComparison.OrdinalIgnoreCase)) return Dispatcher.UIThread.Invoke(() => { ticks.Stop(); return ink.Clear(); });
                if (args.Shapes == null && !string.IsNullOrWhiteSpace(args.Description))
                {
                    if (Ink.ScreenRequest(args.Description)) return Hands.Work(args.Description, args.Asked);
                    bool teaching = Ink.Teaches(args.Description);
                    var calls = new List<KeyValuePair<string, ToolArguments>>();
                    string composed = Brain.Step((teaching ? Ink.Teaching : "") + "Compose their requested screen drawing with draw. Supply shapes, not description. Use paths for freehand art. " + Ink.Description + Ink.Context(), args.Description, Ink.Tools, Ink.ClaudeTools, Ink.Listing, calls, teaching ? Ink.TeachingBudget : 400);
                    if (calls.Count == 0) calls.AddRange(Hands.Written(composed));
                    var drawing = new List<InkShape>();
                    foreach (var call in calls) if (call.Key == "draw" && call.Value != null) drawing.AddRange(Ink.Parse(call.Value.Shapes));
                    string result = Dispatcher.UIThread.Invoke(() => { string made = ink.Draw(drawing, string.Equals(args.Action, "add", StringComparison.OrdinalIgnoreCase)); if (ink.Has) { ticks.Interval = TimeSpan.FromMilliseconds(25); ticks.Start(); } return made; });
                    return teaching ? Ink.Explained(result, drawing) : result;
                }
                if (args.Shapes == null) return Ink.Question;
                return Dispatcher.UIThread.Invoke(() => { string made = ink.Draw(Ink.Parse(args.Shapes), string.Equals(args.Action, "add", StringComparison.OrdinalIgnoreCase)); if (ink.Has) { ticks.Interval = TimeSpan.FromMilliseconds(25); ticks.Start(); } return made; });
            };
            Closed += delegate { ticks.Stop(); ink.Dispose(); };
        }
    }
}
