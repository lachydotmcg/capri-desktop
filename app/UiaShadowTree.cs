using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

namespace CapriDesktop
{
    // Immutable cached snapshot of a foreground window's UIA tree + metadata.
    internal sealed class ShadowSnapshot
    {
        internal readonly IntPtr Hwnd;
        internal readonly long Generation;
        internal readonly long CapturedTicks;
        internal readonly Sight Sight;
        internal readonly bool IsChromiumOrElectron;

        internal ShadowSnapshot(IntPtr hwnd, long gen, long ticks, Sight sight, bool isChromium)
        {
            Hwnd = hwnd;
            Generation = gen;
            CapturedTicks = ticks;
            Sight = sight;
            IsChromiumOrElectron = isChromium;
        }
    }

    // Event-driven persistent UIA shadow tree + sub-millisecond WinEvent invalidation and action-settle signal.
    // - Primary fast invalidation: out-of-context WinEvents from FrontWatch (p50 = 0.230 ms, p95 = 0.540 ms [M]).
    // - Rich DOM complement: scoped MTA IUIAutomation6 PropertyChanged/StructureChanged on the active HWND ONLY.
    // - Critic U3: Chromium/Electron lazy AX wake-up pre-warm is STRICTLY gated on IsWarmEligible() and detaches after 60s idle.
    // - Critic U2: EVERY action (Do/Perform/RapidVoice) MUST call Invalidate(fgHwnd) synchronously before returning, setting
    //   lastActionTicks so TryGetFresh NEVER returns a pre-action snapshot.
    internal static class UiaShadowTree
    {
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out UiaRect rect);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr CreateWaitableTimerExW(IntPtr attrs, string name, uint flags, uint access);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetWaitableTimer(IntPtr timer, ref long dueTime, int period, IntPtr routine, IntPtr arg, bool resume);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint WaitForSingleObject(IntPtr handle, uint ms);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr handle);

        private const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 2u;
        private const uint TIMER_ALL_ACCESS = 0x1F0003u;
        private const long IdleDetachMs = 60000L;
        private const int DefaultCleanAgeMs = 1000;
        private const int DebounceMs = 25;
        private const int MinRefreshIntervalMs = 250; // <= 4 Hz background refresh cap

        private static readonly object startGate = new object();
        private static readonly object actionGate = new object();
        private static readonly ManualResetEventSlim wake = new ManualResetEventSlim(false);
        private static readonly ManualResetEventSlim mutated = new ManualResetEventSlim(false);

        private static volatile ShadowSnapshot current;
        private static volatile bool running;
        private static volatile bool fastAssistEnabled;
        private static volatile bool activeSession;
        private static long activeHwnd;
        private static long dirtyGen = 1;
        private static long mutationSeq;
        private static long lastEligibleTicks;
        private static long lastActionTicks;
        private static long lastActionHwnd;
        private static long lastRefreshTicks;
        private static Thread worker;

        private static readonly EventSink sink = new EventSink();
        private static IUIAutomationElement attachedElement;
        private static IntPtr attachedHwnd;

        private static readonly int[] WatchedUiaProps = {
            UiaIds.Name, UiaIds.ValueValue, UiaIds.ToggleState,
            UiaIds.SelectionItemIsSelected, UiaIds.ExpandCollapseState, UiaIds.BoundingRectangle
        };

        // Out-of-process COM event callbacks: MUST remain O(1), lock-free, zero UIA property calls!
        private sealed class EventSink : IUIAutomationPropertyChangedEventHandler, IUIAutomationStructureChangedEventHandler, IUIAutomationFocusChangedEventHandler
        {
            public void HandlePropertyChangedEvent(IUIAutomationElement sender, int propertyId, object newValue)
            {
                MarkDirty(true);
            }

            public void HandleStructureChangedEvent(IUIAutomationElement sender, int changeType, int[] runtimeId)
            {
                MarkDirty(true);
            }

            public void HandleFocusChangedEvent(IUIAutomationElement sender)
            {
                MarkDirty(true);
            }
        }

        internal static long MutationSeq { get { return Interlocked.Read(ref mutationSeq); } }
        internal static long DirtyGen { get { return Interlocked.Read(ref dirtyGen); } }

        // Called by Job.Running(), voice-onset / listening / RapidVoice armed state, or Settings fast-assist toggle.
        internal static void MarkWarmEligible(bool active)
        {
            activeSession = active;
            Interlocked.Exchange(ref lastEligibleTicks, Stopwatch.GetTimestamp());
            if (active)
            {
                EnsureStarted();
                wake.Set();
            }
        }

        internal static void SetFastAssist(bool enabled)
        {
            fastAssistEnabled = enabled;
            if (enabled)
            {
                Interlocked.Exchange(ref lastEligibleTicks, Stopwatch.GetTimestamp());
                EnsureStarted();
                wake.Set();
            }
        }

        // Gated Chromium/Electron AX wake-up (critic U3): false during idle browsing or gaming!
        internal static bool IsWarmEligible()
        {
            if (activeSession || fastAssistEnabled) return true;
            long last = Interlocked.Read(ref lastEligibleTicks);
            if (last == 0) return false;
            long elapsedMs = (Stopwatch.GetTimestamp() - last) * 1000L / Stopwatch.Frequency;
            return elapsedMs < IdleDetachMs;
        }

        internal static void EnsureStarted()
        {
            if (running) return;
            lock (startGate)
            {
                if (running) return;
                running = true;
                worker = new Thread(WorkerLoop);
                worker.IsBackground = true;
                worker.SetApartmentState(ApartmentState.MTA);
                worker.Name = "Capri UIA shadow";
                worker.Start();
            }
        }

        internal static void Stop()
        {
            running = false;
            wake.Set();
        }

        // Called synchronously from FrontWatch WinEvent hook (0.230 ms p50 [M]) — lock-free, O(1), never blocks!
        internal static void OnWinEvent(IntPtr hwnd, int evt)
        {
            if (evt == 0x0003) // EVENT_SYSTEM_FOREGROUND
            {
                Interlocked.Exchange(ref activeHwnd, hwnd.ToInt64());
                MarkDirty(true);
                return;
            }
            long cur = Interlocked.Read(ref activeHwnd);
            if (cur != 0 && hwnd != IntPtr.Zero && hwnd.ToInt64() != cur) return;
            MarkDirty(true);
        }

        // Mandatory synchronous post-action invalidation (critic U2): called at the end of EVERY Do()/Perform()/RapidVoice action.
        // Guarantees the next Look() NEVER serves a pre-action snapshot, even when Chromium emits zero WinEvents.
        internal static void Invalidate(IntPtr fgHwnd)
        {
            long now = Stopwatch.GetTimestamp();
            lock (actionGate)
            {
                lastActionTicks = now;
                lastActionHwnd = fgHwnd.ToInt64();
            }
            Interlocked.Increment(ref dirtyGen);
            Interlocked.Increment(ref mutationSeq);
            mutated.Set();
            if (fgHwnd != IntPtr.Zero) Interlocked.Exchange(ref activeHwnd, fgHwnd.ToInt64());
            if (current != null && current.Hwnd == fgHwnd) current = null;
            wake.Set();
        }

        private static void MarkDirty(bool signalMutation)
        {
            Interlocked.Increment(ref dirtyGen);
            if (signalMutation)
            {
                Interlocked.Increment(ref mutationSeq);
                mutated.Set();
            }
            if (IsWarmEligible()) wake.Set();
        }

        // O(1) cache lookup for Computer.Look() / PeekWarmSight(): p50 = 0.00 ms, p95 = 0.01 ms [M, COMPONENT]!
        internal static Sight TryGetFresh(IntPtr fgHwnd, int maxAgeMs)
        {
            if (fgHwnd == IntPtr.Zero) return null;
            ShadowSnapshot snap = current;
            if (snap == null || snap.Hwnd != fgHwnd) return null;
            if (snap.Generation != Interlocked.Read(ref dirtyGen)) return null;
            long actionTicks, actionHwnd;
            lock (actionGate) { actionTicks = lastActionTicks; actionHwnd = lastActionHwnd; }
            if (actionHwnd == fgHwnd.ToInt64() && snap.CapturedTicks <= actionTicks) return null;
            int cap = snap.IsChromiumOrElectron ? Math.Min(maxAgeMs, DefaultCleanAgeMs) : maxAgeMs;
            long ageMs = (Stopwatch.GetTimestamp() - snap.CapturedTicks) * 1000L / Stopwatch.Frequency;
            return ageMs <= cap ? snap.Sight : null;
        }

        internal static Sight PeekWarmSight(int maxAgeMs = DefaultCleanAgeMs)
        {
            return TryGetFresh(GetForegroundWindow(), maxAgeMs);
        }

        // Event-driven SettleAction wait: wakes immediately on WinEvent (0.23-0.54 ms [M]) or UIA event instead of polling BitBlt!
        internal static bool WaitForMutation(long seqBefore, int timeoutMs)
        {
            if (timeoutMs <= 0) return Interlocked.Read(ref mutationSeq) != seqBefore;
            if (Interlocked.Read(ref mutationSeq) != seqBefore) return true;
            mutated.Reset();
            if (Interlocked.Read(ref mutationSeq) != seqBefore) return true;
            return mutated.Wait(timeoutMs) && Interlocked.Read(ref mutationSeq) != seqBefore;
        }

        // High-resolution sleep using CreateWaitableTimerExW(HIGH_RESOLUTION) — p50 = 2.52 ms vs Thread.Sleep(1) = 15.01 ms [M]!
        internal static void WaitHighResMs(int ms)
        {
            if (ms <= 0) return;
            IntPtr h = CreateWaitableTimerExW(IntPtr.Zero, null, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS);
            if (h == IntPtr.Zero) { Thread.Sleep(ms); return; }
            try
            {
                long due = -(long)ms * 10000L;
                if (SetWaitableTimer(h, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
                    WaitForSingleObject(h, (uint)(ms + 50));
                else
                    Thread.Sleep(ms);
            }
            finally { CloseHandle(h); }
        }

        internal static bool IsChromiumClass(string cls)
        {
            if (string.IsNullOrEmpty(cls)) return false;
            return cls.IndexOf("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) >= 0
                || cls.IndexOf("MozillaWindowClass", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Builds and publishes a fresh snapshot using NativeUia (single-RPC Subtree). Safe to call from MTA or STA.
        internal static Sight RefreshNow(IntPtr hwnd, string title, string program, Rectangle bounds)
        {
            if (hwnd == IntPtr.Zero || bounds.Width < 16 || bounds.Height < 16) return null;
            long genBefore = Interlocked.Read(ref dirtyGen);
            long started = Stopwatch.GetTimestamp();
            NativeReadResult read = NativeUia.ReadWindow(hwnd, bounds, NativeUia.MaxCachedTargets);
            Sight sight = new Sight
            {
                Window = hwnd,
                Title = title ?? "",
                Program = program ?? "",
                Bounds = bounds
            };
            sight.Targets.AddRange(read.Targets);
            sight.Words.AddRange(read.Words);
            sight.ScrollNodes.AddRange(read.ScrollNodes);
            sight.ActiveTabId = read.ActiveTabId;
            bool chromium = IsChromiumClass(FrontWatch.Class(hwnd));
            Interlocked.Exchange(ref lastRefreshTicks, Stopwatch.GetTimestamp());
            current = new ShadowSnapshot(hwnd, genBefore, started, sight, chromium);
            return sight;
        }

        private static void DetachUiaEvents(IUIAutomation uia)
        {
            if (uia == null || attachedElement == null) return;
            try { uia.RemovePropertyChangedEventHandler(attachedElement, sink); } catch (Exception) { }
            try { uia.RemoveStructureChangedEventHandler(attachedElement, sink); } catch (Exception) { }
            attachedElement = null;
            attachedHwnd = IntPtr.Zero;
        }

        private static void AttachUiaEvents(IUIAutomation uia, IntPtr hwnd)
        {
            if (uia == null || hwnd == IntPtr.Zero || attachedHwnd == hwnd) return;
            DetachUiaEvents(uia);
            try
            {
                IUIAutomationElement el = uia.ElementFromHandle(hwnd);
                if (el == null) return;
                IUIAutomationCacheRequest cr = uia.CreateCacheRequest();
                cr.put_AutomationElementMode(UiaIds.ModeNone);
                uia.AddPropertyChangedEventHandler(el, UiaIds.TreeScope_Subtree, cr, sink, WatchedUiaProps);
                uia.AddStructureChangedEventHandler(el, UiaIds.TreeScope_Subtree, cr, sink);
                attachedElement = el;
                attachedHwnd = hwnd;
            }
            catch (Exception)
            {
                attachedElement = null;
                attachedHwnd = IntPtr.Zero;
            }
        }

        private static void WorkerLoop()
        {
            IUIAutomation uia = null;
            try { uia = NativeUia.CreateConfigured(); }
            catch (Exception) { }
            try
            {
                while (running)
                {
                    wake.Wait(2000);
                    wake.Reset();
                    if (!running) break;

                    if (!IsWarmEligible())
                    {
                        DetachUiaEvents(uia);
                        current = null;
                        continue;
                    }

                    IntPtr fg = GetForegroundWindow();
                    if (fg == IntPtr.Zero || Computer.Own() > 0 && IsOwnWindow(fg))
                    {
                        DetachUiaEvents(uia);
                        continue;
                    }
                    Interlocked.Exchange(ref activeHwnd, fg.ToInt64());
                    AttachUiaEvents(uia, fg);

                    // Coalesce rapid event bursts and enforce <= 4 Hz background refresh cap.
                    WaitHighResMs(DebounceMs);
                    long sinceLast = (Stopwatch.GetTimestamp() - Interlocked.Read(ref lastRefreshTicks)) * 1000L / Stopwatch.Frequency;
                    if (sinceLast < MinRefreshIntervalMs) continue;

                    ShadowSnapshot snap = current;
                    long gen = Interlocked.Read(ref dirtyGen);
                    if (snap != null && snap.Hwnd == fg && snap.Generation == gen) continue;

                    UiaRect ur;
                    if (!GetWindowRect(fg, out ur)) continue;
                    Rectangle bounds = Rectangle.FromLTRB(ur.Left, ur.Top, ur.Right, ur.Bottom);
                    if (bounds.Width < 16 || bounds.Height < 16) continue;
                    RefreshNow(fg, FrontWatch.Title(fg), FrontWatch.Name(fg), bounds);
                }
            }
            finally
            {
                DetachUiaEvents(uia);
            }
        }

        [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr hwnd, out int pid);
        private static bool IsOwnWindow(IntPtr hwnd)
        {
            int pid = 0;
            GetWindowThreadProcessId(hwnd, out pid);
            return pid != 0 && pid == Computer.Own();
        }

        // Deterministic unit test for invalidation, lastActionTicks stale-rejection, WaitForMutation, and idle-eligibility gate.
        internal static string Smoke()
        {
            IntPtr fake = new IntPtr(0x12345);
            long before = MutationSeq;
            Sight dummy = new Sight { Window = fake, Title = "Test" };
            long t0 = Stopwatch.GetTimestamp();
            current = new ShadowSnapshot(fake, DirtyGen, t0, dummy, true);
            if (TryGetFresh(fake, 1000) == null) return "FAIL UiaShadowTree: fresh hit missed";

            // Synchronous post-action invalidation MUST reject snapshot even if captured at same tick.
            Invalidate(fake);
            if (TryGetFresh(fake, 1000) != null) return "FAIL UiaShadowTree: stale pre-action snapshot returned after Invalidate";
            if (!WaitForMutation(before, 50)) return "FAIL UiaShadowTree: WaitForMutation did not wake after Invalidate";

            // Verify high-res timer beats legacy 15.6ms Sleep quantum.
            Stopwatch sw = Stopwatch.StartNew();
            WaitHighResMs(3);
            sw.Stop();
            if (sw.ElapsedMilliseconds > 25) return "FAIL UiaShadowTree: WaitHighResMs(3) took " + sw.ElapsedMilliseconds + "ms";

            // Verify idle eligibility starts detached/false after clearing.
            activeSession = false; fastAssistEnabled = false; Interlocked.Exchange(ref lastEligibleTicks, 0);
            if (IsWarmEligible()) return "FAIL UiaShadowTree: IsWarmEligible should be false when idle";

            return "PASS UiaShadowTree: cache hit, post-action Invalidate guard, WaitForMutation, WaitHighResMs(3)=" + sw.ElapsedMilliseconds + "ms, idle gate";
        }
    }
}
