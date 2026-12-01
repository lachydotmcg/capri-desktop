using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        // What her last shard carried, so the parts a Mac or Linux PC can't show yet go back out in her next shard.
        [DataMember(EmitDefaultValue = false)] internal ShardSettings ShardKept;
    }

    // Her shard on Mac and Linux: the same .capri-shard file as Windows (app/Shard.cs), read and written by the same code. Here
    // her keys are files of their own in her data folder, so every one of them is read for the shard's key check as well as the
    // keys she has loaded.
    internal sealed partial class Pet
    {
        private string ShardHome { get { return Program.Smoke ?? folder; } }

        // Every key she keeps in her data folder: voice-key, brain-key, brain-free-key, brain-paid-key, brain-server-key, the
        // custom providers' brain-custom-*-key, voice-fish-key, voice-openai-key, and the key line of brain-server.
        internal static List<string> KeysIn(string home)
        {
            List<string> keys = new List<string>();
            try
            {
                if (!Directory.Exists(home)) return keys;
                foreach (string file in Directory.GetFiles(home, "*-key")) keys.Add(SecretFile.Read(file));
                string address, key;
                if (ReadServerPair(Path.Combine(home, "brain-server"), out address, out key)) keys.Add(key);
            }
            catch (IOException error) { Brain.Log("shard", -1, error.GetType().Name); }
            catch (UnauthorizedAccessException error) { Brain.Log("shard", -1, error.GetType().Name); }
            return keys;
        }

        private string[] ShardKeys()
        {
            List<string> keys = KeysIn(ShardHome);
            Cloud remote = Brain.Remote;
            keys.AddRange(new[] { remote == null ? null : remote.Key, Brain.ServerKey, voice.Key, fishVoice.Key, openAiVoice.Key });
            return keys.ToArray();
        }

        // Her own me.md, or the note in their Obsidian vault, the way she finds it when she starts.
        private string ShardNotes
        {
            get
            {
                string chosen = NotesIn(Vault);
                return chosen != null && Directory.Exists(Path.GetDirectoryName(chosen)) ? chosen : ownNotes ?? Path.Combine(ShardHome, "me.md");
            }
        }

        private ShardPlace HerShardPlace()
        {
            return new ShardPlace { Folder = ShardHome, NotesFile = ShardNotes, Settings = Saved, Mods = ModList.Travelling(), Keys = ShardKeys(), WearMods = ModList.Wear };
        }

        private static string CapriVersion { get { return typeof(Pet).Assembly.GetName().Version.ToString(3); } }

        // Export shard in Mainframe > Settings. Gives back what to tell them.
        internal string ExportShard(string file)
        {
            try { return Shard.ExportSays(file, Shard.Export(HerShardPlace(), file, CapriVersion)); }
            catch (IOException error) { return "Couldn't save her shard: " + error.Message; }
            catch (UnauthorizedAccessException error) { return "Couldn't save her shard: " + error.Message; }
        }

        // Import shard, after they've said yes. Her settings save and take effect straight away.
        internal string ImportShard(string file)
        {
            Shard.Result done;
            try { done = Shard.Import(file, HerShardPlace(), CapriVersion, DateTime.Now); }
            catch (ShardException error) { return "That shard can't go in. " + error.Message + " Nothing changed."; }
            catch (IOException error) { return "Couldn't put the shard on: " + error.Message + " Nothing changed."; }
            catch (UnauthorizedAccessException error) { return "Couldn't put the shard on: " + error.Message + " Nothing changed."; }
            WearShardSettings();
            return Shard.ImportSays(done);
        }

        // The shard's settings are already in Saved; this hands them to everything that reads them while she runs, the way she
        // does when she starts.
        private void WearShardSettings()
        {
            if (!File.Exists(Path.Combine(ShardHome, "check-ins.md"))) careLines.Create();
            string nick = Brain.Nick(Saved.Nickname);
            Brain.Nickname = nick.Length == 0 ? null : nick;
            Brain.Wordiness = Math.Max(0, Math.Min(2, Saved.Replies));
            Brain.ReplyLength = Saved.ReplyLength;
            PointReplies();
            Brain.Forget();
            Said.Warm();
            if (Program.Smoke == null) { Lingo.Use(TheirLanguage != "English" ? TheirLanguage : null); MainframeTheme.Reword(); }
            voice.VoiceId = string.IsNullOrEmpty(Saved.VoiceId) ? null : Saved.VoiceId;
            Voice.Loudness = Math.Max(10, Math.Min(150, Saved.Volume ?? 100));
            VoiceFx.Pitch = Math.Max(-VoiceFx.MostPitch, Math.Min(VoiceFx.MostPitch, Saved.Pitch));
            VoiceFx.Speed = Math.Max(VoiceFx.Slowest, Math.Min(VoiceFx.Fastest, Saved.Pace ?? 100));
            VoiceFx.Robot = Math.Max(0, Math.Min(100, Saved.Robot));
            VoiceFx.Glitch = Math.Max(0, Math.Min(100, Saved.Glitch));
            VoiceFx.Layers = LayersOf(Saved);
            MainframeTheme.UseLook(Saved.MainframeColours);
            MainframeTheme.Repaint(mainframe);
            // Resizing moves her about her middle, so she only does it when the shard's size is new.
            if (body != null && Math.Abs(BodySize - Saved.Size) > 0.5) Resize(Saved.Size);
            Save();
            Sync();
        }
    }
}
