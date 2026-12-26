using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace CapriDesktop
{
    internal static class MacTree
    {
        private const string Graphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
        private const string Access = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";
        private const string Core = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        internal const int MostNodes = 1500;
        internal const int MostChars = 2400;
        internal const double Budget = 2.0;

        internal static Func<bool> Trusted = delegate { return MacFingers.Trusted(); };

        private static readonly Dictionary<string, string> Roles = new Dictionary<string, string>
        {
            { "AXButton", "button" }, { "AXCheckBox", "checkbox" }, { "AXRadioButton", "radio" }, { "AXPopUpButton", "dropdown" },
            { "AXComboBox", "dropdown" }, { "AXTextField", "box" }, { "AXTextArea", "box" }, { "AXSecureTextField", "box" },
            { "AXSearchField", "box" }, { "AXLink", "link" }, { "AXStaticText", "text" }, { "AXHeading", "heading" },
            { "AXMenuItem", "menu item" }, { "AXMenuButton", "button" }, { "AXTab", "tab" }, { "AXSlider", "slider" },
            { "AXIncrementor", "spinner" }, { "AXDisclosureTriangle", "button" }, { "AXCell", "item" }, { "AXRow", "item" }
        };

        internal static string Line(string role, string name, string value, bool focused, bool hide)
        {
            string shown;
            if (role == null || !Roles.TryGetValue(role, out shown)) return null;
            bool secret = role == "AXSecureTextField", typed = role == "AXTextField" || role == "AXTextArea" || role == "AXSearchField" || role == "AXComboBox";
            name = Flat(name);
            value = secret || (hide && typed) ? "" : Flat(value);
            if (value.Length > 400) value = value.Substring(0, 400);
            string text = secret ? (name.Length > 0 ? name : "password") : value.Length == 0 || value == name ? name : name.Length > 0 ? name + ": " + value : value;
            if (text.Length == 0) return null;
            if (text.Length > 300) text = text.Substring(0, 300);
            return shown + " " + Voice.Quote(text) + (secret ? " (password box)" : "") + (focused ? " (focused)" : "");
        }

        private static readonly HashSet<string> EditableRoles = new HashSet<string>(StringComparer.Ordinal)
        {
            "AXTextField", "AXTextArea", "AXSearchField", "AXComboBox", "AXSecureTextField"
        };

        private static readonly HashSet<string> ActionableRoles = new HashSet<string>(StringComparer.Ordinal)
        {
            "AXButton", "AXCheckBox", "AXRadioButton", "AXPopUpButton", "AXComboBox", "AXLink",
            "AXMenuItem", "AXMenuButton", "AXTab", "AXSlider", "AXIncrementor", "AXDisclosureTriangle"
        };

        internal static string ShortRole(string role)
        {
            if (string.IsNullOrWhiteSpace(role)) return "";
            string shown;
            if (Roles.TryGetValue(role, out shown)) return shown;
            string raw = role.Trim();
            if (raw.StartsWith("AX", StringComparison.Ordinal) && raw.Length > 2) raw = raw.Substring(2);
            return TreeSight.CleanField(raw, 64).ToLowerInvariant();
        }

        internal static PointElement InspectPoint(int x, int y)
        {
            if (!TreeSight.ValidCoordinate(x, y) || Program.Smoke != null || !OperatingSystem.IsMacOS() || !Trusted()) return null;
            IntPtr system = AXUIElementCreateSystemWide();
            if (system == IntPtr.Zero) return null;
            IntPtr element = IntPtr.Zero;
            IntPtr window = IntPtr.Zero;
            IntPtr app = IntPtr.Zero;
            try
            {
                AXUIElementSetMessagingTimeout(system, 0.5f);
                if (AXUIElementCopyElementAtPosition(system, x, y, out element) != 0 || element == IntPtr.Zero) return null;
                AXUIElementSetMessagingTimeout(element, 0.5f);
                int pid;
                if (AXUIElementGetPid(element, out pid) != 0 || pid <= 0 || pid == Environment.ProcessId) return null;
                string rawRole = Text(element, "AXRole");
                string role = ShortRole(rawRole);
                string title = Text(element, "AXTitle");
                string descAttr = Text(element, "AXDescription");
                string help = Text(element, "AXHelp");
                string name = TreeSight.CleanField(title.Length > 0 ? title : descAttr, 300);
                if (role.Length == 0 && name.Length == 0) return null;
                string description = TreeSight.CleanField(help.Length > 0 ? help : (title.Length > 0 ? descAttr : ""), 300);
                bool secret = rawRole == "AXSecureTextField";
                bool editable = EditableRoles.Contains(rawRole) || Settable(element, "AXValue");
                bool actionable = ActionableRoles.Contains(rawRole) || HasActions(element);
                string value = secret || (Brain.Discreet && editable) ? "" : TreeSight.CleanField(Text(element, "AXValue"), 300);
                bool focused = Flag(element, "AXFocused");
                string windowTitle = "";
                window = Copy(element, "AXWindow");
                if (window != IntPtr.Zero)
                {
                    AXUIElementSetMessagingTimeout(window, 0.5f);
                    windowTitle = TreeSight.CleanField(Text(window, "AXTitle"), 240);
                }
                string appName = "";
                app = AXUIElementCreateApplication(pid);
                if (app != IntPtr.Zero)
                {
                    AXUIElementSetMessagingTimeout(app, 0.5f);
                    appName = TreeSight.CleanField(Text(app, "AXTitle"), 160);
                }
                if (TreeSight.Skip(appName, windowTitle)) return null;
                PointElement hit = new PointElement
                {
                    Role = role,
                    Name = name,
                    Description = description,
                    Value = value,
                    App = appName,
                    Window = windowTitle,
                    Secret = secret,
                    Focused = focused,
                    Editable = editable,
                    Actionable = actionable
                };
                CGPoint origin;
                CGSize size;
                if (Point(element, "AXPosition", out origin) && Size(element, "AXSize", out size)
                    && !double.IsNaN(origin.X) && !double.IsInfinity(origin.X)
                    && !double.IsNaN(origin.Y) && !double.IsInfinity(origin.Y)
                    && !double.IsNaN(size.Width) && !double.IsInfinity(size.Width)
                    && !double.IsNaN(size.Height) && !double.IsInfinity(size.Height)
                    && Math.Abs(origin.X) <= TreeSight.MaxCoord && Math.Abs(origin.Y) <= TreeSight.MaxCoord
                    && size.Width > 0 && size.Width <= TreeSight.MaxCoord
                    && size.Height > 0 && size.Height <= TreeSight.MaxCoord)
                {
                    int width = (int)Math.Round(size.Width);
                    int height = (int)Math.Round(size.Height);
                    if (width > 0 && height > 0)
                    {
                        hit.HasBounds = true;
                        hit.X = (int)Math.Round(origin.X);
                        hit.Y = (int)Math.Round(origin.Y);
                        hit.Width = width;
                        hit.Height = height;
                    }
                }
                return hit;
            }
            catch (Exception) { return null; }
            finally
            {
                if (app != IntPtr.Zero) CFRelease(app);
                if (window != IntPtr.Zero) CFRelease(window);
                if (element != IntPtr.Zero) CFRelease(element);
                CFRelease(system);
            }
        }

        private static bool Settable(IntPtr element, string attribute)
        {
            IntPtr key = Key(attribute);
            try
            {
                bool settable;
                return AXUIElementIsAttributeSettable(element, key, out settable) == 0 && settable;
            }
            finally { CFRelease(key); }
        }

        private static bool HasActions(IntPtr element)
        {
            IntPtr actions;
            if (AXUIElementCopyActionNames(element, out actions) != 0 || actions == IntPtr.Zero) return false;
            try { return CFGetTypeID(actions) == CFArrayGetTypeID() && CFArrayGetCount(actions) > 0; }
            finally { CFRelease(actions); }
        }

        private static bool Point(IntPtr element, string attribute, out CGPoint point)
        {
            point = default(CGPoint);
            IntPtr value = Copy(element, attribute);
            if (value == IntPtr.Zero) return false;
            try { return AXValueGetValue(value, 1, out point); }
            finally { CFRelease(value); }
        }

        private static bool Size(IntPtr element, string attribute, out CGSize size)
        {
            size = default(CGSize);
            IntPtr value = Copy(element, attribute);
            if (value == IntPtr.Zero) return false;
            try { return AXValueGetValue(value, 2, out size); }
            finally { CFRelease(value); }
        }

        internal static string Flat(string text) { return string.Join(" ", (text ?? "").Replace('\t', ' ').Split((char[])null, StringSplitOptions.RemoveEmptyEntries)); }

        internal static string Read()
        {
            if (!OperatingSystem.IsMacOS() || !Trusted()) return null;
            int own = Environment.ProcessId;
            int pid;
            string program;
            if (!Front(own, out pid, out program)) return null;
            IntPtr app = AXUIElementCreateApplication(pid);
            if (app == IntPtr.Zero) return null;
            IntPtr window = IntPtr.Zero;
            try
            {
                AXUIElementSetMessagingTimeout(app, 0.5f);
                window = Copy(app, "AXFocusedWindow");
                if (window == IntPtr.Zero) window = Copy(app, "AXMainWindow");
                if (window == IntPtr.Zero) return null;
                StringBuilder text = new StringBuilder(Flat(program) + "\t" + Flat(Text(window, "AXTitle")));
                bool hide = Brain.Discreet;
                HashSet<string> said = new HashSet<string>();
                Stopwatch clock = Stopwatch.StartNew();
                Stack<IntPtr> pending = new Stack<IntPtr>();
                List<IntPtr> owned = new List<IntPtr>();
                pending.Push(window);
                int nodes = 0, used = 0;
                try
                {
                    while (pending.Count > 0 && nodes < MostNodes && used < MostChars && clock.Elapsed.TotalSeconds < Budget)
                    {
                        IntPtr node = pending.Pop();
                        nodes++;
                        string role = Text(node, "AXRole");
                        string name = Text(node, "AXTitle");
                        if (name.Length == 0) name = Text(node, "AXDescription");
                        string line = Line(role, name, role == "AXSecureTextField" ? null : Text(node, "AXValue"), Flag(node, "AXFocused"), hide);
                        if (line != null && said.Add(line.ToLowerInvariant()))
                        {
                            text.Append("\n" + line);
                            used += line.Length + 1;
                        }
                        IntPtr children = Copy(node, "AXChildren");
                        if (children == IntPtr.Zero) continue;
                        owned.Add(children);
                        if (CFGetTypeID(children) != CFArrayGetTypeID()) continue;
                        long count = Math.Min((long)CFArrayGetCount(children), 300);
                        for (long i = count - 1; i >= 0; i--)
                        {
                            IntPtr child = CFArrayGetValueAtIndex(children, (nint)i);
                            if (child != IntPtr.Zero) pending.Push(child);
                        }
                    }
                }
                finally { foreach (IntPtr array in owned) CFRelease(array); }
                return TreeSight.Parse(text.ToString());
            }
            finally
            {
                if (window != IntPtr.Zero) CFRelease(window);
                CFRelease(app);
            }
        }

        private static bool Front(int own, out int pid, out string program)
        {
            pid = 0;
            program = "";
            IntPtr list = CGWindowListCopyWindowInfo(1 | 16, 0);
            if (list == IntPtr.Zero) return false;
            try
            {
                nint count = CFArrayGetCount(list);
                for (nint i = 0; i < count; i++)
                {
                    IntPtr window = CFArrayGetValueAtIndex(list, i);
                    long layer, owner;
                    if (!Number(window, "kCGWindowLayer", out layer) || layer != 0 || !Number(window, "kCGWindowOwnerPID", out owner) || owner == own || owner <= 0) continue;
                    pid = (int)owner;
                    program = Field(window, "kCGWindowOwnerName");
                    return true;
                }
                return false;
            }
            finally { CFRelease(list); }
        }

        private static IntPtr Copy(IntPtr element, string attribute)
        {
            IntPtr key = Key(attribute), value;
            try { return AXUIElementCopyAttributeValue(element, key, out value) == 0 ? value : IntPtr.Zero; }
            finally { CFRelease(key); }
        }

        private static string Text(IntPtr element, string attribute)
        {
            IntPtr value = Copy(element, attribute);
            if (value == IntPtr.Zero) return "";
            try { return CFGetTypeID(value) == CFStringGetTypeID() ? Chars(value) : ""; }
            finally { CFRelease(value); }
        }

        private static bool Flag(IntPtr element, string attribute)
        {
            IntPtr value = Copy(element, attribute);
            if (value == IntPtr.Zero) return false;
            try { return CFGetTypeID(value) == CFBooleanGetTypeID() && CFBooleanGetValue(value); }
            finally { CFRelease(value); }
        }

        private static bool Number(IntPtr dictionary, string name, out long value)
        {
            value = 0;
            IntPtr key = Key(name);
            try
            {
                IntPtr found = CFDictionaryGetValue(dictionary, key);
                return found != IntPtr.Zero && CFNumberGetValue(found, 4, out value);
            }
            finally { CFRelease(key); }
        }

        private static string Field(IntPtr dictionary, string name)
        {
            IntPtr key = Key(name);
            try
            {
                IntPtr found = CFDictionaryGetValue(dictionary, key);
                return found != IntPtr.Zero && CFGetTypeID(found) == CFStringGetTypeID() ? Chars(found) : "";
            }
            finally { CFRelease(key); }
        }

        private static string Chars(IntPtr value)
        {
            nint length = CFStringGetLength(value);
            if (length <= 0) return "";
            if (length > 4000) length = 4000;
            char[] text = new char[(int)length];
            CFStringGetCharacters(value, new Range { Length = length }, text);
            return new string(text);
        }

        private static IntPtr Key(string text) { return CFStringCreateWithCharacters(IntPtr.Zero, text.ToCharArray(), text.Length); }

        [StructLayout(LayoutKind.Sequential)] private struct Range { internal nint Start, Length; }
        [StructLayout(LayoutKind.Sequential)] private struct CGPoint { internal double X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct CGSize { internal double Width, Height; }
        [DllImport(Access)] private static extern IntPtr AXUIElementCreateSystemWide();
        [DllImport(Access)] private static extern IntPtr AXUIElementCreateApplication(int pid);
        [DllImport(Access)] private static extern int AXUIElementCopyElementAtPosition(IntPtr systemWide, float x, float y, out IntPtr element);
        [DllImport(Access)] private static extern int AXUIElementGetPid(IntPtr element, out int pid);
        [DllImport(Access)] private static extern int AXUIElementCopyAttributeValue(IntPtr element, IntPtr attribute, out IntPtr value);
        [DllImport(Access)] private static extern int AXUIElementIsAttributeSettable(IntPtr element, IntPtr attribute, [MarshalAs(UnmanagedType.I1)] out bool settable);
        [DllImport(Access)] private static extern int AXUIElementCopyActionNames(IntPtr element, out IntPtr names);
        [DllImport(Access)] private static extern int AXUIElementSetMessagingTimeout(IntPtr element, float seconds);
        [DllImport(Access)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool AXValueGetValue(IntPtr value, int type, out CGPoint point);
        [DllImport(Access)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool AXValueGetValue(IntPtr value, int type, out CGSize size);
        [DllImport(Graphics)] private static extern IntPtr CGWindowListCopyWindowInfo(uint options, uint relative);
        [DllImport(Core)] private static extern void CFRelease(IntPtr value);
        [DllImport(Core)] private static extern nuint CFGetTypeID(IntPtr value);
        [DllImport(Core)] private static extern nuint CFStringGetTypeID();
        [DllImport(Core)] private static extern nuint CFArrayGetTypeID();
        [DllImport(Core)] private static extern nuint CFBooleanGetTypeID();
        [DllImport(Core)] private static extern nint CFArrayGetCount(IntPtr array);
        [DllImport(Core)] private static extern IntPtr CFArrayGetValueAtIndex(IntPtr array, nint index);
        [DllImport(Core)] private static extern IntPtr CFStringCreateWithCharacters(IntPtr allocator, [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.U2)] char[] text, nint length);
        [DllImport(Core)] private static extern IntPtr CFDictionaryGetValue(IntPtr dictionary, IntPtr key);
        [DllImport(Core)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool CFNumberGetValue(IntPtr number, int kind, out long value);
        [DllImport(Core)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool CFBooleanGetValue(IntPtr value);
        [DllImport(Core)] private static extern nint CFStringGetLength(IntPtr value);
        [DllImport(Core)] private static extern void CFStringGetCharacters(IntPtr value, Range range, [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.U2)] [Out] char[] text);
    }
}
