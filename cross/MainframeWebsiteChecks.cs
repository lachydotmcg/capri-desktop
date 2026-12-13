using System;
using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        private WebsiteChecksSheet websiteWindow;

        private void OpenWebsiteChecks()
        {
            if (pet.WebsiteMonitor == null) return;
            if (websiteWindow == null)
            {
                websiteWindow = new WebsiteChecksSheet(pet.WebsiteMonitor);
                websiteWindow.Closed += (_, _) => websiteWindow = null;
                ShowSheet(websiteWindow);
            }
            else
            {
                websiteWindow.WindowState = WindowState.Normal;
                websiteWindow.Activate();
            }
        }
    }

    internal sealed class WebsiteChecksSheet : MainframeWindow
    {
        private const int Wide = 650, Editor = 218, Room = 404;
        private static readonly string[] Intervals = { "Every hour", "Every 4 hours", "Every 12 hours", "Every day", "Every week" };
        private readonly WebsiteChecks service;
        private readonly NeonButton[] rows = new NeonButton[WebsiteChecks.Most];
        private readonly string[] rowIds = new string[WebsiteChecks.Most];
        private readonly NeonEntry name, address, focus, reading;
        private readonly NeonPicker interval;
        private readonly NeonButton run, pause, remove, preview, save;
        private readonly NeonCaption status, privacy, detail;
        private string selected, armed, previewText;
        private bool closed;
        private int draft;

        internal WebsiteChecksSheet(WebsiteChecks service) : base("Website checks")
        {
            this.service = service;
            ShowInTaskbar = false;
            Steered = true;
            FitsScreen = true;
            Put(Page, new NeonCaption { Text = "WEBSITE CHECKS >", Display = true, Bold = true, Size = 20 }, 28, 14, 360, 28);
            Button("Close", 550, 16, 72, Close);
            Caption("Capri checks public pages while this computer is available.", 28, 50, 594, 20);
            Button("New check", 28, 86, 168, () => Select(null)).Accent = MainframeTheme.Cyan;
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i] = Button("", 28, 125 + i * 36, 168, () => SelectRow(row));
            }
            name = Field("Name", 86, 66);
            address = Field("Page address", 139, WebsiteFetch.UrlMost);
            focus = Field("Focus text (optional)", 192, WebsiteText.FocusMost);
            Caption("Interval", Editor, 245, Room, 17);
            interval = Put(Page, new NeonPicker(), Editor, 263, 181, 26, "Check interval");
            interval.Options(Intervals);
            preview = Button("Preview", Editor, 302, 92, Preview);
            save = Button("Save & start", 318, 302, 122, Save);
            save.Accent = MainframeTheme.Cyan;
            detail = Caption("", Editor, 337, Room, 31);
            detail.Wrap = true;
            reading = Put(Page, new NeonEntry("Preview or latest change"), Editor, 373, Room, 120, "Preview or latest text change");
            reading.Box.IsReadOnly = true;
            reading.Box.AcceptsReturn = true;
            reading.Box.TextWrapping = TextWrapping.Wrap;
            run = Button("Run now", Editor, 505, 92, Run);
            pause = Button("Pause", 318, 505, 96, PauseCheck);
            remove = Button("Remove", 424, 505, 102, RemoveCheck);
            status = Caption("", 28, 550, 594, 34);
            status.Wrap = true;
            privacy = Caption("", 28, 586, 594, 34);
            privacy.Wrap = true;
            service.Changed += Changed;
            Closed += (_, _) => { closed = true; service.Changed -= Changed; };
            Select(null);
            Fit(Wide, 636, 1);
        }

        private NeonEntry Field(string label, int top, int limit)
        {
            Caption(label, Editor, top, Room, 17);
            NeonEntry field = Put(Page, new NeonEntry(label == "Page address" ? "https://example.com" : ""), Editor, top + 18, Room, 28, label);
            field.Box.MaxLength = limit;
            return field;
        }

        private NeonCaption Caption(string text, int left, int top, int width, int height)
        {
            return Put(Page, new NeonCaption { Text = text, Ink = MainframeTheme.Faint, Size = 12, Top = true }, left, top, width, height);
        }

        private NeonButton Button(string text, int left, int top, int width, Action action)
        {
            NeonButton button = Put(Page, new NeonButton { Text = text, Ellipsis = true }, left, top, width, 28, text);
            button.Click += (_, _) => Program.Guard(action);
            return button;
        }

        private void SelectRow(int index)
        {
            Select(service.List().Find(check => check.Id == rowIds[index]));
        }

        private void Select(WebsiteCheck check)
        {
            draft++;
            selected = check?.Id;
            armed = previewText = null;
            name.Box.Text = check?.Name ?? "";
            address.Box.Text = check?.Url ?? "";
            focus.Box.Text = check?.Focus ?? "";
            interval.Selected = check == null ? 1 : Math.Max(0, Array.IndexOf(WebsiteChecks.Hours, check.Hours));
            status.Text = "";
            Refresh();
        }

        private WebsiteCheck SelectedCheck() => service.List().Find(check => check.Id == selected);

        private void Changed() => Dispatcher.UIThread.Post(() => Program.Guard(() => { if (!closed) Refresh(); }));

        private void Refresh()
        {
            var checks = service.List();
            for (int i = 0; i < rows.Length; i++)
            {
                WebsiteCheck check = i < checks.Count ? checks[i] : null;
                rowIds[i] = check?.Id;
                rows[i].IsVisible = check != null;
                if (check == null) continue;
                rows[i].Text = check.Name + (check.Paused ? " · Paused" : "");
                rows[i].Accent = check.Id == selected ? MainframeTheme.Cyan : MainframeTheme.Rose;
                AutomationProperties.SetName(rows[i], rows[i].Text);
            }
            WebsiteCheck current = checks.Find(check => check.Id == selected);
            bool ready = service.Disabled == null && service.Busy == null;
            preview.IsEnabled = ready;
            run.IsEnabled = ready && current != null;
            pause.IsEnabled = remove.IsEnabled = current != null;
            pause.Text = current?.Paused == true ? "Resume" : "Pause";
            remove.Text = armed == selected && armed != null ? "Remove?" : "Remove";
            save.Text = selected == null ? "Save & start" : "Save changes";
            foreach (NeonButton action in new[] { pause, remove, save }) AutomationProperties.SetName(action, action.Text);
            privacy.Text = service.Disabled ?? (service.Busy == null ? "" : "Reading a page…");
            detail.Text = current == null ? "The first reading sets a baseline." : current.Paused ? "Paused" : "Next check " + When(current.Next);
            if (current?.Checked > 0) detail.Text += " · Last checked " + When(current.Checked);
            reading.Box.Text = previewText ?? (current == null ? "" :
                (current.Result ?? "") + (current.Changed > 0 ? "\n\nBefore\n" + current.Before + "\n\nAfter\n" + current.After : ""));
        }

        private static string When(long ticks) => ticks == 0 ? "pending" : new DateTime(ticks, DateTimeKind.Utc).ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

        private void Save() => Try(() =>
        {
            Select(service.Save(selected, name.Box.Text, address.Box.Text, focus.Box.Text, WebsiteChecks.Hours[Math.Max(0, interval.Selected)]));
            status.Text = "Saved.";
        });

        private void Preview() => Try(() => service.Preview(address.Box.Text, focus.Box.Text, Answer(draft, true)));

        private void Run() => Try(() => service.Run(selected, Answer(draft, false)));

        private void PauseCheck() => Try(() =>
        {
            WebsiteCheck check = SelectedCheck();
            if (check != null) service.Pause(check.Id, !check.Paused);
        });

        private void RemoveCheck() => Try(() =>
        {
            if (selected == null) return;
            if (armed != selected) { armed = selected; Refresh(); return; }
            service.Remove(selected);
            Select(null);
            status.Text = "Removed.";
        });

        private Action<WebsiteReply> Answer(int ticket, bool isPreview) => reply =>
            Dispatcher.UIThread.Post(() => Program.Guard(() =>
            {
                if (closed || draft != ticket) return;
                if (isPreview && reply.Error == null) previewText = reply.Preview;
                else if (!isPreview) previewText = null;
                status.Text = reply.Error ?? (isPreview ? "Preview ready." : "Check finished.");
                Refresh();
            }));

        private void Try(Action action)
        {
            try { action(); Refresh(); }
            catch (WebsiteProblem error) { status.Text = error.Message; }
        }
    }
}
