using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private Squad squad;
        private SquadWindow squadWindow;
        private readonly Dictionary<int, SquadBody> squadBodies = new Dictionary<int, SquadBody>();
        private readonly Dictionary<int, HerBrowser> squadWebs = new Dictionary<int, HerBrowser>();
        private int squadTurn;
        private double squadChatAt;
        private bool squadChatting, squadDone;
        internal Func<string, string, string> SquadBrain;
        internal Func<SquadMate, HerBrowser> SquadBrowserMaker;

        internal bool SquadOut { get { return squad != null; } }
        internal SquadWindow SquadShown { get { return squadWindow; } }

        private string SquadCheap(string system, string user) { return Brain.Aside(system, user, 500, true); }

        private string SquadLead(string system, string user) { return Brain.Aside(system, user, 900, true); }

        private bool SquadHeard(string text, ref Func<string, string> handed)
        {
            string line = SquadAsk(text);
            if (line == null) return false;
            handed = delegate { return line; };
            return true;
        }

        private string SquadAsk(string input)
        {
            if (SquadCalledBack(input)) return "Called my squad back.";
            int count;
            string job = Squad.JobIn(input, out count);
            if (job == null) return null;
            if (job.Length == 0) return squad != null ? "My squad's on \"" + HerComputer.Short(squad.Job, 60) + "\" right now." : "Squad's ready. What's the job?";
            if (squad != null) return "My squad's still on \"" + HerComputer.Short(squad.Job, 60) + "\". Say stop the squad if you want them on something else.";
            if (SquadBrain == null && (Brainless || Brain.Off)) return "I need a brain to run a squad. Pick one under Mainframe > BRAIN.";
            StartSquad(job, count);
            return "Splitting up for that. Hold Esc to call them back.";
        }

        private bool SquadCalledBack(string input)
        {
            if ((squad == null && squadWindow == null) || !Squad.StopAsked(input)) return false;
            SquadOff();
            return true;
        }

        private void StartSquad(string job, int count)
        {
            Squad started = new Squad(job);
            squad = started;
            squadDone = false;
            squadChatting = false;
            int turn = ++squadTurn;
            Func<string, string, string> cheap = SquadBrain ?? SquadCheap, lead = SquadBrain ?? SquadLead;
            string where = HerComputerFolder;
            if (Program.Smoke == null) Animate("glitch");
            Brain.Log("squad", -1, "started: " + HerComputer.Short(job, 120));
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (!started.Make(lead, count)) return;
                Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { if (turn == squadTurn) SquadSpread(started); }); });
                string answer = null, note;
                try { answer = started.Work(new HerComputer(where), cheap, lead, delegate(SquadMate mate) { return SquadBrowser(started, mate); }, delegate(SquadMate mate) { return new SquadHands(this, started, mate); }, delegate(SquadMate mate) { SquadBrowserDone(started, mate); Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { SquadMateDone(started, mate); }); }); }, out note); }
                catch (Exception error) { Brain.Log("squad", -1, "failed: " + error.Message); }
                Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { SquadFinished(started, answer, turn); }); });
            });
        }

        private HerBrowser SquadBrowser(Squad owner, SquadMate mate)
        {
            Func<SquadMate, HerBrowser> maker = SquadBrowserMaker;
            if (maker != null) return maker(mate);
            HerBrowser web = new HerBrowser(Path.Combine(HerComputerFolder, "squad", "browser-" + mate.Number), HerComputer.Page.Width, HerComputer.Page.Height);
            string problem;
            if (!web.Start(out problem))
            {
                web.Dispose();
                Brain.Log("squad", -1, mate.Name + ": " + problem);
                return null;
            }
            HerBrowser old = null;
            bool kept = false;
            lock (squadWebs)
            {
                if (!owner.Stopped)
                {
                    if (squadWebs.TryGetValue(mate.Number, out old) && old == web) old = null;
                    squadWebs[mate.Number] = web;
                    kept = true;
                }
            }
            if (old != null) old.Dispose();
            if (kept) return web;
            web.Dispose();
            return null;
        }

        private void SquadBrowserDone(Squad owner, SquadMate mate)
        {
            HerBrowser web;
            lock (squadWebs)
            {
                if (owner.Stopped || !squadWebs.TryGetValue(mate.Number, out web)) return;
                squadWebs.Remove(mate.Number);
            }
            ThreadPool.QueueUserWorkItem(delegate { try { web.Dispose(); } catch (Exception) { } });
        }

        private HerBrowser SquadWeb(int number)
        {
            HerBrowser web;
            lock (squadWebs) return squadWebs.TryGetValue(number, out web) ? web : null;
        }

        private void SquadBrowsersOff()
        {
            List<HerBrowser> closing;
            lock (squadWebs) { closing = new List<HerBrowser>(squadWebs.Values); squadWebs.Clear(); }
            if (closing.Count == 0) return;
            ThreadPool.QueueUserWorkItem(delegate { foreach (HerBrowser web in closing) try { web.Dispose(); } catch (Exception) { } });
        }

        private PixelPoint SquadHome { get { System.Drawing.PointF middle = MiddleNow(); return new PixelPoint((int)middle.X, (int)middle.Y); } }

        private void SquadSpread(Squad started)
        {
            if (started != squad || quitting) return;
            PixelPoint home = SquadHome;
            Avalonia.Platform.Screen screen = Screens == null ? null : Screens.ScreenFromPoint(home) ?? Screens.Primary;
            PixelRect room = screen == null ? new PixelRect(0, 0, 1920, 1080) : screen.Bounds;
            if (squadWindow == null)
            {
                SquadWindow opened = new SquadWindow(room, screen == null ? 1 : screen.Scaling, idle, walk, Px(body.Size));
                opened.Cleared = SquadCleared;
                opened.Ticked = delegate(double tick) { if (squadWindow == opened) SquadTick(tick); };
                squadWindow = opened;
                squadBodies.Clear();
                opened.Open();
            }
            PixelRect work = WorkAt(home);
            double y = Math.Max(work.Y - room.Y + SquadWindow.LaptopHeight, Math.Min(work.Bottom - room.Y - Px(body.Size) * 0.55 - 30, home.Y - room.Y));
            List<System.Drawing.PointF> spots = Squad.Stations(started.Mates.Count, work.X - room.X, work.Right - room.X, y, home.X - room.X);
            for (int i = 0; i < started.Mates.Count; i++)
            {
                SquadMate mate = started.Mates[i];
                SquadBody copy = squadWindow.Add(mate.Number, home.X - room.X, home.Y - room.Y);
                copy.Posted = true;
                copy.ToX = spots[i].X;
                copy.ToY = spots[i].Y;
                copy.FaceX = home.X - room.X;
                copy.Tag = mate.Name;
                copy.Ink = i;
                copy.Screen = SquadBlank();
                copy.Caption = HerComputer.Short(mate.Part, 34);
                squadBodies[mate.Number] = copy;
            }
            squadChatAt = squadWindow.Now + 6;
        }

        private static Bitmap SquadBlank()
        {
            using (SKBitmap blank = new SKBitmap(SquadWindow.LaptopWidth, SquadWindow.LaptopHeight, SKColorType.Bgra8888, SKAlphaType.Premul))
            {
                blank.Erase(new SKColor(30, 26, 40));
                return ToAvalonia(blank);
            }
        }

        private static Bitmap ToAvalonia(SKBitmap picture)
        {
            using (SKImage image = SKImage.FromBitmap(picture))
            using (SKData png = image.Encode(SKEncodedImageFormat.Png, 90))
            using (MemoryStream stream = new MemoryStream(png.ToArray()))
                return new Bitmap(stream);
        }

        internal static Bitmap SquadPicture(byte[] jpeg)
        {
            if (jpeg == null || jpeg.Length == 0) return null;
            try
            {
                using (SKBitmap shot = SKBitmap.Decode(jpeg))
                {
                    if (shot == null) return null;
                    using (SKBitmap small = shot.Resize(new SKImageInfo(SquadWindow.LaptopWidth, SquadWindow.LaptopHeight), SKFilterQuality.High))
                        return small == null ? null : ToAvalonia(small);
                }
            }
            catch (Exception) { return null; }
        }

        private void SquadShows(Squad from, SquadMate mate, string caption, Bitmap picture)
        {
            SquadBody copy;
            if (from != squad || squadWindow == null || !squadBodies.TryGetValue(mate.Number, out copy) || !squadWindow.Bodies.Contains(copy))
            {
                if (picture != null) picture.Dispose();
                return;
            }
            if (caption != null) copy.Caption = HerComputer.Short(caption, 34);
            if (picture == null) return;
            copy.Screen = picture;
        }

        private void SquadMateDone(Squad from, SquadMate mate)
        {
            SquadBody copy;
            if (from != squad || squadWindow == null || !squadBodies.TryGetValue(mate.Number, out copy) || !squadWindow.Bodies.Contains(copy)) return;
            PixelRect room = squadWindow.Room;
            PixelPoint home = SquadHome;
            copy.Caption = mate.State == "done" ? "done" : mate.State;
            string found = HerComputerWindow.FirstLine(mate.Answer);
            if (mate.State == "done" && found.Length > 0) copy.Note = found;
            copy.Posted = false;
            copy.Returning = true;
            copy.Screen = null;
            copy.RestUntil = squadWindow.Now + 1.6;
            copy.ToX = home.X - room.X;
            copy.ToY = home.Y - room.Y;
        }

        private void SquadFinished(Squad from, string answer, int turn)
        {
            if (from != squad || turn != squadTurn) return;
            squad = null;
            squadDone = true;
            SquadBrowsersOff();
            if (squadWindow != null && squadWindow.Bodies.Count == 0) SquadWindowOff();
            if (answer == null || quitting) return;
            Brain.Log("squad", -1, "done: " + HerComputer.Short(from.Job, 120));
            if (Program.Smoke == null) Animate("grin");
            Blurt("squad", HerComputer.Short(answer, 900));
            if (Program.Smoke != null || errandQuiet < 120000) return;
            lock (remoteGate)
            {
                RemoteLink link = remoteLink;
                if (link == null || !NetGate.On(RemotePush.Feature)) return;
                string title = "Squad done: " + HerComputer.Short(from.Job, 60), said = HerComputerWindow.FirstLine(answer);
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try { link.Notify("done", title, said, null, null, null); }
                    catch (Exception error) { Brain.Log("squad", -1, "phone: " + error.Message); }
                });
            }
        }

        private void SquadCleared()
        {
            bool had = squad != null;
            SquadOff();
            if (had && Program.Smoke == null && !away) Blurt("squad", "Called my squad back.");
        }

        internal void SquadOff()
        {
            squadTurn++;
            squadChatting = false;
            Squad stopping = squad;
            squad = null;
            squadDone = true;
            if (stopping != null) stopping.Stop();
            SquadBrowsersOff();
            SquadWindowOff();
        }

        private void SquadWindowOff()
        {
            SquadWindow closing = squadWindow;
            squadWindow = null;
            squadBodies.Clear();
            if (closing != null) closing.Stop();
        }

        private void SquadTick(double now)
        {
            if (squadWindow == null) return;
            if (squadDone && squadWindow.Bodies.Count == 0) { SquadWindowOff(); return; }
            Squad current = squad;
            if (current == null || squadChatting || now < squadChatAt || current.Chats >= Squad.MostChats || !current.Working) return;
            if (Program.Smoke != null || away || Hushed || !Talk.Quiet) return;
            squadChatting = true;
            current.Chats++;
            int turn = squadTurn;
            string ask = current.ChatPrompt();
            Func<string, string, string> cheap = SquadBrain ?? SquadCheap;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string said = null;
                try { said = cheap(Squad.ChatSystem, ask); }
                catch (Exception problem) { Brain.Log("squad", -1, problem.Message); }
                Dispatcher.UIThread.Post(delegate
                {
                    Program.Guard(delegate
                    {
                        if (turn != squadTurn) return;
                        List<KeyValuePair<int, string>> lines = SquadScript(said);
                        if (lines.Count > 0) current.LastChat = lines[lines.Count - 1].Value;
                        SquadLine(lines, 0, turn);
                    });
                });
            });
        }

        internal static List<KeyValuePair<int, string>> SquadScript(string said)
        {
            List<KeyValuePair<int, string>> lines = new List<KeyValuePair<int, string>>();
            foreach (string row in (said ?? "").Split('\n'))
            {
                System.Text.RegularExpressions.Match line = System.Text.RegularExpressions.Regex.Match(row.Trim(), @"^(?:capri\s*)?(\d{1,6})\s*[:.)\-]\s*(.+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (line.Success) lines.Add(new KeyValuePair<int, string>(int.Parse(line.Groups[1].Value), line.Groups[2].Value.Trim()));
            }
            return lines;
        }

        private void SquadLater(int wait, List<KeyValuePair<int, string>> lines, int at, int turn)
        {
            DispatcherTimer later = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(1, wait)) };
            later.Tick += delegate { later.Stop(); Program.Guard(delegate { SquadLine(lines, at, turn); }); };
            later.Start();
        }

        private void SquadLine(List<KeyValuePair<int, string>> lines, int at, int turn)
        {
            if (turn != squadTurn || squadWindow == null) return;
            if (!Talk.Quiet) { SquadLater(400, lines, at, turn); return; }
            if (at >= lines.Count)
            {
                squadChatting = false;
                squadChatAt = squadWindow.Now + 10 + random.NextDouble() * 6;
                return;
            }
            string line = lines[at].Value;
            int who = lines[at].Key;
            SquadBody copy = null;
            if (who > 0 && (!squadBodies.TryGetValue(who, out copy) || !squadWindow.Bodies.Contains(copy))) { SquadLine(lines, at + 1, turn); return; }
            double seconds = 1 + line.Length * 0.06;
            if (copy == null) Blurt("squad", line);
            else squadWindow.Say(copy, line, squadWindow.Now + seconds + 1);
            SquadLater((int)(seconds * 1000) + 300, lines, at + 1, turn);
        }

        private sealed class SquadHands : HerHands
        {
            private readonly Pet her;
            private readonly Squad squad;
            private readonly SquadMate mate;
            private DateTime shotAt = DateTime.MinValue;

            internal SquadHands(Pet owner, Squad from, SquadMate who) { her = owner; squad = from; mate = who; }

            public void Status(string text)
            {
                squad.Doing(mate, text);
                Bitmap picture = null;
                HerBrowser web = her.SquadWeb(mate.Number);
                if (web != null && web.Running && !squad.Stopped && (DateTime.UtcNow - shotAt).TotalSeconds >= 1)
                {
                    shotAt = DateTime.UtcNow;
                    try { picture = SquadPicture(web.Frame(55)); }
                    catch (Exception) { picture = null; }
                }
                Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { her.SquadShows(squad, mate, text, picture); }); });
            }

            public void Show(string app) { }
            public void Point(string spot) { }
            public void PointPage(System.Drawing.Rectangle box) { }
            public void Click() { }
            public void Typing(string field, string text) { }
            public void Bubble(string line) { }
            public void Changed() { }
        }

        internal void SquadChecks(List<string> checks)
        {
            Func<string, string, string> brainWas = SquadBrain;
            try
            {
                SquadBrain = null;
                if (SquadAsk("what's your favourite colour") != null || SquadAsk("stop the squad") != null) throw new Exception("Her squad answered a line that wasn't for it.");
                if (SquadAsk("squad up") != "Squad's ready. What's the job?") throw new Exception("Her squad didn't ask what the job was.");
                Squad shown = new Squad("find a mouse and a keyboard");
                shown.Mates.AddRange(Squad.Plan("1. mouse scout | find a mouse\n2. keyboard scout | find a keyboard\n3. deal hunter | find a deal", 0));
                squad = shown;
                squadDone = false;
                SquadSpread(shown);
                if (squadWindow == null || squadWindow.Bodies.Count != 3 || squadBodies.Count != 3) throw new Exception("Her squad didn't step out of her.");
                if (squadBodies[2].Tag != "keyboard scout" || !squadBodies[2].Posted || squadBodies[2].Screen == null) throw new Exception("A copy in her squad came out without her name or laptop.");
                byte[] page;
                using (SKBitmap white = new SKBitmap(640, 300))
                {
                    white.Erase(SKColors.White);
                    using (SKImage image = SKImage.FromBitmap(white))
                    using (SKData jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 80)) page = jpeg.ToArray();
                }
                Bitmap small = SquadPicture(page);
                if (small == null || small.PixelSize.Width != SquadWindow.LaptopWidth) throw new Exception("Her squad's laptops couldn't show a page.");
                SquadShows(shown, shown.Mates[0], "Searching for gaming mice", small);
                if (squadBodies[1].Caption != "Searching for gaming mice" || squadBodies[1].Screen != small) throw new Exception("A copy's laptop didn't say what she's doing.");
                if (SquadAsk("squad up and find a monitor").IndexOf("still on", StringComparison.Ordinal) < 0) throw new Exception("Her squad took a second job while the first was out.");
                foreach (string chat in new[] { "my squad won't stop dying", "I'm playing valorant with the squad", "squad, let's go", "let's split up and find the ghost room" })
                    if (SquadAsk(chat) != null || squad != shown || shown.Stopped || squadWindow == null) throw new Exception("Her squad answered or was called back by a line that wasn't for it: " + chat);
                double now = squadWindow.Now;
                for (int i = 0; i < 160; i++) squadWindow.Advance(now += 0.1);
                SquadBody first = squadBodies[1];
                if (Math.Abs(first.X - first.ToX) > 1 || Math.Abs(first.Y - first.ToY) > 1) throw new Exception("A copy in her squad didn't walk to her spot.");
                shown.Mates[0].State = "done";
                shown.Mates[0].Answer = "The Logitech G305 is $29 and great.";
                SquadMateDone(shown, shown.Mates[0]);
                if (!first.Returning || first.Note == null) throw new Exception("A copy in her squad didn't bring her find back.");
                for (int i = 0; i < 80; i++) squadWindow.Advance(now += 0.1);
                if (squadWindow.Bodies.Contains(first)) throw new Exception("A copy in her squad didn't merge back into her.");
                bool cleared = false;
                Action clearedWas = squadWindow.Cleared;
                squadWindow.EscDown = delegate { return true; };
                squadWindow.Cleared = delegate { cleared = true; };
                squadWindow.Advance(now += 0.1);
                squadWindow.Advance(now += 0.8);
                if (!cleared) throw new Exception("Holding Esc didn't call her squad back.");
                squadWindow.EscDown = delegate { return false; };
                squadWindow.Cleared = clearedWas;
                if (SquadAsk("stop the squad") != "Called my squad back." || squadWindow != null || squad != null || !shown.Stopped) throw new Exception("Her squad didn't stop when called back.");
                List<KeyValuePair<int, string>> script = SquadScript("1: I'm on mice\n2. keyboards next\nnot a line");
                if (script.Count != 2 || script[1].Key != 2) throw new Exception("Her squad's chatter was read wrong.");
            }
            finally { SquadBrain = brainWas; SquadOff(); }
            checks.Add("PASS her squad on Linux: asked straight out she splits into named copies that walk to their spots with laptops showing what they're doing, a finished copy carries her find back and merges in, a second job waits, chat about other squads is left alone, and Esc or stop the squad calls them back");
        }
    }
}
