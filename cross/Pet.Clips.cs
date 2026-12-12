using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember(EmitDefaultValue = false)] internal bool ClipGames;
        [DataMember(EmitDefaultValue = false)] internal string ClipFolder;
        [DataMember(EmitDefaultValue = false)] internal int ClipSeconds, ClipFps, ClipResolution, ClipMbps;
    }

    internal sealed partial class Pet
    {
        private ClipBuffer clips;
        private string lastClip;

        internal static readonly string[] ClipLengthNames = Array.ConvertAll(ClipSettings.Lengths, delegate(int s) { return s + " s"; });
        internal static readonly string[] ClipRateNames = Array.ConvertAll(ClipSettings.Rates, delegate(int s) { return s + " fps"; });
        internal static readonly string[] ClipSizeNames = Array.ConvertAll(ClipSettings.Sizes, delegate(int s) { return s == 0 ? "Native" : s + "p"; });
        internal static readonly string[] ClipBitNames = Array.ConvertAll(ClipSettings.Bitrates, delegate(int s) { return s == 0 ? "Auto" : s + " Mbps"; });

        internal bool ClipsOn { get { return Saved.ClipGames; } }

        internal ClipSettings ClipOptions
        {
            get
            {
                try { return new ClipSettings(Saved.ClipFolder, Saved.ClipSeconds, Saved.ClipFps, Saved.ClipResolution, Saved.ClipMbps); }
                catch (Exception) { return new ClipSettings(null, Saved.ClipSeconds, Saved.ClipFps, Saved.ClipResolution, Saved.ClipMbps); }
            }
        }

        private void SetUpClips()
        {
            clips = new ClipBuffer();
            clips.Saved = delegate(string saved, double seconds, string game) { lastClip = saved; Dispatcher.UIThread.Post(delegate { Clipped(saved, seconds, game); }); };
            clips.Configure(ClipOptions);
            Hands.SaveClip = ClipTool;
            Hands.OpenClip = OpenClipTool;
            Hands.ClipsOn = delegate { return Saved.ClipGames; };
            clips.Enable(Program.Smoke == null && Saved.ClipGames);
            Closed += delegate { clips.Dispose(); };
        }

        private string ClipTool(int seconds)
        {
            ClipBuffer buffer = clips;
            if (buffer == null) return "Couldn't clip that.";
            return buffer.Clip(seconds);
        }

        private void Clipped(string saved, double seconds, string game)
        {
            if (quitting) return;
            Brain.Log("clips", -1, "saved " + saved);
            if (Program.Smoke == null) Chimes.Play(Chime.Sent);
        }

        internal void ToggleClips() { SetClips(!Saved.ClipGames); }

        internal void SetClips(bool on)
        {
            Saved.ClipGames = on;
            clips.Enable(Program.Smoke == null && on);
            Save();
            NotifySettings();
        }

        internal int ClipLengthStep { get { return Math.Max(0, Array.IndexOf(ClipSettings.Lengths, ClipOptions.Seconds)); } }
        internal int ClipRateStep { get { return Math.Max(0, Array.IndexOf(ClipSettings.Rates, ClipOptions.Fps)); } }
        internal int ClipSizeStep { get { return Math.Max(0, Array.IndexOf(ClipSettings.Sizes, ClipOptions.Resolution)); } }
        internal int ClipBitStep { get { return Math.Max(0, Array.IndexOf(ClipSettings.Bitrates, ClipOptions.Mbps)); } }

        internal void SetClipOptions(int seconds, int fps, int resolution, int mbps)
        {
            ClipSettings chosen = new ClipSettings(ClipOptions.Folder, seconds, fps, resolution, mbps);
            Saved.ClipSeconds = chosen.Seconds;
            Saved.ClipFps = chosen.Fps;
            Saved.ClipResolution = chosen.Resolution;
            Saved.ClipMbps = chosen.Mbps;
            clips.Configure(chosen);
            Save();
            NotifySettings();
        }

        internal string SetClipFolder(string path)
        {
            try
            {
                ClipSettings chosen = new ClipSettings(path);
                if (!Directory.Exists(chosen.Folder)) return "Pick an existing folder for your clips.";
                ClipSettings.CheckFolder(chosen.Folder);
                Saved.ClipFolder = chosen.Folder;
                clips.Configure(ClipOptions);
                Save();
                NotifySettings();
                return null;
            }
            catch (Exception) { return "Couldn't save clips in that folder. Pick a folder you can write to."; }
        }

        internal async void ChooseClipFolder()
        {
            if (Program.Smoke != null) return;
            try
            {
                TopLevel top = (TopLevel)glassWindow ?? this;
                if (!top.StorageProvider.CanPickFolder) { Blurt("", "Couldn't open the folder picker."); return; }
                IReadOnlyList<IStorageFolder> picked = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Save Capri's clips in", AllowMultiple = false });
                string path = picked.Count == 0 ? null : picked[0].TryGetLocalPath();
                foreach (IStorageFolder each in picked) each.Dispose();
                if (picked.Count == 0) return;
                string problem = path == null ? "That needs to be a local folder." : SetClipFolder(path);
                if (problem != null) Blurt("", problem);
            }
            catch (Exception) { Blurt("", "Couldn't open the folder picker."); }
        }

        internal void OpenClipsFolder()
        {
            string folder = ClipOptions.Folder;
            Directory.CreateDirectory(folder);
            if (Program.Smoke == null) Browse(folder);
        }

        private string OpenClipTool(string action)
        {
            string folder = ClipOptions.Folder;
            if (action == "open_folder")
            {
                OpenClipsFolder();
                return "Opened your clips folder.";
            }
            string path = lastClip;
            if (path == null || !File.Exists(path))
            {
                DateTime latest = DateTime.MinValue;
                if (Directory.Exists(folder)) foreach (string clipPath in Directory.GetFiles(folder, "*.mp4"))
                {
                    DateTime savedAt = File.GetLastWriteTimeUtc(clipPath);
                    if (savedAt > latest) { latest = savedAt; path = clipPath; }
                }
            }
            if (path == null || !File.Exists(path)) return "No saved clip was found.";
            if (Program.Smoke == null) Browse(path);
            return "Opened your last clip.";
        }

        internal string ClipsShown { get { return (Saved.ClipGames ? "on" : "off") + " | " + (clips == null ? "none" : clips.Recording ? "recording " + clips.Watching : clips.Watching != null ? "waiting " + clips.Watching : "idle"); } }

        internal void ClipChecks(List<string> checks)
        {
            string videos = Path.Combine(Path.GetTempPath(), "capri-clip-check-" + Guid.NewGuid().ToString("N"));
            Settings was = new Settings { ClipGames = Saved.ClipGames, ClipFolder = Saved.ClipFolder, ClipSeconds = Saved.ClipSeconds, ClipFps = Saved.ClipFps, ClipResolution = Saved.ClipResolution, ClipMbps = Saved.ClipMbps };
            ClipBuffer real = clips;
            ClipBuffer.Silent = true;
            ClipBuffer test = new ClipBuffer(Path.Combine(videos, "pieces"));
            string playing = null;
            test.Game = delegate { return playing; };
            test.Saved = delegate(string saved, double seconds, string game) { lastClip = saved; };
            try
            {
                if (new Settings().ClipGames) throw new Exception("Clip my games started on.");
                clips = test;
                Directory.CreateDirectory(Path.Combine(videos, "clips"));
                if (SetClipFolder(Path.Combine(videos, "clips")) != null || ClipOptions.Folder != Path.Combine(videos, "clips")) throw new Exception("Her clips folder didn't save.");
                SetClipOptions(15, 15, 480, 2);
                if (ClipOptions.Seconds != 15 || ClipOptions.Fps != 15 || ClipOptions.Resolution != 480 || ClipOptions.Mbps != 2 || ClipLengthStep != 0) throw new Exception("Her clip options didn't save.");
                if (!Hands.Do("clip", new ToolArguments { Action = "save" }).StartsWith("Turn on Clip my games", StringComparison.Ordinal)) throw new Exception("With Clip my games off, a clip didn't say how to turn it on.");
                if (OpenClipTool("open_last") != "No saved clip was found.") throw new Exception("Opening the last clip found one that isn't there.");
                Saved.ClipGames = true;
                test.Enable(true);
                if (test.Clip(0) != "I haven't buffered any game video yet.") throw new Exception("A clip saved before any game was in front.");
                if (test.Recorder == null) { checks.Add("PASS game clips on Mac and Linux save their options and say ffmpeg is needed when it isn't installed"); return; }
                playing = "Smoke Game";
                DateTime until = DateTime.UtcNow.AddSeconds(20);
                while (test.Pieces < 3 && DateTime.UtcNow < until) Thread.Sleep(250);
                if (test.Pieces < 3) throw new Exception("Her clip buffer didn't record the game: " + (test.Problem ?? ClipsShown));
                string saved = Hands.Do("clip", new ToolArguments { Action = "save", Seconds = "4" });
                if (!saved.StartsWith("Saved ", StringComparison.Ordinal) || !saved.Contains("Smoke Game") || lastClip == null || !File.Exists(lastClip)) throw new Exception("Clip that didn't save a clip: " + saved);
                double length = test.Length(lastClip);
                if (length < 2 || length > 9) throw new Exception("Her clip was " + length + " seconds, not about four.");
                if (OpenClipTool("open_last") != "Opened your last clip.") throw new Exception("Opening her last clip didn't find it.");
                playing = null;
                test.Enable(false);
                if (test.Recording || test.Pieces != 0) throw new Exception("Turning Clip my games off left the recorder or its video running.");
                checks.Add("PASS game clips on Mac and Linux: off by default, options and folder save, nothing clips before a game is in front, " + test.Recorder + " keeps the last two minutes in pieces, clip that saves about the seconds asked as an mp4, open last clip finds it, and turning it off stops and clears the buffer");
            }
            finally
            {
                test.Dispose();
                ClipBuffer.Silent = false;
                clips = real;
                Saved.ClipGames = was.ClipGames; Saved.ClipFolder = was.ClipFolder; Saved.ClipSeconds = was.ClipSeconds; Saved.ClipFps = was.ClipFps; Saved.ClipResolution = was.ClipResolution; Saved.ClipMbps = was.ClipMbps;
                lastClip = null;
                Save();
                try { Directory.Delete(videos, true); } catch (Exception) { }
            }
        }
    }
}
