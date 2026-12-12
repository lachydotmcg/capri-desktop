using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class PointsMoment
    {
        internal const double Land = 1100, Reveal = 1300, Settle = 1400, CountMs = 300, PlusMs = 600, Fade = 160, ReducedOut = 1500, CoinOut = 2100, CoinOutMs = 220;
        internal readonly PointsPay Pay;
        internal readonly bool Reduced, Off;
        internal bool Above;
        private double start, held = -1;
        private int stage;

        internal PointsMoment(PointsPay pay, double now, bool reduced)
        {
            Pay = pay;
            start = now;
            Reduced = reduced;
            Off = reduced && GlassMotion.Effective == GlassMotionMode.Off;
        }

        internal double Age(double now) { return (held >= 0 ? held : now) - start; }
        internal bool Tosses { get { return Pay.Flip >= 0 && !Off; } }
        internal double ResultAt { get { return Tosses ? Settle : 0; } }
        internal double ChipAt { get { return ResultAt; } }
        internal double CoinEnd { get { return !Tosses ? 0 : Reduced ? ReducedOut + Fade : CoinOut + CoinOutMs; } }
        internal double End { get { return Math.Max(Off ? ResultAt : ResultAt + PlusMs, CoinEnd); } }

        internal void Hold(double now, bool on)
        {
            if (on && held < 0) held = now;
            if (!on && held >= 0) { start += now - held; held = -1; }
        }

        internal void Sound(double now, Action<string> play)
        {
            if (play == null) return;
            double age = Age(now);
            if (Tosses)
            {
                if (stage == 0) { play("coin-flick"); stage = 1; }
                if (stage == 1 && age >= 80) { play("coin-spin"); stage = 2; }
                if (stage == 2 && age >= Land) { play("coin-land"); stage = 3; }
            }
            else if (stage < 3) stage = 3;
            if (stage == 3 && age >= (Tosses ? Reveal : 0))
            {
                stage = 4;
                if (Pay.Flip >= 0) play(Pay.Flip == 2 ? "flip-win" : "flip-lose");
                else if (!Above && Pay.Gain > 0) play("points-land");
            }
        }

        internal int Balance(double now) { return Age(now) >= ResultAt ? Pay.After : Pay.Before; }
    }

    internal struct CoinPose
    {
        internal float Height, Edge, Lift, Shadow, Alpha, Flash, Shine, Travel, Pink, Cyan;
        internal bool Front;

        internal static CoinPose At(double ms, bool win, bool reduced, double outAt = -1, double outMs = -1)
        {
            if (reduced)
            {
                double from = outAt < 0 ? PointsMoment.ReducedOut : outAt, span = outMs < 0 ? PointsMoment.Fade : outMs;
                float inward = (float)Math.Max(0, Math.Min(1, ms / PointsMoment.Fade)), outward = (float)Math.Max(0, Math.Min(1, (ms - from) / span));
                return new CoinPose { Height = 1, Front = win, Alpha = inward * (1 - outward), Shine = 1 };
            }
            double end = Math.PI * (win ? 8 : 9), theta = 0, lift = 0;
            if (ms >= 56 && ms < 1092)
            {
                double p = (ms - 56) / 1036;
                theta = end * p;
                lift = 4 * p * (1 - p);
            }
            else if (ms >= 1092 && ms < 1260)
            {
                double u = (ms - 1092) / 168;
                theta = end + .38 * Math.Sin(Math.PI * u);
                lift = .12 * 4 * u * (1 - u);
            }
            else if (ms >= 1260)
            {
                double u = Math.Min(1, (ms - 1260) / 140);
                theta = end + .12 * Math.Sin(2 * Math.PI * u) * (1 - u);
            }
            double leave = outAt < 0 ? PointsMoment.CoinOut : outAt, gone = outMs < 0 ? PointsMoment.CoinOutMs : outMs;
            float height = (float)Math.Max(.001, Math.Abs(Math.Cos(theta)));
            double since = ms - PointsMoment.Settle, travel = theta / Math.PI + .3;
            float alpha = (float)(1 - Math.Max(0, Math.Min(1, (ms - leave) / gone)));
            float pink = 0, cyan = 0;
            if (!win && since >= 0 && since < 320)
            {
                int step = (int)(since / 80);
                pink = step == 0 ? 3 : step == 1 ? -2 : step == 2 ? 2 : 0;
                cyan = step == 0 ? -3 : step == 1 ? 2 : 0;
                alpha *= step == 1 ? .4f : step == 3 ? .6f : 1;
            }
            return new CoinPose
            {
                Front = Math.Cos(theta) >= 0,
                Height = height,
                Edge = Math.Min(1 - height, .115f * (float)Math.Abs(Math.Sin(theta))),
                Lift = (float)lift,
                Shadow = 1 - .55f * (float)lift,
                Alpha = alpha,
                Shine = .35f + .5f * (float)Math.Abs(Math.Sin(theta)),
                Travel = (float)(travel - Math.Floor(travel)),
                Pink = pink,
                Cyan = cyan,
                Flash = since < 0 ? 0 : (float)Math.Max(0, 1 - since / (win ? 420 : 320))
            };
        }
    }

    internal static class GlassCoin
    {
        private static readonly RectangleF disk = new RectangleF(-50, -50, 100, 100), markBox = new RectangleF(-32, -33, 64, 64);
        private static readonly GlassPath rim = GlassPath.Ellipse(disk), plate = Ring(45), inset = Ring(35.5f), inner = Ring(33), ticks = Ticks(45.5f, 49, 96), marks = Ticks(38, 41, 60);
        private static readonly GlassPath sigil = Sigil(), skull = Skull();
        private static readonly GlassFont rimStamp = new GlassFont(GlassFace.Rajdhani, 700, 4, 0, 4, false), backStamp = new GlassFont(GlassFace.Rajdhani, 700, 7.5f, 0, 7.5f, false);
        private static readonly Color salmon = Color.FromArgb(255, 138, 132), cyan = GlassUi.Cyan, pink = Color.FromArgb(255, 46, 136);
        private static readonly GlassGradient shine = GlassGradient.Linear(155, new GlassStop(0, Color.Transparent),
            new GlassStop(.36f, Color.Transparent), new GlassStop(.50f, Color.FromArgb(117, Color.White)),
            new GlassStop(.64f, Color.Transparent), new GlassStop(1, Color.Transparent));
        private static readonly GlassGradient shade = GlassGradient.Ellipse(new GlassStop(0, Color.FromArgb(168, 6, 6, 9)), new GlassStop(1, Color.FromArgb(0, 6, 6, 9)));
        private static readonly GlassGradient burst = GlassGradient.Ellipse(new GlassStop(0, Color.FromArgb(130, cyan)), new GlassStop(1, Color.FromArgb(0, cyan)));
        private static readonly GlassGradient[] faces =
        {
            Paint(140, 0x4E5A66, 0x262D35, 0x101318),
            Paint(140, 0xF7FAFC, 0xAEB8C2, 0x384048),
            Paint(140, 0xFFF3C2, 0xE9BB45, 0x4A2E06),
            Paint(115, 0x2B4A5C, 0x5C2448, 0x1E4E52, 0x141826)
        };
        private static readonly GlassGradient[] rims =
        {
            Paint(135, 0xFFD6B8, 0xF29A78, 0xC26A4E, 0x6A2C20),
            Paint(135, 0xFFFFFF, 0xC9D1D8, 0x6A737C, 0x2E3338),
            Paint(135, 0xFFF8D6, 0xF4D646, 0xB4840E, 0x5A3A06),
            Paint(105, 0x7DF9FF, 0xC38BFF, 0xFF7DD1, 0xFFE27A)
        };
        private static readonly GlassGradient[] ink =
        {
            Paint(180, 0xF2FFFF, 0x5EF0F6, 0x1497A6),
            Paint(180, 0xFFE4E0, 0xFF8A84, 0xB83A36),
            Paint(180, 0xFFF8D6, 0xF4D646, 0xA97E10)
        };
        private static readonly GlassGradient red = Paint(180, 0xFFD8D4, 0xFF5F58, 0x9C1E2A);

        private static GlassGradient Paint(float angle, params int[] colours)
        {
            GlassStop[] stops = new GlassStop[colours.Length];
            for (int i = 0; i < colours.Length; i++) stops[i] = new GlassStop((float)i / (colours.Length - 1), Color.FromArgb(unchecked((int)0xff000000) | colours[i]));
            return GlassGradient.Linear(angle, stops);
        }

        private static GlassPath Ring(float r) { return GlassPath.Ellipse(new RectangleF(-r, -r, r * 2, r * 2)); }

        private static GlassPath Ticks(float inner, float outer, int count)
        {
            GlassPath path = new GlassPath();
            for (int i = 0; i < count; i++)
            {
                double angle = i * Math.PI * 2 / count;
                float x = (float)Math.Cos(angle), y = (float)Math.Sin(angle);
                path.Move(x * inner, y * inner).Line(x * outer, y * outer);
            }
            return path;
        }

        private static GlassPath Sigil()
        {
            GlassPath path = new GlassPath();
            foreach (PointF[] shape in GlassCallSigil.Shapes(1))
            {
                path.Move(shape[0].X * .315f, shape[0].Y * .315f - 2);
                for (int i = 1; i < shape.Length; i++) path.Line(shape[i].X * .315f, shape[i].Y * .315f - 2);
                path.Close();
            }
            return path;
        }

        private static GlassPath Skull()
        {
            GlassPath p = new GlassPath { EvenOdd = true };
            p.Move(0, -25).Cubic(11, -25, 20, -17, 20, -7).Cubic(20, 0, 17, 5, 12, 8)
                .Line(12, 17).Line(7, 17).Line(7, 12).Line(3, 12).Line(3, 17).Line(-3, 17)
                .Line(-3, 12).Line(-7, 12).Line(-7, 17).Line(-12, 17).Line(-12, 8)
                .Cubic(-17, 5, -20, 0, -20, -7).Cubic(-20, -17, -11, -25, 0, -25).Close();
            p.Add(GlassPath.Ellipse(new RectangleF(-13, -9, 10, 10)));
            p.Add(GlassPath.Ellipse(new RectangleF(3, -9, 10, 10)));
            return p.Add(GlassPath.Poly(0, 2, -3, 7, 3, 7));
        }

        internal static void Preview(GlassCanvas g, float x, float y, float size, int skin, int colour)
        {
            Face(g, x, y, size, skin, colour, new CoinPose { Height = 1, Alpha = 1, Front = true, Shine = 1 });
        }

        internal static CoinPose Toss(GlassCanvas g, RectangleF box, double ms, bool win, bool reduced, int skin, int colour, double outAt = -1, double outMs = -1)
        {
            float size = Math.Min(box.Width * .77f, box.Height * .51f);
            return Toss(g, box.X + box.Width / 2, box.Bottom - 4 - size / 2, size, box.Height - size - 5, ms, win, reduced, skin, colour, outAt, outMs);
        }

        internal static CoinPose Toss(GlassCanvas g, float x, float rest, float size, float lift, double ms, bool win, bool reduced, int skin, int colour, double outAt = -1, double outMs = -1)
        {
            CoinPose pose = CoinPose.At(ms, win, reduced, outAt, outMs);
            float ground = rest + size / 2, y = rest - pose.Lift * lift;
            if (!reduced && pose.Alpha > 0)
            {
                RectangleF shadow = new RectangleF(x - .48f * size * pose.Shadow, ground - 3, .96f * size * pose.Shadow, 6);
                g.PushOpacity((.65f - .45f * pose.Lift) * pose.Alpha);
                g.Fill(GlassPath.Ellipse(shadow), shade, shadow);
                g.Pop();
            }
            Face(g, x, y, size, skin, colour, pose);
            if (win && pose.Flash > 0 && !reduced) Ring(g, x, y, size, 1 - pose.Flash / 1f);
            return pose;
        }

        internal static void Face(GlassCanvas g, float x, float y, float size, int skin, int colour, CoinPose pose)
        {
            if (pose.Alpha <= 0) return;
            int kind = skin - PointsShop.Gunmetal;
            float unit = size / 100, edge = pose.Edge * 100, k = 100 / size;
            bool fade = pose.Alpha < 1;
            if (fade) g.PushOpacity(pose.Alpha);
            g.Save();
            g.Translate(x, y);
            g.ScaleAt(unit, unit, 0, 0);
            if (edge > .01f)
            {
                RectangleF low = new RectangleF(-50, (edge - 100 * pose.Height) / 2, 100, 100 * pose.Height);
                RectangleF side = new RectangleF(-50, -edge / 2, 100, edge);
                g.Fill(side, rims[kind], side);
                g.Fill(GlassPath.Ellipse(low), rims[kind], low);
                for (int i = -49; i < 50; i += 3)
                {
                    float line = 50 * pose.Height * (float)Math.Sqrt(1 - i * i / 2500f);
                    g.Line(i, line - edge / 2, i, line + edge / 2, Color.FromArgb(130, 36, 16, 18), 1.1f);
                }
            }
            g.Translate(0, -edge / 2);
            g.ScaleAt(1, pose.Height, 0, 0);
            g.Fill(rim, rims[kind], disk);
            g.Stroke(ticks, Color.FromArgb(116, 72, 25, 20), .68f);
            g.Fill(plate, faces[kind], disk);
            g.Stroke(marks, Color.FromArgb(138, 169, 180, 192), .76f);
            g.Stroke(inset, salmon, 1.05f);
            g.Stroke(inner, Color.FromArgb(93, salmon), .46f);
            string word = pose.Front ? "×2" : "×0";
            g.Text(word, rimStamp, Color.FromArgb(255, 74, 28, 20), new RectangleF(-14, 45.1f, 28, 4), GlassAlign.Center, 1, false);
            if (pose.Front)
            {
                g.Save();
                g.Translate(-.8f, -.7f);
                g.Fill(sigil, Color.FromArgb(232, 3, 7, 10));
                g.Restore();
                GlassGradient tint = ink[colour - PointsShop.Cyan];
                g.Fill(sigil, tint, markBox);
            }
            else
            {
                g.Save();
                g.Translate(-1.6f + pose.Cyan * k, 0);
                g.Fill(skull, Color.FromArgb(182, cyan));
                g.Translate(3.2f + pose.Pink * k - pose.Cyan * k, 0);
                g.Fill(skull, Color.FromArgb(175, pink));
                g.Restore();
                g.Fill(skull, red, markBox);
                g.Fill(new RectangleF(-24, -10, 30, 1.5f), Color.FromArgb(150, cyan));
                g.Fill(new RectangleF(-6, 5.5f, 32, 1.4f), Color.FromArgb(143, pink));
                g.Text("×0", backStamp, Color.FromArgb(255, 6, 8, 11), new RectangleF(-15, 19, 30, 8), GlassAlign.Center, 1, false);
            }
            RectangleF band = new RectangleF(-90 + 65 * pose.Travel, -108 + 30 * pose.Travel, 180, 114);
            if (pose.Shine < 1) g.PushOpacity(pose.Shine);
            g.Fill(plate, shine, band);
            if (pose.Shine < 1) g.Pop();
            g.Restore();
            if (fade) g.Pop();
        }

        private static void Ring(GlassCanvas g, float x, float y, float size, float t)
        {
            float out1 = 1 - (1 - t) * (1 - t) * (1 - t);
            float s = .7f + 1.2f * out1, r = .58f * size * s;
            GlassPath circle = GlassPath.Ellipse(new RectangleF(x - r, y - r, r * 2, r * 2));
            g.PushOpacity(1 - out1);
            g.Stroke(circle, Color.FromArgb(150, cyan), 7);
            g.Stroke(circle, cyan, 2);
            g.Pop();
        }
    }


    internal sealed class GlassPoints : GlassPage
    {
        internal const int Max = 0, Treats = 1, Daily = 2, OneTime = 3, Rewards = 4;
        internal const string BackKey = "points.back", TitleKey = "frame.points", DoubleKey = "points.double";
        internal static readonly RectangleF BackBox = new RectangleF(0, 3, 66, 24), TitleBox = new RectangleF(284, 21, 100, 24);
        internal static readonly string[] Tabs = { "MAX", "TREATS", "DAILY", "ONE-TIME", "REWARDS" };
        internal static readonly string[] TabKeys = { "points.max", "points.treats", "points.daily", "points.onetime", "points.rewards" };
        private const string In = "points.in", Change = "points.change", Counting = "points.count";
        private static readonly RectangleF View = new RectangleF(0, 114, 438, 534);
        private static readonly GlassFont heading = new GlassFont(GlassFace.Title, 700, 20, .05f, 25, true);
        private static readonly GlassFont count = Rj(24, .06f, 22);
        private static readonly GlassFont mono115 = new GlassFont(GlassFace.Mono, 400, 11.5f, 0, 14, false);
        private static readonly GlassFont mono11 = new GlassFont(GlassFace.Mono, 400, 11, 0, 14, false);
        private static readonly GlassFont mono12 = new GlassFont(GlassFace.Mono, 400, 12, 0, 14, false);
        private static readonly GlassFont wrapNote = new GlassFont(GlassFace.Mono, 400, 11.5f, 0, 16.1f, false);
        private static readonly GlassFont compactCount = Rj(18, .01f, 22);
        private static readonly GlassFont pillNum = Rj(13, .06f), homeNum = Rj(16, .06f), homeUnit = Rj(10, .16f), plusFont = Rj(14, .04f);
        private static readonly GlassFont noteFont = Rj(10.5f, .16f), tabFont = Rj(11.5f, .10f), bandFont = Rj(16, .1f), statFont = Rj(12, .18f);
        private static readonly GlassFont mono10 = new GlassFont(GlassFace.Mono, 400, 10f, 0, 12, false);
        private static readonly GlassFont treatTitle = Rj(13f, .06f);
        private static readonly GlassFont treatSub = Rj(10.5f, .12f);
        private static readonly GlassFont durFont = Rj(18, .08f), heroFont = Rj(20, .06f), factFont = Rj(12.5f, .1f), whenFont = Rj(10, .16f);
        private static readonly GlassFont missionFont = Rj(14, .08f), payFont = Rj(12, .14f), stateFont = Rj(10.5f, .16f), followFont = Rj(13.5f, .08f);
        private static readonly GlassFont plusPay = Rj(12, .12f), titleFont = Rj(15, .08f), kindFont = Rj(10.5f, .16f), tileFont = Rj(11, .14f);
        private static readonly GlassFont lockFont = Rj(12, .14f), afterFont = Rj(9.5f, .14f), kLabel = new GlassFont(GlassFace.Title, 700, 10, .12f, 10, true);
        private static readonly GlassFont ctaFont = Rj(14, .16f), progFont = new GlassFont(GlassFace.Mono, 400, 12, 0, 12, false);
        private static readonly GlassFont subLabel = new GlassFont(GlassFace.Title, 700, 9.5f, .2f, 11.4f, true);
        private static readonly Color cyan = GlassUi.Cyan, ink = GlassUi.Ink, red = GlassUi.Red, dim = Color.FromArgb(201, 116, 111), gold = GlassUi.Gold;
        private static readonly Color headInk = Color.FromArgb(245, 128, 120), hotInk = Color.FromArgb(255, 179, 172), hotFill = Color.FromArgb(46, 232, 66, 70);
        private static readonly Color rule = Color.FromArgb(115, GlassUi.Red), track = Color.FromArgb(26, 255, 255, 255), faint = Color.FromArgb(41, 255, 95, 88);
        private static readonly GlassGradient miniFill = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(140, 44, 10, 16)), new GlassStop(1, Color.FromArgb(184, 14, 5, 8)));
        private static readonly GlassGradient miniOn = GlassGradient.Linear(180, new GlassStop(0, Color.FromArgb(153, 14, 52, 60)), new GlassStop(1, Color.FromArgb(184, 6, 16, 20)));
        private static readonly GlassGradient hatch = GlassGradient.Stripes(135, Color.FromArgb(26, 255, 95, 88), 1.5f, 5);
        private static readonly GlassGradient frameHatch = GlassGradient.Stripes(135, Color.FromArgb(31, 244, 214, 70), 2, 6);
        private static readonly GlassPath ptRing = GlassPath.Svg("M12 1.5 22.5 12 12 22.5 1.5 12zm0 4.3L5.8 12l6.2 6.2 6.2-6.2z", true), ptDot = GlassPath.Svg("M12 8.6 15.4 12 12 15.4 8.6 12z");
        private static readonly GlassPath checkPath = GlassPath.Svg("M3.8 12.7l1.9-1.9 4.3 4.3 8.3-8.3 1.9 1.9L10 18.9z"), lockPath = GlassPath.Svg("M12 1.8a5.2 5.2 0 0 1 5.2 5.2v3h1.8V22H5V10h1.8V7A5.2 5.2 0 0 1 12 1.8zm0 2.1A3.1 3.1 0 0 0 8.9 7v3h6.2V7A3.1 3.1 0 0 0 12 3.9zm-1 9.6v4.2h2v-4.2z", true);
        private static readonly string[] labels = { "SMARTER REPLIES", "READS YOUR SCREEN", "LONGER JOBS" };
        private static readonly string[] dailyPay = { "+5 / HOUR", "+5 / 10 REPLIES", "+3 / 5 PATS", "+4 EACH", "+3 EACH", "+6 A JOB" };
        private readonly PointsShop shop;
        private int confirm = -1, dir = 1, ask = -1;
        private float edge = 438, coinX = 300;
        internal int Tab { get; private set; }
        internal double ShotToss = -1;
        private string Scroll { get { return TabKeys[Tab] + ".scroll"; } }

        internal GlassPoints(PointsShop shop, int tab = Max) { this.shop = shop; Tab = tab; }

        public override string Title { get { return "POINTS"; } }

        private static GlassFont Rj(float size, float spacing, float line = 0) { return new GlassFont(GlassFace.Rajdhani, 700, size, spacing, line > 0 ? line : size, false); }

        public override void Entered(int side, double now)
        {
            dir = side;
            if (Window == null) return;
            Window.Anim.Play(In, now);
            Window.Anim.Play(Counting, now);
            Window.Ui.Focus = BackKey;
        }

        internal void Select(int tab, double now)
        {
            if (tab == Tab) return;
            dir = tab < Tab ? -1 : 1;
            Tab = tab;
            confirm = ask = -1;
            if (Window != null) Window.Anim.Play(Change, now);
        }

        public override void Left() { confirm = ask = -1; }

        public override float AmbientFps(double now)
        {
            if (Tab == OneTime && GlassUi.Full)
                for (int i = 0; i < PointsShop.Follows.Length; i++)
                    if (shop.FollowState(i) == PointsShop.Checking) return 30;
            return Tab == Daily || shop.MaxActive ? 1 : 0;
        }

        public override bool Key(Keys key)
        {
            if (Window == null) return false;
            if (key == Keys.PageUp || key == Keys.PageDown)
            {
                Window.Ui.ScrollTo(Scroll, key == Keys.PageUp ? 0 : 1000);
                return true;
            }
            int step = key == Keys.Left || key == Keys.Up ? -1 : key == Keys.Right || key == Keys.Down ? 1 : 0;
            if (step == 0) return false;
            Window.Ui.Move(step);
            return true;
        }

        private static float Wide(GlassCanvas g, string words, GlassFont font) { return g.Measure(words, font, 1000, 1).Width; }

        private static void Put(GlassCanvas g, string words, GlassFont font, Color colour, float x, float centre, float width, GlassAlign align = GlassAlign.Left, bool ellipsis = false)
        {
            g.Text(words, font, colour, new RectangleF(x, centre - font.Line / 2, width, font.Line), align, 1, ellipsis);
        }

        private static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        internal static void Pt(GlassCanvas g, float x, float y, float size, Color colour)
        {
            float k = size / 24;
            g.Fill(ptRing.Placed(k, x, y), colour);
            g.Fill(ptDot.Placed(k, x, y), colour);
        }

        private static void Check(GlassCanvas g, float x, float y, float size, Color colour) { g.Fill(checkPath.Placed(size / 24, x, y), colour); }
        private static void Lock(GlassCanvas g, float x, float y, float size, Color colour) { g.Fill(lockPath.Placed(size / 24, x, y), colour); }

        private static void Mini(GlassCanvas g, RectangleF box, Color? rim = null, GlassGradient fill = null)
        {
            g.Fill(GlassPath.CutTopLeft(box, 10), fill ?? miniFill, box);
            g.Fill(GlassPath.RimTopLeft(box, 10, 1), rim ?? Color.FromArgb(140, 255, 95, 88));
        }

        private static void Tag(GlassCanvas g, RectangleF box, string words, GlassFont font, Color colour, Color rim)
        {
            g.Inset(box, rim, 1);
            Put(g, words, font, colour, box.X, box.Y + box.Height / 2, box.Width, GlassAlign.Center);
        }

        internal static string NoteText(PointsShop shop, bool seen, out bool lit)
        {
            int n = shop.Balance;
            lit = false;
            if (shop.MaxActive) { lit = true; return "MAX ON"; }
            if (!PointsShop.FundedMax) return n < PointsShop.PassPrices[0] ? (PointsShop.PassPrices[0] - n) + " TO MAX 1H" : "MAX OPENS SOON";
            if (shop.MaxReady)
            {
                lit = true;
                return seen ? "ENOUGH FOR MAX 1H" : "MAX READY";
            }
            return n < PointsShop.PassPrices[0] ? (PointsShop.PassPrices[0] - n) + " TO MAX 1H" : "MAX BACK AT MIDNIGHT";
        }

        internal static float PillWidth(GlassCanvas g, string number, bool home, bool dot)
        {
            float number2 = Wide(g, number, home ? homeNum : pillNum);
            if (home) return 8 + 12 + 6 + number2 + 6 + Wide(g, "PTS", homeUnit) + 10;
            return 8 + 11 + 6 + number2 + 9 + (dot ? 9 : 0);
        }

        internal static bool Pill(GlassUi ui, string id, RectangleF box, string number, bool home, bool ready, PointsMoment moment, bool active = false, bool dot = false)
        {
            GlassCanvas g = ui.G;
            float width = PillWidth(g, number, home, !home && dot), cut = home ? 7 : 6;
            RectangleF chip = new RectangleF(box.Right - width, box.Y, width, box.Height);
            bool open = ui.Hit(id, chip), lit = ready || active && !home;
            float hover = lit ? 0 : home ? ui.HoverT(id, 150) : ui.IsHot(id) ? 1 : 0;
            Color text = lit || home && active ? cyan : Mix(Color.FromArgb(255, 138, 132), hotInk, hover);
            Color rim = lit ? cyan : home ? Color.FromArgb(191, 255, 95, 88) : Color.FromArgb(179, 255, 95, 88);
            Color fill = lit ? Color.FromArgb(20, 94, 240, 246) : Mix(home ? Color.FromArgb(153, 40, 8, 14) : Color.FromArgb(140, 40, 8, 14), hotFill, hover);
            if (home) ui.PressBegin(id, chip, .94f);
            g.Fill(GlassPath.CutBottomRight(chip, cut), fill);
            g.Fill(GlassPath.RimBottomRight(chip, cut, 1), rim);
            float iconSize = home ? 12 : 11, x = chip.X + 8, centre = chip.Y + chip.Height / 2;
            Pt(g, x, centre - iconSize / 2, iconSize, text);
            x += iconSize + 6;
            GlassFont font = home ? homeNum : pillNum;
            float wide = Wide(g, number, font);
            DrawCount(g, number, font, text, new RectangleF(x, centre - font.Line / 2, wide + 1, font.Line), home ? moment : null, ui.Now, -1);
            if (home) Put(g, "PTS", homeUnit, lit || active ? cyan : dim, x + wide + 6, centre, 40);
            if (!home && dot)
            {
                float cx = chip.Right - 9;
                g.Blur(GlassPath.Ellipse(new RectangleF(cx - 3, centre - 3, 6, 6)), Color.FromArgb(204, cyan), 3);
                g.Fill(GlassPath.Poly(cx, centre - 3, cx + 3, centre, cx, centre + 3, cx - 3, centre), cyan);
            }
            if (home) ui.PressEnd();
            ui.FocusRing(id, chip);
            if (home) Land(g, chip, moment, ui.Now);
            return open;
        }

        private static void DrawCount(GlassCanvas g, string words, GlassFont font, Color colour, RectangleF box, PointsMoment moment, double now, float entry)
        {
            float t = -1;
            if (GlassUi.Full)
            {
                double age = moment == null ? -1 : moment.Age(now) - moment.ResultAt;
                if (age >= 0 && age < PointsMoment.CountMs && !moment.Reduced && moment.Pay.Gain > 0) t = (float)(age / PointsMoment.CountMs);
                else if (entry >= 0 && entry < 1) t = entry;
            }
            if (t < 0)
            {
                g.Text(words, font, colour, box, GlassAlign.Left, 1, false);
                return;
            }
            GlassPose pose = GlassMoves.Roll(t, box.Height);
            g.PushClip(box);
            g.PushOpacity(pose.Opacity);
            box.Y += pose.Y;
            g.Text(words, font, colour, box, GlassAlign.Left, 1, false);
            g.Pop();
            g.Pop();
        }

        private static void Land(GlassCanvas g, RectangleF chip, PointsMoment moment, double now)
        {
            if (moment == null || moment.Off || moment.Pay.Gain <= 0) return;
            double age = moment.Age(now) - moment.ResultAt;
            if (age < 0 || age >= PointsMoment.PlusMs) return;
            float t = (float)(age / PointsMoment.PlusMs), alpha, y = 0;
            if (moment.Reduced) alpha = t < .3f ? t / .3f : 1 - (t - .3f) / .7f;
            else
            {
                float q = t < .25f ? GlassEase.Out.At(t / .25f) : 1 - GlassEase.Out.At((t - .25f) / .75f);
                alpha = q;
                y = 6 - 26 * GlassEase.Out.At(t);
            }
            if (alpha <= 0) return;
            string label = "+" + moment.Pay.Gain;
            float wide = Wide(g, label, plusFont);
            g.PushOpacity(Math.Min(1, alpha));
            g.Text(label, plusFont, cyan, new RectangleF(chip.Right - 8 - wide, chip.Y - 4 + y, wide + 2, 14), GlassAlign.Left, 1, false);
            g.Pop();
        }

        internal static void Charge(GlassUi ui, string key, PointsShop shop, RectangleF bar, float pulse, int shown)
        {
            GlassCanvas g = ui.G;
            g.Fill(bar, track);
            if (shop == null) return;
            float goal = Math.Min(1, (float)shown / PointsShop.PassPrices[0]);
            float progress = ui.Anim.Value(key, goal, 300, GlassEase.Out, GlassKind.Move, ui.Now);
            bool lit = shop.MaxReady || shop.MaxActive;
            RectangleF fill = new RectangleF(bar.X, bar.Y, bar.Width * progress, bar.Height);
            if (fill.Width <= 0) return;
            if (lit) g.Blur(GlassPath.Rect(fill), Color.FromArgb(179, cyan), 4);
            g.Fill(fill, lit ? cyan : red);
            if (pulse > 0) g.Fill(fill, Color.FromArgb((int)(pulse * 145), Color.White));
        }

        internal static void NoteRow(GlassUi ui, string key, PointsShop shop, float x, float right, float centre, bool seen, float pulse, int shown)
        {
            GlassCanvas g = ui.G;
            bool lit;
            string note = shop == null ? "" : NoteText(shop, seen, out lit);
            lit = shop != null && (shop.MaxActive || shop.MaxReady);
            float wide = Wide(g, note, noteFont), dotW = shop != null && shop.MaxReady && !seen ? 12 : 0;
            float noteLeft = right - wide - dotW;
            Charge(ui, key, shop, new RectangleF(x, centre - 1.5f, noteLeft - 8 - x, 3), pulse, shown);
            if (dotW > 0)
            {
                float cx = noteLeft + 3;
                g.Blur(GlassPath.Ellipse(new RectangleF(cx - 3, centre - 3, 6, 6)), Color.FromArgb(204, cyan), 3);
                g.Fill(GlassPath.Poly(cx, centre - 3, cx + 3, centre, cx, centre + 3, cx - 3, centre), cyan);
            }
            Put(g, note, noteFont, lit ? cyan : dim, noteLeft + dotW, centre, wide + 2);
        }

        private void Header(GlassUi ui, double now)
        {
            GlassCanvas g = ui.G;
            ui.BeginRise(In, 0, dir, GlassMoves.RiseX);
            if (ui.BackTriButton(BackKey, BackBox, "HOME") && Window != null) Window.Back();
            g.Text(Title, heading, headInk, new RectangleF(77, 2.5f, 125, 25), GlassAlign.Left, 1, false);
            string balance = Window == null ? shop.BalanceText : Window.PointsText(shop, now);
            PointsMoment moment = Window == null ? null : Window.PointsLand;
            GlassFont digits = count;
            float wide = Wide(g, balance, digits);
            if (wide > 100)
            {
                digits = compactCount;
                wide = Wide(g, balance, digits);
            }
            float units = Wide(g, "PTS", homeUnit), left = 438 - units - 7 - wide, entry = Window == null ? -1 : Window.Anim.Run(Counting, 0, (float)PointsMoment.CountMs, now);
            Pt(g, left - 7 - 15, 7.5f, 15, ink);
            coinX = left - 7 - 15 - 12 - 20;
            DrawCount(g, balance, digits, ink, new RectangleF(left, 15 - digits.Line / 2, wide + 1, digits.Line), moment, now, entry);
            Put(g, "PTS", homeUnit, dim, 438 - units, 15, units + 2);
            bool seen = Window == null || !Window.MaxUnseen;
            NoteRow(ui, "points.bar.page", shop, 0, 438, 48, seen, Window == null ? 0 : Window.MaxPulse(now), Window == null ? shop.Balance : Window.PointsShown(shop, now));
            ui.EndRise();
        }

        internal void DrawOver(GlassCanvas g, double now)
        {
            PointsMoment moment = Window == null ? null : Window.PointsLand;
            bool shot = ShotToss >= 0;
            if (!shot && (moment == null || !moment.Tosses)) return;
            double age = shot ? ShotToss : moment.Age(now);
            GlassCoin.Toss(g, coinX, 15, 40, 70, age, shot || moment.Pay.Flip == 2, !shot && moment.Reduced, shop.Skin, shop.Sigil);
        }

        public override void Draw(GlassUi ui, double now)
        {
            GlassCanvas g = ui.G;
            Header(ui, now);
            ui.BeginRise(In, 1, dir, GlassMoves.RiseX);
            for (int i = 0; i < Tabs.Length; i++)
            {
                RectangleF box = TabBox(i);
                bool on = Tab == i;
                if (ui.TabHit(TabKeys[i], box)) Pick(ui, i);
                bool hot = ui.IsHot(TabKeys[i]);
                Color fill = ui.Anim.Value(TabKeys[i] + ".f", on ? Color.FromArgb(15, 94, 240, 246) : hot ? Color.FromArgb(36, 255, 95, 88) : Color.FromArgb(46, 90, 18, 28), GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, ui.Now);
                Color text = ui.Anim.Value(TabKeys[i] + ".i", on ? cyan : red, GlassMoves.LightMs, GlassEase.Out, GlassKind.Look, ui.Now);
                ui.PressBegin(TabKeys[i], box, GlassMoves.TilePunch);
                g.Fill(box, fill);
                g.Inset(box, Color.FromArgb(89, 255, 95, 88), 1);
                Put(g, Tabs[i], tabFont, text, box.X, box.Y + box.Height / 2, box.Width, GlassAlign.Center);
                ui.PressEnd();
                ui.FocusRing(TabKeys[i], box);
            }
            ui.ChipRing("points.tabs", TabBox(Tab));
            ui.EndRise();

            float height = Tab == Max ? (shop.EmberOpen ? 604 : 368) : Tab == Treats ? 666 : Tab == Daily ? 530 : Tab == OneTime ? 694 : 550;
            edge = height > View.Height ? 430 : 438;
            ui.BeginScroll(Scroll, View, height);
            if (Tab == Max) DrawMax(ui);
            else if (Tab == Treats) DrawTreats(ui);
            else if (Tab == Daily) DrawDaily(ui);
            else if (Tab == OneTime) DrawOneTime(ui);
            else DrawRewards(ui);
            ui.EndScroll();

            if (shop.Note != null) Put(g, shop.Note, mono115, ink, 0, 657, 438);
            g.Fill(new RectangleF(0, 674, 438, 1), Color.FromArgb(179, 232, 66, 70));
            Put(g, "Points stay on this PC. Max passes come from a shared daily pool.", mono115, dim, 0, 691, 438);
        }

        internal static RectangleF TabBox(int id) { return new RectangleF(id * 88.5f, 68, 84f, 34); }

        private void Pick(GlassUi ui, int next)
        {
            if (Tab == next) return;
            dir = next > Tab ? 1 : -1;
            Tab = next;
            confirm = ask = -1;
            ui.Anim.Play(Change, ui.Now);
            if (Window != null) Window.Changed();
        }

        private float Band(GlassUi ui, float y, string name, string note = null, string total = null)
        {
            GlassCanvas g = ui.G;
            Put(g, name, bandFont, red, 0, y + 14, 300);
            float right = edge;
            if (total != null)
            {
                float w = Wide(g, total, statFont);
                Put(g, total, statFont, cyan, right - w - 2, y + 14, w + 4);
                right -= w + 10;
            }
            if (note != null)
            {
                float w = Wide(g, note, mono115);
                Put(g, note, mono115, dim, right - w - 2, y + 14, w + 4);
            }
            g.Fill(new RectangleF(0, y + 28, 438, 1), Color.FromArgb(115, 255, 95, 88));
            return y + 39;
        }

        private static void Bar(GlassCanvas g, float x, float y, float width, float progress, Color colour)
        {
            g.Fill(new RectangleF(x, y, width, 3), track);
            if (progress > 0) g.Fill(new RectangleF(x, y, width * Math.Min(1, progress), 3), colour);
        }

        private void BeginUp(GlassUi ui, int index)
        {
            float t = 1;
            GlassPose pose = new GlassPose(1);
            if (GlassUi.Full)
            {
                float r = ui.Anim.Run(Change, GlassMoves.ListDelay(index), GlassMoves.UpMs, ui.Now);
                pose = GlassMoves.Up(r < 0 ? 1 : r);
            }
            else
            {
                float r = ui.Anim.Run(Change, 0, GlassMoves.ReducedInMs, ui.Now);
                t = r < 0 ? 1 : r;
                pose = new GlassPose(GlassMoves.FadeIn(t));
            }
            ui.G.PushOpacity(pose.Opacity);
            ui.G.Save();
            ui.G.Translate(0, pose.Y);
        }

        private void EndUp(GlassUi ui)
        {
            ui.G.Restore();
            ui.G.Pop();
        }

        private bool IconKey(GlassUi ui, string key, RectangleF box, string words, bool lowered)
        {
            GlassCanvas g = ui.G;
            if (lowered) g.PushOpacity(.4f);
            bool click = ui.Button(key, box, "", GlassButton.KSmall);
            Color text = ui.IsHot(key) ? hotInk : headInk;
            float inner = 12 + 6 + Wide(g, words, kLabel), x = box.X + (box.Width - inner) / 2;
            Pt(g, x, box.Y + box.Height / 2 - 6, 12, text);
            Put(g, words, kLabel, text, x + 18, box.Y + box.Height / 2, inner);
            if (lowered) g.Pop();
            return click;
        }

        private static string PassWhy(PointsShop shop, int i)
        {
            if (!PointsShop.FundedMax) return PointsShop.PassLock;
            if (PointsShop.IsEmberPass(i) && !shop.EmberOpen) return "Limited-time promo ended";
            if (shop.Redeeming) return "Redeeming...";
            if (shop.MaxActive) return "One pass at a time";
            int need = PointsShop.PassCost(i) - shop.Balance;
            return need > 0 ? "Need " + need + " more points" : null;
        }

        private void DrawMax(GlassUi ui)
        {
            GlassCanvas g = ui.G;
            DateTimeOffset now = shop.Now;
            bool active = shop.MaxActive;
            ui.BeginRise(Change, 0, dir, GlassMoves.RiseX);
            RectangleF hero = new RectangleF(0, 0, edge, 91);
            Mini(g, hero, active ? (Color?)Color.FromArgb(179, cyan) : null, active ? miniOn : null);
            RectangleF icon = new RectangleF(14, 12, 42, 42);
            g.Fill(icon, Color.FromArgb(153, 40, 8, 14));
            g.Fill(icon, hatch, icon);
            g.Inset(icon, Color.FromArgb(140, cyan), 1);
            GlassIcons.Rich(g, "brain", new RectangleF(22, 20, 26, 26), GlassHue.Cyan, 0);
            Put(g, "MAX INTELLIGENCE", heroFont, cyan, 68, 25, edge - 84);
            g.Text("HER CLAUDE BRAIN, NOT HER FREE ONE", subLabel, red, new RectangleF(68, 40, edge - 84, 11.4f), GlassAlign.Left, 1, false);
            if (active)
            {
                Put(g, "ENDS IN", mono115, dim, 14, 70, 95);
                TimeSpan left = shop.MaxEnds - shop.Now;
                Put(g, left.ToString(@"hh\:mm\:ss"), mono12, cyan, 100, 70, edge - 124);
            }
            else
            {
                float x = 14;
                for (int i = 0; i < labels.Length; i++)
                {
                    Check(g, x, 65, 14, cyan);
                    Put(g, labels[i], factFont, ink, x + 20, 72, 200);
                    x += 20 + Wide(g, labels[i], factFont) + 14;
                }
            }
            ui.EndRise();

            ui.BeginRise(Change, 1, dir, GlassMoves.RiseX);
            float y = Band(ui, 101, "CLAUDE MAX PASSES", "today 0/2 on this PC");
            ui.EndRise();
            for (int i = 0; i < PointsShop.Passes.Length; i++)
            {
                string why = PassWhy(shop, i);
                float h = why != null ? 62 : 42;
                BeginUp(ui, i);
                RectangleF row = new RectangleF(0, y, edge, h);
                Mini(g, row);
                Put(g, PointsShop.Passes[i], durFont, red, 12, y + 21, 86);
                Put(g, "up to " + PointsShop.PassReplies[i] + " replies", mono115, dim, 110, y + 21, 200);
                string price = PointsShop.PassPrices[i] + " PTS";
                float w = 12 + 6 + Wide(g, price, kLabel) + 18;
                string key = "points.pass." + i;
                if (IconKey(ui, key, new RectangleF(edge - 10 - w, y + 9, w, 24), price, why != null))
                {
                    if (why != null) ui.Cue("denied");
                    else if (Window != null) Window.RedeemPointsPass(i);
                }
                if (why != null)
                {
                    bool soon = !PointsShop.FundedMax;
                    Lock(g, 12, y + 38, 12, soon ? dim : gold);
                    Put(g, why, mono115, soon ? dim : gold, 30, y + 44, edge - 50);
                }
                EndUp(ui);
                y += h + 10;
            }
            ui.BeginRise(Change, 4, dir, GlassMoves.RiseX);
            RectangleF pool = new RectangleF(0, y, edge, 32);
            g.Fill(pool, Color.FromArgb(31, 90, 18, 28));
            g.Inset(pool, Color.FromArgb(61, 255, 95, 88), 1);
            bool openPool = PointsShop.FundedMax;
            GlassPath light = GlassPath.Poly(16.5f, y + 11.5f, 21.5f, y + 16, 16.5f, y + 20.5f, 11.5f, y + 16);
            if (openPool) g.Fill(light, cyan); else g.Stroke(light, dim, 1);
            string poolLabel = !openPool ? "MAX PASSES OPEN SOON" : !string.IsNullOrEmpty(shop.MaxNote) ? shop.MaxNote.ToUpperInvariant() : "MAX PASSES OPEN";
            Color poolInk = !openPool ? dim : !string.IsNullOrEmpty(shop.MaxNote) && !shop.MaxActive && !shop.Redeeming ? gold : cyan;
            Put(g, poolLabel, statFont, poolInk, 30, y + 16, edge - 170, GlassAlign.Left, true);
            string sub = openPool ? "shared daily pool" : "points keep counting";
            Put(g, sub, mono115, dim, edge - 10 - Wide(g, sub, mono115), y + 16, Wide(g, sub, mono115) + 4);
            ui.EndRise();
            y += 42;

            if (shop.EmberOpen)
            {
                ui.BeginRise(Change, 5, dir, GlassMoves.RiseX);
                y = Band(ui, y, "META EMBER 1.1 MAX", "LIMITED TIME \u00b7 UNTIL DEC 15");
                ui.EndRise();
                for (int i = 0; i < PointsShop.EmberPasses.Length; i++)
                {
                    int passId = PointsShop.EmberFirst + i;
                    string why = PassWhy(shop, passId);
                    float h = why != null ? 62 : 42;
                    BeginUp(ui, 2 + i);
                    RectangleF row = new RectangleF(0, y, edge, h);
                    Mini(g, row, Color.FromArgb(145, gold));
                    Put(g, PointsShop.EmberPasses[i], durFont, gold, 12, y + 21, 86);
                    Put(g, "up to " + PointsShop.EmberReplies[i] + " replies", mono115, dim, 110, y + 21, 200);
                    string price = PointsShop.EmberPrices[i] + " PTS";
                    float w = 12 + 6 + Wide(g, price, kLabel) + 18;
                    string key = "points.pass." + passId;
                    if (IconKey(ui, key, new RectangleF(edge - 10 - w, y + 9, w, 24), price, why != null))
                    {
                        if (why != null) ui.Cue("denied");
                        else if (Window != null) Window.RedeemPointsPass(passId);
                    }
                    if (why != null)
                    {
                        Lock(g, 12, y + 38, 12, gold);
                        Put(g, why, mono115, gold, 30, y + 44, edge - 50);
                    }
                    EndUp(ui);
                    y += h + 10;
                }
                ui.BeginRise(Change, 6, dir, GlassMoves.RiseX);
                RectangleF promo = new RectangleF(0, y, edge, 32);
                g.Fill(promo, Color.FromArgb(30, 244, 198, 72));
                g.Inset(promo, Color.FromArgb(120, gold), 1);
                GlassPath star = GlassPath.Poly(16.5f, y + 11.5f, 21.5f, y + 16, 16.5f, y + 20.5f, 11.5f, y + 16);
                g.Fill(star, gold);
                Put(g, "MAX INTELLIGENCE PROMO", statFont, gold, 30, y + 16, 195, GlassAlign.Left, true);
                string promoSub = "ends Dec 15 \u00b7 Ko-fi +50";
                float psw = Wide(g, promoSub, mono115);
                Put(g, promoSub, mono115, dim, edge - 10 - psw, y + 16, psw + 4);
                ui.EndRise();
                y += 42;
            }

            ui.BeginRise(Change, shop.EmberOpen ? 7 : 5, dir, GlassMoves.RiseX);
            Mini(g, new RectangleF(0, y, edge, 42));
            Put(g, "EARN MORE", subLabel, red, 12, y + 21, 90, GlassAlign.Left);
            string earned = "+" + shop.TodayTotal(now) + " of " + PointsShop.DailyMax + " today";
            float labelRight = 12 + Wide(g, "EARN MORE", subLabel), buttonW = ui.ButtonFit("MISSIONS", GlassButton.KSmall) + 12, noteW = Wide(g, earned, mono115);
            float barX = labelRight + 10, free = edge - 10 - buttonW - 10 - noteW - 10 - barX - 20, barW = Math.Min(120, Math.Max(40, free / 2));
            Bar(g, barX, y + 19.5f, barW, (float)shop.TodayTotal(now) / PointsShop.DailyMax, red);
            Put(g, earned, mono115, dim, barX + barW + 10, y + 21, noteW + 4);
            if (ui.Button("points.earn", new RectangleF(edge - 10 - buttonW, y + 9, buttonW, 24), "MISSIONS >", GlassButton.KSmall))
            {
                ui.TabSound();
                Pick(ui, Daily);
            }
            ui.EndRise();
        }

        private void DrawTreats(GlassUi ui)
        {
            GlassCanvas g = ui.G;
            CapriCare care = Window != null ? Window.LiveCare : CapriCare.Sample();
            ui.BeginRise(Change, 0, dir, GlassMoves.RiseX);
            RectangleF hero = new RectangleF(0, 0, edge, 78);
            Mini(g, hero, Color.FromArgb(150, cyan));
            Put(g, "CAPRI CARE", treatTitle, red, 12, 15, 110);
            string roomChip = "IN " + CapriCare.RoomInfo(care.CurrentRoom).Name;
            Put(g, roomChip, treatSub, cyan, 126, 15, 174, GlassAlign.Left, true);

            DrawCareMeter(g, 12, 28, 86, "FULL", care.Fullness, gold);
            DrawCareMeter(g, 110, 28, 86, "MOOD", care.Mood, red);
            DrawCareMeter(g, 208, 28, 86, "ENER", care.Energy, cyan);

            string fav = care.FavouriteGiftName != null
                ? "FAV GIFT: " + care.FavouriteGiftName.ToUpperInvariant() + " \u00d7" + care.FavouriteGiftCount
                : "FAV GIFT: NONE YET";
            Put(g, fav, mono10, gold, 12, 64, 290, GlassAlign.Left, true);

            RectangleF padBtn = new RectangleF(edge - 114, 24, 104, 30);
            if (ui.KTone("points.treats.pad", padBtn, "OPEN PAD \u203a", 1) && Window != null) Window.OpenPad();
            ui.EndRise();

            ui.BeginRise(Change, 1, dir, GlassMoves.RiseX);
            float y = Band(ui, 88, "FOODS", "6 snacks & meals");
            ui.EndRise();

            float colW = (edge - 10) / 2f;
            for (int i = 0; i < CapriCare.FoodCount; i++)
            {
                int row = i / 2, col = i % 2;
                RectangleF card = new RectangleF(col * (colW + 10), y + row * 82, colW, 74);
                DrawTreatCard(ui, care, CapriCare.Catalog[i], card, "FEED");
            }

            float giftsTop = y + 3 * 82 + 6;
            ui.BeginRise(Change, 2, dir, GlassMoves.RiseX);
            float gy = Band(ui, giftsTop, "GIFTS", "5 keepsakes");
            ui.EndRise();

            for (int k = 0; k < CapriCare.GiftCount; k++)
            {
                int id = CapriCare.GiftFirst + k;
                int row = k / 2, col = k % 2;
                RectangleF card = new RectangleF(col * (colW + 10), gy + row * 82, colW, 74);
                DrawTreatCard(ui, care, CapriCare.Catalog[id], card, "GIFT");
            }

            RectangleF promo = new RectangleF(colW + 10, gy + 2 * 82, colW, 74);
            g.Fill(GlassPath.CutBottomRight(promo, 9), Color.FromArgb(165, 10, 32, 38));
            g.Fill(GlassPath.RimBottomRight(promo, 9, 1), Color.FromArgb(145, cyan));
            Put(g, "PAD UPGRADES", treatTitle, cyan, promo.X + 10, promo.Y + 17, promo.Width - 20);
            Put(g, "Fridge, Lamp, Cat, Garden & Coop", mono10, dim, promo.X + 10, promo.Y + 35, promo.Width - 20, GlassAlign.Left, true);
            if (ui.KTone("points.treats.pad2", new RectangleF(promo.Right - 106, promo.Y + 46, 96, 22), "OPEN PAD \u203a", 1) && Window != null)
                Window.OpenPad();
        }

        private static void DrawCareMeter(GlassCanvas g, float x, float y, float width, string label, float value, Color colour)
        {
            Put(g, label, subLabel, dim, x, y + 6, 44);
            Put(g, ((int)Math.Round(value)) + "%", mono10, colour, x + 46, y + 6, width - 46, GlassAlign.Right);
            g.Fill(new RectangleF(x, y + 16, width, 4), track);
            float fillW = width * Math.Max(0f, Math.Min(1f, value / 100f));
            if (fillW > 0) g.Fill(new RectangleF(x, y + 16, fillW, 4), colour);
        }

        private void DrawTreatCard(GlassUi ui, CapriCare care, TreatItem item, RectangleF card, string cta)
        {
            GlassCanvas g = ui.G;
            bool canBuy = shop.Balance >= item.Cost;
            int given = care.CountOf(item.Id);
            Color rim = canBuy ? Color.FromArgb(128, red) : Color.FromArgb(62, red);
            g.Fill(GlassPath.CutBottomRight(card, 9), Color.FromArgb(168, 28, 10, 16));
            g.Fill(GlassPath.RimBottomRight(card, 9, 1), rim);

            float countW = given > 0 ? 34 : 0;
            Put(g, item.Name.ToUpperInvariant(), treatTitle, ink, card.X + 10, card.Y + 16, card.Width - 20 - countW, GlassAlign.Left, true);
            if (given > 0)
                Put(g, "\u00d7" + given, mono10, cyan, card.Right - 42, card.Y + 16, 32, GlassAlign.Right);

            Put(g, item.EffectTag, mono10, dim, card.X + 10, card.Y + 34, card.Width - 20, GlassAlign.Left, true);
            Put(g, item.Cost + " PTS", payFont, canBuy ? cyan : dim, card.X + 10, card.Y + 57, 94);

            RectangleF btn = new RectangleF(card.Right - 82, card.Y + 46, 72, 22);
            if (!canBuy) g.PushOpacity(.4f);
            bool click = ui.Button("points.treat." + item.Id, btn, cta, canBuy ? GlassButton.KSmall : GlassButton.KSmall);
            if (!canBuy) g.Pop();
            if (click)
            {
                if (!canBuy) ui.Cue("denied");
                else if (Window != null) Window.GiveTreat(item.Id);
            }
        }

        private void DrawDaily(GlassUi ui)
        {
            GlassCanvas g = ui.G;
            DateTimeOffset now = shop.Now;
            ui.BeginRise(Change, 0, dir, GlassMoves.RiseX);
            Mini(g, new RectangleF(0, 0, 438, 90));
            GlassCoin.Preview(g, 27, 45, 30, shop.Skin, shop.Sigil);
            Put(g, "DOUBLE OR NOTHING", titleFont, red, 52, 18, 300);
            string flips = shop.FlipsLeft(now) + " flips left today";
            Put(g, flips, mono115, dim, 52, 37, 261);
            if (shop.LastFlip >= 0)
            {
                float x = 52 + Wide(g, flips, mono115) + 6;
                g.Text("LAST", subLabel, dim, new RectangleF(x, 31.3f, 40, 11.4f), GlassAlign.Left, 1, false);
                string result = shop.LastFlip == 2 ? "WIN +" + shop.LastGain : "NOTHING +0";
                Put(g, result, Rj(11, .16f), shop.LastFlip == 2 ? cyan : red, x + Wide(g, "LAST", subLabel) + 6, 37, 140);
            }
            g.Text("Only this payout is at stake.", wrapNote, dim, new RectangleF(52, 48, 320, 16.1f), GlassAlign.Left, 1, false);
            g.Text("Your balance is never bet.", wrapNote, dim, new RectangleF(52, 64.1f, 320, 16.1f), GlassAlign.Left, 1, false);
            RectangleF toggle = new RectangleF(384, 34, 44, 22);
            if (ui.Hit(DoubleKey, toggle) && shop.SetDouble(!shop.Double)) ui.SwitchSound(shop.Double);
            bool on = shop.Double;
            g.Fill(toggle, on ? Color.FromArgb(31, 94, 240, 246) : Color.FromArgb(179, 40, 8, 14));
            g.Inset(toggle, on ? cyan : Color.FromArgb(179, 255, 95, 88), 1);
            float slide = ui.Anim.Value("points.knob", on ? 1f : 0f, 240, GlassEase.Snap, GlassKind.Move, ui.Now);
            Color knob = ui.Anim.Value("points.knob.c", on ? cyan : red, 150, GlassEase.Linear, GlassKind.Look, ui.Now);
            RectangleF pip = new RectangleF(387 + 22 * slide, 37, 16, 16);
            if (on) g.Blur(GlassPath.Rect(pip), Color.FromArgb(204, cyan), 4);
            g.Fill(pip, knob);
            ui.FocusRing(DoubleKey, toggle);
            ui.EndRise();

            ui.BeginRise(Change, 1, dir, GlassMoves.RiseX);
            float y = Band(ui, 100, "DAILY", "resets at midnight", "+" + shop.TodayTotal(now) + " / " + PointsShop.DailyMax);
            ui.EndRise();
            ui.BeginRise(Change, 2, dir, GlassMoves.RiseX);
            for (int i = 0; i < PointsShop.Missions.Length; i++)
            {
                if (i == PointsShop.Computer) Arcade(ui, y + i * 45);
                Mission(ui, i, y + (i < PointsShop.Computer ? i : i + 1) * 45, now);
            }
            ui.EndRise();
        }

        private void Arcade(GlassUi ui, float y)
        {
            GlassCanvas g = ui.G;
            g.PushOpacity(.55f);
            Put(g, "ARCADE ROUNDS", missionFont, ink, 2, y + 13, 237);
            float x = 2 + Wide(g, "ARCADE ROUNDS", missionFont) + 8, w = Wide(g, "AFTER 1.0", afterFont) + 10;
            Tag(g, new RectangleF(x, y + 5, w, 16), "AFTER 1.0", afterFont, gold, Color.FromArgb(153, 244, 214, 70));
            Put(g, "TODAY 0/4", mono11, dim, 238, y + 13, 79, GlassAlign.Right);
            Put(g, "+3 / 3 ROUNDS", payFont, cyan, 325, y + 13, edge - 325, GlassAlign.Right);
            string state = "PING PONG, SNAKE, BREAKOUT…";
            float stateW = Math.Max(118, Wide(g, state, stateFont)), stateX = edge - stateW, progX = stateX - 5 - 68;
            Bar(g, 2, y + 29.5f, progX - 8 - 2, 0, red);
            Put(g, "0/3", progFont, ink, progX, y + 31, 68, GlassAlign.Right);
            Put(g, state, stateFont, dim, stateX, y + 31, stateW, GlassAlign.Right);
            g.Fill(new RectangleF(0, y + 44, 438, 1), Color.FromArgb(41, 255, 95, 88));
            g.Pop();
        }

        private void Mission(GlassUi ui, int id, float y, DateTimeOffset now)
        {
            GlassCanvas g = ui.G;
            int today = shop.Today(id, now), max = PointsShop.Limits[id], progress = shop.Progress(id), goal = PointsShop.Goals[id];
            bool capped = today >= max;
            int meter = goal == 1 ? today : capped ? goal : progress, meterMax = goal == 1 ? max : goal;
            string value = id == PointsShop.Company ? (meter / 60000) + "/60 MIN" : meter + "/" + meterMax;
            string status = shop.Status(id, now);
            Color statusInk = capped ? dim : cyan, bar = capped ? Color.FromArgb(140, 201, 116, 111) : red;
            if (capped) status = "DONE · BACK AT MIDNIGHT";
            else if (id == PointsShop.Company)
            {
                if (status == null) status = "COUNTING";
                else
                {
                    status = status == "Paused while you're away" ? "PAUSED WHILE YOU’RE AWAY" : "PAUSED · ASLEEP OR HIDDEN";
                    statusInk = bar = gold;
                }
            }
            else if (status == null) status = meter > 0 ? "ON ITS WAY" : "NOT STARTED";
            if (id == PointsShop.Pats && status.StartsWith("Cooldown", StringComparison.Ordinal)) statusInk = bar = gold;
            if (status == "NOT STARTED") statusInk = dim;
            Put(g, PointsShop.Missions[id].ToUpperInvariant(), missionFont, ink, 2, y + 13, 237);
            Put(g, "TODAY " + today + "/" + max + (id == PointsShop.Company ? " H" : ""), mono11, dim, 238, y + 13, 79, GlassAlign.Right);
            Put(g, dailyPay[id], payFont, cyan, 325, y + 13, edge - 325, GlassAlign.Right);
            status = status.ToUpperInvariant();
            float stateW = Math.Max(118, Wide(g, status, stateFont)), stateX = edge - stateW, progX = stateX - 5 - 68;
            Bar(g, 2, y + 29.5f, progX - 8 - 2, (float)meter / meterMax, bar);
            Put(g, value, progFont, ink, progX, y + 31, 68, GlassAlign.Right);
            Put(g, status, stateFont, statusInk, stateX, y + 31, stateW, GlassAlign.Right);
            g.Fill(new RectangleF(0, y + 44, 438, 1), Color.FromArgb(41, 255, 95, 88));
        }

        private void Spin(GlassUi ui, float cx, float cy)
        {
            GlassCanvas g = ui.G;
            GlassPath arc = new GlassPath().Move(cx, cy - 4).Arc(4, 4, 0, false, true, cx + 4, cy).Arc(4, 4, 0, false, true, cx, cy + 4).Arc(4, 4, 0, false, true, cx - 4, cy);
            g.Save();
            if (GlassUi.Full) g.RotateAt((float)(ui.Now % 700) / 700 * 360, cx, cy);
            g.Stroke(arc, cyan, 1.5f);
            g.Restore();
        }

        private void DrawOneTime(GlassUi ui)
        {
            GlassCanvas g = ui.G;
            ui.BeginRise(Change, 0, dir, GlassMoves.RiseX);
            float y = Band(ui, 0, "FOLLOW", "once each");
            ui.EndRise();
            ui.BeginRise(Change, 1, dir, GlassMoves.RiseX);
            for (int slot = 0; slot < PointsShop.FollowOrder.Length; slot++, y += 47)
            {
                int i = PointsShop.FollowOrder[slot];
                PointsFollow row = PointsShop.Follows[i];
                string state = shop.FollowState(i);
                bool done = state == PointsShop.Done, checking = state == PointsShop.Checking, failed = state != null && !done && !checking;
                string words = done ? "DONE" : checking ? "CHECK" : failed ? "TRY AGAIN" : "CHECK";
                if (checking) words = "CHECKING";
                float w = ui.ButtonFit(words, GlassButton.KSmall), left = edge - 6 - w;
                float openW = ui.ButtonFit("OPEN", GlassButton.KSmall), openLeft = left - 6 - openW;
                string pay = "+" + row.Pay;
                float payW = Wide(g, pay, plusPay);
                Put(g, pay, plusPay, cyan, openLeft - 8 - payW, y + 23, payW + 4);
                string open = "points.follow.open." + i;
                RectangleF name = new RectangleF(8, y + 4, openLeft - 8 - payW - 14, 18);
                if (ui.Hit(open, name) && Window != null) Window.OpenPointsFollow(i);
                Put(g, row.Name.ToUpperInvariant(), followFont, done || ui.IsHot(open) ? (done ? dim : hotInk) : ink, 8, y + 14, name.Width, GlassAlign.Left, true);
                string note = done ? "DONE" : checking ? "CHECKING THE PHOTO…" : ask == i ? "Keep the window open, then press CHECK again." : failed ? state : "Click OPEN, then CHECK";
                Color noteInk = done || checking ? cyan : ask == i || failed ? gold : dim;
                float noteX = 8;
                if (checking)
                {
                    Spin(ui, 12.5f, y + 31);
                    noteX = 22;
                }
                Put(g, note, mono11, noteInk, noteX, y + 31, openLeft - 14 - noteX, GlassAlign.Left, true);
                if (ui.Button("points.follow.openbtn." + i, new RectangleF(openLeft, y + 11, openW, 24), "OPEN", GlassButton.KSmall) && Window != null) Window.OpenPointsFollow(i);
                g.PushOpacity(done || checking ? .4f : 1);
                RectangleF button = new RectangleF(left, y + 11, w, 24);
                if (done || checking ? ui.Button("points.follow.check." + i, button, words, GlassButton.KSmall) : ui.KTone("points.follow.check." + i, button, words, 1))
                {
                    if (done || checking) ui.Cue("denied");
                    else if (ask != i)
                    {
                        ask = i;
                        if (Window != null) Window.ExplainPointsFollow();
                    }
                    else
                    {
                        ask = -1;
                        if (Window != null) Window.CheckPointsFollow(i);
                    }
                }
                g.Pop();
                g.Fill(new RectangleF(0, y + 46, edge, 1), faint);
            }
            ui.EndRise();
            ui.BeginRise(Change, 2, dir, GlassMoves.RiseX);
            g.Text("CHECK: open the profile, then she asks to take one photo", wrapNote, dim, new RectangleF(0, y + 10, edge, 16.1f), GlassAlign.Left, 1, false);
            g.Text("of your front window and her AI looks for the follow.", wrapNote, dim, new RectangleF(0, y + 26.1f, edge, 16.1f), GlassAlign.Left, 1, false);
            ui.EndRise();
            y += 10 + 32.2f + 10;
            ui.BeginRise(Change, 3, dir, GlassMoves.RiseX);
            y = Band(ui, y, "MILESTONES", "for good");
            ui.EndRise();
            ui.BeginRise(Change, 4, dir, GlassMoves.RiseX);
            DateTimeOffset now = shop.Now;
            for (int k = 0; k < PointsShop.MileOrder.Length; k++, y += 47)
            {
                int i = PointsShop.MileOrder[k], progress = shop.MileProgress(i, now), goal = PointsShop.MileGoals[i];
                bool done = shop.MileDone(i);
                string pay = "+" + PointsShop.MilePay[i];
                float payW = Wide(g, pay, plusPay), payLeft = edge - 6 - payW;
                Put(g, PointsShop.Milestones[i].ToUpperInvariant(), followFont, done ? dim : ink, 8, y + 14, payLeft - 120);
                Put(g, done ? "DONE" : progress + " / " + goal, mono11, done ? cyan : dim, 8, y + 31, 120);
                Bar(g, payLeft - 10 - 90, y + 22.5f, 90, (float)progress / goal, done ? cyan : red);
                Put(g, pay, plusPay, cyan, payLeft, y + 23, payW + 4);
                g.Fill(new RectangleF(0, y + 46, edge, 1), faint);
            }
            ui.EndRise();
        }

        private void DrawRewards(GlassUi ui)
        {
            GlassCanvas g = ui.G;
            ui.BeginRise(Change, 0, dir, GlassMoves.RiseX);
            float y = Band(ui, 0, "LOOKS", "on her ID card");
            ui.EndRise();
            ui.BeginRise(Change, 1, dir, GlassMoves.RiseX);
            for (int i = 0; i <= PointsShop.Frame; i++, y += 35)
            {
                bool equipped = shop.Equipped(i), owned = shop.Owned(i);
                RectangleF row = new RectangleF(0, y, edge, 34);
                if (equipped)
                {
                    g.Fill(row, Color.FromArgb(13, 94, 240, 246));
                    g.Inset(row, Color.FromArgb(89, 94, 240, 246), 1);
                }
                Put(g, i == PointsShop.Frame ? "FRAME" : "TITLE", kindFont, dim, 8, y + 17, 62);
                if (i == PointsShop.Frame)
                {
                    RectangleF swatch = new RectangleF(80, y + 8, 62, 18);
                    g.Fill(swatch, frameHatch, swatch);
                    g.Inset(swatch, gold, 2);
                }
                else
                {
                    string title = PointsShop.Rewards[i];
                    bool legend = i == 3;
                    float w = Wide(g, title, whenFont) + 12;
                    Tag(g, new RectangleF(80, y + 8, w, 18), title, whenFont, legend ? gold : ink, legend ? Color.FromArgb(179, 244, 214, 70) : Color.FromArgb(153, 255, 95, 88));
                }
                RewardButton(ui, i, edge - 6, y + 5, 24, false);
                if (!equipped)
                {
                    string reason = owned ? "owned" : "need " + Math.Max(0, PointsShop.Prices[i] - shop.Balance) + " more";
                    float rw = Wide(g, reason, mono115), bw = ButtonWidth(ui, i, false);
                    Put(g, reason, mono115, dim, edge - 6 - bw - 10 - rw, y + 17, rw + 4);
                }
            }
            ui.EndRise();
            y += 10;
            ui.BeginRise(Change, 2, dir, GlassMoves.RiseX);
            y = Band(ui, y, "DOUBLE OR NOTHING SKINS");
            ui.EndRise();
            ui.BeginRise(Change, 3, dir, GlassMoves.RiseX);
            Looks(ui, y, PointsShop.Gunmetal, PointsShop.Holo, true);
            ui.EndRise();
            y += 108;
            ui.BeginRise(Change, 4, dir, GlassMoves.RiseX);
            y = Band(ui, y, "SIGIL COLOUR");
            ui.EndRise();
            ui.BeginRise(Change, 5, dir, GlassMoves.RiseX);
            Looks(ui, y, PointsShop.Cyan, PointsShop.GoldSigil, false);
            ui.EndRise();
            y += 108;
            ui.BeginRise(Change, 6, dir, GlassMoves.RiseX);
            RectangleF lockRow = new RectangleF(0, y, edge, 32);
            g.Inset(lockRow, Color.FromArgb(51, 255, 95, 88), 1);
            Lock(g, 8, lockRow.Y + 9.5f, 13, dim);
            Put(g, "MAINFRAME THEMES", lockFont, dim, 29, lockRow.Y + 16, 200);
            float aw = Wide(g, "AFTER 1.0", afterFont) + 10;
            Tag(g, new RectangleF(edge - 8 - aw, lockRow.Y + 8, aw, 16), "AFTER 1.0", afterFont, gold, Color.FromArgb(153, 244, 214, 70));
            ui.EndRise();
        }

        private void Looks(GlassUi ui, float y, int first, int last, bool skins)
        {
            GlassCanvas g = ui.G;
            int n = last - first + 1, gap = 8;
            float width = (edge - (n - 1) * gap) / (float)n;
            for (int id = first; id <= last; id++)
            {
                float x = (id - first) * (width + gap);
                bool equipped = shop.Equipped(id);
                RectangleF tile = new RectangleF(x, y, width, 98);
                g.Fill(tile, equipped ? Color.FromArgb(13, 94, 240, 246) : Color.FromArgb(31, 90, 18, 28));
                g.Inset(tile, equipped ? Color.FromArgb(153, 94, 240, 246) : Color.FromArgb(61, 255, 95, 88), 1);
                GlassCoin.Preview(g, x + width / 2, y + 27, 36, skins ? id : shop.Skin, skins ? shop.Sigil : id);
                Put(g, PointsShop.Rewards[id], tileFont, ink, x + 3, y + 56.5f, width - 6, GlassAlign.Center);
                float bw = ButtonWidth(ui, id, true);
                RewardButton(ui, id, x + width / 2 + bw / 2, y + 68, 22, true);
            }
        }

        private string RewardWords(int id, bool tile)
        {
            bool owned = shop.Owned(id), equipped = shop.Equipped(id);
            string price = PointsShop.Prices[id].ToString();
            if (equipped) return tile ? "ON" : "EQUIPPED";
            if (owned) return tile ? "USE" : "EQUIP";
            return confirm == id ? (tile ? "BUY " + price + "?" : "BUY FOR " + price + "?") : price + " PTS";
        }

        private float ButtonWidth(GlassUi ui, int id, bool tile)
        {
            string words = RewardWords(id, tile);
            if (shop.Owned(id)) return ui.ButtonFit(words, GlassButton.KSmall);
            return (float)Math.Ceiling(ui.G.Measure(words, ctaFont, 1000, 1).Width) + 22;
        }

        private void RewardButton(GlassUi ui, int id, float right, float top, float height, bool tile)
        {
            bool owned = shop.Owned(id), equipped = shop.Equipped(id);
            string words = RewardWords(id, tile), reason = owned ? null : shop.BuyReason(id);
            float w = ButtonWidth(ui, id, tile);
            RectangleF box = new RectangleF(right - w, top, w, height);
            string key = "points.reward." + id;
            bool click;
            if (equipped) click = ui.KTone(key, box, words, 2);
            else if (owned) click = ui.Button(key, box, words, GlassButton.KSmall);
            else
            {
                if (reason != null) ui.G.PushOpacity(.4f);
                click = ui.Button(key, box, words, GlassButton.CtaSmall);
                if (reason != null) ui.G.Pop();
            }
            if (!click) return;
            if (reason != null) { ui.Cue("denied"); confirm = -1; }
            else if (owned || confirm == id)
            {
                bool saved = owned ? shop.Equip(id) : shop.Buy(id) == null;
                ui.Cue(saved ? "saved" : "denied");
                confirm = -1;
            }
            else confirm = id;
            if (Window != null) Window.Changed();
        }
    }
}
