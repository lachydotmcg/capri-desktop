using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        private ModsSheet browser;
        private Key modUpdate;
        private Color modUpdateUsual;
        // Newer copies of installed mods found by the last look, waiting for the second press of Update mods.
        private List<ModListing> modUpdates;
        private bool modUpdating;
        // Checks run Update mods on the calling thread.
        internal bool ModInline;

        private void ModRun(Action work)
        {
            if (ModInline) work();
            else ThreadPool.QueueUserWorkItem(delegate { work(); });
        }

        private void ModBack(Action work)
        {
            if (ModInline) { work(); return; }
            try { if (!IsDisposed) BeginInvoke(new MethodInvoker(delegate { if (!IsDisposed) work(); })); }
            catch (InvalidOperationException) { }
        }

        private bool modLooking;
        private static readonly string ModDownloads = Path.Combine(Path.GetTempPath(), "capri-mod-downloads");

        private void ShowUpdateKey()
        {
            int waiting = modUpdates == null ? 0 : modUpdates.Count;
            modUpdate.Text = modUpdating ? "Updating..." : modLooking ? "Looking..." : waiting > 0 ? "Update " + waiting : "Update mods";
            modUpdate.Accent = waiting > 0 && !modUpdating && !modLooking ? Cyan : modUpdateUsual;
            modUpdate.Enabled = !modUpdating && !modLooking;
            modUpdate.AccessibleName = waiting > 0 ? "Get updates for " + ModDirectory.Names(modUpdates) : "Update your installed mods from the mods directory";
            modUpdate.Invalidate();
        }

        // Update mods: the first press looks in the mods directory for newer copies of installed mods and says which, and the
        // second gets them. Each goes in like an import, so a code mod still asks, and every mod stays on or off as it was.
        private void UpdateMods()
        {
            if (modUpdating || modLooking) return;
            if (modUpdates != null && modUpdates.Count > 0)
            {
                GetUpdates(new List<ModListing>(modUpdates));
                return;
            }
            LookForUpdates(false);
        }

        // Looks in the mods directory for newer copies of installed mods. From the mods window it's quiet: it only marks them.
        internal void LookForUpdates(bool quiet)
        {
            if (modUpdating || modLooking) return;
            modLooking = true;
            ShowUpdateKey();
            if (!quiet) ModSays("Looking in the mods directory for updates...", false);
            List<Mod> installed = new List<Mod>(capri.ModList.All);
            ModRun(delegate
            {
                List<ModListing> found = null;
                string problem = null;
                try { found = ModDirectory.Newer(ModDirectory.Updates(ModDirectory.BrowseNow(), installed), installed, ModDownloads); }
                catch (Exception error) { problem = ModDirectory.Trouble(error); }
                try
                {
                    ModBack(delegate
                    {
                        modLooking = false;
                        if (problem == null)
                        {
                            ModDirectory.Forget(modUpdates);
                            modUpdates = found;
                        }
                        ShowUpdateKey();
                        if (browser != null && !browser.IsDisposed) browser.Refill();
                        if (quiet) return;
                        if (problem != null) ModSays(problem, true);
                        else if (found.Count == 0) ModSays("Your mods are up to date.", false);
                        else ModSays((found.Count == 1 ? "There's an update for " : "There are updates for ") + ModDirectory.Names(found) + ". Press " + modUpdate.Text + " to get " + (found.Count == 1 ? "it." : "them."), false);
                    });
                }
                finally { if (IsDisposed) ModDirectory.Forget(found); }
            });
        }

        internal bool HasUpdate(string id) { return UpdateFor(id) != null; }

        internal ModListing UpdateFor(string id)
        {
            return modUpdates == null ? null : modUpdates.Find(listing => string.Equals(listing.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        // A mod got its update some other way, so it's no longer waiting. Its kept download goes unless it was the one used.
        private void UpdateDone(string id, string used)
        {
            if (modUpdates == null) return;
            List<ModListing> gone = modUpdates.FindAll(listing => string.Equals(listing.Id, id, StringComparison.OrdinalIgnoreCase));
            foreach (ModListing listing in gone) if (listing.Fetched == used) listing.Fetched = null;
            ModDirectory.Forget(gone);
            modUpdates.RemoveAll(listing => gone.Contains(listing));
            if (!modUpdating && !modLooking) ShowUpdateKey();
        }

        private void GetUpdates(List<ModListing> pending)
        {
            modUpdating = true;
            ShowUpdateKey();
            List<ModListing> done = new List<ModListing>(), kept = new List<ModListing>();
            string reason = null;
            Action next = null;
            next = delegate
            {
                // A mod removed since the look isn't put back.
                while (pending.Count > 0 && !capri.ModList.All.Exists(mod => string.Equals(mod.File.Id, pending[0].Id, StringComparison.OrdinalIgnoreCase)))
                {
                    ModDirectory.Forget(new List<ModListing> { pending[0] });
                    pending.RemoveAt(0);
                }
                if (pending.Count == 0)
                {
                    modUpdating = false;
                    modUpdates = null;
                    FillMods();
                    ShowUpdateKey();
                    if (browser != null && !browser.IsDisposed) browser.Refill();
                    string said = done.Count == 0 ? "" : "Updated " + ModDirectory.Names(done) + ".";
                    if (kept.Count > 0) said += (said.Length > 0 ? " " : "") + "Kept the old " + ModDirectory.Names(kept) + (reason != null ? ": " + reason : ".");
                    ModSays(said.Length > 0 ? said : "Nothing needed updating.", kept.Count > 0);
                    return;
                }
                ModListing listing = pending[0];
                pending.RemoveAt(0);
                ModSays("Updating " + listing.Title + "...", false);
                string ready = listing.Fetched != null && File.Exists(listing.Fetched) ? listing.Fetched : null;
                listing.Fetched = null;
                ModRun(delegate
                {
                    string file = ready, problem = null;
                    if (file == null)
                    {
                        try { file = ModDirectory.Download(listing, ModDownloads); }
                        catch (Exception error) { problem = DirectoryProblem(error, "couldn't download it: "); }
                    }
                    try
                    {
                        ModBack(delegate
                        {
                            if (file == null)
                            {
                                kept.Add(listing);
                                reason = reason ?? problem;
                            }
                            else
                            {
                                try
                                {
                                    if (capri.ModList.Update(file, ModAsk) != null) done.Add(listing);
                                    else kept.Add(listing);
                                }
                                catch (Exception error)
                                {
                                    if (!(error is ModException || error is IOException || error is UnauthorizedAccessException)) throw;
                                    Brain.Log("mods", -1, listing.FileName + ": " + error.Message);
                                    kept.Add(listing);
                                    reason = reason ?? error.Message;
                                }
                                finally { ModDirectory.Clean(file); }
                            }
                            next();
                        });
                    }
                    finally { if (IsDisposed && file != null) ModDirectory.Clean(file); }
                });
            };
            next();
        }

        internal string UpdateKeyShown { get { return modUpdate.Text; } }
        internal void PressUpdateMods() { UpdateMods(); }

        private float SheetZoom(int wide, int tall)
        {
            Rectangle area = Screen.FromControl(this).WorkingArea;
            float dpi = DeviceScale() * TextScale();
            return Math.Max(0.75f, Math.Min(zoom, Math.Min(area.Width / (wide * dpi), area.Height / (tall * dpi))));
        }

        private void BrowseMods()
        {
            Settle();
            float fit = SheetZoom(ModsSheet.Wide, ModsSheet.Tall);
            if (browser != null && !browser.IsDisposed && !browser.Full && browser.Zoom != fit) browser.Close();
            bool fresh = browser == null || browser.IsDisposed;
            if (fresh) browser = new ModsSheet(this, fit);
            if (!browser.Visible) browser.Show(this);
            browser.Activate();
            if (fresh) browser.LoadMods();
        }

        // Full screen on the mods window (its full screen key, F11, maximising it or double-clicking it): it's built again
        // at the size that fills its screen, centred on it, keeping the mods, pictures, search, filter, sort and page it
        // showed. Doing it again, or Esc, puts it back to its usual size.
        private void FullMods(bool on)
        {
            ModsSheet old = browser;
            if (old == null || old.IsDisposed || old.Full == on) return;
            Rectangle area = Screen.FromControl(old).Bounds;
            float dpi = DeviceScale() * TextScale();
            float fit = on ? Math.Max(0.75f, Math.Min(area.Width / (ModsSheet.Wide * dpi), area.Height / (ModsSheet.Tall * dpi)) * 0.96f) : SheetZoom(ModsSheet.Wide, ModsSheet.Tall);
            ModsSheet sheet = new ModsSheet(this, fit);
            sheet.Inline = old.Inline;
            sheet.Full = on;
            sheet.FullArea = area;
            sheet.Take(old);
            browser = sheet;
            old.Close();
            sheet.Show(this);
            sheet.Activate();
        }

        private void PublishMod(int row)
        {
            Mod mod = ShownMod(row);
            if (mod == null) return;
            PublishSheet sheet = new PublishSheet(this, SheetZoom(PublishSheet.Wide, PublishSheet.Tall), mod);
            sheet.ShowDialog(this);
            sheet.Dispose();
        }

        private abstract class ModSheet : Form, LookWindow
        {
            internal readonly float Zoom;
            // Full: this sheet fills its screen (FullArea), its page centred on it.
            internal bool Full;
            internal Rectangle FullArea;
            protected readonly Mainframe Frame;
            private readonly int designWide, designTall;
            // Checks run a sheet's directory work on the calling thread.
            internal bool Inline;

            protected ModSheet(Mainframe owner, float zoom, string title, string heading, int wide, int tall)
            {
                SuspendLayout();
                Frame = owner;
                Zoom = zoom;
                designWide = wide;
                designTall = tall;
                Text = title;
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Type(9.5f * zoom);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                KeyPreview = true;
                ClientSize = new Size(Z(wide), Z(tall));
                Heading(this, heading, new Point(Z(24), Z(15)), Display(15f * zoom), Rose, 0);
                Key shut = new Key();
                shut.Bounds = Box(wide - 54, 20, 26, 22);
                shut.Glyph = 2;
                shut.AccessibleName = "Close";
                shut.Click += delegate { Close(); };
                Controls.Add(shut);
            }

            protected void Run(Action work)
            {
                if (Inline) work();
                else ThreadPool.QueueUserWorkItem(delegate { work(); });
            }

            protected void Back(Action work)
            {
                if (Inline) { work(); return; }
                try { if (!IsDisposed) BeginInvoke(new MethodInvoker(delegate { if (!IsDisposed) work(); })); }
                catch (InvalidOperationException) { }
            }

            protected int Z(int value) { return (int)Math.Round(value * Zoom); }

            protected Rectangle Box(int x, int y, int width, int height) { return new Rectangle(Z(x), Z(y), Z(width), Z(height)); }

            protected Font Small() { return Look.Mono(8.5f * Zoom, FontStyle.Regular, GraphicsUnit.Point); }

            protected Label Words(string text, int x, int y, int width, int height, Font font, Color colour)
            {
                Label label = new Note();
                label.Text = text;
                label.Font = font;
                label.ForeColor = colour;
                label.BackColor = Ground;
                label.AutoEllipsis = true;
                label.UseMnemonic = false;
                label.Bounds = Box(x, y, width, height);
                Controls.Add(label);
                return label;
            }

            protected Key Make(string text, int x, int y, int width, int height, EventHandler click)
            {
                Key made = new Key();
                made.Text = text;
                made.Font = Type(9f * Zoom, true);
                made.Bounds = Box(x, y, width, height);
                made.Click += click;
                Controls.Add(made);
                return made;
            }

            internal string Crowded()
            {
                float s = ScaleOf(this);
                // A small desktop clamps the window, so check the size it was drawn for.
                Rectangle area = new Rectangle(0, 0, Math.Max(ClientSize.Width, (int)Math.Round(designWide * s)), Math.Max(ClientSize.Height, (int)Math.Round(designTall * s)));
                for (int i = 0; i < Controls.Count; i++)
                {
                    Control a = Controls[i];
                    if (!a.Visible || (a is Label && a.Text.Length == 0)) continue;
                    if (!area.Contains(a.Bounds)) return "pokes out: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " " + a.Bounds;
                    Key key = a as Key;
                    if (key != null && key.Text.Length > 0 && TextRenderer.MeasureText(key.Text, key.Font).Width + (int)Math.Ceiling(12 * s) > key.Width) return "doesn't fit: " + key.Text;
                    for (int j = i + 1; j < Controls.Count; j++)
                    {
                        Control b = Controls[j];
                        if (!b.Visible || (b is Label && b.Text.Length == 0)) continue;
                        if (a.Bounds.IntersectsWith(b.Bounds)) return "overlap: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " / " + (b.Text.Length > 0 ? b.Text : b.AccessibleName);
                    }
                }
                return null;
            }

            internal void Picture(string path)
            {
                using (Bitmap shot = new Bitmap(Width, Height))
                {
                    DrawToBitmap(shot, new Rectangle(Point.Empty, Size));
                    shot.Save(path, ImageFormat.Png);
                }
            }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                if (Full)
                {
                    int dx = (FullArea.Width - Width) / 2, dy = (FullArea.Height - Height) / 2;
                    foreach (Control control in Controls) control.Location = new Point(control.Left + dx, control.Top + dy);
                    Bounds = FullArea;
                    return;
                }
                Rectangle area = Screen.FromControl(Frame).WorkingArea;
                int x = Frame.Left + (Frame.Width - Width) / 2, y = Frame.Top + (int)(48 * ScaleOf(this));
                Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, x)), Math.Max(area.Top, Math.Min(area.Bottom - Height, y)));
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                Clip(this, ScaleOf(this));
                Invalidate(true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                float s = ScaleOf(this);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(e.Graphics, this, s);
                Edging(e.Graphics, this, s);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.Handled = true; if (Full) Enlarge(); else Close(); return; }
                if (e.KeyCode == Keys.F11) { e.Handled = true; Enlarge(); return; }
                base.OnKeyDown(e);
            }

            // Full screen on or off, for a sheet that has it.
            protected virtual void Enlarge() { }

            protected override void WndProc(ref Message message)
            {
                // Maximising it (Win+Up) or double-clicking it, which would leave its page small in the corner of a big
                // window, goes full screen instead.
                if ((message.Msg == 0x0112 && (message.WParam.ToInt64() & 0xFFF0) == 0xF030) || message.Msg == 0x00A3) { Enlarge(); return; }
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }

        private sealed class ModPreview : Control
        {
            private Image image;

            internal ModPreview()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Well;
            }

            internal Image Image
            {
                get { return image; }
                set { if (image != value) { image = value; Cursor = value != null ? Look.Hand : Cursors.Default; Invalidate(); } }
            }

            private bool over;

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over = true; Invalidate(); }

            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = false; Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics graphics = e.Graphics;
                using (Brush fill = new SolidBrush(Well)) graphics.FillRectangle(fill, ClientRectangle);
                if (image != null)
                {
                    float scale = Math.Max(Width / (float)image.Width, Height / (float)image.Height);
                    float wide = image.Width * scale, tall = image.Height * scale;
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.DrawImage(image, (Width - wide) / 2, (Height - tall) / 2, wide, tall);
                    // A magnifying glass in the corner says the picture opens bigger; hovering it says so in words.
                    float s = ScaleOf(this), size = 20 * s, x = Width - size - 5 * s, y = Height - size - 5 * s;
                    if (over)
                    {
                        float bar = 22 * s;
                        using (Brush shade = new SolidBrush(Color.FromArgb(200, 10, 5, 10))) graphics.FillRectangle(shade, 0, Height - bar, Width, bar);
                        TextRenderer.DrawText(graphics, Lingo.Of("CLICK TO ENLARGE"), Font, new Rectangle(0, (int)(Height - bar), Width, (int)bar), Cyan, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
                    else
                    {
                        graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        using (Brush plate = new SolidBrush(Color.FromArgb(190, 10, 5, 10))) graphics.FillEllipse(plate, x, y, size, size);
                        using (Pen pen = new Pen(Cyan, 1.6f * s))
                        {
                            graphics.DrawEllipse(pen, x + 4.5f * s, y + 4.5f * s, 8 * s, 8 * s);
                            graphics.DrawLine(pen, x + 11.5f * s, y + 11.5f * s, x + 15.5f * s, y + 15.5f * s);
                        }
                    }
                }
                else TextRenderer.DrawText(graphics, Lingo.Of("NO PREVIEW"), Font, ClientRectangle, Faint, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                using (Pen rim = new Pen(over && image != null ? Cyan : WellEdge)) graphics.DrawRectangle(rim, 0, 0, Width - 1, Height - 1);
            }
        }

        // A mod's picture in a pop-up three times the size of its card's, centred over the mods window. It borrows the card's
        // picture, which the mods window keeps and disposes. A click anywhere closes it.
        private sealed class PictureSheet : Form
        {
            private readonly Image picture;
            private readonly string title;
            private readonly float zoom;
            private Rectangle shown;
            private readonly float line;

            internal PictureSheet(Image picture, string title, Size card, Rectangle over, float zoom, float unit)
            {
                this.picture = picture;
                this.title = title;
                this.zoom = zoom;
                Text = title;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                ShowInTaskbar = false;
                KeyPreview = true;
                DoubleBuffered = true;
                BackColor = Ground;
                Cursor = Look.Hand;
                AccessibleName = title + " picture";
                Rectangle screen = Screen.FromRectangle(over).WorkingArea;
                int pad = (int)(14 * unit), top = (int)(42 * unit), foot = (int)(34 * unit);
                line = Math.Max(1f, 2 * unit);
                float room = Math.Min(Math.Min(card.Width * 3f, screen.Width * 0.92f - 2 * pad) / picture.Width, Math.Min(card.Height * 3f, screen.Height * 0.92f - top - foot) / picture.Height);
                int wide = Math.Max(1, (int)(picture.Width * room)), tall = Math.Max(1, (int)(picture.Height * room));
                shown = new Rectangle(pad, top, wide, tall);
                Size size = new Size(wide + 2 * pad, tall + top + foot);
                int x = over.Left + (over.Width - size.Width) / 2, y = over.Top + (over.Height - size.Height) / 2;
                Bounds = new Rectangle(Math.Max(screen.Left, Math.Min(screen.Right - size.Width, x)), Math.Max(screen.Top, Math.Min(screen.Bottom - size.Height, y)), size.Width, size.Height);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics graphics = e.Graphics;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.DrawImage(picture, shown);
                using (Pen rim = new Pen(Rose, line)) graphics.DrawRectangle(rim, line / 2, line / 2, Width - line, Height - line);
                using (Font big = Display(13f * zoom))
                    TextRenderer.DrawText(graphics, title, big, new Rectangle(shown.Left, 0, shown.Width, shown.Top - (int)(line * 3)), White, TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                using (Font small = Look.Mono(8.5f * zoom, FontStyle.Regular, GraphicsUnit.Point))
                    TextRenderer.DrawText(graphics, Lingo.Of("Click anywhere to close"), small, new Rectangle(0, shown.Bottom, Width, Height - shown.Bottom), Faint, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); Close(); }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { e.Handled = true; Close(); return; }
                base.OnKeyDown(e);
            }

            protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (!IsDisposed) BeginInvoke(new MethodInvoker(Close)); }
        }

        private sealed class ModStars : Control
        {
            internal event Action<int> Picked;
            private double value;
            private bool canRate;
            private int hover;

            internal ModStars()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Ground;
                TabStop = false;
                AccessibleRole = AccessibleRole.Slider;
            }

            internal double Value { get { return value; } set { this.value = value; Invalidate(); } }

            internal bool CanRate
            {
                get { return canRate; }
                set { canRate = value; TabStop = value; hover = 0; Cursor = value ? Look.Hand : Cursors.Default; Invalidate(); }
            }

            internal void Pick(int stars) { if (canRate && Picked != null) Picked(stars); }

            private static PointF[] Shape(RectangleF box)
            {
                PointF[] points = new PointF[10];
                float x = box.Left + box.Width / 2, y = box.Top + box.Height / 2, far = Math.Min(box.Width, box.Height) / 2;
                for (int i = 0; i < 10; i++)
                {
                    double angle = -Math.PI / 2 + i * Math.PI / 5;
                    float reach = i % 2 == 0 ? far : far * 0.45f;
                    points[i] = new PointF(x + (float)Math.Cos(angle) * reach, y + (float)Math.Sin(angle) * reach);
                }
                return points;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics graphics = e.Graphics;
                Backdrop(graphics, this, ScaleOf(this));
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                double shown = hover > 0 ? hover : value;
                float each = Width / 5f;
                for (int i = 0; i < 5; i++)
                {
                    RectangleF box = new RectangleF(i * each + 1, 1, each - 2, Height - 2);
                    PointF[] star = Shape(box);
                    using (Brush empty = new SolidBrush(WellEdge)) graphics.FillPolygon(empty, star);
                    double lit = Math.Max(0, Math.Min(1, shown - i));
                    if (lit <= 0) continue;
                    GraphicsState kept = graphics.Save();
                    graphics.SetClip(new RectangleF(box.Left, box.Top, box.Width * (float)lit, box.Height));
                    using (Brush full = new SolidBrush(Cyan)) graphics.FillPolygon(full, star);
                    graphics.Restore(kept);
                }
                if (Focused) ControlPaint.DrawFocusRectangle(graphics, ClientRectangle);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (!canRate) return;
                int over = Math.Max(1, Math.Min(5, e.X * 5 / Math.Max(1, Width) + 1));
                if (over != hover) { hover = over; Invalidate(); }
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                if (hover != 0) { hover = 0; Invalidate(); }
            }

            protected override void OnMouseClick(MouseEventArgs e)
            {
                base.OnMouseClick(e);
                if (canRate && e.Button == MouseButtons.Left) Pick(Math.Max(1, Math.Min(5, e.X * 5 / Math.Max(1, Width) + 1)));
            }

            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }

            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D5) { Pick(e.KeyCode - Keys.D0); e.Handled = true; }
                else if (e.KeyCode >= Keys.NumPad1 && e.KeyCode <= Keys.NumPad5) { Pick(e.KeyCode - Keys.NumPad0); e.Handled = true; }
            }
        }

        private sealed class ModsSheet : ModSheet
        {
            internal const int Wide = 744, Tall = 782, Across = 3, Down = 2, Cards = Across * Down, CardWide = 222, CardStep = 233, CardTop = 140, CardTall = 284;
            private readonly ModPreview[] previews = new ModPreview[Cards];
            private readonly Label[] titles = new Label[Cards], authors = new Label[Cards], abouts = new Label[Cards], metas = new Label[Cards], counts = new Label[Cards], stats = new Label[Cards];
            private readonly ToolTip details = new ToolTip();
            private readonly ModStars[] stars = new ModStars[Cards];
            private readonly Key[] installs = new Key[Cards], views = new Key[Cards];
            private readonly Key[] filters = new Key[ModDirectory.Kinds.Length];
            private readonly Key[] sorts = new Key[ModDirectory.Sorts.Length];
            private readonly Entry search;
            private readonly Label status, empty, page;
            private readonly System.Windows.Forms.Timer statusTimer = new System.Windows.Forms.Timer();
            private readonly Key back, next;
            private readonly Dictionary<string, Image> pictures = new Dictionary<string, Image>();
            private readonly HashSet<string> asked = new HashSet<string>();
            private List<ModListing> listings = new List<ModListing>(), shown = new List<ModListing>();
            private int filter, first, ticket, order;
            private bool installing, statsLive;
            private ReadmeSheet reading;

            internal ModsSheet(Mainframe owner, float zoom) : base(owner, zoom, "Mods directory", "MODS DIRECTORY >", Wide, Tall)
            {
                Words("Every mod is checked for malware before it goes up. Code mods and plug-ins still ask before they run.", 28, 52, 688, 16, Small(), Faint);
                search = new Entry();
                search.Bounds = Box(28, 74, 270, 26);
                search.Cue = "Search name, author or description";
                search.Box.AccessibleName = "Search the mods directory";
                search.Box.AccessibleDescription = "Search mods";
                search.Box.TextChanged += delegate { first = 0; Fill(); };
                Controls.Add(search);
                for (int i = 0; i < filters.Length; i++)
                {
                    int kind = i;
                    filters[i] = Make(ModDirectory.Kinds[i], 306 + i * 68, 76, 64, 22, delegate { first = 0; filter = kind; Fill(); });
                    filters[i].AccessibleName = "Show " + ModDirectory.Kinds[i].ToLowerInvariant() + " in the mods directory";
                    filters[i].AccessibleDescription = "Mod filter";
                }
                Words("SORT BY", 28, 109, 70, 16, Small(), Faint);
                for (int i = 0; i < sorts.Length; i++)
                {
                    int pick = i;
                    sorts[i] = Make(ModDirectory.Sorts[i], 476 + i * 82, 106, 76, 22, delegate { first = 0; order = pick; Fill(); });
                    sorts[i].AccessibleName = "Sort the mods directory by " + ModDirectory.Sorts[i].ToLowerInvariant();
                    sorts[i].AccessibleDescription = "Mod sort";
                }
                for (int i = 0; i < Cards; i++)
                {
                    int card = i, x = 28 + CardStep * (i % Across), y = CardTop + CardTall * (i / Across);
                    previews[i] = new ModPreview();
                    previews[i].Bounds = Box(x, y, CardWide, 110);
                    previews[i].Font = Small();
                    previews[i].Click += delegate { ShowPicture(card); };
                    Controls.Add(previews[i]);
                    titles[i] = Words("", x, y + 114, CardWide, 20, Type(10.5f * zoom, true), White);
                    authors[i] = Words("", x, y + 136, CardWide, 16, Small(), Cyan);
                    abouts[i] = Words("", x, y + 156, CardWide, 34, Type(9f * zoom), Faint);
                    metas[i] = Words("", x, y + 194, CardWide, 16, Small(), Faint);
                    stars[i] = new ModStars();
                    counts[i] = Words("", x, y + 210, CardWide, 16, Small(), Faint);
                    stars[i].Bounds = Box(x, y + 228, 78, 16);
                    stars[i].AccessibleDescription = "Rate mod";
                    stars[i].Picked += delegate(int picked) { Rate(card, picked); };
                    Controls.Add(stars[i]);
                    stats[i] = Words("", x + 84, y + 228, CardWide - 84, 16, Small(), Faint);
                    installs[i] = Make("Install", x, y + 248, 108, 24, delegate { Install(card); });
                    installs[i].AccessibleDescription = "Install mod";
                    views[i] = Make("View", x + 114, y + 248, 108, 24, delegate { View(card); });
                    views[i].AccessibleDescription = "View mod";
                }
                back = Make("Back", 28, 710, 60, 22, delegate { first -= Cards; Fill(); });
                page = Words("", 272, 712, 200, 18, Font, Faint);
                page.TextAlign = ContentAlignment.MiddleCenter;
                next = Make("Next", 656, 710, 60, 22, delegate { first += Cards; Fill(); });
                empty = Words("", 28, 280, 688, 24, Font, Faint);
                empty.TextAlign = ContentAlignment.MiddleCenter;
                status = Words("", 28, 738, 688, 36, Font, Faint);
                statusTimer.Tick += delegate { statusTimer.Stop(); status.Text = ""; };
                Key grow = new Key();
                grow.Bounds = Box(Wide - 84, 20, 26, 22);
                grow.Glyph = 3;
                grow.AccessibleName = "Full screen";
                grow.Click += delegate { Enlarge(); };
                details.SetToolTip(grow, "Full screen (F11)");
                Controls.Add(grow);
                Frame.Fit(this);
                Fill();
            }

            protected override void Enlarge() { Frame.FullMods(!Full); }

            // A sheet built for full screen (or back from it) takes over what this one showed, pictures and all.
            internal void Take(ModsSheet old)
            {
                listings = old.listings;
                statsLive = old.statsLive;
                filter = old.filter;
                order = old.order;
                foreach (KeyValuePair<string, Image> kept in old.pictures) pictures[kept.Key] = kept.Value;
                old.pictures.Clear();
                asked.UnionWith(pictures.Keys);
                search.Box.Text = old.search.Box.Text;
                first = old.first;
                Fill();
                if (listings.Count == 0) LoadMods();
            }

            // A mod's picture, big, over its screen: a click anywhere or Esc closes it.
            private void ShowPicture(int card)
            {
                ModListing listing = At(card);
                Image picture = previews[card].Image;
                if (listing == null || picture == null) return;
                PictureSheet big = new PictureSheet(picture, listing.Title + (listing.Author.Length > 0 ? "  by " + listing.Author : ""), previews[card].Size, Bounds, Zoom, ScaleOf(this));
                big.Show(this);
            }

            private void Says(string text, bool problem)
            {
                statusTimer.Stop();
                status.Text = text;
                status.ForeColor = problem ? Rose : Cyan;
                if (!string.IsNullOrEmpty(text))
                {
                    statusTimer.Interval = problem ? 10000 : 5000;
                    statusTimer.Start();
                }
            }

            private ModListing At(int card) { int at = first + card; return at < shown.Count ? shown[at] : null; }

            private bool Have(ModListing listing)
            {
                return Frame.capri.ModList.All.Exists(installed => string.Equals(installed.File.Id, listing.Id, StringComparison.OrdinalIgnoreCase));
            }

            internal void LoadMods()
            {
                int mine = ++ticket;
                Says("Looking in the mods directory...", false);
                Fill();
                Run(delegate
                {
                    List<ModListing> found = null;
                    string problem = null, trouble = null;
                    try { found = ModDirectory.Browse(out trouble); }
                    catch (Exception error) { problem = ModDirectory.Trouble(error); }
                    Back(delegate { if (mine == ticket) Showing(found, problem ?? trouble, mine); });
                });
            }

            private void Showing(List<ModListing> found, string problem, int mine)
            {
                if (found == null)
                {
                    Fill();
                    Says(listings.Count > 0 ? problem + " Showing the list from before." : problem, true);
                    return;
                }
                listings = found;
                statsLive = false;
                Fill();
                if (problem != null) Says(problem, true);
                else if (listings.Count == 0) { Says("No mods in the directory yet.", false); return; }
                else
                {
                    statusTimer.Stop();
                    status.Text = "";
                }
                // Marks the cards of installed mods with a newer copy, without saying anything on her mods page.
                Frame.LookForUpdates(true);
                Run(delegate
                {
                    Dictionary<string, ModStats> read = null;
                    try { read = ModDirectory.Stats(); }
                    catch (Exception) { }
                    Back(delegate
                    {
                        if (mine != ticket || read == null) return;
                        statsLive = true;
                        ModDirectory.Apply(listings, read);
                        Fill();
                    });
                });
            }

            private void AskForPicture(ModListing listing)
            {
                string sha = listing.PreviewSha;
                if (sha == null || !asked.Add(sha)) return;
                Run(delegate
                {
                    Image picture = null;
                    try { picture = ModDirectory.Picture(ModDirectory.Preview(listing, ModDirectory.PreviewFolder)); }
                    catch (Exception) { }
                    if (picture == null) return;
                    Back(delegate { pictures[sha] = picture; Fill(); });
                });
            }

            private void Fill()
            {
                shown = ModDirectory.Sort(ModDirectory.Filter(listings, search.Box.Text, filter), order);
                first = Math.Max(0, Math.Min(first, (Math.Max(0, shown.Count - 1) / Cards) * Cards));
                empty.Visible = shown.Count == 0;
                empty.Text = listings.Count == 0 ? "Nothing to show from the mods directory." : "No mods match that.";
                for (int i = 0; i < filters.Length; i++)
                {
                    filters[i].Accent = i == filter ? Cyan : Faint;
                    filters[i].Invalidate();
                }
                for (int i = 0; i < sorts.Length; i++)
                {
                    sorts[i].Accent = i == order ? Cyan : Faint;
                    sorts[i].Invalidate();
                }
                for (int i = 0; i < Cards; i++)
                {
                    ModListing listing = At(i);
                    bool on = listing != null;
                    previews[i].Visible = titles[i].Visible = metas[i].Visible = installs[i].Visible = views[i].Visible = on;
                    authors[i].Visible = on && listing.Author.Length > 0;
                    abouts[i].Visible = on && listing.About.Length > 0;
                    stars[i].Visible = stats[i].Visible = counts[i].Visible = on && statsLive;
                    if (!on) continue;
                    bool have = Have(listing), update = have && Frame.HasUpdate(listing.Id);
                    AskForPicture(listing);
                    Image picture;
                    previews[i].Image = listing.PreviewSha != null && pictures.TryGetValue(listing.PreviewSha, out picture) ? picture : null;
                    previews[i].AccessibleName = listing.Title + " preview";
                    titles[i].Text = listing.Title;
                    authors[i].Text = listing.Author.Length > 0 ? "by " + listing.Author : "";
                    abouts[i].Text = listing.About;
                    titles[i].AccessibleDescription = listing.About;
                    details.SetToolTip(previews[i], listing.Title + (listing.Author.Length > 0 ? "\nby " + listing.Author : "") + (listing.About.Length > 0 ? "\n" + listing.About : ""));
                    metas[i].Text = listing.Kind + " " + Math.Max(1, listing.Size / 1024) + " KB." + (update ? " Update available." : have ? " Installed." : "");
                    metas[i].ForeColor = update ? Cyan : Faint;
                    stars[i].Value = listing.Rating;
                    stars[i].CanRate = statsLive && have;
                    stars[i].AccessibleName = "Rate " + listing.Title + ", " + (listing.Votes == 0 ? "no ratings yet" : listing.Rating.ToString("0.0") + " stars") + (have ? ". Press 1 to 5." : "");
                    stats[i].Text = ModDirectory.RatingLine(listing);
                    counts[i].Text = ModDirectory.DownloadLine(listing);
                    installs[i].Text = update ? "Update" : have ? "Reinstall" : "Install";
                    installs[i].Enabled = !installing;
                    installs[i].AccessibleName = (update ? "Update " : have ? "Reinstall " : "Install ") + listing.Title;
                    installs[i].Invalidate();
                    views[i].AccessibleName = "View " + listing.Title;
                }
                bool pages = shown.Count > Cards;
                back.Visible = next.Visible = page.Visible = pages;
                back.Enabled = first > 0;
                next.Enabled = first + Cards < shown.Count;
                page.Text = "Page " + (first / Cards + 1) + " of " + (Math.Max(0, shown.Count - 1) / Cards + 1);
            }

            private void Install(int card)
            {
                ModListing listing = At(card);
                if (installing || listing == null) return;
                installing = true;
                ModListing waiting = Have(listing) ? Frame.UpdateFor(listing.Id) : null;
                bool update = waiting != null;
                string ready = update && waiting.Fetched != null && File.Exists(waiting.Fetched) ? waiting.Fetched : null;
                if (ready != null) waiting.Fetched = null;
                Says((update ? "Updating " : "Downloading ") + listing.Title + "...", false);
                Fill();
                string under = Path.Combine(Path.GetTempPath(), "capri-mod-downloads");
                Run(delegate
                {
                    string file = ready, problem = null;
                    if (file == null)
                    {
                        try { file = ModDirectory.Download(listing, under); }
                        catch (Exception error) { problem = DirectoryProblem(error, "Couldn't download that mod: "); }
                    }
                    try { Back(delegate { Finish(listing, file, problem, update); }); }
                    finally { if (IsDisposed && file != null) ModDirectory.Clean(file); }
                });
            }

            private void Finish(ModListing listing, string file, string problem, bool update)
            {
                installing = false;
                if (file == null)
                {
                    Fill();
                    Says(problem, true);
                    return;
                }
                bool done;
                try { done = update ? Frame.UpdateMod(file, listing.Id) : Frame.ImportMod(file); }
                finally { ModDirectory.Clean(file); }
                Fill();
                Says(Frame.modStatus.Text, !done && Frame.modStatus.ForeColor == Rose);
                // An update isn't a new download, so only installs and reinstalls are counted.
                if (!done || update) return;
                Run(delegate
                {
                    try { ModDirectory.CountDownload(listing.Folder); }
                    catch (Exception) { }
                });
            }

            private void Rate(int card, int picked)
            {
                ModListing listing = At(card);
                if (listing == null) return;
                Says("Saving your rating...", false);
                Run(delegate
                {
                    ModStats saved = null;
                    string problem = null;
                    try { saved = ModDirectory.Rate(listing.Folder, picked); }
                    catch (Exception error) { problem = DirectoryProblem(error, "Couldn't save your rating: "); }
                    Back(delegate
                    {
                        if (saved == null) { Says(problem, true); return; }
                        listing.Downloads = saved.Downloads;
                        listing.Rating = saved.Rating;
                        listing.Votes = saved.Votes;
                        Fill();
                        Says("You gave " + listing.Title + " " + picked + (picked == 1 ? " star." : " stars."), false);
                    });
                });
            }

            // One mod's README at a time, over the mods window. It isn't a dialog, so she and the cards stay usable while it's
            // open, and viewing another mod swaps it.
            private void View(int card)
            {
                ModListing listing = At(card);
                if (listing == null) return;
                Frame.Settle();
                if (reading != null && !reading.IsDisposed) reading.Close();
                reading = new ReadmeSheet(Frame, Zoom, listing);
                reading.Inline = Inline;
                reading.Show(Frame);
                reading.BringToFront();
                if (Frame.IsHandleCreated && Frame.Visible) Frame.Invalidate(true);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    if (reading != null && !reading.IsDisposed) reading.Close();
                    ticket++;
                    statusTimer.Stop();
                    statusTimer.Dispose();
                    foreach (Image picture in pictures.Values) picture.Dispose();
                    pictures.Clear();
                    details.Dispose();
                }
                base.Dispose(disposing);
            }

            // Her mods page found or got updates, so the cards' Update and Reinstall change.
            internal void Refill() { Fill(); }

            internal string StatusShown { get { return status.Text; } }
            internal string EmptyShown { get { return empty.Visible ? empty.Text : null; } }
            internal string PageShown { get { return page.Visible ? page.Text : null; } }
            internal int ShownCount { get { return shown.Count; } }
            internal string TitleOf(int card) { return titles[card].Visible ? titles[card].Text : null; }
            internal string AuthorOf(int card) { return authors[card].Visible ? authors[card].Text : null; }
            internal string AboutOf(int card) { return abouts[card].Visible ? abouts[card].Text : null; }
            internal string MetaOf(int card) { return metas[card].Text; }
            internal string StatsOf(int card) { return stats[card].Visible ? stats[card].Text + " \u00B7 " + counts[card].Text : null; }
            internal string InstallTextOf(int card) { return installs[card].Text; }
            internal bool PictureOn(int card) { return previews[card].Image != null; }
            internal bool CanRateCard(int card) { return stars[card].Visible && stars[card].CanRate; }
            internal bool Across3 { get { return titles[0].Top == titles[2].Top && titles[0].Left < titles[1].Left && titles[1].Left < titles[2].Left && titles[3].Top > titles[0].Top; } }
            internal bool Filtered(int kind) { return filters[kind].Accent == Cyan; }
            internal bool Sorted(int order) { return sorts[order].Accent == Cyan; }
            internal void PressNext() { next.PerformClick(); }
            internal void PressFilter(int kind) { filters[kind].PerformClick(); }
            internal void PressSort(int order) { sorts[order].PerformClick(); }
            internal void Type2(string text) { search.Box.Text = text; }
            internal void PressInstall(int card) { Install(card); }
            internal void PressStars(int card, int picked) { stars[card].Pick(picked); }
        }

        // View on a mods window card (issue #221): the mod's name, author and kind over the first few useful lines of its
        // README, or its description when it has none or GitHub doesn't answer in time. Learn more opens its folder on GitHub.
        private sealed class ReadmeSheet : ModSheet
        {
            internal const int Wide = 520, Tall = 376;
            private readonly ModListing listing;
            private readonly Label body, status;

            internal ReadmeSheet(Mainframe owner, float zoom, ModListing listing) : base(owner, zoom, "View mod", "VIEW MOD >", Wide, Tall)
            {
                this.listing = listing;
                Words(listing.Title, 28, 52, 464, 22, Type(11.5f * zoom, true), White);
                Words(string.IsNullOrEmpty(listing.Author) ? "" : "by " + listing.Author, 28, 76, 464, 16, Small(), Cyan);
                Words(listing.Kind + " " + Math.Max(1, listing.Size / 1024) + " KB.", 28, 94, 464, 16, Small(), Faint);
                body = Words("", 28, 120, 464, 200, Font, White);
                Key more = Make("Learn more", 28, 332, 130, 26, delegate { Open(); });
                more.Accent = Cyan;
                more.Loud = true;
                status = Words("", 166, 336, 326, 18, Small(), Rose);
                Frame.Fit(this);
            }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                // A README read earlier this session, or a mod without one, shows straight away.
                List<string> kept = ModDirectory.ReadmeKept(listing);
                if (kept != null || listing.ReadmeName == null) { ShowLines(kept); return; }
                body.Text = "Reading its README...";
                body.ForeColor = Faint;
                Run(delegate
                {
                    List<string> lines = null;
                    try { lines = ModDirectory.Readme(listing); }
                    catch (Exception) { }
                    Back(delegate { ShowLines(lines); });
                });
            }

            private void ShowLines(List<string> lines)
            {
                FromReadme = lines != null && lines.Count > 0;
                body.Text = FromReadme ? string.Join("\n", lines.ToArray()) : string.IsNullOrEmpty(listing.About) ? "This mod has no description yet." : listing.About;
                body.ForeColor = White;
            }

            private void Open()
            {
                try { using (Process.Start(PageShown)) { } }
                catch (Exception error)
                {
                    if (!(error is IOException || error is UnauthorizedAccessException || error is System.ComponentModel.Win32Exception)) throw;
                    status.Text = "Couldn't open that page: " + error.Message;
                }
            }

            internal string BodyShown { get { return body.Text; } }
            internal bool FromReadme { get; private set; }
            internal string PageShown { get { return ModDirectory.Page + "/tree/HEAD/mods/" + listing.Folder; } }
        }

        private sealed class PublishSheet : ModSheet
        {
            internal const int Wide = 520, Tall = 416;
            private readonly Mod mod;
            private readonly Label status, previewName;
            private readonly TextBox userBox, aboutBox;
            private readonly Key submitBtn, pickBtn, clearBtn;
            private string previewPath, prUrl;
            internal readonly string Steps;

            internal PublishSheet(Mainframe owner, float zoom, Mod mod) : base(owner, zoom, "Publish mod", "PUBLISH MOD >", Wide, Tall)
            {
                this.mod = mod;
                Steps = ModDirectory.PublishSteps(mod);
                // Installed packs share a directory. A neighbouring preview.png can belong to anyone.
                Words("Share " + mod.File.Name + " in a public GitHub pull request", 28, 50, 464, 18, Font, White);
                Words(mod.Pack != null ? "Includes pack art, personality, greetings and voice settings." : "Includes the mod file and any preview you pick. No account needed.", 28, 70, 464, 18, Small(), Faint);

                Words("Your username (shown as unverified)", 28, 100, 464, 16, Small(), Faint);
                userBox = MakeInput(mod.File.Author ?? "", 28, 118, 464, 24);

                Words("Short description (optional)", 28, 152, 464, 16, Small(), Faint);
                aboutBox = MakeInput(mod.File.Description ?? "", 28, 170, 464, 24);

                Words("Preview picture (optional, 16:9 PNG/JPG)", 28, 204, 464, 16, Small(), Faint);
                pickBtn = Make("Pick preview...", 28, 224, 130, 26, delegate { PickPreview(); });
                previewName = Words("None selected", 166, 229, 236, 18, Small(), Faint);
                clearBtn = Make("Remove", 412, 224, 80, 26, delegate { SetPreview(null); });
                clearBtn.AccessibleName = "Remove preview from this submission";
                clearBtn.Enabled = false;

                submitBtn = Make("Submit to Marketplace", 28, 264, 200, 28, delegate { SubmitOrOpen(); });
                submitBtn.Accent = Cyan;
                submitBtn.Loud = true;

                Words("Or submit with your own GitHub account for verified author credit:", 28, 306, 464, 16, Small(), Faint);
                Make("Fork capri-mods", 28, 326, 148, 26, delegate { Open(ModDirectory.Page + "/fork", null); });
                Make("Show my mod file", 184, 326, 152, 26, delegate { Open("explorer.exe", "/select,\"" + mod.Path + "\""); });

                status = Words("", 28, 362, 464, 34, Small(), Rose);
                Frame.Fit(this);
            }

            private TextBox MakeInput(string text, int x, int y, int w, int h)
            {
                TextBox box = new TextBox
                {
                    Text = text ?? "",
                    Location = new Point(x, y),
                    Size = new Size(w, h),
                    BackColor = Color.FromArgb(24, 14, 22),
                    ForeColor = White,
                    BorderStyle = BorderStyle.FixedSingle,
                    Font = Font
                };
                Controls.Add(box);
                return box;
            }

            private void PickPreview()
            {
                using (OpenFileDialog dlg = new OpenFileDialog { Title = "Pick mod preview image", Filter = "Images (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK) SetPreview(dlg.FileName);
                }
            }

            internal bool HasPreview { get { return !string.IsNullOrEmpty(previewPath); } }

            internal void SetPreview(string path)
            {
                previewPath = path;
                previewName.Text = HasPreview ? Path.GetFileName(path) : "None selected";
                previewName.ForeColor = HasPreview ? White : Faint;
                clearBtn.Enabled = HasPreview;
            }

            private void SubmitOrOpen()
            {
                if (!string.IsNullOrEmpty(prUrl)) { Open(prUrl, null); return; }
                string user = (userBox.Text ?? "").Trim();
                string about = (aboutBox.Text ?? "").Trim();
                if (user.Length < 2)
                {
                    status.ForeColor = Rose;
                    status.Text = "Enter a username (at least 2 characters) before submitting.";
                    return;
                }
                submitBtn.Enabled = false;
                pickBtn.Enabled = false;
                clearBtn.Enabled = false;
                userBox.ReadOnly = aboutBox.ReadOnly = true;
                status.ForeColor = Cyan;
                status.Text = "Uploading mod and opening pull request for review...";
                string preview = previewPath;
                Run(delegate
                {
                    ModDirectory.ModSubmitResult res = ModDirectory.SubmitDirect(mod, user, about, preview);
                    Back(delegate
                    {
                        submitBtn.Enabled = true;
                        pickBtn.Enabled = !res.Ok;
                        clearBtn.Enabled = !res.Ok && HasPreview;
                        userBox.ReadOnly = aboutBox.ReadOnly = res.Ok;
                        if (res.Ok)
                        {
                            prUrl = res.PrUrl;
                            submitBtn.Text = "Open Review PR #" + res.PrNumber;
                            status.ForeColor = Cyan;
                            status.Text = "Submitted! Pull request #" + res.PrNumber + " is queued for malware review.";
                        }
                        else
                        {
                            status.ForeColor = Rose;
                            status.Text = res.Message ?? "Couldn't submit mod right now.";
                        }
                    });
                });
            }

            private void Open(string what, string how)
            {
                try { using (how == null ? Process.Start(what) : Process.Start(what, how)) { } }
                catch (Exception error)
                {
                    if (!(error is IOException || error is UnauthorizedAccessException || error is System.ComponentModel.Win32Exception)) throw;
                    status.ForeColor = Rose;
                    status.Text = "Couldn't open that: " + error.Message;
                }
            }

            internal string ModPath { get { return mod.Path; } }
        }


    }
}
