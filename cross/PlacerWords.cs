using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using CapriDesktop.Gdi;

namespace CapriDesktop
{
    internal static class PlacerWords
    {
        internal static Func<bool> Present = delegate { return SpeechAudio.OnPath("tesseract"); };

        internal static bool Ready { get { return Present(); } }

        internal static bool Remote(string full)
        {
            Dictionary<string, MacFiles.Mount> mounts;
            try { mounts = MacFiles.Mounts(MacFiles.MountTable()); }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            MacFiles.Mount under = null;
            foreach (MacFiles.Mount mount in mounts.Values)
                if ((full == mount.Point || full.StartsWith(mount.Point.TrimEnd('/') + "/", StringComparison.Ordinal)) && (under == null || mount.Point.Length > under.Point.Length)) under = mount;
            return under != null && under.Skipped;
        }

        internal static List<VisionBox> Read(string tsv)
        {
            List<VisionBox> words = new List<VisionBox>();
            foreach (string line in (tsv ?? "").Split('\n'))
            {
                string[] fields = line.TrimEnd('\r').Split('\t');
                if (fields.Length < 12 || fields[0] != "5") continue;
                string text = fields[11].Trim();
                double confidence;
                int left, top, width, height;
                if (text.Length == 0 || !double.TryParse(fields[10], NumberStyles.Float, CultureInfo.InvariantCulture, out confidence) || confidence < 60) continue;
                if (!int.TryParse(fields[6], out left) || !int.TryParse(fields[7], out top) || !int.TryParse(fields[8], out width) || !int.TryParse(fields[9], out height) || width <= 0 || height <= 0) continue;
                words.Add(new VisionBox(text, 1, new System.Drawing.RectangleF(left, top, width, height), true));
            }
            return words.OrderByDescending(word => word.Bounds.Width * word.Bounds.Height).Take(PlacerEyes.WordsMost).ToList();
        }

        internal static List<VisionBox> Words(Bitmap image) { return Read(Tsv(image)); }

        internal static List<ReadWord> Phrases(Bitmap image) { return Lines(Tsv(image)); }

        internal static List<ReadWord> Lines(string tsv)
        {
            List<ReadWord> lines = new List<ReadWord>();
            Dictionary<string, ReadWord> byLine = new Dictionary<string, ReadWord>();
            foreach (string line in (tsv ?? "").Split('\n'))
            {
                string[] fields = line.TrimEnd('\r').Split('\t');
                if (fields.Length < 12 || fields[0] != "5") continue;
                string text = fields[11].Trim();
                double confidence;
                int left, top, width, height;
                if (text.Length == 0 || !double.TryParse(fields[10], NumberStyles.Float, CultureInfo.InvariantCulture, out confidence) || confidence < 60) continue;
                if (!int.TryParse(fields[6], out left) || !int.TryParse(fields[7], out top) || !int.TryParse(fields[8], out width) || !int.TryParse(fields[9], out height) || width <= 0 || height <= 0) continue;
                string key = fields[1] + "." + fields[2] + "." + fields[3] + "." + fields[4];
                ReadWord word = new ReadWord { Text = text, Box = new System.Drawing.Rectangle(left, top, width, height) };
                ReadWord phrase;
                if (!byLine.TryGetValue(key, out phrase))
                {
                    phrase = new ReadWord { Text = text, Box = word.Box, Parts = new List<ReadWord> { word } };
                    byLine[key] = phrase;
                    lines.Add(phrase);
                    continue;
                }
                phrase.Text += " " + text;
                phrase.Box = System.Drawing.Rectangle.Union(phrase.Box, word.Box);
                phrase.Parts.Add(word);
            }
            return lines;
        }

        private static string Tsv(Bitmap image)
        {
            string file = Path.Combine(Path.GetTempPath(), "capri-words-" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                using (FileStream stream = File.Create(file)) image.Save(stream, ImageFormat.Png);
                ProcessStartInfo start = new ProcessStartInfo("tesseract") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                foreach (string part in new[] { file, "-", "tsv" }) start.ArgumentList.Add(part);
                using (Process process = Process.Start(start))
                {
                    if (process == null) return "";
                    var said = process.StandardOutput.ReadToEndAsync();
                    process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(15000)) { try { process.Kill(true); } catch (Exception) { } return ""; }
                    return process.ExitCode == 0 ? said.Result : "";
                }
            }
            catch (System.ComponentModel.Win32Exception) { return ""; }
            finally
            {
                try { File.Delete(file); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    internal static partial class PlacerEyes
    {
        internal static List<VisionBox> Words(Bitmap image) { return PlacerWords.Words(image); }

        private static List<float[]> Infer(float[] data)
        {
            byte[] bytes;
            using (Stream carried = typeof(PlacerEyes).Assembly.GetManifestResourceStream(Model))
            {
                if (carried == null) throw new FileNotFoundException("The object recognition model is missing.");
                using (MemoryStream copy = new MemoryStream()) { carried.CopyTo(copy); bytes = copy.ToArray(); }
            }
            try
            {
                using (InferenceSession session = new InferenceSession(bytes))
                {
                    string input = session.InputMetadata.Keys.First();
                    DenseTensor<float> tensor = new DenseTensor<float>(data, new[] { 1, 3, Square, Square });
                    using (IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results = session.Run(new[] { NamedOnnxValue.CreateFromTensor(input, tensor) }))
                    {
                        Tensor<float> output = results.First().AsTensor<float>();
                        if (output.Dimensions.Length != 3) throw new InvalidDataException("The object recognition model returned an unexpected result.");
                        return Decode(output.ToArray(), output.Dimensions[1], output.Dimensions[2]);
                    }
                }
            }
            catch (OnnxRuntimeException error) { throw new InvalidOperationException(error.Message); }
            catch (DllNotFoundException error) { throw new NotSupportedException(error.Message); }
            catch (TypeInitializationException error) { throw new NotSupportedException(error.Message); }
        }
    }
}
