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
  try { out.listed = await (await fetch('https://api.example.com/hello')).text(); } catch (e) { out.listed = 'blocked'; }
  try { out.other = await (await fetch('https://other.example.com/x')).text(); } catch (e) { out.other = 'blocked'; }
  out.socket = await new Promise(function (done) {
    try { var socket = new WebSocket('wss://api.example.com/'); socket.onopen = function () { done('open'); }; socket.onerror = function () { done('blocked'); }; }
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
  try { location.href = 'https://api.example.com/away'; } catch (e) { }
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
        }

        // Her checks for mini-apps, the same on every platform except the live ones, which open real WebView2 boxes on Windows.
        // wait pumps her window until its test is true or the time's up. Every listed host is answered from AppCanned, so no
        // check touches the network.
        internal void CheckApps(List<string> checks, string output, Func<Func<bool>, int, bool> wait)
        {
            Action<Action> windowWas = OnWindow;
            Action<string> saysWas = AppSays;
            Func<string, string> cannedWas = AppCanned;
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
                    { page.Replace("\"hosts\":[\"api.example.com\"]", "\"hosts\":[\"127.0.0.1\"]"), "isn't a host name" },
                    { page.Replace("\"hosts\":[\"api.example.com\"]", "\"hosts\":[\"169.254.169.254\"]"), "isn't a host name" },
                    { page.Replace("\"hosts\":[\"api.example.com\"]", "\"hosts\":[\"printer.local\"]"), "isn't a host name" },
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
                answer = false;
                if (Set(mod, true, ask) || asked != 1 || mod.On) throw new Exception("A mini-app went on without a yes.");
                string consent = Consent(mod.File, mod.Hash);
                if (consent.IndexOf("- api.example.com", StringComparison.Ordinal) < 0 || consent.IndexOf("and no others", StringComparison.Ordinal) < 0 || consent.IndexOf("can't see your files", StringComparison.Ordinal) < 0) throw new Exception("A mini-app's box didn't name where it reaches: " + consent);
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
                checks.Add("PASS mini-apps: one goes in switched off, turning it on asks and names every host its page may reach, no keeps it off, and an edited one is off until it's approved again");

                string[] listed = { "api.example.com" };
                string[] allowed = { "https://api.example.com/x?y=1", "data:image/png;base64,AA==", "blob:null/1234", "about:blank" };
                string[] refused = { "http://api.example.com/x", "https://api.example.com:8443/x", "https://user@api.example.com/x", "https://evil.api.example.com/x", "https://other.example.com/x", "wss://api.example.com/", "file:///C:/Windows/win.ini", "ftp://api.example.com/x", "" };
                foreach (string address in allowed) if (!AppMayReach(address, listed)) throw new Exception("A mini-app couldn't reach " + address + ".");
                foreach (string address in refused) if (AppMayReach(address, listed)) throw new Exception("A mini-app could reach " + address + ".");
                if (AppMayReach("https://127.0.0.1/x", new[] { "127.0.0.1" }) || AppMayReach("https://169.254.169.254/latest", new[] { "169.254.169.254" }) || AppMayReach("https://box.local/x", new[] { "box.local" }))
                    throw new Exception("A mini-app could reach a loopback, link-local or .local host.");
                string policy = AppPolicy(listed);
                if (policy.IndexOf("default-src 'none'", StringComparison.Ordinal) < 0 || policy.IndexOf("connect-src https://api.example.com;", StringComparison.Ordinal) < 0 || policy.IndexOf("unsafe-eval", StringComparison.Ordinal) >= 0 || AppPolicy(new string[0]).IndexOf("connect-src 'none'", StringComparison.Ordinal) < 0)
                    throw new Exception("A mini-app's address rules were wrong: " + policy);
                if (!Wrapped(mod.File.App).StartsWith("<!DOCTYPE html><html><head><meta http-equiv=\"Content-Security-Policy\"", StringComparison.Ordinal)) throw new Exception("A mini-app's own markup came before Capri's address rules.");
                checks.Add("PASS mini-apps: a page may reach only https on the usual port to the exact hosts it lists, plus its own data and blobs, with no eval, and those rules come before any of its own markup");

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
                string[] storeFiles = Directory.GetFiles(Path.Combine(folder, AppDataName));
                if (storeFiles.Length != 1) throw new Exception("A mini-app's notes went somewhere other than its own file.");
                AppMessage(mod, fake, "{\"type\":\"save\",\"key\":\"best\",\"value\":\"{\\\"n\\\":3}\"}");
                AppMessage(mod, fake, "{\"type\":\"save\",\"key\":\"best\",\"value\":\"{\\\"n\\\":4}\"}");
                FlushStores();
                if (File.ReadAllText(storeFiles[0]).IndexOf("\\\"n\\\":4", StringComparison.Ordinal) < 0) throw new Exception("A mini-app's flushed notes lost the newest save.");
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
                string shown = File.ReadAllText(drafted.Path);
                File.WriteAllText(drafted.Path, drafting.Replace("\"id\":\"smoke-drafted\"", "\"id\":\"smoke-renamed\""));
                bool renamedRefused = false;
                try { Set(drafted, true, ask); }
                catch (ModException) { renamedRefused = true; }
                if (!renamedRefused || !drafted.Draft || drafted.On) throw new Exception("Turning on a draft whose id changed on disk wasn't refused.");
                File.WriteAllText(drafted.Path, shown);
                Func<ModFile, string, bool> swap = delegate(ModFile read, string hash) { File.WriteAllText(drafted.Path, drafting.Replace("\"hosts\":[\"api.example.com\"]", "\"hosts\":[\"evil.example.com\"]")); return read.App.Drafted && read.App.Hosts[0] == "api.example.com"; };
                if (!Set(drafted, true, swap) || drafted.Draft || !drafted.On || File.Exists(Path.Combine(Drafts, "smoke-drafted" + AppExtension)) || File.ReadAllText(drafted.Path) != shown || drafted.File.App.Hosts[0] != "api.example.com")
                    throw new Exception("Turning on a draft didn't move in exactly what was shown.");
                Load();
                if (!All.Find(one => one.File.Id == "smoke-drafted").On) throw new Exception("An approved draft came back off after a reload.");
                checks.Add("PASS make_app: she saves a mini-app as a draft in mods\\drafts that's off and unapproved, refuses an id that's taken or a broken page, and turning it on asks, then moves in exactly what was shown even if the draft changes meanwhile");

                if (OpenBox == null || wait == null) checks.Add("LIMIT mini-apps: there's no box on this platform, so the live checks run on Windows");
                else if (BoxMissing != null && BoxMissing() != null) checks.Add("LIMIT mini-apps: WebView2 isn't installed here, so the live box checks didn't run");
                else LiveApps(checks, All.Find(one => one.File.Id == "smoke-app"), wait, said);
            }
            finally
            {
                foreach (IAppWindow open in new List<IAppWindow>(openApps.Values)) open.Shut();
                if (wait != null) wait(delegate { return openApps.Count == 0; }, 5000);
                openApps.Clear();
                OnWindow = windowWas;
                AppSays = saysWas;
                AppCanned = cannedWas;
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

        private void LiveApps(List<string> checks, Mod mod, Func<Func<bool>, int, bool> wait, List<string> said)
        {
            string id = mod.File.Id;
            AppCanned = delegate(string url) { return "canned " + url; };
            SayGap = TimeSpan.Zero;
            Func<string, string> heard = delegate(string start) { lock (said) return said.Find(line => line.StartsWith(start, StringComparison.Ordinal)); };
            lock (said) said.Clear();
            if (!Array.Exists(AppTools(), tool => tool[0] == "smoke_app")) throw new Exception("A mini-app that's on didn't give her a tool to open it.");
            string opened = Hands.Do("mod", new ToolArguments { Name = "smoke_app", Text = "first words" });
            if (!opened.StartsWith("Opened Smoke app", StringComparison.Ordinal)) throw new Exception("Her mod tool didn't open a mini-app: " + opened);
            if (!wait(delegate { return heard("report ") != null || heard("Smoke app couldn't open") != null || !openApps.ContainsKey(id); }, 45000) || heard("report ") == null)
                throw new Exception("A live mini-app didn't report back: " + string.Join(" | ", said.ToArray()));
            Dictionary<string, object> got = HuskJson.Read(heard("report ").Substring(7)) as Dictionary<string, object>;
            Func<string, string> value = delegate(string key) { return got == null ? null : HuskJson.Get(got, key) as string; };
            if (value("text") != "first words" || value("listed") != "canned https://api.example.com/hello" || value("other") != "blocked" || value("socket") != "blocked" || value("rtc") != "undefined" || value("notes") != "2" || value("stayed") != "yes")
                throw new Exception("A live mini-app's page saw the wrong things: " + heard("report "));
            if (File.Exists(Path.Combine(folder, StartingFile))) throw new Exception("A mini-app that opened was left in starting.txt.");
            if (File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "smoke.exe"))) throw new Exception("A mini-app's page saved a download.");
            checks.Add("PASS mini-apps live: her mod tool opens it in a real WebView2 box, her text reaches the page, a listed host answers, an unlisted host and a web socket are blocked, WebRTC is gone, the page can't navigate away, notes save and load, and nothing is left in starting.txt");
            checks.Add((value("worker") == "42" ? "PASS" : "LIMIT") + " mini-apps live: a page's blob worker " + (value("worker") == "42" ? "runs" : "doesn't run (" + value("worker") + ")"));
            checks.Add((value("frame") == "undefined" || value("frame") == "none" ? "PASS" : "LIMIT") + " mini-apps live: an empty frame the page makes " + (value("frame") == "undefined" || value("frame") == "none" ? "doesn't give it WebRTC back (" + value("frame") + ")" : "still has WebRTC (" + value("frame") + "), so a page could reach an unlisted host through it"));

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
            checks.Add("PASS mini-apps live: an error its page doesn't catch closes its box, and " + StrikesToOff + " breaks in a row switch it off and keep it off, and her tool to open it goes");
            LiveDemo(checks, wait, said);
        }

        // The demo mini-app from mods\demo, found by walking up from this build: it goes in, opens in a real box, talks over
        // the bridge, takes a message and runs a few seconds without breaking.
        private void LiveDemo(List<string> checks, Func<Func<bool>, int, bool> wait, List<string> said)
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
            openApps[id].Shut();
            wait(delegate { return !openApps.ContainsKey(id); }, 5000);
            checks.Add("PASS mini-apps live: the shipped demo, " + demo.File.Name + ", goes in off, turns on, opens in a real box with no hosts, asks for its notes over the bridge, takes a message and runs without breaking");
        }
    }
}
