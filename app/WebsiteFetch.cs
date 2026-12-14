using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace CapriDesktop
{
    internal sealed class WebsiteProblem : Exception
    {
        internal WebsiteProblem(string message) : base(message) { }
    }

    internal sealed class WebsiteResponse
    {
        internal int Status;
        internal string Location, Text;
        internal bool Html;
    }

    internal sealed class WebsiteFetch
    {
        internal const int UrlMost = 1500, BytesMost = 1024 * 1024, HeadersMost = 24 * 1024, Timeout = 15000;
        private const int Redirects = 4;
        private static readonly Regex Secret = new Regex(@"^(?:access[_-]?token|id[_-]?token|refresh[_-]?token|api[_-]?key|password|passwd|session|sessionid|token|authorization|signature|x-amz-.+|x-goog-.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private readonly Func<string, Task<IPAddress[]>> resolve;
        private readonly Func<Uri, IPAddress, int, CancellationToken, WebsiteResponse> request;
        private readonly Func<IPAddress, bool> local;

        internal WebsiteFetch() : this(Lookup, Get, Here) { }

        internal WebsiteFetch(Func<string, Task<IPAddress[]>> resolve, Func<Uri, IPAddress, int, CancellationToken, WebsiteResponse> request, Func<IPAddress, bool> local)
        {
            this.resolve = resolve; this.request = request; this.local = local;
        }

        private static Task<IPAddress[]> Lookup(string host)
        {
            NetGate.Demand(new UriBuilder("https", host).Uri);
            return Dns.GetHostAddressesAsync(host);
        }

        internal static Uri Address(string entered)
        {
            string url = (entered ?? "").Trim();
            Uri uri;
            if (url.Length == 0 || url.Length > UrlMost || url.IndexOf('\\') >= 0 || ContainsControl(url) || !Uri.TryCreate(url, UriKind.Absolute, out uri) || !uri.IsWellFormedOriginalString() || uri.Scheme != Uri.UriSchemeHttps || uri.Port != 443)
                throw new WebsiteProblem("Enter a public HTTPS page address.");
            string rawHost = uri.Host.Trim('[', ']').TrimEnd('.');
            string host = uri.IdnHost.Trim('[', ']').TrimEnd('.');
            IPAddress ip;
            if (uri.UserInfo.Length != 0) throw new WebsiteProblem("Use a public page address without a username or password.");
            if (uri.IsLoopback || host.IndexOf('%') >= 0 || IPAddress.TryParse(rawHost, out ip) && (rawHost.IndexOf('%') >= 0 || !Public(ip)) || NetGate.Local(uri))
                throw new WebsiteProblem("Website checks can only reach public addresses.");
            if (uri.HostNameType != UriHostNameType.Dns && uri.HostNameType != UriHostNameType.IPv4 && uri.HostNameType != UriHostNameType.IPv6)
                throw new WebsiteProblem("Enter a public HTTPS page address.");
            if (uri.HostNameType == UriHostNameType.Dns && (host.IndexOf('.') < 0 || host.EndsWith(".test", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".arpa", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".onion", StringComparison.OrdinalIgnoreCase)))
                throw new WebsiteProblem("Website checks can only reach public addresses.");
            foreach (string part in uri.Query.TrimStart('?').Split('&', ';'))
                if (Secret.IsMatch(Uri.UnescapeDataString(part.Split('=')[0]))) throw new WebsiteProblem("Remove keys or sign-in details from the address.");
            return new Uri(uri.GetComponents(UriComponents.HttpRequestUrl, UriFormat.UriEscaped));
        }

        private static bool ContainsControl(string text) { foreach (char c in text) if (char.IsControl(c)) return true; return false; }

        internal static bool Public(IPAddress address)
        {
            if (address == null) return false;
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            byte[] at = address.GetAddressBytes();
            if (at.Length == 4)
            {
                if (at[0] == 0 || at[0] == 10 || at[0] == 127 || at[0] >= 224) return false;
                if (at[0] == 100 && (at[1] & 192) == 64 || at[0] == 169 && at[1] == 254 || at[0] == 172 && (at[1] & 240) == 16) return false;
                if (at[0] == 192 && (at[1] == 0 && (at[2] == 0 || at[2] == 2) || at[1] == 168 || at[1] == 88 && at[2] == 99)) return false;
                if (at[0] == 198 && (at[1] == 18 || at[1] == 19 || at[1] == 51 && at[2] == 100) || at[0] == 203 && at[1] == 0 && at[2] == 113) return false;
                return true;
            }
            if (at.Length != 16 || address.ScopeId != 0 || (at[0] & 224) != 32) return false;
            if (at[0] == 32 && (at[1] == 2 || at[1] == 1 && (at[2] < 2 || at[2] == 13 && at[3] == 184))) return false;
            return at[0] != 63 || at[1] < 254;
        }

        private static bool Here(IPAddress target)
        {
            foreach (NetworkInterface link in NetworkInterface.GetAllNetworkInterfaces())
                foreach (UnicastIPAddressInformation own in link.GetIPProperties().UnicastAddresses)
                    if (own.Address.Equals(target) || own.Address.IsIPv4MappedToIPv6 && own.Address.MapToIPv4().Equals(target)) return true;
            return false;
        }

        private IPAddress[] Addresses(Uri uri, int ms, CancellationToken stop)
        {
            IPAddress given;
            string host = uri.IdnHost.Trim('[', ']').TrimEnd('.');
            IPAddress[] addresses;
            if (IPAddress.TryParse(host, out given)) addresses = new[] { given };
            else
            {
                Task<IPAddress[]> waiting = resolve(host);
                if (!waiting.Wait(Math.Min(3500, ms), stop)) throw new WebsiteProblem("The page address took too long to look up.");
                addresses = waiting.Result;
            }
            if (addresses == null || addresses.Length == 0 || addresses.Length > 32) throw new WebsiteProblem("Couldn't find a public address for this page.");
            List<IPAddress> checkedAddresses = new List<IPAddress>();
            foreach (IPAddress result in addresses)
            {
                IPAddress address = result != null && result.IsIPv4MappedToIPv6 ? result.MapToIPv4() : result;
                if (!Public(address) || local(address)) throw new WebsiteProblem("The page address resolved to a private or local network.");
                if (!checkedAddresses.Contains(address)) checkedAddresses.Add(address);
            }
            checkedAddresses.Sort(delegate(IPAddress a, IPAddress b) { return (a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).CompareTo(b.AddressFamily == AddressFamily.InterNetwork ? 0 : 1); });
            return checkedAddresses.ToArray();
        }

        internal WebsiteResponse Read(Uri start, Action<Uri> allow, CancellationToken stop)
        {
            Uri uri = start;
            Stopwatch clock = Stopwatch.StartNew();
            for (int n = 0; n <= Redirects; n++)
            {
                stop.ThrowIfCancellationRequested();
                allow(uri);
                IPAddress[] addresses = Addresses(uri, Left(clock), stop);
                WebsiteResponse found = null;
                for (int i = 0; i < Math.Min(3, addresses.Length); i++)
                {
                    stop.ThrowIfCancellationRequested();
                    allow(uri);
                    try { found = request(uri, addresses[i], Left(clock), stop); break; }
                    catch (SocketException) { if (i + 1 >= Math.Min(3, addresses.Length)) throw; }
                }
                stop.ThrowIfCancellationRequested();
                allow(uri);
                if (found.Status >= 300 && found.Status <= 399)
                {
                    Uri next;
                    if (n == Redirects || string.IsNullOrEmpty(found.Location) || found.Location.Length > UrlMost || ContainsControl(found.Location) || found.Location.IndexOf('\\') >= 0 || !Uri.TryCreate(uri, found.Location, out next))
                        throw new WebsiteProblem("The page redirected too many times or gave an invalid address.");
                    uri = Address(next.OriginalString);
                    continue;
                }
                return found;
            }
            throw new WebsiteProblem("The page redirected too many times.");
        }

        private static int Left(Stopwatch clock)
        {
            int left = Timeout - (int)clock.ElapsedMilliseconds;
            if (left <= 0) throw new WebsiteProblem("The page took too long to respond.");
            return left;
        }

        private static WebsiteResponse Get(Uri uri, IPAddress target, int timeout, CancellationToken stop)
        {
            using (TcpClient client = new TcpClient(target.AddressFamily))
            using (CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(stop))
            using (deadline.Token.Register(delegate { client.Close(); }))
            {
                deadline.CancelAfter(timeout);
                NetGate.Demand(uri);
                stop.ThrowIfCancellationRequested();
                Task connecting = client.ConnectAsync(target, 443);
                try { connecting.GetAwaiter().GetResult(); }
                catch (SocketException) { stop.ThrowIfCancellationRequested(); if (deadline.IsCancellationRequested) throw new WebsiteProblem("The page took too long to connect."); throw; }
                if (!target.Equals(((IPEndPoint)client.Client.RemoteEndPoint).Address)) throw new WebsiteProblem("The page connected to an unexpected address.");
                string host = uri.IdnHost.Trim('[', ']').TrimEnd('.');
                using (WebsiteTls stream = new WebsiteTls(client.GetStream(), host))
                {
                    deadline.Token.ThrowIfCancellationRequested();
                    string path = uri.GetComponents(UriComponents.PathAndQuery, UriFormat.UriEscaped);
                    if (!path.StartsWith("/", StringComparison.Ordinal)) path = "/" + path;
                    string headerHost = uri.HostNameType == UriHostNameType.IPv6 ? "[" + host + "]" : host;
                    byte[] get = Encoding.ASCII.GetBytes("GET " + path + " HTTP/1.1\r\nHost: " + headerHost + "\r\nUser-Agent: Capri Website Checks\r\nAccept: text/html, application/xhtml+xml, text/plain, application/json, application/rss+xml\r\nAccept-Encoding: identity\r\nConnection: close\r\n\r\n");
                    stream.Write(get, 0, get.Length);
                    return Response(stream);
                }
            }
        }

        internal static WebsiteResponse Response(Stream source)
        {
            using (BufferedStream stream = new BufferedStream(source, 8192))
            {
                int remaining = HeadersMost;
                string[] line = Line(stream, ref remaining).Split(' ');
                int status;
                if (line.Length < 2 || line[0] != "HTTP/1.0" && line[0] != "HTTP/1.1" || !int.TryParse(line[1], NumberStyles.None, CultureInfo.InvariantCulture, out status)) throw new WebsiteProblem("The page gave an invalid HTTPS response.");
                Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (string field = Line(stream, ref remaining); field.Length != 0; field = Line(stream, ref remaining))
                {
                    int colon = field.IndexOf(':');
                    if (colon <= 0 || char.IsWhiteSpace(field[0])) throw new WebsiteProblem("The page gave an invalid HTTPS response.");
                    string name = field.Substring(0, colon).Trim(), value = field.Substring(colon + 1).Trim(), earlier;
                    if (!headers.TryGetValue(name, out earlier)) headers.Add(name, value);
                    else if (name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) || name.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase) || name.Equals("Location", StringComparison.OrdinalIgnoreCase)) throw new WebsiteProblem("The page gave ambiguous HTTPS response headers.");
                }
                string location;
                headers.TryGetValue("Location", out location);
                if (status == 301 || status == 302 || status == 303 || status == 307 || status == 308) return new WebsiteResponse { Status = status, Location = location };
                if (status != 200) throw new WebsiteProblem("The page returned HTTP " + status + ".");
                string encoding, type, transfer, length;
                headers.TryGetValue("Content-Encoding", out encoding);
                if (!string.IsNullOrEmpty(encoding) && !encoding.Equals("identity", StringComparison.OrdinalIgnoreCase)) throw new WebsiteProblem("This page sent a compressed response that couldn't be checked.");
                headers.TryGetValue("Content-Type", out type);
                string media = (type ?? "").Split(';')[0].Trim().ToLowerInvariant();
                bool html = media == "text/html" || media == "application/xhtml+xml";
                if (!html && media != "text/plain" && media != "application/json" && media != "application/rss+xml" && media != "application/xml" && media != "text/xml") throw new WebsiteProblem("Choose a page with readable text.");
                headers.TryGetValue("Transfer-Encoding", out transfer);
                headers.TryGetValue("Content-Length", out length);
                byte[] bytes = Body(stream, transfer, length);
                string charset = Regex.Match(type, @"(?:^|;)\s*charset\s*=\s*""?([-\w]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Groups[1].Value;
                Encoding text = Encoding.UTF8;
                if (charset.Length != 0) try { text = Encoding.GetEncoding(charset); } catch (ArgumentException) { }
                return new WebsiteResponse { Status = status, Html = html, Text = text.GetString(bytes).TrimStart('\uFEFF') };
            }
        }

        private static byte[] Body(Stream stream, string transfer, string length)
        {
            using (MemoryStream body = new MemoryStream())
            {
                byte[] buffer = new byte[8192];
                if (!string.IsNullOrEmpty(transfer))
                {
                    if (length != null || !transfer.Equals("chunked", StringComparison.OrdinalIgnoreCase)) throw new WebsiteProblem("The page gave an unsupported HTTPS transfer.");
                    int overhead = HeadersMost;
                    while (true)
                    {
                        string chunk = Line(stream, ref overhead).Split(';')[0];
                        int size;
                        if (!int.TryParse(chunk, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out size) || size < 0) throw new WebsiteProblem("The page gave a damaged HTTPS response.");
                        if (size == 0) break;
                        Copy(stream, body, buffer, size, false);
                        if (Line(stream, ref overhead).Length != 0) throw new WebsiteProblem("The page gave a damaged HTTPS response.");
                    }
                }
                else if (length != null)
                {
                    int count;
                    if (!int.TryParse(length, NumberStyles.None, CultureInfo.InvariantCulture, out count)) throw new WebsiteProblem("The page gave an invalid response size.");
                    Copy(stream, body, buffer, count, false);
                }
                else Copy(stream, body, buffer, BytesMost + 1, true);
                return body.ToArray();
            }
        }

        private static void Copy(Stream stream, MemoryStream body, byte[] buffer, int count, bool untilClosed)
        {
            if (!untilClosed && body.Length + count > BytesMost) throw new WebsiteProblem("This page is larger than the 1 MB check limit.");
            while (count > 0)
            {
                int read = stream.Read(buffer, 0, Math.Min(count, buffer.Length));
                if (read == 0)
                {
                    if (untilClosed) return;
                    throw new WebsiteProblem("The page closed before the check finished.");
                }
                if (body.Length + read > BytesMost) throw new WebsiteProblem("This page is larger than the 1 MB check limit.");
                body.Write(buffer, 0, read);
                count -= read;
            }
        }

        private static string Line(Stream stream, ref int left)
        {
            StringBuilder line = new StringBuilder();
            for (int i = 0; i < 8192 && left-- > 0; i++)
            {
                int next = stream.ReadByte();
                if (next < 0) break;
                if (next == '\r')
                {
                    if (left-- > 0 && stream.ReadByte() == '\n') return line.ToString();
                    break;
                }
                if (next == '\n' || next == 0) break;
                line.Append((char)next);
            }
            throw new WebsiteProblem("The HTTPS response headers were damaged or too large.");
        }
    }
}
