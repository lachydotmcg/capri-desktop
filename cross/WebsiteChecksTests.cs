using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace CapriDesktop
{
    internal static class WebsiteChecksTests
    {
        internal static string[] Run(string output)
        {
            var checks = new List<string>();
            Tls(checks);
            Addresses(checks);
            string privacyError = NetGate.Smoke(() =>
            {
                using var service = new WebsiteChecks(Path.Combine(output, "privacy-" + Guid.NewGuid().ToString("N"), "checks.dat"));
                Need(service.Disabled == null && service.List().Count == 0, "Website checks did not start empty.");
                NetGate.Set(WebsiteChecks.Feature, false);
                Need(service.Disabled != null && !NetGate.Offline, "The independent website Privacy switch did not block checks.");
                NetGate.Set(WebsiteChecks.Feature, true);
                Need(service.Disabled == null, "Website checks stayed blocked after enabling them.");
                NetGate.Offline = true;
                Need(service.Disabled != null, "Offline mode did not block website checks.");
            });
            Need(privacyError == null, privacyError);
            checks.Add("PASS website checks start empty and respect both Privacy and Offline mode");
            Schedule(checks, Path.Combine(output, "website-" + Guid.NewGuid().ToString("N"), "checks.dat"));
            return checks.ToArray();
        }

        private static void Addresses(List<string> checks)
        {
            int requests = 0, resolutions = 0;
            var fetch = new WebsiteFetch(_ => Task.FromResult(++resolutions == 1
                ? new[] { IPAddress.Parse("1.1.1.1") }
                : new[] { IPAddress.Parse("1.1.1.1"), IPAddress.Loopback.MapToIPv6() }),
                (uri, target, timeout, stop) =>
                {
                    requests++;
                    Need(target.Equals(IPAddress.Parse("1.1.1.1")), "The request lost its checked address.");
                    return new WebsiteResponse { Status = 302, Location = "https://redirect.example/" };
                }, _ => false);
            try
            {
                fetch.Read(WebsiteFetch.Address("https://fixture.example/"), _ => { }, CancellationToken.None);
                throw new Exception("A redirect to a mixed private and public DNS answer was followed.");
            }
            catch (WebsiteProblem)
            {
                Need(resolutions == 2 && requests == 1, "A redirect failed to recheck all resolved addresses.");
            }
            checks.Add("PASS website redirects recheck DNS and block mixed public and private answers before connecting");
        }

        private static void Tls(List<string> checks)
        {
            using RSA rootKey = RSA.Create(2048);
            var trust = new CertificateRequest("CN=Capri website test root", rootKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            trust.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
            trust.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
            DateTimeOffset now = DateTimeOffset.UtcNow;
            using X509Certificate2 root = trust.CreateSelfSigned(now.AddDays(-2), now.AddDays(2));
            using RSA key = RSA.Create(2048);
            var request = new CertificateRequest("CN=fixture.invalid", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            var names = new SubjectAlternativeNameBuilder();
            names.AddDnsName("fixture.invalid");
            request.CertificateExtensions.Add(names.Build());
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, true));
            using X509Certificate2 issued = request.Create(root, now.AddDays(-1), now.AddDays(1), new byte[] { 1 });
            using X509Certificate2 signed = issued.CopyWithPrivateKey(key);
            using X509Certificate2 server = OperatingSystem.IsWindows()
                ? X509CertificateLoader.LoadPkcs12(signed.Export(X509ContentType.Pfx), null)
                : signed;
            var roots = new X509Certificate2Collection(root);
            Need(Client(server, "fixture.invalid", roots), "The verified TLS fixture couldn't send data.");
            Need(!Client(server, "different.invalid", roots), "TLS accepted a certificate for another host.");
            Need(!Client(server, "fixture.invalid", null), "Production TLS accepted an untrusted root.");
            checks.Add("PASS cross website TLS on loopback accepts local fixture trust and rejects wrong host and untrusted chain");
        }

        private static bool Client(X509Certificate2 certificate, string host, X509Certificate2Collection roots)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            using var client = new TcpClient { ReceiveTimeout = 4000, SendTimeout = 4000 };
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using CancellationTokenRegistration stopClient = timeout.Token.Register(client.Close);
            try
            {
                NetGate.Demand(new Uri("https://127.0.0.1"));
                Task serve = Task.Run(() =>
                {
                    using TcpClient socket = listener.AcceptTcpClientAsync(timeout.Token).AsTask().GetAwaiter().GetResult();
                    using CancellationTokenRegistration stopServer = timeout.Token.Register(socket.Close);
                    using var tls = new SslStream(socket.GetStream());
                    try
                    {
                        tls.AuthenticateAsServer(certificate, false, SslProtocols.Tls12, false);
                        tls.WriteByte(11);
                    }
                    catch (IOException) { }
                    catch (AuthenticationException) { }
                });
                client.Connect(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
                bool accepted;
                try
                {
                    using var tls = new WebsiteTls(client.GetStream(), host, roots);
                    accepted = tls.ReadByte() == 11;
                }
                catch (AuthenticationException) { accepted = false; }
                Need(serve.Wait(TimeSpan.FromSeconds(5)), "The loopback TLS fixture did not finish.");
                return accepted;
            }
            finally { listener.Stop(); }
        }

        private static void Schedule(List<string> checks, string path)
        {
            string body = "Stock: four", disabled = "Offline fixture";
            int visits = 0;
            long ticks = new DateTime(2026, 12, 13, 1, 0, 0, DateTimeKind.Utc).Ticks;
            Func<DateTime> clock = () => new DateTime(Interlocked.Read(ref ticks), DateTimeKind.Utc);
            var fetch = new WebsiteFetch(_ => Task.FromResult(new[] { IPAddress.Parse("1.1.1.1") }),
                delegate { Interlocked.Increment(ref visits); return new WebsiteResponse { Status = 200, Text = body }; }, _ => false);
            using (var service = new WebsiteChecks(path, fetch, clock, () => disabled, _ => { }, false))
            using (var found = new ManualResetEventSlim())
            {
                service.Found += _ => found.Set();
                RemoteJson.Map saved = null;
                WebsiteRemote.Respond(service, RemoteJson.ParseMap("{\"type\":\"website.save\",\"id\":\"fixture\",\"url\":\"https://fixture.example/stock\",\"focus\":\"Stock\",\"hours\":4}"),
                    json => saved = RemoteJson.ParseMap(json));
                Need(saved?.Is("ok", true) == true && service.List().Count == 1, "The website protocol did not save the fixture schedule.");
                service.Tick();
                Need(visits == 0, "A disabled scheduled check accessed its fetcher.");
                disabled = null;
                service.Tick();
                Need(SpinWait.SpinUntil(() => service.List()[0].Baseline == "Stock: four", 5000) && !found.IsSet,
                    "The scheduled check did not learn a quiet first baseline.");
                body = "Stock: two";
                Interlocked.Add(ref ticks, TimeSpan.FromHours(4).Ticks);
                service.Tick();
                Need(found.Wait(5000) && service.List()[0].After.Contains("two"), "The updated website did not report its change.");
                string state = WebsiteRemote.State(service, "fixture");
                Need(state.Contains("Stock") && !state.Contains("Baseline"), "The website protocol exposed internal state.");
            }
            using var loaded = new WebsiteChecks(path, fetch, clock, () => disabled, _ => { }, false);
            Need(loaded.List().Count == 1 && loaded.List()[0].Baseline == "Stock: two", "The website check did not reload its baseline.");
            if (!OperatingSystem.IsWindows())
            {
                Need(File.GetUnixFileMode(path) == (UnixFileMode.UserRead | UnixFileMode.UserWrite), "Website check data isn't private to its user.");
                Need(File.GetUnixFileMode(Path.GetDirectoryName(path)) == (UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute),
                    "The website checks directory isn't private to its user.");
            }
            checks.Add("PASS shared website save, offline blocking, scheduled baselines, change alerts and reload through cross storage");
        }

        private static void Need(bool condition, string problem)
        {
            if (!condition) throw new Exception(problem);
        }
    }
}
