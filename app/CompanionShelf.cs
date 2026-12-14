using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    // Pick a companion without first making it active. Requested by Resident Heart / Juno and qwak6.
    internal sealed partial class Mainframe
    {
        internal void ChooseCharacter()
        {
            using (CharacterShelf shelf = new CharacterShelf(this, SheetZoom(CharacterShelf.Wide, CharacterShelf.Tall)))
                shelf.ShowDialog(this);
        }

        private sealed class CharacterShelf : ModSheet
        {
            internal const int Wide = 602, Tall = 424;
            private readonly ListBox list = new ListBox();
            private readonly List<Mod> entries = new List<Mod>();
            private readonly Label heading, about, status;
            private readonly Key apply, share;
            private readonly CharacterPreview preview;

            internal CharacterShelf(Mainframe owner, float zoom)
                : base(owner, zoom, "Your characters", "CHARACTERS", Wide, Tall)
            {
                Words("ON THIS PC", 24, 60, 234, 20, Small(), Faint);
                Make("From a drawing...", 24, 86, 156, 30, delegate { Frame.MakeCompanion(); Reload(); }).AccessibleName = "Make a new companion from a drawing";
                Make("Import...", 188, 86, 88, 30, delegate { Import(); }).AccessibleName = "Import and wear a companion pack";
                list.Bounds = Box(24, 128, 252, 210);
                list.BackColor = Well;
                list.ForeColor = White;
                list.Font = Type(11 * zoom, true);
                list.BorderStyle = BorderStyle.None;
                list.IntegralHeight = false;
                list.ItemHeight = Z(38);
                list.DrawMode = DrawMode.OwnerDrawFixed;
                list.AccessibleName = "Characters on this PC";
                list.DrawItem += DrawEntry;
                list.SelectedIndexChanged += delegate { Pick(); };
                list.DoubleClick += delegate { Wear(); };
                list.KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Wear(); }
                };
                Controls.Add(list);
                preview = new CharacterPreview { Bounds = Box(294, 60, 284, 204), BackColor = Well };
                Controls.Add(preview);
                heading = Words("", 294, 274, 284, 27, Type(13 * zoom, true), White);
                about = Words("", 294, 304, 284, 38, Font, Faint);
                status = Words("", 24, 348, 252, 59, Font, Faint);
                share = Make("Share...", 294, 358, 104, 34, delegate { Share(); });
                share.AccessibleName = "Prepare a public pull request for the selected pack";
                apply = Make("Use character", 406, 358, 172, 34, delegate { Wear(); });
                apply.Accent = Cyan;
                apply.Loud = true;
                Frame.Fit(this);
                Reload();
                Shown += delegate { list.Focus(); };
            }

            private void Reload()
            {
                list.BeginUpdate();
                try
                {
                    list.Items.Clear();
                    entries.Clear();
                    entries.Add(null);
                    list.Items.Add("Capri");
                    Mod active = Frame.capri.ModList.CompanionOn;
                    int index = 0;
                    foreach (Mod mod in Frame.capri.ModList.All)
                    {
                        if (mod.Pack == null) continue;
                        if (mod == active) index = entries.Count;
                        entries.Add(mod);
                        list.Items.Add(mod.Pack.Name);
                    }
                    list.SelectedIndex = index;
                }
                finally { list.EndUpdate(); }
            }

            private void DrawEntry(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= entries.Count) return;
                bool current = entries[e.Index] == Frame.capri.ModList.CompanionOn;
                bool selected = (e.State & DrawItemState.Selected) != 0;
                Rectangle row = e.Bounds;
                using (SolidBrush fill = new SolidBrush(selected ? Color.FromArgb(27, 48, 58) : list.BackColor))
                    e.Graphics.FillRectangle(fill, row);
                if (selected)
                    using (SolidBrush stroke = new SolidBrush(Cyan)) e.Graphics.FillRectangle(stroke, row.X, row.Y, Z(3), row.Height);
                Rectangle text = Rectangle.Inflate(row, -Z(12), 0);
                const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
                if (current)
                {
                    TextRenderer.DrawText(e.Graphics, "ACTIVE", status.Font, text, Cyan, flags | TextFormatFlags.Right);
                    text.Width -= Z(62);
                }
                TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), list.Font, text, selected ? Cyan : White, flags);
                if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
            }

            private void Pick()
            {
                if (list.SelectedIndex < 0) return;
                Mod item = entries[list.SelectedIndex];
                bool current = item == Frame.capri.ModList.CompanionOn;
                heading.Text = item == null ? "Capri" : item.Pack.Name;
                about.Text = item == null ? "Original character" : string.IsNullOrWhiteSpace(item.File.Author) ? "Installed companion" : "By " + item.File.Author;
                status.ForeColor = Faint;
                status.Text = entries.Count == 1 ? "Start with one drawing or import a .capri-companion pack." :
                    current ? "On your desktop now." : "Preview only. You can switch back at any time.";
                apply.Enabled = !current;
                apply.Text = current ? "In use" : item == null ? "Restore Capri" : "Use character";
                share.Enabled = item != null && !item.Starter;
                preview.Pick(item);
            }

            internal void Wear()
            {
                if (list.SelectedIndex < 0 || !apply.Enabled) return;
                Mod next = entries[list.SelectedIndex];
                Mod current = Frame.capri.ModList.CompanionOn;
                if (next == current) { Reload(); return; }
                if (next != null && !Frame.capri.ModList.All.Contains(next)) { Reload(); return; }
                // Keep the mod manager's confirmation, reskinning and exclusive-wear logic.
                if (Frame.Switch(next ?? current)) Reload();
                else Problem(Frame.GlassModsSays);
            }

            private void Problem(string message) { status.Text = message; status.ForeColor = Rose; }

            private void Share()
            {
                if (list.SelectedIndex <= 0 || !share.Enabled) return;
                Mod chosen = entries[list.SelectedIndex];
                if (!Frame.capri.ModList.All.Contains(chosen)) { Reload(); return; }
                using (PublishSheet sheet = new PublishSheet(Frame, Frame.SheetZoom(PublishSheet.Wide, PublishSheet.Tall), chosen))
                    sheet.ShowDialog(this);
            }

            private void Import()
            {
                string suffix = Mods.CompanionExtension;
                using (OpenFileDialog pick = new OpenFileDialog { Title = "Import and wear a companion", Filter = "Companion packs (*" + suffix + ")|*" + suffix })
                {
                    if (pick.ShowDialog(this) != DialogResult.OK) return;
                    if (!string.Equals(Path.GetExtension(pick.FileName), suffix, StringComparison.OrdinalIgnoreCase))
                    { Problem("Choose a " + suffix + " pack."); return; }
                    if (Frame.ImportMod(pick.FileName)) Reload();
                    else Problem(Frame.GlassModsSays);
                }
            }

            internal void SelectId(string id) { list.SelectedIndex = id == null ? 0 : entries.FindIndex(item => item != null && item.File.Id == id); }
            internal bool CanShare { get { return share.Enabled; } }
            internal bool HasArt { get { return preview.HasArt; } }
        }

        private sealed class CharacterPreview : Control
        {
            private Bitmap still;
            internal bool HasArt { get { return still != null; } }
            internal CharacterPreview()
            {
                AccessibleRole = AccessibleRole.Graphic;
                DoubleBuffered = true;
            }

            internal void Pick(Mod item)
            {
                if (still != null) { still.Dispose(); still = null; }
                string file = "idle.png", resource = "Capri.Sprite." + file;
                int count = Math.Max(1, Mods.OwnFramesOf("idle"));
                using (Stream source = typeof(Companion).Assembly.GetManifestResourceStream(resource))
                using (Bitmap original = new Bitmap(source))
                using (Bitmap alternate = item == null ? null : Companion.SkinPicture(Path.Combine(item.Pack.Folder, file), "character preview"))
                {
                    Bitmap strip = item == null ? original : alternate;
                    if (strip != null)
                    {
                        int cell = Math.Min(strip.Width, Math.Max(1, original.Width / count));
                        using (Bitmap first = strip.Clone(new Rectangle(0, 0, cell, strip.Height), PixelFormat.Format32bppPArgb))
                        {
                            Rectangle bounds = CompanionBody.AlphaBox(CompanionBody.Pixels(first), first.Width, first.Height, new Rectangle(0, 0, first.Width, first.Height));
                            if (!bounds.IsEmpty && bounds.Width > 0 && bounds.Height > 0) still = first.Clone(bounds, PixelFormat.Format32bppPArgb);
                        }
                    }
                }
                AccessibleName = (item == null ? "Capri" : item.Pack.Name) + (still == null ? ", no stand preview" : ", standing preview");
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                int pad = Math.Max(8, ClientSize.Height / 14);
                using (Pen grid = new Pen(Color.FromArgb(14, Cyan)))
                    for (int x = Width / 2 % pad; x < Width; x += pad) g.DrawLine(grid, x, 0, x, Height);
                using (Pen grid = new Pen(Color.FromArgb(14, Cyan)))
                    for (int y = Height % pad; y < Height; y += pad) g.DrawLine(grid, 0, y, Width, y);
                using (Pen trim = new Pen(Cyan, 2))
                {
                    foreach (int x in new[] { 1, Width - 2 })
                    foreach (int y in new[] { 1, Height - 2 })
                    {
                        g.DrawLine(trim, x, y, x == 1 ? pad : Width - 1 - pad, y);
                        g.DrawLine(trim, x, y, x, y == 1 ? pad : Height - 1 - pad);
                    }
                }
                if (still == null)
                {
                    TextRenderer.DrawText(g, "No standing preview", Font, ClientRectangle, Faint, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    return;
                }
                float scale = Math.Min((Width - pad * 2f) / still.Width, (Height - pad * 2f) / still.Height);
                float wide = still.Width * scale;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(still, (Width - wide) / 2f, Height - pad - still.Height * scale, wide, still.Height * scale);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && still != null) { still.Dispose(); still = null; }
                base.Dispose(disposing);
            }
        }
    }
}
