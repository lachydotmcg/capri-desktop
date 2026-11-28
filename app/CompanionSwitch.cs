using System;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        private void CompanionSwitched()
        {
            kokoro.Style = CompanionPack.Style ?? LocalVoice.Find(preferences.VoiceStyle);
            // Her skin may still be the last companion's here; Reskinned sets her face again once it's changed.
            Takeover.Face = CompanionArt.Face();
            if (mainframe == null || mainframe.IsDisposed) return;
            ShowVoice(false);
            mainframe.ShowPersonality();
        }
    }
}
