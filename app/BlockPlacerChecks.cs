using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal static class BlockPlacerChecks
    {
        internal static void Run(List<string> checks, string folder)
        {
            Directory.CreateDirectory(folder);
            Geometry(checks, folder);
            Eyes(checks, folder);
            using (BlockPlacerWindow window = new BlockPlacerWindow())
            {
                window.Sample();
                Draw(window, Path.Combine(folder, "workshop.png"), new Size(940, 670), BlockPreview.ColorOf("brick"));
                Draw(window, Path.Combine(folder, "workshop-compact.png"), new Size(740, 575), BlockPreview.ColorOf("brick"));
            }
            checks.Add("PASS Block placer rendered its rotated import preview at normal and constrained Windows window sizes");
        }

        private static void Geometry(List<string> checks, string folder)
        {
            BlockPlot plot = new BlockPlot();
            BlockPoint old = new BlockPoint(12, 5, 20), baseCell = new BlockPoint(4, 2, 6), tall = new BlockPoint(4, 3, 7), erased = new BlockPoint(5, 2, 7);
            Require(plot.Put(old, "stone") && !plot.Put(old, "brick"), "adding to an occupied square must leave the old block alone");
            plot.Start();
            Require(plot.Put(baseCell, "planks") && plot.Put(tall, "glass") && plot.Put(erased, "brick") && plot.Remove(erased), "recorded editing failed");
            plot.Stop();
            Require(plot.Put(erased, "brick") && plot.Recorded == 2 && plot.Count == 4, "the stopped recording changed with the plot");
            Require(!plot.MatchesRecording(), "the stopped recording claimed to match the entire plot");
            BlockBlueprint captured = plot.Capture("Recorded bench", true);
            Require(captured.Cells.Count == 2 && captured.Cells[0].At.Equals(new BlockPoint(0, 0, 0)) && captured.Size.Equals(new BlockPoint(1, 2, 2)), "capture didn't normalize the new cells to their lowest corner");
            string file = Path.Combine(folder, "recording.json");
            captured.Save(file, File.Exists(file));
            bool protectedFile = false;
            try { captured.Save(file, false); }
            catch (IOException) { protectedFile = true; }
            Require(protectedFile && BlockBlueprint.Read(file).Json() == captured.Json(), "saving replaced an existing file without permission or changed the data");
            checks.Add("PASS Block placer records explicit edits, keeps the stopped recording and saves a round-trippable version 1 blueprint");

            const string upstream = "{\"name\":\"Bench\",\"kind\":\"Build\",\"size\":[1,2,2],\"icon\":\"planks\",\"version\":1,\"cells\":[[0,0,0,\"planks\",4],[0,1,1,\"glass\",0]],\"bits\":[],\"zones\":[]}";
            BlockBlueprint incoming = BlockBlueprint.Parse(upstream);
            BlockPoint origin = new BlockPoint(8, 0, 9);
            List<BlockCell> ready = incoming.At(origin, 1);
            Require(ready[0].At.Equals(origin) && ready[0].Facing == 10 && ready[1].At.Equals(new BlockPoint(9, 1, 9)) && ready[1].Facing == 1, "blueprint position or facing did not turn like the upstream world");
            Require(plot.Count == 4 && plot.Refusal(incoming, origin, 1, ready) == null, "precision preview mutated the plot");
            Require(plot.Put(ready[1].At, "stone") && plot.Place(incoming, origin, 1) != null && plot.Get(origin) == null, "placement partly changed the plot when one cell overlapped");
            plot.Remove(ready[1].At);
            Require(plot.Place(incoming, new BlockPoint(63, 0, 9), 1) != null && plot.Place(incoming, origin, 1) == null && plot.Get(origin).Material == "planks", "placement didn't reject an overflowing boundary or couldn't stamp valid geometry");
            Reject(upstream.Replace("\"version\":1", "\"version\":1,\"version\":1"));
            Reject(upstream.Replace("\"zones\":[]", "\"graph\":{\"run\":\"powershell\"}"));
            Reject(upstream.Replace("\"bits\":[]", "\"bits\":[[0,0,0,0,[]]]"));
            Reject(upstream.Replace("[0,1,1,\"glass\",0]", "[0,0,0,\"glass\",0]"));
            Reject(upstream.Replace("\"planks\",4", "\"../../planks\",4"));
            Reject(upstream.Replace("\"size\":[1,2,2]", "\"size\":[1,65,2]"));
            checks.Add("PASS Block placer previews and rotates upstream geometry, rejects malformed and executable inputs, and places all or none at plot boundaries and collisions");

            BlockPlot sight = new BlockPlot();
            BlockPoint from = new BlockPoint(0, 0, 0), hidden = new BlockPoint(1, 0, 0), to = new BlockPoint(3, 0, 0);
            sight.Put(hidden, "glass");
            sight.Put(to, "stone");
            Require(sight.Obstruction(from, to) == null, "glass or the selected target hid the sightline");
            sight.Remove(hidden);
            sight.Put(hidden, "stone");
            Require(sight.Obstruction(from, to).At.Equals(hidden), "a solid cell didn't block the sandbox sightline");
            checks.Add("PASS Block placer sightlines pass through glass, stop at solid blocks and stay inside the sandbox");
        }

        private static void Eyes(List<string> checks, string folder)
        {
            float[] grids = new float[112 * 2];
            grids[0] = .92f;
            grids[112 + 16] = .8f;
            List<float[]> boxes = PlacerEyes.Decode(grids, 2, 112);
            Require(boxes.Count == 1 && boxes[0][5] == 0, "NanoDet did not suppress the overlapping, lower-scored box");
            Require(PlacerEyes.Notices().Contains("RangiLyu") && PlacerEyes.Notices().Contains("Apache License"), "NanoDet licence or notice was missing from the app");
            string path = Path.Combine(folder, "sample.png");
            using (Bitmap input = new Bitmap(900, 280))
            using (Graphics draw = Graphics.FromImage(input))
            using (Font letters = new Font(FontFamily.GenericSansSerif, 70, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                draw.Clear(Color.White);
                draw.DrawString("BLOCK PLACER", letters, Brushes.Black, new PointF(20, 40));
                input.Save(path, ImageFormat.Png);
            }
            using (BlockVisionWindow window = new BlockVisionWindow())
            {
                BlockVision result = Task.Run(delegate { return PlacerEyes.Scan(path); }).GetAwaiter().GetResult();
                window.Present(result);
                Require(result.Image.Width == PlacerEyes.Wide && result.Image.Height == 199, "selected image wasn't scaled to bounded detection input");
                if (result.ObjectsReady) checks.Add("PASS Block placer Eyes evaluates the bundled NanoDet model using Windows ML on a selected image fixture");
                else checks.Add("LIMIT Block placer Eyes: Windows ML could not run NanoDet on this host");
                if (result.TextReady)
                {
                    Require(result.Boxes.Any(box => box.Word && string.Equals(box.Label, "PLACER", StringComparison.OrdinalIgnoreCase) && box.Bounds.Width > 0), "OCR didn't return the fixture text and its mapped bounds");
                    checks.Add("PASS Block placer Eyes reads the selected fixture's words and maps their boxes locally with Windows OCR");
                }
                else checks.Add("LIMIT Block placer Eyes: Windows OCR could not open a language on this host");
                Draw(window, Path.Combine(folder, "image-inspector.png"), new Size(780, 540), Color.White);
            }
        }

        private static void Reject(string json)
        {
            bool denied = false;
            try { BlockBlueprint.Parse(json); }
            catch (FormatException) { denied = true; }
            Require(denied, "an invalid blueprint opened");
        }

        private static void Draw(Form window, string path, Size size, Color expected)
        {
            window.ClientSize = size;
            Require(window.Handle != IntPtr.Zero, "the preview window could not create an off-screen handle");
            window.PerformLayout();
            using (Bitmap image = new Bitmap(window.ClientSize.Width, window.ClientSize.Height))
            using (Graphics graphics = Graphics.FromImage(image))
            {
                graphics.Clear(window.BackColor);
                foreach (Control child in window.Controls) Paint(child, graphics, Point.Empty);
                image.Save(path, ImageFormat.Png);
                for (int y = image.Height / 4; y < image.Height * 3 / 4; y += 2)
                    for (int x = image.Width / 2; x < image.Width * 3 / 4; x += 2)
                        if (image.GetPixel(x, y).ToArgb() == expected.ToArgb()) return;
                throw new InvalidOperationException("The off-screen control capture missed the rendered preview.");
            }
        }

        private static void Paint(Control control, Graphics graphics, Point from)
        {
            Point at = new Point(from.X + control.Left, from.Y + control.Top);
            if (control.Width < 1 || control.Height < 1) return;
            using (Bitmap shot = new Bitmap(control.Width, control.Height))
            {
                control.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                graphics.DrawImageUnscaled(shot, at);
            }
            control.PerformLayout();
            foreach (Control child in control.Controls) Paint(child, graphics, at);
        }

        private static void Require(bool value, string failure) { if (!value) throw new InvalidOperationException(failure); }
    }
}
