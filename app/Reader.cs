using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
#if CROSS
using Avalonia.Controls;
#else
using System.Windows.Forms;
#endif

namespace CapriDesktop
{
    // Her bubbles, HUD, task panel, control badge and clip popup are pictures on layered windows, so a screen reader (NVDA,
    // Narrator, JAWS) has nothing to read in them. Each finished line is also raised as a UI Automation notification from
    // the window showing it, the way Windows' own apps announce things. Windows older than 1709 has no notifications, so there
    // the window's name becomes the line and a polite live region change goes out instead.
    //
    // NVDA only speaks notifications from the app that has focus, so lines she says while you're in another app reach Narrator
    // and JAWS but not NVDA. That's NVDA's rule and nothing a window can change.
    //
    // Mac and Linux share Say, Plain and ReaderLine from here; where their lines go is in cross/Reader.Cross.cs.
    internal static partial class Reader
    {
        // The same words from two of her windows at once (her bubble and her task panel's ending, say) go out once.
        internal const int Echo = 2500;

        // The smoke test hears each announcement here: the window's text and the line.
        internal static Action<string, string> Heard;
        internal static Func<long> Clock = delegate { return (long)(System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency); };

        private static readonly object gate = new object();
        private static string lastLine;
        private static long lastAt;

        internal static string Plain(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return Regex.Replace(text, @"[\s\u0000-\u001f]+", " ").Trim();
        }

        // status: a job step or status note. A newer one replaces any still waiting to be read, so a fast job doesn't queue up,
        // and it never cuts off what the reader is already saying.
        internal static bool Say(Control window, string text, bool status = false)
        {
            string line = Plain(text);
            if (line.Length == 0) return false;
            long now = Clock();
            lock (gate)
            {
                if (line == lastLine && now - lastAt < Echo) return false;
                lastLine = line;
                lastAt = now;
            }
            Action<string, string> heard = Heard;
            if (heard != null) heard(Where(window), line);
            Raise(window, line, status);
            return true;
        }

        // Lets the next line through even if it matches the last one, for the smoke test.
        internal static void Forget()
        {
            lock (gate) { lastLine = null; lastAt = 0; }
        }
#if !CROSS

        // What the last notification Windows was asked for returned, for the smoke test. 0 is S_OK.
        internal static int LastResult = -1;

        private static readonly Dictionary<IntPtr, ReaderHost> hosts = new Dictionary<IntPtr, ReaderHost>();
        private static bool noNotifications;

        private static string Where(Control window)
        {
            return window == null || window.IsDisposed ? "" : window.Text;
        }

        internal static ReaderHost HostOf(Control window)
        {
            if (window == null || window.IsDisposed || !window.IsHandleCreated) return null;
            ReaderHost host;
            lock (gate)
            {
                if (hosts.TryGetValue(window.Handle, out host) && host.Handle == window.Handle) return host;
                host = new ReaderHost(window.Handle);
                hosts[window.Handle] = host;
            }
            return host;
        }

        internal static void Gone(IntPtr handle)
        {
            lock (gate) hosts.Remove(handle);
        }

        private static void Raise(Control window, string line, bool status)
        {
            ReaderHost host = HostOf(window);
            if (host == null) return;
            host.Line = line;
            try
            {
                if (!noNotifications)
                {
                    try
                    {
                        LastResult = ReaderNative.UiaRaiseNotificationEvent(host.Provider, ReaderNative.NotificationOther, status ? ReaderNative.CurrentThenMostRecent : ReaderNative.All, line, status ? "Capri.Status" : "Capri.Line");
                        return;
                    }
                    catch (EntryPointNotFoundException) { noNotifications = true; }
                }
                LastResult = ReaderNative.UiaRaiseAutomationEvent(host.Provider, ReaderNative.LiveRegionChanged);
            }
            catch (DllNotFoundException) { LastResult = -2; }
            catch (COMException error) { LastResult = error.ErrorCode; }
        }
#endif
    }

    // One finished line at a time for a window that redraws the same words many times a second. A line that only grows
    // (the same words with more after them) reads just what's new.
    internal sealed class ReaderLine
    {
        private string said;
        private object turn;

        internal bool Show(Control window, string text, object lineTurn = null, bool status = false)
        {
            string line = Reader.Plain(text);
            if (line.Length == 0) return false;
            if (!Equals(lineTurn, turn)) { said = null; turn = lineTurn; }
            if (line == said) return false;
            string news = said != null && line.StartsWith(said, StringComparison.Ordinal) ? line.Substring(said.Length).Trim() : line;
            said = line;
            return news.Length > 0 && Reader.Say(window, news, status);
        }

        internal void Clear()
        {
            said = null;
            turn = null;
        }
    }

#if !CROSS
    // Answers WM_GETOBJECT for one of her windows with a provider that names the window after her last line there, so a
    // screen reader that looks at the window reads it too.
    internal sealed class ReaderHost : NativeWindow
    {
        internal readonly ReaderProvider Provider;

        internal ReaderHost(IntPtr window)
        {
            Provider = new ReaderProvider(window);
            AssignHandle(window);
        }

        internal string Line { get { return Provider.Line; } set { Provider.Line = value; } }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x003D && unchecked((int)message.LParam.ToInt64()) == ReaderNative.UiaRootObjectId)
            {
                try { message.Result = ReaderNative.UiaReturnRawElementProvider(message.HWnd, message.WParam, message.LParam, Provider); return; }
                catch (DllNotFoundException) { }
            }
            if (message.Msg == 0x0082)
            {
                IntPtr handle = message.HWnd;
                try
                {
                    ReaderNative.UiaReturnRawElementProvider(handle, IntPtr.Zero, IntPtr.Zero, null);
                    ReaderNative.UiaDisconnectProvider(Provider);
                }
                catch (EntryPointNotFoundException) { }
                catch (DllNotFoundException) { }
                Provider.Window = IntPtr.Zero;
                Reader.Gone(handle);
            }
            base.WndProc(ref message);
        }
    }

    [ComImport, Guid("d6dd68d1-86fd-4332-8666-9abedea2d24c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IRawElementProviderSimple
    {
        int ProviderOptions { get; }
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetPatternProvider(int patternId);
        object GetPropertyValue(int propertyId);
        IRawElementProviderSimple HostRawElementProvider { get; }
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class ReaderProvider : IRawElementProviderSimple
    {
        private volatile string line;
        internal volatile IntPtr Window;

        internal ReaderProvider(IntPtr window) { Window = window; }

        internal string Line { get { return line; } set { line = value; } }

        public int ProviderOptions { get { return 2; } }

        public object GetPatternProvider(int patternId) { return null; }

        public object GetPropertyValue(int propertyId)
        {
            if (propertyId == ReaderNative.NameProperty) return line;
            if (propertyId == ReaderNative.LiveSettingProperty) return line == null ? null : (object)1;
            return null;
        }

        public IRawElementProviderSimple HostRawElementProvider
        {
            get
            {
                IntPtr window = Window;
                IRawElementProviderSimple host;
                if (window == IntPtr.Zero || ReaderNative.UiaHostProviderFromHwnd(window, out host) != 0) return null;
                return host;
            }
        }
    }

    internal static class ReaderNative
    {
        internal const int UiaRootObjectId = -25;
        internal const int NameProperty = 30005;
        internal const int LiveSettingProperty = 30135;
        internal const int LiveRegionChanged = 20024;
        internal const int NotificationOther = 4;
        internal const int All = 2, CurrentThenMostRecent = 4;

        [DllImport("UIAutomationCore.dll")] internal static extern IntPtr UiaReturnRawElementProvider(IntPtr window, IntPtr wParam, IntPtr lParam, IRawElementProviderSimple provider);
        [DllImport("UIAutomationCore.dll")] internal static extern int UiaHostProviderFromHwnd(IntPtr window, out IRawElementProviderSimple provider);
        [DllImport("UIAutomationCore.dll")] internal static extern int UiaRaiseAutomationEvent(IRawElementProviderSimple provider, int eventId);
        [DllImport("UIAutomationCore.dll")] internal static extern int UiaDisconnectProvider(IRawElementProviderSimple provider);
        [DllImport("UIAutomationCore.dll")] internal static extern int UiaRaiseNotificationEvent(IRawElementProviderSimple provider, int kind, int processing, [MarshalAs(UnmanagedType.BStr)] string displayString, [MarshalAs(UnmanagedType.BStr)] string activityId);
    }
#endif
}
