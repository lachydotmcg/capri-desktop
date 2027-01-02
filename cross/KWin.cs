using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Tmds.DBus.Protocol;

namespace CapriDesktop
{
    internal sealed record KWinOutput(string Name, int X, int Y, int Width, int Height, double Scale, int Transform);

    // One window as KWin last told her: its id is KWin's internalId, given a small number of hers so it fits a Spot.
    internal sealed class KWinWindow
    {
        internal long Id;
        internal string Key;
        internal int Pid;
        internal PixelRect Bounds;
        internal bool Minimized, FullScreen, Shown, Active, Normal;
        internal string Title, Class;
    }

    // XWayland apps, like her, can't see native Wayland windows, so on KDE's Wayland a KWin script she loads tells her
    // instead. It calls her over the session bus, at her own unique name, with the whole stack (top first) whenever it
    // changes, and with just the one window while it's being moved, so she can stay seated on it mid-drag.
    internal static class KWinBridge
    {
        private const string Plugin = "capri-bridge";
        private const string ObjectPath = "/app/capri/KWin";
        private const string Interface = "app.capri.KWin";
        // gate guards starting and stopping; data guards the stack, which the bus thread writes while Start waits on KWin.
        private static readonly object gate = new object();
        private static readonly object data = new object();
        private static readonly Dictionary<string, long> ids = new Dictionary<string, long>();
        private static List<KWinWindow> stack = new List<KWinWindow>();
        private static List<KWinOutput> outputs = new List<KWinOutput>();
        private static DBusConnection connection;
        private static string scriptPath;
        private static string activeKey;
        private static long nextId = 1, focusEpoch, layoutEpoch;
        internal static double Width;
        internal static volatile bool Heard;
        internal static string Trouble;

        internal static bool Wanted
        {
            get
            {
                return OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") != null
                    && (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").IndexOf("KDE", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        internal static bool Live { get { return connection != null && Heard; } }

        internal static bool Start()
        {
            lock (gate)
            {
                if (connection != null) return true;
                if (!Wanted) return false;
                DBusConnection made = null;
                try
                {
                    string address = DBusAddress.Session;
                    if (string.IsNullOrEmpty(address)) return false;
                    made = new DBusConnection(address);
                    DBusConnection connecting = made;
                    Task.Run(() => connecting.ConnectAsync().AsTask()).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                    made.AddMethodHandler(new Handler());
                    scriptPath = Path.Combine(Folder(), Plugin + "-" + Environment.ProcessId + ".js");
                    File.WriteAllText(scriptPath, Script(made.UniqueName));
                    // A bridge left by a Capri that crashed would call a name nobody holds any more, so it goes first.
                    Call(made, "/Scripting", "org.kde.kwin.Scripting", "unloadScript", Plugin);
                    int id = Load(made, scriptPath);
                    if (id < 0) throw new InvalidOperationException("KWin didn't load her window script.");
                    Call(made, "/Scripting/Script" + id, "org.kde.kwin.Script", "run", null);
                    connection = made;
                    made = null;
                    AppDomain.CurrentDomain.ProcessExit += delegate { Stop(); };
                }
                catch (Exception error) { Trouble = error.GetType().Name + ": " + error.Message; Console.Error.WriteLine("Capri: KWin bridge failed, " + Trouble); return false; }
                finally { made?.Dispose(); }
            }
            // The script sends the whole stack as soon as it runs.
            for (int i = 0; i < 20 && !Heard; i++) System.Threading.Thread.Sleep(50);
            return true;
        }

        internal static void Stop()
        {
            lock (gate)
            {
                if (connection == null) return;
                try { Call(connection, "/Scripting", "org.kde.kwin.Scripting", "unloadScript", Plugin); }
                catch (Exception) { }
                try { if (scriptPath != null) File.Delete(scriptPath); }
                catch (Exception) { }
                connection.Dispose();
                connection = null;
                Heard = false;
            }
        }

        internal static List<KWinWindow> Stack()
        {
            lock (data) return new List<KWinWindow>(stack);
        }

        internal static KWinWindow Get(long id)
        {
            lock (data) foreach (KWinWindow window in stack) if (window.Id == id) return window;
            return null;
        }

        internal static List<KWinOutput> Outputs()
        {
            lock (data) return new List<KWinOutput>(outputs);
        }

        internal static long FocusEpoch { get { lock (data) return focusEpoch; } }
        internal static long LayoutEpoch { get { lock (data) return layoutEpoch; } }

        // Switching, minimizing and closing go through a one-line script too, since only KWin can do them to Wayland windows.
        internal static bool Act(long id, string action)
        {
            KWinWindow window = Get(id);
            DBusConnection talk = connection;
            if (window == null || talk == null) return false;
            string body = action == "minimize" ? "w.minimized = true;" : action == "close" ? "w.closeWindow();" : "w.minimized = false; workspace.activeWindow = w;";
            string tag = Plugin + "-act-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            string path = Path.Combine(Folder(), tag + ".js");
            try
            {
                File.WriteAllText(path, "var l = workspace.windowList(); for (var i = 0; i < l.length; i++) { var w = l[i]; if (String(w.internalId) == " + JsonSerializer.Serialize(window.Key) + ") { " + body + " break; } }");
                int script = Load(talk, path, tag);
                if (script < 0) return false;
                Call(talk, "/Scripting/Script" + script, "org.kde.kwin.Script", "run", null);
                System.Threading.Thread.Sleep(150);
                Call(talk, "/Scripting", "org.kde.kwin.Scripting", "unloadScript", tag);
                return true;
            }
            catch (Exception error) { Brain.Log("kwin", -1, error.Message); return false; }
            finally
            {
                try { File.Delete(path); }
                catch (Exception) { }
            }
        }

        // Her scripts go in the session's own runtime folder, which only you can open, rather than the shared /tmp, where
        // someone else on the PC could swap one before KWin reads it.
        private static string Folder()
        {
            string runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            return !string.IsNullOrEmpty(runtime) && Directory.Exists(runtime) ? runtime : Path.GetTempPath();
        }

        private static int Load(DBusConnection talk, string path, string plugin = Plugin)
        {
            using MessageWriter writer = talk.GetMessageWriter();
            writer.WriteMethodCallHeader(destination: "org.kde.KWin", path: "/Scripting", @interface: "org.kde.kwin.Scripting", member: "loadScript", signature: "ss");
            writer.WriteString(path);
            writer.WriteString(plugin);
            MessageBuffer message = writer.CreateMessage();
            return Task.Run(() => talk.CallMethodAsync(message, (reply, _) => reply.GetBodyReader().ReadInt32())).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
        }

        private static void Call(DBusConnection talk, string path, string face, string member, string text)
        {
            using MessageWriter writer = talk.GetMessageWriter();
            writer.WriteMethodCallHeader(destination: "org.kde.KWin", path: path, @interface: face, member: member, signature: text == null ? null : "s");
            if (text != null) writer.WriteString(text);
            MessageBuffer message = writer.CreateMessage();
            Task.Run(() => talk.CallMethodAsync(message)).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
        }

        private static long IdOf(string key)
        {
            long id;
            if (!ids.TryGetValue(key, out id)) ids[key] = id = nextId++;
            return id;
        }

        private static KWinWindow ParseRow(JsonElement row)
        {
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() < 9)
                throw new InvalidDataException("KWin window row must have 9 items.");
            int flags = row[6].GetInt32();
            return new KWinWindow
            {
                Key = row[0].GetString() ?? "",
                Pid = row[1].GetInt32(),
                Bounds = new PixelRect(row[2].GetInt32(), row[3].GetInt32(), Math.Max(0, row[4].GetInt32()), Math.Max(0, row[5].GetInt32())),
                Minimized = (flags & 1) != 0,
                FullScreen = (flags & 2) != 0,
                Shown = (flags & 4) != 0,
                Active = (flags & 8) != 0,
                Normal = (flags & 16) != 0,
                Title = row[7].GetString() ?? "",
                Class = row[8].GetString() ?? "",
            };
        }

        private static KWinOutput ParseOutputRow(JsonElement row)
        {
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() < 5)
                throw new InvalidDataException("KWin output row must have at least 5 items.");
            string name = row[0].GetString() ?? "";
            int x = row[1].GetInt32(), y = row[2].GetInt32(), width = row[3].GetInt32(), height = row[4].GetInt32();
            double scale = row.GetArrayLength() > 5 ? row[5].GetDouble() : 1;
            int transform = row.GetArrayLength() > 6 ? row[6].GetInt32() : 0;
            if (string.IsNullOrWhiteSpace(name) || width <= 0 || height <= 0 || !double.IsFinite(scale) || scale <= 0 || transform < 0 || transform > 7)
                throw new InvalidDataException("KWin output row has invalid geometry.");
            return new KWinOutput(name, x, y, width, height, scale, transform);
        }

        private static bool SameOutputs(List<KWinOutput> left, List<KWinOutput> right)
        {
            if (left.Count != right.Count) return false;
            for (int i = 0; i < left.Count; i++) if (left[i] != right[i]) return false;
            return true;
        }

        private static string ActiveKeyOf(List<KWinWindow> rows)
        {
            foreach (KWinWindow window in rows) if (window.Active) return window.Key;
            return null;
        }

        // "Windows" carries [screen width, [rows...]], "Moved" one row; a row is [id, pid, x, y, w, h, flags, title, class].
        internal static void Hear(string member, string json)
        {
            using JsonDocument parsed = JsonDocument.Parse(json);
            JsonElement root = parsed.RootElement;
            if (member == "Windows")
            {
                if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() < 2 || root[1].ValueKind != JsonValueKind.Array)
                    throw new InvalidDataException("KWin Windows payload must contain [width, rows].");
                double width = root[0].GetDouble();
                if (!double.IsFinite(width) || width < 0) throw new InvalidDataException("KWin width must be finite and non-negative.");
                List<KWinWindow> fresh = new List<KWinWindow>();
                foreach (JsonElement row in root[1].EnumerateArray()) fresh.Add(ParseRow(row));
                List<KWinOutput> freshOutputs = null;
                if (root.GetArrayLength() >= 3 && root[2].ValueKind != JsonValueKind.Null)
                {
                    if (root[2].ValueKind != JsonValueKind.Array) throw new InvalidDataException("KWin outputs must be an array.");
                    freshOutputs = new List<KWinOutput>();
                    foreach (JsonElement row in root[2].EnumerateArray()) freshOutputs.Add(ParseOutputRow(row));
                }
                lock (data)
                {
                    HashSet<string> seen = new HashSet<string>();
                    foreach (KWinWindow window in fresh)
                    {
                        window.Id = IdOf(window.Key);
                        seen.Add(window.Key);
                    }
                    foreach (string gone in new List<string>(ids.Keys)) if (!seen.Contains(gone)) ids.Remove(gone);
                    string nextActive = ActiveKeyOf(fresh);
                    if (nextActive != activeKey)
                    {
                        activeKey = nextActive;
                        focusEpoch++;
                    }
                    bool layoutChanged = width != Width;
                    if (freshOutputs != null)
                    {
                        if (!SameOutputs(outputs, freshOutputs)) layoutChanged = true;
                        outputs = freshOutputs;
                    }
                    if (layoutChanged) layoutEpoch++;
                    Width = width;
                    stack = fresh;
                    Heard = true;
                }
            }
            else if (member == "Moved")
            {
                KWinWindow moved = ParseRow(root);
                lock (data)
                {
                    int index = -1;
                    for (int i = 0; i < stack.Count; i++) if (stack[i].Key == moved.Key) { index = i; break; }
                    if (index < 0) return;
                    moved.Id = stack[index].Id;
                    List<KWinWindow> fresh = new List<KWinWindow>(stack);
                    fresh[index] = moved;
                    if (moved.Active && activeKey != moved.Key)
                    {
                        activeKey = moved.Key;
                        focusEpoch++;
                    }
                    else if (!moved.Active && activeKey == moved.Key)
                    {
                        activeKey = ActiveKeyOf(fresh);
                        focusEpoch++;
                    }
                    stack = fresh;
                }
            }
        }

        private sealed class Handler : IPathMethodHandler
        {
            public string Path { get { return ObjectPath; } }
            public bool HandlesChildPaths { get { return false; } }

            public ValueTask HandleMethodAsync(MethodContext context)
            {
                Message request = context.Request;
                string member = request.MemberAsString;
                if (request.InterfaceAsString == Interface && (member == "Windows" || member == "Moved") && request.SignatureAsString == "s")
                {
                    try { Hear(member, request.GetBodyReader().ReadString()); }
                    catch (Exception error) { Brain.Log("kwin", -1, error.Message); }
                    if (!context.NoReplyExpected)
                    {
                        using MessageWriter writer = context.CreateReplyWriter(null);
                        context.Reply(writer.CreateMessage());
                    }
                }
                else if (!context.NoReplyExpected) context.ReplyError("org.freedesktop.DBus.Error.UnknownMethod", "Unknown method");
                return ValueTask.CompletedTask;
            }
        }

        // Plasma 6's scripting API. Panels, the desktop and popups are left out; her own windows stay in, for her to skip by pid.
        internal static string Script(string name)
        {
            StringBuilder js = new StringBuilder();
            js.Append("var target = ").Append(JsonSerializer.Serialize(name)).Append(";\n");
            js.Append(@"
function shown(w) {
    var desk = w.onAllDesktops || w.desktops.indexOf(workspace.currentDesktop) >= 0;
    var acts = w.activities;
    return desk && (!acts || acts.length == 0 || acts.indexOf(workspace.currentActivity) >= 0);
}
function row(w) {
    var g = w.frameGeometry;
    var flags = (w.minimized ? 1 : 0) | (w.fullScreen ? 2 : 0) | (shown(w) ? 4 : 0) | (w.active ? 8 : 0) | (w.normalWindow ? 16 : 0);
    return [String(w.internalId), w.pid, Math.round(g.x), Math.round(g.y), Math.round(g.width), Math.round(g.height), flags, String(w.caption), String(w.resourceClass)];
}
function wanted(w) { return (w.normalWindow || w.dialog) && !w.deleted && w.pid > 0 && String(w.resourceClass).length > 0; }
function all() {
    var out = [], st = workspace.stackingOrder;
    for (var i = st.length - 1; i >= 0; i--) if (wanted(st[i])) out.push(row(st[i]));
    var right = 0, screens = [];
    for (var j = 0; j < workspace.screens.length; j++) {
        var sc = workspace.screens[j], s = sc.geometry, dpr = sc.devicePixelRatio || 1;
        right = Math.max(right, s.x + s.width);
        screens.push([String(sc.name || ('screen-' + j)), Math.round(s.x), Math.round(s.y), Math.round(s.width), Math.round(s.height), dpr, 0]);
    }
    callDBus(target, '/app/capri/KWin', 'app.capri.KWin', 'Windows', JSON.stringify([right, out, screens]));
}
function watch(w) {
    if (!wanted(w)) return;
    w.frameGeometryChanged.connect(function() {
        if (w.move || w.resize) callDBus(target, '/app/capri/KWin', 'app.capri.KWin', 'Moved', JSON.stringify(row(w)));
        else all();
    });
    w.interactiveMoveResizeFinished.connect(all);
    w.minimizedChanged.connect(all);
    w.fullScreenChanged.connect(all);
    w.desktopsChanged.connect(all);
    w.activitiesChanged.connect(all);
    w.captionChanged.connect(all);
}
var list = workspace.windowList();
for (var k = 0; k < list.length; k++) watch(list[k]);
workspace.windowAdded.connect(function(w) { watch(w); all(); });
workspace.windowRemoved.connect(all);
workspace.windowActivated.connect(all);
workspace.currentDesktopChanged.connect(all);
workspace.currentActivityChanged.connect(all);
workspace.screensChanged.connect(all);
all();
");
            return js.ToString();
        }
        internal static void Reset()
        {
            lock (data)
            {
                ids.Clear();
                stack = new List<KWinWindow>();
                outputs = new List<KWinOutput>();
                activeKey = null;
                nextId = 1;
                focusEpoch = 0;
                layoutEpoch = 0;
                Width = 0;
                Heard = false;
                Trouble = null;
            }
        }

        internal static int TrackedIdCount { get { lock (data) return ids.Count; } }

        internal static void Checks(List<string> checks)
        {
            Reset();
            try
            {
                int own = Environment.ProcessId;
                string valid = "[1280,[[\"win-a\",1001,10,20,400,300,28,\"Editor\",\"code\"],[\"win-own\"," + own + ",0,0,200,200,20,\"Capri\",\"capri\"],[\"win-min\",1002,0,0,300,200,21,\"Hidden\",\"app\"],[\"win-off\",1003,0,0,300,200,16,\"Other\",\"app\"],[\"win-fs\",1004,0,0,1280,720,22,\"Game\",\"steam\"],[\"win-zero\",1005,0,0,0,200,20,\"Zero\",\"app\"]]]";
                Hear("Windows", valid);
                List<KWinWindow> first = Stack();
                if (!Heard || Width != 1280 || first.Count != 6)
                    throw new Exception("KWin Windows failed to parse valid stack.");
                long idA = first[0].Id;
                long idFs = first[4].Id;
                if (first[0].Title != "Editor" || first[0].Class != "code" || !first[0].Active || !first[0].Shown || !first[0].Normal)
                    throw new Exception("KWin window flags or strings drifted.");
                if (!first[4].FullScreen || !first[2].Minimized || first[3].Shown)
                    throw new Exception("KWin fullscreen, minimized, or shown flags drifted.");

                KWinDesk desk = new KWinDesk { Screens = new List<PixelRect> { new PixelRect(0, 0, 1920, 1080) } };
                List<Spot> spots = desk.Windows(new long[0]);
                if (spots.Count != 2 || spots[0].Window != idA || spots[0].Bounds != new PixelRect(15, 30, 600, 450) || !spots[0].Seat || !spots[0].Solid || spots[0].Name != "code\nEditor")
                    throw new Exception("KWinDesk did not filter or scale normal window at 1.5x.");
                if (spots[1].Window != idFs || spots[1].Bounds != new PixelRect(0, 0, 1920, 1080) || spots[1].Seat || !spots[1].Solid)
                    throw new Exception("KWinDesk fullscreen spot flags or 1.5x bounds drifted.");
                if (desk.Windows(new[] { idA }).Count != 1 || desk.Find(idA) == null || !desk.Alive(idA) || desk.Alive(999999))
                    throw new Exception("KWinDesk skip, Find, or Alive behavior drifted.");
                if (desk.Debug() != "scale 1.5, bridge quiet")
                    throw new Exception("KWinDesk Debug output drifted: " + desk.Debug());

                Hear("Moved", "[\"win-a\",1001,100,50,500,320,28,\"Editor\",\"code\"]");
                KWinWindow moved = Get(idA);
                if (moved == null || moved.Id != idA || moved.Bounds != new PixelRect(100, 50, 500, 320))
                    throw new Exception("KWin Moved did not update window bounds while keeping id.");

                int trackedBefore = TrackedIdCount;
                Hear("Moved", "[\"unknown-win\",9999,1,2,300,200,20,\"Ghost\",\"ghost\"]");
                if (TrackedIdCount != trackedBefore || Stack().Count != 6)
                    throw new Exception("KWin Moved leaked an unknown window id into ids.");

                bool threw = false;
                try { Hear("Windows", "[9999,[[\"win-a\",1001,0,0,400,300,28,\"Good\",\"code\"],[\"bad-row\",1]]]"); }
                catch (Exception) { threw = true; }
                if (!threw || Width != 1280 || Stack().Count != 6 || Get(idA).Bounds != new PixelRect(100, 50, 500, 320))
                    throw new Exception("KWin Windows mutated state on a partial malformed payload.");

                Hear("Windows", "[1920,[[\"win-a\",1001,0,0,400,300,28,\"Editor\",\"code\"],[\"win-new\",1006,0,0,400,300,20,\"New\",\"app\"]]]");
                if (Get(idA) == null || Stack().Count != 2 || TrackedIdCount != 2)
                    throw new Exception("KWin Windows did not preserve live id or prune closed window ids.");

                string sampleName = ":1.42\"\\test";
                string js = Script(sampleName);
                if (!js.Contains("var target = " + JsonSerializer.Serialize(sampleName) + ";") || !js.Contains("callDBus(target, '/app/capri/KWin', 'app.capri.KWin', 'Windows'") || !js.Contains("'Moved'"))
                    throw new Exception("KWin Script escaping or D-Bus callback drifted.");

                desk.Screens = new List<PixelRect> { new PixelRect(0, 0, 3840, 2160) };
                Spot scaled2x = desk.Find(idA);
                if (scaled2x == null || scaled2x.Bounds != new PixelRect(0, 0, 800, 600))
                    throw new Exception("KWinDesk did not scale bounds cleanly at 2x.");

                checks.Add("PASS KWin bridge: stack parsing, id stability and pruning, atomic malformed payload rejection, Moved unknown-id guard, 1.5x/2x scaling, fullscreen seat flags and script escaping");
            }
            finally
            {
                Reset();
            }
        }
    }

    // KDE on Wayland: windows come from KWin through the bridge. The mouse is only known while she's held, as on BareDesk.
    internal sealed class KWinDesk : Desk
    {
        internal Func<PixelPoint?> HeldAt;
        private readonly int own = Environment.ProcessId;

        internal override string Name { get { return "KDE Wayland"; } }
        internal override string Debug() { return "scale " + Rescale().ToString(CultureInfo.InvariantCulture) + (KWinBridge.Live ? "" : ", bridge quiet"); }
        internal override PixelPoint? Grabbed() { return HeldAt == null ? null : HeldAt(); }

        // KWin speaks in logical pixels; XWayland apps that scale themselves see physical ones.
        private double Rescale()
        {
            int right = 0;
            foreach (PixelRect screen in Screens) right = Math.Max(right, screen.Right);
            double width = KWinBridge.Width;
            return right > 0 && width > 0 ? right / width : 1;
        }

        private Spot Look(KWinWindow window, double scale)
        {
            if (window.Pid == own || window.Minimized || !window.Shown || window.Bounds.Width <= 0 || window.Bounds.Height <= 0) return null;
            PixelRect b = window.Bounds;
            PixelRect bounds = scale == 1 ? b : new PixelRect((int)Math.Round(b.X * scale), (int)Math.Round(b.Y * scale), (int)Math.Round(b.Width * scale), (int)Math.Round(b.Height * scale));
            Spot spot = Make(window.Id, bounds, !window.FullScreen);
            spot.Name = window.Class + "\n" + window.Title;
            return spot;
        }

        internal override List<Spot> Windows(ICollection<long> skip)
        {
            double scale = Rescale();
            List<Spot> found = new List<Spot>();
            foreach (KWinWindow window in KWinBridge.Stack())
            {
                Spot spot = Look(window, scale);
                if (spot != null && !skip.Contains(spot.Window)) found.Add(spot);
            }
            return found;
        }

        internal override Spot Find(long window)
        {
            KWinWindow found = KWinBridge.Get(window);
            return found == null ? null : Look(found, Rescale());
        }

        internal override bool Alive(long window) { return KWinBridge.Get(window) != null; }
    }
}
