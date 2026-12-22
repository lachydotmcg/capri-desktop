using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using Tmds.DBus.Protocol;

namespace CapriDesktop
{
    // Where her lines go for screen readers on Mac and Linux. Say, the echo guard and ReaderLine are shared with Windows in
    // app/Reader.cs.
    //
    // Mac: VoiceOver gets each line as an announcement request posted for her app. Avalonia 11.3 can post a live region change
    // instead, but only from an element VoiceOver has already walked into, and her bubble is a click-through overlay it never
    // walks into, so that would mostly say nothing.
    //
    // Linux: Avalonia 11.3 has no AT-SPI at all, so nothing in her windows reaches Orca. Orca 49 and newer has its own D-Bus
    // service on the session bus that presents a message, and the line goes there. An older Orca, or one without
    // python3-dasbus, doesn't have it, and then the line goes nowhere. She never starts Orca.
    internal static partial class Reader
    {
        // The route that took a line and the line, for the smoke test: "VoiceOver", or the Orca service name.
        internal static Action<string, string> Sent;
        // The smoke test runs the real routes only while its own reader check is on, so the rest of the smoke test stays quiet.
        internal static bool Checking;
        // The bus Orca is looked for on. Null is the session bus; the smoke test points this at a bus of its own.
        internal static string OrcaBus;

        private static string Where(Control window)
        {
            Window top = window == null ? null : TopLevel.GetTopLevel(window) as Window;
            return top == null ? "" : top.Title ?? "";
        }

        private static void Raise(Control window, string line, bool status)
        {
            if (Program.Smoke != null && !Checking) return;
            if (OperatingSystem.IsMacOS())
            {
                if (Dispatcher.UIThread.CheckAccess()) MacSay(line, status);
                else Dispatcher.UIThread.Post(() => MacSay(line, status));
            }
            else if (OperatingSystem.IsLinux()) OrcaSay(line, status);
        }

        // VoiceOver

        private const string ObjC = "/usr/lib/libobjc.A.dylib";
        private const string AppKit = "/System/Library/Frameworks/AppKit.framework/AppKit";
        // NSAccessibilityPriorityLevel: her lines go at medium, so they don't cut off what VoiceOver is reading; status notes at low.
        private const long PriorityLow = 10, PriorityMedium = 50;
        private static IntPtr appKit;

        [DllImport(ObjC)] private static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] private static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC)] private static extern IntPtr objc_autoreleasePoolPush();
        [DllImport(ObjC)] private static extern void objc_autoreleasePoolPop(IntPtr pool);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr Send(IntPtr receiver, IntPtr selector);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr SendText(IntPtr receiver, IntPtr selector, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr SendNumber(IntPtr receiver, IntPtr selector, long value);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr SendObject(IntPtr receiver, IntPtr selector, IntPtr value);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr SendPairs(IntPtr receiver, IntPtr selector, IntPtr[] objects, IntPtr[] keys, nuint count);
        [DllImport(AppKit)] private static extern void NSAccessibilityPostNotificationWithUserInfo(IntPtr element, IntPtr notification, IntPtr userInfo);

        // AppKit's own NSString constants, read from AppKit rather than spelled out here.
        private static IntPtr Constant(string name)
        {
            if (appKit == IntPtr.Zero) appKit = NativeLibrary.Load(AppKit);
            return Marshal.ReadIntPtr(NativeLibrary.GetExport(appKit, name));
        }

        private static bool MacSay(string line, bool status)
        {
            IntPtr pool = IntPtr.Zero;
            try
            {
                pool = objc_autoreleasePoolPush();
                IntPtr app = Send(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
                IntPtr note = Constant("NSAccessibilityAnnouncementRequestedNotification");
                IntPtr said = Constant("NSAccessibilityAnnouncementKey"), priority = Constant("NSAccessibilityPriorityKey");
                IntPtr text = SendText(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), line);
                IntPtr level = SendNumber(objc_getClass("NSNumber"), sel_registerName("numberWithLong:"), status ? PriorityLow : PriorityMedium);
                if (app == IntPtr.Zero || note == IntPtr.Zero || said == IntPtr.Zero || priority == IntPtr.Zero || text == IntPtr.Zero || level == IntPtr.Zero) return false;
                IntPtr info = SendPairs(objc_getClass("NSDictionary"), sel_registerName("dictionaryWithObjects:forKeys:count:"), new[] { text, level }, new[] { said, priority }, 2);
                if (info == IntPtr.Zero) return false;
                // What the request will actually carry, read back out of it.
                string carried = Marshal.PtrToStringUTF8(Send(SendObject(info, sel_registerName("objectForKey:"), said), sel_registerName("UTF8String")));
                NSAccessibilityPostNotificationWithUserInfo(app, note, info);
                Action<string, string> sent = Sent;
                if (sent != null) sent("VoiceOver", carried);
                return true;
            }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
            finally { if (pool != IntPtr.Zero) objc_autoreleasePoolPop(pool); }
        }

        // Orca

        // Orca 51 renamed its service; 49 and 50 use the first name.
        private static readonly string[] OrcaNames = { "org.gnome.Orca1.Service", "org.gnome.Orca.Service" };
        private static readonly object orcaGate = new object();
        private static readonly List<(string Line, bool Status)> orcaWaiting = new List<(string, bool)>();
        private static bool orcaRunning;
        private static DBusConnection orcaTalk;
        private static string orcaAddress;

        // One line at a time off her UI thread, in order. A newer status note replaces one still waiting, like on Windows.
        private static void OrcaSay(string line, bool status)
        {
            lock (orcaGate)
            {
                if (status) orcaWaiting.RemoveAll(waiting => waiting.Status);
                if (orcaWaiting.Count >= 20) orcaWaiting.RemoveAt(0);
                orcaWaiting.Add((line, status));
                if (orcaRunning) return;
                orcaRunning = true;
            }
            ThreadPool.QueueUserWorkItem(delegate { OrcaRun(); });
        }

        private static void OrcaRun()
        {
            while (true)
            {
                string line;
                lock (orcaGate)
                {
                    if (orcaWaiting.Count == 0) { orcaRunning = false; return; }
                    line = orcaWaiting[0].Line;
                    orcaWaiting.RemoveAt(0);
                }
                try { OrcaPresent(line); }
                catch (Exception)
                {
                    DBusConnection old = orcaTalk;
                    orcaTalk = null;
                    old?.Dispose();
                }
            }
        }

        private static void OrcaPresent(string line)
        {
            string address = OrcaBus ?? DBusAddress.Session;
            if (string.IsNullOrEmpty(address)) return;
            if (orcaTalk == null || orcaAddress != address)
            {
                orcaTalk?.Dispose();
                orcaTalk = null;
                DBusConnection made = new DBusConnection(address);
                try { Task.Run(() => made.ConnectAsync().AsTask()).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult(); }
                catch (Exception) { made.Dispose(); throw; }
                orcaTalk = made;
                orcaAddress = address;
            }
            foreach (string name in OrcaNames)
            {
                bool took;
                try
                {
                    MessageBuffer message;
                    using (MessageWriter writer = orcaTalk.GetMessageWriter())
                    {
                        writer.WriteMethodCallHeader(destination: name, path: "/" + name.Replace('.', '/'), @interface: name, member: "PresentMessage", signature: "s", flags: MessageFlags.NoAutoStart);
                        writer.WriteString(line);
                        message = writer.CreateMessage();
                    }
                    DBusConnection talk = orcaTalk;
                    took = Task.Run(() => talk.CallMethodAsync(message, (reply, _) => reply.GetBodyReader().ReadBool())).WaitAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult();
                }
                catch (DBusErrorReplyException) { continue; }
                if (!took) continue;
                Action<string, string> sent = Sent;
                if (sent != null) sent(name, line);
                return;
            }
        }
    }
}
