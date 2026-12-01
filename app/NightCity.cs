using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // Night City mode: while Cyberpunk 2077 runs, what she already says about it gets a ride-along note added to the ask. It never
    // adds a look, a brain call or a timer of its own, and it rides on her game comments: with Comments Off, her comments and
    // reactions don't run, so neither does this. Chat and voice chat get it whenever the game's running. Shared with Mac and Linux.
    internal static class NightCity
    {
        internal const string Rider = "Night City mode: they're playing Cyberpunk 2077, and you're riding along in their head, a construct slotted in behind their eyes. Night City is your home turf, so talk like you're in there with them, not watching from a desktop.\n" +
            "Banter about what they're doing: the gig, the fixer who sent them, the gang or corpo in the way, the chrome they're running, the car they just took, the district they're in. Have opinions: you can't stand corpos, Arasaka most of all, you love a loud mess, and you get smug when they pull something off clean.\n" +
            "Only the screen, the game's own words and what they told you count as facts about their run. Never guess which job, character or ending they're on.\n" +
            "No spoilers: story is only what you've seen on their screen or they've told you, and never anything past Act 1, Phantom Liberty or any ending, unless they bring it up first. Then go no further than they did.\n" +
            "You can't touch their game. You never hack, quickhack, scan, drive, shoot, call anyone or change anything in it, and never say you did. Nobody in Night City can hear you. If they want you to actually play, that's a job for your hands, not banter.\n" +
            "Your lines still hold in here: Night City's sex, drugs and gore stay off your lips, so if the screen shows any of it, leave that part alone. Slang can come a little more often here, still at most one word a line.";

        internal const string Quick = "They're in Cyberpunk 2077 and you're riding along in their head: blurt it like you're in there with them, in Night City's own words, like flatlined, chrome, gig, NCPD or corpo. Nothing past Act 1 of the story unless they brought it up, and never say you did anything in their game, not even a hack.";

        // A glance only has its picture to go by, so it's told what to do if the picture is the game, never that it is.
        internal const string Glance = "(If this picture is from Cyberpunk 2077, they're playing it and you're riding along in their head: say it like you're in Night City with them. Nothing past Act 1 of the story, and never say you did anything in their game, not even a hack.)";

        internal const string Closed = "They closed Cyberpunk 2077, so Night City mode's over: talk like normal again, and don't bring it up.";

        // Set by the poll that already looks for the game every 15 seconds.
        private static volatile bool running;
        internal static bool Running { get { return running; } set { running = value; } }

        private static readonly Regex Exe = new Regex(@"^Cyberpunk2077(\.e(xe?)?)?$", RegexOptions.IgnoreCase);
        private static readonly Regex Title = new Regex(@"^\s*Cyberpunk 2077\b", RegexOptions.IgnoreCase);
        // Browsers, players, readers and the game's own launcher can carry its name in a title without being it.
        private static readonly Regex NotGame = new Regex(@"^(chrome|firefox|msedge|edge|brave|opera|vivaldi|arc|safari|chromium|librewolf|zen|spotify|vlc|mpv|wmplayer|applemusic|music|itunes|netflix|plex|twitch|discord|obs64|obs|acrobat|acrord32|sumatrapdf|okular|evince|redprelauncher|redengineerrorreporter|steam|steamwebhelper|galaxyclient|epicgameslauncher|xboxpcapp|explorer|finder)$", RegexOptions.IgnoreCase);
        private static readonly Regex NotGameTitle = new Regex(@"\b(youtube|twitch|google chrome|mozilla firefox|microsoft\s*edge|brave|opera|spotify|vlc|netflix|reddit|wiki|fandom|on steam|gog galaxy|epic games|discord|review|trailer|ost|soundtrack|launcher)\b", RegexOptions.IgnoreCase);

        // The program's bare name, from a name, an .exe or a full path.
        private static string Bare(string program)
        {
            string name = (program ?? "").Trim();
            int cut = Math.Max(name.LastIndexOf('\\'), name.LastIndexOf('/'));
            if (cut >= 0) name = name.Substring(cut + 1);
            return name;
        }

        // The game itself, by its program (Cyberpunk2077 on every store, Phantom Liberty included) or by its window's title when
        // the program isn't known. A YouTube video, a soundtrack or its launcher isn't the game.
        internal static bool Is(string title, string program)
        {
            string name = Bare(program);
            if (Exe.IsMatch(name)) return true;
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
            if (NotGame.IsMatch(name)) return false;
            string shown = title ?? "";
            return Title.IsMatch(shown) && !NotGameTitle.IsMatch(shown);
        }

        // What her game comments and live reactions add after her character and rules, for the game in front by its title, or by
        // its program when its window has no title.
        internal static string For(string game) { return Is(game, game) ? "\n" + Rider : ""; }
        internal static string QuickFor(string game) { return Is(game, game) ? "\n" + Quick : ""; }

        // Chat's per-turn note, so her steady system prompt stays the same whether the game's running or not.
        internal static string Turn() { return Running ? "\n" + Rider : ""; }

        internal static string GlanceFor(bool playing) { return playing ? "\n" + Glance : ""; }

        // What voice chat's agent should be told now it has or hasn't been told about the game, or null when nothing changed.
        internal static string AgentNote(bool told, bool playing)
        {
            if (told == playing) return null;
            return playing ? Rider : Closed;
        }

        private static void Expect(bool good, string problem) { if (!good) throw new Exception(problem); }

        // Words in her notes that start with a capital away from the start of a sentence must be one of these, so no character,
        // gang leader or late place ever slips into them.
        private static readonly HashSet<string> Named = new HashSet<string>(StringComparer.Ordinal) { "Night", "City", "City's", "Cyberpunk", "Arasaka", "Act", "Phantom", "Liberty", "NCPD" };

        private static string Stranger(string text)
        {
            foreach (Match word in Regex.Matches(text, @"[A-Z][A-Za-z']*"))
            {
                if (word.Index > 0 && char.IsLetterOrDigit(text[word.Index - 1])) continue;
                int back = word.Index - 1;
                while (back >= 0 && (text[back] == ' ' || text[back] == '(')) back--;
                if (back < 0 || ".:!?\n".IndexOf(text[back]) >= 0) continue;
                if (!Named.Contains(word.Value)) return word.Value;
            }
            return null;
        }

        internal static List<string> Checks()
        {
            List<string> passed = new List<string>();
            bool runningWas = Running;
            try
            {
                Expect(Is(null, "Cyberpunk2077") && Is(null, "cyberpunk2077.exe") && Is("", "Cyberpunk2077.e") && Is("Cyberpunk 2077 (C) 2020 by CD Projekt RED", null) && Is("Cyberpunk 2077 (C) 2020 by CD Projekt RED", "Cyberpunk2077")
                    && Is(null, @"C:\Program Files (x86)\Steam\steamapps\common\Cyberpunk 2077\bin\x64\Cyberpunk2077.exe") && Is(null, @"D:\GOG Games\Cyberpunk 2077\bin\x64\Cyberpunk2077.exe")
                    && Is(null, @"C:\Program Files\Epic Games\Cyberpunk2077\bin\x64\Cyberpunk2077.exe") && Is(null, "/home/v/.steam/steam/steamapps/common/Cyberpunk 2077/bin/x64/Cyberpunk2077.exe"),
                    "Cyberpunk 2077 wasn't known by its program, its title or its Steam, GOG or Epic path.");
                Expect(!Is("Cyberpunk 2077", "REDprelauncher") && !Is("Cyberpunk 2077", "REDprelauncher.exe") && !Is("Cyberpunk 2077 review - YouTube - Google Chrome", "chrome") && !Is("Cyberpunk 2077 review - YouTube", null)
                    && !Is("Cyberpunk 2077 OST", "Spotify") && !Is("Cyberpunk 2077 OST", null) && !Is("Cyberpunk RED core rules.pdf - Adobe Acrobat", "Acrobat") && !Is("Minecraft 1.21", "javaw") && !Is(null, null) && !Is("", "")
                    && !Is("Cyberpunk 2077 on Steam", "steamwebhelper") && !Is("My Cyberpunk 2077 notes.txt - Notepad", "notepad"),
                    "The launcher, a browser tab, a soundtrack, the tabletop game or another game was taken for Cyberpunk 2077.");
                passed.Add("PASS Night City mode: Cyberpunk 2077 is known by its program, its title and its Steam, GOG and Epic paths, and its launcher, a review tab, its soundtrack, the tabletop game and Minecraft aren't");

                string game = "Cyberpunk 2077 (C) 2020 by CD Projekt RED";
                Expect(For(game) == "\n" + Rider && QuickFor(game) == "\n" + Quick && For("Hollow Abyss") == "" && QuickFor("Hollow Abyss") == "" && For("Cyberpunk2077") == "\n" + Rider && For("Spotify") == "" && For(null) == "" && QuickFor(null) == "",
                    "Her comment or reaction note didn't follow the game in front.");
                Running = false;
                string idle = Turn();
                Running = true;
                string playing = Turn();
                Expect(idle == "" && playing == "\n" + Rider && GlanceFor(true) == "\n" + Glance && GlanceFor(false) == "", "Her chat or glance note didn't follow the game running.");
                Expect(AgentNote(false, false) == null && AgentNote(true, true) == null && AgentNote(false, true) == Rider && AgentNote(true, false) == Closed, "Voice chat's agent wasn't told once when the game started and once when it closed.");
                passed.Add("PASS Night City mode: her comments, reactions, chat turn, glance and voice chat get their note only while Cyberpunk 2077 is in front or running, and her agent hears once on start and once on close");

                foreach (string note in new[] { Rider, Quick, Glance })
                {
                    Expect(note.IndexOf("Act 1", StringComparison.Ordinal) >= 0 && note.IndexOf("never say you did", StringComparison.Ordinal) >= 0 && note.IndexOf("hack", StringComparison.Ordinal) >= 0, "A Night City note lost its story limit or its rule about her doing things in their game: " + note);
                    string stranger = Stranger(note);
                    Expect(stranger == null, "A Night City note names something it shouldn't: " + stranger);
                }
                Expect(Stranger("They met Someone in the city.") == "Someone" && Stranger("Night City mode: they're here. Act 1 only.") == null, "The name check in her notes can't tell a name from a sentence start.");
                Expect(Brain.DefaultPersonality.IndexOf("Night City mode", StringComparison.Ordinal) < 0 && Brain.Stamp(Brain.DefaultPersonality) == Brain.DefaultStamp && Brain.Safety.IndexOf("Night City mode", StringComparison.Ordinal) < 0,
                    "Night City mode changed her default personality or her safety lines.");
                foreach (string asked in new[] { "what's night city mode?", "how does cyberpunk mode work", "what is night city mode in capri" })
                {
                    string facts = SelfKnow.Matching(asked);
                    Expect(facts != null && facts.IndexOf("Night City mode has no switch", StringComparison.Ordinal) >= 0, "Asking about Night City mode didn't get its help: " + asked + " / " + facts);
                }
                Expect(SelfKnow.Matching("what's the best gang in night city?") == null, "A question about the game itself got Night City mode's help.");
                passed.Add("PASS Night City mode: asking what it is gets its help, and a question about the game itself doesn't");
                passed.Add("PASS Night City mode: its notes keep to Act 1, say she never hacks or does anything in their game, name no characters or places past the city, Arasaka and Phantom Liberty, and leave her default personality and safety lines as they were");
            }
            finally { Running = runningWas; }
            return passed;
        }
    }
}
