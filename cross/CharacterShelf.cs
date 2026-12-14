using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        internal CharacterShelf Characters { get; private set; }

        internal void ChooseCharacter()
        {
            if (Characters != null) { Characters.WindowState = WindowState.Normal; Characters.Activate(); return; }
            Characters = new CharacterShelf(this);
            Characters.Closed += delegate { Characters = null; };
            ShowSheet(Characters);
        }

        internal PublishModWindow Publishing { get; private set; }

        internal void PublishMod(Mod mod)
        {
            if (Publishing != null) Publishing.Close();
            Publishing = new PublishModWindow(this, mod);
            Publishing.Closed += delegate { Publishing = null; };
            ShowSheet(Publishing);
        }

        internal sealed class CharacterShelf : MainframeWindow
        {
            internal const int Wide = 602, Tall = 424;
            private readonly Mainframe frame;
            private readonly CharacterList list;
            private readonly List<Mod> entries = new List<Mod>();
            private readonly NeonCaption heading, about, status;
            private readonly NeonButton apply, share;
            private readonly CharacterPreview preview;

            internal CharacterShelf(Mainframe owner) : base("Your characters")
            {
                frame = owner;
                Steered = true;
                FitsScreen = true;
                ShowInTaskbar = false;
                double zoom = Pet.FrameSize(frame.pet.Saved.MainframeSize) == 0 ? 1 : frame.pet.Saved.MainframeSize / 100.0;
                Label("CHARACTERS", 24, 15, 340, 30, MainframeTheme.Rose, 20, true).Display = true;
                Button("", Wide - 50, 20, 26, 22, Close, "Close").Glyph = 2;
                Label("ON THIS PC", 24, 60, 234, 20, MainframeTheme.Faint, 34.0 / 3);
                Button("From a drawing...", 24, 86, 156, 30, delegate { frame.MakeCompanion(); }, "Make a new companion from a drawing");
                Button("Import...", 188, 86, 88, 30, Import, "Import and wear a companion pack");
                list = Put(Page, new CharacterList(), 24, 128, 252, 210, "Characters on this PC");
                list.Picked += Pick;
                list.Chosen += Wear;
                preview = Put(Page, new CharacterPreview(), 294, 60, 284, 204);
                heading = Label("", 294, 274, 284, 27, MainframeTheme.White, 13, true);
                about = Label("", 294, 304, 284, 38, MainframeTheme.Faint);
                about.Wrap = about.Top = true;
                status = Label("", 24, 348, 252, 59, MainframeTheme.Faint);
                status.Wrap = status.Top = true;
                share = Button("Share...", 294, 358, 104, 34, Share, "Prepare a public pull request for the selected pack");
                apply = Button("Use character", 406, 358, 172, 34, Wear);
                apply.Accent = MainframeTheme.Cyan;
                apply.Loud = true;
                Reload();
                Opened += delegate { Fit(Wide, Tall, zoom); list.Focus(); };
                Fit(Wide, Tall, zoom);
            }

            private NeonCaption Label(string text, int x, int y, int width, int height, IBrush brush, double size = MainframeTheme.Size, bool bold = false)
            {
                return Put(Page, new NeonCaption { Text = text, Ink = brush, Size = size, Bold = bold }, x, y, width, height);
            }

            private NeonButton Button(string text, int x, int y, int width, int height, Action action, string name = null)
            {
                NeonButton button = Put(Page, new NeonButton { Text = text }, x, y, width, height, name ?? text);
                button.Click += delegate { Program.Guard(action); };
                return button;
            }

            internal void Reload()
            {
                entries.Clear();
                entries.Add(null);
                List<string> names = new List<string> { "Capri" };
                Mod active = frame.pet.ModList.CompanionOn;
                int index = 0;
                foreach (Mod mod in frame.pet.ModList.All)
                {
                    if (mod.Pack == null) continue;
                    if (mod == active) index = entries.Count;
                    entries.Add(mod);
                    names.Add(mod.Pack.Name);
                }
                list.Fill(names, entries.FindIndex(item => item == active), index);
            }

            private void Pick()
            {
                if (list.Selected < 0 || list.Selected >= entries.Count) return;
                Mod item = entries[list.Selected];
                bool current = item == frame.pet.ModList.CompanionOn;
                heading.Text = item == null ? "Capri" : item.Pack.Name;
                about.Text = item == null ? "Original character" : string.IsNullOrWhiteSpace(item.File.Author) ? "Installed companion" : "By " + item.File.Author;
                status.Ink = MainframeTheme.Faint;
                status.Text = entries.Count == 1 ? "Start with one drawing or import a .capri-companion pack." :
                    current ? "On your desktop now." : "Preview only. You can switch back at any time.";
                status.InvalidateVisual();
                apply.IsEnabled = !current;
                apply.Text = current ? "In use" : item == null ? "Restore Capri" : "Use character";
                share.IsEnabled = item != null && !item.Starter;
                preview.Pick(item);
            }

            internal void Wear()
            {
                if (list.Selected < 0 || !apply.IsEnabled) return;
                Mod next = entries[list.Selected];
                Mod current = frame.pet.ModList.CompanionOn;
                if (next == current) { Reload(); return; }
                if (next != null && !frame.pet.ModList.All.Contains(next)) { Reload(); return; }
                if (frame.Switch(next ?? current)) Reload();
                else Problem(frame.ModStatusText);
            }

            private void Problem(string message) { status.Text = message; status.Ink = MainframeTheme.Rose; status.InvalidateVisual(); }

            private void Share()
            {
                if (list.Selected <= 0 || !share.IsEnabled) return;
                Mod chosen = entries[list.Selected];
                if (!frame.pet.ModList.All.Contains(chosen)) { Reload(); return; }
                frame.PublishMod(chosen);
            }

            private async void Import()
            {
                try
                {
                    if (!StorageProvider.CanOpen) { Problem("Couldn't open the file picker."); return; }
                    IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                    {
                        Title = "Import and wear a companion", AllowMultiple = false,
                        FileTypeFilter = new[] { new FilePickerFileType("Companion packs") { Patterns = new[] { "*" + Mods.CompanionExtension } } }
                    });
                    string path = files.Count == 0 ? null : files[0].TryGetLocalPath();
                    int count = files.Count;
                    foreach (IStorageFile file in files) file.Dispose();
                    if (count > 0) Program.Guard(delegate { ImportPack(path); });
                }
                catch (Exception) { Problem("Couldn't open the file picker."); }
            }

            internal void ImportPack(string path)
            {
                string suffix = Mods.CompanionExtension;
                if (path == null || !string.Equals(Path.GetExtension(path), suffix, StringComparison.OrdinalIgnoreCase)) { Problem("Choose a " + suffix + " pack."); return; }
                if (frame.ImportMod(path)) Reload();
                else Problem(frame.ModStatusText);
            }

            internal void SelectId(string id) { list.Select(id == null ? 0 : entries.FindIndex(item => item != null && item.File.Id == id)); }
            internal bool CanShare { get { return share.IsEnabled; } }
            internal bool CanWear { get { return apply.IsEnabled; } }
            internal bool HasArt { get { return preview.HasArt; } }
            internal string Heading { get { return heading.Text; } }
            internal string StatusText { get { return status.Text; } }
            internal int Count { get { return entries.Count; } }
        }

        internal sealed class CharacterList : Control
        {
            private const int Row = 38;
            private readonly List<string> names = new List<string>();
            private int active = -1, first;
            internal int Selected { get; private set; } = -1;
            internal event Action Picked, Chosen;

            internal CharacterList() { Focusable = true; ClipToBounds = true; }

            internal void Fill(List<string> items, int current, int select)
            {
                names.Clear();
                names.AddRange(items);
                active = current;
                Selected = -1;
                first = 0;
                Select(select);
            }

            internal void Select(int at)
            {
                if (at < 0 || at >= names.Count) return;
                Selected = at;
                int shown = Math.Max(1, (int)(Bounds.Height / Row));
                if (Selected < first) first = Selected;
                else if (Selected >= first + shown) first = Selected - shown + 1;
                InvalidateVisual();
                if (Picked != null) Picked();
            }

            protected override void OnPointerPressed(PointerPressedEventArgs e)
            {
                base.OnPointerPressed(e);
                Focus();
                int at = first + (int)(e.GetPosition(this).Y / Row);
                if (at >= names.Count) return;
                if (e.ClickCount >= 2 && at == Selected) { if (Chosen != null) Program.Guard(Chosen); }
                else Select(at);
                e.Handled = true;
            }

            protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
            {
                base.OnPointerWheelChanged(e);
                int shown = Math.Max(1, (int)(Bounds.Height / Row));
                first = Math.Max(0, Math.Min(Math.Max(0, names.Count - shown), first - Math.Sign(e.Delta.Y)));
                InvalidateVisual();
                e.Handled = true;
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.Key == Avalonia.Input.Key.Down) Select(Selected + 1);
                else if (e.Key == Avalonia.Input.Key.Up) Select(Selected - 1);
                else if (e.Key == Avalonia.Input.Key.Enter) { if (Chosen != null) Program.Guard(Chosen); }
                else return;
                e.Handled = true;
            }

            public override void Render(DrawingContext context)
            {
                Rect box = new Rect(Bounds.Size);
                context.DrawRectangle(MainframeTheme.Well, null, box);
                for (int i = first; i < names.Count; i++)
                {
                    Rect row = new Rect(0, (i - first) * Row, box.Width, Row);
                    if (row.Y > box.Height) break;
                    bool selected = i == Selected;
                    if (selected)
                    {
                        context.DrawRectangle(new SolidColorBrush(Color.FromRgb(27, 48, 58)), null, row);
                        context.DrawRectangle(MainframeTheme.Cyan, null, new Rect(row.X, row.Y, 3, row.Height));
                    }
                    Rect text = row.Deflate(new Thickness(12, 0));
                    if (i == active)
                    {
                        MainframeTheme.Write(context, "ACTIVE", text, MainframeTheme.Cyan, 34.0 / 3, false, TextAlignment.Right);
                        text = text.WithWidth(Math.Max(0, text.Width - 62));
                    }
                    MainframeTheme.Write(context, MainframeTheme.Fitted(names[i], text.Width, 11, true), text, selected ? MainframeTheme.Cyan : MainframeTheme.White, 11, true);
                }
                if (IsFocused) context.DrawRectangle(null, new Pen(MainframeTheme.WellEdge, 1), box.Deflate(0.5));
            }
        }

        internal sealed class CharacterPreview : Control
        {
            private Bitmap still;
            internal bool HasArt { get { return still != null; } }

            internal void Pick(Mod item)
            {
                Bitmap old = still;
                still = Still(item);
                if (old != null) old.Dispose();
                AutomationProperties.SetName(this, (item == null ? "Capri" : item.Pack.Name) + (still == null ? ", no stand preview" : ", standing preview"));
                InvalidateVisual();
            }

            internal static Bitmap Still(Mod item)
            {
                string file = "idle.png";
                int count = Math.Max(1, Mods.OwnFramesOf("idle"));
                try
                {
                    string own = item == null ? null : Path.Combine(item.Pack.Folder, file);
                    using (Stream source = typeof(CharacterPreview).Assembly.GetManifestResourceStream("Capri.Sprite." + file))
                    using (SKBitmap original = source == null ? null : SKBitmap.Decode(source))
                    using (SKBitmap alternate = own == null || !File.Exists(own) ? null : SKBitmap.Decode(own))
                    {
                        SKBitmap strip = item == null ? original : alternate;
                        if (original == null || strip == null) return null;
                        int cell = Math.Min(strip.Width, Math.Max(1, original.Width / count));
                        int left = cell, top = strip.Height, right = -1, bottom = -1;
                        for (int y = 0; y < strip.Height; y++)
                            for (int x = 0; x < cell; x++)
                                if (strip.GetPixel(x, y).Alpha != 0) { left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
                        if (right < left || bottom < top) return null;
                        using (SKBitmap crop = new SKBitmap())
                        {
                            if (!strip.ExtractSubset(crop, new SKRectI(left, top, right + 1, bottom + 1))) return null;
                            using (SKImage image = SKImage.FromBitmap(crop))
                            using (SKData png = image.Encode(SKEncodedImageFormat.Png, 100))
                            using (MemoryStream data = new MemoryStream(png.ToArray()))
                                return new Bitmap(data);
                        }
                    }
                }
                catch (Exception error)
                {
                    if (!(error is IOException || error is UnauthorizedAccessException || error is ArgumentException)) throw;
                    return null;
                }
            }

            public override void Render(DrawingContext context)
            {
                double width = Bounds.Width, height = Bounds.Height;
                context.DrawRectangle(MainframeTheme.Well, null, new Rect(Bounds.Size));
                double pad = Math.Max(8, Math.Floor(height / 14));
                Color cyan = ((ISolidColorBrush)MainframeTheme.Cyan).Color;
                Pen grid = new Pen(new SolidColorBrush(Color.FromArgb(14, cyan.R, cyan.G, cyan.B)), 1);
                for (double x = Math.Floor(width / 2) % pad; x < width; x += pad) context.DrawLine(grid, new Point(x + 0.5, 0), new Point(x + 0.5, height));
                for (double y = height % pad; y < height; y += pad) context.DrawLine(grid, new Point(0, y + 0.5), new Point(width, y + 0.5));
                Pen trim = new Pen(MainframeTheme.Cyan, 2);
                foreach (double x in new[] { 1.0, width - 2 })
                    foreach (double y in new[] { 1.0, height - 2 })
                    {
                        context.DrawLine(trim, new Point(x, y), new Point(x == 1 ? pad : width - 1 - pad, y));
                        context.DrawLine(trim, new Point(x, y), new Point(x, y == 1 ? pad : height - 1 - pad));
                    }
                if (still == null)
                {
                    MainframeTheme.Write(context, "No standing preview", new Rect(Bounds.Size), MainframeTheme.Faint, MainframeTheme.Size, false, TextAlignment.Center);
                    return;
                }
                double scale = Math.Min((width - pad * 2) / still.Size.Width, (height - pad * 2) / still.Size.Height);
                double wide = still.Size.Width * scale, tall = still.Size.Height * scale;
                context.DrawImage(still, new Rect((width - wide) / 2, height - pad - tall, wide, tall));
            }
        }

        internal sealed class PublishModWindow : MainframeWindow
        {
            internal const int Wide = 520, Tall = 416;
            private readonly Mod mod;
            private readonly NeonCaption status, previewName;
            private readonly NeonEntry userBox, aboutBox;
            private readonly NeonButton submit, pick, clear;
            private string previewPath, prUrl;
            internal readonly string Steps;

            internal PublishModWindow(Mainframe owner, Mod mod) : base("Publish mod")
            {
                this.mod = mod;
                Steps = ModDirectory.PublishSteps(mod);
                Steered = true;
                FitsScreen = true;
                ShowInTaskbar = false;
                double zoom = Pet.FrameSize(owner.pet.Saved.MainframeSize) == 0 ? 1 : owner.pet.Saved.MainframeSize / 100.0;
                Label("PUBLISH MOD >", 24, 15, 340, 30, MainframeTheme.Rose, 20, true).Display = true;
                Button("", Wide - 50, 20, 26, 22, Close, "Close").Glyph = 2;
                Label("Share " + mod.File.Name + " in a public GitHub pull request", 28, 50, 464, 18, MainframeTheme.White).Ellipsis = true;
                Label(mod.Pack != null ? "Includes pack art, personality, greetings and voice settings." : "Includes the mod file and any preview you pick. No account needed.", 28, 70, 464, 18, MainframeTheme.Faint, 34.0 / 3);
                Label("Your username (shown as unverified)", 28, 100, 464, 16, MainframeTheme.Faint, 34.0 / 3);
                userBox = Put(Page, new NeonEntry("Username"), 28, 118, 464, 24, "Your username");
                userBox.Box.Text = mod.File.Author ?? "";
                Label("Short description (optional)", 28, 152, 464, 16, MainframeTheme.Faint, 34.0 / 3);
                aboutBox = Put(Page, new NeonEntry("Description"), 28, 170, 464, 24, "Short description");
                aboutBox.Box.Text = mod.File.Description ?? "";
                Label("Preview picture (optional, 16:9 PNG/JPG)", 28, 204, 464, 16, MainframeTheme.Faint, 34.0 / 3);
                pick = Button("Pick preview...", 28, 224, 130, 26, PickPreview);
                previewName = Label("None selected", 166, 229, 236, 18, MainframeTheme.Faint, 34.0 / 3);
                previewName.Ellipsis = true;
                clear = Button("Remove", 412, 224, 80, 26, delegate { SetPreview(null); }, "Remove preview from this submission");
                clear.IsEnabled = false;
                submit = Button("Submit to Marketplace", 28, 264, 200, 28, SubmitOrOpen);
                submit.Accent = MainframeTheme.Cyan;
                submit.Loud = true;
                Label("Or submit with your own GitHub account for verified author credit:", 28, 306, 464, 16, MainframeTheme.Faint, 34.0 / 3);
                Button("Fork capri-mods", 28, 326, 148, 26, delegate { Open(ModDirectory.Page + "/fork"); });
                Button("Show my mod file", 184, 326, 152, 26, delegate { Open(Path.GetDirectoryName(mod.Path)); });
                status = Label("", 28, 362, 464, 34, MainframeTheme.Rose, 34.0 / 3);
                status.Wrap = status.Top = true;
                Opened += delegate { Fit(Wide, Tall, zoom); };
                Fit(Wide, Tall, zoom);
            }

            private NeonCaption Label(string text, int x, int y, int width, int height, IBrush brush, double size = MainframeTheme.Size, bool bold = false)
            {
                return Put(Page, new NeonCaption { Text = text, Ink = brush, Size = size, Bold = bold }, x, y, width, height);
            }

            private NeonButton Button(string text, int x, int y, int width, int height, Action action, string name = null)
            {
                NeonButton button = Put(Page, new NeonButton { Text = text }, x, y, width, height, name ?? text);
                button.Click += delegate { Program.Guard(action); };
                return button;
            }

            private void Say(string text, IBrush ink) { status.Text = text; status.Ink = ink; status.InvalidateVisual(); }

            private async void PickPreview()
            {
                try
                {
                    if (!StorageProvider.CanOpen) { Say("Couldn't open the file picker.", MainframeTheme.Rose); return; }
                    IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                    {
                        Title = "Pick mod preview image", AllowMultiple = false,
                        FileTypeFilter = new[] { new FilePickerFileType("Images") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg" } } }
                    });
                    string path = files.Count == 0 ? null : files[0].TryGetLocalPath();
                    foreach (IStorageFile file in files) file.Dispose();
                    if (path != null) SetPreview(path);
                }
                catch (Exception) { Say("Couldn't open the file picker.", MainframeTheme.Rose); }
            }

            internal bool HasPreview { get { return !string.IsNullOrEmpty(previewPath); } }

            internal void SetPreview(string path)
            {
                previewPath = path;
                previewName.Text = HasPreview ? Path.GetFileName(path) : "None selected";
                previewName.Ink = HasPreview ? MainframeTheme.White : MainframeTheme.Faint;
                previewName.InvalidateVisual();
                clear.IsEnabled = HasPreview;
            }

            private void SubmitOrOpen()
            {
                if (!string.IsNullOrEmpty(prUrl)) { Open(prUrl); return; }
                string user = (userBox.Box.Text ?? "").Trim();
                string about = (aboutBox.Box.Text ?? "").Trim();
                if (user.Length < 2) { Say("Enter a username (at least 2 characters) before submitting.", MainframeTheme.Rose); return; }
                submit.IsEnabled = pick.IsEnabled = clear.IsEnabled = false;
                userBox.Box.IsReadOnly = aboutBox.Box.IsReadOnly = true;
                Say("Uploading mod and opening pull request for review...", MainframeTheme.Cyan);
                string preview = previewPath;
                Task.Run(delegate
                {
                    ModDirectory.ModSubmitResult res = ModDirectory.SubmitDirect(mod, user, about, preview);
                    Dispatcher.UIThread.Post(delegate
                    {
                        submit.IsEnabled = true;
                        pick.IsEnabled = !res.Ok;
                        clear.IsEnabled = !res.Ok && HasPreview;
                        userBox.Box.IsReadOnly = aboutBox.Box.IsReadOnly = res.Ok;
                        if (res.Ok)
                        {
                            prUrl = res.PrUrl;
                            submit.Text = "Open Review PR #" + res.PrNumber;
                            Say("Submitted! Pull request #" + res.PrNumber + " is queued for malware review.", MainframeTheme.Cyan);
                        }
                        else Say(res.Message ?? "Couldn't submit mod right now.", MainframeTheme.Rose);
                    });
                });
            }

            private void Open(string what)
            {
                if (Program.Smoke != null) return;
                Pet.Browse(what);
            }

            internal string ModPath { get { return mod.Path; } }
        }
    }
}
