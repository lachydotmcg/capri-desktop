using System;
using System.Collections.Generic;
using CapriDesktop;

internal static class Program
{
    private static int Main()
    {
        List<string> checks = new List<string>();
        CheckConstantsAndModes(checks);
        CheckNvidiaHelpers(checks);
        CheckBuildRequestJson(checks);
        CheckParseResponseJson(checks);
        CheckExtractLiteralText(checks);
        CheckShortlistTargets(checks);
        DecisionBrainShared.Checks(checks);
        foreach (string line in checks) Console.WriteLine(line);
        Console.WriteLine("ALL " + checks.Count + " CHECK GROUPS PASSED");
        return 0;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static bool Near(double a, double b)
    {
        return Math.Abs(a - b) <= 0.0001;
    }

    private static void CheckConstantsAndModes(List<string> checks)
    {
        Require(DecisionBrainShared.ModeOff == "off", "ModeOff mismatch.");
        Require(DecisionBrainShared.ModeAuto == "auto", "ModeAuto mismatch.");
        Require(DecisionBrainShared.ModeLocal == "local", "ModeLocal mismatch.");
        Require(DecisionBrainShared.ModeNvidia == "nvidia", "ModeNvidia mismatch.");
        Require(DecisionBrainShared.Modes.Length == 4
            && DecisionBrainShared.Modes[0] == "off"
            && DecisionBrainShared.Modes[1] == "auto"
            && DecisionBrainShared.Modes[2] == "local"
            && DecisionBrainShared.Modes[3] == "nvidia", "Modes ordering mismatch.");
        Require(DecisionBrainShared.MaxTargets == 16, "MaxTargets mismatch.");
        Require(DecisionBrainShared.TimeoutMs == 8000, "TimeoutMs mismatch.");
        Require(DecisionBrainShared.NvidiaModelId == "nvidia/nemotron-3.5-decision-8b", "NvidiaModelId mismatch.");
        Require(DecisionBrainShared.DefaultContext == 4096, "DefaultContext mismatch.");

        Require(DecisionBrainShared.NormalizeMode(" NVIDIA ", "local") == "nvidia", "Explicit mode must beat env fallback.");
        Require(DecisionBrainShared.NormalizeMode("Auto", null) == "auto", "NormalizeMode failed for mixed case.");
        Require(DecisionBrainShared.NormalizeMode("off", "nvidia") == "off", "Explicit off must beat env fallback.");
        Require(DecisionBrainShared.NormalizeMode("unknown", " LOCAL ") == "local", "Env fallback failed.");
        Require(DecisionBrainShared.NormalizeMode(null, "bogus") == "off", "Invalid env fallback must return off.");
        Require(DecisionBrainShared.NormalizeMode("", "") == "off", "Empty mode must return off.");

        Require(DecisionBrainShared.ModeLabel("auto") == "Auto", "Auto label mismatch.");
        Require(DecisionBrainShared.ModeLabel("local") == "Local (Nemotron 8B)", "Local label mismatch.");
        Require(DecisionBrainShared.ModeLabel("nvidia") == "NVIDIA API (Free)", "Nvidia label mismatch.");
        Require(DecisionBrainShared.ModeLabel("off") == "Off", "Off label mismatch.");
        Require(DecisionBrainShared.ModeLabel("bad", "nvidia") == "NVIDIA API (Free)", "ModeLabel env fallback mismatch.");
        checks.Add("PASS constants, NormalizeMode and ModeLabel");
    }

    private static void CheckNvidiaHelpers(List<string> checks)
    {
        Require(DecisionBrainShared.IsNvidiaKey("nvapi-123456"), "Valid nvapi key rejected.");
        Require(!DecisionBrainShared.IsNvidiaKey("NVAPI-123456"), "Key prefix check must be case-sensitive.");
        Require(!DecisionBrainShared.IsNvidiaKey("sk-123456"), "Non-NVIDIA key accepted.");
        Require(!DecisionBrainShared.IsNvidiaKey(""), "Empty key accepted.");
        Require(!DecisionBrainShared.IsNvidiaKey(null), "Null key accepted.");

        Require(DecisionBrainShared.NvidiaSystemOneUrl("https://integrate.api.nvidia.com") == "https://integrate.api.nvidia.com/v1/systemone", "Base URL failed.");
        Require(DecisionBrainShared.NvidiaSystemOneUrl("  https://integrate.api.nvidia.com///  ") == "https://integrate.api.nvidia.com/v1/systemone", "Trailing slash trim failed.");
        Require(DecisionBrainShared.NvidiaSystemOneUrl("") == null, "Empty base URL must return null.");
        Require(DecisionBrainShared.NvidiaSystemOneUrl("   ") == null, "Whitespace base URL must return null.");
        Require(DecisionBrainShared.NvidiaSystemOneUrl(null) == null, "Null base URL must return null.");
        checks.Add("PASS ModeNvidia key and endpoint helpers");
    }

    private static void CheckBuildRequestJson(List<string> checks)
    {
        List<DecisionQuestion> questions = new List<DecisionQuestion>
        {
            null,
            DecisionQuestion.Choice("move", "Pick \"best\"\nnext\\step\t\u0008\u000c\u2028\u2029", new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("click:t1", "Click \"OK\"\r\nnow"),
                new KeyValuePair<string, string>("escalate", null)
            }),
            DecisionQuestion.Noul("safe", null),
            DecisionQuestion.Score("risk", "Rate risk", new[] { "low", null, "high" })
        };

        string localJson = DecisionBrainShared.BuildRequestJson(null, "Line1\nLine2 \"q\" \\s\t\u0000", questions);
        Require(localJson.IndexOf("\"model\":", StringComparison.Ordinal) < 0, "Local request must omit model.");
        Require(localJson.IndexOf("\\u2028", StringComparison.Ordinal) >= 0 && localJson.IndexOf("\\u2029", StringComparison.Ordinal) >= 0, "Line separators must be escaped.");
        Require(localJson.IndexOf("\\u0000", StringComparison.Ordinal) >= 0, "Control char must be escaped.");
        object parsedLocal;
        Require(PluginJson.TryParse(localJson, out parsedLocal), "Local request JSON is invalid: " + localJson);
        Dictionary<string, object> localRoot = PluginJson.Map(parsedLocal);
        Require(PluginJson.Str(localRoot, "state") == "Line1\nLine2 \"q\" \\s\t\u0000", "State round-trip mismatch.");
        Dictionary<string, object> qs = PluginJson.Map(PluginJson.Get(localRoot, "questions"));
        Require(qs != null && qs.Count == 3, "Null question entry was not skipped cleanly.");
        Dictionary<string, object> move = PluginJson.Map(PluginJson.Get(qs, "move"));
        Require(PluginJson.Str(move, "type") == "choice", "Choice type mismatch.");
        Require(PluginJson.Str(move, "instructions") == "Pick \"best\"\nnext\\step\t\u0008\u000c\u2028\u2029", "Instructions round-trip mismatch.");
        Dictionary<string, object> choiceCrit = PluginJson.Map(PluginJson.Get(move, "criteria"));
        Require(PluginJson.Str(choiceCrit, "click:t1") == "Click \"OK\"\r\nnow", "Choice criteria round-trip mismatch.");
        Require(PluginJson.Str(choiceCrit, "escalate") == "", "Null choice criteria value must encode as empty string.");
        Dictionary<string, object> safe = PluginJson.Map(PluginJson.Get(qs, "safe"));
        Require(PluginJson.Str(safe, "type") == "noul" && PluginJson.Str(safe, "instructions") == "", "Noul round-trip mismatch.");
        Dictionary<string, object> risk = PluginJson.Map(PluginJson.Get(qs, "risk"));
        List<object> scoreCrit = PluginJson.List(PluginJson.Get(risk, "criteria"));
        Require(scoreCrit != null && scoreCrit.Count == 3 && (string)scoreCrit[0] == "low" && (string)scoreCrit[1] == "" && (string)scoreCrit[2] == "high", "Score criteria mismatch.");

        string nvidiaJson = DecisionBrainShared.BuildNvidiaRequestJson(null, null);
        object parsedNvidia;
        Require(PluginJson.TryParse(nvidiaJson, out parsedNvidia), "NVIDIA request JSON with null args is invalid: " + nvidiaJson);
        Dictionary<string, object> nvRoot = PluginJson.Map(parsedNvidia);
        Require(PluginJson.Str(nvRoot, "model") == DecisionBrainShared.NvidiaModelId, "NVIDIA request model missing.");
        Require(PluginJson.Str(nvRoot, "state") == "", "Null state must encode as empty string.");
        Dictionary<string, object> nvQs = PluginJson.Map(PluginJson.Get(nvRoot, "questions"));
        Require(nvQs != null && nvQs.Count == 0, "Null questions list must encode as empty object.");
        checks.Add("PASS BuildRequestJson and BuildNvidiaRequestJson escaping and round-trip");
    }

    private static void CheckParseResponseJson(List<string> checks)
    {
        DecisionResponse direct = DecisionBrainShared.ParseResponseJson(
            "{\"model\":\"nemotron\",\"answers\":{\"move\":{\"type\":\"choice\",\"choice\":\"type:t6\",\"probabilities\":{\"type:t6\":0.997,\"escalate\":0.0003,\"bad\":-0.5},\"confidence\":0.95},\"safe\":{\"noul\":0.97},\"risk\":{\"score\":\"0.15\"},\"skip\":123}}");
        Require(direct != null && direct.Answers.Count == 3, "Direct parse count mismatch.");
        DecisionAnswer move = direct.Answers["move"];
        Require(move.Choice == "type:t6" && Near(move.ChoiceConfidence, 0.997) && Near(move.Confidence, 0.95) && Near(move.EffectiveConfidence, 0.95), "EffectiveConfidence min mismatch.");
        Require(!move.Probabilities.ContainsKey("bad") && move.Probabilities.Count == 2, "Negative probability should be ignored.");
        Require(Near(direct.Answers["safe"].Noul, 0.97), "Noul mismatch.");
        Require(Near(direct.Answers["risk"].Score, 0.15), "String score mismatch.");

        DecisionResponse wrappedResult = DecisionBrainShared.ParseResponseJson(
            "{\"result\":{\"answers\":{\"a\":{\"choice\":\"go\",\"probs\":{\"go\":0.88}}}}}");
        Require(wrappedResult != null && wrappedResult.Answers["a"].Choice == "go" && Near(wrappedResult.Answers["a"].EffectiveConfidence, 0.88), "result wrapper failed.");

        DecisionResponse wrappedData = DecisionBrainShared.ParseResponseJson(
            "{\"data\":{\"answers\":{\"a\":{\"choice\":\"go\",\"choice_probabilities\":{\"go\":0.81}},\"b\":{\"choice\":\"no\",\"distribution\":{\"no\":0.72}},\"c\":{\"choice\":\"fb\",\"confidence\":0.66},\"d\":{\"choice\":\"p\",\"probability\":0.54},\"e\":{\"choice\":\"none\"}}}}");
        Require(wrappedData != null, "data wrapper failed.");
        Require(Near(wrappedData.Answers["a"].ChoiceConfidence, 0.81), "choice_probabilities alias failed.");
        Require(Near(wrappedData.Answers["b"].ChoiceConfidence, 0.72), "distribution alias failed.");
        Require(Near(wrappedData.Answers["c"].ChoiceConfidence, 0.66) && Near(wrappedData.Answers["c"].EffectiveConfidence, 0.66), "confidence fallback failed.");
        Require(Near(wrappedData.Answers["d"].ChoiceConfidence, 0.54) && Near(wrappedData.Answers["d"].EffectiveConfidence, 0.54), "probability fallback failed.");
        Require(Near(wrappedData.Answers["e"].ChoiceConfidence, 0) && Near(wrappedData.Answers["e"].EffectiveConfidence, 0), "missing probability default failed.");

        DecisionResponse nonFinite = DecisionBrainShared.ParseResponseJson(
            "{\"answers\":{\"x\":{\"confidence\":1e500,\"noul\":\"NaN\",\"score\":\"Infinity\",\"probabilities\":{\"ok\":true,\"zero\":false,\"bad\":\"Infinity\"}}}}");
        Require(nonFinite != null, "Non-finite payload should parse safely.");
        DecisionAnswer x = nonFinite.Answers["x"];
        Require(Near(x.Confidence, -1) && Near(x.Noul, -1) && double.IsNaN(x.Score), "Non-finite values must fall back.");
        Require(x.Probabilities.Count == 2 && Near(x.Probabilities["ok"], 1.0) && Near(x.Probabilities["zero"], 0.0), "Bool probability coercion failed.");

        string bomValid = "\uFEFF{\"answers\":{\"m\":{\"choice\":\"ok\",\"confidence\":0.9}}}";
        Require(DecisionBrainShared.ParseResponseJson(bomValid) != null, "BOM-prefixed valid JSON failed.");

        string deep = new string('{', 80) + new string('}', 80);
        foreach (string bad in new[]
        {
            null,
            "",
            "   ",
            "not json",
            "[1,2,3]",
            "{\"wrong\":1}",
            "{\"answers\":[]}",
            "{\"result\":null}",
            "{\"data\":{\"wrong\":1}}",
            "{\"answers\":{}} trailing",
            "{\"answers\":{\"m\":{\"choice\":\"unclosed",
            deep
        })
        {
            Require(DecisionBrainShared.ParseResponseJson(bad) == null, "Malformed JSON must return null: " + (bad ?? "<null>"));
        }
        checks.Add("PASS ParseResponseJson valid, wrapped, alias, non-finite and malformed cases");
    }

    private static void CheckExtractLiteralText(List<string> checks)
    {
        Require(DecisionBrainShared.ExtractLiteralText("Type \"hello team\" into chat") == "hello team", "Double quote extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("Type \u201chello curly\u201d into chat") == "hello curly", "Curly quote extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("Type 'single text' into chat") == "single text", "Single quote extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("search YouTube for lofi beats") == "lofi beats", "Search-on-site extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("search the web for capri desktop") == "capri desktop", "Search-the-web extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("look up rust async in Chrome.") == "rust async", "Look-up extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("type hello world into chat box") == "hello world", "Type-into extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("type hello world into search box") == "hello world", "Type-into before search box extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("in Chrome, type hello world into search box") == "hello world", "Prefixed type-into before search box extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("type hello into search box for results") == "hello", "Type-into before search-box-for extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("type \"hello\" into box") == "hello", "Quoted type-into extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("search for hello world") == "hello world", "Search-for extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("search for foo bar") == "foo bar", "Search-for foo bar extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("search box for cat pictures") == "cat pictures", "Search-box-for extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("search YouTube for type beats in studio") == "type beats", "Search-for containing type-in must keep search query.");
        Require(DecisionBrainShared.ExtractLiteralText("search for how to write tests in python") == "how to write tests", "Search-for containing write-in must keep search query.");
        Require(DecisionBrainShared.ExtractLiteralText("enter alpha in field") == "alpha", "Enter-in extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("write status into note") == "status", "Write-into extraction failed.");
        Require(DecisionBrainShared.ExtractLiteralText("find the Close button") == null, "Non-literal task returned text.");
        Require(DecisionBrainShared.ExtractLiteralText("write a thoughtful essay about space") == null, "Free-form task returned text.");
        Require(DecisionBrainShared.ExtractLiteralText("") == null && DecisionBrainShared.ExtractLiteralText("   ") == null && DecisionBrainShared.ExtractLiteralText(null) == null, "Empty task must return null.");

        Func<string, bool> rejectPlaceholder = delegate(string text) { return text.StartsWith("[", StringComparison.Ordinal) && text.EndsWith("]", StringComparison.Ordinal); };
        Require(DecisionBrainShared.ExtractLiteralText("Type \"[order number]\" into chat", rejectPlaceholder) == null, "Rejected double-quoted literal should return null.");
        Require(DecisionBrainShared.ExtractLiteralText("Type \"[order number]\" and 'real value' into chat", rejectPlaceholder) == "real value", "Rejected double quote should fall through to single quote.");
        Require(DecisionBrainShared.ExtractLiteralText("Type \"[order number]\" into chat") == "[order number]", "Without rejector, quoted literal should be returned.");
        checks.Add("PASS ExtractLiteralText quotes, search, type-into and rejector");
    }

    private static void CheckShortlistTargets(List<string> checks)
    {
        List<DecisionTarget> targets = new List<DecisionTarget>
        {
            null,
            new DecisionTarget { Number = 1, Role = "button", Name = "Close", WindowButton = true },
            new DecisionTarget { Number = 2, Role = "document", Name = "Page", Page = true },
            new DecisionTarget { Number = 3, Role = "label", Name = "Static" },
            new DecisionTarget { Number = 4, Role = "button", Name = "Plain Button" },
            new DecisionTarget { Number = 5, Role = "box", Name = "Search Notes", Line = true },
            new DecisionTarget { Number = 6, Role = "menuitem", Name = "Open", Focused = true },
            new DecisionTarget { Number = 7, Role = "link", Name = "Here", UnderCursor = true },
            new DecisionTarget { Number = 8, Role = "button", Name = "Alpha" },
            new DecisionTarget { Number = 8, Role = "button", Name = "Beta" }
        };

        List<DecisionTarget> normal = DecisionBrainShared.ShortlistTargets(targets, "search notes", 16);
        Require(normal.Count == 7, "Close window button and page document must be filtered: got " + normal.Count);
        Require(normal[0].Number == 5, "Token-matched line box should rank first.");
        Require(normal[1].Number == 7, "UnderCursor link should rank second.");
        Require(normal[2].Number == 6, "Focused menuitem should rank third.");

        List<DecisionTarget> withClose = DecisionBrainShared.ShortlistTargets(targets, "close window", 16);
        bool sawClose = false;
        foreach (DecisionTarget t in withClose) if (t.Number == 1) sawClose = true;
        Require(sawClose, "Close task must allow WindowButton targets.");

        List<DecisionTarget> limited = DecisionBrainShared.ShortlistTargets(targets, "search notes", 2);
        Require(limited.Count == 2 && limited[0].Number == 5 && limited[1].Number == 7, "Limit enforcement failed.");
        Require(DecisionBrainShared.ShortlistTargets(targets, "search notes", 0).Count == 0, "Zero limit must return empty list.");
        Require(DecisionBrainShared.ShortlistTargets(null, "search", 5).Count == 0, "Null list must return empty list.");

        List<int> dupOrder = DecisionBrainShared.ShortlistOrder(new List<DecisionTarget>
        {
            new DecisionTarget { Number = 8, Role = "button", Name = "First" },
            new DecisionTarget { Number = 8, Role = "button", Name = "Second" }
        }, "", 2);
        Require(dupOrder.Count == 2 && dupOrder[0] == 0 && dupOrder[1] == 1, "ShortlistOrder must preserve distinct indices for duplicate numbers.");

        List<DecisionTarget> many = new List<DecisionTarget>();
        for (int i = 0; i < 25; i++) many.Add(new DecisionTarget { Number = i + 1, Role = "button", Name = "Btn " + i });
        Require(DecisionBrainShared.ShortlistTargets(many, "").Count == DecisionBrainShared.MaxTargets, "Default limit must cap at MaxTargets.");
        checks.Add("PASS ShortlistTargets and ShortlistOrder filtering, scoring, tie-break and limits");
    }
}
