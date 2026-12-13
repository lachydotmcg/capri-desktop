using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        partial void WindowPlayCheckPngOnly(ref bool blocked) { blocked = preferences.StillArt; }

        internal LiteChoices LiteNow()
        {
            return new LiteChoices(!preferences.Lite, !preferences.StillArt, !preferences.NoAi, !preferences.Silent,
                preferences.Watch, WanderLevel, !NetGate.Offline);
        }

        internal LiteChoices LiteOriginal()
        {
            return preferences.LiteBefore == null ? LiteNow() : preferences.LiteBefore.Copy();
        }

        internal bool LiteListening { get { return preferences.ListenCapri || chatting || CallModeOn; } }

        internal bool ApplyLiteChoices(LiteChoices before, LiteChoices plan)
        {
            // The existing controls (including Remote) stay authoritative while the preview is open.
            if (!before.Same(LiteNow())) return false;
            if (plan.Same(before) && (plan.Bits != 0 || !LiteListening)) return true;
            if (preferences.LiteBefore == null) preferences.LiteBefore = before.Copy();
            if (!plan.Has(LitePart.Online) && !NetGate.Offline) NetGate.Offline = true;
            if (plan.Bits == 0)
            {
                // The Voice preference only silences output. A still companion should also release
                // the microphone, and a later restore must not start a call or reopen it.
                if (preferences.ListenCapri) ToggleListenCapri();
                if (CallModeOn) ToggleCallMode();
                StopMicTest(false);
                StopChat();
            }
            if (!plan.Has(LitePart.Watch)) SetWatching(false);
            if (!plan.Has(LitePart.Voice)) SetSetting("voice", false);
            if (!plan.Has(LitePart.Brain) && !preferences.NoAi) SetNoAi(true);
            if (plan.Has(LitePart.Power) == preferences.Lite) SetLite(!plan.Has(LitePart.Power), false);
            if (plan.Has(LitePart.Online) && NetGate.Offline) NetGate.Offline = false;
            if (plan.Has(LitePart.Brain) && preferences.NoAi) SetNoAi(false);
            if (plan.Has(LitePart.Voice)) SetSetting("voice", true);
            if (WanderLevel != plan.WalkLevel) SetWanderLevel(plan.WalkLevel);
            preferences.StillArt = !plan.Has(LitePart.Art);
            SetWatching(plan.Has(LitePart.Watch));
            if (LiteNow().Same(preferences.LiteBefore)) preferences.LiteBefore = null;
            SavePreferences();
            drawnClip = null;
            UpdateAnimation();
            mainframe.Sync();
            return true;
        }
    }

    internal sealed partial class Mainframe
    {
        internal void OpenLiteChoices()
        {
            using (var sheet = new LiteSheet(this, SheetZoom(LiteSheet.Wide, LiteSheet.Tall)))
                sheet.ShowDialog(this);
        }

        private sealed class LiteSheet : ModSheet
        {
            internal const int Wide = 524, Tall = 580;
            private LiteChoices before, saved, plan;
            private readonly Key original, lite, still, apply;
            private readonly Label summary;
            private readonly LiteCheck[] lines = new LiteCheck[LiteChoices.Parts.Length];
            private bool updating;

            internal LiteSheet(Mainframe owner, float zoom) : base(owner, zoom, "Capri Lite", "CAPRI LITE", Wide, Tall)
            {
                original = Make("My setup", 24, 60, 152, 34, delegate { Preview(saved); });
                lite = Make("Lite", 186, 60, 152, 34, delegate { Preview(before.Light()); });
                still = Make("PNG only", 348, 60, 152, 34, delegate { Preview(new LiteChoices()); });
                original.AccessibleDescription = "Preview your setup from before the first change here.";
                lite.AccessibleDescription = "Pause local models and watching without turning on other features.";
                still.AccessibleDescription = "Keep a still character with AI, voice, watching and outside connections off.";
                for (int index = 0; index < lines.Length; index++)
                {
                    int position = index;
                    LiteCheck line = new LiteCheck(index, zoom);
                    line.Bounds = Box(24, 108 + index * 52, 476, 50);
                    line.CheckedChanged += delegate
                    {
                        if (updating) return;
                        plan.Set(LiteChoices.Parts[position], line.Checked);
                        RefreshPlan();
                    };
                    lines[index] = line;
                    Controls.Add(line);
                }
                summary = Words("", 24, 480, 476, 43, Font, White);
                Make("Cancel", 230, 526, 118, 34, delegate { Close(); });
                apply = Make("Apply", 358, 526, 142, 34, delegate { SavePlan(); });
                apply.Accent = Cyan;
                apply.Loud = true;
                Frame.Fit(this);
                Reload();
                Shown += delegate { original.Focus(); };
            }

            private void Reload()
            {
                before = Frame.capri.LiteNow();
                saved = Frame.capri.LiteOriginal();
                Preview(before);
            }

            internal void Preview(LiteChoices choice)
            {
                plan = choice.Copy();
                RefreshPlan();
            }

            private void RefreshPlan()
            {
                updating = true;
                try
                {
                    for (int i = 0; i < lines.Length; i++) lines[i].Checked = plan.Has(LiteChoices.Parts[i]);
                    original.Pick(plan.Same(saved));
                    lite.Pick(!original.Picked && plan.Bits != 0 && plan.Same(before.Light()));
                    still.Pick(!original.Picked && plan.Bits == 0);
                    summary.Text = plan.Changes(before);
                    bool stopListening = plan.Bits == 0 && Frame.capri.LiteListening;
                    if (stopListening) summary.Text = "Stops listening, calls and any Max pass. Turn listening back on separately.";
                    apply.Enabled = !plan.Same(before) || stopListening;
                    apply.AccessibleDescription = summary.Text;
                }
                finally { updating = false; }
            }

            internal void SavePlan()
            {
                if (Frame.capri.ApplyLiteChoices(before, plan)) { Close(); return; }
                Reload();
                summary.Text = "Settings changed while this was open. Check your choices again.";
            }

            internal void CheckPreview()
            {
                Preview(new LiteChoices());
                foreach (LiteCheck line in lines) if (line.Checked) throw new Exception("PNG only left a feature selected.");
                lines[4].Checked = true;
                if (!lines[0].Checked || !plan.Has(LitePart.Watch)) throw new Exception("Watch needs full power.");
                lines[0].Checked = false;
                if (lines[4].Checked) throw new Exception("Lite still showed Watch on.");
                if (!before.Same(Frame.capri.LiteNow())) throw new Exception("A preset ran before Apply.");
                Preview(saved);
                if (!plan.Same(saved)) throw new Exception("My setup lost a feature.");
            }
        }

        // A real checkbox owns focus, keyboard input and the screen-reader state.
        private sealed class LiteCheck : CheckBox
        {
            private readonly int position;
            private readonly float zoom;
            private readonly Font title, note;
            private bool over;
            internal LiteCheck(int position, float zoom)
            {
                this.position = position;
                this.zoom = zoom;
                AccessibleName = Text = LiteChoices.Labels[position];
                AccessibleDescription = LiteChoices.Detail[position];
                AccessibleRole = AccessibleRole.CheckButton;
                AutoSize = false;
                TabStop = true;
                Cursor = Cursors.Hand;
                title = Type(10f * zoom, true);
                note = Type(9.5f * zoom);
                SetStyle(ControlStyles.UserPaint | ControlStyles.DoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) { title.Dispose(); note.Dispose(); }
                base.Dispose(disposing);
            }

            protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
            private int Z(int n) { return (int)Math.Round(n * zoom); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Color tone = Checked ? Cyan : Faint;
                g.Clear(Ground);
                using (var tint = new SolidBrush(Color.FromArgb(over || Focused ? 28 : Checked ? 12 : 6, Checked ? Cyan : White)))
                    g.FillRectangle(tint, ClientRectangle);
                using (var pen = new Pen(Color.FromArgb(Focused ? 255 : 50, tone)))
                {
                    g.DrawLine(pen, 0, Height - 1, Width - 1, Height - 1);
                    if (Focused) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                }
                var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                TextRenderer.DrawText(g, Text, title, new Rectangle(Z(48), Z(3), Width - Z(98), Z(21)), White, flags);
                TextRenderer.DrawText(g, AccessibleDescription, note, new Rectangle(Z(48), Z(23), Width - Z(98), Z(21)), Faint, flags);

                var state = g.Save();
                g.ScaleTransform(zoom, zoom);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var p = new Pen(tone, 1.65f))
                {
                    p.LineJoin = LineJoin.Round;
                    p.StartCap = p.EndCap = LineCap.Round;
                    g.DrawRectangle(p, 441, 16, 18, 18);
                    if (Checked) g.DrawLines(p, new[] {new Point(445, 25), new Point(449, 29), new Point(455, 21)});
                    g.TranslateTransform(14, 15);
                    switch (LiteChoices.Parts[position])
                    {
                        case LitePart.Power:
                            g.DrawArc(p, 1, 1, 18, 18, -55, 290);
                            g.DrawLine(p, 10, 0, 10, 9); break;
                        case LitePart.Art:
                            g.DrawPolygon(p, new[] { new Point(6, 2), new Point(18, 10), new Point(6, 18) });
                            g.DrawLine(p, 1, 4, 1, 16); break;
                        case LitePart.Brain:
                            g.DrawPolygon(p, new[] { new Point(10, 0), new Point(13, 7), new Point(20, 10), new Point(13, 13), new Point(10, 20), new Point(7, 13), new Point(0, 10), new Point(7, 7) }); break;
                        case LitePart.Voice:
                            int[] heights = { 3, 6, 10, 5, 3 };
                            for (int i = 0; i < heights.Length; i++) g.DrawLine(p, 2 + 4 * i, 10 - heights[i], 2 + 4 * i, 10 + heights[i]);
                            break;
                        case LitePart.Watch:
                            g.DrawBezier(p, 0, 10, 6, 1, 14, 1, 20, 10);
                            g.DrawBezier(p, 0, 10, 6, 19, 14, 19, 20, 10);
                            g.DrawEllipse(p, 7, 7, 6, 6); break;
                        case LitePart.Walk:
                            g.DrawEllipse(p, 0, 12, 6, 6);
                            g.DrawEllipse(p, 14, 2, 6, 6);
                            g.DrawBezier(p, 6, 15, 21, 15, -1, 5, 14, 5); break;
                        case LitePart.Online:
                            g.DrawEllipse(p, 1, 1, 18, 18);
                            g.DrawEllipse(p, 6, 1, 8, 18);
                            g.DrawLine(p, 1, 10, 19, 10); break;
                    }
                }
                g.Restore(state);
            }
        }

        internal void CheckLiteSheet(string folder)
        {
            LiteChoices.Check();
            foreach (float scale in new[] { 1f, .8f })
                using (var sheet = new LiteSheet(this, scale))
                {
                    sheet.Show(this);
                    sheet.CheckPreview();
                    string crowded = sheet.Crowded();
                    if (crowded != null) throw new Exception("Capri Lite " + crowded);
                    sheet.Picture(Path.Combine(folder, scale == 1f ? "lite-setup.png" : "lite-compact.png"));
                    sheet.Preview(new LiteChoices());
                    if (scale == 1f) sheet.Picture(Path.Combine(folder, "lite-png.png"));
                    sheet.Close();
                }
        }
    }
}
