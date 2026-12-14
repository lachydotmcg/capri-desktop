using System;
using System.Collections.Generic;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        internal ExtrasSheet Extras { get; private set; }

        internal void ShowExtras()
        {
            if (Extras != null) { Extras.Sync(); Extras.WindowState = WindowState.Normal; Extras.Activate(); return; }
            Extras = new ExtrasSheet(pet);
            Extras.Closed += delegate { Extras = null; };
            ShowSheet(Extras);
        }
    }

    internal sealed class ExtrasSheet : MainframeWindow
    {
        internal const int Wide = 600, Tall = 366;
        private readonly Pet pet;
        private readonly NeonSwitch[] toggles = new NeonSwitch[4];
        private bool syncing;

        internal ExtrasSheet(Pet owner) : base("Extras")
        {
            pet = owner;
            Steered = true;
            FitsScreen = true;
            ShowInTaskbar = false;
            double zoom = Pet.FrameSize(pet.Saved.MainframeSize) == 0 ? 1 : pet.Saved.MainframeSize / 100.0;
            Put(Page, new NeonCaption { Text = "EXTRAS >", Ink = MainframeTheme.Rose, Size = 20, Bold = true, Display = true }, 24, 15, 300, 29);
            NeonButton shut = Put(Page, new NeonButton { Glyph = 2 }, Wide - 54, 20, 26, 22, "Close");
            shut.Click += delegate { Close(); };
            Put(Page, new NeonCaption { Text = "These start off. Turn on what you want. They're all in Settings too.", Ink = MainframeTheme.Faint, Size = 34.0 / 3 }, 28, 52, 544, 18);
            Extra(0, "Watch my screen", "She glances at your screen and comments. Costs a little on a paid brain.", delegate(bool on) { pet.SetWatch(on); });
            Extra(1, "Comment on my games", "She talks about your game as you play. Costs a little on a paid brain.", delegate(bool on) { pet.SetCommentPace(on ? 2 : 0); });
            Extra(2, "Clip my games", "Keeps the last two minutes of your game in memory. Say clip that to save it.", pet.SetClips);
            Extra(3, "Listen for Capri", "She keeps listening. Say her name, then just talk.", pet.SetNameListening);
            NeonButton done = Put(Page, new NeonButton { Text = "Done", Accent = MainframeTheme.Cyan, Loud = true }, Wide - 128, Tall - 44, 100, 26, "Done");
            done.Click += delegate { Close(); };
            Sync();
            Opened += delegate { Fit(Wide, Tall, zoom); };
            Fit(Wide, Tall, zoom);
        }

        private void Extra(int row, string name, string line, Action<bool> changed)
        {
            int y = 84 + 58 * row;
            NeonSwitch box = Put(Page, new NeonSwitch { Text = name, Switch = 96 }, 28, y, Wide - 56, 22, name);
            AutomationProperties.SetHelpText(box, line);
            box.IsCheckedChanged += delegate { if (!syncing) Program.Guard(delegate { changed(box.Checked); Sync(); }); };
            toggles[row] = box;
            Put(Page, new NeonCaption { Text = line, Ink = MainframeTheme.Faint, Size = 34.0 / 3 }, 28, y + 24, Wide - 56, 18);
        }

        internal void Sync()
        {
            syncing = true;
            try
            {
                toggles[0].Checked = pet.Saved.Watch;
                toggles[1].Checked = pet.CommentPace == Commentary.Chatty;
                toggles[2].Checked = pet.ClipsOn;
                toggles[3].Checked = pet.NameListeningEnabled;
            }
            finally { syncing = false; }
        }

        internal string Showing
        {
            get
            {
                System.Text.StringBuilder bits = new System.Text.StringBuilder();
                foreach (NeonSwitch box in toggles) bits.Append(box.Checked ? '1' : '0');
                return bits.ToString();
            }
        }

        internal void Flip(int row) { toggles[row].Checked = !toggles[row].Checked; }
    }
}
