using System;
using System.Collections.Generic;
using System.Drawing;
#if CROSS
using CapriDesktop.Gdi;
using Companion = CapriDesktop.Pet;
#else
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
#endif
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
#if !CROSS
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
#endif

namespace CapriDesktop
{
    internal static class Intros
    {
        internal const string Classic = "classic", Plug = "plug", Peek = "peek", Door = "door", Holocall = "holocall", FromMods = "mods";
        private static readonly string[,] Art = { { Plug, "Plug in" }, { Peek, "Peek" }, { "up-close", "Up close" }, { Holocall, "Holocall" } };
        internal static readonly string[] Built = { Classic, Plug, Peek, "up-close", Door, Holocall };
        internal static string Default { get { return Offered(Plug) ? Plug : Offered(Peek) ? Peek : Classic; } }

        // The drawn intros are her, so while a companion is worn only Classic and Door, which play its own strips, are offered.
#if CROSS
        internal static bool Offered(string id) { return !IsArt(id) || Pet.ArtHers && ArtIntro.Frames(id) > 0; }
#else
        internal static bool Offered(string id) { return !IsArt(id) || CompanionArt.Hers && ArtIntro.Frames(id) > 0; }
#endif

        internal static string AtStartup(string pick, bool doorDue) { return doorDue && pick != Plug && pick != Peek && pick != Holocall ? Door : pick; }

        internal static bool IsArt(string id)
        {
            for (int i = 0; i < Art.GetLength(0); i++) if (Art[i, 0] == id) return true;
            return false;
        }

        internal static bool Known(string id) { return id == Classic || id == Door || id == FromMods || IsArt(id); }

        internal static string NameOf(string id)
        {
            if (id == Classic) return "Classic";
            if (id == Door) return "Door";
            if (id == FromMods) return "From mods";
            for (int i = 0; i < Art.GetLength(0); i++) if (Art[i, 0] == id) return Art[i, 1];
            return id ?? "";
        }

        internal static string AboutOf(string id)
        {
            if (id == Classic) return "Her own glitch in";
            if (id == Door) return "YunoTheAlien \u00b7 " + DoorIntro.Length.ToString("0.0") + " s";
            if (id == Holocall) return "Call opening \u00b7 " + (ArtIntro.Frames(id) / ArtIntro.Fps(id)).ToString("0.0") + " s";
            if (IsArt(id)) return (id == Peek || id == Plug ? "Qewiw" : "Hand-drawn") + " \u00b7 " + (ArtIntro.Frames(id) / ArtIntro.Fps(id)).ToString("0.0") + " s";
            return "";
        }
    }

    internal sealed class ArtIntro : ICapriIntro, IDisposable
    {
        internal const int ArtWide = 1920, ArtHigh = 1080;
        private const int MinLead = 3;
        // Startup is when her PC is busiest, so a few more frames decode at once on machines with the threads for it.
        private static readonly int Workers = Math.Max(2, Math.Min(4, Environment.ProcessorCount / 3));
        private const long BufferedPixels = 12L * 1024 * 1024;
        private static readonly Dictionary<string, int> counted = new Dictionary<string, int>();
        private readonly string id;
        private readonly int count;
        private readonly double fps;
        private readonly object gate = new object();
        private readonly Dictionary<int, ArtFrame> ready = new Dictionary<int, ArtFrame>();
        private readonly List<int> making = new List<int>(), failed = new List<int>();
        private const double ChipAt = 1.0, ArmAt = 2.32;
        private const int PlugLeft = 356, PlugTop = 329, PlugRight = 1480, PlugBottom = 906;
        private Rectangle spot, cut;
        private bool keepAll, ended, released;
        private ArtFrame shown;
        private int shownAt = -1, wanted, round, lead, hold = -1, resume = -1, timed;
        private double decodeMs;

        private ArtIntro(string name, int frames)
        {
            id = name;
            count = frames;
            fps = Fps(id);
        }

#if CROSS
        internal static double Fps(string id) { return id == Intros.Holocall ? 30 : id == Intros.Plug ? 60 : id == Intros.Peek ? 30 : 12; }
#else
        internal static double Fps(string id) { return id == Intros.Holocall ? HoloArt.Fps : id == Intros.Plug ? 60 : id == Intros.Peek ? 30 : 12; }
#endif

        internal static bool Waits(string id) { return id == Intros.Plug; }

        internal static int KeyEvery(string id) { return Math.Max(1, (int)Math.Round(Fps(id) / 30)); }

        internal static Rectangle Box(string id) { return id == Intros.Plug ? Rectangle.FromLTRB(PlugLeft, PlugTop, PlugRight, PlugBottom) : new Rectangle(0, 0, ArtWide, ArtHigh); }

        internal static Rectangle Cut(string id, Rectangle screen)
        {
            Rectangle fit = Fit(screen), box = Box(id);
            double across = fit.Width / (double)ArtWide, down = fit.Height / (double)ArtHigh;
            int left = Math.Max(0, (int)Math.Floor(box.Left * across)), top = Math.Max(0, (int)Math.Floor(box.Top * down));
            int right = Math.Min(fit.Width, (int)Math.Ceiling(box.Right * across)), bottom = Math.Min(fit.Height, (int)Math.Ceiling(box.Bottom * down));
            return new Rectangle(fit.X + left, fit.Y + top, Math.Max(1, right - left), Math.Max(1, bottom - top));
        }

        internal static ArtIntro Make(string id)
        {
            if (!Intros.IsArt(id) || !Intros.Offered(id)) return null;
            int frames = Frames(id);
            return frames == 0 ? null : new ArtIntro(id, frames);
        }

        internal static int Frames(string id)
        {
            lock (counted)
            {
                int frames;
                if (counted.TryGetValue(id, out frames)) return frames;
                frames = id == Intros.Holocall ? HoloOpening.Count : 0;
                if (id != Intros.Holocall)
                    while (Companion.HasArt(Resource(id, frames))) frames++;
                counted[id] = frames;
                return frames;
            }
        }

        internal static string Resource(string id, int frame) { return "Capri.Intro." + id + "." + (frame + 1).ToString("00") + ".png"; }

        internal string Id { get { return id; } }
        internal int Count { get { return count; } }
        internal int Shown { get { return shownAt; } }
        internal int Chip { get { return hold; } }
        internal double DecodeMs { get { lock (gate) return decodeMs; } }
        internal int Arm { get { return resume; } }
        internal bool Holding { get { return hold >= 0 && !released; } }
        internal bool ClickReady { get { return Holding && shownAt == hold; } }
        internal bool PreviewReady { get { lock (gate) return keepAll ? ready.Count == count : shown != null || ready.Count > 0; } }
        public double Seconds { get { return count / fps; } }

        internal static Rectangle Fit(Rectangle screen) { return Fit(screen, new Size(ArtWide, ArtHigh)); }

        internal static Rectangle Fit(Rectangle screen, Size source)
        {
            double scale = Math.Min(screen.Width / (double)source.Width, screen.Height / (double)source.Height);
            int wide = Math.Max(1, (int)Math.Round(source.Width * scale)), high = Math.Max(1, (int)Math.Round(source.Height * scale));
            return new Rectangle(screen.X + (screen.Width - wide) / 2, screen.Bottom - high, wide, high);
        }

        internal void WaitForClick()
        {
            if (!Waits(id)) return;
            lock (gate)
            {
                hold = FrameAt(ChipAt);
                resume = Math.Max(hold + 1, FrameAt(ArmAt));
                released = false;
                Queue();
            }
        }

        internal double Release(double at)
        {
            lock (gate)
            {
                if (!ClickReady) return at;
                released = true;
                Request(resume);
            }
            return Math.Max(at, resume / fps);
        }

        public void Begin(Bitmap desktop, Rectangle screen, Rectangle her)
        {
            Place(screen);
            Ahead(0);
            if (keepAll) return;
            System.Diagnostics.Stopwatch waited = System.Diagnostics.Stopwatch.StartNew();
            lock (gate)
                while (!ready.ContainsKey(0) && making.Contains(0) && waited.ElapsedMilliseconds < 3000)
                    Monitor.Wait(gate, 50);
            Show(0);
        }

        public void Draw(Graphics graphics, Rectangle screen, Rectangle her, double at)
        {
            Place(screen);
            int frame = FrameAt(at);
            Ahead(frame);
            Show(frame);
            if (shown == null) return;
            Bitmap picture = shown.Picture;
            GraphicsState state = graphics.Save();
            graphics.CompositingMode = CompositingMode.SourceOver;
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.DrawImage(picture, new Rectangle(cut.X, cut.Y, picture.Width, picture.Height), 0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel);
            graphics.Restore(state);
        }

        internal bool Changes(double at)
        {
            int frame = FrameAt(at);
            lock (gate)
            {
                Request(frame);
                int best = Best(frame);
                return best >= 0 && best != shownAt;
            }
        }

        private int FrameAt(double at) { return Math.Max(0, Math.Min(count - 1, (int)(at * fps))); }

        // How far the clip may have got by now without passing a frame that hasn't been on screen yet. When decoding falls
        // behind, the clip waits on the next frame rather than skipping it, so every drawing is seen and the end isn't lost.
        internal double Paced(double at)
        {
            int next;
            bool waiting, jumped;
            lock (gate)
            {
                next = shownAt + 1;
                waiting = hold >= 0 && !released;
                jumped = hold >= 0 && released && next < resume;
            }
            if (waiting) at = Math.Min(at, (hold + 1) / fps - 0.0001);
            if (jumped) next = resume;
            int every = KeyEvery(id);
            if (every > 1 && next % every != 0 && next + 1 < count && (!waiting || next + 1 <= hold)) next++;
            if (next >= count) return at;
            return Math.Min(at, (next + 1) / fps - 0.0001);
        }

        // Done once its last frame has had its full time on screen.
        internal bool Finished(double at) { return Shown == count - 1 && at >= Seconds; }

        private void Place(Rectangle screen)
        {
            Rectangle fit = Fit(screen), part = Cut(id, screen);
            lock (gate)
            {
                if (fit.Size != spot.Size || part.Size != cut.Size) Drop();
                spot = fit;
                cut = part;
                long pixels = (long)part.Width * part.Height;
                keepAll = pixels <= 960L * 540 && pixels * count <= BufferedPixels;
                // A faster clip needs more frames queued for the same amount of time.
                lead = Math.Min((int)Math.Ceiling(fps / 4), Math.Max(MinLead, (int)(BufferedPixels / pixels)));
            }
        }

        private int Best(int frame)
        {
            int best = -1;
            foreach (int made in ready.Keys) if (made <= frame && made > best && (keepAll || made > shownAt)) best = made;
            return best;
        }

        private void Show(int frame)
        {
            lock (gate)
            {
                int best = Best(frame);
                if (best < 0 || best == shownAt) return;
                ArtFrame next = ready[best];
                if (!keepAll)
                {
                    List<int> passed = new List<int>();
                    foreach (int made in ready.Keys) if (made <= best) passed.Add(made);
                    foreach (int made in passed)
                    {
                        if (made != best) Retire(ready[made]);
                        ready.Remove(made);
                    }
                    Retire(shown);
                }
                shown = next;
                shownAt = best;
            }
        }

        private void Ahead(int frame)
        {
            lock (gate) Request(frame);
        }

        private void Request(int frame)
        {
            if (!keepAll && frame < wanted) Drop();
            wanted = frame;
            Queue();
        }

        private void Queue()
        {
            if (ended || spot.Width <= 0 || (keepAll && ready.Count == count)) return;
            int from = keepAll ? 0 : Math.Max(wanted, shownAt + 1), to = keepAll ? count : Math.Min(count, wanted + 1 + lead);
            if (hold >= 0 && !released && !keepAll) to = Math.Min(to, hold + 1);
            int every = KeyEvery(id);
            Fetch(from, to, every);
            if (hold >= 0 && !released && !keepAll) Fetch(resume, Math.Min(count, resume + 1 + lead), every);
        }

        // A fully buffered preview must eventually hold every drawing. If the
        // final key frame was slow, there may be no more timings to lift the
        // streaming speed limit. Only apply that limit to streaming playback.
        internal static bool FillBetweenFrames(bool fullyBuffered, int samples, double averageMs, double rate)
        {
            return fullyBuffered || (samples >= 3 && averageMs * rate <= Workers * 600);
        }

        private void Fetch(int from, int to, int every)
        {
            for (int next = from; next < to && making.Count < Workers; next++) if (next % every == 0 || next + 1 == count) Fetch(next);
            if (every > 1 && FillBetweenFrames(keepAll, timed, decodeMs, fps))
                for (int next = from; next < to && making.Count < Workers; next++)
                    if (next % every != 0 && next + 1 != count) Fetch(next);
        }

        private void Fetch(int next)
        {
            if (ready.ContainsKey(next) || making.Contains(next) || failed.Contains(next)) return;
            making.Add(next);
            int frame = next, made = round;
            Size size = spot.Size;
            Rectangle part = new Rectangle(cut.X - spot.X, cut.Y - spot.Y, cut.Width, cut.Height);
            ThreadPool.QueueUserWorkItem(delegate { Make(frame, size, part, made); });
        }

        private void Make(int frame, Size size, Rectangle part, int made)
        {
            ArtFrame art = null, toss = null;
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            try { art = ArtFrame.Load(id, frame, size, part); }
            catch (Exception error) { Brain.Log("art intro", -1, error.ToString()); }
            double ms = took.Elapsed.TotalMilliseconds;
            lock (gate)
            {
                decodeMs = timed == 0 ? ms : decodeMs * 0.8 + ms * 0.2;
                timed++;
                making.Remove(frame);
                bool current = !ended && made == round;
                if (art == null) { if (current) failed.Add(frame); }
                else if (!current || ready.ContainsKey(frame) || !keepAll && frame <= shownAt) toss = art;
                else ready[frame] = art;
                Queue();
                Monitor.PulseAll(gate);
            }
            if (toss != null) toss.Dispose();
        }

        private static void Retire(ArtFrame frame)
        {
            if (frame != null) ThreadPool.QueueUserWorkItem(delegate { frame.Dispose(); });
        }

        internal static Bitmap Render(string id, int frame, Size size)
        {
            Rectangle part = Cut(id, new Rectangle(Point.Empty, size));
            using (ArtFrame made = ArtFrame.Load(id, frame, size, part))
            {
                if (made == null) return null;
                Bitmap copy = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                using (Graphics paper = Graphics.FromImage(copy))
                {
                    paper.Clear(Color.Transparent);
                    paper.CompositingMode = CompositingMode.SourceCopy;
                    paper.DrawImage(made.Picture, part, 0, 0, part.Width, part.Height, GraphicsUnit.Pixel);
                }
                return copy;
            }
        }

        private void Drop()
        {
            lock (gate)
            {
                round++;
                foreach (ArtFrame one in ready.Values) if (one != shown) Retire(one);
                ready.Clear();
                failed.Clear();
                Retire(shown);
                shown = null;
                shownAt = -1;
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                ended = true;
                Drop();
            }
        }
    }

    internal static class HoloOpening
    {
        private const string Resource = "Capri.Holo.intro-30.zip";
        private static readonly Lazy<ZipArchive> Archive = new Lazy<ZipArchive>(Load);

        private static ZipArchive Load()
        {
            Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource);
            if (resource == null) return null;
            try { return new ZipArchive(resource, ZipArchiveMode.Read); }
            catch (InvalidDataException error)
            {
                resource.Dispose();
                Brain.Log("holocall startup art", -1, error.ToString());
                return null;
            }
        }

        internal static int Count
        {
            get
            {
                ZipArchive archive = Archive.Value;
                if (archive == null) return 0;
                lock (archive) return archive.Entries.Count;
            }
        }

        internal static Stream OpenFrame(int frame)
        {
            ZipArchive archive = Archive.Value;
            if (archive == null) return null;
            lock (archive)
            {
                ZipArchiveEntry entry = archive.GetEntry(frame.ToString("D3", CultureInfo.InvariantCulture) + ".jpg");
                if (entry == null) return null;
                using (Stream jpeg = entry.Open())
                {
                    MemoryStream copy = new MemoryStream((int)entry.Length);
                    jpeg.CopyTo(copy);
                    copy.Position = 0;
                    return copy;
                }
            }
        }
    }

    internal sealed partial class ArtFrame : IDisposable
    {
#if !CROSS
        private SoftwareBitmap pixels;
        private BitmapBuffer buffer;
        private Windows.Foundation.IMemoryBufferReference reference;

        internal Bitmap Picture { get; private set; }

        internal static unsafe ArtFrame Load(string id, int frame, Size size, Rectangle part)
        {
            if (size.Width <= 0 || size.Height <= 0) return null;
            part = Rectangle.Intersect(part, new Rectangle(Point.Empty, size));
            if (part.Width <= 0 || part.Height <= 0) return null;
            using (Stream resource = id == Intros.Holocall ? HoloOpening.OpenFrame(frame) : Assembly.GetExecutingAssembly().GetManifestResourceStream(ArtIntro.Resource(id, frame)))
            {
                if (resource == null) return null;
                ArtFrame made = new ArtFrame();
                try
                {
                    using (IRandomAccessStream stream = resource.AsRandomAccessStream())
                    {
                        BitmapDecoder decoder = BitmapDecoder.CreateAsync(stream).AsTask().GetAwaiter().GetResult();
                        Rectangle drawn = new Rectangle(Point.Empty, size);
                        if (decoder.PixelWidth != ArtIntro.ArtWide || decoder.PixelHeight != ArtIntro.ArtHigh)
                        {
                            drawn = ArtIntro.Cut(id, new Rectangle(Point.Empty, size));
                            part = Rectangle.Intersect(part, drawn);
                            if (part.Width <= 0 || part.Height <= 0) throw new InvalidDataException(id + " frame " + frame + " has nothing in " + part + ".");
                        }
                        BitmapTransform shape = new BitmapTransform { ScaledWidth = (uint)drawn.Width, ScaledHeight = (uint)drawn.Height, InterpolationMode = drawn.Width < decoder.PixelWidth ? BitmapInterpolationMode.Fant : BitmapInterpolationMode.Linear };
                        if (part.Size != drawn.Size) shape.Bounds = new BitmapBounds { X = (uint)(part.X - drawn.X), Y = (uint)(part.Y - drawn.Y), Width = (uint)part.Width, Height = (uint)part.Height };
                        made.pixels = decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, shape, ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage).AsTask().GetAwaiter().GetResult();
                    }
                    bool keyed = id == Intros.Holocall;
                    made.buffer = made.pixels.LockBuffer(keyed ? BitmapBufferAccessMode.ReadWrite : BitmapBufferAccessMode.Read);
                    made.reference = made.buffer.CreateReference();
                    BitmapPlaneDescription plane = made.buffer.GetPlaneDescription(0);
                    byte* data;
                    uint capacity;
                    ((IMemoryBufferByteAccess)made.reference).GetBuffer(out data, out capacity);
                    if (data == null || plane.Width != part.Width || plane.Height != part.Height || plane.Stride < part.Width * 4 || plane.StartIndex + (long)plane.Stride * part.Height > capacity)
                        throw new InvalidDataException(id + " frame " + frame + " didn't decode to " + part.Width + " x " + part.Height + ".");
                    if (keyed) ClearBlack(data + plane.StartIndex, part.Width, part.Height, plane.Stride);
                    made.Picture = new Bitmap(part.Width, part.Height, plane.Stride, PixelFormat.Format32bppPArgb, new IntPtr(data + plane.StartIndex));
                    return made;
                }
                catch
                {
                    made.Dispose();
                    throw;
                }
            }
        }

#endif
        internal const int BlackFloor = 10, BlackKnee = 48;

        // Her call opening is drawn on solid black (its frames are JPEGs), which is right inside her Holocall window but
        // would put a black sheet over the desktop at startup. Flood-fill from all four outer edges through dark pixels
        // (<= BlackKnee) so only the exterior background goes see-through, with a 1-2 px soft alpha ramp along the flood
        // boundary to avoid halos while keeping every interior black pixel inside her silhouette opaque.
        internal static unsafe void ClearBlack(byte* rows, int wide, int high, int stride)
        {
            if (wide <= 0 || high <= 0) return;
            int total = wide * high;
            byte[] state = new byte[total];
            int cap = Math.Max(64, Math.Min(total, (wide + high) * 8));
            int[] queue = new int[cap];
            int head = 0, count = 0;

            for (int x = 0; x < wide; x++)
            {
                byte* top = rows + x * 4;
                if (Math.Max(top[0], Math.Max(top[1], top[2])) <= BlackKnee && state[x] == 0)
                {
                    state[x] = 1;
                    PushRing(ref queue, ref head, ref count, ref cap, total, x);
                }
                int bidx = (high - 1) * wide + x;
                byte* bot = rows + (long)(high - 1) * stride + x * 4;
                if (Math.Max(bot[0], Math.Max(bot[1], bot[2])) <= BlackKnee && state[bidx] == 0)
                {
                    state[bidx] = 1;
                    PushRing(ref queue, ref head, ref count, ref cap, total, bidx);
                }
            }
            for (int y = 1; y < high - 1; y++)
            {
                int lidx = y * wide;
                byte* left = rows + (long)y * stride;
                if (Math.Max(left[0], Math.Max(left[1], left[2])) <= BlackKnee && state[lidx] == 0)
                {
                    state[lidx] = 1;
                    PushRing(ref queue, ref head, ref count, ref cap, total, lidx);
                }
                int ridx = lidx + wide - 1;
                byte* right = left + (wide - 1) * 4;
                if (Math.Max(right[0], Math.Max(right[1], right[2])) <= BlackKnee && state[ridx] == 0)
                {
                    state[ridx] = 1;
                    PushRing(ref queue, ref head, ref count, ref cap, total, ridx);
                }
            }

            while (count > 0)
            {
                int idx = queue[head++];
                if (head == cap) head = 0;
                count--;
                int y = idx / wide, x = idx - y * wide;
                byte* row = rows + (long)y * stride;
                if (x > 0 && state[idx - 1] == 0)
                {
                    byte* p = row + (x - 1) * 4;
                    if (Math.Max(p[0], Math.Max(p[1], p[2])) <= BlackKnee)
                    {
                        state[idx - 1] = 1;
                        PushRing(ref queue, ref head, ref count, ref cap, total, idx - 1);
                    }
                }
                if (x + 1 < wide && state[idx + 1] == 0)
                {
                    byte* p = row + (x + 1) * 4;
                    if (Math.Max(p[0], Math.Max(p[1], p[2])) <= BlackKnee)
                    {
                        state[idx + 1] = 1;
                        PushRing(ref queue, ref head, ref count, ref cap, total, idx + 1);
                    }
                }
                if (y > 0 && state[idx - wide] == 0)
                {
                    byte* p = row - stride + x * 4;
                    if (Math.Max(p[0], Math.Max(p[1], p[2])) <= BlackKnee)
                    {
                        state[idx - wide] = 1;
                        PushRing(ref queue, ref head, ref count, ref cap, total, idx - wide);
                    }
                }
                if (y + 1 < high && state[idx + wide] == 0)
                {
                    byte* p = row + stride + x * 4;
                    if (Math.Max(p[0], Math.Max(p[1], p[2])) <= BlackKnee)
                    {
                        state[idx + wide] = 1;
                        PushRing(ref queue, ref head, ref count, ref cap, total, idx + wide);
                    }
                }
            }

            // 1 px (state 2) and 2 px (state 3) exterior flood boundary rings for a soft alpha ramp.
            for (int y = 0; y < high; y++)
            {
                int baseIdx = y * wide;
                for (int x = 0; x < wide; x++)
                {
                    int idx = baseIdx + x;
                    if (state[idx] != 1) continue;
                    if ((x > 0 && state[idx - 1] == 0) || (x + 1 < wide && state[idx + 1] == 0)
                        || (y > 0 && state[idx - wide] == 0) || (y + 1 < high && state[idx + wide] == 0))
                        state[idx] = 2;
                }
            }
            for (int y = 0; y < high; y++)
            {
                int baseIdx = y * wide;
                for (int x = 0; x < wide; x++)
                {
                    int idx = baseIdx + x;
                    if (state[idx] != 1) continue;
                    if ((x > 0 && state[idx - 1] == 2) || (x + 1 < wide && state[idx + 1] == 2)
                        || (y > 0 && state[idx - wide] == 2) || (y + 1 < high && state[idx + wide] == 2))
                        state[idx] = 3;
                }
            }

            for (int y = 0; y < high; y++)
            {
                byte* pixel = rows + (long)y * stride;
                int baseIdx = y * wide;
                for (int x = 0; x < wide; x++, pixel += 4)
                {
                    byte s = state[baseIdx + x];
                    if (s == 0) { pixel[3] = 255; continue; }
                    if (s == 1) { pixel[0] = 0; pixel[1] = 0; pixel[2] = 0; pixel[3] = 0; continue; }
                    int most = Math.Max(pixel[0], Math.Max(pixel[1], pixel[2]));
                    if (most <= BlackFloor) { pixel[0] = 0; pixel[1] = 0; pixel[2] = 0; pixel[3] = 0; continue; }
                    int maxAlpha = s == 2 ? 255 : 128;
                    int alpha = (most - BlackFloor) * maxAlpha / (BlackKnee - BlackFloor);
                    // The colour kept is the pixel's own hue at full strength, scaled back down by its new alpha.
                    pixel[0] = (byte)(pixel[0] * alpha / most);
                    pixel[1] = (byte)(pixel[1] * alpha / most);
                    pixel[2] = (byte)(pixel[2] * alpha / most);
                    pixel[3] = (byte)alpha;
                }
            }
        }

        private static void PushRing(ref int[] queue, ref int head, ref int count, ref int cap, int total, int value)
        {
            if (count == cap)
            {
                int nextCap = Math.Min(total, cap * 2);
                int[] grown = new int[nextCap];
                int first = cap - head;
                Array.Copy(queue, head, grown, 0, first);
                if (head > 0) Array.Copy(queue, 0, grown, first, head);
                queue = grown;
                head = 0;
                cap = nextCap;
            }
            int tail = head + count;
            if (tail >= cap) tail -= cap;
            queue[tail] = value;
            count++;
        }

        internal static unsafe void SmokeClearBlack(List<string> checks)
        {
            const int w = 24, h = 24, stride = w * 4;
            byte[] buf = new byte[h * stride];
            for (int i = 3; i < buf.Length; i += 4) buf[i] = 255;
            for (int y = 6; y <= 17; y++)
                for (int x = 6; x <= 17; x++)
                    if (x < 8 || x > 15 || y < 8 || y > 15)
                    {
                        int p = y * stride + x * 4;
                        buf[p] = 120; buf[p + 1] = 60; buf[p + 2] = 255; buf[p + 3] = 255;
                    }
            int fringe = 12 * stride + 5 * 4;
            buf[fringe] = 14; buf[fringe + 1] = 8; buf[fringe + 2] = 30; buf[fringe + 3] = 255;
            fixed (byte* ptr = buf) ClearBlack(ptr, w, h, stride);
            byte borderA = buf[3], outerA = buf[12 * stride + 2 * 4 + 3];
            byte outlineA = buf[12 * stride + 6 * 4 + 3], interiorA = buf[12 * stride + 12 * 4 + 3];
            byte fringeA = buf[fringe + 3];
            if (borderA != 0 || outerA != 0)
                throw new Exception("ClearBlack left exterior black border opaque: " + borderA + ", " + outerA + ".");
            if (outlineA != 255)
                throw new Exception("ClearBlack made the colored outline see-through: " + outlineA + ".");
            if (interiorA != 255)
                throw new Exception("ClearBlack turned an interior black pixel transparent: alpha " + interiorA + ".");
            if (fringeA == 0 || fringeA == 255)
                throw new Exception("ClearBlack did not apply a soft alpha ramp to the flood boundary pixel: alpha " + fringeA + ".");
            checks.Add("PASS Holocall ClearBlack flood-fill keys out exterior black with soft boundary ramp while keeping interior black opaque");
        }

#if !CROSS
        public void Dispose()
        {
            if (Picture != null) Picture.Dispose();
            Picture = null;
            if (reference != null) reference.Dispose();
            reference = null;
            if (buffer != null) buffer.Dispose();
            buffer = null;
            if (pixels != null) pixels.Dispose();
            pixels = null;
        }
#endif
    }

#if !CROSS
    [ComImport, Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal unsafe interface IMemoryBufferByteAccess
    {
        void GetBuffer(out byte* buffer, out uint capacity);
    }

    internal sealed class ArrivalIntro : ICapriIntro
    {
        private readonly Clip arrive, idle;

        internal ArrivalIntro(Clip arriving, Clip standing)
        {
            arrive = arriving;
            idle = standing;
        }

        public double Seconds { get { return arrive.Count / arrive.Fps + 1.6; } }

        public void Begin(Bitmap desktop, Rectangle screen, Rectangle her) { }

        public void Draw(Graphics graphics, Rectangle screen, Rectangle her, double at)
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            float size = Math.Max(4f, (her.Height - 6) / idle.Height);
            float midX = her.X + her.Width / 2f - idle.ShiftX * size, midY = her.Y + her.Height / 2f;
            int cell = (int)(Math.Max(0, at) * arrive.Fps);
            int step = (int)(Math.Max(0, at) * idle.Fps) % Math.Max(1, idle.Count);
            if (cell < arrive.Count && !Companion.StandsIn(arrive, idle))
            {
                DoorIntro.Frame(graphics, arrive, cell, size, midX, midY, 1);
                return;
            }
            if (cell < arrive.Count) DoorIntro.Under(graphics, idle, step, size, midX, midY, Companion.UnderLevel(arrive, cell), 5 * 16 + cell);
            DoorIntro.Frame(graphics, idle, step, size, midX, midY, 1);
        }
    }
#endif
}
