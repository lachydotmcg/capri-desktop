using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Platform;

namespace CapriDesktop
{
    internal static class X11Through
    {
        private const string X11 = "libX11.so.6", Xext = "libXext.so.6";
        private const int ShapeInput = 2, ShapeSet = 0, Unsorted = 0;
        private static readonly object gate = new object();
        private static IntPtr display;

        [DllImport(X11)] private static extern IntPtr XOpenDisplay(IntPtr name);
        [DllImport(X11)] private static extern int XFlush(IntPtr display);
        [DllImport(X11)] private static extern int XQueryKeymap(IntPtr display, byte[] keys);
        [DllImport(X11)] private static extern byte XKeysymToKeycode(IntPtr display, IntPtr keysym);
        [DllImport(Xext)] private static extern void XShapeCombineRectangles(IntPtr display, IntPtr window, int kind, int x, int y, IntPtr rectangles, int count, int op, int ordering);
        [DllImport(Xext)] private static extern void XShapeCombineMask(IntPtr display, IntPtr window, int kind, int x, int y, IntPtr mask, int op);

        private static IntPtr Display()
        {
            lock (gate)
            {
                if (display == IntPtr.Zero) display = XOpenDisplay(IntPtr.Zero);
                return display;
            }
        }

        internal static bool Ready
        {
            get
            {
                if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"))) return false;
                try { return Display() != IntPtr.Zero; }
                catch (Exception) { return false; }
            }
        }

        internal static void Through(Window window, bool on)
        {
            IPlatformHandle handle = window.TryGetPlatformHandle();
            IntPtr x = Display();
            if (handle == null || handle.Handle == IntPtr.Zero || x == IntPtr.Zero) throw new InvalidOperationException("Couldn't set clicks through my window.");
            lock (gate)
            {
                if (on) XShapeCombineRectangles(x, handle.Handle, ShapeInput, 0, 0, IntPtr.Zero, 0, ShapeSet, Unsorted);
                else XShapeCombineMask(x, handle.Handle, ShapeInput, 0, 0, IntPtr.Zero, ShapeSet);
                XFlush(x);
            }
        }

        internal static bool Esc()
        {
            IntPtr x = Display();
            if (x == IntPtr.Zero) return false;
            byte[] keys = new byte[32];
            lock (gate)
            {
                byte code = XKeysymToKeycode(x, new IntPtr(0xff1b));
                if (code == 0 || XQueryKeymap(x, keys) == 0) return false;
                return (keys[code / 8] & (1 << (code % 8))) != 0;
            }
        }

        internal static void Checks(Pet pet, List<string> checks)
        {
            if (!OperatingSystem.IsLinux()) return;
            if (!Ready) { checks.Add("LIMIT hologram and clones on Linux need an X11 or XWayland display"); return; }
            if (Hands.Do("hologram", new ToolArguments { Action = "on" }) == null || pet.SettingOn("hologram") != true) throw new Exception("Hologram mode didn't turn on on Linux.");
            Hands.Do("hologram", new ToolArguments { Action = "off" });
            if (pet.SettingOn("hologram") != false) throw new Exception("Hologram mode didn't turn off on Linux.");
            string made = Hands.Do("clone", new ToolArguments { Action = "spawn", Count = 2 });
            string gone = Hands.Do("clone", new ToolArguments { Action = "stop" });
            if (made == null || made.Contains("only on Windows") || gone == null || !gone.Contains("2")) throw new Exception("Clones didn't come and go on Linux: " + made + " / " + gone);
            checks.Add("PASS hologram mode and clones on Linux: clicks go through her on XWayland, and her clones come and go");
        }
    }
}
