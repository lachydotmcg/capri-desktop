using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Platform;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private sealed class Errand
        {
            internal string Id, Task, Answer, Note, Suggest;
        }

        private const int ErrandQueueMost = 5;
        private const double ErrandGap = 20;
        private const double ErrandTravel = 40;

        private readonly List<Errand> errandQueue = new List<Errand>();
        private Errand errandNow;
        private ErrandNote errandNote;
        private double errandLast = -1000;
        private double errandGoUntil;
        private bool errandGoing, errandWalked, errandArrived, errandSent;
        private long errandQuiet;

        internal int ErrandsWaiting { get { return errandQueue.Count; } }
        internal ErrandNote ErrandCard { get { return errandNote; } }

        internal void DeliverErrand(string id, string task, string answer, string notePath, string suggest)
        {
            Errand item = new Errand { Id = id ?? "", Task = task ?? "", Answer = answer ?? "", Note = notePath ?? "", Suggest = suggest ?? "" };
            if (item.Id.Length > 0) errandQueue.RemoveAll(delegate(Errand old) { return old.Id == item.Id; });
            errandQueue.Add(item);
            while (errandQueue.Count > ErrandQueueMost) errandQueue.RemoveAt(0);
        }

        private bool ErrandNews(string kind, string body, string job)
        {
            if (Program.Smoke != null || errandQuiet < 120000) return false;
            string said = RemoteMessages.CleanText(body, 200);
            if (said.Length == 0) return false;
            lock (remoteGate)
            {
                RemoteLink link = remoteLink;
                if (link == null || !NetGate.On(RemotePush.Feature)) return false;
                link.Notify(kind, kind == "done" ? "Errand done" : "Capri", said, kind == "done" && RemoteMessages.IdOk(job) ? job : null, null, null);
            }
            return true;
        }

        private bool ErrandFree(long quiet)
        {
            return quiet >= 0 && quiet <= 60000 && !Hushed && !quitting && !dragging && !pressed && !falling && !Talk.Typing && outro == null && popOut < 0 && nudgeOut < 0 && Talk.Quiet && !JobActive && !FullScreen() && (ContextMenu == null || !ContextMenu.IsOpen);
        }

        private bool ErrandReady(double now, long quiet)
        {
            return errandQueue.Count > 0 && errandNow == null && errandNote == null && now - errandLast >= ErrandGap && ErrandFree(quiet);
        }

        private void CheckErrands(long quiet)
        {
            errandQuiet = quiet;
            double now = Now;
            if (quitting) { CloseErrandNote(); errandNow = null; errandGoing = false; return; }
            if (errandNote != null && !errandNote.IsVisible) errandNote = null;
            if (errandNote != null) { FollowErrandNote(); return; }
            if (errandNow != null)
            {
                if (!errandGoing) { errandNow = null; return; }
                bool there = (errandArrived || (errandWalked && !walking) || errandSent && !away) && outro == null;
                if (there || now >= errandGoUntil) ShowErrand();
                return;
            }
            if (!ErrandReady(now, quiet)) return;
            StartErrand(now);
        }

        private void StartErrand(double now)
        {
            errandNow = errandQueue[0];
            errandQueue.RemoveAt(0);
            errandLast = now;
            errandGoUntil = now + ErrandTravel;
            errandGoing = true;
            errandWalked = errandArrived = errandSent = false;
            PixelPoint? pointer = Desk.Pointer();
            if (pointer == null || Saved.PngOnly) { if (away) ComeBack(); errandArrived = true; return; }
            PixelPoint cursor = pointer.Value;
            PixelRect area = WorkAt(cursor);
            int size = Px(body.Size);
            if (!away && seat != null && !seat.Free && !walking && !dragging && !falling && !hanging && !lying && GlassMotion.Effective != GlassMotionMode.Off)
            {
                PixelPoint hip = Hip;
                if (WorkAt(hip) == area && Math.Abs(cursor.X - hip.X) <= size * 4)
                {
                    if (!WalkToward(cursor.X, area)) errandArrived = true;
                    return;
                }
            }
            int offset = (int)(size * 0.75f) * (cursor.X > area.X + area.Width / 2 ? -1 : 1);
            errandSent = true;
            Teleport(new PixelPoint(Math.Max(area.X, Math.Min(area.Right - size, cursor.X + offset)), area.Bottom));
        }

        private bool WalkToward(int x, PixelRect area)
        {
            PixelPoint hip = Hip;
            int size = Px(body.Size);
            int offset = (int)(size * 0.75f) * (x > area.X + area.Width / 2 ? -1 : 1);
            int from = StrollFrom(Math.Max(seat.Left, area.X), true), to = StrollTo(Math.Min(seat.Right, area.Right), false);
            int target = Math.Max(from, Math.Min(to, x + offset));
            if (Math.Abs(target - hip.X) < Math.Max(4, size / 10)) return false;
            SetFacing(target < hip.X);
            PixelPoint standing = Standing(hip.X, seat.Y);
            walkTo = standing.X + target - hip.X;
            walking = true;
            Move(standing);
            walkStep = Now;
            walkCarry = 0;
            Play(walk);
            errandWalked = true;
            return true;
        }

        private PixelRect ErrandBody()
        {
            int size = Px(body.Size);
            int x = Position.X + Px(body.Centre.X), y = Position.Y + Px(body.Centre.Y);
            return new PixelRect(x - size / 4, y - size / 2, Math.Max(1, size / 2), Math.Max(1, size));
        }

        private void ShowErrand()
        {
            Errand item = errandNow;
            errandGoing = false;
            if (walking) { walking = false; Play(seat != null ? perch : idle); }
            bool canOpen = false;
            try { canOpen = item.Note.Length > 0 && File.Exists(item.Note); }
            catch (Exception) { }
            bool canWatch = item.Suggest.Trim().Length > 0;
            string line = ErrandNote.First(item.Answer);
            if (line.Length > 0) Blurt("her computer", line);
            CloseErrandNote();
            if (Program.Smoke != null && !Pet.AskInTests) { errandNow = null; return; }
            ErrandNote note = new ErrandNote(item.Task, item.Answer, canOpen, canWatch);
            note.OpenNote = delegate { if (!Saved.HerComputer) return; ShowHerComputer(true).ShowNote(item.Note); };
            note.Watch = delegate { if (!Saved.HerComputer) return; string said = ShowHerComputer(false).Watch(item.Suggest); if (said != null) Blurt("her computer", said); };
            note.Closed += delegate { if (errandNote == note) { errandNote = null; errandNow = null; } };
            errandNote = note;
            PixelRect spot = ErrandBody();
            note.Arrive(spot, WorkAt(new PixelPoint(spot.X + spot.Width / 2, spot.Y + spot.Height / 2)), !FacingLeft, DesktopScaling);
        }

        private void FollowErrandNote()
        {
            if (errandNote == null) return;
            PixelRect spot = ErrandBody();
            errandNote.Follow(spot, WorkAt(new PixelPoint(spot.X + spot.Width / 2, spot.Y + spot.Height / 2)), !FacingLeft, DesktopScaling);
        }

        internal void CloseErrandNote()
        {
            ErrandNote note = errandNote;
            errandNote = null;
            if (note != null) note.Close();
        }

        private void ForgetErrands()
        {
            errandQueue.Clear();
            CloseErrandNote();
            errandGoing = false;
        }

        internal void ErrandChecks(List<string> checks)
        {
            string longAnswer = "I found three good options for the trip and compared them by price, travel time and reviews, then wrote everything into the note with links so you can pick one without searching again. The cheapest is the night train but it takes much longer than the others and the seats are not great, the middle one is the best value overall.";
            ErrandNote both = new ErrandNote("compare train tickets for the long weekend away next month please", longAnswer, true, true);
            Rect client = new Rect(both.Card);
            if (both.Lines.Length != 4 || !both.Lines[3].EndsWith("…")) throw new Exception("A long errand answer did not wrap to four lines with an ellipsis: " + both.Lines.Length);
            if (both.Heading.Length > 40 || !both.Heading.StartsWith("Done: ")) throw new Exception("An errand note's heading was not trimmed: " + both.Heading);
            if (!client.Contains(both.OpenBox) || !client.Contains(both.WatchBox) || !client.Contains(both.CloseBox) || both.OpenBox.Intersects(both.WatchBox)) throw new Exception("An errand note's buttons did not lay out inside it.");
            bool opened = false, watched = false;
            both.OpenNote = delegate { opened = true; };
            both.Watch = delegate { watched = true; };
            both.ClickWatch();
            if (!watched || opened) throw new Exception("Keep an eye on it did not call its handler alone.");
            ErrandNote plain = new ErrandNote("hi", "All done, nothing to add.", false, false);
            if (plain.HasOpen || plain.HasWatch || plain.OpenBox != default(Rect) || plain.WatchBox != default(Rect) || plain.Lines.Length != 1) throw new Exception("An errand note without a note or a suggestion still showed buttons.");
            plain.OpenNote = delegate { opened = true; };
            plain.ClickOpen();
            if (opened) throw new Exception("An errand note without a note file still opened one.");
            ErrandNote only = new ErrandNote("", "ok", true, false);
            if (!only.HasOpen || only.HasWatch || only.OpenBox == default(Rect) || only.WatchBox != default(Rect) || only.Heading != "All done") throw new Exception("An errand note with only a note showed the wrong buttons.");
            PixelRect screen = new PixelRect(0, 0, 1000, 800);
            PixelSize card = new PixelSize(320, 160);
            foreach (PixelRect spot in new[] { new PixelRect(900, 600, 100, 200), new PixelRect(0, 700, 100, 100), new PixelRect(400, 0, 100, 100), new PixelRect(450, 300, 100, 400) })
                foreach (bool right in new[] { true, false })
                    if (!screen.Contains(new PixelRect(ErrandNote.Spot(card, spot, screen, right, 10), card))) throw new Exception("An errand note left the working area beside " + spot + ".");
            if (ErrandNote.First("I found it. Then more words here.") != "I found it." || ErrandNote.First("short") != "short") throw new Exception("An errand's first sentence was cut wrong.");
            List<Errand> queueWas = new List<Errand>(errandQueue);
            double lastWas = errandLast;
            Errand nowWas = errandNow;
            try
            {
                errandQueue.Clear();
                errandNow = null;
                foreach (string id in new[] { "a", "b", "c", "d", "e", "f" }) DeliverErrand(id, "task " + id, "answer " + id, "", "");
                if (errandQueue.Count != 5 || errandQueue[0].Id != "b" || errandQueue[4].Id != "f") throw new Exception("The errand queue did not keep its five newest.");
                DeliverErrand("c", "task c", "newer answer", "", "watch");
                if (errandQueue.Count != 5 || errandQueue.FindAll(old => old.Id == "c").Count != 1 || errandQueue[4].Answer != "newer answer") throw new Exception("An errand with the same id did not replace the old one.");
                errandLast = -1000;
                if (ErrandReady(Now, 61000) || ErrandReady(Now, 130000)) throw new Exception("An errand was delivered to someone who was away.");
                if (ErrandReady(Now, 0) != ErrandFree(0)) throw new Exception("An errand didn't wait for her to be free.");
                errandLast = Now - 10;
                if (ErrandReady(Now, 0)) throw new Exception("Two errands were delivered less than twenty seconds apart.");
                errandLast = -1000;
                errandNow = errandQueue[0];
                if (ErrandReady(Now, 0)) throw new Exception("A second errand started while one was being delivered.");
                errandNow = null;
                ForgetErrands();
                if (errandQueue.Count != 0 || errandNote != null || ErrandReady(Now, 0)) throw new Exception("Forgetting errands left some to deliver.");
            }
            finally
            {
                errandQueue.Clear();
                errandQueue.AddRange(queueWas);
                errandLast = lastWas;
                errandNow = nowWas;
            }
            checks.Add("PASS errand notes on Linux: a long answer wraps to four lines inside the card, buttons show only when there is a note or a suggestion, the card stays on the working area, the queue keeps five and replaces by id, and delivery waits while they are away or busy");
        }
    }
}
