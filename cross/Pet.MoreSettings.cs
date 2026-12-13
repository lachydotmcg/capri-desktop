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
                default: return -1;
            }
        }

        private string SetMoreLevel(string name, int step)
        {
            switch (name)
            {
                case "in_full_screen": SetFullScreenLevel(step); break;
            }
            return null;
        }
    }
}
