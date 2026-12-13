using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    internal struct BlockPoint : IEquatable<BlockPoint>
    {
        internal readonly int X, Y, Z;

        internal BlockPoint(int x, int y, int z) { X = x; Y = y; Z = z; }
        public bool Equals(BlockPoint other) { return X == other.X && Y == other.Y && Z == other.Z; }
        public override bool Equals(object other) { return other is BlockPoint && Equals((BlockPoint)other); }
        public override int GetHashCode() { unchecked { return (X * 397 ^ Y) * 397 ^ Z; } }
        public override string ToString() { return string.Format(CultureInfo.InvariantCulture, "{0}, {1}, {2}", X, Y, Z); }
        internal BlockPoint Plus(BlockPoint other) { return new BlockPoint(X + other.X, Y + other.Y, Z + other.Z); }
        internal bool Fits(BlockPoint size) { return X >= 0 && Y >= 0 && Z >= 0 && X < size.X && Y < size.Y && Z < size.Z; }
    }

    internal sealed class BlockCell
    {
        internal readonly BlockPoint At;
        internal readonly string Material;
        internal readonly int Facing;

        internal BlockCell(BlockPoint at, string material, int facing) { At = at; Material = material; Facing = facing; }
    }

    internal sealed class BlockBlueprint
    {
        internal const int Extent = 64, Most = 4096, FileMost = 1024 * 1024;
        internal static readonly BlockPoint Plot = new BlockPoint(Extent, Extent, Extent);
        private static readonly Regex MaterialKey = new Regex(@"\A[a-z0-9][a-z0-9_-]{0,71}\z", RegexOptions.CultureInvariant);
        private static readonly HashSet<string> GeometryKeys = new HashSet<string>(new[] { "name", "kind", "size", "icon", "version", "cells", "bits", "joints", "slots", "zones" }, StringComparer.Ordinal);
        private static readonly int[,] Facings = MakeFacings();
        internal readonly string Name, Kind, Icon;
        internal readonly BlockPoint Size;
        internal readonly IList<BlockCell> Cells;

        private BlockBlueprint(string name, string kind, string icon, BlockPoint size, List<BlockCell> cells)
        {
            Name = name; Kind = kind; Icon = icon; Size = size; Cells = cells.AsReadOnly();
        }

        internal static bool Material(string name) { return name != null && name != "air" && name != "bp_floor" && MaterialKey.IsMatch(name); }

        internal static BlockBlueprint Capture(string name, IEnumerable<BlockCell> blocks)
        {
            List<BlockCell> cells = new List<BlockCell>(blocks);
            if (cells.Count == 0) throw new FormatException("Place at least one block before saving a blueprint.");
            int x0 = Extent, y0 = Extent, z0 = Extent, x1 = 0, y1 = 0, z1 = 0;
            foreach (BlockCell cell in cells)
            {
                x0 = Math.Min(x0, cell.At.X); y0 = Math.Min(y0, cell.At.Y); z0 = Math.Min(z0, cell.At.Z);
                x1 = Math.Max(x1, cell.At.X); y1 = Math.Max(y1, cell.At.Y); z1 = Math.Max(z1, cell.At.Z);
            }
            BlockPoint low = new BlockPoint(-x0, -y0, -z0);
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            List<BlockCell> relative = new List<BlockCell>();
            foreach (BlockCell cell in cells)
            {
                int count;
                counts.TryGetValue(cell.Material, out count);
                counts[cell.Material] = count + 1;
                relative.Add(new BlockCell(cell.At.Plus(low), cell.Material, cell.Facing));
            }
            relative.Sort(delegate(BlockCell a, BlockCell b)
            {
                int parent = a.At.Y.CompareTo(b.At.Y);
                if (parent == 0) parent = a.At.Z.CompareTo(b.At.Z);
                return parent == 0 ? a.At.X.CompareTo(b.At.X) : parent;
            });
            string icon = relative[0].Material;
            foreach (BlockCell cell in relative) if (counts[cell.Material] > counts[icon]) icon = cell.Material;
            return new BlockBlueprint(NameOf(name), "Build", icon, new BlockPoint(x1 - x0 + 1, y1 - y0 + 1, z1 - z0 + 1), relative);
        }

        private static string NameOf(object value)
        {
            string name = value as string;
            if (string.IsNullOrWhiteSpace(name) || name.Length > 96) throw new FormatException("Blueprint names must be 1 to 96 characters.");
            foreach (char c in name)
            {
                UnicodeCategory category = char.GetUnicodeCategory(c);
                if (category == UnicodeCategory.Control || category == UnicodeCategory.Format || category == UnicodeCategory.LineSeparator || category == UnicodeCategory.ParagraphSeparator)
                    throw new FormatException("The blueprint name contains a hidden or control character.");
            }
            return name.Trim();
        }

        internal static BlockBlueprint Read(string file)
        {
            UTF8Encoding utf8 = new UTF8Encoding(false, true);
            using (FileStream input = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (input.Length > FileMost) throw new FormatException("Blueprint files can be up to 1 MB.");
                byte[] bytes = new byte[(int)input.Length];
                int at = 0;
                while (at < bytes.Length)
                {
                    int count = input.Read(bytes, at, bytes.Length - at);
                    if (count == 0) throw new IOException("The blueprint changed while it was being read.");
                    at += count;
                }
                if (input.ReadByte() != -1) throw new IOException("The blueprint changed while it was being read.");
                try { return Parse(utf8.GetString(bytes)); }
                catch (DecoderFallbackException) { throw new FormatException("The blueprint file must be UTF-8 JSON."); }
            }
        }

        internal static BlockBlueprint Parse(string json)
        {
            if (json == null || json.Length > FileMost) throw new FormatException("Blueprint files can be up to 1 MB.");
            Dictionary<string, object> data;
            try { data = PluginJson.Parse(json, true) as Dictionary<string, object>; }
            catch (FormatException) { throw new FormatException("That file contains invalid blueprint JSON."); }
            if (data == null || !data.ContainsKey("version") || Number(data["version"], 1, 1) != 1) throw new FormatException("This requires a Block placer version 1 blueprint.");
            foreach (string key in data.Keys)
                if (!GeometryKeys.Contains(key)) throw new FormatException("This blueprint contains unsupported properties.");
            foreach (string key in new[] { "bits", "joints", "slots", "zones" })
            {
                object value;
                if (!data.TryGetValue(key, out value)) continue;
                List<object> extra = value as List<object>;
                if (extra == null || extra.Count != 0) throw new FormatException("This version supports whole blocks. Mini-cubes and rigged pieces require DesktopNeon.");
            }
            string name = NameOf(PluginJson.Get(data, "name"));
            object kindValue = PluginJson.Get(data, "kind");
            string kind = kindValue == null ? "Build" : NameOf(kindValue);
            string icon = PluginJson.Str(data, "icon");
            List<object> sizeValues = PluginJson.Get(data, "size") as List<object>;
            if (sizeValues == null || sizeValues.Count != 3) throw new FormatException("The blueprint needs a width, height and depth.");
            BlockPoint size = PointOf(sizeValues, 1, Extent);
            List<object> rows = PluginJson.Get(data, "cells") as List<object>;
            if (rows == null || rows.Count == 0 || rows.Count > Most) throw new FormatException("A blueprint must contain 1 to " + Most + " whole blocks.");
            List<BlockCell> cells = new List<BlockCell>(rows.Count);
            HashSet<BlockPoint> placed = new HashSet<BlockPoint>();
            foreach (object item in rows)
            {
                List<object> row = item as List<object>;
                if (row == null || row.Count != 5) throw new FormatException("Every block needs a position, material and facing.");
                BlockPoint point = PointOf(row, 0, Extent - 1);
                string material = row[3] as string;
                int face = Number(row[4], 0, 23);
                if (!point.Fits(size) || !Material(material) || !placed.Add(point)) throw new FormatException("The blueprint has a duplicate block or an invalid position or material.");
                cells.Add(new BlockCell(point, material, face));
            }
            return new BlockBlueprint(name, kind, Material(icon) ? icon : cells[0].Material, size, cells);
        }

        private static BlockPoint PointOf(List<object> values, int low, int high)
        {
            return new BlockPoint(Number(values[0], low, high), Number(values[1], low, high), Number(values[2], low, high));
        }

        private static int Number(object value, int low, int high)
        {
            if (!(value is double)) throw new FormatException("A blueprint number is missing or invalid.");
            double number = (double)value;
            if (double.IsNaN(number) || number < low || number > high || number != Math.Truncate(number)) throw new FormatException("A blueprint number is outside the supported range.");
            return (int)number;
        }

        internal string Json()
        {
            List<object> rows = new List<object>(Cells.Count);
            foreach (BlockCell cell in Cells) rows.Add(new object[] { cell.At.X, cell.At.Y, cell.At.Z, cell.Material, cell.Facing });
            return PluginJson.Write(new Dictionary<string, object>
            {
                { "name", Name }, { "kind", Kind }, { "version", 1 }, { "size", new[] { Size.X, Size.Y, Size.Z } },
                { "icon", Icon }, { "cells", rows }, { "bits", new object[0] }
            });
        }

        internal void Save(string file, bool replace)
        {
            Write(file, replace, Json());
        }

        internal static void Write(string file, bool replace, string content)
        {
            string target = Path.GetFullPath(file);
            string temp = Path.Combine(Path.GetDirectoryName(target), ".capri-blueprint-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (FileStream stream = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = new UTF8Encoding(false, true).GetBytes(content);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (replace) File.Replace(temp, target, null);
                else File.Move(temp, target);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal BlockPoint TurnedSize(int turn) { return (turn & 1) == 0 ? Size : new BlockPoint(Size.Z, Size.Y, Size.X); }

        internal BlockBlueprint Turn(int turn)
        {
            return turn == 0 ? this : new BlockBlueprint(Name, Kind, Icon, TurnedSize(turn), At(new BlockPoint(0, 0, 0), turn));
        }

        internal List<BlockCell> At(BlockPoint origin, int turn)
        {
            List<BlockCell> placed = new List<BlockCell>(Cells.Count);
            foreach (BlockCell cell in Cells)
            {
                BlockPoint p = cell.At, at;
                switch (turn)
                {
                    case 1: at = new BlockPoint(p.Z, p.Y, Size.X - 1 - p.X); break;
                    case 2: at = new BlockPoint(Size.X - 1 - p.X, p.Y, Size.Z - 1 - p.Z); break;
                    case 3: at = new BlockPoint(Size.Z - 1 - p.Z, p.Y, p.X); break;
                    default: at = p; break;
                }
                placed.Add(new BlockCell(at.Plus(origin), cell.Material, Facings[turn, cell.Facing]));
            }
            return placed;
        }

        private static int[,] MakeFacings()
        {
            int[,] result = new int[4, 24];
            BlockPoint right = new BlockPoint(1, 0, 0), up = new BlockPoint(0, 1, 0);
            for (int turn = 0; turn < 4; turn++)
                for (int face = 0; face < 24; face++)
                    for (int candidate = 0; candidate < 24; candidate++)
                        if (Turn(turn, Turn(face, right)).Equals(Turn(candidate, right)) && Turn(turn, Turn(face, up)).Equals(Turn(candidate, up)))
                        { result[turn, face] = candidate; break; }
            return result;
        }

        private static BlockPoint Turn(int face, BlockPoint p)
        {
            switch (face / 6)
            {
                case 1: p = new BlockPoint(-p.Y, p.X, p.Z); break;
                case 2: p = new BlockPoint(-p.X, -p.Y, p.Z); break;
                case 3: p = new BlockPoint(p.Y, -p.X, p.Z); break;
            }
            switch (face % 6)
            {
                case 1: return new BlockPoint(p.Z, p.Y, -p.X);
                case 2: return new BlockPoint(-p.X, p.Y, -p.Z);
                case 3: return new BlockPoint(-p.Z, p.Y, p.X);
                case 4: return new BlockPoint(p.X, p.Z, -p.Y);
                case 5: return new BlockPoint(p.X, -p.Z, p.Y);
                default: return p;
            }
        }
    }

    internal sealed class BlockPlot
    {
        private readonly Dictionary<BlockPoint, BlockCell> blocks = new Dictionary<BlockPoint, BlockCell>();
        private readonly Dictionary<BlockPoint, BlockCell> recording = new Dictionary<BlockPoint, BlockCell>();
        internal bool Recording { get; private set; }
        internal int Recorded { get { return recording.Count; } }
        internal int Count { get { return blocks.Count; } }
        internal IEnumerable<BlockCell> Cells { get { return blocks.Values; } }

        internal bool MatchesRecording()
        {
            if (recording.Count != blocks.Count) return false;
            foreach (BlockCell recorded in recording.Values)
            {
                BlockCell built = Get(recorded.At);
                if (built == null || built.Material != recorded.Material || built.Facing != recorded.Facing) return false;
            }
            return true;
        }

        internal BlockCell Get(BlockPoint point) { BlockCell cell; return blocks.TryGetValue(point, out cell) ? cell : null; }
        internal void Start() { recording.Clear(); Recording = true; }
        internal void Stop() { Recording = false; }

        internal BlockBlueprint Capture(string name, bool recorded)
        {
            return BlockBlueprint.Capture(name, recorded ? recording.Values : blocks.Values);
        }

        internal bool Put(BlockPoint point, string material)
        {
            if (!point.Fits(BlockBlueprint.Plot) || !BlockBlueprint.Material(material) || Get(point) != null || Count >= BlockBlueprint.Most) return false;
            Add(new BlockCell(point, material, 0));
            return true;
        }

        private void Add(BlockCell cell)
        {
            blocks.Add(cell.At, cell);
            if (Recording) recording[cell.At] = cell;
        }

        internal bool Remove(BlockPoint point)
        {
            if (!blocks.Remove(point)) return false;
            if (Recording) recording.Remove(point);
            return true;
        }

        internal string Refusal(BlockBlueprint blueprint, BlockPoint at, int turn, IList<BlockCell> placed)
        {
            BlockPoint size = blueprint.TurnedSize(turn);
            if (!at.Fits(BlockBlueprint.Plot) || !at.Plus(size).Plus(new BlockPoint(-1, -1, -1)).Fits(BlockBlueprint.Plot)) return "That position puts part of the blueprint outside the plot.";
            if (Count + placed.Count > BlockBlueprint.Most) return "The plot can hold up to " + BlockBlueprint.Most + " blocks.";
            foreach (BlockCell cell in placed) if (Get(cell.At) != null) return "That position overlaps a block at " + cell.At + ".";
            return null;
        }

        internal string Place(BlockBlueprint blueprint, BlockPoint at, int turn)
        {
            List<BlockCell> placed = blueprint.At(at, turn);
            string why = Refusal(blueprint, at, turn, placed);
            if (why != null) return why;
            foreach (BlockCell cell in placed) Add(cell);
            return null;
        }

        internal BlockCell Obstruction(BlockPoint from, BlockPoint to)
        {
            int dx = to.X - from.X, dy = to.Y - from.Y, dz = to.Z - from.Z;
            int steps = (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy + dz * dz) * 4);
            for (int i = 1; i < steps; i++)
            {
                double t = (double)i / steps;
                BlockPoint at = new BlockPoint((int)Math.Floor(from.X + 0.5 + dx * t), (int)Math.Floor(from.Y + 0.5 + dy * t), (int)Math.Floor(from.Z + 0.5 + dz * t));
                if (at.Equals(from) || at.Equals(to)) continue;
                BlockCell cell = Get(at);
                if (cell != null && cell.Material != "glass" && cell.Material != "water" && cell.Material != "level") return cell;
            }
            return null;
        }
    }
}
