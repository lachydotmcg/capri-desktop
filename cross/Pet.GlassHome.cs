using System;
using Avalonia.Controls;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        internal const string PrivacyPage = "https://capriai.app/privacy/";
        internal const string SupportPage = "https://ko-fi.com/lachysdev";
        internal const string ModRulesPage = "https://capriai.app/privacy/#mods";
        private bool glassSheetsReady;

        internal string GlassHomeBrain { get { return MainframeBrainKindLabel.ToUpperInvariant(); } }

        internal string GlassHomeVoice
        {
            get
            {
                switch (MainframeVoiceMode)
                {
                    case 0: return "OFF";
                    case 1: return "HER OWN · LOCAL";
                    case 2: return "CUSTOM · LOCAL";
                    default: return "CLOUD";
                }
            }
        }

        internal string GlassHomeHearing
        {
            get
            {
                string ears = Saved.Ears;
                string shown = string.IsNullOrEmpty(ears) ? "AUTO" : ears.ToUpperInvariant();
                return NameListeningEnabled ? shown + " · HEY CAPRI" : shown;
            }
        }

        internal string GlassHomeSecurity { get { return Security.PresetName.ToUpperInvariant(); } }

        internal bool GlassRiding { get { return riding; } }

        internal bool GlassHologram { get { return Saved.Hologram; } }

        internal bool GlassInCall { get { return Listening; } }

        internal HoloCallView GlassCallView()
        {
            if (!Listening && !Talk.Thinks && !Talk.Aloud) return null;
            return new HoloCallView
            {
                Listening = Listening,
                Thinking = !Listening && Talk.Thinks,
                Speaking = !Listening && !Talk.Thinks && (Talk.Aloud || Talk.Reply != null && !Talk.Done),
                Elapsed = TimeSpan.Zero
            };
        }

        internal void GlassToggleCall()
        {
            if (quitting) return;
            if (away) ComeBack();
            VoiceTurn();
        }

        internal void GlassToggleRide()
        {
            if (Saved.Hologram) return;
            string said = AskedMove(riding ? "hop_off" : "ride_cursor", null);
            if (!string.IsNullOrEmpty(said) && !riding) Talk.Answer("(move)", said);
        }

        internal void GlassToggleHologram()
        {
            Talk.Answer("(hologram)", Hologram(Saved.Hologram ? "off" : "on"));
        }

        internal void GlassToggleHidden() { MainframeToggleHidden(); }

        internal void GlassOpenFolder() { if (Program.Smoke == null) Browse(folder); }

        internal void GlassBrowse(string which)
        {
            if (Program.Smoke != null) return;
            switch (which)
            {
                case "report": Browse(IssuesPage); break;
                case "privacy": Browse(PrivacyPage); break;
                case "join": Browse(DiscordPage); break;
                case "help": Browse(HelpPage); break;
                case "support": Browse(SupportPage); break;
                case "modrules": Browse(ModRulesPage); break;
            }
        }

        internal void GlassSheetsReady()
        {
            if (glassSheetsReady || Program.Smoke != null) return;
            glassSheetsReady = true;
            RefreshBrains();
            if (voices == null) ListVoices();
        }

        internal ContextMenu GlassMoveMenu()
        {
            ContextMenu menu = GlassMenu();
            menu.Items.Add(GlassItem(seat != null && seat.Free ? "Stand up" : "Sit here", delegate { if (seat != null && seat.Free) StandUp(); else SitHere(); }));
            menu.Items.Add(GlassItem(hanging ? "Let go" : "Hang here", delegate { if (hanging) LetGo(); else HangHere(); }));
            menu.Items.Add(GlassItem(NapChoice, delegate { Nap(!napAsked && !Asleep); }));
            menu.Items.Add(GlassItem("Go to the next screen", delegate { MoveSelf("other_screen", null); }));
            menu.Items.Add(GlassItem(dancing ? "Stop dancing" : "Dance", delegate { Animate(dancing ? "stop_dancing" : "dance"); }));
            menu.Items.Add(GlassItem(Saved.Wander == 0 ? "Wander" : "Stay put", delegate { SetWander(Saved.Wander == 0 ? 2 : 0); }));
            return menu;
        }

        internal ContextMenu GlassSizeMenu()
        {
            ContextMenu menu = GlassMenu();
            foreach (string name in MenuSizeNames)
            {
                double size = Sizes[Array.IndexOf(SizeNames, name)];
                MenuItem pick = GlassItem(name, delegate { Resize(size); });
                pick.ToggleType = MenuItemToggleType.Radio;
                pick.IsChecked = Math.Abs(BodySize - size) < .5;
                menu.Items.Add(pick);
            }
            return menu;
        }

        internal ContextMenu GlassGamesMenu()
        {
            ContextMenu menu = GlassMenu();
            string[] names = { "chess", "connect_four", "tic_tac_toe", "rock_paper_scissors" };
            string[] titles = { "Chess", "Connect four", "Tic-tac-toe", "Rock, paper, scissors" };
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                menu.Items.Add(GlassItem(titles[i], delegate { Talk.Answer("(mini game)", MiniTool(new ToolArguments { Name = name, Action = "open" })); }));
            }
            if (HideSeekDesk)
            {
                menu.Items.Add(GlassItem("Hide-and-seek", delegate { string line = StartHideAndSeek(); if (line != null) Talk.Answer("(hide-and-seek)", line); }));
                MenuItem nudge = GlassItem("Hide-and-seek: Nudge", delegate { SetHideAndSeekNudge(!Saved.HideAndSeekNudge); });
                nudge.ToggleType = MenuItemToggleType.CheckBox;
                nudge.IsChecked = Saved.HideAndSeekNudge;
                menu.Items.Add(nudge);
            }
            return menu;
        }

        private static ContextMenu GlassMenu()
        {
            ContextMenu menu = new ContextMenu { Background = MainframeTheme.Ground, Foreground = MainframeTheme.White, BorderBrush = MainframeTheme.Brim, BorderThickness = new Avalonia.Thickness(1), FontFamily = MainframeTheme.Text, FontSize = MainframeTheme.Size };
            MainframeTheme.ConfigureMenu(menu);
            return menu;
        }

        private static MenuItem GlassItem(string header, Action click)
        {
            MenuItem item = new MenuItem { Header = header };
            item.Click += Guarded(click);
            return item;
        }
    }
}
