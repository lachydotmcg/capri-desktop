using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class PlayWindow
    {
        internal readonly IntPtr Handle;
        internal readonly int Process, Thread;
        internal readonly long Started;
        internal readonly string Program;
        internal readonly Rectangle Outer, Visible, Work;

        internal PlayWindow(IntPtr handle, int process, int thread, long started, string program, Rectangle outer, Rectangle visible, Rectangle work)
        {
            Handle = handle; Process = process; Thread = thread; Started = started; Program = program;
            Outer = outer; Visible = visible; Work = work;
        }

        internal bool Same(PlayWindow other)
        {
            return other != null && Handle == other.Handle && Process == other.Process && Thread == other.Thread &&
                Started == other.Started && Program == other.Program && Work == other.Work;
        }
    }

    internal static class WindowPlay
    {
        internal enum Request { None, Hide, Hint, Found, Stop }
        private static readonly string[] Ordinary = { "notepad", "notepad++", "wordpad", "mspaint", "paint", "calc", "calculatorapp", "code", "codium", "winmerge" };
        internal const int MoveFlags = 0x0001 | 0x0004 | 0x0010 | 0x0200 | 0x0400;

        internal static Request Asked(string text)
        {
            string said = Hands.Asked(text).ToLowerInvariant();
            if (Regex.IsMatch(said, @"^(?:(?:let'?s )?play |start )(?:a game of )?hide(?: and | & |-and-)seek(?: with me)?$")) return Request.Hide;
            if (Regex.IsMatch(said, @"^(?:where are you|hint|give me a hint)$")) return Request.Hint;
            if (Regex.IsMatch(said, @"^(?:i found you|found you|i see you|got you)$")) return Request.Found;
            if (Regex.IsMatch(said, @"^(?:give up|show yourself|(?:stop|cancel|quit|end)(?: (?:the )?hide(?: and | & |-and-)seek)?)$")) return Request.Stop;
            return Request.None;
        }

        internal static bool CloseRequest(ToolArguments args, bool resumed, string local)
        {
            if (args == null || args.Action != "close" || args.FromFriend || args.FromAgent || args.Current != null ||
                string.IsNullOrWhiteSpace(args.Asked) || Security.FromMod(args.Asked)) return false;
            string wording = Hands.Asked(args.Asked);
            return (resumed || wording.Equals(Hands.Asked(local), StringComparison.OrdinalIgnoreCase)) &&
                Regex.IsMatch(wording, @"^(?:close|quit|exit)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        internal static PlayWindow Read(OpenWindow window)
        {
            string app = (window.Program ?? "").ToLowerInvariant();
            if (!OrdinaryApp(app) || window.Handle == IntPtr.Zero || Hands.Gamey(window)) return null;
            IntPtr handle = window.Handle;
            int pid, thread = Native.GetWindowThreadProcessId(handle, out pid);
            if (thread == 0 || pid == 0 || pid == Process.GetCurrentProcess().Id) return null;
            Rectangle visible, outer;
            if (!Ledges.Haulable(handle, out visible) || !Ledges.Outer(handle, out outer) || !IsWindowEnabled(handle)) return null;
            int style = Native.GetWindowLong(handle, -16), extended = Native.GetWindowLong(handle, -20);
            if ((style & 0x00c40000) != 0x00c40000 || (style & 0x40000000) != 0 || (extended & 0x08080081) != 0) return null;
            IntPtr popup = GetLastActivePopup(handle);
            if (popup != IntPtr.Zero && popup != handle && Native.IsWindowVisible(popup)) return null;
            Rectangle work = Screen.FromRectangle(visible).WorkingArea;
            Rectangle interior = Rectangle.Inflate(work, -18, -18);
            if (!interior.Contains(visible) || !work.Contains(outer)) return null;
            long started;
            try
            {
                using (Process process = Process.GetProcessById(pid))
                {
                    if (!process.ProcessName.Equals(app, StringComparison.OrdinalIgnoreCase) || !UserProcess(process)) return null;
                    started = process.StartTime.ToUniversalTime().Ticks;
                }
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (System.ComponentModel.Win32Exception) { return null; }
            return new PlayWindow(handle, pid, thread, started, app, outer, visible, work);
        }

        private static bool UserProcess(Process process)
        {
            IntPtr token;
            if (!OpenProcessToken(process.Handle, 8, out token)) return false;
            try
            {
                int value, size;
                return GetTokenInformation(token, 20, out value, 4, out size) && size == 4 && value == 0;
            }
            finally { CloseHandle(token); }
        }

        internal static bool OrdinaryApp(string name) { return Array.IndexOf(Ordinary, (name ?? "").ToLowerInvariant()) >= 0; }

        internal static bool Move(IntPtr window, Rectangle destination)
        {
            return Native.SetWindowPos(window, IntPtr.Zero, destination.X, destination.Y, 0, 0, MoveFlags);
        }

        internal static bool Peek(PlayWindow window, Rectangle body, Point anchor, bool right, out Point destination)
        {
            int seen = Math.Max(16, body.Width / 3);
            int left = right ? window.Visible.Right - body.Width + seen : window.Visible.Left - seen;
            int top = window.Visible.Top + Math.Max(12, Math.Min(window.Visible.Height - body.Height - 8, (window.Visible.Height - body.Height) / 2));
            Rectangle goal = new Rectangle(left, top, body.Width, body.Height);
            destination = new Point(anchor.X + goal.Left - body.Left, anchor.Y + goal.Top - body.Top);
            return window.Work.Contains(goal) && window.Visible.Height > body.Height + 20 && body.Width >= 24;
        }

        internal static Point At(Point start, Point end, double progress, bool climb)
        {
            double t = Math.Max(0, Math.Min(1, progress));
            double ease = t * t * (3 - 2 * t);
            double x = climb ? Math.Min(1, t * 2.4) : ease;
            double y = climb ? Math.Max(0, (t - 0.15) / 0.85) : ease;
            int hop = climb ? 0 : (int)Math.Round(18 * Math.Sin(ease * Math.PI));
            return new Point((int)Math.Round(start.X + (end.X - start.X) * x), (int)Math.Round(start.Y + (end.Y - start.Y) * y) - hop);
        }

        internal static void Mask(Bitmap image, Point anchor, Rectangle screen)
        {
            screen.Offset(-anchor.X, -anchor.Y);
            Rectangle covered = Rectangle.Intersect(new Rectangle(Point.Empty, image.Size), screen);
            if (covered.IsEmpty) return;
            using (Graphics graphics = Graphics.FromImage(image))
            {
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.FillRectangle(Brushes.Transparent, covered);
            }
        }

        [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr GetLastActivePopup(IntPtr window);
        [DllImport("advapi32.dll")] private static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);
        [DllImport("advapi32.dll")] private static extern bool GetTokenInformation(IntPtr token, int kind, out int value, int length, out int needed);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    }

    internal sealed class WindowNudge
    {
        private readonly PlayWindow original;
        private readonly Rectangle moved;
        private readonly Func<PlayWindow> read;
        private readonly Func<IntPtr, Rectangle, bool> write;

        internal WindowNudge(PlayWindow original, Rectangle moved, Func<PlayWindow> read, Func<IntPtr, Rectangle, bool> write)
        {
            this.original = original; this.moved = moved; this.read = read; this.write = write;
        }

        internal bool Apply(Func<bool> current)
        {
            PlayWindow live = read();
            return original.Same(live) && live.Outer == original.Outer && current() && write(original.Handle, moved);
        }

        internal bool Restore()
        {
            PlayWindow live = read();
            return original.Same(live) && live.Outer == moved && write(original.Handle, original.Outer);
        }
    }

    internal static class WindowPlayChecks
    {
        internal static void Run(System.Collections.Generic.List<string> checks)
        {
            if (WindowPlay.Asked("Hey Capri, Play hide-and-seek with me!") != WindowPlay.Request.Hide ||
                WindowPlay.Asked("Can you give me a hint?") != WindowPlay.Request.Hint ||
                WindowPlay.Asked("I found you.") != WindowPlay.Request.Found ||
                WindowPlay.Asked("don't play hide and seek") != WindowPlay.Request.None ||
                WindowPlay.Asked("we play hide and seek on Fridays") != WindowPlay.Request.None)
                throw new Exception("Hide-and-seek left the direct game wording or took ordinary chat.");
            if (new Preferences().HideAndSeekNudge || !WindowPlay.OrdinaryApp("Notepad") ||
                WindowPlay.OrdinaryApp("obs64") || WindowPlay.OrdinaryApp("Capri") ||
                WindowPlay.OrdinaryApp("explorer") || WindowPlay.OrdinaryApp("RobloxPlayerBeta"))
                throw new Exception("The optional window nudge default or its desktop app filter went wrong.");

            bool enabled = false;
            GlassRow toggle = Mainframe.WindowNudgeRow(delegate { return enabled; }, delegate { enabled = !enabled; });
            if (toggle.Advanced || toggle.On() || toggle.Value() != "Off")
                throw new Exception("The Games settings row did not start visible and Off.");
            toggle.Step(1);
            if (!toggle.On() || toggle.Value() != "On")
                throw new Exception("Keyboard input did not turn the window nudge setting On.");
            toggle.Pick(0);
            if (toggle.On()) throw new Exception("The window nudge setting could not be turned Off again.");

            ToolArguments close = new ToolArguments { Action = "close", Name = "Notepad", Asked = "Capri, close Notepad please" };
            if (!WindowPlay.CloseRequest(close, false, "close notepad") ||
                !WindowPlay.CloseRequest(close, true, "yes") ||
                WindowPlay.CloseRequest(close, false, "close Paint") ||
                WindowPlay.CloseRequest(close, false, null) ||
                WindowPlay.CloseRequest(new ToolArguments { Action = "close", Asked = "don't close Notepad" }, true, "yes") ||
                WindowPlay.CloseRequest(new ToolArguments { Action = "close", Asked = "close Notepad", FromFriend = true }, true, "yes") ||
                WindowPlay.CloseRequest(new ToolArguments { Action = "close", Asked = "close Notepad", FromAgent = true }, true, "yes"))
                throw new Exception("A close animation used stale, remote or unrequested wording.");

            Rectangle original = new Rectangle(300, 180, 450, 340), work = new Rectangle(0, 0, 1200, 860);
            Rectangle moved = original;
            moved.Offset(12, 0);
            Func<Rectangle, int, PlayWindow> target = delegate(Rectangle bounds, int process)
            {
                return new PlayWindow(new IntPtr(211), process, 21, 1000, "notepad", bounds, bounds, work);
            };
            PlayWindow origin = target(original, 10), live = origin;
            int writes = 0;
            WindowNudge lease = new WindowNudge(origin, moved, delegate { return live; }, delegate(IntPtr handle, Rectangle bounds)
            {
                if (handle != origin.Handle) throw new Exception("A nudge was retargeted.");
                writes++;
                live = target(bounds, 10);
                return true;
            });
            if (lease.Apply(delegate { return false; }) || writes != 0 ||
                !lease.Apply(delegate { return true; }) || live.Outer != moved ||
                !lease.Restore() || live.Outer != original || writes != 2)
                throw new Exception("A cancelled or untouched window nudge was applied or restored incorrectly.");
            live = target(moved, 11);
            if (lease.Restore() || writes != 2)
                throw new Exception("A reused window handle was restored.");
            live = target(new Rectangle(moved.X + 1, moved.Y, moved.Width, moved.Height), 10);
            if (lease.Restore() || lease.Apply(delegate { return true; }) || writes != 2)
                throw new Exception("A window changed by the user was moved again.");
            if ((WindowPlay.MoveFlags & 0x0015) != 0x0015)
                throw new Exception("Nudging can resize, restack or activate a window.");

            Rectangle body = new Rectangle(115, 300, 170, 220);
            Point anchor = new Point(100, 280), left, right;
            if (!WindowPlay.Peek(origin, body, anchor, false, out left) || !WindowPlay.Peek(origin, body, anchor, true, out right) ||
                left == right || WindowPlay.At(anchor, right, 0, true) != anchor || WindowPlay.At(anchor, right, 1, true) != right)
                throw new Exception("Hide-and-seek and the climb went outside their desktop geometry.");
            using (Bitmap frame = new Bitmap(60, 60))
            {
                using (Graphics paint = Graphics.FromImage(frame)) paint.Clear(Color.HotPink);
                WindowPlay.Mask(frame, new Point(100, 100), new Rectangle(120, 100, 40, 40));
                if (frame.GetPixel(33, 12).A != 0 || frame.GetPixel(12, 12).A != 255 || frame.GetPixel(33, 50).A != 255)
                    throw new Exception("The window mask did not preserve Capri's visible peek.");
            }
            checks.Add("PASS hide-and-seek keeps most of her behind a window, with opt-in nudges, exact identity and bounds restoration, and a bounded close climb");
        }
    }

    internal sealed partial class Preferences
    {
        [System.Runtime.Serialization.DataMember(EmitDefaultValue = false)] public bool HideAndSeekNudge;
    }

    internal sealed partial class Companion
    {
        private sealed class WindowRound
        {
            internal OpenWindow Window;
            internal PlayWindow Target;
            internal Point Origin, Aim;
            internal Ledge Seat;
            internal uint Input;
            internal double Started, PeekUntil;
            internal bool Right, Moving, TriedHint;
            internal Rectangle Cover, NudgeOuter;
            internal volatile bool Cancelled, NudgeCancelled;
        }

        private sealed class WindowCloseShow
        {
            internal PlayWindow Target;
            internal OpenWindow Window;
            internal Func<bool> Current;
            internal Point Origin, Aim;
            internal Ledge Seat;
            internal double Started;
            internal uint Input;
            internal readonly TaskCompletionSource<bool> Result = new TaskCompletionSource<bool>();
            internal volatile bool Aborted;
        }

        private WindowRound windowRound;
        private WindowCloseShow windowCloseShow;
        private int windowNudgeBusy;
        private ToolStripMenuItem windowNudgeItem;
        internal bool HideAndSeekNudge { get { return preferences.HideAndSeekNudge; } }
        internal bool HideAndSeekPlaying { get { return windowRound != null; } }
        internal void HideAndSeekHint() { WindowPlayHint(); }
        internal void EndHideAndSeek() { if (windowRound != null) StopWindowPlay(); }

        partial void WindowPlayCheckPngOnly(ref bool blocked);

        private bool WindowPlayMotion()
        {
            bool blocked = false;
            WindowPlayCheckPngOnly(ref blocked);
            return !blocked && preferences.Motion && !GlassMotion.PointsReduced && !quitting && !hidden &&
                !manualHidden && !docked && !HoloShowing && !frontBusy && !GamingOn && !Computer.Streaming &&
                !dragging && !riding && !hanging && !falling && outro == null && !InControl.On && job == null && working == null;
        }

        internal void ToggleHideAndSeekNudge()
        {
            preferences.HideAndSeekNudge = !preferences.HideAndSeekNudge;
            if (windowNudgeItem != null) windowNudgeItem.Checked = preferences.HideAndSeekNudge;
            if (!preferences.HideAndSeekNudge && windowRound != null) windowRound.NudgeCancelled = true;
            SavePreferences();
            mainframe.Sync();
        }

        private static uint WindowPlayInput()
        {
            uint tick;
            long idle = Native.IdleMilliseconds(out tick, -1);
            return idle < 0 ? 0 : unchecked(tick - (uint)idle);
        }

        private void WindowPlayPose(Clip next, bool cut)
        {
            if (cut) CloseTalk();
            StopRide();
            LeavePanel(false);
            seat = null; walking = false; falling = false; hanging = false;
            Play(next);
            frames.Start();
        }

        private void WindowPlayPlace(Point point)
        {
            if (anchor == point) return;
            anchor = point;
            Location = point;
        }

        private void WindowPlayReturn(Point point, Ledge previous)
        {
            WindowPlayPlace(point);
            seat = previous;
            Play(previous == null ? idle : perch);
            drawnClip = null;
        }

        internal void PlayWindowHideAndSeek()
        {
            string line = StartWindowRound();
            if (line != null) Remark("(hide-and-seek)", line, true);
        }

        private string StartWindowRound()
        {
            StopWindowPlay();
            if (!WindowPlayMotion()) return "I need a clear, moving desktop for hide-and-seek.";
            if (Native.Gaming()) return "Let's play when you're back on the desktop.";
            uint input = WindowPlayInput();
            if (input == 0) return "Couldn't tell whether the desktop is ready.";
            Rectangle body = BodyOnScreen(anchor, Body);
            Point origin = anchor;
            foreach (OpenWindow window in Hands.Windows())
            {
                PlayWindow target = WindowPlay.Read(window);
                if (target == null || target.Work != Screen.FromPoint(Hip()).WorkingArea) continue;
                Point aim;
                bool right = origin.X > target.Visible.Left + target.Visible.Width / 2;
                if (!WindowPlay.Peek(target, body, origin, right, out aim))
                {
                    right = !right;
                    if (!WindowPlay.Peek(target, body, origin, right, out aim)) continue;
                }
                Point sight = new Point(right ? target.Visible.Right - 8 : target.Visible.Left + 8, target.Visible.Top + target.Visible.Height / 2);
                if (Native.GetAncestor(Native.WindowFromPoint(new Native.Point(sight.X, sight.Y)), 2) != window.Handle) continue;
                Ledge previous = seat;
                ++asking;
                brain.Cancel();
                WindowPlayPose(walk, true);
                windowRound = new WindowRound { Window = window, Target = target, Origin = origin, Aim = aim, Seat = previous, Right = right, Started = clock.Elapsed.TotalSeconds, Input = input, Moving = true };
                return null;
            }
            return "I need a small, visible desktop window to hide behind. Try leaving Notepad open with some room beside it.";
        }

        private bool WindowPlayHeard(string words)
        {
            WindowPlay.Request request = WindowPlay.Asked(words);
            if (request == WindowPlay.Request.Hide) { PlayWindowHideAndSeek(); return true; }
            if (windowRound == null || request == WindowPlay.Request.None) return false;
            if (request == WindowPlay.Request.Found) WindowPlayFound();
            else if (request == WindowPlay.Request.Stop)
            {
                StopWindowPlay();
                Remark("(hide-and-seek)", "Good round. I'm back.", true);
            }
            else WindowPlayHint();
            return true;
        }

        private void WindowPlayFound()
        {
            StopWindowPlay();
            Remark("(hide-and-seek)", "You found me. I almost had that one.", true);
        }

        private void WindowPlayHint()
        {
            WindowRound round = windowRound;
            if (round == null) return;
            if (!WindowPlayMotion()) { StopWindowPlay(); return; }
            round.Input = WindowPlayInput();
            if (round.Input == 0) return;
            if (!round.TriedHint) round.NudgeCancelled = false;
            round.PeekUntil = clock.Elapsed.TotalSeconds + 1.25;
            round.Cover = Rectangle.Empty;
            drawnClip = null;
            RenderFrame();
            if (round.TriedHint || !preferences.HideAndSeekNudge || !Security.On(Security.Windows) ||
                Interlocked.CompareExchange(ref windowNudgeBusy, 1, 0) != 0) return;
            round.TriedHint = true;
            uint input = round.Input;
            PlayWindow target = round.Target;
            Rectangle moved = target.Outer;
            int nudge = Math.Min(18, Math.Max(8, 12 * Ledges.Dpi(target.Handle) / 96));
            moved.Offset(round.Right ? -nudge : nudge, 0);
            if (!Rectangle.Inflate(target.Work, -18, -18).Contains(moved)) { Interlocked.Exchange(ref windowNudgeBusy, 0); return; }
            round.NudgeOuter = moved;
            WindowNudge lease = new WindowNudge(target, moved, delegate { return WindowPlay.Read(round.Window); }, WindowPlay.Move);
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool movedIt = false;
                try
                {
                    movedIt = lease.Apply(delegate
                    {
                        return !round.Cancelled && !round.NudgeCancelled && WindowPlayInput() == input &&
                            Security.On(Security.Windows) && !Native.Gaming();
                    });
                    if (movedIt)
                    {
                        Stopwatch pause = Stopwatch.StartNew();
                        while (pause.ElapsedMilliseconds < 420 && !round.Cancelled && !round.NudgeCancelled && WindowPlayInput() == input) Thread.Sleep(20);
                    }
                }
                catch (Exception) { }
                finally
                {
                    if (movedIt) try { lease.Restore(); } catch (Exception) { }
                    Interlocked.Exchange(ref windowNudgeBusy, 0);
                }
            });
        }

        private void StopWindowPlay()
        {
            WindowRound round = windowRound;
            WindowCloseShow closing = windowCloseShow;
            windowRound = null;
            windowCloseShow = null;
            if (round == null && closing == null) return;
            if (round != null) round.Cancelled = true;
            if (closing != null) { closing.Aborted = true; closing.Result.TrySetResult(false); }
            WindowPlayReturn(round == null ? closing.Origin : round.Origin, round == null ? closing.Seat : round.Seat);
        }

        private bool WindowPlayTick(double now)
        {
            WindowRound round = windowRound;
            WindowCloseShow closing = windowCloseShow;
            if (round == null && closing == null) return false;
            if (!WindowPlayMotion() || Native.Gaming() || KeyHeld(0x1B)) { StopWindowPlay(); return false; }
            uint input = WindowPlayInput();
            if (round != null)
            {
                if (input != round.Input && !round.NudgeCancelled)
                {
                    round.NudgeCancelled = true;
                    if (round.Moving) { StopWindowPlay(); return false; }
                }
                PlayWindow live = WindowPlay.Read(round.Window);
                bool leased = Volatile.Read(ref windowNudgeBusy) != 0 && live != null && live.Outer == round.NudgeOuter;
                if (!round.Target.Same(live) || (!leased && live.Outer != round.Target.Outer) || now - round.Started > 35)
                {
                    StopWindowPlay(); return false;
                }
                if (round.Moving)
                {
                    double progress = (now - round.Started) / 0.53;
                    WindowPlayPlace(WindowPlay.At(round.Origin, round.Aim, progress, false));
                    if (progress >= 1) { round.Moving = false; Play(idle); drawnClip = null; }
                }
                Rectangle cover = round.Moving || now < round.PeekUntil ? Rectangle.Empty : live.Visible;
                if (round.Cover != cover) { round.Cover = cover; drawnClip = null; }
                return true;
            }
            PlayWindow target = WindowPlay.Read(closing.Window);
            if (closing.Aborted || !closing.Current() || input != closing.Input ||
                !closing.Target.Same(target) || target.Outer != closing.Target.Outer)
            {
                StopWindowPlay(); return false;
            }
            double climb = (now - closing.Started) / 0.38;
            WindowPlayPlace(WindowPlay.At(closing.Origin, closing.Aim, climb, true));
            if (climb >= 1 && clip == walk) Play(perch);
            if (climb >= 1.23)
            {
                windowCloseShow = null;
                WindowPlayReturn(closing.Origin, closing.Seat);
                closing.Result.TrySetResult(true);
            }
            return true;
        }

        private void MaskWindowPlay(Bitmap image)
        {
            if (windowRound != null && !windowRound.Cover.IsEmpty) WindowPlay.Mask(image, anchor, windowRound.Cover);
        }

        private Func<OpenWindow, bool> WindowCloseAfterApproval(ToolArguments args, int ticket)
        {
            if (CallModeOn || remoteJobPhone != null ||
                !WindowPlay.CloseRequest(args, Security.Resuming, ticket == callAskTicket ? callAskText : null) || !Hands.Instant("app_window", args)) return null;
            return delegate(OpenWindow window) { return TryWindowClosePlay(window, ticket); };
        }

        private bool TryWindowClosePlay(OpenWindow window, int ticket)
        {
            Func<bool> current = delegate { return !quitting && ticket == asking && ticket != escAsk; };
            if (!current() || testing || InvokeRequired == false) return current();
            PlayWindow target = WindowPlay.Read(window);
            if (target == null) return current();
            uint input = WindowPlayInput();
            if (input == 0) return current();
            WindowCloseShow show = new WindowCloseShow { Target = target, Window = window, Current = current, Input = input };
            Post(delegate
            {
                if (show.Aborted || !current() || WindowPlayInput() != input)
                {
                    show.Result.TrySetResult(false);
                    return;
                }
                if (!WindowPlayMotion() || Native.Gaming() || windowRound != null || windowCloseShow != null)
                {
                    show.Result.TrySetResult(true);
                    return;
                }
                Rectangle body = BodyOnScreen(anchor, Body);
                int x = target.Visible.Right - Math.Max(28, body.Width / 2);
                int y = target.Visible.Top - body.Height / 2;
                Point aim = new Point(anchor.X + x - body.Left, anchor.Y + y - body.Top);
                if (!target.Work.Contains(new Rectangle(x, y, body.Width, body.Height)) || target.Work != Screen.FromPoint(Hip()).WorkingArea)
                {
                    show.Result.TrySetResult(true);
                    return;
                }
                show.Origin = anchor; show.Aim = aim; show.Seat = seat; show.Started = clock.Elapsed.TotalSeconds;
                windowCloseShow = show;
                WindowPlayPose(walk, false);
            });
            if (!show.Result.Task.Wait(650)) { show.Aborted = true; return false; }
            if (!show.Result.Task.Result || !current() || WindowPlayInput() != input) return false;
            PlayWindow live = WindowPlay.Read(window);
            return target.Same(live) && live.Outer == target.Outer;
        }
    }
}
