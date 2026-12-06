using System;
using System.Drawing;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        private void CompanionSwitched()
        {
            kokoro.Style = CompanionPack.Style ?? LocalVoice.Find(preferences.VoiceStyle);
            // Her skin may still be the last companion's here; Reskinned sets her face again once it's changed.
            WearFace();
            if (presence != null) presence.Nudge();
            if (mainframe == null || mainframe.IsDisposed) return;
            ShowVoice(false);
            mainframe.ShowPersonality();
            MainframeGlass.Poke(mainframe);
        }

        // Her face for taking over apps, and on the call windows, which stay made between calls. The three share one picture,
        // made fresh each time; the old one is let go only once none of them still points at it. Everything that draws it runs
        // on this thread, so nothing is part way through drawing it here.
        private void WearFace()
        {
            Bitmap old = Takeover.Face;
            Takeover.Face = CompanionArt.Face();
            if (callPanel != null && !callPanel.IsDisposed) callPanel.Wear(Takeover.Face);
            if (callPill != null && !callPill.IsDisposed) callPill.Wear(Takeover.Face);
            if (old == null || old == Takeover.Face) return;
            if (callPanel != null && !callPanel.IsDisposed && callPanel.Face == old) return;
            if (callPill != null && !callPill.IsDisposed && callPill.Face == old) return;
            old.Dispose();
        }
    }
}
