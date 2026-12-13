#if EXPERIMENTAL_MINI_APPS
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CapriDesktop
{
    internal sealed partial class Mods
    {
        private const string SmokeAppScript = @"
capri.onMessage(function (text) { if (text === 'throw') throw new Error('smoke break'); });
capri.onMessage(async function (text) {
  if (text === 'throw') return;
  var out = { text: text };
  try { out.listed = await (await fetch('https://127.0.0.1:1/hello')).text(); } catch (e) { out.listed = 'blocked'; }
  try { out.other = await (await fetch('https://127.0.0.1:2/x')).text(); } catch (e) { out.other = 'blocked'; }
  out.socket = await new Promise(function (done) {
    try { var socket = new WebSocket('wss://127.0.0.1:1/'); socket.onopen = function () { done('open'); }; socket.onerror = function () { done('blocked'); }; }
    catch (e) { done('blocked'); }
    setTimeout(function () { done('timeout'); }, 3000);
  });
  out.rtc = typeof window.RTCPeerConnection;
  out.frame = (function () { try { var frame = document.createElement('iframe'); document.body.appendChild(frame); var inner = frame.contentWindow || window[0]; return inner ? typeof inner.RTCPeerConnection : 'none'; } catch (e) { return 'blocked'; } })();
  out.download = (function () { try { var link = document.createElement('a'); link.href = URL.createObjectURL(new Blob(['x'])); link.download = 'smoke.exe'; document.body.appendChild(link); link.click(); return 'clicked'; } catch (e) { return 'blocked'; } })();
  out.worker = await new Promise(function (done) {
    try {
      var worker = new Worker(URL.createObjectURL(new Blob(['postMessage(6*7)'], { type: 'text/javascript' })));
      worker.onmessage = function (e) { done(String(e.data)); };
      worker.onerror = function (e) { e.preventDefault(); done('error'); };
    } catch (e) { done('refused'); }
    setTimeout(function () { done('timeout'); }, 3000);
  });
  capri.save('best', { n: 2 });
  var notes = await capri.load('best');
  out.notes = notes ? String(notes.n) : 'none';
  try { location.href = 'https://127.0.0.1:1/away'; } catch (e) { }
  await new Promise(function (done) { setTimeout(done, 700); });
  out.stayed = document.getElementById('here') ? 'yes' : 'no';
  capri.say('report ' + JSON.stringify(out));
});";

        // A mini-app's box for the checks that don't open a real one.
        private sealed class CheckedWindow : IAppWindow
        {
            internal readonly List<string> Posted = new List<string>();
            internal bool Shut, Faulted;
            public void Post(string json) { Posted.Add(json); }
            void IAppWindow.Shut() { Shut = true; }
            public void Front() { }
            public void Fault(string why) { Faulted = true; }
            public void Crash() { }
            public void Preview(string path, Action<bool> finished) { finished(false); }
        }

        internal void CheckApps(List<string> checks, string output, Func<Func<bool>, int, bool> wait)
        {
            Action<Action> windowWas = OnWindow;
            Action<string> saysWas = AppSays;
            Func<AppPage, IAppWindow> live = OpenBox;
            if (live == null) OpenBox = delegate { return new CheckedWindow(); };
            TimeSpan gapWas = SayGap;
            List<string> said = new List<string>();
            int asked = 0;
            bool answer = true;
            Func<ModFile, string, bool> ask = delegate { asked++; return answer; };
            OnWindow = null;
            AppSays = delegate(string line) { lock (said) said.Add(line); };
            appWeb = Path.Combine(output, "app-web");
            try
            {
                foreach (Mod old in All.ToArray()) Remove(old);
                string header = "<!-- capri-app {\"format\":1,\"id\":\"smoke-app\",\"name\":\"Smoke app\",\"description\":\"A mini-app for her checks.\",\"takes\":\"Any text\",\"hosts\":[\"api.example.com\"],\"width\":360,\"height\":300} -->";
                string page = header + "\n<!DOCTYPE html><html><body><p id=\"here\">hi</p><script>" + SmokeAppScript + "</script></body></html>";
                string[,] broken =
                {
                    { "<!DOCTYPE html><p>no header</p>", "starts with its header" },
                    { page.Replace("\"hosts\":[\"api.example.com\"]", "\"hosts\":[\"https://api.example.com\"]"), "isn't a host name" },
                    { page.Replace("\"width\":360", "\"width\":5000"), "width is a whole number" },
                    { page.Replace("\"takes\"", "\"secret\":1,\"takes\""), "isn't a mini-app field" },
                    { page.Replace(",\"description\":\"A mini-app for her checks.\"", ""), "needs a description" },
                    { header, "needs its page" },
                    { page.Replace("\"hosts\":[\"api.example.com\"]", "\"hosts\":[\"a.com\",\"b.com\",\"c.com\",\"d.com\",\"e.com\",\"f.com\"]"), "up to 5 host names" }
                };
                for (int i = 0; i < broken.GetLength(0); i++)
                {
                    try { ReadApp(broken[i, 0]); }
                    catch (ModException error)
                    {
                        if (error.Message.IndexOf(broken[i, 1], StringComparison.Ordinal) < 0) throw new Exception("A broken mini-app gave the wrong reason: " + error.Message);
                        continue;
                    }
                    throw new Exception("A broken mini-app was accepted: " + broken[i, 1]);
                }
                ModFile good = ReadApp(page);
                if (good.App.ToolName != "smoke_app" || good.App.Hosts.Length != 1 || good.App.Hosts[0] != "api.example.com" || good.App.Width != 360 || good.App.Height != 300 || good.App.Page.IndexOf("id=\"here\"", StringComparison.Ordinal) < 0)
                    throw new Exception("A good mini-app was read wrong.");
                checks.Add("PASS mini-apps: a page without its header, a host written as an address, a size out of range, an unknown field, no description, no page or too many hosts is refused with the reason");

                string file = Path.Combine(output, "smoke-app" + AppExtension);
                File.WriteAllText(file, page);
                Mod mod = Import(file, ask);
                if (mod == null || !mod.App || mod.On || mod.Changed || asked != 0 || apps.Length != 0) throw new Exception("A mini-app went in switched on, or asked before it was turned on.");
                RefusesMiniApp("empty hosts list", delegate { Set(mod, true, ask); });
                page = page.Replace("\"hosts\":[\"api.example.com\"]", "\"hosts\":[]");
                File.WriteAllText(file, page);
                mod = Import(file, ask);
                answer = false;
                if (Set(mod, true, ask) || asked != 1 || mod.On) throw new Exception("A mini-app went on without a yes.");
                string consent = Consent(mod.File, mod.Hash);
                if (!consent.Contains("private WebView2 profile") || !consent.Contains("the browser can still make some connections"))
                    throw new Exception("A mini-app's consent didn't explain the limits of browser isolation.");
                answer = true;
                if (!Set(mod, true, ask) || asked != 2 || !mod.On || apps.Length != 1) throw new Exception("A mini-app didn't go on after a yes.");
                Load();
                mod = All.Find(one => one.File.Id == "smoke-app");
                if (!mod.On || mod.Changed) throw new Exception("An approved mini-app came back off after a reload.");
                File.WriteAllText(mod.Path, page.Replace(">hi<", ">hello<"));
                Load();
                mod = All.Find(one => one.File.Id == "smoke-app");
                if (mod.On || !mod.Changed) throw new Exception("An edited mini-app stayed on without asking.");
                answer = false;
                if (Set(mod, true, ask) || asked != 3 || mod.On) throw new Exception("An edited mini-app went on without a yes.");
                answer = true;
                File.WriteAllText(mod.Path, page);
                if (!Set(mod, true, ask) || asked != 3 || !mod.On) throw new Exception("A mini-app put back as it was approved asked again or stayed off.");
                checks.Add("PASS mini-apps start off, explain browser limits, refuse network declarations, and require new approval after edits");

                Mod queued = mod;
                Load();
                mod = All.Find(one => one.File.Id == "smoke-app");
                if (!queued.On || !Set(mod, false, ask)) throw new Exception("Couldn't set up a stale approved launch.");
                Func<AppPage, IAppWindow> open = OpenBox;
                OpenBox = delegate { throw new Exception("A queued mini-app opened after approval was withdrawn."); };
                try { OpenApp(queued, "discard this queued message"); }
                finally { OpenBox = open; }
                if (!Set(mod, true, ask)) throw new Exception("Couldn't restore the approved mini-app for the remaining checks.");
                checks.Add("PASS queued launches honor the current approval even after Mods reloads its entries");

                string policy = AppPolicy();
                if (!policy.Contains("default-src 'none'") || !policy.Contains("connect-src 'none'") ||
                    !policy.Contains("worker-src 'none'") || !policy.Contains("frame-src 'none'") ||
                    !policy.Contains("sandbox allow-scripts") || policy.Contains("unsafe-eval"))
                    throw new Exception("A mini-app's response policy didn't block extra browsing capabilities.");
                checks.Add("PASS mini-apps require an offline page policy with no frames, workers or external requests");

                CheckedWindow fake = new CheckedWindow();
                SayGap = TimeSpan.FromSeconds(30);
                AppMessage(mod, fake, "{\"type\":\"say\",\"text\":\"  hello there  \"}");
                AppMessage(mod, fake, "{\"type\":\"say\",\"text\":\"again\"}");
                if (said.Count != 1 || said[0] != "hello there") throw new Exception("A mini-app's lines didn't reach her bubble once each few seconds: " + string.Join(" | ", said.ToArray()));
                AppMessage(mod, fake, "{\"type\":\"save\",\"key\":\"best\",\"value\":\"{\\\"n\\\":2}\"}");
                AppMessage(mod, fake, "{\"type\":\"save\",\"key\":\"../escape\",\"value\":\"1\"}");
                AppMessage(mod, fake, "{\"type\":\"load\",\"key\":\"best\",\"ask\":7}");
                AppMessage(mod, fake, "{\"type\":\"load\",\"key\":\"../escape\",\"ask\":8}");
                if (fake.Posted.Count != 2 || fake.Posted[0] != "{\"type\":\"loaded\",\"ask\":7,\"value\":\"{\\\"n\\\":2}\"}" || fake.Posted[1] != "{\"type\":\"loaded\",\"ask\":8,\"value\":null}") throw new Exception("A mini-app's notes didn't come back: " + string.Join(" | ", fake.Posted.ToArray()));
                FlushStores();
                if (Directory.GetFiles(Path.Combine(folder, AppDataName)).Length != 1) throw new Exception("A mini-app's notes went somewhere other than its own file.");
                AppMessage(mod, fake, "{\"type\":\"run\",\"text\":\"calc.exe\"}");
                AppMessage(mod, fake, "{\"type\":\"say\",\"text\":\"" + new string('x', LargestAppMessage) + "\"}");
                AppMessage(mod, fake, "not json");
                if (fake.Shut || fake.Faulted || fake.Posted.Count != 2 || said.Count != 1) throw new Exception("A mini-app's unknown, oversized or broken message did something.");
                AppMessage(mod, fake, "{\"type\":\"close\"}");
                AppMessage(mod, fake, "{\"type\":\"error\",\"text\":\"x is undefined\"}");
                if (!fake.Shut || !fake.Faulted) throw new Exception("A mini-app's close or uncaught error didn't reach its box.");
                checks.Add("PASS mini-apps: the bridge puts its line in her bubble at most every few seconds, keeps notes under safe keys in its own file and hands them back, closes on close, breaks on an uncaught error, and drops anything else, anything broken or anything too big");

                string drafting = page.Replace("smoke-app", "smoke-drafted").Replace("Smoke app", "Smoke drafted");
                string made = Hands.MakeApp != null ? Hands.Do("make_app", new ToolArguments { Text = drafting }) : MakeApp(drafting);
                Mod drafted = All.Find(one => one.File.Id == "smoke-drafted");
                if (!made.StartsWith("Saved", StringComparison.Ordinal) || drafted == null || !drafted.Draft || drafted.On || drafted.Changed || !File.Exists(Path.Combine(Drafts, "smoke-drafted" + AppExtension)) || File.Exists(Path.Combine(folder, "smoke-drafted" + AppExtension)) || Array.Exists(apps, one => one.File.Id == "smoke-drafted"))
                    throw new Exception("A mini-app she made wasn't saved as a draft that's off: " + made);
                if (!MakeApp(drafting).StartsWith("There's already", StringComparison.Ordinal) || !MakeApp(drafting.Replace("smoke-drafted", "smoke-app")).StartsWith("There's already", StringComparison.Ordinal)) throw new Exception("make_app replaced a mod or draft that was already in.");
                if (!MakeApp("<p>no header</p>").StartsWith("That mini-app isn't right yet", StringComparison.Ordinal)) throw new Exception("make_app saved a broken mini-app.");
                RefusesMiniApp("Review this draft outside Capri", delegate { Set(drafted, true, ask); });
                if (drafted.On || !drafted.Draft || apps.Length != 1) throw new Exception("Turning on a draft made it executable.");
                checks.Add("PASS make_app saves a review-only draft, cannot replace an existing id, and cannot turn its draft into an executable app");
                bool offlineWas = NetGate.Offline, modsWere = NetGate.On("mod-hosts");
                try
                {
                    NetGate.Offline = true;
                    if (MiniAppsAllowed || AppTools().Length != 0 || RunApp("smoke_app", "") != "Mini-apps are paused in Privacy.")
                        throw new Exception("Offline did not hide and stop mini-app tools.");
                    NetGate.Offline = false;
                    NetGate.Set("mod-hosts", false);
                    if (MiniAppsAllowed || AppTools().Length != 0) throw new Exception("Turning mod hosts off did not hide mini-app tools.");
                    RefusesMiniApp("paused in Privacy", delegate { Set(mod, true, ask); });
                }
                finally { NetGate.Offline = offlineWas; NetGate.Set("mod-hosts", modsWere); }
                checks.Add("PASS Offline and Mods' own hosts both block mini-apps and hide their tools");

                if (live == null || wait == null) checks.Add("LIMIT mini-apps: these headless checks do not start WebView2");
                else LiveApps(checks, mod, wait, said, output);
            }
            finally
            {
                foreach (IAppWindow open in new List<IAppWindow>(openApps.Values)) open.Shut();
                if (wait != null) wait(delegate { return openApps.Count == 0; }, 5000);
                openApps.Clear();
                OnWindow = windowWas;
                AppSays = saysWas;
                OpenBox = live;
                SayGap = gapWas;
                appWeb = null;
                lock (lastSaid) lastSaid.Clear();
                FlushStores();
                stores.Clear();
                heardCount.Clear();
                lock (strikes) strikes.Clear();
                foreach (Mod left in All.ToArray()) Remove(left);
                try { if (Directory.Exists(Drafts)) Directory.Delete(Drafts, true); }
                catch (IOException) { }
            }
        }

        private static void RefusesMiniApp(string reason, Action action)
        {
            try { action(); }
            catch (ModException error) { if (error.Message.Contains(reason)) return; throw; }
            throw new Exception("A mini-app was allowed without the expected refusal: " + reason);
        }

        private void LiveApps(List<string> checks, Mod mod, Func<Func<bool>, int, bool> wait, List<string> said, string output)
        {
            string id = mod.File.Id;
            Mod queued = mod;
            mod = All.Find(one => one.File.Id == id);
            if (mod == null || !mod.On || mod.Hash != queued.Hash) throw new Exception("The approved mini-app changed while creating a draft.");
            SayGap = TimeSpan.Zero;
            Func<string, string> heard = delegate(string start) { lock (said) return said.Find(line => line.StartsWith(start, StringComparison.Ordinal)); };
            lock (said) said.Clear();
            if (!Array.Exists(AppTools(), tool => tool[0] == "smoke_app")) throw new Exception("A mini-app that's on didn't give her a tool to open it.");
            string opened = Hands.Do("mod", new ToolArguments { Name = "smoke_app", Text = "first words" });
            if (!opened.StartsWith("Opening Smoke app", StringComparison.Ordinal)) throw new Exception("Her mod tool didn't open a mini-app: " + opened);
            if (!wait(delegate { return heard("report ") != null || heard("Smoke app couldn't open") != null || !openApps.ContainsKey(id); }, 45000) || heard("report ") == null)
                throw new Exception("A live mini-app didn't report back: " + string.Join(" | ", said.ToArray()));
            Dictionary<string, object> got = HuskJson.Read(heard("report ").Substring(7)) as Dictionary<string, object>;
            Func<string, string> value = delegate(string key) { return got == null ? null : HuskJson.Get(got, key) as string; };
            if (value("text") != "first words" || value("listed") != "blocked" || value("other") != "blocked" || value("socket") != "blocked" || value("rtc") != "undefined" || value("notes") != "2" || value("stayed") != "yes")
                throw new Exception("A live mini-app's page saw the wrong things: " + heard("report "));
            if (File.Exists(Path.Combine(folder, StartingFile))) throw new Exception("A mini-app that opened was left in starting.txt.");
            if (value("worker") == "42" || value("frame") == "function")
                throw new Exception("The page enabled a worker or got WebRTC through an empty frame.");
            checks.Add("PASS experimental mini-apps open in WebView2, accept bridge messages and keep notes with page requests, sockets, workers, the observed WebRTC entry points and navigation blocked");

            bool offlineWas = NetGate.Offline;
            try
            {
                NetGate.Offline = true;
                if (!wait(delegate { return !openApps.ContainsKey(id); }, 5000))
                    throw new Exception("Offline did not close the running mini-app.");
            }
            finally { NetGate.Offline = offlineWas; }
            checks.Add("PASS turning on Offline closes the running mini-app");

            OpenApp(mod, "");
            if (!wait(delegate { return !File.Exists(Path.Combine(folder, StartingFile)) && openApps.ContainsKey(id); }, 20000))
                throw new Exception("The mini-app didn't reopen once Privacy allowed it.");
            bool modsWere = NetGate.On("mod-hosts");
            try
            {
                NetGate.Set("mod-hosts", false);
                if (!wait(delegate { return !openApps.ContainsKey(id); }, 5000))
                    throw new Exception("Turning Mods' own hosts off did not close the running mini-app.");
            }
            finally { NetGate.Set("mod-hosts", modsWere); }
            OpenApp(mod, "");
            if (!wait(delegate { return !File.Exists(Path.Combine(folder, StartingFile)) && openApps.ContainsKey(id); }, 20000))
                throw new Exception("The mini-app didn't reopen after the privacy switch was restored.");
            checks.Add("PASS turning off Mods' own hosts closes a running mini-app");

            lock (said) said.Clear();
            openApps[id].Crash();
            if (!wait(delegate { return !openApps.ContainsKey(id); }, 20000)) throw new Exception("A mini-app whose page crashed kept its box.");
            wait(delegate { return heard("Smoke app broke") != null; }, 2000);
            int count;
            lock (strikes) strikes.TryGetValue(id, out count);
            if (heard("Smoke app broke: ") == null || count != 1 || !mod.On) throw new Exception("A crashed mini-app wasn't told or counted once: " + string.Join(" | ", said.ToArray()));
            checks.Add("PASS mini-apps live: a page that really crashes closes only its own box, she says so, and it counts once against the app");

            for (int run = 2; run <= StrikesToOff; run++)
            {
                lock (said) said.Clear();
                OpenApp(mod, "throw");
                if (!wait(delegate { return heard("Smoke app broke") != null && !openApps.ContainsKey(id); }, 45000)) throw new Exception("A mini-app's uncaught error didn't close its box: " + string.Join(" | ", said.ToArray()));
            }
            if (mod.On || Array.Exists(apps, one => one.File.Id == id) || Array.Exists(AppTools(), tool => tool[0] == "smoke_app") || !Off().Contains(id) || heard("Smoke app broke " + StrikesToOff + " times") == null) throw new Exception("Three breaks in a row didn't switch a mini-app off: " + string.Join(" | ", said.ToArray()));
            Load();
            Mod reloaded = All.Find(one => one.File.Id == id);
            if (reloaded == null || reloaded.On || RunApp("smoke_app", "") != null || !Off().Contains(id))
                throw new Exception("The crashed mini-app came back on after a reload.");
            Func<AppPage, IAppWindow> original = OpenBox;
            OpenBox = delegate { throw new Exception("An older approval reopened a disabled mini-app."); };
            try { OpenApp(queued, ""); }
            finally { OpenBox = original; }
            checks.Add("PASS mini-apps live: " + StrikesToOff + " breaks in a row switch the app off, remove its tool, survive a reload and block an old queued launch");
            LiveDemo(checks, wait, said, output);
        }

        // The demo mini-app from mods\demo, found by walking up from this build: it goes in, opens in a real box, talks over
        // the bridge, takes a message and runs a few seconds without breaking.
        private void LiveDemo(List<string> checks, Func<Func<bool>, int, bool> wait, List<string> said, string output)
        {
            string found = null;
            for (DirectoryInfo at = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); at != null && found == null; at = at.Parent)
            {
                string shipped = Path.Combine(at.FullName, "mods", "demo", "mini-app-demo" + AppExtension);
                if (File.Exists(shipped)) found = shipped;
            }
            if (found == null) { checks.Add("LIMIT mini-apps live: the demo mods\\demo\\mini-app-demo.capri-app isn't beside this build, so it wasn't opened"); return; }
            Func<ModFile, string, bool> yes = delegate { return true; };
            Mod demo = Import(found, yes);
            if (demo == null || demo.On || !Set(demo, true, yes) || !demo.On || demo.File.App.Hosts.Length != 0) throw new Exception("The demo mini-app didn't go in, go on, or asked to reach the internet.");
            string id = demo.File.Id;
            bool opened = false;
            lock (said) said.Clear();
            OpenApp(demo, "");
            if (!openApps.ContainsKey(id)) throw new Exception("The demo mini-app didn't open a box.");
            wait(delegate { return heardCount.ContainsKey(id) || !openApps.ContainsKey(id); }, 30000);
            opened = heardCount.ContainsKey(id);
            OpenApp(demo, "level 3");
            wait(delegate { return !openApps.ContainsKey(id); }, 3000);
            int count;
            lock (strikes) strikes.TryGetValue(id, out count);
            string[] lines;
            lock (said) lines = said.ToArray();
            if (!opened || !openApps.ContainsKey(id) || count != 0 || Array.Exists(lines, line => line.IndexOf("broke", StringComparison.Ordinal) >= 0 || line.IndexOf("couldn't open", StringComparison.Ordinal) >= 0))
                throw new Exception("The demo mini-app broke or never spoke over the bridge: " + string.Join(" | ", lines));
            bool? pictured = null;
            string picture = Path.Combine(output, "mini-app-demo.png");
            openApps[id].Preview(picture, delegate(bool ok) { pictured = ok; });
            if (!wait(delegate { return pictured.HasValue; }, 5000) || pictured != true || !File.Exists(picture) || new FileInfo(picture).Length < 4096)
                throw new Exception("The official viewer did not render a usable preview of the demo.");
            openApps[id].Shut();
            wait(delegate { return !openApps.ContainsKey(id); }, 5000);
            checks.Add("PASS mini-apps live: the " + demo.File.Name + " demo goes in off, turns on, opens in a real box with no hosts, asks for its notes over the bridge, takes a message and runs without breaking");
        }
    }
}
#endif

namespace CapriDesktop
{
    internal static class MiniAppGatingChecks
    {
        internal static string[] Run(string output)
        {
            string data = System.IO.Path.Combine(output, "check-" + System.Guid.NewGuid().ToString("N"));
            string modFolder = System.IO.Path.Combine(data, "mods");
            System.IO.Directory.CreateDirectory(modFolder);
            Mods mods = new Mods(data);
#if EXPERIMENTAL_MINI_APPS
            if (!Mods.Importable("fixture.capri-app")) throw new System.Exception("The experimental build doesn't recognize mini-apps.");
            try
            {
                mods.Import(@"\\fixture.invalid\share\demo.capri-app", null);
                throw new System.Exception("The mini-app import accepted a network path.");
            }
            catch (ModException error)
            {
                if (!error.Message.Contains("local drive")) throw;
            }
            var checks = new System.Collections.Generic.List<string> { "PASS experimental mini-app import rejects network paths before reading" };
            mods.CheckApps(checks, data, null);
            return checks.ToArray();
#else
            string fake = System.IO.Path.Combine(modFolder, "fixture.capri-app");
            System.IO.File.WriteAllText(fake, "<!-- capri-app {\"format\":1,\"id\":\"fixture\",\"name\":\"Fixture\",\"description\":\"Test\"} --><p>fixture</p>");
            mods.Load();
            if (Mods.Importable(fake) || mods.All.Count != 0 || mods.Problems.Count != 0)
                throw new System.Exception("The standard build recognized or loaded an experimental app.");
            try
            {
                mods.Import(fake, null);
                throw new System.Exception("The standard build imported an experimental app.");
            }
            catch (ModException error)
            {
                if (error.Message != "That isn't a .capri-mod, .capri-code, .capri-skin, .capri-skill, .capri-tool, .capri-plugin or .capri-companion file.") throw;
            }
            string tools = Hands.Tools + Hands.Listing + Hands.Note;
            if (tools.Contains("make_app") || System.Array.Exists(SelfKnow.Topics, topic => (topic.Facts ?? "").Contains(".capri-app"))
                || Hands.Valid("import_mod", new ToolArguments { Path = fake }))
                throw new System.Exception("The standard build exposed experimental prompts or tools.");
            return new[] { "PASS standard mini-app files remain unrecognized, are skipped at load, retain baseline import errors, and expose no tools or prompts" };
#endif
        }
    }
}
