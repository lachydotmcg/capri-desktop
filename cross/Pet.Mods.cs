using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;

namespace CapriDesktop
{
    // Code mods on Mac and Linux: the same hooks as Windows (app/ModHooks.cs), fired from the same moments in her day. What a
    // Mac or Linux PC can't tell her answers the way Windows does on a PC without it: no lock or sleep events, a hotkey that
    // can't be taken is false, and no battery is -1.
    internal sealed partial class Pet
    {
        private readonly List<ModHost> modHosts = new List<ModHost>();
        // A quarter-second tick that posts its look to her window, so it keeps time while her window is busy, like a mod's timers.
        private System.Threading.Timer modWatch;
        private int modWatching;
        private MenuItem modMenu;
        private string modState, modSettings;
        private bool modAloud, modMainframe, modDragging, modWrapped;
        private int modSendDepth, modBatteryTick;
        private int modBattery = -2;
        private bool modCharging;
        private DateTime modDay, modTick;
        private readonly ModContextCache modContext = new ModContextCache();
        private int batteryReadAt = -1;
        private int batteryRead = -1;
        private bool batteryCharging;
        private string lastHeard, lastReply;

        // Code mods start once her window is up, and stop with her.
        private void StartCodeMods()
        {
            ModList.HostFor = id => new ModHost(this, id);
            ModList.StartCode(action => Dispatcher.UIThread.Post(() => Program.Guard(action)));
        }

        private ModHost[] LiveHosts() { return ModsShared.LiveHosts(modHosts); }

        private bool ModsListen(Func<ModHost, bool> wants) { return ModsShared.Listen(modHosts, wants); }

        private void ModsFire(Action<ModHost> fire) { ModsShared.Fire(LiveHosts(), fire); }

        private void OnWindow(Action action)
        {
            if (Dispatcher.UIThread.CheckAccess()) action();
            else Dispatcher.UIThread.Post(() => Program.Guard(action));
        }

        // Runs on her window's thread and waits for it, but only so long: a window that's busy, or waiting on this thread, gets
        // the fallback instead of locking up.
        private T WithinTime<T>(Func<T> read, int wait, T fallback)
        {
            return ModsShared.WithinTime(Dispatcher.UIThread.CheckAccess(), true, delegate(Action run) { Dispatcher.UIThread.Post(delegate { run(); }); }, read, wait, fallback);
        }

        private T FromWindow<T>(Func<T> read) { return WithinTime(read, 5000, default(T)); }

        // What they said, after every mod's Sending: changed, or null if a mod took it.
        internal string ModsSending(string text)
        {
            if (!ModsListen(host => host.sending != null)) return text;
            return ModsShared.Sending(text, modSendDepth, LiveHosts);
        }

        internal string ModsReplying(string said, string source)
        {
            if (!ModsListen(host => host.replying != null)) return said;
            return ModsShared.Replying(said, source, LiveHosts);
        }

        internal void ModsReplied(string said, string source)
        {
            if (!ModsListen(host => host.replied != null)) return;
            ModsShared.Replied(said, source, LiveHosts);
        }

        // Her words before her voice says them: changed, or "" to keep that line in her bubble only.
        internal string ModsSpeaking(string words)
        {
            if (words.Length == 0 || !ModsListen(host => host.speaking != null)) return words;
            return ModsShared.Speaking(words, LiveHosts);
        }

        internal void ModsSpoke(string said)
        {
            modAloud = true;
            if (ModsListen(host => host.started != null)) ModsFire(host => { if (host.started != null) host.started(said); });
        }

        private void ModsToolUsed(string tool, string result)
        {
            if (!ModsListen(host => host.toolUsed != null)) return;
            OnWindow(() => ModsFire(host => { if (host.toolUsed != null) host.toolUsed(tool, result ?? ""); }));
        }

        internal void ModsClicked() { ModsFire(host => { if (host.clicked != null) host.clicked(); }); }
        internal void ModsPatted() { ModsFire(host => { if (host.patted != null) host.patted(); }); }

        internal bool ModRunningNow(string id) { return ModsShared.RunningNow(LiveHosts(), id); }

        // A mod's ToolUsing can stop a tool before it runs: what her brain is told instead, or null to let it run.
        internal string ModsVeto(string tool, ToolArguments args)
        {
            if (!ModsListen(host => host.toolUsing != null)) return null;
            return ModsShared.Veto(tool, args, LiveHosts, WithinTime);
        }

        // What running mods tell her fresh for this message, asked at most every two seconds.
        private string ModsContext()
        {
            if (!ModsListen(host => host.contexts.Count > 0)) return "";
            return modContext.Get(Now, LiveHosts, WithinTime);
        }

        // Every tool running mods added, as Hands wants them: name, what it does, and what its text is for.
        private string[][] ModToolList()
        {
            return ModsShared.ToolList(LiveHosts());
        }

        private string RunModTool(string name, string text)
        {
            return ModsShared.RunTool(name, text, LiveHosts(), delegate(Func<string> read, string fallback) { return WithinTime(read, 15000, fallback); });
        }

        private void ModsMessage(IModHookHost from, string to, string topic, string data)
        {
            OnWindow(() => ModsFire(host => ModsShared.Deliver(from, to, topic, data, host)));
        }

        private void ModsSystem(string what) { ModsShared.SystemFire(LiveHosts(), what); }

        // The battery, from /sys on Linux and pmset on a Mac: a percent, or -1 with no battery. Read at most every 20 seconds.
        private int BatteryNow(out bool charging)
        {
            int tick = Environment.TickCount;
            if (batteryReadAt != -1 && unchecked(tick - batteryReadAt) < 20000) { charging = batteryCharging; return batteryRead; }
            int level = -1;
            bool plugged = false;
            try
            {
                if (OperatingSystem.IsLinux())
                {
                    foreach (string folder in Directory.Exists("/sys/class/power_supply") ? Directory.GetDirectories("/sys/class/power_supply") : new string[0])
                    {
                        string type = File.Exists(Path.Combine(folder, "type")) ? File.ReadAllText(Path.Combine(folder, "type")).Trim() : "";
                        if (type != "Battery" || !File.Exists(Path.Combine(folder, "capacity"))) continue;
                        int read;
                        if (!int.TryParse(File.ReadAllText(Path.Combine(folder, "capacity")).Trim(), out read)) continue;
                        level = Math.Max(0, Math.Min(100, read));
                        string status = File.Exists(Path.Combine(folder, "status")) ? File.ReadAllText(Path.Combine(folder, "status")).Trim() : "";
                        plugged = status == "Charging" || status == "Full" || status == "Not charging";
                        break;
                    }
                }
                else if (OperatingSystem.IsMacOS() && Program.Smoke == null)
                {
                    System.Diagnostics.ProcessStartInfo start = new System.Diagnostics.ProcessStartInfo("pmset", "-g batt") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                    using (System.Diagnostics.Process run = System.Diagnostics.Process.Start(start))
                    {
                        string said = run.StandardOutput.ReadToEnd();
                        run.WaitForExit(2000);
                        Match percent = Regex.Match(said, @"(\d{1,3})%");
                        if (percent.Success) level = Math.Min(100, int.Parse(percent.Groups[1].Value));
                        plugged = said.Contains("AC Power");
                    }
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is System.ComponentModel.Win32Exception || error is InvalidOperationException) { }
            batteryRead = level;
            batteryCharging = plugged;
            batteryReadAt = tick;
            charging = plugged;
            return level;
        }

        private string ModState()
        {
            if (away) return "hidden";
            if (Asleep) return "asleep";
            if (Talk.Thinks) return "thinking";
            if (Talk.Aloud || !Talk.Quiet) return "talking";
            if (clip == dance || clip == perchDance) return "dancing";
            return "idle";
        }

        // Settings mods can see, read the way her settings tool reads them, so a change shows up whichever way it was made.
        private string ModSettingsNow()
        {
            System.Text.StringBuilder now = new System.Text.StringBuilder();
            now.Append(Saved.Size).Append(';');
            for (int i = 0; i < Hands.OwnSwitches.GetLength(0); i++) now.Append(SettingOn(Hands.OwnSwitches[i, 0])).Append(';');
            for (int i = 0; i < Hands.OwnLevels.GetLength(0); i++) now.Append(LevelOf(Hands.OwnLevels[i, 0])).Append(';');
            return now.ToString();
        }

        // A quarter-second look while code mods run: her state, her voice ending, her Mainframe opening and closing, dragging,
        // away and back, waking, a new day, the battery and settings that changed, each told once.
        private void WatchForMods()
        {
            if (LiveHosts().Length == 0) { StopModWatch(); return; }
            string state = ModState();
            if (state != modState)
            {
                modState = state;
                ModsFire(host => { if (host.stateChanged != null) host.stateChanged(state); });
            }
            bool aloud = Talk.Aloud;
            if (modAloud && !aloud)
            {
                modAloud = false;
                ModsFire(host => { if (host.finished != null) host.finished(); });
            }
            bool open = MainframeOpen;
            if (open != modMainframe)
            {
                modMainframe = open;
                ModsFire(host => { if (open) { if (host.opened != null) host.opened(); } else if (host.closed != null) host.closed(); });
            }
            bool held = dragging;
            if (held != modDragging)
            {
                modDragging = held;
                Point hip = new Point(Hip.X, Hip.Y);
                ModsFire(host => { if (held) { if (host.dragged != null) host.dragged(); } else if (host.dropped != null) host.dropped(hip); });
            }
            if (ModsListen(host => host.away != null || host.back != null))
            {
                double quiet = IdleNow();
                ModsFire(host =>
                {
                    bool gone = quiet >= host.awayAfter * 60;
                    if (gone == host.wasAway) return;
                    host.wasAway = gone;
                    Action fire = gone ? host.away : host.back;
                    if (fire != null) fire();
                });
            }
            // A Mac or Linux PC doesn't tell her it's going to sleep, but a quarter-second tick that comes a minute late means it slept.
            DateTime now = DateTime.Now;
            if (modTick != DateTime.MinValue && (now - modTick).TotalSeconds > 60) ModsSystem("woke");
            modTick = now;
            if (DateTime.Today != modDay)
            {
                bool first = modDay == DateTime.MinValue;
                modDay = DateTime.Today;
                if (!first) ModsSystem("new day");
            }
            if (++modBatteryTick >= 20)
            {
                modBatteryTick = 0;
                if (ModsListen(host => host.batteryChanged != null))
                {
                    bool charging;
                    int battery = BatteryNow(out charging);
                    if (modBattery != -2 && (battery != modBattery || charging != modCharging)) ModsFire(host => { if (host.batteryChanged != null) host.batteryChanged(battery, charging); });
                    modBattery = battery;
                    modCharging = charging;
                }
                else modBattery = -2;
            }
            if (ModsListen(host => host.changed != null))
            {
                string settings = ModSettingsNow();
                if (modSettings != null && settings != modSettings) ModsFire(host => { if (host.changed != null) host.changed(); });
                modSettings = settings;
            }
            else modSettings = null;
        }

        private double IdleNow()
        {
            try { double quiet = Idle(); return double.IsNaN(quiet) || quiet < 0 ? 0 : quiet; }
            catch (Exception) { return 0; }
        }

        internal bool MainframeOpen { get { return mainframe != null && mainframe.IsVisible && mainframe.WindowState != WindowState.Minimized; } }

        private void AddModHost(ModHost host)
        {
            lock (modHosts) modHosts.Add(host);
            OnWindow(delegate
            {
                if (modState == null) { modState = ModState(); modMainframe = MainframeOpen; modDragging = dragging; }
                lock (modHosts)
                {
                    if (modWatch != null) return;
                    modWatch = new System.Threading.Timer(delegate
                    {
                        // One look waits for the last to finish, so a busy window never piles them up.
                        if (Interlocked.CompareExchange(ref modWatching, 1, 0) != 0) return;
                        Dispatcher.UIThread.Post(() => { try { Program.Guard(WatchForMods); } finally { modWatching = 0; } });
                    }, null, 250, 250);
                }
            });
            if (Hands.ModTools == null)
            {
                Hands.ModTools = ModToolList;
                Hands.RunModTool = RunModTool;
                ModList.ModContext = ModsContext;
            }
            // Her brain's tool calls go past the mods first: a ToolUsing can stop one, and ToolUsed hears what it did.
            if (!modWrapped)
            {
                modWrapped = true;
                Func<string, ToolArguments, string> act = Brain.Act;
                Brain.Act = (tool, args) =>
                {
                    string vetoed = ModsVeto(tool, args);
                    if (vetoed != null) return vetoed;
                    string done = act != null ? act(tool, args) : Hands.Do(tool, args);
                    ModsToolUsed(tool, done);
                    return done;
                };
            }
        }

        private void StopModWatch()
        {
            lock (modHosts)
            {
                if (modWatch == null || modHosts.Count > 0) return;
                modWatch.Dispose();
                modWatch = null;
                modState = null;
            }
        }

        private void DropModHost(ModHost host)
        {
            lock (modHosts) modHosts.Remove(host);
            modContext.Reset();
            ShowModNotes();
            FillModMenu();
        }

        // Her personality notes from every running mod, after her own rules, which they never override.
        private void ShowModNotes()
        {
            ModsShared.ShowNotes(LiveHosts(), ModList);
        }

        // A Mods menu above Quit with every running mod's items, in her menu and her tray's.
        private void FillModMenu()
        {
            List<MenuItem> items = new List<MenuItem>();
            foreach (ModHost host in LiveHosts()) items.AddRange(host.menuItems);
            if (ContextMenu == null) return;
            if (modMenu == null)
            {
                if (items.Count == 0) return;
                modMenu = new MenuItem { Header = "Mods" };
                int at = ContextMenu.Items.Count;
                for (int i = ContextMenu.Items.Count - 1; i >= 0; i--) if (ContextMenu.Items[i] is Separator) { at = i; break; }
                for (int i = 0; i < ContextMenu.Items.Count; i++) if (ContextMenu.Items[i] is MenuItem row && row.Header as string == "Help") { at = i; break; }
                ContextMenu.Items.Insert(at, modMenu);
            }
            modMenu.Items.Clear();
            foreach (MenuItem item in items) modMenu.Items.Add(item);
            modMenu.IsVisible = items.Count > 0;
        }

        internal MenuItem ModMenu { get { return modMenu; } }

        // She starts a chat herself: her brain gets what the mod asked for as her own nudge, and she says what it writes.
        private bool ModTalk(string about)
        {
            if ((Brain.Model == null && Think == null) || JobActive || away || !Talk.Quiet) return false;
            string note = "(" + Regex.Replace(about, @"\s+", " ").Trim().TrimStart('(').TrimEnd(')') + ")";
            int ticket = ++asking;
            Func<string, string> think = Think;
            Talk.Thinking("");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string said = null, after;
                try { said = think != null ? think(note) : Brain.Ask(note, false, out after); }
                catch (Exception error) { CapriDesktop.Brain.Log("mod chat", -1, error.Message); }
                Dispatcher.UIThread.Post(delegate
                {
                    if (ticket != asking) return;
                    if (string.IsNullOrWhiteSpace(said)) { Talk.Dismiss(false); return; }
                    Reply(ticket, "", said);
                });
            });
            return true;
        }

        // Her own line for a mod, said out loud when she has a voice, or only in her bubble.
        private void ModRemark(string line, bool bubble)
        {
            if (bubble) { Talk.Answer("(mod)", line); return; }
            Reply(++asking, "(mod)", line);
        }

        // A shortcut the way Windows reads one, so a mod's line works the same: Ctrl, Alt, Shift or Win with a key, or an F key.
        internal static string ReadKeys(string keys) { return ModsShared.ReadKeys(keys); }

        private sealed class ModHost : ModHostBase, ICapriHost, ICapriUi, ICapriMainframe, ICapriScreen, ICapriVoice, ICapriKeys, ICapriMusic
        {
            private readonly Pet capri;
            internal readonly List<MenuItem> menuItems = new List<MenuItem>();

            internal ModHost(Pet owner, string modId) : base(owner.ModList, modId)
            {
                capri = owner;
                owner.AddModHost(this);
            }

            protected override Mods HostModList { get { return capri.ModList; } }
            protected override void OnWindow(Action action) { capri.OnWindow(action); }
            protected override void PostUi(Action action) { Dispatcher.UIThread.Post(action); }
            protected override T FromWindow<T>(Func<T> read) { return capri.FromWindow(read); }
            protected override IModHookHost[] AllHosts() { return capri.LiveHosts(); }
            protected override bool HostRunning(string other) { return capri.ModRunningNow(other); }
            protected override void SendModMessage(string to, string topic, string data) { capri.ModsMessage(this, to, topic, data); }
            protected override void DropHost() { capri.DropModHost(this); }
            protected override void OnDisposing() { menuItems.Clear(); }
            protected override void RemarkLine(string text, bool bubble) { Dispatcher.UIThread.Post(() => Program.Guard(() => capri.ModRemark(text, bubble))); }
            protected override void InvalidateModContext() { capri.modContext.Reset(); }
            protected override string LastHeardText { get { return capri.lastHeard ?? ""; } }
            protected override string LastReplyText { get { return capri.lastReply ?? ""; } }
            protected override bool ChatBusyNow { get { return !capri.Talk.Quiet || capri.JobActive; } }

            protected override void PostChatMessage(string text)
            {
                Dispatcher.UIThread.Post(() => Program.Guard(delegate
                {
                    capri.modSendDepth++;
                    try { capri.Hear(text); }
                    finally { capri.modSendDepth--; }
                }));
            }

            protected override bool StartModChat(string about) { return capri.ModTalk(about); }
            protected override void ShowNotesNow() { capri.ShowModNotes(); }

            protected override string PersonalityNickname
            {
                get { return CapriDesktop.Brain.Nickname; }
                set { string typed = value; capri.OnWindow(() => capri.SetNickname(typed)); }
            }

            protected override bool? ReadSettingOn(string setting) { return capri.SettingOn(setting); }
            protected override void WriteSettingOn(string setting, bool on) { capri.SetSetting(setting, on); }
            protected override int ReadLevelOf(string setting) { return capri.LevelOf(setting); }
            protected override void WriteLevelOf(string setting, int step) { capri.SetLevel(setting, step); }

            protected override int CharacterSize
            {
                get { return (int)capri.Saved.Size; }
                set
                {
                    double nearest = Sizes[0];
                    foreach (double size in Sizes) if (Math.Abs(size - value) < Math.Abs(nearest - value)) nearest = size;
                    capri.OnWindow(delegate { if (capri.Saved.Size != nearest) capri.Resize(nearest); });
                }
            }

            protected override void NotifyModsChanged() { capri.NotifySettings(); }
            protected override Rectangle BodyBounds() { int wide = capri.Px(capri.body.Size); return new Rectangle(capri.anchor.X, capri.anchor.Y, wide, wide); }
            protected override Point BodyHead() { return new Point(capri.Head.X, capri.Head.Y); }
            protected override string BodyAnimation() { return capri.clip == null ? "" : capri.clip.Title; }

            protected override Rectangle BodyScreen()
            {
                PixelRect area = capri.WorkAt(capri.Hip);
                return new Rectangle(area.X, area.Y, area.Width, area.Height);
            }

            protected override void BodyMoveTo(Point hip) { capri.OnWindow(() => capri.Teleport(new PixelPoint(hip.X, hip.Y))); }
            protected override string BodySitOn(string named) { return "Sitting on a window by name is only on Windows for now."; }
            protected override string CurrentBodyState() { return capri.ModState(); }
            protected override string RunBodyAnimation(string animation) { return capri.Animate(animation); }
            protected override bool BodyDraggingNow() { return capri.dragging; }
            protected override string RunBodyMove(string move) { return capri.MoveSelf(move, null); }
            protected override bool BrainReady { get { return capri.Brain.Model != null || capri.Think != null; } }
            protected override string AskBrainNow(string system, string asked) { return capri.Brain.Quick(system.Length == 0 ? "You answer briefly and plainly." : system, asked, 600); }
            protected override TimeSpan SystemIdleTime() { return TimeSpan.FromSeconds(capri.IdleNow()); }
            protected override int BatteryPercent(out bool charging) { return capri.BatteryNow(out charging); }

            // Startup Intros draw with Windows' graphics, so there are none to play here.
            public void PlayIntro() { }

            ICapriChat ICapriHost.Chat { get { return this; } }
            ICapriMemory ICapriHost.Memory { get { return this; } }
            ICapriUi ICapriHost.Ui { get { return this; } }
            ICapriMainframe ICapriHost.Mainframe { get { return this; } }
            ICapriScreen ICapriHost.Screen { get { return this; } }
            ICapriVoice ICapriHost.Voice { get { return this; } }
            ICapriTimers ICapriHost.Timers { get { return this; } }
            ICapriPersonality ICapriHost.Personality { get { return this; } }
            ICapriSettings ICapriHost.Settings { get { return this; } }
            ICapriSkins ICapriHost.Skins { get { return this; } }
            ICapriBody ICapriHost.Her { get { return this; } }
            ICapriBrain ICapriHost.Brain { get { return this; } }
            ICapriStore ICapriHost.Store { get { return store; } }
            ICapriSystem ICapriHost.System { get { return this; } }
            ICapriMods ICapriHost.Mods { get { return this; } }
            ICapriKeys ICapriHost.Keys { get { return this; } }
            ICapriSounds ICapriHost.Sounds { get { return this; } }
            ICapriMusic ICapriHost.Music { get { return this; } }

            void ICapriUi.Redraw() { if (!over) capri.OnWindow(delegate { if (capri.body != null) capri.body.InvalidateVisual(); }); }

            void ICapriUi.AddMenuItem(string text, Action clicked)
            {
                string label = Clean(text, 60);
                if (label.Length == 0 || clicked == null || over) return;
                capri.OnWindow(delegate
                {
                    if (over) return;
                    MenuItem item = new MenuItem { Header = label };
                    item.Click += delegate
                    {
                        try { clicked(); }
                        catch (Exception error) { Failed(error); }
                    };
                    menuItems.Add(item);
                    capri.FillModMenu();
                });
            }

            void ICapriUi.Bubble(string text) { BubbleLine(text); }

            event Action ICapriMainframe.Opened { add { opened += value; } remove { opened -= value; } }
            event Action ICapriMainframe.Closed { add { closed += value; } remove { closed -= value; } }
            bool ICapriMainframe.Open { get { return capri.FromWindow(() => capri.MainframeOpen); } }
            void ICapriMainframe.Show() { capri.OnWindow(capri.OpenMainframe); }
            void ICapriMainframe.Hide() { capri.OnWindow(delegate { if (capri.mainframe != null) capri.mainframe.WindowState = WindowState.Minimized; }); }
            void ICapriMainframe.ShowSettings() { capri.OnWindow(delegate { capri.OpenMainframe(); capri.mainframe.OpenPage("settings"); }); }
            void ICapriMainframe.ShowMods() { capri.OnWindow(delegate { capri.OpenMainframe(); capri.mainframe.OpenPage("mods"); }); }
            // Pages of a mod's own are made of Windows controls, so there's never one open here to close.
            void ICapriMainframe.ClosePage() { }

            event Action<CapriMessage> ICapriVoice.Speaking { add { Need("voice"); speaking += value; } remove { speaking -= value; } }
            event Action<string> ICapriVoice.Started { add { Need("voice"); started += value; } remove { started -= value; } }
            event Action ICapriVoice.Finished { add { Need("voice"); finished += value; } remove { finished -= value; } }
            event Action<string, bool> ICapriVoice.Heard { add { Need("voice"); heard += value; } remove { heard -= value; } }
            bool ICapriVoice.Talking { get { return capri.FromWindow(() => capri.Talk.Aloud); } }
            void ICapriVoice.Speak(string text) { Say(text); }
            void ICapriVoice.Stop() { capri.OnWindow(delegate { capri.voice.Stop(); capri.Talk.Dismiss(false); }); }

            // Mac and Linux don't let an app take a shortcut for every other app the way Windows does, so a hotkey is never taken
            // here: a shortcut written the right way answers false, like one another app holds on Windows.
            bool ICapriKeys.Hotkey(string keys, Action pressed)
            {
                Need("hotkeys");
                if (pressed == null) throw new ArgumentNullException("pressed");
                if (ReadKeys(keys) == null) throw new ArgumentException("\"" + keys + "\" isn't a shortcut a mod can take. Use Ctrl, Alt or Win with a key, like Ctrl+Alt+F, or an F key.");
                return false;
            }

            void ICapriKeys.Remove(string keys) { Need("hotkeys"); }

            // Nothing reads the media session on Mac and Linux yet, so Music answers the way Windows does with nothing playing.
            private bool musicHidesPlayer;
            event Action<CapriTrack> ICapriMusic.Changed { add { Need("music"); } remove { } }
            event Action<CapriTrack> ICapriMusic.Updated { add { Need("music"); } remove { } }
            CapriTrack ICapriMusic.Now { get { Need("music"); return null; } }
            CapriTrack[] ICapriMusic.Sessions { get { Need("music"); return new CapriTrack[0]; } }
            string ICapriMusic.Following { get { Need("music"); return null; } }
            void ICapriMusic.Follow(string appId) { Need("music"); }
            bool ICapriMusic.Play() { Need("music"); return false; }
            bool ICapriMusic.Pause() { Need("music"); return false; }
            bool ICapriMusic.Toggle() { Need("music"); return false; }
            bool ICapriMusic.Next() { Need("music"); return false; }
            bool ICapriMusic.Previous() { Need("music"); return false; }
            bool ICapriMusic.Seek(double seconds) { Need("music"); return false; }
            bool ICapriMusic.SetShuffle(bool on) { Need("music"); return false; }

            bool ICapriMusic.SetRepeat(string mode)
            {
                Need("music");
                string chosen = (mode ?? "").Trim().ToLowerInvariant();
                if (chosen != "off" && chosen != "one" && chosen != "all") throw new ArgumentException("Repeat is \"off\", \"one\" or \"all\".");
                return false;
            }

            bool? ICapriMusic.Liked { get { Need("music"); return null; } }
            bool ICapriMusic.Like(bool on) { Need("music"); return false; }
            byte[] ICapriMusic.Art { get { Need("music"); return null; } }
            double ICapriMusic.Volume { get { Need("music"); return -1; } set { Need("music"); } }
            bool ICapriMusic.Muted { get { Need("music"); return false; } set { Need("music"); } }
            float[] ICapriMusic.Levels(int bands) { Need("music"); return new float[Math.Max(1, Math.Min(512, bands))]; }
            float ICapriMusic.Loudness { get { Need("music"); return 0; } }
            bool ICapriMusic.BuiltInPlayer { get { Need("music"); return !musicHidesPlayer; } set { Need("music"); musicHidesPlayer = !value; } }
            bool ICapriMusic.Open() { Need("music"); return false; }
        }
    }
}
