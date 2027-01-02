using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Threading;
#if CROSS
using Preferences = CapriDesktop.Settings;
#endif

namespace CapriDesktop
{
    [DataContract]
    internal sealed class PassBrain
    {
#if CROSS
        [DataMember] public int? BrainTier;
        [DataMember] public bool NoAi, NativePlan;
        [DataMember] public string BrainProvider, CloudModel, FreeModel, PaidModel, Name;
        [DataMember] public ProviderModelPick[] ProviderModels;

        internal static PassBrain Keep(Preferences prefs, string name)
        {
            return new PassBrain
            {
                BrainTier = prefs.BrainTier, NoAi = prefs.NoAi, NativePlan = prefs.NativePlan,
                BrainProvider = prefs.BrainProvider, CloudModel = prefs.CloudModel, FreeModel = prefs.FreeModel,
                PaidModel = prefs.PaidModel, ProviderModels = prefs.ProviderModels, Name = name
            };
        }

        internal void Restore(Preferences prefs)
        {
            prefs.BrainTier = BrainTier;
            prefs.NoAi = NoAi;
            prefs.NativePlan = NativePlan;
            prefs.BrainProvider = BrainProvider;
            prefs.CloudModel = CloudModel;
            prefs.FreeModel = FreeModel;
            prefs.PaidModel = PaidModel;
            prefs.ProviderModels = ProviderModels;
        }
#else
        [DataMember] public int Tier;
        [DataMember] public bool PlanPicked, NoAi, ProviderOn;
        [DataMember] public string PaidKey, PaidModel, PaidPlan, PlanModel, TextKey, TextModel, BrainProviderKind, Name;

        internal static PassBrain Keep(Preferences prefs, string name)
        {
            return new PassBrain
            {
                Tier = prefs.Tier, PlanPicked = prefs.PlanPicked, NoAi = prefs.NoAi, ProviderOn = prefs.ProviderOn,
                PaidKey = prefs.PaidKey, PaidModel = prefs.PaidModel, PaidPlan = prefs.PaidPlan, PlanModel = prefs.PlanModel,
                TextKey = prefs.TextKey, TextModel = prefs.TextModel, BrainProviderKind = prefs.BrainProviderKind, Name = name
            };
        }

        internal void Restore(Preferences prefs)
        {
            prefs.Tier = Tier;
            prefs.PlanPicked = PlanPicked;
            prefs.NoAi = NoAi;
            prefs.ProviderOn = ProviderOn;
            prefs.PaidKey = PaidKey;
            prefs.PaidModel = PaidModel;
            prefs.PaidPlan = PaidPlan;
            prefs.PlanModel = PlanModel;
            prefs.TextKey = TextKey;
            prefs.TextModel = TextModel;
            prefs.BrainProviderKind = BrainProviderKind;
        }
#endif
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

    internal sealed partial class PointsFollow
    {
        internal readonly string Name, Url, Target, State;
        internal readonly int Pay;
        internal readonly ServiceLogo Logo;

        internal PointsFollow(string name, string url, string target, string state, int pay, ServiceLogo logo)
        {
            Name = name;
            Url = url;
            Target = target;
            State = state;
            Pay = pay;
            Logo = logo;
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
#if CROSS
        private const string DiscordPage = Pet.DiscordPage;
#else
        private const string DiscordPage = Companion.DiscordPage;
#endif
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
        internal const int EmberFirst = 2;
        internal static readonly string[] EmberPasses = { "1 HOUR", "1 DAY" };
        internal static readonly int[] EmberPrices = { 15, 45 }, EmberReplies = { 150, 500 };
        internal const int LunaFirst = 4;
        internal static readonly string[] LunaPasses = { "1 DAY", "7 DAYS" };
        internal static readonly int[] LunaPrices = { 80, 290 }, LunaChats = { 250, 150 }, LunaGlances = { 150, 100 };
        internal static readonly string[] LunaDetails = { "250 replies · 150 glances", "150/day · 100 glances/day" };
        internal static bool IsEmberPass(int id) { return id >= EmberFirst && id < EmberFirst + EmberPasses.Length; }
        internal static bool IsLunaPass(int id) { return id >= LunaFirst && id < LunaFirst + LunaPasses.Length; }
        internal static int PassCost(int id)
        {
            if (IsLunaPass(id)) return LunaPrices[id - LunaFirst];
            if (IsEmberPass(id)) return EmberPrices[id - EmberFirst];
            return id >= 0 && id < PassPrices.Length ? PassPrices[id] : 0;
        }
        internal static readonly PointsFollow[] Follows =
        {
            new PointsFollow("Join the Capri Discord", DiscordPage, "the Capri Discord server (Dopamine Distributors)", "Joined", 75, ServiceLogo.DiscordIcon),
            new PointsFollow("Follow on TikTok", "https://www.tiktok.com/@lachysdev", "the TikTok profile @lachysdev", "Following", 25, ServiceLogo.TikTok),
            new PointsFollow("Follow on X", "https://x.com/lachysdev", "the X profile @lachysdev", "Following", 25, ServiceLogo.X),
            new PointsFollow("Follow Yoplaxs on Roblox", "https://www.roblox.com/users/239340982/profile", "the Roblox profile of Yoplaxs", "Following", 25, ServiceLogo.RobloxIcon),
            new PointsFollow("Follow the animator @_0.qewiw.0_", "https://www.tiktok.com/@_0.qewiw.0_", "the TikTok profile @_0.qewiw.0_", "Following", 25, ServiceLogo.TikTok),
            new PointsFollow("Star Capri on GitHub", "https://github.com/lachydotmcg/capri-desktop", "the GitHub repository lachydotmcg/capri-desktop", "Starred", 25, ServiceLogo.GitHub),
            new PointsFollow("Follow lachydotmcg on GitHub", "https://github.com/lachydotmcg", "the GitHub profile lachydotmcg", "Following", 25, ServiceLogo.GitHub),
            new PointsFollow("Follow lachysdev on Ko-fi", "https://ko-fi.com/lachysdev", "the Ko-fi page ko-fi.com/lachysdev", "Following", 50, null),
            new PointsFollow("Join The Guild Discord", "https://discord.gg/2g9CvuapnX", "The Guild Discord server (The Guild)", "Joined", 100, ServiceLogo.DiscordIcon)
        };
        internal static readonly int[] FollowOrder = { 8, 0, 7, 1, 2, 3, 4, 5, 6 };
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
        private string passSeal, passKey;
#if CROSS
        internal const string PassFile = "points-pass-key";
        private string PassPath { get { return string.IsNullOrEmpty(SyncDir) ? null : System.IO.Path.Combine(SyncDir, PassFile); } }
#endif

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
        internal bool Enabled { get { return !prefs.PointsOff; } }
        private int Pick(int id) { return Enabled ? id : -1; }
        internal int TitleId { get { return Pick(prefs.PointsTitle - 1); } }
        internal string Title { get { int id = TitleId; return id >= 0 && id < Frame && Equipped(id) ? Rewards[id] : null; } }
        internal bool GoldFrame { get { return Equipped(Frame); } }
        internal int Skin { get { return Pick(BoughtLook(prefs.PointsSkin, Gunmetal, Holo)); } }
        internal int Sigil { get { return Pick(BoughtLook(prefs.PointsSigil, Cyan, GoldSigil)); } }
        internal bool Double { get { return prefs.PointsDouble; } }
        internal string Note { get; private set; }
        internal int LastFlip = -1, LastGain;
        internal DateTimeOffset Now { get { return time(); } }
        internal DateTimeOffset MaxEnds { get { return prefs.MaxUntil > 0 && prefs.MaxUntil <= 253402300799999L ? DateTimeOffset.FromUnixTimeMilliseconds(prefs.MaxUntil) : DateTimeOffset.MinValue; } }
        internal bool Redeeming { get; private set; }
        internal string MaxNote { get; private set; }
        internal bool HasPass { get { return prefs.MaxBrain != null; } }
        private string PassKey
        {
            get
            {
#if CROSS
                if (passSeal != prefs.MaxCode) { passSeal = prefs.MaxCode; passKey = passSeal == PassFile && PassPath != null ? SecretFile.Read(PassPath) : null; }
#else
                if (passSeal != prefs.MaxCode) { passSeal = prefs.MaxCode; passKey = Voice.Unprotect(passSeal); }
#endif
                return passKey;
            }
        }
        internal bool MaxActive { get { return Enabled && FundedMax && HasPass && MaxEnds > Now && Cloud.IsCode(PassKey); } }
        internal bool Ember { get { return prefs.MaxKind == "Ember"; } }
        internal string PassName { get { return Ember ? "Ember" : "Max"; } }
        internal string PassModel { get { return Ember ? "Meta Ember 1.1" : "Claude Haiku 5.5"; } }
        internal int Minutes { get { return (int)Math.Max(0, Math.Ceiling((MaxEnds - Now).TotalMinutes)); } }
        internal string PassPill { get { int left = Minutes; return "MAX " + (left < 60 ? left + "m" : (int)Math.Ceiling(left / 60.0) + "h"); } }
        internal string PassNote { get { return PassName + " pass: " + PassModel + ", " + Minutes + " min left"; } }
        internal string ReadyLine { get { return Ember ? "Ember 1.1 is on until " + MaxEnds.ToLocalTime().ToString("t") + "." : "Max is on until " + MaxEnds.ToLocalTime().ToString("t") + ". I'm on Claude now."; } }
        internal string FailedLine(int id) { return "The " + (IsEmberPass(id) ? "Ember" : "Max") + " pass worked but I couldn't switch to it. I'm still on your old brain."; }
        internal bool EmberOpen { get; set; }
        private bool lunaOpen = true, lunaPassesOpen = true;
        internal bool LunaOpen { get { return lunaOpen; } set { lunaOpen = value; } }
        internal bool LunaPassesOpen { get { return lunaPassesOpen; } set { lunaPassesOpen = value; } }
        internal string LunaTier = "event";
        internal int LunaChatsLeft = 250, LunaChatsMax = 250, LunaGlancesLeft = 150, LunaGlancesMax = 150, LunaWatchMin = 30, LunaStreak = 1;
        internal long LunaExpiresMs;
        internal long LunaEndsMs = 1799107200000L;
        internal bool LunaPassActive { get { return Enabled && LunaExpiresMs > 0 && DateTimeOffset.FromUnixTimeMilliseconds(LunaExpiresMs) > Now; } }
        internal bool LunaEventOpen { get { return LunaOpen && (LunaEndsMs <= 0 || DateTimeOffset.FromUnixTimeMilliseconds(LunaEndsMs) > Now); } }
        internal DateTimeOffset LunaEventEnds { get { return LunaEndsMs > 0 && LunaEndsMs <= 253402300799999L ? DateTimeOffset.FromUnixTimeMilliseconds(LunaEndsMs) : DateTimeOffset.MinValue; } }
        internal DateTimeOffset LunaEnds { get { return LunaExpiresMs > 0 && LunaExpiresMs <= 253402300799999L ? DateTimeOffset.FromUnixTimeMilliseconds(LunaExpiresMs) : DateTimeOffset.MinValue; } }
        internal string LunaReadyLine(int id)
        {
            return id == LunaFirst + 1
                ? "Luna Week Pass is on! 150 replies + 100 glances a day + fast decisions for 7 days."
                : "Luna Day Pass is on! 250 replies + 150 glances + fast decisions for the next 24 hours.";
        }
        internal void SyncLunaFromCloud(Cloud remote)
        {
            if (remote == null || !remote.Luna || !remote.LunaRead) return;
            LunaTier = remote.LunaTier;
            LunaChatsLeft = remote.LunaChatsLeft;
            LunaChatsMax = remote.LunaChatsMax;
            LunaGlancesLeft = remote.LunaGlancesLeft;
            LunaGlancesMax = remote.LunaGlancesMax;
            LunaWatchMin = remote.LunaWatchMin;
            LunaStreak = remote.LunaStreak;
            LunaExpiresMs = remote.LunaExpiresMs;
            if (remote.LunaEndsMs > 0) LunaEndsMs = remote.LunaEndsMs;
            Changed();
        }
        internal void ApplyLunaPass(int id, DateTimeOffset expires, int chatLimit, int glanceLimit, int watchMin)
        {
            LunaTier = id == LunaFirst + 1 ? "luna_week" : "luna_day";
            LunaExpiresMs = expires.ToUnixTimeMilliseconds();
            LunaChatsMax = chatLimit > 0 ? chatLimit : LunaChats[id - LunaFirst];
            LunaChatsLeft = Math.Max(LunaChatsLeft, LunaChatsMax);
            LunaGlancesMax = glanceLimit > 0 ? glanceLimit : LunaGlances[id - LunaFirst];
            LunaGlancesLeft = Math.Max(LunaGlancesLeft, LunaGlancesMax);
            LunaWatchMin = watchMin > 0 ? watchMin : 30;
            Redeeming = false;
            MaxNote = id == LunaFirst + 1 ? "Luna Week Pass active" : "Luna Day Pass active";
            Changed();
        }
        internal bool MaxReady { get { return Enabled && FundedMax && !HasPass && !Redeeming && Balance >= PassPrices[0]; } }
        internal bool CanBuyPass(int id)
        {
            if (!Enabled || !FundedMax || Redeeming) return false;
            if (IsLunaPass(id)) return LunaPassesOpen && !LunaEventOpen && !LunaPassActive && Balance >= LunaPrices[id - LunaFirst];
            if (HasPass) return false;
            if (IsEmberPass(id)) return EmberOpen && Balance >= EmberPrices[id - EmberFirst];
            return id >= 0 && id < PassPrices.Length && Balance >= PassPrices[id];
        }

        internal string SyncDir;
        internal Action<Action> PostUi;
        internal Action<WaitCallback> Queue;
        internal Action<Dictionary<int, int>> TreatsSynced;
        internal bool HasServer { get { return !string.IsNullOrEmpty(SyncDir); } }

        internal void CheckLocalSeal()
        {
            if (!Enabled) return;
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
            if (!Enabled || res == null || !res.HasState) return;
            bool virginServer = res.Balance == 0 && res.Lifetime == 0 && res.Owned == 0 && res.Follows == 0 && res.Milestones == 0 && res.Flips == 0;
            bool legacyLocal = string.IsNullOrEmpty(prefs.PointsSeal) && (prefs.PointsBalance > 0 || prefs.PointsLifetime > 0 || prefs.PointsOwned != 0);
            if (virginServer && legacyLocal)
            {
                // Keep 1.0 pre-server points (capped at 1.0's plausible single-day earn ceiling) and owned looks instead of wiping to 0 (#549).
                prefs.PointsBalance = Math.Min(prefs.PointsBalance, 500);
                prefs.PointsLifetime = Math.Max(prefs.PointsBalance, Math.Min(prefs.PointsLifetime, 500));
                if (res.HasEmber) EmberOpen = res.EmberOpen;
                ApplyLunaServer(res);
                Write();
                if (res.Treats != null && TreatsSynced != null) TreatsSynced(res.Treats);
                Changed();
                return;
            }
            prefs.PointsBalance = Math.Max(0, res.Balance);
            prefs.PointsLifetime = Math.Max(0, res.Lifetime);
            prefs.PointsOwned = legacyLocal ? (prefs.PointsOwned | res.Owned) : res.Owned;
            prefs.PointsFollows = res.Follows;
            prefs.PointsMilestones = res.Milestones;
            prefs.PointsFlips = res.Flips;
            if (res.HasEmber) EmberOpen = res.EmberOpen;
            ApplyLunaServer(res);
            if (res.Today != null && res.Today.Length == Missions.Length)
            {
                prefs.PointsDay = Day(Now);
                Array.Copy(res.Today, prefs.PointsToday, Missions.Length);
                prefs.PointsEarned = null;
            }
            Write();
            if (res.Treats != null && TreatsSynced != null) TreatsSynced(res.Treats);
            Changed();
        }

        internal void ApplyServerBalance(int balance)
        {
            if (!Enabled) return;
            prefs.PointsBalance = Math.Max(0, balance);
            Write();
            Changed();
        }

        internal void SyncFromServer()
        {
            string dir = SyncDir;
            Action<Action> post = PostUi;
            if (!Enabled || string.IsNullOrEmpty(dir) || post == null) return;
            Work(delegate
            {
                if (!Enabled) return;
                PointsServerResult res = MaxPass.PointsState(dir);
                if (res != null && res.HasState) post(delegate { ApplyServerState(res); });
            });
        }

        private void SyncEarn(string kind, int id, bool doubleFlip)
        {
            string dir = SyncDir;
            Action<Action> post = PostUi;
            if (!Enabled || string.IsNullOrEmpty(dir) || post == null) return;
            Work(delegate
            {
                if (!Enabled) return;
                PointsServerResult res = MaxPass.PointsEarn(dir, kind, id, doubleFlip);
                if (res != null && res.HasState) post(delegate { ApplyServerState(res); });
            });
        }

        private void Work(WaitCallback work)
        {
            if (Queue != null) Queue(work);
            else ThreadPool.QueueUserWorkItem(work);
        }

        private void ApplyLunaServer(PointsServerResult res)
        {
            if (res == null || !res.HasLuna) return;
            LunaOpen = res.LunaOpen;
            LunaPassesOpen = res.LunaPassesOpen;
            if (!string.IsNullOrEmpty(res.LunaTier)) LunaTier = res.LunaTier;
            if (res.LunaChatsMax > 0)
            {
                LunaChatsLeft = Math.Max(0, res.LunaChatsLeft);
                LunaChatsMax = res.LunaChatsMax;
            }
            if (res.LunaGlancesMax > 0)
            {
                LunaGlancesLeft = Math.Max(0, res.LunaGlancesLeft);
                LunaGlancesMax = res.LunaGlancesMax;
            }
            if (res.LunaWatchMin > 0) LunaWatchMin = res.LunaWatchMin;
            if (res.LunaStreak > 0) LunaStreak = res.LunaStreak;
            LunaExpiresMs = res.LunaExpires;
            if (res.LunaEnds > 0) LunaEndsMs = res.LunaEnds;
        }

        internal bool BeginRedeem(int id)
        {
            if (!CanBuyPass(id)) return false;
            Redeeming = true;
            MaxNote = IsLunaPass(id) ? "Redeeming GPT-6 Luna pass..." : IsEmberPass(id) ? "Redeeming Ember 1.1 promo pass..." : "Redeeming Max pass...";
            Changed();
            return true;
        }

        internal void FinishRedeem(int id, DateTimeOffset expires, int? serverBalance = null)
        {
            if (!Enabled) { Redeeming = false; return; }
            Snapshot before = new Snapshot(prefs);
            int price = PassCost(id);
            if (serverBalance.HasValue) prefs.PointsBalance = Math.Max(0, serverBalance.Value);
            else if (price > 0 && prefs.PointsBalance >= price) prefs.PointsBalance -= price;
            MaxNote = "Switching to your pass...";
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

        internal bool UsePass(int id, DateTimeOffset expires, string code, string oldName)
        {
            if (!Enabled || HasPass || expires <= Now || !Cloud.IsCode(code)) return false;
            string sealedCode;
#if CROSS
            if (PassPath == null || !SecretFile.Write(PassPath, code, "pass code")) return false;
            if (SecretFile.Read(PassPath) != code) { SecretFile.Write(PassPath, null, "pass code"); return false; }
            sealedCode = PassFile;
#else
            try { sealedCode = Voice.Protect(code); }
            catch (Exception) { return false; }
            if (string.IsNullOrEmpty(sealedCode) || Voice.Unprotect(sealedCode) != code) return false;
#endif
            PassBrain before = PassBrain.Keep(prefs, oldName);
            prefs.MaxBrain = before;
            prefs.MaxUntil = expires.ToUnixTimeMilliseconds();
            prefs.MaxKind = IsEmberPass(id) ? "Ember" : "Max";
            prefs.MaxCode = sealedCode;
#if CROSS
            passSeal = null;
            passKey = null;
            prefs.BrainTier = 2;
            prefs.NoAi = false;
            prefs.NativePlan = false;
            prefs.BrainProvider = "anthropic";
            prefs.CloudModel = Brain.Fastest;
#else
            prefs.Tier = 2;
            prefs.PlanPicked = false;
            prefs.NoAi = false;
            prefs.ProviderOn = false;
            prefs.BrainProviderKind = "anthropic";
#endif
            if (!Write())
            {
                before.Restore(prefs);
                ClearPass();
                return false;
            }
            Redeeming = false;
            MaxNote = ReadyLine;
            Changed();
            return true;
        }

        internal Cloud PassCloud()
        {
            return MaxActive ? new Cloud(PassKey, Brain.Fastest) { Pass = this } : null;
        }

        private void ClearPass()
        {
#if CROSS
            if (PassPath != null) SecretFile.Write(PassPath, null, "pass code");
            passSeal = null;
            passKey = null;
#endif
            prefs.MaxBrain = null;
            prefs.MaxCode = null;
            prefs.MaxKind = null;
            prefs.MaxUntil = 0;
        }

#if CROSS
        internal Action ClearPassForSave()
        {
            if (!HasPass) return null;
            PassBrain brain = prefs.MaxBrain;
            long until = prefs.MaxUntil;
            string code = prefs.MaxCode, kind = prefs.MaxKind;
            prefs.MaxBrain = null;
            prefs.MaxUntil = 0;
            prefs.MaxCode = null;
            prefs.MaxKind = null;
            return delegate { prefs.MaxBrain = brain; prefs.MaxUntil = until; prefs.MaxCode = code; prefs.MaxKind = kind; };
        }

        internal void PassSwitchSaved()
        {
            ClearPass();
            Redeeming = false;
            MaxNote = "Your Max pass was stopped.";
            Changed();
        }
#endif

        internal string StopPass(bool stopped)
        {
            if (!HasPass) return null;
            string line = PassName + " pass ended. I'm back on " + prefs.MaxBrain.Name + ".";
            prefs.MaxBrain.Restore(prefs);
            ClearPass();
            Redeeming = false;
            MaxNote = stopped ? "Your Max pass was stopped." : line;
            Write();
            Changed();
            return line;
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
            if (!Enabled) return false;
            if (on == Double) return true;
            Snapshot before = new Snapshot(prefs);
            prefs.PointsDouble = on;
            return Commit(before);
        }

        internal bool Gamble(int stake, int coins, out bool[] heads, out int payout, Random rng = null)
        {
            heads = null;
            payout = 0;
            if (!Enabled || coins < 1 || coins > 3 || stake <= 0 || stake > Balance) return false;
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
            if (!Enabled) return false;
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
            if (!Enabled) { BreakCompany(); return; }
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
            if (!Enabled || id < 0 || id >= Follows.Length || FollowDone(id) || followNotes[id] == Checking) return false;
            followNotes[id] = Checking;
            Changed();
            return true;
        }

        internal bool FinishFollow(int id, string answer, bool blind)
        {
            if (!Enabled || id < 0 || id >= Follows.Length || FollowDone(id) || followNotes[id] != Checking) return false;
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
            shop.EmberOpen = true;
            return shop;
        }

        private int BoughtLook(int id, int first, int last) { return id >= first && id <= last && Owned(id) ? id : first; }
        internal bool Owned(int id) { return id >= 0 && id < Rewards.Length && (Prices[id] == 0 || (prefs.PointsOwned & (1 << id)) != 0); }

        internal bool Equipped(int id)
        {
            if (Pick(id) < 0 || !Owned(id)) return false;
            if (id >= Cyan) return Sigil == id;
            if (id >= Gunmetal) return Skin == id;
            return id == Frame ? prefs.PointsFrame : prefs.PointsTitle == id + 1;
        }

        internal string BuyReason(int id)
        {
            if (!Enabled) return MaxPass.OffMessage;
            if (id < 0 || id >= Rewards.Length) return "Reward not found.";
            if (Owned(id)) return "Already owned.";
            int need = Prices[id] - Balance;
            return need > 0 ? "Need " + need.ToString("N0") + " more points" : null;
        }

        internal string Buy(int id)
        {
            string reason = BuyReason(id);
            if (reason != null) return reason;
            if (HasServer) return FinishBuy(MaxPass.PointsBuy(SyncDir, id));
            Snapshot before = new Snapshot(prefs);
            prefs.PointsBalance = Balance - Prices[id];
            prefs.PointsOwned |= 1 << id;
            return Commit(before) ? null : SaveNote;
        }

        internal string FinishBuy(PointsServerResult res)
        {
            if (!Enabled) return MaxPass.OffMessage;
            if (res != null && res.HasState) ApplyServerState(res);
            if (res == null || !res.Ok)
                return (res != null && !string.IsNullOrEmpty(res.Message)) ? res.Message : "Couldn't verify points with the server.";
            return null;
        }

        internal string BuyTreat(int treatId, bool alreadyOwned, out int count, out Dictionary<int, int> syncedTreats)
        {
            count = 0;
            syncedTreats = null;
            if (!Enabled) return MaxPass.OffMessage;
            if (treatId < 0 || treatId >= CapriCare.Catalog.Length) return "Treat not found.";
            TreatItem item = CapriCare.Catalog[treatId];
            if (item.Kind == TreatKind.Upgrade && alreadyOwned) return "Already unlocked in your Neoni Pad.";
            int need = item.Cost - Balance;
            if (need > 0) return "Need " + need.ToString("N0") + " more points";
            if (HasServer)
            {
                PointsServerResult res = MaxPass.PointsTreat(SyncDir, treatId);
                string err = FinishBuy(res);
                if (err != null) return err;
                count = res.TreatCount;
                syncedTreats = res.Treats;
                return null;
            }
            Snapshot before = new Snapshot(prefs);
            prefs.PointsBalance = Balance - item.Cost;
            return Commit(before) ? null : SaveNote;
        }

        internal bool Equip(int id)
        {
            if (!Enabled || !Owned(id)) return false;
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
}
