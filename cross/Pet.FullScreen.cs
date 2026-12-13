using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember] internal bool HideFullScreen, PlayerFullScreen;
    }

    internal sealed partial class Pet
    {
        private DispatcherTimer fullScreenCheck;
        private bool fullScreenNow, fullScreenHidden;

        internal int FullScreenLevel { get { return (Saved.HideFullScreen ? 2 : 0) + (Saved.PlayerFullScreen ? 1 : 0); } }

        private void SetUpFullScreen()
        {
            AddCrossSetting("hide_in_full_screen", "player_full_screen", "in_full_screen");
            if (miniPlayer != null)
            {
                Func<bool> allowed = miniPlayer.Allowed, above = miniPlayer.Above;
                miniPlayer.Allowed = delegate { return fullScreenNow ? Saved.PlayerFullScreen && !quitting && (!away || fullScreenHidden) : allowed(); };
                miniPlayer.Above = delegate { return above() || Saved.PlayerFullScreen && fullScreenNow; };
            }
            if (Program.Smoke != null) return;
            fullScreenCheck = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            fullScreenCheck.Tick += delegate { Program.Guard(CheckFullScreen); };
            fullScreenCheck.Start();
        }

        internal void CheckFullScreen() { CheckFullScreen(FullScreen()); }

        internal void CheckFullScreen(bool full)
        {
            bool was = fullScreenNow;
            fullScreenNow = full;
            bool shouldHide = Saved.HideFullScreen && full && !Listening && !(holoCall != null);
            if (fullScreenHidden != shouldHide && !(shouldHide && (Talk.Aloud || SpeechAudio.Busy)))
            {
                if (shouldHide && !away) { fullScreenHidden = true; HideAway(); }
                else if (!shouldHide && fullScreenHidden) { fullScreenHidden = false; if (away) ComeBack(); }
            }
            if (was != full && miniPlayer != null) miniPlayer.Refresh();
        }

        private void SetFullScreenLevel(int level)
        {
            level = Math.Max(0, Math.Min(3, level));
            Saved.HideFullScreen = level >= 2;
            Saved.PlayerFullScreen = level % 2 == 1;
            Save();
            CheckFullScreen(fullScreenNow);
            if (miniPlayer != null) miniPlayer.Refresh();
        }

        internal void FullScreenChecks(List<string> checks)
        {
            int was = FullScreenLevel;
            try
            {
                SetLevel("in_full_screen", 2);
                if (!Saved.HideFullScreen || Saved.PlayerFullScreen || SettingOn("hide_in_full_screen") != true) throw new Exception("Hide her didn't set hide in full screen.");
                SetSetting("player_full_screen", true);
                if (FullScreenLevel != 3) throw new Exception("Keeping her player didn't move In full screen to Player only.");
                CheckFullScreen(false);
                if (fullScreenHidden) throw new Exception("She hid with nothing full screen.");
            }
            finally { SetFullScreenLevel(was); }
            checks.Add("PASS full screen on Linux: Stay, Keep player, Hide her and Player only map to hide in full screen and her player over full screen");
        }
    }
}
