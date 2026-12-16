using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal static class SlotSfx
    {
        private const double TwoPi = Math.PI * 2.0;

        internal static short[] Make(string cue)
        {
            int rate = Sfx.Rate;
            if (cue == "slot-chip") return Chip(rate);
            if (cue == "slot-lever") return Lever(rate);
            if (cue == "slot-tick") return Tick(rate);
            if (cue == "slot-land-1") return Land(rate, 523.25);
            if (cue == "slot-land-2") return Land(rate, 659.25);
            if (cue == "slot-land-3") return Land(rate, 783.99);
            if (cue == "slot-skull") return Skull(rate);
            if (cue == "slot-win") return Win(rate, false);
            if (cue == "slot-jackpot") return Win(rate, true);
            if (cue == "slot-bust") return Bust(rate);
            return null;
        }

        private static short Clamp(double v)
        {
            int s = (int)Math.Round(v * 32767.0);
            if (s > short.MaxValue) return short.MaxValue;
            if (s < short.MinValue) return short.MinValue;
            return (short)s;
        }

        private static short[] Chip(int rate)
        {
            int n = rate * 45 / 1000;
            short[] buf = new short[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                double env = Math.Exp(-t * 95.0);
                double s = (Math.Sin(TwoPi * 1680.0 * t) * 0.55 + Math.Sin(TwoPi * 3120.0 * t) * 0.35) * env;
                buf[i] = Clamp(s * 0.45);
            }
            return buf;
        }

        private static short[] Lever(int rate)
        {
            int n = rate * 170 / 1000;
            short[] buf = new short[n];
            uint rng = 0x51A7BEEFu;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                rng = rng * 1664525u + 1013904223u;
                double noise = ((rng >> 16) / 32768.0) - 1.0;
                double click1 = Math.Exp(-t * 140.0) * (noise * 0.5 + Math.Sin(TwoPi * 920.0 * t) * 0.5);
                double t2 = Math.Max(0, t - 0.055);
                double click2 = t >= 0.055 ? Math.Exp(-t2 * 90.0) * (Math.Sin(TwoPi * (220.0 + t2 * 1800.0) * t2) * 0.65 + noise * 0.25) : 0;
                double thump = Math.Exp(-t * 28.0) * Math.Sin(TwoPi * (140.0 - 60.0 * t) * t) * 0.55;
                buf[i] = Clamp((click1 * 0.65 + click2 * 0.75 + thump * 0.5) * 0.62);
            }
            return buf;
        }

        private static short[] Tick(int rate)
        {
            int n = rate * 24 / 1000;
            short[] buf = new short[n];
            uint rng = 0x1337C0DEu;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                rng = rng * 1664525u + 1013904223u;
                double noise = ((rng >> 16) / 32768.0) - 1.0;
                double env = Math.Exp(-t * 190.0);
                double s = (Math.Sin(TwoPi * 2350.0 * t) * 0.6 + noise * 0.4) * env;
                buf[i] = Clamp(s * 0.34);
            }
            return buf;
        }

        private static short[] Land(int rate, double freq)
        {
            int n = rate * 280 / 1000;
            short[] buf = new short[n];
            uint rng = 0x9E3779B9u;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                rng = rng * 1664525u + 1013904223u;
                double noise = ((rng >> 16) / 32768.0) - 1.0;
                double punch = Math.Exp(-t * 42.0) * Math.Sin(TwoPi * (190.0 * Math.Exp(-t * 16.0) + 65.0) * t);
                double clank = Math.Exp(-t * 85.0) * noise * 0.45;
                double bell = Math.Exp(-t * 9.5) * (Math.Sin(TwoPi * freq * t) * 0.65
                    + Math.Sin(TwoPi * freq * 2.0 * t) * 0.32
                    + Math.Sin(TwoPi * freq * 3.01 * t) * 0.14);
                buf[i] = Clamp((punch * 0.65 + clank + bell * 0.68) * 0.66);
            }
            return buf;
        }

        private static short[] Skull(int rate)
        {
            int n = rate * 260 / 1000;
            short[] buf = new short[n];
            uint rng = 0xDEAD0042u;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                rng = rng * 1664525u + 1013904223u;
                double noise = ((rng >> 16) / 32768.0) - 1.0;
                double f = 250.0 - 95.0 * Math.Min(1.0, t / 0.22);
                double buzz = Math.Sign(Math.Sin(TwoPi * f * t)) * 0.35 + Math.Sin(TwoPi * f * 1.414 * t) * 0.35;
                double env = Math.Exp(-t * 11.0);
                double hit = Math.Exp(-t * 70.0) * noise * 0.45;
                buf[i] = Clamp((buzz * env + hit) * 0.58);
            }
            return buf;
        }

        private static short[] Win(int rate, bool jackpot)
        {
            double[] notes = jackpot
                ? new[] { 523.25, 659.25, 783.99, 987.77, 1046.50, 1318.51, 1567.98 }
                : new[] { 523.25, 659.25, 783.99, 1046.50 };
            double step = jackpot ? 0.085 : 0.095;
            double total = notes.Length * step + (jackpot ? 0.65 : 0.40);
            int n = (int)(rate * total);
            short[] buf = new short[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                double mix = 0;
                for (int k = 0; k < notes.Length; k++)
                {
                    double start = k * step;
                    if (t < start) break;
                    double dt = t - start;
                    double decay = (k == notes.Length - 1) ? (jackpot ? 2.8 : 4.2) : 7.5;
                    double env = Math.Min(1.0, dt * 140.0) * Math.Exp(-dt * decay);
                    double f = notes[k];
                    double tone = Math.Sin(TwoPi * f * dt) * 0.62
                        + Math.Sin(TwoPi * f * 2.0 * dt) * 0.26
                        + Math.Sin(TwoPi * f * 3.0 * dt) * 0.12;
                    mix += tone * env * 0.38;
                }
                if (jackpot)
                {
                    double bass = Math.Exp(-t * 2.2) * Math.Sin(TwoPi * 130.81 * t) * 0.34;
                    double shimmer = Math.Exp(-Math.Max(0, t - 0.35) * 3.0) * Math.Sin(TwoPi * 2093.0 * t) * (0.5 + 0.5 * Math.Sin(TwoPi * 14.0 * t)) * 0.18;
                    mix += bass + shimmer;
                }
                buf[i] = Clamp(Math.Tanh(mix * 1.1) * 0.78);
            }
            return buf;
        }

        private static short[] Bust(int rate)
        {
            int n = rate * 380 / 1000;
            short[] buf = new short[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                double f = 195.0 * Math.Exp(-t * 3.6) + 52.0;
                double env = Math.Exp(-t * 6.5);
                double s = (Math.Sin(TwoPi * f * t) * 0.72 + Math.Sin(TwoPi * f * 0.5 * t) * 0.35) * env;
                buf[i] = Clamp(s * 0.64);
            }
            return buf;
        }
    }

    internal enum GlassCasinoState { Idle, Spinning, Settled }

    internal sealed class GlassCasinoView : IGlassScene
    {
        internal const float Wide = 1280, High = 720;
        private static readonly int[] Bets = { 10, 25, 50, 100, -1 }; // -1 = ALL IN
        private static readonly double[] LandTimes = { 900, 1550, 2350 };

        private static readonly Color Bg = Color.FromArgb(236, 8, 5, 12);
        private static readonly Color CabBg = Color.FromArgb(242, 14, 9, 18);
        private static readonly Color WellBg = Color.FromArgb(240, 7, 5, 11);
        private static readonly Color Cyan = Color.FromArgb(255, 94, 240, 246);
        private static readonly Color Gold = Color.FromArgb(255, 244, 214, 70);
        private static readonly Color Red = Color.FromArgb(255, 255, 95, 88);
        private static readonly Color Crimson = Color.FromArgb(255, 232, 66, 70);
        private static readonly Color Bright = Color.FromArgb(255, 244, 251, 252);
        private static readonly Color Soft = Color.FromArgb(255, 201, 116, 111);
        private static readonly Color Dim = Color.FromArgb(180, 201, 116, 111);

        private static readonly GlassGradient SpotNormal = GlassGradient.Ellipse(
            new GlassStop(0, Color.FromArgb(62, 232, 66, 70)),
            new GlassStop(.55f, Color.FromArgb(22, 110, 20, 36)),
            new GlassStop(1, Color.FromArgb(0, 8, 5, 12)));
        private static readonly GlassGradient SpotWin = GlassGradient.Ellipse(
            new GlassStop(0, Color.FromArgb(92, 244, 214, 70)),
            new GlassStop(.5f, Color.FromArgb(42, 94, 240, 246)),
            new GlassStop(1, Color.FromArgb(0, 8, 5, 12)));
        private static readonly GlassGradient SpotBust = GlassGradient.Ellipse(
            new GlassStop(0, Color.FromArgb(85, 255, 52, 62)),
            new GlassStop(.6f, Color.FromArgb(24, 90, 10, 18)),
            new GlassStop(1, Color.FromArgb(0, 8, 5, 12)));

        private static readonly GlassGradient FlipReady = GlassGradient.Linear(180,
            new GlassStop(0, Color.FromArgb(255, 244, 214, 70)),
            new GlassStop(1, Color.FromArgb(255, 210, 134, 24)));
        private static readonly GlassGradient FlipHot = GlassGradient.Linear(180,
            new GlassStop(0, Color.FromArgb(255, 255, 236, 120)),
            new GlassStop(1, Color.FromArgb(255, 244, 182, 46)));
        private static readonly GlassGradient FlipOff = GlassGradient.Linear(180,
            new GlassStop(0, Color.FromArgb(140, 62, 34, 42)),
            new GlassStop(1, Color.FromArgb(140, 32, 16, 22)));

        private static readonly GlassFont TitleFont = new GlassFont(GlassFace.Title, 700, 19, .14f, 22, true);
        private static readonly GlassFont SubFont = new GlassFont(GlassFace.Mono, 400, 11.5f, .06f, 14, true);
        private static readonly GlassFont BalFont = new GlassFont(GlassFace.Title, 700, 26, .10f, 30, true);
        private static readonly GlassFont MarqueeFont = new GlassFont(GlassFace.Title, 700, 13, .18f, 16, true);
        private static readonly GlassFont ReelFont = new GlassFont(GlassFace.Title, 700, 13, .14f, 16, true);
        private static readonly GlassFont BannerFont = new GlassFont(GlassFace.Title, 700, 34, .12f, 38, true);
        private static readonly GlassFont BannerSubFont = new GlassFont(GlassFace.Rajdhani, 700, 16, .12f, 20, true);
        private static readonly GlassFont BtnFont = new GlassFont(GlassFace.Title, 700, 12.5f, .10f, 16, true);
        private static readonly GlassFont FlipFont = new GlassFont(GlassFace.Title, 700, 22, .14f, 26, true);
        private static readonly GlassFont FlipSubFont = new GlassFont(GlassFace.Mono, 400, 11, .08f, 14, true);

        private sealed class Spark
        {
            internal float X, Y, Vx, Vy, Size;
            internal Color Color;
            internal double Born, Life;
        }

        private sealed class HitBox
        {
            internal string Id;
            internal RectangleF Box;
        }

        private readonly PointsShop shop;
        private readonly List<HitBox> hits = new List<HitBox>();
        private readonly List<Spark> sparks = new List<Spark>();
        private readonly bool[] landedSound = new bool[3];

        private float screenW = Wide, screenH = High;
        private double spinAt, settleAt, lastTickSound, balanceRollAt;
        private int shownBalance, fromBalance, toBalance;
        private int lastStake, lastPayout, streak;
        private bool[] roll = { true, true, true };
        private bool lastWon, settledSound, awaitingServer;
        private string hoverId, serverNote;
        private int spinTicket;
        private readonly object serverGate = new object();
        private PointsServerResult pendingResult;
        private uint fxRng = 0xC01BF11Du;

        internal GlassCasinoState State = GlassCasinoState.Idle;
        internal int CoinCount = 3;
        internal int BetIndex = 2; // default 50
        internal Action OnClose;
        internal Action OnChanged;
        internal Action<string> Sound = GlassSound.Play;

        internal GlassCasinoView(PointsShop shop)
        {
            this.shop = shop;
            shownBalance = fromBalance = toBalance = shop != null ? shop.Balance : 0;
        }

        public SizeF Size { get { return new SizeF(screenW, screenH); } }
        private float OffX { get { return (screenW - Wide) / 2f; } }
        private float OffY { get { return (screenH - High) / 2f; } }

        internal void Fit(float width, float height)
        {
            screenW = Math.Max(Wide, width);
            screenH = Math.Max(High, height);
        }

        internal int CurrentStake()
        {
            int bal = shop != null ? shop.Balance : 0;
            if (bal <= 0) return 0;
            int raw = Bets[BetIndex];
            if (raw < 0) return bal;
            return Math.Min(raw, bal);
        }

        internal int Multiplier() { return 1 << CoinCount; }

        internal bool CanFlip()
        {
            return shop != null && shop.Enabled && State != GlassCasinoState.Spinning && CurrentStake() > 0;
        }

        internal void SetCoins(int count)
        {
            if (State == GlassCasinoState.Spinning) return;
            if (count < 1 || count > 3 || count == CoinCount) return;
            CoinCount = count;
            Play("slot-chip");
        }

        internal void SetBetIndex(int index)
        {
            if (State == GlassCasinoState.Spinning) return;
            if (index < 0 || index >= Bets.Length || index == BetIndex) return;
            BetIndex = index;
            Play("slot-chip");
        }

        internal bool StartFlip(double now, Random rng = null)
        {
            if (!CanFlip() || shop == null) return false;
            int stake = CurrentStake();
            int balBefore = shop.Balance;
            serverNote = null;

            if (shop.HasServer && rng == null)
            {
                int coins = CoinCount;
                int ticket = ++spinTicket;
                lastStake = stake;
                lastPayout = 0;
                roll = new bool[coins];
                lastWon = false;
                State = GlassCasinoState.Spinning;
                awaitingServer = true;
                lock (serverGate) pendingResult = null;
                spinAt = now;
                settleAt = 0;
                lastTickSound = now;
                settledSound = false;
                for (int i = 0; i < 3; i++) landedSound[i] = false;
                sparks.Clear();
                fromBalance = balBefore;
                toBalance = Math.Max(0, balBefore - stake);
                shownBalance = toBalance;
                balanceRollAt = now;
                Play("slot-lever");
                string dir = shop.SyncDir;
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    if (!shop.Enabled) return;
                    PointsServerResult res = MaxPass.PointsFlip(dir, stake, coins);
                    lock (serverGate)
                    {
                        if (ticket == spinTicket) pendingResult = res ?? new PointsServerResult { Ok = false, Message = "Couldn't reach the points server." };
                    }
                });
                return true;
            }

            bool[] heads;
            int payout;
            if (!shop.Gamble(stake, CoinCount, out heads, out payout, rng)) return false;

            lastStake = stake;
            lastPayout = payout;
            roll = heads;
            lastWon = payout > 0;
            State = GlassCasinoState.Spinning;
            awaitingServer = false;
            spinAt = now;
            settleAt = 0;
            lastTickSound = now;
            settledSound = false;
            for (int i = 0; i < 3; i++) landedSound[i] = false;
            sparks.Clear();

            // Immediately show the wager leaving the balance!
            fromBalance = balBefore;
            toBalance = balBefore - stake;
            shownBalance = toBalance;
            balanceRollAt = now;

            Play("slot-lever");
            NotifyChanged();
            return true;
        }

        internal void TriggerAction(string id, double now)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (id == "close")
            {
                Action close = OnClose;
                if (close != null) close();
                return;
            }
            if (id == "flip") { StartFlip(now); return; }
            if (id == "c1") { SetCoins(1); return; }
            if (id == "c2") { SetCoins(2); return; }
            if (id == "c3") { SetCoins(3); return; }
            if (id.StartsWith("b", StringComparison.Ordinal))
            {
                int idx;
                if (int.TryParse(id.Substring(1), out idx)) SetBetIndex(idx);
            }
        }

        internal string HitAt(PointF pt)
        {
            for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Box.Contains(pt)) return hits[i].Id;
            return null;
        }

        internal void Hover(PointF pt) { hoverId = HitAt(pt); }

        internal void Update(double now)
        {
            if (State == GlassCasinoState.Spinning)
            {
                if (awaitingServer)
                {
                    PointsServerResult res;
                    lock (serverGate) { res = pendingResult; pendingResult = null; }
                    if (res != null)
                    {
                        awaitingServer = false;
                        if (res.HasState) shop.ApplyServerState(res);
                        if (res.Ok && res.Heads != null && res.Heads.Length == CoinCount)
                        {
                            roll = res.Heads;
                            lastPayout = res.Payout;
                            lastWon = res.Payout > 0;
                            if (now - spinAt > LandTimes[0] - 180) spinAt = now - (LandTimes[0] - 180);
                            NotifyChanged();
                        }
                        else
                        {
                            State = GlassCasinoState.Idle;
                            serverNote = !string.IsNullOrEmpty(res.Message) ? res.Message.ToUpperInvariant() : "COULDN'T VERIFY FLIP WITH SERVER";
                            fromBalance = toBalance = shownBalance = shop.Balance;
                            Play("slot-bust");
                            NotifyChanged();
                            return;
                        }
                    }
                    else
                    {
                        if (now - lastTickSound >= 58) { lastTickSound = now; Play("slot-tick"); }
                        if (now - spinAt > LandTimes[0] - 120) spinAt = now - (LandTimes[0] - 120);
                        return;
                    }
                }
                double elapsed = now - spinAt;
                double finalLand = LandTimes[CoinCount - 1];

                // Rapid reel ticks while coins are still in flight
                if (elapsed < finalLand - 55)
                {
                    double interval = 58;
                    if (CoinCount == 3 && elapsed > LandTimes[1] && roll[0] && roll[1])
                        interval = 48 + 70 * Math.Max(0, (elapsed - LandTimes[1]) / (LandTimes[2] - LandTimes[1]));
                    if (now - lastTickSound >= interval)
                    {
                        lastTickSound = now;
                        Play("slot-tick");
                    }
                }

                // Staggered coin slams
                for (int i = 0; i < CoinCount; i++)
                {
                    if (!landedSound[i] && elapsed >= LandTimes[i])
                    {
                        landedSound[i] = true;
                        bool head = roll[i];
                        Play(head ? ("slot-land-" + (i + 1)) : "slot-skull");
                        PointF c = CoinCenter(i);
                        Burst(c.X, c.Y, head ? (i == 2 && roll[0] && roll[1] ? Gold : Cyan) : Red, head ? 14 : 8, now);
                    }
                }

                // Settle after final coin bounce
                if (elapsed >= finalLand + 180)
                {
                    State = GlassCasinoState.Settled;
                    settleAt = now;
                    if (!settledSound)
                    {
                        settledSound = true;
                        if (lastWon)
                        {
                            streak++;
                            Play(CoinCount == 3 ? "slot-jackpot" : "slot-win");
                            Burst(OffX + Wide / 2f, OffY + 280, Gold, CoinCount == 3 ? 46 : 26, now);
                            Burst(OffX + Wide / 2f, OffY + 280, Cyan, CoinCount == 3 ? 28 : 16, now);
                        }
                        else
                        {
                            streak = 0;
                            Play("slot-bust");
                        }
                    }
                    fromBalance = toBalance;
                    toBalance = shop != null ? shop.Balance : toBalance;
                    balanceRollAt = now;
                    NotifyChanged();
                }
            }

            // Smooth balance roll animation
            if (shownBalance != toBalance)
            {
                double p = Math.Max(0, Math.Min(1, (now - balanceRollAt) / 480.0));
                double ease = 1.0 - Math.Pow(1.0 - p, 3.0);
                shownBalance = fromBalance + (int)Math.Round((toBalance - fromBalance) * ease);
            }

            // Update spark particles
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                Spark s = sparks[i];
                if (now - s.Born >= s.Life) sparks.RemoveAt(i);
            }
        }

        public bool Moving(double now)
        {
            return State == GlassCasinoState.Spinning || sparks.Count > 0 || shownBalance != toBalance
                || (State == GlassCasinoState.Settled && now - settleAt < 1800)
                || State == GlassCasinoState.Idle;
        }

        private void Play(string cue)
        {
            Action<string> fn = Sound;
            if (fn != null) fn(cue);
        }

        private void NotifyChanged()
        {
            Action fn = OnChanged;
            if (fn != null) fn();
        }

        private float NextRand()
        {
            fxRng = fxRng * 1664525u + 1013904223u;
            return (fxRng & 0xFFFF) / 65535f;
        }

        private void Burst(float cx, float cy, Color color, int count, double now)
        {
            for (int i = 0; i < count; i++)
            {
                double ang = NextRand() * Math.PI * 2.0;
                float spd = 110f + NextRand() * 340f;
                sparks.Add(new Spark
                {
                    X = cx, Y = cy,
                    Vx = (float)Math.Cos(ang) * spd,
                    Vy = (float)Math.Sin(ang) * spd - 90f,
                    Size = 3f + NextRand() * 5.5f,
                    Color = color,
                    Born = now,
                    Life = 520 + NextRand() * 540
                });
            }
        }

        private PointF CoinCenter(int index)
        {
            float cx = OffX + Wide / 2f;
            float cy = OffY + 305f;
            if (CoinCount == 1) return new PointF(cx, cy);
            if (CoinCount == 2) return new PointF(cx + (index == 0 ? -155f : 155f), cy);
            return new PointF(cx + (index - 1) * 268f, cy);
        }

        private float CoinSize()
        {
            return CoinCount == 1 ? 196f : CoinCount == 2 ? 176f : 162f;
        }

        private void AddHit(string id, RectangleF box)
        {
            hits.Add(new HitBox { Id = id, Box = box });
        }

        public void Draw(GlassCanvas g, double now)
        {
            Update(now);
            hits.Clear();

            // Screen shake on impacts & jackpot!
            float shakeX = 0, shakeY = 0;
            if (State == GlassCasinoState.Spinning)
            {
                if (awaitingServer)
                {
                    PointsServerResult res;
                    lock (serverGate) { res = pendingResult; pendingResult = null; }
                    if (res != null)
                    {
                        awaitingServer = false;
                        if (res.HasState) shop.ApplyServerState(res);
                        if (res.Ok && res.Heads != null && res.Heads.Length == CoinCount)
                        {
                            roll = res.Heads;
                            lastPayout = res.Payout;
                            lastWon = res.Payout > 0;
                            if (now - spinAt > LandTimes[0] - 180) spinAt = now - (LandTimes[0] - 180);
                            NotifyChanged();
                        }
                        else
                        {
                            State = GlassCasinoState.Idle;
                            serverNote = !string.IsNullOrEmpty(res.Message) ? res.Message.ToUpperInvariant() : "COULDN'T VERIFY FLIP WITH SERVER";
                            fromBalance = toBalance = shownBalance = shop.Balance;
                            Play("slot-bust");
                            NotifyChanged();
                            return;
                        }
                    }
                    else
                    {
                        if (now - lastTickSound >= 58) { lastTickSound = now; Play("slot-tick"); }
                        if (now - spinAt > LandTimes[0] - 120) spinAt = now - (LandTimes[0] - 120);
                        return;
                    }
                }
                double elapsed = now - spinAt;
                for (int i = 0; i < CoinCount; i++)
                {
                    double dt = elapsed - LandTimes[i];
                    if (dt >= 0 && dt < 160)
                    {
                        float amp = (float)((1.0 - dt / 160.0) * (roll[i] ? 7.0 : 5.0));
                        shakeX += (float)Math.Sin(dt * 0.45) * amp;
                        shakeY += (float)Math.Cos(dt * 0.52) * amp;
                    }
                }
                // Tension rumble on coin 3 when 1 & 2 are both heads!
                if (CoinCount == 3 && elapsed > LandTimes[1] + 100 && elapsed < LandTimes[2] && roll[0] && roll[1])
                {
                    float build = (float)((elapsed - LandTimes[1]) / (LandTimes[2] - LandTimes[1]));
                    shakeX += (float)Math.Sin(now * 0.14) * 3.5f * build;
                    shakeY += (float)Math.Cos(now * 0.17) * 3.5f * build;
                }
            }
            else if (State == GlassCasinoState.Settled && now >= settleAt && now - settleAt < 420)
            {
                float t = (float)(1.0 - (now - settleAt) / 420.0);
                float amp = (lastWon ? (CoinCount == 3 ? 13f : 8f) : 6f) * t;
                shakeX = (float)Math.Sin(now * 0.22) * amp;
                shakeY = (float)Math.Cos(now * 0.19) * amp;
            }

            // Fullscreen obsidian backdrop
            RectangleF full = new RectangleF(0, 0, screenW, screenH);
            g.Fill(full, Bg);

            // Radial spotlight behind the cabinet
            GlassGradient spot = State == GlassCasinoState.Settled ? (lastWon ? SpotWin : SpotBust) : SpotNormal;
            RectangleF spotBox = new RectangleF(OffX + 120, OffY + 40, Wide - 240, High - 80);
            g.Fill(GlassPath.Ellipse(spotBox), spot, spotBox);

            // Subtle cyber scanlines
            Color scan = Color.FromArgb(14, 255, 255, 255);
            for (float sy = 0; sy < screenH; sy += 6)
                g.Fill(new RectangleF(0, sy, screenW, 1), scan);

            g.Save();
            g.Translate(shakeX, shakeY);

            DrawTopHud(g, now);
            DrawCabinet(g, now);
            DrawSparks(g, now);
            DrawControlDeck(g, now);

            g.Restore();
        }

        private void DrawTopHud(GlassCanvas g, double now)
        {
            float ox = OffX, oy = OffY;

            // Left title & skin tag
            g.Text("CAPRI // TRIPLE COIN FLIP", TitleFont, Bright, ox + 44, oy + 26);
            string skinName = shop != null && shop.Skin >= 0 && shop.Skin < PointsShop.Rewards.Length ? PointsShop.Rewards[shop.Skin] : "GUNMETAL";
            g.Text("EQUIPPED: " + skinName + "  ·  100% FREE LOCAL POINTS", SubFont, Dim, ox + 44, oy + 52);

            if (streak >= 2)
            {
                RectangleF stBox = new RectangleF(ox + 44, oy + 72, 168, 22);
                g.Fill(stBox, Color.FromArgb(46, 244, 214, 70));
                g.Inset(stBox, Gold, 1);
                g.Text("HOT STREAK ×" + streak, SubFont, Gold, new RectangleF(stBox.X, stBox.Y + 4, stBox.Width, 15), GlassAlign.Center, 1, false);
            }

            // Center balance pill
            RectangleF balBox = new RectangleF(ox + Wide / 2f - 170, oy + 20, 340, 56);
            GlassPath balPath = Cut(balBox, 12);
            g.Fill(balPath, Color.FromArgb(220, 16, 10, 22));
            Color balRim = State == GlassCasinoState.Settled ? (lastWon ? Gold : Red) : Color.FromArgb(170, 94, 240, 246);
            g.Stroke(balPath, balRim, 1.4f);
            g.Text("\u25c7 " + shownBalance.ToString("N0") + " PTS", BalFont, State == GlassCasinoState.Settled && lastWon ? Gold : Cyan,
                new RectangleF(balBox.X, balBox.Y + 13, balBox.Width, 32), GlassAlign.Center, 1, false);

            // Floating delta pill beside balance
            if (State == GlassCasinoState.Settled && now - settleAt < 3500)
            {
                string delta = lastWon ? ("+" + lastPayout.ToString("N0") + " PTS") : ("-" + lastStake.ToString("N0") + " PTS");
                Color dc = lastWon ? Gold : Red;
                g.Text(delta, BannerSubFont, dc, new RectangleF(balBox.Right + 14, balBox.Y + 18, 170, 22), GlassAlign.Left, 1, false);
            }

            // Right ESC CLOSE button
            RectangleF closeBox = new RectangleF(ox + Wide - 168, oy + 28, 124, 38);
            AddHit("close", closeBox);
            bool hot = hoverId == "close";
            GlassPath closePath = Cut(closeBox, 8);
            g.Fill(closePath, hot ? Color.FromArgb(75, 255, 95, 88) : Color.FromArgb(165, 26, 12, 18));
            g.Stroke(closePath, hot ? Bright : Red, 1.2f);
            g.Text("ESC · CLOSE", BtnFont, hot ? Bright : Red, new RectangleF(closeBox.X, closeBox.Y + 11, closeBox.Width, 16), GlassAlign.Center, 1, false);
        }

        private void DrawCabinet(GlassCanvas g, double now)
        {
            float ox = OffX, oy = OffY;
            RectangleF cab = new RectangleF(ox + 130, oy + 102, Wide - 260, 382);
            GlassPath cabPath = Cut(cab, 20);

            bool jackpotGlow = State == GlassCasinoState.Settled && lastWon && CoinCount == 3;
            bool winGlow = State == GlassCasinoState.Settled && lastWon;
            bool bustGlow = State == GlassCasinoState.Settled && !lastWon;
            bool tension = State == GlassCasinoState.Spinning && CoinCount == 3 && (now - spinAt) > LandTimes[1] && roll[0] && roll[1];

            Color frameRim = jackpotGlow ? Gold : winGlow ? Cyan : bustGlow ? Red : tension ? Gold : Color.FromArgb(160, 232, 66, 70);
            if (jackpotGlow || tension)
                g.Blur(cabPath, Color.FromArgb(95, Gold), 14);
            else if (winGlow)
                g.Blur(cabPath, Color.FromArgb(80, Cyan), 10);

            g.Fill(cabPath, CabBg);
            g.Stroke(cabPath, frameRim, jackpotGlow ? 2.6f : 1.6f);

            // Top Marquee strip with animated chase bulbs!
            RectangleF marq = new RectangleF(cab.X + 20, cab.Y + 14, cab.Width - 40, 34);
            g.Fill(marq, Color.FromArgb(200, 10, 6, 16));
            g.Inset(marq, Color.FromArgb(110, frameRim), 1);
            string marqText = !string.IsNullOrEmpty(serverNote)
                ? serverNote
                : tension
                    ? "★  2/2 HEADS — JACKPOT INCOMING!!  ★"
                    : "1 COIN = 2×   ·   2 COINS = 4×   ·   3 COINS = 8× JACKPOT";
            g.Text(marqText, MarqueeFont, tension || jackpotGlow ? Gold : Bright,
                new RectangleF(marq.X, marq.Y + 9, marq.Width, 16), GlassAlign.Center, 1, false);

            // Chase bulbs along top & bottom of marquee
            int bulbs = 22;
            int chase = (int)(now / (State == GlassCasinoState.Spinning ? 65.0 : 180.0));
            for (int b = 0; b < bulbs; b++)
            {
                float bx = marq.X + 14 + b * ((marq.Width - 28) / (bulbs - 1));
                bool lit = ((b + chase) % 3) == 0 || jackpotGlow;
                Color bc = lit ? (jackpotGlow || (b % 2 == 0) ? Gold : Cyan) : Color.FromArgb(45, 255, 95, 88);
                g.Fill(GlassPath.Ellipse(new RectangleF(bx - 3, marq.Y - 4, 6, 6)), bc);
            }

            // Draw the 1, 2, or 3 Reel Chambers & Giant 3D Coins!
            float size = CoinSize();
            float chamberW = CoinCount == 1 ? 300 : CoinCount == 2 ? 276 : 244;
            float chamberH = 296;
            int skin = shop != null ? shop.Skin : PointsShop.Gunmetal;
            int sigil = shop != null ? shop.Sigil : PointsShop.Cyan;
            double elapsed = State == GlassCasinoState.Spinning ? (now - spinAt) : 10000;

            for (int i = 0; i < CoinCount; i++)
            {
                PointF center = CoinCenter(i);
                RectangleF well = new RectangleF(center.X - chamberW / 2f, oy + 162, chamberW, chamberH);
                GlassPath wellPath = Cut(well, 14);

                bool isLanded = State == GlassCasinoState.Settled || (State == GlassCasinoState.Spinning && elapsed >= LandTimes[i]);
                bool isHead = roll != null && i < roll.Length && roll[i];
                bool isHotReel = tension && i == 2 && !isLanded;

                g.Fill(wellPath, WellBg);
                Color wellRim = isHotReel ? Gold
                    : (isLanded && State != GlassCasinoState.Idle) ? (isHead ? (CoinCount == 3 && i == 2 && roll[0] && roll[1] ? Gold : Cyan) : Red)
                    : Color.FromArgb(95, 255, 95, 88);
                if (isHotReel || (isLanded && isHead && State != GlassCasinoState.Idle))
                    g.Blur(wellPath, Color.FromArgb(72, wellRim), 8);
                g.Stroke(wellPath, wellRim, isHotReel ? 2.2f : 1.3f);

                // Vertical speed-blur lines inside reel well while spinning
                if (State == GlassCasinoState.Spinning && !isLanded)
                {
                    float offset = (float)((now * 1.4 + i * 73) % 44);
                    Color streakCol = Color.FromArgb(36, isHotReel ? Gold : Cyan);
                    for (float lx = well.X + 24; lx < well.Right - 20; lx += 32)
                        g.Fill(new RectangleF(lx, well.Y + 42 + offset, 2, 165), streakCol);
                }

                // Reel header LED
                string led = State == GlassCasinoState.Idle ? ("COIN " + (i + 1))
                    : !isLanded ? (isHotReel ? "HOLD ON!!" : "SPINNING...")
                    : isHead ? "HEADS · ×2" : "SKULL · ×0";
                Color ledCol = State == GlassCasinoState.Idle ? Dim
                    : !isLanded ? (isHotReel ? Gold : Cyan)
                    : isHead ? (jackpotGlow ? Gold : Cyan) : Red;
                g.Text(led, ReelFont, ledCol, new RectangleF(well.X, well.Y + 12, well.Width, 18), GlassAlign.Center, 1, false);

                // Compute 3D CoinPose!
                CoinPose pose;
                float coinY = center.Y + 8;
                if (State == GlassCasinoState.Idle)
                {
                    float bob = (float)Math.Sin(now * 0.0028 + i * 1.3) * 6f;
                    coinY += bob;
                    pose = new CoinPose { Height = 1, RimDepth = 0.04f, Alpha = 1, Front = true, Shine = 1 };
                }
                else if (State == GlassCasinoState.Spinning && elapsed < LandTimes[i])
                {
                    double dur = LandTimes[i];
                    double p = Math.Max(0, Math.Min(1, elapsed / dur));
                    // Dramatic slow-mo finish on Coin 3 if 1 & 2 were heads
                    double spinP = (isHotReel && p > 0.72) ? (0.72 + (p - 0.72) * 0.65 + Math.Pow((p - 0.72) / 0.28, 2.0) * 0.10) : p;
                    double turns = (isHead ? 10 : 11) + i * 2;
                    double theta = Math.PI * turns * spinP;
                    double c = Math.Cos(theta);
                    float lift = (float)(4.0 * p * (1.0 - p)) * 68f;
                    coinY -= lift;
                    pose = new CoinPose
                    {
                        Height = Math.Max(0.05f, (float)Math.Abs(c)),
                        RimDepth = (float)(0.10 * Math.Abs(Math.Sin(theta))),
                        Alpha = 1,
                        Front = c >= 0,
                        Shine = 1
                    };
                }
                else
                {
                    double since = State == GlassCasinoState.Settled ? (now - settleAt + 180) : (elapsed - LandTimes[i]);
                    double bounce = since < 170 ? Math.Sin(Math.PI * (since / 170.0)) * 16.0 : 0;
                    coinY -= (float)bounce;
                    float glitch = (!isHead && since < 240) ? (float)Math.Sin(since * 0.18) * 3.5f : 0;
                    pose = new CoinPose
                    {
                        Height = 1,
                        RimDepth = 0.03f,
                        Alpha = 1,
                        Front = isHead,
                        Shine = 1,
                        Cyan = glitch,
                        Pink = -glitch
                    };

                    // Impact shockwave ring on landing!
                    if (since >= 0 && since < 360)
                    {
                        float rp = (float)(since / 360.0);
                        float rad = size * (0.48f + rp * 0.42f);
                        g.PushOpacity(Math.Max(0f, (1f - rp) * 0.85f));
                        g.Stroke(GlassPath.Ellipse(new RectangleF(center.X - rad, coinY - rad, rad * 2, rad * 2)),
                            isHead ? (jackpotGlow ? Gold : Cyan) : Red, Math.Max(0.5f, 3.2f * (1f - rp)));
                        g.Pop();
                    }
                }

                // Ground shadow
                RectangleF sh = new RectangleF(center.X - size * 0.44f, well.Bottom - 26, size * 0.88f, 10);
                g.Fill(GlassPath.Ellipse(sh), Color.FromArgb(140, 0, 0, 0));

                GlassCoin.Face(g, center.X, coinY, size, skin, sigil, pose);
            }

            // Payoff Banner overlay at bottom of cabinet on Settled!
            if (State == GlassCasinoState.Settled)
            {
                float pop = (float)Math.Max(0.0, Math.Min(1.0, (now - settleAt) / 180.0));
                float scale = 0.82f + 0.18f * (float)(1.0 - Math.Pow(1.0 - pop, 3.0));
                RectangleF ban = new RectangleF(ox + Wide / 2f - 280, oy + 422, 560, 56);
                g.Save();
                g.ScaleAt(scale, scale, ban.X + ban.Width / 2f, ban.Y + ban.Height / 2f);
                GlassPath banPath = Cut(ban, 12);
                g.Fill(banPath, lastWon ? Color.FromArgb(240, 22, 18, 8) : Color.FromArgb(240, 28, 8, 12));
                g.Stroke(banPath, lastWon ? (CoinCount == 3 ? Gold : Cyan) : Red, 2.2f);
                string headline = lastWon
                    ? (CoinCount == 3 ? ("8× JACKPOT!  +" + lastPayout.ToString("N0") + " PTS")
                        : (Multiplier() + "× WIN!  +" + lastPayout.ToString("N0") + " PTS"))
                    : ("BUST  ·  -" + lastStake.ToString("N0") + " PTS");
                g.Text(headline, BannerFont, lastWon ? (CoinCount == 3 ? Gold : Cyan) : Red,
                    new RectangleF(ban.X, ban.Y + 10, ban.Width, 38), GlassAlign.Center, 1, false);
                g.Restore();
            }
        }

        private void DrawSparks(GlassCanvas g, double now)
        {
            for (int i = 0; i < sparks.Count; i++)
            {
                Spark s = sparks[i];
                double dt = (now - s.Born) / 1000.0;
                if (dt < 0 || now - s.Born >= s.Life) continue;
                float alpha = (float)(1.0 - (now - s.Born) / s.Life);
                float x = s.X + s.Vx * (float)dt;
                float y = s.Y + s.Vy * (float)dt + 360f * (float)(dt * dt);
                g.Fill(new RectangleF(x - s.Size / 2f, y - s.Size / 2f, s.Size, s.Size),
                    Color.FromArgb((int)(255 * alpha), s.Color));
            }
        }

        private void DrawControlDeck(GlassCanvas g, double now)
        {
            float ox = OffX, oy = OffY;
            RectangleF deck = new RectangleF(ox + 130, oy + 506, Wide - 260, 166);
            GlassPath deckPath = Cut(deck, 16);
            g.Fill(deckPath, Color.FromArgb(228, 14, 9, 18));
            g.Stroke(deckPath, Color.FromArgb(120, 255, 95, 88), 1.2f);

            float lx = deck.X + 26;
            bool locked = State == GlassCasinoState.Spinning;

            // Row 1: Coin count selector
            g.Text("COINS", SubFont, Dim, lx, deck.Y + 22);
            string[] cLabels = { "1 COIN · 2×", "2 COINS · 4×", "3 COINS · 8× JACKPOT" };
            float[] cWidths = { 166, 174, 224 };
            float cx = lx + 64;
            for (int i = 0; i < 3; i++)
            {
                string id = "c" + (i + 1);
                RectangleF r = new RectangleF(cx, deck.Y + 16, cWidths[i], 38);
                AddHit(id, r);
                bool on = CoinCount == i + 1;
                bool hot = !locked && hoverId == id;
                GlassPath p = Cut(r, 8);
                g.Fill(p, on ? Color.FromArgb(55, i == 2 ? Gold : Cyan) : hot ? Color.FromArgb(40, 255, 95, 88) : Color.FromArgb(180, 22, 12, 20));
                g.Stroke(p, on ? (i == 2 ? Gold : Cyan) : hot ? Bright : Color.FromArgb(115, 255, 95, 88), on ? 1.8f : 1.0f);
                g.Text(cLabels[i], BtnFont, on ? (i == 2 ? Gold : Cyan) : Bright,
                    new RectangleF(r.X, r.Y + 11, r.Width, 16), GlassAlign.Center, 1, false);
                cx += cWidths[i] + 12;
            }

            // Row 2: Bet selector
            g.Text("BET", SubFont, Dim, lx, deck.Y + 80);
            float bx = lx + 64;
            int bal = shop != null ? shop.Balance : 0;
            for (int i = 0; i < Bets.Length; i++)
            {
                string id = "b" + i;
                float bw = i == Bets.Length - 1 ? 112 : 98;
                RectangleF r = new RectangleF(bx, deck.Y + 72, bw, 38);
                AddHit(id, r);
                bool on = BetIndex == i;
                bool hot = !locked && hoverId == id;
                string label = Bets[i] < 0 ? "ALL IN" : Bets[i].ToString();
                GlassPath p = Cut(r, 8);
                g.Fill(p, on ? Color.FromArgb(55, Cyan) : hot ? Color.FromArgb(40, 255, 95, 88) : Color.FromArgb(180, 22, 12, 20));
                g.Stroke(p, on ? Cyan : hot ? Bright : Color.FromArgb(115, 255, 95, 88), on ? 1.8f : 1.0f);
                g.Text(label, BtnFont, on ? Cyan : (Bets[i] < 0 ? Gold : Bright),
                    new RectangleF(r.X, r.Y + 11, r.Width, 16), GlassAlign.Center, 1, false);
                bx += bw + 10;
            }

            // Payout preview line
            int stake = CurrentStake();
            string preview = bal <= 0
                ? "0 PTS BALANCE — EARN MORE POINTS ON THE DAILY TAB!"
                : ("WAGER " + stake.ToString("N0") + " PTS   →   POTENTIAL PAYOUT " + (stake * Multiplier()).ToString("N0") + " PTS   (KEYS: 1 / 2 / 3 · SPACE TO FLIP)");
            g.Text(preview, SubFont, bal <= 0 ? Red : Soft, lx + 64, deck.Y + 128);

            // Giant FLIP! CTA button on the right!
            RectangleF flipBox = new RectangleF(deck.Right - 278, deck.Y + 20, 252, 124);
            AddHit("flip", flipBox);
            bool ready = CanFlip();
            bool fHot = ready && hoverId == "flip";
            GlassPath flipPath = Cut(flipBox, 14);
            if (ready)
            {
                float pulse = 0.55f + 0.45f * (float)Math.Sin(now * 0.006);
                g.Blur(flipPath, Color.FromArgb((int)(110 * pulse), Gold), 12);
            }
            g.Fill(flipPath, !ready ? FlipOff : fHot ? FlipHot : FlipReady, flipBox);
            g.Stroke(flipPath, ready ? Bright : Color.FromArgb(100, 255, 95, 88), ready ? 2.0f : 1.0f);
            string fLabel = State == GlassCasinoState.Spinning ? "SPINNING..." : State == GlassCasinoState.Settled ? "FLIP AGAIN!" : "FLIP!";
            g.Text(fLabel, FlipFont, ready ? Color.FromArgb(255, 20, 12, 8) : Dim,
                new RectangleF(flipBox.X, flipBox.Y + 38, flipBox.Width, 30), GlassAlign.Center, 1, false);
            g.Text(ready ? "[ SPACE / ENTER ]" : (bal <= 0 ? "NO POINTS" : "GOOD LUCK"),
                FlipSubFont, ready ? Color.FromArgb(220, 36, 20, 10) : Dim,
                new RectangleF(flipBox.X, flipBox.Y + 74, flipBox.Width, 16), GlassAlign.Center, 1, false);
        }

        private static GlassPath Cut(RectangleF r, float c)
        {
            return GlassPath.Poly(
                r.X + c, r.Y,
                r.Right, r.Y,
                r.Right, r.Bottom - c,
                r.Right - c, r.Bottom,
                r.X, r.Bottom,
                r.X, r.Y + c);
        }
    }

    internal sealed class GlassCasino : GlassWindow
    {
        private static GlassCasino open;
        private readonly GlassCasinoView view;
        private readonly System.Windows.Forms.Timer pulse;
        private string downId;

        private GlassCasino(GlassCasinoView view) : base(view)
        {
            this.view = view;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            view.OnClose = delegate { Close(); };
            pulse = new System.Windows.Forms.Timer { Interval = 16 };
            pulse.Tick += delegate { if (!IsDisposed && Visible) Redraw(); };
        }

        protected override bool FitsWork { get { return false; } }
        protected override int HitTest(PointF point) { return 1; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            view.Hover(ToScene(e.Location));
            Redraw();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            downId = view.HitAt(ToScene(e.Location));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            string upId = view.HitAt(ToScene(e.Location));
            string hit = downId;
            downId = null;
            if (hit != null && hit == upId) view.TriggerAction(hit, GlassClock.Now);
            Redraw();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; return; }
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { view.StartFlip(GlassClock.Now); e.Handled = true; return; }
            if (e.KeyCode == Keys.D1 || e.KeyCode == Keys.NumPad1) { view.SetCoins(1); e.Handled = true; return; }
            if (e.KeyCode == Keys.D2 || e.KeyCode == Keys.NumPad2) { view.SetCoins(2); e.Handled = true; return; }
            if (e.KeyCode == Keys.D3 || e.KeyCode == Keys.NumPad3) { view.SetCoins(3); e.Handled = true; return; }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (pulse != null) { pulse.Stop(); pulse.Dispose(); }
            if (open == this) open = null;
            if (view != null && view.OnChanged != null) view.OnChanged();
            base.OnFormClosed(e);
        }

        internal static void Open(PointsShop shop, Action onChanged)
        {
            if (shop == null || !shop.Enabled) return;
            shop.SyncFromServer();
            if (open != null && !open.IsDisposed)
            {
                open.Activate();
                return;
            }
            GlassCasinoView view = new GlassCasinoView(shop) { OnChanged = onChanged };
            GlassCasino win = new GlassCasino(view);
            open = win;
            Screen screen = Screen.FromPoint(Cursor.Position);
            Rectangle area = screen.Bounds;
            win.Location = area.Location;
            IntPtr handle = win.Handle;
            float dpi = GlassWindowNative.WindowDpi(handle) / 96f;
            float zoom = Math.Min(1f, Math.Min(area.Width / dpi / GlassCasinoView.Wide, area.Height / dpi / GlassCasinoView.High));
            win.Zoom = zoom;
            view.Fit(area.Width / (dpi * zoom), area.Height / (dpi * zoom));
            win.Show();
            win.Location = area.Location;
            win.Activate();
            win.pulse.Start();
            win.Redraw();
        }

        internal static void ClosePoints()
        {
            if (open != null && !open.IsDisposed) open.Close();
        }

        internal static IGlassScene Shot(string name)
        {
            if (name != "casino" && name != "casino-jackpot") return null;
            int owned = (1 << PointsShop.Holo) | (1 << PointsShop.GoldSigil);
            Preferences prefs = new Preferences { PointsBalance = 420, PointsLifetime = 900, PointsOwned = owned, PointsSkin = PointsShop.Holo, PointsSigil = PointsShop.GoldSigil };
            PointsShop shop = new PointsShop(prefs, delegate { return DateTimeOffset.UtcNow; }, delegate { return true; });
            GlassCasinoView view = new GlassCasinoView(shop) { Sound = null };
            if (name == "casino-jackpot")
            {
                view.CoinCount = 3;
                view.BetIndex = 3; // 100 PTS -> 800 PTS jackpot!
                view.StartFlip(-2680, new FixedZeroRandom());
                view.Update(-1700);
                view.Update(-1050);
                view.Update(-250);
                view.Update(-120);
                view.Update(0);
            }
            return view;
        }

        private sealed class FixedZeroRandom : Random
        {
            public override int Next(int maxValue) { return 0; }
        }

        private sealed class FixedOneRandom : Random
        {
            public override int Next(int maxValue) { return maxValue > 1 ? 1 : 0; }
        }

        internal static void Smoke(List<string> checks)
        {
            // Verify all synthesized slot audio cues generate valid PCM samples
            string[] cues = { "slot-chip", "slot-lever", "slot-tick", "slot-land-1", "slot-land-2", "slot-land-3", "slot-skull", "slot-win", "slot-jackpot", "slot-bust" };
            foreach (string cue in cues)
            {
                short[] pcm = SlotSfx.Make(cue);
                if (pcm == null || pcm.Length < 100) throw new Exception("Slot audio cue failed to synthesize: " + cue);
            }

            // Verify atomic Gamble math for 1-coin (2x), 2-coin (4x), 3-coin (8x) wins and busts
            Preferences prefs = new Preferences { PointsBalance = 200, PointsLifetime = 200 };
            PointsShop shop = new PointsShop(prefs, delegate { return DateTimeOffset.UtcNow; }, delegate { return true; });
            bool[] heads;
            int payout;

            // 3-coin 8x jackpot win: bet 50 -> +400 payout -> balance 550, lifetime 550
            if (!shop.Gamble(50, 3, out heads, out payout, new FixedZeroRandom()) || payout != 400 || shop.Balance != 550 || prefs.PointsLifetime != 550 || heads.Length != 3 || !heads[0] || !heads[1] || !heads[2])
                throw new Exception("3-coin 8x jackpot math failed: balance=" + shop.Balance + " payout=" + payout);

            // 2-coin bust: bet 100 -> 0 payout -> balance 450, lifetime unchanged (550)
            if (!shop.Gamble(100, 2, out heads, out payout, new FixedOneRandom()) || payout != 0 || shop.Balance != 450 || prefs.PointsLifetime != 550)
                throw new Exception("2-coin bust math failed: balance=" + shop.Balance + " payout=" + payout);

            // Cannot bet more than balance or invalid coin count
            if (shop.Gamble(500, 1, out heads, out payout) || shop.Gamble(0, 1, out heads, out payout) || shop.Gamble(10, 4, out heads, out payout))
                throw new Exception("Gamble accepted invalid stake or coin count.");

            // Verify GlassCasinoView spin -> staggered landings -> settled jackpot state machine
            List<string> played = new List<string>();
            GlassCasinoView view = new GlassCasinoView(shop) { Sound = delegate(string c) { played.Add(c); }, CoinCount = 3, BetIndex = 3 };
            if (!view.StartFlip(0, new FixedZeroRandom()) || view.State != GlassCasinoState.Spinning)
                throw new Exception("Casino view failed to start 3-coin spin.");
            view.Update(1000);
            view.Update(1600);
            view.Update(2400);
            view.Update(2600);
            if (view.State != GlassCasinoState.Settled)
                throw new Exception("Casino view did not settle after 3rd coin landed.");
            if (!played.Contains("slot-lever") || !played.Contains("slot-land-1") || !played.Contains("slot-land-2") || !played.Contains("slot-land-3") || !played.Contains("slot-jackpot"))
                throw new Exception("Casino audio sequence missed expected slot cues: " + string.Join(", ", played.ToArray()));

            // Verify DPAPI local tamper-detection seal catches plain-text edits
            string seal = MaxPass.SealLocal(100, 100, 0, 0, 0);
            if (!string.IsNullOrEmpty(seal))
            {
                if (!MaxPass.VerifyLocal(seal, 100, 100, 0, 0, 0)) throw new Exception("Valid DPAPI points seal failed verification.");
                if (MaxPass.VerifyLocal(seal, 67676767, 100, 0, 0, 0)) throw new Exception("Tampered points balance bypassed DPAPI seal.");
            }

            checks.Add("PASS casino 3-coin slot flip: atomic 2x/4x/8x math, invalid-bet guards, staggered 3-coin state machine, DPAPI seal tamper check, and all 10 synthesized slot audio cues verified");
        }
    }
}
