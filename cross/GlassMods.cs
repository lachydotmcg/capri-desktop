using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class GlassModsHost
    {
        internal Func<List<Mod>> All;
        internal Action Import, Browse, Folder, Update, ResetColours, Animations;
        internal Action<Mod> Switch, Remove, Plugin;
        internal Action<int, string> Colour;
        internal Func<string> Says, UpdateText;
        internal Func<bool> UpdateBusy;
        internal Func<string[]> Colours;
    }

    internal sealed class GlassMods : GlassPage
    {
        private static readonly GlassFont head = new GlassFont(GlassFace.Rajdhani, 700, 22, .08f, 28, true);
        private static readonly GlassFont count = new GlassFont(GlassFace.Rajdhani, 700, 15, 0, 19, true);
        private static readonly GlassFont mono = new GlassFont(GlassFace.Mono, 400, 11.5f, 0, 15.525f, false);
        private static readonly GlassFont tile = new GlassFont(GlassFace.Rajdhani, 700, 9.5f, .12f, 9.5f, true);
        private static readonly GlassFont title = new GlassFont(GlassFace.Rajdhani, 700, 16, .06f, 21, true);
        private static readonly GlassFont tag = new GlassFont(GlassFace.Rajdhani, 700, 11, .18f, 11, true);
        private static readonly Color red = Color.FromArgb(255, 95, 88), cyan = Color.FromArgb(94, 240, 246), ink = Color.FromArgb(255, 138, 132);
        private static readonly Color faint = Color.FromArgb(201, 116, 111), rose = Color.FromArgb(255, 93, 102);
        private static readonly GlassGradient stripes = GlassGradient.Stripes(135, Color.FromArgb(18, 255, 95, 88), 2, 7);
        private static readonly GlassGradient strip = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(140, 44, 10, 16)), new GlassStop(1, Color.FromArgb(184, 14, 5, 8)));
        private static readonly string[] colourNames = { "HAIR", "ACCENTS", "EYES", "EDGES", "BODY" };
        private const int Tiles = 8;

        private GlassModsHost host;
        private GlassAnim anim;
        private List<Mod> installed = new List<Mod>(), plugs = new List<Mod>(), seen;
        private string search = "", selected, armed, typed;
        private bool wantSearch;
        private int signature = int.MinValue, plugFirst, colour = -1;
        private double enterAt = double.NaN, armedUntil = double.NegativeInfinity, pollUntil = double.NegativeInfinity;
        private float enterDir = 1;

        public override string Title { get { return "MODS"; } }

        private GlassModsHost Host
        {
            get
            {
                if (host == null && Window != null && Window.Capri != null) host = Make(Window.Capri);
                return host;
            }
        }

        private static GlassModsHost Make(Pet capri)
        {
            Mainframe old = capri.GlassModel;
            return new GlassModsHost
            {
                All = delegate { return old.GlassModsAll; },
                Import = old.GlassModsImport, Browse = old.GlassModsBrowse, Folder = old.GlassModsFolder, Update = old.GlassModsUpdate,
                ResetColours = old.GlassModsResetColours, Animations = old.GlassModsAnimations,
                Switch = old.GlassModsSwitch, Remove = old.GlassModsRemove, Plugin = old.GlassModsPlugin, Colour = old.GlassModsColour,
                Says = delegate { return old.GlassModsSays; }, UpdateText = delegate { return old.GlassModsUpdateText; },
                UpdateBusy = delegate { return old.GlassModsUpdateBusy; },
                Colours = delegate { return old.GlassModsColours; }
            };
        }

        private int Sign(List<Mod> all)
        {
            int sum = all.Count;
            for (int i = 0; i < all.Count; i++)
            {
                Mod mod = all[i];
                sum = sum * 31 + (mod.On ? 1 : 0) + (mod.Changed ? 2 : 0) + mod.GetHashCode();
            }
            return sum * 31 + search.GetHashCode();
        }

        private void Refresh()
        {
            GlassModsHost h = Host;
            if (h == null) return;
            List<Mod> all = h.All();
            int sign = Sign(all);
            if (sign == signature && ReferenceEquals(all, seen)) return;
            signature = sign;
            seen = all;
            installed = new List<Mod>();
            plugs = new List<Mod>();
            string[] words = search.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (Mod mod in all)
            {
                if (mod.Plugin) { plugs.Add(mod); continue; }
                string named = (mod.File.Name ?? "") + " " + (mod.File.Author ?? "");
                bool fits = true;
                foreach (string word in words) if (named.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) fits = false;
                if (fits) installed.Add(mod);
            }
            plugs = Mods.PluginsOf(plugs);
            if (plugFirst >= plugs.Count) plugFirst = 0;
            if (installed.Count == 0) selected = null;
            else if (selected == null || installed.FindIndex(Is) < 0) selected = installed[0].File.Id;
        }

        private bool Is(Mod mod) { return mod.File.Id == selected; }

        private Mod Pick()
        {
            Refresh();
            return selected == null ? null : installed.Find(Is);
        }

        private void Flip(Mod mod, double now)
        {
            Host.Switch(mod);
            Done(now);
        }

        private bool Remove(double now)
        {
            Mod mod = Pick();
            if (mod == null) return false;
            if (armed != mod.File.Id || now >= armedUntil)
            {
                armed = mod.File.Id;
                armedUntil = now + 3000;
                return false;
            }
            armed = null;
            armedUntil = double.NegativeInfinity;
            Host.Remove(mod);
            Done(now);
            return true;
        }

        private void Done(double now)
        {
            signature = int.MinValue;
            pollUntil = now + 12000;
            if (Window != null) Window.Changed();
        }

        internal void FocusSearch()
        {
            wantSearch = true;
            if (Window != null) Window.Changed();
        }

        private void Start(GlassAnim to, double now, float dir)
        {
            anim = to;
            to.Play("mods.in", now);
            Refresh();
            for (int i = 0; i < installed.Count; i++) to.Play("mods.in.r" + i, now);
            enterDir = dir;
        }

        public override void Entered(int dir, double now)
        {
            enterAt = now;
            enterDir = dir == 0 ? 1 : dir;
            signature = int.MinValue;
            pollUntil = now + 2000;
        }

        public override void Left() { colour = -1; }

        public override bool Key(Keys key)
        {
            Keys code = key & Keys.KeyCode;
            if ((key & Keys.Control) != 0)
            {
                if (code != Keys.F) return false;
                FocusSearch();
                return true;
            }
            if (code == Keys.Escape && colour >= 0) { colour = -1; return true; }
            if (code != Keys.Up && code != Keys.Down) return false;
            Refresh();
            int at = installed.FindIndex(Is) + (code == Keys.Down ? 1 : -1);
            if (at < 0 || at >= installed.Count) return true;
            selected = installed[at].File.Id;
            if (Window != null) Window.Changed();
            return true;
        }

        public override bool Moving(double now)
        {
            return anim != null && anim.Moving(now);
        }

        public override float AmbientFps(double now)
        {
            GlassModsHost h = Host;
            return now < armedUntil || now < pollUntil || h != null && h.UpdateBusy() ? 8 : 1;
        }

        private static string Kind(Mod mod)
        {
            return mod.Code ? "CODE" : mod.Tool ? "TOOL" : mod.Skin ? "SKIN" : mod.Skill ? "SKILL" : mod.Pack != null ? "COMPANION" : "MOD";
        }

        private static string IconOf(Mod mod)
        {
            return mod.Code ? "code" : mod.Tool ? "files" : mod.Skin ? "skin" : mod.Skill ? "spark" : mod.Pack != null ? "you" : "mods";
        }

        private static Color HueOf(Mod mod)
        {
            return mod.Code ? Color.FromArgb(56, 176, 255) : mod.Skill ? Color.FromArgb(244, 214, 70) : mod.Tool ? cyan : Color.FromArgb(255, 79, 156);
        }

        private static string By(Mod mod)
        {
            return Kind(mod) + (string.IsNullOrEmpty(mod.File.Author) ? "" : " · by " + mod.File.Author);
        }

        internal static string About(Mod mod)
        {
            string flag = mod.Changed ? "CHANGED, approve it again. " : mod.Code ? "RUNS CODE. " : mod.Tool && mod.File.Recipe != null ? "TOOL, reads from " + string.Join(", ", mod.File.Recipe.Domains) + ". " : mod.Skin || mod.Skill ? "" : Mods.CompanionLabel(mod);
            string names = mod.Code || mod.File.WakeNames == null || mod.File.WakeNames.Length == 0 ? "" : " Names: " + string.Join(", ", mod.File.WakeNames);
            return (flag + (mod.File.Description ?? "") + names).Trim();
        }

        private static string PlugIcon(Mod mod)
        {
            switch (mod.File.Id)
            {
                case "notion": return "notion";
                case "linear": return "linear";
                case "todoist": return "todoist";
                case "github": return "github";
                case "atlassian": return "atlassian";
                case "monday": return "monday";
                case "miro": return "miro";
                case "mail":
                case "email":
                case "gmail":
                    {
                        ServiceLogo logo = Mods.PluginLogo(mod);
                        if (logo == ServiceLogo.ICloud) return "icloud";
                        if (logo == null && Mods.Builtin(mod, "mail") && MailTools.Ready) return "envelope";
                        return "gmail";
                    }
                case "cloudflare-docs": return "cloudflare";
                case "context7": return "context7";
                default: return "mods";
            }
        }

        public override void Draw(GlassUi ui, double now)
        {
            anim = ui.Anim;
            GlassModsHost h = Host;
            if (h == null) return;
            if (!double.IsNaN(enterAt)) { Start(ui.Anim, enterAt, enterDir); enterAt = double.NaN; }
            Refresh();
            GlassCanvas g = ui.G;
            float dir = enterDir;
            string key = "mods.in";

            int plugRows = Math.Min(2, Math.Max(1, (plugs.Count + 3) / 4));
            float installedY = 105.5f + plugRows * 64 + 7;

            ui.BeginRise(key, 0, dir, GlassMoves.RiseX);
            bool busy = h.UpdateBusy();
            string[] labels = { "IMPORT MOD", "BROWSE MODS", "MODS FOLDER", (busy ? "WAIT" : h.UpdateText()).ToUpperInvariant() };
            string[] ids = { "mods.import", "mods.browse", "mods.folder", "mods.update" };
            float bx = 0;
            for (int i = 0; i < 4; i++)
            {
                float bw = ui.ButtonFit(labels[i], GlassButton.ObSmall);
                if (ui.Button(ids[i], new RectangleF(bx, 0, bw, 30), labels[i], GlassButton.ObSmall))
                {
                    if (i == 0) { h.Import(); Done(now); }
                    else if (i == 1) { h.Browse(); Done(now); }
                    else if (i == 2) { h.Folder(); Done(now); }
                    else if (!busy) { h.Update(); Done(now); }
                }
                bx += bw + 8;
            }
            ui.EndRise();

            ui.BeginRise(key, 1, dir, GlassMoves.RiseX);
            string says = h.Says();
            if (!string.IsNullOrEmpty(says)) g.Text(says, mono, Trouble(says) ? rose : cyan, new RectangleF(0, 38, 438, 15.5f), GlassAlign.Left, 1, true);
            else g.Text("Code mods can reach your whole PC. Only trusted ones.", mono, faint, new RectangleF(0, 38, 438, 15.5f), GlassAlign.Left, 1, true);
            ui.EndRise();

            ui.BeginRise(key, 2, dir, GlassMoves.RiseX);
            g.Text("PLUG-INS", head, red, 0, 66.5f);
            g.Text("[" + plugs.Count + "]", count, cyan, 106.4f, 71);
            if (ui.Button("mods.animations", new RectangleF(250, 68, 88, 26), "ANIMATIONS", GlassButton.KSmall)) { h.Animations(); Done(now); }
            ui.EndRise();

            ui.BeginRise(key, 3, dir, GlassMoves.RiseX);
            DrawPlugs(ui, g, now);
            ui.EndRise();

            ui.BeginRise(key, 4, dir, GlassMoves.RiseX);
            g.Text("INSTALLED", head, red, 0, installedY);
            g.Text("[" + installed.Count + "]", count, cyan, 119.9f, installedY + 4.5f);
            bool submitted;
            if (wantSearch) { ui.Focus = "mods.search"; wantSearch = false; }
            string looked = ui.Field("mods.search", new RectangleF(200, installedY + 1, 238, 26), search, "Search mods", true, out submitted);
            if (looked != search) { search = looked ?? ""; signature = int.MinValue; }
            ui.EndRise();

            ui.BeginRise(key, 5, dir, GlassMoves.RiseX);
            DrawList(ui, g, now, installedY);
            ui.EndRise();

            ui.BeginRise(key, 6, dir, GlassMoves.RiseX);
            DrawStrip(ui, g, now);
            DrawColours(ui, g, now);
            ui.EndRise();
        }

        private static bool Trouble(string says)
        {
            return says.StartsWith("Couldn't", StringComparison.Ordinal) || says.StartsWith("Skipped", StringComparison.Ordinal) || says.Contains("Nothing ran") || says.StartsWith("Wait for", StringComparison.Ordinal) || says.StartsWith("Answer the", StringComparison.Ordinal);
        }

        private void DrawPlugs(GlassUi ui, GlassCanvas g, double now)
        {
            if (plugs.Count == 0)
            {
                g.Text("No plug-ins yet. Import mod takes one.", mono, faint, new RectangleF(0, 111, 438, 15.5f), GlassAlign.Left, 1, true);
                return;
            }
            int shown = Math.Min(Tiles, plugs.Count - plugFirst);
            bool full = GlassUi.Full;
            for (int i = 0; i < shown; i++)
            {
                Mod mod = plugs[plugFirst + i];
                RectangleF box = new RectangleF((i % 4) * 111.5f, 105.5f + (i / 4) * 64, 103.5f, 56);
                string id = "mods.plug." + mod.File.Id;
                bool hit = ui.Hit(id, box);
                float hover = ui.HoverT(id, GlassMoves.LightMs);
                float press = full ? ui.PressT(id) : 0;
                float lift = full ? GlassMoves.HoverY * (1 - press) * ui.Anim.Value(id + ".l", ui.IsHot(id) ? 1f : 0f, GlassMoves.BounceMs, GlassEase.Back, GlassKind.Move, now) : 0;
                float scale = 1 - (1 - GlassMoves.SmallPunch) * press;
                g.Save();
                if (lift != 0) g.Translate(0, lift);
                if (scale != 1) g.ScaleAt(scale, scale, box.X + box.Width / 2, box.Y + box.Height / 2);
                g.Fill(box, Color.FromArgb(140, 30, 6, 10));
                g.Fill(box, stripes, box);
                Color rim = mod.On ? Color.FromArgb((int)(153 + 102 * hover), cyan) : Color.FromArgb((int)(77 + 100 * hover), red);
                g.Inset(box, rim, 1);
                GlassIcons.Original(g, PlugIcon(mod), new RectangleF(box.X + 40.8f, box.Y + 9.3f, 22, 22), ink);
                g.Text(mod.File.Name, tile, ink, new RectangleF(box.X + 4, box.Y + 37.3f, box.Width - 8, 10), GlassAlign.Center, 1, true);
                g.Restore();
                if (hit) { Host.Plugin(mod); Done(now); }
            }
            if (plugs.Count > Tiles && ui.Button("mods.more", new RectangleF(190, 68, 56, 26), "MORE", GlassButton.Link))
                plugFirst = plugFirst + Tiles >= plugs.Count ? 0 : plugFirst + Tiles;
        }

        private static GlassHue HueFor(Mod mod)
        {
            return mod.Code ? GlassHue.Blue : mod.Skill ? GlassHue.Gold : mod.Tool ? GlassHue.Cyan : GlassHue.Pink;
        }

        private void DrawList(GlassUi ui, GlassCanvas g, double now, float installedY)
        {
            RectangleF box = new RectangleF(-6, installedY + 33, 450, 573.5f - (installedY + 33));
            if (installed.Count == 0)
            {
                g.Text(search.Length > 0 ? "No mods match." : "No mods yet. Import a " + Mods.Extension + " file.", mono, faint, new RectangleF(0, installedY + 44.5f, 438, 15.5f), GlassAlign.Left, 1, true);
                return;
            }
            bool full = GlassUi.Full;
            float total = installed.Count * 50;
            float scroll = ui.BeginScroll("mods.list", box, Math.Max(total, box.Height));
            for (int i = 0; i < installed.Count; i++)
            {
                Mod mod = installed[i];
                float y = 6 + i * 50;
                if (y - scroll > box.Height || y + 44 - scroll < 0) continue;
                RectangleF row = new RectangleF(6, y, 438, 44);
                float r = full ? ui.Anim.Run("mods.in.r" + i, GlassMoves.RowDelay(i, ui.Booting), GlassMoves.UpMs, now) : 1;
                bool posed = r >= 0 && r < 1;
                if (posed) ui.BeginPose(GlassMoves.Up(r), row);
                if (ui.ModRow("mods.row." + mod.File.Id, row, IconOf(mod), HueFor(mod), (mod.File.Name ?? "") + (string.IsNullOrEmpty(mod.File.Version) ? "" : " v" + mod.File.Version), By(mod), mod.File.Id == selected)) selected = mod.File.Id;
                RectangleF check = new RectangleF((mod.On ? 382.1f : 376.5f) + 6, y + 14, mod.On ? 43.9f : 49.6f, 16);
                if (ui.Check("mods.on." + mod.File.Id, check, mod.On ? "ON" : "OFF", mod.On))
                {
                    bool on = mod.On;
                    selected = mod.File.Id;
                    Flip(mod, now);
                    Mod after = Host.All().Find(delegate(Mod one) { return one.File.Id == selected; });
                    if (after != null && after.On != on) ui.SwitchSound(!on);
                }
                if (posed) ui.EndPose();
            }
            ui.EndScroll();
        }

        private void DrawStrip(GlassUi ui, GlassCanvas g, double now)
        {
            RectangleF box = new RectangleF(0, 585.5f, 438, 75.2f);
            GlassPath shape = GlassPath.CutTopLeft(box, 10);
            g.Fill(shape, strip, box);
            g.Fill(GlassPath.RimTopLeft(box, 10, 1), Color.FromArgb(140, 255, 95, 88));
            Mod mod = Pick();
            if (mod == null) return;
            string name = (mod.File.Name ?? "").ToUpperInvariant();
            float width = Math.Min(150, g.Measure(name, title, 100000, 1).Width);
            g.Text(name, title, red, new RectangleF(14, 594.5f, 150, 21), GlassAlign.Left, 1, true);
            bool starter = mod.Starter;
            bool sure = armed == mod.File.Id && now < armedUntil;
            float removeW = starter ? 0 : Math.Max(ui.ButtonFit("REMOVE", GlassButton.KRed), ui.ButtonFit("SURE?", GlassButton.KRed));
            float removeX = 430 - removeW;
            float at = 14 + width + 8;
            string type = By(mod).ToUpperInvariant();
            float room = removeX - 8 - at;
            bool under = g.Measure(type, tag, 100000, 1).Width > room;
            if (under) g.Text(type, tag, HueOf(mod), new RectangleF(14, 614.5f, 412, 11), GlassAlign.Left, 1, true);
            else g.Text(type, tag, HueOf(mod), new RectangleF(at, 601.5f, Math.Max(10, room), 11), GlassAlign.Left, 1, true);
            g.Text(About(mod), mono, ink, new RectangleF(14, under ? 627.5f : 619.5f, 412, 31.2f), GlassAlign.Left, 2, true);
            if (!starter && ui.Button("mods.remove", new RectangleF(removeX, 591, removeW, 22), sure ? "SURE?" : "REMOVE", GlassButton.KRed)) Remove(now);
        }

        private void DrawColours(GlassUi ui, GlassCanvas g, double now)
        {
            string[] colours = Host.Colours();
            if (colour >= 0)
            {
                DrawColourField(ui, g, now, colours);
                return;
            }
            for (int i = 0; i < colourNames.Length; i++)
            {
                RectangleF box = new RectangleF(i * 59, 668, 56, 24);
                string id = "mods.colour." + i;
                bool hit = ui.Hit(id, box);
                float hover = ui.HoverT(id, GlassMoves.RowLightMs);
                g.Fill(box, Color.FromArgb(140, 30, 6, 10));
                g.Inset(box, Color.FromArgb((int)(77 + 100 * hover), red), 1);
                g.Fill(new RectangleF(box.X + 1, box.Bottom - 5, box.Width - 2, 4), Swatch(colours, i));
                g.Text(colourNames[i], tile, ink, new RectangleF(box.X, box.Y + 5, box.Width, 10), GlassAlign.Center, 1, true);
                if (hit)
                {
                    colour = i;
                    typed = Shown(colours, i);
                    ui.Focus = "mods.hex";
                    if (Window != null) Window.Changed();
                }
            }
            if (ui.Button("mods.reset", new RectangleF(300, 668, 80, 24), "RESET", GlassButton.KSmall)) { Host.ResetColours(); Done(now); }
        }

        private void DrawColourField(GlassUi ui, GlassCanvas g, double now, string[] colours)
        {
            RectangleF chip = new RectangleF(0, 668, 70, 24);
            g.Fill(chip, Color.FromArgb(140, 30, 6, 10));
            g.Inset(chip, Color.FromArgb(177, red), 1);
            g.Fill(new RectangleF(chip.X + 1, chip.Bottom - 5, chip.Width - 2, 4), Parse(typed) ?? Swatch(colours, colour));
            g.Text(colourNames[colour], tile, ink, new RectangleF(chip.X, chip.Y + 5, chip.Width, 10), GlassAlign.Center, 1, true);
            bool submitted;
            string got = ui.Field("mods.hex", new RectangleF(78, 667, 160, 26), typed ?? "", ArtColors.Usual[colour], false, out submitted);
            if (got != typed) typed = got;
            bool save = ui.Button("mods.hex.save", new RectangleF(246, 668, 64, 24), "SAVE", GlassButton.KSmall);
            bool cancel = ui.Button("mods.hex.cancel", new RectangleF(316, 668, 80, 24), "CANCEL", GlassButton.KSmall);
            if (submitted || save)
            {
                Host.Colour(colour, (typed ?? "").Trim());
                colour = -1;
                Done(now);
            }
            else if (cancel)
            {
                colour = -1;
                if (Window != null) Window.Changed();
            }
        }

        private static string Shown(string[] colours, int i)
        {
            return colours != null && i < colours.Length && colours[i] != null ? colours[i] : ArtColors.Usual[i];
        }

        private static Color Swatch(string[] colours, int i)
        {
            return Parse(Shown(colours, i)) ?? Color.Black;
        }

        private static Color? Parse(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return null;
            string text = hex.Trim().TrimStart('#');
            if (text.Length != 6) return null;
            int value;
            if (!int.TryParse(text, System.Globalization.NumberStyles.HexNumber, null, out value)) return null;
            return Color.FromArgb(255, (value >> 16) & 255, (value >> 8) & 255, value & 255);
        }
    }
}
