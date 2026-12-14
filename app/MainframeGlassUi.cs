using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal enum GlassButton { K, KSmall, KGhost, KRed, KRedWide, Ob, ObSmall, Link, Cta, CtaSmall }

    internal enum GlassText { Cm, Rj, Mono, Bl, Lbl, Val, Dim, Sec, Ty, Snm, Scn, Bn, Bs, Flag, Adv, Hint, Live }

    internal abstract class GlassPage
    {
        internal MainframeGlass Window;
        public abstract string Title { get; }
        public abstract void Draw(GlassUi ui, double now);
        public virtual void Entered(int dir, double now) { }
        public virtual void Left() { }
        public virtual bool Key(Keys key) { return false; }
        public virtual bool Main() { return false; }
        public virtual bool Moving(double now) { return false; }
        public virtual float AmbientFps(double now) { return 0; }
        public virtual double WakeAt(double now) { return double.PositiveInfinity; }
        public virtual void Smoke(List<string> checks) { }
    }

    internal sealed class GlassEmptyPage : GlassPage
    {
        private readonly string title;
        internal GlassEmptyPage(string title) { this.title = title; }
        public override string Title { get { return title; } }
        public override void Draw(GlassUi ui, double now) { }
    }

    internal struct GlassKeyEvent
    {
        internal Keys Key;
        internal char Char;
        internal bool IsChar;
    }

    internal sealed class GlassUi
    {
        private sealed class GlassFieldState
        {
            internal string Text = "", Last = "";
            internal int Caret, Anchor;
            internal float Scroll;
            internal double Blink;
        }

        private sealed class GlassScrollState
        {
            internal float Target, Max, View, Content;
            internal RectangleF Box;
            internal bool Dragging, Snap;
            internal float DragFrom, DragStart;
        }

        private sealed class GlassOverlay
        {
            internal float X, Y;
            internal Action Draw;
        }

        private struct GlassClip
        {
            internal RectangleF Box;
            internal float X, Y;
        }

        internal static readonly SizeF Page = new SizeF(438, 704);

        internal static readonly Color Ink = Color.FromArgb(255, 138, 132);
        internal static readonly Color Red = Color.FromArgb(255, 95, 88);
        internal static readonly Color Cyan = Color.FromArgb(94, 240, 246);
        internal static readonly Color White = Color.FromArgb(242, 236, 238);
        internal static readonly Color Dim = Color.FromArgb(150, 255, 138, 132);
        internal static readonly Color Panel = Color.FromArgb(199, 52, 30, 36);

        internal static readonly Color Salmon = Color.FromArgb(245, 128, 120);
        private static readonly Color SalmonHot = Color.FromArgb(255, 179, 172);
        internal static readonly Color ButtonRim = A(.85f, 232, 66, 70), CardFill = A(.32f, 24, 10, 16);
        internal static Color CardRim { get { return CardRimIn(GlassLook.Shade); } }

        // Night City keeps its soft help box rim; the grey looks draw it as strong as a button rim so it still shows.
        internal static Color CardRimIn(int look) { return look > 0 ? ButtonRim : A(.6f, 232, 66, 70); }
        private static readonly Color Soft = Color.FromArgb(201, 116, 111), Deep = Color.FromArgb(22, 10, 14);
        internal static readonly Color Gold = Color.FromArgb(244, 214, 70);
        private static readonly Color Rim = Color.FromArgb(232, 66, 70);
        private static readonly Color Clear = Color.FromArgb(0, 255, 255, 255);

        private static readonly GlassFont[] fonts = new GlassFont[]
        {
            new GlassFont(GlassFace.Title, 700, 14, .12f, 16, false),
            new GlassFont(GlassFace.Rajdhani, 700, 13, .1f, 16, true),
            new GlassFont(GlassFace.Mono, 400, 13, 0, 17, false),
            new GlassFont(GlassFace.Rajdhani, 600, 11, .18f, 12.1f, true),
            new GlassFont(GlassFace.Title, 700, 9.5f, .2f, 11.4f, true),
            new GlassFont(GlassFace.Mono, 400, 13, 0, 17.55f, false),
            new GlassFont(GlassFace.Mono, 400, 11.5f, 0, 15.5f, false),
            new GlassFont(GlassFace.Title, 700, 11, .16f, 11, false),
            new GlassFont(GlassFace.Rajdhani, 700, 11, .18f, 11, false),
            new GlassFont(GlassFace.Rajdhani, 700, 13, .08f, 13.65f, false),
            new GlassFont(GlassFace.Rajdhani, 700, 11, .1f, 11, false),
            new GlassFont(GlassFace.Rajdhani, 700, 15, .1f, 15, false),
            new GlassFont(GlassFace.Mono, 400, 11.5f, 0, 11.5f, false),
            new GlassFont(GlassFace.Rajdhani, 700, 10, .14f, 10, false),
            new GlassFont(GlassFace.Rajdhani, 700, 9, .16f, 9, false),
            new GlassFont(GlassFace.Mono, 400, 11.5f, 0, 16.1f, false),
            new GlassFont(GlassFace.Rajdhani, 700, 12, .18f, 12, false),
        };

        private static readonly GlassFont fK = new GlassFont(GlassFace.Title, 700, 11, .12f, 11, true);
        private static readonly GlassFont fKSmall = new GlassFont(GlassFace.Title, 700, 10, .12f, 10, true);
        private static readonly GlassFont fKRedWide = new GlassFont(GlassFace.Title, 700, 11.5f, .12f, 11.5f, true);
        private static readonly GlassFont fOb = new GlassFont(GlassFace.Rajdhani, 700, 12, .14f, 12, false);
        private static readonly GlassFont fObSmall = new GlassFont(GlassFace.Rajdhani, 700, 11, .14f, 11, false);
        private static readonly GlassFont fLink = new GlassFont(GlassFace.Mono, 400, 12, 0, 14.4f, false);
        private static readonly GlassFont fCta = new GlassFont(GlassFace.Rajdhani, 700, 16, .16f, 16, false);
        private static readonly GlassFont fCtaSmall = new GlassFont(GlassFace.Rajdhani, 700, 14, .16f, 14, false);
        private static readonly GlassFont fKey = new GlassFont(GlassFace.Rajdhani, 700, 11, .06f, 11, false);
        private static readonly GlassFont fNav = new GlassFont(GlassFace.Rajdhani, 700, 12, .16f, 12, false);
        private static readonly GlassFont fChip = new GlassFont(GlassFace.Rajdhani, 700, 11, .14f, 11, false);
        private static readonly GlassFont fTag = new GlassFont(GlassFace.Rajdhani, 700, 10, .16f, 10, false);
        private static readonly GlassFont fName = new GlassFont(GlassFace.Rajdhani, 700, 10.5f, .08f, 12.075f, true);
        private static readonly GlassFont fDrop = new GlassFont(GlassFace.Rajdhani, 700, 13, .12f, 13, true);
        private static readonly GlassFont fCheck = new GlassFont(GlassFace.Rajdhani, 700, 13, .12f, 13, false);
        private static readonly GlassFont fRow = new GlassFont(GlassFace.Rajdhani, 600, 15, .06f, 15, false);
        private static readonly GlassFont fPick = new GlassFont(GlassFace.Rajdhani, 700, 14, .12f, 14, true);
        private static readonly GlassFont fSlide = new GlassFont(GlassFace.Rajdhani, 700, 14, .06f, 14, true);
        private static readonly GlassFont fSearch = new GlassFont(GlassFace.Mono, 400, 13, 0, 13, false);
        private static readonly GlassFont fField = new GlassFont(GlassFace.Mono, 400, 12, 0, 12, false);
        private static readonly GlassFont fSetup = new GlassFont(GlassFace.Rajdhani, 700, 16, .08f, 16.8f, false);
        private static readonly GlassFont fLg = new GlassFont(GlassFace.Rajdhani, 700, 9.5f, .12f, 9.5f, true);
        private static readonly GlassFont fModName = new GlassFont(GlassFace.Rajdhani, 700, 15, .06f, 15, true);
        private static readonly GlassFont fStat = new GlassFont(GlassFace.Mono, 400, 12.5f, 0, 12.5f, false);

        private static readonly GlassGradient itemStripes = GlassGradient.Stripes(135, Color.FromArgb(23, 255, 95, 88), 2, 7);
        private static readonly GlassGradient itemStripesOn = GlassGradient.Stripes(135, Color.FromArgb(18, 94, 240, 246), 2, 7);
        private static readonly GlassGradient setupStripes = GlassGradient.Stripes(135, Color.FromArgb(15, 94, 240, 246), 2, 7);
        private static readonly GlassGradient itemFade = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(97, 110, 22, 34)), new GlassStop(1, Color.FromArgb(128, 40, 8, 14)));
        private static readonly GlassGradient itemFadeOn = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(128, 60, 30, 44)), new GlassStop(1, Color.FromArgb(153, 20, 8, 14)));
        private static readonly GlassGradient tileFade = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(82, 110, 22, 34)), new GlassStop(1, Color.FromArgb(115, 40, 8, 14)));
        private static readonly GlassGradient lgStripes = GlassGradient.Stripes(135, Color.FromArgb(18, 255, 95, 88), 2, 7);
        private static readonly GlassGradient ibStripes = GlassGradient.Stripes(135, Color.FromArgb(26, 255, 95, 88), 1.5f, 5);
        private static readonly GlassGradient sheen = GlassGradient.Linear(100, new GlassStop(0, Color.FromArgb(0, 94, 240, 246)), new GlassStop(.5f, Color.FromArgb(77, 94, 240, 246)), new GlassStop(1, Color.FromArgb(0, 94, 240, 246)));
        private static readonly GlassGradient charge = GlassGradient.Linear(90, new GlassStop(0, Color.FromArgb(0, 255, 255, 255)), new GlassStop(.5f, Color.FromArgb(153, 255, 255, 255)), new GlassStop(1, Color.FromArgb(0, 255, 255, 255)));

        private readonly Dictionary<string, GlassPath> paths = new Dictionary<string, GlassPath>(StringComparer.Ordinal);
        private readonly Dictionary<string, GlassFieldState> fieldStates = new Dictionary<string, GlassFieldState>(StringComparer.Ordinal);
        private readonly Dictionary<string, GlassScrollState> scrolls = new Dictionary<string, GlassScrollState>(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> flags = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly Dictionary<string, float> sliderLast = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> kinds = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> sliderDir = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> sliderStep = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly List<string> order = new List<string>();
        private List<string> previous = new List<string>();
        private readonly List<GlassOverlay> overlays = new List<GlassOverlay>();
        private readonly List<GlassClip> clips = new List<GlassClip>();
        private readonly List<string> scrollStack = new List<string>();
        private List<string> touchChain = new List<string>(), touchChainNext = new List<string>();
        private HashSet<string> grabs = new HashSet<string>(StringComparer.Ordinal), lastGrabs = new HashSet<string>(StringComparer.Ordinal);
        private bool touchLatched, touchLifted, gliding;
        private int emptyFrames;
        private float touchPending, glideSpeed, glideShown;
        private double glideFrom;
        private string nextHot, openMenu, closeMenu, lastFocus;
        private bool nextClickable, dirty, focusChanged;
        private PointF lastMouse = new PointF(-10000, -10000);
        private string specificSound;
        private bool pressSound;
        private double lastHoverSound = double.NegativeInfinity, lastSliderSound = double.NegativeInfinity;
        private int focusStep, menuHot;
        private float offsetX, offsetY;
        private RectangleF clip = new RectangleF(-100000, -100000, 200000, 200000);

        internal GlassCanvas G;
        internal GlassAnim Anim;
        internal double Now;
        internal PointF Mouse;
        internal PointF RawMouse = new PointF(-10000, -10000);
        internal bool Down, Pressed, Released, DoubleClick;
        internal bool Scrolling;
        internal float Wheel;
        internal Keys KeyDown;
        internal string Typed;
        internal string Hot, Active, Focus;
        internal bool KeyboardUsed;
        internal Cursor WantCursor;
        internal MainframeGlass Window;
        internal readonly List<GlassKeyEvent> Events = new List<GlassKeyEvent>();
        internal bool Booting;
        internal int Frames;
        internal float ScrollAlpha = 1;
        internal Action<string> Sound = GlassSound.Play;

        internal bool EditingText { get { return Focus != null && kinds.ContainsKey(Focus) && kinds[Focus] == KindField; } }
        internal bool MenuOpen { get { return openMenu != null; } }
        internal bool NeedsFrame { get { return dirty || EditingText; } }
        internal bool Dirty { get { return dirty; } }
        internal const double CaretBlinkMs = 530;

        internal double CaretWake(double now)
        {
            GlassFieldState field;
            if (!EditingText || !fieldStates.TryGetValue(Focus, out field)) return double.PositiveInfinity;
            return field.Blink + CaretBlinkMs * (Math.Floor((now - field.Blink) / CaretBlinkMs) + 1);
        }
        internal string Modal { get { return openMenu; } }

        private const int KindButton = 0, KindField = 1, KindArrows = 2, KindStep = 3, KindMenu = 4;

        internal static bool Full { get { return GlassMotion.Effective == GlassMotionMode.Full; } }

        internal static GlassFont Font(GlassText kind) { return fonts[(int)kind]; }

        internal void Begin(GlassCanvas canvas, GlassAnim anim, double now)
        {
            G = canvas;
            Anim = anim;
            Now = now;
            dirty = false;
            order.Clear();
            kinds.Clear();
            overlays.Clear();
            clips.Clear();
            scrollStack.Clear();
            nextHot = null;
            nextClickable = false;
            closeMenu = null;
            offsetX = offsetY = 0;
            clip = new RectangleF(-100000, -100000, 200000, 200000);
            RawMouse = Mouse;
            if (focusStep != 0 && previous.Count > 0)
            {
                int at = Focus == null ? -1 : previous.IndexOf(Focus);
                int n = previous.Count;
                at = at < 0 ? (focusStep > 0 ? 0 : n - 1) : ((at + focusStep) % n + n) % n;
                Focus = previous[at];
                KeyboardUsed = true;
            }
            focusStep = 0;
            if (Pressed) { KeyboardUsed = false; DoubleClick = DoubleClick && Pressed; }
            if (Events.Count != 0) KeyboardUsed = true;
            focusChanged = Focus != lastFocus;
            lastFocus = Focus;
            touchChainNext.Clear();
            grabs.Clear();
            MoveByTouch();
        }

        // Pressed on a slider or a scroll thumb, which drag by themselves, so a finger moving there isn't a page scroll.
        internal bool HotGrabs { get { return Hot != null && lastGrabs.Contains(Hot); } }
        internal bool TouchGliding { get { return gliding; } }

        internal void Grabs(string id) { grabs.Add(id); }

        // The finger moved dy down while panning: the lists under where it landed follow it next frame, inner list first.
        internal void TouchPan(float dy)
        {
            touchLatched = true;
            touchPending += dy;
            dirty = true;
        }

        // Returns whether a glide was running, so the touch that stops one doesn't also click.
        internal bool TouchLanded()
        {
            bool was = gliding;
            gliding = touchLatched = touchLifted = false;
            touchPending = 0;
            emptyFrames = 0;
            touchChain.Clear();
            return was;
        }

        internal void TouchLift(float speed, double now)
        {
            dirty = true;
            touchLifted = true;
            if (speed == 0 || !touchLatched || !Full) return;
            gliding = true;
            glideSpeed = speed;
            glideFrom = now;
            glideShown = 0;
        }

        internal float ScrollTarget(string id)
        {
            GlassScrollState s;
            return scrolls.TryGetValue(id, out s) ? s.Target : 0;
        }

        private void MoveByTouch()
        {
            if (Wheel != 0) gliding = false;
            // A finger can move before any frame drew with it on the page, so its drag waits one frame for the lists under it;
            // if there are none, there is nothing to move.
            if (touchLatched && touchChain.Count == 0)
            {
                if (++emptyFrames <= 1) { dirty = true; return; }
                gliding = false;
                touchPending = 0;
            }
            else emptyFrames = 0;
            float move = touchPending;
            touchPending = 0;
            if (gliding)
            {
                double t = Math.Max(0, Now - glideFrom);
                float at = TouchGesture.Glided(glideSpeed, t);
                move += at - glideShown;
                glideShown = at;
                if (TouchGesture.GlideOver(glideSpeed, t)) gliding = false;
            }
            if (move != 0)
            {
                Scrolling = true;
                if (Math.Abs(PanChain(move)) < .01f && Math.Abs(move) >= .5f) gliding = false;
            }
            if (gliding) dirty = true;
            else if (touchLifted) touchLatched = touchLifted = false;
        }

        private float PanChain(float move)
        {
            float left = -move;
            for (int i = touchChain.Count - 1; i >= 0 && Math.Abs(left) > .001f; i--)
            {
                GlassScrollState list;
                if (!scrolls.TryGetValue(touchChain[i], out list)) continue;
                float before = list.Target;
                list.Target = Math.Max(0, Math.Min(list.Max, before + left));
                list.Snap = true;
                left -= list.Target - before;
            }
            return -move - left;
        }

        internal void End()
        {
            FlushOverlays();
            if (closeMenu != null && openMenu == closeMenu) openMenu = null;
            if (Pressed && Active != null && Active != nextHot) Active = nextHot;
            if (Released || !Down) Active = null;
            if (specificSound != null)
            {
                if (specificSound == "slider-tick") lastSliderSound = Now;
                Sound(specificSound);
            }
            else if (pressSound) Sound("ui-press");
            else if (!Scrolling && Wheel == 0 && RawMouse != lastMouse && nextClickable && nextHot != Hot && Now - lastHoverSound >= 45)
            {
                lastHoverSound = Now;
                Sound("ui-hover");
            }
            lastMouse = RawMouse;
            specificSound = null;
            pressSound = Scrolling = false;
            if (nextHot != Hot) dirty = true;
            Hot = nextHot;
            WantCursor = nextClickable && Hot != null ? Cursors.Hand : null;
            if (Pressed && Focus != null && (Hot == null || (!kinds.ContainsKey(Hot) && !Hot.StartsWith(Focus + ".", StringComparison.Ordinal)))) Focus = null;
            Pressed = Released = DoubleClick = false;
            Wheel = 0;
            if (!touchLatched || touchChain.Count == 0) { List<string> swap = touchChain; touchChain = touchChainNext; touchChainNext = swap; }
            HashSet<string> spareGrabs = lastGrabs; lastGrabs = grabs; grabs = spareGrabs;
            Frames++;
            Events.Clear();
            KeyDown = Keys.None;
            Typed = null;
            previous = new List<string>(order);
        }

        internal void SwitchSound(bool on) { specificSound = on ? "switch-on" : "switch-off"; }
        internal void TabSound() { specificSound = "ui-tab"; }
        internal void PickSound() { specificSound = "drop-pick"; }
        internal void PageSound() { specificSound = "page-open"; }
        internal void Cue(string cue) { specificSound = cue; dirty = true; }

        internal void SliderSound()
        {
            if (Now - lastSliderSound >= 40) specificSound = "slider-tick";
        }

        internal void FlushOverlays()
        {
            for (int i = 0; i < overlays.Count; i++)
            {
                G.Save();
                G.Translate(overlays[i].X, overlays[i].Y);
                try { overlays[i].Draw(); }
                finally { G.Restore(); }
            }
            overlays.Clear();
        }

        internal void EnterPage(float x, float y, RectangleF visible)
        {
            offsetX = x;
            offsetY = y;
            Mouse = new PointF(RawMouse.X - x, RawMouse.Y - y);
            clip = new RectangleF(x + visible.X, y + visible.Y, visible.Width, visible.Height);
        }

        internal void LeavePage()
        {
            offsetX = offsetY = 0;
            Mouse = RawMouse;
            clip = new RectangleF(-100000, -100000, 200000, 200000);
        }

        internal bool Escape()
        {
            if (openMenu != null) { closeMenu = openMenu; dirty = true; return true; }
            if (Focus != null && kinds.ContainsKey(Focus) && kinds[Focus] == KindField) { Focus = null; dirty = true; return true; }
            return false;
        }

        internal void Move(int step) { focusStep = step; dirty = true; }

        internal void Forget()
        {
            Hot = Active = Focus = null;
            openMenu = null;
            previous.Clear();
        }

        private static Color A(float alpha, int r, int g, int b) { return Color.FromArgb((int)Math.Round(alpha * 255), r, g, b); }
        private static Color Fade(Color c, float k) { return Color.FromArgb((int)Math.Round(c.A * k), c.R, c.G, c.B); }

        private GlassPath Shape(string kind, float w, float h, float c)
        {
            string key = kind + "|" + w.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "|" + h.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "|" + c.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            GlassPath path;
            if (paths.TryGetValue(key, out path)) return path;
            RectangleF r = new RectangleF(0, 0, w, h);
            switch (kind)
            {
                case "cut": path = GlassPath.CutBottomRight(r, c); break;
                case "rim": path = GlassPath.RimBottomRight(r, c, 1); break;
                case "tl": path = GlassPath.CutTopLeft(r, c); break;
                case "tlrim": path = GlassPath.RimTopLeft(r, c, 1); break;
                default: path = GlassPath.Rect(r); break;
            }
            if (paths.Count > 400) paths.Clear();
            paths[key] = path;
            return path;
        }

        private float Measure(string text, GlassFont font)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return G.Measure(text, font, 100000, 1).Width;
        }

        private void Txt(string text, GlassFont font, Color colour, RectangleF box, GlassAlign align)
        {
            if (string.IsNullOrEmpty(text)) return;
            G.Text(text, font, colour, new RectangleF(box.X, box.Y + (box.Height - font.Line) / 2, box.Width, font.Line), align, 1, false);
        }

        private void Icon(string name, RectangleF box, Color colour)
        {
            if (string.IsNullOrEmpty(name)) return;
            try { GlassIcons.Plain(G, name, box, colour); }
            catch (KeyNotFoundException) { }
        }

        private void IconRich(string name, RectangleF box, GlassHue hue, float split = 0)
        {
            if (string.IsNullOrEmpty(name)) return;
            try { GlassIcons.Rich(G, name, box, hue, split); }
            catch (KeyNotFoundException) { }
        }

        private static Color HueColour(GlassHue hue)
        {
            switch (hue)
            {
                case GlassHue.Cyan: return Cyan;
                case GlassHue.Gold: return Gold;
                case GlassHue.Blue: return Color.FromArgb(56, 176, 255);
                case GlassHue.Pink: return Color.FromArgb(255, 79, 156);
                default: return Color.FromArgb(255, 93, 102);
            }
        }

        private Color Tween(string key, Color target, float ms)
        {
            return Anim.Value(key, target, ms, GlassEase.Out, GlassKind.Look, Now);
        }

        private float TweenMove(string key, float target, float ms)
        {
            return Anim.Value(key, target, ms, GlassEase.Out, GlassKind.Move, Now);
        }

        private bool Flag(string key, bool value)
        {
            bool old;
            bool had = flags.TryGetValue(key, out old);
            flags[key] = value;
            return had && old != value;
        }

        internal void Label(string text, GlassText kind, Color colour, RectangleF box, GlassAlign align)
        {
            GlassFont font = fonts[(int)kind];
            G.Text(text, font, colour, box, align, 1, false);
        }

        internal void Label(string text, GlassText kind, Color colour, RectangleF box, GlassAlign align, int lines)
        {
            GlassFont font = fonts[(int)kind];
            G.Text(text, font, colour, box, align, lines, lines > 0);
        }

        internal void Label(string text, GlassText kind, Color colour, float x, float y)
        {
            G.Text(text, fonts[(int)kind], colour, x, y);
        }

        internal void BeginPose(GlassPose pose, RectangleF box)
        {
            float cx = box.X + box.Width / 2, cy = box.Y + box.Height / 2;
            G.PushOpacity(pose.Opacity);
            G.Save();
            G.Translate(pose.X, pose.Y);
            if (pose.ScaleX != 1 || pose.ScaleY != 1) G.ScaleAt(pose.ScaleX, pose.ScaleY, cx, cy);
            if (pose.Rotation != 0) G.RotateAt(pose.Rotation, cx, cy);
            if (pose.SkewX != 0) G.SkewAt(pose.SkewX, 0, cx, cy);
        }

        internal void EndPose()
        {
            G.Restore();
            G.Pop();
        }

        internal bool Over(RectangleF box)
        {
            return box.Contains(Mouse) && clip.Contains(new PointF(Mouse.X + offsetX, Mouse.Y + offsetY));
        }

        private bool Candidate(string id, RectangleF box, bool clickable)
        {
            if (openMenu != null && id != openMenu && !id.StartsWith(openMenu + ".", StringComparison.Ordinal)) return false;
            if (!Over(box)) return false;
            nextHot = id;
            nextClickable = clickable;
            return true;
        }

        private bool Interact(string id, RectangleF box, bool focusable, int kind)
        {
            if (focusable) { order.Add(id); kinds[id] = kind; }
            Candidate(id, box, true);
            bool click = false;
            if (Pressed && Hot == id)
            {
                Active = id;
                if (focusable) Focus = id;
            }
            if (Released && Active == id)
            {
                if (Hot == id) click = pressSound = true;
                Active = null;
            }
            if (focusable && Focus == id)
            {
                if (focusChanged && KeyboardUsed) Reveal(box);
                for (int i = 0; i < Events.Count; i++)
                {
                    GlassKeyEvent e = Events[i];
                    if (e.IsChar) continue;
                    if (kind == KindButton && (e.Key == Keys.Enter || e.Key == Keys.Space)) click = pressSound = true;
                    else if (kind == KindStep)
                    {
                        if (e.Key == Keys.Left || e.Key == Keys.Up) Move(-1);
                        else if (e.Key == Keys.Right || e.Key == Keys.Down) Move(1);
                        else if (e.Key == Keys.Enter || e.Key == Keys.Space) click = pressSound = true;
                    }
                }
            }
            return click;
        }

        private void Reveal(RectangleF box)
        {
            if (scrollStack.Count == 0) return;
            GlassScrollState s = scrolls[scrollStack[scrollStack.Count - 1]];
            if (box.Top < s.Target) s.Target = Math.Max(0, box.Top - 8);
            else if (box.Bottom > s.Target + s.View) s.Target = Math.Min(s.Max, box.Bottom - s.View + 8);
        }

        private float PressOf(string id, bool active)
        {
            return Anim.Value(id + ".p", active ? 1f : 0f, active ? GlassMoves.PunchMs : GlassMoves.BounceMs, GlassEase.Back, GlassKind.Move, Now);
        }

        internal bool Hit(string id, RectangleF box)
        {
            return Interact(id, box, true, KindButton);
        }

        internal bool TabHit(string id, RectangleF box)
        {
            bool click = Hit(id, box);
            if (click) TabSound();
            return click;
        }

        internal bool IsHot(string id) { return id != null && id == Hot; }
        internal bool IsDown(string id) { return id != null && id == Active; }

        internal float HoverT(string id, float ms)
        {
            return Anim.Value(id + ".h", IsHot(id) ? 1f : 0f, ms, GlassEase.Out, GlassKind.Look, Now);
        }

        internal float PressT(string id)
        {
            return PressOf(id, IsDown(id) && IsHot(id));
        }

        internal void FocusRing(string id, RectangleF box)
        {
            if (Focus != id || !KeyboardUsed) return;
            G.Stroke(GlassPath.Rect(new RectangleF(box.X - 2.5f, box.Y - 2.5f, box.Width + 5, box.Height + 5)), Cyan, 1);
        }

        private bool Pressing(string id) { return IsDown(id) && IsHot(id); }
        internal void PressBegin(string id, RectangleF box, float scale) { PressScale(id, box, 1 - scale, 0); }
        internal void PressEnd() { G.Restore(); }

        private void PressScale(string id, RectangleF box, float amount, float lift)
        {
            float p = Full ? PressOf(id, Pressing(id)) : 0;
            float s = 1 - amount * p;
            float lifted = lift == 0 || !Full ? 0 : lift * (1 - p) * Anim.Value(id + ".l", IsHot(id) ? 1f : 0f, GlassMoves.BounceMs, GlassEase.Back, GlassKind.Move, Now);
            G.Save();
            if (lifted != 0) G.Translate(0, lifted);
            if (s != 1) G.ScaleAt(s, s, box.X + box.Width / 2, box.Y + box.Height / 2);
        }

        private bool Auto(ref RectangleF box, string text, GlassFont font, float pad)
        {
            if (box.Width > 0) return false;
            box = new RectangleF(box.X, box.Y, (float)Math.Ceiling(Measure(text, font)) + pad * 2, box.Height);
            return true;
        }

        internal bool Button(string id, RectangleF box, string text, GlassButton style)
        {
            return ButtonCore(id, box, text, style, null, false);
        }

        internal bool Button(string id, RectangleF box, string text, GlassButton style, string keyCap, bool lit)
        {
            return ButtonCore(id, box, text, style, keyCap, lit);
        }

        private bool ButtonCore(string id, RectangleF box, string text, GlassButton style, string keyCap, bool lit)
        {
            bool arrow = text != null && text.EndsWith(">", StringComparison.Ordinal);
            if (arrow) text = text.Substring(0, text.Length - 1).TrimEnd();
            switch (style)
            {
                case GlassButton.Link: return LinkCore(id, box, text);
                case GlassButton.Ob:
                case GlassButton.ObSmall: return OutlineCore(id, box, text, style == GlassButton.ObSmall, arrow);
                case GlassButton.Cta:
                case GlassButton.CtaSmall: return CtaCore(id, box, text, style == GlassButton.CtaSmall, keyCap, lit);
                default: return CutCore(id, box, text, style, arrow);
            }
        }

        internal bool IconButton(string id, RectangleF box, string icon)
        {
            glyph = icon;
            try { return CutCore(id, box, "", GlassButton.KGhost, false); }
            finally { glyph = null; }
        }

        private string glyph;
        private int tone;

        internal bool KTone(string id, RectangleF box, string text, int kind)
        {
            tone = kind;
            try { return CutCore(id, box, text, GlassButton.KSmall, false); }
            finally { tone = 0; }
        }

        internal bool BackTriButton(string id, RectangleF box, string text)
        {
            return CutCore(id, box, text, GlassButton.KSmall, false, true);
        }

        internal bool BackButton(string id, RectangleF box, string text)
        {
            return CutCore(id, box, text, GlassButton.KSmall, false, true);
        }

        internal bool DotButton(string id, RectangleF box, string text, bool on)
        {
            return CutCore(id, box, text, GlassButton.KSmall, false, false, on ? 1 : 0);
        }

        internal float ButtonFit(string text, GlassButton style, bool dot = false)
        {
            bool small = style == GlassButton.KSmall || style == GlassButton.ObSmall;
            GlassFont font = style == GlassButton.Ob ? fOb : style == GlassButton.ObSmall ? fObSmall : style == GlassButton.KRedWide ? fKRedWide : small ? fKSmall : fK;
            return (float)Math.Ceiling(Measure(text ?? "", font)) + (small ? 18 : 24) + (dot ? 12 : 0);
        }

        private bool CutCore(string id, RectangleF box, string text, GlassButton style, bool arrow, bool back = false, int dot = -1)
        {
            bool small = style == GlassButton.KSmall;
            GlassFont font = style == GlassButton.KRedWide ? fKRedWide : small ? fKSmall : fK;
            float pad = small ? 9 : 12;
            if (box.Width <= 0) box = new RectangleF(box.X, box.Y, (float)Math.Ceiling(Measure(text, font)) + pad * 2 + (arrow || back ? 12 : 0), box.Height > 0 ? box.Height : (small ? 24 : 30));
            bool click = Interact(id, box, true, KindButton);
            bool hot = IsHot(id), ghost = style == GlassButton.KGhost, red = style == GlassButton.KRed || style == GlassButton.KRedWide;
            float h = box.Height;
            Color fill = red ? (hot ? Color.FromArgb(255, 106, 98) : Rim) : (hot ? A(.18f, 232, 66, 70) : A(0, 232, 66, 70));
            Color ink = red ? Deep : dot == 1 ? Cyan : (hot ? SalmonHot : Salmon);
            Color rim = Focus == id && KeyboardUsed || dot == 1 ? Cyan : ButtonRim;
            if (tone > 0)
            {
                ink = Cyan;
                rim = tone == 2 ? Cyan : A(.8f, 94, 240, 246);
                if (tone == 2) fill = A(hot ? .18f : .1f, 94, 240, 246);
            }
            fill = Tween(id + ".f", fill, GlassMoves.LightMs);
            ink = Tween(id + ".i", ink, GlassMoves.LightMs);
            rim = Tween(id + ".r", rim, GlassMoves.LightMs);
            PressScale(id, box, 1 - GlassMoves.SmallPunch, 0);
            G.Save();
            G.Translate(box.X, box.Y);
            G.Fill(Shape("cut", box.Width, h, 7), fill);
            if (!ghost && !red) G.Fill(Shape("rim", box.Width, h, 7), rim);
            G.Restore();
            float tw = Measure(text, font) + (arrow || back || dot >= 0 ? 12 : 0);
            float x = box.X + (box.Width - tw) / 2;
            GlassTextProbe probe = G as GlassTextProbe;
            if (probe != null && !string.IsNullOrEmpty(text)) probe.Fit(text, box, tw);
            if (dot >= 0)
            {
                if (Flag(id + ".on", dot == 1) && dot == 1) Anim.Play(id + ".tick", Now);
                float cx = x + 3, cy = box.Y + h / 2;
                float lit = Anim.Value(id + ".d", dot == 1 ? 1f : 0f, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, Now);
                float tk = Full ? Anim.Run(id + ".tick", 0, GlassMoves.TickMs, Now) : -1;
                float scale = tk >= 0 && tk < 1 ? GlassMoves.Tick(tk) : 1;
                float angle = tk >= 0 && tk < 1 ? 45 * GlassEase.Back.At(tk) : 45;
                RectangleF sq = new RectangleF(cx - 3, cy - 3, 6, 6);
                G.Save();
                G.RotateAt(angle, cx, cy);
                if (scale != 1) G.ScaleAt(scale, scale, cx, cy);
                if (lit > 0)
                {
                    G.Blur(GlassPath.Rect(sq), A(.8f * lit, 94, 240, 246), 3);
                    G.Fill(sq, A(lit, 94, 240, 246));
                }
                if (lit < 1) G.Inset(sq, Color.FromArgb((int)(255 * (1 - lit)), ink), 1);
                G.Restore();
            }
            if (back) Icon("chevron-left", new RectangleF(x, box.Y + (h - 9) / 2, 6, 9), ink);
            if (!string.IsNullOrEmpty(text)) G.Text(text, font, ink, new RectangleF(x + (back || dot >= 0 ? 12 : 0), box.Y + (h - font.Line) / 2, box.Width, font.Line), GlassAlign.Left, 1, false);
            if (arrow) Icon("chevron-right", new RectangleF(x + tw - 6, box.Y + (h - 9) / 2, 6, 9), ink);
            if (glyph != null) Icon(glyph, new RectangleF(box.X + (box.Width - 12) / 2, box.Y + (h - 12) / 2, 12, 12), ink);
            G.Restore();
            FocusRing(id, box);
            return click;
        }

        internal bool WideButton(string id, RectangleF box, string label, string value)
        {
            bool click = Interact(id, box, true, KindButton);
            bool hot = IsHot(id);
            Color fill = Tween(id + ".f", hot ? A(.18f, 232, 66, 70) : A(0, 232, 66, 70), GlassMoves.LightMs);
            Color ink = Tween(id + ".i", hot ? SalmonHot : Salmon, GlassMoves.LightMs);
            Color rim = Focus == id && KeyboardUsed ? Cyan : ButtonRim;
            PressScale(id, box, 1 - GlassMoves.SmallPunch, 0);
            G.Save();
            G.Translate(box.X, box.Y);
            G.Fill(Shape("cut", box.Width, box.Height, 7), fill);
            G.Fill(Shape("rim", box.Width, box.Height, 7), rim);
            G.Restore();
            float vw = string.IsNullOrEmpty(value) ? 0 : Math.Min(box.Width * .45f, Measure(value, fKRedWide) + 4);
            float lw = box.Width - 12 - 25 - (vw > 0 ? vw + 8 : 0);
            G.Text(label, fKRedWide, ink, new RectangleF(box.X + 12, box.Y + (box.Height - fKRedWide.Line) / 2, Math.Max(10, lw), fKRedWide.Line), GlassAlign.Left, 1, true);
            if (vw > 0) G.Text(value, fKRedWide, Cyan, new RectangleF(box.Right - 25 - vw, box.Y + (box.Height - fKRedWide.Line) / 2, vw, fKRedWide.Line), GlassAlign.Right, 1, true);
            Icon("chevron-right", new RectangleF(box.Right - 18, box.Y + (box.Height - 9) / 2, 6, 9), Cyan);
            G.Restore();
            FocusRing(id, box);
            return click;
        }

        private bool OutlineCore(string id, RectangleF box, string text, bool small, bool arrow)
        {
            GlassFont font = small ? fObSmall : fOb;
            float pad = small ? 9 : 12;
            if (box.Width <= 0) box = new RectangleF(box.X, box.Y, (float)Math.Ceiling(Measure(text, font)) + pad * 2 + (arrow ? 12 : 0), box.Height > 0 ? box.Height : (small ? 24 : 30));
            bool click = Interact(id, box, true, KindButton);
            bool hot = IsHot(id);
            Color fill = Tween(id + ".f", hot ? A(.12f, 255, 95, 88) : A(0, 255, 95, 88), GlassMoves.LightMs);
            PressScale(id, box, 1 - GlassMoves.SmallPunch, 0);
            G.Fill(box, fill);
            G.Inset(box, A(.7f, 255, 95, 88), 1);
            float tw = Measure(text, font) + (arrow ? 12 : 0);
            float x = box.X + (box.Width - tw) / 2;
            GlassTextProbe probe = G as GlassTextProbe;
            if (probe != null && !string.IsNullOrEmpty(text)) probe.Fit(text, box, tw);
            G.Text(text, font, Red, new RectangleF(x, box.Y + (box.Height - font.Line) / 2, box.Width, font.Line), GlassAlign.Left, 1, false);
            if (arrow) Icon("chevron-right", new RectangleF(x + tw - 6, box.Y + (box.Height - 9) / 2, 6, 9), Red);
            G.Restore();
            FocusRing(id, box);
            return click;
        }

        private bool LinkCore(string id, RectangleF box, string text)
        {
            if (box.Width <= 0) box = new RectangleF(box.X, box.Y, (float)Math.Ceiling(Measure(text, fLink)), box.Height > 0 ? box.Height : 16);
            bool click = Interact(id, box, true, KindButton);
            Color ink = Tween(id + ".i", IsHot(id) ? SalmonHot : Soft, GlassMoves.LightMs);
            Txt(text, fLink, ink, box, GlassAlign.Left);
            if (IsHot(id))
            {
                float w = Math.Min(box.Width, Measure(text, fLink));
                float y = box.Y + (box.Height + fLink.Line) / 2 - 1.5f;
                G.Fill(new RectangleF(box.X, y, w, 1), ink);
            }
            FocusRing(id, box);
            return click;
        }

        private bool CtaCore(string id, RectangleF box, string text, bool small, string keyCap, bool lit)
        {
            GlassFont font = small ? fCtaSmall : fCta;
            float cut = small ? 8 : 10;
            float keyW = 0;
            if (keyCap != null) keyW = Math.Max(small ? 18 : 20, Measure(keyCap, fKey) + 10);
            if (box.Width <= 0) box = new RectangleF(box.X, box.Y, (float)Math.Ceiling(Measure(text, font)) + (small ? 22 : 28) + (keyCap != null ? 12 + keyW : 0), box.Height > 0 ? box.Height : (small ? 34 : 42));
            bool click = Interact(id, box, true, KindButton);
            bool hot = IsHot(id);
            Color fill = Tween(id + ".f", hot ? Color.FromArgb(162, 248, 251) : Cyan, GlassMoves.LightMs);
            if (Flag(id + ".lit", lit) && lit) Anim.Play(id + ".on", Now);
            PressScale(id, box, 1 - GlassMoves.WidePunch, 0);
            G.Save();
            G.Translate(box.X, box.Y);
            GlassPath shape = Shape("cut", box.Width, box.Height, cut);
            G.Fill(shape, fill);
            float t = Anim.Run(id + ".on", 0, GlassMoves.ChargeMs, Now);
            if (Full && t >= 0 && t < 1)
            {
                float x = GlassMoves.Charge(t, box.Width);
                G.PushClip(shape);
                G.Fill(new RectangleF(x, 0, box.Width, box.Height), charge, new RectangleF(x, 0, box.Width, box.Height));
                G.Pop();
            }
            Color ink = Color.FromArgb(6, 18, 26);
            float padL = small ? 12 : 14, padR = small ? 10 : 14;
            G.Text(text, font, ink, new RectangleF(padL, (box.Height - font.Line) / 2, box.Width, font.Line), GlassAlign.Left, 1, false);
            if (keyCap != null)
            {
                RectangleF k = new RectangleF(box.Width - padR - keyW, (box.Height - (small ? 18 : 20)) / 2, keyW, small ? 18 : 20);
                G.Inset(k, A(.65f, 6, 18, 26), 1);
                Txt(keyCap, fKey, ink, k, GlassAlign.Center);
            }
            G.Restore();
            G.Restore();
            FocusRing(id, box);
            return click;
        }

        internal bool KeyCap(string id, RectangleF box, string cap)
        {
            if (box.Width <= 0) box = new RectangleF(box.X, box.Y, Math.Max(20, Measure(cap, fKey) + 10), box.Height > 0 ? box.Height : 20);
            bool click = Interact(id, box, true, KindButton);
            G.Inset(box, A(.75f, 255, 95, 88), 1);
            Txt(cap, fKey, Red, box, GlassAlign.Center);
            FocusRing(id, box);
            return click;
        }

        internal bool Tab(string id, RectangleF box, string icon, string text, bool on)
        {
            bool click = TabHit(id, box);
            bool hot = IsHot(id);
            Color ink = Tween(id + ".i", on ? Cyan : (hot ? Color.FromArgb(255, 156, 150) : Red), GlassMoves.LightMs);
            if (Flag(id + ".on", on) && on) Anim.Play(id + ".pop", Now);
            float lift = Full ? -2 * Anim.Value(id + ".l", hot ? 1f : 0f, GlassMoves.BounceMs, GlassEase.Back, GlassKind.Move, Now) : 0;
            float press = Full ? PressOf(id, Pressing(id)) : 0;
            float pop = 1;
            float t = Anim.Run(id + ".pop", 0, GlassMoves.PopMs, Now);
            if (t >= 0 && t < 1 && Full) pop = GlassMoves.Pop(t);
            RectangleF ib = new RectangleF(box.X + (box.Width - 20) / 2, box.Y + 8, 20, 20);
            G.Save();
            G.Translate(0, lift * (1 - press) + press * GlassMoves.NavPunchY);
            float s = pop * (1 - (1 - GlassMoves.NavPunchScale) * press);
            if (s != 1) G.ScaleAt(s, s, ib.X + 10, ib.Y + 10);
            Icon(icon, ib, ink);
            G.Restore();
            G.Text(text, fNav, ink, new RectangleF(box.X, box.Y + 32, box.Width, 12), GlassAlign.Center, 1, false);
            FocusRing(id, box);
            return click;
        }

        internal bool Chip(string id, RectangleF box, string icon, string text, int count, bool on, GlassHue? hue = null)
        {
            bool click = Interact(id, box, true, KindStep);
            if (click) TabSound();
            bool hot = IsHot(id);
            Color fill = Tween(id + ".f", on ? A(.08f, 94, 240, 246) : (hot ? A(.14f, 255, 95, 88) : A(.18f, 90, 18, 28)), GlassMoves.LightMs);
            Color ink = Tween(id + ".i", on ? Cyan : Red, GlassMoves.LightMs);
            if (Flag(id + ".on", on) && on) Anim.Play(id + ".pop", Now);
            PressScale(id, box, 1 - GlassMoves.SmallPunch, 0);
            G.Fill(box, fill);
            G.Inset(box, A(.35f, 255, 95, 88), 1);
            float pop = 1;
            float t = Anim.Run(id + ".pop", 0, GlassMoves.PopMs, Now);
            if (t >= 0 && t < 1 && Full) pop = GlassMoves.Pop(t);
            RectangleF ib = new RectangleF(box.X + (box.Width - 18) / 2, box.Y + 6.5f, 18, 18);
            G.Save();
            if (pop != 1) G.ScaleAt(pop, pop, ib.X + 9, ib.Y + 9);
            if (hue.HasValue && !string.IsNullOrEmpty(icon))
            {
                try { GlassIcons.Fill(G, icon, ib, hue.Value); }
                catch (KeyNotFoundException) { }
            }
            else Icon(icon, ib, ink);
            G.Restore();
            string number = count >= 0 ? count.ToString() : null;
            float lw = Measure(text, fChip), sp = number == null ? 0 : 4, nw = number == null ? 0 : Measure(number, fChip);
            float x = box.X + (box.Width - (lw + sp + nw)) / 2, y = box.Y + 28.5f;
            G.Text(text, fChip, ink, new RectangleF(x, y, lw + 4, 11), GlassAlign.Left, 1, false);
            if (number != null) G.Text(number, fChip, Fade(ink, .75f), new RectangleF(x + lw + sp, y, nw + 4, 11), GlassAlign.Left, 1, false);
            G.Restore();
            FocusRing(id, box);
            return click;
        }

        internal void ChipRing(string group, RectangleF target)
        {
            float x = Anim.Value(group + ".rx", target.X, GlassMoves.ChipSnapMs, GlassEase.Snap, GlassKind.Move, Now);
            float y = Anim.Value(group + ".ry", target.Y, GlassMoves.ChipSnapMs, GlassEase.Snap, GlassKind.Move, Now);
            RectangleF r = new RectangleF(x, y, target.Width, target.Height);
            G.Save();
            G.Translate(x, y);
            G.Blur(Shape("rect", r.Width, r.Height, 0), A(GlassMoves.ChipGlowAlpha, 94, 240, 246), GlassMoves.ChipGlow / 2);
            G.Restore();
            G.Inset(r, Cyan, 1);
        }

        private void ItemBack(RectangleF box, bool on, float hover)
        {
            G.Fill(box, on ? itemFadeOn : itemFade, box);
            G.Fill(box, on ? itemStripesOn : itemStripes, box);
            Color rim = on ? A(.55f, 94, 240, 246) : Color.FromArgb((int)Math.Round((.3f + .6f * hover) * 255), 255, 95, 88);
            G.Inset(box, rim, 1);
        }

        private void Brackets(RectangleF b, Color c)
        {
            float l = 12, w = 2;
            G.Fill(new RectangleF(b.Left, b.Top, l, w), c); G.Fill(new RectangleF(b.Left, b.Top, w, l), c);
            G.Fill(new RectangleF(b.Right - l, b.Top, l, w), c); G.Fill(new RectangleF(b.Right - w, b.Top, w, l), c);
            G.Fill(new RectangleF(b.Left, b.Bottom - w, l, w), c); G.Fill(new RectangleF(b.Left, b.Bottom - l, w, l), c);
            G.Fill(new RectangleF(b.Right - l, b.Bottom - w, l, w), c); G.Fill(new RectangleF(b.Right - w, b.Bottom - l, w, l), c);
        }

        internal bool Tile(string id, RectangleF box, string icon, GlassHue hue, string tag, string name, bool picked)
        {
            bool click = Interact(id, box, true, KindStep);
            bool hot = IsHot(id);
            if (Flag(id + ".on", picked) && picked) { Anim.Play(id + ".lock", Now); Anim.Play(id + ".sheen", Now); }
            float hover = Anim.Value(id + ".g", hot ? 1f : 0f, GlassMoves.GlowMs, GlassEase.Out, GlassKind.Move, Now);
            float rim = Anim.Value(id + ".rim", hot ? 1f : 0f, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, Now);
            PressScale(id, box, 1 - GlassMoves.TilePunch, GlassMoves.HoverY);
            ItemBack(box, picked, rim);
            GlassIcons.Glow(G, box, hue, .5f + (GlassMoves.GlowOpacity - .5f) * hover);
            float lift = Full ? -2 * Anim.Value(id + ".il", hot ? 1f : 0f, GlassMoves.BounceMs, GlassEase.Back, GlassKind.Move, Now) : 0;
            IconRich(icon, new RectangleF(box.X + (box.Width - 38) / 2, box.Y + 17 + lift, 38, 38), hue, .8f);
            if (!string.IsNullOrEmpty(tag)) G.Text(tag, fTag, HueColour(hue), new RectangleF(box.X + 7, box.Y + 7, box.Width - 14, 10), GlassAlign.Left, 1, false);
            if (!string.IsNullOrEmpty(name))
            {
                float nh = G.Measure(name, fName, box.Width - 8, 2).Height;
                if (nh < fName.Line) nh = fName.Line;
                G.Text(name, fName, Ink, new RectangleF(box.X + 4, box.Bottom - 7 - nh, box.Width - 8, nh), GlassAlign.Center, 2, false);
            }
            if (picked)
            {
                float st = Anim.Run(id + ".sheen", 0, GlassMoves.SweepMs, Now);
                if (st >= 0 && st < 1 && Full)
                {
                    float sw = box.Width * GlassMoves.SheenWidth;
                    float x = box.X + box.Width * GlassMoves.SheenLeft + GlassMoves.Sweep(st, sw);
                    G.PushClip(box);
                    G.Fill(new RectangleF(x, box.Y, sw, box.Height), sheen, new RectangleF(x, box.Y, sw, box.Height));
                    G.Pop();
                }
                float lt = Anim.Run(id + ".lock", 0, Full ? GlassMoves.LockMs : GlassMoves.ReducedInMs, Now);
                GlassPose pose = lt >= 0 && lt < 1 ? (Full ? GlassMoves.Lock(lt) : FadePose(lt)) : new GlassPose(1);
                RectangleF br = new RectangleF(box.X - 5, box.Y - 5, box.Width + 10, box.Height + 10);
                BeginPose(pose, br);
                Brackets(br, Cyan);
                EndPose();
            }
            G.Restore();
            FocusRing(id, box);
            return click;
        }

        private static GlassPose FadePose(float t)
        {
            return new GlassPose(GlassMoves.FadeIn(t));
        }

        internal int Dropdown(string id, RectangleF box, string label, string[] options, int index)
        {
            bool click = Interact(id, box, true, KindMenu);
            bool open = openMenu == id;
            bool byKey = false;
            if (!open && Focus == id)
                for (int i = 0; i < Events.Count; i++)
                    if (!Events[i].IsChar && (Events[i].Key == Keys.Enter || Events[i].Key == Keys.Space)) { click = true; byKey = true; }
            bool hot = IsHot(id);
            int result = index;
            Color rim = Tween(id + ".r", hot ? Red : A(.6f, 255, 95, 88), GlassMoves.LightMs);
            PressScale(id, box, 1 - GlassMoves.SmallPunch, 0);
            G.Fill(box, A(.25f, 90, 18, 28));
            G.Inset(box, rim, 1);
            string shown = !string.IsNullOrEmpty(label) ? label : (options != null && index >= 0 && index < options.Length ? options[index] : "");
            Txt(shown, fDrop, Ink, new RectangleF(box.X + 10, box.Y, box.Width - 36, box.Height), GlassAlign.Left);
            float turn = Anim.Value(id + ".t", open ? 1f : 0f, GlassMoves.RailMs + 20, GlassEase.Out, GlassKind.Move, Now);
            G.Save();
            G.RotateAt(180 * turn, box.Right - 10 - 4.5f, box.Y + box.Height / 2);
            Icon("chevron-down", new RectangleF(box.Right - 10 - 9, box.Y + (box.Height - 6) / 2, 9, 6), Ink);
            G.Restore();
            G.Restore();
            FocusRing(id, box);
            if (click)
            {
                if (open) closeMenu = id;
                else { openMenu = id; menuHot = byKey ? Math.Max(0, index) : -1; Anim.Play(id + ".drop", Now); dirty = true; specificSound = "drop-open"; }
                return result;
            }
            if (!open || options == null) return result;
            float mw = box.Width, mh = 8 + options.Length * 28;
            RectangleF menu = new RectangleF(box.Right - mw, box.Y + 32, mw, mh);
            if (Pressed && !menu.Contains(Mouse) && !box.Contains(Mouse)) closeMenu = id;
            if (Focus == id)
            {
                for (int i = 0; i < Events.Count; i++)
                {
                    GlassKeyEvent e = Events[i];
                    if (e.IsChar) continue;
                    if (e.Key == Keys.Down) menuHot = Math.Min(options.Length - 1, menuHot + 1);
                    else if (e.Key == Keys.Up) menuHot = Math.Max(0, menuHot - 1);
                    else if ((e.Key == Keys.Enter || e.Key == Keys.Space) && menuHot >= 0 && menuHot < options.Length) { result = menuHot; closeMenu = id; specificSound = "drop-pick"; }
                }
                dirty = true;
            }
            int hotItem = -1;
            for (int i = 0; i < options.Length; i++)
            {
                RectangleF o = new RectangleF(menu.X + 4, menu.Y + 4 + i * 28, mw - 8, 28);
                string oid = id + ".o" + i;
                bool oc = Interact(oid, o, false, KindButton);
                if (IsHot(oid)) hotItem = i;
                if (oc) { result = i; closeMenu = id; specificSound = "drop-pick"; }
            }
            if (hotItem >= 0) menuHot = hotItem;
            string[] list = options;
            int current = index;
            string key = id;
            overlays.Add(new GlassOverlay { X = offsetX, Y = offsetY, Draw = delegate { DrawMenu(key, menu, list, current, menuHot); } });
            return result;
        }

        private void DrawMenu(string id, RectangleF menu, string[] options, int current, int hotItem)
        {
            float t = Anim.Run(id + ".drop", 0, Full ? GlassMoves.DropMs : GlassMoves.ReducedInMs, Now);
            GlassPose pose = t >= 0 && t < 1 ? (Full ? GlassMoves.Drop(t) : FadePose(t)) : new GlassPose(1);
            G.PushOpacity(pose.Opacity);
            G.Save();
            G.Translate(0, pose.Y);
            if (pose.ScaleY != 1) G.ScaleAt(1, pose.ScaleY, menu.X + menu.Width * GlassMoves.DropOriginX, menu.Y);
            G.Blur(GlassPath.Rect(new RectangleF(menu.X, menu.Y + 10, menu.Width, menu.Height)), A(.55f, 0, 0, 0), 14);
            G.Fill(menu, Deep);
            G.Inset(menu, Red, 1);
            for (int i = 0; i < options.Length; i++)
            {
                RectangleF o = new RectangleF(menu.X + 4, menu.Y + 4 + i * 28, menu.Width - 8, 28);
                string oid = id + ".o" + i;
                float ot = Full ? Anim.Run(id + ".drop", GlassMoves.DropDelay(i), GlassMoves.DropItemMs, Now) : -1;
                GlassPose op = ot >= 0 && ot < 1 && Full ? GlassMoves.Up(ot) : new GlassPose(1);
                G.PushOpacity(op.Opacity);
                G.Save();
                G.Translate(0, op.Y);
                bool hovered = IsHot(oid) || hotItem == i;
                Color fill = Tween(oid + ".f", hovered ? A(.14f, 255, 95, 88) : A(0, 255, 95, 88), GlassMoves.LightMs);
                G.Fill(o, fill);
                Txt(options[i], fDrop, i == current ? Cyan : Ink, new RectangleF(o.X + 10, o.Y, o.Width - 10, o.Height), GlassAlign.Left);
                G.Restore();
                G.Pop();
            }
            G.Restore();
            G.Pop();
        }

        private void RailFrame(string id, RectangleF box, bool on, float restRim, float hotRim, float onRim, Color restFill, bool wide, float punch)
        {
            bool hot = IsHot(id);
            Color fill = Tween(id + ".f", on ? A(.06f, 94, 240, 246) : restFill, GlassMoves.LightMs);
            Color rim = Tween(id + ".r", on ? A(onRim, 94, 240, 246) : (hot ? A(hotRim, 255, 95, 88) : A(restRim, 255, 95, 88)), GlassMoves.LightMs);
            G.Fill(box, fill);
            G.Inset(box, rim, 1);
            float rail = Anim.Value(id + ".rail", hot || on ? 1f : 0f, GlassMoves.RailMs, GlassEase.Out, GlassKind.Move, Now);
            Color railColour = Anim.Value(id + ".rc", on ? Cyan : Red, GlassMoves.RailColourMs, GlassEase.Linear, GlassKind.Move, Now);
            if (rail > 0.001f)
            {
                float h = (box.Height - 2 * GlassMoves.RailInset) * rail;
                G.Fill(new RectangleF(box.X, box.Y + box.Height / 2 - h / 2, GlassMoves.RailWidth, h), railColour);
            }
        }

        private void IconBox(RectangleF b, string icon, GlassHue hue, bool rich, bool ring, float split = 0)
        {
            G.Fill(b, A(.6f, 40, 8, 14));
            G.Fill(b, ibStripes, b);
            if (ring) G.Inset(b, A(.55f, HueColour(hue).R, HueColour(hue).G, HueColour(hue).B), 1);
            float s = b.Width >= 40 ? 26 : (b.Width >= 34 ? 20 : 19);
            RectangleF i = new RectangleF(b.X + (b.Width - s) / 2, b.Y + (b.Height - s) / 2, s, s);
            if (rich) IconRich(icon, i, hue, split); else Icon(icon, i, Ink);
        }

        private void LockBrackets(string id, RectangleF box, bool on)
        {
            if (Flag(id + ".bk", on) && on) Anim.Play(id + ".lock", Now);
            if (!on) return;
            float lt = Anim.Run(id + ".lock", 0, Full ? GlassMoves.LockMs : GlassMoves.ReducedInMs, Now);
            GlassPose pose = lt >= 0 && lt < 1 ? (Full ? GlassMoves.Lock(lt) : FadePose(lt)) : new GlassPose(1);
            RectangleF br = new RectangleF(box.X - 5, box.Y - 5, box.Width + 10, box.Height + 10);
            BeginPose(pose, br);
            Brackets(br, Cyan);
            EndPose();
        }

        internal bool Mode(string id, RectangleF box, string icon, string name, string about, bool picked, bool on)
        {
            bool click = Interact(id, box, true, KindStep);
            if (click) TabSound();
            bool lit = picked || on;
            PressScale(id, box, 1 - GlassMoves.WidePunch, 0);
            RailFrame(id, box, lit, .24f, .7f, .45f, A(.16f, 90, 18, 28), true, GlassMoves.WidePunch);
            IconBox(new RectangleF(box.X + 6, box.Y + 6, 34, 34), icon, GlassHue.Rose, true, true, .7f);
            float right = on ? 52 : 12;
            if (string.IsNullOrEmpty(about)) Txt(name, fonts[(int)GlassText.Bn], Red, new RectangleF(box.X + 52, box.Y, box.Width - 52 - right, box.Height), GlassAlign.Left);
            else
            {
                G.Text(name, fonts[(int)GlassText.Bn], Red, new RectangleF(box.X + 52, box.Y + 7, box.Width - 52 - right, 15), GlassAlign.Left, 1, true);
                G.Text(about, fonts[(int)GlassText.Bs], Soft, new RectangleF(box.X + 52, box.Y + 25, box.Width - 52 - right, 12), GlassAlign.Left, 1, true);
            }
            if (on) Txt("LIVE", fonts[(int)GlassText.Live], Cyan, new RectangleF(box.Right - 46, box.Y, 34, box.Height), GlassAlign.Right);
            G.Restore();
            LockBrackets(id, box, picked);
            FocusRing(id, box);
            return click;
        }

        internal bool MenuRow(string id, RectangleF box, string icon, string name, string value, bool on)
        {
            bool click = Interact(id, box, true, KindStep);
            PressScale(id, box, 1 - GlassMoves.WidePunch, 0);
            RailFrame(id, box, on, .22f, .6f, .45f, A(.16f, 90, 18, 28), true, GlassMoves.WidePunch);
            IconBox(new RectangleF(box.X + 5, box.Y + 5, 34, 34), icon, GlassHue.Rose, false, false);
            float vw = string.IsNullOrEmpty(value) ? 0 : Math.Min(box.Width * .5f, Measure(value, fonts[(int)GlassText.Bs]) + 4);
            Color nameInk = Tween(id + ".n", on ? Cyan : Ink, GlassMoves.LightMs);
            Txt(name, fonts[(int)GlassText.Bn], nameInk, new RectangleF(box.X + 51, box.Y, box.Width - 63 - vw, box.Height), GlassAlign.Left);
            if (vw > 0) Txt(value, fonts[(int)GlassText.Bs], on ? Cyan : Soft, new RectangleF(box.Right - 12 - vw, box.Y, vw, box.Height), GlassAlign.Right);
            G.Restore();
            LockBrackets(id, box, on);
            FocusRing(id, box);
            return click;
        }

        internal bool ModRow(string id, RectangleF box, string icon, GlassHue hue, string name, string meta, bool on)
        {
            bool click = Interact(id, box, true, KindStep);
            PressScale(id, box, 1 - GlassMoves.WidePunch, 0);
            RailFrame(id, box, on, .22f, .6f, .45f, A(.16f, 90, 18, 28), true, GlassMoves.WidePunch);
            IconBox(new RectangleF(box.X + 5, box.Y + 5, 34, 34), icon, hue, true, true);
            Color nameInk = Tween(id + ".n", on ? Cyan : Ink, GlassMoves.LightMs);
            G.Text(name, fModName, nameInk, new RectangleF(box.X + 51, box.Y + 7, 313, 15), GlassAlign.Left, 1, true);
            G.Text(meta, fonts[(int)GlassText.Bs], Soft, new RectangleF(box.X + 51, box.Y + 25, 313, 12), GlassAlign.Left, 1, true);
            G.Restore();
            LockBrackets(id, box, on);
            FocusRing(id, box);
            return click;
        }

        internal bool BrainCard(string id, RectangleF box, string name, string about, string tag, bool picked, float reserveRight = 0)
        {
            bool click = Interact(id, box, true, KindStep);
            PressScale(id, box, 1 - GlassMoves.TilePunch, 0);
            RailFrame(id, box, picked, .24f, .7f, .5f, A(.16f, 90, 18, 28), false, GlassMoves.TilePunch);
            float cy = box.Y + box.Height / 2;
            float spin = 1;
            if (Flag(id + ".on", picked) && picked) Anim.Play(id + ".rad", Now);
            float rt = Anim.Run(id + ".rad", 0, GlassMoves.RadioMs, Now);
            GlassPose rp = rt >= 0 && rt < 1 && Full ? GlassMoves.Radio(rt) : new GlassPose(1);
            G.Save();
            G.Translate(box.X + 13 + 5.5f, cy);
            if (rp.ScaleX != 1) G.ScaleAt(rp.ScaleX, rp.ScaleX, 0, 0);
            G.RotateAt(rt >= 0 && rt < 1 && Full ? rp.Rotation : 45, 0, 0);
            RectangleF d = new RectangleF(-5.5f, -5.5f, 11, 11);
            if (picked) G.Fill(d, Cyan); else G.Inset(d, Red, 1);
            G.Restore();
            float tagW = string.IsNullOrEmpty(tag) ? 0 : Measure(tag, fonts[(int)GlassText.Flag]) + 12;
            float nameW = Measure(name, fonts[(int)GlassText.Bn]);
            Color nameInk = Tween(id + ".n", picked ? Cyan : Ink, GlassMoves.LightMs);
            Txt(name, fonts[(int)GlassText.Bn], nameInk, new RectangleF(box.X + 36, box.Y, nameW + 2, box.Height), GlassAlign.Left);
            float aboutX = box.X + 36 + nameW + 12;
            float aboutWidth = box.Right - 10 - reserveRight - tagW - aboutX;
            if (!string.IsNullOrEmpty(about) && aboutWidth > 0) G.Text(about, fonts[(int)GlassText.Bs], Soft, new RectangleF(aboutX, box.Y + (box.Height - 11.5f) / 2, aboutWidth, 12), GlassAlign.Left, 1, true);
            if (tagW > 0) Txt(tag, fonts[(int)GlassText.Flag], Gold, new RectangleF(box.Right - 10 - tagW + 12, box.Y, tagW - 12, box.Height), GlassAlign.Right);
            G.Restore();
            FocusRing(id, box);
            return click;
        }

        private void BoxMark(string id, RectangleF b, bool on)
        {
            if (Flag(id + ".tick", on) && on) Anim.Play(id + ".tick", Now);
            float t = Anim.Run(id + ".tick", 0, GlassMoves.TickMs, Now);
            float s = t >= 0 && t < 1 && Full ? GlassMoves.Tick(t) : 1;
            G.Save();
            if (s != 1) G.ScaleAt(s, s, b.X + b.Width / 2, b.Y + b.Height / 2);
            if (on)
            {
                G.Fill(b, Cyan);
                G.Inset(b, Deep, 4);
                G.Inset(b, Cyan, 1);
            }
            else G.Inset(b, Red, 1);
            G.Restore();
        }

        internal bool Check(string id, RectangleF box, string text, bool on)
        {
            if (string.IsNullOrEmpty(text) && box.Width <= 0) box = new RectangleF(box.X, box.Y, 16, box.Height > 0 ? box.Height : 16);
            if (box.Width <= 0) box = new RectangleF(box.X, box.Y, 26 + (float)Math.Ceiling(Measure(text, fCheck)), box.Height > 0 ? box.Height : 16);
            bool click = Interact(id, box, true, KindButton);
            Color ink = Tween(id + ".i", IsHot(id) ? Color.FromArgb(255, 179, 174) : Ink, GlassMoves.LightMs);
            PressScale(id, box, 1 - GlassMoves.SmallPunch, 0);
            BoxMark(id, new RectangleF(box.X, box.Y + (box.Height - 16) / 2, 16, 16), on);
            Txt(text, fCheck, ink, new RectangleF(box.X + 26, box.Y, box.Width - 26, box.Height), GlassAlign.Left);
            G.Restore();
            FocusRing(id, box);
            return click;
        }

        internal bool Switch(string id, RectangleF box, bool on)
        {
            bool click = Interact(id, box, true, KindButton);
            if (click) SwitchSound(!on);
            PressScale(id, box, 1 - GlassMoves.SmallPunch, 0);
            BoxMark(id, new RectangleF(box.X + (box.Width - 16) / 2, box.Y + (box.Height - 16) / 2, 16, 16), on);
            G.Restore();
            FocusRing(id, box);
            return click;
        }

        private void Arrow(string id, RectangleF box, bool next, bool pressed)
        {
            bool hot = IsHot(id);
            Color ink = Tween(id + ".i", hot ? Cyan : Red, GlassMoves.LightMs);
            float nudge = Full ? (next ? 1 : -1) * GlassMoves.ArrowX * Anim.Value(id + ".n", pressed ? 1f : 0f, pressed ? GlassMoves.ArrowPunchMs : GlassMoves.ArrowMs, pressed ? GlassEase.Out : GlassEase.Back, GlassKind.Move, Now) : 0;
            Icon(next ? "arrow-right" : "arrow-left", new RectangleF(box.X + 8 + nudge, box.Y + 6, 8, 12), ink);
        }

        internal int Picker(string id, RectangleF box, string value)
        {
            RectangleF left = new RectangleF(box.X, box.Y + (box.Height - 24) / 2, 24, 24), right = new RectangleF(box.Right - 24, left.Y, 24, 24);
            order.Add(id);
            kinds[id] = KindArrows;
            int step = 0;
            if (Interact(id + ".l", left, false, KindButton)) step = -1;
            if (Interact(id + ".r", right, false, KindButton)) step = 1;
            if (Pressed && (Hot == id + ".l" || Hot == id + ".r")) Focus = id;
            if (Focus == id)
                for (int i = 0; i < Events.Count; i++)
                {
                    if (Events[i].IsChar) continue;
                    if (Events[i].Key == Keys.Left) step = -1;
                    else if (Events[i].Key == Keys.Right) step = 1;
                }
            Arrow(id + ".l", left, false, Pressing(id + ".l") || step < 0);
            Arrow(id + ".r", right, true, Pressing(id + ".r") || step > 0);
            Color ink = Tween(id + ".v", Focus == id && KeyboardUsed ? Cyan : Ink, GlassMoves.LightMs);
            Txt(value, fPick, ink, new RectangleF(left.Right + 4, box.Y, right.X - left.Right - 8, box.Height), GlassAlign.Center);
            FocusRing(id, box);
            return step;
        }

        internal int Slider(string id, RectangleF box, float fraction, string value)
        {
            return Slider(id, box, fraction, value, 0);
        }

        internal int Slider(string id, RectangleF box, float fraction, string value, int steps, bool focused = false)
        {
            fraction = Math.Max(0, Math.Min(1, fraction));
            RectangleF left = new RectangleF(box.X, box.Y + (box.Height - 24) / 2, 24, 24), right = new RectangleF(box.Right - 24, left.Y, 24, 24);
            float trackW = Math.Max(20, box.Width - 24 * 2 - 4 * 3 - 6 * 2 - 52);
            RectangleF track = new RectangleF(left.Right + 4 + 6, box.Y + box.Height / 2 - 2, trackW, 4);
            RectangleF grab = new RectangleF(track.X - 6, box.Y, track.Width + 12, box.Height);
            order.Add(id);
            kinds[id] = KindArrows;
            int step = 0;
            if (Interact(id + ".l", left, false, KindButton)) step = -1;
            if (Interact(id + ".r", right, false, KindButton)) step = 1;
            Interact(id + ".t", grab, false, KindButton);
            Grabs(id + ".t");
            if ((Pressed && (Hot == id + ".l" || Hot == id + ".r" || Hot == id + ".t"))) Focus = id;
            bool dragging = Active == id + ".t" && Down;
            if (dragging)
            {
                float pf = Math.Max(0, Math.Min(1, (Mouse.X - track.X) / track.Width));
                if (steps > 1)
                {
                    int want = (int)Math.Round(pf * (steps - 1)), have = (int)Math.Round(fraction * (steps - 1));
                    if (want != have) step = want > have ? 1 : -1;
                }
                else
                {
                    double last;
                    sliderStep.TryGetValue(id, out last);
                    float gap = pf - fraction;
                    if (Math.Abs(gap) * track.Width >= 5 && Now - last >= 90) { step = gap > 0 ? 1 : -1; sliderStep[id] = Now; }
                }
            }
            if (Focus == id)
                for (int i = 0; i < Events.Count; i++)
                {
                    if (Events[i].IsChar) continue;
                    if (Events[i].Key == Keys.Left) step = -1;
                    else if (Events[i].Key == Keys.Right) step = 1;
                }
            Arrow(id + ".l", left, false, Pressing(id + ".l") || step < 0);
            Arrow(id + ".r", right, true, Pressing(id + ".r") || step > 0);
            float shown = Anim.Value(id + ".f", fraction, GlassMoves.SliderMs, GlassEase.Out, GlassKind.Move, Now);
            bool lit = focused || (Focus == id && KeyboardUsed);
            Color fill = Tween(id + ".c", lit ? Cyan : Red, GlassMoves.LightMs);
            G.Fill(track, A(.22f, 255, 95, 88));
            G.Fill(new RectangleF(track.X, track.Y, track.Width * shown, track.Height), fill);
            G.Fill(new RectangleF(track.X + track.Width * shown - 2, track.Y - 5, 4, 14), lit ? Cyan : Ink);
            Color ink = Tween(id + ".v", lit ? Cyan : Ink, GlassMoves.LightMs);
            if (step != 0) { sliderDir[id] = step; Anim.Play(id + ".vs", Now); }
            RectangleF valueBox = new RectangleF(track.Right + 10, box.Y, 52, box.Height);
            float vt = Anim.Run(id + ".vs", 0, Full ? GlassMoves.FromSideMs : GlassMoves.ReducedInMs, Now);
            int vd;
            sliderDir.TryGetValue(id, out vd);
            GlassPose vp = vt >= 0 && vt < 1 ? (Full ? (vd < 0 ? GlassMoves.FromLeft(vt) : GlassMoves.FromRight(vt)) : FadePose(vt)) : new GlassPose(1);
            BeginPose(vp, valueBox);
            Txt(value, fSlide, ink, valueBox, GlassAlign.Center);
            EndPose();
            FocusRing(id, box);
            return step;
        }

        internal bool SettingRow(string id, RectangleF box, string label, string hint, bool focused, bool dimmed)
        {
            bool click = Interact(id, box, false, KindButton);
            bool hot = IsHot(id);
            Color fill = Tween(id + ".f", focused ? A(.05f, 94, 240, 246) : (hot ? A(.06f, 255, 95, 88) : A(0, 255, 95, 88)), GlassMoves.RowLightMs);
            if (dimmed) G.PushOpacity(GlassLook.Off);
            G.Fill(box, fill);
            if (focused) G.Inset(box, A(.35f, 94, 240, 246), 1);
            G.Fill(new RectangleF(box.X, box.Bottom - 1, box.Width, 1), A(.16f, 255, 95, 88));
            Color ink = Tween(id + ".i", focused ? Color.FromArgb(255, 194, 190) : Ink, GlassMoves.RowLightMs);
            G.Text(label, fRow, ink, new RectangleF(box.X + 10, box.Y + (box.Height - fRow.Line) / 2, Math.Max(10, box.Width - 20), fRow.Line), GlassAlign.Left, 1, false);
            if (dimmed) G.Pop();
            return click;
        }

        internal bool SectionTile(string id, RectangleF box, string icon, GlassHue hue, string name, int rows, bool advanced, bool dimmed)
        {
            bool click = Interact(id, box, true, KindStep);
            bool hot = IsHot(id);
            float rim = Anim.Value(id + ".rim", hot ? 1f : 0f, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, Now);
            float dim = dimmed ? Anim.Value(id + ".dm", hot ? .85f : .5f, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, Now) : 1;
            PressScale(id, box, 1 - GlassMoves.TilePunch, 0);
            if (dimmed) G.PushOpacity(dim);
            G.Fill(box, tileFade, box);
            G.Fill(box, itemStripes, box);
            G.Inset(box, Color.FromArgb((int)Math.Round((.3f + .6f * rim) * 255), 255, 95, 88), 1);
            float slide = Full ? 2 * Anim.Value(id + ".s", hot ? 1f : 0f, GlassMoves.BounceMs, GlassEase.Back, GlassKind.Move, Now) : 0;
            if (icon == "face" && Window != null && Window.Portrait != null && Window.PortraitReady)
            {
                RectangleF face = new RectangleF(box.X + 9 + slide, box.Y + 11, 32, 32);
                float faceH = 54.4f * 1.1f;
                bool drawn = false;
                G.PushClip(face);
                try
                {
                    Window.Portrait.Draw(G, new RectangleF(face.X - 11.2f, face.Y - 0.3f * (faceH - 32), 54.4f, faceH), GlassCapriCrop.Card, Window.PortraitView, Now);
                    drawn = true;
                }
                catch (Exception) { Window.PortraitReady = false; }
                G.Pop();
                if (drawn) G.Inset(face, Color.FromArgb(153, 255, 79, 156), 1);
                else IconBox(face, icon, hue, true, true);
            }
            else IconBox(new RectangleF(box.X + 9 + slide, box.Y + (box.Height - 32) / 2, 32, 32), icon, hue, true, true);
            float tx0 = box.X + 9 + 32 + 10;
            float aw = advanced ? Measure("ADV", fonts[(int)GlassText.Adv]) : 0;
            float nw = advanced ? box.Right - 7 - aw - 6 - tx0 : box.Right - 8 - tx0;
            float nh = Math.Max(fonts[(int)GlassText.Snm].Line, G.Measure(name, fonts[(int)GlassText.Snm], nw, 2).Height);
            float ny = box.Y + (box.Height - (nh + 4 + 11)) / 2;
            G.Text(name, fonts[(int)GlassText.Snm], Ink, new RectangleF(tx0, ny, nw, nh), GlassAlign.Left, 2, true);
            G.Text("[" + rows + "]", fonts[(int)GlassText.Scn], Cyan, new RectangleF(tx0, ny + nh + 4, box.Right - 8 - tx0, 11), GlassAlign.Left, 1, false);
            if (advanced) G.Text("ADV", fonts[(int)GlassText.Adv], Fade(Gold, .9f), new RectangleF(box.Right - 7 - aw, box.Y + 7, aw + 4, 9), GlassAlign.Left, 1, false);
            if (dimmed) G.Pop();
            G.Restore();
            FocusRing(id, box);
            return click;
        }

        internal bool Setup(string id, RectangleF box, string title, string summary)
        {
            bool click = Interact(id, box, true, KindStep);
            bool hot = IsHot(id);
            Color rim = Tween(id + ".r", hot ? Cyan : A(.55f, 94, 240, 246), GlassMoves.LightMs);
            PressScale(id, box, 1 - GlassMoves.TilePunch, 0);
            G.Fill(box, itemFadeOn, box);
            G.Fill(box, setupStripes, box);
            G.Inset(box, rim, 1);
            float slide = Full ? 2 * Anim.Value(id + ".s", hot ? 1f : 0f, GlassMoves.BounceMs, GlassEase.Back, GlassKind.Move, Now) : 0;
            IconBox(new RectangleF(box.X + 11 + slide, box.Y + (box.Height - 34) / 2, 34, 34), "spark", GlassHue.Cyan, true, true);
            float x = box.X + 11 + 34 + 12;
            G.Text(title, fSetup, Cyan, new RectangleF(x, box.Y + 13, box.Right - 34 - x, 17), GlassAlign.Left, 1, true);
            G.Text(summary, fonts[(int)GlassText.Bs], Soft, new RectangleF(x, box.Y + 13 + 16.8f + 6, box.Right - 34 - x, 12), GlassAlign.Left, 1, true);
            Icon("chevron-right", new RectangleF(box.Right - 14 - 6, box.Y + (box.Height - 9) / 2, 6, 9), Cyan);
            G.Restore();
            FocusRing(id, box);
            return click;
        }

        internal bool Lg(string id, RectangleF box, string icon, string name, bool ok)
        {
            bool click = Interact(id, box, true, KindButton);
            bool hot = IsHot(id);
            Color rim = Tween(id + ".r", ok ? A(.6f, 94, 240, 246) : (hot ? A(.85f, 255, 95, 88) : A(.3f, 255, 95, 88)), GlassMoves.LightMs);
            PressScale(id, box, 1 - GlassMoves.SmallPunch, GlassMoves.HoverY);
            G.Fill(box, lgStripes, box);
            G.Fill(box, A(.55f, 30, 6, 10));
            G.Inset(box, rim, 1);
            Icon(icon, new RectangleF(box.X + (box.Width - 22) / 2, box.Y + 9, 22, 22), Ink);
            G.Text(name, fLg, Ink, new RectangleF(box.X, box.Y + 37, box.Width, 10), GlassAlign.Center, 1, false);
            G.Restore();
            FocusRing(id, box);
            return click;
        }

        internal void Card(RectangleF box, Color? rim = null)
        {
            G.Save();
            G.Translate(box.X, box.Y);
            G.Fill(Shape("cut", box.Width, box.Height, 12), CardFill);
            G.Fill(Shape("rim", box.Width, box.Height, 12), rim ?? CardRim);
            G.Restore();
        }

        internal void Pic(RectangleF box, string tag)
        {
            if (Window != null && Window.Portrait != null && Window.PortraitReady)
            {
                try
                {
                    Window.Portrait.Draw(G, box, GlassCapriCrop.Card, Window.PortraitView, Now);
                    return;
                }
                catch (Exception) { Window.PortraitReady = false; }
            }
            G.Save();
            G.Translate(box.X, box.Y);
            GlassPath clipShape = Shape("cut", box.Width, box.Height, 10);
            G.PushClip(clipShape);
            G.Fill(new RectangleF(0, 0, box.Width, box.Height), A(1, 24, 10, 16));
            G.Fill(new RectangleF(0, 0, box.Width, box.Height), GlassGradient.Linear(160, new GlassStop(0, Color.FromArgb(255, 238, 90, 82)), new GlassStop(1, Color.FromArgb(255, 70, 20, 40))), new RectangleF(0, 0, box.Width, box.Height));
            G.Pop();
            G.Fill(Shape("rim", box.Width, box.Height, 10), Color.FromArgb(240, 96, 90));
            if (!string.IsNullOrEmpty(tag))
            {
                RectangleF plate = new RectangleF(0, box.Height - 24, 62, 24);
                G.Fill(plate, Color.FromArgb(240, 96, 90));
                G.Text(tag, fonts[(int)GlassText.Sec], Deep, new RectangleF(8, box.Height - 24 + 7, 60, 11), GlassAlign.Left, 1, false);
            }
            G.Restore();
        }

        internal void MiniCard(RectangleF box, Color? rim = null)
        {
            G.Fill(GlassPath.CutTopLeft(box, 10), GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(140, 44, 10, 16)), new GlassStop(1, Color.FromArgb(184, 14, 5, 8))), box);
            G.Fill(GlassPath.RimTopLeft(box, 10, 1), rim ?? Color.FromArgb(140, 255, 95, 88));
        }

        internal void Mini(RectangleF box, float her, float rest, Color colour)
        {
            G.Fill(box, A(.1f, 255, 255, 255));
            float a = Math.Max(0, Math.Min(1, her / 100f)), b = Math.Max(0, Math.Min(1 - a, rest / 100f));
            if (colour.A == 0) colour = Cyan;
            float hw = her > 0 ? Math.Max(2f, box.Width * a) : 0;
            hw = Math.Min(box.Width, hw);
            float rw = Math.Min(box.Width - hw, box.Width * b);
            if (hw > 0) G.Fill(new RectangleF(box.X, box.Y, hw, box.Height), Cyan);
            if (rw > 0) G.Fill(new RectangleF(box.X + hw, box.Y, rw, box.Height), colour.A == 0 ? Rim : colour);
        }

        private GlassFieldState FieldState(string id)
        {
            GlassFieldState s;
            if (!fieldStates.TryGetValue(id, out s)) fieldStates[id] = s = new GlassFieldState();
            return s;
        }

        private int CaretAt(string text, GlassFont font, float x)
        {
            if (x <= 0 || text.Length == 0) return 0;
            int lo = 0, hi = text.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (Measure(text.Substring(0, mid), font) <= x) lo = mid; else hi = mid - 1;
            }
            if (lo < text.Length)
            {
                float a = Measure(text.Substring(0, lo), font), b = Measure(text.Substring(0, lo + 1), font);
                if (x - a > (b - a) / 2) lo++;
            }
            return lo;
        }

        internal void ClearField(string id)
        {
            fieldStates.Remove(id);
            if (Focus == id) Focus = null;
            if (Active == id) Active = null;
        }

        internal string Field(string id, RectangleF box, string text, string placeholder, bool search, out bool submitted)
        {
            return Field(id, box, text, placeholder, search, false, out submitted);
        }

        internal string Field(string id, RectangleF box, string text, string placeholder, bool search, bool secret, out bool submitted)
        {
            submitted = false;
            GlassFieldState s = FieldState(id);
            text = text ?? "";
            if (text != s.Last) { s.Text = text; s.Last = text; s.Caret = Math.Min(s.Caret, text.Length); s.Anchor = s.Caret; }
            GlassFont font = search ? fSearch : fField;
            bool click = Interact(id, box, true, KindField);
            bool focused = Focus == id;
            float padL = search ? 12 : 9, padR = search ? 7 : 8;
            float iconW = search ? 15 + 10 : 0;
            float room = box.Width - padL - iconW - padR;
            bool keys = search && !focused && s.Text.Length == 0 && Measure(placeholder ?? "", font) <= room - 90;
            RectangleF inner = new RectangleF(box.X + padL + iconW, box.Y, room - (keys ? 90 : 0), box.Height);
            if (Pressed && Hot == id) { s.Caret = CaretAt(secret ? new string('\u2022', s.Text.Length) : s.Text, font, Mouse.X - inner.X + s.Scroll); s.Anchor = s.Caret; s.Blink = Now; }
            if (Active == id && Down && !Pressed && focused) s.Caret = CaretAt(secret ? new string('\u2022', s.Text.Length) : s.Text, font, Mouse.X - inner.X + s.Scroll);
            if (focused) Edit(s, font, ref submitted);
            if (submitted && !search) pressSound = true;
            string shown = secret ? new string('\u2022', s.Text.Length) : s.Text;
            Color rim = Tween(id + ".r", focused ? A(.8f, 94, 240, 246) : (IsHot(id) ? A(.8f, 255, 95, 88) : A(search ? .55f : .5f, 255, 95, 88)), GlassMoves.LightMs);
            G.Fill(box, A(.45f, 10, 4, 6));
            G.Inset(box, rim, 1);
            if (search) Icon("search", new RectangleF(box.X + padL, box.Y + (box.Height - 15) / 2, 15, 15), Soft);
            float caretX = Measure(shown.Substring(0, Math.Min(s.Caret, shown.Length)), font);
            if (focused)
            {
                if (caretX - s.Scroll > inner.Width - 2) s.Scroll = caretX - inner.Width + 2;
                if (caretX - s.Scroll < 0) s.Scroll = caretX;
            }
            else s.Scroll = 0;
            G.PushClip(inner);
            if (focused && s.Anchor != s.Caret)
            {
                int a = Math.Min(s.Anchor, s.Caret), b = Math.Max(s.Anchor, s.Caret);
                float x0 = Measure(shown.Substring(0, a), font), x1 = Measure(shown.Substring(0, b), font);
                G.Fill(new RectangleF(inner.X + x0 - s.Scroll, inner.Y + (inner.Height - font.Line - 4) / 2, x1 - x0, font.Line + 4), A(.28f, 94, 240, 246));
            }
            if (s.Text.Length == 0 && !focused) G.Text(placeholder ?? "", font, Soft, new RectangleF(inner.X, inner.Y + (inner.Height - font.Line) / 2, inner.Width, font.Line), GlassAlign.Left, 1, true);
            else G.Text(shown, font, focused || s.Text.Length > 0 ? Salmon : Soft, new RectangleF(inner.X - s.Scroll, inner.Y + (inner.Height - font.Line) / 2, 100000, font.Line), GlassAlign.Left, 1, false);
            if (focused && s.Anchor == s.Caret && ((long)((Now - s.Blink) / CaretBlinkMs) % 2 == 0))
                G.Fill(new RectangleF(inner.X + caretX - s.Scroll, inner.Y + (inner.Height - font.Line - 2) / 2, 1, font.Line + 2), Cyan);
            G.Pop();
            if (keys)
            {
                float x = box.Right - 7;
                string[] caps = { "CTRL", "+", "F" };
                float total = 0;
                float[] w = new float[3];
                for (int i = 0; i < 3; i++) { w[i] = i == 1 ? Measure("+", fKey) : Math.Max(20, Measure(caps[i], fKey) + 10); total += w[i] + (i < 2 ? 3 : 0); }
                float cx = x - total;
                for (int i = 0; i < 3; i++)
                {
                    RectangleF k = new RectangleF(cx, box.Y + (box.Height - 20) / 2, w[i], 20);
                    if (i != 1) G.Inset(k, A(.75f, 255, 95, 88), 1);
                    Txt(caps[i], fKey, i == 1 ? Soft : Red, k, GlassAlign.Center);
                    cx += w[i] + 3;
                }
            }
            s.Last = s.Text;
            return s.Text;
        }

        private void Edit(GlassFieldState s, GlassFont font, ref bool submitted)
        {
            for (int i = 0; i < Events.Count; i++)
            {
                GlassKeyEvent e = Events[i];
                bool changed = false;
                if (e.IsChar)
                {
                    if (e.Char < 32 || e.Char == 127) continue;
                    Replace(s, e.Char.ToString());
                    changed = true;
                }
                else
                {
                    Keys code = e.Key & Keys.KeyCode;
                    bool ctrl = (e.Key & Keys.Control) != 0, shift = (e.Key & Keys.Shift) != 0;
                    switch (code)
                    {
                        case Keys.Left: Caret(s, ctrl ? WordBack(s.Text, s.Caret) : (s.Anchor != s.Caret && !shift ? Math.Min(s.Anchor, s.Caret) : Math.Max(0, s.Caret - 1)), shift); changed = true; break;
                        case Keys.Right: Caret(s, ctrl ? WordFwd(s.Text, s.Caret) : (s.Anchor != s.Caret && !shift ? Math.Max(s.Anchor, s.Caret) : Math.Min(s.Text.Length, s.Caret + 1)), shift); changed = true; break;
                        case Keys.Home: Caret(s, 0, shift); changed = true; break;
                        case Keys.End: Caret(s, s.Text.Length, shift); changed = true; break;
                        case Keys.Back:
                            if (s.Anchor == s.Caret && s.Caret > 0) s.Anchor = ctrl ? WordBack(s.Text, s.Caret) : s.Caret - 1;
                            Replace(s, "");
                            changed = true;
                            break;
                        case Keys.Delete:
                            if (s.Anchor == s.Caret && s.Caret < s.Text.Length) s.Anchor = ctrl ? WordFwd(s.Text, s.Caret) : s.Caret + 1;
                            Replace(s, "");
                            changed = true;
                            break;
                        case Keys.Enter: submitted = true; break;
                        case Keys.A: if (ctrl) { s.Anchor = 0; s.Caret = s.Text.Length; changed = true; } break;
                        case Keys.C: if (ctrl) CopyOut(s); break;
                        case Keys.X: if (ctrl) { CopyOut(s); Replace(s, ""); changed = true; } break;
                        case Keys.V: if (ctrl) { Paste(s); changed = true; } break;
                    }
                }
                if (changed) s.Blink = Now;
            }
        }

        private static int WordBack(string t, int at)
        {
            while (at > 0 && t[at - 1] == ' ') at--;
            while (at > 0 && t[at - 1] != ' ') at--;
            return at;
        }

        private static int WordFwd(string t, int at)
        {
            while (at < t.Length && t[at] != ' ') at++;
            while (at < t.Length && t[at] == ' ') at++;
            return at;
        }

        private static void Caret(GlassFieldState s, int at, bool extend)
        {
            s.Caret = Math.Max(0, Math.Min(s.Text.Length, at));
            if (!extend) s.Anchor = s.Caret;
        }

        private static void Replace(GlassFieldState s, string with)
        {
            int a = Math.Min(s.Anchor, s.Caret), b = Math.Max(s.Anchor, s.Caret);
            a = Math.Max(0, Math.Min(s.Text.Length, a));
            b = Math.Max(a, Math.Min(s.Text.Length, b));
            s.Text = s.Text.Substring(0, a) + with + s.Text.Substring(b);
            s.Caret = s.Anchor = a + with.Length;
        }

        private static void CopyOut(GlassFieldState s)
        {
            int a = Math.Min(s.Anchor, s.Caret), b = Math.Max(s.Anchor, s.Caret);
            if (a == b) return;
            try { Clipboard.SetText(s.Text.Substring(a, b - a)); }
            catch (Exception) { }
        }

        private static void Paste(GlassFieldState s)
        {
            try
            {
                if (!Clipboard.ContainsText()) return;
                string text = Clipboard.GetText().Replace("\r", " ").Replace("\n", " ");
                Replace(s, text);
            }
            catch (Exception) { }
        }

        internal float BeginScroll(string id, RectangleF box, float contentHeight)
        {
            GlassScrollState s;
            if (!scrolls.TryGetValue(id, out s)) scrolls[id] = s = new GlassScrollState();
            s.Box = box;
            s.Content = contentHeight;
            s.View = box.Height;
            s.Max = Math.Max(0, contentHeight - box.Height);
            bool inside = clip.Contains(new PointF(Mouse.X + offsetX, Mouse.Y + offsetY)) && box.Contains(Mouse) && openMenu == null;
            if (inside && Wheel != 0) s.Target -= Wheel * 54;
            if (inside) touchChainNext.Add(id);
            s.Target = Math.Max(0, Math.Min(s.Max, s.Target));
            float offset = Anim.Value(id + ".sc", s.Target, s.Snap ? 0 : 140, GlassEase.Out, GlassKind.Move, Now);
            s.Snap = false;
            offset = Math.Max(0, Math.Min(s.Max, offset));
            GlassClip c = new GlassClip();
            c.Box = clip;
            c.X = offsetX;
            c.Y = offsetY;
            clips.Add(c);
            RectangleF outer = new RectangleF(box.X + offsetX, box.Y + offsetY, box.Width, box.Height);
            G.Save();
            G.PushClip(box);
            G.Translate(box.X, box.Y - offset);
            offsetX += box.X;
            offsetY += box.Y - offset;
            clip = RectangleF.Intersect(clip, outer);
            if (clip.IsEmpty) clip = new RectangleF(-100000, -100000, 0, 0);
            Mouse = new PointF(Mouse.X - box.X, Mouse.Y - box.Y + offset);
            scrollStack.Add(id);
            return offset;
        }

        internal void EndScroll()
        {
            if (scrollStack.Count == 0) return;
            string id = scrollStack[scrollStack.Count - 1];
            scrollStack.RemoveAt(scrollStack.Count - 1);
            GlassScrollState s = scrolls[id];
            GlassClip c = clips[clips.Count - 1];
            clips.RemoveAt(clips.Count - 1);
            clip = c.Box;
            float offset = offsetY - c.Y - s.Box.Y;
            offset = -offset;
            offsetX = c.X;
            offsetY = c.Y;
            Mouse = new PointF(Mouse.X + s.Box.X, Mouse.Y + s.Box.Y - offset);
            G.Pop();
            G.Restore();
            if (s.Max > 0)
            {
                float th = Math.Max(24, s.View * s.View / s.Content);
                float ty0 = s.Box.Y + (s.View - th) * (offset / s.Max);
                RectangleF thumb = new RectangleF(s.Box.Right - 4, ty0, 4, th);
                RectangleF grab = new RectangleF(s.Box.Right - 12, s.Box.Y, 12, s.View);
                string gid = "sc:" + id;
                Interact(gid, grab, false, KindButton);
                Grabs(gid);
                if (Pressed && Hot == gid)
                {
                    if (!thumb.Contains(Mouse)) s.Target = Math.Max(0, Math.Min(s.Max, (Mouse.Y - s.Box.Y - th / 2) / (s.View - th) * s.Max));
                    s.Dragging = true;
                    s.DragStart = s.Target;
                    s.DragFrom = Mouse.Y;
                }
                if (s.Dragging)
                {
                    if (!Down) s.Dragging = false;
                    else s.Target = Math.Max(0, Math.Min(s.Max, s.DragStart + (Mouse.Y - s.DragFrom) / (s.View - th) * s.Max));
                }
                G.PushOpacity(ScrollAlpha);
                G.Fill(thumb, Red);
                G.Pop();
            }
        }

        internal bool ScrollAllTo(float y)
        {
            bool more = false;
            foreach (GlassScrollState s in scrolls.Values)
            {
                s.Target = Math.Max(0, Math.Min(s.Max, y));
                if (s.Max > y) more = true;
            }
            dirty = true;
            return more;
        }

        internal void ScrollTo(string id, float y)
        {
            GlassScrollState s;
            if (!scrolls.TryGetValue(id, out s)) scrolls[id] = s = new GlassScrollState();
            s.Target = Math.Max(0, y);
            dirty = true;
        }

        private string riseKey;

        internal void BeginRise(string key, int index, float dir, float px)
        {
            float t = 1;
            float delay = GlassMoves.ChildDelay(index, Booting);
            GlassPose pose = new GlassPose(1);
            if (Full)
            {
                float r = Anim.Run(key, delay, GlassMoves.RiseMs, Now);
                t = r < 0 ? 1 : r;
                pose = GlassMoves.Rise(t, dir);
                pose.X = pose.X * (px / GlassMoves.RiseX);
            }
            else
            {
                float r = Anim.Run(key, 0, GlassMoves.ReducedInMs, Now);
                t = r < 0 ? 1 : r;
                pose = new GlassPose(GlassMoves.FadeIn(t));
            }
            G.PushOpacity(pose.Opacity);
            G.Save();
            G.Translate(pose.X, 0);
        }

        internal void EndRise()
        {
            G.Restore();
            G.Pop();
        }

        internal bool Rising(string key)
        {
            return Anim.Playing(key, Now);
        }

        internal void Reset(string prefix)
        {
            Anim.ForgetAll(prefix);
        }
    }
}
