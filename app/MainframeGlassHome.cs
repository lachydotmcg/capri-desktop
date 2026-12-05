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
            get { return "Does the screenshot clearly show " + Target + " (" + Url + ") and a " + State + " state for that same account or server? Answer yes only if both are visible and the state belongs to the signed-in viewer. An invite or a button to follow or join is not enough. Otherwise answer no."; }
        }
    }

    internal sealed class PointsShop
    {
        internal static readonly bool FundedMax = false;
        internal const int Company = 0, Chat = 1, Pats = 2, Finish = 3, Win = 4, Computer = 5;
        internal const int Frame = 4, Gunmetal = 5, Chrome = 6, GoldCoin = 7, Holo = 8, Cyan = 9, Salmon = 10, GoldSigil = 11;
        internal const int BoardWins = 0, Streak = 1, HeadPats = 2, DailyMax = 138, DailyFlips = 10;
        internal const string SaveNote = "Couldn't save your points. Nothing changed.";
        internal const string PassLock = "Max passes open soon", PassServer = "The pass server isn't live yet";
        internal const string Checking = "CHECKING", Done = "DONE", NoFollow = "Couldn't see a follow. Try again", Blind = "Her brain can't see your screen yet";
        private const int Away = 5 * 60 * 1000, Gap = 5000, SaveEvery = 60000;

        internal static readonly string[] Missions = { "Keep her company", "Chat", "Head pats", "Finish a board game", "Win a board game", "Her Computer" };
        internal static readonly string[] Sources = { "COMPANY", "CHAT", "HEAD PATS", "BOARD GAME", "BOARD WIN", "HER COMPUTER" };
        internal static readonly int[] Pay = { 5, 5, 3, 4, 3, 6 };
        internal static readonly int[] Goals = { 3600000, 10, 5, 1, 1, 1 };
        internal static readonly int[] Limits = { 8, 6, 3, 5, 5, 4 };
        internal static readonly string[] Rewards = { "CHOOM", "NETRUNNER", "EDGERUNNER", "LEGEND", "Gold ID card frame", "GUNMETAL", "CHROME", "GOLD", "HOLO", "CYAN", "SALMON", "GOLD" };
        internal static readonly int[] Prices = { 150, 300, 500, 900, 1200, 0, 300, 600, 900, 0, 300, 500 };
        internal static readonly string[] Passes = { "1 HOUR", "1 DAY" };
        internal static readonly int[] PassPrices = { 80, 290 }, PassReplies = { 150, 600 };
        internal static readonly PointsFollow[] Follows =
        {
            new PointsFollow("Join the Capri Discord", Companion.DiscordPage, "the Capri Discord server", "Joined", 75, ServiceLogo.Discord),
            new PointsFollow("Follow lachysdev on TikTok", "https://www.tiktok.com/@lachysdev", "the TikTok profile @lachysdev", "Following", 25, ServiceLogo.TikTok),
            new PointsFollow("Follow lachysdev on X", "https://x.com/lachysdev", "the X profile @lachysdev", "Following", 25, ServiceLogo.X),
            new PointsFollow("Follow Yoplaxs on Roblox", "https://www.roblox.com/users/239340982/profile", "the Roblox profile of Yoplaxs", "Following", 25, ServiceLogo.Roblox),
            new PointsFollow("Follow the animator on TikTok", "https://www.tiktok.com/@_0.qewiw.0_", "the TikTok profile @_0.qewiw.0_", "Following", 25, ServiceLogo.TikTok),
            new PointsFollow("Star Capri on GitHub", "https://github.com/lachydotmcg/capri-desktop", "the GitHub repository lachydotmcg/capri-desktop", "Starred", 25, ServiceLogo.GitHub),
            new PointsFollow("Follow lachydotmcg on GitHub", "https://github.com/lachydotmcg", "the GitHub profile lachydotmcg", "Following", 25, ServiceLogo.GitHub)
        };
        internal static readonly string[] Milestones = { "10 board wins", "7 days in a row", "100 head pats" };
        internal static readonly int[] MileGoals = { 10, 7, 100 }, MilePay = { 50, 70, 30 };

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
        internal string Title { get { int id = prefs.PointsTitle - 1; return id >= 0 && id < Frame && Equipped(id) ? Rewards[id] : null; } }
        internal bool GoldFrame { get { return Equipped(Frame); } }
        internal int Skin { get { return BoughtLook(prefs.PointsSkin, Gunmetal, Holo); } }
        internal int Sigil { get { return BoughtLook(prefs.PointsSigil, Cyan, GoldSigil); } }
        internal bool Double { get { return prefs.PointsDouble; } }
        internal string Note { get; private set; }
        internal DateTimeOffset Now { get { return time(); } }
        internal DateTimeOffset MaxEnds { get; set; }
        internal bool MaxActive { get { return FundedMax && MaxEnds > Now; } }
        internal bool MaxReady { get { return FundedMax && !MaxActive && Balance >= PassPrices[0]; } }
        internal bool CanBuyPass(int id) { return MaxReady && id >= 0 && id < PassPrices.Length && Balance >= PassPrices[id]; }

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
            Credit(pays, Sources[mission], amount, flip);
            prefs.PointsEarned = Math.Min(DailyMax, total + amount);
            if (amount > 0) CountStreak(pays);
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
            return Commit(before, pays);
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
                case "help": capri.OpenHelp(); break;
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

        internal void Take(UseView view)
        {
            string[] text = new string[3];
            float[] her = new float[3], rest = new float[3];
            Numbers(view, text, her, rest);
            bool changed = !sampled;
            for (int i = 0; i < 3 && !changed; i++)
                changed = text[i] != useNum[i] || BarPixels(her[i]) != BarPixels(useHer[i]) || BarPixels(rest[i]) != BarPixels(useRest[i]);
            sampled = true;
            if (!changed) return;
            useNum = text;
            useHer = her;
            useRest = rest;
            Start(UseKey, GlassClock.Now);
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
                float width = g.Measure(title, GlassUi.Font(GlassText.Adv), 180, 1).Width + 12;
                RectangleF badge = new RectangleF(183, 12, width, 16);
                g.Inset(badge, rule, 1);
                ui.Label(title, GlassText.Adv, valInk, new RectangleF(badge.X, 15.5f, badge.Width, 9), GlassAlign.Center);
            }
            string balance = Window != null ? Window.PointsText(shop, now) : shop == null ? "0" : shop.BalanceText;
            PointsMoment moment = Window == null ? null : Window.PointsLand;
            RectangleF points = new RectangleF(291, 10, 137, 24);
            if (GlassPoints.Pill(ui, PointsKey, points, balance, true, shop != null && shop.MaxReady, moment) && Window != null) Window.ShowPoints();
            bool active = shop != null && shop.MaxActive, ready = shop != null && shop.MaxReady;
            GlassPoints.Charge(g, shop, new RectangleF(124, 39, active || ready ? 200 : 304, 2), Window == null ? 0 : Window.MaxPulse(now));
            if (active || ready)
                ui.Label(active ? "MAX ACTIVE" : "MAX READY", GlassText.Adv, GlassUi.Cyan, new RectangleF(329, 35, 99, 9), GlassAlign.Right);
            Cell(g, "BRAIN", h.Brain, 124, 44);
            Cell(g, "VOICE", h.Voice, 282, 44);
            Cell(g, "HEARING", h.Hearing, 124, 75);
            Cell(g, "SECURITY", h.Security, 282, 75);
            g.Text("Motion:", dimFont, dimInk, new RectangleF(124, 105.1f, 58, 15.5f), GlassAlign.Left, 1, true);
            if (ui.Button("home.motion", new RectangleF(184, 100.9f, 86, 24), MotionName, GlassButton.KSmall))
            {
                if (face != null) face.Click(now);
                h.Act("motion");
            }
            g.Text("Set once:", dimFont, dimInk, new RectangleF(282, 105.1f, 72, 15.5f), GlassAlign.Left, 1, true);
            RectangleF setup = new RectangleF(358.7f, 100.9f, 69.3f, 24);
            if (ui.Button("home.setup", setup, "SETUP", GlassButton.KSmall))
            {
                if (face != null) face.Click(now);
                ui.PageSound();
                h.Act("setup");
            }
            g.Save();
            g.Translate(413, 108.4f);
            g.Fill(arrow, valInk);
            g.Restore();
            if (shop != null && shop.Note != null) ui.Label(shop.Note.ToUpperInvariant(), GlassText.Adv, GlassUi.Red, new RectangleF(0, 163, 438, 9), GlassAlign.Right);
            ui.EndRise();
        }

        private static void Cell(GlassCanvas g, string label, string value, float x, float y)
        {
            g.Text(label, lblFont, lblRed, new RectangleF(x, y, 146, 11.4f), GlassAlign.Left, 1, false);
            g.Text(value, valFont, valInk, new RectangleF(x, y + 11.4f, 146, 17.55f), GlassAlign.Left, 1, true);
            g.Fill(new RectangleF(x, y + 29, 146, 1), rule);
        }

        private void DrawUsing(GlassUi ui, GlassCanvas g, GlassHomeHost h, double now)
        {
            ui.BeginRise(In, 1, dir, GlassMoves.RiseX);
            RectangleF row = new RectangleF(10, 131.9f, 418, 20.5f);
            g.Fill(new RectangleF(10, 131.9f, 418, 1), rule);
            bool open = ui.Hit("home.using", row);
            bool hover = ui.IsHot("home.using");
            g.Text("USING", lblFont, lblRed, new RectangleF(10, 140.4f, 45, 11.4f), GlassAlign.Left, 1, false);
            string[] names = { "CPU", "RAM", "GPU" };
            float x = 63;
            Color num = hover ? Color.FromArgb(255, 179, 172) : valInk;
            for (int i = 0; i < 3; i++)
            {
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
                g.PushClip(new RectangleF(meter.X, meter.Y, meter.Width * wipe, meter.Height));
                ui.Mini(meter, useHer[i], useRest[i], meterRed);
                g.Pop();
                float nw = g.Measure(useNum[i], numFont, 200, 1).Width;
                RectangleF numBox = new RectangleF(mx + 42, 139.9f, nw + 4, 12.5f);
                g.PushClip(new RectangleF(numBox.X, numBox.Y - 1, numBox.Width, numBox.Height + 2));
                if (roll < 1)
                {
                    GlassPose pose = GlassMoves.Roll(roll, 12.5f);
                    Place(g, pose, numBox);
                    g.Text(useNum[i], numFont, num, numBox, GlassAlign.Left, 1, false);
                    Unplace(g);
                }
                else g.Text(useNum[i], numFont, num, numBox, GlassAlign.Left, 1, false);
                g.Pop();
                x = numBox.X + nw + 14;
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
            ui.BeginRise(In, 2, dir, GlassMoves.RiseX);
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
            ui.BeginRise(In, 3, dir, GlassMoves.RiseX);
            string[] icons = { "apps", "computer", "games", "code", "gifs" };
            string[] names = { "ALL", "DO", "PLAY", "MAKE", "HER" };
            for (int i = 0; i < 5; i++)
            {
                RectangleF box = new RectangleF(i * 77, 210.4f, 70, 46);
                if (ui.Chip("home.chip." + i, box, icons[i], names[i], CountOf(tools, i), chip == i)) SetChip(i, now);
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
                RectangleF box = new RectangleF(inset + (i % 4) * 112, top + (i / 4) * 102, 102, 92);
                float t = reduced ? Progress(Deal, 0, GlassMoves.ReducedInMs, now) : Progress(Deal, GlassMoves.TileDelay(Math.Min(i, 11), ui.Booting), GlassMoves.DealMs, now);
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
        internal const double Land = 1100, Bounce = 140, Reveal = 1300, Roll = 440, Fade = 180;
        internal readonly PointsPay Pay;
        internal readonly bool Reduced;
        private double start, held = -1;
        private int stage;

        internal PointsMoment(PointsPay pay, double now, bool reduced)
        {
            Pay = pay;
            start = now;
            Reduced = reduced;
        }

        internal double Age(double now) { return (held >= 0 ? held : now) - start; }
        internal double ResultAt { get { return Pay.Flip < 0 || Reduced ? 0 : Reveal; } }
        internal double ChipAt { get { return Pay.Flip < 0 ? 0 : Reduced ? Fade : Reveal + 230; } }
        internal double End { get { return ResultAt + (Reduced ? Fade : Roll); } }

        internal void Hold(double now, bool on)
        {
            if (on && held < 0) held = now;
            if (!on && held >= 0) { start += now - held; held = -1; }
        }

        internal void Sound(double now, Action<string> play)
        {
            if (play == null) return;
            double age = Age(now);
            if (Pay.Flip >= 0 && !Reduced)
            {
                if (stage == 0) { play("coin-flick"); stage = 1; }
                if (stage == 1 && age >= 80) { play("coin-spin"); stage = 2; }
                if (stage == 2 && age >= Land) { play("coin-land"); stage = 3; }
            }
            else if (stage < 3) stage = 3;
            if (stage == 3 && age >= ResultAt)
            {
                stage = 4;
                if (Pay.Flip >= 0) play(Pay.Flip == 2 ? "flip-win" : "flip-lose");
                if (Pay.Gain > 0) play("points-land");
            }
        }

        internal int Balance(double now)
        {
            double t = Math.Max(0, Math.Min(1, (Age(now) - ResultAt) / Roll));
            return Reduced ? Pay.After : Pay.Before + (int)Math.Round(Pay.Gain * (1 - (1 - t) * (1 - t)));
        }
    }

    internal struct CoinPose
    {
        internal float Height, Edge, Lift, Shadow, Alpha, Flash;
        internal bool Front;

        internal static CoinPose At(double ms, bool win, bool reduced)
        {
            if (reduced) return new CoinPose { Height = 1, Front = win, Alpha = (float)Math.Max(0, Math.Min(1, ms / PointsMoment.Fade)) };
            double p = Math.Max(0, Math.Min(1, ms / PointsMoment.Land));
            double bounce = (ms - PointsMoment.Land) / PointsMoment.Bounce;
            double hop = bounce > 0 && bounce < 1 ? Math.Sin(Math.PI * bounce) : 0;
            double tilt = (1 - Math.Pow(1 - p, 1.24)) * Math.PI * (win ? 4 : 5) + hop * .24;
            float height = (float)Math.Max(.001, Math.Abs(Math.Cos(tilt)));
            float lift = (float)(4 * p * (1 - p) + .12 * hop);
            return new CoinPose
            {
                Front = Math.Cos(tilt) >= 0,
                Height = height,
                Edge = Math.Min(1 - height, .115f * (float)Math.Abs(Math.Sin(tilt))),
                Lift = lift,
                Shadow = 1 - .62f * lift,
                Alpha = 1,
                Flash = ms < PointsMoment.Reveal ? 0 : (float)Math.Max(0, 1 - (ms - PointsMoment.Reveal) / 310)
            };
        }
    }

    internal static class GlassCoin
    {
        private static readonly RectangleF disk = new RectangleF(-50, -50, 100, 100), markBox = new RectangleF(-32, -33, 64, 64);
        private static readonly GlassPath rim = GlassPath.Ellipse(disk), plate = Ring(45), inset = Ring(35.5f), inner = Ring(33), ticks = Ticks(45.5f, 49, 96), marks = Ticks(38, 41, 60);
        private static readonly GlassPath sigil = Sigil(), skull = Skull();
        private static readonly GlassFont stamp = new GlassFont(GlassFace.Rajdhani, 700, 12, .04f, 12, false);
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
            Face(g, x, y, size, skin, colour, new CoinPose { Height = 1, Alpha = 1, Front = true }, 0);
        }

        internal static CoinPose Toss(GlassCanvas g, RectangleF box, double ms, bool win, bool reduced, int skin, int colour)
        {
            CoinPose pose = CoinPose.At(ms, win, reduced);
            float size = Math.Min(box.Width * .77f, box.Height * .51f);
            float x = box.X + box.Width / 2, ground = box.Bottom - 4, y = ground - size / 2 - pose.Lift * (box.Height - size - 5);
            if (!reduced)
            {
                RectangleF shadow = new RectangleF(x - .48f * size * pose.Shadow, ground - 3, .96f * size * pose.Shadow, 6);
                g.PushOpacity(.35f + .6f * pose.Shadow);
                g.Fill(GlassPath.Ellipse(shadow), shade, shadow);
                g.Pop();
            }
            Face(g, x, y, size, skin, colour, pose, reduced ? 0 : (float)Math.Min(1, ms / PointsMoment.Land));
            if (pose.Flash > 0) Flash(g, box, x, y, size, win, pose.Flash);
            return pose;
        }

        private static void Face(GlassCanvas g, float x, float y, float size, int skin, int colour, CoinPose pose, float travel)
        {
            if (pose.Alpha <= 0) return;
            int kind = skin - PointsShop.Gunmetal;
            float unit = size / 100, edge = pose.Edge * 100;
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
            if (pose.Front)
            {
                g.Save();
                g.Translate(-.8f, -.7f);
                g.Fill(sigil, Color.FromArgb(232, 3, 7, 10));
                g.Restore();
                GlassGradient tint = ink[colour - PointsShop.Cyan];
                g.Fill(sigil, tint, markBox);
                g.Text("\u00d72", stamp, tint.Stops[1].Color, new RectangleF(-17, 29, 34, 12), GlassAlign.Center, 1, false);
            }
            else
            {
                g.Save();
                g.Translate(-1.6f, 0);
                g.Fill(skull, Color.FromArgb(182, cyan));
                g.Translate(3.2f, 0);
                g.Fill(skull, Color.FromArgb(175, pink));
                g.Restore();
                g.Fill(skull, red, markBox);
                g.Fill(new RectangleF(-24, -10, 30, 1.5f), Color.FromArgb(150, cyan));
                g.Fill(new RectangleF(-6, 5.5f, 32, 1.4f), Color.FromArgb(143, pink));
                g.Text("\u00d70", stamp, Color.FromArgb(255, 217, 212), new RectangleF(-17, 18, 34, 12), GlassAlign.Center, 1, false);
            }
            RectangleF band = new RectangleF(-90 + 65 * travel, -108 + 30 * travel, 180, 114);
            g.Fill(plate, shine, band);
            g.Restore();
            if (fade) g.Pop();
        }

        private static void Flash(GlassCanvas g, RectangleF box, float x, float y, float size, bool win, float flash)
        {
            g.PushOpacity(flash);
            if (win)
            {
                RectangleF glow = new RectangleF(x - size, y - size, size * 2, size * 2);
                float fade = size * .70711f;
                g.Fill(GlassPath.Ellipse(glow), burst, new RectangleF(x - fade, y - fade, fade * 2, fade * 2));
            }
            g.PushClip(box);
            if (win)
            {
                for (int i = 0; i < 8; i++)
                {
                    double angle = i * Math.PI / 4;
                    float dx = (float)Math.Cos(angle) * size, dy = (float)Math.Sin(angle) * size;
                    g.Line(x + dx * .48f, y + dy * .48f, x + dx * (.66f + .21f * (1 - flash)), y + dy * (.66f + .21f * (1 - flash)), cyan, 1);
                }
            }
            else
            {
                g.Fill(new RectangleF(x - size * .65f, y - size * .26f, size * 1.20f, 2), cyan);
                g.Fill(new RectangleF(x - size * .39f, y, size * 1.03f, 3), pink);
                g.Fill(new RectangleF(x - size * .49f, y + size * .25f, size * .86f, 1.5f), salmon);
            }
            g.Pop();
            g.Pop();
        }
    }

    internal sealed class PointsAbove
    {
        internal const double Shown = 3000;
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
            if (Active == null && waiting.Count > 0) Active = new PointsMoment(waiting.Dequeue(), now, reduced);
            return Active;
        }

        internal void LinkedChip(Action<string> play)
        {
            if (Linked || Active == null) return;
            Linked = true;
            if (play != null) play("pop-above");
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
        private static readonly GlassFont chipFont = new GlassFont(GlassFace.Mono, 400, 12, 0, 16, false);
        private PointsMoment last;
        private float scale;
        private int skin, sigil;
        private bool chip, steady;
        private readonly Action open;

        internal GlassPointsAbove(Action open) : base("Capri points")
        {
            this.open = open;
            ClickThrough = true;
            Look.UsePointer(this);
        }

        SizeF IGlassScene.Size { get { return chip ? new SizeF(Math.Max(98, 33 + last.Pay.Chip.Length * 7.3f), 29) : new SizeF(122, 94); } }
        bool IGlassScene.Moving(double now) { return false; }

        internal void Place(PointsMoment moment, double now, Point head, Rectangle area, float k, PointsShop shop)
        {
            double age = moment.Age(now);
            bool link = age >= moment.ChipAt;
            bool settled = link && age >= moment.ChipAt + 135 && age < moment.ChipAt + PointsAbove.Shown - 350;
            bool paint = !Visible || !steady || !settled || last != moment || chip != link || scale != k || skin != shop.Skin || sigil != shop.Sigil;
            last = moment;
            chip = link;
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
            if (!chip)
            {
                GlassCoin.Toss(g, box, age, last.Pay.Flip == 2, last.Reduced, skin, sigil);
                return;
            }
            double shown = age - last.ChipAt;
            float alpha = (float)Math.Max(0, Math.Min(1, Math.Min(shown / 135, (PointsAbove.Shown - shown) / 350)));
            g.PushOpacity(alpha);
            box.Inflate(-.6f, -.6f);
            GlassPath shape = GlassPath.Poly(box.Left + 8, box.Top, box.Right, box.Top, box.Right, box.Bottom, box.Left, box.Bottom, box.Left, box.Top + 8);
            Color ink = last.Pay.Flip == 0 ? GlassUi.Ink : GlassUi.Cyan;
            g.Fill(shape, Color.FromArgb(249, 13, 24, 32));
            g.Stroke(shape, Color.FromArgb(187, ink), 1);
            GlassPoints.Diamond(g, 15, 15, 3, ink);
            g.Text(last.Pay.Chip, chipFont, ink, new RectangleF(24, 6.5f, size.Width - 29, 16), GlassAlign.Left, 1, false);
            g.Pop();
        }
    }

    internal sealed class GlassPoints : GlassPage
    {
        internal const int Max = 0, Daily = 1, OneTime = 2, Rewards = 3;
        internal const string BackKey = "points.back", TitleKey = "frame.points", DoubleKey = "points.double";
        internal static readonly RectangleF BackBox = new RectangleF(0, 8, 66, 24), TitleBox = new RectangleF(284, 20, 103, 26);
        internal static readonly string[] Tabs = { "MAX", "DAILY", "ONE-TIME", "REWARDS" };
        internal static readonly string[] TabKeys = { "points.max", "points.daily", "points.onetime", "points.rewards" };
        private const string In = "points.in", Change = "points.change";
        private static readonly RectangleF View = new RectangleF(0, 104, 438, 544);
        private static readonly GlassFont heading = new GlassFont(GlassFace.Title, 700, 20, .05f, 25, true);
        private static readonly GlassFont count = new GlassFont(GlassFace.Rajdhani, 700, 27, .05f, 30, false);
        private static readonly GlassFont small = new GlassFont(GlassFace.Mono, 400, 10.5f, 0, 14, false);
        private static readonly GlassFont pillFont = new GlassFont(GlassFace.Mono, 400, 11, 0, 14, false);
        private static readonly GlassFont smallPill = new GlassFont(GlassFace.Mono, 400, 9.5f, 0, 14, false);
        private static readonly GlassFont compactCount = new GlassFont(GlassFace.Rajdhani, 700, 18, .01f, 24, false);
        private static readonly GlassFont hero = new GlassFont(GlassFace.Rajdhani, 700, 28, .06f, 31, true);
        private static readonly string[] labels = { "SMARTER REPLIES", "READS YOUR SCREEN", "LONGER JOBS" };
        private static readonly string[] dailyPay = { "+5 / HOUR", "+5 / 10 REPLIES", "+3 / 5 PATS", "+4 EACH", "+3 EACH", "+6 A JOB" };
        private static readonly Color cyan = GlassUi.Cyan, ink = GlassUi.Ink, red = GlassUi.Red, dim = Color.FromArgb(201, 116, 111);
        private static readonly Color rule = Color.FromArgb(115, GlassUi.Red), track = Color.FromArgb(41, 255, 238, 237);
        private readonly PointsShop shop;
        private int confirm = -1, dir = 1;
        internal int Tab { get; private set; }
        internal double ShotToss = -1;
        private string Scroll { get { return TabKeys[Tab] + ".scroll"; } }

        internal GlassPoints(PointsShop shop, int tab = Max) { this.shop = shop; Tab = tab; }

        public override string Title { get { return "POINTS"; } }

        public override void Entered(int side, double now)
        {
            dir = side;
            if (Window == null) return;
            Window.Anim.Play(In, now);
            Window.Ui.Focus = BackKey;
        }

        public override void Left() { confirm = -1; }
        public override float AmbientFps(double now) { return Tab == Daily || shop.MaxActive ? 1 : 0; }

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

        internal static void Diamond(GlassCanvas g, float x, float y, float r, Color colour)
        {
            GlassPath diamond = GlassPath.Poly(x, y - r, x + r, y, x, y + r, x - r, y);
            g.Stroke(diamond, colour, 1);
            g.Fill(new RectangleF(x - .75f, y - .75f, 1.5f, 1.5f), colour);
        }

        internal static bool Pill(GlassUi ui, string id, RectangleF box, string number, bool home, bool ready, PointsMoment moment)
        {
            bool open = ui.Hit(id, box);
            GlassCanvas g = ui.G;
            g.Fill(GlassPath.CutBottomRight(box, 6), Color.FromArgb(ui.IsDown(id) ? 65 : ui.IsHot(id) ? 44 : 21, cyan));
            g.Fill(GlassPath.RimBottomRight(box, 6, 1), Color.FromArgb(ui.IsHot(id) ? 255 : 173, cyan));
            string line = home ? number + " PTS" : number;
            float pad = ready ? 29 : 16;
            GlassFont font = pillFont;
            float wide = g.Measure(line, font, 200, 1).Width;
            if (wide + pad > box.Width - 2)
            {
                font = smallPill;
                wide = g.Measure(line, font, 200, 1).Width;
            }
            float x = box.X + (box.Width - wide - pad) / 2;
            Diamond(g, x + 4, box.Y + box.Height / 2, 4, cyan);
            DrawCount(g, line, font, cyan, new RectangleF(x + 15, box.Y + (box.Height - 14) / 2, box.Right - x - 15, 14), moment, ui.Now);
            if (ready)
            {
                float right = box.Right - 9, y = box.Y + box.Height / 2;
                g.Blur(GlassPath.Ellipse(new RectangleF(right - 3, y - 3, 6, 6)), cyan, 3);
                g.Fill(GlassPath.Poly(right, y - 3, right + 3, y, right, y + 3, right - 3, y), cyan);
            }
            ui.FocusRing(id, box);
            Land(g, box, home, moment, ui.Now);
            return open;
        }

        private static void DrawCount(GlassCanvas g, string words, GlassFont font, Color colour, RectangleF box, PointsMoment moment, double now)
        {
            double age = moment == null ? -1 : moment.Age(now) - moment.ResultAt;
            if (age >= 0 && age < PointsMoment.Roll && !moment.Reduced && moment.Pay.Gain > 0)
            {
                GlassPose pose = GlassMoves.Roll((float)(age / PointsMoment.Roll), box.Height * .44f);
                g.PushClip(box);
                g.PushOpacity(pose.Opacity);
                box.Y += pose.Y;
                g.Text(words, font, colour, box, GlassAlign.Left, 1, false);
                g.Pop();
                g.Pop();
                return;
            }
            g.Text(words, font, colour, box, GlassAlign.Left, 1, false);
        }

        private static void Land(GlassCanvas g, RectangleF box, bool home, PointsMoment moment, double now)
        {
            if (moment == null) return;
            double age = moment.Age(now) - moment.ResultAt;
            if (age < 0 || age >= PointsMoment.Roll) return;
            float t = (float)(age / PointsMoment.Roll);
            float alpha = moment.Reduced ? Math.Min(1, (float)age / 70) * Math.Max(0, 1 - (float)age / (float)PointsMoment.Fade) : (1 - t) * Math.Min(1, (float)age / 60);
            string label = moment.Pay.Gain > 0 ? "+" + moment.Pay.Gain : moment.Pay.Result;
            float y = home ? 19 : 10;
            float x = home ? box.X - 33 : box.X, width = home ? 30 : box.Width;
            if (alpha <= 0) return;
            g.PushOpacity(alpha);
            g.Text(label, pillFont, moment.Pay.Flip == 0 ? red : cyan, new RectangleF(x, y - (moment.Reduced ? 0 : 12 * t), width, 14), GlassAlign.Center, 1, false);
            g.Pop();
        }

        internal static void Charge(GlassCanvas g, PointsShop shop, RectangleF bar, float pulse)
        {
            g.Fill(bar, track);
            if (shop == null) return;
            DateTimeOffset now = shop.Now;
            float progress = Math.Min(1, (float)shop.Balance / PointsShop.PassPrices[0]);
            Color colour = shop.MaxReady || shop.MaxActive ? cyan : red;
            g.Fill(new RectangleF(bar.X, bar.Y, bar.Width * progress, bar.Height), colour);
            if (pulse > 0)
                g.Fill(new RectangleF(bar.X, bar.Y, bar.Width * progress, bar.Height), Color.FromArgb((int)(pulse * 145), Color.White));
        }

        private void Header(GlassUi ui, double now)
        {
            ui.BeginRise(In, 0, dir, GlassMoves.RiseX);
            if (ui.BackButton(BackKey, BackBox, "HOME") && Window != null) Window.Back();
            ui.G.Text(Title, heading, ink, new RectangleF(77, 7, 125, 25), GlassAlign.Left, 1, false);
            string balance = Window == null ? shop.BalanceText : Window.PointsText(shop, now);
            PointsMoment moment = Window == null ? null : Window.PointsLand;
            GlassFont digits = count;
            float wide = ui.G.Measure(balance, digits, 200, 1).Width;
            if (wide > 124)
            {
                digits = compactCount;
                wide = ui.G.Measure(balance, digits, 200, 1).Width;
            }
            float left = 402 - wide;
            Diamond(ui.G, left - 12, 21, 4.5f, ink);
            DrawCount(ui.G, balance, digits, ink, new RectangleF(left, 20 - digits.Line / 2, wide + 1, digits.Line), moment, now);
            ui.Label("PTS", GlassText.Lbl, dim, new RectangleF(406, 15, 32, 11.4f), GlassAlign.Right);
            if (ShotToss >= 0 || moment != null && moment.Pay.Flip >= 0)
            {
                double age = ShotToss >= 0 ? ShotToss : moment.Age(now);
                GlassCoin.Toss(ui.G, new RectangleF(left - 60, -4, 40, 52), age,
                    ShotToss >= 0 || moment.Pay.Flip == 2, ShotToss < 0 && moment.Reduced, shop.Skin, shop.Sigil);
            }
            string state = shop.MaxActive ? "MAX ACTIVE" : shop.MaxReady ? "MAX READY" : null;
            Charge(ui.G, shop, new RectangleF(0, 44, state == null ? 438 : 326, 3), Window == null ? 0 : Window.MaxPulse(now));
            if (state != null) ui.Label(state, GlassText.Lbl, cyan, new RectangleF(332, 40, 106, 11.4f), GlassAlign.Right);
            ui.EndRise();
        }

        public override void Draw(GlassUi ui, double now)
        {
            Header(ui, now);
            ui.BeginRise(In, 1, dir, GlassMoves.RiseX);
            for (int i = 0; i < Tabs.Length; i++)
            {
                RectangleF box = TabBox(i);
                bool on = Tab == i;
                if (ui.TabHit(TabKeys[i], box)) Pick(ui, i);
                ui.G.Fill(box, Color.FromArgb(on ? 26 : ui.IsHot(TabKeys[i]) ? 33 : 12, on ? cyan : red));
                ui.G.Inset(box, Color.FromArgb(85, red), 1);
                ui.Label(Tabs[i], GlassText.Sec, on ? cyan : ink, new RectangleF(box.X, box.Y + 11, box.Width, 11), GlassAlign.Center);
                ui.FocusRing(TabKeys[i], box);
            }
            ui.ChipRing("points.tabs", TabBox(Tab));
            ui.EndRise();

            float height = Tab == Rewards ? 530 : Tab == OneTime ? 230 + 57 * PointsShop.Follows.Length : 544;
            ui.BeginScroll(Scroll, View, height);
            ui.BeginRise(Change, 0, dir, GlassMoves.RiseX);
            if (Tab == Max) DrawMax(ui);
            else if (Tab == Daily) DrawDaily(ui);
            else if (Tab == OneTime) DrawOneTime(ui);
            else DrawRewards(ui);
            ui.EndRise();
            ui.EndScroll();

            if (shop.Note != null) Text(ui, shop.Note, ink, 0, 650, 438);
            ui.G.Fill(new RectangleF(0, 674, 438, 1), rule);
            Text(ui, "Points stay on this PC. Max passes come from a shared daily pool.", dim, 0, 682, 438);
        }

        internal static RectangleF TabBox(int id) { return new RectangleF(id * 111, 61, 105, 32); }

        private void Pick(GlassUi ui, int next)
        {
            if (Tab == next) return;
            dir = next > Tab ? 1 : -1;
            Tab = next;
            confirm = -1;
            ui.Anim.Play(Change, ui.Now);
            if (Window != null) Window.Changed();
        }

        private static void Text(GlassUi ui, string words, Color colour, float x, float y, float w, GlassAlign align = GlassAlign.Left)
        {
            ui.G.Text(words, small, colour, new RectangleF(x, y, w, small.Line), align, 1, false);
        }

        private static void Section(GlassUi ui, int y, string name, string note = null, string total = null)
        {
            ui.Label(name, GlassText.Sec, red, new RectangleF(0, y + 7, 246, 11), GlassAlign.Left);
            if (note != null) Text(ui, note, dim, 228, y + 4, total == null ? 210 : 128, GlassAlign.Right);
            if (total != null) Text(ui, total, cyan, 364, y + 4, 74, GlassAlign.Right);
            ui.G.Fill(new RectangleF(0, y + 24, 438, 1), rule);
        }

        private static void Bar(GlassCanvas g, float x, float y, float width, float progress, Color colour)
        {
            g.Fill(new RectangleF(x, y, width, 3), track);
            if (progress > 0) g.Fill(new RectangleF(x, y, width * Math.Min(1, progress), 3), colour);
        }

        private void DrawMax(GlassUi ui)
        {
            GlassCanvas g = ui.G;
            ui.Card(new RectangleF(0, 0, 438, 126), shop.MaxActive ? (Color?)cyan : null);
            g.Fill(new RectangleF(14, 14, 48, 48), Color.FromArgb(30, cyan));
            GlassIcons.Rich(g, "brain", new RectangleF(21, 21, 34, 34), GlassHue.Cyan, 0);
            g.Text("MAX INTELLIGENCE", hero, ink, new RectangleF(76, 13, 346, 31), GlassAlign.Left, 1, false);
            ui.Label("HER CLAUDE BRAIN", GlassText.Lbl, red, new RectangleF(77, 48, 302, 11.4f), GlassAlign.Left);
            if (shop.MaxActive)
            {
                Text(ui, "ENDS IN", dim, 14, 84, 95);
                TimeSpan left = shop.MaxEnds - shop.Now;
                ui.Label(left.ToString(@"hh\:mm\:ss"), GlassText.Mono, cyan, new RectangleF(112, 82, 306, 17), GlassAlign.Left);
            }
            else
            {
                for (int i = 0; i < labels.Length; i++)
                {
                    int x = 14 + 138 * i;
                    g.Line(x, 89, x + 3, 92, cyan, 1.4f);
                    g.Line(x + 3, 92, x + 9, 85, cyan, 1.4f);
                    ui.Label(labels[i], GlassText.Adv, ink, new RectangleF(x + 15, 85, 121, 9), GlassAlign.Left);
                }
            }

            Section(ui, 136, "PASSES");
            for (int i = 0; i < PointsShop.Passes.Length; i++)
            {
                int y = 169 + i * 61;
                ui.Card(new RectangleF(0, y, 438, 53));
                ui.Label(PointsShop.Passes[i], GlassText.Cm, ink, new RectangleF(12, y + 8, 156, 16), GlassAlign.Left);
                Text(ui, "up to " + PointsShop.PassReplies[i] + " replies", dim, 12, y + 29, 178);
                RectangleF button = new RectangleF(325, y + 12, 100, 28);
                string key = "points.pass." + i;
                if (ui.Hit(key, button)) GlassSound.Play("denied");
                bool canBuy = shop.CanBuyPass(i);
                Color tone = canBuy ? cyan : dim;
                g.Fill(GlassPath.CutBottomRight(button, 7), Color.FromArgb(ui.IsHot(key) ? 43 : 20, tone));
                g.Fill(GlassPath.RimBottomRight(button, 7, 1), Color.FromArgb(141, tone));
                ui.Label(PointsShop.PassPrices[i] + " PTS", GlassText.Rj, tone, new RectangleF(button.X, button.Y + 6, button.Width, 16), GlassAlign.Center);
                ui.FocusRing(key, button);
            }

            ui.Card(new RectangleF(0, 292, 438, 54));
            g.Stroke(GlassPath.Poly(14, 312, 14, 304, 18, 301, 22, 304, 22, 312), dim, 1.2f);
            g.Fill(new RectangleF(12, 308, 12, 10), dim);
            Text(ui, PointsShop.PassLock, ink, 34, 300, 392);
            Text(ui, PointsShop.PassServer, dim, 34, 321, 392);

            ui.Card(new RectangleF(0, 358, 438, 47));
            DateTimeOffset now = shop.Now;
            ui.Label("EARN MORE", GlassText.Lbl, red, new RectangleF(11, 376, 95, 11.4f), GlassAlign.Left);
            Bar(g, 112, 381, 70, (float)shop.TodayTotal(now) / PointsShop.DailyMax, red);
            Text(ui, "+" + shop.TodayTotal(now) + " of " + PointsShop.DailyMax + " today", dim, 191, 374, 128);
            if (ui.Button("points.earn", new RectangleF(322, 369, 105, 25), "MISSIONS >", GlassButton.KSmall)) Pick(ui, Daily);
        }

        private void DrawDaily(GlassUi ui)
        {
            GlassCanvas g = ui.G;
            DateTimeOffset now = shop.Now;
            ui.Card(new RectangleF(0, 0, 438, 88));
            GlassCoin.Preview(g, 27, 44, 30, shop.Skin, shop.Sigil);
            ui.Label("DOUBLE OR NOTHING", GlassText.Cm, red, new RectangleF(52, 10, 300, 16), GlassAlign.Left);
            Text(ui, shop.FlipsLeft(now) + " flips left today", dim, 52, 32, 261);
            Text(ui, "Only this payout is at stake.", dim, 52, 49, 299);
            Text(ui, "Your balance is never bet.", dim, 52, 65, 299);
            RectangleF toggle = new RectangleF(379, 34, 46, 22);
            if (ui.Hit(DoubleKey, toggle)) shop.SetDouble(!shop.Double);
            Color on = shop.Double ? cyan : ink;
            g.Fill(toggle, Color.FromArgb(shop.Double ? 36 : 17, on));
            g.Inset(toggle, on, 1);
            g.Fill(new RectangleF(shop.Double ? 406 : 383, 38, 15, 14), on);
            ui.FocusRing(DoubleKey, toggle);

            Section(ui, 100, "DAILY", "resets at midnight", "+" + shop.TodayTotal(now) + " / " + PointsShop.DailyMax);
            for (int i = 0; i < PointsShop.Missions.Length; i++) Mission(ui, i, 128 + i * 48, now);
        }

        private void Mission(GlassUi ui, int id, int y, DateTimeOffset now)
        {
            int today = shop.Today(id, now), max = PointsShop.Limits[id], progress = shop.Progress(id), goal = PointsShop.Goals[id];
            bool capped = today >= max;
            int meter = goal == 1 ? today : capped ? goal : progress, meterMax = goal == 1 ? max : goal;
            string value = id == PointsShop.Company ? (meter / 60000) + "/60 MIN" : meter + "/" + meterMax;
            string status = shop.Status(id, now);
            Color statusInk = capped ? dim : cyan, bar = capped ? dim : red;
            if (capped) status = "DONE \u00b7 BACK AT MIDNIGHT";
            else if (id == PointsShop.Company) status = status == null ? "COUNTING" : status == "Paused while you're away" ? "PAUSED \u00b7 AWAY" : "PAUSED \u00b7 ASLEEP OR HIDDEN";
            else if (status == null) status = meter > 0 ? "ON ITS WAY" : "NOT STARTED";
            if (id == PointsShop.Pats && status.StartsWith("Cooldown", StringComparison.Ordinal)) statusInk = bar = GlassUi.Gold;
            ui.Label(PointsShop.Missions[id].ToUpperInvariant(), GlassText.Rj, ink, new RectangleF(1, y + 6, 237, 16), GlassAlign.Left);
            Text(ui, "TODAY " + today + "/" + max, dim, 238, y + 6, 79, GlassAlign.Right);
            Text(ui, dailyPay[id], cyan, 325, y + 6, 112, GlassAlign.Right);
            Bar(ui.G, 1, y + 32, 186, (float)meter / meterMax, bar);
            Text(ui, value, dim, 189, y + 26, 72, GlassAlign.Right);
            Text(ui, status.ToUpperInvariant(), statusInk, 267, y + 26, 170, GlassAlign.Right);
            ui.G.Fill(new RectangleF(0, y + 46, 438, 1), Color.FromArgb(42, red));
        }

        private void DrawOneTime(GlassUi ui)
        {
            Section(ui, 0, "FOLLOW", "once each");
            int y = 30;
            for (int i = 0; i < PointsShop.Follows.Length; i++, y += 56)
            {
                PointsFollow row = PointsShop.Follows[i];
                string state = shop.FollowState(i);
                ui.Card(new RectangleF(0, y, 438, 50), state == PointsShop.Done ? (Color?)cyan : null);
                GlassPath logo = row.Shape;
                if (logo != null)
                {
                    ui.G.Save();
                    ui.G.Translate(12, y + 11);
                    ui.G.ScaleAt(28 / 24f, 28 / 24f, 0, 0);
                    ui.G.Fill(logo, row.Ink);
                    ui.G.Restore();
                }
                ui.Label(row.Name.ToUpperInvariant(), GlassText.Rj, ink, new RectangleF(52, y + 5, 284, 16), GlassAlign.Left);
                Text(ui, "+" + row.Pay, cyan, 345, y + 5, 80, GlassAlign.Right);
                if (state != null) Text(ui, state, state == PointsShop.Done ? cyan : ink, 52, y + 28, 204);
                if (ui.Button("points.follow.open." + i, new RectangleF(264, y + 19, 72, 26), "OPEN", GlassButton.KSmall) && Window != null)
                    Window.OpenPointsFollow(i);
                if (state != PointsShop.Done && state != PointsShop.Checking &&
                    ui.Button("points.follow.check." + i, new RectangleF(344, y + 19, 81, 26), "CHECK", GlassButton.KSmall) && Window != null)
                    Window.CheckPointsFollow(i);
            }
            Text(ui, "Open the profile, then use CHECK to take one screen photo.", dim, 0, y + 3, 438);
            y += 24;
            Section(ui, y, "MILESTONES", "for good");
            DateTimeOffset now = shop.Now;
            for (int i = 0; i < PointsShop.Milestones.Length; i++)
            {
                int row = y + 30 + i * 49, progress = shop.MileProgress(i, now), goal = PointsShop.MileGoals[i];
                bool done = shop.MileDone(i);
                ui.Label(PointsShop.Milestones[i].ToUpperInvariant(), GlassText.Rj, ink, new RectangleF(1, row + 4, 239, 16), GlassAlign.Left);
                Text(ui, done ? PointsShop.Done : progress + "/" + goal, done ? cyan : dim, 244, row + 4, 80, GlassAlign.Right);
                Text(ui, "+" + PointsShop.MilePay[i], cyan, 348, row + 4, 89, GlassAlign.Right);
                Bar(ui.G, 1, row + 28, 323, (float)progress / goal, done ? cyan : red);
                ui.G.Fill(new RectangleF(0, row + 44, 438, 1), Color.FromArgb(42, red));
            }
        }

        private void DrawRewards(GlassUi ui)
        {
            Section(ui, 0, "LOOKS", "on her ID card");
            for (int i = 0; i <= PointsShop.Frame; i++)
            {
                int y = 30 + i * 42;
                bool equipped = shop.Equipped(i);
                ui.G.Fill(new RectangleF(0, y + 38, 438, 1), Color.FromArgb(58, red));
                Text(ui, i == PointsShop.Frame ? "FRAME" : "TITLE", dim, 3, y + 12, 58);
                ui.Label(PointsShop.Rewards[i], GlassText.Rj, i == 3 || i == PointsShop.Frame ? GlassUi.Gold : ink, new RectangleF(66, y + 3, 245, 16), GlassAlign.Left);
                string state = equipped ? "EQUIPPED" : shop.Owned(i) ? "OWNED" : shop.BuyReason(i);
                if (state != null) Text(ui, state, equipped ? cyan : dim, 66, y + 20, 250);
                RewardButton(ui, i, new RectangleF(312, y + 5, 125, 27), false);
            }
            Section(ui, 243, "COIN SKINS");
            Looks(ui, 275, PointsShop.Gunmetal, PointsShop.Holo, true);
            Section(ui, 379, "SIGIL COLOUR");
            Looks(ui, 411, PointsShop.Cyan, PointsShop.GoldSigil, false);
        }

        private void Looks(GlassUi ui, int y, int first, int last, bool skins)
        {
            int n = last - first + 1, gap = 8;
            float width = (438 - (n - 1) * gap) / (float)n;
            for (int id = first; id <= last; id++)
            {
                float x = (id - first) * (width + gap);
                bool equipped = shop.Equipped(id);
                ui.Card(new RectangleF(x, y, width, 93), equipped ? (Color?)cyan : null);
                GlassCoin.Preview(ui.G, x + width / 2, y + 25, 36, skins ? id : shop.Skin, skins ? shop.Sigil : id);
                ui.Label(PointsShop.Rewards[id], GlassText.Sec, equipped ? cyan : ink, new RectangleF(x + 3, y + 50, width - 6, 11), GlassAlign.Center);
                RewardButton(ui, id, new RectangleF(x + 7, y + 64, width - 14, 22), true);
            }
        }

        private void RewardButton(GlassUi ui, int id, RectangleF box, bool tile)
        {
            bool owned = shop.Owned(id), equipped = shop.Equipped(id);
            if (tile && equipped)
            {
                Text(ui, "EQUIPPED", cyan, box.X, box.Y + 4, box.Width, GlassAlign.Center);
                return;
            }
            string price = PointsShop.Prices[id].ToString("N0"), reason = owned ? null : shop.BuyReason(id);
            string action = equipped ? "UNEQUIP" : owned ? "EQUIP" : confirm == id ? (tile ? "BUY " + price + "?" : "Buy for " + price + "?") : price + " PTS";
            if (!ui.Button("points.reward." + id, box, action, GlassButton.ObSmall)) return;
            if (reason != null) { GlassSound.Play("denied"); confirm = -1; }
            else if (owned || confirm == id)
            {
                bool saved = owned ? shop.Equip(id) : shop.Buy(id) == null;
                GlassSound.Play(saved ? "saved" : "denied");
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
