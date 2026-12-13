using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private bool voiceTyping;

        private void SetUpShortcuts()
        {
            LinuxShortcuts.SaveClip = delegate { return Hands.SaveClip(0); };
            LinuxShortcuts.OpenClips = delegate { Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { GlassPage("clips"); }); }); };
            LinuxShortcuts.VoiceTyping = VoiceType;
            LinuxShortcuts.Shaders = delegate { return Path.Combine(folder, "shaders"); };
            Hands.LinuxPressReady = delegate(string name) { return Array.IndexOf(LinuxShortcuts.Names, name) >= 0 && (name != "discord_mute" && name != "discord_deafen" || HyprlandDesktop.Current != null); };
        }

        private string VoiceType()
        {
            Func<Action, CancellationToken, Task<string>> listen = Listen;
            if (listen == null) return null;
            if (voiceTyping) return "I'm already listening for your words.";
            if (Listening) return "I'm already listening. Finish talking to me first.";
            voiceTyping = true;
            Dispatcher.UIThread.Post(delegate { Talk.Thinking("(voice typing · talk now)"); });
            Task.Run(async delegate
            {
                string said;
                try { said = LinuxShortcuts.Type(await listen(delegate { }, CancellationToken.None).ConfigureAwait(false)); }
                catch (IOException error) { said = error.Message; }
                catch (Exception) { said = "My ears stopped. Try voice typing again."; }
                finally { voiceTyping = false; }
                Dispatcher.UIThread.Post(delegate { Talk.Answer("(voice typing)", said); });
            });
            return "Talk now, and I'll type what you say where your cursor is.";
        }
    }
}
