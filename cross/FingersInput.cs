using System;
using System.Linq;
using System.Threading;

namespace CapriDesktop
{
    internal sealed class FingersInput : IComputerInput
    {
        private readonly Func<string> problem;
        private readonly Action<double, double, Func<bool>> moveTo;
        private readonly Action<string, int, Func<bool>> click;
        private readonly Action<double, double, double, double, Func<bool>> drag;
        private readonly Action<int, Func<bool>> scroll;
        private readonly Func<string, Func<bool>, bool> keys;
        private readonly Func<string, Func<bool>, bool> type;
        private readonly Func<ComputerRect> desktopBounds;
        private readonly bool trackChores;
        private readonly object gate = new object();
        private double lastX = double.NaN, lastY = double.NaN;

        internal FingersInput(
            Func<string> problem = null,
            Action<double, double, Func<bool>> moveTo = null,
            Action<string, int, Func<bool>> click = null,
            Action<double, double, double, double, Func<bool>> drag = null,
            Action<int, Func<bool>> scroll = null,
            Func<string, Func<bool>, bool> keys = null,
            Func<string, Func<bool>, bool> type = null,
            Func<ComputerRect> desktopBounds = null)
        {
            this.problem = problem ?? (() => Fingers.Problem);
            this.moveTo = moveTo ?? Fingers.MoveTo;
            this.click = click ?? Fingers.Click;
            this.drag = drag ?? Fingers.Drag;
            this.scroll = scroll ?? Fingers.Scroll;
            this.keys = keys ?? Fingers.Keys;
            this.type = type ?? Fingers.Type;
            this.desktopBounds = desktopBounds;
            trackChores = moveTo == null;
        }

        internal double LastX { get { lock (gate) return lastX; } }
        internal double LastY { get { lock (gate) return lastY; } }

        internal static (double X, double Y) Normalize(int x, int y, ComputerRect desktop)
        {
            if (desktop.Width <= 0 || desktop.Height <= 0)
                throw new InvalidOperationException("The desktop geometry is unavailable for virtual input.");
            double nx = desktop.Width <= 1 ? 0 : Math.Clamp((double)(x - desktop.X) / (desktop.Width - 1), 0, 1);
            double ny = desktop.Height <= 1 ? 0 : Math.Clamp((double)(y - desktop.Y) / (desktop.Height - 1), 0, 1);
            return (nx, ny);
        }

        private void Record(double x, double y)
        {
            lock (gate) { lastX = x; lastY = y; }
        }

        public void Execute(ComputerAction action, ComputerFrame frame, IComputerDesktop desktop, Action<double, double> guard, CancellationToken token, Action<double, double> completed = null)
        {
            if (action == null || frame == null || frame.Source == null)
                throw new InvalidOperationException("The input request is missing its frame binding.");
            string trouble = problem();
            if (trouble != null) throw new InvalidOperationException(trouble);
            token.ThrowIfCancellationRequested();
            if (action.Action != "click" && action.Action != "double_click" && action.Action != "drag" && action.Action != "scroll" && action.Action != "type" && action.Action != "press")
                throw new InvalidOperationException("The model proposed an unsupported action.");
            if (action.Action == "type" && (string.IsNullOrEmpty(action.Text) || action.Text.EnumerateRunes().Count() > 512 || action.Text.Contains('\0')))
                throw new InvalidOperationException("The text exceeds the native input limit.");
            if (action.Action == "press" && !ComputerAction.AllowedKeys.Contains((action.Keys ?? "").ToUpperInvariant()))
                throw new InvalidOperationException("That key combination is not available for native jobs.");
            if (action.Action == "scroll" && (action.Amount == 0 || Math.Abs((long)action.Amount) > 300))
                throw new InvalidOperationException("The scroll exceeds its limit.");
            if ((action.Action == "click" || action.Action == "double_click") && action.Button != "left" && action.Button != "right")
                throw new InvalidOperationException("The model proposed an unsupported button.");

            double px = frame.Source.PointerX, py = frame.Source.PointerY;
            guard(px, py);
            Func<bool> current = () => !token.IsCancellationRequested;
            ComputerRect bounds = desktopBounds != null ? desktopBounds() : frame.Source.Output.Area;

            if (action.Action == "click" || action.Action == "double_click" || action.Action == "drag" || action.Action == "scroll")
            {
                (int x, int y) = frame.ToLogical(action.X, action.Y);
                if (!frame.Source.Target.Area.Contains(x, y))
                    throw new InvalidOperationException("The proposed point is outside the bound target window.");
                int endX = x, endY = y;
                if (action.Action == "drag")
                {
                    (endX, endY) = frame.ToLogical(action.EndX, action.EndY);
                    if (!frame.Source.Target.Area.Contains(endX, endY))
                        throw new InvalidOperationException("The drag must stay inside the bound target window.");
                }
                if (trackChores) Chores.Track(x, y);
                (double nx, double ny) = Normalize(x, y, bounds);
                moveTo(nx, ny, current);
                Record(x, y);
                px = x; py = y;
                guard(px, py);

                if (action.Action == "scroll") scroll(action.Amount, current);
                else if (action.Action == "drag")
                {
                    (double tx, double ty) = Normalize(endX, endY, bounds);
                    drag(nx, ny, tx, ty, current);
                    Record(endX, endY);
                    px = endX; py = endY;
                }
                else click(action.Button, action.Action == "double_click" ? 2 : 1, current);
            }
            else if (action.Action == "press")
            {
                if (!keys(action.Keys, current))
                    throw new InvalidOperationException("That key combination couldn't be delivered.");
            }
            else
            {
                if (!type(action.Text, current))
                    throw new InvalidOperationException("The text couldn't be typed.");
            }
            token.ThrowIfCancellationRequested();
            (completed ?? guard)(px, py);
        }
    }
}
