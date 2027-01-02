using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;

namespace CapriDesktop
{
    internal enum RemoteStoreResult { Missing, Read, Unreadable, Saved, WriteFailed }

    internal sealed class RemoteStore
    {
        private readonly object gate = new object();
        private readonly RemoteStoreFile file;
        internal string Problem { get; private set; }
        internal bool Damaged { get; private set; }

        internal RemoteStore(string folder) : this(new RemoteDisk(folder)) { }

        internal RemoteStore(RemoteStoreFile file) { this.file = file; }

        internal RemoteStoreResult Load(out RemoteState state, out string relay)
        {
            lock (gate)
            {
                state = null;
                relay = null;
                Problem = null;
                Damaged = false;
                try
                {
                    using Stream input = file.Read();
                    if (input == null) return RemoteStoreResult.Missing;
                    using StreamReader reader = new StreamReader(input, new UTF8Encoding(false, true), false);
                    using JsonDocument saved = JsonDocument.Parse(reader.ReadToEnd());
                    JsonElement record = saved.RootElement;
                    if (record.GetProperty("v").GetInt32() != 1) throw new FormatException("Unknown Remote file version.");
                    string host = record.GetProperty("host").GetString();
                    if (host == null || RemoteLink.RelayBase(host) != host) throw new FormatException("Invalid saved relay.");
                    RemoteState read = ReadState(record.GetProperty("state").GetRawText());
                    state = read;
                    relay = host;
                    return RemoteStoreResult.Read;
                }
                catch (Exception error)
                {
                    state = null;
                    relay = null;
                    Damaged = !(error is IOException || error is UnauthorizedAccessException);
                    Problem = !Damaged
                        ? "Cannot read the Remote file right now. Check access to the file and try again."
                        : "The Remote file is damaged.";
                    return RemoteStoreResult.Unreadable;
                }
            }
        }

        internal RemoteStoreResult Save(string host, RemoteState state)
        {
            lock (gate)
            {
                Problem = null;
                try
                {
                    string relay = RemoteLink.RelayBase(host);
                    if (relay == null || state == null) throw new FormatException("Invalid Remote state or relay.");
                    string json = state.ToJson();
                    ReadState(json);
                    StringBuilder record = new StringBuilder("{\"v\":1,\"host\":");
                    RemoteJson.Quote(record, relay);
                    record.Append(",\"state\":").Append(json).Append('}');
                    file.Save(record.ToString());
                    return RemoteStoreResult.Saved;
                }
                catch (Exception error)
                {
                    Problem = error is FormatException ? "The Remote state or relay is invalid."
                        : "Cannot save the Remote file right now. Check access to the folder and try again.";
                    return RemoteStoreResult.WriteFailed;
                }
            }
        }

        private static RemoteState ReadState(string json)
        {
            RemoteJson.Map map = RemoteJson.ParseMap(json);
            RemoteState state = RemoteState.FromJson(json);
            double version;
            if (state == null || !map.Number("v", out version) || version != 1 || !(map.Is("used", true) || map.Is("used", false))
                || map.Items("devices") == null || map.Items("devices").Count != state.Devices.Count)
                throw new FormatException("Damaged Remote state.");
            foreach (object item in map.Items("devices"))
            {
                RemoteJson.Map device = item as RemoteJson.Map;
                DateTime added;
                if (device == null || device.Text("name") == null || !DateTime.TryParse(device.Text("added"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out added)
                    || device.ContainsKey("from") && device.Text("from") == null
                    || device.ContainsKey("parent") && RemoteCrypto.FromB64u(device.Text("parent"), 16) == null)
                    throw new FormatException("Damaged saved phone.");
            }
            return state;
        }
    }

    internal abstract class RemoteStoreFile
    {
        internal abstract Stream Read();
        protected abstract Stream Begin();
        protected abstract void Commit();
        protected abstract void Cancel();

        internal void Save(string text)
        {
            try
            {
                using (Stream output = Begin())
                {
                    using (StreamWriter writer = new StreamWriter(output, new UTF8Encoding(false, true), 1024, true))
                    {
                        writer.Write(text);
                        writer.Flush();
                    }
                    if (output is FileStream disk) disk.Flush(true);
                    else output.Flush();
                }
                Commit();
            }
            finally { Cancel(); }
        }
    }

    internal sealed class RemoteDisk : RemoteStoreFile
    {
        internal const string Name = "remote-state";
        private readonly string folder;
        private string temp;
        private const UnixFileMode Private = UnixFileMode.UserRead | UnixFileMode.UserWrite;

        internal RemoteDisk(string folder) { this.folder = Path.GetFullPath(folder); }

        internal override Stream Read()
        {
            FileStream input;
            try { input = new FileStream(Path.Combine(folder, Name), FileMode.Open, FileAccess.Read, FileShare.Read); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            if (!OperatingSystem.IsWindows())
                try { File.SetUnixFileMode(input.SafeFileHandle, Private); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is PlatformNotSupportedException)
                {
                    Brain.Log("remote state", -1, "couldn't tighten file mode: " + error.GetType().Name);
                }
            return input;
        }

        protected override Stream Begin()
        {
            Directory.CreateDirectory(folder);
            try
            {
                foreach (string stale in Directory.GetFiles(folder, ".remote-state-*"))
                    try { File.Delete(stale); }
                    catch (Exception) { }
            }
            catch (Exception) { }
            string name = Path.Combine(folder, ".remote-state-" + Guid.NewGuid().ToString("N"));
            FileStreamOptions options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = Private;
            FileStream output = new FileStream(name, options);
            temp = name;
            if (!OperatingSystem.IsWindows())
                try { File.SetUnixFileMode(output.SafeFileHandle, Private); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is PlatformNotSupportedException)
                {
                    Brain.Log("remote state", -1, "couldn't tighten file mode: " + error.GetType().Name);
                }
            return output;
        }

        protected override void Commit()
        {
            File.Move(temp, Path.Combine(folder, Name), true);
            temp = null;
        }

        protected override void Cancel()
        {
            try { if (temp != null) File.Delete(temp); }
            catch (Exception) { }
            finally { temp = null; }
        }
    }

    internal static class NativeAccount
    {
        internal static string Initialize(string folder)
        {
            string directory = Path.Combine(folder, "accounts-native");
            if (new DirectoryInfo(directory).LinkTarget != null) throw new IOException("The native account directory cannot be a link.");
            Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            if ((File.GetUnixFileMode(directory) & (UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.OtherRead | UnixFileMode.OtherWrite)) != 0)
                throw new IOException("The native account directory must be private.");
            string marker = Path.Combine(directory, "native-owner-v1");
            if (new FileInfo(marker).LinkTarget != null) throw new IOException("The native owner marker cannot be a link.");
            if (!File.Exists(marker))
            {
                using FileStream output = new FileStream(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                output.Write(System.Text.Encoding.UTF8.GetBytes("Native Capri credential owner v1\n"));
                File.SetUnixFileMode(marker, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            else if (File.ReadAllText(marker) != "Native Capri credential owner v1\n") throw new IOException("Unknown native credential owner.");
            return directory;
        }

        internal static void CheckPlan()
        {
            NetGate.Demand(new Uri("https://auth.openai.com"), "brain");
            NetGate.Demand(new Uri("https://api.openai.com"), "brain");
        }

        internal static string[] Run(string python, string directory, bool connect, string model, Action<string> status, Action<Process> started, Func<bool> current)
        {
            CheckPlan();
            using Process worker = Bridge.Start(python, "account_bridge.py", "account", directory);
            started?.Invoke(worker);
            using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(connect ? 650 : 60));
            using CancellationTokenRegistration abort = timeout.Token.Register(() => Bridge.Kill(worker));
            try
            {
                worker.StandardInput.WriteLine(JsonSerializer.Serialize(new { directory, operation = connect ? "connect" : "refresh", model }));
                worker.StandardInput.Flush();
                string[] models = null;
                while (true)
                {
                    string line = Bridge.ReadLine(worker.StandardOutput, 32000);
                    if (line == null) break;
                    if (!current()) throw new OperationCanceledException();
                    using JsonDocument item = JsonDocument.Parse(line);
                    JsonElement value = item.RootElement;
                    switch (value.GetProperty("event").GetString())
                    {
                        case "browser":
                            if (!connect) throw new InvalidOperationException("A refresh cannot start sign-in.");
                            string url = value.GetProperty("url").GetString();
                            ValidateAuthorizeUri(url);
                            status?.Invoke("Opening official ChatGPT sign-in in your browser…");
                            OpenBrowser(url, current);
                            worker.StandardInput.WriteLine("{\"opened\":true}"); worker.StandardInput.Flush();
                            break;
                        case "status": status?.Invoke(value.GetProperty("message").GetString()); break;
                        case "done": models = value.GetProperty("models").EnumerateArray().Select(row => row.GetString()).ToArray(); break;
                        case "error": throw new BrainException(value.GetProperty("message").GetString());
                        default: throw new InvalidOperationException("Unexpected account event.");
                    }
                }
                worker.WaitForExit();
                if (!current() || timeout.IsCancellationRequested) throw new OperationCanceledException();
                if (worker.ExitCode != 0 || models == null || models.Length == 0)
                {
                    if (worker.ExitCode != 0) Bridge.LogError("account", worker);
                    throw new BrainException("ChatGPT did not finish connecting.");
                }
                return models;
            }
            finally { Bridge.Kill(worker); }
        }

        internal const int PortalTimeoutMs = 45000;

        internal static void ValidateAuthorizeUri(string url)
        {
            if (string.IsNullOrEmpty(url) || url.Length > 16000 || !Uri.TryCreate(url, UriKind.Absolute, out Uri uri) || uri.Scheme != "https" || uri.Host != "auth.openai.com" || uri.Port != 443 || uri.AbsolutePath != "/api/accounts/authorize" || uri.UserInfo.Length != 0)
                throw new InvalidOperationException("Invalid sign-in destination.");
            NetGate.Demand(uri, "brain");
        }

        internal static void OpenPortalUri(string url, Func<bool> current, string busAddress = null, int timeoutMs = PortalTimeoutMs)
        {
            ValidateAuthorizeUri(url);
            if (current != null && !current()) throw new OperationCanceledException();
            string address = busAddress ?? DBusAddress.Session;
            if (string.IsNullOrEmpty(address)) throw new BrainException("The system browser did not accept the sign-in request.");
            try
            {
                OpenPortalUriAsync(url, current ?? (() => true), address, timeoutMs).GetAwaiter().GetResult();
            }
            catch (OperationCanceledException) { throw; }
            catch (BrainException) { throw; }
            catch (Exception) { throw new BrainException("The system browser did not accept the sign-in request."); }
        }

        private static async Task OpenPortalUriAsync(string url, Func<bool> current, string address, int timeoutMs)
        {
            using CancellationTokenSource stop = new CancellationTokenSource(timeoutMs);
            using CancellationTokenSource watchDone = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            int canceledByCaller = 0;
            Task watcher = Task.Run(async () =>
            {
                while (!watchDone.IsCancellationRequested)
                {
                    if (!current())
                    {
                        Interlocked.Exchange(ref canceledByCaller, 1);
                        stop.Cancel();
                        return;
                    }
                    try { await Task.Delay(50, watchDone.Token).ConfigureAwait(false); }
                    catch (OperationCanceledException) { return; }
                }
            });
            using DBusConnection connection = new DBusConnection(address);
            IDisposable subscription = null;
            try
            {
                await Task.Run(() => connection.ConnectAsync().AsTask()).WaitAsync(stop.Token).ConfigureAwait(false);
                string uniqueName = connection.UniqueName;
                if (string.IsNullOrEmpty(uniqueName)) throw new BrainException("The system browser did not accept the sign-in request.");
                string sender = uniqueName.TrimStart(':').Replace('.', '_');
                string token = "capri_" + Guid.NewGuid().ToString("N");
                string handlePath = "/org/freedesktop/portal/desktop/request/" + sender + "/" + token;
                object signalGate = new object();
                string expectedPath = null;
                Dictionary<string, uint> buffered = new Dictionary<string, uint>(StringComparer.Ordinal);
                TaskCompletionSource<uint> response = new TaskCompletionSource<uint>(TaskCreationOptions.RunContinuationsAsynchronously);
                MatchRule rule = new MatchRule
                {
                    Type = MessageType.Signal,
                    Interface = "org.freedesktop.portal.Request",
                    Member = "Response"
                };
                subscription = await connection.AddMatchAsync(
                    rule,
                    (Message message, object _) =>
                    {
                        string path = message.PathAsString;
                        uint code = 2;
                        if (message.SignatureAsString != null && message.SignatureAsString.StartsWith("u", StringComparison.Ordinal))
                            code = message.GetBodyReader().ReadUInt32();
                        return (path, code);
                    },
                    (Exception error, (string Path, uint Code) item, object _, object __) =>
                    {
                        if (error != null) { response.TrySetException(error); return; }
                        if (item.Path == null) return;
                        lock (signalGate)
                        {
                            if (expectedPath != null)
                            {
                                if (item.Path == expectedPath) response.TrySetResult(item.Code);
                            }
                            else if (item.Path == handlePath || buffered.Count < 64)
                            {
                                buffered.TryAdd(item.Path, item.Code);
                            }
                        }
                    },
                    ObserverFlags.EmitOnConnectionDispose,
                    null,
                    null,
                    false).AsTask().WaitAsync(stop.Token).ConfigureAwait(false);

                MessageBuffer request;
                using (MessageWriter writer = connection.GetMessageWriter())
                {
                    writer.WriteMethodCallHeader(
                        destination: "org.freedesktop.portal.Desktop",
                        path: "/org/freedesktop/portal/desktop",
                        @interface: "org.freedesktop.portal.OpenURI",
                        member: "OpenURI",
                        signature: "ssa{sv}");
                    writer.WriteString("");
                    writer.WriteString(url);
                    writer.WriteDictionary(new Dictionary<string, VariantValue>
                    {
                        { "handle_token", VariantValue.String(token) },
                        { "ask", VariantValue.Bool(false) }
                    });
                    request = writer.CreateMessage();
                }

                string actualPath = await connection.CallMethodAsync(request, (reply, _) => reply.GetBodyReader().ReadObjectPathAsString()).WaitAsync(stop.Token).ConfigureAwait(false);
                if (string.IsNullOrEmpty(actualPath)) throw new BrainException("The system browser did not accept the sign-in request.");
                lock (signalGate)
                {
                    expectedPath = actualPath;
                    if (buffered.TryGetValue(actualPath, out uint earlyCode)) response.TrySetResult(earlyCode);
                    buffered.Clear();
                }

                uint resultCode = await response.Task.WaitAsync(stop.Token).ConfigureAwait(false);
                if (resultCode != 0) throw new BrainException("The system browser did not accept the sign-in request.");
            }
            catch (OperationCanceledException)
            {
                if (Volatile.Read(ref canceledByCaller) != 0 || !current()) throw new OperationCanceledException();
                throw new BrainException("The system browser did not accept the sign-in request.");
            }
            finally
            {
                subscription?.Dispose();
                watchDone.Cancel();
                try { await watcher.ConfigureAwait(false); }
                catch (Exception) { }
            }
        }

        private static void OpenBrowser(string url, Func<bool> current)
        {
            if (!OperatingSystem.IsMacOS())
            {
                OpenPortalUri(url, current);
                return;
            }
            using Process browser = Process.Start(MacNative.Browser());
            using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            using CancellationTokenRegistration abort = timeout.Token.Register(() => Bridge.Kill(browser));
            var output = browser.StandardOutput.ReadToEndAsync();
            var error = browser.StandardError.ReadToEndAsync();
            browser.StandardInput.Write("open location " + MacNative.AppleString(url)); browser.StandardInput.Close();
            while (!browser.WaitForExit(100))
                if (!current()) { Bridge.Kill(browser); throw new OperationCanceledException(); }
            if (!current()) throw new OperationCanceledException();
            if (browser.ExitCode != 0) throw new BrainException("The system browser did not accept the sign-in request.");
        }

        internal static void Checks(List<string> checks)
        {
            if (PortalTimeoutMs != 45000) throw new Exception("NativeAccount portal timeout changed from 45 seconds.");
            string secret = "capri_secret_state_9f8e7d6c";
            string validUrl = "https://auth.openai.com/api/accounts/authorize?state=" + secret + "&code_challenge=abc";
            string logFile = Path.Combine(Path.GetTempPath(), "capri-native-account-" + Guid.NewGuid().ToString("N") + ".log");
            bool offlineWas = NetGate.Offline, brainWas = NetGate.On("brain");
            string logWas = Brain.LogPath;
            try
            {
                Brain.LogPath = logFile;
                NetGate.Offline = false;
                NetGate.Set("brain", true);
                foreach (string badUrl in new[] {
                    null,
                    "",
                    "https://auth.openai.com/api/accounts/authorize?" + new string('a', 16000),
                    "http://auth.openai.com/api/accounts/authorize?state=" + secret,
                    "https://evil.example/api/accounts/authorize?state=" + secret,
                    "https://auth.openai.com:444/api/accounts/authorize?state=" + secret,
                    "https://auth.openai.com/other?state=" + secret,
                    "https://user:pass@auth.openai.com/api/accounts/authorize?state=" + secret })
                {
                    InvalidOperationException rejected = null;
                    try { OpenPortalUri(badUrl, () => true, "unix:path=/nonexistent", 500); }
                    catch (InvalidOperationException error) { rejected = error; }
                    if (rejected == null) throw new Exception("NativeAccount accepted an invalid authorize URL.");
                    if (rejected.Message.Contains(secret) || rejected.Message.Contains("auth.openai.com") || rejected.Message.Contains("evil.example"))
                        throw new Exception("NativeAccount leaked URL details in an invalid-URL error.");
                }

                NetGate.Set("brain", false);
                bool privacyBlocked = false;
                try { OpenPortalUri(validUrl, () => true, "unix:path=/nonexistent", 500); }
                catch (Exception error) when (NetGate.Problem(error) != null)
                {
                    privacyBlocked = true;
                    if (error.Message.Contains(secret) || error.Message.Contains("auth.openai.com"))
                        throw new Exception("NativeAccount leaked URL details in a Privacy block error.");
                }
                if (!privacyBlocked) throw new Exception("NativeAccount bypassed Privacy brain gate.");

                NetGate.Set("brain", true);
                NetGate.Offline = true;
                bool offlineBlocked = false;
                try { OpenPortalUri(validUrl, () => true, "unix:path=/nonexistent", 500); }
                catch (Exception error) when (NetGate.Problem(error) != null)
                {
                    offlineBlocked = true;
                    if (error.Message.Contains(secret) || error.Message.Contains("auth.openai.com"))
                        throw new Exception("NativeAccount leaked URL details in an Offline block error.");
                }
                if (!offlineBlocked) throw new Exception("NativeAccount bypassed Offline gate.");
                NetGate.Offline = false;

                string daemon = null;
                foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':'))
                    if (folder.Length > 0 && File.Exists(Path.Combine(folder, "dbus-daemon"))) { daemon = Path.Combine(folder, "dbus-daemon"); break; }
                if (daemon == null)
                {
                    checks.Add("PASS NativeAccount OpenURI destination validation and NetGate enforcement fail closed without logging URLs");
                    checks.Add("INFO no dbus-daemon here, so Linux D-Bus OpenURI portal checks were skipped");
                    return;
                }

                Process bus = null;
                DBusConnection portal = null;
                string busConfig = Path.Combine(Path.GetTempPath(), "capri-dbus-test-" + Guid.NewGuid().ToString("N") + ".conf");
                try
                {
                    File.WriteAllText(busConfig,
                        "<!DOCTYPE busconfig PUBLIC \"-//freedesktop//DTD D-BUS Bus Configuration 1.0//EN\" \"http://www.freedesktop.org/standards/dbus/1.0/busconfig.dtd\">\n" +
                        "<busconfig><type>session</type><keep_umask/><listen>unix:tmpdir=" + Path.GetTempPath().TrimEnd('/') + "</listen><auth>EXTERNAL</auth>" +
                        "<policy context=\"default\"><allow send_destination=\"*\" eavesdrop=\"true\"/><allow eavesdrop=\"true\"/><allow own=\"*\"/></policy></busconfig>\n");
                    ProcessStartInfo start = new ProcessStartInfo(daemon) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                    foreach (string arg in new[] { "--config-file=" + busConfig, "--nofork", "--print-address=1" }) start.ArgumentList.Add(arg);
                    bus = Process.Start(start);
                    Task<string> reading = bus.StandardOutput.ReadLineAsync();
                    if (!reading.Wait(TimeSpan.FromSeconds(5)) || string.IsNullOrEmpty(reading.Result)) throw new Exception("A private D-Bus for the OpenURI check didn't start.");
                    string address = reading.Result.Trim();

                    portal = new DBusConnection(address);
                    DBusConnection connecting = portal;
                    Task.Run(() => connecting.ConnectAsync().AsTask()).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();

                    PretendPortal fake = new PretendPortal(portal, validUrl);
                    portal.AddMethodHandler(fake);

                    bool missingPortal = false;
                    try { OpenPortalUri(validUrl, () => true, address, 500); }
                    catch (BrainException error)
                    {
                        missingPortal = true;
                        if (error.Message.Contains(secret) || error.Message.Contains("auth.openai.com"))
                            throw new Exception("Missing portal error leaked the URL.");
                    }
                    if (!missingPortal) throw new Exception("NativeAccount succeeded when no portal owned org.freedesktop.portal.Desktop.");

                    OwnPortal(portal, "org.freedesktop.portal.Desktop");

                    fake.Reset("before-reply-ok");
                    OpenPortalUri(validUrl, () => true, address, 5000);
                    if (fake.Calls != 1 || fake.Failure != null) throw new Exception("Pre-reply OpenURI check failed: " + fake.Failure);

                    fake.Reset("actual-path-ok");
                    OpenPortalUri(validUrl, () => true, address, 5000);
                    if (fake.Calls != 1 || fake.Failure != null) throw new Exception("Actual-path OpenURI check failed: " + fake.Failure);

                    fake.Reset("actual-path-before-reply-ok");
                    OpenPortalUri(validUrl, () => true, address, 5000);
                    if (fake.Calls != 1 || fake.Failure != null) throw new Exception("Early actual-path OpenURI check failed: " + fake.Failure);

                    foreach (string mode in new[] { "code-1", "code-2", "actual-path-cancel", "error-with-url" })
                    {
                        fake.Reset(mode);
                        bool rejected = false;
                        try { OpenPortalUri(validUrl, () => true, address, 5000); }
                        catch (BrainException error)
                        {
                            rejected = true;
                            if (error.Message.Contains(secret) || error.Message.Contains("auth.openai.com"))
                                throw new Exception("Portal rejection (" + mode + ") leaked the URL.");
                        }
                        if (!rejected || fake.Failure != null) throw new Exception("Portal rejection (" + mode + ") did not fail with BrainException: " + fake.Failure);
                    }

                    fake.Reset("hang");
                    Stopwatch timeoutClock = Stopwatch.StartNew();
                    bool timedOut = false;
                    try { OpenPortalUri(validUrl, () => true, address, 250); }
                    catch (BrainException error)
                    {
                        timedOut = true;
                        if (error.Message.Contains(secret) || error.Message.Contains("auth.openai.com"))
                            throw new Exception("Portal timeout leaked the URL.");
                    }
                    timeoutClock.Stop();
                    if (!timedOut || timeoutClock.ElapsedMilliseconds > 3000 || fake.Failure != null)
                        throw new Exception("Portal timeout took " + timeoutClock.ElapsedMilliseconds + " ms or did not throw BrainException: " + fake.Failure);

                    fake.Reset("hang");
                    bool active = true;
                    Task cancelTask = Task.Run(() =>
                    {
                        if (fake.Opened.Wait(3000)) Volatile.Write(ref active, false);
                    });
                    Stopwatch cancelClock = Stopwatch.StartNew();
                    bool canceled = false;
                    try { OpenPortalUri(validUrl, () => Volatile.Read(ref active), address, 5000); }
                    catch (OperationCanceledException error)
                    {
                        canceled = true;
                        if (error.Message.Contains(secret) || error.Message.Contains("auth.openai.com"))
                            throw new Exception("Portal cancellation leaked the URL.");
                    }
                    cancelClock.Stop();
                    cancelTask.GetAwaiter().GetResult();
                    if (!canceled || cancelClock.ElapsedMilliseconds > 3000 || fake.Failure != null)
                        throw new Exception("Portal cancellation took " + cancelClock.ElapsedMilliseconds + " ms or did not throw OperationCanceledException: " + fake.Failure);

                    bool emptyBusRejected = false;
                    try { OpenPortalUri(validUrl, () => true, "", 500); }
                    catch (BrainException error)
                    {
                        emptyBusRejected = true;
                        if (error.Message.Contains(secret) || error.Message.Contains("auth.openai.com"))
                            throw new Exception("Empty bus error leaked the URL.");
                    }
                    if (!emptyBusRejected) throw new Exception("NativeAccount accepted an empty D-Bus session address.");

                    if (File.Exists(logFile))
                    {
                        string logged = File.ReadAllText(logFile);
                        if (logged.Contains(secret) || logged.Contains("auth.openai.com"))
                            throw new Exception("NativeAccount wrote the authorize URL to the log file.");
                    }
                }
                finally
                {
                    portal?.Dispose();
                    try { if (bus != null && !bus.HasExited) bus.Kill(); }
                    catch (Exception) { }
                    bus?.Dispose();
                    try { if (File.Exists(busConfig)) File.Delete(busConfig); }
                    catch (Exception) { }
                }

                checks.Add("PASS NativeAccount OpenURI D-Bus portal validates authorize URLs and NetGate, subscribes before OpenURI, handles actualPath != handlePath, rejects non-zero/timeout/missing portal and cancels cleanly without logging URLs");
            }
            finally
            {
                NetGate.Offline = offlineWas;
                NetGate.Set("brain", brainWas);
                Brain.LogPath = logWas;
                try { if (File.Exists(logFile)) File.Delete(logFile); }
                catch (Exception) { }
            }
        }

        private static void OwnPortal(DBusConnection talk, string name)
        {
            MessageBuffer message;
            using (MessageWriter writer = talk.GetMessageWriter())
            {
                writer.WriteMethodCallHeader(destination: "org.freedesktop.DBus", path: "/org/freedesktop/DBus", @interface: "org.freedesktop.DBus", member: "RequestName", signature: "su");
                writer.WriteString(name);
                writer.WriteUInt32(4);
                message = writer.CreateMessage();
            }
            uint got = Task.Run(() => talk.CallMethodAsync(message, (reply, _) => reply.GetBodyReader().ReadUInt32())).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
            if (got != 1) throw new Exception("The pretend portal could not take " + name + ": " + got + ".");
        }

        private sealed class PretendPortal : IPathMethodHandler
        {
            private readonly DBusConnection connection;
            private readonly string expectedUrl;
            private readonly object gate = new object();
            private string mode;
            internal int Calls;
            internal string Failure;
            internal readonly ManualResetEventSlim Opened = new ManualResetEventSlim(false);

            public string Path { get { return "/org/freedesktop/portal/desktop"; } }
            public bool HandlesChildPaths { get { return false; } }

            internal PretendPortal(DBusConnection connection, string expectedUrl)
            {
                this.connection = connection;
                this.expectedUrl = expectedUrl;
            }

            internal void Reset(string nextMode)
            {
                lock (gate)
                {
                    mode = nextMode;
                    Calls = 0;
                    Failure = null;
                    Opened.Reset();
                }
            }

            public ValueTask HandleMethodAsync(MethodContext context)
            {
                Message request = context.Request;
                if (request.InterfaceAsString != "org.freedesktop.portal.OpenURI" || request.MemberAsString != "OpenURI" || request.SignatureAsString != "ssa{sv}")
                {
                    if (!context.NoReplyExpected) context.ReplyError("org.freedesktop.DBus.Error.UnknownMethod", "Unknown method");
                    return ValueTask.CompletedTask;
                }
                try
                {
                    Tmds.DBus.Protocol.Reader reader = request.GetBodyReader();
                    string parent = reader.ReadString();
                    string uri = reader.ReadString();
                    Dictionary<string, VariantValue> options = reader.ReadDictionaryOfStringToVariantValue();
                    string currentMode;
                    int call;
                    lock (gate)
                    {
                        Calls++;
                        call = Calls;
                        currentMode = mode;
                        if (parent != "") Failure = "Expected empty parent_window.";
                        else if (uri != expectedUrl) Failure = "OpenURI received an unexpected URL.";
                        else if (!options.TryGetValue("handle_token", out VariantValue tokenValue) || tokenValue.Type != VariantValueType.String || !tokenValue.GetString().StartsWith("capri_", StringComparison.Ordinal))
                            Failure = "OpenURI missed handle_token.";
                        else if (!options.TryGetValue("ask", out VariantValue askValue) || askValue.Type != VariantValueType.Bool || askValue.GetBool())
                            Failure = "OpenURI missed ask=false.";
                    }
                    string token = options["handle_token"].GetString();
                    string sender = (request.SenderAsString ?? "").TrimStart(':').Replace('.', '_');
                    string handlePath = "/org/freedesktop/portal/desktop/request/" + sender + "/" + token;
                    if (currentMode == "error-with-url")
                    {
                        if (!context.NoReplyExpected) context.ReplyError("org.freedesktop.DBus.Error.Failed", "failed for " + uri);
                        return ValueTask.CompletedTask;
                    }
                    string actualPath = currentMode.StartsWith("actual-path", StringComparison.Ordinal)
                        ? "/org/freedesktop/portal/desktop/request/other_portal/resp_" + call
                        : handlePath;
                    if (currentMode == "before-reply-ok" || currentMode == "actual-path-before-reply-ok")
                        EmitResponse(request.SenderAsString, actualPath, 0);
                    if (!context.NoReplyExpected)
                    {
                        using MessageWriter reply = context.CreateReplyWriter("o");
                        reply.WriteObjectPath(actualPath);
                        context.Reply(reply.CreateMessage());
                    }
                    if (currentMode == "actual-path-ok")
                    {
                        EmitResponse(request.SenderAsString, "/org/freedesktop/portal/desktop/request/other_portal/unrelated", 2);
                        EmitResponse(request.SenderAsString, actualPath, 0);
                    }
                    else if (currentMode == "actual-path-cancel") EmitResponse(request.SenderAsString, actualPath, 1);
                    else if (currentMode == "code-1") EmitResponse(request.SenderAsString, handlePath, 1);
                    else if (currentMode == "code-2") EmitResponse(request.SenderAsString, handlePath, 2);
                    else if (currentMode == "hang") Opened.Set();
                }
                catch (Exception error)
                {
                    lock (gate) Failure = error.GetType().Name + ": " + error.Message;
                    if (!context.NoReplyExpected) context.ReplyError("org.freedesktop.DBus.Error.Failed", "failed");
                }
                return ValueTask.CompletedTask;
            }

            private void EmitResponse(string destination, string signalPath, uint code)
            {
                using MessageWriter writer = connection.GetMessageWriter();
                writer.WriteSignalHeader(destination: destination, path: signalPath, @interface: "org.freedesktop.portal.Request", member: "Response", signature: "ua{sv}");
                writer.WriteUInt32(code);
                writer.WriteDictionary(new Dictionary<string, VariantValue>());
                connection.TrySendMessage(writer.CreateMessage());
            }
        }
    }
}
