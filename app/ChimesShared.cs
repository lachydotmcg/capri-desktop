using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace CapriDesktop
{
    internal enum Chime { Sent, Heard, Listening }

    internal sealed class EchoGate
    {
        internal const int Late = 500;
        internal const double Fall = 0.7;
        private int heard = -1, over;
        private double ceiling;
        private long last;
        private bool voiced;

        internal bool Voice(double level, double wake)
        {
            int which, body;
            long since;
            if (!ChimesShared.Mask(out which, out since, out body)) return true;
            if (which != heard) { heard = which; ceiling = 0; over = 0; voiced = false; last = since; }
            if (voiced) return true;
            double fall = Math.Pow(Fall, Math.Max(0, since - last) / 100.0);
            last = since;
            if (since < body + Late) { ceiling = Math.Max(ceiling, level); over = 0; return false; }
            ceiling *= fall;
            if (level < wake || level <= ceiling) { over = 0; return false; }
            if (++over < 2) return false;
            voiced = true;
            return true;
        }
    }

    internal static class ChimesShared
    {
        internal const int Rate = 48000;
        internal static readonly string[] Sets = { "glass", "pulse", "air", "shard", "burst", "crush" };
        internal static readonly string[] Titles = { "Glass", "Pulse", "Air", "Shard", "Burst", "Crush" };
        internal static readonly string[] Names = { "sent", "heard", "listening" };
        internal const int Glass = 0, Pulse = 1, Air = 2, Shard = 3, Burst = 4, Crush = 5;
        internal static readonly int[] Picked = { Glass, Shard, Burst, Crush, Pulse, Air };
        internal const int DefaultSet = Glass;
        internal const int DefaultVolume = 40;
        internal const int Gap = 300;
        internal const int Again = 700;
        internal const int Echo = 700;
        internal const int After = 300;

        internal static volatile bool On = true;
        internal static volatile int Volume = DefaultVolume;
        internal static volatile int Set = DefaultSet;
        internal static Func<double> Left;
        internal static Func<long> Clock = delegate { return Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency; };
        internal static readonly object Gate = new object();
        private static readonly bool[] wanted = { true, true, true };
        private static readonly long[] lastOf = { long.MinValue / 4, long.MinValue / 4, long.MinValue / 4 };
        private static long last = long.MinValue / 4;
        private static long maskUntil = long.MinValue / 4;
        private static long maskFrom = long.MinValue / 4;
        private static int masks, maskBody;
        private static readonly int[] bodies = new int[Sets.Length * 3];
        private static readonly float[][] made = new float[Sets.Length * 3][];
        internal static int Played;
        internal static long Warmed = -1;

        private const double D5 = 587.33, Fs5 = 739.99, A5 = 880.0, B5 = 987.77, D6 = 1174.66;
        private const double A3 = 220.0, D4 = 293.66, Fs4 = 369.99, A4 = 440.0;

        internal static bool Wanted(Chime chime) { lock (Gate) return wanted[(int)chime]; }

        internal static void Want(Chime chime, bool on) { lock (Gate) wanted[(int)chime] = on; }

        internal static bool Masking { get { lock (Gate) return Clock() < maskUntil; } }

        internal static bool Holding { get { lock (Gate) return Clock() < maskUntil + After; } }

        internal static bool Mask(out int which, out long since, out int body)
        {
            lock (Gate)
            {
                long now = Clock();
                which = masks;
                since = now - maskFrom;
                body = maskBody;
                return now < maskUntil;
            }
        }

        internal static short[] Begin(Chime chime, bool preview, Action<long, short[]> onReady = null)
        {
            int volume = Volume, set = Set;
            if (!On || volume <= 0 || !Wanted(chime) && !preview) return null;
            lock (Gate)
            {
                long now = Clock();
                if (now - last < Gap || now - lastOf[(int)chime] < Again && !preview) return null;
                Func<double> left = Left;
                if (left != null && left() > 0) return null;
                short[] sound = Render(set, chime, volume);
                last = lastOf[(int)chime] = now;
                maskUntil = now + sound.Length * 1000L / Rate + Echo;
                maskFrom = now;
                maskBody = Body(set, chime);
                masks++;
                Played++;
                if (onReady != null) onReady(now, sound);
                return sound;
            }
        }

        internal static void ClearMask(bool rollbackPlayed = false)
        {
            lock (Gate)
            {
                maskUntil = 0;
                if (rollbackPlayed && Played > 0) Played--;
            }
        }

        internal static void Reset(Action onReset = null)
        {
            lock (Gate)
            {
                last = maskUntil = maskFrom = long.MinValue / 4;
                for (int i = 0; i < lastOf.Length; i++) lastOf[i] = long.MinValue / 4;
                Played = 0;
                if (onReset != null) onReset();
            }
        }

        internal static void Warm()
        {
            Stopwatch took = Stopwatch.StartNew();
            for (int set = 0; set < Sets.Length; set++)
                for (int chime = 0; chime < 3; chime++) Body(set, (Chime)chime);
            Warmed = took.ElapsedMilliseconds;
        }

        internal static double Gain(int volume) { return Math.Pow(Math.Max(0, Math.Min(100, volume)) / 100.0, 1.5); }

        internal static short[] Render(int set, Chime chime, int volume)
        {
            float[] shape = Made(set, chime);
            double gain = Gain(volume);
            short[] samples = new short[shape.Length];
            for (int i = 0; i < shape.Length; i++) samples[i] = (short)Math.Round(Math.Max(-1, Math.Min(1, shape[i] * gain)) * 32767);
            return samples;
        }

        internal static int Body(int set, Chime chime)
        {
            set = Math.Max(0, Math.Min(Sets.Length - 1, set));
            int at = set * 3 + (int)chime;
            if (bodies[at] > 0) return bodies[at];
            float[] shape = Made(set, chime);
            int frame = Rate / 100, lastFrame = 0;
            double most = 0;
            double[] loud = new double[shape.Length / frame];
            for (int f = 0; f < loud.Length; f++)
            {
                double sum = 0;
                for (int i = f * frame; i < (f + 1) * frame; i++) sum += shape[i] * shape[i];
                loud[f] = Math.Sqrt(sum / frame);
                most = Math.Max(most, loud[f]);
            }
            for (int f = 0; f < loud.Length; f++) if (loud[f] >= most * 0.5) lastFrame = f;
            bodies[at] = (lastFrame + 1) * 10;
            return bodies[at];
        }

        internal static float[] Made(int set, Chime chime)
        {
            set = Math.Max(0, Math.Min(Sets.Length - 1, set));
            int at = set * 3 + (int)chime;
            float[] shape = made[at];
            if (shape != null) return shape;
            shape = set == Pulse ? MakePulse(chime) : set == Air ? MakeAir(chime) : set == Shard ? MakeShard(chime) : set == Burst ? MakeBurst(chime) : set == Crush ? MakeCrush(chime) : MakeGlass(chime);
            made[at] = shape;
            return shape;
        }

        private static float[] MakeGlass(Chime chime)
        {
            double[] buffer = new double[Samples(0.34)];
            if (chime == Chime.Sent)
            {
                Strike(buffer, 0, A5, 0.8, 0.07);
                Strike(buffer, 0.045, D6, 1.0, 0.085);
            }
            else if (chime == Chime.Heard)
            {
                Strike(buffer, 0, D6, 0.75, 0.06);
                Strike(buffer, 0.062, A5, 1.0, 0.1);
            }
            else
            {
                Strike(buffer, 0, Fs5, 0.6, 0.06);
                Strike(buffer, 0.04, A5, 0.75, 0.065);
                Strike(buffer, 0.08, D6, 1.0, 0.09);
            }
            return Finish(buffer, 0.42, 6000);
        }

        private static void Strike(double[] buffer, double at, double pitch, double loud, double decay)
        {
            double[] ratios = { 1, 2.76, 5.4 }, gains = { 1, 0.22, 0.07 }, fades = { 1, 1.9, 3.2 };
            int start = Samples(at);
            Random random = new Random((int)pitch * 7 + start);
            for (int i = start; i < buffer.Length; i++)
            {
                double t = (double)(i - start) / Rate;
                double attack = Math.Min(1, t / 0.0015);
                double sum = 0;
                for (int p = 0; p < ratios.Length; p++) sum += gains[p] * Math.Exp(-t * fades[p] / decay) * Math.Sin(2 * Math.PI * pitch * ratios[p] * t);
                if (t < 0.004) sum += 0.12 * (1 - t / 0.004) * (random.NextDouble() * 2 - 1);
                buffer[i] += loud * attack * sum;
            }
        }

        private static float[] MakePulse(Chime chime)
        {
            double[] buffer = new double[Samples(0.36)];
            if (chime == Chime.Sent) Synth(buffer, 0, D4, A4, 0.05, 1.0, 0.11);
            else if (chime == Chime.Heard)
            {
                Synth(buffer, 0, A4, A4, 0, 0.8, 0.07);
                Synth(buffer, 0.09, D4, D4, 0, 1.0, 0.1);
            }
            else
            {
                Synth(buffer, 0, D4, D4, 0, 0.6, 0.06);
                Synth(buffer, 0.07, Fs4, Fs4, 0, 0.75, 0.06);
                Synth(buffer, 0.14, A4, A4, 0, 1.0, 0.09);
            }
            return Finish(buffer, 0.5, 3200);
        }

        private static void Synth(double[] buffer, double at, double from, double to, double glide, double loud, double decay)
        {
            int start = Samples(at);
            double phaseA = 0, phaseB = 0;
            for (int i = start; i < buffer.Length; i++)
            {
                double t = (double)(i - start) / Rate;
                double along = glide <= 0 ? 1 : Math.Min(1, t / glide);
                double pitch = from * Math.Pow(to / from, 1 - Math.Pow(1 - along, 2));
                phaseA += 2 * Math.PI * pitch * 1.0008 / Rate;
                phaseB += 2 * Math.PI * pitch * 0.9992 / Rate;
                double attack = Math.Min(1, t / 0.004);
                double body = Math.Exp(-t / decay), bright = Math.Exp(-t / (decay * 0.35));
                double wave = 0;
                foreach (double phase in new[] { phaseA, phaseB })
                    wave += Math.Sin(phase) + bright * (0.35 * Math.Sin(2 * phase) + 0.15 * Math.Sin(3 * phase) + 0.06 * Math.Sin(4 * phase));
                buffer[i] += loud * attack * body * wave * 0.5;
            }
        }

        private static float[] MakeAir(Chime chime)
        {
            double[] buffer = new double[Samples(0.36)];
            if (chime == Chime.Sent) Chirp(buffer, 0, 1500, 2300, 0.07, 1.0, 0.05);
            else if (chime == Chime.Heard)
            {
                Chirp(buffer, 0, 2300, 1750, 0.05, 0.8, 0.035);
                Chirp(buffer, 0.085, 2000, 1500, 0.06, 1.0, 0.05);
            }
            else Chirp(buffer, 0, 1200, 2000, 0.16, 1.0, 0.08);
            return Finish(buffer, 0.36, 8000);
        }

        private static void Chirp(double[] buffer, double at, double from, double to, double sweep, double loud, double decay)
        {
            int start = Samples(at);
            Random random = new Random((int)from + start);
            double phase = 0, low = 0, band = 0;
            for (int i = start; i < buffer.Length; i++)
            {
                double t = (double)(i - start) / Rate;
                double along = Math.Min(1, t / sweep);
                double pitch = from * Math.Pow(to / from, along);
                phase += 2 * Math.PI * pitch / Rate;
                double envelope = Math.Min(1, t / 0.006) * (t < sweep ? 1 : Math.Exp(-(t - sweep) / decay));
                double f = 2 * Math.Sin(Math.PI * Math.Min(pitch * 1.1, Rate / 6.0) / Rate);
                double noise = random.NextDouble() * 2 - 1;
                low += f * band;
                double high = noise - low - 0.9 * band;
                band += f * high;
                buffer[i] += loud * envelope * (0.55 * Math.Sin(phase) + 0.18 * Math.Sin(2 * phase) + 0.5 * band);
            }
        }

        private static float[] MakeShard(Chime chime)
        {
            double[] buffer = new double[Samples(0.36)];
            if (chime == Chime.Sent)
            {
                double[] grain = new double[Samples(0.02)];
                Strike(grain, 0, A5, 1.0, 0.05);
                Repeat(buffer, grain, 0, 0.026, 3, 0.75);
                Snapped(buffer, 0.085, D6, 1.0, 0.09, 0.03, 0.014, 2);
            }
            else if (chime == Chime.Heard)
            {
                Strike(buffer, 0, D6, 0.75, 0.05);
                Strike(buffer, 0.06, A5, 1.0, 0.11);
                Crushed(buffer, 0.11, 0.3, 2, 14, 5);
            }
            else
            {
                double[] note = new double[Samples(0.016)];
                double[] pitches = { Fs5, A5, D6 };
                for (int i = 0; i < 3; i++)
                {
                    Array.Clear(note, 0, note.Length);
                    Strike(note, 0, pitches[i], 1.0, 0.04);
                    Repeat(buffer, note, i * 0.055, 0.02, 2, 0.6 + i * 0.15);
                }
                Strike(buffer, 0.15, D6, 0.9, 0.08);
            }
            return Finish(buffer, 0.42, 7000);
        }

        private static float[] MakeBurst(Chime chime)
        {
            double[] buffer = new double[Samples(0.34)];
            if (chime == Chime.Sent)
            {
                Stepped(buffer, 0, new double[] { 1175, 1319, 1480, 1760, 1976, 2349 }, 0.011, 0.6, 1.0, 0.012);
                double[] tail = new double[Samples(0.03)];
                Stepped(tail, 0, new double[] { 2349 }, 0.012, 1.0, 1.0, 0.004);
                Repeat(buffer, tail, 0.08, 0.03, 3, 0.5);
            }
            else if (chime == Chime.Heard)
            {
                Blip(buffer, 0, 0.035, 2349, 1760, 0.9, 1.0, 0.03);
                double[] blip = new double[Samples(0.034)];
                Blip(blip, 0, 0.03, 1760, 1175, 1.0, 1.0, 0.004);
                Repeat(buffer, blip, 0.06, 0.034, 3, 0.5);
            }
            else
            {
                double[] hops = { 1480, 1976, 1480, 1976, 1480, 1976, 1480, 1976, 2349 };
                Hopping(buffer, 0, hops, 0.024, 0.0016, 0.55, 1.0, 0.05);
            }
            Crushed(buffer, 0, 0.34, 2, 2, 7);
            return Finish(buffer, chime == Chime.Listening ? 0.2 : 0.27, 5500);
        }

        private static void Stepped(double[] buffer, double at, double[] pitches, double step, double loudFrom, double loudTo, double decay)
        {
            double[] lengths = new double[pitches.Length];
            for (int i = 0; i < lengths.Length; i++) lengths[i] = step;
            Hop(buffer, at, pitches, lengths, loudFrom, loudTo, decay);
        }

        private static void Hopping(double[] buffer, double at, double[] pitches, double step, double shrink, double loudFrom, double loudTo, double decay)
        {
            double[] lengths = new double[pitches.Length];
            for (int i = 0; i < lengths.Length; i++) lengths[i] = Math.Max(0.008, step - i * shrink);
            Hop(buffer, at, pitches, lengths, loudFrom, loudTo, decay);
        }

        private static void Hop(double[] buffer, double at, double[] pitches, double[] lengths, double loudFrom, double loudTo, double decay)
        {
            int start = Samples(at), edge = Samples(0.0015);
            double total = 0;
            foreach (double length in lengths) total += length;
            int body = Samples(total), tail = Samples(decay * 4);
            double phase = 0;
            int step = 0;
            double stepEnd = lengths[0];
            for (int i = 0; i < body + tail && start + i < buffer.Length; i++)
            {
                double t = (double)i / Rate;
                while (step < pitches.Length - 1 && t >= stepEnd) { step++; stepEnd += lengths[step]; }
                phase += 2 * Math.PI * pitches[step] / Rate;
                double loud = loudFrom + (loudTo - loudFrom) * Math.Min(1, t / total);
                double envelope = Math.Min(1, (double)(i + 1) / edge) * (i < body ? 1 : Math.Exp(-(t - total) / decay) * (1 - (double)(i - body) / tail));
                buffer[start + i] += loud * envelope * (Math.Sin(phase) + 0.15 * Math.Sin(3 * phase));
            }
        }

        private static float[] MakeCrush(Chime chime)
        {
            double[] buffer = new double[Samples(0.36)];
            if (chime == Chime.Sent)
            {
                Synth(buffer, 0, D4, A4, 0.09, 1.0, 0.12);
                Crushed(buffer, 0, 0.36, 6, 6, 5);
                GateSamples(buffer, 0.045, 0.012);
                GateSamples(buffer, 0.085, 0.01);
            }
            else if (chime == Chime.Heard)
            {
                Synth(buffer, 0, A4, A4, 0, 0.8, 0.06);
                Synth(buffer, 0.08, D4, D4, 0, 1.0, 0.12);
                Crushed(buffer, 0.08, 0.36, 3, 16, 4);
                GateSamples(buffer, 0.15, 0.012);
                GateSamples(buffer, 0.19, 0.016);
            }
            else
            {
                Synth(buffer, 0, D4, D4, 0, 0.7, 0.3);
                Synth(buffer, 0.12, A4, A4, 0, 0.8, 0.09);
                Crushed(buffer, 0, 0.12, 10, 3, 4);
                double[] gaps = { 0.016, 0.042, 0.064, 0.082, 0.096 };
                foreach (double gap in gaps) GateSamples(buffer, gap, 0.012 - gap * 0.06);
            }
            return Finish(buffer, 0.45, 3500);
        }

        private static void Repeat(double[] buffer, double[] grain, double at, double gap, int count, double fade)
        {
            int edge = Samples(0.0015);
            for (int copy = 0; copy < count; copy++)
            {
                int start = Samples(at + copy * gap);
                double loud = Math.Pow(fade, copy);
                for (int i = 0; i < grain.Length && start + i < buffer.Length; i++)
                {
                    double ramp = Math.Min(1, Math.Min((double)(i + 1) / edge, (double)(grain.Length - i) / edge));
                    buffer[start + i] += grain[i] * loud * ramp;
                }
            }
        }

        private static void Snapped(double[] buffer, double at, double pitch, double loud, double decay, double snapAt, double snapFor, double ratio)
        {
            int start = Samples(at);
            double phase = 0, upper = 0;
            for (int i = start; i < buffer.Length; i++)
            {
                double t = (double)(i - start) / Rate;
                double now = t >= snapAt && t < snapAt + snapFor ? pitch * ratio : pitch;
                phase += 2 * Math.PI * now / Rate;
                upper += 2 * Math.PI * now * 2.76 / Rate;
                double attack = Math.Min(1, t / 0.0015);
                buffer[i] += loud * attack * (Math.Exp(-t / decay) * Math.Sin(phase) + 0.2 * Math.Exp(-t * 1.9 / decay) * Math.Sin(upper));
            }
        }

        private static void Blip(double[] buffer, double at, double length, double from, double to, double loud, double depth, double decay)
        {
            int start = Samples(at), count = Samples(length), edge = Samples(0.0015), tail = Samples(decay * 4);
            double phase = 0, wobble = 0;
            for (int i = 0; i < count + tail && start + i < buffer.Length; i++)
            {
                double t = (double)i / Rate;
                double along = Math.Min(1, t / length);
                double pitch = from * Math.Pow(to / from, along);
                wobble += 2 * Math.PI * pitch * 0.5 / Rate;
                phase += 2 * Math.PI * pitch / Rate + depth * Math.Exp(-t / 0.01) * Math.Sin(wobble) * 0.2;
                double envelope = Math.Min(1, (double)(i + 1) / edge) * (i < count ? 1 : Math.Exp(-(t - length) / decay) * (1 - (double)(i - count) / tail));
                buffer[start + i] += loud * envelope * (Math.Sin(phase) + 0.25 * Math.Sin(3 * phase));
            }
        }

        private static void Crushed(double[] buffer, double from, double to, int holdFrom, int holdTo, int bits)
        {
            int start = Samples(from), end = Math.Min(buffer.Length, Samples(to));
            double most = 0;
            for (int i = start; i < end; i++) most = Math.Max(most, Math.Abs(buffer[i]));
            if (most <= 0 || end <= start) return;
            double steps = Math.Pow(2, bits - 1) / most, held = 0;
            int left = 0;
            for (int i = start; i < end; i++)
            {
                if (left-- <= 0)
                {
                    double along = (double)(i - start) / (end - start);
                    left = (int)Math.Round(holdFrom + (holdTo - holdFrom) * along) - 1;
                    held = Math.Round(buffer[i] * steps) / steps;
                }
                buffer[i] = held;
            }
        }

        private static void GateSamples(double[] buffer, double at, double length)
        {
            int start = Samples(at), count = Samples(Math.Max(0.002, length)), edge = Samples(0.001);
            for (int i = 0; i < count && start + i < buffer.Length; i++)
            {
                double depth = Math.Min(1, Math.Min((double)(i + 1) / edge, (double)(count - i) / edge));
                buffer[start + i] *= 1 - depth;
            }
        }

        private static float[] Finish(double[] buffer, double peak, double lowpass)
        {
            double smooth = 0, k = 1 - Math.Exp(-2 * Math.PI * lowpass / Rate), most = 0;
            for (int i = 0; i < buffer.Length; i++)
            {
                smooth += k * (buffer[i] - smooth);
                buffer[i] = smooth;
                most = Math.Max(most, Math.Abs(smooth));
            }
            int fade = Samples(0.02);
            float[] shape = new float[buffer.Length];
            for (int i = 0; i < buffer.Length; i++)
            {
                double tail = Math.Min(1, (double)(buffer.Length - 1 - i) / fade);
                shape[i] = (float)(most <= 0 ? 0 : buffer[i] / most * peak * tail);
            }
            return shape;
        }

        private static int Samples(double seconds) { return (int)Math.Round(seconds * Rate); }

        internal static bool Same(short[] a, short[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        internal static double Alike(short[] a, short[] b)
        {
            double energyA = 0, energyB = 0, best = 0;
            foreach (short sample in a) energyA += (double)sample * sample;
            foreach (short sample in b) energyB += (double)sample * sample;
            if (energyA <= 0 || energyB <= 0) return 0;
            int most = Rate / 100;
            for (int lag = -most; lag <= most; lag += 4)
            {
                double sum = 0;
                for (int i = Math.Max(0, -lag); i < a.Length && i + lag < b.Length; i++) sum += (double)a[i] * b[i + lag];
                best = Math.Max(best, Math.Abs(sum) / Math.Sqrt(energyA * energyB));
            }
            return best;
        }

        private static void Assert(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        internal static void Checks(List<string> checks)
        {
            Assert(Rate == 48000 && Sets.Length == 6 && Titles.Length == 6 && Picked.Length == 6 && Names.Length == 3, "ChimesShared metadata mismatch.");
            Assert(DefaultSet == Glass && DefaultVolume == 40 && Gap == 300 && Again == 700 && Echo == 700 && After == 300, "ChimesShared defaults mismatch.");
            Assert(Gain(-5) == 0 && Gain(0) == 0 && Gain(100) == 1.0 && Gain(150) == 1.0 && Math.Abs(Gain(40) - Math.Pow(0.4, 1.5)) < 1e-9, "ChimesShared Gain curve mismatch.");

            List<string> table = new List<string>();
            for (int set = 0; set < Sets.Length; set++)
            {
                for (int kind = 0; kind < 3; kind++)
                {
                    short[] full = Render(set, (Chime)kind, 100), soft = Render(set, (Chime)kind, DefaultVolume);
                    int peak = 0, softPeak = 0;
                    foreach (short sample in full) peak = Math.Max(peak, Math.Abs((int)sample));
                    foreach (short sample in soft) softPeak = Math.Max(softPeak, Math.Abs((int)sample));
                    int ms = full.Length * 1000 / Rate;
                    int body = Body(set, (Chime)kind);
                    string name = Sets[set] + " " + Names[kind];
                    Assert(ms <= 400 && peak >= 4000 && peak < 32000 && full[0] == 0 && full[full.Length - 1] == 0 && soft[soft.Length - 1] == 0,
                        "ChimeShared waveform bounds failed for " + name + ": " + ms + " ms, peak " + peak);
                    Assert(body > 0 && body <= ms, "ChimesShared Body out of bounds for " + name + ": " + body + " / " + ms);
                    double ratio = (double)softPeak / peak;
                    Assert(Math.Abs(ratio - Gain(DefaultVolume)) <= 0.01, "ChimesShared volume curve off for " + name + ": " + ratio);
                    table.Add(name + " " + ms + " ms, peak " + (20 * Math.Log10(peak / 32768.0)).ToString("0.0", CultureInfo.InvariantCulture) + " dBFS");
                }
                double alike = Alike(Render(set, Chime.Sent, 100), Render(set, Chime.Heard, 100));
                Assert(alike <= 0.8, "ChimesShared Sent/Heard too alike for " + Sets[set] + ": " + alike);
            }

            Assert(Same(Render(-1, Chime.Sent, 100), Render(Glass, Chime.Sent, 100)), "ChimesShared failed low set clamp.");
            Assert(Same(Render(99, Chime.Heard, 100), Render(Crush, Chime.Heard, 100)), "ChimesShared failed high set clamp.");
            Assert(object.ReferenceEquals(Made(Glass, Chime.Sent), Made(Glass, Chime.Sent)), "ChimesShared Made cache missed.");
            Assert(!Same(null, new short[1]) && !Same(new short[] { 1 }, new short[] { 1, 2 }) && !Same(new short[] { 1, 2 }, new short[] { 1, 3 }) && Same(new short[] { 1, 2 }, new short[] { 1, 2 }), "ChimesShared Same failed.");
            Assert(Alike(new short[10], new short[10]) == 0, "ChimesShared Alike failed on silence.");

            Warm();
            Assert(Warmed >= 0, "ChimesShared Warm failed.");

            Func<double> leftWas = Left;
            Func<long> clockWas = Clock;
            bool onWas = On;
            int volumeWas = Volume, setWas = Set, playedWas = Played;
            bool sentWas = Wanted(Chime.Sent), heardWas = Wanted(Chime.Heard), listeningWas = Wanted(Chime.Listening);
            long now = 1000000;
            double ringing = 0;
            try
            {
                Clock = delegate { return now; };
                Left = delegate { return ringing; };
                On = true;
                Volume = DefaultVolume;
                Set = DefaultSet;
                Want(Chime.Sent, true);
                Want(Chime.Heard, true);
                Want(Chime.Listening, true);
                Reset();

                int w = 0, b = 0;
                long s = 0;
                Assert(Played == 0 && !Masking && !Holding && !Mask(out w, out s, out b), "ChimesShared Reset failed.");

                On = false;
                Assert(Begin(Chime.Sent, false) == null, "ChimesShared Begin played while Off.");
                On = true;
                Volume = 0;
                Assert(Begin(Chime.Sent, false) == null, "ChimesShared Begin played at zero volume.");
                Volume = DefaultVolume;
                Want(Chime.Heard, false);
                Assert(!Wanted(Chime.Heard) && Begin(Chime.Heard, false) == null, "ChimesShared Begin played unwanted chime.");
                Assert(Begin(Chime.Heard, true) != null, "ChimesShared preview did not bypass Want.");
                Reset();
                Want(Chime.Heard, true);

                short[] sent = Begin(Chime.Sent, false);
                bool masked = Mask(out w, out s, out b);
                Assert(sent != null && Played == 1 && Masking && Holding && masked && s == 0 && b == Body(Glass, Chime.Sent), "ChimesShared Begin did not arm mask.");
                int firstMask = w;
                now += 200;
                Assert(Begin(Chime.Heard, false) == null, "ChimesShared violated Gap.");
                now += 200;
                Assert(Begin(Chime.Sent, false) == null, "ChimesShared violated Again.");
                short[] heard = Begin(Chime.Heard, false);
                Assert(heard != null && Played == 2, "ChimesShared rejected different chime past Gap.");
                long heardEnd = heard.Length * 1000L / Rate;
                now += heardEnd + Echo - 1;
                Assert(Masking && Holding, "ChimesShared dropped Masking before Echo.");
                now += 1;
                Assert(!Masking && Holding, "ChimesShared held Masking past Echo.");
                now += After - 1;
                Assert(Holding, "ChimesShared dropped Holding before After.");
                now += 1;
                Assert(!Holding && !Mask(out w, out s, out b), "ChimesShared held Holding past After.");

                now += 2000;
                ringing = 0.25;
                Assert(Begin(Chime.Listening, false) == null, "ChimesShared violated Left.");
                ringing = 0;
                Assert(Begin(Chime.Listening, false) != null && Played == 3, "ChimesShared rejected after Left cleared.");
                ClearMask(true);
                Assert(!Masking && Played == 2, "ChimesShared ClearMask rollback failed.");
                Assert(Begin(Chime.Sent, false) == null, "ChimesShared allowed rapid replay after ClearMask.");
                now += 2000;
                Assert(Begin(Chime.Sent, false) != null && Played == 3, "ChimesShared failed after Gap/Again.");
                ClearMask(false);
                Assert(!Masking && Played == 3, "ChimesShared ClearMask without rollback changed Played.");

                EchoGate gate = new EchoGate();
                Assert(gate.Voice(0.1, 0.5), "EchoGate blocked when unmasked.");
                now += 2000;
                Assert(Begin(Chime.Heard, false) != null, "ChimesShared Begin for EchoGate failed.");
                Assert(Mask(out w, out s, out b) && w > firstMask, "ChimesShared mask id did not advance.");
                Assert(!gate.Voice(0.9, 0.5), "EchoGate passed inside Late.");
                now += b + EchoGate.Late - 1;
                Assert(!gate.Voice(0.9, 0.5), "EchoGate passed at end of Late.");
                now += 1;
                Assert(!gate.Voice(0.4, 0.5), "EchoGate passed below wake.");
                now += 1;
                Assert(!gate.Voice(0.6, 0.5), "EchoGate passed below falling ceiling.");
                now += 1;
                Assert(!gate.Voice(0.95, 0.5), "EchoGate passed on single sample.");
                now += 1;
                Assert(gate.Voice(0.95, 0.5), "EchoGate did not open on second over-ceiling sample.");
                now += 1;
                Assert(gate.Voice(0.1, 0.5), "EchoGate did not latch voiced within same mask.");
                now += 2000;
                Assert(Begin(Chime.Sent, false) != null && !gate.Voice(0.9, 0.5), "EchoGate failed to reset on new mask.");
            }
            finally
            {
                Clock = clockWas;
                Left = leftWas;
                On = onWas;
                Volume = volumeWas;
                Set = setWas;
                Want(Chime.Sent, sentWas);
                Want(Chime.Heard, heardWas);
                Want(Chime.Listening, listeningWas);
                Reset();
                Played = playedWas;
            }

            checks.Add("PASS ChimesShared: all 6 sets x 3 chimes DSP bounds/curve/contrast, Gain/Made/Body/Same/Alike, mask timing, Begin gating, and EchoGate (" + string.Join("; ", table.ToArray()) + ")");
        }
    }
}
