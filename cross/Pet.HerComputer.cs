using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember(EmitDefaultValue = false)] internal bool HerComputer;
    }

    internal sealed partial class Pet
    {
        private HerComputerWindow herComputer;
        private string herHandOffAsk;

        internal bool HerComputerOn { get { return Saved.HerComputer; } }

        private string HerComputerFolder { get { return Path.Combine(folder, "her-computer"); } }

        internal void ToggleHerComputer()
        {
            Saved.HerComputer = !Saved.HerComputer;
            if (!Saved.HerComputer) { CloseHerComputer(); ForgetErrands(); }
            Save();
            NotifySettings();
        }

        internal void OpenHerComputer()
        {
            try { ShowHerComputer(true); }
            catch (Exception error) { Brain.Log("her computer", -1, "open failed: " + error.Message); Talk.Answer("(her computer)", "My computer wouldn't open: " + error.Message); }
        }

        private HerComputerWindow ShowHerComputer(bool activate)
        {
            MakeHerComputer();
            if (!activate)
            {
                if (!herComputer.Visible) herComputer.ShowQuietly();
                return herComputer;
            }
            if (!herComputer.Visible) herComputer.Show();
            if (herComputer.WindowState == Gdi.FormWindowState.Minimized) herComputer.WindowState = Gdi.FormWindowState.Normal;
            herComputer.Activate();
            return herComputer;
        }

        private bool HerThinks { get { return !Brain.Off && (Brain.Model != null || Brain.Remote != null); } }

        private void MakeHerComputer()
        {
            if (herComputer != null && !herComputer.IsDisposed) return;
            herComputer = new HerComputerWindow(new HerComputer(HerComputerFolder));
            herComputer.Ask = delegate(string system, string user) { return Brain.Quick(system, user, 700); };
            herComputer.CanThink = delegate { return HerThinks; };
            herComputer.Tell = delegate(string line) { Dispatcher.UIThread.Post(delegate { if (!quitting) Blurt("her computer", line); }); };
            herComputer.HandOff = delegate(HerJob done) { Dispatcher.UIThread.Post(delegate { HerComputerHandOff(done); }); };
            herComputer.Finished = delegate(HerJob done) { Dispatcher.UIThread.Post(delegate { HerErrandDone(done); }); };
            herComputer.CheckedIn = HerErrandCheckIn;
            herComputer.Asked = delegate(HerJob asking) { Dispatcher.UIThread.Post(delegate { HerErrandAsked(asking); }); };
            herComputer.StateChanged = delegate(HerJob job, string state) { Dispatcher.UIThread.Post(delegate { if (state == "done" && EarnPoints) Points.Job(); }); };
        }

        private bool HerWindowShown { get { HerComputerWindow window = herComputer; return window != null && !window.IsDisposed && window.Visible && window.WindowState != Gdi.FormWindowState.Minimized; } }

        private void HerErrandDone(HerJob done)
        {
            if (quitting || done == null) return;
            string answer = (done.Answer ?? "").Trim();
            if (answer.Length == 0) return;
            Brain.Remember("(Her computer finished: " + HerComputer.Short(done.Task, 200) + ")", answer);
            if (ErrandNews("done", ErrandNote.First(answer), done.Id)) Brain.Log("her computer", 0, "errand done while away, told the phone");
            DeliverErrand(done.Id, done.Task, answer, done.Note, done.Suggest);
        }

        private bool HerErrandCheckIn(HerJob job, string line)
        {
            if (job == null || job.Updates.Count >= HerJobs.MostUpdates) return false;
            if (job.Updates.Count > 0 && (DateTime.Now - HerJobs.When(job.Updates[job.Updates.Count - 1].At)).TotalMinutes < 10) return false;
            Dispatcher.UIThread.Post(delegate
            {
                if (quitting) return;
                if (!Saved.NoCheckIns && !Hushed && !HerWindowShown) Blurt("her computer", line);
            });
            return true;
        }

        private void HerErrandAsked(HerJob asking)
        {
            if (quitting || asking == null || string.IsNullOrEmpty(asking.Question) || HerWindowShown) return;
            Blurt("her computer", asking.Question);
        }

        private void HerComputerBackground()
        {
            if (!Saved.HerComputer || Program.Smoke != null || (herComputer != null && !herComputer.IsDisposed)) return;
            try
            {
                HerJobs saved = new HerJobs(HerComputerFolder);
                if (saved.Waiting == 0 && saved.Repeating().Count == 0) return;
                MakeHerComputer();
                herComputer.RunHidden();
            }
            catch (Exception error) { Brain.Log("her computer", -1, "background start failed: " + error.Message); }
        }

        private void CloseHerComputer()
        {
            if (herComputer != null && !herComputer.IsDisposed) herComputer.CloseForGood();
            herComputer = null;
        }

        private void SetUpHerComputer()
        {
            DispatcherTimer.RunOnce(delegate { Program.Guard(HerComputerBackground); }, TimeSpan.FromSeconds(8));
            Closed += delegate { CloseHerComputer(); };
        }

        private string HerComputerAsk(string input)
        {
            if (input != null && herHandOffAsk != null && input.Trim() == herHandOffAsk) { herHandOffAsk = null; return null; }
            string errand = HerComputerJob(input) == null ? HerErrandJob(input) : null;
            if (!Saved.HerComputer) return errand == null || !Regex.IsMatch(input ?? "", @"\berrand\b", RegexOptions.IgnoreCase) ? null : "I can run that in the background on my own computer. Turn on Her own computer under Mainframe > Settings > HER COMPUTER first.";
            if (errand != null)
            {
                HerComputerWindow running = ShowHerComputer(false);
                return running.Start(errand, "") ?? "On it. I'll work on that on my computer and come find you when it's done.";
            }
            if (HerComputerOpenAsked(input)) { OpenHerComputer(); return "Opened my computer."; }
            if (Regex.IsMatch(input ?? "", @"\bstop\b.{0,30}\b(?:your|ur) (?:own |little )?(?:computer|pc)\b", RegexOptions.IgnoreCase) && herComputer != null && herComputer.Busy) { herComputer.StopTask(); return "Stopped what I was doing on my computer."; }
            string job = HerComputerJob(input);
            if (job == null) return null;
            HerComputerWindow window = ShowHerComputer(true);
            if (job.Length == 0) return window.Busy ? "I'm busy on my computer: " + window.Doing + "." : "Just pottering about on my computer. Want me to do something on it?";
            string after;
            job = HerComputerSplit(job, out after);
            string problem = window.Start(job, after);
            if (problem == null && after.Length > 0) return "Looking it up on my computer first, then I'll " + HerComputer.Short(after, 80) + " on yours.";
            return problem ?? "On it, on my computer.";
        }

        private void HerComputerHandOff(HerJob done)
        {
            if (quitting || string.IsNullOrEmpty(done.After)) return;
            string found = HerComputer.Short(Regex.Replace(done.Answer ?? "", @"\s+", " ").Trim(), 900);
            string ask = (done.After + ". You just researched this yourself (" + HerComputer.Short(done.Task, 200) + ") and found: " + found).Trim();
            herHandOffAsk = ask;
            int waited = 0;
            DispatcherTimer wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            wait.Tick += delegate
            {
                waited += 400;
                if ((Talk.Thinks || Talk.Aloud) && waited < 30000) return;
                wait.Stop();
                if (!quitting) Hear(ask);
            };
            wait.Start();
        }

        internal static string HerComputerJob(string said)
        {
            string text = (said ?? "").Trim();
            Match on = Regex.Match(text, @"\s*,?\s*\b(?:on|using|use|with|from|in) (?:your|ur) (?:own |little )?(?:computer|pc|laptop)\b[.!?]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!on.Success) return null;
            string job = (text.Substring(0, on.Index) + " " + text.Substring(on.Index + on.Length)).Trim().TrimStart(',', ':', ';', '-').Trim();
            job = Regex.Replace(job, @"^(?:hey\s+)?capri[,!.]?\s*", "", RegexOptions.IgnoreCase).Trim();
            job = Regex.Replace(job, @"^(?:(?:can|could|would|will) you\s+|please\s+|go\s+|and\s+|to\s+)+", "", RegexOptions.IgnoreCase).Trim().TrimEnd('?', '.', '!', ',').Trim();
            if (Regex.IsMatch(job, @"^(?:(?:what(?:'s| is| are)?|how(?:'s| is)?)(?: you| it)?(?: doing| going| up to)?(?: there)?|anything|something|stuff|things)$", RegexOptions.IgnoreCase)) return "";
            return job;
        }

        internal static string HerErrandJob(string said)
        {
            string text = Regex.Replace((said ?? "").Trim(), @"\s+", " ");
            text = Regex.Replace(text, @"^(?:hey\s+)?capri[,!.]?\s*", "", RegexOptions.IgnoreCase).Trim();
            const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
            Match errand = Regex.Match(text, @"^(?:(?:can|could|would|will) you\s+|please\s+)*(?:(?:go\s+)?(?:run|do)\s+(?:me\s+)?an errand|errand)\s*(?:for me)?\s*[:,-]?\s*(?:to\s+)?(.{3,})$", options);
            if (errand.Success) return Tidy(errand.Groups[1].Value);
            Match background = Regex.Match(text, @"^(.{3,}?)\s*,?\s*(?:in the background|while i'?m (?:away|out|gone|asleep|at work|at school|busy|sleeping|offline)|while i (?:sleep|work|game|play))[.!?]*$", options);
            if (background.Success && !Regex.IsMatch(background.Groups[1].Value, @"^(?:(?:can|could|would|will) you\s+|please\s+|go\s+)*(?:play|open|launch|start|run|listen|put on|stream|record|keep|leave|have)\b", options)) return Tidy(background.Groups[1].Value);
            if (Regex.IsMatch(text, @"\bkeep an eye on\b", options)) return Tidy(text);
            if (Regex.IsMatch(text, @"\b(?:let me know|tell me|ping me|notify me|text me)\s+(?:when|if|once|as soon as)\b.*\b(?:drops?|on sale|sale|back in stock|restocks?|in stock|comes? out|releases?|released|announced|goes live|drops|price|cheaper|available|tickets|results?|score)\b", options)) return Tidy(text);
            return null;
        }

        private static string Tidy(string job)
        {
            job = Regex.Replace(job ?? "", @"^(?:(?:can|could|would|will) you\s+|please\s+|go\s+|and\s+|to\s+)+", "", RegexOptions.IgnoreCase).Trim().TrimEnd('?', '.', '!', ',').Trim();
            return job.Length < 3 ? null : job;
        }

        internal static bool HerComputerOpenAsked(string said)
        {
            return Regex.IsMatch((said ?? "").Trim(), @"\A(?:(?:hey\s+)?capri[,!.]?\s*)?(?:(?:can|could|would) you\s+)?(?:open|show(?: me)?|let me see|bring up)\s+(?:your|ur)\s+(?:own\s+|little\s+)?(?:computer|pc)(?: please)?[.!?]*\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        internal static string HerComputerSplit(string job, out string after)
        {
            after = "";
            string text = Regex.Replace(Regex.Replace((job ?? "").Trim(), @"\s+", " "), @" ,", ",");
            Match then = Regex.Match(text, @"(?:\s*,\s*|\s+)(?:and\s+)?then\s+((?:go\s+|and\s+)?(?:load(?:\s+it)?\s+up|load|launch|open|start(?:\s+up)?|boot(?:\s+it)?\s+up|hop\s+on|jump\s+on|get\s+on|play|go\s+play|go\s+get|go\s+and\s+get)\b.*)$", RegexOptions.IgnoreCase);
            if (!then.Success || then.Index == 0 || Regex.IsMatch(then.Groups[1].Value, @"\b(?:results?|links?|pages?|tabs?|sites?|websites?|articles?|videos?|notes?|diary|stickers?)\b", RegexOptions.IgnoreCase)) return text;
            after = then.Groups[1].Value.Trim().TrimEnd('.', '!', '?').Trim();
            return text.Substring(0, then.Index).Trim().TrimEnd(',', '.').Trim();
        }

        internal void HerComputerChecks(List<string> checks)
        {
            bool herWas = Saved.HerComputer;
            HerComputerWindow.Quiet = true;
            try
            {
                if (new Settings().HerComputer) throw new Exception("Her own computer started on.");
                Saved.HerComputer = false;
                if (HerComputerShown != "off | closed" || HerComputerAsk("find me a recipe on your computer") != null) throw new Exception("Her own computer took a job while off: " + HerComputerShown);
                foreach (string notHers in new[] { "keep an eye on my health", "tell me when my health drops", "be quiet while I'm busy", "remind me to stretch while I work" })
                    if (HerComputerAsk(notHers) != null) throw new Exception("With her own computer off, an everyday ask was taken as an errand: " + notHers);
                if (HerComputerAsk("run an errand for me: find the cheapest flights to Bali") == null) throw new Exception("With her own computer off, an errand didn't say how to turn it on.");
                ToggleHerComputer();
                if (!Saved.HerComputer || !HerComputerShown.StartsWith("on", StringComparison.Ordinal)) throw new Exception("Her own computer's switch did not turn on: " + HerComputerShown);
                string check = HerComputer.Check();
                if (check != null) throw new Exception(check);
                using (HerComputerWindow herWindow = new HerComputerWindow(new HerComputer(HerComputerFolder)))
                using (Gdi.Bitmap herShot = herWindow.Snapshot())
                {
                    if (herShot.Width != HerComputer.Width || herShot.GetPixel(HerComputer.Width / 2, 60).A == 0) throw new Exception("Her computer's desktop didn't draw.");
                    if (!HerComputerWindow.CardBox.Contains(HerComputerWindow.StickerCell(HerComputer.StickerKinds.Length))) throw new Exception("Her malware bomb sticker fell off her sticker book.");
                    foreach (double boomTime in new[] { 0.5, 1.7, 3.0, 6.0 })
                    {
                        herWindow.ShowBoom(boomTime, new System.Drawing.PointF(640, 300));
                        if (!herWindow.Booming) throw new Exception("Her malware bomb didn't go off.");
                        using (Gdi.Bitmap boomShot = herWindow.Snapshot())
                            if (boomShot.GetPixel(HerComputer.Width / 2, 60).A == 0) throw new Exception("Her computer didn't draw while it blew up.");
                    }
                    herWindow.ShowBoom(60, new System.Drawing.PointF(640, 300));
                    if (herWindow.Booming) throw new Exception("Her computer never came back from the malware bomb.");
                    herWindow.TakeControlFor(5);
                    if (!herWindow.InControl) throw new Exception("Take control on her computer didn't hand over her mouse.");
                    herWindow.TakeControlFor(31);
                    if (herWindow.InControl) throw new Exception("Her computer kept her mouse with you after 30 idle seconds.");
                    string herVault = HerVault.Check(Path.Combine(Path.GetTempPath(), "capri-her-vault-" + Guid.NewGuid().ToString("N")));
                    if (herVault != null) throw new Exception(herVault);
                }
                OpenHerComputer();
                if (herComputer == null || !herComputer.Visible || HerComputerShown != "on | open") throw new Exception("Her computer's window didn't open on Mac or Linux: " + HerComputerShown);
                ToggleHerComputer();
                if (Saved.HerComputer || HerComputerShown != "off | closed") throw new Exception("Her own computer did not turn off: " + HerComputerShown);
                checks.Add("PASS her own computer on Mac and Linux: off by default, errands ask to turn it on, its switch saves, her desktop draws, her malware bomb blows up and reboots, take control stays yours until 30 idle seconds, her memories mirror into an Obsidian vault, and her window opens and closes");
            }
            finally
            {
                HerComputerWindow.Quiet = false;
                Saved.HerComputer = herWas;
                CloseHerComputer();
                Save();
            }
        }

        internal string HerComputerShown { get { return (Saved.HerComputer ? "on" : "off") + " | " + (herComputer == null || herComputer.IsDisposed ? "closed" : herComputer.Visible ? "open" : "hidden"); } }
    }
}
