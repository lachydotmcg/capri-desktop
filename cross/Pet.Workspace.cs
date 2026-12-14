using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal static class LinuxWorkspace
    {
        internal const string Missing = "Couldn't start the chat because Claude Code is missing.";
        private static readonly string[] Terminals = { "xdg-terminal-exec", "kitty", "ghostty", "alacritty", "foot", "wezterm", "rio", "konsole", "gnome-terminal", "ptyxis", "xfce4-terminal", "xterm" };

        internal static string Home
        {
            get
            {
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return string.IsNullOrEmpty(profile) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Capri", "Workspace") : Path.Combine(profile, "Capri", "Workspace");
            }
        }

        internal static string Terminal()
        {
            string chosen = Environment.GetEnvironmentVariable("TERMINAL");
            if (!string.IsNullOrWhiteSpace(chosen) && SpeechAudio.OnPath(Path.GetFileName(chosen.Trim().Split(' ')[0]))) return Path.GetFileName(chosen.Trim().Split(' ')[0]);
            foreach (string terminal in Terminals) if (SpeechAudio.OnPath(terminal)) return terminal;
            return null;
        }

        internal static List<string> Arguments(string terminal, string folder, List<string> command)
        {
            List<string> args = new List<string>();
            switch (terminal)
            {
                case "kitty": args.AddRange(new[] { "--directory", folder }); break;
                case "foot": args.AddRange(new[] { "-D", folder }); break;
                case "wezterm": args.AddRange(new[] { "start", "--cwd", folder, "--" }); break;
                case "ghostty": args.Add("--working-directory=" + folder); args.Add("-e"); break;
                case "alacritty": case "rio": args.AddRange(new[] { "--working-directory", folder, "-e" }); break;
                case "konsole": args.AddRange(new[] { "--workdir", folder, "-e" }); break;
                case "gnome-terminal": case "ptyxis": args.Add("--working-directory=" + folder); args.Add("--"); break;
                case "xfce4-terminal": args.AddRange(new[] { "--working-directory", folder, "-x" }); break;
                case "xdg-terminal-exec": break;
                default: args.Add("-e"); break;
            }
            args.AddRange(command);
            return args;
        }

        internal static string Sessions(string folder)
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string root = Path.Combine(profile, ".claude", "projects", folder.Replace('/', '-').Replace('.', '-'));
            if (!Directory.Exists(root)) return null;
            FileInfo[] chats = new DirectoryInfo(root).GetFiles("*.jsonl").OrderByDescending(f => f.LastWriteTimeUtc).Take(3).ToArray();
            if (chats.Length == 0) return null;
            StringBuilder text = new StringBuilder();
            foreach (FileInfo chat in chats)
            {
                string first = FirstAsk(chat.FullName) ?? "a chat";
                if (text.Length > 0) text.Append('\n');
                text.Append(first.Length > 100 ? first.Substring(0, 100).TrimEnd() + "..." : first).Append(": last active ").Append(chat.LastWriteTime.ToString("ddd HH:mm")).Append('.');
            }
            return text.ToString();
        }

        private static string FirstAsk(string path)
        {
            try
            {
                using StreamReader reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
                for (int i = 0; i < 200; i++)
                {
                    string line = reader.ReadLine();
                    if (line == null) break;
                    using JsonDocument row = JsonDocument.Parse(line);
                    if (!row.RootElement.TryGetProperty("type", out JsonElement type) || type.GetString() != "user") continue;
                    if (!row.RootElement.TryGetProperty("message", out JsonElement message) || !message.TryGetProperty("content", out JsonElement content)) continue;
                    if (content.ValueKind == JsonValueKind.String) return content.GetString().Trim();
                    foreach (JsonElement part in content.EnumerateArray())
                        if (part.TryGetProperty("text", out JsonElement said)) return said.GetString().Trim();
                }
            }
            catch (Exception) { }
            return null;
        }
    }

    internal sealed partial class Pet
    {
        private readonly List<KeyValuePair<string, Process>> workspaceChats = new List<KeyValuePair<string, Process>>();
        private bool workspaceOpened;

        private void SetUpWorkspace()
        {
            AddLinuxTool("workspace");
            Hands.Workspace = delegate(ToolArguments args) { return Dispatcher.UIThread.CheckAccess() ? WorkspaceTool(args) : Dispatcher.UIThread.Invoke(() => WorkspaceTool(args)); };
        }

        internal string WorkspaceTool(ToolArguments args)
        {
            args = args ?? new ToolArguments();
            string action = string.IsNullOrEmpty(args.Action) ? (string.IsNullOrEmpty(args.Task) ? "open" : "start") : args.Action;
            if (action == "status") return WorkspaceStatus();
            bool start = action == "start";
            if (start && string.IsNullOrWhiteSpace(args.Task)) return "What should the new chat do?";
            if (start && !string.IsNullOrEmpty(args.Folder) && !Directory.Exists(args.Folder)) return "That folder isn't here.";
            if (!SpeechAudio.OnPath("claude")) return LinuxWorkspace.Missing;
            string terminal = LinuxWorkspace.Terminal();
            if (terminal == null) return "Couldn't open Workspace: no terminal app found. Set $TERMINAL or install kitty, foot or alacritty.";
            string folder = start && !string.IsNullOrEmpty(args.Folder) ? args.Folder : LinuxWorkspace.Home;
            try { Directory.CreateDirectory(folder); }
            catch (Exception error) { return "Couldn't open Workspace: " + error.Message; }
            List<string> command = new List<string> { "claude" };
            if (start) command.Add(args.Task.Trim());
            ProcessStartInfo info = new ProcessStartInfo(terminal) { UseShellExecute = false, WorkingDirectory = folder };
            foreach (string arg in LinuxWorkspace.Arguments(terminal, folder, command)) info.ArgumentList.Add(arg);
            Process launched;
            try { launched = Process.Start(info); }
            catch (Exception error) { return "Couldn't open Workspace: " + error.Message; }
            workspaceOpened = true;
            if (!start) return "Opened Workspace.";
            if (launched != null)
            {
                workspaceChats.Insert(0, new KeyValuePair<string, Process>(args.Task.Trim(), launched));
                while (workspaceChats.Count > 6) workspaceChats.RemoveAt(workspaceChats.Count - 1);
            }
            return "Started a Claude Code chat in " + (folder == LinuxWorkspace.Home ? "my Workspace" : folder) + ". It's working in its own window.";
        }

        private string WorkspaceStatus()
        {
            StringBuilder text = new StringBuilder();
            foreach (KeyValuePair<string, Process> chat in workspaceChats.Take(3))
            {
                bool running;
                try { running = !chat.Value.HasExited; }
                catch (Exception) { running = false; }
                if (text.Length > 0) text.Append('\n');
                text.Append(chat.Key.Length > 100 ? chat.Key.Substring(0, 100).TrimEnd() + "..." : chat.Key).Append(": ").Append(running ? "working." : "finished.");
            }
            if (text.Length > 0) return text.ToString();
            string sessions = LinuxWorkspace.Sessions(LinuxWorkspace.Home);
            if (sessions != null) return sessions;
            return workspaceOpened ? "No Workspace chats yet." : "Workspace hasn't been opened and has no chats.";
        }

        internal static void WorkspaceChecks(List<string> checks)
        {
            List<string> claude = new List<string> { "claude", "fix the build" };
            if (string.Join(" ", LinuxWorkspace.Arguments("kitty", "/w", claude)) != "--directory /w claude fix the build"
                || string.Join(" ", LinuxWorkspace.Arguments("foot", "/w", claude)) != "-D /w claude fix the build"
                || string.Join(" ", LinuxWorkspace.Arguments("wezterm", "/w", claude)) != "start --cwd /w -- claude fix the build"
                || string.Join(" ", LinuxWorkspace.Arguments("gnome-terminal", "/w", claude)) != "--working-directory=/w -- claude fix the build"
                || string.Join(" ", LinuxWorkspace.Arguments("xterm", "/w", claude)) != "-e claude fix the build")
                throw new Exception("Workspace asked a terminal for the wrong thing.");
            if (!LinuxWorkspace.Home.EndsWith(System.IO.Path.Combine("Capri", "Workspace"), StringComparison.Ordinal)) throw new Exception("Workspace's folder moved.");
            if (Hands.Unable("workspace", new ToolArguments { Action = "open" }) != null && !Hands.OnMac) throw new Exception("Workspace is still Windows-only on Linux.");
            string status = Hands.Do("workspace", new ToolArguments { Action = "status" });
            if (!Hands.OnMac && (status == null || status.StartsWith("There's no tool", StringComparison.Ordinal) || status == "Couldn't open Workspace.")) throw new Exception("Her workspace tool doesn't reach Workspace on Linux: " + status);
            checks.Add("PASS Workspace on Linux opens Claude Code in your terminal, in her Workspace folder or yours, with your task as its own argument");
        }
    }
}
