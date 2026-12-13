#if EXPERIMENTAL_MINI_APPS
using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace CapriDesktop
{
    internal static class MiniAppRuntime
    {
        private const string CoreName = "Microsoft.Web.WebView2.Core";
        private static string loaderFolder;
        private static Assembly sdk;

        [DllImport("kernel32.dll")]
        private static extern bool IsWow64Process2(IntPtr process, out ushort processMachine, out ushort nativeMachine);

        internal static void Attach()
        {
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
        }

        private static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            if (new AssemblyName(args.Name).Name != CoreName) return null;
            if (sdk == null)
            {
                using (Stream resource = Resource(CoreName + ".dll"))
                using (MemoryStream bytes = new MemoryStream())
                {
                    resource.CopyTo(bytes);
                    sdk = Assembly.Load(bytes.ToArray());
                }
            }
            return sdk.FullName == args.Name ? sdk : null;
        }

        private static Stream Resource(string name)
        {
            Stream resource = typeof(MiniAppRuntime).Assembly.GetManifestResourceStream("Capri.WebView2." + name);
            if (resource == null) throw new IOException("The experimental build is missing its WebView2 SDK.");
            return resource;
        }

        private static string Architecture()
        {
            ushort process, native;
            if (IsWow64Process2(new IntPtr(-1), out process, out native))
            {
                switch (process == 0 ? native : process)
                {
                    case 0x014c: return "x86";
                    case 0x8664: return "x64";
                    case 0xaa64: return "arm64";
                }
            }
            throw new PlatformNotSupportedException("This Windows architecture isn't supported by her mini-app viewer.");
        }

        internal static void RequirePrivateFolder(string path)
        {
            if (Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The app's private data folder is linked somewhere else.");
        }

        internal static void Prepare(string folder)
        {
            if (loaderFolder != null) return;
            string root = Path.GetDirectoryName(folder);
            RequirePrivateFolder(root);
            Directory.CreateDirectory(root);
            string loader = Path.Combine(root, "sdk-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(loader);
            using (Stream input = Resource("WebView2Loader-" + Architecture() + ".dll"))
            using (FileStream output = new FileStream(Path.Combine(loader, "WebView2Loader.dll"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                input.CopyTo(output);
            SetLoader(loader);
            loaderFolder = loader;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SetLoader(string folder)
        {
            CoreWebView2Environment.SetLoaderDllFolderPath(folder);
        }
    }

    internal sealed class AppBox : Form, IAppWindow
    {
        private readonly AppPage page;
        private readonly Panel host = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(18, 20, 28) };
        private readonly Timer deadline = new Timer { Interval = 20000 };
        private readonly string document = "https://mini-app.invalid/" + Guid.NewGuid().ToString("N") + "/";
        private CoreWebView2Environment environment;
        private CoreWebView2Controller controller;
        private CoreWebView2 view;
        private bool loading, serving, ready, ended;
        private readonly bool smoke;

        internal AppBox(AppPage page, Form near, bool smoke)
        {
            this.page = page;
            this.smoke = smoke;
            Text = page.Name;
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = host.BackColor;
            Rectangle area = Screen.FromRectangle(near == null ? new Rectangle(Cursor.Position, Size.Empty) : near.Bounds).WorkingArea;
            ClientSize = new Size(Math.Min(area.Width - 24, page.Width), Math.Min(area.Height - 48, page.Height));
            Location = Beside(near, Size);
            Controls.Add(host);
            deadline.Tick += delegate { Stop("The mini-app didn't finish opening in WebView2.", false); };
        }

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

        protected override async void OnShown(EventArgs args)
        {
            base.OnShown(args);
            NetGate.Changed += PrivacyChanged;
            deadline.Start();
            try
            {
                if (!Mods.MiniAppsAllowed) { Stop("Mini-apps are paused in Privacy.", false); return; }
                MiniAppRuntime.Prepare(page.DataFolder);
                MiniAppRuntime.RequirePrivateFolder(page.DataFolder);
                environment = await CoreWebView2Environment.CreateAsync(null, page.DataFolder,
                    new CoreWebView2EnvironmentOptions { ExclusiveUserDataFolderAccess = true, AllowSingleSignOnUsingOSPrimaryAccount = false });
                if (!string.Equals(Path.GetFullPath(environment.UserDataFolder), Path.GetFullPath(page.DataFolder), StringComparison.OrdinalIgnoreCase))
                    throw new IOException("WebView2 didn't use the mini-app's private folder.");
                if (ended) return;
                CoreWebView2ControllerOptions options = environment.CreateCoreWebView2ControllerOptions();
                options.IsInPrivateModeEnabled = true;
                CoreWebView2Controller opened = await environment.CreateCoreWebView2ControllerAsync(host.Handle, options);
                if (ended) { opened.Close(); return; }
                controller = opened;
                controller.AllowExternalDrop = false;
                view = controller.CoreWebView2;
                view.Profile.DefaultDownloadFolderPath = Path.Combine(page.DataFolder, "downloads");
                if (!view.Profile.IsInPrivateModeEnabled) throw new IOException("WebView2 didn't enable private browsing for this mini-app.");
                SetUpView();
                await view.AddScriptToExecuteOnDocumentCreatedAsync(Mods.AppBridge);
                if (ended || !Mods.MiniAppsAllowed) { Stop("Mini-apps are paused in Privacy.", false); return; }
                loading = true;
                serving = true;
                view.Navigate(document);
            }
            catch (Exception error)
            {
                Stop("WebView2 couldn't open this mini-app. Check that the Evergreen runtime is installed. " + error.Message, false);
            }
        }

        private void SetUpView()
        {
            view.Settings.AreDevToolsEnabled = false;
            view.Settings.AreDefaultContextMenusEnabled = false;
            view.Settings.AreHostObjectsAllowed = false;
            view.Settings.IsStatusBarEnabled = false;
            view.Settings.IsZoomControlEnabled = false;
            view.Settings.AreDefaultScriptDialogsEnabled = false;
            view.Settings.AreBrowserAcceleratorKeysEnabled = false;
            view.Settings.IsPasswordAutosaveEnabled = false;
            view.Settings.IsGeneralAutofillEnabled = false;
            view.Settings.IsBuiltInErrorPageEnabled = false;
            view.Settings.IsWebMessageEnabled = true;
            view.NavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs args)
            {
                if (!loading || ended || !Mods.MiniAppsAllowed || args.IsRedirected || args.Uri != document) { args.Cancel = true; return; }
                loading = false;
            };
            view.NavigationCompleted += delegate(object sender, CoreWebView2NavigationCompletedEventArgs args)
            {
                if (ended || ready || args.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled) return;
                if (!args.IsSuccess || view.Source != document) { Stop("Its page didn't load in WebView2.", false); return; }
                ready = true;
                deadline.Stop();
                controller.IsVisible = true;
                if (page.Opened != null) page.Opened();
            };
            view.FrameNavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs args) { args.Cancel = true; };
            view.LaunchingExternalUriScheme += delegate(object sender, CoreWebView2LaunchingExternalUriSchemeEventArgs args) { args.Cancel = true; };
            view.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs args) { args.Handled = true; };
            view.PermissionRequested += delegate(object sender, CoreWebView2PermissionRequestedEventArgs args) { args.State = CoreWebView2PermissionState.Deny; };
            view.DownloadStarting += delegate(object sender, CoreWebView2DownloadStartingEventArgs args) { args.Cancel = true; args.Handled = true; };
            view.SaveAsUIShowing += delegate(object sender, CoreWebView2SaveAsUIShowingEventArgs args) { args.Cancel = true; };
            view.ProcessFailed += ProcessFailed;
            view.WebMessageReceived += MessageReceived;
            view.WebResourceRequested += ResourceRequested;
            view.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
            controller.IsVisible = false;
            Fit();
        }

        private void ResourceRequested(object sender, CoreWebView2WebResourceRequestedEventArgs args)
        {
            args.Response = environment.CreateWebResourceResponse(null, 403, "Blocked by Capri", "Cache-Control: no-store");
            if (!serving || ended || !Mods.MiniAppsAllowed || args.ResourceContext != CoreWebView2WebResourceContext.Document ||
                args.Request.Method != "GET" || args.Request.Uri != document) return;
            serving = false;
            string headers = "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff"
                + "\r\nReferrer-Policy: no-referrer\r\nX-DNS-Prefetch-Control: off"
                + "\r\nContent-Security-Policy: " + Mods.AppPolicy()
                + "\r\nPermissions-Policy: camera=(), microphone=(), geolocation=(), display-capture=(), usb=(), serial=(), hid=()";
            var bytes = new MemoryStream(Encoding.UTF8.GetBytes(page.Html), false);
            args.Response = environment.CreateWebResourceResponse(bytes, 200, "OK", headers);
        }

        private void MessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs args)
        {
            if (ended || !Mods.MiniAppsAllowed || args.Source != document || view.Source != document || page.Received == null) return;
            try { page.Received(args.WebMessageAsJson); }
            catch (InvalidOperationException) { Stop("Its page sent a message Capri couldn't read.", true); }
        }

        private void PrivacyChanged()
        {
            if (Mods.MiniAppsAllowed || IsDisposed || !IsHandleCreated) return;
            BeginInvoke(new MethodInvoker(delegate { if (!ended) Stop("Mini-apps are paused in Privacy.", false); }));
        }

        private void ProcessFailed(object sender, CoreWebView2ProcessFailedEventArgs args)
        {
            switch (args.ProcessFailedKind)
            {
                case CoreWebView2ProcessFailedKind.RenderProcessExited: Stop("Its page crashed.", true); break;
                case CoreWebView2ProcessFailedKind.RenderProcessUnresponsive: Stop("Its page stopped responding.", true); break;
                case CoreWebView2ProcessFailedKind.BrowserProcessExited: Stop("WebView2 closed.", false); break;
            }
        }

        public void Post(string json)
        {
            if (view != null && !ended && Mods.MiniAppsAllowed && view.Source == document) view.PostWebMessageAsJson(json);
        }

        public void Shut() { Stop(null, false); }
        public void Fault(string why) { Stop(why, true); }

        public void Front()
        {
            if (ended || IsDisposed) return;
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        public async void Crash()
        {
            if (!smoke || ended || view == null) return;
            try { await view.CallDevToolsProtocolMethodAsync("Page.crash", "{}"); }
            catch (Exception) { if (!ended) Stop("Its page crashed.", true); }
        }

        public async void Preview(string path, Action<bool> finished)
        {
            bool pictured = false;
            try
            {
                if (smoke && !ended && ready && view != null)
                {
                    using (FileStream file = File.Create(path))
                        await view.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
                    pictured = true;
                }
            }
            catch (InvalidOperationException) { }
            catch (IOException) { }
            finished(pictured);
        }

        private void Stop(string why, bool strike)
        {
            if (ended) return;
            ended = true;
            ready = false;
            deadline.Stop();
            if (why != null)
            {
                Action<string> tell = strike ? page.Broke : page.Failed;
                if (tell != null) tell(why);
            }
            if (IsHandleCreated && !IsDisposed) BeginInvoke(new MethodInvoker(Close));
        }

        private void Fit()
        {
            if (controller != null) controller.Bounds = host.ClientRectangle;
        }

        protected override void OnResize(EventArgs args)
        {
            base.OnResize(args);
            if (host != null) Fit();
        }

        protected override void OnMove(EventArgs args)
        {
            base.OnMove(args);
            if (controller != null) controller.NotifyParentWindowPositionChanged();
        }

        protected override void OnFormClosed(FormClosedEventArgs args)
        {
            ended = true;
            NetGate.Changed -= PrivacyChanged;
            deadline.Dispose();
            if (controller != null)
            {
                try { controller.Close(); }
                catch (InvalidOperationException) { }
                catch (COMException) { }
            }
            controller = null;
            view = null;
            environment = null;
            base.OnFormClosed(args);
            if (page.Closed != null) page.Closed();
        }
    }
}
#endif
