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

        internal string BeginAlert(string task, string ticker)
        {
            OpenWebsiteChecks();
            return websiteWindow?.BeginAlert(task, ticker) ?? "Couldn't open Website checks.";
        }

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
        private readonly NeonEntry name, address, focus, reading, topicBox, secret, condition, minimum;
        private readonly NeonCaption intro, addressLabel, focusLabel, conditionLabel, topicLabel, topicNote, minimumLabel;
        private readonly NeonButton newTopic, newPage, newStock;
        private bool topic, stock, dirty;
        private long shown;
        private int savedFrequency;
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
            intro = Caption("", 28, 45, 594, 38);
            intro.Wrap = true;
            newTopic = Button("Watch a topic", 28, 86, 168, () => Select(null, true));
            newPage = Button("Watch a page", 28, 121, 168, () => Select(null));
            newStock = Button("Stock alert", 28, 156, 168, () => Select(null, false, true));
            Caption("Saved checks", 28, 197, 168, 18);
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i] = Button("", 28, 220 + i * 35, 168, () => SelectRow(row));
            }
            name = Field("Name (optional)", 86, 66, out _);
            address = Field("Page address", 139, WebsiteFetch.UrlMost, out addressLabel);
            focus = Field("Focus text (optional)", 192, WebsiteText.FocusMost, out focusLabel);
            secret = Put(Page, new NeonEntry("Finnhub API key", true), Editor, 210, Room, 28, "Finnhub API key");
            secret.Box.MaxLength = 128;
            condition = Field("Alert when (optional)", 245, WebsiteAlerts.RuleMost, out conditionLabel);
            topicLabel = Caption("Watch for", Editor, 139, Room, 17);
            topicBox = Put(Page, new NeonEntry(WebsiteAlerts.TopicExample), Editor, 157, Room, 96, "What to watch for");
            topicBox.Box.TextWrapping = TextWrapping.Wrap;
            topicBox.Box.AcceptsReturn = true;
            topicBox.Box.MaxLength = WebsiteAlerts.RuleMost;
            topicNote = Caption("No URL needed. Describe the change you care about.", Editor, 264, Room, 27);
            interval = Put(Page, new NeonPicker(), Editor, 302, 158, 28, "Check interval");
            interval.Options(Intervals);
            minimumLabel = Caption("Min. drop %", Editor, 309, 85, 20);
            minimum = Put(Page, new NeonEntry("Any"), Editor + 84, 302, 74, 28, "Minimum drop in percent");
            minimum.Box.MaxLength = 12;
            preview = Button("Preview", 385, 302, 90, Preview);
            save = Button("Save & start", 484, 302, 138, Save);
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
            foreach (NeonEntry entry in new[] { name, address, focus, secret, condition, topicBox, minimum })
                entry.Box.PropertyChanged += (_, change) => { if (change.Property == TextBox.TextProperty) dirty = true; };
            Select(null, true);
            Fit(Wide, 636, 1);
        }

        private NeonEntry Field(string label, int top, int limit, out NeonCaption caption)
        {
            caption = Caption(label, Editor, top, Room, 17);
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

        internal void SelectCheck(string id) => Select(service.List().Find(check => check.Id == id));

        private void SelectRow(int index)
        {
            Select(service.List().Find(check => check.Id == rowIds[index]));
        }

        internal string BeginAlert(string task, string ticker)
        {
            if (dirty || interval.Selected != savedFrequency) return "Finish the draft in Website checks first. Nothing new has started.";
            if ((task ?? "").Length > WebsiteAlerts.RuleMost) return "Shorten the alert to " + WebsiteAlerts.RuleMost + " characters.";
            if (ticker != null)
            {
                Select(null, false, true);
                address.Box.Text = ticker;
                condition.Box.Text = task ?? "";
                secret.Box.Focus();
                return WebsiteAlerts.ReviewPrice;
            }
            Select(null, true, false, task);
            topicBox.Box.Focus();
            return WebsiteAlerts.Review;
        }

        private void Select(WebsiteCheck check, bool forTopic = false, bool forStock = false, string task = null)
        {
            draft++;
            selected = check?.Id;
            armed = previewText = null;
            topic = check?.Topic ?? forTopic;
            stock = check?.Stock ?? forStock;
            newTopic.Accent = topic ? MainframeTheme.Cyan : MainframeTheme.Rose;
            newPage.Accent = !topic && !stock ? MainframeTheme.Cyan : MainframeTheme.Rose;
            newStock.Accent = stock ? MainframeTheme.Cyan : MainframeTheme.Rose;
            intro.Text = topic ? WebsiteAlerts.TopicHint : stock ? WebsiteAlerts.StockHint : WebsiteAlerts.PageHint;
            address.IsVisible = addressLabel.IsVisible = focusLabel.IsVisible = condition.IsVisible = conditionLabel.IsVisible = !topic;
            focus.IsVisible = !topic && !stock;
            minimum.IsVisible = minimumLabel.IsVisible = secret.IsVisible = stock;
            interval.IsVisible = !stock;
            topicBox.IsVisible = topicLabel.IsVisible = topicNote.IsVisible = topic;
            addressLabel.Text = stock ? "US ticker" : "Page address";
            AutomationProperties.SetName(address, addressLabel.Text);
            address.Cue = stock ? "MSFT" : "https://example.com";
            focusLabel.Text = stock ? "Finnhub key" : "Focus text (optional)";
            secret.Cue = check?.Stock == true ? "Saved. Leave blank to keep it." : "Paste your Finnhub API key";
            secret.Box.Text = "";
            name.Box.Text = check?.Name ?? "";
            address.Box.Text = stock ? check?.Symbol ?? "" : check?.Url ?? "";
            focus.Box.Text = check?.Focus ?? "";
            condition.Box.Text = topic ? "" : check?.Condition ?? "";
            condition.Cue = stock ? WebsiteAlerts.StockExample : WebsiteAlerts.PageExample;
            minimum.Box.Text = check?.MinimumDrop > 0 ? check.MinimumDrop.ToString() : "";
            topicBox.Box.Text = topic ? (check?.Condition ?? task ?? "") : "";
            savedFrequency = Math.Max(0, Array.IndexOf(WebsiteChecks.Hours, check?.Hours ?? WebsiteAlerts.SuggestedHours(task)));
            interval.Selected = savedFrequency;
            shown = 0;
            dirty = !string.IsNullOrWhiteSpace(task);
            status.Text = "Runs while Capri is open. The first reading is quiet. Pause or remove a check at any time.";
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
            privacy.Text = service.Disabled ?? (service.Busy == null ? "" : "Checking…");
            detail.Text = current == null ? (stock ? "Minimum drop since the last quote (%)" : "The first reading sets a baseline.") : current.Paused ? "Paused" : "Next check " + When(current.Next);
            if (current?.Checked > 0) detail.Text += " · Last checked " + When(current.Checked);
            if (current != null && current.Checked != shown) { shown = current.Checked; previewText = null; }
            reading.Box.Text = previewText ?? (current == null ? "" : (current.Result ?? "") + "\n" + WebsiteAlerts.Details(current, "\n"));
        }

        private static string When(long ticks) => ticks == 0 ? "pending" : new DateTime(ticks, DateTimeKind.Utc).ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

        private void Save() => Try(() =>
        {
            int hours = WebsiteChecks.Hours[Math.Max(0, interval.Selected)];
            Select(topic ? service.SaveTopic(selected, name.Box.Text, topicBox.Box.Text, hours)
                : stock ? service.SaveStock(selected, name.Box.Text, address.Box.Text, secret.Box.Text, minimum.Box.Text, condition.Box.Text)
                : service.Save(selected, name.Box.Text, address.Box.Text, focus.Box.Text, hours, condition.Box.Text));
            status.Text = "Saved.";
        });

        private void Preview() => Try(() =>
        {
            var reply = Answer(draft, true);
            if (topic) service.PreviewTopic(topicBox.Box.Text, reply);
            else if (stock) service.PreviewStock(selected, address.Box.Text, secret.Box.Text, reply);
            else service.Preview(address.Box.Text, focus.Box.Text, reply, condition.Box.Text);
        });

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
