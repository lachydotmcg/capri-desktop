using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed class ModPreview : Control
    {
        internal Bitmap Picture;

        public override void Render(DrawingContext context)
        {
            Rect box = new Rect(Bounds.Size);
            context.DrawRectangle(MainframeTheme.Well, new Pen(MainframeTheme.WellEdge, 1), box);
            if (Picture == null) MainframeTheme.Write(context, "NO PREVIEW", box, MainframeTheme.Faint, 12, false, TextAlignment.Center);
            else
            {
                double scale = Math.Max(box.Width / Picture.Size.Width, box.Height / Picture.Size.Height);
                double width = Picture.Size.Width * scale, height = Picture.Size.Height * scale;
                using (context.PushClip(box)) context.DrawImage(Picture, new Rect((box.Width - width) / 2, (box.Height - height) / 2, width, height));
            }
        }
    }

    // The mods directory in its own window, like Windows' (app/MainframeModsWindow.cs): three cards across and two down, each
    // with its preview, Download, View and rating. Installing goes through her Mods page, so its list, status and updates follow.
    internal sealed class ModsWindow : MainframeWindow
    {
        internal const int Wide = 744, Tall = 782, Across = 3, Down = 2, Cards = Across * Down, CardWide = 222, CardStep = 233, CardTop = 140, CardTall = 284;
        private static readonly string DownloadFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Capri", "mod-downloads");
        private readonly Pet pet;
        private readonly Mainframe frame;
        private readonly NeonEntry search;
        private readonly NeonButton refresh, back, next;
        private readonly NeonCaption status, page, empty;
        private readonly NeonButton[] kinds = new NeonButton[ModDirectory.Kinds.Length];
        private readonly NeonButton[] sorts = new NeonButton[ModDirectory.Sorts.Length];
        private readonly ModPreview[] previews = new ModPreview[Cards];
        private readonly NeonCaption[] titles = new NeonCaption[Cards], authors = new NeonCaption[Cards], details = new NeonCaption[Cards], metas = new NeonCaption[Cards], counts = new NeonCaption[Cards], stats = new NeonCaption[Cards];
        private readonly NeonButton[] downloads = new NeonButton[Cards], views = new NeonButton[Cards];
        private readonly NeonPicker[] ratings = new NeonPicker[Cards];
        private readonly Dictionary<string, Bitmap> pictures = new Dictionary<string, Bitmap>();
        private readonly HashSet<string> fetching = new HashSet<string>();
        private readonly HashSet<string> failed = new HashSet<string>();
        private List<ModListing> listings = new List<ModListing>(), shown = new List<ModListing>();
        private int first, kind, order, ticket;
        private bool closed, syncing, working, loading, statsLive;
        internal string StatusText { get { return status.Text; } }
        internal string DirectoryText { get { return status.Text; } }
        internal bool Working { get { return working || loading || frame.ModsWorking; } }
        internal ReadmeWindow Readme { get; private set; }
        internal bool PreviewsPending { get { return fetching.Count != 0; } }
        internal string PageText { get { return page.IsVisible ? page.Text : null; } }
        internal string EmptyText { get { return empty.IsVisible ? empty.Text : null; } }

        internal ModsWindow(Pet owner, Mainframe frame) : base("Mods directory")
        {
            pet = owner;
            this.frame = frame;
            Steered = true; FitsScreen = true;
            ShowInTaskbar = false;
            Label("MODS DIRECTORY", 24, 15, 260, 29, MainframeTheme.Rose, 20, true).Display = true;
            Button("View on GitHub", 470, 20, 128, 22, delegate { if (Program.Smoke == null) Pet.Browse(ModDirectory.Page); });
            refresh = Button("Refresh", 604, 20, 80, 22, LoadMods);
            Button("", Wide - 54, 20, 26, 22, Close).Glyph = 2;
            Label("Every mod is checked for malware before it goes up. Code mods and plug-ins still ask before they run.", 28, 52, 688, 16, MainframeTheme.Faint, 34.0 / 3);
            search = Put(Page, new NeonEntry("Search name, author or description"), 28, 74, 270, 26, "Search the mods directory");
            // Typing and Enter go through Program.Guard like the buttons, so a bug behind a box is written down instead of ending her.
            search.Box.TextChanged += delegate { Program.Guard(delegate { first = 0; FillDirectory(); }); };
            for (int i = 0; i < kinds.Length; i++)
            {
                int choice = i;
                kinds[i] = Button(ModDirectory.Kinds[i], 306 + i * 68, 76, 64, 22, delegate { PickKind(choice); });
                AutomationProperties.SetName(kinds[i], "Show " + ModDirectory.Kinds[i].ToLowerInvariant() + " in the mods directory");
            }
            Label("SORT BY", 28, 109, 70, 16, MainframeTheme.Faint, 34.0 / 3);
            for (int i = 0; i < sorts.Length; i++)
            {
                int choice = i;
                sorts[i] = Button(ModDirectory.Sorts[i], 476 + i * 82, 106, 76, 22, delegate { PickSort(choice); });
                AutomationProperties.SetName(sorts[i], "Sort the mods directory by " + ModDirectory.Sorts[i].ToLowerInvariant());
            }
            for (int i = 0; i < Cards; i++)
            {
                int card = i, x = 28 + CardStep * (i % Across), y = CardTop + CardTall * (i / Across);
                previews[i] = Put(Page, new ModPreview(), x, y, CardWide, 110, "Mod preview");
                titles[i] = Label("", x, y + 114, CardWide, 20, MainframeTheme.White, 44.0 / 3, true);
                authors[i] = Label("", x, y + 136, CardWide, 16, MainframeTheme.Cyan, 34.0 / 3);
                details[i] = Label("", x, y + 156, CardWide, 34); details[i].Top = true;
                metas[i] = Label("", x, y + 194, CardWide, 16, MainframeTheme.Faint, 34.0 / 3);
                counts[i] = Label("", x, y + 210, CardWide, 16, MainframeTheme.Faint, 34.0 / 3);
                ratings[i] = Put(Page, new NeonPicker(), x, y + 226, 108, 20, "Rate mod");
                ratings[i].Check = false; ratings[i].Ellipsis = true;
                ratings[i].Options(new[] { "1 star", "2 stars", "3 stars", "4 stars", "5 stars" });
                ratings[i].Changed += delegate(int stars) { Rate(card, stars + 1); };
                stats[i] = Label("", x + 114, y + 226, CardWide - 114, 20, MainframeTheme.Faint, 34.0 / 3);
                downloads[i] = Button("Download", x, y + 248, 108, 24, delegate { Install(card); });
                downloads[i].Accent = MainframeTheme.Cyan;
                views[i] = Button("View", x + 114, y + 248, 108, 24, delegate { View(card); });
            }
            back = Button("Back", 28, 710, 60, 22, delegate { first -= Cards; FillDirectory(); });
            page = Label("", 272, 710, 200, 22); page.Align = TextAlignment.Center;
            next = Button("Next", 656, 710, 60, 22, delegate { first += Cards; FillDirectory(); });
            empty = Label("", 28, 280, 688, 24); empty.Align = TextAlignment.Center;
            status = Label("", 28, 738, 688, 36); status.Top = true;
            Opened += delegate { Sync(); if (Program.Smoke == null) LoadMods(); };
            pet.SettingsChanged += Sync;
            Closed += delegate
            {
                closed = true; pet.SettingsChanged -= Sync;
                if (Readme != null) Readme.Close();
                foreach (NeonPicker rating in ratings) rating.CloseMenu();
                foreach (Bitmap picture in pictures.Values) picture.Dispose();
                pictures.Clear();
            };
            Sync();
        }

        private NeonCaption Label(string text, int x, int y, int width, int height, IBrush ink = null, double size = MainframeTheme.Size, bool bold = false)
        {
            return Put(Page, new NeonCaption { Text = text, Ink = ink ?? MainframeTheme.Faint, Size = size, Bold = bold, Ellipsis = true }, x, y, width, height);
        }

        private NeonButton Button(string text, int x, int y, int width, int height, Action action)
        {
            NeonButton button = Put(Page, new NeonButton { Text = text }, x, y, width, height, text.Length == 0 ? "Close" : text);
            button.Click += delegate { action(); };
            return button;
        }

        private void Say(string line) { status.Text = line ?? ""; status.InvalidateVisual(); }

        internal void Sync()
        {
            if (closed || syncing) return;
            syncing = true;
            try
            {
                FillDirectory();
                refresh.IsEnabled = !loading && !working;
                Fit(Wide, Tall, Pet.FrameSize(pet.Saved.MainframeSize) == 0 ? 1 : pet.Saved.MainframeSize / 100.0);
            }
            finally { syncing = false; }
        }

        internal void LoadMods()
        {
            if (closed || loading || working) return;
            bool hadStats = statsLive;
            loading = true; statsLive = false; refresh.IsEnabled = false;
            failed.Clear();
            int mine = ++ticket;
            Say("Looking in the mods directory...");
            FillDirectory();
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<ModListing> found = null;
                string problem = null, trouble = null; bool stats = false;
                try
                {
                    found = ModDirectory.Browse(out trouble);
                    try { ModDirectory.Apply(found, ModDirectory.Stats()); stats = true; }
                    catch (Exception) { problem = "Download counts and ratings are unavailable."; }
                }
                catch (Exception error) { problem = ModDirectory.Trouble(error); }
                Dispatcher.UIThread.Post(delegate
                {
                    if (closed || mine != ticket) return;
                    loading = false; refresh.IsEnabled = true;
                    if (found == null)
                    {
                        statsLive = hadStats && listings.Count > 0;
                        Say(listings.Count > 0 ? problem + " Showing the list from before." : problem);
                        FillDirectory();
                        return;
                    }
                    statsLive = stats;
                    listings = found; first = 0;
                    Say(trouble ?? problem ?? (listings.Count == 0 ? "No mods in the directory yet." : "Pick a mod to download."));
                    FillDirectory();
                    // Marks the cards of installed mods with a newer copy, without saying anything on her Mods page.
                    if (found != null && found.Count > 0) frame.LookForUpdates(listings);
                });
            });
        }

        internal void PickKind(int choice) { kind = choice; first = 0; FillDirectory(); }
        internal void PickSort(int choice) { order = choice; first = 0; FillDirectory(); }
        // Avalonia raises TextChanged after the new text renders, so a search from here fills the cards at once.
        internal void Search(string words) { search.Box.Text = words; first = 0; FillDirectory(); }
        internal void NextPage() { first += Cards; FillDirectory(); }
        internal string TitleOf(int card) { return titles[card].IsVisible ? titles[card].Text : null; }
        internal string AuthorOf(int card) { return authors[card].IsVisible ? authors[card].Text : null; }
        internal string AboutOf(int card) { return details[card].IsVisible ? details[card].Text : null; }
        internal bool HasPreview(int card) { return previews[card].Picture != null; }
        internal bool CanDownload(int card) { return downloads[card].IsVisible && downloads[card].IsEnabled; }
        internal bool CanRate(int card) { return ratings[card].IsVisible && ratings[card].IsEnabled; }
        internal string DownloadText(int card) { return downloads[card].Text; }
        internal string MetaOf(int card) { return metas[card].Text; }
        internal string StatsOf(int card) { return stats[card].IsVisible ? counts[card].Text + " | " + stats[card].Text : counts[card].Text; }
        internal Rect CardBox(int card) { return new Rect(Canvas.GetLeft(previews[card]), Canvas.GetTop(previews[card]), CardWide, Canvas.GetTop(downloads[card]) + downloads[card].Height - Canvas.GetTop(previews[card])); }
        internal Rect BoxOf(string name)
        {
            foreach (Control control in Page.Children)
                if (control.IsVisible && AutomationProperties.GetName(control) == name) return new Rect(Canvas.GetLeft(control), Canvas.GetTop(control), control.Width, control.Height);
            return new Rect();
        }

        private void FillDirectory()
        {
            shown = ModDirectory.Sort(ModDirectory.Filter(listings, search.Box.Text, kind), order);
            first = Math.Max(0, Math.Min(first, Math.Max(0, (shown.Count - 1) / Cards) * Cards));
            empty.IsVisible = shown.Count == 0 && !loading;
            empty.Text = listings.Count == 0 ? "Nothing to show from the mods directory." : "No mods match that.";
            for (int i = 0; i < kinds.Length; i++) { kinds[i].Picked = i == kind; kinds[i].InvalidateVisual(); }
            for (int i = 0; i < sorts.Length; i++) { sorts[i].Picked = i == order; sorts[i].InvalidateVisual(); }
            for (int i = 0; i < Cards; i++)
            {
                ModListing mod = first + i < shown.Count ? shown[first + i] : null;
                previews[i].IsVisible = titles[i].IsVisible = metas[i].IsVisible = counts[i].IsVisible = downloads[i].IsVisible = views[i].IsVisible = ratings[i].IsVisible = mod != null;
                authors[i].IsVisible = mod != null && mod.Author.Length > 0;
                details[i].IsVisible = mod != null && mod.About.Length > 0;
                stats[i].IsVisible = mod != null && statsLive;
                if (mod == null) { previews[i].Picture = null; continue; }
                bool installed = pet.ModList.All.Exists(m => m.File.Id == mod.Id), newer = installed && frame.UpdateFor(mod.Id) != null;
                titles[i].Text = mod.Title;
                authors[i].Text = mod.Author.Length > 0 ? "by " + mod.Author : "";
                details[i].Text = mod.About;
                ToolTip.SetTip(previews[i], new TextBlock { Text = mod.Title + (mod.Author.Length > 0 ? "\nby " + mod.Author : "") + (mod.About.Length > 0 ? "\n" + mod.About : ""), MaxWidth = 328, TextWrapping = TextWrapping.Wrap, FontFamily = MainframeTheme.Text, FontSize = MainframeTheme.Size, Foreground = MainframeTheme.White });
                AutomationProperties.SetName(previews[i], mod.Title + " preview");
                metas[i].Text = mod.Kind + (newer ? " Update available." : installed ? " Installed." : "");
                metas[i].Ink = newer ? MainframeTheme.Cyan : MainframeTheme.Faint;
                counts[i].Text = statsLive ? ModDirectory.DownloadLine(mod) : loading ? "Loading counts and ratings..." : "Counts and ratings unavailable.";
                stats[i].Text = ModDirectory.RatingLine(mod);
                downloads[i].Text = newer ? "Update" : installed ? "Reinstall" : "Download";
                downloads[i].IsEnabled = !working && !frame.ModsBusy;
                AutomationProperties.SetName(downloads[i], (newer ? "Update " : installed ? "Reinstall " : "Download ") + mod.Title);
                AutomationProperties.SetName(views[i], "View " + mod.Title);
                ratings[i].IsEnabled = !working && !frame.ModsBusy && statsLive && installed;
                ratings[i].Text = "Rate this mod";
                AutomationProperties.SetName(ratings[i], "Rate " + mod.Title);
                Bitmap picture = null;
                if (mod.PreviewSha != null) pictures.TryGetValue(mod.PreviewSha, out picture);
                previews[i].Picture = picture;
                foreach (Control control in new Control[] { titles[i], authors[i], details[i], metas[i], counts[i], stats[i], downloads[i], views[i], ratings[i], previews[i] }) control.InvalidateVisual();
                if (picture == null && mod.PreviewSha != null) LoadPreview(mod);
            }
            bool pages = shown.Count > Cards;
            back.IsVisible = next.IsVisible = page.IsVisible = pages;
            page.Text = "Page " + (first / Cards + 1) + " of " + (Math.Max(0, shown.Count - 1) / Cards + 1);
            page.InvalidateVisual(); empty.InvalidateVisual();
            back.IsEnabled = first > 0; next.IsEnabled = first + Cards < shown.Count;
        }

        private void LoadPreview(ModListing mod)
        {
            // Fast paging must not queue every page's image downloads and decodes at once.
            if (fetching.Count >= Cards || failed.Contains(mod.PreviewSha) || !fetching.Add(mod.PreviewSha)) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap made = null;
                try { made = ModDirectory.Picture(ModDirectory.Preview(mod, Path.Combine(pet.ModList.Folder, "previews"))); }
                catch (Exception) { }
                Dispatcher.UIThread.Post(delegate
                {
                    if (closed) { if (made != null) made.Dispose(); return; }
                    fetching.Remove(mod.PreviewSha);
                    if (made == null) failed.Add(mod.PreviewSha);
                    else pictures[mod.PreviewSha] = made;
                    FillDirectory();
                    // Paging through many mods used to keep every decoded preview until this window closed.
                    foreach (string key in new List<string>(pictures.Keys))
                    {
                        if (pictures.Count <= Cards * 2) break;
                        Bitmap old = pictures[key];
                        bool visible = false;
                        foreach (ModPreview preview in previews) if (preview.Picture == old) visible = true;
                        if (visible) continue;
                        pictures.Remove(key);
                        old.Dispose();
                    }
                });
            });
        }

        internal void Install(int card)
        {
            if (closed || working) return;
            if (frame.ModsBusy) { Say(frame.ModsAsking ? "Answer the code mod's box first." : "Wait for her mods to finish updating."); return; }
            if (first + card >= shown.Count) return;
            ModListing mod = shown[first + card];
            ModListing waiting = pet.ModList.All.Exists(m => m.File.Id == mod.Id) ? frame.UpdateFor(mod.Id) : null;
            string ready = waiting != null && waiting.Fetched != null && File.Exists(waiting.Fetched) ? waiting.Fetched : null;
            if (ready != null) waiting.Fetched = null;
            working = true; frame.ModsInstalling = true; Say((waiting != null ? "Updating " : "Downloading ") + mod.Title + "..."); Sync();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string file = ready, problem = null;
                if (file == null)
                {
                    try { file = ModDirectory.Download(mod, DownloadFolder); }
                    catch (Exception error) { problem = error is ModException ? error.Message : "Couldn't download that mod."; }
                }
                Dispatcher.UIThread.Post(delegate
                {
                    try
                    {
                        if (closed) return;
                        if (problem != null) Say(problem);
                        // An update isn't a new download, so only installs and reinstalls are counted.
                        else if (waiting != null) { frame.UpdateMod(file, mod.Id); Say(frame.ModStatusText); }
                        else if (frame.ImportMod(file))
                        {
                            Say(frame.ModStatusText);
                            mod.Downloads++;
                            ThreadPool.QueueUserWorkItem(delegate { try { ModDirectory.CountDownload(mod.Folder); } catch (Exception error) { Brain.Log("mods", -1, error.Message); } });
                        }
                        else Say(frame.ModStatusText);
                    }
                    finally { if (file != null) ModDirectory.Clean(file); working = false; frame.ModsInstalling = false; Sync(); }
                });
            });
        }

        // One mod's README at a time, over the mods window, and viewing another mod swaps it.
        internal void View(int card)
        {
            if (closed || first + card >= shown.Count) return;
            if (Readme != null) Readme.Close();
            ReadmeWindow made = new ReadmeWindow(pet, shown[first + card]);
            Readme = made;
            made.Closed += delegate { if (Readme == made) Readme = null; };
            made.Show(this);
        }

        internal void Rate(int card, int stars)
        {
            if (closed || working || frame.ModsBusy || !statsLive || stars < 1 || stars > 5 || first + card >= shown.Count) return;
            ModListing mod = shown[first + card];
            if (!pet.ModList.All.Exists(m => m.File.Id == mod.Id)) return;
            working = true; Say("Saving your rating..."); Sync();
            ThreadPool.QueueUserWorkItem(delegate
            {
                ModStats stats = null; string problem = null;
                try { stats = ModDirectory.Rate(mod.Folder, stars); }
                catch (Exception error) { problem = error is ModException ? error.Message : "Couldn't save your rating."; }
                Dispatcher.UIThread.Post(delegate
                {
                    if (closed) return;
                    working = false;
                    if (stats != null) { mod.Downloads = stats.Downloads; mod.Rating = stats.Rating; mod.Votes = stats.Votes; }
                    Say(problem ?? "Rating saved."); Sync();
                });
            });
        }

        internal string Crowded() { return Crowded(Page, Wide, Tall); }

        internal static string Crowded(Canvas page, int wide, int tall)
        {
            Rect pageBox = new Rect(0, 0, wide, tall);
            for (int i = 0; i < page.Children.Count; i++)
            {
                Control a = page.Children[i];
                if (!a.IsVisible) continue;
                Rect box = Box(a);
                if (!pageBox.Contains(box)) return "Outside: " + NameOf(a);
                NeonCaption caption = a as NeonCaption;
                NeonButton button = a as NeonButton;
                NeonEntry entry = a as NeonEntry;
                string wrong = caption != null ? caption.TextFits() : button != null ? button.TextFits() : entry != null ? entry.TextFits() : null;
                if (wrong != null) return "Text: " + wrong;
                for (int j = i + 1; j < page.Children.Count; j++)
                {
                    Control b = page.Children[j]; if (!b.IsVisible) continue;
                    Rect overlap = box.Intersect(Box(b));
                    if (overlap.Width > 0.5 && overlap.Height > 0.5) return NameOf(a) + " / " + NameOf(b);
                }
            }
            return null;
        }

        private static Rect Box(Control control)
        {
            double x = Canvas.GetLeft(control), y = Canvas.GetTop(control);
            NeonHead head = control as NeonHead;
            if (head != null) return new Rect(x + 14, y + 5, MainframeTheme.Words(head.Text, 40.0 / 3, true).Width, 19);
            return new Rect(x, y, control.Width, control.Height);
        }

        private static string NameOf(Control control)
        {
            return Avalonia.Automation.AutomationProperties.GetName(control) ?? (control as NeonCaption == null ? control.GetType().Name : ((NeonCaption)control).Text);
        }
    }
    // View on a mods window card, like Windows (issue #221): the mod's name, author and kind over the first few useful lines of
    // its README, or its description when it has none or GitHub doesn't answer in time. Learn more opens its folder on GitHub.
    internal sealed class ReadmeWindow : MainframeWindow
    {
        internal const int Wide = 520, Tall = 376;
        private readonly ModListing listing;
        private readonly NeonCaption body;
        private bool closed;
        internal bool Loading { get; private set; }
        internal bool FromReadme { get; private set; }
        internal string BodyText { get { return body.Text; } }
        internal string PageShown { get { return ModDirectory.Page + "/tree/HEAD/mods/" + listing.Folder; } }

        internal ReadmeWindow(Pet owner, ModListing listing) : base("View mod")
        {
            this.listing = listing;
            Steered = true; FitsScreen = true;
            ShowInTaskbar = false;
            Label("VIEW MOD", 24, 15, 320, 29, MainframeTheme.Rose, 20, true).Display = true;
            NeonButton shut = Put(Page, new NeonButton { Glyph = 2 }, Wide - 50, 20, 26, 22, "Close");
            shut.Click += delegate { Close(); };
            Label(listing.Title, 28, 52, 464, 22, MainframeTheme.White, 44.0 / 3, true);
            Label(string.IsNullOrEmpty(listing.Author) ? "" : "by " + listing.Author, 28, 76, 464, 18, MainframeTheme.Cyan);
            Label(listing.Kind + " " + Math.Max(1, listing.Size / 1024) + " KB.", 28, 96, 464, 18);
            body = Label("", 28, 122, 464, 200, MainframeTheme.White);
            body.Top = true;
            NeonButton more = Put(Page, new NeonButton { Text = "Learn more", Accent = MainframeTheme.Cyan, Loud = true }, 28, 332, 130, 26, "Learn more");
            more.Click += delegate { if (Program.Smoke == null) Pet.Browse(PageShown); };
            Closed += delegate { closed = true; };
            Fit(Wide, Tall, Pet.FrameSize(owner.Saved.MainframeSize) == 0 ? 1 : owner.Saved.MainframeSize / 100.0);
            Read();
        }

        private NeonCaption Label(string text, int x, int y, int width, int height, IBrush ink = null, double size = MainframeTheme.Size, bool bold = false)
        {
            return Put(Page, new NeonCaption { Text = text, Ink = ink ?? MainframeTheme.Faint, Size = size, Bold = bold, Ellipsis = true }, x, y, width, height);
        }

        // A README read earlier this session, or a mod without one, shows straight away.
        private void Read()
        {
            List<string> kept = ModDirectory.ReadmeKept(listing);
            if (kept != null || listing.ReadmeName == null) { ShowLines(kept); return; }
            Loading = true;
            body.Text = "Reading its README...";
            body.Ink = MainframeTheme.Faint;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> lines = null;
                try { lines = ModDirectory.Readme(listing); }
                catch (Exception) { }
                Dispatcher.UIThread.Post(delegate { if (!closed) ShowLines(lines); Loading = false; });
            });
        }

        private void ShowLines(List<string> lines)
        {
            FromReadme = lines != null && lines.Count > 0;
            body.Text = FromReadme ? string.Join("\n", lines) : string.IsNullOrEmpty(listing.About) ? "This mod has no description yet." : listing.About;
            body.Ink = MainframeTheme.White;
            body.InvalidateVisual();
        }

        internal string Crowded() { return ModsWindow.Crowded(Page, Wide, Tall); }
    }

    internal sealed class RemoteSheet : MainframeWindow
    {
        internal const int Wide = 600, Tall = 704, PhonesPerPage = 5;
        private readonly Func<RemoteView> read;
        private readonly Action<bool> change;
        private readonly Action newCode, closeCode, allowPhone, denyPhone, removePhones;
        private readonly Action<string> revokePhone;
        private readonly Func<string, bool> changeHost;
        private readonly DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        private readonly NeonSwitch power;
        private readonly NeonCaption status, idle, qrNote, askTitle, askName, codeLabel, askCode, askCheck, empty, page, note, hostNote, revokeNote;
        private readonly NeonCaption[] names = new NeonCaption[PhonesPerPage], states = new NeonCaption[PhonesPerPage], sources = new NeonCaption[PhonesPerPage];
        private readonly NeonButton[] revokes = new NeonButton[PhonesPerPage];
        private readonly NeonButton pair, showQr, allow, deny, back, next, removeAll;
        private readonly NeonEntry host;
        private readonly RemoteQrBox qr;
        private RemoteView view = new RemoteView();
        private string armedId, lastQr, revealedQr, lastHost, refusedText, refusedHost;
        private int first, armedAt;
        private bool syncing, closed, armedAll, streaming, hostRefused;
        internal readonly Dictionary<string, Control> Rows = new Dictionary<string, Control>();

        internal RemoteSheet(Func<RemoteView> read, Action<bool> change, Action newCode, Action closeCode, Action allow, Action deny, Action<string> revoke, Action removeAll, Func<string, bool> changeHost, double zoom = 1) : base("Remote")
        {
            this.read = read; this.change = change; this.newCode = newCode; this.closeCode = closeCode;
            allowPhone = allow; denyPhone = deny; revokePhone = revoke; removePhones = removeAll; this.changeHost = changeHost;
            ShowInTaskbar = false;
            Caption("Title", "REMOTE", 24, 15, 480, 29, MainframeTheme.Rose, 20, true).Display = true;
            Button("Close", "", 550, 20, 26, 22, Close).Glyph = 2;
            Caption("About", "Chat with Capri from your phone", 28, 52, 544, 20);
            power = Put(Page, new NeonSwitch { Text = "Remote", Hint = "Sealed end to end", Switch = 120 }, 28, 80, 544, 24, "Capri Remote"); Rows["Remote"] = power;
            HoldEnter(power);
            power.IsCheckedChanged += delegate { if (!syncing && !closed) { this.change(power.Checked); Sync(); } };
            status = Caption("Status", "", 28, 112, 544, 24, MainframeTheme.Faint, MainframeTheme.Size, true);
            Put(Page, new NeonHead { Text = "QR CODE" }, 14, 148, 284, 24, "QR code");
            Put(Page, new NeonHead { Text = "PHONES" }, 302, 148, 284, 24, "Phones");
            pair = Button("Pair", "Pair a phone", 178, 148, 114, 24, delegate { this.newCode(); }); pair.Accent = MainframeTheme.Cyan; pair.Loud = true;
            qr = Put(Page, new RemoteQrBox(this), 34, 184, 252, 252, "Pairing QR code"); Rows["QR"] = qr;
            qrNote = Caption("QR note", "", 28, 444, 264, 20, MainframeTheme.Faint, 34.0 / 3); qrNote.Align = TextAlignment.Center;
            idle = Caption("Idle", "", 28, 192, 264, 44);
            showQr = Button("Show QR", "Show QR", 106, 248, 108, 28, delegate { revealedQr = view.Qr; }); showQr.Accent = MainframeTheme.Cyan;
            askTitle = Caption("Ask title", "ALLOW THIS PHONE?", 28, 192, 264, 24, MainframeTheme.Rose, 14, true);
            askName = Caption("Ask name", "", 28, 220, 264, 36, MainframeTheme.White, 44.0 / 3, true);
            codeLabel = Caption("Code label", "CODE", 28, 264, 264, 18, MainframeTheme.Faint, 34.0 / 3);
            askCode = Caption("Code", "", 28, 286, 264, 46, MainframeTheme.Cyan, 104.0 / 3); askCode.Display = true;
            askCheck = Caption("Ask check", "Same code on the phone?", 28, 340, 264, 24);
            this.allow = Button("Allow", "Allow", 28, 376, 128, 28, delegate { allowPhone(); }); this.allow.Accent = MainframeTheme.Cyan; this.allow.Loud = true;
            this.deny = Button("Deny", "Deny", 164, 376, 128, 28, delegate { denyPhone(); }); this.deny.Accent = MainframeTheme.Hot;
            for (int i = 0; i < PhonesPerPage; i++)
            {
                int row = i, y = 184 + 58 * i;
                names[i] = Caption("Phone " + (i + 1), "", 316, y, 176, 20, MainframeTheme.White, 40.0 / 3, true);
                states[i] = Caption("Phone state " + (i + 1), "", 316, y + 20, 176, 16, MainframeTheme.Faint, 34.0 / 3);
                sources[i] = Caption("Phone source " + (i + 1), "", 316, y + 36, 256, 16, MainframeTheme.Faint, 34.0 / 3);
                revokes[i] = Button("Revoke " + (i + 1), "Revoke", 500, y + 5, 72, 26, delegate { Revoke(row); }); revokes[i].Accent = MainframeTheme.Hot;
            }
            empty = Caption("Empty", "No phones yet", 316, 192, 256, 24);
            back = Button("Back", "Back", 316, 480, 58, 24, delegate { first -= PhonesPerPage; });
            page = Caption("Page", "", 382, 480, 124, 24, MainframeTheme.Faint, 34.0 / 3); page.Align = TextAlignment.Center;
            next = Button("Next", "Next", 514, 480, 58, 24, delegate { first += PhonesPerPage; });
            this.removeAll = Button("Remove all phones", "Remove all phones", 316, 512, 256, 28, RemoveAll); this.removeAll.Accent = MainframeTheme.Hot;
            AutomationProperties.SetName(this.removeAll, "Remove all phones and pair again");
            revokeNote = Caption("Revoke note", "", 316, 546, 256, 32, MainframeTheme.Faint, 34.0 / 3);
            Put(Page, new NeonHead { Text = "RELAY" }, 14, 588, 572, 24, "Relay");
            host = Put(Page, new NeonEntry(RemoteLink.DefaultHost), 28, 620, 460, 28, "Relay host"); Rows["Relay host"] = host;
            AutomationProperties.SetName(host.Box, "Relay host");
            HoldEnter(host.Box);
            host.Box.PropertyChanged += delegate(object sender, AvaloniaPropertyChangedEventArgs e)
            {
                if (e.Property == TextBox.TextProperty && hostRefused) { hostRefused = false; Program.Guard(Sync); }
            };
            host.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; Program.Guard(SaveHost); } };
            Button("Save relay host", "Save", 496, 620, 76, 28, SaveHost);
            note = Caption("Note", "", 28, 656, 544, 24, MainframeTheme.Cyan);
            hostNote = Caption("Host note", "Not a relay host", 28, 656, 544, 20, MainframeTheme.Rose);
            List<Control> keys = new List<Control>();
            foreach (Control control in Page.Children) if (control.Focusable || control == host) keys.Add(control);
            for (int i = 0; i < keys.Count; i++) { keys[i].TabIndex = i; if (keys[i] == host) host.Box.TabIndex = i; }
            clock.Tick += Tick;
            Opened += delegate { Sync(); clock.Start(); };
            ScalingChanged += delegate { qr.InvalidateVisual(); };
            SizeChanged += delegate { qr.InvalidateVisual(); };
            Scroll.ScrollChanged += delegate { qr.InvalidateVisual(); };
            Closed += delegate { closed = true; clock.Stop(); clock.Tick -= Tick; qr.Url = null; Program.Guard(this.closeCode); };
            Fit(Wide, Tall, zoom);
            Sync();
        }

        private NeonCaption Caption(string name, string text, int x, int y, int width, int height, IBrush ink = null, double size = MainframeTheme.Size, bool bold = false)
        {
            NeonCaption caption = Put(Page, new NeonCaption { Text = text, Ink = ink ?? MainframeTheme.Faint, Size = size, Bold = bold, Ellipsis = true }, x, y, width, height, text.Length > 0 ? text : name);
            Rows[name] = caption; return caption;
        }

        private NeonButton Button(string name, string text, int x, int y, int width, int height, Action action)
        {
            NeonButton button = Put(Page, new NeonButton { Text = text }, x, y, width, height, name);
            HoldEnter(button);
            Rows[name] = button;
            button.Click += delegate { if (closed) return; action(); Sync(); };
            return button;
        }

        private static void HoldEnter(Control control)
        {
            bool held = false;
            control.AddHandler(KeyDownEvent, delegate(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Enter) return;
                if (held) e.Handled = true;
                else held = true;
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            control.AddHandler(KeyUpEvent, delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) held = false; }, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
            control.LostFocus += delegate { held = false; };
        }

        private static void Say(NeonCaption caption, string text)
        {
            caption.Text = text ?? "";
            AutomationProperties.SetName(caption, caption.Text);
        }

        private static void Tip(Control control, string text)
        {
            TextBlock tip = ToolTip.GetTip(control) as TextBlock;
            if (tip != null && tip.Text == text) return;
            ToolTip.SetTip(control, new TextBlock { Text = text, MaxWidth = 320, TextWrapping = TextWrapping.Wrap, FontFamily = MainframeTheme.Text, FontSize = MainframeTheme.Size, Foreground = MainframeTheme.White });
        }

        private void Tick(object sender, EventArgs e) { Program.Guard(Sync); }

        internal void Sync()
        {
            if (closed || syncing) return;
            syncing = true;
            try
            {
                try { view = read() ?? new RemoteView(); }
                catch
                {
                    qr.Url = null; qr.IsVisible = false;
                    revealedQr = null; qrNote.IsVisible = showQr.IsVisible = false;
                    throw;
                }
                MainframeWindow frame = Owner as MainframeWindow;
                double zoom = frame == null ? Zoom : frame.Zoom;
                if (double.IsNaN(Page.Width) || Zoom != zoom) Fit(Wide, Tall, zoom);
                if (streaming != Hands.Streaming || lastQr != view.Qr) revealedQr = null;
                streaming = Hands.Streaming; lastQr = view.Qr;
                first = Math.Max(0, Math.Min(first, Math.Max(0, (view.Phones.Count - 1) / PhonesPerPage) * PhonesPerPage));
                if (unchecked(Environment.TickCount - armedAt) > 4000) { armedId = null; armedAll = false; }
                if (armedId != null && !view.Phones.Exists(delegate(RemoteDevice phone) { return phone.Id == armedId; })) armedId = null;
                power.Checked = view.On;
                IBrush tone;
                Say(status, StatusLine(view, out tone)); status.Ink = tone; status.InvalidateVisual();
                bool asking = view.Ask != null, linking = !asking && view.LinkFor != null;
                bool expired = view.Expired || view.Qr != null && view.QrSeconds <= 0;
                bool showing = view.On && view.Ready && !asking && !linking && !expired && view.Qr != null;
                bool hidden = showing && streaming && revealedQr != view.Qr;
                qr.Url = showing && !hidden ? view.Qr : null; qr.IsVisible = showing && !hidden;
                showQr.IsVisible = hidden;
                qrNote.IsVisible = showing && !hidden;
                Say(qrNote, showing ? "SCAN WITH YOUR PHONE \u00b7 " + view.QrSeconds + (view.QrSeconds == 1 ? " SECOND LEFT" : " SECONDS LEFT") : "");
                idle.IsVisible = !asking && (!showing || hidden);
                Say(idle, hidden ? "QR hidden while streaming" : !view.On ? "Turn Remote on first" : !view.Ready ? "Waiting for the relay" : expired ? "That code expired" : linking ? "Pairing link sent to " + view.LinkFor : "No code open");
                askTitle.IsVisible = askName.IsVisible = codeLabel.IsVisible = askCode.IsVisible = askCheck.IsVisible = allow.IsVisible = deny.IsVisible = asking;
                Say(askName, asking ? view.Ask.Name : ""); Say(askCode, asking ? view.Ask.Code : "");
                if (asking) Tip(askName, view.Ask.Name);
                allow.IsEnabled = deny.IsEnabled = view.On && view.Ready;
                pair.Text = showing || expired ? "New code" : "Pair a phone"; AutomationProperties.SetName(pair, pair.Text);
                pair.IsEnabled = view.On && view.Ready && !asking;
                for (int i = 0; i < PhonesPerPage; i++)
                {
                    bool present = first + i < view.Phones.Count;
                    names[i].IsVisible = states[i].IsVisible = revokes[i].IsVisible = present;
                    sources[i].IsVisible = false;
                    if (!present) continue;
                    RemoteDevice phone = view.Phones[first + i];
                    bool online = view.Online.Contains(phone.Id);
                    Say(names[i], phone.Name); Tip(names[i], phone.Name);
                    Say(states[i], online ? "CONNECTED" : "ADDED " + phone.Added.ToLocalTime().ToString("d MMM", CultureInfo.CurrentCulture).ToUpperInvariant());
                    states[i].Ink = online ? MainframeTheme.Cyan : MainframeTheme.Faint; states[i].InvalidateVisual();
                    string from = phone.From;
                    if (string.IsNullOrEmpty(from) && phone.Parent != null)
                    {
                        RemoteDevice parent = view.Phones.Find(delegate(RemoteDevice found) { return found.Id == phone.Parent; });
                        if (parent != null) from = parent.Name;
                    }
                    bool linked = phone.From != null || phone.Parent != null;
                    sources[i].IsVisible = linked;
                    Say(sources[i], linked ? "BY LINK" + (string.IsNullOrEmpty(from) ? "" : " \u00b7 " + from) : "");
                    if (linked) Tip(sources[i], sources[i].Text);
                    revokes[i].Text = armedId == phone.Id ? "Sure?" : "Revoke"; revokes[i].Loud = armedId == phone.Id;
                    AutomationProperties.SetName(revokes[i], (armedId == phone.Id ? "Sure? Revoke " : "Revoke ") + phone.Name); revokes[i].InvalidateVisual();
                }
                empty.IsVisible = view.Phones.Count == 0;
                back.IsVisible = next.IsVisible = page.IsVisible = view.Phones.Count > PhonesPerPage;
                back.IsEnabled = first > 0; next.IsEnabled = first + PhonesPerPage < view.Phones.Count;
                Say(page, "Page " + (first / PhonesPerPage + 1) + " of " + Math.Max(1, (view.Phones.Count + PhonesPerPage - 1) / PhonesPerPage));
                removeAll.Text = armedAll ? "Sure?" : "Remove all phones"; removeAll.Loud = armedAll; removeAll.InvalidateVisual();
                AutomationProperties.SetName(removeAll, armedAll ? "Sure? Remove all phones and pair again" : "Remove all phones and pair again");
                Say(revokeNote, view.Phones.Exists(delegate(RemoteDevice phone) { return phone.Parent != null; }) ? "Revoke also removes the phones its links added" : ""); revokeNote.IsVisible = revokeNote.Text.Length > 0;
                if (!host.Box.IsKeyboardFocusWithin && lastHost != view.Host) { host.Box.Text = view.Host == RemoteLink.DefaultHost ? "" : view.Host; lastHost = view.Host; }
                if (hostRefused && (refusedText != (host.Box.Text ?? "") || refusedHost != view.Host)) hostRefused = false;
                hostNote.IsVisible = hostRefused;
                Canvas.SetTop(note, hostRefused ? 676 : 656); note.Height = hostRefused ? 20 : 24;
                Say(note, view.Note); note.IsVisible = note.Text.Length > 0;
            }
            finally { syncing = false; }
        }

        private static string StatusLine(RemoteView shown, out IBrush tone)
        {
            tone = MainframeTheme.Faint;
            switch (shown.Status)
            {
                case "online":
                    tone = MainframeTheme.Cyan;
                    int count = shown.Online.Count;
                    return "ONLINE \u00b7 " + (count == 0 ? "NO PHONES CONNECTED" : count + (count == 1 ? " PHONE CONNECTED" : " PHONES CONNECTED"));
                case "connecting": return "CONNECTING";
                case "retrying": tone = MainframeTheme.Rose; return "CAN'T REACH THE RELAY \u00b7 RETRYING";
                case "replaced": tone = MainframeTheme.Rose; return "ANOTHER CAPRI TOOK OVER \u00b7 TURN OFF AND ON";
                case "bad-host": tone = MainframeTheme.Rose; return "BAD RELAY HOST";
                case "off": return "OFF";
                default: return "OFF";
            }
        }

        private void Revoke(int row)
        {
            if (row < 0 || row >= PhonesPerPage || first + row >= view.Phones.Count) return;
            string id = view.Phones[first + row].Id;
            armedAll = false;
            if (armedId != id || unchecked(Environment.TickCount - armedAt) > 4000) { armedId = id; armedAt = Environment.TickCount; return; }
            armedId = null; revokePhone(id);
        }

        private void RemoveAll()
        {
            armedId = null;
            if (!armedAll || unchecked(Environment.TickCount - armedAt) > 4000) { armedAll = true; armedAt = Environment.TickCount; return; }
            armedAll = false; removePhones();
        }

        private void SaveHost()
        {
            if (closed) return;
            string text = host.Box.Text ?? "";
            hostRefused = !changeHost(text);
            refusedText = text; refusedHost = view.Host;
            Sync();
        }

        internal string Crowded()
        {
            Rect pageBox = new Rect(0, 0, Wide, Tall);
            for (int i = 0; i < Page.Children.Count; i++)
            {
                Control a = Page.Children[i]; if (!a.IsVisible) continue;
                Rect box = Box(a);
                if (!pageBox.Contains(box)) return "Outside: " + AutomationProperties.GetName(a);
                NeonCaption caption = a as NeonCaption; NeonButton button = a as NeonButton; NeonEntry entry = a as NeonEntry; NeonSwitch toggle = a as NeonSwitch;
                string wrong = caption != null ? TextFits(caption) : button != null ? button.TextFits() : entry != null ? entry.TextFits() : toggle != null ? TextFits(toggle) : null;
                if (wrong != null) return "Text: " + wrong;
                for (int j = i + 1; j < Page.Children.Count; j++)
                {
                    Control b = Page.Children[j]; if (!b.IsVisible) continue;
                    Rect overlap = box.Intersect(Box(b));
                    if (overlap.Width > 0.5 && overlap.Height > 0.5) return AutomationProperties.GetName(a) + " / " + AutomationProperties.GetName(b);
                }
            }
            return null;
        }

        private string TextFits(NeonCaption caption)
        {
            bool name = caption == askName || Array.IndexOf(names, caption) >= 0 || Array.IndexOf(sources, caption) >= 0 || caption == idle && view.LinkFor != null;
            return TextFits(caption.Text, caption.Width, caption.Height, caption.Size, caption.Bold, caption.Display, caption.Align, name && caption.Ellipsis);
        }

        private static string TextFits(NeonSwitch toggle)
        {
            double room = toggle.Width - toggle.Switch - 10;
            string wrong = TextFits(toggle.Text, room, toggle.Height);
            if (wrong != null) return wrong;
            double after = MainframeTheme.Words(toggle.Text).Width + 10;
            if (toggle.Hint == null) return null;
            if (after + MainframeTheme.Words(toggle.Hint, 34.0 / 3).Width > room) return toggle.Hint;
            return TextFits(toggle.Hint, room - after, toggle.Height, 34.0 / 3);
        }

        private static string TextFits(string text, double width, double height, double size = MainframeTheme.Size, bool bold = false, bool display = false, TextAlignment align = TextAlignment.Left, bool ellipsis = false)
        {
            if (string.IsNullOrEmpty(text)) return null;
            if (width <= 0 || height <= 0) return text;
            FormattedText words = MainframeTheme.Words(text, size, bold, display: display);
            words.MaxTextWidth = width; words.Trimming = TextTrimming.CharacterEllipsis; words.TextAlignment = align;
            if (ellipsis) words.MaxTextHeight = height;
            return words.Width > width + 0.5 || words.Height > height + 0.5 || words.Height == 0 ? text : null;
        }

        private static Rect Box(Control control)
        {
            double x = Canvas.GetLeft(control), y = Canvas.GetTop(control);
            NeonHead head = control as NeonHead;
            return head == null ? new Rect(x, y, control.Width, control.Height) : new Rect(x + 14, y + 5, MainframeTheme.Words(head.Text, 40.0 / 3, true).Width, 19);
        }

        internal static Dictionary<string, RemoteView> Samples()
        {
            Dictionary<string, RemoteView> views = new Dictionary<string, RemoteView>();
            foreach (string name in new[] { "off", "connecting", "ready", "qr", "qr-streaming", "expired", "asking", "online", "seven-phones", "unreadable", "long", "link", "retrying", "replaced", "bad-host", "two-online", "online-note", "orphan-link", "long-link" })
                views[name] = new RemoteView { On = true, Ready = true, Status = "online" };
            views["off"] = new RemoteView();
            views["connecting"].Ready = false; views["connecting"].Status = "connecting";
            string url = RemoteCrypto.QrUrl(RemoteCrypto.B64u(new byte[16]), RemoteCrypto.B64u(new byte[16]), RemoteCrypto.B64u(new byte[32]));
            views["qr"].Qr = views["qr-streaming"].Qr = url;
            views["qr"].QrSeconds = views["qr-streaming"].QrSeconds = 90;
            views["expired"].Expired = true; views["expired"].Qr = url;
            views["asking"].Ask = new RemoteAsk { Pending = "sample", Name = "Lachy's Pixel 9 Pro XL", Code = "318 338", App = "remote-web/0.1.0" };
            DateTime added = new DateTime(2026, 11, 8, 9, 30, 0, DateTimeKind.Utc);
            foreach (string name in new[] { "online", "seven-phones", "long", "link", "two-online", "online-note", "orphan-link", "long-link" })
            {
                for (int i = 0; i < (name == "seven-phones" ? 7 : name == "two-online" ? 2 : 1); i++)
                {
                    byte[] id = new byte[16]; id[15] = (byte)(i + 1);
                    views[name].Phones.Add(new RemoteDevice { Id = RemoteCrypto.B64u(id), Name = i == 0 ? "Lachy's Pixel 9 Pro XL" : "Phone " + (i + 1), Added = added.AddDays(-i) });
                }
                views[name].Online.Add(views[name].Phones[0].Id);
            }
            views["seven-phones"].Phones[6].From = views["seven-phones"].Phones[0].Name;
            views["seven-phones"].Phones[6].Parent = views["seven-phones"].Phones[0].Id;
            views["unreadable"] = new RemoteView { Note = "The saved phones couldn't be read. Remove all phones to start again." };
            string longName = "Lachy's Samsung Galaxy S26 Ultra with a very long phone name that must stay inside the sheet";
            views["long"].Host = "relay-with-a-very-long-name.for-the-family-phones.on-another-long-subdomain.example:8443";
            views["long"].Phones[0].Name = longName;
            views["long"].Ask = new RemoteAsk { Pending = "long-sample", Name = longName, Code = "318 338", App = "remote-web/0.1.0" };
            views["link"].LinkFor = views["link"].Phones[0].Name; views["link"].QrSeconds = 90;
            foreach (string name in new[] { "retrying", "replaced" }) { views[name].Status = name; views[name].Ready = false; }
            views["bad-host"] = new RemoteView { Note = "That relay host isn't valid." };
            views["two-online"].Online.Add(views["two-online"].Phones[1].Id);
            views["online-note"].Note = "That phone wasn't paired. Try a new code.";
            byte[] missing = new byte[16]; missing[15] = 9;
            views["orphan-link"].Phones[0].Parent = RemoteCrypto.B64u(missing); views["orphan-link"].Online.Clear();
            views["long-link"].Phones[0].Name = views["long-link"].LinkFor = longName; views["long-link"].QrSeconds = 90;
            return views;
        }
    }

    internal sealed class RemoteQrBox : Control
    {
        private static readonly IBrush Paper = new SolidColorBrush(Color.FromRgb(242, 242, 246)), Ink = new SolidColorBrush(Color.FromRgb(10, 10, 16));
        private readonly MainframeWindow frame;
        private RemoteQr code;
        private string url;
        private double zoom, dpi;
        internal int PixelUnit { get; private set; }
        internal Rect QuietBox { get; private set; }

        internal RemoteQrBox(MainframeWindow frame) { this.frame = frame; IsHitTestVisible = false; }

        internal string Url
        {
            get { return url; }
            set
            {
                if (url != value) { url = value; code = null; PixelUnit = 0; QuietBox = new Rect(); }
                if (code == null || zoom != frame.Zoom || dpi != frame.RenderScaling) InvalidateVisual();
            }
        }

        internal static Rect Pixels(int modules, Size size, double scale, Point origin, out int unit)
        {
            double left = Math.Ceiling(origin.X + 6 * scale), top = Math.Ceiling(origin.Y + 6 * scale);
            double wide = Math.Floor(origin.X + (size.Width - 6) * scale) - left, tall = Math.Floor(origin.Y + (size.Height - 6) * scale) - top;
            unit = (int)Math.Floor(Math.Min(wide, tall) / modules);
            if (unit < 1) { unit = 0; return new Rect(); }
            int side = unit * modules;
            return new Rect((left + Math.Floor((wide - side) / 2) - origin.X) / scale, (top + Math.Floor((tall - side) / 2) - origin.Y) / scale, side / scale, side / scale);
        }

        public override void Render(DrawingContext context)
        {
            if (url == null) return;
            if (code == null || zoom != frame.Zoom || dpi != frame.RenderScaling)
            {
                zoom = frame.Zoom; dpi = frame.RenderScaling; code = RemoteQr.Encode(url);
            }
            context.DrawGeometry(Paper, null, MainframeTheme.Cut(new Rect(Bounds.Size), br: 12));
            Point? point = this.TranslatePoint(new Point(), frame);
            if (!point.HasValue) return;
            double scale = zoom * dpi;
            int pixels;
            QuietBox = Pixels(code.Size + 8, Bounds.Size, scale, new Point(point.Value.X * dpi, point.Value.Y * dpi), out pixels); PixelUnit = pixels;
            if (pixels == 0) return;
            double unit = pixels / scale, left = QuietBox.X + 4 * unit, top = QuietBox.Y + 4 * unit;
            using (context.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
                for (int y = 0; y < code.Size; y++)
                    for (int x = 0; x < code.Size; x++)
                        if (code.Dark(x, y)) context.DrawRectangle(Ink, null, new Rect(left + x * unit, top + y * unit, unit, unit));
        }
    }

    internal sealed class CustomProviderList
    {
        private readonly Pet pet;

        internal CustomProviderList(Pet owner) { pet = owner; }

        internal string SelectedId { get; private set; }
        internal string Problem { get; private set; }

        private List<ProviderEndpoint> Live()
        {
            List<ProviderEndpoint> listed = new List<ProviderEndpoint>();
            if (pet.Saved.ProviderEndpoints != null) foreach (ProviderEndpoint endpoint in pet.Saved.ProviderEndpoints) if (endpoint != null) listed.Add(endpoint);
            return listed;
        }

        internal int Count { get { return Live().Count; } }
        internal bool Empty { get { return Live().Count == 0; } }
        internal ProviderEndpoint Selected
        {
            get { return SelectedId == null ? null : Pet.EndpointFor(pet.Saved, SelectedId); }
        }
        internal int SelectedIndex
        {
            get
            {
                if (SelectedId == null) return -1;
                List<ProviderEndpoint> listed = Live();
                for (int i = 0; i < listed.Count; i++) if (listed[i].Id == SelectedId) return i;
                return -1;
            }
        }
        internal bool SelectedActive { get { return pet.IsActiveEndpoint(Selected); } }

        internal string[] Labels()
        {
            List<string> labels = new List<string>();
            labels.Add("New provider");
            foreach (ProviderEndpoint endpoint in Live()) labels.Add(endpoint.Name + " \u00b7 " + endpoint.Address);
            return labels.ToArray();
        }
        internal void Select(int at)
        {
            List<ProviderEndpoint> listed = Live();
            SelectedId = at <= 0 || at > listed.Count ? null : listed[at - 1].Id;
            Problem = null;
        }
        internal void SelectActive()
        {
            SelectedId = Pet.EndpointIdOf(pet.Saved.BrainProvider);
            if (!SelectedActive) SelectedId = null;
        }

        internal void Save(string name, string address, string key, bool add, bool connect, Action<string> report)
        {
            pet.SaveNamedProvider(add ? null : SelectedId, name, address, key, connect, problem =>
            {
                if (problem == null && add) SelectedId = Live()[Count - 1].Id;
                report(problem);
            });
        }

        internal bool Forget()
        {
            ProviderEndpoint endpoint = Selected;
            if (endpoint == null) { Problem = "Pick a provider first."; return false; }
            int at = SelectedIndex;
            string id = endpoint.Id;
            Problem = null;
            if (!pet.RemoveEndpoint(id, out string problem)) { Problem = problem ?? "Couldn't remove that provider."; return false; }
            List<ProviderEndpoint> left = Live();
            SelectedId = left.Count == 0 ? null : left[Math.Min(at, left.Count - 1)].Id;
            return true;
        }

        internal void PickModel(string model)
        {
            if (!SelectedActive || string.IsNullOrEmpty(model) || Array.IndexOf(pet.MainframeModels, model) < 0) return;
            pet.MainframePickListedModel(model);
        }
    }

    internal sealed class PrivacySheet : MainframeWindow
    {
        private const int Wide = 480, Inset = 28, Room = Wide - 2 * Inset;
        private const double NoteSize = 34.0 / 3;
        private readonly Pet pet;
        private readonly DispatcherTimer status = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        private readonly Dictionary<string, NeonCaption> notes = new Dictionary<string, NeonCaption>();
        private readonly NeonHead other;
        private int? revision;
        private double high;
        private bool syncing;
        internal readonly Dictionary<string, NeonSwitch> Rows = new Dictionary<string, NeonSwitch>();

        internal PrivacySheet(Pet owner) : base("Privacy")
        {
            pet = owner;
            Steered = true;
            FitsScreen = true;
            ShowInTaskbar = false;
            var title = Put(Page, new NeonCaption { Text = "PRIVACY >", Size = 20, Bold = true, Display = true }, 24, 15, 288, 29);
            var close = Put(Page, new NeonButton { Glyph = 2 }, Wide - 50, 20, 26, 22, "Close");
            close.Click += delegate { Close(); };
            PinHeader(title);
            PinHeader(close);
            other = Put(Page, new NeonHead { Text = "Other" }, 0, 0, Wide, 29);
            AddRow("", "Offline", "Pause outside connections. Local connections still work.");
            foreach (NetPlace place in NetGate.Places) AddRow(place.Id, place.Name, place.Sends);
            foreach (NetPlace place in NetGate.Groups) AddRow(place.Id, place.Name, place.Sends);
            Sync();
            Opened += delegate { FitPage(); status.Start(); };
            status.Tick += delegate { Program.Guard(Sync); };
            Closed += delegate { status.Stop(); };
        }

        private void AddRow(string id, string name, string help)
        {
            var toggle = Put(Page, new NeonSwitch { Text = name, Switch = 68 }, Inset, 0, Room, 22, name);
            Rows.Add(id, toggle);
            ToolTip.SetTip(toggle, help);
            AutomationProperties.SetHelpText(toggle, help);
            toggle.IsCheckedChanged += delegate
            {
                if (syncing) return;
                if (id == "points") pet.SetPointsOn(toggle.Checked);
                else if (id == "") NetGate.Offline = toggle.Checked;
                else NetGate.Set(id, toggle.Checked);
                Sync();
            };
            notes.Add(id, Put(Page, new NeonCaption { Ink = MainframeTheme.Faint, Size = NoteSize, Top = true, Wrap = true }, Inset, 0, Room, 18));
        }

        private void FitPage()
        {
            Fit(Wide, high, Pet.FrameSize(pet.Saved.MainframeSize) == 0 ? 1 : pet.Saved.MainframeSize / 100.0);
        }

        private int PositionRow(string id, string note, int y)
        {
            var toggle = Rows[id];
            var caption = notes[id];
            toggle.Checked = id == "points" ? pet.PointsOn : id == "" ? NetGate.Offline : NetGate.On(id);
            Canvas.SetTop(toggle, y);
            Canvas.SetTop(caption, y + 24);
            caption.Text = note;
            var words = MainframeTheme.Words(note, NoteSize);
            words.MaxTextWidth = Room;
            caption.Height = Math.Max(16, Math.Ceiling(words.Height) + 2);
            return y + 30 + (int)caption.Height;
        }

        internal void Sync()
        {
            int current = NetGate.Revision;
            if (revision == current) return;
            syncing = true;
            try
            {
                int y = PositionRow("", "Pause outside connections. Local connections still work.", 60);
                foreach (NetPlace place in NetGate.Places)
                {
                    string note = NetGate.Hosts(place.Id);
                    if (place.Id == "points") note = pet.PointsSettingNote + "\n" + note;
                    y = PositionRow(place.Id, note, y);
                }
                foreach (NetPlace place in NetGate.Groups) y = PositionRow(place.Id, NetGate.Hosts(place.Id), y);
                string[] seen = NetGate.Seen();
                other.IsVisible = seen.Length > 0;
                Canvas.SetTop(other, y + 2);
                if (other.IsVisible) y += 36;
                foreach (string host in seen)
                {
                    if (!Rows.ContainsKey(host)) AddRow(host, host, "Allow Capri to connect to this host.");
                    y = PositionRow(host, host, y);
                }
                high = y + 18;
                if (IsVisible) FitPage();
                revision = current;
            }
            finally { syncing = false; }
        }
    }

    internal sealed class MainframeSheet : MainframeWindow
    {
        private readonly Pet pet;
        private readonly List<Action> readers = new List<Action>();
        private readonly DispatcherTimer status = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        private bool syncing, closed;
        private readonly double wide;
        internal readonly Dictionary<string, Control> Rows = new Dictionary<string, Control>();

        // Windows names a sheet's window and its neon heading separately ("Capri spend" / "SPEND >"); most cross sheets pass one, Spend both.
        internal MainframeSheet(Pet owner, string title, string kind, string caption = null) : base(title)
        {
            pet = owner;
            wide = kind == "layers" || kind == "brain" ? 760 : kind == "vault" ? 520 : 380;
            if (kind == "brain") { Steered = true; FitsScreen = true; }
            ShowInTaskbar = false;
            Put(Page, new NeonCaption { Text = caption ?? title, Size = 20, Bold = true, Display = true }, 24, 15, 288, 29);
            var close = Button("", (int)wide - 50, 20, 26, 22, Close); close.Glyph = 2;
            double height = kind == "server" ? Server() : kind == "fishvoice" ? FishVoice() : kind == "brain" ? BrainSheet() : kind == "provider" ? Provider() : kind == "layers" ? Layers() : kind == "vault" ? Vault() : kind == "thinking" ? ThinkingExtra() : kind == "uninstall" ? Uninstalling() : kind == "spend" ? Spent() : SecurityRows();
            Opened += (_, _) => { Fit(wide, height, Pet.FrameSize(pet.Saved.MainframeSize) == 0 ? 1 : pet.Saved.MainframeSize / 100.0); Sync(); status.Start(); };
            pet.SettingsChanged += Sync;
            status.Tick += (_, _) => Program.Guard(Sync);
            Closed += (_, _) => { closed = true; status.Stop(); pet.SettingsChanged -= Sync; };
        }
        private NeonButton Button(string text, int x, int y, int width, int height, Action action)
        {
            var button = Put(Page, new NeonButton { Text = text }, x, y, width, height, text);
            Rows[text] = button;
            button.Click += (_, _) => { action(); Sync(); };
            return button;
        }
        private void Caption(string text, int x, int y, int width, int height, IBrush ink = null, double size = MainframeTheme.Size)
        {
            Put(Page, new NeonCaption { Text = text, Ink = ink ?? MainframeTheme.Rose, Size = size }, x, y, width, height);
        }
        private NeonEntry Input(string name, string cue, int x, int y, int width, Func<string> read)
        {
            Caption(name, x, y, width, 18);
            var entry = Put(Page, new NeonEntry(cue), x, y + 20, width, 28, name);
            Rows[name] = entry;
            string last = null;
            readers.Add(() => { string value = read(); if (!entry.Box.IsKeyboardFocusWithin && last != value) { entry.Box.Text = value; last = value; } });
            return entry;
        }
        private double Server()
        {
            Caption("OpenAI speech API", 28, 52, 328, 18, MainframeTheme.Faint, 34.0 / 3);
            var address = Input("Address", LocalSpeaker.Default, 28, 84, 328, () => pet.MainframeLocalAddress);
            var model = Input("Model", "Optional", 28, 140, 160, () => pet.MainframeLocalModel);
            var voice = Input("Voice", "Optional", 196, 140, 160, () => pet.MainframeLocalVoice);
            Caption("Format", 28, 196, 146, 18);
            var format = Put(Page, new NeonPicker(), 184, 193, 172, 22, "Format");
            format.Options(new[] { "WAV", "PCM 24 kHz" }); Rows["Format"] = format;
            format.Changed += i => { if (!syncing) pet.SetLocalVoice("format", i == 1 ? LocalSpeaker.Pcm : "wav"); };
            readers.Add(() => format.Selected = pet.MainframeLocalFormat == LocalSpeaker.Pcm ? 1 : 0);
            var note = Put(Page, new NeonCaption { Ink = MainframeTheme.Faint, Ellipsis = true }, 28, 264, 328, 20);
            Func<bool> save = () =>
            {
                string url = address.Box.Text ?? "", modelName = model.Box.Text ?? "", voiceName = voice.Box.Text ?? "";
                try { if (url.Trim().Length > 0 && url.Trim() != "-") LocalSpeaker.Endpoint(url.Trim()); }
                catch (VoiceException error) { note.Text = error.Message; note.InvalidateVisual(); return false; }
                pet.SetLocalVoice("url", url); pet.SetLocalVoice("model", modelName); pet.SetLocalVoice("voice", voiceName);
                note.Text = "Saved."; note.InvalidateVisual();
                return true;
            };
            Button("Test voice", 28, 224, 84, 28, () => { if (save() && Program.Smoke == null) pet.HearStyle(); });
            Button("Save", 120, 224, 150, 28, () => save()).Accent = MainframeTheme.Cyan;
            Button("Cancel", 278, 224, 78, 28, Close);
            foreach (var entry in new[] { address, model, voice }) entry.Box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Program.Guard(() => save()); } };
            return 300;
        }
        private double FishVoice()
        {
            var notice = Put(Page, new NeonCaption { Ink = MainframeTheme.Faint, Size = 34.0 / 3, Wrap = true, Top = true }, 28, 52, 328, 68, "Notice"); Rows["Notice"] = notice;
            notice.Text = Pet.FishVoiceWindow + ". " + Pet.FishVoiceFuture + ". " + Pet.CloudVoiceFailure + ".";
            Caption("Model", 28, 126, 160, 18);
            var model = Put(Page, new NeonCaption { Ink = MainframeTheme.Cyan, Ellipsis = true, Text = FishSpeaker.Free }, 28, 146, 160, 28, "Model"); Rows["Model"] = model;
            Caption("Voice", 196, 126, 160, 18);
            var voice = Put(Page, new NeonEntry("") { Cue = "Voice ID or link" }, 196, 146, 160, 28, "Voice"); Rows["Voice"] = voice;
            Caption("API key", 28, 182, 244, 18);
            Button("Get key", 280, 178, 76, 20, () => { if (Program.Smoke == null) Pet.Browse(Pet.CloudVoiceGuideUrl(Speakers.Fish)); });
            var key = Put(Page, new NeonEntry("", true), 28, 202, 244, 28, "API key"); Rows["API key"] = key;
            var note = Put(Page, new NeonCaption { Ink = MainframeTheme.Faint, Ellipsis = true }, 28, 278, 328, 20, "Note"); Rows["Note"] = note;
            string lastVoice = null;
            Action<string> say = text => { note.Text = text; ToolTip.SetTip(note, text); note.InvalidateVisual(); };
            var forget = Button("Forget", 280, 202, 76, 28, () => { key.Box.Text = ""; pet.ForgetFishKey(); say("Key forgotten."); });
            forget.Accent = MainframeTheme.Hot;
            Func<bool, bool> save = testing =>
            {
                pet.SetFishVoice(voice.Box.Text);
                lastVoice = pet.MainframeFishVoiceId ?? "";
                voice.Box.Text = lastVoice;
                string typedKey = (key.Box.Text ?? "").Trim();
                if (typedKey.Length > 0)
                {
                    pet.SaveFishKey(typedKey);
                    if (pet.MainframeFishKey != typedKey) { say("Couldn't save your Fish Audio key."); return false; }
                    key.Box.Text = "";
                }
                pet.MainframeCloudVoicePick(Speakers.Fish);
                bool ready = pet.MainframeFishKey != null;
                if (testing && !ready) { say("Paste your Fish Audio key first."); return false; }
                say(typedKey.Length > 0 ? "Key saved." : ready ? "Saved." : "Voice saved. Paste a key to speak.");
                return true;
            };
            Button("Test voice", 28, 242, 84, 28, () => { if (save(true) && Program.Smoke == null) pet.HearStyle(); });
            Button("Save", 120, 242, 150, 28, () => save(false)).Accent = MainframeTheme.Cyan;
            Button("Cancel", 278, 242, 78, 28, Close);
            readers.Add(() =>
            {
                string currentVoice = pet.MainframeFishVoiceId ?? "";
                if (lastVoice == null || (!voice.Box.IsKeyboardFocusWithin && lastVoice != currentVoice)) voice.Box.Text = lastVoice = currentVoice;
                string savedKey = pet.MainframeFishKey;
                key.Cue = savedKey == null ? "Paste your Fish Audio key" : "Key saved, ends " + Voice.Tail(savedKey);
                forget.IsEnabled = savedKey != null;
                forget.InvalidateVisual();
            });
            foreach (var entry in new[] { voice, key }) entry.Box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Program.Guard(() => { save(false); Sync(); }); } };
            return 314;
        }
        internal string Crowded() { return ModsWindow.Crowded(Page, (int)Page.Width, (int)Page.Height); }

        private static readonly (string Id, string Label, string Hint, string Summary)[] BrainProviders =
        {
            ("luna", "Free GPT-6 Luna", "Free", "Built-in cloud brain. No API key needed. 20 replies + 20 glances/day (up to 250/day with a Luna Pass)."),
            ("local", "Local", "Local", "Run models on your computer through Ollama."),
            ("nvidia", "NVIDIA", "Free", "Free NVIDIA API key. Rate limited; good to try."),
            ("google", "Google AI Studio", "Free / Paid", "Google Gemini models on Free tier or Paid credits."),
            ("openrouter", "OpenRouter", "Free / Paid", "OpenRouter models on Free (:free) or Paid credits."),
            ("openai", "OpenAI", "Paid", "OpenAI API key with paid credits."),
            ("anthropic", "Anthropic", "Paid", "Anthropic Claude API key with paid credits."),
            ("deepseek", "DeepSeek", "Paid", "DeepSeek API key with paid credits."),
            ("xai", "xAI", "Paid", "xAI Grok API key with paid credits."),
            ("opencode", "OpenCode Go", "Paid", "Experimental: OpenCode Go plan key (oc_sk_...)."),
            (ClaudePlanBrain.ProviderId, "Claude plan", "Plan", "Use your Claude Code sign-in. Sends chats and shared pictures to Claude."),
            ("chatgpt-plan", "ChatGPT plan", "Plan", "Use your retained ChatGPT plan sign-in.")
        };

        private double BrainSheet()
        {
            Put(Page, new NeonHead { Text = "PROVIDERS" }, 14, 52, 332, 24, "Providers");
            Put(Page, new NeonHead { Text = "DETAILS" }, 382, 52, 350, 24, "Details");
            var detailTitle = Put(Page, new NeonCaption { Ink = MainframeTheme.White, Size = 15, Bold = true, Ellipsis = true }, 396, 84, 232, 22, "Detail title"); Rows["Detail title"] = detailTitle;
            var detailBadge = Put(Page, new NeonCaption { Ink = MainframeTheme.Cyan, Size = 34.0 / 3, Bold = true, Align = TextAlignment.Right, Ellipsis = true }, 636, 86, 96, 18, "Detail badge"); Rows["Detail badge"] = detailBadge;
            var detailSummary = Put(Page, new NeonCaption { Ink = MainframeTheme.Faint, Wrap = true, Top = true }, 396, 110, 336, 36, "Detail summary"); Rows["Detail summary"] = detailSummary;

            string selectedId = pet.MainframeBrainProviderId ?? "local";
            var dualModes = new Dictionary<string, int>(StringComparer.Ordinal);
            var list = new CustomProviderList(pet);
            string pendingCloudKind = null;
            bool customPending = false;
            string[] cloudModelChoices = Array.Empty<string>(), localModelChoices = Array.Empty<string>(), planModelChoices = Array.Empty<string>(), customModelChoices = Array.Empty<string>();
            var fixedRows = new Dictionary<string, NeonRung>(StringComparer.Ordinal);
            var customRows = new List<(string Id, NeonRung Row)>();
            string customSignature = null;
            int closeY = 416;

            Func<string, int> dualTierOf = kind =>
            {
                if (dualModes.TryGetValue(kind, out int mode)) return mode;
                if ((pet.Brain.Remote?.Kind == kind || pet.Saved.BrainProvider == kind) && pet.MainframeTier == 2) return 2;
                return 1;
            };
            Func<string, bool> isDual = id => id == "google" || id == "openrouter";

            var note = Put(Page, new NeonCaption { Ink = MainframeTheme.Faint, Ellipsis = true }, 396, 384, 336, 20, "Note"); Rows["Note"] = note;
            Action<string> say = text => { note.Text = text ?? ""; ToolTip.SetTip(note, note.Text); note.InvalidateVisual(); };

            var modeFree = Button("Free tier", 396, 154, 164, 26, () =>
            {
                dualModes[selectedId] = 1;
                if (pet.ReadProviderKey(selectedId) != null) pet.SelectCloudProvider(selectedId, 1);
            });
            var modePaid = Button("Paid", 568, 154, 164, 26, () =>
            {
                dualModes[selectedId] = 2;
                if (pet.ReadProviderKey(selectedId) != null) pet.SelectCloudProvider(selectedId, 2);
            });
            var cloudKeyLabel = Put(Page, new NeonCaption { Text = "API key", Ink = MainframeTheme.Rose }, 396, 190, 336, 18);
            var cloudKeyBox = Put(Page, new NeonEntry("Paste a brain API key", true), 396, 210, 336, 28, "Brain API key"); Rows["Brain API key"] = cloudKeyBox;
            Action cloudConnectAction = () =>
            {
                if (!Pet.ValidCloudKind(selectedId)) return;
                string typed = (cloudKeyBox.Box.Text ?? "").Trim();
                cloudKeyBox.Box.Text = "";
                int tier = isDual(selectedId) ? dualTierOf(selectedId) : Cloud.MediumKind(selectedId) ? 1 : 2;
                if (typed.Length > 0)
                {
                    pendingCloudKind = selectedId;
                    pet.SaveBrainKey(typed, tier);
                    return;
                }
                if (pet.ReadProviderKey(selectedId) != null) pet.SelectCloudProvider(selectedId, tier);
                else say("Paste a key first.");
            };
            cloudKeyBox.Box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Program.Guard(() => { cloudConnectAction(); Sync(); }); } };
            var cloudConnect = Button("Connect", 396, 246, 108, 28, cloudConnectAction); cloudConnect.Accent = MainframeTheme.Cyan;
            var cloudForget = Button("Forget", 510, 246, 108, 28, () =>
            {
                if (!Pet.ValidCloudKind(selectedId)) return;
                cloudKeyBox.Box.Text = "";
                pet.ForgetCloudProvider(selectedId);
                say("Forgot " + Cloud.CompanyOf(selectedId) + " key.");
            });
            var cloudGetKey = Button("Get key", 624, 246, 108, 28, () =>
            {
                string url = Pet.CloudSignupUrl(selectedId);
                if (url != null && Program.Smoke == null) Pet.Browse(url);
            });
            var cloudModelLabel = Put(Page, new NeonCaption { Text = "Model", Ink = MainframeTheme.Rose }, 396, 284, 336, 18);
            var cloudModelPicker = Put(Page, new NeonPicker { Ellipsis = true }, 396, 304, 248, 28, "Model"); Rows["Model"] = cloudModelPicker;
            var cloudRefresh = Button("Refresh", 652, 304, 80, 28, () => { if (pet.MainframeBrainProviderId == selectedId) pet.MainframeRefresh(); });
            cloudModelPicker.Changed += i =>
            {
                if (!syncing && pet.MainframeBrainProviderId == selectedId && i >= 0 && i < cloudModelChoices.Length)
                    pet.MainframePickListedModel(cloudModelChoices[i]);
            };

            var localUse = Button("Use Local", 396, 154, 164, 28, () => pet.SelectLocalBrain()); localUse.Accent = MainframeTheme.Cyan;
            var localSetup = Button("Set up her brain", 568, 154, 164, 28, () => { if (pet.MainframeBrainProviderId != "local") pet.SelectLocalBrain(); pet.PullBrain(); }); localSetup.Accent = MainframeTheme.Cyan;
            var localModelLabel = Put(Page, new NeonCaption { Text = "Model", Ink = MainframeTheme.Rose }, 396, 194, 336, 18);
            var localModelPicker = Put(Page, new NeonPicker { Ellipsis = true }, 396, 214, 248, 28, "Local model"); Rows["Local model"] = localModelPicker;
            var localRefresh = Button("Refresh", 652, 214, 80, 28, () => { if (pet.MainframeBrainProviderId != "local") pet.SelectLocalBrain(); pet.MainframeRefresh(); }); Rows["Local refresh"] = localRefresh;
            localModelPicker.Changed += i =>
            {
                if (syncing || pet.MainframeBrainProviderId != "local" || i < 0 || i >= localModelChoices.Length) return;
                if (i == localModelChoices.Length - 1 && pet.Brain.Server == null) pet.AskPull();
                else pet.MainframePickListedModel(localModelChoices[i]);
            };

            var planUse = Button("Use ChatGPT plan", 396, 154, 164, 28, () =>
            {
                if (!string.IsNullOrEmpty(pet.Saved.PlanAccounts) && !string.IsNullOrEmpty(pet.Saved.PlanModel) && File.Exists(pet.Saved.PlanPython))
                    pet.SelectPlanBrain();
                else pet.UsePlan();
            }); planUse.Accent = MainframeTheme.Cyan;
            var claudeUse = Button("Use Claude plan", 396, 154, 164, 28, () => pet.UseClaudePlan()); claudeUse.Accent = MainframeTheme.Cyan;
            var planStop = Button("Stop", 568, 154, 164, 28, () => pet.StopNativeWork());
            var planModelLabel = Put(Page, new NeonCaption { Text = "Model", Ink = MainframeTheme.Rose }, 396, 194, 336, 18);
            var planModelPicker = Put(Page, new NeonPicker { Ellipsis = true }, 396, 214, 336, 28, "Plan model"); Rows["Plan model"] = planModelPicker;
            planModelPicker.Changed += i =>
            {
                if (!syncing && pet.MainframeBrainProviderId == selectedId && i >= 0 && i < planModelChoices.Length)
                    pet.MainframePickListedModel(planModelChoices[i]);
            };

            var customNameLabel = Put(Page, new NeonCaption { Text = "Provider name", Ink = MainframeTheme.Rose }, 396, 154, 164, 18);
            var customNameBox = Put(Page, new NeonEntry("My server"), 396, 174, 164, 28, "Provider name"); Rows["Provider name"] = customNameBox;
            var customAddrLabel = Put(Page, new NeonCaption { Text = "Address", Ink = MainframeTheme.Rose }, 568, 154, 164, 18);
            var customAddrBox = Put(Page, new NeonEntry("https://api.example.com/v1"), 568, 174, 164, 28, "Address"); Rows["Address"] = customAddrBox;
            var customKeyLabel = Put(Page, new NeonCaption { Text = "API key", Ink = MainframeTheme.Rose }, 396, 210, 336, 18);
            var customKeyBox = Put(Page, new NeonEntry("Optional", true), 396, 230, 336, 28, "API key"); Rows["API key"] = customKeyBox;
            var customHint = Put(Page, new NeonCaption { Text = "A key needs HTTPS unless the server is on this PC.", Ink = MainframeTheme.Faint, Size = 34.0 / 3 }, 396, 262, 336, 18);
            Action<string, Action<Action<string>>> customApply = (checking, change) =>
            {
                if (customPending) return;
                customPending = true;
                say(checking);
                Sync();
                change(result =>
                {
                    if (closed) return;
                    customPending = false;
                    say(result);
                    Sync();
                });
            };
            Action<bool, bool> customNamed = (add, connect) =>
            {
                customApply(connect || list.SelectedActive ? "Checking the provider..." : "", done =>
                    list.Save(customNameBox.Box.Text, customAddrBox.Box.Text, customKeyBox.Box.Text, add, connect, problem =>
                    {
                        if (problem != null) { done(problem); return; }
                        customKeyBox.Box.Text = "";
                        if (list.Selected != null)
                        {
                            selectedId = Pet.EndpointProviderId(list.Selected.Id);
                            customNameBox.Box.Text = list.Selected.Name;
                            customAddrBox.Box.Text = list.Selected.Address;
                        }
                        done((add ? "Added " : connect ? "Connected to " : "Saved ") + list.Selected.Name + ".");
                    }));
            };
            var customAdd = Button("Add", 396, 286, 78, 28, () => customNamed(true, false));
            var customSave = Button("Save", 482, 286, 78, 28, () => customNamed(false, false));
            Action customConnectAction = () =>
            {
                if (list.Selected == null) customApply("Checking the provider...", done =>
                {
                    string secret = customKeyBox.Box.Text;
                    customKeyBox.Box.Text = "";
                    pet.UseServer(customAddrBox.Box.Text, secret, done);
                });
                else customNamed(false, true);
            };
            var customConnect = Button("Connect", 568, 286, 78, 28, customConnectAction); customConnect.Accent = MainframeTheme.Cyan; Rows["Custom connect"] = customConnect;
            var customForget = Button("Forget", 654, 286, 78, 28, () =>
            {
                if (customPending) return;
                customKeyBox.Box.Text = "";
                if (list.Selected == null) { pet.LeaveServer(say); return; }
                string removed = list.Selected.Name;
                if (!list.Forget()) { say(list.Problem); return; }
                selectedId = list.Selected == null ? "new-custom" : Pet.EndpointProviderId(list.Selected.Id);
                customNameBox.Box.Text = list.Selected?.Name ?? "";
                customAddrBox.Box.Text = list.Selected?.Address ?? pet.Brain.Server ?? "";
                say("Forgot " + removed + ".");
                Sync();
            }); Rows["Custom forget"] = customForget;
            var customModelLabel = Put(Page, new NeonCaption { Text = "Model", Ink = MainframeTheme.Rose }, 396, 324, 336, 18);
            var customModelPicker = Put(Page, new NeonPicker { Ellipsis = true }, 396, 344, 248, 28, "Custom model"); Rows["Custom model"] = customModelPicker;
            var customRefresh = Button("Refresh", 652, 344, 80, 28, () => { if (list.SelectedActive || (selectedId == "new-custom" && pet.Brain.Server != null && Pet.EndpointIdOf(pet.Saved.BrainProvider) == null)) pet.MainframeRefresh(); }); Rows["Custom refresh"] = customRefresh;
            customModelPicker.Changed += i => { if (!syncing && !customPending && i >= 0 && i < customModelChoices.Length) pet.MainframePickListedModel(customModelChoices[i]); };
            foreach (var entry in new[] { customNameBox, customAddrBox, customKeyBox })
                entry.Box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Program.Guard(() => customConnectAction()); } };

            var lunaUse = Button("Use Free GPT-6 Luna", 396, 154, 210, 28, () => pet.ConnectLuna()); lunaUse.Accent = MainframeTheme.Cyan;
            var noAiUse = Button("Use No AI", 396, 154, 164, 28, () => pet.SetNoAi(true)); noAiUse.Accent = MainframeTheme.Cyan;
            var closeButton = Button("Close", 628, closeY, 104, 28, Close);
            Rows["Connect"] = cloudConnect;
            Rows["Forget"] = cloudForget;
            Rows["Refresh"] = cloudRefresh;

            Action<string> pickRow = id =>
            {
                if (customPending) return;
                selectedId = id;
                pendingCloudKind = null;
                cloudKeyBox.Box.Text = "";
                customKeyBox.Box.Text = "";
                say("");
                string endpointId = Pet.EndpointIdOf(id);
                if (endpointId != null)
                {
                    var listed = pet.Saved.ProviderEndpoints ?? Array.Empty<ProviderEndpoint>();
                    int idx = Array.FindIndex(listed, item => item != null && item.Id == endpointId);
                    list.Select(idx >= 0 ? idx + 1 : 0);
                    customNameBox.Box.Text = list.Selected?.Name ?? "";
                    customAddrBox.Box.Text = list.Selected?.Address ?? "";
                }
                else if (id == "new-custom")
                {
                    list.Select(0);
                    customNameBox.Box.Text = "";
                    customAddrBox.Box.Text = Pet.EndpointIdOf(pet.Saved.BrainProvider) == null ? pet.Brain.Server ?? "" : "";
                }
                Sync();
            };

            foreach (var spec in BrainProviders)
            {
                if ((spec.Id == "chatgpt-plan" || spec.Id == ClaudePlanBrain.ProviderId) && !TerminalJobs.Supported) continue;
                string id = spec.Id;
                var row = Put(Page, new NeonRung { Text = spec.Label, Hint = spec.Hint }, 28, 82, 312, 24, spec.Label);
                row.Click += (_, _) => pickRow(id);
                Rows[spec.Label] = row;
                fixedRows[id] = row;
            }
            var newCustomRow = Put(Page, new NeonRung { Text = "+ Custom provider", Hint = "Your server" }, 28, 82, 312, 24, "+ Custom provider");
            newCustomRow.Click += (_, _) => pickRow("new-custom");
            Rows["+ Custom provider"] = newCustomRow;
            var noAiRow = Put(Page, new NeonRung { Text = "No AI", Hint = "No AI" }, 28, 82, 312, 24, "No AI");
            noAiRow.Click += (_, _) => pickRow("no-ai");
            Rows["No AI"] = noAiRow;

            Func<double> arrangeProviderList = () =>
            {
                ProviderEndpoint[] endpoints = pet.Saved.ProviderEndpoints ?? Array.Empty<ProviderEndpoint>();
                var parts = new List<string>();
                foreach (ProviderEndpoint ep in endpoints) if (ep != null) parts.Add(ep.Id + "=" + ep.Name);
                string sig = string.Join("|", parts);
                if (sig != customSignature)
                {
                    customSignature = sig;
                    foreach (var old in customRows) { Page.Children.Remove(old.Row); Rows.Remove(old.Row.Text); }
                    customRows.Clear();
                    foreach (ProviderEndpoint ep in endpoints)
                    {
                        if (ep == null) continue;
                        string providerId = Pet.EndpointProviderId(ep.Id);
                        var row = Put(Page, new NeonRung { Text = ep.Name, Hint = "Your server" }, 28, 82, 312, 24, ep.Name);
                        row.Click += (_, _) => pickRow(providerId);
                        Rows[ep.Name] = row;
                        customRows.Add((providerId, row));
                    }
                }
                double y = 82;
                foreach (var spec in BrainProviders)
                {
                    if (!fixedRows.TryGetValue(spec.Id, out NeonRung row)) continue;
                    Canvas.SetTop(row, y);
                    y += 26;
                }
                foreach (var custom in customRows)
                {
                    Canvas.SetTop(custom.Row, y);
                    y += 26;
                }
                Canvas.SetTop(newCustomRow, y); y += 26;
                Canvas.SetTop(noAiRow, y); y += 26;
                int nextCloseY = Math.Max(416, (int)y + 6);
                Canvas.SetTop(closeButton, nextCloseY);
                double totalHeight = nextCloseY + 46;
                if (closeY != nextCloseY)
                {
                    closeY = nextCloseY;
                    if (!double.IsNaN(Page.Width)) Fit(wide, totalHeight, Pet.FrameSize(pet.Saved.MainframeSize) == 0 ? 1 : pet.Saved.MainframeSize / 100.0);
                }
                return totalHeight;
            };

            Control[] cloudControls = { modeFree, modePaid, cloudKeyLabel, cloudKeyBox, cloudConnect, cloudForget, cloudGetKey, cloudModelLabel, cloudModelPicker, cloudRefresh };
            Control[] localControls = { localUse, localSetup, localModelLabel, localModelPicker, localRefresh };
            Control[] planControls = { planUse, claudeUse, planStop, planModelLabel, planModelPicker };
            Control[] customControls = { customNameLabel, customNameBox, customAddrLabel, customAddrBox, customKeyLabel, customKeyBox, customHint, customAdd, customSave, customConnect, customForget, customModelLabel, customModelPicker, customRefresh };

            Action<Control[], bool> showGroup = (controls, visible) => { foreach (Control c in controls) c.IsVisible = visible; };

            double initialHeight = arrangeProviderList();
            pickRow(selectedId);

            readers.Add(() =>
            {
                arrangeProviderList();
                if (pendingCloudKind != null && !pet.MainframeConnecting)
                {
                    if (pet.MainframeProblem == null && pet.Brain.Remote != null && pet.Brain.Remote.Kind == pendingCloudKind)
                        selectedId = pet.Brain.Remote.Kind;
                    pendingCloudKind = null;
                }
                string activeId = pet.MainframeBrainProviderId;
                if (Pet.EndpointIdOf(selectedId) != null && Pet.EndpointFor(pet.Saved, Pet.EndpointIdOf(selectedId)) == null)
                    selectedId = activeId ?? "local";

                foreach (var spec in BrainProviders)
                {
                    if (!fixedRows.TryGetValue(spec.Id, out NeonRung row)) continue;
                    bool act = activeId == spec.Id && (spec.Id != "local" || !pet.MainframeNoAi);
                    row.Checked = act;
                    row.Flag = act ? "Active" : selectedId == spec.Id ? "Selected" : null;
                    row.InvalidateVisual();
                }
                foreach (var custom in customRows)
                {
                    bool act = activeId == custom.Id;
                    custom.Row.Checked = act;
                    custom.Row.Flag = act ? "Active" : selectedId == custom.Id ? "Selected" : null;
                    custom.Row.InvalidateVisual();
                }
                bool newAct = activeId == "new-custom";
                newCustomRow.Checked = newAct;
                newCustomRow.Flag = newAct ? "Active" : selectedId == "new-custom" ? "Selected" : null;
                newCustomRow.InvalidateVisual();
                bool noAiAct = activeId == "no-ai";
                noAiRow.Checked = noAiAct;
                noAiRow.Flag = noAiAct ? "Active" : selectedId == "no-ai" ? "Selected" : null;
                noAiRow.InvalidateVisual();

                bool isLuna = selectedId == "luna";
                bool isCloud = !isLuna && Pet.ValidCloudKind(selectedId);
                bool isLocal = selectedId == "local";
                bool isClaude = selectedId == ClaudePlanBrain.ProviderId;
                bool isPlan = isClaude || selectedId == "chatgpt-plan";
                bool isCustom = selectedId == "new-custom" || Pet.EndpointIdOf(selectedId) != null;
                bool isNoAi = selectedId == "no-ai";

                showGroup(cloudControls, isCloud);
                showGroup(localControls, isLocal);
                showGroup(planControls, isPlan);
                showGroup(customControls, isCustom);
                lunaUse.IsVisible = isLuna;
                noAiUse.IsVisible = isNoAi;

                if (isLuna)
                {
                    var spec = Array.Find(BrainProviders, p => p.Id == "luna");
                    bool active = activeId == "luna" && pet.Brain.Remote != null && pet.Brain.Remote.Luna;
                    detailTitle.Text = spec.Label;
                    detailBadge.Text = spec.Hint;
                    detailSummary.Text = spec.Summary;
                    lunaUse.Text = active ? "Reconnect GPT-6 Luna" : "Use Free GPT-6 Luna";
                    lunaUse.IsEnabled = !pet.MainframeConnecting;
                    PointsShop shop = pet.Points;
                    say(pet.MainframeConnecting ? "Connecting to Free GPT-6 Luna..."
                        : !string.IsNullOrEmpty(pet.MainframeProblem) ? pet.MainframeProblem
                        : shop != null ? (shop.LunaPassActive ? "Luna Pass active · " : "Free daily tier · ") + shop.LunaChatsLeft + "/" + shop.LunaChatsMax + " replies and " + shop.LunaGlancesLeft + "/" + shop.LunaGlancesMax + " screen glances left today."
                        : "Free built-in GPT-6 Luna. No API key needed.");
                }
                else if (isCloud)
                {
                    var spec = Array.Find(BrainProviders, p => p.Id == selectedId);
                    bool dual = isDual(selectedId);
                    int tier = dual ? dualTierOf(selectedId) : Cloud.MediumKind(selectedId) ? 1 : 2;
                    bool isActive = activeId == selectedId && pet.Brain.Remote != null && pet.MainframeTier == tier;
                    bool isProviderActive = activeId == selectedId && pet.Brain.Remote != null;
                    string savedKey = pet.ReadProviderKey(selectedId);
                    detailTitle.Text = spec.Label;
                    detailBadge.Text = tier == 1 ? "Free" : "Paid";
                    detailSummary.Text = spec.Summary;
                    modeFree.IsVisible = modePaid.IsVisible = dual;
                    modeFree.Picked = tier == 1;
                    modePaid.Picked = tier == 2;
                    modeFree.InvalidateVisual(); modePaid.InvalidateVisual();
                    double keyY = dual ? 190 : 154;
                    Canvas.SetTop(cloudKeyLabel, keyY);
                    Canvas.SetTop(cloudKeyBox, keyY + 20);
                    Canvas.SetTop(cloudConnect, keyY + 56);
                    Canvas.SetTop(cloudForget, keyY + 56);
                    Canvas.SetTop(cloudGetKey, keyY + 56);
                    Canvas.SetTop(cloudModelLabel, keyY + 94);
                    Canvas.SetTop(cloudModelPicker, keyY + 114);
                    Canvas.SetTop(cloudRefresh, keyY + 114);

                    cloudKeyBox.Cue = savedKey != null ? "Key saved, ends " + Voice.Tail(savedKey) : "Paste your " + spec.Label + " key";
                    bool hasTyped = !string.IsNullOrWhiteSpace(cloudKeyBox.Box.Text);
                    cloudConnect.Text = savedKey != null && !hasTyped && !isActive ? "Use" : "Connect";
                    cloudConnect.IsEnabled = !pet.MainframeConnecting && (hasTyped || savedKey != null && !isActive);
                    cloudForget.IsEnabled = !pet.MainframeConnecting && savedKey != null;
                    cloudGetKey.IsVisible = Pet.CloudSignupUrl(selectedId) != null;

                    cloudModelChoices = isProviderActive ? pet.MainframeModels : Array.Empty<string>();
                    cloudModelPicker.Options(cloudModelChoices);
                    cloudModelPicker.IsEnabled = isProviderActive && cloudModelChoices.Length > 0;
                    cloudRefresh.IsEnabled = isProviderActive && !pet.MainframeConnecting;
                    if (isProviderActive)
                    {
                        cloudModelPicker.Selected = Array.IndexOf(cloudModelChoices, pet.Brain.Model);
                        if (cloudModelPicker.Selected < 0) cloudModelPicker.Text = pet.Brain.Model ?? "Loading models...";
                    }
                    else
                    {
                        cloudModelPicker.Selected = -1;
                        cloudModelPicker.Text = Pet.ProviderModel(pet.Saved, selectedId, tier) ?? "Not connected";
                    }
                    if (isProviderActive || pet.MainframeConnecting || !string.IsNullOrEmpty(pet.MainframeProblem))
                        say(pet.MainframeConnecting ? "Checking the key..." : pet.MainframeProblem ?? pet.MainframeBrainNote);
                }
                else if (isLocal)
                {
                    bool active = activeId == "local" && !pet.MainframeNoAi;
                    detailTitle.Text = "Local";
                    detailBadge.Text = "Local";
                    detailSummary.Text = Array.Find(BrainProviders, p => p.Id == "local").Summary;
                    localUse.IsEnabled = !active;
                    localSetup.IsVisible = !pet.MainframeNoAi;
                    var choices = new List<string>(active ? pet.MainframeModels : Array.Empty<string>());
                    if (active && pet.Brain.Server == null) choices.Add("Download a model...");
                    localModelChoices = choices.ToArray();
                    localModelPicker.Options(localModelChoices);
                    localModelPicker.IsEnabled = active && localModelChoices.Length > 0;
                    localRefresh.IsEnabled = !pet.MainframePulling;
                    if (active)
                    {
                        localModelPicker.Selected = Array.IndexOf(localModelChoices, pet.Brain.Model);
                        if (localModelPicker.Selected < 0) localModelPicker.Text = pet.Brain.Model ?? "Model";
                        say(pet.MainframeBrainNote);
                    }
                    else
                    {
                        localModelPicker.Selected = -1;
                        localModelPicker.Text = pet.Saved.Model ?? "Ollama model";
                    }
                }
                else if (isPlan)
                {
                    var spec = Array.Find(BrainProviders, row => row.Id == selectedId);
                    bool active = activeId == selectedId;
                    detailTitle.Text = spec.Label;
                    detailBadge.Text = "Plan";
                    detailSummary.Text = spec.Summary;
                    claudeUse.IsVisible = isClaude;
                    planUse.IsVisible = !isClaude;
                    claudeUse.IsEnabled = planUse.IsEnabled = !active && !pet.MainframePlanConnecting;
                    planStop.IsEnabled = active || pet.MainframePlanConnecting;
                    planModelChoices = active ? pet.MainframeModels : Array.Empty<string>();
                    planModelPicker.Options(isClaude ? Array.ConvertAll(planModelChoices, model => Plans.Shown(ClaudePlanBrain.Kind, model)) : planModelChoices);
                    planModelPicker.IsEnabled = active && planModelChoices.Length > 0;
                    if (active)
                    {
                        planModelPicker.Selected = Array.IndexOf(planModelChoices, pet.Brain.Model);
                        if (planModelPicker.Selected < 0) planModelPicker.Text = pet.Brain.Model ?? "Plan model";
                        say(pet.MainframeBrainNote);
                    }
                    else
                    {
                        planModelPicker.Selected = -1;
                        planModelPicker.Text = isClaude ? "Not connected" : pet.Saved.PlanModel ?? "Not connected";
                        if (!string.IsNullOrEmpty(pet.MainframeProblem)) say(pet.MainframeProblem);
                    }
                }
                else if (isCustom)
                {
                    string endpointId = Pet.EndpointIdOf(selectedId);
                    ProviderEndpoint ep = endpointId == null ? null : Pet.EndpointFor(pet.Saved, endpointId);
                    int idx = ep == null ? 0 : Array.FindIndex(pet.Saved.ProviderEndpoints ?? Array.Empty<ProviderEndpoint>(), item => item?.Id == ep.Id) + 1;
                    list.Select(idx);
                    detailTitle.Text = ep == null ? "+ Custom provider" : ep.Name;
                    detailBadge.Text = "Your server";
                    detailSummary.Text = "OpenAI-compatible server with its own address.";
                    customAdd.IsEnabled = customConnect.IsEnabled = !customPending;
                    customNameBox.Box.IsEnabled = customAddrBox.Box.IsEnabled = customKeyBox.Box.IsEnabled = !customPending;
                    customSave.IsEnabled = !customPending && ep != null;
                    customForget.IsEnabled = !customPending && (ep != null || (selectedId == "new-custom" && pet.Brain.Server != null && Pet.EndpointIdOf(pet.Saved.BrainProvider) == null));
                    bool active = ep != null ? list.SelectedActive : (activeId == "new-custom");
                    customModelChoices = active ? pet.MainframeModels : Array.Empty<string>();
                    customModelPicker.Options(customModelChoices);
                    customModelPicker.IsEnabled = !customPending && active && customModelChoices.Length > 0;
                    customRefresh.IsEnabled = !customPending && active;
                    if (active)
                    {
                        customModelPicker.Selected = Array.IndexOf(customModelChoices, pet.Brain.Model);
                        if (customModelPicker.Selected < 0) customModelPicker.Text = pet.Brain.Model ?? "Model";
                    }
                    else
                    {
                        customModelPicker.Selected = -1;
                        customModelPicker.Text = ep == null ? "Model" : Pet.ProviderModel(pet.Saved, Pet.EndpointProviderId(ep.Id), 0) ?? "Not connected";
                    }
                }
                else
                {
                    bool active = activeId == "no-ai";
                    detailTitle.Text = "No AI";
                    detailBadge.Text = "No AI";
                    detailSummary.Text = "No brain runs. Saved keys, models and providers stay.";
                    noAiUse.IsEnabled = !active;
                    say(active ? "No AI is active." : "Nothing is sent anywhere while No AI is on.");
                }
                detailTitle.InvalidateVisual(); detailBadge.InvalidateVisual(); detailSummary.InvalidateVisual();
            });
            Opened += (_, _) =>
            {
                if (fixedRows.TryGetValue(selectedId, out NeonRung row)) HoldRow(row);
                else if (selectedId == "new-custom") HoldRow(newCustomRow);
                else if (selectedId == "no-ai") HoldRow(noAiRow);
                else
                {
                    var found = customRows.Find(item => item.Id == selectedId);
                    if (found.Row != null) HoldRow(found.Row);
                    else Land();
                }
            };
            return initialHeight;
        }

        private double Provider()
        {
            Caption("Use an OpenAI-compatible chat endpoint.", 28, 52, 328, 18, MainframeTheme.Faint, 34.0 / 3);
            var list = new CustomProviderList(pet);
            list.SelectActive();
            var providers = Put(Page, new NeonPicker { Ellipsis = true }, 28, 76, 328, 24, "Saved providers"); Rows["Saved providers"] = providers;
            var empty = Put(Page, new NeonCaption { Ink = MainframeTheme.Faint }, 28, 104, 328, 20);
            var name = Input("Provider name", "My server", 28, 128, 154, () => list.Selected == null ? "" : list.Selected.Name);
            var address = Input("Address", "https://api.example.com/v1", 202, 128, 154, () => list.Selected == null ? pet.Brain.Server ?? "" : list.Selected.Address);
            var key = Input("API key", "Optional", 28, 182, 328, () => null);
            key.Box.PasswordChar = '•';
            Caption("A key needs HTTPS unless the server is on this PC.", 28, 234, 328, 18, MainframeTheme.Faint, 34.0 / 3);
            Caption("Model", 28, 296, 100, 18);
            var model = Put(Page, new NeonPicker { Ellipsis = true }, 28, 316, 216, 24, "Model"); Rows["Model"] = model;
            var note = Put(Page, new NeonCaption { Ink = MainframeTheme.Faint, Ellipsis = true }, 28, 350, 328, 20);
            Rows["Note"] = note;
            Action<string> say = text => { note.Text = text; ToolTip.SetTip(note, text); note.InvalidateVisual(); };
            bool pending = false;
            Action<string, Action<Action<string>>> apply = (checking, change) =>
            {
                if (pending) return;
                pending = true;
                say(checking);
                Sync();
                change(result =>
                {
                    if (closed) return;
                    pending = false;
                    say(result);
                    Sync();
                });
            };
            Action<bool, bool> named = (add, connect) =>
            {
                if (pet.ProviderBusy) { say(Pet.BusyProviderNote); return; }
                apply(connect || list.SelectedActive ? "Checking the provider..." : "", done =>
                    list.Save(name.Box.Text, address.Box.Text, key.Box.Text, add, connect, problem =>
                    {
                        if (problem != null) { done(problem); return; }
                        key.Box.Text = "";
                        name.Box.Text = list.Selected.Name;
                        address.Box.Text = list.Selected.Address;
                        done((add ? "Added " : connect ? "Connected to " : "Saved ") + list.Selected.Name + ".");
                    }));
            };
            var add = Button("Add", 28, 256, 76, 28, () => named(true, false));
            var save = Button("Save", 112, 256, 76, 28, () => named(false, false));
            Action connectAction = () =>
            {
                if (pet.ProviderBusy) { say(Pet.BusyProviderNote); return; }
                if (list.Selected == null) apply("Checking the provider...", done =>
                {
                    string secret = key.Box.Text;
                    key.Box.Text = "";
                    pet.UseServer(address.Box.Text, secret, done);
                });
                else named(false, true);
            };
            var connect = Button("Connect", 196, 256, 76, 28, connectAction);
            connect.Accent = MainframeTheme.Cyan;
            var forget = Button("Forget", 280, 256, 76, 28, () =>
            {
                if (pending) return;
                if (pet.ProviderBusy) { say(Pet.BusyProviderNote); return; }
                key.Box.Text = "";
                if (list.Selected == null) { pet.LeaveServer(say); return; }
                string removed = list.Selected.Name;
                if (!list.Forget()) { say(list.Problem); return; }
                name.Box.Text = list.Selected?.Name ?? "";
                address.Box.Text = list.Selected?.Address ?? pet.Brain.Server ?? "";
                say("Forgot " + removed + ".");
                Sync();
            });
            Button("Close", 252, 314, 104, 28, Close);
            readers.Add(() =>
            {
                providers.Options(list.Labels());
                providers.Selected = list.SelectedIndex + 1;
                empty.Text = list.Empty ? "No saved providers yet." : "";
                empty.InvalidateVisual();
                providers.IsEnabled = add.IsEnabled = connect.IsEnabled = !pending;
                name.Box.IsEnabled = address.Box.IsEnabled = key.Box.IsEnabled = !pending;
                save.IsEnabled = !pending && list.Selected != null;
                forget.IsEnabled = !pending && (list.Selected != null || pet.Brain.Server != null);
                bool active = list.SelectedActive;
                string[] available = active ? pet.MainframeModels : Array.Empty<string>();
                model.IsEnabled = !pending && available.Length > 0;
                model.Options(available);
                model.Selected = Array.IndexOf(available, pet.Brain.Model);
                model.Text = active ? pet.Brain.Model ?? "Model" : list.Selected == null ? "Model" : Pet.ProviderModel(pet.Saved, Pet.EndpointProviderId(list.SelectedId), 0) ?? "Not connected";
            });
            providers.Changed += i =>
            {
                if (syncing || pending) return;
                list.Select(i);
                name.Box.Text = list.Selected == null ? "" : list.Selected.Name;
                address.Box.Text = list.Selected == null ? pet.Brain.Server ?? "" : list.Selected.Address;
                key.Box.Text = "";
                say("");
                Sync();
            };
            model.Changed += i => { if (!syncing && !pending) list.PickModel(model.Text); };
            foreach (var entry in new[] { name, address, key }) entry.Box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Program.Guard(() => connectAction()); } };
            return 378;
        }
        // Extra request JSON for the brain she's on, merged into each request it sends.
        private double ThinkingExtra()
        {
            Caption("One JSON object, added to every request this brain sends.", 28, 52, 328, 18, MainframeTheme.Faint, 34.0 / 3);
            Caption("It replaces Capri's value for any name it shares.", 28, 72, 328, 18, MainframeTheme.Faint, 34.0 / 3);
            var entry = Put(Page, new NeonEntry(""), 28, 100, 328, 160, "Extra request JSON"); Rows["Extra request JSON"] = entry;
            entry.Box.AcceptsReturn = true; entry.Box.TextWrapping = TextWrapping.Wrap;
            var note = Put(Page, new NeonCaption { Ink = MainframeTheme.Faint, Ellipsis = true }, 28, 304, 328, 20); Rows["Note"] = note;
            string source = null;
            readers.Add(() =>
            {
                if (source == pet.Brain.ThinkingSource) return;
                source = pet.Brain.ThinkingSource;
                entry.Box.Text = pet.Brain.ThinkingExtra ?? "";
                note.Text = "For " + source.Substring(source.IndexOf('|') + 1) + "."; note.InvalidateVisual();
            });
            Action<string> save = typed =>
            {
                note.Text = pet.SetThinkingExtra(typed) ?? (string.IsNullOrWhiteSpace(typed) ? "Cleared." : "Saved.");
                note.InvalidateVisual();
            };
            Button("Save", 28, 268, 160, 28, () => save(entry.Box.Text ?? "")).Accent = MainframeTheme.Cyan;
            Button("Clear", 196, 268, 160, 28, () => { entry.Box.Text = ""; save(""); });
            return 340;
        }
        private NeonSwitch Toggle(string name, int y, Func<bool> read, Action<bool> change)
        {
            var toggle = Put(Page, new NeonSwitch { Text = name, Switch = 68 }, 28, y, 328, 22, name); Rows[name] = toggle;
            toggle.IsCheckedChanged += (_, _) => { if (!syncing) change(toggle.Checked); };
            readers.Add(() => toggle.Checked = read()); return toggle;
        }
        private double Layers()
        {
            Caption("Her voice, and two copies of it mixed in under her, each with its own pitch and delay.", 28, 52, 704, 18, MainframeTheme.Faint, 34.0 / 3);
            var enabled = Toggle("Voice layers", 76, () => VoiceFx.Layers.On, on => { pet.SetLayers(VoiceFx.Layers.Turned(on)); if (Program.Smoke == null) pet.HearStyle(); }); enabled.Width = 260; enabled.Switch = 120;
            Caption("Off: she sounds as she always has. On: every voice she has, ElevenLabs too.", 28, 102, 704, 18, MainframeTheme.Faint, 34.0 / 3);
            Button("Test voice", 524, 76, 100, 22, () => { if (Program.Smoke == null) pet.HearStyle(); });
            Button("Defaults", 632, 76, 100, 22, () => pet.SetLayers(new VoiceFx.Layering(VoiceFx.Layers.On, VoiceFx.Layering.HigherPitch, VoiceFx.Layering.Behind, VoiceFx.Layering.LowerPitch, VoiceFx.Layering.Behind)));
            Put(Page, new NeonHead { Text = "MAIN" }, 14, 131, 732, 24);
            LayerBar("Main pitch", "Pitch", Pet.PitchNames, 28, 163, 120, 300, () => VoiceFx.Pitch + VoiceFx.MostPitch, i => pet.SetPitch(i - VoiceFx.MostPitch));
            Caption("Her voice itself. Its pitch is Mainframe > Settings > VOICE > Pitch, and they move together.", 28, 192, 704, 18, MainframeTheme.Faint, 34.0 / 3);
            var pitches = new string[(int)(VoiceFx.Layering.MostPitch * 4) + 1]; var delays = new string[VoiceFx.Layering.MostDelay / 5 + 1];
            for (int i = 0; i < pitches.Length; i++) pitches[i] = VoiceFx.Layering.PitchName(i / 2.0 - VoiceFx.Layering.MostPitch);
            for (int i = 0; i < delays.Length; i++) delays[i] = VoiceFx.Layering.DelayName(i * 5);
            for (int layer = 1; layer <= 2; layer++)
            {
                int which = layer;
                int x = layer == 1 ? 28 : 392;
                Put(Page, new NeonHead { Text = "LAYER " + layer }, x - 14, 223, 352, 24);
                LayerBar("Layer " + layer + " pitch", "Pitch", pitches, x, 255, x + 84, 244, () => (int)Math.Round((VoiceFx.Layers.PitchOf(which) + VoiceFx.Layering.MostPitch) * 2), i => pet.SetLayers(VoiceFx.Layers.With(which, i / 2.0 - VoiceFx.Layering.MostPitch, VoiceFx.Layers.DelayOf(which)))).TickEvery = 4;
                LayerBar("Layer " + layer + " delay", "Delay", delays, x, 283, x + 84, 244, () => VoiceFx.Layers.DelayOf(which) / 5, i => pet.SetLayers(VoiceFx.Layers.With(which, VoiceFx.Layers.PitchOf(which), i * 5))).TickEvery = 10;
                Caption(layer == 1 ? "Out of the box a little higher, just behind her." : "Out of the box lower, just behind her.", x, 314, 328, 18, MainframeTheme.Faint, 34.0 / 3);
            }
            return 356;
        }
        private NeonSlider LayerBar(string name, string label, string[] labels, int x, int y, int at, int width, Func<int> read, Action<int> change)
        {
            Caption(label, x, y + 3, at - x - 10, 18);
            var slider = Put(Page, new NeonSlider(name, labels), at, y, width, 22, name); Rows[name] = slider;
            slider.Changed += i => { if (!syncing) change(i); };
            slider.Released += () => { if (!syncing && Program.Smoke == null) pet.HearStyle(); };
            readers.Add(() => slider.Value = read()); return slider;
        }
        private double SecurityRows()
        {
            Caption("Preset", 28, 68, 146, 18);
            var preset = Put(Page, new NeonPicker(), 184, 65, 172, 22, "Preset"); Rows["Preset"] = preset;
            preset.Options(new[] { Security.Presets[0], Security.Presets[1], Security.Presets[2], Security.Presets[3] });
            preset.Changed += i => { if (!syncing) Security.Pick(i); };
            var note = Put(Page, new NeonCaption { Ink = MainframeTheme.Faint, Ellipsis = true }, 28, 99, 328, 24);
            readers.Add(() => { preset.Selected = Math.Min(Security.Preset, 3); if (Security.Preset == Security.Custom) preset.Text = "Custom"; note.Text = Security.Short; note.InvalidateVisual(); });
            int y = 142;
            for (int i = 0; i < Security.Count; i++)
            {
                if (!Security.Has(i)) continue;
                int at = i;
                var toggle = Toggle(Security.Names[i], y, () => Security.On(at), on => Security.Set(at, on));
                ToolTip.SetTip(toggle, Security.Lines[i]);
                y += 34;
            }
            if (pet.MainframeInputSetup) { Button("Set up mouse and keyboard", 28, y + 8, 328, 28, pet.MainframeSetupInput); y += 44; }
            return y + 24;
        }
        private double Uninstalling()
        {
            bool wipe = false;
            string[] said = { Uninstall.Says(pet.MainframeUninstallPlan(false), false), Uninstall.Says(pet.MainframeUninstallPlan(true), true) };
            int lines = Math.Max(said[0].Split('\n').Sum(line => 1 + line.Length / 44), said[1].Split('\n').Sum(line => 1 + line.Length / 44));
            double box = 20 + lines * 16;
            var note = Put(Page, new TextBlock { Foreground = MainframeTheme.Rose, FontSize = 34.0 / 3, TextWrapping = TextWrapping.Wrap }, 28, 60, 328, box, "Uninstall note"); Rows["Uninstall note"] = note;
            double y = 60 + box + 12;
            var toggle = Toggle("Also delete everything she knows", (int)y, () => wipe, on => { wipe = on; });
            toggle.Width = 328; toggle.Switch = 68;
            readers.Add(() => { string text = said[wipe ? 1 : 0]; if (note.Text != text) note.Text = text; });
            Put(Page, new TextBlock { Foreground = MainframeTheme.Faint, FontSize = 34.0 / 3, TextWrapping = TextWrapping.Wrap }, 28, y + 28, 328, 64, "Uninstall keeps").Text = "Her memories, notes, chats, keys, settings, mods, and the brain and voice she downloaded. Leave this off to keep them for a reinstall.";
            double at = y + 100;
            Button("Cancel", 28, (int)at, 160, 28, Close);
            Button("Uninstall", 196, (int)at, 160, 28, () => { Close(); pet.MainframeUninstall(wipe); }).Accent = MainframeTheme.Hot;
            return at + 28 + 28;
        }
        private double Vault()
        {
            var vaults = pet.VaultList();
            var paths = new List<string> { "" };
            var names = new List<string> { "Her own notes (no vault)" };
            foreach (var found in vaults) { names.Add("Vault: " + found.Key); paths.Add(Path.Combine(found.Value, Pet.VaultNote)); }
            var picker = Put(Page, new NeonPicker { Ellipsis = true }, 28, 62, 352, 24, "Obsidian vault"); Rows["Obsidian vault"] = picker;
            var note = Put(Page, new TextBlock { Foreground = MainframeTheme.Faint, FontSize = 34.0 / 3, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 3 }, 28, 100, 464, 56, "Vault note"); Rows["Vault note"] = note;
            string last = null;
            bool here = pet.VaultHere;
            Action read = () =>
            {
                string current = Pet.NotesIn(pet.Vault) ?? "";
                int at = paths.FindIndex(path => string.Equals(path, current, OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase));
                if (at < 0) { paths.Add(current); names.Add("Note: " + Path.GetFileName(current)); at = paths.Count - 1; }
                picker.Options(names.ToArray()); picker.Selected = at;
                if (last == pet.Vault && here == pet.VaultHere) return;
                last = pet.Vault; here = pet.VaultHere;
                note.Text = pet.Vault.Length > 0 ? pet.VaultHere ? "She saves her memories to " + Path.GetFileName(Pet.NotesIn(pet.Vault)) + "." : "That vault wasn't there when she started, so she's using her own notes." : vaults.Count > 0 ? "Pick one of your Obsidian vaults and her memories go in a Capri Memories note there." : "No Obsidian vaults found on this PC. Open one in Obsidian first, or Browse to a note.";
            };
            Action<string> use = path => { string said = pet.SetVault(path); read(); note.Text = said; };
            picker.Changed += at => { if (!syncing) use(paths[at]); };
            readers.Add(read);
            var browse = Button("Browse", 388, 62, 104, 24, () => { });
            browse.Click += async (_, _) =>
            {
                if (!StorageProvider.CanSave) { note.Text = "Couldn't open the note picker."; return; }
                try
                {
                    string current = Pet.NotesIn(pet.Vault);
                    if (current == null && vaults.Count > 0) current = Path.Combine(vaults[0].Value, Pet.VaultNote);
                    var start = current != null && Directory.Exists(Path.GetDirectoryName(current)) ? await StorageProvider.TryGetFolderFromPathAsync(Path.GetDirectoryName(current)) : null;
                    var picked = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions {
                        Title = "Pick the note her memories go in", SuggestedFileName = current == null ? Pet.VaultNote : Path.GetFileName(current),
                        SuggestedStartLocation = start, DefaultExtension = "md", ShowOverwritePrompt = false,
                        FileTypeChoices = new[] { new FilePickerFileType("Notes") { Patterns = new[] { "*.md" } } } });
                    string path = picked?.TryGetLocalPath();
                    if (!closed && path != null) use(path);
                }
                catch (Exception) { if (!closed) note.Text = "Couldn't open the note picker."; }
            };
            Button("Close", 388, 164, 104, 26, Close);
            var retention = Put(Page, new NeonSwitch { Text = "Limit chat history" }, 56, 200, 432, 22, "Limit chat history");
            retention.IsCheckedChanged += (_, _) => { if (!syncing) pet.SetHistoryLimit(retention.Checked); };
            readers.Add(() => retention.Checked = pet.LimitsHistory);
            Caption("On launch: remove chats after 7 days and transcripts after 1 year.", 28, 224, 464, 18, MainframeTheme.Faint, 34.0 / 3);
            return 252;
        }
        private double Spent()
        {
            Caption("What her brain cost on your API keys", 28, 52, 328, 16, MainframeTheme.Faint, 34.0 / 3);
            Put(Page, new NeonCaption { Text = "TODAY", Ink = MainframeTheme.Rose, Bold = true, Size = 34.0 / 3 }, 28, 82, 120, 22);
            var today = Put(Page, new NeonCaption { Text = "$0", Ink = MainframeTheme.White, Bold = true, Size = 20, Align = TextAlignment.Right }, 196, 78, 160, 26, "Today"); Rows["Today"] = today;
            Put(Page, new NeonCaption { Text = "THIS MONTH", Ink = MainframeTheme.Rose, Bold = true, Size = 34.0 / 3 }, 28, 112, 120, 22);
            var month = Put(Page, new NeonCaption { Text = "$0", Ink = MainframeTheme.Cyan, Bold = true, Size = 20, Align = TextAlignment.Right }, 196, 108, 160, 26, "This month"); Rows["This month"] = month;
            Rows["Models"] = Put(Page, new NeonHead { Text = "MODELS >" }, 14, 145, 352, 24, "Models");
            var monthTotal = Put(Page, new NeonCaption { Text = "", Ink = MainframeTheme.Faint, Size = 34.0 / 3, Align = TextAlignment.Right }, 150, 149, 206, 18, "This month total"); Rows["This month total"] = monthTotal;
            string[] heads = { "Asks", "Tokens", "Cost" };
            for (int c = 0; c < heads.Length; c++)
                Put(Page, new NeonCaption { Text = heads[c], Ink = MainframeTheme.Faint, Size = 34.0 / 3, Align = TextAlignment.Right }, c == 0 ? 182 : c == 1 ? 230 : 286, 174, c == 0 ? 44 : c == 1 ? 52 : 70, 14);
            var modelNames = new NeonCaption[8]; var modelAsks = new NeonCaption[8]; var modelTokens = new NeonCaption[8]; var modelCosts = new NeonCaption[8];
            for (int i = 0; i < modelNames.Length; i++)
            {
                int y = 192 + 20 * i;
                modelNames[i] = Put(Page, new NeonCaption { Text = "", Ink = MainframeTheme.White }, 28, y, 150, 18, "Model " + (i + 1)); Rows["Model " + (i + 1)] = modelNames[i];
                modelAsks[i] = Put(Page, new NeonCaption { Text = "", Ink = MainframeTheme.Faint, Align = TextAlignment.Right }, 182, y, 44, 18, "Asks " + (i + 1)); Rows["Asks " + (i + 1)] = modelAsks[i];
                modelTokens[i] = Put(Page, new NeonCaption { Text = "", Ink = MainframeTheme.Faint, Align = TextAlignment.Right }, 230, y, 52, 18, "Tokens " + (i + 1)); Rows["Tokens " + (i + 1)] = modelTokens[i];
                modelCosts[i] = Put(Page, new NeonCaption { Text = "", Ink = MainframeTheme.Cyan, Align = TextAlignment.Right }, 286, y, 70, 18, "Cost " + (i + 1)); Rows["Cost " + (i + 1)] = modelCosts[i];
            }
            Put(Page, new NeonHead { Text = "SMALL JOBS >" }, 14, 355, 352, 24);
            var smallJobs = Put(Page, new NeonCaption { Text = "", Ink = MainframeTheme.Cyan }, 28, 386, 328, 52, "Small jobs"); Rows["Small jobs"] = smallJobs;
            Rows["Prices note"] = Put(Page, new NeonCaption { Text = "List prices from each provider. Free tiers, credits and discounts aren't taken off.", Ink = MainframeTheme.Faint, Size = 34.0 / 3 }, 28, 446, 328, 30, "Prices note");
            readers.Add(delegate
            {
                List<SpendRow> months = Spend.Month();
                today.Text = Spend.Money(Spend.Total(Spend.Today()));
                month.Text = Spend.Money(Spend.Total(months));
                int asked = 0; long tokens = 0;
                foreach (SpendRow row in months) { asked += row.Asks; tokens += row.Tokens; }
                monthTotal.Text = months.Count == 0 ? "nothing yet this month" : asked + (asked == 1 ? " ask · " : " asks · ") + Spend.Tokens(tokens) + " tokens";
                for (int i = 0; i < modelNames.Length; i++)
                {
                    SpendRow row = i < months.Count ? months[i] : null;
                    modelNames[i].Text = row == null ? "" : ModelName(row);
                    modelAsks[i].Text = row == null ? "" : row.Asks.ToString(CultureInfo.InvariantCulture);
                    modelTokens[i].Text = row == null ? "" : Spend.Tokens(row.Tokens);
                    modelCosts[i].Text = row == null ? "" : Cost(row);
                }
                Cloud remote = pet.Brain.Remote;
                smallJobs.Text = SpendWords(remote == null || remote.Code || remote.Plan || remote.Kind == "local" ? null : remote.Model, pet.Brain.SmallJobs);
            });
            return 490;
        }
        private static string ModelName(SpendRow row)
        {
            string model = row.Model ?? "";
            return row.Kind != null && row.Kind.StartsWith("other:", StringComparison.Ordinal) ? Spend.Company(row.Kind) + " · " + model : model;
        }
        private static string Cost(SpendRow row)
        {
            if (Spend.Free(row.Kind, row.Model)) return "free";
            if (row.Cost == 0 && row.Unpriced > 0) return "?";
            return Spend.Money(row.Cost);
        }
        private static string SpendWords(string main, string small)
        {
            if (string.IsNullOrEmpty(main)) return "Pick a brain with an API key and she'll count what it costs here.";
            if (string.IsNullOrEmpty(small)) return "Small jobs stay on " + main + ": no cheaper model from the same provider is on your key.";
            return "Comments, glances, quick tool picks, translations and Code Mode summaries go to " + small + " instead of " + main + ".";
        }
        internal void Sync()
        {
            if (syncing || closed) return;
            syncing = true;
            try { foreach (Action read in readers) read(); }
            finally { syncing = false; }
        }
    }
}
