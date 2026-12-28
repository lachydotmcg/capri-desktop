using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    internal sealed class DecisionAnswer
    {
        internal string Choice;
        internal double ChoiceConfidence;
        internal double Confidence = -1;
        internal double Noul = -1;
        internal double Score = double.NaN;
        internal readonly Dictionary<string, double> Probabilities = new Dictionary<string, double>(StringComparer.Ordinal);

        internal double EffectiveConfidence
        {
            get { return Confidence >= 0 && ChoiceConfidence > 0 ? Math.Min(ChoiceConfidence, Confidence) : ChoiceConfidence > 0 ? ChoiceConfidence : Math.Max(0, Confidence); }
        }
    }

    internal sealed class DecisionResponse
    {
        internal readonly Dictionary<string, DecisionAnswer> Answers = new Dictionary<string, DecisionAnswer>(StringComparer.Ordinal);
        internal double LatencyMs;
        internal string Backend;
        internal string Raw;
    }

    internal sealed class DecisionQuestion
    {
        internal string Name;
        internal string Type;
        internal string Instructions;
        internal List<KeyValuePair<string, string>> ChoiceCriteria;
        internal string[] ScoreCriteria;

        internal static DecisionQuestion Choice(string name, string instructions, List<KeyValuePair<string, string>> criteria)
        {
            return new DecisionQuestion { Name = name, Type = "choice", Instructions = instructions, ChoiceCriteria = criteria };
        }

        internal static DecisionQuestion Noul(string name, string instructions)
        {
            return new DecisionQuestion { Name = name, Type = "noul", Instructions = instructions };
        }

        internal static DecisionQuestion Score(string name, string instructions, string[] criteria)
        {
            return new DecisionQuestion { Name = name, Type = "score", Instructions = instructions, ScoreCriteria = criteria };
        }
    }

    internal sealed class DecisionTarget
    {
        internal int Number;
        internal string Role;
        internal string Name;
        internal string Value;
        internal bool Line;
        internal bool Page;
        internal bool Focused;
        internal bool UnderCursor;
        internal bool WindowButton;
    }

    internal static class DecisionBrainShared
    {
        internal const string ModeOff = "off";
        internal const string ModeAuto = "auto";
        internal const string ModeLocal = "local";
        internal const string ModeNvidia = "nvidia";
        internal static readonly string[] Modes = { ModeOff, ModeAuto, ModeLocal, ModeNvidia };
        internal const int MaxTargets = 16;
        internal const int TimeoutMs = 8000;
        internal const string NvidiaModelId = "nvidia/nemotron-3.5-decision-8b";
        internal const int DefaultContext = 4096;

        private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
        private static readonly Regex DoubleQuotedPattern = new Regex("[\"\\u201c]([^\"\\u201d]{1,200})[\"\\u201d]", RegexOptions.None, RegexTimeout);
        private static readonly Regex SingleQuotedPattern = new Regex(@"(?:^|\s)'([^']{1,200})'(?:\s|$|[.,!?])", RegexOptions.None, RegexTimeout);
        private static readonly Regex SearchForPattern = new Regex(@"\b(?:search|look up)\b(?:\s+(?:for|(?:(?:on|in)\s+)?(?:(?!for\b)\S+\s+){1,2}for))?\s+(.{1,120}?)(?:\s+(?:in|on)\s+[A-Z]\w+.*)?$", RegexOptions.IgnoreCase, RegexTimeout);
        private static readonly Regex TypeIntoPattern = new Regex(@"\b(?:type|enter|write)\s+(.{1,120}?)\s+(?:into|in)\s+", RegexOptions.IgnoreCase, RegexTimeout);
        private static readonly Regex AllowClosePattern = new Regex(@"\b(close|minimize|minimise|maximize|maximise|quit|exit)\b", RegexOptions.IgnoreCase, RegexTimeout);
        private static readonly Regex TokenPattern = new Regex(@"[A-Za-z0-9]{2,}", RegexOptions.None, RegexTimeout);

        internal static string NormalizeMode(string value, string envFallback = null)
        {
            string mode = (value ?? "").Trim().ToLowerInvariant();
            if (mode == ModeAuto || mode == ModeLocal || mode == ModeNvidia || mode == ModeOff) return mode;
            string env = (envFallback ?? "").Trim().ToLowerInvariant();
            if (env == ModeAuto || env == ModeLocal || env == ModeNvidia || env == ModeOff) return env;
            return ModeOff;
        }

        internal static string ModeLabel(string mode, string envFallback = null)
        {
            string m = NormalizeMode(mode, envFallback);
            if (m == ModeAuto) return "Auto";
            if (m == ModeLocal) return "Local (Nemotron 8B)";
            if (m == ModeNvidia) return "NVIDIA API (Free)";
            return "Off";
        }

        internal static bool IsNvidiaKey(string key)
        {
            return !string.IsNullOrEmpty(key) && key.StartsWith("nvapi-", StringComparison.Ordinal);
        }

        internal static string NvidiaSystemOneUrl(string baseUrl)
        {
            if (string.IsNullOrWhiteSpace(baseUrl)) return null;
            return baseUrl.Trim().TrimEnd('/') + "/v1/systemone";
        }

        internal static string BuildNvidiaRequestJson(string state, List<DecisionQuestion> questions)
        {
            return BuildRequestJson(NvidiaModelId, state, questions);
        }

        internal static string BuildRequestJson(string modelId, string state, List<DecisionQuestion> questions)
        {
            StringBuilder sb = new StringBuilder(1024);
            sb.Append('{');
            bool first = true;
            if (!string.IsNullOrEmpty(modelId))
            {
                sb.Append("\"model\":").Append(PluginJson.Quote(modelId));
                first = false;
            }
            if (!first) sb.Append(',');
            sb.Append("\"state\":").Append(PluginJson.Quote(state ?? ""));
            sb.Append(",\"questions\":{");
            if (questions != null)
            {
                int written = 0;
                for (int i = 0; i < questions.Count; i++)
                {
                    DecisionQuestion q = questions[i];
                    if (q == null) continue;
                    if (written > 0) sb.Append(',');
                    written++;
                    sb.Append(PluginJson.Quote(q.Name)).Append(":{\"type\":").Append(PluginJson.Quote(q.Type));
                    sb.Append(",\"instructions\":").Append(PluginJson.Quote(q.Instructions ?? ""));
                    if (q.Type == "choice" && q.ChoiceCriteria != null)
                    {
                        sb.Append(",\"criteria\":{");
                        for (int j = 0; j < q.ChoiceCriteria.Count; j++)
                        {
                            if (j > 0) sb.Append(',');
                            sb.Append(PluginJson.Quote(q.ChoiceCriteria[j].Key)).Append(':').Append(PluginJson.Quote(q.ChoiceCriteria[j].Value ?? ""));
                        }
                        sb.Append('}');
                    }
                    else if (q.Type == "score" && q.ScoreCriteria != null)
                    {
                        sb.Append(",\"criteria\":[");
                        for (int j = 0; j < q.ScoreCriteria.Length; j++)
                        {
                            if (j > 0) sb.Append(',');
                            sb.Append(PluginJson.Quote(q.ScoreCriteria[j] ?? ""));
                        }
                        sb.Append(']');
                    }
                    sb.Append('}');
                }
            }
            sb.Append("}}");
            return sb.ToString();
        }

        internal static DecisionResponse ParseResponseJson(string json)
        {
            object rootObj;
            if (string.IsNullOrWhiteSpace(json) || !PluginJson.TryParse(json, out rootObj)) return null;
            Dictionary<string, object> root = rootObj as Dictionary<string, object>;
            if (root == null) return null;
            object answersObj;
            Dictionary<string, object> answers = root.TryGetValue("answers", out answersObj) ? answersObj as Dictionary<string, object> : null;
            if (answers == null)
            {
                object wrap;
                if (root.TryGetValue("result", out wrap) || root.TryGetValue("data", out wrap))
                {
                    Dictionary<string, object> inner = wrap as Dictionary<string, object>;
                    if (inner != null && inner.TryGetValue("answers", out answersObj)) answers = answersObj as Dictionary<string, object>;
                }
            }
            if (answers == null) return null;
            DecisionResponse res = new DecisionResponse();
            foreach (KeyValuePair<string, object> pair in answers)
            {
                Dictionary<string, object> item = pair.Value as Dictionary<string, object>;
                if (item == null) continue;
                DecisionAnswer ans = new DecisionAnswer();
                object val;
                if (item.TryGetValue("choice", out val) && val is string) ans.Choice = (string)val;
                if (item.TryGetValue("confidence", out val)) ans.Confidence = AsDouble(val, -1);
                if (item.TryGetValue("noul", out val)) ans.Noul = AsDouble(val, -1);
                if (item.TryGetValue("score", out val)) ans.Score = AsDouble(val, double.NaN);
                Dictionary<string, object> probs = null;
                if (item.TryGetValue("probabilities", out val)) probs = val as Dictionary<string, object>;
                else if (item.TryGetValue("probs", out val)) probs = val as Dictionary<string, object>;
                else if (item.TryGetValue("choice_probabilities", out val)) probs = val as Dictionary<string, object>;
                else if (item.TryGetValue("distribution", out val)) probs = val as Dictionary<string, object>;
                if (probs != null)
                {
                    foreach (KeyValuePair<string, object> p in probs)
                    {
                        double d = AsDouble(p.Value, -1);
                        if (d >= 0) ans.Probabilities[p.Key] = d;
                    }
                }
                if (ans.Choice != null)
                {
                    double p;
                    if (ans.Probabilities.TryGetValue(ans.Choice, out p)) ans.ChoiceConfidence = p;
                    else if (ans.Confidence >= 0) ans.ChoiceConfidence = ans.Confidence;
                    else if (item.TryGetValue("probability", out val)) ans.ChoiceConfidence = AsDouble(val, 0);
                }
                res.Answers[pair.Key] = ans;
            }
            return res;
        }

        private static double AsDouble(object value, double fallback)
        {
            if (value is double)
            {
                double d = (double)value;
                return double.IsNaN(d) || double.IsInfinity(d) ? fallback : d;
            }
            if (value is long) return (long)value;
            if (value is int) return (int)value;
            if (value is float)
            {
                float f = (float)value;
                return float.IsNaN(f) || float.IsInfinity(f) ? fallback : f;
            }
            if (value is bool) return (bool)value ? 1.0 : 0.0;
            double parsed;
            if (value is string && double.TryParse((string)value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)
                && !double.IsNaN(parsed) && !double.IsInfinity(parsed))
                return parsed;
            return fallback;
        }

        internal static string ExtractLiteralText(string task, Func<string, bool> rejected = null)
        {
            if (string.IsNullOrWhiteSpace(task)) return null;
            try
            {
                Match quoted = DoubleQuotedPattern.Match(task);
                if (quoted.Success)
                {
                    string inner = quoted.Groups[1].Value.Trim();
                    if (inner.Length > 0 && (rejected == null || !rejected(inner))) return inner;
                }
                Match single = SingleQuotedPattern.Match(task);
                if (single.Success)
                {
                    string inner = single.Groups[1].Value.Trim();
                    if (inner.Length > 0 && (rejected == null || !rejected(inner))) return inner;
                }
                Match searchFor = SearchForPattern.Match(task);
                string searchText = null;
                if (searchFor.Success)
                {
                    string q = searchFor.Groups[1].Value.Trim().TrimEnd('.', '!', '?');
                    if (q.Length > 0 && !q.StartsWith("for ", StringComparison.OrdinalIgnoreCase) && (rejected == null || !rejected(q))) searchText = q;
                }
                Match typeInto = TypeIntoPattern.Match(task);
                string typeText = null;
                if (typeInto.Success)
                {
                    string t = typeInto.Groups[1].Value.Trim().Trim('"', '\'');
                    if (t.Length > 0 && (rejected == null || !rejected(t))) typeText = t;
                }
                if (typeText != null && (searchText == null || typeInto.Index <= searchFor.Index)) return typeText;
                if (searchText != null) return searchText;
            }
            catch (RegexMatchTimeoutException)
            {
                return null;
            }
            return null;
        }

        internal static List<int> ShortlistOrder(IList<DecisionTarget> targets, string task, int limit = MaxTargets)
        {
            List<int> kept = new List<int>();
            if (targets == null || targets.Count == 0 || limit <= 0) return kept;
            string text = task ?? "";
            bool allowClose = false;
            HashSet<string> tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                allowClose = AllowClosePattern.IsMatch(text);
                foreach (Match m in TokenPattern.Matches(text)) tokens.Add(m.Value);
            }
            catch (RegexMatchTimeoutException)
            {
                allowClose = false;
                tokens.Clear();
            }
            List<KeyValuePair<int, int>> scored = new List<KeyValuePair<int, int>>();
            for (int i = 0; i < targets.Count; i++)
            {
                DecisionTarget target = targets[i];
                if (target == null) continue;
                if (!allowClose && target.WindowButton) continue;
                if (target.Page && target.Role == "document") continue;
                int score = 0;
                if (target.UnderCursor) score += 45;
                if (target.Focused) score += 20;
                if (target.Line) score += 15;
                if (target.Role == "button" || target.Role == "box" || target.Role == "link" || target.Role == "tab" || target.Role == "menuitem") score += 10;
                string hay = (target.Name ?? "") + " " + (target.Value ?? "") + " " + (target.Role ?? "");
                foreach (string tok in tokens)
                    if (hay.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0) score += 25;
                if (!string.IsNullOrEmpty(target.Name)) score += 5;
                scored.Add(new KeyValuePair<int, int>(score, i));
            }
            scored.Sort(delegate(KeyValuePair<int, int> a, KeyValuePair<int, int> b)
            {
                int cmp = b.Key.CompareTo(a.Key);
                if (cmp != 0) return cmp;
                cmp = targets[a.Value].Number.CompareTo(targets[b.Value].Number);
                return cmp != 0 ? cmp : a.Value.CompareTo(b.Value);
            });
            for (int i = 0; i < scored.Count && kept.Count < limit; i++) kept.Add(scored[i].Value);
            return kept;
        }

        internal static List<DecisionTarget> ShortlistTargets(IList<DecisionTarget> targets, string task, int limit = MaxTargets)
        {
            List<DecisionTarget> kept = new List<DecisionTarget>();
            List<int> order = ShortlistOrder(targets, task, limit);
            for (int i = 0; i < order.Count; i++) kept.Add(targets[order[i]]);
            return kept;
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        internal static void Checks(List<string> checks)
        {
            Assert(NormalizeMode(" NVIDIA ", "local") == ModeNvidia && NormalizeMode("bad", "local") == ModeLocal && NormalizeMode(null, "bad") == ModeOff, "DecisionBrainShared.NormalizeMode failed.");
            Assert(ModeLabel(ModeNvidia) == "NVIDIA API (Free)" && IsNvidiaKey("nvapi-test") && !IsNvidiaKey("sk-test") && NvidiaSystemOneUrl("https://integrate.api.nvidia.com/") == "https://integrate.api.nvidia.com/v1/systemone", "DecisionBrainShared NVIDIA helpers failed.");
            string req = BuildNvidiaRequestJson("Line \"1\"\n\\end", new List<DecisionQuestion> { DecisionQuestion.Choice("move", "Pick", new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("click:t1", "Click") }) });
            object parsedReq;
            Assert(PluginJson.TryParse(req, out parsedReq) && PluginJson.Str(PluginJson.Map(parsedReq), "model") == NvidiaModelId, "DecisionBrainShared.BuildNvidiaRequestJson failed.");
            DecisionResponse res = ParseResponseJson("{\"answers\":{\"move\":{\"choice\":\"click:t1\",\"probabilities\":{\"click:t1\":0.95},\"confidence\":0.91}}}");
            Assert(res != null && res.Answers["move"].Choice == "click:t1" && Math.Abs(res.Answers["move"].EffectiveConfidence - 0.91) < 0.001, "DecisionBrainShared.ParseResponseJson failed.");
            Assert(ParseResponseJson("{\"answers\":{}} trailing") == null && ParseResponseJson("") == null, "DecisionBrainShared.ParseResponseJson accepted malformed input.");
            Assert(ExtractLiteralText("Type \"hello\" into chat") == "hello" && ExtractLiteralText("search YouTube for lofi beats") == "lofi beats" && ExtractLiteralText("write an essay") == null, "DecisionBrainShared.ExtractLiteralText failed.");
            List<DecisionTarget> list = new List<DecisionTarget>
            {
                new DecisionTarget { Number = 1, Role = "button", Name = "Close", WindowButton = true },
                new DecisionTarget { Number = 2, Role = "box", Name = "Search notes", Line = true },
                new DecisionTarget { Number = 3, Role = "button", Name = "Help" }
            };
            List<DecisionTarget> picked = ShortlistTargets(list, "search notes", 2);
            Assert(picked.Count == 2 && picked[0].Number == 2 && picked[1].Number == 3, "DecisionBrainShared.ShortlistTargets failed.");
            if (checks != null)
                checks.Add("PASS DecisionBrainShared modes, NVIDIA helpers, request/response JSON, literal extraction and target shortlisting");
        }
    }
}
