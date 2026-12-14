using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember(EmitDefaultValue = false)] internal bool LiteChecklist;
        [DataMember(EmitDefaultValue = false)] internal bool PngOnly;
        [DataMember(EmitDefaultValue = false)] internal LiteChoices LiteBefore;
    }

    internal sealed partial class Pet
    {
        internal LiteChoices LiteNow()
        {
            return new LiteChoices(!Saved.Lite, !Saved.PngOnly, !Saved.NoAi, !Saved.Silent, Saved.Watch, Saved.Wander, !Saved.Offline);
        }

        private bool QuietPng
        {
            get { return Saved.PngOnly && Saved.Lite && Saved.NoAi && Saved.Silent && !Saved.Watch && Saved.Wander == 0 && Saved.Offline; }
        }

        internal void SetLiteSwitch(bool on)
        {
            LiteChoices choices = LiteNow();
            choices.Set(LitePart.Power, !on);
            string problem = ApplyLiteFeatures(choices, false);
            if (problem != null) Talk.Notice("(Lite features)", problem);
        }

        internal string ApplyLiteFeatures(LiteChoices choices, bool restore)
        {
            LiteChoices before = LiteNow();
            if (choices.Same(before) && (!restore || Saved.LiteBefore == null)) return null;
            Saved.LiteChecklist = true;
            if (restore) Saved.LiteBefore = null;
            else if (Saved.LiteBefore == null) Saved.LiteBefore = before.Copy();

            bool online = choices.Has(LitePart.Online), ai = choices.Has(LitePart.Brain), speak = choices.Has(LitePart.Voice);
            bool still = choices.Bits == 0;
            if (!online && !Saved.Offline) NetGate.Offline = true;
            if (!online && Saved.RemoteOn && (before.Has(LitePart.Online) || still)) SetRemote(false);
            if (!ai && (!Saved.NoAi || still)) SetNoAi(true);
            if (!speak && (before.Has(LitePart.Voice) || still))
            {
                if (!Saved.Silent) SetSpeak(false);
                StopNativeListening();
                if (Saved.ListenCapri) SetNameListening(false);
            }
            SetLite(!choices.Has(LitePart.Power));
            bool watch = choices.Has(LitePart.Watch);
            if (watch != Saved.Watch) SetWatch(watch, false);
            if (!watch && before.Has(LitePart.Watch)) watching.Run(new ToolArguments { Action = "stop" });
            if (choices.WalkLevel != Saved.Wander) SetWander(choices.WalkLevel);
            bool png = !choices.Has(LitePart.Art);
            if (png != Saved.PngOnly)
            {
                if (png && Saved.Hologram) SetHologram(false);
                Saved.PngOnly = png;
                if (png) { ClonesOff(); ShowLiteStill(); }
                else { Play(idle); Advance(Now); }
            }
            if (QuietPng)
            {
                if (!quitting && outro == null) { StandUp(); Play(idle); }
                dropAfter = false;
                watching.Run(new ToolArguments { Action = "stop" });
                Talk.Dismiss(false);
            }
            if (online && Saved.Offline) NetGate.Offline = false;
            if (ai && Saved.NoAi) SetNoAi(false);
            if (speak && Saved.Silent) SetSpeak(true);
            UpdateLiteCadence();
            Sync();
            return SaveResult() ? null : "Changed for this session. I couldn't save these choices.";
        }

        private void UpdateLiteCadence()
        {
            TimeSpan interval = TimeSpan.FromMilliseconds(QuietPng ? 100 : 33);
            if (frames.Interval != interval) frames.Interval = interval;
        }

        private void ShowLiteStill()
        {
            if (body.Shown == idle && body.Cell == 0 && !body.FacingLeft && body.Breathe == 0 && body.Tilt == 0 && body.Talking == -1 && body.Dozing == -1 && body.UnderLevel == 0) return;
            body.UnderLevel = 0;
            body.Shown = idle;
            body.Cell = 0;
            body.FacingLeft = false;
            body.Breathe = body.Tilt = 0;
            body.Talking = -1;
            body.Dozing = -1;
            body.Mouth = null;
            body.InvalidateVisual();
        }

        internal void CheckLiteStill()
        {
            if (!QuietPng) throw new Exception("PNG only did not enter its quiet frame path.");
            PixelPoint spot = Anchor;
            bool left = body.FacingLeft;
            Advance(Now + 50);
            SetFacing(!left);
            Advance(Now + 100);
            if (body.Shown != idle || body.Cell != 0 || body.Talking != -1 || body.Breathe != 0 || body.Tilt != 0 ||
                body.Dozing != -1 || body.FacingLeft != left || Anchor != spot)
                throw new Exception("The PNG frame animated or moved on its own.");
        }

        private void TickLiteStill(double now)
        {
            Desk.BindScreens(Screens.All);
            DragFrame();
            CheckStyle();
            CheckLiteRest(now);
            CheckRaised(now);
            if (outro != null && now >= outroAt)
            {
                Action next = outro;
                outro = null;
                next();
                if (quitting) return;
            }
            TickMoveReports(now);
            ShowLiteStill();
            Talk.Update(now);
            if (smoke != null) smoke.Tick(now);
        }
    }

    internal sealed class LiteSheet : MainframeWindow
    {
        internal const int Wide = 464, Tall = 570;
        private readonly Func<LiteChoices> read, original;
        private readonly Func<LiteChoices, bool, string> apply;
        private readonly NeonSwitch[] rows = new NeonSwitch[LiteChoices.Parts.Length];
        private readonly NeonButton[] presets = new NeonButton[3];
        private readonly NeonButton accept;
        private readonly NeonCaption status;
        private LiteChoices before, staged, saved;
        private int preset = -1;
        private bool syncing;

        internal LiteSheet(Pet pet) : this(pet.LiteNow, () => pet.Saved.LiteBefore, pet.ApplyLiteFeatures, Pet.FrameSize(pet.Saved.MainframeSize) == 0 ? 1 : pet.Saved.MainframeSize / 100.0) { }

        internal LiteSheet(Func<LiteChoices> read, Func<LiteChoices> original, Func<LiteChoices, bool, string> apply, double zoom = 1) : base("Lite features")
        {
            this.read = read; this.original = original; this.apply = apply;
            Steered = true;
            FitsScreen = true;
            ShowInTaskbar = false;
            Label("LITE FEATURES", 24, 15, 340, 30, MainframeTheme.Rose, 20, true).Display = true;
            Button("", Wide - 50, 20, 26, 22, Close, "Close").Glyph = 2;
            Label("Choose what Capri keeps running, then apply.", 28, 52, 408, 22, MainframeTheme.White);
            for (int i = 0; i < presets.Length; i++)
            {
                int pick = i;
                string name = new[] { "My setup", "Lite", "PNG only" }[i];
                presets[i] = Button(name, 28 + i * 138, 85, 132, 29, () => Stage(pick));
            }

            for (int i = 0; i < rows.Length; i++)
            {
                LitePart part = LiteChoices.Parts[i];
                int y = 133 + i * 50;
                Put(Page, new LiteMark(i) { IsHitTestVisible = false }, 29, y + 4, 17, 17);
                NeonSwitch row = Put(Page, new NeonSwitch { Text = LiteChoices.Labels[i], Switch = 78 }, 56, y, 380, 25, LiteChoices.Labels[i]);
                string detail = LiteChoices.Detail[i];
                if (part == LitePart.Voice) detail = "Allow replies in her selected voice.";
                AutomationProperties.SetHelpText(row, detail);
                Label(detail, 56, y + 25, 380, 17, MainframeTheme.Faint, 34.0 / 3);
                row.IsCheckedChanged += delegate
                {
                    if (syncing) return;
                    staged.Set(part, row.Checked);
                    preset = -1;
                    DrawChoices();
                };
                rows[i] = row;
            }

            status = Label("", 28, 486, 408, 42, MainframeTheme.Faint, 34.0 / 3);
            status.Wrap = status.Top = true;
            status.Ellipsis = false;
            Button("Cancel", 252, 532, 86, 28, Close);
            accept = Button("Apply", 348, 532, 88, 28, Apply);
            accept.Accent = MainframeTheme.Cyan; accept.Loud = true;
            Opened += delegate { Fit(Wide, Tall, zoom); presets[0].Focus(); };
            Fit(Wide, Tall, zoom);
            Reset();
        }

        private NeonCaption Label(string text, int x, int y, int width, int height, IBrush brush, double size = MainframeTheme.Size, bool bold = false)
        {
            return Put(Page, new NeonCaption { Text = text, Ink = brush, Size = size, Bold = bold }, x, y, width, height);
        }

        private NeonButton Button(string text, int x, int y, int width, int height, Action action, string name = null)
        {
            NeonButton button = Put(Page, new NeonButton { Text = text }, x, y, width, height, name ?? text);
            button.Click += delegate { Program.Guard(action); };
            return button;
        }

        private static bool SameSaved(LiteChoices first, LiteChoices second)
        {
            return first == null ? second == null : first.Same(second);
        }

        private void Reset()
        {
            before = read().Copy();
            saved = original()?.Copy();
            staged = before.Copy();
            preset = -1;
            DrawChoices();
        }

        internal LiteChoices Staged { get { return staged.Copy(); } }
        internal string Status { get { return status.Text; } }
        internal bool ApplyReady { get { return accept.IsEnabled; } }
        internal void Stage(int pick)
        {
            preset = pick;
            staged = pick == 0 ? (saved ?? before).Copy() : pick == 1 ? before.Light() : new LiteChoices();
            DrawChoices();
        }

        private void DrawChoices()
        {
            syncing = true;
            try
            {
                for (int i = 0; i < rows.Length; i++) rows[i].Checked = staged.Has(LiteChoices.Parts[i]);
                for (int i = 0; i < presets.Length; i++)
                {
                    presets[i].Picked = i == preset;
                    presets[i].InvalidateVisual();
                }
            }
            finally { syncing = false; }
            accept.IsEnabled = !staged.Same(before) || preset == 0 && saved != null;
            Say(staged.Changes(before));
        }

        private void Say(string line)
        {
            status.Text = line;
            AutomationProperties.SetName(status, line);
        }

        internal void Apply()
        {
            if (!before.Same(read()) || !SameSaved(saved, original()))
            {
                Reset();
                Say("Settings changed while this was open. Review them and choose again.");
                return;
            }
            if (!accept.IsEnabled) return;
            string problem = apply(staged.Copy(), preset == 0);
            if (problem == null) Close();
            else { Reset(); Say(problem); }
        }

        internal string TextProblems()
        {
            foreach (Control control in Page.Children)
            {
                string wrong = control is NeonCaption caption ? caption.TextFits() : control is NeonButton button ? button.TextFits() : control is NeonSwitch toggle ? toggle.TextFits() : null;
                if (wrong != null) return wrong;
            }
            return null;
        }

        private sealed class LiteMark : Control
        {
            private static readonly Geometry[] paths =
            {
                Geometry.Parse("M9 1 3 9H7L6 16 13 7H9Z"),
                Geometry.Parse("M2 3H15V14H2Z M7 5 11 8.5 7 12Z"),
                Geometry.Parse("M8.5 1 15 4.5V12.5L8.5 16 2 12.5V4.5Z M8.5 5V12 M5 8.5H12"),
                Geometry.Parse("M5 6 9 3V14L5 11H2V6Z M12 6Q16 8.5 12 11"),
                Geometry.Parse("M1 8.5Q8.5 -1 16 8.5 8.5 18 1 8.5Z M11 8.5A2.5 2.5 0 1 1 6 8.5 2.5 2.5 0 1 1 11 8.5Z"),
                Geometry.Parse("M2 12H5L8 5 11 12H15 M12 9 15 12 12 15"),
                Geometry.Parse("M8.5 1A7.5 7.5 0 1 1 8.5 16 7.5 7.5 0 1 1 8.5 1Z M1 8.5H16 M8.5 1Q3 8.5 8.5 16 14 8.5 8.5 1Z")
            };

            private readonly int at;
            internal LiteMark(int at) { this.at = at; }
            public override void Render(DrawingContext context)
            {
                context.DrawGeometry(null, new Pen(MainframeTheme.Faint, 1.25), paths[at]);
            }
        }
    }
}
