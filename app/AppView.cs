using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CapriDesktop
{
    // WebView2 without its SDK: Capri finds the Evergreen runtime the way Microsoft's loader does and calls it through COM, so
    // the build stays csc with no packages and no DLLs. Only the interface slots Capri calls are named; the rest keep their
    // place so the slot numbers match WebView2.h.
    internal static class WebViewRuntime
    {
        private const string StableChannel = @"SOFTWARE\Microsoft\EdgeUpdate\ClientState\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
        private const int OldestBuild = 1150;

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CreateInternal(int checkRunning, int runtimeType, [MarshalAs(UnmanagedType.LPWStr)] string userDataFolder, IntPtr options, IEnvironmentMade handler);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string path);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);

        [DllImport("shlwapi.dll")]
        internal static extern IntPtr SHCreateMemStream(byte[] data, uint size);

        private static CreateInternal create;

        // The runtime's own DLL, or null with why it isn't there.
        internal static string Client(out string why)
        {
            why = null;
            foreach (RegistryHive hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            {
                try
                {
                    using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry32))
                    using (RegistryKey channel = root.OpenSubKey(StableChannel))
                    {
                        string folder = channel == null ? null : channel.GetValue("EBWebView") as string;
                        if (string.IsNullOrEmpty(folder)) continue;
                        Version build;
                        if (!Version.TryParse(Path.GetFileName(folder.TrimEnd('\\', '/')), out build) || build.Build < OldestBuild) continue;
                        string dll = Path.Combine(folder, "EBWebView", Architecture(), "EmbeddedBrowserWebView.dll");
                        if (File.Exists(dll)) return dll;
                    }
                }
                catch (System.Security.SecurityException) { }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            why = "Microsoft Edge WebView2 isn't installed. Mini-apps need it: get the Evergreen runtime from Microsoft's WebView2 page.";
            return null;
        }

        private static string Architecture()
        {
            if (IntPtr.Size == 4) return "x86";
            return string.Equals(Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE"), "ARM64", StringComparison.OrdinalIgnoreCase) ? "arm64" : "x64";
        }

        internal static bool Available { get { string why; return Client(out why) != null; } }

        // Starts a browser environment; the handler hears when it's ready. Gives back why it couldn't start, or null.
        internal static string Start(string userDataFolder, IEnvironmentMade handler)
        {
            if (create == null)
            {
                string why, dll = Client(out why);
                if (dll == null) return why;
                IntPtr module = LoadLibraryW(dll);
                IntPtr found = module == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(module, "CreateWebViewEnvironmentWithOptionsInternal");
                if (found == IntPtr.Zero) return "This WebView2 runtime can't be started by Capri (error " + Marshal.GetLastWin32Error() + ").";
                create = (CreateInternal)Marshal.GetDelegateForFunctionPointer(found, typeof(CreateInternal));
            }
            Directory.CreateDirectory(userDataFolder);
            int result = create(1, 0, userDataFolder, IntPtr.Zero, handler);
            return result < 0 ? "WebView2 didn't start (0x" + result.ToString("X8") + ")." : null;
        }
    }

    [ComImport, Guid("b96d755e-0319-4e92-a296-23436f46a1fc"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IWebEnvironment
    {
        void CreateCoreWebView2Controller(IntPtr parentWindow, IControllerMade handler);
        IWebResponse CreateWebResourceResponse(IntPtr content, int statusCode, [MarshalAs(UnmanagedType.LPWStr)] string reasonPhrase, [MarshalAs(UnmanagedType.LPWStr)] string headers);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct WebRect
    {
        internal int Left, Top, Right, Bottom;
    }

    [ComImport, Guid("4d00c0d1-9434-4eb6-8078-8697a560334f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IWebController
    {
        int get_IsVisible();
        void put_IsVisible(int visible);
        WebRect get_Bounds();
        void put_Bounds(WebRect bounds);
        void Slot5(); void Slot6(); void Slot7(); void Slot8(); void Slot9(); void Slot10(); void Slot11(); void Slot12(); void Slot13();
        void Slot14(); void Slot15(); void Slot16(); void Slot17(); void Slot18(); void Slot19(); void Slot20();
        void NotifyParentWindowPositionChanged();
        void Close();
        IWebView get_CoreWebView2();
    }

    [ComImport, Guid("e562e4f0-d7fa-43ac-8d71-c05150499f00"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IWebSettings
    {
        int get_IsScriptEnabled();
        void put_IsScriptEnabled(int on);
        int get_IsWebMessageEnabled();
        void put_IsWebMessageEnabled(int on);
        int get_AreDefaultScriptDialogsEnabled();
        void put_AreDefaultScriptDialogsEnabled(int on);
        int get_IsStatusBarEnabled();
        void put_IsStatusBarEnabled(int on);
        int get_AreDevToolsEnabled();
        void put_AreDevToolsEnabled(int on);
        int get_AreDefaultContextMenusEnabled();
        void put_AreDefaultContextMenusEnabled(int on);
        int get_AreHostObjectsAllowed();
        void put_AreHostObjectsAllowed(int on);
        int get_IsZoomControlEnabled();
        void put_IsZoomControlEnabled(int on);
        int get_IsBuiltInErrorPageEnabled();
        void put_IsBuiltInErrorPageEnabled(int on);
    }

    // ICoreWebView2Settings4: inherits ICoreWebView2Settings (18), _2 (2), _3 (2), then password/autofill (4).
    [ComImport, Guid("cb56846c-4168-4d53-b04f-03b6d6796ff2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IWebSettings4
    {
        void Slot1(); void Slot2(); void Slot3(); void Slot4(); void Slot5(); void Slot6(); void Slot7(); void Slot8(); void Slot9(); void Slot10();
        void Slot11(); void Slot12(); void Slot13(); void Slot14(); void Slot15(); void Slot16(); void Slot17(); void Slot18();
        void Slot19(); void Slot20();
        int get_AreBrowserAcceleratorKeysEnabled();
        void put_AreBrowserAcceleratorKeysEnabled(int on);
        int get_IsPasswordAutosaveEnabled();
        void put_IsPasswordAutosaveEnabled(int on);
        int get_IsGeneralAutofillEnabled();
        void put_IsGeneralAutofillEnabled(int on);
    }

    [ComImport, Guid("76eceacb-0462-4d94-ac83-423a6793775e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IWebView
    {
        IWebSettings get_Settings();
        void Slot2(); void Slot3();
        void NavigateToString([MarshalAs(UnmanagedType.LPWStr)] string html);
        void add_NavigationStarting(INavigationStarting handler, out long token);
        void Slot6(); void Slot7(); void Slot8(); void Slot9(); void Slot10(); void Slot11(); void Slot12();
        void add_NavigationCompleted(INavigationCompleted handler, out long token);
        void Slot14(); void Slot15(); void Slot16(); void Slot17(); void Slot18(); void Slot19(); void Slot20();
        void add_PermissionRequested(IPermissionRequested handler, out long token);
        void Slot22();
        void add_ProcessFailed(IProcessFailed handler, out long token);
        void Slot24();
        void AddScriptToExecuteOnDocumentCreated([MarshalAs(UnmanagedType.LPWStr)] string script, IScriptAdded handler);
        void Slot26(); void Slot27(); void Slot28(); void Slot29();
        void PostWebMessageAsJson([MarshalAs(UnmanagedType.LPWStr)] string json);
        void Slot31();
        void add_WebMessageReceived(IWebMessageReceived handler, out long token);
        void Slot33();
        void CallDevToolsProtocolMethod([MarshalAs(UnmanagedType.LPWStr)] string method, [MarshalAs(UnmanagedType.LPWStr)] string parameters, IDevToolsDone handler);
        void Slot35(); void Slot36(); void Slot37(); void Slot38(); void Slot39(); void Slot40(); void Slot41();
        void add_NewWindowRequested(INewWindowRequested handler, out long token);
        void Slot43(); void Slot44(); void Slot45(); void Slot46(); void Slot47(); void Slot48(); void Slot49(); void Slot50(); void Slot51(); void Slot52();
        void add_WebResourceRequested(IWebResourceRequested handler, out long token);
        void Slot54();
        void AddWebResourceRequestedFilter([MarshalAs(UnmanagedType.LPWStr)] string uri, int context);
    }

    // ICoreWebView2_4: all of ICoreWebView2, _2 and _3 come first, so its own slots start at 71.
    [ComImport, Guid("20d02d59-6df2-42dc-bd06-f98a694b1302"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IWebView4
    {
        void Slot1(); void Slot2(); void Slot3(); void Slot4(); void Slot5(); void Slot6(); void Slot7(); void Slot8(); void Slot9(); void Slot10();
        void Slot11(); void Slot12(); void Slot13(); void Slot14(); void Slot15(); void Slot16(); void Slot17(); void Slot18(); void Slot19(); void Slot20();
        void Slot21(); void Slot22(); void Slot23(); void Slot24(); void Slot25(); void Slot26(); void Slot27(); void Slot28(); void Slot29(); void Slot30();
        void Slot31(); void Slot32(); void Slot33(); void Slot34(); void Slot35(); void Slot36(); void Slot37(); void Slot38(); void Slot39(); void Slot40();
        void Slot41(); void Slot42(); void Slot43(); void Slot44(); void Slot45(); void Slot46(); void Slot47(); void Slot48(); void Slot49(); void Slot50();
        void Slot51(); void Slot52(); void Slot53(); void Slot54(); void Slot55(); void Slot56(); void Slot57(); void Slot58(); void Slot59(); void Slot60();
        void Slot61(); void Slot62(); void Slot63(); void Slot64(); void Slot65(); void Slot66(); void Slot67(); void Slot68(); void Slot69(); void Slot70();
        void Slot71(); void Slot72();
        void add_DownloadStarting(IDownloadStarting handler, out long token);
    }

    [ComImport, Guid("e99bbe21-43e9-4544-a732-282764eafa60"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDownloadArgs
    {
        IntPtr get_DownloadOperation();
        int get_Cancel();
        void put_Cancel(int cancel);
    }

    [ComImport, Guid("efedc989-c396-41ca-83f7-07f845a55724"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDownloadStarting { void Invoke([MarshalAs(UnmanagedType.IUnknown)] object sender, IDownloadArgs args); }

    [ComImport, Guid("5b495469-e119-438a-9b18-7604f25f2e49"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface INavigationStartingArgs
    {
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_Uri();
        int get_IsUserInitiated();
        int get_IsRedirected();
        IntPtr get_RequestHeaders();
        int get_Cancel();
        void put_Cancel(int cancel);
    }

    [ComImport, Guid("30d68b7d-20d9-4752-a9ca-ec8448fbb5c1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface INavigationCompletedArgs
    {
        int get_IsSuccess();
        int get_WebErrorStatus();
    }

    [ComImport, Guid("34acb11c-fc37-4418-9132-f9c21d1eafb9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface INewWindowArgs
    {
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_Uri();
        void put_NewWindow(IntPtr window);
        IntPtr get_NewWindow();
        void put_Handled(int handled);
    }

    [ComImport, Guid("973ae2ef-ff18-4894-8fb2-3c758f046810"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPermissionArgs
    {
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_Uri();
        int get_PermissionKind();
        int get_IsUserInitiated();
        int get_State();
        void put_State(int state);
    }

    [ComImport, Guid("8155a9a4-1474-4a86-8cae-151b0fa6b8ca"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IProcessFailedArgs
    {
        int get_ProcessFailedKind();
    }

    [ComImport, Guid("0f99a40c-e962-4207-9e92-e3d542eff849"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IWebMessageArgs
    {
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_Source();
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_WebMessageAsJson();
    }

    [ComImport, Guid("453e667f-12c7-49d4-be6d-ddbe7956f57a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IWebResourceArgs
    {
        IWebRequest get_Request();
        IWebResponse get_Response();
        void put_Response(IWebResponse response);
    }

    [ComImport, Guid("97055cd4-512c-4264-8b5f-e3f446cea6a5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IWebRequest
    {
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_Uri();
    }

    [ComImport, Guid("aafcc94f-fa27-48fd-97df-830ef75aaec9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IWebResponse
    {
    }

    [ComImport, Guid("4e8a3389-c9d8-4bd2-b6b5-124fee6cc14d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEnvironmentMade { void Invoke(int result, IWebEnvironment environment); }

    [ComImport, Guid("6c4819f3-c9b7-4260-8127-c9f5bde7f68c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IControllerMade { void Invoke(int result, IWebController controller); }

    [ComImport, Guid("b99369f3-9b11-47b5-bc6f-8e7895fcea17"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IScriptAdded { void Invoke(int result, [MarshalAs(UnmanagedType.LPWStr)] string id); }

    [ComImport, Guid("5c4889f0-5ef6-4c5a-952c-d8f1b92d0574"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevToolsDone { void Invoke(int result, [MarshalAs(UnmanagedType.LPWStr)] string json); }

    [ComImport, Guid("9adbe429-f36d-432b-9ddc-f8881fbd76e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface INavigationStarting { void Invoke([MarshalAs(UnmanagedType.IUnknown)] object sender, INavigationStartingArgs args); }

    [ComImport, Guid("d33a35bf-1c49-4f98-93ab-006e0533fe1c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface INavigationCompleted { void Invoke([MarshalAs(UnmanagedType.IUnknown)] object sender, INavigationCompletedArgs args); }

    [ComImport, Guid("d4c185fe-c81c-4989-97af-2d3fa7ab5651"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface INewWindowRequested { void Invoke([MarshalAs(UnmanagedType.IUnknown)] object sender, INewWindowArgs args); }

    [ComImport, Guid("15e1c6a3-c72a-4df3-91d7-d097fbec6bfd"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPermissionRequested { void Invoke([MarshalAs(UnmanagedType.IUnknown)] object sender, IPermissionArgs args); }

    [ComImport, Guid("79e0aea4-990b-42d9-aa1d-0fcc2e5bc7f1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IProcessFailed { void Invoke([MarshalAs(UnmanagedType.IUnknown)] object sender, IProcessFailedArgs args); }

    [ComImport, Guid("57213f19-00e6-49fa-8e07-898ea01ecbd2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IWebMessageReceived { void Invoke([MarshalAs(UnmanagedType.IUnknown)] object sender, IWebMessageArgs args); }

    [ComImport, Guid("ab00b74c-15f1-4646-80e8-e76341d25d71"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IWebResourceRequested { void Invoke([MarshalAs(UnmanagedType.IUnknown)] object sender, IWebResourceArgs args); }

    // A mini-app's own small window beside her. Its page runs in WebView2's own processes; whatever goes wrong in it closes
    // this box and nothing else.
    internal sealed class AppBox : Form, IAppWindow
    {
        private const int PermissionDenied = 2, AllResources = 0, OperationCanceled = 14, BrowserExited = 0, RenderExited = 1, RenderUnresponsive = 2;
        private readonly AppPage page;
        private readonly Panel host = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(18, 20, 28) };
        private IWebEnvironment environment;
        private IWebController controller;
        private IWebView view;
        private bool navigating, loaded, ended;
        private readonly Callbacks events;

        internal AppBox(AppPage page, Form near)
        {
            this.page = page;
            Text = page.Name;
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = host.BackColor;
            ClientSize = new Size(page.Width, page.Height);
            Location = Beside(near, Size);
            Controls.Add(host);
            events = new Callbacks(this);
        }

        internal bool Loaded { get { return loaded; } }

        private static Point Beside(Form near, Size size)
        {
            Rectangle her = near != null && !near.IsDisposed ? near.Bounds : new Rectangle(Cursor.Position, Size.Empty);
            Rectangle area = Screen.FromRectangle(her).WorkingArea;
            int x = her.Left - size.Width - 12;
            if (x < area.Left) x = her.Right + 12;
            if (x + size.Width > area.Right) x = area.Right - size.Width;
            int y = Math.Max(area.Top, Math.Min(her.Bottom - size.Height, area.Bottom - size.Height));
            return new Point(Math.Max(area.Left, x), y);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            string why = Guarded(delegate { return WebViewRuntime.Start(page.DataFolder, events); });
            if (why != null) Fail(why);
        }

        private void EnvironmentMade(int result, IWebEnvironment made)
        {
            Guarded(delegate
            {
                if (ended) return null;
                if (result < 0 || made == null) { Fail("WebView2 didn't start (0x" + result.ToString("X8") + ")."); return null; }
                environment = made;
                environment.CreateCoreWebView2Controller(host.Handle, events);
                return null;
            });
        }

        private void ControllerMade(int result, IWebController made)
        {
            Guarded(delegate
            {
                if (ended) { if (made != null) made.Close(); return null; }
                if (result < 0 || made == null) { Fail("WebView2 couldn't make the app's view (0x" + result.ToString("X8") + ")."); return null; }
                controller = made;
                view = controller.get_CoreWebView2();
                IWebSettings settings = view.get_Settings();
                settings.put_AreDevToolsEnabled(0);
                settings.put_AreDefaultContextMenusEnabled(0);
                settings.put_AreHostObjectsAllowed(0);
                settings.put_IsStatusBarEnabled(0);
                settings.put_IsZoomControlEnabled(0);
                settings.put_AreDefaultScriptDialogsEnabled(0);
                settings.put_IsBuiltInErrorPageEnabled(0);
                settings.put_IsWebMessageEnabled(1);
                IWebSettings4 extra = settings as IWebSettings4;
                if (extra != null)
                {
                    extra.put_AreBrowserAcceleratorKeysEnabled(0);
                    extra.put_IsPasswordAutosaveEnabled(0);
                    extra.put_IsGeneralAutofillEnabled(0);
                }
                long token;
                view.add_NavigationStarting(events, out token);
                view.add_NavigationCompleted(events, out token);
                view.add_NewWindowRequested(events, out token);
                view.add_PermissionRequested(events, out token);
                view.add_ProcessFailed(events, out token);
                view.add_WebMessageReceived(events, out token);
                view.add_WebResourceRequested(events, out token);
                ((IWebView4)view).add_DownloadStarting(events, out token);
                view.AddWebResourceRequestedFilter("*", AllResources);
                Fit();
                controller.put_IsVisible(1);
                view.AddScriptToExecuteOnDocumentCreated(Mods.AppBridge, events);
                return null;
            });
        }

        private void BridgeAdded(int result)
        {
            Guarded(delegate
            {
                if (ended) return null;
                if (result < 0) { Fail("WebView2 wouldn't take the app's bridge (0x" + result.ToString("X8") + ")."); return null; }
                navigating = true;
                view.NavigateToString(page.Html);
                return null;
            });
        }

        private void NavigationStarting(INavigationStartingArgs args)
        {
            Guarded(delegate
            {
                if (navigating) { navigating = false; return null; }
                args.put_Cancel(1);
                return null;
            });
        }

        private void NavigationCompleted(INavigationCompletedArgs args)
        {
            Guarded(delegate
            {
                if (ended || loaded) return null;
                if (args.get_IsSuccess() == 0)
                {
                    int status = args.get_WebErrorStatus();
                    if (status != OperationCanceled) Fail("its page didn't load (WebView2 error " + status + ")");
                    return null;
                }
                loaded = true;
                if (page.Opened != null) page.Opened();
                return null;
            });
        }

        private void NewWindowRequested(INewWindowArgs args)
        {
            Guarded(delegate { args.put_Handled(1); return null; });
        }

        private void PermissionRequested(IPermissionArgs args)
        {
            Guarded(delegate { args.put_State(PermissionDenied); return null; });
        }

        private void ProcessFailed(IProcessFailedArgs args)
        {
            Guarded(delegate
            {
                int kind = args.get_ProcessFailedKind();
                if (kind == RenderExited) Break("its page crashed");
                else if (kind == RenderUnresponsive) Break("its page stopped responding");
                else if (kind == BrowserExited) Fail("WebView2 closed");
                return null;
            });
        }

        private void MessageReceived(IWebMessageArgs args)
        {
            Guarded(delegate
            {
                if (ended) return null;
                string json = args.get_WebMessageAsJson();
                if (page.Received != null && json != null) page.Received(json);
                return null;
            });
        }

        private void ResourceRequested(IWebResourceArgs args)
        {
            string uri = null;
            try { uri = args.get_Request().get_Uri(); }
            catch (Exception error) { if (error is OutOfMemoryException) throw; }
            if (uri == null || !Mods.AppMayReach(uri, page.Hosts)) { Block(args); return; }
            Guarded(delegate
            {
                if (page.Canned == null || !uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return null;
                byte[] body = System.Text.Encoding.UTF8.GetBytes(page.Canned(uri) ?? "");
                IntPtr stream = WebViewRuntime.SHCreateMemStream(body, (uint)body.Length);
                try { args.put_Response(environment.CreateWebResourceResponse(stream, 200, "OK", "Content-Type: text/plain\r\nAccess-Control-Allow-Origin: *")); }
                finally { if (stream != IntPtr.Zero) Marshal.Release(stream); }
                return null;
            });
        }

        // Sends the page a message it hears through capri.onMessage.
        public void Post(string json)
        {
            Guarded(delegate { if (view != null && !ended) view.PostWebMessageAsJson(json); return null; });
        }

        public void Shut()
        {
            ended = true;
            End();
        }

        public void Front()
        {
            if (IsDisposed) return;
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        public void Fault(string why) { Break(why); }

        // For her checks: crashes the page's renderer for real, to show only this box closes.
        public void Crash()
        {
            Guarded(delegate { if (view != null) view.CallDevToolsProtocolMethod("Page.crash", "{}", events); return null; });
        }

        private void DownloadStarting(IDownloadArgs args)
        {
            Guarded(delegate { args.put_Cancel(1); return null; });
        }

        // A request the page may not make gets a 403; if even that fails, the box closes, so nothing goes out unanswered.
        private void Block(IWebResourceArgs args)
        {
            try { args.put_Response(environment.CreateWebResourceResponse(IntPtr.Zero, 403, "Blocked by Capri", "")); }
            catch (Exception error)
            {
                if (error is OutOfMemoryException) throw;
                Brain.Log("mini-app " + page.Id, -1, "couldn't block a request: " + error.Message);
                if (BeginInvokeAllowed) BeginInvoke(new MethodInvoker(delegate { Fail("WebView2 couldn't block a request."); }));
            }
        }

        private void Fit()
        {
            if (controller == null) return;
            Rectangle inside = host.ClientRectangle;
            controller.put_Bounds(new WebRect { Left = 0, Top = 0, Right = inside.Width, Bottom = inside.Height });
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Guarded(delegate { Fit(); return null; });
        }

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            Guarded(delegate { if (controller != null) controller.NotifyParentWindowPositionChanged(); return null; });
        }

        private void Fail(string why)
        {
            if (ended) return;
            ended = true;
            if (page.Failed != null) page.Failed(why);
            End();
        }

        private void Break(string why)
        {
            if (ended) return;
            ended = true;
            if (page.Broke != null) page.Broke(why);
            End();
        }

        private void End()
        {
            if (IsDisposed) return;
            if (IsHandleCreated) BeginInvoke(new MethodInvoker(delegate { if (!IsDisposed) Close(); }));
            else Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            ended = true;
            IWebController closing = controller;
            controller = null;
            view = null;
            environment = null;
            if (closing != null)
            {
                try { closing.Close(); }
                catch (COMException) { }
                catch (InvalidComObjectException) { }
            }
            base.OnFormClosed(e);
            if (page.Closed != null) page.Closed();
        }

        // Every call into WebView2 and every callback out of it runs here, so anything it throws closes this box instead of her.
        private string Guarded(Func<string> work)
        {
            try { return work(); }
            catch (Exception error)
            {
                if (error is OutOfMemoryException || error is StackOverflowException) throw;
                Brain.Log("mini-app " + page.Id, -1, error.GetType().Name + ": " + error.Message);
                if (!ended && BeginInvokeAllowed) BeginInvoke(new MethodInvoker(delegate { Fail("WebView2 had a problem: " + error.Message); }));
                return error.Message;
            }
        }

        private bool BeginInvokeAllowed { get { return IsHandleCreated && !IsDisposed; } }

        // WebView2's callbacks. A plain object of its own, so the box's own COM interfaces as a Form are never handed to WebView2.
        [ComVisible(true)]
        private sealed class Callbacks : IEnvironmentMade, IControllerMade, IScriptAdded, IDevToolsDone, INavigationStarting, INavigationCompleted,
            INewWindowRequested, IPermissionRequested, IProcessFailed, IWebMessageReceived, IWebResourceRequested, IDownloadStarting
        {
            private readonly AppBox box;
            internal Callbacks(AppBox box) { this.box = box; }
            void IEnvironmentMade.Invoke(int result, IWebEnvironment environment) { box.EnvironmentMade(result, environment); }
            void IControllerMade.Invoke(int result, IWebController controller) { box.ControllerMade(result, controller); }
            void IScriptAdded.Invoke(int result, string id) { box.BridgeAdded(result); }
            void IDevToolsDone.Invoke(int result, string json) { }
            void INavigationStarting.Invoke(object sender, INavigationStartingArgs args) { box.NavigationStarting(args); }
            void INavigationCompleted.Invoke(object sender, INavigationCompletedArgs args) { box.NavigationCompleted(args); }
            void INewWindowRequested.Invoke(object sender, INewWindowArgs args) { box.NewWindowRequested(args); }
            void IPermissionRequested.Invoke(object sender, IPermissionArgs args) { box.PermissionRequested(args); }
            void IProcessFailed.Invoke(object sender, IProcessFailedArgs args) { box.ProcessFailed(args); }
            void IWebMessageReceived.Invoke(object sender, IWebMessageArgs args) { box.MessageReceived(args); }
            void IWebResourceRequested.Invoke(object sender, IWebResourceArgs args) { box.ResourceRequested(args); }
            void IDownloadStarting.Invoke(object sender, IDownloadArgs args) { box.DownloadStarting(args); }
        }
    }
}
