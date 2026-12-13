using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class BlockVisionWindow : Form, LookWindow
    {
        private readonly Label status;
        private readonly Plate open, clear;
        private readonly ListBox found;
        private readonly VisionPreview preview;
        private BlockVision result;

        internal BlockVisionWindow()
        {
            Text = "Inspect image";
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
            Label title = BlockPlacerWindow.Line("Inspect image", CityLook.White);
            title.Font = Neon.Display(15);
            layout.Controls.Add(title, 0, 0);
            layout.SetColumnSpan(title, 2);
            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            open = BlockPlacerWindow.Button("Open image…", 110, Open, true);
            clear = BlockPlacerWindow.Button("Clear", 64, Clear, false);
            clear.Enabled = false;
            buttons.Controls.AddRange(new Control[] { open, clear, BlockPlacerWindow.Button("Model notices", 113, Notices, false) });
            layout.Controls.Add(buttons, 0, 1);
            layout.SetColumnSpan(buttons, 2);
            preview = new VisionPreview { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 0) };
            layout.Controls.Add(preview, 0, 2);
            found = new ListBox { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = CityLook.Field, ForeColor = CityLook.White, BorderStyle = BorderStyle.None, HorizontalScrollbar = true, AccessibleName = "Detected objects and words" };
            found.SelectedIndexChanged += delegate { preview.Highlight = found.SelectedIndex; preview.Invalidate(); };
            layout.Controls.Add(found, 1, 2);
            status = BlockPlacerWindow.Line("Open a PNG or JPEG to find objects and text on this PC.", CityLook.White);
            status.AccessibleRole = AccessibleRole.StatusBar;
            layout.Controls.Add(status, 0, 3);
            layout.SetColumnSpan(status, 2);
            Controls.Add(layout);
            ActiveControl = open;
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
            Clear();
            open.Enabled = false;
            status.Text = "Looking for objects and text…";
            try
            {
                BlockVision read = await Task.Run(delegate { return Brain.Off ? null : PlacerEyes.Scan(path); });
                if (IsDisposed || Disposing || Brain.Off)
                {
                    if (read != null) read.Dispose();
                    if (!IsDisposed && !Disposing) status.Text = "Image inspection stopped when No AI was turned on.";
                    return;
                }
                Present(read);
            }
            catch (FormatException error) { if (!IsDisposed) status.Text = error.Message; }
            catch (IOException) { if (!IsDisposed) status.Text = "Couldn't read the image file."; }
            catch (UnauthorizedAccessException) { if (!IsDisposed) status.Text = "Couldn't open that image file."; }
            catch (InvalidOperationException) { if (!IsDisposed) status.Text = "The previous image is still being checked. Try again in a moment."; }
            finally { if (!IsDisposed) open.Enabled = true; }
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
                found.Items.Add(item.Word ? "Text · " + item.Label : item.Label + " · " + item.Score.ToString("P0"));
            }
            string objectStatus = read.ObjectsReady ? objects + (objects == 1 ? " object" : " objects") : "Object detection unavailable on this PC";
            string textStatus = read.TextReady ? words + (words == 1 ? " word" : " words") : "Windows OCR unavailable";
            status.Text = objectStatus + " · " + textStatus + ".";
            clear.Enabled = true;
            preview.Invalidate();
        }

        private void Clear()
        {
            preview.Read = null;
            preview.Highlight = -1;
            found.Items.Clear();
            if (result != null) { result.Dispose(); result = null; }
            clear.Enabled = false;
            status.Text = "Open a PNG or JPEG to find objects and text on this PC.";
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
            if (disposing && result != null) { result.Dispose(); result = null; }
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
