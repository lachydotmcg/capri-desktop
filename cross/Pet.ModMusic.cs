using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private DispatcherTimer modMusicTimer;
        private bool modMusicBusy;
        private readonly Dictionary<ModHost, string> modMusicKeys = new Dictionary<ModHost, string>();

        internal void MusicSoon()
        {
            if (!OperatingSystem.IsLinux()) return;
            if (modMusicTimer == null)
            {
                modMusicTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                modMusicTimer.Tick += delegate { Program.Guard(CheckModMusic); };
            }
            if (!modMusicTimer.IsEnabled) modMusicTimer.Start();
            CheckModMusic();
        }

        private void CheckModMusic()
        {
            List<ModHost> hosts = new List<ModHost>();
            foreach (ModHost host in LiveHosts()) if (host.musicChanged != null || host.musicUpdated != null) hosts.Add(host);
            if (hosts.Count == 0) { modMusicTimer.Stop(); modMusicKeys.Clear(); return; }
            if (modMusicBusy) return;
            modMusicBusy = true;
            Task.Run(delegate
            {
                CapriTrack[] sessions;
                try { sessions = LinuxMedia.Sessions(); }
                catch (Exception) { sessions = new CapriTrack[0]; }
                Dispatcher.UIThread.Post(delegate
                {
                    modMusicBusy = false;
                    foreach (ModHost host in hosts)
                    {
                        CapriTrack now = null;
                        foreach (CapriTrack track in sessions) if (host.MusicFollowing == null || track.AppId == host.MusicFollowing) { now = track; break; }
                        string key = now == null ? "" : now.Key, before;
                        bool changed = !modMusicKeys.TryGetValue(host, out before) || before != key;
                        modMusicKeys[host] = key;
                        try
                        {
                            if (changed && host.musicChanged != null) host.musicChanged(now);
                            if (now != null && host.musicUpdated != null) host.musicUpdated(now);
                        }
                        catch (Exception error) { host.Failed(error); }
                    }
                });
            });
        }

        internal static void ModMusicChecks(List<string> checks)
        {
            string data = "array [ dict entry( string \"PlaybackStatus\" variant string \"Playing\" ) dict entry( string \"LoopStatus\" variant string \"Playlist\" ) dict entry( string \"Shuffle\" variant boolean true ) dict entry( string \"Volume\" variant double 0.5 ) dict entry( string \"CanSeek\" variant boolean true ) dict entry( string \"CanGoNext\" variant boolean true ) dict entry( string \"Metadata\" variant array [ dict entry( string \"mpris:trackid\" variant object path \"/org/mpris/MediaPlayer2/Track/7\" ) dict entry( string \"xesam:title\" variant string \"Night City\" ) dict entry( string \"xesam:artist\" variant array [ string \"Samurai\" ] ) dict entry( string \"mpris:length\" variant int64 240000000 ) ] ) dict entry( string \"Position\" variant int64 61000000 ) ]";
            CapriTrack track = LinuxMedia.Parse("org.mpris.MediaPlayer2.spotify", data);
            if (track == null || track.Title != "Night City" || track.Artist != "Samurai" || track.App != "Spotify" || !track.Playing || track.Length != 240 || track.Position != 61 || track.Shuffle != true || track.Repeat != "all" || !track.CanSeek || !track.CanSkip || LinuxMedia.Volume(track) != 0.5)
                throw new Exception("Mod music misread an MPRIS player.");
            List<string> sent = new List<string>();
            Func<string, string[], string> run = LinuxMedia.Run;
            LinuxMedia.Run = delegate(string file, string[] args) { sent.Add(string.Join(" ", args)); return ""; };
            try
            {
                if (!LinuxMedia.Seek(track, 90) || !sent[sent.Count - 1].Contains("Player.SetPosition objpath:/org/mpris/MediaPlayer2/Track/7 int64:90000000")) throw new Exception("Mod music didn't seek with the track's own id.");
                if (!LinuxMedia.Set(track, "LoopStatus", "variant:string:Track") || !sent[sent.Count - 1].Contains("string:LoopStatus variant:string:Track")) throw new Exception("Mod music didn't set repeat.");
                if (!LinuxMedia.Call(track, "PlayPause") || !sent[sent.Count - 1].EndsWith("org.mpris.MediaPlayer2.Player.PlayPause", StringComparison.Ordinal)) throw new Exception("Mod music didn't toggle play.");
                if (LinuxMedia.Art(track) != null) throw new Exception("Mod music fetched cover art from the internet.");
            }
            finally { LinuxMedia.Run = run; }
            checks.Add("PASS code mods' Music on Linux: MPRIS players read for now playing, seek, repeat, shuffle, volume and play, with only local cover art");
        }
    }
}
