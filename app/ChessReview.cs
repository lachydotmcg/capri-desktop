using System;
using System.Collections.Generic;
using System.Drawing;
#if !CROSS
using System.Drawing.Drawing2D;
#endif
using System.Globalization;
using System.Text;
using System.Threading;
#if !CROSS
using System.Windows.Forms;
#endif

namespace CapriDesktop
{
    internal sealed class ChessReviewPly
    {
        internal readonly ChessMove Move;
        internal readonly string Fen, Name;
        internal readonly int Side, Number;

        internal ChessReviewPly(ChessMove move, string fen, string name, int side, int number)
        {
            Move = move; Fen = fen; Name = name; Side = side; Number = number;
        }

        internal string Notation { get { return Number + (Side == 1 ? ". " : "... ") + Name; } }
    }

    internal sealed class ChessReviewRound
    {
        internal readonly ChessPosition Start;
        internal readonly ChessReviewPly[] Moves;
        internal readonly int You;
        internal readonly string Result;

        internal ChessReviewRound(ChessPosition start, ChessReviewPly[] moves, int you, string result)
        {
            Start = start; Moves = moves; You = you; Result = result;
        }

        internal ChessPosition Position(int after)
        {
            return after == 0 ? Start.Copy() : new ChessPosition(Moves[after - 1].Fen);
        }
    }

    internal enum ChessGrade { Best, Brilliant, Excellent, Good, Inaccuracy, Mistake, Blunder, MissedWin }

    internal sealed class ChessReviewAnalysis
    {
        internal int Best = -ChessSearch.Mate - 1, Second = -ChessSearch.Mate - 1, Played, Depth, Side, Alternatives;
        internal ChessMove[] BestLine, PlayedLine;
        internal ChessGrade Grade;
        internal string Coach;

        internal static bool MateScore(int score) { return Math.Abs(score) >= ChessSearch.Mate - 128; }

        internal string Evaluation(int score)
        {
            int white = score * Side;
            string ahead = white >= 0 ? "White" : "Black";
            if (MateScore(score)) return ahead + " mates in " + ((ChessSearch.Mate - Math.Abs(score) + 1) / 2);
            return white == 0 ? "Equal" : ahead + " +" + (Math.Abs(white) / 100.0).ToString("0.00", CultureInfo.InvariantCulture);
        }

        internal string Label { get { return Grade == ChessGrade.MissedWin ? "Missed win" : Grade.ToString(); } }
        internal bool KeyMove { get { return Grade == ChessGrade.MissedWin || Grade == ChessGrade.Blunder || Grade == ChessGrade.Brilliant; } }

        internal void GradeMove(ChessPosition board)
        {
            int loss = Best - Played;
            string best = board.LineName(BestLine[0]);
            if (Alternatives == 1)
            {
                Grade = ChessGrade.Best;
                Coach = "This was the only legal move.";
                return;
            }
            if (Best >= ChessSearch.Mate - 128 && !MateScore(Played) && (Best == ChessSearch.Mate - 1 || Depth >= 3))
            {
                Grade = ChessGrade.MissedWin;
                Coach = "There was a forcing mate with " + best + ". The played move gave up that line.";
                return;
            }
            if (Best >= ChessSearch.Mate - 128 && Played <= -ChessSearch.Mate + 128)
            {
                Grade = ChessGrade.MissedWin;
                Coach = best + " would mate. After the played move, the other side can force mate.";
                return;
            }
            string sacrifice = Sacrifice(board);
            if (sacrifice != null)
            {
                Grade = ChessGrade.Brilliant;
                Coach = "The " + sacrifice + " can be taken, but the attacking side can still force mate. Follow the played line to see it.";
                return;
            }

            if (Best <= -ChessSearch.Mate + 128 && Played <= -ChessSearch.Mate + 128)
            {
                Grade = loss <= 2 ? ChessGrade.Best : ChessGrade.Inaccuracy;
                Coach = "The other side can force mate in either line. " + best + " holds out longest in this search.";
                return;
            }
            Grade = loss <= 12 ? ChessGrade.Best : loss <= 32 ? ChessGrade.Excellent : loss <= 70 ? ChessGrade.Good
                : loss <= 130 ? ChessGrade.Inaccuracy : loss <= 240 ? ChessGrade.Mistake : ChessGrade.Blunder;
            if (Grade == ChessGrade.Best)
            {
                Coach = Played == ChessSearch.Mate - 1 ? "Checkmate. The king has no legal reply." :
                    BestLine[0].Same(PlayedLine[0]) ? "Top move in this search. Step through the line to see the reply."
                    : "This is as strong as " + best + " in this search.";
                return;
            }
            if (Played <= -ChessSearch.Mate + 128 && Best > -ChessSearch.Mate + 128)
            {
                Coach = "The other side can force mate now. " + best + " avoids that mate in this search.";
                return;
            }
            string capture = ReplyCapture(board);
            if (capture != null)
            {
                Coach = capture + " Compare with " + best + " in the best line.";
                return;
            }
            Coach = Played > 150 ? best + " keeps a larger advantage." : Played < -150 ? best + " offers a better defense."
                : best + " gives the moving side a stronger position. Compare the replies in each line.";
        }

        private string Sacrifice(ChessPosition board)
        {
            if (Depth < 3 || Played < ChessSearch.Mate - 128 || !BestLine[0].Same(PlayedLine[0]) ||
                Second >= ChessSearch.Mate - 128 || PlayedLine.Length < 3) return null;
            ChessMove move = PlayedLine[0], reply = PlayedLine[1];
            int piece = Math.Abs(board.Cells[move.From]), captured = Math.Abs(board.Cells[move.To]);
            if (piece < 2 || piece > 5 || move.Promotion != 0 || reply.To != move.To ||
                ChessSearch.Values[piece] - ChessSearch.Values[captured] < 200) return null;
            return PieceName(piece);
        }

        private string ReplyCapture(ChessPosition board)
        {
            if (PlayedLine.Length < 2) return null;
            ChessUndo undo = board.Push(PlayedLine[0], false);
            try
            {
                int taken = Math.Abs(board.Cells[PlayedLine[1].To]);
                return taken < 2 ? null : board.LineName(PlayedLine[1]) + " can take the " + PieceName(taken) + ".";
            }
            finally { board.Pop(undo); }
        }

        internal static string PieceName(int piece) { return new[] { "", "pawn", "knight", "bishop", "rook", "queen", "king" }[piece]; }
    }

    internal sealed class ChessReviewWork
    {
        private readonly ChessReviewRound round;
        private readonly ChessReviewAnalysis[] analyses;
        internal volatile int Ready;
        internal volatile bool Stopped, Done, Failed;

        private ChessReviewWork(ChessReviewRound round)
        {
            this.round = round;
            analyses = new ChessReviewAnalysis[round.Moves.Length];
        }

        internal static ChessReviewWork Start(ChessReviewRound round)
        {
            ChessReviewWork work = new ChessReviewWork(round);
            ThreadPool.QueueUserWorkItem(delegate { work.Run(); });
            return work;
        }

        internal ChessReviewAnalysis At(int index)
        {
            return index >= 0 && index < Ready ? analyses[index] : null;
        }

        private void Run()
        {
            try
            {
                ChessPosition board = round.Start.Copy();
                int budget = Math.Min(12500, Math.Max(160, 420000 / Math.Max(1, analyses.Length)));
                for (int at = 0; at < analyses.Length && !Stopped; at++)
                {
                    ChessMove move = round.Moves[at].Move;
                    ChessReviewAnalysis analysis = new ChessSearch(board, null, null, delegate { return Stopped; }).Review(move, budget);
                    if (Stopped) break;
                    if (analysis != null) analysis.GradeMove(board);
                    analyses[at] = analysis;
                    board.Push(move, true);
                    Ready = at + 1;
                }
            }
            catch (Exception) { Failed = true; }
            finally { Done = true; }
        }
    }

    internal static class ChessReviewChecks
    {
        internal static void Run(List<string> checks)
        {
            ChessPosition fool = new ChessPosition(ChessPosition.Start);
            fool.Play("f2f3"); fool.Play("e7e5");
            ChessReviewAnalysis blunder = Rate(fool, "g2g4");
            if (blunder.Grade != ChessGrade.Blunder || blunder.PlayedLine[1].Text != "d8h4")
                throw new Exception("Chess review did not find the mate after a blunder.");
            fool.Play("g2g4");
            ChessReviewAnalysis miss = Rate(fool, "b8c6");
            if (miss.Grade != ChessGrade.MissedWin || miss.BestLine[0].Text != "d8h4" || Rate(fool, "d8h4").Grade != ChessGrade.Best)
                throw new Exception("Chess review did not distinguish a missed win from playing mate.");

            ChessPosition puzzle = new ChessPosition("5r1k/6pp/4Q2N/8/8/8/8/6K1 w - -");
            ChessReviewAnalysis sacrifice = Rate(puzzle, "e6g8"), again = Rate(puzzle, "e6g8");
            if (sacrifice.Grade != ChessGrade.Brilliant || sacrifice.PlayedLine[1].Text != "f8g8" || sacrifice.PlayedLine[2].Text != "h6f7" ||
                sacrifice.Best != again.Best || sacrifice.Second != again.Second || sacrifice.Depth != again.Depth ||
                new ChessSearch(puzzle, null, null, delegate { return true; }).Review(puzzle.Find("e6g8"), 12500) != null)
                throw new Exception("Chess review lost its forcing sacrifice, repeatability, or cancellation.");

            ChessGame game = new ChessGame(new MiniScore(), "normal", "white");
            foreach (string move in new[] { "f2f3", "e7e5", "g2g4", "d8h4" }) game.Move(game.Board.Find(move), null);
            ChessReviewRound round = game.Review();
            if (round == null || round.Moves.Length != 4 || round.Moves[3].Notation != "2... Qh4#" ||
                round.Position(0).Fen() != ChessPosition.Start || round.Position(4).Fen() != game.Board.Fen())
                throw new Exception("Chess review did not replay the complete recorded game.");
            game.Undo();
            if (game.CanReview || game.Score.Her != 0) throw new Exception("Chess review changed undo or the session result.");
            game.Move(game.Board.Find("g2g3"), null);
            game.Resign();
            if (game.Review().Moves.Length != 3 || game.Review().Moves[2].Notation != "2. g3" || round.Moves.Length != 4)
                throw new Exception("Chess review did not capture the replacement move after undo.");
            checks.Add("PASS chess review finds a forcing queen sacrifice, a blunder and a missed win; both lines are legal and deterministic, and replay follows undo and the whole game");
        }

        private static ChessReviewAnalysis Rate(ChessPosition board, string move)
        {
            string before = board.Fen();
            int history = board.History.Count;
            ChessReviewAnalysis analysis = new ChessSearch(board, null, null, null).Review(board.Find(move), 12500);
            if (analysis == null || board.Fen() != before || board.History.Count != history)
                throw new Exception("Chess review failed to search or changed the original position.");
            analysis.GradeMove(board);
            foreach (ChessMove[] line in new[] { analysis.BestLine, analysis.PlayedLine })
            {
                ChessPosition copy = board.Copy();
                foreach (ChessMove step in line) if (!copy.Play(step.Text)) throw new Exception("Chess review included an illegal move.");
            }
            return analysis;
        }
    }

#if !CROSS
    internal sealed class ChessReviewWindow : Form
    {
        private readonly ChessReviewRound round;
        private readonly ChessReviewWork work;
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private readonly Panel surface = new Panel(), content = new Panel();
        private readonly ReplayBoard board;
        private readonly Label heading, result, state, selected, evaluation, coach, continuation, movesLabel, positionLabel;
        private readonly Button first, previous, next, last, best, played, keyMove;
        private readonly ListBox moves = new ListBox();
        private readonly Font normalFont, titleFont, strongFont, smallFont;
        private readonly ToolTip tips = new ToolTip();
        private int gameIndex, lineIndex, updated, blunders, misses, brilliant;
        private bool syncing, shut, showedDone;
        private ChessMove[] branch;
        private string branchName;
        private static readonly ChessMove EmptyMove = new ChessMove(-1, -1, 0);

        internal ChessReviewWindow(ChessReviewRound round, Size area)
        {
            this.round = round;
            Text = "Capri chess review";
            AccessibleName = Text;
            AccessibleDescription = "Review every move. Use Left and Right to replay, and Home and End to jump.";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            BackColor = CityLook.Ground; ForeColor = CityLook.White;
            MinimumSize = new Size(350, 450);
            normalFont = Neon.Type(12); titleFont = Neon.Display(25, GraphicsUnit.Pixel); strongFont = Neon.Type(14, true); smallFont = Neon.Type(10);

            surface.Dock = DockStyle.Fill;
            surface.AutoScroll = true;
            // WinForms reserves its vertical gutter after layout. Dock the page so a
            // resize never leaves its old width in the horizontal scroll range.
            content.Dock = DockStyle.Top;
            content.Margin = Padding.Empty;
            surface.BackColor = content.BackColor = BackColor;
            surface.Controls.Add(content);
            Controls.Add(surface);
            heading = Label("Game review", titleFont, CityLook.Rose);
            result = Label(round.Result, normalFont, CityLook.White);
            state = Label("", smallFont, CityLook.Cyan);
            positionLabel = Label("", normalFont, CityLook.White);
            board = new ReplayBoard(round.You);
            content.Controls.Add(board);
            first = Button("Start", "First position (Home)", delegate { Jump(0); });
            previous = Button("Previous", "Previous position (Left arrow)", delegate { Step(-1); });
            next = Button("Next", "Next position (Right arrow)", delegate { Step(1); });
            last = Button("End", "Last position (End)", delegate { Jump(round.Moves.Length); });

            selected = Label("", strongFont, CityLook.White);
            evaluation = Label("", smallFont, CityLook.Cyan);
            coach = Label("", normalFont, CityLook.White);
            best = Button("Best line", "Replay the suggested move and replies", delegate { Preview(true); });
            played = Button("Played line", "Replay the played move and best reply", delegate { Preview(false); });
            keyMove = Button("Next key move", "Jump to the next brilliant move, blunder or missed win", NextKeyMove);
            continuation = Label("", smallFont, CityLook.Faint);
            movesLabel = Label("Moves", strongFont, CityLook.White);
            moves.Font = normalFont;
            moves.BackColor = CityLook.Well;
            moves.ForeColor = CityLook.White;
            moves.BorderStyle = BorderStyle.FixedSingle;
            moves.IntegralHeight = false;
            moves.AccessibleName = "Game moves and grades";
            moves.Items.Add("Start position");
            foreach (ChessReviewPly ply in round.Moves) moves.Items.Add(ply.Notation);
            moves.SelectedIndexChanged += delegate { if (!syncing && moves.SelectedIndex >= 0) Jump(moves.SelectedIndex); };
            content.Controls.Add(moves);

            work = ChessReviewWork.Start(round);
            timer.Interval = 100;
            timer.Tick += delegate { UpdateGrades(); };
            ClientSize = new Size(Math.Min(900, area.Width - 36), Math.Min(666, area.Height - 72));
            Resize += delegate { Arrange(); };
            Arrange();
            Jump(0);
            timer.Start();
        }

        private Label Label(string text, Font font, Color ink)
        {
            Label label = new Label { Text = text, Font = font, BackColor = CityLook.Ground, ForeColor = ink, UseMnemonic = false };
            content.Controls.Add(label);
            return label;
        }

        private Button Button(string text, string accessible, Action action)
        {
            Button button = new ReviewButton {
                Text = text, AccessibleName = text, AccessibleDescription = accessible, Font = smallFont,
                FlatStyle = FlatStyle.Flat, BackColor = CityLook.Well, ForeColor = CityLook.Cyan
            };
            button.FlatAppearance.BorderColor = CityLook.WellEdge;
            button.Click += delegate { action(); };
            tips.SetToolTip(button, accessible);
            content.Controls.Add(button);
            return button;
        }

        private void Arrange()
        {
            bool compact = ClientSize.Width < 694;
            int edge = 20, scrollbar = compact || ClientSize.Height < 612 ? SystemInformation.VerticalScrollBarWidth : 0;
            int contentWidth = ClientSize.Width - scrollbar;
            int width = Math.Max(270, contentWidth - edge * 2);
            int left = compact ? Math.Min(width, 272) : Math.Min(424, width * 51 / 100);
            int boardX = compact ? edge + (width - left) / 2 : edge;
            int detailX = compact ? edge : edge + left + 24;
            int detailWidth = compact ? width : width - left - 24;
            int boardTop = 132, detailTop = compact ? boardTop + left + 72 : boardTop;
            Point scroll = surface.AutoScrollPosition;
            surface.SuspendLayout();
            content.SuspendLayout();
            try
            {
                heading.SetBounds(edge, 12, width, 36);
                result.SetBounds(edge, 50, width, 26);
                state.SetBounds(edge, 79, width, 23);
                positionLabel.SetBounds(boardX, boardTop - 24, left, 24);
                board.SetBounds(boardX, boardTop, left, left);
                int moveButton = (left - 21) / 4, navigationY = boardTop + left + 8;
                previous.Text = moveButton < 78 ? "Prev" : "Previous";
                Button[] controls = { first, previous, next, last };
                for (int at = 0; at < controls.Length; at++) controls[at].SetBounds(boardX + at * (moveButton + 7), navigationY, moveButton, 32);
                selected.SetBounds(detailX, detailTop - 22, detailWidth, 30);
                evaluation.SetBounds(detailX, detailTop + 13, detailWidth, 39);
                coach.SetBounds(detailX, detailTop + 55, detailWidth, 74);
                int branchWidth = (detailWidth - 7) / 2;
                best.SetBounds(detailX, detailTop + 130, branchWidth, 32);
                played.SetBounds(detailX + branchWidth + 7, detailTop + 130, branchWidth, 32);
                continuation.SetBounds(detailX, detailTop + 170, detailWidth, 49);
                movesLabel.SetBounds(detailX, detailTop + 229, detailWidth / 2, 27);
                keyMove.SetBounds(detailX + detailWidth - Math.Min(135, detailWidth / 2), detailTop + 226, Math.Min(135, detailWidth / 2), 32);
                moves.SetBounds(detailX, detailTop + 264, detailWidth, Math.Max(154, Math.Min(254, ClientSize.Height - detailTop - 286)));
                content.Height = Math.Max(moves.Bottom + edge, navigationY + 47);
            }
            finally
            {
                content.ResumeLayout(false);
                surface.ResumeLayout(true);
                surface.AutoScrollPosition = new Point(0, -scroll.Y);
            }
        }

        private void UpdateGrades()
        {
            if (shut) return;
            int ready = Math.Min(work.Ready, updated + 24), top = moves.TopIndex;
            bool changed = ready > updated;
            if (changed)
            {
                syncing = true;
                moves.BeginUpdate();
                try
                {
                    while (updated < ready)
                    {
                        ChessReviewAnalysis analysis = work.At(updated);
                        moves.Items[updated + 1] = round.Moves[updated].Notation + "   ·   " + (analysis == null ? "Not rated" : analysis.Label);
                        if (analysis != null && analysis.Grade == ChessGrade.Blunder) blunders++;
                        if (analysis != null && analysis.Grade == ChessGrade.MissedWin) misses++;
                        if (analysis != null && analysis.Grade == ChessGrade.Brilliant) brilliant++;
                        updated++;
                    }
                    moves.SelectedIndex = gameIndex;
                    moves.TopIndex = top;
                }
                finally { moves.EndUpdate(); syncing = false; }
            }
            if (work.Done && ready >= work.Ready)
            {
                timer.Stop();
                showedDone = true;
            }
            if (changed || showedDone || state.Text.Length == 0) RefreshDetails();
        }

        private void Jump(int index)
        {
            gameIndex = Math.Min(round.Moves.Length, Math.Max(0, index));
            branch = null; lineIndex = 0;
            syncing = true;
            try { moves.SelectedIndex = gameIndex; }
            finally { syncing = false; }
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
            branchName = name; lineIndex = 1;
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
                previous.Enabled = gameIndex > 0; next.Enabled = gameIndex < round.Moves.Length;
            }
            else
            {
                ChessPosition position = round.Position(gameIndex - 1);
                for (int step = 0; step < lineIndex; step++) position.Push(branch[step], true);
                board.Set(position, lineIndex == 0 ? EmptyMove : branch[lineIndex - 1]);
                positionLabel.Text = branchName + " · " + lineIndex + " of " + branch.Length;
                previous.Enabled = next.Enabled = true;
            }
            first.Enabled = branch != null || gameIndex > 0;
            last.Enabled = branch != null || gameIndex < round.Moves.Length;
        }

        private void RefreshDetails()
        {
            state.Text = !showedDone ? "Analyzing " + updated + " of " + round.Moves.Length + " moves"
                : work.Failed ? "Analysis stopped early. Every move is still available to replay."
                : Count(misses, "missed win") + "  ·  " + Count(blunders, "blunder") + "  ·  " + brilliant + " brilliant";
            keyMove.Enabled = misses + blunders + brilliant > 0;
            ChessReviewAnalysis analysis = work.At(gameIndex - 1);
            best.Enabled = played.Enabled = analysis != null;
            best.Visible = played.Visible = analysis != null;
            best.Text = branch != null && branchName == "Best line" ? "Back to game" : "Best line";
            played.Text = branch != null && branchName == "Played line" ? "Back to game" : "Played line";
            best.AccessibleName = best.Text;
            played.AccessibleName = played.Text;

            if (gameIndex == 0)
            {
                selected.Text = "Start position";
                selected.ForeColor = CityLook.White;
                evaluation.Text = "";
                coach.Text = "Choose a move to see how it changed the position and what Capri found.";
                continuation.Text = "Use Left and Right to replay. Home and End jump to the start or finish.";
                return;
            }
            ChessReviewPly ply = round.Moves[gameIndex - 1];
            string player = ply.Side == round.You ? "You" : "Capri";
            selected.Text = ply.Notation + "  ·  " + player + (analysis == null ? "" : "  ·  " + analysis.Label);
            selected.ForeColor = analysis != null && analysis.KeyMove ? analysis.Grade == ChessGrade.Brilliant ? CityLook.Cyan : CityLook.Rose : CityLook.White;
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

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Left || keyData == Keys.Right) { Step(keyData == Keys.Left ? -1 : 1); return true; }
            if (keyData == Keys.Home || keyData == Keys.End) { Jump(keyData == Keys.Home ? 0 : round.Moves.Length); return true; }
            if (keyData == Keys.Escape) { if (branch != null) Jump(gameIndex); else Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !shut)
            {
                shut = true;
                if (work != null) work.Stopped = true;
                timer.Stop(); timer.Dispose(); tips.Dispose();
                base.Dispose(disposing);
                normalFont.Dispose(); titleFont.Dispose(); strongFont.Dispose(); smallFont.Dispose();
                return;
            }
            base.Dispose(disposing);
        }

        private sealed class ReviewButton : Button
        {
            protected override void OnPaint(PaintEventArgs e)
            {
                if (Enabled) { base.OnPaint(e); return; }
                e.Graphics.Clear(CityLook.Well);
                using (Pen edge = new Pen(CityLook.WellEdge)) e.Graphics.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, CityLook.Faint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        private sealed class ReplayBoard : Control
        {
            private readonly int side;
            private ChessPosition position;
            private ChessMove move;
            internal ReplayBoard(int side)
            {
                this.side = side;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                AccessibleRole = AccessibleRole.Graphic;
                AccessibleName = "Chessboard position";
                BackColor = CityLook.Ground;
            }
            internal void Set(ChessPosition position, ChessMove last)
            {
                this.position = position; move = last;
                StringBuilder text = new StringBuilder(position.Turn == 1 ? "White to move." : "Black to move.");
                if (position.Check) text.Append(" Check.");
                if (last.From >= 0) text.Append(" Last move ").Append(ChessPosition.Square(last.From)).Append(" to ").Append(ChessPosition.Square(last.To)).Append('.');
                for (int at = 0; at < 128; at++)
                {
                    if (!ChessPosition.On(at) || position.Cells[at] == 0) continue;
                    text.Append(position.Cells[at] > 0 ? " White " : " Black ").Append(ChessReviewAnalysis.PieceName(Math.Abs(position.Cells[at])))
                        .Append(" ").Append(ChessPosition.Square(at)).Append('.');
                }
                AccessibleDescription = text.ToString();
                Invalidate();
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (position == null || ClientSize.Width == 0 || ClientSize.Height == 0) return;
                float scale = Math.Min(ClientSize.Width, ClientSize.Height) / 454f;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.ScaleTransform(scale, scale);
                e.Graphics.TranslateTransform(-2, -129);
                using (Font font = Neon.Type(14, false, GraphicsUnit.Pixel))
                    ChessBoard.DrawPosition(e.Graphics, position, side, move, -1, null, EmptyMove, font);
            }
        }
    }
#endif
}
