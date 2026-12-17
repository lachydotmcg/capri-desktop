using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    internal sealed class ClaudePlanBrain : IBrainProvider
    {
        internal const string Kind = "claudecode", ProviderId = "claude-plan";
        internal const string Upgrade = "Update Claude Code before using Claude plan in Capri.";
        internal const int Wait = PlanBrainShared.Wait;
        private const int Most = PlanBrainShared.Most;
        internal static string ClaudeOverride, FolderOverride;
        private static readonly string[] RuntimeEnvironment = { "HOME", "PATH", "LANG", "LC_ALL", "LC_CTYPE", "TMPDIR", "USER", "LOGNAME", "XDG_CONFIG_HOME", "XDG_DATA_HOME", "DBUS_SESSION_BUS_ADDRESS" };
        private readonly string model;
        private readonly object gate = new object();
        private readonly SemaphoreSlim serial = new SemaphoreSlim(1, 1);
        private Process running;
        private Func<bool> checking;
        private int generation;
        public int Generation { get { return Volatile.Read(ref generation); } }
        public string Identity { get { return "claude-plan:" + model; } }

        internal ClaudePlanBrain(string model) { this.model = model; }

        internal static void Demand()
        {
            NetGate.Demand(new Uri("https://api.anthropic.com"), "brain");
            NetGate.Demand(new Uri("https://claude.ai"), "brain");
        }

        internal static string Find(string home = null)
        {
            if (!string.IsNullOrEmpty(ClaudeOverride)) return File.Exists(ClaudeOverride) ? ClaudeOverride : null;
            home ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] spots = { Path.Combine(home, ".local", "bin", "claude"), Path.Combine(home, ".claude", "local", "claude"), ArchApps.Executable("claude"), "/opt/homebrew/bin/claude", "/usr/local/bin/claude", Path.Combine(home, ".npm-global", "bin", "claude"), "/usr/bin/claude" };
            foreach (string spot in spots) if (spot != null && Runs(spot)) return spot;
            return null;
        }

        private static bool Runs(string path)
        {
            try { return File.Exists(path) && (File.GetUnixFileMode(path) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal void Check(Func<bool> current)
        {
            checking = current;
            try { Complete(null, new List<ChatMessage> { new ChatMessage("system", "Reply with OK and nothing else."), new ChatMessage("user", "OK?") }, null, null, 0, null, "chat"); }
            finally { checking = null; }
        }

        public string Complete(string unusedModel, List<ChatMessage> messages, string tools, List<KeyValuePair<string, ToolArguments>> calls, int limit, Action<string> streamed, string purpose, string parts = null)
        {
            int ticket = Generation;
            serial.Wait();
            try
            {
                if (Generation != ticket || checking?.Invoke() == false) throw new OperationCanceledException();
                if (Brain.Off) { Brain.TurnAway(Plans.App(Kind)); throw new BrainException(Brain.OffLine, true); }
                Demand();
                string app = Find();
                if (app == null) throw new BrainException(Plans.Missing(Kind), true);
                List<KeyValuePair<string, string>> pictures = new List<KeyValuePair<string, string>>();
                string prompt = Prompt(messages, parts, out string system, pictures);
                if (tools != null) system += PlanBrainShared.Proposal + tools;
                string said = Think(app, system, Streamed(prompt, pictures), ticket, string.Join(" ", pictures.Select(picture => picture.Value)));
                if (tools == null) return said;
                string answer = Unfenced(said);
                if (!answer.StartsWith("{", StringComparison.Ordinal)) return said;
                return PlanBrainShared.Proposals(answer, tools, calls);
            }
            finally
            {
                lock (gate) { if (running != null) { Bridge.Kill(running); running = null; } }
                serial.Release();
            }
        }

        private string Think(string app, string system, string input, int ticket, string images)
        {
            string run = FolderOverride == null ? Directory.CreateTempSubdirectory("capri-claude-").FullName
                : Directory.CreateDirectory(Path.Combine(FolderOverride, Guid.NewGuid().ToString("N")),
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute).FullName;
            try
            {
                string rules = Path.Combine(run, "system.txt");
                File.WriteAllText(rules, system, new UTF8Encoding(false));
                List<string> args = new List<string> { "-p", "--verbose", "--input-format", "stream-json", "--output-format", "stream-json", "--tools", "", "--strict-mcp-config",
                    "--mcp-config", "{\"mcpServers\":{}}", "--no-session-persistence", "--setting-sources", "project", "--safe-mode", "--disable-slash-commands",
                    "--system-prompt", PlanBrainShared.SystemPrompt, "--append-system-prompt-file", rules };
                if (!string.IsNullOrEmpty(model)) { args.Add("--model"); args.Add(model); }
                Ran claude = Start(app, args, input, run, ticket);
                if (claude.Code != 0 && Regex.IsMatch(claude.Errors, @"unknown option '(--safe-mode|--disable-slash-commands)'"))
                    throw new BrainException(Upgrade, true);
                string said = null;
                bool failed = false;
                foreach (string line in claude.Output.Split('\n'))
                {
                    if (line.Trim().Length == 0) continue;
                    try
                    {
                        using JsonDocument row = JsonDocument.Parse(line);
                        JsonElement root = row.RootElement;
                        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("type", out JsonElement type) || type.ValueKind != JsonValueKind.String || type.GetString() != "result") continue;
                        said = root.TryGetProperty("result", out JsonElement result) && result.ValueKind == JsonValueKind.String ? result.GetString() : "";
                        failed = root.TryGetProperty("is_error", out JsonElement error) && error.ValueKind == JsonValueKind.True;
                    }
                    catch (JsonException) { }
                }
                if (claude.Code != 0 || said == null || failed || said.Trim().Length == 0)
                    throw Problem(Brain.RedactedImages((said ?? "") + "\n" + claude.Errors, images));
                return said.Trim();
            }
            finally
            {
                try { Directory.Delete(run, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        internal static string Prompt(List<ChatMessage> messages, string parts, out string system, List<KeyValuePair<string, string>> pictures)
        {
            return PlanBrainShared.Prompt(messages, parts, out system, pictures);
        }

        internal static string Streamed(string prompt, List<KeyValuePair<string, string>> pictures)
        {
            return PlanBrainShared.Streamed(prompt, pictures);
        }

        internal static string Unfenced(string said)
        {
            return PlanBrainShared.Unfenced(said);
        }

        internal enum Failure { Other, SignIn, Limit }

        internal static Failure ProblemKind(string output)
        {
            return (Failure)PlanBrainShared.ProblemKind(output);
        }

        internal static BrainException Problem(string output)
        {
            Failure failure = ProblemKind(output);
            string summary = PlanBrainShared.ProblemSummary(Kind, (PlanBrainShared.PlanFailure)failure);
            if (summary != null) return new BrainException(summary, true);
            return new BrainException("Claude Code couldn't answer. Check that it works in your terminal and try again.", true);
        }

        private sealed class Ran
        {
            internal int Code;
            internal string Output = "", Errors = "";
        }

        private Ran Start(string app, List<string> args, string input, string folder, int ticket)
        {
            if (Brain.Off) { Brain.TurnAway(Plans.App(Kind)); throw new BrainException(Brain.OffLine, true); }
            ProcessStartInfo start = ComputerProcess.Start(app, args.ToArray());
            start.WorkingDirectory = folder;
            start.StandardOutputEncoding = Encoding.UTF8;
            start.StandardErrorEncoding = Encoding.UTF8;
            var inherited = RuntimeEnvironment.Where(name => start.Environment.ContainsKey(name))
                .ToDictionary(name => name, name => start.Environment[name]);
            start.Environment.Clear();
            foreach (var value in inherited) start.Environment[value.Key] = value.Value;
            start.Environment[PlanBrainShared.NonEssentialTrafficEnv] = "1";
            start.Environment[PlanBrainShared.NoColorEnv] = "1";
            StringBuilder output = new StringBuilder(), errors = new StringBuilder();
            using Process process = new Process { StartInfo = start };
            process.OutputDataReceived += (_, e) => { if (e.Data != null) lock (output) if (e.Data.Length < Most - output.Length) output.Append(e.Data).Append('\n'); };
            process.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (errors) if (e.Data.Length < Most - errors.Length) errors.Append(e.Data).Append('\n'); };
            void StopForPrivacy()
            {
                if (NetGate.Offline || !NetGate.On("brain"))
                    lock (gate) { if (ReferenceEquals(running, process)) Bridge.Kill(process); }
            }
            NetGate.Changed += StopForPrivacy;
            try
            {
                lock (gate)
                {
                    if (ticket != generation || checking?.Invoke() == false) throw new OperationCanceledException();
                    Demand();
                    try { process.Start(); }
                    catch (System.ComponentModel.Win32Exception) { throw new BrainException("Claude Code wouldn't start. Try running it in your terminal.", true); }
                    running = process;
                }
                StopForPrivacy();
                using CancellationTokenSource timeout = new CancellationTokenSource(Wait);
                using CancellationTokenRegistration abort = timeout.Token.Register(() => Bridge.Kill(process));
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                try
                {
                    using StreamWriter writer = new StreamWriter(process.StandardInput.BaseStream, new UTF8Encoding(false));
                    writer.Write(input);
                }
                catch (IOException) { }
                process.WaitForExit();
                if (Generation != ticket || checking?.Invoke() == false) throw new OperationCanceledException();
                Demand();
                if (timeout.IsCancellationRequested)
                    throw new BrainException("Claude Code took too long to answer. Try again, or pick a faster model under BRAIN.", true);
                Ran ran = new Ran { Code = process.ExitCode };
                lock (output) ran.Output = output.ToString();
                lock (errors) ran.Errors = errors.ToString();
                return ran;
            }
            finally
            {
                NetGate.Changed -= StopForPrivacy;
                lock (gate)
                {
                    if (ReferenceEquals(running, process))
                    {
                        Bridge.Kill(process);
                        running = null;
                    }
                }
            }
        }

        public void Cancel()
        {
            lock (gate) { Interlocked.Increment(ref generation); if (running != null) Bridge.Kill(running); }
        }
    }
}
