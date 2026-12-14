using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        private BlockPlacerWindow blockPlacer;

        internal void OpenBlockPlacer()
        {
            if (blockPlacer == null || blockPlacer.IsDisposed)
            {
                blockPlacer = new BlockPlacerWindow();
                if (Icon != null) blockPlacer.Icon = Icon;
                blockPlacer.Show(this);
            }
            if (blockPlacer.WindowState == FormWindowState.Minimized) blockPlacer.WindowState = FormWindowState.Normal;
            blockPlacer.Activate();
        }
    }

    internal sealed class BlockPlacerWindow : Form, LookWindow
    {
        internal static readonly string[] Materials = { "stone", "planks", "brick", "glass", "grass", "dirt", "sand", "snow", "water", "log", "leaves" };
        private readonly BlockPlot plot = new BlockPlot();
        private readonly BlockGrid grid;
        private readonly BlockPreview preview;
        private readonly Label status, selected, previewTitle;
        private readonly TextBox name;
        private readonly Plate material;
        private readonly ContextMenuStrip materials;
        private readonly NumericUpDown floor;
        private readonly Plate record, save, saveRecording, savePreview, picture, turnButton, place, cancel, add, remove, interactive;
        private BlockBlueprint staged;
        private BlockPoint at, eye;
        private bool eyeSet, dirty, recordingSaved;
        private int turn, materialIndex;
        private int previewTicket;
        private PreviewState beforePicture;
        private string refusal;

        private sealed class PreviewState
        {
            internal BlockBlueprint Blueprint;
            internal BlockPoint At;
            internal int Turn;
        }

        internal BlockPlacerWindow()
        {
            Text = "Block placer";
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = CityLook.Ground;
            ForeColor = CityLook.White;
            Font = Neon.Type(10f);
            ClientSize = new Size(940, 670);
            MinimumSize = new Size(740, 575);
            ShowInTaskbar = false;

            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18, 14, 18, 12), ColumnCount = 2, RowCount = 5 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
            foreach (int size in new[] { 44, 40, 0, 92, 44 }) layout.RowStyles.Add(new RowStyle(size == 0 ? SizeType.Percent : SizeType.Absolute, size == 0 ? 100 : size));
            Label heading = Line("Block placer", CityLook.White);
            heading.Font = Neon.Display(17);
            layout.Controls.Add(heading, 0, 0);
            interactive = Button("Make interactive…", 150, MakeInteractive, false);
            interactive.Anchor = AnchorStyles.Right;
            interactive.AccessibleDescription = "Save the current preview or plot as an offline page. Give it actions to play when opened or tapped.";
            interactive.Margin = new Padding(0);
            layout.Controls.Add(interactive, 1, 0);

            FlowLayoutPanel tools = Row();
            floor = new NumericUpDown { Minimum = 0, Maximum = BlockBlueprint.Extent - 1, Width = 52, Margin = new Padding(0, 4, 10, 0), BackColor = CityLook.Field, ForeColor = CityLook.White, AccessibleName = "Layer" };
            floor.ValueChanged += delegate { Select(new BlockPoint(at.X, (int)floor.Value, at.Z)); };
            material = Button("Stone ▾", 112, PickMaterial, false);
            materials = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true, Font = Font };
            for (int i = 0; i < Materials.Length; i++)
            {
                int index = i;
                materials.Items.Add(new ToolStripMenuItem(MaterialTitle(i), null, delegate { MaterialChanged(index); }));
            }
            MaterialChanged(0);
            add = Button("Add", 58, Put, true);
            remove = Button("Remove", 78, Remove, false);
            picture = Button("Picture to blueprint…", 151, Picture, false);
            tools.Controls.AddRange(new Control[] { FieldLabel("Layer"), floor, material, add, remove, Button("Set viewpoint", 106, SetEye, false), picture });
            layout.Controls.Add(tools, 0, 1);
            layout.SetColumnSpan(tools, 2);

            grid = new BlockGrid(Select, Put, Remove, SetEye) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 13, 0) };
            layout.Controls.Add(grid, 0, 2);
            TableLayoutPanel view = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Margin = Padding.Empty };
            view.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            view.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            view.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            previewTitle = Line("Build preview", CityLook.Cyan);
            preview = new BlockPreview { Dock = DockStyle.Fill, Margin = Padding.Empty };
            selected = Line("", CityLook.White);
            view.Controls.Add(previewTitle, 0, 0);
            view.Controls.Add(preview, 0, 1);
            view.Controls.Add(selected, 0, 2);
            layout.Controls.Add(view, 1, 2);

            FlowLayoutPanel actions = Row();
            actions.Padding = new Padding(0, 6, 0, 0);
            actions.WrapContents = true;
            record = Button("Record build", 108, Record, false);
            name = new TextBox { Width = 180, MaxLength = 96, Margin = new Padding(0, 6, 7, 0), BackColor = CityLook.Field, ForeColor = CityLook.White, BorderStyle = BorderStyle.FixedSingle, AccessibleName = "Blueprint name", Text = "My build" };
            save = Button("Save plot…", 96, delegate { Save(false); }, false);
            saveRecording = Button("Save recording…", 129, delegate { Save(true); }, false);
            Plate open = Button("Open blueprint…", 125, Import, false);
            savePreview = Button("Save preview…", 110, SavePreview, false);
            turnButton = Button("Rotate", 68, Rotate, false);
            place = Button("Place", 63, Place, true);
            cancel = Button("Cancel preview", 106, Cancel, false);
            Plate inspect = Button("Inspect image…", 115, Inspect, false);
            actions.Controls.AddRange(new Control[] { record, FieldLabel("Name"), name, saveRecording, save, open, savePreview, turnButton, place, cancel, inspect });
            actions.SetFlowBreak(save, true);
            layout.Controls.Add(actions, 0, 3);
            layout.SetColumnSpan(actions, 2);
            status = Line("Select a square, then add a block. Arrow keys move the selection.", CityLook.White);
            status.AccessibleRole = AccessibleRole.StatusBar;
            layout.Controls.Add(status, 0, 4);
            layout.SetColumnSpan(status, 2);
            Controls.Add(layout);
            RefreshPlot();
            ActiveControl = grid;
        }

        private static FlowLayoutPanel Row() { return new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty }; }

        internal static Label Line(string text, Color color)
        {
            return new Label { Text = text, Dock = DockStyle.Fill, Margin = Padding.Empty, ForeColor = color, TextAlign = ContentAlignment.MiddleLeft };
        }

        private static Label FieldLabel(string text)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(0, 6, 4, 0), ForeColor = CityLook.White, TextAlign = ContentAlignment.MiddleLeft };
        }

        internal static Plate Button(string title, int wide, Action run, bool primary)
        {
            Plate button = new Plate { Text = title, AccessibleName = title, Width = wide, Height = 30, Accent = primary ? CityLook.Cyan : CityLook.Rose, Solid = primary, Margin = new Padding(0, 1, 6, 6) };
            button.Click += delegate { run(); };
            return button;
        }

        private void Say(string text) { status.Text = text; }

        private static string MaterialTitle(int index) { return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Materials[index]); }

        private void MaterialChanged(int choice)
        {
            materialIndex = choice;
            material.Text = MaterialTitle(choice) + " ▾";
            material.AccessibleName = "Block material, " + MaterialTitle(choice);
            for (int i = 0; i < materials.Items.Count; i++) ((ToolStripMenuItem)materials.Items[i]).Checked = i == choice;
        }

        private void PickMaterial() { materials.Show(material, 0, material.Height); }

        private void Select(BlockPoint point)
        {
            if (!point.Fits(BlockBlueprint.Plot) || at.Equals(point)) return;
            at = point;
            if (floor.Value != at.Y) floor.Value = at.Y;
            RefreshPlot();
        }

        private void RefreshPlot()
        {
            List<BlockCell> ghost = staged == null ? null : staged.At(at, turn);
            refusal = staged == null ? null : plot.Refusal(staged, at, turn, ghost);
            BlockCell hit = plot.Get(at), wall = eyeSet ? plot.Obstruction(eye, at) : null;
            grid.UpdatePlot(plot, at, eyeSet ? (BlockPoint?)eye : null, wall, ghost, refusal != null);
            preview.SetCells(staged == null ? plot.Cells : staged.At(new BlockPoint(0, 0, 0), turn));
            previewTitle.Text = staged == null ? "Build preview" : "Blueprint preview";
            if (staged != null)
            {
                BlockPoint turned = staged.TurnedSize(turn);
                selected.Text = staged.Name + " · " + staged.Cells.Count + " blocks · " + turned.X + " × " + turned.Y + " × " + turned.Z + "\r\n" + (refusal ?? ("Ready at " + at));
            }
            else
            {
                string found = hit == null ? "Empty" : hit.Material.Replace('_', ' ');
                string sight = !eyeSet ? "Set a viewpoint to check sightlines." : wall == null ? "Clear sightline from " + eye + "." : "Blocked by " + wall.Material.Replace('_', ' ') + " at " + wall.At + ".";
                selected.Text = found + " at " + at + " · " + plot.Count + " blocks\r\n" + sight;
            }
            record.Text = plot.Recording ? "Stop recording" : "Record build";
            record.AccessibleName = record.Text;
            save.Enabled = plot.Count > 0;
            saveRecording.Enabled = !plot.Recording && plot.Recorded > 0;
            add.Enabled = staged == null && hit == null && plot.Count < BlockBlueprint.Most;
            remove.Enabled = staged == null && hit != null;
            turnButton.Enabled = staged != null;
            place.Enabled = staged != null && refusal == null;
            cancel.Enabled = staged != null;
            savePreview.Enabled = staged != null;
            interactive.Enabled = staged != null || plot.Count > 0;
        }

        private void Put()
        {
            if (!add.Enabled || !plot.Put(at, Materials[materialIndex])) return;
            dirty = true;
            RefreshPlot();
            Say(plot.Recording ? "Recording · " + plot.Recorded + " blocks" : "Block added.");
        }

        private void Remove()
        {
            if (!remove.Enabled || !plot.Remove(at)) return;
            dirty = true;
            RefreshPlot();
            Say(plot.Recording ? "Recording · " + plot.Recorded + " blocks" : "Block removed.");
        }

        private void SetEye()
        {
            eye = at;
            eyeSet = true;
            RefreshPlot();
            Say("Viewpoint set. Select another square to check what it can see.");
        }

        private void Record()
        {
            if (plot.Recording)
            {
                plot.Stop();
                Say(plot.Recorded == 0 ? "Recording ended without any blocks." : "Recorded " + plot.Recorded + " blocks. Name the blueprint, then save it.");
            }
            else
            {
                if (plot.Recorded > 0 && !recordingSaved && !Confirm("Start a new recording and replace the current recording?", "Record build")) return;
                plot.Start();
                recordingSaved = false;
                Say("Recording · Blocks you add from now on go into this blueprint.");
            }
            RefreshPlot();
        }

        private bool Confirm(string body, string title)
        {
            return MessageBox.Show(this, body, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private void Save(bool recorded)
        {
            BlockBlueprint blueprint;
            try { blueprint = plot.Capture(name.Text, recorded); }
            catch (FormatException error) { Say(error.Message); return; }
            if (SaveToFile(blueprint, recorded ? "Save recorded blueprint" : "Save plot as blueprint"))
            {
                if (!recorded || plot.MatchesRecording()) dirty = false;
                if (recorded) recordingSaved = true;
            }
        }

        private void SavePreview()
        {
            if (staged != null) SaveToFile(staged.Turn(turn), "Save blueprint preview", true);
        }

        private void MakeInteractive()
        {
            try
            {
                BlockBlueprint build = staged == null ? plot.Capture(name.Text, false) : staged.Turn(turn);
                using (SaveFileDialog file = new SaveFileDialog())
                {
                    file.Title = "Save an interactive blueprint to open in your browser";
                    file.FileName = SafeFileName(build.Name) + ".html";
                    file.Filter = "Offline interactive blueprint (*.html)|*.html";
                    file.DefaultExt = "html";
                    file.OverwritePrompt = false;
                    file.RestoreDirectory = true;
                    if (file.ShowDialog(this) != DialogResult.OK) return;
                    string path = BlockStudio.Target(file.FileName);
                    bool replace = File.Exists(path);
                    if (replace && !Confirm("Replace the existing page?", "Save interactive blueprint")) return;
                    BlockBlueprint.Write(path, replace, BlockStudio.Page(build));
                    Say("Saved. Open the HTML file in a browser to add moves and try them offline.");
                }
            }
            catch (FormatException error) { Say(error.Message); }
            catch (IOException) { Say("Couldn't save the page. Try a different folder on this PC."); }
            catch (UnauthorizedAccessException) { Say("Couldn't write to that folder."); }
            catch (ArgumentException) { Say("Choose a different filename."); }
        }

        private bool SaveToFile(BlockBlueprint blueprint, string title, bool localOnly = false)
        {
            using (SaveFileDialog file = new SaveFileDialog())
            {
                file.Title = title;
                file.FileName = SafeFileName(blueprint.Name);
                file.Filter = "Block placer blueprint (*.json)|*.json";
                file.DefaultExt = "json";
                file.OverwritePrompt = false;
                file.RestoreDirectory = true;
                if (file.ShowDialog(this) != DialogResult.OK) return false;
                try
                {
                    string path = localOnly ? PlacerEyes.LocalFile(file.FileName, true) : file.FileName;
                    bool replace = File.Exists(path);
                    if (replace && !Confirm("Replace the existing blueprint file?", "Save blueprint")) return false;
                    blueprint.Save(path, replace);
                    Say("Saved " + blueprint.Name + ".");
                    return true;
                }
                catch (FormatException error) { Say(error.Message); }
                catch (IOException) { Say("Couldn't save the blueprint. Check the folder, or choose a different filename."); }
                catch (UnauthorizedAccessException) { Say("Couldn't write to that folder."); }
                catch (ArgumentException) { Say("Choose a different filename."); }
            }
            return false;
        }

        private static string SafeFileName(string title)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) title = title.Replace(c, '_');
            title = title.Trim().TrimEnd('.');
            return title.Length == 0 ? "Blueprint" : title;
        }

        private void Import()
        {
            using (OpenFileDialog file = new OpenFileDialog())
            {
                file.Title = "Open blueprint";
                file.Filter = "Block placer blueprint (*.json)|*.json";
                file.RestoreDirectory = true;
                if (file.ShowDialog(this) != DialogResult.OK) return;
                try { Stage(BlockBlueprint.Read(file.FileName)); }
                catch (FormatException error) { Say(error.Message); }
                catch (IOException) { Say("Couldn't read the blueprint file."); }
                catch (UnauthorizedAccessException) { Say("Couldn't open that file."); }
            }
        }

        private void Stage(BlockBlueprint blueprint)
        {
            previewTicket++;
            staged = blueprint;
            turn = 0;
            RefreshPlot();
            Say("Blueprint opened. Choose a square, rotate if needed, then place it.");
            grid.Focus();
        }

        private async void Picture()
        {
            string path;
            using (OpenFileDialog file = new OpenFileDialog())
            {
                file.Title = "Choose a picture for the mosaic";
                file.Filter = "PNG and JPEG images (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg";
                file.RestoreDirectory = true;
                if (file.ShowDialog(this) != DialogResult.OK) return;
                path = file.FileName;
            }
            int ticket = ++previewTicket;
            picture.Enabled = false;
            Say("Making your mosaic…");
            try
            {
                BlockBlueprint ready = await Task.Run(delegate
                {
                    using (Bitmap source = PlacerEyes.Read(path, true)) return BlockMosaic.Make(source);
                });
                if (!IsDisposed && ticket == previewTicket) StagePicture(ready);
            }
            catch (FormatException error) { if (!IsDisposed && ticket == previewTicket) Say(error.Message); }
            catch (IOException) { if (!IsDisposed && ticket == previewTicket) Say("Couldn't read the picture file."); }
            catch (UnauthorizedAccessException) { if (!IsDisposed && ticket == previewTicket) Say("Couldn't open that picture file."); }
            catch (System.Runtime.InteropServices.ExternalException) { if (!IsDisposed && ticket == previewTicket) Say("Couldn't turn that picture into a mosaic."); }
            finally { if (!IsDisposed) picture.Enabled = true; }
        }

        private void StagePicture(BlockBlueprint blueprint)
        {
            if (beforePicture == null) beforePicture = new PreviewState { Blueprint = staged, At = at, Turn = turn };
            Stage(blueprint);
            Say("Mosaic ready. Choose a square to place it, or save the preview as a blueprint." + (beforePicture.Blueprint == null ? "" : " Cancel restores your previous preview."));
        }

        private void Rotate() { turn = (turn + 1) % 4; RefreshPlot(); }

        private void Place()
        {
            if (staged == null || refusal != null) return;
            string title = staged.Name;
            if (!Confirm("Place " + staged.Cells.Count + " blocks from this blueprint into the plot?", "Place blueprint")) return;
            string why = plot.Place(staged, at, turn);
            if (why != null) { Say(why); return; }
            dirty = true;
            EndPreview();
            Say("Placed " + title + ".");
        }

        private void Cancel()
        {
            bool restore = beforePicture != null && beforePicture.Blueprint != null;
            EndPreview();
            Say(restore ? "Previous blueprint preview restored." : "Blueprint preview closed.");
        }

        private void EndPreview()
        {
            previewTicket++;
            PreviewState previous = beforePicture;
            beforePicture = null;
            staged = previous == null ? null : previous.Blueprint;
            turn = previous == null ? 0 : previous.Turn;
            if (previous != null) Select(previous.At);
            RefreshPlot();
        }

        private void Inspect()
        {
            if (Brain.Off) { Say("Image inspection is paused while No AI is on."); return; }
            using (BlockVisionWindow window = new BlockVisionWindow()) window.ShowDialog(this);
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keys)
        {
            if (keys == Keys.Escape && !picture.Enabled) { previewTicket++; Say("Picture preview canceled."); return true; }
            if (keys == Keys.Escape && staged != null) { Cancel(); return true; }
            return base.ProcessCmdKey(ref message, keys);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && dirty && !Confirm("Close the plot and discard unsaved changes?", "Close block placer")) e.Cancel = true;
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && materials != null) materials.Dispose();
            base.Dispose(disposing);
        }

        internal void Sample()
        {
            plot.Put(new BlockPoint(2, 0, 1), "brick");
            plot.Put(new BlockPoint(2, 1, 1), "brick");
            plot.Put(new BlockPoint(3, 0, 1), "glass");
            Stage(plot.Capture("Glass wall", false));
            Rotate();
        }

        internal void SampleMosaic(BlockBlueprint mosaic)
        {
            Sample();
            Select(new BlockPoint(4, 1, 2));
            BlockBlueprint original = staged;
            BlockPoint originalAt = at;
            int originalTurn = turn, count = plot.Count;
            StagePicture(mosaic);
            Select(new BlockPoint(6, 0, 2));
            Rotate();
            Cancel();
            if (staged != original || !at.Equals(originalAt) || turn != originalTurn || plot.Count != count)
                throw new InvalidOperationException("Canceling a mosaic changed the underlying blueprint preview or plot.");
            StagePicture(mosaic);
        }
    }
}
