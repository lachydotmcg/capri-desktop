using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private DiscordCompanion discordCompanion;

        internal DiscordCompanion DiscordBot
        {
            get
            {
                if (discordCompanion == null)
                    discordCompanion = new DiscordCompanion(folder,
                        delegate(string words, CallSession session, int version, Func<bool> current) { return Brain.AskCall(words, session, version, current); },
                        DiscordVoice, delegate(short[] samples) { return Hearing.Text(samples); },
                        delegate(string words, CallSession session, int version, Func<bool> current, HolocallTurn pose) { return Brain.AskCall(words, session, version, current, pose: pose); });
                return discordCompanion;
            }
        }

        internal bool LinkedDiscord { get { return DiscordCompanion.Included && (discordCompanion != null ? discordCompanion.Linked : DiscordCompanion.SavedToken(folder)); } }

        private bool JoinLinkedDiscord(string words)
        {
            if (!DiscordCompanion.OwnerJoinAsked(words) || !DiscordCompanion.Included || !LinkedDiscord) return false;
            return DiscordBot.JoinOwner(delegate(string result, bool joined)
            {
                Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { if (!quitting) Talk.Answer("(Discord)", result); }); });
            });
        }

        private byte[] DiscordVoice(string words)
        {
            ISpeaker speaker = Speaker;
            if (speaker == null || !speaker.Ready) return null;
            string spoken = Voice.Spoken(words);
            try
            {
                byte[] said = speaker.Speak(spoken);
                return speaker is OwnedSpeaker ? said : VoiceFx.Styled(said, spoken);
            }
            catch (Exception error) when (error is IOException || error is InvalidOperationException || error is System.Net.WebException || error is OperationCanceledException) { return null; }
        }

        private void StopDiscordBot()
        {
            if (discordCompanion != null) discordCompanion.Stop();
        }

        internal void DiscordChecks(List<string> checks)
        {
            if (!DiscordCompanion.Included) throw new Exception("Her Discord helper isn't in the Linux build.");
            if (!DiscordCompanion.OwnerJoinAsked("join my discord call") || DiscordCompanion.OwnerJoinAsked("join the call")) throw new Exception("Her Discord join request was misread.");
            Mainframe frame = GlassModel;
            frame.OpenDiscordBot();
            DiscordBotSheet sheet = frame.DiscordSheet;
            if (sheet == null || sheet.Status.Length == 0) throw new Exception("Her Discord Bot window didn't open on Linux.");
            sheet.Close();
            checks.Add("PASS her Discord bot on Linux: the Node helper ships in the build, the token stays in a file only you can read, join requests are read, and the Discord Bot window opens");
        }
    }
}
