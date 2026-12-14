using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        internal const int SizeSettleMs = 1000;
        internal static bool AskInTests;
        private bool sizeOnTrial;
        private int keptFrameSize;
        private DispatcherTimer sizeSettle;
        private KeepSizePrompt sizePrompt;

        internal KeepSizePrompt SizePrompt { get { return sizePrompt; } }
        internal int SizePromptsShown { get; private set; }
        internal bool SizeOnTrial { get { return sizeOnTrial; } }

        private void TrySizeOf(int size)
        {
            if (!sizeOnTrial && (Program.Smoke == null || AskInTests)) { sizeOnTrial = true; keptFrameSize = Saved.MainframeSize; }
            Saved.MainframeSize = FrameSize(size);
            if (!sizeOnTrial) { Save(); return; }
            NotifySettings();
            CloseSizePrompt();
            if (sizeSettle == null)
            {
                sizeSettle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(SizeSettleMs) };
                sizeSettle.Tick += delegate { sizeSettle.Stop(); Program.Guard(AskAboutSize); };
            }
            sizeSettle.Stop();
            sizeSettle.Start();
        }

        private void AskAboutSize()
        {
            if (!sizeOnTrial || sizePrompt != null) return;
            if (Saved.MainframeSize == keptFrameSize) { EndSizeTrial(); return; }
            Screen screen = Screens == null ? null : Screens.ScreenFromWindow(this) ?? Screens.Primary;
            sizePrompt = new KeepSizePrompt(screen, KeepSize, GoBackSize);
            SizePromptsShown++;
            sizePrompt.Show();
        }

        internal void KeepSize()
        {
            if (!sizeOnTrial) return;
            EndSizeTrial();
            Save();
        }

        internal void GoBackSize()
        {
            if (!sizeOnTrial) return;
            Saved.MainframeSize = keptFrameSize;
            EndSizeTrial();
            NotifySettings();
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

        private int KeptForDisk(int tried) { return sizeOnTrial ? keptFrameSize : tried; }

        internal void KeepSizeChecks(List<string> checks)
        {
            bool asked = AskInTests;
            int before = Saved.MainframeSize;
            AskInTests = true;
            try
            {
                SetMainframeSize(before == 150 ? 125 : 150);
                if (!sizeOnTrial || KeptForDisk(Saved.MainframeSize) != before) throw new Exception("A new Mainframe size was saved before you kept it.");
                AskAboutSize();
                if (sizePrompt == null || sizePrompt.Line != "Going back in " + KeepSizePrompt.Seconds + "…") throw new Exception("She didn't ask to keep the Mainframe size.");
                sizePrompt.Press(Key.Escape);
                if (sizeOnTrial || sizePrompt != null || Saved.MainframeSize != before) throw new Exception("Going back didn't put the Mainframe size back.");
                SetMainframeSize(before == 150 ? 125 : 150);
                AskAboutSize();
                sizePrompt.Press(Key.Enter);
                if (sizeOnTrial || Saved.MainframeSize == before) throw new Exception("Keeping didn't keep the Mainframe size.");
            }
            finally
            {
                AskInTests = false;
                SetMainframeSize(before);
                AskInTests = asked;
            }
            checks.Add("PASS a new Mainframe size on Linux is a trial: it isn't saved, she asks to keep it, Escape goes back and Enter keeps it");
        }
    }

    internal sealed class KeepSizePrompt : Window
    {
        internal static int Seconds = 10;
        internal const int BaseWidth = 380, BaseHeight = 150;
        private readonly Action keep, goBack;
        private readonly DispatcherTimer countdown = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private readonly NeonCaption line;
        private bool answered;

        internal int SecondsLeft { get; private set; }
        internal string Line { get { return "Going back in " + SecondsLeft + "…"; } }

        internal KeepSizePrompt(Screen screen, Action keep, Action goBack)
        {
            this.keep = keep;
            this.goBack = goBack;
            SecondsLeft = Seconds;
            Title = "Keep this Mainframe size?";
            SystemDecorations = SystemDecorations.None;
            ShowInTaskbar = false;
            Topmost = true;
            CanResize = false;
            Width = BaseWidth;
            Height = BaseHeight;
            Background = MainframeTheme.Ground;
            if (screen != null)
            {
                PixelRect area = screen.WorkingArea;
                WindowStartupLocation = WindowStartupLocation.Manual;
                Position = new PixelPoint(area.X + (area.Width - (int)(BaseWidth * screen.Scaling)) / 2, area.Y + (area.Height - (int)(BaseHeight * screen.Scaling)) / 2);
            }
            Canvas page = new Canvas();
            page.Children.Add(new Border { Width = BaseWidth, Height = 4, Background = MainframeTheme.Hot });
            NeonCaption heading = new NeonCaption { Text = "KEEP THIS SIZE?", Ink = MainframeTheme.White, Size = 20, Bold = true, Display = true, Width = BaseWidth - 40, Height = 30 };
            Canvas.SetLeft(heading, 20); Canvas.SetTop(heading, 18);
            line = new NeonCaption { Text = Line, Ink = MainframeTheme.Faint, Size = 16, Width = BaseWidth - 40, Height = 26 };
            Canvas.SetLeft(line, 20); Canvas.SetTop(line, 52);
            NeonButton back = new NeonButton { Text = "GO BACK", Width = 120, Height = 36 };
            Canvas.SetLeft(back, BaseWidth - 20 - 120 - 10 - 120); Canvas.SetTop(back, 96);
            NeonButton keepIt = new NeonButton { Text = "KEEP", Width = 120, Height = 36, Accent = MainframeTheme.Cyan, Loud = true };
            Canvas.SetLeft(keepIt, BaseWidth - 20 - 120); Canvas.SetTop(keepIt, 96);
            back.Click += delegate { Program.Guard(delegate { Answer(false); }); };
            keepIt.Click += delegate { Program.Guard(delegate { Answer(true); }); };
            page.Children.Add(heading);
            page.Children.Add(line);
            page.Children.Add(back);
            page.Children.Add(keepIt);
            Content = new Border { BorderBrush = MainframeTheme.Hot, BorderThickness = new Thickness(1.5), Child = page };
            KeyDown += (_, e) => { if (Press(e.Key)) e.Handled = true; };
            countdown.Tick += delegate { Program.Guard(Tick); };
            countdown.Start();
            Opened += delegate { keepIt.Focus(); };
            Closed += delegate { countdown.Stop(); if (!answered) { answered = true; goBack(); } };
        }

        internal bool Press(Key key)
        {
            if (key == Key.Enter) { Answer(true); return true; }
            if (key == Key.Escape) { Answer(false); return true; }
            return false;
        }

        private void Tick()
        {
            if (answered) return;
            SecondsLeft--;
            if (SecondsLeft <= 0) { Answer(false); return; }
            line.Text = Line;
            line.InvalidateVisual();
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
            Close();
        }
    }
}
