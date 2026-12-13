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
        private readonly TextBox name, address, focus, reading;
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
            Label intro = Line("Capri checks public pages while this PC is available. The first reading sets a baseline. You hear from her when the text changes.");
            layout.Controls.Add(intro, 0, 1);
            layout.SetColumnSpan(intro, 2);

            TableLayoutPanel left = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Margin = new Padding(0, 0, 16, 0) };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.Controls.Add(Key("New check", 106, true, delegate { Draft(null); }), 0, 0);
            list = new ListBox { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = "Saved website checks", BackColor = CityLook.Field, ForeColor = CityLook.White, BorderStyle = BorderStyle.FixedSingle };
            list.SelectedIndexChanged += delegate { if (!refreshing && list.SelectedItem != null) Draft((WebsiteCheck)list.SelectedItem); };
            list.Format += delegate(object sender, ListControlConvertEventArgs e)
            {
                WebsiteCheck check = e.ListItem as WebsiteCheck;
                if (check != null) e.Value = check.Name + (check.Paused ? " · Paused" : "");
            };
            list.FormattingEnabled = true;
            left.Controls.Add(list, 0, 1);
            layout.Controls.Add(left, 0, 2);

            TableLayoutPanel editor = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 9, ColumnCount = 2, Margin = Padding.Empty };
            editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 106));
            editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int height in new[] { 32, 32, 32, 32, 39, 52, 0, 40, 38 }) editor.RowStyles.Add(new RowStyle(height == 0 ? SizeType.Percent : SizeType.Absolute, height == 0 ? 100 : height));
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
            Control[] fields = { name, address, focus, interval };
            string[] labels = { "Name", "Page address", "Focus text", "Interval" };
            for (int i = 0; i < fields.Length; i++) { editor.Controls.Add(Line(labels[i]), 0, i); editor.Controls.Add(fields[i], 1, i); }
            FlowLayoutPanel editKeys = Row();
            preview = Key("Preview", 83, false, Preview);
            save = Key("Save & start", 108, true, Save);
            editKeys.Controls.AddRange(new Control[] { preview, save });
            editor.Controls.Add(editKeys, 0, 4);
            editor.SetColumnSpan(editKeys, 2);
            details = Line("");
            editor.Controls.Add(details, 0, 5);
            editor.SetColumnSpan(details, 2);
            reading = new TextBox { AccessibleName = "Preview and most recent change", Dock = DockStyle.Fill, Margin = Padding.Empty, BorderStyle = BorderStyle.FixedSingle, BackColor = CityLook.Field, ForeColor = CityLook.White, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical };
            editor.Controls.Add(reading, 0, 6);
            editor.SetColumnSpan(reading, 2);
            FlowLayoutPanel checkKeys = Row();
            run = Key("Run now", 75, false, Run);
            pause = Key("Pause", 77, false, Pause);
            remove = Key("Remove", 80, false, Remove);
            checkKeys.Controls.AddRange(new Control[] { run, pause, remove });
            editor.Controls.Add(checkKeys, 0, 8);
            editor.SetColumnSpan(checkKeys, 2);
            layout.Controls.Add(editor, 1, 2);
            status = Line("");
            status.AccessibleRole = AccessibleRole.StatusBar;
            layout.Controls.Add(status, 0, 3);
            layout.SetColumnSpan(status, 2);
            Controls.Add(layout);
            checks.Changed += Updated;
            Draft(null);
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

        private void Draft(WebsiteCheck check)
        {
            selected = check == null ? null : check.Id;
            name.Text = check == null ? "" : check.Name;
            address.Text = check == null ? "" : check.Url;
            focus.Text = check == null ? "" : check.Focus;
            ChooseInterval(check == null ? 1 : Array.IndexOf(WebsiteChecks.Hours, check.Hours));
            reading.Text = "";
            status.Text = "";
            RefreshRows(true);
        }

        internal void SelectCheck(string id)
        {
            WebsiteCheck current = service.List().Find(check => check.Id == id);
            if (current != null) Draft(current);
        }

        private void ChooseInterval(int choice)
        {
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
            details.Text = current == null ? (blocked ?? "Add focus text to check a smaller part of the page.") : blocked ?? (busy == current.Id ? "Checking…" : current.Paused ? "Paused" : "Next check " + Time(current.Next)) + (current == null || current.Checked == 0 ? "" : "\r\n" + current.Result + " · " + Time(current.Checked));
            if (current != null && current.Changed != 0 && (showChange || reading.Text.Length == 0)) reading.Text = "Last change " + Time(current.Changed) + "\r\n\r\nBefore\r\n" + current.Before + "\r\n\r\nAfter\r\n" + current.After;
        }

        private static string Time(long ticks)
        {
            return ticks > 0 && ticks <= DateTime.MaxValue.Ticks ? new DateTime(ticks, DateTimeKind.Utc).ToLocalTime().ToString("g") : "soon";
        }

        private void Respond(WebsiteReply reply, bool showPreview)
        {
            OnWindow(delegate
            {
                status.Text = reply.Error ?? (showPreview ? "Preview only. Save to start checking this page." : "Check finished.");
                if (reply.Error == null && showPreview) reading.Text = reply.Preview;
                RefreshRows(!showPreview);
            });
        }

        private void Preview()
        {
            Try(delegate { service.Preview(address.Text, focus.Text, reply => Respond(reply, true)); status.Text = "Reading the page…"; });
        }

        private void Save()
        {
            Try(delegate
            {
                WebsiteCheck saved = service.Save(selected, name.Text, address.Text, focus.Text, WebsiteChecks.Hours[frequency]);
                Draft(saved);
                status.Text = "Check saved.";
            });
        }

        private void Run() { Try(delegate { service.Run(selected, reply => Respond(reply, false)); status.Text = "Checking the page…"; }); }
        private void Pause() { WebsiteCheck check = Picked(); if (check != null) Try(delegate { service.Pause(check.Id, !check.Paused); }); }

        private void Remove()
        {
            WebsiteCheck check = Picked();
            if (check == null || MessageBox.Show(this, "Remove this check and its saved reading?", "Remove website check", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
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
