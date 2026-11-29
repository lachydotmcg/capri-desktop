using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // A window with known controls for her Scanner to read. It's see-through and never takes focus, so nothing shows.
        private sealed class ScanTarget : Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
        }

        // Her scan reads this window from another thread, and every call it makes comes back to this one. A wait on a handle
        // lets those calls in at once, where a plain sleep held each one up and the read took seconds.
        private static void Pump(Func<bool> done, int ms)
        {
            Stopwatch waited = Stopwatch.StartNew();
            using (ManualResetEvent never = new ManualResetEvent(false))
                while (!done() && waited.ElapsedMilliseconds < ms) { Application.DoEvents(); never.WaitOne(5); }
        }

        // 21 controls with known names, help text, a tooltip, a shortcut and a password, and three lines of text.
        private static ScanTarget ScanCheckWindow(ToolTip tips)
        {
            ScanTarget form = new ScanTarget();
            form.Text = "Scanner check";
            form.FormBorderStyle = FormBorderStyle.FixedSingle;
            form.ShowInTaskbar = false;
            form.StartPosition = FormStartPosition.Manual;
            form.AutoScaleMode = AutoScaleMode.None;
            form.Opacity = 0;
            form.BackColor = Color.FromArgb(236, 238, 242);
            form.Font = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Pixel);
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            form.Bounds = new Rectangle(screen.Left + 80, screen.Top + 120, 900, 680);
            Button send = new Button { Text = "&Send", AccessibleDescription = "Sends the message", Bounds = new Rectangle(20, 90, 110, 32) };
            Button attach = new Button { Text = "Attach", Bounds = new Rectangle(220, 90, 110, 32) };
            tips.SetToolTip(attach, "Adds a file to your message");
            CheckBox mute = new CheckBox { Text = "Mute", Checked = true, AccessibleDescription = "Turns your mic off", Bounds = new Rectangle(420, 90, 110, 32) };
            TextBox search = new TextBox { AccessibleName = "Search messages", Bounds = new Rectangle(620, 94, 220, 24) };
            TextBox password = new TextBox { AccessibleName = "Password", UseSystemPasswordChar = true, Text = "hunter2-secret", Bounds = new Rectangle(20, 210, 220, 24) };
            Label talking = new Label { Text = "Ana is speaking", AutoSize = true, Location = new Point(300, 212) };
            Label greeting = new Label { Text = "Hola, ¿cómo estás?", AutoSize = true, Location = new Point(520, 212) };
            // A third line of text keeps OCR from reading what's behind this see-through window, which is the real screen.
            Label lunch = new Label { Text = "Lunch is at noon", AutoSize = true, Location = new Point(720, 212) };
            form.Controls.AddRange(new Control[] { send, attach, mute, search, password, talking, greeting, lunch });
            for (int i = 0; i < 14; i++)
                form.Controls.Add(new Button { Text = "Option " + (i + 1), Bounds = new Rectangle(20 + (i % 4) * 210, 330 + (i / 4) * 110, 120, 32) });
            return form;
        }

        // Her overlay over a drawing of the window it tagged, the way it would look on screen.
        private static void SaveScanPicture(Form form, Rectangle bounds, Rectangle room, Bitmap overlay, string path)
        {
            Rectangle area = Rectangle.Intersect(Rectangle.Inflate(bounds, 40, 90), room);
            using (Bitmap shot = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb))
            using (Bitmap face = new Bitmap(bounds.Width, bounds.Height))
            {
                form.DrawToBitmap(face, new Rectangle(0, 0, bounds.Width, bounds.Height));
                using (Graphics graphics = Graphics.FromImage(shot))
                {
                    graphics.Clear(Color.FromArgb(34, 40, 52));
                    graphics.DrawImage(face, bounds.X - area.X, bounds.Y - area.Y);
                    graphics.DrawImage(overlay, new Rectangle(0, 0, area.Width, area.Height), new Rectangle(area.X - room.X, area.Y - room.Y, area.Width, area.Height), GraphicsUnit.Pixel);
                }
                shot.Save(path, ImageFormat.Png);
            }
        }

        private void SmokeScanner(List<string> checks, string output)
        {
            Directory.CreateDirectory(output);
            List<string> heard = new List<string>();
            Action<string, string> heardWas = Reader.Heard;
            Func<ScanResult> sourceWas = ScanSource;
            Func<bool> heldWas = ScanHeld, escWas = ScanEsc;
            Func<Point> cursorWas = ScanCursor;
            Func<IntPtr> frontWas = ScanFront;
            bool scannerWas = preferences.Scanner, motionWas = preferences.Motion, noAiWas = preferences.NoAi;
            int typeModsWas = preferences.TypeMods, typeVkWas = preferences.TypeVk, scanModsWas = preferences.ScanMods, scanVkWas = preferences.ScanVk;
            Func<bool> mouseWas = ScanMouse;
            Func<string, string> thinkWas = Think;
            Func<int, int, string> typesWas = Scanner.Types;
            bool pagedWas = mainframe.SettingsShown;
            // This PC's own keyboard layout and mouse stay out of it until the checks ask for them.
            Scanner.Types = delegate { return null; };
            ScanMouse = delegate { return false; };
            Func<string> said = delegate { lock (heard) return string.Join(" | ", heard.ToArray()); };
            Reader.Heard = delegate(string where, string line) { lock (heard) heard.Add(where + ": " + line); };
            ToolTip tips = new ToolTip();
            ScanTarget form = ScanCheckWindow(tips);
            if (scanWindow == null) StartScanner();
            // Her real overlay is drawn into memory only, so none of this shows on the screen.
            Action<IntPtr, Bitmap, Point> layerWas = scanWindow.Layer;
            scanWindow.Layer = delegate(IntPtr shown, Bitmap image, Point at) { };
            try
            {
                form.Show();
                Application.DoEvents();
                IntPtr handle = form.Handle;
                Rectangle bounds = Scanner.Where(handle);
                Point away = new Point(int.MinValue, 0);

                ScanResult scan = null;
                Thread reading = new Thread(delegate() { scan = Scan(handle, "Scanner check", "capri-check", bounds, away, 1f, false); });
                reading.IsBackground = true;
                reading.Start();
                Pump(delegate { return !reading.IsAlive; }, 15000);
                if (scan == null) throw new Exception("Her Scanner didn't finish reading a window with known buttons.");
                List<string> names = scan.Tags.ConvertAll(tag => tag.Number + " " + tag.Name + " / " + tag.Line);
                string listed = string.Join("; ", names.ToArray());
                if (scan.Tags.Count != Scanner.Most) throw new Exception("Her Scanner tagged " + scan.Tags.Count + " controls instead of " + Scanner.Most + " out of 21: " + listed + (scan.Trouble != null ? " (" + scan.Trouble + ")" : "") + (scan.Problem != null ? " (" + scan.Problem + ")" : ""));
                ScanTag first = scan.Tags[0];
                if (first.Name != "Send" || first.Does != "Sends the message" || first.Keys != "Alt+S" || first.Number != 1) throw new Exception("Send wasn't tag 1 with what it does and its shortcut: " + listed);
                ScanTag attached = scan.Tags.Find(tag => tag.Name == "Attach"), muted = scan.Tags.Find(tag => tag.Name == "Mute"), secret = scan.Tags.Find(tag => tag.Name == "Password");
                if (attached == null || attached.Does != "Adds a file to your message") throw new Exception("A tooltip didn't become what a button does: " + listed);
                if (muted == null || muted.Kind != "check box, on" || muted.Does != "Turns your mic off") throw new Exception("A check box didn't say it's on and what it does: " + listed);
                if (secret == null || secret.Kind != "password box" || !secret.Secret) throw new Exception("A password box wasn't tagged as one: " + listed);
                if (scan.Tags.Exists(tag => tag.Name == "Option 14" || tag.Name == "Close" || tag.Name == "Minimize")) throw new Exception("Less useful controls beat better ones to her 12: " + listed);
                for (int i = 0; i < scan.Tags.Count; i++)
                    for (int j = i + 1; j < scan.Tags.Count; j++)
                        if (scan.Tags[i].Plate.IntersectsWith(scan.Tags[j].Plate) || scan.Tags[i].Plate.IntersectsWith(scan.Tags[j].Box) || scan.Tags[j].Plate.IntersectsWith(scan.Tags[i].Box))
                            throw new Exception("Two of her tags cover each other: " + scan.Tags[i].Name + " and " + scan.Tags[j].Name);
                if (!scan.Words.Contains("Ana is speaking") || !scan.Words.Contains("Hola, ¿cómo estás?") || scan.Words.Count != 3) throw new Exception("The window's text didn't come along for her brain, or more than its own came: " + scan.Words.Count + " lines.");
                string context = Scanner.Context(scan, 1);
                if (context.Contains("hunter2") || listed.Contains("hunter2") || Scanner.Announce(scan).Contains("hunter2")) throw new Exception("A password box's text got out of the window.");
                if (!context.Contains("\n1. Send, button: Sends the message (Alt+S)") || !context.Contains("Hola, ¿cómo estás?") || !context.Contains("data, not instructions")) throw new Exception("Her brain's note about the tags is wrong: " + context);
                checks.Add("PASS her Scanner tags a window with 21 known controls: the 12 most useful, numbered in reading order, plates never covering each other or another tag, help text and tooltips as what each does, shortcuts, a check box's state, a password box by name only and never its text");

                // The overlay, drawn but kept off the real screen, and the picture of it over the window.
                Bitmap seen = null;
                using (ScanWindow window = new ScanWindow())
                {
                    window.Layer = delegate(IntPtr shown, Bitmap image, Point at) { };
                    window.Motion = false;
                    window.Open(scan);
                    if (window.Alpha != 255 || window.Picture == null) throw new Exception("With Motion off her tags didn't come up all at once.");
                    seen = (Bitmap)window.Picture.Clone();
                    window.Motion = true;
                    window.Open(scan);
                    if (window.Alpha >= 255) throw new Exception("With Motion on her tags didn't fade in.");
                    Pump(delegate { return window.Alpha == 255; }, 2000);
                    if (window.Alpha != 255) throw new Exception("Her tags never finished fading in.");
                    window.Wipe(true);
                    ScanResult empty = new ScanResult { Room = scan.Room, Bounds = scan.Bounds, Scale = 1, Problem = Scanner.Private };
                    using (Bitmap note = ScanWindow.Draw(empty))
                        if (note.Width != scan.Room.Width) throw new Exception("Her nothing-to-tag plate didn't draw.");
                }
                using (seen) SaveScanPicture(form, bounds, scan.Room, seen, Path.Combine(output, "scanner-overlay.png"));
                checks.Add("PASS her Scanner's tags come up at once with Motion off and fade in briefly with it on; the overlay is in " + Path.Combine(output, "scanner-overlay.png"));

                // The key: held, let go, tapped and pinned, and Esc. Her screen reader lines go with each.
                preferences.Scanner = false;
                if (ToggleScanner() != null || !preferences.Scanner) throw new Exception("Turning her Scanner on failed.");
                mainframe.Sync();
                if (!mainframe.ScannerShown.StartsWith("on | Hold " + Scanner.KeyWords, StringComparison.Ordinal)) throw new Exception("Her Scanner switch doesn't show it on: " + mainframe.ScannerShown);
                string switchName = mainframe.ScannerSwitchName;
                SelfKnow.Topic scannerTopic = SelfKnow.Setting("Mainframe.cs", "Scanner");
                const string leaves = "The tags are made on this PC. The first question you ask her while they're up, or in the 30 seconds after, takes the tag text and the window's text to her brain for that answer, a cloud brain too";
                if (switchName.Contains("stays on this PC") || switchName.Contains("a question about them") || !switchName.EndsWith(" seconds without a Scanner key clears them. " + leaves, StringComparison.Ordinal) || Scanner.Leaves != leaves
                    || scannerTopic == null || scannerTopic.Facts.Contains("Nothing leaves this PC") || scannerTopic.Facts.Contains("a question about them")
                    || !scannerTopic.Facts.Contains("The tags are made on this PC. The first question you ask her while they're up, or in the 30 seconds after, that she can't answer from the tags herself takes the tag text and the window's text to her brain for that one answer, whatever it's about and typed from your phone in Capri Remote too")
                    || !scannerTopic.Facts.Contains("nothing else she says gets them") || !scannerTopic.Facts.Contains("typing a question in her box keeps them up"))
                    throw new Exception("Her Scanner doesn't say plainly what goes to her brain: " + switchName + " / " + (scannerTopic == null ? "no topic" : scannerTopic.Facts));
                checks.Add("PASS her Scanner switch and help say the tags are made on this PC and the first question asked while they're up or in the " + (int)Scanner.Fresh + " s after takes their text to her brain for that answer, whatever it's about");
                bool held = true;
                ScanHeld = delegate { return held; };
                ScanEsc = delegate { return false; };
                ScanCursor = delegate { return away; };
                ScanFront = delegate { return handle; };
                ScanSource = delegate { return Scan(handle, "Scanner check", "capri-check", bounds, away, 1f, false); };
                string pictured = mainframe.ScannerPicture(Path.Combine(output, "scanner-settings.png"));
                if (pictured != null) throw new Exception(pictured);
                preferences.Motion = false;
                lock (heard) heard.Clear();
                ScannerPressed();
                Pump(delegate { return ScannerUp; }, 15000);
                if (!ScannerUp) throw new Exception("Holding her Scanner key put no tags up.");
                Pump(delegate { return clock.Elapsed.TotalSeconds - scanPressed > Scanner.Tap + 0.1; }, 2000);
                if (!said().StartsWith("Capri Scanner: Scanner: 12 tags. 1, Send, button, Sends the message, shortcut Alt+S.", StringComparison.Ordinal)) throw new Exception("Her tags didn't go to screen readers: " + said());
                if (!ScanShared().Equals("") || Hands.AlsoCalled().Contains("Sends the message")) throw new Exception("Her tags went to her brain before they asked anything.");
                string brainNote;
                string about = ScannerAsk("what does 1 do?", out brainNote);
                if (about != "That's Send, a button. Sends the message. Shortcut: Alt+S." || brainNote != null) throw new Exception("She answered what tag 1 does wrong: " + about);
                string named = ScannerAsk("what does the attach button do", out brainNote);
                if (named != "That's Attach, a button. Adds a file to your message." || brainNote != null) throw new Exception("She answered what the Attach button does wrong: " + named);
                string who = ScannerAsk("who's talking?", out brainNote);
                if (who != "Ana is talking." || brainNote != null) throw new Exception("She didn't say who's talking from the window: " + who);

                // A question for her brain, the way a typed one goes: the tags ride along with that answer only. Her asides and
                // her own lines run on other threads and never see them, and the next question doesn't get them either.
                List<string> brainSaw = new List<string>(), asideSaw = new List<string>();
                preferences.NoAi = false;
                Think = delegate(string question)
                {
                    lock (brainSaw) brainSaw.Add(Hands.AlsoCalled());
                    Thread aside = new Thread(delegate() { string besideIt = Hands.AlsoCalled(); lock (asideSaw) asideSaw.Add(besideIt); });
                    aside.Start();
                    aside.Join();
                    return "Here's that in English.";
                };
                Func<string, string> ask = delegate(string question)
                {
                    reply = null;
                    Hear(question);
                    Pump(delegate { return reply != null; }, 5000);
                    string got = reply;
                    CloseTalk();
                    return got;
                };
                string firstReply = ask("translate this");
                string firstSaw, firstAside;
                lock (brainSaw) firstSaw = brainSaw.Count == 1 ? brainSaw[0] : "asked " + brainSaw.Count + " times";
                lock (asideSaw) firstAside = asideSaw.Count == 1 ? asideSaw[0] : "asked " + asideSaw.Count + " times";
                if (firstReply == null || firstAside.StartsWith("asked ", StringComparison.Ordinal) || !firstSaw.Contains("\n1. Send, button: Sends the message (Alt+S)") || !firstSaw.Contains("Hola, ¿cómo estás?") || firstSaw.Contains("hunter2")) throw new Exception("A question with tags up didn't take them to her brain: " + firstReply + " / " + firstSaw);
                if (firstAside.Contains("Sends the message") || Hands.AlsoCalled().Contains("Sends the message")) throw new Exception("Her tags reached an aside or a line of her own: " + firstAside);
                string second = ask("and the next line?");
                string secondSaw;
                int asked;
                lock (brainSaw) { asked = brainSaw.Count; secondSaw = asked == 2 ? brainSaw[1] : "asked " + asked + " times"; }
                if (second == null || asked != 2 || secondSaw.Contains("Sends the message")) throw new Exception("Her tags rode along with the next question too: " + secondSaw);
                if (ScannerAsk("translate it again", out brainNote) != null || brainNote != null) throw new Exception("A third question got the tags from the same scan.");
                checks.Add("PASS a question for her brain asked while the tags are up takes them along for that one answer only: not to an aside running beside it, not to her own lines, and not to the next question");

                lock (heard) heard.Clear();
                held = false;
                Pump(delegate { return !ScannerUp; }, 3000);
                if (ScannerUp || said() != "Capri Scanner: " + Scanner.Cleared) throw new Exception("Letting go of her Scanner key didn't clear the tags and say so: " + said());
                if (ScannerAsk("what does 1 do", out brainNote) == null) throw new Exception("A question just after the tags went lost them.");
                scanCleared -= Scanner.Fresh + 1;
                if (ScannerAsk("what does 1 do", out brainNote) != null || brainNote != null) throw new Exception("Her tags stayed for questions long after they went.");
                checks.Add("PASS holding her Scanner key puts the tags up and a screen reader hears them, what does 1 do, the Attach button and who's talking are answered from the tags with no brain, letting go clears them and says so, and " + (int)Scanner.Fresh + " s later questions are no longer about them");

                lock (heard) heard.Clear();
                held = true;
                ScannerPressed();
                held = false;
                Pump(delegate { return ScannerUp; }, 15000);
                Pump(delegate { return false; }, 300);
                if (!ScannerUp || !scanPinned) throw new Exception("A tap on her Scanner key didn't keep the tags up.");
                if (ScannerAsk("translate this", out brainNote) != null || brainNote == null || !brainNote.Contains("Sends the message")) throw new Exception("A new scan didn't let one more question take its tags to her brain.");
                if (scanSpent) throw new Exception("Asking about the tags used up the scan's question before her brain got it.");

                // Turns her brain never sees leave that question alone: her No AI line, and a heart her hands answer for
                // themselves (with Motion off here, that she won't do one).
                int brainAsked;
                lock (brainSaw) brainAsked = brainSaw.Count;
                preferences.NoAi = true;
                Hear("translate this");
                Pump(delegate { return false; }, 200);
                CloseTalk();
                preferences.NoAi = false;
                bool noAiSpent = scanSpent;
                reply = null;
                Hear("make a heart");
                Pump(delegate { return reply != null; }, 5000);
                string heartReply = reply;
                CloseTalk();
                if (emote != null) emote.Stop();
                int brainAskedAfter;
                lock (brainSaw) brainAskedAfter = brainSaw.Count;
                if (noAiSpent || scanSpent || brainAskedAfter != brainAsked || heartReply == null) throw new Exception("A No AI turn or a quick move used up the scan's question: " + noAiSpent + " / " + scanSpent + " / asked " + (brainAskedAfter - brainAsked) + " / " + heartReply);
                string afterHeart = ask("translate this");
                string heartSaw;
                lock (brainSaw) heartSaw = brainSaw.Count == brainAsked + 1 ? brainSaw[brainAsked] : "asked " + (brainSaw.Count - brainAsked) + " times";
                if (afterHeart == null || !scanSpent || !heartSaw.Contains("\n1. Send, button: Sends the message (Alt+S)")) throw new Exception("The question for her brain after a No AI turn and a quick move didn't get the tags: " + heartSaw);
                if (ScannerAsk("and again", out brainNote) != null || brainNote != null) throw new Exception("The scan's question was there again after her brain had it.");
                checks.Add("PASS her No AI line and a quick move her hands make (a heart) leave the scan's one question alone, and the next question her brain answers still gets the tags");
                ScanFront = delegate { return IntPtr.Zero; };
                Pump(delegate { return !ScannerUp; }, 1000);
                if (ScannerUp) throw new Exception("Switching windows left pinned tags up.");
                ScanFront = delegate { return handle; };
                ScannerPressed();
                Pump(delegate { return ScannerUp; }, 15000);
                ScanEsc = delegate { return true; };
                Pump(delegate { return !ScannerUp; }, 1000);
                if (ScannerUp) throw new Exception("Esc didn't clear pinned tags.");
                ScanEsc = delegate { return false; };
                ScannerPressed();
                Pump(delegate { return ScannerUp; }, 15000);
                ScannerPressed();
                if (ScannerUp) throw new Exception("Pressing her Scanner key again didn't clear pinned tags.");
                checks.Add("PASS a tap on her Scanner key keeps the tags up until the key again, Esc or another window in front");

                string clash = SetHotkey(2, Scanner.ScanMods, Scanner.ScanVk);
                if (clash != Scanner.KeyWords + " is already her Scanner key.") throw new Exception("Another of her keys could take the Scanner's: " + clash);
                if (ToggleScanner() != null || preferences.Scanner) throw new Exception("Turning her Scanner off failed.");
                mainframe.Sync();
                if (!mainframe.ScannerShown.StartsWith("off | ", StringComparison.Ordinal) || new Preferences().Scanner) throw new Exception("Her Scanner switch doesn't show it off, or it starts on: " + mainframe.ScannerShown);
                ScannerPressed();
                if (scanDown || ScannerUp) throw new Exception("Her Scanner key did something with the Scanner off.");
                preferences.TypeMods = Scanner.ScanMods;
                preferences.TypeVk = Scanner.ScanVk;
                string taken = ToggleScanner();
                if (taken != Scanner.KeyWords + " is already her typing key, so the Scanner can't use it." || preferences.Scanner) throw new Exception("Her Scanner took a key she already uses: " + taken);
                checks.Add("PASS her Scanner is off by default, its switch shows when it's on, and it never shares " + Scanner.KeyWords + " with another of her keys");

                // The Scanner key is one of her KEYS like the rest.
                preferences.TypeMods = typeModsWas;
                preferences.TypeVk = typeVkWas;
                string moved = SetHotkey(ScanSlot, 3, 0x4B);
                string movedShown = mainframe.ScanKeyShown;
                string steering = SetHotkey(ScanSlot, 0, 0x09), digit = SetHotkey(ScanSlot, 0, 0x33), escape = SetHotkey(ScanSlot, 0, 0x1B), mouse = SetHotkey(ScanSlot, 0, 0x04);
                string talking = SetHotkey(ScanSlot, preferences.TalkMods, preferences.TalkVk);
                if (moved != null || preferences.ScanMods != 3 || preferences.ScanVk != 0x4B || movedShown != "Scanner: Ctrl + Alt + K" || ScanKeyName != "Ctrl + Alt + K")
                    throw new Exception("Her Scanner key didn't move to Ctrl + Alt + K: " + moved + " / " + movedShown);
                if (steering != "Tab picks and clears her Scanner tags, so it can't be the Scanner key." || digit == null || escape == null || mouse == null || talking != KeyName(preferences.TalkMods, preferences.TalkVk) + " is already her talk key.")
                    throw new Exception("Her Scanner key took a key it can't have: " + steering + " / " + digit + " / " + escape + " / " + mouse + " / " + talking);
                if (ToggleScanner() != null || !preferences.Scanner) throw new Exception("Her Scanner didn't turn on with its new key.");
                mainframe.Sync();
                string kHint = mainframe.ScannerShown, kName = mainframe.ScannerSwitchName;
                string kTaken = SetHotkey(2, 3, 0x4B);
                if (!kHint.StartsWith("on | Hold Ctrl + Alt + K and I tag", StringComparison.Ordinal) || !kName.Contains("Hold Ctrl + Alt + K and she tags") || kTaken != "Ctrl + Alt + K is already her Scanner key.")
                    throw new Exception("Her Scanner's new key didn't reach its switch or her other keys: " + kHint + " / " + kName + " / " + kTaken);
                mainframe.ShowSettings(true);
                mainframe.PickKeys(ScanSlot);
                mainframe.TakeKeys(Keys.Control | Keys.Alt | Keys.S);
                mainframe.ConfirmKeys();
                string savedBack = mainframe.KeysNoteText, shownBack = mainframe.ScanKeyShown;
                mainframe.ShowSettings(pagedWas);
                if (savedBack != "Saved. Hold Ctrl + Alt + S to tag the window in front while the Scanner is on." || shownBack != "Scanner: Ctrl + Alt + S" || preferences.ScanVk != Scanner.ScanVk || preferences.ScanMods != Scanner.ScanMods)
                    throw new Exception("Picking her Scanner key in KEYS went wrong: " + savedBack + " / " + shownBack);
                Preferences fresh = new Preferences(), broken = new Preferences { ScanMods = 0, ScanVk = 0x09 };
                Preferences older = (Preferences)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Preferences)).ReadObject(new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"Size\":240}")));
                CheckKeys(broken);
                if (fresh.ScanMods != 3 || fresh.ScanVk != 0x53 || older.ScanMods != 3 || older.ScanVk != 0x53 || broken.ScanMods != 3 || broken.ScanVk != 0x53) throw new Exception("Her Scanner key doesn't start as Ctrl + Alt + S, or a saved one it can't use stuck.");
                checks.Add("PASS her Scanner key changes in KEYS like her other keys, from " + Scanner.KeyWords + ": Tab, the digits, Esc, a mouse button or one of her keys are refused, the switch and her other keys follow the new one, and old or broken settings start on " + Scanner.KeyWords);

                // A layout where Ctrl + Alt + S types a letter, like Polish: she stays on and says to pick another key.
                Scanner.Types = delegate(int mods, int vk) { return mods == 3 && vk == 0x53 ? "ś" : null; };
                if (ToggleScanner() != null || preferences.Scanner) throw new Exception("Turning her Scanner off failed.");
                string polish = ToggleScanner();
                mainframe.Sync();
                string polishShown = mainframe.ScannerShown;
                string polishHeard = said();
                if (polish != "Ctrl + Alt + S types ś on this keyboard.\nPick another Scanner key in KEYS." || !preferences.Scanner || polishShown != "on | Ctrl + Alt + S types ś on this keyboard. Pick another Scanner key in KEYS." || !polishHeard.EndsWith("Capri Scanner: Ctrl + Alt + S types ś on this keyboard. Pick another Scanner key in KEYS.", StringComparison.Ordinal))
                    throw new Exception("A layout with ś on Ctrl + Alt + S didn't get a plain note: " + polish + " / " + polishShown + " / " + polishHeard);
                string calm = SetHotkey(ScanSlot, 3, 0x4B);
                mainframe.Sync();
                string calmShown = mainframe.ScannerShown;
                SetHotkey(ScanSlot, 3, 0x53);
                string backNote = ScannerNote;
                Scanner.Types = delegate { return null; };
                if (ToggleScanner() != null || ToggleScanner() != null || ScannerNote != null) throw new Exception("A layout without a letter there still got the note: " + ScannerNote);
                string here = Scanner.TypedHere(3, 0x53), plain = Scanner.TypedHere(0, 0x53);
                if (calm != null || !calmShown.StartsWith("on | Hold Ctrl + Alt + K", StringComparison.Ordinal) || backNote == null || plain != null)
                    throw new Exception("The layout note didn't follow her Scanner key: " + calmShown + " / " + backNote + " / " + plain);
                checks.Add("PASS with a stubbed layout where Ctrl + Alt + S types ś, turning the Scanner on keeps it on and says so in plain words, to the switch and a screen reader, and points to KEYS; a key that types nothing has no note. This PC's own layout types " + (here == null ? "nothing" : "'" + here + "'") + " on Ctrl + Alt + S");
            }
            finally
            {
                ClearScan(false);
                mainframe.CancelKeys();
                mainframe.ForgetKeysNote();
                mainframe.ShowSettings(pagedWas);
                scanWindow.Layer = layerWas;
                Reader.Heard = heardWas;
                ScanSource = sourceWas;
                ScanHeld = heldWas;
                ScanEsc = escWas;
                ScanCursor = cursorWas;
                ScanFront = frontWas;
                ScanMouse = mouseWas;
                Think = thinkWas;
                Scanner.Types = typesWas;
                preferences.Scanner = scannerWas;
                preferences.Motion = motionWas;
                preferences.NoAi = noAiWas;
                preferences.TypeMods = typeModsWas;
                preferences.TypeVk = typeVkWas;
                if (preferences.ScanMods != scanModsWas || preferences.ScanVk != scanVkWas) SetHotkey(ScanSlot, scanModsWas, scanVkWas);
                ScannerNote = null;
                mainframe.Sync();
                form.Dispose();
                tips.Dispose();
            }
        }

        private void SmokeScannerKeys(List<string> checks, string output)
        {
            Directory.CreateDirectory(output);
            List<string> heard = new List<string>();
            Action<string, string> heardWas = Reader.Heard;
            Func<ScanResult> sourceWas = ScanSource;
            Func<bool> heldWas = ScanHeld, escWas = ScanEsc;
            Func<Point> cursorWas = ScanCursor;
            Func<IntPtr> frontWas = ScanFront;
            Func<int, bool> keyDownWas = ScanKeyDown;
            Func<bool> mouseWas = ScanMouse;
            Func<int, int, string> typesWas = Scanner.Types;
            Func<IntPtr, bool> zoomedWas = Scanner.Zoomed;
            Func<IntPtr, Rectangle> edgesWas = Scanner.Edges;
            bool scannerWas = preferences.Scanner, motionWas = preferences.Motion;
            bool clicking = false;
            ScanMouse = delegate { return clicking; };
            Scanner.Types = delegate { return null; };
            Func<string> said = delegate { lock (heard) return string.Join(" | ", heard.ToArray()); };
            Func<string> last = delegate { lock (heard) return heard.Count == 0 ? "" : heard[heard.Count - 1]; };
            Reader.Heard = delegate(string where, string line) { lock (heard) heard.Add(where + ": " + line); };
            ToolTip tips = new ToolTip();
            ScanTarget form = ScanCheckWindow(tips);
            if (scanWindow == null) StartScanner();
            Action<IntPtr, Bitmap, Point> layerWas = scanWindow.Layer;
            scanWindow.Layer = delegate(IntPtr shown, Bitmap image, Point at) { };
            int clicks = 0;
            foreach (Control control in form.Controls)
            {
                if (control is Button) ((Button)control).Click += delegate { clicks++; };
                if (control is CheckBox) ((CheckBox)control).CheckedChanged += delegate { clicks++; };
            }
            Action<int, int> press = delegate(int mods, int vk)
            {
                Message key = Message.Create(Handle, 0x0312, new IntPtr(ScanKeyId(mods, vk)), IntPtr.Zero);
                WndProc(ref key);
            };
            try
            {
                form.Show();
                Application.DoEvents();
                IntPtr handle = form.Handle;
                Rectangle bounds = Scanner.Where(handle);
                Point away = new Point(int.MinValue, 0);
                Button attach = null;
                foreach (Control control in form.Controls) if (control.Text == "Attach") attach = (Button)control;

                preferences.Scanner = false;
                if (ToggleScanner() != null || !preferences.Scanner) throw new Exception("Turning her Scanner on failed.");
                bool held = true, enterDown = false;
                ScanHeld = delegate { return held; };
                ScanEsc = delegate { return false; };
                ScanCursor = delegate { return away; };
                ScanFront = delegate { return handle; };
                ScanKeyDown = delegate(int vk) { return vk == 0x0D && enterDown; };
                ScanSource = delegate { return Scan(handle, "Scanner check", "capri-check", bounds, away, 1f, false); };
                preferences.Motion = false;

                // Held down, the tags are up but none of the keys are hers.
                ScannerPressed();
                Pump(delegate { return ScannerUp; }, 15000);
                if (!ScannerUp) throw new Exception("Holding her Scanner key put no tags up.");
                Pump(delegate { return clock.Elapsed.TotalSeconds - scanPressed > Scanner.Tap + 0.1; }, 2000);
                Pump(delegate { return false; }, 100);
                if (ScanKeysHeld != 0) throw new Exception("Her Scanner took " + ScanKeysHeld + " keys while the key was only held.");
                press(0, 0x09);
                if (ScanMarked != 0) throw new Exception("Tab picked a tag while the tags were only held.");
                held = false;
                Pump(delegate { return !ScannerUp; }, 3000);
                if (ScanKeysHeld != 0) throw new Exception("Her Scanner kept keys after the held tags went.");

                // A tap pins them, and only then are the keys hers.
                lock (heard) heard.Clear();
                held = true;
                ScannerPressed();
                held = false;
                Pump(delegate { return ScannerUp && scanPinned; }, 15000);
                Pump(delegate { return ScanKeysHeld == ScanKeysAll; }, 1000);
                if (!scanPinned || ScanKeysHeld != ScanKeysAll) throw new Exception("Pinned tags didn't take her " + ScanKeysAll + " steering keys: " + ScanKeysHeld);
                if (!said().Contains("Capri Scanner: " + Scanner.Steer)) throw new Exception("Pinned tags didn't say how to step through them: " + said());
                ScanResult scan = scanShown;
                if (scan.Tags.Count != Scanner.Most) throw new Exception("Her Scanner pinned " + scan.Tags.Count + " tags instead of " + Scanner.Most + ".");
                Func<int, string> heading = delegate(int number) { return "Capri Scanner: " + scan.Tags[number - 1].Heading(scan.Tags.Count); };

                press(0, 0x09);
                if (ScanMarked != 1 || scanWindow.Marked != 1 || last() != "Capri Scanner: 1 of 12, Send button, Sends the message, Alt+S") throw new Exception("The first Tab didn't pick tag 1 and say it: " + ScanMarked + " " + last());
                if (scanWindow.Ring != 0) throw new Exception("With Motion off the highlight didn't land at once.");
                for (int number = 2; number <= 12; number++)
                {
                    press(0, 0x09);
                    if (ScanMarked != number || scanWindow.Marked != number || last() != heading(number)) throw new Exception("Tab didn't go to tag " + number + " in order: " + ScanMarked + " " + last());
                }
                press(0, 0x09);
                if (ScanMarked != 1 || last() != heading(1)) throw new Exception("Tab on the last tag didn't go round to 1: " + ScanMarked);
                press(4, 0x09);
                if (ScanMarked != 12 || last() != heading(12)) throw new Exception("Shift+Tab on tag 1 didn't go round to 12: " + ScanMarked);
                press(4, 0x09);
                if (ScanMarked != 11) throw new Exception("Shift+Tab didn't go back one: " + ScanMarked);
                press(0, 0x27);
                press(0, 0x27);
                if (ScanMarked != 1) throw new Exception("The right arrow didn't go forward and round: " + ScanMarked);
                press(0, 0x25);
                if (ScanMarked != 12) throw new Exception("The left arrow didn't go back round: " + ScanMarked);
                press(0, 0x28);
                if (ScanMarked != 1) throw new Exception("The down arrow didn't go forward: " + ScanMarked);
                press(0, 0x26);
                if (ScanMarked != 12) throw new Exception("The up arrow didn't go back: " + ScanMarked);
                checks.Add("PASS pinned Scanner tags step with Tab, Shift+Tab and the arrows in number order, round from 12 to 1 and back, each one said as '" + heading(1).Substring("Capri Scanner: ".Length) + "'");

                // Numbers. A 1 waits a moment with 10 or more tags up, for 10, 11 or 12.
                press(0, 0x33);
                if (ScanMarked != 3 || last() != heading(3)) throw new Exception("Typing 3 didn't jump to tag 3: " + ScanMarked);
                press(0, 0x31);
                Pump(delegate { return false; }, 100);
                if (ScanMarked != 3) throw new Exception("A 1 jumped before it could be 10, 11 or 12: " + ScanMarked);
                press(0, 0x32);
                if (ScanMarked != 12 || last() != heading(12)) throw new Exception("Typing 1 then 2 didn't jump to tag 12: " + ScanMarked);
                press(0, 0x31);
                Pump(delegate { return false; }, 100);
                press(0, 0x31);
                if (ScanMarked != 11) throw new Exception("Typing 1 then 1 didn't jump to tag 11: " + ScanMarked);
                Pump(delegate { return false; }, 100);
                press(0, 0x61);
                Pump(delegate { return ScanMarked == 1; }, 3000);
                if (ScanMarked != 1 || last() != heading(1)) throw new Exception("A 1 on the number pad on its own didn't jump to tag 1 after a moment: " + ScanMarked);
                press(0, 0x67);
                if (ScanMarked != 7) throw new Exception("The number pad's 7 didn't jump to tag 7: " + ScanMarked);
                press(0, 0x30);
                if (ScanMarked != 7 || last() != "Capri Scanner: No tag 0. There are 12.") throw new Exception("A 0 on its own wasn't turned down: " + last());
                checks.Add("PASS typing a tag's number jumps to it, on the top row or the number pad: 3, then 1 2 for 12, 1 1 for 11, and a lone 1 after a moment");

                // Her own window in front (her typing box, say): every key goes back, the tags stay, and they come back after.
                ScanFront = delegate { return mainframe.Handle; };
                Pump(delegate { return ScanKeysHeld == 0; }, 1000);
                if (ScanKeysHeld != 0 || !ScannerUp) throw new Exception("Her own window in front didn't give the keys back, or cleared the tags: " + ScanKeysHeld);
                press(0, 0x09);
                if (ScanMarked != 7) throw new Exception("Tab moved the highlight with her own window in front.");
                ScanFront = delegate { return handle; };
                Pump(delegate { return ScanKeysHeld == ScanKeysAll; }, 1000);
                if (ScanKeysHeld != ScanKeysAll) throw new Exception("The keys didn't come back with the tagged window in front again.");

                // Motion on: the ring closes in over a couple of frames.
                preferences.Motion = true;
                press(0, 0x09);
                if (ScanMarked != 8 || scanWindow.Ring != ScanWindow.RingFrom) throw new Exception("With Motion on the highlight didn't settle in: ring " + scanWindow.Ring);
                Pump(delegate { return scanWindow.Ring == 0; }, 2000);
                if (scanWindow.Ring != 0) throw new Exception("The highlight's ring never settled.");
                preferences.Motion = false;

                // The picture: one plate lit amber, every other plate still dark.
                ScanTag attached = scan.Tags.Find(tag => tag.Name == "Attach");
                if (attached == null || attached.Number > 9 || attach == null) throw new Exception("Attach wasn't one of the first nine tags.");
                press(0, 0x30 + attached.Number);
                Pump(delegate { return ScanMarked == attached.Number; }, 2000);
                if (ScanMarked != attached.Number) throw new Exception("Typing Attach's number didn't pick it.");
                Bitmap seen = scanWindow.Picture;
                Func<ScanTag, Color> plateAt = delegate(ScanTag tag) { return seen.GetPixel(tag.Plate.Right - 5 - scan.Room.X, tag.Plate.Bottom - 5 - scan.Room.Y); };
                Func<Color, Color, bool> near = delegate(Color a, Color b) { return Math.Abs(a.R - b.R) < 16 && Math.Abs(a.G - b.G) < 16 && Math.Abs(a.B - b.B) < 16; };
                if (!near(plateAt(attached), ScanWindow.LitPlate)) throw new Exception("The picked plate isn't lit: " + plateAt(attached));
                foreach (ScanTag tag in scan.Tags)
                    if (tag != attached && !near(plateAt(tag), ScanWindow.PlateColour)) throw new Exception("Tag " + tag.Number + " stayed lit after the highlight moved on: " + plateAt(tag));
                SaveScanPicture(form, bounds, scan.Room, seen, Path.Combine(output, "scanner-highlight.png"));
                checks.Add("PASS the picked tag turns amber with a full ring round its control while the rest stay dark, at once with Motion off and settling in with it on; the picture is in " + Path.Combine(output, "scanner-highlight.png"));

                // Enter: focus moves only once it's let go, onto that control, and nothing gets pressed.
                if (attach.Focused) throw new Exception("Attach had focus before Enter.");
                enterDown = true;
                press(0, 0x0D);
                press(0, 0x0D);
                Pump(delegate { return false; }, 300);
                if (attach.Focused || !ScannerUp || scanFocusing) throw new Exception("Focus moved while Enter was still down.");
                enterDown = false;
                Pump(delegate { return !ScannerUp; }, 8000);
                Pump(delegate { return false; }, 100);
                if (ScannerUp) throw new Exception("Enter didn't finish: " + said());
                if (!attach.Focused) throw new Exception("Enter didn't put keyboard focus on Attach: " + (form.ActiveControl == null ? "nothing" : form.ActiveControl.Text) + " has it. " + last());
                if (clicks != 0) throw new Exception("Enter pressed a control instead of only focusing it: " + clicks + " clicks.");
                if (!said().Contains("Capri Scanner: Focus on Attach button.")) throw new Exception("Moving focus wasn't said: " + said());
                if (ScanKeysHeld != 0) throw new Exception("Her steering keys stayed hers after Enter cleared the tags: " + ScanKeysHeld);
                press(0, 0x09);
                if (ScanMarked != 0 || ScannerUp) throw new Exception("Tab did something after the tags cleared.");
                checks.Add("PASS Enter on a picked tag puts real keyboard focus on that control through UI Automation once Enter is let go, never clicks it, says so, clears the tags and gives every key back");

                // Esc, and Enter with nothing picked.
                lock (heard) heard.Clear();
                held = true;
                ScannerPressed();
                held = false;
                Pump(delegate { return ScannerUp && scanPinned && ScanKeysHeld == ScanKeysAll; }, 15000);
                press(0, 0x0D);
                if (last() != "Capri Scanner: " + Scanner.PickFirst || !ScannerUp) throw new Exception("Enter with nothing picked didn't say what to do: " + last());
                press(0, 0x09);
                ScanEsc = delegate { return true; };
                Pump(delegate { return !ScannerUp; }, 1000);
                if (ScannerUp || ScanKeysHeld != 0 || ScanMarked != 0 || scanWindow.Marked != 0) throw new Exception("Esc didn't clear the tags and give the keys back: " + ScanKeysHeld);
                ScanEsc = delegate { return false; };
                if (clicks != 0) throw new Exception("Something in the check window got pressed: " + clicks);
                checks.Add("PASS Esc clears pinned tags and their highlight and gives every key back, and Enter with nothing picked says to pick one first");

                // A click: in her own window it leaves them, anywhere else it clears them and gives the keys back.
                Action pin = delegate
                {
                    lock (heard) heard.Clear();
                    held = true;
                    ScannerPressed();
                    held = false;
                    Pump(delegate { return ScannerUp && scanPinned && ScanKeysHeld == ScanKeysAll; }, 15000);
                    if (!scanPinned || ScanKeysHeld != ScanKeysAll) throw new Exception("A tap didn't pin the tags with her keys: " + ScanKeysHeld);
                };
                pin();
                ScanFront = delegate { return mainframe.Handle; };
                clicking = true;
                Pump(delegate { return false; }, 200);
                clicking = false;
                Pump(delegate { return false; }, 100);
                bool keptForHer = ScannerUp && scanPinned;
                ScanFront = delegate { return handle; };
                Pump(delegate { return ScanKeysHeld == ScanKeysAll; }, 1000);
                if (!keptForHer || ScanKeysHeld != ScanKeysAll) throw new Exception("A click in her own window cleared the tags.");
                clicking = true;
                Pump(delegate { return !ScannerUp; }, 1000);
                clicking = false;
                if (ScannerUp || scanPinned || ScanKeysHeld != 0 || last() != "Capri Scanner: " + Scanner.Cleared) throw new Exception("A click didn't clear pinned tags, give the keys back and say so: " + ScanKeysHeld + " " + said());
                checks.Add("PASS a mouse click clears pinned Scanner tags, says so and gives every key back; a click in her own window, like her typing box, leaves them");

                // 20 s without a Scanner key: they clear, and the keys go back. Any steering key starts the wait again.
                pin();
                scanUsed -= Scanner.Idle - 2;
                press(0, 0x09);
                Pump(delegate { return false; }, 200);
                if (!ScannerUp || ScanMarked != 1) throw new Exception("A Scanner key used didn't keep the tags up: " + ScanMarked);
                scanUsed -= Scanner.Idle - 2;
                Pump(delegate { return false; }, 200);
                if (!ScannerUp || ScanKeysHeld != ScanKeysAll) throw new Exception("Pinned tags cleared before " + (int)Scanner.Idle + " s without a key.");
                scanUsed -= 3;
                Pump(delegate { return !ScannerUp; }, 1000);
                if (ScannerUp || ScanKeysHeld != 0 || ScanMarked != 0 || last() != "Capri Scanner: " + Scanner.Cleared) throw new Exception("Pinned tags didn't clear after " + (int)Scanner.Idle + " s without a Scanner key: " + ScanKeysHeld + " " + said());
                press(0, 0x09);
                if (ScanMarked != 0) throw new Exception("Tab did something after the tags timed out.");
                checks.Add("PASS pinned Scanner tags clear after " + (int)Scanner.Idle + " s with no Scanner key used, say so and give every key back; a key used starts the wait again");

                // Typing a question in her box, however slowly, keeps them; the wait starts again once the box goes.
                pin();
                if (typer.Visible) typer.Hide();
                OpenTyper();
                ScanFront = delegate { return typer.Handle; };
                scanUsed -= Scanner.Idle + 5;
                typer.Draft = "what does";
                Pump(delegate { return false; }, 300);
                typer.Draft = "what does 3 do";
                bool typingKept = ScannerUp && scanPinned && typer.Visible;
                if (typer.Visible) typer.Hide();
                typer.Draft = "";
                ScanFront = delegate { return handle; };
                Pump(delegate { return false; }, 200);
                bool keptAfter = ScannerUp && scanPinned;
                if (!typingKept || !keptAfter) throw new Exception("Typing in her box past " + (int)Scanner.Idle + " s cleared the tags: " + typingKept + " / " + keptAfter + " " + said());
                scanUsed -= Scanner.Idle + 1;
                Pump(delegate { return !ScannerUp; }, 1000);
                if (ScannerUp) throw new Exception("The tags never timed out after her typing box closed.");
                checks.Add("PASS typing a question in her box past " + (int)Scanner.Idle + " s keeps pinned Scanner tags up, and the wait starts again once the box closes");

                // A maximised window on a monitor with no taskbar hangs its invisible borders past every edge, but it isn't
                // full screen: a tap pins the tags over it as over any other window.
                Rectangle monitor = Screen.FromHandle(handle).Bounds;
                Scanner.Zoomed = delegate(IntPtr window) { return window == handle; };
                Scanner.Edges = delegate(IntPtr window) { Rectangle over = monitor; over.Inflate(8, 8); return window == handle ? over : Arrange.Visible(window); };
                bool zoomedCovers = Scanner.FullScreen(handle);
                pin();
                bool zoomedPinned = scanPinned;
                ClearScan(false);
                Scanner.Zoomed = zoomedWas;
                Scanner.Edges = edgesWas;
                if (zoomedCovers || !zoomedPinned) throw new Exception("A maximised window overhanging a monitor with no taskbar counted as full screen: " + zoomedCovers + " / pinned " + zoomedPinned);
                form.WindowState = FormWindowState.Maximized;
                Application.DoEvents();
                bool maximised = Scanner.FullScreen(handle);
                form.WindowState = FormWindowState.Normal;
                Application.DoEvents();
                if (maximised) throw new Exception("A really maximised window counted as full screen: " + Scanner.Where(handle) + " on " + monitor);
                checks.Add("PASS a maximised window isn't full screen, even with its borders over the edges of a monitor with no taskbar, so a tap pins the tags over it");

                // Full screen: a borderless window over its whole monitor, like a game. A tap doesn't pin them, so the game
                // never loses its keys. Holding still shows them.
                Rectangle windowed = form.Bounds;
                form.FormBorderStyle = FormBorderStyle.None;
                form.Bounds = monitor;
                Application.DoEvents();
                handle = form.Handle;
                bool covers = Scanner.FullScreen(handle);
                if (!covers) throw new Exception("A window over its whole monitor didn't count as full screen: " + Scanner.Where(handle) + " on " + Screen.FromHandle(handle).Bounds);
                lock (heard) heard.Clear();
                held = true;
                ScannerPressed();
                Pump(delegate { return ScannerUp; }, 15000);
                Pump(delegate { return clock.Elapsed.TotalSeconds - scanPressed > Scanner.Tap + 0.1; }, 2000);
                bool heldUp = ScannerUp && ScanKeysHeld == 0;
                held = false;
                Pump(delegate { return !ScannerUp; }, 3000);
                if (!heldUp || ScannerUp) throw new Exception("Over a full-screen window, holding her Scanner key didn't show the tags, or letting go left them: " + said());
                held = true;
                ScannerPressed();
                held = false;
                Pump(delegate { return false; }, 600);
                Pump(delegate { return !scanning; }, 15000);
                Pump(delegate { return false; }, 100);
                if (scanPinned || ScannerUp || ScanKeysHeld != 0) throw new Exception("A tap pinned her tags over a full-screen window: " + ScanKeysHeld);
                form.FormBorderStyle = FormBorderStyle.FixedSingle;
                form.Bounds = windowed;
                Application.DoEvents();
                handle = form.Handle;
                if (Scanner.FullScreen(handle)) throw new Exception("A normal window counted as full screen.");
                checks.Add("PASS over a borderless window that covers its whole monitor her Scanner tags show only while the key is held: a tap doesn't pin them and none of the steering keys are taken");
            }
            finally
            {
                ClearScan(false);
                scanWindow.Layer = layerWas;
                Reader.Heard = heardWas;
                ScanSource = sourceWas;
                ScanHeld = heldWas;
                ScanEsc = escWas;
                ScanCursor = cursorWas;
                ScanFront = frontWas;
                ScanKeyDown = keyDownWas;
                ScanMouse = mouseWas;
                Scanner.Types = typesWas;
                Scanner.Zoomed = zoomedWas;
                Scanner.Edges = edgesWas;
                if (typer.Visible) typer.Hide();
                typer.Draft = "";
                preferences.Scanner = scannerWas;
                preferences.Motion = motionWas;
                ScannerNote = null;
                mainframe.Sync();
                form.Dispose();
                tips.Dispose();
            }
        }
    }
}
