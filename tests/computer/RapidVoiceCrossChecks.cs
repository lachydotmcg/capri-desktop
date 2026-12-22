using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Threading;
using CapriDesktop;

internal static class RapidVoiceCrossChecks
{
    internal static void Run(Action<bool, string> check)
    {
        Settings saved = new Settings { VoiceProvider = "fish", RapidVoice = true };
        Pet.NewSettings sidecar = Pet.Newest(saved);
        check(sidecar.RapidVoice, "Pet.Newest preserves RapidVoice flag");

        Settings olderRewrite = new Settings { VoiceProvider = "fish", RapidVoice = false };
        Settings recovered = Pet.Kept(olderRewrite, sidecar);
        check(recovered.RapidVoice, "Pet.Kept recovers RapidVoice from sidecar after older build rewrite");

        Settings pre078 = new Settings { VoiceProvider = null, RapidVoice = false };
        Settings recoveredOld = Pet.Kept(pre078, sidecar);
        check(recoveredOld.RapidVoice, "Pet.Kept restores RapidVoice on legacy cross.json");

        Settings turnedOff = new Settings { VoiceProvider = "fish", RapidVoice = false };
        Pet.NewSettings offSidecar = Pet.Newest(turnedOff);
        check(!Pet.Kept(turnedOff, offSidecar).RapidVoice, "Pet.Kept preserves explicit RapidVoice off");

        DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(Settings));
        Settings roundTripped;
        using (MemoryStream stream = new MemoryStream())
        {
            serializer.WriteObject(stream, saved);
            stream.Position = 0;
            roundTripped = (Settings)serializer.ReadObject(stream);
        }
        check(roundTripped.RapidVoice, "Pet.Settings DataContract round-trips RapidVoice");

        int clicks = 0;
        int scrolls = 0;
        string lastKey = null;
        int begins = 0;
        int ends = 0;
        List<string> notes = new List<string>();
        bool mouseOn = true;
        bool unaskedOn = false;
        string problem = null;
        PointElement under = new PointElement { Role = "button", Name = "Play" };

        RapidVoiceCross rapid = new RapidVoiceCross
        {
            IsMac = delegate { return false; },
            IsMouseAllowed = delegate { return mouseOn; },
            IsUnaskedAllowed = delegate { return unaskedOn; },
            GateMessage = delegate(string label) { return "Blocked: " + label; },
            LinuxInputProblem = delegate { return problem; },
            CursorAt = delegate { return Tuple.Create(100, 200); },
            InspectAt = delegate(int x, int y) { return under; },
            BeginControl = delegate { begins++; },
            EndControl = delegate { ends++; },
            ClickAction = delegate(string button, int times, Func<bool> current) { clicks += times; },
            ScrollAction = delegate(int notches, Func<bool> current) { scrolls += notches; },
            KeysAction = delegate(string chord, Func<bool> current) { lastKey = chord; return true; },
            Notify = delegate(string line) { lock (notes) notes.Add(line); }
        };

        bool held;
        string burstOut = rapid.ExecuteReflex(RapidVoiceShared.TryReflex("bang bang bang"), out held);
        check(!held && clicks == 3 && begins == 1 && ends == 1 && burstOut.Contains("Play"),
            "RapidVoiceCross dispatches safe bang x3 click with InControl bracket");

        string scrollOut = rapid.ExecuteReflex(RapidVoiceShared.TryReflex("scroll down twice"), out held);
        check(!held && scrolls == 6 && scrollOut.Contains("Scrolled down"),
            "RapidVoiceCross dispatches scroll down twice");

        string backOut = rapid.ExecuteReflex(RapidVoiceShared.TryReflex("go back"), out held);
        check(!held && lastKey == "alt+left" && backOut == "Go back.",
            "RapidVoiceCross dispatches go back key chord");

        under = new PointElement { Role = "button", Name = "Delete Account" };
        int before = clicks;
        string riskyOut = rapid.ExecuteReflex(RapidVoiceShared.TryReflex("click here"), out held);
        check(held && clicks == before && riskyOut.Contains("Delete Account"),
            "RapidVoiceCross holds risky click when Unasked is off");

        unaskedOn = true;
        string riskyAllowed = rapid.ExecuteReflex(RapidVoiceShared.TryReflex("click here"), out held);
        check(!held && clicks == before + 1 && riskyAllowed.Contains("Delete Account"),
            "RapidVoiceCross allows risky click when Unasked is on");
        unaskedOn = false;

        under = new PointElement { Role = "box", Name = "Password", Secret = true };
        before = clicks;
        string secretOut = rapid.ExecuteReflex(RapidVoiceShared.TryReflex("click here"), out held);
        check(held && clicks == before && secretOut.Contains("password box"),
            "RapidVoiceCross always holds password box clicks");

        under = new PointElement { Role = "button", Name = "Play" };
        mouseOn = false;
        before = clicks;
        string gateOut = rapid.ExecuteReflex(RapidVoiceShared.TryReflex("click here"), out held);
        check(held && clicks == before && gateOut.StartsWith("Blocked:", StringComparison.Ordinal),
            "RapidVoiceCross enforces Security.Mouse gate");
        mouseOn = true;

        problem = "/dev/uinput unavailable";
        before = clicks;
        string uinputOut = rapid.ExecuteReflex(RapidVoiceShared.TryReflex("click here"), out held);
        check(held && clicks == before && uinputOut == "/dev/uinput unavailable",
            "RapidVoiceCross reports Fingers.Problem cleanly without clicking");
        problem = null;

        check(!rapid.TryHandle("how is the weather today"),
            "RapidVoiceCross leaves non-reflex speech for Hear()");

        using (ManualResetEvent entered = new ManualResetEvent(false))
        using (ManualResetEvent release = new ManualResetEvent(false))
        {
            rapid.ClickAction = delegate(string button, int times, Func<bool> current)
            {
                entered.Set();
                release.WaitOne(2000);
                if (current != null && !current()) throw new OperationCanceledException();
                clicks += times;
            };
            before = clicks;
            check(rapid.TryHandle("click here"), "RapidVoiceCross handles first burst command");
            check(entered.WaitOne(2000), "RapidVoiceCross started first queued worker");
            for (int i = 0; i < RapidVoiceCross.MaxQueue; i++) rapid.TryHandle("click here");
            check(rapid.QueuedCount == RapidVoiceCross.MaxQueue, "RapidVoiceCross caps FIFO queue at MaxQueue");
            int countNotesBefore;
            lock (notes) countNotesBefore = notes.Count;
            check(rapid.TryHandle("click here"), "RapidVoiceCross handles overflow command without throwing");
            bool sawFull;
            lock (notes) sawFull = notes.Count > countNotesBefore && notes[notes.Count - 1].Contains("queue is full");
            check(sawFull, "RapidVoiceCross reports full FIFO queue");
            check(rapid.TryHandle("stop"), "RapidVoiceCross intercepts stop while queue/worker active");
            check(rapid.QueuedCount == 0, "RapidVoiceCross stop clears queued commands");
            release.Set();
            rapid.ActiveTask.Wait(3000);
            check(clicks == before, "RapidVoiceCross stop cancels in-flight command before clicking");
        }

        Func<Tuple<int, int>> savedCursorAt = rapid.CursorAt;
        Action<string, int, Func<bool>> savedClick = rapid.ClickAction;
        int recoveredClicks = 0;
        rapid.ClickAction = delegate(string button, int times, Func<bool> current) { recoveredClicks += times; };
        rapid.CursorAt = delegate { throw new IOException("cursor probe boom"); };
        int notesBeforeBoom;
        lock (notes) notesBeforeBoom = notes.Count;
        check(rapid.TryHandle("click here"), "RapidVoiceCross accepts command that throws unexpected exception");
        bool finishedBoom = rapid.ActiveTask.Wait(3000);
        bool sawBoomNote;
        lock (notes) sawBoomNote = notes.Count > notesBeforeBoom && notes[notes.Count - 1].Contains("cursor probe boom");
        check(finishedBoom && !rapid.ActiveTask.IsFaulted && sawBoomNote,
            "RapidVoiceCross reports unexpected Drain exception without faulting worker");

        rapid.CursorAt = savedCursorAt;
        check(rapid.TryHandle("click here"), "RapidVoiceCross accepts command after unexpected exception");
        bool finishedAfterBoom = rapid.ActiveTask.Wait(3000);
        check(finishedAfterBoom && recoveredClicks == 1,
            "RapidVoiceCross keeps draining after unexpected exception");

        Action<string> savedNotify = rapid.Notify;
        bool failNotify = true;
        rapid.Notify = delegate(string line)
        {
            if (failNotify) throw new IOException("notify boom");
            savedNotify(line);
        };
        check(rapid.TryHandle("click here"), "RapidVoiceCross accepts command when Notify throws");
        bool notifyFaulted = false;
        try { rapid.ActiveTask.Wait(3000); }
        catch (AggregateException error) { notifyFaulted = error.InnerException is IOException; }
        check(notifyFaulted, "RapidVoiceCross exposes failing Notify task when Emit itself throws");
        failNotify = false;
        check(rapid.TryHandle("click here"), "RapidVoiceCross restarts worker after Notify failure");
        bool finishedAfterNotify = rapid.ActiveTask.Wait(3000);
        check(finishedAfterNotify && recoveredClicks == 3,
            "RapidVoiceCross does not wedge queue after Notify failure");
        rapid.Notify = savedNotify;
        rapid.ClickAction = savedClick;

        RapidVoiceCross.Checks(new List<string>());
        check(true, "RapidVoiceCross.Checks smoke section passes");
    }
}
