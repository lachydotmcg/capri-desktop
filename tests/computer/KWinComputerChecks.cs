using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using CapriDesktop;
using SkiaSharp;

internal static class KWinComputerChecks
{
    private static int passed;

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL " + name);
        Console.WriteLine("PASS " + name);
        passed++;
    }

    private static bool Reject(Action operation)
    {
        try { operation(); return false; }
        catch (InvalidOperationException) { return true; }
        catch (InvalidDataException) { return true; }
        catch (FormatException) { return true; }
        catch (JsonException) { return true; }
    }

    private static byte[] MakePng(int width, int height)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        bitmap.Erase(new SKColor(40, 120, 200, 255));
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static KWinWindow Window(long id, string key, int pid, int x, int y, int width, int height, bool active, bool shown = true, bool minimized = false, string cls = "code")
    {
        return new KWinWindow
        {
            Id = id,
            Key = key,
            Pid = pid,
            Bounds = new Avalonia.PixelRect(x, y, width, height),
            Active = active,
            Shown = shown,
            Minimized = minimized,
            Normal = true,
            Title = key,
            Class = cls
        };
    }

    internal static void Run()
    {
        FingersInputChecks();
        KWinComputerUnitChecks();
        KWinBridgeEpochChecks();
        RunnerPointerPolicyChecks();
        Console.WriteLine("KWin/FingersInput checks passed: " + passed);
    }

    private static void FingersInputChecks()
    {
        var desktop = new ComputerRect(-1000, -200, 2001, 1001);
        (double nx, double ny) = FingersInput.Normalize(-1000, -200, desktop);
        Check(nx == 0 && ny == 0, "FingersInput.Normalize maps negative desktop origin to 0,0");
        (nx, ny) = FingersInput.Normalize(1000, 800, desktop);
        Check(nx == 1 && ny == 1, "FingersInput.Normalize maps far desktop corner to 1,1");
        (nx, ny) = FingersInput.Normalize(0, 300, desktop);
        Check(Math.Abs(nx - 0.5) < 0.001 && Math.Abs(ny - 0.5) < 0.001, "FingersInput.Normalize maps center point to 0.5,0.5");
        Check(Reject(() => FingersInput.Normalize(0, 0, new ComputerRect(0, 0, 0, 100))), "FingersInput.Normalize rejects degenerate desktop bounds");

        var events = new List<string>();
        ComputerSnapshot snap = new ComputerSnapshot("s", "l", new ComputerTarget("win-1", 42, "1:1", "app", new ComputerRect(100, 100, 800, 600), 0, 0), new ComputerOutput("DP-1", new ComputerRect(0, 0, 1920, 1080), 1, 0, 1920, 1080), 200, 200, true);
        ComputerFrame frame = new ComputerFrame { Source = snap, Area = snap.Target.Area, Width = 800, Height = 600, Jpeg = new byte[] { 1 } };

        var blocked = new FingersInput(
            problem: () => "uinput missing",
            moveTo: (x, y, _) => events.Add("move"),
            click: (b, t, _) => events.Add("click"));
        Check(Reject(() => blocked.Execute(new ComputerAction { Action = "click", X = 10, Y = 10, Button = "left" }, frame, null, (x, y) => events.Add("guard"), CancellationToken.None, (x, y) => events.Add("done"))),
            "FingersInput refuses when Fingers.Problem is non-null before guards or input");
        Check(events.Count == 0, "FingersInput emits zero guards or events when blocked");

        var ok = new FingersInput(
            problem: () => null,
            moveTo: (x, y, _) => events.Add("move"),
            click: (b, t, _) => events.Add("click:" + b + ":" + t),
            drag: (fx, fy, tx, ty, _) => events.Add("drag"),
            scroll: (n, _) => events.Add("scroll:" + n),
            keys: (k, _) => { events.Add("keys:" + k); return k != "CTRL+R"; },
            type: (t, _) => { events.Add("type:" + t); return t != "fail"; },
            desktopBounds: () => snap.Output.Area);

        ok.Execute(new ComputerAction { Action = "click", X = 100, Y = 50, Button = "left" }, frame, null,
            (x, y) => events.Add("guard:" + x + "," + y), CancellationToken.None, (x, y) => events.Add("done:" + x + "," + y));
        Check(string.Join("|", events) == "guard:200,200|move|guard:200,150|click:left:1|done:200,150" && ok.LastX == 200 && ok.LastY == 150,
            "FingersInput orders guard, move, guard, click, completed and tracks logical cursor");

        events.Clear();
        ok.Execute(new ComputerAction { Action = "double_click", X = 20, Y = 20, Button = "right" }, frame, null,
            (x, y) => events.Add("guard"), CancellationToken.None, (x, y) => events.Add("done"));
        Check(events.Contains("click:right:2") && events[^1] == "done", "FingersInput sends double right click and completes");

        events.Clear();
        ok.Execute(new ComputerAction { Action = "scroll", X = 20, Y = 20, Amount = -3 }, frame, null,
            (x, y) => { }, CancellationToken.None, (x, y) => events.Add("done"));
        Check(events.Contains("scroll:-3") && events[^1] == "done", "FingersInput delivers signed scroll notches");

        events.Clear();
        ok.Execute(new ComputerAction { Action = "drag", X = 20, Y = 20, EndX = 120, EndY = 120, Duration = 200 }, frame, null,
            (x, y) => { }, CancellationToken.None, (x, y) => events.Add("done:" + x + "," + y));
        Check(events.Contains("drag") && events[^1] == "done:220,220" && ok.LastX == 220 && ok.LastY == 220, "FingersInput drags and tracks end cursor");

        events.Clear();
        ok.Execute(new ComputerAction { Action = "press", Keys = "CTRL+L" }, frame, null,
            (x, y) => events.Add("guard"), CancellationToken.None, (x, y) => events.Add("done"));
        Check(string.Join("|", events) == "guard|keys:CTRL+L|done", "FingersInput delivers allowed key combo");
        Check(Reject(() => ok.Execute(new ComputerAction { Action = "press", Keys = "CTRL+ALT+DEL" }, frame, null, (x, y) => { }, CancellationToken.None)), "FingersInput rejects disallowed key combo");
        Check(Reject(() => ok.Execute(new ComputerAction { Action = "press", Keys = "CTRL+R" }, frame, null, (x, y) => { }, CancellationToken.None)), "FingersInput fails when key delivery returns false");
        Check(Reject(() => ok.Execute(new ComputerAction { Action = "type", Text = "fail" }, frame, null, (x, y) => { }, CancellationToken.None)), "FingersInput fails when text delivery returns false");
        Check(Reject(() => ok.Execute(new ComputerAction { Action = "type", Text = "bad\0text" }, frame, null, (x, y) => { }, CancellationToken.None)), "FingersInput rejects null character in text");
        Check(Reject(() => ok.Execute(new ComputerAction { Action = "click", X = -5, Y = 10, Button = "left" }, frame, null, (x, y) => { }, CancellationToken.None)), "FingersInput rejects out-of-frame click");
        Check(Reject(() => ok.Execute(new ComputerAction { Action = "click", X = 10, Y = 10, Button = "middle" }, frame, null, (x, y) => { }, CancellationToken.None)), "FingersInput rejects unsupported button");
        Check(Reject(() => ok.Execute(new ComputerAction { Action = "scroll", X = 10, Y = 10, Amount = 0 }, frame, null, (x, y) => { }, CancellationToken.None)), "FingersInput rejects zero scroll amount");
    }

    private static void KWinComputerUnitChecks()
    {
        int own = Environment.ProcessId;
        var outputs = new[] { new ComputerOutput("DP-1", new ComputerRect(0, 0, 1920, 1080), 1, 0, 1920, 1080), new ComputerOutput("HDMI-1", new ComputerRect(1920, 0, 1280, 720), 1, 0, 1280, 720) };
        KWinSnapshotState state = new KWinSnapshotState(true, false, "wayland-0|u|kde", 3200, new[]
        {
            Window(1, "own", own, 0, 0, 200, 200, active: true, cls: "other"),
            Window(2, "capri", 100, 0, 0, 200, 200, active: false, cls: "Capri"),
            Window(3, "min", 101, 0, 0, 200, 200, active: false, minimized: true),
            Window(4, "hidden", 102, 0, 0, 200, 200, active: false, shown: false),
            Window(5, "zero", 103, 0, 0, 0, 200, active: false),
            Window(6, "top", 104, 100, 50, 800, 600, active: false, cls: "firefox"),
            Window(7, "active", 105, 2000, 20, 600, 400, active: true, cls: "kate"),
        }, outputs, 1, 2);

        double[] pointer = null;
        int focuses = 0;
        bool focusOk = true;
        Func<ComputerSnapshot, ComputerRect, bool, CancellationToken, byte[]> capturer = (s, a, c, t) => MakePng(2400, 1600);
        var computer = new KWinComputer(() => state, pid => pid == 104 || pid == 105 ? "100:" + pid : null, (s, a, c, t) => capturer(s, a, c, t), id => { focuses++; return focusOk; }, () => pointer);

        ComputerSnapshot snap = computer.Snapshot();
        Check(snap.Target.Address == "active" && snap.Target.Pid == 105 && snap.Output.Name == "HDMI-1" && snap.Active && !snap.HasPointer && double.IsNaN(snap.PointerX) && double.IsNaN(snap.PointerY),
            "KWinComputer skips own/minimized/hidden/zero windows, picks active window, and reports HasPointer=false with NaN instead of 0,0");

        pointer = new[] { 0.5, 0.25 };
        snap = computer.Snapshot("DP-1");
        Check(snap.Target.Address == "top" && !snap.Active && snap.Output.Name == "DP-1" && snap.HasPointer && Math.Abs(snap.PointerX - 1599.5) < 1 && Math.Abs(snap.PointerY - 269.75) < 1,
            "KWinComputer filters by output and converts normalized pointer coordinates across union desktop");

        Check(Reject(() => computer.Snapshot("MISSING")), "KWinComputer rejects disconnected output");
        KWinSnapshotState saved = state;
        state = state with { Live = false };
        Check(Reject(() => computer.Snapshot()), "KWinComputer rejects disconnected KWin bridge");
        state = saved with { Locked = true };
        Check(Reject(() => computer.Snapshot()), "KWinComputer rejects locked session");
        state = saved with { Windows = Array.Empty<KWinWindow>() };
        Check(Reject(() => computer.Snapshot()), "KWinComputer rejects empty window list");
        state = saved;

        var noBirth = new KWinComputer(() => state, pid => null, capturer, id => true, () => null);
        Check(Reject(() => noBirth.Snapshot()), "KWinComputer rejects missing process identity");

        focusOk = false;
        Check(Reject(() => computer.Snapshot("DP-1", focus: true)) && focuses == 1, "KWinComputer fails when focus activation fails");
        focusOk = true;
        var refocus = new KWinComputer(() => state, pid => "100:" + pid, capturer, id =>
        {
            focuses++;
            state = state with { Windows = new[] { Window(6, "top", 104, 100, 50, 800, 600, active: true, cls: "firefox") } };
            return true;
        }, () => null);
        ComputerSnapshot refocused = refocus.Snapshot("DP-1", focus: true);
        Check(focuses == 2 && refocused.Active && refocused.Target.Address == "top", "KWinComputer focus=true activates and re-snapshots target");

        state = saved;
        ComputerSnapshot capSource = computer.Snapshot("HDMI-1");
        ComputerFrame frame = computer.Capture(capSource, true, CancellationToken.None);
        Check(frame.Width == 2048 && frame.Height == 1365 && frame.Jpeg != null && frame.Jpeg.Length > 0 && frame.Jpeg[0] == 0xFF && frame.Jpeg[1] == 0xD8,
            "KWinComputer downscales >2048 px PNG and encodes JPEG");

        capturer = (s, a, c, t) => new byte[] { 1, 2, 3, 4 };
        Check(Reject(() => computer.Capture(capSource, true, CancellationToken.None)), "KWinComputer rejects corrupt PNG bytes");
        capturer = (s, a, c, t) => Array.Empty<byte>();
        Check(Reject(() => computer.Capture(capSource, true, CancellationToken.None)), "KWinComputer rejects empty capture");
        capturer = (s, a, c, t) => new byte[64 * 1024 * 1024 + 1];
        Check(Reject(() => computer.Capture(capSource, true, CancellationToken.None)), "KWinComputer rejects >64 MiB capture");
        capturer = (s, a, c, t) => throw new InvalidOperationException("ScreenShot2 denied");
        Check(Reject(() => computer.Capture(capSource, true, CancellationToken.None)), "KWinComputer surfaces capturer refusal");

        capturer = (s, a, c, t) => { state = state with { FocusEpoch = state.FocusEpoch + 1 }; return MakePng(200, 100); };
        Check(Reject(() => computer.Capture(capSource, true, CancellationToken.None)), "KWinComputer rejects FocusEpoch change mid-capture");
        state = saved;
        capturer = (s, a, c, t) => { state = state with { LayoutEpoch = state.LayoutEpoch + 1 }; return MakePng(200, 100); };
        Check(Reject(() => computer.Capture(capSource, true, CancellationToken.None)), "KWinComputer rejects LayoutEpoch change mid-capture");
        state = saved;
        capturer = (s, a, c, t) => { state = state with { Windows = new[] { Window(7, "active", 105, 2005, 20, 600, 400, active: true, cls: "kate") } }; return MakePng(200, 100); };
        Check(Reject(() => computer.Capture(capSource, true, CancellationToken.None)), "KWinComputer rejects target geometry change mid-capture");

        byte[] multi = MakePng(3200, 1080);
        byte[] rightOnly = KWinComputer.SelectAreaPng(multi, new ComputerRect(0, 0, 3200, 1080), new ComputerRect(1920, 0, 1280, 1080), false);
        using (SKBitmap rightBitmap = SKBitmap.Decode(rightOnly))
            Check(rightBitmap.Width == 1280 && rightBitmap.Height == 1080, "KWinComputer crops uncropped multi-monitor capture to selected output");
        byte[] sameDesk = KWinComputer.SelectAreaPng(multi, new ComputerRect(0, 0, 3200, 1080), new ComputerRect(0, 0, 3200, 1080), false);
        Check(ReferenceEquals(sameDesk, multi), "KWinComputer skips cropping when single desktop equals selected area");
    }

    private static void KWinBridgeEpochChecks()
    {
        KWinBridge.Reset();
        try
        {
            KWinBridge.Hear("Windows", "[1920,[[\"a\",101,0,0,800,600,28,\"A\",\"code\"],[\"b\",102,800,0,800,600,20,\"B\",\"firefox\"]],[[\"DP-1\",0,0,1920,1080,1.5,0]]]");
            long f1 = KWinBridge.FocusEpoch, l1 = KWinBridge.LayoutEpoch;
            Check(f1 == 1 && l1 == 1 && KWinBridge.Outputs().Count == 1 && KWinBridge.Outputs()[0].Name == "DP-1" && KWinBridge.Outputs()[0].Width == 1920 && KWinBridge.Outputs()[0].Scale == 1.5,
                "KWinBridge parses optional outputs array and advances FocusEpoch and LayoutEpoch");

            KWinBridge.Hear("Windows", "[1920,[[\"a\",101,0,0,800,600,28,\"A\",\"code\"],[\"b\",102,800,0,800,600,20,\"B\",\"firefox\"]],[[\"DP-1\",0,0,1920,1080,1.5,0]]]");
            Check(KWinBridge.FocusEpoch == f1 && KWinBridge.LayoutEpoch == l1, "KWinBridge keeps epochs stable on identical Windows payload");

            KWinBridge.Hear("Moved", "[\"b\",102,800,0,800,600,28,\"B\",\"firefox\"]");
            Check(KWinBridge.FocusEpoch == f1 + 1, "KWinBridge Moved advances FocusEpoch when active window changes");

            Check(Reject(() => KWinBridge.Hear("Windows", "[1920,[[\"a\",101,0,0,800,600,28,\"A\",\"code\"]],[[\"DP-1\",0,0,0,1080,1,0]]]")),
                "KWinBridge rejects malformed outputs array atomically");
            Check(KWinBridge.Outputs().Count == 1 && KWinBridge.LayoutEpoch == l1 && KWinBridge.Stack().Count == 2,
                "KWinBridge keeps prior outputs and stack on malformed outputs payload");

            KWinBridge.Hear("Windows", "[3200,[[\"a\",101,0,0,800,600,28,\"A\",\"code\"]],[[\"DP-1\",0,0,1920,1080,1,0],[\"HDMI-1\",1920,0,1280,720,1,0]]]");
            Check(KWinBridge.LayoutEpoch == l1 + 1 && KWinBridge.Outputs().Count == 2 && KWinBridge.FocusEpoch == f1 + 2,
                "KWinBridge advances LayoutEpoch and FocusEpoch when outputs and active window change");
        }
        finally
        {
            KWinBridge.Reset();
        }
    }

    private sealed class FakeDesktop : IComputerDesktop
    {
        internal ComputerSnapshot Current;
        public ComputerSnapshot Snapshot(string output = null, bool focus = false) { return Current; }
        public ComputerFrame Capture(ComputerSnapshot source, bool crop, CancellationToken token) { return new ComputerFrame { Source = Current, Area = Current.Target.Area, Width = 800, Height = 600, Jpeg = new byte[] { 1, 2, 3 } }; }
        public void Move(int x, int y, CancellationToken token) { }
    }

    private sealed class FakeInput : IComputerInput
    {
        internal int Calls;
        public void Execute(ComputerAction action, ComputerFrame frame, IComputerDesktop desktop, Action<double, double> guard, CancellationToken token, Action<double, double> completed = null)
        {
            guard(frame.Source.PointerX, frame.Source.PointerY);
            Calls++;
            (completed ?? guard)(frame.Source.PointerX, frame.Source.PointerY);
        }
    }

    private static void RunnerPointerPolicyChecks()
    {
        Security.Pick(Security.Trusted);
        var desk = new FakeDesktop
        {
            Current = new ComputerSnapshot("s", "l", new ComputerTarget("win-1", 10, "1:1", "kate", new ComputerRect(0, 0, 800, 600), 0, 0),
                new ComputerOutput("DP-1", new ComputerRect(0, 0, 1920, 1080), 1, 0, 1920, 1080), double.NaN, double.NaN, true, HasPointer: false)
        };
        var input = new FakeInput();
        int step = 0;
        var runner = new ComputerRunner
        {
            Desktop = desk,
            Input = input,
            Account = () => "acc",
            Think = (jpeg, system, instruction) =>
            {
                using var doc = JsonDocument.Parse(instruction);
                string id = doc.RootElement.GetProperty("frame").GetString();
                return JsonSerializer.Serialize(new { action = step++ == 0 ? "click" : "done", frame = id, previous_effect = step == 1 ? "none" : "verified", risk = "none", label = "click item", secret = false, x = 50, y = 50, button = "left" });
            }
        };
        string outcome = runner.Run(new ComputerJob { Task = "click", Asked = "click" }, CancellationToken.None);
        Check(input.Calls == 1 && outcome.StartsWith("Screen assessment:"), "ComputerRunner completes click cleanly when HasPointer is false (no fake 0,0)");

        desk.Current = desk.Current with { PointerX = 50, PointerY = 50, HasPointer = true };
        input.Calls = 0;
        runner.Think = (jpeg, system, instruction) =>
        {
            desk.Current = desk.Current with { PointerX = double.NaN, PointerY = double.NaN, HasPointer = false };
            using var doc = JsonDocument.Parse(instruction);
            return JsonSerializer.Serialize(new { action = "click", frame = doc.RootElement.GetProperty("frame").GetString(), previous_effect = "none", risk = "none", label = "click item", secret = false, x = 50, y = 50, button = "left" });
        };
        Check(Reject(() => runner.Run(new ComputerJob { Task = "click", Asked = "click" }, CancellationToken.None)) && input.Calls == 0,
            "ComputerRunner aborts when HasPointer drops from true to false during inference");
    }
}
