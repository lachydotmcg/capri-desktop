using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        internal static readonly Regex VergilMention = new Regex(@"\bvergil(?:'?s)?\b|\bdevil[\s-]*may[\s-]*cry\b", RegexOptions.IgnoreCase);
        internal static readonly Regex VergilHeard = new Regex(@"\bvirgil(?:'?s)?\b", RegexOptions.IgnoreCase);
        private EmoteWindow emote;
        private double chairVeil = -1;

        internal EmoteWindow EmoteNow { get { return emote; } }

        internal static bool Mentions(string text, bool spoken) { return VergilMention.IsMatch(text ?? "") || spoken && VergilHeard.IsMatch(text ?? ""); }

        internal static bool EmoteName(string name) { return name == "chair" || name == "heart"; }

        private PointF ChairFoot()
        {
            bool sat = seat != null;
            float x = Position.X + Px(body.Centre.X);
            float ground = sat ? Hip.Y : Position.Y + Px(body.Size * StandY);
            return new PointF(x, ground);
        }

        private Rectangle ScreenRect(PointF at)
        {
            Avalonia.Platform.Screen screen = Screens == null ? null : Screens.ScreenFromPoint(new PixelPoint((int)at.X, (int)at.Y)) ?? Screens.Primary;
            return screen == null ? new Rectangle(0, 0, 1920, 1080) : new Rectangle(screen.Bounds.X, screen.Bounds.Y, screen.Bounds.Width, screen.Bounds.Height);
        }

        private string PlayEmote(string name)
        {
            if (GlassMotion.Effective == GlassMotionMode.Off) return name == "heart" ? "My Motion setting is off, so no heart this time." : "My Motion setting is off, so I'm staying put.";
            if (ModList != null && ModList.CompanionOn != null) return name == "heart" ? "Sending love your way." : "I don't have a chair to sit on.";
            if (name == "chair" && emote != null && emote.Playing && emote.Name == name) return "Pulling up a chair.";
            EmoteClip what;
            try { what = EmoteClip.Load(name); }
            catch (Exception) { what = null; }
            if (what == null) return "I couldn't do that one just now.";
            if (emote == null) emote = new EmoteWindow();
            else emote.Stop();
            if (name == "heart")
            {
                Rectangle bounds = ScreenRect(MiddleNow());
                emote.Play(what, EmoteWindow.HeartPlace(what, bounds), new EmotePlace(), bounds, -1, null, null, null);
                return "Here, a little heart for you.";
            }
            ComeBack();
            if (hanging) LetGo();
            PointF foot = ChairFoot();
            Rectangle area = ScreenRect(foot);
            bool mirrored = foot.X - area.Left < area.Width / 2f;
            EmotePlace seated = EmoteWindow.ChairPlace(foot, Px(body.Size), mirrored);
            Rectangle chairBody = Rectangle.Round(seated.On(EmoteWindow.ChairBody));
            PixelPoint at = Position;
            double delay = 0;
            CapriDesktop.Gdi.Bitmap self = TravelPicture();
            ribbons.Stop();
            if (self != null && LeaveAs(self, true))
                delay = Math.Max(0, ribbons.Go(new PointF(chairBody.Left + chairBody.Width / 2f, chairBody.Top + chairBody.Height / 2f), null, 1, mirrored) - EmoteWindow.SweepFrom / EmoteClip.Fps);
            double veil = Now + 3600;
            Veil(veil);
            chairVeil = veil;
            bool back = false;
            emote.Play(what, seated, EmoteWindow.CloseupPlace(what, area, mirrored), area, EmoteWindow.ChairHold,
                delegate { return !Talk.Quiet; },
                delegate { return back || Position == at && !away && IsVisible; },
                delegate { ChairDone(veil); },
                delay, EmoteWindow.ChairLeave, delegate { back = ChairReturn(veil, chairBody); });
            return "Pulling up a chair.";
        }

        private bool ChairReturn(double veil, Rectangle chairBody)
        {
            if (quitting || chairVeil != veil || GlassMotion.Effective == GlassMotionMode.Off) return false;
            chairVeil = -1;
            Unveil();
            if (EffectsOn)
            {
                CapriDesktop.Gdi.Bitmap empty = new CapriDesktop.Gdi.Bitmap(Math.Max(1, Px(Bounds.Width)), Math.Max(1, Px(Bounds.Height)));
                using (CapriDesktop.Gdi.Graphics clear = CapriDesktop.Gdi.Graphics.FromImage(empty)) clear.Clear(Color.Transparent);
                ribbons.Stop();
                ribbons.Leave(empty, new System.Drawing.Point(Position.X, Position.Y), chairBody, ArtColour(ArtColors.Usual[ArtColors.Hair]), ArtColour(ArtColors.Usual[ArtColors.Accent]), Px(body.Size));
                Veil(-1);
            }
            bool standing = seat == null && !hanging && !lying && !walking;
            if (standing && clip != dance) Arrive(true);
            else if (seat != null && !lying) { Play(perchArrive); ArriveAs(true); }
            else Unveil();
            return true;
        }

        private void ChairDone(double veil)
        {
            if (quitting || chairVeil != veil) return;
            chairVeil = -1;
            Unveil();
            bool standing = seat == null && !hanging && !lying && !walking && (clip == idle || clip == grin || clip == glitch || clip == dance);
            if (standing && clip != dance && GlassMotion.Effective != GlassMotionMode.Off) Arrive(true);
        }

        private void EmoteOnMention(string text, bool spoken)
        {
            if (!Mentions(text, spoken) || away || !IsVisible) return;
            PlayEmote("chair");
        }

        internal void EmoteChecks(List<string> checks)
        {
            EmoteClip chair = EmoteClip.Load("chair"), heart = EmoteClip.Load("heart");
            if (chair == null || heart == null) throw new Exception("Her emotes aren't in the Linux build.");
            if (chair.Count != 301 || heart.Count != 105 || chair.Width != 960 || chair.Height != 540 || heart.Width != 1920 || heart.Height != 1080) throw new Exception("Her emotes aren't their clips: " + chair.Count + " and " + heart.Count + " frames.");
            Rectangle stage = new Rectangle(0, 0, 900, 600);
            PointF foot = new PointF(620, 560);
            int black = 0, red = 0, grey = 0, faint = 0;
            using (CapriDesktop.Gdi.Bitmap frame = EmoteWindow.Frame(chair, 200, EmoteWindow.ChairPlace(foot, 240, false), stage))
                for (int y = 0; y < frame.Height; y += 2)
                    for (int x = 0; x < frame.Width; x += 2)
                    {
                        Color pixel = frame.GetPixel(x, y);
                        if (pixel.A > 230 && pixel.R < 40 && pixel.G < 40 && pixel.B < 40) black++;
                        else if (pixel.A > 230 && pixel.R > 200 && pixel.G < 60) red++;
                        else if (pixel.A > 230 && Math.Abs(pixel.R - pixel.G) < 14 && Math.Abs(pixel.G - pixel.B) < 14 && pixel.R > 70) grey++;
                        if (pixel.A > 0 && (x < 300 || y < 300)) faint++;
                    }
            if (black < 150 || red < 750 || grey < 375 || faint != 0) throw new Exception("Her chair frame was drawn wrong on Linux: " + black + " black, " + red + " red, " + grey + " grey, " + faint + " lit where nothing's drawn");
            foreach (string said in new[] { "what do you think about devil may cry", "vergil", "I love devil-may-cry 5" })
                if (!VergilMention.IsMatch(said)) throw new Exception("\"" + said + "\" wasn't a mention of Vergil.");
            foreach (string said in new[] { "my friend Virgil", "may cry", "the devil wears prada" })
                if (VergilMention.IsMatch(said)) throw new Exception("\"" + said + "\" was taken for Vergil.");
            string tool;
            ToolArguments args;
            if (!Hands.Heard("can you sit on a chair", out tool, out args) || tool != "animate" || args.Name != "chair" || !Hands.Heard("make me a heart", out tool, out args) || args.Name != "heart") throw new Exception("Asking for her chair or heart didn't reach her animate tool.");
            chair.Release();
            heart.Release();
            Func<bool> effectsWas = TravelEffects;
            try
            {
                TravelEffects = delegate { return true; };
                string line = Animate("heart");
                if (line != "Here, a little heart for you." || emote == null || !emote.Playing || emote.Name != "heart") throw new Exception("Her heart didn't play: " + line);
                TravelPump(() => emote.FramesShown >= 5 && emote.Visible, 3000);
                if (emote.FramesShown < 5 || !emote.Visible || X11Through.Ready && !emote.Through || emote.Ended != null) throw new Exception("Her heart didn't reach the screen click-through: " + emote.FramesShown + " frames, " + emote.Ended);
                emote.Stop();
                if (IsVisible && seat == null && !lying)
                {
                    line = Animate("chair");
                    if (line != "Pulling up a chair." || !emote.Playing || emote.Name != "chair" || !Veiled) throw new Exception("Asked to sit on a chair she said \"" + line + "\".");
                    if (Animate("chair") != "Pulling up a chair.") throw new Exception("Asked again, her chair started over.");
                    TravelPump(() => emote.At >= 12 && emote.Visible, 4000);
                    if (emote.At < 12 || !emote.Visible) throw new Exception("Her chair didn't play: frame " + emote.At);
                    emote.Stop();
                    TravelPump(() => !Veiled, 3000);
                    if (emote.Playing || Veiled) throw new Exception("Out of her chair she didn't come back.");
                    EmoteOnMention("Capri, what do you think about Devil May Cry?", false);
                    if (!emote.Playing || emote.Name != "chair") throw new Exception("Devil May Cry didn't put her in her chair.");
                    emote.Stop();
                    EmoteOnMention("my friend Virgil may cry", false);
                    if (emote.Playing) throw new Exception("Virgil put her in her chair.");
                }
            }
            finally
            {
                TravelEffects = effectsWas;
                if (emote != null) emote.Stop();
                CancelTravel();
            }
            checks.Add("PASS her emotes on Linux: her chair and heart clips load from the build, the chair is drawn at her size, the heart plays over her screen click-through, asking or mentioning Vergil sits her in her chair and she comes back after");
        }
    }
}
