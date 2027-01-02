using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class GlassBandButton
    {
        internal string Label;
        internal Action Press;
        internal Func<bool> Shown, Dimmed;
    }

    internal sealed class GlassSection
    {
        internal string Id, Name, Icon, Hue, BandNote, Hint;
        internal bool Advanced;
        internal readonly List<GlassBandButton> Band = new List<GlassBandButton>();
        internal readonly List<GlassRow> Rows = new List<GlassRow>();
    }

    internal sealed class GlassRow
    {
        internal static readonly string[] Empty = new string[0];
        internal string Id, Label, Kind, Hint, Heading;
        internal bool Advanced, Secret, ShowNote;
        internal Func<string> Value = delegate { return ""; };
        internal Func<string[]> Options = delegate { return Empty; };
        internal Func<int> Index = delegate { return -1; };
        internal Func<int, bool> OptionEnabled = delegate { return false; };
        internal Action<int> Step, Pick;
        internal Func<bool> On, Picking;
        internal Action Flip, Press, Open;
        internal Func<string> Text = delegate { return ""; };
        internal Func<string> Cue = delegate { return ""; };
        internal Func<string> Button = delegate { return ""; };
        internal Func<string> Note = delegate { return ""; };
        internal Action<string> Submit;
        internal Func<bool> Shown = delegate { return true; };
        internal Func<bool> Dimmed = delegate { return false; };
        internal Func<bool> Busy = delegate { return false; };
    }

    internal sealed partial class Mainframe
    {
        private static readonly string[] GlassSwitchNames = { "Off", "On" };
        private static readonly string[] GlassMotionNames = { "Auto", "Full", "Light", "Off" };
        private List<GlassSection> glassSections;
        private GlassSection glassPrivacy;
        private int? glassPrivacyRevision;
        private int glassPrivacyPlaces;
        private Control glassPressed;
        private readonly HashSet<Control> glassControls = new HashSet<Control>();
        private bool glassPicking;
        private string glassMixInput, glassMixOutput;

        internal bool GlassAdvanced { get { return capri.AdvancedSettings; } }

        internal void FlipGlassAdvanced() { GlassClick(advancedKey); }

        private GlassSection GlassGroup(string id, string name, string icon, string hue, bool advanced = false, string bandNote = "", string hint = "")
        {
            GlassSection section = new GlassSection { Id = id, Name = name, Icon = icon, Hue = hue, Advanced = advanced, BandNote = bandNote, Hint = hint };
            glassSections.Add(section);
            return section;
        }

        private T GlassFind<T>(GlassSection section, string name, T built, string alias = null, string oldSection = null) where T : Control
        {
            string label = Plainly(alias ?? name), place = Plainly(oldSection ?? section.Name);
            int page = section.Id == "setup" ? 0 : 1;
            foreach (Found found in SearchIndex())
            {
                if (found.Page != page || found.Plain != label) continue;
                if (found.PlainSection != place && (found.Head == null || Plainly(found.Head.Shown) != place)) continue;
                foreach (Control control in found.Controls)
                {
                    T match = control as T;
                    if (match != null && (built == null || match == built)) return match;
                }
            }
            return built;
        }

        private GlassRow GlassAdd(GlassSection section, string id, string name, string kind, bool advanced, string fallback, Control control)
        {
            SettingHint hint;
            GlassRow row = new GlassRow { Id = id, Label = name, Kind = kind, Advanced = advanced, Hint = fallback };
            if (hints.TryGetValue(control, out hint)) row.Hint = hint.Exact ?? hint.Text;
            glassControls.Add(control);
            row.Shown = delegate { return GlassShown(control); };
            row.Dimmed = delegate { return GlassDimmed(control); };
            section.Rows.Add(row);
            return row;
        }

        private static bool GlassShown(Control control)
        {
            if (control.IsDisposed) return false;
            Key key = control as Key;
            if (key != null) return key.VisibleHere;
            Entry entry = control as Entry;
            if (entry != null) return entry.VisibleHere;
            return true;
        }

        private static bool GlassDimmed(Control control)
        {
            if (!control.Enabled) return true;
            Key key = control as Key;
            if (key != null) return key.Dimmed;
            Toggle toggle = control as Toggle;
            return toggle != null && toggle.Dimmed;
        }

        private static bool GlassEnabled(Control control) { return control.Enabled && GlassShown(control); }

        private static Func<string> GlassText(Control control, bool tail = false)
        {
            string text = GlassWords(control.Text, tail);
            control.TextChanged += delegate { text = GlassWords(control.Text, tail); };
            return delegate { return text; };
        }

        private static string GlassWords(string text, bool tail)
        {
            int at = tail ? text.IndexOf(": ", StringComparison.Ordinal) : -1;
            return at < 0 ? text : text.Substring(at + 2);
        }

        private void GlassClick(Key key) { GlassClick(key, key.Press); }

        private void GlassClick(Control control, Action click)
        {
            if (!GlassEnabled(control)) return;
            Control before = glassPressed;
            glassPressed = control;
            try { click(); }
            finally { glassPressed = before; }
        }

        private bool GlassMenuHere(Control under) { return !Visible && under == glassPressed; }

        private void GlassShowMenu(ContextMenuStrip menu, Control under, bool left = false)
        {
            if (GlassMenuHere(under)) menu.Show(Cursor.Position);
            else if (left) menu.Show(under, new Point(under.Width, under.Height), ToolStripDropDownDirection.BelowLeft);
            else menu.Show(under, new Point(0, under.Height));
        }

        private void GlassBand(GlassSection section, string label, Key key, string alias = null)
        {
            key = GlassFind(section, label, key, alias);
            if (key == null) return;
            section.Band.Add(new GlassBandButton
            {
                Label = label,
                Press = delegate { GlassClick(key); },
                Shown = delegate { return GlassShown(key); },
                Dimmed = delegate { return GlassDimmed(key); }
            });
        }

        private GlassRow GlassAction(GlassSection section, string id, string name, string kind, bool advanced, string hint, Key key, string alias = null, string oldSection = null, bool tail = false)
        {
            key = GlassFind(section, name, key, alias, oldSection);
            if (key == null) return null;
            GlassRow row = GlassAdd(section, id, name, kind, advanced, hint, key);
            row.Value = GlassText(key, tail);
            row.Button = tail ? GlassText(key) : row.Value;
            row.Press = delegate { GlassClick(key); };
            return row;
        }

        private GlassRow GlassSwitch(GlassSection section, string id, string name, bool advanced, string hint, Toggle toggle)
        {
            toggle = GlassFind(section, name, toggle);
            GlassRow row = GlassAdd(section, id, name, "pick", advanced, hint, toggle);
            GlassSwitchLogic(row, delegate { return toggle.Checked; }, delegate { return GlassEnabled(toggle); }, toggle.Press);
            return row;
        }

        private static void GlassSwitchLogic(GlassRow row, Func<bool> on, Func<bool> enabled, Action flip)
        {
            row.Options = delegate { return GlassSwitchNames; };
            row.On = on;
            row.Index = delegate { return on() ? 1 : 0; };
            row.Value = delegate { return GlassSwitchNames[on() ? 1 : 0]; };
            row.OptionEnabled = delegate(int at) { return at >= 0 && at < 2 && enabled(); };
            row.Flip = delegate { if (enabled()) flip(); };
            row.Pick = delegate(int at) { if (row.OptionEnabled(at) && at != row.Index()) flip(); };
            row.Step = delegate(int by) { if (by % 2 != 0) row.Flip(); };
        }

        internal static GlassRow WindowNudgeRow(Func<bool> on, Action flip)
        {
            GlassRow row = new GlassRow { Id = "seeknudge", Label = "Nudge in hide-and-seek", Kind = "pick",
                Hint = "A hint can briefly slide an ordinary window aside. Input ends the nudge." };
            GlassSwitchLogic(row, on, delegate { return true; }, flip);
            return row;
        }

        private GlassRow GlassSlide(GlassSection section, string id, string name, string kind, bool advanced, string hint, Slider slider, string alias = null)
        {
            slider = GlassFind(section, name, slider, alias);
            GlassRow row = GlassAdd(section, id, name, kind, advanced, hint, slider);
            row.Value = delegate { return slider.Shown; };
            row.Options = delegate { return slider.Choices; };
            row.Index = delegate { return slider.Value; };
            row.OptionEnabled = delegate(int at) { return at >= 0 && at < slider.Choices.Length && GlassEnabled(slider); };
            row.Pick = delegate(int at) { if (row.OptionEnabled(at)) slider.Slide(at); };
            row.Step = delegate(int by)
            {
                if (GlassEnabled(slider)) slider.Slide((int)Math.Max(0L, Math.Min(slider.Choices.Length - 1, (long)slider.Value + by)));
            };
            return row;
        }

        private GlassRow GlassField(GlassSection section, string id, string name, string kind, bool advanced, string hint, Entry entry, Action submit, Key button = null, string caption = "", string alias = null, string oldSection = null)
        {
            entry = GlassFind(section, name, entry, alias, oldSection);
            GlassRow row = GlassAdd(section, id, name, kind, advanced, hint, entry);
            row.Secret = entry.Box.UseSystemPasswordChar;
            if (!row.Secret) row.Text = GlassText(entry.Box);
            row.Cue = delegate { return entry.Cue; };
            row.Value = row.Secret ? row.Cue : row.Text;
            row.Button = button == null ? (Func<string>)delegate { return caption; } : GlassText(button);
            row.Dimmed = delegate { return !GlassEnabled(entry) || entry.Box.ReadOnly || button != null && !GlassEnabled(button); };
            row.Submit = delegate(string text)
            {
                if (row.Dimmed()) return;
                entry.Box.Text = text ?? "";
                submit();
            };
            return row;
        }

        private sealed class GlassMenuChoices
        {
            private readonly ContextMenuStrip menu;
            private readonly Predicate<ToolStripMenuItem> keep;
            private readonly List<ToolStripMenuItem> items = new List<ToolStripMenuItem>();
            private string[] names = GlassRow.Empty;

            internal GlassMenuChoices(ContextMenuStrip menu, Predicate<ToolStripMenuItem> keep)
            {
                this.menu = menu;
                this.keep = keep;
            }

            private void Read(ToolStripItemCollection group)
            {
                for (int i = 0; i < group.Count; i++)
                {
                    ToolStripMenuItem item = group[i] as ToolStripMenuItem;
                    if (item == null || !item.Available) continue;
                    if (item.HasDropDownItems) Read(item.DropDownItems);
                    else if (keep == null || keep(item)) items.Add(item);
                }
            }

            private void Read()
            {
                items.Clear();
                Read(menu.Items);
            }

            internal string[] Options()
            {
                Read();
                if (names.Length == items.Count)
                {
                    int at = 0;
                    while (at < names.Length && names[at] == items[at].Text) at++;
                    if (at == names.Length) return names;
                }
                names = new string[items.Count];
                for (int i = 0; i < names.Length; i++) names[i] = items[i].Text;
                return names;
            }

            internal int Index()
            {
                Read();
                return Checked();
            }

            private int Checked()
            {
                for (int i = 0; i < items.Count; i++) if (items[i].Checked) return i;
                return -1;
            }

            private bool Enabled(int at) { return at >= 0 && at < items.Count && items[at].Enabled; }

            internal bool OptionEnabled(int at)
            {
                Read();
                return Enabled(at);
            }

            internal void Pick(int at)
            {
                Read();
                if (Enabled(at)) items[at].PerformClick();
            }

            internal void Step(int by)
            {
                if (by == 0) return;
                Read();
                int count = items.Count, at = Checked();
                if (at < 0) at = by > 0 ? -1 : 0;
                int way = by > 0 ? 1 : -1;
                for (int i = 0; i < count; i++)
                {
                    at = (at + count + way) % count;
                    if (Enabled(at))
                    {
                        if (!items[at].Checked) items[at].PerformClick();
                        return;
                    }
                }
            }
        }

        private GlassRow GlassMenu(GlassSection section, string id, string name, string kind, bool advanced, string hint, Key key, ContextMenuStrip menu,
            string alias = null, string oldSection = null, bool tail = false, Predicate<ToolStripMenuItem> keep = null)
        {
            key = GlassFind(section, name, key, alias, oldSection);
            GlassRow row = GlassAdd(section, id, name, kind, advanced, hint, key);
            GlassMenuChoices choices = new GlassMenuChoices(menu, keep);
            row.Value = GlassText(key, tail);
            row.Options = choices.Options;
            row.Index = choices.Index;
            row.OptionEnabled = delegate(int at) { return GlassEnabled(key) && choices.OptionEnabled(at); };
            row.Pick = delegate(int at) { if (GlassEnabled(key)) choices.Pick(at); };
            row.Step = delegate(int by) { if (GlassEnabled(key)) choices.Step(by); };
            row.Open = delegate { GlassClick(key); };
            return row;
        }

        private GlassRow GlassTimer(GlassSection section, string id, string name, bool advanced, string hint, CareKind kind)
        {
            Toggle toggle = GlassFind(section, name, careToggles[(int)kind]);
            Key clock = GlassFind(section, name + " time", careTimes[(int)kind]);
            GlassRow row = GlassAdd(section, id, name, "timer", advanced, hint, toggle);
            int[] times = CareSteps(kind);
            string[] names = Array.ConvertAll(times, delegate(int time) { return CareTimeName(kind, time); });
            row.Value = GlassText(clock);
            row.Options = delegate { return names; };
            row.Index = delegate { return Array.IndexOf(names, row.Value()); };
            row.OptionEnabled = delegate(int at) { return at >= 0 && at < names.Length && GlassEnabled(clock); };
            row.On = delegate { return toggle.Checked; };
            row.Flip = delegate { if (GlassEnabled(toggle)) toggle.Press(); };
            row.Pick = delegate(int at)
            {
                if (!row.OptionEnabled(at)) return;
                CareChoices(kind);
                careMenu.Items[at].PerformClick();
            };
            row.Step = delegate(int by)
            {
                if (by == 0) return;
                int at = row.Index();
                row.Pick(at < 0 ? (by < 0 ? names.Length - 1 : 0) : (at + by % names.Length + names.Length) % names.Length);
            };
            row.Open = delegate { GlassClick(clock); };
            return row;
        }

        private void GlassKeys(GlassSection section, string id, string name, string kind, bool advanced, string hint, Key key, string alias)
        {
            GlassRow row = GlassAction(section, id, name, kind, advanced, hint, key, alias, tail: true);
            row.Picking = delegate { return PickedKey == key; };
            row.Note = GlassText(keysNote);
        }

        internal bool GlassKey(Keys keys, bool repeated)
        {
            if (!glassPicking || !Picking) return false;
            TakeKeyPress(keys, repeated);
            return true;
        }

        private void TakeKeyPress(Keys keys, bool repeated)
        {
            if (!EndsPicking(keys, repeated)) TakeKeys(keys, WinHeld());
        }

        private void GlassPair(GlassSection section, string id, string name, bool advanced, string hint, Key first, Key second)
        {
            first = GlassFind(section, first.Text, first);
            second = GlassFind(section, second.Text, second);
            GlassRow row = GlassAdd(section, id, name, "pair", advanced, hint, first);
            Key[] keys = { first, second };
            string[] labels = { first.Text, second.Text };
            row.Options = delegate { return labels; };
            row.OptionEnabled = delegate(int at) { return at >= 0 && at < keys.Length && GlassEnabled(keys[at]); };
            row.Pick = delegate(int at) { if (row.OptionEnabled(at)) GlassClick(keys[at]); };
            row.Press = delegate { row.Pick(0); };
        }

        private GlassRow GlassRungs(GlassSection section, string id, string name, Rung[] keys, string oldSection)
        {
            for (int i = 0; i < keys.Length; i++) keys[i] = GlassFind(section, keys[i].Text, keys[i], null, oldSection);
            GlassRow row = GlassAdd(section, id, name, "pick", false, "", keys[keys.Length - 1]);
            string[] labels = Array.ConvertAll(keys, delegate(Rung key) { return key.Text; });
            row.Options = delegate { return labels; };
            row.Index = delegate
            {
                for (int at = 0; at < keys.Length; at++) if (keys[at].Checked) return at;
                return -1;
            };
            row.Value = delegate { int at = row.Index(); return at < 0 ? "" : labels[at]; };
            row.OptionEnabled = delegate(int at) { return at >= 0 && at < keys.Length && GlassEnabled(keys[at]); };
            row.Pick = delegate(int at) { if (row.OptionEnabled(at)) keys[at].Press(); };
            row.Step = delegate(int by)
            {
                int at = row.Index() + Math.Sign(by);
                if (by != 0) row.Pick(at);
            };
            return row;
        }

        private GlassRow GlassIntro(GlassSection section, string id, string name, bool advanced, string hint)
        {
            GlassRow row = GlassSwitch(section, id, name, advanced, hint, intro);
            row.Kind = "pickbtn";
            Func<string> chosen = GlassText(introPick);
            string[] ids = null, labels = null;
            string mod = null;
            int offered = -1;
            Action update = delegate
            {
                int mask = 0;
                for (int i = 0; i < Intros.Built.Length; i++) if (Intros.Offered(Intros.Built[i])) mask |= 1 << i;
                string title = capri.IntroModName;
                if (mask == offered && mod == title) return;
                offered = mask;
                mod = title;
                List<string> picks = new List<string> { null };
                List<string> names = new List<string> { GlassSwitchNames[0] };
                for (int i = 0; i < Intros.Built.Length; i++)
                {
                    if ((mask & (1 << i)) == 0) continue;
                    picks.Add(Intros.Built[i]);
                    names.Add(Intros.NameOf(Intros.Built[i]));
                }
                if (mod != null) { picks.Add(Intros.FromMods); names.Add(mod); }
                ids = picks.ToArray();
                labels = names.ToArray();
            };
            row.Options = delegate { update(); return labels; };
            row.Index = delegate { update(); return !row.On() ? 0 : Array.IndexOf(ids, capri.IntroPick); };
            row.Value = delegate { int at = row.Index(); return at < 0 ? chosen() : labels[at]; };
            row.OptionEnabled = delegate(int at) { return at >= 0 && at < row.Options().Length && GlassEnabled(intro) && (at == 0 || GlassEnabled(introPick)); };
            row.Pick = delegate(int at)
            {
                if (!row.OptionEnabled(at)) return;
                if (at != 0) capri.SetIntroPick(ids[at], true);
                else if (row.On()) row.Flip();
            };
            row.Step = delegate(int by)
            {
                if (by == 0) return;
                int at = row.Index(), count = labels.Length;
                row.Pick((at + by % count + count) % count);
            };
            row.Button = delegate { return "Preview"; };
            row.Press = delegate { GlassClick(introPick); };
            return row;
        }

        internal List<GlassSection> GlassSections()
        {
            if (glassSections != null)
            {
                GlassRefreshPrivacyRows();
                return glassSections;
            }
            glassSections = new List<GlassSection>();
            GlassSection section;

            section = GlassGroup("setup", "SET ONCE", "spark", "cy");
            GlassMenu(section, "freevoice", "Free voice", "pick", false, "Which of her free voices she uses.", freeVoices, freeMenu, "Free voice style", "VOICE", true, GlassFreeVoiceOption).Busy = delegate { return capri.SettingUpVoice || capri.GettingTongue != null; };
            GlassRow hdOptions = new GlassRow { Id = "hd_voice_options", Label = "HD voice / more voices", Kind = "act", Hint = "Pick or replace an HD voice clip, or manage local voices." };
            hdOptions.Button = delegate { return "Voice options"; };
            hdOptions.Shown = delegate { return GlassShown(freeVoices); };
            hdOptions.Dimmed = delegate { return !GlassEnabled(freeVoices); };
            hdOptions.Press = delegate { GlassClick(freeVoices); };
            section.Rows.Add(hdOptions);
            GlassRow hdCpu = new GlassRow { Id = "hd_cpu", Label = QwenVoice.CpuChoice, Kind = "pick", Hint = "Run her HD voice on your CPU instead of your graphics card. Slower, and 16 GB of RAM is best." };
            hdCpu.Shown = delegate { return GlassShown(freeVoices); };
            hdCpu.Dimmed = delegate { return !GlassEnabled(freeVoices); };
            GlassSwitchLogic(hdCpu, delegate { return capri.HdCpu; }, delegate { return GlassEnabled(freeVoices); }, capri.ToggleHdCpu);
            section.Rows.Add(hdCpu);
            GlassRow mic = GlassMenu(section, "mic", "Mic", "pickbtn", false, "The mic she listens to. Test it once.", mics, micMenu, "Microphone", "VOICE", true, delegate(ToolStripMenuItem item) { return item.Text != CheckingMics; });
            mic.Button = GlassText(micTest);
            mic.Press = delegate { GlassClick(micTest); };
            mic.Note = GlassText(voiceNote);
            GlassMenu(section, "speaker", "Her speaker", "pick", false, "Her speaker: Default follows Windows.", speakers, speakerMenu, "Her speaker", "VOICE", true, delegate(ToolStripMenuItem item) { return item.Text != CheckingSpeakers; });
            if (discordBotKey != null) GlassAction(section, "bot", "Discord bot", "act", false, "Bring her into your server as your own bot. Opens the Discord Bot sheet.", discordBotKey, "Discord Bot", "CAPRI");
            GlassRungs(section, "voice_mode", "Voice", (Rung[])voiceRungs.Clone(), "VOICE");
            GlassRow brainChange = GlassAction(section, "brain_change", "Change her brain", "act", false, "", changeBrain, "Change her brain", "BRAIN");
            brainChange.Value = GlassText(brainKind);
            brainChange.Text = GlassText(brainName);
            brainChange.Note = GlassText(brainNote);
            GlassRow brainSetup = GlassAction(section, "brain_setup", "Set up her brain", "act", false, "", setup, oldSection: "BRAIN");
            brainSetup.Busy = delegate { return capri.SettingUp; };
            brainSetup.Note = GlassText(brainNote);
            GlassAction(section, "brain_refresh", "Built-in", "act", false, "", refresh, "Refresh", "BRAIN").Value = GlassText(brainNote);
            ShowSpendLine();
            GlassAction(section, "spend", "Spend", "act", false, "", spendKey, oldSection: "CAPRI").Value = GlassText(spendLine);
            GlassAction(section, "model", "Brain model", "act", false, "", models, oldSection: "BRAIN");
            GlassAction(section, "custom_voice_setup", "Set up your voice model", "act", false, "", setUpModel, oldSection: "VOICE");
            GlassAction(section, "voice_guide", "Setup guide", "act", false, "", keyHelp, oldSection: "VOICE");
            GlassAction(section, "voice_model", "Voice model", "act", false, "", customVoice, "Your voice model", "VOICE");
            GlassMenu(section, "cloud_voice_service", "Cloud voice service", "pick", false, "", cloudPick, cloudMenu, oldSection: "VOICE");
            GlassAction(section, "cloud_voice_setup", "Cloud voice setup", "act", false, "", cloudVoice, oldSection: "VOICE");
            GlassField(section, "voice_key", "ElevenLabs API key", "field", false, "", keyEntry, Connect, connect, oldSection: "VOICE");
            GlassRow voiceId = GlassField(section, "voice_id", "Voice ID", "field", false, "", voiceEntry, UseVoiceId, oldSection: "VOICE");
            voiceId.Open = delegate { if (voiceEntry.Opens) GlassClick(voiceEntry, voiceEntry.Open); };
            GlassMenu(section, "speech_model", "Speech model", "pick", false, "", speechModels, speechModelMenu, oldSection: "VOICE");
            GlassRow free = GlassAction(section, "get_free_voice", "Get free voice", "act", false, "", freeSetup, oldSection: "VOICE");
            free.Busy = delegate { return capri.SettingUpVoice; };
            free.Note = GlassText(installNote);
            for (int i = 0; i < hearingFixes.Length; i++)
            {
                GlassRow fix = GlassAction(section, "hearing_fix" + (i + 1), "Hearing help", "act", false, "", hearingFixes[i], "Hearing fix", "VOICE");
                fix.Busy = delegate { return capri.GlassEarsBusy; };
                fix.Note = GlassText(hearingNote);
            }

            section = GlassGroup("capri", "CAPRI", "face", "pk");
            GlassRow companion = new GlassRow { Id = "her_companion", Label = "Her companion", Kind = "act", Hint = "Choose an installed companion or restore original Capri. Keeps your memories, keys and installed packs." };
            companion.Value = delegate { return CompanionPack.Name; };
            companion.Button = delegate { return "Change"; };
            companion.Dimmed = delegate { return !Enabled; };
            companion.Press = delegate { if (Enabled) GlassChooseCompanion(); };
            section.Rows.Add(companion);
            GlassSlide(section, "size", "Size", "pick", false, "Her size.", sizeSlider);
            GlassSwitch(section, "checkin", "Check in on me", false, "Nudges for water, stretching, sleep and meals.", checkIns);
            GlassTimer(section, "ci_water", "Water", true, "How often she reminds you to drink water.", CareKind.Water);
            GlassTimer(section, "ci_stretch", "Stretch", true, "How often she reminds you to stretch.", CareKind.Stretch);
            GlassTimer(section, "ci_look", "Look away", true, "How often she tells you to rest your eyes.", CareKind.Eyes);
            GlassTimer(section, "ci_sleep", "Sleep nudge", true, "When she starts nudging you to sleep.", CareKind.Late);
            GlassTimer(section, "ci_meals", "Meals", true, "How long between meal reminders.", CareKind.Meal);
            GlassTimer(section, "ci_break", "Game break", true, "How long you play before she suggests a break.", CareKind.Game);
            GlassTimer(section, "ci_bored", "Bored", true, "How long she waits before she gets bored.", CareKind.Bored);
            GlassAction(section, "cilines", "Edit check-in lines", "wide", true, "Edit her check-in lines in check-ins.md; remove lines to silence a check-in.", careEdit);
            GlassSlide(section, "popins", "Pop-ins", "pick", true, "How often she pops in to say hi.", pops);
            GlassAction(section, "poptimes", "Pop-in times", "wide", true, "Set the shortest and longest wait in minutes.", popTimes);
            GlassSwitch(section, "top", "Always on top", false, "She stays above your other windows.", onTop);
            GlassSlide(section, "mfsize", "Mainframe size", "pick", true, "Auto makes it bigger when Virtual Super Resolution or DSR shrinks a big desktop onto a smaller screen. Drag the Mainframe's bottom-right corner, or hold Ctrl and scroll, to size it freely.", frameSize);
            GlassSlide(section, "colours", "Mainframe colours", "pick", false, "Night City is red and cyan; Black, White and Grey change the Mainframe, her menus, the Type box and her bubble.", frameColours);
            GlassSwitch(section, "pats", "Head pats", false, "Rubbing the cursor over her gets a grin and a line.", headPats);
            GlassSlide(section, "stroke", "Pat stroke", "pick", false, "How long a stroke over her a head pat needs.", patStroke);
            GlassSwitch(section, "chaos", "Chaos when upset", false, "Insulting her can set her clones off until you hold Esc.", upsetChaos);
            GlassSwitch(section, "holo", "Hologram", false, "Clicks pass through her body, talk pill and bubble. Turn this off to give her clicks back.", hologram);
            GlassSwitch(section, "legacy", "Legacy stand", false, "She goes back to her old stand.", legacyStand);
            GlassSwitch(section, "jealous", "Jealous of other AIs", false, "Teases when another AI comes to the front.", jealousAIs);
            GlassAction(section, "mayclose", "Apps she may close", "act", false, "Choose which other AIs she may ask to close. She asks before closing, and closes none until you choose.", jealousApps);

            section = GlassGroup("you", "YOU", "you", "pk");
            GlassBand(section, "HER PERSONALITY", personalityKey, "Her personality");
            GlassBand(section, "OPEN HER NOTES", notesKey);
            GlassBand(section, "FILE EDITOR", filesKey);
            GlassMenu(section, "speak", "I speak", "pick", false, "The language you talk to her in.", languages, languageMenu, keep: delegate(ToolStripMenuItem item) { return item != languageCurrent; });
            GlassMenu(section, "answers", "She answers in", "pick", false, "The language she answers in.", answers, answerMenu);
            GlassAction(section, "callme", "What should she call you?", "act", false, "Get to know me: she asks what to call you, your pronouns and what you're into, and keeps them in me.md.", (Key)null, "Get to know me");
            GlassField(section, "name", "Name", "fieldw", false, "What should she call you?", nickname, UseNickname, caption: "Save", alias: "What should she call you?");

            section = GlassGroup("voice", "VOICE", "wave", "cy", bandNote: "APPLIES TO EVERY VOICE");
            GlassBand(section, "LAYERS", layersKey);
            GlassSlide(section, "volume", "Volume", "slide", false, "Her voice volume.", volume);
            GlassSlide(section, "pitch", "Pitch", "slide", true, "Her voice's pitch.", pitchSlider);
            GlassSlide(section, "speed", "Speed", "slide", true, "Her voice's speed.", paceSlider);
            GlassSlide(section, "robot", "Robot", "slide", true, "How robotic her voice sounds.", robotSlider);
            GlassSlide(section, "glitch", "Glitch", "slide", true, "How much her voice glitches.", glitchSlider);
            GlassSwitch(section, "listen", "Listen for Capri", false, "Say her name anywhere to chat. Keep the mic open; say her name anywhere in your sentence and she answers.", listenCapri);
            GlassRow rapidVoiceRow = new GlassRow
            {
                Id = "rapid_voice",
                Label = "Rapid voice commands",
                Kind = "pick",
                Advanced = false,
                Hint = "Fast 300 ms voice cutoff, no repeat wake word, and instant hands routing."
            };
            rapidVoiceRow.Dimmed = delegate { return !Enabled; };
            GlassSwitchLogic(rapidVoiceRow, delegate { return capri.RapidVoiceOn; }, delegate { return Enabled; }, capri.ToggleRapidVoice);
            section.Rows.Add(rapidVoiceRow);
            GlassRow hearing = GlassMenu(section, "hearing", "Hearing", "pick", false, "Which engine turns your voice into words.", hearingChoice, hearingMenu);
            hearing.Note = GlassText(hearingNote);
            hearing.Busy = delegate { return capri.GlassEarsBusy; };
            GlassSwitch(section, "callmode", "Call mode (beta)", false, "Only your mic or typing can confirm requests. Pick what she hears from the call app's name on her call panel.", callMode);
            GlassRow mixing = GlassSwitch(section, "inmic", "Her voice in your mic", false, "Her voice plays into your mic only in call mode. Pick CABLE Output or Steam Streaming Microphone in your call app.", voiceInMic);
            mixing.Note = GlassText(voiceInMicState);
            mixing.Busy = delegate { return capri.CableSetupOpen; };
            GlassMenu(section, "mixin", "Mix input", "pick", false, "Her mix's input: the mic that goes in with her voice.", mixInput, mixInputMenu, alias: "Input: default", tail: true, keep: delegate(ToolStripMenuItem item) { return item.Text != CheckingMics; });
            GlassMenu(section, "mixout", "Mix output", "pick", false, "Her mix's output: the virtual mic it plays into, which you pick as your mic in your call app.", mixOutput, mixOutputMenu, alias: "Output: none", tail: true, keep: delegate(ToolStripMenuItem item) { return item.Text != CheckingCables && !item.Text.StartsWith("Get VB-CABLE", StringComparison.Ordinal); });
            GlassSlide(section, "mixloud", "Mix loudness", "slide", false, "Her voice in your mic: loudness.", micLoudness, "Her voice in your mic: loudness");
            GlassRow cable = GlassAction(section, "vb_cable", "Get VB-CABLE", "act", false, "", cableKey);
            cable.Busy = mixing.Busy;
            cable.Note = mixing.Note;
            GlassRow credit = GlassAdd(section, "vb_credit", "VB-CABLE", "act", false, CableSetup.Credit, voiceInMicNote);
            credit.Value = GlassText(voiceInMicNote);
            credit.Button = credit.Value;
            credit.Shown = delegate { return credit.Value() == CableSetup.Credit; };
            credit.Press = delegate { if (GlassEnabled(voiceInMicNote) && credit.Shown()) PressCableCredit(); };
            GlassAction(section, "mix_how", "How to", "act", false, "", mixHow);

            section = GlassGroup("sounds", "SOUNDS", "speaker", "cy");
            GlassSlide(section, "sfx", "Sounds", "slide", false, "Sound effects volume.", sounds);
            GlassRow frameSounds = new GlassRow { Id = "mfsounds", Label = "Mainframe sounds", Kind = "pick", Hint = "Play sounds in the Mainframe." };
            frameSounds.Dimmed = delegate { return !Enabled; };
            GlassSwitchLogic(frameSounds, delegate { return capri.MainframeSounds; }, delegate { return Enabled; }, capri.ToggleMainframeSounds);
            section.Rows.Add(frameSounds);
            GlassSwitch(section, "typing", "Typing sound", false, "A soft typing sound while her text replies type out.", typing);
            GlassSlide(section, "soundset", "Sound set", "pick", false, "Her set of sound effects.", chimeSet);
            GlassSlide(section, "chimevol", "Chime volume", "slide", false, "How loud her chimes are.", chimeVolume);
            GlassSwitch(section, "sent", "Message sent", false, "A soft rising tick when your typed message goes to her.", chimeSent);
            GlassSwitch(section, "heard", "Heard you", false, "A soft falling tick when she's heard you finish talking.", chimeHeard);
            GlassSwitch(section, "listening", "Listening", false, "A chime when she starts listening.", chimeListening);

            section = GlassGroup("watch", "WATCH", "eye", "cy");
            GlassMenu(section, "screens", "Screens", "pick", false, "Which screens she watches.", screens, screenMenu, "Screens to watch").Note = delegate { return ScreenNoteText ?? ""; };
            GlassSwitch(section, "remember", "Remember what she sees", false, "What she saw on your screen stays in her memory for three hours even when she said nothing about it.", caughtUp);
            GlassSlide(section, "every", "Every", "pick", false, "Time between desktop glances. Off also stops background looks at your game.", gap);
            GlassSlide(section, "wam", "Watch-along memory", "pick", true, "Lines of PC dialogue held in memory while watching together.", watchMemory);

            section = GlassGroup("games", "GAMES", "games", "gd");
            section.Rows.Add(WindowNudgeRow(delegate { return capri.HideAndSeekNudge; }, capri.ToggleHideAndSeekNudge));
            GlassBand(section, "PLAY...", miniGames, "Mini-games");
            GlassBand(section, "CONTROLS", gameNotes, "Game controls");
            GlassSlide(section, "comments", "Comments", "pick", false, "Game audio and supported game logs can still trigger reactions with Watch off. Chatty adds occasional screen looks when Watch is on.", comments);
            GlassSwitch(section, "live", "Live reactions", false, "Quick lines on the right of a full-screen game when something happens, while her game comments run.", liveReactions);
            GlassSlide(section, "sens", "Sound sensitivity", "slide", false, "Lower it if your headset is turned down but Windows is at 100% and she reacts to every sound.", gameSoundLevel);

            section = GlassGroup("clips", "CLIPS", "clips", "gd", hint: "FPS can drop under load or for longer clips. Folder changes apply to future clips.");
            GlassSwitch(section, "clip", "Clip my games", false, "Keeps recent game video and PC sound in memory while the game is in front.", clipGames);
            GlassSwitch(section, "bigm", "Save big moments", false, "Turns on Clip my games; her game comments can save a clip using your default length.", clipMoments);
            GlassAction(section, "folder", "Save folder", "act", false, "Choose the folder for future clips.", clipChoose, "Save folder").Value = GlassText(clipPath);
            GlassAction(section, "openclips", "Open clips folder", "wide", false, "Open your selected clips folder.", clipsFolder);
            GlassSlide(section, "len", "Default length", "pick", false, "How long a saved clip is.", clipLength);
            GlassSlide(section, "fps", "Frame rate", "pick", false, "FPS can drop under load or for longer clips.", clipRate);
            GlassSlide(section, "res", "Resolution", "pick", false, "The most her clips record at.", clipSize);
            GlassSlide(section, "bitrate", "Video bitrate", "pick", false, "Higher looks sharper and makes bigger files.", clipBits);

            section = GlassGroup("habits", "HABITS", "habits", "bl");
            GlassBand(section, "OBSIDIAN VAULT", (Key)null);
            GlassBand(section, "OPEN HER MEMORIES", memoriesKey, "Her memories");
            GlassBand(section, "HER GIFS", gifsKey);
            GlassSwitch(section, "startwin", "Start with Windows", false, "She wakes up when your PC does.", startup);
            GlassSwitch(section, "ondiscord", "Show on Discord", false, "Shows what she's up to on your Discord profile.", discordSwitch);
            GlassSwitch(section, "chats", "Remember our chats", false, "She keeps daily transcripts and memories.md on this PC, never uploaded.", remembering);
            GlassRow points = new GlassRow { Id = "points_rewards", Label = "Points and rewards", Kind = "pick", Hint = "Off: no points, Max passes, titles or designs, and nothing is sent to the points server." };
            points.Dimmed = delegate { return !Enabled; };
            points.Note = delegate { return capri.PointsSettingNote; };
            GlassSwitchLogic(points, delegate { return capri.PointsOn; }, delegate { return Enabled; }, delegate { capri.SetPointsOn(!capri.PointsOn); });
            section.Rows.Add(points);
            GlassAction(section, "security", "Security", "wide", false, "Asks before paying or what you didn't say. Opens the Security sheet.", security, tail: true).Note = GlassText(blackwallNote);
            GlassSlide(section, "power", "Power saver", "pick", false, "How lightly she runs in games, or always.", powerSaver);
            GlassRow motion = new GlassRow { Id = "motion", Label = "Mainframe motion", Kind = "pick", Hint = "Auto follows Windows animation effects. Light keeps fades and drops big moves." };
            motion.Options = delegate { return GlassMotionNames; };
            motion.Index = delegate { return capri.MainframeMotion; };
            motion.Value = delegate { return GlassMotionNames[capri.MainframeMotion]; };
            motion.OptionEnabled = delegate(int at) { return at >= 0 && at < GlassMotionNames.Length && Enabled; };
            motion.Pick = delegate(int at) { if (motion.OptionEnabled(at)) capri.SetMainframeMotion(at); };
            motion.Step = delegate(int by) { if (Enabled) capri.SetMainframeMotion(Math.Max(0, Math.Min(GlassMotionNames.Length - 1, capri.MainframeMotion + by))); };
            motion.Dimmed = delegate { return !Enabled; };
            section.Rows.Add(motion);
            string[] pointsAboveNames = { "On", "Mainframe only", "Off" };
            GlassRow ptsAbove = new GlassRow { Id = "points_above", Label = "Points above her", Kind = "pick", Hint = "Show the small points chip and coin above her when Mainframe is closed. Held back in calls, streams and jobs." };
            ptsAbove.Options = delegate { return pointsAboveNames; };
            ptsAbove.Index = delegate { return capri.PointsAboveMode; };
            ptsAbove.Value = delegate { return pointsAboveNames[capri.PointsAboveMode]; };
            ptsAbove.OptionEnabled = delegate(int at) { return at >= 0 && at < pointsAboveNames.Length && Enabled; };
            ptsAbove.Pick = delegate(int at) { if (ptsAbove.OptionEnabled(at)) capri.SetPointsAboveMode(at); };
            ptsAbove.Step = delegate(int by) { if (Enabled) capri.SetPointsAboveMode((capri.PointsAboveMode + pointsAboveNames.Length + by) % pointsAboveNames.Length); };
            ptsAbove.Dimmed = delegate { return !Enabled; };
            section.Rows.Add(ptsAbove);
            GlassSlide(section, "musicapp", "Music app", "pick", false, "Where she plays music when you don't name an app.", musicApp);
            GlassSwitch(section, "lite", "Lite mode", false, "For weak PCs: her brain on this PC stays off, she draws lighter and uses her free voice.", liteMode);
            GlassRow choices = new GlassRow { Id = "litechoices", Label = "Capri Lite presets", Kind = "act", Hint = "Choose individual features, switch to a still image or restore your setup." };
            choices.Value = delegate { return capri.LiteNow().Bits == 0 ? "PNG only" : ""; };
            choices.Button = delegate { return "Choose"; };
            choices.Dimmed = delegate { return !Enabled; };
            choices.Press = delegate { if (Enabled) OpenLiteChoices(); };
            section.Rows.Add(choices);
            GlassAction(section, "whyslow", "Why slow?", "act", false, "She checks what's slowing her down on this PC and tells you what would help.", whySlow);
            GlassSlide(section, "fullscr", "In full screen", "pick", true, "Whether she stays or hides, and whether her mini player stays over borderless full screen.", fullScreen);
            GlassSlide(section, "explore", "Explore after", "pick", true, "She scrolls a browser or reader page without moving your mouse, and your input stops her.", exploreAfter);

            section = GlassGroup("moves", "MOVES", "moves", "gd", true);
            GlassSwitch(section, "mini", "Mini player", false, "It shows what's playing while music plays, and she sits on it.", miniPlayer);
            GlassSlide(section, "wander", "Wander", "pick", false, "How much she wanders.", wander);
            GlassSlide(section, "sleep", "Sleep", "pick", false, "How long a still PC takes to send her to sleep; five minutes still reads as you being away.", sleepAfter);
            GlassSwitch(section, "sit", "Sit on windows", false, "She lands on the top edges of your windows.", sitOnWindows);
            GlassSwitch(section, "dance", "Dance to music", false, "She dances while your music plays.", dance);
            GlassIntro(section, "glitchin", "Glitch in at startup", false, "Startup animation: pick which one plays, with a live preview of each.");

            section = GlassGroup("keys", "KEYS", "keys", "bl", true);
            GlassBand(section, "Off", clearKeys, "Turn push to talk off");
            GlassBand(section, "Confirm", confirmKeys, "Confirm keys");
            GlassBand(section, "Cancel", cancelKeys, "Cancel keys");
            GlassKeys(section, "k_talk", "Talk", "keys", false, "Her talk key. Click, press new keys, then Confirm.", talkKeys, "Talk key");
            GlassRow peekRow = new GlassRow
            {
                Id = "k_peek", Label = "Peek auto-hide", Kind = "sw",
                Hint = "When hidden, pressing Talk pops her in with mic live and auto-hides her after she answers.",
                On = delegate { return capri.PeekAutoHide; },
                Flip = delegate { capri.SetPeekAutoHide(!capri.PeekAutoHide); }
            };
            section.Rows.Add(peekRow);
            GlassKeys(section, "k_mute", "Mute mic", "keys", false, "Her mute key. Click, press new keys, then Confirm.", muteKeys, "Mute mic key");
            GlassKeys(section, "k_type", "Type", "keys", false, "Her typing key. Click, press new keys, then Confirm.", typeKeys, "Type key");
            GlassKeys(section, "k_hide", "Hide/show", "keys", false, "Her hide key. Click, press new keys, then Confirm.", hideKeys, "Hide / Show key");
            GlassKeys(section, "k_quiet", "Quiet", "keys", false, "She only talks when you talk to her until you press it again.", quietKeys, "Quiet key");
            GlassKeys(section, "k_ptt", "Push to talk", "text", false, "Hold it to talk to her, with a game in front too.", pushKeys, "Push to talk key");
            GlassKeys(section, "k_game", "Gaming Mode", "keys", false, "Turns game comments off. Only GAMES > Comments turns them back on.", gameKeys, "Gaming Mode key");
            GlassKeys(section, "k_main", "Mainframe", "keys", false, "Opens her Mainframe from anywhere, and closes it when it's in front.", frameKeys, "Mainframe key");
            GlassKeys(section, "k_scan", "Scanner", "keys", false, "While SCANNER > Scanner is on, hold it and she tags the window in front.", scanKeys, "Scanner key");

            section = GlassGroup("brainx", "BRAIN", "brain", "pk", true);
            GlassMenu(section, "husk", "Code/Husk Mode", "pick", false, "Pick a coding assistant for Code/Husk Mode, or leave it Off.", huskMode, huskMenu, keep: delegate(ToolStripMenuItem item) { return item != huskVerbosityItem; }).Busy = delegate { return capri.HuskChanging; };
            GlassMenu(section, "thinking", "Thinking", "pick", false, "How much her brain thinks before it answers.", thinkingLevel, thinkingMenu);
            GlassAction(section, "xjson", "Extra request JSON", "act", false, "A JSON object added to every request her brain sends.", thinkingExtra);
            GlassSwitch(section, "fast", "Fast hands in games", false, "On a Claude key she plays games on Claude Haiku, which moves about three times faster and costs far less.", fastHands);
            GlassRow decisionRow = new GlassRow
            {
                Id = "decision_model",
                Label = "Fast decision model",
                Kind = "pick",
                Advanced = false,
                Hint = "Fast clicks via GPT-6 Luna Decisions or Nemotron 8B; falls back when unsure."
            };
            decisionRow.Options = delegate { return Companion.DecisionModeLabels; };
            decisionRow.Index = delegate { return capri.DecisionModeIndex; };
            decisionRow.Value = delegate { return Companion.DecisionModeLabels[capri.DecisionModeIndex]; };
            decisionRow.On = delegate { return capri.DecisionModeIndex > 0; };
            decisionRow.Note = delegate { return capri.DecisionModeNote; };
            decisionRow.OptionEnabled = delegate(int at) { return at >= 0 && at < Companion.DecisionModeLabels.Length && Enabled; };
            decisionRow.Pick = delegate(int at) { if (decisionRow.OptionEnabled(at)) capri.SetDecisionMode(at); };
            decisionRow.Step = delegate(int by) { if (Enabled) capri.SetDecisionMode((capri.DecisionModeIndex + by + Companion.DecisionModeLabels.Length) % Companion.DecisionModeLabels.Length); };
            decisionRow.Flip = delegate { if (Enabled) capri.SetDecisionMode((capri.DecisionModeIndex + 1) % Companion.DecisionModeLabels.Length); };
            section.Rows.Add(decisionRow);
            GlassRow allowLunaRow = new GlassRow
            {
                Id = "allow_luna_decisions",
                Label = "Allow Free GPT-6 Luna fast decisions",
                Kind = "pick",
                Advanced = false,
                Hint = "Opt-in: sends active window titles & UI button labels to OpenAI for faster novel steps when using non-Luna brains."
            };
            GlassSwitchLogic(allowLunaRow, delegate { return capri.AllowLunaDecisionsOn; }, delegate { return Enabled; }, delegate { capri.ToggleAllowLunaDecisions(); });
            section.Rows.Add(allowLunaRow);
            GlassRow decisionPackRow = new GlassRow
            {
                Id = "decision_pack",
                Label = "Decision model pack",
                Kind = "act",
                Advanced = false,
                Hint = "Local Nemotron 3.5 Decision 8B + Vulkan engine."
            };
            decisionPackRow.Value = delegate { return capri.DecisionPackValue; };
            decisionPackRow.Button = delegate { return capri.DecisionPackButton; };
            decisionPackRow.Note = delegate { return capri.DecisionPackNote; };
            decisionPackRow.Busy = delegate { return capri.DecisionInstalling; };
            decisionPackRow.Dimmed = delegate { return !Enabled || capri.DecisionCudaInstalling || capri.DecisionRocmInstalling; };
            decisionPackRow.Press = delegate { if (Enabled && !capri.DecisionCudaInstalling && !capri.DecisionRocmInstalling) capri.StartOrToggleDecisionInstall(); };
            section.Rows.Add(decisionPackRow);
            GlassRow decisionFolderRow = new GlassRow
            {
                Id = "decision_folder",
                Label = "Decision model folder",
                Kind = "act",
                Advanced = false,
                Hint = "Pick another drive if C: is low on space (~5.5 GB for Q4, ~9.5 GB for Q8)."
            };
            decisionFolderRow.Value = delegate { return capri.DecisionFolderValue; };
            decisionFolderRow.Button = delegate { return "Choose"; };
            decisionFolderRow.Note = delegate { return capri.DecisionFolderNote; };
            decisionFolderRow.Dimmed = delegate { return !Enabled || capri.DecisionBusy; };
            decisionFolderRow.Press = delegate { if (Enabled && !capri.DecisionBusy) PickDecisionFolder(); };
            section.Rows.Add(decisionFolderRow);
            GlassRow decisionCudaRow = new GlassRow
            {
                Id = "decision_cuda",
                Label = "CUDA speedup",
                Kind = "act",
                Advanced = false,
                Hint = "Optional NVIDIA CUDA 12.4 engine for faster local steps (~200 ms)."
            };
            decisionCudaRow.Shown = delegate { return capri.ShowDecisionCudaRow; };
            decisionCudaRow.Value = delegate { return capri.DecisionCudaValue; };
            decisionCudaRow.Button = delegate { return capri.DecisionCudaButton; };
            decisionCudaRow.Note = delegate { return capri.DecisionCudaNote; };
            decisionCudaRow.Busy = delegate { return capri.DecisionCudaInstalling; };
            decisionCudaRow.Dimmed = delegate { return !Enabled || capri.DecisionInstalling || capri.DecisionRocmInstalling; };
            decisionCudaRow.Press = delegate { if (Enabled && !capri.DecisionInstalling && !capri.DecisionRocmInstalling) capri.StartOrCancelDecisionCuda(); };
            section.Rows.Add(decisionCudaRow);
            GlassRow decisionRocmRow = new GlassRow
            {
                Id = "decision_rocm",
                Label = "ROCm speedup",
                Kind = "act",
                Advanced = false,
                Hint = "Optional AMD ROCm 10.0 engine for RDNA GPUs (RX 5000-9000)."
            };
            decisionRocmRow.Shown = delegate { return capri.ShowDecisionRocmRow; };
            decisionRocmRow.Value = delegate { return capri.DecisionRocmValue; };
            decisionRocmRow.Button = delegate { return capri.DecisionRocmButton; };
            decisionRocmRow.Note = delegate { return capri.DecisionRocmNote; };
            decisionRocmRow.Busy = delegate { return capri.DecisionRocmInstalling; };
            decisionRocmRow.Dimmed = delegate { return !Enabled || capri.DecisionInstalling || capri.DecisionCudaInstalling; };
            decisionRocmRow.Press = delegate { if (Enabled && !capri.DecisionInstalling && !capri.DecisionCudaInstalling) capri.StartOrCancelDecisionRocm(); };
            section.Rows.Add(decisionRocmRow);
            GlassRow turboRow = new GlassRow
            {
                Id = "turbo_hands",
                Label = "Turbo hands",
                Kind = "pick",
                Advanced = false,
                Hint = "Skips slow cursor glides and typing delays, preferring instant background clicks."
            };
            turboRow.Dimmed = delegate { return !Enabled; };
            GlassSwitchLogic(turboRow, delegate { return capri.TurboHandsOn; }, delegate { return Enabled; }, capri.ToggleTurboHands);
            section.Rows.Add(turboRow);
            GlassRow hudRow = new GlassRow
            {
                Id = "speedrun_hud",
                Label = "Speedrun timer HUD",
                Kind = "pick",
                Advanced = false,
                Hint = "Shows a live top-right stopwatch with per-step latency and parallel lanes."
            };
            hudRow.Dimmed = delegate { return !Enabled; };
            GlassSwitchLogic(hudRow, delegate { return capri.SpeedrunHudOn; }, delegate { return Enabled; }, capri.ToggleSpeedrunHud);
            section.Rows.Add(hudRow);
            GlassSlide(section, "replies", "Replies", "pick", false, "Reply length. No limit lets her run on, and jobs keep more room when they need it.", replies);
            GlassSlide(section, "memory", "Memory", "pick", false, "How much of the chat she keeps.", recall);
            GlassSlide(section, "bubble", "Bubble", "pick", false, "How long her replies stay up.", bubble);
            GlassSwitch(section, "follow", "Follow-up messages", false, "Sometimes she adds a second thought after her answer. Your typing or speech drops it.", followUps);
            GlassField(section, "custom", "Custom model", "field", false, "A model in Ollama, on your local server or on your key.", custom, UseCustom, caption: "Use", alias: "Custom model name").Note = GlassText(customNote);
            GlassField(section, "server", "Local server", "field", false, "Local server address.", localAddress, UseLocalAddress, caption: "Save", alias: "Local server address").Note = GlassText(customNote);
            GlassRow stay = GlassSwitch(section, "stay_model", "Stay on my model", true, "", stayOnModel);
            stay.Shown = delegate { return capri.NvidiaBrain; };
            GlassHuskVerbosity(section);

            section = GlassGroup("weather", "WEATHER", "weather", "cy", hint: "From Open-Meteo, no key. Only the city you type is sent. I never look you up by IP.");
            GlassSwitch(section, "weather", "Weather", false, "Opt in to forecasts from Open-Meteo for the city you type; off by default.", weatherSwitch);
            GlassField(section, "city", "City", "field", false, "City for the weather.", weatherCity, UseWeatherCity, caption: "Save", alias: "Weather city");

            section = GlassGroup("doom", "DOOMSCROLL", "hourglass", "rs", hint: "Sites are in personalSettings\\sys.md. Say “5 more minutes” and she gives you five.");
            GlassSlide(section, "scroll", "Scroll limit", "pick", false, "How long TikTok, YouTube Shorts, Instagram, Reddit or X can stay in front before she reacts.", doomLimit);

            section = GlassGroup("hercomp", "HER COMPUTER", "computer", "cy", hint: "Say “find me a recipe on your computer” and she does it there. Beta, Windows only.");
            GlassSwitch(section, "hc", "Her own computer", false, "She gets a little computer of her own in a separate window, with a real browser on her own profile, notes and a diary.", herComputerSwitch);
            GlassAction(section, "openhc", "Open her computer", "wide", false, "Open her computer's window.", herComputerOpen);

            section = GlassGroup("scanner", "SCANNER", "scan", "bl");
            GlassSwitch(section, "scan", "Scanner", false, "Hold Ctrl + Alt + S and I tag what's in the window in front. Tap it to keep the tags up.", scannerSwitch).Note = GlassText(scannerNote);

            glassPrivacy = GlassGroup("privacy", "PRIVACY", "keys", "bl", hint: "Choose where Capri can connect.");
            GlassPrivacySwitch("privacy.offline", "Offline", "Stop all outside connections. Local connections still work.",
                delegate { return NetGate.Offline; }, delegate { NetGate.Offline = !NetGate.Offline; });
            foreach (NetPlace place in NetGate.Places) GlassPrivacyPlace(place);
            foreach (NetPlace place in NetGate.Groups) GlassPrivacyPlace(place);
            glassPrivacyPlaces = glassPrivacy.Rows.Count;
            GlassRefreshPrivacyRows();

            section = GlassGroup("shard", "SHARD", "shard", "pk", hint: "Carry her to another PC, or keep a copy. Exports leave your keys out; backups don't.");
            GlassPair(section, "shardx", "Shard", false, "Export saves her personality, memories, voice and looks as one file, without your keys.", exportShardKey, importShardKey);

            section = GlassGroup("uninstall", "UNINSTALL", "trash", "rs", hint: "Removes her from this PC. You choose whether her memories, chats and keys go too.");
            GlassAction(section, "unin", "Uninstall Capri", "danger", false, "Remove her from this PC, and choose whether everything she knows goes too.", uninstallKey);

            section = GlassGroup("help", "HELP", "help", "cy", hint: "Status lights, what to try and a scrubbed summary for Discord helpers.");
            GlassRow helpRow = new GlassRow { Id = "help_open", Label = "Help and status", Kind = "act", Hint = "Open the Help page with status lights, her recent errors and Status for Discord helpers." };
            helpRow.Value = delegate { return "Open"; };
            helpRow.Button = helpRow.Value;
            helpRow.Press = delegate { capri.OpenHelp(); };
            section.Rows.Add(helpRow);

            List<Mic> devices = capri.HearingMics;
            MicChoices(devices);
            SpeakerChoices(capri.SpeakerDevices);
            glassMixInput = capri.MixInputPick;
            glassMixOutput = capri.MixOutputPick;
            MixInputChoices(devices);
            MixOutputItems(capri.MixChoices);
            FillScreenChoices();
            capri.LookMixOutputs();
            return glassSections;
        }

        private void GlassSyncMix()
        {
            if (glassSections == null) return;
            string input = capri.MixInputPick, output = capri.MixOutputPick;
            if (input != glassMixInput)
            {
                glassMixInput = input;
                MixInputChoices(capri.HearingMics);
            }
            if (output != glassMixOutput)
            {
                glassMixOutput = output;
                MixOutputItems(capri.MixChoices);
            }
        }

        private GlassRow GlassPrivacySwitch(string id, string label, string hint, Func<bool> on, Action flip)
        {
            GlassRow row = new GlassRow { Id = id, Label = label, Kind = "pick", Hint = hint };
            row.Dimmed = delegate { return !Enabled; };
            GlassSwitchLogic(row, on, delegate { return Enabled; }, flip);
            glassPrivacy.Rows.Add(row);
            return row;
        }

        private void GlassPrivacyPlace(NetPlace place)
        {
            GlassRow row = GlassPrivacySwitch("privacy.place." + place.Id, place.Name, place.Sends,
                delegate { return place.Id == "points" ? capri.PointsOn : NetGate.On(place.Id); },
                delegate { if (place.Id == "points") capri.SetPointsOn(!capri.PointsOn); else NetGate.Set(place.Id, !NetGate.On(place.Id)); });
            row.ShowNote = true;
            row.Note = delegate { return NetGate.Hosts(place.Id); };
        }

        internal void GlassRefreshPrivacyRows()
        {
            int revision = NetGate.Revision;
            if (glassPrivacy == null || glassPrivacyRevision == revision) return;
            glassPrivacy.Rows.RemoveRange(glassPrivacyPlaces, glassPrivacy.Rows.Count - glassPrivacyPlaces);
            foreach (string host in NetGate.Seen())
            {
                bool first = glassPrivacy.Rows.Count == glassPrivacyPlaces;
                GlassRow row = GlassPrivacySwitch("privacy.other." + host, host, "What Capri sends depends on which feature connects.",
                    delegate { return NetGate.On(host); }, delegate { NetGate.Set(host, !NetGate.On(host)); });
                row.ShowNote = true;
                row.Note = delegate { return host; };
                if (first) row.Heading = "OTHER";
            }
            glassPrivacyRevision = revision;
        }

        private static bool GlassFreeVoiceOption(ToolStripMenuItem item)
        {
            if (item.Text == "Your voice (HD)") return true;
            foreach (FreeStyle style in LocalVoice.Styles) if (item.Text == style.Name) return true;
            return false;
        }

        private void GlassHuskVerbosity(GlassSection section)
        {
            GlassRow row = GlassAdd(section, "husk_verbosity", huskVerbosityItem.Text, "pick", true, huskVerbosityItem.AccessibleName, huskMode);
            row.Hint = huskVerbosityItem.AccessibleName;
            row.Shown = delegate { return huskVerbosityItem.Available; };
            row.Dimmed = delegate { return !GlassEnabled(huskMode) || !huskVerbosityItem.Enabled; };
            GlassSwitchLogic(row, delegate { return huskVerbosityItem.Checked; }, delegate { return row.Shown() && !row.Dimmed(); }, huskVerbosityItem.PerformClick);
        }

        private void SmokeGlassPrivacy(List<string> checks)
        {
            List<GlassSection> page = GlassPageSections(null);
            GlassSection privacy = page.Find(section => section.Id == "privacy");
            if (privacy != glassPrivacy || privacy.Rows.Count != 1 + NetGate.Places.Length + NetGate.Groups.Length)
                throw new Exception("Glass Privacy did not list every place and group once.");
            GlassRow offline = privacy.Rows[0];
            if (offline.Id != "privacy.offline" || offline.On() || !offline.OptionEnabled(1))
                throw new Exception("Glass Privacy did not start with the Offline switch.");
            offline.Pick(1);
            if (!offline.On() || !NetGate.Offline) throw new Exception("Glass Privacy did not turn Offline on.");
            offline.Flip();
            if (offline.On() || NetGate.Offline) throw new Exception("Glass Privacy did not turn Offline off.");

            int index = 1;
            foreach (NetPlace place in NetGate.Places) SmokeGlassPrivacyPlace(privacy.Rows[index++], place);
            foreach (NetPlace place in NetGate.Groups) SmokeGlassPrivacyPlace(privacy.Rows[index++], place);

            const string host = "privacy-row-smoke.invalid";
            Uri url = new Uri("https://" + host + "/private?test=1");
            if (NetGate.Check(url) != null) throw new Exception("Glass Privacy's new host was not allowed.");
            if (GlassPageSections(null) != page || privacy.Rows.Count != index + 1)
                throw new Exception("Glass Privacy did not refresh its cached rows for Other.");
            GlassRow other = privacy.Rows[index];
            if (other.Heading != "OTHER" || other.Label != host || other.Note() != host || !other.On())
                throw new Exception("Glass Privacy did not show the discovered host under Other.");
            other.Pick(0);
            if (NetGate.Check(url) != host || other.On() || GlassPageSections(null) != page || privacy.Rows.Count != index + 1)
                throw new Exception("Glass Privacy did not block the Other host through its switch.");
            checks.Add("PASS Glass Privacy lists each place and group, changes the switches, and refreshes Other");
        }

        private static void SmokeGlassPrivacyPlace(GlassRow row, NetPlace place)
        {
            if (row.Id != "privacy.place." + place.Id || row.Label != place.Name || row.Hint != place.Sends ||
                !row.ShowNote || row.Note() != NetGate.Hosts(place.Id) || row.On() != NetGate.On(place.Id))
                throw new Exception("Glass Privacy did not show the hosts, help and choice for " + place.Name + ".");
            if (place.Id == "points") return;
            bool on = row.On();
            row.Step(1);
            if (row.On() == on || NetGate.On(place.Id) == on)
                throw new Exception("Glass Privacy did not change the choice for " + place.Name + ".");
            row.Pick(on ? 1 : 0);
            if (row.On() != on || NetGate.On(place.Id) != on)
                throw new Exception("Glass Privacy did not restore the choice for " + place.Name + ".");
        }

        internal void SmokeGlassRows(List<string> checks)
        {
            List<GlassSection> sections = GlassSections();
            if (sections != GlassSections() || sections.Count != 20) throw new Exception("Glass Settings lost its section list.");
            HashSet<string> ids = new HashSet<string>();
            int rows = 0;
            foreach (GlassSection section in sections)
            {
                if (section.Rows.Count == 0) throw new Exception(section.Name + " has no rows.");
                foreach (GlassRow row in section.Rows)
                {
                    if (!ids.Add(row.Id)) throw new Exception("Glass Settings repeats " + row.Id + ".");
                    string[] options = row.Options();
                    int at = row.Index();
                    if (at < -1 || at >= options.Length) throw new Exception(row.Label + " has a bad choice index.");
                    string value = row.Value(), typed = row.Text();
                    if (value == null || typed == null || row.Button() == null || row.Cue() == null || row.Note() == null)
                        throw new Exception(row.Label + " has no text.");
                    if (!ReferenceEquals(options, row.Options()) || !ReferenceEquals(value, row.Value()) || !ReferenceEquals(typed, row.Text()))
                        throw new Exception(row.Label + " keeps making new text.");
                    row.OptionEnabled(at);
                    row.Shown();
                    row.Dimmed();
                    row.Busy();
                    if (row.On != null) row.On();
                    if (row.Picking != null) row.Picking();
                    rows++;
                }
            }
            GlassSmokeRow(sections, "callme");
            if (rows < (discordBotKey == null ? 100 : 101)) throw new Exception("Glass Settings lost a board row.");
            if (sections.Find(section => section.Id == "you").Band.Count != 3 || sections.Find(section => section.Id == "habits").Band.Count != 3)
                throw new Exception("Glass Settings lost a band button.");
            checks.Add("PASS Glass Settings reads every section and row and keeps its choices");
            List<string> left = new List<string>();
            int all = 0;
            foreach (Control control in Controls)
            {
                bool setting = control is Key || control is Toggle || control is Slider || control is Rung || control is Entry;
                if (!setting) continue;
                all++;
                if (glassControls.Contains(control)) continue;
                SettingHint tip;
                string name = hints.TryGetValue(control, out tip) && !string.IsNullOrEmpty(tip.Title) ? tip.Title : (control.AccessibleName ?? control.Text);
                left.Add(control.GetType().Name + " " + (name ?? "").Replace("\r", " ").Replace("\n", " "));
            }
            checks.Add("PASS glass coverage: " + (all - left.Count) + " of " + all + " old Mainframe controls have a new Settings row; not there: " + (left.Count == 0 ? "none" : string.Join(" | ", left.ToArray())));

            bool shown = Visible, enabled = Enabled;
            Hide();
            try
            {
                bool disabledHdCpu = capri.HdCpu;
                Enabled = false;
                foreach (GlassSection section in sections)
                {
                    foreach (GlassBandButton button in section.Band) { button.Shown(); button.Dimmed(); button.Press(); }
                    foreach (GlassRow row in section.Rows)
                    {
                        if (row.Step != null) row.Step(1);
                        if (row.Pick != null) row.Pick(0);
                        if (row.Flip != null) row.Flip();
                        if (row.Press != null) row.Press();
                        if (row.Open != null) row.Open();
                        if (row.Submit != null) row.Submit(row.Text());
                    }
                }
                if (capri.HdCpu != disabledHdCpu) throw new Exception("Glass Settings changed Use CPU for HD while disabled.");
                checks.Add("PASS Glass Settings actions leave disabled controls alone");
                Enabled = true;

                string privacyError = NetGate.Smoke(delegate { SmokeGlassPrivacy(checks); });
                if (privacyError != null) throw new Exception(privacyError);
                GlassRefreshPrivacyRows();

                GlassRow check = GlassSmokeRow(sections, "checkin");
                GlassRow water = GlassSmokeRow(sections, "ci_water");
                bool on = checkIns.Checked;
                try
                {
                    if (water.Dimmed() == on) throw new Exception("Water starts with the wrong dim state.");
                    check.Flip();
                    if (checkIns.Checked == on || capri.CheckIns == on || capri.GlassSmokePreferences().CheckIns == on)
                        throw new Exception("Glass Settings did not save the check-in switch.");
                    if (!water.Shown() || water.Dimmed() != on) throw new Exception("Water did not follow the check-in switch.");
                    check.Flip();
                    if (checkIns.Checked != on || capri.CheckIns != on || capri.GlassSmokePreferences().CheckIns != on || water.Dimmed() == on)
                        throw new Exception("Glass Settings did not restore the check-in switch.");
                }
                finally { if (checkIns.Checked != on) check.Flip(); }
                checks.Add("PASS Glass Settings changes and restores the check-in switch and its dimmed timers");

                int waterAt = water.Index(), waterWas = capri.CareTime(CareKind.Water);
                if (waterAt >= 0)
                {
                    int nextWater = (waterAt + 1) % water.Options().Length;
                    try
                    {
                        water.Step(1);
                        if (water.Index() != nextWater || water.Value() != careTimes[(int)CareKind.Water].Text ||
                            capri.GlassSmokePreferences().CareTime(CareKind.Water) != CareSteps(CareKind.Water)[nextWater])
                            throw new Exception("Glass Settings did not save the water time from its menu.");
                        water.Pick(waterAt);
                        if (water.Index() != waterAt || capri.CareTime(CareKind.Water) != waterWas || capri.GlassSmokePreferences().CareTime(CareKind.Water) != waterWas)
                            throw new Exception("Glass Settings did not restore the water time.");
                    }
                    finally { if (water.Index() != waterAt) water.Pick(waterAt); }
                    checks.Add("PASS Glass Settings steps and restores a timer through its old menu");
                }

                GlassRow power = GlassSmokeRow(sections, "power");
                int saver = powerSaver.Value, nextSaver = (saver + 1) % power.Options().Length;
                try
                {
                    power.Pick(nextSaver);
                    if (powerSaver.Value != nextSaver || capri.PowerSaver != nextSaver || capri.GlassSmokePreferences().PowerSaver != nextSaver)
                        throw new Exception("Glass Settings did not save the power saver choice.");
                    power.Step(saver - nextSaver);
                    if (powerSaver.Value != saver || capri.PowerSaver != saver || capri.GlassSmokePreferences().PowerSaver != saver)
                        throw new Exception("Glass Settings did not restore the power saver choice.");
                }
                finally { if (powerSaver.Value != saver) power.Pick(saver); }
                checks.Add("PASS Glass Settings picks and steps back to the saved power saver choice");

                GlassRow loud = GlassSmokeRow(sections, "mixloud");
                int level = micLoudness.Value, nextLevel = level == 0 ? 1 : level - 1;
                int percent = capri.MicLoudness;
                try
                {
                    loud.Step(nextLevel - level);
                    if (micLoudness.Value != nextLevel || capri.MicLoudness != 50 + 10 * nextLevel || capri.GlassSmokePreferences().MicLoudness != capri.MicLoudness)
                        throw new Exception("Glass Settings did not save the mix loudness step.");
                    loud.Pick(level);
                    if (micLoudness.Value != level || capri.MicLoudness != percent || capri.GlassSmokePreferences().MicLoudness != percent)
                        throw new Exception("Glass Settings did not restore mix loudness.");
                }
                finally { if (micLoudness.Value != level) loud.Pick(level); }
                checks.Add("PASS Glass Settings steps and restores the mix loudness slider");

                GlassRow address = GlassSmokeRow(sections, "server");
                string before = capri.LocalAddress;
                string next = before == "http://127.0.0.1:1234" ? "http://127.0.0.1:2345" : "http://127.0.0.1:1234";
                try
                {
                    address.Submit(next);
                    if (address.Text() != next || localAddress.Box.Text != next || capri.LocalAddress != next || capri.GlassSmokePreferences().LocalAddress != next)
                        throw new Exception("Glass Settings did not save the server field.");
                    address.Submit(before);
                    if (address.Text() != before || localAddress.Box.Text != before || capri.LocalAddress != before || (capri.GlassSmokePreferences().LocalAddress ?? "") != before)
                        throw new Exception("Glass Settings did not restore the server field.");
                }
                finally { if (capri.LocalAddress != before) address.Submit(before); }
                checks.Add("PASS Glass Settings submits and restores the local server field");

                GlassSection keys = sections.Find(section => section.Id == "keys");
                GlassBandButton clear = keys.Band.Find(button => button.Label == "Off");
                GlassBandButton confirm = keys.Band.Find(button => button.Label == "Confirm");
                GlassBandButton cancel = keys.Band.Find(button => button.Label == "Cancel");
                GlassRow push = GlassSmokeRow(sections, "k_ptt");
                CancelKeys();
                if (clear.Shown() || confirm.Shown()) throw new Exception("Glass key actions show before a key is picked.");
                try
                {
                    push.Press();
                    if (!push.Picking() || !clear.Shown() || !confirm.Shown() || !confirm.Dimmed())
                        throw new Exception("Glass Settings did not open key picking.");
                    if (!GlassKey(Keys.F10, false) || confirm.Dimmed() || !push.Value().EndsWith("F10", StringComparison.Ordinal))
                        throw new Exception("Glass Settings did not take a key.");
                    cancel.Press();
                    if (push.Picking() || clear.Shown() || confirm.Shown()) throw new Exception("Glass Settings did not cancel key picking.");
                }
                finally { CancelKeys(); }
                checks.Add("PASS Glass Settings shows key actions while picking and hides them after Cancel");

                GlassRow freeVoice = GlassSmokeRow(sections, "freevoice");
                if (Array.IndexOf(freeVoice.Options(), QwenVoice.CpuChoice) >= 0)
                    throw new Exception("Glass Free voice mixed Use CPU for HD into voice styles.");
                GlassRow hdCpu = GlassSmokeRow(sections, "hd_cpu");
                if (hdCpu.Label != QwenVoice.CpuChoice || hdCpu.Kind != "pick" || !hdCpu.Shown() || hdCpu.Dimmed() ||
                    string.Join(",", hdCpu.Options()) != "Off,On" || hdCpu.On() != capri.HdCpu || hdCpu.Index() != (capri.HdCpu ? 1 : 0))
                    throw new Exception("Glass Settings did not expose Use CPU for HD (slower) as an active switch.");
                if (GlassRank(this, hdCpu.Label, "SET ONCE", hdCpu.Hint, QwenVoice.CpuChoice) <= 0)
                    throw new Exception("Glass Settings search missed Use CPU for HD (slower).");
                bool hdCpuWas = capri.HdCpu;
                try
                {
                    hdCpu.Pick(hdCpuWas ? 0 : 1);
                    if (hdCpu.On() == hdCpuWas || hdCpu.Index() != (hdCpuWas ? 0 : 1) || hdCpu.Value() != (hdCpuWas ? "Off" : "On") ||
                        capri.HdCpu == hdCpuWas || capri.GlassHdCpuOnly == hdCpuWas || capri.GlassSmokePreferences().HdCpu == hdCpuWas ||
                        FreeMenuShown.IndexOf(QwenVoice.CpuChoice, StringComparison.Ordinal) < 0 ||
                        (FreeMenuShown.IndexOf(QwenVoice.CpuChoice + " (picked)", StringComparison.Ordinal) >= 0) != capri.HdCpu)
                        throw new Exception("Glass Settings did not save Use CPU for HD (slower) or sync the legacy menu.");
                    hdCpu.Step(1);
                    if (hdCpu.On() != hdCpuWas || hdCpu.Index() != (hdCpuWas ? 1 : 0) || hdCpu.Value() != (hdCpuWas ? "On" : "Off") ||
                        capri.HdCpu != hdCpuWas || capri.GlassHdCpuOnly != hdCpuWas || capri.GlassSmokePreferences().HdCpu != hdCpuWas ||
                        (FreeMenuShown.IndexOf(QwenVoice.CpuChoice + " (picked)", StringComparison.Ordinal) >= 0) != capri.HdCpu)
                        throw new Exception("Glass Settings did not restore Use CPU for HD (slower).");
                    if (!PickFree(QwenVoice.CpuChoice) || hdCpu.On() == hdCpuWas || capri.HdCpu == hdCpuWas ||
                        capri.GlassHdCpuOnly == hdCpuWas || capri.GlassSmokePreferences().HdCpu == hdCpuWas)
                        throw new Exception("Legacy Use CPU for HD (slower) did not stay synchronized with Glass Settings.");
                    hdCpu.Flip();
                    if (hdCpu.On() != hdCpuWas || capri.HdCpu != hdCpuWas || capri.GlassHdCpuOnly != hdCpuWas || capri.GlassSmokePreferences().HdCpu != hdCpuWas)
                        throw new Exception("Glass Settings did not flip Use CPU for HD (slower) back.");
                    bool freeWas = GlassShown(freeVoices);
                    try
                    {
                        freeVoices.Visible = false;
                        if (hdCpu.Shown() || !hdCpu.Dimmed() || hdCpu.OptionEnabled(0) || hdCpu.OptionEnabled(1))
                            throw new Exception("Use CPU for HD (slower) stayed active when Prebuilt local was hidden.");
                        hdCpu.Flip();
                        if (capri.HdCpu != hdCpuWas)
                            throw new Exception("Use CPU for HD (slower) changed while Prebuilt local was hidden.");
                    }
                    finally { freeVoices.Visible = freeWas; }
                }
                finally { if (capri.HdCpu != hdCpuWas) capri.ToggleHdCpu(); }
                checks.Add("PASS Glass Settings toggles and restores Use CPU for HD (slower) in sync with the legacy menu");
            }
            finally
            {
                Enabled = enabled;
                if (shown) Show();
            }
        }

        private static GlassRow GlassSmokeRow(List<GlassSection> sections, string id)
        {
            foreach (GlassSection section in sections)
                foreach (GlassRow row in section.Rows)
                    if (row.Id == id) return row;
            throw new Exception("Glass Settings is missing " + id + ".");
        }
    }

    internal sealed partial class Companion
    {
        internal bool GlassEarsBusy { get { return settingUpEars; } }
        internal bool GlassHdCpuOnly { get { return qwen.CpuOnly; } }
        internal Preferences GlassSmokePreferences() { return LoadPreferences(); }
    }
}
