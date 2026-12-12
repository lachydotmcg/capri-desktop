using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class MainframeGlass : IGlassScene
    {
        internal const int Home = 0, Calls = 1, Mods = 2, Settings = 3;
        internal const float WindowWidth = 544, WindowHeight = 1002;

        private static readonly string[] tabNames = { "HOME", "CALLS", "MODS", "SETTINGS" };
        private static readonly string[] tabIcons = { "apps", "call", "mods", "sliders" };
        private static readonly GlassFont fHeadSmall = new GlassFont(GlassFace.Title, 700, 12, .12f, 14, false);
        private static readonly GlassFont fHeadBig = new GlassFont(GlassFace.Title, 700, 46, .05f, 46, false);
        private static readonly GlassFont fHeadBar = new GlassFont(GlassFace.Title, 700, 14, .12f, 16, false);
        private static readonly GlassFont fTitle = new GlassFont(GlassFace.Title, 700, 26, .05f, 29, true);
        private static readonly GlassFont fSpine = new GlassFont(GlassFace.Title, 700, 15, .1f, 18, false);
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
        private static readonly RectangleF headBox = new RectangleF(12, 12, 400, 96);
        private static readonly PointF spineAt = new PointF(12, 130), panelAt = new PointF(48, 130), pageAt = new PointF(68, 270);

        internal readonly Pet Capri;
        internal readonly GlassCapri Portrait = new GlassCapri();
        internal bool PortraitReady;
        internal readonly HoloView PortraitView = new HoloView();
        internal readonly GlassPage[] Tabs = new GlassPage[4];
        internal readonly GlassUi Ui = new GlassUi();
        internal readonly GlassAnim Anim = new GlassAnim();
        internal Action Redraw = delegate { };
        internal Action Minimize = delegate { };
        internal Action Stow = delegate { };
        internal Func<Avalonia.Controls.Window> Shown = delegate { return null; };

        private readonly string version;
        private int tab;
        private GlassPage outside;
        private int returnTab, pendingDir;
        private bool boot, bootStarted, closing, closeDone;
        private double bootAt = double.NaN;
        private GlassPoints pointsPage;
        private readonly Queue<PointsPay> pointPayouts = new Queue<PointsPay>();
        private int pointsLast;
        private bool maxReady, maxActive, maxDot;
        private double maxChanged = double.NegativeInfinity;
        private float[] lengths;
        private float perimeter;
        private GlassPath fullOutline;
        private CapriCare care;
        internal PointsMoment PointsLand { get; private set; }

        internal MainframeGlass(Pet capri, string version)
        {
            Capri = capri;
            this.version = version;
            Ui.Window = this;
            Ui.Anim = Anim;
            Tabs[Home] = new GlassHome();
            Tabs[Calls] = new GlassCalls();
            Tabs[Mods] = new GlassMods();
            Tabs[Settings] = new GlassSettings();
            for (int i = 0; i < Tabs.Length; i++) Tabs[i].Window = this;
        }

        internal int Tab { get { return tab; } }
        internal GlassPage Current { get { return outside ?? Tabs[tab]; } }
        internal bool Booting { get { return boot; } }
        internal bool Closing { get { return closing; } }

        SizeF IGlassScene.Size { get { return new SizeF(WindowWidth, WindowHeight); } }

        internal void Boot()
        {
            closing = false;
            closeDone = false;
            bootStarted = false;
            boot = true;
            pendingDir = 1;
            Ui.Sound("mf-open");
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
            returnTab = tab;
            outside = page;
            pendingDir = 1;
            boot = false;
            Redraw();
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

        internal void Changed() { Redraw(); }

        private PointsShop LivePoints { get { return Capri == null ? null : Capri.Points; } }

        internal CapriCare LiveCare
        {
            get
            {
                if (care == null)
                {
                    try { care = Capri == null ? CapriCare.Sample() : new CapriCare(Path.Combine(HuskHook.Data, "care.json")); }
                    catch (Exception) { care = CapriCare.Sample(); }
                }
                return care;
            }
        }

        internal void OpenPad()
        {
            PointsShop shop = LivePoints;
            if (shop != null) shop.SyncFromServer();
            GlassPad.Open(shop ?? PointsShop.Sample(true), LiveCare, GiveTreat, Changed);
        }

        internal string GiveTreat(int treatId)
        {
            PointsShop shop = LivePoints;
            CapriCare live = LiveCare;
            if (shop == null || live == null) return "Points shop not ready.";
            int count;
            Dictionary<int, int> synced;
            string err = shop.BuyTreat(treatId, live.HasUpgrade(treatId), out count, out synced);
            if (err != null) return err;
            if (synced != null) live.SyncServerTreats(synced);
            live.ApplyTreat(treatId, false, count > 0 ? (int?)count : null);
            Changed();
            GlassPad.Poke();
            return null;
        }

        internal void ShowPoints()
        {
            PointsShop shop = LivePoints;
            if (shop == null) return;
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
            Ui.Cue("page-open");
        }

        internal void PointsTab(int tab) { if (pointsPage != null) pointsPage.Select(tab, GlassClock.Now - 5000); }

        internal void OpenPointsFollow(int id) { if (Capri != null) Capri.OpenPointsFollow(id); }

        internal void ExplainPointsFollow() { Say("Make sure to have the window open - I'll take a photo, then verify it looks like you did it properly!"); }

        internal void CheckPointsFollow(int id)
        {
            if (Capri == null) return;
            Avalonia.Controls.Window shown = Shown();
            Capri.CheckPointsFollow(shown == null ? new Avalonia.Controls.Window[0] : new[] { shown }, id);
        }

        internal void RedeemPointsPass(int id) { if (Capri != null) Capri.RedeemPointsPass(id); }

        internal void Say(string line) { if (Capri != null && !string.IsNullOrEmpty(line)) Capri.Talk.Answer("(mainframe)", line); }

        internal void PayPoints(PointsPay pay)
        {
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

        internal string PointsText(PointsShop shop, double now) { return shop == null ? "0" : PointsShown(shop, now).ToString("N0"); }

        internal float MaxPulse(double now) { return GlassMotion.PointsReduced ? 0 : (float)Math.Max(0, 1 - (now - maxChanged) / 480); }

        private void PointsFrame(double now)
        {
            if (PointsLand != null && PointsLand.Age(now) >= PointsLand.End)
            {
                GlassSound.Play(PointsLand, now);
                PointsLand = null;
            }
            if (PointsLand == null && pointPayouts.Count > 0) PointsLand = new PointsMoment(pointPayouts.Dequeue(), now, GlassMotion.PointsReduced);
            if (PointsLand != null) GlassSound.Play(PointsLand, now);
            PointsShop shop = LivePoints;
            if (shop == null) return;
            bool ready = shop.MaxReady, active = shop.MaxActive;
            if (ready == maxReady && active == maxActive) return;
            if (ready && !maxReady)
            {
                maxDot = !(Current is GlassPoints);
                GlassSound.Play("max-ready");
            }
            if (!ready) maxDot = false;
            maxReady = ready;
            maxActive = active;
            maxChanged = now;
        }

        private bool PointsMoving(double now) { return PointsLand != null || pointPayouts.Count > 0 || MaxPulse(now) > 0; }

        internal void Dismiss()
        {
            if (closing) return;
            if (GlassMotion.Effective == GlassMotionMode.Off) { Stow(); return; }
            closing = true;
            closeDone = false;
            Ui.Cue("mf-close");
            Anim.Play("close", GlassClock.Now);
            Redraw();
        }

        internal bool Draggable(PointF p)
        {
            if (headBox.Contains(p)) return true;
            if (new RectangleF(spineAt.X, spineAt.Y, 30, 860).Contains(p)) return true;
            return new RectangleF(panelAt.X + 20, panelAt.Y + 16, GlassPoints.TitleBox.X - 26, 34).Contains(p);
        }

        internal void PointerMove(PointF at) { Ui.Mouse = at; Redraw(); }
        internal void PointerLeave() { Ui.Mouse = new PointF(-10000, -10000); Redraw(); }
        internal void PointerDown(PointF at, bool twice) { Ui.Mouse = at; Ui.Pressed = true; Ui.Down = true; Ui.DoubleClick = twice; Redraw(); }
        internal void PointerUp(PointF at) { Ui.Mouse = at; Ui.Released = true; Ui.Down = false; Redraw(); }
        internal void Wheel(float notches) { if (notches == 0) return; Ui.Scrolling = true; Ui.Wheel += notches; Redraw(); }

        internal void Char(char c)
        {
            if (!Ui.EditingText || char.IsControl(c)) return;
            Ui.Events.Add(new GlassKeyEvent { IsChar = true, Char = c });
            Redraw();
        }

        internal bool Key(Keys keyData)
        {
            Keys code = keyData & Keys.KeyCode;
            bool ctrl = (keyData & Keys.Control) != 0, shift = (keyData & Keys.Shift) != 0, alt = (keyData & Keys.Alt) != 0;
            if (alt || code == Keys.None) return false;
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
            if (code == Keys.Tab) { Ui.Move(shift ? -1 : 1); Redraw(); return true; }
            if (!ctrl && !shift && code == Keys.Q) { Cycle(-1); return true; }
            if (!ctrl && !shift && code == Keys.E) { Cycle(1); return true; }
            if (!ctrl && !shift && code == Keys.F && Current.Main()) { Redraw(); return true; }
            if (code == Keys.Back && outside != null) { Back(); return true; }
            if (Current.Key(keyData)) { Redraw(); return true; }
            if (code == Keys.Left || code == Keys.Right || code == Keys.Up || code == Keys.Down || code == Keys.Enter || code == Keys.Space) { Push(keyData); return true; }
            return false;
        }

        private void Push(Keys keyData)
        {
            Ui.Events.Add(new GlassKeyEvent { Key = keyData });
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

        internal int Pace(double now)
        {
            if (Anim.Moving(now) || boot || closing || Ui.NeedsFrame || Ui.MenuOpen) return 0;
            if (Current.Moving(now) || PointsMoving(now)) return 0;
            float fps = Current.AmbientFps(now);
            if (maxActive) fps = Math.Max(fps, 1);
            if (Ui.EditingText) fps = Math.Max(fps, 4);
            return (int)Math.Round(fps);
        }

        bool IGlassScene.Moving(double now)
        {
            if (!bootStarted) return true;
            if (pendingDir != 0) return true;
            if (Anim.Moving(now) || Ui.NeedsFrame || Ui.MenuOpen) return true;
            if (closing && !closeDone) return true;
            GlassPage page = Current;
            if (page.Moving(now) || PointsMoving(now)) return true;
            return maxActive || page.AmbientFps(now) > 0;
        }

        void IGlassScene.Draw(GlassCanvas g, double now)
        {
            if (!bootStarted)
            {
                bootStarted = true;
                bootAt = now;
                Anim.Play("boot", now);
                if (pendingDir == 0) pendingDir = 1;
            }
            GlassPage page = Current;
            if (pendingDir != 0)
            {
                int dir = pendingDir;
                pendingDir = 0;
                page.Entered(dir, now);
                Anim.Play("title", now);
            }
            PointsFrame(now);
            Ui.Begin(g, Anim, now);
            if (boot && !double.IsNaN(bootAt) && now - bootAt >= GlassMoves.BootEndMs) boot = false;
            Ui.Booting = boot;
            DrawAll(g, now, page);
            Ui.End();
            if (closing)
            {
                float c = Anim.Run("close", 0, CloseMs(), now);
                if ((c < 0 || c >= 1) && !closeDone)
                {
                    closeDone = true;
                    closing = false;
                    Stow();
                }
            }
        }

        private float CloseMs() { return GlassUi.Full ? Math.Min(300, GlassMoves.UnfoldMs * .7f) : GlassMoves.ReducedInMs; }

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
            DrawSpine(g, Presence(now, 0, GlassMoves.SpineMs), full);
            DrawPanel(g, now, page, Presence(now, GlassMoves.UnfoldDelayMs, GlassMoves.UnfoldMs), full);
        }

        private void DrawHeader(GlassCanvas g, double now, bool full)
        {
            float[] t = new float[4];
            for (int i = 0; i < 4; i++) t[i] = Presence(now, GlassMoves.HeaderDelay(i), i == 2 ? GlassMoves.GrowMs : GlassMoves.HeaderMs);
            DrawHead(g, t[0], full, delegate { g.Text(version, fHeadSmall, headInk, 12, 12); });
            DrawHead(g, t[1], full, delegate { g.Text("CAPRI", fHeadBig, capriInk, 12, 28); });
            if (full) g.Fill(new RectangleF(12, 80, 400 * GlassMoves.GrowX(t[2]), 2), ruleInk);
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
            Ui.EnterPage(panelAt.X, panelAt.Y, all);
            g.Fill(shape, Color.FromArgb(248, 40, 22, 28));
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
            if (full && !closing)
            {
                float s = Anim.Run("boot", GlassMoves.ScanDelayMs, GlassMoves.ScanOpacityMs, now);
                if (s >= 0 && s < 1)
                {
                    GlassPose pose = GlassMoves.Scan(s);
                    GlassPath bp = GlassPath.Rect(new RectangleF(0, pose.Y, 484, 2));
                    g.PushOpacity(pose.Opacity);
                    g.Blur(bp, cyan, 5);
                    g.Blur(bp, Color.White, 1.5f);
                    g.Fill(new RectangleF(0, pose.Y, 484, 2), cyan);
                    g.Pop();
                }
            }
            g.Pop();
            Ui.LeavePage();
            DrawOutline(g, now, full);
            g.Restore();
            if (!full) g.Pop();
        }

        private void DrawOutline(GlassCanvas g, double now, bool full)
        {
            if (lengths == null) Measure();
            float shown = 1;
            if (full && !closing)
            {
                float r = Anim.Run("boot", GlassMoves.TraceDelayMs, GlassMoves.TraceMs, now);
                if (r >= 0 && r < 1) shown = 1 - GlassMoves.Trace(r) / GlassMoves.TraceLength;
            }
            else if (full && closing) return;
            if (shown <= 0) return;
            g.Stroke(Outline(perimeter * Math.Min(1, shown)), ruleInk, 1.5f);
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

        private GlassPath Outline(float length)
        {
            int n = outline.Length / 2;
            if (length >= perimeter - .01f)
            {
                if (fullOutline == null) fullOutline = GlassPath.Poly(outline);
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
            if (shop != null && GlassPoints.Pill(Ui, GlassPoints.TitleKey, GlassPoints.TitleBox, PointsText(shop, now), false, shop.MaxReady, PointsLand, shop.MaxActive, maxDot)) ShowPoints();
            if (Ui.IconButton("frame.min", new RectangleF(394, 18, 30, 30), "minimize")) Minimize();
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
            float width = 54, bt = 1;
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
    }
}
