using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    // Issue #553: a Mainframe shrunk too small to use couldn't be grown back. Like Windows' display scaling, a new size is a
    // trial: it isn't saved, she asks "Keep this size?" once it settles, and goes back on her own after a countdown.
    // GlassSetScale / SetMainframeSize > TrySize > (1 s) AskAboutSize > KeepSizePrompt > KeepSize or GoBackSize.
    // Ctrl+0 (GlassResetScale) ends a trial without asking. SavePreferences writes the kept size while one is open.
    internal sealed partial class Companion
    {
        internal const int SizeSettleMs = 1000;
        // Smoke checks change sizes all the time and put them back, so only the keep-size check asks.
        internal static bool AskInTests;

        private bool sizeOnTrial;
        private int keptFrameSize, keptFrameScale;
        private Timer sizeSettle;
        private int sizeChangedAt;
        private KeepSizePrompt sizePrompt;

        internal KeepSizePrompt SizePrompt { get { return sizePrompt; } }
        internal int SizePromptsShown { get; private set; }
        internal int SavedFrameScale { get { return LoadPreferences().MainframeScale; } }
        internal int SavedFrameSize { get { return LoadPreferences().MainframeSize; } }

        internal void GlassSetScale(int percent)
        {
            StartSizeTrial();
            preferences.MainframeScale = Preferences.GlassScale(percent);
            TrySize();
        }

        internal void GlassResetScale()
        {
            if (sizeOnTrial) preferences.MainframeSize = keptFrameSize;
            EndSizeTrial();
            preferences.MainframeScale = 0;
            SavePreferences();
        }

        internal void SetMainframeSize(int size)
        {
            StartSizeTrial();
            preferences.MainframeSize = Preferences.FrameSize(size);
            preferences.MainframeScale = 0;
            TrySize();
        }

        private void StartSizeTrial()
        {
            if (sizeOnTrial || (testing && !AskInTests)) return;
            sizeOnTrial = true;
            keptFrameSize = preferences.MainframeSize;
            keptFrameScale = preferences.MainframeScale;
        }

        private void TrySize()
        {
            if (!sizeOnTrial) { SavePreferences(); return; }
            if (sizeSettle != null) sizeSettle.Stop();
            CloseSizePrompt();
            if (sizeSettle == null)
            {
                sizeSettle = new Timer();
                sizeSettle.Tick += delegate
                {
                    sizeSettle.Stop();
                    if (!sizeOnTrial || sizePrompt != null) return;
                    int left = SizeWait(sizeChangedAt, Environment.TickCount);
                    if (left == 0) AskAboutSize();
                    else { sizeSettle.Interval = left; sizeSettle.Start(); }
                };
            }
            sizeChangedAt = Environment.TickCount;
            sizeSettle.Interval = SizeSettleMs;
            sizeSettle.Start();
        }

        internal static int SizeWait(int last, int now)
        {
            uint elapsed = unchecked((uint)(now - last));
            return elapsed >= SizeSettleMs ? 0 : SizeSettleMs - (int)elapsed;
        }

        private void AskAboutSize()
        {
            if (!sizeOnTrial) return;
            if (preferences.MainframeSize == keptFrameSize && preferences.MainframeScale == keptFrameScale) { EndSizeTrial(); return; }
            sizePrompt = new KeepSizePrompt(MainframeScreen(), KeepSize, GoBackSize);
            SizePromptsShown++;
            sizePrompt.Show();
            // Only take the keyboard from her own windows, so Enter or Esc meant for a game or another app can't answer it.
            if (Form.ActiveForm != null && Form.ActiveForm != sizePrompt) sizePrompt.Activate();
        }

        private Screen MainframeScreen()
        {
            Form shown = MainframeGlass.Showing;
            if (shown == null && mainframe != null && mainframe.Visible) shown = mainframe;
            return shown != null ? Screen.FromControl(shown) : Screen.PrimaryScreen;
        }

        internal void KeepSize()
        {
            if (!sizeOnTrial) return;
            EndSizeTrial();
            SavePreferences();
        }

        internal void GoBackSize()
        {
            if (!sizeOnTrial) return;
            preferences.MainframeSize = keptFrameSize;
            preferences.MainframeScale = keptFrameScale;
            EndSizeTrial();
            if (mainframe != null) mainframe.ShowKeptSize();
        }

        private void EndSizeTrial()
        {
            sizeOnTrial = false;
            if (sizeSettle != null) sizeSettle.Stop();
            CloseSizePrompt();
        }

        private void CloseSizePrompt()
        {
            if (sizePrompt == null) return;
            KeepSizePrompt closing = sizePrompt;
            sizePrompt = null;
            closing.Dismiss();
        }

        // Settings save often while a size is on trial, but only a kept size reaches the file, so a crash or a kill
        // during the countdown brings her back at the old size.
        private bool SaveKeptSize()
        {
            if (!sizeOnTrial) return SavePreferences(settingsPath, preferences);
            int tried = preferences.MainframeSize, triedScale = preferences.MainframeScale;
            preferences.MainframeSize = keptFrameSize;
            preferences.MainframeScale = keptFrameScale;
            try { return SavePreferences(settingsPath, preferences); }
            finally
            {
                preferences.MainframeSize = tried;
                preferences.MainframeScale = triedScale;
            }
        }
    }

    internal sealed partial class Mainframe
    {
        internal void ShowKeptSize()
        {
            syncing = true;
            try { frameSize.Value = Math.Max(0, Array.IndexOf(FrameSizes, capri.MainframeSize)); }
            finally { syncing = false; }
            ResizeSettings();
        }

        internal void SetFrameSizeForTest(int size)
        {
            capri.SetMainframeSize(size);
            ShowKeptSize();
        }

        internal static string FrameSizeName(int size) { return FrameSizeNames[Math.Max(0, Array.IndexOf(FrameSizes, size))]; }
    }

    // Drawn at the screen's own size, never the Mainframe's, so it stays readable however small the Mainframe got.
    internal sealed class KeepSizePrompt : Form
    {
        internal static int Seconds = 10;
        internal const int BaseWidth = 380, BaseHeight = 150;

        private readonly Action keep, goBack;
        private readonly Timer countdown = new Timer { Interval = 1000 };
        private readonly Button keepButton, backButton;
        private readonly float scale;
        private bool answered, closing;

        internal readonly int CreatedAt = Environment.TickCount;
        internal int SecondsLeft { get; private set; }
        internal string Line { get { return "Going back in " + SecondsLeft + "…"; } }
        internal Button KeepButton { get { return keepButton; } }
        internal Button BackButton { get { return backButton; } }
        internal float DrawScale { get { return scale; } }

        internal KeepSizePrompt(Screen screen, Action keep, Action goBack)
        {
            this.keep = keep;
            this.goBack = goBack;
            Rectangle area = screen.WorkingArea;
            scale = Arrange.DpiAt(new Point(area.Left + area.Width / 2, area.Top + area.Height / 2)) / 96f;
            SecondsLeft = Seconds;
            Text = "Keep this Mainframe size?";
            AccessibleName = "Keep this Mainframe size? Going back in " + Seconds + " seconds. Enter keeps, Escape goes back.";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = Tone(GlassLook.Base, Neon.Ground);
            Size size = new Size(Px(BaseWidth), Px(BaseHeight));
            Bounds = new Rectangle(area.Left + (area.Width - size.Width) / 2, area.Top + (area.Height - size.Height) / 2, size.Width, size.Height);
            keepButton = MakeButton("KEEP", true, BaseWidth - 20 - 120);
            backButton = MakeButton("GO BACK", false, BaseWidth - 20 - 120 - 10 - 120);
            ActiveControl = keepButton;
            keepButton.Click += delegate { Answer(true); };
            backButton.Click += delegate { Answer(false); };
            AcceptButton = keepButton;
            CancelButton = backButton;
            countdown.Tick += delegate { Tick(); };
            countdown.Start();
        }

        // Night City wears the glass wine; Black, White and Grey take their own look.
        private static Color Tone(Color glass, Color look) { return Neon.Mono ? look : glass; }

        private int Px(float logical) { return (int)Math.Round(logical * scale); }

        private Button MakeButton(string text, bool lead, int x)
        {
            Color rim = lead ? Tone(GlassLook.Cyan, Neon.Cyan) : Tone(GlassLook.Border, Neon.Hot);
            Button button = new Button
            {
                Text = text,
                FlatStyle = FlatStyle.Flat,
                Bounds = new Rectangle(Px(x), Px(96), Px(120), Px(36)),
                Font = GlassLook.Label(15 * scale),
                ForeColor = lead ? Tone(GlassLook.Dark, Neon.OnInk) : Tone(GlassLook.Ink, Neon.White),
                BackColor = lead ? rim : BackColor,
                UseVisualStyleBackColor = false,
                TabStop = true,
            };
            button.FlatAppearance.BorderColor = rim;
            button.FlatAppearance.BorderSize = Math.Max(1, Px(1.5f));
            Controls.Add(button);
            return button;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (Press(keyData)) return true;
            return base.ProcessCmdKey(ref message, keyData);
        }

        internal bool Press(Keys key)
        {
            if (key == Keys.Enter) { Answer(ActiveControl != backButton); return true; }
            if (key == Keys.Escape) { Answer(false); return true; }
            return false;
        }

        private void Tick()
        {
            if (answered) return;
            SecondsLeft--;
            if (SecondsLeft <= 0) { Answer(false); return; }
            Invalidate();
        }

        private void Answer(bool keepIt)
        {
            if (answered) return;
            answered = true;
            countdown.Stop();
            if (keepIt) keep(); else goBack();
            Dismiss();
        }

        internal void Dismiss()
        {
            answered = true;
            countdown.Stop();
            if (!closing && !IsDisposed) Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            closing = true;
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (!answered) { answered = true; goBack(); }
            countdown.Dispose();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            GlassLook.Quality(g);
            RectangleF box = new RectangleF(0, 0, Width, Height);
            float stroke = Math.Max(1, 1.5f * scale);
            using (Pen rim = new Pen(Tone(GlassLook.Border, Neon.Hot), stroke))
                g.DrawRectangle(rim, stroke / 2, stroke / 2, Width - stroke, Height - stroke);
            using (Brush bar = new SolidBrush(Tone(GlassLook.Red, Neon.Hot))) g.FillRectangle(bar, 0, 0, Width, Px(4));
            GlassLook.Text(g, "KEEP THIS SIZE?", GlassLook.Title(20 * scale), new RectangleF(Px(20), Px(18), box.Width - Px(40), Px(30)), Tone(GlassLook.Ink, Neon.White));
            GlassLook.Text(g, Line, GlassLook.Semi(16 * scale), new RectangleF(Px(20), Px(52), box.Width - Px(40), Px(26)), Tone(GlassLook.Dim, Neon.Faint));
        }

        internal string Picture(string png)
        {
            using (Bitmap picture = new Bitmap(Width, Height, PixelFormat.Format32bppArgb))
            {
                DrawToBitmap(picture, new Rectangle(0, 0, Width, Height));
                picture.Save(png, ImageFormat.Png);
            }
            return png;
        }
    }

    internal sealed partial class MainframeGlass
    {
        internal static void SmokeKeepSize(List<string> checks, Mainframe old, string output)
        {
            bool force = ForceOff, legacy = Legacy, oldShown = old.Visible, asked = Companion.AskInTests;
            FormWindowState oldState = old.WindowState;
            Func<MainframeGlass, GlassPage> first = FirstRun;
            Companion capri = old.GlassCompanion;
            int scaleWas = capri.GlassScale, sizeWas = capri.MainframeSize;
            ForceOff = false;
            Legacy = false;
            FirstRun = null;
            try
            {
                if (!On)
                {
                    checks.Add("LIMIT keep this size: the new Mainframe can't start here (" + (GlassGpu.Problem ?? "no reason given") + ")");
                    return;
                }
                if (!Dock(old)) throw new Exception("The new Mainframe did not take its taskbar spot.");
                SmokePump(300);
                old.Restore();
                SmokePump(600);
                MainframeGlass w = instance;
                if (w == null || !w.Visible) throw new Exception("The new Mainframe did not show.");
                capri.GlassSetScale(100);
                w.ApplyZoom();
                Companion.AskInTests = true;
                Directory.CreateDirectory(output);

                int shown = capri.SizePromptsShown;
                if (Companion.SizeWait(600, 1000) != 600 || Companion.SizeWait(600, 1599) != 1 ||
                    Companion.SizeWait(600, 1600) != 0 || Companion.SizeWait(int.MaxValue - 99, int.MinValue) != 900)
                    throw new Exception("A stale timer or clock rollover changed the one-second resize delay.");
                w.ScaleStep(-1);
                SmokePump(80);
                w.ScaleStep(-1);
                SmokePump(80);
                int lastStep = Environment.TickCount;
                w.ScaleStep(-1);
                if (Math.Abs(w.Zoom - .7f) > .001f) throw new Exception("Three Ctrl and scroll steps sized the Mainframe to " + w.Zoom + ", not 70%.");
                if (capri.SizePrompt != null) throw new Exception("She asked during the last Ctrl and scroll step.");
                if (capri.SavedFrameScale != 100) throw new Exception("A size on trial was saved: " + capri.SavedFrameScale + ".");
                WaitForPrompt(capri);
                int askedAfter = unchecked(capri.SizePrompt.CreatedAt - lastStep);
                if (askedAfter < Companion.SizeSettleMs) throw new Exception("The size prompt opened after only " + askedAfter + " ms.");
                if (capri.SizePromptsShown != shown + 1) throw new Exception("A run of Ctrl and scroll steps asked " + (capri.SizePromptsShown - shown) + " times.");
                if (capri.SizePrompt.Line != "Going back in " + KeepSizePrompt.Seconds + "\u2026") throw new Exception("The prompt said \"" + capri.SizePrompt.Line + "\".");
                DateTime gone = DateTime.UtcNow.AddMilliseconds(KeepSizePrompt.Seconds * 1000 + 3000);
                while (capri.SizePrompt != null && DateTime.UtcNow < gone) SmokePump(50);
                if (capri.SizePrompt != null) throw new Exception("The prompt stayed after its countdown.");
                if (Math.Abs(w.Zoom - 1) > .001f || capri.GlassScale != 100) throw new Exception("Doing nothing left the Mainframe at " + w.Zoom + " instead of going back to 100%.");
                if (capri.SavedFrameScale != 100) throw new Exception("Going back saved " + capri.SavedFrameScale + ".");
                if (capri.SizePromptsShown != shown + 1) throw new Exception("The run of steps asked again after going back.");
                checks.Add("PASS keep this size: three Ctrl and scroll steps ask once after " + askedAfter + " ms, save nothing, and doing nothing for " + KeepSizePrompt.Seconds + " s goes back to the size from before the run");

                w.ScaleStep(1);
                WaitForPrompt(capri);
                capri.SizePrompt.Press(Keys.Enter);
                SmokePump(200);
                if (capri.SizePrompt != null || Math.Abs(w.Zoom - 1.1f) > .001f || capri.SavedFrameScale != 110) throw new Exception("Enter did not keep 110%: " + w.Zoom + ", saved " + capri.SavedFrameScale + ".");
                w.ScaleStep(1);
                WaitForPrompt(capri);
                capri.SizePrompt.KeepButton.PerformClick();
                SmokePump(200);
                if (capri.SizePrompt != null || capri.SavedFrameScale != 120) throw new Exception("Keep did not save 120%: saved " + capri.SavedFrameScale + ".");
                checks.Add("PASS keep this size: Keep and Enter save the new size");

                w.ScaleStep(-1);
                WaitForPrompt(capri);
                capri.SizePrompt.BackButton.PerformClick();
                SmokePump(200);
                if (capri.SizePrompt != null || Math.Abs(w.Zoom - 1.2f) > .001f || capri.SavedFrameScale != 120) throw new Exception("Go back left " + w.Zoom + ", saved " + capri.SavedFrameScale + ".");
                Point corner = new Point(w.Right, w.Bottom);
                w.GripStart(corner);
                w.GripMove(new Point(corner.X - w.Width / 3, corner.Y - w.Height / 3));
                SmokePump(200);
                w.GripMove(new Point(corner.X - w.Width / 2, corner.Y - w.Height / 2));
                w.GripEnd();
                WaitForPrompt(capri);
                capri.SizePrompt.Press(Keys.Escape);
                SmokePump(200);
                if (capri.SizePrompt != null || Math.Abs(w.Zoom - 1.2f) > .001f || capri.SavedFrameScale != 120) throw new Exception("Esc after dragging the corner left " + w.Zoom + ", saved " + capri.SavedFrameScale + ".");
                checks.Add("PASS keep this size: Go back and Esc go back, after Ctrl and scroll or dragging the corner");

                shown = capri.SizePromptsShown;
                w.ScaleStep(-1);
                SmokePump(200);
                w.Handle2(Keys.Control | Keys.D0);
                SmokePump(Companion.SizeSettleMs + 600);
                if (capri.SizePrompt != null || capri.SizePromptsShown != shown) throw new Exception("Ctrl and 0 asked to keep the size.");
                if (capri.GlassScale != 0 || capri.SavedFrameScale != 0) throw new Exception("Ctrl and 0 did not save the Mainframe size back: " + capri.SavedFrameScale + ".");
                checks.Add("PASS keep this size: Ctrl and 0 goes back to the Mainframe size without asking");

                w.SetScale(SmallestScale, true);
                WaitForPrompt(capri);
                KeepSizePrompt prompt = capri.SizePrompt;
                Rectangle area = Screen.FromControl(w).WorkingArea;
                float dpi = Arrange.DpiAt(new Point(area.Left + area.Width / 2, area.Top + area.Height / 2)) / 96f;
                if (prompt.Width != (int)Math.Round(KeepSizePrompt.BaseWidth * dpi) || prompt.Height != (int)Math.Round(KeepSizePrompt.BaseHeight * dpi))
                    throw new Exception("At 60% the prompt was " + prompt.Size + ", not full size.");
                Point middle = new Point(prompt.Left + prompt.Width / 2, prompt.Top + prompt.Height / 2);
                if (Math.Abs(middle.X - (area.Left + area.Width / 2)) > 2 || Math.Abs(middle.Y - (area.Top + area.Height / 2)) > 2) throw new Exception("The prompt was not centred on the Mainframe's screen: " + prompt.Bounds + ".");
                if (!prompt.TopMost) throw new Exception("The prompt was not on top.");
                if (prompt.KeepButton.Font.Size < 14 * dpi) throw new Exception("The prompt's buttons shrank with the Mainframe.");
                prompt.Picture(Path.Combine(output, "keep-size-60.png"));
                prompt.Press(Keys.Escape);
                SmokePump(200);
                if (capri.GlassScale != 0) throw new Exception("Going back from 60% did not go back to the Mainframe size.");
                checks.Add("PASS keep this size: at 60% the prompt is full size, on top and centred on the Mainframe's screen (keep-size-60.png)");

                int size = capri.MainframeSize == 150 ? 125 : 150;
                old.SetFrameSizeForTest(size);
                WaitForPrompt(capri);
                if (capri.SavedFrameSize != sizeWas) throw new Exception("The Mainframe size setting saved before Keep.");
                capri.SizePrompt.Press(Keys.Escape);
                SmokePump(200);
                if (capri.MainframeSize != sizeWas || !old.FrameSizeShown.StartsWith(Mainframe.FrameSizeName(sizeWas), StringComparison.Ordinal)) throw new Exception("Going back from the Mainframe size setting left " + capri.MainframeSize + " (" + old.FrameSizeShown + ").");
                checks.Add("PASS keep this size: the Mainframe size setting asks too and goes back");
            }
            finally
            {
                Companion.AskInTests = asked;
                capri.GoBackSize();
                capri.GlassSetScale(scaleWas);
                if (capri.MainframeSize != sizeWas) old.SetFrameSizeForTest(sizeWas);
                ForceOff = force;
                Legacy = legacy;
                FirstRun = first;
                if (instance != null && !instance.IsDisposed) instance.HideNow();
                if (!oldShown) { if (old.Visible) old.Hide(); }
                else
                {
                    if (!old.Visible) old.Show();
                    if (old.WindowState != oldState) old.WindowState = oldState;
                }
            }
        }

        private static void WaitForPrompt(Companion capri)
        {
            DateTime until = DateTime.UtcNow.AddMilliseconds(Companion.SizeSettleMs + 1500);
            while (capri.SizePrompt == null && DateTime.UtcNow < until) SmokePump(50);
            if (capri.SizePrompt == null) throw new Exception("She did not ask to keep the new size.");
        }
    }
}
