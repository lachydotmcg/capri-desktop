using System;
using System.IO;
using System.Runtime.Serialization.Json;
using CapriDesktop;

internal static class WindowsBrainProviderChecks
{
    private static int failures;

    private static void Check(string name, bool ok, string detail)
    {
        Console.WriteLine("{0} {1}{2}", ok ? "PASS" : "FAIL", name, ok || string.IsNullOrEmpty(detail) ? "" : " [" + detail + "]");
        if (!ok) failures++;
    }

    private static string Seal(string plain)
    {
        return string.IsNullOrEmpty(plain) ? null : "dpapi:" + plain;
    }

    private static string Unseal(string blob)
    {
        if (string.IsNullOrEmpty(blob)) return null;
        return blob.StartsWith("dpapi:", StringComparison.Ordinal) ? blob.Substring(6) : null;
    }

    internal static int Run(string root)
    {
        failures = 0;
        TestLegacyMigrationAndEndpoints(root);
        TestPerProviderModelMemoryAndOpenRouterGuard();
        TestPerProviderKeysMirrorForgetKeepAndScrub();
        TestCapabilityLabels();
        TestRemoteBrainStateAndNoAi();
        TestSheetStateAndCatalogHelpers();
        TestSaveEndpointPreservesAndDropsKeys();
        TestCloudAndPlanSlotCompatibility();
        return failures;
    }

    private static void TestLegacyMigrationAndEndpoints(string root)
    {
        string path = Path.Combine(root, "win-prefs-startup.json");
        Preferences initial = new Preferences
        {
            Tier = 0,
            Tiered = true,
            ProviderOn = true,
            ProviderModel = "llama-3.3",
            BrainProvider = Seal("https://gpu.example/v1\nsk-custom-99")
        };
        byte[] beforeBytes;
        using (MemoryStream ms = new MemoryStream())
        {
            new DataContractJsonSerializer(typeof(Preferences)).WriteObject(ms, initial);
            beforeBytes = ms.ToArray();
        }
        File.WriteAllBytes(path, beforeBytes);

        Preferences loaded;
        using (FileStream fs = File.OpenRead(path))
        {
            loaded = (Preferences)new DataContractJsonSerializer(typeof(Preferences)).ReadObject(fs);
        }

        bool changedFirst = BrainProviders.MigrateLegacyProvider(loaded, Seal, Unseal);
        bool changedSecond = BrainProviders.MigrateLegacyProvider(loaded, Seal, Unseal);
        byte[] afterBytes = File.ReadAllBytes(path);

        bool diskUnchanged = afterBytes.Length == beforeBytes.Length;
        for (int i = 0; diskUnchanged && i < afterBytes.Length; i++)
        {
            if (afterBytes[i] != beforeBytes[i]) diskUnchanged = false;
        }

        ProviderEndpointEntry ep = loaded.ProviderEndpoints != null && loaded.ProviderEndpoints.Length == 1 ? loaded.ProviderEndpoints[0] : null;
        string expectedKind = ep == null ? null : BrainProviders.EndpointProviderId(ep.Id);
        Check("windows legacy BrainProvider migrates lazily and idempotently without disk write",
            changedFirst && !changedSecond && diskUnchanged && ep != null && ep.Address == "https://gpu.example"
            && Unseal(ep.Key) == "sk-custom-99" && loaded.BrainProviderKind == expectedKind
            && BrainProviders.ModelFor(loaded, expectedKind, 0) == "llama-3.3",
            "first=" + changedFirst + " second=" + changedSecond + " disk=" + diskUnchanged + " count=" + (loaded.ProviderEndpoints == null ? "null" : loaded.ProviderEndpoints.Length.ToString()));

        Preferences roundTrip;
        using (MemoryStream ms = new MemoryStream())
        {
            new DataContractJsonSerializer(typeof(Preferences)).WriteObject(ms, loaded);
            ms.Position = 0;
            roundTrip = (Preferences)new DataContractJsonSerializer(typeof(Preferences)).ReadObject(ms);
        }
        Check("windows ProviderEndpoints, ProviderModels, and BrainProviderKind survive JSON round-trip",
            roundTrip.ProviderEndpoints != null && roundTrip.ProviderEndpoints.Length == 1
            && roundTrip.ProviderEndpoints[0].Address == "https://gpu.example"
            && Unseal(roundTrip.ProviderEndpoints[0].Key) == "sk-custom-99"
            && roundTrip.BrainProviderKind == expectedKind
            && BrainProviders.ModelFor(roundTrip, expectedKind, 0) == "llama-3.3",
            "kind=" + (roundTrip.BrainProviderKind ?? "null"));

        string problem;
        string addedId = BrainProviders.SaveEndpoint(roundTrip, null, "Work GPU", "https://work.example/v1", "sk-work-1", Seal, out problem);
        Check("windows SaveEndpoint adds named endpoint cleanly",
            problem == null && addedId != null && roundTrip.ProviderEndpoints.Length == 2
            && BrainProviders.EndpointFor(roundTrip, addedId) != null
            && Unseal(BrainProviders.EndpointFor(roundTrip, addedId).Key) == "sk-work-1",
            "id=" + (addedId ?? "null") + " problem=" + (problem ?? "null"));

        bool removed = BrainProviders.RemoveEndpoint(roundTrip, ep.Id, Unseal);
        Check("windows RemoveEndpoint drops matching endpoint and legacy BrainProvider without wiping others",
            removed && roundTrip.ProviderEndpoints != null && roundTrip.ProviderEndpoints.Length == 1
            && roundTrip.ProviderEndpoints[0].Id == addedId
            && roundTrip.BrainProvider == null
            && roundTrip.BrainProviderKind == null
            && BrainProviders.ModelFor(roundTrip, expectedKind, 0) == null,
            "removed=" + removed + " remaining=" + (roundTrip.ProviderEndpoints == null ? "null" : roundTrip.ProviderEndpoints.Length.ToString()));
    }

    private static void TestPerProviderModelMemoryAndOpenRouterGuard()
    {
        Preferences prefs = new Preferences { Tier = 1 };
        BrainProviders.RememberModel(prefs, "nvidia", "nvidia/nemotron", 1);
        BrainProviders.RememberModel(prefs, "google", "gemini-2.5-flash", 1);
        BrainProviders.RememberModel(prefs, "google", "gemini-2.5-pro", 2);
        BrainProviders.RememberModel(prefs, "openrouter", "openai/gpt-4o", 2);
        BrainProviders.RememberModel(prefs, "openrouter", "meta-llama/llama-3.3-70b-instruct:free", 1);

        Check("windows A -> B -> A per-provider model memory restores A's model",
            BrainProviders.CloudModelFor(prefs, "nvidia", 1) == "nvidia/nemotron"
            && BrainProviders.CloudModelFor(prefs, "google", 1) == "gemini-2.5-flash"
            && BrainProviders.CloudModelFor(prefs, "google", 2) == "gemini-2.5-pro",
            "nv=" + (BrainProviders.CloudModelFor(prefs, "nvidia", 1) ?? "null")
            + " g1=" + (BrainProviders.CloudModelFor(prefs, "google", 1) ?? "null")
            + " g2=" + (BrainProviders.CloudModelFor(prefs, "google", 2) ?? "null"));

        Preferences polluted = new Preferences
        {
            ProviderModels = new[]
            {
                new ProviderModelEntry { Provider = "openrouter", Model = "openai/gpt-4o", Tier = 1 }
            }
        };
        Check("windows OpenRouter free tier rejects non-:free remembered model",
            BrainProviders.CloudModelFor(polluted, "openrouter", 1) == null
            && BrainProviders.CloudModelFor(prefs, "openrouter", 1) == "meta-llama/llama-3.3-70b-instruct:free"
            && BrainProviders.CloudModelFor(prefs, "openrouter", 2) == "openai/gpt-4o",
            "polluted=" + (BrainProviders.CloudModelFor(polluted, "openrouter", 1) ?? "null"));
    }

    private static void TestPerProviderKeysMirrorForgetKeepAndScrub()
    {
        Preferences prefs = new Preferences();
        BrainProviders.SetKey(prefs, "nvidia", "nvapi-win-1", 1, Seal, Unseal);
        BrainProviders.RememberModel(prefs, "nvidia", "nv/a", 1);
        BrainProviders.SetKey(prefs, "google", "AIza-win-2", 1, Seal, Unseal);
        BrainProviders.RememberModel(prefs, "google", "gemini-flash", 1);

        Check("windows switching free cloud providers keeps both DPAPI slots and mirrors active tier",
            Unseal(prefs.NvidiaKey) == "AIza-win-2" && Unseal(prefs.TextKey) == "AIza-win-2"
            && BrainProviders.KeyFor(prefs, "nvidia", Unseal) == "nvapi-win-1"
            && BrainProviders.KeyFor(prefs, "google", Unseal) == "AIza-win-2",
            "nvidiaKey=" + (Unseal(prefs.NvidiaKey) ?? "null"));

        BrainProviders.SetKey(prefs, "nvidia", BrainProviders.KeyFor(prefs, "nvidia", Unseal), 1, Seal, Unseal);
        Check("windows switching back to nvidia restores mirrored NvidiaKey and model without overwriting google slot",
            Unseal(prefs.NvidiaKey) == "nvapi-win-1"
            && BrainProviders.KeyFor(prefs, "google", Unseal) == "AIza-win-2"
            && BrainProviders.CloudModelFor(prefs, "nvidia", 1) == "nv/a",
            "active=" + (prefs.BrainProviderKind ?? "null"));

        BrainProviders.SetKey(prefs, "openai", "sk-openai-3", 2, Seal, Unseal);
        BrainProviders.RememberModel(prefs, "openai", "gpt-5", 2);
        BrainProviders.SetKey(prefs, "anthropic", "sk-ant-4", 2, Seal, Unseal);
        BrainProviders.RememberModel(prefs, "anthropic", "claude-sonnet", 2);
        BrainProviders.SetKey(prefs, "openai", BrainProviders.KeyFor(prefs, "openai", Unseal), 2, Seal, Unseal);

        Check("windows switching paid cloud providers keeps both DPAPI slots and restores A -> B -> A",
            Unseal(prefs.PaidKey) == "sk-openai-3"
            && BrainProviders.KeyFor(prefs, "anthropic", Unseal) == "sk-ant-4"
            && BrainProviders.CloudModelFor(prefs, "openai", 2) == "gpt-5",
            "paidKey=" + (Unseal(prefs.PaidKey) ?? "null"));

        BrainProviders.ForgetProviderKey(prefs, "google", 1, Unseal);
        Check("windows forgetting inactive google preserves mirrored nvidia and openai keys",
            BrainProviders.KeyFor(prefs, "google", Unseal) == null
            && Unseal(prefs.NvidiaKey) == "nvapi-win-1"
            && Unseal(prefs.PaidKey) == "sk-openai-3",
            "nv=" + (Unseal(prefs.NvidiaKey) ?? "null") + " paid=" + (Unseal(prefs.PaidKey) ?? "null"));

        BrainProviders.ForgetProviderKey(prefs, "nvidia", 1, Unseal);
        Check("windows forgetting active nvidia clears only matching legacy NvidiaKey",
            BrainProviders.KeyFor(prefs, "nvidia", Unseal) == null
            && prefs.NvidiaKey == null
            && Unseal(prefs.PaidKey) == "sk-openai-3",
            "nv=" + (prefs.NvidiaKey ?? "null") + " paid=" + (Unseal(prefs.PaidKey) ?? "null"));

        prefs.ServerKey = Seal("sk-srv-5");
        prefs.AsideKey = Seal("sk-aside-6");
        prefs.VoiceKey = Seal("sk-voice-7");
        prefs.ProviderEndpoints = new[]
        {
            new ProviderEndpointEntry { Id = "home-gpu", Name = "Home", Address = "https://home.example/v1", Key = Seal("sk-ep-8") }
        };

        Preferences fresh = new Preferences();
        BrainProviders.KeepKeys(prefs, fresh);
        Check("windows KeepKeys copies ProviderEndpoints, ProviderModels, ProviderKeys, and BrainProviderKind",
            fresh.ProviderEndpoints != null && fresh.ProviderEndpoints.Length == 1
            && Unseal(fresh.ProviderEndpoints[0].Key) == "sk-ep-8"
            && BrainProviders.KeyFor(fresh, "anthropic", Unseal) == "sk-ant-4"
            && BrainProviders.KeyFor(fresh, "openai", Unseal) == "sk-openai-3"
            && BrainProviders.CloudModelFor(fresh, "openai", 2) == "gpt-5"
            && fresh.BrainProviderKind == prefs.BrainProviderKind,
            "keys=" + (fresh.ProviderKeys == null ? "null" : fresh.ProviderKeys.Length.ToString()));

        string[] secrets = BrainProviders.CollectSecrets(prefs, Unseal);
        bool hasAll = Array.IndexOf(secrets, "sk-ant-4") >= 0
            && Array.IndexOf(secrets, "sk-openai-3") >= 0
            && Array.IndexOf(secrets, "sk-ep-8") >= 0
            && Array.IndexOf(secrets, "sk-srv-5") >= 0
            && Array.IndexOf(secrets, "sk-aside-6") >= 0
            && Array.IndexOf(secrets, "sk-voice-7") >= 0;
        Check("windows CollectSecrets gathers all active and inactive DPAPI keys",
            hasAll,
            "count=" + secrets.Length);
    }

    private static void TestCapabilityLabels()
    {
        Preferences localPrefs = new Preferences { Tier = 0 };
        Cloud localCloud = new Cloud(11434, "gemma4", "127.0.0.1");
        Check("windows capability label Local",
            BrainProviders.CapabilityLabel(localPrefs, localCloud, null) == "Local",
            BrainProviders.CapabilityLabel(localPrefs, localCloud, null));

        Preferences freePrefs = new Preferences { Tier = 1, BrainProviderKind = "nvidia" };
        Cloud nvidiaCloud = new Cloud("nvapi-test", "nvidia/a");
        Check("windows capability label Free",
            BrainProviders.CapabilityLabel(freePrefs, nvidiaCloud, null) == "Free",
            BrainProviders.CapabilityLabel(freePrefs, nvidiaCloud, null));

        Preferences paidGooglePrefs = new Preferences { Tier = 2, BrainProviderKind = "google" };
        Cloud googleCloud = new Cloud("AIza-test", "gemini-2.5-pro");
        Check("windows capability label Paid for Google Paid mode",
            BrainProviders.CapabilityLabel(paidGooglePrefs, googleCloud, null) == "Paid",
            BrainProviders.CapabilityLabel(paidGooglePrefs, googleCloud, null));

        Preferences planPrefs = new Preferences { Tier = 2, PlanPicked = true };
        Cloud claudePlan = new Cloud(Plans.ClaudeKey, "sonnet");
        Check("windows capability label Plan for Claude plan",
            BrainProviders.CapabilityLabel(planPrefs, claudePlan, null) == "Plan",
            BrainProviders.CapabilityLabel(planPrefs, claudePlan, null));

        Preferences customPrefs = new Preferences
        {
            Tier = 0,
            BrainProviderKind = "custom:home-gpu",
            ProviderEndpoints = new[] { new ProviderEndpointEntry { Id = "home-gpu", Name = "Home GPU", Address = "https://home.example/v1" } }
        };
        Check("windows capability label Your server",
            BrainProviders.CapabilityLabel(customPrefs, null, "https://home.example/v1") == "Your server",
            BrainProviders.CapabilityLabel(customPrefs, null, "https://home.example/v1"));

        Preferences noAiPrefs = new Preferences { Tier = 1, NoAi = true, BrainProviderKind = "nvidia" };
        Check("windows capability label No AI",
            BrainProviders.CapabilityLabel(noAiPrefs, nvidiaCloud, null) == "No AI",
            BrainProviders.CapabilityLabel(noAiPrefs, nvidiaCloud, null));
    }

    private static void TestRemoteBrainStateAndNoAi()
    {
        Preferences claudePrefs = new Preferences { Tier = 2, PlanPicked = true, PaidPlan = Seal(Plans.ClaudeKey) };
        string claudeState = BrainProviders.RemoteBrainState(claudePrefs, new Cloud(Plans.ClaudeKey, "sonnet"), null, "sonnet", "Claude plan", "Claude plan", delegate(string s) { return s; }, Unseal);
        Check("windows RemoteBrainState emits claude-plan and model",
            claudeState.Contains("\"provider\":\"claude-plan\"") && claudeState.Contains("\"model\":\"sonnet\"") && claudeState.Contains("\"use\":\"max\""),
            claudeState);

        Preferences codexPrefs = new Preferences { Tier = 2, PlanPicked = true, PaidPlan = Seal(Plans.CodexKey) };
        string codexState = BrainProviders.RemoteBrainState(codexPrefs, new Cloud(Plans.CodexKey, "default"), null, "default", "ChatGPT plan", "ChatGPT plan", delegate(string s) { return s; }, Unseal);
        Check("windows RemoteBrainState emits chatgpt-plan and model",
            codexState.Contains("\"provider\":\"chatgpt-plan\"") && codexState.Contains("\"model\":\"default\"") && codexState.Contains("\"use\":\"max\""),
            codexState);

        Preferences googlePrefs = new Preferences { Tier = 1, NvidiaKey = Seal("AIza-secret"), PaidKey = Seal("sk-paid-secret"), BrainProviderKind = "google" };
        string googleState = BrainProviders.RemoteBrainState(googlePrefs, new Cloud("AIza-secret", "gemini-flash"), null, "gemini-flash", "Gemini", "Key saved", delegate(string s) { return s; }, Unseal);
        Check("windows RemoteBrainState emits cloud provider, model, and never leaks keys",
            googleState.Contains("\"provider\":\"google\"") && googleState.Contains("\"model\":\"gemini-flash\"")
            && !googleState.Contains("AIza-secret") && !googleState.Contains("sk-paid-secret"),
            googleState);

        Preferences customPrefs = new Preferences
        {
            Tier = 0,
            BrainProviderKind = "custom:home-gpu",
            ProviderEndpoints = new[] { new ProviderEndpointEntry { Id = "home-gpu", Name = "Home", Address = "https://home.example/v1", Key = Seal("sk-ep-secret") } }
        };
        string customState = BrainProviders.RemoteBrainState(customPrefs, null, "https://home.example/v1", "llama-3.3", "Home", "Your server", delegate(string s) { return s; }, Unseal);
        Check("windows RemoteBrainState emits custom:<id> and model",
            customState.Contains("\"provider\":\"custom:home-gpu\"") && customState.Contains("\"model\":\"llama-3.3\"") && !customState.Contains("sk-ep-secret"),
            customState);

        Preferences noAiPrefs = new Preferences
        {
            Tier = 0,
            NoAi = true,
            BrainProviderKind = "custom:home-gpu",
            NvidiaKey = Seal("nvapi-secret"),
            ProviderEndpoints = new[] { new ProviderEndpointEntry { Id = "home-gpu", Name = "Home", Address = "https://home.example/v1" } }
        };
        string noAiState = BrainProviders.RemoteBrainState(noAiPrefs, null, "https://home.example/v1", "llama-3.3", "No AI", "No brain runs", delegate(string s) { return s; }, Unseal);
        Check("windows RemoteBrainState omits provider and model when No AI is active",
            !noAiState.Contains("\"provider\"") && !noAiState.Contains("\"model\"") && !noAiState.Contains("nvapi-secret"),
            noAiState);
    }

    private static void TestSheetStateAndCatalogHelpers()
    {
        Check("windows provider catalog includes Luna, dual-mode, separate Claude/ChatGPT plans, and No AI",
            BrainProviders.FindSpec("luna") != null && BrainProviders.ValidCloudKind("luna") && Cloud.IsLuna(Brain.LunaKey)
            && BrainProviders.FindSpec("local") != null
            && BrainProviders.FindSpec("google") != null && BrainProviders.FindSpec("google").DualMode
            && BrainProviders.FindSpec("openrouter") != null && BrainProviders.FindSpec("openrouter").DualMode
            && BrainProviders.FindSpec("claude-plan") != null && BrainProviders.FindSpec("claude-plan").Plan
            && BrainProviders.FindSpec("chatgpt-plan") != null && BrainProviders.FindSpec("chatgpt-plan").Plan
            && BrainProviders.FindSpec("no-ai") != null && BrainProviders.FindSpec("no-ai").Badge == "No AI",
            "count=" + BrainProviders.Catalog.Length);

        Preferences googlePaid = new Preferences { Tier = 2, BrainProviderKind = "google" };
        Cloud googlePaidCloud = new Cloud("AIza-paid", "gemini-2.5-pro");
        Preferences nvidiaFree = new Preferences { Tier = 1, BrainProviderKind = "nvidia" };
        Check("windows DualTier defaults to Free (1) unless Google/OpenRouter Paid is active or overridden",
            BrainProviders.DualTier(nvidiaFree, null, "google", null) == 1
            && BrainProviders.DualTier(googlePaid, googlePaidCloud, "google", null) == 2
            && BrainProviders.DualTier(googlePaid, googlePaidCloud, "openrouter", null) == 1
            && BrainProviders.DualTier(nvidiaFree, null, "openrouter", 2) == 2,
            "default=" + BrainProviders.DualTier(nvidiaFree, null, "google", null));

        string[] filtered = BrainProviders.FilterCloudModels("openrouter", 1, new[] { "openai/gpt-4o", "meta/llama:free", "qwen/qwen3:free" });
        string[] paidList = BrainProviders.FilterCloudModels("openrouter", 2, new[] { "openai/gpt-4o", "meta/llama:free" });
        Check("windows FilterCloudModels keeps only :free models in OpenRouter Free mode",
            filtered.Length == 2 && filtered[0] == "meta/llama:free" && filtered[1] == "qwen/qwen3:free" && paidList.Length == 2,
            "free=" + filtered.Length + " paid=" + paidList.Length);

        Preferences customPrefs = new Preferences
        {
            ProviderEndpoints = new[] { new ProviderEndpointEntry { Id = "home-gpu", Name = "Home", Address = "https://home.example" } }
        };
        Check("windows ResolveSheetSelection retains failed pendingCloudKind and falls back when custom endpoint removed",
            BrainProviders.ResolveSheetSelection("nvidia", "nvidia", "openai", false, customPrefs) == "openai"
            && BrainProviders.ResolveSheetSelection("custom:deleted", "local", null, false, customPrefs) == "local"
            && BrainProviders.ResolveSheetSelection("custom:home-gpu", "nvidia", null, false, customPrefs) == "custom:home-gpu"
            && BrainProviders.ResolveSheetSelection("custom:home-gpu", "local", null, false, customPrefs.ProviderEndpoints) == "custom:home-gpu"
            && BrainProviders.ResolveSheetSelection("custom:home-gpu", "openai", null, false, customPrefs.ProviderEndpoints) == "custom:home-gpu"
            && BrainProviders.ResolveSheetSelection("custom:deleted", "local", null, false, customPrefs.ProviderEndpoints) == "local"
            && BrainProviders.ResolveSheetSelection("local", "nvidia", null, true, customPrefs) == "new-custom",
            "pending=" + BrainProviders.ResolveSheetSelection("nvidia", "nvidia", "openai", false, customPrefs));

        Preferences keyPrefs = new Preferences();
        BrainProviders.SetKey(keyPrefs, "google", "AIza-123456-abcd", 1, Seal, Unseal);
        Check("windows CloudDetailStatus shows Checking, error problem, or saved key tail",
            BrainProviders.CloudDetailStatus(keyPrefs, "google", 1, true, "bad", Unseal) == "Checking key..."
            && BrainProviders.CloudDetailStatus(keyPrefs, "google", 1, false, "Rejected key", Unseal) == "Rejected key"
            && BrainProviders.CloudDetailStatus(keyPrefs, "google", 1, false, null, Unseal) == "Key saved, ends abcd"
            && BrainProviders.CloudDetailStatus(keyPrefs, "openai", 2, false, null, Unseal) == "Paste a brain API key and press Connect.",
            BrainProviders.CloudDetailStatus(keyPrefs, "google", 1, false, null, Unseal));

        Check("windows GlassHomeBrainLabel maps all 6 provider-first capability states",
            BrainProviders.GlassHomeBrainLabel(new Preferences(), null, null) == "LOCAL"
            && BrainProviders.GlassHomeBrainLabel(new Preferences { Tier = 1 }, new Cloud("nvapi-secret", "m"), null) == "FREE"
            && BrainProviders.GlassHomeBrainLabel(new Preferences { Tier = 2 }, new Cloud("AIza-secret", "m"), null) == "PAID"
            && BrainProviders.GlassHomeBrainLabel(new Preferences { Tier = 2, PlanPicked = true }, new Cloud(Plans.ClaudeKey, "haiku"), null) == "PLAN"
            && BrainProviders.GlassHomeBrainLabel(new Preferences { Tier = 0 }, null, "http://127.0.0.1:1234/v1") == "YOUR SERVER"
            && BrainProviders.GlassHomeBrainLabel(new Preferences { NoAi = true, Tier = 1 }, new Cloud("nvapi-secret", "m"), null) == "NO AI",
            BrainProviders.GlassHomeBrainLabel(new Preferences(), null, null));

        Check("windows GlassSetupBrainSummary handles provider-first capability and voice labels",
            BrainProviders.GlassSetupBrainSummary("", "") == "Pick her brain and her voice"
            && BrainProviders.GlassSetupBrainSummary("Free", "Off") == "FREE brain · OFF voice"
            && BrainProviders.GlassSetupBrainSummary("Paid", "Cloud voice") == "PAID brain · CLOUD VOICE voice"
            && BrainProviders.GlassSetupBrainSummary("Your server", "Prebuilt local") == "YOUR SERVER brain · PREBUILT LOCAL voice"
            && BrainProviders.GlassSetupBrainSummary("No AI", "Off") == "NO AI brain · OFF voice",
            BrainProviders.GlassSetupBrainSummary("Free", "Off"));

        Check("windows GlassSetupCardTitle and GlassSetupCardAbout keep active provider+model or note cleanly",
            BrainProviders.GlassSetupCardTitle("Free", "NVIDIA · nemotron") == "FREE"
            && BrainProviders.GlassSetupCardTitle("No AI", "No AI") == "NO AI"
            && BrainProviders.GlassSetupCardAbout("Free", "NVIDIA · nemotron", "Key saved, ends 1234") == "NVIDIA · nemotron · Key saved, ends 1234"
            && BrainProviders.GlassSetupCardAbout("No AI", "No AI", "") == "No AI · no brain at all"
            && BrainProviders.GlassSetupCardAbout("Local", "", "Looking for a brain...") == "Looking for a brain...",
            BrainProviders.GlassSetupCardAbout("Free", "NVIDIA · nemotron", "Key saved, ends 1234"));

        Preferences reloadPrefs = new Preferences { ProviderOn = true, Tier = 0 };
        string epErr;
        string savedEp = BrainProviders.SaveEndpoint(reloadPrefs, null, "Provider A", "https://provider-a.example/v1", "sk-provider-a", Seal, out epErr);
        string epProviderId = BrainProviders.EndpointProviderId(savedEp);
        reloadPrefs.BrainProviderKind = epProviderId;
        BrainProviders.RememberActiveEndpointModel(reloadPrefs, "vendor/alpha");
        BrainProviders.RememberActiveEndpointModel(reloadPrefs, "vendor/beta");
        Check("windows RememberActiveEndpointModel updates both ProviderModel and custom endpoint model memory",
            reloadPrefs.ProviderModel == "vendor/beta"
            && BrainProviders.ModelFor(reloadPrefs, epProviderId, 0) == "vendor/beta",
            "model=" + reloadPrefs.ProviderModel + " mem=" + BrainProviders.ModelFor(reloadPrefs, epProviderId, 0));

        Check("windows ShouldSwitchDualTier avoids redundant probe when same active tier or pending key",
            !BrainProviders.ShouldSwitchDualTier(false, false, 1, 1, false)
            && !BrainProviders.ShouldSwitchDualTier(true, true, 1, 1, false)
            && !BrainProviders.ShouldSwitchDualTier(true, false, 1, 2, true)
            && BrainProviders.ShouldSwitchDualTier(true, true, 1, 2, false)
            && BrainProviders.ShouldSwitchDualTier(true, false, 1, 1, false),
            "sameActive=" + BrainProviders.ShouldSwitchDualTier(true, true, 1, 1, false));

        Preferences googleConnectPrefs = new Preferences();
        BrainProviders.SetKey(googleConnectPrefs, "google", "AIza-medium-connect", 1, Seal, Unseal);
        BrainProviders.RememberModel(googleConnectPrefs, "google", "gemini-90-pro", 1);
        System.Collections.Generic.List<string> googleFound = new System.Collections.Generic.List<string> { "gemini-90-flash", "gemini-90-pro" };
        Check("windows ConnectModelFor prefers defaultModel when connecting a different key",
            BrainProviders.ConnectModelFor(googleConnectPrefs, "google", 1, "AQ.medium-connect", googleFound, "gemini-90-flash", Unseal) == "gemini-90-flash"
            && BrainProviders.ConnectModelFor(googleConnectPrefs, "google", 1, "AIza-medium-connect", googleFound, "gemini-90-flash", Unseal) == "gemini-90-pro"
            && BrainProviders.ConnectModelFor(googleConnectPrefs, "google", 1, "AIza-medium-connect", new System.Collections.Generic.List<string> { "gemini-90-flash" }, "gemini-90-flash", Unseal) == "gemini-90-flash",
            "diff=" + BrainProviders.ConnectModelFor(googleConnectPrefs, "google", 1, "AQ.medium-connect", googleFound, "gemini-90-flash", Unseal));

        Preferences routerConnectPrefs = new Preferences();
        BrainProviders.SetKey(routerConnectPrefs, "openrouter", "sk-or-same", 1, Seal, Unseal);
        BrainProviders.RememberModel(routerConnectPrefs, "openrouter", "paid/vision", 1);
        System.Collections.Generic.List<string> routerFound = new System.Collections.Generic.List<string> { "paid/vision", "z/vision:free" };
        Check("windows ConnectModelFor never reuses non-:free model on OpenRouter Free tier even for same key",
            BrainProviders.ConnectModelFor(routerConnectPrefs, "openrouter", 1, "sk-or-same", routerFound, "z/vision:free", Unseal) == "z/vision:free",
            "router=" + BrainProviders.ConnectModelFor(routerConnectPrefs, "openrouter", 1, "sk-or-same", routerFound, "z/vision:free", Unseal));
    }

    private static void TestSaveEndpointPreservesAndDropsKeys()
    {
        Preferences prefs = new Preferences();
        string problem;
        string epId = BrainProviders.SaveEndpoint(prefs, null, "Work GPU", "https://work.example/v1", "sk-work-1", Seal, out problem);
        string epProvider = BrainProviders.EndpointProviderId(epId);
        BrainProviders.RememberModel(prefs, epProvider, "vendor/work-1", 0);

        string sameBlank = BrainProviders.SaveEndpoint(prefs, epId, "Work GPU", "https://work.example/v1", "", Seal, out problem);
        ProviderEndpointEntry afterSameBlank = BrainProviders.EndpointFor(prefs, epId);
        Check("windows SaveEndpoint preserves DPAPI key when editing same origin with blank key",
            problem == null && sameBlank == epId && afterSameBlank != null
            && Unseal(afterSameBlank.Key) == "sk-work-1"
            && BrainProviders.ModelFor(prefs, epProvider, 0) == "vendor/work-1",
            "id=" + (sameBlank ?? "null") + " key=" + (afterSameBlank == null ? "null" : (Unseal(afterSameBlank.Key) ?? "null")));

        ProviderEndpointEntry[] beforeRename = prefs.ProviderEndpoints;
        string sameOriginPath = BrainProviders.SaveEndpoint(prefs, epId, "Lab GPU", "https://work.example/custom/v2", "   ", Seal, out problem);
        ProviderEndpointEntry afterRename = BrainProviders.EndpointFor(prefs, epId);
        Check("windows SaveEndpoint preserves key across path change on same origin while clearing remembered models and cloning array",
            problem == null && sameOriginPath == epId && afterRename != null
            && afterRename.Name == "Lab GPU"
            && afterRename.Address == "https://work.example/custom/v2"
            && Unseal(afterRename.Key) == "sk-work-1"
            && BrainProviders.ModelFor(prefs, epProvider, 0) == null
            && !ReferenceEquals(beforeRename, prefs.ProviderEndpoints)
            && beforeRename[0].Name == "Work GPU",
            "name=" + (afterRename == null ? "null" : afterRename.Name)
            + " addr=" + (afterRename == null ? "null" : afterRename.Address)
            + " key=" + (afterRename == null ? "null" : (Unseal(afterRename.Key) ?? "null")));

        string newKeyId = BrainProviders.SaveEndpoint(prefs, epId, "Lab GPU", "https://work.example/custom", "sk-work-2", Seal, out problem);
        Check("windows SaveEndpoint seals new key when provided on edit",
            problem == null && newKeyId == epId && Unseal(BrainProviders.EndpointFor(prefs, epId).Key) == "sk-work-2",
            "key=" + (Unseal(BrainProviders.EndpointFor(prefs, epId).Key) ?? "null"));

        BrainProviders.RememberModel(prefs, epProvider, "vendor/work-2", 0);
        string diffHostNull = BrainProviders.SaveEndpoint(prefs, epId, "Other", "https://other.example/v1", null, Seal, out problem);
        Check("windows SaveEndpoint drops saved key and models when host changes with null key",
            problem == null && diffHostNull == epId
            && BrainProviders.EndpointFor(prefs, epId).Key == null
            && BrainProviders.ModelFor(prefs, epProvider, 0) == null,
            "key=" + (BrainProviders.EndpointFor(prefs, epId).Key ?? "null"));

        BrainProviders.SaveEndpoint(prefs, epId, "Port GPU", "https://work.example:8443/v1", "sk-port-1", Seal, out problem);
        string diffPortBlank = BrainProviders.SaveEndpoint(prefs, epId, "Port GPU", "https://work.example:9443/v1", "", Seal, out problem);
        Check("windows SaveEndpoint drops saved key when port changes with blank key",
            problem == null && diffPortBlank == epId && BrainProviders.EndpointFor(prefs, epId).Key == null,
            "key=" + (BrainProviders.EndpointFor(prefs, epId).Key ?? "null"));

        BrainProviders.SaveEndpoint(prefs, epId, "Local", "https://localhost:1234/v1", "sk-scheme-1", Seal, out problem);
        string diffSchemeBlank = BrainProviders.SaveEndpoint(prefs, epId, "Local", "http://localhost:1234/v1", "", Seal, out problem);
        Check("windows SaveEndpoint drops saved key when scheme changes with blank key",
            problem == null && diffSchemeBlank == epId && BrainProviders.EndpointFor(prefs, epId).Key == null,
            "key=" + (BrainProviders.EndpointFor(prefs, epId).Key ?? "null"));

        string secondId = BrainProviders.SaveEndpoint(prefs, null, "Second", "http://127.0.0.1:1234/v1", "sk-second", Seal, out problem);
        string missingId = BrainProviders.SaveEndpoint(prefs, "missing-id", "Ghost", "https://ghost.example", "sk-ghost", Seal, out problem);
        string missingProblem = problem;
        string dupNew = BrainProviders.SaveEndpoint(prefs, null, "Dup", "http://127.0.0.1:1234/v1", null, Seal, out problem);
        string dupNewProblem = problem;
        string dupEdit = BrainProviders.SaveEndpoint(prefs, epId, "Cross Dup", "http://127.0.0.1:1234", null, Seal, out problem);
        string dupEditProblem = problem;
        Check("windows SaveEndpoint rejects nonexistent edit id and duplicate normalized address",
            secondId != null && missingId == null && missingProblem == "Pick a provider first."
            && dupNew == null && dupNewProblem == "You already have that provider."
            && dupEdit == null && dupEditProblem == "You already have that provider."
            && prefs.ProviderEndpoints.Length == 2
            && BrainProviders.EndpointFor(prefs, epId).Address == "http://localhost:1234",
            "missing=" + (missingProblem ?? "null") + " dupNew=" + (dupNewProblem ?? "null") + " dupEdit=" + (dupEditProblem ?? "null"));
    }

    private static void TestCloudAndPlanSlotCompatibility()
    {
        Preferences prefs = new Preferences();
        BrainProviders.SetKey(prefs, "openai", "sk-openai-202", 2, Seal, Unseal);
        BrainProviders.RememberModel(prefs, "openai", "gpt-5", 2);
        Cloud openAiRemote = new Cloud("sk-openai-202", "gpt-5");

        BrainProviders.SetKey(prefs, "claude-plan", Plans.ClaudeKey, 2, Seal, Unseal);
        BrainProviders.RememberModel(prefs, "claude-plan", "sonnet", 2);
        Cloud claudeRemote = new Cloud(Plans.ClaudeKey, "sonnet");

        bool onClaude = prefs.PlanPicked
            && Unseal(prefs.PaidKey) == "sk-openai-202"
            && Unseal(prefs.PaidPlan) == Plans.ClaudeKey
            && BrainProviders.ActiveProviderId(prefs, claudeRemote, null, Unseal) == "claude-plan"
            && BrainProviders.CapabilityLabel(prefs, claudeRemote, null) == "Plan"
            && BrainProviders.ResolveSheetSelection("claude-plan", "claude-plan", null, false, prefs) == "claude-plan";

        BrainProviders.SetKey(prefs, "openai", BrainProviders.KeyFor(prefs, "openai", Unseal), 2, Seal, Unseal);
        bool backToOpenAi = !prefs.PlanPicked
            && Unseal(prefs.PaidKey) == "sk-openai-202"
            && Unseal(prefs.PaidPlan) == Plans.ClaudeKey
            && BrainProviders.CloudModelFor(prefs, "openai", 2) == "gpt-5"
            && BrainProviders.CloudModelFor(prefs, "claude-plan", 2) == "sonnet"
            && BrainProviders.ActiveProviderId(prefs, openAiRemote, null, Unseal) == "openai"
            && BrainProviders.CapabilityLabel(prefs, openAiRemote, null) == "Paid";

        BrainProviders.SetKey(prefs, "chatgpt-plan", Plans.CodexKey, 2, Seal, Unseal);
        Cloud codexRemote = new Cloud(Plans.CodexKey, "default");
        bool onCodex = prefs.PlanPicked
            && Unseal(prefs.PaidKey) == "sk-openai-202"
            && Unseal(prefs.PaidPlan) == Plans.CodexKey
            && BrainProviders.ActiveProviderId(prefs, codexRemote, null, Unseal) == "chatgpt-plan"
            && BrainProviders.CapabilityLabel(prefs, codexRemote, null) == "Plan";

        Check("windows BrainProviders switches between cloud API key and Claude/ChatGPT plans preserving PaidKey, PaidPlan, models, and sheet badges",
            onClaude && backToOpenAi && onCodex,
            "onClaude=" + onClaude + " backToOpenAi=" + backToOpenAi + " onCodex=" + onCodex);
    }
}
