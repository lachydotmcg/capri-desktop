using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // A mini-app (.capri-app) is one HTML page that starts with a capri-app header. It opens in its own box beside her, in
    // WebView2's own processes, and talks to her only through the bridge in AppBridge. Its page may reach the hosts it lists
    // and nothing else. It goes in switched off, she asks before it's on, and again whenever the file changes.
    // Open path: her mod tool -> RunApp -> OpenApp on her window -> OpenBox (AppBox on Windows) -> AppMessage for each message.
    internal sealed class MiniApp
    {
        internal string ToolName;
        internal string Takes = "";
        internal string[] Hosts = new string[0];
        internal int Width = 480, Height = 600;
        internal string Page;
        internal bool Drafted;
    }

    // A mini-app's page and what its box does with it. Mods fills it in; the box only carries strings back and forth.
    internal sealed class AppPage
    {
        internal string Id, Name, Html;
        internal string[] Hosts = new string[0];
        internal int Width = 480, Height = 600;
        internal string DataFolder;
        // Set by her checks: answers for the listed hosts, so no check touches the network.
        internal Func<string, string> Canned;
        internal Action<string> Received;
        internal Action Opened;
        internal Action<string> Broke;
        internal Action<string> Failed;
        internal Action Closed;
    }

    // A mini-app's box as her side sees it. Windows makes one; Mac and Linux have none yet.
    internal interface IAppWindow
    {
        void Post(string json);
        void Shut();
        void Front();
        void Fault(string why);
        void Crash();
    }

    internal sealed partial class Mods
    {
        internal const string AppExtension = ".capri-app";
        internal const int LargestApp = 512 * 1024;
        private const int MostHosts = 5, LargestAppMessage = 64 * 1024, LargestHanded = 32 * 1024, LargestAppStore = 256 * 1024, MostAppSaid = 300;
        private const string DraftsName = "drafts", AppDataName = "app-data";
        private static readonly string[] AppFields = { "format", "id", "name", "version", "author", "description", "takes", "hosts", "width", "height" };
        private static readonly Regex AppHeader = new Regex(@"\A\s*<!--\s*capri-app\b(.*?)-->", RegexOptions.Singleline);
        private static readonly Regex GoodStoreKey = new Regex(@"^[A-Za-z0-9_.-]{1,64}$");
        private static readonly Regex GoodAsk = new Regex(@"^[0-9]{1,9}$");
        // Opens a box for a mini-app's page. Windows sets it; elsewhere it stays null and mini-apps don't open.
        internal static Func<AppPage, IAppWindow> OpenBox;
        // Why a box can't open on this PC, like WebView2 missing, or null when it can.
        internal static Func<string> BoxMissing;
        // Answers for the listed hosts in her checks, so no check touches the network.
        internal static Func<string, string> AppCanned;
        // A line a mini-app has her say: in her bubble only, never to her brain as if they'd said it.
        internal Action<string> AppSays;
        internal TimeSpan SayGap = TimeSpan.FromSeconds(3);
        private volatile Mod[] apps = new Mod[0];
        private readonly Dictionary<string, IAppWindow> openApps = new Dictionary<string, IAppWindow>();
        private readonly Dictionary<string, DateTime> lastSaid = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, Dictionary<string, object>> stores = new Dictionary<string, Dictionary<string, object>>();
        private readonly Dictionary<string, string> unwritten = new Dictionary<string, string>();
        private readonly Dictionary<string, int[]> heardCount = new Dictionary<string, int[]>();
        private const int MostMessagesASecond = 50;
        private string appWeb;

        private string Drafts { get { return Path.Combine(folder, DraftsName); } }

        private string AppWeb { get { return appWeb ?? Path.Combine(Path.GetDirectoryName(folder), "app-web"); } }

        private string AppWebFor(string id) { return Path.Combine(AppWeb, id); }

        private static bool IsPublicHost(string host)
        {
            if (string.IsNullOrEmpty(host) || !GoodHost.IsMatch(host)) return false;
            IPAddress ip;
            if (IPAddress.TryParse(host, out ip)) return false;
            if (host == "localhost" || host.EndsWith(".localhost", StringComparison.Ordinal) || host.EndsWith(".local", StringComparison.Ordinal) || host.EndsWith(".internal", StringComparison.Ordinal)) return false;
            return true;
        }

        private Mod LoadApp(string file, HashSet<string> off, bool draft)
        {
            byte[] bytes = File.ReadAllBytes(file);
            if (bytes.Length > LargestApp) throw new ModException("it's over " + LargestApp / 1024 + " KB.");
            ModFile read = ReadApp(Words(bytes));
            if (!string.Equals(read.Id, Path.GetFileNameWithoutExtension(file), StringComparison.OrdinalIgnoreCase)) throw new ModException("its file name doesn't match its id, " + read.Id + ".");
            read.App.Drafted = draft;
            string hash = HashOf(bytes), approved = null;
            bool known = !draft && Approved().TryGetValue(read.Id, out approved), same = known && approved == hash;
            return new Mod { File = read, Path = file, App = true, Draft = draft, Hash = hash, Changed = known && !same, On = same && !off.Contains(read.Id) };
        }

        internal static ModFile ReadApp(string text)
        {
            string all = (text ?? "").TrimStart('﻿');
            Match header = AppHeader.Match(all);
            if (!header.Success) throw new ModException("A mini-app starts with its header, like <!-- capri-app {\"format\":1,\"id\":\"my-app\",\"name\":\"My app\",\"description\":\"When to open it\"} -->.");
            object parsed;
            try { parsed = HuskJson.Read(header.Groups[1].Value.Trim()); }
            catch (FormatException) { throw new ModException("A mini-app's header isn't valid JSON."); }
            Dictionary<string, object> map = parsed as Dictionary<string, object>;
            if (map == null) throw new ModException("A mini-app's header is one JSON object.");
            foreach (string key in map.Keys)
                if (Array.IndexOf(AppFields, key) < 0) throw new ModException("\"" + key + "\" isn't a mini-app field. A mini-app has " + string.Join(", ", AppFields) + ".");
            ModFile read = new ModFile { WakeNames = new string[0], HeardAs = new string[0], Format = Whole(map, "format"), Id = Field(map, "id"), Name = Field(map, "name"), Version = Field(map, "version"), Author = Field(map, "author"), Description = Field(map, "description") };
            CheckDetails(read);
            if (string.IsNullOrWhiteSpace(read.Description)) throw new ModException("A mini-app needs a description that tells her when to open it.");
            MiniApp app = new MiniApp { ToolName = read.Id.Replace('-', '_'), Takes = (Field(map, "takes") ?? "").Trim(), Page = all.Substring(header.Index + header.Length) };
            if (!GoodToolName.IsMatch(app.ToolName)) throw new ModException("A mini-app's id must start with a letter and be up to 40 characters.");
            if (app.Takes.Length > 150) throw new ModException("A mini-app's takes can be up to 150 characters.");
            app.Hosts = ReadHosts(map);
            app.Width = Sized(map, "width", 480, 240, 1200);
            app.Height = Sized(map, "height", 600, 200, 1000);
            if (app.Page.Trim().Length == 0) throw new ModException("A mini-app needs its page after the header.");
            read.App = app;
            read.Reaches = app.Hosts;
            return read;
        }

        private static string[] ReadHosts(Dictionary<string, object> map)
        {
            object value = HuskJson.Get(map, "hosts");
            if (value == null) return new string[0];
            List<object> listed = value as List<object>;
            if (listed == null || listed.Count > MostHosts) throw new ModException("A mini-app's hosts is a list of up to " + MostHosts + " host names its page may reach, like [\"lichess.org\"].");
            List<string> hosts = new List<string>();
            foreach (object item in listed)
            {
                string host = (item as string ?? "").Trim().ToLowerInvariant();
                if (!IsPublicHost(host)) throw new ModException("\"" + item + "\" isn't a host name. Write a public host name, like api.example.com.");
                if (!hosts.Contains(host)) hosts.Add(host);
            }
            return hosts.ToArray();
        }

        private static int Sized(Dictionary<string, object> map, string key, int usual, int least, int most)
        {
            if (HuskJson.Get(map, key) == null) return usual;
            int size = Whole(map, key);
            if (size < least || size > most) throw new ModException("A mini-app's " + key + " is a whole number from " + least + " to " + most + ".");
            return size;
        }

        private Mod ImportApp(string file, HashSet<string> keepOff)
        {
            byte[] bytes;
            try
            {
                if (new FileInfo(file).Length > LargestApp) throw new ModException("That mini-app is too big. The limit is " + LargestApp / 1024 + " KB.");
                bytes = File.ReadAllBytes(file);
            }
            catch (IOException error) { throw new ModException("Couldn't read that file: " + error.Message); }
            catch (UnauthorizedAccessException error) { throw new ModException("Couldn't read that file: " + error.Message); }
            ModFile read = ReadApp(Words(bytes));
            if (TakenByOther(read.Id, AppExtension)) throw new ModException("Another mod already uses the id " + read.Id + ".");
            offThisRun.Remove(read.Id);
            string home = Path.Combine(folder, read.Id + AppExtension);
            try
            {
                Directory.CreateDirectory(folder);
                string writing = home + ".new";
                File.WriteAllBytes(writing, bytes);
                if (File.Exists(home)) File.Delete(home);
                File.Move(writing, home);
                ShutApp(read.Id);
            }
            catch (IOException error) { throw new ModException("Couldn't save that mini-app: " + error.Message); }
            catch (UnauthorizedAccessException error) { throw new ModException("Couldn't save that mini-app: " + error.Message); }
            Load();
            return All.Find(mod => mod.File.Id == read.Id);
        }

        private bool SetApp(Mod mod, bool on, Func<ModFile, string, bool> ask)
        {
            HashSet<string> off = Off();
            if (!on)
            {
                ShutApp(mod.File.Id);
                if (off.Add(mod.File.Id)) WriteOff(off);
                mod.On = false;
                Apply();
                return true;
            }
            byte[] bytes = File.ReadAllBytes(mod.Path);
            if (bytes.Length > LargestApp) throw new ModException("That mini-app is over " + LargestApp / 1024 + " KB.");
            ModFile read = ReadApp(Words(bytes));
            if (!string.Equals(read.Id, mod.File.Id, StringComparison.OrdinalIgnoreCase))
                throw new ModException("That mini-app's id changed on disk from " + mod.File.Id + " to " + read.Id + ".");
            read.App.Drafted = mod.Draft;
            string hash = HashOf(bytes), approved = null;
            bool same = !mod.Draft && Approved().TryGetValue(mod.File.Id, out approved) && approved == hash;
            if (!same && !ask(read, hash)) return false;
            if (mod.Draft) Promote(mod, read, bytes);
            if (!same) Approve(mod.File.Id, hash);
            if (off.Remove(mod.File.Id)) WriteOff(off);
            Forgive(mod.File.Id);
            mod.File = read;
            mod.Hash = hash;
            mod.Changed = false;
            mod.On = true;
            Apply();
            return true;
        }

        // A draft she wrote moves into the mods folder once it's approved: exactly the bytes they were shown.
        private void Promote(Mod mod, ModFile read, byte[] bytes)
        {
            foreach (string kind in new[] { Extension, CodeExtension, SkinExtension, SkillExtension, ToolExtension, AppExtension })
                if (File.Exists(Path.Combine(folder, read.Id + kind))) throw new ModException("Another mod already uses the id " + read.Id + ". Remove it first.");
            string home = Path.Combine(folder, read.Id + AppExtension), writing = home + ".new";
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(writing, bytes);
            File.Move(writing, home);
            File.Delete(mod.Path);
            mod.Path = home;
            mod.Draft = false;
            read.App.Drafted = false;
        }

        // What her box says before a mini-app can be on: where it can reach, what it can and can't do.
        internal static string AppConsent(ModFile mod, string hash)
        {
            string hosts = "";
            foreach (string host in mod.App.Hosts) hosts += "\n- " + host;
            return mod.Name + (string.IsNullOrEmpty(mod.Version) ? "" : " v" + mod.Version) + (string.IsNullOrEmpty(mod.Author) ? "" : ", which says it's by " + mod.Author) + ", is a mini-app."
                + (mod.App.Drafted ? " She wrote it for you, so read it in her mods\\drafts folder before you say yes." : "") + "\n\n"
                + "It opens in its own box beside her, in Microsoft Edge WebView2, apart from Capri.\n\n"
                + (hosts.Length == 0 ? "Its page can't load or send anything over the internet." : "Its page can load from and send to these sites, and no others:" + hosts) + "\n\n"
                + "It can put a line in her bubble, keep its own notes and read text she hands it. It can't see your files, your chats, her memory or your other apps.\n\n"
                + "File fingerprint (SHA-256):\n" + hash + "\n\nTurn it on?";
        }

        // Her tools for the mini-apps that are on, the same shape as tool mods: name, what it does, what its text is for.
        internal string[][] AppTools()
        {
            if (OpenBox == null) return new string[0][];
            Mod[] on = apps;
            string[][] tools = new string[on.Length][];
            for (int i = 0; i < on.Length; i++)
            {
                MiniApp app = on[i].File.App;
                string description = ("Opens their mini-app " + on[i].File.Name + " in its own box: " + on[i].File.Description.Trim());
                tools[i] = new[] { app.ToolName, description.Length > 300 ? description.Substring(0, 300) : description, app.Takes };
            }
            return tools;
        }

        // Opens a mini-app by its tool name from a brain's thread, or gives back null when no mini-app that's on has that name.
        internal string RunApp(string name, string text)
        {
            Mod mod = Array.Find(apps, one => one.File.App.ToolName == name);
            if (mod == null) return null;
            if (OpenBox == null) return "Mini-apps open on Windows for now.";
            Func<string> missing = BoxMissing;
            string why = missing == null ? null : missing();
            if (why != null) return mod.File.Name + " can't open: " + why;
            string handed = (text ?? "").Trim();
            if (handed.Length > LargestHanded) return "That's too much to hand " + mod.File.Name + ". Keep it under " + LargestHanded / 1024 + " KB.";
            if (mod.File.App.Hosts.Length > 0 && Brain.HoldsSecret(handed))
                return "I won't hand that to " + mod.File.Name + " because " + ModFloor.CarriesKey + ".";
            Action<Action> post = OnWindow;
            if (post == null) OpenApp(mod, handed);
            else post(delegate { OpenApp(mod, handed); });
            return "Opened " + mod.File.Name + " in its own box beside them" + (handed.Length > 0 ? ", with what you handed it." : ".");
        }

        // On her window's thread: opens the mini-app's box, or brings it up and hands it the text if it's already open.
        internal void OpenApp(Mod mod, string handed)
        {
            string id = mod.File.Id;
            IAppWindow open;
            if (openApps.TryGetValue(id, out open))
            {
                open.Front();
                if (handed.Length > 0) open.Post(Message("message", handed));
                return;
            }
            Func<AppPage, IAppWindow> make = OpenBox;
            if (make == null || mod.File.App == null) return;
            MiniApp app = mod.File.App;
            bool broke = false;
            IAppWindow window = null;
            AppPage page = new AppPage { Id = id, Name = mod.File.Name, Html = Wrapped(app), Hosts = app.Hosts, Width = app.Width, Height = app.Height, DataFolder = AppWebFor(id), Canned = AppCanned };
            page.Received = delegate(string json) { if (window != null) AppMessage(mod, window, json); };
            page.Opened = delegate
            {
                MarkStarting(id, false);
                if (handed.Length > 0 && window != null) window.Post(Message("message", handed));
            };
            page.Broke = delegate(string why)
            {
                broke = true;
                MarkStarting(id, false);
                Tell(AppStruck(mod, why));
            };
            page.Failed = delegate(string why)
            {
                MarkStarting(id, false);
                Tell(mod.File.Name + " couldn't open: " + why);
            };
            page.Closed = delegate
            {
                MarkStarting(id, false);
                IAppWindow known;
                if (openApps.TryGetValue(id, out known) && known == window) openApps.Remove(id);
                if (!broke) Forgive(id);
            };
            MarkStarting(id, true);
            window = make(page);
            if (window != null) openApps[id] = window;
        }

        private void ShutApp(string id)
        {
            IAppWindow open;
            if (openApps.TryGetValue(id, out open)) open.Shut();
        }

        private void Tell(string line)
        {
            Action<string> says = AppSays;
            if (says != null) says(line);
        }

        private string AppStruck(Mod mod, string why)
        {
            if (!Strike(mod, why)) return mod.File.Name + " broke: " + why + ". Only its box closed.";
            return mod.File.Name + " broke " + StrikesToOff + " times in a row (" + why + "), so I switched it off. Turn it back on in Mods once it's fixed.";
        }

        // One message from a mini-app's page. Anything it doesn't know or that's too big is dropped.
        private void AppMessage(Mod mod, IAppWindow window, string json)
        {
            if (json == null || json.Length > LargestAppMessage || Flooding(mod.File.Id)) return;
            Dictionary<string, object> map;
            try { map = HuskJson.Read(json) as Dictionary<string, object>; }
            catch (FormatException) { return; }
            if (map == null) return;
            string id = mod.File.Id;
            switch (HuskJson.Get(map, "type") as string)
            {
                case "say":
                    AppSaid(id, HuskJson.Get(map, "text") as string);
                    return;
                case "save":
                    SaveFor(id, HuskJson.Get(map, "key") as string, HuskJson.Get(map, "value") as string);
                    return;
                case "load":
                    HuskNumber ask = HuskJson.Get(map, "ask") as HuskNumber;
                    string key = HuskJson.Get(map, "key") as string;
                    if (ask == null || !GoodAsk.IsMatch(ask.Text)) return;
                    window.Post("{\"type\":\"loaded\",\"ask\":" + ask.Text + ",\"value\":" + HuskJson.Write(LoadFor(id, key)) + "}");
                    return;
                case "close":
                    window.Shut();
                    return;
                case "error":
                    string what = HuskJson.Get(map, "text") as string ?? "";
                    window.Fault("its page hit an error it didn't catch: " + ModsShared.Clean(what, 200));
                    return;
            }
        }

        private void AppSaid(string id, string text)
        {
            string line = ModsShared.Clean(text ?? "", MostAppSaid);
            if (line.Length == 0) return;
            DateTime now = DateTime.UtcNow, last;
            lock (lastSaid)
            {
                if (lastSaid.TryGetValue(id, out last) && now - last < SayGap) return;
                lastSaid[id] = now;
            }
            Tell(line);
        }

        // A page that sends more than this many messages a second has the rest dropped, so it can't keep her window busy.
        private bool Flooding(string id)
        {
            int second = Environment.TickCount / 1000;
            int[] count;
            if (!heardCount.TryGetValue(id, out count)) heardCount[id] = count = new int[2];
            if (count[0] != second) { count[0] = second; count[1] = 0; }
            return ++count[1] > MostMessagesASecond;
        }

        private string StoreFile(string id) { return Path.Combine(folder, AppDataName, id + ".json"); }

        // An app's notes are read from disk once and kept; saves are written on another thread, newest first.
        private Dictionary<string, object> StoreOf(string id)
        {
            Dictionary<string, object> store;
            if (stores.TryGetValue(id, out store)) return store;
            store = new Dictionary<string, object>();
            try
            {
                string file = StoreFile(id);
                if (File.Exists(file) && new FileInfo(file).Length <= LargestAppStore) store = HuskJson.Read(File.ReadAllText(file)) as Dictionary<string, object> ?? store;
            }
            catch (FormatException) { }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            stores[id] = store;
            return store;
        }

        private string LoadFor(string id, string key)
        {
            if (key == null || !GoodStoreKey.IsMatch(key)) return null;
            object value;
            return StoreOf(id).TryGetValue(key, out value) ? value as string : null;
        }

        private void SaveFor(string id, string key, string value)
        {
            if (key == null || !GoodStoreKey.IsMatch(key)) return;
            if (value != null && value.Length > LargestAppStore) return;
            Dictionary<string, object> store = StoreOf(id);
            object was;
            bool had = store.TryGetValue(key, out was);
            if (value == null) store.Remove(key);
            else store[key] = value;
            string text = HuskJson.Write(store);
            if (text.Length > LargestAppStore)
            {
                if (had) store[key] = was; else store.Remove(key);
                Brain.Log("mini-app " + id, -1, "its notes would be over " + LargestAppStore / 1024 + " KB, so that save was dropped");
                return;
            }
            bool queued;
            lock (unwritten) { queued = unwritten.ContainsKey(id); unwritten[id] = text; }
            if (!queued) System.Threading.ThreadPool.QueueUserWorkItem(delegate { WriteStore(id); });
        }

        private void WriteStore(string id)
        {
            lock (stores)
            {
                string text;
                lock (unwritten)
                {
                    if (!unwritten.TryGetValue(id, out text)) return;
                    unwritten.Remove(id);
                }
                try
                {
                    string file = StoreFile(id), writing = file + ".new";
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    File.WriteAllText(writing, text, new UTF8Encoding(false));
                    if (File.Exists(file)) File.Delete(file);
                    File.Move(writing, file);
                }
                catch (IOException error) { Brain.Log("mini-app " + id, -1, error.Message); }
                catch (UnauthorizedAccessException error) { Brain.Log("mini-app " + id, -1, error.Message); }
            }
        }

        // Waits for any notes still being written, for her checks and before an app's notes are deleted.
        private void FlushStores()
        {
            lock (stores)
            {
                List<string> waiting;
                lock (unwritten) waiting = new List<string>(unwritten.Keys);
                foreach (string id in waiting) WriteStore(id);
            }
        }

        private void RemoveApp(Mod mod)
        {
            ShutApp(mod.File.Id);
            FlushStores();
            stores.Remove(mod.File.Id);
            try { lock (stores) if (File.Exists(StoreFile(mod.File.Id))) File.Delete(StoreFile(mod.File.Id)); }
            catch (IOException error) { Brain.Log("mods", -1, error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
            try
            {
                string web = AppWebFor(mod.File.Id);
                if (Directory.Exists(web)) Directory.Delete(web, true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static string Message(string type, string text)
        {
            Dictionary<string, object> message = new Dictionary<string, object>();
            message["type"] = type;
            message["text"] = text;
            return HuskJson.Write(message);
        }

        // The page as its box loads it: Capri's rules for where it may reach come first, before any of the app's own markup.
        internal static string Wrapped(MiniApp app)
        {
            return "<!DOCTYPE html><html><head><meta http-equiv=\"Content-Security-Policy\" content=\"" + AppPolicy(app.Hosts) + "\"><meta charset=\"utf-8\">\n" + app.Page;
        }

        internal static string AppPolicy(string[] hosts)
        {
            string listed = "";
            foreach (string host in hosts) listed += " https://" + host;
            return "default-src 'none'; script-src 'unsafe-inline' blob:; style-src 'unsafe-inline'; img-src data: blob:" + listed + "; media-src data: blob:" + listed
                + "; font-src data:" + listed + "; connect-src " + (listed.Length == 0 ? "'none'" : listed.Trim()) + "; worker-src blob:; child-src blob:; frame-src 'none'; form-action 'none'; base-uri 'none'; object-src 'none'; manifest-src 'none'";
        }

        // Whether a mini-app's page may fetch this address: its own data and blobs, and https to the hosts it lists.
        internal static bool AppMayReach(string uri, string[] hosts)
        {
            if (string.IsNullOrEmpty(uri)) return false;
            if (uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("blob:", StringComparison.OrdinalIgnoreCase) || uri == "about:blank") return true;
            Uri address;
            if (!Uri.TryCreate(uri, UriKind.Absolute, out address) || address.Scheme != Uri.UriSchemeHttps || !address.IsDefaultPort || address.UserInfo.Length > 0) return false;
            string host = address.Host.ToLowerInvariant();
            return IsPublicHost(host) && Array.IndexOf(hosts ?? new string[0], host) >= 0;
        }

        // Runs before any of the app's own script: window.capri, the only way its page talks to her, and WebRTC taken away,
        // since the address rules can't see it.
        internal const string AppBridge = @"(function () {
  ['RTCPeerConnection', 'webkitRTCPeerConnection', 'RTCDataChannel', 'RTCSessionDescription', 'RTCIceCandidate'].forEach(function (name) {
    try { Object.defineProperty(window, name, { value: undefined, writable: false, configurable: false }); } catch (e) { }
  });
  ['contentWindow', 'contentDocument'].forEach(function (name) {
    try { Object.defineProperty(HTMLIFrameElement.prototype, name, { get: function () { return null; }, configurable: false }); } catch (e) { }
  });
  if (window.capri) return;
  var view = window.chrome && window.chrome.webview;
  if (!view) return;
  var heard = [], waiting = {}, next = 1;
  function send(message) { try { view.postMessage(message); } catch (e) { } }
  view.addEventListener('message', function (event) {
    var message = event.data;
    if (!message || typeof message !== 'object') return;
    if (message.type === 'loaded' && waiting[message.ask]) {
      var done = waiting[message.ask], value = null;
      delete waiting[message.ask];
      try { value = message.value == null ? null : JSON.parse(message.value); } catch (e) { }
      done(value);
      return;
    }
    if (message.type === 'message') heard.slice().forEach(function (hear) { hear(String(message.text)); });
  });
  window.addEventListener('error', function (event) {
    if (!(event instanceof ErrorEvent)) return;
    send({ type: 'error', text: String(event.message || 'an error').slice(0, 300) });
  });
  var capri = {
    say: function (text) { send({ type: 'say', text: String(text).slice(0, 1000) }); },
    save: function (key, value) { send({ type: 'save', key: String(key), value: value === undefined ? null : JSON.stringify(value) }); },
    load: function (key) { return new Promise(function (resolve) { var ask = next++; waiting[ask] = resolve; send({ type: 'load', key: String(key), ask: ask }); }); },
    close: function () { send({ type: 'close' }); },
    onMessage: function (hear) { if (typeof hear === 'function') heard.push(hear); }
  };
  Object.defineProperty(window, 'capri', { value: Object.freeze(capri), writable: false, configurable: false });
})();";

        // She drafts a mini-app into mods\drafts. Nothing there runs: they read it in Mods and turn it on, which shows the same
        // box as any mini-app and moves exactly what they approved into the mods folder.
        internal string MakeApp(string text)
        {
            string page = (text ?? "").Trim();
            if (page.Length > LargestApp / 2) return "That mini-app is too big. Keep it under " + LargestApp / 2 / 1024 + " KB.";
            ModFile read;
            try { read = ReadApp(page); }
            catch (ModException error) { return "That mini-app isn't right yet: " + error.Message + " Fix it and call make_app again."; }
            if (TakenByOther(read.Id, null)) return "There's already a mod or draft with the id " + read.Id + ". Pick another id, or ask them to remove that one first.";
            string home = Path.Combine(Drafts, read.Id + AppExtension);
            try
            {
                Directory.CreateDirectory(Drafts);
                string writing = home + ".new";
                File.WriteAllText(writing, page, new UTF8Encoding(false));
                File.Move(writing, home);
            }
            catch (IOException error) { return "Couldn't save that mini-app: " + error.Message; }
            catch (UnauthorizedAccessException error) { return "Couldn't save that mini-app: " + error.Message; }
            Action<Action> post = OnWindow;
            if (post != null) post(Load); else Load();
            return "Saved " + read.Name + " as a draft in their Mods. Nothing in it runs until they open Mods, read it and turn it on. "
                + (read.App.Hosts.Length == 0 ? "It doesn't reach the internet." : "It asks to reach " + Listed(read.App.Hosts) + ".")
                + " Once it's on, you can open it as " + read.App.ToolName + ".";
        }
    }
}
