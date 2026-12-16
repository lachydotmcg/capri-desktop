using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal enum TalkState { Off, Thinking, Talking, Online, Dormant }

    internal static class Look
    {
        internal static readonly Color Panel = Color.FromArgb(9, 11, 15);
        internal static readonly Color Cyan = Color.FromArgb(58, 214, 235);
        internal static readonly Color Red = Color.FromArgb(232, 36, 64);
        internal static readonly Color Yellow = Color.FromArgb(244, 214, 70);
        internal static readonly Color Neon = Color.FromArgb(56, 176, 255);
        internal static readonly Color Ink = Color.FromArgb(232, 236, 240);
        internal static readonly Color Dim = Color.FromArgb(122, 128, 138);

        internal static readonly Color Pink = Color.FromArgb(255, 46, 136);
        private static readonly PrivateFontCollection fonts = new PrivateFontCollection();
        private static IntPtr fontMemory;
        private static readonly FontFamily embedded = Embedded("Capri.Font.Mono.ttf");
        [DllImport("user32.dll")] private static extern IntPtr LoadCursor(IntPtr instance, IntPtr name);

        [StructLayout(LayoutKind.Sequential)] private struct IconInfo { internal bool Icon; internal int X; internal int Y; internal IntPtr Mask; internal IntPtr Colour; }
        [DllImport("user32.dll")] private static extern bool GetIconInfo(IntPtr icon, ref IconInfo info);
        [DllImport("user32.dll")] private static extern IntPtr CreateIconIndirect(ref IconInfo info);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr value);

        // Her pointer at the main screen's scale, for SetSystemCursor, which takes one size for every screen.
        internal static Cursor Pointer { get { return PointerFor(SystemDpi); } }

        // Windows' own hand. WinForms' Cursors.Hand is a fixed 32 px cursor of its own, so it shows at half size on a 200%
        // screen; this one Windows sizes for each screen and for their cursor size setting.
        internal static Cursor Hand
        {
            get
            {
                if (hand != null) return hand;
                IntPtr shared = LoadCursor(IntPtr.Zero, new IntPtr(32649));
                hand = shared == IntPtr.Zero ? Cursors.Hand : new Cursor(shared);
                return hand;
            }
        }
        private static Cursor hand;

        // Her pointer drawn as big as Windows draws its own at this DPI: their cursor size (32 px unless they changed it in
        // Accessibility) times the screen's scale. Each size is made once.
        internal static Cursor PointerFor(int dpi)
        {
            if (dpi <= 0) dpi = 96;
            int size = (int)Math.Round(BaseSize * dpi / 96.0);
            lock (pointers)
            {
                Cursor made;
                if (pointers.TryGetValue(size, out made)) return made;
                made = MakePointer(size);
                if (made == null) return Hand;
                pointers[size] = made;
                return made;
            }
        }
        private static readonly Dictionary<int, Cursor> pointers = new Dictionary<int, Cursor>();
        private static int baseSize;
        private static bool noWindowDpi;

        private static int BaseSize
        {
            get
            {
                if (baseSize == 0) baseSize = CursorBaseSize();
                return baseSize;
            }
        }

        internal static bool IsPointer(Cursor cursor)
        {
            lock (pointers) return cursor != null && pointers.ContainsValue(cursor);
        }

        // Gives a window her pointer at its own screen's scale, and again whenever it moves to a screen with another one.
        // WinForms only raises Form.DpiChanged when app.config opts in, so WM_DPICHANGED is watched on the window itself, and
        // a hidden window placed on another screen may get none, so moving or showing it checks too.
        internal static void UsePointer(Form form)
        {
            form.Cursor = PointerFor(DpiOf(form));
            DpiWatch watch = new DpiWatch(form);
            EventHandler created = delegate
            {
                Rescale(form, DpiOf(form));
                if (watch.Handle != form.Handle) watch.AssignHandle(form.Handle);
            };
            if (form.IsHandleCreated) created(form, EventArgs.Empty);
            form.HandleCreated += created;
            form.HandleDestroyed += delegate { watch.ReleaseHandle(); };
            form.LocationChanged += delegate { Rescale(form, DpiOf(form)); };
            form.VisibleChanged += delegate { Rescale(form, DpiOf(form)); };
        }

        private sealed class DpiWatch : NativeWindow
        {
            private readonly Form form;

            internal DpiWatch(Form watched) { form = watched; }

            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                if (message.Msg == 0x02E0) Rescale(form, (int)(message.WParam.ToInt64() & 0xFFFF));
                // Their cursor size changing in Accessibility arrives as a setting change.
                if (message.Msg == 0x001A) { baseSize = 0; Rescale(form, DpiOf(form)); }
            }
        }

        internal static Cursor PointerFor(Control control) { return PointerFor(DpiOf(control)); }

        private static void Rescale(Control control, int dpi)
        {
            if (!IsPointer(control.Cursor)) return;
            Cursor wanted = PointerFor(dpi);
            if (control.Cursor != wanted) control.Cursor = wanted;
        }

        private static int DpiOf(Control control)
        {
            if (control.IsHandleCreated && !noWindowDpi)
            {
                try { int dpi = Native.GetDpiForWindow(control.Handle); if (dpi > 0) return dpi; }
                catch (EntryPointNotFoundException) { noWindowDpi = true; }
            }
            return SystemDpi;
        }

        private static int SystemDpi
        {
            get { using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero)) return (int)Math.Round(Math.Max(96f, screen.DpiX)); }
        }

        internal static int CursorBaseSize()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
                {
                    object value = key == null ? null : key.GetValue("CursorBaseSize");
                    if (value is int && (int)value >= 32 && (int)value <= 256) return (int)value;
                }
            }
            catch (System.Security.SecurityException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.IO.IOException) { }
            return 32;
        }

        internal static int Pixels(Cursor cursor)
        {
            IconInfo info = new IconInfo();
            if (cursor == null || !GetIconInfo(cursor.Handle, ref info)) return 0;
            try { using (Bitmap mask = Image.FromHbitmap(info.Mask)) return mask.Width; }
            finally
            {
                if (info.Mask != IntPtr.Zero) DeleteObject(info.Mask);
                if (info.Colour != IntPtr.Zero) DeleteObject(info.Colour);
            }
        }

        internal static bool IsWindowsHand(Cursor cursor)
        {
            return cursor != null && cursor != Cursors.Hand && cursor.Handle == LoadCursor(IntPtr.Zero, new IntPtr(32649));
        }

        // Every method in her build that reads WinForms' fixed hand, Look's own fallback included. Code that draws its own buttons,
        // like the glass Mainframe, never reaches a Button a smoke check can hover, so its IL is read instead.
        internal static List<string> FixedHands()
        {
            MethodInfo fixedHand = typeof(Cursors).GetProperty("Hand").GetGetMethod();
            const BindingFlags every = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            List<string> found = new List<string>();
            Type[] types;
            try { types = typeof(Look).Assembly.GetTypes(); }
            catch (ReflectionTypeLoadException partial) { types = Array.FindAll(partial.Types, type => type != null); }
            foreach (Type type in types)
            {
                List<MethodBase> methods = new List<MethodBase>(type.GetMethods(every));
                methods.AddRange(type.GetConstructors(every));
                foreach (MethodBase method in methods)
                {
                    MethodBody body = method.GetMethodBody();
                    byte[] code = body == null ? null : body.GetILAsByteArray();
                    if (code == null) continue;
                    Type[] typeArguments = type.IsGenericType ? type.GetGenericArguments() : null, methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
                    for (int at = 0; at + 4 < code.Length; at++)
                    {
                        if (code[at] != 0x28 && code[at] != 0x6F) continue;
                        int token = BitConverter.ToInt32(code, at + 1), table = (int)((uint)token >> 24);
                        if (table != 0x06 && table != 0x0A && table != 0x2B) continue;
                        MethodBase called;
                        try { called = type.Module.ResolveMethod(token, typeArguments, methodArguments); }
                        catch (ArgumentException) { continue; }
                        catch (TypeLoadException) { continue; }
                        catch (IOException) { continue; }
                        catch (BadImageFormatException) { continue; }
                        catch (MissingMemberException) { continue; }
                        if (called == fixedHand) { found.Add(type.FullName + "." + method.Name); break; }
                    }
                }
            }
            return found;
        }

        private static Cursor MakePointer(int size)
        {
            using (Bitmap art = PointerArt(size))
            {
                IntPtr icon = art.GetHicon();
                IconInfo info = new IconInfo();
                GetIconInfo(icon, ref info);
                info.Icon = false;
                info.X = (int)Math.Round(2.0 * size / 32);
                info.Y = (int)Math.Round(2.0 * size / 32);
                IntPtr handle = CreateIconIndirect(ref info);
                DeleteObject(info.Mask);
                DeleteObject(info.Colour);
                DestroyIcon(icon);
                return handle == IntPtr.Zero ? null : new Cursor(handle);
            }
        }

        // Her artist's cursor, with its tip where the old arrow's was, so her clicks land the same place.
        private static Bitmap ArtistPointer(int size)
        {
            using (System.IO.Stream stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.Cursor.png"))
            {
                if (stream == null) return null;
                using (Bitmap source = new Bitmap(stream))
                {
                    Bitmap art = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                    float fit = size * 30f / 32 / Math.Max(source.Width, source.Height), inset = size * 2f / 32;
                    using (Graphics graphics = Graphics.FromImage(art))
                    {
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        graphics.DrawImage(source, inset, inset, source.Width * fit, source.Height * fit);
                    }
                    return art;
                }
            }
        }

        internal static Bitmap PointerArt(int size)
        {
            Bitmap artist = ArtistPointer(size);
            if (artist != null) return artist;
            float s = size / 32f;
            PointF[] arrow = { new PointF(2, 2), new PointF(2, 24), new PointF(8, 18.5f), new PointF(12, 27), new PointF(16, 25.2f), new PointF(12, 16.8f), new PointF(19.5f, 16.8f) };
            Bitmap art = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Bitmap whole = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics graphics = Graphics.FromImage(whole))
                {
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (Brush cyan = new SolidBrush(Color.FromArgb(200, Cyan))) graphics.FillPolygon(cyan, Shift(arrow, 1.6f, 0.4f, s));
                    using (Brush red = new SolidBrush(Color.FromArgb(170, Red))) graphics.FillPolygon(red, Shift(arrow, -1.1f, -0.3f, s));
                    PointF[] body = Shift(arrow, 0, 0, s);
                    using (Brush pink = new SolidBrush(Pink)) graphics.FillPolygon(pink, body);
                    using (Pen edge = new Pen(Color.FromArgb(20, 6, 14), 1.3f * s)) { edge.LineJoin = LineJoin.Round; graphics.DrawPolygon(edge, body); }
                    using (Pen shine = new Pen(Color.FromArgb(150, 255, 214, 236), 1f * s)) graphics.DrawLine(shine, 3.6f * s, 5.5f * s, 3.6f * s, 17 * s);
                }
                using (Graphics graphics = Graphics.FromImage(art))
                {
                    int cut = (int)Math.Round(11 * s);
                    int band = Math.Max(2, (int)Math.Round(2.5f * s));
                    int slip = Math.Max(1, (int)Math.Round(2.5f * s));
                    graphics.DrawImage(whole, new Rectangle(0, 0, size, cut), new Rectangle(0, 0, size, cut), GraphicsUnit.Pixel);
                    graphics.DrawImage(whole, new Rectangle(slip, cut, size - slip, band), new Rectangle(0, cut, size - slip, band), GraphicsUnit.Pixel);
                    graphics.DrawImage(whole, new Rectangle(0, cut + band, size, size - cut - band), new Rectangle(0, cut + band, size, size - cut - band), GraphicsUnit.Pixel);
                }
            }
            return art;
        }

        private static PointF[] Shift(PointF[] points, float x, float y, float s)
        {
            PointF[] moved = new PointF[points.Length];
            for (int i = 0; i < points.Length; i++) moved[i] = new PointF((points[i].X + x) * s, (points[i].Y + y) * s);
            return moved;
        }

        [DllImport("gdi32.dll")] private static extern IntPtr AddFontMemResourceEx(IntPtr font, uint length, IntPtr reserved, ref uint count);
        [DllImport("gdi32.dll")] private static extern bool RemoveFontMemResourceEx(IntPtr font);

        // Her other embedded fonts, each in a collection of its own, because a collection hands back its families by name, not
        // in the order they went in.
        private static readonly Dictionary<string, FontFamily> others = new Dictionary<string, FontFamily>();

        internal static FontFamily Face(string name)
        {
            FontFamily family;
            if (!others.TryGetValue(name, out family)) others[name] = family = Embedded(name, new PrivateFontCollection());
            return family;
        }

        private static FontFamily Embedded(string name) { return Embedded(name, fonts); }

        private static FontFamily Embedded(string name, PrivateFontCollection fonts)
        {
            IntPtr memory = IntPtr.Zero, resource = IntPtr.Zero;
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                {
                    if (stream == null) return null;
                    byte[] data = new byte[stream.Length];
                    int read = 0;
                    while (read < data.Length)
                    {
                        int took = stream.Read(data, read, data.Length - read);
                        if (took == 0) return null;
                        read += took;
                    }
                    memory = Marshal.AllocCoTaskMem(data.Length);
                    Marshal.Copy(data, 0, memory, data.Length);
                    uint count = 0;
                    resource = AddFontMemResourceEx(memory, (uint)data.Length, IntPtr.Zero, ref count);
                    if (resource == IntPtr.Zero || count == 0) return null;
                    fonts.AddMemoryFont(memory, data.Length);
                    if (fonts.Families.Length == 0) return null;
                    fontMemory = memory;
                    return fonts.Families[0];
                }
            }
            catch (ArgumentException) { return null; }
            catch (ExternalException) { return null; }
            catch (IOException) { return null; }
            finally
            {
                if (memory != IntPtr.Zero && memory != fontMemory)
                {
                    if (resource != IntPtr.Zero) RemoveFontMemResourceEx(resource);
                    Marshal.FreeCoTaskMem(memory);
                }
            }
        }

        private const string Extras = "ıŁłŒœŠšŸŽžƒ–—‘’‚“”„†‡•…‰‹›€™";

        internal static bool Drawable(string text)
        {
            foreach (char c in text ?? "") if (c > 0xFF && Extras.IndexOf(c) < 0) return false;
            return true;
        }

        internal static Font Mono(float size, FontStyle style, GraphicsUnit unit = GraphicsUnit.Pixel, string text = null)
        {
            if (embedded != null && Drawable(text)) return new Font(embedded, size, embedded.IsStyleAvailable(style) ? style : FontStyle.Regular, unit);
            return FallbackMono(size, style, unit);
        }

        internal static Font FallbackMono(float size, FontStyle style, GraphicsUnit unit)
        {
            foreach (string family in new[] { "Cascadia Mono", "Consolas", "Courier New" })
            {
                Font font = new Font(family, size, style, unit);
                if (font.Name == family) return font;
                font.Dispose();
            }
            return new Font(FontFamily.GenericMonospace, size, style, unit);
        }

        internal static float CharWidth(Font font)
        {
            using (Bitmap scratch = new Bitmap(1, 1))
            using (Graphics graphics = Graphics.FromImage(scratch))
                return graphics.MeasureString(new string('M', 20), font, PointF.Empty, StringFormat.GenericTypographic).Width / 20f;
        }

        internal static GraphicsPath Plate(RectangleF box, float cut, float tipX, float tipY, float tail, bool both = false)
        {
            float right = both ? cut : 0;
            List<PointF> points = new List<PointF>();
            float near = Math.Max(box.Left + cut + 2, tipX - tail * 0.8f);
            float far = Math.Min(box.Right - right - 2, tipX + tail * 0.2f);
            points.Add(new PointF(box.Left + cut, box.Top));
            if (tipY < box.Top) { points.Add(new PointF(near, box.Top)); points.Add(new PointF(tipX, tipY)); points.Add(new PointF(far, box.Top)); }
            points.Add(new PointF(box.Right - right, box.Top));
            if (both) points.Add(new PointF(box.Right, box.Top + cut));
            if (both) points.Add(new PointF(box.Right, box.Bottom - cut));
            points.Add(new PointF(box.Right - right, box.Bottom));
            if (tipY > box.Bottom) { points.Add(new PointF(far, box.Bottom)); points.Add(new PointF(tipX, tipY)); points.Add(new PointF(near, box.Bottom)); }
            points.Add(new PointF(box.Left + cut, box.Bottom));
            points.Add(new PointF(box.Left, box.Bottom - cut));
            points.Add(new PointF(box.Left, box.Top + cut));
            GraphicsPath path = new GraphicsPath();
            path.AddPolygon(points.ToArray());
            return path;
        }

        internal static GraphicsPath Rounded(RectangleF box, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2;
            path.AddArc(box.Left, box.Top, d, d, 180, 90);
            path.AddArc(box.Right - d, box.Top, d, d, 270, 90);
            path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
            path.AddArc(box.Left, box.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // How many columns a character takes in her mono bubbles: Chinese, Japanese and Korean characters and full-width forms
        // take two, Thai vowel and tone marks (they sit above or below a letter) none, everything else one.
        internal static int Cells(char c)
        {
            if (c == 0x0E31 || (c >= 0x0E34 && c <= 0x0E3A) || (c >= 0x0E47 && c <= 0x0E4E)) return 0;
            return (c >= 0x1100 && c <= 0x115F) || (c >= 0x2E80 && c <= 0x303E) || (c >= 0x3041 && c <= 0x33FF) || (c >= 0x3400 && c <= 0x4DBF) || (c >= 0x4E00 && c <= 0x9FFF)
                || (c >= 0xA000 && c <= 0xA4CF) || (c >= 0xA960 && c <= 0xA97F) || (c >= 0xAC00 && c <= 0xD7A3) || (c >= 0xF900 && c <= 0xFAFF) || (c >= 0xFE10 && c <= 0xFE19)
                || (c >= 0xFE30 && c <= 0xFE6F) || (c >= 0xFF00 && c <= 0xFF60) || (c >= 0xFFE0 && c <= 0xFFE6) ? 2 : 1;
        }

        internal static int Cells(string text)
        {
            if (Indic(text)) return (int)Math.Ceiling(Span(text) - 0.01);
            int cells = 0;
            foreach (char c in text ?? "") cells += Cells(c);
            return cells;
        }

        // True when the text has an Indian script in it, Devanagari to Malayalam, or Ethiopic (Amharic), Lao, Khmer, Burmese,
        // Georgian or Armenian.
        internal static bool Indic(string text)
        {
            foreach (char c in text ?? "")
                if ((c >= 0x0900 && c <= 0x0DFF) || (c >= 0x1200 && c <= 0x139F) || (c >= 0x0E80 && c <= 0x0EFF) || (c >= 0x1780 && c <= 0x17FF) || (c >= 0x19E0 && c <= 0x19FF) || Myanmar(c)
                    || (c >= 0x10A0 && c <= 0x10FF) || (c >= 0x1C90 && c <= 0x1CBF) || (c >= 0x0530 && c <= 0x058F)) return true;
            return false;
        }

        // True when the text has Burmese in it.
        internal static bool Burmese(string text)
        {
            foreach (char c in text ?? "") if (Myanmar(c)) return true;
            return false;
        }

        private static bool Myanmar(char c) { return (c >= 0x1000 && c <= 0x109F) || (c >= 0xA9E0 && c <= 0xA9FF) || (c >= 0xAA60 && c <= 0xAA7F); }

        // Her mono font has no stand-in for Burmese, so GDI+ would draw nothing there. Burmese draws in Myanmar Text instead,
        // on the same baseline as the rest of the line, which stays in her font.
        internal static Font Myanmar(Font font)
        {
            foreach (string family in new[] { "Myanmar Text", "Segoe UI" })
            {
                Font found = new Font(family, font.Size, font.Style, font.Unit);
                if (found.Name == family) return found;
                found.Dispose();
            }
            return new Font(FontFamily.GenericSansSerif, font.Size, font.Style, font.Unit);
        }

        // Draws a line like DrawString does, with any Burmese in Myanmar Text. Returns where a Burmese line ends, or x for
        // any other line, which draws exactly as before.
        internal static float Draw(Graphics graphics, string text, Font font, Brush brush, float x, float y)
        {
            if (!Burmese(text)) { graphics.DrawString(text, font, brush, x, y, StringFormat.GenericTypographic); return x; }
            using (Font burmese = Myanmar(font))
            {
                float lift = Ascent(burmese) - Ascent(font);
                foreach (string piece in Pieces(text))
                {
                    Font used = Myanmar(piece[0]) ? burmese : font;
                    graphics.DrawString(piece, used, brush, x, used == font ? y : y - lift, StringFormat.GenericTypographic);
                    x += graphics.MeasureString(piece, used, PointF.Empty, Spaced).Width;
                }
            }
            return x;
        }

        private static float Mixed(Graphics graphics, string text, Font font, Font burmese)
        {
            float width = 0;
            foreach (string piece in Pieces(text)) width += graphics.MeasureString(piece, Myanmar(piece[0]) ? burmese : font, PointF.Empty, Spaced).Width;
            return width;
        }

        // The text in turns of Burmese and everything else.
        private static List<string> Pieces(string text)
        {
            List<string> pieces = new List<string>();
            int start = 0;
            for (int i = 1; i <= text.Length; i++)
                if (i == text.Length || Myanmar(text[i]) != Myanmar(text[start])) { pieces.Add(text.Substring(start, i - start)); start = i; }
            return pieces;
        }

        private static float Ascent(Font font) { return font.Size * font.FontFamily.GetCellAscent(font.Style) / font.FontFamily.GetEmHeight(font.Style); }

        // Indian scripts, Lao and Khmer join letters and marks into one shape, and Tamil, Kannada, Malayalam, Ethiopic, Georgian
        // and Armenian draw wider than her columns, so their words are measured in her bubble's font instead of counted, and
        // Burmese in Myanmar Text, which draws it. Other words still count by letter.
        private static readonly Dictionary<string, double> measured = new Dictionary<string, double>();
        private static Bitmap rulerPage;
        private static Graphics ruler;
        private static Font rulerFont;
        private static Font rulerBurmese;
        private static float rulerColumn;

        private static double Span(string text)
        {
            double cells = 0;
            string[] words = text.Split(' ');
            foreach (string word in words)
            {
                if (!Indic(word)) { foreach (char c in word) cells += Cells(c); continue; }
                lock (measured)
                {
                    double width;
                    if (!measured.TryGetValue(word, out width))
                    {
                        if (ruler == null)
                        {
                            rulerPage = new Bitmap(1, 1);
                            ruler = Graphics.FromImage(rulerPage);
                            ruler.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                            rulerFont = Mono(14f, FontStyle.Regular, GraphicsUnit.Pixel, "क");
                            rulerColumn = ruler.MeasureString(new string('M', 20), rulerFont, PointF.Empty, StringFormat.GenericTypographic).Width / 20f;
                            rulerBurmese = Myanmar(rulerFont);
                        }
                        // A shade over, since hinting at other sizes can draw a little wider.
                        width = (Burmese(word) ? Mixed(ruler, word, rulerFont, rulerBurmese) : ruler.MeasureString(word, rulerFont, PointF.Empty, StringFormat.GenericTypographic).Width) / rulerColumn * 1.03;
                        if (measured.Count > 4000) measured.Clear();
                        measured[word] = width;
                    }
                    cells += width;
                }
            }
            return cells + words.Length - 1;
        }

        // True when the first letter is Arabic, Urdu, Persian or Hebrew, so the line reads right to left. Digits and
        // punctuation don't decide it.
        internal static bool RightToLeft(string text)
        {
            foreach (char c in text ?? "")
            {
                if ((c >= 0x0590 && c <= 0x08FF) || (c >= 0xFB1D && c <= 0xFDFF) || (c >= 0xFE70 && c <= 0xFEFE)) return true;
                if (char.IsLetter(c)) return false;
            }
            return false;
        }

        // Right-to-left lines sit against the bubble's right edge and never wrap inside it.
        internal static readonly StringFormat Leftward = Mirrored();

        // Measures a line with its trailing spaces, for the caret after Thai and Indian scripts, whose letters don't keep to her columns.
        internal static readonly StringFormat Spaced = Trailing();

        private static StringFormat Trailing()
        {
            StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone();
            format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            return format;
        }

        private static StringFormat Mirrored()
        {
            StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone();
            // Arabic fonts can stand taller than her line, and a line that doesn't fully fit the box would otherwise not draw.
            format.FormatFlags = (format.FormatFlags | StringFormatFlags.DirectionRightToLeft | StringFormatFlags.NoWrap) & ~StringFormatFlags.LineLimit;
            return format;
        }

        // The longest start of the text that fits in that many columns.
        internal static string Cut(string text, int columns)
        {
            text = text ?? "";
            if (Indic(text))
            {
                // Whole letters with their marks, measured, and only where a line may break between letters.
                bool[] breaks = Letters(text);
                int fits = 0;
                for (int end = 1; end <= text.Length; end++)
                {
                    if (end < text.Length && !breaks[end]) continue;
                    if (Cells(text.Substring(0, end)) > columns) break;
                    fits = end;
                }
                return text.Substring(0, fits);
            }
            int cells = 0, length = 0;
            while (length < text.Length && cells + Cells(text[length]) <= columns) cells += Cells(text[length++]);
            return text.Substring(0, length);
        }

        // True when the text has Thai in it.
        internal static bool Thai(string text)
        {
            foreach (char c in text ?? "") if (c >= 0x0E01 && c <= 0x0E5B) return true;
            return false;
        }

        // True when the text has Thai, Lao, Khmer or Burmese in it, which write no spaces between words.
        internal static bool Unspaced(string text)
        {
            foreach (char c in text ?? "") if ((c >= 0x0E80 && c <= 0x0EFF) || (c >= 0x1780 && c <= 0x17FF) || (c >= 0x19E0 && c <= 0x19FF) || Myanmar(c)) return true;
            return Thai(text);
        }

        [StructLayout(LayoutKind.Sequential)] private struct ScriptAnalysis { internal ushort Bits; internal ushort State; }
        [StructLayout(LayoutKind.Sequential)] private struct ScriptItem { internal int Start; internal ScriptAnalysis Analysis; }
        [DllImport("usp10.dll", CharSet = CharSet.Unicode)] private static extern int ScriptItemize(string text, int length, int most, IntPtr control, IntPtr state, [Out] ScriptItem[] items, out int count);
        [DllImport("usp10.dll", CharSet = CharSet.Unicode)] private static extern int ScriptBreak(string text, int length, ref ScriptAnalysis analysis, [Out] byte[] marks);
        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr ubrk_open(int type, [MarshalAs(UnmanagedType.LPStr)] string locale, IntPtr text, int length, ref int status);
        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int ubrk_next(IntPtr iterator);
        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void ubrk_close(IntPtr iterator);

        // Where a line may break inside a word with Thai, Lao, Khmer or Burmese in it. They write no spaces between words, so a
        // word breaker finds them: Windows' own for Thai, and for the others, which it doesn't know, the ICU that comes with
        // Windows 10 1903 and later. Without ICU their lines break between letters.
        internal static bool[] Breaks(string word)
        {
            if (!Thai(word))
            {
                bool[] words = Icu(word);
                if (words != null) return words;
            }
            bool[] breaks = new bool[word.Length];
            try
            {
                ScriptItem[] items = new ScriptItem[word.Length + 1];
                int count = 0;
                bool found = word.Length > 0 && ScriptItemize(word, word.Length, word.Length, IntPtr.Zero, IntPtr.Zero, items, out count) == 0;
                for (int k = 0; found && k < count; k++)
                {
                    string part = word.Substring(items[k].Start, items[k + 1].Start - items[k].Start);
                    byte[] marks = new byte[part.Length];
                    found = ScriptBreak(part, part.Length, ref items[k].Analysis, marks) == 0;
                    for (int i = 0; found && i < part.Length; i++) breaks[items[k].Start + i] = (marks[i] & 1) != 0;
                }
                if (found) return breaks;
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            return Letters(word);
        }

        private static bool[] Icu(string word)
        {
            // ICU reads the text while it walks it, so it gets a copy the garbage collector can't move.
            IntPtr text = Marshal.StringToHGlobalUni(word);
            try
            {
                int status = 0;
                IntPtr iterator = ubrk_open(2, "", text, word.Length, ref status);
                if (iterator == IntPtr.Zero || status > 0) return null;
                bool[] breaks = new bool[word.Length];
                try { for (int at = ubrk_next(iterator); at > 0 && at < word.Length; at = ubrk_next(iterator)) breaks[at] = true; }
                finally { ubrk_close(iterator); }
                return breaks;
            }
            catch (DllNotFoundException) { return null; }
            catch (EntryPointNotFoundException) { return null; }
            finally { Marshal.FreeHGlobal(text); }
        }

        // Without a word breaker a line can still break between letters. A Thai or Lao line never breaks before a vowel or
        // tone mark, or a vowel that follows its letter, and never after a vowel written before its letter. Every script keeps
        // each letter with its marks, and with the next letter after a sign that joins them (a virama, or Khmer's coeng), and
        // a Burmese line never breaks before ါ, ာ or း (newer .NET counts them as letters of their own, like Mac and Linux do)
        // or a letter that ends the syllable before it.
        internal static bool[] Letters(string word)
        {
            bool[] breaks = new bool[word.Length];
            if (!Thai(word))
            {
                foreach (int start in System.Globalization.StringInfo.ParseCombiningCharacters(word))
                    if (start > 0 && !Joins(word[start - 1]) && !Ends(word, start) && (word[start - 1] < 0x0EC0 || word[start - 1] > 0x0EC4) && "ະາຳໆຯါား".IndexOf(word[start]) < 0) breaks[start] = true;
                return breaks;
            }
            for (int i = 1; i < word.Length; i++)
                breaks[i] = Cells(word[i]) > 0 && "ฯะาำๅๆ".IndexOf(word[i]) < 0 && (word[i - 1] < 0x0E40 || word[i - 1] > 0x0E44);
            return breaks;
        }

        // Signs that join the next letter to the one before: the Indian scripts' and Burmese viramas and Khmer's coeng.
        private static bool Joins(char c)
        {
            return c == '्' || c == '্' || c == '੍' || c == '્' || c == '୍' || c == '்' || c == '్' || c == '್' || c == '്' || c == '្' || c == '္';
        }

        // True when the Burmese letter there ends the syllable before it: an asat silences it, or a virama stacks the next
        // letter under it, after a dot below or not.
        private static bool Ends(string word, int at)
        {
            int next = at + 1 < word.Length && word[at + 1] == '့' ? at + 2 : at + 1;
            return next < word.Length && (word[next] == '်' || word[next] == '္');
        }

        // The longest start of a word with Thai, Lao, Khmer or Burmese in it that ends where a line may break and fits in that many columns.
        internal static string Fill(string word, int columns)
        {
            bool[] breaks = Breaks(word);
            int end = 0;
            for (int i = 1; i <= word.Length; i++)
            {
                if (i < word.Length && !breaks[i]) continue;
                if (Cells(word.Substring(0, i)) > columns) return word.Substring(0, end);
                end = i;
            }
            return word;
        }

        // Lines by columns, so Chinese, Japanese and Korean fit the bubble too. They have no spaces to break at, so a run of
        // them fills the rest of a line and carries on below, the way they're written. Thai, Lao, Khmer and Burmese do the same
        // between their words. Other words only break when they're longer than a whole line.
        internal static List<string> Wrap(string text, int columns)
        {
            List<string> lines = new List<string>();
            string line = "";
            foreach (string piece in (text ?? "").Split(' '))
            {
                string word = piece;
                bool thai = Unspaced(word);
                if (word.Length > 0 && (Cells(word[0]) == 2 || thai) && line.Length > 0 && Cells(line) + 1 + Cells(word) > columns)
                {
                    string start = thai ? Fill(word, columns - Cells(line) - 1) : Kept(word, Cut(word, columns - Cells(line) - 1));
                    if (start.Length > 0) { line += " " + start; word = word.Substring(start.Length); }
                    lines.Add(line);
                    line = "";
                }
                while (Cells(word) > columns)
                {
                    if (line.Length > 0) { lines.Add(line); line = ""; }
                    string cut = thai ? Fill(word, columns) : "";
                    if (cut.Length == 0) cut = Kept(word, Cut(word, columns));
                    if (cut.Length == 0) cut = word.Substring(0, 1);
                    lines.Add(cut);
                    word = word.Substring(cut.Length);
                }
                if (line.Length == 0) line = word;
                else if (Cells(line) + 1 + Cells(word) <= columns) line += " " + word;
                else { lines.Add(line); line = word; }
            }
            if (line.Length > 0 || lines.Count == 0) lines.Add(line);
            return lines;
        }

        // Chinese and Japanese never start a line with closing punctuation, so the character before it moves down with it.
        private const string Closing = "，。、！？：；）」』】〕〉》｝’”…,.!?:;)";

        private static string Kept(string word, string cut)
        {
            while (cut.Length > 1 && cut.Length < word.Length && Closing.IndexOf(word[cut.Length]) >= 0) cut = cut.Substring(0, cut.Length - 1);
            return cut;
        }

        // How much of each line shows once `revealed` characters of the text are out. A break between words used up spaces,
        // which count as revealed too; a word or a run of Chinese broken across lines used none.
        internal static int[] Takes(List<string> lines, string text, int revealed)
        {
            int[] takes = new int[lines.Count];
            int at = 0;
            for (int i = 0; i < lines.Count && revealed > 0; i++)
            {
                takes[i] = Math.Min(lines[i].Length, revealed);
                revealed -= takes[i];
                at += lines[i].Length;
                while (at < text.Length && text[at] == ' ') { at++; revealed--; }
            }
            return takes;
        }
    }

    // The clock her moves run on: her frames, her teleport's ribbons, her glitch bars and the rest of her overlays. A window timer
    // only fires when nothing else is waiting on her window's thread, so a thread that's never quite idle starves every one of
    // them at once. On 12 Nov, a computer job in a full-screen game did that for 22 s: her bubble and task panel kept updating,
    // since those arrive as posted work, but her teleport sat on its first frame, glitch bars and all, until Esc ended the job.
    // This counts time on a worker and hands each tick over as posted work, so her moves keep going whenever her window still
    // answers. Only one tick waits at a time, and the next is counted from when this one went out, as a window timer counts,
    // so her rates land on Windows' 1/64 s clock the way they always have: 33 ms still takes 47 ms.
    internal sealed class Beat : IDisposable
    {
        // Her window's thread, set as she starts. A beat started before then posts to the thread that started it.
        internal static System.Threading.SynchronizationContext Ui;
        // One thread of its own counts every beat's time, so a thread pool that's busy with her brain and her hands can't hold
        // her moves up either.
        private static readonly List<Beat> armed = new List<Beat>();
        private static System.Threading.Thread counter;
        private readonly object gate = new object();
        private System.Threading.SynchronizationContext target;
        private int interval = 100, generation;
        private bool enabled, pending, disposed;
        private long due;

        internal event EventHandler Tick;

        internal int Interval
        {
            get { lock (gate) return interval; }
            set
            {
                if (value < 1) throw new ArgumentOutOfRangeException("value");
                lock (gate)
                {
                    if (interval == value) return;
                    interval = value;
                    if (!enabled || pending || disposed) return;
                    due = System.Diagnostics.Stopwatch.GetTimestamp();
                    Arm();
                }
            }
        }

        internal bool Enabled
        {
            get { lock (gate) return enabled; }
            set { if (value) Start(); else Stop(); }
        }

        internal void Start()
        {
            lock (gate)
            {
                if (enabled || disposed) return;
                enabled = true;
                generation++;
                if (target == null) target = Ui ?? System.Threading.SynchronizationContext.Current;
                due = System.Diagnostics.Stopwatch.GetTimestamp();
                if (!pending) Arm();
            }
        }

        internal void Stop()
        {
            lock (gate)
            {
                if (!enabled) return;
                enabled = false;
                generation++;
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                disposed = true;
                enabled = false;
                generation++;
            }
        }

        // Inside the gate: the next tick, an interval after the last one went out, or straight away if that's already gone.
        private void Arm()
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp(), next = due + interval * System.Diagnostics.Stopwatch.Frequency / 1000;
            System.Threading.Interlocked.Exchange(ref due, Math.Max(next, now));
            lock (armed)
            {
                if (!armed.Contains(this)) armed.Add(this);
                if (counter == null)
                {
                    counter = new System.Threading.Thread(Count) { IsBackground = true, Name = "Capri beat", Priority = System.Threading.ThreadPriority.AboveNormal };
                    counter.Start();
                }
                System.Threading.Monitor.Pulse(armed);
            }
        }

        private static void Count()
        {
            List<Beat> ready = new List<Beat>();
            while (true)
            {
                lock (armed)
                {
                    while (true)
                    {
                        long now = System.Diagnostics.Stopwatch.GetTimestamp(), next = long.MaxValue;
                        for (int i = armed.Count - 1; i >= 0; i--)
                        {
                            long at = armed[i].Due;
                            if (at <= now) { ready.Add(armed[i]); armed.RemoveAt(i); }
                            else next = Math.Min(next, at);
                        }
                        if (ready.Count > 0) break;
                        if (next == long.MaxValue) System.Threading.Monitor.Wait(armed);
                        else System.Threading.Monitor.Wait(armed, (int)Math.Max(1, Math.Min(1000, (next - now) * 1000 / System.Diagnostics.Stopwatch.Frequency)));
                    }
                }
                foreach (Beat beat in ready) beat.Fire();
                ready.Clear();
            }
        }

        // Read by the counting thread without the gate, which is always taken before the list and never after it.
        private long Due { get { return System.Threading.Interlocked.Read(ref due); } }

        private void Fire()
        {
            System.Threading.SynchronizationContext to;
            int ticket;
            lock (gate)
            {
                if (!enabled || pending || disposed) return;
                to = target ?? Ui;
                if (to == null) { Arm(); return; }
                pending = true;
                ticket = generation;
                System.Threading.Interlocked.Exchange(ref due, System.Diagnostics.Stopwatch.GetTimestamp());
            }
            try { to.Post(Run, ticket); }
            catch (Exception) { lock (gate) pending = false; }
        }

        private void Run(object ticket)
        {
            bool fire;
            lock (gate) fire = enabled && !disposed && (int)ticket == generation;
            try
            {
                EventHandler tick = Tick;
                if (fire && tick != null) tick(this, EventArgs.Empty);
            }
            finally
            {
                lock (gate)
                {
                    pending = false;
                    if (enabled && !disposed) Arm();
                }
            }
        }
    }

    internal class Overlay : Form
    {
        internal bool ClickThrough;
        private Bitmap shown;
        internal bool Above = true;
        internal Action<IntPtr, Bitmap, Point> Layer = Native.DrawLayered;

        internal Overlay(string name)
        {
            Text = name;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams value = base.CreateParams;
                value.ExStyle |= 0x00080000 | 0x00000080 | 0x08000000 | (Above ? 0x00000008 : 0) | (ClickThrough ? 0x20 : 0);
                return value;
            }
        }

        internal Bitmap Image { get { return shown; } }

        // Lets go of its picture while it's hidden, so a big one doesn't sit in memory between uses.
        internal void Forget()
        {
            if (Visible || shown == null) return;
            shown.Dispose();
            shown = null;
        }

        internal void Present(Bitmap image, Point at)
        {
            Rectangle target = new Rectangle(at, image.Size);
            if (Bounds != target) Bounds = target;
            bool opened = !Visible;
            if (opened) Show();
            // A hidden window still holds the last picture it was given. If this one can't be drawn it goes away again, so
            // the old one never comes back up in its place.
            try { Layer(Handle, image, at); }
            catch (Exception) { if (opened && Visible) Hide(); throw; }
            Bitmap old = shown;
            shown = image;
            if (old != null && old != image) old.Dispose();
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0084 && shown != null)
            {
                long value = message.LParam.ToInt64();
                Point point = PointToClient(new Point((short)(value & 65535), (short)((value >> 16) & 65535)));
                if (point.X < 0 || point.Y < 0 || point.X >= shown.Width || point.Y >= shown.Height || shown.GetPixel(point.X, point.Y).A < 12)
                {
                    message.Result = new IntPtr(-1);
                    return;
                }
            }
            base.WndProc(ref message);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && shown != null) { shown.Dispose(); shown = null; }
            base.Dispose(disposing);
        }
    }

    // The pencil, wave and mic that show under her when you hover her, cyberpunk like her mini player: black plates with cut
    // corners and a pink-to-cyan neon edge, TYPE and TALK in her mono font, a wave of segments that lights up with your mic
    // level in voice chat, a red MUTED while the mic is muted, and a few frames of her glitch when it shows. The same size and
    // hit areas as the old rounded pill, with every straight edge on whole pixels, so it stays crisp at 100%, 150% and 200%.
    internal sealed class TalkPill : Overlay
    {
        internal event Action Typing;
        internal event Action Voice;
        internal event Action Mute;
        // Frames of the glitch it shows with, 45 ms each.
        internal const int TearFrames = 4;
        // Segments in each of the wave's five bars when it's full: the wave's shape, and the top of the mic level.
        internal static readonly int[] Bars = { 2, 4, 5, 3, 2 };
        internal static Color Fill { get { return Color.FromArgb(246, BubbleLook.Panel); } }
        internal static Color Unlit { get { return Neon.Tone(46, 52, 64); } }
        internal static Color Caption { get { return Neon.Mono ? BubbleLook.Dim : Color.FromArgb(168, 174, 184); } }
        // Its icons when not lit. Black, White and Grey have no hue to tell lit from not, so theirs sit dimmer than the lit grey.
        internal static Color Idle { get { return Neon.Mono ? BubbleLook.Dim : BubbleLook.Ink; } }
        private const int WashAlpha = 40;
        private static readonly Random random = new Random();
        private readonly Beat ticks = new Beat();
        private int hover;
        private float scale = 1;
        private Point centre;
        private bool chatting;
        private bool muted;
        private bool listenForName;
        private int level;
        private int tear;
        private int seed;
        private Rectangle work, callBody;
        private GlassCallEscape callEscape;
        internal GlassCallRow Calls;
        internal bool Motion = true;

        internal TalkPill() : base("Talk to Capri")
        {
            Look.UsePointer(this);
            ticks.Interval = 45;
            ticks.Tick += delegate
            {
                if (Calls != null) { if (Visible) Redraw(); else ticks.Stop(); return; }
                if (tear > 0) tear--;
                if (tear == 0) ticks.Stop();
                if (Visible) Redraw();
            };
        }

        internal static Size Measure(float scale) { return new Size((int)Math.Round(100 * scale), (int)Math.Round(40 * scale)); }

        internal bool Chatting { get { return chatting; } }

        internal bool Muted { get { return muted; } }

        internal bool ListenForName
        {
            get { return listenForName; }
            set { if (listenForName == value) return; listenForName = value; if (Visible) Redraw(); }
        }

        // True for the few frames it glitches in.
        internal bool Tearing { get { return tear > 0; } }

        internal void Place(Point topCentre, float value)
        {
            if (Visible && topCentre == centre && value == scale) return;
            centre = topCentre;
            scale = value;
            Redraw();
        }

        internal void PlaceCalls(Point topCentre, Rectangle body, float value, Rectangle area, int active)
        {
            bool changed = Calls.SetLive(active);
            if (Calls.Open && callEscape != null && !callEscape.Listening && (Native.GetAsyncKeyState((int)Keys.Escape) & 0x8001) != 0)
            {
                changed = Calls.Close() || changed;
                WatchEscape();
            }
            if (Visible && value == scale && area == work &&
                (topCentre == centre && body == callBody || Calls.Down != 0 || Calls.Open && Holds(Cursor.Position)))
            {
                if (changed) Redraw();
                return;
            }
            centre = topCentre;
            callBody = body;
            scale = value;
            work = area;
            Redraw();
        }

        internal bool Holds(Point screen)
        {
            return Calls == null ? Bounds.Contains(screen) : Calls.Down != 0 || Calls.Holds(new Point(screen.X - Left, screen.Y - Top));
        }

        internal void SetChat(bool on, bool micMuted)
        {
            if (on == chatting && micMuted == muted) return;
            chatting = on;
            muted = micMuted;
            level = 0;
            if (Visible) Redraw();
        }

        internal void SetLevel(double value)
        {
            int step = chatting && !muted && !listenForName ? Math.Min(6, (int)(Math.Sqrt(value) * 24)) : 0;
            if (step == level) return;
            level = step;
            if (Visible) Redraw();
        }

        // Her Mainframe colours changed, so it redraws in the new ones.
        internal void Restyle() { if (Visible) Redraw(); }

        private void Redraw()
        {
            if (Calls != null) { RedrawCalls(); return; }
            // Only showing it glitches: a hover, the mic level or her walking redraws it clean.
            if (!Visible && Motion)
            {
                tear = TearFrames;
                seed = random.Next(1, int.MaxValue);
                ticks.Stop();
                ticks.Start();
            }
            Present(Render(scale, hover, chatting, muted, level, tear, seed, listenForName), new Point(centre.X - Measure(scale).Width / 2, centre.Y));
        }

        private void RedrawCalls()
        {
            double now = GlassCallRow.Now;
            tear = 0;
            Calls.Voice(chatting, muted, TalkLit(chatting, muted, listenForName), level);
            float fitted;
            Point at = GlassCallRow.Place(centre, callBody, scale, work, out fitted);
            Bitmap image = Calls.Render(fitted, now);
            try { Present(image, at); }
            catch { image.Dispose(); throw; }
            WatchEscape();
            bool moving = Calls.Moving(now);
            ticks.Interval = moving ? 16 : 1000;
            ticks.Enabled = moving || Calls.Timed;
        }

        // For the smoke test: it glitches in when it shows, and a redraw while it's up stays clean.
        internal bool GlitchesIn()
        {
            bool motion = Motion;
            Motion = true;
            try
            {
                Hide();
                Redraw();
                bool torn = Visible && tear == TearFrames;
                using (Bitmap clean = Render(scale, hover, chatting, muted, level, 0, 0, listenForName)) torn = torn && Differs(Image, clean);
                tear = 0;
                ticks.Stop();
                Redraw();
                bool calm = tear == 0 && !ticks.Enabled;
                using (Bitmap clean = Render(scale, hover, chatting, muted, level, 0, 0, listenForName)) calm = calm && !Differs(Image, clean);
                return torn && calm;
            }
            finally { Motion = motion; }
        }

        private static bool Differs(Bitmap one, Bitmap two)
        {
            if (one == null || two == null || one.Size != two.Size) return true;
            for (int y = 0; y < one.Height; y++)
                for (int x = 0; x < one.Width; x++)
                    if (one.GetPixel(x, y) != two.GetPixel(x, y)) return true;
            return false;
        }

        // Its plate in the picture, in whole pixels.
        internal static Rectangle Body(float s)
        {
            Size size = Measure(s);
            int margin = (int)Math.Round(3 * s);
            return new Rectangle(margin, margin, size.Width - margin * 2, size.Height - margin * 2);
        }

        // The mic button's square plate, right of the pill in voice chat.
        internal static Rectangle MicBody(float s)
        {
            Size size = Measure(s);
            int margin = (int)Math.Round(3 * s);
            return new Rectangle(size.Width + (int)Math.Round(4 * s) + margin, margin, size.Height - margin * 2, size.Height - margin * 2);
        }

        internal static int Cut(float s) { return Math.Max(3, (int)Math.Round(6 * s)); }

        internal static int EdgeWidth(float s) { return Math.Max(1, (int)Math.Round(1.5 * s)); }

        // Her ears open only for her name leave TALK as it is out of voice chat, so it never looks on. Muting them still shows.
        internal static string Label(int part, bool chatting, bool muted, bool listenForName = false) { return part == 1 ? "TYPE" : chatting && muted ? "MUTED" : "TALK"; }

        // Voice chat on, or a muted mic: the wave and TALK light up. Ears open only for her name aren't voice chat.
        internal static bool TalkLit(bool chatting, bool muted, bool listenForName) { return chatting && (!listenForName || muted); }

        // How many of a bar's segments the mic level lights, for a level from 0 to 6.
        internal static int Lit(int bar, int level)
        {
            if (level <= 0) return 0;
            return Math.Max(1, (int)Math.Round(Bars[bar] * Math.Min(6, level) / 6.0, MidpointRounding.AwayFromZero));
        }

        private static int Square(float s) { return Math.Max(2, (int)Math.Round(2 * s)); }

        private static int Pitch(float s) { return Math.Max(3, (int)Math.Round(3 * s, MidpointRounding.AwayFromZero)); }

        // One segment of the wave: bar 0 to 4 from the left, row 0 at the bottom.
        internal static Rectangle Segment(Rectangle meter, float s, int bar, int row)
        {
            int square = Square(s);
            return new Rectangle(meter.Left + bar * Pitch(s), meter.Bottom - square - row * Pitch(s), square, square);
        }

        private static Font LabelFont(float s) { return Look.Mono(8.5f * s, FontStyle.Regular); }

        // Where a label's letters land, from where it's drawn.
        private static Rectangle Ink(Font font, string label)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddString(label, font.FontFamily, (int)font.Style, font.Size, PointF.Empty, StringFormat.GenericTypographic);
                RectangleF ink = path.GetBounds();
                return Rectangle.FromLTRB((int)Math.Floor(ink.Left), (int)Math.Floor(ink.Top), (int)Math.Ceiling(ink.Right), (int)Math.Ceiling(ink.Bottom));
            }
        }

        // The icon's box and the label's letters in one half, 1 the pencil's and 2 the wave's, the pair in the middle of it.
        internal static Rectangle[] Layout(float s, int part, string label)
        {
            using (Font font = LabelFont(s)) return Layout(s, part, Ink(font, label));
        }

        private static Rectangle[] Layout(float s, int part, Rectangle ink)
        {
            Rectangle body = Body(s);
            int mid = Measure(s).Width / 2;
            int edge = EdgeWidth(s);
            int left = part == 1 ? body.Left + edge : mid;
            int right = part == 1 ? mid : body.Right - edge;
            int wide = part == 1 ? (int)Math.Round(12.5f * s) : Pitch(s) * 4 + Square(s);
            int gap = (int)Math.Round(4 * s);
            int start = left + (right - left - wide - gap - ink.Width + 1) / 2;
            int middle = body.Top + body.Height / 2;
            return new[] { new Rectangle(start, middle - wide / 2, wide, wide), new Rectangle(start + wide + gap, middle - ink.Height / 2, ink.Width, ink.Height) };
        }

        internal static Bitmap Render(float s, int hover, bool chatting = false, bool muted = false, int level = 0, int tear = 0, int seed = 0, bool listenForName = false)
        {
            Size size = Measure(s);
            Bitmap image = new Bitmap(chatting ? size.Width + (int)Math.Round(4 * s) + size.Height : size.Width, size.Height, PixelFormat.Format32bppPArgb);
            using (Graphics graphics = Graphics.FromImage(image))
            using (Font font = LabelFont(s))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                Rectangle body = Body(s);
                int mid = size.Width / 2;
                Rectangle lit = hover == 1 ? Rectangle.FromLTRB(body.Left, body.Top, mid, body.Bottom) : hover == 2 ? Rectangle.FromLTRB(mid, body.Top, body.Right, body.Bottom) : Rectangle.Empty;
                Plate(graphics, body, s, lit, BubbleLook.Pink, BubbleLook.Cyan);
                // A slanted seam where the two halves' hit areas meet.
                using (Pen seam = new Pen(Neon.Tone(66, 72, 86), Math.Max(1, (int)Math.Round(s))))
                    graphics.DrawLine(seam, mid + 1.5f * s, body.Top + 10 * s, mid - 1.5f * s, body.Bottom - 10 * s);
                // Her glitch, like her mini player: slivers of the edge torn loose, cyan at the top right and pink at the bottom left.
                int sliver = Math.Max(1, (int)Math.Round(s));
                using (Brush cyan = new SolidBrush(Color.FromArgb(220, BubbleLook.Cyan))) graphics.FillRectangle(cyan, body.Right - (int)Math.Round(32 * s), body.Top - (int)Math.Round(2 * s), (int)Math.Round(15 * s), sliver);
                using (Brush pink = new SolidBrush(Color.FromArgb(220, BubbleLook.Pink))) graphics.FillRectangle(pink, body.Left + (int)Math.Round(12 * s), body.Bottom + (int)Math.Round(2 * s) - sliver, (int)Math.Round(11 * s), sliver);
                Color wash = Mix(Fill, BubbleLook.Cyan, WashAlpha);
                string talk = Label(2, chatting, muted, listenForName);
                bool on = TalkLit(chatting, muted, listenForName);
                Rectangle[] pencil = Layout(s, 1, Ink(font, "TYPE"));
                Rectangle[] wave = Layout(s, 2, Ink(font, talk));
                DrawPencil(graphics, new PointF(pencil[0].X + pencil[0].Width / 2f, pencil[0].Y + pencil[0].Height / 2f), 0.9f * s, hover == 1 ? BubbleLook.Cyan : Idle, hover == 1 ? wash : Fill);
                DrawLabel(graphics, "TYPE", font, pencil[1], hover == 1 ? BubbleLook.Cyan : Caption);
                DrawMeter(graphics, wave[0], s, on, muted, level, hover == 2 || on ? BubbleLook.Cyan : Idle);
                DrawLabel(graphics, talk, font, wave[1], chatting && muted ? BubbleLook.Red : hover == 2 || on ? BubbleLook.Cyan : Caption);
                if (chatting)
                {
                    Rectangle mic = MicBody(s);
                    Color edge = muted ? BubbleLook.Red : BubbleLook.Cyan;
                    Plate(graphics, mic, s, hover == 3 ? mic : Rectangle.Empty, edge, edge);
                    DrawMic(graphics, new PointF(mic.X + mic.Width / 2f, mic.Y + mic.Height / 2f), s, hover == 3 ? BubbleLook.Cyan : muted ? BubbleLook.Dim : Idle, muted, hover == 3 ? wash : Fill);
                }
            }
            if (tear > 0) Tear(image, s, Math.Min(1, (float)tear / TearFrames), seed + tear);
            return image;
        }

        // A plate with cut corners: a soft glow, the black fill with faint scan lines, a cyan wash where it's hovered, and a neon
        // edge from one colour to the other, inside the box so its straight edges land on whole pixels.
        internal static void Plate(Graphics graphics, Rectangle box, float s, Rectangle lit, Color from, Color to, Action<Graphics> inside = null)
        {
            int cut = Cut(s);
            int edge = EdgeWidth(s);
            int margin = (int)Math.Round(3 * s);
            PointF start = new PointF(box.Left - margin - 1, 0), end = new PointF(box.Right + margin + 1, 0);
            float middle = box.Top + box.Height / 2f;
            using (GraphicsPath outline = Look.Plate(box, cut, -1, middle, 0, true))
            {
                using (LinearGradientBrush haze = new LinearGradientBrush(start, end, Color.FromArgb(34, from), Color.FromArgb(34, to)))
                using (Pen wide = new Pen(haze, margin * 2)) graphics.DrawPath(wide, outline);
                using (LinearGradientBrush haze = new LinearGradientBrush(start, end, Color.FromArgb(70, from), Color.FromArgb(70, to)))
                using (Pen near = new Pen(haze, margin)) graphics.DrawPath(near, outline);
                using (Brush fill = new SolidBrush(Fill)) graphics.FillPath(fill, outline);
                graphics.SetClip(outline);
                int line = Math.Max(1, (int)Math.Round(s));
                using (Pen scan = new Pen(Color.FromArgb(9, 255, 255, 255), line))
                    for (int row = box.Top; row < box.Bottom; row += Math.Max(3, (int)Math.Round(3 * s))) graphics.DrawLine(scan, box.Left, row + line / 2f, box.Right, row + line / 2f);
                if (!lit.IsEmpty) using (Brush wash = new SolidBrush(Color.FromArgb(WashAlpha, BubbleLook.Cyan))) graphics.FillRectangle(wash, lit);
                if (inside != null) inside(graphics);
                graphics.ResetClip();
            }
            float inset = edge / 2f;
            using (GraphicsPath rim = Look.Plate(new RectangleF(box.Left + inset, box.Top + inset, box.Width - edge, box.Height - edge), cut - inset * 0.586f, -1, middle, 0, true))
            using (LinearGradientBrush ink = new LinearGradientBrush(start, end, from, to))
            using (Pen pen = new Pen(ink, edge))
                graphics.DrawPath(pen, rim);
        }

        private static Color Mix(Color under, Color over, int alpha)
        {
            return Color.FromArgb(under.R + (over.R - under.R) * alpha / 255, under.G + (over.G - under.G) * alpha / 255, under.B + (over.B - under.B) * alpha / 255);
        }

        private static void DrawLabel(Graphics graphics, string label, Font font, Rectangle box, Color colour)
        {
            Rectangle ink = Ink(font, label);
            using (Brush brush = new SolidBrush(colour)) graphics.DrawString(label, font, brush, box.Left - ink.Left, box.Top - ink.Top, StringFormat.GenericTypographic);
        }

        // The wave as five bars of square segments. Out of voice chat it's the whole wave; in voice chat the segments light up to
        // your mic level and the rest stay dark, all of them while the mic is muted.
        // Lachy liked the old wave better (29 Oct): five rounded bars that stretch with your mic level in voice chat, and stay low
        // and grey while the mic is muted.
        private static void DrawMeter(Graphics graphics, Rectangle meter, float s, bool chatting, bool muted, int level, Color colour)
        {
            float[] heights = { 5, 10, 14, 9, 4 };
            float stretch = !chatting ? 1 : 0.45f + (muted ? 0 : level) * 0.14f;
            PointF centre = new PointF(meter.X + meter.Width / 2f, meter.Y + meter.Height / 2f);
            using (Pen bar = new Pen(chatting && muted ? BubbleLook.Dim : colour, 2.3f * s))
            {
                bar.StartCap = LineCap.Round;
                bar.EndCap = LineCap.Round;
                for (int i = 0; i < heights.Length; i++)
                {
                    float x = centre.X + (i - 2) * 3.6f * s;
                    float half = Math.Max(1.5f, heights[i] * stretch) * s / 2;
                    graphics.DrawLine(bar, x, centre.Y - half, x, centre.Y + half);
                }
            }
        }

        private static void DrawMic(Graphics graphics, PointF centre, float s, Color colour, bool muted, Color back)
        {
            float x = centre.X;
            float y = centre.Y + 0.5f * s;
            using (Brush ink = new SolidBrush(colour))
            using (GraphicsPath capsule = Look.Rounded(new RectangleF(x - 3.2f * s, y - 9 * s, 6.4f * s, 11 * s), 3.2f * s))
                graphics.FillPath(ink, capsule);
            using (Pen line = new Pen(colour, 1.8f * s))
            {
                line.StartCap = LineCap.Round;
                line.EndCap = LineCap.Round;
                graphics.DrawArc(line, x - 6 * s, y - 8 * s, 12 * s, 12 * s, 0, 180);
                graphics.DrawLine(line, x, y + 4 * s, x, y + 7 * s);
                graphics.DrawLine(line, x - 3.5f * s, y + 7 * s, x + 3.5f * s, y + 7 * s);
            }
            if (!muted) return;
            using (Pen gap = new Pen(back, 4.2f * s))
            using (Pen slash = new Pen(BubbleLook.Red, 2 * s))
            {
                slash.StartCap = LineCap.Round;
                slash.EndCap = LineCap.Round;
                graphics.DrawLine(gap, x - 7.5f * s, y - 9.5f * s, x + 7.5f * s, y + 7.5f * s);
                graphics.DrawLine(slash, x - 7.5f * s, y - 9.5f * s, x + 7.5f * s, y + 7.5f * s);
            }
        }

        // A square-cut pencil at 45 degrees, centred on where its outline's middle falls.
        private static void DrawPencil(Graphics graphics, PointF centre, float k, Color colour, Color back)
        {
            GraphicsState state = graphics.Save();
            graphics.TranslateTransform(centre.X + 0.5f * k, centre.Y - 0.5f * k);
            graphics.RotateTransform(-45);
            using (Brush ink = new SolidBrush(colour))
            {
                graphics.FillRectangle(ink, -8 * k, -2.5f * k, 12.6f * k, 5 * k);
                graphics.FillPolygon(ink, new[] { new PointF(4.6f * k, -2.5f * k), new PointF(9 * k, 0), new PointF(4.6f * k, 2.5f * k) });
            }
            using (Pen gap = new Pen(back, 1.1f * k))
            {
                graphics.DrawLine(gap, -4.8f * k, -3 * k, -4.8f * k, 3 * k);
                graphics.DrawLine(gap, 4f * k, -3 * k, 4f * k, 3 * k);
            }
            graphics.Restore(state);
        }

        // The glitch it shows with: rows slip sideways and take a tint of her pink or cyan, less each frame. Seeded, so a redraw
        // in the same frame tears the same way.
        private static void Tear(Bitmap image, float s, float amount, int seed)
        {
            Random roll = new Random(seed);
            bool chatting = image.Width > Measure(s).Width;
            using (Bitmap clean = image.Clone(new Rectangle(0, 0, image.Width, image.Height), image.PixelFormat))
            using (Graphics graphics = Graphics.FromImage(image))
            using (Brush clear = new SolidBrush(Color.Transparent))
            {
                int bands = 2 + (int)Math.Round(2 * amount);
                for (int i = 0; i < bands; i++)
                {
                    int band = Math.Max(2, (int)Math.Round((2 + roll.Next(6)) * s));
                    int top = roll.Next(Math.Max(1, image.Height - band));
                    int shift = (roll.Next(2) == 0 ? -1 : 1) * Math.Max(1, (int)Math.Round((2 + roll.Next(6)) * s * amount));
                    Rectangle strip = new Rectangle(0, top, image.Width, band);
                    graphics.SetClip(strip);
                    graphics.CompositingMode = CompositingMode.SourceCopy;
                    graphics.FillRectangle(clear, strip);
                    graphics.DrawImage(clean, new Rectangle(shift, 0, image.Width, image.Height));
                    graphics.CompositingMode = CompositingMode.SourceOver;
                    graphics.SetClip(Body(s));
                    if (chatting) graphics.SetClip(MicBody(s), CombineMode.Union);
                    graphics.IntersectClip(strip);
                    using (Brush tint = new SolidBrush(Color.FromArgb((int)(96 * amount), i % 2 == 0 ? BubbleLook.Pink : BubbleLook.Cyan))) graphics.FillRectangle(tint, strip);
                    graphics.ResetClip();
                }
            }
        }

        internal static int PartAt(int x, float s, bool chatting)
        {
            int wide = Measure(s).Width;
            if (chatting && x >= wide) return 3;
            return x < wide / 2 ? 1 : 2;
        }

        private int PartAt(int x) { return PartAt(x, scale, chatting); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Calls != null) { HoverCalls(Calls.Hit(e.Location)); return; }
            int part = PartAt(e.X);
            if (part != hover) { hover = part; Redraw(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (Calls != null) { HoverCalls(Calls.Hit(PointToClient(Cursor.Position))); return; }
            if (hover != 0) { hover = 0; Redraw(); }
        }

        private void HoverCalls(int part)
        {
            int was = hover;
            hover = part < GlassCallRow.Call ? part : 0;
            if ((Calls.Hover(part) || hover != was) && Visible) Redraw();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (Calls == null || e.Button != MouseButtons.Left) return;
            int part = Calls.Hit(e.Location);
            if (part > 0) { Calls.Press(part, PointToScreen(e.Location)); Redraw(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (Calls != null && e.Button == MouseButtons.Left)
            {
                int part = Calls.ReleasedPart(e.Location, PointToScreen(e.Location));
                bool wasDown = Calls.Down != 0;
                bool call = Calls.Release(part, GlassCallRow.Now);
                if (!call && part > 0) Press(part);
                if (wasDown && Visible) Redraw();
                return;
            }
            if (e.Button == MouseButtons.Left) Press(PartAt(e.X));
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && Calls != null && Calls.CancelPress() && Visible) Redraw();
        }

        private void WatchEscape()
        {
            if (Calls.Open)
            {
                if (callEscape == null && IsHandleCreated) callEscape = new GlassCallEscape(Handle);
            }
            else if (callEscape != null) { callEscape.Dispose(); callEscape = null; }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0084 && Calls != null)
            {
                long value = message.LParam.ToInt64();
                Point point = PointToClient(new Point((short)(value & 65535), (short)((value >> 16) & 65535)));
                message.Result = new IntPtr(!ClickThrough && Calls.Hit(point) > 0 ? 1 : -1);
                return;
            }
            if (message.Msg == GlassCallEscape.Message && Calls != null)
            {
                if (Calls.Close()) { WatchEscape(); if (Visible) Redraw(); }
                return;
            }
            base.WndProc(ref message);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Calls == null || Visible) return;
            Calls.Hide();
            WatchEscape();
            ticks.Stop();
            hover = tear = 0;
        }

        internal void Press(int part)
        {
            if (part == 1) { if (Typing != null) Typing(); }
            else if (part == 3) { if (Mute != null) Mute(); }
            else if (Voice != null) Voice();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (callEscape != null) { callEscape.Dispose(); callEscape = null; }
                ticks.Dispose();
            }
            base.Dispose(disposing);
        }

        // The smoke test's checks of its look at 100%, 150% and 200%: null when they pass, or what's wrong.
        internal static string Check()
        {
            foreach (float s in new[] { 1f, 1.5f, 2f })
            {
                string at = " at " + (int)Math.Round(s * 100) + "%";
                Size size = Measure(s);
                Rectangle body = Body(s), mic = MicBody(s);
                int cut = Cut(s), edge = EdgeWidth(s), mid = size.Width / 2, chatWide = size.Width + (int)Math.Round(4 * s) + size.Height;
                Bitmap[] shots = { Render(s, 0), Render(s, 1), Render(s, 2), Render(s, 0, true, false, 0), Render(s, 0, true, false, 3), Render(s, 0, true, false, 6), Render(s, 0, true, true, 0), Render(s, 3, true, false, 0) };
                try
                {
                    Bitmap idle = shots[0], typing = shots[1], talking = shots[2], live0 = shots[3], live3 = shots[4], live6 = shots[5], hushed = shots[6], micLit = shots[7];
                    if (idle.Size != size || typing.Size != size || live0.Width != chatWide || live0.Height != size.Height) return "Its size changed" + at + ": " + idle.Size + ", " + live0.Size;
                    if (PartAt(0, s, false) != 1 || PartAt(mid - 1, s, false) != 1 || PartAt(mid, s, false) != 2 || PartAt(size.Width - 1, s, true) != 2 || PartAt(size.Width, s, true) != 3 || PartAt(chatWide - 1, s, true) != 3 || PartAt(size.Width + 2, s, false) != 2) return "Its hit areas moved" + at;
                    foreach (Rectangle plate in new[] { body, mic })
                    {
                        Bitmap shot = plate == body ? idle : live0;
                        if (shot.GetPixel(plate.Left, plate.Top).A > 140 || shot.GetPixel(plate.Right - 1, plate.Bottom - 1).A > 140 || shot.GetPixel(plate.Right - 1, plate.Top).A > 140
                            || shot.GetPixel(plate.Left, plate.Top + cut + 1).A < 250 || shot.GetPixel(plate.Right - 1, plate.Bottom - cut - 2).A < 250 || shot.GetPixel(plate.Left + cut + 1, plate.Top).A < 250 || shot.GetPixel(plate.Right - cut - 2, plate.Bottom - 1).A < 250)
                            return "Its corners aren't cut" + at;
                    }
                    if (Brightest(idle.GetPixel(body.Left + cut + 2, body.Top + edge - 1)) < 150 || Brightest(idle.GetPixel(body.Left + cut + 2, body.Top + edge)) > 60 || Brightest(idle.GetPixel(body.Left + edge - 1, body.Top + body.Height / 2)) < 150 || Brightest(idle.GetPixel(body.Left + edge, body.Top + body.Height / 2)) > 60)
                        return "Its neon edge isn't crisp" + at;
                    if (!Red(hushed.GetPixel(mic.Left, mic.Top + cut + 1)) || Red(live0.GetPixel(mic.Left, mic.Top + cut + 1))) return "The mic button's edge didn't go red only while muted" + at;
                    Rectangle[] pencil = Layout(s, 1, "TYPE"), wave = Layout(s, 2, "TALK"), hush = Layout(s, 2, "MUTED");
                    int letters = (int)(6 * s * s);
                    if (Count(idle, pencil[1], Grey) < letters || Count(idle, wave[1], Grey) < letters) return "Its TYPE and TALK labels are missing" + at;
                    if (Count(typing, pencil[1], Cyan) < letters || Count(typing, wave[1], Cyan) > 0 || Count(talking, wave[1], Cyan) < letters || Count(talking, pencil[1], Cyan) > 0) return "Hovering didn't light just its part cyan" + at;
                    Point tip = new Point(pencil[0].X + pencil[0].Width / 2, pencil[0].Y + pencil[0].Height / 2);
                    if (!Grey(idle.GetPixel(tip.X, tip.Y)) || !Cyan(typing.GetPixel(tip.X, tip.Y))) return "The pencil didn't light cyan on hover" + at;
                    if (Count(hushed, hush[1], Red) < letters || Count(live0, hush[1], Red) > 0 || Count(idle, hush[1], Red) > 0) return "MUTED didn't show in red, or showed unmuted" + at;
                    Rectangle core = Rectangle.Inflate(mic, -cut - edge, -cut - edge);
                    if (Count(micLit, core, Cyan) < letters || Count(live0, core, Cyan) > 0) return "Hovering the mic didn't light it cyan" + at;
                    Rectangle waveBox = Rectangle.Inflate(wave[0], (int)(4 * s), (int)(4 * s)), hushBox = Rectangle.Inflate(hush[0], (int)(4 * s), (int)(4 * s));
                    Point middle = new Point(wave[0].X + wave[0].Width / 2, wave[0].Y + wave[0].Height / 2);
                    if (!Grey(idle.GetPixel(middle.X, middle.Y)) || !Cyan(talking.GetPixel(middle.X, middle.Y))) return "The wave didn't show" + at;
                    int quietest = Count(live0, waveBox, Cyan), middling = Count(live3, waveBox, Cyan), loudest = Count(live6, waveBox, Cyan);
                    if (!(quietest < middling && middling < loudest)) return "The wave didn't stretch with the mic level" + at + ": " + quietest + ", " + middling + ", " + loudest;
                    if (Count(hushed, hushBox, Cyan) > 0) return "The wave lit while muted" + at;
                }
                finally { foreach (Bitmap shot in shots) shot.Dispose(); }
            }
            return null;
        }

        private static int Brightest(Color c) { return Math.Max(c.R, Math.Max(c.G, c.B)); }

        private static bool Grey(Color c) { return c.A > 200 && Math.Min(c.R, Math.Min(c.G, c.B)) > 80 && Brightest(c) - Math.Min(c.R, Math.Min(c.G, c.B)) < 40; }

        private static bool Cyan(Color c) { return c.A > 200 && c.G > 140 && c.B > 150 && c.R < 130; }

        private static bool Red(Color c) { return c.A > 200 && c.R > 150 && c.G < 90 && c.B < 120; }

        private static int Count(Bitmap image, Rectangle box, Func<Color, bool> test)
        {
            int count = 0;
            for (int y = Math.Max(0, box.Top); y < Math.Min(image.Height, box.Bottom); y++)
                for (int x = Math.Max(0, box.Left); x < Math.Min(image.Width, box.Right); x++)
                    if (test(image.GetPixel(x, y))) count++;
            return count;
        }
    }

    internal sealed class Tear : Overlay
    {
        internal const double Length = 0.75;
        internal const double WideLength = 1.2;
        internal const double BurstLength = 1.5;
        internal const double Linger = 0.7;
        private static readonly Color Crimson = Color.FromArgb(176, 6, 32);
        private static readonly Color Ink = Color.FromArgb(8, 6, 10);
        private static readonly Color Bruise = Color.FromArgb(34, 8, 48);
        private static readonly Color Violet = Color.FromArgb(110, 30, 170);
        private static readonly Color Hot = Color.FromArgb(255, 120, 140);
        private readonly Beat ticks = new Beat();
        private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        private readonly Random random = new Random();
        private Rectangle area;
        private Rectangle heart;
        private int seed;
        private bool wide;
        private Point? core;
        private IntPtr under;

        internal Tear() : base("Capri glitch")
        {
            ticks.Interval = 33;
            ticks.Tick += delegate { Step(); };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams value = base.CreateParams;
                value.ExStyle |= 0x00000020;
                return value;
            }
        }

        internal void Burst(Rectangle body, Rectangle screen, bool everywhere, bool spawn = false, IntPtr behind = default(IntPtr))
        {
            wide = everywhere || spawn;
            under = wide ? behind : IntPtr.Zero;
            area = Rectangle.Intersect(wide ? Rectangle.Inflate(body, body.Height, body.Height * 2 / 3) : Rectangle.Inflate(body, body.Width, body.Height / 8), screen);
            if (area.Width < 8 || area.Height < 8) return;
            heart = new Rectangle(body.Left - area.Left, body.Top - area.Top, body.Width, body.Height);
            core = spawn ? new Point(heart.Left + heart.Width / 2, heart.Top + heart.Height / 2) : (Point?)null;
            seed = random.Next();
            ticks.Interval = 33;
            watch.Reset();
            watch.Start();
            Step();
            ticks.Start();
        }

        private void Step()
        {
            double t = watch.Elapsed.TotalSeconds;
            double length = core != null ? BurstLength : wide ? WideLength : Length, linger = core != null ? Linger : 0;
            if (t >= length + linger) { ticks.Stop(); Hide(); return; }
            Present(Frame(area.Size, Held(t, length, linger), seed, wide, core, heart, (int)(t * 30)), area.Location);
            if (under != IntPtr.Zero) { Native.SetWindowPos(Handle, under, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); under = IntPtr.Zero; }
        }

        internal static double Held(double t, double length, double linger)
        {
            double grown = 0.26 * length, hold = 0.3 * length + linger;
            return t < grown ? t / length : t < grown + hold ? 0.26 + 0.3 * (t - grown) / hold : (t - linger) / length;
        }

        internal static Bitmap Frame(Size size, double progress, int seed, bool wide = false, Point? core = null, Rectangle? body = null, int flicker = 0)
        {
            Bitmap image = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            Random pick = new Random(seed + flicker);
            double fade = Math.Max(0, Math.Min(1, (1 - progress) / 0.65));
            fade = fade * fade * (3 - 2 * fade);
            if (fade <= 0) return image;
            Rectangle heart = body ?? new Rectangle(size.Width * 2 / 5, size.Height / 4, size.Width / 5, size.Height / 2);
            if (wide) Tendrils(image, new Rectangle(Point.Empty, size), core != null ? (PointF)core.Value : new PointF(heart.Left + heart.Width / 2f, heart.Top + heart.Height / 2f), new SizeF(heart.Width * 0.1f, heart.Height * 0.06f), Math.Max(0.6f, heart.Height / 260f), progress, seed, flicker);
            using (Graphics graphics = Graphics.FromImage(image))
            {
                double rest = core != null ? Math.Max(0, Math.Min(1, (progress - 0.25) * 3)) : 1;
                Rectangle near = wide ? Rectangle.Intersect(Rectangle.Inflate(heart, heart.Width / 2, heart.Height / 12), new Rectangle(Point.Empty, size)) : new Rectangle(Point.Empty, size);
                if (near.Width < 4 || near.Height < 4) return image;
                int bars = (int)Math.Round((wide ? 2 + pick.Next(4) : 6 + pick.Next(7)) * (0.45 + 0.55 * fade) * rest);
                int unit = Math.Max(2, wide ? heart.Height / 50 : size.Height / 26);
                for (int i = 0; i < bars; i++)
                {
                    int y = near.Top + pick.Next(near.Height);
                    int tall = 1 + (int)(unit * (wide ? 0.6 : 6) * Math.Pow(pick.NextDouble(), 2.2));
                    int width = wide ? near.Width / 6 + pick.Next(Math.Max(1, near.Width / 2)) : near.Width / 4 + pick.Next(Math.Max(1, near.Width * 3 / 4));
                    int x = near.Left + pick.Next(Math.Max(1, near.Width - width));
                    int kind = pick.Next(10);
                    Color colour = kind < 4 ? Ink : kind < 8 ? Look.Red : Crimson;
                    int alpha = (int)((kind < 4 ? 180 + pick.Next(60) : 150 + pick.Next(100)) * fade);
                    if (alpha <= 0) continue;
                    using (Brush brush = new SolidBrush(Color.FromArgb(alpha, colour))) graphics.FillRectangle(brush, x, y, width, tall);
                    if (kind < 4 && tall > 3)
                        using (Brush edge = new SolidBrush(Color.FromArgb(alpha * 2 / 3, Look.Red)))
                        {
                            graphics.FillRectangle(edge, x, y, width, 1);
                            graphics.FillRectangle(edge, x, y + tall - 1, width, 1);
                        }
                    if (pick.Next(3) == 0)
                        using (Brush ghost = new SolidBrush(Color.FromArgb(alpha / 3, Look.Red))) graphics.FillRectangle(ghost, x + pick.Next(-near.Width / 16, near.Width / 16 + 1), y + tall + 1, width / 2, Math.Max(1, tall / 2));
                }
            }
            return image;
        }

        // The same bars, few, thin and faint, drawn straight onto someone else's picture: the light glitch that flickers behind
        // the icons while she throws them around.
        internal static void Light(Graphics graphics, Size size, double progress, int seed, int flicker)
        {
            Random pick = new Random(seed + flicker);
            double fade = Math.Max(0, Math.Min(1, (1 - progress) / 0.65));
            fade = fade * fade * (3 - 2 * fade);
            int bars = (int)Math.Round((3 + pick.Next(4)) * (0.45 + 0.55 * fade));
            for (int i = 0; i < bars; i++)
            {
                int tall = 1 + pick.Next(6), width = size.Width / 4 + pick.Next(Math.Max(1, size.Width * 3 / 4));
                int x = pick.Next(Math.Max(1, size.Width - width)), y = pick.Next(Math.Max(1, size.Height - tall));
                int kind = pick.Next(10);
                int alpha = (int)((kind < 4 ? 180 + pick.Next(60) : 150 + pick.Next(100)) * fade * 0.4);
                if (alpha <= 0) continue;
                using (Brush brush = new SolidBrush(Color.FromArgb(alpha, kind < 4 ? Ink : kind < 8 ? Look.Red : Crimson))) graphics.FillRectangle(brush, x, y, width, tall);
                if (pick.Next(3) == 0)
                    using (Brush ghost = new SolidBrush(Color.FromArgb(alpha / 3, Look.Red))) graphics.FillRectangle(ghost, x + pick.Next(-size.Width / 16, size.Width / 16 + 1), y + tall + 1, width / 2, Math.Max(1, tall / 2));
            }
        }

        internal static void Tendrils(Bitmap image, Rectangle room, PointF middle, SizeF spread, float unit, double progress, int seed, int flicker)
        {
            room = Rectangle.Intersect(room, new Rectangle(Point.Empty, image.Size));
            if (room.Width < 8 || room.Height < 8) return;
            double alpha = Math.Max(0, Math.Min(1, (0.97 - progress) / 0.17));
            alpha = alpha * alpha * (3 - 2 * alpha);
            if (alpha <= 0.01) return;
            Random shape = new Random(seed), jitter = new Random(seed ^ (flicker * 7919 + 1));
            double open = Math.Min(1, progress / 0.26);
            open = 1 - (1 - open) * (1 - open) * (1 - open);
            double clock = flicker / 30.0;
            List<PointF[]> spines = new List<PointF[]>();
            List<float[]> widths = new List<float[]>();
            int count = 4 + shape.Next(3);
            for (int i = 0; i < count; i++)
            {
                double angle = (i + 0.15 + shape.NextDouble() * 0.7) / count * 2 * Math.PI, dx = Math.Cos(angle), dy = Math.Sin(angle);
                float x = middle.X + (float)(dx * spread.Width), y = middle.Y + (float)(dy * spread.Height);
                double reach = Math.Min(dx > 0.01 ? (room.Right - 12 - x) / dx : dx < -0.01 ? (room.Left + 12 - x) / dx : 1e9, dy > 0.01 ? (room.Bottom - 12 - y) / dy : dy < -0.01 ? (room.Top + 12 - y) / dy : 1e9);
                double length = Math.Max(0, reach) * (0.6 + 0.32 * shape.NextDouble()), thick = (10 + shape.NextDouble() * 6) * unit;
                double close = Math.Max(0, Math.Min(1, (progress - 0.56 - 0.08 * shape.NextDouble()) / 0.3));
                close = Math.Round(close * close * (3 - 2 * close) * 6) / 6;
                Ribbon(spines, widths, shape, room, x, y, angle, length, thick, open * (1 - close), clock, unit, 2);
            }
            if (spines.Count == 0) return;
            float[] shiftX = new float[spines.Count], shiftY = new float[spines.Count];
            for (int v = 0; v < spines.Count; v++)
                if (jitter.NextDouble() < 0.08)
                {
                    shiftX[v] = (float)((jitter.Next(2) * 2 - 1) * (3 + jitter.Next(7)) * unit);
                    shiftY[v] = (float)((jitter.NextDouble() * 2 - 1) * 2 * unit);
                }
            using (Graphics graphics = Graphics.FromImage(image))
            {
                const int Soft = 4;
                using (Bitmap glow = new Bitmap(Math.Max(1, room.Width / Soft), Math.Max(1, room.Height / Soft), PixelFormat.Format32bppPArgb))
                {
                    using (Graphics blur = Graphics.FromImage(glow))
                    using (Brush haze = new SolidBrush(Color.FromArgb((int)(70 * alpha), 210, 12, 96)))
                    using (Brush halo = new SolidBrush(Color.FromArgb((int)(150 * alpha), 230, 10, 80)))
                    {
                        blur.SmoothingMode = SmoothingMode.AntiAlias;
                        for (int v = 0; v < spines.Count; v++) blur.FillPolygon(haze, Outline(spines[v], widths[v], 1f / Soft, 3.4f, 18 * unit, shiftX[v] - room.X, shiftY[v] - room.Y), FillMode.Winding);
                        for (int v = 0; v < spines.Count; v++) blur.FillPolygon(halo, Outline(spines[v], widths[v], 1f / Soft, 1.8f, 6 * unit, shiftX[v] - room.X, shiftY[v] - room.Y), FillMode.Winding);
                    }
                    using (Bitmap half = new Bitmap(Math.Max(1, room.Width / 2), Math.Max(1, room.Height / 2), PixelFormat.Format32bppPArgb))
                    {
                        using (Graphics soft = Graphics.FromImage(half))
                        {
                            soft.InterpolationMode = InterpolationMode.HighQualityBilinear;
                            soft.PixelOffsetMode = PixelOffsetMode.Half;
                            soft.DrawImage(glow, new Rectangle(0, 0, half.Width, half.Height), 0, 0, glow.Width, glow.Height, GraphicsUnit.Pixel);
                        }
                        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                        graphics.PixelOffsetMode = PixelOffsetMode.Half;
                        graphics.DrawImage(half, room, 0, 0, half.Width, half.Height, GraphicsUnit.Pixel);
                    }
                    graphics.PixelOffsetMode = PixelOffsetMode.Default;
                }
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                bool split = progress < 0.1 || jitter.Next(4) == 0;
                float cut = (2 + jitter.Next(3)) * unit;
                using (Brush cyan = new SolidBrush(Color.FromArgb((int)(170 * alpha), Shatter.Mint)))
                using (Brush violet = new SolidBrush(Color.FromArgb((int)(235 * alpha), Shatter.Violet)))
                using (Brush red = new SolidBrush(Color.FromArgb((int)(255 * alpha), 236, 6, 68)))
                    for (int v = 0; v < spines.Count; v++)
                    {
                        if (split) graphics.FillPolygon(cyan, Outline(spines[v], widths[v], 1, 1, 0, shiftX[v] + cut, shiftY[v] - cut * 0.4f), FillMode.Winding);
                        graphics.FillPolygon(violet, Outline(spines[v], widths[v], 1, 1, 0, shiftX[v] - 3 * unit, shiftY[v] + 3 * unit), FillMode.Winding);
                        graphics.FillPolygon(red, Outline(spines[v], widths[v], 1, 1, 0, shiftX[v], shiftY[v]), FillMode.Winding);
                    }
                graphics.SmoothingMode = SmoothingMode.None;
                using (Brush speck = new SolidBrush(Color.FromArgb((int)(210 * alpha), 255, 222, 232)))
                    for (int v = 0; v < spines.Count; v++)
                        for (int k = 1; k < spines[v].Length; k++)
                        {
                            PointF a = spines[v][k - 1], b = spines[v][k];
                            float girth = widths[v][k - 1], ex = b.X - a.X, ey = b.Y - a.Y, reach = (float)Math.Sqrt(ex * ex + ey * ey);
                            if (girth < 5 * unit || reach < 1) continue;
                            Random stars = new Random(seed ^ ((int)(spines[v][0].X * 7 + spines[v][0].Y * 13) * 977 + k * 131));
                            for (int dot = 0, dots = (int)(reach * girth / (180 * unit * unit)) + 1; dot < dots; dot++)
                            {
                                double along = stars.NextDouble(), across = (stars.NextDouble() * 2 - 1) * 0.3 * girth;
                                float dotSize = (1 + stars.Next(2)) * Math.Max(1, unit * 0.8f);
                                if (jitter.Next(4) == 0) continue;
                                graphics.FillRectangle(speck, a.X + ex * (float)along - ey / reach * (float)across + shiftX[v], a.Y + ey * (float)along + ex / reach * (float)across + shiftY[v], dotSize, dotSize);
                            }
                        }
                Color[] colours = { Look.Red, Hot, Color.White, Ink, Shatter.Violet, Shatter.Mint };
                for (int v = 0; v < spines.Count; v++)
                {
                    PointF[] spine = spines[v];
                    if (spine.Length < 3) continue;
                    PointF tip = spine[spine.Length - 1];
                    int blocks = progress > 0.55 ? 2 + jitter.Next(4) : jitter.Next(3);
                    float scatter = (float)(6 + 30 * Math.Max(0, progress - 0.5)) * unit;
                    for (int k = 0; k < blocks; k++)
                    {
                        float side = (2 + jitter.Next(3)) * unit;
                        using (Brush block = new SolidBrush(Color.FromArgb((int)(255 * alpha), colours[jitter.Next(colours.Length)])))
                            graphics.FillRectangle(block, tip.X + shiftX[v] + (float)((jitter.NextDouble() * 2 - 1) * scatter), tip.Y + shiftY[v] + (float)((jitter.NextDouble() * 2 - 1) * scatter), side * (1 + jitter.Next(4)), side);
                    }
                }
                graphics.CompositingMode = CompositingMode.SourceCopy;
                using (Brush hole = new SolidBrush(Color.Transparent))
                    for (int k = 0, holes = jitter.Next(5); k < holes; k++)
                    {
                        PointF[] spine = spines[jitter.Next(spines.Count)];
                        PointF at = spine[jitter.Next(spine.Length)];
                        graphics.FillRectangle(hole, at.X - (4 + jitter.Next(10)) * unit, at.Y - unit, (8 + jitter.Next(20)) * unit, (1 + jitter.Next(3)) * unit);
                    }
            }
            int bands = progress < 0.1 ? 3 + jitter.Next(3) : progress > 0.55 ? 2 + jitter.Next(5) : jitter.Next(4);
            if (bands == 0) return;
            BitmapData data = image.LockBits(room, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            try
            {
                int[] row = new int[room.Width], moved = new int[room.Width];
                for (int b = 0; b < bands; b++)
                {
                    int top = jitter.Next(room.Height), tall = Math.Max(1, (int)((2 + jitter.Next(14)) * unit)), shift = (int)((jitter.Next(2) * 2 - 1) * (5 + jitter.Next(18)) * unit);
                    for (int y = top; y < Math.Min(room.Height, top + tall); y++)
                    {
                        IntPtr line = data.Scan0 + y * data.Stride;
                        Marshal.Copy(line, row, 0, room.Width);
                        for (int x = 0; x < room.Width; x++) { int from = x - shift; moved[x] = from >= 0 && from < room.Width ? row[from] : 0; }
                        Marshal.Copy(moved, 0, line, room.Width);
                    }
                }
            }
            finally { image.UnlockBits(data); }
        }

        private static void Ribbon(List<PointF[]> spines, List<float[]> widths, Random shape, Rectangle room, float x, float y, double aim, double length, double thick, double shown, double clock, float unit, int depth)
        {
            int count = depth == 2 ? 4 + shape.Next(4) : 2 + shape.Next(2);
            double[] parts = new double[count];
            double total = 0;
            bool hook = shape.NextDouble() < 0.35;
            for (int i = 0; i < count; i++) { parts[i] = (0.35 + 1.3 * shape.NextDouble()) * (hook && i == count - 1 ? 0.55 : 1); total += parts[i]; }
            PointF[] spine = new PointF[count + 1];
            float[] width = new float[count + 1];
            double[] headings = new double[count + 1];
            spine[0] = new PointF(x, y);
            width[0] = (float)(thick * 0.9);
            headings[0] = aim;
            int side = shape.Next(2) * 2 - 1;
            double phase = shape.NextDouble() * 6.28, start = aim;
            float walkX = x, walkY = y;
            for (int i = 1; i <= count; i++)
            {
                aim += (shape.NextDouble() - 0.5) * 0.32;
                if (shape.NextDouble() < 0.7) side = -side;
                double bend = hook && i == count ? 1 + shape.NextDouble() * 0.6 : 0.22 + shape.NextDouble() * 0.48;
                double heading = aim + side * bend, step = length * parts[i - 1] / total;
                walkX += (float)(Math.Cos(heading) * step);
                walkY += (float)(Math.Sin(heading) * step);
                spine[i] = new PointF(walkX, walkY);
                headings[i] = heading;
                double bulge = 0.7 + 0.6 * shape.NextDouble();
                width[i] = i == count ? 0 : (float)(thick * Math.Pow(1 - (double)i / count, 0.45) * bulge);
            }
            float fit = 1, margin = 6;
            for (int i = 1; i <= count; i++)
            {
                float ex = spine[i].X - x, ey = spine[i].Y - y;
                if (spine[i].X < room.Left + margin && ex < 0) fit = Math.Min(fit, (x - room.Left - margin) / -ex);
                if (spine[i].X > room.Right - margin && ex > 0) fit = Math.Min(fit, (room.Right - margin - x) / ex);
                if (spine[i].Y < room.Top + margin && ey < 0) fit = Math.Min(fit, (y - room.Top - margin) / -ey);
                if (spine[i].Y > room.Bottom - margin && ey > 0) fit = Math.Min(fit, (room.Bottom - margin - y) / ey);
            }
            fit = Math.Max(0.2f, fit);
            for (int i = 1; i <= count; i++) spine[i] = new PointF(x + (spine[i].X - x) * fit, y + (spine[i].Y - y) * fit);
            const int Fine = 3;
            int ends = count * Fine;
            PointF[] line = new PointF[ends + 1];
            float[] girths = new float[ends + 1];
            double[] arc = new double[ends + 1];
            line[0] = spine[0];
            girths[0] = width[0];
            for (int i = 1; i <= count; i++)
            {
                float ex = spine[i].X - spine[i - 1].X, ey = spine[i].Y - spine[i - 1].Y;
                double bow = (shape.NextDouble() - 0.5) * 0.22, swell = 1 + shape.NextDouble() * 0.3, pinch = i < count && shape.NextDouble() < 0.4 ? 0.35 + shape.NextDouble() * 0.25 : 1;
                for (int k = 1; k <= Fine; k++)
                {
                    int n = (i - 1) * Fine + k;
                    double t = (double)k / Fine, lift = bow * 4 * t * (1 - t);
                    line[n] = new PointF(spine[i - 1].X + ex * (float)t - ey * (float)lift, spine[i - 1].Y + ey * (float)t + ex * (float)lift);
                    girths[n] = (float)((width[i - 1] + (width[i] - width[i - 1]) * t) * (k == Fine ? pinch : swell));
                    arc[n] = arc[n - 1] + Math.Sqrt((line[n].X - line[n - 1].X) * (line[n].X - line[n - 1].X) + (line[n].Y - line[n - 1].Y) * (line[n].Y - line[n - 1].Y));
                }
            }
            int forks = depth == 2 ? 1 + shape.Next(2) : depth == 1 ? shape.Next(2) : 0;
            for (int f = 0; f < forks; f++)
            {
                int at = 1 + shape.Next(Math.Max(1, count - 2)), from = at * Fine;
                double turn = (shape.Next(2) * 2 - 1) * (0.55 + shape.NextDouble() * 0.5), rest = Math.Max(1, arc[ends] - arc[from]);
                double reach = rest * (0.4 + shape.NextDouble() * 0.25);
                Ribbon(spines, widths, shape, room, line[from].X, line[from].Y, headings[at] + turn, reach, width[at] * 0.6, Math.Max(0, Math.Min(1, (shown * arc[ends] - arc[from]) / rest)), clock, unit, depth - 1);
            }
            double visible = shown * arc[ends];
            if (visible < 2) return;
            double taper = Math.Max(4 * unit, arc[ends] * 0.14);
            float swayX = (float)-Math.Sin(start), swayY = (float)Math.Cos(start);
            List<PointF> points = new List<PointF>();
            List<float> sizes = new List<float>();
            for (int i = 0; i <= ends; i++)
            {
                PointF point = line[i];
                float girth = (float)(girths[i] * Math.Min(1, (visible - arc[i]) / taper));
                bool last = arc[i] >= visible;
                if (last)
                {
                    double t = (visible - arc[i - 1]) / Math.Max(0.001, arc[i] - arc[i - 1]);
                    point = new PointF(line[i - 1].X + (float)((line[i].X - line[i - 1].X) * t), line[i - 1].Y + (float)((line[i].Y - line[i - 1].Y) * t));
                    girth = 0;
                }
                float sway = (float)(Math.Sin(clock * 3.6 + i * 0.37 + phase) * 1.8 * unit * arc[i] / Math.Max(1, arc[ends]));
                points.Add(new PointF(point.X + swayX * sway, point.Y + swayY * sway));
                sizes.Add(girth);
                if (last) break;
            }
            spines.Add(points.ToArray());
            widths.Add(sizes.ToArray());
        }

        private static PointF[] Outline(PointF[] spine, float[] width, float scale, float grow, float extra, float shiftX, float shiftY)
        {
            int n = spine.Length;
            PointF[] edge = new PointF[n * 2];
            for (int i = 0; i < n; i++)
            {
                PointF a = spine[Math.Max(0, i - 1)], b = spine[i], c = spine[Math.Min(n - 1, i + 1)];
                double inX = b.X - a.X, inY = b.Y - a.Y, outX = c.X - b.X, outY = c.Y - b.Y;
                double inLength = Math.Sqrt(inX * inX + inY * inY), outLength = Math.Sqrt(outX * outX + outY * outY);
                if (inLength < 0.001) { inX = outX; inY = outY; inLength = outLength; }
                if (outLength < 0.001) { outX = inX; outY = inY; outLength = inLength; }
                if (inLength < 0.001) { inX = outX = 1; inY = outY = 0; inLength = outLength = 1; }
                double firstX = -inY / inLength, firstY = inX / inLength, nextX = -outY / outLength, nextY = outX / outLength;
                double mx = firstX + nextX, my = firstY + nextY, ml = Math.Sqrt(mx * mx + my * my);
                if (ml < 0.001) { mx = firstX; my = firstY; ml = 1; }
                mx /= ml;
                my /= ml;
                double half = (width[i] * grow + (width[i] > 0 ? extra : 0)) / 2 / Math.Max(0.4, mx * firstX + my * firstY);
                edge[i] = new PointF((float)((b.X + mx * half + shiftX) * scale), (float)((b.Y + my * half + shiftY) * scale));
                edge[n * 2 - 1 - i] = new PointF((float)((b.X - mx * half + shiftX) * scale), (float)((b.Y - my * half + shiftY) * scale));
            }
            return edge;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ticks.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class Shatter : Overlay
    {
        internal sealed class Shard
        {
            internal float X;
            internal float Y;
            internal float Size;
            internal float Angle;
            internal float Spin;
            internal float Way;
            internal float Speed;
            internal float Rise;
            internal float Delay;
            internal Color Colour;
        }

        internal const double LeaveLength = 0.95;
        internal const double ArriveLength = 0.72;
        internal const double Handoff = 0.42;
        internal static readonly Color Violet = Color.FromArgb(122, 60, 255);
        internal static readonly Color Mint = Color.FromArgb(30, 240, 138);
        private readonly Beat ticks = new Beat();
        private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        private readonly Random random = new Random();
        private Bitmap picture;
        private List<Shard> shards;
        private Rectangle area;
        private Point at;
        private bool leaving;
        private float scale;
        private int seed;
        private int used;

        internal Shatter() : base("Capri shatter")
        {
            ticks.Interval = 33;
            ticks.Tick += delegate { Step(); };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams value = base.CreateParams;
                value.ExStyle |= 0x00000020;
                return value;
            }
        }

        internal static Rectangle Room(Rectangle canvas) { return Rectangle.FromLTRB(canvas.Left - canvas.Width * 3 / 4, canvas.Top - canvas.Height, canvas.Right + canvas.Width * 3 / 4, canvas.Bottom + canvas.Height / 5); }

        internal void Play(Bitmap self, Point canvas, Rectangle screen, bool leave, int size)
        {
            Stop();
            area = Rectangle.Intersect(Room(new Rectangle(canvas, self.Size)), screen);
            if (area.Width < 8 || area.Height < 8) { self.Dispose(); return; }
            picture = self;
            scale = size / 240f;
            at = new Point(canvas.X - area.Left, canvas.Y - area.Top);
            leaving = leave;
            seed = random.Next();
            shards = Cut(self, scale, leave, seed);
            watch.Reset();
            watch.Start();
            Step();
            ticks.Start();
        }

        internal void Stop()
        {
            ticks.Stop();
            if (Visible) Hide();
            if (picture != null) { picture.Dispose(); picture = null; }
        }

        internal void Rest(int now)
        {
            if (unchecked(now - used) >= 600000) Forget();
        }

        private void Step()
        {
            double t = watch.Elapsed.TotalSeconds;
            if (picture == null || t >= (leaving ? LeaveLength : ArriveLength)) { Stop(); return; }
            Present(Frame(area.Size, picture, at, shards, t, leaving, scale, seed, (int)(t * 30)), area.Location);
            used = Environment.TickCount;
        }

        private static double Smooth(double x)
        {
            x = Math.Max(0, Math.Min(1, x));
            return x * x * (3 - 2 * x);
        }

        internal static List<Shard> Cut(Bitmap self, float scale, bool leave, int seed)
        {
            Random pick = new Random(seed);
            List<Shard> made = new List<Shard>();
            int step = Math.Max(6, (int)Math.Round(9 * scale));
            float middleX = self.Width / 2f, middleY = self.Height / 2f;
            Color[] accents = { Violet, Mint, Color.White, Look.Red, Look.Pink };
            for (int y = step / 2; y < self.Height; y += step)
                for (int x = step / 2; x < self.Width; x += step)
                {
                    Color seen = self.GetPixel(x, y);
                    if (seen.A < 140) continue;
                    Shard shard = new Shard();
                    shard.X = x + (float)(pick.NextDouble() - 0.5) * step * 0.6f;
                    shard.Y = y + (float)(pick.NextDouble() - 0.5) * step * 0.6f;
                    shard.Size = step * (0.55f + 0.6f * (float)pick.NextDouble());
                    shard.Angle = (float)(pick.NextDouble() * Math.PI);
                    shard.Spin = (float)((pick.NextDouble() * 2 - 1) * 9);
                    shard.Way = (float)(Math.Atan2(y - middleY, x - middleX) + (pick.NextDouble() * 2 - 1) * 0.9);
                    shard.Speed = (float)((170 + pick.NextDouble() * 430) * scale);
                    shard.Rise = (float)((40 + pick.NextDouble() * 200) * scale);
                    shard.Delay = (float)(leave ? 0.1 + 0.12 * (1 - y / (double)self.Height) + pick.NextDouble() * 0.14 : 0.04 + pick.NextDouble() * 0.12);
                    bool chunk = pick.Next(100) < 9;
                    if (chunk) shard.Size *= 2.2f;
                    shard.Colour = chunk || pick.Next(10) < 3 ? accents[pick.Next(accents.Length)] : Color.FromArgb(255, seen.R, seen.G, seen.B);
                    made.Add(shard);
                }
            return made;
        }

        internal static Bitmap Frame(Size size, Bitmap self, Point at, List<Shard> shards, double t, bool leave, float scale, int seed, int flicker)
        {
            Bitmap image = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            Random pick = new Random(seed + flicker * 7919);
            double length = leave ? LeaveLength : ArriveLength;
            float middleX = at.X + self.Width / 2f, middleY = at.Y + self.Height * 0.45f, feet = at.Y + self.Height * 0.9f;
            using (Graphics graphics = Graphics.FromImage(image))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
                if (leave) Beam(graphics, middleX, 0, feet, t - 0.45, 0.06, 0.12, 0.33, true, scale, pick);
                else Beam(graphics, middleX, 0, feet, t, 0.08, 0.12, 0.26, false, scale, pick);
                double shown = leave ? 1 - Smooth((t - 0.14) / 0.2) : t < Handoff + 0.05 ? Smooth((t - 0.28) / 0.12) : 0;
                double glitch = leave ? Math.Min(1, 0.35 + t / 0.12) : 1 - Smooth((t - 0.34) / 0.1) * 0.6;
                if (shown > 0.01) Sliced(graphics, self, at, shown, glitch, scale, pick);
                PointF[] corners = new PointF[4];
                foreach (Shard shard in shards)
                {
                    float x, y, tall, alpha;
                    if (leave)
                    {
                        double life = t - shard.Delay;
                        if (life < 0) continue;
                        double travel = (1 - Math.Exp(-3 * life)) / 3;
                        x = shard.X + (float)(Math.Cos(shard.Way) * shard.Speed * travel);
                        y = shard.Y + (float)(Math.Sin(shard.Way) * shard.Speed * travel * 0.6 - shard.Rise * life);
                        tall = shard.Size * (float)(1 - 0.55 * Smooth(life / 0.7));
                        alpha = (float)(1 - Smooth((t - (length - 0.32)) / 0.32));
                    }
                    else
                    {
                        double land = 0.2 + shard.Delay, start = land - 0.24;
                        if (t < start) continue;
                        double left = 1 - Smooth((t - start) / 0.24);
                        x = shard.X + (float)(Math.Cos(shard.Way) * shard.Speed * 0.38 * left);
                        y = shard.Y + (float)(Math.Sin(shard.Way) * shard.Speed * 0.38 * left * 0.6 - shard.Rise * 0.5 * left);
                        tall = shard.Size * (float)(0.6 + 0.4 * (1 - left));
                        alpha = (float)(Smooth((t - start) / 0.1) * (1 - Smooth((t - Handoff) / 0.06)));
                    }
                    if (alpha <= 0.01 || tall <= 0.5f) continue;
                    double turn = shard.Angle + shard.Spin * t;
                    float c = (float)Math.Cos(turn), s = (float)Math.Sin(turn), wide = tall * 0.5f, px = at.X + x, py = at.Y + y;
                    corners[0] = new PointF(px + tall * s, py - tall * c);
                    corners[1] = new PointF(px + wide * c, py + wide * s);
                    corners[2] = new PointF(px - tall * s, py + tall * c);
                    corners[3] = new PointF(px - wide * c, py - wide * s);
                    using (Brush fill = new SolidBrush(Color.FromArgb((int)(255 * alpha), shard.Colour))) graphics.FillPolygon(fill, corners);
                }
                if (!leave) Lines(graphics, middleX, middleY, (t - 0.3) / 0.42, scale, seed);
            }
            return image;
        }

        private static void Beam(Graphics graphics, float middle, float top, float bottom, double b, double rise, double hold, double fall, bool up, float scale, Random pick)
        {
            if (b < 0 || b > rise + hold + fall) return;
            double grown = Smooth(b / rise);
            double wide = 30 * scale * (b < rise ? grown : 1 - Smooth((b - rise - hold) / fall));
            if (wide < 0.6) return;
            float upper = up ? (float)(bottom - (bottom - top) * grown) : top;
            float lower = up ? bottom : (float)(top + (bottom - top) * grown);
            if (lower - upper < 2) return;
            float w = (float)wide, rows = Math.Max(8, 14 * scale);
            List<PointF> left = new List<PointF>(), right = new List<PointF>();
            for (float y = upper; ; y += rows)
            {
                float row = Math.Min(y, lower);
                left.Add(new PointF(middle - w / 2 - (float)(pick.NextDouble() * w * 0.35), row));
                right.Add(new PointF(middle + w / 2 + (float)(pick.NextDouble() * w * 0.35), row));
                if (row >= lower) break;
            }
            right.Reverse();
            List<PointF> outline = new List<PointF>(left);
            outline.AddRange(right);
            RectangleF haze = new RectangleF(middle - w * 1.4f, upper, w * 2.8f, lower - upper);
            using (LinearGradientBrush glow = new LinearGradientBrush(haze, Color.Transparent, Color.Transparent, LinearGradientMode.Horizontal))
            {
                ColorBlend blend = new ColorBlend();
                blend.Colors = new[] { Color.FromArgb(0, Violet), Color.FromArgb(90, Violet), Color.FromArgb(0, Violet) };
                blend.Positions = new[] { 0f, 0.5f, 1f };
                glow.InterpolationColors = blend;
                graphics.FillRectangle(glow, haze);
            }
            using (Pen edge = new Pen(Violet, Math.Max(2, 3 * scale))) graphics.DrawPolygon(edge, outline.ToArray());
            using (Brush body = new SolidBrush(Look.Red)) graphics.FillPolygon(body, outline.ToArray());
            using (Brush core = new SolidBrush(Color.FromArgb(245, 255, 255, 255))) graphics.FillRectangle(core, middle - w * 0.16f, upper, w * 0.32f, lower - upper);
            using (Brush flash = new SolidBrush(Color.FromArgb((int)(150 * Math.Min(1, wide / (30 * scale))), 255, 255, 255))) graphics.FillEllipse(flash, middle - w * 1.6f, lower - w * 0.35f, w * 3.2f, w * 0.7f);
        }

        // Her picture in slices that slide apart, with a colour split either side. Her ribbons use it too, split in her own colours.
        internal static void Sliced(Graphics graphics, Bitmap self, Point at, double shown, double glitch, float scale, Random pick, Color? one = null, Color? other = null)
        {
            using (ImageAttributes plain = Tint(Color.Empty, shown))
            using (ImageAttributes green = Tint(one ?? Mint, shown * 0.6 * glitch))
            using (ImageAttributes violet = Tint(other ?? Violet, shown * 0.6 * glitch))
            {
                float shift = (float)(4 * scale * glitch);
                for (int top = 0; top < self.Height; )
                {
                    int tall = Math.Min(self.Height - top, Math.Max(3, (int)(self.Height * (0.03 + pick.NextDouble() * 0.13))));
                    float off = pick.Next(3) == 0 ? (float)((pick.NextDouble() * 2 - 1) * 18 * scale * glitch) : 0;
                    foreach (KeyValuePair<ImageAttributes, float> layer in new[] { new KeyValuePair<ImageAttributes, float>(green, off - shift), new KeyValuePair<ImageAttributes, float>(violet, off + shift), new KeyValuePair<ImageAttributes, float>(plain, off) })
                        graphics.DrawImage(self, new Rectangle(at.X + (int)Math.Round(layer.Value), at.Y + top, self.Width, tall), 0, top, self.Width, tall, GraphicsUnit.Pixel, layer.Key);
                    top += tall;
                }
            }
            Color[] bars = { Color.White, one ?? Mint, other ?? Look.Red, other ?? Violet };
            for (int i = 0, count = (int)Math.Round(5 * glitch); i < count; i++)
            {
                int y = at.Y + (int)(self.Height * (0.1 + pick.NextDouble() * 0.8));
                int width = (int)(self.Width * (0.25 + pick.NextDouble() * 0.5));
                int x = at.X + (int)(self.Width * (0.5 + (pick.NextDouble() - 0.5) * 0.5)) - width / 2;
                using (Brush bar = new SolidBrush(Color.FromArgb((int)(210 * shown), bars[pick.Next(bars.Length)]))) graphics.FillRectangle(bar, x, y, width, Math.Max(2, (int)((1 + pick.Next(3)) * scale)));
            }
        }

        // How far Under can reach past the sides of her cell, in pixels of her 384-tall art.
        internal const float UnderReach = 34;

        // Her glitch on her artist's standing set, drawn under her before her frame goes on top: mint and violet ghosts of that
        // same frame, some of its bands knocked sideways, and a few stray bars. Her own frame stays whole over it, so it shows
        // around her edges the way the old glitch strip did. cell is her frame in strip, target where it's drawn, and strength
        // how hard this step glitches, 0 to 1; the same seed draws the same picture.
        internal static void Under(Graphics graphics, Bitmap strip, Rectangle cell, RectangleF target, double strength, int seed)
        {
            if (strength <= 0) return;
            Random pick = new Random(seed);
            float unit = target.Height / 384f;
            float shift = (float)((3 + 5 * strength) * unit);
            // Her one frame is scaled once to the size she's drawn at, and tinted from that, so the bands are plain copies. Drawn
            // straight from her 60-frame strip with a tint, GDI+ works through far more of it than each band, and a step took a second.
            int w = Math.Max(1, (int)Math.Ceiling(target.Width)), h = Math.Max(1, (int)Math.Ceiling(target.Height));
            Bitmap own = new Bitmap(w, h, PixelFormat.Format32bppPArgb), green = null, violet = null;
            try
            {
                Rectangle whole = new Rectangle(0, 0, w, h);
                using (Graphics paper = Graphics.FromImage(own))
                {
                    paper.CompositingMode = CompositingMode.SourceCopy;
                    paper.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    paper.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    paper.DrawImage(strip, new RectangleF(0, 0, target.Width, target.Height), cell, GraphicsUnit.Pixel);
                }
                green = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                violet = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (ImageAttributes tint = Tint(Mint, 0.15 + 0.75 * strength))
                using (Graphics paper = Graphics.FromImage(green)) paper.DrawImage(own, whole, 0, 0, w, h, GraphicsUnit.Pixel, tint);
                using (ImageAttributes tint = Tint(Violet, 0.15 + 0.75 * strength))
                using (Graphics paper = Graphics.FromImage(violet)) paper.DrawImage(own, whole, 0, 0, w, h, GraphicsUnit.Pixel, tint);
                // The bands go down whole pixels apart, copied pixel for pixel: a glitch's edges are meant to be hard.
                GraphicsState kept = graphics.Save();
                graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                float left = (float)Math.Round(target.X), high = (float)Math.Round(target.Y);
                for (int top = 0; top < h; )
                {
                    int tall = Math.Min(h - top, Math.Max(3, (int)(h * (0.03 + pick.NextDouble() * 0.13))));
                    float off = pick.Next(3) == 0 ? (float)((pick.NextDouble() * 2 - 1) * 22 * unit * strength) : 0;
                    Rectangle from = new Rectangle(0, top, w, tall);
                    foreach (KeyValuePair<Bitmap, float> layer in new[] { new KeyValuePair<Bitmap, float>(green, off - shift), new KeyValuePair<Bitmap, float>(violet, off + shift), new KeyValuePair<Bitmap, float>(off != 0 ? own : null, off) })
                        if (layer.Key != null) graphics.DrawImage(layer.Key, new RectangleF(left + (float)Math.Round(layer.Value), high + top, w, tall), from, GraphicsUnit.Pixel);
                    top += tall;
                }
                graphics.Restore(kept);
            }
            finally
            {
                own.Dispose();
                if (green != null) green.Dispose();
                if (violet != null) violet.Dispose();
            }
            Color[] bars = { Color.White, Mint, Look.Red, Violet };
            float middle = target.X + target.Width / 2, room = target.Width / 2 + (UnderReach - 2) * unit;
            for (int i = 0, count = (int)Math.Round(5 * strength); i < count; i++)
            {
                float y = target.Y + target.Height * (float)(0.1 + pick.NextDouble() * 0.8);
                float width = Math.Min(room * 2, target.Width * (float)(0.3 + pick.NextDouble() * 0.6));
                float x = Math.Max(middle - room, Math.Min(middle + room - width, middle + target.Width * (float)((pick.NextDouble() - 0.5) * 0.6) - width / 2));
                using (Brush bar = new SolidBrush(Color.FromArgb((int)(40 + 180 * strength), bars[pick.Next(bars.Length)]))) graphics.FillRectangle(bar, x, y, width, Math.Max(1.5f, (1 + pick.Next(3)) * 1.3f * unit));
            }
        }

        private static ImageAttributes Tint(Color colour, double alpha)
        {
            ImageAttributes tint = new ImageAttributes();
            float a = (float)Math.Max(0, Math.Min(1, alpha));
            ColorMatrix matrix = colour.IsEmpty
                ? new ColorMatrix(new[] { new float[] { 1, 0, 0, 0, 0 }, new float[] { 0, 1, 0, 0, 0 }, new float[] { 0, 0, 1, 0, 0 }, new float[] { 0, 0, 0, a, 0 }, new float[] { 0, 0, 0, 0, 1 } })
                : new ColorMatrix(new[] { new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, a, 0 }, new float[] { colour.R / 255f, colour.G / 255f, colour.B / 255f, 0, 1 } });
            tint.SetColorMatrix(matrix);
            return tint;
        }

        private static void Lines(Graphics graphics, float middleX, float middleY, double u, float scale, int seed)
        {
            if (u <= 0 || u >= 1) return;
            Random pick = new Random(seed);
            Color[] colours = { Color.White, Color.White, Color.White, Look.Red, Violet };
            float near = 120 * scale * (float)(0.7 + 0.9 * Smooth(u));
            int alpha = (int)(235 * (1 - Smooth((u - 0.35) / 0.65)));
            for (int i = 0; i < 28; i++)
            {
                double angle = (i + pick.NextDouble() * 0.7) / 28 * 2 * Math.PI;
                float inner = near * (float)(0.85 + pick.NextDouble() * 0.5), outer = inner + 150 * scale * (float)(0.5 + pick.NextDouble());
                float thick = (float)((2 + pick.NextDouble() * 6) * scale);
                Color colour = colours[pick.Next(colours.Length)];
                float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
                PointF[] wedge = { new PointF(middleX + c * inner, middleY + s * inner * 0.8f), new PointF(middleX + c * outer - s * thick, middleY + (s * outer + c * thick) * 0.8f), new PointF(middleX + c * outer + s * thick, middleY + (s * outer - c * thick) * 0.8f) };
                using (Brush fill = new SolidBrush(Color.FromArgb(alpha, colour))) graphics.FillPolygon(fill, wedge);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { ticks.Dispose(); if (picture != null) { picture.Dispose(); picture = null; } }
            base.Dispose(disposing);
        }
    }

    internal sealed class Takeover : Overlay
    {
        internal const double FaceAt = 0.12;
        internal const double FaceIn = 0.3;
        internal const double FlyAt = 0.95;
        internal const double FlyLength = 0.45;
        internal const double BadgeAt = 1.3;
        internal const double Settled = 1.75;
        internal const double LeaveLength = 0.32;
        internal const double VineLength = 1.6;
        internal static readonly RectangleF FacePlate = new RectangleF(140, 145, 110, 110);
        internal static readonly RectangleF Zoom = new RectangleF(45, 45, 300, 300);
        internal static readonly StringFormat Spaced = Typographic();
        // Her face tearing through the window first is off for now (too intrusive, Lachy 27 Oct 2026); the badge and brackets still show.
        internal static bool HackIn;
        internal static Bitmap Face;
        private static Bitmap painted, minted, bruised, paintedFace;
        private static RectangleF paintedFrom;
        private readonly Beat ticks = new Beat();
        private readonly System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        private readonly Random random = new Random();
        private IntPtr window;
        private string app = "";
        private Rectangle box;
        private Rectangle screen;
        private Rectangle shownBox;
        private double started = -1;
        private double leaving = -1;
        private double nextFlicker;
        private double flickerUntil;
        private bool clean;
        private int seed;
        private float scale = 1;

        internal Takeover() : base("Capri control")
        {
            ticks.Interval = 33;
            ticks.Tick += delegate { Step(); };
        }

        [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams value = base.CreateParams;
                value.ExStyle |= 0x00000020;
                return value;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { SetWindowDisplayAffinity(Handle, 0x11); } catch (EntryPointNotFoundException) { }
        }

        internal bool Active { get { return started >= 0 && leaving < 0; } }

        internal IntPtr Window { get { return window; } }

        private double Now { get { return watch.Elapsed.TotalSeconds; } }

        internal void Follow(IntPtr handle, string name, Rectangle bounds, float size)
        {
            Rectangle seen;
            if (handle == IntPtr.Zero) return;
            scale = Math.Max(0.8f, Math.Min(1.6f, size));
            if (Ledges.Showing(handle, out seen)) bounds = seen;
            if (bounds.Width < 60 || bounds.Height < 40) return;
            app = name;
            if (Active && handle == window) return;
            bool moving = Active;
            window = handle;
            box = bounds;
            screen = Screen.FromRectangle(bounds).Bounds;
            leaving = -1;
            clean = false;
            if (!moving) { started = HackIn ? Now : Now - Settled; seed = random.Next(); }
            else if (Now - started > Settled) started = Now - (HackIn ? BadgeAt : Settled);
            nextFlicker = Now + 4 + random.NextDouble() * 3;
            ticks.Start();
            Step();
            Reader.Say(this, "Capri is controlling " + (string.IsNullOrWhiteSpace(name) ? "a window" : name) + ".", true);
        }

        internal void Release()
        {
            if (!Active) return;
            leaving = Now;
            clean = false;
        }

        internal void Stop()
        {
            ticks.Stop();
            started = -1;
            leaving = -1;
            window = IntPtr.Zero;
            if (Visible) Hide();
        }

        private void Step()
        {
            double now = Now, t = now - started;
            if (started < 0) { ticks.Stop(); return; }
            if (leaving >= 0 && now - leaving >= LeaveLength) { Stop(); return; }
            Rectangle seen;
            if (Ledges.Showing(window, out seen)) box = seen;
            else if (leaving < 0) { Release(); now = Now; }
            bool moving = t < Settled || leaving >= 0;
            if (!moving && now >= nextFlicker) { flickerUntil = now + 0.12; nextFlicker = now + 4 + random.NextDouble() * 3; }
            bool flicking = now < flickerUntil;
            if (!moving && !flicking && clean && box == shownBox) return;
            Rectangle area = t < Settled ? screen : Rectangle.Intersect(Rectangle.Inflate(box, 8, 8), screen);
            if (area.Width < 8 || area.Height < 8) return;
            Rectangle inside = new Rectangle(box.X - area.X, box.Y - area.Y, box.Width, box.Height);
            Present(Frame(area.Size, inside, app, t, leaving >= 0 ? (now - leaving) / LeaveLength : 0, flicking ? seed + (int)(now * 30) : -1, Face, scale, seed), area.Location);
            clean = !moving && !flicking;
            shownBox = box;
        }

        private static StringFormat Typographic()
        {
            StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone();
            format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            return format;
        }

        private static double Smooth(double x)
        {
            x = Math.Max(0, Math.Min(1, x));
            return x * x * (3 - 2 * x);
        }

        private static double Back(double x)
        {
            x = Math.Max(0, Math.Min(1, x)) - 1;
            return x * x * (2.7 * x + 1.7) + 1;
        }

        internal static Bitmap Frame(Size size, Rectangle box, string app, double t, double gone, int glitch, Bitmap face, float scale, int seed)
        {
            Bitmap image = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            double fade = 1 - Smooth(gone);
            if (fade <= 0) return image;
            Random pick = new Random(glitch >= 0 ? glitch : (int)(t * 30) * 7919 + 13);
            float unit = Math.Max(0.6f, Math.Min(1.6f, box.Height / 560f)), hole = (float)Math.Min(box.Height * 0.24, size.Height * 0.28);
            PointF centre = new PointF(box.Left + box.Width / 2f, box.Top + box.Height / 2f);
            double torn = Back((t - FaceAt) / 0.24), vine = (t - 0.08) / (VineLength - 0.08);
            float ring = hole * 0.75f * (float)Math.Max(0.15, Math.Min(1, torn));
            if (vine > 0 && t < VineLength) Tear.Tendrils(image, Rectangle.Inflate(box, box.Width / 30, box.Height / 30), centre, new SizeF(ring, ring), unit, gone > 0 ? Math.Max(vine, 0.8 + 0.17 * gone) : vine, seed, (int)(t * 30));
            using (Graphics graphics = Graphics.FromImage(image))
            using (Font font = Look.Mono(11 * scale, FontStyle.Bold))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                string lead = "CAPRI IS CONTROLLING ", name = app.ToUpperInvariant();
                float tall = 26 * scale, icon = 20 * scale, pad = 7 * scale;
                float leadWide = graphics.MeasureString(lead, font, PointF.Empty, Spaced).Width;
                float nameWide = graphics.MeasureString(name, font, PointF.Empty, Spaced).Width;
                float wide = pad + icon + pad + leadWide + nameWide + pad * 1.4f;
                float top = Math.Max(4 * scale, box.Top + 6 * scale);
                float middle = box.Left + box.Width / 2f;
                RectangleF iconAt = new RectangleF(middle - wide / 2 + pad, top + (tall - icon) / 2, icon, icon);
                if (t < 0.2) Hits(graphics, box, t / 0.2 + gone, unit, pick);
                if (t < FlyAt + FlyLength + 0.1) Border(graphics, box, Smooth((t - 0.08) / 0.2) * (1 - Smooth((t - FlyAt - FlyLength * 0.5) / 0.3)) * fade, scale, pick);
                if (t >= FlyAt + FlyLength * 0.6) Brackets(graphics, box, Smooth((t - FlyAt - FlyLength * 0.6) / 0.25) * fade, scale);
                if (t >= BadgeAt)
                {
                    double open = Smooth((t - BadgeAt) / 0.18);
                    float shownWide = icon + pad * 2 + (float)((wide - icon - pad * 2) * open);
                    float shake = glitch >= 0 ? (float)((pick.NextDouble() * 2 - 1) * 6 * scale) : 0;
                    RectangleF slab = new RectangleF(middle - wide / 2 + shake, top, shownWide, tall);
                    Badge(graphics, slab, iconAt, lead, name, font, pad, icon, Smooth((t - BadgeAt - 0.08) / 0.3), fade, face, glitch >= 0, pick, scale);
                }
                if (face != null && t >= FaceAt && t < FlyAt + FlyLength)
                {
                    double fly = Smooth((t - FlyAt) / FlyLength);
                    float bob = (float)(Math.Sin(t * 7) * 3 * scale * (1 - fly));
                    PointF from = new PointF(centre.X, centre.Y + bob);
                    PointF to = new PointF(iconAt.X + icon / 2, iconAt.Y + icon / 2);
                    double flick = t < FaceAt + 0.2 && pick.Next(3) == 0 ? 0.35 : 1;
                    for (int ghost = 2; ghost >= 0; ghost--)
                    {
                        double p = Math.Max(0, fly - ghost * 0.09);
                        if (ghost > 0 && (fly <= 0 || fly >= 1)) continue;
                        float side = (float)(Math.Exp(Math.Log(hole * 2) + (Math.Log(icon) - Math.Log(hole * 2)) * p) * Math.Max(0.02, torn));
                        PointF at = new PointF(from.X + (to.X - from.X) * (float)p, from.Y + (to.Y - from.Y) * (float)p);
                        float q = (float)p;
                        RectangleF source = new RectangleF(Zoom.X + (FacePlate.X - Zoom.X) * q, Zoom.Y + (FacePlate.Y - Zoom.Y) * q, Zoom.Width + (FacePlate.Width - Zoom.Width) * q, Zoom.Height + (FacePlate.Height - Zoom.Height) * q);
                        double slices = ghost > 0 ? 0.6 : t < FaceAt + FaceIn ? 1 - (t - FaceAt) / FaceIn : pick.Next(9) == 0 ? 0.5 : 0;
                        Portal(graphics, face, at, side, source, (ghost == 0 ? flick : 0.32 / ghost) * fade, slices, ghost == 1 ? Shatter.Violet : ghost == 2 ? Shatter.Mint : Color.Empty, scale, unit, p, seed, pick);
                    }
                }
            }
            return image;
        }

        private static Bitmap Baked(Bitmap face, int span, RectangleF source, Color tint)
        {
            Bitmap art = new Bitmap(span, span, PixelFormat.Format32bppPArgb);
            using (Graphics paint = Graphics.FromImage(art))
            using (ImageAttributes look = Tint(tint, tint.IsEmpty ? 1 : 0.55))
            {
                paint.InterpolationMode = InterpolationMode.HighQualityBilinear;
                paint.PixelOffsetMode = PixelOffsetMode.Half;
                paint.DrawImage(face, new Rectangle(0, 0, span, span), source.X, source.Y, source.Width, source.Height, GraphicsUnit.Pixel, look);
            }
            return art;
        }

        private static void Portal(Graphics graphics, Bitmap face, PointF at, float side, RectangleF source, double alpha, double slices, Color tint, float scale, float unit, double square, int seed, Random pick)
        {
            if (side < 2 || alpha <= 0.01) return;
            Random shape = new Random(seed ^ 0x5bd1);
            const int Points = 14;
            PointF[] edge = new PointF[Points], rim = new PointF[Points], lip = new PointF[Points];
            float band = Math.Max(3 * unit, side * 0.05f), drop = 3 * unit * (float)(1 - square);
            for (int i = 0; i < Points; i++)
            {
                double angle = (i + 0.3 * shape.NextDouble()) / Points * 2 * Math.PI - Math.PI / 2;
                double jag = i % 2 == 0 ? 0.94 + 0.16 * shape.NextDouble() : 0.6 + 0.2 * shape.NextDouble();
                double reach = (jag + (1 / Math.Max(Math.Abs(Math.Cos(angle)), Math.Abs(Math.Sin(angle))) - jag) * square) * side / 2;
                float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
                edge[i] = new PointF(at.X + cos * (float)reach, at.Y + sin * (float)reach);
                rim[i] = new PointF(at.X + cos * ((float)reach + band), at.Y + sin * ((float)reach + band));
                lip[i] = new PointF(rim[i].X - drop, rim[i].Y + drop);
            }
            int a = (int)(255 * Math.Max(0, Math.Min(1, alpha)));
            if (!tint.IsEmpty)
            {
                using (Brush ghost = new SolidBrush(Color.FromArgb(a, tint))) graphics.FillPolygon(ghost, rim);
                return;
            }
            using (Brush violet = new SolidBrush(Color.FromArgb(a, Shatter.Violet))) graphics.FillPolygon(violet, lip);
            using (Brush red = new SolidBrush(Color.FromArgb(a, 236, 6, 68))) graphics.FillPolygon(red, rim);
            using (Brush dark = new SolidBrush(Color.FromArgb(a, 10, 8, 14))) graphics.FillPolygon(dark, edge);
            int span = Math.Max(2, (int)Math.Ceiling(side * 1.08f));
            if (painted == null || painted.Width != span || paintedFrom != source || paintedFace != face)
            {
                foreach (Bitmap old in new[] { painted, minted, bruised }) if (old != null) old.Dispose();
                painted = Baked(face, span, source, Color.Empty);
                minted = bruised = null;
                paintedFrom = source;
                paintedFace = face;
            }
            Bitmap art = painted;
            if (slices > 0.01 || alpha < 0.999)
            {
                if (slices > 0.25 && minted == null)
                {
                    minted = Baked(face, span, source, Shatter.Mint);
                    bruised = Baked(face, span, source, Shatter.Violet);
                }
                art = new Bitmap(span, span, PixelFormat.Format32bppPArgb);
                using (Graphics paint = Graphics.FromImage(art))
                using (ImageAttributes look = Tint(Color.Empty, alpha))
                {
                    paint.InterpolationMode = InterpolationMode.NearestNeighbor;
                    int shift = (int)(6 * scale * slices);
                    for (float done = 0; done < 1; )
                    {
                        float part = slices <= 0.01 ? 1 : (float)Math.Min(1 - done, 0.05 + pick.NextDouble() * 0.15);
                        int top = (int)(span * done), tall = Math.Max(1, (int)Math.Ceiling(span * part));
                        int off = slices > 0.01 && pick.Next(3) == 0 ? (int)((pick.NextDouble() * 2 - 1) * 28 * scale * slices) : 0;
                        if (slices > 0.25)
                        {
                            paint.DrawImage(minted, new Rectangle(off - shift, top, span, tall), 0, top, span, tall, GraphicsUnit.Pixel);
                            paint.DrawImage(bruised, new Rectangle(off + shift, top, span, tall), 0, top, span, tall, GraphicsUnit.Pixel);
                        }
                        paint.DrawImage(painted, new Rectangle(off, top, span, tall), 0, top, span, tall, GraphicsUnit.Pixel, look);
                        done += part;
                    }
                }
            }
            InterpolationMode smooth = graphics.InterpolationMode;
            PixelOffsetMode offset = graphics.PixelOffsetMode;
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.None;
            using (TextureBrush texture = new TextureBrush(art, WrapMode.Clamp))
            {
                texture.TranslateTransform((float)Math.Round(at.X - span / 2f), (float)Math.Round(at.Y - span / 2f));
                graphics.FillPolygon(texture, edge);
            }
            graphics.InterpolationMode = smooth;
            graphics.PixelOffsetMode = offset;
            if (art != painted) art.Dispose();
            using (Pen seam = new Pen(Color.FromArgb(a, 10, 8, 14), Math.Max(1.2f, 1.6f * unit))) graphics.DrawPolygon(seam, edge);
        }

        private static void Hits(Graphics graphics, Rectangle box, double t, float unit, Random pick)
        {
            double fade = 1 - Smooth(t);
            if (fade <= 0.01) return;
            Color[] colours = { Look.Red, Color.FromArgb(10, 8, 14), Look.Pink, Shatter.Mint, Shatter.Violet };
            for (int i = 0, bars = 4 + pick.Next(5); i < bars; i++)
            {
                float wide = box.Width * (float)(0.25 + pick.NextDouble() * 0.65), tall = (1 + pick.Next(5)) * unit;
                using (Brush bar = new SolidBrush(Color.FromArgb((int)(220 * fade), colours[pick.Next(colours.Length)])))
                    graphics.FillRectangle(bar, box.Left + (float)pick.NextDouble() * (box.Width - wide), box.Top + (float)pick.NextDouble() * box.Height, wide, tall);
            }
        }

        private static Rectangle Rect(RectangleF area) { return Rectangle.Round(area); }

        private static ImageAttributes Tint(Color colour, double alpha)
        {
            ImageAttributes tint = new ImageAttributes();
            float a = (float)Math.Max(0, Math.Min(1, alpha));
            tint.SetColorMatrix(colour.IsEmpty
                ? new ColorMatrix(new[] { new float[] { 1, 0, 0, 0, 0 }, new float[] { 0, 1, 0, 0, 0 }, new float[] { 0, 0, 1, 0, 0 }, new float[] { 0, 0, 0, a, 0 }, new float[] { 0, 0, 0, 0, 1 } })
                : new ColorMatrix(new[] { new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, a, 0 }, new float[] { colour.R / 255f, colour.G / 255f, colour.B / 255f, 0, 1 } }));
            return tint;
        }

        private static void Border(Graphics graphics, Rectangle box, double alpha, float scale, Random pick)
        {
            if (alpha <= 0.01) return;
            List<PointF> edge = new List<PointF>();
            float step = 18 * scale, kick = 5 * scale;
            for (float x = box.Left; x < box.Right; x += step) edge.Add(new PointF(x, box.Top + (float)(pick.NextDouble() * 2 - 1) * kick));
            for (float y = box.Top; y < box.Bottom; y += step) edge.Add(new PointF(box.Right + (float)(pick.NextDouble() * 2 - 1) * kick, y));
            for (float x = box.Right; x > box.Left; x -= step) edge.Add(new PointF(x, box.Bottom + (float)(pick.NextDouble() * 2 - 1) * kick));
            for (float y = box.Bottom; y > box.Top; y -= step) edge.Add(new PointF(box.Left + (float)(pick.NextDouble() * 2 - 1) * kick, y));
            PointF[] points = edge.ToArray();
            Color[] colours = { Shatter.Violet, Color.FromArgb(40, 230, 255), Look.Pink };
            for (int i = 0; i < colours.Length; i++)
                using (Pen pen = new Pen(Color.FromArgb((int)(220 * alpha), colours[i]), (i == 2 ? 2.4f : 2f) * scale))
                {
                    pen.LineJoin = LineJoin.Miter;
                    using (Matrix shift = new Matrix())
                    {
                        shift.Translate((i - 1) * 2.5f * scale, 0);
                        PointF[] moved = (PointF[])points.Clone();
                        shift.TransformPoints(moved);
                        graphics.DrawPolygon(pen, moved);
                    }
                }
        }

        private static void Brackets(Graphics graphics, Rectangle box, double alpha, float scale)
        {
            if (alpha <= 0.01) return;
            float reach = 22 * scale, thick = 3 * scale;
            foreach (int pass in new[] { 0, 1 })
                using (Pen pen = new Pen(Color.FromArgb((int)(230 * alpha), pass == 0 ? Shatter.Violet : Look.Pink), thick))
                {
                    pen.StartCap = LineCap.Square;
                    pen.EndCap = LineCap.Square;
                    float o = pass == 0 ? 2 * scale : 0, l = box.Left + 2 + o, r = box.Right - 3 + o, u = box.Top + 2 + o, d = box.Bottom - 3 + o;
                    graphics.DrawLines(pen, new[] { new PointF(l, u + reach), new PointF(l, u), new PointF(l + reach, u) });
                    graphics.DrawLines(pen, new[] { new PointF(r - reach, u), new PointF(r, u), new PointF(r, u + reach) });
                    graphics.DrawLines(pen, new[] { new PointF(l, d - reach), new PointF(l, d), new PointF(l + reach, d) });
                    graphics.DrawLines(pen, new[] { new PointF(r - reach, d), new PointF(r, d), new PointF(r, d - reach) });
                }
        }

        internal static void Badge(Graphics graphics, RectangleF slab, RectangleF iconAt, string lead, string name, Font font, float pad, float icon, double typed, double fade, Bitmap face, bool glitch, Random pick, float scale)
        {
            int a = (int)(255 * fade);
            using (GraphicsPath shape = new GraphicsPath())
            {
                float cut = slab.Height * 0.35f;
                shape.AddPolygon(new[] { new PointF(slab.Left + cut, slab.Top), new PointF(slab.Right, slab.Top), new PointF(slab.Right - cut, slab.Bottom), new PointF(slab.Left, slab.Bottom) });
                using (Brush lip = new SolidBrush(Color.FromArgb(a, Shatter.Violet)))
                using (Matrix down = new Matrix())
                using (GraphicsPath under = (GraphicsPath)shape.Clone())
                {
                    down.Translate(2 * scale, 3 * scale);
                    under.Transform(down);
                    graphics.FillPath(lip, under);
                }
                using (LinearGradientBrush fill = new LinearGradientBrush(slab, Color.FromArgb(a * 94 / 100, 34, 22, 44), Color.FromArgb(a * 96 / 100, 12, 8, 18), LinearGradientMode.Vertical)) graphics.FillPath(fill, shape);
                using (Pen edge = new Pen(Color.FromArgb(a, Look.Red), 1.6f * scale)) graphics.DrawPath(edge, shape);
                using (Region was = graphics.Clip)
                {
                graphics.SetClip(shape, CombineMode.Intersect);
                float x = iconAt.Left + icon + pad;
                float y = slab.Top + (slab.Height - font.GetHeight(graphics)) / 2 + 1;
                int shown = (int)Math.Round((lead.Length + name.Length) * Math.Max(0, Math.Min(1, typed)));
                string leadShown = lead.Substring(0, Math.Min(lead.Length, shown)), nameShown = shown > lead.Length ? name.Substring(0, Math.Min(name.Length, shown - lead.Length)) : "";
                using (Brush pink = new SolidBrush(Color.FromArgb(a, Look.Pink)))
                using (Brush white = new SolidBrush(Color.FromArgb(a, 255, 255, 255)))
                {
                    graphics.DrawString(leadShown, font, pink, x, y, Spaced);
                    if (nameShown.Length > 0) graphics.DrawString(nameShown, font, white, x + graphics.MeasureString(lead, font, PointF.Empty, Spaced).Width, y, Spaced);
                }
                if (glitch)
                    using (Brush bar = new SolidBrush(Color.FromArgb(a * 3 / 4, pick.Next(2) == 0 ? Shatter.Mint : Look.Pink)))
                        graphics.FillRectangle(bar, slab.Left, slab.Top + (float)pick.NextDouble() * slab.Height, slab.Width * (float)(0.3 + pick.NextDouble() * 0.6), Math.Max(1, 2 * scale));
                graphics.Clip = was;
                }
            }
            using (Brush back = new SolidBrush(Color.FromArgb(a, 10, 8, 14))) graphics.FillRectangle(back, iconAt);
            if (face != null)
                using (ImageAttributes look = Tint(Color.Empty, fade))
                    graphics.DrawImage(face, Rect(iconAt), FacePlate.X, FacePlate.Y, FacePlate.Width, FacePlate.Height, GraphicsUnit.Pixel, look);
            using (Pen ring = new Pen(Color.FromArgb(a, Shatter.Mint), 1.4f * scale)) graphics.DrawRectangle(ring, iconAt.X, iconAt.Y, iconAt.Width, iconAt.Height);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ticks.Dispose();
            base.Dispose(disposing);
        }
    }

    // #106: whenever she has their mouse or keys, a thin pink and cyan glow round the screen she's working on, with "Capri's
    // using your mouse. Esc stops her." on a badge like the takeover one, just above the bottom of the screen. Clicks go
    // straight through it and it never takes focus. It shows even while she's hidden, and like the takeover badge it stays out
    // of screenshots, so her own never show it to her. Windows 10 before its 2004 update can't keep a window out of them, so
    // there it hides for the moment she takes one.
    internal sealed class ControlGlow : Overlay
    {
        private readonly Beat ticks = new Beat();
        private Rectangle area;
        private bool excluded;
        private bool unseen;

        internal ControlGlow() : base("Capri in control")
        {
            ticks.Interval = 250;
            ticks.Tick += delegate { Sync(); };
        }

        [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);
        [DllImport("user32.dll")] private static extern bool GetWindowDisplayAffinity(IntPtr window, out uint affinity);

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams value = base.CreateParams;
                value.ExStyle |= 0x00000020;
                return value;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { excluded = SetWindowDisplayAffinity(Handle, 0x11); }
            catch (EntryPointNotFoundException) { excluded = false; }
        }

        // Where it goes: the screen she last put their mouse on while it's been up, or else the one with the window in front,
        // where her keys go. Tests swap it.
        internal static Func<Rectangle> Working = delegate
        {
            Point? at = InControl.At;
            return at.HasValue ? Screen.FromPoint(at.Value).Bounds : Computer.Display();
        };

        internal Rectangle Area { get { return area; } }

        internal bool Excluded { get { return excluded; } }

        internal uint Affinity { get { uint value; return IsHandleCreated && GetWindowDisplayAffinity(Handle, out value) ? value : 0; } }

        // Up while she holds their mouse or keys, on the screen she's working on, and gone once she lets go. Her window calls
        // this whenever InControl changes, and it looks again four times a second while it's up, so it follows her to another
        // screen.
        internal void Sync()
        {
            if (IsDisposed) return;
            if (!InControl.On) { Off(); return; }
            if (!ticks.Enabled) ticks.Start();
            if (unseen) return;
            Rectangle where;
            try { where = Working(); }
            catch (Exception) { where = Screen.PrimaryScreen.Bounds; }
            if (where.Width < 64 || where.Height < 64 || (Visible && Image != null && where == area)) return;
            Bitmap frame = Image;
            if (frame == null || where != area)
            {
                float scale;
                using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero)) scale = Math.Max(1f, screen.DpiX / 96f);
                Rectangle work = Screen.FromRectangle(where).WorkingArea;
                frame = Frame(where.Size, new Rectangle(work.X - where.X, work.Y - where.Y, work.Width, work.Height), scale);
            }
            area = where;
            Present(frame, where.Location);
            // Above whatever else stays on top, like a game's overlay. Her own pointer puts itself back above it as it moves.
            Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }

        internal void Off()
        {
            ticks.Stop();
            unseen = false;
            if (Visible) Hide();
            Forget();
        }

        // Hides it for the moment she takes a screenshot, where Windows can't keep it out of one. True when it hid.
        internal bool Unseen(bool hide)
        {
            if (excluded || IsDisposed || !IsHandleCreated) return false;
            if (hide)
            {
                if (!Visible) return false;
                unseen = true;
                Hide();
                return true;
            }
            if (unseen)
            {
                unseen = false;
                Sync();
            }
            return false;
        }

        // A screen this size: a soft pink to cyan glow in from its edges, a crisp pink line round the edge with a thin cyan one
        // just inside it, like the colours on her pointer, and the line on a takeover badge, centred above the bottom of the
        // work area, which is given in the screen's own pixels.
        internal static Bitmap Frame(Size size, Rectangle work, float scale)
        {
            Bitmap image = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            using (Graphics graphics = Graphics.FromImage(image))
            {
                int reach = Math.Max(6, (int)Math.Round(16 * scale)), edge = Math.Max(2, (int)Math.Round(2 * scale)), seam = Math.Max(1, (int)Math.Round(1.5f * scale));
                for (int i = 0; i < reach; i++)
                {
                    double t = (double)i / reach;
                    int alpha = (int)Math.Round(120 * (1 - t) * (1 - t));
                    if (alpha <= 0) continue;
                    using (Brush glow = new SolidBrush(Color.FromArgb(alpha, Mix(Look.Pink.R, Look.Cyan.R, t), Mix(Look.Pink.G, Look.Cyan.G, t), Mix(Look.Pink.B, Look.Cyan.B, t)))) Ring(graphics, glow, size, i, 1);
                }
                using (Brush pink = new SolidBrush(Color.FromArgb(235, Look.Pink))) Ring(graphics, pink, size, 0, edge);
                using (Brush cyan = new SolidBrush(Color.FromArgb(220, Look.Cyan))) Ring(graphics, cyan, size, edge + seam, seam);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                int cut = InControl.Line.IndexOf(". ", StringComparison.Ordinal) + 2;
                string lead = InControl.Line.Substring(0, cut), rest = InControl.Line.Substring(cut);
                using (Font font = Look.Mono(11 * scale, FontStyle.Bold))
                {
                    float tall = 26 * scale, icon = 20 * scale, pad = 7 * scale;
                    float wide = pad + icon + pad + graphics.MeasureString(lead, font, PointF.Empty, Takeover.Spaced).Width + graphics.MeasureString(rest, font, PointF.Empty, Takeover.Spaced).Width + pad * 1.4f;
                    float left = work.Left + (work.Width - wide) / 2f, top = work.Bottom - tall - 14 * scale;
                    RectangleF slab = new RectangleF(left, top, wide, tall);
                    Takeover.Badge(graphics, slab, new RectangleF(left + pad, top + (tall - icon) / 2, icon, icon), lead, rest, font, pad, icon, 1, 1, Takeover.Face, false, new Random(7), scale);
                }
            }
            return image;
        }

        private static int Mix(int from, int to, double t) { return (int)Math.Round(from + (to - from) * t); }

        // A band `thick` pixels wide, `inset` pixels in from the edge, all the way round.
        private static void Ring(Graphics graphics, Brush brush, Size size, int inset, int thick)
        {
            int wide = size.Width - inset * 2, tall = size.Height - inset * 2;
            if (wide <= thick * 2 || tall <= thick * 2) return;
            graphics.FillRectangle(brush, inset, inset, wide, thick);
            graphics.FillRectangle(brush, inset, size.Height - inset - thick, wide, thick);
            graphics.FillRectangle(brush, inset, inset + thick, thick, tall - thick * 2);
            graphics.FillRectangle(brush, size.Width - inset - thick, inset + thick, thick, tall - thick * 2);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ticks.Dispose();
            base.Dispose(disposing);
        }
    }

    // Her own pink pointer for mouse jobs: it glides to each target and plays her click effect where she clicks, while
    // their mouse stays where they left it. Clicks go straight through it, recordings show it, and her own screenshots
    // paint it out.
    internal sealed class HerPointer : Overlay
    {
        // A cell of her click effect is 144 pixels square with her pointer's tip at its middle, and covers 72 pixels at 100%
        // scale, which keeps it as big against her pointer as in the clip. That's one for one at 200% and exactly
        // halved at 100%, so it's crisp at both. Windows' quickest timer shows the clip's 60 frames a second while it plays.
        internal const int ClickCell = 144, ClickWide = 72;
        internal const int UsualTick = 33;
        private const int ClickTick = 15;
        // Lazy, so it's only in memory around her clicks, and a Clip, so colour mods and skins change it like the rest of her.
        internal readonly Clip ClickArt = new Clip("click", 20, 60, 1, 0, 0, true);
        private readonly Beat ticks = new Beat();
        private readonly System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        private readonly object gate = new object();
        private IntPtr window;
        private Bitmap arrow;
        private Point tip;
        private int reach = 40;
        private float scale = 1;
        private double tapped = -1;
        internal readonly CursorBolts Bolts = new CursorBolts();

        internal HerPointer() : base("Capri pointer")
        {
            ticks.Interval = UsualTick;
            ticks.Tick += delegate { Step(); };
        }

        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams value = base.CreateParams;
                value.ExStyle |= 0x00000020;
                return value;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            window = Handle;
        }

        internal Point Tip { get { lock (gate) return tip; } }

        internal bool Clicking { get { return tapped >= 0; } }

        // How many pictures of her click effect her last click has shown, for her smoke test.
        internal int ClickPictures;

        internal float DisplayScale { get { return scale; } }

        internal int Tick { get { return ticks.Interval; } }

        // The frame of her click effect showing now, or -1 when none is.
        internal int ClickFrame
        {
            get
            {
                if (tapped < 0) return -1;
                int cell = (int)((watch.Elapsed.TotalSeconds - tapped) * ClickArt.Fps);
                return cell < ClickArt.Count ? cell : -1;
            }
        }

        // Her job thread calls this on every step of a glide, so it only posts the move to the window's own thread.
        internal void MoveTo(Point at)
        {
            int edge;
            lock (gate) { tip = at; edge = reach; }
            IntPtr handle = window;
            if (handle != IntPtr.Zero) SetWindowPos(handle, new IntPtr(-1), at.X - edge, at.Y - edge, 0, 0, 0x0001 | 0x0010 | 0x4000);
        }

        internal void Begin(Point at)
        {
            float screenScale;
            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero)) screenScale = Math.Max(1f, screen.DpiX / 96f);
            Begin(at, screenScale);
        }

        // At a display scale of her smoke test's choosing, on whatever screen it has.
        internal void Begin(Point at, float displayScale)
        {
            scale = displayScale;
            int size = (int)Math.Round(36 * scale);
            if (arrow == null || arrow.Width != size) { if (arrow != null) arrow.Dispose(); arrow = Look.PointerArt(size); }
            lock (gate) { tip = at; reach = (int)Math.Round(90 * scale); }
            Settle();
            ClickArt.Warm(false);
            Render();
            if (Bolts.Look.On) ticks.Start();
        }

        internal void Tap()
        {
            if (!Visible) return;
            tapped = watch.Elapsed.TotalSeconds;
            ClickPictures = 0;
            Bolts.Tap();
            ticks.Interval = ClickTick;
            ticks.Start();
            Render();
        }

        internal void End()
        {
            ticks.Stop();
            Settle();
            Bolts.Clear();
            if (Visible) Hide();
        }

        private void Settle()
        {
            tapped = -1;
            ticks.Interval = UsualTick;
        }

        private void Step()
        {
            if (tapped >= 0 && ClickFrame < 0) { Settle(); if (!Bolts.Look.On) ticks.Stop(); }
            if (Visible) Render();
        }

        internal void Render()
        {
            if (arrow == null) return;
            Point at = Tip;
            int cell = ClickFrame;
            if (cell >= 0) ClickPictures++;
            Present(Picture(cell), new Point(at.X - reach, at.Y - reach));
            // A window she clicks may be always on top too; her pointer stays above it, like a real cursor.
            SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }

        // Her pointer and its bolts over that frame of her click effect, or over nothing at -1. The effect goes under them, as
        // the clip has it under the arrow.
        internal Bitmap Picture(int cell)
        {
            Point at = Tip;
            Bitmap frame = new Bitmap(reach * 2, reach * 2, PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(frame))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                if (cell >= 0) DrawClick(graphics, cell);
                float s = arrow.Width / 32f;
                double now = watch.Elapsed.TotalSeconds;
                Bolts.Step(now, at, scale);
                Bolts.Draw(graphics, new PointF(reach, reach), at, now, scale);
                graphics.DrawImage(arrow, reach - 2 * s, reach - 2 * s, arrow.Width, arrow.Height);
            }
            return frame;
        }

        private void DrawClick(Graphics graphics, int cell)
        {
            float wide = ClickWide * scale;
            GraphicsState was = graphics.Save();
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(ClickArt.Strip, new RectangleF(reach - wide / 2, reach - wide / 2, wide, wide), new RectangleF(cell * ClickCell, 0, ClickCell, ClickCell), GraphicsUnit.Pixel);
            graphics.Restore(was);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { ticks.Dispose(); if (arrow != null) { arrow.Dispose(); arrow = null; } }
            base.Dispose(disposing);
        }
    }

    internal sealed partial class Companion
    {
        // How much of a frame of her click effect shows in a picture of her pointer, from 0 to 1: each strong pixel of the frame
        // has to land on its own spot around the tip, in its own colour. Her pointer and bolts sit on top and hide a little.
        private static double ClickShown(HerPointer pointer, Bitmap picture, int cell)
        {
            Bitmap strip = pointer.ClickArt.Strip;
            int side = HerPointer.ClickCell, peak = 0, strong = 0, shown = 0;
            float each = HerPointer.ClickWide * pointer.DisplayScale / side;
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++) peak = Math.Max(peak, strip.GetPixel(cell * side + x, y).A);
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    Color art = strip.GetPixel(cell * side + x, y);
                    if (art.A * 2 < peak) continue;
                    strong++;
                    Color seen = picture.GetPixel((int)Math.Floor(picture.Width / 2f + (x + 0.5f - side / 2f) * each), (int)Math.Floor(picture.Height / 2f + (y + 0.5f - side / 2f) * each));
                    if (seen.A * 5 >= art.A && Math.Abs(seen.R - art.R) + Math.Abs(seen.G - art.G) + Math.Abs(seen.B - art.B) < 150) shown++;
                }
            return strong == 0 ? 0 : (double)shown / strong;
        }

        // Her click effect: every frame loads and lands on her pointer's tip at 100% and 200%, one of her clicks plays
        // them at the clip's speed and stops, and a colour mod changes them with the rest of her. click-preview.png shows it.
        private void SmokeClickEffect(List<string> checks, string output)
        {
            Clip art = herPointer.ClickArt;
            Bitmap strip = art.Strip;
            if (art.Count != 20 || art.Fps != 60 || strip.Height != HerPointer.ClickCell || strip.Width != art.Count * HerPointer.ClickCell) throw new Exception("Her click effect isn't 20 cells of " + HerPointer.ClickCell + " at 60 fps: " + strip.Width + " x " + strip.Height + ", " + art.Count + " at " + art.Fps);
            Rectangle area = Screen.FromControl(this).WorkingArea;
            Point spot = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
            BoltLook bolts = herPointer.Bolts.Look;
            Mod colours = null;
            double least = 1;
            long took;
            int drawn;
            Func<int[]> census = delegate
            {
                int[] seen = new int[4];
                Bitmap now = art.Strip;
                for (int y = 0; y < now.Height; y++)
                    for (int x = 0; x < now.Width; x++)
                    {
                        Color c = now.GetPixel(x, y);
                        if (c.A < 100) continue;
                        if (c.R > 200 && c.G < 60 && c.B < 120) seen[0]++;
                        else if (c.G > 200 && c.R < 60) seen[1]++;
                        else if (c.B > 200 && c.R < 60 && c.G < 60) seen[2]++;
                        else if (c.R > 200 && c.B > 200 && c.G < 60) seen[3]++;
                    }
                return seen;
            };
            try
            {
                herPointer.End();
                herPointer.Tap();
                if (herPointer.Clicking) throw new Exception("Her click effect played with her pointer put away.");
                // Her bolts land somewhere new each time, so the frames are looked at without them.
                bolts.On = false;
                foreach (float checkScale in new[] { 1f, 2f })
                {
                    herPointer.Begin(spot, checkScale);
                    for (int cell = 0; cell < art.Count; cell++)
                        using (Bitmap picture = herPointer.Picture(cell))
                        {
                            double shown = ClickShown(herPointer, picture, cell);
                            if (shown < 0.8) throw new Exception("Frame " + cell + " of her click effect isn't on her pointer's tip at " + checkScale * 100 + "%: " + shown.ToString("P0"));
                            least = Math.Min(least, shown);
                        }
                    using (Bitmap plain = herPointer.Picture(-1))
                        if (ClickShown(herPointer, plain, 8) > 0.2) throw new Exception("Her pointer showed her click effect with no click.");
                }
                bolts.On = true;
                herPointer.Begin(spot);
                int boltsBefore = herPointer.Bolts.Alive;
                herPointer.Tap();
                if (herPointer.Bolts.Alive < boltsBefore + bolts.Burst) throw new Exception("Her click lost her bolts: " + boltsBefore + " became " + herPointer.Bolts.Alive + ".");
                herPointer.End();
                herPointer.Begin(spot);
                Computer.Tapped(spot);
                System.Diagnostics.Stopwatch played = System.Diagnostics.Stopwatch.StartNew();
                bool began = false, quick = false;
                while (played.ElapsedMilliseconds < 3000)
                {
                    Application.DoEvents();
                    if (began && !herPointer.Clicking) break;
                    began |= herPointer.Clicking;
                    quick |= herPointer.Tick < HerPointer.UsualTick;
                    System.Threading.Thread.Sleep(1);
                }
                took = played.ElapsedMilliseconds;
                drawn = herPointer.ClickPictures;
                if (!began || herPointer.Clicking || !quick || herPointer.Tick != HerPointer.UsualTick) throw new Exception("Her click didn't play her effect and stop: began " + began + ", still going " + herPointer.Clicking + ", quick " + quick + ", tick " + herPointer.Tick + " ms after " + took + " ms.");
                if (took < 1000 * art.Count / art.Fps) throw new Exception("Her click effect ran faster than the clip: " + took + " ms.");
                herPointer.End();

                int[] usual = census();
                if (usual[0] < 500 || usual[1] < 100 || usual[2] != 0 || usual[3] != 0) throw new Exception("Her click effect isn't her red and green: " + string.Join(", ", Array.ConvertAll(usual, delegate(int seen) { return seen.ToString(); })));
                using (Bitmap preview = new Bitmap(1200, 1700, PixelFormat.Format32bppArgb))
                using (Graphics paper = Graphics.FromImage(preview))
                using (Font title = Look.Mono(14, FontStyle.Bold))
                using (Font small = Look.Mono(11, FontStyle.Regular))
                {
                    paper.Clear(Color.FromArgb(128, 128, 128));
                    paper.InterpolationMode = InterpolationMode.NearestNeighbor;
                    paper.PixelOffsetMode = PixelOffsetMode.Half;
                    int down = 0;
                    // Real pictures of her pointer at their true size, drawn at the clip's speed with her bolts on, as on screen.
                    Action<string, float, int> row = delegate(string heading, float rowScale, int frames)
                    {
                        paper.DrawString(heading, title, Brushes.White, 6, down + 4);
                        down += 26;
                        int side = (int)(120 * rowScale), across = preview.Width / side;
                        herPointer.Begin(spot, rowScale);
                        herPointer.MoveTo(new Point(spot.X + 4, spot.Y));
                        herPointer.Bolts.Tap();
                        System.Diagnostics.Stopwatch pace = System.Diagnostics.Stopwatch.StartNew();
                        for (int cell = 0; cell < frames; cell++)
                        {
                            while (pace.Elapsed.TotalSeconds < cell / art.Fps) System.Threading.Thread.Sleep(1);
                            int left = cell % across * side, top = down + cell / across * side;
                            using (Bitmap picture = herPointer.Picture(cell))
                                paper.DrawImage(picture, new Rectangle(left, top, side, side), new Rectangle((picture.Width - side) / 2, (picture.Height - side) / 2, side, side), GraphicsUnit.Pixel);
                            paper.DrawString((cell + 1).ToString(), small, Brushes.White, left + 3, top + 2);
                        }
                        herPointer.End();
                        down += ((frames - 1) / across + 1) * side + 8;
                    };
                    row("100%", 1, art.Count);
                    row("200%", 2, art.Count);
                    string file = Path.Combine(output, "click-colours" + Mods.Extension);
                    File.WriteAllText(file, "{\"format\":1,\"id\":\"click-colours\",\"name\":\"click-colours\",\"colors\":{\"hair\":\"#0000FF\",\"accent\":\"#FF00FF\"}}");
                    colours = ModList.Import(file, null);
                    int[] changed = census();
                    if (changed[0] != 0 || changed[1] != 0 || changed[2] != usual[0] || changed[3] != usual[1]) throw new Exception("A colour mod didn't change her click effect: " + string.Join(", ", Array.ConvertAll(changed, delegate(int seen) { return seen.ToString(); })));
                    bolts.On = false;
                    herPointer.Begin(spot, 2);
                    using (Bitmap picture = herPointer.Picture(1))
                    {
                        double shown = ClickShown(herPointer, picture, 1);
                        if (shown < 0.8) throw new Exception("Her click effect isn't drawn in a colour mod's colours: " + shown.ToString("P0"));
                    }
                    bolts.On = true;
                    herPointer.End();
                    row("hair #0000FF and accents #FF00FF, 100%", 1, 10);
                    row("hair #0000FF and accents #FF00FF, 200%", 2, 5);
                    ModList.Remove(colours);
                    colours = null;
                    preview.Save(Path.Combine(output, "click-preview.png"), ImageFormat.Png);
                }
                int[] back = census();
                if (back[0] != usual[0] || back[1] != usual[1] || back[2] != 0 || back[3] != 0) throw new Exception("Taking the colour mod off left her click effect recoloured.");
            }
            finally
            {
                bolts.On = true;
                herPointer.End();
                if (colours != null) ModList.Remove(colours);
            }
            checks.Add("PASS her click effect: its " + art.Count + " frames load, each lands on her pointer's tip at 100% and 200% (at least " + least.ToString("P0") + " of every frame), none shows without a click, and her bolts still burst on one");
            // A busy moment can take her thread for most of a click. She still keeps time, by showing fewer frames.
            checks.Add((drawn < 5 ? "LIMIT" : "PASS") + " her click effect: one of her clicks plays it in " + took + " ms for the clip's " + (int)(1000 * art.Count / art.Fps) + " ms (" + drawn + " pictures of its " + art.Count + " frames), then it stops");
            checks.Add("PASS her click effect: a colour mod turns its red and green into her new colours, and taking the mod off brings them back");
        }
    }

    // "Capri is working on your task": each step of a mouse and keyboard job as it happens, in her speech box look.
    // It sits in the bottom-right corner until they drag it somewhere else, and she sits on top of it while she works.
    internal sealed class TaskPanel : Overlay
    {
        internal const int Columns = 36;
        private const int MostRows = 7;
        internal const int EndingRows = 5, SnagRows = 5;
        private static string Speaker { get { return CompanionPack.Name.ToUpperInvariant() + ": "; } }
        private readonly Beat ticks = new Beat();
        private readonly System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        private readonly List<JobStep> steps = new List<JobStep>();
        private object owner;
        private string words = "";
        private string busy;
        private string outcome;
        private string ending = "";
        private double endedAt = -1;
        private Rectangle area;
        private float scale = 1;
        private string drawn;
        // Where they dragged it to, as the panel's bottom-left on screen, kept for later jobs. Null is the corner.
        private Point? corner;
        private JobStep read;
        private bool grabbing;
        private Point grabbed;
        private Point grabbedAt;

        // It moved: it grew a row, or they dragged it.
        internal event Action Moved;
        internal event Action EditRequested;
        internal event Action MicRequested;
        internal Func<string> JobMic;

        // Space it leaves above itself on screen, so she fits sitting on it.
        internal int Room;

        internal TaskPanel() : base("Capri task")
        {
            Cursor = Cursors.SizeAll;
            ticks.Interval = 50;
            ticks.Tick += delegate { Step(); };
        }

        [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);
        [DllImport("user32.dll")] private static extern bool GetWindowDisplayAffinity(IntPtr window, out uint affinity);

        // Their recordings and screenshots show the panel. Hers don't: it leaves capture only for the moment she takes one.
        // True when it's on screen, so there's something to wait for.
        internal bool Unseen(bool unseen)
        {
            if (!IsHandleCreated) return false;
            try { SetWindowDisplayAffinity(Handle, unseen ? 0x11u : 0u); }
            catch (EntryPointNotFoundException) { return false; }
            return unseen && Visible;
        }

        internal uint Affinity { get { uint value; return IsHandleCreated && GetWindowDisplayAffinity(Handle, out value) ? value : 0; } }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (owner != null && outcome == null)
            {
                if (EditRequested != null && Footer(ClientSize, scale, 0, 134).Contains(e.Location)) { EditRequested(); return; }
                if (MicRequested != null && JobMic != null && JobMic() != "" && Footer(ClientSize, scale, 144, 86).Contains(e.Location)) { MicRequested(); return; }
            }
            Grab(PointToScreen(e.Location));
        }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Haul(PointToScreen(e.Location)); }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); LetGo(); }

        protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) grabbing = false; }

        internal void Grab(Point at)
        {
            grabbing = true;
            grabbed = at;
            grabbedAt = Location;
            Capture = true;
        }

        internal void Haul(Point at)
        {
            if (grabbing) MoveTo(new Point(grabbedAt.X + at.X - grabbed.X, grabbedAt.Y + at.Y - grabbed.Y));
        }

        internal void LetGo()
        {
            grabbing = false;
            if (Capture) Capture = false;
        }

        // Moves the panel's top-left to about here, kept on screen, and leaves it there for later jobs.
        internal void MoveTo(Point topLeft)
        {
            Bitmap image = Image;
            if (image == null || !Visible) return;
            int glow = Glow;
            corner = new Point(topLeft.X + glow, topLeft.Y + image.Height - glow);
            Point at = Spot(image.Size);
            corner = new Point(at.X + glow, at.Y + image.Height - glow);
            if (Location == at) return;
            Location = at;
            if (Moved != null) Moved();
        }

        // Back to the bottom-right corner for the next job.
        internal void ToCorner() { corner = null; }

        // Where the next job's panel sits, by its bottom-left corner.
        internal void Corner(Point bottomLeft) { corner = bottomLeft; }

        // The panel itself on screen, without the glow around it.
        internal Rectangle Plate
        {
            get
            {
                int glow = Glow;
                return Visible ? new Rectangle(Left + glow, Top + glow, Width - glow * 2, Height - glow * 2) : Rectangle.Empty;
            }
        }

        private int Glow { get { return (int)Math.Round(12 * scale); } }

        // The bottom-right corner of their screen, or where they dragged it. It grows upward, and stays on screen with room above for her.
        private Point Spot(Size size)
        {
            int glow = Glow;
            Rectangle screen = corner.HasValue ? Screen.FromPoint(corner.Value).WorkingArea : area;
            Point at = corner.HasValue ? new Point(corner.Value.X - glow, corner.Value.Y + glow - size.Height) : new Point(area.Right - size.Width - (int)(8 * scale), area.Bottom - size.Height - (int)(8 * scale));
            return new Point(Math.Max(screen.Left - glow, Math.Min(at.X, screen.Right + glow - size.Width)), Math.Max(screen.Top - glow + Room, Math.Min(at.Y, screen.Bottom + glow - size.Height)));
        }

        internal bool Showing { get { return owner != null; } }

        internal string Outcome { get { return outcome; } }

        internal int Rows { get { return steps.Count; } }

        private double Now { get { return watch.Elapsed.TotalSeconds; } }

        internal void Begin(object job, string task, Rectangle screen)
        {
            bool fresh = job != owner;
            if (fresh) { steps.Clear(); words = task ?? ""; }
            owner = job;
            outcome = null;
            ending = "";
            endedAt = -1;
            busy = null;
            area = screen;
            using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero)) scale = Math.Max(1f, graphics.DpiX / 96f);
            ticks.Start();
            Step();
            if (fresh) Reader.Say(this, "Working on your task.", true);
        }

        internal void Busy(object job, string what)
        {
            if (job != owner || outcome != null) return;
            busy = what;
            Step();
        }

        internal void JobWords(object job, string text)
        {
            if (job != owner || outcome != null) return;
            words = text;
            drawn = null;
            Step();
        }

        internal void Add(object job, JobStep step)
        {
            if (job != owner || step == null) return;
            if (steps.Count > 0 && !steps[steps.Count - 1].Finished) steps[steps.Count - 1] = step;
            else steps.Add(step);
            busy = null;
            Step();
            if (step.Finished && step != read) { read = step; Reader.Say(this, step.Label, true); }
        }

        internal void End(object job, string how, string said)
        {
            if (job != owner || owner == null) return;
            outcome = how ?? "failed";
            ending = System.Text.RegularExpressions.Regex.Replace(said ?? "", @"\s+", " ").Trim();
            busy = null;
            endedAt = Now;
            if (steps.Count > 0 && !steps[steps.Count - 1].Finished) steps.RemoveAt(steps.Count - 1);
            Step();
            Reader.Say(this, ending.Length > 0 ? ending : outcome == "done" ? "Done." : "Stopped.");
        }

        internal void Stop()
        {
            ticks.Stop();
            owner = null;
            steps.Clear();
            if (Visible) Hide();
        }

        private void Step()
        {
            if (owner == null) { ticks.Stop(); return; }
            double stay = outcome == "done" ? 4 : outcome == "waiting" || outcome == "asked" ? 8 : 6;
            double gone = outcome == null ? 0 : (Now - endedAt - stay) / 0.4;
            if (gone >= 1) { Stop(); return; }
            bool caret = outcome == null && (int)(Now * 2.5) % 2 == 0;
            double fade = 1 - Math.Max(0, gone);
            string mic = JobMic == null ? "" : JobMic();
            string shown = outcome + "|" + busy + "|" + steps.Count + "|" + (steps.Count > 0 ? steps[steps.Count - 1].Label + steps[steps.Count - 1].Finished : "") + "|" + caret + "|" + fade.ToString("0.00") + "|" + area + "|" + Room + "|" + mic + "|" + Neon.PaletteStamp;
            if (shown == drawn && Visible) return;
            drawn = shown;
            Bitmap image = Frame(words, steps, busy, outcome, ending, caret, fade, scale, EditRequested != null, mic);
            Point was = Location;
            Present(image, Spot(image.Size));
            if (Location != was && Moved != null) Moved();
        }

        // A line too long for its rows keeps its first sentence and its last, which is usually the fix, like how to run her as
        // administrator or "Pick one under BRAIN in Capri Mainframe", then only the first sentence's start before its colon
        // with the last, and only then is cut short.
        internal static List<string> Fitted(string lead, string text, int columns, int rows)
        {
            List<string> lines = Look.Wrap(lead + text, columns);
            if (lines.Count <= rows) return lines;
            string[] sentences = System.Text.RegularExpressions.Regex.Split((text ?? "").Trim(), @"(?<=[.!?])\s+");
            if (sentences.Length > 1)
            {
                string first = sentences[0], last = sentences[sentences.Length - 1];
                int colon = first.IndexOf(": ", StringComparison.Ordinal);
                foreach (string shorter in new[] { first + " " + last, colon > 0 ? first.Substring(0, colon) + ". " + last : null })
                {
                    if (shorter == null) continue;
                    List<string> kept = Look.Wrap(lead + shorter, columns);
                    if (kept.Count <= rows) return kept;
                }
            }
            lines.RemoveRange(rows, lines.Count - rows);
            lines[rows - 1] = Look.Cut(lines[rows - 1], columns - 3) + "...";
            return lines;
        }

        private static RectangleF Footer(Size size, float scale, int left, int width)
        {
            return new RectangleF((27 + left) * scale, size.Height - 39 * scale, width * scale, 19 * scale);
        }

        internal static Bitmap Frame(string task, IList<JobStep> steps, string busy, string outcome, string ending, bool caret, double fade, float s, bool editor = false, string mic = "")
        {
            string told = outcome == null ? "working on your task." : ending.Length > 0 ? ending : outcome == "done" ? "done." : "stopped.";
            string status = Speaker + told;
            System.Text.StringBuilder every = new System.Text.StringBuilder(task + status + busy);
            foreach (JobStep step in steps) every.Append(step.Label);
            using (Font text = Look.Mono(14 * s, FontStyle.Regular, GraphicsUnit.Pixel, every.ToString()))
            using (Font heard = Look.Mono(14 * s, FontStyle.Italic, GraphicsUnit.Pixel, every.ToString()))
            using (Font bold = Look.Mono(14 * s, FontStyle.Bold, GraphicsUnit.Pixel, every.ToString()))
            {
                float cw = Look.CharWidth(text), line = 19 * s, margin = 12 * s;
                List<string> you = Look.Wrap("> you: " + System.Text.RegularExpressions.Regex.Replace(task ?? "", @"\s+", " ").Trim(), Columns);
                if (you.Count > 2) { you.RemoveRange(2, you.Count - 2); you[1] = Look.Cut(you[1], Columns - 3) + "..."; }
                // Her ending gets five rows, so its fix fits, like "Pick one under BRAIN in Capri Mainframe."
                List<string> said = Fitted(Speaker, told, Columns, EndingRows);
                int hidden = steps.Count > MostRows ? steps.Count - (MostRows - 1) : 0;
                List<string> rows = new List<string>();
                List<Color> inks = new List<Color>();
                if (hidden > 0) { rows.Add("  +" + hidden + " earlier steps"); inks.Add(BubbleLook.Dim); }
                int snag = -1;
                for (int i = 0; i < steps.Count; i++) if (steps[i].Finished && steps[i].Failed) snag = i;
                for (int i = hidden > 0 ? steps.Count - (MostRows - 1) : 0; i < steps.Count; i++)
                {
                    Color ink = steps[i].Failed ? BubbleLook.Red : steps[i].Finished ? BubbleLook.Dim : BubbleLook.Blue;
                    // The newest snag wraps onto up to five rows, like her ending, so its fix shows, like how to run her as administrator.
                    if (i == snag)
                    {
                        List<string> wrapped = Fitted("", steps[i].Label, Columns - 2, SnagRows);
                        for (int w = 0; w < wrapped.Count; w++) { rows.Add((w == 0 ? "• " : "  ") + wrapped[w]); inks.Add(ink); }
                        continue;
                    }
                    rows.Add((steps[i].Finished ? "• " : "> ") + steps[i].Label + (steps[i].Finished ? "" : "..."));
                    inks.Add(ink);
                }
                bool thinking = outcome == null && busy != null;
                if (thinking) { rows.Add("> " + busy); inks.Add(BubbleLook.Blue); }
                for (int i = 0; i < rows.Count; i++) if (Look.Cells(rows[i]) > Columns) rows[i] = Look.Cut(rows[i], Columns - 3) + "...";
                bool running = outcome == null;
                float panelWidth = 30 * s + Columns * cw;
                float panelHeight = 12 * s + line * (you.Count + said.Count + rows.Count) + (rows.Count > 0 ? 6 * s : 0) + (running ? line : 0) + 8 * s;
                Bitmap image = new Bitmap((int)Math.Ceiling(panelWidth + margin * 2), (int)Math.Ceiling(panelHeight + margin * 2), PixelFormat.Format32bppPArgb);
                int a = (int)(255 * Math.Max(0, Math.Min(1, fade)));
                if (a == 0) return image;
                RectangleF panel = new RectangleF(margin, margin, panelWidth, panelHeight);
                if (GlassLook.On)
                {
                    GlassFrame(image, panel, s, you, said, rows, inks, thinking, running, caret, editor, mic, text, heard, cw, line);
                    return a < 255 ? TalkGlass.Faded(image, a) : image;
                }
                using (Graphics graphics = Graphics.FromImage(image))
                using (GraphicsPath path = Look.Plate(panel, 10 * s, -1, panel.Top + panel.Height / 2, 0, true))
                {
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    using (Pen glow = new Pen(Color.FromArgb(46 * a / 255, BubbleLook.Cyan), 7 * s)) graphics.DrawPath(glow, path);
                    using (Brush fill = new SolidBrush(Color.FromArgb(238 * a / 255, BubbleLook.Panel))) graphics.FillPath(fill, path);
                    graphics.SetClip(path);
                    using (Pen scan = new Pen(Color.FromArgb(9 * a / 255, 255, 255, 255), Math.Max(1, s)))
                        for (float row = panel.Top; row < panel.Bottom; row += 3 * s) graphics.DrawLine(scan, panel.Left, row, panel.Right, row);
                    graphics.ResetClip();
                    using (Pen edge = new Pen(Color.FromArgb(a, BubbleLook.Cyan), 2 * s)) graphics.DrawPath(edge, path);
                    float x = panel.Left + 15 * s, y = panel.Top + 12 * s;
                    using (Brush dim = new SolidBrush(Color.FromArgb(a, BubbleLook.Dim)))
                        foreach (string row in you) { Look.Draw(graphics, row, heard, dim, x, y); y += line; }
                    using (Brush red = new SolidBrush(Color.FromArgb(a, BubbleLook.Red)))
                    using (Brush ink = new SolidBrush(Color.FromArgb(a, BubbleLook.Blue)))
                        for (int i = 0; i < said.Count; i++)
                        {
                            int name = i == 0 ? Math.Min(said[i].Length, Speaker.Length - 1) : 0;
                            if (name > 0) graphics.DrawString(said[i].Substring(0, name), bold, red, x, y, StringFormat.GenericTypographic);
                            Look.Draw(graphics, said[i].Substring(name), text, ink, x + name * cw, y);
                            y += line;
                        }
                    if (rows.Count > 0) y += 6 * s;
                    for (int i = 0; i < rows.Count; i++)
                    {
                        using (Brush ink = new SolidBrush(Color.FromArgb(a, inks[i]))) Look.Draw(graphics, rows[i], text, ink, x, y);
                        if (thinking && caret && i == rows.Count - 1)
                            using (Brush block = new SolidBrush(Color.FromArgb(a, BubbleLook.Blue))) graphics.FillRectangle(block, x + Look.Cells(rows[i]) * cw + 2 * s, y + s, cw * 0.85f, line - 5 * s);
                        y += line;
                    }
                    if (running)
                        using (Font small = Look.Mono(12 * s, FontStyle.Regular, GraphicsUnit.Pixel))
                        using (Brush dim = new SolidBrush(Color.FromArgb(a, BubbleLook.Dim)))
                        using (Brush action = new SolidBrush(Color.FromArgb(a, BubbleLook.Cyan)))
                        {
                            if (editor)
                            {
                                PointF editAt = Footer(image.Size, s, 0, 134).Location;
                                graphics.DrawString("EDIT INSTRUCTIONS", small, action, editAt.X, y + 2 * s, StringFormat.GenericTypographic);
                            }
                            if (mic.Length > 0)
                            {
                                PointF micAt = Footer(image.Size, s, 144, 86).Location;
                                graphics.DrawString(mic, small, action, micAt.X, y + 2 * s, StringFormat.GenericTypographic);
                            }
                            graphics.DrawString("ESC STOPS ME", small, dim, panel.Right - 15 * s - graphics.MeasureString("ESC STOPS ME", small, PointF.Empty, StringFormat.GenericTypographic).Width, y + 2 * s, StringFormat.GenericTypographic);
                        }
                }
                return image;
            }
        }

        private static void GlassFrame(Bitmap image, RectangleF panel, float s, List<string> you, List<string> said, List<string> rows, List<Color> inks, bool thinking, bool running, bool caret, bool editor, string mic, Font text, Font heard, float cw, float line)
        {
            using (Graphics graphics = Graphics.FromImage(image))
            using (GraphicsPath path = GlassLook.Cut(panel, 0, 14 * s, 8 * s, 0))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                TalkGlass.Body(graphics, path, panel, s, 14 * s);
                float x = panel.Left + 15 * s, y = panel.Top + 12 * s;
                using (Brush dim = new SolidBrush(GlassLook.Dim))
                    foreach (string row in you) { Look.Draw(graphics, row, heard, dim, x, y); y += line; }
                using (Brush ink = new SolidBrush(GlassLook.White))
                    for (int i = 0; i < said.Count; i++)
                    {
                        int name = i == 0 ? Math.Min(said[i].Length, Speaker.Length - 1) : 0;
                        if (name > 0) GlassLook.Text(graphics, said[i].Substring(0, name), GlassLook.Label(15 * s), new RectangleF(x, y, name * cw + cw, line), GlassLook.Ink, StringAlignment.Near, 0.8f * s);
                        Look.Draw(graphics, said[i].Substring(name), text, ink, x + name * cw, y);
                        y += line;
                    }
                if (rows.Count > 0) y += 6 * s;
                int at = 0;
                while (at < rows.Count)
                {
                    int end = at + 1;
                    while (end < rows.Count && rows[end].StartsWith("  ", StringComparison.Ordinal) && !rows[end].StartsWith("  +", StringComparison.Ordinal)) end++;
                    bool lit = inks[at] == BubbleLook.Blue, failed = inks[at] == BubbleLook.Red;
                    bool earlier = rows[at].StartsWith("  +", StringComparison.Ordinal);
                    RectangleF plate = new RectangleF(panel.Left + 10 * s, y + 0.5f * s, panel.Width - 18 * s, line * (end - at) - 1.5f * s);
                    if (!earlier && lit) GlassLook.Cta(graphics, plate, null, text, s, false);
                    else if (!earlier) GlassLook.Plate(graphics, plate, s, failed, false, 5);
                    if (!earlier && failed)
                        using (GraphicsPath edge = GlassLook.Cut(plate, 5 * s, 0, 0, 0))
                        using (Pen rim = new Pen(GlassLook.Edge, 2 * s)) graphics.DrawPath(rim, edge);
                    Color colour = lit && !earlier ? GlassLook.Dark : lit ? GlassLook.Cyan : failed ? GlassLook.Edge : GlassLook.Dim;
                    for (int i = at; i < end; i++)
                    {
                        using (Brush ink = new SolidBrush(colour)) Look.Draw(graphics, rows[i], text, ink, x + (earlier ? 0 : 3 * s), y + 1.5f * s);
                        if (thinking && caret && i == rows.Count - 1)
                            using (Brush block = new SolidBrush(colour == GlassLook.Dark ? GlassLook.Dark : GlassLook.Cyan)) graphics.FillRectangle(block, x + 3 * s + Look.Cells(rows[i]) * cw + 2 * s, y + 2.5f * s, cw * 0.85f, line - 6 * s);
                        y += line;
                    }
                    at = end;
                }
                if (running)
                {
                    Font small = GlassLook.Label(12 * s);
                    if (editor)
                    {
                        RectangleF box = Footer(image.Size, s, 0, 134);
                        GlassLook.Chip(graphics, new RectangleF(box.Left, box.Top, box.Width, box.Height - 2 * s), "EDIT INSTRUCTIONS", small, s, false, GlassLook.Cyan);
                    }
                    float taken = editor ? Footer(image.Size, s, 0, 134).Right : panel.Left;
                    if (mic.Length > 0)
                    {
                        RectangleF box = Footer(image.Size, s, 144, 86);
                        string word = mic.ToUpperInvariant();
                        Font chip = GlassLook.Label(11 * s);
                        float wide = Math.Min(box.Width, GlassLook.Measure(graphics, word, chip, 1.2f * s) + 12 * s);
                        GlassLook.Chip(graphics, new RectangleF(box.Left, box.Top, wide, box.Height - 2 * s), word, chip, s, false, GlassLook.Cyan);
                        taken = box.Left + wide;
                    }
                    float room = panel.Right - 15 * s - taken - 6 * s, size = 11, track = 1.2f;
                    while (size > 8 && GlassLook.Measure(graphics, "ESC STOPS ME", GlassLook.Label(size * s), track * s) > room) { size -= 0.5f; track = 0.6f; }
                    Font hint = GlassLook.Label(size * s);
                    float stop = GlassLook.Measure(graphics, "ESC STOPS ME", hint, track * s) + 2 * s;
                    GlassLook.Text(graphics, "ESC STOPS ME", hint, new RectangleF(panel.Right - 15 * s - stop, Footer(image.Size, s, 0, 0).Top, stop, 17 * s), GlassLook.Dim, StringAlignment.Far, track * s);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ticks.Dispose();
            base.Dispose(disposing);
        }
    }

    // Her bubble's, task panel's, TYPE | TALK pill's and mini player's colours, from her Mainframe colours: on Night City they're Look's own, on Black, White and
    // Grey they're greys that read on that look's sheet.
    internal static class BubbleLook
    {
        internal static Color Panel { get { return Neon.Sheet; } }
        internal static Color Ink { get { return Neon.SheetInk; } }
        internal static Color Dim { get { return Neon.SheetDim; } }
        internal static Color Yellow { get { return Neon.Amber; } }
        internal static Color Cyan { get { return Neon.SpeechCyan; } }
        internal static Color Red { get { return Neon.SpeechRed; } }
        internal static Color Blue { get { return Neon.SpeechBlue; } }
        internal static Color Pink { get { return Neon.SpeechPink; } }
    }

    internal sealed class SpeechBox : Overlay
    {
        internal event Action Dismissed;
        internal TalkState State;
        internal string Heard;
        internal string Prompt = "> you: ";
        internal string Reply;
        internal int Revealed;
        internal double Opened = -1;
        internal double Leaving = -1;
        private readonly Random random = new Random();
        private Rectangle panelOnScreen;
        private bool clean;
        private bool lastCursor;
        private TalkState lastState;
        private string lastHeard;
        private string lastPrompt;
        private string lastReply;
        private int lastRevealed;
        private float lastScale;
        private int lastPalette;
        private Point lastHead;
        private Point lastFeet;
        private Rectangle lastArea;
        private int firstLine, visibleLines, totalLines;
        private string scrollReply;
        private RectangleF pages;
        private bool copied;
        private Action<bool> picked;
        private RectangleF yesButton, noButton;
        // A GIF she sends rides in this bubble under her words. Room is kept for it from her first letter so the bubble
        // doesn't jump, and it starts playing once the line has typed out.
        internal const double GifLeast = 4, GifLongest = 12;
        internal const int GifTallest = 180;
        private GifFrames gif;
        private string gifName, gifLine;
        private double gifStarted = -1;
        private int gifFrame, lastGifFrame = -1;
        private GifFrames lastGif;
        private bool lastGifUp;
        private Rectangle gifBox, gifOnScreen;
        internal bool HasGif { get { return gif != null; } }
        internal GifFrames Gif { get { return gif; } }
        internal string GifName { get { return gifName; } }
        internal double GifStarted { get { return gifStarted; } }
        internal int GifFrameShown { get { return gifBox.IsEmpty ? -1 : gifFrame; } }
        // Where the GIF sits in the last picture drawn, and on screen; empty when it wasn't drawn.
        internal Rectangle GifBox { get { return gifBox; } }
        internal Rectangle GifOnScreen { get { return gifOnScreen; } }
        // About two loops, never under GifLeast or over GifLongest seconds.
        internal double GifStay { get { return gif == null ? 0 : Math.Max(GifLeast, Math.Min(GifLongest, 2 * gif.Loop / 1000.0)); } }
        internal bool GifHolding(double now) { return gif != null && (gifStarted < 0 || now < gifStarted + GifStay); }

        internal void ShowGif(GifFrames frames, string name)
        {
            DropGif();
            gif = frames;
            gifName = name ?? "";
        }

        internal void DropGif()
        {
            if (gif != null) gif.Dispose();
            gif = null;
            gifName = gifLine = null;
            gifStarted = -1;
            gifFrame = 0;
            gifBox = gifOnScreen = Rectangle.Empty;
            clean = false;
        }

        // The widest a GIF draws at scale s: her usual line of text.
        internal static Size GifRoom(float s)
        {
            using (Font font = Look.Mono(14 * s, FontStyle.Regular)) return new Size((int)(Columns * Look.CharWidth(font)), (int)(GifTallest * s));
        }

        internal bool Choosing { get { return picked != null; } }
        internal RectangleF YesButton { get { return yesButton; } }
        internal RectangleF NoButton { get { return noButton; } }

        internal string AskTitle;
        internal string[] AskLines = new string[0];
        private int ChoiceRows { get { return !Choosing ? 0 : AskTitle == null ? 2 : 3 + Math.Min(3, AskLines.Length); } }

        internal void Choose(Action<bool> answer)
        {
            Choose(answer, null, null);
        }

        internal void Choose(Action<bool> answer, string title, string[] lines)
        {
            picked = answer;
            AskTitle = answer == null ? null : title;
            AskLines = answer == null || lines == null ? new string[0] : lines;
            yesButton = noButton = RectangleF.Empty;
            clean = false;
        }

        internal void Pick(bool yes)
        {
            Action<bool> answer = picked;
            if (answer != null) answer(yes);
            if (picked == answer) Choose(null);
        }

        internal void ClickChoice(Point point)
        {
            if (Choosing) Pick(yesButton.Contains(point));
        }
        internal Action<string> Copying = delegate(string reply) { Clipboard.SetText(reply); };
        private const int Columns = 34;
        private static string Speaker { get { return CompanionPack.Name.ToUpperInvariant() + ": "; } }

        internal SpeechBox() : base("Capri says") { Look.UsePointer(this); }

        internal Rectangle PanelOnScreen { get { return panelOnScreen; } }
        internal bool Scrollable { get { return totalLines > visibleLines; } }
        internal int FirstLine { get { return firstLine; } }
        internal int VisibleLines { get { return visibleLines; } }
        internal int TotalLines { get { return totalLines; } }

        internal void ScrollRows(int rows)
        {
            firstLine = (int)Math.Max(0, Math.Min((long)Math.Max(0, totalLines - visibleLines), (long)firstLine + rows));
            clean = false;
            if (Visible) Update(Math.Max(Opened + 1, 0), lastScale, lastHead, lastFeet, lastArea);
        }

        // Right click copies all she said, even the pages that aren't showing.
        internal void CopyReply()
        {
            if (string.IsNullOrEmpty(Reply)) return;
            try { Copying(Reply); }
            catch (System.Runtime.InteropServices.ExternalException) { return; }
            copied = true;
            clean = false;
            if (Visible) Update(Math.Max(Opened + 1, 0), lastScale, lastHead, lastFeet, lastArea);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (e.Delta != 0) ScrollRows(e.Delta > 0 ? -3 : 3);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right) { CopyReply(); return; }
            if (e.Button != MouseButtons.Left) return;
            if (Choosing) { ClickChoice(e.Location); return; }
            if (Scrollable && pages.Contains(e.Location)) { ScrollRows(e.X < pages.Left + pages.Width / 2 ? -visibleLines : visibleLines); return; }
            if (Dismissed != null) Dismissed();
        }

        internal static int Fit(string text)
        {
            int length = Look.Cells(text);
            return length > 420 ? 56 : length > 220 ? 44 : Columns;
        }

        internal static float PanelWidth(float s)
        {
            using (Font font = Look.Mono(14 * s, FontStyle.Regular)) return 24 * s + Columns * Look.CharWidth(font) + 14 * s;
        }

        internal void Update(double now, float s, Point head, Point feet, Rectangle area)
        {
            float glitch = 0;
            if (Opened >= 0 && now - Opened < 0.2) glitch = (float)(1 - (now - Opened) / 0.2);
            if (Leaving >= 0) glitch = (float)Math.Min(1, (now - Leaving) / 0.25 + 0.3);
            bool cursor = State == TalkState.Thinking || State == TalkState.Talking ? (State == TalkState.Talking || (int)(now * 2.5) % 2 == 0) : (int)(now * 2) % 2 == 0;
            int revealed = State == TalkState.Thinking || Reply == null ? 0 : Math.Min(Reply.Length, Math.Max(0, Revealed));
            // Once it's playing it stays with that line; a different line after it (not just more of the same) lets it go.
            if (gif != null && gifStarted >= 0 && (Reply == null || !Reply.StartsWith(gifLine, StringComparison.Ordinal))) DropGif();
            if (gif != null && gifStarted < 0 && State != TalkState.Thinking && Reply != null && revealed >= Reply.Length) { gifStarted = now; gifLine = Reply; }
            gifFrame = gif != null && gifStarted >= 0 ? gif.At(now - gifStarted) : 0;
            bool gifUp = gif != null && gifStarted >= 0;
            if (glitch == 0 && clean && Visible && Image != null && cursor == lastCursor && State == lastState && Heard == lastHeard && Prompt == lastPrompt && Reply == lastReply && revealed == lastRevealed && s == lastScale && Neon.PaletteStamp == lastPalette && head == lastHead && feet == lastFeet && area == lastArea
                && gif == lastGif && gifUp == lastGifUp && gifFrame == lastGifFrame) return;
            Point at;
            Bitmap image = Render(s, head, feet, area, cursor, out at);
            if (glitch > 0)
            {
                Bitmap broken = Glitch(image, glitch, s);
                image.Dispose();
                image = broken;
            }
            // A frame of her glitch is never what stays up when the next one can't be drawn (fushen, 10 Nov: her bubble sat torn
            // over a game until she was restarted). A clean frame stays until its new words draw.
            try { Present(image, at); }
            catch (Exception)
            {
                image.Dispose();
                if (!clean && Visible) Hide();
                throw;
            }
            clean = glitch == 0;
            lastCursor = cursor;
            lastState = State;
            lastHeard = Heard;
            lastPrompt = Prompt;
            lastReply = Reply;
            lastRevealed = revealed;
            lastScale = s;
            lastPalette = Neon.PaletteStamp;
            lastHead = head;
            lastFeet = feet;
            lastArea = area;
            lastGif = gif;
            lastGifUp = gifUp;
            lastGifFrame = gifFrame;
        }

        internal Bitmap Render(float s, Point head, Point feet, Rectangle area, bool cursorOn, out Point at)
        {
            if (scrollReply != Reply) { firstLine = 0; scrollReply = Reply; copied = false; }
            s = Math.Min(s, Math.Min(area.Width / 160f, area.Height / 150f));
            string all = Speaker + (Reply ?? "") + (Heard ?? "");
            using (Font text = Look.Mono(14 * s, FontStyle.Regular, GraphicsUnit.Pixel, all))
            using (Font heard = Look.Mono(14 * s, FontStyle.Italic, GraphicsUnit.Pixel, all))
            using (Font bold = Look.Mono(14 * s, FontStyle.Bold, GraphicsUnit.Pixel, all))
            {
                float cw = Look.CharWidth(text);
                float line = 19 * s;
                float margin = 12 * s;
                float top = 10 * s;
                float tail = 16 * s;
                int columns = Math.Max(1, Math.Min(Fit(Speaker + (Reply ?? "")), (int)Math.Floor((area.Width - 62 * s) / cw)));
                List<string> lines = Look.Wrap(Speaker + (Reply ?? ""), columns);
                // Her own remarks have no prompt, so nothing sits above her words.
                int above = string.IsNullOrEmpty(Prompt) && !copied ? 0 : 1;
                float panelWidth = 24 * s + columns * cw + 14 * s;
                totalLines = lines.Count;
                int choices = ChoiceRows;
                // The GIF keeps its shape, no wider than her usual line and short enough to leave two lines of words on screen.
                // It also shrinks to fit over her head or under her feet, whichever has more room, when her words would fit
                // there alone, so it never pushes the bubble down over her. One with no room for it at all isn't drawn, and
                // leaves no gap.
                Size gifSize = Size.Empty;
                if (gif != null && State != TalkState.Thinking)
                {
                    int wordsRoom = Math.Max(1, (int)Math.Floor((area.Height - 53 * s) / line) - above - choices);
                    int wordsShown = Math.Min(lines.Count, lines.Count > wordsRoom ? Math.Max(1, wordsRoom - 1) : wordsRoom);
                    float wordsHeight = top + 13 * s + line * (above + wordsShown + (lines.Count > wordsShown ? 1 : 0) + choices) + 10 * s + tail + 4 * s;
                    float side = Math.Max(head.Y - area.Top, area.Bottom - feet.Y) - wordsHeight - 8 * s;
                    float wide = Math.Min(columns, Columns) * cw, tall = Math.Min(GifTallest * s, area.Height - 61 * s - line * (above + choices + 2));
                    if (side >= 16 * s) tall = Math.Min(tall, side);
                    float fit = Math.Min(1, Math.Min(wide / gif.Shown.Width, tall / gif.Shown.Height));
                    Size fitted = new Size((int)Math.Floor(gif.Shown.Width * fit), (int)Math.Floor(gif.Shown.Height * fit));
                    if (fitted.Width >= 16 * s && fitted.Height >= 16 * s) gifSize = fitted;
                }
                float gifRows = gifSize.IsEmpty ? 0 : gifSize.Height + 8 * s;
                int room = Math.Max(1, (int)Math.Floor((area.Height - 53 * s - gifRows) / line) - above - choices);
                visibleLines = Math.Min(totalLines, totalLines > room ? Math.Max(1, room - 1) : room);
                firstLine = Math.Max(0, Math.Min(firstLine, totalLines - visibleLines));
                float panelHeight = 13 * s + line * (above + visibleLines + (Scrollable ? 1 : 0) + choices) + 10 * s + gifRows;
                int width = (int)Math.Ceiling(panelWidth + margin * 2);
                int height = (int)Math.Ceiling(top + panelHeight + tail + 4 * s);
                bool below = head.Y - height < area.Top;
                Point tip = below ? feet : head;
                int left = Math.Max(area.Left, Math.Min(area.Right - width, (int)(tip.X - margin - panelWidth * 0.7f)));
                int y = Math.Max(area.Top, Math.Min(area.Bottom - height, below ? tip.Y : tip.Y - height));
                at = new Point(left, y);
                RectangleF panel = new RectangleF(margin, below ? tail + 4 * s : top, panelWidth, panelHeight);
                panelOnScreen = new Rectangle(left + (int)panel.X, y + (int)panel.Y, (int)panel.Width, (int)panel.Height);
                gifBox = gifSize.IsEmpty || gifStarted < 0 ? Rectangle.Empty : new Rectangle(new Point((int)Math.Round(panel.Left + 24 * s), (int)Math.Round(panel.Top + 12 * s + line * (above + visibleLines) + 4 * s)), gifSize);
                gifOnScreen = gifBox.IsEmpty ? Rectangle.Empty : new Rectangle(left + gifBox.X, y + gifBox.Y, gifBox.Width, gifBox.Height);
                pages = Scrollable ? new RectangleF(panel.Left + 24 * s, panel.Bottom - 10 * s - line - line * choices, panel.Width - 38 * s, line) : RectangleF.Empty;
                RectangleF card = Choosing && AskTitle != null ? new RectangleF(panel.Left + 22 * s, panel.Bottom - 8 * s - line * choices + 2 * s, panel.Width - 34 * s, line * choices - 2 * s) : RectangleF.Empty;
                if (card.IsEmpty)
                {
                    yesButton = Choosing ? new RectangleF(panel.Left + 24 * s, panel.Bottom - 10 * s - line * 1.7f, (panel.Width - 58 * s) / 2, line * 1.4f) : RectangleF.Empty;
                    noButton = Choosing ? new RectangleF(yesButton.Right + 10 * s, yesButton.Top, yesButton.Width, yesButton.Height) : RectangleF.Empty;
                }
                else
                {
                    yesButton = new RectangleF(card.Left + 10 * s, card.Bottom - 6 * s - line * 1.2f, cw * 5 + 20 * s, line * 1.2f);
                    noButton = new RectangleF(yesButton.Right + 8 * s, yesButton.Top, cw * 2 + 20 * s, yesButton.Height);
                }
                float tipX = Math.Max(panel.Left + 32 * s, Math.Min(panel.Right - 10 * s, tip.X - left));
                float tipY = below ? 0 : height - 1;
                bool glass = GlassLook.On;
                Bitmap image = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
                using (Graphics graphics = Graphics.FromImage(image))
                using (GraphicsPath path = Look.Plate(panel, 10 * s, tipX, tipY, 18 * s))
                {
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    if (glass) TalkGlass.Body(graphics, path, panel, s, 10 * s);
                    else
                    {
                    using (Pen glow = new Pen(Color.FromArgb(46, BubbleLook.Cyan), 7 * s)) graphics.DrawPath(glow, path);
                    using (Brush fill = new SolidBrush(Color.FromArgb(238, BubbleLook.Panel))) graphics.FillPath(fill, path);
                    graphics.SetClip(path);
                    using (Pen scan = new Pen(Color.FromArgb(9, 255, 255, 255), Math.Max(1, s)))
                        for (float row = panel.Top; row < panel.Bottom; row += 3 * s) graphics.DrawLine(scan, panel.Left, row, panel.Right, row);
                    graphics.ResetClip();
                    using (Pen edge = new Pen(BubbleLook.Cyan, 2 * s)) graphics.DrawPath(edge, path);
                    }
                    using (Brush red = new SolidBrush(glass ? GlassLook.Coral : BubbleLook.Red)) graphics.FillRectangle(red, panel.Left + 10 * s, panel.Top + 13 * s, 3 * s, panel.Height - 26 * s - (card.IsEmpty ? 0 : card.Height + 6 * s));
                    float x = panel.Left + 24 * s;
                    float row2 = panel.Top + 12 * s;
                    if (above > 0)
                    {
                        string you = copied ? "> sys: copied" : Prompt + (Heard ?? "");
                        if (Look.Cells(you) > columns) you = Look.Cut(you, columns - 3) + "...";
                        using (Brush dim = new SolidBrush(glass ? GlassLook.Dim : BubbleLook.Dim)) Look.Draw(graphics, you, heard, dim, x, row2);
                        row2 += line;
                    }
                    int[] takes = Look.Takes(lines, Speaker + (Reply ?? ""), Speaker.Length + (State == TalkState.Thinking ? (Reply ?? "").Length : Math.Max(0, Revealed)));
                    PointF caret = new PointF(x, row2);
                    using (Brush red = new SolidBrush(glass ? GlassLook.Coral : BubbleLook.Red))
                    using (Brush ink = new SolidBrush(glass ? GlassLook.White : BubbleLook.Blue))
                    {
                        float right = x + columns * cw;
                        for (int i = firstLine; i < firstLine + visibleLines && takes[i] > 0; i++)
                        {
                            string shown = lines[i].Substring(0, takes[i]);
                            int name = i == 0 ? Math.Min(takes[i], Speaker.Length - 1) : 0;
                            if (name > 0 && glass) GlassLook.Text(graphics, shown.Substring(0, name), GlassLook.Label(15 * s), new RectangleF(x, row2 + (i - firstLine) * line, name * cw + cw, line), GlassLook.Ink, StringAlignment.Near, 0.8f * s);
                            else if (name > 0) graphics.DrawString(shown.Substring(0, name), bold, red, x, row2, StringFormat.GenericTypographic);
                            string words = shown.Substring(name);
                            float from = x + name * cw;
                            // An Arabic, Urdu, Persian or Hebrew line grows leftwards from the right edge as she types it. The whole
                            // line decides, so it doesn't flip sides partway through.
                            if (Look.RightToLeft(lines[i].Substring(name)))
                            {
                                graphics.DrawString(words, text, ink, new RectangleF(from, row2 + (i - firstLine) * line, right - from, line), Look.Leftward);
                                caret = new PointF(right - graphics.MeasureString(words, text, PointF.Empty, Look.Leftward).Width - cw - 2 * s, row2 + (i - firstLine) * line);
                            }
                            else
                            {
                                float end = Look.Draw(graphics, words, text, ink, from, row2 + (i - firstLine) * line);
                                caret = new PointF(Look.Burmese(words) ? end : Look.Thai(words) || Look.Indic(words) ? from + graphics.MeasureString(words, text, PointF.Empty, Look.Spaced).Width : x + Look.Cells(shown) * cw, row2 + (i - firstLine) * line);
                            }
                        }
                        if (cursorOn && (firstLine + visibleLines == totalLines || takes[firstLine + visibleLines] == 0)) graphics.FillRectangle(ink, caret.X + s, caret.Y + s, cw * 0.85f, line - 5 * s);
                    }
                    if (!gifBox.IsEmpty)
                    {
                        Bitmap frame = gif.Frame(Math.Min(gifFrame, gif.Count - 1));
                        bool same = frame.Width == gifBox.Width && frame.Height == gifBox.Height;
                        SmoothingMode smoothing = graphics.SmoothingMode;
                        graphics.SmoothingMode = SmoothingMode.None;
                        graphics.InterpolationMode = same ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
                        graphics.PixelOffsetMode = same ? PixelOffsetMode.Half : PixelOffsetMode.HighQuality;
                        graphics.DrawImage(frame, gifBox);
                        // A thin rim so a dark GIF doesn't melt into her panel.
                        using (Pen rim = new Pen(Color.FromArgb(glass ? 160 : 90, glass ? GlassLook.Edge : BubbleLook.Cyan), 1)) graphics.DrawRectangle(rim, gifBox.X - 1, gifBox.Y - 1, gifBox.Width + 1, gifBox.Height + 1);
                        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        graphics.SmoothingMode = smoothing;
                    }
                    if (Scrollable)
                    {
                        string paging = "< PREV   " + (firstLine + 1) + "-" + (firstLine + visibleLines) + "/" + totalLines + "   NEXT >";
                        using (Brush dim = new SolidBrush(glass ? GlassLook.Dim : BubbleLook.Dim)) Look.Draw(graphics, paging, text, dim, pages.Left, pages.Top);
                    }
                    if (Choosing && !card.IsEmpty) DrawAsk(graphics, card, s, cw, line, text, bold);
                    else if (Choosing && glass)
                    {
                        Font word = GlassLook.Label(14 * s);
                        GlassLook.Cta(graphics, yesButton, "YES", word, s, false);
                        GlassLook.Chip(graphics, noButton, "NO", word, s, false);
                    }
                    else if (Choosing)
                    {
                        using (Pen edge = new Pen(BubbleLook.Cyan, Math.Max(1, s)))
                        using (Brush ink = new SolidBrush(BubbleLook.Blue))
                        {
                            graphics.DrawRectangle(edge, yesButton.X, yesButton.Y, yesButton.Width, yesButton.Height);
                            graphics.DrawRectangle(edge, noButton.X, noButton.Y, noButton.Width, noButton.Height);
                            Look.Draw(graphics, "Yes", bold, ink, yesButton.Left + 10 * s, yesButton.Top + 3 * s);
                            Look.Draw(graphics, "No", bold, ink, noButton.Left + 10 * s, noButton.Top + 3 * s);
                        }
                    }
                }
                return image;
            }
        }

        private void DrawAsk(Graphics graphics, RectangleF card, float s, float cw, float line, Font text, Font bold)
        {
            if (GlassLook.On) { DrawGlassAsk(graphics, card, s, cw, line, text); return; }
            int columns = Math.Max(4, (int)Math.Floor((card.Width - 20 * s) / cw));
            using (GraphicsPath plate = Neon.Cut(card, 0, 0, 8 * s, 0))
            using (Brush fill = new SolidBrush(Color.FromArgb(250, Neon.Tone(16, 15, 20))))
            using (Pen edge = new Pen(BubbleLook.Yellow, Math.Max(1, 1.5f * s)))
            {
                graphics.FillPath(fill, plate);
                graphics.DrawPath(edge, plate);
            }
            float x = card.Left + 10 * s, y = card.Top + 3 * s;
            string title = AskTitle.ToUpperInvariant(), side = "ASKS FIRST";
            int room = columns - side.Length - 2;
            if (Look.Cells(title) > room) title = Look.Cut(title, Math.Max(1, room - 3)) + "...";
            using (Brush amber = new SolidBrush(BubbleLook.Yellow)) Look.Draw(graphics, title, bold, amber, x, y);
            using (Brush dim = new SolidBrush(BubbleLook.Dim))
            {
                if (room > 4) Look.Draw(graphics, side, text, dim, card.Right - 10 * s - side.Length * cw, y);
                int shown = Math.Min(3, AskLines.Length);
                for (int i = 0; i < shown; i++)
                {
                    string one = i == 2 && AskLines.Length > 3 ? (AskLines.Length - 2) + " more" : AskLines[i] ?? "";
                    if (Look.Cells(one) > columns) one = Look.Cut(one, columns - 3) + "...";
                    using (Brush ink = new SolidBrush(BubbleLook.Ink)) Look.Draw(graphics, one, text, ink, x, y + line * (i + 1));
                }
                string hint = "or say yes";
                float after = noButton.Right + 10 * s;
                if (after + hint.Length * cw <= card.Right - 10 * s) Look.Draw(graphics, hint, text, dim, card.Right - 10 * s - hint.Length * cw, yesButton.Top + (yesButton.Height - line) / 2 + 2 * s);
            }
            using (GraphicsPath yes = Neon.Cut(yesButton, 5 * s, 0, 5 * s, 0))
            using (GraphicsPath no = Neon.Cut(noButton, 5 * s, 0, 5 * s, 0))
            using (Brush cyan = new SolidBrush(BubbleLook.Cyan))
            using (Brush dark = new SolidBrush(BubbleLook.Panel))
            using (Brush red = new SolidBrush(BubbleLook.Red))
            using (Pen redEdge = new Pen(BubbleLook.Red, Math.Max(1, 1.5f * s)))
            {
                graphics.FillPath(cyan, yes);
                graphics.DrawPath(redEdge, no);
                float top = yesButton.Top + (yesButton.Height - line) / 2 + 2 * s;
                Look.Draw(graphics, "ALLOW", bold, dark, yesButton.Left + 10 * s, top);
                Look.Draw(graphics, "NO", bold, red, noButton.Left + 10 * s, top);
            }
        }

        private void DrawGlassAsk(Graphics graphics, RectangleF card, float s, float cw, float line, Font text)
        {
            int columns = Math.Max(4, (int)Math.Floor((card.Width - 20 * s) / cw));
            GlassLook.Plate(graphics, card, s, true, false, 6);
            float x = card.Left + 10 * s, y = card.Top + 3 * s;
            string title = AskTitle.ToUpperInvariant(), side = "ASKS FIRST";
            int room = columns - side.Length - 2;
            if (Look.Cells(title) > room) title = Look.Cut(title, Math.Max(1, room - 3)) + "...";
            GlassLook.Text(graphics, title, GlassLook.Label(14 * s), new RectangleF(x, y, card.Width - 20 * s, line), GlassLook.Gold, StringAlignment.Near, 1.2f * s);
            using (Brush dim = new SolidBrush(GlassLook.Dim))
            using (Brush ink = new SolidBrush(GlassLook.White))
            {
                if (room > 4) GlassLook.Text(graphics, side, GlassLook.Label(12 * s), new RectangleF(card.Left + 10 * s, y, card.Width - 20 * s, line), GlassLook.Dim, StringAlignment.Far, 1.2f * s);
                int shown = Math.Min(3, AskLines.Length);
                for (int i = 0; i < shown; i++)
                {
                    string one = i == 2 && AskLines.Length > 3 ? (AskLines.Length - 2) + " more" : AskLines[i] ?? "";
                    if (Look.Cells(one) > columns) one = Look.Cut(one, columns - 3) + "...";
                    Look.Draw(graphics, one, text, ink, x, y + line * (i + 1));
                }
                string hint = "or say yes";
                float after = noButton.Right + 10 * s;
                if (after + hint.Length * cw <= card.Right - 10 * s) Look.Draw(graphics, hint, text, dim, card.Right - 10 * s - hint.Length * cw, yesButton.Top + (yesButton.Height - line) / 2 + 2 * s);
            }
            Font word = GlassLook.Label(14 * s);
            GlassLook.Cta(graphics, yesButton, "ALLOW", word, s, false);
            GlassLook.Chip(graphics, noButton, "NO", word, s, false, GlassLook.Red);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && gif != null) { gif.Dispose(); gif = null; }
            base.Dispose(disposing);
        }

        private Bitmap Glitch(Bitmap clean, float amount, float s)
        {
            Bitmap broken = new Bitmap(clean.Width, clean.Height, PixelFormat.Format32bppPArgb);
            if (random.NextDouble() < 0.25 * amount) return broken;
            using (Graphics graphics = Graphics.FromImage(broken))
            {
                int y = 0;
                while (y < clean.Height)
                {
                    int band = Math.Min(clean.Height - y, (int)((3 + random.Next(10)) * s));
                    int shift = (int)((random.NextDouble() * 2 - 1) * 10 * s * amount);
                    graphics.DrawImage(clean, new Rectangle(shift, y, clean.Width, band), new Rectangle(0, y, clean.Width, band), GraphicsUnit.Pixel);
                    y += band;
                }
                for (int i = 0; i < 2; i++)
                {
                    int band = (int)((2 + random.Next(6)) * s);
                    int row = random.Next(Math.Max(1, clean.Height - band));
                    int shift = (int)((random.NextDouble() * 2 - 1) * 14 * s * amount);
                    bool cyan = i == 0, plain = Neon.Mono;
                    using (ImageAttributes tint = new ImageAttributes())
                    {
                        tint.SetColorMatrix(new ColorMatrix(new[]
                        {
                            new float[] { cyan && !plain ? 0 : 1, 0, 0, 0, 0 },
                            new float[] { 0, cyan || plain ? 1 : 0, 0, 0, 0 },
                            new float[] { 0, 0, cyan || plain ? 1 : 0, 0, 0 },
                            new float[] { 0, 0, 0, 0.6f * amount, 0 },
                            new float[] { 0, 0, 0, 0, 1 }
                        }));
                        graphics.DrawImage(clean, new Rectangle(shift, row, clean.Width, band), 0, row, clean.Width, band, GraphicsUnit.Pixel, tint);
                    }
                }
            }
            return broken;
        }
    }

    // Her type box, in her Mainframe's look: a dark well cut at the corners with a red rim and hot red strokes over the two
    // big corners, a red tick, YOU in rose and what they type in white. It opens where her speech box would.
    internal sealed class TypeBox : Form, LookWindow
    {
        internal event Action<string> Submitted;
        internal event Action CallModeChanged;
        internal Func<string, bool> TypedCommand;
        private readonly TextBox input;
        private readonly Label prompt;
        private readonly Button callMode;
        private readonly Label callNote;
        private readonly bool jobEdit;
        private bool calling;
        private float scale = 1;
        private Font typed;
        private Font label;

        internal TypeBox(bool editJob = false)
        {
            jobEdit = editJob;
            Text = jobEdit ? "Edit Capri's current instructions" : "Talk to Capri";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Neon.Well;
            DoubleBuffered = true;
            prompt = new Label();
            prompt.Text = jobEdit ? "EDIT JOB" : "YOU";
            prompt.ForeColor = Neon.Rose;
            prompt.BackColor = Neon.Well;
            prompt.AutoSize = true;
            prompt.UseMnemonic = false;
            input = new TextBox();
            input.BorderStyle = BorderStyle.None;
            input.BackColor = Neon.Well;
            input.ForeColor = Neon.White;
            // No limit, so her brain reads a long request whole.
            input.MaxLength = 0;
            input.AccessibleName = Text;
            input.HandleCreated += delegate { Native.SendMessage(input.Handle, 0x1501, new IntPtr(1), jobEdit ? "Edit and press Enter" : "Say something to Capri"); };
            input.KeyDown += delegate(object sender, KeyEventArgs key)
            {
                if (key.KeyCode == Keys.Enter) { key.SuppressKeyPress = true; Submit(true); }
                else if (key.KeyCode == Keys.Escape) { key.SuppressKeyPress = true; Hide(); }
            };
            input.GotFocus += delegate { Invalidate(); };
            input.LostFocus += delegate { Invalidate(); };
            Controls.Add(prompt);
            Controls.Add(input);
            callMode = new Button { FlatStyle = FlatStyle.Flat, BackColor = Neon.Well, ForeColor = Neon.Cyan, Text = "Call mode (beta): off", AccessibleName = "Call mode beta; say Capri to ask. Friend asks need your confirmation when enabled", TabIndex = 1 };
            callMode.FlatAppearance.BorderColor = Neon.Edge;
            callMode.Click += delegate { if (CallModeChanged != null) CallModeChanged(); };
            callMode.Paint += delegate(object sender, PaintEventArgs paint) { PaintCallMode(paint.Graphics); };
            callNote = new Label { Text = jobEdit ? "Enter applies. Click away to cancel." : CallSession.Reminder, ForeColor = Neon.White, BackColor = Neon.Well, UseMnemonic = false, Visible = jobEdit };
            Controls.Add(callMode);
            callMode.Visible = false;
            Controls.Add(callNote);
            Deactivate += delegate { Hide(); };
        }

        internal string Draft { get { return input.Text; } set { input.Text = value; } }

        internal bool CallMode
        {
            get { return calling; }
            set
            {
                calling = value;
                callMode.Text = value ? "Call mode (beta): on" : "Call mode (beta): off";
                callNote.Visible = value;
                if (typed != null)
                {
                    Arrange();
                    Rectangle area = Screen.FromControl(this).WorkingArea;
                    Top = Math.Max(area.Top, Math.Min(Top, area.Bottom - Height));
                }
            }
        }

        private void PaintCallMode(Graphics graphics)
        {
            if (!GlassLook.On) return;
            float s = scale;
            GlassLook.Quality(graphics);
            GlassLook.Behind(graphics, callMode, s);
            string words = callMode.Text.ToUpperInvariant();
            RectangleF box = new RectangleF(0, 0, callMode.Width - 1, callMode.Height - 1);
            if (calling) GlassLook.Chip(graphics, box, words, GlassLook.Label(13 * s), s, true, GlassLook.Cyan);
            else GlassLook.Chip(graphics, box, words, GlassLook.Label(13 * s), s, false);
        }

        private RectangleF Well(float s)
        {
            return new RectangleF(input.Left - 10 * s, 7 * s, Width - input.Left + 10 * s - 14 * s, 30 * s);
        }

        private void Arrange()
        {
            float s = scale;
            bool glass = GlassLook.On;
            Height = (int)((jobEdit ? 74 : calling ? 92 : 48) * s);
            BackColor = glass ? GlassLook.Base : Neon.Well;
            Color ground = glass ? Color.FromArgb(17, 8, 12) : Neon.Well;
            input.BackColor = ground;
            input.ForeColor = glass ? GlassLook.White : Neon.White;
            prompt.BackColor = glass ? Color.Transparent : Neon.Well;
            prompt.ForeColor = glass ? GlassLook.Ink : Neon.Rose;
            callNote.BackColor = glass ? Color.Transparent : Neon.Well;
            callNote.ForeColor = glass ? GlassLook.Dim : Neon.White;
            callMode.BackColor = glass ? GlassLook.Base : Neon.Well;
            input.Font = glass ? GlassLook.Mono(15 * s) : typed;
            prompt.Font = glass ? GlassLook.Title(15 * s) : label;
            prompt.Location = new Point((int)(24 * s), ((int)(44 * s) - prompt.PreferredHeight) / 2);
            input.Location = new Point(prompt.Right + (int)((glass ? 20 : 10) * s), ((int)(44 * s) - input.PreferredHeight) / 2 + (int)s);
            input.Width = Width - input.Left - (int)((glass ? 24 : 16) * s);
            callMode.SetBounds((int)(24 * s), (int)(44 * s), Width - (int)(48 * s), (int)(26 * s));
            callNote.SetBounds((int)(24 * s), (int)(48 * s), Width - (int)(48 * s), (int)((jobEdit ? 20 : 38) * s));
            callMode.Font = label;
            callNote.Font = glass ? GlassLook.Semi(11.5f * s) : label;
            if (glass) GlassLook.Clip(this, s); else Neon.Clip(this, 10 * s, 4 * s);
            Invalidate();
        }

        internal void Open(Point head, Point feet, Rectangle area, float s, Rectangle above)
        {
            if (typed == null || scale != s)
            {
                scale = s;
                Font oldTyped = typed;
                Font oldLabel = label;
                typed = Neon.Type(15 * s, false, GraphicsUnit.Pixel);
                label = Neon.Type(12.5f * s, true, GraphicsUnit.Pixel);
                input.Font = typed;
                prompt.Font = label;
                if (oldTyped != null) { oldTyped.Dispose(); oldLabel.Dispose(); }
            }
            int width = (int)SpeechBox.PanelWidth(s);
            int height = (int)((jobEdit ? 74 : calling ? 92 : 48) * s);
            bool below = head.Y - height - 20 * s < area.Top;
            int left = Math.Max(area.Left, Math.Min(area.Right - width, (int)(head.X - width * 0.7f)));
            int top = below ? feet.Y + (int)(8 * s) : head.Y - height - (int)(18 * s);
            Bounds = new Rectangle(left, Math.Max(area.Top, Math.Min(top, area.Bottom - height)), width, height);
            Arrange();
            if (!above.IsEmpty) Follow(above, area);
            Show();
            Activate();
            input.Focus();
            if (jobEdit) input.SelectAll();
            else input.SelectionStart = input.Text.Length;
        }

        internal void Follow(Rectangle above, Rectangle area)
        {
            int top = above.Top - Height - (int)(16 * scale);
            if (top < area.Top) top = above.Bottom + (int)(8 * scale);
            top = Math.Max(area.Top, Math.Min(top, area.Bottom - Height));
            Point target = new Point(above.Left, top);
            if (Location != target) Location = target;
        }

        private void Submit(bool keyboard = false)
        {
            string text = input.Text.Trim();
            if (text.Length == 0) return;
            input.Text = "";
            if (keyboard && TypedCommand != null && TypedCommand(text)) return;
            if (Submitted != null) Submitted(text);
        }

        internal void Send(string text) { input.Text = text; Submit(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            float s = scale;
            if (GlassLook.On)
            {
                GlassLook.Quality(e.Graphics);
                GlassLook.Ground(e.Graphics, Size, s);
                GlassLook.Field(e.Graphics, Well(s), s, Color.FromArgb(input.Focused ? 230 : 150, input.Focused ? GlassLook.Cyan : GlassLook.Edge), 10);
                GlassLook.Rim(e.Graphics, Size, s);
                return;
            }
            Neon.Frame(e.Graphics, Size, s, 10 * s, 4 * s, 36 * s, 10 * s);
            using (Brush tick = new SolidBrush(Neon.Hot)) e.Graphics.FillRectangle(tick, 12 * s, 12 * s, 2.5f * s, Height - 24 * s);
        }
    }
    internal sealed partial class Companion
    {
        // Her old strips that are drawn in her old standing pose, which her artist's standing set stands in for, and how hard
        // the glitch under her is on each of their cells. Her grin has no new art: her loop plays through it, with a flicker
        // of glitch at its start.
        private static readonly Dictionary<string, double[]> StandIns = new Dictionary<string, double[]>
        {
            { "glitch", new[] { 0.5, 1.0, 0.8, 1.0, 0.6, 0.9, 0.5, 0.7, 0.3, 0.1 } },
            { "arrive", new[] { 1.0, 1.0, 1.0, 1.0, 1.0, 0.9, 0.8, 0.9, 0.7, 0.6, 0.45, 0.3, 0.15, 0.05 } },
            { "leave", new[] { 0.1, 0.3, 0.5, 0.7, 0.9, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0 } },
            { "wake", new[] { 1.0, 0.9, 1.0, 0.8, 0.9, 0.7, 0.8, 0.6, 0.5, 0.4, 0.3, 0.2, 0.1 } },
            { "grin", new[] { 0.6, 0.3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 } },
            // Her old blinks and mouths only ever go with her old 16 cells, but drawn on their own they're her old stand too.
            { "blink", new[] { 0.0 } },
            { "blink_glitch", new[] { 0.3, 0.5, 0.3, 0.1 } },
            { "mouth", new[] { 0.0 } }
        };
        // Her other old strips at her standing size, in other poses: asleep, held by the cursor, walking. A new strip her standing
        // size has to go in this list or in StandIns.
        internal static readonly string[] OtherPoses = { "sleep", "dangle", "walk" };
        private static string standInSkin;
        private static readonly Dictionary<string, bool> skinShips = new Dictionary<string, bool>();
        // Every clip her window draws, while a check is listening.
        private List<Clip> drawnLog;

        internal static double UnderLevel(Clip of, int cell)
        {
            double[] levels;
            if (of == null || of.Title == null || !StandIns.TryGetValue(of.Title, out levels)) return 0;
            return levels[Math.Max(0, cell) % levels.Length];
        }

        // Whether her standing loop is drawn in place of shown: shown is one of those old strips, she's on her artist's standing
        // set, and the skin she's wearing, if any, doesn't bring its own strip for it.
        internal static bool StandsIn(Clip shown, Clip stand)
        {
            if (shown == null || shown == stand || stand.Old || shown.Title == null || !StandIns.ContainsKey(shown.Title)) return false;
            return !SkinShips(shown.Title);
        }

        internal static bool SkinShips(string title)
        {
            string skin = SkinFolder;
            if (skin == null || title == null) return false;
            bool ships;
            lock (skinShips)
            {
                if (!ReferenceEquals(skin, standInSkin)) { standInSkin = skin; skinShips.Clear(); }
                if (!skinShips.TryGetValue(title, out ships)) skinShips[title] = ships = File.Exists(Path.Combine(skin, title + ".png"));
            }
            return ships;
        }

        // Her glitch on her artist's standing set: drawn through her own RenderFrame, every step is her new frame whole on top
        // of the underlay made from that same frame, cleared right by the lighter drawing on both facings and at two sizes;
        // her loop picks up where it was afterwards; Legacy stand still plays the old strip. Pictures go in output.
        private void SmokeGlitchUnder(List<string> checks, string output)
        {
            bool framesWas = frames.Enabled, signalsWas = signals.Enabled, motionWas = preferences.Motion, facingWas = facingLeft, veilWas = veiled, hologramWas = preferences.Hologram;
            bool hiddenWas = hidden, dockedWas = docked, ridingWas = riding, panelWas = onPanel, fallingWas = falling, draggingWas = dragging, lyingWas = lying, walkingWas = walking;
            int sizeWas = preferences.Size;
            Size canvasWas = Size;
            double startWas = clipStart, veilUntilWas = veilUntil, leanWas = leanAngle, glitchWas = nextGlitch, dizzyWas = dizzyUntil, moodWas = huskMoodAt;
            Clip clipWas = clip, blinkWas = blinkWith;
            Ledge seatWas = seat;
            string speechWas = speech;
            TalkState talkWas = talkState;
            List<Note> notesWas = new List<Note>(notes);
            Directory.CreateDirectory(output);
            string worst = "";
            // How many pixels of two pictures differ by more than slack in any channel, and where the first one is.
            Func<Bitmap, Bitmap, int, int> apart = delegate(Bitmap a, Bitmap b, int slack)
            {
                int[] first = new int[a.Width * a.Height], second = new int[b.Width * b.Height];
                Pixels(a, new Rectangle(Point.Empty, a.Size), first, false);
                Pixels(b, new Rectangle(Point.Empty, b.Size), second, false);
                int off = 0;
                worst = "";
                for (int i = 0; i < first.Length; i++)
                    for (int shift = 0; shift < 32; shift += 8)
                        if (Math.Abs(((first[i] >> shift) & 255) - ((second[i] >> shift) & 255)) > slack)
                        {
                            if (off == 0) worst = " first at " + (i % a.Width) + "," + (i / a.Width) + ": 0x" + first[i].ToString("X8") + " against 0x" + second[i].ToString("X8");
                            off++;
                            break;
                        }
                return off;
            };
            // What she should look like: the underlay for that step made from her standing frame, then the frame over it, from
            // her cell cache as her window draws it.
            Func<int, int, Bitmap> expect = delegate(int step, int cell)
            {
                Bitmap drawn = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
                using (Graphics graphics = Graphics.FromImage(drawn))
                {
                    graphics.CompositingMode = CompositingMode.SourceOver;
                    graphics.CompositingQuality = CompositingQuality.HighQuality;
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.SmoothingMode = SmoothingMode.HighQuality;
                    graphics.TranslateTransform(Width / 2f, Height / 2f);
                    if (facingLeft) graphics.ScaleTransform(-1, 1);
                    Bitmap art = Art(idle);
                    int width = art.Width / idle.Count;
                    float tall = preferences.Size * idle.Height, wide = tall * width / art.Height;
                    RectangleF target = new RectangleF(-wide / 2f + idle.ShiftX * preferences.Size, -tall / 2f + idle.ShiftY * preferences.Size, wide, tall);
                    Rectangle from = new Rectangle(cell * width, 0, width, art.Height);
                    if (step >= 0) Shatter.Under(graphics, art, from, target, UnderLevel(glitch, step), underSeed * 16 + step);
                    if (!DrawCell(graphics, art, cell, width, wide, tall, target.X + wide / 2f, target.Y + tall / 2f, 0, 0, 0)) graphics.DrawImage(art, target, from, GraphicsUnit.Pixel);
                }
                return drawn;
            };
            Func<Bitmap> shot = delegate
            {
                Bitmap copy = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
                int[] pixels = new int[Width * Height];
                Pixels(bodySurface.Image, new Rectangle(Point.Empty, Size), pixels, false);
                Pixels(copy, new Rectangle(Point.Empty, Size), pixels, true);
                return copy;
            };
            try
            {
                frames.Stop(); signals.Stop();
                hidden = docked = riding = onPanel = falling = dragging = lying = walking = false;
                seat = null;
                veiled = false; veilUntil = -1; leanAngle = 0; dizzyUntil = huskMoodAt = -100;
                nextGlitch = double.MaxValue;
                speech = null; talkState = TalkState.Off;
                notes.Clear();
                preferences.Hologram = false;
                if (preferences.LegacyStand) ToggleLegacyStand();
                if (idle.Old || !StandsIn(glitch)) throw new Exception("Her own art with no skin didn't put her glitch under her.");

                int stepsChecked = 0, underPixels = int.MaxValue, oldOnly = int.MaxValue;
                foreach (int size in new[] { 240, 480 })
                    foreach (bool left in new[] { false, true })
                    {
                        preferences.Size = size;
                        Size = CanvasSize(size);
                        facingLeft = left;
                        preferences.Motion = false;
                        idle.Load(left);
                        bodyCells.Clear(); drawnClip = null;
                        Play(idle);
                        RenderFrame();
                        Play(glitch);
                        string tag = (left ? "left" : "right") + "-" + size;
                        for (int step = 0; step < glitch.Count; step++)
                        {
                            for (int tries = 0; tries < 3; tries++)
                            {
                                clipStart = clock.Elapsed.TotalSeconds - (step + 0.5) / glitch.Fps;
                                RenderFrame();
                                if (drawnUnder == step) break;
                            }
                            if (clip != glitch || drawnUnder != step || drawnClip != idle || drawnArt != Art(idle))
                                throw new Exception("Step " + step + " of her glitch (" + tag + ") wasn't her standing frame over the underlay: clip " + clip.Title + ", drawn " + (drawnClip == null ? "none" : drawnClip.Title) + ", under " + drawnUnder);
                            using (Bitmap got = shot())
                            using (Bitmap wanted = expect(step, 0))
                            using (Bitmap plain = expect(-1, 0))
                            using (Bitmap old = Stood(glitch, step))
                            {
                                int off = apart(got, wanted, 2);
                                if (off > 0) throw new Exception("Step " + step + " of her glitch (" + tag + ") isn't her standing frame over its underlay: " + off + " pixels off," + worst);
                                // Wherever her own frame is solid, she's exactly her own frame: nothing is drawn over her.
                                int[] her = new int[Width * Height], seen = new int[Width * Height], before = new int[Width * Height];
                                Pixels(plain, new Rectangle(Point.Empty, Size), her, false);
                                Pixels(got, new Rectangle(Point.Empty, Size), seen, false);
                                Pixels(old, new Rectangle(Point.Empty, Size), before, false);
                                int covered = 0, under = 0, oldShown = 0;
                                for (int i = 0; i < her.Length; i++)
                                {
                                    if (((uint)her[i] >> 24) == 255 && Math.Abs((her[i] & 255) - (seen[i] & 255)) + Math.Abs(((her[i] >> 8) & 255) - ((seen[i] >> 8) & 255)) + Math.Abs(((her[i] >> 16) & 255) - ((seen[i] >> 16) & 255)) > 6) covered++;
                                    if (her[i] == 0 && seen[i] != 0) under++;
                                    if (((uint)before[i] >> 24) > 128 && ((uint)seen[i] >> 24) <= 128) oldShown++;
                                }
                                if (covered > 0) throw new Exception("Something was drawn over her own frame in step " + step + " (" + tag + "): " + covered + " pixels.");
                                if (UnderLevel(glitch, step) >= 0.5 && under < 200) throw new Exception("Step " + step + " (" + tag + ") showed hardly any underlay: " + under + " pixels.");
                                if (UnderLevel(glitch, step) >= 0.5) underPixels = Math.Min(underPixels, under);
                                oldOnly = Math.Min(oldOnly, oldShown);
                                if (size == 240) { got.Save(Path.Combine(output, "after-" + tag + "-" + step + ".png"), ImageFormat.Png); old.Save(Path.Combine(output, "before-" + tag + "-" + step + ".png"), ImageFormat.Png); }
                            }
                            stepsChecked++;
                        }
                        // Past its last step she's back on her loop, and the lighter drawing clears every pixel of the underlay.
                        clipStart = clock.Elapsed.TotalSeconds - (glitch.Count + 0.2) / glitch.Fps;
                        RenderFrame();
                        if (clip != idle || drawnClip != idle || drawnUnder != -1) throw new Exception("Her glitch (" + tag + ") didn't end on her standing loop: " + clip.Title);
                        using (Bitmap got = shot())
                        using (Bitmap wanted = expect(-1, 0))
                        {
                            int off = apart(got, wanted, 2);
                            if (off > 0) throw new Exception("After her glitch (" + tag + ") the lighter drawing left " + off + " pixels of it behind," + worst);
                        }
                    }
                checks.Add("PASS glitch under her: on her artist's standing set each of its 10 steps is her own standing frame, untouched, over mint and violet ghosts, knocked-aside bands and bars made from that same frame, and nothing from glitch.png; facing right and left at 240 and 480 (" + stepsChecked + " steps, at least " + underPixels + " underlay pixels on a strong step, where the old strip would have shown at least " + oldOnly + " pixels of old art outside her new frame), and afterwards the lighter drawing clears every pixel of it");

                // Her loop runs on under the glitch from the frame it was on and carries on from there after it.
                preferences.Size = 240;
                Size = CanvasSize(240);
                facingLeft = false;
                preferences.Motion = true;
                Play(idle);
                clipStart = clock.Elapsed.TotalSeconds - 10.5 / idle.Fps - 3 * idle.Count / idle.Fps;
                double loopStart = clipStart;
                Play(glitch);
                double now = clock.Elapsed.TotalSeconds;
                int during = UnderCell(now), expected = (int)((now - loopStart) * idle.Fps) % idle.Count;
                if (during != expected || during < 10 || during > 14) throw new Exception("Under her glitch her loop didn't carry on from its frame: " + during + " against " + expected);
                clipStart -= 0.7; underFrom -= 0.7;
                now = clock.Elapsed.TotalSeconds;
                int last = UnderCell(now - 0.001);
                int back = Advance(now);
                if (clip != idle || clipStart != underFrom || back != UnderCell(now) || (back - last + idle.Count) % idle.Count > 1)
                    throw new Exception("After her glitch she didn't pick her loop up where it was: " + clip.Title + ", cell " + back + " after " + last);
                checks.Add("PASS glitch under her: her standing loop keeps its frame through the glitch (frame " + during + " as it starts) and goes on from it after (frame " + back + "), with no jump back to frame 0");

                // Legacy stand keeps the old strip, as it was.
                preferences.Motion = false;
                ToggleLegacyStand();
                if (!idle.Old || StandsIn(glitch)) throw new Exception("Legacy stand put her glitch under her.");
                bodyCells.Clear(); drawnClip = null;
                Play(glitch);
                clipStart = clock.Elapsed.TotalSeconds - 3.5 / glitch.Fps;
                RenderFrame();
                if (drawnClip != glitch || drawnUnder != -1 || drawnCell != 3) throw new Exception("Legacy stand didn't play the old glitch strip: " + (drawnClip == null ? "none" : drawnClip.Title) + " " + drawnCell);
                using (Bitmap got = shot())
                using (Bitmap old = Stood(glitch, 3))
                {
                    int off = apart(got, old, 2);
                    if (off > 0) throw new Exception("Legacy stand's glitch wasn't the old strip: " + off + " pixels off," + worst);
                    got.Save(Path.Combine(output, "legacy-glitch-3.png"), ImageFormat.Png);
                }
                ToggleLegacyStand();
                if (idle.Old || !StandsIn(glitch)) throw new Exception("Turning Legacy stand off didn't put her glitch back under her.");
                checks.Add("PASS glitch under her: with Legacy stand on she plays the old glitch strip pixel for pixel, and turning it off puts the underlay back");
            }
            finally
            {
                if (preferences.LegacyStand) ToggleLegacyStand();
                preferences.Size = sizeWas; Size = canvasWas; preferences.Motion = motionWas; preferences.Hologram = hologramWas;
                facingLeft = facingWas; veiled = veilWas; veilUntil = veilUntilWas; leanAngle = leanWas; nextGlitch = glitchWas;
                dizzyUntil = dizzyWas; huskMoodAt = moodWas;
                hidden = hiddenWas; docked = dockedWas; riding = ridingWas; onPanel = panelWas; falling = fallingWas; dragging = draggingWas; lying = lyingWas; walking = walkingWas;
                seat = seatWas; speech = speechWas; talkState = talkWas;
                notes.Clear(); notes.AddRange(notesWas);
                clip = clipWas; clipStart = startWas; blinkWith = blinkWas;
                bodyCells.Clear(); drawnClip = null; RenderFrame();
                if (framesWas) frames.Start();
                if (signalsWas) signals.Start();
            }
        }

        // Her glitch on her standing set as a film at real speed: her own RenderFrame off her real clock, about 30 times a
        // second, with a glitch partway in, facing right then left. Each frame is her window's picture.
        private void SmokeGlitchFilm(List<string> checks, string output)
        {
            bool framesWas = frames.Enabled, signalsWas = signals.Enabled, motionWas = preferences.Motion, facingWas = facingLeft;
            double glitchWas = nextGlitch;
            Clip clipWas = clip;
            try
            {
                frames.Stop(); signals.Stop();
                preferences.Motion = true;
                nextGlitch = double.MaxValue;
                if (preferences.LegacyStand) ToggleLegacyStand();
                int saved = 0, underFrames = 0;
                double slowest = 0;
                foreach (bool left in new[] { false, true })
                {
                    facingLeft = left;
                    idle.Load(left);
                    string folder = Path.Combine(output, left ? "film-left" : "film-right");
                    Directory.CreateDirectory(folder);
                    bodyCells.Clear(); drawnClip = null;
                    Play(idle);
                    double began = clock.Elapsed.TotalSeconds;
                    bool glitched = false;
                    using (StreamWriter times = new StreamWriter(Path.Combine(folder, "times.txt")))
                        for (int number = 0; ; number++)
                        {
                            double due = began + number / 30.0;
                            while (clock.Elapsed.TotalSeconds < due) System.Threading.Thread.Sleep(1);
                            double now = clock.Elapsed.TotalSeconds;
                            if (now - began > 2.4) break;
                            if (!glitched && now - began >= 0.8) { Play(glitch); glitched = true; }
                            long drawing = System.Diagnostics.Stopwatch.GetTimestamp();
                            RenderFrame();
                            double took = (System.Diagnostics.Stopwatch.GetTimestamp() - drawing) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                            if (drawnUnder >= 0) { slowest = Math.Max(slowest, took); underFrames++; }
                            using (Bitmap copy = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
                            {
                                int[] pixels = new int[Width * Height];
                                Pixels(bodySurface.Image, new Rectangle(Point.Empty, Size), pixels, false);
                                Pixels(copy, new Rectangle(Point.Empty, Size), pixels, true);
                                copy.Save(Path.Combine(folder, number.ToString("000") + ".png"), ImageFormat.Png);
                            }
                            times.WriteLine(number + " " + (now - began).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " " + took.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "ms " + clip.Title + " " + (drawnClip == null ? "-" : drawnClip.Title) + " " + drawnCell + " " + drawnUnder);
                            saved++;
                        }
                }
                if (underFrames < 24 || slowest > 60) throw new Exception("Her glitch didn't keep up at real speed: " + underFrames + " frames of it, the slowest " + slowest.ToString("0") + " ms.");
                checks.Add("PASS glitch film: " + underFrames + " of its frames under her at real speed, none slower than " + slowest.ToString("0") + " ms to draw; " + saved + " frames of her own drawing at real speed, facing right then left, in " + output);
            }
            finally
            {
                preferences.Motion = motionWas; facingLeft = facingWas; nextGlitch = glitchWas; clip = clipWas;
                bodyCells.Clear(); drawnClip = null; RenderFrame();
                if (framesWas) frames.Start();
                if (signalsWas) signals.Start();
            }
        }
    }
    internal sealed partial class Companion
    {
        // On her artist's standing set no frame of her old standing pose is ever drawn. Every strip her old standing size has
        // to be listed (drawn as her standing loop, or another pose), so a strip added the old way fails here;
        // then every clip is played through every cell by her own RenderFrame, both ways round, and the ways she comes back to
        // standing run at real speed, and none of what her window drew may be one of those strips. Legacy stand still plays
        // each of them pixel for pixel.
        private void SmokeOldStand(List<string> checks, string output)
        {
            bool framesWas = frames.Enabled, signalsWas = signals.Enabled, motionWas = preferences.Motion, facingWas = facingLeft, veilWas = veiled;
            bool ridingWas = riding, panelWas = onPanel, fallingWas = falling, draggingWas = dragging, lyingWas = lying, walkingWas = walking, hangingWas = hanging, instantWas = instant;
            double startWas = clipStart, veilUntilWas = veilUntil, leanWas = leanAngle, glitchWas = nextGlitch;
            Point anchorWas = anchor;
            Clip clipWas = clip;
            Ledge seatWas = seat;
            string speechWas = speech;
            Directory.CreateDirectory(output);
            try
            {
                frames.Stop(); signals.Stop();
                seat = null;
                riding = onPanel = falling = dragging = lying = walking = hanging = false;
                veiled = false; veilUntil = -1; leanAngle = 0; nextGlitch = double.MaxValue; speech = null;
                if (preferences.LegacyStand) ToggleLegacyStand();
                if (idle.Old) throw new Exception("She wasn't on her artist's standing set.");

                Clip[] every = Clip.Every();
                List<Clip> forbidden = new List<Clip>(), stoodIn = new List<Clip>();
                List<string> sorted = new List<string>();
                foreach (Clip strip in every)
                {
                    if (strip.Title == null) continue;
                    Bitmap art = strip.Strip;
                    if (art == null || art.Height != 384 || art.Width / strip.Count != 240 || Math.Abs(strip.Height - 1.11f) > 0.001f) continue;
                    bool other = Array.IndexOf(OtherPoses, strip.Title) >= 0;
                    if (!other && !StandIns.ContainsKey(strip.Title))
                        throw new Exception("The strip " + strip.Title + " is her old standing size, but it isn't drawn as her standing loop on her new stand or listed as another pose.");
                    if (!other) forbidden.Add(strip);
                    if (StandIns.ContainsKey(strip.Title)) { stoodIn.Add(strip); if (!StandsIn(strip)) throw new Exception(strip.Title + " doesn't stand in on her new stand."); }
                    sorted.Add(strip.Title + (other ? " (other pose)" : " (her loop stands in)"));
                }
                if (stoodIn.Count != StandIns.Count) throw new Exception("Only " + stoodIn.Count + " of the " + StandIns.Count + " standing strips were found.");
                Func<string> drew = delegate
                {
                    foreach (Clip shown in drawnLog) if (forbidden.Contains(shown)) return shown.Title;
                    return null;
                };

                drawnLog = new List<Clip>();
                preferences.Motion = false;
                int painted = 0;
                foreach (bool left in new[] { false, true })
                    foreach (Clip strip in every)
                    {
                        facingLeft = left;
                        seat = null; lying = false;
                        veiled = false; veilUntil = -1;
                        bodyCells.Clear(); drawnClip = null;
                        Play(strip);
                        int steps = strip.Count * (strip == grin ? 2 : 1) + 1;
                        for (int step = 0; step < steps && clip == strip; step++)
                        {
                            clipStart = clock.Elapsed.TotalSeconds - (step + 0.5) / strip.Fps;
                            RenderFrame();
                            veiled = false; veilUntil = -1;
                        }
                        painted += drawnLog.Count;
                        string bad = drew();
                        if (bad != null) throw new Exception("Playing " + (strip.Title ?? "dance") + (left ? " facing left" : "") + " drew her old standing strip " + bad + ".");
                        drawnLog.Clear();
                    }

                // The ways she comes back to standing, with her own timers running them at real speed.
                preferences.Motion = true;
                instant = false;
                facingLeft = false;
                Rectangle room = Screen.FromPoint(new Point(anchor.X + Width / 2, anchor.Y + Height / 2)).WorkingArea;
                Point home = new Point(room.Left + room.Width / 2 - 200, room.Bottom - 1), away = new Point(room.Left + room.Width / 2 + 200, room.Bottom - 1);
                Action<double> run = delegate(double seconds)
                {
                    double until = clock.Elapsed.TotalSeconds + seconds;
                    frames.Start();
                    while (clock.Elapsed.TotalSeconds < until) { Application.DoEvents(); System.Threading.Thread.Sleep(2); }
                };
                List<string> ways = new List<string>();
                Action<string, Action, double> way = delegate(string name, Action start, double seconds)
                {
                    drawnLog.Clear();
                    seat = null; falling = false; veiled = false; veilUntil = -1;
                    anchor = Standing(home.X, home.Y);
                    Location = anchor;
                    Play(idle);
                    start();
                    run(seconds);
                    string bad = drew();
                    if (bad != null) throw new Exception(name + " drew her old standing strip " + bad + ".");
                    if (drawnLog.Count == 0) throw new Exception(name + " drew nothing to check.");
                    ways.Add(name + " (" + drawnLog.Count + " frames)");
                };
                way("teleporting", delegate { Teleport(away); }, 2.2);
                way("a hop called off", delegate { GlitchOut(delegate { }, false); Halt(); }, 0.4);
                way("hiding and showing", delegate { ShowHidden(true); ShowHidden(false); }, 1.4);
                way("waking from a standing nap", delegate { Play(sleep); run(0.3); WakeRest(false); }, 1.4);
                way("standing up from a seat", delegate { Play(glitch); }, 1.0);
                way("her grin", delegate { Play(grin); }, 4.3);
                way("talking over her glitch", delegate { Play(glitch); run(0.2); Say("hi"); }, 0.6);
                way("a click", delegate { Animate("glitch"); run(0.3); Animate("grin"); }, 0.8);
                speech = null;
                ribbons.Stop();
                outro = null;
                if (!StandsIn(glitch, idle) || !StandsIn(grin, idle)) throw new Exception("Her clones would glitch in or grin in her old stand.");
                checks.Add("PASS no old stand: on her artist's standing set her strips her old standing size are " + string.Join(", ", sorted.ToArray()) + "; playing all " + every.Length + " clips through every cell both ways round drew " + painted + " frames and none from her old standing strips, and neither did " + string.Join(", ", ways.ToArray()) + "; her clones glitch in and grin in her new stand too");

                // Legacy stand keeps every one of them as it was.
                preferences.Motion = false;
                facingLeft = false;
                ToggleLegacyStand();
                foreach (Clip strip in stoodIn)
                {
                    if (StandsIn(strip)) throw new Exception("Legacy stand still stood in for " + strip.Title + ".");
                    bodyCells.Clear(); drawnClip = null;
                    Play(strip);
                    clipStart = clock.Elapsed.TotalSeconds - 3.5 / strip.Fps;
                    RenderFrame();
                    if (drawnClip != strip || drawnCell != 3) throw new Exception("Legacy stand didn't play " + strip.Title + " as it was: drew " + (drawnClip == null ? "nothing" : drawnClip.Title) + " " + drawnCell);
                    using (Bitmap got = new Bitmap(bodySurface.Image))
                    using (Bitmap old = Stood(strip, 3))
                    {
                        int[] a = new int[Width * Height], b = new int[Width * Height];
                        Pixels(got, new Rectangle(Point.Empty, Size), a, false);
                        Pixels(old, new Rectangle(Point.Empty, Size), b, false);
                        for (int i = 0; i < a.Length; i++)
                            for (int shift = 0; shift < 32; shift += 8)
                                if (Math.Abs(((a[i] >> shift) & 255) - ((b[i] >> shift) & 255)) > 2) throw new Exception("Legacy stand's " + strip.Title + " wasn't its own strip at pixel " + (i % Width) + "," + (i / Width) + ".");
                        if (strip == arrive) got.Save(Path.Combine(output, "legacy-arrive-3.png"), ImageFormat.Png);
                    }
                }
                ToggleLegacyStand();
                checks.Add("PASS no old stand: with Legacy stand on, " + stoodIn.Count + " clips (glitch, arrive, leave, wake, grin, and her old blinks and mouth) still play their own strips pixel for pixel");
            }
            finally
            {
                drawnLog = null;
                instant = instantWas;
                ribbons.Stop();
                outro = null;
                if (preferences.LegacyStand) ToggleLegacyStand();
                preferences.Motion = motionWas; facingLeft = facingWas; veiled = veilWas; veilUntil = veilUntilWas; leanAngle = leanWas; nextGlitch = glitchWas;
                riding = ridingWas; onPanel = panelWas; falling = fallingWas; dragging = draggingWas; lying = lyingWas; walking = walkingWas; hanging = hangingWas;
                seat = seatWas; speech = speechWas; hidden = false;
                anchor = anchorWas; Location = anchor;
                clip = clipWas; clipStart = startWas;
                bodyCells.Clear(); drawnClip = null; RenderFrame();
                if (framesWas) frames.Start(); else frames.Stop();
                if (signalsWas) signals.Start();
            }
        }
    }

    internal sealed partial class Companion
    {
        // Her teleporting out and back and standing up after a nap, filmed off the real app at real speed: her own timers run
        // her, and about 30 times a second her window's picture and her ribbons' are saved with where they sit on the screen.
        private void SmokeStandFilm(List<string> checks, string output)
        {
            bool framesWas = frames.Enabled, motionWas = preferences.Motion, facingWas = facingLeft, legacyWas = preferences.LegacyStand, instantWas = instant;
            Point anchorWas = anchor;
            Clip clipWas = clip;
            double glitchWas = nextGlitch;
            Action<Bitmap, Rectangle> paintedWas = Ribbons.Painted;
            Bitmap ribbonShot = null;
            Rectangle ribbonArea = Rectangle.Empty;
            try
            {
                preferences.Motion = true;
                instant = false;
                nextGlitch = double.MaxValue;
                if (preferences.LegacyStand) ToggleLegacyStand();
                seat = null; riding = onPanel = falling = dragging = lying = walking = hanging = false;
                Ribbons.Painted = delegate(Bitmap picture, Rectangle area)
                {
                    if (ribbonShot != null) ribbonShot.Dispose();
                    ribbonShot = new Bitmap(picture);
                    ribbonArea = area;
                };
                Rectangle room = Screen.FromPoint(new Point(anchor.X + Width / 2, anchor.Y + Height / 2)).WorkingArea;
                Point home = new Point(room.Left + room.Width / 2 - 260, room.Bottom - 1), away = new Point(room.Left + room.Width / 2 + 260, room.Bottom - 1);
                int saved = 0;
                foreach (string take in new[] { "teleport", "nap" })
                {
                    string folder = Path.Combine(output, take);
                    Directory.CreateDirectory(folder);
                    facingLeft = false;
                    anchor = Standing(home.X, home.Y);
                    Location = anchor;
                    ribbons.Stop();
                    outro = null;
                    seat = null; falling = false; hanging = false; dropAfter = false;
                    if (hidden) ShowHidden(false);
                    veiled = false; veilUntil = -1;
                    Play(take == "nap" ? sleep : idle);
                    frames.Start();
                    double began = clock.Elapsed.TotalSeconds, length = take == "nap" ? 2.6 : 4.4;
                    bool first = false, second = false;
                    using (StreamWriter times = new StreamWriter(Path.Combine(folder, "times.txt")))
                        for (int number = 0; ; number++)
                        {
                            double due = began + number / 30.0;
                            while (clock.Elapsed.TotalSeconds < due) { Application.DoEvents(); System.Threading.Thread.Sleep(1); }
                            double at = clock.Elapsed.TotalSeconds - began;
                            if (at > length) break;
                            if (take == "teleport" && !first && at >= 0.5) { first = true; Teleport(away); }
                            if (take == "teleport" && !second && at >= 2.3) { second = true; Teleport(home); }
                            if (take == "nap" && !first && at >= 0.6) { first = true; WakeRest(false); }
                            Tick();
                            string her = "-", ribbon = "-";
                            if (bodySurface != null && !hidden)
                            {
                                her = "her-" + number.ToString("000") + ".png";
                                using (Bitmap copy = new Bitmap(bodySurface.Image)) copy.Save(Path.Combine(folder, her), ImageFormat.Png);
                            }
                            if (ribbons.Visible && ribbonShot != null)
                            {
                                ribbon = "ribbons-" + number.ToString("000") + ".png";
                                ribbonShot.Save(Path.Combine(folder, ribbon), ImageFormat.Png);
                            }
                            times.WriteLine(number + " " + at.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " " + clip.Title + " " + (drawnClip == null ? "-" : drawnClip.Title) + " " + drawnCell + " " + anchor.X + " " + anchor.Y + " " + her + " " + ribbonArea.X + " " + ribbonArea.Y + " " + ribbon + " " + (veiled || clock.Elapsed.TotalSeconds < veilUntil ? "veiled" : "shown") + " " + (outro != null ? "outro" : "-") + " " + (frames.Enabled ? "ticking" : "stopped") + " " + (hidden ? "hidden" : "-") + " " + (clock.Elapsed.TotalSeconds - clipStart).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                            saved++;
                        }
                }
                checks.Add("PASS stand film: " + saved + " frames of her teleporting out and back and waking from a standing nap, at real speed, in " + output);
            }
            finally
            {
                Ribbons.Painted = paintedWas;
                if (ribbonShot != null) ribbonShot.Dispose();
                ribbons.Stop();
                outro = null;
                if (preferences.LegacyStand != legacyWas) ToggleLegacyStand();
                preferences.Motion = motionWas; facingLeft = facingWas; nextGlitch = glitchWas; instant = instantWas;
                seat = null; falling = false; hidden = false;
                anchor = anchorWas; Location = anchor; veiled = false; veilUntil = -1;
                Play(clipWas);
                bodyCells.Clear(); drawnClip = null; RenderFrame();
                if (!framesWas) frames.Stop();
            }
        }
    }
}
