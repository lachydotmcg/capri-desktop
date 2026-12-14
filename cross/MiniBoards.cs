using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal static class BoardInk
    {
        internal static Geometry Cut(Rect box, double topLeft, double topRight, double bottomRight, double bottomLeft)
        {
            var shape = new StreamGeometry();
            using (var draw = shape.Open())
            {
                draw.BeginFigure(new Point(box.Left + topLeft, box.Top), true);
                draw.LineTo(new Point(box.Right - topRight, box.Top));
                draw.LineTo(new Point(box.Right, box.Top + topRight));
                draw.LineTo(new Point(box.Right, box.Bottom - bottomRight));
                draw.LineTo(new Point(box.Right - bottomRight, box.Bottom));
                draw.LineTo(new Point(box.Left + bottomLeft, box.Bottom));
                draw.LineTo(new Point(box.Left, box.Bottom - bottomLeft));
                draw.LineTo(new Point(box.Left, box.Top + topLeft));
                draw.EndFigure(true);
            }
            return shape;
        }

        internal static Color Of(IBrush brush) { return brush is ISolidColorBrush solid ? solid.Color : Colors.Transparent; }

        internal static IBrush Fade(IBrush brush, byte alpha) { Color color = Of(brush); return new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B)); }

        internal static void Backdrop(DrawingContext context, Size size, double reach)
        {
            context.FillRectangle(MainframeTheme.Ground, new Rect(size));
            double glow = Math.Min(size.Height, reach);
            if (glow < 1) return;
            var wine = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative) };
            wine.GradientStops.Add(new GradientStop(Of(MainframeTheme.Glow), 0));
            wine.GradientStops.Add(new GradientStop(Of(MainframeTheme.Ground), 1));
            context.FillRectangle(wine, new Rect(0, 0, size.Width, glow));
        }

        internal static void Frame(DrawingContext context, Size size, double big, double small, double along, double down)
        {
            Rect box = new Rect(0.5, 0.5, size.Width - 2, size.Height - 2);
            context.DrawGeometry(null, new Pen(MainframeTheme.Brim, 1.2), Cut(box, big, small, big, small));
            Rect hot = box.Deflate(0.6);
            Pen stroke = new Pen(MainframeTheme.Hot, 2);
            context.DrawLine(stroke, new Point(hot.Left, hot.Top + big + down), new Point(hot.Left, hot.Top + big));
            context.DrawLine(stroke, new Point(hot.Left, hot.Top + big), new Point(hot.Left + big, hot.Top));
            context.DrawLine(stroke, new Point(hot.Left + big, hot.Top), new Point(hot.Left + big + along, hot.Top));
            context.DrawLine(stroke, new Point(hot.Right, hot.Bottom - big - down), new Point(hot.Right, hot.Bottom - big));
            context.DrawLine(stroke, new Point(hot.Right, hot.Bottom - big), new Point(hot.Right - big, hot.Bottom));
            context.DrawLine(stroke, new Point(hot.Right - big, hot.Bottom), new Point(hot.Right - big - along, hot.Bottom));
        }

        internal static void Panel(DrawingContext context, Rect box, bool selected)
        {
            context.DrawGeometry(selected ? MainframeTheme.Deep : MainframeTheme.Well, new Pen(selected ? MainframeTheme.Cyan : MainframeTheme.WellEdge, 1), Cut(box, 5, 2, 5, 2));
        }

        internal static void Words(DrawingContext context, string words, double size, bool display, IBrush ink, Rect box, bool centre)
        {
            var text = MainframeTheme.Words(words, size, display, ink, display);
            text.MaxTextWidth = Math.Max(1, box.Width);
            text.MaxTextHeight = Math.Max(1, box.Height);
            text.TextAlignment = centre ? TextAlignment.Center : TextAlignment.Left;
            double top = centre ? box.Top + Math.Max(0, (box.Height - text.Height) / 2) : box.Top;
            context.DrawText(text, new Point(box.Left, top));
        }

        internal static Window Shell(string title, double wide, double tall)
        {
            var window = new Window
            {
                Title = title,
                Width = wide,
                Height = tall,
                CanResize = false,
                SystemDecorations = SystemDecorations.None,
                Background = Brushes.Transparent,
                TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
                ShowInTaskbar = false,
                Topmost = true,
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            NativeSurface.Register(window, NativeSurfaceRole.Mainframe);
            return window;
        }
    }

    internal sealed class MiniBoardWindow
    {
        internal const double Wide = 372, Tall = 486;
        internal readonly MiniGame Game;
        internal readonly Window Window;
        private readonly View view;
        private readonly DispatcherTimer ticks = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        private bool motion;
        private int selected, held = -1, pulse;
        internal event Action Played;
        internal event Action Closed;

        internal MiniBoardWindow(MiniGame game)
        {
            Game = game;
            Window = BoardInk.Shell("Capri " + game.Title.ToLowerInvariant(), Wide, Tall);
            view = new View(this);
            Window.Content = view;
            ticks.Tick += delegate { pulse = (pulse + 1) % 20; view.InvalidateVisual(); };
            view.PointerPressed += delegate(object sender, PointerPressedEventArgs e)
            {
                if (!e.GetCurrentPoint(view).Properties.IsLeftButtonPressed) return;
                Point at = e.GetPosition(view);
                held = PartAt(at);
                if (held < 0) Window.BeginMoveDrag(e);
            };
            view.PointerReleased += delegate(object sender, PointerReleasedEventArgs e)
            {
                int pressed = held;
                held = -1;
                if (e.InitialPressMouseButton == MouseButton.Left && pressed >= 0 && pressed == PartAt(e.GetPosition(view))) Press(pressed);
            };
            view.PointerMoved += delegate(object sender, PointerEventArgs e)
            {
                int hover = PartAt(e.GetPosition(view));
                if (hover >= 0 && hover < 9 && hover != selected) { selected = hover; view.InvalidateVisual(); }
            };
            Window.KeyDown += delegate(object sender, KeyEventArgs e) { if (Key(e.Key)) e.Handled = true; };
            Window.Closed += delegate { ticks.Stop(); if (Closed != null) Closed(); };
        }

        internal bool Motion
        {
            get { return motion; }
            set { if (motion == value) return; motion = value; pulse = 0; ticks.IsEnabled = motion && Window.IsVisible; view.InvalidateVisual(); }
        }

        internal void Open(PixelRect companion, PixelRect area, double scale)
        {
            int width = (int)Math.Round(Wide * scale), height = (int)Math.Round(Tall * scale);
            int left = companion.Right + 12;
            if (left + width > area.Right) left = companion.X - width - 12;
            Window.Position = new PixelPoint(Math.Max(area.X, Math.Min(left, area.Right - width)), Math.Max(area.Y, Math.Min(companion.Bottom - height, area.Bottom - height)));
            Window.Show();
            Window.Activate();
            ticks.IsEnabled = motion;
        }

        internal void Close() { Window.Close(); }

        internal static Rect Part(string kind, int pick)
        {
            if (pick == 9) return new Rect(326, 14, 30, 30);
            if (pick == 10) return new Rect(24, 450, 170, 24);
            if (pick >= 11 && pick <= 13) return new Rect(126 + (pick - 11) * 76, 80, 70, 24);
            if (kind == "tic_tac_toe") return new Rect(48 + pick % 3 * 92, 138 + pick / 3 * 92, 92, 92);
            if (kind == "connect_four") return new Rect(25 + pick * 46, 138, 46, 276);
            return new Rect(24 + pick * 108, 171, 104, 130);
        }

        internal int PartAt(Point at)
        {
            if (Part(Game.Kind, 9).Contains(at)) return 9;
            if (Part(Game.Kind, 10).Contains(at)) return 10;
            for (int level = 11; level <= 13; level++) if (Part(Game.Kind, level).Contains(at)) return level;
            int count = Game.Kind == "tic_tac_toe" ? 9 : Game.Kind == "connect_four" ? 7 : 3;
            for (int part = 0; part < count; part++) if (Part(Game.Kind, part).Contains(at)) return part;
            return -1;
        }

        internal bool PlayMove(int move)
        {
            bool changed = Game.Move(move);
            view.InvalidateVisual();
            if (changed && Played != null) Played();
            return changed;
        }

        internal void Again() { Game.Again(); view.InvalidateVisual(); if (Played != null) Played(); }

        internal void SetLevel(string level)
        {
            if (level == Game.Level) return;
            Game.Level = level;
            Again();
        }

        internal void Press(int part)
        {
            if (part == 9) { Close(); return; }
            if (part == 10) { Again(); return; }
            if (part >= 11 && part <= 13) { SetLevel(MiniGame.Levels[part - 11]); return; }
            if (part >= 0) { selected = part; PlayMove(part); }
        }

        internal bool Key(Key key)
        {
            if (key == Avalonia.Input.Key.Escape) { Close(); return true; }
            if (key == Avalonia.Input.Key.N) { Press(10); return true; }
            if (key == Avalonia.Input.Key.Enter || key == Avalonia.Input.Key.Space) { Press(selected); return true; }
            int count = Game.Kind == "tic_tac_toe" ? 9 : Game.Kind == "connect_four" ? 7 : 3;
            int row = Game.Kind == "tic_tac_toe" ? 3 : 1;
            if (key == Avalonia.Input.Key.Left || key == Avalonia.Input.Key.Right || key == Avalonia.Input.Key.Up || key == Avalonia.Input.Key.Down || key == Avalonia.Input.Key.Tab)
            {
                int step = key == Avalonia.Input.Key.Left ? -1 : key == Avalonia.Input.Key.Up ? -row : key == Avalonia.Input.Key.Down ? row : 1;
                selected = (selected + step + count) % count;
                view.InvalidateVisual();
                return true;
            }
            int number = key >= Avalonia.Input.Key.D1 && key <= Avalonia.Input.Key.D9 ? key - Avalonia.Input.Key.D1 : key >= Avalonia.Input.Key.NumPad1 && key <= Avalonia.Input.Key.NumPad9 ? key - Avalonia.Input.Key.NumPad1 : -1;
            if (Game.Kind == "rock_paper_scissors") number = key == Avalonia.Input.Key.R ? 0 : key == Avalonia.Input.Key.P ? 1 : key == Avalonia.Input.Key.S ? 2 : number;
            if (number < 0 || number >= count) return false;
            Press(number);
            return true;
        }

        private sealed class View : Control
        {
            private readonly MiniBoardWindow board;

            internal View(MiniBoardWindow board) { this.board = board; Focusable = true; }

            public override void Render(DrawingContext context)
            {
                MiniGame game = board.Game;
                Size size = new Size(Wide, Tall);
                using (context.PushGeometryClip(BoardInk.Cut(new Rect(0, 0, Wide - 1, Tall - 1), 20, 5, 20, 5)))
                {
                    BoardInk.Backdrop(context, size, 250);
                    BoardInk.Frame(context, size, 20, 5, 55, 20);
                    BoardInk.Words(context, game.Title, 23, true, MainframeTheme.Rose, new Rect(24, 22, 298, 32), false);
                    BoardInk.Words(context, "X", 16, false, MainframeTheme.Rose, Part(game.Kind, 9), true);
                    BoardInk.Words(context, "SESSION  /  " + game.Score.Text, 13, false, MainframeTheme.Cyan, new Rect(24, 58, 324, 20), false);
                    BoardInk.Words(context, "LEVEL", 13, false, MainframeTheme.White, new Rect(24, 84, 96, 20), false);
                    for (int level = 0; level < 3; level++)
                    {
                        Rect button = Part(game.Kind, 11 + level);
                        bool chosen = MiniGame.Levels[level] == game.Level;
                        BoardInk.Panel(context, button, chosen);
                        BoardInk.Words(context, MiniGame.Levels[level].ToUpperInvariant(), 13, false, chosen ? MainframeTheme.Cyan : MainframeTheme.Faint, button, true);
                    }
                    string keys = game.Kind == "tic_tac_toe" ? "1-9 or arrows + Enter  /  say top left, middle..." : game.Kind == "connect_four" ? "1-7 or arrows + Enter  /  say column 3..." : "R / P / S or arrows + Enter  /  first to 3";
                    BoardInk.Words(context, keys, 13, false, MainframeTheme.Faint, new Rect(24, 108, 324, 22), false);
                    int count = game.Kind == "tic_tac_toe" ? 9 : game.Kind == "connect_four" ? 7 : 3;
                    for (int pick = 0; pick < count; pick++)
                    {
                        Rect tile = Part(game.Kind, pick).Deflate(3);
                        bool on = board.selected == pick;
                        IBrush edge = on ? BoardInk.Fade(MainframeTheme.Cyan, (byte)(180 + Math.Abs(10 - board.pulse) * 7)) : MainframeTheme.WellEdge;
                        context.DrawGeometry(on ? MainframeTheme.Deep : MainframeTheme.Well, new Pen(edge, on ? 2 : 1), BoardInk.Cut(tile, 5, 2, 5, 2));
                        if (game.Kind == "tic_tac_toe")
                        {
                            int cell = game.Cells[pick];
                            BoardInk.Words(context, cell == 1 ? "X" : cell == 2 ? "O" : (pick + 1).ToString(), cell == 0 ? 16 : 40, cell != 0, cell == 1 ? MainframeTheme.Cyan : cell == 2 ? MainframeTheme.Rose : MainframeTheme.Faint, tile, true);
                        }
                        else if (game.Kind == "connect_four")
                        {
                            for (int row = 0; row < 6; row++)
                            {
                                int cell = game.Cells[row * 7 + pick];
                                Rect disc = new Rect(tile.X + 5, 146 + row * 44, 30, 30);
                                context.DrawEllipse(cell == 1 ? MainframeTheme.Cyan : cell == 2 ? MainframeTheme.Rose : MainframeTheme.Field, null, disc);
                                if (cell != 0) BoardInk.Words(context, cell == 1 ? "X" : "O", 13, false, MainframeTheme.OnInk, disc, true);
                                else if (row == 0) BoardInk.Words(context, (pick + 1).ToString(), 13, false, MainframeTheme.Faint, disc, true);
                            }
                        }
                        else
                        {
                            BoardInk.Words(context, new[] { "R", "P", "S" }[pick], 40, true, MainframeTheme.Cyan, new Rect(tile.X, tile.Y + 15, tile.Width, 54), true);
                            BoardInk.Words(context, new[] { "ROCK", "PAPER", "SCISSORS" }[pick], 16, false, MainframeTheme.White, new Rect(tile.X, tile.Y + 75, tile.Width, 32), true);
                        }
                    }
                    if (game.Kind == "rock_paper_scissors") BoardInk.Words(context, game.Last, 16, false, MainframeTheme.White, new Rect(24, 326, 324, 74), false);
                    BoardInk.Words(context, game.Status, 16, false, game.Result == 1 ? MainframeTheme.Cyan : game.Result == 2 ? MainframeTheme.Rose : MainframeTheme.White, new Rect(24, 421, 324, 25), false);
                    BoardInk.Words(context, "PLAY AGAIN  [N]", 13, false, MainframeTheme.Cyan, Part(game.Kind, 10), false);
                    BoardInk.Words(context, "ESC  CLOSE", 13, false, MainframeTheme.Faint, new Rect(246, 450, 104, 24), false);
                }
            }
        }
    }

    internal sealed class ChessBoardWindow
    {
        internal const double Wide = 480, Tall = 634;
        internal readonly ChessGame Game;
        internal readonly Window Window;
        private readonly View view;
        private readonly DispatcherTimer ticks = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        private readonly Random dice = new Random();
        private ChessWork work;
        private ChessReviewWindow review;
        private bool hintWork, hintAfter, dragging;
        private int selected = -1, held = -1, promotionFrom = -1, promotionTo = -1;
        private Point down;
        private ChessMove hint = new ChessMove(-1, -1, 0);
        private List<ChessMove> legal;
        private string note = "";
        internal event Action Played;
        internal event Action Closed;
        internal bool Busy { get { return work != null; } }

        internal ChessBoardWindow(ChessGame game)
        {
            Game = game;
            legal = Game.Board.Legal();
            Window = BoardInk.Shell("Capri chess", Wide, Tall);
            view = new View(this);
            Window.Content = view;
            ticks.Tick += delegate { FinishWork(); };
            view.PointerPressed += delegate(object sender, PointerPressedEventArgs e)
            {
                if (!e.GetCurrentPoint(view).Properties.IsLeftButtonPressed) return;
                down = e.GetPosition(view);
                dragging = false;
                held = PartAt(down);
                if (held < 0) { Window.BeginMoveDrag(e); return; }
                if (held < 128 && Game.Board.Cells[held] * Game.You > 0 && Game.Board.Turn == Game.You) { selected = held; view.InvalidateVisual(); }
            };
            view.PointerMoved += delegate(object sender, PointerEventArgs e)
            {
                Point at = e.GetPosition(view);
                if (held >= 0 && (Math.Abs(at.X - down.X) > 4 || Math.Abs(at.Y - down.Y) > 4)) dragging = true;
            };
            view.PointerReleased += delegate(object sender, PointerReleasedEventArgs e)
            {
                int pressed = held, released = PartAt(e.GetPosition(view));
                bool moved = dragging;
                held = -1;
                dragging = false;
                if (e.InitialPressMouseButton != MouseButton.Left || pressed < 0) return;
                if (pressed < 128 && released >= 0 && released < 128 && (moved || pressed != released)) Play(pressed, released, 0);
                else if (pressed == released) Press(pressed);
            };
            Window.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { Close(); e.Handled = true; } else if (e.Key == Key.R && Game.CanReview) { OpenReview(); e.Handled = true; } };
            Window.Closed += delegate { Cancel(); ticks.Stop(); if (review != null) review.Close(); if (Closed != null) Closed(); };
        }

        internal void Open(PixelRect companion, PixelRect area, double scale)
        {
            int width = (int)Math.Round(Wide * scale), height = (int)Math.Round(Tall * scale);
            int left = companion.Right + 12;
            if (left + width > area.Right) left = companion.X - width - 12;
            Window.Position = new PixelPoint(Math.Max(area.X, Math.Min(left, area.Right - width)), Math.Max(area.Y, Math.Min(companion.Bottom - height, area.Bottom - height)));
            Window.Show();
            Window.Activate();
            ticks.Start();
            Think(false);
        }

        internal void Close() { Window.Close(); }

        internal static Rect Tile(int square, int you)
        {
            int file = square & 7, rank = square / 16;
            return new Rect(32 + (you == 1 ? file : 7 - file) * 52, 132 + (you == 1 ? 7 - rank : rank) * 52, 52, 52);
        }

        internal static Rect Button(int part)
        {
            if (part == 128) return new Rect(432, 14, 30, 30);
            if (part >= 133 && part <= 135) return new Rect(234 + (part - 133) * 76, 97, 70, 25);
            if (part >= 140 && part <= 143) return new Rect(112 + (part - 140) * 64, 307, 60, 66);
            return new Rect(24 + (part - 129) * 110, 588, 102, 28);
        }

        internal int PartAt(Point at)
        {
            if (Button(128).Contains(at)) return 128;
            for (int button = 129; button <= 135; button++) if (Button(button).Contains(at)) return button;
            if (promotionFrom >= 0)
            {
                for (int pick = 140; pick <= 143; pick++) if (Button(pick).Contains(at)) return pick;
                return -1;
            }
            for (int square = 0; square < 128; square++) if (ChessPosition.On(square) && Tile(square, Game.You).Contains(at)) return square;
            return -1;
        }

        internal void OpenReview()
        {
            if (review != null && review.IsVisible) { review.Activate(); return; }
            ChessReviewRound round = Game.Review();
            if (round == null) return;
            review = new ChessReviewWindow(round);
            ChessReviewWindow opened = review;
            opened.Closed += delegate { if (review == opened) review = null; };
            opened.Show(Window);
        }

        internal bool Reviewing { get { return review != null; } }

        internal void Command(string action, string level, string side)
        {
            if (action == "close") { Close(); return; }
            if (action == "hint")
            {
                if (Game.Result != 0) { note = Game.Status; view.InvalidateVisual(); return; }
                if (Game.Board.Turn != Game.You) { hintAfter = true; note = "Hint after Capri's move."; view.InvalidateVisual(); return; }
                Cancel();
                Think(true);
                return;
            }
            Cancel();
            if ((action == "undo" || action == "again") && review != null) { review.Close(); review = null; }
            if (action == "undo") Game.Undo();
            else if (action == "resign") Game.Resign();
            else if (action == "level") { if (!string.IsNullOrEmpty(level)) Game.Level = level; Game.Moment = "reset"; }
            else if (action == "again") Game.Again(level, side);
            selected = promotionFrom = promotionTo = -1;
            hint = new ChessMove(-1, -1, 0);
            note = "";
            Changed();
            Think(false);
        }

        private void Cancel()
        {
            if (work != null) work.Cancelled = true;
            work = null;
            hintAfter = false;
        }

        private void Think(bool help)
        {
            if (work != null || Game.Result != 0 || !help && Game.Board.Turn == Game.You) return;
            hintWork = help;
            work = ChessWork.Start(Game.Board, help ? "hard" : Game.Level, dice.Next());
            if (help) note = "Looking for a hint...";
            view.InvalidateVisual();
        }

        private void FinishWork()
        {
            if (work == null || !work.Done) return;
            ChessWork finished = work;
            bool helping = hintWork, nextHint = hintAfter;
            work = null;
            hintAfter = false;
            if (finished.Cancelled) return;
            if (finished.Error != null || finished.Choice == null || finished.Choice.Move.From < 0)
            {
                note = "Couldn't finish that search. Try a level or new game.";
                view.InvalidateVisual();
                return;
            }
            if (helping)
            {
                hint = finished.Choice.Move;
                selected = hint.From;
                note = "Try " + ChessPosition.Square(hint.From) + " - " + ChessPosition.Square(hint.To) + (hint.Promotion == 0 ? "." : " = " + " PNBRQK"[hint.Promotion] + ".");
                view.InvalidateVisual();
            }
            else
            {
                note = "";
                Game.Move(finished.Choice.Move, finished.Choice);
                Changed();
                if (nextHint) Think(true);
            }
        }

        private void Changed()
        {
            legal = Game.Board.Legal();
            view.InvalidateVisual();
            if (Played != null) Played();
        }

        private void Play(int from, int to, int promotion)
        {
            if (Game.Result != 0 || Game.Board.Turn != Game.You) return;
            foreach (ChessMove move in legal)
            {
                if (move.From != from || move.To != to) continue;
                if (move.Promotion != 0 && promotion == 0)
                {
                    Cancel();
                    promotionFrom = from;
                    promotionTo = to;
                    view.InvalidateVisual();
                    return;
                }
                if (move.Promotion != promotion) continue;
                Cancel();
                if (!Game.Move(move, null)) return;
                selected = promotionFrom = promotionTo = -1;
                hint = new ChessMove(-1, -1, 0);
                note = "";
                Changed();
                Think(false);
                return;
            }
        }

        internal void Press(int part)
        {
            if (part == 128) { Close(); return; }
            if (part == 132 && Game.CanReview) { OpenReview(); return; }
            if (part >= 129 && part <= 132) { Command(new[] { "undo", "again", "hint", "resign" }[part - 129], null, null); return; }
            if (part >= 133 && part <= 135) { Command("level", new[] { "easy", "normal", "hard" }[part - 133], null); return; }
            if (part >= 140 && part <= 143 && promotionFrom >= 0) { Play(promotionFrom, promotionTo, new[] { 5, 4, 3, 2 }[part - 140]); return; }
            if (part < 0 || part >= 128 || Game.Result != 0 || Game.Board.Turn != Game.You) return;
            if (Game.Board.Cells[part] * Game.You > 0) { selected = part; view.InvalidateVisual(); }
            else if (selected >= 0) Play(selected, part, 0);
        }

        private static readonly Point[] Base = { new Point(13, 43), new Point(16, 37), new Point(21, 34), new Point(22, 24), new Point(30, 24), new Point(31, 34), new Point(36, 37), new Point(39, 43) };
        private static readonly Point[][] Tops =
        {
            null,
            null,
            new[] { new Point(18, 32), new Point(20, 24), new Point(14, 25), new Point(12, 21), new Point(21, 12), new Point(23, 7), new Point(30, 12), new Point(35, 22), new Point(33, 34) },
            new[] { new Point(26, 7), new Point(35, 19), new Point(32, 27), new Point(20, 27), new Point(17, 19) },
            new[] { new Point(15, 11), new Point(21, 11), new Point(21, 16), new Point(24, 16), new Point(24, 11), new Point(29, 11), new Point(29, 16), new Point(32, 16), new Point(32, 11), new Point(37, 11), new Point(35, 25), new Point(17, 25) },
            new[] { new Point(14, 13), new Point(21, 19), new Point(26, 9), new Point(31, 19), new Point(38, 13), new Point(33, 28), new Point(19, 28) },
            new[] { new Point(13, 43), new Point(16, 37), new Point(21, 34), new Point(22, 28), new Point(18, 24), new Point(18, 19), new Point(23, 19), new Point(23, 15), new Point(18, 15), new Point(18, 10), new Point(23, 10), new Point(23, 6), new Point(29, 6), new Point(29, 10), new Point(34, 10), new Point(34, 15), new Point(29, 15), new Point(29, 19), new Point(34, 19), new Point(34, 24), new Point(30, 28), new Point(31, 34), new Point(36, 37), new Point(39, 43) }
        };

        private static Geometry Polygon(Point[] points)
        {
            var shape = new StreamGeometry();
            using (var draw = shape.Open())
            {
                draw.SetFillRule(FillRule.NonZero);
                draw.BeginFigure(points[0], true);
                for (int i = 1; i < points.Length; i++) draw.LineTo(points[i]);
                draw.EndFigure(true);
            }
            return shape;
        }

        internal static void Piece(DrawingContext context, int piece, Rect box)
        {
            using (context.PushTransform(Matrix.CreateScale(box.Width / 52, box.Height / 52) * Matrix.CreateTranslation(box.X, box.Y)))
            {
                IBrush fill = piece > 0 ? MainframeTheme.White : MainframeTheme.Rose;
                Pen edge = new Pen(piece > 0 ? MainframeTheme.OnInk : MainframeTheme.Well, 1.5);
                int kind = Math.Abs(piece);
                if (kind == 6) context.DrawGeometry(fill, edge, Polygon(Tops[6]));
                else
                {
                    context.DrawGeometry(fill, edge, Polygon(Base));
                    if (kind == 1) context.DrawEllipse(fill, edge, new Rect(19, 12, 14, 14));
                    else if (Tops[kind] != null) context.DrawGeometry(fill, edge, Polygon(Tops[kind]));
                }
                if (kind == 3) context.DrawLine(edge, new Point(28, 11), new Point(23, 19));
                if (kind == 2) context.DrawEllipse(MainframeTheme.Well, null, new Rect(23, 16, 3, 3));
                context.DrawLine(edge, new Point(17, 38), new Point(35, 38));
            }
        }

        private sealed class View : Control
        {
            private readonly ChessBoardWindow board;

            internal View(ChessBoardWindow board) { this.board = board; Focusable = true; }

            public override void Render(DrawingContext context)
            {
                ChessGame game = board.Game;
                Size size = new Size(Wide, Tall);
                using (context.PushGeometryClip(BoardInk.Cut(new Rect(0, 0, Wide - 1, Tall - 1), 20, 5, 20, 5)))
                {
                    BoardInk.Backdrop(context, size, 250);
                    BoardInk.Frame(context, size, 20, 5, 55, 20);
                    BoardInk.Words(context, "CHESS", 23, true, MainframeTheme.Rose, new Rect(24, 22, 300, 32), false);
                    BoardInk.Words(context, "X", 16, false, MainframeTheme.Rose, Button(128), true);
                    BoardInk.Words(context, "SESSION  /  " + game.Score.Text, 13, false, MainframeTheme.Cyan, new Rect(24, 65, 430, 24), false);
                    BoardInk.Words(context, "YOU  /  " + (game.You == 1 ? "WHITE" : "BLACK"), 13, false, MainframeTheme.White, new Rect(24, 101, 180, 24), false);
                    for (int level = 0; level < 3; level++)
                    {
                        string name = new[] { "easy", "normal", "hard" }[level];
                        BoardInk.Panel(context, Button(133 + level), name == game.Level);
                        BoardInk.Words(context, name.ToUpperInvariant(), 13, false, name == game.Level ? MainframeTheme.Cyan : MainframeTheme.Faint, Button(133 + level), true);
                    }
                    IBrush dark = new SolidColorBrush(Color.FromRgb(43, 38, 51));
                    int checkedKing = game.Board.Check ? game.Board.Turn == 1 ? game.Board.WhiteKing : game.Board.BlackKing : -1;
                    for (int square = 0; square < 128; square++)
                    {
                        if (!ChessPosition.On(square)) { square += 7; continue; }
                        Rect tile = Tile(square, game.You);
                        context.FillRectangle(((square + square / 16) & 1) == 0 ? MainframeTheme.Well : dark, tile);
                        if (game.LastMove.From == square || game.LastMove.To == square) context.FillRectangle(BoardInk.Fade(MainframeTheme.Cyan, 42), tile);
                        if (checkedKing == square) context.FillRectangle(BoardInk.Fade(MainframeTheme.Hot, 110), tile);
                        if (board.selected == square || board.hint.To == square) context.DrawRectangle(null, new Pen(MainframeTheme.Cyan, 2), new Rect(tile.X + 2, tile.Y + 2, tile.Width - 4, tile.Height - 4));
                        int piece = game.Board.Cells[square];
                        if (piece != 0) Piece(context, piece, tile);
                        bool target = false;
                        if (game.Result == 0 && game.Board.Turn == game.You)
                            foreach (ChessMove move in board.legal) if (move.From == board.selected && move.To == square) { target = true; break; }
                        if (target)
                        {
                            if (piece == 0) context.DrawEllipse(BoardInk.Fade(MainframeTheme.Cyan, 180), null, new Rect(tile.X + 22, tile.Y + 22, 8, 8));
                            else context.DrawEllipse(null, new Pen(MainframeTheme.Cyan, 2), new Rect(tile.X + 4, tile.Y + 4, 44, 44));
                        }
                    }
                    for (int coordinate = 0; coordinate < 8; coordinate++)
                    {
                        BoardInk.Words(context, "abcdefgh"[game.You == 1 ? coordinate : 7 - coordinate].ToString(), 13, false, MainframeTheme.Faint, new Rect(32 + coordinate * 52, 548, 52, 16), true);
                        BoardInk.Words(context, (game.You == 1 ? 8 - coordinate : coordinate + 1).ToString(), 13, false, MainframeTheme.Faint, new Rect(9, 132 + coordinate * 52, 20, 52), true);
                    }
                    BoardInk.Words(context, string.IsNullOrEmpty(board.note) ? game.Status : board.note, 16, false, game.Result == 2 ? MainframeTheme.Rose : MainframeTheme.White, new Rect(24, 563, 434, 24), false);
                    string[] buttons = { "UNDO", "NEW GAME", "HINT", game.CanReview ? "REVIEW GAME" : "RESIGN" };
                    for (int action = 0; action < buttons.Length; action++)
                    {
                        BoardInk.Panel(context, Button(129 + action), false);
                        BoardInk.Words(context, buttons[action], 13, false, action == 3 && !game.CanReview ? MainframeTheme.Rose : MainframeTheme.Cyan, Button(129 + action), true);
                    }
                    if (board.promotionFrom >= 0)
                    {
                        context.FillRectangle(BoardInk.Fade(MainframeTheme.Ground, 215), new Rect(32, 132, 416, 416));
                        BoardInk.Words(context, "PROMOTE TO", 16, false, MainframeTheme.White, new Rect(80, 266, 320, 32), true);
                        int[] kinds = { 5, 4, 3, 2 };
                        string[] names = { "QUEEN", "ROOK", "BISHOP", "KNIGHT" };
                        for (int pick = 0; pick < kinds.Length; pick++)
                        {
                            Rect box = Button(140 + pick);
                            BoardInk.Panel(context, box, false);
                            Piece(context, kinds[pick] * game.You, new Rect(box.X + 4, box.Y, 52, 52));
                            BoardInk.Words(context, names[pick], 13, false, MainframeTheme.Cyan, new Rect(box.X, box.Y + 48, box.Width, 18), true);
                        }
                    }
                }
            }
        }
    }
}
