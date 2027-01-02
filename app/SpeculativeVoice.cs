using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    internal static class SpeculativeVoice
    {
        private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

        private static readonly Regex WakeSplit = new Regex(
            @"\b(?:capri|kapri|capree)\b[,\s!.?]*",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex Spaces = new Regex(
            @"\s+",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex TrailingPolite = new Regex(
            @"(?:[\s,]+(?:please|pls|now|thanks|thank you|choom|bro|for me))+$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex IncompleteTail = new Regex(
            @"\b(?:and|then|or|to|for|in|into|on|at|with|of|the|a|an|my|your|this|that|open|click|tap|hit|press|type|write|enter|search|find|look|play|go|scroll|turn|switch|set|toggle|enable|disable|select|pick|choose|close|move|drag|hold)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex TypingOrSearchStart = new Regex(
            @"^(?:(?:please|just|now|go)\s+)*(?:type|write|enter|search|look up|say|message|dm)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex RiskyPhrase = new Regex(
            @"\b(?:delete|remove|buy|pay|purchase|order|checkout|send|submit|post|close|quit|exit|shutdown|shut down|restart|reboot|format|uninstall|password|card|confirm|clear all|wipe|reset|transfer)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EarlySafeMediaPause = new Regex(
            @"^(?:pause|pause music|pause song|pause spotify|pause video|stop music)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EarlySafeMediaResume = new Regex(
            @"^(?:resume|resume music|unpause|continue music)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EarlySafeMediaNext = new Regex(
            @"^(?:next song|skip song|skip track|next track)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EarlySafeMediaPrev = new Regex(
            @"^(?:previous song|previous track|last song|prev song)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EarlySafeMediaMute = new Regex(
            @"^(?:mute|mute audio|mute sound|mute volume)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EarlySafeMediaUnmute = new Regex(
            @"^(?:unmute|unmute audio|unmute sound|unmute volume)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EarlySafeMediaVolUp = new Regex(
            @"^(?:volume up|louder|turn it up)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EarlySafeMediaVolDown = new Regex(
            @"^(?:volume down|quieter|turn it down)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex ChainJoin = new Regex(
            @"^(?:[,\s.!?;]+|(?:and|then|also|now)\b[\s,]*)+",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static bool SafeMatch(Regex rx, string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            try { return rx.IsMatch(text); }
            catch (RegexMatchTimeoutException) { return false; }
        }

        private static string SafeReplace(Regex rx, string text, string replacement)
        {
            if (string.IsNullOrEmpty(text)) return "";
            try { return rx.Replace(text, replacement); }
            catch (RegexMatchTimeoutException) { return text; }
        }

        internal static string StripWakePrefix(string partial, bool needWake)
        {
            string flat = SafeReplace(Spaces, partial ?? "", " ").Trim();
            if (flat.Length == 0) return "";
            if (needWake)
            {
                try
                {
                    MatchCollection matches = WakeSplit.Matches(flat);
                    if (matches.Count == 0) return "";
                    Match last = matches[matches.Count - 1];
                    flat = flat.Substring(last.Index + last.Length);
                }
                catch (RegexMatchTimeoutException) { return ""; }
            }
            return RapidVoiceShared.CleanUtterance(flat);
        }

        internal static bool LooksIncompleteTail(string text)
        {
            string clean = RapidVoiceShared.CleanUtterance(text);
            if (clean.Length == 0) return true;
            if (SafeMatch(TypingOrSearchStart, clean)) return true;
            return SafeMatch(IncompleteTail, clean);
        }

        internal static bool IsRiskyPhrase(string text)
        {
            return SafeMatch(RiskyPhrase, text ?? "");
        }

        internal static bool LooksFastEndpointable(string remainder)
        {
            string clean = RapidVoiceShared.CleanUtterance(remainder);
            if (clean.Length == 0 || LooksIncompleteTail(clean)) return false;
            if (RapidVoiceShared.TryReflex(clean) != null) return true;
            return RapidVoiceShared.LooksLikeAction(clean);
        }

        internal static bool TryEarlySafeReflex(
            string remainder,
            bool stable,
            out RapidReflex reflex,
            out string directTool,
            out ToolArguments directArgs,
            out string matchedPrefix)
        {
            reflex = null;
            directTool = null;
            directArgs = null;
            matchedPrefix = null;

            string clean = RapidVoiceShared.CleanUtterance(remainder);
            if (clean.Length == 0 || LooksIncompleteTail(clean) || IsRiskyPhrase(clean)) return false;
            string core = SafeReplace(TrailingPolite, clean, "").Trim();
            if (core.Length == 0) return false;

            RapidReflex candidate = RapidVoiceShared.TryReflex(core);
            if (candidate != null)
            {
                // Click-at-cursor requires a stable partial so we don't fire on a misheard word.
                if (candidate.Kind == RapidReflexKind.ClickCursor && !stable) return false;
                reflex = candidate;
                matchedPrefix = core;
                return true;
            }

            string mediaAction = null;
            if (SafeMatch(EarlySafeMediaPause, core)) mediaAction = "pause";
            else if (SafeMatch(EarlySafeMediaResume, core)) mediaAction = "play";
            else if (SafeMatch(EarlySafeMediaNext, core)) mediaAction = "next";
            else if (SafeMatch(EarlySafeMediaPrev, core)) mediaAction = "previous";
            else if (SafeMatch(EarlySafeMediaMute, core)) mediaAction = "mute";
            else if (SafeMatch(EarlySafeMediaUnmute, core)) mediaAction = "unmute";
            else if (SafeMatch(EarlySafeMediaVolUp, core)) mediaAction = "louder";
            else if (SafeMatch(EarlySafeMediaVolDown, core)) mediaAction = "quieter";

            if (mediaAction != null)
            {
                directTool = "media";
                directArgs = new ToolArguments { Action = mediaAction };
                matchedPrefix = core;
                return true;
            }
            return false;
        }

        internal static string StripCommittedPrefix(string finalText, string committedPrefix)
        {
            string flat = SafeReplace(Spaces, finalText ?? "", " ").Trim();
            if (flat.Length == 0) return "";
            if (string.IsNullOrWhiteSpace(committedPrefix)) return flat;

            string needle = SafeReplace(Spaces, committedPrefix, " ").Trim();
            if (needle.Length == 0) return flat;

            string candidate = flat;
            // Allow wake word before the committed phrase in the final transcript.
            try
            {
                MatchCollection wakes = WakeSplit.Matches(candidate);
                if (wakes.Count > 0)
                {
                    Match last = wakes[wakes.Count - 1];
                    string afterWake = candidate.Substring(last.Index + last.Length).Trim();
                    if (afterWake.Length > 0) candidate = afterWake;
                }
            }
            catch (RegexMatchTimeoutException) { }

            string cleanedCand = RapidVoiceShared.CleanUtterance(candidate);
            string cleanedNeedle = RapidVoiceShared.CleanUtterance(needle);
            if (string.Equals(cleanedCand, cleanedNeedle, StringComparison.OrdinalIgnoreCase))
                return "";

            string rest = null;
            if (cleanedCand.StartsWith(cleanedNeedle, StringComparison.OrdinalIgnoreCase))
            {
                if (cleanedCand.Length == cleanedNeedle.Length) return "";
                char boundary = cleanedCand[cleanedNeedle.Length];
                if (char.IsWhiteSpace(boundary) || boundary == ',' || boundary == '.' || boundary == '!' || boundary == '?')
                    rest = cleanedCand.Substring(cleanedNeedle.Length);
            }
            if (rest == null) return "";

            rest = SafeReplace(ChainJoin, rest, "").Trim();
            rest = SafeReplace(TrailingPolite, rest, "").Trim().TrimEnd('.', '!', '?', ',').Trim();
            return rest;
        }

        internal static void Smoke(List<string> checks)
        {
            // 1. Wake stripping
            if (StripWakePrefix("hey Capri scroll down", true) != "scroll down")
                throw new Exception("SpeculativeVoice.StripWakePrefix failed with wake word.");
            if (StripWakePrefix("just talking normally", true).Length != 0)
                throw new Exception("SpeculativeVoice.StripWakePrefix leaked text without wake word.");

            // 2. Incomplete tail and typing safety guards
            if (!LooksIncompleteTail("type hello") || !LooksIncompleteTail("search for cats") || !LooksIncompleteTail("click the"))
                throw new Exception("SpeculativeVoice.LooksIncompleteTail missed unsafe incomplete phrase.");
            if (LooksIncompleteTail("scroll down") || LooksIncompleteTail("click Open Settings"))
                throw new Exception("SpeculativeVoice.LooksIncompleteTail blocked a complete command.");

            // 3. Risky phrase guard
            if (!IsRiskyPhrase("delete account") || !IsRiskyPhrase("buy now") || !IsRiskyPhrase("send message") || IsRiskyPhrase("scroll down"))
                throw new Exception("SpeculativeVoice.IsRiskyPhrase misclassified phrase.");

            // 4. Early safe reflexes
            RapidReflex rx; string tool; ToolArguments args; string prefix;
            if (!TryEarlySafeReflex("scroll down", false, out rx, out tool, out args, out prefix) || rx == null || rx.Kind != RapidReflexKind.Scroll)
                throw new Exception("SpeculativeVoice did not fire safe scroll reflex early.");
            if (TryEarlySafeReflex("click here", false, out rx, out tool, out args, out prefix))
                throw new Exception("SpeculativeVoice fired unstable click-here early.");
            if (!TryEarlySafeReflex("click here", true, out rx, out tool, out args, out prefix) || rx == null || rx.Kind != RapidReflexKind.ClickCursor)
                throw new Exception("SpeculativeVoice blocked stable click-here.");
            if (!TryEarlySafeReflex("pause music", false, out rx, out tool, out args, out prefix) || tool != "media" || args.Action != "pause")
                throw new Exception("SpeculativeVoice missed safe media pause.");
            if (TryEarlySafeReflex("delete everything", true, out rx, out tool, out args, out prefix))
                throw new Exception("SpeculativeVoice allowed risky phrase early.");

            // 5. Prefix reconciliation (exact + chained + polite tail)
            if (StripCommittedPrefix("Capri scroll down please", "scroll down") != "")
                throw new Exception("SpeculativeVoice.StripCommittedPrefix left polite tail.");
            if (StripCommittedPrefix("Capri scroll down and open Settings", "scroll down") != "open Settings")
                throw new Exception("SpeculativeVoice.StripCommittedPrefix failed to preserve chained command.");

            // 6. Fast endpointing signal
            if (!LooksFastEndpointable("scroll down") || !LooksFastEndpointable("toggle dark mode") || LooksFastEndpointable("type hello"))
                throw new Exception("SpeculativeVoice.LooksFastEndpointable misclassified command.");

            // 7. Direct-click safety check via Computer.Risk
            Sight dangerSight = new Sight { Window = new IntPtr(91), Title = "Demo", Program = "Demo" };
            dangerSight.Targets.Add(new Target { Number = 1, Role = "button", Name = "Delete All" });
            DecisionTarget dt = DecisionBrainShared.TryDirectTargetMatch(new List<DecisionTarget> { new DecisionTarget { Number = 1, Role = "button", Name = "Delete All" } }, "click Delete All");
            if (dt != null && Computer.Risk("click", new ToolArguments { Target = "1" }, dangerSight, false) == null)
                throw new Exception("Risk guard failed to block direct click on Delete All.");

            if (checks != null)
                checks.Add("PASS speculative voice: wake stripping, incomplete/typing/risky guards, early safe reflexes, prefix reconciliation, and fast endpointing");
        }
    }

    internal sealed class SpeculativeSession
    {
        private readonly object gate = new object();
        private int utteranceId;
        private Sight preSight;
        private long preSightTicks;
        private string lastPartial = "";
        private int stableHits;
        private string committedPrefix;
        private string committedSummary;
        private bool fastCutoff;
        private string preparedQuery;
        private Sight preparedSight;
        private DecisionStep preparedStep;
        private bool speculativeQuerying;

        internal void BeginUtterance(int id, DecisionBrain decisionBrain, bool captureScreen)
        {
            lock (gate)
            {
                utteranceId = id;
                preSight = null;
                preSightTicks = 0;
                lastPartial = "";
                stableHits = 0;
                committedPrefix = null;
                committedSummary = null;
                fastCutoff = false;
                preparedQuery = null;
                preparedSight = null;
                preparedStep = null;
                speculativeQuerying = false;
            }
            if (decisionBrain != null && decisionBrain.Enabled)
                decisionBrain.WarmConnection();
            if (captureScreen)
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    Sight s = null;
                    try { s = Computer.Look(); }
                    catch (Exception) { s = null; }
                    if (s == null) return;
                    long now = DateTime.UtcNow.Ticks;
                    lock (gate)
                    {
                        if (utteranceId == id)
                        {
                            preSight = s;
                            preSightTicks = now;
                        }
                    }
                });
            }
        }

        internal Sight FreshSight()
        {
            Sight s;
            long ticks;
            lock (gate)
            {
                s = preSight;
                ticks = preSightTicks;
            }
            if (s == null || s.Window == IntPtr.Zero) return null;
            if (DateTime.UtcNow.Ticks - ticks >= TimeSpan.FromMilliseconds(1500).Ticks) return null;
            try
            {
                if (s.Window != Computer.Front()) return null;
            }
            catch (Exception) { return null; }
            return s;
        }

        internal bool RecordPartial(int id, string normalizedRemainder, out bool stable)
        {
            stable = false;
            lock (gate)
            {
                if (utteranceId != id) return false;
                string next = normalizedRemainder ?? "";
                if (next.Length == 0) return false;
                if (lastPartial.Length > 0 && (string.Equals(next, lastPartial, StringComparison.OrdinalIgnoreCase) || next.StartsWith(lastPartial, StringComparison.OrdinalIgnoreCase)))
                    stableHits++;
                else
                    stableHits = 0;
                lastPartial = next;
                stable = stableHits >= 1;
                if (SpeculativeVoice.LooksFastEndpointable(next))
                    fastCutoff = true;
                return committedPrefix == null;
            }
        }

        internal bool TryMarkCommitted(int id, string prefix, string summary)
        {
            lock (gate)
            {
                if (utteranceId != id || committedPrefix != null) return false;
                committedPrefix = prefix;
                committedSummary = summary;
                fastCutoff = true;
                return true;
            }
        }

        internal bool TryBeginSpeculativeQuery(int id, string query)
        {
            lock (gate)
            {
                if (utteranceId != id || committedPrefix != null || speculativeQuerying) return false;
                if (preparedQuery != null && string.Equals(preparedQuery, query, StringComparison.OrdinalIgnoreCase)) return false;
                speculativeQuerying = true;
                return true;
            }
        }

        internal void SetPrepared(int id, string query, Sight sight, DecisionStep step)
        {
            lock (gate)
            {
                if (utteranceId != id) return;
                speculativeQuerying = false;
                preparedQuery = query;
                preparedSight = sight;
                preparedStep = step;
            }
        }

        internal int WantFastCutoff(int id)
        {
            lock (gate)
            {
                if (utteranceId != id) return 0;
                if (committedPrefix != null) return 2;
                if (fastCutoff) return 3;
                return 0;
            }
        }

        internal string ReconcileFinal(int id, string finalText, out string committedOut, out Sight sightOut, out DecisionStep stepOut)
        {
            committedOut = null;
            sightOut = null;
            stepOut = null;
            string prefix = null;
            string pq = null;
            Sight ps = null;
            long psTicks = 0;
            Sight pStepSight = null;
            DecisionStep pStep = null;

            lock (gate)
            {
                if (utteranceId == id)
                {
                    prefix = committedPrefix;
                    committedOut = committedSummary;
                    ps = preSight;
                    psTicks = preSightTicks;
                    pq = preparedQuery;
                    pStepSight = preparedSight;
                    pStep = preparedStep;
                    committedPrefix = null;
                    committedSummary = null;
                    preparedQuery = null;
                    preparedSight = null;
                    preparedStep = null;
                    speculativeQuerying = false;
                }
            }

            string remaining = prefix != null ? SpeculativeVoice.StripCommittedPrefix(finalText, prefix) : (finalText ?? "").Trim();
            if (remaining.Length == 0) return "";

            if (pStepSight != null && pStepSight.Window != IntPtr.Zero && ps != null && pStepSight.Window == ps.Window)
                sightOut = pStepSight;
            else if (ps != null && ps.Window != IntPtr.Zero && DateTime.UtcNow.Ticks - psTicks < TimeSpan.FromMilliseconds(1500).Ticks)
            {
                try { if (ps.Window == Computer.Front()) sightOut = ps; }
                catch (Exception) { }
            }

            string remClean = RapidVoiceShared.CleanUtterance(remaining);
            if (pStep != null && pq != null && string.Equals(remClean, pq, StringComparison.OrdinalIgnoreCase))
                stepOut = pStep;

            return remaining;
        }
    }
}
