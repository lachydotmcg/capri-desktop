using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember] internal int CommentPace, CommentPaceWas;
        [DataMember] internal bool NoReactions, ClipMoments, NoGameSounds;
    }

    internal sealed class ReactionFeed : Window
    {
        internal const int Most = 4, Stay = 4000;
        private readonly StackPanel lines = new StackPanel { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        private readonly List<KeyValuePair<Border, long>> shown = new List<KeyValuePair<Border, long>>();
        private readonly DispatcherTimer fade = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };

        internal ReactionFeed()
        {
            Title = "Capri reactions";
            NativeSurface.Register(this, NativeSurfaceRole.Passive, false);
            SystemDecorations = SystemDecorations.None;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            Topmost = true;
            CanResize = false;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            Width = 360;
            Height = 260;
            Content = lines;
            Opened += delegate { if (X11Through.Ready) try { X11Through.Through(this, true); } catch (Exception) { } };
            fade.Tick += delegate { Fade(); };
        }

        internal void Place(PixelRect game, double scale)
        {
            int w = (int)(Width * scale), h = (int)(Height * scale);
            Position = new PixelPoint(game.Right - w - (int)(24 * scale), game.Y + game.Height / 3);
        }

        internal void Add(string line, bool brain)
        {
            Border plate = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(220, 11, 10, 17)),
                BorderBrush = new SolidColorBrush(brain ? Color.FromRgb(94, 240, 246) : Color.FromRgb(255, 95, 88)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 6),
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = new TextBlock { Text = line, Foreground = new SolidColorBrush(Color.FromRgb(238, 241, 246)), FontSize = 15, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap, MaxWidth = 320 }
            };
            lines.Children.Add(plate);
            shown.Add(new KeyValuePair<Border, long>(plate, Environment.TickCount64));
            while (shown.Count > Most) { lines.Children.Remove(shown[0].Key); shown.RemoveAt(0); }
            if (!IsVisible) Show();
            fade.Start();
        }

        internal void Clear()
        {
            lines.Children.Clear();
            shown.Clear();
            fade.Stop();
            Hide();
        }

        private void Fade()
        {
            long now = Environment.TickCount64;
            for (int i = shown.Count - 1; i >= 0; i--)
            {
                long age = now - shown[i].Value;
                if (age >= Stay) { lines.Children.Remove(shown[i].Key); shown.RemoveAt(i); }
                else if (age > Stay - 600) shown[i].Key.Opacity = (Stay - age) / 600.0;
            }
            if (shown.Count == 0) { fade.Stop(); Hide(); }
        }
    }

    internal sealed partial class Pet
    {
        private Thread gameWatch;
        private int gameTicket;
        private bool gamingAsked;
        private PixelRect reactionGame;
        private ReactionFeed feed;
        private int reactTurn;

        internal int CommentPace { get { return Math.Max(0, Math.Min(2, Saved.CommentPace)); } }

        internal int CommentPaceBack { get { return Saved.CommentPaceWas == Commentary.Chatty ? Commentary.Chatty : Commentary.Events; } }

        internal bool ReactionsOn { get { return !Saved.NoReactions; } }

        internal bool GameSoundsOn { get { return !Saved.NoGameSounds; } }

        internal bool GamingOn { get { return CommentPace != Commentary.Off && (gamingAsked || reactionGame.Width > 0); } }

        internal bool GamingWanted { get { return GamingOn || CommentPace != Commentary.Off; } }

        private void SetUpGaming()
        {
            AddCrossSetting("game_comments", "live_reactions", "gaming_mode", "save_big_moments");
            AddLinuxTool("gaming_mode");
            Func<string> minecraft = Hands.GameOpen;
            Hands.GameOpen = delegate
            {
                string known = minecraft == null ? null : minecraft();
                if (known != null) return known;
                LinuxGame game = LinuxGames.Front();
                return game == null ? null : game.Title;
            };
            Hands.GamingMode = delegate(string action) { return Dispatcher.UIThread.CheckAccess() ? GamingMode(action) : Dispatcher.UIThread.Invoke(() => GamingMode(action)); };
            Commentary.Pace = CommentPace;
            Commentary.Shrink = LinuxGames.Shrink;
            Commentary.Game = delegate { LinuxGame game = LinuxGames.Front(); return game == null || PersonalSettings.Skipped(game.AppId, game.Title) ? null : game.Title; };
            Commentary.Free = CommentFree;
            Commentary.Sees = delegate { return Saved.Watch && Brain.Model != null; };
            Commentary.WatchRevision = delegate { return Volatile.Read(ref gameTicket); };
            Commentary.See = delegate(string system, string ask, byte[][] frames) { return Brain.Quick(system, ask, 120, frames); };
            Commentary.Speak = delegate(string line, string kind, GameMood mood, int? watch) { Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { if (!watch.HasValue || watch.Value == Volatile.Read(ref gameTicket)) CommentSay(line, kind); }); }); };
            Commentary.Moments = delegate { return Saved.ClipMoments && Saved.ClipGames; };
            Commentary.Hears = delegate { return GameSoundsOn; };
            Commentary.Keep = delegate
            {
                ClipBuffer buffer = clips;
                if (buffer == null) return "Clip my games is off.";
                string result = buffer.Clip(0);
                return result != null && result.StartsWith("Saved ", StringComparison.Ordinal) ? null : result;
            };
            Reactions.On = delegate { return !Saved.NoReactions && !quitting && !Asleep && !napAsked && !napping && !away; };
            Reactions.Show = delegate(string line, bool brain, string source, int? watch) { Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { ReactionShow(line, brain, watch); }); }); };
            Reactions.Ask = delegate(string system, string ask) { return Brain.Quick(system, ask, 60); };
            if (Program.Smoke != null) return;
            Commentary.Start();
            gameWatch = new Thread(GameWatching) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Capri game watch" };
            gameWatch.Start();
        }

        private bool CommentFree()
        {
            if (Hushed || away || quitting || Talk.Typing || Listening) return false;
            if (Talk.Aloud || SpeechAudio.Busy || Talk.Thinks) return false;
            return true;
        }

        private void CommentSay(string line, string kind)
        {
            string game = Commentary.Game();
            if (game == null || !Computer.ScreenNames(line, game)) return;
            if (Reactions.Running) { Reactions.Post(line, true, "Game screen"); return; }
            if (!CommentFree()) return;
            Blurt("(game: " + kind + ")", line);
        }

        private void ReactionShow(string line, bool brain, int? watch)
        {
            if (quitting || !Reactions.Running || !Reactions.Current(watch) || reactionGame.Width <= 0) return;
            if (feed == null) feed = new ReactionFeed();
            Screen screen = Screens.ScreenFromPoint(reactionGame.Center) ?? Screens.Primary;
            feed.Place(reactionGame, screen == null ? 1 : screen.Scaling);
            feed.Add(line, brain);
            if (!Talk.Aloud && !SpeechAudio.Busy && !Hushed && Speaks && Reactions.Voice(Reactions.Clock())) Speak(line);
        }

        private void Speak(string line)
        {
            ISpeaker speaker = Speaker;
            if (speaker == null) return;
            int speechTicket = speechGeneration, turn = ++reactTurn;
            string words = Voice.Spoken(line);
            ThreadPool.QueueUserWorkItem(delegate
            {
                byte[] wav;
                try
                {
                    byte[] said = speaker.Speak(words);
                    wav = speaker is OwnedSpeaker ? said : VoiceFx.Styled(said, words);
                }
                catch (Exception) { return; }
                Dispatcher.UIThread.Post(delegate
                {
                    if (wav == null || turn != reactTurn || !SpeechCurrent(speaker, speechTicket) || Talk.Aloud || SpeechAudio.Busy || Saved.NoReactions) return;
                    voice.Play(wav);
                });
            });
        }

        internal string GamingMode(string action)
        {
            if (action == "on")
            {
                if (CommentPace == Commentary.Off) return Hands.GamingNeedsComments;
                gamingAsked = true;
                return LinuxGames.Front() == null ? "Gaming Mode on. I'll watch your game once it's in front." : "Gaming Mode on. I'm watching your game.";
            }
            if (action == "off")
            {
                bool wanted = GamingWanted;
                gamingAsked = false;
                bool dropped = CommentPace != Commentary.Off;
                if (dropped) SetCommentPace(Commentary.Off);
                if (feed != null) feed.Clear();
                return wanted ? "Gaming Mode off." + (dropped ? " Game comments are off too." : "") : "Gaming Mode is already off.";
            }
            return "My HUD isn't up right now.";
        }

        internal void SetCommentPace(int pace)
        {
            Saved.CommentPace = Math.Max(0, Math.Min(2, pace));
            if (Saved.CommentPace > 0) Saved.CommentPaceWas = Saved.CommentPace;
            Commentary.Pace = Saved.CommentPace;
            if (Saved.CommentPace == Commentary.Off) { gamingAsked = false; if (feed != null) feed.Clear(); }
            Save();
        }

        internal void SetReactions(bool on)
        {
            Saved.NoReactions = !on;
            if (!on) { ++reactTurn; if (feed != null) feed.Clear(); }
            Save();
        }

        internal void SetClipMoments(bool on)
        {
            Saved.ClipMoments = on;
            Save();
        }

        private void GameWatching()
        {
            GameSense sense = new GameSense();
            LinuxGameEars ears = null;
            string watched = null;
            SKBitmap before = null, after = null;
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            Action<string> noticed = delegate(string kind)
            {
                int at = Volatile.Read(ref gameTicket);
                bool see = Saved.Watch;
                byte[] was = see ? LinuxGames.Jpeg(before, 1280) : null, now = see ? LinuxGames.Jpeg(after, 1280) : null;
                Commentary.Moment(kind, null, was, now, was != null || now != null ? (int?)at : null);
            };
            sense.Noticed += delegate(string kind, double strength) { noticed(kind == "hurt" || kind == "bar_drop" ? "hit" : kind == "cut" ? "scene" : kind); };
            while (!quitting)
            {
                try
                {
                    Commentary.Pace = CommentPace;
                    LinuxGame game = CommentPace != Commentary.Off ? LinuxGames.Front() : null;
                    if (game != null && PersonalSettings.Skipped(game.AppId, game.Title)) game = null;
                    if (game == null)
                    {
                        if (watched != null)
                        {
                            watched = null;
                            Interlocked.Increment(ref gameTicket);
                            sense.Reset();
                            if (ears != null) { ears.Dispose(); ears = null; }
                            if (before != null) { before.Dispose(); before = null; }
                            if (after != null) { after.Dispose(); after = null; }
                            reactionGame = default(PixelRect);
                            Dispatcher.UIThread.Post(delegate { if (feed != null) feed.Clear(); });
                        }
                        Thread.Sleep(1000);
                        continue;
                    }
                    if (watched != game.Address)
                    {
                        watched = game.Address;
                        Interlocked.Increment(ref gameTicket);
                        sense.Reset();
                        if (ears != null) ears.Dispose();
                        ears = new LinuxGameEars();
                        ears.Loud += delegate { if (GameSoundsOn) noticed("sound"); };
                        ears.Start(LinuxGames.StreamOf(game.Pid));
                    }
                    reactionGame = new PixelRect(game.X, game.Y, game.Width, game.Height);
                    SKBitmap frame = LinuxGames.Grab(game, 640);
                    if (frame != null)
                    {
                        if (before != null) before.Dispose();
                        before = after;
                        after = frame;
                        int width = 160, height = Math.Max(1, frame.Height * 160 / Math.Max(1, frame.Width));
                        byte[] small = LinuxGames.Bgra(frame, width, height);
                        if (small != null) sense.Feed(small, width, height, clock.Elapsed.TotalSeconds);
                    }
                }
                catch (Exception error) { Brain.Log("game watch", -1, error.GetType().Name + ": " + error.Message); Thread.Sleep(1000); }
                Thread.Sleep(250);
            }
            if (ears != null) ears.Dispose();
        }

        internal void GamingChecks(List<string> checks)
        {
            if (!LinuxGames.IsGame("steam_app_1091500", "Cyberpunk 2077", 0) || !LinuxGames.IsGame("Minecraft* 1.21", "Minecraft 1.21", 0) || LinuxGames.IsGame("firefox", "Minecraft wiki", 2) || LinuxGames.IsGame("steam", "Steam", 0) || !LinuxGames.IsGame("game.x86_64", "Some Game", 2))
                throw new Exception("Her Linux game finder picked the wrong windows.");
            byte[] ppm = System.Text.Encoding.ASCII.GetBytes("P6\n2 1\n255\n");
            byte[] pixels = { 255, 0, 0, 0, 0, 255 };
            byte[] all = new byte[ppm.Length + pixels.Length];
            Buffer.BlockCopy(ppm, 0, all, 0, ppm.Length);
            Buffer.BlockCopy(pixels, 0, all, ppm.Length, pixels.Length);
            using (SkiaSharp.SKBitmap frame = LinuxGames.Ppm(all))
                if (frame == null || frame.Width != 2 || frame.GetPixel(0, 0).Red != 255 || frame.GetPixel(1, 0).Blue != 255) throw new Exception("Her game frames came out wrong.");
            LinuxGameEars ears = new LinuxGameEars();
            int loud = 0;
            ears.Loud += delegate { loud++; };
            for (int i = 0; i < 20; i++) ears.Hear(0.01, i * 0.03);
            ears.Hear(0.9, 0.7);
            if (loud != 1) throw new Exception("A burst of game sound wasn't heard once.");
            int pace = CommentPace;
            try
            {
                SetCommentPace(Commentary.Off);
                if (GamingMode("on") != Hands.GamingNeedsComments) throw new Exception("Gaming Mode started with comments off.");
                SetSetting("game_comments", true);
                if (CommentPace != Commentary.Events || SettingOn("gaming_mode") != true) throw new Exception("Game comments didn't come back on Events only.");
                if (!GamingMode("off").Contains("Game comments are off too") || CommentPace != Commentary.Off) throw new Exception("Gaming Mode off left comments on.");
            }
            finally { SetCommentPace(pace); }
            checks.Add("PASS Gaming Mode on Linux: Steam and known games found, browsers and launchers left alone, frames and game sound read, and comments, reactions and Gaming Mode switched like Windows");
        }
    }
}
