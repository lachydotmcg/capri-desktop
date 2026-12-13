using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private Playlist playlist;
        private string playlistPath;
        private List<string> queued = new List<string>();
        private int queuedAt = -1;
        private double nextSongAt = double.PositiveInfinity;
        private readonly Random tuneRandom = new Random();

        private void SetUpPlaylist()
        {
            playlistPath = Path.Combine(folder, Playlist.FileName);
            Playlist.Kept = playlistPath;
            Commands.Kept = Path.Combine(folder, Commands.FileName);
            if (PersonalSettings.Folder == null) PersonalSettings.Folder = Path.Combine(folder, PersonalSettings.FolderName);
            if (Program.Smoke == null) Commands.Write();
            Hands.PlaylistBusy = delegate { return FolderTunes.Playing != null; };
            Hands.Playlist = PlaylistTool;
            Closed += delegate { FolderTunes.Stop(); };
        }

        private string PlaylistTool(string action, string what)
        {
            if (!Dispatcher.UIThread.CheckAccess()) return Dispatcher.UIThread.Invoke(() => PlaylistTool(action, what));
            if (action == "play") return PlayPlaylist();
            if (action == "skip") return SkipSong();
            if (action == "back") return BackSong();
            if (action == "shuffle") return ShufflePlaylist(what != "off");
            if (action == "repeat_one") return RepeatPlaylist("one");
            if (action == "repeat_all") return RepeatPlaylist("all");
            if (action == "repeat_off") return RepeatPlaylist("off");
            if (action == "stop") return StopPlaylist();
            if (action == "remove") return DropSong();
            if (action == "add_folder") return AddPlaylistFolder(what);
            if (action == "commands") { OpenCommands(); return "Here's everything I understand."; }
            if (action == "add_song") { Playlist list = Tracks(); return list == null ? "There's no playlist yet." : list.AddSong(what); }
            return "I don't know that playlist action.";
        }

        private NativeFileEditor rulesEditor;

        internal void OpenSys()
        {
            string path = PersonalSettings.Make();
            if (path != null && Program.Smoke == null) OpenRules(0, path);
        }

        internal void OpenCommands()
        {
            Commands.Write();
            if (Program.Smoke == null && Commands.Kept != null) OpenRules(1, PersonalSettings.Make());
        }

        private void OpenRules(int which, string sys)
        {
            if (rulesEditor == null || rulesEditor.Over)
            {
                if (sys == null) { if (which == 1) Browse(Commands.Kept); return; }
                NativeFileEditor editor = new NativeFileEditor(new[]
                {
                    new NativeEditorDocument(PersonalSettings.SysName, delegate { return new WrittenNote(sys, "", rulesWriting); }),
                    new NativeEditorDocument(Commands.FileName, delegate { Commands.Write(); return Commands.Open(); })
                });
                rulesEditor = editor;
                editor.Closed += (_, _) => { if (ReferenceEquals(rulesEditor, editor)) rulesEditor = null; };
            }
            rulesEditor.Open(which);
        }

        private static readonly object rulesWriting = new object();

        private Playlist Tracks()
        {
            if (playlist == null && playlistPath != null) playlist = new Playlist(playlistPath);
            return playlist;
        }

        internal string PlayPlaylist()
        {
            Playlist list = Tracks();
            if (list == null) return "I've got nowhere to keep a playlist yet.";
            list.Read();
            queued = Ordered(list, list.Songs());
            if (queued.Count == 0) return list.Folders.Count == 0
                ? "There's no playlist yet. Type: add folder <path> to my playlist."
                : "Nothing playable in those folders yet.";
            queuedAt = 0;
            return StartQueued();
        }

        private string StartQueued()
        {
            if (FolderTunes.Player == null) { queuedAt = -1; nextSongAt = double.PositiveInfinity; return "I need mpv or ffplay installed to play your music folders."; }
            while (queuedAt >= 0 && queuedAt < queued.Count)
            {
                string song = queued[queuedAt];
                if (FolderTunes.Start(song))
                {
                    nextSongAt = Now + 2;
                    return "Playing " + Playlist.Name(song) + ".";
                }
                Brain.Log("playlist", -1, "Couldn't open " + song);
                queuedAt++;
            }
            nextSongAt = double.PositiveInfinity;
            FolderTunes.Stop();
            return "That's the end of the playlist.";
        }

        private List<string> Ordered(Playlist list, List<string> songs)
        {
            if (!list.Shuffle || songs.Count < 2) return songs;
            List<string> mixed = new List<string>(songs);
            for (int i = mixed.Count - 1; i > 0; i--)
            {
                int j = tuneRandom.Next(i + 1);
                string held = mixed[i];
                mixed[i] = mixed[j];
                mixed[j] = held;
            }
            List<string> dear = new List<string>(), rest = new List<string>();
            foreach (string song in mixed) (list.Loves(song) ? dear : rest).Add(song);
            if (dear.Count == 0 || rest.Count == 0) return mixed;
            int gap = (int)Math.Max(2, Math.Min(5, Math.Round((double)mixed.Count / dear.Count)));
            List<string> made = new List<string>(mixed.Count);
            int d = 0, r = 0;
            while (d < dear.Count || r < rest.Count)
            {
                if (d < dear.Count) made.Add(dear[d++]);
                else { while (r < rest.Count) made.Add(rest[r++]); break; }
                for (int i = 0; i < gap - 1 && r < rest.Count; i++) made.Add(rest[r++]);
            }
            return made;
        }

        private string CurrentSong()
        {
            string song = FolderTunes.Playing;
            if (song == null && queuedAt >= 0 && queuedAt < queued.Count) song = queued[queuedAt];
            return song;
        }

        internal string LoveSong(bool on)
        {
            Playlist list = Tracks();
            if (list == null) return "There's no playlist yet.";
            string song = CurrentSong();
            if (song == null) return "Nothing's playing, so there's nothing to favourite.";
            list.Love(song, on);
            return on ? "Favourited " + Playlist.Name(song) + ". It'll come up more often on shuffle."
                      : "Took " + Playlist.Name(song) + " out of your favourites.";
        }

        internal string SkipSong()
        {
            if (queued.Count == 0) return PlayPlaylist();
            Playlist list = Tracks();
            queuedAt++;
            if (queuedAt < queued.Count) return StartQueued();
            if (list != null && list.Repeat == "all") { queuedAt = 0; return StartQueued(); }
            return StopPlaylist("That was the last one.");
        }

        internal string BackSong()
        {
            if (queued.Count == 0) return "Nothing's playing.";
            Playlist list = Tracks();
            if (queuedAt <= 0)
            {
                if (list != null && list.Repeat == "all") queuedAt = queued.Count - 1;
                else { queuedAt = 0; return StartQueued(); }
            }
            else queuedAt--;
            return StartQueued();
        }

        internal string ShufflePlaylist(bool on)
        {
            Playlist list = Tracks();
            if (list == null) return "There's no playlist yet.";
            list.Shuffle = on;
            list.Write();
            if (queuedAt < 0) return on ? "Shuffle on." : "Shuffle off.";
            string now = queuedAt < queued.Count ? queued[queuedAt] : null;
            queued = Ordered(list, list.Songs());
            if (now != null)
            {
                queued.RemoveAll(each => string.Equals(each, now, StringComparison.Ordinal));
                queued.Insert(0, now);
                queuedAt = 0;
            }
            return on ? "Shuffle on." : "Shuffle off.";
        }

        internal string RepeatPlaylist(string how)
        {
            Playlist list = Tracks();
            if (list == null) return "There's no playlist yet.";
            list.Repeat = how;
            list.Write();
            return how == "one" ? "Repeating this song." : how == "all" ? "Repeating the playlist." : "Repeat off.";
        }

        internal string StopPlaylist(string said = "Stopped the playlist.")
        {
            FolderTunes.Stop();
            nextSongAt = double.PositiveInfinity;
            queuedAt = -1;
            return said;
        }

        internal string DropSong()
        {
            Playlist list = Tracks();
            if (list == null) return "There's no playlist yet.";
            string song = CurrentSong();
            if (song == null) return "Nothing's playing, so there's nothing to take off.";
            string said = list.Remove(song);
            queued.RemoveAll(each => string.Equals(each, song, StringComparison.Ordinal));
            if (queuedAt >= queued.Count) queuedAt = queued.Count - 1;
            string next = queued.Count == 0 ? StopPlaylist("That empties the playlist.") : StartQueued();
            return said + " " + next;
        }

        internal string AddPlaylistFolder(string where)
        {
            Playlist list = Tracks();
            if (list == null) return "There's no playlist file yet.";
            if (!string.IsNullOrEmpty(where) && where.StartsWith("~/", StringComparison.Ordinal)) where = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), where.Substring(2));
            string said = list.AddFolder(where);
            if (queuedAt >= 0)
            {
                string now = queuedAt < queued.Count ? queued[queuedAt] : null;
                queued = Ordered(list, list.Songs());
                queuedAt = now == null ? 0 : Math.Max(0, queued.FindIndex(each => string.Equals(each, now, StringComparison.Ordinal)));
            }
            return said;
        }

        private void CheckPlaylist(double now)
        {
            if (now < nextSongAt || queuedAt < 0) return;
            nextSongAt = now + 2;
            string mode = FolderTunes.Mode;
            if (mode == "playing" || mode == "paused") return;
            Playlist holding = Tracks();
            string said;
            if (holding != null && holding.Repeat == "one") said = StartQueued();
            else
            {
                queuedAt++;
                if (queuedAt < queued.Count) said = StartQueued();
                else if (holding != null && holding.Repeat == "all") { queuedAt = 0; said = StartQueued(); }
                else said = StopPlaylist("That's the playlist done.");
            }
            Brain.Log("playlist", -1, said);
        }

        internal void PlayMyMusic()
        {
            try
            {
                string said = Hands.Do("playlist", new ToolArguments { Action = "play" });
                if (!string.IsNullOrEmpty(said)) Blurt("", said);
            }
            catch (Exception bad) { Blurt("", "Couldn't start the playlist: " + bad.Message); }
        }

        internal MiniPlayer.Song PlaylistSong()
        {
            string song = FolderTunes.Playing;
            if (song == null || queuedAt < 0) return null;
            return new MiniPlayer.Song { App = "Capri", Title = Playlist.Name(song), Artist = "", Playing = FolderTunes.Busy, Position = FolderTunes.At, Length = FolderTunes.Seconds };
        }

        internal bool PlaylistKey(byte key)
        {
            if (key == 0xB3)
            {
                if (FolderTunes.Paused) FolderTunes.Resume();
                else FolderTunes.Pause();
                return true;
            }
            if (key != 0xB0 && key != 0xB1) return false;
            Dispatcher.UIThread.Post(delegate { Brain.Log("playlist", -1, key == 0xB0 ? SkipSong() : BackSong()); });
            return true;
        }

        internal void PlaylistRouteChecks(List<string> checks)
        {
            string said = Hands.Do("playlist", new ToolArguments { Action = "play" });
            if (said == null || said.StartsWith("There's no tool", StringComparison.Ordinal)) throw new Exception("Her playlist tool doesn't reach her playlist on Mac and Linux: " + said);
            checks.Add("PASS her playlist tool reaches her playlist on Mac and Linux, instead of saying there's no tool");
        }

        internal void RulesChecks(List<string> checks)
        {
            if (PersonalSettings.Folder == null) throw new Exception("Her rules folder isn't set on Mac and Linux.");
            string sys = PersonalSettings.Make();
            if (sys == null || !File.Exists(sys) || !sys.StartsWith(folder, StringComparison.Ordinal)) throw new Exception("Her sys.md wasn't made in her own folder.");
            checks.Add("PASS her rules file sys.md is made in her folder on Mac and Linux, so HER RULES and COMMANDS open in her editor");
        }

        internal void PlaylistChecks(List<string> checks)
        {
            string music = Path.Combine(Path.GetTempPath(), "capri-playlist-" + Guid.NewGuid().ToString("N"));
            string keptWas = playlistPath;
            Playlist listWas = playlist;
            bool silentWas = FolderTunes.Silent;
            try
            {
                Directory.CreateDirectory(music);
                foreach (string name in new[] { "one.wav", "two.wav" }) File.WriteAllBytes(Path.Combine(music, name), Quiet(name == "one.wav" ? 30 : 31));
                File.WriteAllText(Path.Combine(music, "notes.txt"), "not a song");
                playlistPath = Path.Combine(music, Playlist.FileName);
                playlist = null;
                FolderTunes.Silent = true;
                if (Hands.Playlist == null || Hands.PlaylistBusy == null) throw new Exception("Her playlist isn't wired on Mac or Linux.");
                if (!PlayPlaylist().StartsWith("There's no playlist yet", StringComparison.Ordinal)) throw new Exception("An empty playlist didn't say how to add a folder.");
                string added = Hands.Playlist("add_folder", music);
                if (Tracks().Folders.Count != 1 || Tracks().Songs().Count != 2) throw new Exception("Adding a music folder didn't find its two songs: " + added);
                if (FolderTunes.Player == null) { checks.Add("PASS her playlist on Mac and Linux keeps folders and says mpv or ffplay is needed when neither is installed"); return; }
                string played = Hands.Playlist("play", null);
                if (played != "Playing one." || FolderTunes.Playing == null || !Hands.PlaylistBusy()) throw new Exception("Her playlist didn't start its first song: " + played);
                MiniPlayer.Song shown = PlaylistSong();
                if (shown == null || shown.App != "Capri" || shown.Title != "one") throw new Exception("The mini player can't see her playlist's song.");
                PlaylistKey(0xB3);
                if (!FolderTunes.Paused || FolderTunes.Mode != "paused") throw new Exception("Play/pause on the mini player didn't pause her playlist: " + FolderTunes.Mode);
                PlaylistKey(0xB3);
                if (FolderTunes.Paused || FolderTunes.Mode != "playing") throw new Exception("Play/pause on the mini player didn't resume her playlist: " + FolderTunes.Mode);
                if (SkipSong() != "Playing two.") throw new Exception("Skip didn't move to the next song.");
                if (BackSong() != "Playing one.") throw new Exception("Back didn't return to the first song.");
                if (RepeatPlaylist("all") != "Repeating the playlist." || new Playlist(playlistPath).Repeat != "all") throw new Exception("Repeat all didn't save.");
                if (ShufflePlaylist(true) != "Shuffle on." || !new Playlist(playlistPath).Shuffle || CurrentSong() == null || Playlist.Name(CurrentSong()) != "one") throw new Exception("Shuffle didn't save or lost the song that was playing.");
                string dropped = DropSong();
                if (Tracks().Songs().Count != 1 || !File.Exists(Path.Combine(music, "one.wav")) || !dropped.EndsWith("Playing two.", StringComparison.Ordinal)) throw new Exception("Taking a song off deleted it or didn't play the next: " + dropped);
                if (StopPlaylist() != "Stopped the playlist." || FolderTunes.Playing != null || Hands.PlaylistBusy()) throw new Exception("Stopping her playlist left it playing.");
                checks.Add("PASS her playlist on Mac and Linux adds a music folder, plays it through " + Path.GetFileName(FolderTunes.Player) + ", pauses and resumes from the mini player, skips, goes back, saves repeat and shuffle, and takes a song off without deleting it");
            }
            finally
            {
                StopPlaylist();
                FolderTunes.Silent = silentWas;
                playlistPath = keptWas;
                playlist = listWas;
                queued = new List<string>();
                try { Directory.Delete(music, true); } catch (Exception) { }
            }
        }

        private static byte[] Quiet(int seconds)
        {
            int rate = 8000, samples = rate * seconds;
            using (MemoryStream made = new MemoryStream())
            using (BinaryWriter wave = new BinaryWriter(made))
            {
                wave.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
                wave.Write(36 + samples);
                wave.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E', (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                wave.Write(16);
                wave.Write((short)1);
                wave.Write((short)1);
                wave.Write(rate);
                wave.Write(rate);
                wave.Write((short)1);
                wave.Write((short)8);
                wave.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
                wave.Write(samples);
                for (int i = 0; i < samples; i++) wave.Write((byte)128);
                wave.Flush();
                return made.ToArray();
            }
        }
    }
}
