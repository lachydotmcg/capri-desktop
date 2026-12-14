using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private BlockPlacerWindow blockPlacer;

        internal BlockPlacerWindow BlockPlacer { get { return blockPlacer; } }

        internal void OpenBlockPlacer()
        {
            if (blockPlacer == null)
            {
                blockPlacer = new BlockPlacerWindow(FrameZoom);
                blockPlacer.Closed += delegate { blockPlacer = null; };
                blockPlacer.Show();
            }
            if (blockPlacer.WindowState == WindowState.Minimized) blockPlacer.WindowState = WindowState.Normal;
            blockPlacer.Activate();
        }

        private double FrameZoom { get { return FrameSize(Saved.MainframeSize) == 0 ? 1 : Saved.MainframeSize / 100.0; } }
    }

    internal static class BlockLook
    {
        internal static Color Of(System.Drawing.Color color) { return Color.FromArgb(color.A, color.R, color.G, color.B); }

        internal static Bitmap Picture(CapriDesktop.Gdi.Bitmap image)
        {
            using (MemoryStream png = new MemoryStream())
            {
                image.Save(png, CapriDesktop.Gdi.ImageFormat.Png);
                png.Position = 0;
                return new Bitmap(png);
            }
        }
    }

    internal sealed class BlockGrid : Control
    {
        private const int Shown = 16;
        private readonly Action<BlockPoint> select;
        private readonly Action add, remove, eye;
        private BlockPlot plot;
        private BlockPoint at;
        private BlockPoint? viewpoint, blocked;
        private readonly HashSet<BlockPoint> shadow = new HashSet<BlockPoint>();
        private bool overlap;
        private int left, top;

        internal BlockGrid(Action<BlockPoint> select, Action add, Action remove, Action eye)
        {
            this.select = select; this.add = add; this.remove = remove; this.eye = eye;
            Focusable = true;
            ClipToBounds = true;
        }

        internal string Description { get; private set; }

        internal void UpdatePlot(BlockPlot plot, BlockPoint point, BlockPoint? from, BlockCell wall, List<BlockCell> ghost, bool overlap)
        {
            this.plot = plot; at = point; viewpoint = from; blocked = wall == null ? (BlockPoint?)null : wall.At; this.overlap = overlap;
            if (at.X < left) left = at.X;
            if (at.X >= left + Shown) left = at.X - Shown + 1;
            if (at.Z < top) top = at.Z;
            if (at.Z >= top + Shown) top = at.Z - Shown + 1;
            shadow.Clear();
            if (ghost != null) foreach (BlockCell cell in ghost) if (cell.At.Y == at.Y) shadow.Add(cell.At);
            BlockCell hit = plot.Get(at);
            Description = "Selected " + at + ", " + (hit == null ? "empty" : hit.Material.Replace('_', ' ')) + ". Use arrows to move, Page Up and Page Down for layers, Enter to add, Delete to remove, and V to set the viewpoint.";
            Avalonia.Automation.AutomationProperties.SetHelpText(this, Description);
            InvalidateVisual();
        }

        private Rect Area()
        {
            double wide = Math.Max(1, Math.Min(Bounds.Width - 42, Bounds.Height - 36));
            return new Rect((Bounds.Width - wide) / 2 + 9, (Bounds.Height - wide) / 2 + 8, wide, wide);
        }

        private Rect Tile(Rect area, double step, BlockPoint point) { return new Rect(area.X + (point.X - left) * step, area.Y + (point.Z - top) * step, step, step); }

        public override void Render(DrawingContext context)
        {
            context.DrawRectangle(MainframeTheme.Field, null, new Rect(Bounds.Size));
            if (plot == null) return;
            Rect area = Area();
            double step = area.Width / Shown;
            Pen rule = new Pen(MainframeTheme.Rule, 1);
            IBrush ghost = new SolidColorBrush(((ISolidColorBrush)(overlap ? MainframeTheme.Hot : MainframeTheme.Cyan)).Color, 112 / 255.0);
            for (int z = top; z < top + Shown; z++)
                for (int x = left; x < left + Shown; x++)
                {
                    BlockPoint point = new BlockPoint(x, at.Y, z);
                    Rect box = Tile(area, step, point);
                    BlockCell cell = plot.Get(point);
                    if (cell != null) context.DrawRectangle(new SolidColorBrush(BlockLook.Of(BlockPreview.ColorOf(cell.Material))), null, box);
                    if (shadow.Contains(point)) context.DrawRectangle(ghost, null, box);
                    context.DrawRectangle(null, rule, box);
                }
            for (int i = 0; i < Shown; i += 4)
            {
                context.DrawText(MainframeTheme.Words((left + i).ToString(CultureInfo.InvariantCulture), MainframeTheme.Size, false, MainframeTheme.White), new Point(area.X + i * step, area.Y - 18));
                context.DrawText(MainframeTheme.Words((top + i).ToString(CultureInfo.InvariantCulture), MainframeTheme.Size, false, MainframeTheme.White), new Point(area.X - 25, area.Y + i * step));
            }
            if (viewpoint.HasValue)
            {
                Rect source = Tile(area, step, viewpoint.Value), target = Tile(area, step, at);
                using (context.PushClip(area))
                {
                    context.DrawLine(new Pen(blocked.HasValue ? MainframeTheme.Hot : MainframeTheme.Cyan, 2) { DashStyle = DashStyle.Dash }, source.Center, target.Center);
                    context.DrawEllipse(MainframeTheme.Cyan, null, source.Center, step * .26, step * .26);
                    if (blocked.HasValue) context.DrawEllipse(MainframeTheme.Hot, null, Tile(area, step, blocked.Value).Center, step * .26, step * .26);
                }
            }
            Rect selected = Tile(area, step, at);
            context.DrawRectangle(null, new Pen(MainframeTheme.Cyan, 2), selected.Deflate(1));
            if (IsFocused) context.DrawRectangle(null, new Pen(MainframeTheme.White, 1) { DashStyle = DashStyle.Dot }, new Rect(2, 2, Bounds.Width - 4, Bounds.Height - 4));
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            Focus();
            Rect area = Area();
            Point at = e.GetPosition(this);
            if (!area.Contains(at)) return;
            int x = left + (int)((at.X - area.X) / (area.Width / Shown)), z = top + (int)((at.Y - area.Y) / (area.Height / Shown));
            Program.Guard(delegate { select(new BlockPoint(x, this.at.Y, z)); });
            e.Handled = true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyModifiers != KeyModifiers.None) return;
            Action step;
            switch (e.Key)
            {
                case Key.Up: step = delegate { select(at.Plus(new BlockPoint(0, 0, -1))); }; break;
                case Key.Down: step = delegate { select(at.Plus(new BlockPoint(0, 0, 1))); }; break;
                case Key.Left: step = delegate { select(at.Plus(new BlockPoint(-1, 0, 0))); }; break;
                case Key.Right: step = delegate { select(at.Plus(new BlockPoint(1, 0, 0))); }; break;
                case Key.PageUp: step = delegate { select(at.Plus(new BlockPoint(0, 1, 0))); }; break;
                case Key.PageDown: step = delegate { select(at.Plus(new BlockPoint(0, -1, 0))); }; break;
                case Key.Enter: step = add; break;
                case Key.Delete: step = remove; break;
                case Key.V: step = eye; break;
                default: return;
            }
            Program.Guard(step);
            e.Handled = true;
        }

        protected override void OnGotFocus(GotFocusEventArgs e) { base.OnGotFocus(e); InvalidateVisual(); }
        protected override void OnLostFocus(Avalonia.Interactivity.RoutedEventArgs e) { base.OnLostFocus(e); InvalidateVisual(); }
    }

    internal sealed class BlockPreview : Control
    {
        private static readonly Dictionary<string, System.Drawing.Color> Colors = new Dictionary<string, System.Drawing.Color>(StringComparer.Ordinal)
        {
            { "stone", System.Drawing.Color.FromArgb(152, 156, 171) }, { "planks", System.Drawing.Color.FromArgb(196, 138, 80) }, { "brick", System.Drawing.Color.FromArgb(171, 81, 68) },
            { "glass", System.Drawing.Color.FromArgb(143, 219, 235) }, { "grass", System.Drawing.Color.FromArgb(120, 151, 74) }, { "dirt", System.Drawing.Color.FromArgb(134, 93, 65) },
            { "sand", System.Drawing.Color.FromArgb(214, 186, 129) }, { "snow", System.Drawing.Color.FromArgb(229, 239, 243) }, { "water", System.Drawing.Color.FromArgb(61, 154, 190) },
            { "log", System.Drawing.Color.FromArgb(122, 83, 50) }, { "leaves", System.Drawing.Color.FromArgb(75, 130, 61) }
        };
        private static readonly BlockPoint Across = new BlockPoint(1, 0, 0), Up = new BlockPoint(0, 1, 0), Front = new BlockPoint(0, 0, 1);
        private readonly List<BlockCell> cells = new List<BlockCell>();
        private readonly HashSet<BlockPoint> occupied = new HashSet<BlockPoint>();
        private Rect range;

        internal int Count { get { return cells.Count; } }

        internal void SetCells(IEnumerable<BlockCell> source)
        {
            cells.Clear(); occupied.Clear();
            cells.AddRange(source);
            double minX = double.PositiveInfinity, minY = minX, maxX = double.NegativeInfinity, maxY = maxX;
            foreach (BlockCell cell in cells)
            {
                occupied.Add(cell.At);
                Point p = Project(cell.At);
                minX = Math.Min(p.X - 1, minX); maxX = Math.Max(p.X + 1, maxX);
                minY = Math.Min(p.Y - 1, minY); maxY = Math.Max(p.Y + 1, maxY);
            }
            cells.Sort(delegate(BlockCell a, BlockCell b) { return Depth(a.At).CompareTo(Depth(b.At)); });
            range = cells.Count == 0 ? new Rect() : new Rect(new Point(minX, minY), new Point(maxX, maxY));
            InvalidateVisual();
        }

        private static int Depth(BlockPoint point) { return point.X + point.Y + point.Z; }
        private static Point Project(BlockPoint point) { return new Point(point.X - point.Z, (point.X + point.Z) * .52 - point.Y); }
        internal static System.Drawing.Color ColorOf(string name) { System.Drawing.Color color; return Colors.TryGetValue(name, out color) ? color : System.Drawing.Color.FromArgb(139, 129, 152); }

        public override void Render(DrawingContext context)
        {
            context.DrawRectangle(MainframeTheme.Field, null, new Rect(Bounds.Size));
            if (cells.Count == 0)
            {
                MainframeTheme.Write(context, "No blocks yet", new Rect(Bounds.Size), MainframeTheme.Faint, MainframeTheme.Size, false, TextAlignment.Center);
                return;
            }
            double scale = Math.Min(55, Math.Max(1, Math.Min((Bounds.Width - 20) / range.Width, (Bounds.Height - 20) / range.Height)));
            Point shift = new Point((Bounds.Width - range.Width * scale) / 2 - range.Left * scale, (Bounds.Height - range.Height * scale) / 2 - range.Top * scale);
            Pen edge = scale > 7 ? new Pen(MainframeTheme.Field, 0.8) : null;
            foreach (BlockCell cell in cells)
            {
                Color color = BlockLook.Of(ColorOf(cell.Material));
                BlockPoint p = cell.At;
                if (!occupied.Contains(p.Plus(Across))) Face(context, edge, Shade(color, .64), p.Plus(Across), Front, Up, scale, shift);
                if (!occupied.Contains(p.Plus(Front))) Face(context, edge, Shade(color, .8), p.Plus(Front), Across, Up, scale, shift);
                if (!occupied.Contains(p.Plus(Up))) Face(context, edge, color, p.Plus(Up), Across, Front, scale, shift);
            }
        }

        private static Color Shade(Color color, double amount) { return Color.FromRgb((byte)(color.R * amount), (byte)(color.G * amount), (byte)(color.B * amount)); }

        private static void Face(DrawingContext context, Pen edge, Color color, BlockPoint p, BlockPoint across, BlockPoint down, double scale, Point shift)
        {
            Point[] face = { Project(p), Project(p.Plus(across)), Project(p.Plus(across).Plus(down)), Project(p.Plus(down)) };
            StreamGeometry shape = new StreamGeometry();
            using (StreamGeometryContext draw = shape.Open())
            {
                draw.BeginFigure(new Point(face[0].X * scale + shift.X, face[0].Y * scale + shift.Y), true);
                for (int i = 1; i < face.Length; i++) draw.LineTo(new Point(face[i].X * scale + shift.X, face[i].Y * scale + shift.Y));
                draw.EndFigure(true);
            }
            context.DrawGeometry(new SolidColorBrush(color), edge, shape);
        }
    }

    internal sealed class BlockPlacerWindow : MainframeWindow
    {
        internal const int Wide = 940, Tall = 670;
        internal static readonly string[] Materials = { "stone", "planks", "brick", "glass", "grass", "dirt", "sand", "snow", "water", "log", "leaves" };
        private readonly BlockPlot plot = new BlockPlot();
        private readonly BlockGrid grid;
        private readonly BlockPreview preview;
        private readonly NeonCaption status, selected, previewTitle, floorShown;
        private readonly NeonEntry name;
        private readonly NeonButton material, record, save, saveRecording, savePreview, picture, turnButton, place, cancel, add, remove, interactive;
        private readonly ContextMenu materials;
        private BlockBlueprint staged;
        private BlockPoint at, eye;
        private bool eyeSet, dirty, recordingSaved, closing;
        private int turn, materialIndex;
        private int previewTicket;
        private PreviewState beforePicture;
        private string refusal, asked;

        private sealed class PreviewState
        {
            internal BlockBlueprint Blueprint;
            internal BlockPoint At;
            internal int Turn;
        }

        internal BlockPlacerWindow(double zoom = 1) : base("Block placer")
        {
            Steered = true;
            FitsScreen = true;
            ShowInTaskbar = false;
            Label("BLOCK PLACER", 18, 14, 400, 30, MainframeTheme.Rose, 20, true).Display = true;
            interactive = Button("Make interactive…", Wide - 220, 18, 160, 26, MakeInteractive);
            Avalonia.Automation.AutomationProperties.SetHelpText(interactive, "Save the current preview or plot as an offline page. Give it actions to play when opened or tapped.");
            Button("", Wide - 50, 20, 26, 22, Close, "Close").Glyph = 2;
            Label("Layer", 18, 62, 40, 22, MainframeTheme.White);
            Button("−", 60, 58, 26, 28, delegate { Select(new BlockPoint(at.X, at.Y - 1, at.Z)); }, "Layer down");
            floorShown = Label("0", 88, 62, 30, 22, MainframeTheme.White, MainframeTheme.Size, true);
            floorShown.Align = TextAlignment.Center;
            Button("+", 120, 58, 26, 28, delegate { Select(new BlockPoint(at.X, at.Y + 1, at.Z)); }, "Layer up");
            material = Button("Stone ▾", 156, 58, 112, 28, PickMaterial);
            materials = new ContextMenu { Background = MainframeTheme.Ground, Foreground = MainframeTheme.White, BorderBrush = MainframeTheme.Brim, BorderThickness = new Thickness(1), FontFamily = MainframeTheme.Text, FontSize = MainframeTheme.Size };
            MainframeTheme.ConfigureMenu(materials);
            for (int i = 0; i < Materials.Length; i++)
            {
                int index = i;
                MenuItem item = new MenuItem { Header = MaterialTitle(i), ToggleType = MenuItemToggleType.Radio };
                item.Click += delegate { Program.Guard(delegate { MaterialChanged(index); }); };
                materials.Items.Add(item);
            }
            add = Button("Add", 276, 58, 58, 28, Put);
            add.Accent = MainframeTheme.Cyan;
            add.Loud = true;
            remove = Button("Remove", 340, 58, 78, 28, Remove);
            Button("Set viewpoint", 424, 58, 106, 28, SetEye);
            picture = Button("Picture to blueprint…", 536, 58, 160, 28, Picture);
            grid = Put(Page, new BlockGrid(Select, Put, Remove, SetEye), 18, 98, 510, 420, "Build grid");
            previewTitle = Label("Build preview", 546, 98, 376, 22, MainframeTheme.Cyan);
            preview = Put(Page, new BlockPreview(), 546, 124, 376, 330, "Isometric block preview");
            selected = Label("", 546, 460, 376, 58, MainframeTheme.White);
            selected.Wrap = selected.Top = true;
            record = Button("Record build", 18, 530, 108, 30, Record);
            Label("Name", 134, 536, 40, 20, MainframeTheme.White);
            name = Put(Page, new NeonEntry("Blueprint name"), 176, 532, 180, 26, "Blueprint name");
            name.Box.MaxLength = 96;
            name.Box.Text = "My build";
            saveRecording = Button("Save recording…", 364, 530, 129, 30, delegate { Save(true); });
            save = Button("Save plot…", 499, 530, 96, 30, delegate { Save(false); });
            Button("Open blueprint…", 18, 568, 125, 30, Import);
            savePreview = Button("Save preview…", 149, 568, 110, 30, SavePreview);
            turnButton = Button("Rotate", 265, 568, 68, 30, Rotate);
            place = Button("Place", 339, 568, 63, 30, Place);
            place.Accent = MainframeTheme.Cyan;
            place.Loud = true;
            cancel = Button("Cancel preview", 408, 568, 116, 30, Cancel);
            Button("Inspect image…", 530, 568, 120, 30, Inspect);
            status = Label("Select a square, then add a block. Arrow keys move the selection.", 18, 612, 904, 40, MainframeTheme.White);
            status.Wrap = status.Top = true;
            MaterialChanged(0);
            RefreshPlot();
            Closing += (_, e) =>
            {
                if (closing || !dirty || Program.Smoke != null) return;
                e.Cancel = true;
                closing = true;
                Say("Close again to discard unsaved changes.");
            };
            Opened += delegate { Fit(Wide, Tall, zoom); grid.Focus(); };
            Fit(Wide, Tall, zoom);
        }

        private NeonCaption Label(string text, int x, int y, int width, int height, IBrush brush, double size = MainframeTheme.Size, bool bold = false)
        {
            return Put(Page, new NeonCaption { Text = text, Ink = brush, Size = size, Bold = bold }, x, y, width, height);
        }

        private NeonButton Button(string text, int x, int y, int width, int height, Action action, string label = null)
        {
            NeonButton button = Put(Page, new NeonButton { Text = text }, x, y, width, height, label ?? text);
            button.Click += delegate { Program.Guard(action); };
            return button;
        }

        protected override bool PageKey(Key key)
        {
            if (key != Key.Escape) return false;
            if (!picture.IsEnabled) { previewTicket++; Say("Picture preview canceled."); return true; }
            if (staged != null) { Cancel(); return true; }
            return false;
        }

        private void Say(string text) { status.Text = text; status.InvalidateVisual(); }

        private bool Confirm(string what)
        {
            if (asked == what) { asked = null; return true; }
            asked = what;
            Say(what + " Press again to go ahead.");
            return false;
        }

        internal string Said { get { return status.Text; } }
        internal string Detail { get { return selected.Text; } }
        internal BlockPlot Plot { get { return plot; } }
        internal BlockBlueprint Staged { get { return staged; } }
        internal int PreviewCount { get { return preview.Count; } }

        private static string MaterialTitle(int index) { return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Materials[index]); }

        private void MaterialChanged(int choice)
        {
            materialIndex = choice;
            material.Text = MaterialTitle(choice) + " ▾";
            Avalonia.Automation.AutomationProperties.SetName(material, "Block material, " + MaterialTitle(choice));
            for (int i = 0; i < materials.Items.Count; i++) ((MenuItem)materials.Items[i]).IsChecked = i == choice;
        }

        internal void UseMaterial(string name) { int at = Array.IndexOf(Materials, name); if (at >= 0) MaterialChanged(at); }

        private void PickMaterial() { materials.Open(material); }

        internal void Select(BlockPoint point)
        {
            if (!point.Fits(BlockBlueprint.Plot) || at.Equals(point)) return;
            at = point;
            asked = null;
            RefreshPlot();
        }

        private void RefreshPlot()
        {
            List<BlockCell> ghost = staged == null ? null : staged.At(at, turn);
            refusal = staged == null ? null : plot.Refusal(staged, at, turn, ghost);
            BlockCell hit = plot.Get(at), wall = eyeSet ? plot.Obstruction(eye, at) : null;
            grid.UpdatePlot(plot, at, eyeSet ? (BlockPoint?)eye : null, wall, ghost, refusal != null);
            preview.SetCells(staged == null ? plot.Cells : staged.At(new BlockPoint(0, 0, 0), turn));
            floorShown.Text = at.Y.ToString(CultureInfo.InvariantCulture);
            floorShown.InvalidateVisual();
            previewTitle.Text = staged == null ? "Build preview" : "Blueprint preview";
            previewTitle.InvalidateVisual();
            if (staged != null)
            {
                BlockPoint turned = staged.TurnedSize(turn);
                selected.Text = staged.Name + " · " + staged.Cells.Count + " blocks · " + turned.X + " × " + turned.Y + " × " + turned.Z + "\n" + (refusal ?? ("Ready at " + at));
            }
            else
            {
                string found = hit == null ? "Empty" : hit.Material.Replace('_', ' ');
                string sight = !eyeSet ? "Set a viewpoint to check sightlines." : wall == null ? "Clear sightline from " + eye + "." : "Blocked by " + wall.Material.Replace('_', ' ') + " at " + wall.At + ".";
                selected.Text = found + " at " + at + " · " + plot.Count + " blocks\n" + sight;
            }
            selected.InvalidateVisual();
            record.Text = plot.Recording ? "Stop recording" : "Record build";
            save.IsEnabled = plot.Count > 0;
            saveRecording.IsEnabled = !plot.Recording && plot.Recorded > 0;
            add.IsEnabled = staged == null && hit == null && plot.Count < BlockBlueprint.Most;
            remove.IsEnabled = staged == null && hit != null;
            turnButton.IsEnabled = staged != null;
            place.IsEnabled = staged != null && refusal == null;
            cancel.IsEnabled = staged != null;
            savePreview.IsEnabled = staged != null;
            interactive.IsEnabled = staged != null || plot.Count > 0;
        }

        internal void Put()
        {
            if (!add.IsEnabled || !plot.Put(at, Materials[materialIndex])) return;
            dirty = true;
            closing = false;
            RefreshPlot();
            Say(plot.Recording ? "Recording · " + plot.Recorded + " blocks" : "Block added.");
        }

        internal void Remove()
        {
            if (!remove.IsEnabled || !plot.Remove(at)) return;
            dirty = true;
            closing = false;
            RefreshPlot();
            Say(plot.Recording ? "Recording · " + plot.Recorded + " blocks" : "Block removed.");
        }

        internal void SetEye()
        {
            eye = at;
            eyeSet = true;
            RefreshPlot();
            Say("Viewpoint set. Select another square to check what it can see.");
        }

        internal void Record()
        {
            if (plot.Recording)
            {
                plot.Stop();
                Say(plot.Recorded == 0 ? "Recording ended without any blocks." : "Recorded " + plot.Recorded + " blocks. Name the blueprint, then save it.");
            }
            else
            {
                if (plot.Recorded > 0 && !recordingSaved && !Confirm("Start a new recording and replace the current recording?")) return;
                plot.Start();
                recordingSaved = false;
                Say("Recording · Blocks you add from now on go into this blueprint.");
            }
            RefreshPlot();
        }

        private async Task<string> SavePath(string title, string suggested, string kind, string pattern)
        {
            if (!StorageProvider.CanSave) { Say("Couldn't open the save picker."); return null; }
            try
            {
                IStorageFile file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = title, SuggestedFileName = suggested, DefaultExtension = pattern.TrimStart('*', '.'), ShowOverwritePrompt = false,
                    FileTypeChoices = new[] { new FilePickerFileType(kind) { Patterns = new[] { pattern } } }
                });
                if (file == null) return null;
                string path = file.TryGetLocalPath();
                file.Dispose();
                if (path == null) Say("Choose a folder on this PC.");
                return path;
            }
            catch (Exception) { Say("Couldn't open the save picker."); return null; }
        }

        private async Task<string> OpenPath(string title, string kind, string[] patterns)
        {
            if (!StorageProvider.CanOpen) { Say("Couldn't open the file picker."); return null; }
            try
            {
                IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = title, AllowMultiple = false,
                    FileTypeFilter = new[] { new FilePickerFileType(kind) { Patterns = patterns } }
                });
                string path = files.Count == 0 ? null : files[0].TryGetLocalPath();
                foreach (IStorageFile file in files) file.Dispose();
                return path;
            }
            catch (Exception) { Say("Couldn't open the file picker."); return null; }
        }

        private async void Save(bool recorded)
        {
            BlockBlueprint blueprint;
            try { blueprint = plot.Capture(name.Box.Text ?? "", recorded); }
            catch (FormatException error) { Say(error.Message); return; }
            string path = await SavePath(recorded ? "Save recorded blueprint" : "Save plot as blueprint", SafeFileName(blueprint.Name) + ".json", "Block placer blueprint", "*.json");
            if (path != null) Program.Guard(delegate { SaveBlueprint(blueprint, path, recorded, false); });
        }

        internal bool SaveBlueprint(BlockBlueprint blueprint, string path, bool recorded, bool localOnly)
        {
            try
            {
                if (localOnly) path = PlacerEyes.LocalFile(path, true);
                bool replace = File.Exists(path);
                if (replace && !Confirm("Replace the existing blueprint file?")) return false;
                blueprint.Save(path, replace);
                Say("Saved " + blueprint.Name + ".");
                if (!recorded || plot.MatchesRecording()) dirty = false;
                if (recorded) recordingSaved = true;
                return true;
            }
            catch (FormatException error) { Say(error.Message); }
            catch (IOException) { Say("Couldn't save the blueprint. Check the folder, or choose a different filename."); }
            catch (UnauthorizedAccessException) { Say("Couldn't write to that folder."); }
            catch (ArgumentException) { Say("Choose a different filename."); }
            return false;
        }

        private async void SavePreview()
        {
            if (staged == null) return;
            BlockBlueprint turned = staged.Turn(turn);
            string path = await SavePath("Save blueprint preview", SafeFileName(turned.Name) + ".json", "Block placer blueprint", "*.json");
            if (path != null) Program.Guard(delegate { SaveBlueprint(turned, path, false, true); });
        }

        private async void MakeInteractive()
        {
            BlockBlueprint build;
            try { build = staged == null ? plot.Capture(name.Box.Text ?? "", false) : staged.Turn(turn); }
            catch (FormatException error) { Say(error.Message); return; }
            string path = await SavePath("Save an interactive blueprint to open in your browser", SafeFileName(build.Name) + ".html", "Offline interactive blueprint", "*.html");
            if (path != null) Program.Guard(delegate { SavePage(build, path); });
        }

        internal bool SavePage(BlockBlueprint build, string file)
        {
            try
            {
                string path = BlockStudio.Target(file);
                bool replace = File.Exists(path);
                if (replace && !Confirm("Replace the existing page?")) return false;
                BlockBlueprint.Write(path, replace, BlockStudio.Page(build));
                Say("Saved. Open the HTML file in a browser to add moves and try them offline.");
                return true;
            }
            catch (FormatException error) { Say(error.Message); }
            catch (IOException) { Say("Couldn't save the page. Try a different folder on this PC."); }
            catch (UnauthorizedAccessException) { Say("Couldn't write to that folder."); }
            catch (ArgumentException) { Say("Choose a different filename."); }
            return false;
        }

        private static string SafeFileName(string title)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) title = title.Replace(c, '_');
            title = title.Trim().TrimEnd('.');
            return title.Length == 0 ? "Blueprint" : title;
        }

        private async void Import()
        {
            string path = await OpenPath("Open blueprint", "Block placer blueprint", new[] { "*.json" });
            if (path == null) return;
            Program.Guard(delegate
            {
                try { Stage(BlockBlueprint.Read(path)); }
                catch (FormatException error) { Say(error.Message); }
                catch (IOException) { Say("Couldn't read the blueprint file."); }
                catch (UnauthorizedAccessException) { Say("Couldn't open that file."); }
            });
        }

        internal void Stage(BlockBlueprint blueprint)
        {
            previewTicket++;
            staged = blueprint;
            turn = 0;
            asked = null;
            RefreshPlot();
            Say("Blueprint opened. Choose a square, rotate if needed, then place it.");
            grid.Focus();
        }

        private async void Picture()
        {
            string path = await OpenPath("Choose a picture for the mosaic", "PNG and JPEG images", new[] { "*.png", "*.jpg", "*.jpeg" });
            if (path != null) await MakeMosaic(path);
        }

        internal async Task MakeMosaic(string path)
        {
            int ticket = ++previewTicket;
            picture.IsEnabled = false;
            Say("Making your mosaic…");
            try
            {
                BlockBlueprint ready = await Task.Run(delegate
                {
                    using (CapriDesktop.Gdi.Bitmap source = PlacerEyes.Read(path, true)) return BlockMosaic.Make(source);
                });
                if (IsVisible && ticket == previewTicket) StagePicture(ready);
            }
            catch (FormatException error) { if (ticket == previewTicket) Say(error.Message); }
            catch (IOException) { if (ticket == previewTicket) Say("Couldn't read the picture file."); }
            catch (UnauthorizedAccessException) { if (ticket == previewTicket) Say("Couldn't open that picture file."); }
            finally { picture.IsEnabled = true; }
        }

        internal void StagePicture(BlockBlueprint blueprint)
        {
            if (beforePicture == null) beforePicture = new PreviewState { Blueprint = staged, At = at, Turn = turn };
            Stage(blueprint);
            Say("Mosaic ready. Choose a square to place it, or save the preview as a blueprint." + (beforePicture.Blueprint == null ? "" : " Cancel restores your previous preview."));
        }

        internal void Rotate() { turn = (turn + 1) % 4; asked = null; RefreshPlot(); }

        internal void Place()
        {
            if (staged == null || refusal != null) return;
            string title = staged.Name;
            if (!Confirm("Place " + staged.Cells.Count + " blocks from this blueprint into the plot?")) return;
            string why = plot.Place(staged, at, turn);
            if (why != null) { Say(why); return; }
            dirty = true;
            EndPreview();
            Say("Placed " + title + ".");
        }

        internal void Cancel()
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
            new BlockVisionWindow().Show(this);
        }
    }

    internal sealed class VisionPreview : Control
    {
        internal BlockVision Read;
        internal Bitmap Shown;
        internal int Highlight = -1;

        public override void Render(DrawingContext context)
        {
            context.DrawRectangle(MainframeTheme.Field, null, new Rect(Bounds.Size));
            if (Read == null || Shown == null)
            {
                MainframeTheme.Write(context, "No image selected", new Rect(Bounds.Size), MainframeTheme.Faint, MainframeTheme.Size, false, TextAlignment.Center);
                return;
            }
            double scale = Math.Min(Bounds.Width / Read.Image.Width, Bounds.Height / Read.Image.Height);
            double w = Read.Image.Width * scale, h = Read.Image.Height * scale;
            Rect area = new Rect((Bounds.Width - w) / 2, (Bounds.Height - h) / 2, w, h);
            context.DrawImage(Shown, area);
            Pen objectLine = new Pen(MainframeTheme.Cyan, 2), wordLine = new Pen(Brushes.Gold, 2), selected = new Pen(Brushes.White, 3);
            for (int i = 0; i < Read.Boxes.Count; i++)
            {
                VisionBox item = Read.Boxes[i];
                System.Drawing.RectangleF box = item.Bounds;
                context.DrawRectangle(null, i == Highlight ? selected : item.Word ? wordLine : objectLine, new Rect(area.X + box.X * scale, area.Y + box.Y * scale, box.Width * scale, box.Height * scale));
            }
        }
    }

    internal sealed class BlockVisionWindow : MainframeWindow
    {
        internal const int Wide = 780, Tall = 540;
        private readonly NeonCaption status;
        private readonly NeonButton open, clear, draft;
        private readonly ListBox found;
        private readonly VisionPreview preview;
        private readonly DispatcherTimer permission;
        private readonly Func<bool> screenAllowed;
        private CapriDesktop.Gdi.Bitmap firstFrame;
        private CancellationTokenSource active;
        private bool fromWindow;
        private BlockVision result;
        internal string DraftRequested { get; private set; }

        internal BlockVisionWindow(bool useInChat = false, CapriDesktop.Gdi.Bitmap frame = null, Func<bool> screenAllowed = null) : base(frame == null ? "Inspect image" : "Inspect window")
        {
            firstFrame = frame;
            this.screenAllowed = screenAllowed;
            Steered = true;
            FitsScreen = true;
            ShowInTaskbar = false;
            Put(Page, new NeonCaption { Text = (frame == null ? "INSPECT IMAGE" : "INSPECT WINDOW"), Ink = MainframeTheme.Rose, Size = 20, Bold = true, Display = true }, 16, 12, 400, 30);
            Key("", Wide - 50, 16, 26, 22, Close).Glyph = 2;
            open = Key("Open image…", 16, 52, 110, 28, Open);
            open.Accent = MainframeTheme.Cyan;
            open.Loud = true;
            clear = Key("Clear", 132, 52, 64, 28, delegate { Clear(); });
            Key("Model notices", 202, 52, 113, 28, Notices);
            draft = Key("Use guesses in chat", 321, 52, 148, 28, UseDraft);
            draft.IsVisible = useInChat;
            clear.IsEnabled = draft.IsEnabled = false;
            preview = Put(Page, new VisionPreview(), 16, 90, 534, 380, "Selected image with detection outlines");
            found = Put(Page, new ListBox { Background = MainframeTheme.Field, Foreground = MainframeTheme.White, FontFamily = MainframeTheme.Text, FontSize = MainframeTheme.Size }, 560, 90, 204, 380, "Detected objects and words");
            found.SelectionChanged += delegate { preview.Highlight = found.SelectedIndex; preview.InvalidateVisual(); };
            status = Put(Page, new NeonCaption { Text = frame == null ? "Open a PNG or JPEG to find objects and text on this PC." : "Capri checks the visible part of the foreground window once.", Ink = MainframeTheme.White, Wrap = true, Top = true }, 16, 480, 748, 44);
            if (frame != null)
            {
                permission = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
                permission.Tick += delegate { if (fromWindow && !CanUseScreen()) { Clear(); Say("Screen inspection ended when access changed."); } };
                Opened += StartWindowCheck;
            }
            Closed += delegate
            {
                if (active != null) active.Cancel();
                if (permission != null) permission.Stop();
                if (result != null) { result.Dispose(); result = null; }
                if (preview.Shown != null) { preview.Shown.Dispose(); preview.Shown = null; }
                if (firstFrame != null) { firstFrame.Dispose(); firstFrame = null; }
            };
            double zoom = 1;
            Opened += delegate { Fit(Wide, Tall, zoom); open.Focus(); };
            Fit(Wide, Tall, zoom);
        }

        private NeonButton Key(string text, int x, int y, int width, int height, Action action)
        {
            NeonButton button = Put(Page, new NeonButton { Text = text }, x, y, width, height, text);
            button.Click += delegate { Program.Guard(action); };
            return button;
        }

        private void Say(string text) { status.Text = text; status.InvalidateVisual(); }

        internal string Said { get { return status.Text; } }
        internal BlockVision Result { get { return result; } }

        protected override bool PageKey(Avalonia.Input.Key key)
        {
            if (key != Avalonia.Input.Key.Escape) return false;
            if (active != null && !active.IsCancellationRequested) Clear(); else Close();
            return true;
        }

        private async void Open()
        {
            if (Brain.Off) { Say("Image inspection is paused while No AI is on."); return; }
            if (!StorageProvider.CanOpen) { Say("Couldn't open the file picker."); return; }
            string path;
            try
            {
                IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = "Choose an image to inspect on this PC", AllowMultiple = false,
                    FileTypeFilter = new[] { new FilePickerFileType("PNG and JPEG images") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg" } } }
                });
                path = files.Count == 0 ? null : files[0].TryGetLocalPath();
                foreach (IStorageFile file in files) file.Dispose();
            }
            catch (Exception) { Say("Couldn't open the file picker."); return; }
            if (path == null || Brain.Off) return;
            await CheckFile(path);
        }

        internal Task CheckFile(string path) { return Check(delegate(Func<bool> current) { return PlacerEyes.CheckFile(path, current); }, false); }

        private async void StartWindowCheck(object sender, EventArgs e)
        {
            CapriDesktop.Gdi.Bitmap frame = firstFrame;
            firstFrame = null;
            if (frame == null) return;
            using (frame) await Check(delegate(Func<bool> current) { return PlacerEyes.CheckWindow(frame, current); }, true);
        }

        private bool CanUseScreen() { return screenAllowed != null && screenAllowed() && !Brain.Off; }

        private async Task Check(Func<Func<bool>, BlockVision> scan, bool window)
        {
            Clear();
            fromWindow = window;
            if (window && permission != null) permission.Start();
            CancellationTokenSource check = new CancellationTokenSource();
            CancellationToken ticket = check.Token;
            active = check;
            Func<bool> current = delegate { return !ticket.IsCancellationRequested && !Brain.Off && (!window || CanUseScreen()); };
            open.IsEnabled = false;
            clear.Text = "Cancel";
            clear.IsEnabled = true;
            Say(window ? "Checking the foreground window once…" : "Looking for objects and text…");
            try
            {
                BlockVision read = await Task.Run(delegate { return scan(current); });
                if (!IsVisible || !current())
                {
                    read.Dispose();
                    return;
                }
                Present(read);
            }
            catch (OperationCanceledException) { if (!ticket.IsCancellationRequested) Say("Inspection ended when access changed."); }
            catch (FormatException error) { Say(error.Message); }
            catch (IOException) { Say("Couldn't read the image file."); }
            catch (UnauthorizedAccessException) { Say("Couldn't open that image file."); }
            catch (InvalidOperationException) { Say("The previous image is still being checked. Try again in a moment."); }
            finally
            {
                if (active == check) active = null;
                check.Dispose();
                open.IsEnabled = true;
                clear.Text = "Clear";
                clear.IsEnabled = result != null;
            }
        }

        internal void Present(BlockVision read)
        {
            if (read == null) { Say("Image inspection stopped when No AI was turned on."); return; }
            result = read;
            preview.Read = read;
            if (preview.Shown != null) preview.Shown.Dispose();
            preview.Shown = BlockLook.Picture(read.Image);
            List<string> rows = new List<string>();
            int words = 0, objects = 0;
            foreach (VisionBox item in read.Boxes)
            {
                if (item.Word) words++; else objects++;
                rows.Add(item.Word ? "Text · " + item.Label : item.Label + " · " + item.Score.ToString("P0", CultureInfo.InvariantCulture) + " score");
            }
            found.ItemsSource = rows;
            string objectStatus = read.ObjectsReady ? objects + (objects == 1 ? " object guess" : " object guesses") : "Object detection unavailable on this PC";
            string textStatus = read.TextReady ? words + (words == 1 ? " word" : " words") : "Text reading needs tesseract";
            Say(objectStatus + (fromWindow ? "" : " · " + textStatus) + ". Labels and scores can be wrong." + (draft.IsVisible ? " A chat draft contains the guesses only." : ""));
            clear.IsEnabled = true;
            if (draft.IsVisible) draft.IsEnabled = PlacerEyes.Draft(read) != null;
            preview.InvalidateVisual();
        }

        private void UseDraft()
        {
            if (Brain.Off || fromWindow && !CanUseScreen()) { Clear(); return; }
            DraftRequested = PlacerEyes.Draft(result);
            if (DraftRequested != null) Close();
        }

        private void Clear()
        {
            bool canceled = active != null && !active.IsCancellationRequested;
            if (canceled) active.Cancel();
            fromWindow = false;
            if (permission != null) permission.Stop();
            preview.Read = null;
            preview.Highlight = -1;
            found.ItemsSource = null;
            if (result != null) { result.Dispose(); result = null; }
            clear.IsEnabled = false;
            draft.IsEnabled = false;
            Say(canceled ? "Inspection canceled." : "Open a PNG or JPEG to find objects and text on this PC.");
            preview.InvalidateVisual();
        }

        private void Notices()
        {
            string credits = "Vision adapted from YunoTheAlien’s DesktopNeon.\n\n" + PlacerEyes.Notices().Replace("\r\n", "\n");
            Window notice = new Window { Title = "Vision model notices", Width = 650, Height = 460, Background = MainframeTheme.Ground, ShowInTaskbar = false };
            notice.Content = new TextBox { Text = credits, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Background = MainframeTheme.Field, Foreground = MainframeTheme.White, Margin = new Thickness(12) };
            notice.Show(this);
        }
    }
}
