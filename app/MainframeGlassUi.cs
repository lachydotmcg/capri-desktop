using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal enum GlassButton { K, KSmall, KGhost, KRed, Ob, ObSmall, Link, Cta, CtaSmall }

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
        public virtual void Smoke(List<string> checks) { }
    }

    internal sealed class GlassEmptyPage : GlassPage
    {
        private readonly string title;
        internal GlassEmptyPage(string title) { this.title = title; }
        public override string Title { get { return title; } }
        public override void Draw(GlassUi ui, double now) { }
    }

    internal sealed class GlassUi
    {
        internal static readonly SizeF Page = new SizeF(438, 704);

        internal static readonly Color Ink = Color.FromArgb(255, 138, 132);
        internal static readonly Color Red = Color.FromArgb(255, 95, 88);
        internal static readonly Color Cyan = Color.FromArgb(94, 240, 246);
        internal static readonly Color White = Color.FromArgb(242, 236, 238);
        internal static readonly Color Dim = Color.FromArgb(150, 255, 138, 132);
        internal static readonly Color Panel = Color.FromArgb(199, 52, 30, 36);

        internal GlassCanvas G;
        internal GlassAnim Anim;
        internal double Now;
        internal PointF Mouse;
        internal bool Down, Pressed, Released, DoubleClick;
        internal float Wheel;
        internal Keys KeyDown;
        internal string Typed;
        internal string Hot, Active, Focus;
        internal bool KeyboardUsed;
        internal Cursor WantCursor;
        internal MainframeGlass Window;

        internal static GlassFont Font(GlassText kind) { throw new NotImplementedException(); }
        internal void Label(string text, GlassText kind, Color colour, RectangleF box, GlassAlign align) { throw new NotImplementedException(); }
        internal void Label(string text, GlassText kind, Color colour, float x, float y) { throw new NotImplementedException(); }

        internal bool Hit(string id, RectangleF box) { throw new NotImplementedException(); }
        internal bool IsHot(string id) { return id != null && id == Hot; }
        internal bool IsDown(string id) { return id != null && id == Active; }
        internal float HoverT(string id, float ms) { throw new NotImplementedException(); }
        internal float PressT(string id) { throw new NotImplementedException(); }
        internal void FocusRing(string id, RectangleF box) { throw new NotImplementedException(); }

        internal bool Button(string id, RectangleF box, string text, GlassButton style) { throw new NotImplementedException(); }
        internal bool Button(string id, RectangleF box, string text, GlassButton style, string keyCap, bool lit) { throw new NotImplementedException(); }
        internal bool KeyCap(string id, RectangleF box, string cap) { throw new NotImplementedException(); }
        internal bool Tab(string id, RectangleF box, string icon, string text, bool on) { throw new NotImplementedException(); }
        internal bool Chip(string id, RectangleF box, string icon, string text, int count, bool on) { throw new NotImplementedException(); }
        internal void ChipRing(string group, RectangleF target) { throw new NotImplementedException(); }
        internal bool Tile(string id, RectangleF box, string icon, GlassHue hue, string tag, string name, bool picked) { throw new NotImplementedException(); }
        internal int Dropdown(string id, RectangleF box, string label, string[] options, int index) { throw new NotImplementedException(); }
        internal bool Mode(string id, RectangleF box, string icon, string name, string about, bool picked, bool on) { throw new NotImplementedException(); }
        internal bool MenuRow(string id, RectangleF box, string icon, string name, string value, bool on) { throw new NotImplementedException(); }
        internal bool BrainCard(string id, RectangleF box, string name, string about, string tag, bool picked) { throw new NotImplementedException(); }
        internal bool Check(string id, RectangleF box, string text, bool on) { throw new NotImplementedException(); }
        internal bool Switch(string id, RectangleF box, bool on) { throw new NotImplementedException(); }
        internal int Picker(string id, RectangleF box, string value) { throw new NotImplementedException(); }
        internal int Slider(string id, RectangleF box, float fraction, string value) { throw new NotImplementedException(); }
        internal bool SettingRow(string id, RectangleF box, string label, string hint, bool focused, bool dimmed) { throw new NotImplementedException(); }
        internal bool SectionTile(string id, RectangleF box, string icon, GlassHue hue, string name, int rows, bool advanced, bool dimmed) { throw new NotImplementedException(); }
        internal bool Setup(string id, RectangleF box, string title, string summary) { throw new NotImplementedException(); }
        internal string Field(string id, RectangleF box, string text, string placeholder, bool search, out bool submitted) { throw new NotImplementedException(); }
        internal void Card(RectangleF box) { throw new NotImplementedException(); }
        internal void Pic(RectangleF box, string tag) { throw new NotImplementedException(); }
        internal void Mini(RectangleF box, float her, float rest, Color colour) { throw new NotImplementedException(); }

        internal float BeginScroll(string id, RectangleF box, float contentHeight) { throw new NotImplementedException(); }
        internal void EndScroll() { throw new NotImplementedException(); }
        internal void ScrollTo(string id, float y) { throw new NotImplementedException(); }

        internal void BeginRise(string key, int index, float dir, float px) { throw new NotImplementedException(); }
        internal void EndRise() { throw new NotImplementedException(); }
        internal bool Rising(string key) { throw new NotImplementedException(); }
    }
}
