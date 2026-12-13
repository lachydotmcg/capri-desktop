using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        private sealed class GlassSpot
        {
            internal Item Item;
            internal Control Control;
            internal double Top, Middle;
            internal bool Folded, Keys;
        }

        private static readonly string[] GlassSwitchNames = { "Off", "On" };
        private static readonly string[] GlassTable =
        {
            "SET ONCE|setup|spark|cy",
            "CAPRI|capri|face|pk",
            "YOU|you|you|pk",
            "VOICE|voice|wave|cy",
            "SOUNDS|sounds|speaker|cy",
            "INPUT|input|mic|cy",
            "WATCH|watch|eye|cy",
            "GAMES|games|games|gd",
            "HABITS|habits|habits|bl",
            "MOVES|moves|moves|gd",
            "KEYS|keys|keys|bl",
            "BRAIN|brainx|brain|pk",
            "WEATHER|weather|weather|cy",
            "DOOMSCROLL|doomscroll|hourglass|rs",
            "HER COMPUTER|hercomp|computer|cy",
            "CLIPS|clips|clips|gd",
            "HER GIFS|gifs|gifs|pk",
            "SHARD|shard|shard|pk",
            "UNINSTALL|uninstall|trash|rs"
        };
        private List<GlassSection> glassSections;
        private readonly HashSet<string> glassIds = new HashSet<string>();
        private bool glassInputSetup;
        private readonly List<KeyValuePair<GlassSection, List<NeonCaption>>> glassHints = new List<KeyValuePair<GlassSection, List<NeonCaption>>>();

        internal bool GlassAdvanced { get { return pet.Saved.AdvancedSettings; } }

        internal void FlipGlassAdvanced()
        {
            pet.SetAdvancedSettings(!pet.Saved.AdvancedSettings);
            Sync();
        }

        internal void GlassRefresh()
        {
            Sync();
            glassInputSetup = pet.MainframeInputSetup;
            foreach (KeyValuePair<GlassSection, List<NeonCaption>> hint in glassHints) hint.Key.Hint = GlassWords(hint.Value);
        }

        private static string GlassWords(List<NeonCaption> captions)
        {
            List<string> words = new List<string>();
            foreach (NeonCaption caption in captions) if (!string.IsNullOrEmpty(caption.Text)) words.Add(caption.Text);
            return string.Join(" ", words.ToArray());
        }

        internal string[] GlassVoiceAbout
        {
            get
            {
                string[] about = new string[voices.Length];
                for (int i = 0; i < voices.Length; i++) about[i] = voices[i] == null ? "" : voices[i].Hint ?? "";
                return about;
            }
        }

        private void GlassPresent(Window sheet)
        {
            Window owner = IsVisible ? this : pet.GlassOwner;
            if (owner != null) sheet.Show(owner);
            else sheet.Show();
        }

        private Window GlassDialogOwner { get { return IsVisible ? (Window)this : pet.GlassOwner ?? this; } }

        internal List<GlassSection> GlassSections()
        {
            if (glassSections != null) return glassSections;
            glassInputSetup = pet.MainframeInputSetup;
            List<GlassSection> made = new List<GlassSection>();
            List<GlassSpot> spots = new List<GlassSpot>();
            foreach (Item item in items) if (item.Page == 1 && item.Y >= 50) spots.Add(GlassPlace(item));
            List<GlassSpot> heads = spots.FindAll(delegate(GlassSpot spot) { return spot.Control is NeonHead; });
            heads.Sort(delegate(GlassSpot one, GlassSpot other) { return (one.Item.X >= 380) != (other.Item.X >= 380) ? (one.Item.X >= 380 ? 1 : -1) : one.Top.CompareTo(other.Top); });
            Dictionary<GlassSpot, List<GlassSpot>> under = new Dictionary<GlassSpot, List<GlassSpot>>();
            foreach (GlassSpot head in heads) under[head] = new List<GlassSpot>();
            foreach (GlassSpot spot in spots)
            {
                if (spot.Control is NeonHead) continue;
                GlassSpot best = null;
                foreach (GlassSpot head in heads)
                    if ((head.Item.X >= 380) == (spot.Item.X >= 380) && head.Top <= spot.Middle && (best == null || head.Top > best.Top)) best = head;
                if (best != null) under[best].Add(spot);
            }
            made.Add(GlassSetup());
            foreach (GlassSpot head in heads)
            {
                string name = ((NeonHead)head.Control).Text;
                GlassSection section = made.Find(delegate(GlassSection one) { return one.Name == name; });
                if (section == null)
                {
                    section = GlassGroup(name, head.Folded);
                    made.Add(section);
                }
                GlassFill(section, head, under[head]);
            }
            GlassExtras(made);
            GlassLinuxExtras(made);
            made.RemoveAll(delegate(GlassSection one) { return one.Rows.Count == 0 && one.Band.Count == 0; });
            made.Sort(delegate(GlassSection one, GlassSection other) { return GlassRank(one).CompareTo(GlassRank(other)); });
            glassSections = made;
            return made;
        }

        private static int GlassRank(GlassSection section)
        {
            for (int i = 0; i < GlassTable.Length; i++) if (GlassTable[i].Split('|')[1] == section.Id) return i;
            return GlassTable.Length;
        }

        private static GlassSection GlassGroup(string name, bool advanced)
        {
            foreach (string line in GlassTable)
            {
                string[] f = line.Split('|');
                if (f[0] == name) return new GlassSection { Id = f[1], Name = name, Icon = f[2], Hue = f[3], Advanced = advanced };
            }
            return new GlassSection { Id = Plainly(name).Replace(' ', '_'), Name = name, Icon = "sliders", Hue = "cy", Advanced = advanced };
        }

        private GlassSpot GlassPlace(Item item)
        {
            Control control = item.Control;
            bool head = control is NeonHead, right = item.X >= 380;
            double anchor = item.Y + (head ? 5 : 0);
            int[][] folded = right ? FoldedRight : FoldedLeft;
            if (!right && HearsHere) folded = With(folded, EarsBand);
            int[][] missing = right ? MissingRight : new[] { new[] { 428, 808 }, new[] { 832, 860 }, new[] { 916, 944 }, new[] { 1070, 1100 }, new[] { 1200, 1281 }, new[] { 1310, 1474 }, new[] { 1502, 1642 } };
            if (!right && HearsHere) missing = Array.ConvertAll(missing, band => band[0] == EarsBand[0] ? new[] { ChimeBand[1], band[1] } : band);
            double y = Lift(anchor, missing, folded, false) - (head ? 5 : 0);
            if (!right && anchor >= 110 && control != answers && control != answersLabel) y += 28;
            if (right && anchor >= 466 && control != huskMode && control != huskLabel && control != thinkingLevel && control != thinkingLabel && control != thinkingExtra && control != extraLabel) y += control == stayRow ? 84 : 112;
            double tall = double.IsNaN(control.Height) ? 0 : control.Height;
            return new GlassSpot { Item = item, Control = control, Top = y, Middle = y + tall / 2, Folded = In(anchor, folded), Keys = !right && anchor >= 1014 && anchor < 1070 };
        }

        private GlassSpot GlassMain(Control control)
        {
            Item item = items.Find(delegate(Item one) { return one.Control == control; });
            return new GlassSpot { Item = item, Control = control };
        }

        private bool GlassGone(GlassSpot spot)
        {
            if (spot.Item == null || spot.Item.Page == 0) return !spot.Control.IsVisible;
            if (spot.Keys && !glassInputSetup) return true;
            return spot.Item.When != null && !spot.Item.When();
        }

        private string GlassId(string label)
        {
            string id = Plainly(label).Replace(' ', '_');
            if (id.Length == 0) id = "row";
            string tried = id;
            for (int n = 2; !glassIds.Add(tried); n++) tried = id + n;
            return tried;
        }

        private static string GlassHint(Control control)
        {
            object tip = ToolTip.GetTip(control);
            string text = tip is TextBlock block ? block.Text : tip as string;
            if (string.IsNullOrEmpty(text))
            {
                string named = AutomationProperties.GetName(control) ?? "";
                int at = named.IndexOf(": ", StringComparison.Ordinal);
                int stop = named.IndexOf(". ", StringComparison.Ordinal);
                if (at < 0 && stop < 0) return "";
                text = at >= 0 ? named.Substring(at + 2) : named.Substring(stop + 2);
                return text.Length == 0 ? "" : char.ToUpperInvariant(text[0]) + text.Substring(1) + ".";
            }
            return GlassFirst(MainframeTips.Unpathed(text));
        }

        private static string GlassFirst(string text)
        {
            Match first = Regex.Match(text, @"^.+?[.!?](?=\s|$)");
            return first.Success ? first.Value : text;
        }

        private static string GlassName(Control control)
        {
            string named = AutomationProperties.GetName(control) ?? "";
            int at = named.IndexOf(": ", StringComparison.Ordinal);
            return at < 0 ? named : named.Substring(0, at);
        }

        private GlassRow GlassMake(GlassSection section, string id, string label, string kind, GlassSpot spot)
        {
            Control control = spot.Control;
            GlassRow row = new GlassRow { Id = GlassId(id ?? label), Label = label, Kind = kind, Advanced = spot.Folded, Hint = GlassHint(control) };
            row.Shown = delegate { return !GlassGone(spot); };
            row.Dimmed = delegate { return !control.IsEnabled; };
            section.Rows.Add(row);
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

        private GlassRow GlassSwitch(GlassSection section, string id, NeonSwitch toggle, GlassSpot spot)
        {
            GlassRow row = GlassMake(section, id, toggle.Text, "pick", spot);
            if (row.Hint.Length == 0 && !string.IsNullOrEmpty(toggle.Hint)) row.Hint = toggle.Hint + ".";
            GlassSwitchLogic(row, delegate { return toggle.Checked; }, delegate { return toggle.IsEnabled; }, toggle.Flip);
            return row;
        }

        private GlassRow GlassSlide(GlassSection section, string label, NeonSlider slider, GlassSpot spot)
        {
            GlassRow row = GlassMake(section, null, label, slider.Stepper ? "pick" : "slide", spot);
            row.Value = delegate { return slider.Shown; };
            row.Options = delegate { return slider.Choices; };
            row.Index = delegate { return slider.Value; };
            row.OptionEnabled = delegate(int at) { return at >= 0 && at < slider.Choices.Length && slider.IsEnabled; };
            row.Pick = delegate(int at) { if (row.OptionEnabled(at)) slider.Slide(at); };
            row.Step = delegate(int by) { if (slider.IsEnabled) slider.Slide(Math.Max(0, Math.Min(slider.Choices.Length - 1, slider.Value + by))); };
            return row;
        }

        private static bool GlassChoice(NeonPicker picker, int at)
        {
            return picker.IsEnabled && at >= 0 && at < picker.Choices.Length && !(at < picker.Greyed.Length && picker.Greyed[at]);
        }

        private static void GlassStep(NeonPicker picker, int by, bool wrap)
        {
            int count = picker.Choices.Length;
            if (by == 0 || count == 0 || !picker.IsEnabled) return;
            int way = by > 0 ? 1 : -1, at = picker.Selected;
            for (int i = 0; i < count; i++)
            {
                at += way;
                if (!wrap && (at < 0 || at >= count)) return;
                at = (at + count) % count;
                if (GlassChoice(picker, at)) { picker.Pick(at); return; }
            }
        }

        private GlassRow GlassPicker(GlassSection section, string id, string label, NeonPicker picker, GlassSpot spot)
        {
            GlassRow row = GlassMake(section, id, label, "pick", spot);
            row.Value = delegate { return picker.Text; };
            row.Options = delegate { return picker.Choices; };
            row.Index = delegate { return picker.Choices.Length == 0 ? -1 : picker.Selected; };
            row.OptionEnabled = delegate(int at) { return GlassChoice(picker, at); };
            row.Pick = delegate(int at) { if (GlassChoice(picker, at)) picker.Pick(at); };
            row.Step = delegate(int by) { GlassStep(picker, by, true); };
            return row;
        }

        private GlassRow GlassTimer(GlassSection section, NeonSwitch toggle, NeonPicker picker, GlassSpot spot)
        {
            GlassRow row = GlassMake(section, null, toggle.Text, "timer", spot);
            row.Value = delegate { return picker.Text; };
            row.Options = delegate { return picker.Choices; };
            row.Index = delegate { return picker.Selected; };
            row.OptionEnabled = delegate(int at) { return GlassChoice(picker, at); };
            row.On = delegate { return toggle.Checked; };
            row.Flip = delegate { if (toggle.IsEnabled) toggle.Flip(); };
            row.Pick = delegate(int at) { if (GlassChoice(picker, at)) picker.Pick(at); };
            row.Step = delegate(int by) { GlassStep(picker, by, true); };
            return row;
        }

        private GlassRow GlassField(GlassSection section, string id, string label, string kind, NeonEntry entry, NeonButton key, GlassSpot spot)
        {
            GlassRow row = GlassMake(section, id, label, kind, spot);
            row.Secret = entry.Box.PasswordChar != '\0';
            row.Text = delegate { return entry.Box.Text ?? ""; };
            row.Cue = delegate { return entry.Cue ?? ""; };
            row.Value = row.Secret ? row.Cue : row.Text;
            row.Button = key == null ? (Func<string>)delegate { return "Save"; } : delegate { return key.Text; };
            row.Dimmed = delegate { return !entry.IsEnabled || entry.Box.IsReadOnly || key != null && !key.IsEnabled; };
            row.Submit = delegate(string text)
            {
                if (row.Dimmed()) return;
                entry.Box.Text = text ?? "";
                if (key != null) key.Press();
                else GlassEnter(entry);
            };
            return row;
        }

        private void GlassEnter(NeonEntry entry)
        {
            entry.Box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Enter, Source = entry.Box });
        }

        private GlassRow GlassAct(GlassSection section, string id, string label, string kind, NeonButton key, GlassSpot spot, Func<string> value = null, string button = null)
        {
            GlassRow row = GlassMake(section, id, label, kind, spot);
            row.Value = value ?? (button == null ? (Func<string>)delegate { return key.Text; } : delegate { return ""; });
            row.Button = button == null ? (Func<string>)delegate { return key.Text; } : delegate { return button; };
            row.Press = delegate { if (key.IsEnabled) key.Press(); };
            return row;
        }

        private GlassRow GlassKey(GlassSection section, NeonButton key, GlassSpot spot)
        {
            string text = key.Text;
            int at = text.IndexOf(": ", StringComparison.Ordinal);
            if (key.Width >= 300 && key.Accent == MainframeTheme.Hot) return GlassAct(section, null, text, "danger", key, spot);
            if (at > 0)
            {
                GlassRow tail = GlassAct(section, null, text.Substring(0, at), "wide", key, spot, delegate { string now = key.Text; int cut = now.IndexOf(": ", StringComparison.Ordinal); return cut < 0 ? now : now.Substring(cut + 2); });
                string facts = MainframeTips.Facts(tail.Label.ToUpperInvariant() + " >");
                tail.Hint = facts == null ? "" : GlassFirst(MainframeTips.Unpathed(facts));
                return tail;
            }
            return GlassAct(section, null, text, key.Width >= 240 ? "wide" : "act", key, spot);
        }

        private GlassRow GlassPair(GlassSection section, string label, List<NeonButton> keys, GlassSpot spot)
        {
            GlassRow row = GlassMake(section, null, label, "pair", spot);
            string[] names = new string[keys.Count];
            row.Options = delegate
            {
                bool same = true;
                for (int i = 0; i < keys.Count; i++) if (names[i] != keys[i].Text) same = false;
                if (!same) names = keys.ConvertAll(delegate(NeonButton key) { return key.Text; }).ToArray();
                return names;
            };
            row.OptionEnabled = delegate(int at) { return at >= 0 && at < keys.Count && keys[at].IsEnabled; };
            row.Pick = delegate(int at) { if (row.OptionEnabled(at)) keys[at].Press(); };
            row.Press = delegate { row.Pick(0); };
            return row;
        }

        private GlassRow GlassChoices(GlassSection section, string label, NeonPicker picker, GlassSpot spot)
        {
            GlassRow row = GlassMake(section, null, label, "pair", spot);
            row.Hint = GlassHint(picker);
            row.Options = delegate { return picker.Choices; };
            row.OptionEnabled = delegate(int at) { return GlassChoice(picker, at); };
            row.Pick = delegate(int at) { if (GlassChoice(picker, at)) picker.Pick(at); };
            row.Press = delegate { row.Pick(0); };
            return row;
        }

        private static void GlassNote(GlassRow row, NeonCaption caption)
        {
            Func<string> was = row.Note;
            row.Note = delegate
            {
                string a = was(), b = caption.Text ?? "";
                return a.Length == 0 ? b : b.Length == 0 ? a : a + " " + b;
            };
        }

        private void GlassFill(GlassSection section, GlassSpot head, List<GlassSpot> spots)
        {
            spots.Sort(delegate(GlassSpot one, GlassSpot other) { return one.Middle != other.Middle ? one.Middle.CompareTo(other.Middle) : one.Item.X.CompareTo(other.Item.X); });
            List<List<GlassSpot>> lines = new List<List<GlassSpot>>();
            double anchor = double.NaN;
            foreach (GlassSpot spot in spots)
            {
                if (lines.Count == 0 || spot.Middle - anchor > 10) { lines.Add(new List<GlassSpot>()); anchor = spot.Middle; }
                lines[lines.Count - 1].Add(spot);
            }
            GlassRow last = null;
            bool wide = false;
            for (int li = 0; li < lines.Count; li++)
            {
                List<GlassSpot> line = lines[li];
                line.Sort(delegate(GlassSpot one, GlassSpot other) { return one.Item.X.CompareTo(other.Item.X); });
                if (Math.Abs(line[0].Middle - head.Middle) <= 10)
                {
                    GlassBandLine(section, line);
                    continue;
                }
                List<NeonCaption> captions = new List<NeonCaption>();
                List<NeonButton> keys = new List<NeonButton>();
                List<GlassSpot> keySpots = new List<GlassSpot>();
                NeonSlider slider = null;
                NeonSwitch toggle = null;
                NeonPicker picker = null;
                NeonEntry entry = null;
                GlassSpot main = null, toggleSpot = null, pickerSpot = null;
                foreach (GlassSpot spot in line)
                {
                    Control control = spot.Control;
                    if (control is NeonCaption caption) captions.Add(caption);
                    else if (control is NeonSlider s) { slider = s; main = spot; }
                    else if (control is NeonSwitch t) { toggle = t; toggleSpot = spot; }
                    else if (control is NeonPicker p) { picker = p; pickerSpot = spot; }
                    else if (control is NeonEntry e) { entry = e; main = spot; }
                    else if (control is PlugTile || control is NeonRung) continue;
                    else if (control is NeonButton b) { keys.Add(b); keySpots.Add(spot); }
                }
                string labelled = captions.Count > 0 ? captions[0].Text : null;
                if (slider != null) last = GlassSlide(section, labelled ?? GlassName(slider), slider, main);
                else if (toggle != null)
                {
                    last = picker != null ? GlassTimer(section, toggle, picker, toggleSpot) : GlassSwitch(section, null, toggle, toggleSpot);
                    for (int i = 0; i < keys.Count; i++) last = GlassKey(section, keys[i], keySpots[i]);
                }
                else if (picker != null)
                {
                    string label = labelled ?? GlassName(picker);
                    last = picker.Check ? GlassPicker(section, null, label, picker, pickerSpot) : GlassChoices(section, label, picker, pickerSpot);
                    for (int i = 0; i < keys.Count; i++) last = GlassKey(section, keys[i], keySpots[i]);
                }
                else if (entry != null)
                {
                    string name = GlassName(entry);
                    last = GlassField(section, null, name, wide || last != null && last.Label == name ? "fieldw" : "field", entry, keys.Count > 0 ? keys[0] : null, main);
                }
                else if (keys.Count > 1) last = GlassPair(section, keys[0].Text, keys, keySpots[0]);
                else if (keys.Count == 1)
                {
                    NeonButton key = keys[0];
                    if (captions.Count > 0 && Canvas.GetLeft(captions[0]) < Canvas.GetLeft(key))
                    {
                        NeonCaption caption = captions[0];
                        last = GlassAct(section, null, caption.Text, "act", key, keySpots[0]);
                        last.Hint = GlassHint(key).Length > 0 ? GlassHint(key) : GlassHint(caption);
                    }
                    else if (captions.Count > 0)
                    {
                        NeonCaption caption = captions[0];
                        last = GlassAct(section, null, key.Text, "act", key, keySpots[0], delegate { return caption.Text; }, "Open");
                    }
                    else last = GlassKey(section, key, keySpots[0]);
                }
                else if (captions.Count > 0)
                {
                    bool before = false;
                    if (li + 1 < lines.Count)
                        foreach (GlassSpot next in lines[li + 1])
                            if (next.Control is NeonEntry named && GlassName(named) == captions[0].Text) before = true;
                    wide = before;
                    if (before) continue;
                    if (li == lines.Count - 1 || last == null)
                    {
                        section.Hint = GlassWords(captions);
                        glassHints.Add(new KeyValuePair<GlassSection, List<NeonCaption>>(section, captions));
                    }
                    else foreach (NeonCaption caption in captions) GlassNote(last, caption);
                    continue;
                }
                wide = false;
            }
        }

        private void GlassBandLine(GlassSection section, List<GlassSpot> line)
        {
            foreach (GlassSpot spot in line)
            {
                GlassSpot at = spot;
                if (spot.Control is NeonPicker picker && !picker.Check) GlassChoices(section, picker.Text, picker, spot);
                else if (spot.Control is NeonButton key && !(spot.Control is NeonPicker))
                {
                    section.Band.Add(new GlassBandButton
                    {
                        Label = key.Text,
                        Press = delegate { if (key.IsEnabled) key.Press(); },
                        Shown = delegate { return !GlassGone(at); },
                        Dimmed = delegate { return !key.IsEnabled; }
                    });
                }
                else if (spot.Control is NeonCaption caption && !string.IsNullOrEmpty(caption.Text)) section.BandNote = caption.Text.ToUpperInvariant();
            }
        }

        private NeonButton GlassKeyed(int page, string text)
        {
            Item item = items.Find(delegate(Item one) { return one.Page == page && one.Control is NeonButton key && !(one.Control is NeonPicker) && key.Text == text; });
            return item == null ? null : (NeonButton)item.Control;
        }

        private GlassSection GlassSetup()
        {
            GlassSection section = new GlassSection { Id = "setup", Name = "SET ONCE", Icon = "spark", Hue = "cy" };
            GlassRow brain = GlassAct(section, "brain_change", "Change her brain", "act", changeBrain, GlassMain(changeBrain), delegate { return brainKind.Text; }, "Change");
            brain.Text = delegate { return brainName.Text; };
            brain.Note = delegate { return brainNote.Text; };
            GlassPicker(section, "model", "Brain model", models, GlassMain(models));
            GlassAct(section, "brain_refresh", "Refresh models", "act", refresh, GlassMain(refresh), delegate { return brainNote.Text; });
            GlassAct(section, "brain_setup", "Set up her brain", "act", setup, GlassMain(setup)).Note = delegate { return brainNote.Text; };
            NeonButton spend = GlassKeyed(0, "Spend");
            if (spend != null) GlassAct(section, "spend", "Spend", "act", spend, GlassMain(spend), delegate { return spendLine.Text; }, "Open");
            List<NeonRung> rungs = new List<NeonRung>();
            foreach (NeonRung rung in voices) if (rung != null) rungs.Add(rung);
            if (rungs.Count > 0)
            {
                GlassRow mode = GlassMake(section, "voice_mode", "Voice", "pick", GlassMain(rungs[0]));
                string[] names = rungs.ConvertAll(delegate(NeonRung rung) { return rung.Text; }).ToArray();
                mode.Hint = "";
                mode.Note = delegate { for (int i = 0; i < rungs.Count; i++) if (rungs[i].Checked) return rungs[i].Hint ?? ""; return ""; };
                mode.Shown = delegate { return true; };
                mode.Dimmed = delegate { return false; };
                mode.Options = delegate { return names; };
                mode.Index = delegate { for (int i = 0; i < rungs.Count; i++) if (rungs[i].Checked) return i; return -1; };
                mode.Value = delegate { int at = mode.Index(); return at < 0 ? "" : names[at]; };
                mode.OptionEnabled = delegate(int at) { return at >= 0 && at < rungs.Count && rungs[at].IsEnabled; };
                mode.Pick = delegate(int at) { if (mode.OptionEnabled(at)) { rungs[at].Press(); Sync(); } };
                mode.Step = delegate(int by) { int at = mode.Index() + Math.Sign(by); if (by != 0) mode.Pick(at); };
            }
            NeonButton serverSetup = GlassKeyed(0, "Set up"), guide = GlassKeyed(0, "Setup guide"), test = GlassKeyed(0, "Test voice");
            if (serverSetup != null) GlassAct(section, "custom_voice_setup", "Set up your voice model", "act", serverSetup, GlassMain(serverSetup));
            if (guide != null) GlassAct(section, "voice_guide", "Setup guide", "act", guide, GlassMain(guide));
            GlassField(section, "voice_key", "ElevenLabs API key", "field", voiceKey, voiceConnect, GlassMain(voiceKey));
            GlassField(section, "voice_id", "Voice ID", "field", voiceId, null, GlassMain(voiceId));
            GlassRow pick = GlassPicker(section, "voice_pick", "ElevenLabs voice", voicePicker, GlassMain(voiceId));
            pick.Shown = delegate { return voiceId.IsVisible && voicePicker.Choices.Length > 0; };
            GlassPicker(section, "speech_model", "Speech model", speechModels, GlassMain(speechModels));
            GlassAct(section, "voice_model", "Voice server", "act", customVoice, GlassMain(customVoice), null, "Set up");
            if (test != null) GlassAct(section, "voice_test", "Test voice", "act", test, GlassMain(test), delegate { return voiceNote.Text; }, "Test");
            if (nameToggle != null)
            {
                GlassRow listen = GlassSwitch(section, "listen", nameToggle, GlassMain(nameToggle));
                listen.Hint = GlassHint(nameToggle);
                if (nameListeningNote != null) GlassNote(listen, nameListeningNote);
                GlassNote(listen, hearingNote);
            }
            for (int i = 0; i < hearingFixes.Length; i++)
            {
                NeonButton fix = hearingFixes[i];
                GlassRow row = GlassAct(section, "hearing_fix" + (i + 1), "Hearing help", "act", fix, GlassMain(fix));
                row.Note = delegate { return hearingNote.Text; };
            }
            return section;
        }

        private void GlassExtras(List<GlassSection> made)
        {
            GlassSection face = made.Find(delegate(GlassSection one) { return one.Id == "capri"; });
            GlassSection habits = made.Find(delegate(GlassSection one) { return one.Id == "habits"; });
            GlassSection voice = made.Find(delegate(GlassSection one) { return one.Id == "voice"; });
            if (voice != null)
            {
                string[] heard = { "Sounds", "Typing sound", "Sound set", "Chime volume", "Message sent", "Heard you", "Listening" };
                List<GlassRow> moved = voice.Rows.FindAll(delegate(GlassRow row) { return Array.IndexOf(heard, row.Label) >= 0; });
                if (moved.Count > 0)
                {
                    GlassSection sounds = GlassGroup("SOUNDS", false);
                    foreach (GlassRow row in moved) { voice.Rows.Remove(row); sounds.Rows.Add(row); }
                    made.Add(sounds);
                }
            }
            GlassSection games = GlassGroup("GAMES", false);
            games.Hint = "Play a mini-game with her: chess, connect four, tic-tac-toe or rock, paper, scissors.";
            games.Band.Add(new GlassBandButton
            {
                Label = "Play...",
                Press = delegate { MainframeGlass glass = pet.Glass; if (glass != null) glass.OpenMenu(pet.GlassGamesMenu()); },
                Shown = delegate { return true; },
                Dimmed = delegate { return false; }
            });
            made.Add(games);
            GlassSection computer = GlassGroup("HER COMPUTER", false);
            computer.Hint = "Say \"find me a recipe on your computer\" and she does it there. Beta.";
            GlassRow own = new GlassRow { Id = GlassId("her_computer"), Label = "Her own computer", Kind = "pick", Hint = "Off by default. She gets a little computer of her own in a separate window, with a real browser on her own profile, notes and a diary. Watch her use it or give her jobs to do on it." };
            GlassSwitchLogic(own, delegate { return pet.HerComputerOn; }, delegate { return true; }, delegate { pet.ToggleHerComputer(); });
            computer.Rows.Add(own);
            GlassRow open = new GlassRow { Id = GlassId("her_computer_open"), Label = "Open her computer", Kind = "act", Hint = "Open her computer's window." };
            open.Button = delegate { return "Open"; };
            open.Dimmed = delegate { return !pet.HerComputerOn; };
            open.Press = delegate { if (pet.HerComputerOn) pet.OpenHerComputer(); };
            computer.Rows.Add(open);
            made.Add(computer);
            GlassSection clipping = GlassGroup("CLIPS", false);
            clipping.Hint = "FPS can drop under load or for longer clips. Folder changes apply to future clips.";
            GlassRow clipGames = new GlassRow { Id = GlassId("clip_games"), Label = "Clip my games", Kind = "pick", Hint = "Keeps recent game video and PC sound while the game is in front. Needs ffmpeg, and wf-recorder on Wayland." };
            GlassSwitchLogic(clipGames, delegate { return pet.ClipsOn; }, delegate { return true; }, delegate { pet.ToggleClips(); });
            clipping.Rows.Add(clipGames);
            GlassRow clipFolder = new GlassRow { Id = GlassId("clip_folder"), Label = "Save folder", Kind = "act", Hint = "Choose the folder for future clips." };
            clipFolder.Value = delegate { return pet.ClipOptions.Folder; };
            clipFolder.Button = delegate { return "Save folder"; };
            clipFolder.Press = delegate { pet.ChooseClipFolder(); };
            clipping.Rows.Add(clipFolder);
            GlassRow clipOpen = new GlassRow { Id = GlassId("clip_open"), Label = "Open clips folder", Kind = "act", Hint = "Open your selected clips folder." };
            clipOpen.Button = delegate { return "Open"; };
            clipOpen.Press = delegate { pet.OpenClipsFolder(); };
            clipping.Rows.Add(clipOpen);
            GlassChoice(clipping, "clip_length", "Default length", "How long a saved clip is.", Pet.ClipLengthNames, delegate { return pet.ClipLengthStep; }, delegate(int at) { ClipSettings now = pet.ClipOptions; pet.SetClipOptions(ClipSettings.Lengths[at], now.Fps, now.Resolution, now.Mbps); });
            GlassChoice(clipping, "clip_rate", "Frame rate", "FPS can drop under load or for longer clips.", Pet.ClipRateNames, delegate { return pet.ClipRateStep; }, delegate(int at) { ClipSettings now = pet.ClipOptions; pet.SetClipOptions(now.Seconds, ClipSettings.Rates[at], now.Resolution, now.Mbps); });
            GlassChoice(clipping, "clip_size", "Resolution", "The most her clips record at.", Pet.ClipSizeNames, delegate { return pet.ClipSizeStep; }, delegate(int at) { ClipSettings now = pet.ClipOptions; pet.SetClipOptions(now.Seconds, now.Fps, ClipSettings.Sizes[at], now.Mbps); });
            GlassChoice(clipping, "clip_bits", "Video bitrate", "Higher looks sharper and makes bigger files.", Pet.ClipBitNames, delegate { return pet.ClipBitStep; }, delegate(int at) { ClipSettings now = pet.ClipOptions; pet.SetClipOptions(now.Seconds, now.Fps, now.Resolution, ClipSettings.Bitrates[at]); });
            made.Add(clipping);
            GlassSection gifs = GlassGroup("HER GIFS", false);
            gifs.Hint = "GIFs she can send in her speech bubble. Up to " + GifShelf.Most + ", 8 MB each. Rename or remove them in their folder.";
            GlassRow gifAdd = new GlassRow { Id = GlassId("gif_add"), Label = "Add GIFs", Kind = "act", Hint = "Pick GIFs for her to send." };
            gifAdd.Value = delegate { int count = GifShelf.Names().Count; return count == 0 ? "None yet" : count + (count == 1 ? " GIF" : " GIFs"); };
            gifAdd.Button = delegate { return "Add"; };
            gifAdd.Press = delegate { pet.PickGifs(); };
            gifs.Rows.Add(gifAdd);
            GlassRow gifOpen = new GlassRow { Id = GlassId("gif_open"), Label = "Open GIFs folder", Kind = "act", Hint = "Rename or remove her GIFs there." };
            gifOpen.Button = delegate { return "Open"; };
            gifOpen.Press = delegate { pet.OpenGifsFolder(); };
            gifs.Rows.Add(gifOpen);
            made.Add(gifs);
            if (face != null)
            {
                GlassAct(face, "x_hide", "Show or hide her", "act", showHide, GlassMain(showHide));
                foreach (string text in new[] { "Bring here", "Talk to her", "Quit Capri" })
                {
                    NeonButton key = GlassKeyed(0, text);
                    if (key != null) GlassAct(face, null, text, "act", key, GlassMain(key), null, text.Split(' ')[0]);
                }
            }
            if (habits == null) return;
            NeonButton resources = GlassKeyed(0, "Resources");
            if (resources != null) GlassAct(habits, "x_resources", "Resources", "act", resources, GlassMain(resources), delegate { return resourcesLine.Text; }, "Open");
            GlassAct(habits, "x_remote", "Capri Remote", "act", remoteKey, GlassMain(remoteKey), null, "Open");
            NeonButton update = GlassKeyed(0, "Check for updates");
            if (update != null) GlassAct(habits, "x_update", "Check for updates", "act", update, GlassMain(update), delegate { return updateNote.Text; }, "Check");
            NeonButton help = GlassKeyed(0, "Help");
            if (help != null) GlassAct(habits, "x_help", "Help", "act", help, GlassMain(help), null, "Open");
            GlassAct(habits, "x_support", "Support Capri", "act", support, GlassMain(support), null, "Open");
        }

        internal static void BandChecks(Pet pet, List<string> checks)
        {
            Mainframe frame = new Mainframe(pet);
            try
            {
                List<GlassSection> made = frame.GlassSections();
                GlassSection doom = made.Find(one => one.Id == "doomscroll"), shard = made.Find(one => one.Id == "shard");
                if (doom == null || shard == null) throw new Exception("DOOMSCROLL or SHARD lost its own page.");
                if (!doom.Rows.Exists(row => row.Label == "Scroll limit") || doom.Band.Exists(band => (band.Label ?? "").IndexOf("SHARD", StringComparison.OrdinalIgnoreCase) >= 0) || doom.Rows.Exists(row => (row.Label ?? "").IndexOf("shard", StringComparison.OrdinalIgnoreCase) >= 0))
                    throw new Exception("DOOMSCROLL took SHARD's rows.");
            }
            finally { frame.Close(); }
            checks.Add("PASS her glass settings give DOOMSCROLL, SHARD and UNINSTALL their own pages on Mac and Linux");
        }

        private void GlassChoice(GlassSection section, string id, string label, string hint, string[] names, Func<int> index, Action<int> pick)
        {
            GlassRow row = new GlassRow { Id = GlassId(id), Label = label, Kind = "pick", Hint = hint };
            row.Options = delegate { return names; };
            row.Index = index;
            row.Value = delegate { int at = index(); return at >= 0 && at < names.Length ? names[at] : ""; };
            row.OptionEnabled = delegate(int at) { return at >= 0 && at < names.Length; };
            row.Pick = delegate(int at) { if (row.OptionEnabled(at) && at != index()) pick(at); };
            row.Step = delegate(int by) { int at = Math.Max(0, Math.Min(names.Length - 1, index() + by)); if (at != index()) pick(at); };
            section.Rows.Add(row);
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

        internal List<Mod> GlassModsAll { get { return pet.ModList.All; } }
        internal string[] GlassModsColours { get { return pet.ModList.ColoursNow; } }
        internal string GlassModsSays { get { return modStatus == null ? "" : modStatus.Text; } }
        internal string GlassModsUpdateText { get { return modUpdate == null ? "Update mods" : modUpdate.Text; } }
        internal bool GlassModsUpdateBusy { get { return modLooking || modUpdating || ModsBusy; } }
        internal void GlassModsImport() { PickModFile(); }
        internal void GlassModsBrowse() { BrowseMods(); }
        internal void GlassModsFolder() { OpenModsFolder(); }
        internal void GlassModsUpdate() { UpdateMods(); }
        internal void GlassModsResetColours() { ResetColours(); }
        internal void GlassModsAnimations() { EditAnimations(); }
        internal void GlassModsPlugin(Mod mod) { OpenPluginSheet(mod); }
        internal void GlassModsSwitch(Mod mod) { Switch(mod); }

        internal void GlassModsRemove(Mod mod)
        {
            if (Refused(true)) return;
            try { pet.ModList.Remove(mod); ModSays("Removed " + mod.File.Name + "."); }
            catch (Exception error) { ModSays(error.Message); }
            ModsChanged();
        }

        internal void GlassModsColour(int slot, string value)
        {
            string[] now = pet.ModList.ColoursNow;
            for (int i = 0; i < colourEntries.Length; i++) colourEntries[i].Box.Text = i < now.Length ? now[i] ?? "" : "";
            if (slot >= 0 && slot < colourEntries.Length) colourEntries[slot].Box.Text = value ?? "";
            SaveColours();
        }
    }
}
