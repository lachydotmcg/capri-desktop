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

    internal sealed class PointsShop
    {
        internal const bool FundedMax = false;
        internal const int Company = 0, Chat = 1, Pats = 2, Finish = 3, Win = 4, Computer = 5;
        internal const int Frame = 4;
        internal const string SaveNote = "Couldn't save your points. Nothing changed.";
        private const int Away = 5 * 60 * 1000, Gap = 5000, SaveEvery = 60000;

        internal static readonly string[] Missions = { "Keep her company", "Chat", "Head pats", "Finish a board game", "Win a board game", "Her Computer" };
        internal static readonly int[] Pay = { 5, 5, 3, 4, 3, 6 };
        internal static readonly int[] Goals = { 3600000, 10, 5, 1, 1, 1 };
        internal static readonly int[] Limits = { 8, 6, 3, 5, 5, 4 };
        internal static readonly string[] Rewards = { "CHOOM", "NETRUNNER", "EDGERUNNER", "LEGEND", "Gold ID card frame" };
        internal static readonly int[] Prices = { 150, 300, 500, 900, 1200 };

        private readonly Preferences prefs;
        private readonly Func<DateTimeOffset> time;
        private readonly Func<bool> save;
        private readonly Action changed;
        private long last = -1, idle = -1;
        private int lastDay, sinceSave;
        private bool awake;

        internal PointsShop(Preferences prefs, Func<DateTimeOffset> time, Func<bool> save, Action changed = null)
        {
            this.prefs = prefs;
            this.time = time;
            this.save = save;
            this.changed = changed;
            Array.Resize(ref prefs.PointsProgress, Missions.Length);
            Array.Resize(ref prefs.PointsToday, Missions.Length);
        }

        internal int Balance { get { return Math.Max(0, prefs.PointsBalance); } }
        internal string BalanceText { get { return Balance.ToString("N0"); } }
        internal string Title { get { int id = prefs.PointsTitle - 1; return id >= 0 && id < Frame && Equipped(id) ? Rewards[id] : null; } }
        internal bool GoldFrame { get { return Equipped(Frame); } }
        internal string Note { get; private set; }
        internal DateTimeOffset Now { get { return time(); } }

        private static int Day(DateTimeOffset now) { return now.Year * 10000 + now.Month * 100 + now.Day; }

        private int Count(int mission, int day) { return prefs.PointsDay == day ? prefs.PointsToday[mission] : 0; }
        internal int Today(int mission, DateTimeOffset now) { return Count(mission, Day(now)); }
        internal int Progress(int mission) { return prefs.PointsProgress[mission]; }

        private void NewDay(int day)
        {
            if (prefs.PointsDay == day) return;
            prefs.PointsDay = day;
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

        private void Step(int mission, int add)
        {
            int progress = prefs.PointsProgress[mission] + add;
            if (progress < Goals[mission]) { prefs.PointsProgress[mission] = progress; return; }
            prefs.PointsToday[mission]++;
            prefs.PointsProgress[mission] = prefs.PointsToday[mission] < Limits[mission] ? progress - Goals[mission] : 0;
            prefs.PointsBalance = (int)Math.Min(int.MaxValue, (long)Balance + Pay[mission]);
            prefs.PointsLifetime = (int)Math.Min(int.MaxValue, (long)prefs.PointsLifetime + Pay[mission]);
        }

        private bool Earn(int first, int second = -1)
        {
            DateTimeOffset now = Now;
            int day = Day(now);
            bool a = Count(first, day) < Limits[first];
            bool b = second >= 0 && Count(second, day) < Limits[second];
            if ((!a && !b) || (first == Pats && Cooldown(now) > 0)) return false;
            Snapshot before = new Snapshot(prefs);
            NewDay(day);
            if (first == Pats) prefs.PointsPatUntil = now.UtcDateTime.AddSeconds(30).Ticks;
            if (a) Step(first, 1);
            if (b) Step(second, 1);
            return Commit(before);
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
            if (before > 0 && prefs.PointsDay != day) Keep(before, previousDay);
            if (after > 0) Keep(after, day);
            else if (prefs.PointsDay != 0) NewDay(day);
        }

        private void Keep(int add, int day)
        {
            if (Count(Company, day) >= Limits[Company]) return;
            bool write = sinceSave + add >= SaveEvery || Progress(Company) + add >= Goals[Company];
            Snapshot before = write ? new Snapshot(prefs) : default(Snapshot);
            NewDay(day);
            Step(Company, add);
            if (write) Commit(before);
            else sinceSave += add;
        }

        internal static PointsShop Sample()
        {
            Preferences prefs = new Preferences();
            DateTimeOffset at = new DateTimeOffset(2026, 12, 5, 14, 0, 0, TimeSpan.Zero);
            PointsShop shop = new PointsShop(prefs, delegate { return at; }, delegate { return true; });
            prefs.PointsBalance = 340;
            prefs.PointsLifetime = 490;
            prefs.PointsDay = Day(at);
            prefs.PointsToday = new[] { 3, 2, 1, 1, 0, 1 };
            prefs.PointsProgress = new[] { 1500000, 6, 2, 0, 0, 0 };
            prefs.PointsOwned = 1;
            prefs.PointsTitle = 1;
            return shop;
        }

        internal bool Owned(int id) { return id >= 0 && id < Rewards.Length && (prefs.PointsOwned & (1 << id)) != 0; }
        internal bool Equipped(int id) { return Owned(id) && (id == Frame ? prefs.PointsFrame : prefs.PointsTitle == id + 1); }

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
            Snapshot before = new Snapshot(prefs);
            if (id == Frame) prefs.PointsFrame = !prefs.PointsFrame;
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

        internal bool Flush() { return Write(); }

        private bool Commit(Snapshot before)
        {
            bool ok = Write();
            if (!ok) before.Restore(prefs);
            if (changed != null) changed();
            return ok;
        }

        private struct Snapshot
        {
            private readonly int balance, lifetime, day, owned, title;
            private readonly long pat;
            private readonly bool frame;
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
            "setup", "hide", "bring", "ride", "holo", "support", "update", "help", "legacy", "quit"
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
        private GlassPoints points;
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
                face.Draw(g, pic, GlassCapriCrop.Card, null, now, title);
            }
            else
            {
                g.Save();
                g.Translate(pic.X, pic.Y);
                GlassCapri.CardTag(g, "CAPRI", title);
                g.Restore();
            }
            if (ui.Hit("home.pic", pic))
            {
                if (face != null) face.Click(now);
                Hello(now);
            }
            Cell(g, "BRAIN", h.Brain, 124, 10);
            Cell(g, "VOICE", h.Voice, 282, 10);
            Cell(g, "HEARING", h.Hearing, 124, 54.9f);
            Cell(g, "SECURITY", h.Security, 282, 54.9f);
            string balance = shop == null ? "0" : shop.BalanceText;
            if (ui.KeyCap(PointsKey, new RectangleF(124, 100.9f, 148, 24), "POINTS  " + balance) && shop != null && Window != null)
            {
                if (points == null) points = new GlassPoints(shop);
                Window.Show(points);
            }
            g.Text("Set once:", dimFont, dimInk, new RectangleF(282, 105.1f, 72, 15.5f), GlassAlign.Left, 1, true);
            RectangleF setup = new RectangleF(358.7f, 100.9f, 69.3f, 24);
            if (ui.Button("home.setup", setup, "SETUP", GlassButton.KSmall))
            {
                if (face != null) face.Click(now);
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
            g.Text(value, valFont, valInk, new RectangleF(x, y + 14.4f, 146, 17.55f), GlassAlign.Left, 1, true);
            g.Fill(new RectangleF(x, y + 36.9f, 146, 1), rule);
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
                    float t = anim.Run(UseKey, GlassMoves.MeterDelay(i), GlassMoves.WipeMs, now);
                    wipe = t < 0 ? 1 : GlassMoves.Wipe(t);
                    float r = anim.Run(UseKey, GlassMoves.MeterDelay(i), GlassMoves.RollMs, now);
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
                float t = reduced ? Progress(Deal, 0, GlassMoves.ReducedInMs, now) : Progress(Deal, GlassMoves.TileDelay(Math.Min(i, 11)), GlassMoves.DealMs, now);
                bool posed = t < 1;
                if (posed) Place(g, reduced ? new GlassPose(GlassMoves.FadeIn(t)) : GlassMoves.Deal(t), box);
                bool clicked = ui.Tile("home.tile." + tool.Id, box, tool.Icon, Hues[tool.Cat], Cats[tool.Cat], tool.Name, tool.Id == picked);
                if (posed) Unplace(g);
                if (!clicked) continue;
                bool open = ui.DoubleClick || ui.KeyDown == Keys.Enter;
                Pick(tool, now);
                if (open) Open(tool);
            }
            if (scroll) ui.EndScroll();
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
            g.Fill(ib, Color.FromArgb(153, 40, 8, 14));
            g.Fill(ib, stripHatch, ib);
            g.Inset(ib, Color.FromArgb(140, hue), 1);
            RectangleF glyph = new RectangleF(20, 595, 26, 26);
            float pt = Reduced ? Progress(Pop, 0, GlassMoves.ReducedInMs, now) : Full ? Progress(Pop, 0, GlassMoves.PopMs, now) : 1;
            if (pt < 1)
            {
                g.Save();
                if (Full) g.ScaleAt(GlassMoves.Pop(pt), GlassMoves.Pop(pt), glyph.X + 13, glyph.Y + 13);
                g.PushOpacity(Reduced ? GlassMoves.FadeIn(pt) : 1);
                GlassIcons.Rich(g, tool.Icon, glyph, Hues[tool.Cat], .7f);
                g.Pop();
                g.Restore();
            }
            else GlassIcons.Rich(g, tool.Icon, glyph, Hues[tool.Cat], .7f);
            float nw = g.Measure(tool.Name, nameFont, 400, 1).Width;
            g.Text(tool.Name, nameFont, red, new RectangleF(66, 580.4f, nw + 6, 21), GlassAlign.Left, 1, false);
            g.Text("TOOL · " + Cats[tool.Cat], typeFont, hue, new RectangleF(66 + nw + 8, 587.4f, 120, 11), GlassAlign.Left, 1, false);
            RectangleF cap = new RectangleF(66, 604.4f, 259, 31.2f);
            float tt = Reduced ? Progress(Type, 0, GlassMoves.ReducedInMs, now) : Full ? Progress(Type, 0, GlassMoves.TypeMs, now) : 1;
            if (tt < 1)
            {
                g.PushClip(Full ? new RectangleF(cap.X, cap.Y, cap.Width * GlassMoves.Type(tt), cap.Height) : cap);
                g.PushOpacity(Full ? GlassMoves.Flick(tt) : GlassMoves.FadeIn(tt));
                g.Text(tool.Caption, capFont, ink, cap, GlassAlign.Left, 2, true);
                g.Pop();
                g.Pop();
            }
            else g.Text(tool.Caption, capFont, ink, cap, GlassAlign.Left, 2, true);
            if (ui.Button("home.open", new RectangleF(337, 591, 91, 34), "OPEN", GlassButton.CtaSmall, "F", true)) Open(tool);
            ui.EndRise();
        }

        private static float ButtonWidth(GlassCanvas g, string text)
        {
            if (text == "HIDE CAPRI") return 86.1f;
            if (text == "BRING HERE") return 90.3f;
            if (text == "RIDE CURSOR") return 98.3f;
            return (float)Math.Ceiling(g.Measure(text, GlassUi.Font(GlassText.Bs), 400, 1).Width) + 18;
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
            string hide = h.Hidden ? "SHOW CAPRI" : "HIDE CAPRI";
            string[] labels = { hide, "BRING HERE", "RIDE CURSOR", "HOLOGRAM" };
            string[] ids = { "home.hide", "home.bring", "home.ride", "home.holo" };
            string[] verbs = { "hide", "bring", "ride", "holo" };
            bool[] lit = { false, false, h.Riding, h.Hologram };
            float x = 55.8f;
            for (int i = 0; i < 4; i++)
            {
                float w = ButtonWidth(g, labels[i]);
                RectangleF box = new RectangleF(x, 655.6f, w, 24);
                if (ui.Button(ids[i], box, labels[i], GlassButton.KSmall)) h.Act(verbs[i]);
                if (lit[i]) Lit(g, box);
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
            if (name == "home") return new GlassHomeScene(false);
            if (name == "home-sort") return new GlassHomeScene(true);
            if (name == "points") return new GlassPointsScene(false);
            if (name == "points-rewards") return new GlassPointsScene(true);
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

    internal sealed class GlassPoints : GlassPage
    {
        internal static readonly RectangleF BackBox = new RectangleF(20, 20, 76, 26);
        internal const string BackKey = "points.back";
        private const string In = "points.in";
        private const int MissionStep = 105, RewardStep = 120;
        private static readonly GlassFont heading = new GlassFont(GlassFace.Title, 700, 26, .05f, 29, true);
        private readonly PointsShop shop;
        private int confirm = -1;
        private bool rewards;
        private int dir = 1;
        private string Scroll { get { return rewards ? "points.rewards.scroll" : "points.missions.scroll"; } }

        internal GlassPoints(PointsShop shop) { this.shop = shop; }
        internal GlassPoints(PointsShop shop, bool rewards) : this(shop) { this.rewards = rewards; }

        public override string Title { get { return "POINTS"; } }

        public override void Entered(int side, double now)
        {
            dir = side;
            if (Window == null) return;
            Window.Anim.Play(In, now);
            Window.Ui.Focus = BackKey;
        }

        public override void Left() { confirm = -1; }
        public override float AmbientFps(double now) { return rewards ? 0 : 1; }

        public override bool Key(Keys key)
        {
            if (Window == null) return false;
            if (key == Keys.PageUp || key == Keys.PageDown)
            {
                int end = rewards ? RewardStep * PointsShop.Rewards.Length : MissionStep * PointsShop.Missions.Length;
                Window.Ui.ScrollTo(Scroll, key == Keys.PageUp ? 0 : end);
                return true;
            }
            int step = key == Keys.Left || key == Keys.Up ? -1 : key == Keys.Right || key == Keys.Down ? 1 : 0;
            if (step == 0) return false;
            Window.Ui.Move(step);
            return true;
        }

        internal void DrawHeader(GlassUi ui)
        {
            ui.BeginRise(In, 0, dir, GlassMoves.RiseX);
            if (ui.BackButton(BackKey, BackBox, "HOME") && Window != null) Window.Back();
            ui.G.Text(Title, heading, GlassUi.Ink, new RectangleF(110, 18.5f, 140, 29), GlassAlign.Left, 1, false);
            ui.Label(shop.BalanceText + " pts", GlassText.Mono, GlassUi.Cyan, new RectangleF(252, 24.5f, 130, 17), GlassAlign.Right);
            ui.EndRise();
        }

        public override void Draw(GlassUi ui, double now)
        {
            ui.BeginRise(In, 1, dir, GlassMoves.RiseX);
            RectangleF missionsTab = new RectangleF(0, 0, 104, 46), rewardsTab = new RectangleF(112, 0, 104, 46);
            if (ui.Chip("points.missions", missionsTab, "apps", "MISSIONS", -1, !rewards)) Pick(false);
            if (ui.Chip("points.rewards", rewardsTab, "spark", "REWARDS", -1, rewards)) Pick(true);
            ui.ChipRing("points.tabs", rewards ? rewardsTab : missionsTab);
            ui.EndRise();

            int count = rewards ? PointsShop.Rewards.Length : PointsShop.Missions.Length;
            int step = rewards ? RewardStep : MissionStep;
            ui.BeginScroll(Scroll, new RectangleF(0, 60, 438, 540), count * step - 8);
            DateTimeOffset today = shop.Now;
            for (int i = 0; i < count; i++)
            {
                ui.BeginRise(In, 2 + i, dir, GlassMoves.RiseX);
                int y = i * step;
                ui.Card(new RectangleF(0, y, 426, step - 8));
                if (rewards) Reward(ui, i, y);
                else Mission(ui, i, y, today);
                ui.EndRise();
            }
            ui.EndScroll();

            ui.BeginRise(In, 2 + count, dir, GlassMoves.RiseX);
            if (shop.Note != null) ui.Label(shop.Note, GlassText.Dim, GlassUi.Red, new RectangleF(0, 621, 438, 15.5f), GlassAlign.Left);
            ui.G.Fill(new RectangleF(0, 674, 438, 1), Color.FromArgb(128, GlassUi.Red));
            ui.Label("Points unlock looks. Capri is free without them.", GlassText.Hint, GlassUi.Ink, new RectangleF(0, 682, 438, 16.1f), GlassAlign.Left);
            ui.EndRise();
        }

        private void Pick(bool next)
        {
            if (rewards == next) return;
            rewards = next;
            confirm = -1;
            if (Window != null) Window.Changed();
        }

        private static string Minutes(int ms)
        {
            int seconds = ms / 1000;
            return seconds / 60 + ":" + (seconds % 60).ToString("00");
        }

        private void Mission(GlassUi ui, int id, int y, DateTimeOffset now)
        {
            int progress = shop.Progress(id), goal = PointsShop.Goals[id];
            string value = id == PointsShop.Company ? Minutes(progress) + "/" + Minutes(goal) : progress + "/" + goal;
            ui.Label(PointsShop.Missions[id], GlassText.Cm, GlassUi.Ink, new RectangleF(12, y + 10, 282, 16), GlassAlign.Left);
            ui.Label("+" + PointsShop.Pay[id] + " pts", GlassText.Mono, GlassUi.Cyan, new RectangleF(300, y + 10, 114, 17), GlassAlign.Right);
            ui.Label(shop.Today(id, now) + "/" + PointsShop.Limits[id] + " today", GlassText.Dim, GlassUi.Ink, new RectangleF(12, y + 34, 160, 15.5f), GlassAlign.Left);
            ui.Label(value, GlassText.Dim, GlassUi.Ink, new RectangleF(240, y + 34, 174, 15.5f), GlassAlign.Right);
            RectangleF bar = new RectangleF(12, y + 55, 402, 5);
            ui.G.Fill(bar, Color.FromArgb(65, GlassUi.Red));
            bar.Width *= Math.Max(0, Math.Min(1, (float)progress / goal));
            if (bar.Width > 0) ui.G.Fill(bar, GlassUi.Cyan);
            string status = shop.Status(id, now);
            if (status != null) ui.Label(status, GlassText.Dim, GlassUi.Ink, new RectangleF(12, y + 70, 402, 15.5f), GlassAlign.Left);
        }

        private void Reward(GlassUi ui, int id, int y)
        {
            bool owned = shop.Owned(id), equipped = shop.Equipped(id);
            string need = owned ? null : shop.BuyReason(id);
            string state = equipped ? "EQUIPPED" : owned ? "OWNED" : need;
            string price = PointsShop.Prices[id].ToString("N0");
            ui.Label(PointsShop.Rewards[id], GlassText.Cm, GlassUi.Ink, new RectangleF(12, y + 14, 274, 16), GlassAlign.Left);
            ui.Label(price + " pts", GlassText.Mono, GlassUi.Cyan, new RectangleF(12, y + 42, 174, 17), GlassAlign.Left);
            if (state != null) ui.Label(state, GlassText.Dim, equipped ? GlassUi.Cyan : GlassUi.Ink, new RectangleF(12, y + 73, 274, 15.5f), GlassAlign.Left);
            RectangleF button = new RectangleF(296, y + 40, 118, 30);
            if (need != null)
            {
                ui.G.Inset(button, GlassUi.Dim, 1);
                ui.Label("BUY", GlassText.Rj, GlassUi.Dim, new RectangleF(296, y + 47, 118, 16), GlassAlign.Center);
                return;
            }
            string action = equipped ? "UNEQUIP" : owned ? "EQUIP" : confirm == id ? "Buy for " + price + "?" : "BUY";
            if (!ui.Button("points.reward." + id, button, action, GlassButton.Ob)) return;
            if (owned) { shop.Equip(id); confirm = -1; }
            else if (confirm == id) { shop.Buy(id); confirm = -1; }
            else confirm = id;
            if (Window != null) Window.Changed();
        }
    }

    internal sealed class GlassHomeScene : IGlassScene, IDisposable
    {
        private readonly bool menu;
        private GlassHome page;
        private GlassHomeFake host;
        private GlassAnim anim;
        private GlassUi ui;

        internal GlassHomeScene(bool menu) { this.menu = menu; }

        public SizeF Size { get { return new SizeF(438, 704); } }

        public bool Moving(double now) { return page != null && (page.Moving(now) || (anim != null && anim.Moving(now))); }

        private void Frame(GlassCanvas g, double now)
        {
            g.Fill(new RectangleF(0, 0, 438, 704), Color.FromArgb(11, 10, 17));
            g.Fill(new RectangleF(0, 0, 438, 704), Color.FromArgb(199, 52, 30, 36));
            ui.G = g;
            ui.Now = now;
            ui.Begin(g, ui.Anim, now);
            page.Draw(ui, now);
            ui.End();
        }

        public void Draw(GlassCanvas g, double now)
        {
            if (page == null)
            {
                host = new GlassHomeFake();
                host.Face = new GlassCapri(new HoloArt(typeof(GlassHomeScene).Assembly, false));
                host.Canned = new UseView { Cpu = 22, RamUsed = 8L << 30, RamTotal = 16L << 30, Gpu = 9 };
                host.Canned.CapriTotal.Cpu = 1.6;
                host.Canned.CapriTotal.Ram = 500L << 20;
                host.Canned.CapriTotal.Gpu = 2;
                host.Shop = PointsShop.Sample();
                anim = new GlassAnim();
                ui = new GlassUi { Anim = anim, Mouse = new PointF(-1000, -1000) };
                page = new GlassHome();
                page.Use(host, anim, false);
                page.Take(host.Canned);
                if (now > 0) page.Entered(1, 0);
                if (menu)
                {
                    double at = now > 0 ? 0 : now - 5000;
                    ui.Mouse = new PointF(368, 187);
                    ui.Down = ui.Pressed = true;
                    Frame(g, at);
                    ui.Pressed = false;
                    ui.Down = false;
                    ui.Released = true;
                    Frame(g, at + 16);
                    ui.Released = false;
                }
            }
            Frame(g, now);
        }

        public void Dispose()
        {
            if (host != null && host.Face != null) host.Face.Dispose();
        }
    }

    internal sealed class GlassPointsScene : IGlassScene
    {
        private readonly bool rewards;
        private GlassPoints page;
        private GlassAnim anim;
        private GlassUi ui;

        internal GlassPointsScene(bool rewards) { this.rewards = rewards; }

        public SizeF Size { get { return new SizeF(478, 864); } }

        public bool Moving(double now) { return anim != null && anim.Moving(now); }

        public void Draw(GlassCanvas g, double now)
        {
            if (page == null)
            {
                anim = new GlassAnim();
                ui = new GlassUi { Anim = anim, Mouse = new PointF(-1000, -1000) };
                page = new GlassPoints(PointsShop.Sample(), rewards);
                anim.Play("points.in", 0);
            }
            g.Fill(new RectangleF(0, 0, 478, 864), Color.FromArgb(11, 10, 17));
            g.Fill(new RectangleF(0, 0, 478, 864), Color.FromArgb(199, 52, 30, 36));
            ui.G = g;
            ui.Now = now;
            ui.Begin(g, anim, now);
            ui.EnterPage(0, 0, new RectangleF(0, 0, 478, 864));
            page.DrawHeader(ui);
            ui.LeavePage();
            g.Save();
            g.Translate(20, 140);
            ui.EnterPage(20, 140, new RectangleF(0, 0, GlassUi.Page.Width, GlassUi.Page.Height));
            g.PushClip(new RectangleF(0, 0, GlassUi.Page.Width, GlassUi.Page.Height));
            try { page.Draw(ui, now); }
            finally { g.Pop(); ui.LeavePage(); g.Restore(); }
            ui.End();
        }
    }
}
