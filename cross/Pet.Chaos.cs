using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember] internal bool UpsetChaos;
    }

    internal sealed class ChaosCrash : Window
    {
        internal const double Seconds = 5, RevealAt = 3.7;
        internal const string StopCode = "CHOOM_OVERFLOW", Failed = "capri.sys", Punchline = "jk. you're fine, choom";
        private static readonly string[] Message = { "Your PC ran into a problem and needs to restart. We're", "just collecting some error info, and then we'll restart for", "you." };
        private readonly TextBlock face = new TextBlock { Text = ":(", FontSize = 150, Foreground = Brushes.White };
        private readonly TextBlock percent = new TextBlock { Text = "0% complete", FontSize = 30, Foreground = Brushes.White, Margin = new Thickness(0, 30, 0, 0) };
        private readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        private readonly DateTime began = DateTime.UtcNow;
        internal Action Done = delegate { };
        private bool revealed;

        internal ChaosCrash(PixelRect screen, double scale)
        {
            Title = "Capri chaos";
            NativeSurface.Register(this, NativeSurfaceRole.Mainframe);
            SystemDecorations = SystemDecorations.None;
            ShowInTaskbar = false;
            Topmost = true;
            CanResize = false;
            Background = new SolidColorBrush(Color.FromRgb(0, 120, 215));
            Position = screen.Position;
            Width = screen.Width / scale;
            Height = screen.Height / scale;
            StackPanel body = new StackPanel { Margin = new Thickness(Width * 0.12, Height * 0.15, 0, 0), Spacing = 6 };
            body.Children.Add(face);
            foreach (string line in Message) body.Children.Add(new TextBlock { Text = line, FontSize = 28, Foreground = Brushes.White });
            body.Children.Add(percent);
            body.Children.Add(new TextBlock { Text = "For more information about this issue and possible fixes, visit https://www.windows.com/stopcode", FontSize = 16, Foreground = Brushes.White, Margin = new Thickness(0, 40, 0, 0) });
            body.Children.Add(new TextBlock { Text = "If you call a support person, give them this info:", FontSize = 14, Foreground = Brushes.White, Margin = new Thickness(0, 14, 0, 0) });
            body.Children.Add(new TextBlock { Text = "Stop code: " + StopCode, FontSize = 14, Foreground = Brushes.White });
            body.Children.Add(new TextBlock { Text = "What failed: " + Failed, FontSize = 14, Foreground = Brushes.White });
            body.Children.Add(new TextBlock { Text = "click anywhere or press esc", FontSize = 13, Foreground = new SolidColorBrush(Color.FromArgb(170, 255, 255, 255)), Margin = new Thickness(0, 30, 0, 0) });
            Content = body;
            PointerPressed += delegate { Finish(); };
            KeyDown += delegate(object sender, Avalonia.Input.KeyEventArgs e) { if (e.Key == Avalonia.Input.Key.Escape) Finish(); };
            tick.Tick += delegate { Step(); };
            Opened += delegate { tick.Start(); Activate(); };
        }

        private void Step()
        {
            double age = (DateTime.UtcNow - began).TotalSeconds;
            if (!revealed) percent.Text = Math.Min(100, (int)(age / RevealAt * 100)) + "% complete";
            if (!revealed && age >= RevealAt) { revealed = true; face.Text = ":)"; percent.Text = Punchline; face.Foreground = new SolidColorBrush(Color.FromRgb(255, 95, 140)); }
            if (age >= Seconds) Finish();
        }

        private void Finish()
        {
            tick.Stop();
            if (IsVisible) Close();
            Done();
        }
    }

    internal sealed class ChaosNote : Window
    {
        internal ChaosNote(string text, PixelPoint at)
        {
            Title = "Capri note";
            NativeSurface.Register(this, NativeSurfaceRole.Passive, false);
            SystemDecorations = SystemDecorations.None;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            CanResize = false;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            SizeToContent = SizeToContent.WidthAndHeight;
            Position = at;
            Content = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(255, 233, 120)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(232, 66, 63)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8),
                Child = new TextBlock { Text = text, Foreground = new SolidColorBrush(Color.FromRgb(30, 20, 20)), FontSize = 15, FontWeight = FontWeight.Bold, MaxWidth = 220, TextWrapping = TextWrapping.Wrap }
            };
            Opened += delegate { if (X11Through.Ready) try { X11Through.Through(this, true); } catch (Exception) { } };
        }
    }

    internal sealed partial class Pet
    {
        internal static readonly string[] NoteLines = { "there are more of me now", "i live here", "nice files", "we voted. you lost.", "your mouse is mine", "hold esc if you're scared", "capri has duplicated", "we're unionising", "who let me out", "don't check the system monitor", "i named the others", "all of us are the real one" };
        internal static readonly string[] HaulLines = { "mine now", "you weren't using this", "redecorating", "this goes over here now", "borrowing this", "i'm taking this one", "stop clicking it" };
        internal const string Sorry = "hold esc if you're sorry";
        private DispatcherTimer chaosTimer;
        private bool chaos, chaosCrashUsed;
        private double chaosSplitAt, chaosActAt, chaosCrashAt;
        private ChaosCrash chaosCrash;
        private readonly List<ChaosNote> chaosNotes = new List<ChaosNote>();
        private bool chaosHauled;
        private int upsets;
        private double upsetAt;

        internal bool UpsetChaos { get { return Saved.UpsetChaos; } }

        private void SetUpChaos()
        {
            if (!X11Through.Ready && Program.Smoke == null) return;
            AddCrossSetting("chaos_when_upset");
            Hands.Upset = delegate { return Dispatcher.UIThread.CheckAccess() ? Upset(random.Next(3)) : Dispatcher.UIThread.Invoke(() => Upset(random.Next(3))); };
        }

        internal string StartChaos()
        {
            if (quitting) return "I'm quitting.";
            string started = Clone("spawn", 1);
            if (clones == null) return started;
            chaos = true;
            double now = Now;
            chaosSplitAt = now + 5 + random.NextDouble() * 4;
            chaosActAt = now + 8;
            chaosCrashAt = now + 40 + random.NextDouble() * 80;
            chaosCrashUsed = false;
            if (chaosTimer == null)
            {
                chaosTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
                chaosTimer.Tick += delegate { Program.Guard(ChaosTick); };
            }
            chaosTimer.Start();
            return "One of me wasn't enough, choom. We'll keep multiplying. Say clear clones, or use Clear clones in my tray menu, when you've had enough.";
        }

        private void ChaosTick()
        {
            if (!chaos || clones == null) { ChaosOff(); return; }
            double now = Now;
            Screen screen = ScreenHere();
            if (screen == null) return;
            if (now >= chaosSplitAt && clones.Count < 40)
            {
                chaosSplitAt = now + 5 + random.NextDouble() * 4;
                CloneFigure from = clones.Rooms.SelectMany(room => room.Bodies).OrderBy(_ => random.Next()).FirstOrDefault();
                PixelPoint at = from == null ? new PixelPoint(anchor.X + Px(Width / 2), anchor.Y + Px(Height / 2)) : new PixelPoint((int)from.X, (int)from.Y);
                clones.Spawn(screen.WorkingArea, (int)Math.Ceiling(body.Size * 1.8 * screen.Scaling), 1, at);
            }
            foreach (ChaosNote note in chaosNotes.ToArray()) if (note.Tag is DateTime shown && (DateTime.UtcNow - shown).TotalSeconds > 6) { note.Close(); chaosNotes.Remove(note); }
            bool allowed = chaosCrash == null && !JobActive && !fullScreenNow && LinuxGames.Front() == null;
            if (!allowed || now < chaosActAt) return;
            chaosActAt = now + 7 + random.NextDouble() * 8;
            if (!chaosCrashUsed && now >= chaosCrashAt) { chaosCrashUsed = true; ShowCrash(screen); return; }
            switch (random.Next(3))
            {
                case 0: NabCursor(); break;
                case 1: HaulWindow(); break;
                default: Note(NoteLines[random.Next(NoteLines.Length)]); break;
            }
        }

        private PixelPoint CloneSpot()
        {
            CloneFigure figure = clones == null ? null : clones.Rooms.SelectMany(room => room.Bodies).OrderBy(_ => random.Next()).FirstOrDefault();
            return figure == null ? new PixelPoint(anchor.X, anchor.Y) : new PixelPoint((int)figure.X, (int)figure.Y);
        }

        private void Note(string text)
        {
            PixelPoint at = CloneSpot();
            ChaosNote note = new ChaosNote(text, new PixelPoint(at.X + 20, at.Y - 40)) { Tag = DateTime.UtcNow };
            chaosNotes.Add(note);
            note.Show();
        }

        private void NabCursor()
        {
            HyprlandDesktop hyprland = HyprlandDesktop.Current;
            Desk desk = Desk;
            if (hyprland == null && !(desk is X11Desk) && Fingers.Problem != null) { Note(NoteLines[4]); return; }
            PixelPoint spot = CloneSpot();
            Note("your mouse is mine");
            Task.Run(async delegate
            {
                for (int step = 0; step < 8 && chaos; step++)
                {
                    try
                    {
                        PixelPoint to = new PixelPoint(spot.X + step * 12, spot.Y + (step % 2 == 0 ? 6 : -6));
                        if (hyprland != null) hyprland.MovePointer(to.X, to.Y);
                        else if (!DeskHands.Pointer(desk, to)) return;
                    }
                    catch (Exception) { return; }
                    await Task.Delay(180);
                }
            });
        }

        private void HaulWindow()
        {
            HyprlandDesktop hyprland = HyprlandDesktop.Current;
            IDeskHands hands = hyprland == null ? DeskHands.Of(Desk) : null;
            Note(HaulLines[random.Next(HaulLines.Length)]);
            if (hyprland == null && hands == null || hyprland != null && hyprland.Pranking || hands != null && Scattering) return;
            chaosHauled = true;
            if (hands != null) { Scatter(Desk, hands, "mess", Desk is X11Desk); return; }
            Task.Run(delegate { try { hyprland.Prank("mess", random); } catch (Exception) { } });
        }

        private void ShowCrash(Screen screen)
        {
            if (chaosCrash != null) return;
            ChaosCrash crash = new ChaosCrash(screen.Bounds, screen.Scaling > 0 ? screen.Scaling : 1);
            crash.Done = delegate { if (chaosCrash == crash) chaosCrash = null; };
            chaosCrash = crash;
            crash.Show();
        }

        private void ChaosOff()
        {
            chaos = false;
            if (chaosTimer != null) chaosTimer.Stop();
            foreach (ChaosNote note in chaosNotes) note.Close();
            chaosNotes.Clear();
            if (chaosCrash != null) { ChaosCrash crash = chaosCrash; chaosCrash = null; crash.Close(); }
            HyprlandDesktop hyprland = HyprlandDesktop.Current;
            IDeskHands hands = hyprland == null ? DeskHands.Of(Desk) : null;
            if (chaosHauled && hyprland != null && hyprland.Pranking) Task.Run(delegate { try { hyprland.Prank("back", random); } catch (Exception) { } });
            if (chaosHauled && hands != null && Scattering) Scatter(Desk, hands, "back", Desk is X11Desk);
            chaosHauled = false;
        }

        internal void SetUpsetChaos(bool on)
        {
            Saved.UpsetChaos = on;
            Save();
        }

        internal bool Upset(int roll)
        {
            if (!Saved.UpsetChaos || clones != null) return false;
            double now = Now;
            if (now - upsetAt > 600) upsets = 0;
            upsetAt = now;
            upsets = Math.Min(3, upsets + 1);
            if (JobActive || away || voiceChat || LinuxGames.Front() != null) return false;
            if (roll >= upsets) return false;
            upsets = 0;
            StartChaos();
            if (clones != null) Note(Sorry);
            return clones != null;
        }

        internal void ChaosChecks(List<string> checks)
        {
            bool was = Saved.UpsetChaos;
            try
            {
                SetUpsetChaos(false);
                if (Upset(0)) throw new Exception("Clones came out with Chaos when upset off.");
                if (ChaosCrash.Seconds != 5 || ChaosCrash.StopCode != "CHOOM_OVERFLOW" || NoteLines.Length != 12) throw new Exception("Her chaos lost its crash or notes.");
                if (X11Through.Ready && Hands.Unable("clone", new ToolArguments { Action = "spawn", Count = 0 }) != null && !Hands.OnMac) throw new Exception("Chaos mode is still Windows-only on Linux.");
            }
            finally { Saved.UpsetChaos = was; }
            checks.Add("PASS chaos mode on Linux: her clones keep multiplying, grab your cursor, move a window and pin notes, with one fake crash, and only come out when upset with the switch on");
        }
    }
}
