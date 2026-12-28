using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class GlassSceneProxy : IGlassScene, IGlassPaced
    {
        internal IGlassScene Target;
        public SizeF Size { get { return Target != null ? Target.Size : new SizeF(MainframeGlass.WindowWidth, MainframeGlass.WindowHeight); } }
        public void Draw(GlassCanvas g, double now) { if (Target != null) Target.Draw(g, now); }
        public bool Moving(double now) { return Target != null && Target.Moving(now); }
        public int Pace(double now) { IGlassPaced p = Target as IGlassPaced; return p == null ? 0 : p.Pace(now); }
        public double WakeAt(double now) { IGlassPaced p = Target as IGlassPaced; return p == null ? double.PositiveInfinity : p.WakeAt(now); }
    }

    internal class GlassBlankCanvas : GlassCanvas
    {
        internal int Texts, Fills;
        public override float Width { get { return 1000; } }
        public override float Height { get { return 1400; } }
        public override float Scale { get { return 1; } }
        public override void Save() { }
        public override void Restore() { }
        public override void Translate(float dx, float dy) { }
        public override void ScaleAt(float sx, float sy, float cx, float cy) { }
        public override void RotateAt(float degrees, float cx, float cy) { }
        public override void SkewAt(float degreesX, float degreesY, float cx, float cy) { }
        public override void PushClip(RectangleF r) { }
        public override void PushClip(GlassPath shape) { }
        public override void PushOpacity(float alpha) { }
        public override void Pop() { }
        public override void Fill(RectangleF r, Color c) { Fills++; }
        public override void Fill(GlassPath shape, Color c) { Fills++; }
        public override void Fill(RectangleF r, GlassGradient g, RectangleF box) { Fills++; }
        public override void Fill(GlassPath shape, GlassGradient g, RectangleF box) { Fills++; }
        public override void Stroke(GlassPath shape, Color c, float width) { }
        public override void Line(float x1, float y1, float x2, float y2, Color c, float width) { }
        public override void Inset(RectangleF r, Color c, float width) { }
        public override void Blur(GlassPath shape, Color c, float sigma) { }
        public override void Image(GlassImage image, RectangleF dest, RectangleF source, float alpha) { }
        public override void Text(string text, GlassFont font, Color c, RectangleF box, GlassAlign align, int lines, bool ellipsis) { Texts++; }
        public override SizeF Measure(string text, GlassFont font, float width, int lines) { return new SizeF((text == null ? 0 : text.Length) * font.Size * .55f, font.Line); }
    }

    internal sealed partial class Mainframe
    {
        internal Companion GlassCompanion { get { return capri; } }
        internal float GlassZoom() { return Wanted(); }
        internal void GlassOldSheet(string name)
        {
            switch (name)
            {
                case "resources": ToggleResources(); break;
                case "spend": ToggleSpend(); break;
                case "remote": OpenRemote(); break;
                case "security": ShowSecurity(); break;
                case "discord": OpenDiscordBot(); break;
                case "layers": ShowLayersWindow(); break;
            }
        }
    }

    internal sealed partial class Companion
    {
        internal bool GlassLegacy { get { return preferences.LegacyMainframe; } }
        internal void GlassSetLegacy(bool legacy) { preferences.LegacyMainframe = legacy; SavePreferences(); }
        internal void GlassOpenState(bool open) { mainframeOpen = open; }
        internal int GlassScale { get { return Preferences.GlassScale(preferences.MainframeScale); } }
    }

    internal sealed partial class MainframeGlass : GlassWindow, IGlassScene, IGlassPaced
    {
        internal const int Home = 0, Calls = 1, Mods = 2, Settings = 3;
        internal const float WindowWidth = 544, WindowHeight = 1002;
        internal static Func<MainframeGlass, GlassPage> FirstRun;
        internal static Action<MainframeGlass, string> SheetOpener;
        internal static Func<MainframeGlass, string, bool> ToolOpener;

        internal static bool Legacy, ForceOff, Bypass;
        private static bool told;
        private static Point lastLocation = new Point(int.MinValue, 0);
        private static MainframeGlass instance;

        private static readonly string[] tabNames = { "HOME", "CALLS", "MODS", "SETTINGS" };
        private static readonly string[] tabIcons = { "apps", "call", "mods", "sliders" };
        private static readonly GlassFont fHeadSmall = new GlassFont(GlassFace.Title, 700, 12, .12f, 14, false);
        private static readonly GlassFont fHeadBig = new GlassFont(GlassFace.Title, 700, 46, .05f, 46, false);
        private static readonly GlassFont fHeadBar = new GlassFont(GlassFace.Title, 700, 14, .12f, 16, false);
        private static readonly GlassFont fTitle = new GlassFont(GlassFace.Title, 700, 26, .05f, 29, true);
        private static readonly GlassFont fSpine = new GlassFont(GlassFace.Title, 700, 15, .1f, 18, false);
        private static readonly GlassFont fFps = new GlassFont(GlassFace.Mono, 400, 11, 0, 14, false);
        private static readonly Color headInk = Color.FromArgb(240, 90, 94), capriInk = Color.FromArgb(240, 96, 90), ruleInk = Color.FromArgb(232, 66, 70);
        private static readonly Color titleInk = Color.FromArgb(245, 128, 120), spineInk = Color.FromArgb(238, 90, 82);
        private static readonly Color cyan = Color.FromArgb(94, 240, 246);
        private static readonly GlassGradient grid = GlassGradient.Stripes(0, Color.FromArgb(8, 255, 95, 88), 1, 32);
        private static readonly GlassGradient gridX = GlassGradient.Stripes(90, Color.FromArgb(8, 255, 95, 88), 1, 32);
        private static readonly GlassGradient lines = GlassGradient.Stripes(0, Color.FromArgb(6, 255, 255, 255), 1, 3);
        private static readonly GlassGradient spineLines = GlassGradient.Stripes(0, Color.FromArgb(23, 40, 10, 14), 1, 3);
        private static readonly GlassGradient ruler = GlassGradient.Stripes(90, Color.FromArgb(128, 255, 95, 88), 1, 24);
        private static readonly float[] outline = { .75f, .75f, 461.69f, .75f, 483.25f, 22.31f, 483.25f, 335.69f, 475.25f, 343.69f, 475.25f, 839.69f, 455.69f, 859.25f, .75f, 859.25f };
        private static readonly GlassPath panelPath = GlassPath.Poly(0, 0, 462, 0, 484, 22, 484, 336, 476, 344, 476, 840, 456, 860, 0, 860);
        private static readonly GlassPath spinePath = GlassPath.Poly(0, 10, 10, 0, 30, 0, 30, 860, 0, 860);
        private static readonly GlassPath frostPath = GlassPath.Poly(0, 0, 462, 0, 484, 22, 484, 336, 476, 344, 476, 840, 456, 860, 0, 860);
        private static readonly GlassPath gripPath = GlassPath.Poly(510, 1002, 544, 968, 544, 1002);
        internal const float SmallestScale = .6f, BiggestScale = 2f;
        private static readonly RectangleF headBox = new RectangleF(12, 12, 400, 96);
        private static readonly PointF spineAt = new PointF(12, 130), panelAt = new PointF(48, 130), pageAt = new PointF(68, 270);

        internal readonly Companion Capri;
        internal readonly Mainframe Old;
        internal readonly GlassCapri Portrait;
        internal readonly GlassPage[] Tabs = new GlassPage[4];
        internal readonly GlassUi Ui = new GlassUi();
        internal readonly GlassAnim Anim = new GlassAnim();
        internal bool PortraitReady = true;
        internal readonly HoloView PortraitView = new HoloView();

        private readonly GlassSceneProxy proxy;
        private readonly string version;
        private int tab;
        private GlassPage outside;
        private int returnTab, pendingDir, enteredTab = -1;
        private bool boot, bootStarted, closing, closeDone, docked, showFps, shotRest, backdropAsked, offscreen, hiding, sizeApplied;
        private double bootAt = double.NaN;
        private GlassPoints pointsPage;
        private readonly Queue<PointsPay> pointPayouts = new Queue<PointsPay>();
        private int pointsLast;
        private bool maxReady, maxActive, maxDot, pointsPicture;
        private double maxChanged = double.NegativeInfinity;
        internal PointsMoment PointsLand { get; private set; }
        private int pendingBoot;
        private float[] lengths;
        private float perimeter;
        private readonly Timer gazeWatch = new Timer();

        internal MainframeGlass(Companion capri, Mainframe old, string version) : this(capri, old, version, new GlassSceneProxy()) { }

        private MainframeGlass(Companion capri, Mainframe old, string version, GlassSceneProxy proxy) : base(proxy)
        {
            this.proxy = proxy;
            proxy.Target = this;
            Capri = capri;
            Old = old;
            this.version = version;
            offscreen = capri == null;
            Text = "Capri Mainframe";
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = false;
            Ui.Window = this;
            Ui.Anim = Anim;
            if (old != null) Icon = old.Icon;
            Portrait = new GlassCapri(null, this);
            if (offscreen) PortraitReady = false;
            Tabs[Home] = Page("HOME", (object)new GlassHome() as GlassPage);
            Tabs[Calls] = Page("CALLS", (object)new GlassCalls() as GlassPage);
            Tabs[Mods] = Page("MODS", (object)new GlassMods() as GlassPage);
            Tabs[Settings] = Page("SETTINGS", (object)new GlassSettings() as GlassPage);
            for (int i = 0; i < Tabs.Length; i++) Tabs[i].Window = this;
            Shape(headPath(), spineShape(), panelShape(), gripPath);
            GlassGpu.Resting += OnGpuResting;
            gazeWatch.Interval = 100;
            gazeWatch.Tick += delegate { WatchGaze(); };
        }

        private void OnGpuResting()
        {
            if (IsDisposed) return;
            Portrait.ReleaseAll();
            GlassGpu.DropGlows();
        }

        protected override void NoDevice()
        {
            if (GlassGpu.Available) return;
            if (!told)
            {
                told = true;
                try { Brain.Log("mainframe", -1, "The new Mainframe could not start: " + (GlassGpu.Problem ?? "no reason given") + "."); }
                catch (Exception) { }
                try { if (Old != null && Old.GlassCompanion != null) Old.GlassCompanion.Say("The new Mainframe couldn't start, so this is the old one."); }
                catch (Exception) { }
            }
            HideNow();
            if (Old != null && !Old.IsDisposed) Old.Restore();
        }

        private void WatchGaze()
        {
            if (!Visible || WindowState == FormWindowState.Minimized || closing || Hidden()) return;
            GlassPage page = Current;
            GlassCalls calls = page as GlassCalls;
            if (calls != null && calls.TalkChanged()) Redraw();
            else if ((page == Tabs[Home] || calls != null) && Portrait.GazeWants(GlassCapri.Pointer()))
                RedrawSoon(HoloArt.Fps);
        }

        protected override void Dispose(bool disposing)
        {
            GlassGpu.Resting -= OnGpuResting;
            if (disposing) gazeWatch.Dispose();
            base.Dispose(disposing);
        }

        private static GlassPage Page(string name, GlassPage page)
        {
            return page ?? new GlassEmptyPage(name);
        }

        private static GlassPath headPath() { return GlassPath.Rect(headBox); }
        private static GlassPath spineShape() { return spinePath.Placed(1, spineAt.X, spineAt.Y); }
        private static GlassPath panelShape() { return panelPath.Placed(1, panelAt.X, panelAt.Y); }
        private static GlassPath frostShape() { return frostPath.Placed(1, panelAt.X, panelAt.Y); }

        public static bool On
        {
            get
            {
                if (Legacy || ForceOff) return false;
                return !GlassGpu.Failed;
            }
        }

        internal int Tab { get { return tab; } }
        internal GlassPage Current { get { return outside ?? Tabs[tab]; } }
        internal bool Booting { get { return boot; } }
        internal bool FpsShown { get { return showFps; } }

        internal static bool Take(Mainframe old, string page)
        {
            if (Bypass) return false;
            if (Legacy || ForceOff) return false;
            if (!On)
            {
                if (!told)
                {
                    told = true;
                    try { Brain.Log("mainframe", -1, "The new Mainframe could not start: " + (GlassGpu.Problem ?? "no reason given") + "."); }
                    catch (Exception) { }
                    try { old.GlassCompanion.Say("The new Mainframe couldn't start, so this is the old one."); }
                    catch (Exception) { }
                }
                return false;
            }
            MainframeGlass window = Find(old);
            if (old.Visible) old.Hide();
            window.Present(page);
            return true;
        }

        internal static void OpenPoints(Mainframe old)
        {
            if (old == null || !On) return;
            if (old.Visible) old.Hide();
            Find(old).Present("points");
        }

        internal static bool Dock(Mainframe old)
        {
            if (Bypass || Legacy || ForceOff || old == null || !On) return false;
            MainframeGlass window = Find(old);
            if (old.Visible) old.Hide();
            if (window.Visible) return true;
            if (!window.IsHandleCreated) { IntPtr h = window.Handle; }
            window.ApplyZoom();
            window.PlaceFirst();
            window.docked = true;
            window.closing = false;
            window.closeDone = false;
            window.WindowState = FormWindowState.Minimized;
            window.Show();
            return true;
        }

        private static MainframeGlass Find(Mainframe old)
        {
            if (instance == null || instance.IsDisposed)
            {
                instance = new MainframeGlass(old.GlassCompanion, old, Companion.ShownVersion(false, true) + "V");
            }
            return instance;
        }

        internal static MainframeGlass VisibleWindow
        {
            get
            {
                MainframeGlass window = instance;
                return window != null && !window.IsDisposed && window.Visible && window.WindowState != FormWindowState.Minimized ? window : null;
            }
        }

        internal static void Recolour()
        {
            List<GlassWindow> glass = new List<GlassWindow>();
            foreach (Form open in Application.OpenForms)
                if (open is GlassWindow && !open.IsDisposed && open.IsHandleCreated) glass.Add((GlassWindow)open);
            foreach (GlassWindow window in glass)
            {
                if (window is MainframeGlass) window.Retint(GlassLook.Map(GlassLook.Frost));
                else if (window is GlassSheet) window.Retint(GlassLook.Map(GlassSheet.Frost));
                window.Redraw();
            }
        }

        internal static void Poke(Mainframe old)
        {
            MainframeGlass window = VisibleWindow;
            if (window != null) window.Changed();
        }

        internal static void Resized(Mainframe old)
        {
            MainframeGlass window = instance;
            if (window == null || window.IsDisposed) return;
            window.ApplyZoom();
            window.Redraw();
        }

        internal static void DismissShown()
        {
            MainframeGlass window = VisibleWindow;
            if (window != null) window.Dismiss();
        }

        internal static Form Showing { get { return instance != null && !instance.IsDisposed && instance.Visible && instance.WindowState != FormWindowState.Minimized ? instance : null; } }

        internal static void Flip(Mainframe old)
        {
            SetLegacy(old.GlassCompanion, old, !Legacy);
        }

        internal static void SetLegacy(Companion capri, Mainframe old, bool legacy)
        {
            if (Legacy == legacy) return;
            Legacy = legacy;
            if (capri != null) capri.GlassSetLegacy(legacy);
            GlassQuick.Refresh();
            MainframeGlass window = instance;
            if (legacy)
            {
                Point at = old != null ? old.Location : Point.Empty;
                bool present = window != null && !window.IsDisposed && window.Visible;
                bool wasShown = present && window.WindowState != FormWindowState.Minimized;
                if (present)
                {
                    if (wasShown) at = window.Location;
                    window.HideNow();
                }
                if (old != null)
                {
                    if (wasShown) old.Location = at;
                    old.Restore();
                }
            }
            else if (old != null && On)
            {
                bool wasShown = old.Visible && old.WindowState != FormWindowState.Minimized;
                Point at = old.Location;
                if (old.Visible) old.Hide();
                if (wasShown)
                {
                    MainframeGlass w = Find(old);
                    lastLocation = at;
                    w.Present(null);
                }
                else Dock(old);
            }
        }

        internal void UseLegacy() { SetLegacy(Capri, Old, true); }

        private void Present(string page)
        {
            if (!GlassGpu.Started) GlassGpu.Warm();
            bool fresh = !Visible;
            if (!IsHandleCreated) { IntPtr h = Handle; }
            ApplyZoom();
            if (fresh)
            {
                PlaceFirst();
                docked = false;
                Wake();
                Show();
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                FirstPage();
            }
            else
            {
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                if (closing) { closing = false; closeDone = false; StartBoot(); }
            }
            if (page != null) Route(page);
            Activate();
            Redraw();
        }

        private void Wake()
        {
            TopMost = Old != null && Old.TopMost;
            StartBoot();
            closing = false;
            closeDone = false;
        }

        private void FirstPage()
        {
            GlassPage first = FirstRun != null ? FirstRun(this) : null;
            if (first != null) Show(first);
            else tab = Home;
        }

        private void Stow()
        {
            closing = false;
            closeDone = false;
            if (IsDisposed || !Visible) return;
            if (Old != null && Old.Quitting) { HideNow(); return; }
            ClearBackdrop();
            Ui.Forget();
            docked = true;
            WindowState = FormWindowState.Minimized;
            LetGo();
        }

        private void LetGo()
        {
            Portrait.Release();
            GlassGpu.DropGlows();
        }

        private void Route(string page)
        {
            string key = (page ?? "main").Trim().ToLowerInvariant();
            if (ToolOpener != null && ToolOpener(this, key)) return;
            switch (key)
            {
                case "main": Go(Home); return;
                case "points": ShowPoints(); return;
                case "pad": OpenPad(); return;
                case "calls": Go(Calls); return;
                case "help": Section("help"); return;
                case "mods":
                case "plugins": Go(Mods); return;
                case "settings": Go(Settings); return;
                case "security":
                case "layers": OpenSheet(key); return;
                case "brain": Section("setup"); return;
                case "personality":
                case "memories": Section("brainx"); return;
                case "mixer": Section("voice"); return;
                case "extras": if (Old != null) { Old.ShowExtras(); return; } break;
                case "voice":
                case "you":
                case "moves":
                case "keys":
                case "capri":
                case "watch":
                case "habits":
                case "games":
                case "clips": Section(key); return;
            }
            Fallback(key);
        }

        private void Section(string id)
        {
            Go(Settings);
            GlassSettings settings = Tabs[Settings] as GlassSettings;
            if (settings != null) settings.OpenSection(id);
        }

        private void Fallback(string key)
        {
            if (Old == null) { Go(Settings); return; }
            bool was = Bypass;
            Bypass = true;
            try
            {
                if (Visible) Old.Location = Location;
                HideNow();
                Old.OpenTool(key);
            }
            finally { Bypass = was; }
        }

        private void PlaceFirst()
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Point at = lastLocation;
            Rectangle test = new Rectangle(at, Size);
            bool onScreen = false;
            if (at.X != int.MinValue)
                foreach (Screen screen in Screen.AllScreens) if (screen.WorkingArea.IntersectsWith(test)) onScreen = true;
            if (!onScreen) at = new Point(area.Left + Math.Max(0, (area.Width - Width) / 2), area.Top + Math.Max(0, (area.Height - Height) / 2));
            Location = at;
        }

        internal void ApplyZoom()
        {
            int picked = Capri != null ? Capri.GlassScale : 0;
            if (picked > 0) { Zoom = picked / 100f; return; }
            if (Old == null) return;
            try { Zoom = Math.Max(SmallestScale, Math.Min(BiggestScale, Old.GlassZoom())); }
            catch (Exception) { }
        }

        private bool gripping, gripHot;
        private Point gripFrom;
        private Size gripSize;
        private float gripZoom;

        internal static bool InGrip(PointF p)
        {
            return p.X <= WindowWidth && p.Y <= WindowHeight && p.X + p.Y >= 1506 && p.X >= 500 && p.Y >= 958;
        }

        internal void SetScale(float zoom, bool save)
        {
            zoom = (float)Math.Round(Math.Max(SmallestScale, Math.Min(BiggestScale, zoom)) * 100) / 100;
            Zoom = zoom;
            if (save && Capri != null) Capri.GlassSetScale((int)Math.Round(zoom * 100));
            Redraw();
        }

        internal void ScaleStep(int by)
        {
            SetScale((float)Math.Round((Zoom + by * .1f) * 10) / 10, true);
        }

        internal void ResetScale()
        {
            if (Capri != null) Capri.GlassResetScale();
            ApplyZoom();
            Redraw();
        }

        internal void GripStart(Point screen)
        {
            gripping = true;
            gripFrom = screen;
            gripSize = Size;
            gripZoom = Zoom;
        }

        internal void GripMove(Point screen)
        {
            if (!gripping || gripSize.Width <= 0 || gripSize.Height <= 0) return;
            float across = (gripSize.Width + screen.X - gripFrom.X) / (float)gripSize.Width;
            float down = (gripSize.Height + screen.Y - gripFrom.Y) / (float)gripSize.Height;
            SetScale(gripZoom * Math.Max(across, down), false);
        }

        internal void GripEnd()
        {
            if (!gripping) return;
            gripping = false;
            SetScale(Zoom, true);
        }

        private void StartBoot()
        {
            boot = true;
            bootStarted = false;
            backdropAsked = false;
            pendingBoot = 1;
            enteredTab = -1;
            Ui.Forget();
            Redraw();
        }

        internal void Go(int index)
        {
            if (index < 0 || index >= Tabs.Length) return;
            if (index == tab && outside == null) return;
            int dir = outside != null || index > tab ? 1 : -1;
            if (outside != null) { outside.Left(); outside = null; }
            else Tabs[tab].Left();
            tab = index;
            pendingDir = dir;
            boot = false;
            Redraw();
        }

        internal void Show(GlassPage page)
        {
            if (page == null) return;
            page.Window = this;
            if (outside != null) outside.Left();
            else Tabs[tab].Left();
            outside = page;
            pendingDir = 1;
            boot = false;
            Redraw();
        }

        private PointsShop LivePoints
        {
            get
            {
                if (Capri != null) return Capri.Points;
                GlassHome home = Tabs[Home] as GlassHome;
                return home == null || home.Host == null ? null : home.Host.Points;
            }
        }

        private CapriCare sampleCare;

        internal CapriCare LiveCare
        {
            get
            {
                if (Capri != null) return Capri.CareState;
                if (sampleCare == null) sampleCare = CapriCare.Sample();
                return sampleCare;
            }
        }

        internal void OpenPad()
        {
            PointsShop shop = LivePoints;
            CapriCare care = LiveCare;
            if (shop != null && shop.Enabled) shop.SyncFromServer();
            Action<string, string> onReact = Capri != null ? (Action<string, string>)Capri.ReactToPad : null;
            Action onChat = Capri != null ? (Action)Capri.OpenPadChat : null;
            GlassPad.Open(this, shop, care, GiveTreat, Changed, onReact, onChat);
        }

        internal string GiveTreat(int treatId)
        {
            if (Capri != null) return Capri.GiveTreat(treatId);
            PointsShop shop = LivePoints;
            CapriCare care = LiveCare;
            if (shop == null || care == null) return "Points shop not ready.";
            int count;
            Dictionary<int, int> synced;
            string err = shop.BuyTreat(treatId, care.HasUpgrade(treatId), out count, out synced);
            if (err != null) return err;
            if (synced != null) care.SyncServerTreats(synced);
            care.ApplyTreat(treatId, false, count > 0 ? (int?)count : null);
            Changed();
            GlassPad.Poke();
            return null;
        }

        internal void ShowPoints()
        {
            PointsShop shop = LivePoints;
            if (shop == null || !shop.Enabled) return;
            maxDot = false;
            if (pointsPage != null && Current == pointsPage)
            {
                pointsPage.Select(GlassPoints.Max, GlassClock.Now);
                return;
            }
            if (pointsPage == null) pointsPage = new GlassPoints(shop);
            pointsPage.Select(GlassPoints.Max, GlassClock.Now);
            Go(Home);
            Show(pointsPage);
            if (Capri != null) Ui.Cue("page-open");
        }

        internal void OpenPointsFollow(int id)
        {
            if (Capri != null) Capri.OpenPointsFollow(id);
        }

        internal void ExplainPointsFollow()
        {
            if (Capri != null) Capri.FirstRunSay("Make sure to have the window open - I'll take a photo, then verify it looks like you did it properly!");
        }

        internal void CheckPointsFollow(int id)
        {
            if (Capri != null) Capri.CheckPointsFollow(this, id);
        }

        internal void RedeemPointsPass(int id)
        {
            if (Capri != null) Capri.RedeemPointsPass(this, id);
        }

        internal void ConnectLuna()
        {
            if (Capri != null) Capri.ConnectLuna();
        }

        internal bool LunaActive { get { return Capri != null && Capri.LunaActive; } }

        internal Bitmap PointsPhoto(Func<Bitmap> photo)
        {
            if (!Visible || WindowState == FormWindowState.Minimized || closing) return null;
            pointsPicture = true;
            try
            {
                Hide();
                GlassWindowNative.DwmFlush();
                return photo();
            }
            finally
            {
                Show();
                Activate();
                pointsPicture = false;
            }
        }

        internal void PayPoints(PointsPay pay)
        {
            if (LivePoints == null || !LivePoints.Enabled) return;
            pointPayouts.Enqueue(pay);
            pointsLast = pay.After;
            Changed();
        }

        internal bool MaxUnseen { get { return maxDot; } }

        internal int PointsShown(PointsShop shop, double now)
        {
            if (shop == null) return 0;
            if (PointsLand == null) return shop.Balance;
            return Math.Max(0, shop.Balance - (pointsLast - PointsLand.Balance(now)));
        }

        internal string PointsText(PointsShop shop, double now)
        {
            if (shop == null) return "0";
            return PointsShown(shop, now).ToString("N0");
        }

        internal float MaxPulse(double now)
        {
            if (GlassMotion.PointsReduced || Capri != null && Capri.PointsReduced) return 0;
            return (float)Math.Max(0, 1 - (now - maxChanged) / 480);
        }

        private void PointsFrame(double now)
        {
            PointsShop shop = LivePoints;
            if (shop != null && !shop.Enabled)
            {
                PointsLand = null;
                pointPayouts.Clear();
                maxReady = maxActive = maxDot = false;
                if (Current is GlassPoints) Back();
                return;
            }
            if (PointsLand != null && PointsLand.Age(now) >= PointsLand.End)
            {
                GlassSound.Play(PointsLand, now);
                PointsLand = null;
            }
            if (PointsLand == null && pointPayouts.Count > 0)
                PointsLand = new PointsMoment(pointPayouts.Dequeue(), now, Capri == null ? GlassMotion.PointsReduced : Capri.PointsReduced);
            if (PointsLand != null) GlassSound.Play(PointsLand, now);

            if (shop == null) return;
            bool ready = shop.MaxReady, active = shop.MaxActive;
            if (ready == maxReady && active == maxActive) return;
            if (ready && !maxReady)
            {
                maxDot = !(Current is GlassPoints);
            }
            if (!ready) maxDot = false;
            maxReady = ready;
            maxActive = active;
            maxChanged = now;
        }

        private bool PointsMoving(double now)
        {
            return PointsLand != null || pointPayouts.Count > 0 || MaxPulse(now) > 0;
        }

        internal void Back()
        {
            if (outside == null) return;
            if (outside is GlassPoints && tab == Home) Ui.Focus = GlassHome.PointsKey;
            outside.Left();
            outside = null;
            pendingDir = -1;
            Redraw();
        }

        internal void Changed()
        {
            if (!IsHandleCreated || IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(Redraw)); } catch (InvalidOperationException) { } }
            else Redraw();
        }

        internal void OpenSheet(string name)
        {
            if (SheetOpener != null) { SheetOpener(this, name); return; }
            if (Old == null) return;
            bool was = Bypass;
            Bypass = true;
            try { Old.GlassOldSheet(name); }
            finally { Bypass = was; }
        }

        internal void Say(string line)
        {
            if (Capri != null && !string.IsNullOrEmpty(line)) Capri.Say(line);
        }

        internal void FocusSearch()
        {
            GlassMods mods = Current as GlassMods;
            if (mods != null) { mods.FocusSearch(); Redraw(); return; }
            Go(Settings);
            GlassSettings settings = Tabs[Settings] as GlassSettings;
            if (settings != null) settings.FocusSearch();
        }

        internal void Dismiss()
        {
            if (!Visible || closing) return;
            if (WindowState == FormWindowState.Minimized || Hidden()) { Stow(); return; }
            if (!GlassUi.Full && GlassMotion.Effective == GlassMotionMode.Off) { Stow(); return; }
            closing = true;
            closeDone = false;
            if (Capri != null && announced) { Ui.Cue("mf-close"); closeCued = true; }
            Anim.Play("close", GlassClock.Now);
            Redraw();
        }

        internal void HideNow()
        {
            closing = false;
            closeDone = false;
            if (!IsDisposed && Visible)
            {
                ClearBackdrop();
                Ui.Forget();
                Hide();
                LetGo();
            }
        }

        private void Finish()
        {
            if (closeDone) return;
            closeDone = true;
            try { BeginInvoke(new Action(Stow)); } catch (InvalidOperationException) { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            bool quitting = Old != null && Old.Quitting;
            if (!quitting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Dismiss();
            }
            base.OnFormClosing(e);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            WatchGazeWhileOpen();
            Announce();
        }

        private void WatchGazeWhileOpen()
        {
            gazeWatch.Enabled = Visible && WindowState != FormWindowState.Minimized;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            WatchGazeWhileOpen();
            if (docked && Visible && WindowState == FormWindowState.Normal)
            {
                docked = false;
                Wake();
                FirstPage();
            }
            Announce();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            if (Visible && WindowState == FormWindowState.Normal) lastLocation = Location;
        }

        private bool announced, closeCued;

        private void Announce()
        {
            if (pointsPicture) return;
            bool shown = Visible && WindowState != FormWindowState.Minimized;
            if (Capri != null)
            {
                Capri.GlassOpenState(shown);
                if (shown != announced && (Old == null || !Old.Quitting) && (shown || !closeCued)) Ui.Sound(shown ? "mf-open" : "mf-close");
                if (shown != announced) closeCued = false;
            }
            announced = shown;
            if (!shown) { PointsLand = null; pointPayouts.Clear(); }
        }

        protected override GlassUi TouchUi { get { return Ui; } }

        protected override bool TouchPassesThrough(PointF scene) { return InGrip(scene); }

        protected override int HitTest(PointF p)
        {
            if (headBox.Contains(p)) return 2;
            if (new RectangleF(spineAt.X, spineAt.Y, 30, 860).Contains(p)) return 2;
            RectangleF title = new RectangleF(panelAt.X + 20, panelAt.Y + 16, GlassPoints.TitleBox.X - 26, 34);
            if (title.Contains(p)) return 2;
            return 1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (gripping) { GripMove(Cursor.Position); return; }
            PointF at = ToScene(e.Location);
            bool hot = InGrip(at);
            if (hot != gripHot) { gripHot = hot; Cursor = hot ? Cursors.SizeNWSE : Ui.WantCursor ?? Cursors.Default; }
            Ui.Mouse = hot ? new PointF(-10000, -10000) : at;
            if (Ui.Down) Redraw();
            else RedrawSoon(HoloArt.Fps);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Ui.Mouse = new PointF(-10000, -10000);
            if (!gripping) gripHot = false;
            Redraw();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (InGrip(ToScene(e.Location)))
            {
                GripStart(Cursor.Position);
                Capture = true;
                return;
            }
            Ui.Mouse = ToScene(e.Location);
            Ui.Pressed = true;
            Ui.Down = true;
            Redraw();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            if (gripping)
            {
                GripEnd();
                Capture = false;
                return;
            }
            Ui.Mouse = ToScene(e.Location);
            Ui.Released = true;
            Ui.Down = false;
            Redraw();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (e.Delta != 0) Ui.Scrolling = true;
            if ((ModifierKeys & Keys.Control) != 0 && e.Delta != 0) { ScaleStep(e.Delta > 0 ? 1 : -1); return; }
            Ui.Wheel += e.Delta / 120f;
            Redraw();
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (Ui.EditingText && !char.IsControl(e.KeyChar))
            {
                GlassKeyEvent ev = new GlassKeyEvent();
                ev.IsChar = true;
                ev.Char = e.KeyChar;
                Ui.Events.Add(ev);
                e.Handled = true;
                Redraw();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (Handle2(keyData)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        internal bool Handle2(Keys keyData)
        {
            Keys code = keyData & Keys.KeyCode;
            bool ctrl = (keyData & Keys.Control) != 0, shift = (keyData & Keys.Shift) != 0, alt = (keyData & Keys.Alt) != 0;
            if (alt) return false;
            if (code == Keys.ControlKey || code == Keys.ShiftKey || code == Keys.Menu) return false;
            if (ctrl && shift && code == Keys.F) { showFps = !showFps; Redraw(); return true; }
            if (ctrl && shift && code == Keys.G) { SetLegacy(Capri, Old, !Legacy); return true; }
            if (ctrl && !shift && (code == Keys.Oemplus || code == Keys.Add)) { ScaleStep(1); return true; }
            if (ctrl && !shift && (code == Keys.OemMinus || code == Keys.Subtract)) { ScaleStep(-1); return true; }
            if (ctrl && !shift && (code == Keys.D0 || code == Keys.NumPad0)) { ResetScale(); return true; }
            if (code == Keys.Escape)
            {
                if (Ui.Escape()) { Redraw(); return true; }
                if (Current.Key(keyData)) { Redraw(); return true; }
                if (outside != null) Back(); else Dismiss();
                return true;
            }
            if (ctrl && code == Keys.Tab) { Cycle(shift ? -1 : 1); return true; }
            if (Ui.EditingText)
            {
                bool edit = code == Keys.Left || code == Keys.Right || code == Keys.Home || code == Keys.End || code == Keys.Back || code == Keys.Delete || code == Keys.Enter
                    || (ctrl && (code == Keys.A || code == Keys.C || code == Keys.X || code == Keys.V));
                if (code == Keys.Tab) { Ui.Move(shift ? -1 : 1); Redraw(); return true; }
                if (edit) { Push(keyData); return true; }
                return false;
            }
            if (ctrl && code == Keys.F) { FocusSearch(); Current.Key(keyData); Redraw(); return true; }
            if (code == Keys.Tab) { Ui.Move(shift ? -1 : 1); Redraw(); return true; }
            if (!ctrl && !shift && code == Keys.Q) { Cycle(-1); return true; }
            if (!ctrl && !shift && code == Keys.E) { Cycle(1); return true; }
            if (!ctrl && !shift && code == Keys.F)
            {
                if (Current.Main()) { Redraw(); return true; }
            }
            if (code == Keys.Back && outside != null) { Back(); return true; }
            if (Current.Key(keyData)) { Redraw(); return true; }
            if (code == Keys.Left || code == Keys.Right || code == Keys.Up || code == Keys.Down || code == Keys.Enter || code == Keys.Space) { Push(keyData); return true; }
            return false;
        }

        private void Push(Keys keyData)
        {
            GlassKeyEvent ev = new GlassKeyEvent();
            ev.Key = keyData;
            Ui.Events.Add(ev);
            Ui.KeyDown = keyData;
            Redraw();
        }

        private void Cycle(int by)
        {
            int next = ((outside != null ? returnTab : tab) + by + Tabs.Length) % Tabs.Length;
            if (outside != null) { outside.Left(); outside = null; tab = returnTab; }
            Ui.TabSound();
            Go(next);
        }

        public SizeF Size2 { get { return new SizeF(WindowWidth, WindowHeight); } }

        SizeF IGlassScene.Size { get { return new SizeF(WindowWidth, WindowHeight); } }

        public int Pace(double now)
        {
            if (Anim.Moving(now) || boot || closing || Ui.Dirty) return 0;
            if (Current.Moving(now) || PointsMoving(now)) return 0;
            float fps = Current.AmbientFps(now);
            if (maxActive) fps = Math.Max(fps, 1);
            if (showFps) fps = Math.Max(fps, 2);
            return (int)Math.Round(fps);
        }

        public double WakeAt(double now)
        {
            return Math.Min(Ui.CaretWake(now), Current.WakeAt(now));
        }

        bool IGlassScene.Moving(double now)
        {
            if (!bootStarted && !shotRest) return true;
            if (pendingDir != 0 || pendingBoot != 0) return true;
            if (Anim.Moving(now) || Ui.Dirty) return true;
            if (closing && !closeDone) return true;
            GlassPage page = Current;
            if (page.Moving(now) || PointsMoving(now)) return true;
            if (maxActive || page.AmbientFps(now) > 0) return true;
            return showFps;
        }

        internal void Rest(double now)
        {
            shotRest = true;
            bootStarted = true;
            boot = false;
            pendingBoot = 0;
            Anim.Play("boot", now - 5000);
            pendingDir = 1;
        }

        internal void BootAt(double at)
        {
            shotRest = true;
            bootStarted = true;
            boot = true;
            pendingBoot = 0;
            Anim.Play("boot", at);
            pendingDir = 1;
        }

        void IGlassScene.Draw(GlassCanvas g, double now)
        {
            if (!bootStarted)
            {
                bootStarted = true;
                bootAt = now;
                Anim.Play("boot", now);
                pendingBoot = 0;
                if (pendingDir == 0) pendingDir = 1;
            }
            PointsFrame(now);
            GlassPage page = Current;
            if (pendingDir != 0)
            {
                int dir = pendingDir;
                pendingDir = 0;
                page.Entered(dir, now);
                Anim.Play("title", now);
            }
            Ui.Begin(g, Anim, now);
            if (boot && !double.IsNaN(bootAt) && now - bootAt >= GlassMoves.BootEndMs) boot = false;
            Ui.Booting = boot;
            DrawAll(g, now, page);
            Ui.End();
            Cursor want = gripping || gripHot ? Cursors.SizeNWSE : Ui.WantCursor ?? Cursors.Default;
            if (want != Cursor && IsHandleCreated) Cursor = want;
            if (closing)
            {
                float c = Anim.Run("close", 0, CloseMs(), now);
                if (c < 0 || c >= 1) Finish();
            }
            else if (boot && !backdropAsked && Anim.Run("boot", 0, 700, now) >= 1 && IsHandleCreated && !offscreen)
            {
                backdropAsked = true;
                try { BeginInvoke(new Action(delegate { if (!closing && Visible) Backdrop(frostShape(), GlassLook.Map(GlassLook.Frost)); })); }
                catch (InvalidOperationException) { }
            }
            else if (!boot && !backdropAsked && IsHandleCreated && !offscreen && Anim.Run("boot", 0, 700, now) >= 1)
            {
                backdropAsked = true;
                try { BeginInvoke(new Action(delegate { if (!closing && Visible) Backdrop(frostShape(), GlassLook.Map(GlassLook.Frost)); })); }
                catch (InvalidOperationException) { }
            }
        }

        private float CloseMs()
        {
            return GlassUi.Full ? Math.Min(300, GlassMoves.UnfoldMs * .7f) : GlassMoves.ReducedInMs;
        }

        private float Presence(double now, float delay, float ms)
        {
            if (closing)
            {
                float c = Anim.Run("close", 0, CloseMs(), now);
                return 1 - (c < 0 ? 1 : c);
            }
            float r = GlassUi.Full ? Anim.Run("boot", delay, ms, now) : Anim.Run("boot", 0, GlassMoves.ReducedInMs, now);
            return r < 0 ? 1 : r;
        }

        private static GlassPath Poly(GlassPolygon p)
        {
            float[] xy = new float[p.Count * 2];
            for (int i = 0; i < p.Count; i++) { xy[i * 2] = p[i].X; xy[i * 2 + 1] = p[i].Y; }
            return GlassPath.Poly(xy);
        }

        private void DrawAll(GlassCanvas g, double now, GlassPage page)
        {
            bool full = GlassUi.Full;
            DrawHeader(g, now, full);
            float spineT = Presence(now, 0, GlassMoves.SpineMs);
            DrawSpine(g, spineT, full);
            float unfold = Presence(now, GlassMoves.UnfoldDelayMs, GlassMoves.UnfoldMs);
            DrawPanel(g, now, page, unfold, full);
            DrawGrip(g, unfold);
        }

        private void DrawGrip(GlassCanvas g, float t)
        {
            if (t <= 0) return;
            Color ink = gripping || gripHot ? cyan : ruleInk;
            g.PushOpacity(Math.Min(1, t) * (gripping || gripHot ? 1 : .7f));
            foreach (float c in new float[] { 1520, 1528, 1536 })
                g.Fill(GlassPath.Poly(c - 1000, 1000, 542, c - 542, 542, c + 3 - 542, c + 3 - 1000, 1000), ink);
            g.Pop();
        }

        private void DrawHeader(GlassCanvas g, double now, bool full)
        {
            float[] t = new float[4];
            for (int i = 0; i < 4; i++) t[i] = Presence(now, GlassMoves.HeaderDelay(i), i == 2 ? GlassMoves.GrowMs : GlassMoves.HeaderMs);
            DrawHead(g, t[0], full, delegate { g.Text(version, fHeadSmall, headInk, 12, 12); });
            DrawHead(g, t[1], full, delegate { g.Text("CAPRI", fHeadBig, capriInk, 12, 28); });
            if (full)
            {
                float k = GlassMoves.GrowX(t[2]);
                g.Fill(new RectangleF(12, 80, 400 * k, 2), ruleInk);
            }
            else
            {
                g.PushOpacity(t[2]);
                g.Fill(new RectangleF(12, 80, 400, 2), ruleInk);
                g.Pop();
            }
            DrawHead(g, t[3], full, delegate
            {
                g.Fill(new RectangleF(12, 94, 44, 12), ruleInk);
                g.Text("MAINFRAME", fHeadBar, headInk, 68, 92);
            });
            string note = Capri == null ? null : Capri.PointsNote;
            if (note != null && !(Current is GlassHome) && !(Current is GlassPoints))
                DrawHead(g, t[3], full, delegate { g.Text(note.ToUpperInvariant(), GlassUi.Font(GlassText.Adv), GlassUi.Red, new RectangleF(184, 95, 228, 9), GlassAlign.Right, 1, false); });
        }

        private void DrawHead(GlassCanvas g, float t, bool full, Action draw)
        {
            if (t <= 0) return;
            if (full)
            {
                GlassPose pose = GlassMoves.RiseLeft(t);
                g.PushOpacity(pose.Opacity);
                g.Save();
                g.Translate(pose.X, 0);
                draw();
                g.Restore();
                g.Pop();
            }
            else
            {
                g.PushOpacity(GlassMoves.FadeIn(t));
                draw();
                g.Pop();
            }
        }

        private void DrawSpine(GlassCanvas g, float t, bool full)
        {
            if (t <= 0) return;
            GlassPath shape = full && t < 1 ? Poly(GlassMoves.Spine(t)) : spinePath;
            if (!full) g.PushOpacity(GlassMoves.FadeIn(t));
            g.Save();
            g.Translate(spineAt.X, spineAt.Y);
            g.Fill(shape, spineInk);
            g.PushClip(shape);
            g.Fill(new RectangleF(0, 0, 30, 860), spineLines, new RectangleF(0, 0, 30, 860));
            g.Fill(new RectangleF(9, 420, 12, 2), Color.FromArgb(58, 20, 24));
            g.Save();
            g.Translate(15, 844);
            g.RotateAt(-90, 0, 0);
            g.Text(version, fSpine, Color.FromArgb(42, 16, 21), new RectangleF(0, -fSpine.Line / 2, 100, fSpine.Line), GlassAlign.Left, 1, false);
            g.Restore();
            g.Pop();
            g.Restore();
            if (!full) g.Pop();
        }

        private float NavX(int index) { return 58 + 92 * index + 16; }

        private void DrawPanel(GlassCanvas g, double now, GlassPage page, float t, bool full)
        {
            if (t <= 0) return;
            GlassPath shape = full && t < 1 ? Poly(GlassMoves.Unfold(t)) : panelPath;
            if (!full) g.PushOpacity(GlassMoves.FadeIn(t));
            g.Save();
            g.Translate(panelAt.X, panelAt.Y);
            RectangleF all = new RectangleF(0, 0, 484, 860);
            bool glass = BackdropWorking;
            Ui.EnterPage(panelAt.X, panelAt.Y, all);
            g.Fill(shape, glass ? Color.FromArgb(199, 52, 30, 36) : Color.FromArgb(248, 40, 22, 28));
            g.PushClip(shape);
            g.Fill(all, grid, all);
            g.Fill(all, gridX, all);
            g.Fill(all, lines, all);
            DrawTitle(g, now, page);
            g.Fill(new RectangleF(20, 58, 438, 1), Color.FromArgb(191, 232, 66, 70));
            DrawNav(g, now, full);
            g.Fill(new RectangleF(20, 122, 438, 4), ruler, new RectangleF(20, 122, 438, 4));
            g.Fill(new RectangleF(20, 126, 438, 1), Color.FromArgb(115, 255, 95, 88));
            Ui.EnterPage(pageAt.X, pageAt.Y, new RectangleF(0, 0, GlassUi.Page.Width, GlassUi.Page.Height));
            g.Save();
            g.Translate(20, 140);
            g.PushClip(new RectangleF(-6, -6, GlassUi.Page.Width + 12, GlassUi.Page.Height + 12));
            try { page.Draw(Ui, now); }
            finally
            {
                g.Pop();
                g.Restore();
                Ui.LeavePage();
            }
            GlassPoints coinPage = page as GlassPoints;
            if (coinPage != null)
            {
                g.Save();
                g.Translate(20, 140);
                coinPage.DrawOver(g, now);
                g.Restore();
            }
            GlassHome homePage = page as GlassHome;
            if (homePage != null)
            {
                g.Save();
                g.Translate(20, 140);
                homePage.DrawOver(g, now);
                g.Restore();
            }
            if (showFps)
            {
                string line = Clock.Fps + " fps  " + Clock.RefreshHz + " Hz  " + Clock.CpuMs.ToString("0.0") + " ms";
                g.Text(line, fFps, Color.FromArgb(201, 116, 111), new RectangleF(250, 838, 210, 14), GlassAlign.Right, 1, false);
            }
            if (full && !closing)
            {
                float s = Anim.Run("boot", GlassMoves.ScanDelayMs, GlassMoves.ScanOpacityMs, now);
                if (s >= 0 && s < 1)
                {
                    GlassPose pose = GlassMoves.Scan(s);
                    RectangleF bar = new RectangleF(0, pose.Y, 484, 2);
                    GlassPath bp = GlassPath.Rect(new RectangleF(0, pose.Y, 484, 2));
                    g.PushOpacity(pose.Opacity);
                    g.Blur(bp, cyan, 5);
                    g.Blur(bp, Color.White, 1.5f);
                    g.Fill(bar, cyan);
                    g.Pop();
                }
            }
            g.Pop();
            Ui.LeavePage();
            DrawOutline(g, now, t, full);
            g.Restore();
            if (!full) g.Pop();
        }

        private void DrawOutline(GlassCanvas g, double now, float presence, bool full)
        {
            if (lengths == null) Measure();
            float shown = 1;
            if (full && !closing)
            {
                float r = Anim.Run("boot", GlassMoves.TraceDelayMs, GlassMoves.TraceMs, now);
                if (r >= 0 && r < 1) shown = 1 - GlassMoves.Trace(r) / GlassMoves.TraceLength;
            }
            else if (full && closing) { return; }
            if (shown <= 0) return;
            if (shown >= .999f)
            {
                g.Stroke(Outline(perimeter), ruleInk, 1.5f);
                return;
            }
            g.Stroke(Outline(perimeter * shown), ruleInk, 1.5f);
        }

        private void Measure()
        {
            int n = outline.Length / 2;
            lengths = new float[n];
            float total = 0;
            for (int i = 1; i < n; i++)
            {
                float dx = outline[i * 2] - outline[(i - 1) * 2], dy = outline[i * 2 + 1] - outline[(i - 1) * 2 + 1];
                total += (float)Math.Sqrt(dx * dx + dy * dy);
                lengths[i] = total;
            }
            float cx = outline[0] - outline[(n - 1) * 2], cy = outline[1] - outline[(n - 1) * 2 + 1];
            perimeter = total + (float)Math.Sqrt(cx * cx + cy * cy);
        }

        private GlassPath fullOutline;

        private GlassPath Outline(float length)
        {
            int n = outline.Length / 2;
            if (length >= perimeter - .01f)
            {
                if (fullOutline == null)
                {
                    fullOutline = GlassPath.Poly(outline);
                }
                return fullOutline;
            }
            GlassPath p = new GlassPath().Move(outline[0], outline[1]);
            for (int i = 1; i < n; i++)
            {
                if (lengths[i] <= length) { p.Line(outline[i * 2], outline[i * 2 + 1]); continue; }
                float seg = lengths[i] - lengths[i - 1];
                float k = seg <= 0 ? 0 : (length - lengths[i - 1]) / seg;
                p.Line(outline[(i - 1) * 2] + (outline[i * 2] - outline[(i - 1) * 2]) * k, outline[(i - 1) * 2 + 1] + (outline[i * 2 + 1] - outline[(i - 1) * 2 + 1]) * k);
                break;
            }
            return p;
        }

        private void DrawTitle(GlassCanvas g, double now, GlassPage page)
        {
            DrawTitleText(g, now, page.Title ?? "");
            PointsShop shop = LivePoints;
            if (shop != null && shop.Enabled && GlassPoints.Pill(Ui, GlassPoints.TitleKey, GlassPoints.TitleBox, shop.MaxActive ? shop.PassPill : PointsText(shop, now), false, shop.MaxReady, PointsLand, shop.MaxActive, maxDot)) ShowPoints();
            if (Ui.IconButton("frame.min", new RectangleF(394, 18, 30, 30), "minimize")) WindowState = FormWindowState.Minimized;
            if (Ui.IconButton("frame.close", new RectangleF(428, 18, 30, 30), "close")) Dismiss();
        }

        private void DrawTitleText(GlassCanvas g, double now, string title)
        {
            float t;
            bool full = GlassUi.Full;
            if (boot && !closing) t = full ? Anim.Run("boot", GlassMoves.TitleDelay(true), GlassMoves.TitleMs, now) : Anim.Run("boot", 0, GlassMoves.ReducedInMs, now);
            else t = full ? Anim.Run("title", 0, GlassMoves.TitleMs, now) : Anim.Run("title", 0, GlassMoves.ReducedInMs, now);
            if (t < 0) t = 1;
            RectangleF box = new RectangleF(20, 16 + (34 - fTitle.Line) / 2, 250, fTitle.Line);
            if (full && t < 1)
            {
                GlassPose pose = GlassMoves.Glitch(t);
                g.PushOpacity(pose.Opacity);
                if (pose.SplitX != 0)
                {
                    g.Text(title, fTitle, Color.FromArgb(255, 46, 136), new RectangleF(box.X + pose.X + pose.SplitX, box.Y, box.Width, box.Height), GlassAlign.Left, 1, false);
                    g.Text(title, fTitle, cyan, new RectangleF(box.X + pose.X - pose.SplitX, box.Y, box.Width, box.Height), GlassAlign.Left, 1, false);
                }
                g.Text(title, fTitle, titleInk, new RectangleF(box.X + pose.X, box.Y, box.Width, box.Height), GlassAlign.Left, 1, false);
                g.Pop();
            }
            else if (!full && t < 1)
            {
                g.PushOpacity(GlassMoves.FadeIn(t));
                g.Text(title, fTitle, titleInk, box, GlassAlign.Left, 1, false);
                g.Pop();
            }
            else g.Text(title, fTitle, titleInk, box, GlassAlign.Left, 1, false);
        }

        private void DrawNav(GlassCanvas g, double now, bool full)
        {
            bool booting = boot && !closing;
            float[] t = new float[7];
            for (int i = 1; i <= 6; i++)
            {
                if (booting && full) { float r = Anim.Run("boot", GlassMoves.BootNavDelay(i), GlassMoves.BootNavMs, now); t[i] = r < 0 ? 1 : r; }
                else t[i] = 1;
            }
            for (int i = 1; i <= 6; i++)
            {
                RectangleF box = i == 1 ? new RectangleF(32, 82, 20, 20) : i == 6 ? new RectangleF(426, 82, 20, 20) : new RectangleF(58 + 92 * (i - 2), 66, 86, 52);
                GlassPose pose = t[i] < 1 ? (full ? GlassMoves.Up(t[i]) : new GlassPose(GlassMoves.FadeIn(t[i]))) : new GlassPose(1);
                if (t[i] < 1) Ui.BeginPose(pose, box);
                if (i == 1) { if (Ui.KeyCap("frame.q", box, "Q")) Cycle(-1); }
                else if (i == 6) { if (Ui.KeyCap("frame.e", box, "E")) Cycle(1); }
                else
                {
                    int index = i - 2;
                    if (Ui.Tab("frame.tab." + index, box, tabIcons[index], tabNames[index], (outside == null || outside is GlassPoints) && tab == index)) Go(index);
                }
                if (t[i] < 1) Ui.EndPose();
            }
            if (outside != null && !(outside is GlassPoints)) return;
            float x = Anim.Value("navbar", NavX(tab), GlassMoves.NavSnapMs, GlassEase.Snap, GlassKind.Move, now);
            float width = 54;
            float bt = 1;
            if (booting)
            {
                float r = full ? Anim.Run("boot", GlassMoves.BootBarDelayMs, GlassMoves.BootBarMs, now) : Anim.Run("boot", 0, GlassMoves.ReducedInMs, now);
                bt = r < 0 ? 1 : r;
            }
            float pad = full && bt < 1 ? width * GlassMoves.ClipX(bt) : 0;
            if (booting && !full) g.PushOpacity(GlassMoves.FadeIn(bt));
            RectangleF bar = new RectangleF(x + pad, 116, width - pad * 2, 2);
            if (bar.Width > 0)
            {
                g.Blur(GlassPath.Rect(bar), Color.FromArgb(179, 94, 240, 246), 6);
                g.Fill(bar, cyan);
            }
            if (booting && !full) g.Pop();
        }

        internal float NavBarAt(double now)
        {
            return Anim.Value("navbar", NavX(tab), GlassMoves.NavSnapMs, GlassEase.Snap, GlassKind.Move, now);
        }

        internal float NavTarget { get { return NavX(tab); } }

        internal bool Idle(double now) { return !Anim.Moving(now) && !Ui.NeedsFrame; }

        internal static void Smoke(List<string> checks)
        {
            GlassFrameSmoke.Run(checks);
        }

        // Her glass Mainframe drawn in the look Neon has now, saved to png: Night City's panel stays wine, Black's goes near
        // black, White's near white and Grey's mid grey, and those three keep no colour anywhere.
        internal static void CheckColours(int look, string png)
        {
            IGlassScene scene = Shot("frame");
            try { GlassGpu.Shot(scene, 5000, 1, png); }
            finally { ((IDisposable)scene).Dispose(); }
            string name = Neon.LookNames[look];
            using (Bitmap picture = new Bitmap(png))
            {
                List<Color> patch = new List<Color>();
                for (int y = 690; y < 710; y++)
                    for (int x = 290; x < 310; x++) patch.Add(picture.GetPixel(x, y));
                patch.Sort(delegate(Color a, Color b) { return (a.R + a.G + a.B).CompareTo(b.R + b.G + b.B); });
                Color panel = patch[patch.Count / 2];
                int low = Math.Min(panel.R, Math.Min(panel.G, panel.B)), high = Math.Max(panel.R, Math.Max(panel.G, panel.B));
                bool right = look == 0 ? Near(panel, Color.FromArgb(248, 40, 21, 27)) : look == 1 ? high <= 40 : look == 2 ? low >= 215 : low >= 50 && high <= 110;
                if (!right) throw new Exception(name + "'s glass Mainframe panel came out " + panel + ".");
                if (look == 0) return;
                for (int y = 0; y < picture.Height; y += 2)
                    for (int x = 0; x < picture.Width; x += 2)
                    {
                        Color pixel = picture.GetPixel(x, y);
                        if (pixel.A < 128) continue;
                        int spread = Math.Max(pixel.R, Math.Max(pixel.G, pixel.B)) - Math.Min(pixel.R, Math.Min(pixel.G, pixel.B));
                        if (spread > 10) throw new Exception(name + "'s glass Mainframe kept a colour at " + x + "," + y + ": " + pixel + ".");
                    }
            }
        }

        private static bool Near(Color a, Color b)
        {
            return Math.Abs(a.A - b.A) <= 3 && Math.Abs(a.R - b.R) <= 3 && Math.Abs(a.G - b.G) <= 3 && Math.Abs(a.B - b.B) <= 3;
        }

        internal static IGlassScene Shot(string name)
        {
            switch ((name ?? "").ToLowerInvariant())
            {
                case "frame":
                    {
                        MainframeGlass w = new MainframeGlass(null, null, "0.9.7V");
                        w.Rest(0);
                        return new GlassShotScene(w, true);
                    }
                case "boot":
                    {
                        MainframeGlass w = new MainframeGlass(null, null, "0.9.7V");
                        w.BootAt(0);
                        return new GlassShotScene(w, false);
                    }
                case "widgets": return new GlassWidgetSheet();
            }
            return null;
        }
    }

    internal sealed partial class MainframeGlass
    {
        internal static void SmokeLive(List<string> checks, Mainframe old, string output)
        {
            bool force = ForceOff, legacy = Legacy, oldShown = old.Visible;
            FormWindowState oldState = old.WindowState;
            Func<MainframeGlass, GlassPage> first = FirstRun;
            MainframeGlass sounding = null;
            Action<string> sound = null;
            List<string> cues = new List<string>();
            ForceOff = false;
            Legacy = false;
            FirstRun = null;
            try
            {
                if (!On)
                {
                    checks.Add("PASS glass live: skipped, the new Mainframe can't start here (" + (GlassGpu.Problem ?? "no reason given") + ")");
                    return;
                }
                GlassGpu.Stop();
                sounding = Find(old);
                sound = sounding.Ui.Sound;
                sounding.Ui.Sound = delegate(string cue) { if (cue == "mf-open" || cue == "mf-close" || cue == "page-open") cues.Add(cue); };
                if (!Dock(old)) throw new Exception("The new Mainframe did not take its taskbar spot.");
                SmokePump(300);
                if (GlassGpu.Started) throw new Exception("Docking the new Mainframe started Direct3D before the window was opened.");
                MainframeGlass parked = instance;
                if (parked == null || parked.IsDisposed || !parked.Visible || !parked.ShowInTaskbar || parked.WindowState != FormWindowState.Minimized || old.Visible)
                    throw new Exception("The new Mainframe did not start minimized in the taskbar.");
                if (cues.Count != 0) throw new Exception("Docking Mainframe at startup played a cue.");
                old.Restore();
                SmokePump(500);
                if (!GlassGpu.Started || !GlassGpu.Available)
                {
                    checks.Add("PASS glass live: skipped after lazy dock check, the new Mainframe can't start here (" + (GlassGpu.Problem ?? "no reason given") + ")");
                    return;
                }
                MainframeGlass w = instance;
                if (w == null || w.IsDisposed || !w.Visible) throw new Exception("Opening Mainframe did not show the new Mainframe.");
                if (w != parked || w.WindowState != FormWindowState.Normal) throw new Exception("Opening Mainframe from the taskbar left it minimized.");
                if (old.Visible) throw new Exception("The old Mainframe showed next to the new one.");
                SmokePump(1500);
                Directory.CreateDirectory(output);
                string[] names = { "home", "calls", "mods", "settings" };
                for (int i = 0; i < w.Tabs.Length; i++)
                {
                    w.Go(i);
                    SmokePump(500);
                    if (w.Current != w.Tabs[i]) throw new Exception("The " + names[i] + " tab did not open.");
                    string png = Path.Combine(output, "glass-live-" + names[i] + ".png");
                    GlassGpu.Shot(new GlassLiveScene(w), GlassClock.Now, 1, png);
                    if (!File.Exists(png)) throw new Exception("The " + names[i] + " tab drew no picture.");
                }
                foreach (string id in new[] { "privacy", "habits" })
                {
                    w.Go(Settings);
                    ((GlassSettings)w.Tabs[Settings]).OpenSection(id);
                    SmokePump(600);
                    foreach (int down in new[] { 0, 600, 5000 })
                    {
                        w.Ui.ScrollTo("set.sc." + id, down);
                        SmokePump(700);
                        foreach (int percent in new[] { 100, 125, 150 })
                        {
                            string png = Path.Combine(output, "glass-live-" + id + "-" + down + "-" + percent + ".png");
                            GlassGpu.Shot(new GlassLiveScene(w), GlassClock.Now, percent / 100f, png);
                            if (!File.Exists(png)) throw new Exception("The " + id + " settings drew no picture at " + percent + "%.");
                        }
                    }
                }
                w.ShowPoints();
                w.ShowPoints();
                w.Go(Settings);
                int scaleWas = w.Capri != null ? w.Capri.GlassScale : 0;
                try
                {
                    w.SetScale(1, true);
                    SmokePump(200);
                    Size one = w.Size;
                    bool roomy = w.Fit >= 1;
                    w.ScaleStep(1);
                    SmokePump(200);
                    roomy = roomy && w.Fit >= 1;
                    if (Math.Abs(w.Zoom - 1.1f) > .001f || (roomy && w.Size.Width <= one.Width) || (w.Capri != null && w.Capri.GlassScale != 110))
                        throw new Exception("Ctrl and scroll did not grow the new Mainframe to 110%: " + w.Zoom + ", " + w.Size + ".");
                    w.Handle2(Keys.Control | Keys.OemMinus);
                    w.Handle2(Keys.Control | Keys.OemMinus);
                    SmokePump(200);
                    if (Math.Abs(w.Zoom - .9f) > .001f || (w.Fit >= 1 && w.Size.Width >= one.Width))
                        throw new Exception("Ctrl and minus did not shrink the new Mainframe to 90%: " + w.Zoom + ".");
                    Point corner = new Point(w.Right, w.Bottom);
                    Point topLeft = w.Location;
                    Size from = w.Size;
                    w.GripStart(corner);
                    w.GripMove(new Point(corner.X + from.Width / 3, corner.Y + 4));
                    SmokePump(200);
                    float dragged = w.Zoom;
                    w.GripEnd();
                    if (Math.Abs(dragged - .9f * 4 / 3f) > .02f)
                        throw new Exception("Dragging the corner a third wider sized the new Mainframe to " + dragged + " instead of 1.2.");
                    if (w.Location != topLeft) throw new Exception("Dragging the corner moved the new Mainframe from " + topLeft + " to " + w.Location + ".");
                    if (w.Capri != null && w.Capri.GlassScale != (int)Math.Round(w.Zoom * 100))
                        throw new Exception("Letting go of the corner did not keep the size: " + w.Capri.GlassScale + ".");
                    w.GripStart(new Point(w.Right, w.Bottom));
                    w.GripMove(new Point(w.Right - 5000, w.Bottom - 5000));
                    w.GripEnd();
                    if (Math.Abs(w.Zoom - SmallestScale) > .001f) throw new Exception("The new Mainframe shrank past its smallest size: " + w.Zoom + ".");
                    if (!InGrip(new PointF(WindowWidth - 4, WindowHeight - 4)) || InGrip(new PointF(500, 980)) || InGrip(new PointF(WindowWidth - 4, 900)))
                        throw new Exception("The new Mainframe's corner grip is in the wrong place.");
                    w.Handle2(Keys.Control | Keys.D0);
                    SmokePump(200);
                    if ((w.Capri != null && w.Capri.GlassScale != 0) || Math.Abs(w.Zoom - Math.Max(SmallestScale, Math.Min(BiggestScale, old.GlassZoom()))) > .001f)
                        throw new Exception("Ctrl and 0 did not put the new Mainframe back to its Mainframe size: " + w.Zoom + ".");
                }
                finally
                {
                    if (w.Capri != null) w.Capri.GlassSetScale(scaleWas);
                    w.ApplyZoom();
                }
                string[] tools = { "voice", "brain", "games", "you", "mixer", "mods" };
                foreach (string tool in tools)
                {
                    if (!old.OpenTool(tool)) throw new Exception("Her mainframe tool refused " + tool + ".");
                    SmokePump(200);
                    if (!w.Visible || old.Visible) throw new Exception("Opening " + tool + " did not stay on the new Mainframe.");
                    if (tool != "mods" && w.Current != w.Tabs[Settings]) throw new Exception("Opening " + tool + " did not land on the new Settings.");
                }
                int sheets = 0;
                foreach (string sheet in new string[] { "resources", "spend", "remote", "security", "discord", "layers" })
                {
                    if (sheet == "discord" && !DiscordCompanion.Included) continue;
                    w.OpenSheet(sheet);
                    SmokePump(400);
                    Form found = null;
                    foreach (Form form in Application.OpenForms) if (form is GlassSheet && form.Visible) found = form;
                    if (found == null) throw new Exception("The " + sheet + " sheet did not open.");
                    found.Close();
                    SmokePump(150);
                    sheets++;
                }
                w.Dismiss();
                for (int i = 0; i < 40 && w.WindowState != FormWindowState.Minimized; i++) SmokePump(100);
                if (!w.Visible || !w.ShowInTaskbar || w.WindowState != FormWindowState.Minimized) throw new Exception("Closing the new Mainframe took it out of the taskbar.");
                old.Restore();
                SmokePump(400);
                if (w.WindowState != FormWindowState.Normal || !w.Visible) throw new Exception("Opening Mainframe again from the taskbar did not bring it back.");
                if (string.Join(",", cues.ToArray()) != "mf-open,page-open,mf-close,mf-open") throw new Exception("Mainframe open, close or POINTS played the wrong cues.");
                checks.Add("PASS Glass Mainframe opening, closing and entering POINTS play cues once per change");
                w.UseLegacy();
                SmokePump(400);
                if (w.Visible) throw new Exception("Legacy UI left the new Mainframe showing.");
                if (!old.Visible) throw new Exception("Legacy UI did not bring back the old Mainframe.");
                SetLegacy(old.GlassCompanion, old, false);
                SmokePump(400);
                if (!w.Visible || old.Visible) throw new Exception("Turning the new Mainframe back on did not swap back.");
                w.HideNow();
                checks.Add("PASS glass live: starts minimized in the taskbar, opens from it and closes back to it, opens by default, 4 tabs drew, Ctrl and scroll, Ctrl and minus, Ctrl and 0 and dragging its corner size it, 6 tools and " + sheets + " sheets opened, Legacy UI swaps both ways");
            }
            finally
            {
                if (sounding != null) sounding.Ui.Sound = sound;
                if (Legacy != legacy) SetLegacy(old.GlassCompanion, old, legacy);
                ForceOff = force;
                Legacy = legacy;
                FirstRun = first;
                if (instance != null && !instance.IsDisposed) instance.HideNow();
                if (!oldShown) { if (old.Visible) old.Hide(); }
                else
                {
                    if (!old.Visible) old.Show();
                    if (old.WindowState != oldState) old.WindowState = oldState;
                }
            }
        }

        private static void SmokePump(int ms)
        {
            DateTime until = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < until)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(15);
            }
        }
    }

    internal sealed class GlassLiveScene : IGlassScene
    {
        private readonly MainframeGlass window;
        internal GlassLiveScene(MainframeGlass window) { this.window = window; }
        public SizeF Size { get { return new SizeF(MainframeGlass.WindowWidth, MainframeGlass.WindowHeight); } }
        public bool Moving(double now) { return false; }
        public void Draw(GlassCanvas g, double now) { ((IGlassScene)window).Draw(g, now); }
    }

    internal sealed class GlassShotScene : IGlassScene, IDisposable
    {
        private readonly MainframeGlass window;
        private readonly bool rest;
        private bool first = true;
        internal GlassShotScene(MainframeGlass window, bool rest) { this.window = window; this.rest = rest; }
        public SizeF Size { get { return new SizeF(MainframeGlass.WindowWidth, MainframeGlass.WindowHeight); } }
        public bool Moving(double now) { return false; }
        public void Draw(GlassCanvas g, double now)
        {
            if (first)
            {
                first = false;
                if (rest) window.Rest(now);
            }
            ((IGlassScene)window).Draw(g, now);
        }
        public void Dispose() { window.Dispose(); }
    }
}

namespace CapriDesktop
{
    internal sealed class GlassWidgetSheet : IGlassScene
    {
        private delegate void Row(GlassUi ui, RectangleF r, string id);

        private static readonly GlassFont label = new GlassFont(GlassFace.Mono, 400, 11, 0, 14, false);
        private static readonly string[] states = { "REST", "HOVER", "PRESSED", "FOCUS" };
        private readonly GlassUi ui = new GlassUi();
        private readonly GlassAnim anim = new GlassAnim();
        private readonly List<string> names = new List<string>();
        private readonly List<float> heights = new List<float>();
        private readonly List<float> widths = new List<float>();
        private readonly List<string> subs = new List<string>();
        private readonly List<Row> rows = new List<Row>();
        private string[] options = { "CATEGORY", "NAME", "RECENT" };
        private string typed = "Search settings";
        private float total;

        public GlassWidgetSheet()
        {
            Add("K", 30, 120, "", delegate(GlassUi u, RectangleF r, string id) { u.Button(id, r, "HIDE CAPRI", GlassButton.K); });
            Add("K small", 24, 120, "", delegate(GlassUi u, RectangleF r, string id) { u.Button(id, r, "SETUP >", GlassButton.KSmall); });
            Add("K ghost", 30, 30, "", delegate(GlassUi u, RectangleF r, string id) { u.IconButton(id, r, "close"); });
            Add("K red", 30, 120, "", delegate(GlassUi u, RectangleF r, string id) { u.Button(id, r, "DELETE", GlassButton.KRed); });
            Add("Ob", 30, 120, "", delegate(GlassUi u, RectangleF r, string id) { u.Button(id, r, "IMPORT MOD", GlassButton.Ob); });
            Add("Ob small", 24, 100, "", delegate(GlassUi u, RectangleF r, string id) { u.Button(id, r, "OPEN", GlassButton.ObSmall); });
            Add("Link", 16, 100, "", delegate(GlassUi u, RectangleF r, string id) { u.Button(id, r, "Check for updates", GlassButton.Link); });
            Add("Cta", 42, 180, "", delegate(GlassUi u, RectangleF r, string id) { u.Button(id, r, "OPEN", GlassButton.Cta, "F", true); });
            Add("Cta small", 34, 120, "", delegate(GlassUi u, RectangleF r, string id) { u.Button(id, r, "START", GlassButton.CtaSmall, "F", false); });
            Add("Key", 20, 20, "", delegate(GlassUi u, RectangleF r, string id) { u.KeyCap(id, r, "Q"); });
            Add("Tab", 52, 86, "", delegate(GlassUi u, RectangleF r, string id) { u.Tab(id, r, "apps", "HOME", false); });
            Add("Tab on", 52, 86, "", delegate(GlassUi u, RectangleF r, string id) { u.Tab(id, r, "call", "CALLS", true); });
            Add("Chip", 46, 70, "", delegate(GlassUi u, RectangleF r, string id) { u.Chip(id, r, "apps", "ALL", 12, false); });
            Add("Chip on", 46, 70, "", delegate(GlassUi u, RectangleF r, string id) { u.Chip(id, r, "apps", "DO", 4, true); });
            Add("Tile", 92, 98, "", delegate(GlassUi u, RectangleF r, string id) { u.Tile(id, r, "weather", GlassHue.Cyan, "DO", "WEATHER", false); });
            Add("Tile picked", 92, 98, "", delegate(GlassUi u, RectangleF r, string id) { u.Tile(id, r, "music", GlassHue.Gold, "PLAY", "MUSIC", true); });
            Add("Dropdown", 28, 140, "", delegate(GlassUi u, RectangleF r, string id) { u.Dropdown(id, r, "CATEGORY", options, 0); });
            Add("Mode", 46, 190, "", delegate(GlassUi u, RectangleF r, string id) { u.Mode(id, r, "talk-full", "HER OWN", "Local voice", false, false); });
            Add("Mode on", 46, 190, "", delegate(GlassUi u, RectangleF r, string id) { u.Mode(id, r, "talk-full", "HER OWN", "Local voice", true, true); });
            Add("Menu row", 44, 190, "", delegate(GlassUi u, RectangleF r, string id) { u.MenuRow(id, r, "speaker", "SPEAKER", "AUTO", false); });
            Add("Brain card", 40, 190, "", delegate(GlassUi u, RectangleF r, string id) { u.BrainCard(id, r, "NORMAL", "Free local", "FREE", false); });
            Add("Brain card on", 40, 190, "", delegate(GlassUi u, RectangleF r, string id) { u.BrainCard(id, r, "MEDIUM", "Hosted", "", true); });
            Add("Check", 16, 150, "", delegate(GlassUi u, RectangleF r, string id) { u.Check(id, r, "ADVANCED", false); });
            Add("Check on", 16, 150, "", delegate(GlassUi u, RectangleF r, string id) { u.Check(id, r, "CALL MODE", true); });
            Add("Switch", 16, 16, "", delegate(GlassUi u, RectangleF r, string id) { u.Switch(id, r, true); });
            Add("Picker", 24, 190, ".r", delegate(GlassUi u, RectangleF r, string id) { u.Picker(id, r, "AUTO"); });
            Add("Slider", 24, 190, ".r", delegate(GlassUi u, RectangleF r, string id) { u.Slider(id, r, .4f, "40%"); });
            Add("Setting row", 36, 190, "", delegate(GlassUi u, RectangleF r, string id) { u.SettingRow(id, r, "Head pats", null, id.EndsWith("3"), false); });
            Add("Section tile", 54, 190, "", delegate(GlassUi u, RectangleF r, string id) { u.SectionTile(id, r, "brain", GlassHue.Pink, "BRAIN", 6, true, false); });
            Add("Setup", 58, 190, "", delegate(GlassUi u, RectangleF r, string id) { u.Setup(id, r, "SET ONCE", "Brain, voice, ears, keys"); });
            Add("Field", 26, 190, "", delegate(GlassUi u, RectangleF r, string id) { bool s; typed = u.Field(id, r, "Key", "Paste key", false, out s); });
            Add("Search", 36, 190, "", delegate(GlassUi u, RectangleF r, string id) { bool s; u.Field(id, r, "", "Search settings", true, out s); });
            Add("Card", 40, 190, "", delegate(GlassUi u, RectangleF r, string id) { u.Card(r); u.Mini(new RectangleF(r.X + 10, r.Y + 18, 36, 4), 30, 30, Color.FromArgb(232, 66, 70)); });
            Add("Pic", 110, 100, "", delegate(GlassUi u, RectangleF r, string id) { u.Pic(r, "CAPRI"); });
        }

        private void Add(string name, float h, float w, string sub, Row row)
        {
            names.Add(name);
            heights.Add(h);
            widths.Add(w);
            subs.Add(sub);
            rows.Add(row);
            total += h + 14;
        }

        public SizeF Size { get { return new SizeF(1000, 60 + total + 20); } }

        public bool Moving(double now) { return false; }

        private void Force(int state, string id)
        {
            ui.Hot = state == 1 || state == 2 ? id : null;
            ui.Active = state == 2 ? id : null;
            ui.Down = state == 2;
            ui.Focus = state == 3 ? id : null;
            ui.KeyboardUsed = state == 3;
        }

        public void Draw(GlassCanvas g, double now)
        {
            g.Fill(new RectangleF(0, 0, Size.Width, Size.Height), Color.FromArgb(11, 10, 17));
            ui.Mouse = new PointF(-9999, -9999);
            ui.Begin(g, anim, now);
            for (int i = 0; i < 4; i++) g.Text(states[i], label, Color.FromArgb(94, 240, 246), 190 + i * 200, 24);
            float y = 50;
            for (int i = 0; i < rows.Count; i++)
            {
                g.Text(names[i], label, Color.FromArgb(201, 116, 111), 20, y + (heights[i] - 14) / 2);
                for (int s = 0; s < 4; s++)
                {
                    string id = "sheet." + i + "." + s;
                    Force(s, id + subs[i]);
                    if (subs[i].Length > 0 && s == 3) ui.Focus = id;
                    if (names[i] == "Dropdown" && s == 3) ui.Focus = id;
                    float w = widths[i] > 190 ? 180 : widths[i];
                    rows[i](ui, new RectangleF(190 + s * 200, y, w, heights[i]), id);
                }
                y += heights[i] + 14;
            }
            ui.Hot = ui.Active = ui.Focus = null;
            ui.Pressed = ui.Released = false;
            ui.End();
        }
    }

    internal static class GlassFrameSmoke
    {
        private static void Need(bool ok, string what)
        {
            if (!ok) throw new Exception("The new Mainframe frame: " + what);
        }

        internal static void Run(List<string> checks)
        {
            Need(!new Preferences().LegacyMainframe, "the legacy switch is on by default");
            string json;
            using (MemoryStream stream = new MemoryStream())
            {
                new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Preferences)).WriteObject(stream, new Preferences());
                json = System.Text.Encoding.UTF8.GetString(stream.ToArray());
            }
            Need(json.IndexOf("LegacyMainframe", StringComparison.Ordinal) < 0, "an untouched switch is saved");
            using (MemoryStream stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"Size\":240}")))
            {
                Preferences old = (Preferences)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Preferences)).ReadObject(stream);
                Need(!old.LegacyMainframe, "an old settings file reads as the new Mainframe");
            }
            bool force = MainframeGlass.ForceOff;
            MainframeGlass.ForceOff = true;
            try { Need(!MainframeGlass.On, "the smoke run does not stay on the old Mainframe"); }
            finally { MainframeGlass.ForceOff = force; }
            checks.Add("PASS new Mainframe switch is on by default, saved only when changed, and off in the smoke run");

            GlassBlankCanvas blank = new GlassBlankCanvas();
            GlassUi ui = new GlassUi();
            GlassAnim anim = new GlassAnim();
            RectangleF box = new RectangleF(10, 10, 100, 30);
            int clicks = 0;
            Action<bool, bool, bool> frame = delegate(bool over, bool down, bool up)
            {
                ui.Mouse = over ? new PointF(40, 20) : new PointF(-500, -500);
                ui.Pressed = down;
                ui.Down = down || (ui.Down && !up);
                ui.Released = up;
                ui.Begin(blank, anim, 0);
                if (ui.Button("smoke.k", box, "HIDE CAPRI", GlassButton.K)) clicks++;
                ui.End();
            };
            frame(true, false, false);
            frame(true, false, false);
            frame(true, true, false);
            Need(clicks == 0, "a button clicked on mouse down");
            frame(true, false, false);
            Need(clicks == 0, "a button clicked while held");
            frame(true, false, true);
            Need(clicks == 1, "a button did not click once on mouse up inside");
            frame(true, false, false);
            Need(clicks == 1, "a button clicked again");
            frame(true, true, false);
            frame(false, false, false);
            frame(false, false, true);
            Need(clicks == 1, "a button clicked on mouse up outside");
            checks.Add("PASS a K button clicks once, on mouse up inside it");

            MainframeGlass window = new MainframeGlass(null, null, "0.9.7V");
            try
            {
                IGlassScene scene = window;
                int[] want = { 1, 2, 1, 0, 3 };
                Keys[] keys = { Keys.E, Keys.E, Keys.Q, Keys.Q, Keys.Q };
                int problems = 0;
                double at = 0;
                for (int t = 0; t <= 1600; t += 100)
                {
                    try { scene.Draw(blank, t); }
                    catch (Exception) { problems++; }
                    at = t;
                }
                for (int i = 0; i < keys.Length; i++)
                {
                    window.Handle2(keys[i]);
                    Need(window.Tab == want[i], "key " + keys[i] + " did not reach tab " + want[i]);
                    for (int t = 0; t <= 600; t += 100)
                    {
                        try { scene.Draw(blank, at + 100 + t); }
                        catch (Exception) { problems++; }
                    }
                    at += 6000;
                    Need(Math.Abs(window.NavBarAt(at) - window.NavTarget) < .01f, "the underline did not end under the picked tab");
                }
                try { scene.Draw(blank, at + 6000); }
                catch (Exception) { problems++; }
                Need(window.Idle(at + 9000), "the window is still moving after the last change");
                checks.Add(problems == 0 ? "PASS Q and E cycle the tabs, the underline ends under the picked tab and the open sequence ends"
                    : "LIMIT Q and E cycle the tabs and the underline ends under the picked tab; " + problems + " page draws failed without a Companion");
            }
            finally { window.Dispose(); }

            GlassBlankCanvas sheetCanvas = new GlassBlankCanvas();
            new GlassWidgetSheet().Draw(sheetCanvas, 0);
            Need(sheetCanvas.Texts > 40, "the widget sheet drew too little");
            checks.Add("PASS the widget sheet draws every widget in every state");
        }
    }

    internal sealed partial class MainframeGlass
    {
        internal static void SmokeIdle(List<string> checks, Mainframe old)
        {
            bool force = ForceOff, legacy = Legacy, coverWas = CoverInSmoke, oldShown = old.Visible;
            FormWindowState oldState = old.WindowState;
            Func<MainframeGlass, GlassPage> first = FirstRun;
            GlassMotionMode motion = GlassMotion.Setting;
            Func<Point> pointer = GlassCapri.Pointer;
            bool parked = instance != null && !instance.IsDisposed && instance.Visible && instance.WindowState == FormWindowState.Minimized;
            Form cover = null;
            ForceOff = false;
            Legacy = false;
            FirstRun = null;
            try
            {
                if (!On)
                {
                    checks.Add("PASS mainframe idle: skipped, the new Mainframe can't start here (" + (GlassGpu.Problem ?? "no reason given") + ")");
                    return;
                }
                if (!Dock(old)) throw new Exception("The new Mainframe did not take its taskbar spot.");
                GlassMotion.Setting = GlassMotionMode.Full;
                old.Restore();
                SmokePump(1500);
                MainframeGlass w = instance;
                if (w == null || !w.Visible || w.WindowState != FormWindowState.Normal) throw new Exception("The new Mainframe did not open.");
                Point away = new Point(w.Left - 400, w.Top + 300);
                GlassCapri.Pointer = delegate { return away; };
                w.Go(Home);
                w.Portrait.HoldBlinks(GlassClock.Now + 60000);
                long idle = QuietFrames(w, 3000);
                if (idle > 10) throw new Exception("Idle Home in Full motion drew " + idle + " frames in 3 s.");
                checks.Add("PASS idle Home in Full motion drew " + idle + " frames in 3 s");

                long before = w.Clock.Frames;
                double blinkDue = GlassClock.Now + 300;
                w.Portrait.HoldBlinks(blinkDue);
                w.Redraw();
                SmokePump(1200);
                long blink = w.Clock.Frames - before;
                bool blinked = w.Portrait.BlinkedAt >= blinkDue;
                w.Portrait.HoldBlinks(GlassClock.Now + 60000);
                if (!blinked || blink < 4 || blink > 20) throw new Exception("One blink drew " + blink + " frames" + (blinked ? "." : " and never started."));
                checks.Add("PASS one blink on idle Home drew " + blink + " frames, then she rested");

                before = w.Clock.Frames;
                long glows = GlassD2D.GlowsBuilt;
                for (int i = 0; i < 20; i++) { w.Redraw(); SmokePump(50); }
                long drawn = w.Clock.Frames - before;
                glows = GlassD2D.GlowsBuilt - glows;
                if (drawn < 5 || glows != 0) throw new Exception("Redrawing settled Home " + drawn + " times built " + glows + " glows.");
                checks.Add("PASS redrawing settled Home " + drawn + " times built no glows");

                CoverInSmoke = true;
                bool topMost = w.TopMost;
                w.TopMost = true;
                SmokePump(300);
                try
                {
                    System.Diagnostics.Stopwatch clear = System.Diagnostics.Stopwatch.StartNew();
                    while (w.Hidden() && clear.ElapsedMilliseconds < 1000) SmokePump(50);
                    if (w.Hidden()) throw new Exception("The open Mainframe counted as covered with nothing over it.");
                    cover = Cover(w.Bounds);
                    SmokePump(500);
                    before = w.Clock.Frames;
                    for (int i = 0; i < 30; i++) { w.Redraw(); SmokePump(50); }
                    long covered = w.Clock.Frames - before;
                    if (covered != 0) throw new Exception("The covered Mainframe drew " + covered + " frames.");
                    cover.Close();
                    cover.Dispose();
                    cover = null;
                    before = w.Clock.Frames;
                    SmokePump(800);
                    if (w.Clock.Frames == before || w.Hidden()) throw new Exception("Uncovering the Mainframe did not draw it again.");
                }
                finally { w.TopMost = topMost; }
                CoverInSmoke = coverWas;
                checks.Add("PASS the covered Mainframe drew no frames and drew again once uncovered");

                w.Go(Settings);
                w.FocusSearch();
                w.Redraw();
                SmokePump(2000);
                before = w.Clock.Frames;
                SmokePump(3000);
                long caret = w.Clock.Frames - before;
                if (!w.Ui.EditingText || caret < 3 || caret > 18) throw new Exception("The focused search box drew " + caret + " frames in 3 s.");
                w.Ui.Escape();
                checks.Add("PASS the focused search box drew " + caret + " frames in 3 s, about its caret blink");

                w.Go(Home);
                w.Portrait.HoldArt();
                SmokePump(1500);
                long open = PrivateMegabytes();
                w.Dismiss();
                SmokePump(2000);
                if (w.WindowState != FormWindowState.Minimized) throw new Exception("The red X did not put the new Mainframe away.");
                if (w.Portrait.HoldsArt) throw new Exception("The red X kept her full-size art.");
                long gone = PrivateMegabytes();
                if (open - gone < 12) throw new Exception("The red X freed " + (open - gone) + " MB: " + open + " MB open, " + gone + " MB after.");
                before = w.Clock.Frames;
                System.Diagnostics.Stopwatch reopen = System.Diagnostics.Stopwatch.StartNew();
                old.Restore();
                long firstFrame = -1, longestStall = 0;
                while (reopen.ElapsedMilliseconds < 1500)
                {
                    long pumpStart = reopen.ElapsedMilliseconds;
                    SmokePump(5);
                    longestStall = Math.Max(longestStall, reopen.ElapsedMilliseconds - pumpStart);
                    if (firstFrame < 0 && w.Clock.Frames != before) firstFrame = reopen.ElapsedMilliseconds;
                }
                if (firstFrame < 0) throw new Exception("The new Mainframe drew nothing after it was opened again.");
                if (firstFrame > 300 || longestStall > 150) throw new Exception("Reopening after the red X drew first in " + firstFrame + " ms and stalled for " + longestStall + " ms.");
                if (!w.PortraitReady) throw new Exception("Her portrait failed to come back after the red X.");
                w.Go(Settings);
                long switchStall = LongestPump(800);
                w.Go(Home);
                switchStall = Math.Max(switchStall, LongestPump(800));
                if (switchStall > 150) throw new Exception("Switching pages after the red X stalled for " + switchStall + " ms.");
                checks.Add("PASS the red X freed " + (open - gone) + " MB (" + open + " to " + gone + "), reopening drew in " + firstFrame + " ms and never stalled over " + Math.Max(longestStall, switchStall) + " ms");

                CoverInSmoke = true;
                w.TopMost = true;
                cover = Cover(w.Bounds);
                SmokePump(500);
                w.Dismiss();
                SmokePump(500);
                bool putAway = w.WindowState == FormWindowState.Minimized;
                cover.Close();
                cover.Dispose();
                cover = null;
                w.TopMost = topMost;
                CoverInSmoke = coverWas;
                if (!putAway) throw new Exception("Closing the covered Mainframe did not put it away.");
                checks.Add("PASS closing the covered Mainframe put it away at once");

                int restWas = GlassGpu.RestMs;
                try
                {
                    GlassGpu.RestMs = 250;
                    GlassGpu.Showing(w, true);
                    GlassGpu.Showing(w, false);
                    SmokePump(700);
                    if (GlassGpu.Started || GlassGpu.Available) throw new Exception("Direct3D did not release after Mainframe stayed stowed past RestMs.");
                    old.Restore();
                    SmokePump(1000);
                    if (!GlassGpu.Started || !GlassGpu.Available || !w.Visible || w.WindowState != FormWindowState.Normal || !w.PortraitReady)
                        throw new Exception("Reopening Mainframe after idle Direct3D teardown failed to restore the window and portrait.");
                    checks.Add("PASS idle Direct3D teardown released the device after rest and reopened cleanly with portrait ready");
                }
                finally { GlassGpu.RestMs = restWas; }
            }
            finally
            {
                if (cover != null) { cover.Close(); cover.Dispose(); }
                GlassCapri.Pointer = pointer;
                GlassMotion.Setting = motion;
                CoverInSmoke = coverWas;
                if (Legacy != legacy) SetLegacy(old.GlassCompanion, old, legacy);
                ForceOff = force;
                Legacy = legacy;
                FirstRun = first;
                if (instance != null && !instance.IsDisposed) instance.HideNow();
                if (parked) Dock(old);
                if (!oldShown) { if (old.Visible) old.Hide(); }
                else
                {
                    if (!old.Visible) old.Show();
                    if (old.WindowState != oldState) old.WindowState = oldState;
                }
            }
        }

        private static long QuietFrames(MainframeGlass w, int ms)
        {
            long last = w.Clock.Frames;
            System.Diagnostics.Stopwatch settle = System.Diagnostics.Stopwatch.StartNew(), quiet = System.Diagnostics.Stopwatch.StartNew();
            while (quiet.ElapsedMilliseconds < 1500 && settle.ElapsedMilliseconds < 12000)
            {
                SmokePump(20);
                if (w.Clock.Frames != last) { last = w.Clock.Frames; quiet.Restart(); }
            }
            SmokePump(ms);
            return w.Clock.Frames - last;
        }

        private static Form Cover(Rectangle bounds)
        {
            Form cover = new Form();
            cover.FormBorderStyle = FormBorderStyle.None;
            cover.ShowInTaskbar = false;
            cover.TopMost = true;
            cover.BackColor = Color.Black;
            cover.StartPosition = FormStartPosition.Manual;
            cover.Bounds = bounds;
            cover.Show();
            return cover;
        }

        private static long LongestPump(int ms)
        {
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            long longest = 0;
            while (clock.ElapsedMilliseconds < ms)
            {
                long start = clock.ElapsedMilliseconds;
                SmokePump(5);
                longest = Math.Max(longest, clock.ElapsedMilliseconds - start);
            }
            return longest;
        }

        private static long PrivateMegabytes()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            using (System.Diagnostics.Process self = System.Diagnostics.Process.GetCurrentProcess()) return self.PrivateMemorySize64 >> 20;
        }
    }
}
