using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal class MainframeWindow : Window
    {
        private readonly Canvas header = new Canvas { Height = 50, Background = Brushes.Transparent };
        private readonly LayoutTransformControl headerZoom;
        private readonly NeonPlate headerPlate;
        internal readonly Canvas Page = new Canvas { Background = Brushes.Transparent };
        internal readonly LayoutTransformControl Zoomed;
        internal readonly ScrollViewer Scroll;
        private readonly NeonPlate plate;
        private readonly NeonRim rim;
        private readonly DispatcherTimer glide = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        private readonly Stopwatch clock = new Stopwatch();
        private Vector from, to;
        private PixelRect lastArea;
        private double lastDpi;
        private bool fitting;
        private double wantedZoom = 1;
        private Control keyed;
        private readonly HashSet<Key> keysHeld = new HashSet<Key>();
        protected bool Steered;
        // Sheets whose buttons sit at the bottom shrink to fit a small screen, like Windows' sheets, instead of scrolling them off.
        protected bool FitsScreen;
        private sealed class Stop
        {
            internal Control Control;
            internal NeonHead Head;
            internal int Section, Row;
            internal double Left, Middle;
        }
        internal double Zoom { get; private set; } = 1;
        internal bool GoldFrame { get { return plate.Gold; } set { if (plate.Gold == value) return; plate.Gold = value; rim.InvalidateVisual(); } }
        internal double PageHeight { get { return Page.Height; } }
        internal bool Gliding { get { return glide.IsEnabled; } }

        static MainframeWindow()
        {
            KeyDownEvent.AddClassHandler<NeonChoice>((row, e) => { MainframeWindow window = KeyWindow(row); if (window != null) Program.Guard(() => window.HeldKey(e)); }, RoutingStrategies.Tunnel);
            KeyUpEvent.AddClassHandler<NeonChoice>((row, e) => { MainframeWindow window = KeyWindow(row); if (window != null) window.keysHeld.Remove(e.Key); }, RoutingStrategies.Tunnel, true);
        }

        private static MainframeWindow KeyWindow(Control control)
        {
            for (StyledElement at = control; at != null; at = at is Popup popup ? popup.PlacementTarget : at.Parent)
                if (at is MainframeWindow window) return window;
            return null;
        }

        internal MainframeWindow(string title)
        {
            Title = "Capri " + title; NativeSurface.Register(this, NativeSurfaceRole.Mainframe); WindowDecorations = Avalonia.Controls.WindowDecorations.None; CanResize = false;
            Background = Brushes.Transparent; TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            FontFamily = MainframeTheme.Text; FontSize = MainframeTheme.Size; Foreground = MainframeTheme.White;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Zoomed = new LayoutTransformControl { Child = Page };
            Scroll = new ScrollViewer { Content = Zoomed, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
            plate = new NeonPlate { Child = Scroll };
            rim = new NeonRim { Plate = plate, IsHitTestVisible = false };
            headerZoom = new LayoutTransformControl { Child = header, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };
            headerPlate = new NeonPlate { Child = headerZoom, IsVisible = false };
            var surface = new Grid(); surface.Children.Add(plate); surface.Children.Add(headerPlate); surface.Children.Add(rim); Content = surface;
            header.PointerPressed += (_, e) => Program.Guard(() => { if (e.GetCurrentPoint(header).Properties.IsLeftButtonPressed && (e.Source == header || e.Source is NeonCaption)) BeginMoveDrag(e); });
            Scroll.ScrollChanged += (_, _) => { plate.Scroll = Scroll.Offset.Y / Zoom; plate.View = Scroll.Viewport.Height / Zoom; rim.InvalidateVisual(); };
            // Her buttons, switches, sliders and pickers go through Program.Guard by themselves (MainframeTheme), and the window's
            // own scrolling, keys, dragging and boxes do here, so a bug in Mainframe is written down instead of ending her.
            AddHandler(PointerWheelChangedEvent, (_, e) =>
            {
                e.Handled = true;
                Program.Guard(() =>
                {
                    Vector step = Wheel(e.Delta, e.KeyModifiers) * 36 * Zoom;
                    if (Precise(e.Delta)) { glide.Stop(); to = Clamped(Scroll.Offset - step); Scroll.Offset = to; }
                    else GlideTo((glide.IsEnabled ? to : Scroll.Offset) - step);
                });
            }, RoutingStrategies.Tunnel);
            glide.Tick += (_, _) => Program.Guard(() =>
            {
                double t = Math.Min(1, clock.Elapsed.TotalMilliseconds / 180), eased = 1 - Math.Pow(1 - t, 3);
                // A glide that fails still ends, so its timer can't spin forever.
                try { Scroll.Offset = from + (to - from) * eased; }
                finally { if (t >= 1) glide.Stop(); }
            });
            KeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Program.Guard(Back); } };
            AddHandler(KeyDownEvent, (_, e) => { if (!e.Handled) Program.Guard(() => Steer(e)); }, RoutingStrategies.Tunnel);
            AddHandler(PointerPressedEvent, (_, _) => Program.Guard(Unmark), RoutingStrategies.Tunnel);
            AddHandler(KeyUpEvent, (_, e) => { keysHeld.Remove(e.Key); }, RoutingStrategies.Tunnel, true);
            Deactivated += (_, _) => ReleaseKeys();
            Page.PointerPressed += (_, e) => Program.Guard(() => { if (e.GetPosition(Page).Y < 50 && e.GetCurrentPoint(Page).Properties.IsLeftButtonPressed && (e.Source == Page || e.Source is NeonCaption)) BeginMoveDrag(e); });
            AddHandler(GotFocusEvent, (_, e) => { if (e.Source is Control control) control.BringIntoView(); });
            SizeChanged += (_, _) => { surface.Clip = MainframeTheme.Cut(new Rect(Bounds.Size), 16 * Zoom, 6 * Zoom, 16 * Zoom, 6 * Zoom); rim.InvalidateVisual(); };
            Closed += (_, _) => glide.Stop();
            Opened += (_, _) => Program.Guard(ScreenChanged);
            PositionChanged += (_, _) => Program.Guard(ScreenChanged);
            ScalingChanged += (_, _) => Program.Guard(ScreenChanged);
        }

        protected virtual void Back() { Close(); }
        protected virtual bool PageKey(Key key) { return false; }
        protected virtual bool Finds(KeyEventArgs e) { return false; }
        private static bool Steerable(Control control) { return control is NeonButton || control is NeonSwitch || control is NeonSlider || control is NeonEntry; }
        private List<Stop> Stops()
        {
            var heads = new List<NeonHead>();
            var stops = new List<Stop>();
            foreach (Canvas canvas in new[] { header, Page })
                foreach (Control control in canvas.Children)
                {
                    if (!control.IsVisible || double.IsNaN(Canvas.GetLeft(control)) || double.IsNaN(Canvas.GetTop(control)) || double.IsNaN(control.Height)) continue;
                    if (control is NeonHead head) { heads.Add(head); continue; }
                    if (control.IsEnabled && Steerable(control)) stops.Add(new Stop { Control = control, Section = -1, Left = Canvas.GetLeft(control), Middle = Canvas.GetTop(control) + control.Height / 2 });
                }
            heads.Sort((one, other) => Column(one) != Column(other) ? Column(one).CompareTo(Column(other)) : Canvas.GetTop(one).CompareTo(Canvas.GetTop(other)));
            foreach (Stop stop in stops)
                for (int i = 0; i < heads.Count; i++)
                    if (Column(heads[i]) == Column(stop.Control) && Canvas.GetTop(heads[i]) <= stop.Middle) { stop.Section = i; stop.Head = heads[i]; }
            stops.Sort((one, other) => one.Section != other.Section ? one.Section.CompareTo(other.Section) : one.Middle != other.Middle ? one.Middle.CompareTo(other.Middle) : one.Left.CompareTo(other.Left));
            int row = 0;
            double anchor = 0;
            for (int i = 0; i < stops.Count; i++)
            {
                if (i == 0 || stops[i].Section != stops[i - 1].Section || stops[i].Middle - anchor > 10) { row++; anchor = stops[i].Middle; }
                stops[i].Row = row;
            }
            stops.Sort((one, other) => one.Row != other.Row ? one.Row.CompareTo(other.Row) : one.Left.CompareTo(other.Left));
            return stops;
        }
        private static int Column(Control control) { return (int)(Canvas.GetLeft(control) / 380); }
        private Control Held()
        {
            for (StyledElement at = FocusManager?.GetFocusedElement() as StyledElement; at != null; at = at.Parent)
                if (at.Parent == Page || at.Parent == header) return at as Control;
            return null;
        }
        private static int At(List<Stop> stops, Control control)
        {
            for (int i = 0; i < stops.Count; i++) if (stops[i].Control == control) return i;
            return -1;
        }
        internal bool Marks(Control control) { return keyed == control && control.IsKeyboardFocusWithin; }
        private void Unmark()
        {
            Control was = keyed;
            keyed = null;
            if (was != null) was.InvalidateVisual();
        }
        protected void Hold(Control control)
        {
            Unmark();
            keyed = control;
            Control target = control is NeonEntry entry ? entry.Box : control;
            target.Focus();
            control.InvalidateVisual();
        }
        protected void Land()
        {
            List<Stop> stops = Stops();
            foreach (Stop stop in stops) if (stop.Section >= 0) { Hold(stop.Control); return; }
            if (stops.Count > 0) Hold(stops[0].Control);
        }
        private void Step(int by)
        {
            List<Stop> stops = Stops();
            if (stops.Count == 0) return;
            int at = At(stops, Held());
            if (at < 0 && by > 0) { Land(); return; }
            Hold(stops[(at < 0 ? stops.Count - 1 : at + by + stops.Count) % stops.Count].Control);
        }
        private void Jump(int by)
        {
            List<Stop> stops = Stops();
            var firsts = new List<int>();
            for (int i = 0; i < stops.Count; i++)
                if (stops[i].Section >= 0 && (i == 0 || stops[i].Section != stops[i - 1].Section)) firsts.Add(i);
            if (firsts.Count == 0) { Step(by); return; }
            int at = At(stops, Held()), now = -1;
            if (at >= 0 && stops[at].Section >= 0)
                for (int i = 0; i < firsts.Count; i++) if (stops[firsts[i]].Section == stops[at].Section) now = i;
            int next = now < 0 ? (by > 0 ? 0 : firsts.Count - 1) : (now + by + firsts.Count) % firsts.Count;
            Hold(stops[firsts[next]].Control);
        }
        private void Along(int by)
        {
            List<Stop> stops = Stops();
            int at = At(stops, Held()), next = at + by;
            if (at < 0 || next < 0 || next >= stops.Count || stops[next].Row != stops[at].Row) return;
            Hold(stops[next].Control);
        }
        internal void ReleaseKeys() { keysHeld.Clear(); }
        private bool HeldKey(KeyEventArgs e)
        {
            if (e.Key != Key.Escape && (!Steered || e.Key != Key.Enter)) return false;
            TextBox box = e.Source as TextBox;
            if (e.Key == Key.Enter && box != null && box.AcceptsReturn) return true;
            if (!keysHeld.Add(e.Key)) e.Handled = true;
            return true;
        }
        private void Steer(KeyEventArgs e)
        {
            if (e.Source is NeonChoice) return;
            if (HeldKey(e) || !Steered) return;
            if (Finds(e)) { e.Handled = true; return; }
            Key key = e.Key;
            KeyModifiers mods = e.KeyModifiers;
            TextBox box = e.Source as TextBox ?? FocusManager?.GetFocusedElement() as TextBox;
            if (box != null && TopLevel.GetTopLevel(box) != this) box = null;
            bool lines = box != null && box.AcceptsReturn;
            if (key == Key.Tab && (mods == KeyModifiers.None || mods == KeyModifiers.Shift) && !(lines && box.AcceptsTab))
            {
                Jump(mods == KeyModifiers.Shift ? -1 : 1);
                e.Handled = true;
                return;
            }
            if (mods != KeyModifiers.None || lines) return;
            if (key == Key.Up || key == Key.Down) { Step(key == Key.Up ? -1 : 1); e.Handled = true; return; }
            if (key == Key.Left || key == Key.Right)
            {
                if (box != null || Held() is NeonSlider) return;
                Along(key == Key.Left ? -1 : 1);
                e.Handled = true;
                return;
            }
            if (box != null) return;
            if (keysHeld.Contains(key)) { e.Handled = true; return; }
            if (PageKey(key)) { keysHeld.Add(key); e.Handled = true; }
        }
        internal void Strike(Key key, KeyModifiers mods = KeyModifiers.None)
        {
            StrikeDown(key, mods);
            StrikeUp(key, mods);
        }
        internal KeyEventArgs StrikeDown(Key key, KeyModifiers mods = KeyModifiers.None, Control control = null)
        {
            Interactive target = control ?? this;
            if (control == null && FocusManager?.GetFocusedElement() is Control focused && (focused is NeonChoice || TopLevel.GetTopLevel(focused) == this)) target = focused;
            var e = new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = key, KeyModifiers = mods };
            target.RaiseEvent(e);
            return e;
        }
        internal void StrikeUp(Key key, KeyModifiers mods = KeyModifiers.None, Control control = null) { (control ?? this).RaiseEvent(new KeyEventArgs { RoutedEvent = KeyUpEvent, Key = key, KeyModifiers = mods }); }
        internal Control HeldNow { get { return Held(); } }
        internal bool HeldMarked { get { Control held = Held(); return held != null && Marks(held); } }
        internal string HeldSection
        {
            get
            {
                List<Stop> stops = Stops();
                int at = At(stops, Held());
                return at < 0 ? "nothing" : stops[at].Head == null ? "title" : stops[at].Head.Text;
            }
        }
        internal bool HeldFirst
        {
            get
            {
                List<Stop> stops = Stops();
                int at = At(stops, Held());
                return at >= 0 && (at == 0 || stops[at - 1].Section != stops[at].Section);
            }
        }
        internal void HoldRow(Control control) { Hold(control); }

        // Keep the same native header controls reachable while the long Linux settings page scrolls.
        protected void PinHeader(Control control)
        {
            Page.Children.Remove(control); header.Children.Add(control); headerPlate.IsVisible = true;
        }

        internal void Fit(double width, double height, double zoom)
        {
            if (fitting) return;
            fitting = true;
            try { wantedZoom = zoom; FitPage(width, height, zoom); }
            finally { fitting = false; }
        }
        private void ScreenChanged()
        {
            if (!IsVisible || fitting || double.IsNaN(Page.Width)) return;
            var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
            if (screen != null && (screen.WorkingArea != lastArea || screen.Scaling != lastDpi)) Fit(Page.Width, Page.Height, wantedZoom);
        }
        internal double FittedZoom(double zoom) { return FitsScreen ? FittedZoom(zoom, Page.Width, Page.Height, lastArea, lastDpi) : zoom; }
        internal static double FittedZoom(double zoom, double width, double height, PixelRect area, double dpi)
        {
            double fits = Math.Min((area.Width / dpi - 32) / width, (area.Height / dpi - 48) / Math.Min(height, 820));
            return Math.Max(Math.Min(zoom, 0.75), Math.Min(zoom, fits));
        }

        private void FitPage(double width, double height, double zoom)
        {
            var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
            double dpi = screen?.Scaling ?? RenderScaling;
            var area = screen?.WorkingArea ?? new PixelRect(0, 0, 1280, 900);
            lastArea = area; lastDpi = dpi;
            if (FitsScreen) zoom = FittedZoom(zoom, width, height, area, dpi);
            Zoom = zoom;
            header.Width = width; headerZoom.LayoutTransform = new ScaleTransform(zoom, zoom);
            headerPlate.Zoom = zoom; headerPlate.Clip = new RectangleGeometry(new Rect(0, 0, width * zoom, 50 * zoom));
            Page.Width = width; Page.Height = height;
            Zoomed.LayoutTransform = new ScaleTransform(zoom, zoom);
            plate.Zoom = zoom; plate.Page = height;
            Width = Math.Min(width * zoom, Math.Max(200, area.Width / dpi - 32));
            Height = Math.Min(Math.Min(height, 820) * zoom, Math.Max(180, area.Height / dpi - 48));
            if (IsVisible)
            {
                int maxX = area.Right - (int)Math.Ceiling(Width * dpi), maxY = area.Bottom - (int)Math.Ceiling(Height * dpi);
                Look.Position(this, new PixelPoint(Math.Clamp(Position.X, area.X, Math.Max(area.X, maxX)), Math.Clamp(Position.Y, area.Y, Math.Max(area.Y, maxY))));
            }
            UpdateLayout();
            plate.View = Scroll.Viewport.Height / Zoom; rim.InvalidateVisual();
        }

        // A trackpad swipe up carries a little sideways drift too, so both directions move the page; dropping the up and down
        // whenever there was any sideways left her stuck at the bottom on a Mac. Shift turns a plain wheel sideways.
        internal static Vector Wheel(Vector delta, KeyModifiers keys)
        {
            if ((keys & KeyModifiers.Shift) != 0 && delta.X == 0) return new Vector(delta.Y, 0);
            return delta;
        }
        // A trackpad sends many small fractional steps and already eases them itself, momentum included, so they move the page
        // as they come; gliding each one again made every swipe start and end slowly. A mouse wheel's whole notches still glide.
        internal static bool Precise(Vector delta)
        {
            return delta.X != Math.Round(delta.X) || delta.Y != Math.Round(delta.Y);
        }
        private Vector Clamped(Vector offset)
        {
            return new Vector(Math.Clamp(offset.X, 0, Math.Max(0, Scroll.Extent.Width - Scroll.Viewport.Width)), Math.Clamp(offset.Y, 0, Math.Max(0, Scroll.Extent.Height - Scroll.Viewport.Height)));
        }
        internal void GlideTo(Vector offset)
        {
            from = Scroll.Offset;
            to = Clamped(offset);
            clock.Restart(); glide.Start();
        }
        internal void Settle() { glide.Stop(); Scroll.Offset = to; }
        internal void Top() { glide.Stop(); to = Scroll.Offset = new Vector(); }
        internal void SavePicture(string path)
        {
            Top(); UpdateLayout();
            // Linux's window manager can still be catching up on a new size, so the picture lays her out at the size she asked for
            // and leaves the window to lay out again at its own.
            var surface = (Control)Content; var size = new Size(Width, Height); var clip = surface.Clip;
            surface.Clip = MainframeTheme.Cut(new Rect(size), 16 * Zoom, 6 * Zoom, 16 * Zoom, 6 * Zoom);
            surface.Measure(size); surface.Arrange(new Rect(size));
            using (var bitmap = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(Width), (int)Math.Ceiling(Height)), new Vector(96, 96))) { bitmap.Render(surface); bitmap.Save(path); }
            surface.Clip = clip; surface.InvalidateMeasure();
        }
        internal static T Put<T>(Canvas canvas, T control, double x, double y, double width, double height, string name = null) where T : Control
        {
            Canvas.SetLeft(control, x); Canvas.SetTop(control, y); control.Width = width; control.Height = height;
            if (name != null) AutomationProperties.SetName(control, name);
            canvas.Children.Add(control); return control;
        }
    }

    internal sealed partial class Mainframe : MainframeWindow
    {
        private sealed class Item
        {
            internal Control Control;
            internal double X, Y;
            internal int Page;
            internal Func<bool> When;
        }
        private readonly Pet pet;
        private readonly List<Item> items = new List<Item>();
        private readonly List<Action> readers = new List<Action>();
        private readonly Dictionary<string, Control> rows = new Dictionary<string, Control>();
        private readonly Dictionary<string, Action<int>> changes = new Dictionary<string, Action<int>>();
        private readonly List<Window> sheets = new List<Window>();
        internal RemoteSheet Remote { get; private set; }
        private readonly DispatcherTimer status = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        // Support's heart beats twice every 7 seconds while her main page shows, and its rim lights with it (Lachy, 4 Nov).
        private const double BeatMs = 7000;
        private readonly DispatcherTimer heartbeat = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        private readonly Stopwatch beatClock = Stopwatch.StartNew();
        private readonly NeonButton support, remoteKey;
        private readonly NeonCaption brainKind, brainName, brainNote, voiceNote, updateNote, nameListeningNote, spendLine, resourcesLine, pointsLine;
        private readonly NeonCaption hearingNote;
        private readonly NeonButton[] hearingFixes = new NeonButton[2];
        private readonly NeonSwitch nameToggle, rapidToggle;
        private readonly NeonButton more, advanced, minimize, close, brainPower, changeBrain, setup, refresh, voiceConnect, cloudVoice, customVoice, showHide;
        private readonly NeonCaption build;
        private readonly Dictionary<NeonEntry, string> entries = new Dictionary<NeonEntry, string>();
        private readonly NeonRung[] voices = new NeonRung[5];
        private readonly NeonPicker models, cloudPick, voicePicker, speechModels;
        private readonly NeonPicker huskMode;
        private readonly NeonCaption huskLabel;
        private readonly NeonPicker thinkingLevel;
        private readonly NeonCaption thinkingLabel, extraLabel;
        private readonly NeonButton thinkingExtra;
        private readonly NeonSwitch stayRow;
        private NeonPicker chimeSet;
        private NeonSlider chimeVolume;
        private NeonSwitch chimeSent, chimeHeard, chimeListening;
        private static readonly string[] ChimeVolumeNames = { "10%", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%" };
        private readonly NeonPicker answers;
        private readonly Control answersLabel;
        private readonly NeonEntry voiceKey, voiceId, nickname, custom, localAddress, weatherCity;
        private bool paged, syncing, closed, finishing;
        private string layout;
        private int building;
        private static readonly int[] FrameSizes = { 0, 100, 125, 150, 175, 200 };
        private static readonly string[] FrameNames = { "Auto", "100%", "125%", "150%", "175%", "200%" };
        private static readonly string[] CloudProviders = { Speakers.ElevenLabs, Speakers.Fish, Speakers.OpenAi };
        private static readonly string[] CloudProviderNames = { "ElevenLabs", "Fish Audio" };
        private static readonly string[] CloudProviderNamesKept = { "ElevenLabs", "Fish Audio", "OpenAI" };
        private static readonly string[] Lengths = { "Short", "Medium", "Long" };
        private static readonly string[] ReplyNames = { "Short", "Medium", "Long", "No limit" };
        private static readonly int[] Recalls = { 8, 16, 32 };
        private static readonly int[][] FoldedLeft = { new[] { 232, 428 }, new[] { 478, 488 }, new[] { 644, 940 }, new[] { 1040, 1121 }, new[] { 1232, 1284 }, new[] { 1284, 1312 } };
        private static readonly int[][] FoldedRight = { new[] { 166, 194 }, new[] { 400, 782 }, new[] { 1038, 2028 } };
        private static readonly int[][] FoldedRightLinux = { new[] { 166, 194 }, new[] { 400, 782 }, new[] { 1066, 2028 } };
        // Her ears and Open ears folder, under Typing mode on Mac and Linux. Simple Settings folds them with the rest of VOICE.
        private static readonly int[] EarsBand = { 428, 488 };
        private static readonly int[] ChimeBand = { 488, 630 };
        private static bool HearsHere => OperatingSystem.IsMacOS() || OperatingSystem.IsLinux();
        private static int[][] With(int[][] bands, int[] band) { var all = new int[bands.Length + 1][]; bands.CopyTo(all, 0); all[bands.Length] = band; return all; }
        private static readonly int[][] MissingLeft = { new[] { 428, 648 }, new[] { 672, 700 }, new[] { 756, 784 }, new[] { 854, 940 }, new[] { 1040, 1121 }, new[] { 1150, 1314 }, new[] { 1342, 1728 } };
        private static readonly int[][] MissingRight = { new[] { 316, 344 }, new[] { 400, 428 }, new[] { 581, 665 }, new[] { 1038, 1180 }, new[] { 1408, 2028 } };
        private static readonly int[][] MissingRightLinux = { new[] { 316, 344 }, new[] { 400, 428 }, new[] { 581, 665 }, new[] { 1066, 1180 }, new[] { 1408, 2028 } };

        internal Mainframe(Pet owner) : base("Mainframe")
        {
            pet = owner;
            Steered = true;
            Caption("MAINFRAME", 24, 15, 120, 29, MainframeTheme.Rose, 64.0 / 3, true, true);
            // Kelv's Hyprland changes: a minimized Mainframe has no taskbar there to come back from, so it gets only Close,
            // and Super+C closes it the way Hyprland folk expect. Super is Meta here; on a Mac Meta is Cmd and Cmd+C is copy,
            // so this stays on Hyprland.
            bool hyprland = OperatingSystem.IsLinux() && HyprlandDesktop.Current != null;
            if (!hyprland)
            {
                minimize = Key("", 300, 20, 26, 22, () => WindowState = WindowState.Minimized); minimize.Glyph = 1;
                AutomationProperties.SetName(minimize, "Minimize");
                MainframeTips.Explain(minimize, "Minimize");
            }
            close = Key("", 330, 20, 26, 22, hyprland ? (Action)Shut : Close); close.Glyph = 2;
            AutomationProperties.SetName(close, "Close");
            MainframeTips.Explain(close, "Close");
            if (hyprland) KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.C && e.KeyModifiers == KeyModifiers.Meta) { e.Handled = true; Program.Guard(Shut); } };
            more = Key("Settings", 146, 20, 84, 22, () => { if (modded) ShowMods(false); else ShowSettings(!paged); }); more.Accent = MainframeTheme.Cyan; more.Loud = true;
            // Mods sits right beside Settings in her title bar, as on Windows (Lachy, 4 Nov: "I like mods better next to settings").
            modsKey = Key("Mods", 234, 20, 56, 22, () => ShowMods(!modded));
            foreach (Item item in items) item.Page = -1;
            Section("BRAIN", 0, 58);
            brainKind = Caption("", 80, 58, 112, 18, MainframeTheme.Cyan, 34.0 / 3, true); brainKind.Ellipsis = true;
            AutomationProperties.SetName(brainKind, "Brain capability");
            brainPower = Key("Turn off", 198, 56, 76, 20, () => pet.SetNoAi(!pet.MainframeNoAi));
            changeBrain = Key("Change", 280, 56, 76, 20, OpenBrain); changeBrain.Accent = MainframeTheme.Cyan;
            AutomationProperties.SetName(changeBrain, "Change her brain");
            brainName = Caption("", 28, 82, 328, 20, MainframeTheme.White, 44.0 / 3, true); brainName.Ellipsis = true;
            brainNote = Caption("", 28, 104, 328, 24, MainframeTheme.Faint); brainNote.Ellipsis = true;
            models = Picker("Brain model", 28, 136, 244, () => Array.IndexOf(pet.MainframeModels, pet.Brain.Model), i => { if (i >= models.Choices.Length) return; if (i == models.Choices.Length - 1 && LocalOllama) pet.AskPull(); else pet.MainframePickListedModel(models.Choices[i]); }); models.Ellipsis = true;
            refresh = Key("Refresh", 280, 136, 76, 28, pet.MainframeRefresh);
            setup = Key("Set up her brain", 28, 212, 170, 28, pet.PullBrain); setup.Accent = MainframeTheme.Cyan; setup.Loud = true;
            Caption("1. Open Ollama.", 28, 138, 328, 18, MainframeTheme.Faint);
            Caption("2. Download her brain.", 28, 160, 328, 18, MainframeTheme.Faint);
            Caption("3. Pick a model.", 28, 182, 328, 18, MainframeTheme.Faint);
            Caption("Have Ollama? Open it, then press Refresh.", 28, 248, 328, 18, MainframeTheme.Faint, 12);
            Section("VOICE", 0, 184);
            string[] voiceNames = { "OFF", "RETAINED LOCAL", "CUSTOM LOCAL", "CLOUD VOICE", "SYSTEM VOICE" };
            string[] voiceHints = { "Silent · text only", "Existing voice pack", "Your own model", "Needs a key", "Built in · no key" };
            for (int i = 0; i < 5; i++)
            {
                if (i == 1 && !OperatingSystem.IsLinux()) continue;
                int at = i;
                voices[i] = Add(new NeonRung { Text = voiceNames[i], Hint = voiceHints[i] }, 28, i == 4 ? 256 : 208 + i * 24, i == 2 || i == 3 ? 246 : 328, 23, voiceNames[i]);
                voices[i].Click += (_, _) => pet.MainframeVoiceModePick(at);
            }
            Key("Set up", 276, 257, 80, 22, OpenServer);
            Key("Setup guide", 276, 281, 80, 22, () => { if (Program.Smoke == null) Pet.Browse(pet.MainframeCloudVoiceGuideUrl); });
            cloudPick = Picker("Cloud voice service", 28, 310, 108, () => Array.IndexOf(CloudProviders, pet.MainframeCloudVoiceProvider), i => pet.MainframeCloudVoicePick(CloudProviders[i]));
            cloudPick.Options(CloudProviderNames);
            cloudVoice = Key("Set up Fish Audio...", 144, 310, 212, 28, OpenFishVoice); cloudVoice.Chevron = true; cloudVoice.Ellipsis = true;
            MainframeTips.Explain(cloudVoice, "Cloud voice service");
            voiceKey = Entry("ElevenLabs API key", "ElevenLabs key", 136, 310, 136, 28, ConnectVoice, true);
            voiceConnect = Key("Connect", 280, 310, 76, 28, ConnectVoice);
            MainframeTips.Explain(voiceConnect, "ElevenLabs API key");
            voiceId = Entry("ElevenLabs voice ID", "Voice ID", 28, 346, 196, 28, () => pet.ChooseVoice(voiceId.Box.Text));
            voicePicker = new NeonPicker { Width = 196, Height = 28, Ellipsis = true };
            voicePicker.Changed += i => { pet.ChooseVoice(pet.MainframeVoiceIds[i]); Sync(); }; changes["Voice"] = i => voicePicker.Pick(i); rows["Voice"] = voicePicker;
            readers.Add(() => voicePicker.Selected = Array.IndexOf(pet.MainframeVoiceIds, pet.Saved.VoiceId));
            speechModels = Picker("Speech model", 232, 346, 124, () => Array.IndexOf(pet.MainframeSpeechIds, pet.Saved.SpeechModel ?? ""), i => pet.SetSpeechModel(pet.MainframeSpeechIds[i])); speechModels.Ellipsis = true;
            MainframeTips.Explain(speechModels, "Default model");
            voiceId.Chevron = true; voiceId.Drop += () => { pet.MainframeLoadVoices(); voicePicker.OpenAt(voiceId); };
            voiceId.Box.LostFocus += (_, _) => Program.Guard(() => { if (voiceId.Box.Text != pet.Saved.VoiceId && !string.IsNullOrWhiteSpace(voiceId.Box.Text)) pet.ChooseVoice(voiceId.Box.Text.Trim()); });
            customVoice = Key("Voice server", 28, 346, 328, 28, OpenServer); customVoice.Chevron = true; customVoice.Ellipsis = true;
            MainframeTips.Explain(customVoice, "CUSTOM LOCAL");
            voiceNote = Caption("", 28, 499, 244, 22, MainframeTheme.Faint); voiceNote.Ellipsis = true;
            var voiceTest = Key("Test voice", 280, 499, 76, 22, () => { if (Program.Smoke == null) pet.HearStyle(); });
            items[items.Count - 1].When = () => pet.MainframeVoiceMode != 0;
            // The hearing line sits under her voice rows, like Windows' under VOICE, and her name listening waits below it.
            hearingNote = Caption("", 28, 524, 328, 20, MainframeTheme.Faint); hearingNote.Ellipsis = true;
            var hearingTip = new TextBlock { MaxWidth = 332, TextWrapping = TextWrapping.Wrap, Text = HearingStatus.Tip };
            ToolTip.SetTip(hearingNote, hearingTip);
            hearingFixes[0] = Add(new NeonButton { Text = "" }, 28, 548, 136, 22);
            hearingFixes[1] = Add(new NeonButton { Text = "" }, 172, 548, 110, 22);
            for (int i = 0; i < hearingFixes.Length; i++)
            {
                int at = i;
                hearingFixes[i].Click += (_, _) => pet.HearingFixAt(at);
                hearingFixes[i].IsVisible = false;
                ToolTip.SetTip(hearingFixes[i], new TextBlock { MaxWidth = 332, TextWrapping = TextWrapping.Wrap, Text = i == 0 ? HearingStatus.TestTip : HearingStatus.TypeTip });
            }
            nameListeningNote = null;
            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
            {
                nameToggle = Toggle("Listen for Hey Capri", 0, 574, () => pet.Saved.ListenCapri, pet.SetNameListening);
                nameToggle.Switch = 138;
                var nameTip = new TextBlock { MaxWidth = 332, TextWrapping = TextWrapping.Wrap };
                ToolTip.SetTip(nameToggle, nameTip);
                readers.Add(() => nameTip.Text = pet.NameListeningStatus);
                nameListeningNote = Caption("", 28, 605, 328, 22, MainframeTheme.Faint); nameListeningNote.Ellipsis = true;
                MainframeTips.Explain(nameListeningNote, "Listen for Capri");
                rapidToggle = Toggle("Rapid voice", 0, 631, () => pet.Saved.RapidVoice, pet.SetRapidVoice);
                rapidToggle.Switch = 138;
                MainframeTips.Explain(rapidToggle, "Rapid voice");
            }
            Section("CAPRI", 0, 540);
            remoteKey = Key("Remote", 100, 539, 88, 18, OpenRemote);
            AutomationProperties.SetName(remoteKey, "Capri Remote: chat with her from your phone");
            // Her version sits where Mods was, beside Support, now Mods is up by Settings.
            build = Caption("v" + typeof(Pet).Assembly.GetName().Version.ToString(), 196, 539, 66, 18, MainframeTheme.Faint, 34.0 / 3); build.Align = TextAlignment.Right;
            // Shorter than a band's other keys and level with CAPRI, so its lit rim stays off the band's teal rule (Lachy, 4 Nov).
            support = Key("Support", 268, 539, 88, 18, () => { if (Program.Smoke == null) Pet.Browse("https://ko-fi.com/lachysdev"); });
            support.Heart = true;
            showHide = Key("Hide Capri", 28, 562, 104, 28, pet.MainframeToggleHidden);
            Key("Bring here", 140, 562, 104, 28, pet.Bring);
            Key("Talk to her", 252, 562, 104, 28, () => pet.Talk.Open());
            Key("Check for updates", 28, 606, 150, 28, pet.MainframeUpdateCheck);
            Key("Help", 186, 606, 62, 28, () => { if (Program.Smoke == null) Pet.Browse(Pet.HelpPage); });
            Key("Quit Capri", 256, 606, 100, 28, pet.Quit).Accent = MainframeTheme.Hot;
            updateNote = Caption("", 28, 644, 328, 18, MainframeTheme.Faint, 34.0 / 3); updateNote.Ellipsis = true;
            // Resources and Spend sit under her update note as on Windows' main page.
            var resourcesKey = Key("Resources", 28, 674, 112, 20, OpenResources); resourcesKey.Chevron = true;
            AutomationProperties.SetName(resourcesKey, "Resources: what's using your CPU, RAM and GPU, Capri's parts apart from other programs");
            resourcesLine = Caption("", 148, 674, 208, 18, MainframeTheme.Faint, 34.0 / 3); resourcesLine.Align = TextAlignment.Right; resourcesLine.Ellipsis = true;
            AutomationProperties.SetName(resourcesLine, "CPU and RAM in use");
            readers.Add(() => resourcesLine.Text = CapriDesktop.Resources.Line());
            var spendKey = Key("Spend", 28, 704, 112, 20, OpenSpend); spendKey.Chevron = true;
            AutomationProperties.SetName(spendKey, "Spend: what her brain cost on your API keys today and this month, model by model");
            spendLine = Caption("", 148, 704, 208, 18, MainframeTheme.Faint, 34.0 / 3); spendLine.Align = TextAlignment.Right; spendLine.Ellipsis = true;
            readers.Add(() => spendLine.Text = Spend.Line());
            var pointsKey = Key("Points", 28, 734, 112, 20, () => OpenPoints()); pointsKey.Chevron = true;
            items[items.Count - 1].When = delegate { return pet.PointsOn; };
            AutomationProperties.SetName(pointsKey, "Points: earn them with her, then spend them on Max passes and looks");
            pointsLine = Caption("", 148, 734, 208, 18, MainframeTheme.Faint, 34.0 / 3); pointsLine.Align = TextAlignment.Right; pointsLine.Ellipsis = true;
            items[items.Count - 1].When = delegate { return pet.PointsOn; };
            AutomationProperties.SetName(pointsLine, "Points balance");
            readers.Add(() => { pointsLine.Text = pet.PointsLine; GoldFrame = pet.Points.GoldFrame; });
            if (pet.WebsiteMonitor != null)
            {
                var websiteKey = Key("Website checks", 28, 764, 158, 20, OpenWebsiteChecks);
                websiteKey.Chevron = true;
                AutomationProperties.SetName(websiteKey, "Website checks for topics, public pages and stock price alerts");
            }
            building = 1;
            advanced = Key("Advanced Settings", 238, 20, 136, 22, () => { pet.SetAdvancedSettings(!pet.Saved.AdvancedSettings); ShowSettings(true); }); advanced.Accent = MainframeTheme.Cyan; advanced.Loud = true;
            BuildSearch();
            Section("YOU", 0, 58);
            var personality = Add(new NeonPicker(), 72, 55, 106, 20, "Her personality");
            personality.Check = false;
            // Match the released row's explicit fallback for narrower native text.
            personality.Ellipsis = true;
            personality.Options(new[] { "Edit personality.md", "Reset to default" }); personality.Text = "Her personality";
            personality.Changed += i => { if (i == 0) pet.OpenPersonality(); else pet.ResetPersonality(); personality.Text = "Her personality"; };
            Key("Open her notes", 184, 55, 96, 20, () => pet.OpenNotes()).Ellipsis = true;
            Key("File editor", 286, 55, 70, 20, () => pet.OpenFiles(0)).Ellipsis = true;
            var language = Picker("Language", 184, 85, 172, () => LanguageIndex(), i => pet.SetLanguage(Brain.Languages[i, 1]));
            language.Height = 22;
            var languages = new string[Brain.Languages.GetLength(0)];
            for (int i = 0; i < languages.Length; i++) languages[i] = Brain.Languages[i, 0];
            language.Options(languages); language.Ellipsis = true;
            Named("I speak", 0, 82);
            answers = Picker("She answers in", 184, 113, 172, () => AnswerIndex(), i => pet.SetReplyLanguage(Hands.StepsOf("reply_language")[i]));
            answers.Height = 22;
            var replies = new string[Brain.Languages.GetLength(0) + 2];
            replies[0] = LanguagePair.SameName; replies[1] = LanguagePair.AutoName;
            for (int i = 0; i < languages.Length; i++) replies[i + 2] = languages[i];
            answers.Options(replies); answers.Ellipsis = true;
            answersLabel = Named("She answers in", 0, 110);
            Caption("What should she call you?", 28, 116, 200, 18);
            Key("Get to know me", 236, 113, 120, 22, pet.GetToKnow);
            nickname = Entry("What should she call you?", "Your name or a nickname", 28, 141, 244, 22, () => pet.SetNickname(nickname.Box.Text));
            Key("Save", 280, 141, 76, 22, () => pet.SetNickname(nickname.Box.Text));
            Section("VOICE", 0, 180);
            var toneNote = Caption("Applies to every voice", 88, 178, 192, 20, MainframeTheme.Faint, 34.0 / 3); toneNote.Align = TextAlignment.Right;
            readers.Add(() => toneNote.Text = pet.RetainedVoice ? "Tone: retained profile" : "Applies to every voice");
            var layersKey = Key("Layers", 286, 177, 70, 20, OpenLayers);
            readers.Add(() => { layersKey.IsEnabled = !pet.RetainedVoice; layersKey.Picked = VoiceFx.Layers.On; layersKey.InvalidateVisual(); });
            Slider("Volume", Pet.VolumeNames, 0, 204, () => Nearest(Pet.Volumes, Voice.Loudness), i => pet.SetVolume(Pet.Volumes[i]));
            Slider("Pitch", Pet.PitchNames, 0, 232, () => VoiceFx.Pitch + VoiceFx.MostPitch, i => pet.SetPitch(i - VoiceFx.MostPitch), true);
            Slider("Speed", Pet.PaceNames, 0, 260, () => Nearest(Pet.Paces, VoiceFx.Speed), i => pet.SetPace(Pet.Paces[i]), true);
            Slider("Robot", Pet.AmountNames, 0, 288, () => Nearest(Pet.Amounts, VoiceFx.Robot), i => pet.SetRobot(Pet.Amounts[i]), true);
            Slider("Glitch", Pet.AmountNames, 0, 316, () => Nearest(Pet.Amounts, VoiceFx.Glitch), i => pet.SetGlitch(Pet.Amounts[i]), true);
            Slider("Sounds", Pet.SoundNames, 0, 344, () => Nearest(Pet.SoundLevels, Sfx.Level), i => pet.SetSounds(Pet.SoundLevels[i]));
            Toggle("Typing sound", 0, 372, () => pet.TypingSound, pet.SetTyping).Hint = "When she types";
            Named("Typing mode", 0, 400);
            var typingMode = Picker("Typing mode", 184, 403, 172, () => pet.Saved.Typing, pet.SetTypingMode); typingMode.Height = 22; typingMode.Options(new[] { "Auto", "On", "Off" });
            if (OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
            {
                // Her ears are the speech models you put in her ears folder, so the list is read again each time Mainframe syncs.
                Named("Her ears", 0, 428);
                NeonPicker ears = null;
                ears = Picker("Her ears", 184, 431, 172, () =>
                {
                    string[] names = pet.EarsChoices();
                    ears.Options(names);
                    return Math.Max(0, Array.IndexOf(names, pet.Saved.Ears ?? "Auto"));
                }, i => pet.SetEars(pet.EarsChoices()[Math.Min(i, pet.EarsChoices().Length - 1)]));
                ears.Height = 22; ears.Ellipsis = true; ears.Options(pet.EarsChoices());
                Key("Open ears folder", 28, 459, 328, 22, pet.OpenEars);
            }
            Named("Sound set", 0, 488);
            chimeSet = Picker("Sound set", 184, 491, 172, () => pet.ChimeSetStep, i => pet.SetChimeSet(Chimes.Picked[i]));
            chimeSet.Height = 22; chimeSet.Options(ChimeSetNames());
            ToolTip.SetTip(chimeSet, "Which set of chimes she plays");
            AutomationProperties.SetName(chimeSet, "Which set of chimes she plays");
            chimeVolume = Slider("Chime volume", ChimeVolumeNames, 0, 518, () => pet.ChimeVolumeStep, i => pet.SetChimeVolume((i + 1) * 10), false, () => pet.PreviewChime());
            ToolTip.SetTip(chimeVolume, "How loud her chimes are");
            AutomationProperties.SetName(chimeVolume, "How loud her chimes are");
            chimeSent = Toggle("Message sent", 0, 546, () => pet.ChimeOn(Chime.Sent), on => pet.SetChime(Chime.Sent, on));
            AutomationProperties.SetName(chimeSent, "Message sent. A soft rising tick when your typed message goes to her");
            chimeHeard = Toggle("Heard you", 0, 574, () => pet.ChimeOn(Chime.Heard), on => pet.SetChime(Chime.Heard, on));
            AutomationProperties.SetName(chimeHeard, "Heard you. A soft falling tick when she's heard you finish talking");
            chimeListening = Toggle("Listening", 0, 602, () => pet.ChimeOn(Chime.Listening), on => pet.SetChime(Chime.Listening, on));
            AutomationProperties.SetName(chimeListening, "Listening. Three soft rising ticks when Listen for Capri hears her name and opens her ears");
            readers.Add(() => { bool on = pet.ChimesOn; chimeSet.IsEnabled = chimeVolume.IsEnabled = on; });
            Section("MOVES", 0, 648);
            Slider("Wander", Pet.WanderNames, 0, 700, () => pet.Saved.Wander, pet.SetWander);
            Slider("Sleep", Pet.SleepNames, 0, 728, () => Array.IndexOf(Pet.Sleeps, pet.SleepAfter), i => pet.SetSleepAfter(Pet.Sleeps[i]));
            Toggle("Dance to music", 0, 784, () => !pet.Saved.NoDance, pet.SetDanceToMusic);
            Toggle("Glitch in at startup", 0, 812, () => !pet.Saved.NoIntro, pet.SetIntro).Switch = 68;
            if (OperatingSystem.IsLinux())
            {
                Section("KEYS", 0, 854);
                Key("Set up mouse and keyboard", 28, 881, 328, 22, pet.MainframeSetupInput);
            }
            Section("WEATHER", 0, 944);
            Toggle("Weather", 0, 968, () => pet.WeatherOn, pet.SetWeather);
            weatherCity = Entry("Weather city", "Your city, like Sydney, Australia", 28, 999, 244, 22, () => pet.SetWeatherCity(weatherCity.Box.Text));
            Key("Save", 280, 999, 76, 22, () => pet.SetWeatherCity(weatherCity.Box.Text));
            Caption("From Open-Meteo, no key. Only the city you type is sent.", 28, 1024, 328, 14, MainframeTheme.Faint, 34.0 / 3);
            BuildShard(1730);
            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
            {
                Section("UNINSTALL", 0, 1830);
                Key("Uninstall Capri", 28, 1857, 328, 28, OpenUninstall).Accent = MainframeTheme.Hot;
                Caption("Removes her from this computer. You choose if her memories go too.", 28, 1891, 328, 18, MainframeTheme.Faint, 34.0 / 3).Ellipsis = true;
            }
            Section("CAPRI", 380, 58);
            Slider("Size", Pet.SizeNames, 380, 82, () => Nearest(Pet.Sizes, pet.BodySize), i => pet.Resize(Pet.Sizes[i]));
            Toggle("Check in on me", 380, 110, () => !pet.Saved.NoCheckIns, pet.SetCheckIns);
            Toggle("Always on top", 380, 138, () => pet.OnTop, pet.SetOnTop);
            var frameSize = Slider("Mainframe size", FrameNames, 380, 166, () => Array.IndexOf(FrameSizes, Pet.FrameSize(pet.Saved.MainframeSize)), i => { }); frameSize.Deferred = true;
            frameSize.Released += () => { if (!syncing) pet.SetMainframeSize(FrameSizes[frameSize.Value]); };
            Slider("Mainframe colours", MainframeTheme.LookNames, 380, 194, () => MainframeTheme.ClampLook(pet.Saved.MainframeColours), pet.SetMainframeColours);
            Toggle("Head pats", 380, 222, () => pet.HeadPats, pet.SetHeadPats);
            Toggle("Legacy stand", 380, 250, () => pet.LegacyStand, pet.SetLegacyStand);
            Section("WATCH", 380, 292);
            Toggle("Remember what she sees", 380, 344, () => !pet.Saved.NoCaughtUp, pet.SetCaughtUp).Switch = 68;
            Slider("Every", Pet.GlanceStepNames, 380, 372, () => pet.Saved.Watch ? 1 + Nearest(Pet.GlanceGaps, pet.GlanceGap) : 0, i => pet.SetWatchEvery(i == 0 ? 0 : Pet.GlanceGaps[i - 1]));
            Section("BRAIN", 380, 442);
            huskLabel = Caption("Code/Husk Mode", 408, 472, 146, 16);
            readers.Add(delegate { if (huskMode != null) huskMode.Options(HuskOptions()); });
            huskMode = Picker("Code/Husk Mode", 564, 469, 172, delegate { return HuskWatch.Choice(pet.HuskMode); }, delegate(int choice) { if (choice >= HuskWatch.Choices(pet.HuskMode).Length) pet.SetHuskVerbosity(pet.Saved.NoHuskVerbosity); else pet.SetHusk(HuskWatch.Modes[choice]); });
            huskMode.Height = 22;
            huskMode.Options(HuskOptions());
            readers.Add(delegate { huskMode.IsEnabled = !pet.HuskChanging; });
            ToolTip.SetTip(huskMode, "Watch Claude Code, Codex or OpenCode through her hooks or plugin. Restart the coding app after changing this.");
            thinkingLabel = Caption("Thinking", 408, 500, 146, 16);
            readers.Add(delegate
            {
                if (thinkingLevel == null) return;
                string[] choices = new string[ThinkingLevels.Names.Length];
                bool[] greyed = new bool[choices.Length];
                for (int i = 0; i < choices.Length; i++)
                {
                    string why = pet.Brain.ThinkingWhy(i);
                    choices[i] = why == null ? ThinkingLevels.Names[i] : ThinkingLevels.Names[i] + " · " + why;
                    greyed[i] = why != null;
                }
                thinkingLevel.Options(choices);
                thinkingLevel.Greyed = greyed;
            });
            thinkingLevel = Picker("Thinking", 564, 497, 172, () => pet.Brain.ThinkingLevel, pet.SetThinking);
            thinkingLevel.Height = 22;
            thinkingLevel.Ellipsis = true;
            extraLabel = Caption("Extra request JSON", 408, 528, 146, 16);
            thinkingExtra = Add(new NeonButton { Text = "Add" }, 564, 525, 172, 22, "Extra request JSON");
            thinkingExtra.Click += (_, _) => { OpenThinkingExtra(); Sync(); };
            readers.Add(delegate
            {
                thinkingExtra.Text = pet.Brain.ThinkingExtra == null ? "Add" : "Edit";
                thinkingExtra.IsEnabled = pet.Brain.ThinkingOpen;
                thinkingExtra.InvalidateVisual();
            });
            stayRow = Toggle("Stay on my model", 380, 466, () => pet.Saved.StayOnModel, pet.SetStay);
            items[items.Count - 1].When = () => pet.NvidiaBrain;
            Slider("Replies", ReplyNames, 380, 466, () => pet.Replies, pet.SetReplies);
            int[] recallChoices = Array.IndexOf(Recalls, Brain.Recall) < 0 ? new[] { Recalls[0], Recalls[1], Recalls[2], Brain.Recall } : Recalls;
            string[] recallLabels = recallChoices.Length == Recalls.Length ? Lengths : new[] { Lengths[0], Lengths[1], Lengths[2], Brain.Recall + " turns" };
            Slider("Memory", recallLabels, 380, 494, () => Array.IndexOf(recallChoices, Brain.Recall), i => pet.SetRecall(recallChoices[i]));
            Slider("Bubble", Pet.BubbleNames, 380, 522, () => pet.BubbleTime, pet.SetBubbleTime);
            Toggle("Follow-up messages", 380, 550, () => pet.FollowUps, pet.SetFollowUps).Switch = 68;
            custom = Entry("Custom model name", "Custom model name", 408, 665, 244, 22, () => pet.MainframePickModel(custom.Box.Text));
            Key("Use", 660, 665, 76, 22, () => pet.MainframePickModel(custom.Box.Text));
            Caption("A model in Ollama, on your local server or on your key.", 408, 694, 328, 22, MainframeTheme.Faint, 34.0 / 3);
            Caption("Local server address", 408, 726, 328, 18);
            localAddress = Entry("Local server address", "http://127.0.0.1:1234", 408, 755, 244, 22, () => UseServer());
            Key("Save", 660, 755, 76, 22, UseServer);
            Section("HABITS", 380, 796);
            Key("Obsidian vault", 484, 793, 112, 20, OpenVault);
            Key("Open her memories", 600, 793, 136, 20, OpenMemory);
            Toggle("Start at login", 380, 820, () => pet.StartsAtLogin, on => pet.SetLogin(on, false));
            Toggle("Show on Discord", 380, 848, () => !pet.Saved.NoDiscord, pet.SetDiscord);
            Named("Music app", 380, 876);
            var musicApp = Picker("Music app", 564, 879, 172, () => OperatingSystem.IsLinux() ? Pet.LinuxMusicPick(pet.MusicApp) : pet.MusicApp, pick => pet.SetMusicApp(OperatingSystem.IsLinux() ? Pet.LinuxMusicApp(pick) : pick)); musicApp.Height = 22; musicApp.Options(OperatingSystem.IsLinux() ? Pet.LinuxMusicSteps : Hands.MusicSteps());
            Toggle("Remember our chats", 380, 904, () => !pet.Saved.NoMemories, pet.SetRemembering);
            var lite = Toggle("Lite mode", 380, 932, () => pet.LiteOn, pet.SetLiteSwitch);
            lite.Width = 150; lite.Switch = 68;
            Key("Lite features", 562, 935, 90, 22, OpenLiteFeatures);
            Key("Why slow?", 656, 935, 80, 22, pet.CheckWhySlow);
            var security = Key("Security: " + Security.PresetName, 408, 963, 328, 22, OpenSecurity);
            var securityNote = Caption(Security.Short, 408, 987, 328, 18, MainframeTheme.Faint, 34.0 / 3); securityNote.Align = TextAlignment.Right; securityNote.Ellipsis = true;
            readers.Add(() => { security.Text = "Security: " + Security.PresetName; securityNote.Text = Security.Short; securityNote.InvalidateVisual(); });
            Key("Privacy", 408, 1010, 328, 22, OpenPrivacy).Chevron = true;
            if (OperatingSystem.IsLinux()) Toggle("Omarchy integration", 380, 1038, () => pet.OmarchyOn, pet.SetOmarchy);
            for (int i = 0; i < Care.Names.Length; i++)
            {
                CareKind kind = (CareKind)i;
                var on = Toggle(Care.Names[i], 380, 1180 + i * 28, () => pet.CareOn(kind), value => pet.SetCare(kind, value));
                on.Width = 224; on.Switch = 68;
                int[] times = Hands.ValuesFor(Hands.CareSettings[i]);
                string[] names = new string[times.Length];
                for (int t = 0; t < times.Length; t++) names[t] = CareTimeName(kind, times[t]);
                var time = Picker(Care.Names[i] + " time", 640, 1183 + i * 28, 96, () => Math.Max(0, Array.IndexOf(times, pet.CareTime(kind))), at => pet.SetCareTime(kind, times[at]));
                time.Height = 22; time.Options(names);
            }
            Key("Edit check-in lines", 408, 1380, 328, 20, pet.OpenCare);
            Slider("Pop-ins", Pet.PopNames, 380, 1402, () => pet.PopPace, pet.SetPopPace);
            BuildMods();
            if (OperatingSystem.IsLinux()) foreach (Item item in items) if (item.Y < 50) PinHeader(item.Control);
            status.Tick += (_, _) => Program.Guard(Sync);
            pet.SettingsChanged += Sync;
            heartbeat.Tick += (_, _) => Program.Guard(Heartbeat);
            Opened += (_, _) => { Sync(); status.Start(); heartbeat.Start(); };
            Closed += (_, _) => { closed = true; status.Stop(); heartbeat.Stop(); pet.SettingsChanged -= Sync; foreach (Window sheet in sheets.ToArray()) sheet.Close(); CloseMenus(); ForgetModUpdates(); };
            Closing += (_, e) => { if (MacQuit.MinimizeMainframe(OperatingSystem.IsMacOS(), OperatingSystem.IsLinux(), finishing, e.CloseReason)) { e.Cancel = true; CloseMenus(); foreach (Window sheet in sheets.ToArray()) sheet.Close(); StopModUpdates(); WindowState = WindowState.Minimized; } };
            Sync();
        }

        private T Add<T>(T control, double x, double y, double width, double height, string name = null) where T : Control
        {
            Put(Page, control, x, y, width, height, name);
            items.Add(new Item { Control = control, X = x, Y = y, Page = building });
            if (name != null) { rows[name] = control; MainframeTips.Explain(control, name); }
            return control;
        }
        private NeonCaption Caption(string text, double x, double y, double width, double height, IBrush ink = null, double size = MainframeTheme.Size, bool bold = false, bool display = false)
        {
            return Add(new NeonCaption { Text = text, Ink = ink ?? MainframeTheme.Rose, Size = size, Bold = bold, Display = display }, x, y, width, height);
        }
        private NeonHead Section(string title, int x, int y) { return Add(new NeonHead { Text = title }, 14 + x, y - 5, 352, 24); }
        private NeonCaption Named(string text, int x, int y)
        {
            var label = Caption(text, x + 28, y + 6, 146, 16);
            MainframeTips.Explain(label, text);
            return label;
        }
        private void Heartbeat()
        {
            double swell = 1, beat = 0;
            if (WindowState != WindowState.Minimized && support.IsVisible) Pulse(beatClock.Elapsed.TotalMilliseconds, out swell, out beat);
            if (swell == support.Swell && beat == support.Beat) return;
            support.Swell = swell; support.Beat = beat; support.InvalidateVisual();
        }
        // Where Support is in its beat: two quick swells of the heart, the rim lit across both, then rest.
        internal static void Pulse(double ms, out double swell, out double beat)
        {
            double t = ms % BeatMs / BeatMs;
            swell = Between(t, new[] { 0, .04, .08, .12, .16 }, new[] { 1, 1.22, 1, 1.12, 1 });
            beat = Between(t, new[] { 0, .05, .13, .22 }, new[] { 0, 1, 1, 0.0 });
        }
        private static double Between(double t, double[] at, double[] value)
        {
            for (int i = 1; i < at.Length; i++) if (t < at[i]) return value[i - 1] + (value[i] - value[i - 1]) * (t - at[i - 1]) / (at[i] - at[i - 1]);
            return value[value.Length - 1];
        }
        private NeonButton Key(string text, double x, double y, double width, double height, Action action)
        {
            var key = Add(new NeonButton { Text = text }, x, y, width, height);
            AutomationProperties.SetName(key, text);
            MainframeTips.Explain(key, text);
            key.Click += (_, _) => { action(); Sync(); };
            return key;
        }
        private NeonEntry Entry(string name, string cue, double x, double y, double width, double height, Action enter, bool secret = false)
        {
            var entry = Add(new NeonEntry(cue, secret), x, y, width, height, name);
            entry.Box.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) { e.Handled = true; Program.Guard(() => { enter(); Sync(); }); } };
            return entry;
        }
        private NeonPicker Picker(string name, double x, double y, double width, Func<int> read, Action<int> change)
        {
            var picker = Add(new NeonPicker(), x, y, width, 28, name);
            picker.Changed += i => { if (!syncing) { change(i); Sync(); } };
            readers.Add(() => picker.Selected = read()); changes[name] = i => picker.Pick(i);
            return picker;
        }
        private NeonSlider Slider(string name, string[] labels, int x, int y, Func<int> read, Action<int> change, bool sample = false, Action released = null)
        {
            Named(name, x, y);
            var slider = Add(new NeonSlider(name, labels), x + 184, y + 3, 172, 22, name);
            slider.Changed += i => { if (!syncing) change(i); };
            if (sample) readers.Add(() => slider.IsEnabled = !pet.RetainedVoice);
            if (sample) slider.Released += () => { if (!syncing && Program.Smoke == null) pet.HearStyle(); };
            if (released != null) slider.Released += () => { if (!syncing) released(); };
            readers.Add(() => { if (!slider.Deferred || !slider.Editing) slider.Value = read(); });
            changes[name] = i => slider.Slide(i);
            return slider;
        }
        private NeonSwitch Toggle(string name, int x, int y, Func<bool> read, Action<bool> change)
        {
            var toggle = Add(new NeonSwitch { Text = name }, x + 28, y + 3, 328, 22, name);
            toggle.IsCheckedChanged += (_, _) => { if (!syncing) { change(toggle.Checked); Sync(); } };
            readers.Add(() => toggle.Checked = read()); changes[name] = i => { if (toggle.Checked != (i != 0)) toggle.Flip(); };
            return toggle;
        }
        private int LanguageIndex()
        {
            string language = pet.TheirLanguage;
            for (int i = 0; i < Brain.Languages.GetLength(0); i++) if (Brain.Languages[i, 1] == language) return i;
            return 0;
        }
        private int AnswerIndex() { return Hands.LevelOf("reply_language"); }
        private static int Nearest(int[] values, int value) { int at = 0; for (int i = 1; i < values.Length; i++) if (Math.Abs(values[i] - value) < Math.Abs(values[at] - value)) at = i; return at; }
        internal static string CareTimeName(CareKind kind, int time) { return kind == CareKind.Late ? (time % 12 == 0 ? 12 : time % 12) + (time < 12 ? " am" : " pm") : time >= 60 && time % 60 == 0 ? time / 60 + " h" : time + " min"; }
        private static int Nearest(double[] values, double value) { int at = 0; for (int i = 1; i < values.Length; i++) if (Math.Abs(values[i] - value) < Math.Abs(values[at] - value)) at = i; return at; }
        private void Read(NeonEntry entry, string text)
        {
            string last;
            text = text ?? "";
            if (!entry.Box.IsKeyboardFocusWithin && (!entries.TryGetValue(entry, out last) || last != text)) { entry.Box.Text = text; entries[entry] = text; }
        }

        internal void Sync()
        {
            if (closed || syncing) return;
            syncing = true;
            try
            {
                var choices = new List<string>(pet.MainframeModels);
                if (LocalOllama) choices.Add("Download a model...");
                models.Options(choices.ToArray());
                voicePicker.Options(pet.MainframeVoices);
                speechModels.Options(pet.MainframeSpeechModels);
                string cloudProvider = pet.MainframeCloudVoiceProvider;
                cloudPick.Options(cloudProvider == Speakers.OpenAi ? CloudProviderNamesKept : CloudProviderNames);
                foreach (Action read in readers) read();
                RemoteView remote = pet.ReadRemote();
                remoteKey.Accent = remote.On ? MainframeTheme.Cyan : MainframeTheme.Rose;
                remoteKey.Picked = remote.On && remote.Online.Count > 0;
                remoteKey.InvalidateVisual();
                if (Array.IndexOf(pet.MainframeModels, pet.Brain.Model) < 0 && pet.Brain.Model != null) models.Text = pet.Brain.Model;
                if (Array.IndexOf(pet.MainframeVoiceIds, pet.Saved.VoiceId) < 0) voicePicker.Text = "Voices";
                for (int i = 0; i < voices.Length; i++) if (voices[i] != null) { voices[i].Checked = i == pet.MainframeVoiceMode; voices[i].InvalidateVisual(); }
                brainKind.Text = pet.MainframeBrainKindLabel;
                brainPower.Accent = pet.MainframeNoAi ? MainframeTheme.Cyan : MainframeTheme.Rose;
                brainPower.Text = pet.MainframeNoAi ? "Turn on" : "Turn off";
                AutomationProperties.SetName(brainPower, pet.MainframeNoAi ? "Turn her brain back on" : "Turn her brain off");
                brainName.Text = pet.MainframeBrainName;
                brainNote.Text = pet.MainframeBrainNote;
                cloudVoice.Text = pet.MainframeFishKey != null ? "Voice, key and model..." : "Set up Fish Audio...";
                AutomationProperties.SetName(cloudVoice, cloudVoice.Text);
                cloudVoice.InvalidateVisual();
                voiceKey.Cue = pet.MainframeVoiceKey == null ? "ElevenLabs key" : "Key saved, ends " + Voice.Tail(pet.MainframeVoiceKey);
                voiceConnect.Text = pet.MainframeVoiceKey == null || !string.IsNullOrWhiteSpace(voiceKey.Box.Text) ? "Connect" : "Forget";
                string cloudPrompt = cloudProvider == Speakers.Fish ? "Connect your Fish Audio key." : cloudProvider == Speakers.OpenAi ? "Connect your OpenAI key." : "Connect your ElevenLabs key.";
                voiceNote.Text = pet.MainframeVoiceProblem ?? (pet.MainframeVoiceMode == 0 ? "Silent · text only" : pet.MainframeVoiceMode == 1 ? (pet.MainframeRetainedVoiceReady ? "Retained local voice · existing profile" : "Retained local voice isn't configured · text only") : pet.MainframeVoiceMode == 2 ? "Local voice server" : pet.MainframeVoiceMode == 4 ? pet.MainframeSystemVoiceNote : pet.MainframeVoiceName ?? cloudPrompt);
                if (nameListeningNote != null) nameListeningNote.Text = pet.NameListeningStatus;
                customVoice.Text = string.IsNullOrEmpty(pet.MainframeLocalModel) ? "Voice server" : pet.MainframeLocalModel;
                showHide.Text = pet.Away ? "Show Capri" : "Hide Capri";
                updateNote.Text = pet.MainframeUpdate;
                Read(nickname, Brain.Nickname); Read(weatherCity, pet.WeatherCity); Read(custom, pet.Brain.Model); Read(localAddress, pet.Brain.Server); Read(voiceId, pet.Saved.VoiceId);
                more.Text = paged || modded ? "Back" : "Settings"; advanced.Text = pet.Saved.AdvancedSettings ? "Simple Settings" : "Advanced Settings";
                string next = paged + "|" + modded + "|" + pet.Saved.AdvancedSettings + "|" + Pet.FrameSize(pet.Saved.MainframeSize) + "|" + pet.MainframeBrainProviderId + "|" + pet.MainframeVoiceMode + "|" + cloudProvider + "|" + (pet.MainframeVoiceKey != null) + "|" + Expanded + "|" + pet.MainframeInputSetup + "|" + pet.NvidiaBrain + "|" + pet.MainframeNoAi + "|" + pet.PointsOn;
                if (layout != next) { layout = next; ArrangePage(); }
                HearingStatus hearing = pet.HearingNow;
                bool main = !paged && !modded;
                hearingNote.Text = hearing.Text;
                AutomationProperties.SetName(hearingNote, hearing.Text);
                hearingNote.Ink = hearing.Problem ? MainframeTheme.Hot : MainframeTheme.Faint;
                hearingNote.InvalidateVisual();
                for (int i = 0; i < hearingFixes.Length; i++)
                {
                    bool shown = main && i < hearing.Actions.Length;
                    hearingFixes[i].IsVisible = shown;
                    if (!shown) continue;
                    string name = HearingStatus.Name(hearing.Actions[i]);
                    hearingFixes[i].Text = name;
                    AutomationProperties.SetName(hearingFixes[i], name);
                    TextBlock tip = ToolTip.GetTip(hearingFixes[i]) as TextBlock;
                    if (tip != null) tip.Text = hearing.Actions[i] == HearingAction.Ears ? HearingStatus.EarsTip : hearing.Actions[i] == HearingAction.Type ? HearingStatus.TypeTip : HearingStatus.TestTip;
                    hearingFixes[i].InvalidateVisual();
                }
                FillMods();
            }
            finally { syncing = false; }
        }
        private bool LocalOllama { get { return pet.MainframeTier == 0 && !pet.MainframeNoAi && pet.Brain.Server == null && Pet.EndpointIdOf(pet.Saved.BrainProvider) == null && pet.Brain.Provider == null; } }
        private bool Expanded { get { return LocalOllama && (pet.Brain.Model == null || pet.MainframePulling); } }
        internal bool SettingsShown { get { return paged; } }
        internal string SpendLine { get { return spendLine == null ? null : spendLine.Text; } }
        internal string ResourcesLine { get { return resourcesLine == null ? null : resourcesLine.Text; } }
        internal void Shut() { finishing = true; Close(); }
        internal void ShowSettings(bool on) { paged = on; if (on) modded = false; layout = null; CloseMenus(); Top(); Sync(); }
        protected override void Back()
        {
            if (modded) { ShowMods(false); Hold(modsKey); return; }
            if (!paged) { Close(); return; }
            ShowSettings(false);
            Hold(more);
        }
        protected override bool PageKey(Avalonia.Input.Key key)
        {
            if (key == Avalonia.Input.Key.S) { if (!paged) { ShowSettings(true); Land(); } return true; }
            if (key == Avalonia.Input.Key.M) { if (!modded) { ShowMods(true); Land(); } return true; }
            if (key == Avalonia.Input.Key.H) { if (modded) ShowMods(false); if (paged) ShowSettings(false); Land(); return true; }
            if (key == Avalonia.Input.Key.A && paged) { advanced.Press(); Land(); return true; }
            return false;
        }
        internal void OpenPage(string name)
        {
            name = (name ?? "main").Trim().ToLowerInvariant();
            if (name == "mods" || name == "plugins") { ShowMods(true); return; }
            if (name == "remote") { OpenRemote(); return; }
            modded = false;
            if (name == "points") { ShowSettings(false); OpenPoints(); return; }
            ShowSettings(!string.IsNullOrEmpty(name) && name != "main" && name != "brain" && name != "voice");
            if (paged && name != "settings" && !pet.Saved.AdvancedSettings) { pet.SetAdvancedSettings(true); ShowSettings(true); }
            if (name == "layers") { OpenLayers(); return; }
            if (name == "security") { OpenSecurity(); return; }
            if (name == "personality" || name == "memories") name = "brain";
            if (paged && name != "settings")
            {
                foreach (Item item in items) if (item.Control is NeonHead head && string.Equals(head.Text, name, StringComparison.OrdinalIgnoreCase) && item.Control.IsVisible) { GlideTo(new Vector(0, Math.Max(0, Canvas.GetTop(item.Control) - 12) * Zoom)); break; }
            }
        }
        private string[] HuskOptions()
        {
            string[] modes = HuskWatch.Choices(pet.HuskMode);
            if (pet.HuskMode == 0) return modes;
            string[] all = new string[modes.Length + 1];
            modes.CopyTo(all, 0);
            all[modes.Length] = pet.Saved.NoHuskVerbosity ? "Verbosity · Off" : "Verbosity · On";
            return all;
        }
        private static bool In(double y, int[][] bands) { foreach (int[] band in bands) if (y >= band[0] && y < band[1]) return true; return false; }
        private static double Lift(double y, int[][] missing, int[][] folded, bool simple)
        {
            double gone = 0;
            for (int at = 0; at < y; at++) if (In(at, missing) || simple && In(at, folded)) gone++;
            return y - gone;
        }
        private void ArrangePage()
        {
            bool simple = !pet.Saved.AdvancedSettings;
            bool inputSetup = pet.MainframeInputSetup;
            int voice = pet.MainframeVoiceMode;
            string cloudProvider = pet.MainframeCloudVoiceProvider;
            bool elevenLabs = voice == 3 && cloudProvider == Speakers.ElevenLabs;
            double shift = Expanded ? 102 : 0;
            double fold = voice == 0 ? 72 : elevenLabs && pet.MainframeVoiceKey != null ? 0 : 36;
            double bottom = 0;
            foreach (Item item in items)
            {
                Control control = item.Control;
                double x = item.X, y = item.Y;
                bool show = item.Page == -1 || item.Page == (paged ? 1 : modded ? 2 : 0);
                if (item.Page == -1 && (control == minimize || control == close)) x += paged ? 380 : 0;
                // Settings' own Advanced Settings key takes Mods' place by Back, so Mods waits off that page, as on Windows.
                if (control == modsKey) show &= !paged;
                if (item.Page == 1 && control != advanced)
                {
                    bool right = x >= 380;
                    double anchor = y + (control is NeonHead ? 5 : 0);
                    int[][] folded = right ? (OperatingSystem.IsLinux() ? FoldedRightLinux : FoldedRight) : FoldedLeft;
                    if (!right && HearsHere) folded = With(folded, EarsBand);
                    if (simple && In(anchor, folded)) show = false;
                    int[][] missing = right ? (OperatingSystem.IsLinux() ? MissingRightLinux : MissingRight) : MissingLeft;
                    if (!right && inputSetup) missing = new[] { new[] { 428, 648 }, new[] { 672, 700 }, new[] { 756, 784 }, new[] { 910, 940 }, new[] { 1040, 1121 }, new[] { 1150, 1314 }, new[] { 1342, 1728 } };
                    if (!right && !inputSetup && anchor >= 854 && anchor < 910) show = false;
                    // Her ears rows sit at the top of the left gap, so on Mac and Linux the gap starts below them.
                    if (!right && HearsHere) missing = Array.ConvertAll(missing, band => band[0] == EarsBand[0] ? new[] { ChimeBand[1], band[1] } : band);
                    y = Lift(anchor, missing, folded, simple) - (control is NeonHead ? 5 : 0);
                    if (!right && anchor >= 110 && control != answers && control != answersLabel) y += 28;
                    if (right && !simple && anchor >= 466 && control != huskMode && control != huskLabel && control != thinkingLevel && control != thinkingLabel && control != thinkingExtra && control != extraLabel) y += control == stayRow ? 84 : pet.NvidiaBrain ? 112 : 84;
                }
                if (item.Page == 0)
                {
                    if (control == setup || item.Y == 248) show &= Expanded;
                    if (item.Y == 138 || item.Y == 160 || item.Y == 182) show &= Expanded;
                    if (control == models) show &= !Expanded && !pet.MainframeNoAi;
                    if (control == refresh) { show &= !pet.MainframeNoAi; y = Expanded ? 212 : 136; }
                    bool below = control is NeonHead head && head.Text != "BRAIN" || item.Y >= 499 || Array.IndexOf(voices, control) >= 0 || item.Y == 257 || item.Y == 281 || item.Y == 310 || item.Y == 346;
                    if (below)
                    {
                        y += shift;
                        if (item.Y >= 256 && control != voices[4]) y += 24;
                        if (!OperatingSystem.IsLinux() && item.Y >= 256) y -= 24;
                        if (item.Y >= 499) y -= 117 + fold;
                        // A section control starts five pixels above its authored band.
                        // Move CAPRI's heading with its rows past the hearing line and the name controls.
                        if ((OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()) && control != nameListeningNote && control != nameToggle && control != rapidToggle &&
                            control != hearingNote && control != hearingFixes[0] && control != hearingFixes[1] &&
                            (item.Y >= 539 || control is NeonHead band && band.Text == "CAPRI")) y += 154;
                    }
                    if (item.Y == 310)
                    {
                        if (control == cloudPick) show &= voice == 3;
                        else if (control == cloudVoice) show &= voice == 3 && cloudProvider == Speakers.Fish;
                        else show &= elevenLabs;
                    }
                    if (item.Y == 346)
                    {
                        if (control == customVoice) { show &= voice == 2; y -= 36; }
                        else show &= elevenLabs && pet.MainframeVoiceKey != null;
                    }
                }
                if (item.When != null) show &= item.When();
                control.IsVisible = show;
                Canvas.SetLeft(control, x); Canvas.SetTop(control, y);
                if (show) bottom = Math.Max(bottom, y + control.Height);
            }
            Fit(paged ? 760 : 380, bottom + 28, Pet.FrameSize(pet.Saved.MainframeSize) == 0 ? 1 : pet.Saved.MainframeSize / 100.0);
        }
        private void CloseMenus() { voicePicker?.CloseMenu(); foreach (Item item in items) if (item.Control is NeonPicker picker) picker.CloseMenu(); CloseSearch(); }
        private void ConnectVoice()
        {
            string key = (voiceKey.Box.Text ?? "").Trim(); voiceKey.Box.Text = "";
            if (key.Length == 0) { if (pet.MainframeVoiceKey != null) pet.MainframeForgetVoice(); }
            else pet.SaveVoiceKey(key);
        }
        private void UseServer() { if (string.IsNullOrWhiteSpace(localAddress.Box.Text)) pet.LeaveServer(); else pet.UseServer(localAddress.Box.Text); }
        internal void Change(string name, int value) { changes[name](value); Sync(); }
        internal string BrainKindLabel { get { return brainKind.Text; } }
        internal void PickVoiceTier(int tier) { voices[tier].Press(); Sync(); }
        internal bool VoiceChecked(int tier) { return voices[tier] != null && voices[tier].Checked; }
        internal string VoiceNote { get { return voiceNote.Text; } }
        internal void Press(string text) { foreach (Item item in items) if (item.Control is NeonButton button && button.Text == text && button.IsVisible) { button.Press(); return; } throw new Exception("No Mainframe button: " + text); }
        internal NeonButton Button(string text) { foreach (Item item in items) if (item.Control is NeonButton button && button.Text == text && button.IsVisible) return button; return null; }
        internal Control Row(string name) { return rows[name]; }
        internal int Count(string text) { int found = 0; foreach (Item item in items) if (item.Control is NeonButton button && button.Text == text && button.IsVisible) found++; return found; }
        internal string VoiceNoteText { get { return voiceNote.Text; } }
        internal NeonCaption VersionLabel { get { return build; } }
        internal string Value(string name)
        {
            Control row = rows[name];
            if (row is NeonSlider slider) return slider.Shown;
            if (row is NeonSwitch toggle) return toggle.Checked ? "On" : "Off";
            if (row is NeonButton key) return key.Text;
            return (row as NeonEntry)?.Box.Text;
        }
        internal static string[] ChimeSetNames()
        {
            string[] names = new string[Chimes.Picked.Length];
            for (int i = 0; i < names.Length; i++) names[i] = Chimes.Titles[Chimes.Picked[i]];
            return names;
        }
        internal string ChimesStatus
        {
            get
            {
                List<string> each = new List<string>();
                if (chimeSent.Checked) each.Add("sent");
                if (chimeHeard.Checked) each.Add("heard");
                if (chimeListening.Checked) each.Add("listening");
                bool enabled = chimeVolume.IsEnabled && chimeSet.IsEnabled;
                return (chimeSent.Checked || chimeHeard.Checked || chimeListening.Checked ? "on" : "off") + " | " + chimeVolume.Shown + " | " + string.Join(" ", each.ToArray()) + " | " + (enabled ? "enabled" : "disabled");
            }
        }
        internal Control HearingRow { get { return hearingNote; } }
        internal string HearingText { get { return hearingNote.Text; } }
        internal bool HearingWarning { get { return hearingNote.Ink == MainframeTheme.Hot; } }
        internal string HearingButtons
        {
            get
            {
                var names = new List<string>();
                foreach (NeonButton fix in hearingFixes) if (fix.IsVisible) names.Add(fix.Text);
                return string.Join(" | ", names);
            }
        }
        internal void PressHearing(int index) { hearingFixes[index].Press(); }
        internal bool HearingActionsFit
        {
            get
            {
                if (string.IsNullOrEmpty(AutomationProperties.GetName(hearingNote))) return false;
                HearingStatus status = pet.HearingNow;
                for (int i = 0; i < hearingFixes.Length; i++)
                {
                    bool shown = i < status.Actions.Length;
                    if (hearingFixes[i].IsVisible != shown) return false;
                    if (!shown) continue;
                    if (string.IsNullOrEmpty(AutomationProperties.GetName(hearingFixes[i])) || hearingFixes[i].Text != HearingStatus.Name(status.Actions[i]) || hearingFixes[i].TextFits() != null) return false;
                }
                if (status.Actions.Length > 0 && Box(hearingNote).Bottom > Box(hearingFixes[0]).Top) return false;
                if (status.Actions.Length < 2) return true;
                Rect both = Box(hearingFixes[0]).Intersect(Box(hearingFixes[1]));
                return !(both.Width > 0.5 && both.Height > 0.5);
            }
        }
        internal string Outside()
        {
            var page = new Rect(0, 0, Page.Width, Page.Height);
            foreach (Item item in items) if (item.Control.IsVisible && !page.Contains(new Rect(Canvas.GetLeft(item.Control), Canvas.GetTop(item.Control), item.Control.Width, item.Control.Height))) return NameOf(item.Control);
            return null;
        }
        private static string NameOf(Control control) { return AutomationProperties.GetName(control) ?? (control as NeonCaption)?.Text ?? (control as NeonHead)?.Text ?? control.GetType().Name; }
        private static Rect Box(Control control)
        {
            double x = Canvas.GetLeft(control), y = Canvas.GetTop(control);
            if (control is NeonHead head) return new Rect(x + 14, y + 5, MainframeTheme.Words(head.Text, 40.0 / 3, true).Width, 19);
            return new Rect(x, y, control.Width, control.Height);
        }
        internal string Overlap()
        {
            for (int i = 0; i < items.Count; i++)
            {
                Control a = items[i].Control; if (!a.IsVisible) continue;
                for (int j = i + 1; j < items.Count; j++)
                {
                    Control b = items[j].Control; if (!b.IsVisible) continue;
                    Rect both = Box(a).Intersect(Box(b));
                    if (both.Width > 0.5 && both.Height > 0.5) return NameOf(a) + " / " + NameOf(b);
                }
            }
            return null;
        }
        internal string TextFits()
        {
            foreach (Item item in items)
            {
                Control control = item.Control; if (!control.IsVisible) continue;
                string wrong = control is NeonCaption caption ? caption.TextFits() : control is NeonSwitch toggle ? toggle.TextFits() : control is NeonSlider slider ? slider.TextFits() : control is NeonButton button ? button.TextFits() : control is NeonEntry entry ? entry.TextFits() : null;
                if (wrong != null) return NameOf(control) + ": " + wrong;
            }
            return null;
        }
        private void ShowSheet(MainframeWindow sheet)
        {
            sheets.Add(sheet); sheet.Closed += (_, _) => sheets.Remove(sheet); sheet.Show(this);
        }
        internal LiteSheet LiteFeatures { get; private set; }
        internal void OpenLiteFeatures()
        {
            if (LiteFeatures != null) { LiteFeatures.WindowState = WindowState.Normal; LiteFeatures.Activate(); return; }
            LiteFeatures = new LiteSheet(pet);
            LiteFeatures.Closed += delegate { LiteFeatures = null; };
            ShowSheet(LiteFeatures);
        }

        private PrivacySheet privacy;
        private void OpenPrivacy()
        {
            if (privacy != null) { privacy.WindowState = WindowState.Normal; privacy.Activate(); return; }
            privacy = new PrivacySheet(pet);
            privacy.Closed += delegate { privacy = null; };
            ShowSheet(privacy);
        }
        internal MainframeSheet BrainSheetWindow { get; private set; }
        internal MainframeSheet FishVoiceSheetWindow { get; private set; }
        internal void OpenServer() { ShowSheet(new MainframeSheet(pet, "CUSTOM LOCAL", "server")); }
        internal void OpenFishVoice()
        {
            if (FishVoiceSheetWindow == null)
            {
                var sheet = new MainframeSheet(pet, "Fish Audio", "fishvoice", "FISH AUDIO");
                FishVoiceSheetWindow = sheet;
                sheet.Closed += delegate { FishVoiceSheetWindow = null; };
                ShowSheet(sheet);
            }
            else { FishVoiceSheetWindow.WindowState = WindowState.Normal; FishVoiceSheetWindow.Activate(); }
        }
        internal void OpenBrain()
        {
            if (BrainSheetWindow == null)
            {
                var sheet = new MainframeSheet(pet, "Change her brain", "brain", "CHANGE HER BRAIN");
                BrainSheetWindow = sheet;
                sheet.Closed += delegate { BrainSheetWindow = null; };
                ShowSheet(sheet);
            }
            else { BrainSheetWindow.WindowState = WindowState.Normal; BrainSheetWindow.Activate(); }
        }
        internal void OpenThinkingExtra() { ShowSheet(new MainframeSheet(pet, "EXTRA REQUEST JSON", "thinking")); }
        internal void OpenLayers() { ShowSheet(new MainframeSheet(pet, "VOICE LAYERS", "layers")); }
        internal void OpenSecurity() { ShowSheet(new MainframeSheet(pet, "SECURITY", "security")); }
        internal MemorySheet Memory { get; private set; }
        internal void OpenMemory()
        {
            if (Memory == null)
            {
                MemorySheet sheet = new MemorySheet(pet);
                Memory = sheet;
                sheet.Closed += delegate { Memory = null; };
                ShowSheet(sheet);
            }
            else { Memory.WindowState = WindowState.Normal; Memory.Activate(); }
        }
        internal void OpenVault() { ShowSheet(new MainframeSheet(pet, "MEMORY VAULT", "vault")); }
        internal void OpenResources() { ShowSheet(new ResourcesSheet(pet)); }
        internal void OpenSpend() { ShowSheet(new MainframeSheet(pet, "spend", "spend", "SPEND >")); }
        internal void OpenUninstall() { ShowSheet(new MainframeSheet(pet, "UNINSTALL CAPRI", "uninstall")); }
        internal void OpenRemote()
        {
            if (Remote == null)
            {
                RemoteSheet sheet = new RemoteSheet(pet.ReadRemote, pet.SetRemote, pet.NewRemoteCode, pet.CloseRemoteCode, pet.AllowRemote, pet.DenyRemote, pet.RevokeRemote, pet.RemoveRemotePhones, pet.SetRemoteHost, Zoom);
                Remote = sheet;
                sheet.Closed += delegate { Remote = null; };
                ShowSheet(sheet);
            }
            else { Remote.WindowState = WindowState.Normal; Remote.Activate(); }
        }
    }
}
