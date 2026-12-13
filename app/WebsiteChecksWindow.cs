using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class WebsiteChecksWindow : Form, LookWindow
    {
        private readonly WebsiteChecks service;
        private readonly ListBox list;
        private readonly TextBox name, address, focus, reading, condition, topicBox, minimum;
        private readonly Label intro, addressLabel, focusLabel, intervalLabel;
        private readonly TableLayoutPanel sources, topicPanel;
        private readonly Plate newTopic, newPage, newStock;
        private bool topic, stock, dirty;
        private int draft;
        private long shown;
        private static readonly string[] Intervals = { "Every hour", "Every 4 hours", "Every 12 hours", "Every day", "Every week" };
        private readonly Plate interval;
        private readonly ContextMenuStrip intervalMenu;
        private readonly Label status, details;
        private readonly Plate pause, run, remove, preview, save;
        private string selected;
        private bool refreshing;
        private int frequency;

        internal WebsiteChecksWindow(WebsiteChecks checks)
        {
            service = checks;
            Text = "Website checks";
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(805, 620);
            MinimumSize = new Size(690, 565);
            BackColor = CityLook.Ground;
            ForeColor = CityLook.White;
            Font = Neon.Type(10f);

            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 2, RowCount = 4 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            Label title = Line("Website checks");
            title.Font = Neon.Display(17);
            layout.Controls.Add(title, 0, 0);
            layout.SetColumnSpan(title, 2);
            intro = Line("");
            layout.Controls.Add(intro, 0, 1);
            layout.SetColumnSpan(intro, 2);

            TableLayoutPanel left = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1, Margin = new Padding(0, 0, 16, 0) };
            foreach (int height in new[] { 36, 36, 36, 30 }) left.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            newTopic = Key("Watch a topic", 148, true, delegate { Draft(null, true); });
            newPage = Key("Watch a page", 148, false, delegate { Draft(null); });
            newStock = Key("Stock alert", 148, false, delegate { Draft(null, false, true); });
            left.Controls.Add(newTopic, 0, 0);
            left.Controls.Add(newPage, 0, 1);
            left.Controls.Add(newStock, 0, 2);
            left.Controls.Add(Line("Saved checks"), 0, 3);
            list = new ListBox { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = "Saved website checks", BackColor = CityLook.Field, ForeColor = CityLook.White, BorderStyle = BorderStyle.FixedSingle };
            list.SelectedIndexChanged += delegate { if (!refreshing && list.SelectedItem != null) Draft((WebsiteCheck)list.SelectedItem); };
            list.Format += delegate(object sender, ListControlConvertEventArgs e)
            {
                WebsiteCheck check = e.ListItem as WebsiteCheck;
                if (check != null) e.Value = check.Name + (check.Paused ? " · Paused" : "");
            };
            list.FormattingEnabled = true;
            left.Controls.Add(list, 0, 4);
            layout.Controls.Add(left, 0, 2);

            TableLayoutPanel editor = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 7, ColumnCount = 2, Margin = Padding.Empty };
            editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 106));
            editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int height in new[] { 32, 96, 32, 39, 52, 0, 38 }) editor.RowStyles.Add(new RowStyle(height == 0 ? SizeType.Percent : SizeType.Absolute, height == 0 ? 100 : height));
            name = Field("Name", 66);
            address = Field("Page address", WebsiteFetch.UrlMost);
            focus = Field("Focus text (optional)", WebsiteText.FocusMost);
            interval = Key("Every 4 hours ▾", 150, false, ShowIntervals);
            intervalMenu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true, Font = Font };
            for (int i = 0; i < Intervals.Length; i++)
            {
                int choice = i;
                intervalMenu.Items.Add(new ToolStripMenuItem(Intervals[i], null, delegate { ChooseInterval(choice); }));
            }
            editor.Controls.Add(Line("Name (optional)"), 0, 0);
            editor.Controls.Add(name, 1, 0);
            Panel modes = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            editor.Controls.Add(modes, 0, 1);
            editor.SetColumnSpan(modes, 2);
            sources = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 2, Margin = Padding.Empty };
            topicPanel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 2, Margin = Padding.Empty };
            foreach (TableLayoutPanel panel in new[] { sources, topicPanel })
            {
                panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 106));
                panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                modes.Controls.Add(panel);
            }
            for (int i = 0; i < 3; i++) sources.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 3));
            addressLabel = Line("Page address");
            focusLabel = Line("Focus text");
            condition = Field("Alert when (optional)", WebsiteAlerts.RuleMost);
            sources.Controls.Add(addressLabel, 0, 0);
            sources.Controls.Add(address, 1, 0);
            sources.Controls.Add(focusLabel, 0, 1);
            sources.Controls.Add(focus, 1, 1);
            sources.Controls.Add(Line("Alert when"), 0, 2);
            sources.Controls.Add(condition, 1, 2);
            topicBox = Field("What to watch for", WebsiteAlerts.RuleMost);
            topicBox.Multiline = true;
            topicBox.Dock = DockStyle.Fill;
            topicBox.Margin = new Padding(0, 4, 0, 8);
            topicPanel.Controls.Add(Line("Watch for"), 0, 0);
            topicPanel.Controls.Add(topicBox, 1, 0);
            intervalLabel = Line("Interval");
            editor.Controls.Add(intervalLabel, 0, 2);
            Panel schedule = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            minimum = Field("Minimum drop in percent", 12);
            schedule.Controls.Add(interval);
            schedule.Controls.Add(minimum);
            editor.Controls.Add(schedule, 1, 2);
            FlowLayoutPanel editKeys = Row();
            preview = Key("Preview", 83, false, Preview);
            save = Key("Save & start", 108, true, Save);
            editKeys.Controls.AddRange(new Control[] { preview, save });
            editor.Controls.Add(editKeys, 0, 3);
            editor.SetColumnSpan(editKeys, 2);
            details = Line("");
            editor.Controls.Add(details, 0, 4);
            editor.SetColumnSpan(details, 2);
            reading = new TextBox { AccessibleName = "Preview and most recent change", Dock = DockStyle.Fill, Margin = Padding.Empty, BorderStyle = BorderStyle.FixedSingle, BackColor = CityLook.Field, ForeColor = CityLook.White, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical };
            editor.Controls.Add(reading, 0, 5);
            editor.SetColumnSpan(reading, 2);
            FlowLayoutPanel checkKeys = Row();
            run = Key("Run now", 75, false, Run);
            pause = Key("Pause", 77, false, Pause);
            remove = Key("Remove", 80, false, Remove);
            checkKeys.Controls.AddRange(new Control[] { run, pause, remove });
            editor.Controls.Add(checkKeys, 0, 6);
            editor.SetColumnSpan(checkKeys, 2);
            layout.Controls.Add(editor, 1, 2);
            status = Line("");
            status.AccessibleRole = AccessibleRole.StatusBar;
            layout.Controls.Add(status, 0, 3);
            layout.SetColumnSpan(status, 2);
            Controls.Add(layout);
            checks.Changed += Updated;
            foreach (TextBox field in new[] { name, address, focus, topicBox, condition, minimum }) field.TextChanged += delegate { dirty = true; };
            Draft(null, true);
        }

        private static Label Line(string text) { return new Label { Text = text, Margin = Padding.Empty, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }; }
        private static FlowLayoutPanel Row() { return new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false }; }

        private static TextBox Field(string label, int most)
        {
            return new TextBox { AccessibleName = label, MaxLength = most, Margin = new Padding(0, 4, 0, 0), Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle, BackColor = CityLook.Field, ForeColor = CityLook.White };
        }

        private static Plate Key(string title, int width, bool primary, Action action)
        {
            Plate key = new Plate { Text = title, AccessibleName = title, Width = width, Height = 30, Margin = new Padding(0, 0, 6, 3), Solid = primary, Accent = primary ? CityLook.Cyan : CityLook.Rose };
            key.Click += delegate { action(); };
            return key;
        }

        internal string BeginAlert(string task, string ticker)
        {
            if (dirty) return "Finish the draft in Website checks first. Nothing new has started.";
            if ((task ?? "").Length > WebsiteAlerts.RuleMost) return "Shorten the alert to " + WebsiteAlerts.RuleMost + " characters.";
            if (ticker != null)
            {
                Draft(null, false, true);
                address.Text = ticker;
                condition.Text = task ?? "";
                focus.Focus();
                return WebsiteAlerts.ReviewPrice;
            }
            Draft(null, true, false, task);
            topicBox.Focus();
            return WebsiteAlerts.Review;
        }

        private void Draft(WebsiteCheck check, bool forTopic = false, bool forStock = false, string task = null)
        {
            draft++;
            selected = check == null ? null : check.Id;
            topic = check == null ? forTopic : check.Topic;
            stock = check == null ? forStock : check.Stock;
            newTopic.Solid = topic;
            newPage.Solid = !topic && !stock;
            newStock.Solid = stock;
            foreach (Plate key in new[] { newTopic, newPage, newStock })
            {
                key.Accent = key.Solid ? CityLook.Cyan : CityLook.Rose;
                key.Invalidate();
            }
            sources.Visible = !topic;
            topicPanel.Visible = topic;
            minimum.Visible = stock;
            interval.Visible = !stock;
            intro.Text = topic ? WebsiteAlerts.TopicHint : stock ? WebsiteAlerts.StockHint : WebsiteAlerts.PageHint;
            address.AccessibleName = addressLabel.Text = stock ? "US ticker" : "Page address";
            focus.Clear();
            focus.UseSystemPasswordChar = stock;
            focus.MaxLength = stock ? 128 : WebsiteText.FocusMost;
            focus.AccessibleName = focusLabel.Text = stock ? "Finnhub key" : "Focus text";
            intervalLabel.Text = stock ? "Min. drop %" : "Interval";
            name.Text = check == null ? "" : check.Name;
            address.Text = check == null ? "" : stock ? check.Symbol : check.Url;
            if (!stock && check != null) focus.Text = check.Focus;
            topicBox.Text = topic ? (check == null ? task ?? "" : check.Condition) : "";
            condition.Text = topic || check == null ? "" : check.Condition ?? "";
            minimum.Text = stock && check != null && check.MinimumDrop > 0 ? check.MinimumDrop.ToString() : "";
            ChooseInterval(check == null ? Array.IndexOf(WebsiteChecks.Hours, WebsiteAlerts.SuggestedHours(task)) : Array.IndexOf(WebsiteChecks.Hours, check.Hours));
            shown = 0;
            reading.Text = "";
            status.Text = stock && check != null ? "A Finnhub key is saved for this check. Leave it blank to keep it." : "Runs while Capri is open. The first reading is quiet. Pause or remove a check at any time.";
            dirty = !string.IsNullOrWhiteSpace(task);
            RefreshRows(true);
        }

        internal void SelectCheck(string id)
        {
            WebsiteCheck current = service.List().Find(check => check.Id == id);
            if (current != null) Draft(current);
        }

        private void ChooseInterval(int choice)
        {
            if (frequency != choice) dirty = true;
            frequency = Math.Max(0, choice);
            interval.Text = Intervals[frequency] + " ▾";
            interval.AccessibleName = "Check interval, " + Intervals[frequency];
            for (int i = 0; i < intervalMenu.Items.Count; i++) ((ToolStripMenuItem)intervalMenu.Items[i]).Checked = i == frequency;
        }

        private void ShowIntervals() { intervalMenu.Show(interval, 0, interval.Height); }

        private void Updated() { OnWindow(delegate { RefreshRows(false); }); }

        private void OnWindow(Action run)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(run); } catch (InvalidOperationException) { }
        }

        private WebsiteCheck Picked() { return service.List().Find(check => check.Id == selected); }

        private void RefreshRows(bool showChange)
        {
            WebsiteCheck[] rows = service.List().OrderBy(check => check.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
            WebsiteCheck current = null;
            refreshing = true;
            list.BeginUpdate();
            try
            {
                list.Items.Clear();
                foreach (WebsiteCheck check in rows)
                {
                    int index = list.Items.Add(check);
                    if (check.Id == selected) { list.SelectedIndex = index; current = check; }
                }
            }
            finally { list.EndUpdate(); refreshing = false; }
            string blocked = service.Disabled, busy = service.Busy;
            pause.Text = current != null && current.Paused ? "Resume" : "Pause";
            pause.AccessibleName = pause.Text;
            save.Text = current == null ? "Save & start" : "Save changes";
            save.AccessibleName = save.Text;
            run.Enabled = current != null && blocked == null && busy == null;
            preview.Enabled = blocked == null && busy == null;
            remove.Enabled = pause.Enabled = current != null;
            details.Text = current == null ? (blocked ?? (topic ? "No URL needed. For example, “" + WebsiteAlerts.TopicExample + "”"
                : stock ? "Alert when · " + WebsiteAlerts.StockExample : "Alert when · " + WebsiteAlerts.PageExample))
                : blocked ?? (busy == current.Id ? "Checking…" : current.Paused ? "Paused" : "Next check " + Time(current.Next))
                    + (current.Checked == 0 ? "" : "\r\n" + current.Result + " · " + Time(current.Checked));
            if (current != null && (showChange || shown != current.Checked))
            {
                shown = current.Checked;
                reading.Text = WebsiteAlerts.Details(current, "\r\n");
            }
        }

        private static string Time(long ticks)
        {
            return ticks > 0 && ticks <= DateTime.MaxValue.Ticks ? new DateTime(ticks, DateTimeKind.Utc).ToLocalTime().ToString("g") : "soon";
        }

        private void Respond(WebsiteReply reply, bool showPreview, int version)
        {
            OnWindow(delegate
            {
                if (version != draft) return;
                status.Text = reply.Error ?? (showPreview ? "Preview only. Save to start checking." : "Check finished.");
                if (reply.Error == null && showPreview) reading.Text = reply.Preview;
                RefreshRows(!showPreview);
            });
        }

        private void Preview()
        {
            int version = draft;
            Try(delegate
            {
                Action<WebsiteReply> answer = reply => Respond(reply, true, version);
                if (topic) service.PreviewTopic(topicBox.Text, answer);
                else if (stock) service.PreviewStock(selected, address.Text, focus.Text, answer);
                else service.Preview(address.Text, focus.Text, answer, condition.Text);
                status.Text = "Checking…";
            });
        }

        private void Save()
        {
            Try(delegate
            {
                WebsiteCheck saved = topic ? service.SaveTopic(selected, name.Text, topicBox.Text, WebsiteChecks.Hours[frequency])
                    : stock ? service.SaveStock(selected, name.Text, address.Text, focus.Text, minimum.Text, condition.Text)
                    : service.Save(selected, name.Text, address.Text, focus.Text, WebsiteChecks.Hours[frequency], condition.Text);
                Draft(saved);
                status.Text = "Check saved.";
            });
        }

        private void Run() { int version = draft; Try(delegate { service.Run(selected, reply => Respond(reply, false, version)); status.Text = "Checking…"; }); }
        private void Pause() { WebsiteCheck check = Picked(); if (check != null) Try(delegate { service.Pause(check.Id, !check.Paused); }); }

        private void Remove()
        {
            WebsiteCheck check = Picked();
            if (check == null || MessageBox.Show(this, "Remove this check and its saved data?", "Remove website check", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Try(delegate { service.Remove(check.Id); Draft(null); status.Text = "Check removed."; });
        }

        private void Try(Action action) { try { action(); } catch (WebsiteProblem error) { status.Text = error.Message; } }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (service != null) service.Changed -= Updated;
                if (intervalMenu != null) intervalMenu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
