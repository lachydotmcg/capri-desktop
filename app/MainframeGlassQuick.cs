using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal enum GlassQuickState { Closed, Open, Closing, Toast, DockedEdge }

    internal sealed class GlassQuickTool
    {
        internal string Id, Name, Icon, What;
        internal GlassHue Hue;
        internal bool Slow;
        internal Func<string> Tag = delegate { return "READY"; };
        internal Func<string> Done = delegate { return ""; };
        internal Func<string> Why = delegate { return null; };
        internal Func<string> Run;
    }

    internal sealed class GlassQuickPrefs
    {
        internal static readonly string[] KeyNames = { "Alt+Q", "Alt+E", "Alt+R", "Alt+F", "Alt+G", "Alt+Z", "Alt+X", "Alt+C", "Ctrl+Alt+Q", "Alt+P" };
        private static readonly int[] keyMods = { 1, 1, 1, 1, 1, 1, 1, 1, 3, 1 };
        private static readonly int[] keyVks = { 0x51, 0x45, 0x52, 0x46, 0x47, 0x5A, 0x58, 0x43, 0x51, 0x50 };

        internal int Key;
        internal bool Games = true, LetGoUses = true, EdgeShown;
        internal readonly int[] Order = { 0, 1, 2, 3, 4, 5, 6 };
        private string file;

        internal int Mods { get { return keyMods[Key]; } }
        internal int Vk { get { return keyVks[Key]; } }
        internal string KeyName { get { return KeyNames[Key]; } }

        internal void Load(string folder)
        {
            file = folder == null ? null : Path.Combine(folder, "quick.txt");
            if (file == null || !File.Exists(file)) return;
            try
            {
                foreach (string line in File.ReadAllLines(file))
                {
                    int at = line.IndexOf('=');
                    if (at < 0) continue;
                    string name = line.Substring(0, at), value = line.Substring(at + 1).Trim();
                    int number;
                    if (name == "key" && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number) && number >= 0 && number < KeyNames.Length) Key = number;
                    else if (name == "games") Games = value != "0";
                    else if (name == "letgo") LetGoUses = value != "0";
                    else if (name == "edge") EdgeShown = value == "1";
                    else if (name == "order") ReadOrder(value);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void ReadOrder(string value)
        {
            string[] parts = value.Split(',');
            if (parts.Length != Order.Length) return;
            int[] read = new int[Order.Length];
            bool[] seen = new bool[Order.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                int number;
                if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out number) || number < 0 || number >= read.Length || seen[number]) return;
                seen[number] = true;
                read[i] = number;
            }
            Array.Copy(read, Order, read.Length);
        }

        internal void Save()
        {
            if (file == null) return;
            string[] parts = new string[Order.Length];
            for (int i = 0; i < parts.Length; i++) parts[i] = Order[i].ToString(CultureInfo.InvariantCulture);
            string[] lines =
            {
                "key=" + Key.ToString(CultureInfo.InvariantCulture),
                "games=" + (Games ? "1" : "0"),
                "letgo=" + (LetGoUses ? "1" : "0"),
                "edge=" + (EdgeShown ? "1" : "0"),
                "order=" + string.Join(",", parts)
            };
            try { File.WriteAllLines(file, lines); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal void Put(int slot, int tool)
        {
            int at = Array.IndexOf(Order, tool);
            if (slot < 0 || slot >= Order.Length || at < 0) return;
            Order[at] = Order[slot];
            Order[slot] = tool;
        }
    }

    internal sealed class GlassQuickView : IGlassScene
    {
        internal const float Wide = 1280, High = 720, RowW = 520, RowH = 56, Top = 104, Step = 66, RowOn = 1.045f;
        private const float StickyMs = 260, ToastHoldMs = 2400, ToastFadeMs = 200, EdgeHoldMs = 5200;
        private static readonly int[] Arc = { 78, 36, 10, 0, 10, 36, 78 };

        private static readonly Color Ln = Color.FromArgb(184, 255, 95, 88);
        private static readonly Color Tx = Color.FromArgb(255, 138, 132);
        private static readonly Color Tg = Color.FromArgb(255, 95, 88);
        private static readonly Color Hi = Color.FromArgb(94, 240, 246);
        private static readonly Color Bright = Color.FromArgb(216, 254, 255);
        private static readonly Color Key = Color.FromArgb(215, 233, 234);

        private static readonly GlassFont nameFont = new GlassFont(GlassFace.Title, 700, 21, .05f, 21, false);
        private static readonly GlassFont tagFont = new GlassFont(GlassFace.Rajdhani, 700, 10.5f, .16f, 16, false);
        private static readonly GlassFont numFont = new GlassFont(GlassFace.Title, 700, 33, 0, 38, false);
        private static readonly GlassFont k1Font = new GlassFont(GlassFace.Rajdhani, 700, 11, .18f, 11, false);
        private static readonly GlassFont k2Font = new GlassFont(GlassFace.Title, 700, 26, .04f, 26, false);
        private static readonly GlassFont k3Font = new GlassFont(GlassFace.Mono, 400, 13, 0, 18.2f, false);
        private static readonly GlassFont goFont = new GlassFont(GlassFace.Title, 700, 11, .14f, 11, false);
        private static readonly GlassFont hintFont = new GlassFont(GlassFace.Rajdhani, 700, 12, .14f, 12, false);
        private static readonly GlassFont t1Font = new GlassFont(GlassFace.Title, 700, 18, .05f, 18, false);
        private static readonly GlassFont t2Font = new GlassFont(GlassFace.Mono, 400, 12, 0, 12, false);
        private static readonly GlassFont edgeFont = new GlassFont(GlassFace.Rajdhani, 700, 10, .12f, 10, false);
        private static readonly GlassFont edgeBold = new GlassFont(GlassFace.Rajdhani, 900, 10, .12f, 10, false);

        private static readonly GlassGradient slabOff = GlassGradient.Linear(90, new GlassStop(0, Color.FromArgb(230, 7, 9, 14)), new GlassStop(1, Color.FromArgb(214, 11, 13, 20)));
        private static readonly GlassGradient slabOn = GlassGradient.Linear(90, new GlassStop(0, Color.FromArgb(240, 8, 34, 40)), new GlassStop(1, Color.FromArgb(230, 6, 24, 30)));
        private static readonly GlassGradient hatchOff = GlassGradient.Stripes(135, Color.FromArgb(26, 255, 95, 88), 2, 7);
        private static readonly GlassGradient hatchOn = GlassGradient.Stripes(135, Color.FromArgb(20, 94, 240, 246), 2, 7);
        private static readonly GlassGradient bodyOff = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(238, 55, 26, 31)), new GlassStop(1, Color.FromArgb(255, 11, 10, 17)));
        private static readonly GlassGradient bodyOn = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(140, 20, 60, 70)), new GlassStop(1, Color.FromArgb(153, 6, 20, 26)));
        private static readonly GlassGradient tint = GlassGradient.Linear(90, new GlassStop(0, Color.FromArgb(0, 0, 0, 0)), new GlassStop(.2f, Color.FromArgb(0, 0, 0, 0)), new GlassStop(.62f, Color.FromArgb(115, 2, 6, 8)), new GlassStop(1, Color.FromArgb(140, 2, 6, 8)));
        private static readonly GlassGradient mockSky = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(255, 12, 23, 25)), new GlassStop(.52f, Color.FromArgb(255, 10, 19, 20)), new GlassStop(1, Color.FromArgb(255, 16, 26, 19)));
        private static readonly GlassGradient mockGlow = GlassGradient.Ellipse(new GlassStop(0, Color.FromArgb(82, 40, 140, 130)), new GlassStop(.7f, Color.FromArgb(0, 40, 140, 130)));
        private static readonly GlassGradient mockRoad = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(255, 22, 33, 26)), new GlassStop(1, Color.FromArgb(255, 11, 17, 13)));
        private static readonly GlassGradient scan = GlassGradient.Stripes(0, Color.FromArgb(6, 255, 255, 255), 1, 3);
        private static readonly GlassGradient vignette = GlassGradient.Ellipse(new GlassStop(0, Color.FromArgb(0, 0, 0, 0)), new GlassStop(.55f, Color.FromArgb(0, 0, 0, 0)), new GlassStop(1, Color.FromArgb(140, 0, 0, 0)));
        private static readonly GlassPath bar = GlassPath.Svg("M.5 .5h4.5l2.5 2.5v26.5h-7z");
        private static readonly Dictionary<string, GlassPath> shapes = new Dictionary<string, GlassPath>();

        internal GlassQuickState State;
        internal int Sel, Used = -1;
        internal bool Sticky, Mock, ExternalClock;
        internal Func<int, bool> Held = delegate(int vk) { return (Native.GetAsyncKeyState(vk) & 0x8000) != 0; };
        internal GlassQuickPrefs Prefs = new GlassQuickPrefs();
        internal GlassQuickTool[] Tools;
        internal Action Changed, Dismissed;
        internal Func<string> Chosen = delegate { return null; };

        private readonly GlassAnim anim = new GlassAnim();
        private readonly List<int> pressed = new List<int>();
        private GlassQuickTool[] slots;
        private string[] reasons;
        private double reasonsAt;
        private int askingReasons, reasonEpoch;
        private bool dirty;
        private string hintCacheKey;
        private float[] hintKeyW, hintTextW;
        private float hintTotal;
        private double openAt, toastAt, edgeAt;
        private int wheel;
        private bool holding, armed;
        private readonly RectangleF[] drawnRows = new RectangleF[7];
        internal static readonly int[] InputKeys = { 0x1B, 0x26, 0x28, 0x0D, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x61, 0x62, 0x63, 0x64, 0x65, 0x66, 0x67 };
        private readonly bool[] keyDown = new bool[InputKeys.Length];
        internal bool PollPhysicalKeys;
        private float typeDelay;
        private float screenW = Wide, screenH = High;
        private string toastLine = "";
        private int toastTicket;
        private GlassQuickTool toastTool;
        private readonly object gate = new object();

        public SizeF Size { get { return new SizeF(screenW, screenH); } }

        internal void Fit(float width, float height)
        {
            screenW = Math.Max(Wide, width);
            screenH = Math.Max(High, height);
        }

        private float OffX { get { return (screenW - Wide) / 2; } }
        private float OffY { get { return (screenH - High) / 2; } }
        internal GlassQuickTool[] Slots { get { return slots; } }
        internal GlassAnim Anim { get { return anim; } }

        public bool Moving(double now)
        {
            if (State == GlassQuickState.Closed) return false;
            if (State != GlassQuickState.Open) return true;
            return dirty || anim.Moving(now);
        }

        internal bool TakeDirty()
        {
            bool was = dirty;
            dirty = false;
            return was;
        }

        internal bool Wants(int vk)
        {
            return (vk >= 0x31 && vk <= 0x37) || (vk >= 0x61 && vk <= 0x67) || vk == 0x1B || vk == 0x26 || vk == 0x28 || vk == 0x0D;
        }

        internal void Press(int vk)
        {
            lock (gate) pressed.Add(vk);
        }

        internal void Scroll(int by)
        {
            lock (gate) wheel += by;
        }

        private void SampleKeys(bool enqueue)
        {
            for (int i = 0; i < InputKeys.Length; i++)
            {
                int vk = InputKeys[i];
                bool down = Held(vk);
                if (enqueue && down && !keyDown[i] && !pressed.Contains(vk)) pressed.Add(vk);
                keyDown[i] = down;
            }
        }

        internal int HitSlot(PointF point)
        {
            if (State != GlassQuickState.Open) return -1;
            for (int i = 0; i < drawnRows.Length; i++)
            {
                RectangleF row = drawnRows[i];
                if (!row.IsEmpty && row.Contains(point)) return i;
            }
            if (!ExternalClock && drawnRows[0].IsEmpty)
                for (int i = 0; i < Arc.Length; i++)
                    if (new RectangleF(640 + Arc[i] + OffX, Top + i * Step + OffY, RowW + 16, RowH).Contains(point)) return i;
            return -1;
        }

        internal GlassPath[] MenuShape()
        {
            RectangleF tools = new RectangleF(560 + OffX, Top - 24 + OffY, 720, (Arc.Length - 1) * Step + RowH + 52);
            RectangleF detail = new RectangleF(284 + OffX, Top - 10 + OffY, 318, 554);
            RectangleF hints = new RectangleF(screenW / 2 - 340, screenH - 54, 680, 40);
            return new[] { GlassPath.Rect(tools), GlassPath.Rect(detail), GlassPath.Rect(hints) };
        }

        internal void Click(int slot, double now)
        {
            if (slot >= 0) Use(slot, now);
        }

        private GlassQuickTool[] Pick()
        {
            if (Tools != null) return Tools;
            GlassQuickTool[] all = GlassQuickTools.All;
            GlassQuickTool[] chosen = new GlassQuickTool[Prefs.Order.Length];
            for (int i = 0; i < chosen.Length; i++) chosen[i] = all[Prefs.Order[i]];
            return chosen;
        }

        internal void Open(double now)
        {
            anim.ForgetAll("q.");
            slots = Pick();
            lock (gate) reasonEpoch++;
            AskSync(now);
            State = GlassQuickState.Open;
            Sel = 0;
            Used = -1;
            Sticky = false;
            holding = true;
            armed = false;
            dirty = true;
            Array.Clear(drawnRows, 0, drawnRows.Length);
            openAt = now;
            typeDelay = 0;
            lock (gate) { toastTicket++; pressed.Clear(); wheel = 0; if (PollPhysicalKeys) SampleKeys(false); }
            anim.Play("q.open", now);
            anim.Play("q.type", now);
            anim.Play("q.tick", now);
            anim.Play("q.glitch", now);
            anim.Play("q.pop", now);
            GlassSound.Play("page-open");
        }

        internal void ShowEdge(double now)
        {
            anim.ForgetAll("q.");
            State = GlassQuickState.DockedEdge;
            edgeAt = now;
            anim.Play("q.edge", now);
        }

        private void PickTo(int to, double now)
        {
            to = Math.Max(0, Math.Min(slots.Length - 1, to));
            if (to == Sel) return;
            Sel = to;
            armed = true;
            dirty = true;
            typeDelay = 0;
            anim.Play("q.type", now);
            anim.Play("q.tick", now);
            anim.Play("q.glitch", now);
            anim.Play("q.pop", now);
        }

        private void Walk(int to, double now)
        {
            int before = Sel;
            PickTo(to, now);
            if (Sel != before) GlassSound.Play("ui-tab");
        }

        internal string Why(GlassQuickTool tool)
        {
            if (Mock) return null;
            try { return tool.Why(); }
            catch (Exception) { return null; }
        }

        private void AskSync(double now)
        {
            string[] next = new string[slots.Length];
            for (int i = 0; i < slots.Length; i++) next[i] = Why(slots[i]);
            reasons = next;
            reasonsAt = now;
        }

        private void Ask(double now)
        {
            if (Mock || !ExternalClock) { AskSync(now); return; }
            if (Interlocked.CompareExchange(ref askingReasons, 1, 0) != 0) return;
            reasonsAt = now;
            GlassQuickTool[] snap = slots;
            int epoch;
            lock (gate) epoch = reasonEpoch;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (snap == null) return;
                    string[] next = new string[snap.Length];
                    for (int i = 0; i < snap.Length; i++) next[i] = Why(snap[i]);
                    bool changed = false;
                    lock (gate)
                    {
                        if (epoch != reasonEpoch || State != GlassQuickState.Open) return;
                        if (reasons == null || reasons.Length != next.Length) changed = true;
                        else
                        {
                            for (int i = 0; i < next.Length; i++)
                                if (!string.Equals(reasons[i], next[i], StringComparison.Ordinal)) { changed = true; break; }
                        }
                        if (changed) { reasons = next; dirty = true; }
                    }
                    if (changed)
                    {
                        Action wake = Changed;
                        if (wake != null) wake();
                    }
                }
                catch (Exception) { }
                finally { Interlocked.Exchange(ref askingReasons, 0); }
            });
        }

        internal void Use(int slot, double now)
        {
            if (State != GlassQuickState.Open || slots == null || slot < 0 || slot >= slots.Length) return;
            if (slot != Sel) PickTo(slot, now);
            GlassSound.Play("ui-press");
            GlassQuickTool tool = slots[slot];
            string why = Why(tool);
            Used = slot;
            Leave(now);
            toastTool = tool;
            if (why != null) toastLine = "NOT NOW. " + why;
            else if (tool.Run == null) toastLine = tool.Done();
            else if (tool.Slow)
            {
                toastLine = "WORKING ON IT";
                string wanted = tool.Done();
                int ticket;
                lock (gate) ticket = toastTicket;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string result = Safe(tool);
                    lock (gate)
                    {
                        if (ticket != toastTicket) return;
                        toastLine = result ?? wanted;
                    }
                    Action again = Changed;
                    if (again != null) again();
                });
            }
            else
            {
                string result = Safe(tool);
                toastLine = result ?? tool.Done();
            }
        }

        private static string Safe(GlassQuickTool tool)
        {
            try { return Brief(tool.Run()); }
            catch (Exception error) { return Brief(error.Message); }
        }

        private static string Brief(string line)
        {
            if (line == null) return null;
            line = line.Replace('\r', ' ').Replace('\n', ' ').Trim().ToUpperInvariant();
            return line.Length > 44 ? line.Substring(0, 43) + "..." : line;
        }

        internal void Close(double now)
        {
            if (State != GlassQuickState.Open) return;
            Used = -1;
            Leave(now);
        }

        private void Leave(double now)
        {
            State = GlassQuickState.Closing;
            anim.Play("q.close", now);
            Action done = Dismissed;
            if (done != null) done();
        }

        internal void Abort()
        {
            State = GlassQuickState.Closed;
            Used = -1;
            lock (gate) { toastTicket++; pressed.Clear(); wheel = 0; }
        }

        private void LetGo(double now)
        {
            if (Prefs.LetGoUses && armed) Use(Sel, now);
            else Close(now);
        }

        private bool Chord()
        {
            int mods = Prefs.Mods;
            if ((mods & 1) != 0 && !Held(0x12)) return false;
            if ((mods & 2) != 0 && !Held(0x11)) return false;
            return Held(Prefs.Vk);
        }

        internal void Update(double now)
        {
            if (State == GlassQuickState.Open && now - reasonsAt > 500) Ask(now);
            if (State == GlassQuickState.Open) Poll(now);
            if (State == GlassQuickState.Closing)
            {
                float ms = GlassMotion.Effective == GlassMotionMode.Reduced ? GlassMoves.ReducedQuickCommitMs : GlassMoves.QuickCommitMs;
                float t = anim.Run("q.close", 0, ms, now);
                if (t >= 1 || t < 0)
                {
                    if (Used >= 0 && toastTool != null) StartToast(now);
                    else State = GlassQuickState.Closed;
                }
            }
            else if (State == GlassQuickState.Toast)
            {
                if (now - toastAt > ToastHoldMs + ToastFadeMs) State = GlassQuickState.Closed;
            }
            else if (State == GlassQuickState.DockedEdge)
            {
                if (now - edgeAt > EdgeHoldMs) State = GlassQuickState.Closed;
            }
        }

        internal void StartToast(double now)
        {
            State = GlassQuickState.Toast;
            toastAt = now;
            anim.Play("q.toast", now);
            GlassSound.Play("notify");
        }

        private void Poll(double now)
        {
            int[] keys;
            int steps;
            lock (gate)
            {
                if (PollPhysicalKeys) SampleKeys(true);
                keys = pressed.ToArray();
                pressed.Clear();
                steps = wheel;
                wheel = 0;
            }
            if (steps != 0) Walk(Sel + steps, now);
            foreach (int vk in keys)
            {
                if (State != GlassQuickState.Open) return;
                if (vk == 0x1B) Close(now);
                else if (vk == 0x26) Walk(Sel - 1, now);
                else if (vk == 0x28) Walk(Sel + 1, now);
                else if (vk == 0x0D) Use(Sel, now);
                else if (vk >= 0x31 && vk <= 0x37) Use(vk - 0x31, now);
                else if (vk >= 0x61 && vk <= 0x67) Use(vk - 0x61, now);
            }
            if (State != GlassQuickState.Open) return;
            bool chord = Chord();
            if (Sticky)
            {
                // Physical-key fallback: if Windows/game eats the second WM_HOTKEY, pressing the chord again still cancels.
                if (chord && !holding && now - openAt >= 180) Close(now);
            }
            else if (holding && !chord)
            {
                if (now - openAt < StickyMs) Sticky = true;
                else LetGo(now);
            }
            holding = chord;
        }

        private static float Mix(float a, float b, float t) { return a + (b - a) * t; }

        private static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)Mix(a.A, b.A, t), (int)Mix(a.R, b.R, t), (int)Mix(a.G, b.G, t), (int)Mix(a.B, b.B, t));
        }

        private static Color Alpha(Color c, float a)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * a + .5f))), c.R, c.G, c.B);
        }

        private static GlassPath Cut(float w, float h, float tr, float bl, float br, float rim)
        {
            string key = w.ToString(CultureInfo.InvariantCulture) + "|" + h.ToString(CultureInfo.InvariantCulture) + "|" + tr + "|" + bl + "|" + br + "|" + rim;
            GlassPath found;
            if (shapes.TryGetValue(key, out found)) return found;
            List<float> outer = new List<float> { 0, 0 };
            if (tr > 0) { outer.Add(w - tr); outer.Add(0); outer.Add(w); outer.Add(tr); } else { outer.Add(w); outer.Add(0); }
            if (br > 0) { outer.Add(w); outer.Add(h - br); outer.Add(w - br); outer.Add(h); } else { outer.Add(w); outer.Add(h); }
            if (bl > 0) { outer.Add(bl); outer.Add(h); outer.Add(0); outer.Add(h - bl); } else { outer.Add(0); outer.Add(h); }
            GlassPath path = GlassPath.Poly(outer.ToArray());
            if (rim > 0)
            {
                float r = rim, d = .41f * r;
                List<float> inner = new List<float> { r, r };
                if (tr > 0) { inner.Add(w - tr - d); inner.Add(r); inner.Add(w - r); inner.Add(tr + d); } else { inner.Add(w - r); inner.Add(r); }
                if (br > 0) { inner.Add(w - r); inner.Add(h - br - d); inner.Add(w - br - d); inner.Add(h - r); } else { inner.Add(w - r); inner.Add(h - r); }
                if (bl > 0) { inner.Add(bl + d); inner.Add(h - r); inner.Add(r); inner.Add(h - bl - d); } else { inner.Add(r); inner.Add(h - r); }
                path.Add(GlassPath.Poly(inner.ToArray()));
                path.EvenOdd = true;
            }
            shapes[key] = path;
            return path;
        }

        private static bool Full { get { return GlassMotion.Effective == GlassMotionMode.Full; } }
        private static bool Reduced { get { return GlassMotion.Effective == GlassMotionMode.Reduced; } }

        private float Prog(string key, float delay, float ms, float reducedMs, double now)
        {
            if (Reduced) { delay = 0; ms = reducedMs; }
            float t = anim.Run(key, delay, ms, now);
            return t < 0 ? 1 : t;
        }

        private float Gone(double now)
        {
            if (State != GlassQuickState.Closing) return 1;
            float t = Prog("q.close", 0, GlassMoves.QuickGoneMs, GlassMoves.ReducedQuickOutMs, now);
            return Reduced ? GlassMoves.FadeOut(t) : GlassMoves.QuickGone(t);
        }

        private static void Begin(GlassCanvas g, GlassPose pose, float cx, float cy)
        {
            g.Save();
            g.Translate(pose.X, pose.Y);
            if (pose.SkewX != 0) g.SkewAt(pose.SkewX, 0, cx, cy);
            if (pose.ScaleX != 1 || pose.ScaleY != 1) g.ScaleAt(pose.ScaleX, pose.ScaleY, cx, cy);
            g.PushOpacity(pose.Opacity);
        }

        private static void End(GlassCanvas g)
        {
            g.Pop();
            g.Restore();
        }

        public void Draw(GlassCanvas g, double now)
        {
            if (!ExternalClock) Update(now);
            dirty = false;
            if (Mock) DrawMock(g);
            if (State == GlassQuickState.Open || State == GlassQuickState.Closing) DrawMenu(g, now);
            else if (State == GlassQuickState.Toast) DrawToast(g, now);
            else if (State == GlassQuickState.DockedEdge) DrawEdge(g, now);
        }

        private void DrawMock(GlassCanvas g)
        {
            RectangleF all = new RectangleF(0, 0, screenW, screenH);
            g.Fill(all, mockSky, all);
            RectangleF sky = new RectangleF(screenW * .12f, -screenH * .1f, screenW * 1.2f, screenH * .9f);
            g.Fill(all, mockGlow, sky);
            RectangleF road = new RectangleF(0, screenH - 170, screenW, 170);
            g.Fill(road, mockRoad, road);
            g.Fill(new RectangleF(0, screenH - 170, screenW, 2), Color.FromArgb(70, 94, 240, 246));
            g.Fill(all, scan, all);
            g.Fill(all, vignette, all);
        }

        private void DrawMenu(GlassCanvas g, double now)
        {
            float away = Gone(now);
            if (Mock)
            {
                float tintIn = GlassMoves.FadeIn(Prog("q.open", 0, GlassMoves.QuickTintMs, GlassMoves.ReducedQuickInMs, now));
                RectangleF all = new RectangleF(0, 0, screenW, screenH);
                g.PushOpacity(Math.Min(tintIn, away));
                g.Fill(all, tint, all);
                g.Pop();
            }
            for (int i = 0; i < slots.Length; i++) DrawRow(g, i, now);
            DrawInfo(g, now, away);
            DrawHint(g, now, away);
        }

        private GlassPose Enter(float t)
        {
            return Full ? GlassMoves.QuickIn(t, 0, 1) : new GlassPose(GlassMoves.FadeIn(t));
        }

        private void DrawRow(GlassCanvas g, int i, double now)
        {
            GlassQuickTool tool = slots[i];
            bool on = i == Sel;
            float x = anim.Value("q.x." + i, 640 + Arc[i] + (on ? 16 : 0), GlassMoves.QuickRowMs, GlassEase.Snap, GlassKind.Move, now);
            float scale = anim.Value("q.s." + i, on ? RowOn : 1, GlassMoves.QuickRowMs, GlassEase.Snap, GlassKind.Move, now);
            float glow = anim.Value("q.g." + i, on ? 1 : 0, GlassMoves.QuickFilterMs, GlassEase.Out, GlassKind.Move, now);
            float lit = anim.Value("q.l." + i, on ? 1 : 0, GlassMoves.QuickLightMs, GlassEase.Out, GlassKind.Look, now);
            GlassPose pose;
            if (State == GlassQuickState.Closing)
            {
                bool used = i == Used;
                float t = Prog("q.close", 0, used ? GlassMoves.QuickUseMs : GlassMoves.QuickOutMs, GlassMoves.ReducedQuickOutMs, now);
                if (Reduced) pose = new GlassPose(GlassMoves.FadeOut(t));
                else pose = used ? GlassMoves.QuickUse(t, 0, 1) : GlassMoves.QuickOut(t, 0, 1);
            }
            else pose = Enter(Prog("q.open", GlassMoves.QuickDelay(i), GlassMoves.QuickInMs, GlassMoves.ReducedQuickInMs, now));
            if (pose.Opacity <= 0) { if (i >= 0 && i < drawnRows.Length) drawnRows[i] = RectangleF.Empty; return; }
            if (i >= 0 && i < drawnRows.Length)
            {
                float rw = RowW * scale, rh = RowH * scale;
                float rx = x + OffX + RowW - rw, ry = Top + i * Step + OffY + (RowH - rh) / 2;
                drawnRows[i] = new RectangleF(rx, ry, rw, rh);
            }
            string[] curReasons = reasons;
            string why = curReasons != null && i < curReasons.Length ? curReasons[i] : null;
            float dim = why != null ? .45f : 1;
            string tag = why != null ? why : tool.Tag();
            GlassPath slab = Cut(RowW, RowH, 16, 9, 0, 0);
            g.Save();
            g.Translate(x + OffX, Top + i * Step + OffY);
            g.ScaleAt(scale, scale, RowW, RowH / 2);
            Begin(g, pose, RowW / 2, RowH / 2);
            g.PushOpacity(dim);
            if (glow > 0)
            {
                g.Blur(slab, Color.FromArgb((int)(140 * glow), 94, 240, 246), 3.5f);
                g.Blur(slab, Color.FromArgb((int)(56 * glow), 94, 240, 246), 9);
            }
            RectangleF box = new RectangleF(0, 0, RowW, RowH);
            g.Fill(slab, on ? slabOn : slabOff, box);
            float flash = pose.Brightness > 1 ? Math.Min(1, (pose.Brightness - 1) / 1.2f) : 0;
            if (flash > 0) g.Fill(slab, Color.FromArgb((int)(240 * flash), 18, 75, 88));
            if (lit < 1)
            {
                g.PushOpacity(1 - lit);
                g.Fill(Cut(RowW, RowH, 16, 9, 0, 1), Ln);
                g.Pop();
            }
            if (lit > 0)
            {
                g.PushOpacity(lit);
                g.Fill(Cut(RowW, RowH, 16, 9, 0, 2), Hi);
                g.Pop();
            }
            Color text = Mix(Mix(Tx, Bright, lit), Color.White, flash * .9f), accent = Mix(Mix(Tg, Hi, lit), Color.White, flash * .9f);
            float tickScale = on ? GlassMoves.QuickTick(Prog("q.tick", 0, GlassMoves.QuickTickMs, GlassMoves.ReducedQuickInMs, now)) : 1;
            if (Reduced || !Full) tickScale = 1;
            g.Save();
            g.ScaleAt(1, tickScale, 7, 20);
            g.Fill(new RectangleF(6, 11, 2, 18), Mix(Mix(Ln, Hi, lit), Color.White, flash * .9f));
            g.Restore();
            DrawName(g, tool.Name, text, on, now);
            float tagWidth = g.Measure(tag, tagFont, 1000, 1).Width + 12;
            g.Text(tag, tagFont, accent, new RectangleF(30, 32, tagWidth, 16), GlassAlign.Left, 1, false);
            g.Inset(new RectangleF(24, 32, tagWidth, 16), accent, 1);
            g.Text((i + 1).ToString(CultureInfo.InvariantCulture), numFont, text, new RectangleF(0, 9, RowW - 82, 38), GlassAlign.Right, 1, false);
            g.Save();
            g.Translate(RowW - 66 - 8, 13);
            g.Stroke(bar, text, 1);
            g.Restore();
            DrawIconBox(g, new RectangleF(RowW - 5 - 46, 5, 46, 46), tool, lit, on, on && Full ? GlassMoves.Pop(Prog("q.pop", 0, GlassMoves.QuickPopMs, GlassMoves.ReducedQuickInMs, now)) : 1);
            g.Pop();
            End(g);
            g.Restore();
        }

        private void DrawName(GlassCanvas g, string name, Color text, bool on, double now)
        {
            GlassPose glitch = new GlassPose(1);
            if (on && Full) glitch = GlassMoves.Glitch(Prog("q.glitch", 0, GlassMoves.QuickGlitchMs, GlassMoves.ReducedQuickInMs, now));
            if (glitch.SplitX != 0)
            {
                g.Text(name, nameFont, GlassMoves.GlitchPink, 24 + glitch.X + glitch.SplitX, 8);
                g.Text(name, nameFont, Hi, 24 + glitch.X - glitch.SplitX, 8);
            }
            g.PushOpacity(glitch.Opacity);
            g.Text(name, nameFont, text, 24 + glitch.X, 8);
            g.Pop();
        }

        private void DrawIconBox(GlassCanvas g, RectangleF box, GlassQuickTool tool, float lit, bool on, float pop)
        {
            g.Save();
            g.Translate(box.X, box.Y);
            RectangleF local = new RectangleF(0, 0, box.Width, box.Height);
            GlassPath fill = Cut(box.Width, box.Height, 13.07f, 0, 0, 0);
            g.Fill(fill, on ? bodyOn : bodyOff, local);
            g.Fill(fill, on ? hatchOn : hatchOff, local);
            GlassPath rim = Cut(box.Width, box.Height, 13.07f, 0, 0, 1);
            g.Fill(rim, Mix(Ln, Hi, lit));
            float c = box.Width / 2;
            g.Save();
            g.ScaleAt(pop, pop, c, c);
            GlassIcons.Rich(g, tool.Icon, new RectangleF(c - 14, c - 14, 28, 28), tool.Hue, .7f);
            g.Restore();
            g.Restore();
        }

        private void DrawInfo(GlassCanvas g, double now, float away)
        {
            GlassQuickTool tool = slots[Sel];
            float y = anim.Value("q.info.y", Math.Min(Top + Sel * Step - 8, 480), GlassMoves.QuickInfoTopMs, GlassEase.Snap, GlassKind.Move, now);
            float enter = Prog("q.open", GlassMoves.QuickInfoDelayMs, GlassMoves.QuickInfoMs, GlassMoves.ReducedQuickInMs, now);
            GlassPose pose = Full ? GlassMoves.QuickInfo(enter) : new GlassPose(GlassMoves.FadeIn(enter));
            pose.Opacity = Math.Min(pose.Opacity, away);
            if (State == GlassQuickState.Closing && Full) pose.X = 0;
            float typed = Reduced ? 1 : Prog("q.type", typeDelay, GlassMoves.QuickTypeMs, GlassMoves.QuickTypeMs, now);
            float frac = Full ? GlassMoves.Type(typed) : 1;
            float flick = Full ? GlassMoves.Flick(typed) : 1;
            const float w = 300;
            int lines = Math.Max(1, (int)Math.Round(g.Measure(tool.What, k3Font, 268, 2).Height / 18.2f));
            float h = 126 + 18.2f * lines;
            g.Save();
            g.Translate(300 + OffX, y + OffY);
            Begin(g, pose, w / 2, h / 2);
            g.Fill(Cut(w, h, 12, 0, 0, 0), Color.FromArgb(204, 6, 10, 14));
            g.Fill(Cut(w, h, 12, 0, 0, 1), Ln);
            g.Text("QUICK TOOL · KEY " + (Sel + 1), k1Font, Tg, new RectangleF(16, 13, 268, 11), GlassAlign.Left, 1, false);
            g.PushClip(new RectangleF(16, 33, 268 * frac, 120));
            g.PushOpacity(flick);
            g.Text(tool.Name, k2Font, Bright, new RectangleF(16, 33, 268, 26), GlassAlign.Left, 1, false);
            g.Text(tool.What, k3Font, Tx, new RectangleF(16, 68, 268, 36.4f), GlassAlign.Left, 2, false);
            g.Pop();
            g.Pop();
            string first = "LET GO", second = Prefs.LetGoUses ? "USE IT" : "CLOSES";
            float firstW = g.Measure(first, goFont, 1000, 1).Width, secondW = g.Measure(second, goFont, 1000, 1).Width;
            float goW = 12 + firstW + 8 + secondW + 12;
            g.Save();
            g.Translate(16, 82 + 18.2f * lines);
            g.Fill(GlassPath.CutBottomRight(new RectangleF(0, 0, goW, 28), 7), Color.FromArgb(31, 94, 240, 246));
            g.Fill(GlassPath.RimBottomRight(new RectangleF(0, 0, goW, 28), 7, 1), Hi);
            g.Text(first, goFont, Hi, new RectangleF(12, 8.5f, firstW, 11), GlassAlign.Left, 1, false);
            g.PushOpacity(.7f);
            g.Text(second, goFont, Hi, new RectangleF(12 + firstW + 8, 8.5f, secondW, 11), GlassAlign.Left, 1, false);
            g.Pop();
            g.Restore();
            End(g);
            g.Restore();
        }

        private void DrawHint(GlassCanvas g, double now, float away)
        {
            string keyLabel = Prefs.KeyName.ToUpperInvariant();
            string[,] items =
            {
                { "HOLD " + keyLabel, "OPEN" }, { "WHEEL", "PICK" }, { "1–7", "USE NOW" },
                { "LET GO", Prefs.LetGoUses ? "USE" : "CLOSE" }, { "ESC", "CLOSE" }
            };
            int n = items.GetLength(0);
            float dev = Math.Max(1, g.Scale);
            string cacheKey = keyLabel + "|" + (Prefs.LetGoUses ? "1" : "0") + "|" + dev.ToString(CultureInfo.InvariantCulture);
            if (hintCacheKey != cacheKey || hintKeyW == null || hintKeyW.Length != n)
            {
                float[] kw = new float[n], tw = new float[n];
                float tot = (n - 1) * 22;
                for (int i = 0; i < n; i++)
                {
                    kw[i] = (float)Math.Round(Math.Max(22, g.Measure(items[i, 0], hintFont, 1000, 1).Width + 12) * dev) / dev;
                    tw[i] = g.Measure(items[i, 1], hintFont, 1000, 1).Width;
                    tot += kw[i] + 8 + tw[i];
                }
                hintKeyW = kw;
                hintTextW = tw;
                hintTotal = tot;
                hintCacheKey = cacheKey;
            }
            float[] keyW = hintKeyW, textW = hintTextW;
            float total = hintTotal;
            float enter = Prog("q.open", GlassMoves.QuickHintDelayMs, GlassMoves.QuickHintMs, GlassMoves.ReducedQuickInMs, now);
            GlassPose pose = Full ? GlassMoves.Up(enter) : new GlassPose(GlassMoves.FadeIn(enter));
            pose.Opacity = Math.Min(pose.Opacity, away);
            float top = screenH - 44;
            Begin(g, pose, screenW / 2, top + 11);
            float x = (screenW - total) / 2;
            for (int i = 0; i < n; i++)
            {
                RectangleF key = new RectangleF((float)Math.Round(x * dev) / dev, top, keyW[i], 22);
                g.Inset(key, Key, 1);
                g.Text(items[i, 0], hintFont, Key, new RectangleF(key.X, top + 5, keyW[i], 12), GlassAlign.Center, 1, false);
                g.Text(items[i, 1], hintFont, Key, x + keyW[i] + 8, top + 5);
                x += keyW[i] + 8 + textW[i] + 22;
            }
            End(g);
        }

        private void DrawToast(GlassCanvas g, double now)
        {
            GlassQuickTool tool = toastTool;
            if (tool == null) return;
            float age = (float)(now - toastAt);
            float enter = Prog("q.toast", 0, GlassMoves.ToastMs, GlassMoves.ReducedQuickInMs, now);
            GlassPose pose = Full ? GlassMoves.Toast(enter) : new GlassPose(GlassMoves.FadeIn(enter));
            if (age > ToastHoldMs) pose.Opacity *= Math.Max(0, 1 - (age - ToastHoldMs) / ToastFadeMs);
            float barT = Full ? GlassMoves.ToastBar(Prog("q.toast", GlassMoves.ToastBarDelayMs, GlassMoves.ToastBarMs, GlassMoves.ReducedQuickInMs, now)) : 1;
            float typeT = Full ? GlassMoves.Type(Prog("q.toast", GlassMoves.ToastTypeDelayMs, GlassMoves.ToastTypeMs, GlassMoves.ReducedQuickInMs, now), GlassMoves.ToastSteps) : 1;
            float pop = Full ? GlassMoves.Pop(Prog("q.toast", GlassMoves.ToastPopDelayMs, GlassMoves.ToastPopMs, GlassMoves.ReducedQuickInMs, now)) : 1;
            string line;
            lock (gate) line = toastLine;
            const float w = 390, h = 64;
            g.Save();
            g.Translate(screenW - 30 - w, 28);
            Begin(g, pose, w / 2, h / 2);
            g.Blur(Cut(w, h, 16, 9, 0, 0), Color.FromArgb(89, 94, 240, 246), 4);
            g.Fill(Cut(w, h, 16, 9, 0, 0), Color.FromArgb(235, 6, 14, 18));
            g.Fill(Cut(w, h, 16, 9, 0, 1), Hi);
            g.Text(tool.Name, t1Font, Bright, new RectangleF(20, 11, 280, 18), GlassAlign.Left, 1, false);
            g.PushClip(new RectangleF(20, 33, Math.Min(294, g.Measure(line, t2Font, 1000, 1).Width) * typeT, 14));
            g.Text(line, t2Font, Hi, new RectangleF(20, 33, 294, 12), GlassAlign.Left, 1, true);
            g.Pop();
            g.Fill(new RectangleF(20, h - 9 - 3, 294, 3), Color.FromArgb(56, 94, 240, 246));
            g.Fill(new RectangleF(20, h - 9 - 3, 294 * barT, 3), Hi);
            g.Save();
            g.ScaleAt(pop, pop, w - 5 - 27, 5 + 27);
            DrawIconBox(g, new RectangleF(w - 5 - 54, 5, 54, 54), tool, 1, true, 1);
            g.Restore();
            End(g);
            g.Restore();
            DrawAgain(g, now, age > ToastHoldMs ? Math.Max(0, 1 - (age - ToastHoldMs) / ToastFadeMs) : 1);
        }

        private void DrawAgain(GlassCanvas g, double now, float away)
        {
            float enter = GlassMoves.FadeIn(Prog("q.toast", GlassMoves.AgainDelayMs, GlassMoves.AgainMs, GlassMoves.ReducedQuickInMs, now));
            string keyText = "HOLD " + Prefs.KeyName.ToUpperInvariant(), text = "OPEN AGAIN";
            float dev = Math.Max(1, g.Scale), keyW = (float)Math.Round(Math.Max(22, g.Measure(keyText, hintFont, 1000, 1).Width + 12) * dev) / dev;
            float textW = g.Measure(text, hintFont, 1000, 1).Width, x = (screenW - (keyW + 8 + textW)) / 2, top = screenH - 44;
            g.PushOpacity(Math.Min(enter, away));
            RectangleF key = new RectangleF((float)Math.Round(x * dev) / dev, top, keyW, 22);
            g.Inset(key, Key, 1);
            g.Text(keyText, hintFont, Key, new RectangleF(key.X, top + 5, keyW, 12), GlassAlign.Center, 1, false);
            g.Text(text, hintFont, Key, x + keyW + 8, top + 5);
            g.Pop();
        }

        private void DrawEdge(GlassCanvas g, double now)
        {
            string key = Prefs.KeyName.ToUpperInvariant();
            float a = g.Measure("HOLD", edgeFont, 1000, 1).Width, b = g.Measure(key, edgeBold, 1000, 1).Width;
            float c = g.Measure("· QUICK TOOLS", edgeFont, 1000, 1).Width;
            float w = 20 + a + b + c + 12;
            float t = Prog("q.edge", GlassMoves.EdgeDelayMs, GlassMoves.EdgeMs, GlassMoves.ReducedQuickInMs, now);
            GlassPose pose = Full ? GlassMoves.EdgeSlide(t) : new GlassPose(GlassMoves.FadeIn(t));
            float age = (float)(now - edgeAt);
            if (age > EdgeHoldMs - 300) pose.Opacity *= Math.Max(0, (EdgeHoldMs - age) / 300);
            g.Save();
            g.Translate(screenW - 8 - w, screenH / 2 - 12);
            Begin(g, pose, w / 2, 12);
            g.Fill(Cut(w, 24, 7, 0, 0, 0), Color.FromArgb(224, 6, 12, 16));
            g.Fill(Cut(w, 24, 7, 0, 0, 1), Ln);
            float x = 10;
            g.Text("HOLD", edgeFont, Tx, x, 7);
            x += a + 6;
            g.Text(key, edgeBold, Bright, x, 7);
            x += b + 6;
            g.Text("· QUICK TOOLS", edgeFont, Tx, x, 7);
            End(g);
            g.Restore();
        }
    }

    internal static class GlassQuickTools
    {
        internal static readonly GlassQuickTool[] All = Make();

        private static Companion Capri { get { return GlassQuick.Bound; } }

        private static GlassQuickTool[] Make()
        {
            return new[]
            {
                new GlassQuickTool
                {
                    Id = "clip", Name = "CLIP THAT", Icon = "clips", Hue = GlassHue.Cyan, Slow = true,
                    What = "Saves the last two minutes of your game.",
                    Done = delegate { return "SAVED TO VIDEOS › CAPRI CLIPS"; },
                    Why = delegate
                    {
                        if (!Hands.ClipsOn()) return "CLIPS ARE OFF";
                        return Hands.GameOpen() == null ? "NO GAME OPEN" : null;
                    },
                    Run = delegate
                    {
                        string result = Hands.SaveClip(0);
                        return result != null && result.StartsWith("Saved ", StringComparison.Ordinal) ? null : result;
                    }
                },
                new GlassQuickTool
                {
                    Id = "play", Name = "PLAY FOR ME", Icon = "games", Hue = GlassHue.Pink,
                    What = "She takes your mouse and keyboard. Hold Esc to take them back.",
                    Done = delegate { return "SHE'S PLAYING · HOLD ESC TO TAKE BACK"; },
                    Why = delegate { return Capri == null ? "NOT READY" : Hands.GameOpen() == null ? "NO GAME OPEN" : null; },
                    Run = delegate { return Capri.QuickPlay(); }
                },
                new GlassQuickTool
                {
                    Id = "song", Name = "SKIP SONG", Icon = "music", Hue = GlassHue.Gold,
                    What = "Skips to the next song.",
                    Done = delegate { return "NEXT SONG"; },
                    Why = delegate { return Capri == null ? "NOT READY" : Companion.MusicPlaying() ? null : "NOTHING PLAYING"; },
                    Run = delegate { return Capri.QuickSkip(); }
                },
                new GlassQuickTool
                {
                    Id = "call", Name = "JOIN MY CALL", Icon = "call", Hue = GlassHue.Blue,
                    What = "Her Discord bot joins the voice channel you're in.",
                    Done = delegate { return "JOINING YOUR VOICE CHANNEL"; },
                    Why = delegate { return Capri == null ? "NOT READY" : Capri.QuickLinked ? null : "DISCORD NOT LINKED"; },
                    Run = delegate { return Capri.QuickJoin(); }
                },
                new GlassQuickTool
                {
                    Id = "holo", Name = "HOLOCALL", Icon = "holo", Hue = GlassHue.Cyan,
                    What = "Her small hologram call window.",
                    Done = delegate { return Capri != null && Capri.QuickHoloOpen ? "HOLOCALL OPEN" : "HOLOCALL CLOSED"; },
                    Why = delegate { return Capri == null ? "NOT READY" : null; },
                    Run = delegate { return Capri.QuickHolo(); }
                },
                new GlassQuickTool
                {
                    Id = "quiet", Name = "QUIET", Icon = "quiet", Hue = GlassHue.Rose,
                    What = "Turns her game comments off until you turn them back on.",
                    Tag = delegate { return Capri != null && Capri.Shushed ? "COMMENTS OFF" : "COMMENTS ON"; },
                    Done = delegate { return Capri != null && Capri.Shushed ? "COMMENTS OFF" : "COMMENTS BACK ON"; },
                    Why = delegate { return Capri == null ? "NOT READY" : null; },
                    Run = delegate { return Capri.QuickQuiet(); }
                },
                new GlassQuickTool
                {
                    Id = "hide", Name = "HIDE", Icon = "hide", Hue = GlassHue.Rose,
                    What = "Hides her from your screen.",
                    Done = delegate { return Capri != null && Capri.QuickHidden ? "HIDDEN" : "SHE'S BACK"; },
                    Why = delegate { return Capri == null ? "NOT READY" : null; },
                    Run = delegate { return Capri.QuickHide(); }
                }
            };
        }
    }

    internal sealed partial class Companion
    {
        internal string QuickFolder { get { return Path.GetDirectoryName(settingsPath); } }
        internal bool QuickLinked { get { return DiscordCompanion.Included && LinkedDiscord; } }
        internal bool QuickHidden { get { return hidden; } }
        internal bool QuickHoloOpen { get { return holoWindow != null; } }

        internal string QuickPlay()
        {
            Hear("play the game for me");
            return null;
        }

        internal string QuickSkip()
        {
            DoTool("media", new ToolArguments { Action = "next" });
            return null;
        }

        internal string QuickJoin()
        {
            if (!DiscordBot.JoinOwner(delegate(string result, bool joined)
            {
                Post(delegate
                {
                    if (quitting) return;
                    mainframe.VoiceNote(result, !joined);
                    if (!joined) SayOwn("Discord", result);
                });
            })) return "DISCORD NOT LINKED";
            ShowCapricordForJoin();
            return null;
        }

        internal string QuickHolo()
        {
            if (HoloShowing) LeaveHolo();
            else ShowHolo(false, holoWindow == null ? ActiveHoloCall() : holoCallSource, false);
            return null;
        }

        internal string QuickQuiet()
        {
            ToggleShush(false);
            return null;
        }

        internal string QuickHide()
        {
            ToggleHidden();
            return null;
        }
    }

    internal static class GlassQuickNative
    {
        internal delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", ExactSpelling = true, SetLastError = true)]
        internal static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, int thread);
        [DllImport("user32.dll")] internal static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] internal static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", ExactSpelling = true)]
        internal static extern IntPtr GetModuleHandle(IntPtr name);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
    }

    internal sealed class GlassQuickHooks
    {
        private IntPtr keys, mouse;
        private GlassQuickNative.HookProc keyProc, mouseProc;
        private GlassQuickView target;
        private readonly HashSet<int> consumed = new HashSet<int>();
        private IntPtr foreground;

        internal bool On { get { return target != null; } }

        internal void Start(GlassQuickView view)
        {
            Stop();
            target = view;
            foreground = Native.GetForegroundWindow();
            keyProc = KeyHook;
            mouseProc = MouseHook;
            IntPtr module = GlassQuickNative.GetModuleHandle(IntPtr.Zero);
            keys = GlassQuickNative.SetWindowsHookEx(13, keyProc, module, 0);
            if (keys == IntPtr.Zero) System.Diagnostics.Trace.TraceWarning("Quick tools keyboard hook unavailable: " + Marshal.GetLastWin32Error());
            mouse = GlassQuickNative.SetWindowsHookEx(14, mouseProc, module, 0);
            if (mouse == IntPtr.Zero) System.Diagnostics.Trace.TraceWarning("Quick tools wheel hook unavailable: " + Marshal.GetLastWin32Error());
        }

        internal void Stop()
        {
            target = null;
            consumed.Clear();
            if (keys != IntPtr.Zero) GlassQuickNative.UnhookWindowsHookEx(keys);
            if (mouse != IntPtr.Zero) GlassQuickNative.UnhookWindowsHookEx(mouse);
            keys = mouse = IntPtr.Zero;
        }

        private IntPtr KeyHook(int code, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                GlassQuickView view = target;
                if (code >= 0 && view != null && view.State == GlassQuickState.Open && Native.GetForegroundWindow() == foreground)
                {
                    int vk = Marshal.ReadInt32(lParam), flags = Marshal.ReadInt32(lParam, 8), message = wParam.ToInt32();
                    if ((flags & 0x10) == 0 && view.Wants(vk))
                    {
                        if (message == 0x0100 || message == 0x0104)
                        {
                            consumed.Add(vk);
                            view.Press(vk);
                            return new IntPtr(1);
                        }
                        if ((message == 0x0101 || message == 0x0105) && consumed.Remove(vk)) return new IntPtr(1);
                    }
                }
            }
            catch (Exception) { }
            return GlassQuickNative.CallNextHookEx(keys, code, wParam, lParam);
        }

        private IntPtr MouseHook(int code, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                GlassQuickView view = target;
                if (code >= 0 && view != null && view.State == GlassQuickState.Open && Native.GetForegroundWindow() == foreground && wParam.ToInt32() == 0x020A)
                {
                    int delta = Marshal.ReadInt32(lParam, 8) >> 16;
                    if (delta != 0) view.Scroll(delta > 0 ? -1 : 1);
                    return new IntPtr(1);
                }
            }
            catch (Exception) { }
            return GlassQuickNative.CallNextHookEx(mouse, code, wParam, lParam);
        }
    }

    internal sealed class GlassQuickKey : NativeWindow, IDisposable
    {
        private const int Id = 0x5143;
        private bool registered;
        private int currentMods, currentVk;
        internal Action Pressed;

        internal bool Set(int mods, int vk)
        {
            if (registered && currentMods == mods && currentVk == vk) return true;
            Clear();
            currentMods = mods; currentVk = vk;
            if (Handle == IntPtr.Zero) CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
            registered = Native.RegisterHotKey(Handle, Id, mods | 0x4000, vk);
            return registered;
        }

        internal void Clear()
        {
            if (registered && Handle != IntPtr.Zero) Native.UnregisterHotKey(Handle, Id);
            registered = false;
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0312 && message.WParam.ToInt32() == Id)
            {
                Action press = Pressed;
                if (press != null) press();
                return;
            }
            base.WndProc(ref message);
        }

        public void Dispose()
        {
            Clear();
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }

    internal sealed partial class GlassQuick : GlassWindow
    {
        internal const int Styles = 0x08000000 | 0x00000080 | 0x00000008;

        internal static Companion Bound;
        internal static readonly GlassQuickPrefs Prefs = new GlassQuickPrefs();
        private static GlassQuick shared;
        private static GlassQuickKey hotkey;
        private static System.Windows.Forms.Timer watch;
        private static bool gameOpen;
        private static readonly GlassQuickHooks hooks = new GlassQuickHooks();
        private static readonly Func<string> defaultGame = delegate { return Hands.GameOpen(); };
        internal static Func<string> Game = defaultGame;
        private static int lastWatchStamp = int.MinValue, lastWatchTick;
        private static bool lastWatchKnown;

        private static bool GlassOn { get { return MainframeGlass.On; } }

        private readonly GlassQuickView view;
        private readonly System.Windows.Forms.Timer inputTimer;
        private IntPtr foreground;
        private int mouseDown = -1;
        private GlassQuickState presented = GlassQuickState.Closed;

        internal GlassQuick() : this(new GlassQuickView { Prefs = Prefs, ExternalClock = true, PollPhysicalKeys = true }) { }

        private GlassQuick(GlassQuickView view) : base(view)
        {
            this.view = view;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            view.Dismissed = delegate
            {
                DismissPresentation();
                presented = GlassQuickState.Closing;
            };
            inputTimer = new System.Windows.Forms.Timer { Interval = 16 };
            inputTimer.Tick += delegate { TickInput(); };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= Styles;
                return parameters;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override bool FitsWork { get { return false; } }

        protected override int HitTest(PointF point)
        {
            return view != null && view.HitSlot(point) >= 0 ? 1 : -1;
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0021)
            {
                message.Result = new IntPtr(3);
                return;
            }
            if (view != null && view.State == GlassQuickState.Open)
            {
                if (message.Msg == 0x0201 || message.Msg == 0x0202)
                {
                    long packed = message.LParam.ToInt64();
                    Point client = new Point(unchecked((short)packed), unchecked((short)(packed >> 16)));
                    int slot = view.HitSlot(ToScene(client));
                    if (message.Msg == 0x0201) mouseDown = slot;
                    else
                    {
                        int down = mouseDown;
                        mouseDown = -1;
                        if (slot >= 0 && down == slot) view.Click(slot, GlassClock.Now);
                        else if (slot < 0 && down < 0) view.Close(GlassClock.Now);
                    }
                    message.Result = IntPtr.Zero;
                    return;
                }
                if (message.Msg == 0x0205)
                {
                    mouseDown = -1;
                    view.Close(GlassClock.Now);
                    message.Result = IntPtr.Zero;
                    return;
                }
                if (message.Msg == 0x020A)
                {
                    int delta = unchecked((short)(message.WParam.ToInt64() >> 16));
                    if (delta != 0) view.Scroll(delta > 0 ? -1 : 1);
                    message.Result = IntPtr.Zero;
                    return;
                }
            }
            base.WndProc(ref message);
        }

        private void TickInput()
        {
            try
            {
                if (view.State != GlassQuickState.Closed &&
                    (foreground != IntPtr.Zero && Native.GetForegroundWindow() != foreground))
                {
                    Cancel();
                    return;
                }
                if (view.State == GlassQuickState.Open && !Visible) { Cancel(); return; }
                double now = GlassClock.Now;
                GlassQuickState beforeState = view.State;
                int beforeSel = view.Sel;
                view.Update(now);
                bool changed = view.State != beforeState || view.Sel != beforeSel || view.TakeDirty() || view.Moving(now);
                SyncPresentation(changed);
            }
            catch (Exception error)
            {
                Cancel();
                System.Diagnostics.Trace.TraceError("Quick tools input: " + error);
            }
        }

        private void SyncPresentation(bool redraw = true)
        {
            GlassQuickState state = view.State;
            if (state == GlassQuickState.Closed || state == GlassQuickState.Closing)
            {
                DismissPresentation();
                presented = state;
                if (state == GlassQuickState.Closed) inputTimer.Stop();
                return;
            }
            bool transition = state != presented;
            if (transition)
            {
                SizeF sz = view.Size;
                GlassPath[] region = state == GlassQuickState.Open ? view.MenuShape() : new[]
                {
                    state == GlassQuickState.Toast
                        ? GlassPath.Rect(new RectangleF(Math.Max(0, sz.Width - 450), 0, Math.Min(450, sz.Width), 120))
                        : GlassPath.Rect(new RectangleF(Math.Max(0, sz.Width - 405), Math.Max(0, sz.Height / 2 - 45), Math.Min(405, sz.Width), 90))
                };
                if (!TryShape(region)) { Cancel(); return; }
                presented = state;
            }
            if (!Visible) { Show(); redraw = true; }
            if (redraw || transition) Redraw();
        }

        private void Appear(Action start)
        {
            foreground = Native.GetForegroundWindow();
            Screen screen = Screen.FromHandle(foreground);
            Rectangle area = screen.Bounds;
            if (Visible) Hide();
            Location = area.Location;
            presented = GlassQuickState.Closed;
            mouseDown = -1;
            IntPtr handle = Handle;
            float dpi = GlassWindowNative.WindowDpi(handle) / 96f;
            float zoom = Math.Min(1f, Math.Min(area.Width / dpi / GlassQuickView.Wide, area.Height / dpi / GlassQuickView.High));
            Zoom = zoom;
            view.Fit(area.Width / (dpi * zoom), area.Height / (dpi * zoom));
            start();
            SyncPresentation();
            if (view.State == GlassQuickState.Closed) return;
            Location = area.Location;
            GlassQuickNative.SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
            inputTimer.Start();
        }

        internal void OpenTools()
        {
            try
            {
                Appear(delegate { view.Open(GlassClock.Now); hooks.Start(view); });
            }
            catch (Exception error)
            {
                Cancel();
                System.Diagnostics.Trace.TraceError("Quick tools open: " + error);
            }
        }

        internal void ShowHint()
        {
            if (view.State == GlassQuickState.Open) return;
            hooks.Stop();
            Appear(delegate { view.ShowEdge(GlassClock.Now); });
        }

        private void DismissPresentation()
        {
            hooks.Stop();
            mouseDown = -1;
            if (IsHandleCreated && Capture) Capture = false;
            if (Visible) Hide();
        }

        private void Cancel()
        {
            view.Abort();
            SyncPresentation();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (view != null && view.State == GlassQuickState.Closed && Visible)
                BeginInvoke(new Action(delegate { if (!IsDisposed && view.State == GlassQuickState.Closed) Cancel(); }));
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            hooks.Stop();
            if (inputTimer != null) inputTimer.Stop();
            if (view != null) view.Abort();
            base.OnHandleDestroyed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                hooks.Stop();
                if (inputTimer != null) inputTimer.Stop();
            }
            base.Dispose(disposing);
            if (disposing && inputTimer != null) inputTimer.Dispose();
        }

        internal static void Start(Companion capri)
        {
            Bound = capri;
            lastWatchKnown = false;
            if (capri != null) Prefs.Load(capri.QuickFolder);
            Refresh();
        }

        internal static void Refresh()
        {
            lastWatchKnown = false;
            bool wanted = GlassOn && Bound != null && Prefs.Games;
            if (!wanted)
            {
                if (watch != null) watch.Stop();
                if (hotkey != null) hotkey.Clear();
                gameOpen = false;
                if (shared != null && !shared.IsDisposed) shared.Cancel();
                return;
            }
            if (watch == null)
            {
                watch = new System.Windows.Forms.Timer { Interval = 3000 };
                watch.Tick += delegate { Watch(); };
            }
            watch.Start();
            Watch();
        }

        private static void Watch()
        {
            if (FrontWatch.Live && Game == defaultGame)
            {
                int stamp = FrontWatch.Stamp, tick = Environment.TickCount;
                if (lastWatchKnown && stamp == lastWatchStamp && unchecked(tick - lastWatchTick) < 15000) return;
                lastWatchStamp = stamp;
                lastWatchTick = tick;
                lastWatchKnown = true;
            }
            bool open;
            try { open = Game() != null; }
            catch (Exception) { open = false; }
            bool wasOpen = gameOpen;
            gameOpen = open;
            if (!open)
            {
                if (hotkey != null) hotkey.Clear();
                if (shared != null && !shared.IsDisposed && shared.view.State != GlassQuickState.Closed) shared.Cancel();
                return;
            }
            if (hotkey == null) hotkey = new GlassQuickKey { Pressed = Pressed };
            hotkey.Set(Prefs.Mods, Prefs.Vk);
            if (!wasOpen) GameStarted();
        }

        internal static void Stop()
        {
            hooks.Stop();
            if (watch != null) { watch.Dispose(); watch = null; }
            gameOpen = false;
            lastWatchKnown = false;
            if (hotkey != null) { hotkey.Dispose(); hotkey = null; }
            if (shared != null) { shared.Dispose(); shared = null; }
        }

        internal static void GameStarted()
        {
            if (!GlassOn || Bound == null || !Prefs.Games || Prefs.EdgeShown) return;
            Prefs.EdgeShown = true;
            Prefs.Save();
            Window().ShowHint();
        }

        private static GlassQuick Window()
        {
            if (shared == null || shared.IsDisposed) shared = new GlassQuick();
            return shared;
        }

        private static void Pressed()
        {
            if (shared != null && !shared.IsDisposed && shared.view.State == GlassQuickState.Open)
            {
                shared.Cancel();
                return;
            }
            if (!GlassOn || Bound == null || !Prefs.Games || !gameOpen) return;
            Window().OpenTools();
        }

        internal static List<GlassRow> Rows(Companion capri)
        {
            if (capri != null && Bound == null) { Bound = capri; Prefs.Load(capri.QuickFolder); }
            List<GlassRow> rows = new List<GlassRow>();
            string[] keys = GlassQuickPrefs.KeyNames;
            GlassRow open = Row("quick_key", "Open with", "Hold this in a game to show your quick tools.");
            open.Options = delegate { return keys; };
            open.Index = delegate { return Prefs.Key; };
            open.Value = delegate { return Prefs.KeyName.ToUpperInvariant(); };
            open.OptionEnabled = delegate(int at) { return at >= 0 && at < keys.Length; };
            open.Pick = delegate(int at) { if (open.OptionEnabled(at)) { Prefs.Key = at; Prefs.Save(); Refresh(); } };
            open.Step = delegate(int by) { if (by != 0) open.Pick((Prefs.Key + (by < 0 ? keys.Length - 1 : 1)) % keys.Length); };
            rows.Add(open);

            string[] switches = { "Off", "On" };
            GlassRow games = Row("quick_games", "In games", "Turn the quick tools on or off while you play.");
            games.Options = delegate { return switches; };
            games.On = delegate { return Prefs.Games; };
            games.Index = delegate { return Prefs.Games ? 1 : 0; };
            games.Value = delegate { return switches[Prefs.Games ? 1 : 0]; };
            games.OptionEnabled = delegate(int at) { return at == 0 || at == 1; };
            games.Flip = delegate { Prefs.Games = !Prefs.Games; Prefs.Save(); Refresh(); };
            games.Pick = delegate(int at) { if (at == 0 || at == 1) { if ((at == 1) != Prefs.Games) games.Flip(); } };
            games.Step = delegate(int by) { if (by % 2 != 0) games.Flip(); };
            rows.Add(games);

            string[] letGo = { "USES IT", "JUST CLOSES" };
            GlassRow let = Row("quick_letgo", "Let go", "What letting go of the key does.");
            let.Options = delegate { return letGo; };
            let.Index = delegate { return Prefs.LetGoUses ? 0 : 1; };
            let.Value = delegate { return letGo[Prefs.LetGoUses ? 0 : 1]; };
            let.OptionEnabled = delegate(int at) { return at == 0 || at == 1; };
            let.Pick = delegate(int at) { if (at == 0 || at == 1) { Prefs.LetGoUses = at == 0; Prefs.Save(); } };
            let.Step = delegate(int by) { if (by != 0) let.Pick(Prefs.LetGoUses ? 1 : 0); };
            rows.Add(let);

            string[] names = new string[GlassQuickTools.All.Length];
            for (int i = 0; i < names.Length; i++) names[i] = GlassQuickTools.All[i].Name;
            for (int i = 0; i < names.Length; i++)
            {
                int slot = i;
                GlassRow row = Row("quick_slot" + (slot + 1), "Key " + (slot + 1), "Which tool the " + (slot + 1) + " key uses.");
                row.Options = delegate { return names; };
                row.Index = delegate { return Prefs.Order[slot]; };
                row.Value = delegate { return names[Prefs.Order[slot]]; };
                row.OptionEnabled = delegate(int at) { return at >= 0 && at < names.Length; };
                row.Pick = delegate(int at) { if (row.OptionEnabled(at)) { Prefs.Put(slot, at); Prefs.Save(); } };
                row.Step = delegate(int by)
                {
                    if (by != 0) row.Pick((Prefs.Order[slot] + (by < 0 ? names.Length - 1 : 1)) % names.Length);
                };
                rows.Add(row);
            }
            return rows;
        }

        private static GlassRow Row(string id, string label, string hint)
        {
            return new GlassRow { Id = id, Label = label, Kind = "pick", Hint = hint };
        }

        internal static IGlassScene Shot(string name)
        {
            GlassQuickView scene = new GlassQuickView { Mock = true };
            if (name == "quick")
            {
                scene.Open(-1000);
                return scene;
            }
            if (name == "quick-use")
            {
                scene.Open(-1000);
                scene.Use(0, 0);
                return scene;
            }
            if (name == "quick-toast")
            {
                scene.Open(-1000);
                scene.Use(0, -1000);
                scene.StartToast(-1000);
                return scene;
            }
            return null;
        }

        private static GlassQuickTool Fake(string id, int[] runs, int at)
        {
            return new GlassQuickTool { Id = id, Name = id.ToUpperInvariant(), Icon = "clips", Hue = GlassHue.Cyan, What = "x", Run = delegate { runs[at]++; return null; } };
        }

        private static GlassQuickView Fresh(int[] runs, bool uses, Func<int, bool> held)
        {
            GlassQuickTool[] tools = new GlassQuickTool[7];
            for (int i = 0; i < tools.Length; i++) tools[i] = Fake("t" + (i + 1), runs, i);
            GlassQuickView view = new GlassQuickView { Tools = tools, Held = held, Mock = false };
            view.Prefs.LetGoUses = uses;
            return view;
        }

        private static int Ran(int[] runs)
        {
            int sum = 0;
            foreach (int count in runs) sum += count;
            return sum;
        }

        internal static void Smoke(List<string> checks)
        {
            bool down = true;
            Func<int, bool> held = delegate { return down; };
            int[] runs = new int[7];

            GlassQuickView idle = Fresh(runs, true, held);
            if (idle.State != GlassQuickState.Closed || idle.Moving(0)) throw new Exception("Closed quick tools were still asking for frames.");

            GlassQuickView wheel = Fresh(runs, true, held);
            wheel.Open(0);
            wheel.Scroll(1);
            wheel.Scroll(1);
            wheel.Update(300);
            if (wheel.Sel != 2) throw new Exception("The wheel did not move the pick down two slabs: " + wheel.Sel);
            wheel.Scroll(-5);
            wheel.Update(310);
            if (wheel.Sel != 0) throw new Exception("The wheel went past the first slab: " + wheel.Sel);
            wheel.Scroll(9);
            wheel.Update(320);
            if (wheel.Sel != 6 || Ran(runs) != 0) throw new Exception("The wheel went past the last slab or used a tool: " + wheel.Sel);

            GlassQuickView number = Fresh(runs, true, held);
            number.Open(0);
            number.Press(0x35);
            number.Update(300);
            if (number.Used != 4 || runs[4] != 1 || Ran(runs) != 1) throw new Exception("Key 5 did not use the fifth tool once.");
            number.Update(1000);
            if (number.State != GlassQuickState.Toast) throw new Exception("A used tool did not end in its toast.");
            number.Update(9000);
            if (number.State != GlassQuickState.Closed || number.Moving(9000)) throw new Exception("The toast never closed.");

            runs = new int[7];
            GlassQuickView pad = Fresh(runs, true, held);
            pad.Open(0);
            pad.Press(0x67);
            pad.Update(300);
            if (pad.Used != 6 || runs[6] != 1) throw new Exception("Numpad 7 did not use the seventh tool.");

            runs = new int[7];
            down = true;
            GlassQuickView letGo = Fresh(runs, true, held);
            letGo.Open(0);
            letGo.Press(0x28);
            letGo.Update(300);
            down = false;
            letGo.Update(400);
            if (letGo.Used != 1 || runs[1] != 1 || Ran(runs) != 1) throw new Exception("Letting go did not use the picked tool.");

            runs = new int[7];
            down = true;
            GlassQuickView justClose = Fresh(runs, false, held);
            justClose.Open(0);
            down = false;
            justClose.Update(400);
            if (justClose.State == GlassQuickState.Open || justClose.Used != -1 || Ran(runs) != 0) throw new Exception("Letting go used a tool when LET GO is JUST CLOSES.");

            runs = new int[7];
            down = true;
            GlassQuickView quick = Fresh(runs, true, held);
            quick.Open(0);
            down = false;
            quick.Update(100);
            if (quick.State != GlassQuickState.Open || !quick.Sticky || Ran(runs) != 0) throw new Exception("A quick tap did not keep the tools open.");
            down = true;
            quick.Update(200);
            if (quick.State == GlassQuickState.Open || Ran(runs) != 0) throw new Exception("Pressing the hotkey chord again on a sticky wheel did not cancel without running a tool.");

            runs = new int[7];
            down = true;
            GlassQuickView untouched = Fresh(runs, true, held);
            untouched.Open(0);
            down = false;
            untouched.Update(400);
            if (untouched.State == GlassQuickState.Open || Ran(runs) != 0) throw new Exception("Releasing an untouched wheel ran a clip.");

            runs = new int[7];
            GlassQuickView click = Fresh(runs, true, held);
            click.Open(0);
            int hit = click.HitSlot(new PointF(800, 104 + 3 * 66 + 20));
            if (hit != 3 || click.HitSlot(new PointF(20, 20)) != -1) throw new Exception("Quick tool hit testing missed its row.");
            foreach (GlassPath part in click.MenuShape())
                if (part.Bounds().Contains(new PointF(20, 20)) || part.Bounds().Size == click.Size)
                    throw new Exception("The Quick tools region can intercept distant game clicks.");
            bool reachable = false;
            foreach (GlassPath part in click.MenuShape()) reachable |= part.Bounds().Contains(new PointF(800, 320));
            if (!reachable) throw new Exception("The Quick tools region clips its clickable rows.");
            click.Click(hit, 100);
            click.Click(hit, 101);
            if (runs[3] != 1 || Ran(runs) != 1) throw new Exception("Click did not use exactly one tool.");

            runs = new int[7];
            bool physicalFive = false;
            GlassQuickView fallback = Fresh(runs, false, delegate(int vk) { return vk == 0x35 && physicalFive; });
            fallback.PollPhysicalKeys = true;
            fallback.Open(0);
            physicalFive = true;
            fallback.Update(100);
            if (runs[4] != 1 || Ran(runs) != 1) throw new Exception("Physical keyboard fallback failed.");
            fallback.Abort();
            if (fallback.State != GlassQuickState.Closed || fallback.Moving(200)) throw new Exception("Abort left the wheel alive.");

            runs = new int[7];
            down = true;
            GlassQuickView escape = Fresh(runs, true, held);
            escape.Open(0);
            escape.Press(0x1B);
            escape.Update(300);
            down = false;
            escape.Update(400);
            if (escape.State == GlassQuickState.Open || escape.Used != -1 || Ran(runs) != 0) throw new Exception("Esc used a tool.");
            escape.Update(5000);
            if (escape.State != GlassQuickState.Closed || escape.Moving(5000)) throw new Exception("Esc did not close the quick tools for good.");

            GlassQuickTool[] real = GlassQuickTools.All;
            if (real.Length != 7 || real[0].Name != "CLIP THAT" || real[6].Name != "HIDE") throw new Exception("The seven quick tools changed.");
            if ((Styles & 0x08000000) == 0 || (Styles & 0x20) != 0) throw new Exception("The quick window can steal focus or lose mouse clicks.");
            GlassQuickPrefs altP = new GlassQuickPrefs { Key = Array.IndexOf(GlassQuickPrefs.KeyNames, "Alt+P") };
            if (altP.Key < 0 || altP.Mods != 1 || altP.Vk != 0x50) throw new Exception("Alt+P is not a valid quick tools hotkey.");
            if (Rows(null).Count != 10) throw new Exception("The quick tools settings lost a row.");
            checks.Add("PASS quick tools: wheel, keys, keyboard fallback and mouse clicks select tools; untouched release and cancellation never run a clip; deliberate release respects the setting; closed means no frames; the window does not activate");
        }
    }
}
