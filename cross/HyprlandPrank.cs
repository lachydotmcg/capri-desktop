using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;

namespace CapriDesktop
{
    internal sealed partial class HyprlandDesktop
    {
        private sealed class Pranked
        {
            internal long Address;
            internal Rect Before;
            internal bool WasFloating;
            internal int Workspace;
        }

        private readonly object prankGate = new object();
        private readonly List<Pranked> pranked = new List<Pranked>();
        private bool prankHidden;

        internal bool Pranking { get { lock (prankGate) return pranked.Count > 0; } }

        internal int Prank(string action, Random random) => PrankAsync(action, random, CancellationToken.None).GetAwaiter().GetResult();

        internal async Task<int> PrankAsync(string action, Random random, CancellationToken cancellation)
        {
            await EnsureDialect(cancellation).ConfigureAwait(false);
            if (action == "back") return await PrankBackAsync(cancellation).ConfigureAwait(false);
            lock (prankGate) if (pranked.Count > 0) return -2;
            HyprlandSnapshot snapshot = await CaptureSnapshotAsync(cancellation).ConfigureAwait(false);
            HyprlandOutput output = snapshot.Outputs.FirstOrDefault(o => o.Focused) ?? snapshot.Outputs.FirstOrDefault();
            if (output == null) return -1;
            List<HyprlandWindow> windows = snapshot.Windows.Where(w => snapshot.Visible(w) && w.Monitor == output.Id && w.Fullscreen == 0 && !w.Pinned && !(w.AppId ?? "").StartsWith("Capri", StringComparison.OrdinalIgnoreCase) && !(w.AppId ?? "").StartsWith("capri", StringComparison.Ordinal)).ToList();
            if (windows.Count == 0) return 0;
            lock (prankGate)
            {
                pranked.Clear();
                foreach (HyprlandWindow window in windows) pranked.Add(new Pranked { Address = window.Address, Before = window.Logical, WasFloating = window.Floating, Workspace = window.Workspace });
                prankHidden = action == "hide";
            }
            Rect area = output.WorkingArea;
            foreach (HyprlandWindow window in windows)
            {
                string at = "window=\"" + window.Selector + "\"";
                if (action == "hide")
                {
                    await Dispatch(lua.Value ? "hl.dsp.window.move({workspace=\"special:capri\",follow=false," + at + "})" : "movetoworkspacesilent special:capri," + window.Selector, cancellation).ConfigureAwait(false);
                    continue;
                }
                double w = Math.Min(window.Logical.Width, area.Width * 0.6), h = Math.Min(window.Logical.Height, area.Height * 0.6);
                int x = (int)(area.X + random.NextDouble() * Math.Max(1, area.Width - w)), y = (int)(area.Y + random.NextDouble() * Math.Max(1, area.Height - h));
                if (!window.Floating) await Dispatch(lua.Value ? "hl.dsp.window.float({action=\"enable\"," + at + "})" : "setfloating " + window.Selector, cancellation).ConfigureAwait(false);
                await Dispatch(lua.Value ? "hl.dsp.window.resize({x=" + (int)w + ",y=" + (int)h + ",relative=false," + at + "})" : "resizewindowpixel exact " + (int)w + " " + (int)h + "," + window.Selector, cancellation).ConfigureAwait(false);
                await Dispatch(lua.Value ? "hl.dsp.window.move({x=" + x + ",y=" + y + ",relative=false," + at + "})" : "movewindowpixel exact " + x + " " + y + "," + window.Selector, cancellation).ConfigureAwait(false);
            }
            return windows.Count;
        }

        private async Task<int> PrankBackAsync(CancellationToken cancellation)
        {
            List<Pranked> back;
            bool hidden;
            lock (prankGate)
            {
                back = new List<Pranked>(pranked);
                hidden = prankHidden;
                pranked.Clear();
                prankHidden = false;
            }
            if (back.Count == 0) return 0;
            HyprlandSnapshot snapshot = await CaptureSnapshotAsync(cancellation).ConfigureAwait(false);
            int restored = 0;
            foreach (Pranked one in back)
            {
                HyprlandWindow window = snapshot.Windows.FirstOrDefault(w => w.Address == one.Address);
                if (window == null) continue;
                string at = "window=\"" + window.Selector + "\"";
                try
                {
                    if (hidden)
                        await Dispatch(lua.Value ? "hl.dsp.window.move({workspace=\"" + one.Workspace + "\",follow=false," + at + "})" : "movetoworkspacesilent " + one.Workspace + "," + window.Selector, cancellation).ConfigureAwait(false);
                    else if (!one.WasFloating)
                        await Dispatch(lua.Value ? "hl.dsp.window.float({action=\"disable\"," + at + "})" : "settiled " + window.Selector, cancellation).ConfigureAwait(false);
                    else
                    {
                        await Dispatch(lua.Value ? "hl.dsp.window.resize({x=" + (int)one.Before.Width + ",y=" + (int)one.Before.Height + ",relative=false," + at + "})" : "resizewindowpixel exact " + (int)one.Before.Width + " " + (int)one.Before.Height + "," + window.Selector, cancellation).ConfigureAwait(false);
                        await Dispatch(lua.Value ? "hl.dsp.window.move({x=" + (int)one.Before.X + ",y=" + (int)one.Before.Y + ",relative=false," + at + "})" : "movewindowpixel exact " + (int)one.Before.X + " " + (int)one.Before.Y + "," + window.Selector, cancellation).ConfigureAwait(false);
                    }
                    restored++;
                }
                catch (InvalidOperationException) { }
            }
            return restored;
        }

        internal bool Nudge(long address, int dx) => NudgeAsync(address, dx, CancellationToken.None).GetAwaiter().GetResult();

        internal async Task<bool> NudgeAsync(long address, int dx, CancellationToken cancellation)
        {
            await EnsureDialect(cancellation).ConfigureAwait(false);
            HyprlandSnapshot snapshot = await CaptureSnapshotAsync(cancellation).ConfigureAwait(false);
            HyprlandWindow window = snapshot.Windows.FirstOrDefault(w => w.Address == address);
            if (window == null || !window.Floating) return false;
            await Dispatch(lua.Value ? "hl.dsp.window.move({x=" + dx + ",y=0,relative=true,window=\"" + window.Selector + "\"})" : "movewindowpixel " + dx + " 0," + window.Selector, cancellation).ConfigureAwait(false);
            return true;
        }
    }
}
