using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using Avalonia;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember(EmitDefaultValue = false)] internal string IntroPick, DoorVersion;
    }

    internal sealed partial class Pet
    {
        private const double LongestIntro = 15, IntroWait = 8;
        internal static Func<bool> HersNow = delegate { return true; };
        private IntroScreen introScreen;
        private bool doorPending;

        internal static bool ArtHers { get { return HersNow(); } }
        internal IntroScreen IntroNow { get { return introScreen; } }
        internal bool IntroRunning { get { return introScreen != null; } }

        internal static bool StandsIn(Clip shown, Clip stand)
        {
            if (shown == null || shown == stand || stand.Old || !StandIns.ContainsKey(shown.Title)) return false;
            return !SkinShips(shown.Title);
        }

        private void SetUpIntros()
        {
            HersNow = delegate { return ModList == null || ModList.CompanionOn == null; };
            DoorIntro.Screens = delegate { List<System.Drawing.Rectangle> all = new List<System.Drawing.Rectangle>(); if (Screens != null) foreach (Avalonia.Platform.Screen one in Screens.All) all.Add(new System.Drawing.Rectangle(one.Bounds.X, one.Bounds.Y, one.Bounds.Width, one.Bounds.Height)); return all; };
            DoorIntro.WorkAreas = delegate { List<System.Drawing.Rectangle> all = new List<System.Drawing.Rectangle>(); if (Screens != null) foreach (Avalonia.Platform.Screen one in Screens.All) { PixelRect work = X11Safety.Work(one); all.Add(new System.Drawing.Rectangle(work.X, work.Y, work.Width, work.Height)); } return all; };
            if (fresh && Saved.DoorVersion != DoorIntro.Version) { Saved.DoorVersion = DoorIntro.Version; Save(); }
            doorPending = !fresh && Program.Smoke == null && Saved.DoorVersion != DoorIntro.Version;
        }

        internal string IntroPick
        {
            get
            {
                string picked = Saved.IntroPick;
                if (picked == null || picked == Intros.FromMods) return Intros.Default;
                return Intros.Known(picked) && Intros.Offered(picked) ? picked : Intros.Default;
            }
        }

        internal static string[] IntroChoices()
        {
            List<string> offered = new List<string>();
            foreach (string id in Intros.Built) if (Intros.Offered(id)) offered.Add(id);
            return offered.ToArray();
        }

        internal void SetIntroPick(string id, bool enable = false)
        {
            if (!Intros.Known(id) || id == Intros.FromMods) return;
            Saved.IntroPick = id;
            if (enable) Saved.NoIntro = false;
            Save();
            NotifySettings();
        }

        private DoorIntro NewDoor(bool popups) { return new DoorIntro(sleep, wake, idle, Path.Combine(folder, "sounds", "intro"), popups); }

        private ICapriIntro PickedIntro(string pick)
        {
            if (pick == Intros.Door) return NewDoor(true);
            return Intros.IsArt(pick) ? ArtIntro.Make(pick) : null;
        }

        internal void PlayIntroNow(string id)
        {
            if (introScreen != null || !Intros.Known(id) || id == Intros.Classic || id == Intros.FromMods) return;
            ICapriIntro intro = PickedIntro(id);
            if (intro == null) return;
            if (away) { RunIntro(intro, delegate { }); return; }
            Veil(Now + LongestIntro + 5);
            RunIntro(intro, delegate { Unveil(); if (!quitting) Arrive(true); });
        }

        private bool HoldForIntro(Action arrival)
        {
            if (Program.Smoke != null || GlassMotion.Effective == GlassMotionMode.Off || Saved.NoIntro || away) return false;
            string pick = IntroPick;
            if (!doorPending && pick == Intros.Classic) return false;
            string startup = Intros.AtStartup(pick, doorPending);
            if (doorPending)
            {
                doorPending = false;
                Saved.DoorVersion = DoorIntro.Version;
                Save();
            }
            ICapriIntro intro = PickedIntro(startup);
            if (intro == null) return false;
            Veil(Now + IntroWait + LongestIntro + 5);
            RunIntro(intro, delegate { Unveil(); arrival(); });
            return true;
        }

        private System.Drawing.Rectangle IntroStage(out System.Drawing.Rectangle her)
        {
            System.Drawing.Rectangle screen = ScreenRect(MiddleNow());
            int size = Px(body.Size);
            System.Drawing.PointF middle = MiddleNow();
            her = new System.Drawing.Rectangle((int)middle.X - size / 4 - screen.X, (int)middle.Y - size / 2 - screen.Y, Math.Max(1, size / 2), Math.Max(1, size));
            return screen;
        }

        private void RunIntro(ICapriIntro intro, Action done)
        {
            System.Drawing.Rectangle her;
            System.Drawing.Rectangle screen = IntroStage(out her);
            ArtIntro art = intro as ArtIntro;
            double length;
            try { length = Math.Max(0, Math.Min(LongestIntro, intro.Seconds)); }
            catch (Exception error) { Brain.Log("intro", -1, error.ToString()); length = 0; }
            Action finished = delegate
            {
                introScreen = null;
                DoorIntro door = intro as DoorIntro;
                if (door != null) door.Stop();
                if (art != null) art.Dispose();
                if (done != null) done();
            };
            if (length <= 0) { finished(); return; }
            Action waiting = null;
            if (art != null && Program.Smoke == null && ArtIntro.Waits(art.Id))
            {
                art.WaitForClick();
                waiting = delegate { if (veiled && veilUntil >= 0) veilUntil = Math.Max(veilUntil, Now + LongestIntro + 5); };
            }
            IntroScreen playing = new IntroScreen(intro, screen, her, length, finished, waiting);
            introScreen = playing;
            playing.Begin();
            if (introScreen == playing && art != null && art.Id == Intros.Holocall) HolocallOpening();
        }

        private static void HolocallOpening()
        {
            int gain = Sfx.Level;
            Action<short[]> output = Sfx.Out;
            if (Program.Smoke != null || gain <= 0 || output == null) return;
            try
            {
                using (Stream raw = typeof(Pet).Assembly.GetManifestResourceStream("Capri.Holo.opening.pcm"))
                {
                    if (raw == null || raw.Length < 2 || raw.Length % 2 != 0) return;
                    using (BinaryReader reader = new BinaryReader(raw))
                    {
                        short[] samples = new short[raw.Length / 2];
                        for (int i = 0; i < samples.Length; i++) samples[i] = (short)(reader.ReadInt16() * Math.Min(gain, 100) / 100);
                        output(samples);
                    }
                }
            }
            catch (IOException error) { Brain.Log("holocall sound", -1, error.Message); }
        }

        internal void IntroChecks(List<string> checks)
        {
            foreach (string id in new[] { Intros.Peek, Intros.Plug, "up-close", Intros.Holocall })
                if (ArtIntro.Frames(id) < 10 || !Intros.Offered(id)) throw new Exception("Her " + id + " intro isn't in the Linux build: " + ArtIntro.Frames(id) + " frames.");
            if (Intros.Default != Intros.Plug || Array.IndexOf(IntroChoices(), Intros.Door) < 0 || Array.IndexOf(IntroChoices(), Intros.Classic) < 0) throw new Exception("Her Linux intros don't offer what Windows does.");
            using (ArtFrame peek = ArtFrame.Load(Intros.Peek, 5, new System.Drawing.Size(960, 540), ArtIntro.Cut(Intros.Peek, new System.Drawing.Rectangle(0, 0, 960, 540))))
                if (peek == null || peek.Picture.Width != 960 || peek.Picture.Height != 540) throw new Exception("A Peek frame didn't decode at its stage size.");
            using (ArtFrame holo = ArtFrame.Load(Intros.Holocall, 20, new System.Drawing.Size(960, 540), ArtIntro.Cut(Intros.Holocall, new System.Drawing.Rectangle(0, 0, 960, 540))))
            {
                if (holo == null) throw new Exception("Her holocall opening didn't decode.");
                if (holo.Picture.GetPixel(1, 1).A != 0) throw new Exception("Her holocall opening's black wasn't keyed out.");
            }
            string pickWas = Saved.IntroPick;
            try
            {
                SetIntroPick(Intros.Peek);
                if (IntroPick != Intros.Peek) throw new Exception("Picking Peek didn't stick.");
                SetIntroPick(Intros.FromMods);
                if (IntroPick != Intros.Peek) throw new Exception("Mod intros were picked on Linux.");
            }
            finally { Saved.IntroPick = pickWas; }
            bool ended = false;
            ArtIntro art = ArtIntro.Make(Intros.Peek);
            RunIntro(art, delegate { ended = true; });
            IntroScreen running = introScreen;
            TravelPump(() => running != null && running.Frames >= 3, 4000);
            if (running == null || running.Frames < 3 || running.Window == null || X11Through.Ready && !running.Window.Through) throw new Exception("Her Peek intro didn't play click-through: " + (running == null ? 0 : running.Frames) + " frames.");
            running.End();
            if (!ended || introScreen != null) throw new Exception("Her Peek intro didn't end cleanly.");
            ended = false;
            DoorIntro door = NewDoor(true);
            RunIntro(door, delegate { ended = true; });
            running = introScreen;
            TravelPump(() => door.PopupsOpen > 0 && running.Frames >= 5, 4000);
            if (running.Frames < 5 || door.PopupsMade == 0 || door.PopupsOpen == 0) throw new Exception("Her door didn't build with its alert pop-ups: " + running.Frames + " frames, " + door.PopupsOpen + " of " + door.PopupsMade + " pop-ups.");
            running.End();
            if (!ended || door.PopupsOpen != 0) throw new Exception("Her door left pop-ups behind.");
            checks.Add("PASS her intros on Linux: Plug in, Peek, Up close and the holocall opening are in the build and decode, the holocall's black is keyed out, Peek plays click-through and ends, and her door builds with its alert pop-ups and clears them");
        }
    }

    internal sealed partial class Mainframe
    {
        private void BuildIntros(int y)
        {
            Section("INTRO", 0, y);
            Named("Startup intro", 0, y + 24);
            string[] ids = Pet.IntroChoices();
            string[] names = Array.ConvertAll(ids, Intros.NameOf);
            NeonPicker pick = Picker("Startup intro", 184, y + 27, 172, () => Math.Max(0, Array.IndexOf(Pet.IntroChoices(), pet.IntroPick)), i => { string[] now = Pet.IntroChoices(); if (i >= 0 && i < now.Length) pet.SetIntroPick(now[i], true); });
            pick.Height = 22;
            pick.Options(names);
            Key("Play it now", 28, y + 55, 328, 22, delegate { pet.PlayIntroNow(pet.IntroPick); });
        }
    }
}
