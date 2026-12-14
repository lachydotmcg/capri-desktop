using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed class SquadBody
    {
        internal int Number, Ink;
        internal double X, Y, ToX, ToY, FaceX, RestUntil, Born, SaidUntil;
        internal bool Posted, Returning, Gone;
        internal string Tag = "", Caption = "", Said, Note;
        internal Bitmap Screen;
    }

    internal sealed class SquadWindow : Window
    {
        internal const int LaptopWidth = 96, LaptopHeight = 60;
        internal const double EscHold = 0.7;
        private static readonly Color[] Inks = { Color.FromRgb(94, 240, 246), Color.FromRgb(255, 95, 88), Color.FromRgb(255, 196, 64) };
        private readonly SquadFace face;
        private readonly DispatcherTimer ticks = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        private readonly Clip idle, walk;
        private readonly double size, pace;
        private readonly PixelRect room;
        private double escFrom = -1, last;
        internal readonly List<SquadBody> Bodies = new List<SquadBody>();
        internal Action Cleared;
        internal Action<double> Ticked;
        internal Func<bool> EscDown = delegate { return HoldKeys.Route == HoldKeys.X11 ? HoldKeys.KeyDown(0xff1b) : X11Through.Ready && X11Through.Esc(); };
        internal double Scaling = 1;

        internal SquadWindow(PixelRect screen, double scaling, Clip standing, Clip walking, double her)
        {
            room = screen;
            Scaling = scaling;
            idle = standing;
            walk = walking;
            size = her;
            pace = her * 2.4;
            Title = "Capri squad";
            SystemDecorations = SystemDecorations.None;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            Topmost = true;
            ShowActivated = false;
            ShowInTaskbar = false;
            CanResize = false;
            Focusable = false;
            face = new SquadFace(this);
            Content = face;
            Position = screen.Position;
            Width = screen.Width / scaling;
            Height = screen.Height / scaling;
            Opened += delegate { if (X11Through.Ready) { try { X11Through.Through(this, true); } catch (InvalidOperationException) { } } };
            ticks.Tick += delegate { Program.Guard(delegate { Advance(clock.Elapsed.TotalSeconds); }); };
        }

        internal PixelRect Room { get { return room; } }
        internal double Now { get { return clock.Elapsed.TotalSeconds; } }

        internal void Open()
        {
            Show();
            Position = room.Position;
            last = Now;
            ticks.Start();
        }

        internal SquadBody Add(int number, double fromX, double fromY)
        {
            SquadBody body = new SquadBody { Number = number, X = fromX, Y = fromY, ToX = fromX, ToY = fromY, Born = Now };
            Bodies.Add(body);
            return body;
        }

        internal void Say(SquadBody body, string line, double until)
        {
            body.Said = line;
            body.SaidUntil = until;
        }

        internal void Advance(double now)
        {
            double passed = Math.Max(0, Math.Min(0.25, now - last));
            last = now;
            if (EscDown())
            {
                if (escFrom < 0) escFrom = now;
                else if (now - escFrom >= EscHold) { escFrom = -1; Action clear = Cleared; if (clear != null) clear(); return; }
            }
            else escFrom = -1;
            foreach (SquadBody body in Bodies)
            {
                if (now < body.RestUntil) continue;
                double dx = body.ToX - body.X, dy = body.ToY - body.Y, far = Math.Sqrt(dx * dx + dy * dy), step = pace * passed;
                if (far <= step) { body.X = body.ToX; body.Y = body.ToY; if (body.Returning) body.Gone = true; }
                else { body.X += dx / far * step; body.Y += dy / far * step; }
            }
            Bodies.RemoveAll(body => body.Gone);
            if (Ticked != null) Ticked(now);
            face.InvalidateVisual();
        }

        internal void Stop()
        {
            ticks.Stop();
            Bodies.Clear();
            if (IsVisible) Close();
        }

        private sealed class SquadFace : Control
        {
            private readonly SquadWindow owner;
            internal SquadFace(SquadWindow owner) { this.owner = owner; }

            private static FormattedText Words(string text, double em, IBrush ink, double room)
            {
                FormattedText made = new FormattedText(text ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Look.Regular, em, ink) { MaxLineCount = 2, Trimming = TextTrimming.CharacterEllipsis };
                if (room > 0) made.MaxTextWidth = room;
                return made;
            }

            public override void Render(DrawingContext g)
            {
                double s = 1 / owner.Scaling, now = owner.Now;
                using (g.PushTransform(Matrix.CreateScale(s, s)))
                    foreach (SquadBody body in owner.Bodies)
                    {
                        bool moving = Math.Abs(body.ToX - body.X) > 1 || Math.Abs(body.ToY - body.Y) > 1;
                        Clip clip = moving && owner.walk != null ? owner.walk : owner.idle;
                        double tall = owner.size * clip.Height, wide = tall * clip.Wide / clip.Strip.PixelSize.Height;
                        int cell = (int)((now - body.Born) * clip.Fps) % Math.Max(1, clip.Count);
                        bool left = moving ? body.ToX < body.X : body.FaceX < body.X;
                        Rect place = new Rect(body.X - wide / 2, body.Y - tall / 2, wide, tall);
                        using (g.PushTransform(Matrix.CreateTranslation(-body.X, 0) * Matrix.CreateScale(left ? -1 : 1, 1) * Matrix.CreateTranslation(body.X, 0)))
                            g.DrawImage(clip.Strip, new Rect(cell * clip.Wide, 0, clip.Wide, clip.Strip.PixelSize.Height), place);
                        IBrush ink = new SolidColorBrush(Inks[Math.Abs(body.Ink) % Inks.Length]);
                        FormattedText tag = Words(body.Tag, 13, ink, 220);
                        g.DrawText(tag, new Point(body.X - tag.Width / 2, place.Top - tag.Height - 2));
                        if (body.Posted && body.Screen != null)
                        {
                            Rect laptop = new Rect(body.X + (left ? -wide / 2 - LaptopWidth - 4 : wide / 2 + 4), body.Y - LaptopHeight / 2, LaptopWidth, LaptopHeight);
                            g.DrawRectangle(Brushes.Black, new Pen(ink, 1.5), laptop.Inflate(3));
                            g.DrawImage(body.Screen, laptop);
                            FormattedText caption = Words(body.Caption, 11, Brushes.White, LaptopWidth + 40);
                            g.DrawRectangle(new SolidColorBrush(Color.FromArgb(200, 10, 11, 16)), null, new Rect(laptop.X - 4, laptop.Bottom + 4, caption.Width + 8, caption.Height + 4));
                            g.DrawText(caption, new Point(laptop.X, laptop.Bottom + 6));
                        }
                        else if (!body.Posted && body.Caption.Length > 0)
                        {
                            FormattedText caption = Words(body.Caption, 11, Brushes.White, 160);
                            g.DrawText(caption, new Point(body.X - caption.Width / 2, place.Bottom + 2));
                        }
                        if (body.Note != null)
                        {
                            Rect paper = new Rect(body.X + 8, body.Y - 8, 46, 32);
                            g.DrawRectangle(new SolidColorBrush(Color.FromRgb(255, 250, 252)), new Pen(new SolidColorBrush(Color.FromRgb(192, 23, 79)), 1), paper);
                            g.DrawText(Words(body.Note, 7, new SolidColorBrush(Color.FromRgb(42, 20, 32)), 42), new Point(paper.X + 2, paper.Y + 2));
                        }
                        if (body.Said != null && now < body.SaidUntil)
                        {
                            FormattedText said = Words(body.Said, 13, Brushes.White, 260);
                            Rect bubble = new Rect(body.X - said.Width / 2 - 8, place.Top - tag.Height - said.Height - 18, said.Width + 16, said.Height + 10);
                            g.DrawRectangle(new SolidColorBrush(Color.FromArgb(235, 10, 11, 16)), new Pen(ink, 1.5), bubble, 6, 6);
                            g.DrawText(said, new Point(bubble.X + 8, bubble.Y + 5));
                        }
                    }
            }
        }
    }
}
