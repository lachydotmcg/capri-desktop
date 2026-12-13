using System;
using System.Drawing;
using System.Windows.Forms;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed class GlassCalls : GlassPage
    {
        internal const int Holocall = 0, FullSize = 1, Camera = 2, Room = 3, Phone = 4;
        internal static readonly string[] Names = { "Holocall", "Full size", "Capri Camera", "Room", "Phone" };
        internal static readonly string[] Icons = { "holo", "full", "camera", "room", "phone" };
        internal static readonly string[] Tips = {
            "Her in a small hologram call window", "Her hologram window, full size", "Her on the Capri Camera webcam in your calls",
            "She comes into your room through your webcam", "Capri Remote: text her, call her, watch your PC"
        };
        private static readonly string[] verbs = { "START HOLOCALL", "GO FULL SIZE", "TURN ON CAPRI CAMERA", "OPEN ROOM", "PAIR A PHONE" };
        private static readonly string[] liveVerbs = { "END HOLOCALL", "END FULL SIZE", "END CAPRI CAMERA", "END ROOM", "OPEN CAPRI REMOTE" };
        private static readonly GlassFont head = new GlassFont(GlassFace.Rajdhani, 700, 22, .08f, 28, true);
        private static readonly GlassFont count = new GlassFont(GlassFace.Rajdhani, 700, 15, 0, 19, true);
        private static readonly GlassFont label = new GlassFont(GlassFace.Rajdhani, 600, 11, .18f, 12.1f, true);
        private static readonly GlassFont small = new GlassFont(GlassFace.Mono, 500, 10.5f, .02f, 14, false);
        private static readonly Color red = Color.FromArgb(255, 95, 88), cyan = Color.FromArgb(94, 240, 246), dim = Color.FromArgb(232, 66, 63), quiet = Color.FromArgb(178, 188, 204);
        private static readonly RectangleF portraitBox = new RectangleF(0, 0, 438, 220);
        private static readonly RectangleF[] slices = { new RectangleF(0, 38, 438, 14), new RectangleF(0, 104, 438, 8), new RectangleF(0, 150, 438, 18) };
        private static readonly float[] sliceShift = { 10, -14, 7 };

        private int live, picked, last = -1;
        private bool callMode, voiceInMic;
        private string note;
        private HoloCallView view;
        private double enterAt = double.NaN, pollUntil = double.NegativeInfinity;
        private float enterDir = 1;
        private GlassAnim anim;

        public override string Title { get { return "CALLS"; } }

        private Pet Capri { get { return Window == null ? null : Window.Capri; } }

        internal static string ButtonText(int mode, bool on) { return on ? liveVerbs[mode] : verbs[mode]; }

        private void Read()
        {
            Pet capri = Capri;
            if (capri == null) { live = 0; view = null; callMode = voiceInMic = false; note = null; return; }
            view = capri.GlassCallView();
            live = capri.GlassCallMask();
            callMode = capri.GlassCallMode;
            voiceInMic = capri.GlassVoiceInMic;
            note = capri.GlassCallNote;
        }

        private void Run(double now)
        {
            MainframeGlass window = Window;
            Pet capri = Capri;
            if (window == null || capri == null) return;
            int mode = picked;
            Dispatcher.UIThread.Post(delegate
            {
                Program.Guard(delegate
                {
                    if (mode == Phone) window.OpenSheet("remote");
                    else capri.GlassCallToggle(mode);
                    window.Changed();
                });
            });
            pollUntil = now + 3000;
            window.Changed();
        }

        private void Flip(GlassUi ui, bool mode)
        {
            Pet capri = Capri;
            if (capri == null || Window == null) return;
            bool before = mode ? callMode : voiceInMic;
            if (mode) capri.GlassToggleCallMode(); else capri.GlassToggleVoiceInMic();
            Read();
            bool after = mode ? callMode : voiceInMic;
            if (after != before) ui.SwitchSound(after);
            pollUntil = GlassClock.Now + 2000;
            Window.Changed();
        }

        private void Start(GlassAnim to, double now, float dir)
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
        }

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
            Run(GlassClock.Now);
            return true;
        }

        public override bool Moving(double now)
        {
            return anim != null && anim.Moving(now) || Window != null && Window.Portrait.Moving(now);
        }

        public override float AmbientFps(double now)
        {
            float fps = Window == null ? 0 : Window.Portrait.AmbientFps(now);
            return Math.Max(fps, live != 0 ? 2 : now < pollUntil ? 8 : 0);
        }

        public override void Draw(GlassUi ui, double now)
        {
            if (Window == null) return;
            Window.BindPortrait();
            anim = ui.Anim;
            if (!double.IsNaN(enterAt)) { Start(ui.Anim, enterAt, enterDir); enterAt = double.NaN; }
            Read();
            Sync(ui, now);
            bool on = (live & (1 << picked)) != 0;
            GlassCapri portrait = Window.Portrait;
            float dir = enterDir;

            ui.BeginRise("calls.in", 0, dir, GlassMoves.RiseX);
            bool calling = (live & (1 << Holocall | 1 << FullSize)) != 0;
            string text = (live & (1 << FullSize)) != 0 ? "FULL SIZE" : calling ? Capri.GlassCallStatus() : (live & (1 << Camera)) != 0 ? "ON CAMERA IN YOUR CALLS" : (live & (1 << Room)) != 0 ? "IN YOUR ROOM" : "IDLE";
            portrait.CallStatus = text;
            portrait.CallStatusLive = text != "IDLE";
            portrait.CallClock = calling ? (TimeSpan?)Capri.GlassCallElapsed : null;
            portrait.Hover(ui.Mouse, portraitBox, now);
            portrait.Draw(ui.G, portraitBox, GlassCapriCrop.Portrait, null, now);
            if (ui.Hit("calls.portrait", portraitBox)) portrait.Click(now);
            Connect(ui, portrait, now);
            portrait.CallStatus = null;
            portrait.CallClock = null;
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
                if (ui.Mode("calls.mode." + i, box, Icons[i], Names[i].ToUpperInvariant(), Tips[i], i == picked, (live & (1 << i)) != 0)) { picked = i; Window.Changed(); }
                if (posed) ui.EndPose();
            }
            ui.EndRise();

            ui.BeginRise("calls.in", 3, dir, GlassMoves.RiseX);
            if (ui.Button("calls.main", new RectangleF(0, 542, 438, 42), ButtonText(picked, on), GlassButton.Cta, "F", on)) Run(now);
            ui.EndRise();

            ui.BeginRise("calls.in", 4, dir, GlassMoves.RiseX);
            ui.G.Text("IN YOUR CALLS", label, dim, 0, 600);
            ui.EndRise();

            ui.BeginRise("calls.in", 5, dir, GlassMoves.RiseX);
            if (ui.Check("calls.callmode", new RectangleF(0, 622.1f, 147, 16), "CALL MODE (BETA)", callMode)) Flip(ui, true);
            if (ui.Check("calls.voice", new RectangleF(171, 622.1f, 181, 16), "HER VOICE IN YOUR MIC", voiceInMic)) Flip(ui, false);
            if (!string.IsNullOrEmpty(note)) ui.G.Text(note, small, quiet, new RectangleF(0, 648, 438, 44), GlassAlign.Left, 3, true);
            ui.EndRise();
        }

        private void Sync(GlassUi ui, double now)
        {
            int fresh = last < 0 ? 0 : live & ~last;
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

        private void Connect(GlassUi ui, GlassCapri portrait, double now)
        {
            if (GlassMotion.Effective != GlassMotionMode.Full) return;
            GlassCanvas g = ui.G;
            for (int i = 0; i < slices.Length; i++)
            {
                float t = ui.Anim.Run("calls.connect", GlassMoves.SliceDelay(i), GlassMoves.SliceMs, now);
                if (t < 0 || t >= 1) continue;
                GlassPose pose = GlassMoves.Slice(t, sliceShift[i]);
                if (pose.Opacity <= 0) continue;
                g.Save();
                g.PushClip(slices[i]);
                g.Translate(pose.X, 0);
                portrait.Draw(g, portraitBox, GlassCapriCrop.Portrait, null, now);
                g.Fill(slices[i], Color.FromArgb((int)Math.Round(GlassMoves.SliceTintAlpha * 255), GlassMoves.Cyan));
                g.Pop();
                g.Restore();
            }
            float flash = ui.Anim.Run("calls.connect", 0, GlassMoves.FlashMs, now);
            if (flash >= 0 && flash < 1)
                g.Fill(portraitBox, Color.FromArgb((int)Math.Round(GlassMoves.Flash(flash) * 255), GlassMoves.Cyan));
            float scan = ui.Anim.Run("calls.connect", 0, GlassMoves.CallScanMs, now);
            if (scan < 0 || scan >= 1) return;
            GlassPose bar = GlassMoves.CallScan(scan);
            if (bar.Opacity <= 0) return;
            RectangleF line = new RectangleF(0, bar.Y, 438, GlassMoves.CallScanHeight);
            g.Blur(GlassPath.Rect(line), Color.FromArgb((int)Math.Round(bar.Opacity * 255), GlassMoves.Cyan), GlassMoves.CallScanGlow / 2);
            g.Fill(line, Color.FromArgb((int)Math.Round(bar.Opacity * 255), GlassMoves.Cyan));
        }
    }
}
