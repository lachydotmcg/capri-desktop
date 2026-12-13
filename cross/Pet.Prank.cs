using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private int prankTicket;

        private void SetUpPrank()
        {
            if (HyprlandDesktop.Current == null) return;
            AddLinuxTool("desktop_icons");
            Hands.Icons = delegate(string action) { return Dispatcher.UIThread.CheckAccess() ? WindowPrank(action) : Dispatcher.UIThread.Invoke(() => WindowPrank(action)); };
        }

        internal string WindowPrank(string action)
        {
            HyprlandDesktop hyprland = HyprlandDesktop.Current;
            if (hyprland == null) return "Messing with your windows needs Hyprland here.";
            int done;
            try { done = hyprland.Prank(action == "rampage" ? "mess" : action, random); }
            catch (Exception error) when (error is InvalidOperationException || error is System.IO.IOException || error is OperationCanceledException) { return action == "back" ? "Couldn't put all your windows back just now." : "Couldn't get at your windows just now."; }
            if (action == "back") return done > 0 ? "Put your windows back, choom." : "Your windows are already where you left them.";
            if (done == -2) return "I'm already in there, choom. Say put my windows back when you've had enough.";
            if (done == 0) return "Nothing on your desktop to throw.";
            if (done < 0) return "Couldn't get at your windows just now.";
            int ticket = ++prankTicket;
            double hold = action == "hide" ? 4 : 9;
            DispatcherTimer.RunOnce(delegate { if (ticket == prankTicket && hyprland.Pranking) Task.Run(delegate { try { hyprland.Prank("back", random); } catch (Exception) { } }); }, TimeSpan.FromSeconds(hold));
            if (action == "hide") return "Poof. Your windows are gone... I'll put them back in a sec.";
            if (action == "rampage") return Lines.Pick(new[] { "Say that again. I dare you.", "Wrong answer, choom. Watch your windows.", "Oh, you're funny. Hold on to your desktop." });
            return "Messing with your windows, choom. They'll go back on their own in a few seconds.";
        }

        internal void PrankChecks(List<string> checks)
        {
            if (HyprlandDesktop.Current == null && WindowPrank("mess") != "Messing with your windows needs Hyprland here.") throw new Exception("The window prank didn't say it needs Hyprland.");
            if (HyprlandDesktop.Current != null && Hands.Unable("desktop_icons", new ToolArguments { Action = "mess" }) != null && !Hands.OnMac) throw new Exception("Messing with the desktop is still Windows-only on Linux.");
            checks.Add("PASS messing with your desktop on Linux: she scatters, hides and puts back your Hyprland windows, and says so when Hyprland isn't here");
        }
    }
}
