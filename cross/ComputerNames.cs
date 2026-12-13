using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    internal static partial class Computer
    {
        private static readonly Regex GameTitles = new Regex(@"\b(roblox|minecraft|fortnite|valorant|terraria|stardew valley|among us|geometry dash|rocket league|apex legends|overwatch|league of legends|genshin impact|counter-strike|osu!)(?!\w)", RegexOptions.IgnoreCase);

        internal static bool KnownGame(string title) { return GameTitles.IsMatch(title ?? ""); }

        internal static bool ScreenNames(string text, string title)
        {
            foreach (Match named in GameTitles.Matches(text ?? ""))
                if (!Regex.IsMatch(title ?? "", @"(?<!\w)" + Regex.Escape(named.Value) + @"(?!\w)", RegexOptions.IgnoreCase)) return false;
            return true;
        }

        internal static List<string> LinesFor(IEnumerable<string> lines, string title)
        {
            List<string> kept = new List<string>();
            foreach (string line in lines) if (ScreenNames(line, title)) kept.Add(line);
            return kept;
        }
    }
}
