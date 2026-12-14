using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed class ErrandNote : Window
    {
        private static readonly Color Paper = Color.FromRgb(255, 250, 252), PaperHead = Color.FromRgb(255, 233, 240), Ink = Color.FromRgb(42, 20, 32), SoftInk = Color.FromRgb(160, 132, 143), Hot = Color.FromRgb(192, 23, 79), HotOver = Color.FromRgb(215, 40, 100);
        private const int MaxLines = 4;
        private const int HeadingLetters = 34;
        internal const int ShowSeconds = 75;
        private static readonly Typeface Regular = new Typeface(FontFamily.Default), Bold = new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold);

        internal Action OpenNote;
        internal Action Watch;

        private readonly string heading;
        private readonly string[] lines;
        private readonly bool canOpen, canWatch;
        private readonly Rect headBox, closeBox, openBox, watchBox, bodyBox;
        private readonly double wide, tall;
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(ShowSeconds) };
        private readonly NoteFace face;
        private int hover;

        internal ErrandNote(string task, string answer, bool canOpen, bool canWatch)
        {
            this.canOpen = canOpen;
            this.canWatch = canWatch;
            string what = Trim(task, HeadingLetters);
            heading = what.Length == 0 ? "All done" : "Done: " + what;
            wide = 320;
            double pad = 14, headTall = 34;
            headBox = new Rect(0, 0, wide, headTall);
            closeBox = new Rect(wide - 30, 6, 22, 22);
            double textWide = wide - pad * 2;
            lines = Wrap(Excerpt(answer), textWide, MaxLines);
            double lineTall = Text("Ag", Regular, 13, Ink).Height + 2;
            bodyBox = new Rect(pad, headTall + 10, textWide, lineTall * Math.Max(1, lines.Length));
            double y = bodyBox.Bottom + 10, buttonTall = 28, x = pad;
            if (canOpen) { double w = ButtonWide("Open note"); openBox = new Rect(x, y, w, buttonTall); x += w + 8; }
            if (canWatch) { double w = ButtonWide("Keep an eye on it"); watchBox = new Rect(x, y, w, buttonTall); }
            double bottom = canOpen || canWatch ? y + buttonTall : bodyBox.Bottom;
            tall = bottom + 14;
            Title = "Capri's note";
            SystemDecorations = SystemDecorations.None;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            Topmost = true;
            ShowActivated = false;
            ShowInTaskbar = false;
            CanResize = false;
            Width = wide;
            Height = tall;
            face = new NoteFace(this);
            Content = face;
            face.PointerMoved += delegate(object sender, PointerEventArgs e) { int now = At(e.GetPosition(face)); face.Cursor = new Cursor(now != 0 || canOpen ? StandardCursorType.Hand : StandardCursorType.Arrow); if (now != hover) { hover = now; face.InvalidateVisual(); } };
            face.PointerExited += delegate { if (hover != 0) { hover = 0; face.InvalidateVisual(); } };
            face.PointerReleased += delegate(object sender, PointerReleasedEventArgs e) { if (e.InitialPressMouseButton == MouseButton.Left) Program.Guard(delegate { Click(At(e.GetPosition(face))); }); };
            timer.Tick += delegate { timer.Stop(); Close(); };
            Closed += delegate { timer.Stop(); };
        }

        internal string Heading { get { return heading; } }
        internal string[] Lines { get { return lines; } }
        internal Rect CloseBox { get { return closeBox; } }
        internal Rect OpenBox { get { return openBox; } }
        internal Rect WatchBox { get { return watchBox; } }
        internal bool HasOpen { get { return canOpen; } }
        internal bool HasWatch { get { return canWatch; } }
        internal Size Card { get { return new Size(wide, tall); } }

        private static FormattedText Text(string text, Typeface type, double size, Color ink) { return new FormattedText(text ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, type, size, new SolidColorBrush(ink)); }

        private static double ButtonWide(string text) { return Text(text, Bold, 12, Hot).Width + 24; }

        internal static string Trim(string text, int letters)
        {
            string flat = Regex.Replace(text ?? "", @"\s+", " ").Trim();
            if (flat.Length <= letters) return flat;
            return flat.Substring(0, Math.Max(1, letters - 1)).TrimEnd() + "…";
        }

        internal static string Excerpt(string answer)
        {
            string text = Regex.Replace(answer ?? "", @"[`*_#>|]+", "");
            return Regex.Replace(text, @"\s+", " ").Trim();
        }

        internal static string First(string answer)
        {
            string text = Excerpt(answer);
            Match end = Regex.Match(text, @"^.{6,}?[.!?](?=\s|$)");
            string sentence = end.Success ? end.Value : text;
            return sentence.Length > 220 ? sentence.Substring(0, 219).TrimEnd() + "…" : sentence;
        }

        private static double Measure(string text) { return Text(text, Regular, 13, Ink).Width; }

        private static string[] Wrap(string text, double wide, int most)
        {
            List<string> rows = new List<string>();
            if (text.Length == 0) return new string[0];
            string[] words = text.Split(' ');
            string row = "";
            bool cut = false;
            for (int i = 0; i < words.Length && !cut; i++)
            {
                string word = words[i];
                while (word.Length > 0 && !cut)
                {
                    string tryRow = row.Length == 0 ? word : row + " " + word;
                    if (Measure(tryRow) <= wide) { row = tryRow; word = ""; break; }
                    if (row.Length > 0)
                    {
                        rows.Add(row);
                        row = "";
                        if (rows.Count == most) cut = true;
                        continue;
                    }
                    int fit = word.Length;
                    while (fit > 1 && Measure(word.Substring(0, fit)) > wide) fit--;
                    rows.Add(word.Substring(0, fit));
                    word = word.Substring(fit);
                    if (rows.Count == most) cut = true;
                }
            }
            if (!cut && row.Length > 0) rows.Add(row);
            if (rows.Count > most) { rows.RemoveRange(most, rows.Count - most); cut = true; }
            if (cut && rows.Count > 0)
            {
                string last = rows[rows.Count - 1];
                while (last.Length > 1 && Measure(last + "…") > wide) last = last.Substring(0, last.Length - 1).TrimEnd();
                rows[rows.Count - 1] = last + "…";
            }
            return rows.ToArray();
        }

        internal static PixelPoint Spot(PixelSize size, PixelRect body, PixelRect area, bool right, int gap)
        {
            int x = right ? body.Right + gap : body.X - size.Width - gap;
            if (x < area.X || x + size.Width > area.Right)
            {
                int other = right ? body.X - size.Width - gap : body.Right + gap;
                if (other >= area.X && other + size.Width <= area.Right) x = other;
            }
            int y = body.Y + body.Height / 4;
            x = Math.Max(area.X, Math.Min(x, area.Right - size.Width));
            y = Math.Max(area.Y, Math.Min(y, area.Bottom - size.Height));
            return new PixelPoint(x, y);
        }

        internal void Follow(PixelRect body, PixelRect area, bool right, double scaling)
        {
            PixelPoint spot = Spot(new PixelSize((int)Math.Ceiling(wide * scaling), (int)Math.Ceiling(tall * scaling)), body, area, right, (int)Math.Round(10 * scaling));
            if (Position != spot) Position = spot;
        }

        internal void Arrive(PixelRect body, PixelRect area, bool right, double scaling)
        {
            Follow(body, area, right, scaling);
            if (!IsVisible) Show();
            Follow(body, area, right, scaling);
            timer.Stop();
            timer.Start();
        }

        private int At(Point point)
        {
            if (closeBox.Contains(point)) return 3;
            if (canOpen && openBox.Contains(point)) return 1;
            if (canWatch && watchBox.Contains(point)) return 2;
            return 0;
        }

        internal void Click(int what)
        {
            if (what == 3) { Close(); return; }
            if (what == 2) { Action go = Watch; Close(); if (go != null) go(); return; }
            if (what == 1 || (what == 0 && canOpen)) { Action go = OpenNote; Close(); if (go != null) go(); }
        }

        internal void ClickOpen() { Click(canOpen ? 1 : -1); }

        internal void ClickWatch() { Click(canWatch ? 2 : -1); }

        private static Geometry Round(Rect box, double radius)
        {
            double r = Math.Max(1, Math.Min(radius, Math.Min(box.Width, box.Height) / 2));
            return new RectangleGeometry(box, r, r);
        }

        private sealed class NoteFace : Control
        {
            private readonly ErrandNote note;
            internal NoteFace(ErrandNote note) { this.note = note; }

            public override void Render(DrawingContext g)
            {
                Rect all = new Rect(0, 0, note.wide, note.tall);
                using (g.PushGeometryClip(Round(all, 14)))
                {
                    g.DrawRectangle(new SolidColorBrush(Paper), null, all);
                    g.DrawRectangle(new SolidColorBrush(PaperHead), null, note.headBox);
                    g.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(70, Hot.R, Hot.G, Hot.B)), 1), new Point(0, note.headBox.Bottom), new Point(note.wide, note.headBox.Bottom));
                    FormattedText title = Text(note.heading, Bold, 13, Hot);
                    title.MaxTextWidth = Math.Max(1, note.closeBox.Left - 14);
                    title.MaxLineCount = 1;
                    title.Trimming = TextTrimming.CharacterEllipsis;
                    g.DrawText(title, new Point(14, (note.headBox.Height - title.Height) / 2));
                    FormattedText cross = Text("×", Bold, 13, note.hover == 3 ? Hot : SoftInk);
                    g.DrawText(cross, new Point(note.closeBox.Center.X - cross.Width / 2, note.closeBox.Center.Y - cross.Height / 2));
                    double lineTall = note.lines.Length > 0 ? note.bodyBox.Height / note.lines.Length : 0;
                    for (int i = 0; i < note.lines.Length; i++)
                    {
                        FormattedText line = Text(note.lines[i], Regular, 13, Ink);
                        g.DrawText(line, new Point(note.bodyBox.Left, note.bodyBox.Top + i * lineTall + (lineTall - line.Height) / 2));
                    }
                    if (note.canOpen) Button(g, note.openBox, "Open note", true, note.hover == 1);
                    if (note.canWatch) Button(g, note.watchBox, "Keep an eye on it", false, note.hover == 2);
                }
                g.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(150, Hot.R, Hot.G, Hot.B)), 1), Round(all.Deflate(0.5), 14));
            }

            private static void Button(DrawingContext g, Rect box, string text, bool solid, bool over)
            {
                Geometry pill = Round(box, box.Height / 2);
                if (solid) g.DrawGeometry(new SolidColorBrush(over ? HotOver : Hot), null, pill);
                else g.DrawGeometry(over ? new SolidColorBrush(PaperHead) : null, new Pen(new SolidColorBrush(Hot), 1), pill);
                FormattedText words = Text(text, Bold, 12, solid ? Colors.White : Hot);
                g.DrawText(words, new Point(box.Center.X - words.Width / 2, box.Center.Y - words.Height / 2));
            }
        }
    }
}
