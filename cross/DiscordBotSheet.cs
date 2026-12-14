using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        internal DiscordBotSheet DiscordSheet { get; private set; }

        internal void OpenDiscordBot()
        {
            if (!DiscordCompanion.Included) return;
            if (DiscordSheet != null) { DiscordSheet.WindowState = WindowState.Normal; DiscordSheet.Activate(); return; }
            DiscordSheet = new DiscordBotSheet(pet);
            DiscordSheet.Closed += delegate { DiscordSheet = null; };
            ShowSheet(DiscordSheet);
        }
    }

    internal sealed class DiscordBotSheet : MainframeWindow
    {
        internal const int Wide = 620, Tall = 568;
        private readonly DiscordCompanion bot;
        private readonly NeonEntry token;
        private readonly NeonButton connect, invite, forget, stop;
        private readonly NeonCaption status;
        private readonly DispatcherTimer update = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };

        internal DiscordBotSheet(Pet pet) : base("Discord Bot")
        {
            bot = pet.DiscordBot;
            Steered = true;
            FitsScreen = true;
            ShowInTaskbar = false;
            double zoom = Pet.FrameSize(pet.Saved.MainframeSize) == 0 ? 1 : pet.Saved.MainframeSize / 100.0;
            Label("DISCORD BOT >", 24, 15, 340, 30, MainframeTheme.Rose, 20, true).Display = true;
            Button("", Wide - 50, 20, 26, 22, Close, "Close").Glyph = 2;
            Put(Page, new DiscordArtwork(), 24, 62, 182, 155, "Capri on the Discord logo");
            Label("Bring Capri into your server", 224, 70, 370, 32, MainframeTheme.White, 20, true).Display = true;
            Words("She joins as your own bot and uses the model and voice selected in Mainframe.", 224, 111, 372, 46, MainframeTheme.White);
            Label("The bot runs while Capri is open on this PC.", 224, 164, 370, 21, MainframeTheme.Faint, 34.0 / 3);
            Label("CREATE A BOT", 24, 223, 272, 22, MainframeTheme.Cyan, MainframeTheme.Size, true);
            Words("Create an application, enable Server Install, and copy the token from its Bot tab.", 24, 250, 274, 43, MainframeTheme.White);
            Button("Discord Developer Portal", 24, 300, 174, 27, delegate { Open(DiscordCompanion.Portal); });
            Button("Privacy", 206, 300, 90, 27, delegate { Open(DiscordCompanion.PrivacyPage); });
            Label("TALK IN DISCORD", 322, 223, 274, 22, MainframeTheme.Cyan, MainframeTheme.Size, true);
            Words("Add the bot, join a server voice channel, and say “Join my Discord call” to Capri.", 322, 250, 274, 44, MainframeTheme.White);
            Words("Ask her to wait for her name. Say “Capri, join in again” to bring her back into the conversation.", 322, 298, 274, 42, MainframeTheme.Faint);
            Label("BOT TOKEN", 24, 345, 124, 20, MainframeTheme.White, MainframeTheme.Size, true);
            token = Put(Page, new NeonEntry("Paste from Discord", true), 24, 369, 370, 28, "Discord bot token");
            connect = Button("Connect bot", 406, 369, 190, 28, delegate
            {
                string value = token.Box.Text ?? "";
                token.Box.Text = "";
                bot.Connect(value);
                Fill();
            });
            connect.Accent = MainframeTheme.Cyan;
            connect.Loud = true;
            Label("Saved on this PC in a file only you can read.", 24, 406, 369, 21, MainframeTheme.Faint, 34.0 / 3);
            Button("Install Node.js", 426, 405, 170, 24, delegate { Open(DiscordCompanion.NodeDownload); });
            Label("Node.js 22.12 or newer. The first connection installs the voice helper.", 24, 434, 572, 21, MainframeTheme.Faint, 34.0 / 3);
            status = Words("", 24, 466, 572, 38, MainframeTheme.White);
            AutomationProperties.SetName(status, "Discord bot connection status");
            invite = Button("Add to server", 24, 518, 176, 28, delegate { string url = bot.Snapshot().Invite; if (url != null) Open(url); });
            invite.Accent = MainframeTheme.Cyan;
            stop = Button("Stop bot", 222, 518, 176, 28, delegate { bot.Stop(); Fill(); });
            forget = Button("Forget token", 420, 518, 176, 28, delegate { bot.Stop(true); Fill(); });
            token.Box.TextChanged += delegate { Fill(); };
            update.Tick += delegate { Program.Guard(Fill); };
            Opened += delegate { Fit(Wide, Tall, zoom); Fill(); update.Start(); };
            Closed += delegate { update.Stop(); };
            Fill();
            Fit(Wide, Tall, zoom);
        }

        private NeonCaption Label(string text, int x, int y, int width, int height, IBrush brush, double size = MainframeTheme.Size, bool bold = false)
        {
            return Put(Page, new NeonCaption { Text = text, Ink = brush, Size = size, Bold = bold }, x, y, width, height);
        }

        private NeonCaption Words(string text, int x, int y, int width, int height, IBrush brush)
        {
            NeonCaption words = Label(text, x, y, width, height, brush);
            words.Wrap = words.Top = true;
            return words;
        }

        private NeonButton Button(string text, int x, int y, int width, int height, Action action, string name = null)
        {
            NeonButton button = Put(Page, new NeonButton { Text = text }, x, y, width, height, name ?? text);
            button.Click += delegate { Program.Guard(action); };
            return button;
        }

        internal string Status { get { return status.Text; } }

        private void Fill()
        {
            DiscordCompanion.View view = bot.Snapshot();
            status.Ink = view.Problem ? MainframeTheme.Rose : MainframeTheme.Cyan;
            status.Text = view.Status;
            status.InvalidateVisual();
            token.IsEnabled = connect.IsEnabled = !view.Running;
            connect.Text = view.Saved && string.IsNullOrEmpty(token.Box.Text) ? "Use saved token" : "Connect bot";
            invite.IsEnabled = view.Invite != null;
            stop.IsEnabled = view.Running;
            forget.IsEnabled = view.Saved;
        }

        private void Open(string url) { if (Program.Smoke == null) Pet.Browse(url); }
    }

    internal sealed class DiscordArtwork : Control
    {
        private static readonly Avalonia.Media.Imaging.Bitmap Perch = Load();

        private static Avalonia.Media.Imaging.Bitmap Load()
        {
            using (System.IO.Stream art = typeof(DiscordArtwork).Assembly.GetManifestResourceStream("Capri.Her.capri-perch.png"))
                return art == null ? null : new Avalonia.Media.Imaging.Bitmap(art);
        }

        public override void Render(DrawingContext context)
        {
            double scale = Bounds.Width / 182.0;
            Rect logo = new Rect(38 * scale, 86 * scale, 108 * scale, 81 * scale);
            context.DrawRectangle(new SolidColorBrush(Color.Parse("#5865F2")), null, logo, 18 * scale, 18 * scale);
            Pen eye = new Pen(Brushes.White, 0);
            context.DrawEllipse(Brushes.White, eye, new Point(logo.X + logo.Width * 0.36, logo.Y + logo.Height * 0.55), 8 * scale, 9 * scale);
            context.DrawEllipse(Brushes.White, eye, new Point(logo.X + logo.Width * 0.64, logo.Y + logo.Height * 0.55), 8 * scale, 9 * scale);
            if (Perch != null && CompanionPack.Active == null) context.DrawImage(Perch, new Rect(29 * scale, 1 * scale, 139 * scale, 139 * scale));
        }
    }
}
