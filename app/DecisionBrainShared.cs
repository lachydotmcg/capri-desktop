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
        internal const string ModeLuna = "luna";
        internal const string ModeLocal = "local";
        internal const string ModeNvidia = "nvidia";
        internal static readonly string[] Modes = { ModeOff, ModeAuto, ModeLuna, ModeLocal, ModeNvidia };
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
        private static readonly Regex DirectLeadFillers = new Regex(@"^(?:(?:hey|yo|ok|okay|alright|uh|um|please|pls|quick|quickly|now|just|go|capri)[,\s!.?]+)+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        private static readonly Regex DirectChainReject = new Regex(@"\b(and|then|after|before|into|for|type|write|search|scroll|drag|hold)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        private static readonly Regex DirectTargetPattern = new Regex(@"^(?:click|tap|hit|press|toggle|turn\s+(?:on|off)|switch(?:\s+(?:on|off))?|enable|disable|open|select|pick|choose|check|uncheck)\s+(?:on\s+)?(?:the\s+)?(.{2,64}?)(?:\s+(?:button|tab|link|toggle|switch|checkbox|menu|icon|option|please|now))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        private static readonly Regex SingleStepChainReject = new Regex(@"\b(?:and\s+(?!press\s+enter\b|send\b|submit\b|hit\s+enter\b)|then|after\s+that|next\s+|also\s+)\b|,\s*(?:click|tap|hit|press|toggle|turn|switch|enable|disable|open|select|pick|choose|check|uncheck|type|write|enter|search|scroll|drag)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        private static readonly Regex SingleStepClickStart = new Regex(@"^(?:(?:please|just|now|go)\s+)*(?:click|tap|hit|toggle|turn\s+(?:on|off)|switch|enable|disable|select|pick|choose|check|uncheck)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        private static readonly Regex SingleStepClickReject = new Regex(@"\b(type|write|search|look up|fill|login|log in|sign in)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        private static readonly Regex SingleStepScroll = new Regex(@"^(?:(?:please|just|now)\s+)*(?:scroll|page)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        private static readonly Regex SingleStepPress = new Regex(@"^(?:(?:please|just|now)\s+)*(?:press|hit)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        private static readonly Regex SingleStepType = new Regex(@"^(?:(?:please|just|now)\s+)*(?:type|write|enter|search|look up)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        private static readonly Regex NonWordNorm = new Regex(@"[^a-z0-9]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        internal static string NormalizeMode(string value, string envFallback = null)
        {
            string mode = (value ?? "").Trim().ToLowerInvariant();
            if (mode == ModeAuto || mode == ModeLuna || mode == ModeLocal || mode == ModeNvidia || mode == ModeOff) return mode;
            string env = (envFallback ?? "").Trim().ToLowerInvariant();
            if (env == ModeAuto || env == ModeLuna || env == ModeLocal || env == ModeNvidia || env == ModeOff) return env;
            return ModeOff;
        }

        internal static string ModeLabel(string mode, string envFallback = null)
        {
            string m = NormalizeMode(mode, envFallback);
            if (m == ModeAuto) return "Auto";
            if (m == ModeLuna) return "Free GPT-6 Luna";
            if (m == ModeLocal) return "Local (Nemotron 8B)";
            if (m == ModeNvidia) return "NVIDIA API (Free)";
            return "Off";
        }

        internal static string LunaDecisionsUrl(string lunaBase)
        {
            if (string.IsNullOrWhiteSpace(lunaBase)) return null;
            return lunaBase.Trim().TrimEnd('/') + "/v1/decisions";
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

        internal static string BuildOpenAiDecisionsRequestJson(string modelId, string state, List<DecisionQuestion> questions)
        {
            StringBuilder sb = new StringBuilder(1024);
            sb.Append('{');
            sb.Append("\"model\":").Append(PluginJson.Quote(string.IsNullOrEmpty(modelId) ? "gpt-6-luna" : modelId));
            sb.Append(",\"input\":").Append(PluginJson.Quote(state ?? ""));
            sb.Append(",\"questions\":[");
            if (questions != null)
            {
                int written = 0;
                for (int i = 0; i < questions.Count; i++)
                {
                    DecisionQuestion q = questions[i];
                    if (q == null) continue;
                    if (written > 0) sb.Append(',');
                    written++;
                    string apiType = q.Type == "noul" ? "predicate" : (q.Type ?? "choice");
                    sb.Append("{\"type\":").Append(PluginJson.Quote(apiType));
                    sb.Append(",\"name\":").Append(PluginJson.Quote(q.Name ?? ""));
                    sb.Append(",\"instructions\":").Append(PluginJson.Quote(q.Instructions ?? ""));
                    if (apiType == "choice" && q.ChoiceCriteria != null)
                    {
                        sb.Append(",\"choices\":[");
                        for (int j = 0; j < q.ChoiceCriteria.Count; j++)
                        {
                            if (j > 0) sb.Append(',');
                            sb.Append("{\"value\":").Append(PluginJson.Quote(q.ChoiceCriteria[j].Key ?? ""));
                            sb.Append(",\"description\":").Append(PluginJson.Quote(q.ChoiceCriteria[j].Value ?? "")).Append('}');
                        }
                        sb.Append(']');
                    }
                    else if (apiType == "score" && q.ScoreCriteria != null)
                    {
                        sb.Append(",\"levels\":[");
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
            sb.Append("]}");
            return sb.ToString();
        }

        private static DecisionAnswer ParseAnswer(Dictionary<string, object> item)
        {
            DecisionAnswer ans = new DecisionAnswer();
            object val;
            string ansType = item.TryGetValue("type", out val) && val is string ? (string)val : null;
            if (item.TryGetValue("choice", out val) && val is string) ans.Choice = (string)val;
            if (item.TryGetValue("confidence", out val)) ans.Confidence = AsDouble(val, -1);
            if (item.TryGetValue("noul", out val)) ans.Noul = AsDouble(val, -1);
            else if ((ansType == "predicate" || ans.Choice == null) && item.TryGetValue("probability", out val)) ans.Noul = AsDouble(val, -1);
            if (item.TryGetValue("score", out val)) ans.Score = AsDouble(val, double.NaN);
            object probsObj = null;
            if (!item.TryGetValue("probabilities", out probsObj)
                && !item.TryGetValue("probs", out probsObj)
                && !item.TryGetValue("choice_probabilities", out probsObj))
                item.TryGetValue("distribution", out probsObj);
            Dictionary<string, object> probsMap = probsObj as Dictionary<string, object>;
            if (probsMap != null)
            {
                foreach (KeyValuePair<string, object> p in probsMap)
                {
                    double d = AsDouble(p.Value, -1);
                    if (d >= 0) ans.Probabilities[p.Key] = d;
                }
            }
            else
            {
                List<object> probsList = probsObj as List<object>;
                if (probsList != null)
                {
                    for (int i = 0; i < probsList.Count; i++)
                    {
                        Dictionary<string, object> entry = probsList[i] as Dictionary<string, object>;
                        if (entry == null) continue;
                        object kObj;
                        string k = null;
                        if (entry.TryGetValue("value", out kObj) && kObj is string) k = (string)kObj;
                        else if (entry.TryGetValue("level", out kObj) && kObj is string) k = (string)kObj;
                        else if (entry.TryGetValue("name", out kObj) && kObj is string) k = (string)kObj;
                        if (k == null) continue;
                        object pObj;
                        if (entry.TryGetValue("probability", out pObj))
                        {
                            double d = AsDouble(pObj, -1);
                            if (d >= 0) ans.Probabilities[k] = d;
                        }
                    }
                }
            }
            if (ans.Choice != null)
            {
                double p;
                if (ans.Probabilities.TryGetValue(ans.Choice, out p)) ans.ChoiceConfidence = p;
                else if (ans.Confidence >= 0) ans.ChoiceConfidence = ans.Confidence;
                else if (item.TryGetValue("probability", out val)) ans.ChoiceConfidence = AsDouble(val, 0);
            }
            return ans;
        }

        internal static DecisionResponse ParseResponseJson(string json)
        {
            object rootObj;
            if (string.IsNullOrWhiteSpace(json) || !PluginJson.TryParse(json, out rootObj)) return null;
            Dictionary<string, object> root = rootObj as Dictionary<string, object>;
            if (root == null) return null;
            object answersObj;
            if (!root.TryGetValue("answers", out answersObj))
            {
                object wrap;
                if (root.TryGetValue("result", out wrap) || root.TryGetValue("data", out wrap))
                {
                    Dictionary<string, object> inner = wrap as Dictionary<string, object>;
                    if (inner != null) inner.TryGetValue("answers", out answersObj);
                }
            }
            Dictionary<string, object> answersMap = answersObj as Dictionary<string, object>;
            List<object> answersList = answersObj as List<object>;
            if (answersMap == null && answersList == null) return null;
            DecisionResponse res = new DecisionResponse();
            if (answersMap != null)
            {
                foreach (KeyValuePair<string, object> pair in answersMap)
                {
                    Dictionary<string, object> item = pair.Value as Dictionary<string, object>;
                    if (item == null) continue;
                    res.Answers[pair.Key] = ParseAnswer(item);
                }
            }
            else
            {
                for (int i = 0; i < answersList.Count; i++)
                {
                    Dictionary<string, object> item = answersList[i] as Dictionary<string, object>;
                    if (item == null) continue;
                    object nameObj;
                    if (!item.TryGetValue("name", out nameObj) || !(nameObj is string) || string.IsNullOrEmpty((string)nameObj)) continue;
                    res.Answers[(string)nameObj] = ParseAnswer(item);
                }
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

        internal static bool MarginAccepts(DecisionAnswer ans, double actionThreshold, double minProb = 0.60, double marginMin = 0.25, double maxEscalate = 0.15)
        {
            if (ans == null || string.IsNullOrEmpty(ans.Choice) || ans.Choice == "escalate") return false;
            double conf = ans.EffectiveConfidence;
            if (conf >= actionThreshold) return true;
            double escalateProb = 0;
            ans.Probabilities.TryGetValue("escalate", out escalateProb);
            double topProb = 0;
            ans.Probabilities.TryGetValue(ans.Choice, out topProb);
            if (topProb <= 0) topProb = conf;
            double secondProb = 0;
            foreach (KeyValuePair<string, double> pair in ans.Probabilities)
            {
                if (string.Equals(pair.Key, ans.Choice, StringComparison.Ordinal)) continue;
                if (pair.Value > secondProb) secondProb = pair.Value;
            }
            return conf >= minProb && escalateProb < maxEscalate && (topProb - secondProb) >= marginMin;
        }

        private static string NormalizeLabel(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            try { return NonWordNorm.Replace(text.Trim().ToLowerInvariant(), " ").Trim(); }
            catch (RegexMatchTimeoutException) { return ""; }
        }

        internal static DecisionTarget TryDirectTargetMatch(IList<DecisionTarget> targets, string task)
        {
            if (targets == null || targets.Count == 0 || string.IsNullOrWhiteSpace(task)) return null;
            if (task.IndexOf('"') >= 0 || task.IndexOf('\'') >= 0 || task.IndexOf('\u201c') >= 0) return null;
            try
            {
                string clean = DirectLeadFillers.Replace(task.Trim(), "").TrimEnd('.', '!', '?', ',').Trim();
                if (clean.Length == 0 || DirectChainReject.IsMatch(clean)) return null;
                Match m = DirectTargetPattern.Match(clean);
                if (!m.Success) return null;
                string desired = NormalizeLabel(m.Groups[1].Value);
                if (desired.Length < 2) return null;
                if (desired == "here" || desired == "there" || desired == "this" || desired == "that" || desired == "it" || desired == "this one" || desired == "that one")
                    return null;
                string[] desiredTokens = desired.Split(' ');
                HashSet<string> desiredSet = new HashSet<string>(desiredTokens, StringComparer.Ordinal);
                bool allowClose = AllowClosePattern.IsMatch(clean);

                DecisionTarget best = null;
                int bestScore = 0;
                int secondScore = 0;
                for (int i = 0; i < targets.Count; i++)
                {
                    DecisionTarget t = targets[i];
                    if (t == null || (t.WindowButton && !allowClose)) continue;
                    string label = NormalizeLabel(t.Name);
                    if (label.Length == 0) continue;
                    int score = 0;
                    if (label == desired) score = 100;
                    else
                    {
                        string[] labelTokens = label.Split(' ');
                        HashSet<string> labelSet = new HashSet<string>(labelTokens, StringComparer.Ordinal);
                        if (labelSet.Count == desiredSet.Count && labelSet.SetEquals(desiredSet)) score = 90;
                        else if (desired.Length >= 4 && label.StartsWith(desired + " ", StringComparison.Ordinal)) score = 70;
                        else if (desiredSet.Count >= 2 && desiredSet.IsSubsetOf(labelSet)) score = 70;
                    }
                    if (score > bestScore)
                    {
                        secondScore = bestScore;
                        bestScore = score;
                        best = t;
                    }
                    else if (score > secondScore)
                    {
                        secondScore = score;
                    }
                }
                if (best != null && (bestScore >= 90 && secondScore < bestScore || bestScore >= 70 && secondScore < 70))
                    return best;
                return null;
            }
            catch (RegexMatchTimeoutException) { return null; }
        }

        internal static bool LooksSingleStep(string task, string tool)
        {
            if (string.IsNullOrWhiteSpace(task) || string.IsNullOrWhiteSpace(tool)) return false;
            try
            {
                string clean = DirectLeadFillers.Replace(task.Trim(), "").TrimEnd('.', '!', '?', ',').Trim();
                if (clean.Length == 0 || SingleStepChainReject.IsMatch(clean)) return false;
                if (tool == "click") return SingleStepClickStart.IsMatch(clean) && !SingleStepClickReject.IsMatch(clean);
                if (tool == "scroll") return SingleStepScroll.IsMatch(clean);
                if (tool == "press") return SingleStepPress.IsMatch(clean);
                if (tool == "type") return SingleStepType.IsMatch(clean) && ExtractLiteralText(clean) != null;
                return false;
            }
            catch (RegexMatchTimeoutException) { return false; }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        internal static void Checks(List<string> checks)
        {
            Assert(NormalizeMode(" NVIDIA ", "local") == ModeNvidia && NormalizeMode(" LUNA ", "local") == ModeLuna && NormalizeMode("bad", "local") == ModeLocal && NormalizeMode(null, "bad") == ModeOff, "DecisionBrainShared.NormalizeMode failed.");
            Assert(ModeLabel(ModeLuna) == "Free GPT-6 Luna" && LunaDecisionsUrl("https://capri-reactions.lachydotmcg.workers.dev/luna/") == "https://capri-reactions.lachydotmcg.workers.dev/luna/v1/decisions", "DecisionBrainShared Luna helpers failed.");
            Assert(ModeLabel(ModeNvidia) == "NVIDIA API (Free)" && IsNvidiaKey("nvapi-test") && !IsNvidiaKey("sk-test") && NvidiaSystemOneUrl("https://integrate.api.nvidia.com/") == "https://integrate.api.nvidia.com/v1/systemone", "DecisionBrainShared NVIDIA helpers failed.");
            string req = BuildNvidiaRequestJson("Line \"1\"\n\\end", new List<DecisionQuestion> { DecisionQuestion.Choice("move", "Pick", new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("click:t1", "Click") }) });
            object parsedReq;
            Assert(PluginJson.TryParse(req, out parsedReq) && PluginJson.Str(PluginJson.Map(parsedReq), "model") == NvidiaModelId, "DecisionBrainShared.BuildNvidiaRequestJson failed.");
            string oaiReq = BuildOpenAiDecisionsRequestJson("gpt-6-luna", "State text", new List<DecisionQuestion>
            {
                DecisionQuestion.Choice("move", "Pick", new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("click:t2", "Click 2") }),
                DecisionQuestion.Noul("safe", "Safe?"),
                DecisionQuestion.Score("risk", "Risk?", new[] { "Low", "High" })
            });
            object parsedOai;
            Assert(PluginJson.TryParse(oaiReq, out parsedOai) && PluginJson.Str(PluginJson.Map(parsedOai), "model") == "gpt-6-luna" && PluginJson.Str(PluginJson.Map(parsedOai), "input") == "State text" && (PluginJson.Map(parsedOai)["questions"] as List<object>).Count == 3, "DecisionBrainShared.BuildOpenAiDecisionsRequestJson failed.");
            DecisionResponse res = ParseResponseJson("{\"answers\":{\"move\":{\"choice\":\"click:t1\",\"probabilities\":{\"click:t1\":0.95},\"confidence\":0.91}}}");
            Assert(res != null && res.Answers["move"].Choice == "click:t1" && Math.Abs(res.Answers["move"].EffectiveConfidence - 0.91) < 0.001, "DecisionBrainShared.ParseResponseJson failed.");
            DecisionResponse oaiRes = ParseResponseJson("{\"model\":\"gpt-6-luna\",\"answers\":[{\"type\":\"choice\",\"name\":\"move\",\"choice\":\"click:t2\",\"probabilities\":[{\"value\":\"click:t2\",\"probability\":0.96},{\"value\":\"escalate\",\"probability\":0.04}],\"confidence\":0.92},{\"type\":\"predicate\",\"name\":\"safe\",\"probability\":0.99},{\"type\":\"score\",\"name\":\"risk\",\"score\":0.2,\"probabilities\":[{\"level\":\"Low\",\"probability\":0.8},{\"level\":\"High\",\"probability\":0.2}]}]}");
            Assert(oaiRes != null && oaiRes.Answers["move"].Choice == "click:t2" && Math.Abs(oaiRes.Answers["move"].ChoiceConfidence - 0.96) < 0.001 && Math.Abs(oaiRes.Answers["move"].EffectiveConfidence - 0.92) < 0.001 && Math.Abs(oaiRes.Answers["safe"].Noul - 0.99) < 0.001 && Math.Abs(oaiRes.Answers["risk"].Score - 0.2) < 0.001 && Math.Abs(oaiRes.Answers["risk"].Probabilities["Low"] - 0.8) < 0.001, "DecisionBrainShared.ParseResponseJson OpenAI array format failed.");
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

            DecisionAnswer marginPass = new DecisionAnswer { Choice = "click:t2", ChoiceConfidence = 0.64, Confidence = 0.62 };
            marginPass.Probabilities["click:t2"] = 0.64;
            marginPass.Probabilities["click:t3"] = 0.28;
            marginPass.Probabilities["escalate"] = 0.08;
            Assert(MarginAccepts(marginPass, 0.68), "MarginAccepts rejected clear 0.64 vs 0.28 winner.");
            DecisionAnswer marginFail = new DecisionAnswer { Choice = "click:t4", ChoiceConfidence = 0.63, Confidence = 0.59 };
            marginFail.Probabilities["click:t4"] = 0.63;
            marginFail.Probabilities["escalate"] = 0.30;
            Assert(!MarginAccepts(marginFail, 0.68), "MarginAccepts accepted high-escalate answer.");

            List<DecisionTarget> directList = new List<DecisionTarget>
            {
                new DecisionTarget { Number = 1, Role = "button", Name = "Close", WindowButton = true },
                new DecisionTarget { Number = 2, Role = "button", Name = "Open Settings" },
                new DecisionTarget { Number = 3, Role = "checkbox", Name = "Dark mode" },
                new DecisionTarget { Number = 4, Role = "button", Name = "Save" },
                new DecisionTarget { Number = 5, Role = "button", Name = "Save" }
            };
            DecisionTarget matchedSettings = TryDirectTargetMatch(directList, "click Open Settings");
            Assert(matchedSettings != null && matchedSettings.Number == 2, "TryDirectTargetMatch missed exact Open Settings.");
            DecisionTarget matchedDark = TryDirectTargetMatch(directList, "toggle dark mode");
            Assert(matchedDark != null && matchedDark.Number == 3, "TryDirectTargetMatch missed Dark mode toggle.");
            Assert(TryDirectTargetMatch(directList, "click Save") == null, "TryDirectTargetMatch accepted ambiguous duplicate Save.");
            Assert(TryDirectTargetMatch(directList, "click Open Settings then click Help") == null, "TryDirectTargetMatch matched chained command.");
            Assert(TryDirectTargetMatch(directList, "click here") == null, "TryDirectTargetMatch matched cursor deictic.");
            Assert(LooksSingleStep("click Open Settings", "click") && LooksSingleStep("scroll down", "scroll") && !LooksSingleStep("type \"hi\" into Search then click Open Settings", "type"), "LooksSingleStep misclassified command.");

            if (checks != null)
                checks.Add("PASS DecisionBrainShared modes, NVIDIA helpers, request/response JSON, literal extraction, target shortlisting, margin gating, and direct matching");
        }
    }
}
