using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class GlassSettings : GlassPage
    {
        internal static Func<List<GlassRow>> QuickRows;
        internal const string SearchId = "set.search";

        private enum View { Index, Section, Setup }

        private sealed class Item
        {
            internal GlassRow Row;
            internal string Head;
            internal float Y, H;
        }

        private sealed class Hit
        {
            internal GlassRow Row;
            internal GlassSection Section;
            internal int Score, Order;
        }

        private const float RowH = 37, HeadH = 38, MaxShown = 40;
        private static readonly Color Ink = Color.FromArgb(255, 138, 132);
        private static readonly Color Red = Color.FromArgb(255, 95, 88);
        private static readonly Color Cyan = Color.FromArgb(94, 240, 246);
        private static readonly Color Gold = Color.FromArgb(244, 214, 70);
        private static readonly Color Mute = Color.FromArgb(201, 116, 111);
        private static readonly Color Tag = Color.FromArgb(232, 66, 63);

        private static readonly GlassFont fSections = new GlassFont(GlassFace.Rajdhani, 700, 20, 0.08f, 26, true);
        private static readonly GlassFont fCount = new GlassFont(GlassFace.Rajdhani, 700, 14, 0.04f, 19, true);
        private static readonly GlassFont fSecCount = new GlassFont(GlassFace.Rajdhani, 700, 15, 0.04f, 19, true);
        private static readonly GlassFont fName = new GlassFont(GlassFace.Rajdhani, 700, 22, 0.06f, 28, true);
        private static readonly GlassFont fStripTitle = new GlassFont(GlassFace.Rajdhani, 700, 17, 0.05f, 22, true);
        private static readonly GlassFont fStripValue = new GlassFont(GlassFace.Rajdhani, 700, 15, 0.06f, 19, true);
        private static readonly GlassFont fStripTag = new GlassFont(GlassFace.Rajdhani, 600, 11, 0.18f, 12.1f, true);
        private static readonly GlassFont fMono = new GlassFont(GlassFace.Mono, 400, 12, 0, 15.6f, false);
        private static readonly GlassFont fSt = new GlassFont(GlassFace.Mono, 400, 12.5f, 0, 13, false);
        private static readonly GlassFont fNote = new GlassFont(GlassFace.Mono, 400, 11.5f, 0, 12, false);
        private static readonly GlassFont fLabel = new GlassFont(GlassFace.Rajdhani, 600, 15, 0.06f, 15, false);
        private static readonly GlassFont fValue = new GlassFont(GlassFace.Rajdhani, 700, 14, 0.12f, 14, true);
        private static readonly GlassFont fSub = new GlassFont(GlassFace.Rajdhani, 700, 18, 0.1f, 18, true);
        private static readonly GlassFont fBand = new GlassFont(GlassFace.Rajdhani, 700, 10, 0.16f, 10, true);
        private static readonly GlassFont fBandKey = new GlassFont(GlassFace.Rajdhani, 700, 11, 0.14f, 11, true);
        private static readonly GlassFont fSmall = new GlassFont(GlassFace.Title, 700, 10, 0.12f, 10, true);
        private static readonly GlassFont fAdv = new GlassFont(GlassFace.Rajdhani, 700, 9, 0.16f, 11, true);

        private static readonly string[] BrainRows = { "brain_refresh", "spend", "brain_setup", "model" };
        private static readonly string[] CardRows = { "brain_change", "voice_mode", "custom_voice_setup", "voice_guide" };

        private View view = View.Index;
        private GlassSection open;

        internal string OpenId { get { return open == null ? null : open.Id; } }
        private string query = "", sel = "", wantFocus, scanKey = "set.in.0", resKey = "set.res.0", hitsFor;
        private int plays;
        private float scanDir = 1;
        private bool restart = true, scrollSel, wantSearch, moved;
        private GlassUi last;
        private PointF prevMouse = new PointF(-1, -1);
        private string hoverSection;
        private List<GlassRow> quick;
        private List<Hit> hits = new List<Hit>();
        private readonly Dictionary<string, string> edits = new Dictionary<string, string>();
        private readonly Dictionary<string, int> sides = new Dictionary<string, int>();
        private readonly Dictionary<GlassBandButton, GlassRow> bandRows = new Dictionary<GlassBandButton, GlassRow>();
        private Mainframe model;
        private Pet capri;
        private Action poke;
        private double synced = double.NegativeInfinity;

        public override string Title { get { return "SETTINGS"; } }

        private Mainframe Model
        {
            get
            {
                if (model == null && Window != null && Window.Capri != null)
                {
                    capri = Window.Capri;
                    model = capri.GlassModel;
                }
                return model;
            }
        }

        private List<GlassSection> Sections()
        {
            Mainframe old = Model;
            return old == null ? new List<GlassSection>() : old.GlassSections();
        }

        private bool Adv { get { Mainframe old = Model; return old != null && old.GlassAdvanced; } }

        private void Ask()
        {
            Mainframe old = Model;
            if (old != null) old.Sync();
            if (Window != null) Window.Changed();
        }

        private void Fresh(double now)
        {
            Mainframe old = Model;
            if (old == null || now - synced < 250 && now >= synced) return;
            synced = now;
            old.GlassRefresh();
        }

        internal void FocusSearch()
        {
            view = View.Index;
            open = null;
            wantSearch = true;
            restart = true;
            Ask();
        }

        internal string Mode { get { return view == View.Index ? (query.Trim().Length > 0 ? "search" : "index") : view == View.Setup ? "setup" : open.Id; } }

        internal string Query { get { return query; } set { query = value ?? ""; hitsFor = null; } }

        internal void OpenSection(string id)
        {
            foreach (GlassSection one in Sections()) if (one.Id == id) { Enter(one); return; }
        }

        private void Enter(GlassSection section)
        {
            if (section.Id == "setup") { view = View.Setup; open = section; }
            else
            {
                view = View.Section;
                open = section;
                if (section.Advanced && !Adv && Model != null) Model.FlipGlassAdvanced();
            }
            query = "";
            sel = "";
            scanDir = 1;
            restart = true;
            Ask();
        }

        private void Leave()
        {
            view = View.Index;
            open = null;
            sel = "";
            scanDir = -1;
            restart = true;
            Ask();
        }

        public override void Entered(int dir, double now)
        {
            scanDir = dir == 0 ? 1 : dir;
            restart = true;
            synced = double.NegativeInfinity;
            if (Model == null || capri == null) return;
            if (poke == null) poke = delegate { if (Window != null) Window.Changed(); };
            capri.SettingsChanged -= poke;
            capri.SettingsChanged += poke;
        }

        public override void Left()
        {
            edits.Clear();
            if (capri != null && poke != null) capri.SettingsChanged -= poke;
        }

        public override bool Moving(double now) { return last != null && (restart || last.Anim.Moving(now)); }

        public override float AmbientFps(double now) { return view == View.Index && query.Trim().Length == 0 ? 0 : 2; }

        public override bool Main()
        {
            if (view != View.Index) return false;
            foreach (GlassSection one in Sections()) if (one.Id == "setup") { Enter(one); return true; }
            return false;
        }

        public override bool Key(Keys key)
        {
            Keys code = key & Keys.KeyCode;
            if ((key & Keys.Control) != 0)
            {
                if (code != Keys.F) return false;
                FocusSearch();
                return true;
            }
            bool editing = last != null && last.Focus != null && last.Focus.EndsWith(".f", StringComparison.Ordinal);
            if (last != null && last.Focus == SearchId)
            {
                if (code == Keys.Escape && query.Length > 0) { query = ""; hitsFor = null; Ask(); return true; }
                return false;
            }
            if (code == Keys.Escape)
            {
                if (query.Length > 0) { query = ""; hitsFor = null; Ask(); return true; }
                if (view != View.Index) { Leave(); return true; }
                return false;
            }
            if (code == Keys.Back && !editing && view != View.Index) { Leave(); return true; }
            if (editing) return false;
            if (code == Keys.Up || code == Keys.Down) return Move(code == Keys.Down ? 1 : -1);
            if (code == Keys.Space && view != View.Index)
            {
                GlassRow row = Selected();
                if (row != null && row.Flip != null && row.Options().Length == 2 && row.Kind == "pick")
                {
                    bool on = row.On != null && row.On();
                    row.Flip();
                    if (row.On != null && row.On() != on) last.SwitchSound(!on);
                    Ask();
                    return true;
                }
            }
            if (view == View.Index && query.Length == 0 && (code == Keys.Left || code == Keys.Right)) return Move(code == Keys.Right ? 1 : -1);
            return false;
        }

        private GlassRow Selected()
        {
            if (sel.Length == 0) return null;
            if (view == View.Setup && open != null) return open.Rows.Find(row => row.Id == sel && row.Shown());
            foreach (Item item in Items())
                if (item.Row != null && item.Row.Id == sel) return item.Row;
            return null;
        }

        private bool Move(int by)
        {
            if (view == View.Index && query.Length == 0)
            {
                List<GlassSection> tiles = Tiles();
                if (tiles.Count == 0) return false;
                int at = tiles.FindIndex(delegate(GlassSection one) { return one.Id == sel; });
                at = at < 0 ? (by > 0 ? 0 : tiles.Count - 1) : Math.Max(0, Math.Min(tiles.Count - 1, at + by));
                sel = tiles[at].Id;
                wantFocus = "set.tile." + sel;
                Ask();
                return true;
            }
            List<Item> items = Items();
            int index = items.FindIndex(delegate(Item one) { return one.Row != null && one.Row.Id == sel; });
            int next = index;
            do { next += by; } while (next >= 0 && next < items.Count && items[next].Row == null);
            if (next < 0 || next >= items.Count) next = index < 0 ? FirstRow(items) : index;
            if (next < 0 || next >= items.Count) return false;
            sel = items[next].Row.Id;
            wantFocus = ControlId(items[next].Row);
            scrollSel = true;
            Ask();
            return true;
        }

        private static int FirstRow(List<Item> items)
        {
            for (int i = 0; i < items.Count; i++) if (items[i].Row != null) return i;
            return -1;
        }

        private static string ControlId(GlassRow row)
        {
            string id = "set.r." + row.Id;
            switch (row.Kind)
            {
                case "field":
                case "fieldw": return id + ".f";
                case "timer": return id + ".p";
                case "pair": return id + ".c0";
                default: return id + ".c";
            }
        }

        private List<GlassSection> Tiles()
        {
            List<GlassSection> tiles = new List<GlassSection>();
            foreach (GlassSection one in Sections()) if (one.Id != "setup" && (CountOf(one, true) > 0 || one.Band.Exists(band => band.Shown == null || band.Shown()))) tiles.Add(one);
            return tiles;
        }

        private List<GlassRow> QuickOf(GlassSection section)
        {
            bool games = Sections().Exists(one => one.Id == "games");
            return section.Id == (games ? "games" : "habits") ? quick : null;
        }

        private bool Visible(GlassRow row, bool all)
        {
            return row.Shown() && (all || !row.Advanced || Adv);
        }

        private int CountOf(GlassSection section, bool adv)
        {
            int n = 0;
            foreach (GlassRow row in section.Rows) if (row.Shown() && (adv || !row.Advanced)) n++;
            List<GlassRow> more = QuickOf(section);
            if (more != null) foreach (GlassRow row in more) if (row.Shown() && (adv || !row.Advanced)) n++;
            return n;
        }

        private List<Item> Items()
        {
            List<Item> items = new List<Item>();
            float y = 0;
            if (view == View.Section && open != null)
            {
                foreach (GlassRow row in open.Rows) if (Visible(row, false)) { items.Add(new Item { Row = row, Y = y, H = RowH }); y += RowH; }
                List<GlassRow> more = QuickOf(open);
                if (more != null && more.Count > 0)
                {
                    List<GlassRow> shown = more.FindAll(delegate(GlassRow row) { return Visible(row, false); });
                    if (shown.Count > 0)
                    {
                        items.Add(new Item { Head = "QUICK TOOLS", Y = y, H = HeadH });
                        y += HeadH;
                        foreach (GlassRow row in shown) { items.Add(new Item { Row = row, Y = y, H = RowH }); y += RowH; }
                    }
                }
            }
            else if (view == View.Index && query.Trim().Length > 0)
            {
                GlassSection group = null;
                foreach (Hit hit in Ranked())
                {
                    if (!hit.Row.Shown()) continue;
                    if (hit.Section != group)
                    {
                        group = hit.Section;
                        items.Add(new Item { Head = group.Name, Y = y, H = HeadH });
                        y += HeadH;
                    }
                    items.Add(new Item { Row = hit.Row, Y = y, H = RowH });
                    y += RowH;
                }
            }
            return items;
        }

        private List<Hit> Ranked()
        {
            if (hitsFor == query) return hits;
            hitsFor = query;
            List<Hit> found = new List<Hit>();
            int order = 0;
            Mainframe old = Model;
            foreach (GlassSection section in Sections())
            {
                List<GlassRow> all = new List<GlassRow>(section.Rows);
                foreach (GlassBandButton band in section.Band)
                {
                    GlassRow row;
                    if (!bandRows.TryGetValue(band, out row))
                    {
                        GlassBandButton one = band;
                        row = new GlassRow { Id = "band." + section.Id + "." + band.Label, Label = band.Label, Kind = "act", Hint = section.Name + " " + band.Label };
                        row.Value = delegate { return one.Label; };
                        row.Button = row.Value;
                        row.Press = one.Press;
                        row.Shown = one.Shown;
                        row.Dimmed = one.Dimmed;
                        bandRows[band] = row;
                    }
                    all.Add(row);
                }
                List<GlassRow> more = QuickOf(section);
                if (more != null) all.AddRange(more);
                foreach (GlassRow row in all)
                {
                    int score = Mainframe.GlassRank(old, row.Label, section.Id == "setup" ? "SET ONCE" : section.Name, row.Hint, query);
                    if (score > 0) found.Add(new Hit { Row = row, Section = section, Score = score, Order = order });
                    order++;
                }
            }
            found.Sort(delegate(Hit one, Hit other) { return one.Score != other.Score ? other.Score.CompareTo(one.Score) : one.Order.CompareTo(other.Order); });
            if (found.Count > MaxShown) found.RemoveRange((int)MaxShown, found.Count - (int)MaxShown);
            Dictionary<GlassSection, int> best = new Dictionary<GlassSection, int>();
            foreach (Hit hit in found) if (!best.ContainsKey(hit.Section)) best[hit.Section] = best.Count;
            found.Sort(delegate(Hit one, Hit other)
            {
                int a = best[one.Section], b = best[other.Section];
                if (a != b) return a.CompareTo(b);
                return one.Score != other.Score ? other.Score.CompareTo(one.Score) : one.Order.CompareTo(other.Order);
            });
            hits = found;
            return hits;
        }

        internal List<string> Found(string asked)
        {
            Query = asked;
            List<string> names = new List<string>();
            foreach (Hit hit in Ranked()) names.Add(hit.Row.Id);
            return names;
        }

        private static GlassHue HueOf(string hue)
        {
            switch (hue)
            {
                case "gd": return GlassHue.Gold;
                case "bl": return GlassHue.Blue;
                case "pk": return GlassHue.Pink;
                case "rs": return GlassHue.Rose;
                default: return GlassHue.Cyan;
            }
        }

        private static float Wide(GlassUi ui, string text, GlassFont font)
        {
            return string.IsNullOrEmpty(text) ? 0 : ui.G.Measure(text, font, 2000, 1).Width;
        }

        private bool BeginUp(GlassUi ui, double now, float delay)
        {
            if (!GlassUi.Full) return false;
            float t = ui.Anim.Run(view == View.Index && query.Trim().Length > 0 ? resKey : scanKey, delay, GlassMoves.UpMs, now);
            if (t < 0 || t >= 1) return false;
            GlassPose pose = GlassMoves.Up(t);
            ui.G.Save();
            ui.G.Translate(pose.X, pose.Y);
            ui.G.PushOpacity(pose.Opacity);
            return true;
        }

        private static void EndUp(GlassUi ui, bool on)
        {
            if (!on) return;
            ui.G.Pop();
            ui.G.Restore();
        }

        public override void Draw(GlassUi ui, double now)
        {
            last = ui;
            Fresh(now);
            quick = QuickRows == null ? null : QuickRows();
            if (restart)
            {
                restart = false;
                plays++;
                scanKey = "set.in." + plays;
                ui.Anim.Play(scanKey, now);
            }
            if (wantFocus != null) { ui.Focus = wantFocus; wantFocus = null; }
            if (wantSearch) { ui.Focus = SearchId; wantSearch = false; }
            moved = ui.Mouse != prevMouse;
            prevMouse = ui.Mouse;
            if (view == View.Index) DrawIndex(ui, now);
            else if (view == View.Section) DrawSection(ui, now);
            else DrawSetup(ui, now);
        }


        private void DrawIndex(GlassUi ui, double now)
        {
            List<GlassSection> sections = Sections();
            bool on = Adv;
            ui.BeginRise(scanKey, 0, scanDir, GlassMoves.RiseX);
            bool submitted;
            string text = ui.Field(SearchId, new RectangleF(0, 0, 438, 36), query, "Search settings", true, out submitted);
            ui.EndRise();
            if (text != query)
            {
                if (query.Trim().Length == 0 && text.Trim().Length > 0)
                {
                    plays++;
                    resKey = "set.res." + plays;
                    ui.Anim.Play(resKey, now);
                }
                query = text;
                sel = "";
                if (Window != null) Window.Changed();
            }
            bool searching = query.Trim().Length > 0;
            List<GlassSection> tiles = Tiles();
            ui.BeginRise(scanKey, 1, scanDir, GlassMoves.RiseX);
            if (searching)
            {
                List<Item> items = Items();
                int n = 0;
                foreach (Item item in items) if (item.Row != null) n++;
                ui.G.Text("RESULTS", fSections, Red, new RectangleF(0, 49, 160, 26), GlassAlign.Left, 1, false);
                ui.G.Text("[" + n + "]", fCount, Cyan, new RectangleF(Wide(ui, "RESULTS", fSections) + 9, 53, 60, 19), GlassAlign.Left, 1, false);
            }
            else
            {
                ui.G.Text("SECTIONS", fSections, Red, new RectangleF(0, 49, 160, 26), GlassAlign.Left, 1, false);
                ui.G.Text("[" + tiles.Count + "]", fCount, Cyan, new RectangleF(Wide(ui, "SECTIONS", fSections) + 9, 53, 60, 19), GlassAlign.Left, 1, false);
                if (ui.Check("set.adv", new RectangleF(343, 54, 95, 16), "ADVANCED", on)) FlipAdvanced(ui, on);
            }
            ui.EndRise();
            if (searching) { DrawResults(ui, now); return; }
            GlassSection setup = sections.Find(delegate(GlassSection one) { return one.Id == "setup"; });
            ui.BeginRise(scanKey, 2, scanDir, GlassMoves.RiseX);
            if (setup != null && ui.Setup("set.tile.setup", new RectangleF(0, 86, 438, 58), "SET ONCE", Summary(setup))) { ui.PageSound(); Enter(setup); }
            ui.EndRise();
            hoverSection = null;
            ui.BeginRise(scanKey, 3, scanDir, GlassMoves.RiseX);
            for (int i = 0; i < tiles.Count; i++)
            {
                GlassSection one = tiles[i];
                RectangleF box = new RectangleF((i % 3) * 148.67f, 154 + (i / 3) * 62, 140.7f, 54);
                bool up = BeginUp(ui, now, GlassMoves.RowDelay(i));
                bool dim = one.Advanced && !on;
                string id = "set.tile." + one.Id;
                if (ui.SectionTile(id, box, one.Icon, HueOf(one.Hue), one.Name, CountOf(one, one.Advanced || on), one.Advanced, dim)) { ui.PageSound(); Enter(one); }
                EndUp(ui, up);
                if (ui.IsHot(id) || ui.Focus == id) hoverSection = one.Id;
            }
            ui.EndRise();
            ui.BeginRise(scanKey, 5, scanDir, GlassMoves.RiseX);
            GlassSection hovered = hoverSection == null ? null : tiles.Find(delegate(GlassSection one) { return one.Id == hoverSection; });
            string line;
            string title = "Settings", tag = tiles.Count + " SECTIONS";
            if (hovered != null)
            {
                title = hovered.Name;
                tag = CountOf(hovered, hovered.Advanced || on) + " ROWS";
                line = hovered.Hint != null && hovered.Hint.Length > 0 ? hovered.Hint : "Open " + hovered.Name.ToLowerInvariant() + " settings.";
            }
            else line = IndexLine(tiles, on);
            Strip(ui, title, tag, on ? "ADVANCED" : "SIMPLE", line);
            ui.EndRise();
        }

        private string IndexLine(List<GlassSection> tiles, bool on)
        {
            string line = "Pick a section, or press Ctrl + F and type.";
            List<string> names = new List<string>();
            int extra = 0;
            foreach (GlassSection one in tiles)
            {
                extra += one.Advanced ? CountOf(one, true) : CountOf(one, true) - CountOf(one, false);
                if (one.Advanced) names.Add(one.Name);
            }
            if (on) return extra > 0 ? "Every row is showing. Untick ADVANCED to hide the " + extra + " rows most people never need." : line;
            if (names.Count == 0 && extra == 0) return line;
            string list = string.Join(", ", names.ToArray());
            return line + " Dim ones are ADVANCED: it adds " + (list.Length > 0 ? list + " and " : "") + extra + " rows in all.";
        }

        private static string Summary(GlassSection setup)
        {
            string brain = "", voice = "";
            foreach (GlassRow row in setup.Rows)
            {
                if (row.Id == "brain_change") brain = row.Value();
                else if (row.Id == "voice_mode") voice = row.Value();
            }
            if (string.IsNullOrEmpty(brain) && string.IsNullOrEmpty(voice)) return "Pick her brain and her voice";
            return (string.IsNullOrEmpty(brain) ? "No" : brain.ToUpperInvariant()) + " brain · " + (string.IsNullOrEmpty(voice) ? "No" : voice.ToUpperInvariant()) + " voice";
        }

        private const float SetupStripHeight = 47 + 2 * 15.6f;

        private void Strip(GlassUi ui, string title, string tag, string value, string hint, float minHeight = 0)
        {
            int lines = hint != null && hint.Length > 0 && ui.G.Measure(hint, fMono, 412, 2).Height > 20 ? 2 : 1;
            float h = Math.Max(minHeight, 47 + lines * 15.6f), y = GlassUi.Page.Height - h;
            ui.MiniCard(new RectangleF(0, y, 438, h));
            float tw = Wide(ui, title, fStripTitle);
            ui.G.Text(title, fStripTitle, Red, new RectangleF(14, y + 10, 300, 22), GlassAlign.Left, 1, true);
            ui.G.Text(tag, fStripTag, Tag, new RectangleF(14 + Math.Min(tw, 300) + 9, y + 17, 200, 12), GlassAlign.Left, 1, true);
            if (!string.IsNullOrEmpty(value)) ui.G.Text(value, fStripValue, Gold, new RectangleF(300, y + 12, 124, 19), GlassAlign.Right, 1, true);
            if (!string.IsNullOrEmpty(hint)) ui.G.Text(hint, fMono, Ink, new RectangleF(14, y + 36, 412, 31.2f), GlassAlign.Left, 2, true);
        }

        private void DrawResults(GlassUi ui, double now)
        {
            List<Item> items = Items();
            if (items.Count == 0)
            {
                ui.G.Text(Mainframe.NoSettingsMatch, fSections, Ink, new RectangleF(0, 120, 438, 26), GlassAlign.Center, 1, false);
                ui.G.Text(Mainframe.AskInstead, fMono, Mute, new RectangleF(0, 152, 438, 16), GlassAlign.Center, 1, false);
                Strip(ui, "Search", "0 FOUND", "", "Nothing matches that. Try a shorter word.");
                return;
            }
            DrawList(ui, now, items, "set.sc.search", new RectangleF(0, 86, 438, 545.4f), null);
            GlassRow row = Selected();
            Strip(ui, row == null ? "Search" : row.Label, row == null ? "" : SectionOf(row), row == null ? "" : row.Value(), row == null ? "Pick a row to see what it does." : StripHint(row));
        }

        private string SectionOf(GlassRow row)
        {
            foreach (Hit hit in Ranked()) if (hit.Row == row) return hit.Section.Name;
            return "";
        }

        private static string StripHint(GlassRow row)
        {
            string note = row.Note == null ? "" : row.Note();
            string hint = row.Hint ?? "";
            if (note.Length == 0 || hint.Contains(note)) return hint;
            return hint.Length == 0 ? note : hint + " " + note;
        }

        private void DrawSection(GlassUi ui, double now)
        {
            GlassSection section = open;
            if (section == null) { view = View.Index; return; }
            bool on = Adv;
            List<Item> items = Items();
            int count = 0;
            foreach (Item item in items) if (item.Row != null) count++;
            ui.BeginRise(scanKey, 0, scanDir, GlassMoves.RiseX);
            float backW = DrawBack(ui);
            float titleX = backW + 10;
            ui.G.Text(section.Name, fName, Red, new RectangleF(titleX, 1, 230, 28), GlassAlign.Left, 1, false);
            ui.G.Text("[" + count + "]", fSecCount, Cyan, new RectangleF(titleX + Wide(ui, section.Name, fName) + 10, 5, 60, 19), GlassAlign.Left, 1, false);
            if (ui.Check("set.adv", new RectangleF(343, 7, 95, 16), "ADVANCED", on)) FlipAdvanced(ui, on);
            ui.EndRise();
            float top = 40;
            List<GlassBandButton> band = section.Band.FindAll(delegate(GlassBandButton one) { return one.Shown == null || one.Shown(); });
            if (band.Count > 0 || !string.IsNullOrEmpty(section.BandNote))
            {
                ui.BeginRise(scanKey, 1, scanDir, GlassMoves.RiseX);
                float x = 0;
                for (int i = 0; i < band.Count; i++)
                {
                    GlassBandButton one = band[i];
                    string label = Upper(one.Label);
                    float w = Wide(ui, label, fBandKey) + 18 + 2;
                    bool dim = one.Dimmed != null && one.Dimmed();
                    if (dim) ui.G.PushOpacity(.45f);
                    if (ui.Button("set.band." + i, new RectangleF(x, 40, w, 24), label, GlassButton.ObSmall)) { one.Press(); Ask(); }
                    if (dim) ui.G.Pop();
                    x += w + 6;
                }
                if (!string.IsNullOrEmpty(section.BandNote)) ui.G.Text(section.BandNote, fBand, Mute, new RectangleF(x + 6, 47, 438 - x - 6, 10), GlassAlign.Right, 1, false);
                ui.EndRise();
                top = 74;
            }
            GlassRow row = Selected();
            if (row == null) { foreach (Item item in items) if (item.Row != null) { row = item.Row; break; } }
            float stripH = StripHeight(ui, row == null ? "" : StripHint(row));
            RectangleF box = new RectangleF(0, top, 438, GlassUi.Page.Height - stripH - 10 - top);
            ui.BeginRise(scanKey, 2, scanDir, GlassMoves.RiseX);
            DrawList(ui, now, items, "set.sc." + section.Id, box, section.Hint);
            ui.EndRise();
            row = Selected() ?? row;
            string line = row == null ? "" : StripHint(row);
            ui.BeginRise(scanKey, 3, scanDir, GlassMoves.RiseX);
            Strip(ui, row == null ? section.Name : row.Label, section.Name, row == null ? "" : Shorter(row), line);
            ui.EndRise();
        }

        private static string Shorter(GlassRow row)
        {
            if (row.Kind == "timer" && row.On != null && !row.On()) return "OFF";
            if (row.Kind == "act" || row.Kind == "danger" || row.Kind == "pair" || row.Kind == "field" || row.Kind == "fieldw") return "";
            string v = row.Value();
            if (row.Kind == "wide") return v == row.Label ? "" : v;
            return v;
        }

        private float StripHeight(GlassUi ui, string line)
        {
            int lines = line.Length > 0 && ui.G.Measure(line, fMono, 412, 2).Height > 20 ? 2 : 1;
            return 47 + lines * 15.6f;
        }

        private float DrawBack(GlassUi ui)
        {
            float bw = Math.Max(89, ui.ButtonFit("SETTINGS", GlassButton.KSmall) + 12);
            if (ui.BackButton("set.back", new RectangleF(0, 3, bw, 24), "SETTINGS")) Leave();
            return bw;
        }

        private void DrawList(GlassUi ui, double now, List<Item> items, string scrollId, RectangleF box, string hint)
        {
            float content = 0;
            foreach (Item item in items) content = item.Y + item.H;
            float hintH = 0;
            if (!string.IsNullOrEmpty(hint)) { hintH = 12 + 32.2f; content += hintH; }
            float w = content > box.Height ? 428 : 432;
            ui.BeginScroll(scrollId, box, content);
            int index = 0;
            foreach (Item item in items)
            {
                if (item.Row == null)
                {
                    bool upHead = BeginUp(ui, now, GlassMoves.RowDelay(index));
                    ui.G.Text(item.Head, fSub, Red, new RectangleF(10, item.Y + 12, w - 10, 18), GlassAlign.Left, 1, true);
                    EndUp(ui, upHead);
                    continue;
                }
                bool up = BeginUp(ui, now, GlassMoves.RowDelay(index));
                DrawRow(ui, item.Row, 0, item.Y, w, now);
                EndUp(ui, up);
                if (scrollSel && item.Row.Id == sel) { ui.ScrollTo(scrollId, item.Y); scrollSel = false; }
                index++;
            }
            if (hintH > 0)
            {
                float y = items.Count == 0 ? 12 : items[items.Count - 1].Y + items[items.Count - 1].H + 12;
                ui.G.Text(hint, GlassUi.Font(GlassText.Hint), Mute, new RectangleF(10, y, w - 10, 32.2f), GlassAlign.Left, 2, true);
            }
            ui.EndScroll();
        }

        private void DrawRow(GlassUi ui, GlassRow row, float x, float y, float w, double now)
        {
            RectangleF frame = new RectangleF(x, y, w, RowH);
            bool wide = row.Kind == "wide" || row.Kind == "danger" || row.Kind == "pair" || row.Kind == "fieldw";
            bool focused = sel == row.Id;
            bool dim = row.Dimmed();
            string id = "set.r." + row.Id;
            if (ui.SettingRow(id, frame, wide ? "" : row.Label, row.Hint ?? "", focused, dim)) sel = row.Id;
            if (moved && ui.Over(frame)) sel = row.Id;
            if (dim) ui.G.PushOpacity(.45f);
            float right = x + w - 4;
            if (row.Advanced && !wide) ui.G.Text("ADVANCED", fAdv, Color.FromArgb(230, Gold.R, Gold.G, Gold.B), new RectangleF(x + 10 + Wide(ui, row.Label, fLabel) + 8, y + 15, 60, 11), GlassAlign.Left, 1, false);
            if (row.Busy())
            {
                string words = row.Note();
                if (words.Length > 0)
                {
                    float noteX = x + 10 + Wide(ui, row.Label, fLabel) + 12;
                    float controlW = row.Kind == "slide" ? 220 : row.Kind == "pickbtn" ? 198 : 180;
                    float noteW = right - controlW - 8 - noteX;
                    if (noteW >= 24) ui.G.Text(words, fNote, Cyan, new RectangleF(noteX, y + 12, noteW, 12), GlassAlign.Left, 1, true);
                }
            }
            switch (row.Kind)
            {
                case "slide": DrawSlide(ui, row, id, right, y, focused, now); break;
                case "act": DrawAct(ui, row, id, right, y, focused); break;
                case "wide": DrawWide(ui, row, id, x, y, w, focused); break;
                case "danger":
                    if (ui.Button(id + ".c", new RectangleF(x + 10, y + 4, w - 14, 28), Upper(row.Button().Length > 0 ? row.Button() : row.Label), GlassButton.KRedWide)) PressRow(row, -1);
                    break;
                case "pair": DrawPair(ui, row, id, x, y, w); break;
                case "field":
                case "fieldw": DrawField(ui, row, id, x, y, w, focused); break;
                case "timer": DrawTimer(ui, row, id, right, y, focused, now); break;
                default: DrawPick(ui, row, id, right, y, focused, now); break;
            }
            if (dim) ui.G.Pop();
        }

        private static string Upper(string text) { return text == null ? "" : text.ToUpperInvariant(); }

        private void FlipAdvanced(GlassUi ui, bool on)
        {
            if (Model != null) Model.FlipGlassAdvanced();
            if (Adv != on) ui.SwitchSound(!on);
            Ask();
        }

        private void Step(GlassUi ui, GlassRow row, int by, double now)
        {
            if (row.Step == null) return;
            int at = row.Kind == "slide" ? row.Index() : -1;
            bool on = row.On != null && row.On();
            string was = row.Kind == "slide" || row.On != null ? null : row.Value();
            sel = row.Id;
            sides[row.Id] = by;
            ui.Anim.Play("set.v." + row.Id, now);
            row.Step(by);
            if (was != null && row.Value() != was) ui.PickSound();
            if (row.On != null && row.On() != on) ui.SwitchSound(!on);
            if (row.Kind == "slide" && row.Index() != at) ui.SliderSound();
            Ask();
        }

        private void PressRow(GlassRow row, int at)
        {
            sel = row.Id;
            if (at >= 0 && row.Pick != null) row.Pick(at);
            else if (row.Press != null) row.Press();
            Ask();
        }

        private void PickValue(GlassUi ui, GlassRow row, RectangleF area, bool focused, double now)
        {
            string value = row.Value();
            float t = ui.Anim.Run("set.v." + row.Id, 0, GlassUi.Full ? GlassMoves.FromSideMs : GlassMoves.ReducedInMs, now);
            bool slide = t >= 0 && t < 1;
            if (slide)
            {
                int side;
                sides.TryGetValue(row.Id, out side);
                GlassPose pose = !GlassUi.Full ? new GlassPose(GlassMoves.FadeIn(t)) : side < 0 ? GlassMoves.FromLeft(t) : GlassMoves.FromRight(t);
                ui.G.Save();
                ui.G.Translate(pose.X, pose.Y);
                ui.G.PushOpacity(pose.Opacity);
            }
            ui.G.Text(value, fValue, focused ? Cyan : Ink, area, GlassAlign.Center, 1, true);
            if (slide) { ui.G.Pop(); ui.G.Restore(); }
        }

        private void DrawPick(GlassUi ui, GlassRow row, string id, float right, float y, bool focused, double now)
        {
            bool btn = row.Kind == "pickbtn";
            string[] options = row.Options();
            string button = btn ? Upper(row.Button()) : "";
            if (button.Length == 0) button = "TEST";
            float pw = btn ? 134 : Math.Max(180, Math.Min(212, Wide(ui, row.Value(), fValue) + 60));
            float bw = btn ? Math.Max(48.8f, Wide(ui, button, fSmall) + 18) : 0;
            float px = right - (btn ? bw + 8 : 0) - pw;
            if (options.Length == 0)
            {
                ui.G.Text(row.Value(), fSt, focused ? Cyan : Mute, new RectangleF(right - 200, y + 12, 200, 13), GlassAlign.Right, 1, true);
            }
            else
            {
                int by = ui.Picker(id + ".c", new RectangleF(px, y + 6, pw, 24), "");
                if (by != 0) Step(ui, row, by, now);
                PickValue(ui, row, new RectangleF(px + 28, y + 11, pw - 56, 14), focused, now);
            }
            if (btn && ui.Button(id + ".b", new RectangleF(right - bw, y + 6, bw, 24), button, GlassButton.KSmall)) PressRow(row, -1);
        }

        private void DrawTimer(GlassUi ui, GlassRow row, string id, float right, float y, bool focused, double now)
        {
            bool on = row.On != null && row.On();
            if (ui.Check(id + ".s", new RectangleF(right - 162, y + 10, 16, 16), "", on) && row.Flip != null)
            {
                sel = row.Id;
                row.Flip();
                if (row.On != null && row.On() != on) ui.SwitchSound(!on);
                Ask();
            }
            float px = right - 134;
            int by = ui.Picker(id + ".p", new RectangleF(px, y + 6, 134, 24), "");
            if (by != 0) Step(ui, row, by, now);
            PickValue(ui, row, new RectangleF(px + 28, y + 11, 78, 14), focused, now);
        }

        private void DrawSlide(GlassUi ui, GlassRow row, string id, float right, float y, bool focused, double now)
        {
            string[] options = row.Options();
            int index = row.Index();
            float fraction = options.Length > 1 && index >= 0 ? (float)index / (options.Length - 1) : 0;
            int by = ui.Slider(id + ".c", new RectangleF(right - 220, y + 6, 220, 24), fraction, row.Value(), options.Length, focused);
            if (by != 0) Step(ui, row, by, now);
        }

        private void DrawAct(GlassUi ui, GlassRow row, string id, float right, float y, bool focused)
        {
            string button = row.Button();
            string value = row.Value();
            if (button.Length == 0) button = value;
            if (button.Length == 0 || string.Equals(button, row.Label, StringComparison.OrdinalIgnoreCase)) button = "Open";
            string upper = Upper(button);
            float bw = Math.Max(50, Wide(ui, upper, fSmall) + 18 + 12);
            RectangleF box = new RectangleF(right - bw, y + 6, bw, 24);
            string status = value.Length > 0 && value != row.Button() && !string.Equals(value, row.Label, StringComparison.OrdinalIgnoreCase) ? value : "";
            if (status.Length > 0) ui.G.Text(Upper(status), fSt, focused ? Cyan : Mute, new RectangleF(box.X - 8 - 190, y + 12, 190, 13), GlassAlign.Right, 1, true);
            if (ui.Button(id + ".c", box, upper + " >", GlassButton.KSmall)) PressRow(row, -1);
        }

        private void DrawWide(GlassUi ui, GlassRow row, string id, float x, float y, float w, bool focused)
        {
            RectangleF box = new RectangleF(x + 10, y + 4, w - 14, 28);
            string value = row.Value();
            string shown = value.Length > 0 && !string.Equals(value, row.Label, StringComparison.OrdinalIgnoreCase) && !string.Equals(value, row.Button(), StringComparison.OrdinalIgnoreCase) ? Upper(value) : "";
            if (ui.WideButton(id + ".c", box, Upper(row.Label), shown)) PressRow(row, -1);
        }

        private void DrawPair(GlassUi ui, GlassRow row, string id, float x, float y, float w)
        {
            string[] labels = row.Options();
            float each = (w - 14 - 8 * (labels.Length - 1)) / Math.Max(1, labels.Length);
            for (int i = 0; i < labels.Length; i++)
            {
                RectangleF box = new RectangleF(x + 10 + i * (each + 8), y + 3, each, 30);
                bool off = !row.OptionEnabled(i);
                if (off) ui.G.PushOpacity(.45f);
                if (ui.Button(id + ".c" + i, box, Upper(labels[i]), GlassButton.K) && !off) PressRow(row, i);
                if (off) ui.G.Pop();
            }
        }

        private void DrawField(GlassUi ui, GlassRow row, string id, float x, float y, float w, bool focused)
        {
            string fid = id + ".f";
            bool focus = ui.Focus == fid;
            string caption = row.Button();
            float bw = caption.Length == 0 ? 0 : Math.Max(50, Wide(ui, Upper(caption), fSmall) + 18 + 6);
            float right = x + w - 4;
            float fw = row.Kind == "fieldw" ? w - 14 - (bw > 0 ? bw + 8 : 0) : 176;
            float fx = row.Kind == "fieldw" ? x + 10 : right - (bw > 0 ? bw + 8 : 0) - fw;
            string text;
            if (focus) { if (!edits.TryGetValue(row.Id, out text)) text = row.Secret ? "" : row.Text(); }
            else { edits.Remove(row.Id); text = row.Secret ? "" : row.Text(); }
            bool submitted;
            string got = ui.Field(fid, new RectangleF(fx, y + 5, fw, 26), text, row.Cue(), false, row.Secret, out submitted);
            if (focus || got != text) edits[row.Id] = got;
            bool press = false;
            if (bw > 0) press = ui.Button(id + ".b", new RectangleF(right - bw, y + 6, bw, 24), Upper(caption), GlassButton.KSmall);
            if (submitted || press)
            {
                sel = row.Id;
                if (row.Submit != null) row.Submit(got);
                if (row.Secret) edits.Remove(row.Id);
                Ask();
            }
        }

        private static RectangleF SetupScrollBox()
        {
            return new RectangleF(0, 36, GlassUi.Page.Width, GlassUi.Page.Height - SetupStripHeight - 10 - 36);
        }

        private void DrawSetup(GlassUi ui, double now)
        {
            GlassSection section = open;
            if (section == null) { view = View.Index; return; }
            Dictionary<string, GlassRow> by = new Dictionary<string, GlassRow>();
            foreach (GlassRow row in section.Rows) by[row.Id] = row;
            ui.BeginRise(scanKey, 0, scanDir, GlassMoves.RiseX);
            float backW = DrawBack(ui);
            ui.G.Text("SET ONCE", fName, Red, new RectangleF(backW + 10, 1, 230, 28), GlassAlign.Left, 1, false);
            ui.EndRise();
            List<GlassRow> brain = new List<GlassRow>(), voice = new List<GlassRow>();
            foreach (GlassRow row in section.Rows)
            {
                if (Array.IndexOf(CardRows, row.Id) >= 0 || !row.Shown()) continue;
                if (Array.IndexOf(BrainRows, row.Id) >= 0) brain.Add(row); else voice.Add(row);
            }
            GlassRow brainChange = Pick(by, "brain_change"), voiceCards = Pick(by, "voice_mode");
            int nb = brainChange != null ? 1 : 0, nv = voiceCards == null ? 0 : voiceCards.Options().Length;
            float h = 6 + 26 + 8 + nb * 46 + 6 + brain.Count * RowH + 12 + 26 + 8 + nv * 42 + voice.Count * RowH + 12;
            RectangleF box = SetupScrollBox();
            float width = h > box.Height ? box.Width - 12 : box.Width;
            ui.BeginScroll("set.sc.setup", box, h);
            float y = 6;
            int index = 0;
            bool up = BeginUp(ui, now, GlassMoves.RowDelay(index));
            ui.G.Text("BRAIN", fSub, Red, new RectangleF(0, y + 4, 120, 18), GlassAlign.Left, 1, false);
            ui.G.Text("Pick one. Only one brain runs at a time.", fNote, Mute, new RectangleF(150, y + 7, width - 150, 12), GlassAlign.Right, 1, false);
            EndUp(ui, up);
            y += 34;
            if (brainChange != null)
            {
                bool cardUp = BeginUp(ui, now, GlassMoves.RowDelay(index++));
                RectangleF card = new RectangleF(0, y, width, 40);
                string cap = brainChange.Value();
                string cardName = string.IsNullOrEmpty(cap) ? "LOCAL" : cap.ToUpperInvariant();
                string cardAbout = CardAbout(cap, brainChange.Text(), brainChange.Note());
                float cbw = Math.Max(56, Wide(ui, "CHANGE", fSmall) + 18 + 6);
                if (ui.BrainCard("set.card.brain_change", card, cardName, cardAbout, "", true, cbw + 8)) PressRow(brainChange, -1);
                if (ui.Button("set.card.brain_change.btn", new RectangleF(width - 10 - cbw, y + 8, cbw, 24), "CHANGE", GlassButton.KSmall)) PressRow(brainChange, -1);
                EndUp(ui, cardUp);
                y += 46;
            }
            y += 6;
            index = 0;
            foreach (GlassRow row in brain)
            {
                bool upRow = BeginUp(ui, now, GlassMoves.RowDelay(index++));
                DrawRow(ui, row, 0, y, width, now);
                EndUp(ui, upRow);
                y += RowH;
            }
            y += 12;
            index = 0;
            up = BeginUp(ui, now, GlassMoves.RowDelay(index));
            ui.G.Text("VOICE", fSub, Red, new RectangleF(0, y + 4, 120, 18), GlassAlign.Left, 1, false);
            EndUp(ui, up);
            y += 34;
            if (voiceCards != null) y = DrawCards(ui, now, voiceCards, y, width, 36, 42, ref index, by);
            index = 0;
            foreach (GlassRow row in voice)
            {
                bool upRow = BeginUp(ui, now, GlassMoves.RowDelay(index++));
                DrawRow(ui, row, 0, y, width, now);
                EndUp(ui, upRow);
                y += RowH;
            }
            ui.EndScroll();
            GlassRow focus = Selected();
            if (focus == null && voice.Count > 0) focus = voice[0];
            Strip(ui, focus == null ? "Set once" : focus.Label, "SET ONCE", focus == null ? "" : Shorter(focus), focus == null ? "Pick her brain and her voice once." : StripHint(focus), SetupStripHeight);
        }

        private static string CardAbout(string capability, string name, string note)
        {
            if (string.Equals(capability, "No AI", StringComparison.OrdinalIgnoreCase)) return "No AI · no brain at all";
            name = (name ?? "").Trim();
            note = (note ?? "").Trim();
            if (name.Length > 0 && note.Length > 0) return name + " · " + note;
            return name.Length > 0 ? name : note;
        }

        private static GlassRow Pick(Dictionary<string, GlassRow> by, string id)
        {
            GlassRow row;
            return by.TryGetValue(id, out row) ? row : null;
        }

        private float DrawCards(GlassUi ui, double now, GlassRow row, float y, float width, float cardH, float pitch, ref int index, Dictionary<string, GlassRow> by)
        {
            string[] options = row.Options();
            string[] about = Model == null ? new string[0] : Model.GlassVoiceAbout;
            int picked = row.Index();
            for (int i = 0; i < options.Length; i++)
            {
                bool up = BeginUp(ui, now, GlassMoves.RowDelay(index++));
                RectangleF card = new RectangleF(0, y, width, cardH);
                string sub = i < about.Length ? about[i] : "";
                if (ui.BrainCard("set.card." + row.Id + "." + i, card, Upper(options[i]), sub, "", picked == i)) PressRow(row, i);
                if (options.Length == 4 && (i == 2 || i == 3))
                {
                    GlassRow extra = Pick(by, i == 2 ? "custom_voice_setup" : "voice_guide");
                    if (extra != null && extra.Shown())
                    {
                        string text = i == 2 ? "SET UP" : "GUIDE";
                        float bw = Math.Max(50, Wide(ui, text, fSmall) + 18 + 6);
                        if (ui.Button("set.card." + extra.Id, new RectangleF(width - 10 - bw, y + 6, bw, 24), text, GlassButton.KSmall)) PressRow(extra, -1);
                    }
                }
                EndUp(ui, up);
                y += pitch;
            }
            return y;
        }
    }
}
