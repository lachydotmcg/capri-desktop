using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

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
        internal string Button;    // "left", "right", "double"
        internal string Direction; // "up", "down"
        internal string Keys;      // e.g. "enter", "escape", "alt+left", "f5"
        internal int Count = 1;
        internal string Label;
    }

    internal sealed class RapidQueuedCommand
    {
        internal string Text;
        internal double SttMs;
    }

    // Ultra-low-latency voice-to-action controller for hands-free rapid-fire commands:
    // - Tightens VAD silence cutoff (900 ms -> 300 ms) and trims trailing dead air before Parakeet STT.
    // - Keeps ears hot during transcription/execution with FIFO command queuing (zero dropped bursts).
    // - Resolves zero-ambiguity reflexes (click here / bang / scroll / keys) in ~5-35 ms while preserving
    //   all Computer.Risk and Security holds, and tags under-cursor UIA targets for Nemotron 3.5 Decision 8B.
    internal static class RapidVoice
    {
        internal const int NormalQuietChunks = 9;
        internal const int RapidQuietChunks = 3;
        internal const int NormalLoudChunks = 2;
        internal const int RapidLoudChunks = 1;
        internal const int NormalPrerollChunks = 4;
        internal const int RapidPrerollChunks = 2;
        internal const int NormalMinVoiced = Ears.Rate * 3 / 10;
        internal const int RapidMinVoiced = Ears.Rate * 2 / 10;

        internal static volatile bool Enabled;
        internal static volatile bool Forced;
        internal static bool Active { get { return Enabled || Forced; } }

        internal static int QuietChunks { get { return Active ? RapidQuietChunks : NormalQuietChunks; } }
        internal static int LoudChunks { get { return Active ? RapidLoudChunks : NormalLoudChunks; } }
        internal static int PrerollChunks { get { return Active ? RapidPrerollChunks : NormalPrerollChunks; } }
        internal static int MinVoicedSamples { get { return Active ? RapidMinVoiced : NormalMinVoiced; } }

        // Testable hooks so deterministic smoke tests run without moving the real cursor or stealing focus.
        internal static Func<Point> CursorAtFunc = delegate { return Computer.CursorAt(); };
        internal static Func<Point, Sight> LookAtPointFunc = InspectPoint;
        internal static Func<Target, bool> DirectClickFunc = Computer.TryUiaClick;
        internal static Func<IntPtr, string, bool> DirectScrollFunc = Computer.TryUiaScroll;
        internal static Func<string, ToolArguments, Picture, string> MemberActFunc = Computer.Member;
        internal static Func<string, ToolArguments, Sight, string> DoActFunc = Computer.Do;
        internal static Func<IntPtr> FrontWindowFunc = delegate { return Computer.Front(); };

        private static readonly Regex LeadFillers = new Regex(
            @"^(?:(?:hey|yo|ok|okay|alright|uh|um|please|pls|quick|quickly|now|capri)[,\s!.?]+)+",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex CursorDeictic = new Regex(
            @"\b(here|right here|over here|right there|over there|this one|that one|this button|that button|this box|that box|this toggle|that toggle|this switch|that switch|this link|that link|under (?:the |my )?(?:cursor|mouse|pointer))\b|\b(?:click|tap|hit|press|toggle|turn|switch|enable|disable|open|close|select|check|uncheck|do)\s+(?:this|that)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex ActionVerb = new Regex(
            @"^(?:please\s+|just\s+|now\s+|quick(?:ly)?\s+|go\s+)?(click|tap|hit|press|toggle|turn|switch|enable|disable|open|close|launch|start|type|write|enter|search|find|scroll|select|pick|choose|check|uncheck|submit|send|play|pause|resume|skip|next|previous|mute|unmute|louder|quieter|volume|refresh|reload|back|forward|minimize|minimise|maximize|maximise|focus|show|hide|move|drag|copy|paste|undo|redo|bang|boom|here|do\s+(?:this|that|it))\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex ChatQuestion = new Regex(
            @"^(?:what|why|how|who|when|where|do you|did you|are you|can you explain|tell me (?:a|about)|i think|i feel|bro|dude|wait what|lol|lmao|haha)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // Trims trailing silent chunks down to a single 100 ms tail before Parakeet decodes,
        // cutting audio tensor length without clipping final consonants.
        internal static short[][] TrimSilence(short[][] taken, double wake, Func<short[], double> levelOf)
        {
            if (taken == null || taken.Length <= 4 || levelOf == null) return taken;
            int lastLoud = taken.Length - 1;
            while (lastLoud > 0 && levelOf(taken[lastLoud]) < wake) lastLoud--;
            int keepEnd = Math.Min(taken.Length, lastLoud + 2); // keep 1 trailing 100 ms chunk of natural tail
            int firstLoud = 0;
            while (firstLoud < lastLoud && levelOf(taken[firstLoud]) < wake) firstLoud++;
            int keepStart = Math.Max(0, firstLoud - 1); // keep 1 leading 100 ms chunk of natural attack
            int len = keepEnd - keepStart;
            if (len <= 0 || len >= taken.Length) return taken;
            short[][] trimmed = new short[len][];
            Array.Copy(taken, keepStart, trimmed, 0, len);
            return trimmed;
        }

        internal static string CleanUtterance(string text)
        {
            string s = Regex.Replace(text ?? "", @"\s+", " ").Trim();
            s = LeadFillers.Replace(s, "").Trim();
            return s.TrimEnd('.', '!', '?', ',').Trim();
        }

        internal static bool MentionsCursor(string text)
        {
            return !string.IsNullOrWhiteSpace(text) && CursorDeictic.IsMatch(text);
        }

        // Fast zero-LLM action intent classifier for rapid voice mode.
        // Returns true for imperative desktop commands and false for casual conversation/questions.
        internal static bool LooksLikeAction(string text)
        {
            string clean = CleanUtterance(text);
            if (clean.Length == 0) return false;
            if (ChatQuestion.IsMatch(clean) && !Regex.IsMatch(clean, @"\b(click|toggle|press|open|type|scroll|search)\b", RegexOptions.IgnoreCase))
                return false;
            if (TryReflex(clean) != null) return true;
            if (ActionVerb.IsMatch(clean)) return true;
            if (MentionsCursor(clean) && clean.Length <= 48) return true;
            return false;
        }

        // Parses unmistakable zero-ambiguity reflexes so rapid barked shouts ("click here!", "bang bang!",
        // "scroll down!", "enter!", "go back!") execute in ~5-35 ms with zero LLM wait.
        internal static RapidReflex TryReflex(string text)
        {
            string clean = CleanUtterance(text).ToLowerInvariant();
            if (clean.Length == 0 || clean.Length > 44) return null;

            // 1. Repeated burst clicks ("bang bang bang", "click click", "here here here", "click here twice")
            if (Regex.IsMatch(clean, @"^(?:(?:bang|boom|click|tap|hit|here)(?:\s+(?:here|it|that|this))?[\s,]*){1,5}$"))
            {
                // Avoid hijacking "hit enter" / "hit space" (handled below)
                if (clean.IndexOf("enter", StringComparison.Ordinal) < 0 && clean.IndexOf("space", StringComparison.Ordinal) < 0)
                {
                    int hits = Regex.Matches(clean, @"\b(?:bang|boom|click|tap|hit|here)\b").Count;
                    // "click here" is 1 click (not 2: click + here)
                    if (Regex.IsMatch(clean, @"^(?:click|tap|hit)\s+(?:here|it|that|this)$")) hits = 1;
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

            if (Regex.IsMatch(clean, @"^(?:left\s+)?click(?:\s+(?:here|it|that|this))?\s+(twice|two times|2 times|three times|3 times)$"))
            {
                int count = clean.IndexOf("three", StringComparison.Ordinal) >= 0 || clean.IndexOf("3", StringComparison.Ordinal) >= 0 ? 3 : 2;
                return new RapidReflex { Kind = RapidReflexKind.ClickCursor, Button = "left", Count = count, Label = "Click x" + count + " here" };
            }

            if (Regex.IsMatch(clean, @"^double\s+click(?:\s+(?:here|it|that|this))?$"))
                return new RapidReflex { Kind = RapidReflexKind.ClickCursor, Button = "double", Count = 1, Label = "Double click here" };

            if (Regex.IsMatch(clean, @"^right\s+click(?:\s+(?:here|it|that|this))?$"))
                return new RapidReflex { Kind = RapidReflexKind.ClickCursor, Button = "right", Count = 1, Label = "Right click here" };

            // 2. Scroll reflexes ("scroll down", "scroll up", "scroll down down", "scroll way down", "page down")
            Match scroll = Regex.Match(clean, @"^(?:scroll|page)(?:\s+(?:way|fast|all the way))?\s+(up|down)(?:\s+(up|down|twice|two times|2 times|three times|3 times))?$");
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

            // 3. Safe instant keyboard reflexes
            if (Regex.IsMatch(clean, @"^(?:(?:press|hit)\s+)?enter(?:\s+(twice|two times|2 times))?$"))
            {
                int count = clean.IndexOf("twice", StringComparison.Ordinal) >= 0 || clean.IndexOf("2", StringComparison.Ordinal) >= 0 || clean.IndexOf("two", StringComparison.Ordinal) >= 0 ? 2 : 1;
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "enter", Count = count, Label = count > 1 ? "Enter x" + count : "Press Enter" };
            }
            if (Regex.IsMatch(clean, @"^(?:(?:press|hit)\s+)?(?:escape|esc)$"))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "escape", Count = 1, Label = "Press Esc" };
            if (Regex.IsMatch(clean, @"^(?:go\s+back|back\s+page|browser\s+back)$"))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "alt+left", Count = 1, Label = "Go back" };
            if (Regex.IsMatch(clean, @"^(?:refresh|reload)(?:\s+(?:page|tab|this))?$"))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "f5", Count = 1, Label = "Refresh" };
            if (Regex.IsMatch(clean, @"^(?:(?:press|hit)\s+)?tab$"))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "tab", Count = 1, Label = "Press Tab" };
            if (Regex.IsMatch(clean, @"^(?:(?:press|hit)\s+)?space(?:bar)?$"))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "space", Count = 1, Label = "Press Space" };
            if (Regex.IsMatch(clean, @"^copy(?:\s+(?:that|this|it))?$"))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "ctrl+c", Count = 1, Label = "Copy" };
            if (Regex.IsMatch(clean, @"^paste(?:\s+(?:here|that|this|it))?$"))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "ctrl+v", Count = 1, Label = "Paste" };
            if (Regex.IsMatch(clean, @"^undo(?:\s+(?:that|this|it))?$"))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "ctrl+z", Count = 1, Label = "Undo" };
            if (Regex.IsMatch(clean, @"^redo(?:\s+(?:that|this|it))?$"))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "ctrl+y", Count = 1, Label = "Redo" };
            if (Regex.IsMatch(clean, @"^select\s+all$"))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "ctrl+a", Count = 1, Label = "Select all" };
            if (Regex.IsMatch(clean, @"^(?:open\s+)?new\s+tab$"))
                return new RapidReflex { Kind = RapidReflexKind.Key, Keys = "ctrl+t", Count = 1, Label = "New tab" };

            return null;
        }

        // Tags whichever Target in sight contains the current mouse cursor (smallest enclosing hit box)
        // so DecisionBrain can resolve "click here", "turn this off", or "type X here" accurately.
        internal static Target TagCursorTarget(Sight sight, Point cursor)
        {
            if (sight == null || sight.Targets == null || sight.Targets.Count == 0) return null;
            Target best = null;
            long bestArea = long.MaxValue;
            foreach (Target t in sight.Targets)
            {
                if (t == null) continue;
                t.UnderCursor = false;
                if (!t.Box.Contains(cursor)) continue;
                long area = (long)Math.Max(1, t.Box.Width) * Math.Max(1, t.Box.Height);
                if (area < bestArea) { bestArea = area; best = t; }
            }
            if (best != null) best.UnderCursor = true;
            return best;
        }

        // Fast single-point UIA inspection for cursor-reflex safety checks (never scans the whole desktop tree!).
        private static Sight InspectPoint(Point at)
        {
            try
            {
                IntPtr win = Computer.WindowAt(at);
                Sight sight = new Sight { Window = win, Bounds = new Rectangle(at.X - 40, at.Y - 20, 80, 40) };
                AutomationElement el = AutomationElement.FromPoint(new System.Windows.Point(at.X, at.Y));
                if (el != null)
                {
                    AutomationElement.AutomationElementInformation cur = el.Current;
                    System.Windows.Rect r = cur.BoundingRectangle;
                    Rectangle box = r.IsEmpty ? new Rectangle(at.X - 10, at.Y - 10, 20, 20)
                        : Rectangle.FromLTRB((int)r.Left, (int)r.Top, (int)r.Right, (int)r.Bottom);
                    string role = cur.ControlType == ControlType.Edit || cur.ControlType == ControlType.Document ? "box"
                        : cur.ControlType == ControlType.CheckBox ? "checkbox"
                        : cur.ControlType == ControlType.Hyperlink ? "link"
                        : cur.ControlType == ControlType.TabItem ? "tab"
                        : cur.ControlType == ControlType.MenuItem ? "menu item"
                        : "button";
                    sight.Targets.Add(new Target
                    {
                        Number = 1,
                        Role = role,
                        Name = (cur.Name ?? "").Trim(),
                        Box = box,
                        Secret = cur.IsPassword,
                        Focused = cur.HasKeyboardFocus,
                        UnderCursor = true,
                        Element = el
                    });
                }
                return sight;
            }
            catch (Exception) { return null; }
        }

        // Executes a parsed RapidReflex while enforcing Security.Mouse, Computer.AboveHer, and Computer.Risk holds.
        internal static string ExecuteReflex(RapidReflex reflex, out bool held, out bool directUia, out double execMs)
        {
            held = false;
            directUia = false;
            execMs = 0;
            if (reflex == null) return "Nothing to run.";
            if (!Security.On(Security.Mouse))
            {
                held = true;
                return Security.Gate("use_computer", new ToolArguments { Task = reflex.Label }) ?? "Mouse and keyboard control is turned off under Security.";
            }

            Stopwatch sw = Stopwatch.StartNew();
            Computer.Arm();

            if (reflex.Kind == RapidReflexKind.ClickCursor)
            {
                Point at = CursorAtFunc();
                Sight sight = LookAtPointFunc(at);
                if (sight != null && sight.Window != IntPtr.Zero && Computer.AboveHer(sight.Window))
                {
                    sw.Stop(); execMs = sw.Elapsed.TotalMilliseconds;
                    return Computer.AdminWindow;
                }
                Target target = sight != null && sight.Targets.Count > 0 ? sight.Targets[0] : null;
                if (target != null)
                {
                    ToolArguments riskArgs = new ToolArguments { Target = target.Number.ToString(CultureInfo.InvariantCulture) };
                    string danger = Computer.Risk("click", riskArgs, sight, false);
                    if (danger != null && !Security.On(Security.Unasked))
                    {
                        held = true;
                        sw.Stop(); execMs = sw.Elapsed.TotalMilliseconds;
                        return Computer.Question("click", riskArgs, sight);
                    }
                }

                string targetName = target != null && !string.IsNullOrEmpty(target.Name) ? Voice.Quote(target.Name) : "here";
                if (reflex.Button == "left" && target != null)
                {
                    bool allDirect = true;
                    for (int i = 0; i < reflex.Count; i++)
                    {
                        if (!DirectClickFunc(target)) { allDirect = false; break; }
                        if (i + 1 < reflex.Count) Thread.Sleep(25);
                    }
                    if (allDirect)
                    {
                        directUia = true;
                        sw.Stop(); execMs = sw.Elapsed.TotalMilliseconds;
                        return reflex.Count > 1 ? "Clicked " + targetName + " " + reflex.Count + " times." : "Clicked " + targetName + ".";
                    }
                }

                string memberName = reflex.Button == "right" ? "right_click" : reflex.Button == "double" ? "double_click" : "left_click";
                Picture pic = new Picture { Size = new Size(Math.Max(at.X + 40, 1920), Math.Max(at.Y + 40, 1080)), Area = new Rectangle(0, 0, Math.Max(at.X + 40, 1920), Math.Max(at.Y + 40, 1080)), Sight = sight };
                ToolArguments clickArgs = new ToolArguments { Coordinate = new double[] { at.X, at.Y } };
                string result = "Clicked.";
                for (int i = 0; i < reflex.Count; i++)
                {
                    result = MemberActFunc(memberName, clickArgs, pic);
                    if (Computer.Interrupted) break;
                    if (i + 1 < reflex.Count) Thread.Sleep(25);
                }
                sw.Stop(); execMs = sw.Elapsed.TotalMilliseconds;
                return target != null && !string.IsNullOrEmpty(target.Name)
                    ? (reflex.Count > 1 ? "Clicked " + targetName + " " + reflex.Count + " times." : "Clicked " + targetName + ".")
                    : result;
            }

            if (reflex.Kind == RapidReflexKind.Scroll)
            {
                IntPtr front = FrontWindowFunc();
                if (front != IntPtr.Zero && Computer.AboveHer(front))
                {
                    sw.Stop(); execMs = sw.Elapsed.TotalMilliseconds;
                    return Computer.AdminWindow;
                }
                bool usedDirect = false;
                if (front != IntPtr.Zero)
                {
                    usedDirect = true;
                    for (int i = 0; i < reflex.Count; i++)
                    {
                        if (!DirectScrollFunc(front, reflex.Direction)) { usedDirect = false; break; }
                        if (i + 1 < reflex.Count) Thread.Sleep(15);
                    }
                }
                if (usedDirect)
                {
                    directUia = true;
                    sw.Stop(); execMs = sw.Elapsed.TotalMilliseconds;
                    return "Scrolled " + reflex.Direction + (reflex.Count > 1 ? " " + reflex.Count + " times." : ".");
                }
                Sight s = front != IntPtr.Zero ? new Sight { Window = front } : null;
                ToolArguments scrollArgs = new ToolArguments { Direction = reflex.Direction };
                for (int i = 0; i < reflex.Count; i++)
                {
                    DoActFunc("scroll", scrollArgs, s);
                    if (Computer.Interrupted) break;
                }
                sw.Stop(); execMs = sw.Elapsed.TotalMilliseconds;
                return "Scrolled " + reflex.Direction + (reflex.Count > 1 ? " " + reflex.Count + " times." : ".");
            }

            if (reflex.Kind == RapidReflexKind.Key)
            {
                IntPtr front = FrontWindowFunc();
                if (front != IntPtr.Zero && Computer.AboveHer(front))
                {
                    sw.Stop(); execMs = sw.Elapsed.TotalMilliseconds;
                    return Computer.AdminWindow;
                }
                string res = MemberActFunc("key", new ToolArguments { Text = reflex.Keys, Repeat = reflex.Count }, null);
                sw.Stop(); execMs = sw.Elapsed.TotalMilliseconds;
                return res;
            }

            sw.Stop();
            execMs = sw.Elapsed.TotalMilliseconds;
            return "Done.";
        }

        internal static void Smoke(List<string> checks, string folder)
        {
            bool enabledWas = Enabled;
            bool forcedWas = Forced;
            Func<Point> cursorWas = CursorAtFunc;
            Func<Point, Sight> lookWas = LookAtPointFunc;
            Func<Target, bool> clickWas = DirectClickFunc;
            Func<IntPtr, string, bool> scrollWas = DirectScrollFunc;
            Func<string, ToolArguments, Picture, string> memberWas = MemberActFunc;
            Func<string, ToolArguments, Sight, string> doWas = DoActFunc;
            Func<IntPtr> frontWas = FrontWindowFunc;
            int presetWas = Security.Preset;
            bool mouseWas = Security.On(Security.Mouse);
            try
            {
                // 1. VAD timing toggle: off preserves defaults, on tightens cutoff to 300 ms and trims dead air.
                Enabled = false; Forced = false;
                if (QuietChunks != 9 || LoudChunks != 2 || PrerollChunks != 4 || MinVoicedSamples != Ears.Rate * 3 / 10)
                    throw new Exception("RapidVoice off changed default VAD timings.");
                Enabled = true;
                if (QuietChunks != 3 || LoudChunks != 1 || PrerollChunks != 2 || MinVoicedSamples != Ears.Rate * 2 / 10)
                    throw new Exception("RapidVoice on did not tighten VAD timings.");

                short[] quietChunk = new short[Ears.Chunk];
                short[] loudChunk = new short[Ears.Chunk];
                for (int i = 0; i < loudChunk.Length; i++) loudChunk[i] = 8000;
                short[][] raw = { quietChunk, quietChunk, quietChunk, loudChunk, loudChunk, quietChunk, quietChunk, quietChunk, quietChunk, quietChunk };
                short[][] trimmed = TrimSilence(raw, 0.02, delegate(short[] s) { return s[0] > 1000 ? 0.25 : 0.0; });
                if (trimmed.Length != 4)
                    throw new Exception("TrimSilence kept wrong chunk count: " + trimmed.Length);

                // 2. Reflex parsing & action classification (positive & negative).
                RapidReflex bang3 = TryReflex("Capri bang bang bang!");
                if (bang3 == null || bang3.Kind != RapidReflexKind.ClickCursor || bang3.Count != 3)
                    throw new Exception("TryReflex failed to parse 'bang bang bang'.");
                RapidReflex clickHere = TryReflex("click here!");
                if (clickHere == null || clickHere.Kind != RapidReflexKind.ClickCursor || clickHere.Count != 1)
                    throw new Exception("TryReflex failed to parse 'click here'.");
                RapidReflex scroll2 = TryReflex("scroll down twice");
                if (scroll2 == null || scroll2.Kind != RapidReflexKind.Scroll || scroll2.Direction != "down" || scroll2.Count != 2)
                    throw new Exception("TryReflex failed to parse 'scroll down twice'.");
                RapidReflex back = TryReflex("go back");
                if (back == null || back.Kind != RapidReflexKind.Key || back.Keys != "alt+left")
                    throw new Exception("TryReflex failed to parse 'go back'.");
                if (TryReflex("click Dark mode") != null)
                    throw new Exception("TryReflex wrongly swallowed named target 'click Dark mode'.");
                if (!LooksLikeAction("toggle dark mode") || !LooksLikeAction("type hello here") || LooksLikeAction("how are you doing today"))
                    throw new Exception("LooksLikeAction misclassified command vs chat.");
                if (!MentionsCursor("turn this off") || !MentionsCursor("type hello here") || MentionsCursor("open calculator"))
                    throw new Exception("MentionsCursor misclassified cursor deictic.");

                // 3. Under-cursor target tagging picks smallest enclosing control box.
                Sight cursorSight = new Sight { Window = new IntPtr(88), Title = "Demo", Program = "Demo" };
                Target outer = new Target { Number = 1, Role = "button", Name = "Panel", Box = new Rectangle(0, 0, 500, 500) };
                Target inner = new Target { Number = 2, Role = "checkbox", Name = "Dark mode", Box = new Rectangle(100, 100, 80, 30) };
                cursorSight.Targets.Add(outer);
                cursorSight.Targets.Add(inner);
                Target hit = TagCursorTarget(cursorSight, new Point(120, 115));
                if (hit != inner || !inner.UnderCursor || outer.UnderCursor)
                    throw new Exception("TagCursorTarget did not pick smallest enclosing control.");

                // 4. Reflex execution uses direct UIA click & STILL enforces Computer.Risk holds on risky buttons!
                Security.Pick(Security.Trusted);
                int directClicks = 0, directScrolls = 0;
                CursorAtFunc = delegate { return new Point(120, 115); };
                LookAtPointFunc = delegate
                {
                    Sight s = new Sight { Window = new IntPtr(88), Title = "Demo", Program = "Demo" };
                    s.Targets.Add(new Target { Number = 1, Role = "button", Name = "Play", Box = new Rectangle(100, 100, 80, 30) });
                    return s;
                };
                DirectClickFunc = delegate { directClicks++; return true; };
                DirectScrollFunc = delegate(IntPtr w, string d) { directScrolls++; return true; };
                FrontWindowFunc = delegate { return new IntPtr(88); };

                bool held; bool uia; double ms;
                string safeOut = ExecuteReflex(bang3, out held, out uia, out ms);
                if (held || !uia || directClicks != 3 || safeOut.IndexOf("Play", StringComparison.Ordinal) < 0)
                    throw new Exception("Safe bang x3 reflex failed: held=" + held + " uia=" + uia + " clicks=" + directClicks + " out=" + safeOut);

                string scrollOut = ExecuteReflex(scroll2, out held, out uia, out ms);
                if (held || !uia || directScrolls != 2)
                    throw new Exception("Scroll x2 reflex failed: held=" + held + " uia=" + uia + " scrolls=" + directScrolls + " out=" + scrollOut);

                // Risky button under cursor ("Delete Account") MUST hold and NEVER click!
                LookAtPointFunc = delegate
                {
                    Sight s = new Sight { Window = new IntPtr(88), Title = "Demo", Program = "Demo" };
                    s.Targets.Add(new Target { Number = 1, Role = "button", Name = "Delete Account", Box = new Rectangle(100, 100, 120, 30) });
                    return s;
                };
                int beforeRisky = directClicks;
                string riskyOut = ExecuteReflex(clickHere, out held, out uia, out ms);
                if (!held || directClicks != beforeRisky || riskyOut.IndexOf("Delete Account", StringComparison.OrdinalIgnoreCase) < 0)
                    throw new Exception("RapidVoice reflex failed to hold risky click under cursor: held=" + held + " clicks=" + (directClicks - beforeRisky) + " out=" + riskyOut);

                // 5. SpeedrunHud voice telemetry render check (single + parallel with STT ms + queue badge).
                string hudDir = System.IO.Path.Combine(folder, "rapid-voice-hud");
                SpeedrunSnapshot voiceSnap = new SpeedrunSnapshot
                {
                    Badge = "RAPID VOICE · NEMOTRON 8B",
                    VoiceHeard = "toggle dark mode right here",
                    VoiceSttMs = 124,
                    QueuedCount = 2,
                    ElapsedMs = 642,
                    AvgDecisionMs = 492,
                    TotalSteps = 1,
                    Running = true
                };
                voiceSnap.Lanes.Add(new SpeedrunLaneSnapshot { Label = "Settings", Action = "Clicked Dark mode", State = SpeedrunLaneState.Done, ElapsedMs = 642, LastDecisionMs = 492, Steps = 1, DirectUia = true });
                SpeedrunHud.Shot(voiceSnap, 1f, System.IO.Path.Combine(hudDir, "rapid-voice-running.png"));
                SpeedrunHud.Shot(voiceSnap, 1.5f, System.IO.Path.Combine(hudDir, "rapid-voice-150.png"));

                SpeedrunSnapshot reflexSnap = new SpeedrunSnapshot
                {
                    Badge = "RAPID VOICE · REFLEX",
                    VoiceHeard = "bang bang bang!",
                    VoiceSttMs = 118,
                    ReflexMs = 16,
                    ElapsedMs = 134,
                    TotalSteps = 3,
                    Running = false,
                    AllDone = true
                };
                reflexSnap.Lanes.Add(new SpeedrunLaneSnapshot { Label = "Reflex", Action = "Clicked \"Play\" 3 times.", State = SpeedrunLaneState.Done, ElapsedMs = 134, Steps = 3, DirectUia = true });
                SpeedrunHud.Shot(reflexSnap, 1f, System.IO.Path.Combine(hudDir, "rapid-voice-reflex-done.png"));
            }
            finally
            {
                Enabled = enabledWas;
                Forced = forcedWas;
                CursorAtFunc = cursorWas;
                LookAtPointFunc = lookWas;
                DirectClickFunc = clickWas;
                DirectScrollFunc = scrollWas;
                MemberActFunc = memberWas;
                DoActFunc = doWas;
                FrontWindowFunc = frontWas;
                if (presetWas >= Security.Lockdown && presetWas <= Security.Blackwall) Security.Pick(presetWas);
                else Security.Set(Security.Mouse, mouseWas);
            }
            checks.Add("PASS rapid voice: 300 ms VAD cutoff + trailing silence trim, burst/cursor/scroll/key reflexes, under-cursor UIA tagging, risky-click holds preserved, and live voice HUD render");
        }
    }
}
