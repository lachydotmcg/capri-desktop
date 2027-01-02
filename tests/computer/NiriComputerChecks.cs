using System;
using System.IO;
using System.Text;
using System.Threading;
using Avalonia;
using CapriDesktop;
using SkiaSharp;

internal static class NiriComputerChecks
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
    }

    private static byte[] MakePng(int width, int height)
    {
        using SKBitmap bitmap = new SKBitmap(width, height);
        bitmap.Erase(new SKColor(40, 120, 200));
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static NiriSnapshotData MakeData(
        long focusEpoch = 1,
        long layoutEpoch = 1,
        bool ready = true,
        NiriWindow[] windows = null,
        NiriOutput[] outputs = null,
        NiriWorkspace[] workspaces = null)
    {
        outputs ??= new[] { new NiriOutput("DP-1", new Rect(1920, 0, 1280, 720), 1.5, 0, 1920, 1080) };
        workspaces ??= new[] { new NiriWorkspace(10, "DP-1", true), new NiriWorkspace(11, "DP-1", false) };
        windows ??= new[]
        {
            new NiriWindow(1, "Capri", 10, true, new NiriLayout(new Point(0, 0), new Size(200, 200), default), 9999, "Capri", false),
            new NiriWindow(2, "Capri.Niri." + Environment.ProcessId + ".abc", 10, true, new NiriLayout(new Point(0, 0), new Size(200, 200), default), 9998, "Capri", false),
            new NiriWindow(3, "other-own", 10, true, new NiriLayout(new Point(0, 0), new Size(200, 200), default), Environment.ProcessId, "Own", false),
            new NiriWindow(4, "registered-own", 10, true, new NiriLayout(new Point(0, 0), new Size(200, 200), default), 4444, "Own", false),
            new NiriWindow(5, "hidden-inactive", 11, false, new NiriLayout(new Point(50, 50), new Size(400, 300), default), 5555, "Other", false),
            new NiriWindow(6, "editor", 10, false, new NiriLayout(new Point(100, 50), new Size(600, 400), default), 6666, "Notes", true)
        };
        NiriWindow focused = Array.Find(windows, w => w.Focused);
        return new NiriSnapshotData(outputs, workspaces, windows, focused, focusEpoch, layoutEpoch, 1, ready);
    }

    internal static void Run()
    {
        passed = 0;

        NiriOutput output = new NiriOutput("DP-1", new Rect(1920, 0, 1280, 720), 1.5, 0, 1920, 1080);
        NiriMap map = new NiriMap(output, new PixelRect(1920, 0, 1920, 1080));
        NiriWindow win = new NiriWindow(6, "editor", 10, false, new NiriLayout(new Point(100, 50), new Size(1400, 800), default), 6666, "Notes", true);
        ComputerRect clipped = NiriComputer.WindowArea(map, win);
        Check(clipped == new ComputerRect(2020, 50, 1180, 670), "niri WindowArea maps workspace-relative layout via NiriMap and clips to output");

        NiriSnapshotData state = MakeData();
        bool? locked = false;
        Func<int, string> birth = pid => "1000:" + pid;
        byte[] png = MakePng(640, 480);
        NiriComputer computer = new NiriComputer(
            () => state,
            birth,
            (src, area, crop, ct) => png,
            (id, ct) => { },
            null,
            () => locked,
            app => app == "registered-own",
            null,
            "niri-test-session");

        ComputerSnapshot snap = computer.Snapshot();
        Check(snap.Target.Address == "niri:6" && snap.Target.Pid == 6666 && snap.Target.App == "editor" && snap.Active, "niri Snapshot skips own PID/app and registered own apps and picks focused active window");
        Check(snap.Target.Area == new ComputerRect(2020, 50, 600, 400) && snap.Output.Name == "DP-1" && snap.Output.PixelWidth == 1920 && snap.Output.PixelHeight == 1080, "niri Snapshot maps window area and output metadata accurately");
        Check(!computer.HasPointer && !snap.HasPointer && double.IsNaN(snap.PointerX) && double.IsNaN(snap.PointerY), "niri Snapshot does not fake (0, 0) pointer when unavailable");

        locked = true;
        Check(Reject(() => computer.Snapshot()), "niri Snapshot refuses while session is locked");
        locked = false;

        state = MakeData(ready: false);
        Check(Reject(() => computer.Snapshot()), "niri Snapshot refuses when window state is not ready");

        state = MakeData(windows: new[] { new NiriWindow(1, "Capri", 10, true, new NiriLayout(new Point(0, 0), new Size(200, 200), default), 9999, "Capri", true) });
        Check(Reject(() => computer.Snapshot()), "niri Snapshot refuses when only own windows exist");

        state = MakeData();
        NiriComputer noBirth = new NiriComputer(() => state, pid => "", (s, a, c, ct) => png, null, null, () => false, null, null, "s");
        Check(Reject(() => noBirth.Snapshot()), "niri Snapshot refuses when process birth identity is missing");

        Check(Reject(() => computer.Snapshot("HDMI-9")), "niri Snapshot refuses an unknown output");

        ulong focusedRequested = 0;
        NiriWindow unfocusedWin = new NiriWindow(6, "editor", 10, false, new NiriLayout(new Point(100, 50), new Size(600, 400), default), 6666, "Notes", false);
        state = MakeData(windows: new[] { unfocusedWin });
        NiriComputer focuser = new NiriComputer(
            () => state,
            birth,
            (s, a, c, ct) => png,
            (id, ct) =>
            {
                focusedRequested = id;
                state = MakeData(focusEpoch: 1, windows: new[] { unfocusedWin with { Focused = true } });
            },
            null,
            () => false,
            null,
            null,
            "niri-test-session");
        ComputerSnapshot refocused = focuser.Snapshot(null, true);
        Check(focusedRequested == 6 && refocused.Active && refocused.Target.Address == "niri:6", "niri Snapshot with focus=true calls FocusWindow and re-snapshots");

        state = MakeData(windows: new[] { unfocusedWin });
        NiriComputer badFocuser = new NiriComputer(
            () => state,
            birth,
            (s, a, c, ct) => png,
            (id, ct) => { },
            null,
            () => false,
            null,
            null,
            "niri-test-session");
        Check(Reject(() => badFocuser.Snapshot(null, true)), "niri Snapshot with focus=true fails if window never gained focus");

        state = MakeData();
        ComputerFrame captured = computer.Capture(snap, true, CancellationToken.None);
        Check(captured.Width == 640 && captured.Height == 480 && captured.Jpeg.Length > 2 && captured.Jpeg[0] == 0xFF && captured.Jpeg[1] == 0xD8, "niri Capture encodes valid PNG into JPEG");

        byte[] largePng = MakePng(2600, 1300);
        NiriComputer scaler = new NiriComputer(() => state, birth, (s, a, c, ct) => largePng, null, null, () => false, app => app == "registered-own", null, "niri-test-session");
        ComputerFrame scaled = scaler.Capture(snap, true, CancellationToken.None);
        Check(scaled.Width == 2048 && scaled.Height == 1024 && scaled.Jpeg[0] == 0xFF && scaled.Jpeg[1] == 0xD8, "niri Capture downscales screenshots exceeding 2048 px while preserving aspect ratio");

        NiriComputer focusDrift = new NiriComputer(
            () => state,
            birth,
            (s, a, c, ct) => { state = MakeData(focusEpoch: 2); return png; },
            null,
            null,
            () => false,
            app => app == "registered-own",
            null,
            "niri-test-session");
        Check(Reject(() => focusDrift.Capture(snap, true, CancellationToken.None)), "niri Capture rejects mid-capture FocusEpoch change");

        state = MakeData();
        NiriComputer layoutDrift = new NiriComputer(
            () => state,
            birth,
            (s, a, c, ct) => { state = MakeData(layoutEpoch: 2); return png; },
            null,
            null,
            () => false,
            app => app == "registered-own",
            null,
            "niri-test-session");
        Check(Reject(() => layoutDrift.Capture(snap, true, CancellationToken.None)), "niri Capture rejects mid-capture LayoutEpoch change");

        state = MakeData();
        NiriComputer geomDrift = new NiriComputer(
            () => state,
            birth,
            (s, a, c, ct) =>
            {
                state = MakeData(windows: new[] { new NiriWindow(6, "editor", 10, false, new NiriLayout(new Point(140, 50), new Size(600, 400), default), 6666, "Notes", true) });
                return png;
            },
            null,
            null,
            () => false,
            app => app == "registered-own",
            null,
            "niri-test-session");
        Check(Reject(() => geomDrift.Capture(snap, true, CancellationToken.None)), "niri Capture rejects mid-capture geometry change");

        state = MakeData();
        byte[] corrupt = Encoding.ASCII.GetBytes("not a png");
        NiriComputer badPng = new NiriComputer(() => state, birth, (s, a, c, ct) => corrupt, null, null, () => false, app => app == "registered-own", null, "niri-test-session");
        Check(Reject(() => badPng.Capture(snap, true, CancellationToken.None)), "niri Capture rejects corrupt PNG bytes");

        byte[] oversized = new byte[NiriComputer.MaxPngBytes + 1];
        NiriComputer bigPng = new NiriComputer(() => state, birth, (s, a, c, ct) => oversized, null, null, () => false, app => app == "registered-own", null, "niri-test-session");
        Check(Reject(() => bigPng.Capture(snap, true, CancellationToken.None)), "niri Capture rejects oversized PNG exceeding 64 MiB");

        NiriComputer refusedCap = new NiriComputer(() => state, birth, (s, a, c, ct) => throw new InvalidOperationException("niri screenshot action is unsupported"), null, null, () => false, app => app == "registered-own", null, "niri-test-session");
        Check(Reject(() => refusedCap.Capture(snap, true, CancellationToken.None)), "niri Capture propagates honest capturer refusal");

        Check(Reject(() => computer.Move(100, 200, CancellationToken.None)), "niri Move refuses honestly when no input backend is wired");

        (int X, int Y) moved = default;
        NiriComputer mover = new NiriComputer(() => state, birth, (s, a, c, ct) => png, null, null, () => false, app => app == "registered-own", (x, y, ct) => moved = (x, y), "niri-test-session");
        mover.Move(2200, 300, CancellationToken.None);
        ComputerSnapshot afterMove = mover.Snapshot();
        Check(moved == (2200, 300) && mover.HasPointer && afterMove.HasPointer && afterMove.PointerX == 2200 && afterMove.PointerY == 300, "niri Move delegates and updates tracked pointer only after success");

        NiriSnapshotData multiOutput = MakeData(outputs: new[]
        {
            new NiriOutput("DP-1", new Rect(0, 0, 1920, 1080), 1, 0, 1920, 1080),
            new NiriOutput("HDMI-1", new Rect(1920, -100, 1280, 720), 1, 0, 1280, 720)
        });
        Check(NiriComputer.UnionArea(multiOutput) == new ComputerRect(0, -100, 3200, 1180), "niri UnionArea computes multi-monitor bounding union");
        Check(NiriComputer.UnionArea(null) == new ComputerRect(0, 0, 0, 0) && NiriComputer.DesktopArea(null) == new ComputerRect(0, 0, 0, 0), "niri UnionArea and DesktopArea return zero rect when unavailable");

        Check(ComputerJobs.ResolveBackend(false, false, false, true) == "niri", "ComputerJobs routes to niri when only niri is supported");
        Check(ComputerJobs.ResolveBackend(false, false, true, true) == "kwin", "ComputerJobs prefers kwin over niri");
        Check(ComputerJobs.ResolveBackend(false, true, true, true) == "hyprland", "ComputerJobs prefers hyprland over kwin and niri");
        Check(ComputerJobs.ResolveBackend(true, true, true, true) == "mac", "ComputerJobs prefers mac over Linux backends");
        Check(ComputerJobs.ResolveBackend(false, false, false, false) == null, "ComputerJobs returns null when no native backend is supported");
        Check(!ComputerJobs.NiriSupported, "ComputerJobs.NiriSupported is false when no NiriDesktop is active");

        Console.WriteLine("PASS niri computer checks=" + passed);
    }
}
