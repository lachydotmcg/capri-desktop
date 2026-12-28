using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class GlassCallRow
    {
        private static readonly string[] Names = { "Holocall", "Full size", "Capri Camera", "Room", "Phone" };
        private static readonly string[] Icons = { "holo", "full", "camera", "room", "phone" };
        private static readonly string[] Tips = {
            "Her in a small hologram call window", "Her hologram window, full size", "Her on the Capri Camera webcam in your calls",
            "She comes into your room through your webcam", "Capri Remote: text her, call her, watch your PC"
        };
        private static readonly string[] LiveTips = { "In Holocall", "In full size", "On camera in your calls", "In your room", "Calling from your phone" };
        internal const int OpenMainframe = 0, OpenComputer = 1, OpenFiles = 2, ToggleHologram = 3, HideHer = 4, PeekHer = 5;
        private static readonly string[] Extras = { "Mainframe", "Her computer", "Her files", "Hologram", "Hide" };
        private static readonly string[] ExtraIcons = { "sliders", "computer", "files", "eye", "hide" };
        private static readonly string[] ExtraTips = {
            "Her settings and controls", "Her own little computer with a browser", "Edit her personality and her notes on you",
            "Clicks go through her until you turn it off", "Hide her until you bring her back"
        };
        private static readonly Stopwatch clock = Stopwatch.StartNew();
        internal const int Call = 4, End = 5, First = 6, More = 11, Glyph = 12, ExtraFirst = 13, PeekPart = ExtraFirst + PeekHer;
        internal const int Fold = 0, Stacked = 1, Moded = 2, Extra = 3;
        private const float Wide = 380, BladeX = 146, LeftBladeX = Wide - 60, Top = 8, CaptionHeight = 55, CaptionWidth = 330;
        private const float SigilMs = 260, OutMs = 140, OutStepMs = 12, InLeadMs = 30, InMs = 200, InStepMs = 16, SizeLeadMs = 0, SizeMs = 280;
        private static readonly float[] Sizes = { .5f, .8f, 1, 1 };
        private readonly Action<int> pick;
        internal Action<int> Act;
        internal Action<Cue> Sound;
        private double heard = double.NegativeInfinity;
        private GlassAnim row = new GlassAnim();
        private int live, last = -1, glance, other, hover, view, level;
        private readonly Func<HoloView> callView;
        private bool fresh = true, chatting, muted, talkLit, closedUnderPointer, leftSide, beside;
        private readonly Tween size = new Tween(), drawIn = new Tween();
        private readonly Tween[] stack = { new Tween(), new Tween(), new Tween(), new Tween() };
        private readonly Tween[] modes = { new Tween(), new Tween(), new Tween(), new Tween(), new Tween() };
        private readonly Tween[] extras = { new Tween(), new Tween(), new Tween(), new Tween(), new Tween() };
        private readonly PlateTarget[] targets = new PlateTarget[5];
        private float drawnUnit, drawnTall;
        private RectangleF glyph;
        private Point pressedAt;
        internal int Down { get; private set; }

        private float AnchorX { get { return leftSide ? LeftBladeX : BladeX; } }
        private float SigilMiddle(float s) { return beside ? GlassCallSigil.Middle(Top, 1) : GlassCallSigil.Middle(Top, s); }
        internal void SetPlacement(bool onLeft, bool onSide) { leftSide = onLeft; beside = onSide; }

        private struct PlateTarget
        {
            internal GlassRing Ring;
            internal PointF[] Shape;
            internal int Part, Tail;
            internal bool Left;
            internal float Anchor;

            internal int Hit(float x, float y)
            {
                if (Shape == null) return 0;
                if (Left ? x > Anchor : x < Anchor) return 0;
                if (!GlassCallSigil.Inside(Shape, x, y)) return 0;
                return Tail > 0 && GlassCallSigil.OnTail(Ring, Shape, x, y, Left) ? Tail : Part;
            }
        }

        private sealed class Tween
        {
            internal float From, To;
            internal double Start = double.NegativeInfinity;
            internal float Ms;
            internal GlassCurve Curve = GlassEase.Out;

            internal float At(double now)
            {
                if (Ms <= 0 || now >= Start + Ms) return To;
                if (now <= Start) return From;
                return From + (To - From) * Curve.At((float)((now - Start) / Ms));
            }

            internal bool Moving(double now) { return Ms > 0 && now < Start + Ms; }

            internal void Go(float to, double start, float ms, GlassCurve curve, double now)
            {
                if (to == To) return;
                From = At(now);
                To = to;
                Start = start;
                Ms = From == to ? 0 : ms;
                Curve = curve;
            }

            internal void Set(float value) { From = To = value; Ms = 0; Start = double.NegativeInfinity; }
        }

        internal GlassCallRow(Action<int> pick, Func<HoloView> callView = null) { this.pick = pick; this.callView = callView; }

        internal static double Now { get { return clock.Elapsed.TotalMilliseconds; } }
        internal bool Open { get { return view != Fold; } }
        internal int View { get { return view; } }

        private int Active
        {
            get
            {
                if (last >= 0 && IsLive(last)) return last;
                for (int i = 0; i < Names.Length; i++) if (IsLive(i)) return i;
                return -1;
            }
        }

        private bool IsLive(int mode) { return (live & (1 << mode)) != 0; }

        internal bool SetLive(int value)
        {
            if (live == value) return false;
            live = value;
            return true;
        }

        internal bool Voice(bool chat, bool mute, bool lit, int meter = 0)
        {
            if (chat == chatting && mute == muted && lit == talkLit && meter == level) return false;
            level = meter;
            chatting = chat;
            muted = mute;
            talkLit = lit;
            return true;
        }

        internal bool Hover(int part) { return Hover(part, Now); }

        internal bool Hover(int part, double now)
        {
            if (part == hover) return false;
            hover = part;
            if (part != Glyph) closedUnderPointer = false;
            if (part >= First && part < First + Names.Length) glance = part - First;
            if (part >= ExtraFirst && part < ExtraFirst + Extras.Length) other = part - ExtraFirst;
            if (part == Glyph && view == Fold && !closedUnderPointer)
            {
                Change(Stacked, now);
                Ping(Cue.Open, now, 0);
            }
            else if (view != Fold && part >= Call && part != Glyph) Ping(Cue.Glitch, now, 45);
            return true;
        }

        internal void Press(int part, Point screen) { Down = part; pressedAt = screen; }

        internal bool CancelPress()
        {
            if (Down == 0) return false;
            Down = 0;
            return true;
        }

        internal int ReleasedPart(Point point, Point screen)
        {
            if (Down == 0) return 0;
            if (Hit(point) == Down) return Down;
            float slop = Math.Max(2, 3 * drawnUnit);
            return Math.Abs(screen.X - pressedAt.X) <= slop && Math.Abs(screen.Y - pressedAt.Y) <= slop ? Down : 0;
        }

        internal bool Release(int part, double now)
        {
            int down = Down;
            Down = 0;
            if (down < Call) return false;
            if (down != part) return true;
            Ping(Cue.Pop, now, 0);
            if (part == More) Change(view == Extra ? Stacked : Extra, now);
            else if (part == Glyph) Change(view == Stacked ? Fold : Stacked, now);
            else if (part >= ExtraFirst)
            {
                Change(Stacked, now);
                if (Act != null) Act(part - ExtraFirst);
            }
            else if (part == Call)
            {
                if (view == Moded) Change(Stacked, now);
                else
                {
                    if (Active >= 0) glance = Active;
                    Change(Moded, now);
                }
            }
            else
            {
                int mode = part == End ? Active : part - First;
                if (view == Moded) Change(Stacked, now);
                if (mode >= 0)
                {
                    last = mode;
                    pick(mode);
                }
            }
            return true;
        }

        internal bool Close() { return Close(Now); }

        internal bool Close(double now)
        {
            if (view == Fold) return false;
            Change(view == Moded || view == Extra ? Stacked : Fold, now);
            Ping(Cue.Shut, now, 0);
            if (hover >= First && hover != Glyph) hover = 0;
            Down = 0;
            return true;
        }

        private void Ping(Cue cue, double now, double gap)
        {
            if (Sound == null || now - heard < gap) return;
            heard = now;
            Sound(cue);
        }

        internal void Hide()
        {
            view = Fold;
            fresh = true;
            closedUnderPointer = false;
            Down = hover = 0;
            drawnUnit = 0;
            row = new GlassAnim();
            foreach (Tween t in All()) t.Set(0);
        }

        private IEnumerable<Tween> All()
        {
            yield return size;
            yield return drawIn;
            foreach (Tween t in stack) yield return t;
            foreach (Tween t in modes) yield return t;
            foreach (Tween t in extras) yield return t;
        }

        internal bool Moving(double now)
        {
            if (row.Moving(now)) return true;
            foreach (Tween t in All()) if (t.Moving(now)) return true;
            return false;
        }

        private void Show(double now)
        {
            fresh = false;
            foreach (Tween t in All()) t.Set(0);
            size.Set(Sizes[Fold]);
            view = Fold;
            GlassMotionMode mode = GlassMotion.Effective;
            if (mode == GlassMotionMode.Full) drawIn.Go(1, now, SigilMs, GlassEase.Out, now);
            else if (mode == GlassMotionMode.Reduced) drawIn.Go(1, now, GlassMoves.ReducedInMs, GlassEase.Linear, now);
            else drawIn.Set(1);
            if (chatting && muted || Active >= 0) Change(Stacked, now);
        }

        private void Change(int to, double now)
        {
            if (fresh) Show(now);
            if (to == view) return;
            if (to == Fold) closedUnderPointer = hover == Glyph;
            view = to;
            GlassMotionMode mode = GlassMotion.Effective;
            Tween[][] rings = { new Tween[0], stack, modes, extras };
            for (int r = 0; r < rings.Length; r++)
            {
                Tween[] ring = rings[r];
                for (int i = 0; i < ring.Length; i++)
                {
                    bool show = r == to;
                    if (mode == GlassMotionMode.Off) { ring[i].Set(show ? 1 : 0); continue; }
                    if (mode == GlassMotionMode.Reduced) { ring[i].Go(show ? 1 : 0, now, GlassMoves.ReducedInMs, GlassEase.Linear, now); continue; }
                    if (show) ring[i].Go(1, ring[i].At(now) > 0 ? now : now + InLeadMs + i * InStepMs, InMs, GlassEase.Out, now);
                    else ring[i].Go(0, now + (ring.Length - 1 - i) * OutStepMs, OutMs, GlassEase.In, now);
                }
            }
            if (mode == GlassMotionMode.Full) size.Go(Sizes[to], now + SizeLeadMs, SizeMs, GlassEase.Back, now);
            else size.Set(Sizes[to]);
        }

        private static int Px(float value, float s) { return (int)Math.Round(value * s); }

        private static float FullHeight { get { return GlassCallSigil.Middle(Top, 1) + GlassCallSigil.Below(1) + 6 + CaptionHeight; } }

        internal static Point Place(Point below, Rectangle body, float dpi, Rectangle area, out float fitted)
        {
            bool onLeft, onSide;
            return Place(below, body, dpi, area, out fitted, out onLeft, out onSide);
        }

        internal static Point Place(Point below, Rectangle body, float dpi, Rectangle area, out float fitted, out bool onLeft, out bool onSide)
        {
            onLeft = false;
            onSide = false;
            float k = Math.Min(dpi, Math.Min(Math.Max(1, area.Width) / Wide, Math.Max(1, area.Height - 2) / FullHeight));
            fitted = k;
            int width = Px(Wide, k), maxTop = Math.Max(area.Top, area.Bottom - Px(FullHeight, k) - 2);
            int maxLeft = Math.Max(area.Left, area.Right - width);
            if (below.Y > maxTop && !body.IsEmpty)
            {
                onSide = true;
                int gap = Px(8, k);
                int y = Math.Max(area.Top, Math.Min(body.Top + body.Height / 2 - Px(Top + 94, k), maxTop));
                int right = Math.Max(area.Left, body.Right + gap - Px(BladeX - 60, k));
                if (right <= maxLeft) return new Point(right, y);
                int left = body.Left - gap - width;
                if (left >= area.Left)
                {
                    onLeft = true;
                    return new Point(Math.Min(left, maxLeft), y);
                }
            }
            return new Point(Math.Max(area.Left, Math.Min(below.X - Px(BladeX, k), maxLeft)),
                Math.Max(area.Top, Math.Min(below.Y, maxTop)));
        }

        internal bool Holds(Point point)
        {
            if (drawnUnit <= 0) return false;
            float x = point.X / drawnUnit, y = point.Y / drawnUnit;
            return view == Fold ? glyph.Contains(x, y) : x >= 0 && x < Wide && y >= Top - 4 && y < drawnTall;
        }

        internal int Hit(Point point)
        {
            if (!Holds(point)) return 0;
            float x = point.X / drawnUnit, y = point.Y / drawnUnit;
            if (view == Fold) return Glyph;
            for (int i = targets.Length - 1; i >= 0; i--)
            {
                int hit = targets[i].Hit(x, y);
                if (hit != 0) return hit;
            }
            return glyph.Contains(x, y) ? Glyph : 0;
        }

        internal Point PlatePoint(int index, float s) { return Spot(GlassCallSigil.Modes, Moded, index, false, s); }

        internal Point StackPoint(int index, bool tail, float s) { return Spot(GlassCallSigil.Stack, Stacked, index, tail, s); }

        internal Point ExtraPoint(int index, float s) { return Spot(GlassCallSigil.Modes, Extra, index, false, s); }

        private Point Spot(GlassRing ring, int which, int index, bool tail, float s)
        {
            float middle = SigilMiddle(Sizes[which]);
            PointF at = tail ? GlassCallSigil.TailCentre(ring, AnchorX, middle, index, leftSide) : GlassCallSigil.Centre(ring, AnchorX, middle, index, leftSide);
            return new Point(Px(at.X, s), Px(at.Y, s));
        }

        private static float Light(GlassAnim anim, string key, bool on, double now)
        {
            return anim.Value(key, on ? 1f : 0f, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, now);
        }

        internal Bitmap Render(float k, double now)
        {
            if (fresh) Show(now);
            float scale = size.At(now), middle = SigilMiddle(scale), anchor = AnchorX;
            float below = GlassCallSigil.Middle(Top, 1) + GlassCallSigil.Below(1) + 4;
            Bitmap image = new Bitmap(Math.Max(1, Px(Wide, k)), Math.Max(1, Px(FullHeight, k)), PixelFormat.Format32bppPArgb);
            drawnUnit = k;
            drawnTall = view == Stacked && Active < 0 ? SigilMiddle(Sizes[Stacked]) + GlassCallSigil.Below(Sizes[Stacked]) + 6 : FullHeight;
            glyph = leftSide
                ? RectangleF.FromLTRB(anchor - 15 * scale - 4, middle - 94 * scale - 4, anchor + 51 * scale + 4, middle + GlassCallSigil.Below(scale) + 4)
                : RectangleF.FromLTRB(anchor - 51 * scale - 4, middle - 94 * scale - 4, anchor + 15 * scale + 4, middle + GlassCallSigil.Below(scale) + 4);
            Array.Clear(targets, 0, targets.Length);
            using (Graphics g = Graphics.FromImage(image))
            {
                Setup(g);
                int active = Active;
                GlassMotionMode mode = GlassMotion.Effective;
                Font label = GlassLook.Label(18f);
                for (int ring = Stacked; ring <= Extra; ring++)
                    if (ring != view) DrawRing(g, k, ring, active, label, mode, now);
                if (view != Fold) DrawRing(g, k, view, active, label, mode, now);
                float glow = Light(row, "glyph", hover == Glyph, now), shown = drawIn.At(now);
                Fill(g, new RectangleF(glyph.X * k, glyph.Y * k, glyph.Width * k, glyph.Height * k), Color.Black, 1);
                if (mode == GlassMotionMode.Reduced) GlassCallSigil.DrawSigil(g, k, anchor, middle, scale, 1, shown, glow, leftSide);
                else GlassCallSigil.DrawSigil(g, k, anchor, middle, scale, shown, 1, glow, leftSide);
                if (view == Moded) DrawCaption(g, k, Names[glance], Tips[glance], below, modes[0].At(now));
                else if (view == Extra)
                {
                    if (hover == PeekPart) DrawCaption(g, k, "Peek", "Hide now; tap Talk key anytime to summon with mic live, auto-hides after", below, extras[0].At(now));
                    else DrawCaption(g, k, Extras[other], ExtraTips[other], below, extras[0].At(now));
                }
                else if (view == Stacked && active >= 0)
                {
                    string line;
                    using (Font tip = Look.Mono(14 * k, FontStyle.Regular)) line = LiveLine(g, active, tip, (CaptionWidth - 4) * k);
                    DrawCaption(g, k, Names[active], line, SigilMiddle(Sizes[Stacked]) + GlassCallSigil.Below(Sizes[Stacked]) + 6, stack[2].At(now));
                }
            }
            return image;
        }

        private static void Reach(Tween t, GlassMotionMode mode, double now, out float slide, out float opacity)
        {
            float value = t.At(now);
            if (mode == GlassMotionMode.Reduced) { slide = value > 0 ? 1 : 0; opacity = value; }
            else { slide = value; opacity = 1; }
        }

        private void Plate(Graphics g, float k, GlassRing ring, float middle, int index, int part, string name, string icon, Color tone, Color iconTone, bool lit, Tween t,
            string tail, Color tailTone, int tailPart, string tailIcon, Font font, GlassMotionMode mode, double now, bool rich = false, float chevron = -1,
            Action<Graphics, RectangleF, Color, float> custom = null)
        {
            float slide, opacity;
            Reach(t, mode, now, out slide, out opacity);
            if (slide <= 0 || opacity <= 0) return;
            string key = part + "-" + index;
            float light = Light(row, key, hover == part || view == Moded && part == First + glance && ring == GlassCallSigil.Modes, now);
            float tailLight = tailPart == 0 ? 0 : Light(row, key + "-tail", hover == tailPart, now);
            if (Down == part) light = Math.Min(1, light + .25f);
            if (tailPart > 0 && Down == tailPart) tailLight = Math.Min(1, tailLight + .25f);
            float anchor = AnchorX;
            PointF[] shape = GlassCallSigil.Plate(ring, anchor, middle, index, slide, leftSide);
            int plateView = ring == GlassCallSigil.Stack ? Stacked : part >= ExtraFirst ? Extra : Moded;
            if (plateView == view) targets[index] = new PlateTarget { Ring = ring, Shape = shape, Part = part, Tail = tailPart, Left = leftSide, Anchor = anchor };
            else opacity *= .35f;
            Action<Graphics, RectangleF, Color> tailDraw = null;
            if (tailIcon != null)
                tailDraw = delegate(Graphics plate, RectangleF box, Color ink)
                {
                    if (tailIcon == "mic-muted" && GlassLook.Key == 0) GlassIcons.Original(new GlassCallInk(plate), tailIcon, box, ink);
                    else GlassIcons.Plain(new GlassCallInk(plate), tailIcon, box, ink);
                };
            Action<Graphics, RectangleF, Color, float> iconDraw = custom;
            if (iconDraw == null && rich && GlassLook.Key == 0)
                iconDraw = delegate(Graphics plate, RectangleF box, Color ink, float alpha)
                {
                    GlassCallInk c = new GlassCallInk(plate);
                    c.PushOpacity(alpha);
                    GlassIcons.Rich(c, icon, box, GlassHue.Rose, .8f);
                    c.Pop();
                };
            if (iconDraw == null) iconDraw = delegate(Graphics plate, RectangleF box, Color ink, float alpha) { GlassIcons.Plain(new GlassCallInk(plate), icon, box, ink); };
            GlassCallSigil.DrawPlate(g, k, ring, anchor, middle, shape, name, light, slide, opacity, tone, iconTone, lit, tail, tailTone, tailLight, font, iconDraw, tailDraw, chevron, leftSide);
        }

        private void DrawRing(Graphics g, float k, int ring, int active, Font label, GlassMotionMode mode, double now)
        {
            float middle = SigilMiddle(Sizes[ring]);
            if (ring == Stacked) DrawStack(g, k, middle, active, label, mode, now);
            else if (ring == Moded) DrawModes(g, k, middle, label, mode, now);
            else
                for (int i = 0; i < Extras.Length; i++)
                    Plate(g, k, GlassCallSigil.Modes, middle, i, ExtraFirst + i, Extras[i], ExtraIcons[i], TalkPill.Caption, BubbleLook.Ink, false, extras[i],
                        i == HideHer ? "PEEK" : null, i == HideHer ? GlassCallSigil.Cyan : Color.Empty, i == HideHer ? PeekPart : 0, null, label, mode, now);
        }

        private void DrawStack(Graphics g, float k, float middle, int active, Font font, GlassMotionMode mode, double now)
        {
            GlassRing ring = GlassCallSigil.Stack;
            Plate(g, k, ring, middle, 0, 1, "Type", "type", TalkPill.Caption, BubbleLook.Ink, false, stack[0], null, Color.Empty, 0, null, font, mode, now);
            bool hushed = chatting && muted;
            Color talkTone = hushed ? BubbleLook.Red : talkLit ? GlassCallSigil.Cyan : TalkPill.Caption;
            Color waveTone = hushed ? BubbleLook.Dim : talkLit ? GlassCallSigil.Cyan : BubbleLook.Ink;
            Color micTone = muted ? BubbleLook.Dim : BubbleLook.Ink;
            bool talking = chatting, silent = muted;
            int meter = level;
            Plate(g, k, ring, middle, 1, 2, hushed ? "Muted" : "Talk", "wave", talkTone, waveTone, talkLit, stack[1],
                null, micTone, chatting ? 3 : 0, chatting ? (muted ? "mic-muted" : "mic-on") : null, font, mode, now, false, -1,
                delegate(Graphics plate, RectangleF box, Color ink, float alpha) { Wave(plate, box, ink, talking, silent, meter); });
            if (active < 0) Plate(g, k, ring, middle, 2, Call, "Call", "call", TalkPill.Caption, BubbleLook.Ink, false, stack[2], null, Color.Empty, 0, null, font, mode, now, false,
                Light(row, "chev", view == Moded, now));
            else Plate(g, k, ring, middle, 2, Call, "On call", Icons[active], GlassCallSigil.Cyan, GlassCallSigil.Cyan, true, stack[2], "END", GlassCallSigil.Red, End, null, font, mode, now);
            Plate(g, k, ring, middle, 3, More, "More", "chevron-right", TalkPill.Caption, BubbleLook.Ink, false, stack[3], null, Color.Empty, 0, null, font, mode, now);
        }

        private static void Wave(Graphics g, RectangleF box, Color ink, bool chatting, bool muted, int level)
        {
            float[] heights = { 7.5f, 15, 21, 13.5f, 6 }, xs = { .7f, 6.1f, 11.5f, 16.9f, 22.3f };
            float stretch = !chatting ? 1 : .45f + (muted ? 0 : level) * .14f, s = box.Width / 23;
            using (Pen bar = new Pen(ink, 3.45f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                for (int i = 0; i < heights.Length; i++)
                {
                    float half = Math.Max(2.25f, heights[i] * stretch) / 2;
                    g.DrawLine(bar, box.X + xs[i] * s, box.Y + (11.5f - half) * s, box.X + xs[i] * s, box.Y + (11.5f + half) * s);
                }
        }

        private void DrawModes(Graphics g, float k, float middle, Font font, GlassMotionMode mode, double now)
        {
            for (int i = 0; i < Names.Length; i++)
            {
                bool on = IsLive(i);
                Plate(g, k, GlassCallSigil.Modes, middle, i, First + i, Names[i], Icons[i], on ? GlassCallSigil.Cyan : TalkPill.Caption, on ? GlassCallSigil.Cyan : BubbleLook.Ink, on, modes[i],
                    null, Color.Empty, 0, null, font, mode, now, true);
            }
        }

        internal bool Timed
        {
            get
            {
                if (view != Stacked || callView == null) return false;
                int active = Active;
                if (active < 0 || active > 1) return false;
                HoloView call = callView();
                return call != null && call.InCall && !string.IsNullOrEmpty(call.CallName);
            }
        }

        private string LiveLine(Graphics g, int active, Font tip, float room)
        {
            HoloView call = active <= 1 && callView != null ? callView() : null;
            if (call == null || !call.InCall || string.IsNullOrEmpty(call.CallName)) return LiveTips[active];
            string head = (active == 0 ? "In call" : "Full size") + " \u00b7 ", name = call.CallName;
            string clock = " \u00b7 " + ((int)call.Elapsed.TotalMinutes).ToString("00") + ":" + call.Elapsed.Seconds.ToString("00");
            if (Measure(g, head + name + clock, tip) > room)
            {
                while (name.Length > 1 && Measure(g, head + name + "\u2026" + clock, tip) > room) name = name.Substring(0, name.Length - 1);
                name += "\u2026";
            }
            return head + name + clock;
        }

        private static string Shorten(Graphics g, string text, Font font, float room)
        {
            if (Measure(g, text, font) <= room) return text;
            while (text.Length > 1 && Measure(g, text + "\u2026", font) > room) text = text.Substring(0, text.Length - 1);
            return text + "\u2026";
        }

        private static void DrawCaption(Graphics g, float k, string name, string line, float top, float opacity)
        {
            if (opacity <= 0) return;
            float x = Wide / 2 * k, y = top * k, room = (CaptionWidth - 4) * k;
            using (Font tip = Look.Mono(14 * k, FontStyle.Regular))
            using (Font title = Look.Mono(16 * k, FontStyle.Regular))
            {
                int alpha = (int)Math.Round(255 * Math.Min(1, opacity));
                Tracked(g, name.ToUpperInvariant(), title, Color.FromArgb(alpha, BubbleLook.Cyan), x, y + 7 * k, .12f * 16 * k, true);
                string first = line, second = null;
                if (Measure(g, line, tip) > room)
                {
                    int cut = -1;
                    for (int i = 0; i < line.Length; i++) if (line[i] == ' ' && Measure(g, line.Substring(0, i), tip) <= room) cut = i;
                    if (cut > 0)
                    {
                        first = line.Substring(0, cut);
                        second = Shorten(g, line.Substring(cut + 1), tip, room);
                    }
                    else first = Shorten(g, line, tip, room);
                }
                Color ink = Color.FromArgb(alpha, TalkPill.Caption);
                Words(g, first, tip, ink, x, y + 24 * k, true);
                if (second != null) Words(g, second, tip, ink, x, y + 43.6f * k, true);
            }
        }

        internal static void Setup(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }

        internal static void Fill(Graphics g, RectangleF box, Color colour, float alpha)
        {
            if (alpha <= 0) return;
            using (Brush fill = new SolidBrush(Color.FromArgb((int)Math.Round(alpha), colour))) g.FillRectangle(fill, box);
        }

        internal static float Measure(Graphics g, string text, Font font) { return g.MeasureString(text, font, PointF.Empty, StringFormat.GenericTypographic).Width; }

        internal static void Words(Graphics g, string text, Font font, Color colour, float x, float y, bool centre = false)
        {
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            using (Brush ink = new SolidBrush(colour))
            {
                format.Alignment = centre ? StringAlignment.Center : StringAlignment.Near;
                format.LineAlignment = StringAlignment.Center;
                g.DrawString(text, font, ink, new PointF(x, y), format);
            }
        }

        internal static void Tracked(Graphics g, string text, Font font, Color colour, float x, float y, float gap, bool centre)
        {
            if (centre) x -= (Measure(g, text, font) + (text.Length - 1) * gap) / 2f;
            foreach (char letter in text)
            {
                string glyph = letter.ToString();
                Words(g, glyph, font, colour, x, y);
                x += (letter == ' ' ? Measure(g, "M", font) : Measure(g, glyph, font)) + gap;
            }
        }

        private static string Order(ToolStripItemCollection items)
        {
            List<string> words = new List<string>();
            foreach (ToolStripItem item in items) if (item.Text != "Mods" && item.Text != "Clear her drawing") words.Add(item.Text);
            return string.Join("|", words.ToArray());
        }

        private static ToolStripMenuItem Find(ToolStripItemCollection items, string text)
        {
            foreach (ToolStripItem item in items) if (item.Text == text) return (ToolStripMenuItem)item;
            throw new Exception("Menu item missing: " + text);
        }

        internal static void SmokeLegacyMenu(ContextMenuStrip menu, bool bundled)
        {
            string title = menu.Items[0].Text;
            string order = Order(menu.Items).Replace("Unmute Capri's mic", "Mute Capri's mic").Replace("Show Capri", "Hide Capri");
            if (!(menu.Renderer is Mainframe.MenuLook) || !title.StartsWith("CAPRI  /  ", StringComparison.Ordinal) ||
                order != title + "||Edit current job instructions|Mute Capri's mic|Open Mainframe|Play|Move|Size|Hide Capri|Hologram|Her things|Help||Quit Capri")
                throw new Exception("The glass switch changed the old right-click menu.");
            if (Order(Find(menu.Items, "Size").DropDownItems) != "Small|Medium|Large|Huge|Giant||Holocall|Full size" + (bundled ? "|Capri Camera" : "") ||
                Order(Find(menu.Items, "Her things").DropDownItems) != "File editor|Her folder|Her computer|Room camera|Her rules (sys.md)")
                throw new Exception("The glass switch changed the old Size or Her things menu.");
        }

        internal static ContextMenuStrip SampleMenu(GlassCallMenu look, bool bundled, Action<int> pick, Func<int> read)
        {
            ContextMenuStrip root = new ContextMenuStrip();
            root.Renderer = look == null ? (ToolStripRenderer)new Mainframe.MenuLook() : look;
            root.Items.Add(new ToolStripMenuItem(look == null ? "CAPRI  /  0.9.7" : "CAPRI / 0.9.7") { Enabled = false });
            if (look == null)
            {
                root.Items.Add(new ToolStripSeparator());
                root.Items.Add("Edit current job instructions");
                root.Items.Add("Mute Capri's mic");
            }
            root.Items.Add("Open Mainframe");
            if (look != null) root.Items.Add(new ToolStripSeparator());
            foreach (string name in new[] { "Play", "Move" }) root.Items.Add(new ToolStripMenuItem(name) { DropDownItems = { new ToolStripMenuItem(name) } });
            ToolStripMenuItem sizes = new ToolStripMenuItem("Size");
            foreach (string size in new[] { "Small", "Medium", "Large", "Huge", "Giant" }) sizes.DropDownItems.Add(size);
            sizes.DropDownItems.Add(new ToolStripSeparator());
            for (int i = 0; i < (bundled ? 3 : 2); i++)
            {
                int index = i;
                sizes.DropDownItems.Add(new ToolStripMenuItem(Names[i], null, delegate { pick(index); }));
            }
            root.Items.Add(sizes);
            root.Items.Add("Hide Capri");
            root.Items.Add("Hologram");
            ToolStripMenuItem things = new ToolStripMenuItem("Her things");
            foreach (string name in new[] { "File editor", "Her folder", "Her computer" }) things.DropDownItems.Add(name);
            ToolStripMenuItem room = new ToolStripMenuItem("Room camera", null, delegate { pick(3); });
            things.DropDownItems.Add(room);
            things.DropDownItems.Add("Her rules (sys.md)");
            root.Items.Add(things);
            root.Items.Add(new ToolStripMenuItem("Help") { DropDownItems = { new ToolStripMenuItem("Help page") } });
            root.Items.Add(new ToolStripSeparator());
            root.Items.Add("Quit Capri");
            GlassCallMenu.Group(look, root, sizes, things, room, delegate { pick(2); }, delegate { pick(4); }, read);
            return root;
        }

        private static void SmokeSounds()
        {
            List<Cue> heard = new List<Cue>();
            GlassCallRow row = new GlassCallRow(delegate { });
            row.Sound = delegate(Cue cue) { heard.Add(cue); };
            row.Hover(Glyph, 0);
            row.Hover(Glyph, 5);
            row.Hover(Call, 20);
            row.Hover(More, 60);
            row.Hover(Call, 80);
            row.Hover(More, 150);
            row.Hover(Glyph, 200);
            row.Press(Call, Point.Empty);
            row.Release(Call, 300);
            row.Close(400);
            row.Close(500);
            row.Hover(0, 600);
            row.Hover(Call, 700);
            string order = string.Join(" ", heard.ConvertAll(delegate(Cue cue) { return cue.ToString(); }).ToArray());
            if (order != "Open Glitch Glitch Pop Shut Shut") throw new Exception("The sigil's sounds came out as " + order + ".");
            foreach (Cue cue in new[] { Cue.Glitch, Cue.Pop, Cue.Open, Cue.Shut })
            {
                short[] sound = Sfx.Make(cue, 60), none = Sfx.Make(cue, 0);
                int peak = 0;
                foreach (short one in sound) peak = Math.Max(peak, Math.Abs((int)one));
                foreach (short one in none) if (one != 0) throw new Exception("The " + cue + " sound played with sounds Off.");
                if (sound.Length < Sfx.Rate / 50 || sound.Length > Sfx.Rate / 5 || peak < 400 || peak > 0.2 * 0.6 * 32767 || Math.Abs((int)sound[0]) > 50 || Math.Abs((int)sound[sound.Length - 1]) > 50)
                    throw new Exception("The " + cue + " sound is too long, too quiet, too loud or clicks: " + sound.Length + " / " + peak);
            }
        }

        internal static void Smoke(List<string> checks)
        {
            foreach (float s in new[] { 1f, 1.5f, 2f })
            using (Bitmap pill = TalkPill.Render(s, 0))
            {
                Size size = new Size((int)Math.Round(100 * s), (int)Math.Round(40 * s));
                if (pill.Size != size || TalkPill.Measure(s) != size || TalkPill.PartAt(size.Width / 2 - 1, s, false) != 1 || TalkPill.PartAt(size.Width / 2, s, false) != 2)
                    throw new Exception("The glass switch changed the old pill size or hover.");
            }
            using (ContextMenuStrip old = SampleMenu(null, false, delegate { }, delegate { return 0; })) SmokeLegacyMenu(old, false);
            checks.Add("PASS the glass switch off keeps the TYPE | TALK size, hit areas and menu order");

            GlassMotionMode was = GlassMotion.Setting;
            try
            {
                GlassMotion.Setting = GlassMotionMode.Off;
                int mask = 0, picked = -1, count = 0;
                Action<int> fake = delegate(int mode) { mask ^= 1 << mode; picked = mode; count++; };
                GlassCallMenu look = new GlassCallMenu();
                using (ContextMenuStrip menu = SampleMenu(look, true, fake, delegate { return mask; }))
                {
                    if (Order(menu.Items) != "CAPRI / 0.9.7|Open Mainframe||Play|Move|Size|Call|Hide Capri|Hologram|Her things|Help||Quit Capri" ||
                        Order(Find(menu.Items, "Size").DropDownItems) != "Small|Medium|Large|Huge|Giant" ||
                        Order(Find(menu.Items, "Her things").DropDownItems) != "File editor|Her folder|Her computer|Her rules (sys.md)")
                        throw new Exception("The glass menu put a row in the wrong place.");
                    ToolStripMenuItem call = Find(menu.Items, "Call");
                    if (Order(call.DropDownItems) != string.Join("|", Names)) throw new Exception("Call's menu modes are out of order.");
                    look.Arrange(menu);
                    using (Bitmap shot = look.Render(menu))
                    {
                        if (menu.Size != new Size(166, 312) || call.Bounds != new Rectangle(4, 143, 158, 26) || shot.Size != new Size(308, 312) || shot.GetPixel(5, 144).ToArgb() != Color.FromArgb(240, 96, 90).ToArgb() || shot.GetPixel(165, 311).A != 0)
                            throw new Exception("The glass menu missed the board's band, rim or spacing.");
                    }
                    GlassCallRow row = new GlassCallRow(delegate(int index) { GlassCallMenu.Pick(call, index); });
                    Size frame = new Size(Px(Wide, 1.5f), Px(FullHeight, 1.5f));
                    using (Bitmap rest = row.Render(1.5f, 0))
                    {
                        Point blade = new Point(Px(BladeX, 1.5f), Px(25, 1.5f)), empty = new Point(351, 81);
                        if (rest.Size != frame || row.Open || row.Hit(blade) != Glyph || rest.GetPixel(blade.X, blade.Y).A < 120
                            || row.Hit(empty) != 0 || rest.GetPixel(empty.X, empty.Y).A != 0)
                            throw new Exception("At rest the sigil row isn't just the glyph under her feet: " + rest.Size);
                    }
                    row.Hover(Glyph);
                    using (Bitmap open = row.Render(1.5f, 1))
                    {
                        if (row.View != Stacked || !row.Open || open.Size != frame || row.Hit(row.StackPoint(0, false, 1.5f)) != 1
                            || row.Hit(row.StackPoint(1, false, 1.5f)) != 2 || row.Hit(row.StackPoint(1, true, 1.5f)) != 2 || row.Hit(row.StackPoint(2, false, 1.5f)) != Call
                            || row.Hit(row.StackPoint(3, false, 1.5f)) != More)
                            throw new Exception("The cursor on the glyph did not bring out TYPE, TALK, CALL and MORE: " + open.Size);
                        row.Voice(true, false, true);
                        row.Render(1.5f, 2).Dispose();
                        if (row.Hit(row.StackPoint(1, true, 1.5f)) != 3 || row.Hit(row.StackPoint(1, false, 1.5f)) != 2) throw new Exception("Voice chat did not put the mic on TALK's end.");
                        row.Voice(false, false, false);
                        if (row.Release(1, 2)) throw new Exception("TYPE was not left for the pill to open the typer.");
                    }
                    int acted = -1;
                    row.Act = delegate(int what) { acted = what; };
                    for (int i = 0; i < Extras.Length; i++)
                    {
                        Click(row, More, 3);
                        using (Bitmap more = row.Render(1.5f, 3))
                        {
                            int part = row.Hit(row.ExtraPoint(i, 1.5f));
                            row.Hover(part);
                            if (row.View != Extra || more.Size != frame || part != ExtraFirst + i || row.other != i) throw new Exception("MORE did not swap in her other controls in order.");
                            Click(row, part, 4);
                        }
                        if (acted != i || row.View != Stacked) throw new Exception("A MORE plate did not do its job and go back to the stack.");
                    }
                    Click(row, More, 5);
                    Click(row, More, 6);
                    if (row.View != Stacked) throw new Exception("MORE again did not go back to the stack.");
                    for (int i = 0; i < Names.Length; i++)
                    {
                        call.DropDownItems[i].PerformClick();
                        if (picked != i || mask != 1 << i) throw new Exception("The Call menu picked the wrong mode.");
                        row.SetLive(mask);
                        Click(row, Call, 100);
                        using (Bitmap open = row.Render(1.5f, 100))
                        {
                            Point at = row.PlatePoint(i, 1.5f);
                            int part = row.Hit(at);
                            row.Hover(part);
                            if (row.View != Moded || !row.Holds(at) || open.Size != frame || part != First + i || row.glance != i || row.Moving(100))
                                throw new Exception("CALL did not swap in the modes, hold the cursor or hit the right mode: " + open.Size + " " + part);
                            Click(row, part, 101);
                        }
                        if (row.View != Stacked || mask != 0 || picked != i || count != i * 4 + 2) throw new Exception("A live mode pick did not use the same toggle as the menu, or go back to the stack.");
                        row.SetLive(0);
                        Click(row, Call, 102);
                        using (Bitmap open = row.Render(1.5f, 102))
                            Click(row, row.Hit(row.PlatePoint(i, 1.5f)), 103);
                        if (row.View != Stacked || mask != 1 << i || picked != i || count != i * 4 + 3) throw new Exception("An idle mode pick did not start its mode.");
                        call.DropDownItems[i].PerformClick();
                        if (mask != 0 || picked != i || count != (i + 1) * 4) throw new Exception("The Call menu did not end the mode.");
                    }
                    row.SetLive(4);
                    using (Bitmap live = row.Render(1.5f, 200))
                    {
                        Point end = row.StackPoint(2, true, 1.5f), on = row.StackPoint(2, false, 1.5f);
                        if (live.Size != frame || row.Hit(end) != End || row.Hit(on) != Call) throw new Exception("The live call lost its ON CALL plate, END or caption room: " + live.Size);
                        mask = 4;
                        Click(row, End, 201);
                        if (mask != 0 || picked != 2) throw new Exception("End did not toggle the live call.");
                    }
                    row.SetLive(0);
                    Click(row, Call, 300);
                    if (!row.Close() || row.View != Stacked || !row.Close() || row.Open || row.Close()) throw new Exception("Esc did not step back from the modes to the stack to the glyph.");
                    Click(row, Glyph, 301);
                    if (row.View != Stacked) throw new Exception("Clicking the sigil did not open it.");
                    Click(row, Glyph, 302);
                    if (row.View != Fold) throw new Exception("Clicking the open sigil did not fold it.");
                    row.Hover(0);
                    row.Hover(Glyph);
                    row.Hide();
                    if (row.Open || row.Down != 0 || row.Moving(303)) throw new Exception("Hiding her pill left the sigil open or moving.");
                    row.Voice(true, true, true);
                    using (Bitmap hushed = row.Render(1.5f, 400))
                    {
                        Point talk = row.StackPoint(1, false, 1.5f);
                        int red = 0;
                        for (int x = talk.X - 50; x < talk.X + 50; x++)
                            for (int y = talk.Y - 6; y < talk.Y + 6; y++) { Color c = hushed.GetPixel(x, y); if (c.A > 200 && c.R > 190 && c.G < 90 && c.B > 40) red++; }
                        if (row.View != Stacked || red < 12) throw new Exception("A muted mic didn't open the sigil on a red MUTED.");
                    }
                }
                using (ContextMenuStrip menu = SampleMenu(new GlassCallMenu(), false, fake, delegate { return mask; }))
                {
                    GlassCallMenu.Pick(Find(menu.Items, "Call"), 2);
                    if (mask != 4 || picked != 2) throw new Exception("Capri Camera did not use its fallback action.");
                }
                checks.Add("PASS the sigil rests as a glyph, opens TYPE / TALK / CALL / MORE on the cursor, swaps in the five modes (sharing the menu's toggles) or her other five, and steps back on pick, Esc, a click on it and hide");
                SmokeMotion();
                checks.Add("PASS the sigil's swaps follow Full, Reduced and Off and stop when settled");
                SmokePointing();
                checks.Add("PASS the sigil follows its visible plates, holds MORE steady under hover and press, settles after closing and fits beside Capri at 100%, 125%, 150% and 200%");
                SmokeSounds();
                checks.Add("PASS the sigil whooshes its plates out, ticks between them no faster than every 45 ms, pops on a pick and whooshes back on Esc; each sound is short, under a fifth of full scale at 60% and starts and ends silent");
            }
            finally { GlassMotion.Setting = was; }
        }

        internal static int Shot(string[] args)
        {
            try
            {
                bool leftMode = args.Length > 2 && args[2] == "left";
                string folder = args[1];
                Directory.CreateDirectory(folder);
                const float s = 2f;
                GlassMotion.Setting = GlassMotionMode.Full;
                GlassCallRow row = new GlassCallRow(delegate { });
                if (leftMode)
                {
                    row.SetPlacement(true, true);
                    row.Render(s, 0).Dispose();
                    Size deskLeft = new Size(Px(Wide + 120, s) + 40, Px(FullHeight, s) + 40);
                    int[] steps = { 0, 1, 2, 3 };
                    string[] labels = { "left-fold", "left-stack", "left-modes", "left-extra" };
                    for (int idx = 0; idx < steps.Length; idx++)
                    {
                        double now = 1000 + idx * 1000;
                        if (steps[idx] == 1) row.Hover(Glyph, now);
                        else if (steps[idx] == 2) { Click(row, Call, now); row.SetLive(4); }
                        else if (steps[idx] == 3) { Click(row, Call, now); Click(row, More, now + 10); }
                        using (Bitmap image = row.Render(s, now + 800))
                        using (Bitmap shot = new Bitmap(deskLeft.Width, deskLeft.Height, PixelFormat.Format32bppArgb))
                        {
                            using (Graphics g = Graphics.FromImage(shot))
                            {
                                using (LinearGradientBrush ground = new LinearGradientBrush(new Rectangle(Point.Empty, deskLeft), Color.FromArgb(28, 36, 52), Color.FromArgb(12, 14, 22), 90f))
                                    g.FillRectangle(ground, new Rectangle(Point.Empty, deskLeft));
                                // Simulated Capri body right beside the left-side sigil.
                                Rectangle capriBox = new Rectangle(20 + Px(Wide, s) + Px(8, s), 20 + Px(Top + 14, s), Px(100, s), Px(180, s));
                                using (SolidBrush fill = new SolidBrush(Color.FromArgb(40, 0, 224, 255))) g.FillRectangle(fill, capriBox);
                                using (Pen edge = new Pen(Color.FromArgb(180, 0, 224, 255), 2)) g.DrawRectangle(edge, capriBox);
                                using (Font f = Look.Mono(14 * s, FontStyle.Bold)) Words(g, "CAPRI", f, BubbleLook.Cyan, capriBox.Left + capriBox.Width / 2f, capriBox.Top + capriBox.Height / 2f, true);
                                g.DrawImageUnscaled(image, 20, 20);
                            }
                            shot.Save(Path.Combine(folder, labels[idx] + ".png"), ImageFormat.Png);
                        }
                    }
                    return 0;
                }
                int[] hovers = { 0, 0, Glyph, 1, 2, Call, Call, First, First + 1, First + 2, First + 2, 0, More, More, ExtraFirst, ExtraFirst + 1, ExtraFirst + 3, 0, 0, 0 };
                Size desk = new Size(Px(Wide, s) + 40, Px(FullHeight, s) + 40);
                for (int frame = 0; frame < 200; frame++)
                {
                    double now = 1000 + frame * 33;
                    row.Hover(hovers[Math.Min(hovers.Length - 1, frame / 10)], now);
                    if (frame == 58) Click(row, Call, now);
                    if (frame == 108) { Click(row, First + 2, now); row.SetLive(4); }
                    if (frame == 128) Click(row, More, now);
                    if (frame == 168) row.Close(now);
                    if (frame == 185) row.Close(now);
                    using (Bitmap image = row.Render(s, now))
                    using (Bitmap shot = new Bitmap(desk.Width, desk.Height, PixelFormat.Format32bppArgb))
                    {
                        using (Graphics g = Graphics.FromImage(shot))
                        {
                            using (LinearGradientBrush ground = new LinearGradientBrush(new Rectangle(Point.Empty, desk), Color.FromArgb(28, 36, 52), Color.FromArgb(12, 14, 22), 90f))
                                g.FillRectangle(ground, new Rectangle(Point.Empty, desk));
                            g.DrawImageUnscaled(image, 20, 20);
                        }
                        shot.Save(Path.Combine(folder, frame.ToString("000") + ".png"), ImageFormat.Png);
                    }
                }
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error.ToString()); return 1; }
        }

        private static void Click(GlassCallRow row, int part, double now)
        {
            row.Press(part, Point.Empty);
            if (!row.Release(part, now)) throw new Exception("A sigil button did not take its click.");
        }

        private static void SmokePointing()
        {
            GlassMotion.Setting = GlassMotionMode.Full;
            GlassCallRow row = new GlassCallRow(delegate { });
            row.Hover(Glyph, 0);
            int y = row.StackPoint(3, false, 1).Y;
            using (Bitmap slide = row.Render(1, 110))
            {
                Point revealed = new Point(Px(BladeX + 16, 1), y);
                if (row.stack[3].At(110) >= .5f || slide.GetPixel(revealed.X, revealed.Y).A < 64 || row.Hit(revealed) != More)
                    throw new Exception("MORE's visible plate could not be clicked as it slid out.");
            }
            Point onMore = Point.Empty;
            using (Bitmap image = row.Render(1, 700))
            {
                for (int x = image.Width - 1; x > 0 && onMore.IsEmpty; x--)
                    if (image.GetPixel(x, y).A > 200 && row.Hit(new Point(x, y)) == More) onMore = new Point(x, y);
            }
            if (onMore.IsEmpty) throw new Exception("MORE's visible edge could not be clicked.");
            Point screen = new Point(onMore.X - 1024, onMore.Y + 80);
            row.Hover(More, 710);
            row.Render(1, 950).Dispose();
            if (row.Hit(onMore) != More) throw new Exception("MORE moved out from under the pointer on hover.");
            row.Press(More, screen);
            row.Render(1, 1000).Dispose();
            if (row.Hit(onMore) != More || row.ReleasedPart(Point.Empty, Point.Empty) != 0 || row.ReleasedPart(onMore, screen) != More)
                throw new Exception("MORE moved under a press or accepted a drag away.");
            if (!row.CancelPress() || row.ReleasedPart(onMore, screen) != 0)
                throw new Exception("Losing the press left MORE armed.");
            row.Press(More, screen);
            row.Release(row.ReleasedPart(onMore, screen), 1050);
            if (row.View != Extra) throw new Exception("MORE did not open from its visible edge.");

            Point steady = new Point(Px(BladeX - 2, 1), 25);
            row.Close(1750);
            row.Hover(Glyph, 2350);
            Click(row, Glyph, 2350);
            row.Render(1, 3000).Dispose();
            row.Hover(row.Hit(steady), 3000);
            row.Render(1, 3500).Dispose();
            if (row.View != Fold || row.Moving(3500)) throw new Exception("The sigil began opening again under the same pointer.");
            row.Hover(0, 3501);
            row.Hover(Glyph, 3502);
            if (row.View != Stacked) throw new Exception("The sigil did not reopen when the pointer returned.");

            foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
            {
                Rectangle work = new Rectangle(-1600, 40, 1600, 860);
                Rectangle body = new Rectangle(work.Left + 300, work.Bottom - 200, 100, 200);
                Point feet = new Point(body.Left + body.Width / 2, body.Bottom + 2);
                float fitted, fittedLeft, fittedBelow;
                bool onLeftRight, onSideRight, onLeft, onSide, onLeftBelow, onSideBelow;
                Point at = Place(feet, body, dpi, work, out fitted, out onLeftRight, out onSideRight);
                Rectangle rightEdge = new Rectangle(work.Right - 120, body.Top, body.Width, body.Height);
                Point left = Place(new Point(rightEdge.Left + rightEdge.Width / 2, feet.Y), rightEdge, dpi, work, out fittedLeft, out onLeft, out onSide);
                Point openSpace = new Point(feet.X, work.Top + 200);
                Point below = Place(openSpace, body, dpi, work, out fittedBelow, out onLeftBelow, out onSideBelow);
                if (fitted != dpi || fittedLeft != dpi || fittedBelow != dpi || onLeftRight || !onSideRight || !onLeft || !onSide || onLeftBelow || onSideBelow ||
                    at.X + Px(BladeX - 60, fitted) <= body.Right ||
                    left.X + Px(Wide, fittedLeft) >= rightEdge.Left ||
                    rightEdge.Left - (left.X + Px(LeftBladeX, fittedLeft)) > Px(75, fittedLeft) ||
                    below != new Point(openSpace.X - Px(BladeX, dpi), openSpace.Y))
                    throw new Exception("The sigil did not place its blade beside Capri near the taskbar and below her in open space.");
                GlassMotion.Setting = GlassMotionMode.Off;
                row.SetPlacement(false, false);
                row.Hide();
                using (Bitmap closed = row.Render(fitted, 0))
                {
                    Point blade = new Point(Px(BladeX, fitted), Px(25, fitted));
                    if (!work.Contains(new Rectangle(at, closed.Size)) || row.Hit(blade) != Glyph || row.Hit(new Point(blade.X, 0)) != 0)
                        throw new Exception("The sigil's fitted glyph or hit region spilled outside the work area.");
                    row.Hover(Glyph, 1);
                    row.Render(fitted, 1).Dispose();
                    row.Hover(More, 2);
                    row.Render(fitted, 2).Dispose();
                    Click(row, More, 3);
                    using (Bitmap open = row.Render(fitted, 3))
                        if (closed.Size != open.Size || !work.Contains(new Rectangle(at, open.Size)) || row.Hit(row.ExtraPoint(4, fitted)) != ExtraFirst + 4
                            || row.Hit(row.Spot(GlassCallSigil.Modes, Extra, HideHer, true, fitted)) != PeekPart)
                            throw new Exception("The fitted MORE menu moved its window or lost its Hide/Peek action.");
                }
                row.SetPlacement(true, true);
                row.Hide();
                using (Bitmap closedLeft = row.Render(fittedLeft, 0))
                {
                    Point leftBlade = new Point(Px(LeftBladeX, fittedLeft), Px(GlassCallSigil.Middle(Top, 1), fittedLeft));
                    if (!work.Contains(new Rectangle(left, closedLeft.Size)) || row.Hit(leftBlade) != Glyph)
                        throw new Exception("The left-side sigil missed its blade hit region or spilled outside the work area.");
                    row.Hover(Glyph, 1);
                    using (Bitmap openLeft = row.Render(fittedLeft, 1))
                    {
                        Point typePt = row.StackPoint(0, false, fittedLeft);
                        Point morePt = row.StackPoint(3, false, fittedLeft);
                        if (typePt.X >= Px(LeftBladeX, fittedLeft) || morePt.X >= Px(LeftBladeX, fittedLeft) ||
                            row.Hit(typePt) != 1 || row.Hit(morePt) != More || openLeft.GetPixel(typePt.X, typePt.Y).A < 120)
                            throw new Exception("The left-side sigil did not expand TYPE and MORE to the left of Capri.");
                    }
                }
                row.SetPlacement(false, false);
            }
            Rectangle small = new Rectangle(-300, -160, 300, 160);
            float fit;
            Point constrained = Place(new Point(-5, -2), Rectangle.Empty, 2f, small, out fit);
            using (Bitmap frame = row.Render(fit, 4))
                if (fit >= 2f || !small.Contains(new Rectangle(constrained, frame.Size)))
                    throw new Exception("The sigil spilled out of a small display.");
        }

        private static void SmokeMotion()
        {
            foreach (GlassMotionMode mode in new[] { GlassMotionMode.Full, GlassMotionMode.Reduced, GlassMotionMode.Off })
            {
                GlassMotion.Setting = mode;
                GlassCallRow row = new GlassCallRow(delegate { });
                row.Render(1.5f, 0).Dispose();
                if ((mode == GlassMotionMode.Off) == row.Moving(0) || mode != GlassMotionMode.Off && (row.drawIn.At(100) <= 0 || row.drawIn.At(100) >= 1))
                    throw new Exception("The sigil didn't draw itself in with " + mode + " motion.");
                row.Render(1.5f, 2000).Dispose();
                if (row.Moving(2000) || row.drawIn.At(2000) != 1) throw new Exception("The sigil kept moving after it showed.");
                row.Hover(Glyph, 2000);
                float first = row.stack[0].At(2020), size = row.size.At(2100);
                if (mode == GlassMotionMode.Full && (first != 0 || row.stack[0].At(2100) <= 0 || row.stack[2].At(2100) >= row.stack[0].At(2100) || size <= Sizes[Fold] || size >= Sizes[Stacked]) ||
                    mode == GlassMotionMode.Reduced && (!(first > 0 && first < 1) || size != Sizes[Stacked]) ||
                    mode == GlassMotionMode.Off && (first != 1 || row.Moving(2000)))
                    throw new Exception("The glyph opened with the wrong " + mode + " timing: " + first + " " + size);
                if (mode == GlassMotionMode.Full)
                {
                    float most = 0;
                    for (double t = 2000; t < 2600; t += 10) most = Math.Max(most, row.size.At(t));
                    if (most <= Sizes[Stacked]) throw new Exception("The sigil didn't spring into its new size.");
                }
                Click(row, Call, 3000);
                Click(row, Call, 3050);
                if (mode == GlassMotionMode.Full && (row.modes[0].At(3060) >= 1 || row.stack[2].At(3060) >= 1 || row.stack[2].At(3400) != 1))
                    throw new Exception("Closing the modes halfway didn't turn the swap around from where it was.");
                row.Render(1.5f, 5000).Dispose();
                row.Render(1.5f, 5400).Dispose();
                if (row.Moving(5400) || row.View != Stacked || row.modes[0].At(5000) != 0 || row.stack[0].At(5000) != 1) throw new Exception("The sigil kept moving after a swap with " + mode + " motion.");
            }
        }
    }

    internal sealed class GlassCallMenu : ToolStripRenderer
    {
        internal static Color Background { get { return GlassLook.Map(Color.FromArgb(34, 14, 20)); } }
        private static Color Wine { get { return GlassLook.Map(Color.FromArgb(245, 34, 14, 20)); } }
        private static Color Border { get { return GlassLook.Map(Color.FromArgb(232, 66, 70)); } }
        private static Color Ink { get { return GlassLook.Map(Color.FromArgb(245, 128, 120)); } }
        private static Color Dim { get { return GlassLook.Map(Color.FromArgb(181, 112, 107)); } }
        private static Color Coral { get { return GlassLook.Map(Color.FromArgb(240, 96, 90)); } }
        private static Color Dark { get { return GlassLook.Map(Color.FromArgb(30, 12, 16)); } }
        private ToolStripMenuItem calls;
        internal float Scale = 1;

        internal static ToolStripMenuItem Group(GlassCallMenu look, ContextMenuStrip root, ToolStripMenuItem sizes, ToolStripMenuItem things, ToolStripMenuItem room, Action camera, Action phone, Func<int> live)
        {
            if (look == null) return null;
            ToolStripMenuItem call = new ToolStripMenuItem("Call");
            ToolStripItem split = sizes.DropDownItems[5];
            sizes.DropDownItems.Remove(split);
            split.Dispose();
            while (sizes.DropDownItems.Count > 5)
            {
                ToolStripItem item = sizes.DropDownItems[5];
                sizes.DropDownItems.Remove(item);
                call.DropDownItems.Add(item);
            }
            if (call.DropDownItems.Count == 2)
                call.DropDownItems.Add(new ToolStripMenuItem("Capri Camera", null, delegate { camera(); }));
            things.DropDownItems.Remove(room);
            room.Text = "Room";
            call.DropDownItems.Add(room);
            call.DropDownItems.Add(new ToolStripMenuItem("Phone", null, delegate { phone(); }));
            look.calls = call;
            call.DropDownOpening += delegate
            {
                int mask = live();
                for (int i = 0; i < call.DropDownItems.Count; i++) ((ToolStripMenuItem)call.DropDownItems[i]).Checked = (mask & (1 << i)) != 0;
            };
            root.Items.Insert(root.Items.IndexOf(sizes) + 1, call);
            call.DropDown.Renderer = look;
            return call;
        }

        internal static void Pick(ToolStripMenuItem call, int index) { call.DropDownItems[index].PerformClick(); }

        private int Px(float value) { return (int)Math.Round(value * Scale); }
        private int Height(ToolStripItem row) { return Px(row is ToolStripSeparator ? 9 : 26); }

        protected override void Initialize(ToolStrip strip)
        {
            base.Initialize(strip);
            ToolStripDropDownMenu drop = strip as ToolStripDropDownMenu;
            if (drop == null) return;
            drop.DropShadowEnabled = false;
            drop.BackColor = Background;
            drop.Opening += delegate { Arrange(drop); };
            drop.SizeChanged += delegate { Shape(drop); };
            drop.Opened += delegate { Place(drop); };
        }

        private bool ChecksOnLeft(ToolStripDropDownMenu drop)
        {
            return drop.OwnerItem != null && (drop.OwnerItem == calls || drop.OwnerItem.Text == "Size" || drop.OwnerItem.Text == "Move");
        }

        private Size MeasureMenu(ToolStripDropDownMenu drop)
        {
            int width = drop.OwnerItem == null ? Px(166) : Px(150);
            int height = Px(4) * 2;
            foreach (ToolStripItem item in drop.Items)
            {
                if (!item.Available) continue;
                height += Height(item);
                if (item is ToolStripSeparator) continue;
                ToolStripMenuItem row = item as ToolStripMenuItem;
                int extra = ChecksOnLeft(drop) ? 20 : 0;
                if (row == calls) extra += 44;
                else if (row != null && (row.HasDropDownItems || row.Checked && extra == 0)) extra += 16;
                string text = Lingo.Of(item.Text);
                using (Font font = Look.Mono(12.5f * Scale, FontStyle.Regular, GraphicsUnit.Pixel, text))
                    width = Math.Max(width, TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + Px(28 + extra));
            }
            return new Size(width, height);
        }

        internal void Arrange(ToolStripDropDownMenu drop)
        {
            Size size = MeasureMenu(drop);
            int pad = Px(4);
            drop.SuspendLayout();
            try
            {
                drop.AutoSize = false;
                drop.ShowImageMargin = drop.ShowCheckMargin = false;
                drop.ShowItemToolTips = false;
                bool first = true;
                foreach (ToolStripItem item in drop.Items)
                {
                    if (!item.Available) continue;
                    item.AutoSize = false;
                    item.Margin = new Padding(pad, first ? Math.Max(0, pad - drop.Padding.Top) : 0, pad, 0);
                    item.Size = new Size(size.Width - pad * 2, Height(item));
                    first = false;
                }
                drop.Size = size;
            }
            finally { drop.ResumeLayout(true); }
            Shape(drop);
        }

        private void Place(ToolStripDropDownMenu drop)
        {
            ToolStripItem row = drop.OwnerItem;
            if (row == null || row.Owner == null) return;
            ToolStrip parent = row.Owner;
            Point point = parent.PointToScreen(row.Bounds.Location);
            Rectangle area = Screen.FromPoint(point).WorkingArea;
            int left = parent.Right - Px(8), top = point.Y - Px(4);
            if (left + drop.Width > area.Right) left = parent.Left - drop.Width + Px(8);
            drop.Location = new Point(Math.Max(area.Left, Math.Min(left, area.Right - drop.Width)), Math.Max(area.Top, Math.Min(top, area.Bottom - drop.Height)));
        }

        private GraphicsPath Panel(RectangleF box, float cut)
        {
            GraphicsPath shape = new GraphicsPath();
            shape.AddPolygon(new[] { new PointF(box.Left, box.Top), new PointF(box.Right, box.Top), new PointF(box.Right, box.Bottom - cut), new PointF(box.Right - cut, box.Bottom), new PointF(box.Left, box.Bottom) });
            return shape;
        }

        private void Shape(ToolStripDropDown drop)
        {
            if (drop.Width <= 0 || drop.Height <= 0) return;
            Region earlier = drop.Region;
            using (GraphicsPath shape = Panel(new RectangleF(0, 0, drop.Width, drop.Height), Px(9))) drop.Region = new Region(shape);
            if (earlier != null) earlier.Dispose();
        }

        private void Ground(Graphics g, Size size)
        {
            RectangleF box = new RectangleF(0, 0, size.Width, size.Height);
            using (GraphicsPath shape = Panel(box, 9 * Scale))
            using (Brush fill = new SolidBrush(Wine)) g.FillPath(fill, shape);
        }

        private void Rim(Graphics g, Size size)
        {
            RectangleF box = new RectangleF(0, 0, size.Width, size.Height);
            using (GraphicsPath shape = Panel(box, 9 * Scale))
            using (Brush line = new SolidBrush(Border))
            {
                box.Inflate(-Scale, -Scale);
                using (GraphicsPath inside = Panel(box, 8.4142f * Scale)) shape.AddPath(inside, false);
                g.FillPath(line, shape);
            }
        }

        private void Divider(Graphics g, Rectangle area, int width)
        {
            using (Brush line = new SolidBrush(Color.FromArgb(102, Border)))
                g.FillRectangle(line, Px(10) - area.Left, Px(4), width - Px(20), Math.Max(1, Px(1)));
        }

        private void Row(Graphics g, ToolStripMenuItem row, Size size, bool hot, bool arrowLeft, bool wash = false, bool keyed = false)
        {
            hot = hot && row.Enabled;
            Color colour = hot ? Dark : row.Enabled ? Ink : Dim;
            if (hot) GlassCallRow.Fill(g, new RectangleF(PointF.Empty, size), Coral, 255);
            else if (wash) GlassCallRow.Fill(g, new RectangleF(PointF.Empty, size), Border, 46);
            if (keyed && row.Enabled)
                using (Pen focus = new Pen(GlassLook.Map(Color.FromArgb(94, 240, 246)), Scale))
                    g.DrawRectangle(focus, 2.5f * Scale, 2.5f * Scale, size.Width - 5 * Scale, size.Height - 5 * Scale);
            float y = size.Height / 2f, x = 10 * Scale, right = size.Width - 10 * Scale;
            bool leftTick = ChecksOnLeft((ToolStripDropDownMenu)row.Owner);
            if (row.Checked)
            {
                float tx = leftTick ? x : right - 12 * Scale, ty = y - 6 * Scale;
                PointF[] tick = { new PointF(1, 6.4f), new PointF(2.4f, 5), new PointF(4.8f, 7.4f), new PointF(9.6f, 2.6f), new PointF(11, 4), new PointF(4.8f, 10.2f) };
                for (int i = 0; i < tick.Length; i++) tick[i] = new PointF(tx + tick[i].X * Scale, ty + tick[i].Y * Scale);
                using (Brush ink = new SolidBrush(colour)) g.FillPolygon(ink, tick);
            }
            string text = Lingo.Of(row.Text);
            using (Font font = Look.Mono(12.5f * Scale, FontStyle.Regular, GraphicsUnit.Pixel, text))
                GlassCallRow.Words(g, text, font, colour, x + (leftTick ? 20 * Scale : 0), y);
            if (row.HasDropDownItems)
            {
                float left = right - 6 * Scale;
                float stem = arrowLeft ? right : left, tip = arrowLeft ? left : right;
                using (Brush ink = new SolidBrush(colour))
                    g.FillPolygon(ink, new[] { new PointF(stem, y - 4.5f * Scale), new PointF(stem, y + 4.5f * Scale), new PointF(tip, y) });
            }
            if (row == calls)
            {
                FontFamily face = Look.Face("Capri.Font.Title.ttf");
                using (Font font = face == null ? new Font("Bahnschrift", 9 * Scale, FontStyle.Bold, GraphicsUnit.Pixel) : new Font(face, 9 * Scale, FontStyle.Regular, GraphicsUnit.Pixel))
                    GlassCallRow.Tracked(g, "NEW", font, hot ? Dark : GlassLook.Map(GlassMoves.Cyan), right - 26 * Scale, y, 1.26f * Scale, true);
            }
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            GlassCallRow.Setup(e.Graphics);
            Ground(e.Graphics, e.ToolStrip.Size);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            GlassCallRow.Setup(e.Graphics);
            Rim(e.Graphics, e.ToolStrip.Size);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            GlassCallRow.Setup(e.Graphics);
            ToolStripMenuItem item = (ToolStripMenuItem)e.Item;
            bool left = item.HasDropDownItems && item.DropDown.Visible && item.DropDown.Left < e.ToolStrip.Left;
            bool open = item.HasDropDownItems && item.DropDown.Visible;
            bool keyed = item.Selected && !open && !item.Bounds.Contains(e.ToolStrip.PointToClient(Cursor.Position));
            Row(e.Graphics, item, item.Size, open || item.Pressed, left, item.Selected && !open && !keyed && item.Enabled, keyed);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { Divider(e.Graphics, e.Item.Bounds, e.ToolStrip.Width); }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { }

        internal Bitmap Render(ContextMenuStrip root)
        {
            ToolStripDropDownMenu sub = (ToolStripDropDownMenu)calls.DropDown;
            Size top = MeasureMenu(root), child = MeasureMenu(sub);
            int x = top.Width - Px(8), y = 0;
            foreach (ToolStripItem item in root.Items)
            {
                if (item == calls) break;
                if (item.Available) y += Height(item);
            }
            Bitmap image = new Bitmap(x + child.Width, Math.Max(top.Height, y + child.Height), PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(image))
            {
                GlassCallRow.Setup(g);
                Draw(g, root, top, calls);
                g.TranslateTransform(x, y);
                Draw(g, sub, child, null);
            }
            return image;
        }

        private void Draw(Graphics g, ToolStripDropDownMenu menu, Size size, ToolStripMenuItem hot)
        {
            Ground(g, size);
            int pad = Px(4), y = pad;
            foreach (ToolStripItem item in menu.Items)
            {
                if (!item.Available) continue;
                Rectangle area = new Rectangle(pad, y, size.Width - pad * 2, Height(item));
                GraphicsState saved = g.Save();
                g.TranslateTransform(area.X, area.Y);
                if (item is ToolStripSeparator) Divider(g, area, size.Width);
                else Row(g, (ToolStripMenuItem)item, area.Size, item == hot, false);
                g.Restore(saved);
                y += area.Height;
            }
            Rim(g, size);
        }
    }

    internal sealed class GlassCallEscape : IDisposable
    {
        internal const int Message = 0x802A;
        private delegate IntPtr Key(int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", ExactSpelling = true)] private static extern IntPtr Hook(int id, Key key, IntPtr module, int thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr handle);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr handle, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", ExactSpelling = true)] private static extern IntPtr Module(IntPtr name);
        private readonly IntPtr window;
        private readonly Key key;
        private IntPtr hook;

        internal GlassCallEscape(IntPtr window)
        {
            this.window = window;
            key = Press;
            hook = Hook(13, key, Module(IntPtr.Zero), 0);
        }

        internal bool Listening { get { return hook != IntPtr.Zero; } }

        private IntPtr Press(int code, IntPtr message, IntPtr data)
        {
            long kind = message.ToInt64();
            if (code >= 0 && (kind == 0x0100 || kind == 0x0104) && Marshal.ReadInt32(data) == (int)Keys.Escape)
                Native.PostMessage(window, Message, IntPtr.Zero, IntPtr.Zero);
            return CallNextHookEx(IntPtr.Zero, code, message, data);
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
            GC.KeepAlive(key);
        }
    }

    internal sealed partial class Companion
    {
        private int GlassCallsLive()
        {
            RemoteCall phone = remoteCall;
            return (HoloCompactSelected ? 1 : 0) | (holoWindow != null && holoWindow.FullSize ? 2 : 0) |
                (holoCameraTurn != 0 ? 4 : 0) | (roomHost != null ? 8 : 0) | (phone != null && phone.Any ? 16 : 0);
        }

        private void ToggleGlassRoom()
        {
            RoomHost host = roomHost;
            if (host == null) { OpenRoomWindow(); return; }
            roomHost = null;
            host.Frame = null;
            host.CameraOff = null;
            host.CameraInstall = null;
            host.Dispose();
            if (cameraOutput != null) cameraOutput.Off();
        }

        private void ToggleGlassPhone()
        {
            RemoteCall phone = remoteCall;
            if (phone == null || !phone.Any) { mainframe.OpenGlassRemote(); return; }
            foreach (RemoteWatcher caller in phone.Callers()) phone.End(caller.Device, "ended");
        }
    }

    internal sealed partial class Mainframe
    {
        internal void OpenGlassRemote() { Restore(); OpenRemote(); }
    }

    internal sealed class GlassCallInk : GlassCanvas
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GlassPath, GraphicsPath> paths = new System.Runtime.CompilerServices.ConditionalWeakTable<GlassPath, GraphicsPath>();
        private readonly Graphics graphics;
        private readonly Stack<GraphicsState> states = new Stack<GraphicsState>();
        private readonly Stack<object> layers = new Stack<object>();
        private float opacity = 1;

        internal GlassCallInk(Graphics graphics) { this.graphics = graphics; }

        public override float Width { get { return graphics.VisibleClipBounds.Width; } }
        public override float Height { get { return graphics.VisibleClipBounds.Height; } }
        public override float Scale { get { return 1; } }
        public override void Save() { states.Push(graphics.Save()); }
        public override void Restore() { graphics.Restore(states.Pop()); }
        public override void Translate(float dx, float dy) { graphics.TranslateTransform(dx, dy); }
        public override void ScaleAt(float sx, float sy, float cx, float cy)
        {
            graphics.TranslateTransform(cx, cy);
            graphics.ScaleTransform(sx, sy);
            graphics.TranslateTransform(-cx, -cy);
        }
        public override void PushOpacity(float alpha) { layers.Push(opacity); opacity *= alpha; }
        public override void Pop()
        {
            object layer = layers.Pop();
            if (layer is GraphicsState) graphics.Restore((GraphicsState)layer);
            else opacity = (float)layer;
        }

        private Color Ink(Color c) { return Color.FromArgb((int)Math.Round(opacity * c.A), c); }

        public override void Fill(GlassPath shape, Color c)
        {
            if (opacity == 0) return;
            using (Brush brush = new SolidBrush(Ink(c))) graphics.FillPath(brush, paths.GetValue(shape, PathOf));
        }

        public override void Fill(GlassPath shape, GlassGradient gradient, RectangleF box)
        {
            if (opacity == 0) return;
            GlassStop[] stops = gradient.Stops;
            Color[] colors = new Color[stops.Length + (stops[stops.Length - 1].At < 1 ? 1 : 0)];
            float[] offsets = new float[colors.Length];
            for (int i = 0; i < stops.Length; i++) { colors[i] = Ink(stops[i].Color); offsets[i] = stops[i].At; }
            colors[colors.Length - 1] = Ink(stops[stops.Length - 1].Color);
            offsets[offsets.Length - 1] = 1;
            using (LinearGradientBrush brush = new LinearGradientBrush(box, colors[0], colors[colors.Length - 1], LinearGradientMode.Vertical))
            {
                brush.InterpolationColors = new ColorBlend { Colors = colors, Positions = offsets };
                graphics.FillPath(brush, paths.GetValue(shape, PathOf));
            }
        }

        private static GraphicsPath PathOf(GlassPath shape)
        {
            GraphicsPath path = new GraphicsPath(shape.EvenOdd ? FillMode.Alternate : FillMode.Winding);
            List<float> a = shape.Args;
            PointF at = PointF.Empty, start = at;
            int i = 0;
            foreach (GlassOp op in shape.Ops)
            {
                switch (op)
                {
                    case GlassOp.Move: path.StartFigure(); at = start = new PointF(a[i], a[i + 1]); i += 2; break;
                    case GlassOp.Line: path.AddLine(at, new PointF(a[i], a[i + 1])); at = new PointF(a[i], a[i + 1]); i += 2; break;
                    case GlassOp.Cubic:
                        PointF end = new PointF(a[i + 4], a[i + 5]);
                        path.AddBezier(at, new PointF(a[i], a[i + 1]), new PointF(a[i + 2], a[i + 3]), end);
                        at = end;
                        i += 6;
                        break;
                    case GlassOp.Arc:
                        PointF to = new PointF(a[i + 5], a[i + 6]);
                        Arc(path, at, to, a[i], a[i + 3] != 0, a[i + 4] != 0);
                        at = to;
                        i += 7;
                        break;
                    case GlassOp.Close: path.CloseFigure(); at = start; break;
                    default: throw new NotSupportedException();
                }
            }
            return path;
        }

        private static void Arc(GraphicsPath path, PointF from, PointF to, float radius, bool large, bool sweep)
        {
            if (from == to) return;
            double dx = (from.X - to.X) / 2.0, dy = (from.Y - to.Y) / 2.0, d = Math.Sqrt(dx * dx + dy * dy);
            double r = Math.Max(radius, d), sign = Math.Sqrt(Math.Max(0, r * r - d * d)) / d * (large == sweep ? -1 : 1);
            double x = (from.X + to.X) / 2.0 + dy * sign, y = (from.Y + to.Y) / 2.0 - dx * sign;
            double start = Math.Atan2(from.Y - y, from.X - x) * 180 / Math.PI;
            double turn = Math.Atan2(to.Y - y, to.X - x) * 180 / Math.PI - start;
            if (sweep && turn < 0) turn += 360;
            if (!sweep && turn > 0) turn -= 360;
            path.AddArc((float)(x - r), (float)(y - r), (float)(2 * r), (float)(2 * r), (float)start, (float)turn);
        }

        public override void RotateAt(float degrees, float cx, float cy) { throw new NotSupportedException(); }
        public override void SkewAt(float degreesX, float degreesY, float cx, float cy) { throw new NotSupportedException(); }
        public override void PushClip(RectangleF r) { layers.Push(graphics.Save()); graphics.SetClip(r, CombineMode.Intersect); }
        public override void PushClip(GlassPath shape) { layers.Push(graphics.Save()); graphics.SetClip(paths.GetValue(shape, PathOf), CombineMode.Intersect); }
        public override void Fill(RectangleF r, Color c) { throw new NotSupportedException(); }
        public override void Fill(RectangleF r, GlassGradient g, RectangleF box) { throw new NotSupportedException(); }
        public override void Stroke(GlassPath shape, Color c, float width) { throw new NotSupportedException(); }
        public override void Line(float x1, float y1, float x2, float y2, Color c, float width) { throw new NotSupportedException(); }
        public override void Inset(RectangleF r, Color c, float width) { throw new NotSupportedException(); }
        public override void Blur(GlassPath shape, Color c, float sigma) { throw new NotSupportedException(); }
        public override void Image(GlassImage image, RectangleF dest, RectangleF source, float alpha) { throw new NotSupportedException(); }
        public override void Text(string text, GlassFont font, Color c, RectangleF box, GlassAlign align, int lines, bool ellipsis) { throw new NotSupportedException(); }
        public override SizeF Measure(string text, GlassFont font, float width, int lines) { throw new NotSupportedException(); }
    }
}
