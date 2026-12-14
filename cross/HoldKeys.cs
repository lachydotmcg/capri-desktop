using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using Tmds.DBus.Protocol;

namespace CapriDesktop
{
    internal sealed class HoldKey
    {
        internal const uint Shift = 1, Control = 4, Alt = 8;
        internal readonly string Id, About;
        internal long Keysym;
        internal uint Mods;
        internal string Words, Preferred;
        internal volatile bool Held;
        internal bool Wanted;
        internal int Code;
        internal string Trigger;
        internal Action Pressed = delegate { };

        internal HoldKey(string id, string about, long keysym, uint mods, string words, string preferred)
        {
            Id = id;
            About = about;
            Keysym = keysym;
            Mods = mods;
            Words = words;
            Preferred = preferred;
        }
    }

    internal static class HoldKeys
    {
        internal const string Portal = "portal", X11 = "x11";
        private const string Desktop = "org.freedesktop.portal.Desktop", DesktopPath = "/org/freedesktop/portal/desktop", Shortcuts = "org.freedesktop.portal.GlobalShortcuts";
        private const string Library = "libX11.so.6";
        private const int KeyPress = 2, KeyRelease = 3, GrabModeAsync = 1;
        private const uint LockMask = 2, Mod2Mask = 16;
        private static readonly uint[] Locks = { 0, LockMask, Mod2Mask, LockMask | Mod2Mask };
        private static readonly object gate = new object();
        internal static readonly HoldKey Scanner = new HoldKey("scanner", "Capri's Scanner: hold to tag the window in front, tap to keep the tags up", 0x73, HoldKey.Control | HoldKey.Alt, CapriDesktop.Scanner.KeyWords, "CTRL+ALT+s");
        internal static readonly HoldKey Quick = new HoldKey("quick", "Capri's quick tools: hold in a game to show them", 0x71, HoldKey.Alt, "Alt+Q", "ALT+q");
        private static readonly HoldKey[] All = { Scanner, Quick };
        private static Connection bus;
        private static string session;
        private static Task<string> opening;
        private static IntPtr display, root;
        private static Thread watching;
        private static volatile bool running;
        private static readonly Dictionary<int, int> steeringCodes = new Dictionary<int, int>();
        private static readonly List<int> steeringHeld = new List<int>();
        private static int failures;

        internal static Action<int> Steered = delegate { };
        internal static string Route { get; private set; }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Handler(IntPtr display, IntPtr error);
        [DllImport(Library)] private static extern IntPtr XOpenDisplay(IntPtr name);
        [DllImport(Library)] private static extern int XCloseDisplay(IntPtr display);
        [DllImport(Library)] private static extern IntPtr XDefaultRootWindow(IntPtr display);
        [DllImport(Library)] private static extern byte XKeysymToKeycode(IntPtr display, IntPtr keysym);
        [DllImport(Library)] private static extern int XGrabKey(IntPtr display, int keycode, uint modifiers, IntPtr window, bool ownerEvents, int pointerMode, int keyboardMode);
        [DllImport(Library)] private static extern int XUngrabKey(IntPtr display, int keycode, uint modifiers, IntPtr window);
        [DllImport(Library)] private static extern int XPending(IntPtr display);
        [DllImport(Library)] private static extern int XNextEvent(IntPtr display, byte[] e);
        [DllImport(Library)] private static extern int XSync(IntPtr display, bool discard);
        [DllImport(Library)] private static extern int XFlush(IntPtr display);
        [DllImport(Library)] private static extern IntPtr XSetErrorHandler(IntPtr handler);
        [DllImport(Library)] private static extern bool XkbSetDetectableAutoRepeat(IntPtr display, bool detectable, IntPtr supported);
        [DllImport(Library)] private static extern bool XQueryPointer(IntPtr display, IntPtr window, out IntPtr root, out IntPtr child, out int rootX, out int rootY, out int x, out int y, out uint mask);
        [DllImport(Library)] private static extern int XQueryKeymap(IntPtr display, byte[] keys);
        private static readonly Handler quiet = delegate { Interlocked.Increment(ref failures); return 0; };

        internal static bool PlainX11 { get { return string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")) && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")); } }

        internal static string Want(HoldKey key)
        {
            lock (gate)
            {
                if (Route == null && PlainX11) OpenX11();
                if (Route == X11)
                {
                    if (key.Wanted && key.Code != 0) return null;
                    int code = XKeysymToKeycode(display, new IntPtr(key.Keysym));
                    if (code == 0 || !Grab(display, root, code, key.Mods)) return key.Words + " is taken by another app, so I can't use it.";
                    key.Code = code;
                    key.Wanted = true;
                    key.Trigger = key.Words;
                    return null;
                }
            }
            string problem;
            try { problem = Opening().WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult(); }
            catch (TimeoutException) { problem = "Your desktop's shortcut portal didn't answer."; }
            lock (gate)
            {
                if (Route != Portal) return problem;
                key.Wanted = true;
                return null;
            }
        }

        internal static Task<string> WantLater(HoldKey key) { return Task.Run(delegate { return Want(key); }); }

        private static Task<string> Opening()
        {
            lock (gate)
            {
                if (opening == null) opening = Task.Run(OpenPortal);
                return opening;
            }
        }

        internal static void Drop(HoldKey key)
        {
            lock (gate)
            {
                key.Wanted = false;
                key.Held = false;
                if (Route == X11 && display != IntPtr.Zero && key.Code != 0)
                {
                    foreach (uint extra in Locks) XUngrabKey(display, key.Code, key.Mods | extra, root);
                    XFlush(display);
                }
                key.Code = 0;
                if (Route == X11) key.Trigger = null;
            }
        }

        internal static string Rebind(HoldKey key, long keysym, uint mods, string words, string preferred)
        {
            bool wanted;
            lock (gate) wanted = key.Wanted;
            if (wanted && Route == X11) Drop(key);
            key.Keysym = keysym;
            key.Mods = mods;
            key.Words = words;
            key.Preferred = preferred;
            return wanted && Route == X11 ? Want(key) : null;
        }

        internal static void Stop()
        {
            lock (gate)
            {
                running = false;
                foreach (HoldKey key in All) { key.Wanted = false; key.Held = false; key.Code = 0; key.Trigger = null; }
                if (bus != null) { try { bus.Dispose(); } catch (Exception) { } bus = null; }
                session = null;
                opening = null;
                if (display != IntPtr.Zero) { LetGoLocked(); XSync(display, false); }
                Route = null;
            }
            Thread was = watching;
            if (was != null && was != Thread.CurrentThread) was.Join(500);
            lock (gate)
            {
                if (display != IntPtr.Zero) { XCloseDisplay(display); display = IntPtr.Zero; }
                watching = null;
            }
        }

        private static void OpenX11()
        {
            IntPtr opened;
            try { opened = XOpenDisplay(IntPtr.Zero); }
            catch (DllNotFoundException) { return; }
            if (opened == IntPtr.Zero) return;
            XkbSetDetectableAutoRepeat(opened, true, IntPtr.Zero);
            display = opened;
            root = XDefaultRootWindow(opened);
            running = true;
            Route = X11;
            watching = new Thread(Watch) { IsBackground = true, Name = "Capri hold keys" };
            watching.Start();
        }

        private static bool Grab(IntPtr on, IntPtr window, int code, uint mods)
        {
            Interlocked.Exchange(ref failures, 0);
            IntPtr before = XSetErrorHandler(Marshal.GetFunctionPointerForDelegate(quiet));
            try
            {
                foreach (uint extra in Locks) XGrabKey(on, code, mods | extra, window, false, GrabModeAsync, GrabModeAsync);
                XSync(on, false);
            }
            finally { XSetErrorHandler(before); }
            if (Volatile.Read(ref failures) == 0) return true;
            foreach (uint extra in Locks) XUngrabKey(on, code, mods | extra, window);
            XFlush(on);
            return false;
        }

        private static void Watch()
        {
            byte[] e = new byte[192];
            while (true)
            {
                bool got = false;
                lock (gate)
                {
                    if (!running || display == IntPtr.Zero) return;
                    if (XPending(display) > 0) { XNextEvent(display, e); got = true; }
                }
                if (!got) { Thread.Sleep(10); continue; }
                int type = BitConverter.ToInt32(e, 0), code = (int)BitConverter.ToUInt32(e, 84);
                uint state = BitConverter.ToUInt32(e, 80) & ~(LockMask | Mod2Mask);
                HoldKey hit = null;
                lock (gate) foreach (HoldKey key in All) if (key.Wanted && key.Code == code) { hit = key; break; }
                if (hit != null)
                {
                    if (type == KeyPress && !hit.Held && (state & hit.Mods) == hit.Mods) { hit.Held = true; Post(hit.Pressed); }
                    else if (type == KeyRelease && hit.Held) hit.Held = false;
                    continue;
                }
                if (type != KeyPress) continue;
                int index;
                lock (gate) if (!steeringCodes.TryGetValue(code << 1 | ((state & HoldKey.Shift) != 0 ? 1 : 0), out index)) continue;
                int picked = index;
                Post(delegate { Steered(picked); });
            }
        }

        private static void Post(Action action) { Dispatcher.UIThread.Post(delegate { Program.Guard(action); }); }

        internal static int TakeSteering(long[][] keys)
        {
            lock (gate)
            {
                if (Route != X11 || display == IntPtr.Zero) return 0;
                LetGoLocked();
                for (int i = 0; i < keys.Length; i++)
                {
                    int code = XKeysymToKeycode(display, new IntPtr(keys[i][1]));
                    uint mods = (uint)keys[i][0];
                    int slot = code << 1 | (mods == HoldKey.Shift ? 1 : 0);
                    if (code == 0 || steeringCodes.ContainsKey(slot)) continue;
                    if (Grab(display, root, code, mods)) { steeringCodes[slot] = i; steeringHeld.Add(slot); }
                }
                return steeringCodes.Count;
            }
        }

        internal static void LetGoSteering() { lock (gate) LetGoLocked(); }

        private static void LetGoLocked()
        {
            if (display != IntPtr.Zero && steeringHeld.Count > 0)
            {
                foreach (int slot in steeringHeld) foreach (uint extra in Locks) XUngrabKey(display, slot >> 1, ((slot & 1) != 0 ? HoldKey.Shift : 0) | extra, root);
                XFlush(display);
            }
            steeringCodes.Clear();
            steeringHeld.Clear();
        }

        internal static bool Mouse()
        {
            lock (gate)
            {
                if (display == IntPtr.Zero) return false;
                IntPtr top, child;
                int rx, ry, x, y;
                uint mask;
                return XQueryPointer(display, root, out top, out child, out rx, out ry, out x, out y, out mask) && (mask & ((1u << 8) | (1u << 10))) != 0;
            }
        }

        internal static bool KeyDown(long keysym)
        {
            lock (gate)
            {
                if (display == IntPtr.Zero) return false;
                int code = XKeysymToKeycode(display, new IntPtr(keysym));
                byte[] keys = new byte[32];
                if (code == 0 || XQueryKeymap(display, keys) == 0) return false;
                return (keys[code / 8] & (1 << (code % 8))) != 0;
            }
        }

        private static async Task<string> OpenPortal()
        {
            Connection made = null;
            string problem;
            try
            {
                string address = Address.Session;
                if (string.IsNullOrEmpty(address)) return "Your desktop has no session bus for my shortcuts.";
                made = new Connection(address);
                await made.ConnectAsync().AsTask().WaitAsync(Limit).ConfigureAwait(false);
                string sender = made.UniqueName.TrimStart(':').Replace('.', '_');
                string token = "capri_keys_" + Environment.ProcessId;
                Dictionary<string, VariantValue> created = await Request(made, sender, token, delegate(ref MessageWriter writer)
                {
                    writer.WriteMethodCallHeader(destination: Desktop, path: DesktopPath, @interface: Shortcuts, member: "CreateSession", signature: "a{sv}");
                    ArrayStart options = writer.WriteDictionaryStart();
                    Entry(ref writer, "handle_token", token);
                    Entry(ref writer, "session_handle_token", token);
                    writer.WriteDictionaryEnd(options);
                }).ConfigureAwait(false);
                VariantValue handle;
                if (created == null || !created.TryGetValue("session_handle", out handle)) return "Your desktop has no shortcut portal for my keys.";
                string opened = handle.Type == VariantValueType.ObjectPath ? handle.GetObjectPathAsString() : handle.GetString();
                Connection listening = made;
                foreach (string member in new[] { "Activated", "Deactivated" })
                {
                    string kind = member;
                    MatchRule rule = new MatchRule { Type = MessageType.Signal, Interface = Shortcuts, Member = member };
                    await listening.AddMatchAsync(rule, (Message message, object state) => { Tmds.DBus.Protocol.Reader reader = message.GetBodyReader(); return reader.ReadObjectPath().ToString() + "\n" + reader.ReadString(); }, (Exception error, string said, object a, object b) => { if (error == null) Heard(kind, said); }, null, null, false, ObserverFlags.None).AsTask().WaitAsync(Limit).ConfigureAwait(false);
                }
                string bind = token + "_bind";
                Dictionary<string, VariantValue> bound = await Request(made, sender, bind, delegate(ref MessageWriter writer)
                {
                    writer.WriteMethodCallHeader(destination: Desktop, path: DesktopPath, @interface: Shortcuts, member: "BindShortcuts", signature: "oa(sa{sv})sa{sv}");
                    writer.WriteObjectPath(opened);
                    ArrayStart list = writer.WriteArrayStart(DBusType.Struct);
                    foreach (HoldKey key in All)
                    {
                        writer.WriteStructureStart();
                        writer.WriteString(key.Id);
                        ArrayStart about = writer.WriteDictionaryStart();
                        Entry(ref writer, "description", key.About);
                        Entry(ref writer, "preferred_trigger", key.Preferred);
                        writer.WriteDictionaryEnd(about);
                    }
                    writer.WriteArrayEnd(list);
                    writer.WriteString("");
                    ArrayStart options = writer.WriteDictionaryStart();
                    Entry(ref writer, "handle_token", bind);
                    writer.WriteDictionaryEnd(options);
                }).ConfigureAwait(false);
                if (bound == null) return "Your desktop turned down my shortcuts.";
                lock (gate)
                {
                    bus = made;
                    session = opened;
                    Route = Portal;
                    foreach (HoldKey key in All) key.Trigger = TriggerOf(bound, key.Id);
                }
                made = null;
                return null;
            }
            catch (Exception error) when (error is DBusException || error is TimeoutException || error is InvalidOperationException || error is ConnectException || error is DisconnectedException || error is System.IO.IOException)
            {
                problem = "Your desktop has no shortcut portal for my keys.";
            }
            finally { made?.Dispose(); }
            return problem;
        }

        private static string TriggerOf(Dictionary<string, VariantValue> bound, string id)
        {
            VariantValue list;
            if (!bound.TryGetValue("shortcuts", out list)) return null;
            try
            {
                for (int i = 0; i < list.Count; i++)
                {
                    VariantValue one = list.GetItem(i);
                    if (one.GetItem(0).GetString() != id) continue;
                    VariantValue about = one.GetItem(1);
                    for (int j = 0; j < about.Count; j++)
                    {
                        KeyValuePair<VariantValue, VariantValue> entry = about.GetDictionaryEntry(j);
                        if (entry.Key.GetString() != "trigger_description") continue;
                        VariantValue value = entry.Value.Type == VariantValueType.Variant ? entry.Value.GetVariantValue() : entry.Value;
                        string text = value.GetString().Trim();
                        return text.Length == 0 ? null : text;
                    }
                }
            }
            catch (InvalidOperationException) { }
            return null;
        }

        internal static void Heard(string kind, string said)
        {
            string[] parts = (said ?? "").Split('\n');
            if (parts.Length != 2) return;
            HoldKey hit = null;
            lock (gate)
            {
                if (parts[0] != session) return;
                foreach (HoldKey key in All) if (key.Id == parts[1] && key.Wanted) hit = key;
            }
            if (hit == null) return;
            if (kind == "Activated")
            {
                if (hit.Held) { hit.Held = false; return; }
                hit.Held = true;
                Post(hit.Pressed);
            }
            else hit.Held = false;
        }

        internal static void PretendPortal(string id)
        {
            lock (gate)
            {
                Route = Portal;
                session = id;
            }
        }

        private static void Entry(ref MessageWriter writer, string key, string value)
        {
            writer.WriteDictionaryEntryStart();
            writer.WriteString(key);
            writer.WriteVariantString(value);
        }

        private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

        private delegate void Writing(ref MessageWriter writer);

        private static MessageBuffer Build(Connection talk, Writing write)
        {
            MessageWriter writer = talk.GetMessageWriter();
            try
            {
                write(ref writer);
                return writer.CreateMessage();
            }
            finally { writer.Dispose(); }
        }

        private static async Task<Dictionary<string, VariantValue>> Request(Connection talk, string sender, string token, Writing write)
        {
            string path = DesktopPath + "/request/" + sender + "/" + token;
            TaskCompletionSource<Dictionary<string, VariantValue>> answer = new TaskCompletionSource<Dictionary<string, VariantValue>>(TaskCreationOptions.RunContinuationsAsynchronously);
            MatchRule rule = new MatchRule { Type = MessageType.Signal, Interface = "org.freedesktop.portal.Request", Member = "Response", Path = path };
            IDisposable watch = await talk.AddMatchAsync(rule, (Message message, object state) =>
            {
                Tmds.DBus.Protocol.Reader reader = message.GetBodyReader();
                uint code = reader.ReadUInt32();
                Dictionary<string, VariantValue> results = reader.ReadDictionaryOfStringToVariantValue();
                return code == 0 ? results : null;
            }, (Exception error, Dictionary<string, VariantValue> results, object a, object b) => answer.TrySetResult(error == null ? results : null), null, null, false, ObserverFlags.None).AsTask().WaitAsync(Limit).ConfigureAwait(false);
            try
            {
                await talk.CallMethodAsync(Build(talk, write)).WaitAsync(Limit).ConfigureAwait(false);
                Task finished = await Task.WhenAny(answer.Task, Task.Delay(Limit)).ConfigureAwait(false);
                return finished == answer.Task ? answer.Task.Result : null;
            }
            finally { watch.Dispose(); }
        }
    }
}
