using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed class CallLevels : Control
    {
        internal double You, App, Her;
        internal string AppName = "APP";

        public override void Render(DrawingContext context)
        {
            string[] names = { "YOU", AppName, CallInk.Her };
            double[] levels = { You, App, Her };
            IBrush[] inks = { MainframeTheme.White, MainframeTheme.Cyan, MainframeTheme.Rose };
            double row = Bounds.Height / 3;
            for (int i = 0; i < 3; i++)
            {
                double y = i * row;
                MainframeTheme.Write(context, names[i], new Rect(0, y, 90, row), MainframeTheme.Faint, 34.0 / 3, true);
                Rect track = new Rect(96, y + row / 2 - 3, Math.Max(1, Bounds.Width - 96), 6);
                context.DrawRectangle(MainframeTheme.Field, null, track);
                double fill = Math.Max(0, Math.Min(1, Math.Sqrt(levels[i] * 8)));
                context.DrawRectangle(inks[i], null, new Rect(track.X, track.Y, track.Width * fill, track.Height));
            }
        }
    }

    internal sealed class CallPanelWindow : MainframeWindow
    {
        internal const int Wide = 400, Tall = 318;
        private readonly Pet pet;
        private readonly NeonCaption status, note, who, said;
        private readonly NeonButton app, hear, captions, end;
        private readonly CallLevels levels;
        private readonly DispatcherTimer ticks = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };

        internal CallPanelWindow(Pet owner) : base("Call mode")
        {
            pet = owner;
            Steered = true;
            ShowInTaskbar = false;
            Put(Page, new NeonCaption { Text = "CALL MODE", Ink = MainframeTheme.Rose, Size = 20, Bold = true, Display = true }, 20, 12, 220, 30);
            Key("", Wide - 46, 16, 26, 22, Close, "Hide the call panel").Glyph = 2;
            status = Put(Page, new NeonCaption { Ink = MainframeTheme.Cyan, Bold = true }, 22, 48, 356, 20);
            app = Key("Auto ▾", 22, 76, 170, 28, PickApp, "Call app");
            hear = Key("", 198, 76, 180, 28, pet.ToggleCallApp, "Hear the call app");
            levels = Put(Page, new CallLevels(), 22, 114, 356, 66, "Call levels");
            who = Put(Page, new NeonCaption { Ink = MainframeTheme.Faint, Size = 34.0 / 3, Bold = true }, 22, 188, 356, 16);
            said = Put(Page, new NeonCaption { Ink = MainframeTheme.White, Wrap = true, Top = true }, 22, 206, 356, 44);
            note = Put(Page, new NeonCaption { Ink = MainframeTheme.Rose, Size = 34.0 / 3, Wrap = true, Top = true }, 22, 252, 356, 22);
            captions = Key("", 22, 280, 150, 28, pet.ToggleCallCaptions, "Captions");
            end = Key("End call", 278, 280, 100, 28, pet.PressCallMode, "End call mode");
            end.Accent = MainframeTheme.Rose;
            end.Loud = true;
            ticks.Tick += delegate { Program.Guard(Refresh); };
            Opened += delegate { Fit(Wide, Tall, 1); ticks.Start(); Refresh(); };
            Closed += delegate { ticks.Stop(); };
            Fit(Wide, Tall, 1);
        }

        private NeonButton Key(string text, int x, int y, int width, int height, Action action, string name)
        {
            NeonButton button = Put(Page, new NeonButton { Text = text }, x, y, width, height, name);
            button.Click += delegate { Program.Guard(action); };
            return button;
        }

        internal string StatusText { get { return status.Text; } }
        internal string Caption { get { return said.Text; } }

        internal void Refresh()
        {
            CallApp current = CallApps.Current;
            TimeSpan length = pet.CallLength;
            status.Text = pet.CallStatus + " · " + ((int)length.TotalMinutes).ToString(CultureInfo.InvariantCulture) + ":" + length.Seconds.ToString("00", CultureInfo.InvariantCulture) + (pet.CallAnswers > 0 ? " · " + pet.CallAnswers + (pet.CallAnswers == 1 ? " answer" : " answers") : "");
            app.Text = (pet.CallAppChoice == "Auto" ? "Auto · " + current.Label : current.Label) + " ▾";
            hear.Text = pet.Saved.CallDiscordOff ? "Hear " + current.Label + ": off" : "Hear " + current.Label + ": on";
            captions.Text = pet.Saved.CallCaptionsOff ? "Captions: off" : "Captions: on";
            levels.You = pet.CallYouLevel;
            levels.App = pet.CallAppLevel;
            levels.Her = SpeechAudio.Busy ? 0.08 : 0;
            levels.AppName = current.Caption.Length > 10 ? current.Caption.Substring(0, 10) : current.Caption;
            string speaker = pet.CallWho, words = pet.CallSaidNow;
            who.Text = speaker ?? "";
            said.Text = words ?? (pet.Saved.CallCaptionsOff ? "" : "Say Capri to ask me anything.");
            note.Text = pet.CallNote ?? "";
            foreach (Control control in new Control[] { status, app, hear, captions, who, said, note, levels }) control.InvalidateVisual();
        }

        private void PickApp()
        {
            ContextMenu menu = new ContextMenu { Background = MainframeTheme.Ground, Foreground = MainframeTheme.White, BorderBrush = MainframeTheme.Brim, BorderThickness = new Thickness(1), FontFamily = MainframeTheme.Text, FontSize = MainframeTheme.Size };
            MainframeTheme.ConfigureMenu(menu);
            List<KeyValuePair<string, string>> choices = new List<KeyValuePair<string, string>>();
            foreach (string choice in CallApps.Choices) choices.Add(new KeyValuePair<string, string>(choice, null));
            foreach (CallApp other in CallApps.Last) choices.Add(new KeyValuePair<string, string>(other.Choice, other.Name));
            foreach (KeyValuePair<string, string> choice in choices)
            {
                KeyValuePair<string, string> picked = choice;
                CallApp known = CallApps.Get(choice.Key);
                MenuItem item = new MenuItem { Header = choice.Value ?? (known == null ? "Auto" : known.Choice), ToggleType = MenuItemToggleType.Radio, IsChecked = pet.CallAppChoice == choice.Key };
                item.Click += delegate { Program.Guard(delegate { pet.ChooseCallApp(picked.Key, picked.Value); Refresh(); }); };
                menu.Items.Add(item);
            }
            menu.Open(app);
            Task.Run(delegate { try { CallApps.Look(); } catch (Exception) { } });
        }
    }
}
