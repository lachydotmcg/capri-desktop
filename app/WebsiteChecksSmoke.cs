using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal static class WebsiteChecksSmoke
    {
        internal static void Run(List<string> checks, string folder)
        {
            Directory.CreateDirectory(folder);
            Transport(checks);
            Tls(checks);
            Schedule(checks, Path.Combine(folder, Guid.NewGuid().ToString("N") + ".dat"));
            DuringFetch(checks, Path.Combine(folder, Guid.NewGuid().ToString("N") + ".dat"));
            WebsiteAlertsChecks.Run(checks, folder, delegate(WebsiteChecks service, string id, string name) { Capture(service, id, Path.Combine(folder, name)); });
        }

        private static void Tls(List<string> checks)
        {
            using (RSA key = new RSACng(2048))
            {
                CertificateRequest request = new CertificateRequest("CN=fixture.example.org", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
                using (X509Certificate2 made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1)))
                using (X509Certificate2 certificate = new X509Certificate2(made.Export(X509ContentType.Pfx), "", X509KeyStorageFlags.UserKeySet))
                {
                    using (TcpClient denied = Client(certificate, false))
                    {
                        bool blocked = false;
                        try { using (WebsiteTls secure = new WebsiteTls(denied.GetStream(), "fixture.example.org")) { } }
                        catch (AuthenticationException) { blocked = true; }
                        Need(blocked, "an untrusted certificate reached the HTTP exchange");
                    }
                    using (TcpClient allowed = Client(certificate, true))
                    {
                        bool verified = false;
                        using (WebsiteTls secure = new WebsiteTls(allowed.GetStream(), "fixture.example.org", delegate(IntPtr peer, string host)
                        {
                            using (X509Certificate2 seen = new X509Certificate2(peer)) verified = host == "fixture.example.org" && seen.Thumbprint == certificate.Thumbprint;
                            Need(verified, "test transport did not present the expected TLS peer");
                        }))
                        {
                            byte[] requestBytes = Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: fixture.example.org\r\n\r\n");
                            secure.Write(requestBytes, 0, requestBytes.Length);
                            WebsiteResponse response = WebsiteFetch.Response(secure);
                            Need(verified && response.Text == new string('a', 25000), "Schannel did not send and receive complete encrypted HTTP records");
                        }
                    }
                }
            }
            checks.Add("PASS website checks verify the TLS peer before HTTP, reject a fixture certificate outside Windows trust and exchange complete encrypted records with a pinned local fixture");
            Trust(checks);
        }

        private static void Trust(List<string> checks)
        {
            using (RSA rootKey = new RSACng(2048))
            using (RSA leafKey = new RSACng(2048))
            {
                DateTimeOffset now = DateTimeOffset.UtcNow;
                CertificateRequest rootRequest = new CertificateRequest("CN=Capri ephemeral fixture CA", rootKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                rootRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
                rootRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
                using (X509Certificate2 root = rootRequest.CreateSelfSigned(now.AddDays(-10), now.AddDays(10)))
                {
                    IntPtr memory = CertOpenStore(new IntPtr(2), 0, IntPtr.Zero, 0, IntPtr.Zero), engine = IntPtr.Zero;
                    Need(memory != IntPtr.Zero, "could not create the test-only memory certificate store");
                    try
                    {
                        Need(CertAddCertificateContextToStore(memory, root.Handle, 4, IntPtr.Zero), "could not supply the fixture root to its own memory store");
                        EngineConfig config = new EngineConfig { Size = Marshal.SizeOf(typeof(EngineConfig)), ExclusiveRoot = memory };
                        Need(CertCreateCertificateChainEngine(ref config, out engine), "could not create an isolated chain engine");
                        using (X509Certificate2 server = Issued(root, leafKey, now.AddDays(-1), now.AddDays(1), true, 1))
                        using (X509Certificate2 expired = Issued(root, leafKey, now.AddDays(-3), now.AddDays(-1), true, 2))
                        using (X509Certificate2 client = Issued(root, leafKey, now.AddDays(-1), now.AddDays(1), false, 3))
                        {
                            WebsiteTls.CheckCertificate(server.Handle, "fixture.example.org", engine);
                            BadCertificate(delegate { WebsiteTls.CheckCertificate(server.Handle, "wrong.example.org", engine); });
                            BadCertificate(delegate { WebsiteTls.CheckCertificate(expired.Handle, "fixture.example.org", engine); });
                            BadCertificate(delegate { WebsiteTls.CheckCertificate(client.Handle, "fixture.example.org", engine); });
                        }
                    }
                    finally { if (engine != IntPtr.Zero) CertFreeCertificateChainEngine(engine); CertCloseStore(memory, 0); }
                }
            }
            checks.Add("PASS Windows trust accepts a signed server certificate with the right SAN and refuses wrong names, expired certificates and client-only usage");
        }

        private static X509Certificate2 Issued(X509Certificate2 root, RSA key, DateTimeOffset first, DateTimeOffset last, bool server, byte serial)
        {
            CertificateRequest request = new CertificateRequest("CN=wrong.example.org", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
            byte[] name = Encoding.ASCII.GetBytes("fixture.example.org");
            byte[] san = new byte[name.Length + 4];
            san[0] = 0x30; san[1] = (byte)(name.Length + 2); san[2] = 0x82; san[3] = (byte)name.Length;
            Buffer.BlockCopy(name, 0, san, 4, name.Length);
            request.CertificateExtensions.Add(new X509Extension("2.5.29.17", san, false));
            OidCollection usage = new OidCollection { new Oid(server ? "1.3.6.1.5.5.7.3.1" : "1.3.6.1.5.5.7.3.2") };
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(usage, true));
            return request.Create(root, first, last, new[] { serial });
        }

        private static void BadCertificate(Action check)
        {
            bool blocked = false;
            try { check(); } catch (AuthenticationException) { blocked = true; }
            Need(blocked, "an invalid certificate was accepted by the Windows trust policy");
        }

        [StructLayout(LayoutKind.Sequential)] private struct EngineConfig
        {
            internal int Size;
            internal IntPtr Root, Trust, Other;
            internal int Additional;
            internal IntPtr Stores;
            internal int Flags, Timeout, MaxCached, Modulus;
            internal IntPtr ExclusiveRoot, ExclusiveTrustedPeople;
            internal int ExclusiveFlags;
        }

        [DllImport("crypt32.dll")] private static extern IntPtr CertOpenStore(IntPtr provider, int encoding, IntPtr providerHandle, int flags, IntPtr argument);
        [DllImport("crypt32.dll")] private static extern bool CertAddCertificateContextToStore(IntPtr store, IntPtr cert, int disposition, IntPtr added);
        [DllImport("crypt32.dll")] private static extern bool CertCreateCertificateChainEngine(ref EngineConfig options, out IntPtr engine);
        [DllImport("crypt32.dll")] private static extern void CertFreeCertificateChainEngine(IntPtr engine);
        [DllImport("crypt32.dll")] private static extern bool CertCloseStore(IntPtr store, int flags);

        private static TcpClient Client(X509Certificate2 cert, bool expectsRequest)
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            TcpClient socket = new TcpClient { ReceiveTimeout = 4500, SendTimeout = 4500 };
            try
            {
                NetGate.Demand(new Uri("https://127.0.0.1"));
                socket.Connect(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
                TcpClient connected = listener.AcceptTcpClient();
                connected.ReceiveTimeout = connected.SendTimeout = 4500;
                Task.Run(delegate
                {
                    using (connected)
                    using (SslStream server = new SslStream(connected.GetStream()))
                    {
                        try
                        {
                            server.AuthenticateAsServer(cert, false, SslProtocols.Tls12, false);
                            if (!expectsRequest || server.ReadByte() != 'G') return;
                            byte[] answer = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: 25000\r\n\r\n" + new string('a', 25000));
                            server.Write(answer, 0, answer.Length);
                        }
                        catch (IOException) { }
                        catch (AuthenticationException) { }
                    }
                });
                return socket;
            }
            catch { socket.Close(); throw; }
            finally { listener.Stop(); }
        }

        private static void Transport(List<string> checks)
        {
            foreach (string site in new[] { "http://example.com/", "https://example.com:8080/", "https://user:secret@example.com/", "https://example.com/?access_token=private", "https://127.0.0.1/", "https://2130706433/", "https://[::ffff:127.0.0.1]/", "https://device.home.arpa/", "https://machine.local/" })
                Denied(delegate { WebsiteFetch.Address(site); });
            foreach (string ip in new[] { "0.0.0.0", "10.20.0.1", "100.64.0.1", "169.254.169.254", "172.16.0.1", "192.0.0.9", "192.168.0.1", "198.18.0.1", "224.0.0.1", "::", "fd00::3", "64:ff9b::a00:1", "2001:db8::1", "2002:7f00:1::1", "::ffff:10.0.0.1" }) Need(!WebsiteFetch.Public(IPAddress.Parse(ip)), "a protected address was public");
            Uri page = WebsiteFetch.Address("https://example.com/catalog#details");
            Need(page.Fragment == "" && WebsiteFetch.Public(IPAddress.Parse("1.1.1.1")) && WebsiteFetch.Public(IPAddress.Parse("2606:4700::1111")), "public HTTPS or fragment handling failed");

            IPAddress good = IPAddress.Parse("1.1.1.1"), rebinding = IPAddress.Parse("127.0.0.1");
            int sends = 0, gates = 0, lookups = 0;
            WebsiteFetch moving = new WebsiteFetch(host =>
            {
                lookups++;
                return Task.FromResult(host == "example.com" ? new[] { good } : new[] { good, rebinding });
            }, delegate(Uri site, IPAddress target, int timeout, CancellationToken stop)
            {
                sends++;
                Need(target.Equals(good) && site.Host == "example.com" && timeout <= WebsiteFetch.Timeout, "connection used an unchecked address or host");
                return new WebsiteResponse { Status = 302, Location = "https://mirror.example.org/list" };
            }, _ => false);
            Denied(delegate { moving.Read(page, _ => gates++, CancellationToken.None); });
            Need(lookups == 2 && sends == 1 && gates >= 3, "the redirect did not revalidate every address or sent to a mixed DNS answer");
            Denied(delegate { moving.Read(page, _ => { throw new WebsiteProblem("Disabled fixture"); }, CancellationToken.None); });
            Need(lookups == 2 && sends == 1, "a disabled host reached DNS or HTTP");
            WebsiteFetch own = new WebsiteFetch(_ => Task.FromResult(new[] { good }), delegate { throw new Exception("own address was contacted"); }, _ => true);
            Denied(delegate { own.Read(page, _ => { }, CancellationToken.None); });
            int redirects = 0;
            WebsiteFetch looping = new WebsiteFetch(_ => Task.FromResult(new[] { good }), delegate { redirects++; return new WebsiteResponse { Status = 302, Location = "/again" }; }, _ => false);
            Denied(delegate { looping.Read(page, _ => { }, CancellationToken.None); });
            Need(redirects == 5, "the redirect request budget was not bounded");
            checks.Add("PASS website checks reject private and local targets, credential URLs, redirected DNS mixes, and reach no resolver when blocked");

            const string html = "<head><script>ignored secret</script></head><main><h1>Stock</h1><p>Only &lt; two</p><!--noise--><style>query</style><nav>cart</nav></main>";
            byte[] body = Encoding.UTF8.GetBytes(html);
            WebsiteResponse result = Parse("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nTransfer-Encoding: chunked\r\n\r\n" + body.Length.ToString("X") + "\r\n" + html + "\r\n0\r\n\r\n");
            Need(WebsiteText.Extract(result, "") == "Stock Only < two", "inactive page content was not stripped or text entities did not decode");
            Need(WebsiteText.Extract(result, "Missing") == "", "missing focus text was not recognized");
            Denied(delegate { Parse("HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nContent-Length: 1048577\r\n\r\n"); });
            Denied(delegate { Parse("HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nContent-Length: 0\r\nTransfer-Encoding: chunked\r\n\r\n"); });
            Denied(delegate { Parse("HTTP/1.1 200 OK\r\nContent-Type: application/pdf\r\nContent-Length: 0\r\n\r\n"); });
            checks.Add("PASS website checks bound response sizes and convert HTML to inert, focused text without scripts or subresource requests");
        }

        private static WebsiteResponse Parse(string response)
        {
            using (MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(response))) return WebsiteFetch.Response(stream);
        }

        private static void Schedule(List<string> checks, string path)
        {
            string body = "<p>Stock: 4 left</p>", disabled = null;
            int calls = 0;
            long ticks = new DateTime(2026, 12, 13, 1, 0, 0, DateTimeKind.Utc).Ticks;
            Func<DateTime> clock = () => new DateTime(Interlocked.Read(ref ticks), DateTimeKind.Utc);
            List<WebsiteCheck> alerts = new List<WebsiteCheck>();
            WebsiteFetch fixture = new WebsiteFetch(_ => Task.FromResult(new[] { IPAddress.Parse("1.1.1.1") }), delegate
            {
                Interlocked.Increment(ref calls);
                return new WebsiteResponse { Status = 200, Html = true, Text = body };
            }, _ => false);
            using (WebsiteChecks service = new WebsiteChecks(path, fixture, clock, () => disabled, _ => { }, false))
            using (ManualResetEvent answered = new ManualResetEvent(false))
            {
                service.Found += check => { lock (alerts) alerts.Add(check); };
                WebsiteReply preview = null;
                disabled = "Offline fixture";
                Denied(delegate { service.Preview("https://example.com/shop", "Stock", _ => { }); });
                Need(calls == 0 && service.List().Count == 0, "disabled preview read or created a check");
                disabled = null;
                service.Preview("https://example.com/shop", "Stock", result => { preview = result; answered.Set(); });
                Need(answered.WaitOne(5000) && preview.Error == null && preview.Preview == "Stock: 4 left" && !File.Exists(path), "preview saved a baseline or missed readable text");
                WebsiteCheck made = service.Save(null, "Stock watch", "https://example.com/shop", "Stock", 4);
                service.Tick();
                Done(service);
                WebsiteCheck row = service.List()[0];
                Need(row.Baseline == "Stock: 4 left" && row.Next == clock().AddHours(4).Ticks && alerts.Count == 0, "the first read alerted or missed its next time");
                Interlocked.Add(ref ticks, TimeSpan.FromHours(4).Ticks);
                body = "<p>  Stock: 4   left </p><script>ignored noise</script>";
                service.Tick();
                Done(service);
                Need(service.List()[0].Result == "No change" && alerts.Count == 0, "formatting noise triggered a change notice");

                Interlocked.Add(ref ticks, TimeSpan.FromHours(4).Ticks);
                body = "<p>Stock: 2 left</p>";
                service.Tick();
                Done(service);
                Need(SpinWait.SpinUntil(() => { lock (alerts) return alerts.Count == 1; }, 5000) && alerts[0].Before.Contains("4 left") && alerts[0].After.Contains("2 left"), "a change did not report before and after once");
                service.Pause(made.Id, true);
                Interlocked.Add(ref ticks, TimeSpan.FromDays(2).Ticks);
                int before = calls;
                service.Tick();
                Need(before == calls && service.List()[0].Paused, "a paused check ran on its schedule");
                answered.Reset();
                service.Run(made.Id, result => { preview = result; answered.Set(); });
                Need(answered.WaitOne(5000) && preview.Error == null && service.List()[0].Paused && service.List()[0].Next == 0, "run now resumed a paused schedule");

                WebsiteRemote.Respond(service, RemoteJson.ParseMap("{\"type\":\"website.list\",\"id\":\"fixture\"}"), json =>
                {
                    RemoteJson.Map decoded = RemoteJson.ParseMap(json);
                    Need(decoded.Text("re") == "fixture" && decoded.Items("list").Count == 1 && !json.Contains("Baseline"), "Remote did not return the bounded visible schedule");
                });
            }
            using (WebsiteChecks service = new WebsiteChecks(path, fixture, clock, () => disabled, _ => { }, false))
            {
                WebsiteCheck reloaded = service.List()[0];
                Need(reloaded.Paused && reloaded.Baseline == "Stock: 2 left" && !Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains("Stock: 2 left"), "the protected state or choice didn't survive reopening");
                Capture(service, reloaded.Id, Path.Combine(Path.GetDirectoryName(path), "website-checks-window.png"));
                service.Remove(reloaded.Id);
                Need(service.List().Count == 0, "the removed check was kept");
            }
            checks.Add("PASS website checks preview without saving, schedule and compare, alert once on content changes, persist pauses, support run now and expose the same state to Remote");
        }

        private static void Capture(WebsiteChecks service, string id, string output)
        {
            using (WebsiteChecksWindow window = new WebsiteChecksWindow(service))
            {
                window.SelectCheck(id);
                Need(window.Handle != IntPtr.Zero, "the Website checks window could not create a test handle");
                window.StartPosition = FormStartPosition.Manual;
                window.Location = new Point(-3000, -3000);
                window.Show();
                window.PerformLayout();
                using (Bitmap image = new Bitmap(window.ClientSize.Width, window.ClientSize.Height))
                using (Graphics graphics = Graphics.FromImage(image))
                {
                    graphics.Clear(window.BackColor);
                    foreach (Control child in window.Controls) Paint(child, graphics, Point.Empty);
                    image.Save(output, ImageFormat.Png);
                }
            }
        }

        private static void Paint(Control control, Graphics graphics, Point from)
        {
            Point at = new Point(from.X + control.Left, from.Y + control.Top);
            if (!control.Visible || control.Width < 1 || control.Height < 1) return;
            using (Bitmap shot = new Bitmap(control.Width, control.Height))
            {
                control.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                graphics.DrawImageUnscaled(shot, at);
            }
            control.PerformLayout();
            foreach (Control child in control.Controls) Paint(child, graphics, at);
        }

        private static void DuringFetch(List<string> checks, string path)
        {
            int notices = 0;
            using (ManualResetEvent entered = new ManualResetEvent(false))
            using (ManualResetEvent finish = new ManualResetEvent(false))
            {
                WebsiteFetch fixture = new WebsiteFetch(_ => Task.FromResult(new[] { IPAddress.Parse("1.1.1.1") }), delegate
                {
                    entered.Set();
                    if (!finish.WaitOne(5000)) throw new TimeoutException("in-flight fixture was not released");
                    return new WebsiteResponse { Status = 200, Text = "Stale result" };
                }, _ => false);
                using (WebsiteChecks service = new WebsiteChecks(path, fixture, () => DateTime.UtcNow, () => null, _ => { }, false))
                {
                    service.Found += _ => Interlocked.Increment(ref notices);
                    WebsiteCheck first = service.Save(null, "First page", "https://example.com/first", "", 4);
                    service.Tick();
                    Need(entered.WaitOne(5000), "original fetch did not begin");
                    service.Save(first.Id, "Second page", "https://example.com/second", "", 12);
                    finish.Set();
                    Done(service);
                    WebsiteCheck edited = service.List()[0];
                    Need(edited.Url.EndsWith("/second") && edited.Baseline == null && edited.Checked == 0, "the obsolete fetch overwrote the edited check");
                    entered.Reset();
                    finish.Reset();
                    service.Tick();
                    Need(entered.WaitOne(5000), "edited fetch did not begin");
                    service.Remove(edited.Id);
                    finish.Set();
                    Done(service);
                    Need(service.List().Count == 0 && notices == 0, "an in-flight result recreated or alerted for a deleted check");
                }
            }
            checks.Add("PASS editing or removing a check while it is fetching discards the old result and suppresses its alert");
        }

        private static void Done(WebsiteChecks service) { Need(SpinWait.SpinUntil(() => service.Busy == null, 5000), "fixture check was still running"); }

        private static void Denied(Action run)
        {
            bool denied = false;
            try { run(); } catch (WebsiteProblem) { denied = true; }
            Need(denied, "unsafe or unavailable website check was accepted");
        }

        private static void Need(bool works, string why) { if (!works) throw new InvalidOperationException(why); }
    }
}
