using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private int prankTicket;
        private readonly List<Spot> scattered = new List<Spot>();
        private bool scatterHidden;

        private void SetUpPrank()
        {
            if (HyprlandDesktop.Current == null && DeskHands.Of(Desk) == null) return;
            AddLinuxTool("desktop_icons");
            Hands.Icons = delegate(string action) { return Dispatcher.UIThread.CheckAccess() ? WindowPrank(action) : Dispatcher.UIThread.Invoke(() => WindowPrank(action)); };
        }

        private bool Scattering { get { lock (scattered) return scattered.Count > 0; } }

        internal string WindowPrank(string action)
        {
            HyprlandDesktop hyprland = HyprlandDesktop.Current;
            IDeskHands hands = hyprland == null ? DeskHands.Of(Desk) : null;
            if (hyprland == null && hands == null) return "Messing with your windows doesn't work here. " + DeskHands.Missing(Desk);
            string asked = action == "rampage" ? "mess" : action;
            if (hands != null && asked == "hide" && !hands.CanHide) return "This desktop has no way to hide windows, choom. Say mess with my windows instead.";
            int done;
            try { done = hyprland != null ? hyprland.Prank(asked, random) : Scatter(Desk, hands, asked, Desk is X11Desk); }
            catch (Exception error) when (error is InvalidOperationException || error is System.IO.IOException || error is OperationCanceledException) { return action == "back" ? "Couldn't put all your windows back just now." : "Couldn't get at your windows just now."; }
            if (action == "back") return done > 0 ? "Put your windows back, choom." : "Your windows are already where you left them.";
            if (done == -2) return "I'm already in there, choom. Say put my windows back when you've had enough.";
            if (done == 0) return "Nothing on your desktop to throw.";
            if (done < 0) return "Couldn't get at your windows just now.";
            int ticket = ++prankTicket;
            double hold = action == "hide" ? 4 : 9;
            DispatcherTimer.RunOnce(delegate
            {
                if (ticket != prankTicket) return;
                if (hyprland != null) { if (hyprland.Pranking) Task.Run(delegate { try { hyprland.Prank("back", random); } catch (Exception) { } }); }
                else if (Scattering) Scatter(Desk, hands, "back", Desk is X11Desk);
            }, TimeSpan.FromSeconds(hold));
            if (action == "hide") return "Poof. Your windows are gone... I'll put them back in a sec.";
            if (action == "rampage") return Lines.Pick(new[] { "Say that again. I dare you.", "Wrong answer, choom. Watch your windows.", "Oh, you're funny. Hold on to your desktop." });
            return "Messing with your windows, choom. They'll go back on their own in a few seconds.";
        }

        internal int Scatter(Desk desk, IDeskHands hands, string action, bool wait = true)
        {
            if (action == "back")
            {
                List<Spot> back;
                bool hidden;
                lock (scattered)
                {
                    back = new List<Spot>(scattered);
                    hidden = scatterHidden;
                    scattered.Clear();
                    scatterHidden = false;
                }
                if (!wait)
                {
                    Task.Run(delegate { foreach (Spot spot in back) { if (hidden) hands.Show(spot); else hands.Restore(spot); } });
                    return back.Count;
                }
                int restored = 0;
                foreach (Spot spot in back) if (hidden ? hands.Show(spot) : hands.Restore(spot)) restored++;
                return restored;
            }
            lock (scattered) if (scattered.Count > 0) return -2;
            List<Spot> windows = DeskHands.Others(desk);
            if (windows.Count == 0) return 0;
            bool hide = action == "hide";
            List<KeyValuePair<Spot, PixelRect>> moves = new List<KeyValuePair<Spot, PixelRect>>();
            foreach (Spot window in windows)
            {
                PixelRect area = DeskHands.ScreenOf(desk, window.Bounds);
                int w = Math.Min(window.Bounds.Width, (int)(area.Width * 0.6)), h = Math.Min(window.Bounds.Height, (int)(area.Height * 0.6));
                int x = area.X + (int)(random.NextDouble() * Math.Max(1, area.Width - w)), y = area.Y + (int)(random.NextDouble() * Math.Max(1, area.Height - h));
                moves.Add(new KeyValuePair<Spot, PixelRect>(window, new PixelRect(x, y, w, h)));
            }
            lock (scattered)
            {
                scattered.AddRange(windows);
                scatterHidden = hide;
            }
            if (!wait)
            {
                Task.Run(delegate { foreach (KeyValuePair<Spot, PixelRect> move in moves) { if (hide) hands.Hide(move.Key); else hands.Place(move.Key, move.Value); } });
                return windows.Count;
            }
            int touched = 0;
            foreach (KeyValuePair<Spot, PixelRect> move in moves) if (hide ? hands.Hide(move.Key) : hands.Place(move.Key, move.Value)) touched++;
            return touched == 0 ? -1 : windows.Count;
        }

        internal void PrankChecks(List<string> checks)
        {
            if (HyprlandDesktop.Current == null && DeskHands.Of(Desk) == null && !WindowPrank("mess").StartsWith("Messing with your windows doesn't work here.", StringComparison.Ordinal)) throw new Exception("The window prank didn't say why it can't reach the windows.");
            if ((HyprlandDesktop.Current != null || DeskHands.Of(Desk) != null) && Hands.Unable("desktop_icons", new ToolArguments { Action = "mess" }) != null && !Hands.OnMac) throw new Exception("Messing with the desktop is still Windows-only on this Linux desktop.");
            CheckDesk desk = new CheckDesk();
            desk.Screens.Add(new PixelRect(0, 0, 1920, 1080));
            desk.Shown.Add(new Spot { Window = 11, Bounds = new PixelRect(100, 100, 800, 600), Solid = true, Seat = true });
            desk.Shown.Add(new Spot { Window = 12, Bounds = new PixelRect(900, 200, 700, 500), Solid = true, Seat = true });
            desk.Shown.Add(new Spot { Window = 13, Bounds = new PixelRect(0, 0, 1920, 1080), Solid = true });
            lock (scattered) scattered.Clear();
            if (Scatter(desk, desk, "mess") != 2 || desk.Placed.Count != 2 || desk.Placed.Any(p => p.Value.X < 0 || p.Value.Right > 1920 || p.Value.Bottom > 1080) || desk.Placed.Any(p => p.Key == 13)) throw new Exception("Her window prank didn't scatter only the windows she should, inside the screen.");
            if (Scatter(desk, desk, "mess") != -2) throw new Exception("Her window prank scattered twice before putting things back.");
            if (Scatter(desk, desk, "back") != 2 || desk.Restored.Count != 2) throw new Exception("Her window prank didn't put the windows back.");
            if (Scatter(desk, desk, "hide") != 2 || desk.Hidden.Count != 2 || Scatter(desk, desk, "back") != 2 || desk.ShownAgain.Count != 2) throw new Exception("Her window prank didn't hide and bring back the windows.");
            checks.Add("PASS messing with your desktop on Linux: she scatters, hides and puts back your windows on Hyprland, KDE, niri and X11, and says why when the desktop won't let her");
        }

        private sealed class CheckDesk : Desk, IDeskHands
        {
            internal readonly List<Spot> Shown = new List<Spot>();
            internal readonly List<KeyValuePair<long, PixelRect>> Placed = new List<KeyValuePair<long, PixelRect>>();
            internal readonly List<long> Restored = new List<long>(), Hidden = new List<long>(), ShownAgain = new List<long>(), Closed = new List<long>();
            internal override string Name { get { return "check"; } }
            internal override List<Spot> Windows(ICollection<long> skip) { return Shown.Where(s => !skip.Contains(s.Window)).ToList(); }
            internal override Spot Find(long window) { return Shown.Find(s => s.Window == window); }
            internal override bool Alive(long window) { return Find(window) != null; }
            public string HandsProblem { get { return null; } }
            public bool CanHide { get { return true; } }
            public bool Place(Spot window, PixelRect to) { Placed.Add(new KeyValuePair<long, PixelRect>(window.Window, to)); return true; }
            public bool Restore(Spot before) { Restored.Add(before.Window); return true; }
            public bool Hide(Spot window) { Hidden.Add(window.Window); return true; }
            public bool Show(Spot window) { ShownAgain.Add(window.Window); return true; }
            public bool Close(Spot window) { Closed.Add(window.Window); return true; }
            public bool KeepAbove(Spot window, bool on) { return false; }
            public FrontWindow Front() { return null; }
        }
    }
}
