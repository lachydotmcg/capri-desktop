using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed class ScanCanvas : Control
    {
        internal ScanResult Scan;
        internal int Marked;
        internal float Ring;
        internal double Scaling = 1;
        private static readonly IBrush Plate = new SolidColorBrush(Color.FromArgb(246, 10, 11, 16));
        private static readonly IBrush Ink = Brushes.White;
        private static readonly IBrush LineInk = new SolidColorBrush(Color.FromRgb(214, 220, 228));
        private static readonly IBrush BadgeInk = Brushes.Black;
        private static readonly IBrush LitBadge = new SolidColorBrush(Color.FromRgb(10, 11, 16));
        private static readonly IBrush Dark = new SolidColorBrush(Color.FromArgb(200, 0, 0, 0));
        private static readonly IBrush Darker = new SolidColorBrush(Color.FromArgb(220, 0, 0, 0));

        public override void Render(DrawingContext context)
        {
            ScanResult scan = Scan;
            if (scan == null) return;
            float s = scan.Scale;
            using (context.PushTransform(Matrix.CreateTranslation(-scan.Room.X, -scan.Room.Y) * Matrix.CreateScale(1 / Scaling, 1 / Scaling)))
            {
                if (scan.Tags.Count == 0)
                {
                    ScanTag note = new ScanTag { Name = scan.Problem ?? Scanner.Nothing, Kind = "" };
                    System.Drawing.Size size;
                    using (CapriDesktop.Gdi.Bitmap scratch = new CapriDesktop.Gdi.Bitmap(1, 1))
                    using (CapriDesktop.Gdi.Graphics measure = CapriDesktop.Gdi.Graphics.FromImage(scratch))
                        size = Scanner.PlateSize(measure, note, s, 0);
                    System.Drawing.Rectangle area = System.Drawing.Rectangle.Intersect(scan.Bounds, scan.Room);
                    if (area.IsEmpty) area = scan.Room;
                    note.Plate = new System.Drawing.Rectangle(area.Left + (area.Width - size.Width) / 2, area.Top + (int)(area.Height * 0.2f), size.Width, size.Height);
                    DrawPlate(context, note, s, false, false);
                    return;
                }
                foreach (ScanTag tag in scan.Tags) Bracket(context, tag.Box, s);
                foreach (ScanTag tag in scan.Tags) DrawPlate(context, tag, s, true, false);
                ScanTag lit = Marked > 0 ? scan.Tags.Find(one => one.Number == Marked) : null;
                if (lit != null)
                {
                    float width = Math.Max(3, 3.5f * s), spread = 4 * s + Ring * s;
                    Rect r = new Rect(lit.Box.X - spread, lit.Box.Y - spread, lit.Box.Width + spread * 2, lit.Box.Height + spread * 2);
                    context.DrawRectangle(null, new Pen(Darker, width + 3 * s), r);
                    context.DrawRectangle(null, new Pen(MainframeTheme.Yellow, width), r);
                    double inner = Math.Max(1, 1.5f * s), gap = width / 2 + inner;
                    context.DrawRectangle(null, new Pen(Darker, inner), r.Deflate(gap));
                    DrawPlate(context, lit, s, true, true);
                }
            }
        }

        private static void Bracket(DrawingContext context, System.Drawing.Rectangle box, float s)
        {
            double width = Math.Max(2, 2.5f * s), arm = Math.Max(6, Math.Min(14 * s, Math.Min(box.Width, box.Height) / 2.5f));
            Rect r = new Rect(box.X - width, box.Y - width, box.Width + width * 2, box.Height + width * 2);
            foreach (Pen pen in new[] { new Pen(Dark, width + 2 * s) { LineCap = PenLineCap.Square }, new Pen(MainframeTheme.Cyan, width) { LineCap = PenLineCap.Square } })
            {
                Corner(context, pen, new Point(r.Left, r.Top + arm), new Point(r.Left, r.Top), new Point(r.Left + arm, r.Top));
                Corner(context, pen, new Point(r.Right - arm, r.Top), new Point(r.Right, r.Top), new Point(r.Right, r.Top + arm));
                Corner(context, pen, new Point(r.Right, r.Bottom - arm), new Point(r.Right, r.Bottom), new Point(r.Right - arm, r.Bottom));
                Corner(context, pen, new Point(r.Left + arm, r.Bottom), new Point(r.Left, r.Bottom), new Point(r.Left, r.Bottom - arm));
            }
        }

        private static void Corner(DrawingContext context, Pen pen, Point a, Point b, Point c)
        {
            StreamGeometry line = new StreamGeometry();
            using (StreamGeometryContext draw = line.Open())
            {
                draw.BeginFigure(a, false);
                draw.LineTo(b);
                draw.LineTo(c);
                draw.EndFigure(false);
            }
            context.DrawGeometry(null, pen, line);
        }

        private static FormattedText Words(string text, double size, IBrush ink, double room)
        {
            FormattedText made = new FormattedText(text ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Look.Regular, size, ink) { MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            if (room > 0) made.MaxTextWidth = room;
            return made;
        }

        private static void DrawPlate(DrawingContext context, ScanTag tag, float s, bool numbered, bool picked)
        {
            System.Drawing.Rectangle plate = tag.Plate;
            double cut = 10 * s, pad = 8 * s;
            StreamGeometry shape = new StreamGeometry();
            using (StreamGeometryContext draw = shape.Open())
            {
                draw.BeginFigure(new Point(plate.Left, plate.Top), true);
                draw.LineTo(new Point(plate.Right - cut, plate.Top));
                draw.LineTo(new Point(plate.Right, plate.Top + cut));
                draw.LineTo(new Point(plate.Right, plate.Bottom));
                draw.LineTo(new Point(plate.Left, plate.Bottom));
                draw.EndFigure(true);
            }
            context.DrawGeometry(picked ? MainframeTheme.Yellow : Plate, new Pen(picked ? Brushes.White : MainframeTheme.Cyan, Math.Max(picked ? 2.5f : 1.5f, (picked ? 3 : 2) * s)), shape);
            double x = plate.Left + pad, big = 20 * s, small = 15 * s;
            if (numbered)
            {
                FormattedText number = Words(tag.Number.ToString(CultureInfo.InvariantCulture), big, picked ? MainframeTheme.Yellow : BadgeInk, 0);
                Rect badge = new Rect(plate.Left + 3 * s, plate.Top + 3 * s, number.Width + pad * 2 - 3 * s, plate.Height - 6 * s);
                context.DrawRectangle(picked ? LitBadge : MainframeTheme.Yellow, null, badge);
                context.DrawText(number, new Point(badge.Left + (badge.Width - number.Width) / 2, badge.Top + (badge.Height - number.Height) / 2));
                x = badge.Right + pad;
            }
            double room = Math.Max(1, plate.Right - x - pad);
            FormattedText name = Words(tag.Name, big, picked ? BadgeInk : Ink, room);
            context.DrawText(name, new Point(x, plate.Top + pad));
            if (tag.Line.Length > 0) context.DrawText(Words(tag.Line, small, picked ? BadgeInk : LineInk, room), new Point(x, plate.Top + pad + name.Height));
        }
    }

    internal sealed class ScanWindow : Window
    {
        internal const int FadeSteps = 3;
        internal const float RingFrom = 8;
        internal bool Motion = true;
        internal int Alpha;
        private readonly ScanCanvas canvas = new ScanCanvas();
        private readonly DispatcherTimer fade = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        private readonly DispatcherTimer settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        private int step, settleStep;
        private bool through;

        internal ScanWindow()
        {
            Title = "Capri Scanner";
            SystemDecorations = SystemDecorations.None;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            Topmost = true;
            ShowActivated = false;
            ShowInTaskbar = false;
            CanResize = false;
            Focusable = false;
            Content = canvas;
            fade.Tick += delegate
            {
                step++;
                if (step >= FadeSteps) { fade.Stop(); Frame(255); }
                else Frame(255 * (step + 1) / FadeSteps);
            };
            settle.Tick += delegate
            {
                settleStep++;
                Light(settleStep >= 2 ? 0 : RingFrom / 2);
                if (settleStep >= 2) settle.Stop();
            };
            Opened += delegate { ClickThrough(); };
        }

        internal ScanResult Showing { get { return canvas.Scan; } }
        internal int Marked { get { return canvas.Marked; } }
        internal float Ring { get { return canvas.Ring; } }
        internal bool Through { get { return through; } }

        private void ClickThrough()
        {
            if (through || !X11Through.Ready) return;
            try { X11Through.Through(this, true); through = true; }
            catch (InvalidOperationException) { }
        }

        internal void Open(ScanResult scan)
        {
            Unlight();
            canvas.Scan = scan;
            System.Drawing.Rectangle room = scan.Room;
            Position = new PixelPoint(room.X, room.Y);
            double scaling = Screens.ScreenFromPoint(Position) is Avalonia.Platform.Screen screen ? screen.Scaling : 1;
            canvas.Scaling = scaling;
            Width = Math.Max(1, room.Width / scaling);
            Height = Math.Max(1, room.Height / scaling);
            fade.Stop();
            step = 0;
            Frame(Motion ? 255 / FadeSteps : 255);
            if (!IsVisible) Show();
            Position = new PixelPoint(room.X, room.Y);
            ClickThrough();
            canvas.InvalidateVisual();
            if (Motion) fade.Start();
        }

        internal void Mark(int number)
        {
            settle.Stop();
            ScanResult scan = canvas.Scan;
            if (scan == null || number <= 0 || !scan.Tags.Exists(tag => tag.Number == number)) { Unlight(); canvas.InvalidateVisual(); return; }
            canvas.Marked = number;
            settleStep = 0;
            Light(Motion ? RingFrom : 0);
            if (Motion) settle.Start();
        }

        private void Light(float ring)
        {
            canvas.Ring = ring;
            canvas.InvalidateVisual();
        }

        private void Unlight()
        {
            settle.Stop();
            canvas.Marked = 0;
            canvas.Ring = 0;
        }

        internal void Wipe(bool forget)
        {
            fade.Stop();
            Unlight();
            if (IsVisible) Hide();
            if (forget) canvas.Scan = null;
        }

        private void Frame(int alpha)
        {
            Alpha = alpha;
            canvas.Opacity = alpha / 255.0;
        }
    }
}
