using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using Avalonia;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private MiniBoardWindow minis;
        private ChessBoardWindow chess;
        private readonly Dictionary<string, MiniScore> miniScores = new Dictionary<string, MiniScore>();
        private readonly Random miniRandom = new Random();
        private readonly MiniChat miniChat = new MiniChat();
        private DispatcherTimer miniTicks;
        private volatile string miniContext = "", miniKind = "";
        private MiniLine miniLine;
        private int miniTicket;
        private bool miniHeadBusy;

        internal MiniBoardWindow MiniShown { get { return minis; } }
        internal ChessBoardWindow ChessShown { get { return chess; } }

        private void SetUpMinis()
        {
            Hands.Mini = MiniTool;
            Hands.MiniInput = MiniInput;
            Hands.MiniBoard = delegate { return miniContext; };
            miniTicks = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            miniTicks.Tick += delegate { Program.Guard(MiniTick); };
        }

        private ToolArguments MiniInput(string text)
        {
            string kind = miniKind;
            if (kind.Length == 0) return null;
            if (kind == "chess") return ChessGame.Input(text);
            string level = MiniGame.LevelIn(text);
            if (level != null) return new ToolArguments { Name = kind, Action = "level", Level = level };
            string action = Regex.IsMatch(text, @"^(?:close|quit|exit|stop)(?: (?:the |our |your )?(?:board|mini ?game))?$", RegexOptions.IgnoreCase) ? "close"
                : Regex.IsMatch(text, @"^(?:again|play again|another round|new round|rematch)$", RegexOptions.IgnoreCase) ? "again"
                : MiniGame.Input(kind, text) >= 0 ? "move" : null;
            return action == null ? null : new ToolArguments { Name = kind, Action = action, Text = text };
        }

        private string MiniTool(ToolArguments args)
        {
            if (!Dispatcher.UIThread.CheckAccess()) return Dispatcher.UIThread.Invoke(() => MiniTool(args));
            if (!Hands.Valid("mini_game", args)) return "Couldn't find that desktop board.";
            if (args.Action == "close")
            {
                CloseMinis(args.Name == "chess");
                return "Board's away, choom.";
            }
            if (args.Name == "chess") return ChessTool(args);
            if (args.Action == "move" && (minis == null || minis.Game.Kind != args.Name)) return "That board isn't open.";
            if (minis == null || minis.Game.Kind != args.Name)
            {
                CloseMinis();
                MiniBoardWindow opened = new MiniBoardWindow(new MiniGame(args.Name, Score(args.Name), miniRandom, args.Level));
                minis = opened;
                miniKind = args.Name;
                opened.Played += MiniPlayed;
                opened.Closed += delegate { if (minis == opened) { minis = null; ClearMini(); } };
                PixelRect area;
                opened.Open(Here(out area), area, DesktopScaling);
                miniTicks.Start();
            }
            if (args.Action == "move")
            {
                int move = MiniGame.Input(args.Name, args.Text);
                if (move < 0) return "Pick a square, column or hand on this board.";
                if (!minis.PlayMove(move)) return minis.Game.Last;
                return miniContext;
            }
            bool leveled = !string.IsNullOrEmpty(args.Level) && args.Level != minis.Game.Level;
            if (leveled) minis.SetLevel(args.Level);
            else if (args.Action == "again") minis.Again();
            MiniContext();
            return (leveled ? "Level's " + args.Level + " now, choom. " : "Board's up, choom. ") + minis.Game.Status;
        }

        private MiniScore Score(string kind)
        {
            MiniScore score;
            if (!miniScores.TryGetValue(kind, out score)) { score = new MiniScore(); miniScores.Add(kind, score); }
            return score;
        }

        private PixelRect Here(out PixelRect area)
        {
            PixelRect mine = new PixelRect(Position, PixelSize.FromSize(ClientSize, DesktopScaling));
            area = WorkAt(Hip);
            return mine;
        }

        private string ChessTool(ToolArguments args)
        {
            bool openedNow = chess == null;
            if (openedNow)
            {
                CloseMinis(true);
                ChessBoardWindow opened = new ChessBoardWindow(new ChessGame(Score("chess"), args.Level, args.Side));
                chess = opened;
                miniKind = "chess";
                opened.Played += ChessPlayed;
                opened.Closed += delegate { if (chess == opened) { chess = null; ClearMini(); } };
                PixelRect area;
                opened.Open(Here(out area), area, DesktopScaling);
                miniTicks.Start();
            }
            string action = args.Action ?? "open";
            if (action == "open" && !openedNow)
            {
                if (!string.IsNullOrEmpty(args.Side) && (args.Side == "white" ? 1 : -1) != chess.Game.You) action = "again";
                else if (!string.IsNullOrEmpty(args.Level)) action = "level";
            }
            if (action != "open" && !(openedNow && action == "again"))
            {
                if (action == "undo" || action == "again" || action == "level") { miniTicket++; miniLine = null; miniChat.Clear(); }
                chess.Command(action, args.Level, args.Side);
            }
            MiniContext();
            return action == "hint" ? "Looking for a hint on the board." : chess.Game.Status;
        }

        private void ChessPlayed()
        {
            MiniContext();
            if (chess == null || chess.Game.Moment == null) return;
            if (chess.Game.Moment == "reset")
            {
                miniTicket++;
                miniLine = null;
                miniChat.Clear();
                chess.Game.Moment = null;
                return;
            }
            if (miniLine != null) { miniTicket++; miniLine = null; }
            int result = chess.Game.Result;
            if (result != 0)
            {
                if (EarnPoints && chess.Game.TakePoints()) Points.Board(result);
                Play(seat != null ? perchGlitch : glitch);
            }
            miniChat.Observe(chess.Game, miniRandom);
            chess.Game.Moment = null;
        }

        private void MiniContext()
        {
            miniContext = chess != null ? chess.Game.BoardText() : minis == null ? "" : minis.Game.BoardText();
        }

        private void MiniPlayed()
        {
            MiniContext();
            if (minis == null) return;
            if (miniLine != null && miniLine.Result == 0) { miniTicket++; miniLine = null; }
            if (minis.Game.Last == "Your move, choom.") { miniChat.NewRound(); return; }
            int result = minis.Game.Result;
            if (result != 0)
            {
                if (EarnPoints) Points.Board(result);
                Play(seat != null ? perchGlitch : glitch);
            }
            miniChat.Observe(minis.Game, Now, miniRandom);
            if (miniChat.Count > 0 && miniLine != null) { miniTicket++; miniLine = null; }
        }

        private void MiniTick()
        {
            if (minis == null && chess == null) return;
            double now = Now;
            if (miniLine == null)
            {
                MiniLine next = miniChat.Take(now);
                if (next == null) return;
                miniLine = next;
                next.Began = now;
                int ticket = ++miniTicket;
                if (next.Local || Program.Smoke != null || Brain.Model == null && Brain.Remote == null || miniHeadBusy) { next.Said = next.Fallback; return; }
                miniHeadBusy = true;
                string board = next.Board;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string said = null;
                    try { said = Brain.Sparing(Brain.Clean(Brain.Quick(CapriDesktop.Brain.Character + "\nYou're playing this little board game with them. React in one short line, under 14 words. Use the actual position. Say SKIP if nothing is worth saying.", board, 60)), false, Brain.Nickname); }
                    catch (Exception) { }
                    Dispatcher.UIThread.Post(delegate { miniHeadBusy = false; if (ticket == miniTicket && miniLine == next && !string.IsNullOrWhiteSpace(said) && said != "SKIP") next.Said = said; });
                });
                return;
            }
            if (miniLine.Said == null && now - miniLine.Began < 4) return;
            if (now - miniChat.Last < 8 || Talk.Thinks || Talk.Aloud) return;
            MiniLine spoken = miniLine;
            miniLine = null;
            miniTicket++;
            miniChat.Last = now;
            string line = spoken.Said ?? spoken.Fallback;
            Brain.Remember("(Our desktop game: " + spoken.Board + ")", line);
            Blurt("", line);
        }

        internal void MiniBoardChecks(List<string> checks)
        {
            try
            {
                string opened = MiniTool(new ToolArguments { Name = "tic_tac_toe", Action = "open", Level = "easy" });
                if (minis == null || !minis.Window.IsVisible || minis.Game.Kind != "tic_tac_toe" || !opened.StartsWith("Board's up", StringComparison.Ordinal)) throw new Exception("Tic-tac-toe didn't open its board on Mac or Linux: " + opened);
                ToolArguments middle = MiniInput("middle");
                if (middle == null || middle.Action != "move") throw new Exception("\"middle\" wasn't a move on the open board.");
                MiniTool(middle);
                if (minis.Game.Cells[4] != 1) throw new Exception("Saying middle didn't put an X in the middle square.");
                minis.Press(10);
                if (minis.Game.Cells[4] != 0) throw new Exception("PLAY AGAIN didn't clear the board.");
                MiniTool(new ToolArguments { Name = "connect_four", Action = "open" });
                if (minis == null || minis.Game.Kind != "connect_four") throw new Exception("Connect four didn't replace the open board.");
                if (!minis.Key(Avalonia.Input.Key.D4) || minis.Game.Cells[35 + 3] != 1) throw new Exception("Pressing 4 didn't drop a disc in column four.");
                MiniTool(new ToolArguments { Name = "chess", Action = "open" });
                if (chess == null || !chess.Window.IsVisible || minis != null || miniKind != "chess") throw new Exception("Chess didn't open its own board in place of the mini board.");
                if (!miniContext.Contains("chess", StringComparison.OrdinalIgnoreCase)) throw new Exception("Her board context doesn't describe the chess board: " + miniContext);
                MiniTool(new ToolArguments { Name = "chess", Action = "close" });
                if (chess != null || miniKind.Length != 0 || miniContext.Length != 0) throw new Exception("Closing chess left her board open or remembered.");
            }
            finally { CloseMinis(); }
            checks.Add("PASS mini game boards on Mac and Linux: tic-tac-toe takes a spoken move and plays again, connect four drops a disc from a key, chess replaces the board, and closing it clears her board context");
        }

        private void ClearMini()
        {
            miniKind = "";
            miniTicket++;
            miniLine = null;
            miniChat.Clear();
            if (miniTicks != null) miniTicks.Stop();
            MiniContext();
        }

        private void CloseMinis(bool localOnly = false)
        {
            MiniBoardWindow closing = minis;
            minis = null;
            if (closing != null) closing.Close();
            ChessBoardWindow chessClosing = chess;
            chess = null;
            if (chessClosing != null) chessClosing.Close();
            ClearMini();
        }
    }
}
