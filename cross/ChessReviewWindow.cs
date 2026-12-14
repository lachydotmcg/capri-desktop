using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed class ChessReviewWindow : Window
    {
        private static readonly ChessMove EmptyMove = new ChessMove(-1, -1, 0);
        private readonly ChessReviewRound round;
        private readonly ChessReviewWork work;
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        private readonly ReplayBoard board;
        private readonly TextBlock state, selected, evaluation, coach, continuation, positionLabel;
        private readonly Button first, previous, next, last, best, played, keyMove;
        private readonly ListBox moves = new ListBox();
        private readonly List<string> rows = new List<string>();
        private int gameIndex, lineIndex, updated, blunders, misses, brilliant;
        private bool syncing, shut, showedDone;
        private ChessMove[] branch;
        private string branchName;

        internal ChessReviewWindow(ChessReviewRound round)
        {
            this.round = round;
            Title = "Capri chess review";
            NativeSurface.Register(this, NativeSurfaceRole.Mainframe);
            Width = 860;
            Height = 640;
            MinWidth = 640;
            MinHeight = 520;
            Background = MainframeTheme.Ground;
            board = new ReplayBoard(round.You) { Width = 400, Height = 400 };
            TextBlock heading = Text("Game review", 25, MainframeTheme.Rose, true);
            TextBlock result = Text(round.Result, 13, MainframeTheme.White, false);
            state = Text("", 11, MainframeTheme.Cyan, false);
            positionLabel = Text("", 13, MainframeTheme.White, false);
            first = Action("Start", delegate { Jump(0); });
            previous = Action("Previous", delegate { Step(-1); });
            next = Action("Next", delegate { Step(1); });
            last = Action("End", delegate { Jump(round.Moves.Length); });
            selected = Text("", 15, MainframeTheme.White, true);
            evaluation = Text("", 11, MainframeTheme.Cyan, false);
            coach = Text("", 13, MainframeTheme.White, false);
            best = Action("Best line", delegate { Preview(true); });
            played = Action("Played line", delegate { Preview(false); });
            keyMove = Action("Next key move", NextKeyMove);
            continuation = Text("", 11, MainframeTheme.Faint, false);
            rows.Add("Start position");
            foreach (ChessReviewPly ply in round.Moves) rows.Add(ply.Notation);
            moves.ItemsSource = rows.ToArray();
            moves.Background = MainframeTheme.Well;
            moves.Foreground = MainframeTheme.White;
            moves.Height = 220;
            moves.SelectionChanged += delegate { if (!syncing && moves.SelectedIndex >= 0) Jump(moves.SelectedIndex); };

            StackPanel left = new StackPanel { Spacing = 6, Width = 400 };
            left.Children.Add(positionLabel);
            left.Children.Add(board);
            StackPanel stepping = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
            foreach (Button button in new[] { first, previous, next, last }) { button.Width = 94; stepping.Children.Add(button); }
            left.Children.Add(stepping);
            StackPanel right = new StackPanel { Spacing = 8 };
            right.Children.Add(selected);
            right.Children.Add(evaluation);
            right.Children.Add(coach);
            StackPanel lines = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
            lines.Children.Add(best);
            lines.Children.Add(played);
            right.Children.Add(lines);
            right.Children.Add(continuation);
            DockPanel moveHead = new DockPanel();
            DockPanel.SetDock(keyMove, Dock.Right);
            moveHead.Children.Add(keyMove);
            moveHead.Children.Add(Text("Moves", 14, MainframeTheme.White, true));
            right.Children.Add(moveHead);
            right.Children.Add(moves);
            Grid page = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,24,*"), Margin = new Thickness(20) };
            StackPanel top = new StackPanel { Spacing = 2, Margin = new Thickness(0, 0, 0, 12) };
            top.Children.Add(heading);
            top.Children.Add(result);
            top.Children.Add(state);
            Grid.SetColumnSpan(top, 3);
            page.RowDefinitions = new RowDefinitions("Auto,*");
            page.Children.Add(top);
            Grid.SetRow(left, 1);
            Grid.SetRow(right, 1);
            Grid.SetColumn(right, 2);
            page.Children.Add(left);
            page.Children.Add(right);
            Content = new ScrollViewer { Content = page };
            KeyDown += Keys;
            work = ChessReviewWork.Start(round);
            timer.Tick += delegate { UpdateGrades(); };
            Closed += delegate { shut = true; work.Stopped = true; timer.Stop(); };
            Jump(0);
            timer.Start();
        }

        private static TextBlock Text(string text, double size, IBrush ink, bool strong)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = ink, FontWeight = strong ? FontWeight.Bold : FontWeight.Normal, TextWrapping = TextWrapping.Wrap };
        }

        private static Button Action(string text, Action press)
        {
            Button button = new Button { Content = text, FontSize = 11, Foreground = MainframeTheme.Cyan, Background = MainframeTheme.Well, BorderBrush = MainframeTheme.Faint, BorderThickness = new Thickness(1), HorizontalContentAlignment = HorizontalAlignment.Center };
            button.Click += delegate { press(); };
            return button;
        }

        private void Keys(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Left || e.Key == Key.Right) { Step(e.Key == Key.Left ? -1 : 1); e.Handled = true; }
            else if (e.Key == Key.Home || e.Key == Key.End) { Jump(e.Key == Key.Home ? 0 : round.Moves.Length); e.Handled = true; }
            else if (e.Key == Key.Escape) { if (branch != null) Jump(gameIndex); else Close(); e.Handled = true; }
        }

        private void UpdateGrades()
        {
            if (shut) return;
            int ready = Math.Min(work.Ready, updated + 24);
            bool changed = ready > updated;
            while (updated < ready)
            {
                ChessReviewAnalysis analysis = work.At(updated);
                rows[updated + 1] = round.Moves[updated].Notation + "   ·   " + (analysis == null ? "Not rated" : analysis.Label);
                if (analysis != null && analysis.Grade == ChessGrade.Blunder) blunders++;
                if (analysis != null && analysis.Grade == ChessGrade.MissedWin) misses++;
                if (analysis != null && analysis.Grade == ChessGrade.Brilliant) brilliant++;
                updated++;
            }
            if (changed)
            {
                syncing = true;
                moves.ItemsSource = rows.ToArray();
                moves.SelectedIndex = gameIndex;
                syncing = false;
            }
            if (work.Done && ready >= work.Ready) { timer.Stop(); showedDone = true; }
            if (changed || showedDone || state.Text.Length == 0) RefreshDetails();
        }

        internal void Jump(int index)
        {
            gameIndex = Math.Min(round.Moves.Length, Math.Max(0, index));
            branch = null;
            lineIndex = 0;
            syncing = true;
            moves.SelectedIndex = gameIndex;
            syncing = false;
            DrawPosition();
            RefreshDetails();
        }

        private void Step(int step)
        {
            if (branch == null) { Jump(gameIndex + step); return; }
            if (lineIndex + step < 0 || lineIndex + step > branch.Length) { Jump(gameIndex); return; }
            lineIndex += step;
            DrawPosition();
        }

        private void Preview(bool bestLine)
        {
            ChessReviewAnalysis analysis = work.At(gameIndex - 1);
            if (analysis == null) return;
            string name = bestLine ? "Best line" : "Played line";
            if (branch != null && branchName == name) { Jump(gameIndex); return; }
            branch = bestLine ? analysis.BestLine : analysis.PlayedLine;
            branchName = name;
            lineIndex = 1;
            DrawPosition();
            RefreshDetails();
        }

        private void NextKeyMove()
        {
            for (int offset = 1; offset <= updated; offset++)
            {
                int index = (gameIndex - 1 + offset) % updated;
                ChessReviewAnalysis analysis = work.At(index);
                if (analysis != null && analysis.KeyMove) { Jump(index + 1); return; }
            }
        }

        private void DrawPosition()
        {
            if (branch == null)
            {
                board.Set(round.Position(gameIndex), gameIndex == 0 ? EmptyMove : round.Moves[gameIndex - 1].Move);
                positionLabel.Text = "Move " + gameIndex + " of " + round.Moves.Length;
                previous.IsEnabled = gameIndex > 0;
                next.IsEnabled = gameIndex < round.Moves.Length;
            }
            else
            {
                ChessPosition position = round.Position(gameIndex - 1);
                for (int step = 0; step < lineIndex; step++) position.Push(branch[step], true);
                board.Set(position, lineIndex == 0 ? EmptyMove : branch[lineIndex - 1]);
                positionLabel.Text = branchName + " · " + lineIndex + " of " + branch.Length;
                previous.IsEnabled = next.IsEnabled = true;
            }
            first.IsEnabled = branch != null || gameIndex > 0;
            last.IsEnabled = branch != null || gameIndex < round.Moves.Length;
        }

        private void RefreshDetails()
        {
            state.Text = !showedDone ? "Analyzing " + updated + " of " + round.Moves.Length + " moves"
                : work.Failed ? "Analysis stopped early. Every move is still available to replay."
                : Count(misses, "missed win") + "  ·  " + Count(blunders, "blunder") + "  ·  " + brilliant + " brilliant";
            keyMove.IsEnabled = misses + blunders + brilliant > 0;
            ChessReviewAnalysis analysis = work.At(gameIndex - 1);
            best.IsVisible = played.IsVisible = analysis != null;
            best.Content = branch != null && branchName == "Best line" ? "Back to game" : "Best line";
            played.Content = branch != null && branchName == "Played line" ? "Back to game" : "Played line";
            if (gameIndex == 0)
            {
                selected.Text = "Start position";
                selected.Foreground = MainframeTheme.White;
                evaluation.Text = "";
                coach.Text = "Choose a move to see how it changed the position and what Capri found.";
                continuation.Text = "Use Left and Right to replay. Home and End jump to the start or finish.";
                return;
            }
            ChessReviewPly ply = round.Moves[gameIndex - 1];
            string player = ply.Side == round.You ? "You" : "Capri";
            selected.Text = ply.Notation + "  ·  " + player + (analysis == null ? "" : "  ·  " + analysis.Label);
            selected.Foreground = analysis != null && analysis.KeyMove ? analysis.Grade == ChessGrade.Brilliant ? MainframeTheme.Cyan : MainframeTheme.Rose : MainframeTheme.White;
            if (analysis == null)
            {
                evaluation.Text = "";
                coach.Text = gameIndex > updated && !showedDone ? "Analysis is pending for this move." : "The search did not finish enough to rate this move.";
                continuation.Text = "";
                return;
            }
            evaluation.Text = "Played: " + analysis.Evaluation(analysis.Played) + "   ·   Best: " + analysis.Evaluation(analysis.Best);
            coach.Text = analysis.Coach;
            ChessPosition position = round.Position(gameIndex - 1);
            ChessMove[] line = branch ?? analysis.BestLine;
            List<string> names = new List<string>();
            foreach (ChessMove move in line)
            {
                names.Add(position.LineName(move));
                position.Push(move, true);
            }
            continuation.Text = (branch == null ? "Best line" : branchName) + ": " + string.Join("  ", names.ToArray());
        }

        private static string Count(int amount, string name) { return amount + " " + name + (amount == 1 ? "" : "s"); }

        internal int Shown { get { return gameIndex; } }

        internal static void Checks(List<string> checks)
        {
            ChessReviewChecks.Run(checks);
            ChessGame game = new ChessGame(new MiniScore(), "normal", "white");
            foreach (string move in new[] { "f2f3", "e7e5", "g2g4", "d8h4" }) game.Move(game.Board.Find(move), null);
            ChessReviewWindow window = new ChessReviewWindow(game.Review());
            try
            {
                window.Jump(4);
                if (window.Shown != 4 || window.positionLabel.Text != "Move 4 of 4" || !window.selected.Text.StartsWith("2... Qh4#", StringComparison.Ordinal)) throw new Exception("The Linux chess review didn't replay the game.");
                window.Jump(-3);
                if (window.Shown != 0 || window.selected.Text != "Start position") throw new Exception("The Linux chess review went past the start.");
            }
            finally { window.Close(); }
            checks.Add("PASS chess review on Linux: after a game REVIEW GAME opens her move-by-move review, which replays every move with its grade, best line and played line");
        }

        private sealed class ReplayBoard : Control
        {
            private readonly int you;
            private ChessPosition position;
            private ChessMove last;

            internal ReplayBoard(int you) { this.you = you; }

            internal void Set(ChessPosition shown, ChessMove move)
            {
                position = shown;
                last = move;
                InvalidateVisual();
            }

            public override void Render(DrawingContext context)
            {
                if (position == null) return;
                double cell = Math.Min(Bounds.Width, Bounds.Height) / 8;
                IBrush dark = new SolidColorBrush(Color.FromRgb(43, 38, 51));
                for (int square = 0; square < 128; square++)
                {
                    if (!ChessPosition.On(square)) { square += 7; continue; }
                    int file = square & 7, rank = square / 16;
                    Rect tile = new Rect((you == 1 ? file : 7 - file) * cell, (you == 1 ? 7 - rank : rank) * cell, cell, cell);
                    context.FillRectangle(((square + square / 16) & 1) == 0 ? MainframeTheme.Well : dark, tile);
                    if (last.From == square || last.To == square) context.FillRectangle(BoardInk.Fade(MainframeTheme.Cyan, 52), tile);
                    int piece = position.Cells[square];
                    if (piece != 0) ChessBoardWindow.Piece(context, piece, tile);
                }
            }
        }
    }
}
