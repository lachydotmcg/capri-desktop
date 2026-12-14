using System;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        internal string QuickFolder { get { return folder; } }
        internal bool QuickLinked { get { return LinkedDiscord; } }
        internal bool QuickHidden { get { return Away; } }
        internal bool QuickHoloOpen { get { return GlassOnHolocall; } }

        private void SetUpQuick()
        {
            GlassSettings.QuickRows = delegate { return GlassQuick.Rows(this); };
            if (Program.Smoke == null) GlassQuick.Start(this);
        }

        internal ExplorePage QuickFront() { return FrontPage(); }

        internal bool QuickOwnFront() { return OwnWindowActive(); }

        internal string QuickPlay()
        {
            Hear("play the game for me", false);
            return null;
        }

        internal string QuickSkip()
        {
            Hands.Do("media", new ToolArguments { Action = "next" });
            return null;
        }

        internal string QuickJoin()
        {
            if (!LinkedDiscord || !DiscordBot.JoinOwner(delegate(string result, bool joined)
            {
                Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { if (!quitting && !joined) Talk.Answer("(Discord)", result); }); });
            })) return "DISCORD NOT LINKED";
            return null;
        }

        internal string QuickHolo()
        {
            if (GlassOnHolocall) EndHolocall();
            else StartHolocall(HoloCallSize.Compact);
            return null;
        }

        internal string QuickQuiet()
        {
            ToggleShush(false);
            return null;
        }

        internal string QuickHide()
        {
            MainframeToggleHidden();
            return null;
        }
    }
}
