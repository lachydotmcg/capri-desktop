using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Threading;
#if !CROSS
using System.Windows.Forms;
#endif
#if CROSS
using Preferences = CapriDesktop.Settings;
#endif

namespace CapriDesktop
{
    internal sealed class PointsRandom : Random
    {
        private readonly int[] sides;
        internal int Picks;

        internal PointsRandom(params int[] sides) { this.sides = sides; }

        public override int Next(int max)
        {
            if (max != 2) throw new Exception("A coin needs two sides.");
            return sides[Picks++ % sides.Length];
        }
    }

#if !CROSS
    internal sealed partial class Companion
    {
        private sealed class PassCanvas : GlassBlankCanvas
        {
            internal readonly List<string> Words = new List<string>();
            public override void Text(string text, GlassFont font, System.Drawing.Color colour, System.Drawing.RectangleF box, GlassAlign align = GlassAlign.Left, int lines = 1, bool ellipsis = true)
            {
                Words.Add(text);
                base.Text(text, font, colour, box, align, lines, ellipsis);
            }
        }

        private static void SmokePointsPassViews(List<string> checks)
        {
            DateTimeOffset now = DateTimeOffset.Now;
            Preferences prefs = new Preferences { PointsBalance = 900, PointsOwned = 1 << 2, PointsTitle = 3 };
            PointsShop shop = new PointsShop(prefs, delegate { return now; }, delegate { return true; });
            using (MainframeGlass window = new MainframeGlass(null, null, "1.0"))
            {
                GlassHome home = (GlassHome)window.Tabs[MainframeGlass.Home];
                home.Use(new GlassHomeFake { Shop = shop }, window.Anim, false);
                IGlassScene scene = window;
                double at = 0;
                foreach (int id in new[] { 0, PointsShop.EmberFirst })
                {
                    if (!shop.UsePass(id, now.AddMinutes(42), "CAPRI-TEST-0000-0000-0000-0000", "my local brain")) throw new Exception("The pill check could not start a pass.");
                    for (int page = 0; page < window.Tabs.Length; page++)
                    {
                        if (window.Tabs[page] is GlassMods || window.Tabs[page] is GlassSettings) continue;
                        window.Go(page);
                        scene.Draw(new PassCanvas(), at += 2000);
                        PassCanvas canvas = new PassCanvas();
                        scene.Draw(canvas, at += 2000);
                        if (!canvas.Words.Contains("MAX 42m") || GlassPoints.PillWidth(canvas, shop.PassPill, false, false) > GlassPoints.TitleBox.Width)
                            throw new Exception("An active pass is missing or too wide in the " + (window.Current == null ? "?" : window.Current.Title) + " title pill: " + string.Join("|", canvas.Words.ToArray()));
                    }
                    shop.StopPass(false);
                }
                window.ShowPoints();
                if (!(window.Current is GlassPoints)) throw new Exception("The enabled Points page did not open.");
                prefs.PointsOff = true;
                PassCanvas off = new PassCanvas();
                scene.Draw(off, at += 2000);
                window.ShowPoints();
                if (window.Current is GlassPoints || off.Words.Contains("POINTS") || off.Words.Contains("PTS") || off.Words.Contains("EDGERUNNER") || off.Words.Contains("MAX 42m"))
                    throw new Exception("Points off left the Points page, pill or title visible.");
                GlassCasinoView casino = new GlassCasinoView(shop);
                if (casino.CanFlip() || casino.StartFlip(0)) throw new Exception("Points off left the casino available.");
            }
            using (GlassPointsAbove chip = new GlassPointsAbove(null, true))
            {
                IGlassScene scene = chip;
                PassCanvas canvas = new PassCanvas();
                scene.Draw(canvas, 0);
                if (!canvas.Words.Contains("MAX") || scene.Moving(0) || scene.Moving(10000) || chip.Visible)
                    throw new Exception("The MAX chip is missing, animated or visible in a smoke check.");
            }
            checks.Add("PASS Max and Ember pills show on every Mainframe page, Points off hides the page and rewards, and the MAX chip draws without motion");
        }

        private void SmokePointsPass(List<string> checks)
        {
            Preferences prefsWas = preferences;
            PointsShop shopWas = pointsShop;
            Cloud remoteWas = brain.Remote;
            Engine localWas = brain.Local;
            string modelWas = brain.Model, serverWas = brain.Server, serverKeyWas = brain.ServerKey, codesWas = Brain.Codes;
            List<string> modelsWas = cloudModels;
            GlassSound soundsWas = GlassSound.Main;
            int levelWas = Sfx.Level;
            List<string> cues = new List<string>();
            bool offWas = Brain.Off, chattingWas = chatting, typingWas = typer.Visible, findingWas = finding, stoppedWas = passStopped;
            List<System.Net.Sockets.TcpListener> servers = new List<System.Net.Sockets.TcpListener>();
            DateTimeOffset now = DateTimeOffset.Now;
            const string code = "CAPRI-TEST-0000-0000-0000-0000";
            string paid = Voice.Protect("sk-proj-points-old"), medium = Voice.Protect("AQ.points-old");
            Action wait = delegate
            {
                System.Diagnostics.Stopwatch until = System.Diagnostics.Stopwatch.StartNew();
                while (Points.Redeeming && until.ElapsedMilliseconds < 4000) { Application.DoEvents(); Thread.Sleep(5); }
                if (Points.Redeeming) throw new Exception("The fake pass connection did not finish.");
            };
            try
            {
                GlassSound.Main = new GlassSound(delegate { }, delegate { return 0; }, delegate(string cue) { cues.Add(cue); return null; }) { Off = false };
                Sfx.Level = 100;
                CloseTalk();
                typer.Hide();
                chatting = false;
                finding = false;
                preferences = new Preferences { Silent = true, Tiered = true, Tier = 1, PlanPicked = true, NvidiaKey = medium, NvidiaModel = "gemini-90-flash", PaidKey = paid, PaidModel = "gpt-90-mini", PointsBalance = 900 };
                pointsShop = new PointsShop(preferences, delegate { return now; }, delegate { return true; });
                brain.SetServer(null, null);
                brain.Remote = new Cloud("AQ.points-old", "gemini-90-flash");
                brain.Model = brain.Remote.Model;
                brain.Local = null;
                Brain.Off = false;
                System.Net.Sockets.TcpListener failed;
                List<string> asked = new List<string>();
                Brain.Codes = FakeServer(new[] { "{\"error\":{\"message\":\"The fake server is down.\"}}" }, asked, out failed, status: 503);
                servers.Add(failed);
                if (!Points.BeginRedeem(0)) throw new Exception("The fake pass was not redeemable.");
                Points.FinishRedeem(0, now.AddHours(1));
                ConnectPointsPass(0, new MaxRedeemResult { Ok = true, Code = code, Expires = now.AddHours(1) });
                if (Points.MaxActive) throw new Exception("A pass became active before its connection finished.");
                wait();
                string failure = "The Max pass worked but I couldn't switch to it. I'm still on your old brain.";
                if (Points.HasPass || preferences.PaidKey != paid || preferences.Tier != 1 || !preferences.PlanPicked || brain.Remote.Key != "AQ.points-old" || reply != failure || !mainframe.Status.EndsWith(" | " + failure, StringComparison.Ordinal) || cues.Contains("max-ready"))
                    throw new Exception("A failed pass connection lost the old brain or its failure line.");
                checks.Add("PASS A failed pass connection keeps the exact old key and plan and shows the same plain failure in her line and Mainframe");

                CloseTalk();
                System.Net.Sockets.TcpListener connected;
                Brain.Codes = FakeServer(new[] { "{\"data\":[{\"id\":\"" + Brain.Fastest + "\"}]}" }, new List<string>(), out connected);
                servers.Add(connected);
                if (!Points.BeginRedeem(0)) throw new Exception("The second fake pass was not redeemable.");
                Points.FinishRedeem(0, now.AddMinutes(42));
                preferences.DecisionMode = DecisionBrain.ModeOff;
                Points.LunaEndsMs = 1;
                ConnectPointsPass(0, new MaxRedeemResult { Ok = true, Code = code, Expires = now.AddMinutes(42) });
                wait();
                if (!Points.MaxActive || brain.Remote.Pass != Points || preferences.PaidKey != paid || preferences.PaidModel != "gpt-90-mini" || reply != Points.ReadyLine || !mainframe.Status.EndsWith(" | " + Points.PassNote, StringComparison.Ordinal) || !cues.Contains("max-ready"))
                    throw new Exception("A connected pass did not confirm the real brain.");
                if (preferences.DecisionMode != DecisionBrain.ModeAuto || !decisionBrain.LunaAvailable() || !decisionBrain.LunaConsented())
                    throw new Exception("A connected Claude Max pass did not auto-enable fast decisions.");
                MaxAbove();
                if (maxView != null && maxView.Visible) throw new Exception("A smoke run showed the MAX chip.");
                now = now.AddMinutes(43);
                CheckPointsPass();
                if (Points.HasPass || preferences.PaidKey != paid || preferences.Tier != 1 || !preferences.PlanPicked || brain.Remote.Key != "AQ.points-old" || reply != "Max pass ended. I'm back on Gemini.")
                    throw new Exception("The pulse did not restore the exact old brain at expiry.");
                if (decisionBrain.LunaAvailable() || decisionBrain.LunaConsented())
                    throw new Exception("An expired Claude Max pass kept fast decision cloud access active.");

                if (!Points.UsePass(PointsShop.EmberFirst, now.AddHours(1), code, "Gemini")) throw new Exception("The fake Ember pass did not start.");
                brain.Remote = Points.PassCloud();
                if (decisionBrain.LunaAvailable() || decisionBrain.LunaConsented())
                    throw new Exception("An Ember promo pass unexpectedly enabled GPT-6 Luna Decisions.");
                brain.Remote.RefusePass(new BrainException("Capri codes aren't ready.", true));
                CheckPointsPass();
                if (!Points.HasPass) throw new Exception("A temporary server problem stopped a pass.");
                brain.Remote.RefusePass(new BrainException("That Ember 1.1 pass has reached its request limit.", true));
                CheckPointsPass();
                if (Points.HasPass || preferences.Tier != 1 || !preferences.PlanPicked || brain.Remote.Key != "AQ.points-old")
                    throw new Exception("A refused pass code did not restore the old brain.");

                if (!Points.UsePass(0, now.AddHours(1), code, "Gemini")) throw new Exception("The off-switch pass did not start.");
                brain.Remote = Points.PassCloud();
                GlassSection habits = mainframe.GlassSections().Find(delegate(GlassSection section) { return section.Id == "habits"; });
                GlassRow row = habits.Rows.Find(delegate(GlassRow item) { return item.Id == "points_rewards"; });
                if (row == null || row.Value() != "On") throw new Exception("The Points and rewards switch is missing from Habits.");
                GlassSection privacy = mainframe.GlassSections().Find(delegate(GlassSection section) { return section.Id == "privacy"; });
                GlassRow privacyPoints = privacy.Rows.Find(delegate(GlassRow item) { return item.Id == "privacy.place.points"; });
                Uri rewards = new Uri("https://capri-reactions.lachydotmcg.workers.dev/points/state");
                if (privacyPoints == null || !privacyPoints.On() || NetGate.Check(rewards) != null)
                    throw new Exception("Privacy did not show the active Points and rewards choice.");
                privacyPoints.Step(1);
                if (PointsOn || EarnPoints || Points.HasPass || privacyPoints.On() || row.On() || NetGate.Check(rewards) != privacyPoints.Label ||
                    preferences.PaidKey != paid || preferences.Tier != 1 || !preferences.PlanPicked || row.Note() != "Your Max pass was stopped.")
                    throw new Exception("Points off did not stop the pass and restore the old brain.");
                row.Step(1);
                if (!PointsOn || !privacyPoints.On() || NetGate.Check(rewards) != null || Points.HasPass || preferences.PaidKey != paid || preferences.Tier != 1)
                    throw new Exception("Habits did not restore the Points and rewards choice in Privacy, or it revived a stopped pass.");
                checks.Add("PASS Max confirms only after connection; expiry, refusal and Privacy restore the old brain, and Habits reopens rewards without reviving the pass");

                // Inline Luna pass auto-equip check runs last (before finally restores prefsWas) because Keep(remote) updates provider metadata.
                preferences.DecisionMode = DecisionBrain.ModeOff;
                preferences.PlanPicked = true;
                preferences.ProviderOn = true;
                ConnectLunaPass(PointsShop.LunaFirst, new MaxRedeemResult { Ok = true, Expires = now.AddDays(1), ChatLimit = 250, GlanceLimit = 150, WatchMin = 30 });
                if (!Points.LunaPassActive || brain.Remote == null || !brain.Remote.Luna || brain.Model != Brain.LunaModel || preferences.PlanPicked || preferences.ProviderOn || preferences.DecisionMode != DecisionBrain.ModeAuto || !decisionBrain.LunaAvailable() || !decisionBrain.LunaConsented() || Points.MaxNote != "Luna Day Pass active")
                    throw new Exception("A redeemed GPT-6 Luna pass did not auto-equip Luna and enable fast decisions.");
                brain.Remote = new Cloud("AQ.points-old", "gemini-90-flash");
                brain.Model = brain.Remote.Model;
                Points.LunaExpiresMs = 0;
                if (decisionBrain.LunaAvailable() || decisionBrain.LunaConsented())
                    throw new Exception("Clearing the Luna pass left cloud decisions enabled.");

                // Free GPT-6 Luna + fast decisions one-time offer checks (safe no-op during testing/smoke; never hangs CI).
                bool offerShownWas = lunaOfferShown;
                string lunaUrlWas = Brain.Luna;
                try
                {
                    lunaOfferShown = false;
                    preferences.Welcomed = true;
                    preferences.LunaSpeedPopupSeen = false;
                    preferences.AllowLunaDecisions = false;
                    preferences.DecisionMode = DecisionBrain.ModeOff;
                    Points.LunaEndsMs = now.AddDays(3).ToUnixTimeMilliseconds();
                    MaybeOfferFreeLuna();
                    if (lunaOfferShown || lunaOfferWindow != null || preferences.LunaSpeedPopupSeen)
                        throw new Exception("MaybeOfferFreeLuna did not stay a no-op during testing/smoke.");

                    DismissFreeLunaOffer();
                    if (!preferences.LunaSpeedPopupSeen || preferences.AllowLunaDecisions || preferences.DecisionMode != DecisionBrain.ModeOff || brain.Remote.Key != "AQ.points-old")
                        throw new Exception("DismissFreeLunaOffer modified brain or decision preferences.");

                    preferences.LunaSpeedPopupSeen = false;
                    preferences.AllowLunaDecisions = false;
                    preferences.DecisionMode = DecisionBrain.ModeOff;
                    AcceptFreeLunaOffer(false);
                    if (!preferences.LunaSpeedPopupSeen || !preferences.AllowLunaDecisions || preferences.DecisionMode != DecisionBrain.ModeAuto || brain.Remote.Key != "AQ.points-old")
                        throw new Exception("AcceptFreeLunaOffer(false) did not enable fast decisions while keeping the main brain.");

                    System.Net.Sockets.TcpListener lunaFake;
                    Brain.Luna = FakeServer(new[] { "{\"data\":[{\"id\":\"" + Brain.LunaModel + "\"}]}" }, new List<string>(), out lunaFake);
                    servers.Add(lunaFake);
                    preferences.LunaSpeedPopupSeen = false;
                    preferences.AllowLunaDecisions = false;
                    preferences.DecisionMode = DecisionBrain.ModeOff;
                    int lookBefore = brainLook;
                    AcceptFreeLunaOffer(true);
                    System.Diagnostics.Stopwatch lunaWait = System.Diagnostics.Stopwatch.StartNew();
                    while (mainframe.Status.EndsWith(" | Checking key...", StringComparison.Ordinal) && lunaWait.ElapsedMilliseconds < 2500) { Application.DoEvents(); Thread.Sleep(5); }
                    if (!preferences.LunaSpeedPopupSeen || !preferences.AllowLunaDecisions || preferences.DecisionMode != DecisionBrain.ModeAuto || brainLook == lookBefore)
                        throw new Exception("AcceptFreeLunaOffer(true) did not record choices and invoke ConnectLuna.");

                    using (Mainframe.FreeLunaOfferWindow preview = new Mainframe.FreeLunaOfferWindow(this))
                    {
                        if (preview.FormBorderStyle != FormBorderStyle.None || preview.ClientSize.Width <= 0 || preview.ClientSize.Height <= 0 || preview.Controls.Count != 4)
                            throw new Exception("FreeLunaOfferWindow failed borderless Capri Glass construction checks.");
                    }
                }
                finally
                {
                    Brain.Luna = lunaUrlWas;
                    lunaOfferShown = offerShownWas;
                }
                checks.Add("PASS one-time free GPT-6 Luna + fast decisions popup stays silent in tests, dismisses cleanly, enables fast decisions only, and invokes ConnectLuna on equip");
            }
            finally
            {
                ++brainLook;
                ++cloudListing;
                ++providerListing;
                foreach (System.Net.Sockets.TcpListener server in servers) server.Stop();
                CloseTalk();
                preferences = prefsWas;
                pointsShop = shopWas;
                passStopped = stoppedWas;
                brain.SetServer(serverWas, serverKeyWas);
                brain.Remote = remoteWas;
                brain.Local = localWas;
                brain.Model = modelWas;
                cloudModels = modelsWas;
                Brain.Codes = codesWas;
                Brain.Off = offWas;
                GlassSound.Main = soundsWas;
                Sfx.Level = levelWas;
                chatting = chattingWas;
                finding = findingWas;
                if (typingWas) typer.Show();
                ShowTiers();
                if (remoteWas != null) mainframe.ShowCloud(remoteWas, modelsWas);
                SavePreferences();
            }
        }
    }
#endif

    internal static class PointsChecks
    {
        private static Preferences Reload(Preferences prefs)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                DataContractJsonSerializer json = new DataContractJsonSerializer(typeof(Preferences));
                json.WriteObject(stream, prefs);
                stream.Position = 0;
                return (Preferences)json.ReadObject(stream);
            }
        }

        internal static void Off(List<string> checks, string output)
        {
            if (new Preferences().PointsOff || Reload(new Preferences()).PointsOff) throw new Exception("Points did not stay on by default.");
            DateTimeOffset now = DateTimeOffset.Now;
            Preferences prefs = new Preferences
            {
                PointsOff = true, PointsBalance = 2400, PointsTitle = 3, PointsFrame = true,
                PointsOwned = (1 << 2) | (1 << PointsShop.Frame) | (1 << PointsShop.Holo) | (1 << PointsShop.GoldSigil),
                PointsSkin = PointsShop.Holo, PointsSigil = PointsShop.GoldSigil
            };
            int requests = 0, saves = 0, posts = 0, queued = 0;
            Func<bool> allowed = MaxPass.Allowed;
            MaxPass.Transport run = MaxPass.Run;
            PointsShop shop = new PointsShop(prefs, delegate { return now; }, delegate { saves++; return true; });
            shop.SyncDir = Path.Combine(output, "points-off");
            shop.PostUi = delegate(Action action) { posts++; action(); };
            shop.Queue = delegate(WaitCallback work) { queued++; work(null); };
            try
            {
                MaxPass.Allowed = delegate { return !prefs.PointsOff; };
                MaxPass.Run = delegate(string path, string body, out int status) { requests++; status = 200; return "{\"ok\":true}"; };
                prefs.PointsProgress[PointsShop.Company] = PointsShop.Goals[PointsShop.Company] - 1;
                prefs.PointsProgress[PointsShop.Chat] = PointsShop.Goals[PointsShop.Chat] - 1;
                prefs.PointsProgress[PointsShop.Pats] = PointsShop.Goals[PointsShop.Pats] - 1;
                shop.Pulse(0, 0, true);
                now = now.AddSeconds(1);
                shop.Pulse(1000, 0, true);
                shop.SyncFromServer();
                if (shop.Pat() || shop.Board(1) || shop.Reply() || shop.Job() || shop.BeginRedeem(0) || shop.BeginFollow(0) || shop.Equip(2) || shop.SetDouble(true))
                    throw new Exception("Points off still accepted a points action.");
                if (shop.Buy(PointsShop.Frame) != MaxPass.OffMessage) throw new Exception("Points off still allowed a reward purchase.");
                int count, payout;
                Dictionary<int, int> treats;
                bool[] heads;
                if (shop.BuyTreat(0, false, out count, out treats) != MaxPass.OffMessage || shop.Gamble(1, 1, out heads, out payout))
                    throw new Exception("Points off still allowed treats or a coin toss.");
                string error;
                if (MaxPass.EnsureDevice(shop.SyncDir, out error) != null || error != MaxPass.OffMessage) throw new Exception("Points off registered a device.");
                MaxPass.RegisterInBackground(shop.SyncDir);
                PointsServerResult[] results =
                {
                    MaxPass.PointsState(shop.SyncDir), MaxPass.PointsEarn(shop.SyncDir, "mission", 0, false),
                    MaxPass.PointsBuy(shop.SyncDir, 0), MaxPass.PointsTreat(shop.SyncDir, 0), MaxPass.PointsFlip(shop.SyncDir, 1, 1)
                };
                foreach (PointsServerResult res in results)
                    if (res.Ok || res.Message != MaxPass.OffMessage) throw new Exception("A points entry point ignored the off switch.");
                MaxRedeemResult redeem = MaxPass.Redeem(shop.SyncDir, 0);
                if (redeem.Ok || redeem.Message != MaxPass.OffMessage || requests != 0 || queued != 0 || posts != 0 || saves != 0 || shop.Balance != 2400)
                    throw new Exception("Points off sent a request or changed saved points.");
                if (shop.Title != null || shop.TitleId != -1 || shop.GoldFrame || shop.Skin != -1 || shop.Sigil != -1 || shop.MaxActive || shop.MaxReady)
                    throw new Exception("Points off still exposed an equipped reward or pass.");
                prefs = Reload(prefs);
                if (!prefs.PointsOff) throw new Exception("The points off switch did not survive restart.");
                prefs.PointsOff = false;
                shop = new PointsShop(prefs, delegate { return now; }, delegate { return true; });
                if (shop.Balance != 2400 || shop.Title != "EDGERUNNER" || !shop.GoldFrame || shop.Skin != PointsShop.Holo || shop.Sigil != PointsShop.GoldSigil)
                    throw new Exception("Turning points on lost the balance or equipped rewards.");
            }
            finally { MaxPass.Allowed = allowed; MaxPass.Run = run; }
            Preferences upgrade = new Preferences { PointsBalance = 180, PointsLifetime = 240, PointsOwned = (1 << 0) | (1 << PointsShop.Frame), PointsSeal = null };
            PointsShop upgraded = new PointsShop(upgrade, delegate { return now; }, delegate { return true; });
            upgraded.ApplyServerState(new PointsServerResult { Ok = true, HasState = true, Balance = 0, Lifetime = 0, Owned = 0, Follows = 0, Milestones = 0, Flips = 0 });
            if (upgraded.Balance != 180 || upgrade.PointsLifetime != 240 || (upgrade.PointsOwned & (1 << PointsShop.Frame)) == 0)
                throw new Exception("First server sync wiped pre-seal 1.0 points or cosmetics.");
            checks.Add("PASS Points off sends zero requests for pulses, pats, board wins, replies, buys and redeems, hides rewards, keeps saved picks, and preserves 1.0 pre-seal points on virgin server sync");
        }

#if !CROSS
        internal static void Passes(List<string> checks)
        {
            DateTimeOffset now = DateTimeOffset.Now;
            const string code = "CAPRI-TEST-0000-0000-0000-0000";
            foreach (int id in new[] { 0, PointsShop.EmberFirst })
            {
                string key = Voice.Protect("sk-proj-points-old"), plan = Voice.Protect(Plans.ClaudeKey);
                Preferences prefs = new Preferences
                {
                    Tier = 2, Tiered = true, PlanPicked = true, PaidKey = key, PaidModel = "gpt-90-mini", PaidPlan = plan, PlanModel = "sonnet",
                    TextKey = plan, TextModel = "sonnet", BrainProviderKind = "claude-plan", PointsBalance = 800
                };
                PointsShop shop = new PointsShop(prefs, delegate { return now; }, delegate { return true; });
                if (!shop.UsePass(id, now.AddMinutes(42), code, "Claude plan") || !shop.MaxActive || shop.Minutes != 42 || shop.PassPill != "MAX 42m" || prefs.PaidKey != key || prefs.PaidPlan != plan)
                    throw new Exception("A pass overwrote a key or showed the wrong time.");
                prefs = Reload(prefs);
                shop = new PointsShop(prefs, delegate { return now; }, delegate { return true; });
                Cloud remote = shop.PassCloud();
                string note = id == 0 ? "Max pass: Claude Haiku 5.5, 42 min left" : "Ember pass: Meta Ember 1.1, 42 min left";
                if (!shop.MaxActive || remote == null || remote.Key != code || shop.Minutes != 42 || remote.CodeNote != note || shop.PassPill != "MAX 42m" || prefs.MaxCode == code || prefs.MaxBrain.PaidKey != key)
                    throw new Exception("Restart lost the pass, its protected key or its label.");
                WebHeaderCollection headers = new WebHeaderCollection();
                headers["capri-code-left"] = "1.25";
                remote.ReadCode(headers);
                if (remote.CodeNote != note) throw new Exception("A budget header replaced the pass note.");
                Brain brain = new Brain();
                brain.Remote = remote;
                if (brain.ThinkingOpen || brain.ThinkingWhy(ThinkingLevels.High) != "set by the " + shop.PassName + " pass") throw new Exception("A pass did not explain its Thinking setting.");
                string expected = id == 0 ? "Max is on until " + shop.MaxEnds.ToLocalTime().ToString("t") + ". I'm on Claude now." : "Ember 1.1 is on until " + shop.MaxEnds.ToLocalTime().ToString("t") + ".";
                if (shop.ReadyLine != expected) throw new Exception("The pass line did not use local time.");
                DateTimeOffset start = now;
                now = now.AddMinutes(43);
                if (shop.MaxActive || shop.StopPass(false) != (id == 0 ? "Max" : "Ember") + " pass ended. I'm back on Claude plan.") throw new Exception("An expired pass stayed active or lost its ending line.");
                if (prefs.Tier != 2 || !prefs.PlanPicked || prefs.PaidKey != key || prefs.PaidModel != "gpt-90-mini" || prefs.PaidPlan != plan || prefs.PlanModel != "sonnet" || prefs.TextKey != plan || prefs.TextModel != "sonnet" || prefs.BrainProviderKind != "claude-plan" || prefs.MaxBrain != null || prefs.MaxCode != null || prefs.MaxUntil != 0)
                    throw new Exception("Expiry did not restore the exact saved brain.");
                now = start;
                if (!shop.UsePass(id, now.AddHours(5), code, "Claude plan") || shop.PassPill != "MAX 5h") throw new Exception("A long pass did not show hours.");
                prefs.PointsOff = true;
                if (shop.MaxActive) throw new Exception("Points off left a pass active.");
                shop.StopPass(true);
                if (prefs.PaidKey != key || prefs.Tier != 2 || !prefs.PlanPicked || shop.MaxNote != "Your Max pass was stopped.") throw new Exception("Points off lost the old brain.");
            }
            Cloud ordinary = new Cloud(code, null);
            WebHeaderCollection budget = new WebHeaderCollection();
            budget["capri-code-left"] = "1.25";
            ordinary.ReadCode(budget);
            if (!ordinary.CodeNote.Contains("$1.25 left")) throw new Exception("An ordinary Capri code lost its budget note.");
            Preferences unsaved = new Preferences { Tier = 1, PlanPicked = true, PaidKey = "protected-old-key", PaidModel = "old-model" };
            PointsShop refused = new PointsShop(unsaved, delegate { return now; }, delegate { return false; });
            if (refused.UsePass(0, now.AddHours(1), code, "Gemini") || refused.HasPass || unsaved.Tier != 1 || !unsaved.PlanPicked || unsaved.PaidKey != "protected-old-key" || unsaved.PaidModel != "old-model")
                throw new Exception("An unsaved pass changed the old brain.");
            checks.Add("PASS Max and Ember survive restart, keep protected old keys, show minutes and models, and restore the exact brain on expiry or points off");
        }
#endif

        internal static void Missions(List<string> checks)
        {
            DateTimeOffset now = new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.FromHours(11));
            long ms = 0;
            int saves = 0;
            Preferences prefs = new Preferences();
            PointsShop shop = new PointsShop(prefs, delegate { return now; }, delegate { saves++; return true; });
            Action<int, long, bool> pulse = delegate(int gap, long idle, bool awake)
            {
                now = now.AddMilliseconds(gap);
                ms += gap;
                shop.Pulse(ms, idle, awake);
            };
            pulse(0, 300000, true);
            pulse(5000, 305000, true);
            if (shop.Status(PointsShop.Company, now) != "Paused while you're away") throw new Exception("Away company time did not say it was paused.");
            pulse(1000, 0, false);
            pulse(5000, 0, false);
            if (shop.Status(PointsShop.Company, now) != "Paused while she's asleep or hidden") throw new Exception("Sleep or Hide did not pause company time.");
            pulse(1000, 0, true);
            pulse(5001, 0, true);
            pulse(1000, -1, true);
            pulse(1000, 0, true);
            shop.BreakCompany();
            pulse(1000, 0, true);
            if (shop.Progress(PointsShop.Company) != 0 || saves != 0) throw new Exception("Away, asleep, hidden or a long gap earned company time.");
            for (int i = 0; i < 11; i++) pulse(5000, 0, true);
            if (saves != 0 || shop.Progress(PointsShop.Company) != 55000) throw new Exception("Company progress did not count toward its minute save.");
            pulse(5000, 0, true);
            if (saves != 1 || shop.Progress(PointsShop.Company) != 60000) throw new Exception("A minute of company did not save.");
            for (int hour = 1; hour <= 9; hour++)
            {
                for (int i = hour == 1 ? 12 : 0; i < 720; i++) pulse(5000, 0, true);
                if (shop.Balance != Math.Min(hour, 8) * 5 || shop.Today(PointsShop.Company, now) != Math.Min(hour, 8))
                    throw new Exception("Company paid the wrong amount or went past eight hours.");
            }
            if (shop.Status(PointsShop.Company, now) != "Done for today, back at midnight" || shop.Progress(PointsShop.Company) != 0)
                throw new Exception("Company kept progress past the daily limit.");
            checks.Add("PASS Points company counts active time, skips long gaps, saves each minute and stops at eight hours");

            for (int i = 1; i <= 60; i++)
            {
                if (!shop.Reply() || shop.Balance != 40 + i / 10 * 5 || shop.Today(PointsShop.Chat, now) != i / 10 || shop.Progress(PointsShop.Chat) != i % 10)
                    throw new Exception("Chat did not earn five per ten finished replies.");
            }
            if (shop.Reply() || shop.Balance != 70) throw new Exception("Chat went past six payouts.");
            for (int i = 1; i <= 15; i++)
            {
                if (!shop.Pat() || shop.Balance != 70 + i / 5 * 3 || shop.Today(PointsShop.Pats, now) != i / 5)
                    throw new Exception("Pats did not earn three per five accepted pats.");
                now = now.AddSeconds(9);
                if (i < 15 && (shop.Status(PointsShop.Pats, now) != "Cooldown 0:21" || shop.Pat() || shop.Progress(PointsShop.Pats) != i % 5))
                    throw new Exception("A pat counted before thirty seconds passed.");
                now = now.AddSeconds(21);
            }
            shop.Pat();
            if (shop.Balance != 79 || shop.Today(PointsShop.Pats, now) != 3) throw new Exception("Pats went past three payouts.");
            checks.Add("PASS Points chat and pats pay their set rates, enforce the pat cooldown and stop at their daily limits");

            int saved = saves;
            if (shop.Board(0) || !shop.Board(1) || shop.Balance != 86 || saves != saved + 1)
                throw new Exception("An unfinished board paid or a win did not save both awards together.");
            for (int i = 2; i <= 5; i++)
                if (!shop.Board(i % 2 == 0 ? 2 : 3) || shop.Balance != 86 + (i - 1) * 4 || shop.Today(PointsShop.Finish, now) != i)
                    throw new Exception("Finished losses and draws did not each pay four points.");
            if (shop.Board(3) || shop.Balance != 102) throw new Exception("Board finishes went past five payouts.");
            for (int i = 2; i <= 5; i++)
                if (!shop.Board(1) || shop.Balance != 102 + (i - 1) * 3 || shop.Today(PointsShop.Win, now) != i)
                    throw new Exception("Wins did not each pay three points independently of the finish cap.");
            shop.Board(1);
            if (shop.Balance != 114 || shop.Today(PointsShop.Win, now) != 5) throw new Exception("Wins went past five payouts.");
            for (int i = 1; i <= 4; i++)
                if (!shop.Job() || shop.Balance != 114 + i * 6 || shop.Today(PointsShop.Computer, now) != i)
                    throw new Exception("Her Computer did not pay six points per finished job.");
            if (shop.Job() || shop.Balance != 138 || prefs.PointsLifetime != 138) throw new Exception("Her Computer went past four jobs or the day did not add up to 138 points.");

            checks.Add("PASS Points board finishes, wins and jobs pay their set rates and honor each cap");

            now = new DateTimeOffset(now.Date, now.Offset).AddDays(1).AddSeconds(-2);
            shop.BreakCompany();
            pulse(0, 0, true);
            pulse(5000, 0, true);
            for (int i = 0; i < PointsShop.Missions.Length; i++)
                if (shop.Today(i, now) != 0) throw new Exception("A mission's count did not reset at local midnight.");
            if (shop.Progress(PointsShop.Company) != 3000 || shop.Balance != 138) throw new Exception("Company credited the capped part of its midnight interval or lost the new day.");
            now = new DateTimeOffset(now.Date, now.Offset).AddDays(1).AddSeconds(-9);
            for (int i = 0; i < 9; i++) shop.Reply();
            if (!shop.Pat()) throw new Exception("A new day did not accept a pat.");
            now = now.AddSeconds(9);
            if (shop.Pat() || shop.Progress(PointsShop.Pats) != 1 || shop.Status(PointsShop.Pats, now) != "Cooldown 0:21")
                throw new Exception("Midnight dropped an unfinished pat mission or reset its cooldown.");
            if (!shop.Reply() || shop.Today(PointsShop.Chat, now) != 1 || shop.Balance != 143)
                throw new Exception("The first reply after midnight did not finish the carried chat progress.");
            now = now.AddSeconds(21);
            if (!shop.Pat() || shop.Progress(PointsShop.Pats) != 2) throw new Exception("A pat still could not count after its cooldown.");

            now = new DateTimeOffset(now.Date, now.Offset).AddDays(1).AddSeconds(-1);
            shop.BreakCompany();
            pulse(0, 0, true);
            prefs.PointsProgress[PointsShop.Company] = 3599000;
            pulse(2000, 0, true);
            if (shop.Balance != 148 || shop.Today(PointsShop.Company, now) != 0 || shop.Progress(PointsShop.Company) != 1000)
                throw new Exception("Company charged the last second before midnight to the new day's count.");
            checks.Add("PASS Points reset daily counts at local midnight and keep partial progress and cooldowns");
        }

        internal static void Double(List<string> checks)
        {
            DateTimeOffset now = new DateTimeOffset(2026, 12, 5, 23, 59, 0, TimeSpan.FromHours(11));
            Preferences prefs = new Preferences { PointsBalance = 85 };
            PointsRandom coin = new PointsRandom(1, 0);
            List<PointsPay> pays = new List<PointsPay>();
            bool save = true;
            PointsShop shop = new PointsShop(prefs, delegate { return now; }, delegate { return save; }, null, pays.Add, coin);
            if (shop.Double || shop.FlipsLeft(now) != 10 || !shop.SetDouble(true)) throw new Exception("Double or Nothing did not start off with 10 flips.");
            for (int i = 1; i <= 5; i++)
            {
                int before = shop.Balance;
                if (!shop.Board(1) || pays.Count != 2 * i || pays[2 * i - 2].Flip != 2 || pays[2 * i - 2].Gain != 8 ||
                    pays[2 * i - 1].Flip != 0 || pays[2 * i - 1].Gain != 0 || shop.Balance != before + 8 ||
                    shop.FlipsLeft(now) != 10 - 2 * i || shop.Today(PointsShop.Finish, now) != i || shop.Today(PointsShop.Win, now) != i)
                    throw new Exception("The two board payouts did not flip once each and keep their normal daily counts.");
            }
            if (!shop.Job() || shop.Balance != 131 || shop.TodayTotal(now) != 46 || coin.Picks != 10 ||
                pays[10].Flip != -1 || pays[10].Gain != 6 || shop.FlipsLeft(now) != 0)
                throw new Exception("The payout after the tenth flip did not pay normally.");
            now = now.AddMinutes(1);
            if (shop.FlipsLeft(now) != 10 || shop.TodayTotal(now) != 0 || shop.Today(PointsShop.Finish, now) != 0)
                throw new Exception("Flip allowance, points earned or mission counts crossed midnight.");
            save = false;
            if (shop.Job() || shop.Balance != 131 || shop.FlipsLeft(now) != 10 || pays.Count != 11 || shop.Today(PointsShop.Computer, now) != 0)
                throw new Exception("A failed flip save still changed points, counts or messages.");
            save = true;
            if (!shop.Job() || pays[11].Flip != 0 || shop.Balance != 131 || shop.FlipsLeft(now) != 9)
                throw new Exception("A loss took points from the balance.");
            if (!shop.SetDouble(false) || !shop.Job() || pays[12].Flip != -1 || shop.Balance != 137 || shop.FlipsLeft(now) != 9)
                throw new Exception("Turning the switch off still used a flip.");
            checks.Add("PASS Points flip only the new payout, use ten flips per day and leave the mission limits alone");
        }

        internal static void ProofRecovery(List<string> checks, string output)
        {
            Func<bool> allowedWas = MaxPass.Allowed;
            MaxPass.Transport runWas = MaxPass.Run;
            Func<long> clockWas = MaxPass.UtcNowMs;
            string dir = Path.Combine(output, "max-proof-recovery");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            try
            {
                MaxPass.Allowed = delegate { return true; };
                MaxPass.ResetClockOffset();
                long serverNow = 1797500000000L;
                long localClock = serverNow - 10800000L; // 3 hours behind server
                MaxPass.UtcNowMs = delegate { return localClock; };

                const string id1 = "11111111-1111-4111-8111-111111111111";
                const string id2 = "22222222-2222-4222-8222-222222222222";
                const string id3 = "33333333-3333-4333-8333-333333333333";
                string registeredPub = null;
                string activeId = id1;
                int deviceCalls = 0, treatCalls = 0, stateCalls = 0;
                bool forceReplay = false;
                Regex tsRx = new Regex("\"timestamp\"\\s*:\\s*(\\d+)");
                Regex pubRx = new Regex("\"public_key\"\\s*:\\s*\"([^\"]+)\"");
                Regex devRx = new Regex("\"device\"\\s*:\\s*\"([^\"]+)\"");

                MaxPass.Run = delegate(string path, string body, out int status)
                {
                    if (path == "/max/device")
                    {
                        deviceCalls++;
                        Match pm = pubRx.Match(body);
                        registeredPub = pm.Success ? pm.Groups[1].Value : null;
                        status = 200;
                        return "{\"device\":\"" + activeId + "\"}";
                    }
                    if (path == "/points/treat") treatCalls++;
                    if (path == "/points/state") stateCalls++;
                    if (forceReplay)
                    {
                        status = 401;
                        return "{\"error\":\"bad_proof\",\"reason\":\"replay\",\"server_time\":" + serverNow + ",\"message\":\"That device proof was refused.\"}";
                    }
                    Match tm = tsRx.Match(body);
                    long sentTs = tm.Success ? long.Parse(tm.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
                    if (Math.Abs(serverNow - sentTs) > 120000)
                    {
                        status = 401;
                        return "{\"error\":\"bad_proof\",\"reason\":\"clock_skew\",\"server_time\":" + serverNow + ",\"message\":\"Your PC clock is out of sync. Sync your system time and try again.\"}";
                    }
                    Match dm = devRx.Match(body);
                    string sentDev = dm.Success ? dm.Groups[1].Value : "";
                    if (sentDev != activeId)
                    {
                        status = 401;
                        return "{\"error\":\"bad_proof\",\"reason\":\"key_mismatch\",\"server_time\":" + serverNow + ",\"message\":\"That device proof was refused.\"}";
                    }
                    status = 200;
                    return "{\"ok\":true,\"balance\":345,\"lifetime\":500,\"treat\":0,\"count\":1,\"treats\":{\"0\":1}}";
                };

                // 1) Clock 3 hours behind: first /points/treat gets clock_skew, auto-syncs and retries to 200; next call succeeds on try 1.
                PointsServerResult treatRes = MaxPass.PointsTreat(dir, 0);
                if (!treatRes.Ok || treatRes.Balance != 345 || treatCalls != 2 || deviceCalls != 1 || string.IsNullOrEmpty(registeredPub))
                    throw new Exception("Clock-skew auto-sync failed: ok=" + treatRes.Ok + ", treatCalls=" + treatCalls + ", deviceCalls=" + deviceCalls);
                PointsServerResult stateRes = MaxPass.PointsState(dir);
                if (!stateRes.Ok || stateCalls != 1)
                    throw new Exception("Cached clock offset was not reused on the next request: stateCalls=" + stateCalls);

                // 2) Corrupt max-device.key while max-device.id remains: regenerates key, backs up id1 -> max-device.id.old, registers id2.
                activeId = id2;
                File.WriteAllBytes(Path.Combine(dir, "max-device.key"), new byte[] { 1, 2, 3, 4 });
                PointsServerResult afterCorrupt = MaxPass.PointsState(dir);
                string savedId2 = File.ReadAllText(Path.Combine(dir, "max-device.id")).Trim();
                string backedUp = File.ReadAllText(Path.Combine(dir, "max-device.id.old"));
                if (!afterCorrupt.Ok || savedId2 != id2 || backedUp.IndexOf(id1, StringComparison.Ordinal) < 0 || deviceCalls != 2)
                    throw new Exception("Corrupted device key did not recover cleanly: id=" + savedId2 + ", old=" + backedUp + ", deviceCalls=" + deviceCalls);

                // 3) Pre-upgrade mismatched install (no max-device.pub yet, server rejects id2 with key_mismatch): recovers via /max/device to id3 and retries.
                File.Delete(Path.Combine(dir, "max-device.pub"));
                activeId = id3;
                int beforeTreat = treatCalls;
                PointsServerResult afterMismatch = MaxPass.PointsTreat(dir, 0);
                string savedId3 = File.ReadAllText(Path.Combine(dir, "max-device.id")).Trim();
                string backedUp2 = File.ReadAllText(Path.Combine(dir, "max-device.id.old"));
                if (!afterMismatch.Ok || savedId3 != id3 || !File.Exists(Path.Combine(dir, "max-device.pub")) || treatCalls != beforeTreat + 2 || backedUp2.IndexOf(id2, StringComparison.Ordinal) < 0)
                    throw new Exception("Server key_mismatch did not auto-recover: ok=" + afterMismatch.Ok + ", id=" + savedId3 + ", treatCalls=" + treatCalls);

                // 4) Replay refusal does not overwrite max-device.id or call /max/device.
                forceReplay = true;
                int devBeforeReplay = deviceCalls;
                PointsServerResult replayRes = MaxPass.PointsState(dir);
                if (replayRes.Ok || deviceCalls != devBeforeReplay || File.ReadAllText(Path.Combine(dir, "max-device.id")).Trim() != id3)
                    throw new Exception("Replay refusal unexpectedly re-registered or modified max-device.id.");

                checks.Add("PASS Max device proof recovery: clock skew auto-syncs and caches offset, corrupt or mismatched keys re-register while preserving max-device.id.old, and replays never overwrite the device ID");
            }
            finally
            {
                MaxPass.Allowed = allowedWas;
                MaxPass.Run = runWas;
                MaxPass.UtcNowMs = clockWas;
                MaxPass.ResetClockOffset();
            }
        }
    }
}
