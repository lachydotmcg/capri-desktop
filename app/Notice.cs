using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Media;
using System.Reflection;
using System.Windows.Forms;

namespace CapriDesktop
{
    // A note from Capri or her installer in her look, instead of Windows' grey box: its title in rose, or hot red when
    // something went wrong, the message under it and OK. Enter or Esc closes it, and Ctrl + C copies it like Windows' own.
    // Keys passed with it sit left of OK, sized to their names, and do their thing without closing it; focus goes back to OK.
    internal sealed class Notice : Form, LookWindow
    {
        private const int Wide = 440;
        private readonly string caption;
        private readonly string message;
        private readonly Label title;
        private readonly Label body;
        private readonly Plate ok;
        private readonly Plate[] extras;

        // The checks see the notice here, shown or not as they like, instead of waiting on it.
        internal static Action<Notice> Showing;

        internal static float Unit;
        private readonly float scale;

        // Shows a notice and waits for OK. If her own window can't show, Windows' box says it instead.
        internal static void Tell(IWin32Window owner, string message, string caption, bool error, params KeyValuePair<string, Action<Button>>[] keys)
        {
            Tell(owner, message, caption, error, message, keys);
        }

        // `plain` is what Windows' box says if hers can't show: it has only OK, so it mustn't point at her other keys.
        internal static void Tell(IWin32Window owner, string message, string caption, bool error, string plain, params KeyValuePair<string, Action<Button>>[] keys)
        {
            try
            {
                using (Notice notice = new Notice(message, caption, error, keys))
                {
                    if (owner == null) { notice.ShowInTaskbar = true; notice.StartPosition = FormStartPosition.CenterScreen; }
                    if (Showing != null) { Showing(notice); return; }
                    if (error) SystemSounds.Hand.Play(); else SystemSounds.Asterisk.Play();
                    notice.ShowDialog(owner);
                }
            }
            catch (Exception)
            {
                MessageBoxIcon icon = error ? MessageBoxIcon.Error : MessageBoxIcon.Information;
                if (owner == null) MessageBox.Show(plain, caption, MessageBoxButtons.OK, icon);
                else MessageBox.Show(owner, plain, caption, MessageBoxButtons.OK, icon);
            }
        }

        internal Notice(string message, string caption, bool error, params KeyValuePair<string, Action<Button>>[] keys)
        {
            this.message = message;
            this.caption = caption;
            Text = caption;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Neon.Ground;
            ForeColor = Neon.White;
            DoubleBuffered = true;
            float s = Unit > 0 ? Unit : DeviceDpi / 96f;
            scale = s;
            bool glass = GlassLook.On;
            Font = glass ? GlassLook.Mono(13f * s) : Neon.Type(10.5f);
            using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.Chip.ico")) if (source != null) Icon = new Icon(source);
            int inset = Px(26, s);
            int gap = Px(10, s);
            Font keyFont = glass ? GlassLook.Label(14f * s) : Neon.Type(10f, true);
            extras = new Plate[keys == null ? 0 : keys.Length];
            int row = Px(96, s);
            for (int i = 0; i < extras.Length; i++)
            {
                Plate key = new Plate();
                key.Text = keys[i].Key;
                key.AccessibleName = keys[i].Key;
                key.Accent = Neon.Rose;
                key.Font = keyFont;
                key.TabIndex = i;
                Action<Button> pressed = keys[i].Value;
                key.Click += delegate { if (pressed != null) pressed(key); ok.Focus(); };
                int ink = TextRenderer.MeasureText(glass ? key.Text.ToUpperInvariant() : key.Text, keyFont, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
                key.Size = new Size(Math.Max(Px(96, s), ink + Px(28, s) + (glass ? Px(1.4f * key.Text.Length, s) : 0)), Px(30, s));
                if (glass) Glassy(key, false, null, s);
                extras[i] = key;
                row += key.Width + gap;
            }
            int wide = Math.Max(Px(Wide, s), row + 2 * inset);
            title = new Neon.Caption();
            title.Text = caption.ToUpperInvariant();
            title.Font = glass ? GlassLook.Title(19f * s) : Neon.Display(15f);
            title.ForeColor = glass ? (error ? GlassLook.Red : GlassLook.Ink) : error ? Neon.Hot : Neon.Rose;
            title.AutoSize = true;
            title.Location = new Point(inset, Px(18, s));
            Controls.Add(title);
            body = new Neon.Caption();
            body.Text = message;
            body.Font = Font;
            body.ForeColor = glass ? GlassLook.White : Neon.White;
            body.MaximumSize = new Size(wide - 2 * inset, 0);
            body.AutoSize = true;
            body.Location = new Point(inset, title.Bottom + Px(12, s));
            Controls.Add(body);
            ok = new Plate();
            ok.Text = "OK";
            ok.Accent = Neon.Cyan;
            ok.Font = keyFont;
            ok.Size = new Size(Px(96, s), Px(30, s));
            if (glass) Glassy(ok, true, null, s);
            ok.Location = new Point(wide - inset - ok.Width, body.Bottom + Px(22, s));
            ok.DialogResult = DialogResult.OK;
            ok.TabIndex = extras.Length;
            Controls.Add(ok);
            int left = inset;
            foreach (Plate key in extras)
            {
                key.Location = new Point(left, ok.Top);
                left = key.Right + gap;
                Controls.Add(key);
            }
            AcceptButton = ok;
            CancelButton = ok;
            ClientSize = new Size(wide, ok.Bottom + Px(22, s));
            if (glass) GlassLook.Clip(this, s); else Neon.Clip(this, 16 * s, 6 * s);
        }

        private static int Px(float value, float s) { return (int)Math.Round(value * s); }

        internal static void Glassy(Plate key, bool primary, Color? tint, float s)
        {
            key.Skin = delegate(Graphics g, Plate plate)
            {
                GlassLook.Quality(g);
                GlassLook.Behind(g, plate, s);
                bool lit = plate.Over;
                RectangleF box = new RectangleF(0, 0, plate.Width - 1, plate.Height - 1);
                if (primary) GlassLook.Cta(g, box, Lingo.Of(plate.Text).ToUpperInvariant(), plate.Font, s, lit, tint);
                else GlassLook.Chip(g, box, Lingo.Of(plate.Text).ToUpperInvariant(), plate.Font, s, lit, tint);
                if (plate.Focused)
                {
                    GlassLook.Brackets(g, new RectangleF(1, 1, plate.Width - 3, plate.Height - 3), primary ? (tint ?? GlassLook.Cyan) : (tint ?? GlassLook.Coral), s * 0.7f);
                    using (Brush bar = new SolidBrush(GlassLook.White)) g.FillRectangle(bar, 6 * s, 0, plate.Width - 12 * s, Math.Max(2, 2 * s));
                }
            };
        }

        internal string Said { get { return title.Text + "\n" + body.Text; } }

        internal Button[] Extras { get { return extras; } }

        // Nothing clipped: the message is whole, and OK and every extra key sit under it, side by side, each name inside its key.
        internal bool Fits
        {
            get
            {
                if (body.PreferredSize.Height > body.Height || body.Right > ClientSize.Width || ok.Bottom > ClientSize.Height || ok.Top < body.Bottom) return false;
                int right = 0;
                foreach (Plate key in extras)
                {
                    Size ink = TextRenderer.MeasureText(key.Text, key.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    if (!ClientRectangle.Contains(key.Bounds) || key.Top < body.Bottom || key.Left < right || ink.Width > key.Width - Px(12, scale)) return false;
                    right = key.Right;
                }
                return right < ok.Left;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ok.Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.C)
            {
                try { Clipboard.SetText(caption + Environment.NewLine + Environment.NewLine + message); } catch (System.Runtime.InteropServices.ExternalException) { }
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        // It drags from anywhere that isn't the button.
        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (GlassLook.On) { GlassLook.Quality(e.Graphics); GlassLook.Ground(e.Graphics, ClientSize, scale); return; }
            Neon.Backdrop(e.Graphics, ClientSize, 210 * scale);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            float s = scale;
            if (GlassLook.On) { GlassLook.Rim(e.Graphics, ClientSize, s); return; }
            Neon.Frame(e.Graphics, ClientSize, s, 16 * s, 6 * s, 52 * s, 26 * s);
        }
    }

    // Copy error details and the Help page (Report a problem for a Store copy, as in her Help menu) for a notice about something
    // that failed. What was thrown goes only in the copy, with keys, her user folder, user name and PC name taken out.
    internal static class ProblemKeys
    {
        internal const string HelpPage = "https://capriai.app/help/";
        internal const string IssuesPage = "https://github.com/lachydotmcg/capri-desktop/issues";
        internal const string Next = "If it keeps happening, press Copy error details, then ";
        internal static Action<string> Copy = delegate(string text) { try { Clipboard.SetText(text); } catch (System.Runtime.InteropServices.ExternalException) { } };
        internal static Action<string> Open = delegate(string page) { try { Process.Start(page); } catch (System.ComponentModel.Win32Exception) { } };

        internal static string Then(bool store) { return store ? "Report a problem and paste them into a new report." : "Help page to find where to send them."; }

        internal static KeyValuePair<string, Action<Button>>[] For(string what, Exception error, bool store)
        {
            string details = Details(what, error);
            return new[]
            {
                new KeyValuePair<string, Action<Button>>("Copy error details", delegate(Button key) { Copy(details); key.Text = "Copied"; }),
                new KeyValuePair<string, Action<Button>>(store ? "Report a problem" : "Help page", delegate { Open(store ? IssuesPage : HelpPage); })
            };
        }

        internal static string Details(string what, Exception error)
        {
            string head = "Capri " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3) + (Packaged.Is ? " (Store)" : "") + " | " + what;
            string thrown;
            try { thrown = Clean(error.ToString()); }
            catch (Exception)
            {
                try { thrown = error.GetType().Name + ": " + Brain.Redacted(error.Message); }
                catch (Exception) { thrown = error.GetType().FullName; }
            }
            string logged = null;
            try { if (Brain.LogPath != null) logged = Clean(Logged()); }
            catch (Exception) { logged = "Capri's error log couldn't be read."; }
            return head + Environment.NewLine + thrown + (logged == null ? "" : Environment.NewLine + logged);
        }

        // The last 25 lines of errors.txt and every close it holds, keys taken out: what Copy error details pastes under its first line.
        internal static string Logged()
        {
            string[] lines = new string[0];
            try { if (Brain.LogPath != null && File.Exists(Brain.LogPath)) lines = File.ReadAllLines(Brain.LogPath); } catch (IOException) { }
            int from = Math.Max(0, lines.Length - 25);
            List<string> details = new List<string>();
            for (int i = 0; i < lines.Length; i++) if (i >= from || lines[i].Contains(" | closed | ")) details.Add(lines[i]);
            return details.Count == 0 ? "No errors logged." : string.Join(Environment.NewLine, Brain.Cleaned(details.ToArray()));
        }

        private static string Clean(string text)
        {
            string[] lines = Brain.Cleaned(text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None));
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            for (int i = 0; i < lines.Length; i++) lines[i] = CrashReports.Private(lines[i], home, Environment.UserName, Environment.MachineName);
            return string.Join(Environment.NewLine, lines);
        }
    }

    // A yes-or-no question in the same look as her notice, for the one Windows asked with a warning: its title in hot red
    // behind a red warning mark, the message under it, then Yes and No. No is picked, so Enter, Esc, the close key and
    // Alt+F4 all answer No, and Y or N answer like Windows' own box. A message taller than the screen scrolls inside it.
    internal sealed class Question : Form, LookWindow
    {
        private const int Wide = 440;
        private readonly string caption;
        private readonly string message;
        private readonly float s;
        private readonly bool glass;
        private readonly Font words;
        private readonly Font heading;
        private readonly Font keys;
        private readonly Label title;
        private readonly Lines body;
        private readonly Plate yes;
        private readonly Plate no;
        private readonly Plate close;

        // Asks and waits. Only Yes returns true. If her own window can't show, Windows' box asks instead, with No picked.
        internal static bool Ask(IWin32Window owner, string message, string caption)
        {
            DialogResult answer = DialogResult.None;
            try
            {
                Control near = owner as Control;
                using (Question question = new Question(message, caption, near != null && near.IsHandleCreated ? near.DeviceDpi / 96f : 0))
                {
                    question.Place(owner);
                    SystemSounds.Exclamation.Play();
                    answer = question.ShowDialog(owner);
                }
            }
            catch (Exception)
            {
                if (answer == DialogResult.None)
                {
                    if (owner == null) answer = MessageBox.Show(message, caption, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                    else answer = MessageBox.Show(owner, message, caption, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                }
            }
            return answer == DialogResult.Yes;
        }

        // Scale 0 takes her own screen's; the checks pass 1.25 or 1.5 to see her at other sizes on this one.
        internal Question(string message, string caption, float scale)
        {
            this.message = message;
            this.caption = caption;
            Text = caption;
            AccessibleName = caption;
            AccessibleRole = AccessibleRole.Dialog;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Neon.Ground;
            ForeColor = Neon.White;
            DoubleBuffered = true;
            s = scale > 0 ? scale : DeviceDpi / 96f;
            glass = GlassLook.On;
            words = glass ? (Font)GlassLook.Mono(13f * s).Clone() : Sized(Neon.Type(10.5f));
            heading = glass ? (Font)GlassLook.Title(19f * s).Clone() : Sized(Neon.Display(15f));
            keys = glass ? (Font)GlassLook.Label(14f * s).Clone() : Sized(Neon.Type(10f, true));
            Font = words;
            using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.Chip.ico")) if (source != null) Icon = new Icon(source);
            title = new Neon.Caption();
            title.Text = caption.ToUpperInvariant();
            title.AccessibleName = caption;
            title.Font = heading;
            title.ForeColor = glass ? GlassLook.Red : Neon.Hot;
            title.AutoSize = true;
            Controls.Add(title);
            body = new Lines(message, words, s);
            Controls.Add(body);
            TouchPanFilter.Pan(this, delegate(Point screen) { return Scrolls && body.RectangleToScreen(body.ClientRectangle).Contains(screen); },
                delegate(int pixels) { int was = body.Offset; body.ScrollBy(-pixels); return was - body.Offset; });
            yes = Key("Yes", Neon.Hot, DialogResult.Yes);
            no = Key("No", Neon.Cyan, DialogResult.No);
            if (glass) { Notice.Glassy(yes, false, GlassLook.Red, s); Notice.Glassy(no, true, null, s); }
            close = new Plate();
            close.Glyph = 2;
            if (glass) CloseMark(close);
            close.AccessibleName = "Close";
            close.TabStop = false;
            close.DialogResult = DialogResult.No;
            Controls.Add(close);
            AcceptButton = no;
            CancelButton = no;
            ActiveControl = no;
            Lay(Screen.PrimaryScreen.WorkingArea, Rectangle.Empty);
        }

        private Plate Key(string name, Color accent, DialogResult result)
        {
            Plate key = new Plate();
            key.Text = name;
            key.AccessibleName = name;
            key.Accent = accent;
            key.Font = keys;
            key.DialogResult = result;
            key.TabIndex = Controls.Count;
            Controls.Add(key);
            return key;
        }

        // Her fonts at their point sizes, held in pixels so the box can be drawn at a scale other than this screen's.
        private Font Sized(Font font)
        {
            using (font) return new Font(font.FontFamily, font.SizeInPoints * 96f / 72f * s, font.Style, GraphicsUnit.Pixel);
        }

        private int Px(float value) { return (int)Math.Round(value * s); }

        // Sizes the box to its words inside `area`, the working area of the screen it shows on, and centres it on `over`
        // (or on the area), never past the area's edges. A message too tall for the area scrolls, and the keys stay below it.
        internal void Lay(Rectangle area, Rectangle over)
        {
            int inset = Px(26), margin = Px(8);
            int wide = Math.Min(Px(Wide), Math.Max(Px(240), area.Width - 2 * margin));
            close.Bounds = new Rectangle(wide - Px(18) - Px(26), Px(16), Px(26), Px(22));
            int mark = Px(24);
            title.MaximumSize = new Size(Math.Max(1, close.Left - Px(10) - inset - mark), 0);
            title.Location = new Point(inset + mark, Px(18));
            int top = Math.Max(title.Bottom, close.Bottom) + Px(12);
            int keyWide = Px(96), keyTall = Px(30);
            int room = Math.Max(words.Height * 3, area.Height - 2 * margin - top - Px(22) - keyTall - Px(22));
            int wrap = wide - 2 * inset;
            int tall = body.Measure(wrap);
            if (tall > room)
            {
                wrap -= Px(14);
                tall = body.Measure(wrap);
            }
            body.Bounds = new Rectangle(inset, top, wide - 2 * inset, Math.Min(tall, room));
            body.Fill(wrap, tall);
            no.Bounds = new Rectangle(wide - inset - keyWide, body.Bottom + Px(22), keyWide, keyTall);
            yes.Bounds = new Rectangle(no.Left - Px(10) - keyWide, no.Top, keyWide, keyTall);
            ClientSize = new Size(wide, no.Bottom + Px(22));
            Rectangle centre = over.IsEmpty ? area : over;
            Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, centre.Left + (centre.Width - Width) / 2)), Math.Max(area.Top, Math.Min(area.Bottom - Height, centre.Top + (centre.Height - Height) / 2)));
            if (glass) GlassLook.Clip(this, s); else Neon.Clip(this, 16 * s, 6 * s);
            Invalidate(true);
        }

        private void CloseMark(Plate mark)
        {
            mark.Skin = delegate(Graphics g, Plate self)
            {
                GlassLook.Quality(g);
                GlassLook.Behind(g, mark, s);
                bool lit = mark.Over;
                float x = mark.Width / 2f, y = mark.Height / 2f;
                if (lit) using (GraphicsPath slab = GlassLook.Cut(new RectangleF(0, 0, mark.Width - 1, mark.Height - 1), 0, 0, 4 * s, 0)) using (Brush fill = new SolidBrush(Color.FromArgb(70, GlassLook.Border))) g.FillPath(fill, slab);
                using (Pen pen = new Pen(lit ? GlassLook.Red : GlassLook.Dim, 1.5f * s))
                {
                    g.DrawLine(pen, x - 4.5f * s, y - 4.5f * s, x + 4.5f * s, y + 4.5f * s);
                    g.DrawLine(pen, x - 4.5f * s, y + 4.5f * s, x + 4.5f * s, y - 4.5f * s);
                }
            };
        }

        // On the screen her owner is on, centred on it, and top-most when it is. With no owner, on the screen under the mouse.
        internal void Place(IWin32Window owner)
        {
            IntPtr handle = owner == null ? IntPtr.Zero : owner.Handle;
            Rectangle over = Rectangle.Empty;
            Form form = owner as Form;
            if (form != null && form.Visible && form.WindowState != FormWindowState.Minimized) over = form.Bounds;
            Screen screen = handle != IntPtr.Zero ? Screen.FromHandle(handle) : Screen.FromPoint(Cursor.Position);
            if (handle == IntPtr.Zero) ShowInTaskbar = true;
            else TopMost = (Native.GetWindowLong(handle, -20) & 8) != 0;
            Lay(screen.WorkingArea, over);
        }

        internal Button YesKey { get { return yes; } }
        internal Button NoKey { get { return no; } }
        internal Button CloseKey { get { return close; } }
        internal string Said { get { return title.Text + "\n" + body.Text; } }
        internal bool Scrolls { get { return body.Content > body.Height; } }
        internal int ScrolledTo { get { return body.Offset; } }
        internal int Unseen { get { return Math.Max(0, body.Content - body.Height); } }

        // Nothing clipped: the title fits beside the close key, every line of the message fits its width and is in the box
        // or reachable by scrolling, and both keys sit whole under it, side by side.
        internal bool Fits
        {
            get
            {
                if (title.PreferredSize.Width > title.Width || title.Height > heading.Height * 3 / 2 || title.Right > close.Left) return false;
                if (body.Measure(body.Wrap) != body.Content || body.Widest() > body.Wrap || body.Wrap > body.Width || body.Top < Math.Max(title.Bottom, close.Bottom)) return false;
                if (body.Content > body.Height && body.Wrap > body.Width - Px(10)) return false;
                if (!ClientRectangle.Contains(body.Bounds) || !ClientRectangle.Contains(close.Bounds)) return false;
                foreach (Plate key in new[] { yes, no })
                {
                    Size ink = TextRenderer.MeasureText(key.Text, key.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    if (!ClientRectangle.Contains(key.Bounds) || key.Top < body.Bottom || ink.Width > key.Width - Px(12) || ink.Height > key.Height - Px(4)) return false;
                }
                return yes.Right < no.Left && yes.Top == no.Top;
            }
        }

        // Windows hides focus marks on a window opened with the mouse, which hid that No is picked. Her keys light their rim
        // when focused, so the marks are turned on: the default shows from the start and moves with Tab.
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.SendMessage(Handle, 0x0127, new IntPtr(0x10002), IntPtr.Zero);
            no.Focus();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (DialogResult != DialogResult.Yes) DialogResult = DialogResult.No;
            base.OnFormClosing(e);
        }

        // A key held down from before she asked repeats into the box; Enter, Space, Y and N answer only to a fresh press.
        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if ((message.Msg == 0x0100 || message.Msg == 0x0104) && (message.LParam.ToInt64() & 0x40000000) != 0 && (key == Keys.Enter || key == Keys.Space || key == Keys.Y || key == Keys.N)) return true;
            return base.ProcessCmdKey(ref message, keyData);
        }

        private bool Answer(char key)
        {
            if ((ModifierKeys & Keys.Control) != 0) return false;
            if (key == 'y' || key == 'Y') { yes.PerformClick(); return true; }
            if (key == 'n' || key == 'N') { no.PerformClick(); return true; }
            return false;
        }

        protected override bool ProcessDialogChar(char key) { return Answer(key) || base.ProcessDialogChar(key); }

        protected override bool ProcessMnemonic(char key) { return Answer(key) || base.ProcessMnemonic(key); }

        protected override bool ProcessDialogKey(Keys key)
        {
            if (key == Keys.Escape) { no.PerformClick(); return true; }
            if (Scrolls)
            {
                if (key == Keys.PageDown) { body.ScrollBy(body.Height - words.Height); return true; }
                if (key == Keys.PageUp) { body.ScrollBy(words.Height - body.Height); return true; }
                if (key == Keys.End) { body.ScrollBy(body.Content); return true; }
                if (key == Keys.Home) { body.ScrollBy(-body.Content); return true; }
            }
            return base.ProcessDialogKey(key);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Scrolls)
            {
                int lines = SystemInformation.MouseWheelScrollLines;
                body.ScrollBy(-e.Delta * (lines < 0 ? body.Height : Math.Max(1, lines) * words.Height) / 120);
            }
            base.OnMouseWheel(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.C)
            {
                try { Clipboard.SetText(caption + Environment.NewLine + Environment.NewLine + message); } catch (System.Runtime.InteropServices.ExternalException) { }
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        // It drags from anywhere that isn't a key.
        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (glass) { GlassLook.Quality(e.Graphics); GlassLook.Ground(e.Graphics, ClientSize, s); return; }
            Neon.Backdrop(e.Graphics, ClientSize, 210 * s);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics graphics = e.Graphics;
            if (glass) GlassLook.Rim(graphics, ClientSize, s);
            else Neon.Frame(graphics, ClientSize, s, 16 * s, 6 * s, 52 * s, 26 * s);
            // The warning mark: a hot red triangle with a stroke and dot in it, level with the title's capitals.
            System.Drawing.Drawing2D.SmoothingMode was = graphics.SmoothingMode;
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Color alarm = glass ? GlassLook.Red : Neon.Hot;
            float x = Px(26), y = title.Top + title.Height / 2f, half = 8 * s;
            using (Pen pen = new Pen(alarm, 1.6f * s))
            {
                pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Miter;
                graphics.DrawPolygon(pen, new[] { new PointF(x + half, y - half), new PointF(x + 2 * half, y + 0.8f * half), new PointF(x, y + 0.8f * half) });
                graphics.DrawLine(pen, x + half, y - 0.25f * half, x + half, y + 0.25f * half);
            }
            using (Brush dot = new SolidBrush(alarm)) graphics.FillEllipse(dot, x + half - 1.1f * s, y + 0.42f * half, 2.2f * s, 2.2f * s);
            graphics.SmoothingMode = was;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing) return;
            words.Dispose();
            heading.Dispose();
            keys.Dispose();
        }

        // The message, wrapped to its width (a word longer than a line, like the file fingerprint, breaks inside itself), and
        // scrolled when it's taller than its room, with the Mainframe's own thin thumb on its right. The mouse goes through
        // it to the box, so the box drags from the words too and the wheel reaches it.
        private sealed class Lines : Control
        {
            private const TextFormatFlags Flow = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;
            private readonly float s;
            internal int Wrap;
            internal int Content;
            internal int Offset;

            internal Lines(string message, Font font, float scale)
            {
                s = scale;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.Selectable, false);
                TabStop = false;
                Text = message;
                Font = font;
                AccessibleName = message;
                AccessibleRole = AccessibleRole.StaticText;
            }

            internal int Measure(int width) { return TextRenderer.MeasureText(Text, Font, new Size(Math.Max(1, width), int.MaxValue), Flow).Height; }

            internal int Widest() { return TextRenderer.MeasureText(Text, Font, new Size(Math.Max(1, Wrap), int.MaxValue), Flow).Width; }

            internal void Fill(int wrap, int content)
            {
                Wrap = wrap;
                Content = content;
                Offset = 0;
                Invalidate();
            }

            internal void ScrollBy(int rows)
            {
                Offset = Math.Max(0, Math.Min(Content - Height, Offset + rows));
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (GlassLook.On) GlassLook.Behind(e.Graphics, this, s); else Neon.Behind(e.Graphics, this, 210 * s);
                TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, -Offset, Wrap, Content), GlassLook.On ? GlassLook.White : Neon.White, Flow);
                if (Content > Height) WorkPaint.Rail(e.Graphics, new RectangleF(Width - 2 * s, 0, 2 * s, Height), Height, Content, Offset);
            }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0084) { message.Result = new IntPtr(-1); return; }
                base.WndProc(ref message);
            }
        }
    }
}
