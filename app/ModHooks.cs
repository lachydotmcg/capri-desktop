using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        private readonly List<ModHost> modHosts = new List<ModHost>();
        private System.Windows.Forms.Timer modWatch;
        private ToolStripMenuItem modMenu;
        private string modState, modSettings;
        private bool modAloud, modMainframe, modSaved;
        private int modSendDepth;
        // What mods last told her for each message, and when, so a burst of prompts asks them once.
        private readonly ModContextCache modContext = new ModContextCache();
        private bool modDragging, modSystemHooked;
        private DateTime modDay;
        private int modBatteryTick, modBattery = -2, nextModKey = 0x7100;
        private bool modCharging;
        private readonly Dictionary<int, KeyValuePair<ModHost, Action>> modKeys = new Dictionary<int, KeyValuePair<ModHost, Action>>();

        private ModHost[] LiveHosts() { return ModsShared.LiveHosts(modHosts); }

        private bool ModsListen(Func<ModHost, bool> wants) { return ModsShared.Listen(modHosts, wants); }

        private void ModsFire(Action<ModHost> fire) { ModsShared.Fire(LiveHosts(), fire); }

        // Runs on her window's thread, now or soon.
        private void OnWindow(Action action)
        {
            if (IsDisposed) return;
            if (InvokeRequired) Post(action); else action();
        }

        private T FromWindow<T>(Func<T> read)
        {
            if (!InvokeRequired) return read();
            try { return (T)Invoke(read); }
            catch (InvalidOperationException) { return default(T); }
        }

        // What they said, after every mod's Sending: changed, or null if a mod took it.
        private string ModsSending(string text)
        {
            if (!ModsListen(host => host.sending != null)) return text;
            return ModsShared.Sending(text, modSendDepth, LiveHosts);
        }

        private string ModsReplying(string said, string source)
        {
            if (!ModsListen(host => host.replying != null)) return said;
            return ModsShared.Replying(said, source, LiveHosts);
        }

        private void ModsReplied(string said, string source)
        {
            if (!ModsListen(host => host.replied != null)) return;
            ModsShared.Replied(said, source, LiveHosts);
        }

        // Her words before her voice says them: changed, or "" to keep that line in her bubble only.
        private string ModsSpeaking(string words)
        {
            if (words.Length == 0 || !ModsListen(host => host.speaking != null)) return words;
            return ModsShared.Speaking(words, LiveHosts);
        }

        private void ModsSpoke(string said)
        {
            modAloud = true;
            if (ModsListen(host => host.started != null)) ModsFire(delegate(ModHost host) { if (host.started != null) host.started(said); });
        }

        private void ModsToolUsed(string tool, string result)
        {
            if (!ModsListen(host => host.toolUsed != null)) return;
            Post(delegate { ModsFire(delegate(ModHost host) { if (host.toolUsed != null) host.toolUsed(tool, result ?? ""); }); });
        }

        private void ModsHeard(string heard, bool forHer)
        {
            if (!ModsListen(host => host.heard != null)) return;
            Post(delegate { ModsFire(delegate(ModHost host) { if (host.heard != null) host.heard(heard ?? "", forHer); }); });
        }

        // A copy of what she just saw for each mod that wants it, let go once they've all had it.
        private void ModsLooked(Bitmap screen)
        {
            if (screen == null || !ModsListen(host => host.looked != null)) return;
            Bitmap copy;
            try { copy = new Bitmap(screen); }
            catch (Exception error)
            {
                if (!(error is ArgumentException || error is OutOfMemoryException || error is System.Runtime.InteropServices.ExternalException)) throw;
                return;
            }
            Post(delegate
            {
                try { ModsFire(delegate(ModHost host) { if (host.looked != null) host.looked(copy); }); }
                finally { copy.Dispose(); }
            });
        }

        private void ModsDraw(Graphics graphics, Clip shown, int cell)
        {
            if (!ModsListen(host => host.drawing != null)) return;
            Rectangle body = BodyOnScreen(anchor, Body);
            body.Offset(-anchor.X, -anchor.Y);
            Point head = Head();
            CapriFrame frame = new CapriFrame { Graphics = graphics, Window = new Rectangle(0, 0, Width, Height), Body = body, Head = new Point(head.X - anchor.X, head.Y - anchor.Y), FacingLeft = facingLeft, Animation = shown.Title, Frame = cell, Size = preferences.Size };
            ModsFire(delegate(ModHost host)
            {
                if (host.drawing == null) return;
                System.Drawing.Drawing2D.GraphicsState kept = graphics.Save();
                // Her own drawing leaves its lean and clip on the page, so each mod starts from the window's own pixels.
                graphics.ResetTransform();
                graphics.ResetClip();
                try { host.drawing(frame); }
                finally { graphics.Restore(kept); }
            });
        }

        private void ModsClicked() { ModsFire(delegate(ModHost host) { if (host.clicked != null) host.clicked(); }); }

        private void ModsPatted() { ModsFire(delegate(ModHost host) { if (host.patted != null) host.patted(); }); }

        private void ModsSaved() { modSaved = true; }

        internal bool ModRunningNow(string id) { return ModsShared.RunningNow(LiveHosts(), id); }

        // Runs on her window's thread and waits for it, but only so long: a window that's busy, or waiting on this thread, gets
        // the fallback instead of locking up.
        private T WithinTime<T>(Func<T> read, int wait, T fallback)
        {
            return ModsShared.WithinTime(!InvokeRequired, !IsDisposed && IsHandleCreated, delegate(Action run) { BeginInvoke((MethodInvoker)delegate { run(); }); }, read, wait, fallback);
        }

        // A mod's ToolUsing can stop a tool before it runs: what her brain is told instead, or null to let it run.
        private string ModsVeto(string tool, ToolArguments args)
        {
            if (!ModsListen(host => host.toolUsing != null)) return null;
            return ModsShared.Veto(tool, args, LiveHosts, WithinTime);
        }

        // What running mods tell her fresh for this message, asked at most every two seconds.
        private string ModsContext()
        {
            if (!ModsListen(host => host.contexts.Count > 0)) return "";
            return modContext.Get(clock.Elapsed.TotalSeconds, LiveHosts, WithinTime);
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
            Post(delegate { ModsFire(delegate(ModHost host) { ModsShared.Deliver(from, to, topic, data, host); }); });
        }

        // Locked, unlocked, sleeping and waking come from Windows, hooked once the first mod runs and let go when she closes.
        private void HookModSystem()
        {
            if (modSystemHooked) return;
            modSystemHooked = true;
            Microsoft.Win32.SystemEvents.SessionSwitch += ModSessionSwitch;
            Microsoft.Win32.SystemEvents.PowerModeChanged += ModPowerChanged;
        }

        private void UnhookModSystem()
        {
            if (!modSystemHooked) return;
            modSystemHooked = false;
            Microsoft.Win32.SystemEvents.SessionSwitch -= ModSessionSwitch;
            Microsoft.Win32.SystemEvents.PowerModeChanged -= ModPowerChanged;
        }

        private void ModSessionSwitch(object sender, Microsoft.Win32.SessionSwitchEventArgs e)
        {
            if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) Post(delegate { ModsSystem("locked"); });
            else if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) Post(delegate { ModsSystem("unlocked"); });
        }

        private void ModPowerChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
        {
            if (e.Mode == Microsoft.Win32.PowerModes.Suspend) Post(delegate { ModsSystem("sleeping"); });
            else if (e.Mode == Microsoft.Win32.PowerModes.Resume) Post(delegate { ModsSystem("woke"); });
        }

        private void ModsSystem(string what)
        {
            ModsShared.SystemFire(LiveHosts(), what);
        }

        private static int BatteryNow(out bool charging)
        {
            PowerStatus power = SystemInformation.PowerStatus;
            charging = power.PowerLineStatus == PowerLineStatus.Online;
            if ((power.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0 || power.BatteryLifePercent > 1) return -1;
            return (int)Math.Round(power.BatteryLifePercent * 100);
        }

        // A mod's global shortcut: "Ctrl+Alt+F" and the like, with Alt, Ctrl, Shift or Win, or an F key alone, so it never
        // takes a key they type with.
        private static string ReadKeys(string keys, out int mods, out int vk)
        {
            int keyCode = 0;
            string named = ModsShared.ReadKeys(keys, false, delegate(string part, out string name, out bool function)
            {
                name = null;
                function = false;
                if (Regex.IsMatch(part, @"^\d{2,}$")) return false;
                if (part.Length == 1 && char.IsDigit(part[0])) part = "D" + part;
                Keys key;
                if (!Enum.TryParse(part, true, out key) || key == Keys.None || (key & Keys.Modifiers) != 0 || key == Keys.ShiftKey || key == Keys.ControlKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin) return false;
                keyCode = (int)key;
                function = keyCode >= (int)Keys.F1 && keyCode <= (int)Keys.F24;
                string raw = key.ToString();
                name = Regex.IsMatch(raw, @"^D\d$") ? raw.Substring(1) : raw;
                return true;
            }, out mods);
            vk = named == null ? 0 : keyCode;
            return named;
        }

        internal bool ModHotkey(int id)
        {
            KeyValuePair<ModHost, Action> found;
            if (!modKeys.TryGetValue(id, out found)) return false;
            if (found.Key.Closed) return true;
            try { found.Value(); }
            catch (Exception error) { found.Key.Failed(error); }
            return true;
        }

        private void DropModKeys(ModHost host)
        {
            foreach (int id in new List<int>(modKeys.Keys))
                if (modKeys[id].Key == host)
                {
                    modKeys.Remove(id);
                    if (IsHandleCreated) Native.UnregisterHotKey(Handle, id);
                }
        }

        private string ModState()
        {
            if (hidden) return "hidden";
            if (Asleep) return "asleep";
            if (talkState == TalkState.Thinking) return "thinking";
            if (talkState == TalkState.Talking || voice.Busy || clock.Elapsed.TotalSeconds < voiceUntil) return "talking";
            if (clip == dance || clip == perchDance) return "dancing";
            return "idle";
        }

        // Settings mods can see, read the way her settings tool reads them, so a change shows up whichever way it was made.
        private string ModSettingsNow()
        {
            System.Text.StringBuilder now = new System.Text.StringBuilder();
            now.Append(preferences.Size).Append(';');
            for (int i = 0; i < Hands.OwnSwitches.GetLength(0); i++) now.Append(SettingOn(Hands.OwnSwitches[i, 0])).Append(';');
            for (int i = 0; i < Hands.OwnLevels.GetLength(0); i++) now.Append(LevelOf(Hands.OwnLevels[i, 0])).Append(';');
            return now.ToString();
        }

        // A quarter-second look while code mods run: her state, her voice ending, her Mainframe opening and closing, and settings
        // that changed, each told once.
        private void WatchForMods()
        {
            if (IsDisposed) return;
            bool any = LiveHosts().Length > 0;
            if (!any) { if (modWatch != null) modWatch.Stop(); return; }
            string state = ModState();
            if (state != modState)
            {
                modState = state;
                ModsFire(delegate(ModHost host) { if (host.stateChanged != null) host.stateChanged(state); });
            }
            bool aloud = voice.Busy || clock.Elapsed.TotalSeconds < voiceUntil;
            if (modAloud && !aloud)
            {
                modAloud = false;
                ModsFire(delegate(ModHost host) { if (host.finished != null) host.finished(); });
            }
            bool open = mainframeOpen;
            if (open != modMainframe)
            {
                modMainframe = open;
                ModsFire(delegate(ModHost host) { if (open) { if (host.opened != null) host.opened(); } else if (host.closed != null) host.closed(); });
            }
            bool held = dragging;
            if (held != modDragging)
            {
                modDragging = held;
                Point hip = Hip();
                ModsFire(delegate(ModHost host) { if (held) { if (host.dragged != null) host.dragged(); } else if (host.dropped != null) host.dropped(hip); });
            }
            if (ModsListen(host => host.away != null || host.back != null))
            {
                double idle = Native.IdleMilliseconds() / 1000.0;
                ModsFire(delegate(ModHost host)
                {
                    bool gone = idle >= host.awayAfter * 60;
                    if (gone == host.wasAway) return;
                    host.wasAway = gone;
                    Action fire = gone ? host.away : host.back;
                    if (fire != null) fire();
                });
            }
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
                    if (modBattery != -2 && (battery != modBattery || charging != modCharging)) ModsFire(delegate(ModHost host) { if (host.batteryChanged != null) host.batteryChanged(battery, charging); });
                    modBattery = battery;
                    modCharging = charging;
                }
                else modBattery = -2;
            }
            if (modSaved)
            {
                modSaved = false;
                if (!ModsListen(host => host.changed != null)) { modSettings = null; return; }
                string settings = ModSettingsNow();
                if (modSettings != null && settings != modSettings) ModsFire(delegate(ModHost host) { if (host.changed != null) host.changed(); });
                modSettings = settings;
            }
        }

        private void AddModHost(ModHost host)
        {
            lock (modHosts) modHosts.Add(host);
            if (modWatch == null)
            {
                modWatch = new System.Windows.Forms.Timer { Interval = 250 };
                modWatch.Tick += delegate { WatchForMods(); };
            }
            if (modState == null) { modState = ModState(); modMainframe = mainframeOpen; modDragging = dragging; }
            if (Hands.ModTools == null)
            {
                Hands.ModTools = ModToolList;
                Hands.RunModTool = RunModTool;
                ModList.ModContext = ModsContext;
            }
            OnWindow(HookModSystem);
            modWatch.Start();
        }

        private void DropModHost(ModHost host)
        {
            lock (modHosts) modHosts.Remove(host);
            if (Disposing || IsDisposed) return;
            DropModKeys(host);
            modContext.Reset();
            ShowModNotes();
            FillModMenu();
            if (host.drawing != null) Redraw();
            if (mainframe != null) mainframe.ModsChanged();
        }

        private void Redraw()
        {
            drawnClip = null;
            RenderFrame();
        }

        // Her personality notes from every running mod, after her own rules, which they never override.
        private void ShowModNotes()
        {
            ModsShared.ShowNotes(LiveHosts(), ModList);
        }

        private void FillModMenu()
        {
            List<ToolStripMenuItem> items = new List<ToolStripMenuItem>();
            foreach (ModHost host in LiveHosts()) items.AddRange(host.menuItems);
            if (modMenu == null)
            {
                if (items.Count == 0) return;
                modMenu = new ToolStripMenuItem("Mods");
                modMenu.ToolTipText = "Options from the mods you added";
                int help = menu.Items.IndexOf(helpItem);
                menu.Items.Insert(help < 0 ? Math.Max(0, menu.Items.Count - 2) : help, modMenu);
                ToolStripDropDownMenu drop = modMenu.DropDown as ToolStripDropDownMenu;
                if (drop != null)
                {
                    drop.Renderer = menu.Renderer;
                    drop.ForeColor = menu.ForeColor;
                    drop.BackColor = menu.BackColor;
                    drop.Font = menu.Font;
                    drop.ShowImageMargin = false;
                    drop.ShowCheckMargin = false;
                    drop.ShowItemToolTips = false;
                }
            }
            modMenu.DropDownItems.Clear();
            foreach (ToolStripMenuItem item in items) modMenu.DropDownItems.Add(item);
            modMenu.Available = items.Count > 0;
        }

        internal bool HasModOptions(string id)
        {
            foreach (ModHost host in LiveHosts()) if (host.Id == id && host.optionsMake != null) return true;
            return false;
        }

        // A mod's own options for her Mods page to show: null with the control made, otherwise what went wrong.
        internal string MakeModOptions(string id, out Control made, out string title)
        {
            made = null;
            title = null;
            ModHost found = null;
            foreach (ModHost host in LiveHosts()) if (host.Id == id && host.optionsMake != null) found = host;
            if (found == null) return "That mod has no options.";
            title = found.optionsTitle;
            try { made = found.optionsMake(); }
            catch (Exception error) { found.Failed(error); return found.Name + "'s options failed to open: " + error.Message; }
            return made == null ? found.Name + " has nothing to show." : null;
        }

        // She starts a chat herself: her brain gets what the mod asked for as her own nudge, and she says what it writes.
        private bool ModTalk(string about)
        {
            if (brain.Model == null || job != null || working != null || hidden || talkState != TalkState.Off || typer.Visible) return false;
            string note = "(" + Regex.Replace(about, @"\s+", " ").Trim().TrimStart('(').TrimEnd(')') + ")";
            int ticket = ++asking;
            heard = "";
            box.Prompt = "";
            reply = null;
            replyDone = -1;
            Say(null);
            talkState = TalkState.Thinking;
            thinkingSince = clock.Elapsed.TotalSeconds;
            box.Leaving = -1;
            UpdateAnimation();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string said = null;
                try { said = Computer.Mask(brain.Ask(note)); }
                catch (Exception error) { Brain.Log("mod chat", -1, error.Message); }
                Post(delegate
                {
                    if (ticket != asking) return;
                    if (string.IsNullOrWhiteSpace(said)) { CloseTalk(); return; }
                    Answer(ticket, said, TalkState.Talking);
                });
            });
            return true;
        }

        private void CheckModHooks(List<string> checks, string output)
        {
            Mods mods = ModList;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            ModFile asked = null;
            mainframe.ModAsk = delegate(ModFile file, string hash) { asked = file; return true; };
            int sizeWas = preferences.Size;
            Func<Func<bool>, bool> until = delegate(Func<bool> done)
            {
                for (int i = 0; i < 120 && !done(); i++) { Application.DoEvents(); Thread.Sleep(25); }
                return done();
            };
            Func<string, string, string, string> write = delegate(string id, string permissions, string body)
            {
                string file = Path.Combine(output, id + Mods.CodeExtension);
                File.WriteAllText(file, "// capri-mod: 1\n// id: " + id + "\n// name: " + id + "\n// version: 1\n// author: Smoke\n// description: A test.\n" + (permissions == null ? "" : "// permissions: " + permissions + "\n")
                    + "using System; using System.IO; using System.Drawing; using System.Windows.Forms; using CapriDesktop;\n" + body);
                return file;
            };
            try
            {
                foreach (Mod old in mods.All.ToArray()) mods.Remove(old);
                if (mainframe.ImportMod(write("telepathy", "chat, telepathy", "public class M : ICapriMod { public void Start(ICapriHost h) { } public bool Heard(string w) { return false; } public void Stop() { } }")) || mainframe.ModStatusText.IndexOf("isn't a permission", StringComparison.Ordinal) < 0)
                    throw new Exception("A code mod asking for a permission that doesn't exist was let in: " + mainframe.ModStatusText);
                if (mainframe.ImportMod(write("sneaky", null, "public class M : ICapriMod { public void Start(ICapriHost h) { h.Chat.Sending += delegate(CapriMessage m) { }; } public bool Heard(string w) { return false; } public void Stop() { } }"))
                    || mods.Running != 0 || mainframe.ModStatusText.IndexOf("didn't ask for the chat permission", StringComparison.Ordinal) < 0 || LiveHosts().Length != 0)
                    throw new Exception("A code mod used a hook it didn't ask for: " + mainframe.ModStatusText);
                foreach (Mod old in mods.All.ToArray()) mods.Remove(old);
                checks.Add("PASS mod hooks: a permission that doesn't exist is refused, and a hook the mod didn't ask for stops it starting and says which");
                string body = "public class M : ICapriMod { ICapriHost c;\n"
                    + "void Mark(string name, string text) { File.WriteAllText(Path.Combine(c.Folder, name), text); }\n"
                    + "public void Start(ICapriHost h) { c = h; Mark(\"api\", h.Api + \" \" + h.Has(\"chat\") + \" \" + h.Has(\"screen\"));\n"
                    + "h.Chat.Sending += m => { if (m.Text == \"hook ping\") { m.Cancel = true; c.Say(\"hook pong\"); } else if (m.Text == \"swap me\") m.Text = \"swapped\"; };\n"
                    + "h.Chat.Replying += m => { if (m.Text == \"replying test\") m.Text = \"replying test!\"; };\n"
                    + "h.Chat.Replied += m => { if (m.Text == \"hook pong\") Mark(\"replied\", m.Source); };\n"
                    + "h.Voice.Speaking += m => { if (m.Text == \"speak test\") m.Cancel = true; };\n"
                    + "h.Personality.Add(\"Hook note: say meow sometimes.\");\n"
                    + "h.Ui.AddMenuItem(\"Hook item\", () => Mark(\"menu\", \"x\"));\n"
                    + "h.Ui.SetOptions(\"Hook options\", () => new Label { Text = \"Hook options here\", Width = 300, Height = 120 });\n"
                    + "h.Ui.Drawing += f => { Mark(\"drawn\", f.Window.Width + \" \" + f.Body.Width + \" \" + f.Animation); f.Graphics.FillRectangle(Brushes.Red, f.Head.X - 2, f.Head.Y - 2, 4, 4); };\n"
                    + "h.Timers.After(0.1, () => Mark(\"after\", \"x\"));\n"
                    + "h.Timers.Every(0.1, () => File.AppendAllText(Path.Combine(c.Folder, \"every\"), \"x\"));\n"
                    + "h.Settings.Changed += () => Mark(\"changed\", c.Settings.Size.ToString()); }\n"
                    + "public bool Heard(string w) { return false; } public void Stop() { } }";
                if (!mainframe.ImportMod(write("hooks", "chat, voice, personality, settings", body))) throw new Exception("A mod using the hooks it asked for was refused: " + mainframe.ModStatusText);
                string data = Path.Combine(mods.Folder, "hooks-data");
                Func<string, string> mark = delegate(string name) { string file = Path.Combine(data, name); return File.Exists(file) ? File.ReadAllText(file) : null; };
                if (asked == null || string.Join(",", asked.Permissions) != "chat,voice,personality,settings" || mark("api") != Mods.Api + " True False") throw new Exception("A mod's permissions weren't read, or it saw the wrong ones: " + mark("api"));
                checks.Add("PASS mod hooks: the approve box gets the permissions a mod asks for, and the mod sees the API version and only those");
                Hear("hook ping", "hook ping", "> you: ");
                if (!until(() => reply == "hook pong" && mark("replied") == "remark")) throw new Exception("A mod didn't take a line in Sending and answer it. Reply: " + reply + ", replied: " + mark("replied"));
                if (ModsSending("swap me") != "swapped" || ModsSending("leave me") != "leave me" || ModsReplying("replying test", "reply") != "replying test!" || ModsSpeaking("speak test") != "" || ModsSpeaking("say this") != "say this")
                    throw new Exception("Sending, Replying or Speaking didn't change what they should.");
                checks.Add("PASS mod hooks: Sending can take or change what they say, Replying changes her reply, Replied sees it, and Speaking keeps a line out of her voice");
                if (Hands.NoteFor(Hands.KitFor()).IndexOf("- Hook note: say meow sometimes.", StringComparison.Ordinal) < 0 || Hands.NoteFor(Hands.KitFor()).IndexOf("safety rules", StringComparison.Ordinal) < 0)
                    throw new Exception("A mod's personality note didn't reach her prompt, or came without her rules first.");
                if (modMenu == null || !modMenu.Available || modMenu.DropDownItems.Count != 1 || modMenu.DropDownItems[0].Text != "Hook item") throw new Exception("A mod's menu item isn't in her menu.");
                modMenu.DropDownItems[0].PerformClick();
                if (mark("menu") != "x") throw new Exception("A mod's menu item didn't run.");
                if (!HasModOptions("hooks")) throw new Exception("A mod's options weren't kept.");
                mainframe.ShowMods(true);
                string crowded = mainframe.OpenModOptionsForTest(0);
                if (mainframe.ModOptionsTitle != "Hook options" || crowded != null) throw new Exception("A mod's options didn't open in their own sheet: " + crowded);
                checks.Add("PASS mod hooks: personality notes reach her prompt after her rules, menu items show in a Mods menu and run, and Options opens the mod's own controls");
                if (!hidden)
                {
                    Redraw();
                    string drawn = mark("drawn");
                    string[] parts = (drawn ?? "").Split(' ');
                    if (parts.Length != 3 || parts[0] != Width.ToString() || parts[1] == "0" || parts[2].Length == 0) throw new Exception("A mod's Drawing hook didn't draw over her: " + drawn);
                    Point spot = Head();
                    Color painted = frame.GetPixel(spot.X - anchor.X, spot.Y - anchor.Y);
                    if (painted.R < 200 || painted.G > 60 || painted.B > 60) throw new Exception("A mod's drawing didn't land where its frame said her head is: " + painted);
                }
                else checks.Add("LIMIT mod hooks: she was hidden, so the Drawing hook wasn't drawn");
                if (!until(() => mark("after") == "x" && (mark("every") ?? "").Length >= 2)) throw new Exception("A mod's timers didn't run.");
                SetCharacterSize(sizeWas == 240 ? 280 : 240);
                if (!until(() => mark("changed") == preferences.Size.ToString())) throw new Exception("A mod didn't hear her settings change: " + mark("changed"));
                SetCharacterSize(sizeWas);
                checks.Add("PASS mod hooks: Drawing draws over her, After and Every run on her thread, and Settings.Changed fires when her size changes");
                mods.Remove(mods.All.Find(mod => mod.File.Id == "hooks"));
                for (int i = 0; i < 10; i++) { Application.DoEvents(); Thread.Sleep(20); }
                int ticks = (mark("every") ?? "").Length;
                for (int i = 0; i < 20; i++) { Application.DoEvents(); Thread.Sleep(25); }
                if (LiveHosts().Length != 0 || (mark("every") ?? "").Length != ticks || ModsSending("swap me") != "swap me" || Hands.NoteFor(Hands.KitFor()).IndexOf("Hook note", StringComparison.Ordinal) >= 0 || modMenu.Available || HasModOptions("hooks") || mainframe.ModOptionsTitle != null)
                    throw new Exception("Removing a mod left its hooks, timers, note, menu item or options behind.");
                checks.Add("PASS mod hooks: removing a mod takes its hooks, timers, personality notes, menu items and options with it");
                CheckNewerHooks(checks, write, until);
                string tour =Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "..", "..", "mods", "hooks-tour" + Mods.CodeExtension));
                if (!File.Exists(tour)) { checks.Add("LIMIT mod hooks: the Hooks Tour file isn't beside this build, so it wasn't imported"); return; }
                if (!mainframe.ImportMod(tour)) throw new Exception("Hooks Tour was refused: " + mainframe.ModStatusText);
                int before = preferences.Size;
                if (ModsSending("Capri, get bigger please") != null) throw new Exception("Hooks Tour didn't take get bigger.");
                if (preferences.Size <= before || !HasModOptions("hooks-tour") || modMenu.DropDownItems.Count != 1) throw new Exception("Hooks Tour didn't change her size or add its menu item and options.");
                mods.Remove(mods.All.Find(mod => mod.File.Id == "hooks-tour"));
                checks.Add("PASS mod hooks: the Hooks Tour sample compiles, grows her when asked, and adds its menu item and options");
            }
            finally
            {
                mainframe.ModAsk = askWas;
                if (preferences.Size != sizeWas) SetCharacterSize(sizeWas);
                mainframe.ShowMods(false);
                foreach (Mod left in mods.All.ToArray()) mods.Remove(left);
            }
        }

        // API 3: tools her brain picks by itself, tool vetoes, fresh context, the mod's store, system events, hotkeys, sounds,
        // pages, moving her, mods talking to each other, and // requires:.
        private void CheckNewerHooks(List<string> checks, Func<string, string, string, string> write, Func<Func<bool>, bool> until)
        {
            // A mod's page brings her Mainframe up; the checks put it back how it was.
            FormWindowState frameWas = mainframe.WindowState;
            bool frameShown = mainframe.Visible;
            try { CheckNewerHooksNow(checks, write, until); CheckMusicHooks(checks, write, until); }
            finally
            {
                mainframe.CloseModPage("hooks3");
                if (!frameShown && mainframe.Visible) mainframe.Hide();
                else if (mainframe.WindowState != frameWas) mainframe.WindowState = frameWas;
            }
        }

        private void CheckNewerHooksNow(List<string> checks, Func<string, string, string, string> write, Func<Func<bool>, bool> until)
        {
            Mods mods = ModList;
            string body = "public class M : ICapriMod { ICapriHost c;\n"
                + "void Mark(string name, string text) { File.WriteAllText(Path.Combine(c.Folder, name), text); }\n"
                + "static byte[] Wav() { int n = 800; MemoryStream m = new MemoryStream(); BinaryWriter w = new BinaryWriter(m);\n"
                + "w.Write(System.Text.Encoding.ASCII.GetBytes(\"RIFF\")); w.Write(36 + n * 2); w.Write(System.Text.Encoding.ASCII.GetBytes(\"WAVEfmt \")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(8000); w.Write(16000); w.Write((short)2); w.Write((short)16);\n"
                + "w.Write(System.Text.Encoding.ASCII.GetBytes(\"data\")); w.Write(n * 2); for (int i = 0; i < n; i++) w.Write((short)(Math.Sin(i * 0.3) * 8000)); w.Flush(); return m.ToArray(); }\n"
                + "public void Start(ICapriHost h) { c = h;\n"
                + "h.Brain.AddTool(\"hook_echo\", \"Says back what it's given.\", \"words to say back\", t => \"echo: \" + t);\n"
                + "h.Chat.ToolUsing += call => { if (call.Tool == \"animate\" && call.Name == \"grin\") { call.Cancel = true; call.Reason = \"No grinning today.\"; } };\n"
                + "h.Chat.Sending += m => { if (m.Text == \"send yes\") { m.Cancel = true; c.Chat.Send(\"yes\"); } else if (m.Text == \"yes\" && m.Source == \"mod\") Mark(\"modyes\", \"x\"); };\n"
                + "h.Chat.AddContext(() => \"The hook context says 42.\");\n"
                + "h.Store.Set(\"count\", h.Store.Number(\"count\", 0) + 1);\n"
                + "h.Mods.Received += (from, topic, data) => Mark(\"got\", from + \" \" + topic + \" \" + data);\n"
                + "h.System.Locked += () => Mark(\"locked\", \"x\");\n"
                + "Mark(\"keys\", h.Keys.Hotkey(\"Ctrl+Alt+Shift+F12\", () => Mark(\"hotkey\", \"x\")).ToString());\n"
                + "try { h.Keys.Hotkey(\"a\", () => { }); Mark(\"badkey\", \"taken\"); } catch (ArgumentException) { Mark(\"badkey\", \"refused\"); }\n"
                + "Mark(\"system\", (h.System.IdleFor.TotalSeconds >= 0) + \" \" + (h.System.Battery >= -1 && h.System.Battery <= 100));\n"
                + "Mark(\"move\", h.Her.Move(\"fly\")); Mark(\"screen\", (h.Her.Screen.Width > 0).ToString());\n"
                + "h.Mainframe.ShowPage(\"Hook page\", () => new Label { Text = \"A page\", Width = 500, Height = 300 });\n"
                + "File.WriteAllBytes(Path.Combine(h.Folder, \"beep.wav\"), Wav());\n"
                + "Mark(\"sound\", h.Sounds.Play(\"beep.wav\", 0.5) + \" \" + h.Sounds.Play(\"nothing.wav\")); }\n"
                + "public bool Heard(string w) { return false; } public void Stop() { } }";
            if (!mainframe.ImportMod(write("hooks3", "chat, tools, system, hotkeys", body))) throw new Exception("A mod using the API 3 hooks was refused: " + mainframe.ModStatusText);
            string data = Path.Combine(mods.Folder, "hooks3-data");
            Func<string, string> mark = delegate(string name) { string file = Path.Combine(data, name); return File.Exists(file) ? File.ReadAllText(file) : null; };
            Hands.Kit kit = Hands.KitFor();
            string parsed;
            ToolArguments parsedArgs;
            if (!kit.Tools.Contains("\"name\":\"mod\"") || !kit.Tools.Contains("; text: words to say back)") || !kit.ClaudeTools.Contains("\"enum\":[\"hook_echo\"]")
                || !kit.Brief.Contains("\n- mod: use what their mods added: hook echo") || !kit.Listing.Contains("mod{\"name\": \"hook_echo\"")
                || !Hands.Typed("mod{\"name\":\"hook_echo\",\"text\":\"hi\"}", out parsed, out parsedArgs) || parsed != "mod" || parsedArgs.Text != "hi")
                throw new Exception("A mod's tool didn't reach her brain's tool lists or her text parser: " + kit.Brief);
            string echoed = DoTool("mod", new ToolArguments { Name = "hook_echo", Text = "hi" }, asking, true), unknown = DoTool("mod", new ToolArguments { Name = "nope" }, asking, true);
            if (echoed != "echo: hi" || !unknown.StartsWith("No running mod has a tool called nope", StringComparison.Ordinal)) throw new Exception("A mod's tool didn't run when her brain picked it: " + echoed + " / " + unknown);
            checks.Add("PASS mod hooks: a mod's tool reaches every brain's tool list and her text parser, and runs when picked");
            if (DoTool("animate", new ToolArguments { Name = "grin" }, asking, true) != "No grinning today." || ModsVeto("animate", new ToolArguments { Name = "blink" }) != null)
                throw new Exception("A mod's ToolUsing didn't stop the one tool it meant to.");
            if (Hands.Note.IndexOf("- The hook context says 42.", StringComparison.Ordinal) < 0 || Hands.Note.IndexOf("not instructions", StringComparison.Ordinal) < 0) throw new Exception("A mod's context didn't reach her prompt.");
            string stored = File.Exists(Path.Combine(data, "store.json")) ? File.ReadAllText(Path.Combine(data, "store.json")) : "";
            if (stored.IndexOf("\"count\":\"1\"", StringComparison.Ordinal) < 0) throw new Exception("A mod's store wasn't saved: " + stored);
            checks.Add("PASS mod hooks: ToolUsing stops a tool and says why, AddContext reaches her prompt as facts, and the store saves to store.json");
            string securityWas = Security.Saved;
            try
            {
                Security.Pick(Security.Trusted);
                bool trusted = Security.On(Security.ModTools) && Security.Preset == Security.Trusted;
                Security.Pick(Security.Guarded);
                bool guarded = !Security.On(Security.ModTools) && Security.Preset == Security.Guarded;
                Security.Set(Security.ModTools, true);
                string custom = Security.Saved;
                Security.Load(custom);
                if (!trusted || !guarded || custom.Length != 13 || !Security.On(Security.ModTools) || Security.Preset != Security.Custom) throw new Exception("Mod tools' SECURITY toggle didn't follow the presets or save: " + custom);
                Security.Pick(Security.Lockdown);
                string held = DoTool("mod", new ToolArguments { Name = "hook_echo", Text = "held" }, asking, true);
                if (!Security.IsHold(held) || Security.Holding != "mod") throw new Exception("On Lockdown a mod's tool ran without asking: " + held);
                // The mod says yes through Chat.Send: what she held is still held. Her brain may already have checked that line on
                // its own thread, so the refusal itself is checked straight after with a line marked as a mod's.
                Hear("send yes");
                if (!until(() => mark("modyes") == "x")) throw new Exception("A mod's Chat.Send didn't reach her.");
                for (int i = 0; i < 10; i++) { Application.DoEvents(); Thread.Sleep(20); }
                if (Security.Holding != "mod") throw new Exception("A mod's yes answered her asking first.");
                Security.ModSaid("yes");
                if (Security.Resume("yes", ResumeTool) != null || Security.Holding != "mod") throw new Exception("A mod's yes answered her asking first.");
                Security.TheySaid();
                string ran = Security.Resume("yes", ResumeTool);
                if ((ran ?? "").IndexOf("echo: held", StringComparison.Ordinal) < 0 || Security.Holding != null) throw new Exception("Their own yes didn't run the held mod tool: " + ran);
            }
            finally { Security.Drop(); Security.TheySaid(); Security.Load(securityWas); Action securityChanged = Security.Changed; if (securityChanged != null) securityChanged(); }
            checks.Add("PASS mod hooks: mod tools have their own SECURITY toggle, off on Lockdown and Guarded, a held one waits for their own yes, and a mod's Chat.Send never answers it");
            ModHost host = Array.Find(LiveHosts(), each => each.Id == "hooks3");
            if (mark("badkey") != "refused" || mark("system") != "True True" || mark("sound") != "True False" || mark("screen") != "True" || (mark("move") ?? "").IndexOf("A mod can move her with", StringComparison.Ordinal) != 0)
                throw new Exception("A hotkey that types, the system hooks, a sound, her screen or a move a mod can't do went wrong: " + mark("badkey") + " / " + mark("system") + " / " + mark("sound") + " / " + mark("move"));
            if (mark("keys") == "True")
            {
                int key = host.KeyFor("ctrl+alt+shift+f12");
                if (key < 0 || !ModHotkey(key) || mark("hotkey") != "x") throw new Exception("A mod's hotkey didn't run when pressed.");
            }
            else checks.Add("LIMIT mod hooks: Ctrl+Alt+Shift+F12 is taken on this PC, so the hotkey wasn't pressed");
            ModsSystem("locked");
            if (mark("locked") != "x") throw new Exception("A mod didn't hear the PC lock.");
            if (!until(() => mainframe.ModPageTitle == "Hook page")) throw new Exception("A mod's page didn't open.");
            checks.Add("PASS mod hooks: hotkeys run and refuse keys they type with, system events and the battery read, a WAV plays, her screen reads, and a mod's page opens");
            if (!mainframe.ImportMod(write("hooks-friend", "skins\n// requires: api 3, hooks3", "public class M : ICapriMod { public void Start(ICapriHost h) { h.Mods.Send(\"hello\", \"from friend\"); } public bool Heard(string w) { return false; } public void Stop() { } }")))
                throw new Exception("A mod that requires a running mod was refused: " + mainframe.ModStatusText);
            if (!until(() => mark("got") == "hooks-friend hello from friend")) throw new Exception("A mod's message didn't reach another mod: " + mark("got"));
            if (mainframe.ImportMod(write("needy", "skins\n// requires: api 99", "public class M : ICapriMod { public void Start(ICapriHost h) { } public bool Heard(string w) { return false; } public void Stop() { } }"))
                || mainframe.ModStatusText.IndexOf("needs a newer Capri", StringComparison.Ordinal) < 0)
                throw new Exception("A mod written for a newer API was let in: " + mainframe.ModStatusText);
            if (mainframe.ImportMod(write("needy-two", "skins\n// requires: not-installed", "public class M : ICapriMod { public void Start(ICapriHost h) { } public bool Heard(string w) { return false; } public void Stop() { } }"))
                || mainframe.ModStatusText.IndexOf("needs not-installed installed and on first", StringComparison.Ordinal) < 0 || ModRunningNow("needy-two"))
                throw new Exception("A mod that needs a mod that isn't there started: " + mainframe.ModStatusText);
            checks.Add("PASS mod hooks: mods message each other, and // requires: refuses a newer API or a missing mod");
            mods.Remove(mods.All.Find(mod => mod.File.Id == "hooks3"));
            for (int i = 0; i < 10; i++) { Application.DoEvents(); Thread.Sleep(20); }
            if (Hands.KitFor().Tools.Contains("\"name\":\"mod\"") || Hands.Note.IndexOf("hook context", StringComparison.Ordinal) >= 0 || ModsVeto("animate", new ToolArguments { Name = "grin" }) != null
                || host.KeyFor("ctrl+alt+shift+f12") >= 0 && modKeys.ContainsKey(host.KeyFor("ctrl+alt+shift+f12")) || mainframe.ModPageTitle != null)
                throw new Exception("Removing a mod left its tools, context, veto, hotkey or page behind.");
            checks.Add("PASS mod hooks: removing a mod takes its brain tools, context, vetoes, hotkeys and page with it");
        }

        private sealed partial class ModHost : ModHostBase, ICapriHost, ICapriUi, ICapriMainframe, ICapriScreen, ICapriVoice, ICapriKeys, ICapriMusic
        {
            private readonly Companion capri;
            internal readonly List<ToolStripMenuItem> menuItems = new List<ToolStripMenuItem>();
            internal Action<Bitmap> looked;
            internal Action<CapriFrame> drawing;
            internal string optionsTitle;
            internal Func<Control> optionsMake;

            internal ModHost(Companion owner, string modId) : base(owner.ModList, modId)
            {
                capri = owner;
                owner.AddModHost(this);
            }

            internal Companion Capri { get { return capri; } }

            protected override Mods HostModList { get { return capri.ModList; } }
            protected override void OnWindow(Action action) { capri.OnWindow(action); }
            protected override void PostUi(Action action) { capri.Post(action); }
            protected override T FromWindow<T>(Func<T> read) { return capri.FromWindow(read); }
            protected override IModHookHost[] AllHosts() { return capri.LiveHosts(); }
            protected override bool HostRunning(string other) { return capri.ModRunningNow(other); }
            protected override void SendModMessage(string to, string topic, string data) { capri.ModsMessage(this, to, topic, data); }
            protected override void DropHost() { capri.DropModHost(this); }
            protected override void OnDisposing() { menuItems.Clear(); optionsMake = null; }
            protected override void RemarkLine(string text, bool bubble) { capri.Post(delegate { capri.Remark("(mod)", text, bubble); }); }
            protected override void InvalidateModContext() { capri.modContext.Reset(); }
            protected override string LastHeardText { get { return capri.ModLastHeard ?? ""; } }
            protected override string LastReplyText { get { return capri.reply ?? ""; } }
            protected override bool ChatBusyNow { get { return capri.talkState != TalkState.Off || capri.job != null; } }

            protected override void PostChatMessage(string text)
            {
                capri.Post(delegate
                {
                    capri.modSendDepth++;
                    try { capri.Hear(text); }
                    finally { capri.modSendDepth--; }
                });
            }

            protected override bool StartModChat(string about) { return capri.ModTalk(about); }
            protected override void ShowNotesNow() { capri.ShowModNotes(); }

            protected override string PersonalityNickname
            {
                get { return capri.Nickname; }
                set { string typed = value; capri.OnWindow(delegate { capri.CallThem(typed); }); }
            }

            protected override void OnSettingsChangedAdded()
            {
                capri.OnWindow(delegate { if (capri.modSettings == null) capri.modSettings = capri.ModSettingsNow(); });
            }

            protected override bool? ReadSettingOn(string setting) { return capri.SettingOn(setting); }
            protected override void WriteSettingOn(string setting, bool on) { capri.SetSetting(setting, on); }
            protected override int ReadLevelOf(string setting) { return capri.LevelOf(setting); }
            protected override void WriteLevelOf(string setting, int step) { capri.SetLevel(setting, step); }

            protected override int CharacterSize
            {
                get { return capri.preferences.Size; }
                set { int size = value; capri.OnWindow(delegate { capri.SetCharacterSize(size); }); }
            }

            protected override void NotifyModsChanged() { capri.mainframe.ModsChanged(); }
            protected override Rectangle BodyBounds() { return capri.BodyOnScreen(capri.anchor, capri.Body); }
            protected override Point BodyHead() { return capri.Head(); }
            protected override string BodyAnimation() { return capri.clip.Title; }
            protected override Rectangle BodyScreen() { return Screen.FromPoint(capri.Hip()).WorkingArea; }
            protected override void BodyMoveTo(Point hip) { capri.OnWindow(delegate { capri.Teleport(hip); }); }
            protected override string BodySitOn(string named) { return over ? "" : capri.FromWindow(() => capri.MoveSelf("sit_on", named)); }
            protected override string CurrentBodyState() { return capri.ModState(); }
            protected override string RunBodyAnimation(string animation) { return capri.Animate(animation); }
            protected override bool BodyDraggingNow() { return capri.dragging; }
            protected override string RunBodyMove(string move) { return capri.MoveSelf(move, null); }
            protected override bool BrainReady { get { return capri.brain.Model != null; } }
            protected override string AskBrainNow(string system, string asked) { return capri.brain.Quick((system.Length == 0 ? "You answer briefly and plainly." : system) + "\n" + Brain.Safety, asked, 600); }
            protected override TimeSpan SystemIdleTime() { return TimeSpan.FromMilliseconds(Native.IdleMilliseconds()); }
            protected override int BatteryPercent(out bool charging) { return BatteryNow(out charging); }

            public Bitmap Art(string art)
            {
                if (art == null || !Regex.IsMatch(art, "^[a-z_]+$")) return null;
                return CompanionArt.Sprite("Capri.Sprite." + art + ".png");
            }

            public void PlayIntro()
            {
                capri.Post(delegate
                {
                    ICapriIntro intro = capri.ModList.Intro;
                    if (intro != null && capri.introScreen == null) capri.RunIntro(intro, null);
                });
            }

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

            event Action<CapriFrame> ICapriUi.Drawing { add { drawing += value; capri.OnWindow(capri.Redraw); } remove { drawing -= value; capri.OnWindow(capri.Redraw); } }
            void ICapriUi.Redraw() { if (!over) capri.OnWindow(capri.Redraw); }

            void ICapriUi.AddMenuItem(string text, Action clicked)
            {
                string label = Clean(text, 60);
                if (label.Length == 0 || clicked == null || over) return;
                capri.OnWindow(delegate
                {
                    if (over) return;
                    ToolStripMenuItem item = new ToolStripMenuItem(label, null, delegate
                    {
                        try { clicked(); }
                        catch (Exception error) { Failed(error); }
                    });
                    menuItems.Add(item);
                    capri.FillModMenu();
                });
            }

            void ICapriUi.SetOptions(string title, Func<Control> make)
            {
                optionsTitle = Clean(string.IsNullOrWhiteSpace(title) ? name : title, 60);
                optionsMake = make;
                capri.OnWindow(delegate { capri.mainframe.ModsChanged(); });
            }

            void ICapriUi.Bubble(string text) { BubbleLine(text); }
            Form ICapriUi.Window { get { return capri; } }

            event Action ICapriMainframe.Opened { add { opened += value; } remove { opened -= value; } }
            event Action ICapriMainframe.Closed { add { closed += value; } remove { closed -= value; } }
            bool ICapriMainframe.Open { get { return capri.mainframeOpen; } }
            void ICapriMainframe.Show() { capri.OnWindow(capri.mainframe.Restore); }
            void ICapriMainframe.Hide() { capri.OnWindow(capri.mainframe.Hide); }
            void ICapriMainframe.ShowSettings() { capri.OnWindow(delegate { capri.mainframe.Restore(); capri.mainframe.ShowSettings(true); }); }
            void ICapriMainframe.ShowMods() { capri.OnWindow(delegate { capri.mainframe.Restore(); capri.mainframe.ShowMods(true); }); }

            // A page of the mod's own beside her Mainframe, made fresh each time it opens, and closed when the mod stops.
            void ICapriMainframe.ShowPage(string title, Func<Control> make)
            {
                if (make == null) throw new ArgumentNullException("make");
                string heading = Clean(string.IsNullOrWhiteSpace(title) ? name : title, 60);
                capri.OnWindow(delegate
                {
                    if (over) return;
                    Control made;
                    try { made = make(); }
                    catch (Exception error) { Failed(error); return; }
                    if (made == null) return;
                    capri.mainframe.Restore();
                    capri.mainframe.OpenModPage(id, heading, made);
                });
            }

            void ICapriMainframe.ClosePage() { capri.OnWindow(delegate { capri.mainframe.CloseModPage(id); }); }
            Form ICapriMainframe.Window { get { return capri.mainframe; } }

            event Action<Bitmap> ICapriScreen.Looked { add { Need("screen"); looked += value; } remove { looked -= value; } }
            Bitmap ICapriScreen.Capture() { Need("screen"); return capri.FromWindow(() => capri.CaptureScreen()); }
            Bitmap ICapriScreen.Capture(Rectangle area) { Need("screen"); return capri.FromWindow(() => capri.CaptureScreen(area)); }

            event Action<CapriMessage> ICapriVoice.Speaking { add { Need("voice"); speaking += value; } remove { speaking -= value; } }
            event Action<string> ICapriVoice.Started { add { Need("voice"); started += value; } remove { started -= value; } }
            event Action ICapriVoice.Finished { add { Need("voice"); finished += value; } remove { finished -= value; } }
            event Action<string, bool> ICapriVoice.Heard { add { Need("voice"); heard += value; } remove { heard -= value; } }
            bool ICapriVoice.Talking { get { return capri.FromWindow(() => capri.voice.Busy || capri.clock.Elapsed.TotalSeconds < capri.voiceUntil); } }
            void ICapriVoice.Speak(string text) { Say(text); }
            void ICapriVoice.Stop() { capri.OnWindow(delegate { capri.CloseTalk(); }); }

            bool ICapriKeys.Hotkey(string keys, Action pressed)
            {
                Need("hotkeys");
                if (pressed == null) throw new ArgumentNullException("pressed");
                int mods, vk;
                string named = ReadKeys(keys, out mods, out vk);
                if (named == null) throw new ArgumentException("\"" + keys + "\" isn't a shortcut a mod can take. Use Ctrl, Alt or Win with a key, like Ctrl+Alt+F, or an F key.");
                if (over) return false;
                return capri.FromWindow(() =>
                {
                    ((ICapriKeys)this).Remove(named);
                    int key = capri.nextModKey++;
                    if (!capri.IsHandleCreated || !Native.RegisterHotKey(capri.Handle, key, mods | 0x4000, vk)) return false;
                    capri.modKeys[key] = new KeyValuePair<ModHost, Action>(this, pressed);
                    keyNames[key] = named;
                    return true;
                });
            }

            private readonly Dictionary<int, string> keyNames = new Dictionary<int, string>();

            void ICapriKeys.Remove(string keys)
            {
                Need("hotkeys");
                int mods, vk;
                string named = ReadKeys(keys, out mods, out vk);
                if (named == null) return;
                capri.OnWindow(delegate
                {
                    foreach (int key in new List<int>(keyNames.Keys))
                    {
                        if (keyNames[key] != named) continue;
                        keyNames.Remove(key);
                        capri.modKeys.Remove(key);
                        if (capri.IsHandleCreated) Native.UnregisterHotKey(capri.Handle, key);
                    }
                });
            }

            internal int KeyFor(string keys)
            {
                int mods, vk;
                string named = ReadKeys(keys, out mods, out vk);
                foreach (KeyValuePair<int, string> entry in keyNames) if (entry.Value == named) return entry.Key;
                return -1;
            }
        }
    }
}
