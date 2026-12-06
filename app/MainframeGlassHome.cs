using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Preferences
    {
        [DataMember(EmitDefaultValue = false)] public string HomeRecent;
        [DataMember(EmitDefaultValue = false)] public int PointsBalance;
        [DataMember(EmitDefaultValue = false)] public int PointsLifetime;
        [DataMember(EmitDefaultValue = false)] public int[] PointsProgress;
        [DataMember(EmitDefaultValue = false)] public int[] PointsToday;
        [DataMember(EmitDefaultValue = false)] public int PointsDay;
        [DataMember(EmitDefaultValue = false)] public long PointsPatUntil;
        [DataMember(EmitDefaultValue = false)] public int PointsOwned;
        [DataMember(EmitDefaultValue = false)] public int PointsTitle;
        [DataMember(EmitDefaultValue = false)] public bool PointsFrame;
        [DataMember(EmitDefaultValue = false)] public bool PointsDouble;
        [DataMember(EmitDefaultValue = false)] public int PointsFlips;
        [DataMember(EmitDefaultValue = false)] public long PointsPayouts;
        [DataMember(EmitDefaultValue = false)] public int? PointsEarned;
        [DataMember(EmitDefaultValue = false)] public int PointsFollows;
        [DataMember(EmitDefaultValue = false)] public int PointsMilestones;
        [DataMember(EmitDefaultValue = false)] public int PointsWins;
        [DataMember(EmitDefaultValue = false)] public int PointsPats;
        [DataMember(EmitDefaultValue = false)] public int PointsStreak;
        [DataMember(EmitDefaultValue = false)] public int PointsStreakDay;
        [DataMember(EmitDefaultValue = false)] public int PointsSkin;
        [DataMember(EmitDefaultValue = false)] public int PointsSigil;
        [DataMember(EmitDefaultValue = false)] public int PointsAboveMode;
        [DataMember(EmitDefaultValue = false)] public string PointsSeal;
        [DataMember(EmitDefaultValue = false)] public bool PeekOff;
    }

    internal sealed partial class Companion
    {
        internal string GlassHomeBrain()
        {
            return BrainProviders.GlassHomeBrainLabel(preferences, brain.Remote, brain.Server);
        }

        internal string GlassHomeVoice()
        {
            if (preferences.Silent) return "OFF";
            if (voice.Key != null && !preferences.Quiet) return "CLOUD";
            if (preferences.ServerVoice) return ServerInCloud ? "CLOUD" : "CUSTOM · LOCAL";
            return "HER OWN · LOCAL";
        }

        internal string GlassHomeHearing() { return HearingStatus.Choices[HearingChoice].ToUpperInvariant(); }

        internal string GlassHomeSecurity() { return Security.PresetName.ToUpperInvariant(); }

        internal string GlassHomeRecent
        {
            get { return preferences.HomeRecent ?? ""; }
            set { preferences.HomeRecent = string.IsNullOrEmpty(value) ? null : value; SavePreferences(); }
        }

        internal void GlassHomeMenu(string name, Point at)
        {
            foreach (ToolStripItem item in menu.Items)
            {
                ToolStripMenuItem top = item as ToolStripMenuItem;
                if (top == null || top.Text != name || top.DropDownItems.Count == 0) continue;
                top.DropDown.Show(at);
                return;
            }
        }

        internal void GlassHomePage(string which)
        {
            if (which == "report") OpenPage(IssuesPage);
            else if (which == "privacy") OpenPage(PrivacyPage);
            else if (which == "discord") OpenPage(DiscordPage);
            else if (which == "modrules") OpenPage(ModRulesPage);
        }

        internal void GlassHomeErrors() { CopyErrors(); }

        internal void GlassHomeCommands() { Commands.Write(); OpenFiles(2); }
    }

    internal sealed partial class Mainframe
    {
        internal void GlassMakeCompanion() { MakeCompanion(); }

        internal void GlassMix() { OpenMix(); }
    }

    internal sealed class GlassTool
    {
        internal readonly string Id, Name, Icon, Caption, When;
        internal readonly int Cat;

        internal GlassTool(string id, string name, int cat, string icon, string caption, string when = null)
        {
            Id = id;
            Name = name;
            Cat = cat;
            Icon = icon;
            Caption = caption;
            When = when;
        }
    }

    internal struct PointsPay
    {
        internal readonly string Source;
        internal readonly int Before, After, Flip;
        internal int Gain { get { return After - Before; } }

        internal PointsPay(string source, int before, int after, int flip)
        {
            Source = source;
            Before = before;
            After = after;
            Flip = flip;
        }

        internal string Result { get { return Flip == 0 ? "\u00d70" : "\u00d72"; } }
        internal string Chip { get { return (Flip < 0 ? "+" + Gain + " \u00b7 " : Result + " \u00b7 +" + Gain + " ") + Source; } }
    }

    internal sealed class PointsFollow
    {
        internal readonly string Name, Url, Target, State;
        internal readonly int Pay;
        internal readonly ServiceLogo Logo;
        private GlassPath shape;

        internal PointsFollow(string name, string url, string target, string state, int pay, ServiceLogo logo)
        {
            Name = name;
            Url = url;
            Target = target;
            State = state;
            Pay = pay;
            Logo = logo;
        }

        internal GlassPath Shape
        {
            get
            {
                if (shape != null || Logo == null) return shape;
                GlassPath path = new GlassPath();
                foreach (ServiceLogo.Figure figure in Logo.Figures)
                {
                    path.Move((float)figure.X, (float)figure.Y);
                    foreach (double[] step in figure.Steps)
                    {
                        if (step.Length == 6) path.Cubic((float)step[0], (float)step[1], (float)step[2], (float)step[3], (float)step[4], (float)step[5]);
                        else path.Line((float)step[step.Length - 2], (float)step[step.Length - 1]);
                    }
                    if (figure.Closed) path.Close();
                }
                shape = path;
                return shape;
            }
        }

        internal Color Ink
        {
            get
            {
                Color brand = Logo == null ? Color.White : ColorTranslator.FromHtml(Logo.Hex);
                return brand.R + brand.G + brand.B < 120 ? GlassUi.White : brand;
            }
        }

        internal string Question
        {
            get
            {
                if (State == "Joined")
                    return "Does the screenshot clearly show the signed-in viewer inside " + Target + " (" + Url + ") in a " + State + " state — i.e., viewing the server's channels, chat, or members with the server name visible in the top-left header or sidebar (not an invite screen or Join button)? Answer yes if they are clearly inside the server. Otherwise answer no.";
                return "Does the screenshot clearly show " + Target + " (" + Url + ") and a " + State + " state for that same account or server? Answer yes only if both are visible and the state belongs to the signed-in viewer. An invite or a button to follow or join is not enough. Otherwise answer no.";
            }
        }
    }

    internal sealed class PointsShop
    {
        internal static readonly bool FundedMax = true;
        internal const int Company = 0, Chat = 1, Pats = 2, Finish = 3, Win = 4, Computer = 5;
        internal const int Frame = 4, Gunmetal = 5, Chrome = 6, GoldCoin = 7, Holo = 8, Cyan = 9, Salmon = 10, GoldSigil = 11;
        internal const int BoardWins = 0, Streak = 1, HeadPats = 2, FirstPass = 3, DailyMax = 138, DailyFlips = 10;
        internal const string SaveNote = "Couldn't save your points. Nothing changed.";
        internal const string PassLock = "Max passes open soon", PassServer = "The pass server isn't live yet";
        internal const string Checking = "CHECKING", Done = "DONE", NoFollow = "Couldn\u2019t see a follow. Try again", Blind = "Her brain can't see your screen yet";
        private const int Away = 5 * 60 * 1000, Gap = 5000, SaveEvery = 60000;

        internal static readonly string[] Missions = { "Keep her company", "Chat", "Head pats", "Finish a board game", "Win a board game", "Her Computer" };
        internal static readonly string[] Sources = { "COMPANY", "CHAT", "HEAD PATS", "BOARD GAME", "BOARD WIN", "HER COMPUTER" };
        internal static readonly int[] Pay = { 5, 5, 3, 4, 3, 6 };
        internal static readonly int[] Goals = { 3600000, 10, 5, 1, 1, 1 };
        internal static readonly int[] Limits = { 8, 6, 3, 5, 5, 4 };
        internal static readonly string[] Rewards = { "CHOOM", "NETRUNNER", "EDGERUNNER", "LEGEND", "GOLD FRAME", "GUNMETAL", "CHROME", "GOLD", "HOLO", "CYAN", "SALMON", "GOLD" };
        internal static readonly int[] Prices = { 150, 300, 500, 900, 1200, 0, 300, 600, 900, 0, 300, 500 };
        internal static readonly string[] Passes = { "1 HOUR", "1 DAY" };
        internal static readonly int[] PassPrices = { 80, 290 }, PassReplies = { 150, 600 };
        internal static readonly PointsFollow[] Follows =
        {
            new PointsFollow("Join the Capri Discord", Companion.DiscordPage, "the Capri Discord server (Dopamine Distributors)", "Joined", 75, ServiceLogo.Discord),
            new PointsFollow("Follow on TikTok", "https://www.tiktok.com/@lachysdev", "the TikTok profile @lachysdev", "Following", 25, ServiceLogo.TikTok),
            new PointsFollow("Follow on X", "https://x.com/lachysdev", "the X profile @lachysdev", "Following", 25, ServiceLogo.X),
            new PointsFollow("Follow Yoplaxs on Roblox", "https://www.roblox.com/users/239340982/profile", "the Roblox profile of Yoplaxs", "Following", 25, ServiceLogo.Roblox),
            new PointsFollow("Follow the animator @_0.qewiw.0_", "https://www.tiktok.com/@_0.qewiw.0_", "the TikTok profile @_0.qewiw.0_", "Following", 25, ServiceLogo.TikTok),
            new PointsFollow("Star Capri on GitHub", "https://github.com/lachydotmcg/capri-desktop", "the GitHub repository lachydotmcg/capri-desktop", "Starred", 25, ServiceLogo.GitHub),
            new PointsFollow("Follow lachydotmcg on GitHub", "https://github.com/lachydotmcg", "the GitHub profile lachydotmcg", "Following", 25, ServiceLogo.GitHub)
        };
        internal static readonly string[] Milestones = { "10 board wins", "7 days in a row", "100 head pats", "First Max pass" };
        internal static readonly int[] MileGoals = { 10, 7, 100, 1 }, MilePay = { 50, 70, 30, 20 }, MileOrder = { FirstPass, BoardWins, Streak, HeadPats };

        private readonly Preferences prefs;
        private readonly Func<DateTimeOffset> time;
        private readonly Func<bool> save;
        private readonly Action changed;
        private readonly Action<PointsPay> paid;
        private readonly Random random;
        private readonly string[] followNotes = new string[Follows.Length];
        private long last = -1, idle = -1;
        private int lastDay, sinceSave;
        private bool awake;

        internal PointsShop(Preferences prefs, Func<DateTimeOffset> time, Func<bool> save, Action changed = null, Action<PointsPay> paid = null, Random random = null)
        {
            this.prefs = prefs;
            this.time = time;
            this.save = save;
            this.changed = changed;
            this.paid = paid;
            this.random = random;
            Array.Resize(ref prefs.PointsProgress, Missions.Length);
            Array.Resize(ref prefs.PointsToday, Missions.Length);
        }

        internal int Balance { get { return Math.Max(0, prefs.PointsBalance); } }
        internal string BalanceText { get { return Balance.ToString("N0"); } }
        internal int TitleId { get { return prefs.PointsTitle - 1; } }
        internal string Title { get { int id = prefs.PointsTitle - 1; return id >= 0 && id < Frame && Equipped(id) ? Rewards[id] : null; } }
        internal bool GoldFrame { get { return Equipped(Frame); } }
        internal int Skin { get { return BoughtLook(prefs.PointsSkin, Gunmetal, Holo); } }
        internal int Sigil { get { return BoughtLook(prefs.PointsSigil, Cyan, GoldSigil); } }
        internal bool Double { get { return prefs.PointsDouble; } }
        internal string Note { get; private set; }
        internal int LastFlip = -1, LastGain;
        internal DateTimeOffset Now { get { return time(); } }
        internal DateTimeOffset MaxEnds { get; set; }
        internal bool Redeeming { get; private set; }
        internal string MaxNote { get; private set; }
        internal bool MaxActive { get { return FundedMax && MaxEnds > Now; } }
        internal bool MaxReady { get { return FundedMax && !MaxActive && !Redeeming && Balance >= PassPrices[0]; } }
        internal bool CanBuyPass(int id) { return MaxReady && id >= 0 && id < PassPrices.Length && Balance >= PassPrices[id]; }

        internal string SyncDir;
        internal Action<Action> PostUi;
        internal bool HasServer { get { return !string.IsNullOrEmpty(SyncDir); } }

        internal void CheckLocalSeal()
        {
            if (string.IsNullOrEmpty(prefs.PointsSeal)) return;
            if (MaxPass.VerifyLocal(prefs.PointsSeal, prefs.PointsBalance, prefs.PointsLifetime, prefs.PointsOwned, prefs.PointsFollows, prefs.PointsMilestones)) return;
            prefs.PointsBalance = 0;
            prefs.PointsLifetime = 0;
            prefs.PointsOwned = 0;
            prefs.PointsTitle = 0;
            prefs.PointsFrame = false;
            prefs.PointsSkin = 0;
            prefs.PointsSigil = 0;
            Write();
            Changed();
        }

        internal void ApplyServerState(PointsServerResult res)
        {
            if (res == null || !res.HasState) return;
            prefs.PointsBalance = Math.Max(0, res.Balance);
            prefs.PointsLifetime = Math.Max(0, res.Lifetime);
            prefs.PointsOwned = res.Owned;
            prefs.PointsFollows = res.Follows;
            prefs.PointsMilestones = res.Milestones;
            prefs.PointsFlips = res.Flips;
            if (res.Today != null && res.Today.Length == Missions.Length)
            {
                prefs.PointsDay = Day(Now);
                Array.Copy(res.Today, prefs.PointsToday, Missions.Length);
                prefs.PointsEarned = null;
            }
            Write();
            Changed();
        }

        internal void ApplyServerBalance(int balance)
        {
            prefs.PointsBalance = Math.Max(0, balance);
            Write();
            Changed();
        }

        internal void SyncFromServer()
        {
            string dir = SyncDir;
            Action<Action> post = PostUi;
            if (string.IsNullOrEmpty(dir) || post == null) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                PointsServerResult res = MaxPass.PointsState(dir);
                if (res != null && res.HasState) post(delegate { ApplyServerState(res); });
            });
        }

        private void SyncEarn(string kind, int id, bool doubleFlip)
        {
            string dir = SyncDir;
            Action<Action> post = PostUi;
            if (string.IsNullOrEmpty(dir) || post == null) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                PointsServerResult res = MaxPass.PointsEarn(dir, kind, id, doubleFlip);
                if (res != null && res.HasState) post(delegate { ApplyServerState(res); });
            });
        }

        internal bool BeginRedeem(int id)
        {
            if (!CanBuyPass(id)) return false;
            Redeeming = true;
            MaxNote = "Redeeming Max pass...";
            Changed();
            return true;
        }

        internal void FinishRedeem(int id, DateTimeOffset expires, int? serverBalance = null)
        {
            Redeeming = false;
            Snapshot before = new Snapshot(prefs);
            int price = id >= 0 && id < PassPrices.Length ? PassPrices[id] : 0;
            if (serverBalance.HasValue) prefs.PointsBalance = Math.Max(0, serverBalance.Value);
            else if (price > 0 && prefs.PointsBalance >= price) prefs.PointsBalance -= price;
            MaxEnds = expires;
            MaxNote = "Max pass active!";
            List<PointsPay> pays = new List<PointsPay>();
            bool firstPassMile = false;
            if ((prefs.PointsMilestones & (1 << FirstPass)) == 0)
            {
                firstPassMile = true;
                prefs.PointsMilestones |= 1 << FirstPass;
                int beforeBal = Balance;
                prefs.PointsBalance = beforeBal + MilePay[FirstPass];
                prefs.PointsLifetime += MilePay[FirstPass];
                pays.Add(new PointsPay("FIRST MAX PASS", beforeBal, Balance, -1));
            }
            Commit(before, pays.Count > 0 ? pays : null);
            if (firstPassMile) SyncEarn("milestone", FirstPass, false);
        }

        internal void FailRedeem(string message, int? serverBalance = null)
        {
            Redeeming = false;
            if (serverBalance.HasValue) ApplyServerBalance(serverBalance.Value);
            MaxNote = string.IsNullOrEmpty(message) ? "Couldn't redeem right now." : message;
            Changed();
        }

        private static int Day(DateTimeOffset now) { return Day(now.Date); }
        private static int Day(DateTime date) { return date.Year * 10000 + date.Month * 100 + date.Day; }
        private static int Yesterday(int day) { return Day(new DateTime(day / 10000, day / 100 % 100, day % 100).AddDays(-1)); }

        private int Count(int mission, int day) { return prefs.PointsDay == day ? prefs.PointsToday[mission] : 0; }
        internal int Today(int mission, DateTimeOffset now) { return Count(mission, Day(now)); }
        internal int Progress(int mission) { return prefs.PointsProgress[mission]; }

        private int Earned()
        {
            if (prefs.PointsEarned.HasValue) return prefs.PointsEarned.Value;
            int sum = 0;
            for (int i = 0; i < Pay.Length; i++) sum += Math.Max(0, Math.Min(Limits[i], prefs.PointsToday[i])) * Pay[i];
            return sum;
        }

        internal int TodayTotal(DateTimeOffset now) { return prefs.PointsDay == Day(now) ? Math.Min(DailyMax, Earned()) : 0; }
        internal int FlipsLeft(DateTimeOffset now) { return prefs.PointsDay == Day(now) ? Math.Max(0, DailyFlips - prefs.PointsFlips) : DailyFlips; }

        private void NewDay(int day)
        {
            if (prefs.PointsDay == day) return;
            prefs.PointsDay = day;
            prefs.PointsEarned = 0;
            prefs.PointsFlips = 0;
            Array.Clear(prefs.PointsToday, 0, prefs.PointsToday.Length);
        }

        private int Cooldown(DateTimeOffset now)
        {
            long ticks = now.UtcDateTime.Ticks;
            return prefs.PointsPatUntil <= ticks ? 0 : (int)Math.Min(30, Math.Ceiling((prefs.PointsPatUntil - ticks) / (double)TimeSpan.TicksPerSecond));
        }

        internal string Status(int mission, DateTimeOffset now)
        {
            if (Today(mission, now) >= Limits[mission]) return "Done for today, back at midnight";
            if (mission == Company)
            {
                if (idle < 0 || idle >= Away) return "Paused while you're away";
                if (!awake) return "Paused while she's asleep or hidden";
            }
            if (mission == Pats)
            {
                int left = Cooldown(now);
                if (left > 0) return "Cooldown 0:" + left.ToString("00");
            }
            return null;
        }

        internal bool SetDouble(bool on)
        {
            if (on == Double) return true;
            Snapshot before = new Snapshot(prefs);
            prefs.PointsDouble = on;
            return Commit(before);
        }

        internal bool Gamble(int stake, int coins, out bool[] heads, out int payout, Random rng = null)
        {
            heads = null;
            payout = 0;
            if (coins < 1 || coins > 3 || stake <= 0 || stake > Balance) return false;
            Random r = rng ?? random ?? new Random(Guid.NewGuid().GetHashCode());
            bool[] roll = new bool[coins];
            bool allHeads = true;
            for (int i = 0; i < coins; i++)
            {
                roll[i] = r.Next(2) == 0;
                if (!roll[i]) allHeads = false;
            }
            int mult = 1 << coins;
            long won = allHeads ? (long)stake * mult : 0;
            Snapshot before = new Snapshot(prefs);
            long next = (long)prefs.PointsBalance - stake + won;
            prefs.PointsBalance = (int)Math.Max(0, Math.Min(int.MaxValue, next));
            if (won > stake)
                prefs.PointsLifetime = (int)Math.Min(int.MaxValue, (long)prefs.PointsLifetime + (won - stake));
            if (!Commit(before)) return false;
            heads = roll;
            payout = (int)Math.Min(int.MaxValue, won);
            return true;
        }

        private void Credit(List<PointsPay> pays, string source, int amount, int flip = -1)
        {
            int before = Balance;
            prefs.PointsBalance = (int)Math.Min(int.MaxValue, (long)before + amount);
            prefs.PointsLifetime = (int)Math.Min(int.MaxValue, (long)prefs.PointsLifetime + amount);
            pays.Add(new PointsPay(source, before, Balance, flip));
        }

        private void Step(int mission, int add, DateTimeOffset now, List<PointsPay> pays)
        {
            int progress = prefs.PointsProgress[mission] + add;
            if (progress < Goals[mission]) { prefs.PointsProgress[mission] = progress; return; }
            int total = Earned(), amount = Pay[mission], flip = -1;
            prefs.PointsToday[mission]++;
            prefs.PointsProgress[mission] = prefs.PointsToday[mission] < Limits[mission] ? progress - Goals[mission] : 0;
            long roll = ++prefs.PointsPayouts;
            if (Double && prefs.PointsFlips < DailyFlips)
            {
                prefs.PointsFlips++;
                long tick = now.UtcDateTime.Ticks;
                int seed = unchecked((int)(tick ^ (tick >> 32) ^ (roll * 16777619)));
                flip = (random ?? new Random(seed)).Next(2) == 0 ? 0 : 2;
                amount *= flip;
            }
            if (flip >= 0) { LastFlip = flip; LastGain = amount; }
            Credit(pays, Sources[mission], amount, flip);
            prefs.PointsEarned = Math.Min(DailyMax, total + amount);
            if (amount > 0) CountStreak(pays);
            SyncEarn("mission", mission, flip >= 0);
        }

        private bool Earn(int first, int second = -1)
        {
            DateTimeOffset now = Now;
            int day = Day(now);
            bool a = Count(first, day) < Limits[first];
            bool b = second >= 0 && Count(second, day) < Limits[second];
            bool pat = first == Pats, win = second == Win;
            bool mile = (pat && !MileDone(HeadPats)) || (win && !MileDone(BoardWins));
            if ((!a && !b && !mile) || (pat && Cooldown(now) > 0)) return false;
            Snapshot before = new Snapshot(prefs);
            List<PointsPay> pays = new List<PointsPay>();
            NewDay(day);
            if (pat) prefs.PointsPatUntil = now.UtcDateTime.AddSeconds(30).Ticks;
            if (a) Step(first, 1, now, pays);
            if (b) Step(second, 1, now, pays);
            if (mile && pat) CountMile(HeadPats, ++prefs.PointsPats, pays);
            if (mile && win) CountMile(BoardWins, ++prefs.PointsWins, pays);
            return Commit(before, pays);
        }

        internal bool Reply() { return Earn(Chat); }
        internal bool Pat() { return Earn(Pats); }
        internal bool Job() { return Earn(Computer); }
        internal bool Board(int result) { return result >= 1 && result <= 3 && Earn(Finish, result == 1 ? Win : -1); }

        internal void BreakCompany() { last = -1; awake = false; }

        internal void Pulse(long ms, long idleMs, bool active)
        {
            DateTimeOffset now = Now;
            int day = Day(now), before = 0, after = 0;
            long gap = ms - last;
            if (last >= 0 && gap > 0 && gap <= Gap && active && awake && idleMs >= 0 && idle >= 0)
            {
                int elapsed = (int)gap;
                int input = idleMs > elapsed ? elapsed : elapsed - (int)idleMs;
                int early = (int)Math.Max(0, Math.Min(input, Away - idle));
                int late = elapsed - input;
                if (lastDay != day)
                {
                    int midnight = elapsed - (int)Math.Min(elapsed, now.TimeOfDay.TotalMilliseconds);
                    before = Math.Min(early, midnight) + Math.Max(0, midnight - input);
                }
                after = early + late - before;
            }
            int previousDay = lastDay;
            last = ms;
            lastDay = day;
            idle = idleMs;
            awake = active;
            if (before > 0 && prefs.PointsDay != day) Keep(before, previousDay, now);
            if (after > 0) Keep(after, day, now);
            else if (prefs.PointsDay != 0) NewDay(day);
        }

        private void Keep(int add, int day, DateTimeOffset now)
        {
            if (Count(Company, day) >= Limits[Company]) return;
            bool paysNow = Progress(Company) + add >= Goals[Company];
            bool write = sinceSave + add >= SaveEvery || paysNow;
            Snapshot before = write ? new Snapshot(prefs) : default(Snapshot);
            List<PointsPay> pays = paysNow ? new List<PointsPay>() : null;
            NewDay(day);
            Step(Company, add, now, pays);
            if (write) Commit(before, pays);
            else sinceSave += add;
        }

        internal bool MileDone(int id) { return (prefs.PointsMilestones & (1 << id)) != 0; }

        internal int MileProgress(int id, DateTimeOffset now)
        {
            if (MileDone(id)) return MileGoals[id];
            if (id == BoardWins) return prefs.PointsWins;
            if (id == HeadPats) return prefs.PointsPats;
            if (id == FirstPass) return 0;
            int day = Day(now);
            return prefs.PointsStreakDay == day || prefs.PointsStreakDay == Yesterday(day) ? prefs.PointsStreak : 0;
        }

        private void CountStreak(List<PointsPay> pays)
        {
            int day = prefs.PointsDay;
            if (MileDone(Streak) || prefs.PointsStreakDay >= day) return;
            prefs.PointsStreak = prefs.PointsStreakDay == Yesterday(day) ? prefs.PointsStreak + 1 : 1;
            prefs.PointsStreakDay = day;
            CountMile(Streak, prefs.PointsStreak, pays);
        }

        private void CountMile(int id, int progress, List<PointsPay> pays)
        {
            if (progress < MileGoals[id]) return;
            prefs.PointsMilestones |= 1 << id;
            Credit(pays, Milestones[id].ToUpperInvariant(), MilePay[id]);
            SyncEarn("milestone", id, false);
        }

        private bool FollowDone(int id) { return (prefs.PointsFollows & (1 << id)) != 0; }
        internal string FollowState(int id) { return FollowDone(id) ? Done : followNotes[id]; }

        internal bool BeginFollow(int id)
        {
            if (id < 0 || id >= Follows.Length || FollowDone(id) || followNotes[id] == Checking) return false;
            followNotes[id] = Checking;
            Changed();
            return true;
        }

        internal bool FinishFollow(int id, string answer, bool blind)
        {
            if (id < 0 || id >= Follows.Length || FollowDone(id) || followNotes[id] != Checking) return false;
            if (blind || !string.Equals((answer ?? "").Trim(), "yes", StringComparison.OrdinalIgnoreCase))
            {
                followNotes[id] = blind ? Blind : NoFollow;
                Changed();
                return false;
            }
            Snapshot before = new Snapshot(prefs);
            List<PointsPay> pays = new List<PointsPay>();
            prefs.PointsFollows |= 1 << id;
            followNotes[id] = null;
            Credit(pays, Follows[id].Name.ToUpperInvariant(), Follows[id].Pay);
            bool saved = Commit(before, pays);
            if (saved) SyncEarn("follow", id, false);
            return saved;
        }

        internal static PointsShop Sample(bool rewards = false)
        {
            Preferences prefs = new Preferences();
            DateTimeOffset at = new DateTimeOffset(2026, 12, 5, 14, 0, 0, TimeSpan.Zero);
            PointsShop shop = new PointsShop(prefs, delegate { return at; }, delegate { return true; });
            prefs.PointsBalance = rewards ? 340 : 85;
            prefs.PointsLifetime = 490;
            prefs.PointsDay = Day(at);
            prefs.PointsToday = new[] { 3, 2, 1, 1, 0, 4 };
            prefs.PointsEarned = 52;
            prefs.PointsProgress = new[] { 2280000, 6, 3, 0, 0, 0 };
            prefs.PointsOwned = 3;
            prefs.PointsTitle = 2;
            prefs.PointsWins = 6;
            prefs.PointsPats = 62;
            prefs.PointsStreak = 3;
            prefs.PointsStreakDay = Day(at);
            prefs.PointsPatUntil = at.UtcDateTime.AddSeconds(21).Ticks;
            shop.idle = 0;
            shop.awake = true;
            return shop;
        }

        private int BoughtLook(int id, int first, int last) { return id >= first && id <= last && Owned(id) ? id : first; }
        internal bool Owned(int id) { return id >= 0 && id < Rewards.Length && (Prices[id] == 0 || (prefs.PointsOwned & (1 << id)) != 0); }

        internal bool Equipped(int id)
        {
            if (!Owned(id)) return false;
            if (id >= Cyan) return Sigil == id;
            if (id >= Gunmetal) return Skin == id;
            return id == Frame ? prefs.PointsFrame : prefs.PointsTitle == id + 1;
        }

        internal string BuyReason(int id)
        {
            if (id < 0 || id >= Rewards.Length) return "Reward not found.";
            if (Owned(id)) return "Already owned.";
            int need = Prices[id] - Balance;
            return need > 0 ? "Need " + need.ToString("N0") + " more points" : null;
        }

        internal string Buy(int id)
        {
            string reason = BuyReason(id);
            if (reason != null) return reason;
            if (HasServer)
            {
                PointsServerResult res = MaxPass.PointsBuy(SyncDir, id);
                if (res != null && res.HasState) ApplyServerState(res);
                if (res == null || !res.Ok)
                    return (res != null && !string.IsNullOrEmpty(res.Message)) ? res.Message : "Couldn't verify points with the server.";
                return null;
            }
            Snapshot before = new Snapshot(prefs);
            prefs.PointsBalance = Balance - Prices[id];
            prefs.PointsOwned |= 1 << id;
            return Commit(before) ? null : SaveNote;
        }

        internal bool Equip(int id)
        {
            if (!Owned(id)) return false;
            if (id >= Gunmetal && Equipped(id)) return true;
            Snapshot before = new Snapshot(prefs);
            if (id >= Cyan) prefs.PointsSigil = id;
            else if (id >= Gunmetal) prefs.PointsSkin = id;
            else if (id == Frame) prefs.PointsFrame = !prefs.PointsFrame;
            else prefs.PointsTitle = Equipped(id) ? 0 : id + 1;
            return Commit(before);
        }

        private bool Write()
        {
            if (HasServer)
                prefs.PointsSeal = MaxPass.SealLocal(prefs.PointsBalance, prefs.PointsLifetime, prefs.PointsOwned, prefs.PointsFollows, prefs.PointsMilestones);
            bool ok;
            try { ok = save(); }
            catch (Exception) { ok = false; }
            Note = ok ? null : SaveNote;
            if (ok) sinceSave = 0;
            return ok;
        }

        private void Changed() { if (changed != null) changed(); }
        internal bool Flush() { return Write(); }

        private bool Commit(Snapshot before, List<PointsPay> pays = null)
        {
            bool ok = Write();
            if (!ok) before.Restore(prefs);
            else if (pays != null && paid != null)
                foreach (PointsPay pay in pays) paid(pay);
            Changed();
            return ok;
        }

        private struct Snapshot
        {
            private readonly int balance, lifetime, day, owned, title, flips, follows, miles, wins, pats, streak, streakDay, skin, sigil;
            private readonly int? earned;
            private readonly long pat, payouts;
            private readonly bool frame, doubling;
            private readonly int[] progress, today;

            internal Snapshot(Preferences prefs)
            {
                balance = prefs.PointsBalance;
                lifetime = prefs.PointsLifetime;
                progress = (int[])prefs.PointsProgress.Clone();
                today = (int[])prefs.PointsToday.Clone();
                day = prefs.PointsDay;
                pat = prefs.PointsPatUntil;
                owned = prefs.PointsOwned;
                title = prefs.PointsTitle;
                frame = prefs.PointsFrame;
                doubling = prefs.PointsDouble;
                flips = prefs.PointsFlips;
                payouts = prefs.PointsPayouts;
                earned = prefs.PointsEarned;
                follows = prefs.PointsFollows;
                miles = prefs.PointsMilestones;
                wins = prefs.PointsWins;
                pats = prefs.PointsPats;
                streak = prefs.PointsStreak;
                streakDay = prefs.PointsStreakDay;
                skin = prefs.PointsSkin;
                sigil = prefs.PointsSigil;
            }

            internal void Restore(Preferences prefs)
            {
                prefs.PointsBalance = balance;
                prefs.PointsLifetime = lifetime;
                prefs.PointsProgress = progress;
                prefs.PointsToday = today;
                prefs.PointsDay = day;
                prefs.PointsPatUntil = pat;
                prefs.PointsOwned = owned;
                prefs.PointsTitle = title;
                prefs.PointsFrame = frame;
                prefs.PointsDouble = doubling;
                prefs.PointsFlips = flips;
                prefs.PointsPayouts = payouts;
                prefs.PointsEarned = earned;
                prefs.PointsFollows = follows;
                prefs.PointsMilestones = miles;
                prefs.PointsWins = wins;
                prefs.PointsPats = pats;
                prefs.PointsStreak = streak;
                prefs.PointsStreakDay = streakDay;
                prefs.PointsSkin = skin;
                prefs.PointsSigil = sigil;
            }
        }
    }

    internal abstract class GlassHomeHost
    {
        internal abstract string Brain { get; }
        internal abstract string Voice { get; }
        internal abstract string Hearing { get; }
        internal abstract string Security { get; }
        internal abstract bool Hidden { get; }
        internal abstract bool Riding { get; }
        internal abstract bool Hologram { get; }
        internal abstract string Recent { get; set; }
        internal abstract bool Shown { get; }
        internal abstract int BrainId { get; }
        internal abstract GlassCapri Portrait { get; }
        internal abstract PointsShop Points { get; }
        internal abstract bool Has(string what);
        internal abstract void Act(string verb);
        internal abstract void Say(string line);
        internal abstract void Changed();
        internal abstract void Post(Action work);
        internal abstract UseView Sample(int brain, bool first);
    }

    internal sealed class GlassHomeLive : GlassHomeHost
    {
        internal static readonly string[] Known =
        {
            "computer", "scanner", "weather", "doomscroll", "games", "music", "clips", "workspace", "editor", "maker", "memories", "gifs",
            "room", "folder", "rules", "commands", "resources", "spend", "remote", "callmode", "security", "discord", "layers", "mixer", "extras",
            "move", "size", "report", "errors", "privacy", "join", "modrules",
            "setup", "motion", "hide", "bring", "ride", "holo", "support", "update", "help", "legacy", "quit"
        };

        private readonly MainframeGlass window;
        private readonly SystemUse use = new SystemUse();
        private ContextMenuStrip games;

        internal GlassHomeLive(MainframeGlass window) { this.window = window; }

        internal override string Brain { get { return window.Capri.GlassHomeBrain(); } }
        internal override string Voice { get { return window.Capri.GlassHomeVoice(); } }
        internal override string Hearing { get { return window.Capri.GlassHomeHearing(); } }
        internal override string Security { get { return window.Capri.GlassHomeSecurity(); } }
        internal override bool Hidden { get { return window.Capri.IsHidden; } }
        internal override bool Riding { get { return window.Capri.Riding; } }
        internal override bool Hologram { get { return window.Capri.HologramOn; } }
        internal override string Recent { get { return window.Capri.GlassHomeRecent; } set { window.Capri.GlassHomeRecent = value; } }
        internal override int BrainId { get { return window.Capri.BrainServerId; } }
        internal override GlassCapri Portrait { get { return window.Portrait; } }
        internal override PointsShop Points { get { return window.Capri.Points; } }

        internal override bool Shown
        {
            get
            {
                Form form = (object)window as Form;
                return form == null || (form.Visible && form.WindowState != FormWindowState.Minimized);
            }
        }

        internal override bool Has(string what)
        {
            if (what == "discord") return DiscordCompanion.Included;
            if (what == "packaged") return Packaged.Is;
            return true;
        }

        internal override void Say(string line) { window.Say(line); }

        internal override void Changed() { window.Changed(); }

        internal override void Post(Action work)
        {
            Companion capri = window.Capri;
            try
            {
                if (capri.IsHandleCreated && !capri.IsDisposed) capri.BeginInvoke(new MethodInvoker(work));
            }
            catch (InvalidOperationException) { }
        }

        internal override UseView Sample(int brain, bool first)
        {
            UseView view = use.Sample(brain, true);
            if (first)
            {
                Thread.Sleep(700);
                view = use.Sample(brain, true);
            }
            return view;
        }

        internal override void Act(string verb) { Post(delegate { Run(verb); }); }

        private void Run(string verb)
        {
            Companion capri = window.Capri;
            Mainframe old = window.Old;
            switch (verb)
            {
                case "computer":
                    if (!capri.HerComputerOn) capri.ToggleHerComputer();
                    capri.OpenHerComputer();
                    break;
                case "scanner": GlassHome.GoSettings(window, "scanner"); break;
                case "weather": GlassHome.GoSettings(window, "weather"); break;
                case "doomscroll": GlassHome.GoSettings(window, "doom"); break;
                case "clips": GlassHome.GoSettings(window, "clips"); break;
                case "setup": GlassHome.GoSettings(window, "setup"); break;
                case "motion": capri.ToggleMainframeMotion(); break;
                case "games":
                    if (games == null) games = old.MiniChoices();
                    games.Show(Control.MousePosition);
                    break;
                case "music": capri.PlayMyMusic(); break;
                case "workspace": capri.OpenWorkspace(); break;
                case "editor": capri.OpenFiles(0); break;
                case "maker": old.GlassMakeCompanion(); break;
                case "memories": old.ShowMemory(); break;
                case "gifs": old.ShowGifs(); break;
                case "room": capri.OpenRoomWindow(); break;
                case "folder": capri.OpenHerFolder(); break;
                case "rules": capri.OpenSys(); break;
                case "commands": capri.GlassHomeCommands(); break;
                case "resources": window.OpenSheet("resources"); break;
                case "spend": window.OpenSheet("spend"); break;
                case "remote": window.OpenSheet("remote"); break;
                case "callmode": capri.PressCallMode(); break;
                case "security": window.OpenSheet("security"); break;
                case "discord": window.OpenSheet("discord"); break;
                case "layers": window.OpenSheet("layers"); break;
                case "mixer": old.GlassMix(); break;
                case "extras": old.ShowExtras(); break;
                case "move": capri.GlassHomeMenu("Move", Control.MousePosition); break;
                case "size": capri.GlassHomeMenu("Size", Control.MousePosition); break;
                case "report": capri.GlassHomePage("report"); break;
                case "errors": capri.GlassHomeErrors(); break;
                case "privacy": capri.GlassHomePage("privacy"); break;
                case "join": capri.GlassHomePage("discord"); break;
                case "modrules": capri.GlassHomePage("modrules"); break;
                case "hide": capri.ToggleHidden(); break;
                case "bring": capri.BringHere(); break;
                case "ride": if (!capri.HologramOn) capri.TogglePerch(); break;
                case "holo": capri.ToggleHologram(); break;
                case "support": capri.OpenSupport(); break;
                case "update": capri.CheckUpdates(); break;
                case "help": GlassHome.GoSettings(window, "help"); break;
                case "legacy": window.UseLegacy(); break;
                case "quit": capri.Quit(); break;
            }
        }
    }

    internal sealed class GlassHomeFake : GlassHomeHost
    {
        internal readonly List<string> Log = new List<string>();
        internal readonly List<string> Said = new List<string>();
        internal string Kept = "";
        internal bool IsHidden, IsRiding, IsHologram, Visible = true, Packed = true;
        internal UseView Canned;
        internal GlassCapri Face;
        internal PointsShop Shop;

        internal override string Brain { get { return "NORMAL"; } }
        internal override string Voice { get { return "HER OWN · LOCAL"; } }
        internal override string Hearing { get { return "AUTO"; } }
        internal override string Security { get { return "TRUSTED"; } }
        internal override bool Hidden { get { return IsHidden; } }
        internal override bool Riding { get { return IsRiding; } }
        internal override bool Hologram { get { return IsHologram; } }
        internal override string Recent { get { return Kept; } set { Kept = value ?? ""; } }
        internal override bool Shown { get { return Visible; } }
        internal override int BrainId { get { return 0; } }
        internal override GlassCapri Portrait { get { return Face; } }
        internal override PointsShop Points { get { return Shop; } }
        internal override bool Has(string what) { return Packed || what != "packaged"; }
        internal override void Act(string verb) { Log.Add(verb); }
        internal override void Say(string line) { Said.Add(line); }
        internal override void Changed() { }
        internal override void Post(Action work) { work(); }
        internal override UseView Sample(int brain, bool first) { return Canned; }
    }

    internal sealed class GlassHome : GlassPage
    {
        internal static readonly string[] Cats = { "DO", "PLAY", "MAKE", "HER" };
        internal static readonly string[] Sorts = { "CATEGORY", "A–Z", "RECENT" };
        internal static readonly GlassHue[] Hues = { GlassHue.Cyan, GlassHue.Gold, GlassHue.Blue, GlassHue.Pink };
        internal const int BoardTools = 12;

        internal static readonly GlassTool[] All =
        {
            new GlassTool("computer", "HER COMPUTER", 0, "computer", "Her own little PC. She looks things up there first."),
            new GlassTool("scanner", "SCANNER", 0, "scan", "Tags every button, field and line of text on your screen."),
            new GlassTool("weather", "WEATHER", 0, "weather", "Weather for your city from Open-Meteo. No key needed."),
            new GlassTool("doomscroll", "DOOMSCROLL", 0, "hourglass", "She cuts your doomscrolling short. Say 5 more minutes and she gives you five."),
            new GlassTool("games", "GAMES", 1, "games", "Chess, Connect four, Tic-tac-toe and RPS with her."),
            new GlassTool("music", "MUSIC", 1, "music", "She plays your music."),
            new GlassTool("clips", "CLIPS", 1, "clips", "Keeps the last two minutes of your game. Say clip that to save it."),
            new GlassTool("workspace", "WORKSPACE", 2, "code", "Her coding workspace. Needs Claude Code. Beta."),
            new GlassTool("editor", "FILE EDITOR", 2, "files", "Edit who she is and what she knows about you."),
            new GlassTool("maker", "COMPANION MAKER", 2, "maker", "Put other characters on your desktop."),
            new GlassTool("memories", "MEMORIES", 3, "brain", "What she remembers about you."),
            new GlassTool("gifs", "HER GIFS", 3, "gifs", "Her reaction GIFs."),
            new GlassTool("room", "ROOM CAMERA", 0, "room", "She comes into your room through your webcam."),
            new GlassTool("resources", "RESOURCES", 0, "wave", "What Capri and everything else is using on your PC."),
            new GlassTool("spend", "SPEND", 0, "spark", "What her brain cost on your API keys."),
            new GlassTool("callmode", "CALL MODE", 0, "call", "She joins your voice calls and talks in them. Open it again to end call mode."),
            new GlassTool("security", "SECURITY", 0, "keys", "What she may do without asking you first."),
            new GlassTool("discord", "DISCORD BOT", 0, "call", "Set up Capri's own Discord bot for your server.", "discord"),
            new GlassTool("extras", "EXTRAS", 0, "apps", "Her extras, the ones offered on a new install."),
            new GlassTool("report", "REPORT A PROBLEM", 0, "spark", "Tell us about a bug or a bad reply."),
            new GlassTool("errors", "COPY ERRORS", 0, "trash", "Copy her error log to send to us."),
            new GlassTool("privacy", "PRIVACY", 0, "eye", "What she keeps, and what leaves your PC."),
            new GlassTool("move", "MOVE", 1, "moves", "Dance, sit, hang, lie down, sleep or change screen."),
            new GlassTool("rules", "HER RULES", 2, "files", "The rules she follows, like apps she never watches."),
            new GlassTool("modrules", "MOD RULES", 2, "mods", "What mods may and may not do.", "packaged"),
            new GlassTool("folder", "HER FOLDER", 3, "files", "The folder where she keeps her things."),
            new GlassTool("commands", "COMMANDS", 3, "spark", "Things you can ask her."),
            new GlassTool("layers", "VOICE LAYERS", 3, "wave", "Robot, glitch and other effects on her voice."),
            new GlassTool("mixer", "VOICE MIXER", 3, "speaker", "Her voice in your mic, for calls."),
            new GlassTool("size", "SIZE", 3, "skin", "How big she is on your screen."),
            new GlassTool("join", "JOIN DISCORD", 3, "call", "Talk with other people who use Capri.")
        };

        internal static Action<MainframeGlass, string> SettingsAt;

        private static readonly string[] hellos = { "Hi.", "Hey, you.", "I'm right here.", "Poke me again and see.", "That tickles." };

        private static readonly Color red = Color.FromArgb(255, 95, 88);
        private static readonly Color ink = Color.FromArgb(255, 138, 132);
        private static readonly Color cyan = Color.FromArgb(94, 240, 246);
        private static readonly Color lblRed = Color.FromArgb(240, 90, 94);
        private static readonly Color valInk = Color.FromArgb(245, 128, 120);
        private static readonly Color dimInk = Color.FromArgb(201, 116, 111);
        private static readonly Color rule = Color.FromArgb(128, 232, 66, 70);
        private static readonly Color meterRed = Color.FromArgb(232, 66, 63);
        private static readonly Color[] hueColours = { Color.FromArgb(94, 240, 246), Color.FromArgb(244, 214, 70), Color.FromArgb(56, 176, 255), Color.FromArgb(255, 79, 156) };

        private static readonly GlassFont lblFont = new GlassFont(GlassFace.Title, 700, 9.5f, .2f, 11.4f, true);
        private static readonly GlassFont valFont = new GlassFont(GlassFace.Mono, 400, 13, 0, 17.55f, false);
        private static readonly GlassFont dimFont = new GlassFont(GlassFace.Mono, 400, 11.5f, 0, 15.525f, false);
        private static readonly GlassFont numFont = new GlassFont(GlassFace.Mono, 400, 12.5f, 0, 12.5f, false);
        private static readonly GlassFont secFont = new GlassFont(GlassFace.Title, 700, 11, .16f, 11, true);
        private static readonly GlassFont titleFont = new GlassFont(GlassFace.Rajdhani, 700, 22, .08f, 28, true);
        private static readonly GlassFont countFont = new GlassFont(GlassFace.Rajdhani, 700, 15, 0, 19, true);
        private static readonly GlassFont sortFont = new GlassFont(GlassFace.Rajdhani, 600, 11, .18f, 12.1f, true);
        private static readonly GlassFont nameFont = new GlassFont(GlassFace.Rajdhani, 700, 16, .06f, 21, true);
        private static readonly GlassFont typeFont = new GlassFont(GlassFace.Rajdhani, 700, 11, .18f, 11, true);
        private static readonly GlassFont capFont = new GlassFont(GlassFace.Mono, 400, 12, 0, 15.6f, false);
        private static readonly GlassFont linkFont = new GlassFont(GlassFace.Mono, 400, 12, 0, 14.4f, false);
        private static readonly GlassGradient stripBed = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(140, 44, 10, 16)), new GlassStop(1, Color.FromArgb(184, 14, 5, 8)));
        private static readonly GlassGradient stripHatch = GlassGradient.Stripes(135, Color.FromArgb(26, 255, 95, 88), 1.5f, 5);
        private static readonly GlassPath arrow = GlassPath.Poly(0, 0, 0, 9, 6, 4.5f);

        private const string In = "home.in", Deal = "home.deal", Type = "home.type", Pop = "home.pop", Count = "home.count", UseKey = "home.use";

        private static int chip, sort;
        private static string picked = "computer";

        internal const string PointsKey = "home.points";
        private GlassHomeHost host;
        private GlassAnim anim;
        private bool clockAllowed = true, entered;
        private float dir = 1;
        private readonly Dictionary<string, double> pending = new Dictionary<string, double>();
        private double lastHello = double.NegativeInfinity;
        private string wantFocus;
        private float wantScroll = -1;
        private int lastCount = -1;
        private int sampling;
        private bool sampled;
        private System.Windows.Forms.Timer clock;
        private string[] useNum = { "-", "-", "-" };
        private float[] useHer = new float[3], useRest = new float[3];

        public override string Title { get { return "HOME"; } }

        internal GlassHomeHost Host
        {
            get
            {
                if (host == null && Window != null) host = Window.Capri == null ? (GlassHomeHost)new GlassHomeFake() : new GlassHomeLive(Window);
                return host;
            }
        }

        internal void Use(GlassHomeHost fake, GlassAnim bound, bool timer)
        {
            host = fake;
            anim = bound;
            clockAllowed = timer;
        }

        internal static void GoSettings(MainframeGlass window, string section)
        {
            if (SettingsAt != null) SettingsAt(window, section);
            else window.Go(MainframeGlass.Settings);
        }

        internal static List<GlassTool> Available(GlassHomeHost host)
        {
            List<GlassTool> list = new List<GlassTool>();
            foreach (GlassTool tool in All) if (tool.When == null || host == null || host.Has(tool.When)) list.Add(tool);
            return list;
        }

        internal static List<GlassTool> Order(IList<GlassTool> tools, int chipIndex, int sortIndex, string recent)
        {
            List<GlassTool> list = new List<GlassTool>();
            foreach (GlassTool tool in tools) if (chipIndex == 0 || tool.Cat == chipIndex - 1) list.Add(tool);
            if (sortIndex == 1) return list.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ToList();
            if (sortIndex == 2)
            {
                List<string> seen = new List<string>((recent ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                return list.OrderBy(t => seen.IndexOf(t.Id) < 0 ? int.MaxValue : seen.IndexOf(t.Id)).ToList();
            }
            return list.OrderBy(t => t.Cat).ToList();
        }

        internal static int CountOf(IList<GlassTool> tools, int chipIndex)
        {
            int n = 0;
            foreach (GlassTool tool in tools) if (chipIndex == 0 || tool.Cat == chipIndex - 1) n++;
            return n;
        }

        internal static string Remember(string recent, string id)
        {
            List<string> ids = new List<string>((recent ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            ids.Remove(id);
            ids.Insert(0, id);
            if (ids.Count > 40) ids.RemoveRange(40, ids.Count - 40);
            return string.Join(",", ids.ToArray());
        }

        private static string Percent(double value)
        {
            if (value <= 0) return "0%";
            return value < 10 ? value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%" : Math.Round(value) + "%";
        }

        internal static void Numbers(UseView view, string[] text, float[] her, float[] rest)
        {
            double mine = view.Cpu < 0 ? 0 : view.CapriCpu;
            text[0] = view.Cpu < 0 ? "-" : Percent(mine);
            her[0] = (float)mine;
            rest[0] = view.Cpu < 0 ? 0 : (float)Math.Max(0, view.Cpu - mine);
            text[1] = view.RamTotal > 0 ? UseView.Bytes(view.CapriTotal.Ram) : "-";
            double total = view.RamTotal > 0 ? view.RamTotal : 1;
            double ram = view.RamTotal > 0 ? 100.0 * view.CapriTotal.Ram / total : 0;
            her[1] = (float)ram;
            rest[1] = view.RamTotal > 0 ? (float)Math.Max(0, 100.0 * view.RamUsed / total - ram) : 0;
            if (view.Gpu >= 0)
            {
                double card = Math.Min(view.Gpu, Math.Max(0, view.CapriTotal.Gpu));
                text[2] = Percent(card);
                her[2] = (float)card;
                rest[2] = (float)(view.Gpu - card);
            }
            else
            {
                text[2] = "-";
                her[2] = rest[2] = 0;
            }
        }

        private static bool Full { get { return GlassMotion.Effective == GlassMotionMode.Full; } }

        private static bool Reduced { get { return GlassMotion.Effective == GlassMotionMode.Reduced; } }
        private static string MotionName { get { return GlassMotion.Effective == GlassMotionMode.Full ? "FULL" : Reduced ? "LIGHT" : "OFF"; } }

        private void Start(string key, double now)
        {
            if (anim != null) anim.Play(key, now);
            else pending[key] = now;
        }

        public override void Entered(int side, double now)
        {
            dir = side == 0 ? 1 : side;
            entered = true;
            Start(In, now);
            Start(Deal, now);
            Start(Type, now);
            Start(Pop, now);
            Start(Count, now);
            if (sampled) Start(UseKey, now);
            if (clockAllowed && Host != null) StartClock();
        }

        public override void Left()
        {
            entered = false;
            if (clock != null) clock.Stop();
        }

        private void StartClock()
        {
            if (clock == null)
            {
                clock = new System.Windows.Forms.Timer { Interval = 2000 };
                clock.Tick += delegate { Tick(); };
            }
            clock.Start();
            Tick();
        }

        private void Tick()
        {
            GlassHomeHost h = host;
            if (h == null || !entered || !h.Shown) return;
            if (Interlocked.CompareExchange(ref sampling, 1, 0) != 0) return;
            int brain = h.BrainId;
            bool first = !sampled;
            ThreadPool.QueueUserWorkItem(delegate
            {
                UseView view = null;
                try { view = h.Sample(brain, first); }
                catch (Exception) { }
                finally { Interlocked.Exchange(ref sampling, 0); }
                if (view != null) h.Post(delegate { Take(view); });
            });
        }

        private float homeCoinX = 330;

        internal void Take(UseView view)
        {
            string[] text = new string[3];
            float[] her = new float[3], rest = new float[3];
            Numbers(view, text, her, rest);
            bool first = !sampled;
            bool changed = first;
            for (int i = 0; i < 3 && !changed; i++)
                changed = text[i] != useNum[i] || BarPixels(her[i]) != BarPixels(useHer[i]) || BarPixels(rest[i]) != BarPixels(useRest[i]);
            sampled = true;
            if (!changed) return;
            useNum = text;
            useHer = her;
            useRest = rest;
            if (first) Start(UseKey, GlassClock.Now);
            if (host != null) host.Changed();
        }

        private static int BarPixels(float percent) { return (int)Math.Round(percent * 36 / 100); }

        internal string[] UseText { get { return useNum; } }

        public override bool Moving(double now)
        {
            if (pending.Count > 0) return true;
            if (anim != null && anim.Moving(now)) return true;
            GlassCapri face = host == null ? null : host.Portrait;
            return face != null && face.Moving(now);
        }

        public override float AmbientFps(double now)
        {
            GlassCapri face = host == null ? null : host.Portrait;
            return face == null ? 0 : face.AmbientFps(now);
        }

        public override bool Key(Keys key)
        {
            if (key == Keys.Enter) return (Window == null || Window.Ui.Focus != PointsKey) && OpenPicked();
            int dx = key == Keys.Left ? -1 : key == Keys.Right ? 1 : 0, dy = key == Keys.Up ? -1 : key == Keys.Down ? 1 : 0;
            if (dx == 0 && dy == 0) return false;
            List<GlassTool> list = Order(Available(Host), chip, sort, Host == null ? "" : Host.Recent);
            if (list.Count == 0) return true;
            int at = list.FindIndex(t => t.Id == picked);
            int next = at < 0 ? 0 : Math.Max(0, Math.Min(list.Count - 1, at + dx + dy * 4));
            if (next != at)
            {
                Pick(list[next], GlassClock.Now);
                wantFocus = "home.tile." + list[next].Id;
                wantScroll = (next / 4) * 102;
            }
            return true;
        }

        public override bool Main() { return OpenPicked(); }

        private bool OpenPicked()
        {
            GlassTool tool = All.FirstOrDefault(t => t.Id == picked);
            if (tool == null || Host == null) return false;
            Open(tool);
            return true;
        }

        internal void Open(GlassTool tool)
        {
            GlassHomeHost h = Host;
            h.Recent = Remember(h.Recent, tool.Id);
            h.Act(tool.Id);
        }

        internal void Footer(string verb) { Host.Act(verb); }

        private void Pick(GlassTool tool, double now)
        {
            if (picked == tool.Id) return;
            picked = tool.Id;
            Start(Type, now);
            Start(Pop, now);
        }

        private void SetChip(int index, double now)
        {
            if (index == chip) return;
            chip = index;
            Start(Deal, now);
            Start(Count, now);
        }

        private void Hello(double now)
        {
            if (now - lastHello < 4000) return;
            lastHello = now;
            Host.Say(hellos[(int)(Math.Abs(now) / 1000) % hellos.Length]);
        }

        private float Progress(string key, float delay, float ms, double now)
        {
            if (anim == null) return 1;
            float t = anim.Run(key, delay, ms, now);
            return t < 0 ? 1 : t;
        }

        private static void Place(GlassCanvas g, GlassPose pose, RectangleF box)
        {
            g.Save();
            g.Translate(pose.X, pose.Y);
            if (pose.ScaleX != 1 || pose.ScaleY != 1) g.ScaleAt(pose.ScaleX, pose.ScaleY, box.X + box.Width / 2, box.Y + box.Height / 2);
            g.PushOpacity(pose.Opacity);
        }

        private static void Unplace(GlassCanvas g)
        {
            g.Pop();
            g.Restore();
        }

        public override void Draw(GlassUi ui, double now)
        {
            GlassHomeHost h = Host;
            if (h == null) return;
            anim = ui.Anim;
            if (pending.Count > 0)
            {
                foreach (KeyValuePair<string, double> start in pending) anim.Play(start.Key, start.Value);
                pending.Clear();
            }
            GlassCanvas g = ui.G;
            List<GlassTool> tools = Available(h);
            List<GlassTool> shown = Order(tools, chip, sort, h.Recent);
            GlassTool current = tools.FirstOrDefault(t => t.Id == picked) ?? tools[0];
            if (wantFocus != null) { ui.Focus = wantFocus; wantFocus = null; }
            DrawCard(ui, g, h, now);
            DrawUsing(ui, g, h, now);
            DrawHeader(ui, g, h, tools, shown, now);
            DrawChips(ui, tools, now);
            DrawGrid(ui, g, h, shown, now);
            DrawStrip(ui, g, h, current, now);
            DrawFooter(ui, g, h, now);
        }

        private void DrawCard(GlassUi ui, GlassCanvas g, GlassHomeHost h, double now)
        {
            ui.BeginRise(In, 0, dir, GlassMoves.RiseX);
            PointsShop shop = h.Points;
            bool gold = shop != null && shop.GoldFrame;
            string title = shop == null ? null : shop.Title;
            ui.Card(new RectangleF(0, 0, 438, 162.4f), gold ? (Color?)GlassUi.Gold : null);
            RectangleF pic = new RectangleF(10, 10, 100, 110);
            GlassCapri face = h.Portrait;
            if (face != null)
            {
                face.Hover(ui.Mouse, pic, now);
                face.Draw(g, pic, GlassCapriCrop.Card, null, now);
            }
            else
            {
                g.Save();
                g.Translate(pic.X, pic.Y);
                GlassCapri.CardTag(g, "CAPRI", null);
                g.Restore();
            }
            if (ui.Hit("home.pic", pic))
            {
                if (face != null) face.Click(now);
                Hello(now);
            }
            ui.Label("CAPRI", GlassText.Cm, red, new RectangleF(124, 12, 56, 16), GlassAlign.Left);
            if (title != null)
            {
                bool legend = title == "LEGEND";
                GlassFont badgeFont = new GlassFont(GlassFace.Rajdhani, 700, 10, .16f, 10, false);
                float width = g.Measure(title, badgeFont, 180, 1).Width + 12;
                RectangleF badge = new RectangleF(183, 11, width, 18);
                g.Inset(badge, legend ? Color.FromArgb(179, 244, 214, 70) : Color.FromArgb(153, 255, 95, 88), 1);
                g.Text(title, badgeFont, legend ? GlassUi.Gold : valInk, new RectangleF(badge.X, 15, badge.Width, 10), GlassAlign.Center, 1, false);
            }
            string balance = Window != null ? Window.PointsText(shop, now) : shop == null ? "0" : shop.BalanceText;
            PointsMoment moment = Window == null ? null : Window.PointsLand;
            RectangleF points = new RectangleF(291, 9, 137, 25);
            bool active = shop != null && shop.MaxActive, ready = shop != null && shop.MaxReady, unseen = Window != null && Window.MaxUnseen;
            homeCoinX = points.Right - GlassPoints.PillWidth(g, balance, true, false) - 12 - 15;
            if (GlassPoints.Pill(ui, PointsKey, points, balance, true, ready, moment, active) && Window != null) Window.ShowPoints();
            GlassPoints.NoteRow(ui, "home.bar", shop, 124, 428, 42, !unseen, Window == null ? 0 : Window.MaxPulse(now), Window == null ? (shop == null ? 0 : shop.Balance) : Window.PointsShown(shop, now));
            Cell(g, "BRAIN", h.Brain, 124, 48, true);
            Cell(g, "VOICE", h.Voice, 282, 48, true);
            Cell(g, "HEARING", h.Hearing, 124, 79, false);
            Cell(g, "SECURITY", h.Security, 282, 79, false);
            g.Text("Motion:", dimFont, dimInk, new RectangleF(124, 109.1f, 58, 15.5f), GlassAlign.Left, 1, true);
            if (ui.Button("home.motion", new RectangleF(184, 104.9f, 86, 24), MotionName, GlassButton.KSmall))
            {
                if (face != null) face.Click(now);
                h.Act("motion");
            }
            g.Text("Set once:", dimFont, dimInk, new RectangleF(282, 109.1f, 68, 15.5f), GlassAlign.Left, 1, true);
            float setupW = ui.ButtonFit("SETUP", GlassButton.KSmall) + 12;
            RectangleF setup = new RectangleF(428 - setupW, 104.9f, setupW, 24);
            if (ui.Button("home.setup", setup, "SETUP >", GlassButton.KSmall))
            {
                if (face != null) face.Click(now);
                ui.PageSound();
                h.Act("setup");
            }
            if (shop != null && shop.Note != null) ui.Label(shop.Note.ToUpperInvariant(), GlassText.Adv, GlassUi.Red, new RectangleF(0, 163, 438, 9), GlassAlign.Right);
            ui.EndRise();
        }

        internal void DrawOver(GlassCanvas g, double now)
        {
            PointsShop shop = host == null ? null : host.Points;
            PointsMoment moment = Window == null ? null : Window.PointsLand;
            if (moment == null || !moment.Tosses || shop == null) return;
            GlassCoin.Toss(g, homeCoinX, 24, 30, 44, moment.Age(now), moment.Pay.Flip == 2, moment.Reduced, shop.Skin, shop.Sigil);
        }

        private static void Cell(GlassCanvas g, string label, string value, float x, float y, bool line)
        {
            g.Text(label, lblFont, lblRed, new RectangleF(x, y, 146, 11.4f), GlassAlign.Left, 1, false);
            g.Text(value, valFont, valInk, new RectangleF(x, y + 11.4f, 146, 17.55f), GlassAlign.Left, 1, true);
            if (line) g.Fill(new RectangleF(x, y + 29, 146, 1), rule);
        }

        private void DrawUsing(GlassUi ui, GlassCanvas g, GlassHomeHost h, double now)
        {
            ui.BeginRise(In, 0, dir, GlassMoves.RiseX);
            RectangleF row = new RectangleF(10, 131.9f, 418, 20.5f);
            g.Fill(new RectangleF(10, 131.9f, 418, 1), rule);
            bool open = ui.Hit("home.using", row);
            bool hover = ui.IsHot("home.using");
            g.Text("USING", lblFont, lblRed, new RectangleF(10, 140.4f, 45, 11.4f), GlassAlign.Left, 1, false);
            string[] names = { "CPU", "RAM", "GPU" };
            float[] slots = { 63, 171, 307 };
            Color num = hover ? Color.FromArgb(255, 179, 172) : valInk;
            for (int i = 0; i < 3; i++)
            {
                float x = slots[i];
                float lw = g.Measure(names[i], lblFont, 200, 1).Width;
                g.Text(names[i], lblFont, lblRed, new RectangleF(x, 140.4f, lw + 2, 11.4f), GlassAlign.Left, 1, false);
                float mx = x + lw + 6;
                RectangleF meter = new RectangleF(mx, 144.1f, 36, 4);
                float wipe = 1, roll = 1;
                if (Full && anim != null)
                {
                    float t = anim.Run(UseKey, GlassMoves.MeterDelay(i, ui.Booting), GlassMoves.WipeMs, now);
                    wipe = t < 0 ? 1 : GlassMoves.Wipe(t);
                    float r = anim.Run(UseKey, GlassMoves.MeterDelay(i, ui.Booting), GlassMoves.RollMs, now);
                    roll = r < 0 ? 1 : r;
                }
                float herShown = Full ? ui.Anim.Value("home.use.h." + i, useHer[i], 280, GlassEase.Out, GlassKind.Move, now) : useHer[i];
                float restShown = Full ? ui.Anim.Value("home.use.r." + i, useRest[i], 280, GlassEase.Out, GlassKind.Move, now) : useRest[i];
                g.PushClip(new RectangleF(meter.X, meter.Y, meter.Width * wipe, meter.Height));
                ui.Mini(meter, herShown, restShown, meterRed);
                g.Pop();
                float maxW = (i < 2 ? slots[i + 1] - 4 : 420) - (mx + 42);
                RectangleF numBox = new RectangleF(mx + 42, 139.9f, Math.Max(20, maxW), 12.5f);
                g.PushClip(new RectangleF(numBox.X, numBox.Y - 1, numBox.Width, numBox.Height + 2));
                if (roll < 1)
                {
                    GlassPose pose = GlassMoves.Roll(roll, 12.5f);
                    Place(g, pose, numBox);
                    g.Text(useNum[i], numFont, num, numBox, GlassAlign.Left, 1, true);
                    Unplace(g);
                }
                else g.Text(useNum[i], numFont, num, numBox, GlassAlign.Left, 1, true);
                g.Pop();
            }
            g.Save();
            g.Translate(422, 141.6f);
            g.PushOpacity(.75f);
            g.Fill(arrow, valInk);
            g.Pop();
            g.Restore();
            ui.FocusRing("home.using", row);
            ui.EndRise();
            if (open) h.Act("resources");
        }

        private void DrawHeader(GlassUi ui, GlassCanvas g, GlassHomeHost h, List<GlassTool> tools, List<GlassTool> shown, double now)
        {
            ui.BeginRise(In, 1, dir, GlassMoves.RiseX);
            g.Text("TOOLS", titleFont, red, new RectangleF(0, 173.4f, 80, 28), GlassAlign.Left, 1, false);
            RectangleF count = new RectangleF(73.6f, 177.9f, 40, 19);
            string countText = "[" + shown.Count + "]";
            float ct = Reduced ? Progress(Count, 0, GlassMoves.ReducedInMs, now) : Full ? Progress(Count, 0, GlassMoves.CountMs, now) : 1;
            if (ct < 1)
            {
                Place(g, Reduced ? new GlassPose(GlassMoves.FadeIn(ct)) : GlassMoves.Roll(ct, 19), count);
                g.Text(countText, countFont, cyan, count, GlassAlign.Left, 1, false);
                Unplace(g);
            }
            else g.Text(countText, countFont, cyan, count, GlassAlign.Left, 1, false);
            g.Text("SORTING", sortFont, meterRed, new RectangleF(237.1f, 181.3f, 60, 12.1f), GlassAlign.Left, 1, false);
            int chosen = ui.Dropdown("home.sort", new RectangleF(298, 173.4f, 140, 28), Sorts[sort], Sorts, sort);
            if (chosen >= 0 && chosen != sort && chosen < Sorts.Length)
            {
                sort = chosen;
                Start(Deal, now);
                Start(Count, now);
            }
            ui.EndRise();
        }

        private void DrawChips(GlassUi ui, List<GlassTool> tools, double now)
        {
            ui.BeginRise(In, 2, dir, GlassMoves.RiseX);
            string[] icons = { "apps", "computer", "games", "code", "gifs" };
            string[] names = { "ALL", "DO", "PLAY", "MAKE", "HER" };
            GlassHue?[] chipHues = { null, GlassHue.Cyan, GlassHue.Gold, GlassHue.Blue, GlassHue.Pink };
            for (int i = 0; i < 5; i++)
            {
                RectangleF box = new RectangleF(i * 77, 210.4f, 70, 46);
                if (ui.Chip("home.chip." + i, box, icons[i], names[i], CountOf(tools, i), chip == i, chipHues[i])) SetChip(i, now);
            }
            ui.ChipRing("home.chips", new RectangleF(chip * 77, 210.4f, 70, 46));
            ui.EndRise();
        }

        private void DrawGrid(GlassUi ui, GlassCanvas g, GlassHomeHost h, List<GlassTool> shown, double now)
        {
            int rows = (shown.Count + 3) / 4;
            bool scroll = shown.Count > BoardTools;
            float offset = 0;
            float inset = scroll ? 6 : 0;
            float tileW = scroll ? 99.5f : 102f;
            float tileStep = scroll ? 109.5f : 112f;
            if (scroll)
            {
                offset = ui.BeginScroll("home.scroll", new RectangleF(-6, 260.4f, 444, 308), rows * 102 - 10 + 12);
                if (wantScroll >= 0) { ui.ScrollTo("home.scroll", wantScroll); wantScroll = -1; }
            }
            float top = scroll ? 6 : 266.4f;
            bool reduced = Reduced;
            for (int i = 0; i < shown.Count; i++)
            {
                GlassTool tool = shown[i];
                RectangleF box = new RectangleF(inset + (i % 4) * tileStep, top + (i / 4) * 102, tileW, 92);
                float t = reduced ? Progress(Deal, 0, GlassMoves.ReducedInMs, now) : Progress(Deal, GlassMoves.TileDelay(i, ui.Booting), GlassMoves.DealMs, now);
                bool posed = t < 1;
                if (posed) Place(g, reduced ? new GlassPose(GlassMoves.FadeIn(t)) : GlassMoves.Deal(t), box);
                bool clicked = ui.Tile("home.tile." + tool.Id, box, tool.Icon, Hues[tool.Cat], Cats[tool.Cat], tool.Name, tool.Id == picked);
                if (posed) Unplace(g);
                if (!clicked) continue;
                bool open = ui.DoubleClick || ui.KeyDown == Keys.Enter;
                Pick(tool, now);
                if (open) Open(tool);
            }
            if (scroll)
            {
                float t0 = reduced ? Progress(Deal, 0, GlassMoves.ReducedInMs, now) : Progress(Deal, GlassMoves.TileDelay(0, ui.Booting), GlassMoves.DealMs, now);
                ui.ScrollAlpha = t0 >= 1 ? 1 : (reduced ? GlassMoves.FadeIn(t0) : GlassMoves.Deal(t0).Opacity);
                ui.EndScroll();
                ui.ScrollAlpha = 1;
            }
        }

        private void DrawStrip(GlassUi ui, GlassCanvas g, GlassHomeHost h, GlassTool tool, double now)
        {
            ui.BeginRise(In, 4, dir, GlassMoves.RiseX);
            RectangleF strip = new RectangleF(0, 572.4f, 438, 71.2f);
            GlassPath shape = GlassPath.CutTopLeft(strip, 10);
            g.Fill(shape, stripBed, strip);
            g.Fill(GlassPath.RimTopLeft(strip, 10, 1), Color.FromArgb(140, 255, 95, 88));
            Color hue = hueColours[tool.Cat];
            RectangleF ib = new RectangleF(12, 587, 42, 42);
            RectangleF glyph = new RectangleF(20, 595, 26, 26);
            float pt = Reduced ? Progress(Pop, 0, GlassMoves.ReducedInMs, now) : Full ? Progress(Pop, 0, GlassMoves.PopMs, now) : 1;
            g.Save();
            if (pt < 1 && Full) g.ScaleAt(GlassMoves.Pop(pt), GlassMoves.Pop(pt), 33, 608);
            g.PushOpacity(pt < 1 && Reduced ? GlassMoves.FadeIn(pt) : 1);
            g.Fill(ib, Color.FromArgb(153, 40, 8, 14));
            g.Fill(ib, stripHatch, ib);
            g.Inset(ib, Color.FromArgb(140, hue), 1);
            GlassIcons.Rich(g, tool.Icon, glyph, Hues[tool.Cat], .7f);
            g.Pop();
            g.Restore();
            float tt = Reduced ? Progress(Type, 0, GlassMoves.ReducedInMs, now) : Full ? Progress(Type, 0, GlassMoves.TypeMs, now) : 1;
            if (tt < 1)
            {
                g.PushClip(Full ? new RectangleF(66, 580.4f, 259 * GlassMoves.Type(tt), 55) : new RectangleF(66, 580.4f, 259, 55));
                g.PushOpacity(Full ? GlassMoves.Flick(tt) : GlassMoves.FadeIn(tt));
                Info(g, tool, hue);
                g.Pop();
                g.Pop();
            }
            else Info(g, tool, hue);
            if (ui.Button("home.open", new RectangleF(337, 591, 91, 34), "OPEN", GlassButton.CtaSmall, "F", true)) Open(tool);
            ui.EndRise();
        }

        private void Info(GlassCanvas g, GlassTool tool, Color hue)
        {
            float nw = g.Measure(tool.Name, nameFont, 400, 1).Width;
            g.Text(tool.Name, nameFont, red, new RectangleF(66, 580.4f, nw + 6, 21), GlassAlign.Left, 1, false);
            g.Text("TOOL · " + Cats[tool.Cat], typeFont, hue, new RectangleF(66 + nw + 8, 587.4f, 120, 11), GlassAlign.Left, 1, false);
            g.Text(tool.Caption, capFont, ink, new RectangleF(66, 604.4f, 259, 31.2f), GlassAlign.Left, 2, true);
        }

        private static void Lit(GlassCanvas g, RectangleF box)
        {
            g.Fill(GlassPath.CutBottomRight(box, 7), Color.FromArgb(20, cyan));
            g.Fill(GlassPath.RimBottomRight(box, 7, 1), cyan);
        }

        private void DrawFooter(GlassUi ui, GlassCanvas g, GlassHomeHost h, double now)
        {
            ui.BeginRise(In, 5, dir, GlassMoves.RiseX);
            g.Fill(new RectangleF(0, 644.6f, 438, 1), Color.FromArgb(178, 232, 66, 70));
            g.Text("CAPRI", secFont, lblRed, new RectangleF(0, 662.1f, 50, 11), GlassAlign.Left, 1, false);
            string hide = h.Hidden ? "SHOW" : "HIDE";
            string[] labels = { hide, "BRING HERE", "RIDE CURSOR", "HOLOGRAM" };
            string[] ids = { "home.hide", "home.bring", "home.ride", "home.holo" };
            string[] verbs = { "hide", "bring", "ride", "holo" };
            bool[] lit = { false, false, h.Riding, h.Hologram };
            float x = 55.8f;
            for (int i = 0; i < 4; i++)
            {
                bool holo = i == 3;
                float w = ui.ButtonFit(labels[i], GlassButton.KSmall, holo);
                RectangleF box = new RectangleF(x, 655.6f, w, 24);
                if (holo ? ui.DotButton(ids[i], box, labels[i], lit[i]) : ui.Button(ids[i], box, labels[i], GlassButton.KSmall)) h.Act(verbs[i]);
                if (lit[i] && !holo) Lit(g, box);
                x += w + 8;
            }
            string[] links = { "Support", "Check for updates", "Help", "Legacy UI" };
            string[] linkIds = { "home.support", "home.update", "home.help", "home.legacy" };
            string[] linkVerbs = { "support", "update", "help", "legacy" };
            x = 0;
            for (int i = 0; i < 4; i++)
            {
                float w = links[i].Length * 6.485f;
                if (ui.Button(linkIds[i], new RectangleF(x, 689.6f, w, 14.4f), links[i], GlassButton.Link)) h.Act(linkVerbs[i]);
                x += w + 16;
            }
            float qw = "Quit Capri".Length * 6.485f;
            if (ui.Button("home.quit", new RectangleF(438 - qw, 689.6f, qw, 14.4f), "Quit Capri", GlassButton.Link)) h.Act("quit");
            ui.EndRise();
        }

        internal static IGlassScene Shot(string name)
        {
            if (name == "home") return new GlassPointsScene(-1);
            if (name == "home-sort") return new GlassPointsScene(-1, menu: true);
            if (name == "points" || name == "points-max") return new GlassPointsScene(GlassPoints.Max);
            if (name == "points-daily") return new GlassPointsScene(GlassPoints.Daily);
            if (name == "points-onetime") return new GlassPointsScene(GlassPoints.OneTime);
            if (name == "points-rewards") return new GlassPointsScene(GlassPoints.Rewards);
            if (name == "points-toss") return new GlassPointsScene(GlassPoints.Daily, toss: true);
            return null;
        }

        internal static void Smoke(List<string> checks)
        {
            List<GlassTool> board = All.Take(BoardTools).ToList();
            int[] counts = { board.Count, CountOf(board, 1), CountOf(board, 2), CountOf(board, 3), CountOf(board, 4) };
            if (counts[0] != 12 || counts[1] != 4 || counts[2] != 3 || counts[3] != 3 || counts[4] != 2) throw new Exception("HOME's chips lost the board's counts: " + string.Join(",", counts.Select(n => n.ToString()).ToArray()));
            string[] boardOrder = board.Select(t => t.Id).ToArray();
            if (string.Join(",", Order(board, 0, 0, "").Select(t => t.Id).ToArray()) != string.Join(",", boardOrder)) throw new Exception("HOME's category order lost the board's order.");
            List<GlassTool> doing = Order(board, 1, 0, "");
            if (doing.Count != 4 || doing.Any(t => t.Cat != 0)) throw new Exception("HOME's DO chip showed the wrong tools.");
            string[] az = Order(board, 0, 1, "").Select(t => t.Name).ToArray();
            for (int i = 1; i < az.Length; i++) if (string.Compare(az[i - 1], az[i], StringComparison.OrdinalIgnoreCase) > 0) throw new Exception("HOME's A-Z order is not in order at " + az[i]);
            string recent = Remember(Remember(Remember("", "clips"), "music"), "clips");
            if (recent != "clips,music") throw new Exception("HOME's recent list kept " + recent);
            List<GlassTool> recents = Order(board, 0, 2, recent);
            if (recents[0].Id != "clips" || recents[1].Id != "music" || recents[2].Id != "computer") throw new Exception("HOME's recent order is wrong.");
            HashSet<string> ids = new HashSet<string>();
            foreach (GlassTool tool in All)
            {
                if (!ids.Add(tool.Id)) throw new Exception("HOME has two tools called " + tool.Id + ".");
                if (Array.IndexOf(GlassHomeLive.Known, tool.Id) < 0) throw new Exception("HOME's " + tool.Id + " opens nothing.");
            }
            foreach (string[] pair in new[] { new[] { "hide" }, new[] { "bring" }, new[] { "ride" }, new[] { "holo" }, new[] { "support" }, new[] { "update" }, new[] { "help" }, new[] { "legacy" }, new[] { "quit" }, new[] { "setup" } })
                if (Array.IndexOf(GlassHomeLive.Known, pair[0]) < 0) throw new Exception("HOME's footer " + pair[0] + " does nothing.");
            GlassHomeFake fake = new GlassHomeFake();
            GlassAnim bound = new GlassAnim();
            GlassHome page = new GlassHome();
            page.Use(fake, bound, false);
            foreach (GlassTool tool in All) page.Open(tool);
            if (fake.Log.Count != All.Length || fake.Log[0] != "computer" || fake.Log[BoardTools] != All[BoardTools].Id) throw new Exception("HOME's OPEN did not reach every tool.");
            if (fake.Kept.Split(',')[0] != All[All.Length - 1].Id) throw new Exception("HOME did not remember the last tool opened.");
            fake.Log.Clear();
            foreach (string verb in new[] { "hide", "bring", "ride", "holo", "support", "update", "help", "legacy", "quit" }) page.Footer(verb);
            if (string.Join(",", fake.Log.ToArray()) != "hide,bring,ride,holo,support,update,help,legacy,quit") throw new Exception("HOME's footer buttons reached " + string.Join(",", fake.Log.ToArray()));
            UseView view = new UseView { Cpu = 22, RamUsed = 8L << 30, RamTotal = 16L << 30, Gpu = 9 };
            view.CapriTotal.Cpu = 1.6;
            view.CapriTotal.Ram = 500L << 20;
            view.CapriTotal.Gpu = 2;
            string[] text = new string[3];
            float[] her = new float[3], rest = new float[3];
            Numbers(view, text, her, rest);
            if (text[0] != "1.6%" || text[1] != UseView.Bytes(500L << 20) || text[2] != "2%") throw new Exception("HOME's USING said " + string.Join(" ", text));
            if (Math.Abs(her[0] - 1.6f) > .01f || Math.Abs(rest[0] - 20.4f) > .01f || Math.Abs(her[1] + rest[1] - 50) > .01f) throw new Exception("HOME's USING bars are off.");
            page.Take(view);
            if (page.UseText[0] != "1.6%") throw new Exception("HOME's USING did not take the numbers.");
            page.Entered(1, 1000);
            if (page.Moving(1000 + 60000)) throw new Exception("HOME kept moving after its scan in.");
            checks.Add("PASS HOME's chips, sorts, tools, footer and USING numbers");
        }
    }

    internal sealed class PointsMoment
    {
        internal const double Land = 1100, Reveal = 1300, Settle = 1400, CountMs = 300, PlusMs = 600, Fade = 160, ReducedOut = 1500, CoinOut = 2100, CoinOutMs = 220;
        internal readonly PointsPay Pay;
        internal readonly bool Reduced, Off;
        internal bool Above;
        private double start, held = -1;
        private int stage;

        internal PointsMoment(PointsPay pay, double now, bool reduced)
        {
            Pay = pay;
            start = now;
            Reduced = reduced;
            Off = reduced && GlassMotion.Effective == GlassMotionMode.Off;
        }

        internal double Age(double now) { return (held >= 0 ? held : now) - start; }
        internal bool Tosses { get { return Pay.Flip >= 0 && !Off; } }
        internal double ResultAt { get { return Tosses ? Settle : 0; } }
        internal double ChipAt { get { return ResultAt; } }
        internal double CoinEnd { get { return !Tosses ? 0 : Reduced ? ReducedOut + Fade : CoinOut + CoinOutMs; } }
        internal double End { get { return Math.Max(Off ? ResultAt : ResultAt + PlusMs, CoinEnd); } }

        internal void Hold(double now, bool on)
        {
            if (on && held < 0) held = now;
            if (!on && held >= 0) { start += now - held; held = -1; }
        }

        internal void Sound(double now, Action<string> play)
        {
            if (play == null) return;
            double age = Age(now);
            if (Tosses)
            {
                if (stage == 0) { play("coin-flick"); stage = 1; }
                if (stage == 1 && age >= 80) { play("coin-spin"); stage = 2; }
                if (stage == 2 && age >= Land) { play("coin-land"); stage = 3; }
            }
            else if (stage < 3) stage = 3;
            if (stage == 3 && age >= (Tosses ? Reveal : 0))
            {
                stage = 4;
                if (Pay.Flip >= 0) play(Pay.Flip == 2 ? "flip-win" : "flip-lose");
                else if (!Above && Pay.Gain > 0) play("points-land");
            }
        }

        internal int Balance(double now) { return Age(now) >= ResultAt ? Pay.After : Pay.Before; }
    }

    internal struct CoinPose
    {
        internal float Height, Edge, Lift, Shadow, Alpha, Flash, Shine, Travel, Pink, Cyan;
        internal bool Front;

        internal static CoinPose At(double ms, bool win, bool reduced, double outAt = -1, double outMs = -1)
        {
            if (reduced)
            {
                double from = outAt < 0 ? PointsMoment.ReducedOut : outAt, span = outMs < 0 ? PointsMoment.Fade : outMs;
                float inward = (float)Math.Max(0, Math.Min(1, ms / PointsMoment.Fade)), outward = (float)Math.Max(0, Math.Min(1, (ms - from) / span));
                return new CoinPose { Height = 1, Front = win, Alpha = inward * (1 - outward), Shine = 1 };
            }
            double end = Math.PI * (win ? 8 : 9), theta = 0, lift = 0;
            if (ms >= 56 && ms < 1092)
            {
                double p = (ms - 56) / 1036;
                theta = end * p;
                lift = 4 * p * (1 - p);
            }
            else if (ms >= 1092 && ms < 1260)
            {
                double u = (ms - 1092) / 168;
                theta = end + .38 * Math.Sin(Math.PI * u);
                lift = .12 * 4 * u * (1 - u);
            }
            else if (ms >= 1260)
            {
                double u = Math.Min(1, (ms - 1260) / 140);
                theta = end + .12 * Math.Sin(2 * Math.PI * u) * (1 - u);
            }
            double leave = outAt < 0 ? PointsMoment.CoinOut : outAt, gone = outMs < 0 ? PointsMoment.CoinOutMs : outMs;
            float height = (float)Math.Max(.001, Math.Abs(Math.Cos(theta)));
            double since = ms - PointsMoment.Settle, travel = theta / Math.PI + .3;
            float alpha = (float)(1 - Math.Max(0, Math.Min(1, (ms - leave) / gone)));
            float pink = 0, cyan = 0;
            if (!win && since >= 0 && since < 320)
            {
                int step = (int)(since / 80);
                pink = step == 0 ? 3 : step == 1 ? -2 : step == 2 ? 2 : 0;
                cyan = step == 0 ? -3 : step == 1 ? 2 : 0;
                alpha *= step == 1 ? .4f : step == 3 ? .6f : 1;
            }
            return new CoinPose
            {
                Front = Math.Cos(theta) >= 0,
                Height = height,
                Edge = Math.Min(1 - height, .115f * (float)Math.Abs(Math.Sin(theta))),
                Lift = (float)lift,
                Shadow = 1 - .55f * (float)lift,
                Alpha = alpha,
                Shine = .35f + .5f * (float)Math.Abs(Math.Sin(theta)),
                Travel = (float)(travel - Math.Floor(travel)),
                Pink = pink,
                Cyan = cyan,
                Flash = since < 0 ? 0 : (float)Math.Max(0, 1 - since / (win ? 420 : 320))
            };
        }
    }

    internal static class GlassCoin
    {
        private static readonly RectangleF disk = new RectangleF(-50, -50, 100, 100), markBox = new RectangleF(-32, -33, 64, 64);
        private static readonly GlassPath rim = GlassPath.Ellipse(disk), plate = Ring(45), inset = Ring(35.5f), inner = Ring(33), ticks = Ticks(45.5f, 49, 96), marks = Ticks(38, 41, 60);
        private static readonly GlassPath sigil = Sigil(), skull = Skull();
        private static readonly GlassFont rimStamp = new GlassFont(GlassFace.Rajdhani, 700, 4, 0, 4, false), backStamp = new GlassFont(GlassFace.Rajdhani, 700, 7.5f, 0, 7.5f, false);
        private static readonly Color salmon = Color.FromArgb(255, 138, 132), cyan = GlassUi.Cyan, pink = Color.FromArgb(255, 46, 136);
        private static readonly GlassGradient shine = GlassGradient.Linear(155, new GlassStop(0, Color.Transparent),
            new GlassStop(.36f, Color.Transparent), new GlassStop(.50f, Color.FromArgb(117, Color.White)),
            new GlassStop(.64f, Color.Transparent), new GlassStop(1, Color.Transparent));
        private static readonly GlassGradient shade = GlassGradient.Ellipse(new GlassStop(0, Color.FromArgb(168, 6, 6, 9)), new GlassStop(1, Color.FromArgb(0, 6, 6, 9)));
        private static readonly GlassGradient burst = GlassGradient.Ellipse(new GlassStop(0, Color.FromArgb(130, cyan)), new GlassStop(1, Color.FromArgb(0, cyan)));
        private static readonly GlassGradient[] faces =
        {
            Paint(140, 0x4E5A66, 0x262D35, 0x101318),
            Paint(140, 0xF7FAFC, 0xAEB8C2, 0x384048),
            Paint(140, 0xFFF3C2, 0xE9BB45, 0x4A2E06),
            Paint(115, 0x2B4A5C, 0x5C2448, 0x1E4E52, 0x141826)
        };
        private static readonly GlassGradient[] rims =
        {
            Paint(135, 0xFFD6B8, 0xF29A78, 0xC26A4E, 0x6A2C20),
            Paint(135, 0xFFFFFF, 0xC9D1D8, 0x6A737C, 0x2E3338),
            Paint(135, 0xFFF8D6, 0xF4D646, 0xB4840E, 0x5A3A06),
            Paint(105, 0x7DF9FF, 0xC38BFF, 0xFF7DD1, 0xFFE27A)
        };
        private static readonly GlassGradient[] ink =
        {
            Paint(180, 0xF2FFFF, 0x5EF0F6, 0x1497A6),
            Paint(180, 0xFFE4E0, 0xFF8A84, 0xB83A36),
            Paint(180, 0xFFF8D6, 0xF4D646, 0xA97E10)
        };
        private static readonly GlassGradient red = Paint(180, 0xFFD8D4, 0xFF5F58, 0x9C1E2A);

        private static GlassGradient Paint(float angle, params int[] colours)
        {
            GlassStop[] stops = new GlassStop[colours.Length];
            for (int i = 0; i < colours.Length; i++) stops[i] = new GlassStop((float)i / (colours.Length - 1), Color.FromArgb(unchecked((int)0xff000000) | colours[i]));
            return GlassGradient.Linear(angle, stops);
        }

        private static GlassPath Ring(float r) { return GlassPath.Ellipse(new RectangleF(-r, -r, r * 2, r * 2)); }

        private static GlassPath Ticks(float inner, float outer, int count)
        {
            GlassPath path = new GlassPath();
            for (int i = 0; i < count; i++)
            {
                double angle = i * Math.PI * 2 / count;
                float x = (float)Math.Cos(angle), y = (float)Math.Sin(angle);
                path.Move(x * inner, y * inner).Line(x * outer, y * outer);
            }
            return path;
        }

        private static GlassPath Sigil()
        {
            GlassPath path = new GlassPath();
            foreach (PointF[] shape in GlassCallSigil.Shapes(1))
            {
                path.Move(shape[0].X * .315f, shape[0].Y * .315f - 2);
                for (int i = 1; i < shape.Length; i++) path.Line(shape[i].X * .315f, shape[i].Y * .315f - 2);
                path.Close();
            }
            return path;
        }

        private static GlassPath Skull()
        {
            GlassPath p = new GlassPath { EvenOdd = true };
            p.Move(0, -25).Cubic(11, -25, 20, -17, 20, -7).Cubic(20, 0, 17, 5, 12, 8)
                .Line(12, 17).Line(7, 17).Line(7, 12).Line(3, 12).Line(3, 17).Line(-3, 17)
                .Line(-3, 12).Line(-7, 12).Line(-7, 17).Line(-12, 17).Line(-12, 8)
                .Cubic(-17, 5, -20, 0, -20, -7).Cubic(-20, -17, -11, -25, 0, -25).Close();
            p.Add(GlassPath.Ellipse(new RectangleF(-13, -9, 10, 10)));
            p.Add(GlassPath.Ellipse(new RectangleF(3, -9, 10, 10)));
            return p.Add(GlassPath.Poly(0, 2, -3, 7, 3, 7));
        }

        internal static void Preview(GlassCanvas g, float x, float y, float size, int skin, int colour)
        {
            Face(g, x, y, size, skin, colour, new CoinPose { Height = 1, Alpha = 1, Front = true, Shine = 1 });
        }

        internal static CoinPose Toss(GlassCanvas g, RectangleF box, double ms, bool win, bool reduced, int skin, int colour, double outAt = -1, double outMs = -1)
        {
            float size = Math.Min(box.Width * .77f, box.Height * .51f);
            return Toss(g, box.X + box.Width / 2, box.Bottom - 4 - size / 2, size, box.Height - size - 5, ms, win, reduced, skin, colour, outAt, outMs);
        }

        internal static CoinPose Toss(GlassCanvas g, float x, float rest, float size, float lift, double ms, bool win, bool reduced, int skin, int colour, double outAt = -1, double outMs = -1)
        {
            CoinPose pose = CoinPose.At(ms, win, reduced, outAt, outMs);
            float ground = rest + size / 2, y = rest - pose.Lift * lift;
            if (!reduced && pose.Alpha > 0)
            {
                RectangleF shadow = new RectangleF(x - .48f * size * pose.Shadow, ground - 3, .96f * size * pose.Shadow, 6);
                g.PushOpacity((.65f - .45f * pose.Lift) * pose.Alpha);
                g.Fill(GlassPath.Ellipse(shadow), shade, shadow);
                g.Pop();
            }
            Face(g, x, y, size, skin, colour, pose);
            if (win && pose.Flash > 0 && !reduced) Ring(g, x, y, size, 1 - pose.Flash / 1f);
            return pose;
        }

        internal static void Face(GlassCanvas g, float x, float y, float size, int skin, int colour, CoinPose pose)
        {
            if (pose.Alpha <= 0) return;
            int kind = skin - PointsShop.Gunmetal;
            float unit = size / 100, edge = pose.Edge * 100, k = 100 / size;
            bool fade = pose.Alpha < 1;
            if (fade) g.PushOpacity(pose.Alpha);
            g.Save();
            g.Translate(x, y);
            g.ScaleAt(unit, unit, 0, 0);
            if (edge > .01f)
            {
                RectangleF low = new RectangleF(-50, (edge - 100 * pose.Height) / 2, 100, 100 * pose.Height);
                RectangleF side = new RectangleF(-50, -edge / 2, 100, edge);
                g.Fill(side, rims[kind], side);
                g.Fill(GlassPath.Ellipse(low), rims[kind], low);
                for (int i = -49; i < 50; i += 3)
                {
                    float line = 50 * pose.Height * (float)Math.Sqrt(1 - i * i / 2500f);
                    g.Line(i, line - edge / 2, i, line + edge / 2, Color.FromArgb(130, 36, 16, 18), 1.1f);
                }
            }
            g.Translate(0, -edge / 2);
            g.ScaleAt(1, pose.Height, 0, 0);
            g.Fill(rim, rims[kind], disk);
            g.Stroke(ticks, Color.FromArgb(116, 72, 25, 20), .68f);
            g.Fill(plate, faces[kind], disk);
            g.Stroke(marks, Color.FromArgb(138, 169, 180, 192), .76f);
            g.Stroke(inset, salmon, 1.05f);
            g.Stroke(inner, Color.FromArgb(93, salmon), .46f);
            string word = pose.Front ? "×2" : "×0";
            g.Text(word, rimStamp, Color.FromArgb(255, 74, 28, 20), new RectangleF(-14, 45.1f, 28, 4), GlassAlign.Center, 1, false);
            if (pose.Front)
            {
                g.Save();
                g.Translate(-.8f, -.7f);
                g.Fill(sigil, Color.FromArgb(232, 3, 7, 10));
                g.Restore();
                GlassGradient tint = ink[colour - PointsShop.Cyan];
                g.Fill(sigil, tint, markBox);
            }
            else
            {
                g.Save();
                g.Translate(-1.6f + pose.Cyan * k, 0);
                g.Fill(skull, Color.FromArgb(182, cyan));
                g.Translate(3.2f + pose.Pink * k - pose.Cyan * k, 0);
                g.Fill(skull, Color.FromArgb(175, pink));
                g.Restore();
                g.Fill(skull, red, markBox);
                g.Fill(new RectangleF(-24, -10, 30, 1.5f), Color.FromArgb(150, cyan));
                g.Fill(new RectangleF(-6, 5.5f, 32, 1.4f), Color.FromArgb(143, pink));
                g.Text("×0", backStamp, Color.FromArgb(255, 6, 8, 11), new RectangleF(-15, 19, 30, 8), GlassAlign.Center, 1, false);
            }
            RectangleF band = new RectangleF(-90 + 65 * pose.Travel, -108 + 30 * pose.Travel, 180, 114);
            if (pose.Shine < 1) g.PushOpacity(pose.Shine);
            g.Fill(plate, shine, band);
            if (pose.Shine < 1) g.Pop();
            g.Restore();
            if (fade) g.Pop();
        }

        private static void Ring(GlassCanvas g, float x, float y, float size, float t)
        {
            float out1 = 1 - (1 - t) * (1 - t) * (1 - t);
            float s = .7f + 1.2f * out1, r = .58f * size * s;
            GlassPath circle = GlassPath.Ellipse(new RectangleF(x - r, y - r, r * 2, r * 2));
            g.PushOpacity(1 - out1);
            g.Stroke(circle, Color.FromArgb(150, cyan), 7);
            g.Stroke(circle, cyan, 2);
            g.Pop();
        }
    }

    internal sealed class PointsAbove
    {
        internal const double Shown = 3300;
        private readonly Queue<PointsPay> waiting = new Queue<PointsPay>();
        internal PointsMoment Active { get; private set; }
        internal bool Linked { get; private set; }
        internal int Waiting { get { return waiting.Count; } }
        internal bool Pending { get { return Active != null || Waiting > 0; } }

        internal void Add(PointsPay pay, bool blocked)
        {
            waiting.Enqueue(pay);
            if (blocked) Trim();
        }

        private void Trim()
        {
            while (waiting.Count > 3) waiting.Dequeue();
            if (waiting.Count == 3 && !Linked) Active = null;
        }

        internal PointsMoment Tick(double now, bool blocked, bool reduced)
        {
            if (blocked)
            {
                Trim();
                if (Active != null) Active.Hold(now, true);
                return null;
            }
            if (Active != null)
            {
                Active.Hold(now, false);
                if (Active.Age(now) >= Active.ChipAt + Shown) Clear();
            }
            if (Active == null && waiting.Count > 0) Active = new PointsMoment(waiting.Dequeue(), now, reduced) { Above = true };
            return Active;
        }

        internal void LinkedChip(Action<string> play)
        {
            if (Linked || Active == null) return;
            Linked = true;
            if (play != null && Active.Pay.Flip < 0) play("pop-above");
        }

        private void Clear() { Active = null; Linked = false; }

        internal void Choose(Action open)
        {
            if (!Linked || Active == null) return;
            Clear();
            open();
        }
    }

    internal sealed class GlassPointsAbove : Overlay, IGlassScene
    {
        private static readonly GlassFont gainFont = new GlassFont(GlassFace.Rajdhani, 700, 14, .1f, 14, false), sourceFont = new GlassFont(GlassFace.Rajdhani, 700, 11, .16f, 11, false);
        private static readonly GlassGradient chipFill = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(219, 20, 44, 52)), new GlassStop(1, Color.FromArgb(235, 8, 18, 24)));
        private PointsMoment last;
        private float scale;
        private int skin, sigil;
        private bool chip, steady, coin;
        private readonly Action open;

        internal GlassPointsAbove(Action open) : base("Capri points")
        {
            this.open = open;
            ClickThrough = true;
            Look.UsePointer(this);
        }

        private float ChipWidth
        {
            get
            {
                GlassFont gain = gainFont;
                return 12 + 12 + 8 + Wide(Gain, gain) + (last.Pay.Source.Length > 0 ? 8 + Wide(last.Pay.Source, sourceFont) : 0) + 10;
            }
        }

        private static float Wide(string words, GlassFont font)
        {
            GlassType type = GlassGpu.Type;
            return type == null ? words.Length * font.Size * .6f : type.Measure(words, font, 1000, 1).Width;
        }

        private string Gain { get { return last.Pay.Flip < 0 ? "+" + last.Pay.Gain : last.Pay.Flip == 0 ? "×0" : "×2 · +" + last.Pay.Gain; } }

        SizeF IGlassScene.Size { get { return coin ? new SizeF(Math.Max(122, ChipWidth), 94) : new SizeF(ChipWidth, 30); } }
        bool IGlassScene.Moving(double now) { return false; }

        internal void Place(PointsMoment moment, double now, Point head, Rectangle area, float k, PointsShop shop)
        {
            double age = moment.Age(now);
            bool link = age >= moment.ChipAt;
            bool showCoin = moment.Tosses && age < (moment.Reduced ? moment.ChipAt + PointsMoment.Fade : moment.ChipAt + 350);
            double shown = age - moment.ChipAt;
            bool settled = link && !showCoin && shown >= 264 && shown < PointsAbove.Shown - 330;
            bool paint = !Visible || !steady || !settled || last != moment || chip != link || coin != showCoin || scale != k || skin != shop.Skin || sigil != shop.Sigil;
            last = moment;
            chip = link;
            coin = showCoin;
            steady = settled;
            scale = k;
            skin = shop.Skin;
            sigil = shop.Sigil;
            if (ClickThrough == link)
            {
                ClickThrough = !link;
                if (IsHandleCreated)
                {
                    int style = Native.GetWindowLong(Handle, -20);
                    Native.SetWindowLong(Handle, -20, ClickThrough ? style | 0x20 : style & ~0x20);
                }
            }
            SizeF size = ((IGlassScene)this).Size;
            int w = (int)Math.Ceiling(size.Width * k), h = (int)Math.Ceiling(size.Height * k);
            int x = Math.Max(area.Left, Math.Min(head.X - w / 2, area.Right - w));
            int y = Math.Max(area.Top, Math.Min(head.Y - h - (int)(10 * k), area.Bottom - h));
            Point at = new Point(x, y);
            if (!paint && at == Location) return;
            Bitmap bitmap = paint ? GlassGpu.FrameBitmap(this, now, k) : Image;
            try { Present(bitmap, at); }
            catch { if (paint) bitmap.Dispose(); throw; }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && chip && Visible && ClientRectangle.Contains(e.Location)) open();
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x21) { message.Result = new IntPtr(3); return; }
            base.WndProc(ref message);
        }

        void IGlassScene.Draw(GlassCanvas g, double now)
        {
            SizeF size = ((IGlassScene)this).Size;
            RectangleF box = new RectangleF(0, 0, size.Width, size.Height);
            double age = last.Age(now);
            if (coin && !last.Off)
            {
                bool reduced = last.Reduced;
                GlassCoin.Toss(g, size.Width / 2, 70, 40, 49, age, last.Pay.Flip == 2, reduced, skin, sigil,
                    reduced ? last.ChipAt : last.ChipAt + 150, reduced ? PointsMoment.Fade : 200);
            }
            if (!chip) return;
            double shown = age - last.ChipAt;
            float rise = (float)Math.Max(0, Math.Min(1, shown / 264)), leave = (float)Math.Max(0, Math.Min(1, (shown - (PointsAbove.Shown - 330)) / 330));
            float ease = 1 - (1 - rise) * (1 - rise) * (1 - rise);
            float alpha = GlassMotion.Effective == GlassMotionMode.Full ? ease * (1 - leave) : Math.Min(1, (float)(shown / 160)) * (1 - leave);
            float dy = GlassMotion.Effective == GlassMotionMode.Full ? 10 * (1 - ease) - 6 * leave : 0;
            float chipW = ChipWidth;
            RectangleF body = new RectangleF((size.Width - chipW) / 2 + .6f, size.Height - 30 + .6f + dy, chipW - 1.2f, 28.8f);
            g.PushOpacity(alpha);
            g.Save();
            if (GlassMotion.Effective == GlassMotionMode.Full && ease < 1) g.ScaleAt(.9f + .1f * ease, .9f + .1f * ease, body.X + body.Width / 2, body.Bottom);
            GlassPath shape = GlassPath.Poly(body.Left + 8, body.Top, body.Right, body.Top, body.Right, body.Bottom, body.Left, body.Bottom, body.Left, body.Top + 8);
            bool loss = last.Pay.Flip == 0;
            Color rimInk = loss ? Color.FromArgb(191, 255, 95, 88) : Color.FromArgb(179, GlassUi.Cyan), gainInk = loss ? GlassUi.Red : GlassUi.Cyan;
            g.Fill(shape, chipFill, body);
            g.Stroke(shape, rimInk, 1);
            GlassPoints.Pt(g, body.X + 12, body.Y + 7.4f, 12, gainInk);
            float tx = body.X + 12 + 12 + 8, gw = Wide(Gain, gainFont);
            g.Text(Gain, gainFont, gainInk, new RectangleF(tx, body.Y + 7.4f, gw + 2, 14), GlassAlign.Left, 1, false);
            if (last.Pay.Source.Length > 0)
                g.Text(last.Pay.Source, sourceFont, Color.FromArgb(143, 233, 238), new RectangleF(tx + gw + 8, body.Y + 9.4f, body.Right - tx - gw - 10, 11), GlassAlign.Left, 1, false);
            g.Restore();
            g.Pop();
        }
    }

    internal sealed class GlassPoints : GlassPage
    {
        internal const int Max = 0, Daily = 1, OneTime = 2, Rewards = 3;
        internal const string BackKey = "points.back", TitleKey = "frame.points", DoubleKey = "points.double", CasinoKey = "points.casino";
        internal static readonly RectangleF BackBox = new RectangleF(0, 3, 66, 24), TitleBox = new RectangleF(284, 21, 100, 24);
        internal static readonly string[] Tabs = { "MAX", "DAILY", "ONE-TIME", "REWARDS" };
        internal static readonly string[] TabKeys = { "points.max", "points.daily", "points.onetime", "points.rewards" };
        private const string In = "points.in", Change = "points.change", Counting = "points.count";
        private static readonly RectangleF View = new RectangleF(0, 114, 438, 534);
        private static readonly GlassFont heading = new GlassFont(GlassFace.Title, 700, 20, .05f, 25, true);
        private static readonly GlassFont count = Rj(24, .06f, 22);
        private static readonly GlassFont mono115 = new GlassFont(GlassFace.Mono, 400, 11.5f, 0, 14, false);
        private static readonly GlassFont mono11 = new GlassFont(GlassFace.Mono, 400, 11, 0, 14, false);
        private static readonly GlassFont mono12 = new GlassFont(GlassFace.Mono, 400, 12, 0, 14, false);
        private static readonly GlassFont wrapNote = new GlassFont(GlassFace.Mono, 400, 11.5f, 0, 16.1f, false);
        private static readonly GlassFont compactCount = Rj(18, .01f, 22);
        private static readonly GlassFont pillNum = Rj(13, .06f), homeNum = Rj(16, .06f), homeUnit = Rj(10, .16f), plusFont = Rj(14, .04f);
        private static readonly GlassFont noteFont = Rj(10.5f, .16f), tabFont = Rj(12.5f, .14f), bandFont = Rj(16, .1f), statFont = Rj(12, .18f);
        private static readonly GlassFont durFont = Rj(18, .08f), heroFont = Rj(20, .06f), factFont = Rj(12.5f, .1f), whenFont = Rj(10, .16f);
        private static readonly GlassFont missionFont = Rj(14, .08f), payFont = Rj(12, .14f), stateFont = Rj(10.5f, .16f), followFont = Rj(13.5f, .08f);
        private static readonly GlassFont plusPay = Rj(12, .12f), titleFont = Rj(15, .08f), kindFont = Rj(10.5f, .16f), tileFont = Rj(11, .14f);
        private static readonly GlassFont lockFont = Rj(12, .14f), afterFont = Rj(9.5f, .14f), kLabel = new GlassFont(GlassFace.Title, 700, 10, .12f, 10, true);
        private static readonly GlassFont ctaFont = Rj(14, .16f), progFont = new GlassFont(GlassFace.Mono, 400, 12, 0, 12, false);
        private static readonly GlassFont subLabel = new GlassFont(GlassFace.Title, 700, 9.5f, .2f, 11.4f, true);
        private static readonly Color cyan = GlassUi.Cyan, ink = GlassUi.Ink, red = GlassUi.Red, dim = Color.FromArgb(201, 116, 111), gold = GlassUi.Gold;
        private static readonly Color headInk = Color.FromArgb(245, 128, 120), hotInk = Color.FromArgb(255, 179, 172), hotFill = Color.FromArgb(46, 232, 66, 70);
        private static readonly Color rule = Color.FromArgb(115, GlassUi.Red), track = Color.FromArgb(26, 255, 255, 255), faint = Color.FromArgb(41, 255, 95, 88);
        private static readonly GlassGradient miniFill = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(140, 44, 10, 16)), new GlassStop(1, Color.FromArgb(184, 14, 5, 8)));
        private static readonly GlassGradient miniOn = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(153, 14, 52, 60)), new GlassStop(1, Color.FromArgb(184, 6, 16, 20)));
        private static readonly GlassGradient hatch = GlassGradient.Stripes(135, Color.FromArgb(26, 255, 95, 88), 1.5f, 5);
        private static readonly GlassGradient frameHatch = GlassGradient.Stripes(135, Color.FromArgb(31, 244, 214, 70), 2, 6);
        private static readonly GlassPath ptRing = GlassPath.Svg("M12 1.5 22.5 12 12 22.5 1.5 12zm0 4.3L5.8 12l6.2 6.2 6.2-6.2z", true), ptDot = GlassPath.Svg("M12 8.6 15.4 12 12 15.4 8.6 12z");
        private static readonly GlassPath checkPath = GlassPath.Svg("M3.8 12.7l1.9-1.9 4.3 4.3 8.3-8.3 1.9 1.9L10 18.9z"), lockPath = GlassPath.Svg("M12 1.8a5.2 5.2 0 0 1 5.2 5.2v3h1.8V22H5V10h1.8V7A5.2 5.2 0 0 1 12 1.8zm0 2.1A3.1 3.1 0 0 0 8.9 7v3h6.2V7A3.1 3.1 0 0 0 12 3.9zm-1 9.6v4.2h2v-4.2z", true);
        private static readonly string[] labels = { "SMARTER REPLIES", "READS YOUR SCREEN", "LONGER JOBS" };
        private static readonly string[] dailyPay = { "+5 / HOUR", "+5 / 10 REPLIES", "+3 / 5 PATS", "+4 EACH", "+3 EACH", "+6 A JOB" };
        private readonly PointsShop shop;
        private int confirm = -1, dir = 1, ask = -1;
        private float edge = 438, coinX = 300;
        internal int Tab { get; private set; }
        internal double ShotToss = -1;
        private string Scroll { get { return TabKeys[Tab] + ".scroll"; } }

        internal GlassPoints(PointsShop shop, int tab = Max) { this.shop = shop; Tab = tab; }

        public override string Title { get { return "POINTS"; } }

        private static GlassFont Rj(float size, float spacing, float line = 0) { return new GlassFont(GlassFace.Rajdhani, 700, size, spacing, line > 0 ? line : size, false); }

        public override void Entered(int side, double now)
        {
            dir = side;
            if (Window == null) return;
            Window.Anim.Play(In, now);
            Window.Anim.Play(Counting, now);
            Window.Ui.Focus = BackKey;
        }

        internal void Select(int tab, double now)
        {
            if (tab == Tab) return;
            dir = tab < Tab ? -1 : 1;
            Tab = tab;
            confirm = ask = -1;
            if (Window != null) Window.Anim.Play(Change, now);
        }

        public override void Left() { confirm = ask = -1; }

        public override float AmbientFps(double now)
        {
            if (Tab == OneTime && GlassUi.Full)
                for (int i = 0; i < PointsShop.Follows.Length; i++)
                    if (shop.FollowState(i) == PointsShop.Checking) return 30;
            return Tab == Daily || shop.MaxActive ? 1 : 0;
        }

        public override bool Key(Keys key)
        {
            if (Window == null) return false;
            if (key == Keys.PageUp || key == Keys.PageDown)
            {
                Window.Ui.ScrollTo(Scroll, key == Keys.PageUp ? 0 : 1000);
                return true;
            }
            int step = key == Keys.Left || key == Keys.Up ? -1 : key == Keys.Right || key == Keys.Down ? 1 : 0;
            if (step == 0) return false;
            Window.Ui.Move(step);
            return true;
        }

        private static float Wide(GlassCanvas g, string words, GlassFont font) { return g.Measure(words, font, 1000, 1).Width; }

        private static void Put(GlassCanvas g, string words, GlassFont font, Color colour, float x, float centre, float width, GlassAlign align = GlassAlign.Left, bool ellipsis = false)
        {
            g.Text(words, font, colour, new RectangleF(x, centre - font.Line / 2, width, font.Line), align, 1, ellipsis);
        }

        private static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        internal static void Pt(GlassCanvas g, float x, float y, float size, Color colour)
        {
            float k = size / 24;
            g.Fill(ptRing.Placed(k, x, y), colour);
            g.Fill(ptDot.Placed(k, x, y), colour);
        }

        private static void Check(GlassCanvas g, float x, float y, float size, Color colour) { g.Fill(checkPath.Placed(size / 24, x, y), colour); }
        private static void Lock(GlassCanvas g, float x, float y, float size, Color colour) { g.Fill(lockPath.Placed(size / 24, x, y), colour); }

        private static void Mini(GlassCanvas g, RectangleF box, Color? rim = null, GlassGradient fill = null)
        {
            g.Fill(GlassPath.CutTopLeft(box, 10), fill ?? miniFill, box);
            g.Fill(GlassPath.RimTopLeft(box, 10, 1), rim ?? Color.FromArgb(140, 255, 95, 88));
        }

        private static void Tag(GlassCanvas g, RectangleF box, string words, GlassFont font, Color colour, Color rim)
        {
            g.Inset(box, rim, 1);
            Put(g, words, font, colour, box.X, box.Y + box.Height / 2, box.Width, GlassAlign.Center);
        }

        internal static string NoteText(PointsShop shop, bool seen, out bool lit)
        {
            int n = shop.Balance;
            lit = false;
            if (shop.MaxActive) { lit = true; return "MAX ON"; }
            if (!PointsShop.FundedMax) return n < PointsShop.PassPrices[0] ? (PointsShop.PassPrices[0] - n) + " TO MAX 1H" : "MAX OPENS SOON";
            if (shop.MaxReady)
            {
                lit = true;
                return seen ? "ENOUGH FOR MAX 1H" : "MAX READY";
            }
            return n < PointsShop.PassPrices[0] ? (PointsShop.PassPrices[0] - n) + " TO MAX 1H" : "MAX BACK AT MIDNIGHT";
        }

        internal static float PillWidth(GlassCanvas g, string number, bool home, bool dot)
        {
            float number2 = Wide(g, number, home ? homeNum : pillNum);
            if (home) return 8 + 12 + 6 + number2 + 6 + Wide(g, "PTS", homeUnit) + 10;
            return 8 + 11 + 6 + number2 + 9 + (dot ? 9 : 0);
        }

        internal static bool Pill(GlassUi ui, string id, RectangleF box, string number, bool home, bool ready, PointsMoment moment, bool active = false, bool dot = false)
        {
            GlassCanvas g = ui.G;
            float width = PillWidth(g, number, home, !home && dot), cut = home ? 7 : 6;
            RectangleF chip = new RectangleF(box.Right - width, box.Y, width, box.Height);
            bool open = ui.Hit(id, chip), lit = ready || active && !home;
            float hover = lit ? 0 : home ? ui.HoverT(id, 150) : ui.IsHot(id) ? 1 : 0;
            Color text = lit || home && active ? cyan : Mix(Color.FromArgb(255, 138, 132), hotInk, hover);
            Color rim = lit ? cyan : home ? Color.FromArgb(191, 255, 95, 88) : Color.FromArgb(179, 255, 95, 88);
            Color fill = lit ? Color.FromArgb(20, 94, 240, 246) : Mix(home ? Color.FromArgb(153, 40, 8, 14) : Color.FromArgb(140, 40, 8, 14), hotFill, hover);
            if (home) ui.PressBegin(id, chip, .94f);
            g.Fill(GlassPath.CutBottomRight(chip, cut), fill);
            g.Fill(GlassPath.RimBottomRight(chip, cut, 1), rim);
            float iconSize = home ? 12 : 11, x = chip.X + 8, centre = chip.Y + chip.Height / 2;
            Pt(g, x, centre - iconSize / 2, iconSize, text);
            x += iconSize + 6;
            GlassFont font = home ? homeNum : pillNum;
            float wide = Wide(g, number, font);
            DrawCount(g, number, font, text, new RectangleF(x, centre - font.Line / 2, wide + 1, font.Line), home ? moment : null, ui.Now, -1);
            if (home) Put(g, "PTS", homeUnit, lit || active ? cyan : dim, x + wide + 6, centre, 40);
            if (!home && dot)
            {
                float cx = chip.Right - 9;
                g.Blur(GlassPath.Ellipse(new RectangleF(cx - 3, centre - 3, 6, 6)), Color.FromArgb(204, cyan), 3);
                g.Fill(GlassPath.Poly(cx, centre - 3, cx + 3, centre, cx, centre + 3, cx - 3, centre), cyan);
            }
            if (home) ui.PressEnd();
            ui.FocusRing(id, chip);
            if (home) Land(g, chip, moment, ui.Now);
            return open;
        }

        private static void DrawCount(GlassCanvas g, string words, GlassFont font, Color colour, RectangleF box, PointsMoment moment, double now, float entry)
        {
            float t = -1;
            if (GlassUi.Full)
            {
                double age = moment == null ? -1 : moment.Age(now) - moment.ResultAt;
                if (age >= 0 && age < PointsMoment.CountMs && !moment.Reduced && moment.Pay.Gain > 0) t = (float)(age / PointsMoment.CountMs);
                else if (entry >= 0 && entry < 1) t = entry;
            }
            if (t < 0)
            {
                g.Text(words, font, colour, box, GlassAlign.Left, 1, false);
                return;
            }
            GlassPose pose = GlassMoves.Roll(t, box.Height);
            g.PushClip(box);
            g.PushOpacity(pose.Opacity);
            box.Y += pose.Y;
            g.Text(words, font, colour, box, GlassAlign.Left, 1, false);
            g.Pop();
            g.Pop();
        }

        private static void Land(GlassCanvas g, RectangleF chip, PointsMoment moment, double now)
        {
            if (moment == null || moment.Off || moment.Pay.Gain <= 0) return;
            double age = moment.Age(now) - moment.ResultAt;
            if (age < 0 || age >= PointsMoment.PlusMs) return;
            float t = (float)(age / PointsMoment.PlusMs), alpha, y = 0;
            if (moment.Reduced) alpha = t < .3f ? t / .3f : 1 - (t - .3f) / .7f;
            else
            {
                float q = t < .25f ? GlassEase.Out.At(t / .25f) : 1 - GlassEase.Out.At((t - .25f) / .75f);
                alpha = q;
                y = 6 - 26 * GlassEase.Out.At(t);
            }
            if (alpha <= 0) return;
            string label = "+" + moment.Pay.Gain;
            float wide = Wide(g, label, plusFont);
            g.PushOpacity(Math.Min(1, alpha));
            g.Text(label, plusFont, cyan, new RectangleF(chip.Right - 8 - wide, chip.Y - 4 + y, wide + 2, 14), GlassAlign.Left, 1, false);
            g.Pop();
        }

        internal static void Charge(GlassUi ui, string key, PointsShop shop, RectangleF bar, float pulse, int shown)
        {
            GlassCanvas g = ui.G;
            g.Fill(bar, track);
            if (shop == null) return;
            float goal = Math.Min(1, (float)shown / PointsShop.PassPrices[0]);
            float progress = ui.Anim.Value(key, goal, 300, GlassEase.Out, GlassKind.Move, ui.Now);
            bool lit = shop.MaxReady || shop.MaxActive;
            RectangleF fill = new RectangleF(bar.X, bar.Y, bar.Width * progress, bar.Height);
            if (fill.Width <= 0) return;
            if (lit) g.Blur(GlassPath.Rect(fill), Color.FromArgb(179, cyan), 4);
            g.Fill(fill, lit ? cyan : red);
            if (pulse > 0) g.Fill(fill, Color.FromArgb((int)(pulse * 145), Color.White));
        }

        internal static void NoteRow(GlassUi ui, string key, PointsShop shop, float x, float right, float centre, bool seen, float pulse, int shown)
        {
            GlassCanvas g = ui.G;
            bool lit;
            string note = shop == null ? "" : NoteText(shop, seen, out lit);
            lit = shop != null && (shop.MaxActive || shop.MaxReady);
            float wide = Wide(g, note, noteFont), dotW = shop != null && shop.MaxReady && !seen ? 12 : 0;
            float noteLeft = right - wide - dotW;
            Charge(ui, key, shop, new RectangleF(x, centre - 1.5f, noteLeft - 8 - x, 3), pulse, shown);
            if (dotW > 0)
            {
                float cx = noteLeft + 3;
                g.Blur(GlassPath.Ellipse(new RectangleF(cx - 3, centre - 3, 6, 6)), Color.FromArgb(204, cyan), 3);
                g.Fill(GlassPath.Poly(cx, centre - 3, cx + 3, centre, cx, centre + 3, cx - 3, centre), cyan);
            }
            Put(g, note, noteFont, lit ? cyan : dim, noteLeft + dotW, centre, wide + 2);
        }

        private void Header(GlassUi ui, double now)
        {
            GlassCanvas g = ui.G;
            ui.BeginRise(In, 0, dir, GlassMoves.RiseX);
            if (ui.BackTriButton(BackKey, BackBox, "HOME") && Window != null) Window.Back();
            g.Text(Title, heading, headInk, new RectangleF(77, 2.5f, 125, 25), GlassAlign.Left, 1, false);
            string balance = Window == null ? shop.BalanceText : Window.PointsText(shop, now);
            PointsMoment moment = Window == null ? null : Window.PointsLand;
            GlassFont digits = count;
            float wide = Wide(g, balance, digits);
            if (wide > 100)
            {
                digits = compactCount;
                wide = Wide(g, balance, digits);
            }
            float units = Wide(g, "PTS", homeUnit), left = 438 - units - 7 - wide, entry = Window == null ? -1 : Window.Anim.Run(Counting, 0, (float)PointsMoment.CountMs, now);
            Pt(g, left - 7 - 15, 7.5f, 15, ink);
            coinX = left - 7 - 15 - 12 - 20;
            DrawCount(g, balance, digits, ink, new RectangleF(left, 15 - digits.Line / 2, wide + 1, digits.Line), moment, now, entry);
            Put(g, "PTS", homeUnit, dim, 438 - units, 15, units + 2);
            bool seen = Window == null || !Window.MaxUnseen;
            NoteRow(ui, "points.bar.page", shop, 0, 438, 48, seen, Window == null ? 0 : Window.MaxPulse(now), Window == null ? shop.Balance : Window.PointsShown(shop, now));
            ui.EndRise();
        }

        internal void DrawOver(GlassCanvas g, double now)
        {
            PointsMoment moment = Window == null ? null : Window.PointsLand;
            bool shot = ShotToss >= 0;
            if (!shot && (moment == null || !moment.Tosses)) return;
            double age = shot ? ShotToss : moment.Age(now);
            GlassCoin.Toss(g, coinX, 15, 40, 70, age, shot || moment.Pay.Flip == 2, !shot && moment.Reduced, shop.Skin, shop.Sigil);
        }

        public override void Draw(GlassUi ui, double now)
        {
            GlassCanvas g = ui.G;
            Header(ui, now);
            ui.BeginRise(In, 1, dir, GlassMoves.RiseX);
            for (int i = 0; i < Tabs.Length; i++)
            {
                RectangleF box = TabBox(i);
                bool on = Tab == i;
                if (ui.TabHit(TabKeys[i], box)) Pick(ui, i);
                bool hot = ui.IsHot(TabKeys[i]);
                Color fill = ui.Anim.Value(TabKeys[i] + ".f", on ? Color.FromArgb(15, 94, 240, 246) : hot ? Color.FromArgb(36, 255, 95, 88) : Color.FromArgb(46, 90, 18, 28), GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, ui.Now);
                Color text = ui.Anim.Value(TabKeys[i] + ".i", on ? cyan : red, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, ui.Now);
                ui.PressBegin(TabKeys[i], box, GlassMoves.TilePunch);
                g.Fill(box, fill);
                g.Inset(box, Color.FromArgb(89, 255, 95, 88), 1);
                Put(g, Tabs[i], tabFont, text, box.X, box.Y + box.Height / 2, box.Width, GlassAlign.Center);
                ui.PressEnd();
                ui.FocusRing(TabKeys[i], box);
            }
            ui.ChipRing("points.tabs", TabBox(Tab));
            ui.EndRise();

            float height = Tab == Max ? 368 : Tab == Daily ? 530 : Tab == OneTime ? 647 : 550;
            edge = height > View.Height ? 430 : 438;
            ui.BeginScroll(Scroll, View, height);
            if (Tab == Max) DrawMax(ui);
            else if (Tab == Daily) DrawDaily(ui);
            else if (Tab == OneTime) DrawOneTime(ui);
            else DrawRewards(ui);
            ui.EndScroll();

            if (shop.Note != null) Put(g, shop.Note, mono115, ink, 0, 657, 438);
            g.Fill(new RectangleF(0, 674, 438, 1), Color.FromArgb(179, 232, 66, 70));
            Put(g, "Points stay on this PC. Max passes come from a shared daily pool.", mono115, dim, 0, 691, 438);
        }

        internal static RectangleF TabBox(int id) { return new RectangleF(id * 111, 68, 105, 34); }

        private void Pick(GlassUi ui, int next)
        {
            if (Tab == next) return;
            dir = next > Tab ? 1 : -1;
            Tab = next;
            confirm = ask = -1;
            ui.Anim.Play(Change, ui.Now);
            if (Window != null) Window.Changed();
        }

        private float Band(GlassUi ui, float y, string name, string note = null, string total = null)
        {
            GlassCanvas g = ui.G;
            Put(g, name, bandFont, red, 0, y + 14, 300);
            float right = edge;
            if (total != null)
            {
                float w = Wide(g, total, statFont);
                Put(g, total, statFont, cyan, right - w - 2, y + 14, w + 4);
                right -= w + 10;
            }
            if (note != null)
            {
                float w = Wide(g, note, mono115);
                Put(g, note, mono115, dim, right - w - 2, y + 14, w + 4);
            }
            g.Fill(new RectangleF(0, y + 28, 438, 1), Color.FromArgb(115, 255, 95, 88));
            return y + 39;
        }

        private static void Bar(GlassCanvas g, float x, float y, float width, float progress, Color colour)
        {
            g.Fill(new RectangleF(x, y, width, 3), track);
            if (progress > 0) g.Fill(new RectangleF(x, y, width * Math.Min(1, progress), 3), colour);
        }

        private void BeginUp(GlassUi ui, int index)
        {
            float t = 1;
            GlassPose pose = new GlassPose(1);
            if (GlassUi.Full)
            {
                float r = ui.Anim.Run(Change, GlassMoves.ListDelay(index), GlassMoves.UpMs, ui.Now);
                pose = GlassMoves.Up(r < 0 ? 1 : r);
            }
            else
            {
                float r = ui.Anim.Run(Change, 0, GlassMoves.ReducedInMs, ui.Now);
                t = r < 0 ? 1 : r;
                pose = new GlassPose(GlassMoves.FadeIn(t));
            }
            ui.G.PushOpacity(pose.Opacity);
            ui.G.Save();
            ui.G.Translate(0, pose.Y);
        }

        private void EndUp(GlassUi ui)
        {
            ui.G.Restore();
            ui.G.Pop();
        }

        private bool IconKey(GlassUi ui, string key, RectangleF box, string words, bool lowered)
        {
            GlassCanvas g = ui.G;
            if (lowered) g.PushOpacity(.4f);
            bool click = ui.Button(key, box, "", GlassButton.KSmall);
            Color text = ui.IsHot(key) ? hotInk : headInk;
            float inner = 12 + 6 + Wide(g, words, kLabel), x = box.X + (box.Width - inner) / 2;
            Pt(g, x, box.Y + box.Height / 2 - 6, 12, text);
            Put(g, words, kLabel, text, x + 18, box.Y + box.Height / 2, inner);
            if (lowered) g.Pop();
            return click;
        }

        private static string PassWhy(PointsShop shop, int i)
        {
            if (!PointsShop.FundedMax) return PointsShop.PassLock;
            if (shop.Redeeming) return "Redeeming...";
            if (shop.MaxActive) return "One pass at a time";
            int need = PointsShop.PassPrices[i] - shop.Balance;
            return need > 0 ? "Need " + need + " more points" : null;
        }

        private void DrawMax(GlassUi ui)
        {
            GlassCanvas g = ui.G;
            DateTimeOffset now = shop.Now;
            bool active = shop.MaxActive;
            ui.BeginRise(Change, 0, dir, GlassMoves.RiseX);
            RectangleF hero = new RectangleF(0, 0, 438, 91);
            Mini(g, hero, active ? (Color?)Color.FromArgb(179, cyan) : null, active ? miniOn : null);
            RectangleF icon = new RectangleF(14, 12, 42, 42);
            g.Fill(icon, Color.FromArgb(153, 40, 8, 14));
            g.Fill(icon, hatch, icon);
            g.Inset(icon, Color.FromArgb(140, cyan), 1);
            GlassIcons.Rich(g, "brain", new RectangleF(22, 20, 26, 26), GlassHue.Cyan, 0);
            Put(g, "MAX INTELLIGENCE", heroFont, cyan, 68, 25, 346);
            g.Text("HER CLAUDE BRAIN, NOT HER FREE ONE", subLabel, red, new RectangleF(68, 40, 346, 11.4f), GlassAlign.Left, 1, false);
            if (active)
            {
                Put(g, "ENDS IN", mono115, dim, 14, 70, 95);
                TimeSpan left = shop.MaxEnds - shop.Now;
                Put(g, left.ToString(@"hh\:mm\:ss"), mono12, cyan, 100, 70, 306);
            }
            else
            {
                float x = 14;
                for (int i = 0; i < labels.Length; i++)
                {
                    Check(g, x, 65, 14, cyan);
                    Put(g, labels[i], factFont, ink, x + 20, 72, 200);
                    x += 20 + Wide(g, labels[i], factFont) + 14;
                }
            }
            ui.EndRise();

            ui.BeginRise(Change, 1, dir, GlassMoves.RiseX);
            float y = Band(ui, 101, "PASSES", "today 0/2 on this PC");
            ui.EndRise();
            for (int i = 0; i < PointsShop.Passes.Length; i++)
            {
                string why = PassWhy(shop, i);
                float h = why != null ? 62 : 42;
                BeginUp(ui, i);
                RectangleF row = new RectangleF(0, y, 438, h);
                Mini(g, row);
                Put(g, PointsShop.Passes[i], durFont, red, 12, y + 21, 86);
                Put(g, "up to " + PointsShop.PassReplies[i] + " replies", mono115, dim, 110, y + 21, 200);
                string price = PointsShop.PassPrices[i] + " PTS";
                float w = 12 + 6 + Wide(g, price, kLabel) + 18;
                string key = "points.pass." + i;
                if (IconKey(ui, key, new RectangleF(428 - w, y + 9, w, 24), price, why != null))
                {
                    if (why != null) ui.Cue("denied");
                    else if (Window != null) Window.RedeemPointsPass(i);
                }
                if (why != null)
                {
                    bool soon = !PointsShop.FundedMax;
                    Lock(g, 12, y + 38, 12, soon ? dim : gold);
                    Put(g, why, mono115, soon ? dim : gold, 30, y + 44, 380);
                }
                EndUp(ui);
                y += h + 10;
            }
            ui.BeginRise(Change, 4, dir, GlassMoves.RiseX);
            RectangleF pool = new RectangleF(0, y, 438, 32);
            g.Fill(pool, Color.FromArgb(31, 90, 18, 28));
            g.Inset(pool, Color.FromArgb(61, 255, 95, 88), 1);
            bool openPool = PointsShop.FundedMax;
            GlassPath light = GlassPath.Poly(16.5f, y + 11.5f, 21.5f, y + 16, 16.5f, y + 20.5f, 11.5f, y + 16);
            if (openPool) g.Fill(light, cyan); else g.Stroke(light, dim, 1);
            string poolLabel = !openPool ? "MAX PASSES OPEN SOON" : !string.IsNullOrEmpty(shop.MaxNote) ? shop.MaxNote.ToUpperInvariant() : "MAX PASSES OPEN";
            Color poolInk = !openPool ? dim : !string.IsNullOrEmpty(shop.MaxNote) && !shop.MaxActive && !shop.Redeeming ? gold : cyan;
            Put(g, poolLabel, statFont, poolInk, 30, y + 16, 260, GlassAlign.Left, true);
            string sub = openPool ? "shared daily pool" : "points keep counting";
            Put(g, sub, mono115, dim, 428 - Wide(g, sub, mono115), y + 16, Wide(g, sub, mono115) + 4);
            ui.EndRise();
            y += 42;
            ui.BeginRise(Change, 5, dir, GlassMoves.RiseX);
            Mini(g, new RectangleF(0, y, 438, 42));
            Put(g, "EARN MORE", subLabel, red, 12, y + 21, 90, GlassAlign.Left);
            string earned = "+" + shop.TodayTotal(now) + " of " + PointsShop.DailyMax + " today";
            float labelRight = 12 + Wide(g, "EARN MORE", subLabel), buttonW = ui.ButtonFit("MISSIONS", GlassButton.KSmall) + 12, noteW = Wide(g, earned, mono115);
            float barX = labelRight + 10, free = 428 - buttonW - 10 - noteW - 10 - barX - 20, barW = Math.Min(120, Math.Max(40, free / 2));
            Bar(g, barX, y + 19.5f, barW, (float)shop.TodayTotal(now) / PointsShop.DailyMax, red);
            Put(g, earned, mono115, dim, barX + barW + 10, y + 21, noteW + 4);
            if (ui.Button("points.earn", new RectangleF(428 - buttonW, y + 9, buttonW, 24), "MISSIONS >", GlassButton.KSmall))
            {
                ui.TabSound();
                Pick(ui, Daily);
            }
            ui.EndRise();
        }

        private void DrawDaily(GlassUi ui)
        {
            GlassCanvas g = ui.G;
            DateTimeOffset now = shop.Now;
            ui.BeginRise(Change, 0, dir, GlassMoves.RiseX);
            Mini(g, new RectangleF(0, 0, 438, 90));
            GlassCoin.Preview(g, 27, 45, 30, shop.Skin, shop.Sigil);
            Put(g, "DOUBLE OR NOTHING", titleFont, red, 52, 18, 300);
            string flips = shop.FlipsLeft(now) + " flips left today";
            Put(g, flips, mono115, dim, 52, 37, 261);
            if (shop.LastFlip >= 0)
            {
                float x = 52 + Wide(g, flips, mono115) + 6;
                g.Text("LAST", subLabel, dim, new RectangleF(x, 31.3f, 40, 11.4f), GlassAlign.Left, 1, false);
                string result = shop.LastFlip == 2 ? "WIN +" + shop.LastGain : "NOTHING +0";
                Put(g, result, Rj(11, .16f), shop.LastFlip == 2 ? cyan : red, x + Wide(g, "LAST", subLabel) + 6, 37, 140);
            }
            g.Text("Only this payout is at stake.", wrapNote, dim, new RectangleF(52, 48, 320, 16.1f), GlassAlign.Left, 1, false);
            g.Text("Your balance is never bet.", wrapNote, dim, new RectangleF(52, 64.1f, 320, 16.1f), GlassAlign.Left, 1, false);
            RectangleF toggle = new RectangleF(384, 34, 44, 22);
            if (ui.Hit(DoubleKey, toggle) && shop.SetDouble(!shop.Double)) ui.SwitchSound(shop.Double);
            bool on = shop.Double;
            g.Fill(toggle, on ? Color.FromArgb(31, 94, 240, 246) : Color.FromArgb(179, 40, 8, 14));
            g.Inset(toggle, on ? cyan : Color.FromArgb(179, 255, 95, 88), 1);
            float slide = ui.Anim.Value("points.knob", on ? 1f : 0f, 240, GlassEase.Snap, GlassKind.Move, ui.Now);
            Color knob = ui.Anim.Value("points.knob.c", on ? cyan : red, 150, GlassEase.Linear, GlassKind.Look, ui.Now);
            RectangleF pip = new RectangleF(387 + 22 * slide, 37, 16, 16);
            if (on) g.Blur(GlassPath.Rect(pip), Color.FromArgb(204, cyan), 4);
            g.Fill(pip, knob);
            ui.FocusRing(DoubleKey, toggle);
            ui.EndRise();

            ui.BeginRise(Change, 1, dir, GlassMoves.RiseX);
            RectangleF casinoBox = new RectangleF(0, 98, 438, 68);
            Mini(g, casinoBox);
            GlassCoin.Preview(g, 19, 132, 18, shop.Skin, shop.Sigil);
            GlassCoin.Preview(g, 30, 128, 22, shop.Skin, shop.Sigil);
            GlassCoin.Preview(g, 41, 132, 18, shop.Skin, shop.Sigil);
            Put(g, "TRIPLE COIN FLIP", titleFont, gold, 60, 117, 260);
            g.Text("Flip 1–3 coins at once for up to 8×.", wrapNote, dim, new RectangleF(60, 129, 270, 16.1f), GlassAlign.Left, 1, false);
            g.Text("Full screen · uses your points balance.", wrapNote, dim, new RectangleF(60, 146, 270, 16.1f), GlassAlign.Left, 1, false);
            if (ui.Button(CasinoKey, new RectangleF(352, 119, 76, 26), "PLAY", GlassButton.CtaSmall))
            {
                ui.PageSound();
                GlassCasino.Open(shop, delegate { if (Window != null) Window.Changed(); });
            }
            ui.EndRise();

            ui.BeginRise(Change, 2, dir, GlassMoves.RiseX);
            float y = Band(ui, 176, "DAILY", "resets at midnight", "+" + shop.TodayTotal(now) + " / " + PointsShop.DailyMax);
            ui.EndRise();
            ui.BeginRise(Change, 3, dir, GlassMoves.RiseX);
            for (int i = 0; i < PointsShop.Missions.Length; i++)
            {
                if (i == PointsShop.Computer) Arcade(ui, y + i * 45);
                Mission(ui, i, y + (i < PointsShop.Computer ? i : i + 1) * 45, now);
            }
            ui.EndRise();
        }

        private void Arcade(GlassUi ui, float y)
        {
            GlassCanvas g = ui.G;
            g.PushOpacity(.55f);
            Put(g, "ARCADE ROUNDS", missionFont, ink, 2, y + 13, 237);
            float x = 2 + Wide(g, "ARCADE ROUNDS", missionFont) + 8, w = Wide(g, "AFTER 1.0", afterFont) + 10;
            Tag(g, new RectangleF(x, y + 5, w, 16), "AFTER 1.0", afterFont, gold, Color.FromArgb(153, 244, 214, 70));
            Put(g, "TODAY 0/4", mono11, dim, 238, y + 13, 79, GlassAlign.Right);
            Put(g, "+3 / 3 ROUNDS", payFont, cyan, 325, y + 13, edge - 325, GlassAlign.Right);
            string state = "PING PONG, SNAKE, BREAKOUT…";
            float stateW = Math.Max(118, Wide(g, state, stateFont)), stateX = edge - stateW, progX = stateX - 5 - 68;
            Bar(g, 2, y + 29.5f, progX - 8 - 2, 0, red);
            Put(g, "0/3", progFont, ink, progX, y + 31, 68, GlassAlign.Right);
            Put(g, state, stateFont, dim, stateX, y + 31, stateW, GlassAlign.Right);
            g.Fill(new RectangleF(0, y + 44, 438, 1), Color.FromArgb(41, 255, 95, 88));
            g.Pop();
        }

        private void Mission(GlassUi ui, int id, float y, DateTimeOffset now)
        {
            GlassCanvas g = ui.G;
            int today = shop.Today(id, now), max = PointsShop.Limits[id], progress = shop.Progress(id), goal = PointsShop.Goals[id];
            bool capped = today >= max;
            int meter = goal == 1 ? today : capped ? goal : progress, meterMax = goal == 1 ? max : goal;
            string value = id == PointsShop.Company ? (meter / 60000) + "/60 MIN" : meter + "/" + meterMax;
            string status = shop.Status(id, now);
            Color statusInk = capped ? dim : cyan, bar = capped ? Color.FromArgb(140, 201, 116, 111) : red;
            if (capped) status = "DONE · BACK AT MIDNIGHT";
            else if (id == PointsShop.Company)
            {
                if (status == null) status = "COUNTING";
                else
                {
                    status = status == "Paused while you're away" ? "PAUSED WHILE YOU’RE AWAY" : "PAUSED · ASLEEP OR HIDDEN";
                    statusInk = bar = gold;
                }
            }
            else if (status == null) status = meter > 0 ? "ON ITS WAY" : "NOT STARTED";
            if (id == PointsShop.Pats && status.StartsWith("Cooldown", StringComparison.Ordinal)) statusInk = bar = gold;
            if (status == "NOT STARTED") statusInk = dim;
            Put(g, PointsShop.Missions[id].ToUpperInvariant(), missionFont, ink, 2, y + 13, 237);
            Put(g, "TODAY " + today + "/" + max + (id == PointsShop.Company ? " H" : ""), mono11, dim, 238, y + 13, 79, GlassAlign.Right);
            Put(g, dailyPay[id], payFont, cyan, 325, y + 13, edge - 325, GlassAlign.Right);
            status = status.ToUpperInvariant();
            float stateW = Math.Max(118, Wide(g, status, stateFont)), stateX = edge - stateW, progX = stateX - 5 - 68;
            Bar(g, 2, y + 29.5f, progX - 8 - 2, (float)meter / meterMax, bar);
            Put(g, value, progFont, ink, progX, y + 31, 68, GlassAlign.Right);
            Put(g, status, stateFont, statusInk, stateX, y + 31, stateW, GlassAlign.Right);
            g.Fill(new RectangleF(0, y + 44, 438, 1), Color.FromArgb(41, 255, 95, 88));
        }

        private void Spin(GlassUi ui, float cx, float cy)
        {
            GlassCanvas g = ui.G;
            GlassPath arc = new GlassPath().Move(cx, cy - 4).Arc(4, 4, 0, false, true, cx + 4, cy).Arc(4, 4, 0, false, true, cx, cy + 4).Arc(4, 4, 0, false, true, cx - 4, cy);
            g.Save();
            if (GlassUi.Full) g.RotateAt((float)(ui.Now % 700) / 700 * 360, cx, cy);
            g.Stroke(arc, cyan, 1.5f);
            g.Restore();
        }

        private void DrawOneTime(GlassUi ui)
        {
            GlassCanvas g = ui.G;
            ui.BeginRise(Change, 0, dir, GlassMoves.RiseX);
            float y = Band(ui, 0, "FOLLOW", "once each");
            ui.EndRise();
            ui.BeginRise(Change, 1, dir, GlassMoves.RiseX);
            for (int i = 0; i < PointsShop.Follows.Length; i++, y += 47)
            {
                PointsFollow row = PointsShop.Follows[i];
                string state = shop.FollowState(i);
                bool done = state == PointsShop.Done, checking = state == PointsShop.Checking, failed = state != null && !done && !checking;
                string words = done ? "DONE" : checking ? "CHECK" : failed ? "TRY AGAIN" : "CHECK";
                if (checking) words = "CHECKING";
                float w = ui.ButtonFit(words, GlassButton.KSmall), left = edge - 6 - w;
                float openW = ui.ButtonFit("OPEN", GlassButton.KSmall), openLeft = left - 6 - openW;
                string pay = "+" + row.Pay;
                float payW = Wide(g, pay, plusPay);
                Put(g, pay, plusPay, cyan, openLeft - 8 - payW, y + 23, payW + 4);
                string open = "points.follow.open." + i;
                RectangleF name = new RectangleF(8, y + 4, openLeft - 8 - payW - 14, 18);
                if (ui.Hit(open, name) && Window != null) Window.OpenPointsFollow(i);
                Put(g, row.Name.ToUpperInvariant(), followFont, done || ui.IsHot(open) ? (done ? dim : hotInk) : ink, 8, y + 14, name.Width, GlassAlign.Left, true);
                string note = done ? "DONE" : checking ? "CHECKING THE PHOTO…" : ask == i ? "Keep the window open, then press CHECK again." : failed ? state : "Click OPEN, then CHECK";
                Color noteInk = done || checking ? cyan : ask == i || failed ? gold : dim;
                float noteX = 8;
                if (checking)
                {
                    Spin(ui, 12.5f, y + 31);
                    noteX = 22;
                }
                Put(g, note, mono11, noteInk, noteX, y + 31, openLeft - 14 - noteX, GlassAlign.Left, true);
                if (ui.Button("points.follow.openbtn." + i, new RectangleF(openLeft, y + 11, openW, 24), "OPEN", GlassButton.KSmall) && Window != null) Window.OpenPointsFollow(i);
                g.PushOpacity(done || checking ? .4f : 1);
                RectangleF button = new RectangleF(left, y + 11, w, 24);
                if (done || checking ? ui.Button("points.follow.check." + i, button, words, GlassButton.KSmall) : ui.KTone("points.follow.check." + i, button, words, 1))
                {
                    if (done || checking) ui.Cue("denied");
                    else if (ask != i)
                    {
                        ask = i;
                        if (Window != null) Window.ExplainPointsFollow();
                    }
                    else
                    {
                        ask = -1;
                        if (Window != null) Window.CheckPointsFollow(i);
                    }
                }
                g.Pop();
                g.Fill(new RectangleF(0, y + 46, edge, 1), faint);
            }
            ui.EndRise();
            ui.BeginRise(Change, 2, dir, GlassMoves.RiseX);
            g.Text("CHECK: open the profile, then she asks to take one photo", wrapNote, dim, new RectangleF(0, y + 10, edge, 16.1f), GlassAlign.Left, 1, false);
            g.Text("of your front window and her AI looks for the follow.", wrapNote, dim, new RectangleF(0, y + 26.1f, edge, 16.1f), GlassAlign.Left, 1, false);
            ui.EndRise();
            y += 10 + 32.2f + 10;
            ui.BeginRise(Change, 3, dir, GlassMoves.RiseX);
            y = Band(ui, y, "MILESTONES", "for good");
            ui.EndRise();
            ui.BeginRise(Change, 4, dir, GlassMoves.RiseX);
            DateTimeOffset now = shop.Now;
            for (int k = 0; k < PointsShop.MileOrder.Length; k++, y += 47)
            {
                int i = PointsShop.MileOrder[k], progress = shop.MileProgress(i, now), goal = PointsShop.MileGoals[i];
                bool done = shop.MileDone(i);
                string pay = "+" + PointsShop.MilePay[i];
                float payW = Wide(g, pay, plusPay), payLeft = edge - 6 - payW;
                Put(g, PointsShop.Milestones[i].ToUpperInvariant(), followFont, done ? dim : ink, 8, y + 14, payLeft - 120);
                Put(g, done ? "DONE" : progress + " / " + goal, mono11, done ? cyan : dim, 8, y + 31, 120);
                Bar(g, payLeft - 10 - 90, y + 22.5f, 90, (float)progress / goal, done ? cyan : red);
                Put(g, pay, plusPay, cyan, payLeft, y + 23, payW + 4);
                g.Fill(new RectangleF(0, y + 46, edge, 1), faint);
            }
            ui.EndRise();
        }

        private void DrawRewards(GlassUi ui)
        {
            GlassCanvas g = ui.G;
            ui.BeginRise(Change, 0, dir, GlassMoves.RiseX);
            float y = Band(ui, 0, "LOOKS", "on her ID card");
            ui.EndRise();
            ui.BeginRise(Change, 1, dir, GlassMoves.RiseX);
            for (int i = 0; i <= PointsShop.Frame; i++, y += 35)
            {
                bool equipped = shop.Equipped(i), owned = shop.Owned(i);
                RectangleF row = new RectangleF(0, y, edge, 34);
                if (equipped)
                {
                    g.Fill(row, Color.FromArgb(13, 94, 240, 246));
                    g.Inset(row, Color.FromArgb(89, 94, 240, 246), 1);
                }
                Put(g, i == PointsShop.Frame ? "FRAME" : "TITLE", kindFont, dim, 8, y + 17, 62);
                if (i == PointsShop.Frame)
                {
                    RectangleF swatch = new RectangleF(80, y + 8, 62, 18);
                    g.Fill(swatch, frameHatch, swatch);
                    g.Inset(swatch, gold, 2);
                }
                else
                {
                    string title = PointsShop.Rewards[i];
                    bool legend = i == 3;
                    float w = Wide(g, title, whenFont) + 12;
                    Tag(g, new RectangleF(80, y + 8, w, 18), title, whenFont, legend ? gold : ink, legend ? Color.FromArgb(179, 244, 214, 70) : Color.FromArgb(153, 255, 95, 88));
                }
                RewardButton(ui, i, edge - 6, y + 5, 24, false);
                if (!equipped)
                {
                    string reason = owned ? "owned" : "need " + Math.Max(0, PointsShop.Prices[i] - shop.Balance) + " more";
                    float rw = Wide(g, reason, mono115), bw = ButtonWidth(ui, i, false);
                    Put(g, reason, mono115, dim, edge - 6 - bw - 10 - rw, y + 17, rw + 4);
                }
            }
            ui.EndRise();
            y += 10;
            ui.BeginRise(Change, 2, dir, GlassMoves.RiseX);
            y = Band(ui, y, "DOUBLE OR NOTHING SKINS");
            ui.EndRise();
            ui.BeginRise(Change, 3, dir, GlassMoves.RiseX);
            Looks(ui, y, PointsShop.Gunmetal, PointsShop.Holo, true);
            ui.EndRise();
            y += 108;
            ui.BeginRise(Change, 4, dir, GlassMoves.RiseX);
            y = Band(ui, y, "SIGIL COLOUR");
            ui.EndRise();
            ui.BeginRise(Change, 5, dir, GlassMoves.RiseX);
            Looks(ui, y, PointsShop.Cyan, PointsShop.GoldSigil, false);
            ui.EndRise();
            y += 108;
            ui.BeginRise(Change, 6, dir, GlassMoves.RiseX);
            RectangleF lockRow = new RectangleF(0, y, edge, 32);
            g.Inset(lockRow, Color.FromArgb(51, 255, 95, 88), 1);
            Lock(g, 8, lockRow.Y + 9.5f, 13, dim);
            Put(g, "MAINFRAME THEMES", lockFont, dim, 29, lockRow.Y + 16, 200);
            float aw = Wide(g, "AFTER 1.0", afterFont) + 10;
            Tag(g, new RectangleF(edge - 8 - aw, lockRow.Y + 8, aw, 16), "AFTER 1.0", afterFont, gold, Color.FromArgb(153, 244, 214, 70));
            ui.EndRise();
        }

        private void Looks(GlassUi ui, float y, int first, int last, bool skins)
        {
            GlassCanvas g = ui.G;
            int n = last - first + 1, gap = 8;
            float width = (edge - (n - 1) * gap) / (float)n;
            for (int id = first; id <= last; id++)
            {
                float x = (id - first) * (width + gap);
                bool equipped = shop.Equipped(id);
                RectangleF tile = new RectangleF(x, y, width, 98);
                g.Fill(tile, equipped ? Color.FromArgb(13, 94, 240, 246) : Color.FromArgb(31, 90, 18, 28));
                g.Inset(tile, equipped ? Color.FromArgb(153, 94, 240, 246) : Color.FromArgb(61, 255, 95, 88), 1);
                GlassCoin.Preview(g, x + width / 2, y + 27, 36, skins ? id : shop.Skin, skins ? shop.Sigil : id);
                Put(g, PointsShop.Rewards[id], tileFont, ink, x + 3, y + 56.5f, width - 6, GlassAlign.Center);
                float bw = ButtonWidth(ui, id, true);
                RewardButton(ui, id, x + width / 2 + bw / 2, y + 68, 22, true);
            }
        }

        private string RewardWords(int id, bool tile)
        {
            bool owned = shop.Owned(id), equipped = shop.Equipped(id);
            string price = PointsShop.Prices[id].ToString();
            if (equipped) return tile ? "ON" : "EQUIPPED";
            if (owned) return tile ? "USE" : "EQUIP";
            return confirm == id ? (tile ? "BUY " + price + "?" : "BUY FOR " + price + "?") : price + " PTS";
        }

        private float ButtonWidth(GlassUi ui, int id, bool tile)
        {
            string words = RewardWords(id, tile);
            if (shop.Owned(id)) return ui.ButtonFit(words, GlassButton.KSmall);
            return (float)Math.Ceiling(ui.G.Measure(words, ctaFont, 1000, 1).Width) + 22;
        }

        private void RewardButton(GlassUi ui, int id, float right, float top, float height, bool tile)
        {
            bool owned = shop.Owned(id), equipped = shop.Equipped(id);
            string words = RewardWords(id, tile), reason = owned ? null : shop.BuyReason(id);
            float w = ButtonWidth(ui, id, tile);
            RectangleF box = new RectangleF(right - w, top, w, height);
            string key = "points.reward." + id;
            bool click;
            if (equipped) click = ui.KTone(key, box, words, 2);
            else if (owned) click = ui.Button(key, box, words, GlassButton.KSmall);
            else
            {
                if (reason != null) ui.G.PushOpacity(.4f);
                click = ui.Button(key, box, words, GlassButton.CtaSmall);
                if (reason != null) ui.G.Pop();
            }
            if (!click) return;
            if (reason != null) { ui.Cue("denied"); confirm = -1; }
            else if (owned || confirm == id)
            {
                bool saved = owned ? shop.Equip(id) : shop.Buy(id) == null;
                ui.Cue(saved ? "saved" : "denied");
                confirm = -1;
            }
            else confirm = id;
            if (Window != null) Window.Changed();
        }
    }

    internal sealed class GlassPointsScene : IGlassScene, IDisposable
    {
        private readonly MainframeGlass window = new MainframeGlass(null, null, "1.0.0V");
        private readonly GlassHomeFake host = new GlassHomeFake();
        private readonly GlassPoints page;
        private readonly bool toss, menu;
        private bool ready;

        internal GlassPointsScene(int tab, bool toss = false, bool menu = false)
        {
            this.toss = toss;
            this.menu = menu;
            host.Shop = PointsShop.Sample(tab == GlassPoints.Rewards);
            host.Canned = new UseView { Cpu = 22, RamUsed = 8L << 30, RamTotal = 16L << 30, Gpu = 9 };
            host.Canned.CapriTotal.Cpu = 1.6;
            host.Canned.CapriTotal.Ram = 500L << 20;
            host.Canned.CapriTotal.Gpu = 2;
            GlassHome home = (GlassHome)window.Tabs[MainframeGlass.Home];
            if (tab < 0) host.Face = new GlassCapri(new HoloArt(typeof(GlassPointsScene).Assembly, false));
            home.Use(host, window.Anim, false);
            home.Take(host.Canned);
            if (tab >= 0)
            {
                page = new GlassPoints(host.Shop, tab);
                window.Show(page);
            }
            window.Rest(0);
        }

        public SizeF Size { get { return menu ? GlassUi.Page : new SizeF(MainframeGlass.WindowWidth, MainframeGlass.WindowHeight); } }
        public bool Moving(double now) { return false; }

        public void Draw(GlassCanvas g, double now)
        {
            IGlassScene scene = window;
            if (!ready)
            {
                ready = true;
                GlassBlankCanvas blank = new GlassBlankCanvas();
                scene.Draw(blank, 0);
                if (menu)
                {
                    window.Ui.Mouse = new PointF(436, 457);
                    window.Ui.Down = window.Ui.Pressed = true;
                    scene.Draw(blank, 2000);
                    window.Ui.Down = false;
                    window.Ui.Released = true;
                    scene.Draw(blank, 2016);
                }
            }
            if (toss) page.ShotToss = Math.Max(0, now);
            if (menu) { g.Save(); g.Translate(-68, -270); }
            try { scene.Draw(g, 4000 + Math.Max(0, now)); }
            finally { if (menu) g.Restore(); }
        }

        public void Dispose()
        {
            window.Dispose();
            if (host.Face != null) host.Face.Dispose();
        }
    }
}
