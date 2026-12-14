using System;
using System.Collections.Generic;
using System.IO;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        internal const int SeatRow = (int)((SitY - PerchShiftY) * 384);
        internal const int LedgeRow = (int)((SitY - 0.5 - LieShiftY + LieHeight / 2) / LieHeight * 250);

        internal static void MakerFrames()
        {
            string[] strips = { "perch_talk", "laydown_blink", "laydown_blink_glitch", "laydown_sleep", "laydown_leave", "form", "click" };
            int[] counts = { 60, 8, 8, 60, 12, Ribbons.Drawings, 20 };
            for (int i = 0; i < strips.Length; i++) if (Mods.OwnFramesOf(strips[i]) <= 0) Mods.OwnFrames(strips[i], counts[i]);
        }

        internal void MakerChecks(List<string> checks, string output)
        {
            if (SeatRow != 267 || LedgeRow != 142) throw new Exception("Her companion maker lost her seat and ledge rows: " + SeatRow + ", " + LedgeRow + ".");
            using (CapriDesktop.Gdi.Bitmap paper = new CapriDesktop.Gdi.Bitmap(3, 2, CapriDesktop.Gdi.PixelFormat.Format32bppArgb))
            {
                int[] put = { unchecked((int)0xFF102030), unchecked((int)0x80FF0000), 0, unchecked((int)0x40FFFFFF), unchecked((int)0xFF00FF00), unchecked((int)0xC0123456) };
                CompanionBody.Put(paper, put, new System.Drawing.Rectangle(0, 0, 3, 2));
                int[] read = CompanionBody.Pixels(paper);
                for (int i = 0; i < put.Length; i++)
                {
                    int a = (put[i] >> 24) & 255, b = (read[i] >> 24) & 255;
                    if (a != b || a == 255 && put[i] != read[i] || a >= 64 && Math.Abs(((put[i] >> 16) & 255) - ((read[i] >> 16) & 255)) > 4) throw new Exception("Her companion maker's pixels didn't come back as they went in on Linux.");
                }
            }
            Mainframe frame = GlassModel;
            frame.MakeCompanion();
            Mainframe.CompanionMakerSheet sheet = frame.Maker;
            if (sheet == null) throw new Exception("Her companion maker didn't open on Linux.");
            try
            {
                CompanionDraft draft = sheet.Draft;
                CompanionSamples.Load(draft, CompanionSamples.Pip);
                CompanionDraft.Job job = draft.Next();
                if (job == null) throw new Exception("Her companion maker had nothing to draw for Pip.");
                Dictionary<string, byte[]> made = CompanionDraft.Make(job, delegate { });
                if (!draft.Take(job, made) || !draft.Fresh) throw new Exception("Her companion maker didn't keep Pip's strips.");
                foreach (string title in new[] { "idle", "idle_blink", "idle_mouth", "perch", "laydown", "walk", "dangle" })
                {
                    byte[] png;
                    int wide, high;
                    if (!draft.Strips.TryGetValue(title + ".png", out png) || !Mods.PngSize(new MemoryStream(png), out wide, out high) || wide <= 0 || high <= 0) throw new Exception("Her companion maker drew no " + title + " strip for Pip.");
                }
                using (CapriDesktop.Gdi.Bitmap idle = new CapriDesktop.Gdi.Bitmap(new MemoryStream(draft.Strips["idle.png"])))
                {
                    int[] pixels = CompanionBody.Pixels(idle);
                    int drawn = 0;
                    foreach (int pixel in pixels) if (((pixel >> 24) & 255) > 16) drawn++;
                    if (drawn < pixels.Length / 50) throw new Exception("Her companion maker drew Pip almost empty on Linux.");
                }
                if (output != null) File.WriteAllBytes(Path.Combine(output, "maker-pip-idle.png"), draft.Strips["idle.png"]);
                string file = Path.Combine(Path.GetTempPath(), "capri-maker-" + Guid.NewGuid().ToString("N") + Mods.CompanionExtension);
                try
                {
                    draft.Write(file);
                    if (new FileInfo(file).Length < 1000) throw new Exception("Her companion maker wrote an empty pack.");
                }
                finally { if (File.Exists(file)) File.Delete(file); }
                sheet.Pick("Sitting");
                if (!sheet.Showing.StartsWith("Sitting ", StringComparison.Ordinal) || !sheet.ShowsStrip) throw new Exception("Her companion maker's preview didn't show Pip sitting.");
            }
            finally { sheet.Close(); }
            checks.Add("PASS her companion maker on Linux: Pip is drawn into every strip through the shared maker, the pack is written, and the preview steps through poses");
        }
    }

    internal static class Ribbons
    {
        internal const int Drawings = 9, Ball = 5;
    }
}
