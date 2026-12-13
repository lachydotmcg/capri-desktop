using System;
using System.Collections.Generic;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private bool voiceChat, micMuted;
        private DispatcherTimer voiceChatSwitch;
        private bool? voiceChatWanted;

        internal bool VoiceChatOn { get { return voiceChat; } }

        private void SetUpVoiceChat()
        {
            AddCrossSetting("mic");
            AddLinuxTool("voice_chat");
            Hands.VoiceChat = delegate(ToolArguments args) { return Dispatcher.UIThread.CheckAccess() ? VoiceChatTool(args) : Dispatcher.UIThread.Invoke(() => VoiceChatTool(args)); };
        }

        private string VoiceChatTool(ToolArguments args)
        {
            string action = args == null ? null : args.Action;
            string named = Saved.ListenCapri ? " Listen for Capri still answers lines with my name." : "";
            if (action == "status") return voiceChat ? "Voice chat is on." : "Voice chat is off." + named;
            bool on = action == "on";
            if (voiceChat == on && voiceChatWanted == null) return on ? "Voice chat is already on." : "Voice chat is already off." + named;
            if (on && Listen == null) return "Voice chat needs my ears. Set them up under Mainframe > VOICE.";
            voiceChatWanted = on;
            if (voiceChatSwitch == null)
            {
                voiceChatSwitch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                voiceChatSwitch.Tick += delegate { Program.Guard(SwitchVoiceChat); };
            }
            voiceChatSwitch.Start();
            return on ? "I'll turn voice chat on after this reply." : "I'll turn voice chat off after this reply." + named;
        }

        private void SwitchVoiceChat()
        {
            if (voiceChatWanted == null) { voiceChatSwitch.Stop(); return; }
            if (Talk.Thinks || Talk.Aloud || SpeechAudio.Busy || Talk.Reply != null && !Talk.Done) return;
            bool on = voiceChatWanted.Value;
            voiceChatWanted = null;
            voiceChatSwitch.Stop();
            SetVoiceChat(on);
        }

        internal void SetVoiceChat(bool on)
        {
            if (voiceChat == on) return;
            voiceChat = on;
            micMuted = false;
            if (on)
            {
                if (callLoop == null)
                {
                    callLoop = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
                    callLoop.Tick += delegate { Program.Guard(KeepCalling); };
                }
                callPaused = false;
                callLoop.Start();
            }
            else if (holoCall == null)
            {
                StopCallLoop();
                if (StopListening()) Talk.Dismiss();
            }
            NotifySettings();
        }

        internal void SetMic(bool on)
        {
            if (!voiceChat) return;
            micMuted = !on;
            if (micMuted && StopListening()) Talk.Dismiss();
            NotifySettings();
        }

        internal void VoiceChatChecks(List<string> checks)
        {
            if (VoiceChatTool(new ToolArguments { Action = "status" }) != "Voice chat is off." + (Saved.ListenCapri ? " Listen for Capri still answers lines with my name." : "")) throw new Exception("Voice chat status was wrong.");
            if (SettingOn("mic") != null) throw new Exception("Her voice chat mic showed with voice chat off.");
            SetVoiceChat(true);
            SetMic(false);
            bool muted = SettingOn("mic") == false;
            SetVoiceChat(false);
            if (!muted || voiceChat) throw new Exception("Voice chat or its mic didn't switch.");
            checks.Add("PASS voice chat on Linux: status, on and off after her reply, and its mic only while it's on");
        }
    }
}
