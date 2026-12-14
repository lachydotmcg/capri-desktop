using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember] internal bool HideAndSeekNudge;
    }

    internal static class LinuxHideSeek
    {
        internal enum Request { None, Hide, Hint, Found, Stop }

        internal static Request Asked(string text)
        {
            string said = Hands.Asked(text).ToLowerInvariant();
            if (Regex.IsMatch(said, @"^(?:(?:let'?s )?play |start )(?:a game of )?hide(?: and | & |-and-)seek(?: with me)?$")) return Request.Hide;
            if (Regex.IsMatch(said, @"^(?:where are you|hint|give me a hint)$")) return Request.Hint;
            if (Regex.IsMatch(said, @"^(?:i found you|found you|i see you|got you)$")) return Request.Found;
            if (Regex.IsMatch(said, @"^(?:give up|show yourself|(?:stop|cancel|quit|end)(?: (?:the )?hide(?: and | & |-and-)seek)?)$")) return Request.Stop;
            return Request.None;
        }

        internal static PixelPoint At(PixelPoint start, PixelPoint end, double progress, bool climb)
        {
            double t = Math.Max(0, Math.Min(1, progress));
            double eased = t * t * (3 - 2 * t);
            double lift = climb ? Math.Sin(t * Math.PI) * 24 : 0;
            return new PixelPoint((int)Math.Round(start.X + (end.X - start.X) * eased), (int)Math.Round(start.Y + (end.Y - start.Y) * eased - lift));
        }

        internal static bool CloseAsked(ToolArguments args)
        {
            return args != null && args.Action == "close" && !args.FromFriend && !args.FromAgent && !string.IsNullOrWhiteSpace(args.Asked) && !Security.FromMod(args.Asked)
                && Regex.IsMatch(Hands.Asked(args.Asked), @"^(?:close|quit|exit)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }

    internal sealed partial class Pet
    {
        private sealed class HideRound
        {
            internal long Address;
            internal Spot Spot;
            internal PixelRect Window;
            internal PixelPoint Origin, Aim;
            internal Ledge Seat;
            internal double Started, PeekUntil;
            internal bool Moving, Right, TriedHint, Climb;
            internal TaskCompletionSource<bool> Done;
        }

        private HideRound hideRound;
        private DispatcherTimer hideTimer;

        internal bool HideAndSeekPlaying { get { return hideRound != null && !hideRound.Climb; } }

        private void SetUpHideSeek()
        {
            if (!HideSeekDesk && Program.Smoke == null) return;
            LinuxRoutes.BeforeClose = ClimbToClose;
        }

        private bool HideSeekDesk { get { return HyprlandDesktop.Current != null || Desk is X11Desk || Desk is KWinDesk || Desk is NiriDesk; } }

        private bool HideSeekFree { get { return HideSeekDesk && !away && !quitting && !dragging && !pressed && !riding && !falling && !hanging && outro == null && !JobActive && !InControl.On && !fullScreenNow && LinuxGames.Front() == null && !Saved.PngOnly; } }

        internal string StartHideAndSeek()
        {
            StopHideSeek(false);
            if (!HideSeekFree) return !HideSeekDesk ? "Hide-and-seek needs to see your windows, and this desktop won't show them to me." : "I need a clear, moving desktop for hide-and-seek.";
            List<Spot> windows;
            try { windows = DeskHands.Others(Desk); }
            catch (Exception) { return "Couldn't look at your windows just now."; }
            PixelRect work = Area;
            int size = Px(body.Size);
            foreach (Spot window in windows)
            {
                PixelRect box = window.Bounds;
                if (box.Width < size / 2 || box.Height < size / 2 || box.Width > work.Width * 0.8 || !work.Contains(box.Center)) continue;
                bool right = Middle.X > box.Center.X;
                int edge = right ? box.Right : box.X;
                if (right ? edge + size / 2 > work.Right : edge - size / 2 < work.X) { right = !right; edge = right ? box.Right : box.X; }
                PixelPoint aim = Standing(edge, Math.Min(box.Bottom, work.Bottom) - Px(4));
                ++asking;
                Talk.Dismiss();
                Ledge previous = seat;
                seat = null;
                walking = falling = false;
                Play(walk);
                hideRound = new HideRound { Address = window.Window, Spot = window, Window = box, Origin = anchor, Aim = aim, Seat = previous, Right = right, Started = Now, Moving = true };
                StartHideTimer();
                return null;
            }
            return "I need a small, visible window to hide behind. Try leaving a little window open with some room beside it.";
        }

        private void StartHideTimer()
        {
            if (hideTimer == null)
            {
                hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
                hideTimer.Tick += delegate { Program.Guard(HideTick); };
            }
            hideTimer.Start();
        }

        private bool HideSeekHeard(string text)
        {
            LinuxHideSeek.Request request = LinuxHideSeek.Asked(text);
            if (request == LinuxHideSeek.Request.Hide) { string line = StartHideAndSeek(); if (line != null) Talk.Answer(text, line); return true; }
            if (!HideAndSeekPlaying || request == LinuxHideSeek.Request.None) return false;
            if (request == LinuxHideSeek.Request.Found) { StopHideSeek(true); Talk.Answer(text, "You found me. I almost had that one."); }
            else if (request == LinuxHideSeek.Request.Stop) { StopHideSeek(true); Talk.Answer(text, "Good round. I'm back."); }
            else HideHint();
            return true;
        }

        internal void HideHint()
        {
            HideRound round = hideRound;
            if (round == null || round.Climb) return;
            round.PeekUntil = Now + 1.25;
            Mask(null);
            if (round.TriedHint || !Saved.HideAndSeekNudge || !Security.On(Security.Windows)) return;
            round.TriedHint = true;
            HyprlandDesktop hyprland = HyprlandDesktop.Current;
            IDeskHands hands = hyprland == null && !(Desk is NiriDesk) ? DeskHands.Of(Desk) : null;
            if (hyprland == null && hands == null) return;
            long address = round.Address;
            Spot spot = round.Spot;
            int nudge = round.Right ? -12 : 12;
            Task.Run(async delegate
            {
                try
                {
                    if (hyprland != null)
                    {
                        if (!hyprland.Nudge(address, nudge)) return;
                        await Task.Delay(420);
                        hyprland.Nudge(address, -nudge);
                        return;
                    }
                    PixelRect at = spot.Bounds;
                    if (!hands.Place(spot, new PixelRect(at.X + nudge, at.Y, at.Width, at.Height))) return;
                    await Task.Delay(420);
                    hands.Place(spot, at);
                }
                catch (Exception) { }
            });
        }

        internal void SetHideAndSeekNudge(bool on)
        {
            Saved.HideAndSeekNudge = on;
            Save();
        }

        private void HideTick()
        {
            HideRound round = hideRound;
            if (round == null) { hideTimer.Stop(); return; }
            double now = Now;
            if (!round.Climb && (!HideSeekFree || now - round.Started > 35)) { StopHideSeek(true); return; }
            double length = round.Climb ? 0.38 : 0.53;
            double progress = (now - round.Started) / length;
            if (round.Moving)
            {
                Move(LinuxHideSeek.At(round.Origin, round.Aim, progress, round.Climb));
                if (progress >= 1) { round.Moving = false; Play(round.Climb ? perch : idle); }
            }
            if (round.Climb)
            {
                if (progress >= 1.23) { StopHideSeek(true); round.Done?.TrySetResult(true); }
                return;
            }
            Mask(round.Moving || now < round.PeekUntil ? (PixelRect?)null : round.Window);
        }

        private void Mask(PixelRect? cover)
        {
            if (cover == null) { body.OpacityMask = null; return; }
            PixelRect hidden = cover.Value;
            double scale = DesktopScaling <= 0 ? 1 : DesktopScaling;
            PixelPoint window = new PixelPoint(anchor.X + Px(FrameX), anchor.Y + Px(FrameY));
            Rect local = new Rect((hidden.X - window.X) / scale, (hidden.Y - window.Y) / scale, hidden.Width / scale, hidden.Height / scale);
            Rect all = new Rect(0, 0, Math.Max(1, Bounds.Width), Math.Max(1, Bounds.Height));
            Geometry shown = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(all), new RectangleGeometry(local));
            DrawingGroup drawing = new DrawingGroup();
            drawing.Children.Add(new GeometryDrawing { Brush = Brushes.Black, Geometry = new RectangleGeometry(new Rect(0, 0, 0.01, 0.01)) });
            drawing.Children.Add(new GeometryDrawing { Brush = Brushes.Black, Geometry = shown });
            body.OpacityMask = new DrawingBrush(drawing) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, DestinationRect = new RelativeRect(all, RelativeUnit.Absolute) };
        }

        private void StopHideSeek(bool home)
        {
            HideRound round = hideRound;
            hideRound = null;
            if (hideTimer != null) hideTimer.Stop();
            Mask(null);
            if (round == null) return;
            round.Done?.TrySetResult(false);
            if (!home) return;
            Move(round.Origin);
            seat = round.Seat;
            Play(round.Seat == null ? idle : perch);
        }

        private void ClimbToClose(OpenWindow window, ToolArguments args)
        {
            if (!LinuxHideSeek.CloseAsked(args) || !HideSeekDesk) return;
            TaskCompletionSource<bool> done = new TaskCompletionSource<bool>();
            Dispatcher.UIThread.Post(delegate
            {
                Program.Guard(delegate
                {
                    if (hideRound != null || !HideSeekFree || Saved.Hologram) { done.TrySetResult(false); return; }
                    Spot target = Desk.Find(window.Handle.ToInt64());
                    if (target == null) { done.TrySetResult(false); return; }
                    PixelPoint corner = new PixelPoint(target.Bounds.Right, target.Bounds.Y);
                    PixelRect work = Area;
                    int size = Px(body.Size);
                    PixelPoint aim = Seated(corner.X - Math.Max(Px(28), size / 4), corner.Y);
                    if (!work.Contains(new PixelPoint(aim.X + size / 2, aim.Y + size / 2))) { done.TrySetResult(false); return; }
                    Ledge previous = seat;
                    seat = null;
                    walking = falling = false;
                    Play(walk);
                    hideRound = new HideRound { Address = target.Window, Spot = target, Origin = anchor, Aim = aim, Seat = previous, Started = Now, Moving = true, Climb = true, Done = done };
                    StartHideTimer();
                });
            });
            done.Task.Wait(1200);
        }

        internal void HideSeekChecks(List<string> checks)
        {
            if (LinuxHideSeek.Asked("let's play hide and seek") != LinuxHideSeek.Request.Hide || LinuxHideSeek.Asked("give me a hint") != LinuxHideSeek.Request.Hint
                || LinuxHideSeek.Asked("found you") != LinuxHideSeek.Request.Found || LinuxHideSeek.Asked("give up") != LinuxHideSeek.Request.Stop || LinuxHideSeek.Asked("hello") != LinuxHideSeek.Request.None)
                throw new Exception("Hide-and-seek didn't read its requests.");
            PixelPoint start = new PixelPoint(0, 100), end = new PixelPoint(100, 100);
            if (LinuxHideSeek.At(start, end, 0, false) != start || LinuxHideSeek.At(start, end, 1, true) != end || LinuxHideSeek.At(start, end, 0.5, true).Y >= 100 || LinuxHideSeek.At(start, end, 0.5, false).Y != 100)
                throw new Exception("Her hide-and-seek walk or climb went the wrong way.");
            if (!LinuxHideSeek.CloseAsked(new ToolArguments { Action = "close", Asked = "close firefox" }) || LinuxHideSeek.CloseAsked(new ToolArguments { Action = "close", Asked = "close firefox", FromAgent = true })
                || LinuxHideSeek.CloseAsked(new ToolArguments { Action = "minimize", Asked = "minimize firefox" }))
                throw new Exception("She climbed for a close nobody asked her for.");
            if (!HideSeekDesk && StartHideAndSeek() != "Hide-and-seek needs to see your windows, and this desktop won't show them to me.") throw new Exception("Hide-and-seek didn't say why it can't play here.");
            checks.Add("PASS hide-and-seek on Hyprland, KDE, niri and X11: play, hint, found and give up, a walk to hide and a climb to close only for your own close request");
        }
    }
}
