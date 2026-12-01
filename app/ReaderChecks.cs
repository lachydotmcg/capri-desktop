using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // A window for her control badge to sit on in the smoke test, see-through and never taking focus.
        private sealed class ReaderTarget : Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
        }

        private void SmokeReader(List<string> checks)
        {
            List<string> heard = new List<string>();
            Action<string, string> heardWas = Reader.Heard;
            Func<long> clockWas = Reader.Clock;
            long fake = 1000000;
            Action<IntPtr, Bitmap, Point> none = delegate { };
            Func<string> said = delegate { lock (heard) return string.Join(" | ", heard.ToArray()); };
            Action fresh = delegate { lock (heard) heard.Clear(); fake += Reader.Echo; };
            Reader.Clock = delegate { return fake; };
            Reader.Heard = delegate(string where, string line) { lock (heard) heard.Add(where + ": " + line); };
            Reader.Forget();
            try
            {
                using (Overlay probe = new Overlay("Reader check"))
                {
                    probe.Layer = none;
                    probe.Present(new Bitmap(8, 8), new Point(0, 0));
                    if (!Reader.Say(probe, "  Hello\r\n   there. ") || Reader.Say(probe, "Hello there.") || said() != "Reader check: Hello there.") throw new Exception("A line went to screen readers wrong or twice: " + said());
                    if (Reader.LastResult != 0) throw new Exception("Windows turned down the screen reader notification: 0x" + Reader.LastResult.ToString("X8") + ".");
                    fake += Reader.Echo;
                    if (!Reader.Say(probe, "Hello there.")) throw new Exception("The same line said again later was held back.");
                    if (Reader.Say(probe, " \r\n ")) throw new Exception("A blank line went to screen readers.");
                    if (Native.SendMessage(probe.Handle, 0x003D, IntPtr.Zero, new IntPtr(ReaderNative.UiaRootObjectId)) == IntPtr.Zero) throw new Exception("Her window didn't answer UI Automation once it had a line.");
                    string name = null;
                    Exception trouble = null;
                    IntPtr handle = probe.Handle;
                    Thread looking = new Thread(delegate()
                    {
                        try { name = AutomationElement.FromHandle(handle).Current.Name; }
                        catch (Exception error) { trouble = error; }
                    });
                    looking.IsBackground = true;
                    looking.SetApartmentState(ApartmentState.MTA);
                    looking.Start();
                    if (!looking.Join(8000)) throw new Exception("Reading her window through UI Automation hung.");
                    if (trouble != null) throw new Exception("UI Automation couldn't read her window: " + trouble.Message);
                    if (name != "Hello there.") throw new Exception("UI Automation read her window as " + (name ?? "nothing") + ".");
                    checks.Add("PASS a line goes to screen readers once as a UI Automation notification Windows accepts, its window reads as the line, and a repeat inside " + Reader.Echo + " ms or a blank line is held back");
                }

                Action<IntPtr, Bitmap, Point> boxLayer = box.Layer;
                bool dockWas = docked, hiddenWas = hidden;
                double paceWas = pace;
                try
                {
                    CloseTalk();
                    docked = hidden = false;
                    box.Layer = none;
                    fresh();
                    double now = clock.Elapsed.TotalSeconds;
                    reply = "Hello there, choom.";
                    replyStart = now;
                    pace = 10;
                    replyDone = -1;
                    talkState = TalkState.Talking;
                    UpdateTalk(now + 0.5);
                    if (said() != "") throw new Exception("Her line went to screen readers before it was typed out: " + said());
                    for (int i = 0; i < 6; i++) UpdateTalk(now + 2 + i * 0.1);
                    if (said() != "Capri says: Hello there, choom.") throw new Exception("Her typed-out line went to screen readers wrong, or again on redraws: " + said());
                    CloseTalk();
                    fresh();
                    now = clock.Elapsed.TotalSeconds;
                    reply = "Hello there, choom.";
                    replyStart = now;
                    talkState = TalkState.Talking;
                    UpdateTalk(now + 3);
                    UpdateTalk(now + 3.1);
                    if (said() != "Capri says: Hello there, choom.") throw new Exception("The same line in a new bubble didn't go to screen readers once: " + said());
                    checks.Add("PASS her bubble line goes to screen readers once it's all typed out, never partway or again on redraws, and the same line in a later bubble goes again");

                    CloseTalk();
                    fresh();
                    now = clock.Elapsed.TotalSeconds;
                    reply = null;
                    talkState = TalkState.Thinking;
                    working = "Opening Notepad";
                    for (int i = 0; i < 4; i++) UpdateTalk(now + i * 0.1);
                    working = "Typing hi";
                    UpdateTalk(now + 1);
                    UpdateTalk(now + 1.1);
                    working = null;
                    if (said() != "Capri says: Opening Notepad | Capri says: Typing hi") throw new Exception("Her job notes in the bubble didn't each go once: " + said());
                    fresh();
                    reply = "Want me to delete them?";
                    replyStart = now;
                    talkState = TalkState.Talking;
                    box.Choose(delegate { }, "Delete 2 files", new[] { "a.txt", "b.txt" });
                    UpdateTalk(now + 4);
                    UpdateTalk(now + 4.1);
                    box.Choose(null);
                    if (said() != "Capri says: Want me to delete them? Delete 2 files. a.txt b.txt Yes or no?") throw new Exception("Her yes or no question went to screen readers wrong: " + said());
                    checks.Add("PASS her job notes while she works go to screen readers once each, and a yes or no she asks goes with its title, items and the choice");
                }
                finally
                {
                    working = null;
                    box.Choose(null);
                    CloseTalk();
                    box.Layer = boxLayer;
                    docked = dockWas;
                    hidden = hiddenWas;
                    pace = paceWas;
                }

                using (Overlay hud = new Overlay("Capri HUD"))
                {
                    hud.Layer = none;
                    hud.Present(new Bitmap(8, 8), new Point(0, 0));
                    fresh();
                    HudLife life = new HudLife();
                    life.Window = hud;
                    life.Start(0);
                    life.Say("Nice shot.", 10);
                    life.Step(0.5);
                    if (said() != "") throw new Exception("A HUD line went to screen readers before it was typed out.");
                    for (int i = 0; i < 5; i++) life.Step(2 + i * 0.1);
                    life.Job("Opening Steam");
                    life.Job("Opening Steam");
                    life.Step(3);
                    if (said() != "Capri HUD: Nice shot. | Capri HUD: Opening Steam") throw new Exception("Her HUD lines went to screen readers wrong or twice: " + said());
                    checks.Add("PASS her Gaming Mode HUD reads a line once it's typed out and a job note once, not again on redraws");
                }

                Rectangle area = Screen.PrimaryScreen.WorkingArea;
                using (TaskPanel panel = new TaskPanel())
                {
                    panel.Layer = none;
                    object job = new object();
                    fresh();
                    panel.Begin(job, "open notepad and type hi", area);
                    panel.Begin(job, "open notepad and type hi", area);
                    panel.Add(job, new JobStep { Tool = "open", Label = "Opening Notepad" });
                    JobStep opened = new JobStep { Tool = "open", Label = "Opened Notepad", Finished = true };
                    panel.Add(job, opened);
                    panel.Busy(job, "thinking");
                    panel.Busy(job, "thinking again");
                    fake += Reader.Echo;
                    panel.End(job, "done", "Opened Notepad and typed hi.");
                    panel.Stop();
                    if (said() != "Capri task: Working on your task. | Capri task: Opened Notepad | Capri task: Opened Notepad and typed hi.") throw new Exception("Her task panel went to screen readers wrong: " + said());
                    checks.Add("PASS her task panel reads the job starting, each finished step once and how it ended, and not a step still going or a redraw");
                }

                using (Form target = new ReaderTarget { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(area.Left, area.Top, 320, 240), Opacity = 0 })
                using (Takeover badge = new Takeover())
                {
                    badge.Layer = none;
                    target.Show();
                    fresh();
                    badge.Follow(target.Handle, "Notepad", target.Bounds, 1);
                    badge.Follow(target.Handle, "Notepad", target.Bounds, 1);
                    badge.Stop();
                    target.Hide();
                    if (said() != "Capri control: Capri is controlling Notepad.") throw new Exception("Her control badge went to screen readers wrong: " + said());
                    checks.Add("PASS her control badge reads which window she's controlling once");
                }

                using (ClipToast toast = new ClipToast())
                {
                    toast.Layer = none;
                    toast.Motion = false;
                    fresh();
                    toast.Pop(@"C:\Clips\VALORANT 1.mp4", 30, "VALORANT", area);
                    toast.Hovering(true);
                    toast.Hovering(false);
                    toast.Age(ClipToast.Step);
                    toast.Hide();
                    if (said() != "Clip saved: Clip saved: 30 seconds of VALORANT.") throw new Exception("Her clip popup went to screen readers wrong or twice: " + said());
                    if (ClipToast.Spoken(120) != "2 minutes" || ClipToast.Spoken(1) != "1 second" || ClipToast.Spoken(95) != "1:35") throw new Exception("A clip's length reads wrong aloud.");
                    checks.Add("PASS her clip popup reads once with the clip's length in words, not again when hovered or redrawn");
                }
            }
            finally
            {
                Reader.Heard = heardWas;
                Reader.Clock = clockWas;
                Reader.Forget();
            }
        }
    }
}
