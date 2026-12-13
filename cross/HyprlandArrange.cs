using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;

namespace CapriDesktop
{
    internal sealed partial class HyprlandDesktop
    {
        internal sealed class Arranged
        {
            internal string Identity;
            internal PixelRect Before, Last;
            internal bool WasTiled;
        }

        internal sealed class ArrangePlan
        {
            internal readonly List<string> Steps = new List<string>();
            internal PixelRect? Expect;
            internal int Fullscreen = -1;
            internal bool? Pinned;
            internal bool Floats;
            internal string Done;
        }

        private readonly Dictionary<long, Arranged> arranged = new Dictionary<long, Arranged>();
        private static readonly string[] ArrangeActions = { "maximize", "restore", "snap_left", "snap_right", "snap_top", "snap_bottom", "move_to_screen", "move", "resize", "pin_on_top", "unpin" };

        internal static bool Arranges(string action) { return Array.IndexOf(ArrangeActions, action) >= 0; }

        internal string Arrange(OpenWindow window, string label, ToolArguments args) => ArrangeAsync(window, label, args, CancellationToken.None).GetAwaiter().GetResult();

        internal async Task<string> ArrangeAsync(OpenWindow window, string label, ToolArguments args, CancellationToken cancellation)
        {
            string verb = ArrangeVerb(args.Action);
            await actions.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                WindowTicket ticket;
                lock (tickets)
                {
                    if (!tickets.Remove(window, out ticket)) return "Couldn't " + verb + " " + label + ": I lost track of its window. Ask again.";
                }
                if (clock() - ticket.At > 15000) return "Couldn't " + verb + " " + label + ": the window list went stale. Ask again.";
                await EnsureDialect(cancellation).ConfigureAwait(false);
                HyprlandSnapshot state = await CaptureSnapshotAsync(cancellation).ConfigureAwait(false);
                HyprlandWindow target = Validate(ticket, state, false);
                Arranged remembered;
                arranged.TryGetValue(target.Address, out remembered);
                if (remembered != null && (remembered.Identity != ticket.Identity || Box(target.Logical) != remembered.Last)) { arranged.Remove(target.Address); remembered = null; }
                ArrangePlan plan;
                string refused = Plan(target, state.Outputs, state.Pointer, args, label, remembered, lua.Value, out plan);
                if (refused != null) return refused;
                if (args.Current != null && !args.Current()) return "The window request was cancelled.";
                foreach (string step in plan.Steps) await DispatchWindow(step, ticket, target, cancellation).ConfigureAwait(false);
                HyprlandWindow observed = target;
                for (int attempt = 0; attempt < 15; attempt++)
                {
                    await delay(TimeSpan.FromMilliseconds(60), cancellation).ConfigureAwait(false);
                    HyprlandWindow[] windows = HyprlandJson.Windows(await QueryAsync("j/clients", cancellation).ConfigureAwait(false));
                    observed = Array.Find(windows, w => w.Address == target.Address);
                    if (observed == null) return "Couldn't " + verb + " " + label + ": its window closed.";
                    if (observed.Pid != target.Pid || processIdentity(observed.Pid) != ticket.Identity) return "Couldn't " + verb + " " + label + ": its window changed while I moved it.";
                    if (Landed(plan, observed)) break;
                }
                Remember(args.Action, target, observed, ticket.Identity, remembered);
                Volatile.Write(ref lastError, null);
                if (Landed(plan, observed)) return plan.Done;
                PixelRect now = Box(observed.Logical);
                return label + " wouldn't take that spot. Its window is " + now.Width + " x " + now.Height + " at " + now.X + ", " + now.Y + ".";
            }
            catch (OperationCanceledException) { Volatile.Write(ref lastError, "Window arranging stopped; an already sent move may have happened."); throw; }
            catch (Exception error) { Volatile.Write(ref lastError, error.Message); return "Couldn't " + verb + " " + label + ": " + error.Message; }
            finally { actions.Release(); }
        }

        private void Remember(string action, HyprlandWindow before, HyprlandWindow after, string identity, Arranged remembered)
        {
            if (action == "restore") { arranged.Remove(before.Address); return; }
            if (action == "pin_on_top" || action == "unpin" || action == "maximize") return;
            if (remembered == null) remembered = new Arranged { Identity = identity, Before = Box(before.Logical), WasTiled = !before.Floating && before.Fullscreen == 0 };
            remembered.Last = Box(after.Logical);
            arranged[before.Address] = remembered;
        }

        private static bool Landed(ArrangePlan plan, HyprlandWindow window)
        {
            if (plan.Fullscreen >= 0 && window.Fullscreen != plan.Fullscreen) return false;
            if (plan.Pinned.HasValue && window.Pinned != plan.Pinned.Value) return false;
            if (plan.Floats && !window.Floating) return false;
            if (!plan.Expect.HasValue) return true;
            PixelRect want = plan.Expect.Value, now = Box(window.Logical);
            return Math.Abs(now.X - want.X) <= 4 && Math.Abs(now.Y - want.Y) <= 4 && Math.Abs(now.Width - want.Width) <= 4 && Math.Abs(now.Height - want.Height) <= 4;
        }

        private static PixelRect Box(Rect rect) { return new PixelRect((int)Math.Round(rect.X), (int)Math.Round(rect.Y), (int)Math.Round(rect.Width), (int)Math.Round(rect.Height)); }

        private static string ArrangeVerb(string action)
        {
            if (action == "maximize" || action == "restore" || action == "resize" || action == "unpin") return action;
            if (action == "pin_on_top") return "pin";
            if (action != null && action.StartsWith("snap_", StringComparison.Ordinal)) return "snap";
            return "move";
        }

        private static string Number(double value) { return value.ToString("R", CultureInfo.InvariantCulture); }

        internal static string Plan(HyprlandWindow window, HyprlandOutput[] outputs, Point pointer, ToolArguments args, string label, Arranged remembered, bool lua, out ArrangePlan plan)
        {
            plan = new ArrangePlan();
            string action = args.Action, verb = ArrangeVerb(action), at = window.Selector;
            if (!Arranges(action)) return "There's no window action called " + action + ".";
            if (window.GroupSize > 1) return "Couldn't " + verb + " " + label + ": it's in a window group. Take it out of the group first.";
            if (window.Fullscreen == 2 && action != "pin_on_top" && action != "unpin") return "Couldn't " + verb + " " + label + ": it's fullscreen. Leave fullscreen first.";
            string selector = lua ? "window=\"" + at + "\"" : null;
            if (action == "pin_on_top" || action == "unpin")
            {
                bool pin = action == "pin_on_top";
                if (window.Pinned == pin) { plan.Done = label + (pin ? " is already pinned on top." : " isn't pinned."); plan.Pinned = pin; return null; }
                if (pin && !window.Floating) plan.Steps.Add(lua ? "hl.dsp.window.float({action=\"enable\"," + selector + "})" : "setfloating " + at);
                plan.Steps.Add(lua ? "hl.dsp.window.pin({action=\"" + (pin ? "enable" : "disable") + "\"," + selector + "})" : "pin " + at);
                plan.Pinned = pin;
                plan.Done = pin ? "Pinned " + label + " on top: it floats above your other windows and follows you to every workspace." : "Unpinned " + label + ".";
                return null;
            }
            List<MacWindows.Display> screens = new List<MacWindows.Display>();
            int on = -1;
            foreach (HyprlandOutput output in outputs)
            {
                if (output.Id == window.Monitor) on = screens.Count;
                screens.Add(new MacWindows.Display { Bounds = Box(output.Logical), Work = Box(output.WorkingArea), Primary = output.Id == 0, Pointed = output.Logical.Contains(pointer) });
            }
            if (screens.Count == 0) return "Couldn't read your monitors just now.";
            if (action == "move_to_screen" && screens.Count < 2) return "Couldn't move " + label + " to another monitor: there's only one.";
            if (action == "restore")
            {
                if (window.Fullscreen == 1)
                {
                    plan.Steps.Add(lua ? "hl.dsp.window.fullscreen({mode=\"maximized\"," + selector + "})" : "fullscreenstate 0 0 " + at);
                    plan.Fullscreen = 0;
                    plan.Done = "Restored " + label + " from maximized.";
                    return null;
                }
                if (remembered == null) return label + " isn't maximized, and I haven't moved it, so there's nothing to restore.";
                if (remembered.WasTiled)
                {
                    plan.Steps.Add(lua ? "hl.dsp.window.float({action=\"disable\"," + selector + "})" : "settiled " + at);
                    plan.Done = "Put " + label + " back in your tiling layout.";
                    return null;
                }
                Place(plan, remembered.Before, at, selector, lua);
                plan.Done = "Restored " + label + " to where it was.";
                return null;
            }
            PixelRect before = Box(window.Logical);
            if (action == "maximize")
            {
                int to = on;
                if (!string.IsNullOrWhiteSpace(args.Screen))
                {
                    PixelRect ignored;
                    string unknown = MacWindows.Target(before, screens, new ToolArguments { Action = "move_to_screen", Screen = args.Screen }, null, out ignored);
                    if (unknown != null) return unknown;
                    to = Under(ignored, screens);
                }
                if (window.Fullscreen == 1 && to == on) { plan.Fullscreen = 1; plan.Done = label + " is already maximized."; return null; }
                if (to != on && to >= 0)
                {
                    int id = outputs[to].Id;
                    if (window.Fullscreen == 1) plan.Steps.Add(lua ? "hl.dsp.window.fullscreen({mode=\"maximized\"," + selector + "})" : "fullscreenstate 0 0 " + at);
                    plan.Steps.Add(lua ? "hl.dsp.window.move({monitor=" + id.ToString(CultureInfo.InvariantCulture) + ",follow=false," + selector + "})" : "movewindow mon:" + outputs[to].Name + "," + at);
                }
                plan.Steps.Add(lua ? "hl.dsp.window.fullscreen({mode=\"maximized\"," + selector + "})" : "fullscreenstate 1 -1 " + at);
                plan.Fullscreen = 1;
                plan.Done = "Maximized " + label + (to != on && to >= 0 ? " on " + outputs[to].Name : "") + ".";
                return null;
            }
            PixelRect wanted;
            string error = MacWindows.Target(before, screens, args, null, out wanted);
            if (error != null) return error;
            if (window.Fullscreen == 1) plan.Steps.Add(lua ? "hl.dsp.window.fullscreen({mode=\"maximized\"," + selector + "})" : "fullscreenstate 0 0 " + at);
            if (!window.Floating) plan.Steps.Add(lua ? "hl.dsp.window.float({action=\"enable\"," + selector + "})" : "setfloating " + at);
            Place(plan, wanted, at, selector, lua);
            plan.Floats = true;
            plan.Fullscreen = 0;
            string side = action.StartsWith("snap_", StringComparison.Ordinal) ? action.Substring(5) : null;
            plan.Done = side != null ? "Snapped " + label + " to the " + side + " half of the screen." : action == "resize" ? "Resized " + label + " to " + wanted.Width + " x " + wanted.Height + "." : "Moved " + label + (action == "move_to_screen" ? " to the other monitor." : ".");
            return null;
        }

        private static int Under(PixelRect bounds, List<MacWindows.Display> screens)
        {
            for (int i = 0; i < screens.Count; i++) if (screens[i].Work.Contains(bounds.Center) || screens[i].Bounds.Contains(bounds.Center)) return i;
            return -1;
        }

        private static void Place(ArrangePlan plan, PixelRect to, string at, string selector, bool lua)
        {
            if (lua)
            {
                plan.Steps.Add("hl.dsp.window.resize({x=" + Number(to.Width) + ",y=" + Number(to.Height) + ",relative=false," + selector + "})");
                plan.Steps.Add("hl.dsp.window.move({x=" + Number(to.X) + ",y=" + Number(to.Y) + ",relative=false," + selector + "})");
            }
            else
            {
                plan.Steps.Add("resizewindowpixel exact " + to.Width.ToString(CultureInfo.InvariantCulture) + " " + to.Height.ToString(CultureInfo.InvariantCulture) + "," + at);
                plan.Steps.Add("movewindowpixel exact " + to.X.ToString(CultureInfo.InvariantCulture) + " " + to.Y.ToString(CultureInfo.InvariantCulture) + "," + at);
            }
            plan.Expect = to;
        }

        internal static void ArrangeChecks(List<string> checks)
        {
            HyprlandOutput left = new HyprlandOutput(0, "DP-1", new Rect(0, 0, 1920, 1080), 1920, 1080, 1, 0, 1, 0, true, new Rect(0, 40, 1920, 1040));
            HyprlandOutput right = new HyprlandOutput(1, "HDMI-A-1", new Rect(1920, 0, 2560, 1440), 2560, 1440, 1, 0, 2, 0, false, new Rect(1920, 0, 2560, 1440));
            HyprlandOutput[] outputs = { left, right };
            HyprlandWindow tiled = new HyprlandWindow(0x55, 4242, "kitty", "kitty", new Rect(10, 50, 940, 1020), 0, 1, "1", false, false, false, 0, 0, 1);
            ArrangePlan plan;
            if (Plan(tiled, outputs, new Point(100, 100), new ToolArguments { Action = "snap_right" }, "kitty", null, true, out plan) != null || !plan.Floats || plan.Expect != new PixelRect(960, 40, 960, 1040)
                || plan.Steps.Count != 3 || !plan.Steps[0].StartsWith("hl.dsp.window.float({action=\"enable\"", StringComparison.Ordinal) || !plan.Steps[2].Contains("x=960,y=40,relative=false"))
                throw new Exception("Snapping a tiled window right didn't float it onto the right half of the work area.");
            if (Plan(tiled, outputs, new Point(100, 100), new ToolArguments { Action = "maximize" }, "kitty", null, true, out plan) != null || plan.Fullscreen != 1 || plan.Steps.Count != 1 || !plan.Steps[0].Contains("mode=\"maximized\""))
                throw new Exception("Maximizing didn't use Hyprland's maximized mode.");
            if (Plan(tiled, outputs, new Point(100, 100), new ToolArguments { Action = "maximize", Screen = "other" }, "kitty", null, true, out plan) != null || plan.Steps.Count != 2 || !plan.Steps[0].Contains("monitor=1"))
                throw new Exception("Maximizing on the other monitor didn't move it there first.");
            if (Plan(tiled, outputs, new Point(100, 100), new ToolArguments { Action = "move", Position = "center" }, "kitty", null, true, out plan) != null || plan.Expect != new PixelRect(490, 50, 940, 1020))
                throw new Exception("Centering a window didn't keep its size inside the work area: " + plan.Expect);
            if (Plan(tiled, outputs, new Point(100, 100), new ToolArguments { Action = "resize", Width = "50%", Height = "50%" }, "kitty", null, false, out plan) != null || plan.Expect.Value.Width != 960
                || !plan.Steps[1].StartsWith("resizewindowpixel exact 960 520,address:0x55", StringComparison.Ordinal))
                throw new Exception("Resizing by percent didn't use the work area on the classic dialect.");
            if (Plan(tiled, outputs, new Point(100, 100), new ToolArguments { Action = "pin_on_top" }, "kitty", null, true, out plan) != null || plan.Pinned != true || plan.Steps.Count != 2)
                throw new Exception("Pinning a tiled window didn't float and pin it.");
            if (Plan(tiled, outputs, new Point(100, 100), new ToolArguments { Action = "restore" }, "kitty", null, true, out plan) == null)
                throw new Exception("Restoring a window I never moved claimed something to restore.");
            Arranged was = new Arranged { Identity = "x", Before = new PixelRect(10, 50, 940, 1020), Last = new PixelRect(960, 40, 960, 1040), WasTiled = true };
            if (Plan(tiled, outputs, new Point(100, 100), new ToolArguments { Action = "restore" }, "kitty", was, true, out plan) != null || plan.Steps.Count != 1 || !plan.Steps[0].Contains("action=\"disable\""))
                throw new Exception("Restoring a window that was tiled didn't put it back in the layout.");
            HyprlandWindow full = tiled with { Fullscreen = 2 };
            if (Plan(full, outputs, new Point(100, 100), new ToolArguments { Action = "snap_left" }, "kitty", null, true, out plan) == null)
                throw new Exception("A fullscreen window was snapped without leaving fullscreen.");
            if (Plan(tiled, new[] { left }, new Point(100, 100), new ToolArguments { Action = "move_to_screen" }, "kitty", null, true, out plan) == null)
                throw new Exception("Moving to another monitor with only one didn't say so.");
            checks.Add("PASS Linux window arranging on Hyprland: snaps float a tiled window onto exact halves of the work area, maximize uses maximized mode and moves monitors first, moves and resizes read spots and percents, pinning floats and pins, restore re-tiles or refuses when nothing changed, fullscreen and single-monitor cases are refused");
        }
    }
}
