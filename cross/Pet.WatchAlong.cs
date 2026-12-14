using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember] internal int WatchMemory;
    }

    internal sealed class LinuxWatching : IDisposable
    {
        internal readonly List<string> Lines = new List<string>();
        internal readonly Queue<string> Folds = new Queue<string>();
        internal int Limit = LinuxWatchAlong.DefaultLines;
        internal byte[] Picture, Print;
        internal string Title, Address, Notice, LastProblem;
        internal double PictureAt, AskAt, MovedAt, ScrollAt;
        internal bool Thinking, Scrolling, CanHear;
        internal int Scrolls;
        internal Func<short[], string> Recognize;
        internal Func<bool> Paused = delegate { return false; };
        internal Action<string> Heard;
        private Process tap;
        private volatile bool stopped;
        private long sounded = Stopwatch.GetTimestamp();

        internal string Text { get { lock (Lines) return string.Join("\n", Lines.ToArray()); } }

        internal int Count { get { lock (Lines) return Lines.Count; } }

        internal double QuietFor { get { return (Stopwatch.GetTimestamp() - Interlocked.Read(ref sounded)) / (double)Stopwatch.Frequency; } }

        internal string Add(string line)
        {
            line = (line ?? "").Trim();
            if (line.Length == 0) return null;
            lock (Lines)
            {
                Lines.Add(line);
                return Fold();
            }
        }

        internal string Fold()
        {
            lock (Lines)
            {
                if (Lines.Count < Math.Max(2, Limit)) return null;
                int count = Lines.Count / 2;
                string folded = string.Join("\n", Lines.GetRange(0, count).ToArray());
                Lines.RemoveRange(0, count);
                return folded;
            }
        }

        internal void Start()
        {
            ProcessStartInfo info = SpeechAudio.Start("parec", new[] { "--raw", "--format=s16le", "--rate=16000", "--channels=1", "--latency-msec=50", "--client-name=Capri watch-along", "--device=@DEFAULT_MONITOR@" });
            info.RedirectStandardOutput = true;
            try { tap = Process.Start(info); }
            catch (Exception) { tap = null; }
            if (tap == null) return;
            Process started = tap;
            started.StandardError.ReadToEndAsync();
            new Thread(delegate() { Listen(started); }) { IsBackground = true, Name = "Capri watch-along sound" }.Start();
        }

        private void Listen(Process started)
        {
            byte[] chunk = new byte[16000 / 20 * 2];
            List<short> phrase = new List<short>();
            double quietAt = -1, began = -1;
            Stopwatch clock = Stopwatch.StartNew();
            Stream input = started.StandardOutput.BaseStream;
            try
            {
                while (!stopped)
                {
                    int got = 0;
                    while (got < chunk.Length) { int n = input.Read(chunk, got, chunk.Length - got); if (n <= 0) return; got += n; }
                    if (Paused()) { phrase.Clear(); began = -1; continue; }
                    double peak = 0;
                    for (int i = 0; i + 1 < got; i += 2) peak = Math.Max(peak, Math.Abs((short)(chunk[i] | chunk[i + 1] << 8) / 32768.0));
                    double now = clock.Elapsed.TotalSeconds;
                    if (peak >= LinuxWatchAlong.SoundLevel) { Interlocked.Exchange(ref sounded, Stopwatch.GetTimestamp()); quietAt = -1; if (began < 0) began = now; }
                    else if (quietAt < 0) quietAt = now;
                    if (began < 0 || !CanHear) continue;
                    for (int i = 0; i + 1 < got; i += 2) phrase.Add((short)(chunk[i] | chunk[i + 1] << 8));
                    bool gap = quietAt >= 0 && now - quietAt >= LinuxWatchAlong.SoundGap, full = now - began >= LinuxWatchAlong.AudioSeconds;
                    if (!gap && !full) continue;
                    short[] samples = phrase.ToArray();
                    phrase.Clear();
                    began = gap ? -1 : now;
                    if (samples.Length < 16000 / 2) continue;
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        string words = null;
                        try { words = Recognize == null ? null : Recognize(samples); }
                        catch (Exception) { }
                        if (!stopped && !string.IsNullOrWhiteSpace(words)) Heard?.Invoke(words.Trim());
                    });
                }
            }
            catch (Exception) { }
        }

        public void Dispose()
        {
            stopped = true;
            Process started = tap;
            tap = null;
            if (started == null) return;
            try { if (!started.HasExited) started.Kill(); }
            catch (Exception) { }
            started.Dispose();
        }
    }

    internal sealed partial class Pet
    {
        private LinuxWatching watchAlong;
        private DispatcherTimer watchTimer;
        private Ears watchEars;
        private readonly List<string> watchSaid = new List<string>();

        internal int WatchMemoryLines { get { return Saved.WatchMemory >= 2 ? Saved.WatchMemory : LinuxWatchAlong.DefaultLines; } }

        internal bool WatchingAlong { get { return watchAlong != null; } }

        private void SetUpWatchAlong()
        {
            AddCrossSetting("watch_memory");
            AddLinuxTool("watch_along");
            LinuxWatchAlong.Active = delegate { return watchAlong != null; };
            Hands.WatchAlong = delegate(string action) { return Dispatcher.UIThread.CheckAccess() ? WatchWith(action) : Dispatcher.UIThread.Invoke(() => WatchWith(action)); };
            watchEars = new Ears(folder, () => Saved.Ears, () => TheirLanguage);
        }

        internal void SetWatchMemory(int lines)
        {
            Saved.WatchMemory = lines;
            if (watchAlong != null)
            {
                watchAlong.Limit = WatchMemoryLines;
                string folded;
                while ((folded = watchAlong.Fold()) != null) watchAlong.Folds.Enqueue(folded);
            }
            Save();
        }

        internal string WatchWith(string action)
        {
            if (action == "stop")
            {
                bool wasScrolling = watchAlong != null && watchAlong.Scrolling;
                bool was = EndWatchAlong();
                return wasScrolling ? "Done scrolling. that was a lot of videos." : was ? "Done watching with you." : "I wasn't watching anything with you.";
            }
            if (holoCall != null && Saved.CallMode) return "Turn call mode off before watching PC audio with me.";
            if (action == "scroll") return ScrollForThem();
            if (watchAlong != null) return "I'm watching with you.";
            StopExplore();
            LinuxWatching watching = NewWatching();
            watchAlong = watching;
            watching.Start();
            StartWatchTimer();
            bool blind = Brain.Model == null;
            string missing = blind ? LinuxWatchAlong.NoEyes : "";
            if (!watching.CanHear) missing += (missing.Length == 0 ? "" : " ") + (blind ? "My speech recognition isn't installed either. Get my free ears under Mainframe > VOICE." : LinuxWatchAlong.NoEars);
            return missing.Length == 0 ? "I'm watching with you. Tell me when we're done." : "I'm here with you. " + missing;
        }

        private LinuxWatching NewWatching()
        {
            double now = Now;
            LinuxWatching watching = new LinuxWatching { Limit = WatchMemoryLines, MovedAt = now, AskAt = now + LinuxWatchAlong.AskSeconds, CanHear = HearingInstalled() };
            Ears ears = watchEars;
            watching.Recognize = delegate(short[] samples) { return ears.Text(samples, CancellationToken.None).GetAwaiter().GetResult(); };
            watching.Paused = delegate { return SpeechAudio.Busy || Listening; };
            watching.Heard = delegate(string line) { Dispatcher.UIThread.Post(delegate { if (watchAlong == watching) { string folded = watching.Add(line); if (folded != null) watching.Folds.Enqueue(folded); } }); };
            return watching;
        }

        private void StartWatchTimer()
        {
            if (watchTimer == null)
            {
                watchTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                watchTimer.Tick += delegate { Program.Guard(CheckWatchAlong); };
            }
            watchTimer.Start();
        }

        private bool EndWatchAlong()
        {
            LinuxWatching ending = watchAlong;
            watchAlong = null;
            if (watchTimer != null) watchTimer.Stop();
            if (ending == null) return false;
            ending.Dispose();
            return true;
        }

        private string ScrollForThem()
        {
            ExplorePage page = FrontPage();
            if (page == null || !BrowserApp(page.AppId) || !System.Text.RegularExpressions.Regex.IsMatch(page.Title ?? "", @"tiktok|shorts|reels|instagram", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return LinuxWatchAlong.ScrollNoFeed;
            if (!KeysReady) return "Scrolling for you needs my keyboard: use Set up mouse and keyboard in Mainframe > Settings > KEYS.";
            if (watchAlong == null)
            {
                watchAlong = NewWatching();
                watchAlong.Start();
            }
            watchAlong.Scrolling = true;
            watchAlong.Address = page.Address;
            watchAlong.Scrolls = 0;
            watchAlong.ScrollAt = Now + LinuxWatchAlong.ScrollFirst;
            StartWatchTimer();
            return LinuxWatchAlong.ScrollStart;
        }

        private bool WatchFree()
        {
            return !Hushed && !JobActive && !Talk.Typing && !dragging && !pressed && !quitting && !Listening && !Talk.Aloud && !SpeechAudio.Busy && !Talk.Thinks && Talk.Quiet;
        }

        private byte[] FrontPicture(out string title, out string address)
        {
            title = address = null;
            ExplorePage page = FrontPage();
            if (page == null || page.Width <= 0 || page.Height <= 0) return null;
            title = page.Title;
            address = page.Address;
            if (PersonalSettings.Skipped(page.AppId, page.Title)) return null;
            LinuxGame shot = new LinuxGame { X = page.X, Y = page.Y, Width = page.Width, Height = page.Height };
            using SKBitmap frame = LinuxGames.Grab(shot, LinuxWatchAlong.PictureSize);
            return LinuxGames.Jpeg(frame, LinuxWatchAlong.PictureSize);
        }

        private void CheckWatchAlong()
        {
            LinuxWatching watching = watchAlong;
            if (watching == null) { if (watchTimer != null) watchTimer.Stop(); return; }
            double now = Now;
            if (JobActive) watching.MovedAt = now;
            watching.MovedAt = Math.Max(watching.MovedAt, now - watching.QuietFor);
            if (now >= watching.PictureAt && Brain.Model != null)
            {
                watching.PictureAt = now + (watching.Scrolling ? LinuxWatchAlong.ScrollPicture : LinuxWatchAlong.PictureSeconds);
                string title, address;
                byte[] picture = null;
                try { picture = FrontPicture(out title, out address); }
                catch (Exception) { title = address = null; }
                if (picture != null)
                {
                    if (watching.Print == null || picture.Length != watching.Print.Length) watching.MovedAt = now;
                    watching.Print = picture;
                    watching.Picture = picture;
                    watching.Title = title;
                    if (!watching.Scrolling) watching.Address = address;
                }
            }
            if (!watching.Scrolling && now - watching.MovedAt >= LinuxWatchAlong.EndSeconds) { EndWatchAlong(); Blurt("watching", "Finished watching with you after a quiet minute and a half."); return; }
            if (!WatchFree()) return;
            if (watching.Scrolling && ScrollFeed(watching, now)) return;
            if (watching.Thinking || Brain.Model == null) return;
            if (watching.Folds.Count > 0)
            {
                string older = watching.Folds.Dequeue();
                watching.Thinking = true;
                Task.Run(delegate
                {
                    try { Glances.Reply(Brain.Quick(LinuxWatchAlong.FoldPrompt, older, LinuxWatchAlong.FoldTokens)); }
                    catch (Exception) { }
                    Dispatcher.UIThread.Post(delegate { watching.Thinking = false; });
                });
                return;
            }
            if (now < watching.AskAt) return;
            watching.AskAt = now + (watching.Scrolling ? LinuxWatchAlong.ScrollAskAfter : LinuxWatchAlong.AskSeconds);
            byte[] seen = watching.Picture;
            if (seen == null && watching.Count == 0) return;
            string asked = watching.Title, at = watching.Address;
            List<string> recent;
            lock (watchSaid) recent = Computer.LinesFor(watchSaid, asked);
            string instruction = (watching.Scrolling ? (Func<List<string>, string, string, bool, string>)LinuxWatchAlong.ScrollAsk : LinuxWatchAlong.Ask)(recent, asked, watching.Text, seen != null);
            int ticket = asking;
            watching.Thinking = true;
            Task.Run(delegate
            {
                string said = null, saw = null;
                try
                {
                    said = Glances.Watched(seen == null ? Brain.Quick(Brain.Persona + Brain.Speech(), instruction, LinuxWatchAlong.ReplyTokens) : Brain.Quick(Brain.Persona + Brain.Speech(), instruction, LinuxWatchAlong.ReplyTokens, seen), out saw);
                    if (!Computer.ScreenNames((saw ?? "") + " " + said, asked)) said = "";
                }
                catch (Exception error) { said = null; Brain.Log("watch along", -1, error.Message); }
                Dispatcher.UIThread.Post(delegate
                {
                    watching.Thinking = false;
                    if (watchAlong != watching || ticket != asking || !WatchFree() || string.IsNullOrEmpty(said)) return;
                    ExplorePage now2 = FrontPage();
                    if (at != null && (now2 == null || now2.Address != at)) return;
                    lock (watchSaid)
                    {
                        if (Glances.Repeats(said, watchSaid, Brain.Nickname)) return;
                        watchSaid.Add(said);
                        if (watchSaid.Count > 12) watchSaid.RemoveAt(0);
                    }
                    Blurt("watching with you", said);
                });
            });
        }

        private bool ScrollFeed(LinuxWatching watching, double now)
        {
            ExplorePage page = FrontPage();
            if (page == null || page.Address != watching.Address) { EndWatchAlong(); Blurt("scrolling", LinuxWatchAlong.ScrollFeedGone); return true; }
            if (now < watching.ScrollAt) return false;
            if (!AnyKeys("DOWN")) { EndWatchAlong(); Blurt("scrolling", LinuxWatchAlong.ScrollFeedGone); return true; }
            watching.Scrolls++;
            watching.ScrollAt = now + LinuxWatchAlong.ScrollFewest + random.Next(LinuxWatchAlong.ScrollMost - LinuxWatchAlong.ScrollFewest);
            watching.AskAt = now + LinuxWatchAlong.ScrollAskAfter;
            watching.PictureAt = now + LinuxWatchAlong.ScrollPicture;
            lock (watching.Lines) watching.Lines.Clear();
            if (watching.Scrolls % LinuxWatchAlong.ScrollEvery == 0)
            {
                int at = watching.Scrolls / LinuxWatchAlong.ScrollEvery - 1;
                if (at >= 0 && at < LinuxWatchAlong.ScrollMilestones.Length) { Blurt("scrolling", LinuxWatchAlong.ScrollMilestones[at]); return true; }
            }
            return true;
        }

        internal void WatchAlongChecks(List<string> checks)
        {
            Func<bool> active = LinuxWatchAlong.Active;
            bool stops, idle;
            try
            {
                LinuxWatchAlong.Active = delegate { return false; };
                idle = LinuxWatchAlong.Request("stop watching") == null;
                LinuxWatchAlong.Active = delegate { return true; };
                stops = LinuxWatchAlong.Request("stop watching") == "stop";
            }
            finally { LinuxWatchAlong.Active = active; }
            if (LinuxWatchAlong.Request("watch this with me") != "start" || LinuxWatchAlong.Request("scroll tiktok for me") != "scroll" || !stops || !idle || LinuxWatchAlong.Request("what's the weather") != null)
                throw new Exception("Watch-along didn't read the right requests.");
            LinuxWatching memory = new LinuxWatching { Limit = 4 };
            string folded = null;
            foreach (string line in new[] { "one", "two", "three", "four" }) folded = memory.Add(line) ?? folded;
            if (folded != "one\ntwo" || memory.Count != 2) throw new Exception("Watch-along didn't fold its older lines.");
            int lines = WatchMemoryLines;
            SetLevel("watch_memory", 0);
            if (WatchMemoryLines != 8) throw new Exception("Watch-along context didn't save.");
            SetWatchMemory(lines);
            if (Hands.Unable("watch_along", new ToolArguments { Action = "start" }) != null && !Hands.OnMac) throw new Exception("Watch-along is still Windows-only on Linux.");
            checks.Add("PASS watching along on Linux: watch and scroll requests, stop only while watching, older lines folded and Watch-along context saved");
        }
    }
}
