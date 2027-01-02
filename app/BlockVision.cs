using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using Windows.AI.MachineLearning;
using Windows.Storage.Streams;

namespace CapriDesktop
{
    internal sealed class VisionBox
    {
        internal readonly string Label;
        internal readonly float Score;
        internal readonly RectangleF Bounds;
        internal readonly bool Word;

        internal VisionBox(string label, float score, RectangleF bounds, bool word) { Label = label; Score = score; Bounds = bounds; Word = word; }
    }

    internal sealed class BlockVision : IDisposable
    {
        internal readonly Bitmap Image;
        internal readonly List<VisionBox> Boxes;
        internal readonly bool ObjectsReady, TextReady;

        internal BlockVision(Bitmap image, List<VisionBox> boxes, bool objectsReady, bool textReady)
        {
            Image = image; Boxes = boxes; ObjectsReady = objectsReady; TextReady = textReady;
        }

        public void Dispose() { Image.Dispose(); }
    }

    internal static class PlacerEyes
    {
        internal const string Model = "Capri.Eyes.NanoDet416.onnx";
        internal const int Wide = 640, WordsMost = 32, ObjectsMost = 32;
        private const int FileMost = 20 * 1024 * 1024, ImageMost = 8000, PixelsMost = 24000000, Square = 416;
        private const float Cut = 0.35f, Overlap = 0.45f;
        private static readonly float[] Mean = { 103.53f, 116.28f, 123.675f }, Scale = { 1 / 57.375f, 1 / 57.12f, 1 / 58.395f };
        private static readonly int[] Strides = { 8, 16, 32, 64 };
        private static readonly string[] Names = { "person", "bicycle", "car", "motorcycle", "airplane", "bus", "train", "truck", "boat", "traffic light", "fire hydrant", "stop sign", "parking meter", "bench", "bird", "cat", "dog", "horse", "sheep", "cow", "elephant", "bear", "zebra", "giraffe", "backpack", "umbrella", "handbag", "tie", "suitcase", "frisbee", "skis", "snowboard", "sports ball", "kite", "baseball bat", "baseball glove", "skateboard", "surfboard", "tennis racket", "bottle", "wine glass", "cup", "fork", "knife", "spoon", "bowl", "banana", "apple", "sandwich", "orange", "broccoli", "carrot", "hot dog", "pizza", "donut", "cake", "chair", "couch", "potted plant", "bed", "dining table", "toilet", "tv", "laptop", "mouse", "remote", "keyboard", "cell phone", "microwave", "oven", "toaster", "sink", "refrigerator", "book", "clock", "vase", "scissors", "teddy bear", "hair drier", "toothbrush" };
        private static int scanning;

        internal static BlockVision Scan(string file)
        {
            return CheckFile(file, delegate { return true; });
        }

        internal static BlockVision CheckFile(string file, Func<bool> current)
        {
            return Check(delegate { return Read(file); }, true, current);
        }

        internal static BlockVision CheckWindow(Bitmap frame, Func<bool> current)
        {
            return Check(delegate { return Sample(frame); }, false, current);
        }

        private static BlockVision Check(Func<Bitmap> load, bool textAllowed, Func<bool> current)
        {
            Current(current);
            if (Interlocked.CompareExchange(ref scanning, 1, 0) != 0) throw new InvalidOperationException("The previous image is still being checked. Try again in a moment.");
            Bitmap image = null;
            try
            {
                image = load();
                Current(current);
                List<VisionBox> boxes = new List<VisionBox>();
                bool text = textAllowed && Ocr.Ready;
                if (text) boxes.AddRange(Words(image));
                Current(current);
                bool objects = true;
                try { boxes.AddRange(Objects(image)); }
                catch (ExternalException) { objects = false; }
                catch (NotSupportedException) { objects = false; }
                catch (TypeLoadException) { objects = false; }
                catch (InvalidCastException) { objects = false; }
                catch (InvalidOperationException) { objects = false; }
                catch (IOException) { objects = false; }
                Current(current);
                BlockVision result = new BlockVision(image, boxes, objects, text);
                image = null;
                return result;
            }
            finally
            {
                if (image != null) image.Dispose();
                Interlocked.Exchange(ref scanning, 0);
            }
        }

        private static void Current(Func<bool> current) { if (!current()) throw new OperationCanceledException(); }

        internal static string Draft(BlockVision inspection)
        {
            if (inspection == null || !inspection.ObjectsReady) return null;
            List<string> guesses = new List<string>();
            foreach (VisionBox box in inspection.Boxes)
            {
                if (box.Word || Array.IndexOf(Names, box.Label) < 0 || float.IsNaN(box.Score) || box.Score < 0 || box.Score > 1) continue;
                RectangleF rect = box.Bounds;
                float x = (rect.Left + rect.Width / 2) / inspection.Image.Width, y = (rect.Top + rect.Height / 2) / inspection.Image.Height;
                string across = x < .33 ? "left" : x > .67 ? "right" : "centre";
                string down = y < .33 ? "upper " : y > .67 ? "lower " : "";
                guesses.Add(box.Label + " (" + box.Score.ToString("P0", CultureInfo.InvariantCulture) + " score, " + down + across + ")");
                if (guesses.Count == 8) break;
            }
            if (guesses.Count == 0) return null;
            return "Help me interpret these tentative local object detections: " + string.Join(", ", guesses.ToArray()) + ". The labels and scores are model estimates and could be wrong.";
        }

        internal static Bitmap Read(string file, bool keepAlpha = false)
        {
            try
            {
                using (FileStream stream = File.Open(LocalFile(file), FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (stream.Length > FileMost) throw new FormatException("Choose a PNG or JPEG up to 20 MB.");
                    int a = stream.ReadByte(), b = stream.ReadByte(), c = stream.ReadByte(), d = stream.ReadByte();
                    if (!(a == 0x89 && b == 0x50 && c == 0x4e && d == 0x47) && !(a == 0xff && b == 0xd8 && c == 0xff))
                        throw new FormatException("Choose a PNG or JPEG image.");
                    stream.Position = 0;
                    using (Image original = Image.FromStream(stream, false, false))
                    {
                        if (original.RawFormat.Guid != ImageFormat.Png.Guid && original.RawFormat.Guid != ImageFormat.Jpeg.Guid)
                            throw new FormatException("Choose a PNG or JPEG image.");
                        if (original.Width < 2 || original.Height < 2 || original.Width > ImageMost || original.Height > ImageMost || (long)original.Width * original.Height > PixelsMost)
                            throw new FormatException("Choose an image from 2 pixels per side up to 8,000 pixels per side and 24 megapixels.");
                        return Sample(original, keepAlpha);
                    }
                }
            }
            catch (ArgumentException) { throw new FormatException("That PNG or JPEG could not be read."); }
            catch (ExternalException) { throw new FormatException("That PNG or JPEG could not be read."); }
            catch (OutOfMemoryException) { throw new FormatException("That PNG or JPEG could not be read."); }
        }

        internal static string LocalFile(string file, bool newFile = false)
        {
            string full = Path.GetFullPath(file), root = Path.GetPathRoot(full);
            if (root == null || root.Length != 3 || new DriveInfo(root).DriveType == DriveType.Network) throw new FormatException(newFile ? "Choose a folder on this PC." : "Choose an image stored on this PC.");
            string part = root;
            foreach (string name in full.Substring(root.Length).Split(Path.DirectorySeparatorChar))
            {
                part = Path.Combine(part, name);
                FileAttributes flags;
                try { flags = File.GetAttributes(part); }
                catch (FileNotFoundException) { if (newFile && part == full) break; throw; }
                if ((flags & FileAttributes.ReparsePoint) != 0) throw new FormatException(newFile ? "Choose a regular folder on this PC." : "Choose a local copy of that image.");
            }
            return full;
        }

        internal static Bitmap Sample(Image original, bool keepAlpha = false)
        {
            double factor = Math.Min(1, (double)Wide / Math.Max(original.Width, original.Height));
            Bitmap copy = new Bitmap(Math.Max(2, (int)Math.Round(original.Width * factor)), Math.Max(2, (int)Math.Round(original.Height * factor)), PixelFormat.Format32bppArgb);
            try
            {
                using (Graphics draw = Graphics.FromImage(copy))
                {
                    draw.Clear(keepAlpha ? Color.Transparent : Color.FromArgb(114, 114, 114));
                    if (keepAlpha) draw.CompositingMode = CompositingMode.SourceCopy;
                    draw.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    draw.PixelOffsetMode = PixelOffsetMode.Half;
                    draw.DrawImage(original, new Rectangle(0, 0, copy.Width, copy.Height), 0, 0, original.Width, original.Height, GraphicsUnit.Pixel);
                }
                return copy;
            }
            catch { copy.Dispose(); throw; }
        }

        internal static List<VisionBox> Words(Bitmap image)
        {
            List<ReadWord> words = Ocr.Words(image, 2, 2500);
            HashSet<ReadWord> chosen = new HashSet<ReadWord>(words.Where(word => !string.IsNullOrWhiteSpace(word.Text) && !word.Box.IsEmpty).OrderByDescending(word => word.Box.Width * word.Box.Height).Take(WordsMost));
            List<VisionBox> boxes = new List<VisionBox>();
            foreach (ReadWord word in words)
            {
                if (chosen.Contains(word)) boxes.Add(new VisionBox(word.Text.Trim(), 1, word.Box, true));
            }
            return boxes;
        }

        private static readonly object modelGate = new object();
        private static LearningModel cachedModel;
        private static LearningModelSession cachedSession;

        private static LearningModelSession GetSession(out LearningModel model)
        {
            lock (modelGate)
            {
                if (cachedModel != null && cachedSession != null)
                {
                    model = cachedModel;
                    return cachedSession;
                }
                using (Stream carried = typeof(PlacerEyes).Assembly.GetManifestResourceStream(Model))
                using (InMemoryRandomAccessStream memory = new InMemoryRandomAccessStream())
                {
                    if (carried == null) throw new FileNotFoundException("The object recognition model is missing.");
                    byte[] bytes = new byte[checked((int)carried.Length)];
                    int offset = 0;
                    while (offset < bytes.Length)
                    {
                        int read = carried.Read(bytes, offset, bytes.Length - offset);
                        if (read == 0) throw new EndOfStreamException();
                        offset += read;
                    }
                    memory.WriteAsync(bytes.AsBuffer()).AsTask().GetAwaiter().GetResult();
                    memory.Seek(0);
                    cachedModel = LearningModel.LoadFromStream(RandomAccessStreamReference.CreateFromStream(memory));
                    try { cachedSession = new LearningModelSession(cachedModel, new LearningModelDevice(LearningModelDeviceKind.DirectXHighPerformance)); }
                    catch (Exception) { cachedSession = new LearningModelSession(cachedModel, new LearningModelDevice(LearningModelDeviceKind.Cpu)); }
                    model = cachedModel;
                    return cachedSession;
                }
            }
        }

        internal static List<VisionBox> Objects(Bitmap image)
        {
            double fit = Math.Min((double)Square / image.Width, (double)Square / image.Height);
            int width = Math.Max(1, (int)Math.Round(image.Width * fit)), height = Math.Max(1, (int)Math.Round(image.Height * fit));
            int left = (Square - width) / 2, top = (Square - height) / 2;
            float[] data = Fill(image, width, height, left, top);
            List<float[]> boxes;
            LearningModel model;
            LearningModelSession session = GetSession(out model);
            lock (modelGate)
            using (TensorFloat input = TensorFloat.CreateFromArray(new long[] { 1, 3, Square, Square }, data))
            {
                LearningModelBinding binding = new LearningModelBinding(session);
                try
                {
                    binding.Bind(model.InputFeatures[0].Name, input);
                    using (TensorFloat output = (TensorFloat)session.Evaluate(binding, "block-placer-eyes").Outputs[model.OutputFeatures[0].Name])
                    {
                        if (output.Shape.Count != 3) throw new InvalidDataException("The object recognition model returned an unexpected result.");
                        boxes = Decode(output.GetAsVectorView().ToArray(), checked((int)output.Shape[1]), checked((int)output.Shape[2]));
                    }
                }
                finally { binding.Clear(); }
            }
            List<VisionBox> found = new List<VisionBox>();
            RectangleF visible = new RectangleF(0, 0, image.Width, image.Height);
            foreach (float[] box in boxes)
            {
                RectangleF at = RectangleF.Intersect(visible, RectangleF.FromLTRB((float)((box[0] - left) * image.Width / width), (float)((box[1] - top) * image.Height / height), (float)((box[2] - left) * image.Width / width), (float)((box[3] - top) * image.Height / height)));
                if (at.Width > 0 && at.Height > 0) found.Add(new VisionBox(Names[(int)box[5]], box[4], at, false));
            }
            return found;
        }

        private static float[] Fill(Bitmap image, int width, int height, int left, int top)
        {
            int stride = image.Width * 4, area = Square * Square;
            byte[] px = new byte[stride * image.Height];
            BitmapData pixels = image.LockBits(new Rectangle(0, 0, image.Width, image.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try { for (int y = 0; y < image.Height; y++) Marshal.Copy(IntPtr.Add(pixels.Scan0, y * pixels.Stride), px, y * stride, stride); }
            finally { image.UnlockBits(pixels); }
            float[] planes = new float[3 * area];
            for (int y = 0; y < Square; y++)
                for (int x = 0; x < Square; x++)
                {
                    int at = y * Square + x;
                    for (int channel = 0; channel < 3; channel++) planes[channel * area + at] = (114 - Mean[channel]) * Scale[channel];
                    if (x < left || x >= left + width || y < top || y >= top + height) continue;
                    double sx = Math.Min(image.Width - 1.001, Math.Max(0, (x - left + 0.5) * image.Width / width - 0.5));
                    double sy = Math.Min(image.Height - 1.001, Math.Max(0, (y - top + 0.5) * image.Height / height - 0.5));
                    int x0 = (int)sx, y0 = (int)sy, p = y0 * stride + x0 * 4;
                    float fx = (float)(sx - x0), fy = (float)(sy - y0);
                    for (int channel = 0; channel < 3; channel++)
                    {
                        int i = p + channel;
                        float upper = px[i] * (1 - fx) + px[i + 4] * fx;
                        float lower = px[i + stride] * (1 - fx) + px[i + stride + 4] * fx;
                        planes[channel * area + at] = (upper * (1 - fy) + lower * fy - Mean[channel]) * Scale[channel];
                    }
                }
            return planes;
        }

        internal static List<float[]> Decode(float[] values, int rows, int cols)
        {
            if (rows <= 0 || cols < Names.Length + 32 || (long)rows * cols != values.Length)
                throw new InvalidDataException("The object recognition model returned an unexpected result.");
            List<float[]> boxes = new List<float[]>();
            int row = 0;
            float[] side = new float[4];
            foreach (int stride in Strides)
            {
                int grid = (Square + stride - 1) / stride;
                for (int y = 0; y < grid; y++)
                    for (int x = 0; x < grid && row < rows; x++, row++)
                    {
                        int at = row * cols, label = 0;
                        float best = 0;
                        for (int c = 0; c < Names.Length; c++) if (values[at + c] > best) { best = values[at + c]; label = c; }
                        if (best < Cut) continue;
                        for (int k = 0; k < 4; k++)
                        {
                            int bins = at + Names.Length + k * 8;
                            float most = float.MinValue, sum = 0, mean = 0;
                            for (int i = 0; i < 8; i++) most = Math.Max(most, values[bins + i]);
                            for (int i = 0; i < 8; i++)
                            {
                                float weight = (float)Math.Exp(values[bins + i] - most);
                                sum += weight;
                                mean += weight * i;
                            }
                            side[k] = mean / sum * stride;
                        }
                        float cx = x * stride, cy = y * stride;
                        boxes.Add(new[] { cx - side[0], cy - side[1], cx + side[2], cy + side[3], best, label });
                    }
            }
            boxes.Sort(delegate(float[] a, float[] b) { return b[4].CompareTo(a[4]); });
            List<float[]> kept = new List<float[]>();
            foreach (float[] box in boxes)
            {
                if (kept.Exists(delegate(float[] old) { return Intersection(box, old) > Overlap; })) continue;
                kept.Add(box);
                if (kept.Count == ObjectsMost) break;
            }
            return kept;
        }

        private static float Intersection(float[] a, float[] b)
        {
            float wide = Math.Min(a[2], b[2]) - Math.Max(a[0], b[0]), high = Math.Min(a[3], b[3]) - Math.Max(a[1], b[1]);
            if (wide <= 0 || high <= 0) return 0;
            float both = wide * high, union = (a[2] - a[0]) * (a[3] - a[1]) + (b[2] - b[0]) * (b[3] - b[1]) - both;
            return both / union;
        }

        internal static string Notices()
        {
            string result = "";
            foreach (string key in new[] { "Capri.Eyes.Notice", "Capri.Eyes.License" })
                using (Stream data = typeof(PlacerEyes).Assembly.GetManifestResourceStream(key))
                    if (data != null) using (StreamReader reader = new StreamReader(data)) result += reader.ReadToEnd().Replace("\r\n", "\n").Replace("\n", "\r\n") + "\r\n\r\n";
            return result;
        }
    }
}
