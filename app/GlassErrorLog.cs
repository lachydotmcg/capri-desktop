using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace CapriDesktop
{
    // Her recent errors in full, for Settings > Help's SHOW ALL: the last entries of errors.txt (Brain.Log) newest first,
    // scrubbed of keys, emails and their user name, with COPY and SAVE AS FILE for a Discord helper.
    // GlassSettings.RunHelpAction("errors") > GlassSheet.Open > GlassErrorLogSheet.Opened > GlassErrorLog.Read > Scrub.
    internal sealed class GlassErrorEntry
    {
        internal string Time, Source, Took, Message;
    }

    internal static class GlassErrorLog
    {
        internal const int Shown = 300;
        internal const string None = "No errors logged";
        internal static readonly string[] LeftOut = { "KEYS", "EMAILS", "YOUR NAME", "YOUR FOLDER" };
        private static readonly Regex Stamp = new Regex(@"^\d{4}-\d{2}-\d{2} \d{2}\D\d{2}\D\d{2}");
        // Windows names that are ordinary words too, so scrubbing them would wreck the messages around them.
        private static readonly HashSet<string> CommonNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "user", "users", "admin", "administrator", "owner", "guest", "default", "public", "home", "test", "capri", "windows" };

        // The newest entries of a log, newest first, up to Shown; total is how many the log holds. A line that doesn't
        // start with a time belongs to the entry above it.
        internal static List<GlassErrorEntry> Read(string path, string userName, out int total)
        {
            string[] lines = new string[0];
            try { if (!string.IsNullOrEmpty(path) && File.Exists(path)) lock (typeof(Brain)) lines = File.ReadAllLines(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return Parse(lines, userName, out total);
        }

        internal static List<GlassErrorEntry> Parse(string[] lines, string userName, out int total)
        {
            List<GlassErrorEntry> all = new List<GlassErrorEntry>();
            foreach (string raw in Brain.Cleaned(lines))
            {
                string line = (raw ?? "").TrimEnd();
                if (line.Length == 0) continue;
                if (!Stamp.IsMatch(line))
                {
                    if (all.Count > 0) all[all.Count - 1].Message += " " + Scrub(line.Trim(), userName);
                    continue;
                }
                string[] parts = line.Split(new[] { " | " }, 4, StringSplitOptions.None);
                all.Add(new GlassErrorEntry
                {
                    Time = parts[0].Trim(),
                    Source = parts.Length > 1 ? Scrub(parts[1].Trim(), userName) : "",
                    Took = parts.Length > 3 && parts[2].Trim() != "-" ? parts[2].Trim() : "",
                    Message = Scrub(parts.Length > 3 ? parts[3].Trim() : parts.Length > 2 ? parts[2].Trim() : "", userName),
                });
            }
            total = all.Count;
            List<GlassErrorEntry> newest = new List<GlassErrorEntry>();
            for (int i = all.Count - 1; i >= 0 && newest.Count < Shown; i--) newest.Add(all[i]);
            return newest;
        }

        // Keys and tokens as the helper copy hides them, emails, and their Windows name: a user folder keeps its shape as
        // C:\Users\<you> so a helper can still read the path.
        internal static string Scrub(string text, string userName)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = Regex.Replace(text, @"(?i)\b(?:sk-[a-z0-9_-]{8,}|AIza[0-9A-Za-z_-]{10,}|nvapi-[0-9A-Za-z_-]{8,}|gsk_[0-9A-Za-z_-]{8,}|xai-[0-9A-Za-z_-]{8,}|gh[pousr]_[0-9A-Za-z]{16,})\b", "[key]");
            s = Regex.Replace(s, @"(?i)Bearer\s+\S+", "Bearer [key]");
            s = Regex.Replace(s, @"(?i)\b(key|token|secret|password)=[^&\s]+", "$1=[key]");
            s = Regex.Replace(s, @"(?i)([A-Z]:[\\/]+Users[\\/]+)(?:[^\\/\r\n|""']+(?=[\\/])|[^\\/\s|""']+)", "$1<you>");
            s = Regex.Replace(s, @"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", "<email>");
            if (!string.IsNullOrEmpty(userName) && userName.Length >= 4 && !CommonNames.Contains(userName))
                s = Regex.Replace(s, @"(?i)(?<![A-Za-z0-9_])" + Regex.Escape(userName) + @"(?![A-Za-z0-9_])", "<you>");
            return s.Replace('\r', ' ').Replace('\n', ' ');
        }

        internal static string Header(int total, int shown)
        {
            string count = total == 0 ? "no errors logged" : shown < total ? "the newest " + shown + " of " + total + " entries, newest first" : total + (total == 1 ? " entry" : " entries") + ", newest first";
            return "Capri " + News.Version + " | Windows " + Environment.OSVersion.Version + " | " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " | " + count;
        }

        internal static string PlainText(List<GlassErrorEntry> entries, int total)
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine(Header(total, entries.Count));
            text.AppendLine("Left out: keys, emails, your name and your user folder's name");
            if (entries.Count == 0) text.AppendLine(None + ".");
            foreach (GlassErrorEntry entry in entries)
                text.AppendLine(entry.Time + " | " + entry.Source + (entry.Took.Length > 0 ? " | " + entry.Took : "") + " | " + entry.Message);
            return text.ToString();
        }

        internal static List<GlassErrorEntry> Sample()
        {
            string[] lines =
            {
                "2026-12-13 20:41:02 | startup | 3912 ms | First frame on screen.",
                "2026-12-13 20:41:09 | vb-cable | - | Needs VB-CABLE (free). Output pick automatic; No active cable matched automatic.",
                "2026-12-13 20:55:47 | ears | - | Mic test: peak RMS -54.2 dBFS. Your mic is very quiet. Raise its input volume in Windows sound settings.",
                "2026-12-13 21:02:13 | ears | - | Windows default mic changed from Headset Microphone (Arctis Nova 7) to Microphone Array (Realtek(R) Audio); reopening Windows speech.",
                "2026-12-13 21:02:14 | mic mix | - | Her mic mix lost CABLE Input (VB-Audio Virtual Cable): 0x88890004 AUDCLNT_E_DEVICE_INVALIDATED. Reopening at 48000 Hz with room for 2400 frames.",
                "2026-12-13 21:04:30 | api.openai.com/v1/chat/completions | 30012 ms | The request timed out after 30 s while streaming her reply; the 412 tokens that arrived were kept and the rest was asked for again once.",
                "2026-12-13 21:05:58 | mainframe | - | The glass Mainframe drew 3 frames late in a row (41, 38 and 44 ms) while a game held the GPU; she dropped to 60 FPS until it settled.",
                "2026-12-13 21:07:11 | free voice | 2210 ms | Free voice couldn't start its speaker on Speakers (Realtek(R) Audio): 0x8889000A AUDCLNT_E_DEVICE_IN_USE. She read the line with Windows' voice instead and will try her own voice again on the next line.",
            };
            int total;
            return Parse(lines, null, out total);
        }
    }

    internal sealed class GlassErrorLogSheet : GlassSheetBody
    {
        private const float ListTop = 38, ListHeight = 384, Gap = 10;
        private static readonly GlassFont timeFont = new GlassFont(GlassFace.Mono, 400, 11.5f, 0, 15, false);
        private static readonly GlassFont sourceFont = new GlassFont(GlassFace.Rajdhani, 700, 11, .14f, 15, true);
        private static readonly GlassFont messageFont = new GlassFont(GlassFace.Mono, 400, 12, 0, 16.5f, false);
        private static readonly GlassFont chipFont = new GlassFont(GlassFace.Rajdhani, 700, 10.5f, .14f, 11, true);
        private List<GlassErrorEntry> entries = new List<GlassErrorEntry>();
        private int total;
        private float[] heights;
        private float measuredFor = -1;
        private bool copied;
        private double flashAt = -10000;

        internal override string Name { get { return "errors"; } }
        internal override bool Wide { get { return false; } }
        internal override float SheetWidth { get { return 720; } }
        internal override float SheetHeight { get { return 600; } }
        internal override string Spine { get { return "ERROR LOG"; } }
        internal override string Crumb { get { return "SETTINGS › HELP"; } }
        internal override string Title { get { return "HER RECENT ERRORS"; } }

        internal int Count { get { return entries.Count; } }
        internal int Total { get { return total; } }
        internal bool Empty { get { return entries.Count == 0; } }
        internal float Scrolled { get; private set; }
        internal float ScrollMost { get; private set; }
        internal GlassErrorEntry this[int index] { get { return entries[index]; } }

        internal override void Demo() { Use(GlassErrorLog.Sample(), -1); }

        internal override void Opened()
        {
            int all;
            List<GlassErrorEntry> read = GlassErrorLog.Read(Brain.LogPath, Environment.UserName, out all);
            Use(read, all);
            copied = false;
        }

        internal void Use(List<GlassErrorEntry> read, int all)
        {
            entries = read ?? new List<GlassErrorEntry>();
            total = all < 0 ? entries.Count : all;
            heights = null;
            measuredFor = -1;
            Redraw();
        }

        internal string CopyText() { return GlassErrorLog.PlainText(entries, total); }

        internal override bool Moving(double now) { return now - flashAt < 350; }

        private void CopyNow(GlassUi ui, double now)
        {
            try { Clipboard.SetText(CopyText()); }
            catch (Exception) { }
            copied = true;
            flashAt = now;
            ui.Cue("saved");
            Redraw();
        }

        private void SaveFile()
        {
            if (!Live) return;
            using (SaveFileDialog dialog = new SaveFileDialog { Filter = "Text file (*.txt)|*.txt", FileName = "capri-recent-errors.txt" })
            {
                if (dialog.ShowDialog() != DialogResult.OK) return;
                try { File.WriteAllText(dialog.FileName, CopyText(), Encoding.UTF8); copied = true; Redraw(); }
                catch (Exception) { }
            }
        }

        private float TextWidth(float width) { return width - 32; }

        private void Measure(GlassCanvas g, float width)
        {
            if (heights != null && measuredFor == width) return;
            heights = new float[entries.Count];
            for (int i = 0; i < entries.Count; i++)
                heights[i] = 8 + 16 + Math.Max(messageFont.Line, g.Measure(entries[i].Message, messageFont, TextWidth(width), 0).Height) + Gap;
            measuredFor = width;
        }

        internal override void Draw(GlassUi ui, double now)
        {
            GlassCanvas g = ui.G;
            float w = SheetWidth - 80;
            ui.BeginRise("sheet.in", 0, 1, 18);
            GlassSheetKit.Band(g, 0, w, "NEWEST FIRST", Empty ? null : entries.Count.ToString(CultureInfo.InvariantCulture));
            string note = Empty ? "errors.txt" : entries.Count < total ? "the newest " + entries.Count + " of " + total : "all " + total + " in errors.txt";
            GlassSheetKit.Right(g, note, GlassSheetKit.Note, GlassSheetKit.Dim, w, 8);
            RectangleF list = GlassSheetKit.R(0, ListTop, w, ListHeight);
            ui.MiniCard(list);
            if (Empty) GlassSheetKit.Centre(g, GlassErrorLog.None.ToUpperInvariant(), GlassSheetKit.Stat, GlassSheetKit.Dim, list);
            else DrawList(ui, list, now);
            double age = now - flashAt;
            if (age >= 0 && age < 300 && GlassMotion.Effective == GlassMotionMode.Full)
            {
                float a = age < 45 ? (float)(age / 45) * .28f : (float)(1 - (age - 45) / 255) * .28f;
                g.Fill(GlassPath.CutTopLeft(list, 10), Color.FromArgb((int)(255 * Math.Max(0, a)), GlassSheetKit.Cyan));
            }
            ui.EndRise();

            float chipY = list.Bottom + 12;
            ui.BeginRise("sheet.in", 1, 1, 18);
            GlassSheetKit.Left(g, "LEFT OUT", GlassSheetKit.Label, GlassSheetKit.Lbl, 0, chipY + 4.5f);
            float cx = GlassSheetKit.Width(g, "LEFT OUT", GlassSheetKit.Label) + 10;
            foreach (string chip in GlassErrorLog.LeftOut)
            {
                float cw = GlassSheetKit.Width(g, chip, chipFont) + 14;
                RectangleF chipBox = GlassSheetKit.R(cx, chipY, cw, 20);
                g.Inset(chipBox, Color.FromArgb(140, 255, 95, 88), 1);
                GlassSheetKit.Centre(g, chip, chipFont, GlassSheetKit.Ink, chipBox);
                cx += cw + 6;
            }
            string status = "STATUS FOR DISCORD HELPERS";
            float statusW = GlassSheetKit.KeyWidth(g, status);
            if (GlassSheetKit.Key(ui, "sheet.errors.status", GlassSheetKit.R(w - statusW, chipY - 2, statusW, 24), status) && Window != null) Window.OpenSheet("helpers");
            ui.EndRise();

            float footY = 478;
            ui.BeginRise("sheet.in", 2, 1, 18);
            string stat = copied ? "COPIED · PASTE IT TO A HELPER" : Empty ? "NOTHING TO COPY YET" : "READY";
            GlassSheetKit.Left(g, stat, GlassSheetKit.Stat, copied ? GlassSheetKit.Cyan : GlassSheetKit.Dim, 0, footY + 11);
            float copyW = 92;
            float saveW = GlassSheetKit.KeyWidth(g, "SAVE AS FILE");
            if (GlassSheetKit.Key(ui, "sheet.errors.save", GlassSheetKit.R(w - copyW - 8 - saveW, footY + 5, saveW, 24), "SAVE AS FILE")) SaveFile();
            RectangleF copyBox = GlassSheetKit.R(w - copyW, footY, copyW, 34);
            if (ui.Button("sheet.errors.copy", copyBox, "COPY", GlassButton.CtaSmall, null, copied && age < 600)) CopyNow(ui, now);
            GlassIcons.Plain(g, "copy", GlassSheetKit.R(copyBox.Right - 25, copyBox.Y + 9.5f, 15, 15), Color.FromArgb(6, 18, 26));
            ui.EndRise();
        }

        private void DrawList(GlassUi ui, RectangleF list, double now)
        {
            GlassCanvas g = ui.G;
            RectangleF inner = GlassSheetKit.R(list.X + 4, list.Y + 4, list.Width - 8, list.Height - 8);
            Measure(g, inner.Width);
            float content = 0;
            foreach (float height in heights) content += height;
            ScrollMost = Math.Max(0, content - inner.Height);
            Keys key = ui.KeyDown & Keys.KeyCode;
            float step = key == Keys.Down ? 48 : key == Keys.Up ? -48 : key == Keys.PageDown ? inner.Height - 32 : key == Keys.PageUp ? 32 - inner.Height : 0;
            if (step != 0) ui.ScrollTo("sheet.errors.list", Math.Min(ScrollMost, ui.ScrollTarget("sheet.errors.list") + step));
            else if (key == Keys.Home) ui.ScrollTo("sheet.errors.list", 0);
            else if (key == Keys.End) ui.ScrollTo("sheet.errors.list", ScrollMost);
            Scrolled = ui.BeginScroll("sheet.errors.list", inner, content);
            float y = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                float height = heights[i];
                if (y + height >= Scrolled && y <= Scrolled + inner.Height)
                {
                    GlassErrorEntry entry = entries[i];
                    float tx = 12;
                    GlassSheetKit.Left(g, entry.Time, timeFont, GlassSheetKit.Dim, tx, y + 8);
                    tx += GlassSheetKit.Width(g, entry.Time, timeFont) + 10;
                    string source = entry.Source.ToUpperInvariant();
                    g.Text(source, sourceFont, GlassSheetKit.Cyan, GlassSheetKit.R(tx, y + 8, inner.Width - tx - 90, 15), GlassAlign.Left, 1, true);
                    if (entry.Took.Length > 0) GlassSheetKit.Right(g, entry.Took, timeFont, GlassSheetKit.Dim, inner.Width - 16, y + 8);
                    g.Text(entry.Message, messageFont, GlassSheetKit.Ink, GlassSheetKit.R(12, y + 8 + 16, TextWidth(inner.Width), height - 24 - Gap + 2), GlassAlign.Left, 0, false);
                    if (i < entries.Count - 1) g.Fill(GlassSheetKit.R(12, y + height - 1, inner.Width - 24, 1), Color.FromArgb(41, 255, 95, 88));
                }
                y += height;
            }
            ui.EndScroll();
        }

        // Show all, the log and its copy over a seeded errors.txt: newest first, full messages, scrolling, scrubbing and the
        // empty state; Capri.RunSmokeSections > SmokeErrorLog.
        internal static void Smoke(List<string> checks, string output)
        {
            Directory.CreateDirectory(output);
            string user = "QuinnTestUser";
            string longTail = new string('x', 40) + " then the end of a long message that must survive whole " + new string('y', 400) + " LAST-WORDS";
            List<string> lines = new List<string>();
            DateTime start = new DateTime(2026, 12, 13, 9, 0, 0);
            for (int i = 0; i < 350; i++)
                lines.Add(start.AddSeconds(i * 7).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " | " + (i % 3 == 0 ? "ears" : i % 3 == 1 ? "free voice" : "mainframe") + " | " + (i % 2 == 0 ? "-" : (i * 3) + " ms") + " | Entry " + i + " went wrong while she worked.");
            lines.Add(start.AddSeconds(350 * 7).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " | free voice | 2210 ms | Key sk-ant-api03-FAKEFAKEFAKE1234567890 failed loading C:\\Users\\" + user + "\\AppData\\Local\\Capri\\voice.onnx for " + user + " (quinn@example.com) " + longTail);
            lines.Add("   at Capri.Voice.Start() in a stack line with no time");
            string seeded = Path.Combine(output, "errors.txt");
            File.WriteAllLines(seeded, lines.ToArray());

            int total;
            List<GlassErrorEntry> read = GlassErrorLog.Read(seeded, user, out total);
            if (total != 351 || read.Count != GlassErrorLog.Shown) throw new Exception("The log read " + read.Count + " of " + total + " entries.");
            if (!read[0].Message.Contains("LAST-WORDS") || !read[0].Message.EndsWith("stack line with no time", StringComparison.Ordinal) || read[1].Message != "Entry 349 went wrong while she worked." || read[read.Count - 1].Message != "Entry 51 went wrong while she worked.")
                throw new Exception("The log isn't newest first, or lost a line: " + read[0].Message.Substring(0, Math.Min(40, read[0].Message.Length)) + " / " + read[1].Message);
            if (read[0].Source != "free voice" || read[0].Took != "2210 ms" || read[2].Took != "" || read[1].Time != start.AddSeconds(349 * 7).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
                throw new Exception("An entry's time, source or timing came out wrong: " + read[0].Source + " " + read[0].Took + " " + read[1].Time);
            checks.Add("PASS error log: 351 entries in errors.txt list as the newest 300, newest first, with time, source and timing, and a following line joins its entry");

            GlassErrorLogSheet sheet = new GlassErrorLogSheet();
            sheet.Use(read, total);
            string copy = sheet.CopyText();
            string[] copied = copy.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
            if (!copied[0].StartsWith("Capri " + News.Version + " | Windows ", StringComparison.Ordinal) || !copied[0].Contains("the newest 300 of 351")) throw new Exception("The copy's header was " + copied[0]);
            if (!copy.Contains(longTail) || copy.Contains("\u2026")) throw new Exception("The copy cut a message short.");
            if (copy.Contains("FAKEFAKE") || copy.Contains(user) || copy.Contains("example.com") || !copy.Contains("C:\\Users\\<you>\\AppData\\Local\\Capri\\voice.onnx"))
                throw new Exception("The copy kept a key, their name or their folder: " + copied[2].Substring(0, Math.Min(200, copied[2].Length)));
            if (copied.Length < 302) throw new Exception("The copy held " + copied.Length + " lines, not every entry shown.");
            string profile = GlassErrorLog.Scrub("Profile C:\\Users\\Max has no Documents folder; max_tokens 512; Capri-Setup-1.0.3.exe; user Admin", "Max");
            if (profile != "Profile C:\\Users\\<you> has no Documents folder; max_tokens 512; Capri-Setup-1.0.3.exe; user Admin" || GlassErrorLog.Scrub("admin rights needed", "Admin") != "admin rights needed")
                throw new Exception("Scrubbing went too far: " + profile);
            checks.Add("PASS error log: COPY and SAVE AS FILE hold every entry shown in full under a Capri, Windows and date line, with keys, emails, their name and their user folder scrubbed");

            GlassSheetView view = new GlassSheetView(sheet);
            GlassSheetCount canvas = new GlassSheetCount();
            view.Mouse = new PointF(54 + 300, 70 + ListTop + 150);
            view.Draw(canvas, 0);
            if (sheet.ScrollMost <= 0) throw new Exception("300 entries didn't make the log scroll.");
            view.Wheel = -3;
            view.Draw(canvas, 100);
            view.Draw(canvas, 1500);
            float wheeled = sheet.Scrolled;
            view.Key(Keys.End);
            view.Draw(canvas, 1600);
            view.Draw(canvas, 3000);
            float ended = sheet.Scrolled;
            view.Key(Keys.Home);
            view.Draw(canvas, 3100);
            view.Draw(canvas, 4500);
            if (wheeled < 100 || Math.Abs(ended - sheet.ScrollMost) > 1 || sheet.Scrolled > 1) throw new Exception("The log scrolled to " + wheeled + " by wheel, " + ended + " of " + sheet.ScrollMost + " by End and " + sheet.Scrolled + " by Home.");
            checks.Add("PASS error log: the list scrolls by wheel, End and Home");

            List<GlassErrorEntry> nothing = GlassErrorLog.Read(Path.Combine(output, "missing-errors.txt"), user, out total);
            GlassErrorLogSheet empty = new GlassErrorLogSheet();
            empty.Use(nothing, total);
            new GlassSheetView(empty).Draw(new GlassSheetCount(), 0);
            if (!empty.Empty || total != 0 || !empty.CopyText().Contains(GlassErrorLog.None)) throw new Exception("An empty log didn't say " + GlassErrorLog.None + ".");
            checks.Add("PASS error log: with no errors.txt it says " + GlassErrorLog.None);

            if (GlassSettings.HelpSheet("errors") != "errors" || !(GlassSheetView.Make("errors") is GlassErrorLogSheet)) throw new Exception("SHOW ALL doesn't open the error log.");
            GlassSheetBody status = GlassSheetView.Make("helpers");
            if (!(status is GlassHelpersSheet) || status.Title != "STATUS FOR DISCORD HELPERS") throw new Exception("The status sheet is called " + (status == null ? "nothing" : status.Title) + ".");
            status.Demo();
            if (((GlassHelpersSheet)status).CopyText().Split('\n').Length != 10) throw new Exception("The status copy isn't 10 lines.");
            checks.Add("PASS error log: SHOW ALL opens the error log, and STATUS FOR DISCORD HELPERS still opens and copies its 10 lines");
        }
    }
}
