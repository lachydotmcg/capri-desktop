using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class ParallelLane
    {
        internal string Label;
        internal string Task;
        internal IntPtr Window;
        internal string Kind; // "uia", "open_website", "open_app"
    }

    internal sealed class ParallelLaneResult
    {
        internal string Label;
        internal string Task;
        internal string Outcome; // "done", "waiting", "stopped", "failed"
        internal string Summary;
        internal double ElapsedMs;
        internal double AvgDecisionMs;
        internal int Steps;
        internal int DirectUiaSteps;
        internal long StartedTick;
        internal long EndedTick;
    }

    internal sealed class ParallelResult
    {
        internal readonly List<ParallelLaneResult> Lanes = new List<ParallelLaneResult>();
        internal double TotalMs;
        internal int TotalSteps;
        internal double AvgDecisionMs;
        internal bool AllSucceeded;
        internal string Summary;
    }

    // Runs 2 to 4 desktop tasks simultaneously across separate windows using focus-free Windows UIA
    // (InvokePattern, TogglePattern, SelectionItemPattern, ValuePattern, ScrollPattern) driven by DecisionBrain.
    // Falls back to a short serialized mouse lock only if a specific control refuses direct UIA patterns.
    internal static class ParallelHands
    {
        private static readonly object mouseFallbackGate = new object();

        // Test hooks so deterministic smoke tests can run without stealing focus or touching user windows.
        internal static Func<IntPtr, Sight> LookWindowFunc = Computer.LookWindow;
        internal static Func<Target, bool> DirectClickFunc = Computer.TryUiaClick;
        internal static Func<Target, string, bool, bool> DirectTypeFunc = Computer.TryUiaType;
        internal static Func<IntPtr, string, bool> DirectScrollFunc = Computer.TryUiaScroll;
        internal static Func<string, ToolArguments, Sight, string> FallbackActFunc = Computer.Do;

        // Splits an explicitly parallel multi-task user request into 2..4 concrete parallel lanes.
        // Returns null for ordinary single-task requests so normal jobs never change behaviour.
        internal static List<ParallelLane> TrySplit(string request)
        {
            if (string.IsNullOrWhiteSpace(request)) return null;
            string text = request.Trim();
            bool explicitParallel = Regex.IsMatch(text, @"\b(in parallel|at the same time|simultaneously|all at once|parallel tasks?)\b", RegexOptions.IgnoreCase);
            bool hasPipe = text.IndexOf(" | ", StringComparison.Ordinal) >= 0;
            bool hasSemi = text.IndexOf(';') >= 0;
            if (!explicitParallel && !hasPipe) return null;

            string cleaned = Regex.Replace(text, @"^(?:please\s+)?(?:run|do|execute)?\s*(?:these\s+)?(?:tasks?\s+)?(?:in parallel|at the same time|simultaneously|all at once)\s*[:,-]?\s*", "", RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"\s*(?:,?\s*(?:in parallel|at the same time|simultaneously|all at once))[.!?]*$", "", RegexOptions.IgnoreCase).Trim();

            string[] parts;
            if (hasPipe) parts = Regex.Split(cleaned, @"\s*\|\s*");
            else if (hasSemi) parts = Regex.Split(cleaned, @"\s*;\s*");
            else parts = Regex.Split(cleaned, @"\s*,\s*(?:and\s+)?|\s+\band\b\s+(?=(?:open|click|toggle|turn|type|search|press|scroll|calculate|set|check|enable|disable|write|switch)\b)", RegexOptions.IgnoreCase);

            List<ParallelLane> lanes = new List<ParallelLane>();
            for (int i = 0; i < parts.Length && lanes.Count < 4; i++)
            {
                string item = parts[i].Trim().TrimEnd('.', '!', '?');
                if (item.Length < 4) continue;
                lanes.Add(new ParallelLane
                {
                    Task = item,
                    Label = GuessLabel(item, lanes.Count + 1),
                    Kind = "uia"
                });
            }
            return lanes.Count >= 2 ? lanes : null;
        }

        private static string GuessLabel(string task, int index)
        {
            Match m = Regex.Match(task ?? "", @"\b(?:in|on|open)\s+([A-Z][A-Za-z0-9._-]+(?:\s+[A-Z][A-Za-z0-9._-]+)?)\b");
            if (m.Success) return m.Groups[1].Value;
            string[] known = { "Settings", "Notepad", "Calculator", "Discord", "Chrome", "Edge", "Firefox", "Spotify", "YouTube", "Terminal", "Paint", "VS Code", "Code" };
            foreach (string k in known)
                if ((task ?? "").IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return k;
            return "Lane " + index;
        }

        // Assigns each lane a distinct visible top-level window HWND by matching task/label keywords
        // against open windows, so parallel lanes never collide on the same window.
        internal static void MatchWindows(List<ParallelLane> lanes, IList<OpenWindow> open)
        {
            if (lanes == null || open == null || open.Count == 0) return;
            HashSet<IntPtr> claimed = new HashSet<IntPtr>();
            foreach (ParallelLane lane in lanes)
                if (lane.Window != IntPtr.Zero) claimed.Add(lane.Window);

            foreach (ParallelLane lane in lanes)
            {
                if (lane.Window != IntPtr.Zero) continue;
                string hayTask = ((lane.Label ?? "") + " " + (lane.Task ?? "")).ToLowerInvariant();
                OpenWindow best = null;
                int bestScore = 0;
                foreach (OpenWindow w in open)
                {
                    if (w == null || w.Handle == IntPtr.Zero || claimed.Contains(w.Handle)) continue;
                    string title = (w.Title ?? "").ToLowerInvariant();
                    string prog = (w.Program ?? "").ToLowerInvariant();
                    int score = 0;
                    if (prog.Length >= 3 && hayTask.IndexOf(prog, StringComparison.Ordinal) >= 0) score += 50;
                    foreach (Match tok in Regex.Matches(hayTask, @"[a-z0-9]{3,}"))
                    {
                        string word = tok.Value;
                        if (word == "the" || word == "and" || word == "for" || word == "into" || word == "click" || word == "type" || word == "toggle" || word == "turn" || word == "open") continue;
                        if (title.IndexOf(word, StringComparison.Ordinal) >= 0) score += 20;
                        if (prog.IndexOf(word, StringComparison.Ordinal) >= 0) score += 30;
                    }
                    if (score > bestScore) { bestScore = score; best = w; }
                }
                if (best != null)
                {
                    lane.Window = best.Handle;
                    claimed.Add(best.Handle);
                    if (string.IsNullOrEmpty(lane.Label) || lane.Label.StartsWith("Lane ", StringComparison.Ordinal))
                        lane.Label = !string.IsNullOrEmpty(best.Program) ? best.Program : best.Title;
                }
            }
        }

        // Executes all lanes concurrently on dedicated worker threads while driving SpeedrunHud in real time.
        internal static ParallelResult Run(List<ParallelLane> lanes, DecisionBrain decisionBrain, int maxStepsPerLane = 6)
        {
            ParallelResult output = new ParallelResult();
            if (lanes == null || lanes.Count == 0)
            {
                output.Summary = "No parallel tasks to run.";
                return output;
            }
            if (decisionBrain == null || !decisionBrain.Enabled)
            {
                output.Summary = "Enable Fast decision model under Settings > BRAIN to run parallel lanes.";
                return output;
            }

            List<string> hudLabels = new List<string>();
            for (int i = 0; i < lanes.Count; i++) hudLabels.Add(lanes[i].Label ?? ("Lane " + (i + 1)));
            string backendTag = decisionBrain.Mode == DecisionBrain.ModeNvidia ? "NVIDIA"
                : (decisionBrain.Mode == DecisionBrain.ModeLuna || (decisionBrain.Mode == DecisionBrain.ModeAuto && string.Equals(decisionBrain.LastBackend, "luna", StringComparison.Ordinal))) ? "LUNA DECISIONS"
                : "NEMOTRON 8B";
            SpeedrunHud.StartParallel(hudLabels, backendTag);
            Computer.Arm();

            ParallelLaneResult[] results = new ParallelLaneResult[lanes.Count];
            Thread[] workers = new Thread[lanes.Count];
            Stopwatch totalClock = Stopwatch.StartNew();

            for (int i = 0; i < lanes.Count; i++)
            {
                int idx = i;
                ParallelLane lane = lanes[i];
                Thread worker = new Thread(delegate()
                {
                    try { results[idx] = RunSingleLane(idx, lane, decisionBrain, maxStepsPerLane); }
                    catch (Exception error)
                    {
                        results[idx] = new ParallelLaneResult
                        {
                            Label = lane.Label,
                            Task = lane.Task,
                            Outcome = "failed",
                            Summary = error.Message
                        };
                        SpeedrunHud.FinishLane(idx, SpeedrunLaneState.Failed, error.Message);
                    }
                });
                worker.IsBackground = true;
                worker.Name = "Capri parallel lane " + (idx + 1);
                workers[idx] = worker;
                worker.Start();
            }

            for (int i = 0; i < workers.Length; i++) workers[i].Join();
            totalClock.Stop();

            double decisionSum = 0;
            int decisionCount = 0;
            int succeeded = 0;
            for (int i = 0; i < results.Length; i++)
            {
                ParallelLaneResult r = results[i] ?? new ParallelLaneResult { Label = lanes[i].Label, Outcome = "failed", Summary = "No result." };
                output.Lanes.Add(r);
                output.TotalSteps += r.Steps;
                if (r.AvgDecisionMs > 0 && r.Steps > 0) { decisionSum += r.AvgDecisionMs * r.Steps; decisionCount += r.Steps; }
                if (r.Outcome == "done") succeeded++;
            }
            output.TotalMs = totalClock.Elapsed.TotalMilliseconds;
            output.AvgDecisionMs = decisionCount > 0 ? decisionSum / decisionCount : 0;
            output.AllSucceeded = succeeded == lanes.Count;
            output.Summary = "Parallel " + succeeded + "/" + lanes.Count + " done in "
                + SpeedrunHud.FormatSeconds(output.TotalMs) + " (" + output.TotalSteps + " actions"
                + (output.AvgDecisionMs > 0 ? ", avg " + ((int)Math.Round(output.AvgDecisionMs)).ToString(CultureInfo.InvariantCulture) + " ms" : "") + ").";

            SpeedrunHud.FinishAll(output.Summary);
            return output;
        }

        private static ParallelLaneResult RunSingleLane(int index, ParallelLane lane, DecisionBrain decisionBrain, int maxSteps)
        {
            Stopwatch sw = Stopwatch.StartNew();
            ParallelLaneResult res = new ParallelLaneResult
            {
                Label = lane.Label ?? ("Lane " + (index + 1)),
                Task = lane.Task,
                StartedTick = Stopwatch.GetTimestamp()
            };

            if (lane.Window == IntPtr.Zero)
            {
                res.Outcome = "failed";
                res.Summary = "No matching window open for " + res.Label + ".";
                res.ElapsedMs = sw.Elapsed.TotalMilliseconds;
                res.EndedTick = Stopwatch.GetTimestamp();
                SpeedrunHud.FinishLane(index, SpeedrunLaneState.Failed, res.Summary);
                return res;
            }

            List<string> steps = new List<string>();
            string lastPrint = null;
            int still = 0;
            double decisionTotal = 0;
            int decisionN = 0;

            for (int turn = 0; turn < maxSteps; turn++)
            {
                if (Computer.Interrupted)
                {
                    res.Outcome = "stopped";
                    res.Summary = Computer.Escaped;
                    SpeedrunHud.FinishLane(index, SpeedrunLaneState.Failed, "Stopped (Esc)");
                    break;
                }

                Sight sight = LookWindowFunc(lane.Window);
                if (sight == null || sight.Targets.Count == 0)
                {
                    res.Outcome = steps.Count > 0 ? "done" : "failed";
                    res.Summary = steps.Count > 0 ? string.Join("; ", steps.ToArray()) : "Couldn't read controls in " + res.Label + ".";
                    SpeedrunHud.FinishLane(index, res.Outcome == "done" ? SpeedrunLaneState.Done : SpeedrunLaneState.Failed, res.Summary);
                    break;
                }

                string print = Computer.Print(sight);
                if (lastPrint != null && print == lastPrint) still++; else still = 0;
                lastPrint = print;

                DecisionStep step = decisionBrain.DecideComputerStep(lane.Task, steps, sight, still, "");
                if (step == null)
                {
                    res.Outcome = steps.Count > 0 ? "done" : "failed";
                    res.Summary = steps.Count > 0 ? string.Join("; ", steps.ToArray()) : "Needs main brain.";
                    SpeedrunHud.FinishLane(index, res.Outcome == "done" ? SpeedrunLaneState.Done : SpeedrunLaneState.Held, res.Summary);
                    break;
                }
                if (step.LatencyMs > 0) { decisionTotal += step.LatencyMs; decisionN++; }

                if (step.Tool == "done")
                {
                    res.Outcome = "done";
                    res.Summary = steps.Count > 0 ? string.Join("; ", steps.ToArray()) : "Done.";
                    SpeedrunHud.FinishLane(index, SpeedrunLaneState.Done, res.Summary);
                    break;
                }

                // Enforce the exact same hard-coded Computer.Risk + Security guard as single-window jobs!
                string danger = Computer.Risk(step.Tool, step.Args, sight, false);
                if (danger != null && !Security.On(Security.Unasked))
                {
                    res.Outcome = "waiting";
                    res.Summary = Computer.Question(step.Tool, step.Args, sight);
                    SpeedrunHud.FinishLane(index, SpeedrunLaneState.Held, "Held: " + danger);
                    break;
                }

                Target target = sight.Find(step.Args != null ? step.Args.Target : null);
                bool usedDirect = false;
                string actSummary = Computer.Did(step.Tool, step.Args, sight);

                if (step.Tool == "click" && target != null)
                {
                    usedDirect = DirectClickFunc(target);
                    if (!usedDirect)
                    {
                        lock (mouseFallbackGate)
                        {
                            Hands.Front(lane.Window);
                            FallbackActFunc(step.Tool, step.Args, sight);
                        }
                    }
                }
                else if (step.Tool == "type" && target != null)
                {
                    bool enter = step.Args != null && step.Args.Enter == "yes";
                    usedDirect = DirectTypeFunc(target, step.Args != null ? step.Args.Text : "", enter);
                    if (!usedDirect)
                    {
                        lock (mouseFallbackGate)
                        {
                            Hands.Front(lane.Window);
                            FallbackActFunc(step.Tool, step.Args, sight);
                        }
                    }
                }
                else if (step.Tool == "scroll")
                {
                    usedDirect = DirectScrollFunc(lane.Window, step.Args != null ? step.Args.Direction : "down");
                    if (!usedDirect)
                    {
                        lock (mouseFallbackGate)
                        {
                            Hands.Front(lane.Window);
                            FallbackActFunc(step.Tool, step.Args, sight);
                        }
                    }
                }
                else
                {
                    lock (mouseFallbackGate)
                    {
                        Hands.Front(lane.Window);
                        FallbackActFunc(step.Tool, step.Args, sight);
                    }
                }

                res.Steps++;
                if (usedDirect) res.DirectUiaSteps++;
                steps.Add(actSummary);
                SpeedrunHud.Step(index, actSummary, step.LatencyMs, usedDirect);
                Thread.Sleep(Computer.TurboHands ? 15 : 40);
            }

            if (string.IsNullOrEmpty(res.Outcome))
            {
                res.Outcome = steps.Count > 0 ? "done" : "failed";
                res.Summary = steps.Count > 0 ? string.Join("; ", steps.ToArray()) : "No steps taken.";
                SpeedrunHud.FinishLane(index, res.Outcome == "done" ? SpeedrunLaneState.Done : SpeedrunLaneState.Failed, res.Summary);
            }
            sw.Stop();
            res.ElapsedMs = sw.Elapsed.TotalMilliseconds;
            res.AvgDecisionMs = decisionN > 0 ? decisionTotal / decisionN : 0;
            res.EndedTick = Stopwatch.GetTimestamp();
            return res;
        }

        internal static void Smoke(List<string> checks, string folder)
        {
            // 1. Natural-language parallel splitting (positive & negative).
            List<ParallelLane> split = TrySplit("in parallel: toggle Dark mode in Settings, type \"clipping this\" in Notepad, and press 7 in Calculator");
            if (split == null || split.Count != 3 || split[0].Label != "Settings" || split[1].Label != "Notepad" || split[2].Label != "Calculator")
                throw new Exception("ParallelHands.TrySplit failed to parse 3 explicit parallel tasks.");
            if (TrySplit("search YouTube for lofi beats and play the first video") != null)
                throw new Exception("ParallelHands.TrySplit falsely split an ordinary sequential task.");

            // 2. Distinct 1-to-1 window matching.
            List<OpenWindow> fakeWindows = new List<OpenWindow>
            {
                new OpenWindow(new IntPtr(101), "Settings", "SystemSettings"),
                new OpenWindow(new IntPtr(102), "Untitled - Notepad", "notepad"),
                new OpenWindow(new IntPtr(103), "Calculator", "CalculatorApp")
            };
            MatchWindows(split, fakeWindows);
            if (split[0].Window != new IntPtr(101) || split[1].Window != new IntPtr(102) || split[2].Window != new IntPtr(103))
                throw new Exception("ParallelHands.MatchWindows failed distinct 1-to-1 assignment.");

            // 3. REAL multi-window focus-free UIA execution test across 3 live WinForms HWNDs simultaneously!
            //    Proves zero mouse cursor movement, real InvokePattern/TogglePattern/ValuePattern, and parallel overlap.
            Func<IntPtr, Sight> lookWas = LookWindowFunc;
            Func<Target, bool> clickWas = DirectClickFunc;
            Func<Target, string, bool, bool> typeWas = DirectTypeFunc;
            Func<IntPtr, string, bool> scrollWas = DirectScrollFunc;
            bool turboWas = Computer.TurboHands;
            bool hudWas = SpeedrunHud.Enabled;
            try
            {
                Computer.TurboHands = true;
                SpeedrunHud.Enabled = false;
                Point cursorBefore = Computer.CursorAt();

                // Build 3 real WinForms windows on a dedicated STA UI thread so UIA sees genuine HWNDs & patterns!
                ManualResetEvent formsReady = new ManualResetEvent(false);
                ManualResetEvent formsStop = new ManualResetEvent(false);
                IntPtr hSettings = IntPtr.Zero, hNotes = IntPtr.Zero, hCalc = IntPtr.Zero;
                bool darkModeOn = false;
                string typedNote = "";
                bool calcClicked = false;

                Thread uiThread = new Thread(delegate()
                {
                    Form f1 = new Form { Text = "Demo Settings", StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(40, 40, 260, 140), ShowInTaskbar = false };
                    CheckBox cb = new CheckBox { Text = "Dark mode", Location = new Point(20, 30), AutoSize = true };
                    cb.CheckedChanged += delegate { darkModeOn = cb.Checked; };
                    f1.Controls.Add(cb);

                    Form f2 = new Form { Text = "Demo Notepad", StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(320, 40, 260, 140), ShowInTaskbar = false };
                    TextBox tb = new TextBox { AccessibleName = "Note box", Location = new Point(20, 30), Width = 200 };
                    tb.TextChanged += delegate { typedNote = tb.Text; };
                    f2.Controls.Add(tb);

                    Form f3 = new Form { Text = "Demo Calc", StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(600, 40, 260, 140), ShowInTaskbar = false };
                    Button btn = new Button { Text = "Compute", Location = new Point(20, 30), Width = 120, Height = 34 };
                    btn.Click += delegate { calcClicked = true; };
                    f3.Controls.Add(btn);

                    f1.Show(); f2.Show(); f3.Show();
                    hSettings = f1.Handle; hNotes = f2.Handle; hCalc = f3.Handle;
                    formsReady.Set();

                    System.Windows.Forms.Timer closer = new System.Windows.Forms.Timer { Interval = 25 };
                    closer.Tick += delegate
                    {
                        if (formsStop.WaitOne(0))
                        {
                            closer.Stop();
                            f1.Close(); f2.Close(); f3.Close();
                            Application.ExitThread();
                        }
                    };
                    closer.Start();
                    Application.Run();
                });
                uiThread.SetApartmentState(ApartmentState.STA);
                uiThread.IsBackground = true;
                uiThread.Start();
                if (!formsReady.WaitOne(5000)) throw new Exception("Live WinForms UIA test windows did not open.");

                try
                {
                    DecisionEngine eng = new DecisionEngine(folder);
                    DecisionBrain db = new DecisionBrain(eng);
                    db.ModeGetter = delegate { return DecisionBrain.ModeLocal; };
                    db.Transport = delegate(string u, string b, string reqJson)
                    {
                        Thread.Sleep(25);
                        if (reqJson.IndexOf("Clicked Dark mode", StringComparison.Ordinal) >= 0
                            || reqJson.IndexOf("Typed", StringComparison.Ordinal) >= 0
                            || reqJson.IndexOf("Clicked Compute", StringComparison.Ordinal) >= 0)
                            return "{\"answers\":{\"move\":{\"choice\":\"done\",\"probabilities\":{\"done\":0.98},\"confidence\":0.98}}}";
                        Match pick = Regex.Match(reqJson, "\"((?:click|type):t\\d+)\"\\s*:\\s*\"[^\"]*(?:Dark mode|Note box|Compute|box)", RegexOptions.IgnoreCase);
                        if (!pick.Success) pick = Regex.Match(reqJson, "\"((?:click|type):t\\d+)\"");
                        if (pick.Success)
                        {
                            string mv = pick.Groups[1].Value;
                            return "{\"answers\":{\"move\":{\"choice\":\"" + mv + "\",\"probabilities\":{\"" + mv + "\":0.99},\"confidence\":0.99}}}";
                        }
                        return "{\"answers\":{\"move\":{\"choice\":\"escalate\",\"probabilities\":{\"escalate\":0.99},\"confidence\":0.99}}}";
                    };

                    List<ParallelLane> liveLanes = new List<ParallelLane>
                    {
                        new ParallelLane { Label = "Settings", Task = "Toggle Dark mode", Window = hSettings },
                        new ParallelLane { Label = "Notepad", Task = "Type \"clipping this\" into Note box", Window = hNotes },
                        new ParallelLane { Label = "Calc", Task = "Click Compute", Window = hCalc }
                    };

                    ParallelResult pr = Run(liveLanes, db, 3);
                    Thread.Sleep(80);
                    Point cursorAfter = Computer.CursorAt();

                    if (!pr.AllSucceeded || !darkModeOn || typedNote != "clipping this" || !calcClicked)
                        throw new Exception("Live 3-window focus-free UIA parallel run did not update all 3 windows: ok=" + pr.AllSucceeded + " dark=" + darkModeOn + " note=" + typedNote + " calc=" + calcClicked);
                    if (pr.Lanes[0].DirectUiaSteps != 1 || pr.Lanes[1].DirectUiaSteps != 1 || pr.Lanes[2].DirectUiaSteps != 1)
                        throw new Exception("Not all 3 live windows executed via focus-free direct UIA patterns.");
                    if (cursorBefore != cursorAfter)
                        throw new Exception("Focus-free UIA parallel run moved the mouse cursor unexpectedly.");
                }
                finally
                {
                    formsStop.Set();
                    uiThread.Join(3000);
                    formsReady.Dispose();
                    formsStop.Dispose();
                }

                // 4. Risky button in a parallel lane MUST still be held by Computer.Risk!
                Security.Pick(Security.Trusted);
                LookWindowFunc = delegate(IntPtr h)
                {
                    Sight s = new Sight { Window = h, Title = "Vault", Program = "Vault", Bounds = new Rectangle(0, 0, 500, 300) };
                    s.Targets.Add(new Target { Number = 1, Role = "button", Name = "Delete All", Box = new Rectangle(20, 20, 100, 30) });
                    return s;
                };
                DecisionBrain riskBrain = new DecisionBrain(new DecisionEngine(folder));
                riskBrain.ModeGetter = delegate { return DecisionBrain.ModeLocal; };
                riskBrain.Transport = delegate { return "{\"answers\":{\"move\":{\"choice\":\"click:t1\",\"probabilities\":{\"click:t1\":0.98},\"confidence\":0.98}}}"; };
                ParallelResult riskyRes = Run(new List<ParallelLane> { new ParallelLane { Label = "Vault", Task = "Clean up vault", Window = new IntPtr(999) } }, riskBrain, 2);
                if (riskyRes.AllSucceeded || riskyRes.Lanes[0].Outcome != "waiting")
                    throw new Exception("ParallelHands failed to hold a risky Delete All click: " + riskyRes.Lanes[0].Outcome);

                // 5. Render SpeedrunHud snapshots to confirm zero GDI+ crashes across single & 4-lane states.
                SpeedrunSnapshot snap = new SpeedrunSnapshot { Badge = "4x PARALLEL · NEMOTRON 8B", ElapsedMs = 1420, AvgDecisionMs = 176, TotalSteps = 7, Running = true };
                snap.Lanes.Add(new SpeedrunLaneSnapshot { Label = "Settings", Action = "Toggle Dark mode", State = SpeedrunLaneState.Done, ElapsedMs = 420, LastDecisionMs = 164, Steps = 1, DirectUia = true });
                snap.Lanes.Add(new SpeedrunLaneSnapshot { Label = "Notepad", Action = "Type \"clipping this\"", State = SpeedrunLaneState.Running, ElapsedMs = 890, LastDecisionMs = 182, Steps = 2, DirectUia = true });
                using (Bitmap img = SpeedrunHud.Render(snap, 1.0f))
                    if (img.Width < 300 || img.Height < 140) throw new Exception("SpeedrunHud rendered unexpectedly tiny bitmap.");
            }
            finally
            {
                LookWindowFunc = lookWas;
                DirectClickFunc = clickWas;
                DirectTypeFunc = typeWas;
                DirectScrollFunc = scrollWas;
                Computer.TurboHands = turboWas;
                SpeedrunHud.Enabled = hudWas;
            }

            checks.Add("PASS parallel multi-window hands & speedrun HUD: NL split, distinct HWND matching, live 3-window focus-free UIA execution without moving cursor, risk hold guard, and Glass HUD render");
        }
    }
}
