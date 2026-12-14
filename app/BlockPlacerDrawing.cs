using System;
using System.Collections.Generic;
using System.Drawing;
#if CROSS
using CapriDesktop.Gdi;
#else
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
#endif

namespace CapriDesktop
{
    internal static class BlockMosaic
    {
        internal const int Side = 16;

        internal static BlockBlueprint Make(Bitmap source)
        {
            double scale = Math.Min(1, (double)Side / Math.Max(source.Width, source.Height));
            int width = Math.Max(1, (int)Math.Round(source.Width * scale));
            int height = Math.Max(1, (int)Math.Round(source.Height * scale));
            List<BlockCell> cells = new List<BlockCell>(width * height);
            using (Bitmap mini = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            {
                using (Graphics draw = Graphics.FromImage(mini))
                using (ImageAttributes edges = new ImageAttributes())
                {
                    edges.SetWrapMode(WrapMode.TileFlipXY);
                    draw.CompositingMode = CompositingMode.SourceCopy;
                    draw.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    draw.PixelOffsetMode = PixelOffsetMode.Half;
                    draw.DrawImage(source, new Rectangle(0, 0, width, height), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, edges);
                }
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        Color pixel = mini.GetPixel(x, y);
                        if (pixel.A < 128) continue;
                        cells.Add(new BlockCell(new BlockPoint(x, height - 1 - y, 0), Nearest(pixel), 0));
                    }
            }
            if (cells.Count == 0) throw new FormatException("This image is fully transparent at the mosaic size.");
            return BlockBlueprint.Capture("Picture mosaic", cells);
        }

        private static string Nearest(Color pixel)
        {
            string chosen = null;
            int best = int.MaxValue;
            foreach (string material in BlockPlacerWindow.Materials)
            {
                Color block = BlockPreview.ColorOf(material);
                int r = pixel.R - block.R, g = pixel.G - block.G, b = pixel.B - block.B;
                int distance = 30 * r * r + 59 * g * g + 11 * b * b;
                if (distance < best) { chosen = material; best = distance; }
            }
            return chosen;
        }
    }

#if !CROSS
    internal sealed class BlockGrid : Control
    {
        private const int Shown = 16;
        private readonly Action<BlockPoint> select;
        private readonly Action add, remove, eye;
        private BlockPlot plot;
        private BlockPoint at;
        private BlockPoint? viewpoint, blocked;
        private readonly HashSet<BlockPoint> shadow = new HashSet<BlockPoint>();
        private bool overlap;
        private int left, top;

        internal BlockGrid(Action<BlockPoint> select, Action add, Action remove, Action eye)
        {
            this.select = select; this.add = add; this.remove = remove; this.eye = eye;
            AccessibleName = "Build grid";
            AccessibleRole = AccessibleRole.Pane;
            TabStop = true;
            BackColor = CityLook.Field;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        }

        internal void UpdatePlot(BlockPlot plot, BlockPoint point, BlockPoint? from, BlockCell wall, List<BlockCell> ghost, bool overlap)
        {
            this.plot = plot; at = point; viewpoint = from; blocked = wall == null ? (BlockPoint?)null : wall.At; this.overlap = overlap;
            if (at.X < left) left = at.X;
            if (at.X >= left + Shown) left = at.X - Shown + 1;
            if (at.Z < top) top = at.Z;
            if (at.Z >= top + Shown) top = at.Z - Shown + 1;
            shadow.Clear();
            if (ghost != null) foreach (BlockCell cell in ghost) if (cell.At.Y == at.Y) shadow.Add(cell.At);
            BlockCell hit = plot.Get(at);
            AccessibleDescription = "Selected " + at + ", " + (hit == null ? "empty" : hit.Material.Replace('_', ' ')) + ". Use arrows to move, Page Up and Page Down for layers, Enter to add, Delete to remove, and V to set the viewpoint.";
            AccessibilityNotifyClients(AccessibleEvents.DescriptionChange, -1);
            Invalidate();
        }

        private RectangleF Area()
        {
            float wide = Math.Max(1, Math.Min(ClientSize.Width - 42, ClientSize.Height - 36));
            return new RectangleF((ClientSize.Width - wide) / 2 + 9, (ClientSize.Height - wide) / 2 + 8, wide, wide);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (plot == null) return;
            Graphics draw = e.Graphics;
            RectangleF area = Area();
            float step = area.Width / Shown;
            using (Pen rule = new Pen(CityLook.Rule))
            using (Pen current = new Pen(CityLook.Cyan, 2))
            using (Pen line = new Pen(blocked.HasValue ? CityLook.Hot : CityLook.Cyan, 2) { DashStyle = DashStyle.Dash })
            using (Brush ghost = new SolidBrush(Color.FromArgb(112, overlap ? CityLook.Hot : CityLook.Cyan)))
            using (Brush ink = new SolidBrush(CityLook.White))
            using (Brush wall = new SolidBrush(CityLook.Hot))
            using (Brush sight = new SolidBrush(CityLook.Cyan))
            {
                for (int z = top; z < top + Shown; z++)
                    for (int x = left; x < left + Shown; x++)
                    {
                        BlockPoint point = new BlockPoint(x, at.Y, z);
                        RectangleF box = Tile(area, step, point);
                        BlockCell cell = plot.Get(point);
                        if (cell != null) using (Brush fill = new SolidBrush(BlockPreview.ColorOf(cell.Material))) draw.FillRectangle(fill, box);
                        if (shadow.Contains(point)) draw.FillRectangle(ghost, box);
                        draw.DrawRectangle(rule, box.X, box.Y, box.Width, box.Height);
                    }
                for (int i = 0; i < Shown; i += 4)
                {
                    draw.DrawString((left + i).ToString(), Font, ink, area.X + i * step, area.Y - Font.Height - 2);
                    draw.DrawString((top + i).ToString(), Font, ink, area.X - 25, area.Y + i * step);
                }
                if (viewpoint.HasValue)
                {
                    RectangleF source = Tile(area, step, viewpoint.Value), target = Tile(area, step, at);
                    GraphicsState state = draw.Save();
                    draw.SetClip(area);
                    draw.DrawLine(line, Middle(source), Middle(target));
                    draw.FillEllipse(sight, source.X + step * .24f, source.Y + step * .24f, step * .52f, step * .52f);
                    if (blocked.HasValue)
                    {
                        RectangleF stop = Tile(area, step, blocked.Value);
                        draw.FillEllipse(wall, stop.X + step * .24f, stop.Y + step * .24f, step * .52f, step * .52f);
                    }
                    draw.Restore(state);
                }
                RectangleF selected = Tile(area, step, at);
                draw.DrawRectangle(current, selected.X + 1, selected.Y + 1, selected.Width - 2, selected.Height - 2);
                if (Focused) ControlPaint.DrawFocusRectangle(draw, new Rectangle(2, 2, Width - 4, Height - 4), CityLook.White, BackColor);
            }
        }

        private RectangleF Tile(RectangleF area, float step, BlockPoint point) { return new RectangleF(area.X + (point.X - left) * step, area.Y + (point.Z - top) * step, step, step); }
        private static PointF Middle(RectangleF rect) { return new PointF(rect.X + rect.Width / 2, rect.Y + rect.Height / 2); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            RectangleF area = Area();
            if (!area.Contains(e.Location)) return;
            int x = left + (int)((e.X - area.X) / (area.Width / Shown)), z = top + (int)((e.Y - area.Y) / (area.Height / Shown));
            select(new BlockPoint(x, at.Y, z));
        }

        protected override bool IsInputKey(Keys key)
        {
            switch (key)
            {
                case Keys.Up: case Keys.Down: case Keys.Left: case Keys.Right: case Keys.PageUp: case Keys.PageDown: case Keys.Enter: return true;
                default: return base.IsInputKey(key);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Modifiers != Keys.None) return;
            switch (e.KeyCode)
            {
                case Keys.Up: select(at.Plus(new BlockPoint(0, 0, -1))); break;
                case Keys.Down: select(at.Plus(new BlockPoint(0, 0, 1))); break;
                case Keys.Left: select(at.Plus(new BlockPoint(-1, 0, 0))); break;
                case Keys.Right: select(at.Plus(new BlockPoint(1, 0, 0))); break;
                case Keys.PageUp: select(at.Plus(new BlockPoint(0, 1, 0))); break;
                case Keys.PageDown: select(at.Plus(new BlockPoint(0, -1, 0))); break;
                case Keys.Enter: add(); break;
                case Keys.Delete: remove(); break;
                case Keys.V: eye(); break;
                default: return;
            }
            e.SuppressKeyPress = true;
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    internal sealed class BlockPreview : Control
    {
        private static readonly Dictionary<string, Color> Colors = new Dictionary<string, Color>(StringComparer.Ordinal)
        {
            { "stone", Color.FromArgb(152, 156, 171) }, { "planks", Color.FromArgb(196, 138, 80) }, { "brick", Color.FromArgb(171, 81, 68) },
            { "glass", Color.FromArgb(143, 219, 235) }, { "grass", Color.FromArgb(120, 151, 74) }, { "dirt", Color.FromArgb(134, 93, 65) },
            { "sand", Color.FromArgb(214, 186, 129) }, { "snow", Color.FromArgb(229, 239, 243) }, { "water", Color.FromArgb(61, 154, 190) },
            { "log", Color.FromArgb(122, 83, 50) }, { "leaves", Color.FromArgb(75, 130, 61) }
        };
        private static readonly BlockPoint Across = new BlockPoint(1, 0, 0), Up = new BlockPoint(0, 1, 0), Front = new BlockPoint(0, 0, 1);
        private readonly List<BlockCell> cells = new List<BlockCell>();
        private readonly HashSet<BlockPoint> occupied = new HashSet<BlockPoint>();
        private RectangleF range;

        internal BlockPreview()
        {
            BackColor = CityLook.Field;
            AccessibleName = "Isometric block preview";
            AccessibleRole = AccessibleRole.Graphic;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        internal void SetCells(IEnumerable<BlockCell> source)
        {
            cells.Clear(); occupied.Clear();
            cells.AddRange(source);
            float minX = float.PositiveInfinity, minY = minX, maxX = float.NegativeInfinity, maxY = maxX;
            foreach (BlockCell cell in cells)
            {
                occupied.Add(cell.At);
                PointF p = Project(cell.At);
                minX = Math.Min(p.X - 1, minX); maxX = Math.Max(p.X + 1, maxX);
                minY = Math.Min(p.Y - 1, minY); maxY = Math.Max(p.Y + 1, maxY);
            }
            cells.Sort(delegate(BlockCell a, BlockCell b) { return Depth(a.At).CompareTo(Depth(b.At)); });
            range = cells.Count == 0 ? RectangleF.Empty : RectangleF.FromLTRB(minX, minY, maxX, maxY);
            Invalidate();
        }

        private static int Depth(BlockPoint point) { return point.X + point.Y + point.Z; }
        private static PointF Project(BlockPoint point) { return new PointF(point.X - point.Z, (point.X + point.Z) * .52f - point.Y); }
        internal static Color ColorOf(string name) { Color color; return Colors.TryGetValue(name, out color) ? color : Color.FromArgb(139, 129, 152); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics draw = e.Graphics;
            if (cells.Count == 0)
            {
                TextRenderer.DrawText(draw, "No blocks yet", Font, ClientRectangle, CityLook.Faint, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            float scale = Math.Min(55, Math.Max(1, Math.Min((Width - 20) / range.Width, (Height - 20) / range.Height)));
            PointF shift = new PointF((Width - range.Width * scale) / 2 - range.Left * scale, (Height - range.Height * scale) / 2 - range.Top * scale);
            if (scale > 11) draw.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen edge = new Pen(BackColor, 0.8f))
            using (SolidBrush brush = new SolidBrush(Color.Black))
                foreach (BlockCell cell in cells)
                {
                    Color color = ColorOf(cell.Material);
                    BlockPoint p = cell.At;
                    if (!occupied.Contains(p.Plus(Across))) Face(draw, brush, edge, Shade(color, .64), p.Plus(Across), Front, Up, scale, shift);
                    if (!occupied.Contains(p.Plus(Front))) Face(draw, brush, edge, Shade(color, .8), p.Plus(Front), Across, Up, scale, shift);
                    if (!occupied.Contains(p.Plus(Up))) Face(draw, brush, edge, color, p.Plus(Up), Across, Front, scale, shift);
                }
        }

        private static Color Shade(Color color, double amount) { return Color.FromArgb((int)(color.R * amount), (int)(color.G * amount), (int)(color.B * amount)); }

        private static void Face(Graphics draw, SolidBrush brush, Pen edge, Color color, BlockPoint p, BlockPoint across, BlockPoint down, float scale, PointF shift)
        {
            PointF[] face = { Project(p), Project(p.Plus(across)), Project(p.Plus(across).Plus(down)), Project(p.Plus(down)) };
            for (int i = 0; i < face.Length; i++) face[i] = new PointF(face[i].X * scale + shift.X, face[i].Y * scale + shift.Y);
            brush.Color = color;
            draw.FillPolygon(brush, face);
            if (scale > 7) draw.DrawPolygon(edge, face);
        }
    }
#endif
}
