using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember(EmitDefaultValue = false)] internal bool DoomscrollGuard;
        [DataMember(EmitDefaultValue = false)] internal int DoomscrollLimit;
    }

    internal sealed partial class Pet
    {
        private readonly Doomscroll doomscroll = new Doomscroll();
        private bool doomSulk;
        private double doomAt = -1;

        internal bool DoomscrollOn { get { return Saved.DoomscrollGuard; } }

        internal int DoomscrollLimit { get { return Doomscroll.Limit(Saved.DoomscrollLimit); } }

        internal int DoomscrollStage { get { return doomscroll.Stage; } }

        internal int DoomscrollStep { get { return DoomscrollOn ? 1 + Math.Max(0, Array.IndexOf(Doomscroll.Limits, DoomscrollLimit)) : 0; } }

        internal void SetDoomscrollStep(int step)
        {
            bool on = step > 0;
            int limit = on ? Doomscroll.Limits[Math.Min(step, Doomscroll.Limits.Length) - 1] : DoomscrollLimit;
            if (on == Saved.DoomscrollGuard && (!on || Saved.DoomscrollLimit == limit)) return;
            if (on) Saved.DoomscrollLimit = limit;
            Saved.DoomscrollGuard = on;
            EndDoomscroll();
            Save();
            NotifySettings();
        }

        private void EndDoomscroll()
        {
            doomscroll.Reset();
            EndDoomSulk();
        }

        private void EndDoomSulk()
        {
            if (!doomSulk) return;
            doomSulk = false;
            if (Sulking) Forgive();
        }

        private bool DoomFree(bool full)
        {
            return DoomscrollOn && !full && !Hushed && !away && !quitting && !Listening && !dragging && !riding && !falling && !Asleep
                && !Talk.Typing && !Talk.Thinks && !Talk.Aloud && !ComputerJobs.Active;
        }

        private OpenWindow DoomFront()
        {
            IntPtr front = Hands.Foreground();
            if (front == IntPtr.Zero) return null;
            foreach (OpenWindow window in Hands.Windows()) if (window.Handle == front) return window;
            return null;
        }

        private void CheckDoomscroll(double now)
        {
            if (!DoomscrollOn && !doomscroll.Active && !doomSulk) return;
            if (now < doomAt) return;
            doomAt = now + 1;
            OpenWindow front;
            try { front = DoomFront(); }
            catch (Exception) { front = null; }
            string line;
            DoomMove move = doomscroll.Tick(front == null ? null : front.Program, front == null ? null : front.Title, DoomscrollOn, Saved.DoomscrollLimit, DoomFree(FullScreen()), now, out line);
            if (move == DoomMove.None)
            {
                if (doomSulk && !doomscroll.Active) EndDoomSulk();
                return;
            }
            switch (move)
            {
                case DoomMove.Nudge:
                    Play(seat != null ? perchGlitch : glitch);
                    break;
                case DoomMove.Perch:
                    DoomPerch(front);
                    break;
                case DoomMove.Sulk:
                    DoomSulk(now);
                    break;
                case DoomMove.Pout:
                    if (!Sulking) DoomSulk(now);
                    else Play(seat != null ? perchGlitch : glitch);
                    break;
                case DoomMove.Free:
                    EndDoomSulk();
                    if (lying) SitUp();
                    Play(seat != null ? perchGlitch : glitch);
                    break;
            }
            Blurt("doomscroll", line);
        }

        private void DoomSulk(double now)
        {
            if (!Sulking) Sulk(now);
            doomSulk = true;
            LieHere();
        }

        private void DoomPerch(OpenWindow front)
        {
            List<Ledge> spots = front == null ? new List<Ledge>() : Ledges().FindAll(ledge => ledge.Window == front.Handle.ToInt64());
            spots.RemoveAll(ledge => !MoveRoom(ledge));
            if (spots.Count == 0) { HangHere(); return; }
            Ledge spot = spots[0];
            foreach (Ledge each in spots) if (each.Right - each.Left > spot.Right - spot.Left) spot = each;
            StopMoves();
            ComeBack();
            Halt();
            dancing = false;
            int x = spot.Left + (spot.Right - spot.Left) / 2;
            GlitchOut(delegate { Hop(spot, x); }, true);
        }

        private string DoomSnooze(string said)
        {
            if (!doomscroll.Active) return null;
            bool refused;
            string line = doomscroll.Snooze(said, out refused);
            if (line == null) return null;
            if (refused) DoomSulk(Now);
            else
            {
                EndDoomSulk();
                if (lying) SitUp();
            }
            return line;
        }

        internal void DoomscrollChecks(List<string> checks)
        {
            bool guardWas = Saved.DoomscrollGuard;
            int limitWas = Saved.DoomscrollLimit;
            try
            {
                if (new Settings().DoomscrollGuard) throw new Exception("The doomscroll guard started on.");
                SetDoomscrollStep(0);
                if (DoomscrollStep != 0 || DoomscrollOn) throw new Exception("Scroll limit Off left the guard on.");
                SetDoomscrollStep(1);
                if (!DoomscrollOn || DoomscrollLimit != 30 || DoomscrollStep != 1) throw new Exception("Scroll limit's first step isn't the 30 s test: " + DoomscrollShown);
                SetDoomscrollStep(4);
                if (DoomscrollLimit != 900 || DoomscrollStep != 4) throw new Exception("Scroll limit's fourth step isn't 15 min: " + DoomscrollShown);
                string[][] seen = {
                    new[] { "firefox", "For You | TikTok — Mozilla Firefox", "TikTok" },
                    new[] { "chromium", "Home / X - Chromium", "X" },
                    new[] { "brave-browser", "r/linux - Brave", "Reddit" },
                    new[] { "google-chrome", "(3) #shorts funny - YouTube - Google Chrome", "YouTube Shorts" },
                    new[] { "zen", "Instagram — Zen Browser", "Instagram" }
                };
                foreach (string[] one in seen)
                {
                    DoomSite site = doomscroll.Match(one[0], one[1]);
                    if (site == null || site.Name != one[2]) throw new Exception("On Linux, " + one[0] + " showing \"" + one[1] + "\" read as " + (site == null ? "nothing" : site.Name) + ", not " + one[2] + ".");
                }
                if (doomscroll.Match("kitty", "nvim notes.md") != null || doomscroll.Match("Capri", "Capri Mainframe") != null) throw new Exception("Her own windows or a terminal counted as doomscrolling.");
                SetDoomscrollStep(1);
                string line;
                DoomMove move = DoomMove.None;
                for (int second = 0; second <= 31 && move == DoomMove.None; second++) move = doomscroll.Tick("firefox", "TikTok — Mozilla Firefox", true, 30, true, 1000 + second, out line);
                if (move != DoomMove.Nudge) throw new Exception("Thirty seconds of TikTok on the 30 s test gave " + move + ", not a nudge.");
                string snoozed = DoomSnooze("5 more minutes");
                if (string.IsNullOrEmpty(snoozed) || DoomSnooze("what's the weather") != null) throw new Exception("Five more minutes didn't snooze the guard, or another line did.");
            }
            finally
            {
                Saved.DoomscrollGuard = guardWas;
                Saved.DoomscrollLimit = limitWas;
                EndDoomscroll();
                Save();
            }
            checks.Add("PASS doomscroll guard on Mac and Linux: Off by default, the Scroll limit steps, Firefox, Chromium, Chrome, Brave and Zen titles, her own windows skipped, the nudge and five more minutes");
        }

        internal string DoomscrollShown { get { return (Saved.DoomscrollGuard ? "on" : "off") + " | " + DoomscrollLimit + " | " + doomscroll.Stage; } }
    }
}
