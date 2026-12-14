using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private double crisisAt = -1;
        internal int CrisisCards;
        internal static Action<string, string> CrisisNotice = ShowCrisisNotice;

        private void CrisisCard()
        {
            double now = Now;
            if (crisisAt >= 0 && now - crisisAt < Crisis.Gap) return;
            crisisAt = now;
            CrisisCards++;
            if (Program.Smoke != null) return;
            CrisisNotice("You don't have to go through it alone", Crisis.Card(Crisis.Region()));
        }

        private static void ShowCrisisNotice(string title, string card)
        {
            if (!SpeechAudio.OnPath("notify-send")) return;
            Task.Run(delegate
            {
                ProcessStartInfo start = new ProcessStartInfo("notify-send") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                foreach (string part in new[] { "--app-name=Capri", "--expire-time=15000", "--action=open=Find a line", title, card }) start.ArgumentList.Add(part);
                try
                {
                    using (Process process = Process.Start(start))
                    {
                        if (process == null) return;
                        Task<string> said = process.StandardOutput.ReadToEndAsync();
                        process.StandardError.ReadToEndAsync();
                        if (!process.WaitForExit(120000)) { try { process.Kill(); } catch (Exception) { } return; }
                        if (said.Result.Trim() == "open") Limbs.Launch("xdg-open", new[] { Crisis.Page });
                    }
                }
                catch (System.ComponentModel.Win32Exception) { }
                catch (InvalidOperationException) { }
            });
        }

        private bool NoBrain { get { return Think == null && (Saved.NoAi || Brain.Off || Brain.Remote == null && Brain.Model == null); } }

        private bool CrisisHeard(string text, ref Func<string, string> handed)
        {
            if (Security.FromMod(text) || !Crisis.Means(text)) return false;
            CrisisCard();
            if (handed != null || !NoBrain) return true;
            string line = Crisis.Line(Crisis.Region());
            handed = delegate { return line; };
            return true;
        }

        internal void CrisisChecks(List<string> checks)
        {
            string problem = Crisis.Check();
            if (problem != null) throw new Exception(problem);
            int was = CrisisCards;
            double at = crisisAt;
            Func<string, string> handed = null;
            try
            {
                crisisAt = -1;
                if (CrisisHeard("this boss makes me want to die", ref handed) || CrisisCards != was) throw new Exception("A game line got her crisis card.");
                if (!CrisisHeard("i don't want to live anymore", ref handed) || CrisisCards != was + 1) throw new Exception("A sincere message didn't get her crisis card.");
                if (NoBrain && (handed == null || handed("") != Crisis.Line(Crisis.Region()))) throw new Exception("With no brain, a sincere message didn't get her crisis line.");
                if (!NoBrain && handed != null) throw new Exception("With a brain, her crisis line took the answer away from it.");
                handed = null;
                CrisisHeard("im suicidal", ref handed);
                if (CrisisCards != was + 1) throw new Exception("Her crisis card came twice in ten minutes.");
            }
            finally { crisisAt = at; }
            checks.Add("PASS her crisis lines on Linux: a sincere self-harm message gets her helpline card once in ten minutes and, with no brain, her local crisis line; game talk doesn't");
        }
    }
}
