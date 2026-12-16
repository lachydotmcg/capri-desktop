using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class InkShape : InkShapeData
    {
        internal PointF[] Points;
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
        // A diagram's brief, and room for it: a tool call cut off at the budget parses to nothing.
        internal const string Teaching = InkShared.Teaching;
        internal const int TeachingBudget = InkShared.TeachingBudget;
        // A diagram with no app named is hers to draw, however they ask. A chart or graph only counts while it's being made,
        // because "show me the charts" could be anything.
        // These could be about anything, so they only clear her ink while it's up: "remove it", "get rid of that", "clear my screen".
        // Holding Esc wipes her drawing, the way it clears her clones. A tap, like the one that stops a job, leaves it.
        internal const double EscHold = InkShared.EscHold;
        internal static Func<bool> EscDown = delegate { return (Native.GetAsyncKeyState(0x1B) & 0x8000) != 0; };
        internal static Func<Rectangle[]> Monitors = Screens;
        internal static Func<bool> Active = delegate { return false; };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly List<InkStroke> strokes = new List<InkStroke>();
        private readonly List<InkWindow> windows = new List<InkWindow>();
        private volatile InkStroke[] labels = new InkStroke[0];
        internal Action<string> Failed;

        internal bool Has { get { return strokes.Count > 0; } }
        internal bool Moving { get { return Has && clock.Elapsed.TotalSeconds < strokes[strokes.Count - 1].Born + InkStroke.Seconds; } }
        internal Point Tip { get { return Has ? strokes[strokes.Count - 1].Tip(clock.Elapsed.TotalSeconds) : Point.Empty; } }
        internal int Count { get { return strokes.Count; } }
        internal InkWindow[] Windows { get { return windows.ToArray(); } }
        internal bool IsWord(Rectangle box, string text) { return Word(labels, box, text); }

        internal static bool Word(IEnumerable<InkStroke> drawing, Rectangle box, string text)
        {
            string word = Regex.Replace(text ?? "", @"[^\p{L}\p{N}]", "").ToLowerInvariant();
            if (word.Length == 0) return false;
            foreach (InkStroke stroke in drawing)
                if (stroke.Text != null && stroke.Bounds.IntersectsWith(box) && Regex.Replace(stroke.Text, @"[^\p{L}\p{N}]", "").ToLowerInvariant().Contains(word)) return true;
            return false;
        }

        private static Rectangle[] Screens()
        {
            List<Rectangle> monitors = new List<Rectangle>();
            foreach (Screen monitor in Screen.AllScreens) if (monitor.Bounds.Width > 0 && monitor.Bounds.Height > 0) monitors.Add(monitor.Bounds);
            return monitors.ToArray();
        }

        internal static string Context()
        {
            StringBuilder text = new StringBuilder("\nFor drawing in chat, coordinates are desktop pixels, including negative positions. Monitor rectangles (left top right bottom):");
            try
            {
                Rectangle[] monitors = Monitors();
                foreach (Rectangle monitor in monitors) text.Append("\n" + Edges(monitor));
                if (monitors.Length > 1) text.Append("\nThey're on " + Edges(Screen.FromPoint(Cursor.Position).Bounds) + ", so draw there unless they say otherwise.");
            }
            catch (Exception) { text.Append("\nNo monitor layout is available."); }
            return text.ToString();
        }

        private static string Edges(Rectangle monitor) { return monitor.Left + " " + monitor.Top + " " + monitor.Right + " " + monitor.Bottom; }

        internal static Rectangle Desktop() { return Desktop(Monitors()); }

        internal static Rectangle Desktop(Rectangle[] monitors)
        {
            Rectangle desktop = Rectangle.Empty;
            foreach (Rectangle monitor in monitors)
                if (monitor.Width > 0 && monitor.Height > 0) desktop = desktop.IsEmpty ? monitor : Rectangle.Union(desktop, monitor);
            return desktop;
        }

        internal static ToolArguments Request(string text) { return InkShared.Request(text, Active); }

        // A diagram, or anything else drawn to teach them something, gets talked through.
        internal static bool Teaches(string description) { return InkShared.Teaches(description); }

        // What's written on it goes in the result, so her reply goes by what's really on screen. It reads fine shown as it is.
        internal static string Explained(string result, List<InkShape> shapes) { return InkShared.Explained(result, shapes); }

        internal static bool ScreenRequest(string text) { return InkShared.ScreenRequest(text, Active); }

        internal static bool Valid(ToolArguments args) { return InkShared.Valid(args); }

        internal static List<InkShape> Parse(string text) { return InkShared.Parse(text, Shape); }

        private static InkShape Shape(string kind, double[] coordinates, string text)
        {
            PointF[] points = new PointF[coordinates.Length / 2];
            for (int pointIndex = 0; pointIndex < points.Length; pointIndex++) points[pointIndex] = new PointF((float)coordinates[pointIndex * 2], (float)coordinates[pointIndex * 2 + 1]);
            return new InkShape { Kind = kind, Points = points, Coordinates = coordinates, Text = text };
        }

        internal static List<InkShape> Map(IEnumerable<InkShape> shapes, Picture picture, bool grid)
        {
            List<InkShape> mapped = new List<InkShape>();
            if (picture != null && (picture.Size.Width <= 0 || picture.Size.Height <= 0 || picture.Area.Width <= 0 || picture.Area.Height <= 0)) return mapped;
            foreach (InkShape shape in shapes)
            {
                PointF[] points = new PointF[shape.Points.Length];
                for (int mappingIndex = 0; mappingIndex < points.Length; mappingIndex++)
                {
                    PointF source = shape.Points[mappingIndex];
                    double x = shape.Coordinates == null ? source.X : shape.Coordinates[mappingIndex * 2], y = shape.Coordinates == null ? source.Y : shape.Coordinates[mappingIndex * 2 + 1];
                    points[mappingIndex] = picture == null ? source : picture.ToScreen(grid ? x * picture.Size.Width / 100 : x, grid ? y * picture.Size.Height / 100 : y);
                }
                mapped.Add(new InkShape { Kind = shape.Kind, Text = shape.Text, Points = points });
            }
            return mapped;
        }

        internal static InkShape At(Target target, string kind)
        {
            if (target == null || target.Box.Width <= 0 || target.Box.Height <= 0) return null;
            Rectangle box = target.Box;
            string shape = (kind ?? "circle").ToLowerInvariant();
            if (shape == "line") return new InkShape { Kind = shape, Points = new[] { new PointF(box.Left, box.Bottom), new PointF(box.Right, box.Bottom) } };
            if (shape == "arrow") return new InkShape { Kind = shape, Points = new[] { new PointF(box.Left + box.Width / 2f, box.Top - Math.Max(24, box.Height)), new PointF(box.Left + box.Width / 2f, box.Top) } };
            if (shape != "circle" && shape != "box") return null;
            return new InkShape { Kind = shape, Points = new[] { new PointF(box.Left - 3, box.Top - 3), new PointF(box.Right + 3, box.Bottom + 3) } };
        }

        internal static Rectangle[] Covered(IEnumerable<InkStroke> drawing, Rectangle[] monitors)
        {
            List<Rectangle> covered = new List<Rectangle>();
            foreach (Rectangle monitor in monitors)
            {
                if (monitor.Width <= 0 || monitor.Height <= 0) continue;
                foreach (InkStroke stroke in drawing)
                    if (stroke.Touches(monitor)) { covered.Add(monitor); break; }
            }
            return covered.ToArray();
        }

        // Her window only covers what she drew. A monitor of clear glass would hold 33 MB on a 4K screen and slow a game under it, for as long as a drawing stays up.
        private static Rectangle Room(Rectangle monitor, List<InkStroke> drawing)
        {
            Rectangle room = Rectangle.Empty;
            foreach (InkStroke stroke in drawing)
            {
                if (!stroke.Touches(monitor)) continue;
                Rectangle part = Rectangle.Intersect(Rectangle.Round(stroke.Bounds), monitor);
                room = room.IsEmpty ? part : Rectangle.Union(room, part);
            }
            return room;
        }

        internal string Draw(List<InkShape> shapes, bool add)
        {
            if (shapes.Count == 0) return InkShared.BadShapes;
            List<InkStroke> fresh = new List<InkStroke>();
            List<InkWindow> opened = new List<InkWindow>();
            try
            {
                double born = clock.Elapsed.TotalSeconds;
                foreach (InkShape shape in shapes)
                {
                    try { InkStroke stroke = new InkStroke(shape, born); if (stroke.Length > 0) fresh.Add(stroke); }
                    catch (ArgumentException) { }
                }
                if (fresh.Count == 0) return InkShared.BadShapes;
                Rectangle[] monitors = Monitors();
                if (Covered(fresh, monitors).Length == 0) return NoSpace;
                List<InkStroke> drawing = add ? new List<InkStroke>(strokes) : new List<InkStroke>();
                drawing.AddRange(fresh);
                foreach (Rectangle monitor in Covered(drawing, monitors))
                {
                    InkWindow window = new InkWindow(Room(monitor, drawing), drawing, clock);
                    opened.Add(window);
                    window.Failed = Broken;
                    window.Open();
                }
                foreach (InkWindow previous in windows) previous.Dispose();
                windows.Clear();
                windows.AddRange(opened);
                strokes.Clear();
                strokes.AddRange(drawing);
                labels = drawing.FindAll(delegate(InkStroke label) { return label.Text != null; }).ToArray();
                return add ? InkShared.Added : InkShared.Drew;
            }
            catch (Exception)
            {
                foreach (InkWindow failed in opened) failed.Dispose();
                return NoOverlay;
            }
        }

        private void Broken()
        {
            Clear();
            Action<string> failed = Failed;
            if (failed != null) failed(NoOverlay);
        }

        internal string Clear()
        {
            foreach (InkWindow window in windows) window.Dispose();
            windows.Clear();
            strokes.Clear();
            labels = new InkStroke[0];
            return InkShared.Cleared;
        }

        public void Dispose() { Clear(); }
    }

    internal sealed class InkStroke
    {
        internal const double Seconds = 0.55;
        internal readonly double Born, Length;
        internal readonly RectangleF Bounds;
        internal readonly string Text;
        private readonly PointF[] points;
        private readonly byte[] types;

        internal InkStroke(InkShape shape, double born)
        {
            Born = born;
            Text = shape.Kind == "text" ? shape.Text : null;
            using (GraphicsPath path = new GraphicsPath())
            {
                PointF first = shape.Points[0];
                if (shape.Kind == "text")
                {
                    using (FontFamily font = FontFamily.GenericSansSerif)
                    using (StringFormat format = StringFormat.GenericTypographic) path.AddString(shape.Text, font, (int)FontStyle.Regular, 28, first, format);
                }
                else if (shape.Kind == "circle" || shape.Kind == "box")
                {
                    PointF corner = shape.Points[1];
                    RectangleF box = RectangleF.FromLTRB(Math.Min(first.X, corner.X), Math.Min(first.Y, corner.Y), Math.Max(first.X, corner.X), Math.Max(first.Y, corner.Y));
                    if (shape.Kind == "circle") path.AddEllipse(box); else path.AddRectangle(box);
                }
                else
                {
                    path.AddLines(shape.Points);
                    if (shape.Kind == "arrow")
                    {
                        PointF tip = shape.Points[1];
                        double angle = Math.Atan2(tip.Y - first.Y, tip.X - first.X);
                        float head = (float)Math.Min(18, Math.Sqrt((tip.X - first.X) * (tip.X - first.X) + (tip.Y - first.Y) * (tip.Y - first.Y)) / 3);
                        path.StartFigure();
                        path.AddLines(new[] { new PointF(tip.X - head * (float)Math.Cos(angle - 0.5), tip.Y - head * (float)Math.Sin(angle - 0.5)), tip, new PointF(tip.X - head * (float)Math.Cos(angle + 0.5), tip.Y - head * (float)Math.Sin(angle + 0.5)) });
                    }
                }
                path.Flatten(null, 0.6f);
                if (path.PointCount == 0) { points = new PointF[0]; types = new byte[0]; return; }
                List<PointF> flat = new List<PointF>();
                List<byte> moves = new List<byte>();
                PointF[] source = path.PathPoints;
                byte[] marks = path.PathTypes;
                PointF start = source[0];
                double length = 0;
                for (int flatIndex = 0; flatIndex < source.Length; flatIndex++)
                {
                    bool move = (marks[flatIndex] & 7) == 0;
                    if (move) start = source[flatIndex];
                    else length += Distance(source[flatIndex - 1], source[flatIndex]);
                    flat.Add(source[flatIndex]);
                    moves.Add(move ? (byte)0 : (byte)1);
                    if ((marks[flatIndex] & 128) != 0) { length += Distance(source[flatIndex], start); flat.Add(start); moves.Add(1); }
                }
                points = flat.ToArray();
                types = moves.ToArray();
                Length = length;
                RectangleF bounds = path.GetBounds();
                bounds.Inflate(12, 12);
                Bounds = bounds;
            }
        }

        private static double Distance(PointF first, PointF second) { double across = second.X - first.X, down = second.Y - first.Y; return Math.Sqrt(across * across + down * down); }

        private static bool ClipAxis(double direction, double distance, ref double from, ref double to)
        {
            if (direction == 0) return distance >= 0;
            double along = distance / direction;
            if (direction < 0) { if (along > to) return false; if (along > from) from = along; }
            else { if (along < from) return false; if (along < to) to = along; }
            return true;
        }

        internal bool Touches(Rectangle monitor)
        {
            if (!Bounds.IntersectsWith(monitor)) return false;
            RectangleF area = monitor;
            area.Inflate(5, 5);
            for (int touchIndex = 1; touchIndex < points.Length; touchIndex++)
            {
                if (types[touchIndex] == 0) continue;
                PointF first = points[touchIndex - 1], second = points[touchIndex];
                double across = second.X - first.X, down = second.Y - first.Y, from = 0, to = 1;
                if (ClipAxis(-across, first.X - area.Left, ref from, ref to) && ClipAxis(across, area.Right - first.X, ref from, ref to) && ClipAxis(-down, first.Y - area.Top, ref from, ref to) && ClipAxis(down, area.Bottom - first.Y, ref from, ref to)) return true;
            }
            return false;
        }

        internal Point Tip(double now)
        {
            double left = Length * Math.Max(0, Math.Min(1, (now - Born) / Seconds));
            for (int tipIndex = 1; tipIndex < points.Length; tipIndex++)
            {
                if (types[tipIndex] == 0) continue;
                double length = Distance(points[tipIndex - 1], points[tipIndex]);
                if (left <= length && length > 0) return Point.Round(new PointF(points[tipIndex - 1].X + (points[tipIndex].X - points[tipIndex - 1].X) * (float)(left / length), points[tipIndex - 1].Y + (points[tipIndex].Y - points[tipIndex - 1].Y) * (float)(left / length)));
                left -= length;
            }
            return points.Length == 0 ? Point.Empty : Point.Round(points[points.Length - 1]);
        }

        internal void Paint(Graphics graphics, double now)
        {
            double left = Length * Math.Max(0, Math.Min(1, (now - Born) / Seconds));
            using (GraphicsPath shown = new GraphicsPath())
            {
                for (int paintIndex = 1; paintIndex < points.Length && left > 0; paintIndex++)
                {
                    if (types[paintIndex] == 0) { shown.StartFigure(); continue; }
                    PointF from = points[paintIndex - 1], to = points[paintIndex];
                    double length = Distance(from, to);
                    if (length <= 0) continue;
                    if (left < length) to = new PointF(from.X + (to.X - from.X) * (float)(left / length), from.Y + (to.Y - from.Y) * (float)(left / length));
                    shown.AddLine(from, to);
                    left -= length;
                }
                if (shown.PointCount == 0) return;
                using (Pen glow = new Pen(Color.FromArgb(24, CityLook.Rose), 10))
                using (Pen soft = new Pen(Color.FromArgb(65, CityLook.Rose), 6))
                using (Pen pink = new Pen(CityLook.Rose, 2.5f))
                {
                    foreach (Pen pen in new[] { glow, soft, pink }) { pen.StartCap = pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round; graphics.DrawPath(pen, shown); }
                }
            }
        }
    }

    internal sealed class InkWindow : Overlay
    {
        private readonly Rectangle room;
        private readonly List<InkStroke> strokes;
        private readonly Stopwatch clock;
        private readonly Beat ticks = new Beat();
        private Native.Surface surface;
        internal Action Failed;
        internal int Frames;

        internal InkWindow(Rectangle area, List<InkStroke> drawing, Stopwatch time) : base("Capri drawing")
        {
            room = area;
            strokes = drawing.FindAll(delegate(InkStroke stroke) { return stroke.Touches(area); });
            clock = time;
            ticks.Interval = 25;
            ticks.Tick += delegate
            {
                try { Advance(clock.Elapsed.TotalSeconds); }
                catch (Exception) { ticks.Stop(); Action failed = Failed; if (failed != null) failed(); }
            };
        }

        internal bool Animating { get { return ticks.Enabled; } }
        internal Bitmap Canvas { get { return surface == null ? null : surface.Image; } }

        protected override CreateParams CreateParams
        {
            get { CreateParams value = base.CreateParams; value.ExStyle |= 0x00000020; return value; }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0084) { message.Result = new IntPtr(-1); return; }
            if (message.Msg == 0x0021) { message.Result = new IntPtr(3); return; }
            if (message.Msg == 0x02E0) return;
            base.WndProc(ref message);
        }

        internal void Open()
        {
            Bounds = room;
            surface = new Native.Surface(room.Width, room.Height);
            Advance(clock.Elapsed.TotalSeconds);
            Show();
            Native.SetWindowPos(Handle, new IntPtr(-1), room.X, room.Y, room.Width, room.Height, 0x0010);
        }

        internal void Advance(double now)
        {
            bool moving = false;
            using (Graphics graphics = Graphics.FromImage(surface.Image))
            {
                graphics.Clear(Color.Transparent);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.TranslateTransform(-room.X, -room.Y);
                foreach (InkStroke stroke in strokes)
                {
                    stroke.Paint(graphics, now);
                    if (now < stroke.Born + InkStroke.Seconds) moving = true;
                }
            }
            surface.Show(Handle, room.Location);
            Frames++;
            if (moving) ticks.Start(); else ticks.Stop();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { ticks.Dispose(); if (surface != null) { surface.Dispose(); surface = null; } Failed = null; }
            base.Dispose(disposing);
        }
    }

    internal sealed partial class Companion
    {
        private readonly Ink ink = new Ink();
        private ToolStripMenuItem clearInkItem;
        private double inkEscFrom = -1;

        private void SetUpInk()
        {
            Hands.Draw = DrawTool;
            Ink.Active = delegate { return ink.Has; };
            Computer.InkWord = ink.IsWord;
            clearInkItem = new ToolStripMenuItem("Clear her drawing", null, delegate { ink.Clear(); clearInkItem.Visible = false; });
            clearInkItem.Visible = false;
            clearInkItem.ToolTipText = "Wipe away what she drew on your screen";
            menu.Items.Insert(menu.Items.Count - 1, clearInkItem);
            ink.Failed = delegate(string reason) { clearInkItem.Visible = false; Say(reason); };
        }

        // Esc is read with her other signals while her ink is up, so a hold has to be down on each of them until EscHold.
        private void CheckInkEsc(double now)
        {
            if (!ink.Has || !Ink.EscDown()) { inkEscFrom = -1; return; }
            if (inkEscFrom < 0) inkEscFrom = now;
            if (now - inkEscFrom < Ink.EscHold) return;
            inkEscFrom = -1;
            ink.Clear();
            clearInkItem.Visible = false;
        }

        private string DrawTool(ToolArguments args)
        {
            if (args == null) args = new ToolArguments();
            if (!Ink.Valid(args)) return "Couldn't read that drawing action.";
            if (string.Equals(args.Action, "clear", StringComparison.OrdinalIgnoreCase))
            {
                if (InvokeRequired) return (string)Invoke(new Func<ToolArguments, string>(DrawTool), args);
                string cleared = ink.Clear();
                clearInkItem.Visible = false;
                return cleared;
            }
            if (args.Shapes == null && args.DrawingShapes == null && !string.IsNullOrWhiteSpace(args.Description))
            {
                if (Ink.ScreenRequest(args.Description)) return Hands.Work(args.Description, args.Asked);
                if (Ink.Desktop().IsEmpty) return Ink.NoSpace;
                bool teaching = Ink.Teaches(args.Description);
                List<KeyValuePair<string, ToolArguments>> calls = new List<KeyValuePair<string, ToolArguments>>();
                string composed = brain.Step((teaching ? Ink.Teaching : "") + "Compose their requested screen drawing with draw. Supply shapes, not description. Use paths for freehand art. " + Ink.Description + Ink.Context(), args.Description, Ink.Tools, Ink.ClaudeTools, Ink.Listing, calls, teaching ? Ink.TeachingBudget : 400);
                if (calls.Count == 0) calls.AddRange(Hands.Written(composed));
                List<InkShape> drawing = new List<InkShape>();
                foreach (KeyValuePair<string, ToolArguments> call in calls) if (call.Key == "draw" && call.Value != null) drawing.AddRange(Ink.Parse(call.Value.Shapes));
                ToolArguments ready = args.Copy();
                ready.Description = null;
                ready.DrawingShapes = drawing;
                string made = DrawTool(ready);
                return teaching ? Ink.Explained(made, drawing) : made;
            }
            if (args.Shapes == null && args.DrawingShapes == null) return Ink.Question;
            if (InvokeRequired) return (string)Invoke(new Func<ToolArguments, string>(DrawTool), args);
            string drawn = ink.Draw(args.DrawingShapes ?? Ink.Map(Ink.Parse(args.Shapes), args.Drawing, args.DrawingGrid), string.Equals(args.Action, "add", StringComparison.OrdinalIgnoreCase));
            clearInkItem.Visible = ink.Has;
            return drawn;
        }
    }
}
