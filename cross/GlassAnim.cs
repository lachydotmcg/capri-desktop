using System;
using System.Collections.Generic;
using System.Drawing;

namespace CapriDesktop
{
    // Animation state tracker from app/GlassMotion.cs
    internal sealed class GlassAnim
    {
        private struct GlassSample
        {
            public double A, R, G, B;
            public GlassSample(double a, double r, double g, double b) { A = a; R = r; G = g; B = b; }
            public bool Same(GlassSample s) { return A == s.A && R == s.R && G == s.G && B == s.B; }
            public GlassSample Mix(GlassSample to, float t)
            {
                if (t == 0) return this;
                if (t == 1) return to;
                double alpha = A + (to.A - A) * t;
                if (alpha <= 0) return new GlassSample();
                double weight = A == to.A ? t : to.A * t / alpha;
                return new GlassSample(alpha, R + (to.R - R) * weight, G + (to.G - G) * weight, B + (to.B - B) * weight);
            }
            private static int Channel(double n) { return (int)Math.Max(0, Math.Min(255, Math.Floor(n + .5))); }
            public Color Colour() { return Color.FromArgb(Channel(A), Channel(R), Channel(G), Channel(B)); }
        }
        private class GlassTrack { public double Start, End = double.NegativeInfinity; public bool Listed; }
        private sealed class GlassTween : GlassTrack
        {
            public GlassSample From, To, Reverse;
            public GlassCurve Curve;
            public GlassKind Kind;
            public float Factor;
            public float Progress(double now) { return Curve.At(BeforeEnd((now - Start) / (End - Start))); }
        }
        private sealed class GlassPlay : GlassTrack { public double SampleAt, Span; public bool Stopped; }
        private readonly Dictionary<string, GlassTween> numbers = new Dictionary<string, GlassTween>(StringComparer.Ordinal);
        private readonly Dictionary<string, GlassTween> colours = new Dictionary<string, GlassTween>(StringComparer.Ordinal);
        private readonly Dictionary<string, GlassPlay> plays = new Dictionary<string, GlassPlay>(StringComparer.Ordinal);
        private readonly List<GlassTrack> active = new List<GlassTrack>();
        private GlassMotionMode mode = GlassMotion.Effective;
        private int offVersion = GlassMotion.OffVersion;
        private float speed = 1;
        public float Speed { get { return speed; } set { if (!(value >= 0) || float.IsInfinity(value)) throw new ArgumentOutOfRangeException("value"); if (value == speed) return; speed = value; foreach (GlassPlay p in plays.Values) { if (p.Stopped) continue; p.End = PlayEnd(p); Track(p); } } }
        internal const float PlayGraceMs = 100;
        private double PlayEnd(GlassPlay p) { if (speed == 0) return double.NegativeInfinity; return p.Start + (double.IsNaN(p.Span) ? PlayGraceMs : p.Span) * speed; }
        private static float BeforeEnd(double t) { return Math.Min(.99999994f, (float)t); }
        private void Track(GlassTrack track) { if (track.Listed) return; track.Listed = true; active.Add(track); }
        private double syncedAt = double.NaN;
        private void Sync(double now) { if (now == syncedAt) return; syncedAt = now; GlassMotionMode next = GlassMotion.Effective; bool stopped = offVersion != GlassMotion.OffVersion; if (next == mode && !stopped) return; offVersion = GlassMotion.OffVersion; mode = next; if (stopped) { foreach (GlassPlay p in plays.Values) { p.SampleAt = double.NaN; p.Span = p.End = double.NegativeInfinity; p.Stopped = true; } foreach (GlassTrack track in active) { track.End = double.NegativeInfinity; track.Listed = false; } active.Clear(); } else if (mode == GlassMotionMode.Reduced) { foreach (GlassTrack track in active) { GlassTween tween = track as GlassTween; if (tween != null && tween.Kind == GlassKind.Move) tween.End = double.NegativeInfinity; } } }
        public void Forget(string key) { GlassTween tween; if (numbers.TryGetValue(key, out tween)) { tween.End = double.NegativeInfinity; numbers.Remove(key); } if (colours.TryGetValue(key, out tween)) { tween.End = double.NegativeInfinity; colours.Remove(key); } GlassPlay p; if (plays.TryGetValue(key, out p)) { p.End = double.NegativeInfinity; plays.Remove(key); } }
        public void ForgetAll(string prefix) { List<string> gone = new List<string>(); foreach (string key in numbers.Keys) if (key.StartsWith(prefix, StringComparison.Ordinal)) gone.Add(key); foreach (string key in colours.Keys) if (key.StartsWith(prefix, StringComparison.Ordinal)) gone.Add(key); foreach (string key in plays.Keys) if (key.StartsWith(prefix, StringComparison.Ordinal)) gone.Add(key); foreach (string key in gone) Forget(key); }
        private GlassSample Value(Dictionary<string, GlassTween> entries, string key, GlassSample target, float ms, GlassCurve curve, GlassKind kind, double now) { Sync(now); GlassTween entry; if (!entries.TryGetValue(key, out entry)) { entries.Add(key, new GlassTween { To = target }); return target; } bool running = now < entry.End; if (!running && entry.To.Same(target)) return target; float progress = running ? entry.Progress(now) : 1; GlassSample shown = running ? entry.From.Mix(entry.To, progress) : entry.To; if (entry.To.Same(target)) { Track(entry); return shown; } if (mode == GlassMotionMode.Reduced) { ms = kind == GlassKind.Look && ms > 0 ? 120 : 0; curve = GlassEase.Linear; } if (mode == GlassMotionMode.Off || ms <= 0 || speed == 0 || shown.Same(target)) { entry.To = target; entry.End = double.NegativeInfinity; return target; } bool reversing = running && entry.Reverse.Same(target); entry.Factor = reversing ? Math.Min(1, Math.Abs(progress * entry.Factor + (1 - entry.Factor))) : 1; entry.Reverse = reversing ? entry.To : shown; entry.From = shown; entry.To = target; entry.Curve = curve; entry.Kind = kind; entry.Start = now; entry.End = now + ms * (double)speed * entry.Factor; if (entry.End <= now) return target; Track(entry); return shown.Mix(target, curve.At(0)); }
        public float Value(string key, float target, float ms, GlassCurve curve, GlassKind kind, double now) { return (float)Value(numbers, key, new GlassSample(255, target, 0, 0), ms, curve, kind, now).R; }
        public Color Value(string key, Color target, float ms, GlassCurve curve, GlassKind kind, double now) { GlassSample end = new GlassSample(target.A, target.R, target.G, target.B); GlassSample shown = Value(colours, key, end, ms, curve, kind, now); return shown.Same(end) ? target : shown.Colour(); }
        public void Play(string key, double now) { Sync(now); GlassPlay p; if (!plays.TryGetValue(key, out p)) plays.Add(key, p = new GlassPlay()); p.Start = now; p.SampleAt = p.Span = double.NaN; p.Stopped = mode == GlassMotionMode.Off; p.End = p.Stopped ? double.NegativeInfinity : PlayEnd(p); if (now < p.End) Track(p); }
        public float Run(string key, float delay, float ms, double now) { Sync(now); GlassPlay p; if (!plays.TryGetValue(key, out p)) return -1; if (p.Stopped) return 1; double length = Math.Max(0, ms); double span = delay + length; p.Span = p.SampleAt == now ? Math.Max(p.Span, span) : span; p.SampleAt = now; p.End = PlayEnd(p); if (now < p.End) Track(p); if (speed == 0) return 1; double elapsed = now - (p.Start + delay * (double)speed); if (elapsed < 0) return 0; if (elapsed >= length * speed) return 1; return BeforeEnd(elapsed / (length * speed)); }
        public bool Playing(string key, double now) { Sync(now); GlassPlay p; return plays.TryGetValue(key, out p) && !p.Stopped && now < p.End; }
        public bool Moving(double now) { Sync(now); while (active.Count != 0) { int i = active.Count - 1; if (now < active[i].End) return true; active[i].Listed = false; active.RemoveAt(i); } return false; }
        public static float Keys(float t, float[] offsets, float[] values, GlassCurve curve) { if (offsets.Length == 0 || values.Length != offsets.Length) throw new ArgumentException("Each offset needs a value."); t = Math.Max(0, Math.Min(1, t)); if (t < offsets[0]) return values[0]; for (int i = 1; i < offsets.Length; i++) { if (t >= offsets[i]) continue; float part = BeforeEnd(((double)t - offsets[i - 1]) / ((double)offsets[i] - offsets[i - 1])); return values[i - 1] + (values[i] - values[i - 1]) * curve.At(part); } return values[values.Length - 1]; }
    }
}
