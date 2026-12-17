using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        private List<GlassSection> glassPage;
        private MainframeGlass glassPageFor;

        internal List<GlassSection> GlassPageSections(MainframeGlass window)
        {
            GlassRefreshPrivacyRows();
            if (glassPage != null && glassPageFor == window) return glassPage;
            List<GlassSection> page = new List<GlassSection>();
            foreach (GlassSection one in GlassSections())
            {
                if (one.Id == "privacy") { page.Add(one); continue; }
                GlassSection copy = new GlassSection { Id = one.Id, Name = one.Name, Icon = one.Icon, Hue = one.Hue, Advanced = one.Advanced, BandNote = one.BandNote, Hint = one.Hint };
                copy.Band.AddRange(one.Band);
                copy.Rows.AddRange(one.Rows);
                page.Add(copy);
            }
            GlassSection face = page.Find(delegate(GlassSection one) { return one.Id == "capri"; });
            GlassSection habits = page.Find(delegate(GlassSection one) { return one.Id == "habits"; });
            if (face != null)
            {
                GlassAction(face, "x_hide", "Show or hide her", "act", false, "Hide Capri: hides her until you bring her back.", showHide);
                GlassLoose(face, "x_bring", "Bring here", "act", "Brings her to your cursor.", "Bring", delegate { capri.BringHere(); });
                GlassAction(face, "x_ride", "Ride your cursor", "act", false, "Ride cursor: she rides your cursor until you hop her off.", perch);
                GlassLoose(face, "x_quit", "Quit Capri", "act", "Closes Capri.", "Quit", delegate { capri.Quit(); });
            }
            if (habits != null)
            {
                GlassRow resources = GlassLoose(habits, "x_resources", "Resources", "act", "What's using your CPU, RAM and GPU, Capri's parts apart from other programs.", "Open", delegate { window.OpenSheet("resources"); });
                resources.Value = delegate { return ResourcesLine ?? ""; };
                GlassLoose(habits, "x_remote", "Capri Remote", "act", "Reach her from your phone.", "Open", delegate { window.OpenSheet("remote"); });
                GlassLoose(habits, "x_workspace", "Workspace (beta)", "act", "Claude Code chats in your folders.", "Open", delegate { capri.OpenWorkspace(); });
                GlassLoose(habits, "x_update", "Check for updates", "act", "Looks for a newer Capri.", "Check", delegate { capri.CheckUpdates(); });
                GlassLoose(habits, "x_help", "Help", "act", "Ask Capri on the website.", "Open", delegate { capri.OpenHelp(); });
                GlassLoose(habits, "x_support", "Support Capri", "act", "Opens Lachy's Ko-fi in your browser.", "Open", delegate { capri.OpenSupport(); });
            }
            glassPage = page;
            glassPageFor = window;
            return page;
        }

        private static GlassRow GlassLoose(GlassSection section, string id, string name, string kind, string hint, string button, Action press)
        {
            GlassRow row = new GlassRow { Id = id, Label = name, Kind = kind, Hint = hint };
            row.Value = delegate { return button; };
            row.Button = row.Value;
            row.Press = press;
            section.Rows.Add(row);
            return row;
        }

        internal static int GlassRank(Mainframe owner, string label, string section, string hint, string asked)
        {
            string query = Plainly(asked);
            if (query.Length == 0) return 0;
            Found found = new Found();
            Entitle(found, label ?? "", section ?? "");
            Words(found.TopicWords, label);
            Words(found.FactWords, hint);
            if (owner != null) owner.GlassKnown(found);
            string[] all = query.Split(' ');
            List<string> kept = new List<string>();
            foreach (string word in all) if (!Filler.IsMatch(word)) kept.Add(word);
            string[] words = kept.Count > 0 ? kept.ToArray() : all;
            return Score(found, query, string.Join(" ", words), words);
        }

        private void GlassKnown(Found found)
        {
            foreach (Found real in SearchIndex())
            {
                if (real.Page > 1 || real.Plain.Length == 0) continue;
                bool name = real.Plain == found.Plain || real.Plain.StartsWith(found.Plain + " ", StringComparison.Ordinal) || found.Plain.StartsWith(real.Plain + " ", StringComparison.Ordinal);
                if (!name || real.PlainSection != found.PlainSection && found.PlainSection != "set once") continue;
                found.TopicWords.AddRange(real.TopicWords);
                found.FactWords.AddRange(real.FactWords);
                found.Also.AddRange(real.Also);
            }
        }
    }

    internal sealed partial class GlassSettings : GlassPage
    {
        internal static Func<List<GlassRow>> QuickRows;
        internal const string SearchId = "set.search";

        private enum View { Index, Section, Setup, Help }

        private sealed class Item
        {
            internal GlassRow Row;
            internal string Head, Note;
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
        internal static readonly Color Mute = Color.FromArgb(201, 116, 111);
        internal static readonly Color Tag = Color.FromArgb(232, 66, 63);
        private static readonly Color Face = Color.FromArgb(245, 128, 120);

        private static readonly GlassFont fSections = new GlassFont(GlassFace.Rajdhani, 700, 20, 0.08f, 26, true);
        private static readonly GlassFont fCount = new GlassFont(GlassFace.Rajdhani, 700, 14, 0.04f, 19, true);
        private static readonly GlassFont fSecCount = new GlassFont(GlassFace.Rajdhani, 700, 15, 0.04f, 19, true);
        private static readonly GlassFont fPlus = new GlassFont(GlassFace.Rajdhani, 700, 11, 0, 11, false);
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
        private static readonly GlassFont fWide = new GlassFont(GlassFace.Title, 700, 11.5f, 0.12f, 12, true);
        private static readonly GlassFont fSmall = new GlassFont(GlassFace.Title, 700, 10, 0.12f, 10, true);
        private static readonly GlassFont fCap = new GlassFont(GlassFace.Rajdhani, 700, 11, 0.06f, 11, true);
        private static readonly GlassFont fAdv = new GlassFont(GlassFace.Rajdhani, 700, 9, 0.16f, 11, true);
        private static readonly GlassFont fTick = new GlassFont(GlassFace.Rajdhani, 700, 13, 0.12f, 13, true);

        private static readonly string[] VoiceNames = { "OFF", "PREBUILT LOCAL", "CUSTOM LOCAL", "CLOUD VOICE" };
        private static readonly string[] VoiceAbout = { "Silent · text only", "Her voices · free", "Your own model", "Needs a key" };
        private static readonly string[] BrainRows = { "brain_refresh", "spend", "brain_setup", "model" };
        private static readonly string[] CardRows = { "brain_change", "voice_mode", "custom_voice_setup", "voice_guide" };

        private View view = View.Index;
        private GlassSection open;
        private string query = "", sel = "", wantFocus, scanKey = "set.in.0", resKey = "set.res.0", hitsFor;
        private double playAt = double.NaN;
        private int plays;
        private int hitsPrivacyRevision;
        private float scanDir = 1;
        private bool restart = true, scrollSel, wantSearch, moved, pushed;
        private GlassUi last;
        private PointF prevMouse = new PointF(-1, -1);
        private string hoverSection;
        private List<GlassRow> quick;
        private List<Hit> hits = new List<Hit>();
        private readonly Dictionary<string, string> edits = new Dictionary<string, string>();
        private readonly Dictionary<string, int> sides = new Dictionary<string, int>();
        private readonly Dictionary<string, string> shownValue = new Dictionary<string, string>();
        private readonly Dictionary<GlassBandButton, GlassRow> bandRows = new Dictionary<GlassBandButton, GlassRow>();
        private List<GlassSection> fake;
        private Func<bool> advanced;
        private Action flip;
        private Func<Keys, bool> keysTo;
        private Action<string> sheetTo;
        private Action changed;
        private Func<string, string, string, string, int> rank;
        private bool linked;

        public GlassSettings() { }

        internal GlassSettings(List<GlassSection> sections, Func<bool> advanced, Action flip)
        {
            fake = sections;
            this.advanced = advanced;
            this.flip = flip;
            linked = true;
            rank = delegate(string label, string section, string hint, string asked) { return Mainframe.GlassRank(null, label, section, hint, asked); };
        }

        public override string Title { get { return "SETTINGS"; } }

        private void Link()
        {
            if (linked || Window == null) return;
            linked = true;
            MainframeGlass window = Window;
            Mainframe old = window.Old;
            advanced = delegate { return old.GlassAdvanced; };
            flip = delegate { old.FlipGlassAdvanced(); };
            keysTo = delegate(Keys keys) { return old.GlassKey(keys, false); };
            sheetTo = delegate(string name) { window.OpenSheet(name); };
            changed = delegate { window.Changed(); };
            rank = delegate(string label, string section, string hint, string asked) { return Mainframe.GlassRank(old, label, section, hint, asked); };
            NetGate.Changed += window.Changed;
            window.Disposed += delegate { NetGate.Changed -= window.Changed; };
        }

        private List<GlassSection> Sections()
        {
            Link();
            if (fake != null) return fake;
            return Window == null ? new List<GlassSection>() : Window.Old.GlassPageSections(Window);
        }

        private bool Adv { get { return advanced != null && advanced(); } }

        private void Ask() { if (changed != null) changed(); }

        internal void FocusSearch()
        {
            view = View.Index;
            open = null;
            wantSearch = true;
            restart = true;
            Ask();
        }

        internal string Mode { get { return view == View.Index ? (query.Trim().Length > 0 ? "search" : "index") : view == View.Setup ? "setup" : view == View.Help ? "help" : open.Id; } }

        internal string Query { get { return query; } set { query = value ?? ""; hitsFor = null; } }

        internal void OpenSection(string id)
        {
            if (id == "help") { OpenHelp(); return; }
            foreach (GlassSection one in Sections()) if (one.Id == id) { Enter(one); return; }
        }

        internal void OpenHelp()
        {
            view = View.Help;
            open = null;
            helpModel = null;
            helpFocus = "errors";
            query = "";
            sel = "";
            scanDir = 1;
            restart = true;
            Ask();
        }

        private void Enter(GlassSection section)
        {
            if (section.Id == "help") { OpenHelp(); return; }
            if (section.Id == "setup") { view = View.Setup; open = section; }
            else
            {
                view = View.Section;
                open = section;
                if (section.Advanced && !Adv && flip != null) flip();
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
        }

        public override void Left() { edits.Clear(); }

        public override bool Moving(double now) { return last != null && (restart || last.Anim.Moving(now)); }

        public override float AmbientFps(double now) { return 0; }

        public override bool Main()
        {
            if (view != View.Index) return false;
            foreach (GlassSection one in Sections()) if (one.Id == "setup") { Enter(one); return true; }
            return false;
        }

        public override bool Key(Keys key)
        {
            Keys code = key & Keys.KeyCode;
            Link();
            if (view == View.Section && open != null && open.Id == "keys" && keysTo != null && Capturing(open))
            {
                keysTo(key);
                Ask();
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
            if (code == Keys.Up || code == Keys.Down)
            {
                if (view == View.Help && helpModel != null && helpModel.Rows.Count > 0)
                {
                    int idx = helpModel.Rows.FindIndex(delegate(GlassHelpRow r) { return r.Id == helpFocus; });
                    idx = (idx < 0 ? 0 : idx + (code == Keys.Down ? 1 : -1) + helpModel.Rows.Count) % helpModel.Rows.Count;
                    helpFocus = helpModel.Rows[idx].Id;
                    Ask();
                    return true;
                }
                return Move(code == Keys.Down ? 1 : -1);
            }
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

        private bool Capturing(GlassSection section)
        {
            foreach (GlassRow row in section.Rows) if (row.Picking != null && row.Picking()) return true;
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
            foreach (GlassSection one in Sections()) if (one.Id != "setup") tiles.Add(one);
            return tiles;
        }

        private List<GlassRow> QuickOf(GlassSection section)
        {
            return section.Id == "games" ? quick : null;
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

        private static void AddItem(List<Item> items, GlassRow row, GlassUi ui, ref float y)
        {
            string note = ui != null && row.ShowNote ? row.Note() : "";
            float h = RowH;
            if (note.Length > 0) h += ui.G.Measure(note, fNote, 408, 0).Height + 2;
            items.Add(new Item { Row = row, Note = note, Y = y, H = h });
            y += h;
        }

        private List<Item> Items(GlassUi ui = null)
        {
            List<Item> items = new List<Item>();
            float y = 0;
            if (view == View.Section && open != null)
            {
                if (open.Id == "privacy" && Window != null) Window.Old.GlassRefreshPrivacyRows();
                foreach (GlassRow row in open.Rows)
                {
                    if (!Visible(row, false)) continue;
                    if (row.Heading != null)
                    {
                        items.Add(new Item { Head = row.Heading, Y = y, H = HeadH });
                        y += HeadH;
                    }
                    AddItem(items, row, ui, ref y);
                }
                List<GlassRow> more = QuickOf(open);
                if (more != null && more.Count > 0)
                {
                    List<GlassRow> shown = more.FindAll(delegate(GlassRow row) { return Visible(row, false); });
                    if (shown.Count > 0)
                    {
                        items.Add(new Item { Head = "QUICK TOOLS", Y = y, H = HeadH });
                        y += HeadH;
                        foreach (GlassRow row in shown) AddItem(items, row, ui, ref y);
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
                    AddItem(items, hit.Row, ui, ref y);
                }
            }
            return items;
        }

        private List<Hit> Ranked()
        {
            int revision = NetGate.Revision;
            if (hitsFor == query && hitsPrivacyRevision == revision) return hits;
            hitsFor = query;
            hitsPrivacyRevision = revision;
            List<Hit> found = new List<Hit>();
            int order = 0;
            List<GlassSection> sections = Sections();
            foreach (GlassSection section in sections)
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
                if (section.Id == "games" && quick != null) all.AddRange(quick);
                foreach (GlassRow row in all)
                {
                    string facts = row.ShowNote ? row.Hint + " " + row.Note() : row.Hint;
                    int score = rank == null ? 0 : rank(row.Label, section.Id == "setup" ? "SET ONCE" : section.Name, facts, query);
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
            Link();
            quick = QuickRows == null ? null : QuickRows();
            if (restart)
            {
                restart = false;
                plays++;
                scanKey = "set.in." + plays;
                ui.Anim.Play(scanKey, double.IsNaN(playAt) ? now : playAt);
            }
            if (wantFocus != null) { ui.Focus = wantFocus; wantFocus = null; }
            if (wantSearch) { ui.Focus = SearchId; wantSearch = false; }
            moved = ui.Mouse != prevMouse;
            prevMouse = ui.Mouse;
            if (view == View.Index) DrawIndex(ui, now);
            else if (view == View.Section) DrawSection(ui, now);
            else if (view == View.Help) DrawHelp(ui, now);
            else DrawSetup(ui, now);
        }

        private GlassHelpModel helpModel;
        private string helpFocus = "errors";
        private double helpCopyAt = -10000;
        private static readonly GlassFont fHelpTitle = new GlassFont(GlassFace.Title, 700, 20, .05f, 22, true);
        private static readonly GlassFont fHelpBig = new GlassFont(GlassFace.Rajdhani, 700, 26, 0, 26, true);
        private static readonly GlassFont fHelpWord = new GlassFont(GlassFace.Rajdhani, 700, 11, .18f, 12, true);
        private static readonly GlassFont fHelpRow = new GlassFont(GlassFace.Rajdhani, 600, 15, .06f, 16, true);
        private static readonly GlassFont fHelpStat = new GlassFont(GlassFace.Rajdhani, 700, 10.5f, .16f, 12, true);
        private static readonly GlassFont fHelpTip = new GlassFont(GlassFace.Rajdhani, 700, 16, .05f, 18, true);

        private void DrawHelp(GlassUi ui, double now)
        {
            GlassCanvas g = ui.G;
            Companion capri = Window == null ? null : Window.Capri;
            if (helpModel == null) helpModel = capri != null ? GlassHelpModel.Live(capri, Window) : GlassHelpModel.Sample();
            GlassHelpModel m = helpModel;

            ui.BeginRise(scanKey, 0, scanDir, GlassMoves.RiseX);
            float backW = Math.Max(74, ui.ButtonFit("INDEX", GlassButton.KSmall) + 12);
            if (ui.BackButton("help.back", new RectangleF(0, 3, backW, 24), "INDEX")) Leave();
            g.Text("HELP", fHelpTitle, Face, new RectangleF(backW + 12, 4, 90, 22), GlassAlign.Left, 1, false);
            g.Text("FOR YOU AND DISCORD HELPERS", GlassUi.Font(GlassText.Lbl), Red, new RectangleF(backW + 96, 10, 438 - (backW + 96), 11.4f), GlassAlign.Right, 1, false);
            ui.EndRise();

            ui.BeginRise(scanKey, 1, scanDir, GlassMoves.RiseX);
            RectangleF hsum = new RectangleF(0, 40, 438, 46);
            ui.MiniCard(hsum);
            float sx = 16;
            sx = DrawHelpCount(g, sx, hsum.Y, m.CountState("ok"), "OK", Cyan);
            sx = DrawHelpCount(g, sx, hsum.Y, m.CountState("fix"), "TO CHECK", Gold);
            DrawHelpCount(g, sx, hsum.Y, m.CountState("off"), "OFF", Mute);
            float runW = ui.ButtonFit("RUN AGAIN", GlassButton.KSmall);
            float checkRight = 438 - 12 - runW - 10;
            g.Text("CHECKED", GlassUi.Font(GlassText.Lbl), Red, new RectangleF(checkRight - 80, hsum.Y + 9, 80, 11.4f), GlassAlign.Right, 1, false);
            g.Text(m.CheckedAt, fMono, Ink, new RectangleF(checkRight - 80, hsum.Y + 23, 80, 14), GlassAlign.Right, 1, false);
            if (ui.Button("help.run", new RectangleF(438 - 12 - runW, hsum.Y + 11, runW, 24), "RUN AGAIN", GlassButton.KSmall))
            {
                helpModel = capri != null ? GlassHelpModel.Live(capri, Window) : GlassHelpModel.Sample();
                helpModel.CheckedAt = "JUST NOW";
                ui.Cue("ui-tab");
                Ask();
            }
            ui.EndRise();

            ui.BeginRise(scanKey, 2, scanDir, GlassMoves.RiseX);
            RectangleF copyBox = new RectangleF(0, 96, 438, 42);
            bool copiedRecent = now - helpCopyAt < 700;
            if (ui.Button("help.copy", copyBox, "STATUS FOR DISCORD HELPERS", GlassButton.Cta, null, copiedRecent))
            {
                try { Clipboard.SetText(m.PlainText()); }
                catch (Exception) { }
                helpCopyAt = now;
                ui.Cue("saved");
                if (sheetTo != null) { try { sheetTo("helpers"); } catch (NotImplementedException) { } }
                Ask();
            }
            GlassIcons.Plain(g, "copy", new RectangleF(copyBox.Right - 32, copyBox.Y + 12, 18, 18), Color.FromArgb(6, 18, 26));
            g.Text("No keys, chats or names. Paste it to a Discord helper.", GlassUi.Font(GlassText.Hint), Mute, new RectangleF(0, 144, 438, 16.1f), GlassAlign.Center, 1, false);
            ui.EndRise();

            ui.BeginRise(scanKey, 3, scanDir, GlassMoves.RiseX);
            float ry = 166;
            GlassHelpRow picked = m.Rows.Count > 0 ? m.Rows[m.Rows.Count - 1] : null;
            for (int i = 0; i < m.Rows.Count; i++, ry += 36)
            {
                GlassHelpRow r = m.Rows[i];
                if (r.Id == helpFocus) picked = r;
                RectangleF rowBox = new RectangleF(0, ry, 438, 36);
                string rid = "help.row." + r.Id;
                bool focused = r.Id == helpFocus;
                if (ui.Hit(rid, rowBox)) { helpFocus = r.Id; ui.TabSound(); Ask(); }
                bool hot = ui.IsHot(rid);
                g.Fill(rowBox, focused ? Color.FromArgb(13, 94, 240, 246) : hot ? Color.FromArgb(15, 255, 95, 88) : Color.Transparent);
                if (focused) g.Inset(rowBox, Color.FromArgb(89, 94, 240, 246), 1);
                g.Fill(new RectangleF(0, ry + 35, 438, 1), Color.FromArgb(41, 255, 95, 88));
                DrawHelpDiamond(g, 16.5f, ry + 18, r.State);
                float lw = Wide(ui, r.Label, fHelpRow);
                g.Text(r.Label, fHelpRow, focused ? Color.FromArgb(255, 194, 190) : Ink, new RectangleF(31, ry + 10, lw + 4, 16), GlassAlign.Left, 1, false);
                string word = r.Word ?? GlassHelpModel.WordOf(r.State);
                Color wInk = r.State == "ok" ? Cyan : r.State == "fix" ? Gold : Mute;
                float valLeft = 31 + lw + 10;
                g.Text(r.Value, fMono, focused ? Cyan : Mute, new RectangleF(valLeft, ry + 11, 376 - valLeft, 14), GlassAlign.Right, 1, true);
                g.Text(word, fHelpStat, wInk, new RectangleF(382, ry + 12, 50, 12), GlassAlign.Right, 1, false);
                ui.FocusRing(rid, rowBox);
            }
            ui.EndRise();

            if (picked != null)
            {
                ui.BeginRise(scanKey, 4, scanDir, GlassMoves.RiseX);
                RectangleF tipBox = new RectangleF(0, 464, 438, 82);
                ui.MiniCard(tipBox);
                g.Text("WHAT TO TRY · " + picked.Label, GlassUi.Font(GlassText.Lbl), Red, new RectangleF(14, tipBox.Y + 10, 410, 11.4f), GlassAlign.Left, 1, false);
                float abw = ui.ButtonFit(picked.Action, GlassButton.KSmall);
                float textW = 438 - 14 - 12 - abw - 10;
                g.Text(picked.TipTitle, fHelpTip, Red, new RectangleF(14, tipBox.Y + 27, textW, 18), GlassAlign.Left, 1, true);
                g.Text(picked.TipBody, fMono, Ink, new RectangleF(14, tipBox.Y + 47, textW, 30), GlassAlign.Left, 2, true);
                if (ui.KTone("help.tip.act", new RectangleF(438 - 12 - abw, tipBox.Y + 44, abw, 24), picked.Action, 1)) RunHelpAction(picked.Id);
                ui.EndRise();
            }

            ui.BeginRise(scanKey, 5, scanDir, GlassMoves.RiseX);
            float pagesW = ui.ButtonFit("HELP PAGES", GlassButton.KSmall) + 12;
            float discW = ui.ButtonFit("CAPRI DISCORD", GlassButton.KSmall) + 12;
            if (ui.Button("help.pages", new RectangleF(0, 558, pagesW, 24), "HELP PAGES >", GlassButton.KSmall) && capri != null) capri.OpenHelp();
            if (ui.Button("help.discord", new RectangleF(pagesW + 8, 558, discW, 24), "CAPRI DISCORD >", GlassButton.KSmall) && capri != null) capri.GlassHomePage("discord");
            g.Text("helpers answer there", GlassUi.Font(GlassText.Hint), Mute, new RectangleF(pagesW + discW + 16, 562, 438 - (pagesW + discW + 16), 16.1f), GlassAlign.Right, 1, false);

            g.Fill(new RectangleF(0, 666, 438, 1), Color.FromArgb(179, 232, 66, 70));
            bool legacyOn = capri != null ? capri.GlassLegacy : m.LegacyUi;
            if (ui.Check("help.legacy", new RectangleF(0, 678, 116, 18), "LEGACY UI", legacyOn))
            {
                bool next = !legacyOn;
                m.LegacyUi = next;
                ui.SwitchSound(next);
                if (capri != null) { capri.GlassSetLegacy(next); MainframeGlass.Legacy = next; }
                Ask();
            }
            string legNote = legacyOn ? "the old Mainframe opens next time" : "the old Mainframe, as it was";
            g.Text(legNote, GlassUi.Font(GlassText.Hint), legacyOn ? Gold : Mute, new RectangleF(124, 679, 314, 16.1f), GlassAlign.Right, 1, false);
            ui.EndRise();
        }

        private float DrawHelpCount(GlassCanvas g, float x, float y, int count, string word, Color ink)
        {
            string num = count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            float nw = g.Measure(num, fHelpBig, 80, 1).Width;
            float ww = g.Measure(word, fHelpWord, 120, 1).Width;
            g.Text(num, fHelpBig, ink, new RectangleF(x, y + 10, nw + 2, 26), GlassAlign.Left, 1, false);
            g.Text(word, fHelpWord, Mute, new RectangleF(x + nw + 5, y + 21, ww + 2, 12), GlassAlign.Left, 1, false);
            return x + nw + 5 + ww + 14;
        }

        private static void DrawHelpDiamond(GlassCanvas g, float cx, float cy, string state)
        {
            GlassPath d = new GlassPath().Move(cx, cy - 4.5f).Line(cx + 4.5f, cy).Line(cx, cy + 4.5f).Line(cx - 4.5f, cy).Close();
            if (state == "ok")
            {
                g.Blur(d, Color.FromArgb(153, Cyan), 4);
                g.Fill(d, Cyan);
            }
            else if (state == "fix")
            {
                g.Blur(d, Color.FromArgb(128, Gold), 4);
                g.Fill(d, Gold);
            }
            else g.Stroke(d, Mute, 1);
        }

        private void RunHelpAction(string id)
        {
            Companion capri = Window == null ? null : Window.Capri;
            switch (id)
            {
                case "brain": OpenSection("setup"); break;
                case "ears": if (capri != null) capri.TestMic(); break;
                case "voice": if (capri != null) capri.HearVoiceStyle(); break;
                case "holo":
                    if (capri != null) capri.ToggleHologram();
                    helpModel = capri != null ? GlassHelpModel.Live(capri, Window) : GlassHelpModel.Sample();
                    Ask();
                    break;
                case "version": if (capri != null) capri.CheckUpdates(); break;
                default:
                    string sheet = HelpSheet(id);
                    if (sheet != null && sheetTo != null) { try { sheetTo(sheet); } catch (NotImplementedException) { } }
                    break;
            }
        }

        // The sheet a Help row's button opens: SHOW ALL on RECENT ERRORS opens her full error log, not the status copy.
        internal static string HelpSheet(string id)
        {
            return id == "discord" ? "discord" : id == "gpu" ? "resources" : id == "errors" ? "errors" : null;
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
                Ask();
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

        private string Summary(GlassSection setup)
        {
            string brain = "", voice = "";
            foreach (GlassRow row in setup.Rows)
            {
                if (row.Id == "brain_change" || row.Id == "brain") brain = row.Value();
                else if (row.Id == "voice_mode") voice = row.Value();
            }
            return BrainProviders.GlassSetupBrainSummary(brain, voice);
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
            List<Item> items = Items(ui);
            float view = 545.4f;
            if (items.Count == 0)
            {
                ui.G.Text(Mainframe.NoSettingsMatch, fSections, Ink, new RectangleF(0, 120, 438, 26), GlassAlign.Center, 1, false);
                ui.G.Text(Mainframe.AskInstead, fMono, Mute, new RectangleF(0, 152, 438, 16), GlassAlign.Center, 1, false);
                Strip(ui, "Search", "0 FOUND", "", "Nothing matches that. Try a shorter word.");
                return;
            }
            DrawList(ui, now, items, "set.sc.search", new RectangleF(0, 86, 438, view), null);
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
            string note = row.ShowNote || row.Note == null ? "" : row.Note();
            string hint = row.Hint ?? "";
            if (note.Length == 0 || hint.Contains(note)) return hint;
            return hint.Length == 0 ? note : hint + " " + note;
        }

        private void DrawSection(GlassUi ui, double now)
        {
            GlassSection section = open;
            if (section == null) { view = View.Index; return; }
            bool on = Adv;
            List<Item> items = Items(ui);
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
                    if (dim) ui.G.PushOpacity(GlassLook.Off);
                    if (ui.Button("set.band." + i, new RectangleF(x, 40, w, 24), label, GlassButton.ObSmall)) PressBand(section, one);
                    if (dim) ui.G.Pop();
                    x += w + 6;
                }
                if (!string.IsNullOrEmpty(section.BandNote)) ui.G.Text(section.BandNote, fBand, Mute, new RectangleF(x + 6, 47, 438 - x - 6, 10), GlassAlign.Right, 1, false);
                ui.EndRise();
                top = 74;
            }
            GlassRow row = Selected();
            if (row == null) { foreach (Item item in items) if (item.Row != null) { row = item.Row; break; } }
            float stripH = StripHeight(ui, row == null ? "" : StripHint(row), section.Hint);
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
            if (row.Kind == "wide") return row.Id == "security" ? v : "";
            return v;
        }

        private float StripHeight(GlassUi ui, string line, string hint)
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

        private void PressBand(GlassSection section, GlassBandButton one)
        {
            if (one.Label == "LAYERS" && sheetTo != null)
            {
                try { sheetTo("layers"); return; }
                catch (NotImplementedException) { }
            }
            one.Press();
            Ask();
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
                DrawRow(ui, item.Row, 0, item.Y, w, now, item.H, item.Note);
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

        private void DrawRow(GlassUi ui, GlassRow row, float x, float y, float w, double now, float height = RowH, string note = null)
        {
            RectangleF frame = new RectangleF(x, y, w, height);
            bool wide = row.Kind == "wide" || row.Kind == "danger" || row.Kind == "pair" || row.Kind == "fieldw";
            bool focused = sel == row.Id;
            bool dim = row.Dimmed();
            string id = "set.r." + row.Id;
            if (ui.SettingRow(id, frame, wide || row.ShowNote ? "" : row.Label, row.Hint ?? "", focused, dim)) sel = row.Id;
            if (moved && ui.Over(frame)) sel = row.Id;
            if (dim) ui.G.PushOpacity(GlassLook.Off);
            float right = x + w - 4;
            if (row.ShowNote)
            {
                ui.G.Text(row.Label, fLabel, focused ? Color.FromArgb(255, 194, 190) : Ink, new RectangleF(x + 10, y + 11, w - 202, 15), GlassAlign.Left, 1, true);
                if (!string.IsNullOrEmpty(note))
                    ui.G.Text(note, fNote, Mute, new RectangleF(x + 10, y + RowH - 2, 408, height - RowH + 2), GlassAlign.Left, 0, false);
            }
            if (row.Advanced && !wide) ui.G.Text("ADVANCED", fAdv, Color.FromArgb(230, Gold.R, Gold.G, Gold.B), new RectangleF(x + 10 + Wide(ui, row.Label, fLabel) + 8, y + 15, 60, 11), GlassAlign.Left, 1, false);
            if (row.Busy())
            {
                string words = row.Note();
                if (words.Length > 0)
                {
                    float noteX = x + 10 + Wide(ui, row.Label, fLabel) + 12;
                    float controlW = row.Kind == "slide" ? 220 : row.Kind == "pickbtn" ? 198 : row.Kind == "act" ? 104 : 180;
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
                case "keys":
                case "text": DrawKeys(ui, row, id, right, y, focused); break;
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
            if (flip != null) flip();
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
            string sheet = null;
            if (row.Id == "spend") sheet = "spend";
            else if (row.Id == "security") sheet = "security";
            else if (row.Id == "bot") sheet = "discord";
            sel = row.Id;
            if (sheet != null && sheetTo != null)
            {
                try { sheetTo(sheet); Ask(); return; }
                catch (NotImplementedException) { }
            }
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
                if (ui.Button(id + ".c" + i, box, Upper(labels[i]), GlassButton.K)) PressRow(row, i);
            }
        }

        private void DrawKeys(GlassUi ui, GlassRow row, string id, float right, float y, bool focused)
        {
            bool picking = row.Picking != null && row.Picking();
            string value = row.Value();
            if (picking)
            {
                string note = row.Note();
                ui.G.Text(Upper(note.Length > 0 ? note : "Press the new keys"), fSt, Cyan, new RectangleF(right - 300, y + 12, 300, 13), GlassAlign.Right, 1, true);
                if (ui.Hit(id + ".c", new RectangleF(right - 300, y + 4, 300, 28))) PressRow(row, -1);
                return;
            }
            string[] parts = value.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 && (value.Length > 3 || value.Length == 0))
            {
                ui.G.Text(Upper(value.Length == 0 ? "Not set" : value), fSt, focused ? Cyan : Mute, new RectangleF(right - 200, y + 12, 200, 13), GlassAlign.Right, 1, true);
                if (ui.Hit(id + ".c", new RectangleF(right - 200, y + 4, 200, 28))) PressRow(row, -1);
                return;
            }
            float cursor = right;
            for (int i = parts.Length - 1; i >= 0; i--)
            {
                string cap = parts[i].Trim();
                float kw = Math.Max(20, Wide(ui, Upper(cap), fCap) + 10);
                cursor -= kw;
                if (ui.KeyCap(id + (i == parts.Length - 1 ? ".c" : ".k" + i), new RectangleF(cursor, y + 8, kw, 20), Upper(cap))) PressRow(row, -1);
                if (i > 0)
                {
                    cursor -= 3 + 7.1f;
                    ui.G.Text("+", fPlus, Mute, new RectangleF(cursor + 1.5f, y + 12.5f, 7, 11), GlassAlign.Center, 1, false);
                    cursor -= 3;
                }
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
            string got = ui.Field(fid, new RectangleF(fx, y + 5, fw, 26), text, row.Cue(), false, out submitted);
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
            float h = 0;
            List<GlassRow> brain = new List<GlassRow>(), voice = new List<GlassRow>();
            foreach (GlassRow row in section.Rows)
            {
                if (Array.IndexOf(CardRows, row.Id) >= 0 || !row.Shown()) continue;
                if (Array.IndexOf(BrainRows, row.Id) >= 0) brain.Add(row); else voice.Add(row);
            }
            GlassRow brainChange = Pick(by, "brain_change"), voiceCards = Pick(by, "voice_mode");
            int nb = brainChange != null ? 1 : 0, nv = voiceCards == null ? 0 : voiceCards.Options().Length;
            h = 6 + 26 + 8 + nb * 46 + 6 + brain.Count * RowH + 12 + 26 + 8 + nv * 42 + voice.Count * RowH + 12;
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
                string cardName = BrainProviders.GlassSetupCardTitle(cap, brainChange.Text());
                string cardAbout = BrainProviders.GlassSetupCardAbout(cap, brainChange.Text(), brainChange.Note());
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
            DrawTalkKeys(ui, y, width);
            EndUp(ui, up);
            y += 34;
            if (voiceCards != null) y = DrawCards(ui, now, voiceCards, y, width, 36, 42, VoiceNames, VoiceAbout, false, ref index, by);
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

        private static GlassRow Pick(Dictionary<string, GlassRow> by, string id)
        {
            GlassRow row;
            return by.TryGetValue(id, out row) ? row : null;
        }

        private float DrawCards(GlassUi ui, double now, GlassRow row, float y, float width, float cardH, float pitch, string[] names, string[] about, bool brain, ref int index, Dictionary<string, GlassRow> by)
        {
            string[] options = row.Options();
            int picked = row.Index();
            bool board = options.Length == 4;
            for (int i = 0; i < options.Length; i++)
            {
                if (brain && i == 0 && !row.OptionEnabled(0) && options.Length > 1) { continue; }
                bool up = BeginUp(ui, now, GlassMoves.RowDelay(index++));
                RectangleF card = new RectangleF(0, y, width, cardH);
                string name = board ? names[i] : Upper(options[i]);
                string sub = board ? about[i] : "";
                string flag = brain && board && i == 1 ? "START WITH THIS!" : "";
                if (ui.BrainCard("set.card." + row.Id + "." + i, card, name, sub, flag, picked == i)) PressRow(row, i);
                if (!brain && board && (i == 2 || i == 3))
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

        private void DrawTalkKeys(GlassUi ui, float y, float width)
        {
            GlassRow talk = null;
            foreach (GlassSection one in Sections())
                foreach (GlassRow row in one.Rows) if (row.Id == "k_talk") talk = row;
            if (talk == null) return;
            string[] parts = talk.Value().Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) return;
            float cursor = width;
            float tw = Wide(ui, "TO TALK", fNote) + 4;
            cursor -= tw;
            ui.G.Text("TO TALK", fNote, Mute, new RectangleF(cursor, y + 8, tw, 12), GlassAlign.Right, 1, false);
            cursor -= 6;
            for (int i = parts.Length - 1; i >= 0; i--)
            {
                string cap = Upper(parts[i].Trim());
                float kw = Math.Max(20, Wide(ui, cap, fCap) + 10);
                cursor -= kw;
                ui.KeyCap("set.talk." + i, new RectangleF(cursor, y + 3, kw, 20), cap);
                if (i > 0)
                {
                    cursor -= 9.2f;
                    ui.G.Text("+", fPlus, Mute, new RectangleF(cursor + 1.5f, y + 7.5f, 7, 11), GlassAlign.Center, 1, false);
                }
            }
        }

        internal static IGlassScene Shot(string name)
        {
            if (name == null || !name.StartsWith("settings", StringComparison.OrdinalIgnoreCase)) return null;
            string rest = name.Length > 8 && name[8] == '-' ? name.Substring(9).ToLowerInvariant() : "";
            if (name.Length > 8 && name[8] != '-') return null;
            if (rest.Length > 0 && rest != "adv" && rest != "setup" && rest != "help" && Array.IndexOf(SampleIds, rest) < 0) return null;
            return new SettingsScene(rest);
        }

        private sealed class SettingsScene : IGlassScene
        {
            private readonly string pick;
            private readonly GlassAnim anim = new GlassAnim();
            private GlassSettings page;
            private bool on;

            internal SettingsScene(string pick) { this.pick = pick; }

            public SizeF Size { get { return GlassUi.Page; } }

            public void Draw(GlassCanvas g, double now)
            {
                if (page == null)
                {
                    on = pick == "adv" || pick == "setup" || pick.Length > 0;
                    int[] state = new int[4];
                    page = new GlassSettings(Sample(state), delegate { return on; }, delegate { on = !on; });
                    if (pick == "setup") page.OpenSection("setup");
                    else if (pick == "help") page.OpenHelp();
                    else if (pick.Length > 0 && pick != "adv") page.OpenSection(pick);
                    page.restart = true;
                    page.playAt = now <= 0 ? -100000 : 0;
                }
                GlassUi ui = new GlassUi { G = g, Anim = anim, Now = now, Mouse = new PointF(-1, -1) };
                ui.Begin(g, anim, now);
                page.Draw(ui, now);
                ui.End();
            }

            public bool Moving(double now) { return anim.Moving(now); }
        }

        internal sealed class LiveScene : IGlassScene
        {
            private readonly GlassAnim anim = new GlassAnim();
            private readonly GlassSettings page;
            internal readonly GlassUi Ui = new GlassUi { Mouse = new PointF(-1, -1) };

            internal LiveScene(List<GlassSection> sections, string pick)
            {
                page = new GlassSettings(sections, delegate { return true; }, delegate { });
                if (pick.Length > 0) page.OpenSection(pick);
                page.restart = true;
                page.playAt = -100000;
            }

            internal void Select(string rowId) { page.sel = rowId; }

            public SizeF Size { get { return GlassUi.Page; } }

            public void Draw(GlassCanvas g, double now)
            {
                Ui.G = g;
                Ui.Anim = anim;
                Ui.Now = now;
                Ui.Begin(g, anim, now);
                page.Draw(Ui, now);
                Ui.End();
            }

            public bool Moving(double now) { return anim.Moving(now); }
        }

        internal static string[] Samples { get { return (string[])SampleIds.Clone(); } }
        private static readonly string[] SampleIds = { "capri", "you", "voice", "sounds", "watch", "games", "clips", "habits", "moves", "keys", "brainx", "weather", "doom", "hercomp", "scanner", "shard", "uninstall" };

        private static readonly string[] SampleTable =
        {
            "setup|SET ONCE|spark|cy|0",
            "capri|CAPRI|face|pk|0",
            "you|YOU|you|pk|0",
            "voice|VOICE|wave|cy|0",
            "sounds|SOUNDS|speaker|cy|0",
            "watch|WATCH|eye|cy|0",
            "games|GAMES|games|gd|0",
            "clips|CLIPS|clips|gd|0",
            "habits|HABITS|habits|bl|0",
            "moves|MOVES|moves|gd|1",
            "keys|KEYS|keys|bl|1",
            "brainx|BRAIN|brain|pk|1",
            "weather|WEATHER|weather|cy|0",
            "doom|DOOMSCROLL|hourglass|rs|0",
            "hercomp|HER COMPUTER|computer|cy|0",
            "scanner|SCANNER|scan|bl|0",
            "shard|SHARD|shard|pk|0",
            "uninstall|UNINSTALL|trash|rs|0"
        };

        private static GlassRow Fake(int[] state, int slot, string id, string label, string kind, bool advanced, string hint, string[] options)
        {
            GlassRow row = new GlassRow { Id = id, Label = label, Kind = kind, Advanced = advanced, Hint = hint };
            row.Options = delegate { return options; };
            row.Index = delegate { return state[slot]; };
            row.Value = delegate { return options.Length == 0 ? "" : options[Math.Max(0, Math.Min(options.Length - 1, state[slot]))]; };
            row.OptionEnabled = delegate(int at) { return at >= 0 && at < options.Length; };
            row.Step = delegate(int by) { if (options.Length > 0) state[slot] = (state[slot] + by + options.Length) % options.Length; };
            row.Pick = delegate(int at) { state[slot] = at; };
            row.Flip = delegate { state[slot] = 1 - state[slot]; };
            row.On = delegate { return state[slot] == 1; };
            row.Press = delegate { state[slot]++; };
            row.Button = delegate { return label; };
            string text = "";
            row.Text = delegate { return text; };
            row.Cue = delegate { return "Type here"; };
            row.Submit = delegate(string typed) { text = typed; state[slot]++; };
            return row;
        }

        internal static List<GlassSection> Sample(int[] state)
        {
            string[] sw = { "Off", "On" };
            string[] amount = { "Off", "10%", "20%", "30%", "40%", "50%" };
            List<GlassSection> list = new List<GlassSection>();
            foreach (string line in SampleTable)
            {
                string[] f = line.Split('|');
                GlassSection section = new GlassSection { Id = f[0], Name = f[1], Icon = f[2], Hue = f[3], Advanced = f[4] == "1" };
                if (f[0] == "setup")
                {
                    GlassRow brainSample = Fake(state, 0, "brain_change", "Change her brain", "act", false, "Pick Local, a cloud provider, custom server, plan, or No AI.", new[] { "Free" });
                    brainSample.Text = delegate { return "NVIDIA · nemotron"; };
                    brainSample.Note = delegate { return "Key saved, ends 1234"; };
                    section.Rows.Add(brainSample);
                    section.Rows.Add(Fake(state, 1, "voice_mode", "Voice", "pick", false, "", new[] { "Off", "Prebuilt local", "Custom local", "Cloud voice" }));
                    section.Rows.Add(Fake(state, 2, "freevoice", "Free voice", "pick", false, "Which of her free voices she uses.", new[] { "Her own", "Bright" }));
                    section.Rows.Add(Fake(state, 3, "mic", "Mic", "pickbtn", false, "The mic she listens to. Test it once.", new[] { "Default", "Headset" }));
                }
                else
                {
                    section.Rows.Add(Fake(state, 0, f[0] + "_a", "Volume", "slide", false, "Her voice volume in " + f[1] + ".", amount));
                    section.Rows.Add(Fake(state, 1, f[0] + "_b", "Listen for Capri", "pick", false, "Say her name anywhere to chat.", sw));
                    section.Rows.Add(Fake(state, 2, f[0] + "_c", "Pitch", "slide", true, "Her voice's pitch.", amount));
                    section.Rows.Add(Fake(state, 3, f[0] + "_d", "Open folder", "act", false, "Opens a folder.", new string[0]));
                }
                list.Add(section);
            }
            return list;
        }

        new internal static void Smoke(List<string> checks)
        {
            int[] state = new int[4];
            bool on = false;
            List<GlassSection> sections = Sample(state);
            GlassSettings page = new GlassSettings(sections, delegate { return on; }, delegate { on = !on; });
            if (page.Mode != "index") throw new Exception("Glass settings did not start on the index.");
            GlassSection voice = sections.Find(delegate(GlassSection one) { return one.Id == "voice"; });
            if (page.CountOf(voice, false) != 3 || page.CountOf(voice, true) != 4) throw new Exception("Glass settings counted the advanced rows wrong.");
            if (page.Tiles().Count != 17) throw new Exception("Glass settings has the wrong number of section tiles.");
            checks.Add("PASS Glass settings index and counts");
            List<string> found = page.Found("pitch");
            if (found.Count == 0 || !found[0].EndsWith("_c", StringComparison.Ordinal)) throw new Exception("Glass settings search missed a row by name.");
            found = page.Found("say her name");
            if (found.Count == 0) throw new Exception("Glass settings search missed a row by its words.");
            found = page.Found("zzzzqq");
            if (found.Count != 0) throw new Exception("Glass settings search found a row that is not there.");
            checks.Add("PASS Glass settings search by name and words");
            GlassRow flipRow = voice.Rows[1];
            int before = state[1];
            flipRow.Step(1);
            if (state[1] == before) throw new Exception("Glass settings could not step a picker.");
            flipRow.Flip();
            if (state[1] != before) throw new Exception("Glass settings could not flip a switch back.");
            GlassRow fieldRow = voice.Rows[3];
            fieldRow.Submit("Zed");
            if (fieldRow.Text() != "Zed") throw new Exception("Glass settings could not submit a field.");
            checks.Add("PASS Glass settings steps, flips and submits through the bridge");
            page.Query = "";
            page.OpenSection("voice");
            if (page.Mode != "voice") throw new Exception("Glass settings did not open a section.");
            if (!page.Key(Keys.Escape) || page.Mode != "index") throw new Exception("Glass settings Esc did not return to the index.");
            if (page.Key(Keys.Escape)) throw new Exception("Glass settings Esc did not leave from the index.");
            page.OpenSection("moves");
            if (!on) throw new Exception("Glass settings did not turn on advanced for an advanced section.");
            page.Key(Keys.Back);
            if (page.Mode != "index") throw new Exception("Glass settings Back did not return to the index.");
            if (page.Moving(0)) throw new Exception("Glass settings page moves with no frame drawn.");
            checks.Add("PASS Glass settings sections, Esc and Back");
            RectangleF viewport = SetupScrollBox();
            if (viewport.Width != GlassUi.Page.Width || viewport.Bottom + 10 > GlassUi.Page.Height - SetupStripHeight)
                throw new Exception("Set Once rows intrude into its help strip.");
            page.OpenSection("setup");
            page.sel = "mic";
            if (page.Selected() == null || page.Selected().Label != "Mic")
                throw new Exception("Set Once did not show help for the selected row.");
            checks.Add("PASS Glass Set Once reserves its help strip outside the scrolling rows and follows the selected row");
        }
    }
}
