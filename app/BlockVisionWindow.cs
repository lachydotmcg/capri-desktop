using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class BlockVisionWindow : Form, LookWindow
    {
        private readonly Label status;
        private readonly Plate open, clear, draft;
        private readonly ListBox found;
        private readonly VisionPreview preview;
        private readonly System.Windows.Forms.Timer permission;
        private readonly Func<bool> screenAllowed;
        private Bitmap firstFrame;
        private CancellationTokenSource active;
        private bool fromWindow;
        private BlockVision result;
        internal string DraftRequested { get; private set; }

        internal BlockVisionWindow(bool useInChat = false, Bitmap frame = null, Func<bool> screenAllowed = null)
        {
            firstFrame = frame;
            this.screenAllowed = screenAllowed;
            Text = frame == null ? "Inspect image" : "Inspect window";
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(780, 540);
            MinimumSize = new Size(610, 410);
            ShowInTaskbar = false;
            BackColor = CityLook.Ground;
            ForeColor = CityLook.White;
            Font = Neon.Type(10f);

            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 2, Padding = new Padding(16) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 72));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            Label title = BlockPlacerWindow.Line(Text, CityLook.White);
            title.Font = Neon.Display(15);
            layout.Controls.Add(title, 0, 0);
            layout.SetColumnSpan(title, 2);
            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            open = BlockPlacerWindow.Button("Open image…", 110, Open, true);
            clear = BlockPlacerWindow.Button("Clear", 64, Clear, false);
            draft = BlockPlacerWindow.Button("Use guesses in chat", 148, UseDraft, false);
            clear.Enabled = false;
            draft.Enabled = false;
            buttons.Controls.AddRange(new Control[] { open, clear, BlockPlacerWindow.Button("Model notices", 113, Notices, false) });
            if (useInChat) buttons.Controls.Add(draft);
            else draft.Dispose();
            layout.Controls.Add(buttons, 0, 1);
            layout.SetColumnSpan(buttons, 2);
            preview = new VisionPreview { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 0) };
            layout.Controls.Add(preview, 0, 2);
            found = new ListBox { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = CityLook.Field, ForeColor = CityLook.White, BorderStyle = BorderStyle.None, HorizontalScrollbar = true, AccessibleName = "Detected objects and words" };
            found.SelectedIndexChanged += delegate { preview.Highlight = found.SelectedIndex; preview.Invalidate(); };
            layout.Controls.Add(found, 1, 2);
            status = BlockPlacerWindow.Line(frame == null ? "Open a PNG or JPEG to find objects and text on this PC." : "Capri checks the visible part of the foreground window once.", CityLook.White);
            status.AccessibleRole = AccessibleRole.StatusBar;
            layout.Controls.Add(status, 0, 3);
            layout.SetColumnSpan(status, 2);
            Controls.Add(layout);
            ActiveControl = open;
            if (frame != null)
            {
                permission = new System.Windows.Forms.Timer { Interval = 200 };
                permission.Tick += delegate
                {
                    if (fromWindow && !CanUseScreen()) { Clear(); status.Text = "Screen inspection ended when access changed."; }
                };
                Shown += StartWindowCheck;
            }
        }

        private async void Open()
        {
            if (Brain.Off) { status.Text = "Image inspection is paused while No AI is on."; return; }
            string path;
            using (OpenFileDialog file = new OpenFileDialog())
            {
                file.Title = "Choose an image to inspect on this PC";
                file.Filter = "PNG and JPEG images (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg";
                file.RestoreDirectory = true;
                if (file.ShowDialog(this) != DialogResult.OK || Brain.Off) return;
                path = file.FileName;
            }
            await Check(delegate(Func<bool> current) { return PlacerEyes.CheckFile(path, current); }, false);
        }

        private async void StartWindowCheck(object sender, EventArgs e)
        {
            Bitmap frame = firstFrame;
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
            open.Enabled = false;
            clear.Text = clear.AccessibleName = "Cancel";
            clear.Enabled = true;
            status.Text = window ? "Checking the foreground window once…" : "Looking for objects and text…";
            try
            {
                BlockVision read = await Task.Run(delegate { return scan(current); });
                if (IsDisposed || Disposing || !current())
                {
                    read.Dispose();
                    return;
                }
                Present(read);
            }
            catch (OperationCanceledException) { if (!IsDisposed && !ticket.IsCancellationRequested) status.Text = "Inspection ended when access changed."; }
            catch (FormatException error) { if (!IsDisposed) status.Text = error.Message; }
            catch (IOException) { if (!IsDisposed) status.Text = "Couldn't read the image file."; }
            catch (UnauthorizedAccessException) { if (!IsDisposed) status.Text = "Couldn't open that image file."; }
            catch (InvalidOperationException) { if (!IsDisposed) status.Text = "The previous image is still being checked. Try again in a moment."; }
            finally
            {
                if (active == check) active = null;
                check.Dispose();
                if (!IsDisposed)
                {
                    open.Enabled = true;
                    clear.Text = clear.AccessibleName = "Clear";
                    clear.Enabled = result != null;
                }
            }
        }

        internal void Present(BlockVision read)
        {
            if (read == null) { status.Text = "Image inspection stopped when No AI was turned on."; return; }
            result = read;
            preview.Read = read;
            int words = 0, objects = 0;
            foreach (VisionBox item in read.Boxes)
            {
                if (item.Word) words++; else objects++;
                found.Items.Add(item.Word ? "Text · " + item.Label : item.Label + " · " + item.Score.ToString("P0") + " score");
            }
            string objectStatus = read.ObjectsReady ? objects + (objects == 1 ? " object guess" : " object guesses") : "Object detection unavailable on this PC";
            string textStatus = read.TextReady ? words + (words == 1 ? " word" : " words") : "Windows OCR unavailable";
            status.Text = objectStatus + (fromWindow ? "" : " · " + textStatus) + ". Labels and scores can be wrong." + (draft.IsDisposed ? "" : " A chat draft contains the guesses only.");
            clear.Enabled = true;
            if (!draft.IsDisposed) draft.Enabled = PlacerEyes.Draft(read) != null;
            preview.Invalidate();
        }

        private void UseDraft()
        {
            if (Brain.Off || fromWindow && !CanUseScreen()) { Clear(); return; }
            DraftRequested = PlacerEyes.Draft(result);
            if (DraftRequested != null) Close();
        }

        protected override bool ProcessCmdKey(ref Message message, Keys key)
        {
            if (key == Keys.Escape) { if (active != null && !active.IsCancellationRequested) Clear(); else Close(); return true; }
            return base.ProcessCmdKey(ref message, key);
        }

        private void Clear()
        {
            bool canceled = active != null && !active.IsCancellationRequested;
            if (canceled) active.Cancel();
            fromWindow = false;
            if (permission != null) permission.Stop();
            preview.Read = null;
            preview.Highlight = -1;
            found.Items.Clear();
            if (result != null) { result.Dispose(); result = null; }
            clear.Enabled = false;
            if (!draft.IsDisposed) draft.Enabled = false;
            status.Text = canceled ? "Inspection canceled." : "Open a PNG or JPEG to find objects and text on this PC.";
            preview.Invalidate();
        }

        private void Notices()
        {
            string credits = "Vision adapted from YunoTheAlien’s DesktopNeon.\r\n\r\n" + PlacerEyes.Notices();
            using (Form notice = new Form())
            {
                notice.Text = "Vision model notices";
                notice.StartPosition = FormStartPosition.CenterParent;
                notice.ShowInTaskbar = false;
                notice.ClientSize = new Size(650, 460);
                notice.MinimumSize = new Size(400, 270);
                notice.BackColor = CityLook.Ground;
                notice.Font = Font;
                notice.Padding = new Padding(12);
                TextBox text = new TextBox { Text = credits, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = CityLook.Field, ForeColor = CityLook.White, AccessibleName = "Vision model licence and credit" };
                Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 42 };
                Plate close = BlockPlacerWindow.Button("Close", 78, notice.Close, false);
                close.Location = new Point(0, 8);
                notice.CancelButton = close;
                footer.Controls.Add(close);
                notice.Controls.Add(text);
                notice.Controls.Add(footer);
                notice.ShowDialog(this);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (active != null) active.Cancel();
                if (permission != null) permission.Dispose();
                if (result != null) { result.Dispose(); result = null; }
                if (firstFrame != null) { firstFrame.Dispose(); firstFrame = null; }
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class VisionPreview : Control
    {
        internal BlockVision Read;
        internal int Highlight = -1;

        internal VisionPreview()
        {
            BackColor = CityLook.Field;
            AccessibleName = "Selected image with detection outlines";
            AccessibleRole = AccessibleRole.Graphic;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Read == null)
            {
                TextRenderer.DrawText(e.Graphics, "No image selected", Font, ClientRectangle, CityLook.Faint, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            float scale = Math.Min((float)Width / Read.Image.Width, (float)Height / Read.Image.Height);
            float w = Read.Image.Width * scale, h = Read.Image.Height * scale;
            RectangleF area = new RectangleF((Width - w) / 2, (Height - h) / 2, w, h);
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            e.Graphics.DrawImage(Read.Image, area);
            using (Pen objectLine = new Pen(CityLook.Cyan, 2))
            using (Pen wordLine = new Pen(Color.Gold, 2))
            using (Pen selected = new Pen(Color.White, 3))
            {
                for (int i = 0; i < Read.Boxes.Count; i++)
                {
                    VisionBox item = Read.Boxes[i];
                    RectangleF box = item.Bounds;
                    Pen pen = i == Highlight ? selected : item.Word ? wordLine : objectLine;
                    e.Graphics.DrawRectangle(pen, area.X + box.X * scale, area.Y + box.Y * scale, box.Width * scale, box.Height * scale);
                }
            }
        }
    }
}
