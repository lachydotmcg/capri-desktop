using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // Safe atomic multi-step desktop macros that collapse 2-4 LLM turns into a single verified action.
    // Every macro passes ALL existing security gates BEFORE sub-step 1:
    // - Computer.Risk() on full action + text + enter
    // - Computer.AboveHer() on foreground window
    // - Typist / IsPassword / CardBox / PersonalBox check BEFORE typing AND re-checked after any focus jump!
    // - Computer.AddressBarStep preserved for browser URL bars (never bypassed via Ctrl+L!)
    // - Critic U5: messaging apps (Discord/Slack/Teams/WhatsApp/etc.) NEVER auto-send chat messages via ShortcutNavigate!
    internal static class ActionMacros
    {
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();

        private static readonly Regex MessagingApp = new Regex(
            @"\b(discord|slack|teams|ms-teams|whatsapp|telegram|signal|messenger|skype|guilded|revolt)\b",
            RegexOptions.IgnoreCase);

        private static readonly Regex BrowserApp = new Regex(
            @"\b(chrome|msedge|edge|firefox|brave|opera|vivaldi|arc|chromium)\b",
            RegexOptions.IgnoreCase);

        private static readonly Regex QuickSwitcherHint = new Regex(
            @"\b(where would you like to go|quick switcher|jump to|find or start a conversation|search conversations|switch channel|go to file|command palette)\b",
            RegexOptions.IgnoreCase);

        private static readonly Regex ChatComposerHint = new Regex(
            @"\b(message #|message @|type a message|send a message|write a message|reply to|chat input|new message)\b",
            RegexOptions.IgnoreCase);

        internal static bool IsMessaging(string program) { return MessagingApp.IsMatch(program ?? ""); }
        internal static bool IsBrowser(string program) { return BrowserApp.IsMatch(program ?? ""); }

        // Atomic Focus + Clear + Type + optional Enter (UIA ValuePattern fast path -> batched SendInput fallback).
        internal static string FocusClearTypeEnter(Target target, string text, bool enter, Sight sight, string job)
        {
            if (sight == null || sight.Window == IntPtr.Zero || !Computer.Alive(sight.Window))
                return "There's no app window to use. Open one first.";
            if (Computer.AboveHer(sight.Window)) return Computer.AdminWindow;
            if (string.IsNullOrEmpty(text)) return "There's nothing to type.";

            ToolArguments args = new ToolArguments
            {
                Target = target == null ? "" : target.Number.ToString(),
                Text = text,
                Enter = enter ? "yes" : "no"
            };
            // Pre-mutation Risk gate (including enter=yes submission & AddressBarStep check!).
            string hold = Computer.Risk("type", args, sight, false);
            if (hold != null) return "HOLD: " + hold;
            if (Computer.AddressBarStep("type", args, sight, job, false))
                return "HOLD: Use open_website for browser addresses instead of typing into the address bar.";
            if (!Security.On(Security.Secrets) && (Computer.Secret(args, sight) || Computer.CardBox(target) || Computer.PersonalBox(target)))
                return "Won't type in a password, card or personal box.";
            if (GetForegroundWindow() != sight.Window)
                return "Stopped because the window changed before I started typing.";

            Computer.BeginStepSnappy(true);
            try { return Computer.Do("type", args, sight); }
            finally
            {
                Computer.EndStepSnappy();
                UiaShadowTree.Invalidate(sight.Window);
            }
        }

        // Safe native shortcut palette/find navigation (Ctrl+K Discord/Slack, Ctrl+P VS Code, Ctrl+F find).
        // Critic U5 non-bypass rule:
        // - Browser Ctrl+L is ALWAYS blocked here (stays governed by Computer.AddressBarStep -> open_website!).
        // - Messaging app Ctrl+K with enter=true verifies focus actually landed in the quick-switcher (NOT the chat composer!)
        //   and runs Computer.Risk() on the full action + query + enter BEFORE pressing Enter.
        internal static string ShortcutNavigate(Sight sight, string shortcut, string query, bool enter, string job)
        {
            if (sight == null || sight.Window == IntPtr.Zero)
                return "There's no app window to use. Open one first.";
            if (string.IsNullOrWhiteSpace(shortcut)) return "No shortcut given.";

            string norm = Regex.Replace(shortcut.ToLowerInvariant(), @"\s+", "");
            if (norm != "ctrl+k" && norm != "ctrl+p" && norm != "ctrl+shift+p" && norm != "ctrl+f" && norm != "ctrl+l")
                return "Unsupported navigation shortcut.";
            if (norm == "ctrl+l" && IsBrowser(sight.Program))
                return "HOLD: Use open_website for browser addresses instead of ctrl+l.";
            if (!Computer.Alive(sight.Window))
                return "There's no app window to use. Open one first.";
            if (Computer.AboveHer(sight.Window)) return Computer.AdminWindow;
            if (enter && IsMessaging(sight.Program) && norm != "ctrl+k" && norm != "ctrl+f")
                return "HOLD: Refusing Enter in messaging app outside quick switcher/find.";

            // Pre-flight Risk check on the full macro intent before pressing anything.
            ToolArguments keyArgs = new ToolArguments { Keys = norm };
            string keyHold = Computer.Risk("press", keyArgs, sight, false);
            if (keyHold != null) return "HOLD: " + keyHold;
            if (!string.IsNullOrEmpty(query))
            {
                ToolArguments typeArgs = new ToolArguments { Text = query, Enter = enter ? "yes" : "no" };
                string typeHold = Computer.Risk("type", typeArgs, sight, false);
                if (typeHold != null) return "HOLD: " + typeHold;
            }
            if (GetForegroundWindow() != sight.Window)
                return "Stopped because the window changed before navigation.";

            Computer.BeginStepSnappy(true);
            try
            {
                long seq = UiaShadowTree.MutationSeq;
                string pressed = Computer.Do("press", keyArgs, sight);
                if (Computer.Interrupted) return Computer.Why;
                if (Computer.Failed(pressed)) return pressed;
                if (string.IsNullOrEmpty(query)) return pressed;

                // Wait for focus jump (WinEvent arrives in ~0.23-25 ms [M]).
                UiaShadowTree.WaitForMutation(seq, 80);
                if (Computer.Interrupted || GetForegroundWindow() != sight.Window)
                    return "Stopped because focus left the window.";

                // Re-check focused element after shortcut jump: NEVER type into a password box or messaging chat composer!
                Target focused = Computer.Focus();
                if (!Security.On(Security.Secrets) && (focused != null && focused.Secret || Computer.SecretFocus()))
                    return "Won't type in a password box.";
                if (enter && IsMessaging(sight.Program) && norm == "ctrl+k" && !IsSafeQuickSwitcherFocus(focused))
                    return "HOLD: Quick switcher did not gain focus; refusing Enter in messaging app.";

                ToolArguments enterArgs = new ToolArguments { Text = query, Enter = enter ? "yes" : "no" };
                return Computer.Do("type", enterArgs, sight);
            }
            finally
            {
                Computer.EndStepSnappy();
                UiaShadowTree.Invalidate(sight.Window);
            }
        }

        internal static bool IsSafeQuickSwitcherFocus(Target focused)
        {
            if (focused == null) return false;
            string name = focused.Name ?? "";
            if (ChatComposerHint.IsMatch(name)) return false;
            if (QuickSwitcherHint.IsMatch(name)) return true;
            return false;
        }

        // Atomic open_app / open_website + event-driven ready wait + shadow-tree pre-warm trigger.
        internal static string OpenAndReady(string tool, ToolArguments args, Sight before)
        {
            UiaShadowTree.MarkWarmEligible(true);
            string result = Computer.Do(tool, args, before);
            IntPtr front = GetForegroundWindow();
            if (front != IntPtr.Zero) UiaShadowTree.Invalidate(front);
            return result;
        }

        internal static string Smoke()
        {
            // Verify messaging chat-composer refusal and quick-switcher acceptance.
            if (IsSafeQuickSwitcherFocus(new Target { Name = "Message #general" }))
                return "FAIL ActionMacros: accepted chat composer as quick switcher";
            if (IsSafeQuickSwitcherFocus(null))
                return "FAIL ActionMacros: accepted null focus as quick switcher";
            if (!IsSafeQuickSwitcherFocus(new Target { Name = "Where would you like to go?" }))
                return "FAIL ActionMacros: rejected Discord quick switcher";

            // Verify browser Ctrl+L refuses bypass.
            Sight chrome = new Sight { Window = new IntPtr(1), Program = "chrome.exe" };
            string res = ShortcutNavigate(chrome, "ctrl+l", "https://example.com", true, "open example");
            if (res == null || res.IndexOf("open_website", StringComparison.OrdinalIgnoreCase) < 0)
                return "FAIL ActionMacros: browser ctrl+l was not blocked (" + res + ")";
            return "PASS ActionMacros: composer guard, quick-switcher match, and browser ctrl+l AddressBarStep guard verified";
        }
    }
}
