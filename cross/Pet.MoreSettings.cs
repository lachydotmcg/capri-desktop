using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember] internal bool NoSitting, SlowHands, QuickHands;
    }

    internal sealed partial class Pet
    {
        internal bool Sitting { get { return !Saved.NoSitting; } }

        internal bool UsesCursor { get { return !Saved.QuickHands; } }

        private void WrapCursor()
        {
            Action<double, double> track = Chores.Track;
            Action tapped = Chores.Tapped;
            Action<bool> hidden = Chores.Hidden;
            Chores.Track = delegate(double x, double y) { if (UsesCursor) track(x, y); };
            Chores.Tapped = delegate { if (UsesCursor) tapped(); };
            Chores.Hidden = delegate(bool hide) { if (UsesCursor || hide) hidden(hide); };
        }

        internal void SetSitting(bool on)
        {
            Saved.NoSitting = !on;
            if (!on && (seat != null || falling)) StayPut();
            else if (on && seat == null && !dragging && !away) Fall();
            Save();
        }

        private bool? MoreSettingOn(string name)
        {
            switch (name)
            {
                case "hide_in_full_screen": return Saved.HideFullScreen;
                case "player_full_screen": return Saved.PlayerFullScreen;
                case "sit_on_windows": return !Saved.NoSitting;
                case "explore_away": return Saved.ExploreAway;
                case "jealous_of_other_ais": return Saved.JealousAIs;
                case "close_other_ais": return CloseAIs;
                case "game_comments": return CommentPace != Commentary.Off;
                case "live_reactions": return ReactionsOn;
                case "gaming_mode": return GamingWanted;
                case "save_big_moments": return Saved.ClipMoments;
                case "mic": return voiceChat ? !micMuted : (bool?)null;
                case "fast_hands": return !Saved.SlowHands;
                case "cursor": return !Saved.QuickHands;
                case "chaos_when_upset": return Saved.UpsetChaos;
                default: return null;
            }
        }

        private string SetMoreSetting(string name, bool on)
        {
            switch (name)
            {
                case "hide_in_full_screen": SetFullScreenLevel((on ? 2 : 0) + (Saved.PlayerFullScreen ? 1 : 0)); break;
                case "player_full_screen": SetFullScreenLevel((Saved.HideFullScreen ? 2 : 0) + (on ? 1 : 0)); break;
                case "sit_on_windows": SetSitting(on); break;
                case "explore_away": SetExploreAway(on); break;
                case "jealous_of_other_ais": SetJealousAIs(on); break;
                case "game_comments": SetCommentPace(on ? CommentPaceBack : Commentary.Off); break;
                case "live_reactions": SetReactions(on); break;
                case "gaming_mode": return GamingMode(on ? "on" : "off");
                case "save_big_moments": SetClipMoments(on); break;
                case "mic": SetMic(on); break;
                case "fast_hands": Saved.SlowHands = !on; Save(); break;
                case "cursor": Saved.QuickHands = !on; if (!on && herPointer != null) herPointer.Hide(); Save(); break;
                case "chaos_when_upset": SetUpsetChaos(on); break;
                case "close_other_ais":
                    if (!on) { ClearJealous(); break; }
                    return !Saved.JealousAIs ? "Turn on Jealous of other AIs first." : CloseAIs ? null : "Pick the apps she may close under Mainframe > Settings > CAPRI > Close other AIs for me.";
            }
            return null;
        }

        private int MoreLevelOf(string name)
        {
            switch (name)
            {
                case "in_full_screen": return FullScreenLevel;
                case "perch_fps": return Math.Max(0, Array.IndexOf(Hands.ValuesFor(name), PerchFps));
                case "power_saver": return PowerSaver;
                case "pat_stroke": return PatStroke;
                case "explore_after": return !Saved.ExploreAway ? 0 : Math.Max(0, Array.IndexOf(Hands.ValuesFor(name), ExploreAfter));
                case "game_comments": return CommentPace;
                case "watch_memory": return Math.Max(0, Array.IndexOf(Hands.ValuesFor(name), WatchMemoryLines));
                default: return -1;
            }
        }

        private string SetMoreLevel(string name, int step)
        {
            switch (name)
            {
                case "in_full_screen": SetFullScreenLevel(step); break;
                case "perch_fps": SetPerchFps(Hands.ValuesFor(name)[step]); break;
                case "power_saver": SetPowerSaver(step); break;
                case "pat_stroke": SetPatStroke(step); break;
                case "explore_after": SetExploreAfter(Hands.ValuesFor(name)[step]); break;
                case "game_comments": SetCommentPace(step); break;
                case "watch_memory": SetWatchMemory(Hands.ValuesFor(name)[step]); break;
            }
            return null;
        }

        internal void MoreSettingsChecks(List<string> checks)
        {
            bool sits = Sitting, fast = SettingOn("fast_hands") == true, cursor = UsesCursor;
            try
            {
                SetSetting("sit_on_windows", false);
                Fall();
                if (Sitting || seat != null || falling) throw new Exception("With Sit on windows off she still fell to a seat.");
                SetSetting("fast_hands", !fast);
                if ((SettingOn("fast_hands") == true) == fast || ComputerJobs.FastHands() == fast) throw new Exception("Fast hands didn't flip.");
                SetSetting("cursor", !cursor);
                if (UsesCursor == cursor) throw new Exception("Use her cursor didn't flip.");
            }
            finally { SetSitting(sits); Saved.SlowHands = !fast; Saved.QuickHands = !cursor; }
            checks.Add("PASS Sit on windows, Fast hands in games and Use her cursor on Linux");
        }
    }
}
