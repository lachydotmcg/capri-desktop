using System;
using System.Collections.Generic;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        private GlassSection GlassFind(List<GlassSection> made, string id, string name)
        {
            GlassSection found = made.Find(delegate(GlassSection one) { return one.Id == id; });
            if (found != null) return found;
            found = GlassGroup(name, false);
            made.Add(found);
            return found;
        }

        private void GlassToggle(GlassSection section, string id, string label, string hint, Func<bool> on, Func<bool> enabled, Action<bool> set)
        {
            GlassRow row = new GlassRow { Id = GlassId(id), Label = label, Kind = "pick", Hint = hint };
            GlassSwitchLogic(row, on, enabled, delegate { set(!on()); });
            section.Rows.Add(row);
        }

        private void GlassSteps(GlassSection section, string setting, string label, string hint)
        {
            string[] names = Hands.StepsOf(setting);
            if (names == null) return;
            GlassChoice(section, setting, label, hint, names, delegate { return Hands.LevelOf(setting); }, delegate(int at) { Hands.SetLevel(setting, at); });
        }

        private void GlassLinuxExtras(List<GlassSection> made)
        {
            if (Hands.OnMac) return;
            GlassSection games = GlassFind(made, "games", "GAMES");
            GlassSteps(games, "game_comments", "Game comments", "Off stops her comments and live reactions, and keeps Gaming Mode off. Events only waits for something to happen; Chatty also looks around now and then.");
            GlassToggle(games, "live_reactions", "Live reactions", "Her quick lines over your game, in a feed at its side.", delegate { return pet.ReactionsOn; }, delegate { return true; }, pet.SetReactions);
            GlassToggle(games, "gaming_mode", "Gaming Mode", "She watches your game and reacts when something happens. Needs Game comments on.", delegate { return pet.GamingWanted; }, delegate { return pet.CommentPace != Commentary.Off; }, delegate(bool on) { pet.GamingMode(on ? "on" : "off"); });
            GlassToggle(games, "fast_hands", "Fast hands in games", "Games she plays run on Claude Haiku, faster and cheaper, with a Claude key.", delegate { return Hands.SettingOn("fast_hands") == true; }, delegate { return true; }, delegate(bool on) { Hands.SetSetting("fast_hands", on); });
            GlassSection clipping = GlassFind(made, "clips", "CLIPS");
            GlassToggle(clipping, "save_big_moments", "Save big moments", "When she reacts to a clutch, a big win or a funny death, she saves the clip for you.", delegate { return Hands.SettingOn("save_big_moments") == true; }, delegate { return pet.ClipsOn; }, pet.SetClipMoments);
            GlassSection habits = GlassFind(made, "habits", "HABITS");
            GlassToggle(habits, "sit_on_windows", "Sit on windows", "She sits on the tops of your windows. Off, she stays where you put her.", delegate { return pet.Sitting; }, delegate { return true; }, pet.SetSitting);
            GlassToggle(habits, "explore_away", "Explore while away", "While you're away, she scrolls the page in your browser with her own pointer. Your first touch stops her.", delegate { return pet.ExploreAway; }, delegate { return true; }, pet.SetExploreAway);
            GlassSteps(habits, "explore_after", "Explore after", "How long you're away before she explores.");
            GlassSteps(habits, "in_full_screen", "In full screen", "What she does over a full-screen game or video.");
            GlassSteps(habits, "perch_fps", "Perch frame rate", "How smoothly she moves while sitting still.");
            GlassSteps(habits, "power_saver", "Power saver", "She goes easy on your PC while a game is in front, or always.");
            GlassToggle(habits, "cursor", "Use her cursor", "Her own visible pointer while she works for you. Off, she works without showing it.", delegate { return pet.UsesCursor; }, delegate { return true; }, delegate(bool on) { Hands.SetSetting("cursor", on); });
            GlassSection face = GlassFind(made, "capri", "CAPRI");
            GlassSteps(face, "pat_stroke", "Pat stroke", "How long a stroke over her a head pat needs.");
            if (Hands.CrossSetting("chaos_when_upset"))
                GlassToggle(face, "chaos_when_upset", "Chaos when upset", "Insult her and her clones might come out to play. Say clear clones to stop them.", delegate { return pet.UpsetChaos; }, delegate { return true; }, pet.SetUpsetChaos);
            GlassToggle(face, "jealous_ais", "Jealous of other AIs", "She notices when you open another AI, like ChatGPT or Gemini.", delegate { return pet.JealousAIs; }, delegate { return true; }, pet.SetJealousAIs);
            foreach (OtherAi ai in OtherAis.Apps)
            {
                OtherAi app = ai;
                GlassToggle(face, "close_" + app.Id, "Close " + app.Name + " for me", "She asks first, then closes " + app.Name + " when it comes to the front.", delegate { return pet.JealousChosen(app.Id); }, delegate { return pet.JealousAIs; }, delegate(bool on) { if (pet.JealousChosen(app.Id) != on) pet.ChooseJealous(app.Id); });
            }
            GlassSection watch = GlassFind(made, "watch", "WATCH");
            GlassSteps(watch, "watch_memory", "Watch-along context", "How much of a watch-along she keeps in mind.");
        }

        internal static void LinuxRowChecks(Pet pet, List<string> checks)
        {
            if (Hands.OnMac) return;
            Mainframe frame = new Mainframe(pet);
            try
            {
                List<GlassSection> made = frame.GlassSections();
                foreach (string label in new[] { "Game comments", "Live reactions", "Gaming Mode", "Fast hands in games", "Save big moments", "Sit on windows", "Explore while away", "In full screen", "Perch frame rate", "Power saver", "Use her cursor", "Pat stroke", "Jealous of other AIs", "Close ChatGPT for me", "Watch-along context" })
                    if (!made.Exists(section => section.Rows.Exists(row => row.Label == label))) throw new Exception("Her Mainframe has no " + label + " row on Linux.");
            }
            finally { frame.Close(); }
            checks.Add("PASS her Linux Mainframe settings show every setting she gained: games, clips, habits, Capri and watch-along rows");
        }
    }
}
