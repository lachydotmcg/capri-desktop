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
        private static readonly Stopwatch clock = Stopwatch.StartNew();
        private const float SigilMs = 260;
        internal const int Call = 4, End = 5, First = 6;
        private const int CallTop = 63, CallHeight = 46, TrayTop = 112, TrayHeight = (int)GlassCallSigil.Top, EndX = 100;
        private const int TrayCaption = TrayTop + TrayHeight + 8, LiveCaption = 119, CaptionHeight = 35, CaptionWidth = 300;
                private readonly Action<int> pick;
        private GlassAnim row = new GlassAnim(), tray;
        private int live, last = -1, glance, hover;
        private GlassPose drop;
        private readonly GlassPose[] items = new GlassPose[Names.Length];
        internal int Down { get; private set; }

        internal GlassCallRow(Action<int> pick) { this.pick = pick; }

        internal static double Now { get { return clock.Elapsed.TotalMilliseconds; } }
        internal bool Open { get { return tray != null; } }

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

        internal bool Hover(int part)
        {
            if (part == hover) return false;
            hover = part;
            if (part >= First) glance = part - First;
            return true;
        }

        internal void Press(int part) { Down = part; }

        internal bool Release(int part, double now)
        {
            int down = Down;
            Down = 0;
            if (down < Call) return false;
            if (down != part) return true;
            if (part == Call)
            {
                if (!Close())
                {
                    glance = Active < 0 ? 0 : Active;
                    tray = new GlassAnim();
                    tray.Play("drop", now);
                }
            }
            else
            {
                int mode = part == End ? Active : part - First;
                Close();
                if (mode >= 0)
                {
                    last = mode;
                    pick(mode);
                }
            }
            return true;
        }

        internal bool Close()
        {
            if (!Open) return false;
            tray = null;
            if (hover >= First) hover = 0;
            Down = 0;
            return true;
        }

        internal void Hide()
        {
            Close();
            Down = hover = 0;
            row = new GlassAnim();
        }

        internal bool Moving(double now) { return row.Moving(now) || Open && tray.Moving(now); }

        private int CaptionTop { get { return Open ? TrayCaption : live != 0 ? LiveCaption : 0; } }

        private static int Px(float value, float s) { return (int)Math.Round(value * s); }

        internal int Gutter(float s)
        {
            return CaptionTop == 0 ? 0 : (Px(CaptionWidth, s / 1.5f) - TalkPill.Measure(s).Width) / 2;
        }

        internal int Height(float s) { return Px(CaptionTop == 0 ? CallTop + CallHeight : CaptionTop + CaptionHeight, s / 1.5f); }

        internal bool Holds(Point point, float s, bool chatting)
        {
            Size size = TalkPill.Measure(s);
            int x = point.X - Gutter(s);
            if (Open && point.Y >= Px(TrayTop, s / 1.5f)) return point.X >= 0 && point.X < Px(CaptionWidth, s / 1.5f) && point.Y < Height(s);
            int width = chatting && point.Y < size.Height ? TalkPill.MicBody(s).Right + (int)Math.Round(3 * s) : size.Width;
            return x >= 0 && x < width && point.Y >= 0 && point.Y < Height(s);
        }

        internal int Hit(Point point, float s, bool chatting)
        {
            if (!Holds(point, s, chatting)) return 0;
            int x = point.X - Gutter(s);
            if (point.Y < TalkPill.Measure(s).Height) return TalkPill.PartAt(x, s, chatting);
            float k = s / 1.5f;
            if (Box(s, CallTop, CallHeight).Contains(x, point.Y)) return live != 0 && x >= EndX * k ? End : Call;
            if (Open && drop.Opacity > 0)
            {
                int plate = GlassCallSigil.At(x / k, (point.Y - Px(TrayTop, k)) / k);
                if (plate >= 0 && items[plate].Opacity > 0) return First + plate;
            }
            return 0;
        }

        private static Rectangle Box(float s, int top, int height)
        {
            Rectangle body = TalkPill.Body(s);
            float k = s / 1.5f;
            return new Rectangle(body.Left, Px(top, k) + body.Top, body.Width, Px(height, k) - body.Top * 2);
        }

        private static float Light(GlassAnim anim, string key, bool on, double now)
        {
            return anim.Value(key, on ? 1f : 0f, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, now);
        }

        private float Punch(GlassAnim anim, string key, int part, double now)
        {
            bool down = Down == part && GlassMotion.Effective == GlassMotionMode.Full;
            return anim.Value(key, down ? GlassMoves.SmallPunch : 1, down ? GlassMoves.PunchMs : GlassMoves.BounceMs, GlassEase.Back, GlassKind.Move, now);
        }

        internal Bitmap Render(float s, Bitmap pill, double now)
        {
            int gutter = Gutter(s), width = Math.Max(pill.Width, TalkPill.Measure(s).Width + gutter) + gutter;
            Bitmap image = new Bitmap(width, Height(s), PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(image))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(pill, gutter, 0);
                g.CompositingMode = CompositingMode.SourceOver;
                Setup(g);
                g.TranslateTransform(gutter, 0);
                int active = Active;
                DrawCall(g, s, active, now);
                if (Open) DrawTray(g, s, now);
                if (CaptionTop != 0) DrawCaption(g, s, active, Open ? drop.Opacity : 1);
            }
            return image;
        }

        private void DrawCall(Graphics g, float s, int active, double now)
        {
            float k = s / 1.5f;
            Rectangle box = Box(s, CallTop, CallHeight);
            float light = Light(row, "call", Open || hover == Call || active >= 0, now);
            float endLight = Light(row, "end", active >= 0 && hover == End, now);
            float punch = Punch(row, "call-press", Call, now), endPunch = Punch(row, "end-press", End, now);
            float arrow = row.Value("arrow", Open ? GlassMoves.DropAngle : 0, GlassMoves.DropArrowMs, GlassEase.Out, GlassKind.Move, now);
            TalkPill.Plate(g, box, s, Rectangle.Empty, BubbleLook.Pink, BubbleLook.Cyan, delegate(Graphics inside)
            {
                RectangleF button = active < 0 ? box : RectangleF.FromLTRB(box.Left, box.Top, EndX * k, box.Bottom);
                float centre = box.Left + box.Width / 2f, middle = box.Top + box.Height / 2f;
                float x = button.Left + button.Width / 2f + (active < 0 ? 0 : k);
                GraphicsState saved = Zoom(inside, punch, x, middle);
                Fill(inside, button, BubbleLook.Cyan, light * 40);
                string label = active < 0 ? "CALL" : "ON CALL";
                using (Font font = Look.Mono(12.75f * k, FontStyle.Regular))
                {
                    float wide = Measure(inside, label, font);
                    float left = x - (wide + (active < 0 ? 37 : 22) * k) / 2f;
                    GlassIcons.Plain(new GlassCallInk(inside), active < 0 ? "call" : Icons[active], new RectangleF(left, middle - 8 * k, 16 * k, 16 * k), Mix(TalkPill.Idle, BubbleLook.Cyan, light));
                    Words(inside, label, font, Mix(TalkPill.Caption, BubbleLook.Cyan, light), left + 22 * k, middle);
                    if (active < 0)
                    {
                        float cx = left + wide + 32.5f * k;
                        GraphicsState turn = inside.Save();
                        inside.TranslateTransform(cx, middle);
                        inside.RotateTransform(arrow);
                        using (Brush ink = new SolidBrush(Mix(BubbleLook.Dim, BubbleLook.Cyan, light)))
                            inside.FillPolygon(ink, new[] { new PointF(-4.5f * k, -3 * k), new PointF(4.5f * k, -3 * k), new PointF(0, 3 * k) });
                        inside.Restore(turn);
                    }
                    inside.Restore(saved);
                    if (active >= 0)
                    {
                        RectangleF end = RectangleF.FromLTRB(button.Right, box.Top, box.Right, box.Bottom);
                        saved = Zoom(inside, endPunch, end.Left + end.Width / 2f, middle);
                        Fill(inside, end, BubbleLook.Red, endLight * 51);
                        Words(inside, "END", font, Mix(BubbleLook.Red, Color.FromArgb(255, 84, 104), endLight), end.Left + end.Width / 2f - k, middle, true);
                        inside.Restore(saved);
                        using (Pen seam = new Pen(Neon.Tone(66, 72, 86), 2 * k))
                            inside.DrawLine(seam, (EndX + 2.25f) * k, middle - 8 * k, (EndX - 2.25f) * k, middle + 8 * k);
                    }
                }
            });
        }

        internal Point PlatePoint(int index, float s)
        {
            float k = s / 1.5f;
            PointF centre = GlassCallSigil.Centre(index);
            return new Point(Gutter(s) + (int)Math.Round(centre.X * k), Px(TrayTop, k) + (int)Math.Round(centre.Y * k));
        }

        private void DrawTray(Graphics g, float s, double now)
        {
            float k = s / 1.5f;
            GlassMotionMode mode = GlassMotion.Effective;
            float t = tray.Run("drop", 0, mode == GlassMotionMode.Reduced ? GlassMoves.ReducedInMs : GlassMoves.DropMs, now);
            drop = mode == GlassMotionMode.Full ? GlassMoves.Drop(t) : new GlassPose(mode == GlassMotionMode.Off ? 1 : GlassMoves.FadeIn(t));
            float sigil = mode == GlassMotionMode.Full ? tray.Run("drop", 0, SigilMs, now) : 1;
            GraphicsState saved = g.Save();
            g.TranslateTransform(0, Px(TrayTop, k));
            using (Font font = Look.Mono(11f, FontStyle.Regular))
                for (int i = 0; i < items.Length; i++)
                {
                    float part = mode == GlassMotionMode.Full ? tray.Run("drop", i * GlassMoves.DropSecondMs, GlassMoves.DropItemMs, now) : 1;
                    items[i] = GlassMoves.Up(part);
                    float slide = mode == GlassMotionMode.Full ? GlassEase.Out.At(part) : 1;
                    float light = Light(tray, Icons[i], i == glance, now);
                    float punch = Punch(tray, Icons[i] + "-press", First + i, now);
                    PointF centre = GlassCallSigil.Centre(i);
                    GraphicsState pressed = Zoom(g, punch, centre.X * k, centre.Y * k);
                    string icon = Icons[i];
                    GlassCallSigil.DrawPlate(g, k, i, Names[i], light, slide * drop.Opacity, IsLive(i), font, delegate(Graphics plate, RectangleF box, Color tone, float alpha)
                    {
                        GlassIcons.Plain(new GlassCallInk(plate), icon, box, tone);
                    });
                    g.Restore(pressed);
                }
            GlassCallSigil.DrawSigil(g, k, sigil, drop.Opacity);
            g.Restore(saved);
        }

        private void DrawCaption(Graphics g, float s, int active, float opacity)
        {
            if (opacity <= 0) return;
            int index = Open ? glance : active;
            string line = Open ? Tips[index] : LiveTips[index];
            float k = s / 1.5f, x = TalkPill.Measure(s).Width / 2f, y = CaptionTop * k;
            using (Font name = Look.Mono(12.75f * k, FontStyle.Regular))
            using (Font tip = Look.Mono(12 * k, FontStyle.Regular))
            {
                int alpha = (int)Math.Round(255 * opacity);
                Tracked(g, Names[index].ToUpperInvariant(), name, Color.FromArgb(alpha, BubbleLook.Cyan), x, y + 6.375f * k, 1.53f * k, true);
                GraphicsState saved = g.Save();
                float fit = Math.Min(1, (CaptionWidth - 4) * k / Measure(g, line, tip));
                g.TranslateTransform(x, 0);
                g.ScaleTransform(fit, 1);
                Words(g, line, tip, Color.FromArgb(alpha, TalkPill.Caption), 0, y + 26.15f * k, true);
                g.Restore(saved);
            }
        }

        internal static void Setup(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }

        private static GraphicsState Zoom(Graphics g, float scale, float x, float y)
        {
            GraphicsState saved = g.Save();
            if (scale != 1) { g.TranslateTransform(x, y); g.ScaleTransform(scale, scale); g.TranslateTransform(-x, -y); }
            return saved;
        }

        internal static void Fill(Graphics g, RectangleF box, Color colour, float alpha)
        {
            if (alpha <= 0) return;
            using (Brush fill = new SolidBrush(Color.FromArgb((int)Math.Round(alpha), colour))) g.FillRectangle(fill, box);
        }

        private static Color Mix(Color from, Color to, float t)
        {
            return Color.FromArgb((int)Math.Round(from.R + (to.R - from.R) * t), (int)Math.Round(from.G + (to.G - from.G) * t), (int)Math.Round(from.B + (to.B - from.B) * t));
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
                using (Bitmap pill = TalkPill.Render(1.5f, 0))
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
                    using (Bitmap closed = row.Render(1.5f, pill, 0))
                    {
                        if (closed.Size != new Size(150, 109) || closed.GetPixel(25, 82).A < 240 || closed.GetPixel(20, 18) != pill.GetPixel(20, 18) || row.Hit(new Point(75, 85), 1.5f, false) != Call)
                            throw new Exception("The CALL row did not share the pill's width and drawing.");
                    }
                    for (int i = 0; i < Names.Length; i++)
                    {
                        call.DropDownItems[i].PerformClick();
                        if (picked != i || mask != 1 << i) throw new Exception("The Call menu picked the wrong mode.");
                        row.SetLive(mask);
                        Click(row, Call, 100);
                        using (Bitmap open = row.Render(1.5f, pill, 100))
                        {
                            Point at = row.PlatePoint(i, 1.5f);
                            int part = row.Hit(at, 1.5f, false);
                            row.Hover(part);
                            if (!row.Open || !row.Holds(at, 1.5f, false) || open.Size != new Size(300, TrayCaption + CaptionHeight) || part != First + i || row.glance != i || row.Moving(100))
                                throw new Exception("The tray did not open, hold the pill or hit the right mode.");
                            Click(row, part, 101);
                        }
                        if (row.Open || mask != 0 || picked != i || count != i * 4 + 2) throw new Exception("A live tray pick did not use the same toggle as the menu.");
                        row.SetLive(0);
                        Click(row, Call, 102);
                        using (Bitmap open = row.Render(1.5f, pill, 102))
                            Click(row, row.Hit(row.PlatePoint(i, 1.5f), 1.5f, false), 103);
                        if (row.Open || mask != 1 << i || picked != i || count != i * 4 + 3) throw new Exception("An idle tray pick did not start its mode.");
                        call.DropDownItems[i].PerformClick();
                        if (mask != 0 || picked != i || count != (i + 1) * 4) throw new Exception("The Call menu did not end the tray's mode.");
                    }
                    row.SetLive(4);
                    using (Bitmap live = row.Render(1.5f, pill, 200))
                    {
                        int end = row.Hit(new Point(row.Gutter(1.5f) + 125, 85), 1.5f, false);
                        if (end != End || live.GetPixel(95, 85).G <= live.GetPixel(200, 83).G) throw new Exception("The live call row lost its cyan plate or End button.");
                        mask = 4;
                        Click(row, end, 201);
                        if (mask != 0 || picked != 2) throw new Exception("End did not toggle the live call.");
                    }
                    row.SetLive(0);
                    Click(row, Call, 300);
                    if (!row.Close() || row.Open) throw new Exception("Esc did not close the tray.");
                    Click(row, Call, 301);
                    row.Hide();
                    if (row.Open || row.Down != 0 || row.Moving(301)) throw new Exception("Hiding her pill left the call tray open or moving.");
                }
                using (ContextMenuStrip menu = SampleMenu(new GlassCallMenu(), false, fake, delegate { return mask; }))
                {
                    GlassCallMenu.Pick(Find(menu.Items, "Call"), 2);
                    if (mask != 4 || picked != 2) throw new Exception("Capri Camera did not use its fallback action.");
                }
                checks.Add("PASS Call and its menu share five toggles, Size keeps five sizes, and the tray closes on pick, Esc and hide");
                SmokeMotion();
                checks.Add("PASS CALL hover, press and tray motion follow Full, Reduced and Off and stop when settled");
            }
            finally { GlassMotion.Setting = was; }
        }

        internal static int Shot(string[] args)
        {
            try
            {
                string folder = args[1];
                Directory.CreateDirectory(folder);
                float s = 2f;
                GlassMotion.Setting = GlassMotionMode.Full;
                GlassCallRow row = new GlassCallRow(delegate { });
                using (Bitmap pill = TalkPill.Render(s, 0))
                {
                    row.Render(s, pill, 0).Dispose();
                    row.Press(Call);
                    row.Release(Call, 300);
                    for (int frame = 0; frame < 96; frame++)
                    {
                        double now = 300 + frame * 50;
                        int glance = frame < 20 ? 0 : Math.Min(4, (frame - 20) / 12);
                        if (frame >= 80) glance = 2;
                        row.Hover(First + glance);
                        row.SetLive(frame >= 86 ? 1 : 0);
                        using (Bitmap image = row.Render(s, pill, now))
                        using (Bitmap desk = new Bitmap(image.Width + 40, image.Height + 40, PixelFormat.Format32bppArgb))
                        {
                            using (Graphics g = Graphics.FromImage(desk))
                            {
                                using (LinearGradientBrush ground = new LinearGradientBrush(new Rectangle(Point.Empty, desk.Size), Color.FromArgb(28, 36, 52), Color.FromArgb(12, 14, 22), 90f))
                                    g.FillRectangle(ground, new Rectangle(Point.Empty, desk.Size));
                                g.DrawImageUnscaled(image, 20, 20);
                            }
                            desk.Save(Path.Combine(folder, frame.ToString("000") + ".png"), ImageFormat.Png);
                        }
                    }
                }
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error.ToString()); return 1; }
        }

        private static void Click(GlassCallRow row, int part, double now)
        {
            row.Press(part);
            if (!row.Release(part, now)) throw new Exception("A call button did not take its click.");
        }

        private static void SmokeMotion()
        {
            using (Bitmap pill = TalkPill.Render(1.5f, 0))
            foreach (GlassMotionMode mode in new[] { GlassMotionMode.Full, GlassMotionMode.Reduced, GlassMotionMode.Off })
            {
                GlassMotion.Setting = mode;
                GlassCallRow row = new GlassCallRow(delegate { });
                row.Render(1.5f, pill, 0).Dispose();
                row.Hover(Call);
                row.Press(Call);
                row.Render(1.5f, pill, 10).Dispose();
                row.Render(1.5f, pill, 70).Dispose();
                float light = Light(row.row, "call", true, 70);
                if (mode == GlassMotionMode.Full && (light <= .5f || light >= 1 || row.Punch(row.row, "call-press", Call, 70) != GlassMoves.SmallPunch) ||
                    mode == GlassMotionMode.Reduced && (light != .5f || row.Punch(row.row, "call-press", Call, 70) != 1) ||
                    mode == GlassMotionMode.Off && (light != 1 || row.Moving(70)))
                    throw new Exception("The CALL light or punch used the wrong motion timing.");
                row.Release(Call, 75);
                row.Render(1.5f, pill, 110).Dispose();
                if (mode == GlassMotionMode.Full && (!(row.drop.Y < 0 && row.drop.ScaleY < 1) || row.items[0].Opacity <= 0 || row.items[4].Opacity != 0) ||
                    mode == GlassMotionMode.Reduced && (!(row.drop.Opacity > 0 && row.drop.Opacity < 1) || row.drop.Y != 0 || row.drop.ScaleY != 1 || row.items[4].Opacity != 1) ||
                    mode == GlassMotionMode.Off && (row.drop.Opacity != 1 || row.drop.ScaleY != 1 || row.Moving(110)))
                    throw new Exception("The call tray used the wrong motion mode.");
                row.Render(1.5f, pill, 75 + GlassMoves.DropItemMs + 4 * GlassMoves.DropSecondMs).Dispose();
                if (row.drop.ScaleY != 1 || row.items[4].Opacity != 1 || row.Moving(75 + GlassMoves.DropItemMs + 4 * GlassMoves.DropSecondMs))
                    throw new Exception("The call tray kept moving after it opened.");
            }
        }
    }

    internal sealed class GlassCallMenu : ToolStripRenderer
    {
        internal static readonly Color Background = Color.FromArgb(34, 14, 20);
        private static readonly Color Wine = Color.FromArgb(245, Background), Edge = Color.FromArgb(232, 66, 70);
        private static readonly Color Ink = Color.FromArgb(245, 128, 120), Dim = Color.FromArgb(181, 112, 107);
        private static readonly Color Coral = Color.FromArgb(240, 96, 90), Dark = Color.FromArgb(30, 12, 16);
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
            using (Brush line = new SolidBrush(Edge))
            {
                box.Inflate(-Scale, -Scale);
                using (GraphicsPath inside = Panel(box, 8.4142f * Scale)) shape.AddPath(inside, false);
                g.FillPath(line, shape);
            }
        }

        private void Divider(Graphics g, Rectangle area, int width)
        {
            using (Brush line = new SolidBrush(Color.FromArgb(102, Edge)))
                g.FillRectangle(line, Px(10) - area.Left, Px(4), width - Px(20), Math.Max(1, Px(1)));
        }

        private void Row(Graphics g, ToolStripMenuItem row, Size size, bool hot, bool arrowLeft)
        {
            hot = hot && row.Enabled;
            Color colour = hot ? Dark : row.Enabled ? Ink : Dim;
            if (hot) GlassCallRow.Fill(g, new RectangleF(PointF.Empty, size), Coral, 255);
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
                    GlassCallRow.Tracked(g, "NEW", font, hot ? Dark : GlassMoves.Cyan, right - 26 * Scale, y, 1.26f * Scale, true);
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
            Row(e.Graphics, item, item.Size, item.Selected || item.Pressed, left);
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
        private readonly Stack<float> layers = new Stack<float>();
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
        public override void Pop() { opacity = layers.Pop(); }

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
        public override void PushClip(RectangleF r) { throw new NotSupportedException(); }
        public override void PushClip(GlassPath shape) { throw new NotSupportedException(); }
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
