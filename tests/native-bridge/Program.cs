using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using CapriDesktop;

internal static class Program
{
    private static int passed;
    private static void Check(bool value, string name) { if (!value) throw new Exception(name); passed++; Console.WriteLine("PASS " + name); }
    private static void Reject(Action action, string name)
    {
        bool rejected = false;
        try { action(); } catch (BrainException) { rejected = true; } catch (IOException) { rejected = true; } catch (InvalidOperationException) { rejected = true; }
        Check(rejected, name);
    }
    private static int Main(string[] args)
    {
        NativeFontBootstrap.Initialize();
        if (args.Length == 1 && args[0] == "--tool-lifecycle") { ToolLifecycleChecks.Run(); return 0; }
        if (args.Length == 4 && args[0] == "--terminal-model") return TerminalModelCheck.Run(args[1], args[2], args[3]);
        if (args.Length == 4 && args[0] == "--native-model") return NativeDesktopCheck.Run(args[1], args[2], args[3]);
        if (args.Length == 4 && args[0] == "--voice") return VoiceCheck(args[1], args[2], args[3]);
        if (args.Length == 3 && args[0] == "--audio") return AudioCheck(args[1], args[2]);
        if (args.Length == 3 && args[0] == "--plan") return PlanCheck(args[1], args[2]);
        if (args.Length == 1 && args[0] == "--requested-vision") { RequestedVisionChecks.Run(); return 0; }
        if (args.Length == 3 && args[0] == "--vision-native") return VisionNativeCheck.Run(args[1], args[2]);
        if (args.Length == 4 && args[0] == "--vision-model") return VisionNativeCheck.Run(args[2], args[3], args[1]);
        if (args.Length == 1 && args[0] == "--vision-routing") { VisionRoutingChecks.Run(); return 0; }
        if (args.Length == 1 && args[0] == "--vision") { VisionChecks.Run(); return 0; }
        if (args.Length == 1 && args[0] == "--click") { ClickPlaybackChecks.Run(); return 0; }
        if (args.Length == 1 && args[0] == "--native-editor") { NativeEditorChecks.Run(); return 0; }
        if (args.Length == 2 && args[0] == "--native-editor-fixture") return NativeEditorFixture.Run(args[1]);
        if (args.Length == 1 && args[0] == "--name-listening") { NameListeningChecks.Run(); return 0; }
        if (args.Length == 1 && args[0] == "--facing") { FacingChecks.Run(); return 0; }
        FacingChecks.Run();
        if (args.Length == 1 && args[0] == "--name-hooks") { NameHookChecks.Run(); return 0; }
        NameHookChecks.Run();
        NativeEditorChecks.Run();
        NameListeningChecks.Run();
        ToolLifecycleChecks.Run();
        TerminalChecks.Run();
        ClickPlaybackChecks.Run();
        VisionChecks.Run();
        RequestedVisionChecks.Run();
        VisionRoutingChecks.Run();
        string catalog = "[{\"type\":\"function\",\"function\":{\"name\":\"open_app\",\"parameters\":{\"type\":\"object\",\"properties\":{\"name\":{\"type\":\"string\"}},\"required\":[\"name\"]}}}]";
        List<KeyValuePair<string, ToolArguments>> calls = new List<KeyValuePair<string, ToolArguments>>();
        Check(PlanBrain.Proposals("{\"text\":\"\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{\"name\":\"kitty\"}}]}", catalog, calls) == "" && calls.Count == 1 && calls[0].Value.Name == "kitty", "typed proposal preserves registered argument");
        foreach (string bad in new[] {
            "{\"text\":\"\",\"calls\":[{\"name\":\"shell\",\"arguments\":{\"name\":\"kitty\"}}]}",
            "{\"text\":\"\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{}}]}",
            "{\"text\":\"\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{\"name\":4}}]}",
            "{\"text\":\"\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{\"name\":\"a\",\"name\":\"b\"}}]}",
            "{\"text\":\"\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{\"name\":\"a\",\"command\":\"echo bad\"}}]}" })
        { int before = calls.Count; Reject(() => PlanBrain.Proposals(bad, catalog, calls), "invalid proposal denied"); Check(calls.Count == before, "rejected proposal has no partial action admission"); }
        foreach (string request in new[] { "restart example.service", "Please restart the user service example.service.", "restart example.service please" })
            Check(LinuxRoutes.ServiceRequested(request, "restart", "example.service"), "affirmative exact service request admitted");
        foreach (string request in new[] { "do not restart example.service", "can you explain restart example.service", "restart another.service", "stop example.service", "restart example.service and stop other.service", "if it fails restart example.service", "restart exampleXservice", "restart Example.service" })
            Check(!LinuxRoutes.ServiceRequested(request, "restart", "example.service"), "negative conditional mismatched or compound service request denied");
        Stopwatch routeClock = Stopwatch.StartNew();
        KeyValuePair<string, ToolArguments> slowRoute = LinuxRoutes.Request("check " + string.Concat(Enumerable.Repeat("status ", 4000)) + "x");
        routeClock.Stop();
        Check(slowRoute.Key == null && routeClock.ElapsedMilliseconds < 1000, "pathological service status route times out safely");
        Check(!SelfTools.InstallAsked(new ToolArguments { Asked = "hey" + string.Concat(Enumerable.Repeat(" ,", 4000)) + "x" }), "pathological install request returns false");
        Check(TerminalJobs.Intent(new ToolArguments { Asked = "please " + string.Concat(Enumerable.Repeat("please ", 4000)) + "x", Command = "echo hi" }) != null, "pathological terminal intent fails closed");
        var gameJob = new ComputerJob { Asked = "play" + string.Concat(Enumerable.Repeat(" the", 2000)) + " x", Binding = new ComputerSnapshot("s", "l", new ComputerTarget("0x1", 1, "b", "Mines", new ComputerRect(0, 0, 10, 10), 1, 1, false), new ComputerOutput("O", new ComputerRect(0, 0, 10, 10), 1, 0, 10, 10), 0, 0, true, 1, 1) };
        Check(!MacFingers.GameMatches(gameJob), "pathological mac game request does not match");
        Check(MiniPlayer.LinuxSong("org.mpris.MediaPlayer2.test", "\"xesam:title\" variant string \"" + new string('a', 50000)) == null, "unclosed mpris title returns null safely");
        MiniPlayer.Song parsedSong = MiniPlayer.LinuxSong("org.mpris.MediaPlayer2.test", "\"xesam:title\" variant string \"Track\" \"xesam:artist\" variant array [ string \"Artist\" ] \"PlaybackStatus\" variant string \"Playing\"");
        Check(parsedSong != null && parsedSong.Title == "Track" && parsedSong.Artist == "Artist" && parsedSong.Playing, "valid mpris metadata still parses");
        Action<string> originalRun = Hands.Run;
        string opened = null;
        try
        {
            Hands.Run = address => opened = address;
            Check(LinuxRoutes.Website(new ToolArguments { Site = "http://localhost:8123/test", Asked = "open http://localhost:8123/test" }).StartsWith("Opened") && opened == "http://localhost:8123/test", "explicit exact loopback URL uses native browser route");
            opened = null;
            foreach (string request in new[] { "open something", "do not open http://localhost:8123/test", "open http://localhost:8124/test" })
                Check(!LinuxRoutes.Website(new ToolArguments { Site = "http://localhost:8123/test", Asked = request }).StartsWith("Opened") && opened == null, "unrequested or mismatched local URL cannot launch");
            Check(LinuxRoutes.Website(new ToolArguments { Site = "https://example.com", Asked = "open https://example.com" }) == null, "public URL validation remains upstream-owned");
        }
        finally { Hands.Run = originalRun; }
        using (MemoryStream bytes = new MemoryStream(Encoding.UTF8.GetBytes("bounded\nnext\n")))
        using (StreamReader reader = new StreamReader(bytes)) Check(Bridge.ReadLine(reader, 7) == "bounded" && Bridge.ReadLine(reader, 7) == "next", "bounded framing preserves message boundaries");
        using (MemoryStream bytes = new MemoryStream(Encoding.UTF8.GetBytes(new string('x', 10000))))
        using (StreamReader reader = new StreamReader(bytes)) Reject(() => Bridge.ReadLine(reader, 32), "oversized bridge line is rejected while reading");
        Check(Bridge.ErrorTail(null) == null, "null process returns null stderr tail");
        using (Process stderrChild = new Process
        {
            StartInfo = new ProcessStartInfo("/bin/sh")
            {
                UseShellExecute = false,
                RedirectStandardError = true,
                CreateNoWindow = true
            }
        })
        {
            stderrChild.StartInfo.ArgumentList.Add("-c");
            stderrChild.StartInfo.ArgumentList.Add("i=1; while [ $i -le 15 ]; do echo \"err-line-$i\" >&2; i=$((i+1)); done; echo 'auth https://auth.openai.com/api/accounts/authorize?code=secret_token&state=xyz' >&2");
            stderrChild.Start();
            Bridge.WatchStderr(stderrChild);
            if (!stderrChild.WaitForExit(5000)) throw new TimeoutException();
            stderrChild.WaitForExit();
            string tail = Bridge.ErrorTail(stderrChild);
            Check(tail != null && !tail.Contains("err-line-1 |") && tail.Contains("err-line-15"), "bounded stderr tail keeps only newest diagnostic lines");
            Check(tail != null && !tail.Contains("secret_token") && tail.Contains("https://auth.openai.com/api/accounts/authorize?[redacted]"), "stderr tail redacts URL query secrets");
        }
        string prevSmoke = CapriDesktop.Program.Smoke, prevLog = Brain.LogPath;
        bool prevCatching = CapriDesktop.Program.Catching;
        string guardDir = Path.Combine(Path.GetTempPath(), "capri-guard-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(guardDir);
        string guardLog = Path.Combine(guardDir, "errors.txt");
        try
        {
            CapriDesktop.Program.Smoke = guardDir;
            CapriDesktop.Program.Catching = false;
            bool rethrownAsync = false;
            try { System.Threading.Tasks.Task.Run(() => CapriDesktop.Program.GuardAsync(async () => { await System.Threading.Tasks.Task.Yield(); throw new InvalidOperationException("async smoke fault"); })).GetAwaiter().GetResult(); }
            catch (InvalidOperationException) { rethrownAsync = true; }
            Check(rethrownAsync, "GuardAsync rethrows during smoke runs when Catching is false");
            Brain.LogPath = guardLog;
            CapriDesktop.Program.Catching = true;
            System.Threading.Tasks.Task.Run(() => CapriDesktop.Program.GuardAsync(async () => { await System.Threading.Tasks.Task.Yield(); throw new FormatException("async runtime fault"); })).GetAwaiter().GetResult();
            string written = File.Exists(guardLog) ? File.ReadAllText(guardLog) : "";
            Check(written.Contains("FormatException: async runtime fault"), "GuardAsync catches and logs runtime exceptions without crashing");
            string prevWritten = File.Exists(guardLog) ? File.ReadAllText(guardLog) : "";
            bool macRefused = false;
            try { MacAppUpdater.Pick("{not json", new Version(1, 0, 0), MacAppUpdater.SiliconName); }
            catch (AppImageUpdateException) { macRefused = true; }
            string afterMac = File.Exists(guardLog) ? File.ReadAllText(guardLog) : "";
            Check(macRefused && afterMac.Length > prevWritten.Length && afterMac.Contains("mac updater") && afterMac.Contains("SerializationException"), "MacAppUpdater logs malformed release JSON before refusing it");
            Func<string[], string, bool> prevTake = Eyes.Take;
            string beforeEyes = afterMac;
            try
            {
                Eyes.Take = (tool, path) =>
                {
                    if (tool[0] == "bad-tool") throw new IOException("missing fixture");
                    File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
                    return true;
                };
                byte[] shot = Eyes.Screenshot(new List<string[]> { new[] { "bad-tool" }, new[] { "good-tool" } }, false);
                string afterEyes = File.Exists(guardLog) ? File.ReadAllText(guardLog) : "";
                Check(shot != null && shot.Length == 3 && afterEyes.Length > beforeEyes.Length && afterEyes.Contains("bad-tool") && afterEyes.Contains("IOException"), "Eyes logs fallback screenshot tool failures and still tries the next tool");
            }
            finally { Eyes.Take = prevTake; }
        }
        finally
        {
            CapriDesktop.Program.Smoke = prevSmoke;
            CapriDesktop.Program.Catching = prevCatching;
            Brain.LogPath = prevLog;
            try { Directory.Delete(guardDir, true); } catch { }
        }
        if (OperatingSystem.IsLinux())
        {
            string identity = LinuxProcess.Identity(Environment.ProcessId);
            Check(identity.Split(':').Length >= 7, "exact process identity includes executable");
            Reject(() => LinuxProcess.ForceClose(Environment.ProcessId, identity), "self force close denied");
            using Process child = Process.Start(new ProcessStartInfo("/usr/bin/sleep", "30") { UseShellExecute = false });
            try
            {
                string bound = LinuxProcess.Identity(child.Id);
                Reject(() => LinuxProcess.ForceClose(child.Id, bound + "changed"), "mismatched executable ticket sends no signal");
                Check(!child.HasExited, "mismatch leaves disposable target alive");
                LinuxProcess.ForceClose(child.Id, bound);
                Check(child.WaitForExit(3000), "exact pidfd closes disposable target");
            }
            finally { if (!child.HasExited) child.Kill(); }
        }
        Console.WriteLine("PASS total=" + passed);
        return 0;
    }

    private static int AudioCheck(string wave, string output)
    {
        byte[] wav = File.ReadAllBytes(wave);
        string failed = null; SpeechAudio.Failed += message => failed = message;
        Stopwatch clock = Stopwatch.StartNew();
        SpeechAudio.Play(wav);
        Check(SpeechAudio.Busy && SpeechAudio.MicrophoneHeld, "actual playback child holds microphone gate");
        while (SpeechAudio.Busy && clock.ElapsedMilliseconds < 15000) Thread.Sleep(20);
        Check(!SpeechAudio.Busy && failed == null, "actual PulseAudio playback drains without error");
        long drained = clock.ElapsedMilliseconds;
        Check(drained >= Voice.Seconds(wav) * 700, "audio completion follows device drain rather than stdin write");
        SpeechAudio.Play(wav); Thread.Sleep(100); SpeechAudio.Stop();
        Check(!SpeechAudio.Busy, "Stop retires the playback child immediately");
        File.WriteAllText(output, JsonSerializer.Serialize(new { seconds = Voice.Seconds(wav), drainMilliseconds = drained, stopPassed = true, humanListening = "unverified", microphoneOpened = false }));
        return 0;
    }

    private static int PlanCheck(string settings, string directory)
    {
        Directory.CreateDirectory(directory);
        using JsonDocument config = JsonDocument.Parse(File.ReadAllText(settings));
        JsonElement c = config.RootElement;
        string Get(string name) { return c.GetProperty(name).GetString(); }
        PlanBrain plan = new PlanBrain(Get("PlanPython"), Get("PlanAccounts"), Get("PlanModel"), Get("PlanVisionModel"), Get("PlanEffort"), Get("PlanVisionEffort"), 256, 1024, c.TryGetProperty("OwnPlanAccount", out JsonElement owned) && owned.GetBoolean());
        string prompt = "For this public integration test, reply exactly CAPRI-42. Remember this public marker for the next message.";
        var messages = new List<ChatMessage> { new ChatMessage("system", "You are testing a desktop chat adapter with public fixtures. Never execute tools."), new ChatMessage("user", prompt) };
        var calls = new List<KeyValuePair<string, ToolArguments>>();
        int deltas = 0;
        Stopwatch clock = Stopwatch.StartNew();
        string answer = plan.Complete(Get("PlanModel"), messages, null, calls, 256, text => deltas++, "chat");
        Check(answer.Contains("CAPRI-42") && deltas > 0, "real selected model streams and completes public marker");
        messages.Add(new ChatMessage("assistant", answer)); messages.Add(new ChatMessage("user", "What was the public marker? Reply with only the marker."));
        string followup = plan.Complete(Get("PlanModel"), messages, null, calls, 128, null, "chat");
        Check(followup.Contains("CAPRI-42"), "real follow-up retains only fresh public context");
        string catalog = "[{\"type\":\"function\",\"function\":{\"name\":\"open_app\",\"parameters\":{\"type\":\"object\",\"properties\":{\"name\":{\"type\":\"string\"}},\"required\":[\"name\"]}}}]";
        string proposed = plan.Complete(Get("PlanModel"), new List<ChatMessage> { new ChatMessage("user", "Propose opening Fastfetch using the provided open_app function. This is a dry-run proposal only.") }, catalog, calls, 256, null, "actions");
        Check(calls.Count == 1 && calls[0].Key == "open_app" && calls[0].Value.Name.Equals("Fastfetch", StringComparison.OrdinalIgnoreCase), "real model action proposal passes typed schema without execution");
        bool cancelled = false; int cancelledDeltas = 0;
        try { plan.Complete(Get("PlanModel"), new List<ChatMessage> { new ChatMessage("user", "Count from 1 to 200, one number per line, with no introduction.") }, null, new List<KeyValuePair<string, ToolArguments>>(), 1024, text => { if (++cancelledDeltas == 2) plan.Cancel(); }, "chat"); }
        catch (Exception) { cancelled = cancelledDeltas >= 2; }
        Check(cancelled, "real streamed response cancelled before terminal completion");
        File.WriteAllText(Path.Combine(directory, "receipt.json"), JsonSerializer.Serialize(new { model = Get("PlanModel"), answer, followup, deltas, cancelledDeltas, cancelled, action = calls[0].Key, actionExecuted = false, milliseconds = clock.ElapsedMilliseconds, privateHistorySent = false }));
        return 0;
    }

    private static int VoiceCheck(string python, string profile, string directory)
    {
        Directory.CreateDirectory(directory);
        using OwnedSpeaker speaker = new OwnedSpeaker { Python = python, Profile = profile, Cache = Path.Combine(directory, "cache") };
        var records = new List<object>();
        foreach (string text in new[] { "Capri microphone test is ready.", string.Join(" ", Enumerable.Repeat("The local voice test is ready.", 16)) })
        {
            Stopwatch clock = Stopwatch.StartNew();
            byte[] wav = speaker.Speak(text);
            string path = Path.Combine(directory, "public-" + records.Count + ".wav"); File.WriteAllBytes(path, wav);
            records.Add(new { characters = text.Length, milliseconds = clock.ElapsedMilliseconds, seconds = Voice.Seconds(wav), bytes = wav.Length, file = Path.GetFileName(path) });
        }
        File.WriteAllText(Path.Combine(directory, "receipt.json"), JsonSerializer.Serialize(records));
        Console.WriteLine(JsonSerializer.Serialize(records));
        return 0;
    }
}
