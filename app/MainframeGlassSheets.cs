using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        internal static string ResourcesSummary(UseView view) { return ResourcesSheet.Summary(view); }

        internal static string SpendRowName(SpendRow row) { return SpendSheet.RowName(row); }

        internal static string SpendRowCost(SpendRow row) { return SpendSheet.Cost(row); }

        internal static bool WakeArm(string command)
        {
            if (command == null) return false;
            try
            {
                System.Diagnostics.ProcessStartInfo start = new System.Diagnostics.ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand " + Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(command)));
                start.UseShellExecute = true;
                start.Verb = "runas";
                start.WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden;
                using (System.Diagnostics.Process run = System.Diagnostics.Process.Start(start))
                    return run != null && run.WaitForExit(30000);
            }
            catch (Exception) { return false; }
        }
    }

    internal sealed class GlassArm
    {
        private string id;
        private int at;

        internal bool Press(string key, int now)
        {
            if (id == key && unchecked(now - at) <= 4000)
            {
                id = null;
                return true;
            }
            id = key;
            at = now;
            return false;
        }

        internal bool Is(string key, int now) { return id == key && unchecked(now - at) <= 4000; }

        internal void Clear() { id = null; }
    }

    internal static class GlassSheetKit
    {
        internal static readonly Color Red = Color.FromArgb(255, 95, 88);
        internal static readonly Color Ink = Color.FromArgb(255, 138, 132);
        internal static readonly Color Dim = Color.FromArgb(201, 116, 111);
        internal static readonly Color Val = Color.FromArgb(245, 128, 120);
        internal static readonly Color Cyan = Color.FromArgb(94, 240, 246);
        internal static readonly Color Lbl = Color.FromArgb(240, 90, 94);
        internal static readonly Color Border = Color.FromArgb(232, 66, 70);
        internal static readonly Color Dark = Color.FromArgb(22, 10, 14);

        internal static GlassFont F(GlassFace face, int weight, float size, float spacing, float line, bool upper)
        {
            return new GlassFont(face, weight, size, spacing, line, upper);
        }

        internal static readonly GlassFont Sub = F(GlassFace.Mono, 400, 12, 0, 16.2f, false);
        internal static readonly GlassFont Note = F(GlassFace.Mono, 400, 11.5f, 0, 16.1f, false);
        internal static readonly GlassFont Label = F(GlassFace.Title, 700, 9.5f, .2f, 11.4f, true);
        internal static readonly GlassFont Crumb = F(GlassFace.Title, 700, 8.5f, .2f, 10.2f, true);
        internal static readonly GlassFont Heading = F(GlassFace.Title, 700, 22, .05f, 22, false);
        internal static readonly GlassFont SpineText = F(GlassFace.Title, 700, 13, .1f, 15, true);
        internal static readonly GlassFont Hv = F(GlassFace.Mono, 400, 15, 0, 15, false);
        internal static readonly GlassFont Hl = F(GlassFace.Rajdhani, 700, 9.5f, .18f, 9.5f, true);
        internal static readonly GlassFont Mt = F(GlassFace.Mono, 400, 12, 0, 12, false);
        internal static readonly GlassFont BandT = F(GlassFace.Rajdhani, 700, 16, .1f, 16, true);
        internal static readonly GlassFont BandN = F(GlassFace.Rajdhani, 700, 12, 0, 12, false);
        internal static readonly GlassFont Pn = F(GlassFace.Rajdhani, 700, 14, .08f, 14, true);
        internal static readonly GlassFont Ps = F(GlassFace.Mono, 400, 11, 0, 11, false);
        internal static readonly GlassFont Pv = F(GlassFace.Mono, 400, 12.5f, 0, 12.5f, false);
        internal static readonly GlassFont PvHead = F(GlassFace.Title, 700, 9.5f, .16f, 9.5f, true);
        internal static readonly GlassFont PvOff = F(GlassFace.Mono, 400, 11.5f, .1f, 11.5f, false);
        internal static readonly GlassFont RowLabel = F(GlassFace.Rajdhani, 600, 15, .06f, 15, false);
        internal static readonly GlassFont Pick = F(GlassFace.Rajdhani, 700, 14, .12f, 14, true);
        internal static readonly GlassFont Stat = F(GlassFace.Rajdhani, 700, 12, .18f, 12, true);
        internal static readonly GlassFont Big = F(GlassFace.Rajdhani, 700, 34, .02f, 34, false);
        internal static readonly GlassFont H2 = F(GlassFace.Rajdhani, 700, 19, .06f, 20.9f, false);
        internal static readonly GlassFont Sec = F(GlassFace.Title, 700, 11, .16f, 11, true);
        internal static readonly GlassFont Tn = F(GlassFace.Rajdhani, 600, 14.5f, .04f, 15.95f, false);
        internal static readonly GlassFont Tl = F(GlassFace.Mono, 400, 11, 0, 13.75f, false);
        internal static readonly GlassFont Tw = F(GlassFace.Rajdhani, 700, 11, .14f, 11, true);
        internal static readonly GlassFont StripT = F(GlassFace.Rajdhani, 700, 14, .12f, 14, true);
        internal static readonly GlassFont Fl = F(GlassFace.Title, 700, 9, .16f, 9, true);
        internal static readonly GlassFont Fv = F(GlassFace.Rajdhani, 700, 14, .06f, 14, true);
        internal static readonly GlassFont Pline = F(GlassFace.Mono, 400, 12.5f, 0, 16.9f, false);
        internal static readonly GlassFont PresetV = F(GlassFace.Rajdhani, 700, 24, .14f, 24, true);
        internal static readonly GlassFont KeyText = F(GlassFace.Title, 700, 10, .12f, 10, true);
        internal static readonly GlassFont Field = F(GlassFace.Mono, 400, 12, 0, 12, false);

        internal static readonly GlassGradient Grid1 = GlassGradient.Stripes(0, Color.FromArgb(8, 255, 95, 88), 1, 32);
        internal static readonly GlassGradient Grid2 = GlassGradient.Stripes(90, Color.FromArgb(8, 255, 95, 88), 1, 32);
        internal static readonly GlassGradient Scan = GlassGradient.Stripes(0, Color.FromArgb(6, 255, 255, 255), 1, 3);
        internal static readonly GlassGradient SpineScan = GlassGradient.Stripes(0, Color.FromArgb(23, 40, 10, 14), 1, 3);
        internal static readonly GlassGradient Hatch = GlassGradient.Stripes(135, Color.FromArgb(26, 255, 95, 88), 1.5f, 5);
        internal static readonly GlassGradient Cell = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(140, 44, 10, 16)), new GlassStop(1, Color.FromArgb(184, 14, 5, 8)));
        internal static readonly GlassGradient Ticks = GlassGradient.Stripes(90, Color.FromArgb(102, 255, 95, 88), 1, 39.2f);

        private static GlassImage face;
        private static bool faceTried;

        internal static RectangleF R(float x, float y, float w, float h) { return new RectangleF(x, y, w, h); }

        internal static Color A(Color c, float alpha) { return Color.FromArgb((int)Math.Round(alpha * 255), c); }

        internal static float Width(GlassCanvas g, string text, GlassFont font)
        {
            return g.Measure(text, font, 100000, 1).Width;
        }

        internal static void Left(GlassCanvas g, string text, GlassFont font, Color c, float x, float y)
        {
            g.Text(text, font, c, new RectangleF(x, y, 100000, font.Line), GlassAlign.Left, 1, false);
        }

        internal static void Right(GlassCanvas g, string text, GlassFont font, Color c, float right, float y)
        {
            g.Text(text, font, c, new RectangleF(right - 2000, y, 2000, font.Line), GlassAlign.Right, 1, false);
        }

        internal static void Centre(GlassCanvas g, string text, GlassFont font, Color c, RectangleF box)
        {
            g.Text(text, font, c, new RectangleF(box.X, box.Y + (box.Height - font.Line) / 2, box.Width, font.Line), GlassAlign.Center, 1, false);
        }

        internal static void Wrap(GlassCanvas g, string text, GlassFont font, Color c, float x, float y, float width, int lines)
        {
            g.Text(text, font, c, new RectangleF(x, y, width, font.Line * Math.Max(1, lines)), GlassAlign.Left, lines, lines > 0);
        }

        internal static float WrapHeight(GlassCanvas g, string text, GlassFont font, float width)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return g.Measure(text, font, width, 0).Height;
        }

        internal static float Flow(GlassCanvas g, GlassFont font, float x, float y, float width, List<KeyValuePair<string, Color>> parts)
        {
            float space = Math.Max(1, Width(g, "a a", font) - Width(g, "aa", font));
            float cx = x, cy = y;
            foreach (KeyValuePair<string, Color> part in parts)
            {
                string[] words = part.Key.Split(' ');
                for (int i = 0; i < words.Length; i++)
                {
                    if (i > 0) cx += space;
                    string word = words[i];
                    if (word.Length == 0) continue;
                    float w = Width(g, word, font);
                    if (cx > x && cx + w > x + width + .5f) { cx = x; cy += font.Line; }
                    Left(g, word, font, part.Value, cx, cy);
                    cx += w;
                }
            }
            return cy + font.Line;
        }

        internal static List<KeyValuePair<string, Color>> Parts(params object[] pairs)
        {
            List<KeyValuePair<string, Color>> list = new List<KeyValuePair<string, Color>>();
            for (int i = 0; i + 1 < pairs.Length; i += 2) list.Add(new KeyValuePair<string, Color>((string)pairs[i], (Color)pairs[i + 1]));
            return list;
        }

        internal static void Band(GlassCanvas g, float x, float y, float width, string title, string count)
        {
            g.Save();
            g.Translate(x, 0);
            Band(g, y, width, title, count);
            g.Restore();
        }

        internal static void Band(GlassCanvas g, float y, float width, string title, string count)
        {
            Left(g, title, BandT, Red, 0, y + 6);
            if (count != null) Left(g, count, BandN, Cyan, Width(g, title, BandT) + 8, y + 8);
            g.Fill(R(0, y + 28, width, 1), A(Border, .45f));
        }

        internal static void RowLine(GlassCanvas g, float y, float width, float alpha)
        {
            g.Fill(R(0, y, width, 1), A(Red, alpha));
        }

        internal static void Section(GlassCanvas g, string text, float y)
        {
            Left(g, text, Sec, Lbl, 0, y + 7.5f);
        }

        internal static void Hatched(GlassCanvas g, RectangleF r, Color rim)
        {
            g.Fill(r, Color.FromArgb(153, 40, 8, 14));
            g.Fill(r, Hatch, r);
            g.Inset(r, rim, 1);
        }

        internal static bool Key(GlassUi ui, string id, RectangleF r, string text, Color ink, Color rim, bool chevron, float alpha)
        {
            GlassCanvas g = ui.G;
            bool click = ui.Hit(id, r);
            float hover = ui.HoverT(id, 140);
            if (alpha < 1) g.PushOpacity(alpha);
            if (hover > 0) g.Fill(GlassPath.CutBottomRight(r, 7), Color.FromArgb((int)Math.Round(46 * hover), 232, 66, 70));
            bool ring = ui.Focus == id && ui.KeyboardUsed;
            g.Fill(GlassPath.RimBottomRight(r, 7, 1), ring ? Cyan : rim);
            Color shown = hover > 0 && ink.ToArgb() == Val.ToArgb() ? Color.FromArgb(255, 179, 172) : ink;
            if (chevron)
            {
                Left(g, text, KeyText, shown, r.X + 9, r.Y + (r.Height - KeyText.Line) / 2);
                GlassIcons.Plain(g, "chevron-right", R(r.Right - 15, r.Y + (r.Height - 9) / 2, 6, 9), shown);
            }
            else Centre(g, text, KeyText, shown, r);
            if (alpha < 1) g.Pop();
            return click && alpha >= 1;
        }

        internal static bool Key(GlassUi ui, string id, RectangleF r, string text)
        {
            return Key(ui, id, r, text, Val, A(Border, .85f), false, 1);
        }

        internal static float KeyWidth(GlassCanvas g, string text)
        {
            return (float)Math.Ceiling(Width(g, text, KeyText)) + 18;
        }

        internal static bool Toggle(GlassUi ui, string id, RectangleF hit, RectangleF box, bool on)
        {
            GlassCanvas g = ui.G;
            bool click = ui.Hit(id, hit);
            if (on)
            {
                g.Fill(box, Cyan);
                g.Inset(box, Dark, 4);
                g.Inset(box, Cyan, 1);
            }
            else g.Inset(box, Red, 1);
            if (ui.Focus == id && ui.KeyboardUsed) ui.FocusRing(id, box);
            return click;
        }

        internal static void Card(GlassCanvas g, RectangleF r, float cut, Color fill, Color rim)
        {
            g.Fill(GlassPath.CutBottomRight(r, cut), fill);
            g.Fill(GlassPath.RimBottomRight(r, cut, 1), rim);
        }

        internal static GlassImage Face()
        {
            if (face != null || faceTried) return face;
            faceTried = true;
            try
            {
                Bitmap art = CompanionArt.Face();
                if (art != null) face = new GlassImage(art);
            }
            catch (Exception) { face = null; }
            return face;
        }

        internal static void FaceAt(GlassCanvas g, RectangleF r)
        {
            GlassImage picture = Face();
            g.PushClip(r);
            if (picture != null)
            {
                float shown = r.Width * 1.7f, high = shown * picture.Height / picture.Width;
                float offX = (r.Width - shown) * .5f, offY = (r.Height - high) * .3f;
                RectangleF source = new RectangleF(-offX / shown * picture.Width, -offY / high * picture.Height, r.Width / shown * picture.Width, r.Height / high * picture.Height);
                g.Image(picture, r, source, 1);
            }
            else g.Fill(r, Color.FromArgb(90, 94, 240, 246));
            g.Pop();
            g.Inset(r, A(Cyan, .55f), 1);
        }

        internal static Color White { get { return GlassUi.White; } }

        internal static string Cut(string line)
        {
            return (line ?? "").Replace(" Off: she asks first.", "");
        }
    }

    internal abstract class GlassSheetBody
    {
        internal GlassSheetView View;
        internal bool Live;

        internal MainframeGlass Window { get { return View == null ? null : View.Window; } }
        internal Companion Capri { get { return Window == null ? null : Window.Capri; } }

        internal abstract string Name { get; }
        internal abstract bool Wide { get; }
        internal abstract string Spine { get; }
        internal abstract string Crumb { get; }
        internal abstract string Title { get; }
        internal virtual int TickMs { get { return 0; } }
        internal virtual void Opened() { }
        internal virtual void Tick() { }
        internal virtual float SheetWidth { get { return Wide ? 940 : 440; } }
        internal virtual float SheetHeight { get { return 600; } }
        internal virtual void Closed() { }
        internal virtual bool Moving(double now) { return false; }
        internal abstract void Demo();
        internal abstract void Draw(GlassUi ui, double now);

        internal void Redraw() { if (View != null) View.Wake(); }

        internal void Post(Action action) { if (View != null) View.Post(action); else action(); }
    }

    internal sealed class GlassSheetView : IGlassScene, IDisposable
    {
        internal const float OpenMs = 260;
        internal readonly GlassSheetBody Body;
        internal readonly GlassUi Ui = new GlassUi();
        internal readonly GlassAnim Anim = new GlassAnim();
        internal MainframeGlass Window;
        internal PointF Mouse = new PointF(-1000, -1000);
        internal bool Down, Pressed, Released, Settled, Shut;
        internal float Wheel;
        internal Keys KeyDown;
        internal string Typed;
        internal Action Shutting, Waking;
        internal Action<Action> Poster;
        internal Action<Cursor> CursorWanted;
        private double opened = double.NaN;

        internal GlassSheetView(GlassSheetBody body)
        {
            Body = body;
            body.View = this;
        }

        public SizeF Size { get { return new SizeF(Body.SheetWidth, Body.SheetHeight); } }

        internal float PanelWidth { get { return Body.SheetWidth - 36; } }
        internal float PanelHeight { get { return Body.SheetHeight; } }

        internal bool Opening { get { return !double.IsNaN(opened); } }

        internal void Wake() { if (Waking != null) Waking(); }

        internal void Post(Action action)
        {
            if (Poster != null) Poster(action);
            else action();
        }

        internal void Close()
        {
            if (Shut) return;
            Shut = true;
            Body.Closed();
            if (Shutting != null) Shutting();
        }

        internal bool Key(Keys key)
        {
            if (Shut) return false;
            if ((key & Keys.KeyCode) == Keys.Escape)
            {
                Close();
                return true;
            }
            KeyDown = key;
            Ui.KeyboardUsed = true;
            Wake();
            return false;
        }

        public bool Moving(double now)
        {
            if (Shut) return false;
            return Anim.Moving(now) || Body.Moving(now) || Down || Ui.TouchGliding;
        }

        private GlassPath Panel(float k)
        {
            float w = PanelWidth, h = PanelHeight;
            if (h < 500) return GlassPath.Poly(36, 0, 36 + w - 18, 0, 36 + w, 18 * k, 36 + w, (h - 16) * k, 36 + w - 16, h * k, 36, h * k);
            return GlassPath.Poly(36, 0, 36 + w - 18, 0, 36 + w, 18 * k, 36 + w, 280 * k, 36 + w - 8, 288 * k, 36 + w - 8, (h - 16) * k, 36 + w - 24, h * k, 36, h * k);
        }

        internal GlassPath PanelShape { get { return Panel(1); } }

        internal GlassPath FrostShape
        {
            get
            {
                float w = PanelWidth, h = PanelHeight;
                if (h < 500) return GlassPath.Poly(36, 0, 36 + w - 18, 0, 36 + w, 18, 36 + w, h - 16, 36 + w - 16, h, 36, h);
                return GlassPath.Poly(36, 0, 36 + w - 18, 0, 36 + w - 8, 10, 36 + w - 8, h - 16, 36 + w - 24, h, 36, h);
            }
        }

        internal GlassPath SpinePath { get { float h = PanelHeight; return GlassPath.Poly(0, 10, 10, 0, 30, 0, 30, h, 0, h); } }
        internal static GlassPath SpineShape { get { return GlassPath.Poly(0, 10, 10, 0, 30, 0, 30, 600, 0, 600); } }

        public void Draw(GlassCanvas g, double now)
        {
            if (Shut) return;
            if (double.IsNaN(opened))
            {
                opened = Settled ? now - 5000 : now;
                Anim.Play("sheet.open", opened);
                Anim.Play("sheet.in", opened);
            }
            GlassMotionMode mode = GlassMotion.Effective;
            bool fade = mode == GlassMotionMode.Reduced;
            float t = Anim.Run("sheet.open", 0, fade ? GlassMoves.ReducedInMs : OpenMs, now);
            if (t < 0) t = 1;
            float grow = fade || t >= 1 ? 1 : GlassEase.Out.At(t);
            float w = PanelWidth, h = PanelHeight;
            GlassUi ui = Ui;
            ui.G = g;
            ui.Anim = Anim;
            ui.Now = now;
            ui.Window = Window;
            ui.Down = Down;
            ui.Pressed = Pressed;
            ui.Released = Released;
            ui.DoubleClick = false;
            ui.Wheel = Wheel;
            ui.KeyDown = KeyDown;
            ui.Typed = Typed;
            ui.WantCursor = null;
            ui.Mouse = Mouse;
            ui.Begin(g, Anim, now);
            g.Save();
            if (fade && t < 1) g.PushOpacity(t);
            g.PushClip(GlassPath.Rect(GlassSheetKit.R(0, 0, 40, h * grow)));
            g.Fill(SpinePath, Color.FromArgb(238, 90, 82));
            g.Fill(GlassPath.Rect(GlassSheetKit.R(0, 0, 30, h)), GlassSheetKit.SpineScan, GlassSheetKit.R(0, 0, 30, h));
            g.Fill(GlassSheetKit.R(9, h / 2 - 1, 12, 2), Color.FromArgb(58, 20, 24));
            DrawSpine(g);
            g.Pop();
            g.PushClip(Panel(grow));
            g.Fill(Panel(1), GlassUi.Panel);
            RectangleF all = GlassSheetKit.R(36, 0, w, h);
            g.Fill(all, GlassSheetKit.Grid1, all);
            g.Fill(all, GlassSheetKit.Grid2, all);
            g.Fill(all, GlassSheetKit.Scan, all);
            DrawHeader(ui, w);
            g.Save();
            g.Translate(54, 70);
            ui.Mouse = new PointF(Mouse.X - 54, Mouse.Y - 70);
            Body.Draw(ui, now);
            ui.End();
            g.Restore();
            ui.Mouse = Mouse;
            GlassPath border = h < 500
                ? GlassPath.Poly(36.75f, .75f, 36 + w - 18.31f, .75f, 36 + w - .75f, 18.31f, 36 + w - .75f, h - 16.31f, 36 + w - 16.31f, h - .75f, 36.75f, h - .75f)
                : GlassPath.Poly(36.75f, .75f, 36 + w - 18.31f, .75f, 36 + w - .75f, 18.31f, 36 + w - .75f, 279.69f, 36 + w - 8.75f, 287.69f, 36 + w - 8.75f, h - 16.31f, 36 + w - 24.31f, h - .75f, 36.75f, h - .75f);
            g.Stroke(border, Color.FromArgb(232, 66, 70), 1.5f);
            g.Pop();
            if (fade && t < 1) g.Pop();
            g.Restore();
            Pressed = Released = false;
            Wheel = 0;
            KeyDown = Keys.None;
            Typed = null;
            if (CursorWanted != null) CursorWanted(ui.WantCursor);
        }

        private void DrawSpine(GlassCanvas g)
        {
            string text = Body.Spine;
            float length = GlassSheetKit.Width(g, text, GlassSheetKit.SpineText);
            float cx = 15, cy = PanelHeight - 16 - length / 2;
            g.Save();
            g.RotateAt(-90, cx, cy);
            GlassSheetKit.Left(g, text, GlassSheetKit.SpineText, Color.FromArgb(42, 16, 21), cx - length / 2, cy - GlassSheetKit.SpineText.Line / 2);
            g.Restore();
        }

        private void DrawHeader(GlassUi ui, float w)
        {
            GlassCanvas g = ui.G;
            GlassSheetKit.Left(g, Body.Crumb, GlassSheetKit.Crumb, GlassSheetKit.Dim, 54, 15.8f);
            GlassSheetKit.Left(g, Body.Title, GlassSheetKit.Heading, GlassSheetKit.Val, 54, 30);
            RectangleF shut = GlassSheetKit.R(54 + (w - 44) - 30, 22, 30, 30);
            if (ui.Button("sheet." + Body.Name + ".close", shut, "", GlassButton.KGhost)) Close();
            GlassIcons.Plain(g, "close", GlassSheetKit.R(shut.X + 9, shut.Y + 9, 12, 12), GlassSheetKit.Val);
            g.Fill(GlassSheetKit.R(54, 58, w - 44, 1), Color.FromArgb(191, 232, 66, 70));
        }

        internal bool Dragging(PointF p)
        {
            if (p.X < 30) return true;
            float w = PanelWidth;
            RectangleF shut = GlassSheetKit.R(54 + (w - 44) - 30, 22, 30, 30);
            return p.Y < 58 && p.X >= 36 && !shut.Contains(p);
        }

        public void Dispose() { }

        internal static GlassSheetBody Make(string name)
        {
            switch ((name ?? "").ToLowerInvariant())
            {
                case "resources": return new GlassResourcesSheet();
                case "spend": return new GlassSpendSheet();
                case "remote": return new GlassRemoteSheet();
                case "security": return new GlassSecuritySheet();
                case "discord": return new GlassDiscordSheet();
                case "layers": return new GlassLayersSheet();
                case "helpers": return new GlassHelpersSheet();
                case "errors": return new GlassErrorLogSheet();
            }
            return null;
        }

        internal static GlassSheetView Sample(string name)
        {
            GlassSheetBody body = Make(name);
            if (body == null) return null;
            GlassSheetView view = new GlassSheetView(body);
            view.Settled = true;
            body.Demo();
            return view;
        }
    }

    internal sealed partial class GlassSheet : GlassWindow, IGlassScene
    {
        internal static readonly Color Frost = Color.FromArgb(60, 52, 30, 36);
        private static readonly Dictionary<string, GlassSheet> sheets = new Dictionary<string, GlassSheet>();
        private readonly GlassSheetView view;
        private readonly System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer();
        private readonly string name;

        private GlassSheet(GlassSheetView view, string name) : base(view)
        {
            this.view = view;
            this.name = name;
            Text = "Capri " + view.Body.Title.ToLowerInvariant();
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            Shape(view.SpinePath, view.PanelShape);
            Backdrop(view.FrostShape, GlassLook.Map(Frost));
            view.Waking = delegate { Redraw(); };
            view.Shutting = delegate { if (!IsDisposed) Close(); };
            view.Poster = delegate(Action action)
            {
                if (IsDisposed || !IsHandleCreated) return;
                try { BeginInvoke(action); }
                catch (InvalidOperationException) { }
            };
            view.CursorWanted = delegate(Cursor wanted) { Cursor = wanted ?? Cursors.Default; };
            if (view.Body.TickMs > 0)
            {
                clock.Interval = view.Body.TickMs;
                clock.Tick += delegate { view.Body.Tick(); Redraw(); };
            }
        }

        SizeF IGlassScene.Size { get { return view.Size; } }

        void IGlassScene.Draw(GlassCanvas g, double now) { view.Draw(g, now); }

        bool IGlassScene.Moving(double now) { return view.Moving(now); }

        internal static bool Known(string name)
        {
            return GlassSheetView.Make(name) != null;
        }

        internal static string Spine(string name)
        {
            GlassSheetBody body = GlassSheetView.Make(name);
            return body == null ? null : body.Spine;
        }

        internal static bool IsOpen(string name)
        {
            GlassSheet found;
            return name != null && sheets.TryGetValue(name.ToLowerInvariant(), out found) && !found.IsDisposed && found.Visible;
        }

        internal static void Open(MainframeGlass from, string name)
        {
            string key = (name ?? "").ToLowerInvariant();
            GlassSheet there;
            if (sheets.TryGetValue(key, out there) && !there.IsDisposed)
            {
                if (key == "resources" || key == "spend") { there.Close(); return; }
                there.Place(from);
                there.Activate();
                return;
            }
            if (key == "discord" && !DiscordCompanion.Included) return;
            GlassSheetBody body = GlassSheetView.Make(key);
            if (body == null) return;
            if (key == "resources") Shut("spend");
            if (key == "spend") Shut("resources");
            body.Live = true;
            GlassSheetView made = new GlassSheetView(body);
            made.Window = from;
            GlassSheet sheet = new GlassSheet(made, key);
            sheets[key] = sheet;
            sheet.Place(from);
            Form owner = ((object)from) as Form;
            if (owner != null) sheet.Show(owner);
            else sheet.Show();
            body.Opened();
            if (body.TickMs > 0) sheet.clock.Start();
        }

        private static void Shut(string key)
        {
            GlassSheet other;
            if (sheets.TryGetValue(key, out other) && !other.IsDisposed) other.Close();
        }

        private void Place(MainframeGlass from)
        {
            Form owner = ((object)from) as Form;
            Rectangle area = owner != null ? Screen.FromControl(owner).WorkingArea : Screen.PrimaryScreen.WorkingArea;
            int x, y;
            if (owner != null && owner.WindowState != FormWindowState.Minimized)
            {
                x = owner.Left + (owner.Width - Width) / 2;
                y = owner.Bottom;
                if (y + Height > area.Bottom) y = owner.Top - Height >= area.Top ? owner.Top - Height : area.Bottom - Height;
            }
            else
            {
                x = area.Left + (area.Width - Width) / 2;
                y = area.Top + (area.Height - Height) / 2;
            }
            Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, x)), Math.Max(area.Top, y));
        }

        protected override int HitTest(PointF point) { return view.Dragging(point) ? 2 : 1; }

        protected override GlassUi TouchUi { get { return view.Ui; } }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            view.Mouse = ToScene(e.Location);
            Redraw();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            view.Mouse = ToScene(e.Location);
            view.Down = true;
            view.Pressed = true;
            Redraw();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            view.Mouse = ToScene(e.Location);
            view.Down = false;
            view.Released = true;
            Redraw();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            view.Mouse = new PointF(-1000, -1000);
            Redraw();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            view.Wheel += e.Delta / 120f;
            Redraw();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (view.Key(e.KeyData)) e.Handled = true;
            else base.OnKeyDown(e);
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (char.IsControl(e.KeyChar)) return;
            view.Typed = (view.Typed ?? "") + e.KeyChar;
            Redraw();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys code = keyData & Keys.KeyCode;
            if (code == Keys.Tab || code == Keys.Left || code == Keys.Right || code == Keys.Up || code == Keys.Down)
            {
                view.Key(keyData);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            clock.Stop();
            view.Close();
            GlassSheet kept;
            if (sheets.TryGetValue(name, out kept) && kept == this) sheets.Remove(name);
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) clock.Dispose();
            base.Dispose(disposing);
        }

        internal static IGlassScene Shot(string name)
        {
            if (name == null || !name.StartsWith("sheet-", StringComparison.OrdinalIgnoreCase)) return null;
            return GlassSheetView.Sample(name.Substring(6));
        }
    }

    internal sealed class GlassUseRow
    {
        internal string Name = "", Sub = "", Cpu = "", Ram = "", Gpu = "", Vram = "", Icon, Off;
    }

    internal sealed class GlassUseModel
    {
        internal readonly string[] Her = { "-", "-", "-" };
        internal readonly string[] All = { "-", "-", "-" };
        internal readonly float[] Ours = new float[3];
        internal readonly float[] Theirs = new float[3];
        internal string GpuName;
        internal string[] CapriTotal = { "-", "-", "-", "-" };
        internal string[] OthersTotal = { "-", "-", "-", "-" };
        internal readonly List<GlassUseRow> Mine = new List<GlassUseRow>();
        internal readonly List<GlassUseRow> Others = new List<GlassUseRow>();
        internal string SummaryCpu, SummaryRam, SummaryMost;

        internal static string Pct(double value)
        {
            if (value < 0) return "-";
            if (value == 0) return "0%";
            if (value < .05) return "<0.1%";
            if (value < 10) return value.ToString("0.0", CultureInfo.InvariantCulture) + "%";
            return Math.Round(Math.Min(100, value)).ToString(CultureInfo.InvariantCulture) + "%";
        }

        private static string Totals(UseRow row, int at)
        {
            if (at == 0) return Pct(row.Cpu);
            if (at == 1) return UseView.Bytes(row.Ram);
            if (at == 2) return row.Gpu >= 0 ? Pct(row.Gpu) : "-";
            return row.Vram > 0 ? UseView.Bytes(row.Vram) : row.Vram == 0 ? "0 MB" : "-";
        }

        private static string Sub(UseRow row)
        {
            if (row.Name == "Capri") return "the app";
            for (int i = 0; i + 1 < SystemUse.Parts.Length; i += 2)
                if (SystemUse.Parts[i + 1] == row.Name) return SystemUse.Parts[i].Replace(".exe", "");
            return row.Count + (row.Count == 1 ? " process" : " processes");
        }

        private static string IconOf(UseRow row)
        {
            if (row.Name == "Capri") return "face";
            if (row.Name == "Her brain") return "brain";
            if (row.Name == "HD voice") return "wave";
            return "spark";
        }

        private static GlassUseRow Row(UseRow row, bool mine)
        {
            GlassUseRow shown = new GlassUseRow();
            shown.Name = row.Name;
            shown.Sub = Sub(row);
            shown.Cpu = Pct(row.Cpu);
            shown.Ram = UseView.Bytes(row.Ram);
            shown.Gpu = row.Gpu >= 0 ? Pct(row.Gpu) : "-";
            shown.Vram = row.Vram > 0 ? UseView.Bytes(row.Vram) : row.Vram == 0 ? "0 MB" : "-";
            shown.Icon = mine ? IconOf(row) : null;
            return shown;
        }

        internal static string Shorter(string gpu)
        {
            return (gpu ?? "").Replace("NVIDIA GeForce ", "").Replace("AMD Radeon ", "Radeon ").Replace("(R)", "").Replace("(TM)", "");
        }

        internal static GlassUseModel Of(UseView view, string gpuName, long vram, string stoppedBrain = null)
        {
            GlassUseModel m = new GlassUseModel();
            long vramTotal = view.VramTotal > 0 ? view.VramTotal : Math.Max(0, vram);
            string gpu = view.GpuName ?? gpuName;
            m.GpuName = string.IsNullOrEmpty(gpu) ? null : Shorter(gpu);
            double ours = view.CapriCpu;
            m.Ours[0] = (float)ours;
            m.Theirs[0] = (float)Math.Max(0, view.Cpu - ours);
            m.Her[0] = Pct(ours);
            m.All[0] = view.Cpu < 0 ? "-" : Pct(view.Cpu) + " IN USE";
            double total = view.RamTotal > 0 ? view.RamTotal : 1;
            double capriRam = 100.0 * view.CapriTotal.Ram / total;
            m.Ours[1] = (float)capriRam;
            m.Theirs[1] = (float)Math.Max(0, 100.0 * view.RamUsed / total - capriRam);
            m.Her[1] = UseView.Bytes(view.CapriTotal.Ram);
            m.All[1] = view.RamTotal > 0 ? UseView.Of(view.RamUsed, view.RamTotal).ToUpperInvariant() : "-";
            if (view.Gpu >= 0)
            {
                double capriGpu = Math.Min(view.Gpu, Math.Max(0, view.CapriTotal.Gpu));
                m.Ours[2] = (float)capriGpu;
                m.Theirs[2] = (float)(view.Gpu - capriGpu);
                m.Her[2] = Pct(capriGpu);
                m.All[2] = Pct(view.Gpu) + " IN USE" + (view.VramUsed >= 0 && vramTotal > 0 ? " · " + UseView.Of(view.VramUsed, vramTotal).ToUpperInvariant() : "");
            }
            else m.All[2] = "NO GPU DATA";
            for (int i = 0; i < 4; i++)
            {
                m.CapriTotal[i] = Totals(view.CapriTotal, i);
                m.OthersTotal[i] = Totals(view.OthersTotal, i);
            }
            foreach (UseRow row in view.Capri) m.Mine.Add(Row(row, true));
            if (stoppedBrain != null && !m.Mine.Exists(delegate(GlassUseRow r) { return r.Icon == "brain"; }))
                m.Mine.Add(new GlassUseRow { Name = "Brain", Sub = "llama-server", Icon = "brain", Off = stoppedBrain });
            foreach (UseRow row in view.Others) m.Others.Add(Row(row, false));
            if (view.RamTotal > 0)
            {
                m.SummaryCpu = Pct(ours);
                m.SummaryRam = Pct(100.0 * view.CapriTotal.Ram / view.RamTotal);
                m.SummaryMost = view.Others.Count > 0 ? view.Others[0].Name : null;
            }
            return m;
        }

        internal static GlassUseModel Sample()
        {
            GlassUseModel m = new GlassUseModel();
            m.GpuName = "RTX 4070";
            m.Her[0] = "1.6%"; m.All[0] = "23% IN USE"; m.Ours[0] = 1.6f; m.Theirs[0] = 21.4f;
            m.Her[1] = "500 MB"; m.All[1] = "9.3 OF 16 GB"; m.Ours[1] = 3.1f; m.Theirs[1] = 55;
            m.Her[2] = "2%"; m.All[2] = "11% IN USE"; m.Ours[2] = 2; m.Theirs[2] = 9;
            m.CapriTotal = new[] { "1.6%", "500 MB", "2%", "1.2 GB" };
            m.OthersTotal = new[] { "21%", "8.8 GB", "9%", "2.6 GB" };
            m.Mine.Add(new GlassUseRow { Name = "Capri", Sub = "the app", Cpu = "1.1%", Ram = "310 MB", Gpu = "0%", Vram = "0 MB", Icon = "face" });
            m.Mine.Add(new GlassUseRow { Name = "Her brain", Sub = "llama-server", Cpu = "0.5%", Ram = "190 MB", Gpu = "2%", Vram = "1.2 GB", Icon = "brain" });
            m.Others.Add(new GlassUseRow { Name = "Chrome", Sub = "23 processes", Cpu = "6.2%", Ram = "2.4 GB", Gpu = "3%", Vram = "310 MB" });
            m.Others.Add(new GlassUseRow { Name = "Roblox Studio", Sub = "1 process", Cpu = "4.0%", Ram = "1.8 GB", Gpu = "5%", Vram = "1.1 GB" });
            m.Others.Add(new GlassUseRow { Name = "Discord", Sub = "6 processes", Cpu = "2.1%", Ram = "640 MB", Gpu = "1%", Vram = "120 MB" });
            m.Others.Add(new GlassUseRow { Name = "OBS Studio", Sub = "1 process", Cpu = "1.9%", Ram = "380 MB", Gpu = "3%", Vram = "220 MB" });
            m.Others.Add(new GlassUseRow { Name = "Steam", Sub = "4 processes", Cpu = "0.8%", Ram = "410 MB", Gpu = "0%", Vram = "60 MB" });
            m.Others.Add(new GlassUseRow { Name = "Spotify", Sub = "5 processes", Cpu = "0.6%", Ram = "300 MB", Gpu = "0%", Vram = "40 MB" });
            m.SummaryCpu = "1.6%"; m.SummaryRam = "3%"; m.SummaryMost = "Chrome";
            return m;
        }

        internal string Summary
        {
            get
            {
                if (SummaryCpu == null) return "";
                return "Capri uses " + SummaryCpu + " of your CPU and " + SummaryRam + " of your RAM." + (SummaryMost == null ? "" : " Using the most: " + SummaryMost + ".");
            }
        }
    }

    internal sealed class GlassResourcesSheet : GlassSheetBody
    {
        private static readonly string[] Meters = { "CPU", "RAM", "GPU" };
        private static readonly float[] Columns = { 179, 246, 313, 380 };
        private static readonly string[] Heads = { "CPU", "RAM", "GPU", "VRAM" };
        private readonly SystemUse use = new SystemUse();
        private GlassUseModel model = new GlassUseModel();
        private long vram = -1;
        private string gpuName;
        private int sampling;
        private bool first = true;

        internal override string Name { get { return "resources"; } }
        internal override bool Wide { get { return true; } }
        internal override string Spine { get { return "RESOURCES"; } }
        internal override string Crumb { get { return "HOME › ID CARD › USING"; } }
        internal override string Title { get { return "RESOURCES"; } }
        internal override int TickMs { get { return 2000; } }
        internal GlassUseModel Model { get { return model; } }

        internal override void Demo() { model = GlassUseModel.Sample(); }

        internal override void Opened() { Sample(); }

        internal override void Tick() { Sample(); }

        internal void Show(UseView view)
        {
            string stopped = Capri != null && Capri.LocalBrainStopped ? Capri.BrainStoppedNote : null;
            model = GlassUseModel.Of(view, gpuName, vram, stopped);
            Redraw();
        }

        private void Sample()
        {
            if (!Live || Capri == null) return;
            if (Interlocked.CompareExchange(ref sampling, 1, 0) != 0) return;
            int brain = Capri.BrainServerId;
            bool start = first;
            first = false;
            ThreadPool.QueueUserWorkItem(delegate
            {
                UseView view = null;
                try
                {
                    if (vram < 0) { Machine found = Machine.Read(); gpuName = found.Gpu; vram = found.Vram; }
                    view = use.Sample(brain, true);
                    if (start) { Thread.Sleep(700); view = use.Sample(brain, true); }
                }
                catch (Exception error) { Brain.Log("resources", -1, error.GetType().Name + ": " + error.Message); }
                finally { Interlocked.Exchange(ref sampling, 0); }
                if (view != null) Post(delegate { if (View != null && !View.Shut) Show(view); });
            });
        }

        private static void Meter(GlassCanvas g, float t, string label, string her, string all, float ours, float theirs)
        {
            GlassSheetKit.Left(g, label, GlassSheetKit.Label, GlassSheetKit.Lbl, 0, t + 3);
            float x = GlassSheetKit.Width(g, label, GlassSheetKit.Label) + 8;
            GlassSheetKit.Left(g, her, GlassSheetKit.Hv, GlassSheetKit.Cyan, x, t);
            x += GlassSheetKit.Width(g, her, GlassSheetKit.Hv) + 8;
            GlassSheetKit.Left(g, "CAPRI", GlassSheetKit.Hl, GlassSheetKit.A(GlassSheetKit.Cyan, .8f), x, t + 5);
            GlassSheetKit.Right(g, all, GlassSheetKit.Mt, GlassSheetKit.Val, 392, t + 2);
            RectangleF bar = GlassSheetKit.R(0, t + 23, 392, 8);
            g.Fill(bar, Color.FromArgb(15, 255, 255, 255));
            g.Fill(bar, GlassSheetKit.Ticks, bar);
            float c = Math.Max(0, Math.Min(100, ours)) / 100 * 392;
            float o = Math.Max(0, Math.Min(100 - Math.Max(0, Math.Min(100, ours)), theirs)) / 100 * 392;
            if (c > 0)
            {
                GlassPath glow = GlassPath.Rect(GlassSheetKit.R(0, bar.Y, c, 8));
                g.Blur(glow, GlassSheetKit.A(GlassSheetKit.Cyan, .75f), 4);
                g.Fill(GlassSheetKit.R(0, bar.Y, c, 8), GlassSheetKit.Cyan);
            }
            if (o > 0) g.Fill(GlassSheetKit.R(c, bar.Y, o, 8), Color.FromArgb(232, 66, 63));
        }

        private static void Values(GlassCanvas g, float y, string[] values, Color colour)
        {
            for (int i = 0; i < 4; i++) GlassSheetKit.Right(g, values[i], GlassSheetKit.Pv, colour, Columns[i] + 58, y);
        }

        private static void Face(GlassCanvas g, string icon, RectangleF box)
        {
            if (icon == "face") { GlassSheetKit.FaceAt(g, box); return; }
            GlassHue hue = icon == "brain" ? GlassHue.Pink : GlassHue.Cyan;
            Color rim = icon == "brain" ? Color.FromArgb(140, 255, 79, 156) : Color.FromArgb(140, 94, 240, 246);
            GlassSheetKit.Hatched(g, box, rim);
            GlassIcons.Fill(g, icon, GlassSheetKit.R(box.X + 4.5f, box.Y + 4.5f, 15, 15), hue);
        }

        private static float Rows(GlassUi ui, GlassCanvas g, float y, List<GlassUseRow> rows, int most, bool mine)
        {
            for (int i = 0; i < rows.Count && i < most; i++)
            {
                GlassUseRow row = rows[i];
                RectangleF hit = GlassSheetKit.R(0, y, 438, 30);
                if (ui.Over(hit)) g.Fill(hit, Color.FromArgb(15, 255, 95, 88));
                float x = 0;
                if (row.Icon != null)
                {
                    Face(g, row.Icon, GlassSheetKit.R(0, y + 3, 24, 24));
                    x = 33;
                }
                GlassSheetKit.Left(g, row.Name, GlassSheetKit.Pn, GlassSheetKit.Ink, x, y + 8);
                float at = x + GlassSheetKit.Width(g, row.Name, GlassSheetKit.Pn) + 9;
                float subRight = row.Off != null ? 192 : 188;
                GlassSheetKit.Wrap(g, row.Sub, GlassSheetKit.Ps, GlassSheetKit.Dim, at, y + 9.5f, Math.Max(20, subRight - at), 1);
                if (row.Off != null) GlassSheetKit.Right(g, row.Off, GlassSheetKit.PvOff, GlassSheetKit.Dim, 438, y + 9.3f);
                else Values(g, y + 8.8f, new[] { row.Cpu, row.Ram, row.Gpu, row.Vram }, mine ? GlassSheetKit.Cyan : GlassSheetKit.Val);
                GlassSheetKit.RowLine(g, y + 30, 438, .14f);
                y += 31;
            }
            return y;
        }

        internal override void Draw(GlassUi ui, double now)
        {
            GlassCanvas g = ui.G;
            GlassUseModel m = model;
            ui.BeginRise("sheet.in", 0, 1, 18);
            GlassSheetKit.Left(g, "What's using your PC right now", GlassSheetKit.Sub, GlassSheetKit.Ink, 0, 0);
            for (int i = 0; i < 3; i++) Meter(g, 28.2f + 43 * i, Meters[i], m.Her[i], m.All[i], m.Ours[i], m.Theirs[i]);
            List<KeyValuePair<string, Color>> note = GlassSheetKit.Parts("Cyan is Capri, red is everything else", GlassSheetKit.Dim);
            if (m.GpuName != null) { note.Add(new KeyValuePair<string, Color>(" · ", GlassSheetKit.Dim)); note.Add(new KeyValuePair<string, Color>(m.GpuName, GlassSheetKit.Cyan)); }
            GlassSheetKit.Flow(g, GlassSheetKit.Note, 0, 157.2f, 392, note);
            ui.EndRise();
            ui.BeginRise("sheet.in", 1, 1, 18);
            RectangleF row = GlassSheetKit.R(0, 187.3f, 392, 35);
            GlassSheetKit.Left(g, "Brain VRAM", GlassSheetKit.RowLabel, GlassSheetKit.Ink, 0, row.Y + 9.5f);
            GlassSheetKit.RowLine(g, row.Y + 34, 392, .16f);
            int at = 0;
            if (Capri != null) at = Math.Max(0, Array.IndexOf(Brain.GpuLimits, Capri.GpuLimit));
            string[] names = Brain.GpuLimitNames;
            int step = ui.Picker("sheet.res.vram", GlassSheetKit.R(240, row.Y + 5, 152, 24), names[Math.Min(at, names.Length - 1)]);
            if (step != 0 && Live && Capri != null)
            {
                at = (at + names.Length + step) % names.Length;
                Capri.SetGpuLimit(Brain.GpuLimits[at]);
            }
            GlassSheetKit.Wrap(g, "The rest of her brain runs in RAM: slower replies, more room for your games.", GlassSheetKit.Note, GlassSheetKit.Dim, 0, 230.3f, 392, 2);
            ui.EndRise();
            ui.BeginRise("sheet.in", 2, 1, 18);
            RectangleF mini = GlassSheetKit.R(0, 458.6f, 392, 53.4f);
            g.Fill(GlassPath.CutTopLeft(mini, 10), GlassSheetKit.Cell, mini);
            g.Fill(GlassPath.RimTopLeft(mini, 10, 1), Color.FromArgb(140, 255, 95, 88));
            string words = m.Summary;
            if (words.Length > 0)
            {
                List<KeyValuePair<string, Color>> summary = GlassSheetKit.Parts("Capri uses ", GlassSheetKit.Ink, m.SummaryCpu, GlassSheetKit.Cyan, " of your CPU and ", GlassSheetKit.Ink, m.SummaryRam, GlassSheetKit.Cyan, " of your RAM.", GlassSheetKit.Ink);
                if (m.SummaryMost != null)
                {
                    summary.Add(new KeyValuePair<string, Color>(" Using the most: ", GlassSheetKit.Ink));
                    summary.Add(new KeyValuePair<string, Color>(m.SummaryMost, Color.FromArgb(255, 194, 190)));
                    summary.Add(new KeyValuePair<string, Color>(".", GlassSheetKit.Ink));
                }
                GlassSheetKit.Flow(g, GlassSheetKit.Sub, 14, 468.6f, 366, summary);
            }
            ui.EndRise();

            g.Save();
            g.Translate(422, 0);
            ui.Mouse = new PointF(ui.Mouse.X - 422, ui.Mouse.Y);
            ui.BeginRise("sheet.in", 3, 1, 18);
            for (int i = 0; i < 4; i++) GlassSheetKit.Right(g, Heads[i], GlassSheetKit.PvHead, GlassSheetKit.Lbl, Columns[i] + 58, 4.3f);
            GlassSheetKit.Band(g, 18, 438, "CAPRI", "[" + m.Mine.Count + "]");
            Values(g, 25.8f, m.CapriTotal, GlassSheetKit.Cyan);
            float y = Rows(ui, g, 47, m.Mine, 5, true);
            ui.EndRise();
            ui.BeginRise("sheet.in", 4, 1, 18);
            y += 14;
            GlassSheetKit.Band(g, y, 438, "OTHER PROGRAMS", "[" + m.Others.Count + "]");
            Values(g, y + 7.8f, m.OthersTotal, GlassSheetKit.Val);
            Rows(ui, g, y + 29, m.Others, 6, false);
            ui.EndRise();
            ui.Mouse = new PointF(ui.Mouse.X + 422, ui.Mouse.Y);
            g.Restore();
        }
    }

    internal sealed class GlassSpendModel
    {
        internal string Today = "$0.00", Month = "$0.00", Total = "nothing yet this month", Small = "", Highlight;
        internal readonly List<string[]> Rows = new List<string[]>();

        internal static GlassSpendModel Of(List<SpendRow> todays, List<SpendRow> months, string main, string small)
        {
            GlassSpendModel m = new GlassSpendModel();
            m.Today = Spend.Money(Spend.Total(todays));
            m.Month = Spend.Money(Spend.Total(months));
            int asks = 0;
            long tokens = 0;
            foreach (SpendRow row in months) { asks += row.Asks; tokens += row.Tokens; }
            m.Total = months.Count == 0 ? "nothing yet this month" : asks + (asks == 1 ? " ask · " : " asks · ") + Spend.Tokens(tokens) + " tokens";
            foreach (SpendRow row in months)
            {
                string cost = Mainframe.SpendRowCost(row);
                m.Rows.Add(new[] { Mainframe.SpendRowName(row), row.Asks.ToString(CultureInfo.InvariantCulture), Spend.Tokens(row.Tokens), cost == "free" ? "FREE" : cost });
            }
            m.Small = Mainframe.SmallJobsWords(main, small);
            m.Highlight = small;
            return m;
        }

        internal static GlassSpendModel Sample()
        {
            GlassSpendModel m = new GlassSpendModel();
            m.Today = "$0.00";
            m.Month = "$3.84";
            m.Total = "412 asks · 1.92M tokens";
            m.Rows.Add(new[] { "Claude Sonnet", "128", "820K", "$2.91" });
            m.Rows.Add(new[] { "Claude Haiku", "241", "940K", "$0.93" });
            m.Rows.Add(new[] { "Built-in", "43", "160K", "FREE" });
            m.Small = "Comments and glances go to Claude Haiku, the cheaper model on your key.";
            m.Highlight = "Claude Haiku";
            return m;
        }
    }

    internal sealed class GlassSpendSheet : GlassSheetBody
    {
        private static readonly float[] Columns = { 168, 235, 302 };
        private GlassSpendModel model = new GlassSpendModel();
        private Action changed;

        internal override string Name { get { return "spend"; } }
        internal override bool Wide { get { return false; } }
        internal override string Spine { get { return "SPEND"; } }
        internal override string Crumb { get { return "SET ONCE › SPEND"; } }
        internal override string Title { get { return "SPEND"; } }
        internal GlassSpendModel Model { get { return model; } }

        internal override void Demo() { model = GlassSpendModel.Sample(); }

        internal void Show(List<SpendRow> todays, List<SpendRow> months, string main, string small)
        {
            model = GlassSpendModel.Of(todays, months, main, small);
            Redraw();
        }

        private void Refresh()
        {
            if (!Live || Capri == null) return;
            Show(Spend.Today(), Spend.Month(), Capri.BrainModelShown, Capri.SmallJobs);
        }

        internal override void Opened()
        {
            Refresh();
            changed = delegate { Post(delegate { if (View != null && !View.Shut) Refresh(); }); };
            Spend.Changed += changed;
        }

        internal override void Closed()
        {
            if (changed != null) Spend.Changed -= changed;
            changed = null;
        }

        internal override void Draw(GlassUi ui, double now)
        {
            GlassCanvas g = ui.G;
            GlassSpendModel m = model;
            ui.BeginRise("sheet.in", 0, 1, 18);
            GlassSheetKit.Left(g, "What her brain cost on your API keys", GlassSheetKit.Sub, GlassSheetKit.Ink, 0, 0);
            string[] labels = { "TODAY", "THIS MONTH" };
            string[] amounts = { m.Today, m.Month };
            for (int i = 0; i < 2; i++)
            {
                RectangleF card = GlassSheetKit.R(186 * i, 30.2f, 174, 87);
                ui.Card(card);
                GlassSheetKit.Left(g, labels[i], GlassSheetKit.Label, GlassSheetKit.Lbl, card.X + 14, card.Y + 17);
                GlassSheetKit.Left(g, amounts[i], GlassSheetKit.Big, GlassSheetKit.Cyan, card.X + 14, card.Y + 39);
            }
            ui.EndRise();
            ui.BeginRise("sheet.in", 1, 1, 18);
            GlassSheetKit.Band(g, 133.2f, 360, "MODELS", "[" + m.Rows.Count + "]");
            GlassSheetKit.Right(g, m.Total, GlassSheetKit.Note, GlassSheetKit.Dim, 360, 139.1f);
            string[] heads = { "ASKS", "TOKENS", "COST" };
            for (int i = 0; i < 3; i++) GlassSheetKit.Right(g, heads[i], GlassSheetKit.PvHead, GlassSheetKit.Lbl, Columns[i] + 58, 168.4f);
            float y = 184.2f;
            for (int i = 0; i < m.Rows.Count && i < 6; i++)
            {
                string[] row = m.Rows[i];
                GlassSheetKit.Wrap(g, row[0], GlassSheetKit.Pn, GlassSheetKit.Ink, 0, y + 8, 160, 1);
                for (int c = 0; c < 3; c++) GlassSheetKit.Right(g, row[c + 1], GlassSheetKit.Pv, c == 2 ? GlassSheetKit.Cyan : GlassSheetKit.Val, Columns[c] + 58, y + 8.7f);
                GlassSheetKit.RowLine(g, y + 30, 360, .14f);
                y += 31;
            }
            ui.EndRise();
            ui.BeginRise("sheet.in", 2, 1, 18);
            y += 16;
            GlassSheetKit.Band(g, y, 360, "SMALL JOBS", null);
            List<KeyValuePair<string, Color>> small = new List<KeyValuePair<string, Color>>();
            int found = string.IsNullOrEmpty(m.Highlight) ? -1 : m.Small.IndexOf(m.Highlight, StringComparison.Ordinal);
            if (found < 0) small.Add(new KeyValuePair<string, Color>(m.Small, GlassSheetKit.Dim));
            else
            {
                small.Add(new KeyValuePair<string, Color>(m.Small.Substring(0, found), GlassSheetKit.Dim));
                small.Add(new KeyValuePair<string, Color>(m.Highlight, GlassSheetKit.Cyan));
                small.Add(new KeyValuePair<string, Color>(m.Small.Substring(found + m.Highlight.Length), GlassSheetKit.Dim));
            }
            GlassSheetKit.Flow(g, GlassSheetKit.Note, 0, y + 38, 360, small);
            ui.EndRise();
            GlassSheetKit.Wrap(g, "List prices from each provider. Free tiers, credits and discounts aren't taken off.", GlassSheetKit.Note, GlassSheetKit.Dim, 0, 479.8f, 360, 2);
        }
    }

    internal sealed class GlassRemoteSheet : GlassSheetBody
    {
        private RemoteView view = new RemoteView();
        private readonly GlassArm arm = new GlassArm();
        private RemoteQr code;
        private string codeUrl, revealed, lastQr, woke, host = "", saved, expiresFor;
        private DateTime expires = DateTime.MaxValue;
        private bool streaming, wakeBusy;
        private Color wokeTone = GlassSheetKit.Cyan;

        internal override string Name { get { return "remote"; } }
        internal override bool Wide { get { return false; } }
        internal override string Spine { get { return "REMOTE"; } }
        internal override string Crumb { get { return "CALLS › PHONE"; } }
        internal override string Title { get { return "REMOTE"; } }
        internal override int TickMs { get { return 1000; } }
        internal RemoteView ViewShown { get { return view; } }
        internal GlassArm Arm { get { return arm; } }

        internal override void Demo()
        {
            RemoteView demo = new RemoteView();
            demo.On = true;
            demo.Ready = true;
            demo.Status = "online";
            demo.Qr = "https://capri-remote.example/pair/demo-0123456789abcdef";
            demo.QrSeconds = 600;
            RemoteDevice a = new RemoteDevice();
            a.Id = "a"; a.Name = "Pixel 8"; a.Added = new DateTime(2026, 11, 3);
            RemoteDevice b = new RemoteDevice();
            b.Id = "b"; b.Name = "iPhone 15"; b.Added = new DateTime(2026, 11, 21); b.From = "Pixel 8"; b.Parent = "a";
            demo.Phones.Add(a);
            demo.Phones.Add(b);
            Show(demo);
            expires = new DateTime(2026, 12, 2, 14, 5, 0);
        }

        internal override void Opened() { Refresh(); }

        internal override void Tick()
        {
            if (!Live) return;
            if (streaming != Computer.Streaming) { Show(view); return; }
            if ((view.Qr != null || view.LinkFor != null) && DateTime.Now >= expires) Refresh();
            else if (Capri != null) Show(Capri.RemoteView());
        }

        private void Refresh()
        {
            if (Capri != null) Show(Capri.RemoteView());
        }

        internal void Show(RemoteView shown)
        {
            view = shown ?? new RemoteView();
            if (streaming != Computer.Streaming || lastQr != view.Qr) revealed = null;
            streaming = Computer.Streaming;
            lastQr = view.Qr;
            bool asking = view.Ask != null, showing = !asking && view.Qr != null, linking = !asking && !showing && view.LinkFor != null;
            if (showing)
            {
                if (codeUrl != view.Qr) { codeUrl = view.Qr; code = RemoteQr.Encode(view.Qr); }
            }
            else { codeUrl = null; code = null; }
            string key = showing ? view.Qr : linking ? "link:" + view.LinkFor : null;
            if (key == null) { expires = DateTime.MaxValue; expiresFor = null; }
            else if (key != expiresFor)
            {
                expiresFor = key;
                expires = DateTime.Now.AddSeconds(view.QrSeconds);
            }
            Redraw();
        }

        internal static string StatusLine(RemoteView v, out Color tone)
        {
            tone = GlassSheetKit.Dim;
            switch (v.Status)
            {
                case "online":
                    tone = GlassSheetKit.Cyan;
                    int count = v.Online.Count;
                    return "ONLINE · " + (count == 0 ? "NO PHONES CONNECTED" : count + (count == 1 ? " PHONE CONNECTED" : " PHONES CONNECTED"));
                case "connecting": return "CONNECTING";
                case "retrying":
                    tone = GlassSheetKit.Red;
                    return "CAN'T REACH THE RELAY · RETRYING";
                case "replaced":
                    tone = GlassSheetKit.Red;
                    return "ANOTHER CAPRI TOOK OVER · TURN OFF AND ON";
                case "bad-host":
                    tone = GlassSheetKit.Red;
                    return "BAD RELAY HOST";
                default: return "OFF";
            }
        }

        internal static string Added(RemoteDevice phone, bool online)
        {
            string words = online ? "CONNECTED" : "ADDED " + phone.Added.ToLocalTime().ToString("d MMM", CultureInfo.CurrentCulture).ToUpperInvariant();
            if (phone.From != null || phone.Parent != null) words += " · BY LINK";
            return words;
        }

        internal bool Revoke(string id, int now)
        {
            if (!arm.Press(id, now)) return false;
            if (Live && Capri != null) Capri.RemoteRevoke(id);
            return true;
        }

        internal bool RemoveAll(int now)
        {
            if (!arm.Press("*", now)) return false;
            if (Live && Capri != null) Capri.RemoteRemoveAll();
            return true;
        }

        private void Wake()
        {
            if (!Live || wakeBusy) return;
            wakeBusy = true;
            woke = "Checking her network cards";
            wokeTone = GlassSheetKit.Cyan;
            ThreadPool.QueueUserWorkItem(delegate
            {
                RemoteWake.Forget();
                List<RemoteWake.Card> cards = RemoteWake.Cards();
                if (cards.Count > 0 && cards[0].Wired && cards[0].Ready == "off" && Mainframe.WakeArm(RemoteWake.ArmCommand(cards)))
                {
                    RemoteWake.Forget();
                    cards = RemoteWake.Cards();
                }
                string words = RemoteWake.Words(cards);
                try { using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(RemoteWake.Guide) { UseShellExecute = true })) { } }
                catch (Exception) { }
                Post(delegate { woke = words; wakeBusy = false; Redraw(); });
            });
        }

        private void SaveHost()
        {
            if (!Live || Capri == null) return;
            if (Capri.SetRemoteHost(host)) { saved = null; return; }
            saved = "Not a relay host";
        }

        private void Qr(GlassCanvas g, RectangleF box)
        {
            g.Fill(box, code == null ? Color.FromArgb(166, 6, 14, 18) : Color.FromArgb(242, 236, 238));
            g.Inset(box, GlassSheetKit.A(GlassSheetKit.Cyan, .55f), 1);
            if (code == null) return;
            float inner = 124, unit = inner / code.Size;
            for (int y = 0; y < code.Size; y++)
                for (int x = 0; x < code.Size; x++)
                    if (code.Dark(x, y))
                    {
                        float left = (float)Math.Floor(box.X + 8 + x * unit), top = (float)Math.Floor(box.Y + 8 + y * unit);
                        float right = (float)Math.Ceiling(box.X + 8 + (x + 1) * unit), bottom = (float)Math.Ceiling(box.Y + 8 + (y + 1) * unit);
                        g.Fill(RectangleF.FromLTRB(left, top, right, bottom), Color.FromArgb(11, 11, 18));
                    }
        }

        internal override void Draw(GlassUi ui, double now)
        {
            GlassCanvas g = ui.G;
            RemoteView v = view;
            int tick = Environment.TickCount;
            bool asking = v.Ask != null, showing = !asking && v.Qr != null, linking = !asking && !showing && v.LinkFor != null;
            bool hidden = showing && streaming && revealed != v.Qr;
            ui.BeginRise("sheet.in", 0, 1, 18);
            GlassSheetKit.Left(g, "Chat with Capri from your phone", GlassSheetKit.Sub, GlassSheetKit.Ink, 0, 0);
            GlassSheetKit.Left(g, "Remote", GlassSheetKit.RowLabel, GlassSheetKit.Ink, 0, 32.6f);
            GlassSheetKit.Left(g, "Sealed end to end", GlassSheetKit.Note, GlassSheetKit.Dim, 65.4f, 34.6f);
            GlassSheetKit.RowLine(g, 58.2f, 360, .16f);
            if (ui.Picker("sheet.remote.power", GlassSheetKit.R(208, 29.2f, 152, 24), v.On ? "ON" : "OFF") != 0 && Live && Capri != null) Capri.SetRemote(!v.On);
            Color tone;
            string status = StatusLine(v, out tone);
            GlassSheetKit.Left(g, status, GlassSheetKit.Stat, tone, 0, 69.2f);
            ui.EndRise();
            ui.BeginRise("sheet.in", 1, 1, 18);
            GlassSheetKit.Band(g, 93.2f, 360, "QR CODE", null);
            string pair = showing || v.Expired ? "NEW CODE" : "PAIR A PHONE";
            float pw = GlassSheetKit.KeyWidth(g, pair);
            bool canPair = v.On && v.Ready && !asking;
            if (GlassSheetKit.Key(ui, "sheet.remote.pair", GlassSheetKit.R(360 - pw, 95.2f, pw, 24), pair, GlassSheetKit.Val, GlassSheetKit.A(GlassSheetKit.Border, .85f), false, canPair ? 1 : .45f) && Live && Capri != null) Capri.RemoteNewCode();
            if (asking)
            {
                GlassSheetKit.Left(g, "ALLOW THIS PHONE?", GlassSheetKit.BandT, GlassSheetKit.Red, 0, 134.2f);
                GlassSheetKit.Wrap(g, v.Ask.Name ?? "", GlassSheetKit.Pn, GlassUi.White, 0, 158, 360, 1);
                GlassSheetKit.Left(g, "CODE", GlassSheetKit.Label, GlassSheetKit.Lbl, 0, 182);
                GlassSheetKit.Left(g, v.Ask.Code ?? "", GlassSheetKit.Big, GlassSheetKit.Cyan, 0, 196);
                GlassSheetKit.Left(g, "Same code on the phone?", GlassSheetKit.Note, GlassSheetKit.Dim, 0, 238);
                if (GlassSheetKit.Key(ui, "sheet.remote.allow", GlassSheetKit.R(0, 258, 80, 24), "ALLOW", GlassSheetKit.Cyan, GlassSheetKit.A(GlassSheetKit.Cyan, .8f), false, 1) && Live && Capri != null) Capri.RemoteAllow();
                if (GlassSheetKit.Key(ui, "sheet.remote.deny", GlassSheetKit.R(88, 258, 70, 24), "DENY") && Live && Capri != null) Capri.RemoteDeny();
            }
            else if (showing && !hidden)
            {
                Qr(g, GlassSheetKit.R(0, 134.2f, 140, 140));
                GlassSheetKit.Left(g, "SCAN WITH YOUR PHONE", GlassSheetKit.Label, GlassSheetKit.Lbl, 156, 172.9f);
                GlassSheetKit.Left(g, "EXPIRES " + expires.ToString("HH:mm", CultureInfo.CurrentCulture), GlassSheetKit.Label, GlassSheetKit.Lbl, 156, 188.1f);
                if (GlassSheetKit.Key(ui, "sheet.remote.here", GlassSheetKit.R(156, 213.4f, 189.1f, 24), "OPEN REMOTE ON THIS PC", GlassSheetKit.Val, GlassSheetKit.A(GlassSheetKit.Border, .85f), true, 1) && Live && Capri != null) Capri.RemoteOpenHere();
            }
            else
            {
                string idle = hidden ? "QR hidden while streaming" : !v.On ? "Turn Remote on first" : !v.Ready ? "Waiting for the relay" : v.Expired ? "That code expired" : linking ? "Pairing link sent to " + v.LinkFor : "No code open";
                GlassSheetKit.Wrap(g, idle, GlassSheetKit.Sub, GlassSheetKit.Dim, 0, 138, 360, 2);
                if (hidden && GlassSheetKit.Key(ui, "sheet.remote.show", GlassSheetKit.R(0, 176, 100, 24), "SHOW QR", GlassSheetKit.Cyan, GlassSheetKit.A(GlassSheetKit.Cyan, .8f), false, 1)) revealed = v.Qr;
            }
            ui.EndRise();
            ui.BeginRise("sheet.in", 2, 1, 18);
            GlassSheetKit.Band(g, 288.2f, 360, "PHONES", "[" + v.Phones.Count + "]");
            string removeText = arm.Is("*", tick) ? "SURE?" : "REMOVE ALL";
            float rw = GlassSheetKit.KeyWidth(g, removeText);
            bool sure = arm.Is("*", tick);
            if (GlassSheetKit.Key(ui, "sheet.remote.all", GlassSheetKit.R(360 - rw, 290.2f, rw, 24), removeText, sure ? GlassSheetKit.Cyan : GlassSheetKit.Val, sure ? GlassSheetKit.A(GlassSheetKit.Cyan, .8f) : GlassSheetKit.A(GlassSheetKit.Border, .85f), false, v.Phones.Count > 0 ? 1 : .45f)) RemoveAll(tick);
            float listHeight = Math.Max(1, v.Phones.Count) * 37;
            float offset = ui.BeginScroll("sheet.remote.phones", GlassSheetKit.R(0, 317.2f, 360, 78), listHeight);
            if (v.Phones.Count == 0) GlassSheetKit.Left(g, "No phones yet", GlassSheetKit.Sub, GlassSheetKit.Dim, 0, 11);
            for (int i = 0; i < v.Phones.Count; i++)
            {
                RemoteDevice phone = v.Phones[i];
                float y = i * 37;
                bool online = v.Online.Contains(phone.Id);
                GlassSheetKit.Left(g, phone.Name ?? "", GlassSheetKit.Pn, GlassSheetKit.Ink, 0, y + 11);
                float at = GlassSheetKit.Width(g, phone.Name ?? "", GlassSheetKit.Pn) + 9;
                GlassSheetKit.Wrap(g, Added(phone, online), GlassSheetKit.Ps, online ? GlassSheetKit.Cyan : GlassSheetKit.Dim, at, y + 12.5f, 280 - at, 1);
                bool armed = arm.Is(phone.Id, tick);
                if (GlassSheetKit.Key(ui, "sheet.remote.revoke." + i, GlassSheetKit.R(294.2f, y + 6, 65.8f, 24), armed ? "SURE?" : "REVOKE", armed ? GlassSheetKit.Cyan : GlassSheetKit.Val, armed ? GlassSheetKit.A(GlassSheetKit.Cyan, .8f) : GlassSheetKit.A(GlassSheetKit.Border, .85f), false, 1)) Revoke(phone.Id, tick);
                GlassSheetKit.RowLine(g, y + 36, 360, .14f);
            }
            ui.EndScroll();
            if (v.Phones.Exists(delegate(RemoteDevice phone) { return phone.Parent != null; }))
                GlassSheetKit.Left(g, "Revoke also removes the phones its links added.", GlassSheetKit.Note, GlassSheetKit.Dim, 0, 399.2f);
            ui.EndRise();
            ui.BeginRise("sheet.in", 3, 1, 18);
            GlassSheetKit.Band(g, 427.3f, 360, "RELAY", null);
            string wake = "Wake from phone";
            float ww = GlassSheetKit.Width(g, wake, GlassSheetKit.Note);
            RectangleF wakeBox = GlassSheetKit.R(360 - ww, 433.2f, ww, 16.1f);
            bool wakeHit = ui.Hit("sheet.remote.wake", wakeBox);
            float wakeHover = ui.HoverT("sheet.remote.wake", 140);
            Color wakeInk = wakeHover > 0 ? Color.FromArgb(255, 179, 172) : GlassSheetKit.Dim;
            GlassSheetKit.Right(g, wake, GlassSheetKit.Note, wakeInk, 360, 433.2f);
            if (wakeHover > 0) g.Fill(GlassSheetKit.R(360 - ww, 447.8f, ww, 1), wakeInk);
            ui.FocusRing("sheet.remote.wake", wakeBox);
            if (wakeHit) Wake();
            if (ui.Focus != "sheet.remote.host") host = v.Host == RemoteLink.DefaultHost ? "" : v.Host ?? "";
            bool submitted;
            RectangleF field = GlassSheetKit.R(0, 465.3f, 302, 30);
            host = ui.Field("sheet.remote.host", field, host, RemoteLink.DefaultHost, false, out submitted);
            if (GlassSheetKit.Key(ui, "sheet.remote.save", GlassSheetKit.R(310, 468.3f, 50, 24), "SAVE") || submitted) SaveHost();
            string line = !string.IsNullOrEmpty(saved) ? saved : !string.IsNullOrEmpty(v.Note) ? v.Note : woke ?? "";
            if (line.Length > 0) GlassSheetKit.Wrap(g, line, GlassSheetKit.Note, saved != null ? GlassSheetKit.Red : GlassSheetKit.Cyan, 0, 503, 360, 1);
            ui.EndRise();
        }
    }

    internal sealed class GlassSecuritySheet : GlassSheetBody
    {
        private static readonly int[] Hands = { Security.Open, Security.Media, Security.Shortcuts, Security.Windows, Security.Power, Security.Mouse };
        private static readonly int[] Jobs = { Security.Sends, Security.Pays, Security.Unasked, Security.Secrets };
        private bool demoCursor = true;
        private int demoMask = 0x7F | (1 << Security.Personal) | (1 << Security.ModTools);
        private bool demo;

        internal override string Name { get { return "security"; } }
        internal override bool Wide { get { return true; } }
        internal override string Spine { get { return "SECURITY"; } }
        internal override string Crumb { get { return "HABITS › SECURITY · ID CARD"; } }
        internal override string Title { get { return "SECURITY"; } }

        internal override void Demo() { demo = true; }

        private bool On(int toggle) { return demo ? (demoMask & (1 << toggle)) != 0 : Security.On(toggle); }

        private int PresetNow()
        {
            if (!demo) return Security.Preset;
            int[] masks = { 1 << Security.Personal, 0x7 | (1 << Security.Personal), 0x7F | (1 << Security.Personal) | (1 << Security.ModTools), 0x3FF | (1 << Security.ModTools) };
            for (int i = 0; i < masks.Length; i++) if (masks[i] == demoMask) return i;
            return Security.Custom;
        }

        private void Flip(int toggle)
        {
            if (!Live) return;
            Security.Set(toggle, !Security.On(toggle));
        }

        internal static int NextPreset(int current, int by)
        {
            return current == Security.Custom ? (by > 0 ? 0 : 3) : (current + by + 4) % 4;
        }

        private void Arrow(GlassUi ui, string id, RectangleF box, bool left, int by)
        {
            if (ui.Hit(id, box) && Live) Security.Pick(NextPreset(Security.Preset, by));
            float hover = ui.HoverT(id, 150);
            Color c = hover > 0 ? GlassSheetKit.Cyan : GlassSheetKit.Red;
            GlassIcons.Plain(ui.G, left ? "arrow-left" : "arrow-right", GlassSheetKit.R(box.X + 8, box.Y + 6, 8, 12), c);
        }

        private float Toggle(GlassUi ui, string id, float x, float y, int toggle, string name, string line, bool on, Action flip)
        {
            GlassCanvas g = ui.G;
            float nameHeight = GlassSheetKit.WrapHeight(g, name, GlassSheetKit.Tn, 346);
            if (nameHeight <= 0) nameHeight = GlassSheetKit.Tn.Line;
            float lineHeight = string.IsNullOrEmpty(line) ? 0 : 3 + GlassSheetKit.WrapHeight(g, line, GlassSheetKit.Tl, 346);
            float tx = nameHeight + lineHeight;
            float content = Math.Max(36, tx);
            float total = content + 3;
            float top = y + 1 + (content - tx) / 2;
            GlassSheetKit.Wrap(g, name, GlassSheetKit.Tn, GlassSheetKit.Ink, x, top, 346, 0);
            if (lineHeight > 0) GlassSheetKit.Wrap(g, line, GlassSheetKit.Tl, GlassSheetKit.Dim, x, top + nameHeight + 3, 346, 0);
            RectangleF box = GlassSheetKit.R(x + 358, y + (total - 1 - 16) / 2, 16, 16);
            if (GlassSheetKit.Toggle(ui, id, GlassSheetKit.R(x, y, 416, total), box, on)) flip();
            GlassSheetKit.Right(g, on ? "ON" : "OFF", GlassSheetKit.Tw, on ? GlassSheetKit.Cyan : GlassSheetKit.Dim, x + 416, y + (total - 1 - 11) / 2);
            g.Fill(GlassSheetKit.R(x, y + content + 2, 416, 1), GlassSheetKit.A(GlassSheetKit.Red, .14f));
            return total;
        }

        internal override void Draw(GlassUi ui, double now)
        {
            GlassCanvas g = ui.G;
            int preset = PresetNow();
            ui.BeginRise("sheet.in", 0, 1, 18);
            GlassSheetKit.Left(g, "What she does on your PC without asking. With a toggle off she asks first, and does it when you say yes.", GlassSheetKit.Sub, GlassSheetKit.Ink, 0, 0);
            RectangleF box = GlassSheetKit.R(0, 28.2f, 860, 53.8f);
            g.Fill(box, Color.FromArgb(41, 90, 18, 28));
            g.Inset(box, Color.FromArgb(77, 255, 95, 88), 1);
            GlassSheetKit.Left(g, "PRESET", GlassSheetKit.Label, GlassSheetKit.Lbl, 14, 49.4f);
            Arrow(ui, "sheet.security.prev", GlassSheetKit.R(78.7f, 43.1f, 24, 24), true, -1);
            Arrow(ui, "sheet.security.next", GlassSheetKit.R(280.7f, 43.1f, 24, 24), false, 1);
            string word = Security.Presets[preset];
            RectangleF wordBox = GlassSheetKit.R(106.7f, 43.1f, 170, 24);
            if (preset == Security.Blackwall)
            {
                GlassSheetKit.Centre(g, word, GlassSheetKit.PresetV, Color.FromArgb(153, 94, 240, 246), GlassSheetKit.R(wordBox.X + 2, wordBox.Y, wordBox.Width, wordBox.Height));
                GlassSheetKit.Centre(g, word, GlassSheetKit.PresetV, Color.FromArgb(153, 255, 46, 136), GlassSheetKit.R(wordBox.X - 2, wordBox.Y, wordBox.Width, wordBox.Height));
            }
            GlassSheetKit.Centre(g, word, GlassSheetKit.PresetV, preset == Security.Custom ? Color.FromArgb(244, 214, 70) : preset == Security.Blackwall ? Color.FromArgb(255, 59, 78) : GlassSheetKit.Ink, wordBox);
            GlassSheetKit.Wrap(g, Security.PresetLine(preset), GlassSheetKit.Pline, GlassSheetKit.Ink, 320.7f, 38.2f, 525.3f, 2);
            ui.EndRise();

            ui.BeginRise("sheet.in", 1, 1, 18);
            float y = 91.9f;
            GlassSheetKit.Band(g, y, 416, "HER HANDS", null);
            y += 29;
            for (int i = 0; i < Hands.Length; i++)
            {
                int toggle = Hands[i];
                y += Toggle(ui, "sheet.security." + toggle, 0, y, toggle, Security.Names[toggle], GlassSheetKit.Cut(Security.Lines[toggle]), On(toggle), delegate { Flip(toggle); });
            }
            bool cursor = demo ? demoCursor : Capri != null && Capri.UsesCursor;
            y += Toggle(ui, "sheet.security.cursor", 0, y, -1, "Use her cursor", "", cursor, delegate { if (Live && Capri != null) Capri.ToggleCursor(); });
            y += 6;
            GlassSheetKit.Band(g, y, 416, "HER MEMORY", null);
            y += 29;
            Toggle(ui, "sheet.security." + Security.Personal, 0, y, Security.Personal, Security.Names[Security.Personal], GlassSheetKit.Cut(Security.Lines[Security.Personal]), On(Security.Personal), delegate { Flip(Security.Personal); });
            ui.EndRise();

            ui.BeginRise("sheet.in", 2, 1, 18);
            float x = 444;
            y = 91.9f;
            GlassSheetKit.Band(g, x, y, 416, "HER JOBS", null);
            y += 29;
            for (int i = 0; i < Jobs.Length; i++)
            {
                int toggle = Jobs[i];
                y += Toggle(ui, "sheet.security." + toggle, x, y, toggle, Security.Names[toggle], GlassSheetKit.Cut(Security.Lines[toggle]), On(toggle), delegate { Flip(toggle); });
            }
            y += 6;
            GlassSheetKit.Band(g, x, y, 416, "LISTENING", null);
            y += 29;
            y += Toggle(ui, "sheet.security." + Security.Friends, x, y, Security.Friends, Security.Names[Security.Friends], GlassSheetKit.Cut(Security.Lines[Security.Friends]), On(Security.Friends), delegate { Flip(Security.Friends); });
            y += 6;
            GlassSheetKit.Band(g, x, y, 416, "HER MODS", null);
            y += 29;
            Toggle(ui, "sheet.security." + Security.ModTools, x, y, Security.ModTools, Security.Names[Security.ModTools], GlassSheetKit.Cut(Security.Lines[Security.ModTools]), On(Security.ModTools), delegate { Flip(Security.ModTools); });
            ui.EndRise();
        }
    }

    internal sealed class GlassDiscordSheet : GlassSheetBody
    {
        private DiscordCompanion.View state = new DiscordCompanion.View { Status = "" };
        private string token = "", problem;

        internal override string Name { get { return "discord"; } }
        internal override bool Wide { get { return false; } }
        internal override string Spine { get { return "DISCORD BOT"; } }
        internal override string Crumb { get { return "SET ONCE › DISCORD BOT"; } }
        internal override string Title { get { return "DISCORD BOT"; } }
        internal override int TickMs { get { return 450; } }
        internal DiscordCompanion.View StateShown { get { return state; } }

        internal override void Demo() { state = new DiscordCompanion.View { Status = "" }; }

        internal override void Opened() { Refresh(); }

        internal override void Tick() { Refresh(); }

        private DiscordCompanion Bot { get { return Capri == null ? null : Capri.DiscordBot; } }

        private void Refresh()
        {
            if (!Live || Bot == null) return;
            state = Bot.Snapshot();
        }

        private void OpenPage(string url)
        {
            try { McpSignIn.Open(url); problem = null; }
            catch (System.ComponentModel.Win32Exception) { problem = "Windows could not open your browser."; }
        }

        internal static string ConnectText(bool saved, string typed)
        {
            return saved && string.IsNullOrEmpty(typed) ? "USE SAVED TOKEN" : "CONNECT BOT";
        }

        internal override void Draw(GlassUi ui, double now)
        {
            GlassCanvas g = ui.G;
            DiscordCompanion.View v = state;
            ui.BeginRise("sheet.in", 0, 1, 18);
            RectangleF logo = GlassSheetKit.R(0, 0, 64, 64);
            g.Fill(GlassPath.CutBottomRight(logo, 10), Color.FromArgb(88, 101, 242));
            GlassIcons.Plain(g, "discord", GlassSheetKit.R(13, 13, 38, 38), Color.White);
            RectangleF mini = GlassSheetKit.R(39, 39, 26, 26);
            GlassSheetKit.FaceAt(g, mini);
            g.Inset(mini, GlassSheetKit.Dark, 1);
            GlassSheetKit.Left(g, "Bring Capri into your server", GlassSheetKit.H2, GlassSheetKit.Red, 78, 3);
            GlassSheetKit.Wrap(g, "She joins as your own bot and uses the model and voice selected in Mainframe.", GlassSheetKit.Note, GlassSheetKit.Dim, 78, 28.8f, 282, 2);
            GlassSheetKit.Left(g, "The bot runs while Capri is open on this PC.", GlassSheetKit.Note, GlassSheetKit.Dim, 0, 72);
            ui.EndRise();
            ui.BeginRise("sheet.in", 1, 1, 18);
            GlassSheetKit.Section(g, "CREATE A BOT", 102.1f);
            GlassSheetKit.Wrap(g, "Create an application, enable Server Install, and copy the token from its Bot tab.", GlassSheetKit.Note, GlassSheetKit.Dim, 0, 135.1f, 360, 2);
            if (GlassSheetKit.Key(ui, "sheet.discord.portal", GlassSheetKit.R(0, 176.3f, 208.9f, 24), "DISCORD DEVELOPER PORTAL", GlassSheetKit.Val, GlassSheetKit.A(GlassSheetKit.Border, .85f), true, 1) && Live) OpenPage(DiscordCompanion.Portal);
            if (GlassSheetKit.Key(ui, "sheet.discord.privacy", GlassSheetKit.R(216.9f, 176.3f, 70.4f, 24), "PRIVACY") && Live) OpenPage(DiscordCompanion.PrivacyPage);
            ui.EndRise();
            ui.BeginRise("sheet.in", 2, 1, 18);
            GlassSheetKit.Section(g, "TALK IN DISCORD", 214.3f);
            GlassSheetKit.Flow(g, GlassSheetKit.Note, 0, 247.3f, 360, GlassSheetKit.Parts("Add the bot, join a server voice channel, and say ", GlassSheetKit.Dim, "“Join my Discord call”", GlassSheetKit.Cyan, " to Capri.", GlassSheetKit.Dim));
            ui.EndRise();
            ui.BeginRise("sheet.in", 3, 1, 18);
            GlassSheetKit.Section(g, "BOT TOKEN", 293.5f);
            bool submitted;
            string connectLabel = ConnectText(v.Saved, token);
            float kw = GlassSheetKit.KeyWidth(g, ConnectText(v.Saved, ""));
            float pw = 60;
            RectangleF field = GlassSheetKit.R(0, 328.5f, 360 - 16 - pw - kw, 30);
            token = ui.Field("sheet.discord.token", field, token, "Paste from Discord", false, true, out submitted);
            if (GlassSheetKit.Key(ui, "sheet.discord.paste", GlassSheetKit.R(field.Right + 8, 331.5f, pw, 24), "PASTE") && Live)
            {
                try
                {
                    if (Clipboard.ContainsText()) { token = Clipboard.GetText().Trim(); problem = null; }
                    else problem = "The clipboard has no text to paste.";
                }
                catch (Exception) { problem = "Could not read the clipboard. Try Ctrl+V again."; }
            }
            bool connect = GlassSheetKit.Key(ui, "sheet.discord.connect", GlassSheetKit.R(360 - kw, 331.5f, kw, 24), connectLabel, GlassSheetKit.Cyan, GlassSheetKit.A(GlassSheetKit.Cyan, .8f), false, v.Running ? .45f : 1);
            if ((connect || submitted) && !v.Running && Live && Bot != null)
            {
                string value = token.Trim();
                token = "";
                ui.ClearField("sheet.discord.token");
                problem = null;
                Bot.Connect(value);
                Refresh();
            }
            GlassSheetKit.Wrap(g, "Saved on this PC and protected by Windows. Node.js 22.12 or newer; the first connection installs the voice helper.", GlassSheetKit.Note, GlassSheetKit.Dim, 0, 367.5f, 360, 3);
            string line = problem ?? v.Status;
            if (!string.IsNullOrEmpty(line)) GlassSheetKit.Wrap(g, line, GlassSheetKit.Note, problem != null || v.Problem ? GlassSheetKit.Red : GlassSheetKit.Cyan, 0, 421, 360, 4);
            ui.EndRise();
            ui.BeginRise("sheet.in", 4, 1, 18);
            GlassSheetKit.Left(g, v.Running ? "CONNECTED" : "NOT CONNECTED", GlassSheetKit.Stat, v.Running ? (v.Problem ? GlassSheetKit.Red : GlassSheetKit.Cyan) : GlassSheetKit.Dim, 0, 494);
            if (GlassSheetKit.Key(ui, "sheet.discord.invite", GlassSheetKit.R(114.7f, 488, 114.6f, 24), "ADD TO SERVER", GlassSheetKit.Val, GlassSheetKit.A(GlassSheetKit.Border, .85f), false, v.Invite != null ? 1 : .45f) && Live && Bot != null) OpenPage(Bot.Snapshot().Invite);
            if (GlassSheetKit.Key(ui, "sheet.discord.stop", GlassSheetKit.R(237.4f, 488, 50.2f, 24), "STOP", GlassSheetKit.Val, GlassSheetKit.A(GlassSheetKit.Border, .85f), false, v.Running ? 1 : .45f) && Live && Bot != null) { Bot.Stop(); Refresh(); }
            if (GlassSheetKit.Key(ui, "sheet.discord.forget", GlassSheetKit.R(295.5f, 488, 65.1f, 24), "FORGET", GlassSheetKit.Val, GlassSheetKit.A(GlassSheetKit.Border, .85f), false, v.Saved ? 1 : .45f) && Live && Bot != null) { Bot.Stop(true); Refresh(); }
            ui.EndRise();
        }
    }

    internal sealed class GlassLayersSheet : GlassSheetBody
    {
        private bool demo, demoOn = true;
        private double demoMain, demoP1 = 2, demoP2 = -2.5;
        private int demoD1 = 25, demoD2 = 25;
        private string dragging;

        internal override string Name { get { return "layers"; } }
        internal override bool Wide { get { return false; } }
        internal override string Spine { get { return "VOICE LAYERS"; } }
        internal override string Crumb { get { return "VOICE › LAYERS"; } }
        internal override string Title { get { return "VOICE LAYERS"; } }

        internal override void Demo() { demo = true; }

        internal static float FractionOf(double value, double min, double max) { return (float)((value - min) / (max - min)); }

        internal static double ValueAt(float fraction, double min, double max, double step)
        {
            double raw = min + Math.Max(0, Math.Min(1, fraction)) * (max - min);
            return Math.Max(min, Math.Min(max, Math.Round(raw / step) * step));
        }

        internal static string PitchText(double semitones)
        {
            return semitones == 0 ? "0" : VoiceFx.Layering.PitchName(semitones);
        }

        private bool Fader(GlassUi ui, string id, float cx, float top, double value, double min, double max, double step, bool pitch, out double next)
        {
            GlassCanvas g = ui.G;
            next = value;
            RectangleF hit = GlassSheetKit.R(cx - 14, top - 6, 28, 182);
            bool click = ui.Hit(id, hit);
            bool changed = false;
            if (ui.IsDown(id) || click)
            {
                dragging = id;
                double at = ValueAt(1 - (ui.Mouse.Y - top) / 170f, min, max, step);
                if (at != value) { next = at; changed = true; }
            }
            if (ui.Focus == id && ui.KeyDown != Keys.None)
            {
                int by = ui.KeyDown == Keys.Up || ui.KeyDown == Keys.Right ? 1 : ui.KeyDown == Keys.Down || ui.KeyDown == Keys.Left ? -1 : 0;
                if (by != 0)
                {
                    double at = Math.Max(min, Math.Min(max, value + by * step));
                    if (at != value) { next = at; changed = true; }
                }
            }
            float f = FractionOf(changed ? next : value, min, max);
            float thumb = top + 170 * (1 - f);
            g.Fill(GlassSheetKit.R(cx - 3, top, 6, 170), GlassSheetKit.A(GlassSheetKit.Red, .18f));
            RectangleF fill;
            if (pitch)
            {
                float mid = top + 85;
                fill = thumb < mid ? GlassSheetKit.R(cx - 3, thumb, 6, mid - thumb) : GlassSheetKit.R(cx - 3, mid, 6, thumb - mid);
                g.Fill(GlassSheetKit.R(cx - 8, mid, 16, 1), GlassSheetKit.A(GlassSheetKit.Red, .7f));
            }
            else fill = GlassSheetKit.R(cx - 3, thumb, 6, top + 170 - thumb);
            if (fill.Height > 0)
            {
                g.Blur(GlassPath.Rect(fill), GlassSheetKit.A(GlassSheetKit.Cyan, .5f), 4);
                g.Fill(fill, GlassSheetKit.Cyan);
            }
            g.Fill(GlassSheetKit.R(cx - 9, thumb - 3, 18, 6), GlassSheetKit.Ink);
            if (ui.Focus == id && ui.KeyboardUsed) ui.FocusRing(id, hit);
            return changed;
        }

        internal override void Draw(GlassUi ui, double now)
        {
            GlassCanvas g = ui.G;
            Companion capri = demo ? null : Capri;
            VoiceFx.Layering layers = capri != null ? capri.VoiceLayers : new VoiceFx.Layering(demoOn, demoP1, demoD1, demoP2, demoD2);
            double main = capri != null ? capri.VoicePitch : demoMain;
            ui.BeginRise("sheet.in", 0, 1, 18);
            GlassSheetKit.Wrap(g, "Her voice, and two copies of it mixed in under her, each with its own pitch and delay.", GlassSheetKit.Sub, GlassSheetKit.Ink, 0, 0, 360, 2);
            GlassSheetKit.Left(g, "Voice layers", GlassSheetKit.RowLabel, GlassSheetKit.Ink, 0, 51.9f);
            GlassSheetKit.RowLine(g, 77.4f, 360, .16f);
            if (ui.Picker("sheet.layers.power", GlassSheetKit.R(208, 47.4f, 152, 24), layers.On ? "ON" : "OFF") != 0 && Live && capri != null)
            {
                capri.SetVoiceLayers(layers.Turned(!layers.On));
                capri.HearVoiceStyle();
            }
            if (GlassSheetKit.Key(ui, "sheet.layers.hear", GlassSheetKit.R(0, 87.4f, 90.1f, 24), "HEAR HER", GlassSheetKit.Val, GlassSheetKit.A(GlassSheetKit.Border, .85f), true, 1) && Live && capri != null) capri.HearVoiceStyle();
            if (GlassSheetKit.Key(ui, "sheet.layers.defaults", GlassSheetKit.R(98.1f, 87.4f, 80.2f, 24), "DEFAULTS") && Live && capri != null)
            {
                capri.SetVoiceLayers(new VoiceFx.Layering(layers.On, VoiceFx.Layering.HigherPitch, VoiceFx.Layering.Behind, VoiceFx.Layering.LowerPitch, VoiceFx.Layering.Behind));
                capri.HearVoiceStyle();
            }
            ui.EndRise();
            string[] titles = { "MAIN", "LAYER 1", "LAYER 2" };
            bool released = false;
            for (int s = 0; s < 3; s++)
            {
                ui.BeginRise("sheet.in", 1 + s, 1, 18);
                float left = s * 123.3f;
                RectangleF strip = GlassSheetKit.R(left, 125.4f, 113.3f, 261);
                g.Fill(strip, Color.FromArgb(36, 90, 18, 28));
                g.Inset(strip, Color.FromArgb(71, 255, 95, 88), 1);
                GlassSheetKit.Centre(g, titles[s], GlassSheetKit.StripT, GlassSheetKit.Red, GlassSheetKit.R(left + 6, 135.4f, 101.3f, 14));
                float pitchX = left + 27.2f, delayX = left + 84.6f, top = 125.4f + 56;
                GlassSheetKit.Centre(g, "PITCH", GlassSheetKit.Fl, GlassSheetKit.Lbl, GlassSheetKit.R(pitchX - 20, 163.4f, 40, 9));
                GlassSheetKit.Centre(g, "DELAY", GlassSheetKit.Fl, GlassSheetKit.Lbl, GlassSheetKit.R(delayX - 20, 163.4f, 40, 9));
                double pitch = s == 0 ? main : s == 1 ? layers.Pitch1 : layers.Pitch2;
                int delay = s == 1 ? layers.Delay1 : layers.Delay2;
                double next;
                double most = s == 0 ? VoiceFx.MostPitch : VoiceFx.Layering.MostPitch;
                if (Fader(ui, "sheet.layers.pitch" + s, pitchX, top, pitch, -most, most, s == 0 ? 1 : .5, true, out next) && Live && capri != null)
                {
                    if (s == 0) capri.SetVoicePitch((int)next);
                    else capri.SetVoiceLayers(layers.With(s, next, delay));
                }
                string pitchWords = s == 0 ? PitchText(pitch) : PitchText(pitch);
                GlassSheetKit.Centre(g, pitchWords, GlassSheetKit.Fv, GlassSheetKit.Cyan, GlassSheetKit.R(pitchX - 22, 125.4f + 235, 44, 14));
                if (s == 0)
                {
                    g.Fill(GlassSheetKit.R(delayX - 3, top, 6, 170), GlassSheetKit.A(GlassSheetKit.Red, .08f));
                    GlassSheetKit.Centre(g, "—", GlassSheetKit.Fv, GlassSheetKit.Dim, GlassSheetKit.R(delayX - 22, 125.4f + 235, 44, 14));
                }
                else
                {
                    double nextDelay;
                    if (Fader(ui, "sheet.layers.delay" + s, delayX, top, delay, 0, VoiceFx.Layering.MostDelay, 5, false, out nextDelay) && Live && capri != null) capri.SetVoiceLayers(layers.With(s, pitch, (int)nextDelay));
                    GlassSheetKit.Centre(g, VoiceFx.Layering.DelayName(delay), GlassSheetKit.Fv, GlassSheetKit.Cyan, GlassSheetKit.R(delayX - 24, 125.4f + 235, 48, 14));
                }
                ui.EndRise();
            }
            if (dragging != null && !ui.IsDown(dragging))
            {
                dragging = null;
                released = true;
            }
            if (released && Live && capri != null) capri.HearVoiceStyle();
            ui.BeginRise("sheet.in", 4, 1, 18);
            GlassSheetKit.Wrap(g, "Pitch moves in half steps, from -12 to +12. Delay runs from 0 to 250 ms.", GlassSheetKit.Note, GlassSheetKit.Dim, 0, 479.8f, 360, 2);
            ui.EndRise();
        }
    }

    internal sealed class GlassSheetCount : GlassCanvas
    {
        internal int Calls;
        public override float Width { get { return 940; } }
        public override float Height { get { return 600; } }
        public override float Scale { get { return 1; } }
        public override void Save() { Calls++; }
        public override void Restore() { Calls++; }
        public override void Translate(float dx, float dy) { Calls++; }
        public override void ScaleAt(float sx, float sy, float cx, float cy) { Calls++; }
        public override void RotateAt(float degrees, float cx, float cy) { Calls++; }
        public override void SkewAt(float degreesX, float degreesY, float cx, float cy) { Calls++; }
        public override void PushClip(RectangleF r) { Calls++; }
        public override void PushClip(GlassPath shape) { Calls++; }
        public override void PushOpacity(float alpha) { Calls++; }
        public override void Pop() { Calls++; }
        public override void Fill(RectangleF r, Color c) { Calls++; }
        public override void Fill(GlassPath shape, Color c) { Calls++; }
        public override void Fill(RectangleF r, GlassGradient g, RectangleF box) { Calls++; }
        public override void Fill(GlassPath shape, GlassGradient g, RectangleF box) { Calls++; }
        public override void Stroke(GlassPath shape, Color c, float width) { Calls++; }
        public override void Line(float x1, float y1, float x2, float y2, Color c, float width) { Calls++; }
        public override void Inset(RectangleF r, Color c, float width) { Calls++; }
        public override void Blur(GlassPath shape, Color c, float sigma) { Calls++; }
        public override void Image(GlassImage image, RectangleF dest, RectangleF source, float alpha) { Calls++; }
        public override void Text(string text, GlassFont font, Color c, RectangleF box, GlassAlign align, int lines, bool ellipsis) { Calls++; }
        public override SizeF Measure(string text, GlassFont font, float width, int lines) { return new SizeF(text.Length * 7, font.Line); }
    }

    internal sealed partial class GlassSheet
    {
        internal static void Smoke(List<string> checks)
        {
            string[] names = { "resources", "spend", "remote", "security", "discord", "layers" };
            string[] spines = { "RESOURCES", "SPEND", "REMOTE", "SECURITY", "DISCORD BOT", "VOICE LAYERS" };
            for (int i = 0; i < names.Length; i++)
                if (!Known(names[i]) || Spine(names[i]) != spines[i]) throw new Exception("The " + names[i] + " sheet isn't known by its name or spine");
            if (Known("nothing") || Known(null)) throw new Exception("A sheet opened for a name it doesn't have");
            checks.Add("PASS the six new sheets open by name with their spines");

            GlassSheetBody wide = GlassSheetView.Make("resources"), narrow = GlassSheetView.Make("spend");
            if (!wide.Wide || narrow.Wide || !GlassSheetView.Make("security").Wide || GlassSheetView.Make("remote").Wide) throw new Exception("A sheet has the wrong width");
            GlassSheetView sized = new GlassSheetView(wide);
            if (sized.Size.Width != 940 || sized.Size.Height != 600 || new GlassSheetView(narrow).Size.Width != 440) throw new Exception("A sheet window has the wrong size");
            checks.Add("PASS Resources and Security are wide, the others narrow");

            UseView use = new UseView();
            use.Cpu = 23;
            use.CapriTotal.Cpu = 1.6;
            use.RamTotal = 16L << 30;
            use.RamUsed = (long)(9.3 * (1L << 30));
            use.CapriTotal.Ram = 500L << 20;
            use.Capri.Add(new UseRow { Name = "Capri", Cpu = 1.1, Ram = 310L << 20 });
            use.Others.Add(new UseRow { Name = "Chrome", Count = 23, Cpu = 6.2, Ram = 2400L << 20 });
            GlassUseModel shown = GlassUseModel.Of(use, null, 0);
            if (shown.Her[0] != "1.6%" || shown.All[0] != "23% IN USE" || shown.Her[1] != "500 MB" || shown.Mine.Count != 1 || shown.Others[0].Sub != "23 processes") throw new Exception("Resources shows " + shown.Her[0] + " | " + shown.All[0] + " | " + shown.Her[1]);
            if (!shown.Summary.EndsWith(" Using the most: Chrome.", StringComparison.Ordinal) || !Mainframe.ResourcesSummary(use).EndsWith(" Using the most: Chrome.", StringComparison.Ordinal)) throw new Exception("Resources summary says " + shown.Summary);
            checks.Add("PASS Resources shows the numbers of the same sampled view");

            List<SpendRow> month = new List<SpendRow>();
            month.Add(new SpendRow { Kind = "claude", Model = "claude-sonnet", Asks = 128, Fresh = 820000, Cost = 2.91m });
            month.Add(new SpendRow { Kind = "nvidia", Model = "built-in", Asks = 43, Fresh = 160000 });
            GlassSpendModel spent = GlassSpendModel.Of(new List<SpendRow>(), month, "claude-sonnet", "claude-haiku");
            if (spent.Rows.Count != 2 || spent.Rows[0][1] != "128" || spent.Rows[0][3] != Mainframe.SpendRowCost(month[0]) || spent.Rows[1][3] != "FREE" || spent.Month != Spend.Money(Spend.Total(month)) || spent.Small != Mainframe.SmallJobsWords("claude-sonnet", "claude-haiku") || !spent.Total.StartsWith("171 asks", StringComparison.Ordinal)) throw new Exception("Spend shows " + spent.Month + " | " + spent.Total + " | " + spent.Small);
            checks.Add("PASS Spend shows the same totals, rows and small jobs words as the old sheet");

            GlassArm arm = new GlassArm();
            if (arm.Press("a", 1000) || !arm.Is("a", 1000) || !arm.Press("a", 2000) || arm.Is("a", 2000)) throw new Exception("Revoke didn't need its second press");
            arm.Clear();
            if (arm.Press("a", 1000) || arm.Press("b", 1500) || arm.Press("a", 2000)) throw new Exception("A press on another phone counted as the second press");
            arm.Clear();
            if (arm.Press("a", 1000) || arm.Press("a", 6001)) throw new Exception("A late second press counted");
            GlassRemoteSheet remote = new GlassRemoteSheet();
            if (remote.Revoke("p", 100) || !remote.Revoke("p", 200) || remote.RemoveAll(300) || !remote.RemoveAll(400)) throw new Exception("Revoke or Remove all went through on one press");
            RemoteView online = new RemoteView();
            online.Status = "online";
            online.Online.Add("p");
            Color tone;
            if (GlassRemoteSheet.StatusLine(online, out tone) != "ONLINE · 1 PHONE CONNECTED" || tone != GlassSheetKit.Cyan) throw new Exception("Remote's status line is wrong");
            RemoteDevice phone = new RemoteDevice { Id = "p", Name = "Pixel", Added = DateTime.Now, Parent = "q" };
            if (GlassRemoteSheet.Added(phone, true) != "CONNECTED · BY LINK") throw new Exception("Remote's phone line is wrong");
            checks.Add("PASS Remote's Revoke and Remove all need a second press and its status reads as before");

            if (GlassSecuritySheet.NextPreset(Security.Custom, 1) != 0 || GlassSecuritySheet.NextPreset(Security.Custom, -1) != 3 || GlassSecuritySheet.NextPreset(3, 1) != 0 || GlassSecuritySheet.NextPreset(0, -1) != 3 || GlassSecuritySheet.NextPreset(1, 1) != 2) throw new Exception("The preset arrows step wrong");
            if (GlassSheetKit.Cut(Security.Lines[Security.Open]) != "On: she opens them when you ask.") throw new Exception("Security's line is wrong: " + GlassSheetKit.Cut(Security.Lines[Security.Open]));
            checks.Add("PASS Security's preset arrows wrap and its lines drop the Off sentence");

            if (GlassLayersSheet.ValueAt(.5f, -12, 12, .5) != 0 || GlassLayersSheet.ValueAt(0, 0, 250, 5) != 0 || GlassLayersSheet.ValueAt(1, 0, 250, 5) != 250 || GlassLayersSheet.ValueAt(.1f, 0, 250, 5) != 25 || GlassLayersSheet.ValueAt(2, -12, 12, .5) != 12) throw new Exception("A fader reads the wrong value");
            if (GlassLayersSheet.PitchText(0) != "0" || GlassLayersSheet.PitchText(-2.5) != "-2.5" || GlassLayersSheet.PitchText(2) != "+2") throw new Exception("A fader's pitch reads wrong");
            checks.Add("PASS Voice Layers faders snap to half steps and 5 ms");

            GlassSheetView view = new GlassSheetView(new GlassSpendSheet());
            GlassSheetCount count = new GlassSheetCount();
            if (!view.Key(Keys.Escape) || !view.Shut) throw new Exception("Esc didn't close the sheet");
            view.Draw(count, 100);
            if (count.Calls != 0) throw new Exception("A closed sheet drew " + count.Calls + " things");
            if (view.Moving(100)) throw new Exception("A closed sheet kept the window awake");
            checks.Add("PASS Esc closes a sheet and a closed sheet draws nothing");

            string dirty = "key sk-ant-api03-secret1234567890 AIzaSyFakeKey123456789012345 nvapi-abc1234567890 CAPRI-MAX-9999 C:\\Users\\LachySecret\\AppData\\Capri test@example.com";
            string clean = GlassHelpModel.Scrub(dirty);
            if (clean.Contains("secret") || clean.Contains("AIza") || clean.Contains("nvapi") || clean.Contains("CAPRI-MAX") || clean.Contains("LachySecret") || clean.Contains("example.com"))
                throw new Exception("Help summary redaction leaked sensitive text: " + clean);
            GlassHelpModel sampleHelp = GlassHelpModel.Sample();
            string plain = sampleHelp.PlainText();
            if (sampleHelp.Rows.Count != 8 || plain.Split('\n').Length != 10) throw new Exception("Help summary expected 8 rows and 10 lines.");
            checks.Add("PASS Status for Discord helpers scrubs keys, paths and emails into 10 safe lines");
        }
    }

    internal sealed class GlassHelpRow
    {
        internal string Id, Label, Short, Value, Summary, State, Word, TipTitle, TipBody, Action;
    }

    internal sealed class GlassHelpLine
    {
        internal string Key, Value, State, Word;
        internal bool Header;
    }

    internal sealed class GlassHelpModel
    {
        internal string CheckedAt = "JUST NOW";
        internal string VersionLine = News.Version + " · STABLE · UP TO DATE";
        internal string PcLine = "WINDOWS";
        internal bool LegacyUi;
        internal readonly List<GlassHelpRow> Rows = new List<GlassHelpRow>();

        internal int CountState(string state)
        {
            int n = 0;
            foreach (GlassHelpRow r in Rows) if (r.State == state) n++;
            return n;
        }

        internal static string Scrub(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = System.Text.RegularExpressions.Regex.Replace(text, @"(?i)\b(?:sk-[a-z0-9_-]{8,}|AIza[0-9A-Za-z_-]{10,}|nvapi-[0-9A-Za-z_-]{8,}|gsk_[0-9A-Za-z_-]{8,}|xai-[0-9A-Za-z_-]{8,}|CAPRI-[0-9A-Za-z_-]{4,})\b", "[key]");
            s = System.Text.RegularExpressions.Regex.Replace(s, @"(?i)Bearer\s+\S+", "Bearer [key]");
            s = System.Text.RegularExpressions.Regex.Replace(s, @"(?i)[A-Z]:\\Users\\[^\\\r\n\s]+(?:\\[^\r\n\s]+)*", "<path>");
            s = System.Text.RegularExpressions.Regex.Replace(s, @"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", "<email>");
            s = s.Replace('\r', ' ').Replace('\n', ' ').Trim();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            return s;
        }

        internal List<GlassHelpLine> SummaryLines()
        {
            List<GlassHelpLine> lines = new List<GlassHelpLine>();
            lines.Add(new GlassHelpLine { Key = "CAPRI", Value = Scrub(VersionLine), State = "", Word = "", Header = true });
            lines.Add(new GlassHelpLine { Key = "PC", Value = Scrub(PcLine), State = "", Word = "" });
            foreach (GlassHelpRow r in Rows)
            {
                if (string.IsNullOrEmpty(r.Short)) continue;
                lines.Add(new GlassHelpLine { Key = r.Short, Value = Scrub(r.Summary ?? r.Value), State = r.State, Word = r.Word ?? WordOf(r.State) });
            }
            lines.Add(new GlassHelpLine { Key = "UI", Value = LegacyUi ? "LEGACY MAINFRAME" : "NEW MAINFRAME", State = "", Word = "" });
            return lines;
        }

        internal string PlainText()
        {
            List<string> outLines = new List<string>();
            foreach (GlassHelpLine l in SummaryLines())
            {
                string tail = string.IsNullOrEmpty(l.Word) ? "" : " [" + l.Word + "]";
                outLines.Add(l.Key.PadRight(9) + l.Value + tail);
            }
            return string.Join("\n", outLines.ToArray());
        }

        internal static string WordOf(string state)
        {
            return state == "ok" ? "OK" : state == "fix" ? "CHECK" : "OFF";
        }

        internal static GlassHelpModel Sample()
        {
            GlassHelpModel m = new GlassHelpModel();
            m.CheckedAt = "21:08";
            m.VersionLine = News.Version + " · STABLE · UP TO DATE";
            m.PcLine = "WINDOWS 11 · RTX 4060 · 16 GB";
            m.Rows.Add(new GlassHelpRow { Id = "brain", Label = "BRAIN", Short = "BRAIN", Value = "NORMAL · LOCAL MODEL", Summary = "NORMAL (LOCAL MODEL)", State = "ok", TipTitle = "SLOW REPLIES?", TipBody = "LITE MODE, or MEDIUM INTELLIGENCE in SET ONCE.", Action = "SET ONCE" });
            m.Rows.Add(new GlassHelpRow { Id = "ears", Label = "EARS + MIC", Short = "EARS", Value = "DEFAULT MIC · HEARS YOU", Summary = "DEFAULT MIC · HEARS YOU", State = "ok", TipTitle = "NOT HEARING YOU?", TipBody = "TEST the mic, then pick another in SET ONCE.", Action = "TEST MIC" });
            m.Rows.Add(new GlassHelpRow { Id = "voice", Label = "VOICE", Short = "VOICE", Value = "PREBUILT LOCAL · HER OWN", Summary = "PREBUILT LOCAL · HER OWN", State = "ok", TipTitle = "NO SOUND?", TipBody = "Her speaker DEFAULT follows Windows.", Action = "HEAR HER" });
            m.Rows.Add(new GlassHelpRow { Id = "discord", Label = "DISCORD BOT", Short = "DISCORD", Value = "NOT CONNECTED", Summary = "NOT CONNECTED", State = "off", TipTitle = "WANT HER IN CALLS?", TipBody = "SET ONCE › DISCORD BOT, then “Join my Discord call”.", Action = "SET UP" });
            m.Rows.Add(new GlassHelpRow { Id = "holo", Label = "HOLOGRAM", Short = "HOLOGRAM", Value = "OFF · SHE TAKES CLICKS", Summary = "OFF", State = "ok", TipTitle = "CAN’T CLICK HER?", TipBody = "Ctrl+Alt+M, then HOLOGRAM by RIDE CURSOR.", Action = "TURN ON" });
            m.Rows.Add(new GlassHelpRow { Id = "version", Label = "VERSION", Short = "", Value = News.Version + " · STABLE · UP TO DATE", State = "ok", TipTitle = "UPDATES INSTALL THEMSELVES", TipBody = "Never uninstall her to update.", Action = "CHECK NOW" });
            m.Rows.Add(new GlassHelpRow { Id = "gpu", Label = "GPU + FPS", Short = "DRAWING", Value = "GPU · 120 FPS", Summary = "GPU · 120 FPS", State = "ok", TipTitle = "LOW FPS IN GAMES?", TipBody = "LITE MODE draws her lighter.", Action = "RESOURCES" });
            m.Rows.Add(new GlassHelpRow { Id = "errors", Label = "RECENT ERRORS", Short = "ERRORS", Value = "1 · 21:02 MIC UNPLUGGED", Summary = "21:02 MIC UNPLUGGED", State = "fix", TipTitle = "21:02 · MIC UNPLUGGED", TipBody = "She moved to your default mic. Plug it back in.", Action = "SHOW ALL" });
            return m;
        }

        internal static GlassHelpModel Live(Companion capri, MainframeGlass window)
        {
            if (capri == null) return Sample();
            GlassHelpModel m = new GlassHelpModel();
            m.CheckedAt = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
            m.LegacyUi = capri.GlassLegacy;
            m.VersionLine = News.Version + " · STABLE";
            try
            {
                Machine pc = Machine.Read();
                string gpu = string.IsNullOrEmpty(pc.Gpu) ? "NO GPU" : GlassUseModel.Shorter(pc.Gpu).ToUpperInvariant();
                long gb = Math.Max(1, (long)Math.Round(pc.Ram / (double)(1L << 30)));
                m.PcLine = "WINDOWS · " + gpu + " · " + gb + " GB";
            }
            catch (Exception) { m.PcLine = "WINDOWS"; }

            string brain = Scrub(capri.GlassHomeBrain()).ToUpperInvariant();
            bool noBrain = brain.Contains("OFF") || brain.Contains("NO AI");
            m.Rows.Add(new GlassHelpRow { Id = "brain", Label = "BRAIN", Short = "BRAIN", Value = brain, Summary = brain, State = noBrain ? "off" : "ok", TipTitle = "SLOW REPLIES?", TipBody = "LITE MODE, or change her brain in SET ONCE.", Action = "SET ONCE" });

            string hearing = Scrub(capri.GlassHomeHearing()).ToUpperInvariant();
            bool earBad = hearing.Contains("OFF") || hearing.Contains("NO MIC");
            m.Rows.Add(new GlassHelpRow { Id = "ears", Label = "EARS + MIC", Short = "EARS", Value = hearing, Summary = hearing, State = earBad ? "fix" : "ok", TipTitle = "NOT HEARING YOU?", TipBody = "TEST the mic, then pick another in SET ONCE.", Action = "TEST MIC" });

            string voice = Scrub(capri.GlassHomeVoice()).ToUpperInvariant();
            bool voiceOff = voice.Contains("OFF") || voice.Contains("SILENT");
            m.Rows.Add(new GlassHelpRow { Id = "voice", Label = "VOICE", Short = "VOICE", Value = voice, Summary = voice, State = voiceOff ? "off" : "ok", TipTitle = "NO SOUND?", TipBody = "Her speaker follows Windows unless picked in SET ONCE.", Action = "HEAR HER" });

            DiscordCompanion.View bot = capri.DiscordBot != null ? capri.DiscordBot.Snapshot() : null;
            bool botOn = bot != null && bot.Running;
            bool botBad = bot != null && bot.Problem;
            string botText = botOn ? (botBad ? "BOT ERROR" : "BOT ONLINE") : "NOT CONNECTED";
            m.Rows.Add(new GlassHelpRow { Id = "discord", Label = "DISCORD BOT", Short = "DISCORD", Value = botText, Summary = botText, State = botBad ? "fix" : botOn ? "ok" : "off", TipTitle = "WANT HER IN CALLS?", TipBody = "SET ONCE › DISCORD BOT, then “Join my Discord call”.", Action = "SET UP" });

            bool holo = capri.HologramOn;
            m.Rows.Add(new GlassHelpRow
            {
                Id = "holo", Label = "HOLOGRAM", Short = "HOLOGRAM",
                Value = holo ? "ON · CLICKS PASS THROUGH" : "OFF · SHE TAKES CLICKS",
                Summary = holo ? "ON · CLICKS PASS THROUGH" : "OFF",
                State = holo ? "fix" : "ok", Word = holo ? "ON" : "OK",
                TipTitle = holo ? "CLICKS PASS THROUGH HER" : "CAN’T CLICK HER?",
                TipBody = holo ? "Turn it off here, or by RIDE CURSOR." : "Ctrl+Alt+M, then HOLOGRAM by RIDE CURSOR.",
                Action = holo ? "TURN OFF" : "TURN ON"
            });

            m.Rows.Add(new GlassHelpRow { Id = "version", Label = "VERSION", Short = "", Value = m.VersionLine, State = "ok", TipTitle = "UPDATES INSTALL THEMSELVES", TipBody = "Never uninstall her to update.", Action = "CHECK NOW" });

            int fps = window != null && window.Clock != null && window.Clock.Fps > 0 ? window.Clock.Fps : 60;
            string draw = (capri.Saving ? "LITE · " : "GPU · ") + fps + " FPS";
            m.Rows.Add(new GlassHelpRow { Id = "gpu", Label = "GPU + FPS", Short = "DRAWING", Value = draw, Summary = draw, State = "ok", TipTitle = "LOW FPS IN GAMES?", TipBody = "LITE MODE draws her lighter.", Action = "RESOURCES" });

            string rawErrors = capri.ErrorDetails() ?? "";
            List<string> errLines = new List<string>();
            foreach (string line in rawErrors.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string t = line.Trim();
                if (t.StartsWith("Capri ", StringComparison.Ordinal) || t.StartsWith("No recent", StringComparison.OrdinalIgnoreCase)) continue;
                errLines.Add(Scrub(t));
            }
            string errFirst = errLines.Count > 0 ? errLines[errLines.Count - 1] : "";
            if (errFirst.Length > 34) errFirst = errFirst.Substring(0, 33) + "…";
            m.Rows.Add(new GlassHelpRow
            {
                Id = "errors", Label = "RECENT ERRORS", Short = "ERRORS",
                Value = errLines.Count == 0 ? "NONE" : errLines.Count + " · " + errFirst.ToUpperInvariant(),
                Summary = errLines.Count == 0 ? "NONE" : errFirst.ToUpperInvariant(),
                State = errLines.Count == 0 ? "ok" : "fix",
                TipTitle = errLines.Count == 0 ? "NO RECENT ERRORS" : errLines.Count + " RECENT LOGGED",
                TipBody = errLines.Count == 0 ? "Everything looks quiet right now." : errFirst,
                Action = "SHOW ALL"
            });
            return m;
        }
    }

    internal sealed class GlassHelpersSheet : GlassSheetBody
    {
        private static readonly GlassFont monoLine = new GlassFont(GlassFace.Mono, 400, 12.5f, 0, 16, false);
        private static readonly GlassFont stateFont = new GlassFont(GlassFace.Rajdhani, 700, 10.5f, .16f, 16, true);
        private static readonly GlassFont chipFont = new GlassFont(GlassFace.Rajdhani, 700, 10.5f, .14f, 11, true);
        private GlassHelpModel model = GlassHelpModel.Sample();
        private bool copied;
        private double flashAt = -10000;

        internal override string Name { get { return "helpers"; } }
        internal override bool Wide { get { return false; } }
        internal override float SheetWidth { get { return 560; } }
        internal override float SheetHeight { get { return 440; } }
        internal override string Spine { get { return "FOR HELPERS"; } }
        internal override string Crumb { get { return "SETTINGS › HELP"; } }
        internal override string Title { get { return "STATUS FOR DISCORD HELPERS"; } }

        internal override void Demo() { model = GlassHelpModel.Sample(); }

        internal override void Opened() { model = GlassHelpModel.Live(Capri, View == null ? null : View.Window); copied = false; }

        internal override bool Moving(double now) { return now - flashAt < 350; }

        internal string CopyText() { return model.PlainText(); }

        private void CopyNow(GlassUi ui, double now)
        {
            string text = CopyText();
            try { Clipboard.SetText(text); }
            catch (Exception) { }
            copied = true;
            flashAt = now;
            ui.Cue("saved");
            Redraw();
        }

        private void SaveFile()
        {
            if (!Live) return;
            using (SaveFileDialog dlg = new SaveFileDialog { Filter = "Text file (*.txt)|*.txt", FileName = "capri-help-summary.txt" })
            {
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    try { System.IO.File.WriteAllText(dlg.FileName, model.PlainText(), System.Text.Encoding.UTF8); copied = true; Redraw(); }
                    catch (Exception) { }
                }
            }
        }

        internal override void Draw(GlassUi ui, double now)
        {
            GlassCanvas g = ui.G;
            float w = 480;
            ui.BeginRise("sheet.in", 0, 1, 18);
            GlassSheetKit.Band(g, 0, w, "WHAT GETS COPIED", null);
            GlassSheetKit.Right(g, "plain text, 10 lines", GlassSheetKit.Note, GlassSheetKit.Dim, w, 8);
            List<GlassHelpLine> lines = model.SummaryLines();
            float boxH = 23 + lines.Count * 19;
            RectangleF sumBox = GlassSheetKit.R(0, 38, w, boxH);
            ui.MiniCard(sumBox);
            float y = sumBox.Y + 11;
            for (int i = 0; i < lines.Count; i++, y += 19)
            {
                GlassHelpLine l = lines[i];
                Color kInk = l.Header ? GlassSheetKit.Cyan : GlassSheetKit.Dim;
                Color vInk = l.Header ? GlassSheetKit.Cyan : GlassSheetKit.Ink;
                Color sInk = l.State == "ok" ? GlassSheetKit.Cyan : l.State == "fix" ? GlassUi.Gold : GlassSheetKit.Dim;
                GlassSheetKit.Left(g, l.Key, monoLine, kInk, 16, y);
                g.Text(l.Value, monoLine, vInk, GlassSheetKit.R(104, y, w - 168, 16), GlassAlign.Left, 1, true);
                if (!string.IsNullOrEmpty(l.Word)) GlassSheetKit.Right(g, l.Word, stateFont, sInk, w - 14, y);
            }
            double age = now - flashAt;
            if (age >= 0 && age < 300 && GlassMotion.Effective == GlassMotionMode.Full)
            {
                float a = age < 45 ? (float)(age / 45) * .28f : (float)(1 - (age - 45) / 255) * .28f;
                g.Fill(GlassPath.CutTopLeft(sumBox, 10), Color.FromArgb((int)(255 * Math.Max(0, a)), GlassSheetKit.Cyan));
            }
            ui.EndRise();

            float chipY = sumBox.Bottom + 12;
            ui.BeginRise("sheet.in", 1, 1, 18);
            GlassSheetKit.Left(g, "LEFT OUT", GlassSheetKit.Label, GlassSheetKit.Lbl, 0, chipY + 4.5f);
            float cx = GlassSheetKit.Width(g, "LEFT OUT", GlassSheetKit.Label) + 10;
            foreach (string chip in new[] { "KEYS", "CHATS", "NAMES", "FILE PATHS" })
            {
                float cw = GlassSheetKit.Width(g, chip, chipFont) + 14;
                RectangleF cr = GlassSheetKit.R(cx, chipY, cw, 20);
                g.Inset(cr, Color.FromArgb(140, 255, 95, 88), 1);
                GlassSheetKit.Centre(g, chip, chipFont, GlassSheetKit.Ink, cr);
                cx += cw + 6;
            }
            ui.EndRise();

            float footY = 318;
            ui.BeginRise("sheet.in", 2, 1, 18);
            string stat = copied ? "COPIED · PASTE IT TO A HELPER" : "READY";
            GlassSheetKit.Left(g, stat, GlassSheetKit.Stat, copied ? GlassSheetKit.Cyan : GlassSheetKit.Dim, 0, footY + 11);
            float copyW = 92;
            float saveW = GlassSheetKit.KeyWidth(g, "SAVE AS FILE");
            if (GlassSheetKit.Key(ui, "sheet.helpers.save", GlassSheetKit.R(w - copyW - 8 - saveW, footY + 5, saveW, 24), "SAVE AS FILE")) SaveFile();
            RectangleF copyBox = GlassSheetKit.R(w - copyW, footY, copyW, 34);
            if (ui.Button("sheet.helpers.copy", copyBox, "COPY", GlassButton.CtaSmall, null, copied && age < 600)) CopyNow(ui, now);
            GlassIcons.Plain(g, "copy", GlassSheetKit.R(copyBox.Right - 25, copyBox.Y + 9.5f, 15, 15), Color.FromArgb(6, 18, 26));
            ui.EndRise();
        }
    }
}
