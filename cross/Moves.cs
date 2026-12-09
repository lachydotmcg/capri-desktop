using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private const double LieScale = 0.85;
        private const double LieShiftY = (SitY - 0.5) * (1 - LieScale) + 94.0 / 384 * LieScale;
        private const double LieHeight = 250.0 / 384 * LieScale;
        private const double LieRight = 0.5 + (0.806 - 0.5) * LieScale;
        private readonly Clip laydown = new Clip("laydown", 60, 30, LieHeight, 0, LieShiftY);
        private readonly Clip laydownGlitch = new Clip("laydown_glitch", 10, 15, LieHeight, 0, LieShiftY);
        private readonly Clip laydownTalk = new Clip("laydown_talk", 60, 30, LieHeight, 0, LieShiftY);
        private bool lying, riding, askedHop;
        private double lieBy = -1;
        private Func<double> MoveClock;
        private Func<bool, bool> RideThrough;
        private Action<Action> MovePost = action => Dispatcher.UIThread.Post(action);
        private PixelRect? MoveArea;
        private bool LyingClip { get { return clip == laydown || clip == laydownGlitch || clip == laydownTalk; } }

        private string AskedMove(string action, string window)
        {
            if (action == "sit_on") return SitOn(window, false);
            if (action == "lie_down") return string.IsNullOrWhiteSpace(window) ? LieHere() : SitOn(window, true);
            if (action == "sit_up" || action == "sit" && lying)
            {
                bool was = lying || lieBy >= 0;
                if (askedHop) Halt();
                askedHop = false;
                SitUp();
                return was ? "Sitting up." : "I'm not lying down.";
            }
            if (action == "ride_cursor")
            {
                if (riding) return "Already riding your cursor.";
                PixelPoint? cursor = ReadMoveMouse();
                if (cursor == null) return NoMouse(false);
                StopMoves();
                ComeBack();
                Halt();
                EndWalk();
                dropAfter = false;
                falling = hanging = false;
                fallTo = seat = null;
                dancing = false;
                if (!CursorThrough(true))
                {
                    CursorThrough(false);
                    Fall();
                    return "Couldn't let clicks through my window on this desktop.";
                }
                riding = true;
                Play(perchGlitch);
                FollowCursor(cursor.Value, false);
                return "Riding your cursor. Say hop off my cursor to get me off.";
            }
            if (action == "hop_off")
            {
                if (!riding) return "I'm not riding your cursor.";
                HopOff();
                return "Hopped off your cursor.";
            }
            if (action != "walk_around" && action != "wander") return null;
            if (action == "walk_around" && walking) return "Already walking.";
            StopMoves();
            ComeBack();
            dancing = false;
            if (hanging) { hanging = false; Fall(); }
            if (clip == perchDance) Play(perch);
            if (action == "walk_around" && Stroll()) return "Going for a little walk.";
            if (!Wander(true)) return action == "wander" ? "There's nowhere else to go right now." : "There's no room to walk around here.";
            askedHop = true;
            return action == "wander" ? "Off somewhere else." : "Wandering off somewhere.";
        }

        private PixelPoint? ReadMoveMouse()
        {
            try { return MouseAt != null ? MouseAt() : Mouse(); }
            catch (Exception) { return null; }
        }

        private string NoMouse(bool hopped)
        {
            if (OperatingSystem.IsLinux() && Desk is BareDesk && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") != null)
                return "This Wayland desktop doesn't share your mouse position. Drag me where you want me.";
            return hopped ? "Couldn't find your mouse. I've hopped off." : "Couldn't find your mouse on this desktop.";
        }

        private void ClearMoves()
        {
            if (riding && !CursorThrough(false)) Talk.Notice("(move)", "Couldn't turn my window's clicks back on.");
            riding = false;
            askedHop = false;
            SitUp();
        }

        private void StopMoves()
        {
            bool rode = riding;
            if (askedHop) Halt();
            ClearMoves();
            EndWalk();
            if (rode) Fall();
        }

        private void StopMovesForWork()
        {
            if (Dispatcher.UIThread.CheckAccess()) StopMoves();
            else MovePost(StopMoves);
        }

        private bool CursorThrough(bool through)
        {
            through = through || Hands.OnMac && Saved.Hologram;
            if (RideThrough != null) return RideThrough(through);
            try { return OperatingSystem.IsMacOS() ? Ink.Through(this, through) : HerCursor.ClicksThrough(this, through); }
            catch (Exception) { return false; }
        }

        private void HopOff()
        {
            Fall();
            Play(grin);
        }

        private bool MoveRoom(Ledge ledge)
        {
            PixelRect area = WorkAt(new PixelPoint(ledge.Left + (ledge.Right - ledge.Left) / 2, ledge.Y - 1));
            return ledge.Y >= area.Y + Headroom && ledge.Y <= area.Bottom
                && Math.Min(ledge.Right, area.Right) - Math.Max(ledge.Left, area.X) >= Px(body.Size / 2);
        }

        private bool MovePlace(ref Ledge spot, ref int x)
        {
            Ledge found = null;
            foreach (Ledge ledge in Ledges())
            {
                if (ledge.Window != spot.Window || ledge.Floor != spot.Floor || !MoveRoom(ledge)) continue;
                if (ledge.Floor && (ledge.Left != spot.Left || ledge.Y != spot.Y)) continue;
                if (found == null || ledge.Left <= x && ledge.Right >= x) found = ledge;
            }
            if (found == null) return false;
            PixelRect area = WorkAt(new PixelPoint(found.Left + (found.Right - found.Left) / 2, found.Y - 1));
            int from = Math.Max(found.Left + Px(8), area.X + Px(body.Size * (SitAcross - PerchNear)));
            int to = Math.Min(found.Right - Px(8), area.Right - Px(body.Size * (PerchFar - SitAcross)));
            if (from > to) return false;
            x = Math.Max(from, Math.Min(x, to));
            spot = found;
            return true;
        }

        private void FollowCursor(PixelPoint cursor, bool smooth)
        {
            PixelRect area = WorkAt(cursor);
            int x = cursor.X + Px(body.Size * (SitAcross - 0.267)) + Px(12);
            int y = cursor.Y + Px(body.Size * (SitY - 0.73)) - Px(12);
            int left = area.X + Px(body.Size * (SitAcross - PerchNear));
            int right = area.Right - Px(body.Size * (PerchFar - SitAcross));
            int top = area.Y + Headroom;
            int bottom = area.Bottom - Px(body.Size * (1 - SitY));
            x = Math.Max(left, Math.Min(x, right));
            y = Math.Max(top, Math.Min(y, bottom));
            if (smooth)
            {
                x = Hip.X + (int)Math.Round((x - Hip.X) * 0.25);
                y = Hip.Y + (int)Math.Round((y - Hip.Y) * 0.25);
            }
            Move(Seated(Math.Max(left, Math.Min(x, right)), Math.Max(top, Math.Min(y, bottom))));
        }

        private void TickMoves(double now)
        {
            if (riding)
            {
                PixelPoint? cursor = ReadMoveMouse();
                if (cursor == null)
                {
                    HopOff();
                    Talk.Notice("(move)", NoMouse(true));
                }
                else FollowCursor(cursor.Value, true);
            }
            if (askedHop && outro == null) askedHop = false;
            if (lieBy < 0) return;
            if (now > lieBy) { lieBy = -1; Talk.Notice("(move)", "Couldn't find room to lie down here."); return; }
            if (seat != null && !falling && clip == perch)
            {
                lieBy = -1;
                if (!LieDown()) Talk.Notice("(move)", "There's no room to lie down here.");
            }
        }

        private void SitUp()
        {
            lieBy = -1;
            if (!lying) return;
            PixelPoint hip = Hip;
            lying = false;
            Fit();
            Move(Seated(hip.X, hip.Y));
            Play(seat != null ? perchGlitch : idle);
        }

        private bool LieDown()
        {
            if (seat == null || seat.Free || walking || falling || riding || dragging || hanging) return false;
            PixelPoint hip = Hip;
            PixelRect area = WorkAt(new PixelPoint(hip.X, seat.Y - 1));
            int torso = Px(body.Size * 0.45 * LieScale);
            int reach = Px(body.Size * 0.78 * LieScale);
            int toes = Px(body.Size * (0.5 + 182.0 / 384 * LieScale - LieRight));
            int room = Px(body.Size * (SitY - (0.5 + LieShiftY - LieHeight / 2)));
            if (seat.Y - room < area.Y) return false;
            int rightFrom = Math.Max(seat.Left + torso, area.X + reach);
            int rightTo = Math.Min(seat.Right, area.Right - toes);
            int leftFrom = Math.Max(seat.Left, area.X + toes);
            int leftTo = Math.Min(seat.Right - torso, area.Right - reach);
            bool right = rightFrom <= rightTo, left = leftFrom <= leftTo;
            if (!right && !left) return false;
            int rightX = Math.Max(rightFrom, Math.Min(hip.X, rightTo));
            int leftX = Math.Max(leftFrom, Math.Min(hip.X, leftTo));
            bool way = left && (!right || Math.Abs(leftX - hip.X) < Math.Abs(rightX - hip.X) || FacingLeft && Math.Abs(leftX - hip.X) == Math.Abs(rightX - hip.X));
            SetFacing(way);
            lying = true;
            Fit();
            Move(Seated(way ? leftX : rightX, seat.Y));
            Play(laydownGlitch);
            return true;
        }

        private string LieHere()
        {
            if (lying) return "Already lying down.";
            StopMoves();
            ComeBack();
            Halt();
            dancing = false;
            if (seat != null && !seat.Free && !falling)
            {
                if (clip == perch) return LieDown() ? "Lying down." : "There's no room to lie down here.";
            }
            else Fall();
            lieBy = Now + 10;
            return "Lying down.";
        }

        private string SitOn(string wanted, bool lie)
        {
            if (Hands.OnMac && lie) return "Lying down on a window you name isn't on a Mac yet.";
            string name = Regex.Replace((wanted ?? "").Trim(), @"^(?:the|my|your|ur|our|that|this) | (?:window|app|application|game|tab)$", "", RegexOptions.IgnoreCase).Trim();
            if (name.Length == 0) return "Which window?";
            List<Ledge> ledges = Ledges();
            List<Ledge> spots = new List<Ledge>();
            string shown = "your " + name + " window";
            if (Hands.TaskbarWords.IsMatch(name))
            {
                PixelRect area = WorkAt(Hip);
                spots = ledges.FindAll(ledge => ledge.Floor && ledge.Y == area.Bottom && ledge.Left == area.X);
                shown = "the taskbar";
            }
            else if (Hands.OnMac)
            {
                string problem;
                long window = CatchUp.Seat(name, Windows(), Desk.Scale, out problem);
                if (problem != null) return problem;
                spots = ledges.FindAll(ledge => ledge.Window == window);
            }
            else if (!lie && (Desk is KWinDesk || Desk is NiriDesk))
            {
                List<long> windows = CatchUp.LinuxSeats(name, Windows());
                if (windows.Count == 0) return "I can't see " + name + " open.";
                spots = ledges.FindAll(ledge => windows.Contains(ledge.Window));
            }
            else
            {
                List<OpenWindow> windows = Hands.WindowsNamed(name);
                if (windows.Count == 0) return Hands.Unlisted() ?? "I can't see " + name + " open.";
                foreach (OpenWindow window in windows)
                {
                    spots = ledges.FindAll(ledge => ledge.Window == window.Handle.ToInt64());
                    if (spots.Count > 0) break;
                }
            }
            spots.RemoveAll(ledge => !MoveRoom(ledge));
            if (spots.Count == 0) return "There's no room for me on top of " + shown + ".";
            Ledge spot = spots[0];
            foreach (Ledge each in spots) if (each.Right - each.Left > spot.Right - spot.Left) spot = each;
            if (seat != null && !seat.Free && seat.Window == spot.Window && seat.Y == spot.Y && seat.Left == spot.Left && !walking && !falling && !riding)
                return lie ? LieHere() : "Already sitting on " + shown + ".";
            StopMoves();
            ComeBack();
            Halt();
            dancing = false;
            int x = spot.Left + (spot.Right - spot.Left) / 2;
            GlitchOut(delegate { Hop(spot, x); }, true);
            askedHop = true;
            if (lie) lieBy = Now + 10;
            return (lie ? "Lying down on " : "Sitting on ") + shown + ".";
        }

        private sealed class MoveDesk : Desk
        {
            internal readonly List<Spot> Shown = new List<Spot>();
            internal override string Name { get { return "moves test"; } }
            internal override List<Spot> Windows(ICollection<long> skip) { return Shown; }
            internal override Spot Find(long window) { return Shown.Find(spot => spot.Window == window); }
            internal override bool Alive(long window) { return Find(window) != null; }
        }

        internal static void MoveChecks(Pet pet, List<string> checks)
        {
            var fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            string[] names = { "anchor", "seat", "fallTo", "falling", "fallSpeed", "fallStep", "hanging", "walking", "walkTo", "walkStep", "walkCarry", "dragging", "pressed", "dropAfter", "outro", "outroAt", "clip", "clipStart", "idleCycle", "blinkWith", "nextGlitch", "coveredSince", "seatLost", "napAsked", "napping", "dancing", "lying", "riding", "askedHop", "lieBy", "Arrivals", "desktopPress", "desktopDrag", "desktopReleased", "desktopMovedAt", "desktopReported", "dragAt", "dragPending", "downAt", "grab", "grabDip", "pointer", "holder", "clicks" };
            Dictionary<string, object> before = new Dictionary<string, object>();
            foreach (string name in names) before[name] = typeof(Pet).GetField(name, fields).GetValue(pet);
            Desk desk = pet.Desk;
            Func<PixelPoint?> mouse = pet.MouseAt;
            Action<PixelPoint> moveTo = pet.MoveTo;
            Func<double> clock = pet.MoveClock;
            Func<Point, PixelPoint> toScreen = pet.ToScreen;
            Action<PointerPressedEventArgs> moveDrag = pet.MoveDrag;
            Func<bool, bool> through = pet.RideThrough;
            Action<Action> post = pet.MovePost;
            Func<string, bool?> setting = Hands.SettingOn;
            Action<bool> control = InControl.Changed;
            PixelRect? moveArea = pet.MoveArea;
            Func<List<OpenWindow>> windows = Hands.Windows;
            Func<string, string, string> moveSelf = Hands.MoveSelf;
            bool mac = Hands.OnMac, facing = pet.FacingLeft;
            int savedX = pet.Saved.X, savedY = pet.Saved.Y;
            bool placed = pet.Saved.Placed, hologram = pet.Saved.Hologram;
            var trusted = MacFingers.Trusted;
            var sink = MacFingers.Sink;
            var pause = MacFingers.Pause;
            var macRead = MacWindows.Run;
            MoveReports asked = pet.asked.Copy();
            PixelRect area = new PixelRect(-800, -100, 1600, 1000);
            double now = 0;
            PixelPoint? cursor = new PixelPoint(0, 400);
            bool clicksThrough = false;
            var clicks = new List<bool>();
            MoveDesk fake = new MoveDesk();
            fake.Shown.Add(new Spot { Window = 71, Bounds = new PixelRect(-740, 350, 1400, 120), Seat = true, Solid = true });
            fake.Shown.Add(new Spot { Window = 72, Bounds = new PixelRect(-680, 580, 1200, 120), Seat = true, Solid = true });
            Action step = delegate
            {
                now += 0.05;
                if (pet.outro != null && now >= pet.outroAt) { Action next = pet.outro; pet.outro = null; next(); }
                pet.TickMoves(now);
                if (pet.falling) pet.Tumble(now);
                else if (pet.seat != null) pet.HoldSeat(now);
                if (pet.walking) pet.Walk(now);
                pet.Face();
                pet.Advance(now);
                PixelPoint hip = pet.Hip;
                if (hip.X < area.X || hip.X >= area.Right || hip.Y < area.Y || hip.Y > area.Bottom)
                    throw new Exception("An asked move left the work area: " + hip + ".");
                if (pet.riding && (hip.X - pet.Px(pet.body.Size * (pet.SitAcross - pet.PerchNear)) < area.X
                    || hip.X + pet.Px(pet.body.Size * (pet.PerchFar - pet.SitAcross)) > area.Right || hip.Y - pet.Headroom < area.Y))
                    throw new Exception("Riding put her body outside the work area.");
                if (pet.lying)
                {
                    int reach = pet.Px(pet.body.Size * 0.78 * LieScale);
                    int toes = pet.Px(pet.body.Size * (0.5 + 182.0 / 384 * LieScale - LieRight));
                    if (hip.X - (pet.FacingLeft ? toes : reach) < area.X || hip.X + (pet.FacingLeft ? reach : toes) > area.Right)
                        throw new Exception("Lying put her body outside the work area.");
                }
            };
            Action settle = delegate
            {
                for (int i = 0; i < 1000 && (pet.walking || pet.falling || pet.outro != null || pet.lieBy >= 0 || pet.clip == pet.perchArrive || pet.clip == pet.perchGlitch); i++) step();
                if (pet.seat == null || pet.seat.Free || pet.Hip.Y != pet.seat.Y || pet.walking || pet.falling || pet.outro != null)
                    throw new Exception("An asked move did not end on a real seat.");
            };
            Func<string, string, string> tool = (action, window) => Hands.Do("move_yourself", new ToolArguments { Action = action, Window = window });
            try
            {
                pet.Desk = fake;
                MacWindows.Run = (start, timeout) =>
                {
                    Spot window = fake.Shown[0];
                    window.Pid = 123;
                    PixelRect bounds = window.Bounds;
                    return "123\t" + bounds.X + "\t" + bounds.Y + "\t" + bounds.Width + "\t" + bounds.Height + "\tfalse\t1\tRoblox";
                };
                pet.Saved.Hologram = false;
                MacFingers.Trusted = () => true;
                MacFingers.Sink = _ => { };
                MacFingers.Pause = _ => { };
                pet.MoveClock = () => now;
                pet.RideThrough = on => { clicksThrough = on; clicks.Add(on); return true; };
                Hands.SettingOn = _ => true;
                InControl.Changed = _ => { };
                pet.MoveArea = area;
                pet.MoveTo = _ => { };
                pet.MouseAt = () => cursor;
                Hands.MoveSelf = pet.MoveTool;
                Hands.Windows = () => new List<OpenWindow> { new OpenWindow(new IntPtr(71), "Roblox", "roblox"), new OpenWindow(new IntPtr(72), "Discord", "discord") };
                pet.outro = null;
                pet.walking = pet.falling = pet.dragging = pet.pressed = pet.hanging = pet.lying = pet.riding = pet.askedHop = false;
                pet.napAsked = pet.napping = pet.dancing = pet.dropAfter = false;
                pet.lieBy = -1;
                pet.Fit();
                pet.Move(pet.Seated(0, 350));
                pet.Land(pet.Ledges().Find(ledge => ledge.Window == 71));
                pet.Play(pet.perch);
                foreach (bool platform in new[] { true, false })
                {
                    Hands.OnMac = platform;
                    foreach (string action in new[] { "sit_on", "lie_down", "sit_up", "walk_around", "wander", "ride_cursor", "hop_off" })
                        if (!Hands.KitFor().Has("move_yourself:" + action)) throw new Exception("The moves list was wrong for " + action + ".");
                    if (platform && tool("lie_down", "Roblox") != "Lying down on a window you name isn't on a Mac yet.") throw new Exception("Mac named lying answered about sitting.");
                    bool stayWas = pet.Saved.StayOnScreen;
                    int wanderWas = pet.Saved.Wander;
                    string stayLine, stayHeld, roamLine, roamHeld;
                    try
                    {
                        stayLine = tool("stay_here", null);
                        stayHeld = pet.Saved.StayOnScreen ? "on" : "off";
                        roamLine = tool("roam_screens", null);
                        roamHeld = pet.Saved.StayOnScreen ? "on" : "off";
                    }
                    finally { pet.SetStayOnScreen(stayWas); if (pet.Saved.Wander != wanderWas) pet.SetWander(wanderWas); }
                    if (!stayLine.StartsWith("Staying on this screen.", StringComparison.Ordinal) || stayHeld != "on" || !roamLine.StartsWith("Okay, I'll wander your other screens again", StringComparison.Ordinal) || roamHeld != "off")
                        throw new Exception("Stay on this screen went wrong: " + stayLine + " (" + stayHeld + ") / " + roamLine + " (" + roamHeld + ")");
                    if (tool("walk_around", null) != "Going for a little walk." || !pet.walking || pet.clip != pet.walk) throw new Exception("Walk did not start from her tool.");
                    settle();
                    pet.Move(pet.Seated(Math.Min(pet.seat.Right, area.Right) - pet.Px(pet.body.Size * 0.41) - pet.Px(8) - 1, pet.seat.Y));
                    if (tool("walk_around", null) != "Going for a little walk." || !pet.FacingLeft) throw new Exception("She did not turn at the ledge end.");
                    settle();
                    if (tool("lie_down", null) != "Lying down." || !pet.lying || pet.clip != pet.laydownGlitch) throw new Exception("Lie down did not play its glitch.");
                    for (int i = 0; i < 20; i++) step();
                    if (pet.clip != pet.laydown) throw new Exception("Lie down did not reach its loop.");
                    if (tool("sit_up", null) != "Sitting up." || pet.lying || pet.lieBy >= 0) throw new Exception("Sit up did not end lying down.");
                    settle();
                    if (tool("wander", null) != "Off somewhere else." || !pet.askedHop || pet.clip != pet.perchLeave) throw new Exception("Wander did not leave her ledge.");
                    Ledge from = pet.seat;
                    settle();
                    if (pet.seat.Window == from.Window && pet.seat.Y == from.Y) throw new Exception("Wander returned to the same ledge.");
                    int clickCount = clicks.Count;
                    if (!tool("ride_cursor", null).StartsWith("Riding your cursor.") || !pet.riding || !clicksThrough || clicks.Count != clickCount + 1 || !clicks[clickCount] || pet.clip != pet.perchGlitch) throw new Exception("Ride did not start with click-through.");
                    pet.React();
                    if (!pet.riding || !clicksThrough) throw new Exception("A stale click ended her ride.");
                    foreach (PixelPoint edge in new[] { new PixelPoint(area.X, area.Y), new PixelPoint(area.Right - 1, area.Bottom - 1), new PixelPoint(area.X, area.Bottom - 1), new PixelPoint(area.Right - 1, area.Y) })
                    {
                        cursor = edge;
                        for (int i = 0; i < 30; i++) step();
                    }
                    if (pet.clip != pet.perch || !pet.riding) throw new Exception("Riding did not keep her perched.");
                    if (tool("hop_off", null) != "Hopped off your cursor." || pet.riding || clicksThrough || clicks.Count != clickCount + 2 || clicks[clickCount + 1] || !pet.falling || pet.clip != pet.grin) throw new Exception("Hop off did not restore clicks.");
                    settle();
                    if (tool("hop_off", null) != "I'm not riding your cursor.") throw new Exception("Hop off claimed a second ride.");
                    if (platform)
                    {
                        if (tool("sit_on", "my Roblox window") != "Sitting on your Roblox window.") throw new Exception("Mac named seating did not reach her move tool.");
                        settle();
                        if (pet.seat.Window != 71) throw new Exception("Mac named seating picked the wrong window.");
                        PixelRect beforeMove = fake.Shown[0].Bounds;
                        fake.Shown[0].Bounds = new PixelRect(beforeMove.X + 20, beforeMove.Y + 20, beforeMove.Width, beforeMove.Height);
                        pet.HoldSeat(now);
                        if (pet.seat.Y != beforeMove.Y + 20) throw new Exception("Mac named seating did not follow its window.");
                        fake.Shown[0].Bounds = beforeMove;
                        pet.HoldSeat(now);
                    }
                    if (platform)
                    {
                        pet.Saved.Hologram = true;
                        tool("ride_cursor", null);
                        tool("hop_off", null);
                        if (pet.riding || !clicksThrough) throw new Exception("Hopping off turned hologram clicks back on.");
                        pet.Saved.Hologram = false;
                        pet.CursorThrough(false);
                        settle();
                    }
                }
                if (!Limbs.MoveFailed("Lying down on a window you name isn't on a Mac yet.") || Array.Exists(new[] { "Lying down.", "Sitting up.", "Sitting on your Roblox window.", "Going for a little walk.", "Off somewhere else.", "Hopped off your cursor." }, Limbs.MoveFailed))
                    throw new Exception("The phone's pose result check misread her real pose answers.");
                Hands.OnMac = false;
                if (tool("sit_on", "my Roblox window") != "Sitting on your Roblox window." || !pet.askedHop) throw new Exception("Named seating did not use the tool.");
                settle();
                if (pet.seat.Window != 71) throw new Exception("Named seating picked the wrong window.");
                tool("lie_down", "Discord");
                settle();
                if (!pet.lying || pet.seat.Window != 72) throw new Exception("Named lying picked the wrong ledge.");
                foreach (string action in new[] { "sit_on", "lie_down", "walk_around", "wander", "ride_cursor" })
                {
                    pet.StopMoves();
                    pet.Play(pet.perch);
                    tool(action, action == "sit_on" ? "Roblox" : null);
                    pet.Grab();
                    if (pet.riding || clicksThrough || pet.lying || pet.walking || pet.askedHop || pet.lieBy >= 0 || pet.outro != null || pet.clip != pet.dangle) throw new Exception("Dragging did not end " + action + ".");
                    pet.Fall();
                    pet.dragging = false;
                    settle();
                }
                tool("ride_cursor", null);
                pet.SitHere();
                if (pet.riding || clicksThrough) throw new Exception("Her sit menu left the ride blocking clicks.");
                pet.Fall();
                settle();
                tool("ride_cursor", null);
                cursor = null;
                step();
                if (pet.riding || clicksThrough || !pet.falling) throw new Exception("Losing the cursor kept her riding or blocking clicks.");
                pet.Talk.Dismiss();
                settle();
                cursor = new PixelPoint(0, 400);
                tool("ride_cursor", null);
                Action queuedMove = null;
                Exception postError = null;
                pet.MovePost = action => queuedMove = action;
                using (var posted = new System.Threading.ManualResetEventSlim())
                {
                    System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                    {
                        try { pet.StopMovesForWork(); }
                        catch (Exception error) { postError = error; }
                        finally { posted.Set(); }
                    });
                    if (!posted.Wait(2000)) throw new Exception("Stopping moves waited for the UI thread.");
                }
                if (postError != null || queuedMove == null || !pet.riding || !clicksThrough) throw new Exception("Work did not post its move stop.");
                queuedMove();
                if (pet.riding || clicksThrough) throw new Exception("The posted work stop left her riding.");
                pet.MovePost = post;
                settle();
                foreach (bool platform in new[] { true, false })
                {
                    Hands.OnMac = platform;
                    foreach (string action in new[] { "lie_down", "walk_around", "wander", "ride_cursor" })
                    {
                        pet.Play(pet.perch);
                        tool(action, null);
                        pet.BeginWork();
                        pet.EndWork();
                        if (!pet.Brain.Act("capri_settings", new ToolArguments { Action = "list", Name = "quiet" }).Contains(" on") || !(pet.riding || pet.lying || pet.walking || pet.askedHop || pet.lieBy >= 0)) throw new Exception("A non-job tool ended " + action + ".");
                        if (platform)
                        {
                            MacFingers.Chord(new byte[] { 0x11, 0x43 });
                            MacFingers.Shortcut("emoji");
                            if (InControl.Shortcut || !(pet.riding || pet.lying || pet.walking || pet.askedHop || pet.lieBy >= 0)) throw new Exception("A Mac shortcut or chord ended " + action + " or leaked its hold flag.");
                        }
                        using (InControl.Hold())
                            if (pet.riding || clicksThrough || pet.lying || pet.walking || pet.askedHop || pet.lieBy >= 0 || pet.outro != null) throw new Exception("Computer input did not end " + action + ".");
                        settle();
                        tool(action, null);
                        pet.Nap(true);
                        if (pet.riding || clicksThrough || pet.lying || pet.walking || pet.askedHop || pet.lieBy >= 0 || pet.outro != null) throw new Exception("A nap did not end " + action + ".");
                        pet.napAsked = false;
                        settle();
                    }
                }
                pet.StandUp();
                pet.Move(pet.Seated(0, area.Bottom));
                pet.Land(pet.Ledges().Find(ledge => ledge.Floor));
                pet.Play(pet.perch);
                tool("lie_down", "Roblox");
                if (pet.outro == null || pet.lieBy < 0) throw new Exception("Named lying did not queue its landing.");
                tool("sit_up", null);
                for (int i = 0; i < 40; i++) step();
                if (pet.lying || pet.outro != null || pet.lieBy >= 0) throw new Exception("Sit up left a queued lie down.");
                tool("sit_on", "Roblox");
                settle();
                tool("lie_down", null);
                fake.Shown.RemoveAt(0);
                step();
                if (pet.lying || !pet.falling) throw new Exception("Losing her window left her lying in the air.");
                settle();
                tool("ride_cursor", null);
                pet.Nap(true);
                settle();
                pet.Play(pet.perch);
                pet.CheckNap();
                if (!pet.Asleep || pet.riding || pet.lying) throw new Exception("A nap did not sleep on a real seat.");
                pet.Nap(false);
                checks.Add("PASS asked moves on Mac and Linux use her walk, perch and laydown clips, keep her in the work area, land on real seats and stop for dragging, naps and work");
                checks.Add("PASS sit up and hop off end their moves, losing the cursor drops her safely, Linux finds a named window and Mac keeps its named window gap");
                checks.Add("PASS non-job tools and Mac shortcuts keep moves running, job input holds stop moves, background stops post without waiting, and rides restore hologram click-through");
                checks.Add("PASS the phone's pose result check reads her Mac named-lying refusal as failed and her sit, lie, walk, wander and hop answers as done");
                fake.Shown.Clear();
                pet.desktopDrag = pet.desktopReleased = false;
                pet.pressed = pet.dragging = false;
                foreach (string kind in new[] { "late", "offset", "rounding", "clamping" })
                {
                    now += 10;
                    pet.StandUp();
                    pet.body.FacingLeft = false;
                    pet.asked = new MoveReports();
                    int floor = pet.Seated(0, area.Bottom).Y + pet.Px(pet.FrameY);
                    var answers = new MoveReports.TestDesk(kind, floor - 40);
                    pet.MoveTo = at => answers.Ask(at, now);
                    pet.Move(new PixelPoint(area.X + area.Width / 2, area.Y + 10));
                    pet.Arrive(true);
                    for (int i = 0; i < 1320; i++)
                    {
                        now += 0.05;
                        PixelPoint was = pet.anchor;
                        bool fell = pet.falling;
                        pet.TickMoveReports(now);
                        pet.TickMoves(now);
                        if (pet.falling) pet.Tumble(now);
                        else if (pet.seat != null) pet.HoldSeat(now);
                        if (i == 650) pet.SetFacing(true);
                        pet.Advance(now);
                        answers.Answer(now, at => { if (OperatingSystem.IsLinux()) pet.FollowPosition(at); });
                        if (fell && pet.anchor.Y < was.Y) throw new Exception(kind + " moved her fall back up through MoveTo.");
                        if (i > 120 && i != 650 && pet.anchor != was) throw new Exception(kind + " moved her at idle through MoveTo.");
                    }
                    if (pet.falling || pet.asked.Takes > 1) throw new Exception(kind + " did not settle her pop-in fall.");
                    checks.Add("PASS " + kind + " reports through MoveTo keep a pop-in fall and 60 seconds idle still");
                }
                pet.MoveTo = _ => { };
                pet.asked = new MoveReports();
                if (OperatingSystem.IsLinux())
                {
                    now += 10;
                    for (int i = 0; i < 3; i++) pet.asked.Asked(new PixelPoint(100 + i * 20, 100), now + i * 0.05, true);
                    now += 1.2;
                    pet.TickMoveReports(now);
                    if (!pet.MoveStuck) throw new Exception("Dropped window moves did not leave her stuck.");
                    int count = 0;
                    pet.MoveTo = _ => count++;
                    PixelPoint at = pet.anchor;
                    pet.Fall();
                    pet.Hop(new Ledge { Left = area.X, Right = area.Right, Y = area.Bottom, Floor = true }, 0);
                    bool wandered = pet.Wander(), strolled = pet.Stroll();
                    pet.Drop();
                    if (count != 0 || pet.anchor != at || pet.falling || wandered || strolled) throw new Exception("A stuck window tried to fall, hop, wander or stroll.");
                    checks.Add("PASS a stuck Linux window stays standing through Fall, Hop, Wander, Stroll and a drop");
                }
                pet.StandUp();
                pet.pressed = pet.dragging = pet.desktopDrag = pet.desktopReleased = false;
                pet.MouseAt = () => null;
                pet.ToScreen = at => new PixelPoint((int)Math.Round(at.X * pet.DesktopScaling), (int)Math.Round(at.Y * pet.DesktopScaling));
                int moved = 0, began = 0;
                pet.MoveTo = _ => moved++;
                using (var mousePointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true))
                {
                    pet.MoveDrag = args => { began++; if (args != pet.desktopPress) throw new Exception("The compositor drag lost its press event."); mousePointer.Capture(null); };
                    Point local = pet.BodySpot() ?? throw new Exception("No body spot for the compositor drag check.");
                    pet.RaiseEvent(new PointerPressedEventArgs(pet, mousePointer, pet, local, 0, new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None, 1));
                    Point pulled = new Point(local.X + 10 / pet.DesktopScaling, local.Y);
                    pet.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, pet, mousePointer, pet, pulled, 0, new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other), KeyModifiers.None));
                    pet.DragFrame();
                    if (OperatingSystem.IsLinux())
                    {
                        if (began != 1 || moved != 0 || !pet.desktopDrag || !pet.pressed || !pet.dragging) throw new Exception("A Linux compositor drag moved her itself or let go on capture loss.");
                        PixelPoint report = new PixelPoint(pet.WindowAt.X + 40, pet.WindowAt.Y + 20);
                        pet.DesktopPosition(report);
                        if (pet.WindowAt != report) throw new Exception("A compositor drag did not take its position immediately.");
                        for (int i = 0; i < 4; i++)
                        {
                            now += 0.6;
                            report = new PixelPoint(report.X + 1, report.Y);
                            pet.DesktopPosition(report);
                            pet.TickMoveReports(now);
                            if (!pet.desktopDrag) throw new Exception("A slow compositor drag timed out while moving.");
                        }
                        now += 5.1; pet.TickMoveReports(now);
                        if (pet.desktopDrag || pet.pressed || pet.dragging || pet.falling || pet.WindowAt != report) throw new Exception("A quiet stuck compositor drag did not end in place.");
                        report = new PixelPoint(report.X + 20, report.Y);
                        pet.DesktopPosition(report);
                        if (!pet.desktopDrag || pet.WindowAt != report) throw new Exception("A resumed compositor drag was not held again.");
                    }
                    else if (began != 0 || moved != 1 || !pet.dragging) throw new Exception("Mac dragging changed to a compositor drag.");
                    pet.RaiseEvent(new PointerReleasedEventArgs(pet, mousePointer, pet, pulled, 0, new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
                    if (pet.dragging || pet.pressed || pet.desktopDrag) throw new Exception("A left-up event did not end the drag.");
                }
                checks.Add(OperatingSystem.IsLinux() ? "PASS a Linux drag past five pixels uses BeginMoveDrag, survives lost capture, follows reports, ends when quiet and resumes if moved again" : "PASS Mac dragging still moves her once per frame without BeginMoveDrag");
                if (OperatingSystem.IsLinux())
                {
                    pet.asked = new MoveReports();
                    pet.desktopDrag = pet.desktopReleased = false;
                    pet.StandUp();
                    pet.Move(new PixelPoint(0, area.Y + 10));
                    pet.StartDesktopHold();
                    pet.EndDesktopDrag();
                    if (!pet.falling) throw new Exception("A compositor drag without stuck movement did not drop.");
                    now += 0.05;
                    pet.Tumble(now);
                    PixelPoint target = pet.WindowAt;
                    pet.DesktopPosition(new PixelPoint(target.X, target.Y - 1), true);
                    pet.DesktopPosition(target, true);
                    if (pet.desktopDrag || pet.dragging || pet.pressed || !pet.falling) throw new Exception("Her own post-drag fall was held again.");
                    checks.Add("PASS her own niri drop reports do not resume an interactive drag");
                }
            }
            finally
            {
                pet.Talk.Dismiss();
                pet.MoveClock = clock; pet.MoveArea = moveArea;
                pet.ToScreen = toScreen; pet.MoveDrag = moveDrag;
                pet.RideThrough = through; Hands.SettingOn = setting; InControl.Changed = control;
                pet.MovePost = post;
                pet.Desk = desk; pet.MouseAt = mouse; pet.MoveTo = moveTo;
                Hands.OnMac = mac; Hands.Windows = windows; Hands.MoveSelf = moveSelf;
                foreach (string name in names) typeof(Pet).GetField(name, fields).SetValue(pet, before[name]);
                pet.body.FacingLeft = facing;
                pet.Fit();
                pet.asked = asked;
                pet.Saved.X = savedX; pet.Saved.Y = savedY; pet.Saved.Placed = placed;
                pet.Saved.Hologram = hologram;
                MacFingers.Trusted = trusted; MacFingers.Sink = sink; MacFingers.Pause = pause;
                MacWindows.Run = macRead;
            }
        }

        internal static void FaceChecks(Pet pet, List<string> checks)
        {
            PixelRect? moveArea = pet.MoveArea;
            Action<PixelPoint> moveTo = pet.MoveTo;
            PixelPoint anchor = pet.anchor;
            int walkTo = pet.walkTo;
            double walkStep = pet.walkStep, walkCarry = pet.walkCarry;
            MoveReports asked = pet.asked.Copy();
            Ledge seat = pet.seat;
            bool facing = pet.FacingLeft, falling = pet.falling, walking = pet.walking;
            bool pressed = pet.pressed, dragging = pet.dragging, riding = pet.riding, lying = pet.lying;
            Action outro = pet.outro;
            Clip clip = pet.clip;
            bool? sulkLeft = pet.sulkLeft;
            int savedX = pet.Saved.X, savedY = pet.Saved.Y;
            bool placed = pet.Saved.Placed;
            try
            {
                pet.MoveTo = _ => { };
                pet.asked = new MoveReports();
                pet.falling = pet.walking = pet.pressed = pet.dragging = pet.riding = pet.lying = false;
                pet.outro = null;
                pet.clip = pet.perch;
                bool realScreen = false;
                Func<PixelRect, int, bool, bool> sitsLeftAt = (area, eighths, left) =>
                {
                    pet.MoveArea = realScreen ? (PixelRect?)null : area;
                    int ledgeY = area.Y + area.Height / 2;
                    pet.seat = new Ledge { Left = area.X, Right = area.Right, Y = ledgeY };
                    pet.body.FacingLeft = left;
                    pet.Move(pet.Seated(area.X + area.Width * eighths / 8, ledgeY));
                    int hipX = pet.Hip.X;
                    pet.Face();
                    if (pet.Hip.X != hipX) throw new Exception("Turning to face the middle moved her off her spot: " + hipX + " to " + pet.Hip.X + ".");
                    return pet.FacingLeft;
                };
                PixelRect main = new PixelRect(0, 0, 1920, 1080), leftMonitor = new PixelRect(-1920, 0, 1920, 1080), rightMonitor = new PixelRect(1920, -200, 2560, 1440);
                bool mainMiddle = !sitsLeftAt(main, 2, true) && !sitsLeftAt(main, 2, false) && sitsLeftAt(main, 6, false) && sitsLeftAt(main, 6, true);
                Func<bool> comesBack = () =>
                {
                    PixelPoint hipNow = pet.Hip, spotNow = pet.anchor;
                    bool leftNow = pet.FacingLeft, lyingNow = pet.lying;
                    pet.Save();
                    pet.body.FacingLeft = false;
                    pet.lying = false;
                    pet.Move(new PixelPoint(pet.Saved.X, pet.Saved.Y));
                    bool back = pet.Saved.Placed && pet.Hip == hipNow;
                    pet.body.FacingLeft = leftNow;
                    pet.lying = lyingNow;
                    pet.Move(spotNow);
                    return back;
                };
                bool savedHip = comesBack();
                pet.lying = true;
                savedHip = savedHip && comesBack();
                pet.lying = false;
                foreach (int eighths in new[] { 6, 2 })
                {
                    sitsLeftAt(main, 8 - eighths, eighths == 2);
                    int x = main.X + main.Width * eighths / 8, y = main.Y + main.Height / 2;
                    Ledge landing = new Ledge { Left = main.X, Right = main.Right, Y = y, Floor = true, Free = true };
                    PixelPoint hip = new PixelPoint(x, y);
                    pet.Hop(landing, x);
                    if (pet.seat != landing || pet.clip != pet.perchArrive || pet.FacingLeft != (eighths == 6) || pet.Hip != hip || !comesBack()) throw new Exception("A hop started her arrival facing the wrong way or moved her saved hip.");
                    pet.Face();
                    if (pet.FacingLeft != (eighths == 6) || pet.Hip != hip) throw new Exception("Her arrival turned or moved on the next facing check.");
                }
                checks.Add("PASS hops across the screen start her perched arrival facing the middle. Her landing hip and saved spot stay put both ways.");
                bool walkKept = true;
                foreach (int eighths in new[] { 6, 2 })
                {
                    bool walkLeft = sitsLeftAt(main, eighths, eighths == 2);
                    int walkHip = pet.Hip.X;
                    bool started = pet.Stroll() && pet.walking && pet.Hip.X == walkHip;
                    started = started && pet.FacingLeft == pet.walkTo < pet.anchor.X;
                    pet.EndWalk();
                    walkKept = walkKept && walkLeft == (eighths == 6) && started && !pet.walking && pet.Hip.X == walkHip;
                }
                bool walkFits = true;
                int lead = pet.Px(pet.body.Size * 0.41), shortest = pet.Px(pet.body.Size) / 2, margin = pet.Px(8), walkY = main.Y + main.Height / 2;
                foreach (bool towardLeft in new[] { true, false })
                {
                    int at = towardLeft ? main.X + 800 : main.Right - 800;
                    Ledge edge = towardLeft ? new Ledge { Left = at - shortest - lead - margin, Right = at + lead + margin + 1, Y = walkY } : new Ledge { Left = at - lead - margin + 1, Right = at + shortest + lead + margin, Y = walkY };
                    pet.MoveArea = main;
                    pet.seat = edge;
                    pet.body.FacingLeft = !towardLeft;
                    pet.Move(pet.Seated(at, walkY));
                    bool strolled = pet.Stroll();
                    int walkEnd = pet.walkTo + pet.Px(pet.body.Size * pet.StandAcross);
                    if (!strolled || pet.FacingLeft != towardLeft || (towardLeft ? walkEnd < edge.Left + lead : walkEnd > edge.Right - lead)) walkFits = false;
                    pet.EndWalk();
                }
                pet.sulkLeft = null;
                Func<PixelRect, int, bool, bool> floatsLeftAt = (area, eighths, left) =>
                {
                    pet.MoveArea = area;
                    pet.seat = null;
                    pet.body.FacingLeft = left;
                    pet.Move(new PixelPoint(area.X + area.Width * eighths / 8 - pet.Px(pet.body.Size / 2), area.Y + area.Height / 2));
                    PixelPoint stoodAt = pet.anchor;
                    pet.Face();
                    if (pet.anchor != stoodAt) throw new Exception("Turning to face the middle moved her while she floated: " + stoodAt + " to " + pet.anchor + ".");
                    return pet.FacingLeft;
                };
                bool floatsMiddle = !floatsLeftAt(main, 2, true) && !floatsLeftAt(main, 2, false) && floatsLeftAt(main, 6, false) && floatsLeftAt(main, 6, true)
                    && !floatsLeftAt(leftMonitor, 2, true) && floatsLeftAt(leftMonitor, 6, false) && !floatsLeftAt(rightMonitor, 2, true) && floatsLeftAt(rightMonitor, 6, false);
                floatsLeftAt(main, 6, false);
                PixelPoint floatedAt = pet.anchor;
                pet.Save();
                pet.body.FacingLeft = false;
                pet.Move(new PixelPoint(pet.Saved.X, pet.Saved.Y));
                pet.Face();
                floatsMiddle = floatsMiddle && pet.anchor == floatedAt && pet.FacingLeft;
                bool otherMiddle = !sitsLeftAt(leftMonitor, 2, true) && sitsLeftAt(leftMonitor, 6, false) && !sitsLeftAt(rightMonitor, 2, true) && sitsLeftAt(rightMonitor, 6, false);
                realScreen = true;
                int realScreens = 0;
                bool realMiddle = true;
                foreach (var screen in pet.Screens.All)
                {
                    realScreens++;
                    PixelRect work = X11Safety.Work(screen);
                    if (sitsLeftAt(work, 2, true) || !sitsLeftAt(work, 6, false)) realMiddle = false;
                }
                realScreen = false;
                PixelRect wide = new PixelRect(0, 0, 3840, 1080);
                bool keepsWay = !SitsLeft(1940, wide, 240, false) && SitsLeft(1900, wide, 240, true) && !SitsLeft(-500, main, 240, true);
                if (!mainMiddle || !savedHip || !floatsMiddle || !walkKept || !walkFits || !otherMiddle || !realMiddle || !keepsWay) throw new Exception("Facing the middle went wrong: main " + mainMiddle + ", saved hip " + savedHip + ", floating " + floatsMiddle + ", walk kept her hip " + walkKept + ", walk fits the window " + walkFits + ", second monitor " + otherMiddle + ", real screens " + realMiddle + " of " + realScreens + ", near the middle " + keepsWay + ".");
                checks.Add("PASS sitting she faces the middle of her screen: right on its left half and left on its right half, without leaving her spot, on a second monitor left or right of the main one and on each of this desktop's own screens, and saving her spot sitting or lying so she comes back with her hip where it was; a walk turns her toward where she goes, keeps her body on the window, and starts and ends with her hip in place; floating she faces the middle too, turns without moving, and comes back where she floated");
                if (realScreens < 2) checks.Add("LIMIT facing the middle on a real second monitor: this desktop has " + realScreens + " screen" + (realScreens == 1 ? "" : "s") + ", so a second one was checked with made-up monitors");
            }
            finally
            {
                pet.MoveArea = moveArea;
                pet.MoveTo = moveTo;
                pet.body.FacingLeft = facing;
                pet.anchor = anchor;
                pet.walkTo = walkTo; pet.walkStep = walkStep; pet.walkCarry = walkCarry;
                pet.asked = asked;
                pet.seat = seat;
                pet.falling = falling;
                pet.walking = walking;
                pet.pressed = pressed; pet.dragging = dragging; pet.riding = riding; pet.lying = lying;
                pet.outro = outro;
                pet.clip = clip;
                pet.sulkLeft = sulkLeft;
                pet.Saved.X = savedX; pet.Saved.Y = savedY; pet.Saved.Placed = placed;
            }
        }
    }
}
