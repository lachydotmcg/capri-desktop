using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using Avalonia;
using Tmds.DBus.Protocol;

namespace CapriDesktop
{
    internal interface IDeskHands
    {
        string HandsProblem { get; }
        bool CanHide { get; }
        bool Place(Spot window, PixelRect to);
        bool Restore(Spot before);
        bool Hide(Spot window);
        bool Show(Spot window);
        bool Close(Spot window);
        bool KeepAbove(Spot window, bool on);
        FrontWindow Front();
    }

    internal sealed class FrontWindow
    {
        internal long Window;
        internal string App = "", Title = "";
        internal int Pid;
        internal PixelRect Bounds;
        internal bool Fullscreen;
    }

    internal static class DeskHands
    {
        internal const string Unsupported = "This desktop doesn't let apps move other windows. It works on Hyprland, KDE Plasma, niri, X11 desktops and macOS.";

        internal static IDeskHands Of(Desk desk)
        {
            IDeskHands hands = desk as IDeskHands;
            return hands != null && hands.HandsProblem == null ? hands : null;
        }

        internal static string Missing(Desk desk)
        {
            IDeskHands hands = desk as IDeskHands;
            return hands == null ? Unsupported : hands.HandsProblem;
        }

        internal static List<Spot> Others(Desk desk)
        {
            List<Spot> found = desk.Windows(new HashSet<long>());
            return found.Where(spot => spot.Solid && spot.Pid != Environment.ProcessId && !Covers(desk, spot.Bounds)).ToList();
        }

        private static bool Covers(Desk desk, PixelRect bounds)
        {
            foreach (PixelRect screen in desk.Screens) if (bounds.X <= screen.X && bounds.Y <= screen.Y && bounds.Right >= screen.Right && bounds.Bottom >= screen.Bottom) return true;
            return false;
        }

        internal static PixelRect Everything(Desk desk)
        {
            if (desk.Screens.Count == 0) return new PixelRect();
            int left = desk.Screens.Min(s => s.X), top = desk.Screens.Min(s => s.Y), right = desk.Screens.Max(s => s.Right), bottom = desk.Screens.Max(s => s.Bottom);
            return new PixelRect(left, top, right - left, bottom - top);
        }

        internal static PixelRect ScreenOf(Desk desk, PixelRect bounds)
        {
            PixelPoint middle = new PixelPoint(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            foreach (PixelRect screen in desk.Screens) if (screen.Contains(middle)) return desk.WorkAt(middle) ?? screen;
            return desk.Screens.Count > 0 ? desk.Screens[0] : bounds;
        }

        internal static Func<Desk> Current = delegate { return null; };

        internal static FrontWindow Front(Desk desk)
        {
            IDeskHands hands = desk as IDeskHands;
            if (hands == null) return null;
            try { return hands.Front(); }
            catch (Exception error) when (error is InvalidOperationException || error is IOException || error is OperationCanceledException || error is JsonException || error is FormatException) { return null; }
        }

        internal static ExplorePage Page(FrontWindow front)
        {
            if (front == null) return null;
            return new ExplorePage { Address = front.Window.ToString(CultureInfo.InvariantCulture), AppId = front.App, Title = front.Title, X = front.Bounds.X, Y = front.Bounds.Y, Width = front.Bounds.Width, Height = front.Bounds.Height, Fullscreen = front.Fullscreen ? 2 : 0 };
        }

        internal static bool CloseById(Desk desk, string address)
        {
            long id;
            IDeskHands hands = Of(desk);
            if (hands == null || !long.TryParse(address, NumberStyles.Integer, CultureInfo.InvariantCulture, out id)) return false;
            Spot spot = desk.Find(id) ?? new Spot { Window = id };
            return hands.Close(spot);
        }
        private static readonly Dictionary<long, PixelRect> moved = new Dictionary<long, PixelRect>();

        internal static string Arrange(OpenWindow window, string label, ToolArguments args)
        {
            Desk desk = Current();
            IDeskHands hands = desk == null ? null : Of(desk);
            if (hands == null) return Hands.ArrangeLine;
            string action = args.Action;
            if (!HyprlandDesktop.Arranges(action)) return "There's no window action called " + action + ".";
            Spot spot = desk.Find(window.Handle.ToInt64());
            if (spot == null) return "Couldn't find " + label + " on your screen just now.";
            if (action == "pin_on_top" || action == "unpin")
            {
                bool pin = action == "pin_on_top";
                if (!hands.KeepAbove(spot, pin)) return "This desktop doesn't let me pin windows on top.";
                return pin ? "Pinned " + label + " on top of your other windows." : "Unpinned " + label + ".";
            }
            if (action == "restore")
            {
                PixelRect old;
                lock (moved) if (!moved.TryGetValue(spot.Window, out old)) return label + " isn't maximized, and I haven't moved it, so there's nothing to restore.";
                if (!hands.Restore(new Spot { Window = spot.Window, Pid = spot.Pid, Name = spot.Name, Bounds = old, Solid = spot.Solid })) return "Couldn't restore " + label + " just now.";
                lock (moved) moved.Remove(spot.Window);
                return "Restored " + label + " to where it was.";
            }
            PixelPoint? pointer = desk.Pointer();
            List<MacWindows.Display> screens = desk.Screens.Select(screen => new MacWindows.Display { Bounds = screen, Work = desk.WorkAt(new PixelPoint(screen.X + screen.Width / 2, screen.Y + screen.Height / 2)) ?? screen, Primary = screen.X == 0 && screen.Y == 0, Pointed = pointer.HasValue && screen.Contains(pointer.Value) }).ToList();
            if (screens.Count == 0) return "Couldn't read your monitors just now.";
            if (action == "move_to_screen" && screens.Count < 2) return "Couldn't move " + label + " to another monitor: there's only one.";
            PixelRect wanted;
            string error = MacWindows.Target(spot.Bounds, screens, args, null, out wanted);
            if (error != null) return error;
            lock (moved) if (!moved.ContainsKey(spot.Window)) moved[spot.Window] = spot.Bounds;
            if (!hands.Place(spot, wanted)) return "Couldn't move " + label + " just now.";
            string side = action.StartsWith("snap_", StringComparison.Ordinal) ? action.Substring(5) : null;
            return action == "maximize" ? "Maximized " + label + "." : side != null ? "Snapped " + label + " to the " + side + " half of the screen." : action == "resize" ? "Resized " + label + " to " + wanted.Width + " x " + wanted.Height + "." : "Moved " + label + (action == "move_to_screen" ? " to the other monitor." : ".");
        }

        internal static bool Pointer(Desk desk, PixelPoint at)
        {
            if (desk is X11Desk x11) return x11.Warp(at);
            if (Fingers.Problem != null) return false;
            PixelRect all = Everything(desk);
            if (all.Width <= 1 || all.Height <= 1) return false;
            try { Fingers.MoveTo((at.X - all.X) / (double)(all.Width - 1), (at.Y - all.Y) / (double)(all.Height - 1)); return true; }
            catch (Exception error) when (error is InvalidOperationException || error is OperationCanceledException || error is IOException) { return false; }
        }
    }

    internal sealed partial class X11Desk : IDeskHands
    {
        private X11Hands hands;

        private X11Hands Hands
        {
            get
            {
                if (hands == null) hands = new X11Hands();
                return hands;
            }
        }

        public string HandsProblem { get { return Hands.Problem; } }
        public bool CanHide { get { return true; } }
        public bool Place(Spot window, PixelRect to) { return Hands.Place(window.Window, to); }
        public bool Restore(Spot before) { return Hands.Place(before.Window, before.Bounds); }
        public bool Hide(Spot window) { return Hands.Hide(window.Window); }
        public bool Show(Spot window) { return Hands.Show(window.Window); }
        public bool Close(Spot window) { return Hands.Close(window.Window); }
        public bool KeepAbove(Spot window, bool on) { return Hands.Above(window.Window, on); }
        public FrontWindow Front() { return Hands.Front(); }
        internal bool Warp(PixelPoint at) { return Hands.Warp(at); }
        internal bool Wheel(int notches) { return Hands.Wheel(notches); }
    }

    internal sealed class X11Hands
    {
        private const string Library = "libX11.so.6";
        [StructLayout(LayoutKind.Sequential)]
        private struct Note
        {
            internal int Type;
            internal IntPtr Serial;
            internal int SendEvent;
            internal IntPtr Display;
            internal IntPtr Window;
            internal IntPtr Kind;
            internal int Format;
            internal IntPtr Data0, Data1, Data2, Data3, Data4;
            internal IntPtr Rest0, Rest1, Rest2, Rest3, Rest4, Rest5, Rest6, Rest7, Rest8, Rest9, Rest10, Rest11;
        }

        [DllImport(Library)] private static extern IntPtr XOpenDisplay(IntPtr name);
        [DllImport(Library)] private static extern IntPtr XDefaultRootWindow(IntPtr display);
        [DllImport(Library)] private static extern int XDefaultScreen(IntPtr display);
        [DllImport(Library)] private static extern IntPtr XInternAtom(IntPtr display, string name, bool onlyIfExists);
        [DllImport(Library)] private static extern int XGetWindowProperty(IntPtr display, IntPtr window, IntPtr property, IntPtr offset, IntPtr length, bool delete, IntPtr type, out IntPtr actualType, out int actualFormat, out IntPtr items, out IntPtr after, out IntPtr data);
        [DllImport(Library)] private static extern int XFree(IntPtr data);
        [DllImport(Library)] private static extern int XGetGeometry(IntPtr display, IntPtr drawable, out IntPtr root, out int x, out int y, out uint width, out uint height, out uint border, out uint depth);
        [DllImport(Library)] private static extern bool XTranslateCoordinates(IntPtr display, IntPtr from, IntPtr to, int x, int y, out int toX, out int toY, out IntPtr child);
        [DllImport(Library)] private static extern int XSendEvent(IntPtr display, IntPtr window, bool propagate, IntPtr mask, ref Note note);
        [DllImport(Library)] private static extern int XIconifyWindow(IntPtr display, IntPtr window, int screen);
        [DllImport(Library)] private static extern int XMapRaised(IntPtr display, IntPtr window);
        [DllImport(Library)] private static extern int XMoveResizeWindow(IntPtr display, IntPtr window, int x, int y, uint width, uint height);
        [DllImport(Library)] private static extern int XWarpPointer(IntPtr display, IntPtr from, IntPtr to, int fromX, int fromY, uint fromWidth, uint fromHeight, int x, int y);
        [DllImport(Library)] private static extern int XFlush(IntPtr display);
        [DllImport(Library)] private static extern int XSync(IntPtr display, bool discard);
        [DllImport("libXtst.so.6")] private static extern int XTestFakeButtonEvent(IntPtr display, uint button, bool press, IntPtr delay);
        private const int ClientMessage = 33;
        private static readonly IntPtr Redirect = new IntPtr((1 << 20) | (1 << 19));
        private readonly object gate = new object();
        private readonly Dictionary<string, IntPtr> atoms = new Dictionary<string, IntPtr>();
        private readonly IntPtr display, root;

        internal X11Hands()
        {
            display = XOpenDisplay(IntPtr.Zero);
            if (display != IntPtr.Zero) root = XDefaultRootWindow(display);
        }

        internal string Problem
        {
            get
            {
                lock (gate) return display == IntPtr.Zero || Property(root, "_NET_SUPPORTING_WM_CHECK") == null && Property(root, "_NET_CLIENT_LIST") == null ? "This X11 window manager doesn't share its window list, so I can't reach your windows." : null;
            }
        }

        private IntPtr Atom(string name)
        {
            IntPtr atom;
            if (!atoms.TryGetValue(name, out atom)) { atom = XInternAtom(display, name, false); atoms[name] = atom; }
            return atom;
        }

        private long[] Property(IntPtr window, string name)
        {
            IntPtr type, items, after, data;
            int format;
            int status = XGetWindowProperty(display, window, Atom(name), IntPtr.Zero, new IntPtr(4096), false, IntPtr.Zero, out type, out format, out items, out after, out data);
            try { return X11Safety.Property(status, type, format, items, data); }
            finally { if (data != IntPtr.Zero) XFree(data); }
        }

        private string Text(IntPtr window, string name)
        {
            IntPtr type, items, after, data;
            int format;
            int status = XGetWindowProperty(display, window, Atom(name), IntPtr.Zero, new IntPtr(1024), false, IntPtr.Zero, out type, out format, out items, out after, out data);
            try
            {
                if (status != 0 || data == IntPtr.Zero || format != 8 || items.ToInt64() <= 0) return null;
                byte[] bytes = new byte[(int)Math.Min(items.ToInt64(), 4096)];
                Marshal.Copy(data, bytes, 0, bytes.Length);
                return System.Text.Encoding.UTF8.GetString(bytes);
            }
            finally { if (data != IntPtr.Zero) XFree(data); }
        }

        private bool Known(long window)
        {
            long[] clients = Property(root, "_NET_CLIENT_LIST");
            return clients != null && Array.IndexOf(clients, window) >= 0;
        }

        private PixelRect? Bounds(IntPtr window)
        {
            IntPtr parent, child;
            int x, y, left, top;
            uint width, height, border, depth;
            if (XGetGeometry(display, window, out parent, out x, out y, out width, out height, out border, out depth) == 0) return null;
            if (!XTranslateCoordinates(display, window, root, 0, 0, out left, out top, out child)) return null;
            int right = left + (int)width, bottom = top + (int)height;
            long[] frame = Property(window, "_NET_FRAME_EXTENTS"), shadow = Property(window, "_GTK_FRAME_EXTENTS");
            if (frame != null && frame.Length == 4) { left -= (int)frame[0]; right += (int)frame[1]; top -= (int)frame[2]; bottom += (int)frame[3]; }
            if (shadow != null && shadow.Length == 4) { left += (int)shadow[0]; right -= (int)shadow[1]; top += (int)shadow[2]; bottom -= (int)shadow[3]; }
            return right > left && bottom > top ? new PixelRect(left, top, right - left, bottom - top) : (PixelRect?)null;
        }

        private void Tell(IntPtr window, string kind, long a, long b = 0, long c = 0, long d = 0, long e = 0)
        {
            Note note = new Note { Type = ClientMessage, SendEvent = 1, Display = display, Window = window, Kind = Atom(kind), Format = 32, Data0 = new IntPtr(a), Data1 = new IntPtr(b), Data2 = new IntPtr(c), Data3 = new IntPtr(d), Data4 = new IntPtr(e) };
            XSendEvent(display, root, false, Redirect, ref note);
        }

        private bool Supports(string name)
        {
            long[] supported = Property(root, "_NET_SUPPORTED");
            return supported != null && Array.IndexOf(supported, Atom(name).ToInt64()) >= 0;
        }

        internal bool Place(long id, PixelRect to)
        {
            lock (gate)
            {
                if (display == IntPtr.Zero || !Known(id)) return false;
                IntPtr window = new IntPtr(id);
                long[] frame = Property(window, "_NET_FRAME_EXTENTS"), shadow = Property(window, "_GTK_FRAME_EXTENTS");
                long[] edge = frame != null && frame.Length == 4 ? frame : new long[4], inner = shadow != null && shadow.Length == 4 ? shadow : new long[4];
                int width = (int)Math.Max(1, to.Width - edge[0] - edge[1] + inner[0] + inner[1]), height = (int)Math.Max(1, to.Height - edge[2] - edge[3] + inner[2] + inner[3]);
                Tell(window, "_NET_WM_STATE", 0, Atom("_NET_WM_STATE_MAXIMIZED_VERT").ToInt64(), Atom("_NET_WM_STATE_MAXIMIZED_HORZ").ToInt64(), 2);
                if (Supports("_NET_MOVERESIZE_WINDOW")) Tell(window, "_NET_MOVERESIZE_WINDOW", 1 | (15 << 8) | (2 << 12), to.X - inner[0], to.Y - inner[2], width, height);
                else XMoveResizeWindow(display, window, (int)(to.X - inner[0] + edge[0]), (int)(to.Y - inner[2] + edge[2]), (uint)width, (uint)height);
                XSync(display, false);
                return true;
            }
        }

        internal bool Hide(long id)
        {
            lock (gate)
            {
                if (display == IntPtr.Zero || !Known(id)) return false;
                bool done = XIconifyWindow(display, new IntPtr(id), XDefaultScreen(display)) != 0;
                XSync(display, false);
                return done;
            }
        }

        internal bool Show(long id)
        {
            lock (gate)
            {
                if (display == IntPtr.Zero || !Known(id)) return false;
                XMapRaised(display, new IntPtr(id));
                Tell(new IntPtr(id), "_NET_ACTIVE_WINDOW", 2);
                XSync(display, false);
                return true;
            }
        }

        internal bool Close(long id)
        {
            lock (gate)
            {
                if (display == IntPtr.Zero || !Known(id)) return false;
                Tell(new IntPtr(id), "_NET_CLOSE_WINDOW", 0, 2);
                XSync(display, false);
                return true;
            }
        }

        internal bool Above(long id, bool on)
        {
            lock (gate)
            {
                if (display == IntPtr.Zero || !Known(id)) return false;
                Tell(new IntPtr(id), "_NET_WM_STATE", on ? 1 : 0, Atom("_NET_WM_STATE_ABOVE").ToInt64(), 0, 2);
                XSync(display, false);
                return true;
            }
        }

        internal FrontWindow Front()
        {
            lock (gate)
            {
                if (display == IntPtr.Zero) return null;
                long[] active = Property(root, "_NET_ACTIVE_WINDOW");
                if (active == null || active.Length == 0 || active[0] == 0 || !Known(active[0])) return null;
                IntPtr window = new IntPtr(active[0]);
                long[] pid = Property(window, "_NET_WM_PID"), states = Property(window, "_NET_WM_STATE");
                if (pid != null && pid.Length > 0 && pid[0] == Environment.ProcessId) return null;
                PixelRect? bounds = Bounds(window);
                if (bounds == null) return null;
                string[] kind = (Text(window, "WM_CLASS") ?? "").Split('\0');
                return new FrontWindow
                {
                    Window = active[0], Bounds = bounds.Value, Pid = pid != null && pid.Length > 0 ? (int)pid[0] : 0,
                    App = kind.Length > 1 && kind[1].Length > 0 ? kind[1] : kind[0], Title = Text(window, "_NET_WM_NAME") ?? Text(window, "WM_NAME") ?? "",
                    Fullscreen = states != null && Array.IndexOf(states, Atom("_NET_WM_STATE_FULLSCREEN").ToInt64()) >= 0
                };
            }
        }

        internal bool Warp(PixelPoint at)
        {
            lock (gate)
            {
                if (display == IntPtr.Zero) return false;
                XWarpPointer(display, IntPtr.Zero, root, 0, 0, 0, 0, at.X, at.Y);
                XSync(display, false);
                return true;
            }
        }

        internal bool Wheel(int notches)
        {
            lock (gate)
            {
                if (display == IntPtr.Zero) return false;
                try
                {
                    uint button = notches > 0 ? 5u : 4u;
                    for (int i = 0; i < Math.Abs(notches); i++)
                    {
                        XTestFakeButtonEvent(display, button, true, IntPtr.Zero);
                        XTestFakeButtonEvent(display, button, false, IntPtr.Zero);
                        XSync(display, false);
                        Thread.Sleep(30);
                    }
                    return true;
                }
                catch (DllNotFoundException) { return false; }
                catch (EntryPointNotFoundException) { return false; }
            }
        }
    }

    internal static partial class KWinBridge
    {
        internal static bool Run(long id, string body)
        {
            KWinWindow window = Get(id);
            Connection talk = connection;
            if (window == null || talk == null) return false;
            string tag = Plugin + "-hands-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            string path = Path.Combine(Folder(), tag + ".js");
            try
            {
                File.WriteAllText(path, "var l = workspace.windowList(); for (var i = 0; i < l.length; i++) { var w = l[i]; if (String(w.internalId) == " + JsonSerializer.Serialize(window.Key) + ") { " + body + " break; } }");
                int script = Load(talk, path, tag);
                if (script < 0) return false;
                Call(talk, "/Scripting/Script" + script, "org.kde.kwin.Script", "run", null);
                Thread.Sleep(150);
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
    }

    internal sealed partial class KWinDesk : IDeskHands
    {
        public string HandsProblem { get { return KWinBridge.Live ? null : "KDE's window script isn't running, so I can't reach your windows."; } }

        public bool CanHide { get { return true; } }

        private static string Whole(double value) { return Math.Round(value).ToString(CultureInfo.InvariantCulture); }

        public bool Place(Spot window, PixelRect to)
        {
            double scale = Rescale();
            if (scale <= 0) scale = 1;
            return KWinBridge.Run(window.Window, "w.setMaximize(false, false); w.frameGeometry = { x: " + Whole(to.X / scale) + ", y: " + Whole(to.Y / scale) + ", width: " + Whole(to.Width / scale) + ", height: " + Whole(to.Height / scale) + " };");
        }

        public bool Restore(Spot before) { return Place(before, before.Bounds); }

        public bool Hide(Spot window) { return KWinBridge.Run(window.Window, "w.minimized = true;"); }

        public bool Show(Spot window) { return KWinBridge.Run(window.Window, "w.minimized = false; workspace.activeWindow = w;"); }

        public bool Close(Spot window) { return KWinBridge.Run(window.Window, "w.closeWindow();"); }

        public bool KeepAbove(Spot window, bool on) { return KWinBridge.Run(window.Window, "w.keepAbove = " + (on ? "true" : "false") + ";"); }

        public FrontWindow Front()
        {
            KWinWindow active = KWinBridge.Stack().Find(window => window.Active);
            if (active == null || active.Pid == own) return null;
            Spot spot = Look(active, Rescale());
            if (spot == null) return null;
            return new FrontWindow { Window = active.Id, App = active.Class, Title = active.Title, Pid = active.Pid, Bounds = spot.Bounds, Fullscreen = active.FullScreen };
        }
    }

    internal sealed partial class NiriDesktop
    {
        private readonly HashSet<long> floatedByHands = new HashSet<long>();

        private bool Act(object action)
        {
            try
            {
                Request(JsonSerializer.Serialize(new { Action = action }), lifetime.Token).GetAwaiter().GetResult();
                return true;
            }
            catch (Exception error) when (error is IOException || error is InvalidOperationException || error is FormatException || error is OperationCanceledException || error is JsonException) { return false; }
        }

        internal bool PlaceWindow(long id, PixelRect to)
        {
            NiriMap map;
            NiriWindow window;
            Point origin;
            string current;
            lock (gate)
            {
                if (!windows.TryGetValue(id, out window)) return false;
                map = MapAt(new PixelPoint(to.X + to.Width / 2, to.Y + to.Height / 2));
                if (map == null) return false;
                origin = work.TryGetValue(map.Output.Name, out var value) ? value : default;
                current = Output(window);
            }
            double scale = map.Bounds.Width / Math.Max(1, map.Output.Logical.Width);
            if (!window.Floating)
            {
                if (!Act(new { MoveWindowToFloating = new { id } })) return false;
                lock (gate) floatedByHands.Add(id);
            }
            if (current != null && current != map.Output.Name && !Act(new { MoveWindowToMonitor = new { id, output = map.Output.Name } })) return false;
            Act(new { SetWindowWidth = new { id, change = new { SetFixed = (int)Math.Round(to.Width / scale) } } });
            Act(new { SetWindowHeight = new { id, change = new { SetFixed = (int)Math.Round(to.Height / scale) } } });
            Point at = map.Logical(new PixelPoint(to.X, to.Y));
            return Act(new { MoveFloatingWindow = new { id, x = new { SetFixed = at.X - map.Output.Logical.X - origin.X }, y = new { SetFixed = at.Y - map.Output.Logical.Y - origin.Y } } });
        }

        internal bool RestoreWindow(long id, PixelRect before)
        {
            bool tile;
            lock (gate) tile = floatedByHands.Remove(id);
            return tile ? Act(new { MoveWindowToTiling = new { id } }) : PlaceWindow(id, before);
        }

        internal bool FocusWindow(long id) { return Act(new { FocusWindow = new { id } }); }

        internal FrontWindow Focused()
        {
            JsonElement reply = Request("\"FocusedWindow\"", lifetime.Token).GetAwaiter().GetResult();
            if (!reply.TryGetProperty("FocusedWindow", out JsonElement window) || window.ValueKind != JsonValueKind.Object) return null;
            long id = window.GetProperty("id").GetInt64();
            Spot spot = Find(id);
            if (spot == null) return null;
            return new FrontWindow
            {
                Window = id, Bounds = spot.Bounds,
                App = window.TryGetProperty("app_id", out JsonElement app) && app.ValueKind == JsonValueKind.String ? app.GetString() : "",
                Title = window.TryGetProperty("title", out JsonElement title) && title.ValueKind == JsonValueKind.String ? title.GetString() : "",
                Pid = window.TryGetProperty("pid", out JsonElement pid) && pid.ValueKind == JsonValueKind.Number ? pid.GetInt32() : 0
            };
        }

        internal bool CloseWindow(long id) { return Act(new { CloseWindow = new { id } }); }
    }

    internal sealed partial class NiriDesk : IDeskHands
    {
        public string HandsProblem { get { return null; } }

        public bool CanHide { get { return false; } }

        public bool Place(Spot window, PixelRect to) { return Desktop.PlaceWindow(window.Window, to); }

        public bool Restore(Spot before) { return Desktop.RestoreWindow(before.Window, before.Bounds); }

        public bool Hide(Spot window) { return false; }

        public bool Show(Spot window) { return Desktop.FocusWindow(window.Window); }

        public bool Close(Spot window) { return Desktop.CloseWindow(window.Window); }

        public bool KeepAbove(Spot window, bool on) { return false; }

        public FrontWindow Front() { return Desktop.Focused(); }
    }

    internal sealed partial class MacDesk : IDeskHands
    {
        private const string Access = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";
        [StructLayout(LayoutKind.Sequential)] private struct Pair { internal double A, B; }
        [DllImport(Access)] private static extern IntPtr AXUIElementCreateApplication(int pid);
        [DllImport(Access)] private static extern int AXUIElementCopyAttributeValue(IntPtr element, IntPtr attribute, out IntPtr value);
        [DllImport(Access)] private static extern int AXUIElementSetAttributeValue(IntPtr element, IntPtr attribute, IntPtr value);
        [DllImport(Access)] private static extern int AXUIElementPerformAction(IntPtr element, IntPtr action);
        [DllImport(Access)] private static extern IntPtr AXValueCreate(int type, ref Pair value);
        [DllImport(Access)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool AXValueGetValue(IntPtr value, int type, out Pair result);
        [DllImport(Access)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool AXIsProcessTrusted();
        [DllImport(Foundation)] private static extern IntPtr CFStringCreateWithCharacters(IntPtr allocator, [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.U2)] char[] text, nint length);
        [DllImport(Foundation)] private static extern IntPtr CFRetain(IntPtr value);
        [DllImport(Access)] private static extern IntPtr AXUIElementCreateSystemWide();
        [DllImport(Access)] private static extern int AXUIElementGetPid(IntPtr element, out int pid);
        [DllImport(Foundation)] private static extern nint CFStringGetLength(IntPtr text);
        [DllImport(Foundation)] private static extern void CFStringGetCharacters(IntPtr text, Span range, [Out] char[] buffer);
        [DllImport(Foundation)] private static extern nuint CFGetTypeID(IntPtr value);
        [DllImport(Foundation)] private static extern nuint CFStringGetTypeID();
        [StructLayout(LayoutKind.Sequential)] private struct Span { internal nint Location, Length; }
        private const int PointType = 1, SizeType = 2;
        private static readonly Dictionary<string, IntPtr> names = new Dictionary<string, IntPtr>();
        private readonly Dictionary<long, IntPtr> held = new Dictionary<long, IntPtr>();

        public string HandsProblem { get { return AXIsProcessTrusted() ? null : "Allow Capri under System Settings > Privacy & Security > Accessibility, then ask again."; } }

        public bool CanHide { get { return true; } }

        private static IntPtr Ax(string text)
        {
            lock (names)
            {
                IntPtr found;
                if (!names.TryGetValue(text, out found)) names[text] = found = CFStringCreateWithCharacters(IntPtr.Zero, text.ToCharArray(), text.Length);
                return found;
            }
        }

        private static IntPtr Flag(bool on)
        {
            IntPtr library = NativeLibrary.Load(Foundation);
            return Marshal.ReadIntPtr(NativeLibrary.GetExport(library, on ? "kCFBooleanTrue" : "kCFBooleanFalse"));
        }

        private static bool Read(IntPtr element, string attribute, int type, out Pair pair)
        {
            pair = new Pair();
            IntPtr value;
            if (AXUIElementCopyAttributeValue(element, Ax(attribute), out value) != 0 || value == IntPtr.Zero) return false;
            try { return AXValueGetValue(value, type, out pair); }
            finally { CFRelease(value); }
        }

        private static bool Write(IntPtr element, string attribute, int type, double a, double b)
        {
            Pair pair = new Pair { A = a, B = b };
            IntPtr value = AXValueCreate(type, ref pair);
            if (value == IntPtr.Zero) return false;
            try { return AXUIElementSetAttributeValue(element, Ax(attribute), value) == 0; }
            finally { CFRelease(value); }
        }

        private IntPtr Element(Spot window)
        {
            lock (held)
            {
                IntPtr kept;
                if (held.TryGetValue(window.Window, out kept)) return CFRetain(kept);
            }
            IntPtr found = Look(window);
            if (found != IntPtr.Zero) lock (held) held[window.Window] = CFRetain(found);
            return found;
        }

        private IntPtr Look(Spot window)
        {
            if (window.Pid <= 0) return IntPtr.Zero;
            IntPtr app = AXUIElementCreateApplication(window.Pid), list;
            if (app == IntPtr.Zero) return IntPtr.Zero;
            try
            {
                if (AXUIElementCopyAttributeValue(app, Ax("AXWindows"), out list) != 0 || list == IntPtr.Zero) return IntPtr.Zero;
                try
                {
                    double scale = Scale <= 0 ? 1 : Scale;
                    long count = CFArrayGetCount(list);
                    for (long i = 0; i < count; i++)
                    {
                        IntPtr item = CFArrayGetValueAtIndex(list, i);
                        Pair at, size;
                        if (!Read(item, "AXPosition", PointType, out at) || !Read(item, "AXSize", SizeType, out size)) continue;
                        if (Math.Abs(at.A * scale - window.Bounds.X) <= 3 && Math.Abs(at.B * scale - window.Bounds.Y) <= 3 && Math.Abs(size.A * scale - window.Bounds.Width) <= 3 && Math.Abs(size.B * scale - window.Bounds.Height) <= 3)
                            return CFRetain(item);
                    }
                    return IntPtr.Zero;
                }
                finally { CFRelease(list); }
            }
            finally { CFRelease(app); }
        }

        private bool With(Spot window, Func<IntPtr, bool> act)
        {
            IntPtr element = Element(window);
            if (element == IntPtr.Zero) return false;
            try { return act(element); }
            finally { CFRelease(element); }
        }

        bool IDeskHands.Place(Spot window, PixelRect to)
        {
            double scale = Scale <= 0 ? 1 : Scale;
            return With(window, element =>
            {
                bool moved = Write(element, "AXPosition", PointType, to.X / scale, to.Y / scale);
                bool sized = Write(element, "AXSize", SizeType, to.Width / scale, to.Height / scale);
                return Write(element, "AXPosition", PointType, to.X / scale, to.Y / scale) || moved || sized;
            });
        }

        public bool Restore(Spot before) { return ((IDeskHands)this).Place(before, before.Bounds); }

        public bool Hide(Spot window) { return With(window, element => AXUIElementSetAttributeValue(element, Ax("AXMinimized"), Flag(true)) == 0); }

        public bool Show(Spot window)
        {
            return With(window, element =>
            {
                bool shown = AXUIElementSetAttributeValue(element, Ax("AXMinimized"), Flag(false)) == 0;
                return AXUIElementPerformAction(element, Ax("AXRaise")) == 0 || shown;
            });
        }

        public bool KeepAbove(Spot window, bool on) { return false; }

        private static string Words(IntPtr element, string attribute)
        {
            IntPtr value;
            if (AXUIElementCopyAttributeValue(element, Ax(attribute), out value) != 0 || value == IntPtr.Zero) return "";
            try
            {
                if (CFGetTypeID(value) != CFStringGetTypeID()) return "";
                nint length = CFStringGetLength(value);
                char[] text = new char[(int)Math.Max(0, Math.Min(length, 4096))];
                CFStringGetCharacters(value, new Span { Length = text.Length }, text);
                return new string(text);
            }
            finally { CFRelease(value); }
        }

        public FrontWindow Front()
        {
            if (!AXIsProcessTrusted()) return null;
            IntPtr system = AXUIElementCreateSystemWide(), app = IntPtr.Zero, window = IntPtr.Zero;
            try
            {
                int pid;
                if (AXUIElementCopyAttributeValue(system, Ax("AXFocusedApplication"), out app) != 0 || app == IntPtr.Zero || AXUIElementGetPid(app, out pid) != 0 || pid == Environment.ProcessId) return null;
                if (AXUIElementCopyAttributeValue(app, Ax("AXFocusedWindow"), out window) != 0 || window == IntPtr.Zero) return null;
                Pair at, size;
                if (!Read(window, "AXPosition", PointType, out at) || !Read(window, "AXSize", SizeType, out size)) return null;
                double scale = Scale <= 0 ? 1 : Scale;
                string name;
                try { using (System.Diagnostics.Process process = System.Diagnostics.Process.GetProcessById(pid)) name = process.ProcessName; }
                catch (Exception) { name = ""; }
                IntPtr full;
                bool fullscreen = false;
                if (AXUIElementCopyAttributeValue(window, Ax("AXFullScreen"), out full) == 0 && full != IntPtr.Zero) { fullscreen = full == Flag(true); CFRelease(full); }
                return new FrontWindow { Pid = pid, App = name, Title = Words(window, "AXTitle"), Fullscreen = fullscreen, Bounds = new PixelRect((int)Math.Round(at.A * scale), (int)Math.Round(at.B * scale), (int)Math.Round(size.A * scale), (int)Math.Round(size.B * scale)) };
            }
            finally
            {
                if (window != IntPtr.Zero) CFRelease(window);
                if (app != IntPtr.Zero) CFRelease(app);
                if (system != IntPtr.Zero) CFRelease(system);
            }
        }

        public bool Close(Spot window)
        {
            return With(window, element =>
            {
                IntPtr button;
                if (AXUIElementCopyAttributeValue(element, Ax("AXCloseButton"), out button) != 0 || button == IntPtr.Zero) return false;
                try { return AXUIElementPerformAction(button, Ax("AXPress")) == 0; }
                finally { CFRelease(button); }
            });
        }
    }
}
