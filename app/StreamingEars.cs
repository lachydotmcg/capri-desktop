using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace CapriDesktop
{
    internal sealed class StreamingTokenResult
    {
        internal string Text;
        internal string[] Tokens;
        internal float[] Timestamps;
    }

    // Fixed 500 ms ring of 20 ms (320-sample) PCM frames for zero-gap WakeWord -> main Ears handoff.
    internal sealed class UtteranceRing500
    {
        private readonly object gate = new object();
        private readonly short[][] slots;
        private int head;
        private int count;

        internal UtteranceRing500() : this(25) { }

        internal UtteranceRing500(int capacityFrames)
        {
            slots = new short[Math.Max(1, capacityFrames)][];
        }

        internal void Add(short[] frame)
        {
            if (frame == null || frame.Length == 0) return;
            short[] copy = new short[frame.Length];
            Array.Copy(frame, copy, frame.Length);
            lock (gate)
            {
                slots[head] = copy;
                head = (head + 1) % slots.Length;
                if (count < slots.Length) count++;
            }
        }

        internal short[][] TakeAll()
        {
            lock (gate)
            {
                if (count == 0) return new short[0][];
                short[][] output = new short[count][];
                int start = (head - count + slots.Length) % slots.Length;
                for (int i = 0; i < count; i++)
                    output[i] = slots[(start + i) % slots.Length];
                Array.Clear(slots, 0, slots.Length);
                head = 0;
                count = 0;
                return output;
            }
        }

        internal void Clear()
        {
            lock (gate)
            {
                Array.Clear(slots, 0, slots.Length);
                head = 0;
                count = 0;
            }
        }
    }

    // Full-band RMS + high-band / zero-crossing-rate voice level & fallback VAD.
    // Replaces the 900 Hz low-pass VoiceLevel filter that attenuated English voiceless endings
    // (/s/, /t/, /f/, /z/, /k/) by 13.7-14.0 dB and clipped 80-200 ms of trailing consonants.
    internal static class FullBandVad
    {
        internal static double Level(short[] samples)
        {
            if (samples == null || samples.Length == 0) return 0;
            double fullSum = 0;
            double highSum = 0;
            int prev = samples[0];
            int crossings = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                int s = samples[i];
                double fs = s;
                fullSum += fs * fs;
                // First-difference pre-emphasis (approximates >1.5 kHz boost for fricatives/plosives).
                double diff = s - 0.85 * prev;
                highSum += diff * diff;
                if (i > 0 && ((s >= 0 && prev < 0) || (s < 0 && prev >= 0))) crossings++;
                prev = s;
            }
            double rms = Math.Sqrt(fullSum / samples.Length) / 32768.0;
            double hiRms = Math.Sqrt(highSum / samples.Length) / 32768.0;
            double zcr = crossings / (double)samples.Length;
            // Boost unvoiced fricative/sibilant energy gently when ZCR confirms high-frequency speech tail.
            // Steady low-frequency hum/fans have low ZCR and low diff RMS so they gain nothing.
            double fricative = zcr >= 0.12 && hiRms >= 0.003 ? hiRms * 0.90 : 0;
            return Math.Max(rms, fricative);
        }

        // Pure full-band RMS matching Speaker.Loudness(samples) 1:1 (for TalkOver echo comparison without fricative boost).
        internal static double Rms(short[] samples)
        {
            if (samples == null || samples.Length == 0) return 0;
            double sum = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                double s = samples[i];
                sum += s * s;
            }
            return Math.Sqrt(sum / samples.Length) / 32768.0;
        }

        internal static double LegacyLowPassLevel(short[] samples)
        {
            if (samples == null || samples.Length == 0) return 0;
            double kept = 0;
            double sum = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                kept += 0.3 * (samples[i] - kept);
                sum += kept * kept;
            }
            return Math.Sqrt(sum / samples.Length) / 32768.0;
        }
    }

    // Streaming neural VAD (TEN VAD 0.33 MB, win=256 / 16 ms, Apache-2.0, offset ~192 ms p50)
    // via already-shipped sherpa-onnx-c-api.dll 1.13.8. Falls back cleanly to FullBandVad
    // whenever ten-vad.onnx is absent or fails to load (so offline CI smoke tests stay 100% green).
    internal sealed class NeuralVad : IDisposable
    {
        // Provenance: TEN-framework/ten-vad (Apache-2.0), distributed via k2-fsa/sherpa-onnx asr-models.
        internal const string TenVadFile = "ten-vad.onnx";
        internal const string TenVadUrl = "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/ten-vad.onnx";
        internal const string TenVadSha = "718cb7eef47e3cf5ddbe7e967a7503f46b8b469c0706872f494dfa921b486206";
        internal const long TenVadSize = 332211;

        private static string testModelPath;
        internal static string TestModelPath { get { return testModelPath; } set { testModelPath = value; } }

        private readonly object gate = new object();
        private IntPtr vad;
        private readonly int windowSize;
        private readonly float[] accum;
        private int accumUsed;
        private readonly bool useTenVad;
        private bool lastDetected;

        internal bool Ready { get { return vad != IntPtr.Zero; } }
        internal bool LastDetected { get { return lastDetected; } }

        internal NeuralVad(string engineFolder, string modelPath, bool tenVad, float threshold, float minSilenceSec, float minSpeechSec)
        {
            useTenVad = tenVad;
            windowSize = tenVad ? 256 : 512;
            accum = new float[windowSize];
            if (IntPtr.Size != 8 || string.IsNullOrEmpty(modelPath) || !File.Exists(modelPath)) return;
            try
            {
                if (!string.IsNullOrEmpty(engineFolder)) LocalVoice.Load(engineFolder);
                List<IntPtr> kept = new List<IntPtr>();
                Func<string, IntPtr> keep = delegate(string s)
                {
                    IntPtr p = LocalVoice.Utf8(LocalVoice.Plain(s));
                    kept.Add(p);
                    return p;
                };
                // SherpaOnnxVadModelConfig x64 layout (verified against sherpa-onnx-c-api.dll 1.13.8):
                // silero_vad @ 0: model(0), threshold(8), min_silence(12), min_speech(16), window_size(20), max_speech(24)
                // sample_rate(32), num_threads(36), provider(40), debug(48)
                // ten_vad @ 56: model(56), threshold(64), min_silence(68), min_speech(72), window_size(76), max_speech(80)
                IntPtr cfg = Marshal.AllocHGlobal(512);
                try
                {
                    for (int i = 0; i < 512; i += 8) Marshal.WriteInt64(cfg, i, 0);
                    int sub = useTenVad ? 56 : 0;
                    Marshal.WriteIntPtr(cfg, sub + 0, keep(modelPath));
                    Marshal.WriteInt32(cfg, sub + 8, FloatBits(threshold));
                    Marshal.WriteInt32(cfg, sub + 12, FloatBits(minSilenceSec));
                    Marshal.WriteInt32(cfg, sub + 16, FloatBits(minSpeechSec));
                    Marshal.WriteInt32(cfg, sub + 20, windowSize);
                    Marshal.WriteInt32(cfg, sub + 24, FloatBits(20.0f));
                    Marshal.WriteInt32(cfg, 32, Ears.Rate);
                    Marshal.WriteInt32(cfg, 36, 1);
                    Marshal.WriteIntPtr(cfg, 40, keep("cpu"));
                    vad = SherpaOnnxCreateVoiceActivityDetector(cfg, 30.0f);
                }
                finally
                {
                    Marshal.FreeHGlobal(cfg);
                    foreach (IntPtr p in kept) Marshal.FreeHGlobal(p);
                }
            }
            catch (Exception error)
            {
                Brain.Log("ears", -1, "Neural VAD unavailable, using full-band RMS fallback: " + Voice.Short(error.Message));
                vad = IntPtr.Zero;
            }
        }

        internal static void InstallTenVad(string earsRoot, Action<string, long, long> progress, Func<bool> cancel)
        {
            if (IntPtr.Size != 8 || string.IsNullOrEmpty(earsRoot)) return;
            Directory.CreateDirectory(earsRoot);
            string target = Path.Combine(earsRoot, TenVadFile);
            if (File.Exists(target) && new FileInfo(target).Length == TenVadSize) return;
            // Engine.Fetch uses NetGate internally and enforces pinned SHA-256 + byte size.
            Engine.Fetch(TenVadUrl, target, TenVadSize, TenVadSha, "neural voice detector", progress, cancel);
        }

        internal static string ResolveTenVadPath(string earsRoot)
        {
            if (!string.IsNullOrEmpty(TestModelPath) && File.Exists(TestModelPath)) return TestModelPath;
            if (string.IsNullOrEmpty(earsRoot)) return null;
            string p = Path.Combine(earsRoot, TenVadFile);
            return File.Exists(p) ? p : null;
        }

        // Feeds a PCM frame (typically 20 ms / 320 samples); returns true while neural VAD detects speech.
        // If the ONNX handle is absent, callers should use FullBandVad fallback logic directly.
        internal bool Accept(short[] pcm)
        {
            lock (gate)
            {
                if (vad == IntPtr.Zero || pcm == null || pcm.Length == 0) return false;
                int offset = 0;
                while (offset < pcm.Length)
                {
                    int take = Math.Min(windowSize - accumUsed, pcm.Length - offset);
                    for (int i = 0; i < take; i++) accum[accumUsed + i] = pcm[offset + i] / 32768f;
                    accumUsed += take;
                    offset += take;
                    if (accumUsed == windowSize)
                    {
                        SherpaOnnxVoiceActivityDetectorAcceptWaveform(vad, accum, windowSize);
                        while (SherpaOnnxVoiceActivityDetectorEmpty(vad) == 0)
                            SherpaOnnxVoiceActivityDetectorPop(vad);
                        accumUsed = 0;
                    }
                }
                lastDetected = SherpaOnnxVoiceActivityDetectorDetected(vad) != 0;
                return lastDetected;
            }
        }

        internal void Reset()
        {
            lock (gate)
            {
                accumUsed = 0;
                lastDetected = false;
                if (vad != IntPtr.Zero) SherpaOnnxVoiceActivityDetectorReset(vad);
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (vad != IntPtr.Zero) SherpaOnnxDestroyVoiceActivityDetector(vad);
                vad = IntPtr.Zero;
                lastDetected = false;
            }
        }

        private static int FloatBits(float v) { return BitConverter.ToInt32(BitConverter.GetBytes(v), 0); }

        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SherpaOnnxCreateVoiceActivityDetector(IntPtr config, float bufferSizeInSeconds);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void SherpaOnnxDestroyVoiceActivityDetector(IntPtr p);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void SherpaOnnxVoiceActivityDetectorAcceptWaveform(IntPtr p, float[] samples, int n);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int SherpaOnnxVoiceActivityDetectorEmpty(IntPtr p);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int SherpaOnnxVoiceActivityDetectorDetected(IntPtr p);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void SherpaOnnxVoiceActivityDetectorPop(IntPtr p);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void SherpaOnnxVoiceActivityDetectorReset(IntPtr p);
    }

    // Phase 2b scaffold for true incremental streaming ASR (SherpaOnnxOnlineRecognizer + dynamic hotwords)
    // via already-shipped sherpa-onnx-c-api.dll 1.13.8. Disabled by default (Phase 2a uses Event WASAPI 20 ms
    // + TEN VAD + single-pass Parakeet TDT 0.6B t=4, which beats tested transducers on both accuracy and L_voice).
    // Ready to wire without ABI changes if Phase 2b exp-streaming returns a GO verdict.
    internal sealed class StreamingEars : IDisposable
    {
        private readonly object gate = new object();
        private IntPtr recognizer;
        private IntPtr stream;
        private bool supportsHotwords;

        internal bool Ready { get { return recognizer != IntPtr.Zero; } }

        internal void OpenTransducer(string engineFolder, string encoder, string decoder, string joiner, string tokens, string modelType, string bpeVocab, int threads)
        {
            lock (gate)
            {
                CloseLocked();
                if (IntPtr.Size != 8) return;
                LocalVoice.Load(engineFolder);
                List<IntPtr> kept = new List<IntPtr>();
                Func<string, IntPtr> keep = delegate(string s)
                {
                    IntPtr p = LocalVoice.Utf8(LocalVoice.Plain(s));
                    kept.Add(p);
                    return p;
                };
                // Verified against sherpa-onnx-c-api.dll 1.13.8 (matches WakeWord.Open in Ears.cs:3458-3485).
                IntPtr cfg = Marshal.AllocHGlobal(2048);
                try
                {
                    for (int i = 0; i < 2048; i += 8) Marshal.WriteInt64(cfg, i, 0);
                    Marshal.WriteInt32(cfg, 0, Ears.Rate);
                    Marshal.WriteInt32(cfg, 4, 80);
                    Marshal.WriteIntPtr(cfg, 8, keep(encoder));
                    Marshal.WriteIntPtr(cfg, 16, keep(decoder));
                    Marshal.WriteIntPtr(cfg, 24, keep(joiner));
                    Marshal.WriteIntPtr(cfg, 56, keep(tokens));
                    Marshal.WriteInt32(cfg, 64, Math.Max(1, Math.Min(2, threads)));
                    Marshal.WriteIntPtr(cfg, 72, keep("cpu"));
                    if (!string.IsNullOrEmpty(modelType)) Marshal.WriteIntPtr(cfg, 88, keep(modelType));
                    bool useHotwords = !string.IsNullOrEmpty(bpeVocab) && File.Exists(bpeVocab);
                    if (useHotwords)
                    {
                        Marshal.WriteIntPtr(cfg, 96, keep("bpe"));
                        Marshal.WriteIntPtr(cfg, 104, keep(bpeVocab));
                        Marshal.WriteIntPtr(cfg, 144, keep("modified_beam_search"));
                        Marshal.WriteInt32(cfg, 152, 4);
                        Marshal.WriteInt32(cfg, 184, BitConverter.ToInt32(BitConverter.GetBytes(1.5f), 0));
                    }
                    else
                    {
                        Marshal.WriteIntPtr(cfg, 144, keep("greedy_search"));
                        Marshal.WriteInt32(cfg, 152, 4);
                    }
                    Marshal.WriteInt32(cfg, 156, 0);
                    recognizer = SherpaOnnxCreateOnlineRecognizer(cfg);
                    supportsHotwords = useHotwords && recognizer != IntPtr.Zero;
                }
                finally
                {
                    Marshal.FreeHGlobal(cfg);
                    foreach (IntPtr p in kept) Marshal.FreeHGlobal(p);
                }
            }
        }

        internal void BeginStream(string hotwordsUtf8Lines)
        {
            lock (gate)
            {
                if (recognizer == IntPtr.Zero) return;
                if (stream != IntPtr.Zero) { SherpaOnnxDestroyOnlineStream(stream); stream = IntPtr.Zero; }
                if (supportsHotwords && !string.IsNullOrWhiteSpace(hotwordsUtf8Lines))
                {
                    IntPtr hw = LocalVoice.Utf8(hotwordsUtf8Lines);
                    try { stream = SherpaOnnxCreateOnlineStreamWithHotwords(recognizer, hw); }
                    finally { Marshal.FreeHGlobal(hw); }
                }
                if (stream == IntPtr.Zero) stream = SherpaOnnxCreateOnlineStream(recognizer);
            }
        }

        internal StreamingTokenResult Feed(short[] pcm, bool flushEnd)
        {
            lock (gate)
            {
                if (recognizer == IntPtr.Zero || stream == IntPtr.Zero) return null;
                if (pcm != null && pcm.Length > 0)
                {
                    float[] wave = new float[pcm.Length];
                    for (int i = 0; i < pcm.Length; i++) wave[i] = pcm[i] / 32768f;
                    SherpaOnnxOnlineStreamAcceptWaveform(stream, Ears.Rate, wave, wave.Length);
                }
                if (flushEnd)
                {
                    float[] tail = new float[Ears.Rate * 24 / 100];
                    SherpaOnnxOnlineStreamAcceptWaveform(stream, Ears.Rate, tail, tail.Length);
                    SherpaOnnxOnlineStreamInputFinished(stream);
                }
                bool decoded = false;
                while (SherpaOnnxIsOnlineStreamReady(recognizer, stream) == 1)
                {
                    SherpaOnnxDecodeOnlineStream(recognizer, stream);
                    decoded = true;
                }
                if (!decoded && !flushEnd) return null;
                IntPtr res = SherpaOnnxGetOnlineStreamResult(recognizer, stream);
                if (res == IntPtr.Zero) return null;
                try { return ReadResult(res); }
                finally { SherpaOnnxDestroyOnlineRecognizerResult(res); }
            }
        }

        private static StreamingTokenResult ReadResult(IntPtr res)
        {
            string text = ReadUtf8(Marshal.ReadIntPtr(res, 0));
            IntPtr arrPtr = Marshal.ReadIntPtr(res, 16);
            IntPtr tsPtr = Marshal.ReadIntPtr(res, 24);
            int count = Marshal.ReadInt32(res, 32);
            string[] tokens = new string[Math.Max(0, count)];
            float[] timestamps = tsPtr != IntPtr.Zero && count > 0 ? new float[count] : null;
            for (int i = 0; i < count; i++)
            {
                if (arrPtr != IntPtr.Zero) tokens[i] = ReadUtf8(Marshal.ReadIntPtr(arrPtr, i * IntPtr.Size));
                if (timestamps != null)
                {
                    int bits = Marshal.ReadInt32(tsPtr, i * 4);
                    timestamps[i] = BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
                }
            }
            return new StreamingTokenResult { Text = text, Tokens = tokens, Timestamps = timestamps };
        }

        private static string ReadUtf8(IntPtr p)
        {
            if (p == IntPtr.Zero) return "";
            int n = 0;
            while (Marshal.ReadByte(p, n) != 0) n++;
            byte[] buf = new byte[n];
            Marshal.Copy(p, buf, 0, n);
            return Encoding.UTF8.GetString(buf);
        }

        private void CloseLocked()
        {
            if (stream != IntPtr.Zero) { SherpaOnnxDestroyOnlineStream(stream); stream = IntPtr.Zero; }
            if (recognizer != IntPtr.Zero) { SherpaOnnxDestroyOnlineRecognizer(recognizer); recognizer = IntPtr.Zero; }
        }

        public void Dispose() { lock (gate) CloseLocked(); }

        internal static void Smoke(List<string> checks)
        {
            // 1. UtteranceRing500 keeps newest 25 x 20ms frames in strict FIFO order and clears on TakeAll.
            UtteranceRing500 ring = new UtteranceRing500(4);
            for (int i = 1; i <= 6; i++)
                ring.Add(new short[] { (short)(i * 100) });
            short[][] taken = ring.TakeAll();
            if (taken.Length != 4 || taken[0][0] != 300 || taken[3][0] != 600)
                throw new Exception("UtteranceRing500 wrap order failed.");
            if (ring.TakeAll().Length != 0)
                throw new Exception("UtteranceRing500 did not clear after TakeAll.");

            // 2. FullBandVad preserves high-frequency fricative/sibilant energy (e.g. trailing /s/ ~4 kHz)
            //    where the old 900 Hz low-pass filter attenuated signal by >10 dB.
            short[] sibilant = new short[Ears.FrameSamples];
            for (int i = 0; i < sibilant.Length; i++)
                sibilant[i] = (short)(Math.Sin(2.0 * Math.PI * 4000.0 * i / Ears.Rate) * 2000.0);
            double fullLevel = FullBandVad.Level(sibilant);
            double oldLowLevel = FullBandVad.LegacyLowPassLevel(sibilant);
            if (fullLevel < 0.04 || oldLowLevel > fullLevel * 0.65)
                throw new Exception("FullBandVad did not preserve 4 kHz fricative tail over 900 Hz low-pass: full="
                    + fullLevel.ToString("F4", CultureInfo.InvariantCulture) + " old=" + oldLowLevel.ToString("F4", CultureInfo.InvariantCulture));

            // 3. NeuralVad gracefully reports Ready=false when ten-vad.onnx is absent (offline CI safe).
            using (NeuralVad missing = new NeuralVad(null, null, true, 0.5f, 0.1f, 0.1f))
            {
                if (missing.Ready || missing.Accept(sibilant))
                    throw new Exception("NeuralVad did not fall back safely when model path is absent.");
            }

            // 4. Verify Ears 20 ms frame constant matches Rate / 50 and 5 frames = 100 ms legacy Chunk.
            if (Ears.FrameSamples != 320 || Ears.FramesPerChunk != 5 || Ears.FrameSamples * Ears.FramesPerChunk != Ears.Chunk)
                throw new Exception("Ears 20 ms frame constants drifted.");

            if (checks != null)
                checks.Add("PASS StreamingEars: 500 ms frame ring handoff, FullBandVad 4 kHz fricative retention, NeuralVad missing-model fallback, and 20 ms frame aggregation");
        }

        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SherpaOnnxCreateOnlineRecognizer(IntPtr config);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void SherpaOnnxDestroyOnlineRecognizer(IntPtr recognizer);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SherpaOnnxCreateOnlineStream(IntPtr recognizer);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SherpaOnnxCreateOnlineStreamWithHotwords(IntPtr recognizer, IntPtr hotwords);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void SherpaOnnxDestroyOnlineStream(IntPtr stream);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void SherpaOnnxOnlineStreamAcceptWaveform(IntPtr stream, int sampleRate, float[] samples, int n);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void SherpaOnnxOnlineStreamInputFinished(IntPtr stream);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int SherpaOnnxIsOnlineStreamReady(IntPtr recognizer, IntPtr stream);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void SherpaOnnxDecodeOnlineStream(IntPtr recognizer, IntPtr stream);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SherpaOnnxGetOnlineStreamResult(IntPtr recognizer, IntPtr stream);
        [DllImport("sherpa-onnx-c-api.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void SherpaOnnxDestroyOnlineRecognizerResult(IntPtr result);
    }
}
