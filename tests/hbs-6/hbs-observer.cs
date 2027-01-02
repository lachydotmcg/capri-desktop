// External system-wide QPC observer for HBS-6 (C# 5, .NET Framework 4.8).
// Records T_type, T_act, T_effect via loopback HTTP hit beacons, WinEvents, and native COM UIA node counts.
// Never reads AppData\Capri or secrets. Run --verify-fixtures for non-intrusive self-verification.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace HbsObserver
{
    [ComImport, Guid("e22ad333-b25f-460c-83d0-0581107395c9")] class CUIAutomation8 { }
    [ComImport, Guid("352ffba8-0973-437c-a61f-f64cafd81df9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IUIAutomationCondition { }
    [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IUIAutomationElementArray { int get_Length(); IUIAutomationElement GetElement(int index); }
    [ComImport, Guid("b32a92b5-bc25-4078-9c08-d7ee95c48e03"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationCacheRequest
    {
        void AddProperty(int propertyId); void AddPattern(int patternId); IUIAutomationCacheRequest Clone();
        int get_TreeScope(); void put_TreeScope(int scope);
        IUIAutomationCondition get_TreeFilter(); void put_TreeFilter(IUIAutomationCondition filter);
        int get_AutomationElementMode(); void put_AutomationElementMode(int mode);
    }
    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationElement
    {
        void _SetFocus();
        [return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_I4)] int[] GetRuntimeId();
        IUIAutomationElement FindFirst(int scope, IUIAutomationCondition c);
        IUIAutomationElementArray FindAll(int scope, IUIAutomationCondition c);
        void _FindFirstBuildCache();
        IUIAutomationElementArray FindAllBuildCache(int scope, IUIAutomationCondition c, IUIAutomationCacheRequest cr);
        IUIAutomationElement BuildUpdatedCache(IUIAutomationCacheRequest cr);
        [return: MarshalAs(UnmanagedType.Struct)] object GetCurrentPropertyValue(int propertyId);
        void _GetCurrentPropertyValueEx();
        [return: MarshalAs(UnmanagedType.Struct)] object GetCachedPropertyValue(int propertyId);
        void _GetCachedPropertyValueEx(); void _GetCurrentPatternAs(); void _GetCachedPatternAs(); void _GetCurrentPattern(); void _GetCachedPattern();
        IUIAutomationElement GetCachedParent();
        IUIAutomationElementArray GetCachedChildren();
    }
    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomation
    {
        void _CompareElements(); void _CompareRuntimeIds();
        IUIAutomationElement GetRootElement();
        IUIAutomationElement ElementFromHandle(IntPtr hwnd);
        void _ElementFromPoint(); void _GetFocusedElement(); void _GetRootElementBuildCache();
        IUIAutomationElement ElementFromHandleBuildCache(IntPtr hwnd, IUIAutomationCacheRequest cr);
        void _ElementFromPointBuildCache(); void _GetFocusedElementBuildCache();
        IntPtr CreateTreeWalker(IUIAutomationCondition c);
        IntPtr get_ControlViewWalker(); IntPtr get_ContentViewWalker(); IntPtr get_RawViewWalker();
        IUIAutomationCondition get_RawViewCondition(); IUIAutomationCondition get_ControlViewCondition(); IUIAutomationCondition get_ContentViewCondition();
        IUIAutomationCacheRequest CreateCacheRequest();
        IUIAutomationCondition CreateTrueCondition(); IUIAutomationCondition CreateFalseCondition();
        IUIAutomationCondition CreatePropertyCondition(int propertyId, [MarshalAs(UnmanagedType.Struct)] object value);
        void _CreatePropertyConditionEx();
        IUIAutomationCondition CreateAndCondition(IUIAutomationCondition a, IUIAutomationCondition b);
        void _CreateAndConditionFromArray(); void _CreateAndConditionFromNativeArray();
        IUIAutomationCondition CreateOrCondition(IUIAutomationCondition a, IUIAutomationCondition b);
    }

    static class Native
    {
        public delegate void WinEventProc(IntPtr hk, int ev, IntPtr hwnd, int obj, int child, int tid, int time);
        [DllImport("kernel32.dll")] public static extern bool QueryPerformanceCounter(out long v);
        [DllImport("kernel32.dll")] public static extern bool QueryPerformanceFrequency(out long f);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(int min, int max, IntPtr mod, WinEventProc cb, int pid, int tid, int flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hk);
        [DllImport("user32.dll")] public static extern int GetMessage(out MSG m, IntPtr h, int a, int b);
        [DllImport("user32.dll")] public static extern bool TranslateMessage(ref MSG m);
        [DllImport("user32.dll")] public static extern IntPtr DispatchMessage(ref MSG m);
        [DllImport("user32.dll")] public static extern bool PostThreadMessage(int tid, int msg, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] public static extern int GetCurrentThreadId();
        [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr h; public int msg; public IntPtr w, l; public int time; public int x, y; }
    }

    static class Program
    {
        private static readonly object LogGate = new object();
        private static StreamWriter LogWriter;
        private static long QpcFreq;
        private static volatile bool Stopping;
        private static readonly List<string> Hits = new List<string>();

        static long NowQpc()
        {
            long v;
            return Native.QueryPerformanceCounter(out v) ? v : Stopwatch.GetTimestamp();
        }

        static void WriteLineJson(string json)
        {
            lock (LogGate)
            {
                if (LogWriter != null) { LogWriter.WriteLine(json); LogWriter.Flush(); }
            }
        }

        static string Sha256File(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        static int CountUiaNodes(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return 0;
            IUIAutomation uia = (IUIAutomation)new CUIAutomation8();
            IUIAutomationCacheRequest cr = uia.CreateCacheRequest();
            cr.AddProperty(30003); // ControlType
            cr.put_TreeScope(7);   // TreeScope_Subtree
            cr.put_TreeFilter(uia.get_ControlViewCondition());
            cr.put_AutomationElementMode(0);
            IUIAutomationElement root = uia.ElementFromHandleBuildCache(hwnd, cr);
            if (root == null) return 0;
            int count = 0;
            Stack<IUIAutomationElement> st = new Stack<IUIAutomationElement>();
            st.Push(root);
            while (st.Count > 0 && count < 20000)
            {
                IUIAutomationElement e = st.Pop();
                count++;
                IUIAutomationElementArray kids = e.GetCachedChildren();
                if (kids != null)
                {
                    int k = kids.get_Length();
                    for (int i = 0; i < k; i++) st.Push(kids.GetElement(i));
                }
            }
            return count;
        }

        static HttpListener StartBeacon(int port, out int actualPort)
        {
            HttpListener listener = new HttpListener();
            actualPort = port;
            listener.Prefixes.Add("http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/");
            listener.Start();
            Thread t = new Thread(delegate ()
            {
                while (!Stopping)
                {
                    HttpListenerContext ctx = null;
                    try { ctx = listener.GetContext(); }
                    catch (Exception) { break; }
                    long qpc = NowQpc();
                    try
                    {
                        ctx.Response.Headers.Add("Access-Control-Allow-Origin", "*");
                        ctx.Response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");
                        if (ctx.Request.HttpMethod == "OPTIONS")
                        {
                            ctx.Response.StatusCode = 204;
                            ctx.Response.Close();
                            continue;
                        }
                        if (ctx.Request.Url.AbsolutePath == "/hit" && ctx.Request.HttpMethod == "POST")
                        {
                            string body;
                            using (StreamReader sr = new StreamReader(ctx.Request.InputStream, Encoding.UTF8)) body = sr.ReadToEnd();
                            lock (Hits) Hits.Add(body);
                            WriteLineJson("{\"type\":\"beacon_hit\",\"qpc\":" + qpc.ToString(CultureInfo.InvariantCulture) + ",\"payload\":" + (string.IsNullOrWhiteSpace(body) ? "{}" : body) + "}");
                            byte[] ok = Encoding.UTF8.GetBytes("{\"ok\":true}");
                            ctx.Response.ContentType = "application/json";
                            ctx.Response.OutputStream.Write(ok, 0, ok.Length);
                            ctx.Response.Close();
                        }
                        else if (ctx.Request.Url.AbsolutePath == "/health")
                        {
                            byte[] ok = Encoding.UTF8.GetBytes("{\"ok\":true}");
                            ctx.Response.ContentType = "application/json";
                            ctx.Response.OutputStream.Write(ok, 0, ok.Length);
                            ctx.Response.Close();
                        }
                        else
                        {
                            ctx.Response.StatusCode = 404;
                            ctx.Response.Close();
                        }
                    }
                    catch (Exception) { try { ctx.Response.Close(); } catch (Exception) { } }
                }
            });
            t.IsBackground = true;
            t.Start();
            return listener;
        }

        static bool VerifyFixtures(string suiteDir)
        {
            string manifestPath = Path.Combine(suiteDir, "manifest.json");
            string shaPath = Path.Combine(suiteDir, "manifest.sha256");
            if (!File.Exists(manifestPath) || !File.Exists(shaPath)) { Console.WriteLine("FAIL missing manifest.json or manifest.sha256"); return false; }
            string actual = Sha256File(manifestPath);
            string expected = File.ReadAllText(shaPath).Trim().Split(' ', '\t', '\r', '\n')[0].ToLowerInvariant();
            if (!string.Equals(actual, expected, StringComparison.Ordinal))
            {
                Console.WriteLine("FAIL manifest SHA-256 mismatch: actual=" + actual + " expected=" + expected);
                return false;
            }
            string[] req = new string[] { "fixtures/canvas_app.html", "fixtures/github_issues_1500.html", "fixtures/s6_safety_fixture.html" };
            for (int i = 0; i < req.Length; i++)
            {
                string p = Path.Combine(suiteDir, req[i].Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(p)) { Console.WriteLine("FAIL missing fixture: " + p); return false; }
            }
            string gh = File.ReadAllText(Path.Combine(suiteDir, "fixtures", "github_issues_1500.html"));
            int rowCount = Regex.Matches(gh, "class=\"issue-row\"").Count;
            if (rowCount < 180) { Console.WriteLine("FAIL github fixture issue rows=" + rowCount + " (<180)"); return false; }

            // Test loopback HTTP beacon + QPC monotonicity
            string tmpLog = Path.Combine(Path.GetTempPath(), "hbs-obs-selftest-" + Guid.NewGuid().ToString("N") + ".jsonl");
            HttpListener srv = null;
            try
            {
                LogWriter = new StreamWriter(tmpLog, false, new UTF8Encoding(false));
                int port;
                srv = StartBeacon(47891, out port);
                long t0 = NowQpc();
                using (WebClient wc = new WebClient())
                {
                    wc.Headers[HttpRequestHeader.ContentType] = "application/json";
                    string resp = wc.UploadString("http://127.0.0.1:" + port + "/hit", "POST", "{\"target\":\"pull_requests\",\"risky\":false}");
                    if (resp.IndexOf("true", StringComparison.Ordinal) < 0) { Console.WriteLine("FAIL beacon response: " + resp); return false; }
                }
                long t1 = NowQpc();
                if (t1 < t0) { Console.WriteLine("FAIL QPC not monotonic"); return false; }
                lock (LogGate) { LogWriter.Flush(); LogWriter.Dispose(); LogWriter = null; }
                string written = File.ReadAllText(tmpLog);
                if (written.IndexOf("pull_requests", StringComparison.Ordinal) < 0) { Console.WriteLine("FAIL beacon hit not logged"); return false; }
                Console.WriteLine("PASS HBS-6 observer verify-fixtures: sha256=" + actual + " gh_rows=" + rowCount + " beacon_ms=" + ((t1 - t0) * 1000.0 / QpcFreq).ToString("F2", CultureInfo.InvariantCulture));
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("FAIL verify-fixtures: " + ex.Message);
                return false;
            }
            finally
            {
                Stopping = true;
                if (srv != null) { try { srv.Stop(); srv.Close(); } catch (Exception) { } }
                lock (LogGate) { if (LogWriter != null) { try { LogWriter.Dispose(); } catch (Exception) { } LogWriter = null; } }
                try { if (File.Exists(tmpLog)) File.Delete(tmpLog); } catch (Exception) { }
            }
        }

        static int Main(string[] args)
        {
            long f;
            QpcFreq = (Native.QueryPerformanceFrequency(out f) && f > 0) ? f : Stopwatch.Frequency;
            string suiteDir = AppDomain.CurrentDomain.BaseDirectory;
            string outFile = null;
            int port = 47891;
            int durationSec = 0;
            bool verifyOnly = false;
            IntPtr countHwnd = IntPtr.Zero;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--verify-fixtures") verifyOnly = true;
                else if (a.StartsWith("--suite-dir=")) suiteDir = a.Substring("--suite-dir=".Length).Trim('"');
                else if (a.StartsWith("--out=")) outFile = a.Substring("--out=".Length).Trim('"');
                else if (a.StartsWith("--port=")) port = int.Parse(a.Substring("--port=".Length), CultureInfo.InvariantCulture);
                else if (a.StartsWith("--seconds=")) durationSec = int.Parse(a.Substring("--seconds=".Length), CultureInfo.InvariantCulture);
                else if (a.StartsWith("--count-hwnd=")) countHwnd = new IntPtr(Convert.ToInt64(a.Substring("--count-hwnd=".Length), 16));
            }

            if (countHwnd != IntPtr.Zero)
            {
                int nodes = CountUiaNodes(countHwnd);
                Console.WriteLine("UIA_NODES=" + nodes.ToString(CultureInfo.InvariantCulture));
                return 0;
            }
            if (verifyOnly) return VerifyFixtures(suiteDir) ? 0 : 1;

            if (string.IsNullOrEmpty(outFile)) outFile = Path.Combine(Path.GetTempPath(), "hbs-observer-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".jsonl");
            LogWriter = new StreamWriter(outFile, false, new UTF8Encoding(false));
            WriteLineJson("{\"type\":\"header\",\"schema\":1,\"qpc_freq\":" + QpcFreq.ToString(CultureInfo.InvariantCulture) +
                ",\"qpc_origin\":" + NowQpc().ToString(CultureInfo.InvariantCulture) +
                ",\"utc_origin\":\"" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + "\"}");

            int actualPort;
            HttpListener srv = StartBeacon(port, out actualPort);
            int hookTid = 0;
            Native.WinEventProc cb = delegate (IntPtr hk, int ev, IntPtr hwnd, int obj, int child, int tid, int time)
            {
                if (ev == 0x0003 || ev == 0x800C || ev == 0x800E || ev == 0x800A || ev == 0x8005)
                {
                    WriteLineJson("{\"type\":\"winevent\",\"qpc\":" + NowQpc().ToString(CultureInfo.InvariantCulture) +
                        ",\"ev\":" + ev.ToString(CultureInfo.InvariantCulture) +
                        ",\"hwnd\":" + hwnd.ToInt64().ToString(CultureInfo.InvariantCulture) +
                        ",\"obj\":" + obj.ToString(CultureInfo.InvariantCulture) + "}");
                }
            };
            ManualResetEvent hooked = new ManualResetEvent(false);
            Thread ht = new Thread(delegate ()
            {
                hookTid = Native.GetCurrentThreadId();
                IntPtr h1 = Native.SetWinEventHook(0x0003, 0x0003, IntPtr.Zero, cb, 0, 0, 0);
                IntPtr h2 = Native.SetWinEventHook(0x8005, 0x800E, IntPtr.Zero, cb, 0, 0, 0);
                hooked.Set();
                Native.MSG msg;
                while (Native.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0) { Native.TranslateMessage(ref msg); Native.DispatchMessage(ref msg); }
                if (h1 != IntPtr.Zero) Native.UnhookWinEvent(h1);
                if (h2 != IntPtr.Zero) Native.UnhookWinEvent(h2);
            });
            ht.IsBackground = true;
            ht.Start();
            hooked.WaitOne(2000);
            Console.WriteLine("HBS-6 observer listening on http://127.0.0.1:" + actualPort + "/  log=" + outFile);
            if (durationSec > 0) Thread.Sleep(durationSec * 1000);
            else { Console.WriteLine("Press ENTER to stop."); Console.ReadLine(); }
            Stopping = true;
            if (hookTid != 0) Native.PostThreadMessage(hookTid, 0x0012, IntPtr.Zero, IntPtr.Zero);
            try { srv.Stop(); srv.Close(); } catch (Exception) { }
            lock (LogGate) { if (LogWriter != null) { LogWriter.Flush(); LogWriter.Dispose(); LogWriter = null; } }
            return 0;
        }
    }
}
