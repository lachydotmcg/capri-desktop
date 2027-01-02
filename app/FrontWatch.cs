using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    // What's in front, kept once for everyone who asks: its process, program, title and class. Windows says when the window in
    // front changes, moves or renames, and when any app window opens, closes or is renamed. Until Start, and in her tests,
    // every answer is read fresh.
    internal static class FrontWatch
    {
        private delegate void Seen(IntPtr hook, int kind, IntPtr window, int item, int child, int thread, int time);
        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(int first, int last, IntPtr module, Seen seen, int process, int thread, int flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr window, out int process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder text, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")] private static extern bool RegisterShellHookWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool DeregisterShellHookWindow(IntPtr window);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(int access, bool inherit, int id);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, int processId);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry entry);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry entry);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ProcessEntry
        {
            internal int Size, Usage, Id;
            internal UIntPtr Heap;
            internal int Module, Threads, Parent, Priority, Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string File;
        }

        // First running process id matching names in priority order (without ".exe"), or 0. Avoids Process.GetProcesses() garbage.
        internal static int FindProcess(string[] names)
        {
            if (names == null || names.Length == 0) return 0;
            IntPtr snapshot = CreateToolhelp32Snapshot(2, 0);
            if (snapshot == new IntPtr(-1)) return 0;
            int found = 0, rank = names.Length;
            try
            {
                ProcessEntry entry = new ProcessEntry { Size = Marshal.SizeOf(typeof(ProcessEntry)) };
                if (Process32FirstW(snapshot, ref entry))
                {
                    do
                    {
                        string file = entry.File;
                        if (string.IsNullOrEmpty(file)) continue;
                        if (file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) file = file.Substring(0, file.Length - 4);
                        for (int i = 0; i < rank; i++)
                        {
                            if (string.Equals(file, names[i], StringComparison.OrdinalIgnoreCase))
                            {
                                rank = i;
                                found = entry.Id;
                                break;
                            }
                        }
                        if (rank == 0) break;
                    }
                    while (Process32NextW(snapshot, ref entry));
                }
            }
            finally { CloseHandle(snapshot); }
            return found;
        }

        private const int Foreground = 0x0003, MoveSizeEnd = 0x000B, MinimizeStart = 0x0016, MinimizeEnd = 0x0017;
        private const int ObjectShow = 0x8002, ObjectHide = 0x8003, ObjectReorder = 0x8004, ObjectFocus = 0x8005, ObjectState = 0x800A, LocationChange = 0x800B, NameChange = 0x800C, ObjectValue = 0x800E;
        private const int Fresh = 2000;

        private sealed class Program
        {
            internal int Process;
            internal string Path, Name;
        }

        private static readonly object gate = new object();
        private static readonly Dictionary<IntPtr, Program> programs = new Dictionary<IntPtr, Program>();
        private static readonly AutoResetEvent stirred = new AutoResetEvent(false);
        private static volatile bool live;
        private static int stamp;
        private static IntPtr titled, classed, hooked;
        private static string title, kind;
        private static int titledAt, classedAt;
        private static Seen seen;
        private static IntPtr frontHook, sizeHook, minimiseHook, ownHook, shadowHook;
        private static Shell shell;
        private static int own;

        internal static bool Live { get { return live; } }
        // Goes up with every change, so an answer worked out from several windows knows when it's stale.
        internal static int Stamp { get { return Volatile.Read(ref stamp); } }
        // Set with every change, for a thread that sleeps until there's something to look at.
        internal static WaitHandle Stirred { get { return stirred; } }
        // On her window's thread: the window in front is another one, or it moved or changed size.
        internal static event Action Moved;
        // On her window's thread: an app window opened, closed, was renamed or came to the front.
        internal static event Action Opened;

        internal static void Stir()
        {
            Interlocked.Increment(ref stamp);
            stirred.Set();
        }

        // Called on a thread that pumps messages, which is where Windows calls back.
        internal static void Start()
        {
            if (live) return;
            using (Process self = Process.GetCurrentProcess()) own = self.Id;
            seen = OnEvent;
            frontHook = SetWinEventHook(Foreground, Foreground, IntPtr.Zero, seen, 0, 0, 0);
            sizeHook = SetWinEventHook(MoveSizeEnd, MoveSizeEnd, IntPtr.Zero, seen, 0, 0, 0);
            minimiseHook = SetWinEventHook(MinimizeStart, MinimizeEnd, IntPtr.Zero, seen, 0, 0, 0);
            shell = new Shell();
            live = true;
            Follow(GetForegroundWindow());
        }

        internal static void Stop()
        {
            if (!live) return;
            live = false;
            foreach (IntPtr hook in new[] { frontHook, sizeHook, minimiseHook, ownHook, shadowHook })
                if (hook != IntPtr.Zero) UnhookWinEvent(hook);
            frontHook = sizeHook = minimiseHook = ownHook = shadowHook = IntPtr.Zero;
            if (shell != null) { shell.Close(); shell = null; }
            lock (gate)
            {
                programs.Clear();
                titled = classed = hooked = IntPtr.Zero;
                title = kind = null;
            }
            Stir();
        }

        // Renames and moves are only heard from the one thread whose window is in front.
        private static void Follow(IntPtr window)
        {
            if (ownHook != IntPtr.Zero) UnhookWinEvent(ownHook);
            if (shadowHook != IntPtr.Zero) UnhookWinEvent(shadowHook);
            ownHook = shadowHook = IntPtr.Zero;
            int process = 0;
            int thread = window == IntPtr.Zero ? 0 : GetWindowThreadProcessId(window, out process);
            if (thread != 0 && process != own)
            {
                ownHook = SetWinEventHook(LocationChange, NameChange, IntPtr.Zero, seen, process, thread, 0);
                // Fast out-of-context WinEvent stream for UiaShadowTree invalidation & zero-wait SettleAction (0.23 ms p50 [M]).
                shadowHook = SetWinEventHook(ObjectShow, ObjectValue, IntPtr.Zero, seen, process, thread, 0);
            }
            lock (gate)
            {
                hooked = ownHook == IntPtr.Zero ? IntPtr.Zero : window;
                titled = IntPtr.Zero;
                classed = IntPtr.Zero;
            }
        }

        private static void OnEvent(IntPtr hook, int what, IntPtr window, int item, int child, int thread, int time)
        {
            if (!live) return;
            // Forward sub-millisecond mutation events directly to UiaShadowTree (lock-free, O(1)).
            if (what == Foreground || what == ObjectShow || what == ObjectHide || what == ObjectReorder || what == ObjectFocus || what == ObjectState || what == NameChange || what == ObjectValue || what == MoveSizeEnd)
                UiaShadowTree.OnWinEvent(what == Foreground ? GetForegroundWindow() : window, what);
            if (what == ObjectShow || what == ObjectHide || what == ObjectReorder || what == ObjectFocus || what == ObjectState || what == ObjectValue) return;
            if (what == LocationChange || what == NameChange)
            {
                if (item != 0 || child != 0 || window != hooked) return;
                if (what == NameChange)
                {
                    lock (gate) titled = IntPtr.Zero;
                    Stir();
                    return;
                }
            }
            if (what == Foreground) Follow(GetForegroundWindow());
            Stir();
            Action moved = Moved;
            if (moved != null) moved();
            Action opened = Opened;
            if (what == Foreground && opened != null) opened();
        }

        // Windows tells a shell hook window about app windows only, not every tooltip and list item.
        private sealed class Shell : NativeWindow
        {
            private readonly int message;

            internal Shell()
            {
                CreateHandle(new CreateParams());
                message = RegisterWindowMessage("SHELLHOOK");
                RegisterShellHookWindow(Handle);
            }

            internal void Close()
            {
                DeregisterShellHookWindow(Handle);
                DestroyHandle();
            }

            protected override void WndProc(ref Message m)
            {
                if (message != 0 && m.Msg == message)
                {
                    // Created, destroyed and redrawn, which is how a new title arrives.
                    int what = m.WParam.ToInt32() & 0x7FFF;
                    if (what == 1 || what == 2 || what == 6)
                    {
                        Stir();
                        Action opened = Opened;
                        if (opened != null) opened();
                    }
                }
                base.WndProc(ref m);
            }
        }

        // The title of the window in front, up to 255 letters. Any other window's is read each time.
        internal static string Title(IntPtr window)
        {
            lock (gate)
            {
                int now = Environment.TickCount;
                bool keep = live && window == hooked && window != IntPtr.Zero;
                if (keep && window == titled && unchecked(now - titledAt) < Fresh) return title;
                StringBuilder text = new StringBuilder(256);
                GetWindowText(window, text, text.Capacity);
                string read = text.ToString();
                if (keep)
                {
                    titled = window;
                    title = read;
                    titledAt = now;
                }
                return read;
            }
        }

        internal static string Class(IntPtr window)
        {
            lock (gate)
            {
                int now = Environment.TickCount;
                bool keep = live && window != IntPtr.Zero && window == GetForegroundWindow();
                if (keep && window == classed && unchecked(now - classedAt) < Fresh) return kind;
                StringBuilder name = new StringBuilder(128);
                GetClassName(window, name, name.Capacity);
                string read = name.ToString();
                if (keep)
                {
                    classed = window;
                    kind = read;
                    classedAt = now;
                }
                return read;
            }
        }

        // The full path of a window's program, or null when Windows won't say.
        internal static string Path(IntPtr window) { Program found = Of(window); return found == null ? null : found.Path; }

        // Its program's name as Process has it, or null when there's no path to take it from.
        internal static string Name(IntPtr window) { Program found = Of(window); return found == null ? null : found.Name; }

        // A window keeps its program for as long as it lives, so it's only asked once.
        private static Program Of(IntPtr window)
        {
            int process;
            if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out process) == 0 || process == 0) return null;
            lock (gate)
            {
                Program found;
                if (live && programs.TryGetValue(window, out found) && found.Process == process) return found;
                IntPtr handle = OpenProcess(0x1000, false, process);
                if (handle == IntPtr.Zero) return null;
                try
                {
                    StringBuilder path = new StringBuilder(1024);
                    int size = path.Capacity;
                    if (!QueryFullProcessImageName(handle, 0, path, ref size)) return null;
                    string full = path.ToString(), name = full.Substring(full.LastIndexOf('\\') + 1);
                    found = new Program { Process = process, Path = full, Name = name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 4) : name };
                }
                finally { CloseHandle(handle); }
                if (live)
                {
                    if (programs.Count > 256) programs.Clear();
                    programs[window] = found;
                }
                return found;
            }
        }
    }
}
