using System;
using System.Collections.Generic;
using System.Globalization;

namespace CapriDesktop
{
    internal static class LookShared
    {
        internal const string Closing = "，。、！？：；）」』】〕〉》｝’”…,.!?:;)";

        internal static int Cells(char c)
        {
            if (c == 0x0E31 || (c >= 0x0E34 && c <= 0x0E3A) || (c >= 0x0E47 && c <= 0x0E4E)) return 0;
            return (c >= 0x1100 && c <= 0x115F) || (c >= 0x2E80 && c <= 0x303E) || (c >= 0x3041 && c <= 0x33FF) || (c >= 0x3400 && c <= 0x4DBF) || (c >= 0x4E00 && c <= 0x9FFF)
                || (c >= 0xA000 && c <= 0xA4CF) || (c >= 0xA960 && c <= 0xA97F) || (c >= 0xAC00 && c <= 0xD7A3) || (c >= 0xF900 && c <= 0xFAFF) || (c >= 0xFE10 && c <= 0xFE19)
                || (c >= 0xFE30 && c <= 0xFE6F) || (c >= 0xFF00 && c <= 0xFF60) || (c >= 0xFFE0 && c <= 0xFFE6) ? 2 : 1;
        }

        internal static int Cells(string text, Func<string, double> span)
        {
            if (Indic(text) && span != null) return (int)Math.Ceiling(span(text) - 0.01);
            int cells = 0;
            foreach (char c in text ?? "") cells += Cells(c);
            return cells;
        }

        internal static bool Myanmar(char c)
        {
            return (c >= 0x1000 && c <= 0x109F) || (c >= 0xA9E0 && c <= 0xA9FF) || (c >= 0xAA60 && c <= 0xAA7F);
        }

        internal static bool Indic(string text)
        {
            foreach (char c in text ?? "")
                if ((c >= 0x0900 && c <= 0x0DFF) || (c >= 0x1200 && c <= 0x139F) || (c >= 0x0E80 && c <= 0x0EFF) || (c >= 0x1780 && c <= 0x17FF) || (c >= 0x19E0 && c <= 0x19FF) || Myanmar(c)
                    || (c >= 0x10A0 && c <= 0x10FF) || (c >= 0x1C90 && c <= 0x1CBF) || (c >= 0x0530 && c <= 0x058F)) return true;
            return false;
        }

        internal static bool RightToLeft(string text)
        {
            foreach (char c in text ?? "")
            {
                if ((c >= 0x0590 && c <= 0x08FF) || (c >= 0xFB1D && c <= 0xFDFF) || (c >= 0xFE70 && c <= 0xFEFE)) return true;
                if (char.IsLetter(c)) return false;
            }
            return false;
        }

        internal static string Cut(string text, int columns, Func<string, double> span)
        {
            text = text ?? "";
            if (Indic(text))
            {
                bool[] breaks = Letters(text);
                int fits = 0;
                for (int end = 1; end <= text.Length; end++)
                {
                    if (end < text.Length && !breaks[end]) continue;
                    if (Cells(text.Substring(0, end), span) > columns) break;
                    fits = end;
                }
                return text.Substring(0, fits);
            }
            int cells = 0, length = 0;
            while (length < text.Length && cells + Cells(text[length]) <= columns) cells += Cells(text[length++]);
            return text.Substring(0, length);
        }

        internal static bool Thai(string text)
        {
            foreach (char c in text ?? "") if (c >= 0x0E01 && c <= 0x0E5B) return true;
            return false;
        }

        internal static bool Unspaced(string text)
        {
            foreach (char c in text ?? "") if ((c >= 0x0E80 && c <= 0x0EFF) || (c >= 0x1780 && c <= 0x17FF) || (c >= 0x19E0 && c <= 0x19FF) || Myanmar(c)) return true;
            return Thai(text);
        }

        internal static bool Joins(char c)
        {
            return c == '्' || c == '্' || c == '੍' || c == '્' || c == '୍' || c == '்' || c == '్' || c == '್' || c == '്' || c == '្' || c == '္';
        }

        internal static bool Ends(string word, int at)
        {
            int next = at + 1 < word.Length && word[at + 1] == '့' ? at + 2 : at + 1;
            return next < word.Length && (word[next] == '်' || word[next] == '္');
        }

        internal static bool[] Letters(string word)
        {
            word = word ?? "";
            bool[] breaks = new bool[word.Length];
            if (!Thai(word))
            {
                foreach (int start in StringInfo.ParseCombiningCharacters(word))
                    if (start > 0 && !Joins(word[start - 1]) && !Ends(word, start) && (word[start - 1] < 0x0EC0 || word[start - 1] > 0x0EC4) && "ະາຳໆຯါား".IndexOf(word[start]) < 0) breaks[start] = true;
                return breaks;
            }
            for (int i = 1; i < word.Length; i++)
                breaks[i] = Cells(word[i]) > 0 && "ฯะาำๅๆ".IndexOf(word[i]) < 0 && (word[i - 1] < 0x0E40 || word[i - 1] > 0x0E44);
            return breaks;
        }

        internal static string Fill(string word, int columns, Func<string, bool[]> breaks, Func<string, double> span)
        {
            word = word ?? "";
            bool[] marks = breaks != null ? breaks(word) : Letters(word);
            int end = 0;
            for (int i = 1; i <= word.Length; i++)
            {
                if (i < word.Length && !marks[i]) continue;
                if (Cells(word.Substring(0, i), span) > columns) return word.Substring(0, end);
                end = i;
            }
            return word;
        }

        internal static string Kept(string word, string cut)
        {
            while (cut.Length > 1 && cut.Length < word.Length && Closing.IndexOf(word[cut.Length]) >= 0) cut = cut.Substring(0, cut.Length - 1);
            return cut;
        }

        internal static List<string> Wrap(string text, int columns, Func<string, bool[]> breaks, Func<string, double> span)
        {
            List<string> lines = new List<string>();
            string line = "";
            foreach (string piece in (text ?? "").Split(' '))
            {
                string word = piece;
                bool thai = Unspaced(word);
                if (word.Length > 0 && (Cells(word[0]) == 2 || thai) && line.Length > 0 && Cells(line, span) + 1 + Cells(word, span) > columns)
                {
                    string start = thai ? Fill(word, columns - Cells(line, span) - 1, breaks, span) : Kept(word, Cut(word, columns - Cells(line, span) - 1, span));
                    if (start.Length > 0) { line += " " + start; word = word.Substring(start.Length); }
                    lines.Add(line);
                    line = "";
                }
                while (Cells(word, span) > columns)
                {
                    if (line.Length > 0) { lines.Add(line); line = ""; }
                    string cut = thai ? Fill(word, columns, breaks, span) : "";
                    if (cut.Length == 0) cut = Kept(word, Cut(word, columns, span));
                    if (cut.Length == 0) cut = word.Substring(0, 1);
                    lines.Add(cut);
                    word = word.Substring(cut.Length);
                }
                if (line.Length == 0) line = word;
                else if (Cells(line, span) + 1 + Cells(word, span) <= columns) line += " " + word;
                else { lines.Add(line); line = word; }
            }
            if (line.Length > 0 || lines.Count == 0) lines.Add(line);
            return lines;
        }

        internal static int[] Takes(List<string> lines, string text, int revealed)
        {
            text = text ?? "";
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

        private static void Assert(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        internal static void Checks(List<string> checks)
        {
            Assert(Cells('a') == 1 && Cells('你') == 2 && Cells('가') == 2 && Cells('\u0E31') == 0 && Cells('\u0E48') == 0, "Cells(char) returned wrong width.");
            Assert(Cells(null, null) == 0 && Cells("", null) == 0 && Cells("hey choom", null) == 9, "Cells(string) ASCII/empty failed.");
            Assert(Cells("你好，朋友！今天过得怎么样？", null) == 28 && Cells("วันนี้อากาศดีมาก", null) == 12, "Cells(string) CJK/Thai failed.");

            Func<string, double> indicSpan = delegate(string text)
            {
                double total = 0;
                string[] parts = (text ?? "").Split(' ');
                foreach (string part in parts)
                {
                    if (!Indic(part)) { foreach (char ch in part) total += Cells(ch); continue; }
                    total += part.Length * 1.15;
                }
                return total + parts.Length - 1;
            };
            Assert(Cells("अरे", indicSpan) == 4 && Cells("hey अरे", indicSpan) == 8, "Cells(string, span) Indic measurement failed.");

            Assert(Indic("अरे") && Indic("வணக்கம்") && Indic("ഹലോ") && Indic("ሰላም") && Indic("ສະບາຍດີ") && Indic("សួស្តី") && Indic("မင်္ဂလာပါ") && Indic("გამარჯობა") && Indic("Բարև"), "Indic missed a script.");
            Assert(!Indic("hey choom") && !Indic("你好") && !Indic(null) && !Indic("") && Myanmar('မ') && !Myanmar('a'), "Indic or Myanmar false positive.");

            Assert(RightToLeft("مرحبا 2077") && RightToLeft("2077 مرحبا") && RightToLeft("שלום") && RightToLeft("2077!? שלום"), "RightToLeft missed RTL.");
            Assert(!RightToLeft("Hey مرحبا") && !RightToLeft("2077!?") && !RightToLeft("你好") && !RightToLeft(null) && !RightToLeft(""), "RightToLeft false positive.");

            Assert(Thai("hey วันนี้") && !Thai("hey choom") && !Thai("ສະບາຍດີ") && !Thai(null), "Thai detection failed.");
            Assert(Unspaced("วันนี้") && Unspaced("ສະບາຍດີ") && Unspaced("សួស្តី") && Unspaced("မင်္ဂလာပါ") && !Unspaced("hey choom") && !Unspaced(null), "Unspaced detection failed.");

            Assert(Joins('्') && Joins('្') && Joins('္') && !Joins('a'), "Joins check failed.");
            Assert(Ends("မင်္ဂလာပါ", 1) && Ends("ဖွင့်", 2) && !Ends("မင်္ဂလာပါ", 5), "Ends check failed.");

            bool[] thaiLetters = Letters("เปิดเพลง");
            Assert(thaiLetters.Length == 8 && !thaiLetters[1] && !thaiLetters[2] && thaiLetters[3] && thaiLetters[4] && !thaiLetters[5], "Letters(Thai) failed.");
            bool[] laoLetters = Letters("ມື້ນີ້ເຈົ້າເຮັດຫຍັງຢູ່");
            Assert(laoLetters[3] && laoLetters[6] && !laoLetters[7] && !laoLetters[10] && laoLetters[11] && !laoLetters[12], "Letters(Lao) failed.");
            bool[] burmeseLetters = Letters("မင်္ဂလာပါ");
            Assert(!burmeseLetters[1] && !burmeseLetters[4] && burmeseLetters[5] && !burmeseLetters[6] && burmeseLetters[7] && !burmeseLetters[8], "Letters(Burmese) failed.");
            Assert(Letters(null).Length == 0 && Letters("").Length == 0, "Letters null/empty failed.");

            Assert(Cut("你好，朋友！", 5, null) == "你好" && Cut(null, 5, null) == "" && Cut("abc", 0, null) == "", "Cut basic failed.");
            for (int n = 1; n <= 12; n++)
            {
                foreach (string joined in new[] { "ថ្ងៃនេះ", "क्षमा करो", "မင်္ဂလာပါ" })
                {
                    string start = Cut(joined, n, indicSpan);
                    Assert(!start.EndsWith("្") && !start.EndsWith("्") && !start.EndsWith("္") && start != "မ", "Cut split joined cluster: " + joined + " at " + n);
                }
            }

            Func<string, bool[]> customBreaks = delegate(string word)
            {
                bool[] marks = new bool[word.Length];
                if (word == "วันนี้อากาศดีมาก") { marks[6] = true; marks[11] = true; }
                return marks;
            };
            Assert(Fill("วันนี้อากาศดีมาก", 6, customBreaks, null) == "วันนี้", "Fill did not honor custom break delegate.");
            Assert(Fill("วันนี้", 4, null, null) == "วันนี้" && Fill("วันนี้", 2, null, null) == "วัน", "Fill null delegate fallback failed.");
            Assert(Kept("你好，啊", "你好") == "你" && Kept("你好", "你") == "你", "Kept failed.");

            Assert(string.Join("|", Wrap("CAPRI: hey choom, long day?", 12, Letters, null).ToArray()) == "CAPRI: hey|choom, long|day?", "Wrap English failed.");
            string cjk = "CAPRI: 你好，朋友！今天过得怎么样？你好，朋友！今天过得怎么样？ https://example.com/a/very/long/link/that/needs/more/than/one/line ok";
            List<string> cjkLines = Wrap(cjk, 34, Letters, null);
            int[] cjkTakes = Takes(cjkLines, cjk, cjk.Length);
            int shown = 0;
            for (int i = 0; i < cjkLines.Count; i++)
            {
                shown += cjkTakes[i];
                Assert(Cells(cjkLines[i], null) <= 34, "Wrap exceeded columns.");
                Assert(i == 0 || cjkLines[i].Length == 0 || Closing.IndexOf(cjkLines[i][0]) < 0, "Wrap started line with closing punctuation.");
            }
            Assert(shown == string.Join("", cjkLines.ToArray()).Length && string.Join("", cjkLines.ToArray()).Replace(" ", "") == cjk.Replace(" ", ""), "Wrap/Takes lost characters.");

            string thaiSentence = "CAPRI: วันนี้อากาศดีมาก";
            List<string> thaiWrapped = Wrap(thaiSentence, 14, customBreaks, null);
            Assert(string.Join("|", thaiWrapped.ToArray()) == "CAPRI: วันนี้|อากาศดีมาก", "Wrap Thai with custom break delegate failed.");

            List<string> emptyWrapped = Wrap(null, 20, Letters, null);
            Assert(emptyWrapped.Count == 1 && emptyWrapped[0] == "", "Wrap(null) failed.");

            string latinLong = "CAPRI: " + new string('a', 40);
            List<string> latinLines = Wrap(latinLong, 34, Letters, null);
            int[] latinTakes = Takes(latinLines, latinLong, latinLong.Length);
            Assert(latinLines.Count == 3 && latinTakes[0] == 6 && latinTakes[1] == 34 && latinTakes[2] == 6, "Takes space accounting failed.");
            int[] zeroTakes = Takes(latinLines, latinLong, 0);
            Assert(zeroTakes[0] == 0 && zeroTakes[1] == 0 && zeroTakes[2] == 0, "Takes(0) failed.");

            checks.Add("PASS LookShared Cells, Indic, Myanmar, RightToLeft, Cut, Thai, Unspaced, Letters, Joins, Ends, Fill, Wrap, Kept and Takes");
        }
    }
}
