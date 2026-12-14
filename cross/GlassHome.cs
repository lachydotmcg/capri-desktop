using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed class GlassTool
    {
        internal readonly string Id, Name, Icon, Caption;
        internal readonly int Cat;

        internal GlassTool(string id, string name, int cat, string icon, string caption)
        {
            Id = id;
            Name = name;
            Cat = cat;
            Icon = icon;
            Caption = caption;
        }
    }

    internal sealed class GlassHome : GlassPage
    {
        internal static readonly string[] Cats = { "DO", "PLAY", "MAKE", "HER" };
        internal static readonly string[] Sorts = { "CATEGORY", "A–Z", "RECENT" };
        internal static readonly GlassHue[] Hues = { GlassHue.Cyan, GlassHue.Gold, GlassHue.Blue, GlassHue.Pink };

        internal static readonly GlassTool[] All =
        {
            new GlassTool("computer", "HER COMPUTER", 0, "computer", "Her own little PC. She looks things up there first."),
            new GlassTool("weather", "WEATHER", 0, "weather", "Weather for your city from Open-Meteo. No key needed."),
            new GlassTool("doomscroll", "DOOMSCROLL", 0, "hourglass", "She cuts your doomscrolling short. Say 5 more minutes and she gives you five."),
            new GlassTool("games", "GAMES", 1, "games", "Chess, Connect four, Tic-tac-toe and RPS with her."),
            new GlassTool("music", "MUSIC", 1, "music", "She plays your music."),
            new GlassTool("clips", "CLIPS", 1, "clips", "Keeps the last two minutes of your game. Say clip that to save it."),
            new GlassTool("workspace", "WORKSPACE", 2, "code", "Her coding workspace. Needs Claude Code. Beta."),
            new GlassTool("editor", "FILE EDITOR", 2, "files", "Edit who she is and what she knows about you."),
            new GlassTool("maker", "CHARACTERS", 2, "maker", "Switch characters, make one from a drawing or share a pack for review."),
            new GlassTool("memories", "MEMORIES", 3, "brain", "What she remembers about you."),
            new GlassTool("blocks", "BLOCK PLACER", 2, "apps", "Build and place a blueprint, or inspect a picture on this PC."),
            new GlassTool("websites", "WEBSITE CHECKS", 0, "eye", "Watch a topic, page or price and get an alert when it matches."),
            new GlassTool("litechoices", "CAPRI LITE", 0, "wave", "Choose the features you want, use a still PNG or restore your setup."),
            new GlassTool("room", "ROOM CAMERA", 0, "room", "She comes into your room through your webcam."),
            new GlassTool("resources", "RESOURCES", 0, "wave", "What Capri and everything else is using on your PC."),
            new GlassTool("spend", "SPEND", 0, "spark", "What her brain cost on your API keys."),
            new GlassTool("discord", "DISCORD BOT", 0, "call", "Set up Capri's own Discord bot for your server."),
            new GlassTool("extras", "EXTRAS", 0, "apps", "Her extras, the ones offered on a new install."),
            new GlassTool("mixer", "VOICE MIXER", 3, "speaker", "Her voice in your mic, for calls."),
            new GlassTool("callmode", "CALL MODE", 0, "call", "She joins your voice calls and talks in them. Open it again to end call mode."),
            new GlassTool("security", "SECURITY", 0, "keys", "What she may do without asking you first."),
            new GlassTool("report", "REPORT A PROBLEM", 0, "spark", "Tell us about a bug or a bad reply."),
            new GlassTool("errors", "COPY ERRORS", 0, "trash", "Copy her error log to send to us."),
            new GlassTool("privacy", "PRIVACY", 0, "eye", "Choose where Capri can connect."),
            new GlassTool("move", "MOVE", 1, "moves", "Sit, hang, sleep, dance, wander or change screen."),
            new GlassTool("rules", "HER RULES", 2, "files", "The rules she follows, like apps she never watches."),
            new GlassTool("modrules", "MOD RULES", 2, "mods", "What mods may and may not do."),
            new GlassTool("folder", "HER FOLDER", 3, "files", "The folder where she keeps her things."),
            new GlassTool("commands", "COMMANDS", 3, "spark", "Things you can ask her."),
            new GlassTool("gifs", "HER GIFS", 3, "gifs", "Her reaction GIFs."),
            new GlassTool("layers", "VOICE LAYERS", 3, "wave", "Robot, glitch and other effects on her voice."),
            new GlassTool("size", "SIZE", 3, "skin", "How big she is on your screen."),
            new GlassTool("join", "JOIN DISCORD", 3, "call", "Talk with other people who use Capri."),
            new GlassTool("pad", "NEONI PAD", 3, "room", "Her cozy cyber-pad. Watch mini Capri walk around, adopt a cat, name her hens, and feed her!")
        };

        internal static Action<MainframeGlass, string> SettingsAt;
        internal static Action<MainframeGlass> PadAt;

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
        private static readonly GlassFont badgeFont = new GlassFont(GlassFace.Rajdhani, 700, 10, .16f, 10, false);
        private static readonly GlassGradient stripBed = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(140, 44, 10, 16)), new GlassStop(1, Color.FromArgb(184, 14, 5, 8)));
        private static readonly GlassGradient stripHatch = GlassGradient.Stripes(135, Color.FromArgb(26, 255, 95, 88), 1.5f, 5);
        private static readonly GlassPath arrow = GlassPath.Poly(0, 0, 0, 9, 6, 4.5f);
        private static readonly Color kofiTint = Color.FromArgb(24, 244, 214, 70);
        private static readonly Color kofiTintHot = Color.FromArgb(38, 244, 214, 70);
        private static readonly Color kofiRim = Color.FromArgb(196, 244, 214, 70);
        private static readonly Color kofiGoldHot = Color.FromArgb(255, 230, 112);
        private static readonly Color kofiSubInk = Color.FromArgb(214, 244, 224, 142);
        private static readonly Color kofiCtaInk = Color.FromArgb(26, 16, 6);
        private static readonly GlassFont kofiTitleFont = new GlassFont(GlassFace.Rajdhani, 700, 13, .08f, 14.5f, true);
        private static readonly GlassFont kofiSubFont = new GlassFont(GlassFace.Mono, 400, 10.5f, 0, 13, false);
        private static readonly GlassFont kofiCtaFont = new GlassFont(GlassFace.Rajdhani, 700, 13.5f, .14f, 14, true);
        private static readonly GlassPath kofiHeart = GlassPath.Svg("M12 21.35l-1.45-1.32C5.4 15.36 2 12.28 2 8.5 2 5.42 4.42 3 7.5 3c1.74 0 3.41.81 4.5 2.09C13.09 3.81 14.76 3 16.5 3 19.58 3 22 5.42 22 8.5c0 3.78-3.4 6.86-8.55 11.54L12 21.35z");

        private const string In = "home.in", Deal = "home.deal", Type = "home.type", Pop = "home.pop", Count = "home.count", UseKey = "home.use";

        private static int chip, sort;
        private static string picked = All[0].Id;
        private static string recent = "";

        internal const string PointsKey = "home.points";
        private GlassAnim anim;
        private bool entered;
        private float dir = 1;
        private readonly Dictionary<string, double> pending = new Dictionary<string, double>();
        private double lastHello = double.NegativeInfinity;
        private string wantFocus;
        private float wantScroll = -1;
        private int sampling;
        private bool sampled;
        private DispatcherTimer clock;
        private readonly ResourceSampler sampler = new ResourceSampler();
        private string[] useNum = { "-", "-", "-" };
        private float[] useHer = new float[3], useRest = new float[3];
        private float homeCoinX = 330;

        public override string Title { get { return "HOME"; } }

        private Pet Capri { get { return Window == null ? null : Window.Capri; } }

        internal static void GoSettings(MainframeGlass window, string section)
        {
            if (SettingsAt != null) SettingsAt(window, section);
            else window.Go(MainframeGlass.Settings);
        }

        internal static List<GlassTool> Order(IList<GlassTool> tools, int chipIndex, int sortIndex, string seen)
        {
            List<GlassTool> list = new List<GlassTool>();
            foreach (GlassTool tool in tools) if (chipIndex == 0 || tool.Cat == chipIndex - 1) list.Add(tool);
            if (sortIndex == 1) return list.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ToList();
            if (sortIndex == 2)
            {
                List<string> ids = new List<string>((seen ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                return list.OrderBy(t => ids.IndexOf(t.Id) < 0 ? int.MaxValue : ids.IndexOf(t.Id)).ToList();
            }
            return list.OrderBy(t => t.Cat).ToList();
        }

        internal static int CountOf(IList<GlassTool> tools, int chipIndex)
        {
            int n = 0;
            foreach (GlassTool tool in tools) if (chipIndex == 0 || tool.Cat == chipIndex - 1) n++;
            return n;
        }

        internal static string Remember(string seen, string id)
        {
            List<string> ids = new List<string>((seen ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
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

        internal static void Numbers(ResourceView view, string[] text, float[] her, float[] rest)
        {
            double mine = view.Cpu < 0 ? 0 : view.CapriCpu;
            text[0] = view.Cpu < 0 ? "-" : Percent(mine);
            her[0] = (float)mine;
            rest[0] = view.Cpu < 0 ? 0 : (float)Math.Max(0, view.Cpu - mine);
            text[1] = view.RamTotal > 0 ? ResourceView.Bytes(view.CapriTotal.Ram) : "-";
            double total = view.RamTotal > 0 ? view.RamTotal : 1;
            double ram = view.RamTotal > 0 ? 100.0 * view.CapriTotal.Ram / total : 0;
            her[1] = (float)ram;
            rest[1] = view.RamTotal > 0 ? (float)Math.Max(0, 100.0 * view.RamUsed / total - ram) : 0;
            if (view.Gpu >= 0)
            {
                double card = Math.Min(view.Gpu, Math.Max(0, view.CapriTotal.Gpu));
                text[2] = view.CapriTotal.Gpu < 0 ? Percent(view.Gpu) : Percent(card);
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
            if (Capri != null) StartClock();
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
                clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2000) };
                clock.Tick += delegate { Program.Guard(Tick); };
            }
            clock.Start();
            Tick();
        }

        private bool Shown()
        {
            Avalonia.Controls.Window shown = Window == null ? null : Window.Shown();
            return shown != null && shown.IsVisible && shown.WindowState != Avalonia.Controls.WindowState.Minimized;
        }

        private void Tick()
        {
            if (!entered || !Shown()) return;
            if (Interlocked.CompareExchange(ref sampling, 1, 0) != 0) return;
            bool first = !sampled;
            ThreadPool.QueueUserWorkItem(delegate
            {
                ResourceView view = null;
                try
                {
                    view = sampler.Read(true);
                    if (first)
                    {
                        Thread.Sleep(700);
                        view = sampler.Read(true);
                    }
                }
                catch (Exception) { }
                finally { Interlocked.Exchange(ref sampling, 0); }
                if (view != null) Dispatcher.UIThread.Post(delegate { Take(view); });
            });
        }

        internal void Take(ResourceView view)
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
            if (Window != null) Window.Changed();
        }

        private static int BarPixels(float percent) { return (int)Math.Round(percent * 36 / 100); }

        public override bool Moving(double now)
        {
            if (pending.Count > 0) return true;
            if (anim != null && anim.Moving(now)) return true;
            return Window != null && Window.Portrait.Moving(now);
        }

        public override float AmbientFps(double now) { return Window == null ? 0 : Window.Portrait.AmbientFps(now); }

        public override bool Key(Keys key)
        {
            if (key == Keys.Enter) return (Window == null || Window.Ui.Focus != PointsKey) && OpenPicked();
            int dx = key == Keys.Left ? -1 : key == Keys.Right ? 1 : 0, dy = key == Keys.Up ? -1 : key == Keys.Down ? 1 : 0;
            if (dx == 0 && dy == 0) return false;
            List<GlassTool> list = Order(All, chip, sort, recent);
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
            if (tool == null || Capri == null) return false;
            Open(tool);
            return true;
        }

        internal void Open(GlassTool tool)
        {
            recent = Remember(recent, tool.Id);
            Act(tool.Id);
        }

        private void Act(string verb)
        {
            MainframeGlass window = Window;
            if (window == null || window.Capri == null) return;
            Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { Run(window, verb); }); });
        }

        private static void Run(MainframeGlass window, string verb)
        {
            Pet capri = window.Capri;
            switch (verb)
            {
                case "computer":
                    if (!capri.HerComputerOn) capri.ToggleHerComputer();
                    capri.OpenHerComputer();
                    break;
                case "weather": GoSettings(window, "weather"); break;
                case "doomscroll": GoSettings(window, "doomscroll"); break;
                case "games": window.OpenMenu(capri.GlassGamesMenu()); break;
                case "music": capri.PlayMyMusic(); break;
                case "clips": GoSettings(window, "clips"); break;
                case "rules": capri.OpenSys(); break;
                case "commands": capri.OpenCommands(); break;
                case "gifs": GoSettings(window, "gifs"); break;
                case "setup": GoSettings(window, "setup"); break;
                case "motion": window.ToggleMotion(); break;
                case "editor": capri.OpenFiles(0); break;
                case "workspace": capri.GlassOpenWorkspace(); break;
                case "maker": capri.GlassModel.ChooseCharacter(); break;
                case "websites": capri.GlassModel.OpenWebsites(); break;
                case "litechoices": capri.GlassModel.OpenLiteFeatures(); break;
                case "room": capri.GlassCallToggle(3); break;
                case "pad": window.OpenPad(); break;
                case "blocks": capri.OpenBlockPlacer(); break;
                case "callmode": capri.PressCallMode(); break;
                case "extras": capri.GlassModel.ShowExtras(); break;
                case "mixer": capri.GlassModel.OpenMix(); break;
                case "discord": capri.GlassModel.OpenDiscordBot(); break;
                case "modrules": capri.GlassBrowse("modrules"); break;
                case "memories": window.OpenSheet("memory"); break;
                case "resources": window.OpenSheet("resources"); break;
                case "spend": window.OpenSheet("spend"); break;
                case "security": window.OpenSheet("security"); break;
                case "layers": window.OpenSheet("layers"); break;
                case "report": capri.GlassBrowse("report"); break;
                case "privacy": capri.GlassModel.OpenPrivacySheet(); break;
                case "join": capri.GlassBrowse("join"); break;
                case "support": capri.GlassBrowse("support"); break;
                case "errors": capri.CopyErrors(); break;
                case "folder": capri.GlassOpenFolder(); break;
                case "move": window.OpenMenu(capri.GlassMoveMenu()); break;
                case "size": window.OpenMenu(capri.GlassSizeMenu()); break;
                case "hide": capri.GlassToggleHidden(); break;
                case "bring": capri.Bring(); break;
                case "ride": capri.GlassToggleRide(); break;
                case "holo": capri.GlassToggleHologram(); break;
                case "update": capri.MainframeUpdateCheck(); break;
                case "help":
                    if (SettingsAt != null) SettingsAt(window, "help");
                    else capri.GlassBrowse("help");
                    break;
                case "quit": capri.Quit(); break;
            }
            window.Changed();
        }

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
            if (now - lastHello < 4000 || Window == null) return;
            lastHello = now;
            Window.Say(hellos[(int)(Math.Abs(now) / 1000) % hellos.Length]);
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
            if (Window == null || Window.Capri == null) return;
            Window.BindPortrait();
            anim = ui.Anim;
            if (pending.Count > 0)
            {
                foreach (KeyValuePair<string, double> start in pending) anim.Play(start.Key, start.Value);
                pending.Clear();
            }
            GlassCanvas g = ui.G;
            List<GlassTool> shown = Order(All, chip, sort, recent);
            GlassTool current = All.FirstOrDefault(t => t.Id == picked) ?? All[0];
            if (wantFocus != null) { ui.Focus = wantFocus; wantFocus = null; }
            DrawCard(ui, g, now);
            DrawUsing(ui, g, now);
            DrawHeader(ui, g, shown, now);
            DrawChips(ui, now);
            DrawGrid(ui, g, shown, now);
            DrawStrip(ui, g, current, now);
            DrawKofi(ui, g, now);
            DrawFooter(ui, g, now);
        }

        private void DrawCard(GlassUi ui, GlassCanvas g, double now)
        {
            Pet capri = Window.Capri;
            ui.BeginRise(In, 0, dir, GlassMoves.RiseX);
            PointsShop shop = capri.Points;
            bool gold = shop != null && shop.GoldFrame;
            string title = shop == null ? null : shop.Title;
            ui.Card(new RectangleF(0, 0, 438, 162.4f), gold ? (Color?)GlassUi.Gold : null);
            RectangleF pic = new RectangleF(10, 10, 100, 110);
            GlassCapri face = Window.Portrait;
            face.Hover(ui.Mouse, pic, now);
            face.Draw(g, pic, GlassCapriCrop.Card, null, now);
            if (ui.Hit("home.pic", pic))
            {
                face.Click(now);
                Hello(now);
            }
            ui.Label("CAPRI", GlassText.Cm, red, new RectangleF(124, 12, 56, 16), GlassAlign.Left);
            if (title != null)
            {
                bool legend = title == "LEGEND";
                float width = g.Measure(title, badgeFont, 180, 1).Width + 12;
                RectangleF badge = new RectangleF(183, 11, width, 18);
                g.Inset(badge, legend ? Color.FromArgb(179, 244, 214, 70) : Color.FromArgb(153, 255, 95, 88), 1);
                g.Text(title, badgeFont, legend ? GlassUi.Gold : valInk, new RectangleF(badge.X, 15, badge.Width, 10), GlassAlign.Center, 1, false);
            }
            string balance = Window.PointsText(shop, now);
            PointsMoment moment = Window.PointsLand;
            RectangleF points = new RectangleF(291, 9, 137, 25);
            bool active = shop != null && shop.MaxActive, ready = shop != null && shop.MaxReady, unseen = Window.MaxUnseen;
            homeCoinX = points.Right - GlassPoints.PillWidth(g, balance, true, false) - 12 - 15;
            if (GlassPoints.Pill(ui, PointsKey, points, balance, true, ready, moment, active)) Window.ShowPoints();
            GlassPoints.NoteRow(ui, "home.bar", shop, 124, 428, 42, !unseen, Window.MaxPulse(now), Window.PointsShown(shop, now));
            Cell(g, "BRAIN", capri.GlassHomeBrain, 124, 48, true);
            Cell(g, "VOICE", capri.GlassHomeVoice, 282, 48, true);
            Cell(g, "HEARING", capri.GlassHomeHearing, 124, 79, false);
            Cell(g, "SECURITY", capri.GlassHomeSecurity, 282, 79, false);
            g.Text("Motion:", dimFont, dimInk, new RectangleF(124, 109.1f, 58, 15.5f), GlassAlign.Left, 1, true);
            if (ui.Button("home.motion", new RectangleF(184, 104.9f, 86, 24), MotionName, GlassButton.KSmall))
            {
                face.Click(now);
                Act("motion");
            }
            g.Text("Set once:", dimFont, dimInk, new RectangleF(282, 109.1f, 68, 15.5f), GlassAlign.Left, 1, true);
            float setupW = ui.ButtonFit("SETUP", GlassButton.KSmall) + 12;
            RectangleF setup = new RectangleF(428 - setupW, 104.9f, setupW, 24);
            if (ui.Button("home.setup", setup, "SETUP >", GlassButton.KSmall))
            {
                face.Click(now);
                ui.PageSound();
                Act("setup");
            }
            if (shop != null && shop.Note != null) ui.Label(shop.Note.ToUpperInvariant(), GlassText.Adv, GlassUi.Red, new RectangleF(0, 163, 438, 9), GlassAlign.Right);
            ui.EndRise();
        }

        internal void DrawOver(GlassCanvas g, double now)
        {
            PointsShop shop = Capri == null ? null : Capri.Points;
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

        private void DrawUsing(GlassUi ui, GlassCanvas g, double now)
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
            if (open) Act("resources");
        }

        private void DrawHeader(GlassUi ui, GlassCanvas g, List<GlassTool> shown, double now)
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
            DrawPad(ui);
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

        private void DrawPad(GlassUi ui)
        {
            Action<MainframeGlass> pad = PadAt;
            if (pad == null) return;
            if (ui.KTone("home.pad", new RectangleF(118, 174.4f, 108, 26), "NEONI PAD ›", 1)) pad(Window);
        }

        private void DrawChips(GlassUi ui, double now)
        {
            ui.BeginRise(In, 2, dir, GlassMoves.RiseX);
            string[] icons = { "apps", "computer", "games", "code", "gifs" };
            string[] names = { "ALL", "DO", "PLAY", "MAKE", "HER" };
            GlassHue?[] chipHues = { null, GlassHue.Cyan, GlassHue.Gold, GlassHue.Blue, GlassHue.Pink };
            for (int i = 0; i < 5; i++)
            {
                RectangleF box = new RectangleF(i * 77, 210.4f, 70, 46);
                if (ui.Chip("home.chip." + i, box, icons[i], names[i], CountOf(All, i), chip == i, chipHues[i])) SetChip(i, now);
            }
            ui.ChipRing("home.chips", new RectangleF(chip * 77, 210.4f, 70, 46));
            ui.EndRise();
        }

        private void DrawGrid(GlassUi ui, GlassCanvas g, List<GlassTool> shown, double now)
        {
            int rows = (shown.Count + 3) / 4;
            bool scroll = shown.Count > 8;
            float inset = scroll ? 6 : 0;
            float tileW = scroll ? 99.5f : 102f;
            float tileStep = scroll ? 109.5f : 112f;
            if (scroll)
            {
                ui.BeginScroll("home.scroll", new RectangleF(-6, 260.4f, 444, 246f), rows * 102 - 10 + 12);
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

        private void DrawStrip(GlassUi ui, GlassCanvas g, GlassTool tool, double now)
        {
            ui.BeginRise(In, 4, dir, GlassMoves.RiseX);
            RectangleF strip = new RectangleF(0, 514.4f, 438, 71.2f);
            GlassPath shape = GlassPath.CutTopLeft(strip, 10);
            g.Fill(shape, stripBed, strip);
            g.Fill(GlassPath.RimTopLeft(strip, 10, 1), Color.FromArgb(140, 255, 95, 88));
            Color hue = hueColours[tool.Cat];
            RectangleF ib = new RectangleF(12, 529, 42, 42);
            RectangleF glyph = new RectangleF(20, 537, 26, 26);
            float pt = Reduced ? Progress(Pop, 0, GlassMoves.ReducedInMs, now) : Full ? Progress(Pop, 0, GlassMoves.PopMs, now) : 1;
            g.Save();
            if (pt < 1 && Full) g.ScaleAt(GlassMoves.Pop(pt), GlassMoves.Pop(pt), 33, 550);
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
                g.PushClip(Full ? new RectangleF(66, 522.4f, 259 * GlassMoves.Type(tt), 55) : new RectangleF(66, 522.4f, 259, 55));
                g.PushOpacity(Full ? GlassMoves.Flick(tt) : GlassMoves.FadeIn(tt));
                Info(g, tool, hue);
                g.Pop();
                g.Pop();
            }
            else Info(g, tool, hue);
            if (ui.Button("home.open", new RectangleF(337, 533, 91, 34), "OPEN", GlassButton.CtaSmall, "F", true)) Open(tool);
            ui.EndRise();
        }

        private static void Info(GlassCanvas g, GlassTool tool, Color hue)
        {
            float nw = g.Measure(tool.Name, nameFont, 400, 1).Width;
            g.Text(tool.Name, nameFont, red, new RectangleF(66, 522.4f, nw + 6, 21), GlassAlign.Left, 1, false);
            g.Text("TOOL · " + Cats[tool.Cat], typeFont, hue, new RectangleF(66 + nw + 8, 529.4f, 120, 11), GlassAlign.Left, 1, false);
            g.Text(tool.Caption, capFont, ink, new RectangleF(66, 546.4f, 259, 31.2f), GlassAlign.Left, 2, true);
        }

        private void DrawKofi(GlassUi ui, GlassCanvas g, double now)
        {
            ui.BeginRise(In, 5, dir, GlassMoves.RiseX);
            RectangleF box = new RectangleF(0, 592.6f, 438, 44f);
            bool click = ui.Hit("home.kofi", box);
            bool hot = ui.IsHot("home.kofi");
            Color fill = ui.Anim.Value("home.kofi.f", hot ? kofiTintHot : kofiTint, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, now);
            Color rim = ui.Anim.Value("home.kofi.r", hot ? GlassUi.Gold : kofiRim, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, now);
            g.Fill(GlassPath.CutBottomRight(box, 10), fill);
            g.Fill(GlassPath.RimBottomRight(box, 10, 1), rim);
            RectangleF badge = new RectangleF(10, box.Y + 9, 26, 26);
            g.Fill(badge, Color.FromArgb(40, 244, 214, 70));
            g.Inset(badge, Color.FromArgb(140, 244, 214, 70), 1);
            GlassPath heart = kofiHeart.Placed(15f / 24f, badge.X + 5.5f, badge.Y + 5.5f);
            g.Blur(heart, Color.FromArgb(95, 244, 214, 70), 2.5f);
            g.Fill(heart, GlassUi.Gold);
            g.Text("KEEP CAPRI & FREE MAX ONLINE", kofiTitleFont, GlassUi.Gold, new RectangleF(46, box.Y + 7.5f, 283, 14.5f), GlassAlign.Left, 1, false);
            g.Text("ko-fi.com/lachysdev · optional support", kofiSubFont, kofiSubInk, new RectangleF(46, box.Y + 23.5f, 283, 13f), GlassAlign.Left, 1, true);
            RectangleF cta = new RectangleF(337, box.Y + 7, 91, 30);
            Color ctaFill = ui.Anim.Value("home.kofi.c", hot ? kofiGoldHot : GlassUi.Gold, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, now);
            ui.PressBegin("home.kofi", cta, GlassMoves.WidePunch);
            g.Fill(GlassPath.CutBottomRight(cta, 8), ctaFill);
            g.Text("KO-FI ›", kofiCtaFont, kofiCtaInk, new RectangleF(cta.X, cta.Y + (cta.Height - kofiCtaFont.Line) / 2, cta.Width - 2, kofiCtaFont.Line), GlassAlign.Center, 1, false);
            ui.PressEnd();
            ui.FocusRing("home.kofi", box);
            ui.EndRise();
            if (click) Act("support");
        }

        private static void Lit(GlassCanvas g, RectangleF box)
        {
            g.Fill(GlassPath.CutBottomRight(box, 7), Color.FromArgb(20, cyan));
            g.Fill(GlassPath.RimBottomRight(box, 7, 1), cyan);
        }

        private void DrawFooter(GlassUi ui, GlassCanvas g, double now)
        {
            Pet capri = Window.Capri;
            ui.BeginRise(In, 6, dir, GlassMoves.RiseX);
            g.Fill(new RectangleF(0, 644.6f, 438, 1), Color.FromArgb(178, 232, 66, 70));
            g.Text("CAPRI", secFont, lblRed, new RectangleF(0, 662.1f, 50, 11), GlassAlign.Left, 1, false);
            string hide = capri.Away ? "SHOW" : "HIDE";
            string[] labels = { hide, "BRING HERE", "RIDE CURSOR", "HOLOGRAM" };
            string[] ids = { "home.hide", "home.bring", "home.ride", "home.holo" };
            string[] verbs = { "hide", "bring", "ride", "holo" };
            bool[] lit = { false, false, capri.GlassRiding, capri.GlassHologram };
            float x = 55.8f;
            for (int i = 0; i < 4; i++)
            {
                bool holo = i == 3;
                float w = ui.ButtonFit(labels[i], GlassButton.KSmall, holo);
                RectangleF box = new RectangleF(x, 655.6f, w, 24);
                if (holo ? ui.DotButton(ids[i], box, labels[i], lit[i]) : ui.Button(ids[i], box, labels[i], GlassButton.KSmall)) Act(verbs[i]);
                if (lit[i] && !holo) Lit(g, box);
                x += w + 8;
            }
            string[] links = { "Support", "Check for updates", "Help" };
            string[] linkIds = { "home.support", "home.update", "home.help" };
            string[] linkVerbs = { "support", "update", "help" };
            x = 0;
            for (int i = 0; i < links.Length; i++)
            {
                float w = links[i].Length * 6.485f;
                if (ui.Button(linkIds[i], new RectangleF(x, 689.6f, w, 14.4f), links[i], GlassButton.Link)) Act(linkVerbs[i]);
                x += w + 16;
            }
            float qw = "Quit Capri".Length * 6.485f;
            if (ui.Button("home.quit", new RectangleF(438 - qw, 689.6f, qw, 14.4f), "Quit Capri", GlassButton.Link)) Act("quit");
            ui.EndRise();
        }
    }
}
