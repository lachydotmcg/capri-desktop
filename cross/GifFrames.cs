using System;
using System.IO;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed class GifFrames : IDisposable
    {
        internal const long Budget = 48L * 1024 * 1024;
        private readonly Bitmap[] frames;
        private readonly int[] starts;
        internal readonly int Loop;
        internal readonly Size Shown;

        private GifFrames(Bitmap[] frames, int[] delays, Size shown)
        {
            this.frames = frames;
            starts = new int[delays.Length];
            int total = 0;
            for (int i = 0; i < delays.Length; i++)
            {
                starts[i] = total;
                total += delays[i];
            }
            Loop = Math.Max(1, total);
            Shown = shown;
        }

        internal int Count { get { return frames.Length; } }

        internal Bitmap Frame(int index) { return frames[Math.Max(0, Math.Min(frames.Length - 1, index))]; }

        internal int At(double seconds)
        {
            long into = (long)(Math.Max(0, seconds) * 1000) % Loop;
            int found = 0;
            for (int i = 1; i < starts.Length && starts[i] <= into; i++) found = i;
            return found;
        }

        internal static GifFrames Read(string path, Size room)
        {
            byte[] bytes;
            try { bytes = File.ReadAllBytes(path); }
            catch (Exception) { return null; }
            return GifShelf.Check(bytes, "") == null ? Read(bytes, room) : null;
        }

        internal static GifFrames Read(byte[] bytes, Size room)
        {
            Bitmap[] made = null;
            try
            {
                using (SKCodec codec = SKCodec.Create(new MemoryStream(bytes, false)))
                {
                    if (codec == null) return null;
                    SKCodecFrameInfo[] info = codec.FrameInfo;
                    int count = Math.Max(1, info.Length);
                    if (count > GifShelf.MostFrames) return null;
                    int width = codec.Info.Width, height = codec.Info.Height;
                    double fit = Math.Min(1, Math.Min(room.Width / width, room.Height / height));
                    Size shown = new Size(Math.Max(1, Math.Round(width * fit)), Math.Max(1, Math.Round(height * fit)));
                    double most = Math.Sqrt(Budget / 4.0 / count / (shown.Width * shown.Height));
                    int keptWide = (int)Math.Max(1, most >= 1 ? shown.Width : shown.Width * most), keptTall = (int)Math.Max(1, most >= 1 ? shown.Height : shown.Height * most);
                    int[] delays = new int[count];
                    made = new Bitmap[count];
                    SKImageInfo full = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
                    SKBitmap[] decoded = new SKBitmap[count];
                    try
                    {
                        for (int i = 0; i < count; i++)
                        {
                            decoded[i] = new SKBitmap(full);
                            int required = info.Length == 0 ? -1 : info[i].RequiredFrame;
                            if (required >= 0 && required < i && decoded[required] != null) decoded[required].CopyTo(decoded[i]);
                            else decoded[i].Erase(SKColors.Transparent);
                            SKCodecOptions options = new SKCodecOptions(i, required >= 0 && required < i ? required : -1);
                            codec.GetPixels(full, decoded[i].GetPixels(), options);
                            int delay = info.Length == 0 ? 100 : info[i].Duration;
                            delays[i] = delay <= 10 ? 100 : delay;
                            using (SKBitmap scaled = decoded[i].Resize(new SKImageInfo(keptWide, keptTall, SKColorType.Bgra8888, SKAlphaType.Premul), SKFilterQuality.High) ?? decoded[i].Copy())
                                made[i] = new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Premul, scaled.GetPixels(), new PixelSize(scaled.Width, scaled.Height), new Vector(96, 96), scaled.RowBytes);
                        }
                    }
                    finally
                    {
                        foreach (SKBitmap each in decoded) if (each != null) each.Dispose();
                    }
                    GifFrames read = new GifFrames(made, delays, shown);
                    made = null;
                    return read;
                }
            }
            catch (Exception) { return null; }
            finally
            {
                if (made != null) foreach (Bitmap frame in made) if (frame != null) frame.Dispose();
            }
        }

        public void Dispose()
        {
            foreach (Bitmap frame in frames) if (frame != null) frame.Dispose();
        }
    }
}
