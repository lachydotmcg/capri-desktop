using System;
using System.Collections.Generic;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private static readonly HashSet<string> crossSettings = new HashSet<string>
        {
            "chimes", "chime_sent", "chime_heard", "chime_listening", "chime_volume", "chime_set",
            "clip_length", "clip_fps", "clip_resolution", "clip_bitrate", "clip_folder",
            "listen_for_capri", "lite_mode", "voice_in_mic", "sit_on_windows", "fast_hands", "cursor"
        };

        private static readonly HashSet<string> linuxTools = new HashSet<string>();

        private static bool Unoffered(string name) { return crossSettings.Contains(name) && !Hands.CrossSetting(name); }

        internal static void AddCrossSetting(params string[] names) { foreach (string name in names) crossSettings.Add(name); }

        internal static void AddLinuxTool(params string[] names) { foreach (string name in names) linuxTools.Add(name); }

        private void SetUpSettings()
        {
            if (!OperatingSystem.IsLinux()) return;
            ComputerJobs.FastHands = delegate { return !Saved.SlowHands; };
            DeskHands.Current = delegate { return Desk; };
            Avalonia.Threading.Dispatcher.UIThread.Post(WrapCursor);
            SetUpShortcuts();
            SetUpFullScreen();
            SetUpPace();
            SetUpExplore();
            SetUpJealous();
            SetUpGaming();
            SetUpWatchAlong();
            SetUpListen();
            SetUpVoiceChat();
            SetUpPrank();
            SetUpWorkspace();
            SetUpChaos();
            SetUpHideSeek();
            StartScanner();
            SetUpQuick();
            SetUpIntros();
            Hands.CrossSettings = delegate(string name) { return !Hands.OnMac && crossSettings.Contains(name); };
            Hands.LinuxToolReady = delegate(string name) { return !Hands.OnMac && linuxTools.Contains(name); };
            Hands.LinuxClones = delegate { return !Hands.OnMac && X11Through.Ready; };
            if (X11Through.Ready) crossSettings.Add("hologram");
            Hands.SettingText = delegate(string name) { return name == "clip_folder" ? ClipOptions.Folder : null; };
            Hands.SetSettingText = delegate(string name, string text) { return name == "clip_folder" ? SetClipFolder(text) : "Couldn't change that setting."; };
        }

        internal void SettingsToolChecks(List<string> checks)
        {
            foreach (string name in new[] { "chimes", "chime_sent", "chime_heard", "chime_listening", "chime_volume", "chime_set", "clip_length", "clip_fps", "clip_resolution", "clip_bitrate", "clip_folder", "listen_for_capri", "lite_mode", "voice_in_mic" })
                if (!Hands.CrossSetting(name)) throw new Exception("Her settings tool still calls " + name + " Windows-only.");
            bool chimes = SettingOn("chime_sent") == true;
            SetSetting("chime_sent", !chimes);
            if (SettingOn("chime_sent") == chimes) throw new Exception("Her settings tool didn't flip a chime.");
            SetSetting("chime_sent", chimes);
            int length = LevelOf("clip_length");
            SetLevel("clip_length", length == 0 ? 1 : 0);
            if (LevelOf("clip_length") == length) throw new Exception("Her settings tool didn't move her clip length.");
            SetLevel("clip_length", length);
            if (Hands.SettingText("clip_folder") != ClipOptions.Folder) throw new Exception("Her settings tool can't read her clips folder.");
            checks.Add("PASS her settings tool on Linux reads and sets chimes, clips and her clips folder, Listen for Capri, Lite mode and her voice in your mic");
        }
    }
}
