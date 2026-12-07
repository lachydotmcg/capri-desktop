using System;
using System.IO;
using CapriDesktop;

internal static class ProviderMessageChecks
{
    private static int failures;

    private static void Check(string name, string got, string want)
    {
        bool good = got == want;
        Console.WriteLine("{0} {1} [{2}]", good ? "PASS" : "FAIL", name, good ? "exact" : "got: " + got);
        if (!good) failures++;
    }

    internal static int Run()
    {
        // Brain.Meaning is the provider taxonomy: a status and body land on one plain sentence, or null when nothing applies.
        // Expected values are literals, so a wording change to the source is a conscious test change too.
        Check("brain 451 -> Blocked", Brain.Meaning(451, ""), "The service is blocked where you are, so a new key won't help. Open Change her brain to pick another provider or Local.");
        Check("brain 403 HTML page -> Blocked", Brain.Meaning(403, "<html>no access</html>"), "The service is blocked where you are, so a new key won't help. Open Change her brain to pick another provider or Local.");
        Check("brain 429 rate limit -> Busy", Brain.Meaning(429, "rate limit exceeded"), "Too many requests. Wait a minute, then try again.");
        Check("brain 413 tokens per minute -> TooBig", Brain.Meaning(413, "tokens per minute"), "Too big for this key's per-minute limit. Wait a minute, or use a bigger plan or another provider.");
        Check("brain 402 -> NoCredits", Brain.Meaning(402, ""), "No credits on this key. Add credits on the service's site, or open Change -> NVIDIA for a free key.");
        Check("brain 404 -> Gone", Brain.Meaning(404, ""), "That model isn't on your key. Pick another one.");
        Check("brain 500 -> Down", Brain.Meaning(500, ""), "The service failed on its end. Pick another model or retry.");
        Check("brain 401 NVIDIA -> Rejected names it", Brain.Meaning(401, "", company: "NVIDIA"), "NVIDIA rejected the key for my brain. Open Change her brain and press Forget, then paste it again.");
        Check("brain 403 NVIDIA -> Rejected names it", Brain.Meaning(403, "", company: "NVIDIA"), Brain.Rejected("NVIDIA"));
        Check("brain 401 custom -> Rejected unnamed", Brain.Meaning(401, "", company: Cloud.CompanyOf("custom")), Brain.Rejected(null));
        Check("brain 403 custom -> Rejected unnamed", Brain.Meaning(403, "", company: Cloud.CompanyOf("custom")), Brain.Rejected(null));
        Check("brain 429 insufficient_quota -> NoCredits", Brain.Meaning(429, "{\"error\":{\"message\":\"You have no credits remaining. Add credits to continue using the API.\",\"type\":\"insufficient_quota\"}}"), Brain.NoCredits);
        Check("brain 400 Google billing disabled -> NoCredits", Brain.Meaning(400, "{\"error\":{\"message\":\"Billing is disabled for this project.\",\"status\":\"FAILED_PRECONDITION\"}}", google: true), Brain.NoCredits);
        Check("brain 401 openai -> PlusRejected", Brain.Meaning(401, "", openai: true), "Key rejected. ChatGPT Plus doesn't include API use, so make a key with credits at platform.openai.com.");
        Check("brain 403 openai -> PlusRejected", Brain.Meaning(403, "", openai: true), "Key rejected. ChatGPT Plus doesn't include API use, so make a key with credits at platform.openai.com.");
        Check("brain google 400 location -> Unserved", Brain.Meaning(400, "location is not supported", google: true), "Google doesn't serve Gemini where you are. Open Change -> NVIDIA for a free key.");
        Check("brain google 401 -> NewKey", Brain.Meaning(401, "", google: true), "Key rejected. Make a new Google AI Studio key and paste it.");
        Check("brain openai 429 spend limit -> OpenAiCapped", Brain.Meaning(429, "organization_spend_limit_exceeded", openai: true), "Your OpenAI key hit a monthly spend or usage limit. Raise it under Limits at platform.openai.com, or wait for it to reset next month.");
        Check("brain openai 429 insufficient_quota -> OpenAiNoCredits", Brain.Meaning(429, "insufficient_quota", openai: true), "No credits on your OpenAI key. ChatGPT Plus doesn't include API use, so add a payment method and credits under Billing at platform.openai.com, or open Change -> NVIDIA for a free key.");
        Check("brain google daily quota -> DailyGone", Brain.Meaning(429, "GenerateRequestsPerDayPerProjectPerModel-FreeTier", google: true), "Your Gemini key has used up today's requests. They reset tomorrow, or add another key under Mainframe > BRAIN.");
        Check("brain unknown status -> null", Brain.Meaning(418, "teapot"), (string)null);
        // The standing sentences the Mainframe and errors.txt quote.
        Check("NotAKey names the real services", Brain.NotAKey, "That isn't a Gemini, OpenRouter, NVIDIA, OpenAI, Claude, DeepSeek, xAI or OpenCode Go key.");
        Check("OldGoKey points at Provider", Brain.OldGoKey, "A 64-character sk- key isn't guessed. For OpenCode Go, use Provider with https://opencode.ai/inference/go.");
        Check("NoFreeModels points at Refresh or Paid", Brain.NoFreeModels, "OpenRouter has no free chat models on this key. Try Refresh or switch to Paid.");
        Check("Brief NoFreeModels points at Refresh or Paid", Brain.Brief(Brain.NoFreeModels), "No free OpenRouter models. Try Refresh or Paid.");
        Check("SlowLocalHint points to Change -> NVIDIA", Brain.SlowLocalHint, "Slow? Open Change -> NVIDIA for a free key.");

        string helpPath = FindKnowledgeDoc();
        Check("help knowledge doc found", helpPath != null ? "found" : "missing", "found");
        if (helpPath != null)
        {
            string help = File.ReadAllText(helpPath);
            Check("help knowledge doc has no em-dash", help.IndexOf('—') < 0 ? "clean" : "has-em-dash", "clean");
            string[] expected = { Brain.NotAKey, Brain.OldGoKey, Brain.NoGoPlan, Brain.MissingSession, Brain.Busy, Brain.BusyWatching, Brain.TooBig, Brain.Down, Brain.DailyStart, Brain.NoCredits, Brain.OpenAiNoCredits, Brain.OpenAiCapped, Brain.TooLargeStart, Brain.DailyLimitStart, Brain.LiteLine, Brain.LiteNote };
            foreach (string line in expected)
            {
                Check("help knowledge quotes: " + line, help.IndexOf(line, StringComparison.Ordinal) >= 0 ? "present" : "missing", "present");
            }
        }
        return failures;
    }

    private static string FindKnowledgeDoc()
    {
        foreach (string start in new[] { AppDomain.CurrentDomain.BaseDirectory, Environment.CurrentDirectory })
        {
            for (DirectoryInfo folder = new DirectoryInfo(start); folder != null; folder = folder.Parent)
            {
                string candidate = Path.Combine(folder.FullName, "site", "help", "knowledge.md");
                if (File.Exists(candidate)) return candidate;
            }
        }
        return null;
    }
}
