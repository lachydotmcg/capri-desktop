using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        internal void CheckFreeKeys(List<string> checks, string output, Action<int> picked)
        {
            bool wasSettings = paged, wasAdvanced = capri.AdvancedSettings, wasShown = Visible;
            bool wasFallback = layoutFallback;
            int wasSize = capri.MainframeSize, wasDpi = layoutDpi, wasText = layoutText, wasScroll = pageScroll;
            Point wasAt = WindowState == FormWindowState.Normal ? Location : RestoreBounds.Location;
            Control wasFocus = ActiveControl;
            FormWindowState wasState = WindowState;
            string[] freeProviders = { "nvidia", "google", "openrouter" };
            try
            {
                Restore();
                Directory.CreateDirectory(output);
                foreach (bool advanced in new[] { false, true })
                {
                    if (capri.AdvancedSettings != advanced) capri.ToggleAdvancedSettings();
                    foreach (int percent in new[] { 100, 150, 200 })
                    {
                        LayoutScale(96, 100);
                        SizeMainframe(percent);
                        ShowSettings(true);
                        ShowSettings(false);
                        Location = new Point(Screen.FromControl(this).WorkingArea.Left + 16, Screen.FromControl(this).WorkingArea.Top + 16);
                        string crowded = TextFits() ?? Overlap();
                        if (!TiersFit || crowded != null) throw new Exception("BRAIN panel does not fit at " + percent + "%: " + (crowded ?? TiersProblem));
                        if (!changeBrain.TabStop || !changeBrain.Focus()) throw new Exception("The Change button cannot be reached by keyboard.");
                        OpenBrain();
                        if (!BrainSheetOpen) throw new Exception("Change did not open Change her brain.");
                        string sheetProblem = brainSheet.Crowded();
                        if (sheetProblem != null) throw new Exception("Change her brain is crowded at " + percent + "%: " + sheetProblem);
                        for (int provider = 0; provider < freeProviders.Length; provider++)
                        {
                            SelectSheetProvider(freeProviders[provider]);
                            string detailProblem = brainSheet.Crowded();
                            if (detailProblem != null) throw new Exception("Provider " + freeProviders[provider] + " detail is crowded at " + percent + "%: " + detailProblem);
                            PressSheetButton("Get key");
                            picked(provider);
                        }
                        if (!advanced && percent != 200) SaveBrainPicture(output, "brain-free-keys-" + percent);
                        FreeKeyPress(brainSheet, Keys.Escape);
                        if (BrainSheetOpen) throw new Exception("Esc did not close Change her brain.");
                    }
                }
                checks.Add("PASS Change her brain sheet: NVIDIA, Google AI Studio, and OpenRouter rows, Get key links, and compact BRAIN card fit at 100%, 150%, and 200%, and Esc closes the sheet");
            }
            finally
            {
                CloseBrain();
                DismissHint();
                overHint = dismissedHint = null;
                if (capri.AdvancedSettings != wasAdvanced) capri.ToggleAdvancedSettings();
                LayoutScale(wasDpi, wasText, wasFallback);
                SizeMainframe(wasSize);
                ShowSettings(wasSettings);
                ScrollPage(wasScroll);
                Location = wasAt;
                if (wasFocus != null && wasFocus.CanFocus) wasFocus.Focus();
                DismissHint();
                WindowState = wasState;
                if (!wasShown) Hide();
            }
        }

        private static void FreeKeyPress(Control control, Keys key)
        {
            foreach (int message in new[] { 0x0100, 0x0101 })
            {
                if (control.IsDisposed) break;
                Message press = Message.Create(control.Handle, message, new IntPtr((int)key), IntPtr.Zero);
                if (!control.PreProcessMessage(ref press)) Native.SendMessage(control.Handle, message, press.WParam, press.LParam);
            }
            Application.DoEvents();
        }

        internal void CheckNoAiRow(List<string> checks, string output)
        {
            bool wasSettings = paged, wasShown = Visible, wasNoAi = noAi;
            int wasSize = capri.MainframeSize, wasScroll = pageScroll;
            Point wasAt = WindowState == FormWindowState.Normal ? Location : RestoreBounds.Location;
            FormWindowState wasState = WindowState;
            string wasName = brainName.Text, wasNote = brainNote.Text;
            Color wasInk = brainNote.ForeColor;
            try
            {
                Restore();
                ShowSettings(false);
                Directory.CreateDirectory(output);
                foreach (int percent in new[] { 100, 125, 150 })
                {
                    SizeMainframe(percent);
                    foreach (bool on in new[] { false, true })
                    {
                        ShowNoAi(on);
                        if (!on) { brainName.Text = wasName; brainNote.Text = wasNote; brainNote.ForeColor = wasInk; }
                        string problem = TiersProblem ?? TextFits() ?? Overlap();
                        if (problem != null) throw new Exception("BRAIN with No AI " + (on ? "picked" : "not picked") + " doesn't fit at " + percent + "%: " + problem);
                        if (NoAiShown != on) throw new Exception("BRAIN didn't show No AI " + (on ? "on" : "off") + " at " + percent + "%.");
                        if (on && BrainKindShown != "No AI") throw new Exception("BRAIN badge didn't show No AI.");
                        SaveBrainPicture(output, "brain-off-" + (on ? "picked" : "not-picked") + "-" + percent);
                    }
                    ShowNoAi(false);
                }
                OpenBrain("no-ai");
                string sheetProblem = brainSheet.Crowded();
                if (sheetProblem != null || SheetBadge != "No AI") throw new Exception("No AI row in Change her brain is crowded or badged wrong: " + (sheetProblem ?? SheetBadge));
                CloseBrain();
                checks.Add("PASS BRAIN No AI badge, sheet row, and layout fit picked and unpicked at 100%, 125%, and 150%");
            }
            finally
            {
                CloseBrain();
                ShowNoAi(wasNoAi);
                brainName.Text = wasName;
                brainNote.Text = wasNote;
                brainNote.ForeColor = wasInk;
                SizeMainframe(wasSize);
                ShowSettings(wasSettings);
                Arrange(expanded);
                ScrollPage(wasScroll);
                Location = wasAt;
                WindowState = wasState;
                if (!wasShown) Hide();
            }
        }

        private void SaveBrainPicture(string output, string name)
        {
            Refresh();
            Rectangle brain = new Rectangle(0, 0, Width, Math.Min(Height, voiceHead.Top + Px(10)));
            using (Bitmap panel = new Bitmap(Width, Height))
            using (Bitmap picture = new Bitmap(brain.Width, brain.Height))
            using (Graphics drawing = Graphics.FromImage(picture))
            {
                DrawToBitmap(panel, new Rectangle(Point.Empty, Size));
                drawing.DrawImage(panel, new Rectangle(Point.Empty, brain.Size), brain, GraphicsUnit.Pixel);
                picture.Save(Path.Combine(output, name + ".png"), ImageFormat.Png);
            }
        }
    }

    internal partial class Companion
    {
        private void SmokeFreeKeys(List<string> checks, string output)
        {
            Action<string> wasBrowse = Browse;
            bool wasSilent = preferences.Silent, wasHidden = hidden;
            string wasHeard = heard, before = SmokeState();
            List<string> browsed = new List<string>();
            string[] pages = { FreeKeyPage, GeminiKeyPage, RouterKeyPage };
            string[] lines = { FreeKeyLine, GeminiKeyLine, RouterKeyLine };
            int picked = 0;
            try
            {
                Browse = browsed.Add;
                preferences.Silent = true;
                mainframe.ShowTiers(1, null, null);
                mainframe.CheckFreeKeys(checks, output, delegate(int provider)
                {
                    if (browsed.Count != ++picked || browsed[picked - 1] != pages[provider]) throw new Exception("Get key opened the wrong page for provider " + provider + ".");
                    if (reply != lines[provider] || heard != "free key") throw new Exception("Get key did not say its line for provider " + provider + ": " + reply);
                    CloseTalk();
                });
                if (picked != 18 || browsed.Count != picked) throw new Exception("Free key checks did not visit every provider at every size and Settings mode: " + picked);
                OpenPage("https://example.invalid/free-key");
                if (browsed.Count != picked) throw new Exception("OpenPage allowed an unrecognised key page.");
                checks.Add("PASS Change her brain Get key links: NVIDIA, Google AI Studio, and OpenRouter open their own URL and say their own line; unrecognised pages stay blocked");
                mainframe.CheckNoAiRow(checks, output);
            }
            finally
            {
                ++asking;
                CloseTalk();
                Browse = wasBrowse;
                preferences.Silent = wasSilent;
                heard = wasHeard;
                if (hidden != wasHidden) SetHidden(wasHidden);
                ShowTiers();
                SavePreferences();
            }
            if (SmokeState() != before) throw new Exception("Free key checks did not restore her Mainframe, menus or Always on top state.");
            checks.Add("PASS Free key cleanup: her Mainframe visibility and window state, Settings mode, scale, sheet, browser hook and Always on top are restored");
        }
    }
}
