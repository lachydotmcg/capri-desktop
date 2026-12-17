using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Preferences
    {
        // Live Speedrun Timer HUD overlay showing real millisecond decision timings and parallel lanes.
        [DataMember(EmitDefaultValue = false)] public bool SpeedrunHud;
        // Turbo Hands removes slow decorative mouse glide and per-character typing delays, preferring direct UIA patterns.
        [DataMember(EmitDefaultValue = false)] public bool TurboHands;
        // Rapid Voice tightens mic endpointing (300 ms), keeps ears hot with no repeat wake word, and routes fast commands directly.
        [DataMember(EmitDefaultValue = false)] public bool RapidVoice;
    }

    internal enum SpeedrunLaneState { Queued, Running, Done, Held, Failed }

    internal sealed class SpeedrunLaneSnapshot
    {
        internal string Label;
        internal string Action;
        internal SpeedrunLaneState State;
        internal double ElapsedMs;
        internal double LastDecisionMs;
        internal int Steps;
        internal bool DirectUia;
    }

    internal sealed class SpeedrunSnapshot
    {
        internal string Badge;
        internal string Summary;
        internal string VoiceHeard;
        internal double VoiceSttMs;
        internal double ReflexMs;
        internal int QueuedCount;
        internal string ActiveState;
        internal double ElapsedMs;
        internal double AvgDecisionMs;
        internal int TotalSteps;
        internal bool Running;
        internal bool AllDone;
        internal bool AnyFailed;
        internal float Opacity = 1f;
        internal readonly List<SpeedrunLaneSnapshot> Lanes = new List<SpeedrunLaneSnapshot>();
    }

    // Native Capri Glass live Speedrun Timer HUD: click-through, non-activating, top-right overlay
    // showing real stopwatch elapsed time, per-step Nemotron decision latency (ms), and parallel lanes.
    internal static class SpeedrunHud
    {
        private static readonly object gate = new object();
        private static Control owner;
        private static SpeedrunWindow window;
        private static volatile bool enabled;
        private static volatile bool forced;

        private static readonly Stopwatch master = new Stopwatch();
        private static readonly Stopwatch holdClock = new Stopwatch();
        private static string badge = "FAST HANDS";
        private static string summary = "";
        private static string voiceHeard = "";
        private static double voiceSttMs;
        private static double reflexMs;
        private static int queuedCount;
        private static string activeState = "";
        private static double elapsedBaseMs;
        private static string pendingVoiceHeard = "";
        private static double pendingVoiceSttMs;
        private static int pendingVoiceTick;
        private static bool running;
        private static bool finished;
        private static double frozenMs;
        private static double decisionSumMs;
        private static int decisionCount;
        private static int totalSteps;
        private static readonly List<LaneTrack> lanes = new List<LaneTrack>();

        private sealed class LaneTrack
        {
            internal string Label;
            internal string Action;
            internal SpeedrunLaneState State;
            internal readonly Stopwatch Clock = new Stopwatch();
            internal double FrozenMs;
            internal double LastDecisionMs;
            internal int Steps;
            internal bool DirectUia;
        }

        internal static bool Enabled
        {
            get { return enabled || forced; }
            set
            {
                enabled = value;
                if (!Enabled) Hide();
            }
        }

        internal static bool Forced
        {
            get { return forced; }
            set { forced = value; }
        }

        internal static void Attach(Control control)
        {
            owner = control;
        }

        internal static void NoteVoice(string transcript, double sttMs, int queued = 0)
        {
            if (!Enabled) return;
            lock (gate)
            {
                pendingVoiceHeard = Shorten(transcript, 46);
                pendingVoiceSttMs = Math.Max(0, sttMs);
                pendingVoiceTick = Environment.TickCount;
                queuedCount = Math.Max(0, queued);
                if (!running)
                {
                    voiceHeard = pendingVoiceHeard;
                    voiceSttMs = pendingVoiceSttMs;
                    reflexMs = 0;
                    elapsedBaseMs = voiceSttMs;
                    lanes.Clear();
                    LaneTrack lane = new LaneTrack { Label = "Voice", Action = "Routing command...", State = SpeedrunLaneState.Running };
                    lane.Clock.Start();
                    lanes.Add(lane);
                    badge = "RAPID VOICE";
                    summary = "";
                    running = true;
                    finished = false;
                    frozenMs = 0;
                    decisionSumMs = 0;
                    decisionCount = 0;
                    totalSteps = 0;
                    holdClock.Reset();
                    master.Restart();
                }
            }
            Show();
        }

        internal static void SetQueued(int queued)
        {
            if (!Enabled) return;
            lock (gate) queuedCount = Math.Max(0, queued);
        }

        internal static void SetActiveState(string state)
        {
            if (!Enabled) return;
            bool wake = false;
            lock (gate)
            {
                activeState = Shorten(state ?? "", 36);
                if (activeState.Length > 0) { holdClock.Reset(); wake = true; }
            }
            if (wake) Show();
        }

        internal static void StartVoiceReflex(string transcript, double sttMs, string label, string customBadge = null)
        {
            if (!Enabled) return;
            lock (gate)
            {
                pendingVoiceHeard = "";
                pendingVoiceSttMs = 0;
                voiceHeard = Shorten(transcript, 46);
                voiceSttMs = Math.Max(0, sttMs);
                reflexMs = 0;
                elapsedBaseMs = voiceSttMs;
                lanes.Clear();
                LaneTrack lane = new LaneTrack { Label = Shorten(label, 28), Action = Shorten(label, 38), State = SpeedrunLaneState.Running };
                lane.Clock.Start();
                lanes.Add(lane);
                badge = string.IsNullOrEmpty(customBadge) ? "RAPID VOICE · REFLEX" : customBadge.ToUpperInvariant();
                summary = "";
                running = true;
                finished = false;
                frozenMs = 0;
                decisionSumMs = 0;
                decisionCount = 0;
                totalSteps = 0;
                holdClock.Reset();
                master.Restart();
            }
            Show();
        }

        internal static void FinishVoiceReflex(string note, double execMs, int steps, bool held, bool directUia)
        {
            if (!Enabled) return;
            lock (gate)
            {
                reflexMs = Math.Max(0, execMs);
                totalSteps = Math.Max(1, steps);
                if (lanes.Count > 0)
                {
                    LaneTrack lane = lanes[0];
                    lane.DirectUia = directUia;
                    lane.Steps = totalSteps;
                    lane.Action = Shorten(note, 38);
                    lane.State = held ? SpeedrunLaneState.Held : SpeedrunLaneState.Done;
                    if (lane.Clock.IsRunning)
                    {
                        lane.Clock.Stop();
                        lane.FrozenMs = elapsedBaseMs + lane.Clock.Elapsed.TotalMilliseconds;
                    }
                }
                if (master.IsRunning)
                {
                    master.Stop();
                    frozenMs = elapsedBaseMs + Math.Max(execMs, master.Elapsed.TotalMilliseconds);
                }
                running = false;
                finished = true;
                summary = note ?? "";
                holdClock.Restart();
            }
        }

        private static void ConsumePendingVoiceLocked()
        {
            if (!string.IsNullOrEmpty(pendingVoiceHeard) && unchecked(Environment.TickCount - pendingVoiceTick) <= 3000)
            {
                voiceHeard = pendingVoiceHeard;
                voiceSttMs = pendingVoiceSttMs;
                elapsedBaseMs = voiceSttMs;
            }
            else
            {
                voiceHeard = "";
                voiceSttMs = 0;
                elapsedBaseMs = 0;
            }
            reflexMs = 0;
            pendingVoiceHeard = "";
            pendingVoiceSttMs = 0;
        }

        internal static void StartSingle(string label, string backendBadge)
        {
            if (!Enabled) return;
            lock (gate)
            {
                ConsumePendingVoiceLocked();
                lanes.Clear();
                LaneTrack lane = new LaneTrack { Label = Shorten(label, 28), Action = "Starting...", State = SpeedrunLaneState.Running };
                lane.Clock.Start();
                lanes.Add(lane);
                badge = (!string.IsNullOrEmpty(voiceHeard) ? "RAPID VOICE · " : "")
                    + (string.IsNullOrEmpty(backendBadge) ? "FAST HANDS" : backendBadge.ToUpperInvariant());
                summary = "";
                running = true;
                finished = false;
                frozenMs = 0;
                decisionSumMs = 0;
                decisionCount = 0;
                totalSteps = 0;
                holdClock.Reset();
                master.Restart();
            }
            Show();
        }

        internal static void StartParallel(IList<string> labels, string backendBadge)
        {
            if (!Enabled) return;
            lock (gate)
            {
                ConsumePendingVoiceLocked();
                lanes.Clear();
                if (labels != null)
                {
                    for (int i = 0; i < labels.Count; i++)
                    {
                        LaneTrack lane = new LaneTrack
                        {
                            Label = Shorten(labels[i], 22),
                            Action = "Scanning controls...",
                            State = SpeedrunLaneState.Running
                        };
                        lane.Clock.Start();
                        lanes.Add(lane);
                    }
                }
                int count = lanes.Count;
                badge = (count > 1 ? count + "x PARALLEL" : "FAST HANDS")
                    + (string.IsNullOrEmpty(backendBadge) ? "" : " · " + backendBadge.ToUpperInvariant());
                summary = "";
                running = true;
                finished = false;
                frozenMs = 0;
                decisionSumMs = 0;
                decisionCount = 0;
                totalSteps = 0;
                holdClock.Reset();
                master.Restart();
            }
            Show();
        }

        internal static void Step(int laneIndex, string action, double decisionMs, bool directUia)
        {
            if (!Enabled) return;
            lock (gate)
            {
                if (laneIndex < 0 || laneIndex >= lanes.Count) return;
                LaneTrack lane = lanes[laneIndex];
                lane.Action = Shorten(action, 38);
                lane.Steps++;
                totalSteps++;
                lane.DirectUia = directUia;
                if (decisionMs > 0)
                {
                    lane.LastDecisionMs = decisionMs;
                    decisionSumMs += decisionMs;
                    decisionCount++;
                }
            }
        }

        internal static void FinishLane(int laneIndex, SpeedrunLaneState state, string note)
        {
            if (!Enabled) return;
            lock (gate)
            {
                if (laneIndex < 0 || laneIndex >= lanes.Count) return;
                LaneTrack lane = lanes[laneIndex];
                lane.State = state;
                if (lane.Clock.IsRunning)
                {
                    lane.Clock.Stop();
                    lane.FrozenMs = lane.Clock.Elapsed.TotalMilliseconds;
                }
                if (!string.IsNullOrEmpty(note)) lane.Action = Shorten(note, 38);
            }
        }

        internal static void FinishAll(string note)
        {
            if (!Enabled) return;
            lock (gate)
            {
                if (master.IsRunning)
                {
                    master.Stop();
                    frozenMs = elapsedBaseMs + master.Elapsed.TotalMilliseconds;
                }
                for (int i = 0; i < lanes.Count; i++)
                {
                    if (lanes[i].Clock.IsRunning)
                    {
                        lanes[i].Clock.Stop();
                        lanes[i].FrozenMs = lanes[i].Clock.Elapsed.TotalMilliseconds;
                    }
                    if (lanes[i].State == SpeedrunLaneState.Running) lanes[i].State = SpeedrunLaneState.Done;
                }
                running = false;
                finished = true;
                summary = note ?? "";
                holdClock.Restart();
            }
        }

        internal static void Hide()
        {
            Post(delegate
            {
                if (window != null && !window.IsDisposed) window.Dismiss();
            });
        }

        internal static void Close()
        {
            Post(delegate
            {
                if (window != null && !window.IsDisposed)
                {
                    window.Close();
                    window.Dispose();
                }
                window = null;
            });
        }

        internal static SpeedrunSnapshot Capture()
        {
            lock (gate)
            {
                SpeedrunSnapshot snap = new SpeedrunSnapshot();
                snap.Badge = badge;
                snap.Summary = summary;
                snap.VoiceHeard = voiceHeard;
                snap.VoiceSttMs = voiceSttMs;
                snap.ReflexMs = reflexMs;
                snap.QueuedCount = queuedCount;
                snap.ActiveState = activeState;
                snap.Running = running;
                snap.TotalSteps = totalSteps;
                snap.AvgDecisionMs = decisionCount > 0 ? decisionSumMs / decisionCount : 0;
                snap.ElapsedMs = running ? elapsedBaseMs + master.Elapsed.TotalMilliseconds : frozenMs;
                bool allDone = lanes.Count > 0;
                bool anyFail = false;
                for (int i = 0; i < lanes.Count; i++)
                {
                    LaneTrack t = lanes[i];
                    if (t.State != SpeedrunLaneState.Done) allDone = false;
                    if (t.State == SpeedrunLaneState.Failed || t.State == SpeedrunLaneState.Held) anyFail = true;
                    snap.Lanes.Add(new SpeedrunLaneSnapshot
                    {
                        Label = t.Label,
                        Action = t.Action,
                        State = t.State,
                        ElapsedMs = t.Clock.IsRunning ? t.Clock.Elapsed.TotalMilliseconds : t.FrozenMs,
                        LastDecisionMs = t.LastDecisionMs,
                        Steps = t.Steps,
                        DirectUia = t.DirectUia
                    });
                }
                snap.AllDone = !running && finished && allDone;
                snap.AnyFailed = anyFail;
                if (!running && finished && string.IsNullOrEmpty(activeState))
                {
                    double held = holdClock.Elapsed.TotalSeconds;
                    if (held > 5.5)
                    {
                        float t = (float)Math.Max(0, 1.0 - (held - 5.5) / 0.6);
                        snap.Opacity = t;
                    }
                }
                return snap;
            }
        }

        private static void Show()
        {
            Post(delegate
            {
                if (window == null || window.IsDisposed) window = new SpeedrunWindow();
                window.Wake();
            });
        }

        private static void Post(Action action)
        {
            Control c = owner;
            if (c == null || !c.IsHandleCreated) return;
            if (!c.InvokeRequired) { action(); return; }
            try { c.BeginInvoke(action); } catch (InvalidOperationException) { }
        }

        private static string Shorten(string text, int max)
        {
            string s = (text ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
            while (s.IndexOf("  ", StringComparison.Ordinal) >= 0) s = s.Replace("  ", " ");
            return s.Length <= max ? s : s.Substring(0, Math.Max(1, max - 3)) + "...";
        }

        internal static string FormatSeconds(double ms)
        {
            double sec = Math.Max(0, ms) / 1000.0;
            return sec < 10.0
                ? sec.ToString("0.00", CultureInfo.InvariantCulture) + "s"
                : sec.ToString("00.00", CultureInfo.InvariantCulture) + "s";
        }

        // Pure GDI+ Glass renderer: zero external deps, exact GlassLook palette, crisp at 100%-200% DPI.
        internal static Bitmap Render(SpeedrunSnapshot snap, float scale)
        {
            if (snap == null) snap = new SpeedrunSnapshot { Badge = "FAST HANDS" };
            float s = Math.Max(0.75f, Math.Min(2.5f, scale));
            bool multi = snap.Lanes.Count > 1;
            bool hasVoice = !string.IsNullOrEmpty(snap.VoiceHeard);
            bool hasHold = !string.IsNullOrEmpty(snap.ActiveState);
            int pad = (int)Math.Round(10 * s);
            int panelW = (int)Math.Round((multi ? 428 : (hasVoice || hasHold) ? 396 : 348) * s);
            int headerH = (int)Math.Round(56 * s);
            int subH = (int)Math.Round(24 * s);
            int voiceH = hasVoice ? (int)Math.Round(24 * s) : 0;
            int holdH = hasHold ? (int)Math.Round(24 * s) : 0;
            int laneH = (int)Math.Round(38 * s);
            int lanesH = multi ? snap.Lanes.Count * laneH + (int)Math.Round(8 * s) : (int)Math.Round(30 * s);
            int panelH = headerH + subH + voiceH + holdH + lanesH + (int)Math.Round(10 * s);
            int bmpW = panelW + pad * 2;
            int bmpH = panelH + pad * 2;

            Bitmap bmp = new Bitmap(bmpW, bmpH, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                GlassLook.Quality(g);
                g.Clear(Color.Transparent);

                RectangleF box = new RectangleF(pad, pad, panelW, panelH);
                Color accent = snap.AllDone ? GlassLook.Gold : snap.AnyFailed ? GlassLook.Coral : GlassLook.Cyan;
                int alphaScale = (int)Math.Round(Math.Max(0f, Math.Min(1f, snap.Opacity)) * 255f);
                if (alphaScale <= 2) return bmp;

                using (GraphicsPath shape = GlassLook.Cut(box, 0, 14 * s, 10 * s, 0))
                {
                    // Subtle outer drop shadow for legibility over bright white Chrome/Settings windows.
                    using (GraphicsPath shadow = GlassLook.Cut(new RectangleF(box.X, box.Y + 3 * s, box.Width, box.Height), 0, 14 * s, 10 * s, 0))
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(Math.Min(110, alphaScale), 8, 3, 5)))
                        g.FillPath(sb, shadow);

                    using (LinearGradientBrush bg = new LinearGradientBrush(box,
                        Color.FromArgb((int)(236 * snap.Opacity), GlassLook.Base),
                        Color.FromArgb((int)(242 * snap.Opacity), GlassLook.Wine),
                        LinearGradientMode.Vertical))
                    {
                        g.FillPath(bg, shape);
                    }

                    // Subtle top highlight sheen matching GlassLook panels.
                    using (LinearGradientBrush sheen = new LinearGradientBrush(
                        new RectangleF(box.X, box.Y, box.Width, 42 * s),
                        Color.FromArgb((int)(34 * snap.Opacity), accent),
                        Color.FromArgb(0, accent),
                        LinearGradientMode.Vertical))
                    {
                        g.SetClip(shape);
                        g.FillRectangle(sheen, box.X, box.Y, box.Width, 42 * s);
                        g.ResetClip();
                    }

                    using (Pen rim = new Pen(Color.FromArgb((int)(210 * snap.Opacity), accent), Math.Max(1f, 1.5f * s)))
                        g.DrawPath(rim, shape);
                }

                // Header row: left status dot + badge pill, right big zero-jitter monospace stopwatch.
                float innerX = box.X + 14 * s;
                float innerW = box.Width - 28 * s;
                float topY = box.Y + 12 * s;

                float dot = 8 * s;
                using (SolidBrush dotBrush = new SolidBrush(Color.FromArgb(alphaScale, accent)))
                    g.FillEllipse(dotBrush, innerX, topY + 11 * s, dot, dot);

                Font fBadge = GlassLook.Label(12.5f * s);
                Font fClock = GlassLook.Mono(26f * s);
                Font fStat = GlassLook.Mono(11f * s);
                Font fLaneTitle = GlassLook.Label(13f * s);
                Font fLaneSub = GlassLook.Semi(11.5f * s);

                string badgeText = snap.AllDone ? "DONE · " + (snap.Badge ?? "FAST HANDS") : (snap.Badge ?? "FAST HANDS");
                string clockText = FormatSeconds(snap.ElapsedMs);
                float clockW = Math.Max(108 * s, GlassLook.Measure(g, clockText, fClock) + 8 * s);
                RectangleF badgeRect = new RectangleF(innerX + 14 * s, topY + 4 * s, innerW - clockW - 18 * s, 24 * s);
                DrawEllipsis(g, badgeText, fBadge, badgeRect, Color.FromArgb(alphaScale, accent), StringAlignment.Near);

                RectangleF clockRect = new RectangleF(box.Right - 14 * s - clockW, topY - 2 * s, clockW, 36 * s);
                DrawEllipsis(g, clockText, fClock, clockRect, Color.FromArgb(alphaScale, GlassLook.White), StringAlignment.Far);

                // Divider under header.
                float divY = box.Y + headerH;
                using (Pen div = new Pen(Color.FromArgb((int)(72 * snap.Opacity), GlassLook.Border), Math.Max(1f, s)))
                    g.DrawLine(div, innerX, divY, innerX + innerW, divY);

                // Subheader telemetry strip (real voice STT ms + action/lane count + real avg decision or reflex ms).
                string leftStat = snap.TotalSteps == 1 ? "1 ACTION" : snap.TotalSteps + " ACTIONS";
                if (snap.Lanes.Count > 1)
                {
                    int doneCount = 0;
                    for (int i = 0; i < snap.Lanes.Count; i++) if (snap.Lanes[i].State == SpeedrunLaneState.Done) doneCount++;
                    leftStat = doneCount + "/" + snap.Lanes.Count + " LANES · " + leftStat;
                }
                if (snap.VoiceSttMs > 0)
                    leftStat = "STT " + ((int)Math.Round(snap.VoiceSttMs)).ToString(CultureInfo.InvariantCulture) + " ms · " + leftStat;
                if (snap.QueuedCount > 0)
                    leftStat += " · +" + snap.QueuedCount + " QUEUED";
                string rightStat = snap.ReflexMs > 0
                    ? "REFLEX " + ((int)Math.Round(snap.ReflexMs)).ToString(CultureInfo.InvariantCulture) + " ms"
                    : snap.AvgDecisionMs > 0
                        ? "AVG " + ((int)Math.Round(snap.AvgDecisionMs)).ToString(CultureInfo.InvariantCulture) + " ms"
                        : (snap.Running ? "LIVE" : "READY");
                RectangleF statLeft = new RectangleF(innerX, divY + 4 * s, innerW * 0.66f, subH - 4 * s);
                RectangleF statRight = new RectangleF(innerX + innerW * 0.66f, divY + 4 * s, innerW * 0.34f, subH - 4 * s);
                DrawEllipsis(g, leftStat, fStat, statLeft, Color.FromArgb(alphaScale, GlassLook.Dim), StringAlignment.Near);
                DrawEllipsis(g, rightStat, fStat, statRight, Color.FromArgb(alphaScale, GlassLook.Ink), StringAlignment.Far);

                // Optional live heard utterance strip (only shown when triggered by voice).
                float y = divY + subH + 4 * s;
                if (hasVoice)
                {
                    string micTag = "HEARD";
                    float tagW = 46 * s;
                    DrawEllipsis(g, micTag, fStat, new RectangleF(innerX, y + 2 * s, tagW, 18 * s), Color.FromArgb(alphaScale, GlassLook.Cyan), StringAlignment.Near);
                    DrawEllipsis(g, "\"" + snap.VoiceHeard + "\"", fLaneSub, new RectangleF(innerX + tagW + 4 * s, y + 1 * s, innerW - tagW - 4 * s, 20 * s), Color.FromArgb(alphaScale, GlassLook.White), StringAlignment.Near);
                    y += voiceH;
                    using (Pen vsep = new Pen(Color.FromArgb((int)(42 * snap.Opacity), GlassLook.Border), 1f))
                        g.DrawLine(vsep, innerX, y - 2 * s, innerX + innerW, y - 2 * s);
                }
                if (hasHold)
                {
                    float holdTagW = 46 * s;
                    DrawEllipsis(g, "HOLD", fStat, new RectangleF(innerX, y + 2 * s, holdTagW, 18 * s), Color.FromArgb(alphaScale, GlassLook.Gold), StringAlignment.Near);
                    DrawEllipsis(g, snap.ActiveState, fLaneTitle, new RectangleF(innerX + holdTagW + 4 * s, y + 1 * s, innerW - holdTagW - 4 * s, 20 * s), Color.FromArgb(alphaScale, GlassLook.Gold), StringAlignment.Near);
                    y += holdH;
                    using (Pen hsep = new Pen(Color.FromArgb((int)(42 * snap.Opacity), GlassLook.Border), 1f))
                        g.DrawLine(hsep, innerX, y - 2 * s, innerX + innerW, y - 2 * s);
                }
                if (!multi)
                {
                    SpeedrunLaneSnapshot single = snap.Lanes.Count > 0 ? snap.Lanes[0] : null;
                    string line = single != null && !string.IsNullOrEmpty(single.Action) ? single.Action : (snap.Summary ?? "Ready");
                    string msText = single != null && single.LastDecisionMs > 0
                        ? ((int)Math.Round(single.LastDecisionMs)).ToString(CultureInfo.InvariantCulture) + " ms"
                        : "";
                    float msW = msText.Length > 0 ? 64 * s : 0;
                    DrawEllipsis(g, line, fLaneSub, new RectangleF(innerX, y + 2 * s, innerW - msW - 6 * s, 22 * s), Color.FromArgb(alphaScale, GlassLook.White), StringAlignment.Near);
                    if (msW > 0)
                        DrawEllipsis(g, msText, fStat, new RectangleF(innerX + innerW - msW, y + 4 * s, msW, 20 * s), Color.FromArgb(alphaScale, GlassLook.Cyan), StringAlignment.Far);
                }
                else
                {
                    for (int i = 0; i < snap.Lanes.Count; i++)
                    {
                        SpeedrunLaneSnapshot lane = snap.Lanes[i];
                        if (i > 0)
                        {
                            using (Pen sep = new Pen(Color.FromArgb((int)(42 * snap.Opacity), GlassLook.Border), 1f))
                                g.DrawLine(sep, innerX, y, innerX + innerW, y);
                        }
                        Color pip = lane.State == SpeedrunLaneState.Done ? GlassLook.Gold
                            : lane.State == SpeedrunLaneState.Failed || lane.State == SpeedrunLaneState.Held ? GlassLook.Coral
                            : GlassLook.Cyan;
                        using (SolidBrush pb = new SolidBrush(Color.FromArgb(alphaScale, pip)))
                            g.FillEllipse(pb, innerX, y + 12 * s, 7 * s, 7 * s);

                        float rightColW = 122 * s;
                        float textX = innerX + 13 * s;
                        float textW = innerW - 13 * s - rightColW - 8 * s;

                        string title = (lane.Label ?? ("Lane " + (i + 1))) + (lane.DirectUia ? " · DIRECT" : "");
                        DrawEllipsis(g, title, fLaneTitle, new RectangleF(textX, y + 4 * s, textW, 17 * s), Color.FromArgb(alphaScale, GlassLook.White), StringAlignment.Near);
                        DrawEllipsis(g, lane.Action ?? "", fLaneSub, new RectangleF(textX, y + 19 * s, textW, 16 * s), Color.FromArgb(alphaScale, GlassLook.Dim), StringAlignment.Near);

                        string rightTop = lane.State == SpeedrunLaneState.Done
                            ? "DONE " + FormatSeconds(lane.ElapsedMs)
                            : lane.State == SpeedrunLaneState.Held ? "HELD"
                            : lane.State == SpeedrunLaneState.Failed ? "STOPPED"
                            : FormatSeconds(lane.ElapsedMs);
                        DrawEllipsis(g, rightTop, fStat, new RectangleF(innerX + innerW - rightColW, y + 5 * s, rightColW, 16 * s), Color.FromArgb(alphaScale, pip), StringAlignment.Far);

                        string rightBot = lane.LastDecisionMs > 0
                            ? ((int)Math.Round(lane.LastDecisionMs)).ToString(CultureInfo.InvariantCulture) + " ms · " + lane.Steps + "x"
                            : lane.Steps > 0 ? lane.Steps + "x" : "";
                        DrawEllipsis(g, rightBot, fStat, new RectangleF(innerX + innerW - rightColW, y + 20 * s, rightColW, 15 * s), Color.FromArgb(alphaScale, GlassLook.Ink), StringAlignment.Far);
                        y += laneH;
                    }
                }
            }
            return bmp;
        }

        private static void DrawEllipsis(Graphics g, string text, Font font, RectangleF box, Color colour, StringAlignment align)
        {
            if (string.IsNullOrEmpty(text) || box.Width <= 2 || box.Height <= 2) return;
            using (StringFormat fmt = new StringFormat(StringFormat.GenericTypographic))
            using (SolidBrush brush = new SolidBrush(colour))
            {
                fmt.Alignment = align;
                fmt.LineAlignment = StringAlignment.Center;
                fmt.Trimming = StringTrimming.EllipsisCharacter;
                fmt.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(text, font, brush, box, fmt);
            }
        }

        internal static void Shot(SpeedrunSnapshot snap, float scale, string path)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (Bitmap bmp = Render(snap, scale))
                bmp.Save(path, ImageFormat.Png);
        }

        private sealed class SpeedrunWindow : Overlay
        {
            private readonly Timer ticks = new Timer();

            internal SpeedrunWindow() : base("Capri Speedrun HUD")
            {
                ClickThrough = true;
                Above = true;
                ticks.Interval = 33;
                ticks.Tick += delegate { Step(); };
            }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0084) { message.Result = new IntPtr(-1); return; }
                if (message.Msg == 0x0021) { message.Result = new IntPtr(3); return; }
                base.WndProc(ref message);
            }

            internal void Wake()
            {
                Step();
                if (!ticks.Enabled) ticks.Start();
            }

            internal void Dismiss()
            {
                ticks.Stop();
                if (Visible) Hide();
                Forget();
            }

            private void Step()
            {
                SpeedrunSnapshot snap = Capture();
                if (!Enabled || snap.Opacity <= 0.02f)
                {
                    Dismiss();
                    return;
                }
                Screen screen = Screen.PrimaryScreen;
                Rectangle area = screen != null ? screen.WorkingArea : new Rectangle(0, 0, 1920, 1080);
                float scale = Math.Max(1f, Math.Min(2f, area.Height / 1080f));
                Bitmap frame = Render(snap, scale);
                int inset = (int)Math.Round(16 * scale);
                Point at = new Point(area.Right - frame.Width - inset, area.Top + inset);
                Present(frame, at);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) ticks.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
