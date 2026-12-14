using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CapriDesktop
{
    internal sealed class ControlType
    {
        internal readonly string Name;
        private ControlType(string name) { Name = name; }
        internal static readonly ControlType Button = new ControlType("button"), SplitButton = new ControlType("split button"), CheckBox = new ControlType("check box"), RadioButton = new ControlType("radio button"), ComboBox = new ControlType("combo box"), Edit = new ControlType("edit"), Hyperlink = new ControlType("link"), ListItem = new ControlType("list item"), MenuItem = new ControlType("menu item"), TabItem = new ControlType("tab"), TreeItem = new ControlType("tree item"), DataItem = new ControlType("data item"), Slider = new ControlType("slider"), Spinner = new ControlType("spinner"), Text = new ControlType("text");
    }

    internal sealed class ReadWord
    {
        internal string Text;
        internal Rectangle Box;
        internal List<ReadWord> Parts;
    }

    internal sealed class ScanFront
    {
        internal string Program = "", Title = "";
        internal int Pid;
        internal Rectangle Frame;
    }

    internal static partial class Scanner
    {
        internal const int Wait = 4000;
        private static readonly HashSet<string> Wordy = new HashSet<string> { "label", "static", "heading", "paragraph", "text", "caption", "status bar" };

        internal static Func<string> Spi = delegate { return Run(ReadScript, Environment.ProcessId.ToString()); };
        internal static Func<string, string, string, bool> FocusPath = delegate(string path, string role, string name) { return Run(FocusScript, path, role, name) == "ok\n"; };

        internal static ControlType KindOfRole(string role, bool editable)
        {
            switch (role)
            {
                case "push button": case "toggle button": case "button": return ControlType.Button;
                case "push button menu": case "split button": return ControlType.SplitButton;
                case "check box": return ControlType.CheckBox;
                case "radio button": return ControlType.RadioButton;
                case "combo box": return ControlType.ComboBox;
                case "entry": case "password text": case "spin button": return role == "spin button" ? ControlType.Spinner : ControlType.Edit;
                case "link": return ControlType.Hyperlink;
                case "list item": return ControlType.ListItem;
                case "menu item": case "check menu item": case "radio menu item": return ControlType.MenuItem;
                case "page tab": return ControlType.TabItem;
                case "tree item": return ControlType.TreeItem;
                case "table cell": return ControlType.DataItem;
                case "slider": return ControlType.Slider;
                case "text": case "terminal": return editable ? ControlType.Edit : ControlType.Text;
            }
            return Wordy.Contains(role) ? ControlType.Text : null;
        }

        internal static string KeysOf(string binding)
        {
            string picked = "";
            foreach (string part in (binding ?? "").Split(';')) if (part.Trim().Length > 0) picked = part.Trim();
            if (picked.Length == 0) return "";
            string keys = Regex.Replace(picked, "<(Primary|Control|Ctrl)>", "Ctrl+", RegexOptions.IgnoreCase);
            keys = Regex.Replace(keys, "<Alt>|<Mod1>", "Alt+", RegexOptions.IgnoreCase);
            keys = Regex.Replace(keys, "<Shift>", "Shift+", RegexOptions.IgnoreCase);
            keys = Regex.Replace(keys, "<(Super|Meta|Mod4)>", "Super+", RegexOptions.IgnoreCase);
            keys = Regex.Replace(keys, "<[^>]*>", "");
            int last = keys.LastIndexOf('+');
            string key = last < 0 ? keys : keys.Substring(last + 1);
            if (key.Length == 1) keys = keys.Substring(0, keys.Length - 1) + key.ToUpperInvariant();
            return Cut(keys, 20);
        }

        internal static ScanFront Head(string output)
        {
            if (string.IsNullOrWhiteSpace(output)) return null;
            string first = output.Replace("\r", "").Split('\n')[0];
            try
            {
                using (JsonDocument parsed = JsonDocument.Parse(first))
                {
                    JsonElement head = parsed.RootElement;
                    ScanFront front = new ScanFront { Program = Text(head, "app"), Title = Text(head, "title") };
                    JsonElement pid;
                    if (head.TryGetProperty("pid", out pid) && pid.ValueKind == JsonValueKind.Number) front.Pid = pid.GetInt32();
                    front.Frame = BoxOf(head, "box");
                    return front;
                }
            }
            catch (JsonException) { return null; }
        }

        internal static List<ScanTag> ReadSpi(string output, Rectangle bounds, Rectangle seen, List<string> words)
        {
            List<ScanTag> found = new List<ScanTag>();
            ScanFront front = Head(output);
            if (front == null) return found;
            Point shift = front.Frame.X == 0 && front.Frame.Y == 0 && !bounds.IsEmpty ? bounds.Location : Point.Empty;
            Rectangle room = Rectangle.Intersect(bounds.IsEmpty ? new Rectangle(shift, front.Frame.Size) : bounds, seen);
            string[] lines = output.Replace("\r", "").Split('\n');
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0) continue;
                try
                {
                    using (JsonDocument parsed = JsonDocument.Parse(lines[i]))
                    {
                        JsonElement item = parsed.RootElement;
                        string role = Text(item, "r");
                        ControlType kind = KindOfRole(role, Flag(item, "ed"));
                        if (kind == null) continue;
                        Rectangle rect = BoxOf(item, "b");
                        if (rect.Width < 4 || rect.Height < 4) continue;
                        rect.Offset(shift);
                        Rectangle box = Rectangle.Intersect(rect, room);
                        if (box.Width < 4 || box.Height < 4) continue;
                        string name = Cut(Text(item, "n"), 200);
                        if (kind == ControlType.Text)
                        {
                            if (name.Length >= 2 && words.Count < WordsKept && !words.Contains(Cut(name, 160))) words.Add(Cut(name, 160));
                            continue;
                        }
                        if (Flag(item, "off")) continue;
                        string help = Cut(Text(item, "d"), LineLongest);
                        if (string.Equals(help, name, StringComparison.OrdinalIgnoreCase)) help = "";
                        if (name.Length == 0 && help.Length == 0) continue;
                        bool secret = role == "password text";
                        ScanTag tag = new ScanTag { Name = Cut(name.Length > 0 ? name : help, Longest), Does = name.Length > 0 ? help : "", Box = box, Focused = Flag(item, "f"), Secret = secret, Element = Text(item, "p") + "\n" + role + "\n" + Text(item, "n") };
                        tag.Kind = KindOf(kind, secret);
                        if (kind == ControlType.CheckBox) tag.Kind += Flag(item, "c") ? ", on" : ", off";
                        if (kind == ControlType.RadioButton && Flag(item, "c") || kind == ControlType.TabItem && Flag(item, "s")) tag.Kind += ", picked";
                        tag.Keys = KeysOf(Text(item, "k"));
                        tag.Score = Worth(tag, kind, bounds.IsEmpty ? room : bounds);
                        found.Add(tag);
                    }
                }
                catch (JsonException) { }
                catch (InvalidOperationException) { }
            }
            return found;
        }

        internal static bool Focus(ScanTag tag)
        {
            if (tag == null || string.IsNullOrEmpty(tag.Element)) return false;
            string[] parts = tag.Element.Split('\n');
            return parts.Length == 3 && Regex.IsMatch(parts[0], @"^\d+(\.\d+)*$") && FocusPath(parts[0], parts[1], parts[2]);
        }

        private static string Text(JsonElement item, string name)
        {
            JsonElement value;
            return item.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
        }

        private static bool Flag(JsonElement item, string name)
        {
            JsonElement value;
            return item.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number && value.GetInt32() != 0;
        }

        private static Rectangle BoxOf(JsonElement item, string name)
        {
            JsonElement value;
            if (!item.TryGetProperty(name, out value) || value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 4) return Rectangle.Empty;
            int[] n = new int[4];
            for (int i = 0; i < 4; i++) { JsonElement one = value[i]; if (one.ValueKind != JsonValueKind.Number) return Rectangle.Empty; n[i] = one.GetInt32(); }
            return new Rectangle(n[0], n[1], n[2], n[3]);
        }

        private static string Run(string script, params string[] args)
        {
            ProcessStartInfo start = new ProcessStartInfo("python3") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            start.ArgumentList.Add("-I");
            start.ArgumentList.Add("-c");
            start.ArgumentList.Add(script);
            foreach (string arg in args) start.ArgumentList.Add(arg ?? "");
            try
            {
                using (Process process = Process.Start(start))
                {
                    if (process == null) return null;
                    Task<string> output = process.StandardOutput.ReadToEndAsync();
                    process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(Wait))
                    {
                        try { process.Kill(); }
                        catch (Exception) { }
                        return null;
                    }
                    return process.ExitCode == 0 && output.Wait(500) ? output.Result : null;
                }
            }
            catch (System.ComponentModel.Win32Exception) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        internal const string ReadScript = """
import sys, json, time
try:
    import gi
    gi.require_version("Atspi", "2.0")
    from gi.repository import Atspi
except Exception:
    sys.exit(3)
skip = int(sys.argv[1]) if len(sys.argv) > 1 and sys.argv[1].isdigit() else -1
Atspi.set_timeout(700, 1500)
desktop = Atspi.get_desktop(0)
front = None
for i in range(desktop.get_child_count()):
    app = desktop.get_child_at_index(i)
    try:
        if app is None or app.get_process_id() == skip:
            continue
        for j in range(app.get_child_count()):
            frame = app.get_child_at_index(j)
            if frame is not None and frame.get_state_set().contains(Atspi.StateType.ACTIVE):
                front = (app, frame, str(i) + "." + str(j))
                break
    except Exception:
        continue
    if front:
        break
if not front:
    sys.exit(4)
app, root, where = front
def flat(text):
    return " ".join((text or "").replace("\t", " ").replace("￼", " ").split())
def box(node):
    try:
        e = Atspi.Component.get_extents(node, Atspi.CoordType.SCREEN)
        return [e.x, e.y, e.width, e.height]
    except Exception:
        return None
print(json.dumps({"app": flat(app.get_name()), "title": flat(root.get_name()), "pid": app.get_process_id(), "box": box(root) or [0, 0, 0, 0]}, ensure_ascii=False))
WORDY = {"label", "static", "heading", "paragraph", "text", "caption", "status bar"}
nodes, began = 0, time.monotonic()
stack = [(root, where)]
while stack and nodes < 2500 and time.monotonic() - began < 3.0:
    node, path = stack.pop()
    nodes += 1
    try:
        states = node.get_state_set()
        if node is not root and not states.contains(Atspi.StateType.SHOWING):
            continue
        role = node.get_role_name() or ""
        if node is not root:
            name = flat(node.get_name())
            editable = states.contains(Atspi.StateType.EDITABLE)
            item = {"r": role, "n": name[:200], "b": box(node), "p": path}
            if editable:
                item["ed"] = 1
            if not states.contains(Atspi.StateType.ENABLED) and not states.contains(Atspi.StateType.SENSITIVE):
                item["off"] = 1
            if states.contains(Atspi.StateType.FOCUSED):
                item["f"] = 1
            if states.contains(Atspi.StateType.CHECKED):
                item["c"] = 1
            if states.contains(Atspi.StateType.SELECTED):
                item["s"] = 1
            try:
                d = flat(node.get_description())
                if d:
                    item["d"] = d[:200]
            except Exception:
                pass
            try:
                if Atspi.Action.get_n_actions(node) > 0:
                    k = flat(Atspi.Action.get_key_binding(node, 0))
                    if k:
                        item["k"] = k[:60]
            except Exception:
                pass
            if role in WORDY and not editable and not name:
                try:
                    count = Atspi.Text.get_character_count(node)
                    item["n"] = flat(Atspi.Text.get_text(node, 0, min(count, 200)))[:200]
                except Exception:
                    pass
            if item["n"] or item.get("d"):
                print(json.dumps(item, ensure_ascii=False))
        if role == "terminal":
            continue
        kids = [node.get_child_at_index(k) for k in range(min(node.get_child_count(), 400))]
        stack.extend((kid, path + "." + str(k)) for k, kid in reversed(list(enumerate(kids))) if kid is not None)
    except Exception:
        continue
""";

        internal const string FocusScript = """
import sys
try:
    import gi
    gi.require_version("Atspi", "2.0")
    from gi.repository import Atspi
except Exception:
    sys.exit(3)
Atspi.set_timeout(700, 1500)
def flat(text):
    return " ".join((text or "").replace("\t", " ").replace("￼", " ").split())
node = Atspi.get_desktop(0)
try:
    for step in sys.argv[1].split("."):
        node = node.get_child_at_index(int(step))
        if node is None:
            sys.exit(5)
    if (node.get_role_name() or "") != sys.argv[2] or flat(node.get_name())[:200] != sys.argv[3]:
        sys.exit(6)
    print("ok" if Atspi.Component.grab_focus(node) else "no")
except Exception:
    sys.exit(7)
""";
    }
}
