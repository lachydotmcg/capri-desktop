using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
#if CROSS
using NetPrefs = CapriDesktop.Settings;
#else
using NetPrefs = CapriDesktop.Preferences;
#endif

namespace CapriDesktop
{
    internal sealed class NetPlace
    {
        internal readonly string Id, Name, Sends;
        internal readonly string[] Hosts;
        internal readonly bool On;

        internal NetPlace(string id, string name, string hosts, string sends, bool on = true)
        {
            Id = id; Name = name; Hosts = hosts.Split(','); Sends = sends; On = on;
        }
    }

    internal static class NetGate
    {
        private sealed class NetBlocked : WebException
        {
            internal readonly bool Noticed;
            internal NetBlocked(string message, bool noticed = false) : base(message) { Noticed = noticed; }
        }

        internal const string OfflineLine = "I'm offline. Turn it off in Mainframe > PRIVACY.";
        internal static readonly NetPlace[] Places =
        {
            new NetPlace("updates", "Update checks and downloads", "api.github.com/repos/lachydotmcg/capri-desktop/releases,github.com/lachydotmcg/capri-desktop/releases,release-assets.githubusercontent.com,objects.githubusercontent.com,github-releases.githubusercontent.com", "Checks her version and downloads updates."),
            new NetPlace("packs", "Brain and voice packs", "huggingface.co,github.com/ggml-org/llama.cpp/releases,github.com/k2-fsa/sherpa-onnx/releases,github.com/lachydotmcg/capri-desktop/releases/download/voice-pack-1,github.com/lachydotmcg/capri-desktop/releases/download/hd-voice-1", "Downloads local brains, voices and their tools."),
            new NetPlace("crashes", "Crash reports", "capri-reactions.lachydotmcg.workers.dev/crash", "Sends crash details when you allow reports.", false),
            new NetPlace("codes", "Capri codes", "capri-reactions.lachydotmcg.workers.dev/brain", "Sends your chats and pictures to the brain on your Capri code or Max pass."),
            new NetPlace("points", "Points and rewards", "capri-reactions.lachydotmcg.workers.dev/points,capri-reactions.lachydotmcg.workers.dev/max", "Sends reward claims and checks Max passes."),
            new NetPlace("mods", "Mods directory", "api.github.com/repos/lachydotmcg/capri-mods,raw.githubusercontent.com/lachydotmcg/capri-mods,github.com/lachydotmcg/capri-mods,capri-reactions.lachydotmcg.workers.dev/mods", "Gets mods and pictures, and sends ratings or submissions."),
            new NetPlace("remote", "Capri Remote", "capri-remote.lachydotmcg.workers.dev", "Relays encrypted chats and calls to your paired phones."),
            new NetPlace("push", "Phone notifications", "fcm.googleapis.com,updates.push.services.mozilla.com,web.push.apple.com,db5p.notify.windows.com", "Sends encrypted notifications to your phone."),
            new NetPlace("website", "Her website", "capriai.app", "Gets Discord status pictures and the Room window."),
            new NetPlace("weather", "Weather", "geocoding-api.open-meteo.com,api.open-meteo.com", "Looks up your chosen place and its forecast."),
            new NetPlace("searches", "Searches and music", "html.duckduckgo.com,duckduckgo.com,news.google.com,www.youtube.com,youtube.com,music.youtube.com", "Searches for music, videos and topics you ask Capri to watch."),
            new NetPlace("network", "Connection checks", "www.google.com,1.1.1.1,8.8.8.8", "Looks up an address and pings it when you ask.")
        };
        internal static readonly NetPlace[] Groups =
        {
            new NetPlace("brain", "Your brain", "Your chosen brain providers and servers", "Sends chats, tool results and pictures to your chosen brain."),
            new NetPlace("voice", "Your voice", "Your chosen voice providers and servers", "Sends words and voice samples to your chosen voice."),
            new NetPlace("email", "Email", "Your chosen mail servers", "Reads and sends mail through your accounts."),
            new NetPlace("plugins", "Plug-ins", "Your chosen plug-in servers", "Sends tool requests and sign-in details to your plug-ins."),
            new NetPlace("mod-hosts", "Mods' own hosts", "Addresses chosen by your mods", "Sends requests made by your installed mods.")
            , new NetPlace("website-checks", "Website checks", "Public sites and Finnhub", "Checks topics, pages and stock prices on your schedule.")
        };

        private sealed class Sent
        {
            internal string Source;
            internal bool Started;
        }

        private static readonly object gate = new object();
        private static readonly NetPrefs fallback = new NetPrefs();
        private static Func<NetPrefs> read = delegate { return fallback; };
        private static Action save, offline;
        private static readonly Dictionary<string, List<string>> hosts = new Dictionary<string, List<string>>();
        private static readonly ConditionalWeakTable<HttpWebRequest, Sent> sent = new ConditionalWeakTable<HttpWebRequest, Sent>();
        private static readonly List<WeakReference> opened = new List<WeakReference>();
        private static int revision;
        private static long offlineAt = -1;
        internal static event Action Changed;
        internal static int Revision { get { lock (gate) return revision; } }

        internal static void Bind(Func<NetPrefs> prefs, Action saved, Action blocked)
        {
            lock (gate) { read = prefs; save = saved; offline = blocked; revision++; }
            Notify(false);
        }

        private static void Notify(bool persist)
        {
            if (persist && save != null) save();
            Action changed = Changed;
            if (changed != null) changed();
        }

        private static void CloseBlocked()
        {
            WeakReference[] all;
            lock (gate) { opened.RemoveAll(delegate(WeakReference one) { return !one.IsAlive; }); all = opened.ToArray(); }
            foreach (WeakReference one in all)
            {
                HttpWebRequest request = one.Target as HttpWebRequest;
                if (request != null && Check(request.RequestUri, Source(request)) != null) request.Abort();
            }
        }

        private static bool Has(string[] values, string value)
        {
            return values != null && Array.Exists(values, delegate(string one) { return string.Equals(one, value, StringComparison.OrdinalIgnoreCase); });
        }

        private static NetPlace Find(string id)
        {
            return Array.Find(Places, delegate(NetPlace one) { return one.Id == id; }) ?? Array.Find(Groups, delegate(NetPlace one) { return one.Id == id; });
        }

        private static bool Enabled(NetPrefs prefs, string id)
        {
            if (Has(prefs.NetOff, id)) return false;
            if (id == "points") return !prefs.PointsOff;
            if (id == "crashes") return prefs.CrashReports;
            NetPlace place = Find(id);
            return place == null || place.On;
        }

        internal static bool On(string id) { lock (gate) return Enabled(read(), id); }

        internal static void Set(string id, bool on)
        {
            lock (gate)
            {
                NetPrefs prefs = read();
                List<string> off = new List<string>(prefs.NetOff ?? new string[0]);
                off.RemoveAll(delegate(string one) { return string.Equals(one, id, StringComparison.OrdinalIgnoreCase); });
                if (id == "points") prefs.PointsOff = !on;
                else if (id == "crashes")
                {
#if !CROSS
                    if (on && !prefs.CrashReports) prefs.CrashesSentThrough = Math.Max(prefs.CrashesSentThrough, DateTime.Now.AddDays(-1).Ticks);
#endif
                    prefs.CrashReports = on;
                }
                else if (!on) off.Add(id);
                prefs.NetOff = off.Count == 0 ? null : off.ToArray();
                revision++;
            }
            CloseBlocked();
            Notify(true);
        }

        internal static bool Offline
        {
            get { lock (gate) return read().Offline; }
            set
            {
                lock (gate) { read().Offline = value; revision++; }
                CloseBlocked();
                Notify(true);
            }
        }

        internal static string[] Seen()
        {
            lock (gate)
            {
                string[] all = (string[])(read().NetSeen ?? new string[0]).Clone();
                Array.Sort(all, StringComparer.OrdinalIgnoreCase);
                return all;
            }
        }

        internal static string Hosts(string id)
        {
            lock (gate)
            {
                NetPlace built = Array.Find(Places, delegate(NetPlace one) { return one.Id == id; });
                if (built != null) return Shown(built.Hosts);
                List<string> known;
                if (hosts.TryGetValue(id, out known)) return string.Join(", ", known.ToArray());
                NetPlace place = Find(id);
                return place == null ? id : string.Join(", ", place.Hosts);
            }
        }

        internal static string Shown(string[] list)
        {
            List<string> shown = new List<string>();
            foreach (string one in list)
            {
                int slash = one.IndexOf('/');
                string host = slash < 0 ? one : one.Substring(0, slash), path = slash < 0 ? "" : one.Substring(slash);
                string item = path.Length > 1 && path.IndexOf('/', 1) < 0 ? host + path : host;
                if (!shown.Contains(item)) shown.Add(item);
            }
            return string.Join(", ", shown.ToArray());
        }

        internal static bool Local(Uri uri)
        {
            if (uri == null || !uri.IsAbsoluteUri) return false;
            string host = uri.DnsSafeHost.Trim('[', ']').TrimEnd('.').ToLowerInvariant();
            if (uri.IsLoopback || host == "localhost" || host.EndsWith(".localhost", StringComparison.Ordinal) || Brain.LocalAddress(uri.GetLeftPart(UriPartial.Authority)) != null) return true;
            IPAddress ip;
            if (IPAddress.TryParse(host, out ip))
            {
                if (IPAddress.IsLoopback(ip)) return true;
                if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
                byte[] bytes = ip.GetAddressBytes();
                if (ip.AddressFamily == AddressFamily.InterNetwork) return bytes[0] == 10 || bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31 || bytes[0] == 192 && bytes[1] == 168 || bytes[0] == 169 && bytes[1] == 254;
                return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || (bytes[0] & 254) == 252;
            }
            return host.IndexOf('.') < 0 || host.EndsWith(".local", StringComparison.Ordinal) || host.EndsWith(".lan", StringComparison.Ordinal) || host.EndsWith(".home", StringComparison.Ordinal) || host.EndsWith(".internal", StringComparison.Ordinal);
        }

        private static NetPlace Match(Uri uri)
        {
            string host = uri.DnsSafeHost.TrimEnd('.').ToLowerInvariant(), path = Uri.UnescapeDataString(uri.AbsolutePath);
            NetPlace found = null;
            int longest = -1;
            foreach (NetPlace place in Places)
                foreach (string entry in place.Hosts)
                {
                    int slash = entry.IndexOf('/');
                    string name = slash < 0 ? entry : entry.Substring(0, slash), prefix = slash < 0 ? "" : entry.Substring(slash).TrimEnd('/');
                    if (host != name || prefix.Length <= longest || prefix.Length > 0 && path != prefix && !path.StartsWith(prefix + "/", StringComparison.Ordinal)) continue;
                    found = place; longest = prefix.Length;
                }
            return found;
        }

        private static bool Downloads(string host)
        {
            return host == "release-assets.githubusercontent.com" || host == "objects.githubusercontent.com" || host == "github-releases.githubusercontent.com";
        }

        internal static string Check(Uri uri) { return Check(uri, null); }

        internal static string Check(Uri uri, string source)
        {
            if (Local(uri)) return null;
            if (uri == null || !uri.IsAbsoluteUri) throw new ArgumentException("That isn't a web address.");
            bool added = false, learned = false;
            string blocked;
            lock (gate)
            {
                NetPrefs prefs = read();
                string host = uri.DnsSafeHost.TrimEnd('.').ToLowerInvariant();
                NetPlace chosen = Find(source), built = Match(uri);
                bool group = Array.IndexOf(Groups, chosen) >= 0;
                if (group)
                {
                    List<string> known;
                    if (!hosts.TryGetValue(chosen.Id, out known)) { known = new List<string>(); hosts.Add(chosen.Id, known); }
                    if (!known.Contains(host)) { known.Add(host); known.Sort(StringComparer.Ordinal); learned = true; }
                }
                if (!group && built == null && !Has(prefs.NetSeen, host))
                {
                    List<string> seen = new List<string>(prefs.NetSeen ?? new string[0]);
                    seen.Add(host); prefs.NetSeen = seen.ToArray(); added = true;
                }
                NetPlace place = chosen ?? built;
                blocked = prefs.Offline ? "Offline" : place != null && !Enabled(prefs, place.Id) ? place.Name : !group && built != null && built != chosen && !(chosen != null && Downloads(host)) && !Enabled(prefs, built.Id) ? built.Name : !group && built == null && !Enabled(prefs, host) ? host : null;
                if (added || learned) revision++;
            }
            if (added || learned) Notify(added);
            return blocked;
        }

        private static bool OfflineDue(long now)
        {
            lock (gate)
            {
                if (offlineAt >= 0 && now - offlineAt < TimeSpan.TicksPerMinute * 10) return false;
                offlineAt = now; return true;
            }
        }

        internal static void Demand(Uri uri, string source = null)
        {
            string blocked = Check(uri, source);
            if (blocked == null) return;
            if (blocked == "Offline")
            {
                bool due = OfflineDue(DateTime.UtcNow.Ticks);
                if (due && offline != null) offline();
                throw new NetBlocked(OfflineLine, due);
            }
            throw new NetBlocked(blocked + " is off in Privacy.");
        }

        internal static void DemandGroup(string id)
        {
            string blocked;
            lock (gate) blocked = read().Offline ? "Offline" : On(id) ? null : Find(id).Name;
            if (blocked == null) return;
            if (blocked == "Offline")
            {
                bool due = OfflineDue(DateTime.UtcNow.Ticks);
                if (due && offline != null) offline();
                throw new NetBlocked(OfflineLine, due);
            }
            throw new NetBlocked(blocked + " is off in Privacy.");
        }

        internal static string Problem(Exception error)
        {
            for (; error != null; error = error.InnerException) if (error is NetBlocked) return error.Message;
            return null;
        }

        internal static bool Noticed(Exception error)
        {
            for (; error != null; error = error.InnerException)
            {
                NetBlocked blocked = error as NetBlocked;
                if (blocked != null) return blocked.Noticed;
            }
            return false;
        }

        internal static HttpWebRequest Open(string url, string source = null) { return Open(new Uri(url), source); }

        internal static HttpWebRequest Open(Uri uri, string source = null)
        {
            Demand(uri, source);
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(uri);
            request.AllowAutoRedirect = false;
            if (Local(uri)) request.Proxy = null;
            sent.Add(request, new Sent { Source = source });
            return request;
        }

        private static string Source(HttpWebRequest request)
        {
            Sent one;
            return sent.TryGetValue(request, out one) ? one.Source : null;
        }

        private static void Track(HttpWebRequest request)
        {
            if (Local(request.RequestUri)) return;
            Sent one = sent.GetValue(request, delegate(HttpWebRequest key) { return new Sent(); });
            lock (gate)
            {
                if (one.Started) return;
                one.Started = true;
                opened.RemoveAll(delegate(WeakReference old) { return !old.IsAlive; });
                opened.Add(new WeakReference(request));
            }
        }

        internal static Stream Stream(HttpWebRequest request)
        {
            Track(request);
            Demand(request.RequestUri, Source(request));
            request.AllowAutoRedirect = false;
            return request.GetRequestStream();
        }

        internal static HttpWebResponse Response(HttpWebRequest request, string source = null, bool redirects = true)
        {
            source = source ?? Source(request);
            Sent saved = sent.GetValue(request, delegate(HttpWebRequest key) { return new Sent(); });
            saved.Source = source;
            for (int count = 0; ; count++)
            {
                Track(request);
                Demand(request.RequestUri, source);
                request.AllowAutoRedirect = false;
                HttpWebResponse response;
                try { response = (HttpWebResponse)request.GetResponse(); }
                catch (WebException) { Demand(request.RequestUri, source); throw; }
                int code = (int)response.StatusCode;
                if (!redirects || code != 301 && code != 302 && code != 303 && code != 307 && code != 308 || request.Method != "GET" && request.Method != "HEAD") return response;
                Uri next;
                string location = response.Headers["Location"];
                bool valid = count < 5 && Uri.TryCreate(request.RequestUri, location, out next);
                response.Close();
                if (!valid) throw new WebException("The address moved too many times or sent no address.");
                next = new Uri(request.RequestUri, location);
                if (next.UserInfo.Length != 0 || next.Scheme != "https" && !(next.Scheme == "http" && request.RequestUri.Scheme == "http")) throw new WebException("The address moved to an unsafe address.");
                HttpWebRequest follow = Open(next, source);
                follow.Method = request.Method; follow.Timeout = request.Timeout; follow.ReadWriteTimeout = request.ReadWriteTimeout;
                follow.UserAgent = request.UserAgent; follow.Accept = request.Accept;
                if (!Local(next)) follow.Proxy = request.Proxy;
                follow.AutomaticDecompression = request.AutomaticDecompression;
                bool same = request.RequestUri.GetLeftPart(UriPartial.Authority) == next.GetLeftPart(UriPartial.Authority);
                foreach (string key in request.Headers.AllKeys)
                {
                    if (WebHeaderCollection.IsRestricted(key)) continue;
                    if (same || key.Equals("Accept-Language", StringComparison.OrdinalIgnoreCase)) follow.Headers[key] = request.Headers[key];
                }
                Match range = Regex.Match(request.Headers["Range"] ?? "", @"\Abytes=(\d+)-(\d*)\z");
                if (range.Success)
                {
                    long start = long.Parse(range.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                    if (range.Groups[2].Length == 0) follow.AddRange(start);
                    else follow.AddRange(start, long.Parse(range.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture));
                }
                if (same) follow.CookieContainer = request.CookieContainer;
                request = follow;
            }
        }

        internal static string Smoke(Action menu = null)
        {
            Func<NetPrefs> wasRead = read;
            Action wasSave = save, wasOffline = offline;
            long wasAt = offlineAt;
            Dictionary<string, List<string>> wasHosts;
            lock (gate) { wasHosts = new Dictionary<string, List<string>>(hosts); hosts.Clear(); }
            NetPrefs prefs = new NetPrefs();
            int notices = 0;
            try
            {
                offlineAt = -1;
                Bind(delegate { return prefs; }, null, delegate { notices++; });
                HashSet<string> ids = new HashSet<string>();
                foreach (NetPlace place in Places)
                {
                    if (string.IsNullOrWhiteSpace(place.Id) || !ids.Add(place.Id) || string.IsNullOrWhiteSpace(place.Name) || place.Hosts.Length == 0 || string.IsNullOrWhiteSpace(place.Sends)) throw new Exception("A Privacy place lost its id, name, hosts or help.");
                    foreach (string host in place.Hosts) if (string.IsNullOrWhiteSpace(host)) throw new Exception("A Privacy place has an empty host.");
                }
                foreach (NetPlace group in Groups)
                {
                    if (!ids.Add(group.Id) || string.IsNullOrWhiteSpace(group.Name) || group.Hosts.Length == 0 || string.IsNullOrWhiteSpace(group.Sends)) throw new Exception("A Privacy group lost its details.");
                    Set(group.Id, false);
                    if (Check(new Uri("https://chosen.example/path"), group.Id) != group.Name) throw new Exception("Privacy lost a source group.");
                    try { DemandGroup(group.Id); throw new Exception("Privacy allowed a delegated connection."); }
                    catch (WebException error) { if (error.Message != group.Name + " is off in Privacy.") throw new Exception("Privacy lost its delegated blocked line."); }
                    Set(group.Id, true);
                }
                Set("weather", false);
                try { Open("https://api.open-meteo.com/v1/forecast"); throw new Exception("Privacy allowed weather while off."); }
                catch (WebException error) { if (error.Message != "Weather is off in Privacy." || Brain.Explain(error) != error.Message) throw new Exception("Privacy used the wrong blocked line."); }
                Set("weather", true);
                HttpWebRequest waiting = Open("https://api.open-meteo.com/v1/forecast");
                Set("weather", false);
                try { Stream(waiting); throw new Exception("A prepared upload bypassed Privacy."); }
                catch (WebException error) { if (error.Message != "Weather is off in Privacy.") throw new Exception("A prepared upload lost the blocked line."); }
                try { Response(waiting); throw new Exception("A prepared request bypassed Privacy."); }
                catch (WebException error) { if (error.Message != "Weather is off in Privacy.") throw new Exception("A prepared request lost the blocked line."); }
                Set("codes", false);
                if (Check(new Uri("https://capri-reactions.lachydotmcg.workers.dev/brain/chat")) != "Capri codes" || Check(new Uri("https://capri-reactions.lachydotmcg.workers.dev/mods")) != null || Check(new Uri("https://capri-reactions.lachydotmcg.workers.dev/points")) != null || Check(new Uri("https://capri-reactions.lachydotmcg.workers.dev/max")) != null) throw new Exception("Privacy mixed worker paths.");
                if (Check(new Uri("https://capri-reactions.lachydotmcg.workers.dev/brain/chat"), "mods") != "Capri codes" || Check(new Uri("https://capri-reactions.lachydotmcg.workers.dev/%62rain/chat")) != "Capri codes") throw new Exception("Privacy lost a worker path on a redirected or escaped address.");
                Set("mods", false);
                if (Check(new Uri("https://api.github.com/repos/lachydotmcg/capri-mods/git/trees/HEAD")) != "Mods directory" || Check(new Uri("https://api.github.com/repos/lachydotmcg/capri-desktop/releases/latest")) != null) throw new Exception("Privacy mixed GitHub paths.");
                Offline = true;
                foreach (string local in new[] { "http://localhost:1234/v1", "http://127.0.0.2:1234/v1", "http://[::1]:1234/v1", "http://192.168.1.5/v1", "http://10.0.0.5", "http://172.16.0.5", "http://[fd00::5]", "http://box.lan/v1" })
                    if (Check(new Uri(local), "brain") != null) throw new Exception("Privacy blocked a local address while offline.");
                if (Check(new Uri("https://capriai.app")) != "Offline" || Check(new Uri("https://my-brain.example/v1"), "brain") != "Offline") throw new Exception("Offline missed a built-in or chosen host.");
                foreach (string url in new[] { "https://capriai.app", "https://my-brain.example/v1" })
                    try { Demand(new Uri(url), "brain"); throw new Exception("Offline allowed a request."); }
                    catch (WebException error) { if (error.Message != OfflineLine || Noticed(error) != (notices == 1 && url == "https://capriai.app")) throw new Exception("Offline lost its line or repeated notice."); }
                if (notices != 1 || OfflineDue(offlineAt + TimeSpan.TicksPerMinute * 9) || !OfflineDue(offlineAt + TimeSpan.TicksPerMinute * 10)) throw new Exception("Offline repeated its line too soon.");
                Offline = false;
                prefs.NetOff = null; prefs.NetSeen = null;
                Uri other = new Uri("https://new-address.invalid/private?key=secret");
                Check(other); Check(other);
                if (prefs.NetSeen.Length != 1 || prefs.NetSeen[0] != "new-address.invalid") throw new Exception("Privacy saved an address twice or kept its path.");
                Set("new-address.invalid", false);
                if (Check(other) != "new-address.invalid") throw new Exception("Privacy forgot an Other switch.");
                if (Check(other, "updates") != "new-address.invalid") throw new Exception("A download bypassed its Other switch.");
                Set("updates", false);
                if (Check(new Uri("https://release-assets.githubusercontent.com/pack"), "packs") != null || Hosts("updates") != Shown(Places[0].Hosts)) throw new Exception("Privacy mixed shared download hosts or lost its host notes.");
                Set("voice", false);
                if (Check(new Uri("https://chosen-provider.invalid/tts"), "voice") != "Your voice" || Has(prefs.NetSeen, "chosen-provider.invalid")) throw new Exception("Privacy lost a chosen host's source group.");
                Set("points", false);
                if (!prefs.PointsOff || On("points")) throw new Exception("Privacy did not use PointsOff.");
                Set("points", true);
                if (prefs.PointsOff || !On("points") || On("crashes")) throw new Exception("Privacy lost reward or crash defaults.");
                prefs.Offline = true;
                using (MemoryStream memory = new MemoryStream())
                {
                    System.Runtime.Serialization.Json.DataContractJsonSerializer json = new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(NetPrefs));
                    json.WriteObject(memory, prefs); memory.Position = 0;
                    NetPrefs kept = (NetPrefs)json.ReadObject(memory);
                    if (!kept.Offline || !Has(kept.NetOff, "voice") || !Has(kept.NetSeen, "new-address.invalid")) throw new Exception("Privacy choices did not survive saving.");
                }
                prefs.NetOff = null; prefs.NetSeen = null; prefs.Offline = false;
                if (menu != null) menu();
                return null;
            }
            catch (Exception error) { return error.Message; }
            finally
            {
                lock (gate) { hosts.Clear(); foreach (KeyValuePair<string, List<string>> one in wasHosts) hosts.Add(one.Key, one.Value); offlineAt = wasAt; }
                Bind(wasRead, wasSave, wasOffline);
            }
        }
    }

    // Their connection right now: the links that are up, like Ethernet or Wi-Fi, how a few pings to a public address went, and
    // whether web addresses look up.
    internal sealed class NetUse
    {
        internal List<string> Links = new List<string>();
        internal string Pinged;
        internal int Sent, Lost;
        internal long Fastest, Average;
        internal bool? Names;
    }

    // Reads their connection the way they'd check it themselves, a few pings and a name lookup, without changing anything
    // (Lachy, 3 Nov: "ensure they have the tools they need to perform everything themself").
    internal static class Network
    {
        // Pings the address they gave, or two public ones, the second only when the first never answers, and looks a name up.
        internal static NetUse Read(string address)
        {
            NetUse use = new NetUse();
#if CROSS
            List<string> up = Links();
            if (up == null) return null;
            use.Links.AddRange(up);
#else
            use.Links.AddRange(Links());
#endif
            if (use.Links.Count == 0) return use;
            string asked = (address ?? "").Trim();
            Uri site;
            if (asked.Length > 0 && Uri.TryCreate(asked.Contains("://") ? asked : "http://" + asked, UriKind.Absolute, out site)) asked = site.Host;
            // A name is looked up once, for at most 2.5 seconds, before any ping: a ping to a name looks it up again with no time
            // limit of its own, so a DNS server that stopped answering could hold the check up.
            string named = asked.Length > 0 ? asked : "www.google.com";
            IPAddress[] found = Lookup(named);
            use.Names = found != null && found.Length > 0;
            foreach (string host in asked.Length > 0 ? new[] { asked } : new[] { "1.1.1.1", "8.8.8.8" })
            {
                NetGate.Demand(new UriBuilder("tcp", host).Uri, "network");
                IPAddress target;
                if (!IPAddress.TryParse(host, out target))
                    target = host == named && use.Names == true ? Array.Find(found, one => one.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) ?? found[0] : null;
                use.Pinged = host;
                use.Sent = 0;
                use.Lost = 0;
                long total = 0;
                use.Fastest = 0;
                using (Ping ping = new Ping())
                {
                    // Two lost in a row from the start means nothing's answering there, so it doesn't wait out all four.
                    for (int i = 0; i < 4 && !(i == 2 && use.Lost == 2); i++)
                    {
                        use.Sent++;
                        if (target == null) { use.Lost++; continue; }
                        try
                        {
                            PingReply reply = ping.Send(target, 1000);
                            if (reply == null || reply.Status != IPStatus.Success) { use.Lost++; continue; }
                            total += reply.RoundtripTime;
                            if (use.Fastest == 0 || reply.RoundtripTime < use.Fastest) use.Fastest = reply.RoundtripTime;
                        }
                        catch (Exception) { use.Lost++; }
                    }
                }
                use.Average = use.Sent > use.Lost ? total / (use.Sent - use.Lost) : 0;
                if (use.Lost < use.Sent) break;
            }
            return use;
        }

        // A name's addresses, or null when it doesn't look up within 2.5 seconds.
        private static IPAddress[] Lookup(string name)
        {
            NetGate.Demand(new UriBuilder("tcp", name).Uri, "network");
            Task<IPAddress[]> lookup = Task.Factory.StartNew(delegate { return Dns.GetHostAddresses(name); });
            try { return lookup.Wait(2500) ? lookup.Result : null; }
            catch (Exception) { return null; }
        }

        // The network links that are up, Ethernet or Wi-Fi, never virtual or VPN ones.
        internal static List<string> Links()
        {
#if CROSS
            if (OperatingSystem.IsLinux()) return LinuxLinks(LinkFolder);
#endif
            List<string> links = new List<string>();
            try
            {
                foreach (NetworkInterface link in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (link.OperationalStatus != OperationalStatus.Up) continue;
                    string described = (link.Description + " " + link.Name).ToLowerInvariant();
                    if (described.Contains("virtual") || described.Contains("vpn") || described.Contains("hyper-v") || described.Contains("vmnet") || described.Contains("vmxnet") || described.Contains("virtualbox") || described.Contains("loopback") || described.Contains("bluetooth")) continue;
                    string kind = link.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : link.NetworkInterfaceType == NetworkInterfaceType.Ethernet || link.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet || link.NetworkInterfaceType == NetworkInterfaceType.FastEthernetT ? "Ethernet" : null;
                    if (kind != null && !links.Contains(kind)) links.Add(kind);
                }
            }
            catch (Exception) { }
            return links;
        }
#if CROSS

        internal static string LinkFolder = "/sys/class/net";

        // Linux names every link the same way and calls Wi-Fi Ethernet, so the kernel's own folder says which are hardware:
        // bridges, containers, VPNs and loopback have no device behind them. Null when the folder can't be read, which isn't
        // the same as no links being up.
        internal static List<string> LinuxLinks(string folder)
        {
            List<string> links = new List<string>();
            string[] all;
            try { all = Directory.GetDirectories(folder); }
            catch (Exception) { return null; }
            try
            {
                foreach (string link in all)
                {
                    if (!Directory.Exists(Path.Combine(link, "device"))) continue;
                    string state = Value(link, "operstate");
                    if (state != "up" && !(state == "unknown" && Value(link, "carrier") == "1")) continue;
                    string kind = Directory.Exists(Path.Combine(link, "wireless")) || Directory.Exists(Path.Combine(link, "phy80211")) ? "Wi-Fi" : Value(link, "type") == "1" ? "Ethernet" : null;
                    if (kind != null && !links.Contains(kind)) links.Add(kind);
                }
            }
            catch (Exception) { }
            return links;
        }

        private static string Value(string link, string name)
        {
            try { return File.ReadAllText(Path.Combine(link, name)).Trim(); }
            catch (Exception) { return null; }
        }
#endif
    }
}
