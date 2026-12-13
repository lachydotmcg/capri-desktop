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

namespace CapriDesktop.Gdi
{
    internal enum FormWindowState { Normal, Minimized, Maximized }
    internal enum MouseButtons { None, Left, Right, Middle }
    internal enum CloseReason { None, UserClosing, ApplicationExitCall }

    internal sealed class MouseEventArgs : EventArgs
    {
        internal readonly MouseButtons Button;
        internal readonly System.Drawing.Point Location;
        internal readonly int Delta;
        internal MouseEventArgs(MouseButtons button, System.Drawing.Point location, int delta) { Button = button; Location = location; Delta = delta; }
        internal int X { get { return Location.X; } }
        internal int Y { get { return Location.Y; } }
    }

    internal sealed class KeyPressEventArgs : EventArgs
    {
        internal readonly char KeyChar;
        internal bool Handled;
        internal KeyPressEventArgs(char key) { KeyChar = key; }
    }

    internal sealed class PaintEventArgs : EventArgs
    {
        internal readonly Graphics Graphics;
        internal PaintEventArgs(Graphics graphics) { Graphics = graphics; }
    }

    internal sealed class FormClosingEventArgs : EventArgs
    {
        internal readonly CloseReason CloseReason;
        internal bool Cancel;
        internal FormClosingEventArgs(CloseReason reason) { CloseReason = reason; }
    }

    internal sealed class FormClosedEventArgs : EventArgs { }
}

namespace CapriDesktop
{
    using Gdi;

    internal sealed class HerTicker : IDisposable
    {
        private readonly DispatcherTimer timer = new DispatcherTimer();
        internal event EventHandler Tick;
        internal HerTicker() { timer.Tick += delegate { EventHandler tick = Tick; if (tick != null) tick(this, EventArgs.Empty); }; }
        internal int Interval { get { return (int)timer.Interval.TotalMilliseconds; } set { timer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, value)); } }
        internal bool Enabled { get { return timer.IsEnabled; } set { timer.IsEnabled = value; } }
        internal void Start() { timer.Start(); }
        internal void Stop() { timer.Stop(); }
        public void Dispose() { timer.Stop(); }
    }

    internal sealed class HerRecorder : IDisposable
    {
        internal static HerRecorder Begin(Func<Bitmap> grab) { return null; }
        internal void Stop() { }
        internal string Save(string folder, string task) { return null; }
        public void Dispose() { }
    }

    internal sealed partial class HerComputerWindow : IDisposable
    {
        internal sealed class CapricordView
        {
            internal sealed class Person
            {
                internal Uri Avatar;
                internal bool Bot, Muted;
                internal string Id, Name;
            }
            internal Uri BotAvatar;
            internal bool InVoice, Joining, Leaving, Running, Saved, NameOnly, Problem;
            internal string Session, ChannelName, ServerName, Status;
            internal int ParticipantCount;
            internal DateTime JoinedAt;
            internal Person[] Participants = new Person[0];
            internal string[] Speakers = new string[0];
        }

        private readonly HerComputerHost host;
        private bool disposed, handle;

        internal bool Visible { get { return host != null && host.IsVisible; } }
        internal bool IsDisposed { get { return disposed; } }
        internal bool IsHandleCreated { get { return handle && !disposed; } }
        internal System.Drawing.Size ClientSize { get { return host == null ? System.Drawing.Size.Empty : new System.Drawing.Size((int)host.ClientSize.Width, (int)host.ClientSize.Height); } }
        internal Avalonia.Controls.Window Shown { get { return host; } }

        internal volatile bool Minimized;

        internal FormWindowState WindowState
        {
            get
            {
                if (host == null) return FormWindowState.Normal;
                if (Dispatcher.UIThread.CheckAccess()) Minimized = host.WindowState == Avalonia.Controls.WindowState.Minimized;
                return Minimized ? FormWindowState.Minimized : FormWindowState.Normal;
            }
            set
            {
                if (host == null) return;
                Minimized = value == FormWindowState.Minimized;
                host.WindowState = Minimized ? Avalonia.Controls.WindowState.Minimized : Avalonia.Controls.WindowState.Normal;
            }
        }

        internal void Invalidate() { if (host != null && !disposed) host.Redraw(); }
        internal void Focus() { if (host != null) host.Focus(); }
        internal void Activate() { if (host != null && !disposed) host.Activate(); }
        internal void Hide() { if (host != null) host.Hide(); }

        internal void Show()
        {
            if (host == null || disposed) return;
            handle = true;
            bool first = !host.WasOpened;
            host.ShowActivated = !ShowWithoutActivation;
            host.Show();
            if (first) OnShown(EventArgs.Empty);
            OnVisibleChanged(EventArgs.Empty);
        }

        internal void Close()
        {
            if (host == null || disposed) return;
            if (host.WasOpened) host.Close();
            else HostClosed();
        }
        internal bool InvokeRequired { get { return !Dispatcher.UIThread.CheckAccess(); } }
        internal void BeginInvoke(Action act) { if (disposed) throw new InvalidOperationException("Closed."); Dispatcher.UIThread.Post(delegate { Program.Guard(act); }); }
        public void Dispose() { if (disposed) return; Dispose(true); disposed = true; }

        internal void HostClosing(FormClosingEventArgs e) { OnFormClosing(e); }
        internal void HostClosed() { OnFormClosed(new FormClosedEventArgs()); Dispose(); }
        internal void HostResized() { Place(); }
        internal void HostPaint(Graphics g) { OnPaint(new PaintEventArgs(g)); }
        internal void HostDown(MouseEventArgs e) { OnMouseDown(e); }
        internal void HostWheel(MouseEventArgs e) { OnMouseWheel(e); }
        internal void HostKey(char key) { OnKeyPress(new KeyPressEventArgs(key)); }
    }

    internal sealed class HerComputerHost : Avalonia.Controls.Window
    {
        private readonly HerComputerWindow owner;
        private readonly Surface surface;
        internal bool WasOpened;
        private bool closingForReal;

        internal HerComputerHost(HerComputerWindow owner)
        {
            this.owner = owner;
            PropertyChanged += (s, e) => { if (e.Property == WindowStateProperty) owner.Minimized = WindowState == Avalonia.Controls.WindowState.Minimized; };
            Title = "Capri's computer";
            Width = HerComputer.Width * 3 / 4;
            Height = HerComputer.Height * 3 / 4;
            MinWidth = 560;
            MinHeight = 400;
            Background = new SolidColorBrush(Avalonia.Media.Color.FromRgb(11, 7, 16));
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Focusable = true;
            surface = new Surface(owner);
            Content = surface;
            Opened += delegate { WasOpened = true; };
            PropertyChanged += delegate(object sender, AvaloniaPropertyChangedEventArgs e) { if (e.Property == ClientSizeProperty) owner.HostResized(); };
            Closing += delegate(object sender, WindowClosingEventArgs e)
            {
                if (closingForReal) return;
                FormClosingEventArgs asked = new FormClosingEventArgs(e.CloseReason == WindowCloseReason.WindowClosing ? CloseReason.UserClosing : CloseReason.ApplicationExitCall);
                owner.HostClosing(asked);
                if (asked.Cancel) e.Cancel = true;
            };
            Closed += delegate { owner.HostClosed(); };
            surface.PointerPressed += delegate(object sender, PointerPressedEventArgs e)
            {
                PointerPointProperties pressed = e.GetCurrentPoint(surface).Properties;
                MouseButtons button = pressed.IsLeftButtonPressed ? MouseButtons.Left : pressed.IsRightButtonPressed ? MouseButtons.Right : MouseButtons.Middle;
                Avalonia.Point at = e.GetPosition(surface);
                owner.HostDown(new Gdi.MouseEventArgs(button, new System.Drawing.Point((int)at.X, (int)at.Y), 0));
            };
            surface.PointerWheelChanged += delegate(object sender, PointerWheelEventArgs e)
            {
                Avalonia.Point at = e.GetPosition(surface);
                owner.HostWheel(new Gdi.MouseEventArgs(MouseButtons.None, new System.Drawing.Point((int)at.X, (int)at.Y), (int)(e.Delta.Y * 120)));
                e.Handled = true;
            };
            TextInput += delegate(object sender, TextInputEventArgs e)
            {
                if (string.IsNullOrEmpty(e.Text)) return;
                foreach (char c in e.Text) owner.HostKey(c);
                e.Handled = true;
            };
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                char c = e.Key == Key.Enter ? '\r' : e.Key == Key.Back ? '\b' : e.Key == Key.Escape ? (char)27 : e.Key == Key.Tab ? '\t' : e.Key == Key.V && (e.KeyModifiers & KeyModifiers.Control) != 0 ? (char)22 : '\0';
                if (c == '\0') return;
                owner.HostKey(c);
                e.Handled = true;
            };
        }

        internal static string Paste() { return pasted ?? ""; }
        private static string pasted;

        internal void Redraw() { surface.InvalidateVisual(); }

        internal void CloseForReal() { closingForReal = true; Close(); }

        private sealed class Surface : Control
        {
            private readonly HerComputerWindow owner;
            internal Surface(HerComputerWindow owner) { this.owner = owner; ClipToBounds = true; Focusable = true; }

            public override void Render(DrawingContext context)
            {
                SKPicture picture;
                using (SKPictureRecorder recorder = new SKPictureRecorder())
                {
                    SKCanvas canvas = recorder.BeginRecording(new SKRect(0, 0, (float)Bounds.Width, (float)Bounds.Height));
                    using (Graphics g = new Graphics(canvas))
                    {
                        try { owner.HostPaint(g); }
                        catch (Exception error) { Brain.Log("her computer", -1, "draw: " + error.GetType().Name + ": " + error.Message); }
                    }
                    picture = recorder.EndRecording();
                }
                context.Custom(new Draw(picture, new Rect(Bounds.Size)));
            }

            private sealed class Draw : ICustomDrawOperation
            {
                private readonly SKPicture picture;
                internal Draw(SKPicture picture, Rect bounds) { this.picture = picture; Bounds = bounds; }
                public Rect Bounds { get; }
                public void Dispose() { picture.Dispose(); }
                public bool Equals(ICustomDrawOperation other) { return false; }
                public bool HitTest(Avalonia.Point p) { return true; }
                public void Render(ImmediateDrawingContext context)
                {
                    ISkiaSharpApiLeaseFeature lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
                    if (lease == null) return;
                    using (ISkiaSharpApiLease l = lease.Lease()) l.SkCanvas.DrawPicture(picture);
                }
            }
        }
    }
}
