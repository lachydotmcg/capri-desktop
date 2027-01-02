using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace CapriDesktop
{
    internal sealed class RapidVoiceCross
    {
        internal const int MaxQueue = 16;

        private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
        private static readonly Regex RiskyWords = new Regex(@"\b(delete|remove|buy|pay|send|post|uninstall)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        private static readonly Regex StopWords = new Regex(@"^(?:stop|cancel|abort|halt|freeze)(?:\s+(?:that|it|now|everything))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        private readonly object gate = new object();
        private readonly Queue<RapidQueuedCommand> queue = new Queue<RapidQueuedCommand>();
        private CancellationTokenSource activeCancel;
        private bool running;
        private Task worker = Task.CompletedTask;

        internal Func<bool> IsMouseAllowed = delegate { return Security.On(Security.Mouse); };
        internal Func<bool> IsUnaskedAllowed = delegate { return Security.On(Security.Unasked); };
        internal Func<string, string> GateMessage = delegate(string label) { return Security.Gate("use_computer", new ToolArguments { Task = label }) ?? "Mouse and keyboard control is turned off under Security."; };
        internal Func<bool> IsMac = OperatingSystem.IsMacOS;
        internal Func<string> LinuxInputProblem = delegate { return Fingers.Problem; };
        internal Func<Tuple<int, int>> CursorAt;
        internal Func<int, int, PointElement> InspectAt = delegate(int x, int y) { return TreeSight.InspectPoint(x, y); };
        internal Action BeginControl = delegate { InControl.Begin(); };
        internal Action EndControl = delegate { InControl.End(); };
        internal Action<string, int, Func<bool>> ClickAction;
        internal Action<int, Func<bool>> ScrollAction;
        internal Func<string, Func<bool>, bool> KeysAction;
        internal Func<string, Func<bool>, bool> TypeAction;
        internal Action<string> Notify;

        internal RapidVoiceCross()
        {
            ClickAction = DefaultClick;
            ScrollAction = DefaultScroll;
            KeysAction = DefaultKeys;
            TypeAction = DefaultType;
        }

        internal int QueuedCount
        {
            get { lock (gate) return queue.Count; }
        }

        internal Task ActiveTask
        {
            get { lock (gate) return worker; }
        }

        internal static bool IsStopCommand(string text)
        {
            string clean = RapidVoiceShared.CleanUtterance(text);
            if (clean.Length == 0) return false;
            try { return StopWords.IsMatch(clean); }
            catch (RegexMatchTimeoutException) { return false; }
        }

        private static bool MatchesRisk(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            try { return RiskyWords.IsMatch(text); }
            catch (RegexMatchTimeoutException) { return true; }
        }

        private void DefaultClick(string button, int times, Func<bool> current)
        {
            if (IsMac())
            {
                MacFingers.Click(button, times, delegate { if (current != null && !current()) throw new OperationCanceledException(); });
                return;
            }
            Fingers.Click(button, times, current);
        }

        private void DefaultScroll(int notches, Func<bool> current)
        {
            if (IsMac())
            {
                MacFingers.Scroll(notches, delegate { if (current != null && !current()) throw new OperationCanceledException(); });
                return;
            }
            Fingers.Scroll(notches, current);
        }

        private bool DefaultKeys(string chord, Func<bool> current)
        {
            if (IsMac())
                return MacFingers.Keys(MacFingers.JobKeys(chord), delegate { if (current != null && !current()) throw new OperationCanceledException(); });
            return Fingers.Keys(chord, current);
        }

        private bool DefaultType(string text, Func<bool> current)
        {
            if (IsMac())
                return MacFingers.Type(text, delegate { if (current != null && !current()) throw new OperationCanceledException(); });
            return Fingers.Type(text, current);
        }

        internal bool Stop()
        {
            CancellationTokenSource cancel;
            bool hadWork;
            lock (gate)
            {
                hadWork = running || queue.Count > 0;
                queue.Clear();
                cancel = activeCancel;
            }
            if (cancel != null)
            {
                try { cancel.Cancel(); }
                catch (ObjectDisposedException) { return hadWork; }
            }
            return hadWork;
        }

        internal bool TryHandle(string text, double sttMs = 0)
        {
            if (IsStopCommand(text))
            {
                if (!Stop()) return false;
                Emit("Stopped rapid voice commands.");
                return true;
            }
            RapidReflex reflex = RapidVoiceShared.TryReflex(text);
            if (reflex == null) return false;
            bool start = false;
            lock (gate)
            {
                if (queue.Count >= MaxQueue)
                {
                    Emit("Rapid voice queue is full.");
                    return true;
                }
                queue.Enqueue(new RapidQueuedCommand { Text = text, SttMs = sttMs });
                if (!running)
                {
                    running = true;
                    start = true;
                }
            }
            if (start)
            {
                Task next = Task.Run(Drain);
                lock (gate) worker = next;
            }
            return true;
        }

        private void Drain()
        {
            bool exitedCleanly = false;
            try
            {
                while (true)
                {
                    RapidQueuedCommand item;
                    CancellationTokenSource cancel;
                    lock (gate)
                    {
                        if (queue.Count == 0)
                        {
                            running = false;
                            activeCancel = null;
                            exitedCleanly = true;
                            return;
                        }
                        item = queue.Dequeue();
                        cancel = new CancellationTokenSource();
                        activeCancel = cancel;
                    }
                    try
                    {
                        RapidReflex reflex = RapidVoiceShared.TryReflex(item.Text);
                        if (reflex != null)
                        {
                            bool held;
                            string result = ExecuteReflex(reflex, out held, delegate { return !cancel.IsCancellationRequested; });
                            if (!string.IsNullOrEmpty(result)) Emit(result);
                        }
                    }
                    catch (Exception error)
                    {
                        Emit(error.Message);
                    }
                    finally
                    {
                        lock (gate)
                        {
                            if (activeCancel == cancel) activeCancel = null;
                        }
                        cancel.Dispose();
                    }
                }
            }
            finally
            {
                if (!exitedCleanly)
                {
                    lock (gate)
                    {
                        running = false;
                        activeCancel = null;
                    }
                }
            }
        }

        internal string ExecuteReflex(RapidReflex reflex, out bool held, Func<bool> current = null)
        {
            held = false;
            if (reflex == null) return "Nothing to run.";
            if (!IsMouseAllowed())
            {
                held = true;
                return GateMessage(reflex.Label);
            }
            if (!IsMac())
            {
                string problem = LinuxInputProblem();
                if (!string.IsNullOrEmpty(problem))
                {
                    held = true;
                    return problem;
                }
            }
            if (current != null && !current()) return "Stopped.";
            try
            {
                if (reflex.Kind == RapidReflexKind.ClickCursor)
                {
                    PointElement hit = null;
                    Tuple<int, int> pos = CursorAt != null ? CursorAt() : null;
                    if (pos != null && InspectAt != null) hit = InspectAt(pos.Item1, pos.Item2);
                    if (hit != null && hit.Secret)
                    {
                        held = true;
                        return "I held that click because the control under your cursor is a password box.";
                    }
                    if (hit != null && (MatchesRisk(hit.Name) || MatchesRisk(hit.Description)) && !IsUnaskedAllowed())
                    {
                        held = true;
                        string target = !string.IsNullOrEmpty(hit.Name) ? hit.Name : hit.Description;
                        return "I held clicking " + Voice.Quote(target) + " because it looks risky. Confirm if you want me to click it.";
                    }
                    string button = reflex.Button == "right" ? "right" : "left";
                    int times = reflex.Button == "double" ? 2 : Math.Max(1, reflex.Count);
                    BeginControl();
                    try { ClickAction(button, times, current); }
                    finally { EndControl(); }
                    string named = hit != null && !string.IsNullOrEmpty(hit.Name) ? " " + Voice.Quote(hit.Name) : " here";
                    return times > 1 ? "Clicked" + named + " " + times + " times." : "Clicked" + named + ".";
                }
                if (reflex.Kind == RapidReflexKind.Scroll)
                {
                    int notches = (reflex.Direction == "up" ? -3 : 3) * Math.Max(1, reflex.Count);
                    BeginControl();
                    try { ScrollAction(notches, current); }
                    finally { EndControl(); }
                    return "Scrolled " + reflex.Direction + (reflex.Count > 1 ? " " + reflex.Count + " times." : ".");
                }
                if (reflex.Kind == RapidReflexKind.Key)
                {
                    int count = Math.Max(1, reflex.Count);
                    BeginControl();
                    try
                    {
                        for (int i = 0; i < count; i++)
                        {
                            if (current != null && !current()) return "Stopped.";
                            if (!KeysAction(reflex.Keys, current)) return "Couldn't press " + reflex.Keys + ".";
                        }
                    }
                    finally { EndControl(); }
                    return reflex.Label + ".";
                }
            }
            catch (OperationCanceledException) { return "Stopped."; }
            catch (InvalidOperationException error) { held = true; return error.Message; }
            return "Nothing to run.";
        }

        private void Emit(string line)
        {
            Action<string> notify = Notify;
            if (notify != null) notify(line);
        }

        internal static void Checks(List<string> checks)
        {
            int clicks = 0;
            int scrolls = 0;
            string lastKey = null;
            int begins = 0;
            int ends = 0;
            RapidVoiceCross rapid = new RapidVoiceCross();
            rapid.IsMac = delegate { return false; };
            rapid.IsMouseAllowed = delegate { return true; };
            rapid.IsUnaskedAllowed = delegate { return false; };
            rapid.LinuxInputProblem = delegate { return null; };
            rapid.CursorAt = delegate { return Tuple.Create(10, 20); };
            rapid.InspectAt = delegate { return new PointElement { Role = "button", Name = "Play" }; };
            rapid.BeginControl = delegate { begins++; };
            rapid.EndControl = delegate { ends++; };
            rapid.ClickAction = delegate(string b, int n, Func<bool> c) { clicks += n; };
            rapid.ScrollAction = delegate(int n, Func<bool> c) { scrolls += n; };
            rapid.KeysAction = delegate(string k, Func<bool> c) { lastKey = k; return true; };
            bool held;
            string clickOut = rapid.ExecuteReflex(RapidVoiceShared.TryReflex("bang bang bang"), out held);
            if (held || clicks != 3 || begins != 1 || ends != 1 || clickOut.IndexOf("Play", StringComparison.Ordinal) < 0)
                throw new Exception("RapidVoiceCross safe burst click failed: " + clickOut);
            rapid.ExecuteReflex(RapidVoiceShared.TryReflex("scroll down twice"), out held);
            if (held || scrolls != 6) throw new Exception("RapidVoiceCross scroll failed: " + scrolls);
            rapid.ExecuteReflex(RapidVoiceShared.TryReflex("go back"), out held);
            if (held || lastKey != "alt+left") throw new Exception("RapidVoiceCross key failed: " + lastKey);
            rapid.InspectAt = delegate { return new PointElement { Role = "button", Name = "Delete Account" }; };
            int before = clicks;
            string riskyOut = rapid.ExecuteReflex(RapidVoiceShared.TryReflex("click here"), out held);
            if (!held || clicks != before || riskyOut.IndexOf("Delete Account", StringComparison.Ordinal) < 0)
                throw new Exception("RapidVoiceCross failed to hold risky click.");
            rapid.InspectAt = delegate { return new PointElement { Role = "box", Name = "Password", Secret = true }; };
            string secretOut = rapid.ExecuteReflex(RapidVoiceShared.TryReflex("click here"), out held);
            if (!held || clicks != before || secretOut.IndexOf("password", StringComparison.OrdinalIgnoreCase) < 0)
                throw new Exception("RapidVoiceCross failed to hold password click.");
            if (checks != null)
                checks.Add("PASS RapidVoiceCross: safe burst clicks, scrolls, keys, risky and password click holds");
        }
    }
}
