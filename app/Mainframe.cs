using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mainframe : Form, IMessageFilter, LookWindow
    {
        // Her Mainframe's own look, after Cyberpunk 2077's settings screen (Lachy, 30 Oct): near black with a wine glow at the
        // top, sections on dark bands under a teal rule, setting names in red, values in cyan, and boxes with a dark red rim and
        // clipped corners. The colours come from Neon, which her menus, type box, bubble, music player, installer and notices
        // share too.
        private static Color Ground { get { return Neon.Ground; } }
        private static Color Glow { get { return Neon.Glow; } }
        private static Color Band { get { return Neon.Band; } }
        private static Color Rule { get { return Neon.Rule; } }
        private static Color Rose { get { return Neon.Rose; } }
        private static Color White { get { return Neon.White; } }
        private static Color Faint { get { return Neon.Faint; } }
        private static Color Field { get { return Neon.Field; } }
        private static Color Hover { get { return Neon.Hover; } }
        private static Color Pressed { get { return Neon.Pressed; } }
        private static Color Border { get { return Neon.Border; } }
        private static Color Hot { get { return Neon.Hot; } }
        private static Color Cyan { get { return Neon.Cyan; } }
        private static Color Deep { get { return Neon.Deep; } }
        private static Color DeepEdge { get { return Neon.DeepEdge; } }
        private static Color OnInk { get { return Neon.OnInk; } }
        private static Color Dash { get { return Neon.Dash; } }
        private static Color Lit { get { return Neon.Lit; } }
        private static Color Brim { get { return Neon.Brim; } }
        private static Color Well { get { return Neon.Well; } }
        private static Color WellEdge { get { return Neon.WellEdge; } }
        // Bahnschrift, Windows' own DIN-style face, in its semi-condensed cuts and the condensed bold of her title. Windows
        // before 10's 2017 update doesn't have it, so there she keeps her Share Tech Mono.
        private static readonly FontFamily Plain = Family("Bahnschrift SemiCondensed");
        private static readonly FontFamily Heavy = Family("Bahnschrift SemiBold SemiConden");
        private static readonly FontFamily Narrow = Family("Bahnschrift SemiBold Condensed");
        private const int Wide = 380;
        private const int Tall = 794;
        private static readonly int DiscordBotRow = DiscordCompanion.Included ? 30 : 0;
        private static readonly int[] Gaps = { 10, 15, 30, 60, 90, 120, 180, 300, 600 };
        private static readonly string[] GapNames = { "Off", "10 s", "15 s", "30 s", "1 min", "1.5 min", "2 min", "3 min", "5 min", "10 min" };
        private const int SetupHeight = 118;
        // The left column is the taller one, and CLIPS' note at its foot sets this, with HER COMPUTER under Doomscroll guard, then SHARD and SCANNER.
        private const int PageTall = 2320 + ShardTall + ScannerTall;
        // Settings scrolls at this height rather than filling a tall screen (Lachy, 31 Oct).
        private const int MostView = 820;
        // Settings opens a second column to the right, so every setting shows at once.
        private const int Column = 380;
        private const int Far = 30000;
        // Her voice's pitch in semitones, and her speed.
        private static readonly string[] PitchNames = { "-6", "-5", "-4", "-3", "-2", "-1", "Normal", "+1", "+2", "+3", "+4", "+5", "+6" };
        private static readonly int[] Paces = { 70, 80, 90, 100, 110, 120, 130, 140, 150 };
        private static readonly string[] PaceNames = { "0.7x", "0.8x", "0.9x", "Normal", "1.1x", "1.2x", "1.3x", "1.4x", "1.5x" };
        // Her robot and glitch, with small steps at the subtle end.
        private static readonly int[] Amounts = { 0, 5, 10, 15, 20, 30, 40, 50, 60, 70, 80, 90, 100 };
        private static readonly string[] AmountNames = { "Off", "5%", "10%", "15%", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%" };
        private static readonly int[] Volumes = { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 125, 150 };
        private static readonly string[] VolumeNames = { "10%", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%", "125%", "150%" };
        private static readonly string[] MicLevels = { "50%", "60%", "70%", "80%", "90%", "100%", "110%", "120%", "130%", "140%", "150%", "160%", "170%", "180%", "190%", "200%" };
        private static readonly int[] SizeSteps = { 140, 170, 200, 240, 280, 320, 380, 440, 500, 560 };
        private static readonly string[] SizeNames = { "Tiny", "Small", "Small+", "Medium", "Medium+", "Large", "Large+", "Huge", "Huge+", "Giant" };
        private static readonly int[] Sleeps = { 0, 60, 120, 300, 600, 1800 };
        private static readonly string[] SleepNames = { "Never", "1 min", "2 min", "5 min", "10 min", "30 min" };
        private static readonly string[] PopNames = { "Rarely", "Sometimes", "Often" };
        private static readonly string[] SaverNames = { "Off", "In games", "Always" };
        private static readonly string[] BubbleNames = { "Quick", "Normal", "Long" };
        private static readonly string[] SoundNames = { "Off", "10%", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%" };
        private static readonly string[] WanderNames = { "Off", "Rarely", "Sometimes", "Often", "Restless" };
        private static readonly string[] Lengths = { "Short", "Medium", "Long" };
        private static readonly int[] Recalls = { 8, 16, 32 };
        private static readonly string[] ReplyNames = { "Short", "Medium", "Long", "No limit" };
        private const int VoiceHeight = 392;
        // While her free voice or ears download, a row with the brain setup's dotted bar opens here and pushes the rest down.
        private const int InstallAt = 535;
        private const int InstallRow = 40;
        // CLOUD VOICE's row: its service, then ElevenLabs' key or the other service's panel. Unless ElevenLabs is picked with a
        // key saved, one row under it folds away and the rest moves up; under the other rows, this one folds away instead.
        private const int KeyAt = 310;
        private const int KeyFold = 36;
        private const int HearingFixAt = 474;
        private const int HearingFixRow = 35;
        private int hearingFold;
        private float voiceFilled = -1;
        private readonly Label installNote;
        private readonly Companion capri;
        private readonly Label brainName;
        private readonly Label brainNote;
        private readonly Key models;
        private readonly ContextMenuStrip modelMenu;
        private readonly Key refresh;
        private readonly Label brainKind;
        private readonly Key changeBrain;
        private BrainSheet brainSheet;
        private readonly Label[] steps = new Label[3];
        private readonly string[] stepText = new string[3];
        private readonly Key setup;
        private readonly Label hint;
        private bool noAi;
        internal bool NoAiRowShown = true;
        private int tier;
        private Cloud shownCloud;
        private bool shownServer;
        private string shownPlan;
        private readonly Entry nickname;
        private readonly Key showHide;
        private readonly Key perch;
        private readonly Slider sizeSlider;
        private readonly Readout sizeName;
        private readonly Toggle checkIns;
        private readonly Toggle onTop;
        private readonly Toggle headPats;
        private readonly Slider patStroke;
        private readonly Toggle upsetChaos;
        private readonly Toggle hologram;
        private readonly Toggle legacyStand;
        private readonly Toggle jealousAIs;
        private readonly Key jealousApps;
        private readonly Label jealousNote;
        private readonly ContextMenuStrip jealousMenu;
        private readonly Toggle startup;
        private readonly Toggle discordSwitch;
        private readonly Key security;
        private readonly Key talkKeys;
        private readonly Key muteKeys;
        private readonly Key typeKeys;
        private readonly Key hideKeys;
        private readonly Key quietKeys;
        private readonly Key pushKeys;
        private readonly Key gameKeys;
        private readonly Key frameKeys;
        private readonly Key scanKeys;
        private readonly Key confirmKeys;
        private readonly Key cancelKeys;
        private readonly Key clearKeys;
        // The keys pressed so far while one of her keys is being picked: -1 until a real key comes, then its modifiers.
        private int pendingMods = -1;
        private int pendingVk;
        private int heldMods;
        private readonly Key screens;
        private readonly ContextMenuStrip screenMenu;
        private readonly Toggle caughtUp;
        private readonly Toggle followUps;
        private readonly Key huskMode;
        private readonly ContextMenuStrip huskMenu;
        private readonly Key thinkingLevel;
        private readonly ContextMenuStrip thinkingMenu;
        private readonly Key thinkingExtra;
        private ThinkingSheet thinkingSheet;
        private readonly Slider watchMemory;
        private readonly Readout watchMemoryName;
        private static readonly int[] WatchLines = { 8, 16, 24, 48, 96 };
        private static readonly string[] WatchLineNames = { "8 lines", "16 lines", "24 lines", "48 lines", "96 lines" };
        private readonly Toggle stayOnModel;
        private readonly ToolStripMenuItem huskVerbosityItem;
        private readonly ToolStripSeparator huskVerbosityBar;
        private readonly Toggle sitOnWindows;
        private readonly Toggle remembering;
        private Key clipsFolder;
        private Key clipChoose;
        private Label clipPath;
        private Head clipHead;
        private Slider clipLength, clipRate, clipSize, clipBits;
        private readonly Slider exploreAfter, fullScreen;
        private readonly Readout exploreAfterName, fullScreenName;
        private static readonly int[] AwayTimes = { 60, 120, 300, 600, 900, 1800 };
        private static readonly string[] AwayNames = { "Off", "1 min", "2 min", "5 min", "10 min", "15 min", "30 min" };
        private static readonly string[] FullScreenNames = { "Stay", "Keep player", "Hide her", "Player only" };
        private readonly Toggle[] careToggles = new Toggle[7];
        private readonly Key[] careTimes = new Key[7];
        private readonly Key careEdit;
        private readonly ContextMenuStrip careMenu;
        private readonly Toggle liveReactions;
        private readonly Toggle clipGames;
        private readonly Toggle clipMoments;
        private readonly Toggle fastHands;
        private readonly Label voiceHead;
        // OFF, PREBUILT LOCAL (her own voices), CUSTOM LOCAL (a voice model they set up on their PC) and CLOUD VOICE.
        private readonly Rung[] voiceRungs = new Rung[4];
        private int voiceRow = 1;
        private bool off;
        private bool eleven;
        private bool wantEleven;
        // Fish Audio or OpenAI, picked under CLOUD VOICE before it's set up: the row and its menu stay up until another row is picked.
        private string wantCloud;
        private const string Eleven = Companion.ElevenLabs;
        // Fish Audio comes first: its free tier needs no credits.
        private static readonly string[] Clouds = { "Fish Audio", Eleven, "OpenAI" };
        private string cloudName = Clouds[0];
        private readonly Key cloudPick;
        private readonly ContextMenuStrip cloudMenu;
        private readonly Key cloudVoice;
        private readonly Key customVoice;
        private readonly Key setUpModel;
        private int arrangedFold = -1;
        private readonly Key freeVoices;
        private readonly ContextMenuStrip freeMenu;
        private readonly Key freeSetup;
        private bool freeReady;
        private bool yoursShown;
        private ServerSheet sheet;
        private SecuritySheet guard;
        private ExtrasSheet extras;
        private LayersSheet layered;
        private Key layersKey;
        private Key personalityKey;
        private ContextMenuStrip personalityMenu;
        private Label styleNote;
        private readonly Slider gap;
        private readonly Readout gapName;
        private readonly Entry keyEntry;
        private readonly Key connect;
        private readonly Entry voiceEntry;
        private readonly ContextMenuStrip voiceMenu;
        private readonly Key speechModels;
        private readonly ContextMenuStrip speechModelMenu;
        private readonly Label voiceNote;
        private readonly Label hearingNote;
        private readonly Key[] hearingFixes = new Key[2];
        private HearingAction[] hearingActions = new HearingAction[0];
        private readonly Key hearingChoice;
        private readonly ContextMenuStrip hearingMenu;
        private bool speechFix;
        // The language whose voice clicking VOICE's note gets, while it offers one.
        private string voiceOffer;
        private readonly Label keysNote;
        private readonly Label blackwallNote;
        private readonly Label updateNote;
        private readonly Key keyHelp;
        private readonly Label shortcut;
        private bool shortcutReady;
        private bool muteReady = true;
        private int capturing;
        private string talkName = "Ctrl + Alt + V";
        private string muteName = "Ctrl + Alt + N";
        private string typeName = "Ctrl + Alt + T";
        private string hideName = "Ctrl + Alt + H";
        private string quietName = "Ctrl + Alt + P";
        private string pushName = "not set";
        private string gameName = "Ctrl + Alt + G";
        private bool typeReady = true;
        private bool hideReady = true;
        private bool quietReady = true;
        private bool gameReady = true;
        private string frameName = "Ctrl + Alt + M";
        private bool frameReady = true;
        private string scanName = Scanner.KeyWords;
        private bool scanReady = true;
        private readonly Label muteShortcut;
        private readonly Key mics;
        private readonly Key micTest;
        private readonly ContextMenuStrip micMenu;
        private readonly Key speakers;
        private readonly ContextMenuStrip speakerMenu;
        private bool keySaved;
        internal const string NvidiaNote = "NVIDIA's free API is often slow, especially at busy times.";
        private readonly List<KeyValuePair<Control, int>> lower = new List<KeyValuePair<Control, int>>();
        private string[] lastInstalled;
        private List<Cloud> lastServers = new List<Cloud>();
        private Pick lastLocal;
        private float filled;
        private bool expanded = true;
        private bool loaded;
        private bool syncing;
        internal bool Quitting;
        private readonly Key more;
        private readonly Key minimize;
        private readonly Key close;
        private readonly Label build;
        private readonly List<KeyValuePair<Control, int>> mainLeft = new List<KeyValuePair<Control, int>>();
        private readonly List<KeyValuePair<Control, int>> pageLeft = new List<KeyValuePair<Control, int>>();
        private readonly Dictionary<Control, bool> stops = new Dictionary<Control, bool>();
        private bool paged;
        // On a screen too short for Settings, the whole page, header too, scrolls a row per turn of the wheel.
        private const int ScrollRow = 36;
        private readonly List<Control> scrolled = new List<Control>();
        private readonly Dictionary<Control, int> tops = new Dictionary<Control, int>();
        private int pageView = PageTall;
        private int pageScroll;
        // Settings opens simple: the rows most people never need are hidden and the gaps closed, and Advanced Settings brings
        // them back. These are stretches of each column as built, by Top.
        // Simple Settings keeps Her voice in your mic's rows, between Call mode and MOVES.
        private static readonly int[][] FoldedLeft = { new[] { 260, 372 }, new[] { 672, 1205 } };
        // Power saver's and Music app's rows stay in Simple Settings, so the right column's last band starts two rows lower, at In full screen.
        // SOUNDS, under HABITS, stays in Simple Settings too, so that band ends above it.
        private static readonly int[][] FoldedRight = { new[] { 138, 418 }, new[] { 446, 474 }, new[] { 876, 1314 }, new[] { 1566, 1622 } };
        private readonly Dictionary<Control, int> built = new Dictionary<Control, int>();
        private bool simple;
        private Key advancedKey;
        private int PageNow { get { return simple ? SimpleTall : PageTall; } }
        // The same for Simple Settings, with its hidden rows taken out.
        private const int SimpleTall = 1582 + ShardTall + ScannerTall;
        private int wheel;
        // A wheel turn glides the page to where it's headed over a few frames, instead of jumping a row at a time (Lachy, 3 Nov).
        private const double GlideMs = 140;
        private readonly Timer glide = new Timer { Interval = 10 };
        private readonly System.Diagnostics.Stopwatch glideClock = new System.Diagnostics.Stopwatch();
        private int glideFrom, glideTo;
        // Support's heart beats twice every 7 seconds while her main page shows, and its rim lights with it (Lachy, 4 Nov).
        // It holds still with her moves off.
        private const double BeatMs = 7000;
        private readonly Timer heartbeat = new Timer { Interval = 33 };
        private readonly System.Diagnostics.Stopwatch beatClock = System.Diagnostics.Stopwatch.StartNew();
        private Key support;
        private readonly Rim topRim = new Rim();
        private readonly Rim bottomRim = new Rim();
        // Smoke tests pretend the screen's working area is this many px tall, before scaling; 0 uses the real one.
        internal int ShortScreen;
        // Smoke tests pretend her screen's working area is this, in px; empty uses the real one. Her main page only fits
        // GitHub's small virtual screen when a check sets this, so every other check there sees it whole, as before.
        internal Rectangle TestScreen;
        // Her main page and its header, which scroll together on a screen too short for it, as Settings does.
        private readonly List<Control> mainScrolled = new List<Control>();
        private readonly Key languages;
        private readonly ContextMenuStrip languageMenu;
        private ToolStripMenuItem languageCurrent;
        private Font languageFont;
        private readonly Key answers;
        private readonly ContextMenuStrip answerMenu;
        private Font answerFont;
        private readonly Slider volume;
        private readonly Readout volumeName;
        private readonly Slider pitchSlider;
        private readonly Readout pitchName;
        private readonly Slider paceSlider;
        private readonly Readout paceName;
        private readonly Slider robotSlider;
        private readonly Readout robotName;
        private readonly Slider glitchSlider;
        private readonly Readout glitchName;
        private readonly Slider sleepAfter;
        private readonly Slider bubble;
        private readonly Readout bubbleName;
        private readonly Slider comments;
        private readonly Readout commentsName;
        private readonly Slider gameSoundLevel;
        private readonly Readout gameSoundLevelName;
        internal static readonly string[] SensitivityNames = { "Off", "10%", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%" };
        private readonly Toggle intro;
        private readonly Key introPick;
        private readonly Toggle listenCapri;
        // Her voice in your mic (F66): the switch, the line saying to pick CABLE Output, and a line under it that says when it
        // needs VB-CABLE, beside a button to VB-CABLE's page, or what's wrong while it's on. They sit under Listen for Capri.
        private readonly Toggle voiceInMic;
        private readonly Label voiceInMicNote;
        private readonly Label voiceInMicState;
        private readonly Key cableKey;
        // Its Input and Output (Lachy, 3 Nov: "we need to be able to change the input and output for the mixer"), and How to,
        // which opens its setup steps: "make it clear how to set it up too".
        private readonly Key mixInput, mixOutput, mixHow;
        private readonly Slider micLoudness;
        private readonly Label micLoudnessName;
        private readonly ContextMenuStrip mixInputMenu, mixOutputMenu;
        private MixSheet mixSheet;
        private readonly Toggle callMode;
        // The call app menu moved to her call panel (Lachy, 6 Nov), so her voice in your mic sits right under Call mode.
        private const int MixAt = 450;
        private const int MixRows = 212;
        private readonly Toggle miniPlayer;
        private readonly Readout sleepName;
        private readonly Slider wander;
        private readonly Readout wanderName;
        private readonly Slider pops;
        private readonly Readout popsName;
        private readonly Key popTimes, gameNotes, miniGames;
        private ContextMenuStrip miniMenu;   // kept like the other menus; disposing it in its own Closed crashed WinForms
        private readonly Key notesKey, memoriesKey, filesKey;
        internal void PressFiles() { InvokeOnClick(filesKey, EventArgs.Empty); }
        private readonly Toggle dance;
        private readonly Slider replies;
        private readonly Readout repliesName;
        private readonly Slider recall;
        private readonly Readout recallName;
        private readonly Entry custom;
        private readonly Entry localAddress;
        private readonly Label customNote;
        private readonly Slider powerSaver;
        private readonly Readout powerSaverName;
        private readonly Slider musicApp;
        private readonly Readout musicAppName;
        private readonly Toggle liteMode;
        private readonly Key whySlow;
        // Her Mainframe size: Auto, or 100% to 200% of the screen's own scale.
        private static readonly int[] FrameSizes = { 0, 100, 125, 150, 175, 200 };
        private static readonly string[] FrameSizeNames = { "Auto", "100%", "125%", "150%", "175%", "200%" };
        private readonly Slider frameSize;
        private readonly Slider frameColours;
        private readonly Toggle newMainframe;
        private readonly Readout frameSizeName;
        // Settings' rows: a setting's name from x 28 and its value's box from x 184 to 356, 22 px tall on a 28 px row.
        private const int Row = 28;
        private const int ValueAt = 184;
        private const int ValueWide = 172;

        internal Mainframe(Companion owner, Icon icon, string version)
        {
            glide.Tick += delegate { if (pumpToken == null) Glide(); };
            WireSlide();
            heartbeat.Tick += delegate { Heartbeat(); };
            VisibleChanged += delegate { heartbeat.Enabled = Visible; };
            capri = owner;
            Text = "Capri Mainframe";
            Icon = icon;
            ShowInTaskbar = true;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = Type(9.5f);
            BackColor = Ground;
            ForeColor = White;
            DoubleBuffered = true;
            ClientSize = new Size(Wide, Tall + SetupHeight + KeyRow);
            Font small = Look.Mono(8.5f, FontStyle.Regular, GraphicsUnit.Point);
            Caption("MAINFRAME", 24, 15, Display(16f), Rose);
            minimize = Make("", 300, 20, 26, 22, delegate { WindowState = FormWindowState.Minimized; });
            minimize.Glyph = 1;
            minimize.AccessibleName = "Minimize";
            close = Make("", 330, 20, 26, 22, delegate { Close(); });
            close.Glyph = 2;
            close.AccessibleName = "Close";
            more = Make("Settings", 146, 20, 84, 22, delegate { if (modded) ShowMods(false); else ShowSettings(!paged); });
            more.Accent = Cyan;
            more.Loud = true;
            // Mods sits right beside Settings in her title bar (Lachy, 4 Nov: "I like mods better next to settings").
            modsKey = Make("Mods", 234, 20, 56, 22, delegate { ShowMods(!modded); });
            int header = Controls.Count;
            for (int i = 0; i < header; i++) Scrolls(Controls[i]);
            Section("BRAIN >", 0, 58);
            MakeWorkspaceKey();
            brainName = Caption("", 28, 79, Type(11f, true), White);
            brainName.AutoSize = false;
            brainName.AutoEllipsis = true;
            brainName.Size = new Size(178, 20);
            brainKind = Caption("", 210, 79, Type(8.5f, true), Cyan);
            brainKind.AutoSize = false;
            brainKind.TextAlign = ContentAlignment.MiddleRight;
            brainKind.Size = new Size(64, 20);
            brainKind.AccessibleName = "Brain tier";
            changeBrain = Make("Change", 280, 77, 76, 22, delegate { OpenBrain(); });
            changeBrain.Accent = Cyan;
            changeBrain.AccessibleName = "Change her brain";
            brainNote = Caption("", 28, 101, Font, Faint);
            modelMenu = Dropdown();
            models = Make("", 28, 134, 244, 28, delegate { GlassShowMenu(modelMenu, models); });
            models.Chevron = true;
            models.AccessibleName = "Brain model";
            refresh = Make("Refresh", 280, 134, 76, 28, delegate { capri.FindBrain(); });
            for (int i = 0; i < 3; i++) steps[i] = Caption("", 28, 138 + i * 22, Font, Faint);
            setup = Make("Set up her brain", 28, 226, 170, 28, delegate { if (capri.SettingUp) capri.CancelSetup(); else capri.SetUpBrain(); });
            setup.Accent = Cyan;
            setup.Loud = true;
            hint = Caption("Have Ollama? Open it, then press Refresh.", 28, 264, Look.Mono(9f, FontStyle.Italic, GraphicsUnit.Point), Faint);
            voiceHead = Lower(Section("VOICE >", 0, 184));
            shortcut = Caption("Ctrl + Alt + V to talk", 156, 181, small, Faint);
            shortcut.AutoSize = false;
            shortcut.TextAlign = ContentAlignment.MiddleRight;
            shortcut.Bounds = new Rectangle(156, 181, 200, 20);
            shortcut.Cursor = Look.Hand;
            // Keys are picked in Settings, where Confirm and Cancel sit beside them.
            shortcut.Click += delegate { ShowSettings(true); PickKeys(0); };
            Lower(shortcut);
            string[,] voiceTiers = { { "OFF", "Silent · text only" }, { "PREBUILT LOCAL", "Her voices · free" }, { "CUSTOM LOCAL", "Your own model" }, { "CLOUD VOICE", "Needs a key" } };
            for (int i = 0; i < voiceRungs.Length; i++)
            {
                int row = i;
                Rung rung = new Rung();
                // A set of its own: a self-checking radio button would untick the BRAIN tiers too.
                rung.AutoCheck = false;
                rung.TabStop = true;
                rung.Text = voiceTiers[i, 0];
                rung.Hint = voiceTiers[i, 1];
                rung.Font = Type(9.5f, true);
                rung.HintFont = Type(9f);
                rung.AccessibleName = voiceTiers[i, 0] + ", " + voiceTiers[i, 1];
                rung.Bounds = new Rectangle(28, 208 + 24 * i, i >= 2 ? 246 : 328, 23);
                rung.Click += delegate { if (syncing) return; PickRow(row); };
                Controls.Add(rung);
                voiceRungs[i] = Lower(rung);
            }
            setUpModel = Lower(Make("Set up", 276, 257, 80, 22, delegate { OpenServer(false, null); }));
            setUpModel.AccessibleName = "Set up your own voice model";
            keyHelp = Lower(Make("Setup guide", 276, 281, 80, 22, delegate { CloudGuide(); }));
            cloudMenu = Dropdown();
            foreach (string name in Clouds)
            {
                string each = name;
                cloudMenu.Items.Add(Choice(each, false, delegate { PickCloud(each); }));
            }
            cloudPick = Lower(Make(Clouds[0], 28, KeyAt, 108, 28, delegate { GlassShowMenu(cloudMenu, cloudPick); }));
            cloudPick.Chevron = true;
            cloudPick.AccessibleName = "Cloud voice service";
            keyEntry = Lower(Input(136, KeyAt, 136));
            keyEntry.Box.UseSystemPasswordChar = true;
            keyEntry.Box.AccessibleName = "ElevenLabs API key";
            connect = Lower(Make("Connect", 280, KeyAt, 76, 28, delegate { Connect(); }));
            keyEntry.Box.TextChanged += delegate { Relabel(); };
            keyEntry.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Connect(); } };
            // Fish Audio and OpenAI keep their key, voice and model in the voice model panel.
            cloudVoice = Lower(Make("", 144, KeyAt, 212, 28, delegate { OpenServer(true, CloudApi(cloudName)); }));
            voiceMenu = Dropdown();
            voiceEntry = Lower(Input(28, 346, 196));
            voiceEntry.Chevron = true;
            voiceEntry.Cue = "Voice ID";
            voiceEntry.Box.AccessibleName = "ElevenLabs voice ID";
            voiceEntry.Drop += delegate { GlassShowMenu(voiceMenu, voiceEntry); };
            voiceEntry.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; UseVoiceId(); } };
            voiceEntry.Box.Leave += delegate { UseVoiceId(); };
            speechModelMenu = Dropdown();
            speechModels = Lower(Make("Default model", 232, 346, 124, 28, delegate { GlassShowMenu(speechModelMenu, speechModels); }));
            speechModels.Chevron = true;
            freeMenu = Dropdown();
            freeVoices = Lower(Make("Free voice: Her own", 28, 346, 196, 28, delegate { GlassShowMenu(freeMenu, freeVoices); }));
            freeVoices.Chevron = true;
            freeVoices.Visible = false;
            // CUSTOM LOCAL's model in use. Its panel offers only what runs on their PC.
            customVoice = Lower(Make("Voice model", 28, 346, 328, 28, delegate { OpenServer(false, null); }));
            customVoice.Chevron = true;
            customVoice.AccessibleName = "Your voice model";
            customVoice.Visible = false;
            freeSetup = Lower(Make("Get free voice", 232, 346, 124, 28, delegate { if (capri.SettingUpVoice) capri.CancelFreeVoice(); else capri.SetUpFreeVoice(); }));
            freeSetup.Accent = Cyan;
            freeSetup.Loud = true;
            freeSetup.Visible = false;
            micMenu = Dropdown();
            micMenu.Closed += delegate { micsWaiting = false; };
            mics = Lower(Make("Mic: default", 28, 382, 244, 28, delegate { ShowMics(); }));
            mics.Chevron = true;
            mics.AccessibleName = "Microphone";
            micTest = Lower(Make("Test", 280, 382, 76, 28, delegate { capri.TestMic(); }));
            micTest.AccessibleName = "Test microphone input";
            speakerMenu = Dropdown();
            speakerMenu.Closed += delegate { speakersWaiting = false; };
            speakers = Lower(Make("Her speaker: Default", 28, 418, 328, 28, delegate { ShowSpeakers(); }, "Her speaker"));
            speakers.Chevron = true;
            speakers.Ellipsis = true;
            speakers.AccessibleName = "Her speaker: Default (follows Windows)";
            hearingNote = Lower(Caption("", 28, 450, Type(9.5f), Faint));
            hearingNote.AutoSize = false;
            hearingNote.AutoEllipsis = true;
            hearingNote.Size = new Size(328, 20);
            hearingNote.AccessibleName = "Hearing status";
            for (int i = 0; i < hearingFixes.Length; i++)
            {
                int at = i;
                hearingFixes[i] = Lower(Make("", 28 + i * 168, 474, 160, 22, delegate { if (at < hearingActions.Length) capri.HearingFix(hearingActions[at]); }));
                hearingFixes[i].AccessibleName = "Hearing help";
                hearingFixes[i].Visible = false;
            }
            muteShortcut = Lower(Caption("Ctrl + Alt + N mutes mic", 28, 509, small, Faint));
            muteShortcut.Cursor = Look.Hand;
            muteShortcut.Click += delegate { ShowSettings(true); PickKeys(1); };
            Deactivate += delegate { CancelKeys(); Settle(); };
            voiceNote = Lower(Caption("", 28, InstallAt, Font, Faint));
            voiceNote.Click += delegate { VoiceNoteClicked(); };
            installNote = Caption("", 28, InstallAt + 2, Font, White);
            installNote.Visible = false;
            int v = VoiceHeight;
            Lower(Section("CAPRI >", 0, 184 + v));
            // Shorter than a band's other keys and level with CAPRI, so its lit rim stays off the band's teal rule (Lachy, 4 Nov).
            support = Lower(Make("Support", 268, 183 + v, 88, 18, delegate { capri.OpenSupport(); }));
            support.Heart = true;
            support.AccessibleName = "Support Capri: opens Lachy's Ko-fi in your browser";
            MakeRemoteKey(183 + v);
            // Her version sits where Mods was, beside Support, now Mods is up by Settings.
            build = Lower(Caption(version, 196, 183 + v, small, Faint));
            build.AutoSize = false;
            build.TextAlign = ContentAlignment.MiddleRight;
            // The Store copy's "Store 0.8.9" is wider, so it takes the gap up to Remote.
            build.Bounds = Packaged.Is ? new Rectangle(190, 183 + v, 76, 18) : new Rectangle(196, 183 + v, 66, 18);
            showHide = Lower(Make("Hide Capri", 28, 206 + v, 104, 28, delegate { capri.ToggleHidden(); }));
            Lower(Make("Bring here", 140, 206 + v, 104, 28, delegate { capri.BringHere(); }));
            perch = Lower(Make("Ride cursor", 252, 206 + v, 104, 28, delegate { capri.TogglePerch(); }));
            Lower(Make("Check for updates", 28, 250 + v, 150, 28, delegate { capri.CheckUpdates(); }));
            Key help = Lower(Make("Help", 186, 250 + v, 62, 28, delegate { capri.OpenHelp(); }));
            help.AccessibleName = "Help: ask Capri on the website";
            Key quit = Lower(Make("Quit Capri", 256, 250 + v, 100, 28, delegate { capri.Quit(); }));
            quit.Accent = Hot;
            updateNote = Lower(Caption("", 28, 288 + v, small, Faint));
            MakeDiscordBotKey(318 + v);
            MakeResourcesKey(318 + v + DiscordBotRow);
            MakeSpendKey(348 + v + DiscordBotRow);
            for (int i = header; i < Controls.Count; i++) mainLeft.Add(new KeyValuePair<Control, int>(Controls[i], Controls[i].Left));
            for (int i = 0; i < Controls.Count; i++) mainScrolled.Add(Controls[i]);
            for (int i = header; i < Controls.Count; i++)
            {
                Control control = Controls[i];
                WatchForPicture(control);
                control.Enter += delegate { Reveal(control); };
            }
            int first = Controls.Count;
            // Settings: a setting to a row, its name on the left in red and its value in a box on the right, as on Cyberpunk
            // 2077's settings screen (Lachy, 30 Oct). A section's own buttons, like Layers, sit at the right of its band.
            const int c = Column;
            // Up by Back and named for what it does: Lachy (31 Oct) missed a small All settings key in the CAPRI band.
            advancedKey = Make("Advanced Settings", 238, 20, 136, 22, delegate { capri.ToggleAdvancedSettings(); ShowSettings(true); });
            advancedKey.Accent = Cyan;
            advancedKey.Loud = true;
            BuildSearch();
            Section("YOU >", 0, 58);
            notesKey = Make("Open her notes", 184, 55, 96, 20, delegate { EditNotes(false); });
            notesKey.AccessibleName = "Open her notes: edit me.md here, or her note in your Obsidian vault";
            filesKey = Make("File editor", 286, 55, 70, 20, delegate { capri.OpenFiles(0); });
            filesKey.AccessibleName = "File editor: edit personality.md and me.md in one panel";
            // Their personality.md (back in 0.8.0): the key says whose personality she's using, and its menu edits or resets it.
            personalityMenu = Dropdown();
            personalityKey = Make("Her personality", 72, 55, 106, 20, delegate { ShowPersonalityMenu(); });
            personalityKey.AccessibleName = "Her personality: edit personality.md, or put her default back";
            // Her own font fits all three on this row. Windows' fallback font is wider, so there they end in dots rather than spill.
            personalityKey.Ellipsis = notesKey.Ellipsis = filesKey.Ellipsis = true;
            Named("I speak", 0, 82);
            languageMenu = Dropdown();
            languageMenu.AccessibleName = "Her language";
            languageMenu.Opened += delegate { KeepLanguageMenu(languageMenu); };
            languages = Make("English", ValueAt, 85, ValueWide, 22, delegate { ShowLanguages(); });
            languages.Chevron = true;
            languages.AccessibleName = "Her language";
            FillLanguages(Screen.FromRectangle(Bounds).WorkingArea);
            Named("She answers in", 0, 110);
            answerMenu = Dropdown();
            answerMenu.AccessibleName = "The language she answers in";
            answerMenu.Opened += delegate { KeepMenu(answerMenu, answerMenu); };
            answers = Make(LanguagePair.SameName, ValueAt, 113, ValueWide, 22, delegate { ShowAnswers(); });
            answers.Chevron = true;
            answers.Ellipsis = true;
            answers.AccessibleName = "The language she answers in";
            FillAnswers(Screen.FromRectangle(Bounds).WorkingArea);
            int afterAnswers = Controls.Count;
            // A label of its own, so the question still shows once a name is saved in the box.
            Named("What should she call you?", 0, 110);
            Make("Get to know me", 236, 113, 120, 22, delegate { capri.GetToKnow(); }).AccessibleName = "Get to know me: she asks what to call you, your pronouns and what you're into, and keeps them in me.md";
            nickname = Input(28, 141, 244, 22);
            nickname.Cue = "Your name or a nickname";
            nickname.Box.AccessibleName = "What should she call you?";
            nickname.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; UseNickname(); } };
            Make("Save", 280, 141, 76, 22, delegate { UseNickname(); }, "What should she call you?");
            Section("VOICE >", 0, 180);
            styleNote = Caption("Applies to every voice", 88, 178, small, Faint);
            styleNote.AutoSize = false;
            styleNote.TextAlign = ContentAlignment.MiddleRight;
            styleNote.Bounds = new Rectangle(88, 178, 192, 20);
            // Her VOICE LAYERS window (Lachy, 29 Oct) opens from VOICE's band, and the button lights up while they're on.
            // "Layers: Off" and the note don't both fit the band at 150%.
            layersKey = Make("Layers", 286, 177, 70, 20, delegate { OpenLayers(); });
            layersKey.AccessibleName = "Voice layers: two copies of her voice under her, each with its own pitch and delay";
            volume = Setting("Volume", VolumeNames, 0, 204, "Her voice volume");
            volumeName = new Readout(volume);
            volume.Changed += delegate { if (syncing) return; volumeName.Text = VolumeNames[volume.Value]; capri.SetVolume(Volumes[volume.Value]); };
            // Her voice's sliders change every voice she has as they move, and she says a line once they're let go.
            pitchSlider = Setting("Pitch", PitchNames, 0, 232, "Her voice's pitch");
            pitchName = new Readout(pitchSlider);
            pitchSlider.Changed += delegate { if (syncing) return; pitchName.Text = PitchNames[pitchSlider.Value]; capri.SetVoicePitch(pitchSlider.Value - VoiceFx.MostPitch); ShowLayers(); };
            pitchSlider.Released += delegate { if (!syncing) capri.HearVoiceStyle(); };
            paceSlider = Setting("Speed", PaceNames, 0, 260, "Her voice's speed");
            paceName = new Readout(paceSlider);
            paceSlider.Changed += delegate { if (syncing) return; paceName.Text = PaceNames[paceSlider.Value]; capri.SetVoiceSpeed(Paces[paceSlider.Value]); };
            paceSlider.Released += delegate { if (!syncing) capri.HearVoiceStyle(); };
            robotSlider = Setting("Robot", AmountNames, 0, 288, "How robotic her voice sounds");
            robotName = new Readout(robotSlider);
            robotSlider.Changed += delegate { if (syncing) return; robotName.Text = AmountName(robotSlider.Value); capri.SetVoiceRobot(Amounts[robotSlider.Value]); };
            robotSlider.Released += delegate { if (!syncing) capri.HearVoiceStyle(); };
            glitchSlider = Setting("Glitch", AmountNames, 0, 316, "How much her voice glitches");
            glitchName = new Readout(glitchSlider);
            glitchSlider.Changed += delegate { if (syncing) return; glitchName.Text = AmountName(glitchSlider.Value); capri.SetVoiceGlitch(Amounts[glitchSlider.Value]); };
            glitchSlider.Released += delegate { if (!syncing) capri.HearVoiceStyle(); };
            listenCapri = Switch("Listen for Capri", 0, 344, delegate { if (!syncing) capri.ToggleListenCapri(); });
            Caption("Say her name anywhere to chat", 28, 372, small, Faint);
            listenCapri.AccessibleName = "Listen for Capri. Keep the mic open; say her name anywhere in your sentence and she answers. Voice chat stays off until you turn it on. Stop and push to talk still work";
            Caption("Hearing", 28, 398, Type(9.5f), Rose).AccessibleName = "Hearing";
            hearingMenu = Dropdown();
            hearingMenu.AccessibleName = "Hearing engine choices";
            hearingChoice = Make("Auto", ValueAt, 394, ValueWide, 22, delegate { GlassShowMenu(hearingMenu, hearingChoice); });
            hearingChoice.Chevron = true;
            hearingChoice.AccessibleName = "Hearing engine";
            for (int i = 0; i < HearingStatus.Choices.Length; i++)
            {
                int choice = i;
                hearingMenu.Items.Add(Choice(HearingStatus.Choices[i], false, delegate { capri.ChooseHearing(choice); }));
                hearingMenu.Items[i].AccessibleName = HearingStatus.Choices[i];
            }
            callMode = Switch("Call mode (beta)", 0, 422, delegate { if (!syncing) capri.PressCallMode(); });
            callMode.AccessibleName = "Call mode. Only your mic or typing can confirm requests. Pick what she hears from the call app's name on her call panel";
            voiceInMic = Switch("Her voice in your mic", 0, MixAt, delegate { if (!syncing) capri.ToggleVoiceInMic(); });
            voiceInMic.Switch = 68;
            voiceInMic.AccessibleName = "Her voice plays into your mic only in call mode. Pick CABLE Output or Steam Streaming Microphone in your call app.";
            voiceInMicNote = Caption(MicMix.PickLine(MicMix.CableEnd), 28, MixAt + 26, small, Faint);
            voiceInMicNote.AutoSize = false;
            voiceInMicNote.AutoEllipsis = true;
            voiceInMicNote.Size = new Size(328, 22);
            ((Note)voiceInMicNote).Hovers = true;
            // Without a cable the note credits VB-CABLE, and opens its page, where they can donate.
            voiceInMicNote.Click += delegate { if (voiceInMicNote.Text == CableSetup.Credit) capri.OpenCablePage(); };
            voiceInMicState = Caption("", 28, MixAt + 50, small, Faint);
            voiceInMicState.AutoSize = false;
            voiceInMicState.AutoEllipsis = true;
            voiceInMicState.Size = new Size(328, 22);
            ((Note)voiceInMicState).Hovers = true;
            cableKey = Make("Get VB-CABLE", 244, MixAt + 76, 112, 22, delegate { capri.SetUpCable(); }, "Her voice in your mic");
            cableKey.AccessibleName = Packaged.Is ? "Get VB-CABLE: opens VB-Audio's page, where you can get it. VB-CABLE is donationware from vb-cable.com" : "Get VB-CABLE: opens VB-Audio's own setup, which Windows asks you to let run. Click Install Driver in it, then restart your PC if she asks. VB-CABLE is donationware from vb-cable.com";
            cableKey.Visible = false;
            mixInputMenu = Dropdown();
            mixInputMenu.Closed += delegate { mixInputsWaiting = false; };
            mixInput = Make("Input: default", 28, MixAt + 76, 328, 22, delegate { ShowMixInputs(mixInput); }, "Her voice in your mic");
            mixInput.Chevron = true;
            mixInput.AccessibleName = "Her mix's input: the mic that goes in with her voice";
            mixOutputMenu = Dropdown();
            mixOutputMenu.Closed += delegate { mixOutputsWaiting = false; };
            mixOutput = Make("Output: none", 28, MixAt + 104, 244, 22, delegate { ShowMixOutputs(mixOutput); }, "Her voice in your mic");
            mixOutput.Chevron = true;
            mixOutput.AccessibleName = "Her mix's output: the virtual mic it plays into, which you pick as your mic in your call app";
            mixHow = Make("How to", 280, MixAt + 104, 76, 22, delegate { OpenMix(); }, "Her voice in your mic");
            mixHow.AccessibleName = "How to set up her voice in your mic for your call app";
            micLoudnessName = Caption("Her voice in your mic: loudness", 28, MixAt + 134, Type(9.5f), Rose);
            micLoudness = new Slider(MicLevels);
            micLoudness.Font = Type(9.5f);
            micLoudness.Bounds = new Rectangle(28, MixAt + 158, 328, 22);
            micLoudness.AccessibleName = "Her voice in your mic: loudness";
            Controls.Add(micLoudness);
            micLoudness.Changed += delegate { if (!syncing) capri.SetMicLoudness(50 + micLoudness.Value * 10); };
            int afterVoice = Controls.Count;
            Section("MOVES >", 0, 442);
            // Her mini player shows what's playing while music plays, with her perched on it.
            miniPlayer = Switch("Mini player", 0, 466, delegate { if (!syncing) capri.TogglePlayer(); });
            miniPlayer.AccessibleName = "Mini player. It shows what's playing while music plays, and she sits on it";
            wander = Setting("Wander", WanderNames, 0, 494, "How much she wanders");
            wanderName = new Readout(wander);
            wander.Changed += delegate { if (syncing) return; wanderName.Text = WanderNames[wander.Value]; capri.SetWanderLevel(wander.Value); };
            sleepAfter = Setting("Sleep", SleepNames, 0, 522, "How long a still PC takes to send her to sleep; five minutes still reads as you being away");
            sleepName = new Readout(sleepAfter);
            sleepAfter.Changed += delegate { if (syncing) return; sleepName.Text = SleepNames[sleepAfter.Value]; capri.SetSleepAfter(Sleeps[sleepAfter.Value]); };
            sitOnWindows = Switch("Sit on windows", 0, 550, delegate { if (!syncing) capri.ToggleSitting(); });
            sitOnWindows.AccessibleName = "Sit on windows. She lands on the top edges of your windows";
            dance = Switch("Dance to music", 0, 578, delegate { if (!syncing) capri.ToggleDance(); });
            intro = Switch("Glitch in at startup", 0, 606, delegate { if (!syncing) capri.ToggleIntro(); });
            intro.Width = 226;
            introPick = Make(Intros.NameOf(Intros.Default), 260, 609, 96, 22, delegate { OpenIntroPicker(); }, "Startup animation");
            introPick.Chevron = true;
            introPick.Ellipsis = true;
            introPick.AccessibleName = "Startup animation: pick which one plays, with a live preview of each";
            Section("KEYS >", 0, 648);
            talkKeys = Make("Talk: Ctrl + Alt + V", 28, 675, 328, 22, delegate { PickKeys(0); });
            talkKeys.AccessibleName = "Her talk key. Click, press new keys, then Confirm";
            muteKeys = Make("Mute mic: Ctrl + Alt + N", 28, 703, 328, 22, delegate { PickKeys(1); });
            muteKeys.AccessibleName = "Her mute key. Click, press new keys, then Confirm";
            typeKeys = Make("Type: Ctrl + Alt + T", 28, 731, 328, 22, delegate { PickKeys(2); });
            typeKeys.AccessibleName = "Her typing key. Click, press new keys, then Confirm";
            hideKeys = Make("Hide/show: Ctrl + Alt + H", 28, 759, 328, 22, delegate { PickKeys(3); });
            hideKeys.AccessibleName = "Her hide key. Click, press new keys, then Confirm";
            quietKeys = Make("Quiet: Ctrl + Alt + P", 28, 787, 328, 22, delegate { PickKeys(4); });
            quietKeys.AccessibleName = "Her quiet key: she only talks when you talk to her until you press it again. Click, press new keys, then Confirm";
            // Hold to talk, on any key or mouse button. It's read rather than taken, so it still does its own job in a game.
            pushKeys = Make("Push to talk: not set", 28, 815, 328, 22, delegate { PickKeys(Companion.PushSlot); });
            pushKeys.AccessibleName = "Her push-to-talk key: hold it to talk to her, with a game in front too. Click, press a key or a mouse button, then Confirm";
            gameKeys = Make("Gaming Mode: Ctrl + Alt + G", 28, 843, 328, 22, delegate { PickKeys(5); });
            gameKeys.AccessibleName = "Her Gaming Mode key: turns game comments off. Only Mainframe > Settings > GAMES > Comments turns them back on. Click, press new keys, then Confirm";
            frameKeys = Make("Mainframe: Ctrl + Alt + M", 28, 871, 328, 22, delegate { PickKeys(Companion.FrameSlot); });
            frameKeys.AccessibleName = "Her Mainframe key: it opens her Mainframe from anywhere, and closes it when it's in front. Click, press new keys, then Confirm";
            scanKeys = Make("Scanner: Ctrl + Alt + S", 28, 899, 328, 22, delegate { PickKeys(Companion.ScanSlot); });
            scanKeys.AccessibleName = "Her Scanner key: while SCANNER > Scanner is on, hold it and she tags the window in front. Click, press new keys, then Confirm";
            // The first key pressed while picking is always taken, so Enter, Esc and Tab can be her keys too. After that Enter
            // confirms and Esc cancels, but a key that types or moves needs a click on Confirm. Confirm and Cancel show in KEYS'
            // band while one is being picked.
            confirmKeys = Make("Confirm", 212, 645, 78, 20, delegate { ConfirmKeys(); });
            confirmKeys.Accent = Cyan;
            confirmKeys.Loud = true;
            confirmKeys.AccessibleName = "Confirm her new keys";
            cancelKeys = Make("Cancel", 296, 645, 60, 20, delegate { CancelKeys(); });
            cancelKeys.AccessibleName = "Cancel and keep her old keys";
            clearKeys = Make("Off", 160, 645, 46, 20, delegate { ClearPush(); });
            clearKeys.AccessibleName = "Turn her push-to-talk key off";
            confirmKeys.Visible = cancelKeys.Visible = clearKeys.Visible = false;
            keysNote = Caption("", 28, 928, small, Faint);
            keysNote.MaximumSize = new Size(328, 0);
            for (int i = afterVoice; i < Controls.Count; i++)
            {
                Controls[i].Top += MixRows - 6;
                underVoice.Add(new KeyValuePair<Control, int>(Controls[i], Controls[i].Top));
            }
            foreach (Control mixRow in MixControls) underVoice.Add(new KeyValuePair<Control, int>(mixRow, mixRow.Top));
            underVoice.Add(new KeyValuePair<Control, int>(callMode, callMode.Top));
            Section("CAPRI >", c, 58);
            sizeSlider = Setting("Size", SizeNames, c, 82, "Her size");
            sizeName = new Readout(sizeSlider);
            sizeSlider.Changed += delegate { if (syncing) return; sizeName.Text = SizeNames[sizeSlider.Value]; capri.SetCharacterSize(SizeSteps[sizeSlider.Value]); };
            checkIns = Switch("Check in on me", c, 110, delegate { if (!syncing) capri.ToggleCheckIns(); });
            careMenu = Dropdown();
            for (int careRow = 0; careRow < careToggles.Length; careRow++)
            {
                CareKind careKind = (CareKind)careRow;
                Toggle careToggle = Switch(Care.Names[careRow], c, 138 + careRow * Row, delegate { if (!syncing) capri.ToggleCare(careKind); });
                careToggle.Width = 224;
                careToggle.Switch = 68;
                careToggle.AccessibleName = "Check in on me: " + Care.Names[careRow] + " check-in" + (careKind == CareKind.Eyes ? ", look away for 20 seconds" : careKind == CareKind.Meal ? ", mealtimes from noon, if you've been here since before lunch" : "");
                careToggles[careRow] = careToggle;
                Key careTime = Make("", 260 + c, 141 + careRow * Row, 96, 22, delegate { ChooseCareTime(careKind); });
                careTime.Chevron = true;
                careTimes[careRow] = careTime;
            }
            careEdit = Make("Edit check-in lines", 28 + c, 338, 328, 20, delegate { capri.OpenCare(); });
            careEdit.AccessibleName = "Check in on me: edit her check-in lines in check-ins.md; remove lines to silence a check-in";
            pops = Setting("Pop-ins", PopNames, c, 362, "How often she pops in to say hi");
            popsName = new Readout(pops);
            pops.Changed += delegate { if (syncing) return; popsName.Text = PopNames[pops.Value]; capri.SetPopPace(pops.Value); };
            popTimes = Make("Pop-in times", 28 + c, 394, 328, 20, delegate { using (PopWindow dialog = new PopWindow(capri)) dialog.ShowDialog(this); });
            popTimes.AccessibleName = "Check in on me: Pop-in times, set the shortest and longest wait in minutes";
            int afterCare = Controls.Count;
            onTop = Switch("Always on top", c, 138, delegate { if (!syncing) capri.ToggleOnTop(); });
            // Zenni's ask (30 Oct): under Virtual Super Resolution her Mainframe came out tiny. Auto grows it by how much bigger
            // the desktop is than the panel showing it; 100% to 200% sizes it by hand.
            frameSize = Setting("Mainframe size", FrameSizeNames, c, 166, "Mainframe size. Auto makes it bigger when Virtual Super Resolution or DSR shrinks a big desktop onto a smaller screen");
            frameSizeName = new Readout(frameSize);
            frameSize.Changed += delegate { if (!syncing) ShowFrameSize(); };
            frameSize.Released += delegate { if (!syncing) { capri.SetMainframeSize(FrameSizes[frameSize.Value]); Rezoom(Wanted()); ShowFrameSize(); MainframeGlass.Resized(this); } };
            newMainframe = Switch("New Mainframe", c, 194, delegate { if (!syncing) MainframeGlass.SetLegacy(capri, this, !newMainframe.Checked); });
            newMainframe.AccessibleName = "New Mainframe. Turn this off to go back to this older Mainframe";
            int afterNewRow = Controls.Count;
            frameColours = Setting("Mainframe colours", Neon.LookNames, c, 194, "Mainframe colours. Night City is red and cyan; Black, White and Grey change the Mainframe, her menus, the Type box, her bubble, her TYPE | TALK pill, her music player and her notes");
            frameColours.Changed += delegate { if (!syncing) capri.SetMainframeColours(frameColours.Value); };
            headPats = Switch("Head pats", c, 222, delegate { if (!syncing) capri.ToggleHeadPats(); });
            headPats.AccessibleName = "Head pats. Rubbing the cursor over her gets a grin and a line";
            // A longer Pat stroke keeps the cursor brushing past her from counting as a pat (issue #222).
            patStroke = Setting("Pat stroke", Lengths, c, 250, "How long a stroke over her a head pat needs");
            patStroke.Changed += delegate { if (!syncing) capri.SetPatStroke(patStroke.Value); };
            upsetChaos = Switch("Chaos when upset", c, 278, delegate { if (!syncing) capri.ToggleUpsetChaos(); });
            upsetChaos.AccessibleName = "Chaos when upset. Insulting her can set her clones off until you hold Esc";
            // Hologram stays reversible here even while clicks pass through her body (Lachy, 2 Nov).
            hologram = Switch("Hologram", c, 306, delegate { if (!syncing) capri.ToggleHologram(); });
            hologram.AccessibleName = "Hologram. Clicks pass through her body, talk pill and bubble. Turn this off to give her clicks back";
            legacyStand = Switch("Legacy stand", c, 334, delegate { if (!syncing) capri.ToggleLegacyStand(); });
            legacyStand.AccessibleName = "Legacy stand. She goes back to her old stand";
            jealousAIs = Switch("Jealous of other AIs", c, 362, delegate { if (!syncing) capri.ToggleJealousAIs(); });
            jealousAIs.AccessibleName = "Jealous of other AIs. Teases when another AI comes to the front";
            jealousNote = Caption("Teases when another AI comes to the front.", 28 + c, 390, small, Faint);
            jealousNote.AutoSize = false;
            jealousNote.Size = new Size(328, 20);
            jealousAIs.Switch = 68;
            Named("Apps she may close", c, 418);
            jealousMenu = Dropdown();
            jealousApps = Make("Choose apps", ValueAt + c, 421, ValueWide, 22, delegate { GlassShowMenu(jealousMenu, jealousApps); }, "Apps she may close");
            jealousApps.Chevron = true;
            jealousApps.AccessibleName = "Choose which other AIs she may ask to close. She asks before closing, and closes none until you choose";
            foreach (JealousApp app in Jealous.Apps)
            {
                string id = app.Id;
                jealousMenu.Items.Add(Choice(app.Name, false, delegate { capri.ChooseJealous(id); }));
            }
            int afterPats = Controls.Count;
            Section("WATCH >", c, 208);
            Named("Screens", c, 232);
            screenMenu = Dropdown();
            screens = Make("All screens", ValueAt + c, 235, ValueWide, 22, delegate { ShowScreens(); }, "Screens");
            screens.Chevron = true;
            screens.Ellipsis = true;
            screens.AccessibleName = "Screens to watch: All screens";
            caughtUp = Switch("Remember what she sees", c, 260, delegate { if (!syncing) capri.ToggleCaughtUp(); });
            caughtUp.AccessibleName = "Remember what she sees. What she saw on your screen stays in her memory for three hours even when she said nothing about it, which uses a little more of your API";
            gap = Setting("Every", GapNames, c, 288, "Time between desktop glances. Off also stops background looks at your game.");
            gapName = new Readout(gap);
            gap.Changed += delegate { if (syncing) return; gapName.Text = GapNames[gap.Value]; capri.SetWatchEvery(gap.Value == 0 ? 0 : Gaps[gap.Value - 1]); };
            watchMemory = Setting("Watch-along memory", WatchLineNames, c, 316, "Lines of PC dialogue held in memory while watching together. The oldest half becomes a note when Remember what she sees is on");
            watchMemoryName = new Readout(watchMemory);
            watchMemory.Changed += delegate { if (!syncing) capri.SetWatchMemory(WatchLines[watchMemory.Value]); };
            int afterWatchMemory = Controls.Count;
            Section("BRAIN >", c, 330);
            Named("Code/Husk Mode", c, 354);
            huskMenu = Dropdown();
            huskMenu.AccessibleName = "Code/Husk Mode choices";
            huskMode = Make("Off", ValueAt + c, 357, ValueWide, 22, delegate { GlassShowMenu(huskMenu, huskMode); }, "Code/Husk Mode");
            huskMode.Chevron = true;
            huskMode.AccessibleName = "Code/Husk Mode";
            for (int i = 0; i < HuskWatch.Names.Length; i++)
            {
                int choice = HuskWatch.Modes[i];
                huskMenu.Items.Add(Choice(HuskWatch.Names[i], false, delegate { capri.SetHusk(choice); }));
            }
            huskVerbosityBar = new ToolStripSeparator();
            huskVerbosityItem = Choice("Verbosity", false, delegate { capri.ToggleHuskVerbosity(); });
            huskVerbosityItem.AccessibleName = "Verbosity. Checked shows each tool the coding assistant runs. Unchecked keeps only starts, finishes, questions and crashes";
            huskMenu.Items.Add(huskVerbosityBar);
            huskMenu.Items.Add(huskVerbosityItem);
            Named("Thinking", c, 382);
            thinkingMenu = Dropdown();
            thinkingMenu.AccessibleName = "Thinking choices";
            thinkingMenu.Opening += delegate { FillThinking(); };
            thinkingLevel = Make(ThinkingLevels.Names[0], ValueAt + c, 385, ValueWide, 22, delegate { GlassShowMenu(thinkingMenu, thinkingLevel); }, "Thinking");
            thinkingLevel.Chevron = true;
            thinkingLevel.AccessibleName = "Thinking";
            for (int i = 0; i < ThinkingLevels.Names.Length; i++)
            {
                int level = i;
                thinkingMenu.Items.Add(Choice(ThinkingLevels.Names[i], false, delegate { capri.SetThinking(level); }));
            }
            Named("Extra request JSON", c, 410);
            thinkingExtra = Make("Add", ValueAt + c, 413, ValueWide, 22, delegate { OpenThinkingExtra(); }, "Extra request JSON");
            thinkingExtra.AccessibleName = "Extra request JSON";
            fastHands = Switch("Fast hands in games", c, 438, delegate { if (!syncing) capri.ToggleFastHands(); });
            fastHands.Switch = 68;
            fastHands.AccessibleName = "Fast hands in games. On a Claude key she plays games on Claude Haiku, which moves about three times faster and costs far less. When she's stuck she asks the brain you picked, or Claude Sonnet if that's Haiku, and chat stays on the brain you picked";
            stayOnModel = Switch("Stay on my model", c, 466, delegate { if (!syncing) capri.ToggleStayOnModel(); });
            stayOnModel.AccessibleName = "Stay on my model. When an NVIDIA model gets stuck she says so instead of switching to another one";
            replies = Setting("Replies", ReplyNames, c, 494, "Reply length. No limit lets her run on, and jobs keep more room when they need it");
            repliesName = new Readout(replies);
            replies.Changed += delegate { if (syncing) return; repliesName.Text = ReplyNames[replies.Value]; capri.SetWordiness(replies.Value); };
            recall = Setting("Memory", Lengths, c, 522, "How much of the chat she keeps");
            recallName = new Readout(recall);
            recall.Changed += delegate { if (syncing) return; recallName.Text = Lengths[recall.Value]; capri.SetRecall(Recalls[recall.Value]); };
            bubble = Setting("Bubble", BubbleNames, c, 550, "How long her replies stay up");
            bubbleName = new Readout(bubble);
            bubble.Changed += delegate { if (syncing) return; bubbleName.Text = BubbleNames[bubble.Value]; capri.SetBubbleTime(bubble.Value); };
            followUps = Switch("Follow-up messages", c, 578, delegate { if (!syncing) capri.ToggleFollowUps(); });
            followUps.AccessibleName = "Follow-up messages. Sometimes she adds a second thought after her answer. Your typing or speech drops it";
            int afterFollowUps = Controls.Count;
            custom = Input(28 + c, 525, 244, 22);
            custom.Cue = "Custom model name";
            custom.Box.AccessibleName = "Custom model name";
            custom.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; UseCustom(); } };
            Make("Use", 280 + c, 525, 76, 22, delegate { UseCustom(); }, "Custom model name");
            customNote = Caption("A model in Ollama, on your local server or on your key.", 28 + c, 554, small, Faint);
            customNote.AutoSize = false;
            customNote.AutoEllipsis = true;
            customNote.Size = new Size(328, 28);
            Caption("Local server address", 28 + c, 586, Font, Rose);
            localAddress = Input(28 + c, 615, 244, 22);
            localAddress.Cue = "http://127.0.0.1:1234";
            localAddress.Box.AccessibleName = "Local server address";
            localAddress.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; UseLocalAddress(); } };
            Make("Save", 280 + c, 615, 76, 22, delegate { UseLocalAddress(); }, "Local server address");
            Section("HABITS >", c, 656);
            Key vaultKey = Make("Obsidian vault", 90 + c, 653, 88, 20, delegate { ShowMemoryVault(); });
            vaultKey.AccessibleName = "Obsidian vault: keep her notes in your Obsidian vault";
            memoriesKey = Make("Open her memories", 184 + c, 653, 108, 20, delegate { OpenMemory(); });
            memoriesKey.AccessibleName = "Open her memories: see, edit and forget what she remembers";
            gifsKey = Make("Her GIFs", 298 + c, 653, 58, 20, delegate { OpenGifs(); });
            gifsKey.AccessibleName = "Her GIFs: add and name GIFs for her to send";
            vaultKey.Ellipsis = memoriesKey.Ellipsis = gifsKey.Ellipsis = true;
            startup = Switch("Start with Windows", c, 680, delegate { if (!syncing) capri.ToggleStartup(); });
            discordSwitch = Switch("Show on Discord", c, 708, delegate { if (!syncing) capri.ToggleDiscord(); });
            remembering = Switch("Remember our chats", c, 736, delegate { if (!syncing) capri.ToggleRemembering(); });
            remembering.AccessibleName = "Remember our chats. She keeps daily transcripts and memories.md on this PC, never uploaded";
            // SECURITY took Blackwall mode's place (Lachy, 29 Oct): its button opens her SECURITY window, and the line under it
            // says what the preset does. Blackwall mode is its Blackwall preset now.
            security = Make("Security: " + Security.PresetName, 28 + c, 767, 328, 22, delegate { OpenSecurity(); });
            security.AccessibleName = "Security: what she does on your PC without asking first";
            blackwallNote = Caption(Security.Short, 28 + c, 791, small, Faint);
            blackwallNote.AutoSize = false;
            blackwallNote.TextAlign = ContentAlignment.MiddleRight;
            blackwallNote.Bounds = new Rectangle(28 + c, 791, 328, 18);
            // Power saver: Off, In games or Always (issue #111). Simple Settings keeps it; the rows from In full screen down fold under it.
            powerSaver = Setting("Power saver", SaverNames, c, 812, "Power saver: how lightly she runs in games, or always");
            powerSaverName = new Readout(powerSaver);
            powerSaver.Changed += delegate { if (syncing) return; powerSaverName.Text = SaverNames[powerSaver.Value]; capri.SetPowerSaver(powerSaver.Value); };
            musicApp = Setting("Music app", Hands.MusicSteps(), c, 840, "Music app: where she plays music when you don't name an app");
            musicAppName = new Readout(musicApp);
            musicApp.Changed += delegate { if (syncing) return; musicAppName.Text = Hands.MusicSteps()[musicApp.Value]; capri.SetMusicApp(musicApp.Value); };
            liteMode = Switch("Lite mode", c, 868, delegate { if (!syncing) capri.SetLite(liteMode.Checked, true); });
            liteMode.Width = 224;
            liteMode.Switch = 68;
            liteMode.AccessibleName = "Lite mode. For weak PCs: her brain on this PC stays off, she draws lighter and uses her free voice, and Watch my screen, game comments and Clip my games stay off until you turn it off";
            whySlow = Make("Why slow?", 260 + c, 871, 96, 22, delegate { capri.CheckWhySlow(); });
            whySlow.AccessibleName = "Why slow? She checks what's slowing her down on this PC and tells you what would help";
            int afterSaver = Controls.Count;
            fullScreen = Setting("In full screen", FullScreenNames, c, 812, "In full screen: whether she stays or hides, and whether her mini player stays over borderless full screen. Gaming Mode takes priority; a manual hide stays hidden");
            fullScreenName = new Readout(fullScreen);
            fullScreen.Changed += delegate { if (syncing) return; fullScreenName.Text = FullScreenNames[fullScreen.Value]; capri.SetFullScreenLevel(fullScreen.Value); };
            exploreAfter = Setting("Explore after", AwayNames, c, 840, "Explore after you've been away this long: she scrolls a browser or reader page without moving your mouse, and your input stops her. Off keeps her from exploring");
            exploreAfterName = new Readout(exploreAfter);
            exploreAfter.Changed += delegate { if (syncing) return; exploreAfterName.Text = AwayNames[exploreAfter.Value]; capri.SetExploreStep(exploreAfter.Value == 0 ? 0 : AwayTimes[exploreAfter.Value - 1]); };
            // Power saver's and Music app's rows move the rest of HABITS down two.
            for (int belowSaver = afterSaver; belowSaver < Controls.Count; belowSaver++)
                if (Controls[belowSaver].Left >= c) Controls[belowSaver].Top += Row * 2;
            for (int belowLite = afterSaver; belowLite < Controls.Count; belowLite++)
                if (Controls[belowLite].Left >= c) Controls[belowLite].Top += Row;
            BuildSounds(c, exploreAfter.Top - 3);
            int gamesFrom = Controls.Count;
            Section("GAMES >", 0, 914);
            miniGames = Make("Play...", 140, 911, 96, 20, delegate { ShowMiniGames(); });
            miniGames.AccessibleName = "Play a mini-game with Capri";
            gameNotes = Make("Controls", 244, 911, 112, 20, delegate { ShowGameNotes(); });
            gameNotes.AccessibleName = "Game controls: teach her the keys before she plays";
            // What she says about a game they're playing, from what happens in it rather than on a timer.
            comments = Setting("Comments", Commentary.PaceNames, 0, 938, "Game audio and supported game logs can still trigger reactions with Watch off. Chatty adds occasional screen looks when Watch is on.");
            commentsName = new Readout(comments);
            comments.Changed += delegate { if (syncing) return; commentsName.Text = Commentary.PaceNames[comments.Value]; capri.SetCommentPace(comments.Value); };
            // Her live reactions (F67), on by default, under Comments since they only run while her comments do.
            liveReactions = Switch("Live reactions", 0, 966, delegate { if (!syncing) capri.ToggleReactions(); });
            liveReactions.AccessibleName = "Live reactions. Quick lines on the right of a full-screen game when something happens, while her game comments run. Her Quiet key keeps them as text";
            // Game sounds (#234), under Live reactions: Off, big bursts of a game's sound stop counting, and hits, deaths and kills
            // still count.
            gameSoundLevel = Setting("Sound sensitivity", SensitivityNames, 0, 994, "Game sound sensitivity. Lower it if your headset is turned down but Windows is at 100% and she reacts to every sound; Off ignores game sounds");
            gameSoundLevelName = new Readout(gameSoundLevel);
            gameSoundLevel.Changed += delegate { if (syncing) return; gameSoundLevelName.Text = SensitivityNames[gameSoundLevel.Value]; capri.SetGameSoundSensitivity(gameSoundLevel.Value * 10); };
            intro.Switch = caughtUp.Switch = 68;
            int afterFastHands = Controls.Count;
            clipHead = Section("CLIPS >", 0, 1186);
            clipGames = Switch("Clip my games", 0, 1210, delegate { if (!syncing) capri.ToggleClips(); });
            clipGames.AccessibleName = "Clip my games. Keeps recent game video and PC sound in memory while the game is in front";
            clipMoments = Switch("Save big moments", 0, 1238, delegate { if (!syncing) capri.ToggleClipMoments(); });
            clipMoments.AccessibleName = "Save big moments. Turns on Clip my games; her game comments can save a clip using your default length";
            Caption("Save folder", 28, 1270, Type(9.5f), Rose);
            clipChoose = Make("Choose folder...", ValueAt, 1266, ValueWide, 22, delegate { PickClipFolder(); });
            clipChoose.AccessibleName = "Choose the folder for future clips";
            clipPath = Caption("", 28, 1294, small, Faint);
            clipPath.AutoSize = false;
            clipPath.AutoEllipsis = true;
            clipPath.Bounds = new Rectangle(28, 1294, 328, 20);
            clipsFolder = Make("Open clips folder", 28, 1322, 328, 22, delegate { capri.OpenClips(); });
            clipsFolder.AccessibleName = "Open your selected clips folder";
            clipLength = Setting("Default length", new[] { "15 s", "30 s", "45 s", "1 min", "1.5 min", "2 min" }, 0, 1350, "Default duration for clip that and automatic clips");
            clipRate = Setting("Frame rate", new[] { "Up to 15 fps", "Up to 24 fps", "Up to 30 fps", "Up to 60 fps" }, 0, 1378, "Target capture frame rate; may drop under load or the memory budget");
            clipSize = Setting("Resolution", new[] { "Auto", "Up to 480p", "Up to 720p", "Up to 1080p" }, 0, 1406, "Maximum clip resolution, keeping the game's shape without upscaling");
            clipBits = Setting("Video bitrate", new[] { "Auto", "2 Mbps", "4 Mbps", "8 Mbps", "12 Mbps", "20 Mbps" }, 0, 1434, "H.264 video bitrate target; higher values make larger files");
            foreach (Slider recording in new[] { clipLength, clipRate, clipSize, clipBits }) recording.Changed += delegate { SaveClipOptions(); };
            Label clipHint = Caption("FPS can drop under load or for longer clips.\nFolder changes apply to future clips.", 28, 1466, small, Faint);
            clipHint.AutoSize = false;
            clipHint.Bounds = new Rectangle(28, 1466, 328, 36);
            BuildWeather(1514);
            BuildDoomscroll(1642);
            BuildHerComputer(1770);
            BuildShard(1898);
            BuildScanner(1898 + ShardTall);
            BuildUninstall(1898 + ShardTall + ScannerTall);
            int gamesTo = Controls.Count;
            for (int belowHands = afterFastHands; belowHands < gamesTo; belowHands++) Controls[belowHands].Top -= 136;
            for (int talkSettingAt = afterWatchMemory; talkSettingAt < Controls.Count; talkSettingAt++)
                Controls[talkSettingAt].Top += (talkSettingAt >= afterFollowUps ? 56 : 28);
            for (int belowFollowUps = afterFollowUps; belowFollowUps < Controls.Count; belowFollowUps++)
                if (Controls[belowFollowUps].Left >= c) Controls[belowFollowUps].Top += Row * 2;
            for (int belowSize = afterNewRow; belowSize < Controls.Count; belowSize++)
                if (Controls[belowSize].Left >= c) Controls[belowSize].Top += Row;
            // Mainframe colours, Head pats, Pat stroke, Chaos when upset, Hologram, Legacy stand and the three jealousy rows each take a row under Mainframe size.
            for (int belowPats = afterPats; belowPats < Controls.Count; belowPats++)
                if (Controls[belowPats].Left >= c) Controls[belowPats].Top += Row * 9;
            for (int belowCare = afterCare; belowCare < Controls.Count; belowCare++)
                if (Controls[belowCare].Left >= c) Controls[belowCare].Top += Row * 10;
            // The hearing row, her Mainframe and Scanner keys' rows and Her voice in your mic's rows push GAMES down under KEYS too.
            for (int gameRow = gamesFrom; gameRow < gamesTo; gameRow++)
            {
                Controls[gameRow].Top += MixRows;
                underVoice.Add(new KeyValuePair<Control, int>(Controls[gameRow], Controls[gameRow].Top));
            }
            for (int belowStay = 0; belowStay < Controls.Count; belowStay++)
                if (Controls[belowStay].Left >= c && Controls[belowStay].Top > stayOnModel.Top) underStay.Add(new KeyValuePair<Control, int>(Controls[belowStay], Controls[belowStay].Top));
            for (int belowAnswers = afterAnswers; belowAnswers < Controls.Count; belowAnswers++)
                if (Controls[belowAnswers].Left < c) Controls[belowAnswers].Top += Row;
            for (int moved = 0; moved < underVoice.Count; moved++)
                if (underVoice[moved].Key.Left < c && Controls.IndexOf(underVoice[moved].Key) >= afterAnswers)
                    underVoice[moved] = new KeyValuePair<Control, int>(underVoice[moved].Key, underVoice[moved].Value + Row);
            for (int i = first; i < Controls.Count; i++)
            {
                Control control = Controls[i];
                pageLeft.Add(new KeyValuePair<Control, int>(control, control.Left));
                built[control] = control.Top;
                Scrolls(control);
                control.Left += Far;
                Reachable(control, false);
                // Clicking into anything else while a key is being picked keeps the old key, so typing in a box is never swallowed.
                control.Enter += delegate { if (capturing != 0 && control != confirmKeys && control != cancelKeys && control != clearKeys && control != PickedKey) CancelKeys(); };
            }
            BuildMods();
            Controls.Add(topRim);
            Controls.Add(bottomRim);
            topRim.BringToFront();
            bottomRim.BringToFront();
            PrepareHints();
            RememberLayout(this);
            Searching();
            Sync();
            Application.AddMessageFilter(this);
        }

        private static Button DialogButton(string text, int x, int y, int width, Color accent)
        {
            Button button = new Button { Text = text, Bounds = new Rectangle(x, y, width, 30), FlatStyle = FlatStyle.Flat, BackColor = Field, ForeColor = Neon.SheetInk, UseVisualStyleBackColor = false };
            button.FlatAppearance.BorderColor = accent;
            return button;
        }

        private void EditNotes(bool memories)
        {
            try
            {
                if (!memories) { capri.OpenFiles(1); return; }
                using (NoteWindow dialog = new NoteWindow(Brain.OpenNote(memories), "Her memories")) dialog.ShowDialog(this);
            }
            catch (System.IO.IOException) { Notice.Tell(this, "Couldn't read this note. Try opening it again.", "Her notes", true); }
            catch (UnauthorizedAccessException) { Notice.Tell(this, "Couldn't read this note. Check access to its folder.", "Her notes", true); }
        }

        private void ShowGameNotes()
        {
            using (Form dialog = new Form())
            {
                dialog.Text = "Game controls";
                dialog.AutoScaleMode = AutoScaleMode.Dpi;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ShowInTaskbar = false;
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.MaximizeBox = dialog.MinimizeBox = false;
                dialog.BackColor = Ground;
                dialog.ForeColor = White;
                dialog.Font = Look.Mono(10f, FontStyle.Regular, GraphicsUnit.Point);
                dialog.ClientSize = new Size(480, 172);
                Label label = new Lettering { Text = "Game name", Bounds = new Rectangle(16, 16, 448, 20) };
                TextBox game = new TextBox { Text = GameNotes.Name(Hands.GameOpen()), Bounds = new Rectangle(16, 42, 448, 24), BackColor = Field, ForeColor = White, BorderStyle = BorderStyle.FixedSingle, AccessibleName = "Game name for controls" };
                Label note = new Lettering { Text = "She reads these controls before each game job.", Bounds = new Rectangle(16, 78, 448, 30), ForeColor = Faint };
                Button edit = DialogButton("Edit controls", 16, 122, 128, Cyan);
                Button close = DialogButton("Close", 364, 122, 100, Border);
                edit.Click += delegate
                {
                    if (GameNotes.Name(game.Text).Length == 0) { note.Text = "Enter the game's name first."; return; }
                    try
                    {
                        using (NoteWindow page = new NoteWindow(GameNotes.OpenControls(game.Text), "Game controls")) page.ShowDialog(dialog);
                    }
                    catch (System.IO.IOException) { note.Text = "Couldn't read these controls. Check the game's name and folder."; }
                    catch (UnauthorizedAccessException) { note.Text = "Couldn't read these controls. Check access to their folder."; }
                };
                close.Click += delegate { dialog.Close(); };
                dialog.AcceptButton = edit;
                dialog.CancelButton = close;
                dialog.Controls.AddRange(new Control[] { label, game, note, edit, close });
                dialog.ShowDialog(this);
            }
        }

        internal ContextMenuStrip MiniChoices()
        {
            ContextMenuStrip games = Dropdown();
            games.Items.Add(Choice("Music", false, delegate { capri.PlayMyMusic(); }));
            games.Items.Add(new ToolStripSeparator());
            ContextMenuStrip rounds = Dropdown();
            rounds.ShowItemToolTips = false;
            rounds.Font = games.Font;
            games.FontChanged += delegate { if (!rounds.IsDisposed) rounds.Font = games.Font; };
            games.Disposed += delegate { if (!rounds.IsDisposed) rounds.Dispose(); };
            var hideAndSeek = new ToolStripMenuItem("Hide-and-seek") { DropDown = rounds };
            hideAndSeek.DropDownItems.Add(Choice("Start a round", false, delegate { capri.PlayWindowHideAndSeek(); }));
            ToolStripMenuItem hint = Choice("Get a hint", false, delegate { capri.HideAndSeekHint(); });
            ToolStripMenuItem end = Choice("End this round", false, delegate { capri.EndHideAndSeek(); });
            hideAndSeek.DropDownItems.Add(hint);
            hideAndSeek.DropDownItems.Add(end);
            hideAndSeek.DropDownOpening += delegate { hint.Enabled = end.Enabled = capri.HideAndSeekPlaying; };
            games.Items.Add(hideAndSeek);
            string[] names = { "chess", "connect_four", "tic_tac_toe", "rock_paper_scissors" };
            string[] titles = { "Chess", "Connect four", "Tic-tac-toe", "Rock, paper, scissors" };
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                games.Items.Add(Choice(titles[i], false, delegate { capri.PlayMini(name); }));
            }
            return games;
        }

        internal ContextMenuStrip ShowMiniGames()
        {
            if (miniMenu == null) miniMenu = MiniChoices();
            GlassShowMenu(miniMenu, miniGames);
            return miniMenu;
        }

        private void SaveClipOptions()
        {
            if (syncing) return;
            capri.SetClipOptions(ClipSettings.Lengths[clipLength.Value], ClipSettings.Rates[clipRate.Value], ClipSettings.Sizes[clipSize.Value], ClipSettings.Bitrates[clipBits.Value]);
        }

        private void PickClipFolder()
        {
            using (FolderBrowserDialog picker = new FolderBrowserDialog())
            {
                picker.Description = "Choose where future Capri clips are saved";
                picker.SelectedPath = capri.ClipOptions.Folder;
                picker.ShowNewFolderButton = true;
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                string problem = capri.SetClipFolder(picker.SelectedPath);
                if (problem != null) MessageBox.Show(this, problem, "Clips", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        internal void PickDecisionFolder()
        {
            using (FolderBrowserDialog picker = new FolderBrowserDialog())
            {
                picker.Description = "Choose where Capri stores the Nemotron 3.5 Decision model (needs ~5.5 GB free)";
                string current = capri.DecisionFolderPath;
                if (!string.IsNullOrEmpty(current) && System.IO.Directory.Exists(current)) picker.SelectedPath = current;
                picker.ShowNewFolderButton = true;
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                string problem = capri.SetDecisionFolder(picker.SelectedPath);
                if (problem != null) MessageBox.Show(this, problem, "Fast decision model", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private static Label Heading(string text, int y) { return new Lettering { Text = text, Bounds = new Rectangle(16, y, 488, 18), ForeColor = Neon.Amber, Font = Look.Mono(9f, FontStyle.Bold, GraphicsUnit.Point) }; }

        private static Label Hint(string text, int y, int height) { return new Lettering { Text = text, Bounds = new Rectangle(16, y, 488, height), ForeColor = Neon.SheetDim }; }

        // Memory vault, under HABITS: her notes can live in their Obsidian vault.
        private void ShowMemoryVault()
        {
            using (Form dialog = new Form())
            {
                dialog.SuspendLayout();
                dialog.AutoScaleMode = AutoScaleMode.None;
                dialog.Text = "Obsidian memory vault";
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.MaximizeBox = false;
                dialog.MinimizeBox = false;
                dialog.ShowInTaskbar = false;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.BackColor = Neon.Sheet;
                dialog.ForeColor = Neon.SheetInk;
                dialog.Font = Look.Mono(9f, FontStyle.Regular, GraphicsUnit.Point);
                dialog.ClientSize = new Size(520, 236);
                // Their own Obsidian vaults, read from Obsidian's list on this PC: picking one keeps her memories in its Capri Memories note.
                List<KeyValuePair<string, string>> vaults = Companion.ObsidianVaults();
                List<string> vaultNotes = new List<string> { "" };
                ComboBox vault = new ComboBox { Bounds = new Rectangle(16, 44, 368, 24), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Field, ForeColor = Neon.SheetInk };
                vault.AccessibleName = "Which Obsidian vault her memories go in";
                vault.Items.Add("Her own notes (no vault)");
                foreach (KeyValuePair<string, string> found in vaults) { vault.Items.Add("Vault: " + found.Key); vaultNotes.Add(System.IO.Path.Combine(found.Value, Companion.VaultNote)); }
                Action showVault = delegate
                {
                    string current = Companion.NotesIn(capri.Vault);
                    int at = current == null ? 0 : vaultNotes.FindIndex(delegate(string note) { return string.Equals(note, current, StringComparison.OrdinalIgnoreCase); });
                    if (at < 0)
                    {
                        // A note they picked with Browse stays as its own choice.
                        at = vaultNotes.FindIndex(1, delegate(string note) { return note.StartsWith("|", StringComparison.Ordinal); });
                        if (at < 0) { vault.Items.Add(""); vaultNotes.Add(""); at = vaultNotes.Count - 1; }
                        vault.Items[at] = "Note: " + System.IO.Path.GetFileName(current);
                        vaultNotes[at] = "|" + current;
                    }
                    vault.SelectedIndex = at;
                };
                bool showing = true;
                showVault();
                showing = false;
                Button pickVault = DialogButton("Browse", 392, 42, 112, Neon.SheetDim);
                Label vaultNote = Hint(capri.Vault.Length > 0 ? capri.VaultHere ? "She saves her memories to " + System.IO.Path.GetFileName(Companion.NotesIn(capri.Vault)) + "." : "That vault wasn't there when she started, so she's using her own notes." : vaults.Count > 0 ? "Pick one of your Obsidian vaults and her memories go in a Capri Memories note there." : "No Obsidian vaults found on this PC. Open one in Obsidian first, or Browse to a note.", 78, 34);
                Action<string> useVault = delegate(string chosen)
                {
                    vaultNote.Text = capri.SetVault(chosen);
                    showing = true;
                    showVault();
                    showing = false;
                };
                vault.SelectedIndexChanged += delegate { if (!showing && vault.SelectedIndex >= 0) useVault(vaultNotes[vault.SelectedIndex].TrimStart('|')); };
                pickVault.Click += delegate
                {
                    // A save box, so they can pick a note already in a vault or type a new one's name.
                    using (SaveFileDialog picker = new SaveFileDialog { Title = "Pick the note her memories go in", Filter = "Notes (*.md)|*.md", DefaultExt = "md", AddExtension = true, OverwritePrompt = false, CheckPathExists = true, FileName = Companion.VaultNote })
                    {
                        string current = Companion.NotesIn(capri.Vault);
                        if (current == null && vaults.Count > 0) current = System.IO.Path.Combine(vaults[0].Value, Companion.VaultNote);
                        if (current != null && System.IO.Directory.Exists(System.IO.Path.GetDirectoryName(current))) { picker.InitialDirectory = System.IO.Path.GetDirectoryName(current); picker.FileName = System.IO.Path.GetFileName(current); }
                        if (picker.ShowDialog(dialog) == DialogResult.OK) useVault(picker.FileName);
                    }
                };
                Button close = DialogButton("Close", 404, 190, 100, Neon.SheetDim);
                close.Click += delegate { dialog.Close(); };
                CheckBox retention = new CheckBox { Bounds = new Rectangle(16, 116, 480, 22), Text = "Limit chat history", ForeColor = Neon.SheetInk, BackColor = Color.Transparent, FlatStyle = FlatStyle.Flat, Checked = capri.LimitsHistory, AccessibleName = "Limit chat history" };
                bool syncing = false;
                retention.CheckedChanged += delegate
                {
                    if (syncing) return;
                    capri.SetHistoryLimit(retention.Checked);
                    if (retention.Checked != capri.LimitsHistory)
                    {
                        syncing = true;
                        retention.Checked = capri.LimitsHistory;
                        syncing = false;
                    }
                };
                Label historyNote = Hint("On launch: remove chats after 7 days and transcripts after 1 year.", 142, 34);
                dialog.CancelButton = close;
                dialog.Controls.AddRange(new Control[] { Heading("MEMORY VAULT >", 12), vault, pickVault, vaultNote, retention, historyNote, close });
                Fit(dialog);
                dialog.ShowDialog(this);
            }
        }

        // A section's band and title. x is 0 for the left column or Column for the right; the band spans the column.
        private Head Section(string title, int x, int y) { return Heading(this, title, new Point(28 + x, y), Type(10f, true), White, 352); }

        // A heading on any of her windows: a section's band and title, or with no span a window's own big red title.
        private static Head Heading(Control window, string text, Point at, Font font, Color colour, int span)
        {
            Head head = new Head();
            head.Text = text;
            head.Font = font;
            head.ForeColor = colour;
            head.BackColor = Ground;
            head.Span = span;
            head.Location = at;
            window.Controls.Add(head);
            return head;
        }

        // A setting's name, on the left of its row.
        private Label Named(string name, int x, int y) { return Caption(name, 28 + x, y + 6, Font, Rose); }

        // A setting with a slider: its name on the left of its row and its value's box on the right.
        private Slider Setting(string name, string[] steps, int x, int y, string spoken)
        {
            Label label = Named(name, x, y);
            Slider slider = new Slider(steps);
            slider.Font = Type(9.5f);
            slider.Bounds = new Rectangle(ValueAt + x, y + 3, ValueWide, 22);
            slider.AccessibleName = spoken;
            Controls.Add(slider);
            Explain(slider, name, "Mainframe.cs", label);
            return slider;
        }

        // An on or off setting's whole row: its name, then OFF and ON.
        private Toggle Switch(string name, int x, int y, EventHandler changed)
        {
            Toggle toggle = new Toggle();
            toggle.Text = name;
            toggle.Font = Font;
            toggle.Bounds = new Rectangle(28 + x, y + 3, 328, 22);
            toggle.CheckedChanged += changed;
            Controls.Add(toggle);
            Explain(toggle, name, Array.IndexOf(Care.Names, name) >= 0 ? "Care.cs" : "Mainframe.cs");
            return toggle;
        }

        private static string CareTimeName(CareKind kind, int time)
        {
            if (kind == CareKind.Late) return (time % 12 == 0 ? 12 : time % 12) + (time < 12 ? " am" : " pm");
            return time % 60 == 0 ? time / 60 + " h" : time + " min";
        }

        private void ChooseCareTime(CareKind kind)
        {
            CareChoices(kind);
            Key careButton = careTimes[(int)kind];
            GlassShowMenu(careMenu, careButton);
        }

        private static int[] CareSteps(CareKind kind)
        {
            return kind == CareKind.Late ? new[] { 21, 22, 23, 0, 1, 2, 3, 4, 5 } : kind == CareKind.Meal ? new[] { 180, 240, 300, 360, 480 } : new[] { 15, 25, 30, 45, 60, 90, 120, 180, 240 };
        }

        private void CareChoices(CareKind kind)
        {
            careMenu.Items.Clear();
            foreach (int careChoice in CareSteps(kind))
            {
                int careValue = careChoice;
                ToolStripMenuItem careItem = new ToolStripMenuItem(CareTimeName(kind, careValue));
                careItem.Checked = capri.CareTime(kind) == careValue;
                careItem.Click += delegate { capri.SetCareTime(kind, careValue); };
                careMenu.Items.Add(careItem);
            }
        }

        private void UseNickname()
        {
            capri.SetNickname(nickname.Box.Text);
            nickname.Box.Text = capri.Nickname;
        }

        internal string NicknameShown { get { return nickname.Box.Text; } }

        internal void TypeNickname(string typed) { nickname.Box.Text = typed; UseNickname(); }

        private void UseCustom()
        {
            customNote.Text = capri.ChooseCustomModel(custom.Box.Text, lastInstalled);
        }

        internal void TypeCustomModel(string name) { custom.Box.Text = name; UseCustom(); }

        private void UseLocalAddress()
        {
            customNote.Text = capri.SetLocalAddress(localAddress.Box.Text);
            localAddress.Box.Text = capri.LocalAddress;
        }

        internal void TypeLocalAddress(string address) { localAddress.Box.Text = address; UseLocalAddress(); }

        internal string LocalAddressShown { get { return localAddress.Box.Text; } }

        // Whether her settings page shows its advanced settings, and whether her language menu has a language ticked, for her
        // settings tool's check.
        internal bool AdvancedShown { get { return !simple; } }
        internal bool LanguageIs(string language)
        {
            bool found = false;
            foreach (ToolStripMenuItem item in LanguageItems(languageMenu.Items))
                if ((string)item.Tag == language) { if (!item.Checked) return false; found = true; }
            return found;
        }

        // A language's native name, then its English one when they differ, like 日本語 (Japanese).
        internal static string LanguageName(string language)
        {
            for (int row = 0; row < Brain.Languages.GetLength(0); row++) if (Brain.Languages[row, 1] == language) return LanguageName(row);
            return language;
        }

        private static string LanguageName(int row)
        {
            string name = Brain.Languages[row, 0], english = Brain.Languages[row, 1];
            return name == english ? name : name + " (" + english + ")";
        }

        private ToolStripMenuItem LanguageItem(int row)
        {
            string picked = Brain.Languages[row, 1];
            ToolStripMenuItem item = Choice(LanguageName(row), false, delegate { capri.SetLanguage(picked); capri.ShowFreeVoices(); Sync(); });
            item.Tag = picked;
            return item;
        }

        internal static IEnumerable<ToolStripMenuItem> LanguageItems(ToolStripItemCollection items)
        {
            foreach (ToolStripItem entry in items)
            {
                ToolStripMenuItem item = entry as ToolStripMenuItem;
                if (item == null) continue;
                yield return item;
                if (item.HasDropDownItems)
                    foreach (ToolStripMenuItem child in LanguageItems(item.DropDownItems)) yield return child;
            }
        }

        private void FillLanguages(Rectangle area)
        {
            // A group's menu is one of her own dropdowns, which WinForms doesn't dispose with its item. Left behind, it stayed in
            // Dropdowns holding a font FitLanguages had already disposed, and the next look change threw "Parameter is not valid".
            List<ToolStripDropDown> groups = new List<ToolStripDropDown>();
            foreach (ToolStripMenuItem item in LanguageItems(languageMenu.Items)) if (item.HasDropDownItems) groups.Add(item.DropDown);
            while (languageMenu.Items.Count > 0) languageMenu.Items[0].Dispose();
            foreach (ToolStripDropDown group in groups) group.Dispose();
            languageMenu.Font = Font;
            if (languageFont != null) { languageFont.Dispose(); languageFont = null; }
            languageMenu.Items.Add(LanguageItem(0));
            languageCurrent = Choice("", true, delegate { capri.SetLanguage((string)languageCurrent.Tag); capri.ShowFreeVoices(); Sync(); });
            languageMenu.Items.Add(languageCurrent);
            languageMenu.Items.Add(new ToolStripSeparator());
            List<int> rows = new List<int>();
            for (int i = 1; i < Brain.Languages.GetLength(0); i++) rows.Add(i);
            rows.Sort(delegate(int a, int b) { return StringComparer.OrdinalIgnoreCase.Compare(Brain.Languages[a, 1], Brain.Languages[b, 1]); });
            LanguageRows(languageMenu, rows, area, true);
            SyncLanguages();
            bool current = languageCurrent.Available;
            languageCurrent.Available = true;
            FitLanguages(area);
            languageCurrent.Available = current;
        }

        private void LanguageRows(ToolStripDropDown menu, List<int> rows, Rectangle area, bool root) { LanguageRows(menu, rows, area, root, LanguageItem, languageMenu); }

        private void LanguageRows(ToolStripDropDown menu, List<int> rows, Rectangle area, bool root, Func<int, ToolStripMenuItem> make, ContextMenuStrip top)
        {
            if (!root)
            {
                foreach (int row in rows) menu.Items.Add(make(row));
                if (menu.GetPreferredSize(Size.Empty).Height <= area.Height - 4 || rows.Count == 1) return;
                while (menu.Items.Count > 0) menu.Items[0].Dispose();
            }
            int count = (rows.Count + 3) / 4;
            for (int start = 0; start < rows.Count; start += count)
            {
                List<int> part = rows.GetRange(start, Math.Min(count, rows.Count - start));
                if (part.Count == 1) { menu.Items.Add(make(part[0])); continue; }
                ToolStripMenuItem group = Choice(Brain.Languages[part[0], 1] + " - " + Brain.Languages[part[part.Count - 1], 1], false, null);
                ContextMenuStrip drop = Dropdown();
                drop.Opened += delegate { KeepMenu(drop, top); };
                group.DropDown = drop;
                menu.Items.Add(group);
                LanguageRows(drop, part, area, false, make, top);
            }
        }

        private void FitLanguages(Rectangle area) { FitMenu(languageMenu, area, ref languageFont); }

        private void FitMenu(ContextMenuStrip menu, Rectangle area, ref Font kept)
        {
            for (;;)
            {
                Size size = menu.GetPreferredSize(Size.Empty);
                foreach (ToolStripMenuItem item in LanguageItems(menu.Items))
                    if (item.HasDropDownItems)
                    {
                        Size child = item.DropDown.GetPreferredSize(Size.Empty);
                        size = new Size(Math.Max(size.Width, child.Width), Math.Max(size.Height, child.Height));
                    }
                if (size.Width <= area.Width - 4 && size.Height <= area.Height - 4 || menu.Font.SizeInPoints <= 1f) return;
                float ratio = Math.Min((area.Width - 4f) / size.Width, (area.Height - 4f) / size.Height);
                Font font = new Font(Font.FontFamily, Math.Max(1f, menu.Font.SizeInPoints * ratio * 0.9f), Font.Style, GraphicsUnit.Point);
                menu.Font = font;
                foreach (ToolStripMenuItem item in LanguageItems(menu.Items)) if (item.HasDropDownItems) item.DropDown.Font = font;
                if (kept != null) kept.Dispose();
                kept = font;
            }
        }

        private static Point LanguageAt(Point at, Size size, Rectangle area)
        {
            return new Point(Math.Max(area.Left, Math.Min(at.X, area.Right - size.Width)), Math.Max(area.Top, Math.Min(at.Y, area.Bottom - size.Height)));
        }

        private void KeepLanguageMenu(ToolStripDropDown menu) { KeepMenu(menu, languageMenu); }

        private void KeepMenu(ToolStripDropDown menu, ContextMenuStrip top)
        {
            // On the screen of whatever opened it: the Language row, or the setup card while the Mainframe is hidden or elsewhere.
            Control under = top.SourceControl;
            menu.Location = LanguageAt(menu.Location, menu.Size, Screen.FromControl(under == null ? this : under.FindForm() ?? this).WorkingArea);
        }

        internal ContextMenuStrip ShowLanguages()
        {
            return ShowLanguages(languages);
        }

        // The language menu under a button: the Mainframe's Language row, or the setup card's.
        internal ContextMenuStrip ShowLanguages(Control under)
        {
            return ShowLanguages(under, (GlassMenuHere(under) ? Screen.FromPoint(Cursor.Position) : Screen.FromControl(under.FindForm() ?? this)).WorkingArea);
        }

        // The same with the screen room given, so the smoke can try a 1366 x 768 screen on any PC.
        internal ContextMenuStrip ShowLanguages(Control under, Rectangle area)
        {
            DismissHint();
            languageMenu.Close();
            FillLanguages(area);
            bool glass = GlassMenuHere(under);
            Point at = LanguageAt(glass ? Cursor.Position : under.PointToScreen(new Point(0, under.Height)), languageMenu.GetPreferredSize(Size.Empty), area);
            if (glass) languageMenu.Show(at);
            else languageMenu.Show(under, under.PointToClient(at));
            return languageMenu;
        }

        private void SyncLanguages()
        {
            string language = capri.Language;
            int row = 0;
            for (int i = 0; i < Brain.Languages.GetLength(0); i++) if (Brain.Languages[i, 1] == language) { row = i; break; }
            languages.Text = Brain.Languages[row, 0];
            languageCurrent.Text = LanguageName(row);
            languageCurrent.Tag = Brain.Languages[row, 1];
            languageCurrent.Available = row != 0;
            foreach (ToolStripMenuItem item in LanguageItems(languageMenu.Items)) item.Checked = (string)item.Tag == language;
            languages.Invalidate();
            if (languageMenu.Visible) KeepLanguageMenu(languageMenu);
        }

        private ToolStripMenuItem AnswerItem(string text, string picked)
        {
            ToolStripMenuItem item = Choice(text, false, delegate { capri.SetReplyLanguage(picked); capri.ShowFreeVoices(); Sync(); });
            item.Tag = picked ?? LanguagePair.Same;
            return item;
        }

        private ToolStripMenuItem AnswerItem(int row) { return AnswerItem(LanguageName(row), Brain.Languages[row, 1]); }

        private void FillAnswers(Rectangle area)
        {
            List<ToolStripDropDown> groups = new List<ToolStripDropDown>();
            foreach (ToolStripMenuItem item in LanguageItems(answerMenu.Items)) if (item.HasDropDownItems) groups.Add(item.DropDown);
            while (answerMenu.Items.Count > 0) answerMenu.Items[0].Dispose();
            foreach (ToolStripDropDown group in groups) group.Dispose();
            answerMenu.Font = Font;
            if (answerFont != null) { answerFont.Dispose(); answerFont = null; }
            answerMenu.Items.Add(AnswerItem(LanguagePair.SameName, null));
            answerMenu.Items.Add(AnswerItem(LanguagePair.AutoName, LanguagePair.Auto));
            answerMenu.Items.Add(new ToolStripSeparator());
            answerMenu.Items.Add(AnswerItem(0));
            List<int> rows = new List<int>();
            for (int i = 1; i < Brain.Languages.GetLength(0); i++) rows.Add(i);
            rows.Sort(delegate(int a, int b) { return StringComparer.OrdinalIgnoreCase.Compare(Brain.Languages[a, 1], Brain.Languages[b, 1]); });
            LanguageRows(answerMenu, rows, area, true, AnswerItem, answerMenu);
            SyncAnswers();
            FitMenu(answerMenu, area, ref answerFont);
        }

        internal ContextMenuStrip ShowAnswers() { return ShowAnswers(answers, (GlassMenuHere(answers) ? Screen.FromPoint(Cursor.Position) : Screen.FromControl(this)).WorkingArea); }

        internal ContextMenuStrip ShowAnswers(Control under, Rectangle area)
        {
            DismissHint();
            answerMenu.Close();
            FillAnswers(area);
            bool glass = GlassMenuHere(under);
            Point at = LanguageAt(glass ? Cursor.Position : under.PointToScreen(new Point(0, under.Height)), answerMenu.GetPreferredSize(Size.Empty), area);
            if (glass) answerMenu.Show(at);
            else answerMenu.Show(under, under.PointToClient(at));
            return answerMenu;
        }

        private void SyncAnswers()
        {
            string picked = capri.ReplyLanguage, tag = picked ?? LanguagePair.Same;
            int row = -1;
            for (int i = 0; i < Brain.Languages.GetLength(0); i++) if (Brain.Languages[i, 1] == picked) { row = i; break; }
            answers.Text = picked == null ? LanguagePair.SameName : picked == LanguagePair.Auto ? LanguagePair.Auto : row < 0 ? picked : Brain.Languages[row, 0];
            foreach (ToolStripMenuItem item in LanguageItems(answerMenu.Items)) item.Checked = (string)item.Tag == tag;
            answers.Invalidate();
            if (answerMenu.Visible) KeepMenu(answerMenu, answerMenu);
        }

        internal bool AnswerIs(string picked)
        {
            bool found = false;
            foreach (ToolStripMenuItem item in LanguageItems(answerMenu.Items))
                if ((string)item.Tag == (picked ?? LanguagePair.Same)) { if (!item.Checked) return false; found = true; }
            return found;
        }

        internal string AnswerShown { get { return answers.Text; } }

        internal int[] YouTops { get { return new[] { languages.Top, answers.Top, nickname.Top }; } }

        internal string LanguageShown { get { return languages.Text; } }

        internal bool SettingsShown { get { return paged; } }

        internal string BrainKindShown { get { return brainKind.Text; } }

        internal void CheckPlanPages(List<string> checks, string output, Action<int> use)
        {
            bool wasSettings = paged, wasShown = Visible, wasFallback = layoutFallback;
            int wasDpi = layoutDpi, wasText = layoutText, wasSize = capri.MainframeSize, wasScroll = pageScroll;
            Point wasAt = WindowState == FormWindowState.Normal ? Location : RestoreBounds.Location;
            FormWindowState wasState = WindowState;
            string[] names = { "key-only", "plan-only", "both-key", "both-plan", "chatgpt-plan-only", "both-chatgpt-plan" };
            try
            {
                Restore();
                SizeMainframe(100);
                ShowSettings(false);
                System.IO.Directory.CreateDirectory(output);
                foreach (int percent in new[] { 100, 150, 200 })
                {
                    LayoutScale(percent * 96 / 100, 100);
                    Dictionary<Control, Rectangle> first = new Dictionary<Control, Rectangle>();
                    Size page = Size.Empty;
                    for (int state = 0; state < names.Length; state++)
                    {
                        use(state);
                        string problem = TiersProblem ?? TextFits() ?? Overlap();
                        if (problem != null) throw new Exception("BRAIN " + names[state] + " doesn't fit at " + percent + "%: " + problem);
                        bool plan = state == 1 || state >= 3;
                        string expectedBadge = plan ? "Plan" : "Paid";
                        if (brainKind.Text != expectedBadge || !models.Visible) throw new Exception("The BRAIN card badge or model picker missed " + expectedBadge + ".");
                        if (!changeBrain.TabStop || !changeBrain.Focus() || !models.TabStop) throw new Exception("Change or model cannot be reached by keyboard.");
                        if (state == 0)
                        {
                            foreach (Control control in Controls) first[control] = control.Bounds;
                            page = ClientSize;
                        }
                        else
                        {
                            foreach (KeyValuePair<Control, Rectangle> control in first)
                            {
                                if (control.Key == models) continue;
                                if (control.Key.Location != control.Value.Location || control.Key != brainNote && control.Key.Size != control.Value.Size) throw new Exception("Changing the brain choice moved another control.");
                            }
                            if (ClientSize != page) throw new Exception("Changing the brain choice resized the page.");
                        }
                        SaveBrainPicture(output, "brain-" + names[state] + "-" + percent);
                    }
                }
                checks.Add("PASS API key and plan BRAIN pages fit at 100%, 150% and 200%; the badge reflects Plan/Paid, other controls stay put, and PNGs are saved for each state");
            }
            finally
            {
                LayoutScale(wasDpi, wasText, wasFallback);
                SizeMainframe(wasSize);
                ShowSettings(wasSettings);
                ScrollPage(wasScroll);
                Location = wasAt;
                WindowState = wasState;
                if (!wasShown) Hide();
            }
        }

        internal string SizeStatus { get { return sizeName.Text; } }

        internal bool TypingShown { get { return typing.Checked; } }

        internal bool ListenCapriShown { get { return listenCapri.Checked; } }

        internal void ShowCallApp()
        {
            GlassPoke();
            bool was = syncing;
            syncing = true;
            callMode.Checked = capri.CallModeOn;
            syncing = was;
            if (mixSheet != null && !mixSheet.IsDisposed) mixSheet.Sync();
        }

        internal string CallModeFits()
        {
            if (callMode.Left < 0 || callMode.Right > Scaled(356) || callMode.Top < hearingChoice.Bottom || callMode.Bottom > voiceInMic.Top) return "Call mode is outside its space.";
            foreach (Control other in Controls)
                if (callMode != other && other.Visible && other.Left < Scaled(Column) && !(other is Label && other.Text.Length == 0) && callMode.Bounds.IntersectsWith(other.Bounds)) return "Call mode overlaps " + other.AccessibleName + ".";
            if (TextRenderer.MeasureText(callMode.Text, callMode.Font, Size.Empty, TextFormatFlags.NoPadding).Width > callMode.NameRoom) return "Call mode does not fit.";
            return null;
        }

        internal string CallModeAt(float scale)
        {
            float was = Zoom;
            try { Rezoom(scale / DeviceScale() / TextScale()); ShowSettings(true); return CallModeFits(); }
            finally { Rezoom(was); }
        }

        internal void FlipListenCapri() { listenCapri.Checked = !listenCapri.Checked; }

        // MOVES' and KEYS' controls with their tops as built.
        private readonly List<KeyValuePair<Control, int>> underVoice = new List<KeyValuePair<Control, int>>();
        private readonly List<KeyValuePair<Control, int>> underStay = new List<KeyValuePair<Control, int>>();
        private int stayLifted;

        // Stay on my model only does anything while an NVIDIA brain is in use, so its row shows then. Without it, the rows under it
        // move up into its place.
        private void ShowStay()
        {
            bool was = syncing, nvidia = capri.NvidiaBrain;
            syncing = true;
            stayOnModel.Visible = nvidia;
            stayOnModel.Checked = capri.StayOnModel;
            syncing = was;
            int lift = nvidia ? 0 : Row;
            if (lift == stayLifted) return;
            stayLifted = lift;
            int back = ShownScroll;
            ScrollPage(0);
            CloseGaps();
            ScrollPage(back);
        }

        // Without a cable the switch can't go on: the note credits VB-CABLE with a link to its page, and the line under it says it's
        // needed, then where VB-Audio's setup is at. With Steam's mic only, the note says VB-CABLE usually sounds better and Get
        // VB-CABLE stays (a tester's Steam mic sounded bad to their friends, 4 Nov). With VB-CABLE, the note says to pick CABLE
        // Output, and the line says to turn it on when Windows has it off, or while it's on what's wrong, if anything. The switch
        // still goes off if the cable went away while it was on.
        internal void ShowVoiceInMic()
        {
            bool was = syncing, cable = capri.CableReady, on = capri.VoiceInMic;
            bool vb = capri.VbCableReady;
            string problem = capri.VoiceInMicProblem, setup = capri.CableSetupLine;
            syncing = true;
            voiceInMic.Checked = on;
            voiceInMic.Enabled = cable || on;
            micLoudness.Value = (capri.MicLoudness - 50) / 10;
            syncing = was;
            voiceInMicNote.Text = cable ? MicMix.PickLine(capri.CableEnd) : CableSetup.Credit;
            voiceInMicNote.Cursor = cable ? Cursors.Default : Look.Hand;
            voiceInMicState.Text = setup != null ? setup : problem != null ? problem : !cable ? MicMix.Missing : capri.CableFarOff ? MicMix.OffLine(capri.CableEnd) : "";
            voiceInMicState.ForeColor = cable ? Hot : Faint;
            // Visible reads false while Settings isn't on screen, so the width goes by what it was set to.
            cableOffered = !vb && !capri.CableSetupOpen;
            cableKey.Visible = cableOffered;
            FitMixInput();
            Retext(mixInput, "Input: " + (capri.MixInputName ?? "no mic found"));
            Retext(mixOutput, "Output: " + (cable ? MicMix.EndOf(capri.MixOutput) : "none yet"));
            GlassSyncMix();
            voiceInMic.Invalidate();
            voiceInMicNote.Invalidate();
            voiceInMicState.Invalidate();
            if (mixSheet != null && !mixSheet.IsDisposed && mixSheet.Visible) mixSheet.Sync();
        }

        private bool cableOffered;

        // Input ends just before Get VB-CABLE (at 244) or runs the whole column. It goes by the built layout, since Settings moves
        // hidden pages' controls off to the side, and a new Mainframe size puts every control back as built, so Rezoom calls
        // this again.
        private void FitMixInput() { mixInput.Width = Scaled(cableOffered ? 208 : 328); }

        private static void Retext(Control control, string text)
        {
            if (control.Text == text) return;
            control.Text = text;
            control.Invalidate();
        }

        private Control[] MixControls { get { return new Control[] { voiceInMic, voiceInMicNote, voiceInMicState, cableKey, mixInput, mixOutput, mixHow, micLoudnessName, micLoudness }; } }

        internal string MicLoudnessShown { get { return micLoudness.Shown; } }

        internal void SlideMicLoudness(int index) { micLoudness.Slide(index); }

        // Her mix's Input and Output menus open at once and look in the background too, like VOICE's Mic menu (#100).
        private bool mixInputsWaiting, mixOutputsWaiting;
        internal const string CheckingCables = "Still checking your virtual mics...";

        // Her mix's Input: the mic her ears use, or one of its own. Never a cable's far end, which carries her voice.
        private void ShowMixInputs(Control under)
        {
            MixInputChoices(null);
            GlassShowMenu(mixInputMenu, under);
            capri.LookMics();
        }

        private void MixInputChoices(List<Mic> all)
        {
            string chosen = capri.MixInputPick;
            List<Mic> found = all == null ? null : all.FindAll(delegate(Mic mic) { return !MicMix.IsCableOut(mic.Name); });
            mixInputsWaiting = found == null;
            mixInputMenu.Items.Clear();
            mixInputMenu.Items.Add(Choice("Same as her ears (VOICE > Mic)", found == null ? string.IsNullOrEmpty(chosen) : Ears.Find(chosen, found) == null, delegate { mixInputsWaiting = false; capri.ChooseMixInput(null); }));
            if (found == null) { mixInputMenu.Items.Add(new ToolStripSeparator()); mixInputMenu.Items.Add(Checking(CheckingMics)); return; }
            if (found.Count > 0) mixInputMenu.Items.Add(new ToolStripSeparator());
            foreach (Mic mic in found)
            {
                string id = mic.Id;
                mixInputMenu.Items.Add(Choice(mic.Name, id == chosen, delegate { mixInputsWaiting = false; capri.ChooseMixInput(id); }));
            }
        }

        // Her mix's Output: VB-CABLE's or Steam's virtual mic, by the name Discord lists it under, or VB-CABLE's setup.
        private void ShowMixOutputs(Control under)
        {
            MixOutputItems(null);
            GlassShowMenu(mixOutputMenu, under);
            capri.LookMixOutputs();
        }

        // Her look at your virtual mics is back, so an Output menu that's still checking fills in.
        internal void ShowMixChoices() { if (mixOutputsWaiting || glassSections != null) MixOutputItems(capri.MixChoices); }

        private void MixOutputItems(List<Companion.MixChoice> cables)
        {
            string chosen = capri.MixOutputPick;
            bool vb = false;
            mixOutputsWaiting = cables == null;
            mixOutputMenu.Items.Clear();
            mixOutputMenu.Items.Add(Choice("Automatic: VB-CABLE, else Steam's", cables == null ? string.IsNullOrEmpty(chosen) : cables.Find(delegate(Companion.MixChoice each) { return each.Cable.Id == chosen; }) == null, delegate { mixOutputsWaiting = false; capri.ChooseMixOutput(null); }));
            if (cables == null) { mixOutputMenu.Items.Add(new ToolStripSeparator()); mixOutputMenu.Items.Add(Checking(CheckingCables)); return; }
            if (cables.Count > 0) mixOutputMenu.Items.Add(new ToolStripSeparator());
            foreach (Companion.MixChoice cable in cables)
            {
                string id = cable.Cable.Id;
                vb |= MicMix.IsVb(cable.Cable.Name);
                mixOutputMenu.Items.Add(Choice(cable.Name, id == chosen, delegate { mixOutputsWaiting = false; capri.ChooseMixOutput(id); }));
            }
            if (!vb)
            {
                mixOutputMenu.Items.Add(new ToolStripSeparator());
                mixOutputMenu.Items.Add(Choice("Get VB-CABLE (free)...", false, delegate { mixOutputsWaiting = false; capri.SetUpCable(); }));
            }
        }

        // Her voice in your mic's setup steps, over the Mainframe like VOICE LAYERS.
        private void OpenMix()
        {
            if (mixSheet != null && !mixSheet.IsDisposed && mixSheet.Zoom != zoom) mixSheet.Close();
            if (mixSheet == null || mixSheet.IsDisposed) mixSheet = new MixSheet(this, zoom);
            mixSheet.Sync();
            if (!mixSheet.Visible) mixSheet.Show(this);
            mixSheet.Activate();
        }

        // Her voice in your mic's setup window as they'd see it, for the smoke test: what it says, what's crowded, and a picture.
        internal void ShowMixWindow() { OpenMix(); }

        internal string MixShown { get { return mixSheet == null || mixSheet.IsDisposed || !mixSheet.Visible ? null : mixSheet.Showing; } }
        internal string MixCallSteps { get { return mixSheet == null || mixSheet.IsDisposed ? null : mixSheet.CallSteps; } }
        internal static string MixAppName(string process) { return MixSheet.AppName(process); }

        internal void CloseMix() { if (mixSheet != null && !mixSheet.IsDisposed) mixSheet.Close(); }

        internal void FlipMix() { if (mixSheet != null && !mixSheet.IsDisposed) mixSheet.Flip(); }

        internal string MixSheetAt(float zoom, string picture)
        {
            using (MixSheet drawn = new MixSheet(this, zoom))
            {
                drawn.Show(this);
                drawn.Sync();
                string crowded = drawn.Crowded(), size = " (" + drawn.ClientSize.Width + " x " + drawn.ClientSize.Height + " at " + zoom + ")";
                if (picture != null) drawn.Picture(picture);
                drawn.Close();
                return crowded == null ? null : crowded + size;
            }
        }

        internal string MixRowsShown { get { return mixInput.Text + " | " + mixOutput.Text; } }

        internal string MixOutputChoices()
        {
            ShowMixOutputs(mixOutput);
            List<string> choices = new List<string>();
            foreach (ToolStripItem item in mixOutputMenu.Items) if (item is ToolStripMenuItem) choices.Add(item.Text);
            mixOutputMenu.Close();
            return string.Join(" | ", choices.ToArray());
        }

        // The switch, whether it can be clicked, the line under the note, the button and the note, for the smoke test.
        internal string VoiceInMicStatus { get { return (voiceInMic.Checked ? "on" : "off") + " | " + (voiceInMic.Enabled ? "open" : "locked") + " | " + (voiceInMicState.Text.Length > 0 ? voiceInMicState.Text : "-") + " | " + (cableKey.Visible ? cableKey.Text : "-") + " | " + voiceInMicNote.Text; } }

        internal void FlipVoiceInMic() { voiceInMic.Checked = !voiceInMic.Checked; }

        internal void PressCable() { if (cableKey.Visible && cableKey.Enabled) InvokeOnClick(cableKey, EventArgs.Empty); }

        internal void PressCableCredit() { InvokeOnClick(voiceInMicNote, EventArgs.Empty); }

        // Her voice in your mic's rows fit the page with nothing over them: the switch's name in its room, the note and the line
        // inside the column, the button clear of the line, and MOVES or GAMES below them all.
        internal string VoiceInMicFits()
        {
            Rectangle page = PageArea;
            int column = Scaled(356);
            if (TextRenderer.MeasureText(voiceInMic.Text, voiceInMic.Font, Size.Empty, TextFormatFlags.NoPadding).Width > voiceInMic.NameRoom) return "the switch's name doesn't fit";
            foreach (Control row in MixControls)
                if (row.Visible && !(row is Label && row.Text.Length == 0) && (!page.Contains(row.Bounds) || row.Right > column)) return (row.Text.Length > 0 ? row.Text : row.AccessibleName) + " pokes out";
            if (voiceInMicNote.Top < voiceInMic.Bottom || voiceInMicState.Top < voiceInMicNote.Bottom) return "the note or the line overlaps the row above it";
            if (cableKey.Visible && (cableKey.Left < mixInput.Right + Scaled(4) || cableKey.Top < voiceInMicState.Bottom || TextRenderer.MeasureText(cableKey.Text, cableKey.Font).Width + Scaled(12) > cableKey.Width)) return "the button covers Input or doesn't fit";
            if (mixInput.Top < voiceInMicState.Bottom || mixOutput.Top < Math.Max(mixInput.Bottom, cableKey.Bottom) || mixHow.Top < mixInput.Bottom || mixHow.Left < mixOutput.Right) return "Input, Output or How to overlaps a row";
            List<string> cableLines = new List<string>(CableSetup.Lines);
            cableLines.AddRange(new[] { MicMix.Missing, MicMix.Unopened, MicMix.ListFailed, MicMix.NoMic, MicMix.MicGone, MicMix.MutedLine(MicMix.CableEnd), MicMix.MutedLine(MicMix.SteamEnd), MicMix.OffLine(MicMix.CableEnd), MicMix.OffLine(MicMix.SteamEnd) });
            foreach (string line in cableLines)
                if (voiceInMicState.Left + TextRenderer.MeasureText(line, voiceInMicState.Font).Width > column) return "\"" + line + "\" doesn't fit";
            foreach (string note in new[] { MicMix.PickLine(MicMix.CableEnd), MicMix.PickLine(MicMix.SteamEnd), CableSetup.Credit, CableSetup.Better })
                if (voiceInMicNote.Left + TextRenderer.MeasureText(note, voiceInMicNote.Font).Width > column) return "\"" + note + "\" doesn't fit";
            int below = int.MaxValue;
            foreach (KeyValuePair<Control, int> entry in underVoice)
                if (entry.Key.Visible && entry.Key.Left < Scaled(Column) && !Folded(entry.Key) && entry.Key.Top > voiceInMic.Top && Array.IndexOf(MixControls, entry.Key) < 0) below = Math.Min(below, entry.Key.Top);
            if (micLoudnessName.Top < Math.Max(mixOutput.Bottom, mixHow.Bottom) || micLoudness.Top < micLoudnessName.Bottom) return "loudness overlaps a row";
            if (TextRenderer.MeasureText(micLoudnessName.Text, micLoudnessName.Font).Width > Scaled(328)) return "the loudness name doesn't fit";
            int last = micLoudness.Bottom;
            return below - Scaled(5) < last ? "the next section starts on top of it" : null;
        }

        internal bool PlayerShown { get { return miniPlayer.Checked; } }

        internal void FlipPlayer() { miniPlayer.Checked = !miniPlayer.Checked; }

        internal string HabitsStatus { get { return startup.Checked ? "startup" : "-"; } }

        internal bool DiscordShown { get { return discordSwitch.Checked; } }

        internal bool HeadPatsShown { get { return headPats.Checked; } }
        internal bool UpsetChaosShown { get { return upsetChaos.Checked; } }
        internal bool LegacyStandShown { get { return legacyStand.Checked; } }
        internal bool JealousShown { get { return jealousAIs.Checked; } }
        internal bool JealousChoicesEnabled { get { return jealousApps.Enabled; } }
        internal void FlipJealous() { jealousAIs.Checked = !jealousAIs.Checked; }
        internal void PickJealousApp(int index) { jealousMenu.Items[index].PerformClick(); }
        internal bool JealousInPage { get { return !Folded(jealousAIs) && !Folded(jealousApps) && !Hidden(jealousAIs) && !Hidden(jealousApps); } }
        internal bool JealousDescriptions { get { return jealousNote.Text.Length > 0 && TextRenderer.MeasureText(jealousAIs.Text, jealousAIs.Font).Width <= jealousAIs.NameRoom && TextRenderer.MeasureText(jealousNote.Text, jealousNote.Font).Width <= jealousNote.Width && !string.IsNullOrEmpty(jealousAIs.AccessibleDescription) && !string.IsNullOrEmpty(jealousApps.AccessibleDescription); } }
        internal string LegacyStandTip { get { return legacyStand.AccessibleDescription; } }
        internal void FlipLegacyStand() { legacyStand.Checked = !legacyStand.Checked; }
        // How far down each column of the Settings page reaches in the view that's open, against the page's height.
        internal string PageReach
        {
            get
            {
                int left = 0, right = 0;
                foreach (KeyValuePair<Control, int> entry in pageLeft)
                {
                    if (Folded(entry.Key) || Hidden(entry.Key)) continue;
                    if (entry.Value >= Column) right = Math.Max(right, entry.Key.Bottom);
                    else left = Math.Max(left, entry.Key.Bottom);
                }
                int down = Scaled(pageScroll);
                return (left + down) + " | " + (right + down) + " | " + Scaled(PageNow);
            }
        }
        internal bool LegacyStandInPage { get { return !Folded(legacyStand) && !Hidden(legacyStand) && PageArea.Contains(legacyStand.Bounds); } }

        internal string WanderShown { get { return wanderName.Text; } }

        internal string JobsStatus { get { return (capri.UsesCursor ? "cursor" : "-") + " | " + security.Text; } }

        internal string BlackwallStatus { get { return security.Text + " | " + blackwallNote.Text; } }

        internal string SettingsStatus { get { return languages.Text + " | " + volumeName.Text + " | " + soundsName.Text + " | " + wanderName.Text + " | " + sleepName.Text + " | " + (dance.Checked ? "dance" : "-") + " | " + (intro.Checked ? "intro" : "-") + " | " + repliesName.Text + " | " + recallName.Text + " | " + bubbleName.Text; } }

        internal void ShowSettings(bool on)
        {
            DismissHint();
            CloseSearchList();
            if (!on) CancelKeys();
            if (on && modded) ShowMods(false);
            ScrollPage(0);
            if (paged != on) SwapPictures();
            paged = on;
            simple = !capri.AdvancedSettings;
            advancedKey.Text = simple ? "Advanced Settings" : "Simple Settings";
            advancedKey.AccessibleName = simple ? "Advanced Settings: show every setting" : "Simple Settings: show only the main settings";
            advancedKey.Invalidate();
            more.Text = on || modded ? "Back" : "Settings";
            more.Invalidate();
            Place();
            foreach (KeyValuePair<Control, int> entry in mainLeft) Reachable(entry.Key, !on);
            foreach (KeyValuePair<Control, int> entry in pageLeft) Reachable(entry.Key, on && !Folded(entry.Key));
            Reachable(modsKey, !on);
            if (Hidden(ActiveControl) || on && ActiveControl == modsKey) more.Focus();
            if (on) Sync();
            wheel = 0;
            CloseGaps();
            Arrange(expanded);
            Rectangle area = Screen.FromControl(this).WorkingArea;
            if (on && Right > area.Right) Left = Math.Max(area.Left, area.Right - Width);
            // She opens centred on the shorter main page, so the taller Settings page can hang off the bottom.
            if (on && Bottom > area.Bottom) Top = Math.Max(area.Top, area.Bottom - Height);
            if (PageSlides) PictureOpened(); else ForgetLater();
        }

        // Each page's controls where they belong and the other page's far off to the right, with her title bar's buttons at
        // the right end of whichever page shows.
        private void Place()
        {
            foreach (KeyValuePair<Control, int> entry in mainLeft) entry.Key.Left = Scaled(entry.Value) + (paged || modded ? Far : 0);
            foreach (KeyValuePair<Control, int> entry in pageLeft) entry.Key.Left = Scaled(entry.Value) + (paged && !Folded(entry.Key) ? 0 : Far);
            foreach (KeyValuePair<Control, int> entry in modLeft) entry.Key.Left = Scaled(entry.Value) + (modded ? 0 : Far);
            int edge = paged ? Column : 0;
            // Settings' own Advanced Settings key takes Mods' place by Back, so Mods waits off the page there.
            modsKey.Left = Scaled(234) + (paged ? Far : 0);
            minimize.Left = Scaled(300 + edge);
            close.Left = Scaled(330 + edge);
        }

        private bool Folded(Control control)
        {
            int top;
            if (!simple || control == advancedKey || !built.TryGetValue(control, out top)) return false;
            foreach (int[] band in pageLeft.Exists(entry => entry.Key == control && entry.Value >= Column) ? FoldedRight : FoldedLeft)
                if (top >= band[0] && top < band[1]) return true;
            return false;
        }

        // Moves what's left up over the rows Settings hides while it's simple, or back where it was built.
        private void CloseGaps()
        {
            foreach (KeyValuePair<Control, int> entry in pageLeft)
            {
                int top;
                if (!built.TryGetValue(entry.Key, out top) || Folded(entry.Key)) continue;
                int gone = 0;
                if (simple) foreach (int[] band in entry.Value >= Column ? FoldedRight : FoldedLeft) if (top >= band[1]) gone += band[1] - band[0];
                bool stays = underStay.Exists(moved => moved.Key == entry.Key);
                entry.Key.Top = Scaled(top - gone - (stays && !simple ? stayLifted : 0));
            }
        }

        // A header or settings control moves with the page, and Tab landing on it scrolls it into view.
        private void Scrolls(Control control)
        {
            scrolled.Add(control);
            WatchForPicture(control);
            control.Enter += delegate { Reveal(control); };
        }

        // Scrolls just far enough to show all of a control Tab reached. A click leaves the page where it is.
        private void Reveal(Control control)
        {
            if (pageView >= ScrollTall || Control.MouseButtons != MouseButtons.None) return;
            EndSlide();
            float s = Unit();
            int edge = Scaled(8);
            // Near the top it goes all the way up, so the header shows too.
            int up = pageScroll - (int)Math.Ceiling((edge - control.Top) / s);
            if (control.Top < edge) ScrollPage(up < 2 * ScrollRow ? 0 : up);
            else if (control.Bottom > ClientSize.Height - edge) ScrollPage(pageScroll + (int)Math.Ceiling((control.Bottom - ClientSize.Height + edge) / s));
        }

        // Moves the page and its header up by `to` px, as far as the page runs past the screen.
        private void ScrollPage(int to)
        {
            glide.Stop();
            EndSlide();
            MovePage(to);
        }

        [DllImport("user32.dll")] private static extern IntPtr BeginDeferWindowPos(int count);
        [DllImport("user32.dll")] private static extern IntPtr DeferWindowPos(IntPtr batch, IntPtr window, IntPtr after, int x, int y, int width, int height, int flags);
        [DllImport("user32.dll")] private static extern bool EndDeferWindowPos(IntPtr batch);

        private void MovePage(int to)
        {
            DismissHint();
            CloseSearchList();
            int next = Math.Max(0, Math.Min(ScrollTall - pageView, to));
            if (next == pageScroll) return;
            MoveControls(next);
            pictureQuiet = true;
            Invalidate(true);
            pictureQuiet = false;
            Update();
        }

        private void MoveControls(int next)
        {
            List<Control> moving = PageControls;
            if (pageScroll == 0) foreach (Control control in moving) tops[control] = control.Top;
            pageScroll = next;
            int shift = Scaled(next);
            pictureQuiet = true;
            // Every control moves at once, in one batch Windows applies together, and the page paints once after.
            // Moving them one by one sent Windows a few hundred moves for every turn of the wheel.
            SuspendLayout();
            try
            {
                List<Control> batched = moving.FindAll(control => control.IsHandleCreated && control.Parent == this);
                IntPtr batch = batched.Count > 0 ? BeginDeferWindowPos(batched.Count) : IntPtr.Zero;
                foreach (Control control in batched)
                {
                    if (batch == IntPtr.Zero) break;
                    batch = DeferWindowPos(batch, control.Handle, IntPtr.Zero, control.Left, tops[control] - shift, 0, 0, 0x0001 | 0x0004 | 0x0008 | 0x0010);
                }
                bool moved = batch != IntPtr.Zero && EndDeferWindowPos(batch);
                foreach (Control control in moving) if (!moved || !batched.Contains(control)) control.Top = tops[control] - shift;
            }
            finally { ResumeLayout(false); pictureQuiet = false; }
        }

        private void Glide()
        {
            if (IsDisposed) { glide.Stop(); EndSlide(); return; }
            if (sliding) { slideCover.Invalidate(); return; }
            double t = Math.Min(1, glideClock.Elapsed.TotalMilliseconds / GlideMs);
            double eased = 1 - Math.Pow(1 - t, 3);
            MovePage((int)Math.Round(glideFrom + (glideTo - glideFrom) * eased));
            if (t >= 1) glide.Stop();
        }

        private void Heartbeat()
        {
            if (IsDisposed || support == null) { heartbeat.Stop(); return; }
            if (menuRemote != null && menuRemote.Code && (brainNote.Text.StartsWith("Capri code: ", StringComparison.Ordinal) || menuRemote.Pass != null && brainNote.Text.StartsWith(menuRemote.Pass.PassName + " pass: ", StringComparison.Ordinal)) && brainNote.Text != menuRemote.CodeNote)
            {
                brainNote.Text = menuRemote.CodeNote;
                Arrange(expanded);
            }
            float swell = 1, beat = 0;
            if (capri.Moves && WindowState != FormWindowState.Minimized && !Hidden(support)) Pulse(beatClock.Elapsed.TotalMilliseconds, out swell, out beat);
            if (swell == support.Swell && beat == support.Beat) return;
            support.Swell = swell;
            support.Beat = beat;
            support.Invalidate();
        }

        // Where Support is in its beat: two quick swells of the heart, the rim lit across both, then rest.
        private static void Pulse(double ms, out float swell, out float beat)
        {
            double t = ms % BeatMs / BeatMs;
            swell = (float)Between(t, new[] { 0, .04, .08, .12, .16 }, new[] { 1, 1.22, 1, 1.12, 1 });
            beat = (float)Between(t, new[] { 0, .05, .13, .22 }, new[] { 0, 1, 1, 0.0 });
        }

        private static double Between(double t, double[] at, double[] value)
        {
            for (int i = 1; i < at.Length; i++) if (t < at[i]) return value[i - 1] + (value[i] - value[i - 1]) * (t - at[i - 1]) / (at[i] - at[i - 1]);
            return value[value.Length - 1];
        }

        // Ends a glide where it was headed, for checks that read where the page is.
        internal void Settle()
        {
            bool gliding = glide.Enabled;
            glide.Stop();
            if (sliding)
            {
                if (gliding) slideAt = glideTo;
                EndSlide();
            }
            else if (gliding) MovePage(glideTo);
        }

        internal void CheckWheelStaysHere(List<string> checks)
        {
            FormWindowState wasState = WindowState;
            bool wasPaged = paged;
            int wasScroll = pageScroll;
            Restore();
            ShowSettings(true);
            Settle();
            Control moving = scrolled.Find(control => control.IsHandleCreated && control.Parent == this && control.Visible);
            if (moving == null) throw new Exception("Settings had nothing to scroll.");
            int moves = 0, gone = 0;
            EventHandler watch = delegate { moves++; if (!Neon.ShownToWindows(this)) gone++; };
            moving.LocationChanged += watch;
            try
            {
                MovePage(ScrollRow);
                MovePage(0);
            }
            finally { moving.LocationChanged -= watch; }
            ShowSettings(wasPaged);
            ScrollPage(wasScroll);
            WindowState = wasState;
            if (moves == 0) throw new Exception("Scrolling Settings did not move its controls.");
            if (gone > 0) throw new Exception("Scrolling Settings hid the Mainframe from Windows for " + gone + " of " + moves + " moves, so a wheel turn could reach the window behind it.");
            checks.Add("PASS Mainframe wheel: Windows still sees the Mainframe while its Settings page scrolls, so a wheel turn can't fall through to the window behind it");
        }

        // #312: her Mainframe at 200% on a 2880 x 1800 screen with the setup card shown, hidden and shown again and a voice
        // installing, closed and reopened between each, keeps 0.9.2's zoom and one size for each page, stays on the screen and
        // leaves her last row the room under it that she has at 100%. On a 1366 x 768 screen at 100% it scrolls to it instead.
        // She starts sat on the bottom of the screen with the setup card hidden, so showing it has to move her up, and a
        // minimize queued by an earlier check is let through and undone before she's measured.
        internal void CheckFit(List<string> checks)
        {
            FormWindowState wasState = WindowState;
            bool wasShown = Visible, wasPaged = paged, wasExpanded = expanded, wasFallback = layoutFallback;
            float wasFilled = voiceFilled;
            int wasDpi = layoutDpi, wasText = layoutText, wasSize = capri.MainframeSize;
            Point wasAt = WindowState == FormWindowState.Normal ? Location : RestoreBounds.Location;
            int heldTo = 0;
            try
            {
                Restore();
                Application.DoEvents();
                Restore();
                ShowSettings(false);
                TestScreen = new Rectangle(0, 0, 2880, 1800);
                LayoutScale(96, 100);
                SizeMainframe(100);
                Arrange(true);
                Control last = LastRow();
                int lastRoom = RoomUnder(last);
                if (lastRoom < 0 || lastRoom > OldRoom) throw new Exception("Her Mainframe at 100% leaves " + lastRoom + " rows under its last row (" + Named(last) + "), where 0.9.2 left " + OldRoom + " under Quit Capri.");
                LayoutScale(192, 100);
                SizeMainframe(0);
                float plain = ScreenAuto();
                Arrange(false);
                Top = TestScreen.Bottom - Height;
                Arrange(true);
                float first = zoom;
                if (Math.Abs(DeviceScale() - 2f) > 0.001f) throw new Exception("Her Mainframe's check ran at " + DeviceScale() + "x, not 200%.");
                if (Wide + Column <= TestScreen.Width / 2f / plain && Math.Abs(first - plain) > 0.001f) throw new Exception("Her Mainframe at 200% on a 2880 x 1800 screen zoomed to " + first + ", where 0.9.2 had " + plain + ".");
                Size shownSize = Size.Empty, hiddenSize = Size.Empty;
                string[] steps = { "setup shown", "reopened", "setup hidden", "reopened", "setup shown again", "reopened", "a voice installing", "reopened", "done installing" };
                for (int i = 0; i < steps.Length; i++)
                {
                    if (steps[i] == "reopened") { WindowState = FormWindowState.Minimized; Restore(); }
                    else if (steps[i] == "setup hidden") Arrange(false);
                    else if (steps[i] == "a voice installing") { voiceFilled = 0.5f; Arrange(true); }
                    else if (steps[i] != "setup shown") { voiceFilled = -1; Arrange(true); }
                    string problem = FitProblem(lastRoom, ref heldTo);
                    if (problem == null && Math.Abs(zoom - first) > 0.001f) problem = "zoomed from " + first + " to " + zoom;
                    if (problem == null && !expanded) { if (hiddenSize.IsEmpty) hiddenSize = Size; else if (Size != hiddenSize) problem = "went from " + hiddenSize + " to " + Size; }
                    if (problem == null && expanded && voiceFilled < 0) { if (shownSize.IsEmpty) shownSize = Size; else if (Size != shownSize) problem = "went from " + shownSize + " to " + Size; }
                    if (problem != null) throw new Exception("Her Mainframe at 200% with " + steps[i] + " (step " + (i + 1) + ") " + problem + ".");
                }
                checks.Add("PASS her Mainframe at 200% on a 2880 x 1800 screen keeps 0.9.2's zoom (" + (int)Math.Round(first * 100) + "%) and one size with the setup card shown (" + MainTallFor(true) + " rows), hidden (" + MainTallFor(false) + ") and shown again and while a voice installs, closed and reopened between each; its window holds just its rows, scrolling only what runs past the screen, stays on the screen, and leaves its last row (" + Named(LastRow()) + ") the same " + lastRoom + " rows under it as at 100%");
                if (heldTo > 0) checks.Add("LIMIT her Mainframe at 200%: this desktop is shorter than the window, so Windows held it to " + heldTo + " px tall; her zoom, rows and page were still checked in full");

                TestScreen = new Rectangle(0, 0, 1366, 728);
                Top = TestScreen.Top;
                LayoutScale(96, 100);
                foreach (bool setupShown in new[] { true, false })
                {
                    Arrange(setupShown);
                    string problem = FitProblem(lastRoom, ref heldTo);
                    if (problem == null && Math.Abs(zoom - ScreenAuto()) > 0.001f) problem = "zoomed to " + zoom + " rather than scrolling at " + ScreenAuto();
                    if (problem == null && pageView >= MainTall) problem = "didn't scroll its " + MainTall + " rows in " + pageView;
                    if (problem == null)
                    {
                        ScrollWheel(-120);
                        Settle();
                        if (pageScroll == 0) problem = "didn't scroll for the wheel";
                        ScrollPage(0);
                    }
                    if (problem != null) throw new Exception("Her Mainframe on a 1366 x 768 screen with the setup card " + (setupShown ? "shown " : "hidden ") + problem + ".");
                }
                checks.Add("PASS her Mainframe on a 1366 x 768 screen keeps 100% and scrolls, by the wheel too, to its last row with the setup card shown or hidden, the window on the screen");
            }
            finally
            {
                TestScreen = Rectangle.Empty;
                voiceFilled = wasFilled;
                LayoutScale(wasDpi, wasText, wasFallback);
                SizeMainframe(wasSize);
                Arrange(wasExpanded);
                ShowSettings(wasPaged);
                Location = wasAt;
                WindowState = wasState;
                if (!wasShown) Hide();
            }
        }

        private int MainTallFor(bool setupShown) { return MainTall + ((setupShown ? 1 : 0) - (expanded ? 1 : 0)) * SetupHeight; }

        // 0.9.2 left this many rows under her main page's last row, Quit Capri. Rows added under it since (Resources) take from it.
        private const int OldRoom = 64;

        // The lowest row showing on her main page: Settings' rows wait off to the side and folded rows are hidden.
        private Control LastRow()
        {
            Control last = null;
            foreach (Control control in Controls)
                if (control.Visible && !(control is Rim) && control.Left < ClientSize.Width && (last == null || control.Bottom > last.Bottom)) last = control;
            return last;
        }

        private static string Named(Control control) { return control == null ? "nothing" : control.Text.Length > 0 ? control.Text : control.AccessibleName; }

        // Rows of her main page under its last row, once scrolled to the end. It leaves the page unscrolled.
        private int RoomUnder(Control last)
        {
            if (last == null) return -1;
            ScrollPage(ScrollMost);
            int under = Scaled(pageView) - last.Bottom;
            ScrollPage(0);
            return (int)Math.Round(under / Unit());
        }

        // What's wrong with her main page as it shows now, or null: a window that's minimized, doesn't match the rows it shows or
        // leaves the screen, or her last row cut off or with more or less room under it than it has at 100%, once scrolled to the end.
        private string FitProblem(int lastRoom, ref int heldTo)
        {
            if (WindowState != FormWindowState.Normal) return "was " + WindowState + " when it should be open";
            Rectangle area = Area();
            int view = Math.Min(MainTall, (int)(area.Height / Unit()));
            if (pageView != Math.Max(4 * ScrollRow, view)) return "showed " + pageView + " of its " + MainTall + " rows on a screen with room for " + view;
            int tall = Scaled(pageView), most = SystemInformation.MaxWindowTrackSize.Height;
            if (tall > most && ClientSize.Height == most) heldTo = most;
            else if (ClientSize.Height != tall) return "was " + ClientSize.Height + " px tall for " + tall + " px of rows";
            if (ClientSize.Height == tall && (Top < area.Top || Bottom > area.Bottom)) return "ran off the screen at " + Bounds + " in " + area;
            Control last = LastRow();
            if (last == null) return "showed no rows";
            ScrollPage(ScrollMost);
            int under = tall - last.Bottom, top = last.Top;
            ScrollPage(0);
            if (top < 0 || under < 0) return "cut its last row (" + Named(last) + ") off, " + under + " px under it";
            if (Math.Abs(under - Scaled(lastRoom)) > 2) return "left " + under + " px under its last row (" + Named(last) + "), where at 100% it has " + Scaled(lastRoom);
            return null;
        }

        // How long one frame of scrolling takes here, painting included, in ms. It leaves the page where it was.
        internal double FrameCost()
        {
            Settle();
            int start = pageScroll;
            int step = start + ScrollRow <= ScrollTall - pageView ? ScrollRow : -ScrollRow;
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            for (int frame = 1; frame <= 20; frame++) MovePage(frame % 2 == 1 ? start + step : start);
            return took.Elapsed.TotalMilliseconds / 20;
        }

        // How much of the settings page the screen's working area has room for, before scaling.
        private int Fit()
        {
            int room = ShortScreen > 0 ? ShortScreen : (int)(Area().Height / Unit());
            return Math.Max(4 * ScrollRow, Math.Min(Math.Min(MostView, PageNow), room));
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            HandledMouseEventArgs handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;
            ScrollWheel(e.Delta);
        }

        private void ScrollWheel(int delta)
        {
            DismissHint();
            if (pageView >= ScrollTall) return;
            // A notch is a row, and a touchpad's small turns move the page by as much as they turn, so it follows the finger.
            wheel += delta * ScrollRow;
            int by = wheel / 120;
            wheel -= by * 120;
            if (by == 0) return;
            int from = glide.Enabled ? glideTo : ShownScroll;
            int to = Math.Max(0, Math.Min(ScrollTall - pageView, from - by));
            bool turned = sliding && glide.Enabled && (to - from) * (glideTo - slideExact) < 0;
            if (turned)
            {
                from = (int)Math.Round(slideExact);
                to = Math.Max(0, Math.Min(ScrollTall - pageView, from - by));
                slideMiddle = slideExact;
            }
            if (to == from) return;
            slideHold.Stop();
            bool wasMoving = sliding && glide.Enabled;
            if (BeginSlide()) StartFramePump();
            PaceSlide(delta, turned);
            glideFrom = pageScroll;
            glideTo = to;
            if (!wasMoving) glideClock.Restart();
            glide.Start();
            Glide();
        }

        private void Reachable(Control control, bool on)
        {
            if (!stops.ContainsKey(control)) stops[control] = control.TabStop;
            control.TabStop = on && stops[control];
            foreach (Control child in control.Controls) Reachable(child, on);
        }

        private bool Hidden(Control control)
        {
            List<KeyValuePair<Control, int>> hidden = paged || modded ? mainLeft : pageLeft;
            for (Control top = control; top != null && top != this; top = top.Parent)
            {
                if (Folded(top)) return true;
                foreach (KeyValuePair<Control, int> entry in hidden) if (entry.Key == top) return true; foreach (KeyValuePair<Control, int> entry in modded ? pageLeft : modLeft) if (entry.Key == top) return true;
            }
            return false;
        }

        internal string TabWalk()
        {
            Control from = more;
            int reached = 0;
            for (int i = 0; i < 80; i++)
            {
                if (!SelectNextControl(from, true, true, true, true)) break;
                Control at = ActiveControl;
                if (at == null || at == from || at == more) break;
                if (Hidden(at)) return "Tab reached a hidden " + (at.AccessibleName ?? at.Text);
                reached++;
                from = at;
            }
            more.Focus();
            return reached == 0 ? "Tab reached nothing" : null;
        }

        private T Lower<T>(T control) where T : Control
        {
            lower.Add(new KeyValuePair<Control, int>(control, control.Top));
            return control;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams value = base.CreateParams;
                value.Style = (value.Style | 0x00020000 | 0x00080000) & ~0x00010000;
                // Windows paints the page and every control together, so scrolling never shows them half moved.
                value.ExStyle |= 0x02000000;
                return value;
            }
        }

        private int wndDepth;
        private string outerMessage;

        protected override void WndProc(ref Message message)
        {
            // The message a nested restore started from, for RestoredBy in smoke runs.
            if (wndDepth == 0 && SmokeRun.Worker) outerMessage = "0x" + message.Msg.ToString("X4") + " " + message.WParam.ToInt64().ToString("X") + (Native.InSendMessage() ? " sent" : " posted");
            wndDepth++;
            try { HandleMessage(ref message); }
            finally { wndDepth--; }
        }

        private void HandleMessage(ref Message message)
        {
            if (message.Msg == 0x007E || message.Msg == 0x02E0) Panels.Forget();
            if (message.Msg == 0x02E0 && loaded)
            {
                monitorDpi = (int)(message.WParam.ToInt64() & 0xFFFF);
                Rezoom(Wanted());
                ShowFrameSize();
                message.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref message);
            if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            if (message.Msg == 0x001A && loaded) { Rezoom(Wanted()); ShowFrameSize(); }
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            DismissHint();
            base.OnLocationChanged(e);
            if (loaded && !sizing) { Rezoom(Wanted()); ShowFrameSize(); }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            monitorDpi = (int)Math.Round(DeviceScale() * 96);
            loaded = true;
            Rezoom(Wanted());
            ShowFrameSize();
            Arrange(expanded);
        }

        // Auto's size on the screen she's on, kept for Settings to show.
        private float autoZoom = 1f;

        // Her Mainframe at the size her settings tool just picked, as its own slider does.
        internal void ResizeSettings() { Rezoom(Wanted()); ShowFrameSize(); MainframeGlass.Resized(this); }

        // Her Mainframe size as picked, or for Auto what her screen needs: how much bigger its desktop is than the panel showing
        // it, less what Windows' own scaling already makes up, to the nearest 5% from 100% to 200%. Zenni's Virtual Super
        // Resolution, a 3840 x 2160 desktop on a 1920 x 1080 screen at 100%, gets 200%.
        private float Wanted()
        {
            autoZoom = Fitted(ScreenAuto());
            int picked = capri.MainframeSize;
            return Fitted(picked > 0 ? picked / 100f : autoZoom);
        }

        // Auto before it fits a narrow screen, as 0.9.2 had it. GitHub's virtual screen says its panel is narrower than the
        // desktop her test needs, which isn't a shrunken monitor.
        private float ScreenAuto()
        {
            float shrunk = Companion.OnGitHub ? 1f : Panels.Shrink(Screen.FromControl(this), restoringFullScreen || capri.FullScreenDisplay);
            return Math.Max(1f, Math.Min(2f, (float)Math.Round(shrunk / DeviceScale() * 20) / 20));
        }

        internal const float SmallestFit = 0.6f;

        // Her zoom only shrinks for a screen too narrow for Settings, the wider page, so it's one zoom on both pages and never
        // changes with what her main page shows. A page too tall for the screen scrolls instead (#312: shrinking for the setup
        // card shrank a 2880 x 1800 screen at 200% that 0.9.2 fit, and grew back whenever she reopened without it).
        private float Fitted(float want)
        {
            if (!FitsScreen) return want;
            try { return FitZoom(want, Area().Width, DeviceScale() * TextScale(), Wide + Column); }
            catch (Exception) { return want; }
        }

        internal static float FitZoom(float want, int roomWide, float per, int needsWide)
        {
            if (per <= 0 || want <= 0 || roomWide <= 0 || needsWide <= 0) return want;
            return Math.Max(Math.Min(want, SmallestFit), Math.Min(want, roomWide / (float)needsWide / per));
        }

        private bool FitsScreen { get { return !TestScreen.IsEmpty || !Companion.OnGitHub; } }

        private Rectangle Area() { return TestScreen.IsEmpty ? Screen.FromControl(this).WorkingArea : TestScreen; }

        // Her main page as Arrange lays it out, so its window, its scroll and her zoom all read the same rows.
        private int MainTall { get { return Tall + DiscordBotRow + (expanded ? SetupHeight : 0) + KeyRow + (voiceFilled >= 0 ? InstallRow : 0) - Fold - (hearingActions.Length == 0 ? HearingFixRow : 0); } }

        private int ScrollTall { get { return paged ? PageNow : modded ? modsTall : MainTall; } }

        // How much of her main page, or of Mods while it shows, the screen has room for, before scaling. Mods is as tall as its
        // own rows and scrolls them like the main page when the screen is shorter.
        private int MainView()
        {
            int tall = modded ? modsTall : MainTall;
            if (!FitsScreen) return tall;
            return Math.Max(4 * ScrollRow, Math.Min(tall, (int)(Area().Height / Unit())));
        }

        private void ShowFrameSize()
        {
            int auto = (int)Math.Round(autoZoom * 100);
            frameSizeName.Text = frameSize.Value == 0 && auto != 100 ? "Auto · " + auto + "%" : FrameSizeNames[frameSize.Value];
        }

        // Bounds and fonts start from the same 96 DPI layout every time. Pixel fonts already include the monitor and text
        // scales, so Windows must not scale either them or the controls again.
        private void Rezoom(float next)
        {
            float nextUnit = DeviceScale() * TextScale() * next;
            if (!loaded || sizing || (Math.Abs(nextUnit - unit) < 0.005f && Math.Abs(next - zoom) < 0.005f && shownFallback == layoutFallback)) return;
            DismissHint();
            CloseSearchList();
            languageMenu.Close();
            answerMenu.Close();
            sizing = true;
            SuspendLayout();
            try
            {
                ScrollPage(0);
                zoom = next;
                unit = nextUnit;
                foreach (LayoutItem item in layout) item.Apply(unit, layoutFallback);
                shownFallback = layoutFallback;
                foreach (ContextMenuStrip menu in new[] { modelMenu, cloudMenu, voiceMenu, speechModelMenu, freeMenu, micMenu, speakerMenu, personalityMenu, languageMenu, answerMenu, careMenu, hearingMenu, mixInputMenu, mixOutputMenu, jealousMenu, screenMenu, huskMenu, thinkingMenu, miniMenu }) if (menu != null) menu.Font = Font;
                foreach (ToolStripMenuItem item in LanguageItems(languageMenu.Items)) if (item.HasDropDownItems) item.DropDown.Font = Font;
                foreach (ToolStripMenuItem item in LanguageItems(answerMenu.Items)) if (item.HasDropDownItems) item.DropDown.Font = Font;
                if (languageFont != null) { languageFont.Dispose(); languageFont = null; }
                if (answerFont != null) { answerFont.Dispose(); answerFont = null; }
                foreach (KeyValuePair<Control, int> entry in underVoice) entry.Key.Top = Scaled(entry.Value);
                CloseGaps();
                freeVoices.Width = Scaled(freeReady && !yoursShown ? 328 : 196);
                customVoice.Width = Scaled(freeReady ? 328 : 196);
                FitMixInput();
                Place();
                Arrange(expanded);
                foreach (Control control in Controls) control.PerformLayout();
                Shape();
                DescribeHints();
            }
            finally { ResumeLayout(true); sizing = false; }
        }

        private readonly List<LayoutItem> layout = new List<LayoutItem>();
        private bool sizing;
        private float unit;
        private int layoutDpi;
        private int layoutText;
        private int monitorDpi;
        private bool layoutFallback;
        private bool shownFallback;

        private void RememberLayout(Control control)
        {
            layout.Add(new LayoutItem(control));
            foreach (Control child in control.Controls) RememberLayout(child);
        }

        private sealed class LayoutItem : IDisposable
        {
            private readonly Control control;
            private readonly Rectangle bounds;
            private readonly Size maximum;
            private readonly Font font;
            private readonly Font hint;
            private readonly Font flag;
            private Font scaledFont, scaledHint, scaledFlag;

            internal Control Control { get { return control; } }

            // Where it was built, at 100%, before anything moved it.
            internal Rectangle Built { get { return bounds; } }

            internal LayoutItem(Control control)
            {
                this.control = control;
                bounds = control.Bounds;
                maximum = control.MaximumSize;
                font = control.Font;
                Rung rung = control as Rung;
                Toggle toggle = control as Toggle;
                hint = rung != null ? rung.HintFont : toggle != null ? toggle.HintFont : null;
                flag = rung != null ? rung.FlagFont : null;
            }

            internal void Apply(float scale, bool fallback)
            {
                Refont(scale, fallback);
                control.MaximumSize = new Size(At(maximum.Width, scale), At(maximum.Height, scale));
                if (!(control is Form))
                {
                    Label label = control as Label;
                    if (label != null && label.AutoSize) control.Location = new Point(At(bounds.X, scale), At(bounds.Y, scale));
                    else control.Bounds = Rectangle.FromLTRB(At(bounds.Left, scale), At(bounds.Top, scale), At(bounds.Right, scale), At(bounds.Bottom, scale));
                }
            }

            // A control keeps its font when handed one equal to it, so that font is kept and the new one goes,
            // or a zoom to the same text size (96 DPI at 200% after 192 DPI at 100%) would leave it drawing with a disposed font.
            internal void Refont(float scale, bool fallback)
            {
                Font oldFont = scaledFont, oldHint = scaledHint, oldFlag = scaledFlag;
                scaledFont = Pixels(font, scale, fallback);
                scaledHint = Pixels(hint, scale, fallback);
                scaledFlag = Pixels(flag, scale, fallback);
                control.Font = scaledFont;
                if (oldFont != null && ReferenceEquals(control.Font, oldFont)) { scaledFont.Dispose(); scaledFont = oldFont; oldFont = null; }
                Rung rung = control as Rung;
                Toggle toggle = control as Toggle;
                if (rung != null) { rung.HintFont = scaledHint; rung.FlagFont = scaledFlag; }
                if (toggle != null) toggle.HintFont = scaledHint;
                if (oldFont != null) oldFont.Dispose();
                if (oldHint != null) oldHint.Dispose();
                if (oldFlag != null) oldFlag.Dispose();
            }

            private static int At(int value, float scale) { return (int)Math.Round(value * scale); }

            private static Font Pixels(Font original, float scale, bool fallback)
            {
                if (original == null) return null;
                float points = original.SizeInPoints;
                FontStyle style = original.Style;
                if (fallback)
                {
                    bool face = original.Name.StartsWith("Bahnschrift", StringComparison.OrdinalIgnoreCase);
                    if (face) { points -= points >= 15 ? 3f : 0.5f; style = FontStyle.Regular; }
                    return Look.FallbackMono(points * 96f / 72f * scale, style, GraphicsUnit.Pixel);
                }
                return new Font(original.FontFamily, points * 96f / 72f * scale, style, GraphicsUnit.Pixel);
            }

            public void Dispose()
            {
                if (scaledFont != null) scaledFont.Dispose();
                if (scaledHint != null) scaledHint.Dispose();
                if (scaledFlag != null) scaledFlag.Dispose();
            }
        }

        private float TextScale()
        {
            if (layoutText > 0) return layoutText / 100f;
            try
            {
                object value = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", 100);
                int percent = value is int ? (int)value : 100;
                return percent >= 100 && percent <= 225 ? percent / 100f : 1f;
            }
            catch (System.Security.SecurityException) { return 1f; }
            catch (UnauthorizedAccessException) { return 1f; }
            catch (System.IO.IOException) { return 1f; }
        }

        internal void LayoutScale(int dpi, int text, bool fallback = false)
        {
            layoutDpi = dpi;
            layoutText = text;
            layoutFallback = fallback;
            Rezoom(Wanted());
            ShowFrameSize();
        }

        // Her Mainframe's zoom, and picking its size as they would, for the smoke test.
        internal float Zoom { get { return zoom; } }

        internal string FrameSizeShown { get { return frameSizeName.Text; } }

        internal void PickColours(int look) { frameColours.Slide(look); }

        internal void ShowColours()
        {
            bool was = syncing;
            syncing = true;
            frameColours.Value = capri.MainframeColours;
            syncing = was;
        }

        internal string ColoursShown { get { return frameColours.Shown; } }

        internal void SizeMainframe(int size) { frameSize.Slide(Math.Max(0, Array.IndexOf(FrameSizes, size))); }

        // Every control's own type grown or shrunk by this much, children first, so each reads its parent's before that changes.
        private static void Grow(Control control, float factor)
        {
            foreach (Control child in control.Controls) Grow(child, factor);
            control.Font = Bigger(control.Font, factor);
            Rung rung = control as Rung;
            if (rung != null) { rung.HintFont = Bigger(rung.HintFont, factor); rung.FlagFont = Bigger(rung.FlagFont, factor); }
            Toggle toggle = control as Toggle;
            if (toggle != null) toggle.HintFont = Bigger(toggle.HintFont, factor);
        }

        private void Fit(Form sheet)
        {
            new Rescaler(sheet, DeviceScale(), TextScale(), layoutFallback);
            sheet.Location = new Point(Left + (Width - sheet.Width) / 2, Top + (Height - sheet.Height) / 2);
        }

        private sealed class Rescaler : NativeWindow
        {
            [StructLayout(LayoutKind.Sequential)] private struct Edges { internal int Left, Top, Right, Bottom; }

            private readonly Form form;
            private readonly float text;
            private readonly bool fallback;
            private readonly List<LayoutItem> items = new List<LayoutItem>();
            // Menus the sheet shows, with the font copy each was last given here.
            private readonly Dictionary<ContextMenuStrip, Font> menus = new Dictionary<ContextMenuStrip, Font>();
            private Size client;
            internal float Unit;

            internal Rescaler(Form form, float screen, float text, bool fallback)
            {
                this.form = form;
                this.text = text;
                this.fallback = fallback;
                Unit = screen * text;
                form.Tag = this;
                Remember(form);
                foreach (LayoutItem item in items) item.Refont(Unit, fallback);
                form.Scale(new SizeF(Unit, Unit));
                client = form.ClientSize;
                form.ResumeLayout(false);
                foreach (Control control in form.Controls) control.PerformLayout();
                if (form.IsHandleCreated) AssignHandle(form.Handle);
                form.HandleCreated += delegate { AssignHandle(form.Handle); Frame(); };
                form.HandleDestroyed += delegate { ReleaseHandle(); };
                form.Disposed += delegate
                {
                    foreach (LayoutItem item in items) item.Dispose();
                    foreach (Font font in menus.Values) font.Dispose();
                };
            }

            // A sheet's menus aren't its controls, so it hands them over here to follow its scale: each gets its own copy of
            // the sheet's font, now and after every move to a screen with different scaling. A copy made here is disposed when
            // the next one replaces it or the sheet goes, and Dropdown's first copy goes with its menu.
            internal void Follow(params ContextMenuStrip[] strips)
            {
                foreach (ContextMenuStrip strip in strips)
                {
                    Font old;
                    menus.TryGetValue(strip, out old);
                    Font own = new Font(form.Font, form.Font.Style);
                    strip.Font = own;
                    menus[strip] = own;
                    if (old != null) old.Dispose();
                }
            }

            private void Remember(Control control)
            {
                items.Add(new LayoutItem(control));
                foreach (Control child in control.Controls) Remember(child);
            }

            private void Frame()
            {
                if (form.FormBorderStyle == FormBorderStyle.None || !form.IsHandleCreated) return;
                form.Size = new Size(client.Width + form.Width - form.ClientSize.Width, client.Height + form.Height - form.ClientSize.Height);
            }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg != 0x02E0) { base.WndProc(ref message); return; }
                Edges suggested = (Edges)Marshal.PtrToStructure(message.LParam, typeof(Edges));
                float next = (message.WParam.ToInt64() & 0xFFFF) / 96f * text;
                float ratio = next / Unit;
                message.Result = IntPtr.Zero;
                if (Math.Abs(ratio - 1f) < 0.01f) return;
                Unit = next;
                form.SuspendLayout();
                foreach (LayoutItem item in items) item.Refont(Unit, fallback);
                Follow(new List<ContextMenuStrip>(menus.Keys).ToArray());
                form.Scale(new SizeF(ratio, ratio));
                client = new Size((int)Math.Round(client.Width * ratio), (int)Math.Round(client.Height * ratio));
                form.ResumeLayout(false);
                foreach (Control control in form.Controls) control.PerformLayout();
                form.Location = new Point(suggested.Left, suggested.Top);
                Frame();
            }
        }

        private static Font Bigger(Font font, float factor) { return font == null ? null : new Font(font.FontFamily, font.SizeInPoints * factor, font.Style, GraphicsUnit.Point); }

        // How much bigger a screen's desktop is than the panel showing it, from Windows' display paths: 2 for a 3840 x 2160
        // desktop that AMD's Virtual Super Resolution or NVIDIA's DSR draws onto a 1920 x 1080 screen, 1 for an ordinary one.
        // The panel's width is the smaller of the picture sent to it and the mode it prefers, which is its own.
        private static class Panels
        {
            [StructLayout(LayoutKind.Sequential)] private struct Luid { internal uint Low; internal int High; }

            [StructLayout(LayoutKind.Sequential)]
            private struct PathInfo
            {
                internal Luid SourceAdapter;
                internal uint SourceId, SourceMode, SourceFlags;
                internal Luid TargetAdapter;
                internal uint TargetId, TargetMode, Technology, Rotation, Scaling, RefreshNumerator, RefreshDenominator, ScanLines;
                internal int Available;
                internal uint TargetFlags, Flags;
            }

            // A source mode (Kind 1) is a desktop: its size and where it sits. A target mode (Kind 2) is the picture sent to a screen.
            [StructLayout(LayoutKind.Explicit, Size = 64)]
            private struct ModeInfo
            {
                [FieldOffset(0)] internal uint Kind;
                [FieldOffset(16)] internal uint Width;
                [FieldOffset(20)] internal uint Height;
                [FieldOffset(28)] internal int X;
                [FieldOffset(32)] internal int Y;
                [FieldOffset(40)] internal uint ActiveWidth;
            }

            [StructLayout(LayoutKind.Explicit, Size = 80)]
            private struct PreferredMode
            {
                [FieldOffset(0)] internal uint Type;
                [FieldOffset(4)] internal uint Size;
                [FieldOffset(8)] internal Luid Adapter;
                [FieldOffset(16)] internal uint Id;
                [FieldOffset(20)] internal uint Width;
            }

            [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
            [DllImport("user32.dll")] private static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [Out] PathInfo[] paths, ref uint modeCount, [Out] ModeInfo[] modes, IntPtr topology);
            [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref PreferredMode request);

            // Asking the display driver about a panel while a game runs full screen on it may upset the game, and the answer
            // only changes with the displays, so each screen is asked once until they change (john_sandevistan, 2 Nov).
            private static readonly Dictionary<string, float> asked = new Dictionary<string, float>();
            internal static Func<Screen, float> Read = Measure;

            internal static void Forget() { lock (asked) asked.Clear(); }

            internal static float Shrink(Screen screen, bool busy)
            {
                string key = screen.DeviceName + " " + screen.Bounds;
                float known;
                lock (asked) if (asked.TryGetValue(key, out known)) return known;
                // Opening Mainframe over fullscreen must not make a cold display-driver query (john_sandevistan).
                if (busy) return 1f;
                known = Read(screen);
                lock (asked) asked[key] = known;
                return known;
            }

            private static float Measure(Screen screen)
            {
                try
                {
                    uint pathCount, modeCount;
                    if (GetDisplayConfigBufferSizes(2, out pathCount, out modeCount) != 0) return 1f;
                    PathInfo[] paths = new PathInfo[pathCount];
                    ModeInfo[] modes = new ModeInfo[modeCount];
                    if (QueryDisplayConfig(2, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0) return 1f;
                    for (int i = 0; i < pathCount; i++)
                    {
                        PathInfo path = paths[i];
                        if (path.SourceMode >= modeCount || modes[path.SourceMode].Kind != 1) continue;
                        ModeInfo source = modes[path.SourceMode];
                        if (source.X != screen.Bounds.X || source.Y != screen.Bounds.Y) continue;
                        uint panel = path.TargetMode < modeCount && modes[path.TargetMode].Kind == 2 ? modes[path.TargetMode].ActiveWidth : 0;
                        PreferredMode preferred = new PreferredMode { Type = 3, Size = 80, Adapter = path.TargetAdapter, Id = path.TargetId };
                        if (DisplayConfigGetDeviceInfo(ref preferred) == 0 && preferred.Width > 0) panel = panel == 0 ? preferred.Width : Math.Min(panel, preferred.Width);
                        // A screen turned on its side has its desktop's height along the panel's width.
                        uint across = path.Rotation == 2 || path.Rotation == 4 ? source.Height : source.Width;
                        return panel == 0 ? 1f : Math.Max(1f, across / (float)panel);
                    }
                }
                catch (Exception) { }
                return 1f;
            }
        }

        // What last brought the Mainframe up from minimized in a smoke run, so a section that finds it up can name what did it.
        internal string RestoredBy;
        private FormWindowState sizedState;

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (sizedState == FormWindowState.Minimized && WindowState != FormWindowState.Minimized && SmokeRun.Worker) RestoredBy = Callers() + " by message " + outerMessage;
            sizedState = WindowState;
            SlideSizeChanged();
            Shape();
            Invalidate(true);
        }

        private static string Callers()
        {
            List<string> found = new List<string>();
            foreach (string line in Environment.StackTrace.Split('\n'))
            {
                string frame = line.Trim();
                if (frame.StartsWith("at ", StringComparison.Ordinal)) frame = frame.Substring(3);
                int place = frame.IndexOf(" in ", StringComparison.Ordinal);
                if (place > 0) frame = frame.Substring(0, place);
                if (frame.StartsWith("CapriDesktop.", StringComparison.Ordinal) && frame.IndexOf(".OnSizeChanged", StringComparison.Ordinal) < 0 && frame.IndexOf(".Callers", StringComparison.Ordinal) < 0) found.Add(frame);
                if (found.Count == 6) break;
            }
            return string.Join(" < ", found.ToArray());
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            float s = Unit();
            Graphics graphics = e.Graphics;
            Backdrop(graphics, this, s);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Edging(graphics, this, s);
            if (pageView < ScrollTall)
            {
                // A thin thumb on her right edge shows how much of the page is on screen, and where.
                float rail = Height - 36 * s;
                float thumb = rail * pageView / ScrollTall;
                float at = 18 * s + (rail - thumb) * pageScroll / (ScrollTall - pageView);
                using (Brush track = new SolidBrush(Dash)) graphics.FillRectangle(track, Width - 8 * s, 18 * s, 2 * s, rail);
                using (Brush lit = new SolidBrush(Cyan)) graphics.FillRectangle(lit, Width - 8 * s, at, 2 * s, thumb);
            }
            if (!paged) MainDots(graphics, s, pageScroll, Color.Empty);
        }

        // Her main page's dotted bars, with the page scrolled scroll rows. Given a ground, it clears under them first.
        private void MainDots(Graphics graphics, float s, int scroll, Color ground)
        {
            int shift = (expanded ? SetupHeight : 0) + KeyRow;
            if (expanded) Dots(graphics, s, 210 - scroll, filled, ground);
            if (voiceFilled >= 0) Dots(graphics, s, InstallAt + 24 + shift - arrangedFold - hearingFold - scroll, voiceFilled, ground);
        }

        // The dotted bar her brain setup and her voice downloads share.
        private static void Dots(Graphics graphics, float s, int y, float share, Color ground)
        {
            float pitch = 6 * s;
            int count = (int)(328 / 6f);
            int lit = (int)Math.Round(count * share);
            if (!ground.IsEmpty)
                using (Brush clear = new SolidBrush(ground)) graphics.FillRectangle(clear, 28 * s - 1, y * s - 1, count * pitch + 2, 5 * s + 2);
            using (Brush on = new SolidBrush(Cyan))
            using (Brush off = new SolidBrush(Dash))
                for (int i = 0; i < count; i++) graphics.FillRectangle(i < lit ? on : off, 28 * s + i * pitch, y * s, pitch - 2 * s, 5 * s);
        }

        private static void DrawBand(Graphics graphics, RectangleF band, float s)
        {
            using (Brush fill = new SolidBrush(Band)) graphics.FillRectangle(fill, band);
            using (Brush rule = new SolidBrush(Rule)) graphics.FillRectangle(rule, band.Left, band.Top, band.Width, Math.Max(1, (int)s));
            using (Brush tick = new SolidBrush(Hot)) graphics.FillRectangle(tick, band.Left, band.Top + 7 * s, 2.5f * s, band.Height - 13 * s);
        }

        // What's behind a control: her ground, the wine glow at the top of its window and any section band it crosses, all
        // measured from the window, so every control reads as cut out of one panel.
        private static void Backdrop(Graphics graphics, Control control, float s)
        {
            graphics.Clear(Ground);
            Form window = control as Form ?? control.FindForm();
            if (window == null) return;
            int x = 0, y = 0;
            for (Control at = control; at != null && at != window; at = at.Parent) { x += at.Left; y += at.Top; }
            GraphicsState state = graphics.Save();
            graphics.TranslateTransform(-x, -y);
            float glow = 210 * s;
            if (y < glow && !picturing)
                using (LinearGradientBrush wine = new LinearGradientBrush(new RectangleF(0, -1, 16, glow + 2), Glow, Ground, LinearGradientMode.Vertical))
                {
                    wine.Blend = Fade;
                    graphics.FillRectangle(wine, x, y, control.Width, Math.Min(control.Height, glow - y));
                }
            foreach (Control child in window.Controls)
            {
                Head head = child as Head;
                if (head == null || head.Span <= 0 || !head.Visible || head.Left >= window.ClientSize.Width) continue;
                RectangleF band = head.Band(s);
                if (band.Bottom <= y || band.Top >= y + control.Height || band.Right <= x || band.Left >= x + control.Width) continue;
                DrawBand(graphics, band, s);
            }
            graphics.Restore(state);
        }

        private static readonly Blend Fade = Neon.Fade;

        private static GraphicsPath Cut(RectangleF box, float topLeft, float topRight, float bottomRight, float bottomLeft) { return Neon.Cut(box, topLeft, topRight, bottomRight, bottomLeft); }

        // A window's edge: corners clipped big at the top left and bottom right and small at the others, a dark red line round
        // it, and hot red strokes over the two big corners. The rims draw it again over settings scrolled under her edges.
        private static void Edging(Graphics graphics, Control window, float s) { Neon.Frame(graphics, window.Size, s, 16 * s, 6 * s, 64 * s, 34 * s); }

        // Cuts a window to its clipped corners.
        private static void Clip(Form window, float s) { Neon.Clip(window, 16 * s, 6 * s); }

        private void Shape() { Clip(this, Unit()); }

        private static FontFamily Family(string name)
        {
            try { return new FontFamily(name); }
            catch (ArgumentException) { return null; }
        }

        // Her Mainframe's type: Bahnschrift's semi-condensed cut, or its semi-bold for buttons, titles and switches.
        private static Font Type(float points, bool bold = false)
        {
            FontFamily family = bold ? Heavy : Plain;
            return family != null ? new Font(family, points, FontStyle.Regular, GraphicsUnit.Point) : Look.Mono(points - 0.5f, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        }

        // A window's title, like MAINFRAME: Bahnschrift's condensed semi-bold, big.
        private static Font Display(float points)
        {
            return Narrow != null ? new Font(Narrow, points, FontStyle.Regular, GraphicsUnit.Point) : Look.Mono(points - 3f, FontStyle.Bold, GraphicsUnit.Point);
        }

        private float DeviceScale()
        {
            if (layoutDpi > 0) return layoutDpi / 96f;
            if (monitorDpi > 0) return monitorDpi / 96f;
            try
            {
                if (IsHandleCreated)
                {
                    int dpi = Native.GetDpiForWindow(Handle);
                    if (dpi > 0) return dpi / 96f;
                }
            }
            catch (EntryPointNotFoundException) { }
            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero)) return screen.DpiX / 96f;
        }

        // Her Mainframe size on top of the screen's own scale: 1 unless a bigger size is picked, or Auto finds a desktop
        // bigger than the panel showing it.
        private float zoom = 1f;

        private float Unit() { return unit > 0 ? unit : 1f; }

        // The scale of whichever of her windows a control is on: the Mainframe, their voice server's panel or her SECURITY
        // window, which the smoke test also draws at 150% and 200%.
        private static float ScaleOf(Control control)
        {
            Form form = control.FindForm();
            if (form == null) return 1f;
            Mainframe main = form as Mainframe;
            if (main != null) return main.Unit();
            BrainSheet brain = form as BrainSheet;
            SecuritySheet guarded = form as SecuritySheet;
            LayersSheet layers = form as LayersSheet;
            MixSheet mix = form as MixSheet;
            ServerSheet server = form as ServerSheet;
            ExtrasSheet extras = form as ExtrasSheet;
            ModSheet mods = form as ModSheet;
            IntroSheet intros = form as IntroSheet;
            float zoom = brain != null ? brain.Zoom : guarded != null ? guarded.Zoom : layers != null ? layers.Zoom : mix != null ? mix.Zoom : server != null ? server.Zoom : extras != null ? extras.Zoom : mods != null ? mods.Zoom : intros != null ? intros.Zoom : 1f;
            Rescaler scaler = form.Tag as Rescaler;
            return (scaler != null ? scaler.Unit : 1f) * zoom;
        }

        private int Scaled(int value) { return loaded ? (int)Math.Round(value * Unit()) : value; }

        // Her main page's rows go back where they were built, unscrolled, then scroll back to where they were. A main page grown
        // taller moves her up rather than off the bottom of her screen, as Settings does.
        private void Arrange(bool setupShown)
        {
            if (noAi)
            {
                models.Hide();
                if (modelMenu.Visible) modelMenu.Close();
            }
            int keep = paged ? 0 : ShownScroll;
            if (!paged && pageScroll != 0) { glide.Stop(); EndSlide(); MoveControls(0); }
            PlaceMods();
            expanded = setupShown;
            int top = setupShown ? SetupHeight : 0, shift = top + KeyRow;
            models.Top = Scaled(134);
            int below = voiceFilled >= 0 ? InstallRow : 0;
            int fold = arrangedFold = Fold;
            hearingFold = hearingActions.Length == 0 ? HearingFixRow : 0;
            foreach (KeyValuePair<Control, int> entry in lower) entry.Key.Top = Scaled(entry.Value + shift + (entry.Value >= InstallAt ? below : 0) - (entry.Value > KeyAt ? fold : 0) - (entry.Value > HearingFixAt ? hearingFold : 0));
            installNote.Top = Scaled(InstallAt + 2 + shift - fold - hearingFold);
            installNote.Visible = below > 0;
            foreach (Label step in steps) step.Visible = setupShown;
            setup.Visible = setupShown;
            refresh.Top = Scaled(setupShown ? 226 : 134);
            hint.Top = setup.Bottom + Scaled(10);
            if (!setupShown) hint.Visible = false;
            brainNote.MaximumSize = new Size(Scaled(328), 0);
            voiceNote.MaximumSize = new Size(Scaled(328), 0);
            updateNote.MaximumSize = new Size(Scaled(328), 0);
            if (keysNote != null) keysNote.MaximumSize = new Size(Scaled(328), 0);
            SyncBrainBadge();
            if (brainSheet != null && !brainSheet.IsDisposed) brainSheet.Sync();
            pageView = paged ? Fit() : MainView();
            int wasTall = Height;
            ClientSize = new Size(Scaled(paged ? Wide + Column : Wide), Scaled(pageView));
            ScrollPage(paged ? ShownScroll : keep);
            bool scrolls = pageView < ScrollTall;
            topRim.Visible = bottomRim.Visible = scrolls;
            if (scrolls)
            {
                topRim.Bounds = new Rectangle(Scaled(14), 0, ClientSize.Width - Scaled(28), Scaled(3));
                bottomRim.Bounds = new Rectangle(Scaled(14), ClientSize.Height - Scaled(3), ClientSize.Width - Scaled(28), Scaled(3));
            }
            if (!paged && loaded && FitsScreen && Visible && WindowState == FormWindowState.Normal && Height > wasTall)
            {
                Rectangle area = Area();
                if (Bottom > area.Bottom) Top = Math.Max(area.Top, area.Bottom - Height);
            }
            PictureLaidOut();
            Invalidate(true);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!Quitting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; WindowState = FormWindowState.Minimized; }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { slideHold.Stop(); slideHold.Dispose(); pictureTimer.Stop(); pictureTimer.Dispose(); pictureForget.Stop(); pictureForget.Dispose(); DropPicture(); }
            if (disposing) { glide.Stop(); glide.Dispose(); if (languageFont != null) languageFont.Dispose(); }
            if (disposing) DisposeHints();
            if (disposing) { speakerMenu.Dispose(); screenMenu.Dispose(); if (miniMenu != null) miniMenu.Dispose(); }
            if (disposing) { Application.RemoveMessageFilter(this); modelMenu.Dispose(); voiceMenu.Dispose(); speechModelMenu.Dispose(); micMenu.Dispose(); languageMenu.Dispose(); freeMenu.Dispose(); careMenu.Dispose(); hearingMenu.Dispose(); mixInputMenu.Dispose(); mixOutputMenu.Dispose(); }
            if (disposing && languageFont != null) languageFont.Dispose();
            base.Dispose(disposing);
            if (disposing) foreach (LayoutItem item in layout) item.Dispose();
        }

        private bool restoringFullScreen;

        internal void Restore()
        {
            if (MainframeGlass.Take(this, null)) return;
            bool busy = restoringFullScreen;
            restoringFullScreen = busy || capri.FullScreenDisplay;
            try
            {
                if (!Visible) Show();
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                Activate();
            }
            finally { restoringFullScreen = busy; }
        }

        // Her mainframe tool: opens Mainframe at one of its pages, turning on advanced settings for a page only they show, and
        // scrolls to its heading. Nothing on it changes.
        internal bool OpenTool(string name)
        {
            string page = (name ?? "main").Trim().ToLowerInvariant();
            if (page.Length == 0) page = "main";
            if (!Regex.IsMatch(page, @"\A(main|settings|brain|voice|you|moves|keys|capri|watch|habits|games|clips|security|extras|layers|mixer|personality|memories|mods|plugins)\z")) return false;
            if (MainframeGlass.Take(this, page)) return true;
            if (page == "mods" || page == "plugins")
            {
                ShowMods(true);
                Restore();
                return true;
            }
            if (modded) ShowMods(false);
            bool settings = page != "main" && page != "brain" && page != "voice";
            ShowSettings(settings);
            if (settings && page != "settings" && page != "mixer" && !capri.AdvancedSettings)
            {
                capri.ToggleAdvancedSettings();
                ShowSettings(true);
            }
            Restore();
            if (page == "security") { ShowSecurity(); return true; }
            if (page == "extras") { ShowExtras(); return true; }
            if (page == "layers") { ShowLayersWindow(); return true; }
            if (page == "mixer") { OpenMix(); return true; }
            if (page == "main" || page == "settings") return true;
            string heading = page == "personality" || page == "memories" ? "BRAIN >" : page.ToUpperInvariant() + " >";
            foreach (Control control in Controls)
            {
                if (control.Text != heading || control.Left >= Far || Folded(control)) continue;
                ScrollPage(pageScroll + (int)Math.Floor((control.Top - Scaled(12)) / Unit()));
                return true;
            }
            return true;
        }

        internal void Sync()
        {
            GlassPoke();
            MainframeGlass.Poke(this);
            syncing = true;
            huskMode.Text = HuskWatch.Names[HuskWatch.Choice(capri.HuskMode)];
            huskMode.Enabled = !capri.HuskChanging;
            for (int i = 0; i < HuskWatch.Names.Length; i++)
            {
                ((ToolStripMenuItem)huskMenu.Items[i]).Checked = i == HuskWatch.Choice(capri.HuskMode);
                huskMenu.Items[i].Visible = i < HuskWatch.Choices(capri.HuskMode).Length;
            }
            huskVerbosityBar.Visible = huskVerbosityItem.Visible = capri.HuskMode != 0;
            huskVerbosityItem.Checked = capri.HuskVerbosity;
            huskMode.Invalidate();
            FillThinking();
            hearingChoice.Text = HearingStatus.Choices[capri.HearingChoice];
            hearingChoice.AccessibleName = "Hearing: " + hearingChoice.Text;
            for (int i = 0; i < hearingMenu.Items.Count; i++) ((ToolStripMenuItem)hearingMenu.Items[i]).Checked = i == capri.HearingChoice;
            showHide.Text = capri.IsHidden ? "Show Capri" : "Hide Capri";
            perch.Text = capri.Riding ? "Hop off" : "Ride cursor";
            int near = 0;
            for (int i = 0; i < SizeSteps.Length; i++) if (Math.Abs(SizeSteps[i] - capri.CharacterSize) < Math.Abs(SizeSteps[near] - capri.CharacterSize)) near = i;
            sizeSlider.Value = near;
            sizeName.Text = SizeNames[near];
            checkIns.Checked = capri.CheckIns;
            onTop.Checked = capri.OnTop;
            newMainframe.Checked = !MainframeGlass.Legacy;
            startup.Checked = capri.StartsWithWindows;
            discordSwitch.Checked = capri.OnDiscord;
            security.Text = "Security: " + Security.PresetName;
            blackwallNote.Text = Security.Short;
            if (guard != null && !guard.IsDisposed) guard.Sync();
            if (extras != null && !extras.IsDisposed) extras.Sync();
            ShowWatchScreen(capri.WatchScreenName);
            caughtUp.Checked = capri.CaughtUp;
            followUps.Checked = capri.FollowUps;
            watchMemory.Value = Math.Max(0, Array.IndexOf(WatchLines, capri.WatchMemoryLines));
            watchMemoryName.Text = WatchLineNames[watchMemory.Value];
            ShowStay();
            sitOnWindows.Checked = capri.Sitting;
            remembering.Checked = capri.Remembers;
            fullScreen.Value = capri.FullScreenLevel;
            fullScreenName.Text = FullScreenNames[fullScreen.Value];
            exploreAfter.Value = capri.ExploreAway ? 1 + Math.Max(0, Array.IndexOf(AwayTimes, capri.ExploreAfter)) : 0;
            exploreAfterName.Text = AwayNames[exploreAfter.Value];
            for (int careSync = 0; careSync < careToggles.Length; careSync++)
            {
                CareKind careSetting = (CareKind)careSync;
                careToggles[careSync].Checked = capri.CareOn(careSetting);
                careToggles[careSync].Dimmed = !capri.CheckIns;
                careTimes[careSync].Text = CareTimeName(careSetting, capri.CareTime(careSetting));
                careTimes[careSync].Dimmed = !capri.CheckIns;
                careTimes[careSync].AccessibleName = "Check in on me: " + Care.Names[careSync] + (careSetting == CareKind.Late ? " after " : " every ") + careTimes[careSync].Text;
            }
            careEdit.Dimmed = !capri.CheckIns;
            ShowPersonality();
            liveReactions.Checked = capri.ReactionsOn;
            gameSoundLevel.Value = (capri.GameSoundSensitivity + 5) / 10;
            gameSoundLevelName.Text = SensitivityNames[gameSoundLevel.Value];
            clipGames.Checked = capri.ClipsOn;
            clipMoments.Checked = capri.ClipMomentsOn;
            ClipSettings recording = capri.ClipOptions;
            clipLength.Value = Array.IndexOf(ClipSettings.Lengths, recording.Seconds);
            clipRate.Value = Array.IndexOf(ClipSettings.Rates, recording.Fps);
            clipSize.Value = Array.IndexOf(ClipSettings.Sizes, recording.Resolution);
            clipBits.Value = Array.IndexOf(ClipSettings.Bitrates, recording.Mbps);
            clipPath.Text = recording.Folder;
            clipPath.AccessibleName = "Clips saved in " + recording.Folder;
            fastHands.Checked = capri.FastHandsOn;
            frameSize.Value = Math.Max(0, Array.IndexOf(FrameSizes, capri.MainframeSize));
            ShowFrameSize();
            frameColours.Value = capri.MainframeColours;
            VoiceTier();
            int chosen = Array.IndexOf(Gaps, capri.GlanceGap);
            gap.Value = !capri.Watching ? 0 : 1 + (chosen < 0 ? 5 : chosen);
            gapName.Text = GapNames[gap.Value];
            if (!nickname.Box.Focused) nickname.Box.Text = capri.Nickname;
            SyncLanguages();
            SyncAnswers();
            int loud = 0;
            for (int i = 0; i < Volumes.Length; i++) if (Math.Abs(Volumes[i] - capri.Volume) < Math.Abs(Volumes[loud] - capri.Volume)) loud = i;
            volume.Value = loud;
            volumeName.Text = VolumeNames[loud];
            pitchSlider.Value = capri.VoicePitch + VoiceFx.MostPitch;
            pitchName.Text = PitchNames[pitchSlider.Value];
            ShowLayers();
            int pace = 0;
            for (int i = 0; i < Paces.Length; i++) if (Math.Abs(Paces[i] - capri.VoiceSpeed) < Math.Abs(Paces[pace] - capri.VoiceSpeed)) pace = i;
            paceSlider.Value = pace;
            paceName.Text = PaceNames[pace];
            sounds.Value = Math.Max(0, Math.Min(10, (capri.SoundLevel + 5) / 10));
            soundsName.Text = SoundNames[sounds.Value];
            sleepAfter.Value = Math.Max(0, Array.IndexOf(Sleeps, capri.SleepAfter));
            sleepName.Text = SleepNames[sleepAfter.Value];
            wander.Value = capri.WanderLevel;
            wanderName.Text = WanderNames[wander.Value];
            pops.Value = Math.Max(0, Math.Min(PopNames.Length - 1, capri.PopPace));
            popsName.Text = capri.PopRange ? capri.PopMin + " to " + capri.PopMax + " min" : PopNames[pops.Value];
            dance.Checked = capri.Dancing;
            headPats.Checked = capri.HeadPats;
            patStroke.Value = capri.PatStroke;
            upsetChaos.Checked = capri.UpsetChaos;
            legacyStand.Checked = capri.LegacyStand;
            jealousAIs.Checked = capri.JealousAIs;
            jealousApps.Enabled = capri.JealousAIs;
            for (int jealousPick = 0; jealousPick < Jealous.Apps.Length; jealousPick++) ((ToolStripMenuItem)jealousMenu.Items[jealousPick]).Checked = capri.JealousChosen(Jealous.Apps[jealousPick].Id);
            hologram.Checked = capri.HologramOn;
            bubble.Value = capri.BubbleTime;
            bubbleName.Text = BubbleNames[bubble.Value];
            comments.Value = capri.CommentPaceShown;
            commentsName.Text = Commentary.PaceNames[comments.Value];
            intro.Checked = capri.Intro;
            string introNow = Intros.NameOf(capri.IntroPick);
            if (introPick.Text != introNow) introPick.Text = introNow;
            introPick.Status = introNow;
            if (IntroSheetUp) introSheet.Fill();
            typing.Checked = capri.TypingSound;
            listenCapri.Checked = capri.ListenCapriOn;
            ShowCallApp();
            ShowVoiceInMic();
            miniPlayer.Checked = capri.PlayerOn;
            replies.Value = capri.Wordiness;
            repliesName.Text = ReplyNames[replies.Value];
            recall.Value = Math.Max(0, Array.IndexOf(Recalls, capri.Recall));
            recallName.Text = Lengths[recall.Value];
            if (!localAddress.Box.Focused) localAddress.Box.Text = capri.LocalAddress;
            powerSaver.Value = Math.Max(0, Math.Min(SaverNames.Length - 1, capri.PowerSaver));
            powerSaverName.Text = SaverNames[powerSaver.Value];
            musicApp.Value = Math.Max(0, Math.Min(Hands.MusicSteps().Length - 1, capri.MusicApp));
            musicAppName.Text = Hands.MusicSteps()[musicApp.Value];
            liteMode.Checked = capri.LiteOn;
            SyncSounds();
            SyncWeather();
            SyncDoomscroll();
            SyncHerComputer();
            SyncScanner();
            syncing = false;
        }

        internal string RepliesShown { get { return repliesName.Text; } }

        internal void SlideReplies(int index) { replies.Slide(index); }

        internal void SlideComments(int index) { comments.Slide(index); }

        internal string PowerSaverShown { get { return powerSaverName.Text; } }

        internal void SlidePowerSaver(int steps) { Press(powerSaver, steps); }

        internal string MusicAppShown { get { return musicAppName.Text; } }

        internal string MusicAppRow { get { return Folded(musicApp) ? "folded" : "shown"; } }

        // Simple Settings keeps Power saver on the page and folds In full screen away under it; Advanced Settings shows both.
        internal string SaverRows { get { return (Folded(powerSaver) ? "folded" : "shown") + " | " + (Folded(fullScreen) ? "folded" : "shown"); } }

        internal string PopsShown { get { return popsName.Text; } }

        internal void SlidePops(int steps) { Press(pops, steps); }

        // The HABITS rows and KEYS fit inside the settings page.
        internal bool HabitsFit { get { Rectangle page = PageArea; return page.Contains(fullScreenName.Bounds) && page.Contains(fullScreen.Bounds) && page.Contains(exploreAfter.Bounds) && page.Contains(hideKeys.Bounds) && page.Contains(quietKeys.Bounds); } }

        internal string Status { get { return brainName.Text + " | " + brainNote.Text; } }

        internal bool WatchShown { get { return gap.Value > 0; } }

        internal bool CaughtUpShown { get { return caughtUp.Checked; } }
        internal bool FollowUpsShown { get { return followUps.Checked; } }
        internal string HuskShown { get { return huskMode.Text; } }
        internal bool HuskPicker { get { return huskMode.Chevron && huskMenu.Items.Count == 8 && huskMenu.Items[6] == huskVerbosityBar && huskMenu.Items[7] == huskVerbosityItem && huskMenu.Items[0].Text == "Off" && huskMenu.Items[1].Text == "Claude Code" && huskMenu.Items[2].Text == "Codex" && huskMenu.Items[3].Text == "OpenCode" && huskMenu.Items[4].Text == "All" && huskMenu.Items[5].Text == "Claude Code + Codex"; } }
        internal int WatchMemoryShown { get { return WatchLines[watchMemory.Value]; } }
        internal void FlipFollowUps() { followUps.Checked = !followUps.Checked; }

        internal void FlipCaughtUp() { caughtUp.Checked = !caughtUp.Checked; }

        internal bool StayShown { get { return stayOnModel.Checked; } }
        internal bool StayRowShown { get { return stayOnModel.Visible; } }
        internal bool HuskVerbosityShown { get { return huskVerbosityItem.Checked; } }
        internal bool HuskVerbosityOffered { get { return huskVerbosityItem.Available; } }
        internal bool SitShown { get { return sitOnWindows.Checked; } }
        internal void FlipSit() { sitOnWindows.Checked = !sitOnWindows.Checked; }

        internal void FlipStay() { stayOnModel.Checked = !stayOnModel.Checked; }

        internal bool HasRow(string name) { foreach (Control control in Controls) if (control.Text == name) return true; return false; }
        internal string DesktopSettingsStatus { get { return fullScreenName.Text + " | " + exploreAfterName.Text; } }
        internal void SlideFullScreen(int steps) { Press(fullScreen, steps); }
        internal void SlideExploreAfter(int steps) { Press(exploreAfter, steps); }
        internal bool DesktopSettingsFit
        {
            get
            {
                return PageArea.Contains(fullScreen.Bounds) && PageArea.Contains(fullScreenName.Bounds) && exploreAfter.Top >= fullScreen.Bottom
                    && PageArea.Contains(exploreAfter.Bounds) && PageArea.Contains(exploreAfterName.Bounds) && !string.IsNullOrEmpty(fullScreen.AccessibleName);
            }
        }

        internal bool RemembersShown { get { return remembering.Checked; } }

        internal void FlipRemembering() { remembering.Checked = !remembering.Checked; }

        internal bool CareShown(CareKind kind) { return careToggles[(int)kind].Checked; }

        internal string CareTimeShown(CareKind kind) { return careTimes[(int)kind].Text; }

        internal void FlipCare(CareKind kind) { careToggles[(int)kind].Checked = !careToggles[(int)kind].Checked; }

        internal void FlipCheckIns() { checkIns.Checked = !checkIns.Checked; }

        internal string BrainFits()
        {
            if (!paged) return null;
            Control above = null;
            foreach (Control row in new Control[] { huskMode, thinkingLevel, thinkingExtra, fastHands, stayOnModel, replies, recall, bubble, followUps })
            {
                if (row == stayOnModel && !stayOnModel.Visible) continue;
                if (Hidden(row) != simple || row.TabStop == simple) return "a BRAIN row has the wrong Settings view";
                if (!simple && above != null && Math.Abs(row.Top - above.Top - Scaled(Row)) > 1) return "a BRAIN row is out of place";
                above = row;
            }
            if (Hidden(watchMemory) != simple || Hidden(frameColours) || Hidden(headPats) || Hidden(patStroke)) return "Settings folds the wrong rows above BRAIN";
            return null;
        }

        internal string CareFits()
        {
            if (!paged) return null;
            if (Hidden(checkIns) || !checkIns.TabStop) return "Check in on me is hidden";
            Control above = checkIns;
            for (int row = 0; row < careToggles.Length; row++)
            {
                Toggle toggle = careToggles[row];
                Key time = careTimes[row];
                if (Hidden(toggle) != simple || Hidden(time) != simple || toggle.TabStop == simple || time.TabStop == simple) return "a care row has the wrong Settings view";
                if (!toggle.Enabled || !time.Enabled || toggle.Dimmed != !capri.CheckIns || time.Dimmed != !capri.CheckIns) return "a care row is locked or has the wrong dimming";
                if (!(toggle.AccessibleName ?? "").StartsWith("Check in on me: ", StringComparison.Ordinal) || !(time.AccessibleName ?? "").StartsWith("Check in on me: ", StringComparison.Ordinal)) return "a care row has lost its parent name";
                if (!simple && (Math.Abs(toggle.Top - above.Top - Scaled(Row)) > 1 || Math.Abs(toggle.Top - time.Top) > 1 || toggle.Left != checkIns.Left || toggle.Right > time.Left)) return "a care row is out of place";
                above = toggle;
            }
            if (Hidden(careEdit) != simple || careEdit.TabStop == simple || !careEdit.Enabled || careEdit.Dimmed != !capri.CheckIns) return "Edit check-in lines has the wrong view or dimming";
            if (!(careEdit.AccessibleName ?? "").StartsWith("Check in on me: ", StringComparison.Ordinal)) return "Edit check-in lines has lost its parent name";
            if (!simple && (careEdit.Top < above.Bottom || careEdit.Bottom > pops.Top || careEdit.Left != checkIns.Left)) return "Edit check-in lines is out of place";
            if (Hidden(pops) != simple || Hidden(popTimes) != simple || pops.TabStop == simple || popTimes.TabStop == simple) return "a pop-in row has the wrong Settings view";
            if (!simple && (popTimes.Top < pops.Bottom || popTimes.Bottom > onTop.Top || popTimes.Left != checkIns.Left)) return "a pop-in row is out of place";
            if (!(popTimes.AccessibleName ?? "").StartsWith("Check in on me: ", StringComparison.Ordinal)) return "Pop-in times has lost its parent name";
            if (simple && Math.Abs(onTop.Top - checkIns.Top - Scaled(Row)) > 1) return "Simple Settings left a gap under Check in on me";
            string tip = checkIns.AccessibleDescription ?? "";
            foreach (string kind in new[] { "visits", "attention", "cheers", "busy-PC", "water", "stretch", "look away", "sleep", "meals", "game breaks", "boredom" })
                if (!tip.Contains(kind)) return "Check in on me's tip missed " + kind;
            return null;
        }

        internal long CareLight()
        {
            List<Control> rows = new List<Control>();
            rows.AddRange(careToggles);
            rows.AddRange(careTimes);
            rows.Add(careEdit);
            long light = 0;
            foreach (Control row in rows)
                using (Bitmap paper = new Bitmap(row.Width, row.Height))
                {
                    row.DrawToBitmap(paper, row.ClientRectangle);
                    for (int y = 0; y < paper.Height; y++)
                        for (int x = 0; x < paper.Width; x++)
                        {
                            Color ink = paper.GetPixel(x, y);
                            light += ink.R + ink.G + ink.B;
                        }
                }
            return light;
        }

        internal void PickCareTime(CareKind kind, int time)
        {
            CareChoices(kind);
            foreach (ToolStripMenuItem carePick in careMenu.Items)
                if (carePick.Text == CareTimeName(kind, time)) { carePick.PerformClick(); break; }
            careMenu.Close();
        }
        internal bool ClipsShown { get { return clipGames.Checked; } }

        internal void FlipClips() { clipGames.Checked = !clipGames.Checked; }

        internal bool ReactionsShown { get { return liveReactions.Checked; } }

        internal void FlipReactions() { liveReactions.Checked = !liveReactions.Checked; }

        internal string GameSensitivityShown { get { return gameSoundLevelName.Text; } }
        internal Rectangle GameSensitivityAt { get { return gameSoundLevel.Bounds; } }
        internal Rectangle ReactionsAt { get { return liveReactions.Bounds; } }
        internal void SetGameSensitivityShown(int step) { gameSoundLevel.Value = step; }

        internal bool ClipMomentsShown { get { return clipMoments.Checked; } }

        internal bool ClipsFolderShown { get { return clipsFolder != null && clipsFolder.Parent != null; } }

        internal bool ClipsSectionShown { get { return paged && !Folded(clipHead) && !Folded(clipChoose) && clipHead.Left < Far; } }
        internal bool SimpleGameControls { get { return !simple || (!Folded(gameSoundLevel) && Folded(fastHands)); } }

        internal void CheckDisplayDeferral(Action<bool> fullscreen)
        {
            Func<Screen, float> readWas = Panels.Read;
            int queries = 0;
            FormWindowState state = WindowState;
            bool restored = false;
            Screen screen = Screen.FromControl(this);
            EventHandler focused = delegate
            {
                if (WindowState != FormWindowState.Normal) return;
                fullscreen(false);
                Wanted();
                if (!restoringFullScreen || Panels.Shrink(screen, restoringFullScreen || capri.FullScreenDisplay) != 1f || queries != 1)
                    throw new Exception("Restoring Mainframe forgot the fullscreen game when focus changed.");
                restored = true;
            };
            try
            {
                Panels.Forget();
                Panels.Read = delegate { queries++; return 1.5f; };
                if (Panels.Shrink(screen, true) != 1f || queries != 0) throw new Exception("Fullscreen Mainframe queried a cold display driver.");
                if (Panels.Shrink(screen, false) != 1.5f || queries != 1 || Panels.Shrink(screen, true) != 1.5f || queries != 1) throw new Exception("Mainframe did not reuse its cached panel scale.");
                Panels.Forget();
                if (Panels.Shrink(screen, true) != 1f || queries != 1) throw new Exception("A display change queried the driver while fullscreen.");
                fullscreen(true);
                WindowState = FormWindowState.Minimized;
                Resize += focused;
                Restore();
                Resize -= focused;
                if (!restored || restoringFullScreen) throw new Exception("Mainframe did not hold and release its fullscreen restore guard.");
                if (Panels.Shrink(screen, capri.FullScreenDisplay) != 1.5f || queries != 2) throw new Exception("Mainframe did not resume panel queries after restoring.");
            }
            finally { Resize -= focused; fullscreen(false); WindowState = state; Panels.Read = readWas; Panels.Forget(); }
        }

        internal void PickClipOptions(int seconds, int fps, int resolution, int mbps)
        {
            clipLength.Slide(Array.IndexOf(ClipSettings.Lengths, seconds));
            clipRate.Slide(Array.IndexOf(ClipSettings.Rates, fps));
            clipSize.Slide(Array.IndexOf(ClipSettings.Sizes, resolution));
            clipBits.Slide(Array.IndexOf(ClipSettings.Bitrates, mbps));
        }

        internal void ShowClipSection() { ScrollPage(pageScroll + (int)Math.Floor((clipHead.Top - Scaled(12)) / Unit())); }

        internal void FlipClipMoments() { clipMoments.Checked = !clipMoments.Checked; }

        internal bool ElevenShown { get { return voiceRow == 3 && cloudName == Eleven && voiceRungs[3].Checked && !voiceRungs[0].Checked && !voiceRungs[1].Checked && !voiceRungs[2].Checked; } }

        // The VOICE row picked, what its two rows show and how far the rest folds up, for the smoke test.
        internal string VoiceTierStatus
        {
            get
            {
                string[] names = { "OFF", "PREBUILT LOCAL", "CUSTOM LOCAL", "CLOUD VOICE" };
                bool elevenLabs = voiceRow == 3 && cloudName == Eleven;
                return names[voiceRow] + " | " + (voiceRow != 3 ? "-" : elevenLabs ? "key" : cloudName) + " | " + (voiceRow == 1 ? "free voice" : voiceRow == 2 ? "voice model" : elevenLabs && keySaved ? "voice id" : "-") + " | fold " + arrangedFold;
            }
        }

        internal string Overlap()
        {
            for (int i = 0; i < Controls.Count; i++)
                for (int j = i + 1; j < Controls.Count; j++)
                {
                    Control a = Controls[i], b = Controls[j];
                    if (Hidden(a) || Hidden(b)) continue;
                    if (!a.Visible || !b.Visible || (a is Label && a.Text.Length == 0) || (b is Label && b.Text.Length == 0)) continue;
                    if (a.Bounds.IntersectsWith(b.Bounds)) return a.Text + " / " + b.Text;
                }
            return null;
        }

        internal string TextFits()
        {
            using (Bitmap paper = new Bitmap(1, 1))
            using (Graphics graphics = Graphics.FromImage(paper)) return TextFits(graphics);
        }

        private string TextFits(Graphics graphics)
        {
            List<KeyValuePair<string, Rectangle>> text = new List<KeyValuePair<string, Rectangle>>();
            foreach (Control control in Controls)
            {
                if (Hidden(control)) continue;
                string problem = CheckText(graphics, control, Point.Empty, text, control.Visible);
                if (problem != null) return problem;
            }
            for (int first = 0; first < text.Count; first++)
                for (int second = first + 1; second < text.Count; second++)
                    if (text[first].Value.IntersectsWith(text[second].Value)) return text[first].Key + " overlaps " + text[second].Key;
            return null;
        }

        private static string CheckText(Graphics graphics, Control control, Point origin, List<KeyValuePair<string, Rectangle>> text, bool shown)
        {
            Point at = new Point(origin.X + control.Left, origin.Y + control.Top);
            string name = control.GetType().Name + " at " + at.X + "," + at.Y;
            List<KeyValuePair<string, Rectangle>> visible = shown ? text : null;
            TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            Rectangle area = control.ClientRectangle;
            float scale = ScaleOf(control);
            string problem = null;
            Entry entry = control as Entry;
            Rung rung = control as Rung;
            Toggle toggle = control as Toggle;
            Slider slider = control as Slider;
            Key key = control as Key;
            Label label = control as Label;
            TextBox box = control as TextBox;
            PlugTile tile = control as PlugTile;
            if (entry != null)
            {
                problem = FitsText(graphics, entry.Cue, entry.Box.Font, entry.Box.Bounds, flags, at, name + " cue", visible);
            }
            else if (box != null)
            {
                Size line = TextRenderer.MeasureText(graphics, "Mg", box.Font, Size.Empty, flags);
                if (line.Height > box.Height || !box.Parent.ClientRectangle.Contains(box.Bounds)) problem = name + " clips the input line";
            }
            else if (rung != null)
            {
                int left = (int)(24 * scale);
                problem = FitsText(graphics, rung.Text, rung.Font, new Rectangle(left, 0, rung.Width - left, rung.Height), flags, at, name + " name", visible);
                int rungAfter = left + TextRenderer.MeasureText(graphics, rung.Text, rung.Font, Size.Empty, flags).Width + (int)(8 * scale);
                if (problem == null) problem = FitsText(graphics, rung.Hint, rung.HintFont ?? rung.Font, new Rectangle(rungAfter, 0, Math.Max(0, rung.Width - rungAfter), rung.Height), flags, at, name + " hint", visible);
                if (problem == null) problem = FitsText(graphics, rung.Flag, rung.FlagFont ?? rung.Font, new Rectangle(0, 0, rung.Width - (int)(6 * scale), rung.Height), flags | TextFormatFlags.Right, at, name + " flag", visible);
            }
            else if (toggle != null)
            {
                problem = FitsText(graphics, toggle.Text, toggle.Font, new Rectangle(0, 0, toggle.NameRoom, toggle.Height), flags, at, name + " name", visible);
                float line = Math.Max(1f, scale), wide = toggle.Switch * scale, gap = 4 * scale, half = (wide - gap) / 2, start = toggle.Width - wide;
                using (Font small = toggle.SmallFont())
                {
                    if (problem == null) problem = FitsText(graphics, "OFF", small, Rectangle.Round(new RectangleF(start + line / 2, line / 2, half - line, toggle.Height - line)), flags | TextFormatFlags.HorizontalCenter, at, name + " off", visible);
                    if (problem == null) problem = FitsText(graphics, "ON", small, Rectangle.Round(new RectangleF(start + half + gap + line / 2, line / 2, half - line, toggle.Height - line)), flags | TextFormatFlags.HorizontalCenter, at, name + " on", visible);
                }
                if (toggle.Hint != null && problem == null)
                {
                    int toggleAfter = TextRenderer.MeasureText(graphics, toggle.Text, toggle.Font, Size.Empty, flags).Width + (int)(10 * scale);
                    Font hintFont = toggle.HintFont ?? toggle.Font;
                    if (toggleAfter + TextRenderer.MeasureText(graphics, toggle.Hint, hintFont, Size.Empty, flags).Width <= toggle.NameRoom)
                        problem = FitsText(graphics, toggle.Hint, hintFont, new Rectangle(toggleAfter, 0, toggle.NameRoom - toggleAfter, toggle.Height), flags, at, name + " hint", visible);
                }
            }
            else if (slider != null)
            {
                int reach = slider.Stepper ? (int)(26 * scale) : 0;
                area = new Rectangle(reach, 0, slider.Width - 2 * reach, slider.Stepper ? (int)(slider.Height - 4 * scale) : slider.Height);
                problem = FitsText(graphics, slider.Shown, slider.Font, area, flags | TextFormatFlags.HorizontalCenter, at, name, visible);
                foreach (string choice in slider.Choices)
                {
                    if (problem != null) break;
                    problem = FitsText(graphics, choice, slider.Font, area, flags, at, name + " choice", null);
                }
            }
            else if (key != null)
            {
                if (key.Ellipsis) flags |= TextFormatFlags.EndEllipsis;
                if (key.Chevron) area = new Rectangle((int)(10 * scale), 0, key.Width - (int)(32 * scale), key.Height);
                problem = FitsText(graphics, key.Text, key.Font, area, flags | (key.Chevron ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter), at, name, visible);
            }
            else if (tile != null)
            {
                TextFormatFlags centred = flags | TextFormatFlags.HorizontalCenter | (tile.Mod != null && tile.Mod.Starter ? TextFormatFlags.SingleLine : TextFormatFlags.EndEllipsis);
                problem = FitsText(graphics, tile.Text, tile.Font, tile.NameArea(scale), centred, at, name + " name", visible);
                if (problem == null) using (Font small = tile.SmallFont()) problem = FitsText(graphics, tile.State, small, tile.StateArea(scale), flags | TextFormatFlags.HorizontalCenter, at, name + " state", visible);
            }
            else if (label != null)
            {
                Head head = label as Head;
                string words = head != null ? head.Shown : label.Text;
                TextFormatFlags labelFlags = TextFormatFlags.NoPrefix | (head != null ? TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter : TextFormatFlags.WordBreak);
                if (label.AutoEllipsis) labelFlags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
                if (label.TextAlign == ContentAlignment.MiddleRight) labelFlags |= TextFormatFlags.Right | TextFormatFlags.VerticalCenter;
                problem = FitsText(graphics, words, label.Font, area, labelFlags, at, name, visible);
            }
            if (problem != null) return problem;
            foreach (Control child in control.Controls)
            {
                problem = CheckText(graphics, child, at, text, shown && child.Visible);
                if (problem != null) return problem;
            }
            return null;
        }

        private static string FitsText(Graphics graphics, string words, Font font, Rectangle area, TextFormatFlags flags, Point origin, string name, List<KeyValuePair<string, Rectangle>> text)
        {
            if (string.IsNullOrEmpty(words)) return null;
            Size proposed = (flags & (TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis)) != 0 ? new Size(Math.Max(1, area.Width), int.MaxValue) : Size.Empty;
            Size measured = TextRenderer.MeasureText(graphics, words, font, proposed, flags);
            if ((flags & TextFormatFlags.EndEllipsis) != 0) measured.Width = Math.Min(measured.Width, area.Width);
            if (measured.Width > area.Width || measured.Height > area.Height) return name + " needs " + measured.Width + "x" + measured.Height + " in " + area.Width + "x" + area.Height;
            int x = area.X, y = area.Y;
            if ((flags & TextFormatFlags.Right) != 0) x += area.Width - measured.Width;
            else if ((flags & TextFormatFlags.HorizontalCenter) != 0) x += (area.Width - measured.Width) / 2;
            if ((flags & TextFormatFlags.VerticalCenter) != 0) y += (area.Height - measured.Height) / 2;
            if (text != null) text.Add(new KeyValuePair<string, Rectangle>(name, new Rectangle(origin.X + x, origin.Y + y, measured.Width, measured.Height)));
            return null;
        }

        // A settings control that pokes out past the page's edge, or null.
        internal string Outside()
        {
            Rectangle page = PageArea;
            foreach (KeyValuePair<Control, int> entry in pageLeft)
            {
                Control control = entry.Key;
                if (Folded(control) || !control.Visible || (control is Label && control.Text.Length == 0)) continue;
                if (!page.Contains(control.Bounds)) return control.Text.Length > 0 ? control.Text : control.AccessibleName;
            }
            return null;
        }

        // The whole settings page, scrolled or not, in the window's own px.
        private Rectangle PageArea { get { return paged ? new Rectangle(0, -Scaled(pageScroll), Math.Max(ClientSize.Width, Scaled(Wide + Column)), Math.Max(ClientSize.Height, Scaled(PageNow))) : ClientRectangle; } }

        // True when Windows made the window narrower than the page it lays out, like a 1024-wide desktop at 150%.
        internal bool PageClamped { get { return ClientSize.Width < Scaled(paged ? Wide + Column : Wide); } }

        // Settings on a short screen: how much shows (or whole) and whether the rims hold her frame together.
        internal string ScrollStatus { get { return (pageView < ScrollTall ? pageView + " tall" : "whole") + " | " + (topRim.Visible && bottomRim.Visible ? "rims" : "-"); } }

        internal int Scrolled { get { return pageScroll; } }

        internal bool Gliding { get { return glide.Enabled; } }

        internal int ScrollMost { get { return Math.Max(0, ScrollTall - pageView); } }

        internal int BackTop { get { return more.Top; } }

        internal bool HideKeyShows { get { return ClientRectangle.Contains(hideKeys.Bounds) && ClientRectangle.Contains(quietKeys.Bounds); } }

        internal int Px(int value) { return Scaled(value); }

        // DrawToBitmap paints child controls bottom to top, so a screenshot draws the rims again over what's under them, as the screen does.
        internal void DrawRims(Bitmap panel)
        {
            foreach (Rim rim in new[] { topRim, bottomRim })
            {
                if (!rim.Visible) continue;
                using (Bitmap strip = new Bitmap(rim.Width, rim.Height))
                using (Graphics graphics = Graphics.FromImage(panel))
                {
                    rim.DrawToBitmap(strip, new Rectangle(Point.Empty, rim.Size));
                    graphics.DrawImageUnscaled(strip, rim.Location);
                }
            }
        }

        // Turns the mouse wheel over the In full screen slider, so it reaches the page the way a real wheel does.
        internal void Wheel(int notches, bool settle = true)
        {
            Point at = fullScreen.PointToScreen(new Point(fullScreen.Width / 2, fullScreen.Height / 2));
            for (int i = 0; i < Math.Abs(notches); i++)
                Native.SendMessage(fullScreen.Handle, 0x020A, new IntPtr((notches > 0 ? 120 : -120) << 16), new IntPtr((at.Y << 16) | (at.X & 0xFFFF)));
            if (settle) Settle();
        }

        // Tabs through Settings from Back and names the first control that gets focus without all of it showing, or null.
        internal string TabShows(out string limit)
        {
            limit = null;
            Restore();
            if (Control.MouseButtons != MouseButtons.None) { limit = "a mouse button is held"; return null; }
            if (!more.Focus() || !more.Focused) { limit = "Windows did not give Settings keyboard focus"; return null; }
            Control from = more;
            bool keys = false;
            for (int i = 0; i < 160; i++)
            {
                if (Control.MouseButtons != MouseButtons.None) { limit = "a mouse button was pressed during the Tab walk"; return null; }
                if (!ContainsFocus) { limit = "Settings lost keyboard focus during the Tab walk"; return null; }
                if (!SelectNextControl(from, true, true, true, true)) break;
                Control at = ActiveControl;
                if (!ContainsFocus) { limit = "Settings lost keyboard focus during the Tab walk"; return null; }
                if (at == null || at == from || at == more) break;
                if (!at.ContainsFocus) return "Tab selected a control without moving keyboard focus";
                Control whole = at;
                while (whole.Parent != this) whole = whole.Parent;
                if (!ClientRectangle.Contains(whole.Bounds)) return "Tab reached " + (whole.AccessibleName ?? whole.Text) + " half off the screen";
                keys = keys || whole == quietKeys;
                from = at;
            }
            if (!more.Focus() || !more.Focused) { limit = "Windows did not return keyboard focus to Back"; return null; }
            return keys ? null : "Tab never reached the quiet key";
        }

        internal string VoiceStyleStatus { get { return pitchName.Text + " | " + paceName.Text + " | " + robotName.Text + " | " + glitchName.Text; } }

        // Drags one of her voice's sliders and lets go there, as they would: 0 pitch, 1 speed, 2 glitch, 3 robot.
        internal void SlideVoice(int which, int index) { (which == 0 ? pitchSlider : which == 1 ? paceSlider : which == 2 ? glitchSlider : robotSlider).Slide(index); }

        internal string GapShown { get { return gapName.Text; } }

        internal void SlideGap(int steps) { Press(gap, steps); }

        // Arrow keys on a slider, the way they'd press them.
        private static void Press(Slider slider, int steps) { slider.Focus(); for (int i = 0; i < Math.Abs(steps); i++) { KeyEventArgs press = new KeyEventArgs(steps > 0 ? Keys.Right : Keys.Left); typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(slider, new object[] { press }); } }

        internal void Searching()
        {
            shownCloud = null;
            shownServer = false;
            brainName.Text = "Looking for a brain...";
            brainNote.Text = "";
            modelMenu.Items.Clear();
            menuRemote = null;
            menuModels = null;
            models.Visible = false;
            hint.Visible = false;
            Arrange(false);
        }

        internal void ShowOllama(string[] installed, string chosen)
        {
            shownCloud = null;
            shownServer = false;
            brainName.Text = "Ollama · " + chosen;
            brainNote.Text = capri.LiteOn ? LiteResting : "Running on this PC";
            models.Text = chosen;
            models.Visible = true;
            hint.Visible = false;
            lastInstalled = installed;
            LocalMenu(chosen, null);
            Arrange(false);
        }

        internal void ShowServers(List<Cloud> servers, string[] installed, Pick local)
        {
            lastServers = servers;
            lastInstalled = installed;
            lastLocal = local;
        }

        private void LocalMenu(string chosen, Cloud remote)
        {
            menuRemote = null;
            modelMenu.Items.Clear();
            foreach (string name in lastInstalled ?? new string[0])
            {
                string pick = name;
                ToolStripMenuItem item = new ToolStripMenuItem("Ollama · " + name, null, delegate { capri.ChooseLocalBrain(null, pick, null); ShowOllama(lastInstalled, pick); });
                item.Checked = remote == null && name == chosen;
                modelMenu.Items.Add(item);
            }
            if (lastLocal != null) modelMenu.Items.Add(Choice("Built-in · " + lastLocal.Name, remote == null && chosen == lastLocal.Name, delegate { capri.ChooseLocalBrain(null, lastLocal.Name, lastLocal); ShowLocal(lastLocal); }));
            List<Cloud> listed = new List<Cloud>(lastServers);
            if (remote != null && !listed.Exists(candidate => candidate.Source == remote.Source)) listed.Add(remote);
            foreach (Cloud server in listed)
            {
                Cloud pick = new Cloud(server.Port, server.Model, server.Host);
                modelMenu.Items.Add(Choice(pick.Name + " · " + pick.Model, remote != null && remote.Source == pick.Source, delegate { capri.ChooseLocalBrain(pick, pick.Model, null); ShowCloud(pick, null); }));
            }
        }

        internal string[] BrainChoices { get { List<string> choices = new List<string>(); foreach (ToolStripItem item in modelMenu.Items) choices.Add(item.Text); return choices.ToArray(); } }

        internal void ShowProvider(string address, bool keyed, string model, string[] found)
        {
            shownCloud = null;
            shownServer = true;
            brainName.Text = "My provider" + (model == null ? "" : " · " + model);
            brainNote.Text = keyed ? "Using your provider with a key" : "Using your server with no key";
            models.Text = model;
            models.Visible = model != null;
            hint.Visible = false;
            menuRemote = null;
            menuModels = null;
            List<ToolStripItem> choices = new List<ToolStripItem>();
            foreach (string name in found ?? new string[0])
            {
                string pick = name;
                choices.Add(Choice(pick, pick == model, delegate { capri.ChooseProviderModel(address, pick, found); }));
            }
            DropPcItems();
            modelMenu.SuspendLayout();
            modelMenu.Items.Clear();
            modelMenu.Items.AddRange(choices.ToArray());
            modelMenu.ResumeLayout();
            PcBrainItems();
            Arrange(false);
        }

        private void SyncBrainBadge()
        {
            if (brainKind == null) return;
            string label;
            if (noAi) label = "No AI";
            else if (shownCloud != null && shownCloud.Plan) label = "Plan";
            else if (shownCloud != null && shownCloud.Kind == "local") label = "Local";
            else if (shownCloud != null) label = (tier == 1 || (tier == 0 && Cloud.MediumKind(shownCloud.Kind))) ? "Free" : "Paid";
            else if (tier == 0 && shownServer) label = "Your server";
            else if (tier == 1) label = "Free";
            else if (tier == 2) label = shownPlan != null ? "Plan" : "Paid";
            else label = "Local";
            brainKind.Text = label;
            brainKind.ForeColor = label == "Paid" ? Neon.Amber : label == "No AI" ? Faint : (label == "Free" || label == "Plan") ? Cyan : White;
        }

        internal void OpenBrain(string selectId = null)
        {
            if (brainSheet != null && !brainSheet.IsDisposed && brainSheet.Zoom != zoom) brainSheet.Close();
            if (brainSheet == null || brainSheet.IsDisposed) brainSheet = new BrainSheet(this, zoom);
            if (!string.IsNullOrEmpty(selectId)) brainSheet.SelectProvider(selectId);
            brainSheet.Fill();
            if (!brainSheet.Visible) brainSheet.Show(this);
            else brainSheet.Activate();
        }

        internal void OpenProvider()
        {
            string active = capri.BrainProviderId();
            OpenBrain(BrainProviders.EndpointIdOf(active) != null ? active : "new-custom");
        }

        internal void ProviderProblem(string text)
        {
            if (brainSheet != null && !brainSheet.IsDisposed) brainSheet.Say(text);
            ShowProblem(text);
        }

        internal bool BrainSheetOpen { get { return brainSheet != null && !brainSheet.IsDisposed && brainSheet.Visible; } }

        internal void SelectSheetProvider(string id) { if (brainSheet != null && !brainSheet.IsDisposed) brainSheet.SelectProvider(id); }

        internal string SheetSelectedId { get { return brainSheet == null || brainSheet.IsDisposed ? null : brainSheet.SelectedId; } }

        internal string SheetBadge { get { return brainSheet == null || brainSheet.IsDisposed ? "" : brainSheet.DetailBadge; } }

        internal string SheetNote { get { return brainSheet == null || brainSheet.IsDisposed ? "" : brainSheet.Status; } }

        internal string[] SheetRowIds { get { return brainSheet == null || brainSheet.IsDisposed ? new string[0] : brainSheet.RowIds; } }

        internal void TypeSheetKey(string secret) { if (brainSheet != null && !brainSheet.IsDisposed) brainSheet.TypeKey(secret); }

        internal void PressSheetButton(string text) { if (brainSheet != null && !brainSheet.IsDisposed) brainSheet.Press(text); }

        internal void CloseBrain() { if (brainSheet != null && !brainSheet.IsDisposed) brainSheet.Close(); }

        internal void TypeProvider(string address, string key) { brainSheet.Type(address, key); }

        internal void FillCustomProvider(string name, string address, string key) { if (brainSheet != null && !brainSheet.IsDisposed) brainSheet.FillCustom(name, address, key); }

        internal void ConnectProvider() { brainSheet.Connect(); }

        internal string ProviderNote { get { return brainSheet == null || brainSheet.IsDisposed ? "" : brainSheet.Status; } }

        internal bool ProviderMaskedAndEmpty { get { return brainSheet != null && !brainSheet.IsDisposed && brainSheet.MaskedAndEmpty; } }

        internal bool ProviderSavedEnabled { get { return brainSheet != null && !brainSheet.IsDisposed && brainSheet.SavedEnabled; } }

        internal void PressProvider(string button) { brainSheet.Press(button); }

        internal void CloseProvider() { CloseBrain(); }

        internal string ProviderAt(float zoom)
        {
            using (BrainSheet drawn = new BrainSheet(this, zoom))
            {
                drawn.SelectProvider("new-custom");
                drawn.Fill();
                drawn.Show(this);
                foreach (string status in new[] { "Provider forgotten.", "That address doesn't work. Try https://... or http://localhost:1234.", "Use https:// for a provider elsewhere. A key over plain http isn't safe.", "Stopped using it. Couldn't remove the saved provider." })
                {
                    drawn.Say(status);
                    string problem = drawn.Crowded();
                    if (problem != null) return problem;
                }
                foreach (string id in new[] { "local", "nvidia", "google", "openrouter", "openai", "claude-plan", "chatgpt-plan", "no-ai" })
                {
                    drawn.SelectProvider(id);
                    drawn.Fill();
                    string problem = drawn.Crowded();
                    if (problem != null) return problem;
                }
                return null;
            }
        }

        internal string SheetsAt(float zoom)
        {
            using (ServerSheet server = new ServerSheet(this, zoom))
            using (BrainSheet brain = new BrainSheet(this, zoom))
            {
                server.Fill(false, null);
                brain.SelectProvider("new-custom");
                brain.Fill();
                server.Show(this);
                brain.Show(this);
                if (!server.ScaledToScreen) return "The voice panel's boxes didn't grow with the Mainframe's size.";
                if (Math.Abs(((Control)brain.AcceptButton).Width - brain.AcceptWidth * ScaleOf(brain)) > 1) return "The brain sheet's primary button didn't grow with the Mainframe's size.";
                string crowded = brain.Crowded();
                if (crowded != null) return "The brain sheet is crowded: " + crowded;
                ContextMenuStrip[] menus = server.Menus;
                float size = server.Font.SizeInPoints;
                foreach (ContextMenuStrip menu in menus)
                    if (Math.Abs(menu.Font.SizeInPoints - size) > 0.1f || ReferenceEquals(menu.Font, server.Font)) return "A voice panel menu doesn't hold its own copy of the panel's font.";
                if (ReferenceEquals(menus[0].Font, menus[1].Font)) return "The voice panel's menus share one font.";
                int dpi = Native.GetDpiForWindow(server.Handle);
                if (dpi <= 0) return "The voice panel has no screen DPI.";
                int denser = (int)Math.Round(dpi * 1.5f);
                IntPtr suggested = Marshal.AllocHGlobal(16);
                try
                {
                    Marshal.Copy(new[] { server.Left, server.Top, server.Left + (int)Math.Round(server.Width * 1.5f), server.Top + (int)Math.Round(server.Height * 1.5f) }, 0, suggested, 4);
                    Native.SendMessage(server.Handle, 0x02E0, new IntPtr(denser | (denser << 16)), suggested);
                }
                finally { Marshal.FreeHGlobal(suggested); }
                if (Math.Abs(server.Font.SizeInPoints - size * 1.5f) > 0.1f) return "The voice panel's text didn't follow a denser screen.";
                foreach (ContextMenuStrip menu in menus)
                    if (Math.Abs(menu.Font.SizeInPoints - size * 1.5f) > 0.1f) return "A voice panel menu didn't follow a denser screen.";
                return null;
            }
        }

        internal void PickBrain(int index) { ((ToolStripMenuItem)modelMenu.Items[index]).PerformClick(); }

        // Thinking is always about the brain she's on, so a new brain or model refills its row and greys what that model can't take.
        private void FillThinking()
        {
            int level = capri.ThinkingLevel;
            thinkingLevel.Text = ThinkingLevels.Names[level];
            for (int i = 0; i < thinkingMenu.Items.Count; i++)
            {
                ToolStripMenuItem row = (ToolStripMenuItem)thinkingMenu.Items[i];
                string why = capri.ThinkingWhy(i);
                string text = why == null ? ThinkingLevels.Names[i] : ThinkingLevels.Names[i] + " · " + why;
                if (row.Text != text) row.Text = text;
                row.Enabled = why == null;
                row.Checked = i == level;
            }
            thinkingLevel.Invalidate();
            thinkingExtra.Text = capri.ThinkingExtra == null ? "Add" : "Edit";
            thinkingExtra.Enabled = capri.ThinkingOpen;
            thinkingExtra.Invalidate();
            if (thinkingSheet != null && !thinkingSheet.IsDisposed && thinkingSheet.Source != capri.ThinkingSource) thinkingSheet.Fill();
        }

        internal void OpenThinkingExtra()
        {
            if (thinkingSheet != null && !thinkingSheet.IsDisposed && thinkingSheet.Zoom != zoom) thinkingSheet.Close();
            if (thinkingSheet == null || thinkingSheet.IsDisposed) thinkingSheet = new ThinkingSheet(this, zoom);
            thinkingSheet.Fill();
            if (!thinkingSheet.Visible) thinkingSheet.Show(this);
            else thinkingSheet.Activate();
        }

        internal string ThinkingShown { get { return thinkingLevel.Text; } }
        internal string ThinkingRow(int level) { return thinkingMenu.Items[level].Text; }
        internal bool ThinkingRowOpen(int level) { return thinkingMenu.Items[level].Enabled; }
        internal void PickThinking(int level) { ((ToolStripMenuItem)thinkingMenu.Items[level]).PerformClick(); }
        internal string ThinkingExtraKey { get { return thinkingExtra.Text; } }
        internal bool ThinkingExtraOpen { get { return thinkingExtra.Enabled; } }
        internal bool ThinkingTip { get { return hints.ContainsKey(thinkingLevel) && hints.ContainsKey(thinkingExtra); } }
        internal void TypeThinkingExtra(string text) { thinkingSheet.Type(text); }
        internal void SaveThinkingExtra() { thinkingSheet.Save(); }
        internal string ThinkingExtraNote { get { return thinkingSheet == null || thinkingSheet.IsDisposed ? "" : thinkingSheet.Status; } }
        internal string ThinkingExtraCrowded { get { return thinkingSheet.Crowded(); } }
        internal void CloseThinkingExtra() { if (thinkingSheet != null && !thinkingSheet.IsDisposed) thinkingSheet.Close(); }

        // The cloud brain and list her model menu was last built from.
        private Cloud menuRemote, forgotten;
        private string[] menuModels;

        internal void ForgotText(Cloud remote) { forgotten = remote; }

        private readonly List<ToolStripItem> pcItems = new List<ToolStripItem>();
        private bool pcOffered;
        private int pcMode;
        internal static readonly string[] PcBrainNames = { "Her PC brain: off", "Her PC brain: backup", "Her PC brain: first" };

        private string pcName;

        internal void ShowPcBrain(bool offered, int mode, string name) { pcOffered = offered; pcMode = mode; pcName = name; }

        private void DropPcItems()
        {
            foreach (ToolStripItem item in pcItems) { modelMenu.Items.Remove(item); item.Dispose(); }
            pcItems.Clear();
        }

        private void PcBrainItems()
        {
            DropPcItems();
            if (!pcOffered) return;
            pcItems.Add(new ToolStripSeparator());
            if (pcName != null) pcItems.Add(new ToolStripMenuItem(pcName) { Enabled = false });
            for (int i = 0; i < PcBrainNames.Length; i++)
            {
                int mode = i;
                pcItems.Add(Choice(PcBrainNames[i], pcMode == i, delegate { capri.SetPcBrain(mode); }));
            }
            modelMenu.Items.AddRange(pcItems.ToArray());
        }

        internal void ShowCloud(Cloud remote, List<string> found)
        {
            if (noAi) return;
            if (remote != forgotten) forgotten = null;
            shownCloud = remote;
            shownServer = false;
            if (brainSheet != null && !brainSheet.IsDisposed) brainSheet.CloudConnected();
            brainName.Text = remote.Pass != null ? remote.Pass.PassName + " pass · " + remote.CodeModel : remote.Name + (remote.Model == null ? "" : " · " + remote.Model);
            brainNote.Text = remote == forgotten ? remote.Plan ? "Using your saved " + Plans.Plan(remote.Kind) + "." : "Back on your saved API key." : remote.Code ? remote.CodeNote : remote.Kind == "local" ? "Running on this PC · :" + remote.Port : remote.Kind == "nvidia" ? NvidiaNote
                : remote.Plan ? "Using your " + Plans.Plan(remote.Kind) + " · " + remote.Name + " on this PC" : "Using your " + remote.Company + " key";
            models.Text = remote.Code ? remote.CodeModel : remote.Plan ? Plans.Shown(remote.Kind, remote.Model, true) : remote.Model;
            models.Visible = remote.Model != null;
            hint.Visible = false;
            if (remote.Kind == "local") { LocalMenu(null, remote); Arrange(false); return; }
            DropPcItems();
            // OpenRouter lists hundreds of models and NVIDIA over a hundred, and adding them one at a time laid the whole menu out
            // again for each: about 20 s frozen on every OpenRouter pick (NoxEterna, 1 Nov), and seconds after a slow NVIDIA reply,
            // which shows this again (Mika). The same list only moves its tick, and a new one goes in all at once.
            string[] listed = (remote.Code ? new List<string> { Brain.Fastest } : found ?? (remote.Model == null ? new List<string>() : new List<string> { remote.Model })).ToArray();
            if (remote == menuRemote && menuModels != null && modelMenu.Items.Count == listed.Length && System.Linq.Enumerable.SequenceEqual(menuModels, listed))
            {
                foreach (ToolStripItem shown in modelMenu.Items)
                {
                    ToolStripMenuItem ticked = shown as ToolStripMenuItem;
                    if (ticked != null) ticked.Checked = (ticked.Tag as string) == remote.Model;
                }
            }
            else
            {
                ToolStripItem[] choices = new ToolStripItem[listed.Length];
                for (int i = 0; i < listed.Length; i++)
                {
                    string pick = listed[i];
                    ToolStripMenuItem choice = Choice(remote.Code ? remote.CodeModel : Brain.Shown(remote.Kind, pick), pick == remote.Model, delegate { capri.ChooseCloudModel(remote, pick); });
                    choice.Enabled = !remote.Code;
                    choice.Tag = pick;
                    choices[i] = choice;
                }
                modelMenu.SuspendLayout();
                modelMenu.Items.Clear();
                modelMenu.Items.AddRange(choices);
                modelMenu.ResumeLayout();
                menuRemote = remote;
                menuModels = listed;
            }
            PcBrainItems();
            Arrange(false);
        }

        private int KeyRow { get { return 0; } }

        internal void ShowTiers(int pick, string nvidiaTail, string paidTail, string mediumKind = null, string paidPlan = null)
        {
            tier = Math.Max(0, Math.Min(2, pick));
            shownPlan = paidPlan;
            if (tier == 0) shownCloud = null;
            else shownServer = false;
            SyncBrainBadge();
            Arrange(expanded);
        }

        internal void ShowNoAi(bool on)
        {
            bool was = noAi;
            noAi = on;
            if (!on) { if (was) Arrange(expanded); return; }
            brainName.Text = "No AI";
            brainNote.ForeColor = Faint;
            brainNote.Text = "No brain runs, and nothing is sent anywhere.";
            Arrange(false);
        }

        internal void ClickBrainRow(int row)
        {
            if (row < 0) capri.SetNoAi(true);
            else capri.ChooseTier(row);
        }

        internal bool NoAiShown { get { return noAi; } }

        internal bool TiersFit { get { return TiersProblem == null; } }
        internal bool ModelPickerShown { get { return models.Visible; } }

        internal bool HintShown { get { return hint.Visible; } }

        internal string TiersProblem
        {
            get
            {
                if (brainName.Bounds.IntersectsWith(brainKind.Bounds) || brainKind.Bounds.IntersectsWith(changeBrain.Bounds) || brainName.Bounds.IntersectsWith(changeBrain.Bounds))
                    return "Brain title, badge or Change overlap";
                if (changeBrain.Bottom > brainNote.Top || changeBrain.Right > Scaled(356))
                    return "Change overlaps the brain note or runs past " + Scaled(356);
                if (models.Visible && (models.Top < brainNote.Bottom || models.Right > refresh.Left || refresh.Right > Scaled(356)))
                    return "Brain model or Refresh overlaps";
                int end = models.Visible ? Math.Max(models.Bottom, refresh.Bottom) : brainNote.Bottom;
                if (setup.Visible)
                {
                    if (setup.Top < brainNote.Bottom || setup.Right > Scaled(356)) return "Setup overlaps the brain note or runs past " + Scaled(356);
                    end = hint.Visible ? Math.Max(setup.Bottom, hint.Bottom) : setup.Bottom;
                }
                if (end > voiceHead.Top) return "BRAIN (bottom " + end + ") runs into VOICE (top " + voiceHead.Top + ")";
                return null;
            }
        }

        internal string TextStatus { get { return "tier " + tier + " | " + brainName.Text + " | " + brainKind.Text + " | " + brainNote.Text; } }

        internal void OfferPaidText(string key)
        {
            string message = RemoteBrainKeys.PaidNote;
            ProviderProblem(message);
        }

        internal void ShowNoKey()
        {
            shownCloud = null;
            shownServer = false;
            brainName.Text = "No key yet";
            brainNote.Text = "Press Change to connect a provider, or pick Local.";
            models.Visible = false;
            hint.Visible = false;
            modelMenu.Items.Clear();
            menuRemote = null;
            menuModels = null;
            Arrange(false);
        }

        internal void ShowLocal(Pick pick)
        {
            shownCloud = null;
            shownServer = false;
            brainName.Text = "Built-in · " + pick.Name;
            brainNote.Text = capri.LiteOn ? LiteResting : "Running on this PC";
            models.Text = pick.Name;
            models.Visible = lastServers.Count > 0 || (lastInstalled != null && lastInstalled.Length > 0);
            LocalMenu(pick.Name, null);
            hint.Visible = false;
            Arrange(false);
        }

        internal void ShowSetup(Machine machine, Pick pick, bool viaOllama, string problem)
        {
            shownCloud = null;
            shownServer = false;
            brainName.Text = problem == null ? "No brain yet" : "Setup stopped";
            brainNote.Text = problem ?? "Best fit for this PC: " + pick.Name;
            models.Visible = false;
            Step(0, "✓", machine.Describe(), White);
            Step(1, "2", "Download " + pick.Name + " (" + pick.Download + ")" + (viaOllama ? " with Ollama" : ""), Faint);
            Step(2, "3", "Wake her up", Faint);
            filled = 0;
            setup.Text = problem == null ? "Set up her brain" : "Try again";
            setup.Enabled = true;
            hint.Visible = !viaOllama;
            Arrange(true);
        }

        internal void ShowProgress(int step, string text, long done, long total)
        {
            Step(1, step > 1 ? "✓" : "2", stepText[1], step == 1 ? Cyan : White);
            Step(2, "3", stepText[2], step == 2 ? Cyan : Faint);
            brainName.Text = step == 1 ? "Setting up her brain" : "Waking her up";
            brainNote.Text = total > 0 ? text + " · " + Engine.Amount(done) + " of " + Engine.Amount(total) : text;
            filled = total > 0 ? Math.Min(1f, done / (float)total) : step == 2 ? 1f : 0f;
            setup.Text = step == 1 ? "Cancel" : "Starting...";
            setup.Enabled = step == 1;
            hint.Visible = false;
            if (!expanded) Arrange(true);
            else Invalidate(new Rectangle(0, Scaled(204 - pageScroll), Width, Scaled(18)));
        }

        internal void ShowProblem(string problem)
        {
            brainNote.Text = problem;
            if (brainSheet != null && !brainSheet.IsDisposed) brainSheet.Say(problem);
        }

        internal void ShowInstall(string text, long done, long total)
        {
            bool opening = voiceFilled < 0;
            installNote.Text = total > 0 ? text + " · " + Engine.Amount(done) + " of " + Engine.Amount(total) : text + "...";
            voiceFilled = total > 0 ? Math.Min(1f, done / (float)total) : 0f;
            if (opening) Arrange(expanded);
            else Invalidate(new Rectangle(0, Scaled(InstallAt + 20 + (expanded ? SetupHeight : 0) + KeyRow - arrangedFold - hearingFold - pageScroll), Width, Scaled(14)));
        }

        internal void HideInstall()
        {
            if (voiceFilled < 0) return;
            voiceFilled = -1;
            installNote.Text = "";
            Arrange(expanded);
        }

        internal string InstallShown { get { return voiceFilled < 0 ? null : installNote.Text + " | " + (int)Math.Round(voiceFilled * 100) + "%"; } }

        internal int CapriRowTop { get { return showHide.Top; } }

        // OFF folds both rows under the VOICE rows away. PREBUILT LOCAL shows her voice picker and CUSTOM LOCAL their model, in the
        // second row. CLOUD VOICE shows its service in the first, with ElevenLabs' key box, then its Voice ID and model once a key is saved.
        private int Fold { get { return off ? 2 * KeyFold : voiceRow == 3 && cloudName == Eleven && keySaved ? 0 : KeyFold; } }

        private void VoiceTier()
        {
            off = capri.Silent;
            eleven = wantCloud == null && (keySaved ? capri.Speaking : wantEleven);
            bool served = !off && !eleven && capri.ServerPicked, inCloud = served && capri.ServerInCloud;
            if (eleven) cloudName = Eleven;
            else if (inCloud) cloudName = capri.ServerCloudName;
            else if (wantCloud != null) cloudName = wantCloud;
            else cloudName = capri.CloudChoice;
            voiceRow = off ? 0 : eleven || inCloud || wantCloud != null ? 3 : served ? 2 : 1;
            for (int i = 0; i < voiceRungs.Length; i++) voiceRungs[i].Checked = i == voiceRow;
            bool cloud = voiceRow == 3, elevenLabs = cloud && cloudName == Eleven;
            cloudPick.Visible = cloud;
            cloudPick.Text = cloudName;
            foreach (ToolStripMenuItem item in cloudMenu.Items) item.Checked = item.Text == cloudName;
            keyEntry.Visible = elevenLabs;
            connect.Visible = elevenLabs;
            cloudVoice.Visible = cloud && !elevenLabs;
            cloudVoice.Text = inCloud ? "Voice, key and model..." : "Set up " + cloudName + "...";
            voiceEntry.Visible = elevenLabs && keySaved;
            speechModels.Visible = elevenLabs && keySaved;
            freeVoices.Visible = voiceRow == 1;
            customVoice.Visible = voiceRow == 2;
            // A model file runs on her free voice's engine, and her free voice fills in for a server that's down.
            freeSetup.Visible = (voiceRow == 1 || voiceRow == 2) && !freeReady;
            customVoice.Width = Scaled(freeReady ? 328 : 196);
            cloudPick.Invalidate();
            cloudVoice.Invalidate();
            if (Fold != arrangedFold) Arrange(expanded);
            ShowEffects();
        }

        private void PickRow(int row)
        {
            if (row == 0) PickSilent();
            else if (row == 1) { wantEleven = false; wantCloud = null; capri.UsePrebuilt(); }
            else if (row == 2) PickModel(false, null);
            else PickCloud(cloudName);
        }

        // ElevenLabs keeps its key, Voice ID and model in the Mainframe; Fish Audio and OpenAI open the voice model panel.
        private void PickCloud(string name)
        {
            cloudName = name;
            if (name == Eleven) PickVoice(true);
            else PickModel(true, CloudApi(name));
        }

        // One they set up before comes back at once. Otherwise the voice model panel opens with this row's choices, and a cloud
        // service stays picked under CLOUD VOICE, so its menu can still switch to ElevenLabs if they close the panel.
        private void PickModel(bool cloud, string api)
        {
            if (capri.HasServer(cloud, api))
            {
                wantEleven = false;
                wantCloud = null;
                capri.UseSavedServer(cloud);
            }
            else
            {
                if (cloud) wantEleven = false;
                wantCloud = cloud ? cloudName : null;
                OpenServer(cloud, api);
                VoiceTier();
            }
        }

        private static string CloudApi(string name) { return name == Clouds[0] ? VoiceServer.Fish : name == Clouds[2] ? VoiceServer.OpenAi : null; }

        // ElevenLabs' setup guide, or the voice model panel, whose note says where Fish Audio's and OpenAI's keys come from.
        private void CloudGuide()
        {
            if (cloudName == Eleven) capri.OpenKeyPage();
            else OpenServer(true, CloudApi(cloudName));
        }

        // Her HD voice and their voice server keep their own robot and glitch, so those sliders show the ones for the voice she speaks with.
        private void ShowEffects()
        {
            bool was = syncing;
            syncing = true;
            robotSlider.Value = Nearest(capri.VoiceRobot);
            robotName.Text = AmountName(robotSlider.Value);
            glitchSlider.Value = Nearest(capri.VoiceGlitch);
            glitchName.Text = AmountName(glitchSlider.Value);
            syncing = was;
        }

        private static int Nearest(int amount)
        {
            int near = 0;
            for (int i = 0; i < Amounts.Length; i++) if (Math.Abs(Amounts[i] - amount) < Math.Abs(Amounts[near] - amount)) near = i;
            return near;
        }

        private string AmountName(int step) { return AmountNames[step] + (capri.SpeaksHd ? " · HD" : capri.SpeaksServer ? " · server" : ""); }

        internal void PickVoice(bool paid)
        {
            wantEleven = paid;
            wantCloud = null;
            capri.ChooseVoiceTier(paid);
            if (paid && !keySaved) keyEntry.Box.Focus();
        }

        internal void PickSilent()
        {
            wantCloud = null;
            capri.Silence();
        }

        private void UseVoiceId() { capri.ChooseVoice(voiceEntry.Box.Text); }

        internal void ShowVoice(string tail, string voiceId, string model, VoiceListing listing)
        {
            keySaved = tail != null;
            // Short, to fit beside CLOUD VOICE's menu, which already says ElevenLabs.
            keyEntry.Cue = keySaved ? "Saved, ends " + tail : "Paste API key";
            Relabel();
            VoiceTier();
            if (!voiceEntry.Box.Focused || voiceEntry.Box.Text.Trim().Length == 0) voiceEntry.Box.Text = voiceId;
            voiceMenu.Items.Clear();
            voiceEntry.Chevron = listing != null && listing.Voices.Count > 0;
            speechModelMenu.Items.Clear();
            speechModelMenu.Items.Add(Choice("Default model", string.IsNullOrEmpty(model), delegate { capri.ChooseVoiceModel(null); }));
            speechModels.Text = string.IsNullOrEmpty(model) ? "Default model" : model;
            if (listing != null)
            {
                foreach (VoiceEntry entry in listing.Voices)
                {
                    string id = entry.Id;
                    voiceMenu.Items.Add(Choice(entry.Name ?? id, id == voiceId, delegate { voiceEntry.Box.Text = id; capri.ChooseVoice(id); }));
                }
                foreach (VoiceModel option in listing.Models)
                {
                    string id = option.Id;
                    string name = option.Name ?? id;
                    if (id == model) speechModels.Text = name.StartsWith("Eleven ", StringComparison.OrdinalIgnoreCase) ? name.Substring(7) : name;
                    speechModelMenu.Items.Add(Choice(name, id == model, delegate { capri.ChooseVoiceModel(id); }));
                }
            }
            speechModels.Invalidate();
        }

        // `yours`: their clip is what her HD voice clones. `kept`: one is saved but she's on her own. `served`: the name of the voice
        // server she speaks through, like Fish Audio, when it's picked.
        internal void ShowFree(bool ready, string chosen, bool busy, Machine machine, bool yours, bool kept, string served = null)
        {
            bool hd = chosen == QwenVoice.Style;
            freeReady = ready;
            yoursShown = hd && yours;
            freeVoices.Text = "Free voice: " + (yoursShown ? "Your voice" : served ?? chosen);
            customVoice.Text = served != null ? "Voice model: " + served : "Pick a voice model...";
            freeSetup.Text = busy ? "Cancel" : "Get free voice";
            freeSetup.Visible = (voiceRow == 1 || voiceRow == 2) && !ready;
            freeVoices.Width = Scaled(ready && !yoursShown ? 328 : 196);
            customVoice.Width = Scaled(ready ? 328 : 196);
            freeMenu.Items.Clear();
            foreach (FreeStyle style in LocalVoice.Styles)
            {
                string name = style.Name;
                freeMenu.Items.Add(Choice(name, name == chosen, delegate { capri.ChooseVoiceStyle(name); }));
            }
            string tongue = Brain.LanguageCode(Brain.Language);
            if (tongue != "en" && VoiceLanguage.LatinScript(tongue) && !VoiceTongues.Knows(tongue))
            {
                freeMenu.Items.Add(Choice(WindowsTongueChoice, capri.WindowsTongue, delegate { capri.ToggleWindowsTongue(); }));
                freeMenu.Items.Add(Choice(TextOnlyChoice, capri.TextOnlyTongues, delegate { capri.ToggleTextOnlyTongues(); }));
            }
            if (VoiceTongues.Knows(tongue) && capri.NativeVoice(tongue) >= 0)
                freeMenu.Items.Add(Choice(AccentChoice, capri.OwnAccent, delegate { capri.ToggleOwnAccent(); }));
            // A voice for their language, fetched only when they ask for it. It runs on her free voice, so it waits for that.
            PiperVoice piper = PiperVoices.Offered(tongue);
            if (piper != null && ready && capri.GettingTongue == null)
            {
                if (PiperVoices.Ready(tongue)) freeMenu.Items.Add(Choice(PiperVoices.RemoveChoice(piper), false, delegate { capri.RemoveTongueVoice(tongue); }));
                else freeMenu.Items.Add(Choice(PiperVoices.GetChoice(piper), false, delegate { capri.GetTongueVoice(tongue); }));
            }
            freeMenu.Items.Add(new ToolStripSeparator());
            // Capri ships no voice clip, so HD copies only a clip they pick: before there is one, HD asks for it.
            if (!yours && !kept)
            {
                ToolStripMenuItem own = Choice(QwenVoice.Advice(machine), hd, delegate { PickYourVoice(); });
                freeMenu.Items.Add(own);
            }
            // Only her HD voice clones from a clip; her other styles are set voices.
            if (yours || kept)
            {
                ToolStripMenuItem theirs = Choice("Your voice (HD)", yoursShown, delegate { if (yours) capri.ChooseVoiceStyle(QwenVoice.Style); else capri.UseKeptVoice(); });
                freeMenu.Items.Add(theirs);
            }
            ToolStripMenuItem pick = Choice(yours || kept ? "Pick a new clip of you..." : "Your voice (HD) · pick a clip of you...", false, delegate { PickYourVoice(); });
            freeMenu.Items.Add(pick);
            freeMenu.Items.Add(Choice(QwenVoice.CpuChoice, capri.HdCpu, delegate { capri.ToggleHdCpu(); }));
            if (ready && !busy)
            {
                freeMenu.Items.Add(new ToolStripSeparator());
                freeMenu.Items.Add(Choice(RemoveFreeChoice, false, delegate { capri.RemoveFreeVoice(); }));
            }
            freeVoices.Invalidate();
            customVoice.Invalidate();
            freeSetup.Invalidate();
            ShowEffects();
        }

        // 5 to 30 seconds of them talking, as a WAV, MP3 or M4A.
        private void PickYourVoice()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Pick 5 to 30 seconds of you talking, or of a voice you have the rights and consent to use";
                dialog.Filter = "Voice clips (*.wav;*.mp3;*.m4a)|*.wav;*.mp3;*.m4a|All files (*.*)|*.*";
                if (dialog.ShowDialog(this) == DialogResult.OK) capri.UseYourVoice(dialog.FileName);
            }
        }

        internal string YourVoiceStatus
        {
            get
            {
                List<string> items = new List<string>();
                foreach (ToolStripItem item in freeMenu.Items)
                {
                    ToolStripMenuItem choice = item as ToolStripMenuItem;
                    if (choice != null && (choice.Text.StartsWith("HD ", StringComparison.Ordinal) || choice.Text.IndexOf("you", StringComparison.OrdinalIgnoreCase) >= 0)) items.Add(choice.Text + (choice.Checked ? " (picked)" : ""));
                }
                return freeVoices.Text + " | " + string.Join(", ", items.ToArray());
            }
        }

        internal bool HdChoicesEnabled
        {
            get
            {
                foreach (ToolStripItem item in freeMenu.Items) if (item is ToolStripMenuItem && !item.Enabled) return false;
                return true;
            }
        }


        // Clicks the free voice menu's item that starts with this text, as they would. False if it isn't there or can't be clicked.
        internal bool PickFree(string text)
        {
            foreach (ToolStripItem item in freeMenu.Items)
                if (item is ToolStripMenuItem && item.Enabled && item.Text.StartsWith(text, StringComparison.Ordinal)) { item.PerformClick(); return true; }
            return false;
        }

        internal static string WindowsTongueChoice { get { return "Windows voice for " + Brain.Language + " (robotic)"; } }

        internal static string TextOnlyChoice { get { return "Text only in " + Brain.Language; } }

        internal static string AccentChoice { get { return "Her English accent in " + Brain.Language; } }

        internal static string RemoveFreeChoice { get { return "Remove free voice \u00b7 frees about " + Engine.Amount(LocalVoice.PackSize); } }

        internal string FreeStatus { get { return (freeVoices.Visible ? freeVoices.Text : "-") + " | " + (freeSetup.Visible ? freeSetup.Text : "-"); } }

        internal string HdChoice
        {
            get
            {
                foreach (ToolStripItem item in freeMenu.Items)
                {
                    ToolStripMenuItem choice = item as ToolStripMenuItem;
                    if (choice != null && choice.Text.StartsWith(QwenVoice.Style + " ", StringComparison.Ordinal)) return choice.Text + (choice.Enabled ? "" : " (off)") + (choice.Checked ? " (picked)" : "");
                }
                return "-";
            }
        }

        // CUSTOM LOCAL's voice model, or CLOUD VOICE's Fish Audio or OpenAI: its address, model, voice and key, in a panel of its own
        // over the Mainframe with only that row's choices.
        private void OpenServer(bool cloud, string api)
        {
            if (sheet != null && !sheet.IsDisposed && !sheet.Visible && sheet.Zoom != zoom) sheet.Close();
            if (sheet == null || sheet.IsDisposed) sheet = new ServerSheet(this, zoom);
            sheet.Fill(cloud, api);
            Form owner = Visible ? (Form)this : MainframeGlass.VisibleWindow;
            if (!sheet.Visible)
            {
                if (!Visible)
                {
                    Rectangle area = owner != null ? Screen.FromControl(owner).WorkingArea : Screen.FromPoint(Cursor.Position).WorkingArea;
                    int x = owner != null ? owner.Left + (owner.Width - sheet.Width) / 2 : area.Left + (area.Width - sheet.Width) / 2;
                    int y = owner != null ? owner.Top + (owner.Height - sheet.Height) / 2 : area.Top + (area.Height - sheet.Height) / 2;
                    if (x + sheet.Width > area.Right) x = area.Right - sheet.Width;
                    if (y + sheet.Height > area.Bottom) y = area.Bottom - sheet.Height;
                    if (x < area.Left) x = area.Left;
                    if (y < area.Top) y = area.Top;
                    sheet.StartPosition = FormStartPosition.Manual;
                    sheet.Location = new Point(x, y);
                }
                sheet.Show(owner);
            }
            else if (owner != null && sheet.Owner != owner)
            {
                sheet.Owner = owner;
            }
            sheet.Activate();
        }

        // Her SECURITY window, over the Mainframe like their voice server's panel.
        private void OpenSecurity()
        {
            if (guard != null && !guard.IsDisposed && guard.Zoom != zoom) guard.Close();
            if (guard == null || guard.IsDisposed) guard = new SecuritySheet(this, zoom);
            guard.Sync();
            if (!guard.Visible) guard.Show(this);
            guard.Activate();
        }

        // Her EXTRAS window, over the Mainframe like SECURITY. Only a new install's first launch opens it.
        internal void ShowExtras()
        {
            if (extras != null && !extras.IsDisposed && extras.Zoom != zoom) extras.Close();
            if (extras == null || extras.IsDisposed) extras = new ExtrasSheet(this, zoom);
            extras.Sync();
            if (!extras.Visible) extras.Show(this);
            extras.Activate();
        }

        // Her VOICE LAYERS window, over the Mainframe like SECURITY.
        private void OpenLayers()
        {
            if (layered != null && !layered.IsDisposed && layered.Zoom != zoom) layered.Close();
            if (layered == null || layered.IsDisposed) layered = new LayersSheet(this, zoom);
            layered.Sync();
            if (!layered.Visible) layered.Show(this);
            layered.Activate();
        }

        private void ShowLayers()
        {
            bool on = capri.VoiceLayers.On;
            if (layersKey.Picked != on) layersKey.Pick(on);
            if (layered != null && !layered.IsDisposed) layered.Sync();
        }

        // Her VOICE LAYERS window as they'd use it, for the smoke test: opened from VOICE, the switch flipped, a slider dragged,
        // what it shows and how it fits at 100%, 150% and 200%.
        internal void ShowLayersWindow() { OpenLayers(); }

        internal string LayersShown { get { return layered == null || layered.IsDisposed || !layered.Visible ? null : layered.Showing; } }

        internal string LayersKeyShown { get { return layersKey.Text + (layersKey.Picked ? " (lit)" : ""); } }

        internal void FlipLayers() { layered.Flip(); }

        // Slider 0 is MAIN's pitch, 1 and 2 Layer 1's pitch and delay, 3 and 4 Layer 2's.
        internal void SlideLayers(int slider, int index) { layered.Slide(slider, index); }

        internal void LayersDefaults() { layered.Defaults(); }

        internal void CloseLayers() { if (layered != null && !layered.IsDisposed) layered.Close(); }

        internal string LayersCrowded { get { return layered == null || layered.IsDisposed ? "not open" : layered.Crowded(); } }

        // VOICE's heading from 100% to 200%: "Applies to every voice" and the Layers button each fit their own text, and
        // they don't meet. Null when they do.
        internal string VoiceHeadingFits()
        {
            if (styleNote.Bounds.IntersectsWith(layersKey.Bounds) || styleNote.Right > layersKey.Left) return "the note runs into the Layers button";
            // Text is measured at this screen's own scale, so each font is sized for the scale being checked.
            float here = Unit();
            foreach (float zoom in new[] { 1f, 1.25f, 1.5f, 1.75f, 2f })
                using (Font note = new Font(styleNote.Font.FontFamily, styleNote.Font.SizeInPoints * zoom / here, styleNote.Font.Style, GraphicsUnit.Point))
                using (Font key = new Font(layersKey.Font.FontFamily, layersKey.Font.SizeInPoints * zoom / here, layersKey.Font.Style, GraphicsUnit.Point))
                {
                    int wide = TextRenderer.MeasureText(styleNote.Text, note).Width, room = (int)(styleNote.Width / here * zoom);
                    if (wide > room) return "\"" + styleNote.Text + "\" is " + wide + " px in " + room + " at " + zoom;
                    foreach (string text in new[] { layersKey.Text })
                    {
                        int size = TextRenderer.MeasureText(text, key).Width + (int)Math.Ceiling(12 * zoom), keyRoom = (int)(layersKey.Width / here * zoom);
                        if (size > keyRoom) return "\"" + text + "\" is " + size + " px in " + keyRoom + " at " + zoom;
                    }
                }
            return null;
        }

        internal string LayersAt(float zoom, string picture)
        {
            using (LayersSheet drawn = new LayersSheet(this, zoom))
            {
                drawn.Show(this);
                string crowded = drawn.Crowded(), size = " (" + drawn.ClientSize.Width + " x " + drawn.ClientSize.Height + " at " + zoom + ")";
                if (picture != null) drawn.Picture(picture);
                drawn.Close();
                return crowded == null ? null : crowded + size;
            }
        }

        // Her SECURITY window as they'd use it, for the smoke test: opened from HABITS, a toggle clicked, the slider dragged
        // or clicked, and what it shows.
        internal void ShowSecurity() { OpenSecurity(); }

        internal string SecurityShown { get { return guard == null || guard.IsDisposed || !guard.Visible ? null : guard.Showing; } }

        internal void FlipSecurity(int toggle) { guard.Flip(toggle); }

        internal void SlideSecurity(int preset) { guard.Slide(preset); }

        internal void TapSecurity(int preset) { guard.Tap(preset); }

        internal void CloseSecurity() { if (guard != null && !guard.IsDisposed) guard.Close(); }

        internal string ExtrasShown { get { return extras == null || extras.IsDisposed || !extras.Visible ? null : extras.Showing; } }

        internal void FlipExtra(int row) { extras.Flip(row); }

        internal void CloseExtras() { if (extras != null && !extras.IsDisposed) extras.Close(); }

        internal string ExtrasCrowded { get { return extras == null || extras.IsDisposed ? "not open" : extras.Crowded(); } }

        internal string SecurityCrowded { get { return guard == null || guard.IsDisposed ? "not open" : guard.Crowded(); } }

        // Her SECURITY window drawn at a scale of the screen's own (1.5 for 150% on a 100% screen), checked for overlaps and
        // text that doesn't fit, with its picture saved. Null when it all fits.
        internal string SecurityAt(float zoom, string picture)
        {
            using (SecuritySheet drawn = new SecuritySheet(this, zoom))
            {
                drawn.Show(this);
                string crowded = drawn.Crowded(), size = " (" + drawn.ClientSize.Width + " x " + drawn.ClientSize.Height + " at " + zoom + ")";
                if (picture != null) drawn.Picture(picture);
                drawn.Close();
                return crowded == null ? null : crowded + size;
            }
        }

        // The VOICE rows and CLOUD VOICE's service menu as they'd click them, and CUSTOM LOCAL's Set up, for the smoke test.
        internal void PickVoiceRow(int row) { PickRow(row); }

        internal void PickCloudVoice(string name) { PickCloud(name); }

        internal void SetUpCustom() { OpenServer(false, null); }

        internal void SetUpCloud() { OpenServer(true, CloudApi(cloudName)); }

        internal string ServerChoices { get { return sheet.Choices; } }

        internal string CloudPicked { get { return cloudName; } }

        internal string ModelChoices
        {
            get
            {
                List<string> names = new List<string>();
                foreach (ToolStripMenuItem item in modelMenu.Items) names.Add(item.Text + (item.Checked ? " (picked)" : ""));
                return string.Join(", ", names);
            }
        }

        internal string CloudMenu
        {
            get
            {
                List<string> names = new List<string>();
                foreach (ToolStripItem item in cloudMenu.Items) names.Add(item.Text);
                return string.Join(", ", names);
            }
        }

        internal string CloudShown { get { return (cloudPick.Visible ? cloudPick.Text : "-") + " | " + (cloudVoice.Visible ? cloudVoice.Text : "-") + " | " + (customVoice.Visible ? customVoice.Text : "-"); } }

        // Their voice server's panel for the smoke test: what it shows, typing into it, its choices and buttons, and a picture of it.
        internal string ServerShown { get { return sheet == null || sheet.IsDisposed || !sheet.Visible ? "-" : sheet.Showing; } }

        internal void TypeServer(string address, string name, string voice, string secret) { sheet.Type(address, name, voice, secret); }

        internal void PickService(string name) { sheet.Choose(name); }

        internal void TakeModel(string path) { sheet.Take(path); }

        internal string ServerFields { get { return sheet.Fields; } }

        internal string ServerHintPlace { get { return sheet.HintPlace; } }

        internal bool ServerScaledToScreen { get { return sheet.ScaledToScreen; } }

        internal void DropFishVoices() { sheet.DropVoices(); }

        internal string FishVoicesShown { get { return sheet.Voices; } }

        internal void PickFishVoice(string name) { sheet.PickVoice(name); }

        internal void MakeFishVoice(string clip) { sheet.MakeVoice(clip); }

        internal void TakeVoiceClip(string clip) { sheet.TakeClip(clip); }

        internal void PressServer(string button) { sheet.Press(button); }

        internal Form ServerPanel { get { return sheet; } }

        // The free voice menu as it drops down under its button, and where, for the smoke test's picture of it.
        internal Bitmap FreeMenuPicture()
        {
            freeMenu.Show(freeVoices, new Point(0, freeVoices.Height));
            try
            {
                Bitmap picture = new Bitmap(freeMenu.Width, freeMenu.Height);
                freeMenu.DrawToBitmap(picture, new Rectangle(Point.Empty, freeMenu.Size));
                return picture;
            }
            finally { freeMenu.Close(); }
        }

        internal Point FreeMenuAt { get { return new Point(freeVoices.Left, freeVoices.Bottom); } }

        internal string FreeMenuShown
        {
            get
            {
                List<string> items = new List<string>();
                foreach (ToolStripItem item in freeMenu.Items)
                {
                    ToolStripMenuItem choice = item as ToolStripMenuItem;
                    items.Add(choice == null ? "-" : choice.Text + (choice.Enabled ? "" : " (off)") + (choice.Checked ? " (picked)" : ""));
                }
                return string.Join(", ", items.ToArray());
            }
        }

        internal void ShowShortcut(bool talk, bool mute)
        {
            shortcutReady = talk;
            muteReady = mute;
            KeyLabels();
        }

        internal void ShowKeys(bool type, bool hide, bool quiet, bool game = true)
        {
            typeReady = type;
            hideReady = hide;
            quietReady = quiet;
            gameReady = game;
            KeyLabels();
        }

        internal void Hotkeys(string talk, string mute, string type, string hide, string quiet, string game)
        {
            gameName = game;
            talkName = talk;
            muteName = mute;
            typeName = type;
            hideName = hide;
            quietName = quiet;
            KeyLabels();
        }

        internal void FrameKey(string name, bool ready)
        {
            frameName = name;
            frameReady = ready;
            KeyLabels();
        }

        internal void PushKey(string name)
        {
            pushName = name;
            KeyLabels();
        }

        // Which of her keys to change: 0 talk, 1 mute mic, 2 type to her, 3 hide or show her, 4 quiet, 5 Gaming Mode, 6 push to talk,
        // 7 the Mainframe, 8 the Scanner.
        // Opening another key while one is being picked drops what was pressed, so the old key stays.
        internal void PickKeys(int slot)
        {
            capturing = slot + 1;
            glassPicking = glassPressed == PickedKey;
            pendingMods = -1;
            heldMods = 0;
            if (keysNote != null) keysNote.Text = "";
            KeyLabels();
        }

        internal void TakeKeys(Keys keys) { TakeKeys(keys, false); }

        // Every press shows in her key's button until Confirm or Cancel is clicked. The latest key with what was held wins.
        internal void TakeKeys(Keys keys, bool win)
        {
            if (capturing == 0) return;
            Keys key = keys & Keys.KeyCode;
            int mods = Companion.HotMods(keys, win || key == Keys.LWin || key == Keys.RWin);
            if (key == Keys.ControlKey || key == Keys.LControlKey || key == Keys.RControlKey || key == Keys.Menu || key == Keys.LMenu || key == Keys.RMenu || key == Keys.ShiftKey || key == Keys.LShiftKey || key == Keys.RShiftKey || key == Keys.LWin || key == Keys.RWin)
            {
                // Push to talk can be Ctrl, Alt or Shift alone, like a game's own push to talk. Any other key can join it.
                if (capturing == Companion.PushSlot + 1 && key != Keys.LWin && key != Keys.RWin)
                {
                    pendingMods = 0;
                    pendingVk = key == Keys.ControlKey || key == Keys.LControlKey || key == Keys.RControlKey ? 0x11 : key == Keys.Menu || key == Keys.LMenu || key == Keys.RMenu ? 0x12 : 0x10;
                    KeyLabels();
                    KeysNote("Confirm to keep " + Companion.KeyName(pendingMods, pendingVk) + ". It still does its own job in games and apps.", false);
                    return;
                }
                // A modifier on its own only shows until a key joins it, and never counts as her key.
                if (pendingMods < 0) { heldMods = mods; KeyLabels(); }
                return;
            }
            if (!Companion.Bindable(mods, (int)key)) return;
            pendingMods = mods;
            pendingVk = (int)key;
            KeyLabels();
            string name = Companion.KeyName(pendingMods, pendingVk);
            if (capturing == Companion.PushSlot + 1) { KeysNote("Confirm to keep " + name + ". It still does its own job in games and apps.", false); return; }
            KeysNote(Companion.Swallows(pendingMods, pendingVk) ? name + " won't type in other apps while she runs. Confirm to keep it."
                : Companion.ByMouse(pendingVk) ? name + " still does its own job in other apps too. Confirm to keep it." : "Confirm to keep " + name + ", or Cancel.", false);
        }

        internal void ConfirmKeys()
        {
            if (capturing == 0 || pendingMods < 0) return;
            int slot = capturing - 1, mods = pendingMods, vk = pendingVk;
            string problem = capri.SetHotkey(slot, mods, vk);
            // A key that's taken or already hers keeps the picking open, so another can be pressed straight away.
            if (problem != null) { KeysNote(problem, true); return; }
            capturing = 0;
            pendingMods = -1;
            KeyLabels();
            if (slot == Companion.PushSlot) { KeysNote("Saved. Hold " + pushName + " to talk to her, with a game in front too.", false); return; }
            if (slot == Companion.ScanSlot)
            {
                string typed = capri.ScanLayoutWarning;
                KeysNote(typed ?? "Saved. Hold " + scanName + " to tag the window in front while the Scanner is on." + (Companion.Swallows(mods, vk) ? " It won't type in other apps while she runs." : ""), typed != null);
                return;
            }
            if (slot == Companion.FrameSlot) { KeysNote("Saved. " + frameName + " opens her Mainframe." + (Companion.Swallows(mods, vk) ? " It won't type in other apps while she runs." : Companion.ByMouse(vk) ? " It still does its own job in other apps too." : ""), false); return; }
            KeysNote("Saved. " + (slot == 0 ? talkName + " starts voice chat." : slot == 1 ? muteName + " mutes your mic." : slot == 2 ? typeName + " opens her typing box." : slot == 3 ? hideName + " hides or shows her." : slot == 5 ? gameName + " turns Gaming Mode on and off." : quietName + " keeps her quiet, and lets her talk again.") + (Companion.Swallows(mods, vk) ? " It won't type in other apps while she runs." : Companion.ByMouse(vk) ? " It still does its own job in other apps too." : ""), false);
        }

        // Push to talk is the one key she can do without.
        internal void ClearPush()
        {
            if (capturing != Companion.PushSlot + 1) return;
            capri.SetHotkey(Companion.PushSlot, 0, 0);
            capturing = 0;
            pendingMods = -1;
            KeyLabels();
            KeysNote("Push to talk is off.", false);
        }

        internal void CancelKeys()
        {
            if (capturing == 0) return;
            capturing = 0;
            pendingMods = -1;
            if (keysNote != null) keysNote.Text = "";
            KeyLabels();
        }

        internal bool ConfirmReady { get { return confirmKeys.Visible && confirmKeys.Enabled; } }

        // Off shows only while the push-to-talk key is being picked.
        internal bool OffShown { get { return capturing == Companion.PushSlot + 1; } }

        private Control PickedKey { get { return capturing == 1 ? talkKeys : capturing == 2 ? muteKeys : capturing == 3 ? typeKeys : capturing == 4 ? hideKeys : capturing == 5 ? quietKeys : capturing == 6 ? gameKeys : capturing == 7 ? pushKeys : capturing == 8 ? frameKeys : capturing == 9 ? scanKeys : null; } }

        private static bool WinHeld() { return (Native.GetKeyState(0x5B) & 0x8000) != 0 || (Native.GetKeyState(0x5C) & 0x8000) != 0; }

        // A key change answers where it was made: under the KEYS row in Settings, or under VOICE on the main page.
        private void KeysNote(string text, bool problem)
        {
            if (!paged && !glassPicking) { VoiceNote(text, problem); return; }
            keysNote.Text = text;
            keysNote.ForeColor = problem ? Hot : Faint;
        }

        internal string KeysNoteText { get { return keysNote.Text; } }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            bool repeated = (msg.LParam.ToInt64() & 0x40000000) != 0, hinted = HintUp;
            if ((keyData & Keys.KeyCode) == Keys.Escape) DismissHint();
            if (capturing == 0 && keyData == (Keys.Control | Keys.Shift | Keys.G)) { MainframeGlass.Flip(this); return true; }
            if (capturing == 0) return (hinted && keyData == Keys.Escape) || SearchKeys(keyData) || Steer(keyData, repeated) || base.ProcessCmdKey(ref msg, keyData);
            TakeKeyPress(keyData, repeated);
            return true;
        }

        internal bool Picking { get { return capturing != 0; } }

        // While a key is being picked, middle click or a side mouse button anywhere on the Mainframe is picked like a key press.
        public bool PreFilterMessage(ref Message m)
        {
            FilterHints(ref m);
            if (HeldEnter(m)) return true;
            // An open menu takes the wheel before the page does (Ashy, 6 Nov).
            if (MenuLook.Wheel(m)) return true;
            // A wheel turn over Mainframe belongs to it, including at either end of the page (Lachy, 2 Nov).
            if (m.Msg == 0x020A)
            {
                Control wheelOver = Control.FromChildHandle(m.HWnd);
                if (wheelOver != null && wheelOver.FindForm() == this)
                {
                    ComboBox choice = wheelOver as ComboBox;
                    if (choice != null && choice.DroppedDown) return false;
                    ScrollWheel(unchecked((short)((m.WParam.ToInt64() >> 16) & 0xFFFF)));
                    return true;
                }
            }
            if (capturing == 0 || (m.Msg != 0x0207 && m.Msg != 0x0209 && m.Msg != 0x020B && m.Msg != 0x020D)) return false;
            Control over = Control.FromChildHandle(m.HWnd);
            if (over == null || over.FindForm() != this) return false;
            Keys button = m.Msg == 0x0207 || m.Msg == 0x0209 ? Keys.MButton : ((m.WParam.ToInt64() >> 16) & 0xFFFF) == 2 ? Keys.XButton2 : Keys.XButton1;
            TakeKeys(button | ModifierKeys, WinHeld());
            return true;
        }

        private const string Waiting = "Press new keys, then Confirm";

        private void KeyLabels()
        {
            shortcut.Text = capturing == 1 ? Waiting : talkName + (shortcutReady ? " to talk" : " is taken");
            muteShortcut.Text = capturing == 2 ? Waiting : muteName + (muteReady ? " mutes mic" : " is taken");
            if (cancelKeys == null) return;
            talkKeys.Text = capturing == 1 ? PickingText("Talk: ") : "Talk: " + talkName + (shortcutReady ? "" : " (taken)");
            muteKeys.Text = capturing == 2 ? PickingText("Mute mic: ") : "Mute mic: " + muteName + (muteReady ? "" : " (taken)");
            typeKeys.Text = capturing == 3 ? PickingText("Type: ") : "Type: " + typeName + (typeReady ? "" : " (taken)");
            hideKeys.Text = capturing == 4 ? PickingText("Hide/show: ") : "Hide/show: " + hideName + (hideReady ? "" : " (taken)");
            quietKeys.Text = capturing == 5 ? PickingText("Quiet: ") : "Quiet: " + quietName + (quietReady ? "" : " (taken)");
            gameKeys.Text = capturing == 6 ? PickingText("Gaming Mode: ") : "Gaming Mode: " + gameName + (gameReady ? "" : " (taken)");
            pushKeys.Text = capturing == 7 ? PickingText("Push to talk: ") : "Push to talk: " + pushName;
            frameKeys.Text = capturing == 8 ? PickingText("Mainframe: ") : "Mainframe: " + frameName + (frameReady ? "" : " (taken)");
            scanKeys.Text = capturing == 9 ? PickingText("Scanner: ") : "Scanner: " + scanName + (scanReady ? "" : " (taken)");
            confirmKeys.Visible = cancelKeys.Visible = capturing != 0;
            clearKeys.Visible = OffShown;
            confirmKeys.Enabled = pendingMods >= 0;
            confirmKeys.Invalidate();
        }

        // What the key being picked shows: the keys pressed so far, the modifiers held so far, or what to do.
        private string PickingText(string job)
        {
            if (pendingMods >= 0) return job + Companion.KeyName(pendingMods, pendingVk);
            if (heldMods != 0) return job + Companion.ModNames(heldMods) + "...";
            return Waiting;
        }

        internal string TierNote { get { return brainKind.Text; } }
        internal string KeyStatus { get { return shortcut.Text + " | " + muteShortcut.Text; } }
        internal string KeysShown { get { return talkKeys.Text + " | " + muteKeys.Text + " | " + typeKeys.Text + " | " + hideKeys.Text; } }
        internal string QuietKeyShown { get { return quietKeys.Text; } }
        internal string PushKeyShown { get { return pushKeys.Text; } }
        internal string CommentsShown { get { return commentsName.Text; } }
        internal string GameKeyShown { get { return gameKeys.Text; } }
        internal string FrameKeyShown { get { return frameKeys.Text; } }
        internal bool GamingShown { get { return comments.Value != Commentary.Off; } }

        internal void ShowMic(string name)
        {
            mics.Text = "Mic: " + (name ?? "default");
            mics.Invalidate();
            // Her look at your mics is back, so a menu that's still checking fills in.
            if (micsWaiting || mixInputsWaiting || glassSections != null)
            {
                List<Mic> devices = capri.HearingMics;
                if (micsWaiting || glassSections != null) MicChoices(devices);
                if (mixInputsWaiting || glassSections != null) MixInputChoices(devices);
            }
        }

        internal void ShowSpeaker(string name)
        {
            speakers.Text = "Her speaker: " + (name ?? "Default");
            speakers.AccessibleName = "Her speaker: " + (name ?? "Default (follows Windows)");
            speakers.Invalidate();
            if (speakersWaiting || glassSections != null) SpeakerChoices(capri.SpeakerDevices);
        }

        // VOICE's Mic and Her speaker menus open at once and look up your devices in the background (#100). Until that look is
        // back, a menu says she's still checking, and picking from it or closing it stops the wait.
        private bool micsWaiting, speakersWaiting;
        internal const string CheckingSpeakers = "Still checking your speakers...", CheckingMics = "Still checking your mics...";

        private static ToolStripMenuItem Checking(string text) { return new ToolStripMenuItem(text) { Enabled = false }; }

        // Default, then the speakers her last look found, or while she's still looking, a line that says so.
        private void SpeakerChoices(List<Speaker.Output> found)
        {
            speakersWaiting = found == null;
            speakerMenu.Items.Clear();
            speakerMenu.Items.Add(Choice("Default (follows Windows)", string.IsNullOrEmpty(capri.SpeakerId), delegate { speakersWaiting = false; capri.ChooseSpeaker(null); }));
            if (found == null) { speakerMenu.Items.Add(new ToolStripSeparator()); speakerMenu.Items.Add(Checking(CheckingSpeakers)); return; }
            bool missing = !string.IsNullOrEmpty(capri.SpeakerId) && Speaker.Find(capri.SpeakerId, found) == null;
            if (found.Count > 0 || missing) speakerMenu.Items.Add(new ToolStripSeparator());
            foreach (Speaker.Output output in found)
            {
                string id = output.Id;
                speakerMenu.Items.Add(Choice(output.Name, string.Equals(id, capri.SpeakerId, StringComparison.OrdinalIgnoreCase), delegate { speakersWaiting = false; capri.ChooseSpeaker(id); }));
            }
            if (missing) speakerMenu.Items.Add(new ToolStripMenuItem(capri.SpeakerName) { Checked = true, Enabled = false });
        }

        private void ShowSpeakers()
        {
            SpeakerChoices(null);
            GlassShowMenu(speakerMenu, speakers);
            capri.LookSpeakers();
        }

        internal void ShowWatchScreen(string name)
        {
            screens.Text = name ?? "All screens";
            screens.AccessibleName = "Screens to watch: " + screens.Text;
            screens.Invalidate();
            if (glassSections != null) FillScreenChoices();
        }

        private void ScreenChoices()
        {
            capri.RefreshWatchScreens();
            if (glassSections == null) FillScreenChoices();
        }

        private void FillScreenChoices()
        {
            screenMenu.Items.Clear();
            screenMenu.Items.Add(Choice("All screens", string.IsNullOrEmpty(capri.WatchScreenId), delegate { capri.ChooseWatchScreen(null); }));
            List<Companion.WatchScreen> found = capri.WatchScreens;
            bool missing = !string.IsNullOrEmpty(capri.WatchScreenId) && !found.Exists(delegate(Companion.WatchScreen screen) { return string.Equals(screen.Id, capri.WatchScreenId, StringComparison.OrdinalIgnoreCase); });
            if (found.Count > 0 || missing) screenMenu.Items.Add(new ToolStripSeparator());
            foreach (Companion.WatchScreen screen in found)
            {
                string id = screen.Id;
                screenMenu.Items.Add(Choice(screen.Name, string.Equals(id, capri.WatchScreenId, StringComparison.OrdinalIgnoreCase), delegate { capri.ChooseWatchScreen(id); }));
            }
            if (missing) screenMenu.Items.Add(new ToolStripMenuItem(capri.WatchScreenName) { Checked = true, Enabled = false });
        }

        private void ShowScreens() { ScreenChoices(); GlassShowMenu(screenMenu, screens); }

        internal string SpeakerShown { get { return speakers.Text; } }
        internal string WatchScreenShown { get { return screens.Text; } }

        // Her speaker's choices as a fresh look finds them, for the smoke test.
        internal string SpeakerChoicesShown { get { capri.RefreshSpeakers(); SpeakerChoices(capri.SpeakerDevices); return PickChoices(speakerMenu); } }
        internal string ScreenChoicesShown { get { ScreenChoices(); return PickChoices(screenMenu); } }

        private static string PickChoices(ContextMenuStrip menu)
        {
            List<string> choices = new List<string>();
            foreach (ToolStripItem item in menu.Items)
            {
                ToolStripMenuItem choice = item as ToolStripMenuItem;
                if (choice != null) choices.Add(choice.Text + (choice.Checked ? " (picked)" : ""));
            }
            return string.Join(" | ", choices.ToArray());
        }

        internal void PickSpeakerChoice(int at) { capri.RefreshSpeakers(); SpeakerChoices(capri.SpeakerDevices); speakerMenu.Items[at == 0 ? 0 : at + 1].PerformClick(); }

        // The sound page's device menus opened as a click opens them and read as they show now, for the smoke test's slow
        // devices (#100). DeviceMenuOpen goes by number: Her speaker, Mic, her mix's Input, then its Output.
        internal void OpenSpeakerMenu() { ShowSpeakers(); }
        internal void OpenMixInputs() { ShowMixInputs(mixInput); }
        internal void OpenMixOutputs() { ShowMixOutputs(mixOutput); }
        internal string SpeakerMenuShown { get { return PickChoices(speakerMenu); } }
        internal string MicMenuShown { get { return PickChoices(micMenu); } }
        internal string MixInputMenuShown { get { return PickChoices(mixInputMenu); } }
        internal string MixOutputMenuShown { get { return PickChoices(mixOutputMenu); } }
        internal string MicShown { get { return mics.Text; } }
        internal bool DeviceMenuOpen(int which) { return new[] { speakerMenu, micMenu, mixInputMenu, mixOutputMenu }[which].Visible; }
        internal void CloseDeviceMenus() { foreach (ContextMenuStrip menu in new[] { speakerMenu, micMenu, mixInputMenu, mixOutputMenu }) menu.Close(); }
        internal void PickScreenChoice(int at) { ScreenChoices(); screenMenu.Items[at == 0 ? 0 : at + 1].PerformClick(); }

        // On a small desktop Windows clamps the window narrower than its page, so a clamped window skips the inside-the-window checks, like Outside's callers.
        internal string DeviceRowsFit()
        {
            if (!paged)
            {
                if (Hidden(speakers) || !speakers.Visible || !PageClamped && !ClientRectangle.Contains(speakers.Bounds)) return "Her speaker is hidden or outside VOICE";
                if (speakers.Top < Math.Max(mics.Bottom, micTest.Bottom) || hearingNote.Top < speakers.Bottom) return "Her speaker overlaps the mic or hearing row";
                foreach (Control control in Controls)
                    if (control != speakers && control.Visible && !Hidden(control) && control.Bounds.IntersectsWith(speakers.Bounds)) return "Her speaker overlaps " + control.Text;
            }
            else
            {
                if (Hidden(screens) || !screens.Visible || !PageClamped && !PageArea.Contains(screens.Bounds)) return "Screens is hidden or outside WATCH";
                if (caughtUp.Top < screens.Bottom || gap.Top < caughtUp.Bottom) return "Screens overlaps a WATCH row";
            }
            return TextFits() ?? Overlap() ?? (paged && !PageClamped ? Outside() : null);
        }

        internal void ShowMicTest(bool listening, double level, bool muted)
        {
            micTest.Text = listening ? "Stop" : "Test";
            double db = level <= 0 ? -96 : Math.Max(-96, 20 * Math.Log10(level));
            micTest.Meter = listening ? (db + 96) / 96 : -1;
            micTest.AccessibleName = listening ? "Stop microphone test. " + (muted ? "Mic muted" : "Input level " + db.ToString("0") + " dB") : "Test microphone input";
            micTest.Invalidate();
            if (listening) VoiceNote(muted ? "Your mic is muted. Unmute it to test." : "Mic level: " + (level <= 0 ? "silence" : db.ToString("0") + " dB") + ". Speak now; click Stop when done.", false);
        }

        internal bool MicTesting { get { return micTest.Text == "Stop" && micTest.Meter >= 0; } }

        internal void PickHearingMic() { ShowMics(); }
        internal void PickHearingChoice(int choice) { hearingMenu.Items[choice].PerformClick(); }
        internal bool HearingMicMenuShown { get { return micMenu.Visible; } }
        internal void CloseHearingMicMenu() { micMenu.Close(); }

        private void ShowMics()
        {
            MicChoices(null);
            GlassShowMenu(micMenu, mics);
            capri.LookMics();
        }

        // Windows default, then the mics her last look found, or while she's still looking, a line that says so.
        private void MicChoices(List<Mic> found)
        {
            string chosen = capri.MicId;
            micsWaiting = found == null;
            micMenu.Items.Clear();
            micMenu.Items.Add(Choice("Windows default", found == null ? string.IsNullOrEmpty(chosen) : Ears.Find(chosen, found) == null, delegate { micsWaiting = false; capri.ChooseMic(null); }));
            if (found == null) { micMenu.Items.Add(new ToolStripSeparator()); micMenu.Items.Add(Checking(CheckingMics)); return; }
            if (found.Count > 0) micMenu.Items.Add(new ToolStripSeparator());
            foreach (Mic mic in found)
            {
                string id = mic.Id;
                micMenu.Items.Add(Choice(mic.Name, id == chosen, delegate { micsWaiting = false; capri.ChooseMic(id); }));
            }
        }

        internal void ShowHearing(HearingStatus status)
        {
            bool same = hearingNote.Text == status.Text && hearingNote.ForeColor == (status.Problem ? Hot : Faint) && hearingActions.Length == status.Actions.Length;
            if (same) for (int i = 0; i < hearingActions.Length; i++) if (hearingActions[i] != status.Actions[i]) { same = false; break; }
            if (same) return;
            hearingNote.Text = status.Text;
            hearingNote.AccessibleName = status.Text;
            hearingNote.ForeColor = status.Problem ? Hot : Faint;
            bool wasFolded = hearingActions.Length == 0;
            hearingActions = status.Actions;
            for (int i = 0; i < hearingFixes.Length; i++)
            {
                bool shown = i < status.Actions.Length;
                hearingFixes[i].Visible = shown;
                if (shown) hearingFixes[i].AccessibleName = hearingFixes[i].Text = HearingStatus.Name(status.Actions[i]);
            }
            if (loaded && wasFolded != (hearingActions.Length == 0)) Arrange(expanded);
        }

        internal string HearingText { get { return hearingNote.Text; } }
        internal bool HearingTextFits { get { return TextRenderer.MeasureText(hearingNote.Text, hearingNote.Font).Width <= hearingNote.ClientSize.Width; } }
        internal bool HearingWarning { get { return hearingNote.ForeColor == Hot; } }
        internal string HearingButtons { get { return string.Join(" | ", Array.ConvertAll(hearingActions, HearingStatus.Name)); } }
        internal string HearingShown { get { return hearingChoice.Text; } }

        internal void PressHearing(int button) { hearingFixes[button].PerformClick(); }

        internal bool HearingActionsFit
        {
            get
            {
                if (string.IsNullOrEmpty(hearingNote.AccessibleName) || hearingNote.Bottom > muteShortcut.Top) return false;
                if (hearingActions.Length > 0 && (hearingNote.Bottom > hearingFixes[0].Top || hearingFixes[0].Bottom > muteShortcut.Top)) return false;
                for (int i = 0; i < hearingFixes.Length; i++)
                    if (hearingFixes[i].Visible != (i < hearingActions.Length) || i < hearingActions.Length && (string.IsNullOrEmpty(hearingFixes[i].AccessibleName) || hearingFixes[i].Text != HearingStatus.Name(hearingActions[i]))) return false;
                return !hearingFixes[0].Bounds.IntersectsWith(hearingFixes[1].Bounds);
            }
        }

        internal bool HearingChoiceFits { get { return !Folded(hearingChoice) && !Hidden(hearingChoice) && !string.IsNullOrEmpty(hearingChoice.AccessibleName); } }

        internal string MicStatus { get { return "mic | " + mics.Text + " | " + (keyHelp.Visible ? "help" : "-") + " | " + (shortcut.Visible ? (shortcutReady ? "keys" : "taken") : "-") + " | " + (muteShortcut.Visible ? (muteReady ? "mute" : "taken") : "-"); } }

        // Windows' Online speech recognition switch is hard to find (Baguettboy couldn't), so a note that asks for it opens its page.
        internal void VoiceNote(string text, bool problem)
        {
            MainframeGlass.Poke(this);
            speechFix = text != null && text != hearingNote.Text && text.IndexOf("Online speech recognition", StringComparison.Ordinal) >= 0;
            voiceNote.Text = speechFix ? text + OpenSpeech : text;
            voiceNote.ForeColor = problem ? Hot : Faint;
            voiceNote.Cursor = speechFix ? Look.Hand : Cursors.Default;
            voiceOffer = null;
        }

        // A note that offers a voice for a language her free voice can't speak; clicking it starts the download.
        internal void VoiceOffer(string text, string code)
        {
            VoiceNote(text, false);
            voiceOffer = code;
            voiceNote.Cursor = Look.Hand;
        }

        internal string VoiceOffered { get { return voiceOffer; } }

        internal void VoiceNoteClicked()
        {
            if (speechFix) capri.OpenSpeechSettings();
            else if (voiceOffer != null) capri.GetTongueVoice(voiceOffer);
        }

        internal const string OpenSpeech = " Click to open it.";
        internal bool SpeechFixShown { get { return speechFix && voiceNote.Cursor == Look.Hand && voiceNote.Text.EndsWith(OpenSpeech, StringComparison.Ordinal); } }

        internal string VoiceNoteText { get { return voiceNote.Text; } }
        internal bool VoiceNoteWarning { get { return voiceNote.ForeColor == Hot; } }

        internal void UpdateNote(string text, bool problem)
        {
            MainframeGlass.Poke(this);
            updateNote.Text = text;
            updateNote.ForeColor = problem ? Hot : Faint;
        }

        internal string UpdateStatus { get { return updateNote.Text; } }

        internal string VoiceStatus { get { return voiceNote.Text + " | " + voiceEntry.Box.Text + " | " + speechModels.Text + " | " + connect.Text; } }
        private void Connect()
        {
            string typed = keyEntry.Box.Text.Trim();
            if (typed.Length > 0) { keyEntry.Box.Text = ""; capri.ConnectVoice(typed); }
            else if (keySaved) capri.ForgetVoice();
            else keyEntry.Box.Focus();
        }

        private void Relabel()
        {
            bool forget = keySaved && keyEntry.Box.Text.Trim().Length == 0;
            connect.Text = forget ? "Forget" : "Connect";
            connect.Accent = forget ? Hot : Rose;
            connect.Invalidate();
        }

        // Says whose personality she's using: theirs once personality.md has something of theirs in it. Skipped lines or a file
        // she can't read turn the key hot.
        internal void ShowPersonality()
        {
            string note = Brain.PersonalityNote;
            personalityKey.Text = Brain.PersonalityYours ? "Your personality" : "Her personality";
            personalityKey.Accent = note.Length > 0 && note != Brain.LongNote ? Hot : Brain.PersonalityYours ? Cyan : Rose;
            personalityKey.Invalidate();
        }

        private void ShowPersonalityMenu()
        {
            personalityMenu.Items.Clear();
            personalityMenu.Items.Add(Choice("Edit personality.md", false, delegate { capri.OpenPersonality(); }));
            ToolStripMenuItem reset = Choice("Reset to her default", false, delegate { capri.ResetPersonality(); });
            reset.Enabled = Brain.PersonalityPath != null && System.IO.File.Exists(Brain.PersonalityPath);
            personalityMenu.Items.Add(reset);
            string note = Brain.PersonalityNote;
            if (note.Length > 0)
            {
                ToolStripMenuItem told = Choice(note, false, null);
                told.Enabled = false;
                personalityMenu.Items.Add(told);
            }
            GlassShowMenu(personalityMenu, personalityKey);
        }

        internal string PersonalityShown { get { return personalityKey.Text + (Brain.PersonalityNote.Length > 0 ? " | " + Brain.PersonalityNote : ""); } }

        // Clicks its menu item that starts with this text, as they would. False if it isn't there or can't be clicked.
        internal bool PickPersonality(string text)
        {
            ShowPersonalityMenu();
            foreach (ToolStripItem item in personalityMenu.Items)
                if (item.Text.StartsWith(text, StringComparison.Ordinal) && item.Enabled) { personalityMenu.Close(); item.PerformClick(); return true; }
            personalityMenu.Close();
            return false;
        }

        // Back from editing personality.md in Notepad, her personality key catches up, and she looks at your devices again in the
        // background.
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            ShowPersonality();
            if (loaded) capri.LookHearingDevices();
        }

        private static ToolStripMenuItem Choice(string text, bool chosen, EventHandler click)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text, null, click);
            item.Checked = chosen;
            return item;
        }

        // Her dropdowns aren't the Mainframe's controls, so a new look reaches them through this list. A sheet's go when the
        // sheet does, and a language group's when the item it hung from is rebuilt.
        private readonly List<ContextMenuStrip> dropdowns = new List<ContextMenuStrip>();

        internal ContextMenuStrip[] Dropdowns
        {
            get
            {
                dropdowns.RemoveAll(delegate(ContextMenuStrip strip) { return strip.IsDisposed || (strip.OwnerItem != null && strip.OwnerItem.IsDisposed); });
                return dropdowns.ToArray();
            }
        }

        // Blackwall's red. Black, White and Grey turn it into a grey too dim to read on its box, so they use their Hot.
        internal static Color BlackwallInk { get { return Neon.Mono ? Neon.Hot : Neon.Tone(255, 0, 70); } }

        private ContextMenuStrip Dropdown()
        {
            ContextMenuStrip strip = new ContextMenuStrip();
            strip.Renderer = new MenuLook();
            strip.BackColor = Ground;
            strip.ForeColor = White;
            // Its own copy: rescaling disposes the Mainframe's font, and a menu holding that one throws the next time it draws (nathanZW, #78).
            Font own = new Font(Font, Font.Style);
            strip.Font = own;
            strip.Disposed += delegate { own.Dispose(); };
            strip.ShowImageMargin = false;
            strip.ShowCheckMargin = true;
            dropdowns.RemoveAll(delegate(ContextMenuStrip old) { return old.IsDisposed || (old.OwnerItem != null && old.OwnerItem.IsDisposed); });
            dropdowns.Add(strip);
            return strip;
        }

        private Entry Input(int x, int y, int width, int height = 28)
        {
            Entry entry = new Entry();
            entry.Bounds = new Rectangle(x, y, width, height);
            Controls.Add(entry);
            return entry;
        }

        private void Step(int index, string mark, string text, Color colour)
        {
            stepText[index] = text;
            steps[index].Text = mark + "  " + text;
            steps[index].ForeColor = colour;
        }

        // Her buttons' semi-bold type, shared by every one on the Mainframe.
        private readonly Font strong = Type(9f, true);

        private Label Caption(string text, int x, int y, Font font, Color colour)
        {
            Label label = new Note();
            label.Text = text;
            label.Font = font;
            label.ForeColor = colour;
            label.BackColor = Ground;
            label.AutoSize = true;
            label.Location = new Point(x, y);
            Controls.Add(label);
            return label;
        }

        private Key Make(string text, int x, int y, int width, int height, EventHandler click, string topic = null)
        {
            Key key = new Key();
            key.Text = text;
            key.Font = strong;
            key.Bounds = new Rectangle(x, y, width, height);
            key.Click += click;
            Controls.Add(key);
            Explain(key, topic ?? text);
            return key;
        }

        private sealed class Note : Lettering
        {
            // A note that takes the mouse, like the Mods status line, shows the rest of a line cut short with "..." on hover.
            internal bool Hovers;

            internal Note() { SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true); }

            protected override void OnPaintBackground(PaintEventArgs e) { Backdrop(e.Graphics, this, ScaleOf(this)); }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0084 && !Hovers) { message.Result = new IntPtr(-1); return; }
                base.WndProc(ref message);
            }
        }

        // A section's title on its band: a dark strip under a teal rule, with a red tick and the title in white. Every control in
        // its row draws the band behind itself too. Span is the band's width in design px, from 14 px left of the title; a
        // window's own title, like MAINFRAME's on a sheet, has none. A heading's " >" stays in its text but isn't drawn.
        private sealed class Head : Label
        {
            internal int Span;

            internal Head()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                AutoSize = true;
            }

            internal RectangleF Band(float s) { return new RectangleF(Left - 14 * s, Top - 5 * s, Span * s, 24 * s); }

            internal string Shown { get { return Text.EndsWith(" >", StringComparison.Ordinal) ? Text.Substring(0, Text.Length - 2) : Text; } }

            private string Drawn { get { string text = Lingo.Of(Text); return text.EndsWith(" >", StringComparison.Ordinal) ? text.Substring(0, text.Length - 2) : text; } }

            public override Size GetPreferredSize(Size proposed)
            {
                Size text = TextRenderer.MeasureText(Drawn, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                return new Size(text.Width + Padding.Horizontal, text.Height + Padding.Vertical);
            }

            protected override void OnPaintBackground(PaintEventArgs e) { Backdrop(e.Graphics, this, ScaleOf(this)); }

            protected override void OnPaint(PaintEventArgs e)
            {
                TextRenderer.DrawText(e.Graphics, Drawn, Font, ClientRectangle, ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0084) { message.Result = new IntPtr(-1); return; }
                base.WndProc(ref message);
            }
        }

        // A strip along her top or bottom edge that keeps her frame whole over settings scrolled under it.
        private sealed class Rim : Label
        {
            internal Rim()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                AutoSize = false;
                BackColor = Ground;
                Visible = false;
            }

            protected override void OnPaintBackground(PaintEventArgs e) { Backdrop(e.Graphics, this, ((Mainframe)Parent).Unit()); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Mainframe owner = (Mainframe)Parent;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.TranslateTransform(-Left, -Top);
                Edging(e.Graphics, owner, owner.Unit());
            }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0084) { message.Result = new IntPtr(-1); return; }
                base.WndProc(ref message);
            }
        }

        // A button: a dark box with a red rim and its bottom right corner clipped. Cyan ones are the step to take, like
        // Settings or Use this server; a picked one, like Layers while they're on, is solid cyan; red ones end something.
        // A chevron makes it a dropdown, its choice in cyan beside a ▽.
        private sealed class Key : Button, Tinted
        {
            public void Recolour(Func<Color, Color> swap) { Accent = swap(Accent); }

            internal bool Ellipsis;
            internal Color Accent = Rose;
            private bool dimmed;
            internal bool Dimmed { get { return dimmed; } set { dimmed = value; Invalidate(); } }
            internal bool Loud;
            internal bool Picked;
            internal bool StateValue;
            // What a screen reader hears as its value, like Remote on, 1 phone, so its description can stay its tip.
            private string status;
            internal string Status
            {
                get { return status; }
                set
                {
                    if (value == status) return;
                    status = value;
                    AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
                }
            }
            internal bool Chevron;
            internal int Glyph;
            internal double Meter = -1;
            // Heart puts a beating heart before its text, like Support's; Swell is the heart's size and Beat how lit its rim is.
            internal bool Heart;
            internal float Swell = 1, Beat;
            // Phone puts a little phone before its text, like Remote's, in the text's own colour (Lachy, 12 Nov).
            internal bool Phone;
            private bool hot;
            private bool down;

            internal Key()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Ground;
                Cursor = Look.Hand;
            }

            private bool visibleHere = true;
            internal bool VisibleHere { get { return visibleHere; } }
            protected override void SetVisibleCore(bool value) { visibleHere = value; base.SetVisibleCore(value); }

            internal void Press() { OnClick(EventArgs.Empty); }

            internal void Pick(bool on) { Picked = on; AccessibilityNotifyClients(AccessibleEvents.StateChange, -1); Invalidate(); }

            internal bool Marked { get { return Focused && ShowFocusCues; } }

            protected override AccessibleObject CreateAccessibilityInstance() { return new KeyAccess(this); }

            private sealed class KeyAccess : ControlAccessibleObject
            {
                private readonly Key key;

                internal KeyAccess(Key owner) : base(owner) { key = owner; }

                public override string Value { get { return key.Status ?? (key.StateValue ? key.Picked ? "On" : "Off" : base.Value); } set { base.Value = value; } }

                public override AccessibleStates State { get { return base.State | (key.StateValue && key.Picked ? AccessibleStates.Checked : AccessibleStates.None); } }
            }

            protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }

            protected override void OnMouseLeave(EventArgs e) { hot = false; down = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } base.OnMouseDown(e); }

            protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                Backdrop(graphics, this, s);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float line = Math.Max(1f, s);
                RectangleF box = new RectangleF(line / 2, line / 2, Width - line, Height - line);
                float x = Width / 2f;
                float y = Height / 2f;
                if (Glyph != 0)
                {
                    if (hot) using (GraphicsPath plate = Cut(box, 0, 0, 4 * s, 0)) using (Brush fill = new SolidBrush(down ? Pressed : Hover)) graphics.FillPath(fill, plate);
                    using (Pen pen = new Pen(hot ? (Glyph == 2 ? Hot : Cyan) : Faint, 1.5f * s))
                    {
                        if (Glyph == 1) graphics.DrawLine(pen, x - 5 * s, y, x + 5 * s, y);
                        else if (Glyph == 3)
                        {
                            // Full screen: four corners.
                            float r = 5 * s, k = 2.5f * s;
                            for (int c = 0; c < 4; c++)
                            {
                                float sx = c % 2 == 0 ? -1 : 1, sy = c < 2 ? -1 : 1;
                                graphics.DrawLine(pen, x + sx * r, y + sy * r, x + sx * (r - k), y + sy * r);
                                graphics.DrawLine(pen, x + sx * r, y + sy * r, x + sx * r, y + sy * (r - k));
                            }
                        }
                        else
                        {
                            graphics.DrawLine(pen, x - 4.5f * s, y - 4.5f * s, x + 4.5f * s, y + 4.5f * s);
                            graphics.DrawLine(pen, x - 4.5f * s, y + 4.5f * s, x + 4.5f * s, y - 4.5f * s);
                        }
                    }
                    if (Marked || Spotted(this)) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 0, 4 * s, 0, Spotted(this));
                    return;
                }
                bool lit = hot || (Focused && ShowFocusCues);
                Color face, rim, ink;
                if (!Enabled || Dimmed) { face = Field; rim = Neon.Tone(52, 22, 32); ink = Neon.Tone(112, 94, 104); }
                else if (Picked) { face = hot ? Neon.Tone(160, 248, 251) : Cyan; rim = face; ink = OnInk; }
                else if (Accent == Cyan) { face = down ? Neon.Tone(18, 62, 67) : hot ? Neon.Tone(13, 45, 49) : Deep; rim = lit ? Cyan : Loud ? DeepEdge : Neon.Tone(28, 84, 92); ink = Cyan; }
                else if (Accent == Hot) { face = down ? Neon.Tone(72, 18, 30) : hot ? Neon.Tone(54, 16, 28) : Neon.Tone(34, 12, 22); rim = lit ? Neon.Tone(255, 124, 122) : Hot; ink = Neon.Tone(255, 166, 162); }
                else if (Heart) { face = down ? Pressed : hot ? Neon.Tone(46, 18, 34) : Toward(Neon.Tone(32, 14, 24), Neon.Tone(54, 18, 32), Beat); rim = lit ? Rose : Toward(Neon.Tone(156, 40, 56), Rose, Beat); ink = hot ? Neon.Tone(255, 194, 197) : Neon.Tone(255, 138, 144); }
                else { face = down ? Pressed : hot ? Hover : Field; rim = lit ? Hot : Border; ink = Chevron ? Cyan : Accent; }
                using (GraphicsPath plate = Cut(box, 0, 0, 5 * s, 0))
                {
                    using (Brush brush = new SolidBrush(face)) graphics.FillPath(brush, plate);
                    using (Pen pen = new Pen(rim, line)) graphics.DrawPath(pen, plate);
                }
                if (Chevron) Drop(graphics, Width - 19 * s, y, s, Enabled && !Dimmed ? Cyan : ink, hot);
                Rectangle area = Chevron ? new Rectangle((int)(10 * s), 0, Width - (int)(32 * s), Height) : ClientRectangle;
                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | (Chevron ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter);
                string words = Lingo.Of(Text);
                if (Heart && Enabled)
                {
                    // The heart and the text are centred together, 5 px apart.
                    int wide = TextRenderer.MeasureText(graphics, words, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;
                    float left = (Width - (17 * s + wide)) / 2;
                    DrawHeart(graphics, left + 6 * s, y, s * Swell);
                    area = new Rectangle((int)(left + 17 * s), 0, Width - (int)(left + 17 * s), Height);
                    flags = (flags & ~TextFormatFlags.HorizontalCenter) | TextFormatFlags.Left;
                }
                else if (Phone)
                {
                    int wide = TextRenderer.MeasureText(graphics, words, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;
                    float left = (Width - (PhoneRoom * s + wide)) / 2;
                    DrawPhone(graphics, left + 4 * s, y, s, ink, face);
                    area = new Rectangle((int)(left + PhoneRoom * s), 0, Width - (int)(left + PhoneRoom * s), Height);
                    flags = (flags & ~TextFormatFlags.HorizontalCenter) | TextFormatFlags.Left;
                }
                TextRenderer.DrawText(graphics, words, Font, area, ink, flags);
                if (Meter >= 0) using (Brush meter = new SolidBrush(Cyan)) graphics.FillRectangle(meter, 3 * s, Height - 4 * s, (float)((Width - 6 * s) * Math.Max(0, Math.Min(1, Meter))), 2 * s);
                if (Marked || Spotted(this)) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 0, 5 * s, 0, Spotted(this));
            }

            private static Color Toward(Color from, Color to, float amount)
            {
                return Color.FromArgb(from.R + (int)((to.R - from.R) * amount), from.G + (int)((to.G - from.G) * amount), from.B + (int)((to.B - from.B) * amount));
            }

            // A 12 by 11 px heart in rose, centred on middle and drawn at size.
            private static void DrawHeart(Graphics graphics, float middleX, float middleY, float size)
            {
                PointF[] points =
                {
                    new PointF(6, 10.4f), new PointF(6, 10.4f), new PointF(0.8f, 7), new PointF(0.8f, 3.8f),
                    new PointF(0.8f, 2), new PointF(2.2f, 0.8f), new PointF(3.7f, 0.8f),
                    new PointF(4.8f, 0.8f), new PointF(5.6f, 1.5f), new PointF(6, 2.3f),
                    new PointF(6.4f, 1.5f), new PointF(7.2f, 0.8f), new PointF(8.3f, 0.8f),
                    new PointF(9.8f, 0.8f), new PointF(11.2f, 2), new PointF(11.2f, 3.8f),
                    new PointF(11.2f, 7), new PointF(6, 10.4f), new PointF(6, 10.4f)
                };
                for (int i = 0; i < points.Length; i++) points[i] = new PointF(middleX + (points[i].X - 6) * size, middleY + (points[i].Y - 5.6f) * size);
                using (GraphicsPath heart = new GraphicsPath())
                using (Brush fill = new SolidBrush(Rose))
                {
                    heart.AddBeziers(points);
                    heart.CloseFigure();
                    graphics.FillPath(fill, heart);
                }
            }

            // The phone and its text are centred together: an 8 px phone, then 6 px to the text, as wide a gap as the heart's.
            internal const float PhoneRoom = 14;

            // An 8 by 12 px phone, centred on middle: a solid body in the text's colour with its screen cut out in the key's face
            // and a home button in its chin. An outline alone read as a 0 at 100%. Snapped to whole pixels so it stays sharp.
            private static void DrawPhone(Graphics graphics, float middleX, float middleY, float s, Color ink, Color face)
            {
                int wide = (int)Math.Round(8 * s), tall = (int)Math.Round(12 * s);
                int left = (int)Math.Round(middleX - wide / 2f), top = (int)Math.Round(middleY - tall / 2f);
                int side = Math.Max(1, (int)Math.Round(1.2f * s)), brow = Math.Max(1, (int)Math.Round(1.5f * s)), chin = (int)Math.Round(3 * s);
                int button = Math.Max(2, (int)Math.Round(2 * s)), buttonTall = Math.Max(1, (int)Math.Round(1 * s));
                using (GraphicsPath body = Cut(new RectangleF(left, top, wide, tall), 1.5f * s, 1.5f * s, 1.5f * s, 1.5f * s))
                using (Brush fill = new SolidBrush(ink))
                    graphics.FillPath(fill, body);
                using (Brush screen = new SolidBrush(face))
                {
                    graphics.FillRectangle(screen, left + side, top + brow, wide - 2 * side, tall - brow - chin);
                    graphics.FillRectangle(screen, left + (wide - button) / 2, top + tall - chin + (chin - buttonTall) / 2, button, buttonTall);
                }
            }
        }

        // A dropdown's ▽, drawn as an outline and filled while the mouse is on it.
        private static void Drop(Graphics graphics, float left, float middle, float s, Color colour, bool filled)
        {
            PointF[] mark = { new PointF(left, middle - 3 * s), new PointF(left + 9 * s, middle - 3 * s), new PointF(left + 4.5f * s, middle + 3.5f * s) };
            if (filled) using (Brush brush = new SolidBrush(colour)) graphics.FillPolygon(brush, mark);
            using (Pen pen = new Pen(colour, 1.3f * s)) { pen.LineJoin = LineJoin.Miter; graphics.DrawPolygon(pen, mark); }
        }

        private sealed class Entry : Control
        {
            internal readonly TextBox Box = new TextBox();
            internal event EventHandler Drop;
            private bool chevron;
            private string cue = "";
            private bool hot;

            internal Entry()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Ground;
                Cursor = Cursors.IBeam;
                Box.BorderStyle = BorderStyle.None;
                Box.BackColor = Well;
                Box.ForeColor = White;
                Box.GotFocus += delegate { Invalidate(); };
                Box.LostFocus += delegate { Invalidate(); };
                Box.HandleCreated += delegate { ShowCue(); };
                Controls.Add(Box);
            }

            private bool visibleHere = true;
            internal bool VisibleHere { get { return visibleHere; } }
            protected override void SetVisibleCore(bool value) { visibleHere = value; base.SetVisibleCore(value); }

            internal string Cue { get { return cue; } set { cue = value ?? ""; ShowCue(); } }

            internal bool Chevron { get { return chevron; } set { chevron = value; PerformLayout(); Invalidate(); } }

            internal bool Marked { get { return Box.Focused && ShowFocusCues; } }

            internal bool Opens { get { return chevron && Drop != null; } }

            internal void Open() { if (Drop != null) Drop(this, EventArgs.Empty); }

            private float Unit() { return ScaleOf(this); }

            private bool OnChevron(int x) { return Chevron && x >= Width - 28 * Unit(); }

            private void ShowCue() { if (Box.IsHandleCreated) Native.SendMessage(Box.Handle, 0x1501, new IntPtr(1), cue); }

            protected override void OnLayout(LayoutEventArgs e)
            {
                base.OnLayout(e);
                float s = Unit();
                int left = (int)(10 * s);
                int right = (int)((Chevron ? 28 : 10) * s);
                int height = Box.Multiline ? Height - left * 2 : Box.PreferredHeight;
                Box.SetBounds(left, (Height - height) / 2, Math.Max(1, Width - left - right), height);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                bool over = OnChevron(e.X);
                Cursor = over ? Look.Hand : Cursors.IBeam;
                if (over != hot) { hot = over; Invalidate(); }
                base.OnMouseMove(e);
            }

            protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (!OnChevron(e.X)) Box.Focus();
                    else if (Drop != null) Drop(this, EventArgs.Empty);
                }
                base.OnMouseDown(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = Unit();
                Graphics graphics = e.Graphics;
                Backdrop(graphics, this, s);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float line = Math.Max(1f, s);
                using (GraphicsPath plate = Cut(new RectangleF(line / 2, line / 2, Width - line, Height - line), 0, 0, 5 * s, 0))
                {
                    using (Brush fill = new SolidBrush(Well)) graphics.FillPath(fill, plate);
                    using (Pen pen = new Pen(Box.Focused ? Cyan : WellEdge, line)) graphics.DrawPath(pen, plate);
                }
                if (Marked || Spotted(this)) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 0, 5 * s, 0, Spotted(this));
                if (Chevron) Mainframe.Drop(graphics, Width - 19 * s, Height / 2f, s, Cyan, hot);
            }
        }

        internal sealed class NoteWindow : Form, LookWindow
        {
            private readonly WrittenNote note;
            private readonly TextBox draft;
            private readonly Label status;
            private readonly Button close, reload;
            private bool discard;

            internal NoteWindow(WrittenNote page, string title)
            {
                note = page;
                Text = title;
                AutoScaleMode = AutoScaleMode.Dpi;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                MinimizeBox = false;
                BackColor = Ground;
                ForeColor = White;
                Font = Look.Mono(10f, FontStyle.Regular, GraphicsUnit.Point);
                ClientSize = new Size(580, 460);
                MinimumSize = new Size(380, 300);
                Label path = new Label { Text = note.Path, Bounds = new Rectangle(16, 14, 548, 24), AutoEllipsis = true, ForeColor = Faint, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, AccessibleName = "Note file" };
                draft = new TextBox { Text = note.Text, Multiline = true, AcceptsReturn = true, AcceptsTab = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, MaxLength = int.MaxValue, Bounds = new Rectangle(16, 44, 548, 324), BorderStyle = BorderStyle.FixedSingle, BackColor = Field, ForeColor = White, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, AccessibleName = title };
                status = new Lettering { Bounds = new Rectangle(16, 376, 548, 34), ForeColor = Cyan, Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
                Button save = DialogButton("Save", 16, 414, 100, Cyan);
                reload = DialogButton("Reload", 124, 414, 164, Border);
                close = DialogButton("Close", 464, 414, 100, Border);
                save.Anchor = reload.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
                close.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                save.Click += delegate { SaveDraft(); };
                reload.Click += delegate { ReloadNote(true); };
                close.Click += delegate { discard = true; Close(); };
                draft.TextChanged += delegate { close.Text = Dirty ? "Discard" : "Close"; reload.Text = Dirty ? "Discard + reload" : "Reload"; status.Text = Dirty ? "Unsaved changes." : ""; };
                FormClosing += delegate(object sender, FormClosingEventArgs e)
                {
                    if (!discard && Dirty && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; status.Text = "Save your changes, or press Discard."; }
                };
                Controls.AddRange(new Control[] { path, draft, status, save, reload, close });
            }

            private bool Dirty { get { return draft.Text.Replace("\r\n", "\n") != note.Text.Replace("\r\n", "\n"); } }
            internal string Draft { get { return draft.Text; } set { draft.Text = value; } }
            internal string Status { get { return status.Text; } }

            internal bool SaveDraft()
            {
                string problem = note.Save(draft.Text);
                status.Text = problem ?? "Saved.";
                status.ForeColor = problem == null ? Cyan : Hot;
                close.Text = Dirty ? "Discard" : "Close";
                reload.Text = Dirty ? "Discard + reload" : "Reload";
                return problem == null;
            }

            internal void ReloadNote(bool discard = false)
            {
                if (Dirty && !discard) { status.Text = "Save your changes, or press Discard + reload."; return; }
                try { note.Reload(); draft.Text = note.Text; status.Text = "Reloaded."; }
                catch (System.IO.IOException) { status.Text = "Couldn't reload this note. Your changes are still here."; }
                catch (UnauthorizedAccessException) { status.Text = "Couldn't reload this note. Your changes are still here."; }
            }
        }

        internal sealed class PopWindow : Form, LookWindow
        {
            private readonly Companion capri;
            private readonly NumericUpDown low, high;
            private readonly Label status;

            internal PopWindow(Companion owner)
            {
                capri = owner;
                Text = "Pop-in times";
                AutoScaleMode = AutoScaleMode.Dpi;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = MinimizeBox = false;
                BackColor = Ground;
                ForeColor = White;
                Font = Look.Mono(10f, FontStyle.Regular, GraphicsUnit.Point);
                ClientSize = new Size(440, 214);
                Label shortest = new Lettering { Text = "Shortest wait (minutes)", Bounds = new Rectangle(16, 18, 272, 24) };
                Label longest = new Lettering { Text = "Longest wait (minutes)", Bounds = new Rectangle(16, 56, 272, 24) };
                low = new NumericUpDown { Minimum = 1, Maximum = int.MaxValue, Value = capri.PopMin, Bounds = new Rectangle(296, 16, 128, 26), BackColor = Field, ForeColor = White, AccessibleName = "Shortest pop-in wait in minutes" };
                high = new NumericUpDown { Minimum = 1, Maximum = int.MaxValue, Value = capri.PopMax, Bounds = new Rectangle(296, 54, 128, 26), BackColor = Field, ForeColor = White, AccessibleName = "Longest pop-in wait in minutes" };
                status = new Lettering { Text = "Check in on me still decides whether she visits.", Bounds = new Rectangle(16, 94, 408, 64), ForeColor = Faint };
                Button save = DialogButton("Save", 16, 168, 96, Cyan);
                Button preset = DialogButton("Use preset", 120, 168, 128, Border);
                Button close = DialogButton("Close", 328, 168, 96, Border);
                save.Click += delegate { if (Apply()) Close(); };
                preset.Click += delegate { capri.SetPopPace(capri.PopPace); Close(); };
                close.Click += delegate { Close(); };
                AcceptButton = save;
                CancelButton = close;
                Controls.AddRange(new Control[] { shortest, longest, low, high, status, save, preset, close });
            }

            internal int Low { get { return (int)low.Value; } set { low.Value = value; } }
            internal int High { get { return (int)high.Value; } set { high.Value = value; } }
            internal bool Apply()
            {
                if (capri.SetPopRange(Low, High)) return true;
                status.Text = "The longest wait must be at least the shortest wait.";
                status.ForeColor = Hot;
                return false;
            }
        }

        internal sealed class FreeLunaOfferWindow : Form, LookWindow
        {
            private const string BodyText = "Free GPT-6 Luna and the new fast decision API are unlocked for everyone until Jan 10. Everyday clicks, shortcuts, and voice actions now happen almost instantly \u2014 completely free, we just want you to have a great experience.";
            private static readonly string[][] Examples =
            {
                new[] { "\"Hey Capri, open YouTube\"", "instant browser open" },
                new[] { "\"Hey Capri, scroll down\"", "fires in milliseconds" },
                new[] { "\"Hey Capri, new tab\"", "zero cloud wait" }
            };
            private readonly Companion capri;
            private readonly float scale;
            private readonly bool glass;
            private readonly Plate equip;
            private bool handled;

            internal FreeLunaOfferWindow(Companion owner)
            {
                capri = owner;
                Text = "Free GPT-6 Luna + Fast Decisions";
                FormBorderStyle = FormBorderStyle.None;
                DoubleBuffered = true;
                AutoScaleMode = AutoScaleMode.None;
                StartPosition = FormStartPosition.CenterScreen;
                TopMost = true;
                ShowInTaskbar = true;
                MaximizeBox = MinimizeBox = false;
                KeyPreview = true;
                BackColor = Neon.Ground;
                ForeColor = Neon.White;
                float s = DeviceDpi / 96f;
                scale = s;
                glass = GlassLook.On;
                Font = glass ? GlassLook.Mono(13f * s) : Neon.Type(10f);
                using (System.IO.Stream source = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.Chip.ico"))
                    if (source != null) Icon = new Icon(source);
                ClientSize = new Size(Px(580, s), Px(412, s));

                Plate closeBtn = new Plate
                {
                    Text = "\u00d7",
                    AccessibleName = "Close",
                    Accent = Neon.Border,
                    Font = glass ? GlassLook.Label(16f * s) : Neon.Type(11f, true),
                    Bounds = new Rectangle(Px(518, s), Px(14, s), Px(28, s), Px(28, s)),
                    TabIndex = 3
                };
                if (glass) Notice.Glassy(closeBtn, false, GlassLook.Dim, s);

                Font keyFont = glass ? GlassLook.Label(13.5f * s) : Neon.Type(10f, true);
                equip = new Plate
                {
                    Text = "Equip for free",
                    AccessibleName = "Equip for free",
                    Accent = Neon.Cyan,
                    Font = keyFont,
                    Bounds = new Rectangle(Px(28, s), Px(348, s), Px(196, s), Px(38, s)),
                    TabIndex = 0
                };
                Plate fastOnly = new Plate
                {
                    Text = "Fast decisions only",
                    AccessibleName = "Fast decisions only",
                    Accent = Neon.Rose,
                    Font = keyFont,
                    Bounds = new Rectangle(Px(236, s), Px(348, s), Px(202, s), Px(38, s)),
                    TabIndex = 1
                };
                Plate later = new Plate
                {
                    Text = "Not now",
                    AccessibleName = "Not now",
                    Accent = Neon.Border,
                    Font = keyFont,
                    Bounds = new Rectangle(Px(450, s), Px(348, s), Px(102, s), Px(38, s)),
                    TabIndex = 2
                };
                if (glass)
                {
                    Notice.Glassy(equip, true, GlassLook.Cyan, s);
                    Notice.Glassy(fastOnly, false, GlassLook.Coral, s);
                    Notice.Glassy(later, false, GlassLook.Dim, s);
                }

                closeBtn.Click += delegate { if (handled) return; handled = true; capri.DismissFreeLunaOffer(); Close(); };
                equip.Click += delegate { if (handled) return; handled = true; capri.AcceptFreeLunaOffer(true); Close(); };
                fastOnly.Click += delegate { if (handled) return; handled = true; capri.AcceptFreeLunaOffer(false); Close(); };
                later.Click += delegate { if (handled) return; handled = true; capri.DismissFreeLunaOffer(); Close(); };
                FormClosing += delegate { if (!handled) { handled = true; capri.DismissFreeLunaOffer(); } };
                AcceptButton = equip;
                CancelButton = later;
                Controls.AddRange(new Control[] { equip, fastOnly, later, closeBtn });
                if (glass) GlassLook.Clip(this, s); else Neon.Clip(this, 16 * s, 6 * s);
            }

            private static int Px(float value, float s) { return (int)Math.Round(value * s); }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                equip.Focus();
            }

            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                if (glass) { GlassLook.Quality(e.Graphics); GlassLook.Ground(e.Graphics, ClientSize, scale); return; }
                Neon.Backdrop(e.Graphics, ClientSize, 210 * scale);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                float s = scale;
                GlassLook.Quality(g);
                Color cyanInk = glass ? GlassLook.Cyan : Neon.Cyan;
                Color whiteInk = glass ? GlassLook.White : Neon.White;
                Color coralInk = glass ? GlassLook.Coral : Neon.Rose;
                Color dimInk = glass ? GlassLook.Dim : Neon.Faint;

                // Top eyebrow with glowing cyan dot
                using (Brush glow = new SolidBrush(Color.FromArgb(72, cyanInk)))
                    g.FillEllipse(glow, 26 * s, 26 * s, 10 * s, 10 * s);
                using (Brush dot = new SolidBrush(cyanInk))
                    g.FillEllipse(dot, 28 * s, 28 * s, 6 * s, 6 * s);
                GlassLook.Text(g, "CAPRI 1.0.6  \u00b7  FREE UNTIL JAN 10", glass ? GlassLook.Label(12f * s) : Neon.Type(9f, true),
                    new RectangleF(42 * s, 20 * s, 466 * s, 22 * s), cyanInk, StringAlignment.Near, 1.4f * s);

                // Hero title + accent rule
                GlassLook.Text(g, "FREE GPT-6 LUNA + FAST DECISIONS", glass ? GlassLook.Title(22f * s) : Neon.Display(16f),
                    new RectangleF(28 * s, 44 * s, 482 * s, 34 * s), whiteInk, StringAlignment.Near, 1.0f * s);
                if (glass) GlassLook.Rule(g, 28 * s, ClientSize.Width - 28 * s, 84 * s, s, 120);
                else using (Pen rulePen = new Pen(Color.FromArgb(120, Neon.Rule), Math.Max(1, s))) g.DrawLine(rulePen, 28 * s, 84 * s, ClientSize.Width - 28 * s, 84 * s);

                // Warm note from Lachy (wrapped cleanly, no opaque label background)
                using (StringFormat wrapFmt = new StringFormat(StringFormat.GenericTypographic))
                using (Brush bodyBrush = new SolidBrush(whiteInk))
                {
                    wrapFmt.Alignment = StringAlignment.Near;
                    wrapFmt.LineAlignment = StringAlignment.Near;
                    g.DrawString(BodyText, glass ? GlassLook.Semi(15f * s) : Neon.Type(10.5f), bodyBrush,
                        new RectangleF(28 * s, 96 * s, 524 * s, 68 * s), wrapFmt);
                }
                GlassLook.Text(g, "\u2014 LACHY", glass ? GlassLook.Label(13f * s) : Neon.Type(9.5f, true),
                    new RectangleF(28 * s, 162 * s, 524 * s, 20 * s), coralInk, StringAlignment.Far, 1.6f * s);

                // Inner "TEST THE SPEED" glass card
                RectangleF cardBox = new RectangleF(28 * s, 188 * s, 524 * s, 118 * s);
                if (glass) GlassLook.Plate(g, cardBox, s, false, true, 10);
                else
                {
                    using (Brush fill = new SolidBrush(Neon.Field)) g.FillRectangle(fill, cardBox);
                    using (Pen border = new Pen(Neon.Cyan, Math.Max(1, s))) g.DrawRectangle(border, cardBox.X, cardBox.Y, cardBox.Width, cardBox.Height);
                }
                GlassLook.Text(g, "TEST HOW FAST SHE IS \u2014 TRY SAYING:", glass ? GlassLook.Label(12f * s) : Neon.Type(9f, true),
                    new RectangleF(44 * s, 198 * s, 492 * s, 20 * s), cyanInk, StringAlignment.Near, 1.3f * s);
                Font cmdFont = glass ? GlassLook.Mono(13f * s) : Neon.Type(9.5f);
                Font hintFont = glass ? GlassLook.Semi(13f * s) : Neon.Type(9f);
                for (int i = 0; i < Examples.Length; i++)
                {
                    float y = (224 + 26 * i) * s;
                    GlassLook.Text(g, "\u25b8", cmdFont, new RectangleF(44 * s, y, 16 * s, 22 * s), cyanInk);
                    GlassLook.Text(g, Examples[i][0], cmdFont, new RectangleF(60 * s, y, 290 * s, 22 * s), whiteInk);
                    GlassLook.Text(g, Examples[i][1], hintFont, new RectangleF(346 * s, y, 190 * s, 22 * s), dimInk, StringAlignment.Far);
                }

                // Footnote
                GlassLook.Text(g, "Switch brains or turn fast decisions off anytime in Mainframe.", glass ? GlassLook.Semi(12.5f * s) : Neon.Type(9f),
                    new RectangleF(28 * s, 318 * s, 524 * s, 20 * s), dimInk);

                // Outer chamfered rim last
                if (glass) GlassLook.Rim(g, ClientSize, s);
                else Neon.Frame(g, ClientSize, s, 16 * s, 6 * s, 52 * s, 26 * s);
            }
        }

        private sealed class Readout
        {
            private readonly Slider slider;

            internal Readout(Slider slider) { this.slider = slider; }

            internal string Text { get { return slider.Shown; } set { slider.Shown = value; } }

            internal Color ForeColor { get { return slider.Ink; } set { slider.Ink = value; } }

            internal Rectangle Bounds { get { return slider.Bounds; } }
        }

        // Her dropdowns: a dark wine menu with a red rim round the choice under the mouse.
        private sealed class MenuColors : ProfessionalColorTable
        {
            internal static Color Back { get { return Neon.MenuBack; } }
            public override Color ToolStripDropDownBackground { get { return Back; } }
            public override Color ImageMarginGradientBegin { get { return Back; } }
            public override Color ImageMarginGradientMiddle { get { return Back; } }
            public override Color ImageMarginGradientEnd { get { return Back; } }
            public override Color MenuBorder { get { return Border; } }
            public override Color MenuItemSelected { get { return Neon.Tone(48, 18, 32); } }
            public override Color MenuItemBorder { get { return Hot; } }
            public override Color CheckBackground { get { return DeepEdge; } }
            public override Color CheckSelectedBackground { get { return Neon.Tone(60, 160, 172); } }
            public override Color CheckPressedBackground { get { return Neon.Tone(60, 160, 172); } }
            public override Color SeparatorDark { get { return Border; } }
            public override Color SeparatorLight { get { return Back; } }
        }

        // Her menus, the right-click one and the Mainframe's dropdowns: a dark wine panel cut at the corners with a red rim and
        // hot red strokes over the two big corners, like her windows. The choice under the mouse sits on a band with a red tick
        // and its words go cyan, ticks are small cyan boxes, a submenu has a ▷, and a menu's title, like CAPRI / 0.7.7, is rose.
        internal sealed class MenuLook : ToolStripProfessionalRenderer
        {
            internal static readonly object Title = new object();
            internal static Color Panel { get { return MenuColors.Back; } }
            internal static Color Ink { get { return White; } }
            private static Color Chosen { get { return Neon.Tone(48, 18, 32); } }

            internal MenuLook() : base(new MenuColors()) { RoundedEdges = false; }

            private static float Unit(ToolStrip strip) { return strip.DeviceDpi / 96f; }

            private static GraphicsPath Slab(RectangleF box, float cut) { return GlassLook.Cut(box, 0, 0, cut, 0); }

            private static void GlassRim(Graphics graphics, Size size, float s)
            {
                SmoothingMode was = graphics.SmoothingMode;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                RectangleF box = new RectangleF(0, 0, size.Width, size.Height);
                using (GraphicsPath shape = Slab(box, 9 * s))
                using (Brush line = new SolidBrush(GlassLook.Border))
                {
                    box.Inflate(-s, -s);
                    using (GraphicsPath inside = Slab(box, 8.4142f * s)) shape.AddPath(inside, false);
                    graphics.FillPath(line, shape);
                }
                graphics.SmoothingMode = was;
            }

            protected override void Initialize(ToolStrip strip)
            {
                base.Initialize(strip);
                ToolStripDropDown drop = strip as ToolStripDropDown;
                if (drop == null) return;
                drop.DropShadowEnabled = false;
                drop.SizeChanged += delegate { Shape(drop); };
                drop.Opening += delegate { Widen(drop); };
                Shape(drop);
                Scrolling(drop as ToolStripDropDownMenu);
            }

            private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ToolStripItem, object> Padded = new System.Runtime.CompilerServices.ConditionalWeakTable<ToolStripItem, object>();

            private static void Widen(ToolStripDropDown drop)
            {
                foreach (ToolStripItem item in drop.Items)
                {
                    object was;
                    if (Padded.TryGetValue(item, out was)) { item.Padding = (Padding)was; Padded.Remove(item); }
                    string shown = Lingo.Of(item.Text);
                    if (string.IsNullOrEmpty(item.Text) || shown == item.Text) continue;
                    int extra = TextRenderer.MeasureText(shown, item.Font).Width - TextRenderer.MeasureText(item.Text, item.Font).Width;
                    if (extra <= 0) continue;
                    Padded.Add(item, item.Padding);
                    item.Padding = new Padding(item.Padding.Left, item.Padding.Top, item.Padding.Right + extra, item.Padding.Bottom);
                }
            }

            // Cuts a menu to its clipped corners: big at the top left and bottom right, small at the others.
            private static void Shape(ToolStripDropDown drop)
            {
                if (drop.Width <= 0 || drop.Height <= 0) return;
                float s = Unit(drop);
                if (!GlassLook.On) { Neon.Clip(drop, 10 * s, 4 * s); return; }
                Region old = drop.Region;
                using (GraphicsPath hull = Slab(new RectangleF(0, 0, drop.Width, drop.Height), 9 * s)) drop.Region = new Region(hull);
                if (old != null) old.Dispose();
            }

            // A menu taller than its screen: WinForms fits it to the screen with scroll buttons, but on .NET Framework they're 9 px
            // strips with a black arrow, lost on her dark panel, and the wheel scrolled the Mainframe behind it instead, so a long
            // model list looked cut off at the bottom of the screen (Ashy, 6 Nov). Her menus get her own arrows, scroll on the
            // wheel and while the mouse rests on an arrow, and open with the ticked choice in view.
            private const System.Reflection.BindingFlags Inner = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            private static readonly System.Reflection.PropertyInfo NeedsScroll = typeof(ToolStripDropDownMenu).GetProperty("RequiresScrollButtons", Inner);
            private static readonly System.Reflection.PropertyInfo UpButton = typeof(ToolStripDropDownMenu).GetProperty("UpScrollButton", Inner);
            private static readonly System.Reflection.PropertyInfo DownButton = typeof(ToolStripDropDownMenu).GetProperty("DownScrollButton", Inner);
            private static readonly System.Reflection.MethodInfo ScrollOne = typeof(ToolStripDropDownMenu).GetMethod("ScrollInternal", Inner, null, new[] { typeof(bool) }, null);
            private static readonly System.Reflection.MethodInfo PlaceButtons = typeof(ToolStripDropDownMenu).GetMethod("UpdateScrollButtonLocations", Inner, null, System.Type.EmptyTypes, null);
            private static readonly Dictionary<int, Bitmap> blanks = new Dictionary<int, Bitmap>();
            [ThreadStatic] private static HashSet<ToolStripDropDownMenu> scrolling;
            [ThreadStatic] private static List<ToolStripDropDownMenu> open;   // oldest first
            [ThreadStatic] private static System.Windows.Forms.Timer drift;
            [ThreadStatic] private static Label drifting;
            [ThreadStatic] private static ToolStripDropDownMenu wheeled;
            [ThreadStatic] private static int turned;

            private static bool CanScroll { get { return NeedsScroll != null && UpButton != null && DownButton != null && ScrollOne != null && PlaceButtons != null; } }

            internal static bool HasArrows(ToolStripDropDown drop) { ToolStripDropDownMenu menu = drop as ToolStripDropDownMenu; return menu != null && scrolling != null && scrolling.Contains(menu); }

            internal static bool Scrolls(ToolStripDropDown drop)
            {
                ToolStripDropDownMenu menu = drop as ToolStripDropDownMenu;
                return menu != null && CanScroll && (bool)NeedsScroll.GetValue(menu, null);
            }

            internal static Label Arrow(ToolStripDropDown drop, bool up) { return ((ToolStripControlHost)(up ? UpButton : DownButton).GetValue(drop, null)).Control as Label; }

            private static void Scrolling(ToolStripDropDownMenu menu)
            {
                if (menu == null || !CanScroll) return;
                if (scrolling == null)
                {
                    scrolling = new HashSet<ToolStripDropDownMenu>();
                    open = new List<ToolStripDropDownMenu>();
                    Application.AddMessageFilter(new WheelTaker());
                }
                if (!scrolling.Add(menu)) return;
                menu.Disposed += delegate { if (scrolling != null) { scrolling.Remove(menu); open.Remove(menu); } };
                foreach (bool up in new[] { true, false })
                {
                    bool upward = up;
                    Label arrow = Arrow(menu, up);
                    if (arrow == null) continue;
                    arrow.BackColor = Panel;
                    typeof(Control).GetProperty("DoubleBuffered", Inner).SetValue(arrow, true, null);
                    arrow.Paint += delegate(object sender, PaintEventArgs e) { PaintArrow(e.Graphics, menu, arrow, upward); };
                    arrow.EnabledChanged += delegate { arrow.Invalidate(); };
                    arrow.MouseEnter += delegate { Drift(arrow); };
                    arrow.MouseLeave += delegate { if (drifting == arrow) drifting = null; arrow.Invalidate(); };
                }
                Sized(menu);
                // A submenu WinForms makes for an item uses this look without being handed it, so it's set up as its parent opens.
                menu.Opening += delegate
                {
                    Sized(menu);
                    foreach (ToolStripItem item in menu.Items)
                    {
                        ToolStripMenuItem parent = item as ToolStripMenuItem;
                        if (parent != null && parent.HasDropDownItems) Scrolling(parent.DropDown as ToolStripDropDownMenu);
                    }
                };
                menu.Opened += delegate
                {
                    open.Remove(menu);
                    open.Add(menu);
                    PlaceButtons.Invoke(menu, null);
                    ShowTicked(menu);
                };
                menu.Closed += delegate { open.Remove(menu); };
            }

            // A scroll button is as tall as its picture and 4 px, so a clear picture sizes it to her scale.
            private static void Sized(ToolStripDropDownMenu menu)
            {
                int tall = (int)Math.Round(12 * Unit(menu));
                Bitmap blank;
                lock (blanks) if (!blanks.TryGetValue(tall, out blank)) blanks[tall] = blank = new Bitmap(1, tall);
                foreach (bool up in new[] { true, false })
                {
                    Label arrow = Arrow(menu, up);
                    if (arrow != null && arrow.Image != blank) arrow.Image = blank;
                }
            }

            // Her panel and rim under the button, then a cyan arrow, or a faint outline at the end of the list.
            private static void PaintArrow(Graphics graphics, ToolStripDropDownMenu menu, Label arrow, bool up)
            {
                float s = Unit(menu);
                GraphicsState state = graphics.Save();
                graphics.TranslateTransform(-arrow.Left, -arrow.Top);
                Ground(graphics, menu);
                if (GlassLook.On) GlassRim(graphics, menu.Size, s); else Neon.Frame(graphics, menu.Size, s, 10 * s, 4 * s, 30 * s, 18 * s);
                graphics.Restore(state);
                Color lit = GlassLook.On ? GlassLook.Coral : Cyan;
                if (arrow.Enabled && drifting == arrow)
                    using (Brush band = new SolidBrush(GlassLook.On ? Color.FromArgb(70, GlassLook.Coral) : Chosen)) graphics.FillRectangle(band, 4 * s, 1, arrow.Width - 8 * s, arrow.Height - 2);
                float x = arrow.Width / 2f, y = arrow.Height / 2f, half = 6 * s, rise = 3 * s;
                PointF[] mark = up
                    ? new[] { new PointF(x - half, y + rise), new PointF(x, y - rise), new PointF(x + half, y + rise) }
                    : new[] { new PointF(x - half, y - rise), new PointF(x, y + rise), new PointF(x + half, y - rise) };
                SmoothingMode was = graphics.SmoothingMode;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                if (arrow.Enabled) using (Brush fill = new SolidBrush(lit)) graphics.FillPolygon(fill, mark);
                using (Pen pen = new Pen(arrow.Enabled ? lit : Faint, 1.3f * s)) { pen.LineJoin = LineJoin.Miter; graphics.DrawPolygon(pen, mark); }
                graphics.SmoothingMode = was;
            }

            // Resting the mouse on an arrow keeps scrolling that way, like a Windows menu.
            private static void Drift(Label arrow)
            {
                drifting = arrow;
                arrow.Invalidate();
                if (drift == null)
                {
                    drift = new System.Windows.Forms.Timer { Interval = 60 };
                    drift.Tick += delegate
                    {
                        Label over = drifting;
                        ToolStripDropDownMenu menu = over == null ? null : over.Parent as ToolStripDropDownMenu;
                        if (menu == null || !menu.Visible || !over.Enabled || !over.ClientRectangle.Contains(over.PointToClient(Cursor.Position))) { drift.Stop(); return; }
                        Step(menu, over == Arrow(menu, false));
                    };
                }
                drift.Start();
            }

            // One row up or down while there's more that way: asked for more, WinForms scrolls past the last row.
            internal static bool Step(ToolStripDropDown drop, bool down)
            {
                ToolStripDropDownMenu menu = drop as ToolStripDropDownMenu;
                if (!Scrolls(menu)) return false;
                ToolStripItem edge = (ToolStripItem)(down ? DownButton : UpButton).GetValue(menu, null);
                if (!edge.Enabled) return false;
                ScrollOne.Invoke(menu, new object[] { !down });
                return true;
            }

            // A long list opens with its tick about halfway down, like her model among hundreds.
            private static void ShowTicked(ToolStripDropDownMenu menu)
            {
                if (!Scrolls(menu)) return;
                ToolStripItem ticked = null;
                foreach (ToolStripItem item in menu.Items)
                {
                    ToolStripMenuItem choice = item as ToolStripMenuItem;
                    if (choice != null && choice.Checked && choice.Available) { ticked = choice; break; }
                }
                if (ticked == null) return;
                for (int rows = menu.Items.Count; rows > 0; rows--)
                {
                    Rectangle view = menu.DisplayRectangle;
                    if (ticked.Bounds.Top < view.Top) { if (!Step(menu, false)) return; }
                    else if (ticked.Bounds.Top > view.Top + view.Height / 2) { if (!Step(menu, true)) return; }
                    else return;
                }
            }

            // While one of her menus is open a wheel turn scrolls it, the one under the mouse or else the newest that scrolls, and
            // never the window behind, the way a Windows menu holds the wheel.
            internal static bool Wheel(Message m)
            {
                if (m.Msg != 0x020A || open == null) return false;
                open.RemoveAll(delegate(ToolStripDropDownMenu menu) { return menu.IsDisposed || !menu.Visible; });
                if (open.Count == 0) return false;
                long at = m.LParam.ToInt64();
                Point point = new Point(unchecked((short)(at & 0xFFFF)), unchecked((short)((at >> 16) & 0xFFFF)));
                ToolStripDropDownMenu target = null;
                for (int i = open.Count - 1; i >= 0 && target == null; i--) if (open[i].Bounds.Contains(point)) target = open[i];
                for (int i = open.Count - 1; i >= 0 && target == null; i--) if (Scrolls(open[i])) target = open[i];
                if (target == null) return true;
                if (target != wheeled) { wheeled = target; turned = 0; }
                turned += unchecked((short)((m.WParam.ToInt64() >> 16) & 0xFFFF));
                int notches = turned / 120;
                turned -= notches * 120;
                int lines = SystemInformation.MouseWheelScrollLines;
                if (lines < 1 || lines > 20) lines = 3;
                for (int row = 0; row < Math.Abs(notches) * lines; row++) if (!Step(target, notches < 0)) break;
                return true;
            }

            private sealed class WheelTaker : IMessageFilter
            {
                public bool PreFilterMessage(ref Message m) { return Wheel(m); }
            }

            private static void Ground(Graphics graphics, ToolStrip strip)
            {
                float s = Unit(strip);
                Size size = strip.Size;
                if (GlassLook.On) { using (Brush plain = new SolidBrush(GlassLook.Wine)) graphics.FillRectangle(plain, 0, 0, size.Width, size.Height); return; }
                using (Brush ground = new SolidBrush(Panel)) graphics.FillRectangle(ground, 0, 0, size.Width, size.Height);
                float glow = Math.Min(size.Height, 90 * s);
                using (LinearGradientBrush wine = new LinearGradientBrush(new RectangleF(0, -1, 16, glow + 2), Glow, Panel, LinearGradientMode.Vertical))
                {
                    wine.Blend = Fade;
                    graphics.FillRectangle(wine, 0, 0, size.Width, glow);
                }
            }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                if (!(e.ToolStrip is ToolStripDropDown)) { base.OnRenderToolStripBackground(e); return; }
                Ground(e.Graphics, e.ToolStrip);
            }

            protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
            {
                if (!(e.ToolStrip is ToolStripDropDown)) base.OnRenderImageMargin(e);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                if (!(e.ToolStrip is ToolStripDropDown)) { base.OnRenderToolStripBorder(e); return; }
                float s = Unit(e.ToolStrip);
                if (GlassLook.On) { GlassRim(e.Graphics, e.ToolStrip.Size, s); return; }
                Neon.Frame(e.Graphics, e.ToolStrip.Size, s, 10 * s, 4 * s, 30 * s, 18 * s);
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (!(e.ToolStrip is ToolStripDropDown)) { base.OnRenderMenuItemBackground(e); return; }
                ToolStripItem item = e.Item;
                if (!item.Enabled || !(item.Selected || item.Pressed)) return;
                Graphics graphics = e.Graphics;
                float s = Unit(e.ToolStrip);
                RectangleF band = new RectangleF(4 * s, 1, item.Width - 8 * s, item.Height - 2);
                SmoothingMode was = graphics.SmoothingMode;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                if (GlassLook.On)
                {
                    using (GraphicsPath coral = Slab(band, 5 * s))
                    using (Brush fill = new SolidBrush(GlassLook.Coral))
                        graphics.FillPath(fill, coral);
                    graphics.SmoothingMode = was;
                    return;
                }
                using (GraphicsPath plate = Cut(band, 0, 0, 5 * s, 0))
                using (Brush fill = new SolidBrush(Chosen))
                    graphics.FillPath(fill, plate);
                graphics.SmoothingMode = was;
                using (Brush tick = new SolidBrush(Hot)) graphics.FillRectangle(tick, band.Left, band.Top + 4 * s, 2.5f * s, Math.Max(1, band.Height - 8 * s));
            }

            // Drawn here rather than by the base, which greys out every disabled item, the menu's rose title too.
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                ToolStripItem item = e.Item;
                Color colour = item.Tag == Title ? Rose : !item.Enabled ? Faint : (item.Selected || item.Pressed) && e.ToolStrip is ToolStripDropDown ? Cyan : e.TextColor;
                if (GlassLook.On && e.ToolStrip is ToolStripDropDown)
                {
                    bool lit = item.Enabled && (item.Selected || item.Pressed);
                    colour = item.Tag == Title ? GlassLook.Coral : !item.Enabled ? GlassLook.Dim : lit ? GlassLook.Dark : GlassLook.Ink;
                    string shown = Lingo.Of(e.Text);
                    using (Font mono = (Font)GlassLook.Mono(e.TextFont.Size * (e.TextFont.Unit == GraphicsUnit.Pixel ? 1f : Unit(e.ToolStrip) * 96f / e.Graphics.DpiY) * 0.95f).Clone())
                        TextRenderer.DrawText(e.Graphics, shown, mono, e.TextRectangle, colour, e.TextFormat);
                    return;
                }
                TextRenderer.DrawText(e.Graphics, Lingo.Of(e.Text), e.TextFont, e.TextRectangle, colour, e.TextFormat);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                if (!(e.ToolStrip is ToolStripDropDown)) { base.OnRenderItemCheck(e); return; }
                Graphics graphics = e.Graphics;
                float s = Unit(e.ToolStrip);
                Rectangle area = e.ImageRectangle;
                if (GlassLook.On)
                {
                    bool lit = e.Item.Enabled && (e.Item.Selected || e.Item.Pressed);
                    float size = Math.Max(8 * s, Math.Min(area.Width, area.Height) - 2 * s) / 11f;
                    float tx = area.Left + (area.Width - 11 * size) / 2f, ty = area.Top + (area.Height - 11 * size) / 2f;
                    PointF[] tick = { new PointF(1, 6.4f), new PointF(2.4f, 5), new PointF(4.8f, 7.4f), new PointF(9.6f, 2.6f), new PointF(11, 4), new PointF(4.8f, 10.2f) };
                    for (int i = 0; i < tick.Length; i++) tick[i] = new PointF(tx + tick[i].X * size, ty + tick[i].Y * size);
                    SmoothingMode before = graphics.SmoothingMode;
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (Brush ink = new SolidBrush(!e.Item.Enabled ? GlassLook.Dim : lit ? GlassLook.Dark : GlassLook.Ink)) graphics.FillPolygon(ink, tick);
                    graphics.SmoothingMode = before;
                    return;
                }
                float side = Math.Max(6 * s, Math.Min(area.Width, area.Height) - 4 * s);
                RectangleF box = new RectangleF(area.Left + (area.Width - side) / 2f, area.Top + (area.Height - side) / 2f, side, side);
                SmoothingMode was = graphics.SmoothingMode;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath plate = Cut(box, 0, 0, 3 * s, 0))
                using (Brush fill = new SolidBrush(e.Item.Enabled ? Cyan : Faint))
                    graphics.FillPath(fill, plate);
                using (Pen tick = new Pen(OnInk, 1.6f * s))
                {
                    tick.LineJoin = LineJoin.Miter;
                    graphics.DrawLines(tick, new[] { new PointF(box.Left + side * 0.22f, box.Top + side * 0.52f), new PointF(box.Left + side * 0.42f, box.Top + side * 0.72f), new PointF(box.Left + side * 0.78f, box.Top + side * 0.3f) });
                }
                graphics.SmoothingMode = was;
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                ToolStrip strip = e.Item != null ? e.Item.Owner : null;
                if (!(strip is ToolStripDropDown) || (e.Direction != ArrowDirection.Right && e.Direction != ArrowDirection.Left)) { base.OnRenderArrow(e); return; }
                Graphics graphics = e.Graphics;
                float s = Unit(strip);
                Rectangle area = e.ArrowRectangle;
                float x = area.Left + area.Width / 2f - 3 * s, y = area.Top + area.Height / 2f;
                bool right = e.Direction == ArrowDirection.Right;
                PointF[] mark = right
                    ? new[] { new PointF(x, y - 4 * s), new PointF(x + 6 * s, y), new PointF(x, y + 4 * s) }
                    : new[] { new PointF(x + 6 * s, y - 4 * s), new PointF(x, y), new PointF(x + 6 * s, y + 4 * s) };
                bool lit = e.Item != null && e.Item.Enabled && (e.Item.Selected || e.Item.Pressed);
                SmoothingMode was = graphics.SmoothingMode;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                if (GlassLook.On)
                {
                    using (Brush ink = new SolidBrush(e.Item != null && !e.Item.Enabled ? GlassLook.Dim : lit ? GlassLook.Dark : GlassLook.Ink)) graphics.FillPolygon(ink, mark);
                    graphics.SmoothingMode = was;
                    return;
                }
                if (lit) using (Brush fill = new SolidBrush(Cyan)) graphics.FillPolygon(fill, mark);
                using (Pen pen = new Pen(lit ? Cyan : Faint, 1.3f * s)) { pen.LineJoin = LineJoin.Miter; graphics.DrawPolygon(pen, mark); }
                graphics.SmoothingMode = was;
            }

            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                if (!(e.ToolStrip is ToolStripDropDown) || e.Vertical) { base.OnRenderSeparator(e); return; }
                float s = Unit(e.ToolStrip);
                using (Brush line = new SolidBrush(GlassLook.On ? Color.FromArgb(102, GlassLook.Border) : Border)) e.Graphics.FillRectangle(line, 10 * s, e.Item.Height / 2, e.Item.Width - 20 * s, Math.Max(1, (int)s));
            }
        }

        private sealed class BrainSheet : Form, LookWindow
        {
            private readonly Mainframe owner;
            private readonly Panel listHost;
            private readonly List<Rung> rows = new List<Rung>();
            private readonly List<string> rowIds = new List<string>();
            private readonly Dictionary<string, int> dualModes = new Dictionary<string, int>(StringComparer.Ordinal);
            private readonly Label detailTitle;
            private readonly Label detailBadge;
            private readonly Label detailSummary;
            private readonly Key modeFree;
            private readonly Key modePaid;
            private readonly Label cloudKeyLabel;
            private readonly Entry cloudKeyBox;
            private readonly Key cloudConnect;
            private readonly Key cloudForget;
            private readonly Key cloudGetKey;
            private readonly Label cloudModelLabel;
            private readonly Key cloudModelPicker;
            private readonly ContextMenuStrip cloudModelMenu;
            private readonly Key cloudRefresh;
            private readonly Key localUse;
            private readonly Key localSetup;
            private readonly Label localModelLabel;
            private readonly Key localModelPicker;
            private readonly Key localRefresh;
            private readonly Key planUse;
            private readonly Key planStop;
            private readonly Label planModelLabel;
            private readonly Key planModelPicker;
            private readonly ContextMenuStrip planModelMenu;
            private readonly Label customNameLabel;
            private readonly Entry customNameBox;
            private readonly Label customAddressLabel;
            private readonly Entry customAddressBox;
            private readonly Label customKeyLabel;
            private readonly Entry customKeyBox;
            private readonly Key customSave;
            private readonly Key customSaveUse;
            private readonly Key customUseSaved;
            private readonly Key customRemove;
            private readonly Label customModelLabel;
            private readonly Key customModelPicker;
            private readonly ContextMenuStrip customModelMenu;
            private readonly Key customRefresh;
            private readonly Key noAiUse;
            private readonly Key lunaUse;
            private readonly Label note;
            private readonly Key doneButton;
            private string selectedId;
            private string pendingCloudKind;
            private string lastCloudProblem;
            private string customSignature;
            private string[] cloudChoices = new string[0];
            private string[] planChoices = new string[0];
            private string[] customChoices = new string[0];
            private bool busy;
            private bool syncingSheet;
            internal readonly float Zoom;
            internal int AcceptWidth { get { return ((Control)AcceptButton).Visible ? (AcceptButton == cloudConnect ? 114 : 110) : 100; } }
            internal string SelectedId { get { return selectedId; } }
            internal string DetailBadge { get { return detailBadge.Text; } }
            internal string[] RowIds { get { return rowIds.ToArray(); } }

            internal BrainSheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = "Capri Change her brain";
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Mainframe.Type(9.5f);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                ClientSize = new Size(780, 476);
                Heading(this, "CHANGE HER BRAIN >", new Point(24, 15), Display(14f), Rose, 0);
                Key close = Make("", 726, 20, 26, delegate { Close(); });
                close.Height = 22;
                close.Glyph = 2;
                close.AccessibleName = "Close";
                CancelButton = close;

                Caption("PROVIDERS", 24, 52, 324, 18, Mainframe.Type(9f, true), Rose);
                listHost = new Panel { Bounds = new Rectangle(24, 74, 324, 344), AutoScroll = true, BackColor = Ground };
                Controls.Add(listHost);

                Caption("DETAILS", 372, 52, 384, 18, Mainframe.Type(9f, true), Rose);
                detailTitle = Caption("", 372, 74, 274, 22, Mainframe.Type(11f, true), White);
                detailTitle.AutoEllipsis = true;
                detailBadge = Caption("", 650, 76, 106, 18, Mainframe.Type(8.5f, true), Cyan);
                detailBadge.TextAlign = ContentAlignment.MiddleRight;
                detailSummary = Caption("", 372, 98, 384, 34, Mainframe.Type(9f), Faint);

                modeFree = Make("Free tier", 372, 140, 188, delegate { SetDualTier(1); });
                modePaid = Make("Paid", 568, 140, 188, delegate { SetDualTier(2); });

                cloudKeyLabel = Caption("API key", 372, 176, 384, 18, Mainframe.Type(9f), Rose);
                cloudKeyBox = Input(372, 196, 384, "Paste a brain API key", "Brain API key");
                cloudKeyBox.Box.UseSystemPasswordChar = true;
                cloudKeyBox.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ConnectCloud(); } };
                cloudConnect = Make("Connect", 372, 232, 114, delegate { ConnectCloud(); });
                cloudConnect.Accent = Cyan;
                cloudForget = Make("Forget", 494, 232, 114, delegate { ForgetCloud(); });
                cloudForget.Accent = Hot;
                cloudGetKey = Make("Get key", 616, 232, 140, delegate { OpenSignup(); });
                cloudModelLabel = Caption("Model", 372, 272, 384, 18, Mainframe.Type(9f), Rose);
                cloudModelMenu = owner.Dropdown();
                cloudModelPicker = Make("", 372, 292, 292, delegate { cloudModelMenu.Show(cloudModelPicker, new Point(0, cloudModelPicker.Height)); });
                cloudModelPicker.Chevron = true;
                cloudRefresh = Make("Refresh", 672, 292, 84, delegate { owner.capri.FindBrain(); });

                localUse = Make("Use Local", 372, 140, 188, delegate { owner.capri.SelectLocalBrain(); Sync(); });
                localUse.Accent = Cyan;
                localSetup = Make("Set up her brain", 568, 140, 188, delegate { owner.capri.SelectLocalBrain(); owner.capri.SetUpBrain(); });
                localSetup.Accent = Cyan;
                localModelLabel = Caption("Model", 372, 180, 384, 18, Mainframe.Type(9f), Rose);
                localModelPicker = Make("", 372, 200, 292, delegate { if (owner.capri.BrainProviderId() != "local") owner.capri.SelectLocalBrain(); owner.modelMenu.Show(localModelPicker, new Point(0, localModelPicker.Height)); });
                localModelPicker.Chevron = true;
                localRefresh = Make("Refresh", 672, 200, 84, delegate { owner.capri.SelectLocalBrain(); owner.capri.FindBrain(); });

                planUse = Make("Use plan", 372, 140, 188, delegate { ActivateSelectedPlan(); });
                planUse.Accent = Cyan;
                planStop = Make("Forget", 568, 140, 188, delegate { ForgetSelectedPlan(); });
                planStop.Accent = Hot;
                planModelLabel = Caption("Model", 372, 180, 384, 18, Mainframe.Type(9f), Rose);
                planModelMenu = owner.Dropdown();
                planModelPicker = Make("", 372, 200, 384, delegate { planModelMenu.Show(planModelPicker, new Point(0, planModelPicker.Height)); });
                planModelPicker.Chevron = true;

                customNameLabel = Caption("Name", 372, 138, 180, 18, Mainframe.Type(9f), Rose);
                customNameBox = Input(372, 158, 186, "My server", "Custom provider name");
                customAddressLabel = Caption("Address", 566, 138, 190, 18, Mainframe.Type(9f), Rose);
                customAddressBox = Input(566, 158, 190, "http://localhost:1234/v1", "Provider base URL");
                customKeyLabel = Caption("Key", 372, 192, 384, 18, Mainframe.Type(9f), Rose);
                customKeyBox = Input(372, 212, 384, "Optional. Blank keeps saved.", "Provider API key, optional");
                customKeyBox.Box.UseSystemPasswordChar = true;
                customAddressBox.Box.TextChanged += delegate { if (!syncingSheet) { customKeyBox.Box.Clear(); UpdateSavedEnabled(); } };
                customKeyBox.Box.TextChanged += delegate { if (!syncingSheet) UpdateSavedEnabled(); };
                customKeyBox.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Connect(); } };
                customSave = Make("Save", 372, 246, 72, delegate { SaveCustomOnly(); });
                customSaveUse = Make("Save & use", 450, 246, 110, delegate { Connect(); });
                customSaveUse.Accent = Cyan;
                customUseSaved = Make("Use saved", 566, 246, 100, delegate { UseSavedCustom(); });
                customRemove = Make("Remove", 672, 246, 84, delegate { RemoveCustom(); });
                customRemove.Accent = Hot;
                customModelLabel = Caption("Model", 372, 282, 384, 18, Mainframe.Type(9f), Rose);
                customModelMenu = owner.Dropdown();
                customModelPicker = Make("", 372, 302, 292, delegate { customModelMenu.Show(customModelPicker, new Point(0, customModelPicker.Height)); });
                customModelPicker.Chevron = true;
                customRefresh = Make("Refresh", 672, 302, 84, delegate { owner.capri.FindBrain(); });

                noAiUse = Make("Use No AI", 372, 140, 188, delegate { owner.capri.SetNoAi(true); Sync(); });
                noAiUse.Accent = Hot;
                lunaUse = Make("Use Free GPT-6 Luna", 372, 140, 224, delegate { owner.capri.ConnectLuna(); Sync(); });
                lunaUse.Accent = Cyan;

                note = Caption("", 372, 354, 384, 52, Mainframe.Type(9f), Faint);
                doneButton = Make("Close", 656, 428, 100, delegate { Close(); });
                AcceptButton = cloudConnect;
                FormClosed += delegate { cloudKeyBox.Box.Clear(); customKeyBox.Box.Clear(); };
                if (zoom != 1f) { Grow(this, zoom); Scale(new SizeF(zoom, zoom)); }
                owner.Fit(this);
            }

            internal void SelectProvider(string id)
            {
                if (string.IsNullOrEmpty(id)) return;
                if (id == "new-custom" && selectedId != "new-custom")
                {
                    syncingSheet = true;
                    customNameBox.Box.Text = "";
                    customAddressBox.Box.Text = "";
                    customKeyBox.Box.Text = "";
                    syncingSheet = false;
                }
                selectedId = id;
                pendingCloudKind = null;
                lastCloudProblem = null;
                Sync();
            }

            internal void Fill()
            {
                selectedId = BrainProviders.ResolveSheetSelection(selectedId, owner.capri.BrainProviderId(), pendingCloudKind, selectedId == "new-custom", owner.capri.CustomEndpoints);
                Sync();
            }

            internal void Say(string text)
            {
                lastCloudProblem = string.IsNullOrEmpty(text) ? null : text;
                note.Text = text ?? "";
                UpdateSavedEnabled();
            }

            internal void CloudConnected()
            {
                pendingCloudKind = null;
                lastCloudProblem = null;
            }

            internal void TypeKey(string secret)
            {
                cloudKeyBox.Box.Text = secret ?? "";
            }

            internal void FillCustom(string name, string address, string secret)
            {
                syncingSheet = true;
                customNameBox.Box.Text = name ?? "";
                customAddressBox.Box.Text = address ?? "";
                customKeyBox.Box.Text = secret ?? "";
                syncingSheet = false;
                UpdateSavedEnabled();
            }

            internal void Type(string url, string secret)
            {
                SelectProvider("new-custom");
                FillCustom("", url, secret);
            }

            internal void Connect()
            {
                if (busy) return;
                busy = true;
                try
                {
                    lastCloudProblem = null;
                    string epId = BrainProviders.EndpointIdOf(selectedId);
                    string url = customAddressBox.Box.Text;
                    string secret = customKeyBox.Box.Text;
                    string label = customNameBox.Box.Text;
                    customKeyBox.Box.Clear();
                    if (epId != null)
                    {
                        string problem;
                        string savedId = owner.capri.SaveNamedEndpoint(epId, label, url, secret, out problem, false);
                        if (savedId == null) { Say(problem); return; }
                        owner.capri.UseEndpoint(savedId);
                        Sync();
                        return;
                    }
                    if (!string.IsNullOrEmpty(label.Trim()))
                    {
                        string problem;
                        string savedId = owner.capri.SaveNamedEndpoint(null, label, url, secret, out problem, false);
                        if (savedId == null) { Say(problem); return; }
                        selectedId = BrainProviders.EndpointProviderId(savedId);
                        owner.capri.UseEndpoint(savedId);
                        Sync();
                        return;
                    }
                    owner.capri.UseProvider(url, secret);
                }
                finally { busy = false; }
            }

            internal string Status { get { return note.Text; } }

            internal bool MaskedAndEmpty { get { return customKeyBox.Box.UseSystemPasswordChar && customKeyBox.Box.Text.Length == 0; } }

            internal bool SavedEnabled { get { return customUseSaved.Enabled; } }

            internal void Press(string button)
            {
                if (button == "Forget" && customRemove.Visible) { RemoveCustom(); return; }
                foreach (Control control in Controls)
                {
                    Key key = control as Key;
                    if (key != null && key.Visible && key.Text == button) { key.PerformClick(); return; }
                }
                throw new Exception("That brain sheet button was not found: " + button);
            }

            internal void Sync()
            {
                if (IsDisposed) return;
                syncingSheet = true;
                try
                {
                    ProviderEndpointEntry[] endpoints = owner.capri.CustomEndpoints;
                    string active = owner.capri.BrainProviderId();
                    selectedId = BrainProviders.ResolveSheetSelection(selectedId, active, pendingCloudKind, selectedId == "new-custom", endpoints);
                    RebuildRows(endpoints, active);

                    bool isLuna = selectedId == "luna";
                    bool isCloud = !isLuna && BrainProviders.ValidCloudKind(selectedId);
                    bool isDual = selectedId == "google" || selectedId == "openrouter";
                    bool isLocal = selectedId == "local";
                    bool isPlan = selectedId == "claude-plan" || selectedId == "chatgpt-plan";
                    string epId = BrainProviders.EndpointIdOf(selectedId);
                    bool isCustom = epId != null || selectedId == "new-custom";
                    bool isNoAi = selectedId == "no-ai";

                    ProviderEndpointEntry ep = null;
                    if (epId != null)
                    {
                        for (int i = 0; i < endpoints.Length; i++) if (endpoints[i] != null && endpoints[i].Id == epId) { ep = endpoints[i]; break; }
                    }
                    if (epId != null && ep == null) { selectedId = active ?? "local"; isCustom = false; isLocal = selectedId == "local"; }

                    BrainProviderSpec spec = BrainProviders.FindSpec(selectedId);
                    detailTitle.Text = ep != null ? ep.Name : isCustom ? "Custom provider" : (spec != null ? spec.Label : "Local");
                    int dualTier = isDual ? CurrentDualTier(selectedId) : (isCloud ? (Cloud.MediumKind(selectedId) ? 1 : 2) : 0);
                    detailBadge.Text = ep != null || isCustom ? "Your server" : isDual ? (dualTier == 2 ? "Paid" : "Free") : (spec != null ? spec.Badge : "Local");
                    detailSummary.Text = ep != null ? ep.Address : isCustom ? "OpenAI-compatible server or local endpoint." : (spec != null ? spec.Summary : "");

                    modeFree.Visible = modePaid.Visible = isDual;
                    modeFree.Accent = dualTier == 1 ? Cyan : Rose;
                    modePaid.Accent = dualTier == 2 ? Cyan : Rose;

                    cloudKeyLabel.Visible = cloudKeyBox.Visible = cloudConnect.Visible = cloudForget.Visible = cloudGetKey.Visible = cloudModelLabel.Visible = cloudModelPicker.Visible = cloudRefresh.Visible = isCloud;
                    if (isCloud)
                    {
                        cloudForget.Enabled = owner.capri.HasSavedCloudKey(selectedId);
                        cloudGetKey.Visible = spec != null && spec.SignupUrl != null;
                        cloudChoices = owner.capri.CloudModelChoices(selectedId, dualTier);
                        PopulateMenu(cloudModelMenu, cloudChoices, owner.capri.ActiveBrainModel);
                        cloudModelPicker.Text = owner.capri.ActiveBrainProviderMatch(selectedId) && !string.IsNullOrEmpty(owner.capri.ActiveBrainModel) ? owner.capri.ActiveBrainModel : "Connect to pick a model";
                        cloudModelPicker.Enabled = owner.capri.ActiveBrainProviderMatch(selectedId) && cloudChoices.Length > 0;
                        cloudRefresh.Enabled = owner.capri.ActiveBrainProviderMatch(selectedId);
                        note.Text = string.IsNullOrEmpty(lastCloudProblem) ? owner.capri.SavedCloudStatus(selectedId, dualTier) : lastCloudProblem;
                    }

                    localUse.Visible = localSetup.Visible = localModelLabel.Visible = localModelPicker.Visible = localRefresh.Visible = isLocal;
                    if (isLocal)
                    {
                        localModelPicker.Text = owner.capri.BrainProviderId() == "local" && !string.IsNullOrEmpty(owner.capri.ActiveBrainModel) ? owner.capri.ActiveBrainModel : "No local model active";
                    }

                    planUse.Visible = planStop.Visible = planModelLabel.Visible = planModelPicker.Visible = isPlan;
                    if (isPlan)
                    {
                        string planKind = selectedId == "chatgpt-plan" ? "codex" : "claudecode";
                        planUse.Text = "Use " + Plans.Plan(planKind);
                        planStop.Enabled = owner.capri.HasSavedPlan(planKind);
                        planChoices = owner.capri.PlanModelChoices(planKind);
                        PopulateMenu(planModelMenu, planChoices, owner.capri.ActiveBrainModel);
                        planModelPicker.Text = owner.capri.BrainProviderId() == selectedId && !string.IsNullOrEmpty(owner.capri.ActiveBrainModel) ? Plans.Shown(planKind, owner.capri.ActiveBrainModel, true) : "Select model after connecting";
                        planModelPicker.Enabled = owner.capri.BrainProviderId() == selectedId && planChoices.Length > 0;
                    }

                    customNameLabel.Visible = customNameBox.Visible = customAddressLabel.Visible = customAddressBox.Visible = customKeyLabel.Visible = customKeyBox.Visible = customSave.Visible = customSaveUse.Visible = customUseSaved.Visible = customRemove.Visible = customModelLabel.Visible = customModelPicker.Visible = customRefresh.Visible = isCustom;
                    if (isCustom)
                    {
                        if (ep != null)
                        {
                            customNameBox.Box.Text = ep.Name ?? "";
                            customAddressBox.Box.Text = ep.Address ?? "";
                            customKeyBox.Box.Clear();
                            string epSaved = !string.IsNullOrEmpty(ep.Key) ? "Address and key saved. Use saved to reconnect." : "Blank key means no key.";
                            note.Text = string.IsNullOrEmpty(lastCloudProblem) ? epSaved : lastCloudProblem;
                        }
                        else if (string.IsNullOrEmpty(customAddressBox.Box.Text))
                        {
                            bool legacyOnly = BrainProviders.EndpointIdOf(active) == null;
                            string legacyAddress = legacyOnly ? owner.capri.ProviderAddress : "";
                            bool legacyKeyed = legacyOnly && owner.capri.ProviderKeySaved;
                            customNameBox.Box.Text = "";
                            customAddressBox.Box.Text = legacyAddress;
                            customKeyBox.Box.Clear();
                            string epSaved = legacyKeyed ? "Address and key saved. Use saved to reconnect." : "Blank key means no key.";
                            note.Text = string.IsNullOrEmpty(lastCloudProblem) ? epSaved : lastCloudProblem;
                        }
                        customRemove.Enabled = ep != null || (BrainProviders.EndpointIdOf(active) == null && !string.IsNullOrEmpty(owner.capri.ProviderAddress));
                        customChoices = ep != null ? owner.capri.CustomModelChoices(selectedId) : new string[0];
                        PopulateMenu(customModelMenu, customChoices, owner.capri.ActiveBrainModel);
                        customModelPicker.Text = ep != null && owner.capri.BrainProviderId() == selectedId && !string.IsNullOrEmpty(owner.capri.ActiveBrainModel) ? owner.capri.ActiveBrainModel : "Connect to pick a model";
                        customModelPicker.Enabled = ep != null && owner.capri.BrainProviderId() == selectedId && customChoices.Length > 0;
                        customRefresh.Enabled = ep != null && owner.capri.BrainProviderId() == selectedId;
                        UpdateSavedEnabled();
                    }

                    noAiUse.Visible = isNoAi;
                    lunaUse.Visible = isLuna;
                    if (isLuna)
                    {
                        lunaUse.Text = active == "luna" ? "Reconnect GPT-6 Luna" : "Use Free GPT-6 Luna";
                        PointsShop shop = owner.capri.Points;
                        note.Text = string.IsNullOrEmpty(lastCloudProblem)
                            ? (shop != null ? "7-day free event \u00b7 " + shop.LunaChatsLeft + "/" + shop.LunaChatsMax + " replies and " + shop.LunaGlancesLeft + "/" + shop.LunaGlancesMax + " screen glances left today." : "Free GPT-6 Luna for 7 days. No API key needed.")
                            : lastCloudProblem;
                    }
                    AcceptButton = isCloud ? (IButtonControl)cloudConnect : isLuna ? (IButtonControl)lunaUse : isCustom ? (IButtonControl)customSaveUse : (IButtonControl)doneButton;
                }
                finally { syncingSheet = false; }
            }

            private void RebuildRows(ProviderEndpointEntry[] endpoints, string active)
            {
                System.Text.StringBuilder sig = new System.Text.StringBuilder();
                if (endpoints != null)
                {
                    for (int i = 0; i < endpoints.Length; i++) if (endpoints[i] != null) sig.Append(endpoints[i].Id).Append('|').Append(endpoints[i].Name).Append(';');
                }
                string nextSig = sig.ToString();
                if (nextSig != customSignature)
                {
                    customSignature = nextSig;
                    foreach (Rung old in rows) { listHost.Controls.Remove(old); old.Dispose(); }
                    rows.Clear();
                    rowIds.Clear();
                    for (int i = 0; i < BrainProviders.Catalog.Length; i++)
                    {
                        BrainProviderSpec spec = BrainProviders.Catalog[i];
                        if (spec.Id == "no-ai") continue;
                        AddProviderRow(spec.Id, spec.Label, spec.Badge);
                    }
                    if (endpoints != null)
                    {
                        for (int i = 0; i < endpoints.Length; i++)
                        {
                            ProviderEndpointEntry ep = endpoints[i];
                            if (ep != null) AddProviderRow(BrainProviders.EndpointProviderId(ep.Id), ep.Name, "Your server");
                        }
                    }
                    AddProviderRow("new-custom", "+ Custom provider", "Your server");
                    AddProviderRow("no-ai", "No AI", "No AI");
                }
                for (int i = 0; i < rows.Count; i++) rows[i].Checked = rowIds[i] == selectedId;
            }

            private void AddProviderRow(string id, string label, string hintText)
            {
                int index = rows.Count;
                float s = ScaleOf(this);
                Rung row = new Rung();
                row.AutoCheck = false;
                row.TabStop = true;
                row.Text = label;
                row.Hint = hintText;
                row.Font = Mainframe.Type(9f * s, true);
                row.HintFont = Mainframe.Type(8.5f * s);
                row.Bounds = new Rectangle(0, (int)(index * 26 * s), (int)(300 * s), (int)(24 * s));
                row.AccessibleName = label + ", " + hintText;
                row.Click += delegate { SelectProvider(id); };
                row.KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Down && index + 1 < rows.Count) { rows[index + 1].Focus(); SelectProvider(rowIds[index + 1]); e.Handled = true; }
                    else if (e.KeyCode == Keys.Up && index > 0) { rows[index - 1].Focus(); SelectProvider(rowIds[index - 1]); e.Handled = true; }
                    else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { SelectProvider(id); e.Handled = true; }
                };
                listHost.Controls.Add(row);
                rows.Add(row);
                rowIds.Add(id);
            }

            private int CurrentDualTier(string kind)
            {
                int overrideTier;
                int? explicitTier = dualModes.TryGetValue(kind, out overrideTier) ? (int?)overrideTier : null;
                return owner.capri.CloudDualTier(kind, explicitTier);
            }

            private void SetDualTier(int tier)
            {
                bool activeMatch = owner.capri.ActiveBrainProviderMatch(selectedId);
                int currentTier = CurrentDualTier(selectedId);
                bool hasPendingKey = !string.IsNullOrWhiteSpace(cloudKeyBox.Box.Text);
                dualModes[selectedId] = tier;
                if (BrainProviders.ShouldSwitchDualTier(owner.capri.HasSavedCloudKey(selectedId), activeMatch, currentTier, tier, hasPendingKey))
                    owner.capri.SelectCloudProvider(selectedId, tier);
                Sync();
            }

            private void ConnectCloud()
            {
                if (!BrainProviders.ValidCloudKind(selectedId)) return;
                lastCloudProblem = null;
                string typed = (cloudKeyBox.Box.Text ?? "").Trim();
                cloudKeyBox.Box.Text = "";
                int tier = (selectedId == "google" || selectedId == "openrouter") ? CurrentDualTier(selectedId) : (Cloud.MediumKind(selectedId) ? 1 : 2);
                if (typed.Length > 0)
                {
                    pendingCloudKind = selectedId;
                    owner.capri.ConnectCloudKey(typed, tier);
                    return;
                }
                if (owner.capri.HasSavedCloudKey(selectedId))
                {
                    pendingCloudKind = null;
                    owner.capri.SelectCloudProvider(selectedId, tier);
                    Sync();
                }
                else Say("Paste a brain API key first.");
            }

            private void ForgetCloud()
            {
                if (!BrainProviders.ValidCloudKind(selectedId)) return;
                lastCloudProblem = null;
                pendingCloudKind = null;
                cloudKeyBox.Box.Clear();
                owner.capri.ForgetCloudProvider(selectedId);
                Say("Forgot " + Cloud.CompanyOf(selectedId) + " key.");
                Sync();
            }

            private void OpenSignup()
            {
                owner.capri.OpenCloudSignup(selectedId);
            }

            private void ActivateSelectedPlan()
            {
                string kind = selectedId == "chatgpt-plan" ? "codex" : "claudecode";
                owner.capri.SelectPlan(kind);
                Sync();
            }

            private void ForgetSelectedPlan()
            {
                string kind = selectedId == "chatgpt-plan" ? "codex" : "claudecode";
                if (owner.capri.HasSavedPlan(kind))
                {
                    owner.capri.SelectPlan(kind);
                    owner.capri.ForgetText();
                    Sync();
                }
            }

            private void SaveCustomOnly()
            {
                if (busy) return;
                busy = true;
                try
                {
                    lastCloudProblem = null;
                    string problem;
                    string epId = BrainProviders.EndpointIdOf(selectedId);
                    string savedId = owner.capri.SaveNamedEndpoint(epId, customNameBox.Box.Text, customAddressBox.Box.Text, customKeyBox.Box.Text, out problem);
                    if (savedId == null) { Say(problem); return; }
                    customKeyBox.Box.Clear();
                    selectedId = BrainProviders.EndpointProviderId(savedId);
                    Say("Provider saved.");
                    Sync();
                }
                finally { busy = false; }
            }

            private void UseSavedCustom()
            {
                if (busy) return;
                busy = true;
                try
                {
                    lastCloudProblem = null;
                    customKeyBox.Box.Clear();
                    string epId = BrainProviders.EndpointIdOf(selectedId);
                    if (epId != null) owner.capri.UseEndpoint(epId);
                    else owner.capri.UseSavedProvider();
                }
                finally { busy = false; }
            }

            private void RemoveCustom()
            {
                if (busy) return;
                busy = true;
                try
                {
                    lastCloudProblem = null;
                    customKeyBox.Box.Clear();
                    string epId = BrainProviders.EndpointIdOf(selectedId);
                    if (epId != null)
                    {
                        if (owner.capri.RemoveNamedEndpoint(epId))
                        {
                            selectedId = null;
                            Say("Provider forgotten.");
                        }
                    }
                    else
                    {
                        customAddressBox.Box.Clear();
                        owner.capri.ForgetProvider();
                    }
                    Sync();
                }
                finally { busy = false; }
            }

            private void PopulateMenu(ContextMenuStrip menu, string[] items, string activeModel)
            {
                menu.Items.Clear();
                if (items == null) return;
                for (int i = 0; i < items.Length; i++)
                {
                    string model = items[i];
                    ToolStripMenuItem row = new ToolStripMenuItem(model, null, delegate { owner.capri.PickSheetModel(model); Sync(); });
                    row.Checked = model == activeModel;
                    menu.Items.Add(row);
                }
            }

            private void UpdateSavedEnabled()
            {
                if (customUseSaved == null) return;
                string kept = owner.capri.ProviderAddress;
                string typed = Brain.ServerAddress(customAddressBox.Box.Text);
                string epId = BrainProviders.EndpointIdOf(selectedId);
                bool hasNamed = epId != null && typed != null;
                customUseSaved.Enabled = (hasNamed || (kept.Length > 0 && kept == typed)) && customKeyBox.Box.Text.Length == 0;
            }

            internal string Crowded()
            {
                for (int first = 0; first < Controls.Count; first++)
                {
                    Control a = Controls[first];
                    if (!a.Visible) continue;
                    if (!ClientRectangle.Contains(a.Bounds)) return "a brain sheet row leaves the panel: " + (a.AccessibleName ?? a.Text);
                    for (int second = first + 1; second < Controls.Count; second++)
                    {
                        Control b = Controls[second];
                        if (b.Visible && a.Bounds.IntersectsWith(b.Bounds)) return "brain sheet rows overlap: " + (a.AccessibleName ?? a.Text) + " and " + (b.AccessibleName ?? b.Text);
                    }
                    if (a != listHost)
                    {
                        using (Bitmap paper = new Bitmap(1, 1))
                        using (Graphics graphics = Graphics.FromImage(paper))
                        {
                            string problem = CheckText(graphics, a, Point.Empty, null, a.Visible);
                            if (problem != null) return problem;
                        }
                    }
                }
                if (!cloudKeyBox.Box.UseSystemPasswordChar || !customKeyBox.Box.UseSystemPasswordChar) return "a brain sheet key box is visible";
                return null;
            }

            private Label Caption(string text, int x, int y, int width, int height, Font font, Color colour)
            {
                Label made = new Note { Text = text, Font = font, ForeColor = colour, BackColor = Ground, Bounds = new Rectangle(x, y, width, height) };
                Controls.Add(made);
                return made;
            }

            private Entry Input(int x, int y, int width, string cue, string name)
            {
                Entry made = new Entry { Bounds = new Rectangle(x, y, width, 26), Cue = cue };
                made.Box.AccessibleName = made.AccessibleName = name;
                Controls.Add(made);
                return made;
            }

            private Key Make(string text, int x, int y, int width, EventHandler click)
            {
                Key made = new Key { Text = text, Font = Mainframe.Type(9f, true), Bounds = new Rectangle(x, y, width, 28) };
                made.Click += click;
                Controls.Add(made);
                return made;
            }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                float s = ScaleOf(this);
                Rectangle area = Screen.FromControl(owner).WorkingArea;
                int x = owner.Left + (owner.Width - Width) / 2, y = owner.Top + (int)(48 * s);
                Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, x)), Math.Max(area.Top, Math.Min(area.Bottom - Height, y)));
            }

            protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Clip(this, ScaleOf(this)); Invalidate(true); }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(e.Graphics, this, ScaleOf(this));
                Edging(e.Graphics, this, ScaleOf(this));
            }

            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }

        // Extra request JSON for the brain she's on, merged into each request it sends.
        private sealed class ThinkingSheet : Form, LookWindow
        {
            private readonly Mainframe owner;
            private readonly Entry extra;
            private readonly Label note;
            internal readonly float Zoom;
            internal string Source;

            internal ThinkingSheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = "Extra request JSON";
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Mainframe.Type(9.5f);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                ClientSize = new Size(Wide, 356);
                Heading(this, "EXTRA REQUEST JSON >", new Point(24, 15), Display(14f), Rose, 0);
                Key close = Make("", 330, 20, 26, delegate { Close(); });
                close.Height = 22;
                close.Glyph = 2;
                close.AccessibleName = "Close";
                CancelButton = close;
                Caption("One JSON object, added to every request this brain sends. It replaces Capri's value for any name it shares, and isn't checked against the model.", 52, 54, Faint);
                extra = new Entry { Bounds = new Rectangle(28, 112, 328, 160) };
                extra.Box.Multiline = true;
                extra.Box.AcceptsReturn = true;
                extra.Box.ScrollBars = ScrollBars.Vertical;
                extra.Box.AccessibleName = extra.AccessibleName = "Extra request JSON";
                Controls.Add(extra);
                Key save = Make("Save", 28, 282, 160, delegate { Save(); });
                save.Accent = Cyan;
                save.Loud = true;
                Key clear = Make("Clear", 196, 282, 160, delegate { extra.Box.Clear(); Save(); });
                clear.Accent = Hot;
                note = Caption("", 316, 34, Faint);
                FormClosed += delegate { extra.Box.Clear(); };
                if (zoom != 1f) { Grow(this, zoom); Scale(new SizeF(zoom, zoom)); }
                owner.Fit(this);
            }

            internal void Fill()
            {
                Source = owner.capri.ThinkingSource;
                extra.Box.Text = owner.capri.ThinkingExtra ?? "";
                note.Text = "For " + Source.Substring(Source.IndexOf('|') + 1) + ".";
            }

            internal void Type(string text) { extra.Box.Text = text; }

            internal void Save()
            {
                string problem = owner.capri.SetThinkingExtra(extra.Box.Text);
                note.Text = problem ?? (extra.Box.Text.Trim().Length == 0 ? "Cleared." : "Saved.");
            }

            internal string Status { get { return note.Text; } }

            internal string Crowded()
            {
                for (int first = 0; first < Controls.Count; first++)
                {
                    Control a = Controls[first];
                    if (!ClientRectangle.Contains(a.Bounds)) return "an extra JSON row leaves the panel";
                    for (int second = first + 1; second < Controls.Count; second++)
                        if (a.Bounds.IntersectsWith(Controls[second].Bounds)) return "extra JSON rows overlap";
                }
                return null;
            }

            private Label Caption(string text, int y, int height, Color colour)
            {
                Label made = new Note { Text = text, ForeColor = colour, BackColor = Ground, Bounds = new Rectangle(28, y, 328, height) };
                Controls.Add(made);
                return made;
            }

            private Key Make(string text, int x, int y, int width, EventHandler click)
            {
                Key made = new Key { Text = text, Font = Mainframe.Type(9f, true), Bounds = new Rectangle(x, y, width, 28) };
                made.Click += click;
                Controls.Add(made);
                return made;
            }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                float s = ScaleOf(this);
                Rectangle area = Screen.FromControl(owner).WorkingArea;
                int x = owner.Left + (owner.Width - Width) / 2, y = owner.Top + (int)(48 * s);
                Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, x)), Math.Max(area.Top, Math.Min(area.Bottom - Height, y)));
            }

            protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Clip(this, ScaleOf(this)); Invalidate(true); }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(e.Graphics, this, ScaleOf(this));
                Edging(e.Graphics, this, ScaleOf(this));
            }

            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }

        // A voice model for CUSTOM LOCAL or CLOUD VOICE: a ready-made choice like Fish Audio, or their own server. Its address, an
        // optional model, voice and key, Test, and Use this server.
        private sealed class ServerSheet : Form, LookWindow
        {
            private readonly Mainframe owner;
            private readonly Label title;
            private readonly Label hint;
            private readonly Label from;
            private readonly Key service;
            private readonly ContextMenuStrip services;
            private readonly ContextMenuStrip voices;
            private readonly Label place;
            private readonly Entry url;
            private readonly Label modelName;
            private readonly Entry model;
            private readonly Label voiceName;
            private readonly Entry speaker;
            private readonly Label keyName;
            private readonly Entry key;
            private readonly Key forget;
            private readonly Key browse;
            private readonly Key test;
            private readonly Label note;
            private VoiceServer.Service picked = VoiceServer.Services[0];
            // The server their saved key belongs to, and its last characters. The key only shows as kept for that server.
            private string savedUrl;
            private string savedApi;
            private string savedTail;
            private bool addressShown = true;
            internal readonly float Zoom;

            internal ServerSheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = VoiceServer.Menu;
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Mainframe.Type(9.5f);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                ClientSize = new Size(Wide, 420);
                title = Heading(this, "", new Point(24, 15), Display(15f), Rose, 0);
                Key shut = Make("", 330, 20, 26, 22, delegate { Close(); });
                shut.Glyph = 2;
                shut.AccessibleName = "Close";
                hint = Caption("", 28, 52, Look.Mono(8.5f, FontStyle.Regular, GraphicsUnit.Point), Faint);
                from = Caption("Voice from", 28, 112, Font, Rose);
                services = owner.Dropdown();
                service = Make(picked.Name, 28, 132, 328, 28, delegate { services.Show(service, new Point(0, service.Height)); });
                service.Chevron = true;
                service.AccessibleName = "Voice from";
                place = Caption("Address", 28, 168, Font, Rose);
                url = Input(28, 188, 328, VoiceServer.Address, "Voice server address, or a voice model's folder");
                url.Box.TextChanged += delegate { Kept(); };
                modelName = Caption("Model", 28, 224, Font, Rose);
                model = Input(28, 244, 160, "Optional", "Model name, optional");
                voiceName = Caption("Voice", 196, 224, Font, Rose);
                speaker = Input(196, 244, 160, "Optional", "Voice name or ID, optional");
                // Fish Audio's cloud lists their own voices under the Voice box's arrow. A model file's arrow picks a clip for Pocket TTS.
                voices = owner.Dropdown();
                speaker.Drop += delegate { if (picked.Api == VoiceServer.Files) PickClip(); else ListVoices(); };
                keyName = Caption("Key", 28, 280, Font, Rose);
                key = Input(28, 300, 244, "Optional", "Key. It goes only to this server, as a Bearer key");
                key.Box.UseSystemPasswordChar = true;
                forget = Make("Forget", 280, 300, 76, 28, delegate { owner.capri.ForgetServerKey(savedUrl, savedApi); savedTail = null; Kept(); Say("Key forgotten.", false); });
                forget.Accent = Hot;
                // A model file has no key; Browse takes its place.
                browse = Make("Browse...", 28, 300, 150, 28, delegate { Browse(); });
                browse.Visible = false;
                test = Make("Test", 28, 344, 84, 28, delegate { Try(); });
                Key use = Make("Use this server", 120, 344, 150, 28, delegate { Use(); });
                use.Accent = Cyan;
                use.Loud = true;
                AcceptButton = use;
                CancelButton = Make("Cancel", 278, 344, 78, 28, delegate { Close(); });
                note = Caption("", 28, 384, Look.Mono(8.5f, FontStyle.Regular, GraphicsUnit.Point), Faint);
                // Her Mainframe size: every font, then every place and size, before Windows scales it to the screen.
                if (zoom != 1f)
                {
                    Grow(this, zoom);
                    Scale(new SizeF(zoom, zoom));
                }
                owner.Fit(this);
                // Voice from's and Voice's menus grow and shrink with the panel when it moves to another screen.
                ((Rescaler)Tag).Follow(services, voices);
            }

            // CUSTOM LOCAL's choices or CLOUD VOICE's, with what they set up for that row, or else the service asked for ready to go.
            // A saved key shows only its last four characters.
            internal void Fill(bool cloud, string wanted)
            {
                string api, address, name, voice, tail;
                bool saved = owner.capri.SavedServer(cloud, out api, out address, out name, out voice, out tail);
                Text = cloud ? "Cloud voice" : "Custom local voice";
                title.Text = (cloud ? "CLOUD VOICE" : "CUSTOM LOCAL") + " >";
                ShowAddress(!cloud);
                for (int i = services.Items.Count - 1; i >= 0; i--) services.Items[i].Dispose();
                foreach (VoiceServer.Service choice in VoiceServer.Services)
                {
                    VoiceServer.Service each = choice;
                    if (Cloudy(each) == cloud) services.Items.Add(Choice(each.Name, false, delegate { Pick(each, true); }));
                }
                savedUrl = saved ? address : null;
                savedApi = api;
                savedTail = tail;
                key.Box.Text = "";
                if (saved && (wanted == null || api == wanted))
                {
                    url.Box.Text = address ?? "";
                    model.Box.Text = name ?? "";
                    speaker.Box.Text = voice ?? "";
                    Pick(VoiceServer.Find(api, address), false);
                }
                else Pick(First(cloud, wanted), true);
                Say("", false);
            }

            private static bool Cloudy(VoiceServer.Service choice) { return choice.Url != null && VoiceServer.InCloud(choice.Url, choice.Api); }

            // Fish Audio's and OpenAI's own servers never change address, so CLOUD VOICE hides the Address row and moves the rest
            // up into its place (Lachy, 29 Oct). The address is still filled in underneath. The row is 56 px at 96 DPI, scaled
            // like the boxes in it.
            private void ShowAddress(bool shown)
            {
                if (shown == addressShown) return;
                addressShown = shown;
                int step = (int)Math.Round(56f * url.Height / 28) * (shown ? 1 : -1);
                place.Visible = url.Visible = shown;
                foreach (Control control in Controls) if (control != place && control != url && control.Top >= place.Top) control.Top += step;
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + step);
            }

            // A hint longer than its four lines, like Fish Audio's with its consent line, moves Voice from and the rows under it
            // down, keeping the gap a four-line hint leaves, instead of running under them, and a shorter one brings them back up.
            // Hints only wrap once OnLoad has set their width, so before that it changes nothing.
            private void FitHint()
            {
                int top = Math.Max(hint.Top + (int)Math.Round(64f * url.Height / 28), hint.Bottom + (int)Math.Round(8f * url.Height / 28));
                int line = from.Top, step = top - line;
                if (step == 0) return;
                foreach (Control control in Controls) if (control.Top >= line) control.Top += step;
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + step);
            }

            internal ContextMenuStrip[] Menus { get { return new[] { services, voices }; } }

            internal bool ScaledToScreen
            {
                get
                {
                    if (Math.Abs(service.Width - 328 * ScaleOf(this)) > 1 || Math.Abs(service.Height - 28 * ScaleOf(this)) > 1) return false;
                    foreach (Entry entry in new[] { url, model, speaker })
                        if (Math.Abs(entry.Box.Top - (entry.Height - entry.Box.Height) / 2) > 1 || entry.Box.Right > entry.Width) return false;
                    return true;
                }
            }

            // For the smoke test: "fits", or the first two shown controls that cross.
            internal string HintPlace
            {
                get
                {
                    for (int i = 0; i < Controls.Count; i++)
                    {
                        Control a = Controls[i];
                        if (!a.Visible || (a is Label && a.Text.Length == 0)) continue;
                        for (int j = i + 1; j < Controls.Count; j++)
                        {
                            Control b = Controls[j];
                            if (!b.Visible || (b is Label && b.Text.Length == 0)) continue;
                            if (a.Bounds.IntersectsWith(b.Bounds)) return "overlap: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " / " + (b.Text.Length > 0 ? b.Text : b.AccessibleName);
                        }
                    }
                    return "fits: hint " + hint.Top + " to " + hint.Bottom + ", Voice from at " + from.Top + ", its box at " + service.Top;
                }
            }

            // The row's first choice, or in the cloud the one with that API.
            private static VoiceServer.Service First(bool cloud, string wanted)
            {
                foreach (VoiceServer.Service choice in VoiceServer.Services)
                    if (Cloudy(choice) == cloud && (wanted == null || choice.Api == wanted)) return choice;
                return VoiceServer.Services[0];
            }

            // A ready-made choice fills in its address, model and voice. The last one, any server, keeps what's typed. A model file
            // asks for its folder, a Kokoro model's language and a speaker number instead, and has no key.
            private void Pick(VoiceServer.Service choice, bool fill)
            {
                bool file = choice.Api == VoiceServer.Files;
                // A key typed for one service never goes to the next one they pick.
                bool dropped = choice != picked && key.Box.Text.Trim().Length > 0;
                if (choice != picked) key.Box.Text = "";
                picked = choice;
                service.Text = choice.Name;
                hint.Text = choice.Hint;
                FitHint();
                place.Text = file ? "Model folder" : "Address";
                url.Cue = file ? "Browse to a voice model" : VoiceServer.Address;
                modelName.Text = file ? "Language" : "Model";
                model.Cue = file ? "Kokoro only, like es" : "Optional";
                voiceName.Text = file ? "Speaker or clip" : "Voice";
                keyName.Visible = key.Visible = !file;
                browse.Visible = file;
                speaker.Cue = choice.VoiceCue;
                speaker.Chevron = file || (choice.Api == VoiceServer.Fish && choice.Url == VoiceServer.FishCloud);
                if (fill && choice.Url != null)
                {
                    url.Box.Text = choice.Url;
                    model.Box.Text = choice.Model;
                    speaker.Box.Text = choice.Speaker;
                }
                foreach (ToolStripItem item in services.Items) ((ToolStripMenuItem)item).Checked = item.Text == choice.Name;
                Kept();
                Say(!dropped ? "" : file ? "Key cleared: a model file needs none." : "Key cleared: paste the key for " + choice.Name + ".", false);
            }

            internal void Choose(string name)
            {
                foreach (ToolStripItem item in services.Items) if (item.Text == name) { item.PerformClick(); return; }
                throw new InvalidOperationException("The voice model panel has no " + name + " to pick: disposed " + IsDisposed + ", visible " + Visible + ", choices " + Choices + ".");
            }

            // Their own Fish Audio voices, listed with the key they typed or the one saved, to pick from.
            private void ListVoices()
            {
                Say("Getting your Fish Audio voices...", false);
                owner.capri.FishVoices(url.Box.Text, key.Box.Text, delegate(List<KeyValuePair<string, string>> found, string problem)
                {
                    if (IsDisposed) return;
                    if (problem != null) { Say(problem, true); return; }
                    voices.Items.Clear();
                    foreach (KeyValuePair<string, string> each in found)
                    {
                        string id = each.Key;
                        voices.Items.Add(Choice(each.Value, VoiceServer.FishVoice(speaker.Box.Text) == id, delegate { speaker.Box.Text = id; }));
                    }
                    if (voices.Items.Count > 0) voices.Items.Add(new ToolStripSeparator());
                    voices.Items.Add(Choice(NewFishVoice, false, delegate { MakeVoice(); }));
                    Say("", false);
                    voices.Show(speaker, new Point(0, speaker.Height));
                });
            }

            internal const string NewFishVoice = "New voice from a clip...";

            private void MakeVoice()
            {
                using (OpenFileDialog dialog = new OpenFileDialog())
                {
                    dialog.Title = "Pick 10 to 30 seconds of a voice you have the rights and consent to use";
                    dialog.Filter = "Voice clips (*.wav;*.mp3;*.m4a;*.flac)|*.wav;*.mp3;*.m4a;*.flac|All files (*.*)|*.*";
                    if (dialog.ShowDialog(this) == DialogResult.OK) MakeVoice(dialog.FileName);
                }
            }

            // A new private Fish Audio voice from the clip; its ID goes in the Voice box.
            internal void MakeVoice(string clip)
            {
                Say("Making your Fish Audio voice...", false);
                owner.capri.MakeFishVoice(url.Box.Text, key.Box.Text, clip, delegate(string id, string problem)
                {
                    if (IsDisposed) return;
                    if (problem != null) { Say(problem, true); return; }
                    speaker.Box.Text = id;
                    Say("Made your Fish Audio voice. Press Test to hear it.", false);
                });
            }

            // Their Fish Audio voices' names in its Voice menu, for the smoke test.
            internal string Voices
            {
                get
                {
                    List<string> names = new List<string>();
                    foreach (ToolStripItem item in voices.Items) names.Add(item is ToolStripMenuItem ? item.Text + (((ToolStripMenuItem)item).Checked ? " (picked)" : "") : "-");
                    return string.Join(", ", names.ToArray());
                }
            }

            internal void PickVoice(string name)
            {
                foreach (ToolStripItem item in voices.Items) if (item.Text == name) { item.PerformClick(); return; }
                throw new InvalidOperationException("Fish Audio's voice menu has no " + name + ".");
            }

            internal void DropVoices() { ListVoices(); }

            // The clip whose voice a Pocket TTS model copies.
            private void PickClip()
            {
                using (OpenFileDialog dialog = new OpenFileDialog())
                {
                    dialog.Title = "Pick a clip of a voice you have the rights and consent to use";
                    dialog.Filter = "Voice clips (*.wav;*.mp3;*.m4a;*.flac)|*.wav;*.mp3;*.m4a;*.flac|All files (*.*)|*.*";
                    if (dialog.ShowDialog(this) == DialogResult.OK) TakeClip(dialog.FileName);
                }
            }

            internal void TakeClip(string clip)
            {
                speaker.Box.Text = clip;
                Say("Pocket TTS models copy this clip's voice. Press Test to hear it.", false);
            }

            private void Browse()
            {
                using (OpenFileDialog dialog = new OpenFileDialog())
                {
                    dialog.Title = "Pick a voice model: its .tar.bz2, or the .onnx in its folder";
                    dialog.Filter = "Voice models (*.tar.bz2;*.zip;*.onnx)|*.tar.bz2;*.zip;*.onnx|All files (*.*)|*.*";
                    if (dialog.ShowDialog(this) == DialogResult.OK) Take(dialog.FileName);
                }
            }

            // An .onnx is used where it is. An archive is unpacked into her models folder first, off the UI thread.
            internal void Take(string path)
            {
                if (path.EndsWith(".onnx", StringComparison.OrdinalIgnoreCase))
                {
                    url.Box.Text = System.IO.Path.GetDirectoryName(path);
                    Say(ModelFile.Kind(url.Box.Text) == null ? ModelFile.Missing : "", ModelFile.Kind(url.Box.Text) == null);
                    return;
                }
                browse.Enabled = false;
                Say("Unpacking " + System.IO.Path.GetFileName(path) + "...", false);
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    string folder = null, problem = null;
                    try { folder = ModelFile.Unpack(path); }
                    catch (VoiceException error) { problem = error.Message; }
                    catch (Exception error) { problem = Voice.Short("Couldn't unpack that: " + error.Message); }
                    try
                    {
                        BeginInvoke(new MethodInvoker(delegate
                        {
                            browse.Enabled = true;
                            if (folder != null) url.Box.Text = folder;
                            Say(folder != null ? "Unpacked. Press Test to hear it." : problem, folder == null);
                        }));
                    }
                    catch (InvalidOperationException) { }
                });
            }

            private void Kept()
            {
                bool kept = savedTail != null && savedUrl != null && VoiceServer.Same(savedUrl, savedApi, url.Box.Text, picked.Api);
                key.Cue = kept ? "Key saved, ends " + savedTail : picked.KeyCue;
                forget.Visible = kept;
            }

            private void Say(string text, bool problem)
            {
                note.Text = text;
                note.ForeColor = problem ? Hot : Faint;
            }

            private void Try()
            {
                test.Enabled = false;
                Say("Asking your server...", false);
                owner.capri.TestVoiceServer(url.Box.Text, model.Box.Text, speaker.Box.Text, key.Box.Text, picked.Api, delegate(string said, bool problem)
                {
                    if (IsDisposed) return;
                    test.Enabled = true;
                    Say(said, problem);
                });
            }

            private void Use()
            {
                owner.wantEleven = false;
                owner.wantCloud = null;
                owner.capri.UseVoiceServer(url.Box.Text, model.Box.Text, speaker.Box.Text, key.Box.Text, picked.Api);
                Close();
            }

            internal string Showing { get { return picked.Name + " | " + url.Box.Text + " | " + model.Box.Text + " | " + speaker.Box.Text + " | " + key.Cue + " | " + (forget.Visible ? "Forget" : "-") + " | " + note.Text; } }

            internal string Fields { get { return (addressShown ? place.Text : "no address") + " | " + modelName.Text + " | " + voiceName.Text + " | " + (key.Visible ? "Key" : "no key") + " | " + (browse.Visible ? browse.Text : "-"); } }

            // Its title and the choices in its Voice from menu, for the smoke test.
            internal string Choices
            {
                get
                {
                    List<string> names = new List<string>();
                    foreach (ToolStripItem item in services.Items) names.Add(item.Text);
                    return title.Text + " | " + string.Join(", ", names.ToArray());
                }
            }

            internal void Type(string address, string name, string voice, string secret)
            {
                url.Box.Text = address;
                model.Box.Text = name;
                speaker.Box.Text = voice;
                key.Box.Text = secret;
            }

            // Clicks a button as they would, even while the Mainframe is minimized.
            internal void Press(string button)
            {
                foreach (Control control in Controls)
                    if (control is Key && control.Text == button && control.Visible && control.Enabled) { typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(control, new object[] { EventArgs.Empty }); return; }
                throw new InvalidOperationException("The voice server panel has no " + button + " button to press: disposed " + IsDisposed + ", visible " + Visible + ", enabled " + Enabled + ", saved key " + (savedTail != null) + ", choices " + Choices + ".");
            }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                url.Box.Focus();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    services.Dispose();
                    voices.Dispose();
                }
                base.Dispose(disposing);
            }

            // Wrapped notes and a spot over the Mainframe, once Windows has scaled the panel to the screen.
            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                float s = ScaleOf(this);
                foreach (Control control in Controls) if (control is Label) control.MaximumSize = new Size((int)Math.Round(328 * s), 0);
                FitHint();
                Rectangle area = Screen.FromControl(owner).WorkingArea;
                int x = owner.Left + (owner.Width - Width) / 2, y = owner.Top + (int)(48 * s);
                Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, x)), Math.Max(area.Top, Math.Min(area.Bottom - Height, y)));
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                float s = ScaleOf(this);
                Clip(this, s);
                Invalidate(true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(graphics, this, s);
                Edging(graphics, this, s);
            }

            // Dragged by any spot that isn't a control, like the Mainframe.
            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }

            private Label Caption(string text, int x, int y, Font font, Color colour)
            {
                Label label = new Note();
                label.Text = text;
                label.Font = font;
                label.ForeColor = colour;
                label.BackColor = Ground;
                label.AutoSize = true;
                label.Location = new Point(x, y);
                Controls.Add(label);
                return label;
            }

            private Entry Input(int x, int y, int width, string cue, string name)
            {
                Entry entry = new Entry();
                entry.Bounds = new Rectangle(x, y, width, 28);
                entry.Cue = cue;
                entry.Box.AccessibleName = name;
                Controls.Add(entry);
                return entry;
            }

            private Key Make(string text, int x, int y, int width, int height, EventHandler click)
            {
                Key made = new Key();
                made.Text = text;
                made.Font = Mainframe.Type(9f, true);
                made.Bounds = new Rectangle(x, y, width, height);
                made.Click += click;
                Controls.Add(made);
                return made;
            }
        }

        // Her SECURITY window, in Settings' look (Lachy, 29 Oct): a slider of four presets, Lockdown, Guarded, Trusted and
        // Blackwall, that sets the toggles under it, and a toggle with a plain line for each kind of thing she does on their PC.
        // Flipping one makes it Custom, and a click on the slider puts the preset under its knob back. Her hands' toggles are on
        // the left, with Use her cursor under her mouse and keyboard and HER MEMORY's under that, and her jobs' and friends' on the
        // right. Toggle 11, once "Hey Capri", has no row. It opens from Settings > HABITS, where Blackwall mode was. Zoom is 1
        // except in the smoke test, which draws it at 150% and 200% too.
        private sealed class SecuritySheet : Form, LookWindow, Tinted
        {
            internal const int Wide = 900, Tall = 590, Column = 410;
            internal readonly float Zoom;
            private readonly Mainframe owner;
            private readonly Slider presets;
            public void Recolour(Func<Color, Color> swap) { if (Security.Preset == Security.Blackwall) presets.Ink = BlackwallInk; }
            private readonly Readout presetName;
            private readonly Label presetLine;
            private readonly Toggle[] toggles = new Toggle[Security.Count];
            private readonly Toggle cursorRow;
            private bool syncing;

            internal SecuritySheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = "Security";
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Type(9f * zoom);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                KeyPreview = true;
                ClientSize = new Size(Z(Wide), Z(Tall));
                Font small = Look.Mono(8.5f * zoom, FontStyle.Regular, GraphicsUnit.Point);
                Heading(this, "SECURITY >", new Point(Z(24), Z(15)), Display(15f * zoom), Rose, 0);
                Key shut = new Key();
                shut.Bounds = Box(Wide - 54, 20, 26, 22);
                shut.Glyph = 2;
                shut.AccessibleName = "Close";
                shut.Click += delegate { Close(); };
                Controls.Add(shut);
                Caption("What she does on your PC without asking. With a toggle off she asks first, and does it when you say yes.", 28, 52, small, Faint);
                Caption("Preset", 28, 82, Type(9.5f * zoom), Rose);
                presets = new Slider(new[] { Security.Presets[0], Security.Presets[1], Security.Presets[2], Security.Presets[3] });
                presets.Font = Type(12f * zoom, true);
                presets.Bounds = Box(120, 70, 340, 36);
                presets.AccessibleName = "Security preset: Lockdown, Guarded, Trusted or Blackwall";
                presets.Changed += delegate { if (!syncing) Security.Pick(presets.Value); };
                presets.MouseUp += delegate { if (!syncing && Security.Preset == Security.Custom) Security.Pick(presets.Value); };
                Controls.Add(presets);
                presetName = new Readout(presets);
                presetLine = Caption("", 28, 110, small, Faint);
                Font head = Type(10f * zoom, true);
                Heading(this, "HER HANDS >", new Point(Z(28), Z(144)), head, White, Column + 14);
                Heading(this, "HER JOBS >", new Point(Z(52 + Column), Z(144)), head, White, Column + 14);
                Heading(this, "LISTENING >", new Point(Z(52 + Column), Z(362)), head, White, Column + 14);
                Heading(this, "HER MEMORY >", new Point(Z(28), Z(482)), head, White, Column + 14);
                Heading(this, "HER MODS >", new Point(Z(52 + Column), Z(452)), head, White, Column + 14);
                for (int i = 0; i < Security.Count; i++)
                {
                    if (i == Security.Wake) continue;
                    int x = i <= Security.Mouse || i == Security.Personal ? 28 : 52 + Column;
                    int y = i == Security.ModTools ? 476 : i == Security.Personal ? 506 : i <= Security.Mouse ? 168 + 46 * i : i < Security.Wake ? 168 + 46 * (i - Security.Sends) : 386 + 46 * (i - Security.Friends);
                    int toggle = i;
                    Toggle box = new Toggle();
                    box.Text = Security.Names[i];
                    box.Font = Font;
                    box.Switch = 96;
                    box.Bounds = Box(x, y, Column, 22);
                    box.AccessibleName = Security.Names[i] + ". " + Security.Lines[i];
                    box.CheckedChanged += delegate { if (!syncing) Security.Set(toggle, toggles[toggle].Checked); };
                    Controls.Add(box);
                    toggles[i] = box;
                    Caption(Security.Lines[i], x, y + 24, small, Faint);
                }
                cursorRow = new Toggle();
                cursorRow.Text = "Use her cursor";
                cursorRow.Font = Font;
                cursorRow.Switch = 96;
                cursorRow.Bounds = Box(28, 444, Column, 22);
                cursorRow.AccessibleName = "Use her cursor. She uses her visible pointer for YouTube searches, Apple Music, Deezer, YouTube Music and Spotify's volume slider; off, she uses quick tools instead";
                cursorRow.CheckedChanged += delegate { if (!syncing) owner.capri.ToggleCursor(); };
                Controls.Add(cursorRow);
                owner.Fit(this);
                Sync();
            }

            private int Z(int value) { return (int)Math.Round(value * Zoom); }

            private Rectangle Box(int x, int y, int width, int height) { return new Rectangle(Z(x), Z(y), Z(width), Z(height)); }

            private Label Caption(string text, int x, int y, Font font, Color colour)
            {
                Label label = new Note();
                label.Text = text;
                label.Font = font;
                label.ForeColor = colour;
                label.BackColor = Ground;
                label.AutoSize = true;
                label.Location = new Point(Z(x), Z(y));
                Controls.Add(label);
                return label;
            }

            // The toggles and preset as they are now. Custom leaves the knob on the nearest preset.
            internal void Sync()
            {
                syncing = true;
                int preset = Security.Preset;
                presets.Value = preset == Security.Custom ? Nearest() : preset;
                presetName.Text = Security.Presets[preset];
                presetName.ForeColor = preset == Security.Custom ? Neon.Amber : Cyan;
                presetLine.Text = Security.PresetLine(preset);
                presets.Torn = preset == Security.Blackwall;
                presets.Storm = preset == Security.Blackwall && owner.capri.Moves;
                presets.Ink = preset == Security.Blackwall ? BlackwallInk : Color.Empty;
                for (int i = 0; i < Security.Count; i++) if (toggles[i] != null) toggles[i].Checked = Security.On(i);
                cursorRow.Checked = owner.capri.UsesCursor;
                syncing = false;
            }

            // The preset fewest toggles away from theirs.
            private static int Nearest()
            {
                int bits = Security.Mask, best = Security.Trusted, fewest = int.MaxValue;
                for (int preset = 0; preset < Security.Custom; preset++)
                {
                    int apart = 0, differ = bits ^ Security.MaskOf(preset);
                    for (int i = 0; i < Security.Count; i++) if ((differ & (1 << i)) != 0) apart++;
                    if (apart < fewest) { fewest = apart; best = preset; }
                }
                return best;
            }

            // The preset, where the knob is, each toggle as 1 or 0 and the preset's line, for the smoke test.
            internal string Showing
            {
                get
                {
                    System.Text.StringBuilder bits = new System.Text.StringBuilder();
                    foreach (Toggle box in toggles) if (box != null) bits.Append(box.Checked ? '1' : '0');
                    return presetName.Text + " | " + Security.Presets[presets.Value] + " | " + bits + " | " + presetLine.Text + " | " + (cursorRow.Checked ? "cursor" : "-");
                }
            }

            // A click on a toggle, the slider dragged to a preset and a click on the slider, as they'd do them.
            internal void Flip(int toggle) { if (toggle < 0) cursorRow.Checked = !cursorRow.Checked; else toggles[toggle].Checked = !toggles[toggle].Checked; }

            internal void Slide(int preset) { presets.Slide(preset); }

            internal void Tap(int preset)
            {
                presets.Slide(preset);
                typeof(Control).GetMethod("OnMouseUp", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(presets, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0) });
            }

            // Anything that overlaps, pokes out of the window or doesn't fit its own text, or null.
            internal string Crowded()
            {
                float s = ScaleOf(this);
                // A small desktop clamps the window, so check the size it was drawn for.
                Rectangle area = new Rectangle(0, 0, Math.Max(ClientSize.Width, (int)Math.Round(Wide * s)), Math.Max(ClientSize.Height, (int)Math.Round(Tall * s)));
                for (int i = 0; i < Controls.Count; i++)
                {
                    Control a = Controls[i];
                    if (!a.Visible || (a is Label && a.Text.Length == 0)) continue;
                    if (!area.Contains(a.Bounds) || a.Right > area.Right - (int)(16 * s)) return "pokes out: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " " + a.Bounds + " in " + ClientSize;
                    Toggle box = a as Toggle;
                    if (box != null && TextRenderer.MeasureText(box.Text, box.Font).Width > box.NameRoom) return "doesn't fit: " + box.Text + " " + TextRenderer.MeasureText(box.Text, box.Font).Width + " in " + box.NameRoom;
                    for (int j = i + 1; j < Controls.Count; j++)
                    {
                        Control b = Controls[j];
                        if (!b.Visible || (b is Label && b.Text.Length == 0)) continue;
                        if (a.Bounds.IntersectsWith(b.Bounds)) return "overlap: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " / " + (b.Text.Length > 0 ? b.Text : b.AccessibleName);
                    }
                }
                return null;
            }

            internal void Picture(string path)
            {
                using (Bitmap shot = new Bitmap(Width, Height))
                {
                    DrawToBitmap(shot, new Rectangle(Point.Empty, Size));
                    shot.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }

            // Over the Mainframe, like their voice server's panel, and on the screen.
            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                Rectangle area = Screen.FromControl(owner).WorkingArea;
                int x = owner.Left + (owner.Width - Width) / 2, y = owner.Top + (int)(48 * ScaleOf(this));
                Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, x)), Math.Max(area.Top, Math.Min(area.Bottom - Height, y)));
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                float s = ScaleOf(this);
                Clip(this, s);
                Invalidate(true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(graphics, this, s);
                Edging(graphics, this, s);
            }

            // Esc closes it.
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); return; }
                base.OnKeyDown(e);
            }

            // Dragged by any spot that isn't a control, like the Mainframe.
            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }

        // Her EXTRAS window, in SECURITY's look, over the Mainframe on a new install's first launch (Lachy, 31 Oct: so many cool
        // ones were off with nothing pointing at them). Each costs something or uses the mic, so they start off and it's their
        // pick, and all four are in Settings too.
        private sealed class ExtrasSheet : Form, LookWindow
        {
            internal const int Wide = 600, Tall = 366;
            internal readonly float Zoom;
            private readonly Mainframe owner;
            private readonly Toggle[] toggles = new Toggle[4];
            private bool syncing;

            internal ExtrasSheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = "Extras";
                Icon = owner.Icon;
                ShowInTaskbar = false;
                // She's always on top, and on a new install she arrives in the middle of the screen, right where this opens.
                TopMost = true;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Type(9f * zoom);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                KeyPreview = true;
                ClientSize = new Size(Z(Wide), Z(Tall));
                Font small = Look.Mono(8.5f * zoom, FontStyle.Regular, GraphicsUnit.Point);
                Heading(this, "EXTRAS >", new Point(Z(24), Z(15)), Display(15f * zoom), Rose, 0);
                Key shut = new Key();
                shut.Bounds = Box(Wide - 54, 20, 26, 22);
                shut.Glyph = 2;
                shut.AccessibleName = "Close";
                shut.Click += delegate { Close(); };
                Controls.Add(shut);
                Caption("These start off. Turn on what you want. They're all in Settings too.", 28, 52, small, Faint);
                Extra(0, "Watch my screen", "She glances at your screen and comments. Costs a little on a paid brain.", small, delegate { owner.capri.ToggleWatch(); });
                Extra(1, "Comment on my games", "She talks about your game as you play. Costs a little on a paid brain.", small, delegate { owner.capri.SetCommentPace(toggles[1].Checked ? 2 : 0); owner.Sync(); });
                Extra(2, "Clip my games", "Keeps the last two minutes of your game in memory. Say clip that to save it.", small, delegate { owner.capri.ToggleClips(); });
                Extra(3, "Listen for Capri", "She keeps listening. Say her name, then just talk.", small, delegate { owner.capri.ToggleListenCapri(); });
                Key done = new Key();
                done.Text = "Done";
                done.Font = Type(9f * zoom, true);
                done.Accent = Cyan;
                done.Loud = true;
                done.Bounds = Box(Wide - 128, Tall - 44, 100, 26);
                done.Click += delegate { Close(); };
                Controls.Add(done);
                owner.Fit(this);
                Sync();
            }

            private void Extra(int row, string name, string line, Font small, Action changed)
            {
                int y = 84 + 58 * row;
                Toggle box = new Toggle();
                box.Text = name;
                box.Font = Font;
                box.Switch = 96;
                box.Bounds = Box(28, y, Wide - 56, 22);
                box.AccessibleName = name + ". " + line;
                box.CheckedChanged += delegate { if (!syncing) changed(); };
                Controls.Add(box);
                toggles[row] = box;
                Caption(line, 28, y + 24, small, Faint);
            }

            private int Z(int value) { return (int)Math.Round(value * Zoom); }

            private Rectangle Box(int x, int y, int width, int height) { return new Rectangle(Z(x), Z(y), Z(width), Z(height)); }

            private void Caption(string text, int x, int y, Font font, Color colour)
            {
                Label label = new Note();
                label.Text = text;
                label.Font = font;
                label.ForeColor = colour;
                label.BackColor = Ground;
                label.AutoSize = true;
                label.Location = new Point(Z(x), Z(y));
                Controls.Add(label);
            }

            internal void Sync()
            {
                syncing = true;
                toggles[0].Checked = owner.capri.Watching;
                toggles[1].Checked = owner.capri.CommentPace == Commentary.Chatty;
                toggles[2].Checked = owner.capri.ClipsOn;
                toggles[3].Checked = owner.capri.ListenCapriOn;
                syncing = false;
            }

            // Each toggle as 1 or 0, and a click on one as they'd do it, for the smoke test.
            internal string Showing
            {
                get
                {
                    System.Text.StringBuilder bits = new System.Text.StringBuilder();
                    foreach (Toggle box in toggles) bits.Append(box.Checked ? '1' : '0');
                    return bits.ToString();
                }
            }

            internal void Flip(int row) { toggles[row].Checked = !toggles[row].Checked; }

            // Anything that overlaps, pokes out of the window or doesn't fit its own text, or null.
            internal string Crowded()
            {
                float s = ScaleOf(this);
                // A small desktop clamps the window, so check the size it was drawn for.
                Rectangle area = new Rectangle(0, 0, Math.Max(ClientSize.Width, (int)Math.Round(Wide * s)), Math.Max(ClientSize.Height, (int)Math.Round(Tall * s)));
                for (int i = 0; i < Controls.Count; i++)
                {
                    Control a = Controls[i];
                    if (!a.Visible) continue;
                    if (!area.Contains(a.Bounds) || a.Right > area.Right - (int)(16 * s)) return "pokes out: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " " + a.Bounds + " in " + ClientSize;
                    Toggle box = a as Toggle;
                    if (box != null && TextRenderer.MeasureText(box.Text, box.Font).Width > box.NameRoom) return "doesn't fit: " + box.Text;
                    for (int j = i + 1; j < Controls.Count; j++)
                        if (Controls[j].Visible && a.Bounds.IntersectsWith(Controls[j].Bounds)) return "overlap: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " / " + (Controls[j].Text.Length > 0 ? Controls[j].Text : Controls[j].AccessibleName);
                }
                return null;
            }

            // Over the Mainframe, like SECURITY, and on the screen.
            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                Rectangle area = Screen.FromControl(owner).WorkingArea;
                int x = owner.Left + (owner.Width - Width) / 2, y = owner.Top + (int)(48 * ScaleOf(this));
                Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, x)), Math.Max(area.Top, Math.Min(area.Bottom - Height, y)));
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                float s = ScaleOf(this);
                Clip(this, s);
                Invalidate(true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(graphics, this, s);
                Edging(graphics, this, s);
            }

            // Esc closes it.
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); return; }
                base.OnKeyDown(e);
            }

            // Dragged by any spot that isn't a control, like the Mainframe.
            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }

        // Her VOICE LAYERS window, in SECURITY's look (Lachy, 29 Oct): a switch, then MAIN, her voice itself, whose pitch is
        // Settings > VOICE > Pitch and moves with it, and LAYER 1 and LAYER 2, copies of her mixed in under her, each with its
        // own pitch (half steps from -12 to +12 semitones off hers) and delay (0 to 250 ms). Letting go of a slider has her say
        // a line in it, and so does the switch. It opens from the Layers button in VOICE's heading. Zoom is 1 except in the smoke
        // test, which draws it at 150% and 200% too.
        private sealed class LayersSheet : Form, LookWindow
        {
            internal const int Wide = 760, Tall = 356, Column = 364, DelayStep = 5;
            internal readonly float Zoom;
            private static readonly string[] PitchSteps = PitchLabels();
            private static readonly string[] DelaySteps = DelayLabels();
            private readonly Mainframe owner;
            private readonly Toggle onOff;
            private readonly Slider mainPitch;
            private readonly Readout mainName;
            private readonly Slider[] pitches = new Slider[2];
            private readonly Slider[] delays = new Slider[2];
            private readonly Readout[] pitchNames = new Readout[2];
            private readonly Readout[] delayNames = new Readout[2];
            private bool syncing;

            internal LayersSheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = "Voice layers";
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Type(9.5f * zoom);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                KeyPreview = true;
                ClientSize = new Size(Z(Wide), Z(Tall));
                Font small = Look.Mono(8.5f * zoom, FontStyle.Regular, GraphicsUnit.Point), head = Type(10f * zoom, true);
                Heading(this, "VOICE LAYERS >", new Point(Z(24), Z(15)), Display(15f * zoom), Rose, 0);
                Key shut = new Key();
                shut.Bounds = Box(Wide - 54, 20, 26, 22);
                shut.Glyph = 2;
                shut.AccessibleName = "Close";
                shut.Click += delegate { Close(); };
                Controls.Add(shut);
                Caption("Her voice, and two copies of it mixed in under her, each with its own pitch and delay.", 28, 52, small, Faint);
                onOff = new Toggle();
                onOff.Text = "Voice layers";
                onOff.Font = Font;
                onOff.Switch = 120;
                onOff.Bounds = Box(28, 76, 260, 22);
                onOff.AccessibleName = "Voice layers. Off, she sounds as she always has";
                onOff.CheckedChanged += delegate
                {
                    if (syncing) return;
                    owner.capri.SetVoiceLayers(owner.capri.VoiceLayers.Turned(onOff.Checked));
                    owner.ShowLayers();
                    owner.capri.HearVoiceStyle();
                };
                Controls.Add(onOff);
                Caption("Off: she sounds as she always has. On: every voice she has, ElevenLabs too.", 28, 102, small, Faint);
                Make("Hear her", Wide - 236, 76, 100, 22, delegate { owner.capri.HearVoiceStyle(); }).AccessibleName = "Hear her: she says a line in her voice as it is now";
                Make("Defaults", Wide - 128, 76, 100, 22, delegate { Defaults(); }).AccessibleName = "Defaults: Layer 1 " + VoiceFx.Layering.PitchName(VoiceFx.Layering.HigherPitch) + " and Layer 2 " + VoiceFx.Layering.PitchName(VoiceFx.Layering.LowerPitch) + " semitones, both " + VoiceFx.Layering.DelayName(VoiceFx.Layering.Behind) + " behind her";
                Heading(this, "MAIN >", new Point(Z(28), Z(136)), head, White, Wide - 28);
                Caption("Pitch", 28, 166, Font, Rose);
                mainPitch = Bar(PitchNames, 120, 163, 300, "Her voice's pitch, the same as Mainframe > Settings > VOICE > Pitch");
                mainName = new Readout(mainPitch);
                mainPitch.Changed += delegate
                {
                    if (syncing) return;
                    owner.capri.SetVoicePitch(mainPitch.Value - VoiceFx.MostPitch);
                    mainName.Text = PitchNames[mainPitch.Value];
                    owner.Sync();
                };
                mainPitch.Released += delegate { if (!syncing) owner.capri.HearVoiceStyle(); };
                Caption("Her voice itself. Its pitch is Mainframe > Settings > VOICE > Pitch, and they move together.", 28, 192, small, Faint);
                for (int layer = 1; layer <= 2; layer++)
                {
                    int x = layer == 1 ? 28 : 28 + Column, at = layer - 1, which = layer;
                    Heading(this, "LAYER " + layer + " >", new Point(Z(x), Z(228)), head, White, Column - 12);
                    Caption("Pitch", x, 258, Font, Rose);
                    pitches[at] = Bar(PitchSteps, x + 84, 255, 244, "Layer " + layer + "'s pitch, in semitones from hers");
                    pitches[at].TickEvery = 4;
                    pitchNames[at] = new Readout(pitches[at]);
                    Caption("Delay", x, 286, Font, Rose);
                    delays[at] = Bar(DelaySteps, x + 84, 283, 244, "Layer " + layer + "'s delay behind her");
                    delays[at].TickEvery = 10;
                    delayNames[at] = new Readout(delays[at]);
                    Caption(layer == 1 ? "Out of the box a little higher, just behind her." : "Out of the box lower, just behind her.", x, 314, small, Faint);
                    pitches[at].Changed += delegate
                    {
                        if (syncing) return;
                        VoiceFx.Layering now = owner.capri.VoiceLayers;
                        owner.capri.SetVoiceLayers(now.With(which, pitches[which - 1].Value / 2.0 - VoiceFx.Layering.MostPitch, now.DelayOf(which)));
                        pitchNames[which - 1].Text = VoiceFx.Layering.PitchName(owner.capri.VoiceLayers.PitchOf(which));
                    };
                    delays[at].Changed += delegate
                    {
                        if (syncing) return;
                        VoiceFx.Layering now = owner.capri.VoiceLayers;
                        owner.capri.SetVoiceLayers(now.With(which, now.PitchOf(which), delays[which - 1].Value * DelayStep));
                        delayNames[which - 1].Text = VoiceFx.Layering.DelayName(owner.capri.VoiceLayers.DelayOf(which));
                    };
                    pitches[at].Released += delegate { if (!syncing) owner.capri.HearVoiceStyle(); };
                    delays[at].Released += delegate { if (!syncing) owner.capri.HearVoiceStyle(); };
                }
                owner.Fit(this);
                Sync();
            }

            // Half steps from -12 to +12 semitones: "-12", "-11.5", ... "Same", ... "+12".
            private static string[] PitchLabels()
            {
                string[] names = new string[(int)(VoiceFx.Layering.MostPitch * 4) + 1];
                for (int i = 0; i < names.Length; i++) names[i] = VoiceFx.Layering.PitchName(i / 2.0 - VoiceFx.Layering.MostPitch);
                return names;
            }

            private static string[] DelayLabels()
            {
                string[] names = new string[VoiceFx.Layering.MostDelay / DelayStep + 1];
                for (int i = 0; i < names.Length; i++) names[i] = VoiceFx.Layering.DelayName(i * DelayStep);
                return names;
            }

            private int Z(int value) { return (int)Math.Round(value * Zoom); }

            private Rectangle Box(int x, int y, int width, int height) { return new Rectangle(Z(x), Z(y), Z(width), Z(height)); }

            private Label Caption(string text, int x, int y, Font font, Color colour)
            {
                Label label = new Note();
                label.Text = text;
                label.Font = font;
                label.ForeColor = colour;
                label.BackColor = Ground;
                label.AutoSize = true;
                label.Location = new Point(Z(x), Z(y));
                Controls.Add(label);
                return label;
            }

            private Slider Bar(string[] names, int x, int y, int width, string name)
            {
                Slider slider = new Slider(names);
                slider.Font = Font;
                slider.Bounds = Box(x, y, width, 22);
                slider.AccessibleName = name;
                Controls.Add(slider);
                return slider;
            }

            private Key Make(string text, int x, int y, int width, int height, EventHandler click)
            {
                Key made = new Key();
                made.Text = text;
                made.Font = Type(9f * Zoom, true);
                made.Bounds = Box(x, y, width, height);
                made.Click += click;
                Controls.Add(made);
                return made;
            }

            // The switch, MAIN's pitch and each layer as they are now. A slider already there is left alone, so one being
            // dragged still says her line when it's let go.
            internal void Sync()
            {
                syncing = true;
                VoiceFx.Layering layers = owner.capri.VoiceLayers;
                onOff.Checked = layers.On;
                Put(mainPitch, owner.capri.VoicePitch + VoiceFx.MostPitch);
                mainName.Text = PitchNames[mainPitch.Value];
                for (int at = 0; at < 2; at++)
                {
                    Put(pitches[at], (int)Math.Round((layers.PitchOf(at + 1) + VoiceFx.Layering.MostPitch) * 2));
                    pitchNames[at].Text = VoiceFx.Layering.PitchName(layers.PitchOf(at + 1));
                    Put(delays[at], (int)Math.Round(layers.DelayOf(at + 1) / (double)DelayStep));
                    delayNames[at].Text = VoiceFx.Layering.DelayName(layers.DelayOf(at + 1));
                }
                syncing = false;
            }

            private static void Put(Slider slider, int value) { if (slider.Value != value) slider.Value = value; }

            // Both layers back to how they come, on or off as they are, and a line in them.
            internal void Defaults()
            {
                owner.capri.SetVoiceLayers(new VoiceFx.Layering(owner.capri.VoiceLayers.On, VoiceFx.Layering.HigherPitch, VoiceFx.Layering.Behind, VoiceFx.Layering.LowerPitch, VoiceFx.Layering.Behind));
                Sync();
                owner.capri.HearVoiceStyle();
            }

            // "On | Normal | +2, 25 ms | -2.5, 25 ms", as the window shows it, for the smoke test.
            internal string Showing
            {
                get { return (onOff.Checked ? "On" : "Off") + " | " + mainName.Text + " | " + pitchNames[0].Text + ", " + delayNames[0].Text + " | " + pitchNames[1].Text + ", " + delayNames[1].Text; }
            }

            internal void Flip() { onOff.Checked = !onOff.Checked; }

            internal void Slide(int slider, int index) { (slider == 0 ? mainPitch : slider == 1 ? pitches[0] : slider == 2 ? delays[0] : slider == 3 ? pitches[1] : delays[1]).Slide(index); }

            // Anything that overlaps, pokes out of the window or doesn't fit its own text, or null.
            internal string Crowded()
            {
                float s = ScaleOf(this);
                // A small desktop clamps the window, so check the size it was drawn for.
                Rectangle area = new Rectangle(0, 0, Math.Max(ClientSize.Width, (int)Math.Round(Wide * s)), Math.Max(ClientSize.Height, (int)Math.Round(Tall * s)));
                for (int i = 0; i < Controls.Count; i++)
                {
                    Control a = Controls[i];
                    if (!a.Visible || (a is Label && a.Text.Length == 0)) continue;
                    if (!area.Contains(a.Bounds) || a.Right > area.Right - (int)(16 * s)) return "pokes out: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " " + a.Bounds + " in " + ClientSize;
                    Toggle box = a as Toggle;
                    if (box != null && TextRenderer.MeasureText(box.Text, box.Font).Width > box.NameRoom) return "doesn't fit: " + box.Text + " " + TextRenderer.MeasureText(box.Text, box.Font).Width + " in " + box.NameRoom;
                    Key key = a as Key;
                    if (key != null && key.Text.Length > 0 && TextRenderer.MeasureText(key.Text, key.Font).Width + (int)Math.Ceiling(12 * s) > key.Width) return "doesn't fit: " + key.Text + " " + TextRenderer.MeasureText(key.Text, key.Font).Width + " in " + key.Width;
                    for (int j = i + 1; j < Controls.Count; j++)
                    {
                        Control b = Controls[j];
                        if (!b.Visible || (b is Label && b.Text.Length == 0)) continue;
                        if (a.Bounds.IntersectsWith(b.Bounds)) return "overlap: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " / " + (b.Text.Length > 0 ? b.Text : b.AccessibleName);
                    }
                }
                // The widest a value can get, inside its slider's box: "-11.5" and "250 ms".
                foreach (Slider bar in new[] { pitches[0], pitches[1], delays[0], delays[1], mainPitch })
                {
                    string widest = bar == mainPitch ? "Normal" : Array.IndexOf(pitches, bar) >= 0 ? "-11.5" : "250 ms";
                    if (TextRenderer.MeasureText(widest, bar.Font).Width + (int)Math.Ceiling(24 * s) > bar.Width) return "doesn't fit: " + widest + " in " + bar.AccessibleName;
                }
                return null;
            }

            internal void Picture(string path)
            {
                using (Bitmap shot = new Bitmap(Width, Height))
                {
                    DrawToBitmap(shot, new Rectangle(Point.Empty, Size));
                    shot.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }

            // Over the Mainframe, like SECURITY, and on the screen.
            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                Rectangle area = Screen.FromControl(owner).WorkingArea;
                int x = owner.Left + (owner.Width - Width) / 2, y = owner.Top + (int)(48 * ScaleOf(this));
                Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, x)), Math.Max(area.Top, Math.Min(area.Bottom - Height, y)));
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                float s = ScaleOf(this);
                Clip(this, s);
                Invalidate(true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(graphics, this, s);
                Edging(graphics, this, s);
            }

            // Esc closes it.
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); return; }
                base.OnKeyDown(e);
            }

            // Dragged by any spot that isn't a control, like the Mainframe.
            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }

        // Her voice in your mic's setup in a window of its own (Lachy, 3 Nov: "make it clear how to set it up too"): the switch,
        // the mix's Input and Output, then Discord's steps with the exact name to pick there, and whether Discord hears it yet,
        // read from Windows each second.
        private sealed class MixSheet : Form, LookWindow
        {
            internal const int Wide = 620, Tall = 478;
            internal const string NoCable = "No virtual mic yet. Pick Output, then Get VB-CABLE (free).", NoOutput = "None yet: pick to get VB-CABLE (free)";
            internal const string Off = "Off. Turn on Her voice in your mic above.";
            internal static string NotYet { get { return CallApps.Current.Name + " isn't hearing it yet: do 1 and 2, then join a call."; } }
            internal readonly float Zoom;
            private readonly Mainframe owner;
            private readonly Toggle onOff;
            private readonly Key input, output;
            private readonly Label note, state, pickStep, pick, live, elsewhere;
            private readonly Head callHead;
            private readonly Label[] steps;
            private readonly System.Windows.Forms.Timer ticks = new System.Windows.Forms.Timer();
            private bool syncing;

            internal MixSheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = "Her voice in your mic";
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Type(9.5f * zoom);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                KeyPreview = true;
                ClientSize = new Size(Z(Wide), Z(Tall));
                Font small = Look.Mono(8.5f * zoom, FontStyle.Regular, GraphicsUnit.Point), head = Type(10f * zoom, true);
                Heading(this, "VOICE IN YOUR MIC >", new Point(Z(24), Z(15)), Display(15f * zoom), Rose, 0);
                Key shut = new Key();
                shut.Bounds = Box(Wide - 54, 20, 26, 22);
                shut.Glyph = 2;
                shut.AccessibleName = "Close";
                shut.Click += delegate { Close(); };
                Controls.Add(shut);
                note = Caption("Her voice joins your mic only in call mode.", 28, 52, small, Faint);
                onOff = new Toggle();
                onOff.Text = "Her voice in your mic";
                onOff.Font = Font;
                onOff.Switch = 120;
                onOff.Bounds = Box(28, 76, 300, 22);
                onOff.AccessibleName = "Her voice in your mic";
                onOff.CheckedChanged += delegate { if (!syncing) owner.capri.ToggleVoiceInMic(); };
                Controls.Add(onOff);
                Caption("Input", 28, 115, Font, Rose);
                input = Make("", 120, 112, Wide - 148, 22, delegate { owner.ShowMixInputs(input); });
                input.Chevron = true;
                input.AccessibleName = "Input: the mic that goes in with her voice";
                Caption("Output", 28, 143, Font, Rose);
                output = Make("", 120, 140, Wide - 148, 22, delegate { owner.ShowMixOutputs(output); });
                output.Chevron = true;
                output.AccessibleName = "Output: the virtual mic she plays into, which your call app hears";
                state = Caption("", 28, 174, Font, Faint);
                state.AutoSize = false;
                state.AutoEllipsis = true;
                state.Size = new Size(Z(Wide - 56), Z(22));
                ((Note)state).Hovers = true;
                callHead = Heading(this, "IN DISCORD >", new Point(Z(28), Z(208)), head, White, Wide - 28);
                steps = new Label[5];
                steps[0] = Caption("", 28, 240, Font, White);
                pickStep = Caption("2   Input Device:", 28, 266, Font, White);
                pick = Caption("", 28, 266, Font, Cyan);
                pick.AutoSize = false;
                pick.AutoEllipsis = true;
                ((Note)pick).Hovers = true;
                steps[1] = Caption("", 28, 292, Font, White);
                steps[2] = Caption("", 28, 318, Font, White);
                steps[3] = Caption("", 28, 344, Font, White);
                steps[4] = Caption("", 28, 370, Font, White);
                live = Caption("", 28, 404, Font, Faint);
                elsewhere = Caption("", 28, 438, Font, Faint);
                elsewhere.AutoSize = false;
                elsewhere.AutoEllipsis = true;
                elsewhere.Size = new Size(Z(Wide - 56), Z(22));
                ((Note)elsewhere).Hovers = true;
                // Every second it asks again who hears her. Her looks at Windows run in the background, so it never waits (#100).
                ticks.Interval = 1000;
                ticks.Tick += delegate { Sync(); };
                owner.Fit(this);
                Sync();
            }

            private int Z(int value) { return (int)Math.Round(value * Zoom); }

            private Rectangle Box(int x, int y, int width, int height) { return new Rectangle(Z(x), Z(y), Z(width), Z(height)); }

            // UseMnemonic off, so Discord's "Voice & Video" keeps its "&".
            private Label Caption(string text, int x, int y, Font font, Color colour)
            {
                Label label = new Note();
                label.UseMnemonic = false;
                label.Text = text;
                label.Font = font;
                label.ForeColor = colour;
                label.BackColor = Ground;
                label.AutoSize = true;
                label.Location = new Point(Z(x), Z(y));
                Controls.Add(label);
                return label;
            }

            private Key Make(string text, int x, int y, int width, int height, EventHandler click)
            {
                Key made = new Key();
                made.Text = text;
                made.Font = Type(9f * Zoom, true);
                made.Bounds = Box(x, y, width, height);
                made.Click += click;
                Controls.Add(made);
                return made;
            }

            // The switch, the mix's devices, what's wrong if anything, the name to pick in Discord, and who hears it now, as her last
            // looks at Windows found them.
            internal void Sync()
            {
                Companion capri = owner.capri;
                MixDevice there = capri.MixOutput;
                bool cable = there != null, on = capri.VoiceInMic;
                bool vb = capri.VbCableReady;
                string problem = capri.VoiceInMicProblem, setup = capri.CableSetupLine, far = capri.MixFarName;
                CallApp app = CallApps.Current;
                bool isDiscord = app.Name == "Discord";
                Retext(callHead, "IN " + app.Caption + " >");
                string[] lines = isDiscord ? new[] {
                    "1   User Settings (the cog by your name) > Voice & Video",
                    "3   Output Device: your headphones, like before", "4   Echo Cancellation: Off",
                    "5   Noise Suppression: None. Both can cut her voice after the first line.",
                    "6   Mic Test > Let's Check: you'll hear you, and her as she talks"
                } : new[] {
                    "1   Open the call or meeting's audio settings",
                    "3   Speaker: your headphones, like before", "4   If her voice cuts off, turn off noise filtering",
                    "5   Try a mic test in your call app",
                    "6   Join the call and check they hear both of you"
                };
                for (int i = 0; i < steps.Length; i++) Retext(steps[i], lines[i]);
                Retext(pickStep, isDiscord ? "2   Input Device:" : "2   Microphone:");
                syncing = true;
                onOff.Checked = on;
                onOff.Enabled = cable || on;
                syncing = false;
                Retext(note, cable && !vb ? CableSetup.Better + " Pick Output to get it." : "Your mic and her voice go into one virtual mic, and " + app.Name + " hears that.");
                Retext(input, capri.MixInputName ?? "No mic found");
                Retext(output, cable ? far : NoOutput);
                Retext(pick, far);
                pick.Left = pickStep.Right + (int)Math.Round(4 * ScaleOf(this));
                pick.Size = new Size(Math.Max(1, Z(Wide - 28) - pick.Left), Z(22));
                Retext(elsewhere, "Roblox or any other app: pick " + far + " as its mic.");
                string said;
                Color colour = Hot;
                if (setup != null) said = setup;
                else if (problem != null) said = problem;
                else if (!cable) said = NoCable;
                else if (there.Far == null) said = MicMix.OffLine(MicMix.EndOf(there));
                else if (!on) said = Off;
                else { said = "On: your mic and her voice are going in."; colour = Cyan; }
                Retext(state, said);
                state.ForeColor = colour;
                List<string> hearing = cable && on && there.Far != null ? capri.MixListeners : new List<string>();
                bool discord = hearing.Exists(delegate(string process) { return app.Has(process); });
                string apps = Apps(hearing), verb = AppNames(hearing).Count > 1 ? " hear" : " hears";
                Retext(live, !cable || !on || there.Far == null ? "" : discord ? apps + verb + " it now." : hearing.Count > 0 ? apps + verb + " it now. " + app.Name + " doesn't yet." : NotYet);
                live.ForeColor = discord ? Cyan : Faint;
            }

            // A program's everyday name: "Discord" for its test builds too, "Roblox" for its player, "OBS" for OBS Studio.
            internal static string AppName(string process)
            {
                string name = (process ?? "").ToLowerInvariant();
                foreach (CallApp app in CallApps.All) if (app.Has(process)) return app.Name;
                if (name.StartsWith("discord", StringComparison.Ordinal)) return "Discord";
                if (name.StartsWith("roblox", StringComparison.Ordinal)) return "Roblox";
                if (name == "obs64" || name == "obs32" || name == "obs") return "OBS";
                return process;
            }

            private static List<string> AppNames(List<string> processes)
            {
                List<string> names = new List<string>();
                foreach (string process in processes) if (!names.Contains(AppName(process))) names.Add(AppName(process));
                return names;
            }

            // "Discord", "Discord and OBS", "Discord, OBS and Roblox".
            internal static string Apps(List<string> processes)
            {
                List<string> names = AppNames(processes);
                if (names.Count < 2) return names.Count == 0 ? "" : names[0];
                return string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " and " + names[names.Count - 1];
            }

            internal void Flip() { onOff.Checked = !onOff.Checked; }

            // "on | Input | Output | the state line | the name to pick | who hears it", as the window shows it, for the smoke test.
            internal string Showing { get { return (onOff.Checked ? "on" : "off") + " | " + input.Text + " | " + output.Text + " | " + state.Text + " | " + pick.Text + " | " + live.Text; } }
            internal string CallSteps { get { return callHead.Text + " | " + note.Text + " | " + steps[0].Text + " | " + pickStep.Text + " | " + steps[4].Text; } }

            // Anything that overlaps, pokes out of the window or doesn't fit its own text, or null.
            internal string Crowded()
            {
                float s = ScaleOf(this);
                // A small desktop clamps the window, so check the size it was drawn for.
                Rectangle area = new Rectangle(0, 0, Math.Max(ClientSize.Width, (int)Math.Round(Wide * s)), Math.Max(ClientSize.Height, (int)Math.Round(Tall * s)));
                for (int i = 0; i < Controls.Count; i++)
                {
                    Control a = Controls[i];
                    if (!a.Visible || (a is Label && a.Text.Length == 0)) continue;
                    if (!area.Contains(a.Bounds) || a.Right > area.Right - (int)(16 * s)) return "pokes out: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " " + a.Bounds + " in " + ClientSize;
                    Toggle box = a as Toggle;
                    if (box != null && TextRenderer.MeasureText(box.Text, box.Font).Width > box.NameRoom) return "doesn't fit: " + box.Text + " " + TextRenderer.MeasureText(box.Text, box.Font).Width + " in " + box.NameRoom;
                    Key key = a as Key;
                    if (key != null && key.Text.Length > 0 && TextRenderer.MeasureText(key.Text, key.Font).Width + (int)Math.Ceiling(12 * s) > key.Width) return "doesn't fit: " + key.Text + " " + TextRenderer.MeasureText(key.Text, key.Font).Width + " in " + key.Width;
                    for (int j = i + 1; j < Controls.Count; j++)
                    {
                        Control b = Controls[j];
                        if (!b.Visible || (b is Label && b.Text.Length == 0)) continue;
                        if (a.Bounds.IntersectsWith(b.Bounds)) return "overlap: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " / " + (b.Text.Length > 0 ? b.Text : b.AccessibleName);
                    }
                }
                // Every line it can show fits too: VB-CABLE's far end by its full name, every state line and every live one.
                string vb = "CABLE Output (VB-Audio Virtual Cable)";
                foreach (string text in new[] { NoOutput, vb, "Microphone (" + MicMix.SteamEnd + ")" })
                    if (TextRenderer.MeasureText(text, output.Font).Width + (int)Math.Ceiling(28 * s) > output.Width) return "doesn't fit: " + text + " in Output";
                List<string> cableLines = new List<string>(CableSetup.Lines);
                cableLines.AddRange(new[] { "2   Input Device: " + vb, "Roblox or any other app: pick " + vb + " as its mic.", NoCable, MicMix.Missing, MicMix.Unopened, MicMix.ListFailed, MicMix.NoMic, MicMix.MicGone, MicMix.MutedLine(MicMix.CableEnd), MicMix.MutedLine(MicMix.SteamEnd), MicMix.OffLine(MicMix.CableEnd), MicMix.OffLine(MicMix.SteamEnd), Off, "Discord, OBS and Roblox hear it now.", "OBS and Roblox hear it now. Discord doesn't yet.", NotYet });
                foreach (string line in cableLines)
                    if (state.Left + TextRenderer.MeasureText(line, Font).Width + (int)(24 * s) > ClientSize.Width - (int)(16 * s)) return "doesn't fit: " + line;
                return null;
            }

            internal void Picture(string path)
            {
                using (Bitmap shot = new Bitmap(Width, Height))
                {
                    DrawToBitmap(shot, new Rectangle(Point.Empty, Size));
                    shot.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }

            protected override void OnVisibleChanged(EventArgs e)
            {
                ticks.Enabled = Visible;
                base.OnVisibleChanged(e);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) ticks.Dispose();
                base.Dispose(disposing);
            }

            // Over the Mainframe, like VOICE LAYERS, and on the screen.
            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                Rectangle area = Screen.FromControl(owner).WorkingArea;
                int x = owner.Left + (owner.Width - Width) / 2, y = owner.Top + (int)(48 * ScaleOf(this));
                Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, x)), Math.Max(area.Top, Math.Min(area.Bottom - Height, y)));
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                float s = ScaleOf(this);
                Clip(this, s);
                Invalidate(true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(graphics, this, s);
                Edging(graphics, this, s);
            }

            // Esc closes it.
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); return; }
                base.OnKeyDown(e);
            }

            // Dragged by any spot that isn't a control, like the Mainframe.
            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }

        // A row's value, in a box of its own. Up to seven steps it's a selector, ◁ value ▷ with a red dash under the value
        // marking where it is among them; past that, a bar whose red handle slides along under the value. Both step with the
        // arrow keys, and say what they're on to a screen reader.
        private sealed class Slider : Control, Tinted, ITouchKeepsDrag
        {
            public void Recolour(Func<Color, Color> swap) { ink = swap(ink); }

            private readonly string[] labels;
            private int value;
            private bool hot;
            private bool sliding;
            private int settled;
            // Which of a selector's arrows the mouse is on: -1 left, 1 right, 0 between them, 2 off it.
            private int zone = 2;
            private string shown;
            private Color ink = Color.Empty;
            // A tick under every step, or every few on a slider with many, like her voice layers' pitch and delay.
            internal int TickEvery = 1;
            // Blackwall's preset: red, torn and never quite still while it's picked (Lachy, 1 Nov).
            internal bool Torn;
            private System.Windows.Forms.Timer storm;
            private readonly Random tears = new Random();
            internal bool Storm
            {
                get { return storm != null; }
                set
                {
                    if (value == (storm != null)) return;
                    if (value)
                    {
                        storm = new System.Windows.Forms.Timer();
                        storm.Interval = 70;
                        storm.Tick += delegate { Invalidate(); };
                        storm.Start();
                    }
                    else { storm.Dispose(); storm = null; }
                    Invalidate();
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) Storm = false;
                base.Dispose(disposing);
            }

            // With Motion off it holds one torn frame, always the same.
            private void Tear(Graphics graphics, float s, TextFormatFlags flags, int reach)
            {
                Random rolls = storm != null ? tears : new Random(7);
                Color red = Neon.Tone(255, 0, 70);
                using (Pen rim = new Pen(red, Math.Max(1f, s))) graphics.DrawRectangle(rim, 0, 0, Width - 1, Height - 1);
                if (rolls.Next(3) == 0) return;
                int shift = rolls.Next(-3, 4);
                Rectangle band = new Rectangle(0, rolls.Next(0, Math.Max(1, Height - 4)), Width, 2 + rolls.Next((int)(6 * s) + 1));
                graphics.SetClip(band);
                using (Brush dark = new SolidBrush(Neon.Tone(8, 6, 12))) graphics.FillRectangle(dark, band);
                TextRenderer.DrawText(graphics, Lingo.Of(Shown), Font, new Rectangle(reach + shift, 0, Width - 2 * reach, (int)(Height - 4 * s)), red, flags | TextFormatFlags.PreserveGraphicsClipping);
                graphics.ResetClip();
                using (Brush shard = new SolidBrush(red))
                using (Brush black = new SolidBrush(Neon.Tone(8, 6, 12)))
                    for (int i = 0; i < 3; i++)
                    {
                        int x = rolls.Next(Width), y = rolls.Next(Height), wide = 4 + rolls.Next((int)(22 * s) + 1);
                        graphics.FillRectangle(i == 1 ? black : shard, x, y, wide, Math.Max(1, (int)(1.5f * s)));
                    }
            }

            internal event EventHandler Changed;
            // Once the knob or an arrow key is let go somewhere new.
            internal event EventHandler Released;

            internal Slider(string[] labels)
            {
                this.labels = labels;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
                BackColor = Ground;
                Cursor = Look.Hand;
                TabStop = true;
                AccessibleRole = AccessibleRole.Slider;
            }

            internal int Value
            {
                get { return value; }
                set { Place(value); settled = this.value; }
            }

            // The text in its box: its step's own name unless the Mainframe set another, like Robot's "40% · HD".
            internal string Shown { get { return shown ?? labels[value]; } set { shown = value; AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1); Invalidate(); } }

            internal Color Ink { get { return ink.IsEmpty ? Cyan : ink; } set { ink = value; Invalidate(); } }

            internal bool Stepper { get { return labels.Length <= 7; } }

            internal bool Marked { get { return Focused && ShowFocusCues; } }

            internal string[] Choices { get { return labels; } }

            private void Place(int wanted)
            {
                int next = Math.Max(0, Math.Min(labels.Length - 1, wanted));
                if (next == value) return;
                value = next;
                AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
                Invalidate();
            }

            protected override AccessibleObject CreateAccessibilityInstance() { return new SliderAccess(this); }

            private sealed class SliderAccess : ControlAccessibleObject
            {
                private readonly Slider slider;

                internal SliderAccess(Slider owner) : base(owner) { slider = owner; }

                public override string Value { get { return slider.Shown; } set { } }
            }

            private void Pick(int next)
            {
                int before = value;
                Place(next);
                if (value != before && Changed != null) Changed(this, EventArgs.Empty);
            }

            private void Settle()
            {
                if (value == settled) return;
                settled = value;
                if (Released != null) Released(this, EventArgs.Empty);
            }

            internal void Slide(int next) { Pick(next); Settle(); }

            private float Unit() { return ScaleOf(this); }

            // The bar's handle, its grip: this wide, and it slides from one end of the box to the other.
            private float Grip { get { return 10 * Unit(); } }

            private int At(int x)
            {
                float s = Unit();
                float travel = Width - 2 * s - Grip;
                return (int)Math.Round((x - s - Grip / 2) / travel * (labels.Length - 1));
            }

            private int Zone(int x)
            {
                float reach = Math.Min(Width / 3f, 36 * Unit());
                return x < reach ? -1 : x > Width - reach ? 1 : 0;
            }

            protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }

            protected override void OnMouseLeave(EventArgs e) { hot = false; zone = 2; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                Focus();
                sliding = true;
                if (!Stepper) Pick(At(e.X));
                else if (e.Button == MouseButtons.Left) Pick(value + Zone(e.X));
                base.OnMouseDown(e);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                if (sliding && !Stepper) Pick(At(e.X));
                int now = Zone(e.X);
                if (Stepper && now != zone) { zone = now; Invalidate(); }
                base.OnMouseMove(e);
            }

            protected override void OnMouseUp(MouseEventArgs e) { bool was = sliding; sliding = false; if (was) Settle(); Invalidate(); base.OnMouseUp(e); }

            protected override bool IsInputKey(Keys key) { return key == Keys.Left || key == Keys.Right || base.IsInputKey(key); }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Left) Pick(value - 1);
                else if (e.KeyCode == Keys.Right) Pick(value + 1);
                base.OnKeyDown(e);
            }

            protected override void OnKeyUp(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right) Settle();
                base.OnKeyUp(e);
            }

            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }

            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = Unit();
                Graphics graphics = e.Graphics;
                Backdrop(graphics, this, s);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float line = Math.Max(1f, s);
                RectangleF box = new RectangleF(line / 2, line / 2, Width - line, Height - line);
                Color rim = Focused && ShowFocusCues ? Cyan : hot || sliding ? Neon.Tone(156, 40, 56) : Border;
                // Switched off, like SOUNDS' rows with Chimes off, it greys the way a switch does.
                bool live = Enabled;
                Color words = live ? Ink : Neon.Tone(112, 94, 104);
                if (!live) rim = Neon.Tone(52, 22, 32);
                TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
                if (Stepper)
                {
                    using (GraphicsPath plate = Cut(box, 0, 5 * s, 5 * s, 0))
                    {
                        using (Brush fill = new SolidBrush(Field)) graphics.FillPath(fill, plate);
                        using (Pen pen = new Pen(rim, line)) graphics.DrawPath(pen, plate);
                    }
                    float middle = Height / 2f - 1.5f * s;
                    Arrow(graphics, 11 * s, middle, s, -1, live && value > 0, zone == -1);
                    Arrow(graphics, Width - 11 * s, middle, s, 1, live && value < labels.Length - 1, zone == 1);
                    int reach = (int)(26 * s);
                    TextRenderer.DrawText(graphics, Lingo.Of(Shown), Font, new Rectangle(reach, 0, Width - 2 * reach, (int)(Height - 4 * s)), words, flags);
                    float dash = (labels.Length <= 4 ? 11 : 8) * s, gap = 3 * s;
                    float left = Width / 2f - (labels.Length * dash + (labels.Length - 1) * gap) / 2;
                    using (Brush off = new SolidBrush(Dash))
                    using (Brush on = new SolidBrush(live ? Lit : Dash))
                        for (int i = 0; i < labels.Length; i++) graphics.FillRectangle(i == value ? on : off, left + i * (dash + gap), Height - 5.5f * s, dash, Math.Max(1, 1.5f * s));
                    if (Torn) Tear(graphics, s, flags, reach);
                    if (Marked || Spotted(this)) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 5 * s, 5 * s, 0, Spotted(this));
                    return;
                }
                float travel = Width - 2 * s - Grip;
                float knob = s + travel * value / (labels.Length - 1);
                using (GraphicsPath plate = Cut(box, 0, 0, 5 * s, 0))
                {
                    using (Brush fill = new SolidBrush(Field)) graphics.FillPath(fill, plate);
                    using (Brush done = new SolidBrush(live ? Neon.Tone(42, 14, 25) : Field)) graphics.FillRectangle(done, line, line, knob - line, Height - 2 * line);
                    using (Brush tick = new SolidBrush(Dash))
                        for (int i = 0; i < labels.Length; i += Math.Max(1, TickEvery)) graphics.FillRectangle(tick, s + Grip / 2 + travel * i / (labels.Length - 1) - 0.5f * s, Height - 5 * s, Math.Max(1, s), 3 * s);
                    using (GraphicsPath grip = Cut(new RectangleF(knob, line, Grip, Height - 2 * line), 0, 0, 4 * s, 0))
                    using (Brush red = new SolidBrush(!live ? Neon.Tone(52, 22, 32) : hot || sliding || Focused ? Lit : Hot))
                        graphics.FillPath(red, grip);
                    using (Pen pen = new Pen(rim, line)) graphics.DrawPath(pen, plate);
                }
                Rectangle area = new Rectangle(0, 0, Width, Height);
                Rectangle handle = Rectangle.Round(new RectangleF(knob, 0, Grip, Height));
                flags |= TextFormatFlags.PreserveGraphicsClipping;
                using (Region bar = new Region(area))
                {
                    bar.Exclude(handle);
                    graphics.SetClip(bar, CombineMode.Replace);
                    TextRenderer.DrawText(graphics, Lingo.Of(Shown), Font, area, words, flags);
                }
                graphics.SetClip(handle);
                TextRenderer.DrawText(graphics, Lingo.Of(Shown), Font, area, Neon.Tone(40, 6, 12), flags);
                graphics.ResetClip();
                if (Marked || Spotted(this)) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 0, 5 * s, 0, Spotted(this));
            }

            protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

            // A selector's ◁ or ▷: cyan, solid under the mouse, and dark at the end it can't go past.
            private static void Arrow(Graphics graphics, float tip, float middle, float s, int way, bool open, bool over)
            {
                float back = tip - way * 7 * s;
                PointF[] mark = way < 0 ? new[] { new PointF(tip, middle), new PointF(back, middle - 5.5f * s), new PointF(back, middle + 5.5f * s) }
                    : new[] { new PointF(tip, middle), new PointF(back, middle - 5.5f * s), new PointF(back, middle + 5.5f * s) };
                Color colour = open ? Cyan : Dash;
                if (open && over) using (Brush fill = new SolidBrush(colour)) graphics.FillPolygon(fill, mark);
                using (Pen pen = new Pen(colour, 1.3f * s)) { pen.LineJoin = LineJoin.Miter; graphics.DrawPolygon(pen, mark); }
            }
        }

        // A row to pick, like BRAIN's tiers: a diamond, its name and a dim hint. The picked one's diamond and name are cyan,
        // and the one under the mouse gets a cyan box.
        private sealed class Rung : RadioButton
        {
            private bool hot;
            internal string Hint;
            internal Font HintFont;
            internal string Flag;
            internal Font FlagFont;

            internal bool Marked { get { return Focused && ShowFocusCues; } }

            internal bool Fits
            {
                get
                {
                    TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
                    return (int)(32 * ScaleOf(this)) + TextRenderer.MeasureText(Text, Font, Size.Empty, flags).Width + TextRenderer.MeasureText(Hint ?? "", HintFont ?? Font, Size.Empty, flags).Width <= Width;
                }
            }

            internal Rung()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Ground;
                Cursor = Look.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }

            protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }

            // A radio button clicks itself when focus arrives by arrow key or from code. Every rung picks on a real click or Space only.
            private bool entering;

            protected override void OnEnter(EventArgs e)
            {
                entering = true;
                try { base.OnEnter(e); }
                finally { entering = false; }
            }

            internal void Press() { OnClick(EventArgs.Empty); }

            protected override void OnClick(EventArgs e) { if (!entering) base.OnClick(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                Backdrop(graphics, this, s);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                bool lit = hot || (Focused && ShowFocusCues);
                if (lit)
                {
                    float line = Math.Max(1f, s);
                    using (GraphicsPath plate = Cut(new RectangleF(line / 2, line / 2, Width - line, Height - line), 0, 0, 5 * s, 0))
                    {
                        using (Brush wash = new SolidBrush(Color.FromArgb(24, Cyan))) graphics.FillPath(wash, plate);
                        using (Pen pen = new Pen(Color.FromArgb(190, Cyan), line)) graphics.DrawPath(pen, plate);
                    }
                }
                if (Marked || Spotted(this)) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 0, 5 * s, 0, Spotted(this));
                float x = 12 * s, y = Height / 2f, size = 4.5f * s;
                PointF[] diamond = { new PointF(x, y - size), new PointF(x + size, y), new PointF(x, y + size), new PointF(x - size, y) };
                if (Checked) using (Brush mark = new SolidBrush(Cyan)) graphics.FillPolygon(mark, diamond);
                else using (Pen pen = new Pen(lit ? Cyan : Faint, 1.2f * s)) graphics.DrawPolygon(pen, diamond);
                int left = (int)(24 * s);
                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                string words = Lingo.Of(Text);
                TextRenderer.DrawText(graphics, words, Font, new Rectangle(left, 0, Width - left, Height), Checked ? Cyan : White, flags);
                int after = left + TextRenderer.MeasureText(graphics, words, Font, Size.Empty, flags).Width + (int)(8 * s);
                if (Hint != null) TextRenderer.DrawText(graphics, Lingo.Of(Hint), HintFont ?? Font, new Rectangle(after, 0, Math.Max(0, Width - after), Height), Faint, flags);
                if (Flag != null) TextRenderer.DrawText(graphics, Lingo.Of(Flag), FlagFont ?? Font, new Rectangle(0, 0, Width - (int)(6 * s), Height), Neon.Amber, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        }

        // A setting that's on or off: its name on the left of its row and a pair of buttons on the right, OFF and ON, with the
        // one it's set to lit, solid cyan for ON and red for OFF. A click on either picks it; a click on the name, or Space,
        // flips it.
        private sealed class Toggle : CheckBox
        {
            private bool dimmed;
            internal bool Dimmed { get { return dimmed; } set { dimmed = value; Invalidate(); } }
            // Which part the mouse is on: -1 the name, 0 OFF, 1 ON, 2 off it.
            private int over = 2;
            private Font small;
            internal string Hint;
            internal Font HintFont;
            // The OFF and ON pair's width, in design px.
            internal int Switch = 172;

            internal bool Marked { get { return Focused && ShowFocusCues; } }

            internal Toggle()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Ground;
                Cursor = Look.Hand;
                AutoCheck = false;
            }

            internal GraphicsPath MarkPath(float s)
            {
                float wide = Switch * s;
                return FocusPath(new RectangleF(Width - wide, 0, wide, Height), s, 0, 5 * s, 5 * s);
            }

            // The width its name has before the pair, in px.
            internal int NameRoom { get { return Width - (int)Math.Ceiling((Switch + 10) * ScaleOf(this)); } }

            internal Font SmallFont() { return Font.Unit == GraphicsUnit.Pixel ? new Font(Font.FontFamily, Font.Size * 8.75f / 9.5f, Font.Style, GraphicsUnit.Pixel) : Type(Font.SizeInPoints - 0.75f, true); }

            private int Part(int x)
            {
                float s = ScaleOf(this), start = Width - Switch * s;
                return x < start ? -1 : x < start + Switch * s / 2 ? 0 : 1;
            }

            protected override void OnFontChanged(EventArgs e)
            {
                if (small != null) small.Dispose();
                small = null;
                base.OnFontChanged(e);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && small != null) small.Dispose();
                base.Dispose(disposing);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                int part = Part(e.X);
                if (part != over) { over = part; Invalidate(); }
                base.OnMouseMove(e);
            }

            protected override void OnMouseLeave(EventArgs e) { over = 2; Invalidate(); base.OnMouseLeave(e); }

            internal void Press() { OnClick(EventArgs.Empty); }

            protected override void OnClick(EventArgs e)
            {
                MouseEventArgs mouse = e as MouseEventArgs;
                int part = mouse == null ? -1 : Part(mouse.X);
                Checked = part < 0 ? !Checked : part == 1;
                base.OnClick(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                Backdrop(graphics, this, s);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                if (small == null) small = SmallFont();
                float line = Math.Max(1f, s), wide = Switch * s, gap = 4 * s, half = (wide - gap) / 2, start = Width - wide;
                RectangleF off = new RectangleF(start + line / 2, line / 2, half - line, Height - line);
                RectangleF on = new RectangleF(start + half + gap + line / 2, line / 2, half - line, Height - line);
                Color offFill, offRim, offInk, onFill, onRim, onInk;
                if (Checked)
                {
                    offFill = over == 0 ? Neon.Tone(50, 16, 28) : Neon.Tone(32, 12, 19);
                    offRim = over == 0 ? Neon.Tone(120, 36, 50) : Neon.Tone(50, 18, 28);
                    offInk = over == 0 ? Neon.Tone(170, 60, 72) : Neon.Tone(84, 26, 38);
                    onFill = onRim = Cyan;
                    onInk = OnInk;
                }
                else
                {
                    offFill = Neon.Tone(155, 50, 46);
                    offRim = Neon.Tone(222, 69, 63);
                    offInk = Neon.Tone(255, 150, 144);
                    onFill = over == 1 ? Neon.Tone(12, 46, 50) : Neon.Tone(9, 30, 33);
                    onRim = over == 1 ? DeepEdge : Neon.Tone(16, 44, 48);
                    onInk = over == 1 ? Neon.Tone(110, 210, 216) : Neon.Tone(28, 68, 72);
                }
                if (Neon.Mono)
                {
                    offFill = onFill = Field;
                    offRim = Checked ? (over == 0 ? Faint : Brim) : White;
                    offInk = Checked ? (over == 0 ? White : Faint) : White;
                    onRim = Checked ? Cyan : (over == 1 ? Faint : Brim);
                    onInk = Checked ? OnInk : (over == 1 ? White : Faint);
                    if (Checked) onFill = Cyan;
                }
                if (Dimmed)
                {
                    offFill = Checked ? Field : Neon.Tone(52, 22, 32);
                    offRim = Checked ? Neon.Tone(52, 22, 32) : Brim;
                    onFill = Checked ? Deep : Field;
                    onRim = Checked ? DeepEdge : Neon.Tone(52, 22, 32);
                    offInk = onInk = Neon.Tone(112, 94, 104);
                }
                if (!Enabled) { offFill = onFill = Field; offRim = onRim = Neon.Tone(52, 22, 32); offInk = onInk = Neon.Tone(112, 94, 104); }
                TextFormatFlags centre = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                using (GraphicsPath plate = Cut(off, 0, 0, 0, 5 * s))
                {
                    using (Brush fill = new SolidBrush(offFill)) graphics.FillPath(fill, plate);
                    using (Pen pen = new Pen(offRim, line)) graphics.DrawPath(pen, plate);
                }
                using (GraphicsPath plate = Cut(on, 0, 0, 5 * s, 0))
                {
                    using (Brush fill = new SolidBrush(onFill)) graphics.FillPath(fill, plate);
                    using (Pen pen = new Pen(onRim, line)) graphics.DrawPath(pen, plate);
                }
                TextRenderer.DrawText(graphics, Lingo.Of("OFF"), small, Rectangle.Round(off), offInk, centre);
                TextRenderer.DrawText(graphics, Lingo.Of("ON"), small, Rectangle.Round(on), onInk, centre);
                if (Marked || Spotted(this)) using (GraphicsPath mark = MarkPath(s)) FocusMark(graphics, mark, s, Spotted(this));
                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
                int room = NameRoom;
                string words = Lingo.Of(Text), hinted = Lingo.Of(Hint);
                TextRenderer.DrawText(graphics, words, Font, new Rectangle(0, 0, room, Height), Enabled && !Dimmed ? Rose : Faint, flags);
                if (Hint == null) return;
                TextFormatFlags measure = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                int after = TextRenderer.MeasureText(graphics, words, Font, Size.Empty, measure).Width + (int)(10 * s);
                Font hint = HintFont ?? Font;
                if (after + TextRenderer.MeasureText(graphics, hinted, hint, Size.Empty, measure).Width <= room) TextRenderer.DrawText(graphics, hinted, hint, new Rectangle(after, 0, room - after, Height), Faint, flags);
            }
        }
    }
}
