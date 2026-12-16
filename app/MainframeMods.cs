using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        private const int ModRows = 3, ModRowTop = 334, ModRowHeight = 62, ModListHead = 276;
        // A mod row's own height inside its 62, the page buttons' row, a one-line "No mods" note, COLORS' gap above it when
        // nothing pages, the rows from COLORS' heading to its last buttons, and the room left under them.
        private const int ModRowOwn = 56, ModPageRow = 30, ModNoteTall = 20, ModColoursGap = 14, ModColoursTall = 80, ModsRoom = 32;
        private readonly List<KeyValuePair<Control, int>> modBelowPlugs = new List<KeyValuePair<Control, int>>(), modBelowRows = new List<KeyValuePair<Control, int>>();
        private readonly List<Control> modScrolled = new List<Control>();
        private int modsTall = ModRowTop + ModRowHeight * ModRows + ModPageRow + ModColoursTall + ModsRoom;
        private readonly List<KeyValuePair<Control, int>> modLeft = new List<KeyValuePair<Control, int>>();
        private readonly Label[] modNames = new Label[ModRows], modAbouts = new Label[ModRows];
        private readonly Key[] modSwitches = new Key[ModRows], modRemoves = new Key[ModRows], modPublishes = new Key[ModRows], modOptions = new Key[ModRows];
        private Key modsKey, modBack, modNext, modBrowse;
        private Head modListHead;
        private readonly Key[] colourKeys = new Key[ArtColors.Slots];
        private Label modStatus, modCaption, modEmpty, modNoMatch, modPage;
        private readonly Timer modStatusTimer = new Timer();
        private Entry modSearch;
        private List<Mod> modShown = new List<Mod>();
        private bool modded;
        internal bool ModsOpen { get { return modded; } }
        private int modFirst;

        private void BuildMods()
        {
            ModAsk = AskToRun;
            int first = Controls.Count;
            Section("MODS >", 0, 58);
            modCaption = Caption("Code mods can reach your whole PC. Only trusted ones.", 28, 80, Look.Mono(8.5f, FontStyle.Italic, GraphicsUnit.Point), Faint);
            Key import = Make("Import mod", 28, 104, 100, 28, delegate { ImportMod(); });
            import.Accent = Cyan;
            import.Loud = true;
            modBrowse = Make("Browse mods", 134, 104, 100, 28, delegate { BrowseMods(); });
            Key folder = Make("Mods folder", 240, 104, 116, 28, delegate { OpenModsFolder(); });
            Explain(import, "Import mod", "MainframeMods.cs");
            Explain(modBrowse, "Browse mods", "MainframeMods.cs");
            Explain(folder, "Open mods folder", "MainframeMods.cs");
            // What a mod did takes the caption's line until modStatusTimer clears it, so no empty row waits under the buttons.
            modStatus = ModLabel("", 28, 80, 328, 20, Font, Faint);
            modStatus.Visible = false;
            modStatus.TextChanged += delegate { bool quiet = modStatus.Text.Length == 0; modCaption.Visible = quiet; modStatus.Visible = !quiet; };
            modStatusTimer.Tick += delegate { ModQuiet(); };
            FormClosed += delegate { modStatusTimer.Stop(); modStatusTimer.Dispose(); };
            // A long import error, like a compiler's, is cut to one line here, and hovering it shows the whole thing.
            ((Note)modStatus).Hovers = true;
            // Mod names can hold an &, like Dice & Decider, so it isn't read as a shortcut key.
            modStatus.UseMnemonic = false;
            BuildPlugs();
            int belowPlugs = Controls.Count;
            modListHead = Section("INSTALLED >", 0, ModListHead);
            modSearch = Input(28, ModListHead + 24, 222, 26);
            modSearch.Cue = "Search by name or author";
            modSearch.Box.AccessibleName = "Search your installed mods";
            Explain(modSearch, "Search installed mods", "MainframeMods.cs", null, "Search installed mods");
            modSearch.Box.TextChanged += delegate { modFirst = 0; FillMods(); };
            modUpdate = Make("Update mods", 256, ModListHead + 24, 100, 26, delegate { UpdateMods(); });
            modUpdate.AccessibleName = "Update your installed mods from the mods directory";
            modUpdateUsual = modUpdate.Accent;
            Explain(modUpdate, "Update mods", "MainframeMods.cs", null, "Update mods");
            modEmpty = ModLabel("No mods yet. Import a " + Mods.Extension + " file.", 28, ModRowTop, 328, 20, Font, Faint);
            modNoMatch = ModLabel("No mods match.", 28, ModRowTop, 328, 20, Font, Faint);
            for (int i = 0; i < ModRows; i++)
            {
                int row = i, top = ModRowTop + ModRowHeight * i;
                modNames[i] = ModLabel("", 28, top + 3, 196, 20, Type(10f, true), White);
                modSwitches[i] = Make("On", 230, top, 54, 22, delegate { SwitchMod(row); });
                modRemoves[i] = Make("Remove", 290, top, 66, 22, delegate { RemoveMod(row); });
                modAbouts[i] = ModLabel("", 28, top + 26, 256, 30, Look.Mono(8.5f, FontStyle.Regular, GraphicsUnit.Point), Faint);
                Explain(modSwitches[i], "Mod switch", "MainframeMods.cs", null, "On / Off");
                Explain(modRemoves[i], "Remove", "MainframeMods.cs");
                modPublishes[i] = Make("Publish", 290, top + 28, 66, 22, delegate { PublishMod(row); });
                Explain(modPublishes[i], "Publish mod", "MainframeMods.cs");
                modOptions[i] = Make("Options", 214, top + 28, 70, 22, delegate { OpenModOptions(row); });
                Explain(modOptions[i], "Mod options", "MainframeMods.cs");
            }
            modBack = Make("Back", 28, ModRowTop + ModRowHeight * ModRows, 60, 22, delegate { modFirst -= ModRows; FillMods(); });
            modPage = ModLabel("", 96, ModRowTop + ModRowHeight * ModRows + 3, 192, 18, Font, Faint);
            modPage.TextAlign = ContentAlignment.MiddleCenter;
            Explain(modBack, "Mod pages", "MainframeMods.cs");
            modNext = Make("Next", 296, ModRowTop + ModRowHeight * ModRows, 60, 22, delegate { modFirst += ModRows; FillMods(); });
            Explain(modNext, "Mod pages", "MainframeMods.cs");
            int belowRows = Controls.Count;
            Section("COLORS >", 0, ModRowTop + ModRowHeight * ModRows + ModPageRow);
            int colourRow = ModRowTop + ModRowHeight * ModRows + 54;
            for (int i = 0; i < ArtColors.Slots; i++)
            {
                int slot = i;
                colourKeys[i] = Make(ArtColors.Names[i], 28 + i * 66, colourRow, 62, 26, delegate { PickColour(slot); });
                colourKeys[i].AccessibleName = "Change her " + ArtColors.Names[i].ToLowerInvariant() + " color";
                Explain(colourKeys[i], "Her colors", "MainframeMods.cs", null, "Her colors");
            }
            Key colourReset = Make("Reset colors", 28, colourRow + 32, 104, 24, delegate { ResetColours(); });
            Explain(colourReset, "Reset colors", "MainframeMods.cs");
            Key animations = Make("Animations", 138, colourRow + 32, 104, 24, delegate { EditAnimations(); });
            animations.AccessibleName = "Edit her animations";
            Explain(animations, "Animations", "MainframeMods.cs");
            Key newCompanion = Make("New companion", 248, colourRow + 32, 108, 24, delegate { MakeCompanion(); });
            newCompanion.AccessibleName = "Make a companion of your own from one drawing";
            Explain(newCompanion, "New companion", "MainframeMods.cs");
            modScrolled.AddRange(mainScrolled);
            for (int i = first; i < Controls.Count; i++)
            {
                Control control = Controls[i];
                modLeft.Add(new KeyValuePair<Control, int>(control, control.Left));
                if (i >= belowPlugs) (i >= belowRows ? modBelowRows : modBelowPlugs).Add(new KeyValuePair<Control, int>(control, control.Top));
                if (!modScrolled.Contains(control)) modScrolled.Add(control);
                control.Enter += delegate { Reveal(control); };
                control.Left += Far;
                Reachable(control, false);
            }
        }

        // Her Mods page closes up where plug-in tiles or mod rows aren't, and the window ends under its last row (PR 464).
        // A list that pages keeps all three rows, so Back and Next don't move between pages.
        private void PlaceMods()
        {
            if (modListHead == null) return;
            int plugsGone = plugShown == null || plugShown.Count == 0 ? PlugTall - ModNoteTall : 0;
            bool pages = modShown.Count > ModRows;
            int rows = Math.Max(0, Math.Min(ModRows, modShown.Count - modFirst));
            int rowsEnd = rows > 0 ? ModRowTop + ModRowHeight * (rows - 1) + ModRowOwn : ModRowTop + ModNoteTall;
            int rowsGone = pages ? 0 : ModRowTop + ModRowHeight * ModRows + ModPageRow - rowsEnd - ModColoursGap;
            foreach (KeyValuePair<Control, int> entry in modBelowPlugs) entry.Key.Top = Scaled(entry.Value - plugsGone);
            foreach (KeyValuePair<Control, int> entry in modBelowRows) entry.Key.Top = Scaled(entry.Value - plugsGone - rowsGone);
            modsTall = ModRowTop + ModRowHeight * ModRows + ModPageRow + ModColoursTall + ModsRoom - plugsGone - rowsGone;
        }

        private Label ModLabel(string text, int x, int y, int width, int height, Font font, Color colour)
        {
            Label label = Caption(text, x, y, font, colour);
            label.AutoSize = false;
            label.AutoEllipsis = true;
            label.Size = new Size(width, height);
            return label;
        }

        internal bool ModsShown { get { return modded; } }

        // Where a skin that's on sits in her stack, said plainly.
        private string Stacked(Mod mod)
        {
            List<Mod> stack = capri.ModList.SkinStack;
            int at = stack.IndexOf(mod);
            if (at < 0) return mod.File.Name + " is off.";
            if (stack.Count == 1) return mod.File.Name + " is on.";
            if (at == 0) return mod.File.Name + " is on, at the bottom, under " + stack[1].File.Name + (stack.Count > 2 ? " and " + (stack.Count - 2) + " more." : ".");
            return mod.File.Name + " is on, on top of " + stack[at - 1].File.Name + (at > 1 ? " and " + (at - 1) + " more." : ".");
        }

        private void CheckModsKey()
        {
            if (more.Left != Scaled(146) || more.Text != "Settings" || modsKey.Top != more.Top || modsKey.Left < more.Right || modsKey.Right > minimize.Left) throw new Exception("Settings or Mods is in the wrong place.");
            try
            {
                foreach (bool fallback in new[] { false, true })
                {
                    LayoutScale(96, 100, fallback);
                    foreach (bool page in new[] { false, true })
                    {
                        ShowMods(page);
                        string crowded = TextFits() ?? Overlap();
                        if (crowded != null) throw new Exception("The Mods page or key overlaps" + (fallback ? " on the fallback font: " : ": ") + crowded);
                    }
                    ShowSettings(false);
                    if (more.Text != "Back") throw new Exception("Settings lost Back while Mods was open.");
                    more.PerformClick();
                    if (modded || paged || more.Text != "Settings") throw new Exception("Back did not leave Mods.");
                }
            }
            finally { LayoutScale(0, 0); ShowMods(false); }
        }

        internal void ShowMods(bool on)
        {
            DismissHint();
            CloseSearchList();
            if (on && paged) ShowSettings(false);
            ScrollPage(0);
            modded = on;
            more.Text = on ? "Back" : "Settings";
            more.Invalidate();
            Place();
            foreach (KeyValuePair<Control, int> entry in mainLeft) Reachable(entry.Key, !on);
            foreach (KeyValuePair<Control, int> entry in modLeft) Reachable(entry.Key, on);
            if (Hidden(ActiveControl)) more.Focus();
            if (on) FillMods();
            Arrange(expanded);
        }

        private void FillMods()
        {
            FillPlugs();
            List<Mod> mods = ShownMods(capri.ModList.All.FindAll(one => !one.Plugin), modSearch.Box.Text);
            modShown = mods;
            int total = mods.Count, pageSize = ModRows;
            modFirst = Math.Max(0, Math.Min(modFirst, (Math.Max(0, total - 1) / pageSize) * pageSize));
            modEmpty.Visible = !capri.ModList.All.Exists(one => !one.Plugin);
            modNoMatch.Visible = total == 0 && !modEmpty.Visible;
            for (int i = 0; i < ModRows; i++)
            {
                Mod mod = modFirst + i < mods.Count ? mods[modFirst + i] : null;
                modNames[i].Visible = modAbouts[i].Visible = modSwitches[i].Visible = modRemoves[i].Visible = modPublishes[i].Visible = mod != null;
                bool options = mod != null && (mod.App ? mod.On && Mods.OpenBox != null : mod.Code && mod.On && capri.HasModOptions(mod.File.Id));
                modOptions[i].Visible = options;
                modAbouts[i].Width = Scaled(options ? 180 : 256);
                if (mod == null) continue;
                modOptions[i].Text = mod.App ? "Open" : "Options";
                modOptions[i].AccessibleName = mod.App ? "Open " + mod.File.Name : "Open " + mod.File.Name + "'s options";
                modOptions[i].Invalidate();
                modNames[i].Text = mod.File.Name + (string.IsNullOrEmpty(mod.File.Version) ? "" : " v" + mod.File.Version);
                modNames[i].ForeColor = mod.On ? White : Faint;
                modAbouts[i].Text = ((mod.Changed ? "CHANGED, approve it again. " : mod.Code ? "RUNS CODE. " : mod.App ? (mod.Draft ? "DRAFT SHE WROTE, read it before you turn it on. " : "") + "APP, " + (mod.File.App.Hosts.Length == 0 ? "works offline. " : "reaches " + string.Join(", ", mod.File.App.Hosts) + ". ") : mod.Tool ? "TOOL, reads from " + string.Join(", ", mod.File.Recipe.Domains) + ". " : mod.Skin ? (mod.On && capri.ModList.SkinStack.Count > 1 ? "SKIN, LAYER " + (capri.ModList.SkinStack.IndexOf(mod) + 1) + " OF " + capri.ModList.SkinStack.Count + ". " : "SKIN. ") : mod.Skill ? (mod.Own ? "YOUR SKILL. " : "SKILL. ") : Mods.CompanionLabel(mod)) + (string.IsNullOrEmpty(mod.File.Author) ? "" : "by " + mod.File.Author + ". ") + (mod.File.Description ?? "") + (mod.Code || mod.File.WakeNames.Length == 0 ? "" : " Names: " + string.Join(", ", mod.File.WakeNames)) + (mod.Skill && mod.File.Games.Length > 0 ? " For " + mod.File.Games[0] + "." : mod.Skill && mod.File.Apps != null && mod.File.Apps.Length > 0 ? " For " + mod.File.Apps[0] + "." : "")).Trim();
                modAbouts[i].ForeColor = mod.Changed ? Rose : Faint;
                modSwitches[i].Text = mod.On ? "On" : "Off";
                modSwitches[i].Accent = mod.On ? Cyan : Rose;
                modSwitches[i].AccessibleName = (mod.On ? "Turn off " : "Turn on ") + mod.File.Name;
                modRemoves[i].AccessibleName = "Remove " + mod.File.Name;
                modPublishes[i].AccessibleName = "Publish " + mod.File.Name + " to the mods directory";
                modSwitches[i].Invalidate();
            }
            bool pages = total > pageSize;
            modBack.Visible = modNext.Visible = modPage.Visible = pages;
            modBack.Enabled = modFirst > 0;
            modNext.Enabled = modFirst + pageSize < total;
            modPage.Text = "Page " + (modFirst / pageSize + 1) + " of " + ((total - 1) / pageSize + 1);
            string[] colours = capri.ModList.ColoursNow;
            for (int i = 0; i < ArtColors.Slots; i++)
            {
                string shown = colours[i] ?? ArtColors.Usual[i];
                Color swatch = ColorTranslator.FromHtml(shown);
                colourKeys[i].Accent = swatch.GetBrightness() < 0.2f ? Faint : swatch;
                colourKeys[i].Invalidate();
            }
            if (capri.ModList.Problems.Count > 0) ModSays("Skipped " + capri.ModList.Problems[0], true);
            if (modded) Arrange(expanded);
        }

        private static List<Mod> ShownMods(List<Mod> mods, string search)
        {
            string[] words = (search ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            return mods.FindAll(delegate(Mod mod)
            {
                string named = (mod.File.Name ?? "") + " " + (mod.File.Author ?? "");
                foreach (string word in words) if (named.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) return false;
                return true;
            });
        }

        private void ModQuiet()
        {
            modStatusTimer.Stop();
            modStatus.Text = "";
        }

        private void ModSays(string text, bool problem)
        {
            modStatusTimer.Stop();
            modStatus.Text = text;
            modStatus.ForeColor = problem ? Rose : Cyan;
            if (!string.IsNullOrEmpty(text))
            {
                modStatusTimer.Interval = problem ? 10000 : 5000;
                modStatusTimer.Start();
            }
        }

        private void ImportMod()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Import a Capri mod";
                dialog.Filter = "Capri mods (*" + Mods.Extension + ";*" + Mods.CodeExtension + ";*" + Mods.SkinExtension + ";*" + Mods.SkillExtension + ";*" + Mods.ToolExtension + ";*" + Mods.AppExtension + ";*" + Mods.PluginExtension + ";*" + Mods.CompanionExtension + ")|*" + Mods.Extension + ";*" + Mods.CodeExtension + ";*" + Mods.SkinExtension + ";*" + Mods.SkillExtension + ";*" + Mods.ToolExtension + ";*" + Mods.AppExtension + ";*" + Mods.PluginExtension + ";*" + Mods.CompanionExtension
                    + "|Claude plug-ins and MCP servers (plugin.json, .mcp.json)|plugin.json;capri-plugin.json;.mcp.json;mcp.json";
                if (dialog.ShowDialog(this) == DialogResult.OK) ImportMod(dialog.FileName);
            }
        }

        internal bool ImportMod(string file)
        {
            try
            {
                Mod mod = capri.ModList.Import(file, ModAsk);
                if (mod == null)
                {
                    ModSays("Not imported. Nothing ran.", false);
                    return false;
                }
                if (mod.Plugin) ShowPlug(mod);
                FillMods();
                ModSays(mod.Plugin ? PluginOn(mod) : mod.App ? mod.File.Name + " is in, switched off. Turn it on to check where it can reach." : mod.Skin ? Stacked(mod) : mod.Pack != null ? Mods.CompanionSays(mod) : mod.Code ? mod.File.Name + " is on and running." : mod.Tool ? mod.File.Name + " is on. She can use it as " + mod.File.Recipe.ToolName.Replace('_', ' ') + "." : mod.Skill ? mod.File.Name + " is on." + (mod.File.Games.Length > 0 ? " She uses it when she plays " + mod.File.Games[0] + "." : mod.File.Apps != null && mod.File.Apps.Length > 0 ? " She uses it when she does something in " + mod.File.Apps[0] + "." : " She can read it when it fits.") : mod.File.WakeNames.Length == 0 ? mod.File.Name + " is on." : mod.File.Name + " is on. She now answers to " + Mods.Listed(mod.File.WakeNames) + " too.", false);
                return true;
            }
            catch (ModException error)
            {
                // Its whole reason goes to errors.txt too, and the list shows a code mod that saved but didn't start as off.
                Brain.Log("mods", -1, Path.GetFileName(file) + ": " + error.Message);
                FillMods();
                ModSays(error.Message, true);
                return false;
            }
        }

        // An update from a directory card: like an import, but every mod stays on or off as it was.
        internal bool UpdateMod(string file, string id)
        {
            try
            {
                Mod mod = capri.ModList.Update(file, ModAsk);
                if (mod == null)
                {
                    ModSays("Not updated. The old one is still in.", false);
                    return false;
                }
                UpdateDone(id, file);
                FillMods();
                ModSays(mod.File.Name + " is updated" + (mod.File.Version != null ? " to " + mod.File.Version : "") + (mod.On ? "." : ". It's still off."), false);
                return true;
            }
            catch (ModException error)
            {
                Brain.Log("mods", -1, Path.GetFileName(file) + ": " + error.Message);
                FillMods();
                ModSays(error.Message, true);
                return false;
            }
        }

        internal bool ModStatusHovers { get { Note note = modStatus as Note; return note != null && note.Hovers; } }

        private static string DirectoryProblem(Exception error, string lead)
        {
            return error is ModException ? error.Message : lead + error.Message;
        }

        private void PickColour(int slot)
        {
            string now = capri.ModList.ColoursNow[slot] ?? ArtColors.Usual[slot];
            using (ColorDialog dialog = new ColorDialog { FullOpen = true, Color = ColorTranslator.FromHtml(now) })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                Color picked = dialog.Color;
                try
                {
                    capri.ModList.SetColour(slot, "#" + picked.R.ToString("X2") + picked.G.ToString("X2") + picked.B.ToString("X2"));
                    FillMods();
                    ModSays("Her " + ArtColors.Names[slot].ToLowerInvariant() + " changed. Saved as My Colors, so you can share it.", false);
                }
                catch (IOException error) { ModSays("Couldn't save that color: " + error.Message, true); }
                catch (UnauthorizedAccessException error) { ModSays("Couldn't save that color: " + error.Message, true); }
            }
        }

        private void ResetColours()
        {
            try
            {
                capri.ModList.ResetColours();
                FillMods();
                ModSays("Her own colors are back.", false);
            }
            catch (IOException error) { ModSays("Couldn't reset her colors: " + error.Message, true); }
            catch (UnauthorizedAccessException error) { ModSays("Couldn't reset her colors: " + error.Message, true); }
        }

        private Mod ShownMod(int row)
        {
            int at = modFirst + row;
            if (at < modShown.Count)
            {
                string path = modShown[at].Path;
                string id = modShown[at].File.Id;
                Mod current = capri.ModList.All.Find(delegate(Mod mod) { return string.Equals(mod.Path, path, StringComparison.OrdinalIgnoreCase) && string.Equals(mod.File.Id, id, StringComparison.OrdinalIgnoreCase); });
                if (current != null) return current;
            }
            FillMods();
            ModSays("That mod is no longer installed. The list is updated.", true);
            return null;
        }

        private bool SwitchMod(int row)
        {
            Mod mod = ShownMod(row);
            return mod != null && Switch(mod);
        }

        // On or off, the same way from her list, a plug-in's tile or its window: a plug-in turning on asks with its box first.
        private bool Switch(Mod mod)
        {
            if (mod == null) return false;
            try
            {
                bool done = capri.ModList.Set(mod, !mod.On, ModAsk);
                FillMods();
                ModSays(!done ? mod.File.Name + " stays off. Nothing ran." : mod.Skin ? Stacked(mod) : mod.Pack != null ? Mods.CompanionSays(mod) : mod.File.Name + (mod.On ? " is on." : " is off."), false);
                if (mod.Plugin) RefreshPluginSheet(true);
                if (done && mod.On) Started(mod);
                return done;
            }
            catch (ModException error) { ModSays(error.Message, true); }
            catch (IOException error) { ModSays("Couldn't change that mod: " + error.Message, true); }
            catch (UnauthorizedAccessException error) { ModSays("Couldn't change that mod: " + error.Message, true); }
            return false;
        }

        internal bool SwitchModForTest(int row) { return SwitchMod(row); }

        // A code mod started, stopped or set its options, one changed her skins, or a plug-in's tools moved on: the list shows it,
        // a stopped mod's options close and a plug-in's window catches up.
        internal void ModsChanged()
        {
            GlassPoke();
            if (optionsSheet != null && !optionsSheet.IsDisposed && !capri.HasModOptions(optionsSheet.ModId)) optionsSheet.Close();
            if (pageSheet != null && !pageSheet.IsDisposed && !capri.ModRunningNow(pageSheet.ModId)) pageSheet.Close();
            if (modded) FillMods();
            RefreshPluginSheet(false);
        }

        private ModOptionsSheet optionsSheet;

        private void OpenModOptions(int row)
        {
            Mod mod = ShownMod(row);
            if (mod == null) return;
            if (mod.App) { capri.ModList.OpenApp(mod, ""); return; }
            Control made;
            string title;
            string problem = capri.MakeModOptions(mod.File.Id, out made, out title);
            if (problem != null) { ModSays(problem, true); return; }
            if (optionsSheet != null && !optionsSheet.IsDisposed) optionsSheet.Close();
            Size wanted = made.Width > 0 && made.Height > 0 ? made.Size : made.PreferredSize;
            int wide = Math.Max(360, Math.Min(1000, wanted.Width + 48)), tall = Math.Max(160, Math.Min(760, wanted.Height + 84));
            optionsSheet = new ModOptionsSheet(this, SheetZoom(wide, tall), mod.File.Id, title, made, wide, tall);
            optionsSheet.Show(this);
            optionsSheet.Activate();
        }

        internal string ModOptionsTitle { get { return optionsSheet == null || optionsSheet.IsDisposed ? null : optionsSheet.Text; } }

        // A code mod's own page, opened from the mod: one at a time, in a sheet like its options, bigger if it wants.
        private ModOptionsSheet pageSheet;

        internal void OpenModPage(string id, string title, Control made)
        {
            if (pageSheet != null && !pageSheet.IsDisposed) pageSheet.Close();
            Size wanted = made.Width > 0 && made.Height > 0 ? made.Size : made.PreferredSize;
            int wide = Math.Max(360, Math.Min(1200, wanted.Width + 48)), tall = Math.Max(160, Math.Min(900, wanted.Height + 84));
            pageSheet = new ModOptionsSheet(this, SheetZoom(wide, tall), id, title, made, wide, tall);
            pageSheet.Show(this);
            pageSheet.Activate();
        }

        internal void CloseModPage(string id)
        {
            if (pageSheet != null && !pageSheet.IsDisposed && pageSheet.ModId == id) pageSheet.Close();
        }

        internal string ModPageTitle { get { return pageSheet == null || pageSheet.IsDisposed ? null : pageSheet.Text; } }

        internal string OpenModOptionsForTest(int row)
        {
            modFirst = 0;
            OpenModOptions(row);
            return optionsSheet == null || optionsSheet.IsDisposed ? modStatus.Text : optionsSheet.Crowded();
        }

        // A code mod's own options, made by the mod, in a sheet like her other mod windows.
        private sealed class ModOptionsSheet : ModSheet
        {
            internal readonly string ModId;

            internal ModOptionsSheet(Mainframe owner, float zoom, string id, string title, Control made, int wide, int tall)
                : base(owner, zoom, title, title.ToUpperInvariant() + " >", wide, tall)
            {
                ModId = id;
                made.Bounds = Box(24, 60, wide - 48, tall - 84);
                made.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
                Controls.Add(made);
                Frame.Fit(this);
            }
        }
        internal string ModStatusText { get { return modStatus.Text; } }

        internal Func<ModFile, string, bool> ModAsk;

        private bool AskToRun(ModFile mod, string hash)
        {
            return Mods.ApproveRun(mod, hash, AskRunQuestion);
        }

        private bool AskRunQuestion(string title, string text)
        {
            return Question.Ask(this, text, title);
        }

        private void RemoveMod(int row)
        {
            Mod mod = ShownMod(row);
            if (mod == null) return;
            try
            {
                capri.ModList.Remove(mod);
                FillMods();
                ModSays(mod.File.Name + " is removed.", false);
            }
            catch (IOException error) { ModSays("Couldn't remove that mod: " + error.Message, true); }
            catch (UnauthorizedAccessException error) { ModSays("Couldn't remove that mod: " + error.Message, true); }
        }

        private void OpenModsFolder()
        {
            try
            {
                Directory.CreateDirectory(capri.ModList.Folder);
                using (Process.Start("explorer.exe", "\"" + capri.ModList.Folder + "\"")) { }
            }
            catch (Exception error)
            {
                if (!(error is IOException || error is UnauthorizedAccessException || error is System.ComponentModel.Win32Exception)) throw;
                ModSays("Couldn't open the mods folder: " + error.Message, true);
            }
        }

        private const string LongModProblem = "Couldn't build Long Mod: main.cs(12,40): error CS1002: ; expected, main.cs(14,9): error CS0103: The name 'cpu' does not exist in the current context.";

        private void CheckModsLayout(List<string> checks, string output)
        {
            int wasDpi = layoutDpi, wasText = layoutText;
            bool wasFallback = layoutFallback;
            try
            {
                foreach (int percent in new[] { 100, 200 })
                {
                    LayoutScale(percent * 96 / 100, 100);
                    ModSays("", false);
                    string problem = TextFits() ?? Overlap();
                    if (problem != null) throw new Exception("The Mods page doesn't fit at " + percent + "%: " + problem);
                    if (!modCaption.Visible || modStatus.Visible || plugBack.Top - modBrowse.Bottom > Scaled(12)) throw new Exception("The Mods page at " + percent + "% left a gap of " + (plugBack.Top - modBrowse.Bottom) + " px under its buttons, or hid its caption.");
                    SaveModsPicture(output, "mods-" + percent);
                    ModSays(LongModProblem, true);
                    problem = TextFits() ?? Overlap();
                    if (problem != null) throw new Exception("A long mod error doesn't fit at " + percent + "%: " + problem);
                    if (modCaption.Visible || !modStatus.Visible || modStatus.Top != modCaption.Top || modStatus.Bottom > modBrowse.Top || modStatus.Height > Scaled(22) || modStatus.ForeColor != Rose
                        || modStatus.Text != LongModProblem || modStatus.AccessibilityObject.Name != LongModProblem || !ModStatusHovers || !modStatusTimer.Enabled)
                        throw new Exception("A long mod error at " + percent + "% didn't take the caption's one line in the problem colour with its whole text for hover and screen readers.");
                    SaveModsPicture(output, "mods-error-" + percent);
                    ModQuiet();
                    if (!modCaption.Visible || modStatus.Text.Length != 0) throw new Exception("The caption didn't come back when the mod message timed out.");
                }
                checks.Add("PASS Mods page: a mod message takes the caption's one line (cut with ... and whole on hover and for screen readers) until it times out, PLUG-INS sits right under the buttons, and it fits at 100% and 200%");
            }
            finally
            {
                LayoutScale(wasDpi, wasText, wasFallback);
                ModSays("", false);
            }
        }

        private static string NameMod(string folder, string id, string name, string wake)
        {
            string file = Path.Combine(folder, id + Mods.Extension);
            File.WriteAllText(file, "{\"format\":1,\"id\":\"" + id + "\",\"name\":\"" + name + "\",\"version\":\"1.0.0\",\"author\":\"Avery\",\"description\":\"Checks her Mods page.\",\"wake_names\":[\"" + wake + "\"]}");
            return file;
        }

        private void ImportNameMods(string folder, params string[] names)
        {
            foreach (string name in names)
                if (!ImportMod(NameMod(folder, "fit-" + name.ToLowerInvariant(), "Fit " + name, name))) throw new Exception("A name mod for the Mods page check was refused: " + modStatus.Text);
        }

        private void RemoveModsBut(List<Mod> kept)
        {
            foreach (Mod mod in capri.ModList.All.ToArray()) if (!kept.Exists(one => one.File.Id == mod.File.Id)) capri.ModList.Remove(mod);
            FillMods();
        }

        // Her Mods window ends its room under the last row with 1 mod, a full page and a list that pages, at 100% and 200%, and on
        // a short screen it scrolls to that row at the zoom the main page has. Leaving Mods gives the main page its height back.
        internal void CheckModsFit(List<string> checks, string output)
        {
            List<Mod> kept = new List<Mod>(capri.ModList.All);
            int mainRoom = -1;
            ModsFitting(delegate
            {
                TestScreen = new Rectangle(0, 0, 2880, 1800);
                LayoutScale(96, 100);
                ShowMods(false);
                mainRoom = RoomUnder(LastRow());
                foreach (int screen in new[] { 100, 200, 0 })
                {
                    bool shortScreen = screen == 0;
                    foreach (int rows in new[] { 1, 3, 4 })
                    {
                        TopUpNameMods(output, rows);
                        string tag = rows + (rows == 1 ? " mod" : " mods") + " at " + (shortScreen ? "200% on a short screen" : screen + "%");
                        if (!ModsFit(checks, tag, shortScreen ? 200 : screen, shortScreen)) continue;
                        if (shortScreen && ScrollMost <= 0) throw new Exception("Mods with " + tag + " didn't scroll.");
                        if (shortScreen)
                        {
                            ScrollPage(ScrollMost);
                            int scrolled = pageScroll;
                            FillMods();
                            if (pageScroll != scrolled) throw new Exception("Mods with " + tag + " jumped from " + scrolled + " to " + pageScroll + " when its list refreshed.");
                        }
                        if (!shortScreen) { ModQuiet(); SaveModsPicture(output, "mods-fit-" + rows + "-" + screen); }
                        ScrollPage(0);
                    }
                    RemoveModsBut(kept);
                }
            }, kept);
            checks.Add("PASS Mods ends " + ModsRoom + " rows under its last row (the main page leaves " + mainRoom + ") with 1, 3 and 4 mods at 100% and 200%, scrolls to it on a short screen at the main page's zoom and keeps that scroll when its list refreshes, keeps its top edge, and leaving gives the main page its height back");
        }

        // The same at the size this check runs, with PLUG-INS showing over three mods; SmokeModsFit covers 100%, 200% and short screens.
        private void CheckModsFitWithPlugs(List<string> checks, string output)
        {
            List<Mod> kept = new List<Mod>(capri.ModList.All);
            ModsFitting(delegate
            {
                ImportNameMods(output, "Juno", "Vega", "Lyra");
                if (ModsFit(checks, "plug-ins and 3 mods", 0, false)) { ModQuiet(); SaveModsPicture(output, "mods-fit-plugins-3"); }
            }, kept);
            checks.Add("PASS Mods with PLUG-INS and 3 mods ends " + ModsRoom + " rows under its last row, and leaving gives the main page its height back");
        }

        private void ModsFitting(Action check, List<Mod> kept)
        {
            int wasDpi = layoutDpi, wasText = layoutText;
            bool wasFallback = layoutFallback;
            Rectangle screenWas = TestScreen;
            FormWindowState wasState = WindowState;
            bool wasModded = modded;
            Restore();
            try { check(); }
            finally
            {
                TestScreen = screenWas;
                ScrollPage(0);
                RemoveModsBut(kept);
                if (layoutDpi != wasDpi || layoutText != wasText || layoutFallback != wasFallback) LayoutScale(wasDpi, wasText, wasFallback);
                else Rezoom(Wanted());
                ShowMods(wasModded);
                WindowState = wasState;
            }
        }

        private void TopUpNameMods(string folder, int count)
        {
            foreach (string name in new[] { "Juno", "Vega", "Lyra", "Orla" })
            {
                if (capri.ModList.All.FindAll(one => !one.Plugin).Count >= count) return;
                if (!capri.ModList.All.Exists(one => one.File.Id == "fit-" + name.ToLowerInvariant())) ImportNameMods(folder, name);
            }
        }

        // Puts her at this size (0 keeps hers) on a tall screen or a short one that makes Mods scroll, and checks its height. False
        // when Windows won't make the window that tall here.
        private bool ModsFit(List<string> checks, string tag, int percent, bool shortScreen)
        {
            TestScreen = shortScreen ? new Rectangle(0, 0, 1366, 728) : new Rectangle(0, 0, 2880, 1800);
            if (percent > 0 && (layoutDpi != percent * 96 / 100 || layoutText != 100)) LayoutScale(percent * 96 / 100, 100);
            else Rezoom(Wanted());
            string problem = ModsFitProblem();
            if (problem == "held") { checks.Add("LIMIT Mods with " + tag + ": Windows held the window shorter than its rows on this desktop"); return false; }
            if (problem != null) throw new Exception("Mods with " + tag + " " + problem + ".");
            return true;
        }

        // What's wrong with the Mods window's height as it shows now, "held" when Windows won't make it that tall, or null.
        private string ModsFitProblem()
        {
            ShowMods(false);
            int mainTall = ClientSize.Height, top = Top;
            float zoomWas = zoom;
            ShowMods(true);
            int view = Math.Max(4 * ScrollRow, Math.Min(modsTall, (int)(Area().Height / Unit())));
            if (Scaled(view) > SystemInformation.MaxWindowTrackSize.Height) return "held";
            if (pageView != view || ClientSize.Height != Scaled(pageView)) return "showed " + pageView + " of its " + modsTall + " rows in " + ClientSize.Height + " px, on a screen with room for " + view;
            if (Top != top || Math.Abs(zoom - zoomWas) > 0.0001f) return "moved its top edge or changed her zoom";
            string crowded = TextFits() ?? Overlap();
            if (crowded != null) return "overlapped " + crowded;
            Control last = LastRow();
            int room = RoomUnder(last);
            if (Math.Abs(room - ModsRoom) > 2) return "left " + room + " rows under " + Named(last) + ", not " + ModsRoom;
            ShowMods(false);
            if (ClientSize.Height != mainTall || Math.Abs(zoom - zoomWas) > 0.0001f) return "didn't give the main page back its " + mainTall + " px (" + ClientSize.Height + ")";
            ShowMods(true);
            return null;
        }

        private void SaveModsPicture(string output, string name)
        {
            Refresh();
            using (Bitmap page = new Bitmap(Width, Height))
            {
                DrawToBitmap(page, new Rectangle(Point.Empty, Size));
                page.Save(Path.Combine(output, name + ".png"), ImageFormat.Png);
            }
        }

        internal void CheckMods(List<string> checks, string output)
        {
            FormWindowState wasState = WindowState;
            Restore();
            Mods mods = capri.ModList;
            Func<string, string, string> sample = delegate(string name, string body)
            {
                string file = Path.Combine(output, name);
                File.WriteAllText(file, body);
                return file;
            };
            string good = sample("custom-names" + Mods.Extension, "{\"format\":1,\"id\":\"custom-names\",\"name\":\"Custom Names\",\"version\":\"1.0.0\",\"author\":\"Avery\",\"description\":\"Answers to more names.\",\"wake_names\":[\"Nova\",\"Big Z\",\"Capricorn\"]}");
            foreach (Mod old in mods.All.ToArray()) mods.Remove(old);
            if (Hands.HeardName("Nova, what time is it?") || !Hands.HeardName("Capri, what time is it?")) throw new Exception("Her names were wrong before any mod.");
            ShowMods(true);
            if (!modded || more.Text != "Back" || modStatus.Left >= Far || modsKey.Left >= Far) throw new Exception("The Mods page did not open.");
            if (!ImportMod(good)) throw new Exception("A good mod was refused: " + modStatus.Text);
            if (mods.All.Count != 1 || !File.Exists(Path.Combine(mods.Folder, "custom-names" + Mods.Extension))) throw new Exception("An imported mod was not saved.");
            if (!Hands.HeardName("hey nova, what time is it") || !Hands.HeardName("BIG Z open notepad") || !Hands.HeardName("big   z") || !Hands.HeardName("ask capricorn") || !Hands.HeardName("Capri, hello"))
                throw new Exception("An imported name was not heard.");
            if (Hands.HeardName("the supernova was bright") || Hands.HeardName("novas are bright") || Hands.HeardName("big zebra"))
                throw new Exception("Part of a word counted as her name.");
            if (Hands.NoteFor(Hands.KitFor()).IndexOf("They can also call you Big Z, Capricorn or Nova", StringComparison.Ordinal) < 0 && Hands.NoteFor(Hands.KitFor()).IndexOf("They can also call you Nova, Big Z or Capricorn", StringComparison.Ordinal) < 0)
                throw new Exception("Her brain was not told her nicknames.");
            checks.Add("PASS mods: an imported mod adds whole-word names and tells her brain");
            using (Bitmap page = new Bitmap(Width, Height))
            {
                DrawToBitmap(page, new Rectangle(Point.Empty, Size));
                page.Save(Path.Combine(output, "mods-page.png"), ImageFormat.Png);
            }
            CheckModsLayout(checks, output);
            SwitchMod(0);
            if (Hands.HeardName("hey nova") || !Hands.HeardName("hey capri") || Hands.NoteFor(Hands.KitFor()).Contains("They can also call you")) throw new Exception("Turning a mod off left its names on.");
            mods.Load();
            if (mods.All[0].On) throw new Exception("A mod turned off came back on after loading.");
            SwitchMod(0);
            if (!Hands.HeardName("hey nova")) throw new Exception("Turning a mod back on did not bring its names back.");
            checks.Add("PASS mods: on and off apply straight away and off survives a reload");
            string[,] bad =
            {
                { "bad-json", "{nope" },
                { "bad-format", "{\"format\":99,\"id\":\"a\",\"name\":\"A\",\"wake_names\":[\"Nova\"]}" },
                { "bad-path", "{\"format\":1,\"id\":\"../../evil\",\"name\":\"A\",\"wake_names\":[\"Nova\"]}" },
                { "bad-name", "{\"format\":1,\"id\":\"a\",\"name\":\"A\",\"wake_names\":[\".*\"]}" },
                { "bad-short", "{\"format\":1,\"id\":\"a\",\"name\":\"A\",\"wake_names\":[\"x\"]}" },
                { "bad-empty", "{\"format\":1,\"id\":\"a\",\"name\":\"A\",\"wake_names\":[]}" }
            };
            for (int i = 0; i < bad.GetLength(0); i++)
                if (ImportMod(sample(bad[i, 0] + Mods.Extension, bad[i, 1])) || mods.All.Count != 1) throw new Exception("A bad mod was let in: " + bad[i, 0]);
            if (ImportMod(sample("wrong.txt", "{}"))) throw new Exception("A file that isn't a mod was let in.");
            if (Directory.GetFiles(mods.Folder, "*" + Mods.Extension).Length != 1) throw new Exception("A refused mod was left in her folder.");
            checks.Add("PASS mods: broken files, bad ids and bad names are refused");
            RemoveMod(0);
            if (mods.All.Count != 0 || Hands.HeardName("hey nova")) throw new Exception("Removing a mod left it behind.");
            ShowSettings(true);
            if (modded || !paged || modStatus.Left < Far) throw new Exception("Settings did not take over from Mods.");
            ShowMods(true);
            if (paged || !modded || modStatus.Left >= Far) throw new Exception("Mods did not take over from Settings.");
            ShowMods(false);
            if (modded || modStatus.Left < Far) throw new Exception("Back did not leave Mods.");
            CheckModsKey();
            checks.Add("PASS mods key: Mods sits in the CAPRI band, Settings stays where it was and turns into Back on the Mods page, and nothing overlaps with her own font or the fallback");
            using (Bitmap page = new Bitmap(Width, Height))
            {
                DrawToBitmap(page, new Rectangle(Point.Empty, Size));
                page.Save(Path.Combine(output, "main-page.png"), ImageFormat.Png);
            }
            WindowState = wasState;
            checks.Add("PASS mods: removing works and Mods and Settings swap cleanly");
            string ears = sample("ears" + Mods.Extension, "{\"format\":1,\"id\":\"ears\",\"name\":\"Ears\",\"sounds_like\":true,\"heard_as\":[\"Coppering\"],\"wake_names\":[\"Choom\"]}");
            string[] missedBefore = { "Copri, what time is it", "hey coppery", "Yokapri what's up", "CAH Bree are you there", "Shum, what time is it", "hey coppering" };
            string[] stayQuiet = { "copy that file", "the copper ore", "a cobra", "show me the map", "that's a shame", "in the room", "keeper of the keys", "hum a song" };
            foreach (string line in missedBefore) if (Hands.HeardName(line)) throw new Exception("Heard a sound-alike with no mod on: " + line);
            if (!ImportMod(ears)) throw new Exception("A sounds_like mod was refused: " + modStatus.Text);
            foreach (string line in missedBefore) if (!Hands.HeardName(line)) throw new Exception("Sounds like missed: " + line);
            foreach (string line in stayQuiet) if (Hands.HeardName(line)) throw new Exception("Sounds like fired on: " + line);
            if (!Hands.NoteFor(Hands.KitFor()).Contains("They can also call you Choom.")) throw new Exception("Her brain wasn't told only her real nickname.");
            SwitchMod(0);
            if (Hands.HeardName("hey coppery") || !Hands.HeardName("hey capri")) throw new Exception("Turning sounds like off left it on.");
            RemoveMod(0);
            checks.Add("PASS mods: sounds like catches her ears' misspellings, skips everyday words and switches off cleanly");
            string log = sample("log" + Mods.Extension, "{\"format\":1,\"id\":\"log\",\"name\":\"Log\",\"hearing_log\":true}");
            mods.LogHearing("nothing on yet", false);
            if (File.Exists(mods.LogPath)) throw new Exception("She kept a hearing log with no mod asking.");
            if (!ImportMod(log)) throw new Exception("A hearing log mod was refused: " + modStatus.Text);
            mods.LogHearing("hello there", false);
            if (!File.ReadAllText(mods.LogPath).Contains("ignored | hello there")) throw new Exception("The hearing log didn't record a line.");
            RemoveMod(0);
            if (File.Exists(mods.LogPath)) throw new Exception("Removing the hearing log mod left its list behind.");
            checks.Add("PASS mods: the hearing log only runs while its mod is on, and goes with it");
            CheckPlugSection(checks, output);
            CheckDirectory(checks, output);
            CheckDirectoryPlugins(checks, output);
        }
    }
}
