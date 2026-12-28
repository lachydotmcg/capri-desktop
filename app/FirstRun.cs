using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    // Her first launch on a new install (Lachy, 12 Nov): she glitches in, says hi and a small card in the Mainframe's look
    // opens beside her. It picks a brain (her own on this PC is the default, a free key or their plan is one click away), sets
    // how she sounds and her mic, then the EXTRAS. Every screen can be skipped, and so can the whole card: she just stands there
    // ready, or the Mainframe opens if she still has no brain. Her own brain is a 3 GB download, so it starts the moment they
    // press Next and the voice and EXTRAS screens run while it comes down, with its progress on the card. Her first real reply
    // comes when it's in, wherever they are by then.
    internal static class FirstRun
    {
        internal const int None = 0, Pick = 1, Key = 2, Online = 3, Voice = 4, Extras = 5, Plan = 6, Wait = 7, Alone = 8, Me = 9, Job = 10, Get = 11, Ears = 12, DiscordStep = 13, Holo = 14, Lite = 15, Done = 16;
        internal const int Free = 0, Local = 1, Own = 2, NoAi = 3, Luna = 4;
        internal const int NoBrain = 0, Coming = 1, Connecting = 2, Ready = 3, Stopped = 4;

        internal const string Hello = "Hey, choom. I'm Capri, an AI who lives on your PC. Pick my brain; Free GPT-6 Luna works right away.";
        internal const string GoogleLine = "Sign in, press Create API key and copy it. Then press Paste and I'll connect.";
        internal const string KeyLine = "Sign in, make a key and copy it. Then press Paste and I'll connect.";
        internal const string PlanLine = "Got a Claude or ChatGPT plan, or a key of your own? Pick it and I'll plug in.";
        internal const string WhileLine = "My brain's on its way. While it comes down, make me yours.";
        internal const string VoiceLine = "This is my free voice. Press Test, say something, and I'll show you I can hear you.";
        internal const string NoVoiceLine = "Press Test and say something, so I know I can hear you.";
        internal const string ExtrasLine = "These cost a little or use your mic, so they're your pick.";
        internal const string ExtrasMeetLine = "These cost a little or use your mic, so they're your pick. Then give me my first job.";
        internal const string WaitLine = "Almost there. I'll say hi the second my brain's in.";
        internal const string BackLine = "Welcome back, choom. Let's finish setting me up.";
        internal const string AloneLine = "Got it, just me. Right-click me any time for the Mainframe.";
        internal static readonly string[] Lines = { Hello, GoogleLine, KeyLine, PlanLine, WhileLine, VoiceLine, NoVoiceLine, ExtrasLine, ExtrasMeetLine, WaitLine, BackLine, AloneLine, Onboarding.MeLine, Onboarding.JobLine, Onboarding.JobWaitLine, Onboarding.JobQueuedLine };

        // The free key pages, Google AI Studio first: any Google account works and it doesn't ask for a phone.
        internal static readonly string[] Providers = { "Google AI Studio", "NVIDIA", "OpenRouter" };
        internal static readonly string[] ProviderNotes =
        {
            "Any Google account works. I opened the page in your browser.",
            "It may ask for a phone number. I opened the page in your browser.",
            "Pick a free model. I opened the page in your browser."
        };
        internal static readonly string[] MakeSteps = { "Press Create API key", "Press Generate API Key", "Press Create Key" };
        internal const string Faster = "Don't want to wait? A free key gets me talking in about a minute.";
        internal const string Heard = "Mic test finished. Sound is reaching Capri.";
    }

    internal sealed partial class Mainframe
    {
        internal FirstRunCard NewFirstRun(float scale)
        {
            return new FirstRunCard(this, scale);
        }

        internal sealed class FirstRunCard : GlassWindow
        {
            internal readonly FirstRunView View;
            private readonly Mainframe owner;
            private readonly Companion capri;
            private readonly System.Windows.Forms.Timer pulse = new System.Windows.Forms.Timer();
            private bool placing, moved;
            private Rectangle placedBy;

            internal FirstRunCard(Mainframe owner, float scale) : this(owner, scale, new FirstRunView(owner)) { }

            private FirstRunCard(Mainframe owner, float scale, FirstRunView view) : base(view)
            {
                this.owner = owner;
                capri = owner.capri;
                View = view;
                Text = "Capri";
                Icon = owner.Icon;
                ShowInTaskbar = true;
                TopMost = true;
                StartPosition = FormStartPosition.Manual;
                KeyPreview = true;
                if (scale > 0) Zoom = scale;
                Shape(FirstRunView.SpineShape, view.PanelShape);
                Backdrop(view.FrostShape, Color.FromArgb(60, 52, 30, 36));
                view.Waking = delegate { if (!IsDisposed) Redraw(); };
                view.Shutting = delegate { if (!IsDisposed) Close(); };
                view.Minimising = delegate { WindowState = FormWindowState.Minimized; };
                view.Placing = delegate { Place(); };
                view.CursorWanted = delegate(Cursor wanted) { Cursor = wanted ?? Cursors.Default; };
                pulse.Interval = 80;
                pulse.Tick += delegate { view.Pulse(); if (!view.Finished) { if (!moved && capri.Bounds != placedBy) Place(); Redraw(); } };
            }

            internal float Unit { get { return Width / 520f; } }

            internal bool Finished { get { return View.Finished; } }

            internal int Picked { get { return View.Picked; } set { View.Picked = value; } }

            internal void Begin(int screen, int pick, bool resumed)
            {
                View.Picked = pick;
                View.Go(screen);
                if (resumed) capri.FirstRunSay(FirstRun.BackLine);
                pulse.Start();
            }

            internal void Resume(int screen) { View.Resume(screen); }

            internal void BrainOnline() { View.BrainOnline(); }

            internal void KeyProblem(string text) { View.KeyProblem(text); }

            internal void Redo() { View.Redraw(); }

            internal void Place()
            {
                Rectangle her = capri.Bounds;
                placedBy = her;
                Rectangle area = System.Windows.Forms.Screen.FromRectangle(moved ? Bounds : her).WorkingArea;
                placing = true;
                try
                {
                    if (moved) { Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, Left)), Math.Max(area.Top, Math.Min(area.Bottom - Height, Top))); return; }
                    int bubbleLeft, bubbleRight;
                    capri.BubbleSpan(area, out bubbleLeft, out bubbleRight);
                    Location = Beside(her, bubbleLeft, bubbleRight, area, Size, Unit);
                }
                finally { placing = false; }
            }

            internal static Point Beside(Rectangle her, int bubbleLeft, int bubbleRight, Rectangle area, Size card, float unit)
            {
                int left, right;
                Sides(her, bubbleLeft, bubbleRight, card.Width, unit, out left, out right);
                int x = left >= area.Left ? left : right + card.Width <= area.Right ? right : area.Left - left < right + card.Width - area.Right ? area.Left : area.Right - card.Width;
                int y = her.Top + her.Height / 2 - card.Height / 2;
                return new Point(Math.Max(area.Left, Math.Min(area.Right - card.Width, x)), Math.Max(area.Top, Math.Min(area.Bottom - card.Height, y)));
            }

            private static void Sides(Rectangle her, int bubbleLeft, int bubbleRight, int wide, float unit, out int left, out int right)
            {
                int middle = her.Left + her.Width / 2, reach = (int)(her.Width * 0.22f) + (int)Math.Round(28 * unit), gap = (int)Math.Round(10 * unit);
                left = Math.Min(middle - reach, bubbleLeft - gap) - wide;
                right = Math.Max(middle + reach, bubbleRight + gap);
            }

            internal static int Nudge(Rectangle her, int bubbleLeft, int bubbleRight, Rectangle area, int wide, float unit)
            {
                int left, right;
                Sides(her, bubbleLeft, bubbleRight, wide, unit, out left, out right);
                if (left >= area.Left || right + wide <= area.Right) return 0;
                int toRight = area.Left - left, toLeft = right + wide - area.Right;
                return toRight < toLeft ? toRight : -toLeft;
            }

            protected override int HitTest(PointF point) { return View.Dragging(point) ? 2 : 1; }

            protected override GlassUi TouchUi { get { return View.Ui; } }

            protected override void OnLocationChanged(EventArgs e)
            {
                base.OnLocationChanged(e);
                if (!placing && Visible) moved = true;
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                View.Mouse = ToScene(e.Location);
                Redraw();
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                View.Mouse = ToScene(e.Location);
                View.Down = true;
                View.Pressed = true;
                Redraw();
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (e.Button != MouseButtons.Left) return;
                View.Mouse = ToScene(e.Location);
                View.Down = false;
                View.Released = true;
                Redraw();
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                View.Mouse = new PointF(-1000, -1000);
                Redraw();
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                View.Wheel += e.Delta / 120f;
                Redraw();
            }

            protected override void OnKeyPress(KeyPressEventArgs e)
            {
                base.OnKeyPress(e);
                if (View.Ui.EditingText && !char.IsControl(e.KeyChar))
                {
                    GlassKeyEvent ev = new GlassKeyEvent();
                    ev.IsChar = true;
                    ev.Char = e.KeyChar;
                    View.Ui.Events.Add(ev);
                    e.Handled = true;
                    Redraw();
                }
            }

            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                Keys code = keyData & Keys.KeyCode;
                bool ctrl = (keyData & Keys.Control) != 0, shift = (keyData & Keys.Shift) != 0, alt = (keyData & Keys.Alt) != 0;
                if (alt || code == Keys.ControlKey || code == Keys.ShiftKey || code == Keys.Menu) return base.ProcessCmdKey(ref msg, keyData);
                if (code == Keys.Escape)
                {
                    if ((msg.LParam.ToInt64() & 0x40000000) != 0) return true;
                    if (View.Ui.Escape()) { Redraw(); return true; }
                    View.Escape();
                    return true;
                }
                if (code == Keys.Tab) { View.Ui.Move(shift ? -1 : 1); Redraw(); return true; }
                bool edit = code == Keys.Left || code == Keys.Right || code == Keys.Home || code == Keys.End || code == Keys.Back || code == Keys.Delete || code == Keys.Enter
                    || (ctrl && (code == Keys.A || code == Keys.C || code == Keys.X || code == Keys.V));
                if (View.Ui.EditingText && !edit) return base.ProcessCmdKey(ref msg, keyData);
                if (edit || code == Keys.Up || code == Keys.Down || code == Keys.Space)
                {
                    GlassKeyEvent ev = new GlassKeyEvent();
                    ev.Key = keyData;
                    View.Ui.Events.Add(ev);
                    View.Ui.KeyDown = keyData;
                    Redraw();
                    return true;
                }
                return base.ProcessCmdKey(ref msg, keyData);
            }

            protected override void OnFormClosing(FormClosingEventArgs e)
            {
                if (e.CloseReason == CloseReason.UserClosing && !View.Finished) View.SkipAll();
                base.OnFormClosing(e);
            }

            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                pulse.Stop();
                View.Close();
                capri.FirstRunGone(this);
                base.OnFormClosed(e);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) pulse.Dispose();
                base.Dispose(disposing);
            }
        }

        internal sealed class FirstRunView : IGlassScene
        {
            private readonly Mainframe owner;
            private readonly Companion capri;
            internal readonly GlassUi Ui = new GlassUi();
            internal readonly GlassAnim Anim = new GlassAnim();
            internal PointF Mouse = new PointF(-1000, -1000);
            internal bool Down, Pressed, Released, Settled, Shut;
            internal float Wheel;
            internal Action Waking, Shutting, Minimising, Placing;
            internal Action<Cursor> CursorWanted;
            internal int Screen = FirstRun.None;
            internal int Picked = FirstRun.Luna;
            internal int Brain = FirstRun.NoBrain;
            internal int Provider;
            internal bool ExtrasSeen, BrainSkipped, Finished;
            internal int JobPicked;
            internal string Queued, Line, Told, Typed = "", Named = "", OwnJob = "";
            private int returnTo = FirstRun.Me;
            private string checking, problem;
            private bool waitingOllama, pendingLocal, wasTesting, quiet, langOpen, heyHeard, discordIn = true;
            private int shownBrain, heyAt, tick, playSeq, lastScreen = -1;
            private float dir = 1;
            private double opened = double.NaN;
            private bool playPending = true;
            private string playKey = "fr.p0";
            private readonly float[] levels = new float[24];
            private FirstJob[] offered;
            private readonly float[] heights = new float[20];
            private UseView use;
            private readonly SystemUse liteUse = new SystemUse();
            private bool sampling;
            private double sampledAt = -100000;
            private DiscordCompanion.View bot = new DiscordCompanion.View { Status = "" };
            private string token = "";
            private readonly List<string> trail = new List<string>();
            private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

            internal FirstRunView(Mainframe owner)
            {
                this.owner = owner;
                capri = owner == null ? null : owner.capri;
                discordIn = owner == null || DiscordCompanion.Included;
            }

            public SizeF Size { get { return new SizeF(520, 860); } }

            internal string Trail { get { return string.Join(" | ", trail.ToArray()); } }

            internal static GlassPath SpineShape { get { return GlassPath.Poly(0, 10, 10, 0, 30, 0, 30, 860, 0, 860); } }

            private static GlassPath Panel(float k) { return GlassPath.Poly(36, 0, 498, 0, 520, 22 * k, 520, 336 * k, 512, 344 * k, 512, 840 * k, 492, 860 * k, 36, 860 * k); }

            internal GlassPath PanelShape { get { return Panel(1); } }

            internal GlassPath FrostShape { get { return GlassPath.Poly(36, 0, 498, 0, 512, 12, 512, 840, 492, 860, 36, 860); } }

            internal bool Dragging(PointF p)
            {
                if (p.X < 30) return true;
                return p.Y < 58 && p.X >= 36 && p.X < 420;
            }

            internal void Wake() { if (Waking != null) Waking(); }

            internal void Close()
            {
                if (Shut) return;
                Shut = true;
                if (!Mock && owner != null && owner.MicTesting) capri.TestMic();
            }

            private static RectangleF R(float x, float y, float w, float h) { return new RectangleF(x, y, w, h); }

            private static readonly GlassFont fTitle = GlassSheetKit.F(GlassFace.Title, 700, 26, .05f, 26, false);
            private static readonly GlassFont fHead = GlassSheetKit.F(GlassFace.Title, 700, 24, .05f, 24, false);
            private static readonly GlassFont fRail = GlassSheetKit.F(GlassFace.Rajdhani, 700, 9, .06f, 9, true);
            private static readonly GlassFont fNum = GlassSheetKit.F(GlassFace.Rajdhani, 700, 12, 0, 12, false);
            private static readonly GlassFont fCap = GlassSheetKit.F(GlassFace.Rajdhani, 700, 11, .06f, 11, true);
            private static readonly GlassFont fBig = GlassSheetKit.F(GlassFace.Rajdhani, 700, 17, .06f, 17, true);
            private static readonly Color Rose = Color.FromArgb(245, 128, 120);

            private bool Mock { get { return capri == null; } }

            private int[] Route()
            {
                List<int> r = new List<int> { FirstRun.Get, FirstRun.Pick };
                if (Picked == FirstRun.NoAi && !BrainSkipped) { r.Add(FirstRun.Holo); r.Add(FirstRun.Lite); return r.ToArray(); }
                r.Add(FirstRun.Me);
                r.Add(FirstRun.Voice);
                r.Add(FirstRun.Ears);
                r.Add(FirstRun.Extras);
                if (!BrainSkipped) r.Add(FirstRun.Job);
                return r.ToArray();
            }

            private int StageOf(int screen)
            {
                if (screen == FirstRun.Key || screen == FirstRun.Plan || screen == FirstRun.Online || screen == FirstRun.Alone) return FirstRun.Pick;
                if (screen == FirstRun.Wait) return FirstRun.Job;
                return screen;
            }

            private int Index(int screen)
            {
                int[] route = Route();
                int at = Array.IndexOf(route, StageOf(screen));
                if (at < 0 && StageOf(screen) == FirstRun.Job) at = route.Length - 1;
                return at;
            }

            internal string Count
            {
                get
                {
                    int at = Index(Screen);
                    return at < 0 || Screen == FirstRun.Done ? "" : (at + 1) + " OF " + Route().Length;
                }
            }

            private static string StageName(int screen)
            {
                switch (screen)
                {
                    case FirstRun.Get: return "GET";
                    case FirstRun.Pick: return "BRAIN";
                    case FirstRun.Me: return "YOU";
                    case FirstRun.Voice: return "VOICE";
                    case FirstRun.Ears: return "EARS";
                    case FirstRun.DiscordStep: return "DISCORD";
                    case FirstRun.Holo: return "HOLO";
                    case FirstRun.Lite: return "LITE";
                    case FirstRun.Extras: return "EXTRAS";
                    case FirstRun.Job: return "JOB";
                }
                return "";
            }

            private void Moved(int screen)
            {
                System.Diagnostics.StackTrace callers = new System.Diagnostics.StackTrace(2, false);
                List<string> names = new List<string>();
                for (int i = 0; i < Math.Min(4, callers.FrameCount); i++) { System.Reflection.MethodBase method = callers.GetFrame(i).GetMethod(); if (method != null) names.Add(method.Name); }
                trail.Add(screen + " < " + string.Join(" < ", names.ToArray()));
                if (trail.Count > 12) trail.RemoveAt(0);
            }

            internal void Go(int screen)
            {
                if (Finished) return;
                Moved(screen);
                shownBrain = Brain;
                if (Screen == FirstRun.Me && screen != FirstRun.Me) KeepName();
                bool leavingEars = Screen == FirstRun.Ears && screen != FirstRun.Ears;
                if (leavingEars && !Mock && owner.MicTesting) capri.TestMic();
                int from = Index(Screen), to = Index(screen);
                if (Screen != FirstRun.None && !quiet) dir = to >= from ? 1 : -1;
                Screen = screen;
                if (screen == FirstRun.Extras) ExtrasSeen = true;
                langOpen = false;
                problem = null;
                if (screen == FirstRun.Me && !Mock && Named.Length == 0) Named = capri.Nickname;
                if (screen == FirstRun.Job) offered = Onboarding.Jobs(true, false, DateTime.Now.Hour);
                if (!quiet) playPending = true;
                if (!Mock) capri.FirstRunAt(screen, Picked);
                if (!quiet && !Mock) SayFor(screen);
                Wake();
            }

            internal void Redraw() { quiet = true; Go(Screen); quiet = false; }

            private void SayFor(int screen)
            {
                string line = screen == FirstRun.Pick ? FirstRun.Hello
                    : screen == FirstRun.Key ? (Provider == 0 ? FirstRun.GoogleLine : FirstRun.KeyLine)
                    : screen == FirstRun.Plan ? FirstRun.PlanLine
                    : screen == FirstRun.Voice ? (capri.FreeVoiceIn && !capri.Silent ? FirstRun.VoiceLine : FirstRun.NoVoiceLine)
                    : screen == FirstRun.Extras ? (BrainReady || BrainComing ? FirstRun.ExtrasMeetLine : FirstRun.ExtrasLine)
                    : screen == FirstRun.Wait ? (Queued != null ? Onboarding.JobQueuedLine : FirstRun.WaitLine)
                    : screen == FirstRun.Me ? (Brain == FirstRun.Coming ? FirstRun.WhileLine : Onboarding.MeLine)
                    : screen == FirstRun.Job ? (BrainReady ? Onboarding.JobLine : Onboarding.JobWaitLine)
                    : screen == FirstRun.Alone ? FirstRun.AloneLine : null;
                if (line == null) return;
                Line = line;
                capri.FirstRunSay(line);
            }

            internal void PickBrain(int choice)
            {
                if (Finished || Screen != FirstRun.Pick) return;
                Picked = choice;
            }

            internal void Tab(int which, bool open)
            {
                string typed = Typed;
                Provider = which;
                if (open && !Mock) capri.FirstRunPage(which);
                quiet = true;
                Go(FirstRun.Key);
                quiet = false;
                if (!string.IsNullOrEmpty(typed)) Typed = typed;
            }

            internal void Paste()
            {
                string copied = Mock ? null : capri.FirstRunClipboard();
                string key = Squeezed(copied);
                if (key.Length == 0) { if (Brain != FirstRun.Connecting) Problem("There's no key on your clipboard yet. Copy it from the page, then press Paste."); return; }
                if (key.Length > 4096) { if (Brain != FirstRun.Connecting) Problem("That's too long to be a key. Copy just the key from the page, then press Paste."); return; }
                Typed = key;
                if (Brain != FirstRun.Connecting) Problem(null);
            }

            internal static string Squeezed(string text)
            {
                if (text == null) return "";
                System.Text.StringBuilder kept = new System.Text.StringBuilder(Math.Min(text.Length, 4096));
                foreach (char c in text) if (!char.IsWhiteSpace(c) && c != (char)0x200B && c != (char)0xFEFF) kept.Append(c);
                return kept.ToString();
            }

            internal void Connect()
            {
                string key = Squeezed(Typed);
                if (key.Length == 0) { Problem("Copy the key from the page, then press Paste."); return; }
                string wrong = capri.FirstRunConnect(key);
                if (wrong != null) { Problem(wrong); return; }
                Brain = FirstRun.Connecting;
                checking = owner.brainNote.Text;
                problem = null;
                Told = checking;
            }

            private void Problem(string text)
            {
                problem = text;
                Told = text ?? "";
            }

            internal void KeyProblem(string text)
            {
                if (Brain != FirstRun.Connecting) return;
                Brain = FirstRun.NoBrain;
                checking = null;
                Problem(text);
                Wake();
            }

            internal void Plan(string kind)
            {
                capri.FirstRunPlan(kind);
                Brain = FirstRun.Connecting;
                checking = owner.brainNote.Text;
                problem = null;
                Told = checking;
            }

            internal void Ollama()
            {
                waitingOllama = true;
                capri.FindBrain();
                problem = null;
                Told = "Looking for Ollama. Open it if it isn't running.";
            }

            internal void Voice(bool free)
            {
                if (!Mock) capri.FirstRunVoice(free);
            }

            internal void Style(string name)
            {
                if (capri.Silent) Voice(true);
                capri.FirstRunStyle(name);
            }

            internal string StyleShown
            {
                get
                {
                    if (Screen != FirstRun.Voice) return null;
                    return capri.Silent ? "" : capri.FreeStyleName;
                }
            }

            internal void TestMic()
            {
                if (Mock) return;
                heyAt = capri.HeyHeard;
                heyHeard = false;
                capri.TestMic();
                Told = "";
            }

            internal string ExtrasShown
            {
                get
                {
                    if (Screen != FirstRun.Extras) return null;
                    System.Text.StringBuilder bits = new System.Text.StringBuilder();
                    for (int i = 0; i < 4; i++) bits.Append(capri.FirstRunExtraOn(i) ? '1' : '0');
                    return bits.ToString();
                }
            }

            internal void FlipExtra(int row) { capri.FirstRunExtra(row); }

            internal bool BrainReady { get { return Brain == FirstRun.Ready || Brain != FirstRun.Coming && !pendingLocal && !Mock && capri.BrainModel != null && !capri.SettingUp; } }

            internal bool BrainComing { get { return !BrainReady && (Brain == FirstRun.Coming || Brain == FirstRun.Stopped || pendingLocal); } }

            internal void Vibe(int which)
            {
                if (Screen != FirstRun.Me) return;
                capri.SetWordiness(which);
            }

            internal void Dress(int which)
            {
                if (Screen != FirstRun.Me) return;
                problem = capri.FirstRunLook(which);
            }

            internal int VibeShown { get { return Screen == FirstRun.Me ? Onboarding.VibeOf(capri.Wordiness) : -1; } }

            internal int LookShown { get { return Screen == FirstRun.Me ? capri.FirstRunLookNow : -1; } }

            private void KeepName()
            {
                if (Mock) return;
                capri.FirstRunName(Named);
            }

            internal void PickJob(int which)
            {
                JobPicked = which;
                if (which >= 0 && OwnJob.Length > 0) OwnJob = "";
            }

            internal string JobChosen
            {
                get
                {
                    string own = Onboarding.Job(OwnJob);
                    if (own != null) return own;
                    return offered != null && JobPicked >= 0 && JobPicked < offered.Length ? offered[JobPicked].Said : null;
                }
            }

            internal void DoJob()
            {
                string job = JobChosen;
                if (job == null) { Problem("Pick one, or type your own."); return; }
                if (BrainReady)
                {
                    Finish(false, false);
                    capri.FirstRunJob(job, true);
                    return;
                }
                Queued = job;
                capri.FirstRunJob(job, false);
                Go(FirstRun.Wait);
            }

            internal string GaugeShown
            {
                get
                {
                    string label, amount;
                    float share;
                    bool bad;
                    return Gauge(out label, out amount, out share, out bad) ? label + " | " + amount : null;
                }
            }

            internal bool FasterShown { get { return BrainDownloading && Screen != FirstRun.Key && Screen != FirstRun.Plan; } }

            private bool BrainDownloading { get { return Brain == FirstRun.Coming || Brain == FirstRun.Stopped || pendingLocal; } }

            private bool Gauge(out string label, out string amount, out float share, out bool bad)
            {
                label = amount = "";
                share = 0;
                bad = false;
                if (Mock) return false;
                bool brain = BrainDownloading, voice = Screen == FirstRun.Pick && capri.SettingUpVoice;
                if (!brain && !voice) return false;
                label = brain ? "MY BRAIN" : "MY FREE VOICE";
                if (!brain)
                {
                    amount = capri.FreeVoiceAmount + ", downloading while you pick";
                    share = capri.FreeVoiceShare;
                }
                else if (Brain == FirstRun.Stopped) { amount = owner.brainNote.Text; share = owner.filled; bad = true; }
                else if (pendingLocal) { amount = "Looking at this PC..."; share = 0; }
                else
                {
                    string note = owner.brainNote.Text;
                    int dot = note.IndexOf(" " + (char)0xB7 + " ", StringComparison.Ordinal);
                    amount = dot >= 0 ? note.Substring(dot + 3) : note;
                    share = owner.filled;
                }
                return true;
            }

            internal void Faster()
            {
                int was = Screen;
                if (Brain == FirstRun.Coming || Brain == FirstRun.Stopped) capri.CancelSetup();
                pendingLocal = false;
                Brain = FirstRun.NoBrain;
                Picked = FirstRun.Free;
                returnTo = was == FirstRun.Wait ? FirstRun.None : was;
                Provider = 0;
                capri.FirstRunPage(0);
                Go(FirstRun.Key);
            }

            private void Advance()
            {
                int[] route = Route();
                int at = Index(Screen);
                if (Screen == FirstRun.Extras && !(BrainReady || BrainComing)) { Go(FirstRun.Done); return; }
                if (at < 0 || at + 1 >= route.Length) { Go(FirstRun.Done); return; }
                Go(route[at + 1]);
            }

            internal void Next()
            {
                if (Screen == FirstRun.Get) Go(FirstRun.Pick);
                else if (Screen == FirstRun.Pick)
                {
                    BrainSkipped = false;
                    if (Picked == FirstRun.Luna) { StartLuna(); Go(FirstRun.Me); }
                    else if (Picked == FirstRun.Local) { StartLocal(); Go(FirstRun.Me); }
                    else if (Picked == FirstRun.Free) { Provider = 0; capri.FirstRunPage(0); Go(FirstRun.Key); }
                    else if (Picked == FirstRun.NoAi) { capri.FirstRunNoAi(); Go(FirstRun.Alone); }
                    else Go(FirstRun.Plan);
                }
                else if (Screen == FirstRun.Key || Screen == FirstRun.Plan) Connect();
                else if (Screen == FirstRun.Online) { if (returnTo == FirstRun.None) Go(FirstRun.Done); else Go(returnTo); }
                else if (Screen == FirstRun.Alone) Go(FirstRun.Done);
                else if (Screen == FirstRun.Wait) Finish(false, false);
                else if (Screen == FirstRun.Job) DoJob();
                else if (Screen == FirstRun.Done) Finish(false, true);
                else Advance();
            }

            internal void Skip()
            {
                if (Screen == FirstRun.Done) { dir = -1; Go(FirstRun.Get); return; }
                if (Screen == FirstRun.Wait) { Finish(false, false); return; }
                if (Screen == FirstRun.Pick || Screen == FirstRun.Key || Screen == FirstRun.Plan)
                {
                    if (Brain != FirstRun.Coming && Brain != FirstRun.Ready) { BrainSkipped = true; Brain = FirstRun.NoBrain; waitingOllama = false; }
                    Go(FirstRun.Me);
                    return;
                }
                if (Screen == FirstRun.Job) { Go(Brain == FirstRun.Coming || pendingLocal ? FirstRun.Wait : FirstRun.Done); return; }
                Advance();
            }

            internal void Escape()
            {
                if (Finished || Brain == FirstRun.Connecting) return;
                if (Screen == FirstRun.Done || Screen == FirstRun.Wait) Finish(false, false);
                else Skip();
            }

            internal void Back()
            {
                if (Screen == FirstRun.Get || Screen == FirstRun.Done) return;
                if (Screen == FirstRun.Pick) { Go(FirstRun.Get); return; }
                if (Screen == FirstRun.Key || Screen == FirstRun.Plan || Screen == FirstRun.Online || Screen == FirstRun.Alone)
                {
                    if (Screen == FirstRun.Alone) capri.SetNoAi(false);
                    Brain = Brain == FirstRun.Connecting ? FirstRun.NoBrain : Brain;
                    Go(FirstRun.Pick);
                    return;
                }
                int[] route = Route();
                int at = Index(Screen);
                Go(at > 0 ? route[at - 1] : FirstRun.Pick);
            }

            internal void SkipAll() { Finish(true, false); }

            private void Jump(int to)
            {
                int[] route = Route();
                int at = Index(Screen);
                if (to < 0 || to >= route.Length || to == at) return;
                if (to > 1 && (Screen == FirstRun.Get || Screen == FirstRun.Pick || Screen == FirstRun.Key || Screen == FirstRun.Plan) && Brain != FirstRun.Coming && Brain != FirstRun.Ready && Brain != FirstRun.Connecting)
                {
                    BrainSkipped = true;
                    Brain = FirstRun.NoBrain;
                    waitingOllama = false;
                    route = Route();
                    if (to >= route.Length) to = route.Length - 1;
                }
                Go(route[to]);
            }

            private void StartLocal()
            {
                Brain = FirstRun.Coming;
                pendingLocal = !capri.FirstRunLocal();
                if (!pendingLocal && capri.BrainModel != null && !capri.SettingUp) capri.FirstRunGreet();
            }

            private void StartLuna()
            {
                if (Mock) { Brain = FirstRun.Ready; return; }
                Brain = FirstRun.Connecting;
                capri.FirstRunLuna();
            }

            internal void Resume(int screen)
            {
                if (Picked == FirstRun.Local && capri.BrainModel == null && (screen == FirstRun.Me || screen == FirstRun.Voice || screen == FirstRun.Ears || screen == FirstRun.DiscordStep || screen == FirstRun.Holo || screen == FirstRun.Lite || screen == FirstRun.Extras || screen == FirstRun.Job || screen == FirstRun.Wait)) StartLocal();
                else if (Picked == FirstRun.Luna && capri.BrainModel == null && (screen == FirstRun.Me || screen == FirstRun.Voice || screen == FirstRun.Ears || screen == FirstRun.DiscordStep || screen == FirstRun.Extras || screen == FirstRun.Job)) StartLuna();
                else if (capri.BrainModel != null) Brain = FirstRun.Ready;
                ExtrasSeen = screen == FirstRun.Wait;
            }

            internal void BrainOnline()
            {
                if (Finished || Brain == FirstRun.Ready && Screen == FirstRun.Online) return;
                if (Screen == FirstRun.Wait) returnTo = FirstRun.None;
                else if (Screen == FirstRun.Voice || Screen == FirstRun.Extras || Screen == FirstRun.Me || Screen == FirstRun.Job || Screen == FirstRun.Ears || Screen == FirstRun.Holo || Screen == FirstRun.Lite || Screen == FirstRun.DiscordStep) returnTo = Screen;
                Brain = FirstRun.Ready;
                pendingLocal = waitingOllama = false;
                checking = null;
                Go(FirstRun.Online);
            }

            private void Finish(bool all, bool openMainframe = false)
            {
                if (Finished) return;
                if (Screen == FirstRun.Me) KeepName();
                Finished = true;
                if (!Mock)
                {
                    if (owner.MicTesting) capri.TestMic();
                    capri.FirstRunDone(Brain == FirstRun.Coming || pendingLocal, openMainframe);
                }
                if (Shutting != null) Shutting();
            }

            internal void Pulse()
            {
                if (Finished || Mock) return;
                tick++;
                if (pendingLocal)
                {
                    pendingLocal = !capri.FirstRunLocal();
                    if (!pendingLocal && capri.BrainModel != null && !capri.SettingUp) capri.FirstRunGreet();
                }
                else if (Brain == FirstRun.Coming && !capri.SettingUp && capri.BrainModel == null) Brain = FirstRun.Stopped;
                else if (Brain == FirstRun.Stopped && capri.SettingUp) Brain = FirstRun.Coming;
                if (Brain != shownBrain && (Brain == FirstRun.Stopped || shownBrain == FirstRun.Stopped) && Screen != FirstRun.Online) { quiet = true; Go(Screen); quiet = false; }
                shownBrain = Brain;
                if (Screen == FirstRun.Pick && Brain == FirstRun.NoBrain && capri.BrainModel != null && !capri.SettingUp) { Brain = FirstRun.Coming; capri.FirstRunGreet(); }
                if (waitingOllama && capri.BrainModel != null) { waitingOllama = false; capri.FirstRunGreet(); }
                if (Screen == FirstRun.Ears)
                {
                    if (capri.HeyHeard != heyAt) heyHeard = true;
                    bool testing = owner.MicTesting;
                    if (testing)
                    {
                        Array.Copy(levels, 1, levels, 0, levels.Length - 1);
                        levels[levels.Length - 1] = Math.Max(0, Math.Min(1, ((float)owner.micTest.Meter - 0.45f) / 0.45f));
                    }
                    if (wasTesting && !testing)
                    {
                        string said = owner.VoiceNoteText;
                        problem = said == FirstRun.Heard ? null : said;
                        Told = said == FirstRun.Heard ? "I can hear you." : said;
                    }
                    wasTesting = testing;
                }
                if (Screen == FirstRun.DiscordStep && tick % 5 == 0 && capri.DiscordBot != null) bot = capri.DiscordBot.Snapshot();
                if (Screen == FirstRun.Lite && !sampling && clock.ElapsedMilliseconds - sampledAt > 2000)
                {
                    sampling = true;
                    sampledAt = clock.ElapsedMilliseconds;
                    int brainId = capri.BrainServerId;
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate
                    {
                        try { use = liteUse.Sample(brainId, true); }
                        catch (Exception) { }
                        sampling = false;
                    });
                }
            }

            public bool Moving(double now)
            {
                if (Shut) return false;
                return Anim.Moving(now) || Down || Ui.TouchGliding || Screen == FirstRun.Ears || Screen == FirstRun.Holo || BrainDownloading;
            }

            private static string Cut(string text, int max)
            {
                return text == null || text.Length <= max ? text : text.Substring(0, max - 1) + "...";
            }

            private GlassRow Row(string id)
            {
                if (Mock) return null;
                foreach (GlassSection section in owner.GlassSections())
                    foreach (GlassRow row in section.Rows) if (row.Id == id) return row;
                return null;
            }

            private string[] Heading(out string label, out string title, out string sub)
            {
                int at = Index(Screen), n = Route().Length;
                string tag = StageName(StageOf(Screen));
                label = "STEP " + (at + 1) + " OF " + n + " " + (char)0xB7 + " " + tag;
                switch (Screen)
                {
                    case FirstRun.Get: title = "WHERE THIS CAPRI LIVES"; sub = "An unofficial desktop companion by lachysdev."; break;
                    case FirstRun.Pick: title = "PICK HER BRAIN"; sub = "So I can talk back. You can change it any time."; break;
                    case FirstRun.Key: title = "FREE KEY"; sub = FirstRun.ProviderNotes[Provider]; break;
                    case FirstRun.Plan: title = "YOUR PLAN OR KEY"; sub = "A plan you pay for, a key of your own, or Ollama."; break;
                    case FirstRun.Online: title = "BRAIN ONLINE"; sub = "She can think now."; break;
                    case FirstRun.Alone: title = "JUST ME"; sub = "No brain, nothing sent anywhere."; break;
                    case FirstRun.Wait: title = "ALMOST THERE"; sub = "I'll say hi the second my brain's in."; break;
                    case FirstRun.Me: title = "MAKE HER YOURS"; sub = "All of it changes any time in the Mainframe."; break;
                    case FirstRun.Voice: title = "PICK HER VOICE"; sub = "How she sounds, and where."; break;
                    case FirstRun.Ears: title = "CHECK HER EARS"; sub = "Pick your mic, then say hi."; break;
                    case FirstRun.DiscordStep: title = "BRING HER TO DISCORD"; sub = "Optional. She joins as your own bot."; break;
                    case FirstRun.Holo: title = "SHOW HER OFF"; sub = "A hologram of her, on your desktop."; break;
                    case FirstRun.Lite: title = "LIGHTER ON THIS PC"; sub = "For weak PCs. Turn it on any time."; break;
                    case FirstRun.Extras: title = "YOUR PICK"; sub = "These start off. Each costs a little or uses your mic."; break;
                    case FirstRun.Job: title = "GIVE HER A JOB"; sub = BrainReady ? "She does it the moment you press DO IT." : "She does it the second her brain's in."; break;
                    default: label = "ALL SET"; title = "SHE'S READY"; sub = "Everything lives in the Mainframe."; break;
                }
                return null;
            }

            private float Heights(int screen) { return heights[Math.Max(0, Math.Min(heights.Length - 1, screen))]; }

            public void Draw(GlassCanvas g, double now)
            {
                if (Shut) return;
                if (double.IsNaN(opened))
                {
                    opened = Settled ? now - 5000 : now;
                    Anim.Play("fr.open", opened);
                }
                if (playPending)
                {
                    playPending = false;
                    playKey = "fr.p" + (++playSeq);
                    double at = Settled ? 0 : now;
                    Anim.Play(playKey, at);
                    Anim.Play("fr.pop" + playSeq, at);
                }
                GlassMotionMode mode = GlassMotion.Effective;
                bool fade = mode == GlassMotionMode.Reduced;
                float t = Anim.Run("fr.open", 0, fade ? GlassMoves.ReducedInMs : 260, now);
                if (t < 0) t = 1;
                float grow = fade || t >= 1 ? 1 : GlassEase.Out.At(t);
                GlassUi ui = Ui;
                ui.G = g;
                ui.Anim = Anim;
                ui.Now = now;
                ui.Window = null;
                ui.Down = Down;
                ui.Pressed = Pressed;
                ui.Released = Released;
                ui.DoubleClick = false;
                ui.Wheel = Wheel;
                ui.WantCursor = null;
                ui.Mouse = Mouse;
                ui.Begin(g, Anim, now);
                g.Save();
                if (fade && t < 1) g.PushOpacity(t);
                g.PushClip(GlassPath.Rect(R(0, 0, 40, 860 * grow)));
                g.Fill(SpineShape, Color.FromArgb(238, 90, 82));
                g.Fill(GlassPath.Rect(R(0, 0, 30, 860)), GlassSheetKit.SpineScan, R(0, 0, 30, 860));
                g.Fill(R(9, 429, 12, 2), Color.FromArgb(58, 20, 24));
                DrawSpine(g);
                g.Pop();
                g.PushClip(Panel(grow));
                g.Fill(Panel(1), GlassUi.Panel);
                RectangleF all = R(36, 0, 484, 860);
                g.Fill(all, GlassSheetKit.Grid1, all);
                g.Fill(all, GlassSheetKit.Grid2, all);
                g.Fill(all, GlassSheetKit.Scan, all);
                DrawChrome(ui, now);
                DrawBody(ui, now);
                DrawFooter(ui, now);
                ui.End();
                g.Stroke(GlassPath.Poly(36.75f, .75f, 497.7f, .75f, 519.25f, 22.3f, 519.25f, 335.7f, 511.25f, 343.7f, 511.25f, 839.7f, 491.7f, 859.25f, 36.75f, 859.25f), Color.FromArgb(232, 66, 70), 1.5f);
                g.Pop();
                if (fade && t < 1) g.Pop();
                g.Restore();
                Pressed = Released = false;
                Wheel = 0;
                if (CursorWanted != null) CursorWanted(ui.WantCursor);
            }

            private void DrawSpine(GlassCanvas g)
            {
                string text = "SET UP " + (char)0xB7 + " " + (Mock ? "CAPRI" : Companion.ShownVersion(false, false));
                float length = GlassSheetKit.Width(g, text, GlassSheetKit.SpineText);
                float cx = 15, cy = 844 - length / 2;
                g.Save();
                g.RotateAt(-90, cx, cy);
                GlassSheetKit.Left(g, text, GlassSheetKit.SpineText, Color.FromArgb(42, 16, 21), cx - length / 2, cy - GlassSheetKit.SpineText.Line / 2);
                g.Restore();
            }

            private void DrawChrome(GlassUi ui, double now)
            {
                GlassCanvas g = ui.G;
                GlassSheetKit.Left(g, "SET UP", fTitle, Rose, 56, 16);
                RectangleF min = R(430, 18, 30, 30), shut = R(464, 18, 30, 30);
                if (ui.Button("fr.min", min, "", GlassButton.KGhost) && Minimising != null) Minimising();
                GlassIcons.Plain(g, "minimize", R(min.X + 9, min.Y + 9, 12, 12), GlassSheetKit.Val);
                if (ui.Button("fr.close", shut, "", GlassButton.KGhost)) Finish(false);
                GlassIcons.Plain(g, "close", R(shut.X + 9, shut.Y + 9, 12, 12), GlassSheetKit.Val);
                g.Fill(R(56, 58, 438, 1), Color.FromArgb(191, 232, 66, 70));
                int[] route = Route();
                int n = route.Length, at = Index(Screen);
                bool done = Screen == FirstRun.Done;
                float bw = Math.Min(70, (438 - 2 * (n - 1)) / (float)n);
                for (int i = 0; i < n; i++)
                {
                    string id = "fr.rail." + i;
                    RectangleF box = R(56 + i * (bw + 2), 66, bw, 52);
                    bool current = i == at && !done, finished = done || i < at;
                    if (ui.Hit(id, box)) Jump(i);
                    float hover = ui.HoverT(id, 140);
                    Color rim = current ? GlassSheetKit.Cyan : finished ? GlassSheetKit.A(GlassSheetKit.Border, .9f) : GlassSheetKit.A(GlassSheetKit.Border, .45f + .4f * hover);
                    GlassSheetKit.Card(g, box, 7, Color.FromArgb(current ? 120 : 70, 24, 10, 16), rim);
                    float press = 1 - .12f * ui.PressT(id);
                    float pop = 1;
                    if (current) { float pt = Anim.Run("fr.pop" + playSeq, 0, GlassMoves.PopMs, now); if (pt >= 0 && pt < 1) pop = GlassMoves.Pop(pt); }
                    RectangleF num = R(box.X + (bw - 20) / 2, box.Y + 8, 20, 20);
                    g.Save();
                    g.ScaleAt(press * pop, press * pop, num.X + 10, num.Y + 10);
                    if (finished)
                    {
                        g.Fill(num, GlassSheetKit.A(GlassSheetKit.Border, .9f));
                        GlassIcons.Plain(g, "tick", R(num.X + 4, num.Y + 4, 12, 12), GlassSheetKit.Dark);
                    }
                    else
                    {
                        g.Inset(num, current ? GlassSheetKit.Cyan : GlassSheetKit.Dim, 1);
                        GlassSheetKit.Centre(g, (i + 1).ToString(), fNum, current ? GlassSheetKit.Cyan : GlassSheetKit.Dim, num);
                    }
                    g.Restore();
                    GlassSheetKit.Centre(g, StageName(route[i]), fRail, current ? GlassSheetKit.Cyan : finished ? GlassSheetKit.Val : GlassSheetKit.Dim, R(box.X, box.Y + 30, bw, 14));
                    if (ui.Focus == id && ui.KeyboardUsed) ui.FocusRing(id, box);
                }
                float target = 56 + Math.Max(0, at) * (bw + 2) + (bw - 38) / 2;
                float barX = Anim.Value("fr.bar", target, GlassMoves.NavSnapMs, GlassEase.Snap, GlassKind.Move, now);
                float barA = Anim.Value("fr.bara", done ? 0 : 1, 200, GlassEase.Linear, GlassKind.Look, now);
                if (barA > 0) g.Fill(R(barX, 116, 38, 2), GlassSheetKit.A(GlassSheetKit.Cyan, barA));
                g.Fill(R(56, 122, 438, 4), GlassSheetKit.Ticks, R(56, 122, 438, 4));
            }

            private void DrawFooter(GlassUi ui, double now)
            {
                GlassCanvas g = ui.G;
                g.Fill(R(56, 800, 438, 1), Color.FromArgb(179, 232, 66, 70));
                bool first = Screen == FirstRun.Get || Screen == FirstRun.Done;
                RectangleF back = R(56, 806, 84, 34);
                if (first)
                {
                    g.PushOpacity(.4f);
                    GlassSheetKit.Card(g, back, 7, Color.FromArgb(70, 24, 10, 16), GlassSheetKit.A(GlassSheetKit.Border, .85f));
                    GlassSheetKit.Centre(g, "BACK", GlassSheetKit.KeyText, GlassSheetKit.Val, back);
                    g.Pop();
                }
                else if (ui.BackButton("fr.back", back, "BACK")) Back();
                int at = Index(Screen), n = Route().Length;
                string progress = Screen == FirstRun.Done ? "DONE" : (at + 1) + " / " + n;
                GlassSheetKit.Left(g, progress, GlassSheetKit.Mt, GlassSheetKit.Dim, 152, 817);
                bool done = Screen == FirstRun.Done;
                string cta = done ? "OPEN MAINFRAME >" : Screen == FirstRun.Key || Screen == FirstRun.Plan ? "CONNECT >" : Screen == FirstRun.Job ? "DO IT >" : Screen == FirstRun.Wait ? "HIDE THIS" : at == n - 1 ? "FINISH >" : "NEXT >";
                float cw = Math.Max(96, ui.ButtonFit(cta, GlassButton.CtaSmall) + 8);
                if (done)
                {
                    RectangleF again = R(494 - cw - 8 - 96, 806, 96, 34);
                    if (ui.Button("fr.skip", again, "Set up again", GlassButton.Link)) Skip();
                }
                else
                {
                    RectangleF skipAll = R(494 - cw - 12 - 58, 806, 58, 34);
                    RectangleF skip = R(skipAll.X - 10 - 38, 806, 38, 34);
                    if (ui.Button("fr.skip", skip, "Skip", GlassButton.Link)) Skip();
                    if (ui.Button("fr.skipall", skipAll, "Skip all", GlassButton.Link)) SkipAll();
                }
                if (ui.Button("fr.next", R(494 - cw, 806, cw, 34), cta, GlassButton.CtaSmall)) Next();
            }

            private void DrawBody(GlassUi ui, double now)
            {
                GlassCanvas g = ui.G;
                string label, title, sub;
                Heading(out label, out title, out sub);
                ui.BeginRise(playKey, 0, dir, GlassMoves.RiseX);
                GlassSheetKit.Left(g, label, GlassSheetKit.Label, GlassSheetKit.Lbl, 56, 140);
                GlassSheetKit.Left(g, title, fHead, Rose, 56, 158);
                GlassSheetKit.Wrap(g, sub, GlassSheetKit.Pline, GlassSheetKit.Dim, 56, 189, 438, 2);
                ui.EndRise();
                string gauge, amount;
                float share;
                bool bad;
                bool strip = Gauge(out gauge, out amount, out share, out bad);
                bool faster = FasterShown, again = Brain == FirstRun.Stopped;
                float stripH = strip ? 36 + (again ? 20 : 0) + (faster ? 34 : 0) : 0;
                float bottom = 794 - stripH;
                RectangleF box = R(0, 0, 438, bottom - 232);
                float content = Heights(Screen);
                g.Save();
                g.Translate(56, 232);
                ui.Mouse = new PointF(Mouse.X - 56, Mouse.Y - 232);
                float used = 0;
                bool scroll = content > box.Height;
                if (scroll) ui.BeginScroll("fr.body." + Screen, box, content);
                switch (Screen)
                {
                    case FirstRun.Get: used = PageGet(ui, now); break;
                    case FirstRun.Pick: used = PagePick(ui); break;
                    case FirstRun.Key: used = PageKey(ui); break;
                    case FirstRun.Plan: used = PagePlan(ui); break;
                    case FirstRun.Online: used = PageOnline(ui); break;
                    case FirstRun.Alone: used = PageAlone(ui); break;
                    case FirstRun.Wait: used = PageWait(ui); break;
                    case FirstRun.Me: used = PageMe(ui); break;
                    case FirstRun.Voice: used = PageVoice(ui); break;
                    case FirstRun.Ears: used = PageEars(ui, now); break;
                    case FirstRun.DiscordStep: used = PageDiscord(ui); break;
                    case FirstRun.Holo: used = PageHolo(ui, now); break;
                    case FirstRun.Lite: used = PageLite(ui); break;
                    case FirstRun.Extras: used = PageExtras(ui); break;
                    case FirstRun.Job: used = PageJob(ui); break;
                    default: used = PageDone(ui); break;
                }
                if (scroll) ui.EndScroll();
                heights[Math.Max(0, Math.Min(heights.Length - 1, Screen))] = used;
                g.Restore();
                ui.Mouse = Mouse;
                if (strip) DrawStrip(ui, bottom + 4, gauge, amount, share, bad, again, faster);
            }

            private void DrawStrip(GlassUi ui, float y, string label, string amount, float share, bool bad, bool again, bool faster)
            {
                GlassCanvas g = ui.G;
                Color ink = bad ? GlassSheetKit.Red : GlassSheetKit.Cyan;
                GlassSheetKit.Left(g, label, GlassSheetKit.Stat, ink, 56, y);
                GlassSheetKit.Right(g, Cut(amount, 44), GlassSheetKit.Mt, GlassSheetKit.Dim, 494, y);
                g.Fill(R(56, y + 18, 438, 4), Color.FromArgb(40, 255, 255, 255));
                g.Fill(R(56, y + 18, 438 * Math.Max(0, Math.Min(1, share)), 4), ink);
                float at = y + 28;
                if (again)
                {
                    if (ui.Button("fr.again", R(56, at, 90, 18), "Try again", GlassButton.Link)) { StartLocal(); Go(Screen); }
                    at += 20;
                }
                if (faster)
                {
                    GlassSheetKit.Wrap(g, FirstRun.Faster, GlassSheetKit.Note, GlassSheetKit.Cyan, 56, at, 438, 2);
                    if (ui.Hit("fr.faster", R(56, at, 438, 32))) Faster();
                }
            }

            private void Rule(GlassCanvas g, string text, float y) { GlassSheetKit.Left(g, text, GlassSheetKit.Sec, GlassSheetKit.Lbl, 0, y); }

            private void Para(GlassCanvas g, string text, float x, float y, float w, int lines, Color ink)
            {
                GlassSheetKit.Wrap(g, text, GlassSheetKit.Note, ink, x, y, w, lines);
            }

            private static string[] Split(string keys)
            {
                return (keys ?? "").Split(new string[] { " + " }, StringSplitOptions.RemoveEmptyEntries);
            }

            private float Caps(GlassUi ui, string id, string keys, float x, float y)
            {
                GlassCanvas g = ui.G;
                string[] parts = Split(keys);
                for (int i = 0; i < parts.Length; i++)
                {
                    string cap = parts[i].ToUpperInvariant();
                    float w = Math.Max(20, GlassSheetKit.Width(g, cap, fCap) + 10);
                    ui.KeyCap(id + i, R(x, y, w, 20), cap);
                    x += w + 4;
                    if (i < parts.Length - 1)
                    {
                        GlassSheetKit.Left(g, "+", fCap, GlassSheetKit.Dim, x, y + 4.5f);
                        x += 12;
                    }
                }
                return x;
            }

            private float PageGet(GlassUi ui, double now)
            {
                GlassCanvas g = ui.G;
                ui.BeginRise(playKey, 0, dir, GlassMoves.RiseX);
                ui.Card(R(0, 0, 438, 82));
                GlassSheetKit.FaceAt(g, R(12, 12, 58, 58));
                GlassSheetKit.Left(g, "FIRST RUN", GlassSheetKit.BandT, GlassSheetKit.Cyan, 84, 14);
                GlassSheetKit.Left(g, Route().Length + " QUICK STEPS", GlassSheetKit.Stat, GlassSheetKit.Val, 84, 36);
                Para(g, "Skip any step. All of it lives in the Mainframe.", 84, 54, 340, 1, GlassSheetKit.Dim);
                ui.EndRise();
                ui.BeginRise(playKey, 1, dir, GlassMoves.RiseX);
                Rule(g, "GET HER", 98);
                string[] names = { "CAPRIAI.APP", "GITHUB RELEASES" };
                string[] notes = { "Her site, with every download.", "Each build, one by one." };
                for (int i = 0; i < 2; i++)
                {
                    RectangleF row = R(0, 120 + 62 * i, 438, 54);
                    string id = "fr.src." + i;
                    bool click = ui.Hit(id, row);
                    float hover = ui.HoverT(id, 140);
                    GlassSheetKit.Card(g, row, 8, Color.FromArgb((int)(60 + 60 * hover), 24, 10, 16), GlassSheetKit.A(GlassSheetKit.Border, .6f + .3f * hover));
                    GlassSheetKit.Left(g, names[i], GlassSheetKit.Pn, GlassSheetKit.Val, 14, row.Y + 11);
                    GlassSheetKit.Left(g, notes[i], GlassSheetKit.Note, GlassSheetKit.Dim, 14, row.Y + 30);
                    GlassSheetKit.Key(ui, id + ".open", R(row.Right - 74, row.Y + 15, 62, 24), "OPEN", GlassSheetKit.Val, GlassSheetKit.A(GlassSheetKit.Border, .85f), false, 1);
                    if (click && !Mock) capri.FirstRunSite(i);
                }
                ui.EndRise();
                ui.BeginRise(playKey, 2, dir, GlassMoves.RiseX);
                Rule(g, "UPDATES", 252);
                GlassSheetKit.Card(g, R(0, 274, 438, 44), 8, Color.FromArgb(70, 24, 10, 16), GlassSheetKit.A(GlassSheetKit.Border, .6f));
                GlassSheetKit.Left(g, Mock ? "CAPRI" : "CAPRI " + Companion.ShownVersion(false, true), GlassSheetKit.Pn, GlassSheetKit.Val, 14, 280);
                GlassSheetKit.Left(g, "She checks for updates by herself.", GlassSheetKit.Note, GlassSheetKit.Dim, 14, 298);
                if (ui.Button("fr.check", R(0, 328, 188, 30), "CHECK FOR UPDATES", GlassButton.KSmall) && !Mock) capri.CheckUpdates();
                ui.EndRise();
                ui.BeginRise(playKey, 3, dir, GlassMoves.RiseX);
                string[] facts = { "FREE", "NO ACCOUNT", "UNOFFICIAL" };
                for (int i = 0; i < 3; i++)
                {
                    RectangleF cell = R(i * 148, 376, 142, 34);
                    GlassSheetKit.Card(g, cell, 7, Color.FromArgb(50, 24, 10, 16), GlassSheetKit.A(GlassSheetKit.Border, .5f));
                    GlassSheetKit.Centre(g, facts[i], GlassSheetKit.Stat, GlassSheetKit.Cyan, cell);
                }
                ui.EndRise();
                return 420;
            }

            private string FitLine()
            {
                if (Mock) return "Free and offline. Best fit for this PC.";
                string fit = capri.FitName, size = capri.FitSize;
                return fit == null ? "Free, private and offline." : "Free and offline. " + fit + " (" + size + ", " + capri.FitMinutes + ").";
            }

            private float PagePick(GlassUi ui)
            {
                GlassCanvas g = ui.G;
                int[] order = { FirstRun.Luna, FirstRun.Local, FirstRun.Free, FirstRun.Own, FirstRun.NoAi };
                string[] names = { "FREE GPT-6 LUNA", "ON THIS PC", "FREE KEY", "MY PLAN OR KEY", "NO AI" };
                string[] about = { "No download or key. 250/day.", FitLine(), "Google AI Studio, NVIDIA or OpenRouter key.", "Claude or ChatGPT plan, key or Ollama.", "No download, nothing sent. No replies." };
                string[] tags = { "7 DAYS FREE", "OFFLINE", Mock ? "1 MIN" : "ABOUT 1 MIN", Mock ? "1 MIN" : "ABOUT 1 MIN", null };
                for (int i = 0; i < order.Length; i++)
                {
                    ui.BeginRise(playKey, i, dir, GlassMoves.RiseX);
                    if (ui.BrainCard("fr.brain." + i, R(0, i * 52, 438, 44), names[i], about[i], tags[i], Picked == order[i])) PickBrain(order[i]);
                    ui.EndRise();
                }
                ui.BeginRise(playKey, 5, dir, GlassMoves.RiseX);
                Rule(g, "I'LL TALK IN", 274);
                string language = Mock ? "English" : Mainframe.LanguageName(capri.Language);
                if (ui.Button("fr.lang", R(0, 296, 438, 32), language, GlassButton.K)) langOpen = !langOpen;
                float end = 336;
                if (langOpen)
                {
                    int count = Brain_Languages();
                    RectangleF list = R(0, 332, 438, 170);
                    ui.Card(list);
                    ui.BeginScroll("fr.langs", list, count * 28);
                    for (int i = 0; i < count; i++)
                    {
                        RectangleF row = R(0, i * 28, 438, 28);
                        string name = Mainframe.LanguageName(i);
                        bool on = !Mock && Brain_LanguageAt(i) == capri.Language;
                        bool click = ui.Hit("fr.lang." + i, row);
                        float hover = ui.HoverT("fr.lang." + i, 120);
                        if (hover > 0) g.Fill(row, Color.FromArgb((int)(40 * hover), 232, 66, 70));
                        GlassSheetKit.Left(g, name, GlassSheetKit.Note, on ? GlassSheetKit.Cyan : GlassSheetKit.Val, 12, row.Y + 6);
                        if (click)
                        {
                            if (!Mock) { capri.SetLanguage(Brain_LanguageAt(i)); capri.ShowFreeVoices(); owner.Sync(); }
                            langOpen = false;
                        }
                    }
                    ui.EndScroll();
                    end = 506;
                }
                ui.EndRise();
                return end;
            }

            private static int Brain_Languages() { return CapriDesktop.Brain.Languages.GetLength(0); }

            private static string Brain_LanguageAt(int row) { return CapriDesktop.Brain.Languages[row, 1]; }

            private void KeyRow(GlassUi ui, float y, bool pageLink)
            {
                GlassCanvas g = ui.G;
                Rule(g, "YOUR KEY", y);
                bool submitted;
                string typed = ui.Field("fr.key", R(0, y + 22, 318, 34), Typed, "Paste your key here", false, true, out submitted);
                if (typed != Typed) Typed = typed;
                if (ui.Button("fr.paste", R(326, y + 22, 112, 34), "PASTE", GlassButton.K)) Paste();
                Para(g, "Paste reads your clipboard once, when you press it.", 0, y + 62, 438, 1, GlassSheetKit.Dim);
                float at = y + 86;
                if (pageLink)
                {
                    if (ui.Button("fr.page", R(0, at, 200, 22), "Open the page again", GlassButton.Link) && !Mock) capri.FirstRunPage(Provider);
                    at += 28;
                }
                if (submitted && !string.IsNullOrEmpty(Typed) && Brain != FirstRun.Connecting) Connect();
                string line = Told;
                if (!string.IsNullOrEmpty(line)) Para(g, line, 0, at, 438, 3, problem != null ? GlassSheetKit.Red : GlassSheetKit.Cyan);
            }

            private float PageKey(GlassUi ui)
            {
                GlassCanvas g = ui.G;
                ui.BeginRise(playKey, 0, dir, GlassMoves.RiseX);
                for (int i = 0; i < 3; i++)
                    if (ui.DotButton("fr.prov." + i, R(i * 148, 0, 142, 34), FirstRun.Providers[i], i == Provider)) Tab(i, true);
                ui.EndRise();
                string[] steps = { "Sign in", FirstRun.MakeSteps[Provider], "Copy the key" };
                for (int i = 0; i < 3; i++)
                {
                    ui.BeginRise(playKey, i + 1, dir, GlassMoves.RiseX);
                    RectangleF row = R(0, 50 + 44 * i, 438, 36);
                    GlassSheetKit.Card(g, row, 7, Color.FromArgb(50, 24, 10, 16), GlassSheetKit.A(GlassSheetKit.Border, .5f));
                    RectangleF num = R(8, row.Y + 8, 20, 20);
                    g.Inset(num, GlassSheetKit.Cyan, 1);
                    GlassSheetKit.Centre(g, (i + 1).ToString(), fNum, GlassSheetKit.Cyan, num);
                    GlassSheetKit.Left(g, steps[i], GlassSheetKit.Tn, GlassSheetKit.Val, 38, row.Y + 10);
                    ui.EndRise();
                }
                ui.BeginRise(playKey, 4, dir, GlassMoves.RiseX);
                KeyRow(ui, 196, true);
                ui.EndRise();
                return 360;
            }

            private float PagePlan(GlassUi ui)
            {
                GlassCanvas g = ui.G;
                ui.BeginRise(playKey, 0, dir, GlassMoves.RiseX);
                Rule(g, "YOUR PLAN", 0);
                if (ui.Button("fr.claude", R(0, 22, 214, 34), "CLAUDE PLAN", GlassButton.K) && !Mock) Plan("claudecode");
                if (ui.Button("fr.chatgpt", R(224, 22, 214, 34), "CHATGPT PLAN", GlassButton.K) && !Mock) Plan("codex");
                Para(g, "Runs Claude Code or Codex on this PC, signed in.", 0, 62, 438, 1, GlassSheetKit.Dim);
                ui.EndRise();
                ui.BeginRise(playKey, 1, dir, GlassMoves.RiseX);
                Rule(g, "OLLAMA", 96);
                if (ui.Button("fr.ollama", R(0, 118, 260, 34), "OPEN OLLAMA, I'LL FIND IT", GlassButton.KSmall) && !Mock) Ollama();
                ui.EndRise();
                ui.BeginRise(playKey, 2, dir, GlassMoves.RiseX);
                Para(g, "OpenAI, Claude, DeepSeek, OpenCode Go, Google, NVIDIA or OpenRouter. Paid keys connect on Paid by itself.", 0, 166, 438, 2, GlassSheetKit.Dim);
                KeyRow(ui, 202, false);
                ui.EndRise();
                return 370;
            }

            private float PageOnline(GlassUi ui)
            {
                GlassCanvas g = ui.G;
                ui.BeginRise(playKey, 0, dir, GlassMoves.RiseX);
                ui.Card(R(0, 0, 438, 64));
                GlassSheetKit.Left(g, Mock ? "gemma-3 " + (char)0xB7 + " on this PC" : Cut(capri.FirstRunBrainName, 40), GlassSheetKit.H2, GlassSheetKit.Cyan, 14, 10);
                GlassSheetKit.Left(g, "Saved under " + (Mock ? "Local" : capri.FirstRunTierName) + " in the Mainframe.", GlassSheetKit.Note, GlassSheetKit.Dim, 14, 38);
                ui.EndRise();
                ui.BeginRise(playKey, 1, dir, GlassMoves.RiseX);
                Rule(g, "TALK TO ME", 84);
                GlassSheetKit.Left(g, "TYPE", GlassSheetKit.Stat, GlassSheetKit.Cyan, 0, 114);
                Caps(ui, "fr.cap.type.", Mock ? "Ctrl + Alt + T" : capri.TypeKeyName, 70, 110);
                GlassSheetKit.Left(g, "TALK", GlassSheetKit.Stat, GlassSheetKit.Cyan, 0, 146);
                Caps(ui, "fr.cap.talk.", Mock ? "Ctrl + Alt + Space" : capri.TalkKeyName, 70, 142);
                if (ui.Button("fr.typeto", R(0, 184, 150, 30), "TYPE TO ME", GlassButton.KSmall) && !Mock) capri.FirstRunType();
                ui.EndRise();
                return 230;
            }

            private float PageAlone(GlassUi ui)
            {
                GlassCanvas g = ui.G;
                ui.BeginRise(playKey, 0, dir, GlassMoves.RiseX);
                Para(g, "I won't talk back, and nothing is sent anywhere. I'll still hang out, dance to your music and do the quick things you ask, like the volume.", 0, 0, 438, 4, GlassSheetKit.Dim);
                Para(g, "Right-click me any time for the Mainframe. A brain switches on under BRAIN.", 0, 80, 438, 3, GlassSheetKit.Val);
                ui.EndRise();
                return 140;
            }

            private float PageWait(GlassUi ui)
            {
                GlassCanvas g = ui.G;
                ui.BeginRise(playKey, 0, dir, GlassMoves.RiseX);
                string text = Queued != null ? "My brain is coming down. The second it's in, I'll do your first job: " + (char)0x201C + Queued + (char)0x201D : "My brain is coming down. I'll say hi the second it's in, and you can talk to me then.";
                Para(g, text, 0, 0, 438, 4, GlassSheetKit.Dim);
                Para(g, "You can hide this. It keeps going, and the Mainframe shows it too.", 0, 90, 438, 2, GlassSheetKit.Val);
                ui.EndRise();
                return 140;
            }

            private float PageMe(GlassUi ui)
            {
                GlassCanvas g = ui.G;
                ui.BeginRise(playKey, 0, dir, GlassMoves.RiseX);
                Rule(g, "CALL YOU", 0);
                bool submitted;
                string typed = ui.Field("fr.name", R(0, 22, 438, 34), Named, Onboarding.NameCue, false, out submitted);
                if (typed.Length > 24) typed = typed.Substring(0, 24);
                Named = typed;
                ui.EndRise();
                ui.BeginRise(playKey, 1, dir, GlassMoves.RiseX);
                Rule(g, "VIBE", 76);
                int vibe = Mock ? 1 : Onboarding.VibeOf(capri.Wordiness);
                float across = (438 - 12) / 3f;
                for (int i = 0; i < Onboarding.Vibes.Length; i++)
                    if (ui.DotButton("fr.vibe." + i, R(i * (across + 6), 98, across, 34), Onboarding.Vibes[i].ToUpperInvariant(), i == vibe) && !Mock) Vibe(i);
                Para(g, Onboarding.VibeNotes[Math.Max(0, vibe)], 0, 140, 438, 1, GlassSheetKit.Dim);
                ui.EndRise();
                ui.BeginRise(playKey, 2, dir, GlassMoves.RiseX);
                Rule(g, "LOOK", 176);
                int now = Mock ? 0 : capri.FirstRunLookNow;
                float cell = (438 - 2 * 8) / 3f;
                for (int i = 0; i < Onboarding.Looks.Length; i++)
                {
                    RectangleF box = R(i % 3 * (cell + 8), 198 + i / 3 * 80, cell, 72);
                    string id = "fr.look." + i;
                    bool click = ui.Hit(id, box);
                    float hover = ui.HoverT(id, 120);
                    GlassSheetKit.Card(g, box, 8, Color.FromArgb((int)(50 + 50 * hover), 24, 10, 16), i == now ? GlassSheetKit.Cyan : GlassSheetKit.A(GlassSheetKit.Border, .6f));
                    string[] colours = Onboarding.Looks[i].Colours ?? ArtColors.Usual;
                    int shown = 0;
                    foreach (string hex in colours)
                    {
                        if (hex == null) continue;
                        Color c;
                        try { c = ColorTranslator.FromHtml(hex); } catch (Exception) { continue; }
                        g.Fill(R(box.X + 10 + shown * 22, box.Y + 10, 18, 18), c);
                        if (++shown >= 5) break;
                    }
                    GlassSheetKit.Left(g, Onboarding.Looks[i].Name, GlassSheetKit.Tn, i == now ? GlassSheetKit.Cyan : GlassSheetKit.Val, box.X + 10, box.Y + 42);
                    if (click && !Mock) Dress(i);
                }
                float end = 198 + ((Onboarding.Looks.Length + 2) / 3) * 80;
                if (!string.IsNullOrEmpty(problem)) Para(g, problem, 0, end, 438, 2, GlassSheetKit.Red);
                if (ui.Button("fr.mods", R(0, end + 4, 300, 22), "More looks and outfits in Mods", GlassButton.Link) && !Mock) capri.FirstRunMods();
                ui.EndRise();
                return end + 40;
            }

            private string[] VoiceNames()
            {
                string[] names = new string[LocalVoice.Styles.Length];
                for (int i = 0; i < names.Length; i++) names[i] = LocalVoice.Styles[i].Name;
                return names;
            }

            private float PageVoice(GlassUi ui)
            {
                GlassCanvas g = ui.G;
                GlassRow modes = Row("voice_mode");
                string[] names = { "OFF", "PREBUILT LOCAL", "CUSTOM LOCAL", "CLOUD VOICE" };
                string[] about = { "Text only. She stays quiet.", "Her own voices, offline.", "A local voice model on this PC.", "Fish Audio, ElevenLabs or OpenAI." };
                string[] tags = { null, "START HERE", null, null };
                int on = Mock ? 1 : modes != null ? modes.Index() : capri.Silent ? 0 : 1;
                for (int i = 0; i < 4; i++)
                {
                    ui.BeginRise(playKey, i, dir, GlassMoves.RiseX);
                    RectangleF box = R(0, i * 52, 438, 44);
                    float reserve = i >= 2 ? 62 : 0;
                    if (ui.BrainCard("fr.vm." + i, box, names[i], about[i], tags[i], on == i, reserve) && !Mock)
                    {
                        if (modes != null) modes.Pick(i);
                        else if (i == 0) Voice(false);
                        else if (i == 1) Voice(true);
                    }
                    if (i >= 2)
                    {
                        string rowId = i == 2 ? "custom_voice_setup" : "voice_guide";
                        if (GlassSheetKit.Key(ui, "fr.vmact." + i, R(box.Right - 58, box.Y + 10, 50, 24), i == 2 ? "SET UP" : "GUIDE") && !Mock)
                        {
                            GlassRow act = Row(rowId);
                            if (act != null && act.Press != null) act.Press();
                        }
                    }
                    ui.EndRise();
                }
                ui.BeginRise(playKey, 4, dir, GlassMoves.RiseX);
                Rule(g, "FREE VOICE", 220);
                string[] voices = VoiceNames();
                int at = 0;
                string current = Mock ? voices[0] : capri.FreeStyleName;
                for (int i = 0; i < voices.Length; i++) if (voices[i] == current) at = i;
                int step = ui.Picker("fr.voice", R(0, 242, 330, 30), voices[at]);
                if (step != 0 && !Mock) Style(voices[(at + step + voices.Length) % voices.Length]);
                if (ui.Button("fr.hear", R(338, 242, 100, 30), "HEAR", GlassButton.KSmall) && !Mock) Style(voices[at]);
                Rule(g, "HER SPEAKER", 286);
                GlassRow speaker = Row("speaker");
                string[] options = speaker == null ? new string[] { "Default" } : speaker.Options();
                int index = speaker == null ? 0 : Math.Max(0, speaker.Index());
                int move = ui.Picker("fr.speaker", R(0, 308, 438, 30), Cut(options.Length == 0 ? "Default" : options[Math.Min(index, options.Length - 1)], 48));
                if (move != 0 && speaker != null && options.Length > 0 && speaker.Pick != null) speaker.Pick((index + move + options.Length) % options.Length);
                string note = Mock ? "Downloads while you pick." : capri.FreeVoiceAside;
                Para(g, "Her free voice: " + note, 0, 348, 438, 2, GlassSheetKit.Dim);
                ui.EndRise();
                return 400;
            }

            private float PageEars(GlassUi ui, double now)
            {
                GlassCanvas g = ui.G;
                ui.BeginRise(playKey, 0, dir, GlassMoves.RiseX);
                Rule(g, "YOUR MIC", 0);
                GlassRow mic = Row("mic");
                string[] options = mic == null ? new string[] { "Windows default" } : mic.Options();
                int index = mic == null ? 0 : Math.Max(0, mic.Index());
                string shown = Mock ? "Windows default" : capri.FirstRunMicName;
                int move = ui.Picker("fr.mic", R(0, 22, 318, 30), Cut(shown, 38));
                if (move != 0 && mic != null && options.Length > 0 && mic.Pick != null) mic.Pick((index + move + options.Length) % options.Length);
                bool testing = !Mock && owner.MicTesting;
                if (ui.Button("fr.test", R(326, 22, 112, 30), testing ? "STOP" : "TEST MIC", testing ? GlassButton.KRed : GlassButton.CtaSmall)) TestMic();
                bool listen = !Mock && capri.ListenCapriOn;
                if (ui.Check("fr.listen", R(0, 62, 0, 20), "Listen for Capri", listen) && !Mock) capri.FirstRunExtra(3);
                ui.EndRise();
                ui.BeginRise(playKey, 1, dir, GlassMoves.RiseX);
                Rule(g, "LEVEL", 100);
                float bw = (438 - 23 * 3) / 24f;
                for (int i = 0; i < 24; i++)
                {
                    float level = Mock ? (float)(.15 + .6 * Math.Abs(Math.Sin(i * .55 + now / 400))) * (i < 18 ? 1 : .4f) : levels[i];
                    float h = Math.Max(2, level * 40);
                    g.Fill(R(i * (bw + 3), 124 + 40 - h, bw, h), level > .02f ? GlassSheetKit.Cyan : Color.FromArgb(40, 60, 66));
                }
                string told = Told;
                if (!string.IsNullOrEmpty(told)) Para(g, Cut(told, 90), 0, 170, 438, 2, problem != null ? GlassSheetKit.Red : GlassSheetKit.Cyan);
                ui.EndRise();
                ui.BeginRise(playKey, 2, dir, GlassMoves.RiseX);
                Rule(g, "SAY " + (char)0x201C + "HEY CAPRI" + (char)0x201D, 206);
                RectangleF card = R(0, 228, 438, 56);
                ui.Card(card, heyHeard ? GlassSheetKit.A(GlassSheetKit.Cyan, .8f) : (Color?)null);
                RectangleF light = R(16, 248, 16, 16);
                g.Fill(GlassPath.Ellipse(light), heyHeard ? GlassSheetKit.Cyan : Color.FromArgb(70, 255, 95, 88));
                GlassSheetKit.Left(g, "HEY CAPRI", GlassSheetKit.H2, GlassSheetKit.Val, 44, 244);
                GlassSheetKit.Right(g, heyHeard ? "HEARD" : "LISTENING", GlassSheetKit.Stat, heyHeard ? GlassSheetKit.Cyan : GlassSheetKit.Dim, 422, 248);
                ui.EndRise();
                ui.BeginRise(playKey, 3, dir, GlassMoves.RiseX);
                Rule(g, "KEYS", 304);
                GlassSheetKit.Left(g, "TALK", GlassSheetKit.Stat, GlassSheetKit.Cyan, 0, 332);
                Caps(ui, "fr.cap.talk.", Mock ? "Ctrl + Alt + Space" : capri.TalkKeyName, 70, 328);
                GlassSheetKit.Left(g, "MUTE", GlassSheetKit.Stat, GlassSheetKit.Cyan, 0, 364);
                Caps(ui, "fr.cap.mute.", Mock ? "Ctrl + Alt + M" : capri.MuteKeyName, 70, 360);
                Para(g, "Nothing? Windows Settings > Privacy & security > Microphone.", 0, 396, 438, 2, GlassSheetKit.Dim);
                ui.EndRise();
                return 440;
            }

            private float PageDiscord(GlassUi ui)
            {
                GlassCanvas g = ui.G;
                DiscordCompanion.View v = bot;
                ui.BeginRise(playKey, 0, dir, GlassMoves.RiseX);
                RectangleF logo = R(0, 0, 56, 56);
                g.Fill(GlassPath.CutBottomRight(logo, 9), Color.FromArgb(88, 101, 242));
                GlassIcons.Plain(g, "discord", R(11, 11, 34, 34), Color.White);
                GlassSheetKit.Left(g, "Bring Capri into your server", GlassSheetKit.H2, GlassSheetKit.Red, 70, 4);
                Para(g, "She uses the model and voice picked in the Mainframe.", 70, 28, 368, 2, GlassSheetKit.Dim);
                ui.EndRise();
                string[] steps = { "Create an application and a bot", "Copy the token from its Bot tab", "Paste it below and add her to a server" };
                for (int i = 0; i < 3; i++)
                {
                    ui.BeginRise(playKey, i + 1, dir, GlassMoves.RiseX);
                    RectangleF row = R(0, 72 + 40 * i, 438, 34);
                    GlassSheetKit.Card(g, row, 7, Color.FromArgb(50, 24, 10, 16), GlassSheetKit.A(GlassSheetKit.Border, .5f));
                    RectangleF num = R(8, row.Y + 7, 20, 20);
                    g.Inset(num, GlassSheetKit.Cyan, 1);
                    GlassSheetKit.Centre(g, (i + 1).ToString(), fNum, GlassSheetKit.Cyan, num);
                    GlassSheetKit.Left(g, steps[i], GlassSheetKit.Note, GlassSheetKit.Val, 38, row.Y + 9);
                    ui.EndRise();
                }
                ui.BeginRise(playKey, 4, dir, GlassMoves.RiseX);
                if (GlassSheetKit.Key(ui, "fr.portal", R(0, 200, 208, 24), "DISCORD DEVELOPER PORTAL", GlassSheetKit.Val, GlassSheetKit.A(GlassSheetKit.Border, .85f), true, 1) && !Mock)
                {
                    try { McpSignIn.Open(DiscordCompanion.Portal); problem = null; }
                    catch (System.ComponentModel.Win32Exception) { problem = "Windows could not open your browser."; }
                }
                Rule(g, "BOT TOKEN", 240);
                bool submitted;
                token = ui.Field("fr.token", R(0, 262, 318, 34), token, "Paste from Discord", false, true, out submitted);
                string text = GlassDiscordSheet.ConnectText(v.Saved, token);
                bool connect = GlassSheetKit.Key(ui, "fr.connect", R(326, 266, 112, 26), text, GlassSheetKit.Cyan, GlassSheetKit.A(GlassSheetKit.Cyan, .8f), false, v.Running ? .45f : 1);
                if ((connect || submitted) && !v.Running && !Mock && capri.DiscordBot != null)
                {
                    string value = token;
                    token = "";
                    capri.DiscordBot.Connect(value);
                    bot = capri.DiscordBot.Snapshot();
                }
                string line = problem ?? v.Status;
                if (!string.IsNullOrEmpty(line)) Para(g, line, 0, 304, 438, 3, problem != null || v.Problem ? GlassSheetKit.Red : GlassSheetKit.Cyan);
                GlassSheetKit.Left(g, v.Running ? "CONNECTED" : "NOT CONNECTED", GlassSheetKit.Stat, v.Running ? GlassSheetKit.Cyan : GlassSheetKit.Dim, 0, 360);
                if (GlassSheetKit.Key(ui, "fr.forget", R(372, 354, 66, 24), "FORGET", GlassSheetKit.Val, GlassSheetKit.A(GlassSheetKit.Border, .85f), false, v.Saved ? 1 : .45f) && !Mock && capri.DiscordBot != null) { capri.DiscordBot.Stop(true); bot = capri.DiscordBot.Snapshot(); }
                ui.EndRise();
                return 396;
            }

            private static GlassImage stand;
            private static bool standTried;

            private static GlassImage Stand()
            {
                if (stand != null || standTried) return stand;
                standTried = true;
                try
                {
                    Bitmap art = CompanionArt.Sprite("Capri.Sprite.idle.png");
                    if (art == null) return null;
                    int cellW = Mods.MoveCell.Width;
                    int frameW = cellW > 0 && cellW <= art.Width ? cellW : Math.Min(art.Width, art.Height);
                    Bitmap tinted = new Bitmap(frameW, art.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    for (int y = 0; y < art.Height; y++)
                        for (int x = 0; x < frameW; x++)
                        {
                            Color c = art.GetPixel(x, y);
                            if (c.A == 0) continue;
                            int light = (c.R * 3 + c.G * 6 + c.B) / 10;
                            int a = y % 3 == 0 ? c.A / 3 : c.A;
                            tinted.SetPixel(x, y, Color.FromArgb(a, 40 + light / 4, 170 + light / 3, 190 + light / 4));
                        }
                    art.Dispose();
                    stand = new GlassImage(tinted);
                }
                catch (Exception) { stand = null; }
                return stand;
            }

            private float PageHolo(GlassUi ui, double now)
            {
                GlassCanvas g = ui.G;
                ui.BeginRise(playKey, 0, dir, GlassMoves.RiseX);
                bool on = !Mock && capri.HologramOn;
                RectangleF demo = R(0, 0, 438, 112);
                GlassSheetKit.Card(g, demo, 10, Color.FromArgb(120, 6, 14, 24), GlassSheetKit.A(GlassSheetKit.Cyan, .5f));
                g.PushClip(demo);
                g.Fill(demo, GlassSheetKit.Scan, demo);
                GlassImage art = Stand();
                if (art != null)
                {
                    float h = 96, w = h * art.Width / art.Height;
                    g.Image(art, R(demo.X + 24, demo.Y + 8, w, h), .9f);
                }
                else g.Fill(R(40, 14, 70, 90), Color.FromArgb(60, 94, 240, 246));
                float slide = (float)((now % 4000) / 700.0);
                slide = Math.Min(1, slide);
                float px = 22 + GlassEase.Out.At(slide) * 70;
                GlassIcons.Plain(g, "ptr", R(px, 44, 20, 20), Color.White);
                GlassSheetKit.Left(g, on ? "HOLOGRAM ON" : "HOLOGRAM OFF", GlassSheetKit.Label, GlassSheetKit.Lbl, 136, 28);
                GlassSheetKit.Left(g, on ? "CLICKS GO THROUGH HER" : "SHE TAKES CLICKS", fBig, on ? GlassSheetKit.Cyan : GlassSheetKit.Red, 136, 46);
                GlassSheetKit.Left(g, "Try it: HOLOGRAM below.", GlassSheetKit.Note, GlassSheetKit.Dim, 136, 70);
                g.Pop();
                ui.EndRise();
                ui.BeginRise(playKey, 1, dir, GlassMoves.RiseX);
                Rule(g, "THE WAY BACK", 130);
                string[] steps = { "Turn it on below. She floats as a hologram.", "Right-click her, then Hologram, to turn it off.", "The tray icon has Hologram too." };
                for (int i = 0; i < 3; i++)
                {
                    float y = 154 + 30 * i;
                    RectangleF num = R(0, y, 20, 20);
                    g.Inset(num, GlassSheetKit.Cyan, 1);
                    GlassSheetKit.Centre(g, (i + 1).ToString(), fNum, GlassSheetKit.Cyan, num);
                    GlassSheetKit.Left(g, steps[i], GlassSheetKit.Note, GlassSheetKit.Val, 30, y + 2);
                }
                ui.EndRise();
                ui.BeginRise(playKey, 2, dir, GlassMoves.RiseX);
                RectangleF row = R(0, 260, 438, 44);
                GlassSheetKit.Card(g, row, 8, Color.FromArgb(60, 24, 10, 16), GlassSheetKit.A(GlassSheetKit.Border, .6f));
                GlassSheetKit.Left(g, "CAPRI", GlassSheetKit.Pn, GlassSheetKit.Val, 14, 273);
                if (ui.DotButton("fr.holo", R(300, 266, 126, 32), on ? "HOLOGRAM ON" : "HOLOGRAM OFF", on) && !Mock) capri.ToggleHologram();
                GlassSheetKit.Left(g, "TRAY", GlassSheetKit.Stat, GlassSheetKit.Dim, 0, 322);
                GlassSheetKit.Left(g, "Right-click the tray icon for Hologram.", GlassSheetKit.Note, GlassSheetKit.Dim, 70, 320);
                GlassSheetKit.Left(g, "FRAME", GlassSheetKit.Stat, GlassSheetKit.Dim, 0, 352);
                Caps(ui, "fr.cap.frame.", Mock ? "Ctrl + Alt + F" : capri.FrameKeyName, 70, 348);
                ui.EndRise();
                return 390;
            }

            private float PageLite(GlassUi ui)
            {
                GlassCanvas g = ui.G;
                ui.BeginRise(playKey, 0, dir, GlassMoves.RiseX);
                GlassRow lite = Row("lite");
                bool on = lite != null && lite.On != null && lite.On();
                RectangleF box = R(0, 0, 438, 64);
                if (ui.BrainCard("fr.lite", box, on ? "LITE MODE ON" : "LITE MODE OFF", "Her brain stays off. Lighter drawing.", null, on) && lite != null && lite.Flip != null) lite.Flip();
                ui.EndRise();
                ui.BeginRise(playKey, 1, dir, GlassMoves.RiseX);
                string[] facts = { "Her brain on this PC stays off", "She draws lighter", "She uses her free voice" };
                for (int i = 0; i < 3; i++) GlassSheetKit.Left(g, "- " + facts[i], GlassSheetKit.Note, GlassSheetKit.Val, 0, 84 + 22 * i);
                ui.EndRise();
                ui.BeginRise(playKey, 2, dir, GlassMoves.RiseX);
                Rule(g, "CAPRI USES NOW", 164);
                ui.Card(R(0, 186, 438, 112));
                string[] text = new string[3];
                float[] her = new float[3], rest = new float[3];
                UseView view = use;
                if (view != null) GlassHome.Numbers(view, text, her, rest);
                else if (Mock) { text[0] = "1.6%"; text[1] = "500 MB"; text[2] = "2%"; her[0] = 1.6f; rest[0] = 20.4f; her[1] = 3.1f; rest[1] = 46.9f; her[2] = 2f; rest[2] = 9f; }
                else { text[0] = text[1] = text[2] = "-"; }
                string[] names = { "CPU", "RAM", "GPU" };
                for (int i = 0; i < 3; i++)
                {
                    float y = 200 + 32 * i;
                    GlassSheetKit.Left(g, names[i], GlassSheetKit.Stat, GlassSheetKit.Dim, 14, y);
                    GlassSheetKit.Right(g, text[i], GlassSheetKit.Mt, GlassSheetKit.Val, 424, y);
                    ui.Mini(R(14, y + 16, 410, 4), her[i], rest[i], Color.FromArgb(120, 255, 95, 88));
                }
                if (ui.Button("fr.resources", R(0, 314, 150, 30), "RESOURCES", GlassButton.KSmall)) OpenResources();
                ui.EndRise();
                return 360;
            }

            private void OpenResources()
            {
                if (Mock) return;
                MainframeGlass window = MainframeGlass.VisibleWindow;
                if (window != null) { window.OpenSheet("resources"); return; }
                owner.Restore();
                window = MainframeGlass.VisibleWindow;
                if (window != null) window.OpenSheet("resources");
            }

            private float PageExtras(GlassUi ui)
            {
                GlassCanvas g = ui.G;
                string[] names = { "Watch my screen", "Comment on my games", "Clip my games" };
                string[] notes = { "I glance at your screen and comment. Costs a little on a paid brain.", "I talk about your game as you play. Costs a little on a paid brain.", "I keep your last two minutes of game. Say " + (char)0x201C + "clip that" + (char)0x201D + " to save it." };
                for (int i = 0; i < 3; i++)
                {
                    ui.BeginRise(playKey, i, dir, GlassMoves.RiseX);
                    float y = i * 84;
                    bool on = !Mock && capri.FirstRunExtraOn(i);
                    if (ui.Check("fr.extra." + i, R(0, y, 438, 22), names[i], on) && !Mock) FlipExtra(i);
                    Para(g, notes[i], 26, y + 28, 412, 3, GlassSheetKit.Dim);
                    ui.EndRise();
                }
                ui.BeginRise(playKey, 3, dir, GlassMoves.RiseX);
                Para(g, "Right-click me any time for the Mainframe, Help and the Discord.", 0, 268, 438, 2, GlassSheetKit.Val);
                ui.EndRise();
                return 310;
            }

            private float PageJob(GlassUi ui)
            {
                GlassCanvas g = ui.G;
                int count = offered == null ? 0 : offered.Length;
                if (JobPicked >= count) JobPicked = 0;
                for (int i = 0; i < count; i++)
                {
                    ui.BeginRise(playKey, i, dir, GlassMoves.RiseX);
                    if (ui.BrainCard("fr.job." + i, R(0, i * 52, 438, 44), offered[i].Label.ToUpperInvariant(), Cut(offered[i].Said, 64), null, JobPicked == i)) PickJob(i);
                    ui.EndRise();
                }
                float y = count * 52 + 8;
                ui.BeginRise(playKey, count, dir, GlassMoves.RiseX);
                bool submitted;
                string typed = ui.Field("fr.own", R(0, y, 438, 34), OwnJob, Onboarding.OwnCue, false, out submitted);
                if (typed != OwnJob) { OwnJob = typed; if (typed.Length > 0) JobPicked = -1; }
                if (!string.IsNullOrEmpty(problem)) Para(g, problem, 0, y + 42, 438, 2, GlassSheetKit.Red);
                ui.EndRise();
                return y + 80;
            }

            private float PageDone(GlassUi ui)
            {
                GlassCanvas g = ui.G;
                string brain = Mock ? "ON THIS PC" : BrainSkipped ? "NONE YET" : Picked == FirstRun.NoAi ? "NO AI" : BrainReady ? "ONLINE" : BrainComing ? "COMING DOWN" : "NOT SET";
                string voice = Mock ? "HER FREE VOICE" : capri.GlassHomeVoice().ToUpperInvariant();
                string ears = Mock ? "WINDOWS DEFAULT" : capri.FirstRunMicName.ToUpperInvariant();
                string discord = !discordIn ? "NOT INCLUDED" : bot.Running ? "CONNECTED" : "NOT CONNECTED";
                string holo = !Mock && capri.HologramOn ? "ON" : "OFF";
                string[] names = { "BRAIN", "VOICE", "EARS", "DISCORD", "HOLOGRAM" };
                string[] values = { brain, voice, Cut(ears, 24), discord, holo };
                for (int i = 0; i < 5; i++)
                {
                    ui.BeginRise(playKey, i, dir, GlassMoves.RiseX);
                    RectangleF row = R(0, i * 34, 438, 28);
                    GlassSheetKit.Card(g, row, 6, Color.FromArgb(50, 24, 10, 16), GlassSheetKit.A(GlassSheetKit.Border, .5f));
                    GlassSheetKit.Left(g, names[i], GlassSheetKit.Stat, GlassSheetKit.Dim, 12, row.Y + 8);
                    GlassSheetKit.Right(g, values[i], GlassSheetKit.Mt, GlassSheetKit.Cyan, 426, row.Y + 8);
                    ui.EndRise();
                }
                ui.BeginRise(playKey, 5, dir, GlassMoves.RiseX);
                if (ui.Button("fr.help", R(0, 190, 150, 30), "OPEN HELP", GlassButton.KSmall) && !Mock)
                {
                    Finish(false, true);
                    MainframeGlass window = MainframeGlass.VisibleWindow;
                    if (window != null) GlassHome.GoSettings(window, "help");
                }
                ui.EndRise();
                return 240;
            }

            internal static IGlassScene Shot(string name)
            {
                if (name == null || !name.StartsWith("setup-", StringComparison.OrdinalIgnoreCase)) return null;
                string tail = name.Substring(6).ToLowerInvariant();
                int[] screens = { FirstRun.Get, FirstRun.Pick, FirstRun.Me, FirstRun.Voice, FirstRun.Ears, FirstRun.DiscordStep, FirstRun.Holo, FirstRun.Lite, FirstRun.Extras, FirstRun.Job, FirstRun.Done, FirstRun.Key, FirstRun.Plan, FirstRun.Online, FirstRun.Alone, FirstRun.Wait };
                int n;
                if (!int.TryParse(tail, out n) || n < 1 || n > screens.Length) return null;
                FirstRunView view = new FirstRunView(null);
                view.Settled = true;
                view.Picked = FirstRun.Luna;
                view.Go(screens[n - 1]);
                return view;
            }
        }
    }

    internal partial class Companion
    {
        private Mainframe.FirstRunCard firstRun;
        // No settings file when she started: a brand new install, the only kind that gets the card. An update always has one.
        private bool freshInstall;
        // Stand-ins for the smoke test: her brain's download, the clipboard and a plan.
        internal Action FirstRunSetUp;
        internal Action FirstRunUseLuna;
        internal Func<string> FirstRunPaste = delegate
        {
            try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; }
            catch (System.Runtime.InteropServices.ExternalException) { return null; }
        };
        internal Action<string> FirstRunUsePlan;
        internal Func<bool> FirstRunLanding;

        internal bool FirstRunShowing { get { return firstRun != null && !firstRun.IsDisposed && !firstRun.Finished; } }

        // A new install, or one that quit with the card still open. An update never gets it: it has a settings file, and an
        // install that's finished with the card or skipped it has its step at 0.
        private bool WantsFirstRun()
        {
            return WantsFirstRun(preferences, freshInstall, Program.StartedFresh);
        }

        internal static bool WantsFirstRun(Preferences saved, bool fresh, bool startedFresh)
        {
            return saved.Welcomed ? saved.FirstRunStep > 0 : fresh && !startedFresh;
        }

        // At her first launch: she wanders now and then (the new install default since 31 Oct), the card's first step is kept
        // at once so quitting before it shows still brings it back, and it opens once she's arrived, where her hello would be.
        private void StartFirstRun()
        {
            bool resumed = preferences.Welcomed;
            if (!resumed)
            {
                preferences.Welcomed = true;
                preferences.FirstRunStep = FirstRun.Get;
                preferences.FirstRunPick = FirstRun.Luna;
                SetWanderLevel(1);
                nextWander = -1;
                SavePreferences();
            }
            int step = preferences.FirstRunStep, pick = preferences.FirstRunPick;
            ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(GreetPause); Post(delegate { OpenWhenLanded(step, pick, resumed, 0); }); });
        }

        // The card goes beside where she ends up, so it waits for her arrival and her drop onto the taskbar, a few seconds at most.
        private void OpenWhenLanded(int step, int pick, bool resumed, int waited)
        {
            if (quitting || IsDisposed) return;
            bool landing = FirstRunLanding != null ? FirstRunLanding() : falling || spawnFall || dropAfter || clip == arrive;
            if (waited < 6000 && landing)
            {
                ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(150); Post(delegate { OpenWhenLanded(step, pick, resumed, waited + 150); }); });
                return;
            }
            OpenFirstRun(step, pick, resumed);
        }

        internal Mainframe.FirstRunCard OpenFirstRun(int step, int pick, bool resumed, float scale = 0)
        {
            Said.Know(FirstRun.Lines);
            if (FirstRunShowing) firstRun.Dispose();
            // Picking up after a quit: her brain-online screen has had its turn, and the free key page isn't opened again.
            int screen = step == FirstRun.Online ? FirstRun.Voice : step < FirstRun.Pick || step > FirstRun.Done ? FirstRun.Get : step;
            if (pick < FirstRun.Free || pick > FirstRun.Luna) pick = FirstRun.Luna;
            if (screen == FirstRun.Wait && pick == FirstRun.Local && (engine.Installed() != null || brain.Model != null)) { FirstRunDone(false); return null; }
            firstRun = mainframe.NewFirstRun(scale);
            firstRun.Picked = pick;
            // On a screen too narrow for the card beside her and her bubble, she steps aside just enough first.
            if (!testing)
            {
                Rectangle area = Screen.FromRectangle(Bounds).WorkingArea;
                int bubbleLeft, bubbleRight;
                BubbleSpan(area, out bubbleLeft, out bubbleRight);
                int aside = Mainframe.FirstRunCard.Nudge(Bounds, bubbleLeft, bubbleRight, area, firstRun.Width, firstRun.Unit);
                if (aside != 0) { anchor = new Point(anchor.X + aside, anchor.Y); Location = anchor; }
            }
            if (resumed) firstRun.Resume(screen);
            firstRun.Begin(screen, pick, resumed);
            firstRun.Show();
            return firstRun;
        }

        internal void FirstRunAt(int screen, int pick)
        {
            if (firstRun == null) return;
            preferences.FirstRunStep = screen;
            preferences.FirstRunPick = pick;
            SavePreferences();
        }

        // Her line for the card's screen, in their language once it's translated. It waits for nothing: a new screen's line
        // replaces the last one. While they're typing to her or in a voice chat she keeps quiet.
        internal void FirstRunSay(string line)
        {
            if (typer.Visible || InChat || quitting) return;
            if (hidden) SetHidden(false);
            heard = "first run";
            box.Prompt = "";
            remarkTicket = ++asking;
            Answer(remarkTicket, line, TalkState.Talking);
        }

        // Her new brain said hi (Greet): the card shows BRAIN ONLINE.
        private void FirstRunBrainOnline()
        {
            if (FirstRunShowing) firstRun.BrainOnline();
        }

        internal void FirstRunGreet() { Greet(); }

        // Starts her own brain's download, or false while she hasn't finished looking at this PC.
        internal bool FirstRunLocal()
        {
            if (SettingUp) return true;
            if (FirstRunSetUp == null && (machine == null || fit == null)) return false;
            if (brain.Model != null) return true;
            if (FirstRunSetUp != null) FirstRunSetUp();
            else SetUpBrain();
            return true;
        }

        internal void FirstRunLuna()
        {
            if (FirstRunUseLuna != null) { FirstRunUseLuna(); return; }
            ConnectLuna();
        }

        // The key goes where its kind belongs: a free one under MEDIUM, a paid one under MAX, with no Move to MAX step.
        internal string FirstRunConnect(string key)
        {
            string kind = Cloud.KindOf(key);
            if (kind == null) return key.StartsWith("sk-nous-", StringComparison.Ordinal) ? "Nous Portal keys aren't supported yet." : BetterModels.OpenCodeLegacyKey(key) ? Brain.Brief(Brain.OldGoKey) : Brain.NotAKey;
            ConnectText(key, Cloud.MediumKind(kind) ? 1 : 2);
            return null;
        }

        internal void FirstRunPlan(string kind)
        {
            if (FirstRunUsePlan != null) FirstRunUsePlan(kind);
            else UsePlan(kind);
        }

        internal void FirstRunPage(int provider) { OpenPage(provider == 1 ? FreeKeyPage : provider == 2 ? RouterKeyPage : GeminiKeyPage); }

        internal string FirstRunClipboard() { return FirstRunPaste(); }

        internal void FirstRunVoice(bool free)
        {
            if (free) Unsilence();
            else Silence(false);
        }

        internal bool FirstRunExtraOn(int row) { return row == 0 ? Watching : row == 1 ? CommentPace == Commentary.Chatty : row == 2 ? ClipsOn : ListenCapriOn; }

        internal void FirstRunExtra(int row)
        {
            if (row == 0) ToggleWatch();
            else if (row == 1) { SetCommentPace(CommentPace == Commentary.Chatty ? 0 : 2); mainframe.Sync(); }
            else if (row == 2) ToggleClips();
            else ToggleListenCapri();
        }

        internal void FirstRunType() { if (!typer.Visible) OpenTyper(); }

        private int nameHeard;

        internal int HeyHeard { get { return wakeHeard + nameHeard; } }

        internal void FirstRunSite(int which) { OpenPage(which == 0 ? SitePage : ReleasesPage); }

        private string firstJob;
        private bool namedOnCard;

        internal string FirstJobWaiting { get { return firstJob; } }

        internal string FreeStyleName { get { return LocalVoice.Find(preferences.VoiceStyle).Name; } }

        internal void FirstRunStyle(string name)
        {
            if (FreeStyleName == name && !preferences.HdVoice) { HearVoiceStyle(); return; }
            ChooseVoiceStyle(name);
            mainframe.Sync();
        }

        internal int FirstRunLookNow { get { return Onboarding.LookOf(ModList.ColoursNow); } }

        internal string FirstRunLook(int which)
        {
            if (which < 0 || which >= Onboarding.Looks.Length) return null;
            try { ModList.UseColours(Onboarding.Looks[which].Colours); }
            catch (ModException error) { return error.Message; }
            catch (System.IO.IOException error) { return Brain.Brief(error.Message) ?? "Couldn't save that look."; }
            catch (UnauthorizedAccessException) { return "Couldn't save that look."; }
            mainframe.Sync();
            return null;
        }

        internal void FirstRunMods()
        {
            mainframe.Restore();
            mainframe.ShowMods(true);
        }

        internal void FirstRunName(string typed)
        {
            string name = Brain.Nick(typed);
            namedOnCard = name.Length > 0;
            if ((Brain.Nickname ?? "") == name) return;
            Brain.Nickname = name.Length == 0 ? null : name;
            preferences.Nickname = Brain.Nickname;
            SavePreferences();
            mainframe.Sync();
        }

        internal void FirstRunJob(string job, bool now)
        {
            job = Onboarding.Job(job);
            if (job == null) return;
            if (!now) { firstJob = job; return; }
            firstJob = null;
            if (hidden) SetHidden(false);
            Hear(job);
        }

        // The card's done, finished or skipped (Lachy, 12 Nov: Skip all ends the whole thing). With a brain, or hers on its way,
        // or with No AI picked, she just stands there ready; with none, the Mainframe opens on Set up her brain so they can see
        // where to get one.
        // EXTRAS never pops up after it. Her news and holiday lines wait for her hello, which the card stood in for.
        internal void FirstRunDone(bool brainComing, bool openMainframe = false)
        {
            firstRun = null;
            preferences.FirstRunStep = FirstRun.None;
            SavePreferences();
            greetTried = true;
            if (openMainframe || (!brainComing && brain.Model == null && !preferences.NoAi)) mainframe.Restore();
        }

        // NO AI on the card: No AI goes on, and her voice and ears, which only a brain's replies and their talking need, stop coming
        // down. Picking a voice under VOICE still gets hers.
        internal void FirstRunNoAi()
        {
            SetNoAi(true);
            if (SettingUpVoice) CancelFreeVoice();
            if (settingUpEars) parakeet.Cancel = true;
        }

        private void FirstRunKeyProblem(string problem) { if (FirstRunShowing) firstRun.KeyProblem(problem); }

        internal void FirstRunGone(Mainframe.FirstRunCard card) { if (firstRun == card) firstRun = null; }

        // Where her bubble reaches across, left to right, for a line as short as the card's: it hangs off her head the way
        // SpeechBox.Render puts it.
        internal void BubbleSpan(Rectangle area, out int left, out int right) { BubbleSpan(Head(), TalkScale(), area, out left, out right); }

        internal static void BubbleSpan(Point head, float s, Rectangle area, out int left, out int right)
        {
            s = Math.Min(s, Math.Min(area.Width / 160f, area.Height / 150f));
            float panel = SpeechBox.PanelWidth(s), margin = 12 * s;
            int width = (int)Math.Ceiling(panel + margin * 2);
            left = Math.Max(area.Left, Math.Min(area.Right - width, (int)(head.X - margin - panel * 0.7f)));
            right = left + width;
        }

        internal string FitName { get { return fit == null ? null : fit.Name; } }
        internal string FitSize { get { return fit == null ? null : fit.Download; } }

        // At 50 Mbps, which is what the site's times assume.
        internal string FitMinutes { get { return fit == null ? "about 8 min" : "about " + Math.Max(1, (int)Math.Round(fit.Size / 6.25e6 / 60)) + " min"; } }

        internal string BrainModel { get { return brain.Model; } }
        internal bool Met { get { return preferences.Met; } }
        internal bool FreeVoiceIn { get { return kokoro.Installed; } }

        internal string FreeVoiceAmount
        {
            get
            {
                long total = voiceTotal > 0 ? voiceTotal : LocalVoice.PackSize;
                return Engine.Amount(SettingUpVoice ? voiceGot : 0) + " of " + Engine.Amount(total);
            }
        }

        internal string FreeVoiceAside { get { return kokoro.Installed ? "ready" : SettingUpVoice ? FreeVoiceAmount : Engine.Amount(voiceTotal > 0 ? voiceTotal : LocalVoice.PackSize) + " download"; } }

        internal float FreeVoiceShare { get { long total = voiceTotal > 0 ? voiceTotal : LocalVoice.PackSize; return total <= 0 ? 0 : Math.Min(1f, voiceGot / (float)total); } }

        internal string FirstRunBrainName
        {
            get
            {
                Cloud remote = brain.Remote;
                if (remote != null && remote.Kind != "local") return remote.Name + " · " + (remote.Luna ? "built-in free" : remote.Plan ? "your plan" : Cloud.MediumKind(remote.Kind) ? "free key" : "your key");
                return (brain.Model ?? "My brain") + " · on this PC";
            }
        }

        internal string FirstRunTierName { get { return preferences.Tier == 1 ? "Free tier" : preferences.Tier == 2 ? "Paid" : "Local"; } }

        internal string FirstRunMicName
        {
            get
            {
                string id = preferences.Mic;
                if (string.IsNullOrEmpty(id)) return "Windows default";
                Mic found = Ears.Find(id, HearingMics);
                return found != null ? found.Name : "Windows default";
            }
        }
    }
}
