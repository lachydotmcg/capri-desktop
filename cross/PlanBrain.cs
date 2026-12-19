using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace CapriDesktop
{
    internal sealed class PlanBrain : IBrainProvider
    {
        internal const string Proposal = PlanBrainShared.Proposal;
        private readonly string python, accounts, model, visionModel, effort, visionEffort;
        private readonly int? tokens, visionTokens;
        private readonly bool ownsAccount;
        private readonly object gate = new object();
        private readonly SemaphoreSlim serial = new SemaphoreSlim(1, 1);
        private Process running;
        private int generation;
        public int Generation { get { return Volatile.Read(ref generation); } }
        public string Identity { get { return "chatgpt-plan:" + Account(); } }

        internal PlanBrain(string python, string accounts, string model, string visionModel, string effort, string visionEffort, int? tokens, int? visionTokens, bool ownsAccount = false)
        {
            this.python = python; this.accounts = accounts; this.model = model; this.visionModel = visionModel; this.effort = effort; this.visionEffort = visionEffort; this.ownsAccount = ownsAccount; this.tokens = tokens; this.visionTokens = visionTokens;
        }

        private string Account()
        {
            string path = Path.Combine(accounts, "active.json");
            if (new FileInfo(path).LinkTarget != null || (File.GetUnixFileMode(path) & (UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.OtherRead | UnixFileMode.OtherWrite)) != 0)
                throw new BrainException("The account reference must be private and cannot be a link.");
            using JsonDocument record = JsonDocument.Parse(File.ReadAllText(path));
            string id = record.RootElement.GetProperty("account").GetString();
            if (id == null || id.Length != 64 || id.Any(c => !"0123456789abcdef".Contains(c))) throw new BrainException("Invalid account reference.");
            return id;
        }

        public string Complete(string unusedModel, List<ChatMessage> messages, string tools, List<KeyValuePair<string, ToolArguments>> calls, int limit, Action<string> streamed, string purpose, string parts = null)
        {
            if (Brain.Off) { Brain.TurnAway("ChatGPT plan"); throw new BrainException(Brain.OffLine, true); }
            int ticket = Generation;
            serial.Wait();
            try
            {
                if (Generation != ticket) throw new OperationCanceledException();
                if (ownsAccount) NativeAccount.Run(python, accounts, false, model, null,
                    child => { lock (gate) { running = child; if (ticket != generation) Bridge.Kill(child); } }, () => ticket == Generation);
                lock (gate) running = null;
                string account = Account();
                List<object> input = new List<object>();
                StringBuilder instructions = new StringBuilder();
                foreach (ChatMessage message in messages)
                {
                    if (message.Role == "system") { instructions.AppendLine(message.Content); continue; }
                    List<object> content = new List<object> { new { type = message.Role == "assistant" ? "output_text" : "input_text", text = message.Content ?? "" } };
                    if (message.Content == "@capri-image@")
                    {
                        content.Clear();
                        foreach (KeyValuePair<string, string> part in PlanBrainShared.ReadParts(parts))
                            if (part.Key == "text") content.Add(new { type = "input_text", text = part.Value });
                            else content.Add(new { type = "input_image", image_url = "data:" + part.Key + ";base64," + part.Value, detail = "original" });
                    }
                    if (message.Images != null) foreach (string image in message.Images)
                        content.Add(new { type = "input_image", image_url = "data:" + (message.ImageMime ?? "image/jpeg") + ";base64," + image, detail = "original" });
                    input.Add(new { role = message.Role == "assistant" ? "assistant" : "user", content });
                }
                if (tools != null)
                    instructions.Append(Proposal).Append(tools);
                NativeAccount.CheckPlan();
                using Process child = Bridge.Start(python, "plan_bridge.py", "plan", accounts);
                lock (gate)
                {
                    if (ticket != generation) { Bridge.Kill(child); throw new OperationCanceledException(); }
                    running = child;
                }
                string selected = (purpose == "vision" || purpose == "computer") && !string.IsNullOrEmpty(visionModel) ? visionModel : model;
                using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
                using CancellationTokenRegistration abort = timeout.Token.Register(() => Bridge.Kill(child));
                child.StandardInput.WriteLine(JsonSerializer.Serialize(new { account_directory = accounts, account, model = selected, effort = (purpose == "vision" || purpose == "computer") ? visionEffort : effort, limit = (purpose == "vision" || purpose == "computer") ? visionTokens ?? Math.Max(1024, limit) : tokens ?? Math.Max(512, limit), messages = input, instructions = instructions.ToString(), format = purpose == "computer" ? "computer_action" : null }));
                child.StandardInput.Close();
                string answer = null;
                StringBuilder partial = new StringBuilder();

                while (true)
                {
                    string line = Bridge.ReadLine(child.StandardOutput, 256000);
                    if (line == null) break;
                    if (line.Length > 256000 || Generation != ticket || Account() != account) { Bridge.Kill(child); throw new OperationCanceledException(); }
                    using JsonDocument item = JsonDocument.Parse(line);
                    string kind = item.RootElement.GetProperty("event").GetString();
                    if (kind == "error") throw new BrainException(item.RootElement.GetProperty("message").GetString());
                    if (kind == "delta")
                    {
                        partial.Append(item.RootElement.GetProperty("text").GetString());
                        if (partial.Length > 64000) throw new BrainException("The model response exceeded its text limit.");
                        if (tools == null && streamed != null) streamed(partial.ToString());
                    }
                    else if (kind == "done") answer = item.RootElement.GetProperty("text").GetString();
                    else throw new BrainException("Unexpected account bridge response.");
                }
                child.WaitForExit();
                if (timeout.IsCancellationRequested || Generation != ticket || Account() != account) throw new OperationCanceledException();
                if (child.ExitCode != 0 || answer == null || answer != partial.ToString())
                {
                    if (child.ExitCode != 0) Bridge.LogError("plan", child);
                    throw new BrainException("The model response did not finish; no action was executed.");
                }
                return tools == null ? answer : Proposals(answer, tools, calls);
            }
            finally
            {
                lock (gate) { if (running != null) { Bridge.Kill(running); running = null; } }
                serial.Release();
            }
        }

        internal static string Proposals(string answer, string catalog, List<KeyValuePair<string, ToolArguments>> calls)
        {
            return PlanBrainShared.Proposals(answer, catalog, calls);
        }

        public void Cancel()
        {
            lock (gate) { Interlocked.Increment(ref generation); if (running != null) Bridge.Kill(running); }
        }
    }
}
