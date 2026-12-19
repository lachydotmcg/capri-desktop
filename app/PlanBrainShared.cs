using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    internal static class PlanBrainShared
    {
        internal enum PlanFailure { Other, SignIn, Limit }

        internal const int Wait = 120000;
        internal const int Most = 4 * 1024 * 1024;
        internal const string Proposal = "\nReturn only a JSON object with text (string) and calls (array, at most 4). Each call has name and arguments conforming to exactly one available function. Use calls=[] for no action. Never claim execution; these are proposals checked by the native app. The function catalog is: ";
        internal const string NonEssentialTrafficEnv = "CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC";
        internal const string NoColorEnv = "NO_COLOR";
        internal const string SystemPrompt = "You are Capri.";
        internal const string TranscriptIntro = "The chat so far, oldest first. Write only Capri's next message.\n";
        internal const string CodexInstructions = "\nAnswer with text only, as Capri. Don't run commands, read files or change anything: her own tools are listed above when she has any.\n";
        internal static readonly string[] ClaudeNewerFlags = { "--safe-mode", "--disable-slash-commands" };

        private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
        private static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.None, RegexTimeout);
        private static readonly Regex SignInPattern = new Regex(@"not (?:logged|signed) in|log ?in|sign ?in|authenticat|oauth|unauthori[sz]ed|invalid api key|\b401\b|credential", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        private static readonly Regex LimitPattern = new Regex(@"usage limit|limit reached|hit your limit|rate.?limit|quota|too many requests|\b429\b|limit will reset|resets? at|\breset(?:s|ting)?\s+\d", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        private static readonly Regex FencedPattern = new Regex(@"\A\s*```(?:json)?[ \t]*\r?\n(.*?)\r?\n?[ \t]*```\s*\z", RegexOptions.Singleline, RegexTimeout);
        private static readonly Regex UnknownOptionPattern = new Regex(@"unknown option '(--[a-z-]+)'", RegexOptions.None, RegexTimeout);

        internal static string CollapseSpace(string text)
        {
            string raw = text ?? "";
            try { return Whitespace.Replace(raw, " ").Trim(); }
            catch (RegexMatchTimeoutException) { return raw.Trim(); }
        }

        internal static string Short(string text)
        {
            string value = text ?? "";
            return value.Length > 160 ? value.Substring(0, 157) + "..." : value;
        }

        internal static string UnknownOption(string text)
        {
            try
            {
                Match unknown = UnknownOptionPattern.Match(text ?? "");
                return unknown.Success ? unknown.Groups[1].Value : null;
            }
            catch (RegexMatchTimeoutException) { return null; }
        }

        internal static string Unfenced(string said)
        {
            string raw = said ?? "";
            try
            {
                Match fenced = FencedPattern.Match(raw);
                return (fenced.Success ? fenced.Groups[1].Value : raw).Trim();
            }
            catch (RegexMatchTimeoutException) { return raw.Trim(); }
        }

        internal static PlanFailure ProblemKind(string output)
        {
            string text = CollapseSpace(output);
            try
            {
                if (SignInPattern.IsMatch(text)) return PlanFailure.SignIn;
                if (LimitPattern.IsMatch(text)) return PlanFailure.Limit;
            }
            catch (RegexMatchTimeoutException) { return PlanFailure.Other; }
            return PlanFailure.Other;
        }

        internal static string ProblemSummary(string kind, PlanFailure failure)
        {
            if (failure == PlanFailure.SignIn)
                return kind == "codex" ? "Codex isn't signed in. Run codex login first." : "Claude Code isn't signed in. Run claude and sign in.";
            if (failure == PlanFailure.Limit)
                return "Your " + Plans.Plan(kind) + " is out of messages for now.";
            return null;
        }

        internal static string Transcript(List<KeyValuePair<string, string>> chat)
        {
            if (chat != null && chat.Count == 1 && chat[0].Key == "user")
            {
                string value = chat[0].Value ?? "";
                return value.TrimStart().StartsWith("/", StringComparison.Ordinal) ? "Them: " + value : value;
            }
            StringBuilder transcript = new StringBuilder(TranscriptIntro);
            if (chat != null)
                foreach (KeyValuePair<string, string> said in chat)
                    transcript.Append('\n').Append(said.Key == "assistant" ? "Capri: " : "Them: ").Append(said.Value ?? "");
            return transcript.ToString();
        }

        internal static string Prompt(List<ChatMessage> messages, bool codex, out string system, out List<string> pictures)
        {
            StringBuilder rules = new StringBuilder();
            pictures = new List<string>();
            List<KeyValuePair<string, string>> chat = new List<KeyValuePair<string, string>>();
            if (messages != null)
            {
                foreach (ChatMessage message in messages)
                {
                    if (message == null) continue;
                    if (message.Images != null) pictures.AddRange(message.Images);
                    if (message.Role == "system")
                    {
                        if (rules.Length > 0) rules.Append("\n\n");
                        rules.Append(message.Content);
                    }
                    else
                    {
                        chat.Add(new KeyValuePair<string, string>(message.Role, message.Content ?? ""));
                    }
                }
            }
            system = rules.ToString();
            string asked = Transcript(chat);
            if (!codex) return asked;
            return "<instructions>\n" + system + CodexInstructions + "</instructions>\n\n" + asked;
        }

        internal static string Prompt(List<ChatMessage> messages, string parts, out string system, List<KeyValuePair<string, string>> pictures)
        {
            StringBuilder rules = new StringBuilder();
            List<KeyValuePair<string, string>> chat = new List<KeyValuePair<string, string>>();
            if (messages != null)
            {
                foreach (ChatMessage message in messages)
                {
                    if (message == null) continue;
                    if (message.Role == "system")
                    {
                        if (rules.Length > 0) rules.Append("\n\n");
                        rules.Append(message.Content);
                    }
                    else
                    {
                        chat.Add(new KeyValuePair<string, string>(message.Role, Words(message, parts, pictures)));
                    }
                }
            }
            system = rules.ToString();
            return Transcript(chat);
        }

        internal static List<KeyValuePair<string, string>> ReadParts(string parts)
        {
            if (parts == null) throw new BrainException("Image content is missing.");
            List<object> list;
            try { list = HuskJson.List(HuskJson.Read(parts)); }
            catch (FormatException) { throw new BrainException("Only captured image bytes are supported."); }
            if (list == null) throw new BrainException("Only captured image bytes are supported.");
            List<KeyValuePair<string, string>> found = new List<KeyValuePair<string, string>>();
            foreach (object item in list)
            {
                Dictionary<string, object> part = item as Dictionary<string, object>;
                object typeObj;
                string type = part != null && part.TryGetValue("type", out typeObj) ? typeObj as string : null;
                if (type == "text")
                {
                    object textObj;
                    string text = part.TryGetValue("text", out textObj) ? textObj as string : null;
                    if (text == null) throw new BrainException("Only captured image bytes are supported.");
                    found.Add(new KeyValuePair<string, string>("text", text));
                    continue;
                }
                string url = null;
                if (type == "image_url")
                {
                    Dictionary<string, object> imageUrl = HuskJson.Get(part, "image_url") as Dictionary<string, object>;
                    url = imageUrl == null ? null : HuskJson.Get(imageUrl, "url") as string;
                }
                else if (type == "image")
                {
                    Dictionary<string, object> source = HuskJson.Get(part, "source") as Dictionary<string, object>;
                    string media = source == null ? null : HuskJson.Get(source, "media_type") as string;
                    string data = source == null ? null : HuskJson.Get(source, "data") as string;
                    if (media != null && data != null) url = "data:" + media + ";base64," + data;
                }
                string mime = url == null ? null
                    : url.StartsWith("data:image/jpeg;base64,", StringComparison.Ordinal) ? "image/jpeg"
                    : url.StartsWith("data:image/png;base64,", StringComparison.Ordinal) ? "image/png" : null;
                if (mime == null) throw new BrainException("Only captured image bytes are supported.");
                found.Add(new KeyValuePair<string, string>(mime, url.Substring(url.IndexOf(',') + 1)));
            }
            return found;
        }

        private static string Words(ChatMessage message, string parts, List<KeyValuePair<string, string>> pictures)
        {
            if (message.Images != null && pictures != null)
                foreach (string image in message.Images)
                    pictures.Add(new KeyValuePair<string, string>(message.ImageMime ?? "image/jpeg", image));
            if (message.Content != "@capri-image@") return message.Content ?? "";
            StringBuilder text = new StringBuilder();
            foreach (KeyValuePair<string, string> part in ReadParts(parts))
            {
                if (part.Key == "text")
                {
                    if (text.Length > 0) text.Append('\n');
                    text.Append(part.Value);
                }
                else if (pictures != null)
                {
                    pictures.Add(part);
                }
            }
            return text.ToString();
        }

        internal static string Streamed(string prompt, List<KeyValuePair<string, string>> pictures)
        {
            List<object> blocks = new List<object>();
            if (pictures != null)
                foreach (KeyValuePair<string, string> picture in pictures)
                    blocks.Add(HuskJson.Map("type", "image", "source", HuskJson.Map("type", "base64", "media_type", picture.Key, "data", picture.Value)));
            blocks.Add(HuskJson.Map("type", "text", "text", prompt));
            return HuskJson.Write(HuskJson.Map("type", "user", "message", HuskJson.Map("role", "user", "content", blocks))) + "\n";
        }

        internal static string Streamed(string prompt, List<string> pictures, string mime = "image/jpeg")
        {
            List<KeyValuePair<string, string>> pairs = new List<KeyValuePair<string, string>>();
            if (pictures != null)
                foreach (string picture in pictures)
                    pairs.Add(new KeyValuePair<string, string>(mime, picture));
            return Streamed(prompt, pairs);
        }

        internal static string Proposals(string answer, string catalog, List<KeyValuePair<string, ToolArguments>> calls)
        {
            List<object> schema;
            Dictionary<string, object> root;
            try
            {
                schema = HuskJson.List(HuskJson.Read(catalog));
                root = HuskJson.Read(answer) as Dictionary<string, object>;
            }
            catch (FormatException)
            {
                throw new BrainException("The model returned an invalid action proposal.");
            }
            object textObj;
            object proposedObj;
            if (schema == null || root == null || root.Count != 2
                || !root.TryGetValue("text", out textObj) || !(textObj is string)
                || !root.TryGetValue("calls", out proposedObj))
                throw new BrainException("The model returned an invalid action proposal.");
            List<object> proposed = HuskJson.List(proposedObj);
            if (proposed == null || proposed.Count > 4)
                throw new BrainException("The model returned an invalid action proposal.");
            List<KeyValuePair<string, ToolArguments>> checkedCalls = new List<KeyValuePair<string, ToolArguments>>();
            foreach (object item in proposed)
            {
                Dictionary<string, object> call = item as Dictionary<string, object>;
                if (call == null || call.Count != 2) throw new BrainException("Invalid action fields.");
                object nameObj;
                if (!call.TryGetValue("name", out nameObj)) throw new BrainException("The model returned an invalid action proposal.");
                if (nameObj != null && !(nameObj is string)) throw new BrainException("The model returned an invalid action proposal.");
                string name = nameObj as string;
                Dictionary<string, object> function = FindFunction(schema, name);
                if (function == null) throw new BrainException("The proposed action is not enabled.");
                object argsObj;
                object paramsObj;
                if (!call.TryGetValue("arguments", out argsObj) || !function.TryGetValue("parameters", out paramsObj))
                    throw new BrainException("The model returned an invalid action proposal.");
                Dictionary<string, object> parameters = paramsObj as Dictionary<string, object>;
                if (parameters == null) throw new BrainException("The model returned an invalid action proposal.");
                Validate(argsObj, parameters, 0);
                try
                {
                    using (MemoryStream encoded = new MemoryStream(Encoding.UTF8.GetBytes(HuskJson.Write(argsObj))))
                        checkedCalls.Add(new KeyValuePair<string, ToolArguments>(name, (ToolArguments)new DataContractJsonSerializer(typeof(ToolArguments)).ReadObject(encoded)));
                }
                catch (SerializationException)
                {
                    throw new BrainException("The model returned an invalid action proposal.");
                }
            }
            calls.AddRange(checkedCalls);
            return (string)textObj;
        }

        private static Dictionary<string, object> FindFunction(List<object> schema, string name)
        {
            foreach (object entryObj in schema)
            {
                Dictionary<string, object> entry = entryObj as Dictionary<string, object>;
                object fnObj;
                if (entry == null || !entry.TryGetValue("function", out fnObj))
                    throw new BrainException("The model returned an invalid action proposal.");
                Dictionary<string, object> fn = fnObj as Dictionary<string, object>;
                object fnNameObj;
                if (fn == null || !fn.TryGetValue("name", out fnNameObj))
                    throw new BrainException("The model returned an invalid action proposal.");
                if (fnNameObj != null && !(fnNameObj is string))
                    throw new BrainException("The model returned an invalid action proposal.");
                if (name != null && (string)fnNameObj == name) return fn;
            }
            return null;
        }

        private static void Validate(object value, Dictionary<string, object> schema, int depth)
        {
            if (depth > 8) throw new BrainException("Action nesting exceeded its limit.");
            object typeObj = null;
            bool hasType = schema != null && schema.TryGetValue("type", out typeObj);
            string type = hasType ? typeObj as string : null;
            if (hasType && typeObj != null && type == null)
                throw new BrainException("The model returned an invalid action proposal.");
            long integerVal;
            HuskNumber integerRaw = value as HuskNumber;
            bool valid = type == "object" ? value is Dictionary<string, object>
                : type == "array" ? value is List<object>
                : type == "string" ? value is string
                : type == "boolean" ? value is bool
                : type == "number" ? value is HuskNumber
                : type == "integer" && integerRaw != null && long.TryParse(integerRaw.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out integerVal);
            if (!valid) throw new BrainException("An action argument has the wrong type.");
            object enumObj;
            if (schema.TryGetValue("enum", out enumObj))
            {
                List<object> options = HuskJson.List(enumObj);
                if (options == null) throw new BrainException("The model returned an invalid action proposal.");
                string rawValue = HuskJson.Write(value);
                bool matched = false;
                foreach (object option in options)
                    if (HuskJson.Write(option) == rawValue) { matched = true; break; }
                if (!matched) throw new BrainException("An action option is not allowed.");
            }
            if (type == "string" && ((string)value).Length > 16000) throw new BrainException("An action string is too long.");
            if (type == "object")
            {
                object propsObj;
                Dictionary<string, object> properties = schema.TryGetValue("properties", out propsObj) ? propsObj as Dictionary<string, object> : null;
                if (properties == null) throw new BrainException("The model returned an invalid action proposal.");
                Dictionary<string, object> obj = (Dictionary<string, object>)value;
                HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (KeyValuePair<string, object> field in obj)
                {
                    object ruleObj;
                    Dictionary<string, object> rule = properties.TryGetValue(field.Key, out ruleObj) ? ruleObj as Dictionary<string, object> : null;
                    if (!seen.Add(field.Key) || rule == null) throw new BrainException("An action contains unknown or duplicate arguments.");
                    Validate(field.Value, rule, depth + 1);
                }
                object reqObj;
                if (schema.TryGetValue("required", out reqObj))
                {
                    List<object> required = HuskJson.List(reqObj);
                    if (required == null) throw new BrainException("The model returned an invalid action proposal.");
                    foreach (object req in required)
                    {
                        string reqName = req as string;
                        if (reqName == null) throw new BrainException("The model returned an invalid action proposal.");
                        if (!seen.Contains(reqName)) throw new BrainException("An action omitted a required argument.");
                    }
                }
            }
            if (type == "array")
            {
                List<object> list = (List<object>)value;
                if (list.Count > 128) throw new BrainException("An action array is too long.");
                object itemsObj;
                Dictionary<string, object> itemSchema = schema.TryGetValue("items", out itemsObj) ? itemsObj as Dictionary<string, object> : null;
                if (itemSchema == null) throw new BrainException("The model returned an invalid action proposal.");
                foreach (object item in list) Validate(item, itemSchema, depth + 1);
            }
            HuskNumber numberRaw = value as HuskNumber;
            if (numberRaw != null)
            {
                double number;
                if (!double.TryParse(numberRaw.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) || double.IsNaN(number) || double.IsInfinity(number))
                    throw new BrainException("An action number is outside its bounds.");
                object minObj, maxObj;
                if (schema.TryGetValue("minimum", out minObj))
                {
                    double minVal;
                    if (!TryNumber(minObj, out minVal) || number < minVal) throw new BrainException("An action number is outside its bounds.");
                }
                if (schema.TryGetValue("maximum", out maxObj))
                {
                    double maxVal;
                    if (!TryNumber(maxObj, out maxVal) || number > maxVal) throw new BrainException("An action number is outside its bounds.");
                }
            }
        }

        private static bool TryNumber(object obj, out double value)
        {
            HuskNumber raw = obj as HuskNumber;
            value = 0;
            return raw != null && double.TryParse(raw.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static void Assert(bool ok, string why)
        {
            if (!ok) throw new Exception(why);
        }

        private static void AssertRejects(Action action, string why)
        {
            bool rejected = false;
            try { action(); }
            catch (BrainException) { rejected = true; }
            Assert(rejected, why);
        }

        internal static void Checks(List<string> checks)
        {
            Assert(Wait == 120000 && Most == 4 * 1024 * 1024 && Proposal.Contains("calls (array, at most 4)") && ClaudeNewerFlags.Length == 2, "PlanBrainShared constants changed.");
            Assert(CollapseSpace("  a \r\n\t  b  ") == "a b", "CollapseSpace failed.");
            Assert(Short("abc") == "abc" && Short(new string('x', 165)).Length == 160 && Short(new string('x', 165)).EndsWith("...", StringComparison.Ordinal), "Short failed.");
            Assert(UnknownOption("error: unknown option '--safe-mode'") == "--safe-mode" && UnknownOption("all good") == null, "UnknownOption failed.");
            Assert(Unfenced("```json\n{\"text\":\"ok\"}\n```") == "{\"text\":\"ok\"}" && Unfenced("  plain  ") == "plain", "Unfenced failed.");

            Assert(ProblemKind(null) == PlanFailure.Other && ProblemKind("") == PlanFailure.Other && ProblemKind("Network reset") == PlanFailure.Other, "ProblemKind false positive.");
            foreach (string signIn in new[] { "Not logged in", "Please sign in first", "Failed to authenticate: OAuth expired", "HTTP 401 unauthorized", "Invalid API key", "Missing credential" })
                Assert(ProblemKind(signIn) == PlanFailure.SignIn, "ProblemKind missed sign-in: " + signIn);
            foreach (string limit in new[] { "You've hit your limit", "Usage limit reached", "rate-limit exceeded", "429 Too Many Requests", "Quota exceeded", "Limit will reset at 5pm", "Resets 5pm" })
                Assert(ProblemKind(limit) == PlanFailure.Limit, "ProblemKind missed limit: " + limit);
            Assert(ProblemSummary("codex", PlanFailure.SignIn) == "Codex isn't signed in. Run codex login first."
                && ProblemSummary("claudecode", PlanFailure.SignIn) == "Claude Code isn't signed in. Run claude and sign in."
                && ProblemSummary("claudecode", PlanFailure.Limit) == "Your Claude plan is out of messages for now."
                && ProblemSummary("codex", PlanFailure.Limit) == "Your ChatGPT plan is out of messages for now."
                && ProblemSummary("claudecode", PlanFailure.Other) == null, "ProblemSummary failed.");

            string system;
            List<string> pictures;
            List<ChatMessage> single = new List<ChatMessage>
            {
                null,
                new ChatMessage("system", "Rule one."),
                new ChatMessage("system", "Rule two."),
                new ChatMessage("user", "/status") { Images = new[] { "imgA" } }
            };
            string claudePrompt = Prompt(single, false, out system, out pictures);
            string codexPrompt = Prompt(single, true, out system, out pictures);
            Assert(system == "Rule one.\n\nRule two." && pictures.Count == 1 && pictures[0] == "imgA", "Prompt system or images failed.");
            Assert(claudePrompt == "Them: /status", "Slash single user prompt was not prefixed.");
            Assert(codexPrompt.Contains("<instructions>\nRule one.\n\nRule two.") && codexPrompt.EndsWith("</instructions>\n\nThem: /status", StringComparison.Ordinal), "Codex prompt wrapping failed.");

            List<ChatMessage> multi = new List<ChatMessage>
            {
                new ChatMessage("system", "Sys"),
                new ChatMessage("user", "hi"),
                new ChatMessage("assistant", "hey"),
                new ChatMessage("user", "how are you?")
            };
            string multiPrompt = Prompt(multi, false, out system, out pictures);
            Assert(multiPrompt == "The chat so far, oldest first. Write only Capri's next message.\n\nThem: hi\nCapri: hey\nThem: how are you?", "Multi-turn transcript failed.");

            List<KeyValuePair<string, string>> crossPictures = new List<KeyValuePair<string, string>>();
            string parts = "[{\"type\":\"text\",\"text\":\"first line\"},{\"type\":\"image_url\",\"image_url\":{\"url\":\"data:image/png;base64,AQI=\"}}]";
            List<ChatMessage> partMessages = new List<ChatMessage>
            {
                new ChatMessage("system", "Rules"),
                new ChatMessage("user", "@capri-image@") { Images = new[] { "EXTRA" }, ImageMime = "image/jpeg" }
            };
            string partPrompt = Prompt(partMessages, parts, out system, crossPictures);
            Assert(system == "Rules" && partPrompt == "first line" && crossPictures.Count == 2
                && crossPictures[0].Key == "image/jpeg" && crossPictures[0].Value == "EXTRA"
                && crossPictures[1].Key == "image/png" && crossPictures[1].Value == "AQI=", "Prompt with parts failed.");
            AssertRejects(delegate { List<KeyValuePair<string, string>> sink = new List<KeyValuePair<string, string>>(); Prompt(new List<ChatMessage> { new ChatMessage("user", "@capri-image@") }, null, out system, sink); }, "Missing image parts accepted.");
            AssertRejects(delegate { ReadParts("[{\"type\":\"image_url\",\"image_url\":{\"url\":\"https://example.com/a.png\"}}]"); }, "Remote image URL accepted.");

            string streamed = Streamed("hello", new List<string> { "AQI=" }, "image/png");
            Assert(streamed.EndsWith("\n", StringComparison.Ordinal) && streamed.Contains("\"media_type\":\"image/png\"") && streamed.Contains("\"data\":\"AQI=\"") && streamed.Contains("\"text\":\"hello\""), "Streamed payload failed.");

            string catalog = "[{\"type\":\"function\",\"function\":{\"name\":\"open_app\",\"parameters\":{\"type\":\"object\",\"properties\":{\"name\":{\"type\":\"string\"},\"action\":{\"type\":\"string\",\"enum\":[\"replace\",\"add\"]},\"page\":{\"type\":\"integer\",\"minimum\":1,\"maximum\":10},\"scroll_amount\":{\"type\":\"number\",\"minimum\":0.5},\"now\":{\"type\":\"boolean\"},\"coordinate\":{\"type\":\"array\",\"items\":{\"type\":\"number\"}}},\"required\":[\"name\"]}}}]";
            List<KeyValuePair<string, ToolArguments>> calls = new List<KeyValuePair<string, ToolArguments>>();
            string replyText = Proposals("{\"text\":\"On it.\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{\"name\":\"Editor\",\"action\":\"add\",\"page\":2,\"scroll_amount\":1.5,\"now\":true,\"coordinate\":[10,20]}}]}", catalog, calls);
            Assert(replyText == "On it." && calls.Count == 1 && calls[0].Key == "open_app" && calls[0].Value.Name == "Editor" && calls[0].Value.Action == "add" && calls[0].Value.Page == 2 && calls[0].Value.Amount == 1.5 && calls[0].Value.Now == true && calls[0].Value.Coordinate != null && calls[0].Value.Coordinate.Length == 2, "Proposals valid call failed.");

            foreach (string bad in new[]
            {
                "not json",
                "{\"text\":\"only\"}",
                "{\"text\":\"a\",\"calls\":[{}, {}, {}, {}, {}]}",
                "{\"text\":\"a\",\"calls\":[{\"name\":\"open_app\"}]}",
                "{\"text\":\"a\",\"calls\":[{\"name\":\"missing\",\"arguments\":{\"name\":\"x\"}}]}",
                "{\"text\":\"a\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{}}]}",
                "{\"text\":\"a\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{\"name\":\"x\",\"unknown\":1}}]}",
                "{\"text\":\"a\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{\"name\":\"x\",\"name\":\"y\"}}]}",
                "{\"text\":\"a\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{\"name\":\"x\",\"action\":\"bad\"}}]}",
                "{\"text\":\"a\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{\"name\":\"x\",\"page\":1.5}}]}",
                "{\"text\":\"a\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{\"name\":\"x\",\"page\":11}}]}",
                "{\"text\":\"a\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{\"name\":\"x\",\"scroll_amount\":1e400}}]}",
                "{\"text\":\"a\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{\"name\":\"" + new string('z', 16001) + "\"}}]}"
            })
            {
                int before = calls.Count;
                AssertRejects(delegate { Proposals(bad, catalog, calls); }, "Proposals accepted invalid input: " + bad);
                Assert(calls.Count == before, "Proposals mutated calls on failure.");
            }
            int beforeBatch = calls.Count;
            AssertRejects(delegate { Proposals("{\"text\":\"a\",\"calls\":[{\"name\":\"open_app\",\"arguments\":{\"name\":\"x\"}},{\"name\":\"open_app\",\"arguments\":{}}]}", catalog, calls); }, "Proposals accepted batch with invalid second call.");
            Assert(calls.Count == beforeBatch, "Proposals partially admitted calls from failing batch.");
            if (checks != null)
                checks.Add("PASS PlanBrainShared constants, CollapseSpace, Short, UnknownOption, Unfenced, ProblemKind, ProblemSummary, Prompt, Transcript, ReadParts, Streamed and Proposals");
        }
    }
}
