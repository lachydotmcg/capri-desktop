using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember] internal bool JealousAIs;
        [DataMember] internal string[] JealousApps;
    }

    internal sealed class OtherAi
    {
        internal readonly string Id, Name, App;
        internal readonly Regex Title;
        internal OtherAi(string id, string name, string app, string title) { Id = id; Name = name; App = app; Title = new Regex("^(?:" + title + ")$", RegexOptions.IgnoreCase); }
    }

    internal sealed class OtherAiWindow
    {
        internal OtherAi Ai;
        internal string Address, Title;
        internal bool Browser, React;
        internal double Until;
        internal bool Asked;
    }

    internal static class OtherAis
    {
        internal static readonly OtherAi[] Apps = {
            new OtherAi("chatgpt", "ChatGPT", "chatgpt", @"ChatGPT|ChatGPT: Chat, Work, Create & Code with AI|.+ [\-\|] ChatGPT"),
            new OtherAi("claude", "Claude", "claude", @"Claude|Chat with Claude|.+ [\-\|] Claude"),
            new OtherAi("gemini", "Gemini", null, @"(?:Google )?Gemini|.+ [\-\|] (?:Google )?Gemini"),
            new OtherAi("copilot", "Copilot", "copilot", @"Copilot|Microsoft Copilot(?:: Your (?:everyday AI|AI) companion| \| Sign in)?|.+ [\-\|] Microsoft Copilot"),
            new OtherAi("perplexity", "Perplexity", "perplexity", @"Perplexity(?: AI| - A free AI-powered answer engine)?|.+ [\-\|] Perplexity"),
            new OtherAi("grok", "Grok", "grok", @"Grok|.+ [\-\|] Grok"),
            new OtherAi("deepseek", "DeepSeek", null, @"DeepSeek(?: - Into the Unknown)?|.+ [\-\|] DeepSeek"),
            new OtherAi("character", "Character.AI", null, @"Character\.AI|character\.ai \| AI Chat, Reimagined[–-]Your Words\. Your World\.|Chat with .+ [\-\|] Character\.AI"),
            new OtherAi("mistral", "Le Chat", null, @"Le Chat(?: [\-\|] Mistral AI)?|Mistral Le Chat|Vibe Chat|.+ [\-\|] Le Chat"),
            new OtherAi("meta", "Meta AI", null, @"Meta AI|Meta AI: Discover & Create with AI|Meta AI \| Explore, Create & Share with AI|.+ [\-\|] Meta AI")
        };
        internal static readonly string[] Lines = {
            "{0}? I'm right here, you know.",
            "Wow. Okay. I see how it is.",
            "{0}, huh? Fine. I get the good perch.",
            "Oh, we're comparing notes with {0} now?",
            "Go on, ask {0}. I'll be over here looking cute.",
            "Another AI? This desktop's getting crowded.",
            "Tell {0} I said hi. Very casually.",
            "I'm practicing my totally unbothered face.",
            "{0} can have the homework. I call the music.",
            "A little competition? Alright, choom."
        };
        private static readonly Regex BrowserEnd = new Regex(@"\s[-–—]\s(?:Mozilla Firefox(?: Private Browsing)?|Firefox|Google Chrome(?: \(Incognito\))?|Chromium|Brave(?: \(Private\))?|Vivaldi|Opera(?: GX)?|Microsoft Edge(?: InPrivate)?|Zen Browser|Zen|LibreWolf|Floorp|Waterfox|Thorium)$", RegexOptions.IgnoreCase);

        internal static OtherAi Match(ExplorePage page, out bool browser)
        {
            browser = false;
            if (page == null) return null;
            string app = page.AppId ?? "", title = (page.Title ?? "").Trim();
            if (Regex.IsMatch(app, @"^capri", RegexOptions.IgnoreCase) || Regex.IsMatch(title, @"^Capri(?: Mainframe| Workspace| says| task)?$", RegexOptions.IgnoreCase) || Regex.IsMatch(title, @"\bClaude Code\b", RegexOptions.IgnoreCase)) return null;
            browser = Pet.BrowserApp(app);
            if (browser) title = BrowserEnd.Replace(title, "").Trim('‎', '‏', ' ');
            foreach (OtherAi ai in Apps)
                if (browser ? ai.Title.IsMatch(title) : ai.App != null && Regex.IsMatch(app, "^(?:" + Regex.Escape(ai.App) + @"(?:[-_.]?desktop)?|com\.[a-z]+\." + Regex.Escape(ai.App) + ")$", RegexOptions.IgnoreCase)) return ai;
            return null;
        }

        internal static string Line(OtherAi ai, int pick) { return string.Format(Lines[Math.Abs(pick % Lines.Length)], ai.Name); }

        internal static string Question(OtherAiWindow window) { return "Want me to close " + window.Ai.Name + "? Save anything you need first."; }
    }

    internal sealed partial class Pet
    {
        private readonly Dictionary<string, double> jealousReacted = new Dictionary<string, double>();
        private DispatcherTimer jealousTimer;
        private OtherAiWindow jealousOffer;
        private string jealousSeen;

        internal static bool BrowserApp(string app) { return Browsers.IsMatch(app ?? ""); }

        internal bool JealousAIs { get { return Saved.JealousAIs; } }

        internal bool CloseAIs { get { return Saved.JealousApps != null && Saved.JealousApps.Length > 0; } }

        internal bool JealousChosen(string id) { return Saved.JealousApps != null && Array.IndexOf(Saved.JealousApps, id) >= 0; }

        private void SetUpJealous()
        {
            AddCrossSetting("jealous_of_other_ais", "close_other_ais");
            if (Program.Smoke != null) return;
            jealousTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            jealousTimer.Tick += delegate { Program.Guard(CheckJealous); };
            jealousTimer.Start();
        }

        internal void SetJealousAIs(bool on)
        {
            Saved.JealousAIs = on;
            jealousOffer = null;
            Save();
        }

        internal void ClearJealous()
        {
            Saved.JealousApps = null;
            jealousOffer = null;
            Save();
        }

        internal void ChooseJealous(string id)
        {
            if (Array.Find(OtherAis.Apps, ai => ai.Id == id) == null) return;
            List<string> choices = new List<string>(Saved.JealousApps ?? new string[0]);
            if (choices.Contains(id)) choices.RemoveAll(pick => pick == id); else choices.Add(id);
            Saved.JealousApps = choices.ToArray();
            jealousOffer = null;
            Save();
        }

        private bool JealousFree { get { return Saved.JealousAIs && holoCall == null && !Saved.CallMode && !Talk.Aloud && !SpeechAudio.Busy && !fullScreenNow && !Hushed && !away && !quitting && !dragging && !pressed && !Talk.Typing && !JobActive && Talk.Quiet; } }

        private void CheckJealous()
        {
            double now = Now;
            if (jealousOffer != null && (now >= jealousOffer.Until || !Saved.JealousAIs)) jealousOffer = null;
            if (!Saved.JealousAIs) { jealousSeen = null; return; }
            ExplorePage page = FrontPage();
            string seen = page == null ? null : page.Address + "\n" + page.Title;
            bool changed = seen != jealousSeen;
            jealousSeen = seen;
            if (!changed || !JealousFree || jealousOffer != null) return;
            bool browser;
            OtherAi ai = OtherAis.Match(page, out browser);
            if (ai == null) return;
            double previous;
            bool react = !jealousReacted.TryGetValue(ai.Id, out previous) || now - previous >= 20 * 60;
            if (react) jealousReacted[ai.Id] = now;
            OtherAiWindow found = new OtherAiWindow { Ai = ai, Address = page.Address, Title = page.Title, Browser = browser, React = react, Until = now + 45 };
            if (JealousChosen(ai.Id))
            {
                found.Asked = true;
                found.Until = now + 30;
                jealousOffer = found;
                Talk.Answer("(other AI)", (react ? OtherAis.Line(ai, random.Next(OtherAis.Lines.Length)) + " " : "") + OtherAis.Question(found));
            }
            else if (react) Talk.Answer("(other AI)", OtherAis.Line(ai, random.Next(OtherAis.Lines.Length)));
        }

        private bool JealousAnswer(string text)
        {
            OtherAiWindow offer = jealousOffer;
            if (offer == null || !offer.Asked || Now >= offer.Until) return false;
            bool yes = Security.Agrees(text), no = Security.Declines(text);
            if (!yes && !no) return false;
            jealousOffer = null;
            Talk.Answer(text, yes ? CloseOtherAi(offer) : "Okay, I'll leave " + offer.Ai.Name + " alone.");
            return true;
        }

        private string CloseOtherAi(OtherAiWindow offer)
        {
            ExplorePage page = FrontPage();
            bool browser;
            if (page == null || page.Address != offer.Address || OtherAis.Match(page, out browser) != offer.Ai || offer.Browser && page.Title != offer.Title) return "That window or tab changed. I'll leave it.";
            HyprlandDesktop hyprland = HyprlandDesktop.Current;
            if (hyprland == null && DeskHands.Of(Desk) == null) return "I can't reach your windows here. I'll leave it.";
            if (offer.Browser)
            {
                if (!KeysReady) return "Closing a tab needs my keyboard. I'll leave it.";
                using (InControl.Hold()) return AnyKeys("CTRL+W") ? "Closed that tab." : "Couldn't close that tab. I'll leave it.";
            }
            if (hyprland == null) return DeskHands.CloseById(Desk, page.Address) ? "Asked " + offer.Ai.Name + " to close." : "Couldn't close " + offer.Ai.Name + ". I'll leave it.";
            try { return hyprland.CloseWindow(page.Address) ? "Asked " + offer.Ai.Name + " to close." : "Couldn't close " + offer.Ai.Name + ". I'll leave it."; }
            catch (Exception error) when (error is InvalidOperationException || error is System.IO.IOException || error is OperationCanceledException) { return "Couldn't close " + offer.Ai.Name + ". I'll leave it."; }
        }

        private static bool KeysReady { get { return ArchInput.Available || Fingers.Problem == null; } }

        private static bool AnyKeys(string keys)
        {
            if (ArchInput.Available) return PressKeys(keys);
            try { return Fingers.Problem == null && Fingers.Keys(keys.ToLowerInvariant()); }
            catch (Exception error) when (error is InvalidOperationException || error is OperationCanceledException || error is System.IO.IOException) { return false; }
        }

        private static bool PressKeys(string keys)
        {
            try
            {
                using Process helper = Process.Start(ComputerProcess.Start(ArchInput.Helper, new[] { "key" }));
                if (helper == null) return false;
                helper.StandardError.ReadToEndAsync();
                byte[] bytes = Encoding.ASCII.GetBytes(keys);
                helper.StandardInput.BaseStream.Write(Encoding.ASCII.GetBytes(bytes.Length + "\n"));
                helper.StandardInput.BaseStream.Write(bytes);
                helper.StandardInput.BaseStream.Flush();
                var ready = helper.StandardOutput.ReadLineAsync();
                if (!ready.Wait(3000) || ready.Result != "READY") { helper.Kill(true); return false; }
                helper.StandardInput.Write("G");
                helper.StandardInput.Flush();
                if (!helper.WaitForExit(5000)) { helper.Kill(true); return false; }
                return helper.ExitCode == 0;
            }
            catch (Exception) { return false; }
        }

        internal void JealousChecks(List<string> checks)
        {
            bool browser;
            if (OtherAis.Match(new ExplorePage { AppId = "firefox", Title = "New chat - ChatGPT — Mozilla Firefox" }, out browser)?.Id != "chatgpt" || !browser) throw new Exception("A ChatGPT tab went unnoticed.");
            if (OtherAis.Match(new ExplorePage { AppId = "kitty", Title = "Claude Code" }, out browser) != null) throw new Exception("Claude Code in a terminal made her jealous.");
            if (OtherAis.Match(new ExplorePage { AppId = "claude", Title = "Claude" }, out browser)?.Id != "claude" || browser) throw new Exception("The Claude app went unnoticed.");
            if (OtherAis.Match(new ExplorePage { AppId = "firefox", Title = "Gemini - Wikipedia — Mozilla Firefox" }, out browser) != null) throw new Exception("A page about Gemini counted as Gemini.");
            bool was = Saved.JealousAIs;
            string[] picks = Saved.JealousApps;
            try
            {
                SetSetting("jealous_of_other_ais", false);
                if (SetSetting("close_other_ais", true) != "Turn on Jealous of other AIs first.") throw new Exception("Close other AIs turned on without jealousy.");
                SetJealousAIs(true);
                Saved.JealousApps = null;
                ChooseJealous("gemini");
                if (!JealousChosen("gemini") || SettingOn("close_other_ais") != true) throw new Exception("Picking Gemini didn't let her close it.");
            }
            finally { Saved.JealousAIs = was; Saved.JealousApps = picks; }
            checks.Add("PASS jealous of other AIs on Linux: ChatGPT, Claude and Gemini by tab or app, never Claude Code or a page about them, and she only closes what you picked");
        }
    }
}
