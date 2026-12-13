using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class GlassCallsState
    {
        internal int Live;
        internal bool CallMode, VoiceInMic;
        internal HoloView View;
    }

    internal sealed class GlassCalls : GlassPage
    {
        internal static readonly string[] Names = { "Holocall", "Full size", "Capri Camera", "Room", "Phone" };
        internal static readonly string[] Icons = { "holo", "full", "camera", "room", "phone" };
        internal static readonly string[] Tips = {
            "Her in a small hologram call window", "Her hologram window, full size", "Her on the Capri Camera webcam in your calls",
            "She comes into your room through your webcam", "Capri Remote: text her, call her, watch your PC"
        };
        private static readonly HoloView idle = new HoloView();
        private static readonly GlassFont head = new GlassFont(GlassFace.Rajdhani, 700, 22, .08f, 28, true);
        private static readonly GlassFont count = new GlassFont(GlassFace.Rajdhani, 700, 15, 0, 19, true);
        private static readonly GlassFont label = new GlassFont(GlassFace.Rajdhani, 600, 11, .18f, 12.1f, true);
        private static readonly Color red = Color.FromArgb(255, 95, 88), cyan = Color.FromArgb(94, 240, 246), dim = Color.FromArgb(232, 66, 63);
        private static readonly RectangleF portraitBox = new RectangleF(0, 0, 438, 220);
        private static readonly RectangleF[] slices = { new RectangleF(0, 38, 438, 14), new RectangleF(0, 104, 438, 8), new RectangleF(0, 150, 438, 18) };
        private static readonly float[] sliceShift = { 10, -14, 7 };

        private readonly GlassCallsState state = new GlassCallsState();
        private readonly Action<GlassCallsState> fill;
        private readonly Action poke;
        private Action<int> toggle;
        private Action flipCallMode, flipVoice;
        private GlassCapri own;
        private GlassAnim anim;
        private int picked, last = -1;
        private double enterAt = double.NaN, pollUntil = double.NegativeInfinity;
        private readonly GlassCallsState peek = new GlassCallsState();
        private float enterDir = 1;

        public GlassCalls()
        {
            fill = Read;
            poke = Changed;
            toggle = Press;
            flipCallMode = delegate { Companion capri = Capri; if (capri != null) capri.PressCallMode(); };
            flipVoice = delegate { Companion capri = Capri; if (capri != null) capri.ToggleVoiceInMic(); };
        }

        internal GlassCalls(Action<GlassCallsState> fill, Action<int> toggle, Action flipCallMode, Action flipVoice, GlassCapri portrait)
        {
            this.fill = fill;
            poke = Changed;
            this.toggle = toggle;
            this.flipCallMode = flipCallMode;
            this.flipVoice = flipVoice;
            own = portrait;
        }

        public override string Title { get { return "CALLS"; } }

        private Companion Capri { get { return Window == null ? null : Window.Capri; } }

        private GlassCapri Portrait { get { return Window != null ? Window.Portrait : own; } }

        private void Read(GlassCallsState into)
        {
            Companion capri = Capri;
            if (capri == null) return;
            into.Live = capri.GlassCallMask();
            into.CallMode = capri.CallModeOn;
            into.VoiceInMic = capri.VoiceInMic;
            into.View = capri.GlassCallView();
        }

        private void Press(int mode)
        {
            Companion capri = Capri;
            if (capri != null) capri.GlassCallToggle(mode);
        }

        internal bool TalkChanged()
        {
            GlassCapri portrait = Portrait;
            if (portrait == null) return false;
            fill(peek);
            return portrait.WouldTalk(peek.View ?? idle) != portrait.Talks;
        }

        private void Changed()
        {
            if (Window != null) Window.Changed();
        }

        internal int Picked { get { return picked; } }

        private static readonly string[] Verbs = { "START HOLOCALL", "GO FULL SIZE", "TURN ON CAPRI CAMERA", "OPEN ROOM", "PAIR A PHONE" };

        internal static string ButtonText(int mode, bool live)
        {
            return live ? "END " + Names[mode].ToUpperInvariant() : Verbs[mode];
        }

        internal void Pick(int mode)
        {
            if (mode >= 0 && mode < Names.Length) picked = mode;
        }

        internal bool Run(double now)
        {
            toggle(picked);
            pollUntil = now + 3000;
            if (Window != null) Window.Changed();
            return true;
        }

        internal void Flip(bool callMode, double now)
        {
            if (callMode) flipCallMode(); else flipVoice();
            pollUntil = now + 2000;
            if (Window != null) Window.Changed();
        }

        private void Flip(GlassUi ui, bool callMode, double now)
        {
            bool before = callMode ? state.CallMode : state.VoiceInMic;
            Flip(callMode, now);
            fill(state);
            bool on = callMode ? state.CallMode : state.VoiceInMic;
            if (on != before) ui.SwitchSound(on);
        }

        internal void Start(GlassAnim to, double now, float dir)
        {
            anim = to;
            to.Play("calls.in", now);
            for (int i = 0; i < Names.Length; i++) to.Play("calls.in.r" + i, now);
            enterDir = dir;
        }

        public override void Entered(int dir, double now)
        {
            enterAt = now;
            enterDir = dir == 0 ? 1 : dir;
            pollUntil = now + 1500;
            Mainframe.GlassChanged -= poke;
            Mainframe.GlassChanged += poke;
        }

        public override void Left() { Mainframe.GlassChanged -= poke; }

        public override bool Key(Keys key)
        {
            int at = key >= Keys.D1 && key <= Keys.D5 ? key - Keys.D1 : key >= Keys.NumPad1 && key <= Keys.NumPad5 ? key - Keys.NumPad1 : -1;
            if (at < 0) return false;
            picked = at;
            if (Window != null) Window.Changed();
            return true;
        }

        public override bool Main()
        {
            return Run(GlassCallRow.Now);
        }

        public override bool Moving(double now)
        {
            return anim != null && anim.Moving(now);
        }

        public override double WakeAt(double now)
        {
            GlassCapri portrait = Portrait;
            return portrait == null ? double.PositiveInfinity : portrait.WakeAt(now);
        }

        public override float AmbientFps(double now)
        {
            GlassCapri portrait = Portrait;
            float fps = portrait == null ? 0 : portrait.AmbientFps(now);
            bool calling = state.View != null && state.View.InCall;
            return Math.Max(fps, calling ? 1 : now < pollUntil ? 8 : 0);
        }

        public override void Draw(GlassUi ui, double now)
        {
            anim = ui.Anim;
            if (!double.IsNaN(enterAt)) { Start(ui.Anim, enterAt, enterDir); enterAt = double.NaN; }
            fill(state);
            Sync(ui, now);
            bool live = (state.Live & (1 << picked)) != 0;
            HoloView view = state.View ?? idle;
            GlassCapri portrait = Portrait;
            float dir = enterDir;

            ui.BeginRise("calls.in", 0, dir, GlassMoves.RiseX);
            if (portrait != null)
            {
                string callName = string.IsNullOrEmpty(view.CallName) ? "" : " · " + view.CallName.ToUpperInvariant();
                string text = (state.Live & 2) != 0 ? "FULL SIZE" + callName : (state.Live & 1) != 0 ? HoloInk.StatusOf(view) + callName : (state.Live & 4) != 0 ? "ON CAMERA IN YOUR CALLS" : (state.Live & 8) != 0 ? "IN YOUR ROOM" : "IDLE";
                portrait.CallStatus = text;
                portrait.CallStatusLive = text != "IDLE";
                portrait.Hover(ui.Mouse, portraitBox, now);
                portrait.Draw(ui.G, portraitBox, GlassCapriCrop.Portrait, view, now);
                if (ui.Hit("calls.portrait", portraitBox)) portrait.Click(now);
                Connect(ui, portrait, view, now);
            }
            ui.EndRise();

            ui.BeginRise("calls.in", 1, dir, GlassMoves.RiseX);
            ui.G.Text("CALL HER", head, red, 0, 235);
            ui.G.Text("[" + Names.Length + "]", count, cyan, 107, 239.5f);
            ui.EndRise();

            ui.BeginRise("calls.in", 2, dir, GlassMoves.RiseX);
            for (int i = 0; i < Names.Length; i++)
            {
                RectangleF box = new RectangleF(0, 274 + i * 52, 438, 46);
                float r = GlassUi.Full ? ui.Anim.Run("calls.in.r" + i, GlassMoves.RowDelay(i, ui.Booting), GlassMoves.UpMs, now) : 1;
                bool posed = r >= 0 && r < 1;
                if (posed) ui.BeginPose(GlassMoves.Up(r), box);
                if (ui.Mode("calls.mode." + i, box, Icons[i], Names[i].ToUpperInvariant(), Tips[i], i == picked, (state.Live & (1 << i)) != 0)) { picked = i; if (Window != null) Window.Changed(); }
                if (posed) ui.EndPose();
            }
            ui.EndRise();

            ui.BeginRise("calls.in", 3, dir, GlassMoves.RiseX);
            if (ui.Button("calls.main", new RectangleF(0, 542, 438, 42), ButtonText(picked, live), GlassButton.Cta, "F", live)) Run(now);
            ui.EndRise();

            ui.BeginRise("calls.in", 4, dir, GlassMoves.RiseX);
            ui.G.Text("IN YOUR CALLS", label, dim, 0, 600);
            ui.EndRise();

            ui.BeginRise("calls.in", 5, dir, GlassMoves.RiseX);
            if (ui.Check("calls.callmode", new RectangleF(0, 622.1f, 147, 16), "CALL MODE (BETA)", state.CallMode)) Flip(ui, true, now);
            if (ui.Check("calls.voice", new RectangleF(171, 622.1f, 181, 16), "HER VOICE IN YOUR MIC", state.VoiceInMic)) Flip(ui, false, now);
            ui.EndRise();
        }

        private void Sync(GlassUi ui, double now)
        {
            int live = state.Live, fresh = last < 0 ? 0 : live & ~last;
            if (fresh != 0)
            {
                ui.Anim.Play("calls.connect", now);
                picked = Lowest(fresh);
            }
            else if (last < 0 && live != 0 && (live & (1 << picked)) == 0) picked = Lowest(live);
            last = live;
        }

        private static int Lowest(int mask)
        {
            for (int i = 0; i < Names.Length; i++) if ((mask & (1 << i)) != 0) return i;
            return 0;
        }

        internal static void PlayConnect(GlassAnim to, double now) { to.Play("calls.connect", now); }

        private void Connect(GlassUi ui, GlassCapri portrait, HoloView view, double now)
        {
            GlassMotionMode mode = GlassMotion.Effective;
            if (mode == GlassMotionMode.Off) return;
            GlassCanvas g = ui.G;
            if (mode == GlassMotionMode.Full)
            {
                for (int i = 0; i < slices.Length; i++)
                {
                    float t = ui.Anim.Run("calls.connect", GlassMoves.SliceDelay(i), GlassMoves.SliceMs, now);
                    if (t < 0 || t >= 1) continue;
                    GlassPose pose = GlassMoves.Slice(t, sliceShift[i]);
                    if (pose.Opacity <= 0) continue;
                    g.Save();
                    g.PushClip(slices[i]);
                    g.Translate(pose.X, 0);
                    portrait.Draw(g, portraitBox, GlassCapriCrop.Portrait, view, now);
                    g.Fill(slices[i], Color.FromArgb((int)Math.Round(GlassMoves.SliceTintAlpha * 255), GlassMoves.Cyan));
                    g.Pop();
                    g.Restore();
                }
            }
            if (mode != GlassMotionMode.Full) return;
            float flash = ui.Anim.Run("calls.connect", 0, GlassMoves.FlashMs, now);
            if (flash >= 0 && flash < 1)
                g.Fill(portraitBox, Color.FromArgb((int)Math.Round(GlassMoves.Flash(flash) * 255), GlassMoves.Cyan));
            float scan = ui.Anim.Run("calls.connect", 0, GlassMoves.CallScanMs, now);
            if (scan < 0 || scan >= 1) return;
            GlassPose bar = GlassMoves.CallScan(scan);
            if (bar.Opacity <= 0) return;
            RectangleF line = new RectangleF(0, bar.Y, 438, GlassMoves.CallScanHeight);
            GlassPath glow = GlassPath.Rect(line);
            g.Blur(glow, Color.FromArgb((int)Math.Round(bar.Opacity * 255), GlassMoves.Cyan), GlassMoves.CallScanGlow / 2);
            g.Fill(line, Color.FromArgb((int)Math.Round(bar.Opacity * 255), GlassMoves.Cyan));
        }

        internal static IGlassScene Shot(string name)
        {
            if (name == "calls") return new GlassCallsScene(false);
            if (name == "calls-live") return new GlassCallsScene(true);
            return null;
        }

        internal static void Smoke(List<string> checks)
        {
            GlassCallsState canned = new GlassCallsState();
            List<int> started = new List<int>();
            int callModes = 0, voices = 0;
            GlassCalls page = new GlassCalls(delegate(GlassCallsState into) { into.Live = canned.Live; into.CallMode = canned.CallMode; into.VoiceInMic = canned.VoiceInMic; into.View = canned.View; },
                delegate(int mode) { started.Add(mode); }, delegate { callModes++; }, delegate { voices++; }, null);
            if (page.Title != "CALLS" || page.Picked != 0) throw new Exception("The Calls page did not start on Holocall.");
            string[] words = { "START HOLOCALL", "GO FULL SIZE", "TURN ON CAPRI CAMERA", "OPEN ROOM", "PAIR A PHONE" };
            for (int i = 0; i < words.Length; i++)
            {
                page.Pick(i);
                if (page.Picked != i || ButtonText(i, false) != words[i] || ButtonText(i, true) != "END " + Names[i].ToUpperInvariant())
                    throw new Exception("Picking call mode " + i + " did not change the main button's words.");
            }
            page.Pick(9);
            if (page.Picked != 4) throw new Exception("A call mode that does not exist was picked.");
            page.Pick(3);
            page.Run(0);
            page.Pick(0);
            page.Run(0);
            if (started.Count != 2 || started[0] != 3 || started[1] != 0) throw new Exception("START and END did not go to the picked call mode.");
            page.Flip(true, 0);
            page.Flip(false, 0);
            page.Flip(false, 0);
            if (callModes != 1 || voices != 2) throw new Exception("The call checkboxes did not drive their settings.");
            if (!page.Key(Keys.D4) || page.Picked != 3 || page.Key(Keys.A)) throw new Exception("The number keys did not pick call modes.");
            if (Names.Length != 5 || Icons.Length != 5 || Tips.Length != 5) throw new Exception("The Calls page lost a call mode.");
            GlassAnim moves = new GlassAnim();
            page.Start(moves, 0, 1);
            PlayConnect(moves, 0);
            if (page.Moving(1000000)) throw new Exception("The Calls page kept moving after its scan in.");
            checks.Add("PASS Glass Calls page: five modes, START and END words, the checkboxes, the number keys, and it stops moving after its scan in");
        }
    }

    internal sealed class GlassCallsScene : IGlassScene, IDisposable
    {
        private readonly bool live;
        private readonly GlassAnim anim = new GlassAnim();
        private GlassCapri capri;
        private GlassCalls page;
        private GlassUi ui;
        private double started = double.NaN;

        internal GlassCallsScene(bool live) { this.live = live; }

        public SizeF Size { get { return GlassUi.Page; } }

        public bool Moving(double now) { return anim.Moving(now); }

        public void Draw(GlassCanvas g, double now)
        {
            if (page == null)
            {
                capri = new GlassCapri(new HoloArt(typeof(GlassCapri).Assembly, false));
                bool on = live;
                page = new GlassCalls(delegate(GlassCallsState into)
                {
                    into.Live = on ? 1 : 0;
                    into.CallMode = on;
                    into.VoiceInMic = false;
                    into.View = on ? new HoloView { InCall = true, CanTalk = true, TalkOn = true, CanMute = true, CanEnd = true, CallName = "Squad VC", Elapsed = TimeSpan.FromSeconds(267) } : null;
                }, delegate { }, delegate { }, delegate { }, capri);
                ui = new GlassUi { Anim = anim, Mouse = new PointF(-100, -100) };
                if (live) GlassCalls.PlayConnect(anim, 0);
            }
            ui.G = g;
            ui.Now = now;
            g.Fill(new RectangleF(0, 0, GlassUi.Page.Width, GlassUi.Page.Height), Color.FromArgb(11, 10, 17));
            ui.Begin(g, ui.Anim, now);
            page.Draw(ui, now);
            ui.End();
        }

        public void Dispose() { if (capri != null) capri.Dispose(); }
    }

    internal sealed partial class Companion
    {
        internal int GlassCallMask() { return GlassCallsLive(); }

        internal HoloView GlassCallView() { return holoWindow == null ? null : ReadHoloView(); }

        internal void GlassCallToggle(int mode)
        {
            switch (mode)
            {
                case 0:
                    if (HoloCompactSelected) LeaveHolo();
                    else ShowHolo(false, holoWindow == null ? ActiveHoloCall() : holoCallSource, false);
                    break;
                case 1: ToggleHoloFullSize(); break;
                case 2: ToggleHoloCamera(); break;
                case 3: ToggleGlassRoom(); break;
                case 4: ToggleGlassPhone(); break;
            }
        }
    }
}
