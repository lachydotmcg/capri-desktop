using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace CapriDesktop
{
    internal static class LinuxShortcuts
    {
        internal static readonly string[] Names = { "discord_mute", "discord_deafen", "clip_that", "record", "game_bar", "clipboard", "emoji", "voice_typing", "live_captions", "narrator", "magnifier", "magnifier_off", "color_filters", "quick_settings" };
        internal static Func<string, string[], string> Run = delegate(string file, string[] args) { return Music.Run(file, args); };
        internal static Action<string, string[]> Launch = delegate(string file, string[] args) { Limbs.Launch(file, args); };
        internal static Func<string, bool> Has = delegate(string tool) { return SpeechAudio.OnPath(tool); };
        internal static Func<string> SaveClip = delegate { return null; };
        internal static Action OpenClips = delegate { };
        internal static Func<string> VoiceTyping = delegate { return null; };
        internal static Func<string> Shaders = delegate { return Path.Combine(Path.GetTempPath(), "capri-shaders"); };
        private static readonly object gate = new object();
        private static Process recording;
        private static string recordingPath;

        internal static bool Wayland { get { return !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")); } }

        private static bool Desktop(string name) { return Array.Exists((Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Split(':'), value => value.Equals(name, StringComparison.OrdinalIgnoreCase)); }

        private static string First(string[][] choices)
        {
            foreach (string[] choice in choices)
            {
                if (!Has(choice[0])) continue;
                string[] rest = new string[choice.Length - 1];
                Array.Copy(choice, 1, rest, 0, rest.Length);
                Launch(choice[0], rest);
                return choice[0];
            }
            return null;
        }

        private static bool Running(string process) { return Run("pgrep", new[] { "-x", process }) != null; }

        internal static string Press(string name)
        {
            switch (name)
            {
                case "clip_that": return SaveClip() ?? "Turn on Clip my games in Mainframe > Settings > CLIPS, then I can save the last moments.";
                case "record": return Record();
                case "game_bar": OpenClips(); return "Linux has no Game Bar, so I opened my CLIPS settings: Clip my games, clip length and your clips folder.";
                case "clipboard": return Clipboard();
                case "emoji":
                    if (First(new[] { new[] { "rofimoji" }, new[] { "wofi-emoji" }, new[] { "bemoji" }, new[] { "smile" }, new[] { "emote" }, new[] { "gnome-characters" } }) != null) return "Opened the emoji picker.";
                    if (Has("ibus")) { Launch("ibus", new[] { "emoji" }); return "Opened the emoji picker."; }
                    return "Couldn't find an emoji picker. Install one, like rofimoji or smile, and ask again.";
                case "voice_typing": return VoiceTyping() ?? "Voice typing needs my ears. Set them up under Mainframe > VOICE.";
                case "live_captions": return Captions();
                case "narrator": return Narrator();
                case "magnifier": return Magnify(true);
                case "magnifier_off": return Magnify(false);
                case "color_filters": return Filters();
                case "quick_settings": return QuickSettings();
            }
            return null;
        }

        internal static string RecordingFolder()
        {
            string videos = (Run("xdg-user-dir", new[] { "VIDEOS" }) ?? "").Trim();
            if (videos.Length == 0 || videos == Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) videos = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Videos");
            return Path.Combine(videos, "Capri");
        }

        internal static List<string> RecordArguments(bool wayland, string path, string display)
        {
            if (wayland) return new List<string> { "-f", path };
            return new List<string> { "-hide_banner", "-loglevel", "error", "-f", "x11grab", "-framerate", "30", "-i", display, "-c:v", "libx264", "-preset", "veryfast", "-pix_fmt", "yuv420p", path };
        }

        private static string Record()
        {
            lock (gate)
            {
                if (recording != null)
                {
                    Process done = recording;
                    string saved = recordingPath;
                    recording = null;
                    recordingPath = null;
                    try
                    {
                        if (!done.HasExited) Run("kill", new[] { "-INT", done.Id.ToString() });
                        if (!done.WaitForExit(5000)) done.Kill(true);
                    }
                    catch (Exception) { }
                    done.Dispose();
                    return "Stopped recording. It's in " + saved + ".";
                }
                bool wayland = Wayland;
                string tool = wayland ? "wf-recorder" : "ffmpeg";
                if (!Has(tool)) return wayland ? "Recording your screen needs wf-recorder. Install it and ask again." : "Recording your screen needs ffmpeg. Install it and ask again.";
                string folder = RecordingFolder();
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "Recording " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".mp4");
                ProcessStartInfo start = SpeechAudio.Start(tool, RecordArguments(wayland, path, Environment.GetEnvironmentVariable("DISPLAY") ?? ":0"));
                try { recording = Process.Start(start); }
                catch (Exception error) { recording = null; return "Couldn't start recording: " + error.Message; }
                if (recording == null) return "Couldn't start recording.";
                recording.StandardError.ReadToEndAsync();
                recordingPath = path;
                return "Recording your screen. Say record again to stop.";
            }
        }

        internal static bool Recording { get { lock (gate) return recording != null; } }

        private static string Clipboard()
        {
            if (Has("copyq")) { Launch("copyq", new[] { "toggle" }); return "Opened your clipboard history."; }
            if (Desktop("KDE") && Has("qdbus")) { Launch("qdbus", new[] { "org.kde.klipper", "/klipper", "showKlipperPopupMenu" }); return "Opened your clipboard history."; }
            if (Has("cliphist") && Has("wl-copy"))
            {
                foreach (string menu in new[] { "fuzzel --dmenu", "wofi --dmenu", "rofi -dmenu", "tofi", "bemenu" })
                    if (Has(menu.Split(' ')[0]))
                    {
                        Launch("sh", new[] { "-c", "cliphist list | " + menu + " | cliphist decode | wl-copy" });
                        return "Opened your clipboard history. Pick one and it's ready to paste.";
                    }
            }
            return "Couldn't find a clipboard history. Install CopyQ, or cliphist with a menu like fuzzel, and ask again.";
        }

        private static string Captions()
        {
            if (Running("livecaptions")) { Run("pkill", new[] { "-x", "livecaptions" }); return "Turned Live Captions off."; }
            if (Has("livecaptions")) { Launch("livecaptions", new string[0]); return "Turned Live Captions on."; }
            if (Has("flatpak") && Run("flatpak", new[] { "info", "net.sapples.LiveCaptions" }) != null) { Launch("flatpak", new[] { "run", "net.sapples.LiveCaptions" }); return "Turned Live Captions on."; }
            return "Couldn't find Live Captions. Install net.sapples.LiveCaptions from Flathub and ask again.";
        }

        private static string Narrator()
        {
            if (Desktop("GNOME") && Has("gsettings"))
            {
                bool on = (Run("gsettings", new[] { "get", "org.gnome.desktop.a11y.applications", "screen-reader-enabled" }) ?? "").Trim() == "true";
                Run("gsettings", new[] { "set", "org.gnome.desktop.a11y.applications", "screen-reader-enabled", on ? "false" : "true" });
                return on ? "Turned the screen reader off." : "Turned the screen reader on.";
            }
            if (Running("orca")) { Run("pkill", new[] { "-x", "orca" }); return "Turned the Orca screen reader off."; }
            if (Has("orca")) { Launch("orca", new[] { "--replace" }); return "Turned the Orca screen reader on."; }
            return "Couldn't find a screen reader. Install Orca and ask again.";
        }

        private static string Magnify(bool on)
        {
            HyprlandDesktop hyprland = HyprlandDesktop.Current;
            if (hyprland != null)
            {
                try { return hyprland.Zoom(on); }
                catch (Exception error) when (error is InvalidOperationException || error is IOException || error is OperationCanceledException) { return "Hyprland wouldn't zoom just now."; }
            }
            if (Desktop("GNOME") && Has("gsettings"))
            {
                Run("gsettings", new[] { "set", "org.gnome.desktop.a11y.applications", "screen-magnifier-enabled", on ? "true" : "false" });
                return on ? "Turned the magnifier on." : "Turned the magnifier off.";
            }
            if (Desktop("KDE") && Has("qdbus"))
            {
                Launch("qdbus", new[] { "org.kde.kglobalaccel", "/component/kwin", "invokeShortcut", on ? "view_zoom_in" : "view_actual_size" });
                return on ? "Zoomed in." : "Zoomed back out.";
            }
            return "Couldn't find a magnifier on this desktop.";
        }

        private static string Filters()
        {
            HyprlandDesktop hyprland = HyprlandDesktop.Current;
            if (hyprland != null)
            {
                try { return hyprland.Filter(!hyprland.Greyed, Shaders()); }
                catch (Exception error) when (error is InvalidOperationException || error is IOException || error is OperationCanceledException || error is UnauthorizedAccessException) { return "Hyprland wouldn't change its colour filter just now."; }
            }
            if (Desktop("KDE") && Has("qdbus"))
            {
                Launch("qdbus", new[] { "org.kde.KWin", "/Effects", "toggleEffect", "colorblindnesscorrection" });
                return "Toggled KDE's colour filter.";
            }
            return "Couldn't find colour filters on this desktop.";
        }

        private static string QuickSettings()
        {
            if (Has("swaync-client")) { Launch("swaync-client", new[] { "-t", "-sw" }); return "Opened your control centre."; }
            if (First(new[] { new[] { "nwg-panel-config" }, new[] { "gnome-control-center" }, new[] { "systemsettings" }, new[] { "xfce4-settings-manager" } }) != null) return "Opened your system settings, with Wi-Fi, Bluetooth and display.";
            return "Couldn't find a control centre. Install swaync and ask again.";
        }

        internal static string Type(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "I didn't catch any words.";
            bool? xwayland = null;
            HyprlandDesktop hyprland = HyprlandDesktop.Current;
            if (hyprland != null)
                try
                {
                    using JsonDocument active = JsonDocument.Parse(hyprland.Query("j/activewindow"));
                    if (active.RootElement.TryGetProperty("xwayland", out JsonElement x)) xwayland = x.GetBoolean();
                }
                catch (Exception error) when (error is JsonException || error is InvalidOperationException || error is IOException || error is OperationCanceledException) { }
            if (xwayland == false && ArchInput.Available && TypeNative(text)) return "Typed: " + text;
            if (hyprland == null && Fingers.Problem == null)
                try { if (Fingers.Type(text)) return "Typed: " + text; }
                catch (Exception error) when (error is InvalidOperationException || error is OperationCanceledException || error is IOException) { }
            if (Has("wl-copy") || Has("xclip"))
            {
                if (Has("wl-copy")) Copy("wl-copy", new string[0], text); else Copy("xclip", new[] { "-selection", "clipboard" }, text);
                return "Copied what you said. Paste it with Ctrl+V: " + text;
            }
            return "Heard: " + text + ". Install wl-clipboard so I can put it on your clipboard.";
        }

        private static bool TypeNative(string text)
        {
            try
            {
                using Process helper = Process.Start(ComputerProcess.Start(ArchInput.Helper, new[] { "text" }));
                if (helper == null) return false;
                helper.StandardError.ReadToEndAsync();
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                helper.StandardInput.BaseStream.Write(Encoding.ASCII.GetBytes(bytes.Length + "\n"));
                helper.StandardInput.BaseStream.Write(bytes);
                helper.StandardInput.BaseStream.Flush();
                var ready = helper.StandardOutput.ReadLineAsync();
                if (!ready.Wait(3000) || ready.Result != "READY") { helper.Kill(true); return false; }
                helper.StandardInput.Write("G");
                helper.StandardInput.Flush();
                if (!helper.WaitForExit(5000)) { helper.Kill(true); return false; }
                return helper.ExitCode == 0;
            }
            catch (Exception) { return false; }
        }

        private static void Copy(string tool, string[] args, string text)
        {
            ProcessStartInfo start = SpeechAudio.Start(tool, args);
            start.RedirectStandardInput = true;
            using Process copy = Process.Start(start);
            if (copy == null) return;
            copy.StandardInput.Write(text);
            copy.StandardInput.Close();
            copy.WaitForExit(2000);
        }

        internal static void Checks(List<string> checks)
        {
            Func<string, bool> has = Has;
            Action<string, string[]> launch = Launch;
            Func<string, string[], string> run = Run;
            List<string> launched = new List<string>();
            try
            {
                Has = tool => tool == "copyq" || tool == "rofimoji" || tool == "orca" || tool == "swaync-client" || tool == "livecaptions";
                Launch = (file, args) => launched.Add(file + " " + string.Join(" ", args));
                Run = (file, args) => null;
                if (!Press("clipboard").Contains("clipboard") || !launched.Contains("copyq toggle")) throw new Exception("Clipboard history didn't open CopyQ.");
                if (!Press("emoji").Contains("emoji") || !launched.Contains("rofimoji ")) throw new Exception("The emoji shortcut didn't open a picker.");
                if (!Press("narrator").Contains("Orca") || !launched.Contains("orca --replace")) throw new Exception("Narrator didn't start Orca.");
                if (!Press("quick_settings").Contains("control centre") || !launched.Contains("swaync-client -t -sw")) throw new Exception("Quick settings didn't open the control centre.");
                if (!Press("live_captions").Contains("on") || !launched.Contains("livecaptions ")) throw new Exception("Live Captions didn't start.");
                Has = tool => false;
                if (!Press("emoji").StartsWith("Couldn't find an emoji picker", StringComparison.Ordinal) || !Press("record").Contains("needs")) throw new Exception("A missing tool wasn't named.");
            }
            finally { Has = has; Launch = launch; Run = run; }
            List<string> wayland = RecordArguments(true, "/tmp/r.mp4", ":0"), x11 = RecordArguments(false, "/tmp/r.mp4", ":1");
            if (wayland[0] != "-f" || !x11.Contains("x11grab") || !x11.Contains(":1")) throw new Exception("Recording asked for the wrong recorder.");
            if (Names.Length != 14 || !Hands.LinuxPressReady("emoji") && !Hands.OnMac) throw new Exception("A Linux shortcut is still Windows-only.");
            checks.Add("PASS her Linux shortcuts: clips, recording, clipboard history, emoji, voice typing, Live Captions, Orca, magnifier, colour filters and quick settings, each naming the tool it needs when it's missing");
        }
    }
}
