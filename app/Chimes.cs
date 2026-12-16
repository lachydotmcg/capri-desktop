using System;
using System.IO;

namespace CapriDesktop
{
    // Her little sounds that say she got you (Lachy, 12 Nov: "a nice sound to signify" when you finish speaking): your typed
    // message went, she heard you, and she's listening after Hey Capri. They play dozens of times a day, so each is short and
    // soft, two never stack, and the same one never repeats fast. Every one is made here from sine waves and a breath of noise,
    // so there's no sample anyone else owns.
    internal static class Chimes
    {
        internal const int Rate = ChimesShared.Rate;
        // Six sets to pick from by ear under SOUNDS > Sound set, Glass until they pick (Lachy, 12 Nov: he'd rather hear them in
        // use than in a video). Their numbers are fixed; Picked is the order SOUNDS steps through them.
        internal static readonly string[] Sets = ChimesShared.Sets;
        internal static readonly string[] Titles = ChimesShared.Titles;
        internal static readonly string[] Names = ChimesShared.Names;
        internal const int Glass = ChimesShared.Glass, Pulse = ChimesShared.Pulse, Air = ChimesShared.Air, Shard = ChimesShared.Shard, Burst = ChimesShared.Burst, Crush = ChimesShared.Crush;
        internal static readonly int[] Picked = ChimesShared.Picked;
        internal const int DefaultSet = ChimesShared.DefaultSet;
        internal const int DefaultVolume = ChimesShared.DefaultVolume;
        internal static bool On { get { return ChimesShared.On; } set { ChimesShared.On = value; } }
        internal static int Volume { get { return ChimesShared.Volume; } set { ChimesShared.Volume = value; } }
        internal static int Set { get { return ChimesShared.Set; } set { ChimesShared.Set = value; } }
        // Where a chime goes: her own Plain speaker, which keeps out of her voice in their mic. A check swaps it for a list.
        internal static Action<short[]> Out;
        // Seconds her chime speaker still has to play, so a new chime never lands on one still ringing.
        internal static Func<double> Left { get { return ChimesShared.Left; } set { ChimesShared.Left = value; } }
        // In ms. A check runs its own clock so it can step past the gaps without waiting for them.
        internal static Func<long> Clock { get { return ChimesShared.Clock; } set { ChimesShared.Clock = value; } }
        // Any two chimes are this far apart at least, and the same one this far.
        internal const int Gap = ChimesShared.Gap;
        internal const int Again = ChimesShared.Again;
        // Her ears take this long after a chime ends as the chime, on top of its own length, since speakers and Bluetooth play late.
        internal const int Echo = ChimesShared.Echo;
        // What her ears hold of the mic through a chime is kept this long after its mask too, so a line that carries on past
        // the mask starts with everything they said under it.
        internal const int After = ChimesShared.After;
        internal static int Played { get { return ChimesShared.Played; } set { ChimesShared.Played = value; } }

        internal static bool Wanted(Chime chime) { return ChimesShared.Wanted(chime); }
        internal static void Want(Chime chime, bool on) { ChimesShared.Want(chime, on); }

        // True when it played. A chime that's off, too soon, or would land on one still ringing is dropped, never queued. A
        // preview, from the volume slider, plays with that chime's own switch off.
        internal static bool Play(Chime chime, bool preview = false)
        {
            Action<short[]> output = Out;
            if (output == null) return false;
            short[] sound = ChimesShared.Begin(chime, preview);
            if (sound == null) return false;
            output(sound);
            return true;
        }

        // While a chime plays and just after, a mic chunk that isn't part of a line already begun is her chime, not them.
        internal static bool Masking { get { return ChimesShared.Masking; } }

        // Her ears keep what they hear through a chime's mask and just after it.
        internal static bool Holding { get { return ChimesShared.Holding; } }

        // The chime masking her ears: which one it is, ms since it began and how long its body lasts. False when none is.
        internal static bool Mask(out int which, out long since, out int body) { return ChimesShared.Mask(out which, out since, out body); }

        internal static void Reset() { ChimesShared.Reset(); }

        // Each set's three made at start-up, so a chime only has to be scaled to their volume when it plays.
        internal static void Warm() { ChimesShared.Warm(); }

        internal static long Warmed { get { return ChimesShared.Warmed; } set { ChimesShared.Warmed = value; } }

        // Their volume is a percent, heard as a curve so the low end isn't all one loudness: 40% is about 12 dB under 100%.
        internal static double Gain(int volume) { return ChimesShared.Gain(volume); }

        internal static short[] Render(int set, Chime chime, int volume) { return ChimesShared.Render(set, chime, volume); }

        // A 16-bit mono WAV, for the audition files.
        internal static void Save(string path, short[] samples)
        {
            using (BinaryWriter writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
                writer.Write(36 + samples.Length * 2);
                writer.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E', (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(Rate);
                writer.Write(Rate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
                writer.Write(samples.Length * 2);
                foreach (short sample in samples) writer.Write(sample);
            }
        }
    }
}
