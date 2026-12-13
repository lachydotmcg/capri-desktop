using System;
using System.Collections.Generic;

namespace CapriDesktop
{

    internal sealed partial class Pet
    {

        private bool? MoreSettingOn(string name)
        {
            switch (name)
            {
                case "hide_in_full_screen": return Saved.HideFullScreen;
                case "player_full_screen": return Saved.PlayerFullScreen;
                default: return null;
            }
        }

        private string SetMoreSetting(string name, bool on)
        {
            switch (name)
            {
                case "hide_in_full_screen": SetFullScreenLevel((on ? 2 : 0) + (Saved.PlayerFullScreen ? 1 : 0)); break;
                case "player_full_screen": SetFullScreenLevel((Saved.HideFullScreen ? 2 : 0) + (on ? 1 : 0)); break;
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
            }
            return null;
        }
    }
}
