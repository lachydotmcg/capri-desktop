using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    internal static class SpeculativeVoice
    {
        private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

        // Reuse Hands.SpokenName so wake-word variants ("Capry", "Caprie", "ka-pri", "kopri", etc.)
        // are handled consistently across voice chat and speculation.
        private static readonly Regex WakeSplit = new Regex(
            Hands.SpokenName + @"[,\s!.?]*",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex Spaces = new Regex(
            @"\s+",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex TrailingPolite = new Regex(
            @"(?:^|[\s,]+)(?:please|pls|now|thanks|thank you|choom|bro|for me)(?:[\s,]+(?:please|pls|now|thanks|thank you|choom|bro|for me))*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex IncompleteTail = new Regex(
            @"\b(?:and|then|or|to|for|in|into|on|at|with|of|the|a|an|my|your|this|that|because|if|when|while|but|open|click|tap|hit|press|type|write|enter|search|find|look|play|go|scroll|turn|switch|set|toggle|enable|disable|select|pick|choose|close|move|drag|hold)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex TypingOrSearchStart = new Regex(
            @"^(?:(?:please|just|now|go)\s+)*(?:type|write|enter|search|look up|say|message|dm)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        // Expanded safety blocklist: none of these phrases may ever trigger speculative execution.
        private static readonly Regex RiskyPhrase = new Regex(
            @"\b(?:delete|remove|buy|pay|purchase|order|checkout|send|submit|post|close|close tab|quit|exit|shutdown|shut down|restart|reboot|format|uninstall|password|card|confirm|clear all|wipe|reset|transfer|kill|logout|log out|sign out|publish|merge|deploy|reply|comment|trash|empty|alt\+f4|win\+r)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        // Self-correction markers: discard everything spoken before the last correction phrase.
        // Example: "Capri, send... actually no, settings" -> "settings" (Send never fires!).
        private static readonly Regex SelfCorrectionSplit = new Regex(
            @"(?:^|[\s,.;—–-]+)(?:actually\s+no|no\s*,?\s*wait|wait\s*,?\s*no|sorry\s*,?\s*no|never\s*mind|scratch\s+that|i\s+mean|actually\s*,)\b[\s,.;—–-]*",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EarlySafeMediaPause = new Regex(
            @"^(?:pause|pause music|pause song|pause spotify|pause video|stop music)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EarlySafeMediaResume = new Regex(
            @"^(?:resume|resume music|unpause|continue music)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EarlySafeMediaMute = new Regex(
            @"^(?:mute|mute audio|mute sound|mute volume)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EarlySafeMediaUnmute = new Regex(
            @"^(?:unmute|unmute audio|unmute sound|unmute volume)$",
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
                    if (matches.Count > 0)
                    {
                        Match last = matches[matches.Count - 1];
                        flat = flat.Substring(last.Index + last.Length);
                    }
                    else if (!Hands.AlsoHeard(flat))
                    {
                        return "";
                    }
                }
                catch (RegexMatchTimeoutException) { return ""; }
            }
            return RapidVoiceShared.CleanUtterance(flat);
        }

        // Resolves spoken self-corrections such as "Capri, send... actually no, settings" -> "settings".
        // Returns "" if the utterance ends with a bare cancellation like "never mind" / "scratch that".
        internal static string ResolveSelfCorrection(string text)
        {
            string flat = SafeReplace(Spaces, text ?? "", " ").Trim();
            if (flat.Length == 0) return "";
            try
            {
                MatchCollection matches = SelfCorrectionSplit.Matches(flat);
                if (matches.Count == 0) return flat;
                Match last = matches[matches.Count - 1];
                string tail = flat.Substring(last.Index + last.Length).Trim();
                // Trailing bare cancel ("actually no", "never mind", "scratch that") -> no action.
                if (tail.Length == 0) return "";
                // Preserve wake-word validity if the user said "Capri, ..." before correcting.
                return tail;
            }
            catch (RegexMatchTimeoutException) { return flat; }
        }

        internal static bool HasSelfCorrection(string text)
        {
            return SafeMatch(SelfCorrectionSplit, text ?? "");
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
            if (clean.Length == 0 || LooksIncompleteTail(clean) || IsRiskyPhrase(clean)) return false;
            if (RapidVoiceShared.TryReflex(clean) != null) return true;
            return RapidVoiceShared.LooksLikeAction(clean);
        }

        // Strict Phase 2b streaming-only helper (never called on offline Parakeet partials).
        // Requires a LocalAgreement-2 word lock (`stable == true`) and strictly forbids Key/ClickCursor
        // and any risky/incomplete/self-corrected phrase from firing mid-sentence.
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

            if (!stable) return false;
            string clean = RapidVoiceShared.CleanUtterance(remainder);
            if (clean.Length == 0 || LooksIncompleteTail(clean) || IsRiskyPhrase(clean) || HasSelfCorrection(clean)) return false;
            string core = SafeReplace(TrailingPolite, clean, "").Trim();
            if (core.Length == 0) return false;

            string mediaAction = null;
            if (SafeMatch(EarlySafeMediaPause, core)) mediaAction = "pause";
            else if (SafeMatch(EarlySafeMediaResume, core)) mediaAction = "play";
            else if (SafeMatch(EarlySafeMediaMute, core)) mediaAction = "mute";
            else if (SafeMatch(EarlySafeMediaUnmute, core)) mediaAction = "unmute";

            if (mediaAction != null)
            {
                directTool = "media";
                directArgs = new ToolArguments { Action = mediaAction };
                matchedPrefix = core;
                return true;
            }
            return false;
        }

        // Revision-safe prefix reconciliation:
        // If finalText diverges from a previously committed safe prefix (e.g., ASR revised "pause" -> "open Photos"
        // or the user self-corrected), NEVER silently drop the user's real command — return the corrected text!
        internal static string StripCommittedPrefix(string finalText, string committedPrefix)
        {
            string flat = SafeReplace(Spaces, finalText ?? "", " ").Trim();
            if (flat.Length == 0) return "";
            if (string.IsNullOrWhiteSpace(committedPrefix)) return flat;

            string needle = SafeReplace(Spaces, committedPrefix, " ").Trim();
            if (needle.Length == 0) return flat;

            string candidate = flat;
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

            if (cleanedCand.StartsWith(cleanedNeedle, StringComparison.OrdinalIgnoreCase))
            {
                char boundary = cleanedCand[cleanedNeedle.Length];
                if (char.IsWhiteSpace(boundary) || boundary == ',' || boundary == '.' || boundary == '!' || boundary == '?')
                {
                    string rest = cleanedCand.Substring(cleanedNeedle.Length);
                    rest = SafeReplace(ChainJoin, rest, "").Trim();
                    rest = SafeReplace(TrailingPolite, rest, "").Trim().TrimEnd('.', '!', '?', ',').Trim();
                    return rest;
                }
            }
            // Final transcript diverged from the committed safe prefix -> preserve full corrected command!
            return flat;
        }

        // Strict LocalAgreement-2 word-prefix stability counter (replaces broken StartsWith check).
        internal static int SharedWordPrefix(string[] previous, string[] current)
        {
            if (previous == null || current == null) return 0;
            int n = Math.Min(previous.Length, current.Length);
            int shared = 0;
            while (shared < n && string.Equals(previous[shared], current[shared], StringComparison.OrdinalIgnoreCase))
                shared++;
            return shared;
        }

        internal static void Smoke(List<string> checks)
        {
            // 1. Wake stripping using Hands.SpokenName variants
            if (StripWakePrefix("hey Capri scroll down", true) != "scroll down")
                throw new Exception("SpeculativeVoice.StripWakePrefix failed with Capri.");
            if (StripWakePrefix("hey Caprie click Settings", true) != "click Settings")
                throw new Exception("SpeculativeVoice.StripWakePrefix missed SpokenName variant Caprie.");
            if (StripWakePrefix("just talking normally", true).Length != 0)
                throw new Exception("SpeculativeVoice.StripWakePrefix leaked text without wake word.");

            // 2. Incomplete tail and typing safety guards
            if (!LooksIncompleteTail("type hello") || !LooksIncompleteTail("search for cats") || !LooksIncompleteTail("click the") || !LooksIncompleteTail("because"))
                throw new Exception("SpeculativeVoice.LooksIncompleteTail missed unsafe incomplete phrase.");
            if (LooksIncompleteTail("scroll down") || LooksIncompleteTail("click Open Settings"))
                throw new Exception("SpeculativeVoice.LooksIncompleteTail blocked a complete command.");

            // 3. Expanded risky phrase guard
            string[] riskySamples = { "delete account", "buy now", "send message", "kill process", "sign out", "publish post", "merge branch", "deploy app", "close tab", "empty trash", "alt+f4", "win+r" };
            foreach (string r in riskySamples)
                if (!IsRiskyPhrase(r)) throw new Exception("SpeculativeVoice.IsRiskyPhrase missed: " + r);
            if (IsRiskyPhrase("scroll down"))
                throw new Exception("SpeculativeVoice.IsRiskyPhrase false-flagged scroll down.");

            // 4. Self-correction resolution ("send... actually no, settings" -> "settings")
            if (ResolveSelfCorrection("Capri, send... actually no, settings") != "settings")
                throw new Exception("SpeculativeVoice.ResolveSelfCorrection failed on 'actually no'.");
            if (ResolveSelfCorrection("open Chrome, wait no, Spotify") != "Spotify")
                throw new Exception("SpeculativeVoice.ResolveSelfCorrection failed on 'wait no'.");
            if (ResolveSelfCorrection("delete everything, never mind") != "")
                throw new Exception("SpeculativeVoice.ResolveSelfCorrection did not cancel on trailing 'never mind'.");

            // 5. Strict early safe reflex (requires LocalAgreement-2 stable=true, blocks scroll/click/keys/risky)
            RapidReflex rx; string tool; ToolArguments args; string prefix;
            if (TryEarlySafeReflex("pause music", false, out rx, out tool, out args, out prefix))
                throw new Exception("SpeculativeVoice fired unstable pause early.");
            if (!TryEarlySafeReflex("pause music", true, out rx, out tool, out args, out prefix) || tool != "media" || args.Action != "pause")
                throw new Exception("SpeculativeVoice missed stable safe media pause.");
            if (TryEarlySafeReflex("scroll down", true, out rx, out tool, out args, out prefix))
                throw new Exception("SpeculativeVoice fired extensible scroll early.");
            if (TryEarlySafeReflex("click here", true, out rx, out tool, out args, out prefix))
                throw new Exception("SpeculativeVoice fired cursor click early.");
            if (TryEarlySafeReflex("delete everything", true, out rx, out tool, out args, out prefix))
                throw new Exception("SpeculativeVoice allowed risky phrase early.");

            // 6. Revision-safe prefix reconciliation (exact + chained + polite + divergence preserved)
            if (StripCommittedPrefix("Capri pause music please", "pause music") != "")
                throw new Exception("SpeculativeVoice.StripCommittedPrefix left polite tail.");
            if (StripCommittedPrefix("Capri open Chrome and search lofi", "open Chrome") != "search lofi")
                throw new Exception("SpeculativeVoice.StripCommittedPrefix failed to preserve chained command.");
            if (StripCommittedPrefix("Capri open Photos", "pause music") != "Capri open Photos")
                throw new Exception("SpeculativeVoice.StripCommittedPrefix silently swallowed revised command.");

            // 7. UtteranceState finalization race guard (prevents double-execution after ReconcileFinal)
            UtteranceState st = new UtteranceState(1);
            string comm; Sight sg; DecisionStep step;
            st.Finalize("Capri click Settings", out comm, out sg, out step);
            if (!st.Finalized || st.TryMarkCommitted("click Settings", "click Settings"))
                throw new Exception("UtteranceState allowed post-finalize commit race.");

            // 8. LocalAgreement-2 exact word prefix check (fixes d925a355 StartsWith bug)
            if (SharedWordPrefix(new[] { "click" }, new[] { "click", "here" }) != 1)
                throw new Exception("SharedWordPrefix miscounted locked words.");
            if (SharedWordPrefix(new[] { "click", "set" }, new[] { "click", "settings" }) != 1)
                throw new Exception("SharedWordPrefix falsely locked changed second word.");

            // 9. Direct-click safety check via Computer.Risk
            Sight dangerSight = new Sight { Window = new IntPtr(91), Title = "Demo", Program = "Demo" };
            dangerSight.Targets.Add(new Target { Number = 1, Role = "button", Name = "Delete All" });
            DecisionTarget dt = DecisionBrainShared.TryDirectTargetMatch(new List<DecisionTarget> { new DecisionTarget { Number = 1, Role = "button", Name = "Delete All" } }, "click Delete All");
            if (dt != null && Computer.Risk("click", new ToolArguments { Target = "1" }, dangerSight, false) == null)
                throw new Exception("Risk guard failed to block direct click on Delete All.");

            // 10. StreamingEars deterministic checks run alongside SpeculativeVoice in CI smoke suite.
            StreamingEars.Smoke(checks);

            if (checks != null)
                checks.Add("PASS speculative voice: SpokenName wake stripping, expanded risky/incomplete guards, self-correction parser, LA2 word locking, finalization race guard, and revision-safe reconciliation");
        }
    }

    // Immutable-per-utterance state container. Once Finalized is set to true under gate,
    // no late background task can commit, mutate, or double-execute against this utterance.
    internal sealed class UtteranceState
    {
        private readonly object gate = new object();
        internal readonly long Id;
        internal volatile bool Finalized;
        private Sight preSight;
        private long preSightTicks;
        private string[] lastWords = new string[0];
        private string committedPrefix;
        private string committedSummary;
        private Sight preparedSight;
        private DecisionStep preparedStep;
        private string preparedQuery;

        internal UtteranceState(long id)
        {
            Id = id;
        }

        internal void SetPreSight(Sight sight, long utcTicks)
        {
            lock (gate)
            {
                if (Finalized) return;
                preSight = sight;
                preSightTicks = utcTicks;
            }
        }

        internal int RecordWords(string[] words)
        {
            lock (gate)
            {
                if (Finalized || words == null || words.Length == 0) return 0;
                int locked = SpeculativeVoice.SharedWordPrefix(lastWords, words);
                lastWords = words;
                return locked;
            }
        }

        internal void SetPrepared(string query, Sight sight, DecisionStep step)
        {
            lock (gate)
            {
                if (Finalized) return;
                preparedQuery = query;
                preparedSight = sight;
                preparedStep = step;
            }
        }

        internal bool TryMarkCommitted(string prefix, string summary)
        {
            lock (gate)
            {
                if (Finalized || committedPrefix != null) return false;
                committedPrefix = prefix;
                committedSummary = summary;
                return true;
            }
        }

        internal string Finalize(string finalText, out string committedOut, out Sight sightOut, out DecisionStep stepOut)
        {
            sightOut = null;
            stepOut = null;
            string prefix;
            Sight ps;
            long psTicks;
            Sight pStepSight;
            DecisionStep pStep;
            string pq;

            lock (gate)
            {
                Finalized = true;
                prefix = committedPrefix;
                committedOut = committedSummary;
                ps = preSight;
                psTicks = preSightTicks;
                pStepSight = preparedSight;
                pStep = preparedStep;
                pq = preparedQuery;
                preSight = null;
                preparedSight = null;
                preparedStep = null;
            }

            string resolved = SpeculativeVoice.ResolveSelfCorrection(finalText);
            if (resolved.Length == 0) return "";
            string remaining = prefix != null ? SpeculativeVoice.StripCommittedPrefix(resolved, prefix) : resolved;
            if (remaining.Length == 0) return "";

            if (pStepSight != null && pStepSight.Window != IntPtr.Zero && ps != null && pStepSight.Window == ps.Window)
                sightOut = pStepSight;
            else if (ps != null && ps.Window != IntPtr.Zero && DateTime.UtcNow.Ticks - psTicks < TimeSpan.FromMilliseconds(1500).Ticks)
            {
                sightOut = null;
                try { if (ps.Window == Computer.Front()) sightOut = ps; }
                catch (Exception) { }
            }
            else
            {
                sightOut = null;
            }

            string remClean = RapidVoiceShared.CleanUtterance(remaining);
            stepOut = (pStep != null && pq != null && string.Equals(remClean, pq, StringComparison.OrdinalIgnoreCase)) ? pStep : null;
            return remaining;
        }
    }

    // Thread-safe session table mapping each utterance id to its own isolated UtteranceState.
    // Eliminates both d925a355 double-execution races (stale worker after ReconcileFinal AND
    // back-to-back utterance overwriting committedPrefix).
    internal sealed class SpeculativeSession
    {
        private readonly object gate = new object();
        private readonly Dictionary<long, UtteranceState> states = new Dictionary<long, UtteranceState>();
        private long latestId;

        internal void BeginUtterance(int id, DecisionBrain decisionBrain, bool captureScreen)
        {
            UtteranceState state = new UtteranceState(id);
            lock (gate)
            {
                latestId = id;
                states[id] = state;
                if (states.Count > 16)
                {
                    List<long> stale = new List<long>();
                    foreach (long k in states.Keys) if (k < id - 8) stale.Add(k);
                    foreach (long k in stale) states.Remove(k);
                }
            }
            if (decisionBrain != null && decisionBrain.Enabled)
                decisionBrain.WarmConnection();
            // Do NOT fire blind full-desktop Computer.Look() on every noise burst (Phase 1 audit fix).
            // Warm sight is fetched on-demand via Computer.PeekWarmSight() once wake/intent is known.
            if (captureScreen)
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    if (state.Finalized) return;
                    try
                    {
                        IntPtr front = Computer.Front();
                        if (front != IntPtr.Zero && Computer.AboveHer(front)) return;
                    }
                    catch (Exception) { }
                });
            }
        }

        internal string ReconcileFinal(int id, string finalText, out string committedOut, out Sight sightOut, out DecisionStep stepOut)
        {
            UtteranceState state;
            lock (gate)
            {
                if (states.TryGetValue(id, out state)) states.Remove(id);
                else state = null;
            }
            if (state != null)
                return state.Finalize(finalText, out committedOut, out sightOut, out stepOut);

            committedOut = null;
            sightOut = null;
            stepOut = null;
            return SpeculativeVoice.ResolveSelfCorrection(finalText);
        }

        internal bool HasActive(int id)
        {
            lock (gate) return states.ContainsKey(id) && latestId == id;
        }
    }
}
