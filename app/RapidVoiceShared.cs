using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    internal enum RapidReflexKind
    {
        None,
        ClickCursor,
        Scroll,
        Key
    }

    internal sealed class RapidReflex
    {
        internal RapidReflexKind Kind;
        internal string Button;
        internal string Direction;
        internal string Keys;
        internal int Count = 1;
        internal string Label;
    }

    internal sealed class RapidQueuedCommand
    {
        internal string Text;
        internal double SttMs;
    }

    internal static class RapidVoiceShared
    {
        internal const int NormalQuietChunks = 9;
        internal const int RapidQuietChunks = 3;
        internal const int NormalLoudChunks = 2;
        internal const int RapidLoudChunks = 1;
        internal const int NormalPrerollChunks = 4;
        internal const int RapidPrerollChunks = 2;
        internal const int NormalQuietFrames = 40;
        internal const int RapidQuietFrames = 15;
        internal const int FlatPadFrames = 5;

        private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

        private static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex LeadFillers = new Regex(
            @"^(?:(?:hey|yo|ok|okay|alright|uh|um|please|pls|quick|quickly|now|capri)[,\s!.?]+)+",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex CursorDeictic = new Regex(
            @"\b(here|right here|over here|right there|over there|this one|that one|this button|that button|this box|that box|this toggle|that toggle|this switch|that switch|this link|that link|under (?:the |my )?(?:cursor|mouse|pointer))\b|\b(?:click|tap|hit|press|toggle|turn|switch|enable|disable|open|close|select|check|uncheck|do)\s+(?:this|that)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex ActionVerb = new Regex(
            @"^(?:please\s+|just\s+|now\s+|quick(?:ly)?\s+|go\s+)?(click|tap|hit|press|toggle|turn|switch|enable|disable|open|close|launch|start|type|write|enter|search|find|scroll|select|pick|choose|check|uncheck|submit|send|play|pause|resume|skip|next|previous|mute|unmute|louder|quieter|volume|refresh|reload|back|forward|minimize|minimise|maximize|maximise|focus|show|hide|move|drag|copy|paste|undo|redo|bang|boom|here|do\s+(?:this|that|it))\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex ChatQuestion = new Regex(
            @"^(?:what|why|how|who|when|where|do you|did you|are you|can you explain|tell me (?:a|about)|i think|i feel|bro|dude|wait what|lol|lmao|haha)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex ExplicitActionWord = new Regex(
            @"\b(click|toggle|press|open|type|scroll|search)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex BurstClick = new Regex(
            @"^(?:(?:bang|boom|click|tap|hit|here)(?:\s+(?:here|it|that|this))?[\s,]*){1,5}$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex BurstWord = new Regex(
            @"\b(?:bang|boom|click|tap|hit|here)\b",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex SingleHereClick = new Regex(
            @"^(?:click|tap|hit)\s+(?:here|it|that|this)$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex CountedClick = new Regex(
            @"^(?:left\s+)?click(?:\s+(?:here|it|that|this))?\s+(twice|two times|2 times|three times|3 times)$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex DoubleClick = new Regex(
            @"^double\s+click(?:\s+(?:here|it|that|this))?$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex RightClick = new Regex(
            @"^right\s+click(?:\s+(?:here|it|that|this))?$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex ScrollCommand = new Regex(
            @"^(?:scroll|page)(?:\s+(?:way|fast|all the way))?\s+(up|down)(?:\s+(up|down|twice|two times|2 times|three times|3 times))?$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EnterKey = new Regex(
            @"^(?:(?:press|hit)\s+)?enter(?:\s+(twice|two times|2 times))?$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex EscapeKey = new Regex(
            @"^(?:(?:press|hit)\s+)?(?:escape|esc)$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex BackKey = new Regex(
            @"^(?:go\s+back|back\s+page|browser\s+back)$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex RefreshKey = new Regex(
            @"^(?:refresh|reload)(?:\s+(?:page|tab|this))?$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex TabKey = new Regex(
            @"^(?:(?:press|hit)\s+)?tab$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex SpaceKey = new Regex(
            @"^(?:(?:press|hit)\s+)?space(?:bar)?$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex CopyKey = new Regex(
            @"^copy(?:\s+(?:that|this|it))?$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex PasteKey = new Regex(
            @"^paste(?:\s+(?:here|that|this|it))?$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex UndoKey = new Regex(
            @"^undo(?:\s+(?:that|this|it))?$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex RedoKey = new Regex(
            @"^redo(?:\s+(?:that|this|it))?$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex SelectAllKey = new Regex(
            @"^select\s+all$",
            RegexOptions.CultureInvariant, RegexTimeout);

        private static readonly Regex NewTabKey = new Regex(
            @"^(?:open\s+)?new\s+tab$",
            RegexOptions.CultureInvariant, RegexTimeout);

        internal static int MinVoicedSamples(int rate, bool active)
        {
            return active ? rate * 2 / 10 : rate * 3 / 10;
        }

        internal static int QuietFrames(bool active)
        {
            return active ? RapidQuietFrames : NormalQuietFrames;
        }

        internal static short[][] TrimSilence(short[][] taken, double wake, Func<short[], double> levelOf)
        {
            if (taken == null || taken.Length <= 4 || levelOf == null) return taken;
            int lastLoud = taken.Length - 1;
            while (lastLoud > 0 && levelOf(taken[lastLoud]) < wake) lastLoud--;
            int keepEnd = Math.Min(taken.Length, lastLoud + 2);
            int firstLoud = 0;
            while (firstLoud < lastLoud && levelOf(taken[firstLoud]) < wake) firstLoud++;
            int keepStart = Math.Max(0, firstLoud - 1);
            int len = keepEnd - keepStart;
            if (len <= 0 || len >= taken.Length) return taken;
            short[][] trimmed = new short[len][];
            Array.Copy(taken, keepStart, trimmed, 0, len);
            return trimmed;
        }

        internal static short[] TrimFlatSilence(short[] samples, int frameSize, long energyThreshold)
        {
            if (samples == null || frameSize <= 0 || samples.Length <= frameSize * (FlatPadFrames * 2 + 1)) return samples;
            int frames = samples.Length / frameSize;
            int firstLoud = -1;
            int lastLoud = -1;
            for (int f = 0; f < frames; f++)
            {
                long energy = 0;
                int offset = f * frameSize;
                for (int i = 0; i < frameSize; i++)
                {
                    long v = samples[offset + i];
                    energy += v * v;
                }
                if (energy >= energyThreshold)
                {
                    if (firstLoud < 0) firstLoud = f;
                    lastLoud = f;
                }
            }
            if (firstLoud < 0) return samples;
            int keepStartFrame = Math.Max(0, firstLoud - FlatPadFrames);
            int keepEndFrame = Math.Min(frames, lastLoud + 1 + FlatPadFrames);
            int start = keepStartFrame * frameSize;
            int end = keepEndFrame == frames ? samples.Length : keepEndFrame * frameSize;
            int length = end - start;
            if (length <= 0 || length >= samples.Length) return samples;
            short[] trimmed = new short[length];
            Array.Copy(samples, start, trimmed, 0, length);
            return trimmed;
        }

        private static bool SafeMatch(Regex regex, string text)
        {
            try { return regex.IsMatch(text); }
            catch (RegexMatchTimeoutException) { return false; }
        }

        private static Match SafeMatchResult(Regex regex, string text)
        {
            try { return regex.Match(text); }
            catch (RegexMatchTimeoutException) { return Match.Empty; }
        }

        private static string SafeReplace(Regex regex, string text, string replacement)
        {
            try { return regex.Replace(text, replacement); }
            catch (RegexMatchTimeoutException) { return text; }
        }

        internal static string CleanUtterance(string text)
        {
            string s = SafeReplace(Spaces, text ?? "", " ").Trim();
            s = SafeReplace(LeadFillers, s, "").Trim();
            return s.TrimEnd('.', '!', '?', ',').Trim();
        }

        internal static bool MentionsCursor(string text)
        {
            return !string.IsNullOrWhiteSpace(text) && SafeMatch(CursorDeictic, text);
        }

        internal static bool LooksLikeAction(string text)
        {
            string clean = CleanUtterance(text);
            if (clean.Length == 0) return false;
            if (SafeMatch(ChatQuestion, clean) && !SafeMatch(ExplicitActionWord, clean))
                return false;
            if (TryReflex(clean) != null) return true;
            if (SafeMatch(ActionVerb, clean)) return true;
            if (MentionsCursor(clean) && clean.Length <= 48) return true;
            return false;
        }

        internal static RapidReflex TryReflex(string text)
        {
            string clean = CleanUtterance(text).ToLowerInvariant();
            if (clean.Length == 0 || clean.Length > 44) return null;

            if (SafeMatch(BurstClick, clean))
            {
                if (clean.IndexOf("enter", StringComparison.Ordinal) < 0 && clean.IndexOf("space", StringComparison.Ordinal) < 0)
                {
                    int hits;
                    try { hits = BurstWord.Matches(clean).Count; }
                    catch (RegexMatchTimeoutException) { hits = 1; }
                    if (SafeMatch(SingleHereClick, clean)) hits = 1;
                    hits = Math.Max(1, Math.Min(5, hits));
                    return new RapidReflex
                    {
                        Kind = RapidReflexKind.ClickCursor,
                        Button = "left",
                        Count = hits,
                        Label = hits > 1 ? "Click x" + hits + " here" : "Click here"
                    };
                }
            }

            if (SafeMatch(CountedClick, clean))
            {
                int count = clean.IndexOf("three", StringComparison.Ordinal) >= 0 || clean.IndexOf("3", StringComparison.Ordinal) >= 0 ? 3 : 2;
                return new RapidReflex { Kind = RapidReflexKind.ClickCursor, Button = "left", Count = count, Label = "Click x" + count + " here" };
            }

            if (SafeMatch(DoubleClick, clean))
                return new RapidReflex { Kind = RapidReflexKind.ClickCursor, Button = "double", Count = 1, Label = "Double click here" };

            if (SafeMatch(RightClick, clean))
                return new RapidReflex { Kind = RapidReflexKind.ClickCursor, Button = "right", Count = 1, Label = "Right click here" };

            Match scroll = SafeMatchResult(ScrollCommand, clean);
            if (scroll.Success)
            {
                string dir = scroll.Groups[1].Value;
                int count = 1;
                if (clean.IndexOf("way", StringComparison.Ordinal) >= 0 || clean.IndexOf("fast", StringComparison.Ordinal) >= 0) count = 3;
                string extra = scroll.Groups[2].Value;
                if (extra == dir || extra == "twice" || extra == "two times" || extra == "2 times") count = 2;
                else if (extra == "three times" || extra == "3 times") count = 3;
                return new RapidReflex
                {
                    Kind = RapidReflexKind.Scroll,
                    Direction = dir,
                    Count = count,
                    Label = "Scroll " + dir + (count > 1 ? " x" + count : "")
                };
            }

            if (SafeMatch(EnterKey, clean))
            {
                int count = clean.IndexOf("twice", StringComparison.Ordinal) >= 0 || clean.IndexOf("2", StringComparison.Ordinal) >= 0 || clean.IndexOf("two", StringComparison.Ordinal) >= 0 ? 2 : 1;
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "enter", Count = count, Label = count > 1 ? "Enter x" + count : "Press Enter" };
            }
            if (SafeMatch(EscapeKey, clean))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "escape", Count = 1, Label = "Press Esc" };
            if (SafeMatch(BackKey, clean))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "alt+left", Count = 1, Label = "Go back" };
            if (SafeMatch(RefreshKey, clean))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "f5", Count = 1, Label = "Refresh" };
            if (SafeMatch(TabKey, clean))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "tab", Count = 1, Label = "Press Tab" };
            if (SafeMatch(SpaceKey, clean))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "space", Count = 1, Label = "Press Space" };
            if (SafeMatch(CopyKey, clean))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "ctrl+c", Count = 1, Label = "Copy" };
            if (SafeMatch(PasteKey, clean))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "ctrl+v", Count = 1, Label = "Paste" };
            if (SafeMatch(UndoKey, clean))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "ctrl+z", Count = 1, Label = "Undo" };
            if (SafeMatch(RedoKey, clean))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "ctrl+y", Count = 1, Label = "Redo" };
            if (SafeMatch(SelectAllKey, clean))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "ctrl+a", Count = 1, Label = "Select all" };
            if (SafeMatch(NewTabKey, clean))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "ctrl+t", Count = 1, Label = "New tab" };

            return null;
        }

        internal static void Checks(List<string> checks)
        {
            if (QuietFrames(false) != 40 || QuietFrames(true) != 15)
                throw new Exception("RapidVoiceShared quiet frame counts drifted.");
            if (MinVoicedSamples(16000, false) != 4800 || MinVoicedSamples(16000, true) != 3200)
                throw new Exception("RapidVoiceShared min voiced samples drifted.");

            short[] quiet = new short[1600];
            short[] loud = new short[1600];
            for (int i = 0; i < loud.Length; i++) loud[i] = 8000;
            short[][] taken = { quiet, quiet, quiet, loud, loud, quiet, quiet, quiet, quiet, quiet };
            short[][] trimmed = TrimSilence(taken, 0.02, delegate(short[] s) { return s[0] > 1000 ? 0.25 : 0.0; });
            if (trimmed.Length != 4)
                throw new Exception("RapidVoiceShared TrimSilence kept wrong chunk count: " + trimmed.Length);

            int frameSize = 320;
            short[] flat = new short[30 * frameSize];
            for (int f = 10; f < 13; f++)
                for (int i = 0; i < frameSize; i++)
                    flat[f * frameSize + i] = 4000;
            long threshold = (long)frameSize * 250 * 250;
            short[] flatTrimmed = TrimFlatSilence(flat, frameSize, threshold);
            if (flatTrimmed.Length != 13 * frameSize)
                throw new Exception("RapidVoiceShared TrimFlatSilence kept wrong sample count: " + flatTrimmed.Length);

            if (CleanUtterance("Hey Capri, please click here!!") != "click here")
                throw new Exception("RapidVoiceShared CleanUtterance failed.");

            RapidReflex bang3 = TryReflex("Capri bang bang bang!");
            RapidReflex clickHere = TryReflex("click here!");
            RapidReflex dbl = TryReflex("double click here");
            RapidReflex right = TryReflex("right click it");
            RapidReflex scroll2 = TryReflex("scroll down twice");
            RapidReflex scrollWay = TryReflex("scroll way up");
            RapidReflex enter2 = TryReflex("press enter twice");
            RapidReflex back = TryReflex("go back");
            RapidReflex copy = TryReflex("copy this");
            RapidReflex newTab = TryReflex("open new tab");
            if (bang3 == null || bang3.Kind != RapidReflexKind.ClickCursor || bang3.Count != 3)
                throw new Exception("RapidVoiceShared failed bang x3.");
            if (clickHere == null || clickHere.Kind != RapidReflexKind.ClickCursor || clickHere.Count != 1)
                throw new Exception("RapidVoiceShared failed click here.");
            if (dbl == null || dbl.Button != "double" || right == null || right.Button != "right")
                throw new Exception("RapidVoiceShared failed double/right click.");
            if (scroll2 == null || scroll2.Kind != RapidReflexKind.Scroll || scroll2.Direction != "down" || scroll2.Count != 2)
                throw new Exception("RapidVoiceShared failed scroll down twice.");
            if (scrollWay == null || scrollWay.Direction != "up" || scrollWay.Count != 3)
                throw new Exception("RapidVoiceShared failed scroll way up.");
            if (enter2 == null || enter2.Keys != "enter" || enter2.Count != 2 || back == null || back.Keys != "alt+left")
                throw new Exception("RapidVoiceShared failed enter x2 or go back.");
            if (copy == null || copy.Keys != "ctrl+c" || newTab == null || newTab.Keys != "ctrl+t")
                throw new Exception("RapidVoiceShared failed copy or new tab.");
            if (TryReflex("click Dark mode") != null || TryReflex("hit enter") == null || TryReflex("hit enter").Keys != "enter")
                throw new Exception("RapidVoiceShared swallowed named target or misparsed hit enter.");
            if (!LooksLikeAction("toggle dark mode") || !LooksLikeAction("type hello here") || LooksLikeAction("how are you doing today"))
                throw new Exception("RapidVoiceShared LooksLikeAction misclassified.");
            if (!MentionsCursor("turn this off") || !MentionsCursor("type hello here") || MentionsCursor("open calculator"))
                throw new Exception("RapidVoiceShared MentionsCursor misclassified.");

            checks.Add("PASS RapidVoiceShared: VAD timings, chunk and flat PCM silence trimming, utterance cleanup, timed-Regex reflexes, cursor deictics and action intent");
        }
    }
}
