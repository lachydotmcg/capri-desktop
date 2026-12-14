using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Threading;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed partial class GlassQuick : Window
    {
        internal const int Styles = 0x08000000 | 0x00000080 | 0x00000008;
        internal static Pet Bound;
        internal static readonly GlassQuickPrefs Prefs = new GlassQuickPrefs();
        internal static Func<string> Game = delegate { return Hands.GameOpen == null ? null : Hands.GameOpen(); };
        internal static Func<HoldKey, string> Want = HoldKeys.Want;
        internal static string KeyProblem { get; private set; }
        private static GlassQuick shared;
        private static DispatcherTimer watch;
        private static bool gameOpen, keyed, asking;
        private static readonly int[] SteerVks = { 0x1B, 0x26, 0x28, 0x0D, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x61, 0x62, 0x63, 0x64, 0x65, 0x66, 0x67 };
        private static readonly long[][] SteerKeys = { new long[] { 0, 0xff1b }, new long[] { 0, 0xff52 }, new long[] { 0, 0xff54 }, new long[] { 0, 0xff0d }, new long[] { 0, 0x31 }, new long[] { 0, 0x32 }, new long[] { 0, 0x33 }, new long[] { 0, 0x34 }, new long[] { 0, 0x35 }, new long[] { 0, 0x36 }, new long[] { 0, 0x37 }, new long[] { 0, 0xffb1 }, new long[] { 0, 0xffb2 }, new long[] { 0, 0xffb3 }, new long[] { 0, 0xffb4 }, new long[] { 0, 0xffb5 }, new long[] { 0, 0xffb6 }, new long[] { 0, 0xffb7 } };

        private readonly GlassQuickView view;
        private readonly QuickSurface surface;
        private readonly DispatcherTimer inputTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        private GlassQuickState presented = GlassQuickState.Closed;
        private int mouseDown = -1, frontTicks;
        private string front;
        private float zoom = 1;
        private bool through, steering;

        internal GlassQuickView View { get { return view; } }
        internal bool Through { get { return through; } }
        internal bool Steering { get { return steering; } }
        internal static GlassQuick Shared { get { return shared; } }

        private GlassQuick()
        {
            view = new GlassQuickView { Prefs = Prefs, ExternalClock = true, PollPhysicalKeys = false };
            view.Held = delegate { return HoldKeys.Quick.Held; };
            view.Dismissed = delegate { DismissPresentation(); presented = GlassQuickState.Closing; };
            view.Changed = delegate { Dispatcher.UIThread.Post(delegate { if (surface != null) surface.Paint(); }); };
            Title = "Capri quick tools";
            SystemDecorations = SystemDecorations.None;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            Topmost = true;
            ShowActivated = false;
            ShowInTaskbar = false;
            CanResize = false;
            surface = new QuickSurface(this);
            Content = surface;
            surface.PointerPressed += Pressed;
            surface.PointerReleased += Released;
            surface.PointerWheelChanged += delegate(object sender, PointerWheelEventArgs e) { if (view.State == GlassQuickState.Open && e.Delta.Y != 0) { view.Scroll(e.Delta.Y > 0 ? -1 : 1); e.Handled = true; } };
            KeyDown += delegate(object sender, KeyEventArgs e) { int vk = VkOf(e.Key); if (vk != 0 && view.State == GlassQuickState.Open && view.Wants(vk)) { view.Press(vk); e.Handled = true; } };
            inputTimer.Tick += delegate { Program.Guard(TickInput); };
        }

        internal static int VkOf(Key key)
        {
            if (key == Key.Escape) return 0x1B;
            if (key == Key.Up) return 0x26;
            if (key == Key.Down) return 0x28;
            if (key == Key.Enter) return 0x0D;
            if (key >= Key.D1 && key <= Key.D7) return 0x31 + (key - Key.D1);
            if (key >= Key.NumPad1 && key <= Key.NumPad7) return 0x61 + (key - Key.NumPad1);
            return 0;
        }

        private System.Drawing.PointF At(PointerEventArgs e)
        {
            Point p = e.GetPosition(surface);
            return new System.Drawing.PointF((float)(p.X / zoom), (float)(p.Y / zoom));
        }

        private void Pressed(object sender, PointerPressedEventArgs e)
        {
            if (view.State != GlassQuickState.Open) return;
            PointerPointProperties button = e.GetCurrentPoint(surface).Properties;
            if (button.IsRightButtonPressed) { mouseDown = -1; view.Close(GlassClock.Now); e.Handled = true; return; }
            if (!button.IsLeftButtonPressed) return;
            mouseDown = view.HitSlot(At(e));
            e.Handled = true;
        }

        private void Released(object sender, PointerReleasedEventArgs e)
        {
            if (view.State != GlassQuickState.Open || e.InitialPressMouseButton != MouseButton.Left) return;
            int slot = view.HitSlot(At(e)), down = mouseDown;
            mouseDown = -1;
            if (slot >= 0 && down == slot) view.Click(slot, GlassClock.Now);
            else if (slot < 0 && down < 0) view.Close(GlassClock.Now);
            e.Handled = true;
        }

        internal void ClickScene(System.Drawing.PointF at)
        {
            if (view.State != GlassQuickState.Open) return;
            int slot = view.HitSlot(at);
            if (slot >= 0) view.Click(slot, GlassClock.Now);
            else view.Close(GlassClock.Now);
        }

        private void TickInput()
        {
            if (view.State != GlassQuickState.Closed && Bound != null && ++frontTicks % 15 == 0)
            {
                ExplorePage now = Bound.QuickFront();
                if (front != null && now != null && now.Address != front && !Bound.QuickOwnFront()) { Cancel(); return; }
            }
            view.Update(GlassClock.Now);
            SyncPresentation();
        }

        private void SyncPresentation()
        {
            GlassQuickState state = view.State;
            if (state == GlassQuickState.Closed || state == GlassQuickState.Closing)
            {
                DismissPresentation();
                presented = state;
                if (state == GlassQuickState.Closed) inputTimer.Stop();
                return;
            }
            if (state != presented)
            {
                Pass(state != GlassQuickState.Open);
                Steer(state == GlassQuickState.Open);
                presented = state;
            }
            if (!IsVisible) Show();
            surface.Paint();
        }

        private void Pass(bool on)
        {
            if (!X11Through.Ready) return;
            try { X11Through.Through(this, on); through = on; }
            catch (InvalidOperationException) { }
        }

        private void Steer(bool on)
        {
            if (on && !steering)
            {
                HoldKeys.Steered = delegate(int index) { if (index >= 0 && index < SteerVks.Length && view.State == GlassQuickState.Open) view.Press(SteerVks[index]); };
                steering = Program.Smoke != null || HoldKeys.TakeSteering(SteerKeys) > 0;
            }
            else if (!on && steering)
            {
                if (Program.Smoke == null) HoldKeys.LetGoSteering();
                steering = false;
            }
        }

        private void Appear(Action start)
        {
            ExplorePage page = Bound == null ? null : Bound.QuickFront();
            front = page == null ? null : page.Address;
            frontTicks = 0;
            PixelRect bounds = page == null ? new PixelRect(0, 0, 1, 1) : new PixelRect(page.X, page.Y, Math.Max(1, page.Width), Math.Max(1, page.Height));
            Screen screen = Screens.ScreenFromBounds(bounds) ?? Screens.Primary;
            PixelRect area = screen == null ? new PixelRect(0, 0, 1920, 1080) : screen.Bounds;
            double dpi = screen == null ? 1 : screen.Scaling;
            float wide = (float)(area.Width / dpi), high = (float)(area.Height / dpi);
            zoom = Math.Min(1f, Math.Min(wide / GlassQuickView.Wide, high / GlassQuickView.High));
            view.Fit(wide / zoom, high / zoom);
            presented = GlassQuickState.Closed;
            mouseDown = -1;
            Position = area.Position;
            Width = wide;
            Height = high;
            start();
            SyncPresentation();
            if (view.State == GlassQuickState.Closed) return;
            Position = area.Position;
            inputTimer.Start();
        }

        internal void OpenTools() { Appear(delegate { view.Open(GlassClock.Now); }); }

        internal void ShowHint()
        {
            if (view.State == GlassQuickState.Open) return;
            Appear(delegate { view.ShowEdge(GlassClock.Now); });
        }

        private void DismissPresentation()
        {
            mouseDown = -1;
            Steer(false);
            if (IsVisible) Hide();
        }

        internal void Cancel()
        {
            view.Abort();
            SyncPresentation();
        }

        internal static void Start(Pet capri)
        {
            Bound = capri;
            if (capri != null) Prefs.Load(capri.QuickFolder);
            HoldKeys.Quick.Pressed = Pressed;
            Refresh();
        }

        internal static void Refresh()
        {
            Rekey();
            bool wanted = Bound != null && Prefs.Games;
            if (!wanted)
            {
                if (watch != null) watch.Stop();
                Unkey();
                gameOpen = false;
                if (shared != null) shared.Cancel();
                return;
            }
            if (watch == null)
            {
                watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                watch.Tick += delegate { Program.Guard(Watch); };
            }
            watch.Start();
            Watch();
        }

        private static void Rekey()
        {
            int vk = Prefs.Vk;
            uint mods = ((Prefs.Mods & 1) != 0 ? HoldKey.Alt : 0) | ((Prefs.Mods & 2) != 0 ? HoldKey.Control : 0);
            string preferred = ((Prefs.Mods & 2) != 0 ? "CTRL+" : "") + ((Prefs.Mods & 1) != 0 ? "ALT+" : "") + char.ToLowerInvariant((char)vk);
            if (HoldKeys.Quick.Keysym == vk + 0x20 && HoldKeys.Quick.Mods == mods) return;
            KeyProblem = HoldKeys.Rebind(HoldKeys.Quick, vk + 0x20, mods, Prefs.KeyName, preferred);
        }

        private static void Unkey()
        {
            if (!keyed) return;
            keyed = false;
            if (HoldKeys.Route == HoldKeys.X11) HoldKeys.Drop(HoldKeys.Quick);
        }

        internal static void Watch()
        {
            bool open;
            try { open = Game() != null; }
            catch (Exception) { open = false; }
            bool wasOpen = gameOpen;
            gameOpen = open;
            if (!open)
            {
                Unkey();
                if (shared != null && shared.view.State != GlassQuickState.Closed) shared.Cancel();
                return;
            }
            if (!keyed && !asking)
            {
                asking = true;
                Func<HoldKey, string> want = Want;
                System.Threading.Tasks.Task.Run(delegate { return want(HoldKeys.Quick); }).ContinueWith(done => Dispatcher.UIThread.Post(delegate
                {
                    asking = false;
                    KeyProblem = done.IsCompletedSuccessfully ? done.Result : "Your desktop's shortcut portal didn't answer.";
                    keyed = KeyProblem == null;
                    if (keyed && !gameOpen) Unkey();
                }));
            }
            if (!wasOpen) GameStarted();
        }

        internal static void Stop()
        {
            if (watch != null) { watch.Stop(); watch = null; }
            Unkey();
            gameOpen = false;
            if (shared != null) { shared.Cancel(); shared.Close(); shared = null; }
        }

        internal static void GameStarted()
        {
            if (Bound == null || !Prefs.Games || Prefs.EdgeShown) return;
            Prefs.EdgeShown = true;
            Prefs.Save();
            Window().ShowHint();
        }

        private static GlassQuick Window()
        {
            if (shared == null) shared = new GlassQuick();
            return shared;
        }

        internal static void Pressed()
        {
            if (shared != null && shared.view.State == GlassQuickState.Open)
            {
                shared.Cancel();
                return;
            }
            if (Bound == null || !Prefs.Games || !gameOpen) return;
            Window().OpenTools();
        }

        private sealed class QuickSurface : Control
        {
            private readonly GlassQuick host;
            private SKPicture picture;

            internal QuickSurface(GlassQuick host) { this.host = host; ClipToBounds = false; }

            internal void Paint()
            {
                TopLevel top = TopLevel.GetTopLevel(this);
                float device = (float)(top == null ? 1 : top.RenderScaling);
                System.Drawing.SizeF size = host.view.Size;
                using (SKPictureRecorder recorder = new SKPictureRecorder())
                {
                    SKCanvas canvas = recorder.BeginRecording(new SKRect(0, 0, size.Width * host.zoom, size.Height * host.zoom));
                    using (GlassSkia g = new GlassSkia(canvas, size.Width, size.Height, host.zoom, device))
                    {
                        try { host.view.Draw(g, GlassClock.Now); }
                        catch (Exception error) { Brain.Log("quick", -1, error.GetType().Name + ": " + error.Message); }
                    }
                    picture = recorder.EndRecording();
                }
                InvalidateVisual();
            }

            public override void Render(DrawingContext context)
            {
                SKPicture shown = picture;
                if (shown == null) return;
                context.Custom(new QuickDraw(shown, new Rect(Bounds.Size)));
            }

            private sealed class QuickDraw : ICustomDrawOperation
            {
                private readonly SKPicture picture;
                internal QuickDraw(SKPicture picture, Rect bounds) { this.picture = picture; Bounds = bounds; }
                public Rect Bounds { get; }
                public void Dispose() { }
                public bool Equals(ICustomDrawOperation other) { return false; }
                public bool HitTest(Point p) { return true; }
                public void Render(ImmediateDrawingContext context)
                {
                    ISkiaSharpApiLeaseFeature lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
                    if (lease == null) return;
                    using (ISkiaSharpApiLease l = lease.Lease()) l.SkCanvas.DrawPicture(picture);
                }
            }
        }

        private static void Pump(Func<bool> done, int ms)
        {
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            while (!done() && clock.ElapsedMilliseconds < ms) { Dispatcher.UIThread.RunJobs(); System.Threading.Thread.Sleep(10); }
        }

        internal static void LinuxChecks(Pet pet, List<string> checks)
        {
            int[] runs = new int[7];
            Func<string> gameWas = Game;
            Func<HoldKey, string> wantWas = Want;
            Pet boundWas = Bound;
            List<string> wanted = new List<string>();
            bool gamesWas = Prefs.Games, edgeWas = Prefs.EdgeShown;
            try
            {
                Bound = pet;
                Prefs.Games = true;
                Prefs.EdgeShown = true;
                Game = delegate { return "Terraria"; };
                Want = delegate(HoldKey key) { wanted.Add(key.Id); return null; };
                HoldKeys.Quick.Pressed = Pressed;
                Watch();
                Pump(() => keyed, 3000);
                if (!gameOpen || !keyed || wanted.Count != 1 || wanted[0] != "quick") throw new Exception("Her quick tools key didn't come on with a game.");
                GlassQuickTool[] tools = new GlassQuickTool[7];
                for (int i = 0; i < tools.Length; i++) { int at = i; tools[i] = new GlassQuickTool { Id = "t" + i, Name = "T" + i, Icon = "clips", Hue = GlassHue.Cyan, What = "x", Run = delegate { runs[at]++; return null; } }; }
                GlassQuick window = Window();
                window.view.Tools = tools;
                HoldKeys.PretendPortal("/quick/session");
                HoldKeys.Quick.Wanted = true;
                HoldKeys.Heard("Activated", "/quick/session\nquick");
                Pump(() => window.view.State == GlassQuickState.Open && window.IsVisible, 3000);
                if (window.view.State != GlassQuickState.Open || !window.IsVisible || !HoldKeys.Quick.Held || window.Through || !window.Steering) throw new Exception("Holding her quick tools key through the portal didn't open them over the game: " + window.view.State);
                window.view.Scroll(1);
                window.TickInput();
                if (window.view.Sel != 1) throw new Exception("The wheel didn't move along her quick tools.");
                HoldKeys.Steered(Array.IndexOf(SteerVks, 0x33));
                window.TickInput();
                Pump(() => runs[2] == 1, 2000);
                if (runs[2] != 1 || window.view.State == GlassQuickState.Open) throw new Exception("Key 3 didn't use her third quick tool.");
                Pump(() => window.view.State == GlassQuickState.Toast, 3000);
                if (window.view.State != GlassQuickState.Toast || X11Through.Ready && !window.Through || window.Steering) throw new Exception("Her quick tools toast didn't let clicks through: " + window.view.State);
                window.Cancel();
                HoldKeys.Heard("Deactivated", "/quick/session\nquick");
                HoldKeys.Heard("Activated", "/quick/session\nquick");
                Pump(() => window.view.State == GlassQuickState.Open, 3000);
                window.ClickScene(new System.Drawing.PointF(5, 5));
                window.TickInput();
                if (window.view.State == GlassQuickState.Open || runs[0] + runs[1] + runs[3] != 0) throw new Exception("A click away from her quick tools didn't just close them.");
                window.Cancel();
                HoldKeys.Heard("Deactivated", "/quick/session\nquick");
                if (GlassSettings.QuickRows == null || GlassSettings.QuickRows().Count != 10) throw new Exception("Her Linux Glass Settings didn't get the quick tools rows.");
                Game = delegate { return null; };
                Watch();
                if (gameOpen) throw new Exception("Her quick tools stayed on after the game closed.");
            }
            finally
            {
                if (shared != null) shared.Cancel();
                Game = gameWas;
                Want = wantWas;
                Bound = boundWas;
                Prefs.Games = gamesWas;
                Prefs.EdgeShown = edgeWas;
                HoldKeys.Stop();
                gameOpen = keyed = asking = false;
            }
            checks.Add("PASS quick tools on Linux: a game turns her key on and off, the portal's press opens them over the game, the wheel and number keys pick, a tool runs and its toast lets clicks through, a click away just closes, and Glass Settings has its rows");
        }
    }
}
