using System;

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
        }

        // Her face for taking over apps, and on the call windows, which stay made between calls.
        private void WearFace()
        {
            Takeover.Face = CompanionArt.Face();
            if (callPanel != null && !callPanel.IsDisposed) callPanel.Wear(Takeover.Face);
            if (callPill != null && !callPill.IsDisposed) callPill.Wear(Takeover.Face);
        }
    }
}
