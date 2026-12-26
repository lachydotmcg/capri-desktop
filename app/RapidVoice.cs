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
    internal static class RapidVoice
    {
        internal const int NormalQuietChunks = RapidVoiceShared.NormalQuietChunks;
        internal const int RapidQuietChunks = RapidVoiceShared.RapidQuietChunks;
        internal const int NormalLoudChunks = RapidVoiceShared.NormalLoudChunks;
        internal const int RapidLoudChunks = RapidVoiceShared.RapidLoudChunks;
        internal const int NormalPrerollChunks = RapidVoiceShared.NormalPrerollChunks;
        internal const int RapidPrerollChunks = RapidVoiceShared.RapidPrerollChunks;
        internal const int NormalMinVoiced = Ears.Rate * 3 / 10;
        internal const int RapidMinVoiced = Ears.Rate * 2 / 10;

        internal static volatile bool Enabled;
        internal static volatile bool Forced;
        internal static bool Active { get { return Enabled || Forced; } }

        internal static int QuietChunks { get { return Active ? RapidQuietChunks : NormalQuietChunks; } }
        internal static int LoudChunks { get { return Active ? RapidLoudChunks : NormalLoudChunks; } }
        internal static int PrerollChunks { get { return Active ? RapidPrerollChunks : NormalPrerollChunks; } }
        internal static int MinVoicedSamples { get { return RapidVoiceShared.MinVoicedSamples(Ears.Rate, Active); } }

        // Testable hooks so deterministic smoke tests run without moving the real cursor or stealing focus.
        internal static Func<Point> CursorAtFunc = delegate { return Computer.CursorAt(); };
        internal static Func<Point, Sight> LookAtPointFunc = InspectPoint;
        internal static Func<Target, bool> DirectClickFunc = Computer.TryUiaClick;
        internal static Func<IntPtr, string, bool> DirectScrollFunc = Computer.TryUiaScroll;
        internal static Func<string, ToolArguments, Picture, string> MemberActFunc = Computer.Member;
        internal static Func<string, ToolArguments, Sight, string> DoActFunc = Computer.Do;
        internal static Func<IntPtr> FrontWindowFunc = delegate { return Computer.Front(); };

        internal static short[][] TrimSilence(short[][] taken, double wake, Func<short[], double> levelOf)
        {
            return RapidVoiceShared.TrimSilence(taken, wake, levelOf);
        }

        internal static string CleanUtterance(string text)
        {
            return RapidVoiceShared.CleanUtterance(text);
        }

        internal static bool MentionsCursor(string text)
        {
            return RapidVoiceShared.MentionsCursor(text);
        }

        internal static bool LooksLikeAction(string text)
        {
            return RapidVoiceShared.LooksLikeAction(text);
        }

        internal static RapidReflex TryReflex(string text)
        {
            return RapidVoiceShared.TryReflex(text);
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
