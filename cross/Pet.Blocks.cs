using System;
using System.Collections.Generic;
using System.IO;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        internal void BlockChecks(List<string> checks, string output)
        {
            string folder = Path.Combine(Path.GetTempPath(), "capri-blocks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            OpenBlockPlacer();
            BlockPlacerWindow placer = BlockPlacer;
            try
            {
                placer.UseMaterial("brick");
                placer.Record();
                placer.Put();
                placer.Select(new BlockPoint(1, 0, 0));
                placer.UseMaterial("glass");
                placer.Put();
                placer.Select(new BlockPoint(1, 1, 0));
                placer.Put();
                placer.Record();
                if (placer.Plot.Count != 3 || placer.Plot.Recorded != 3) throw new Exception("Her block placer didn't add and record blocks on Linux.");
                placer.Select(new BlockPoint(5, 0, 5));
                placer.SetEye();
                placer.Select(new BlockPoint(1, 0, 0));
                if (!placer.Detail.Contains("glass at") || !placer.Detail.Contains("sightline")) throw new Exception("Her block placer didn't describe the square and the sightline.");
                BlockBlueprint built = placer.Plot.Capture("Smoke wall", true);
                string file = Path.Combine(folder, "wall.json");
                if (!placer.SaveBlueprint(built, file, true, false)) throw new Exception("Her block placer didn't save a blueprint: " + placer.Said);
                BlockBlueprint read = BlockBlueprint.Read(file);
                if (read.Cells.Count != 3 || read.Name != "Smoke wall") throw new Exception("Her block placer's blueprint didn't read back.");
                placer.Select(new BlockPoint(6, 0, 6));
                placer.Stage(read);
                placer.Rotate();
                if (placer.PreviewCount != 3) throw new Exception("Her block placer didn't preview the blueprint.");
                placer.Place();
                placer.Place();
                if (placer.Plot.Count != 6 || placer.Staged != null) throw new Exception("Her block placer didn't place the blueprint after asking: " + placer.Said);
                string page = Path.Combine(folder, "wall.html");
                if (!placer.SavePage(read, page) || !File.ReadAllText(page).Contains("<html")) throw new Exception("Her block placer didn't save the interactive page: " + placer.Said);
                string pictureFile = Path.Combine(folder, "pip.png");
                using (CapriDesktop.Gdi.Bitmap pip = CompanionSamples.Draw(CompanionSamples.Pip))
                using (FileStream stream = File.Create(pictureFile)) pip.Save(stream, CapriDesktop.Gdi.ImageFormat.Png);
                using (CapriDesktop.Gdi.Bitmap source = PlacerEyes.Read(pictureFile, true)) placer.StagePicture(BlockMosaic.Make(source));
                if (placer.Staged == null || placer.Staged.Cells.Count < 20) throw new Exception("Her block placer didn't turn a picture into a mosaic: " + placer.Said);
                placer.Cancel();
                using (BlockVision seen = PlacerEyes.CheckFile(pictureFile, delegate { return true; }))
                {
                    if (!seen.ObjectsReady) throw new Exception("Her image inspector couldn't run its object model on Linux.");
                    if (seen.TextReady != PlacerWords.Ready) throw new Exception("Her image inspector's text reading didn't follow tesseract.");
                }
                List<VisionBox> words = PlacerWords.Read("level\tpage_num\tblock_num\tpar_num\tline_num\tword_num\tleft\ttop\twidth\theight\tconf\ttext\n5\t1\t1\t1\t1\t1\t10\t20\t30\t12\t91.5\tCapri\n5\t1\t1\t1\t1\t2\t50\t20\t30\t12\t12\tnoise\n");
                if (words.Count != 1 || words[0].Label != "Capri" || words[0].Bounds.X != 10 || !words[0].Word) throw new Exception("Her image inspector misread tesseract's words.");
            }
            finally
            {
                placer.Close();
                try { Directory.Delete(folder, true); }
                catch (IOException) { }
            }
            checks.Add("PASS her block placer on Linux: blocks, layers, sightlines, recording, blueprints, rotate and place, mosaics, the offline page, and offline object detection with tesseract text when it's installed");
        }
    }
}
