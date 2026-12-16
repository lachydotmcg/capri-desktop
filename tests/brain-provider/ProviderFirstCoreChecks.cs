using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using CapriDesktop;

internal static class ProviderFirstCoreChecks
{
    private static int failures;

    private static void Check(string name, bool ok, string detail = null)
    {
        Console.WriteLine("{0} {1}{2}", ok ? "PASS" : "FAIL", name, ok || string.IsNullOrEmpty(detail) ? "" : " [" + detail + "]");
        if (!ok) failures++;
    }

    private static void SetField(Pet pet, string name, object value)
    {
        FieldInfo field = typeof(Pet).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (field == null) throw new InvalidOperationException("Missing Pet field: " + name);
        field.SetValue(pet, value);
    }

    private static Pet MakePet(Func<Settings, string, Pet> makeFixture, Settings saved, string dir)
    {
        Pet pet = makeFixture(saved, dir);
        if (typeof(Pet).GetField("ownedVoice", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(pet) == null)
        {
            SetField(pet, "ownedVoice", new OwnedSpeaker());
        }
        return pet;
    }

    private static string ReadTrimmed(string path)
    {
        return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
    }

    private static void WriteSecretFile(string path, string text)
    {
        if (text == null) { if (File.Exists(path)) File.Delete(path); return; }
        File.WriteAllText(path, text);
    }

    internal static int Run(string root, Func<Settings, string, Pet> makeFixture)
    {
        failures = 0;
        TestCapabilityLabels(root, makeFixture);
        TestPerProviderKeysAndSwitching(root, makeFixture);
        TestKeysInCollectsInactiveCloudKeys(root, makeFixture);
        TestDualModeGoogleAndOpenRouter(root, makeFixture);
        TestNoAiClearingAndZeroStartupWrites(root, makeFixture);
        return failures;
    }

    private static void TestCapabilityLabels(string root, Func<Settings, string, Pet> makeFixture)
    {
        string dir = Path.Combine(root, "pf-labels-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string previous = CapriDesktop.Program.Smoke;
        CapriDesktop.Program.Smoke = dir;
        try
        {
            string py = Path.Combine(dir, "python");
            File.WriteAllText(py, "");
            Pet pet = MakePet(makeFixture, new Settings
            {
                Model = "qwen3:8b",
                PlanPython = py,
                PlanAccounts = Path.Combine(dir, "accounts"),
                PlanModel = "gpt-5.3-codex"
            }, dir);

            pet.SelectLocalBrain();
            Check("capability label Local when Ollama/local active",
                pet.MainframeBrainKindLabel == "Local" && pet.MainframeBrainProviderId == "local",
                "got=" + (pet.MainframeBrainKindLabel ?? "null") + " id=" + pet.MainframeBrainProviderId);

            pet.UseCloud("nvapi-label-free-1234", "meta/llama-3.3-70b-instruct", new List<string> { "meta/llama-3.3-70b-instruct" }, 1);
            Check("capability label Free for medium tier cloud",
                pet.MainframeBrainKindLabel == "Free" && pet.MainframeBrainProviderId == "nvidia",
                "got=" + (pet.MainframeBrainKindLabel ?? "null") + " id=" + pet.MainframeBrainProviderId);

            pet.UseCloud("sk-openai-label-1234", "gpt-4o-mini", new List<string> { "gpt-4o-mini" }, 2);
            Check("capability label Paid for paid tier cloud",
                pet.MainframeBrainKindLabel == "Paid" && pet.MainframeBrainProviderId == "openai",
                "got=" + (pet.MainframeBrainKindLabel ?? "null") + " id=" + pet.MainframeBrainProviderId);

            pet.SelectLocalBrain();
            pet.Brain.SetServer("http://127.0.0.1:1234", null);
            Check("capability label Your server for local server",
                pet.MainframeBrainKindLabel == "Your server" && pet.MainframeBrainProviderId == "new-custom",
                "got=" + (pet.MainframeBrainKindLabel ?? "null") + " id=" + pet.MainframeBrainProviderId);

            pet.SelectPlanBrain();
            Check("capability label Plan when retained ChatGPT plan active",
                pet.MainframeBrainKindLabel == "Plan" && pet.MainframeBrainProviderId == "chatgpt-plan",
                "got=" + (pet.MainframeBrainKindLabel ?? "null") + " id=" + pet.MainframeBrainProviderId);

            pet.SetNoAi(true);
            Check("capability label No AI overrides active state",
                pet.MainframeBrainKindLabel == "No AI" && pet.MainframeBrainProviderId == "no-ai",
                "got=" + (pet.MainframeBrainKindLabel ?? "null") + " id=" + pet.MainframeBrainProviderId);
        }
        finally
        {
            CapriDesktop.Program.Smoke = previous;
        }
    }

    private static void TestPerProviderKeysAndSwitching(string root, Func<Settings, string, Pet> makeFixture)
    {
        string dir = Path.Combine(root, "pf-keys-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string previous = CapriDesktop.Program.Smoke;
        CapriDesktop.Program.Smoke = dir;
        try
        {
            string freeTierPath = Path.Combine(dir, "brain-free-key");
            string paidTierPath = Path.Combine(dir, "brain-paid-key");
            string activeKeyPath = Path.Combine(dir, "brain-key");
            string nvidiaPath = Path.Combine(dir, "brain-nvidia-key");
            string googlePath = Path.Combine(dir, "brain-google-key");
            string openaiPath = Path.Combine(dir, "brain-openai-key");
            string anthropicPath = Path.Combine(dir, "brain-anthropic-key");

            WriteSecretFile(freeTierPath, "nvapi-legacy-free-1111");
            WriteSecretFile(paidTierPath, "sk-ant-legacy-paid-2222");

            Pet legacy = MakePet(makeFixture, new Settings(), dir);
            Check("legacy ReadProviderKey falls back to matching tier file without writing",
                legacy.ReadProviderKey("nvidia") == "nvapi-legacy-free-1111"
                && legacy.ReadProviderKey("anthropic") == "sk-ant-legacy-paid-2222"
                && legacy.ReadProviderKey("google") == null
                && !File.Exists(nvidiaPath)
                && !File.Exists(anthropicPath),
                "nvidia=" + (legacy.ReadProviderKey("nvidia") ?? "null")
                + " anthropic=" + (legacy.ReadProviderKey("anthropic") ?? "null"));

            WriteSecretFile(freeTierPath, null);
            WriteSecretFile(paidTierPath, null);

            Pet pet = MakePet(makeFixture, new Settings(), dir);
            pet.UseCloud("nvapi-switch-1111", "meta/llama-3.3-70b-instruct", new List<string> { "meta/llama-3.3-70b-instruct" }, 1);
            Check("nvidia UseCloud writes brain-nvidia-key and mirrors legacy slots",
                ReadTrimmed(nvidiaPath) == "nvapi-switch-1111"
                && ReadTrimmed(freeTierPath) == "nvapi-switch-1111"
                && ReadTrimmed(activeKeyPath) == "nvapi-switch-1111",
                "nv=" + (ReadTrimmed(nvidiaPath) ?? "null") + " free=" + (ReadTrimmed(freeTierPath) ?? "null"));

            pet.UseCloud("AIza-switch-2222", "gemini-2.5-flash", new List<string> { "gemini-2.5-flash" }, 1);
            Check("google UseCloud preserves brain-nvidia-key while updating brain-google-key",
                ReadTrimmed(nvidiaPath) == "nvapi-switch-1111"
                && ReadTrimmed(googlePath) == "AIza-switch-2222"
                && ReadTrimmed(freeTierPath) == "AIza-switch-2222",
                "nv=" + (ReadTrimmed(nvidiaPath) ?? "null") + " gg=" + (ReadTrimmed(googlePath) ?? "null"));

            pet.SelectCloudProvider("nvidia");
            Check("switching back nvidia -> google -> nvidia restores nvidia key, model, and mirrors tier slot",
                pet.Brain.Remote?.Kind == "nvidia"
                && pet.Brain.Remote?.Key == "nvapi-switch-1111"
                && pet.Brain.Model == "meta/llama-3.3-70b-instruct"
                && pet.MainframeTier == 1
                && pet.Saved.BrainProvider == "nvidia"
                && pet.Saved.FreeModel == "meta/llama-3.3-70b-instruct"
                && Pet.ProviderModel(pet.Saved, "nvidia", 1) == "meta/llama-3.3-70b-instruct"
                && Pet.ProviderModel(pet.Saved, "google", 1) == "gemini-2.5-flash"
                && ReadTrimmed(freeTierPath) == "nvapi-switch-1111"
                && ReadTrimmed(activeKeyPath) == "nvapi-switch-1111"
                && ReadTrimmed(googlePath) == "AIza-switch-2222",
                "kind=" + (pet.Brain.Remote?.Kind ?? "null") + " model=" + (pet.Brain.Model ?? "null"));

            pet.UseCloud("sk-openai-3333", "gpt-4o-mini", new List<string> { "gpt-4o-mini" }, 2);
            pet.UseCloud("sk-ant-4444", "claude-haiku-4-5", new List<string> { "claude-haiku-4-5" }, 2);
            pet.SelectCloudProvider("openai");
            Check("switching openai -> anthropic -> openai restores openai paid key & model and preserves anthropic",
                pet.Brain.Remote?.Kind == "openai"
                && pet.Brain.Remote?.Key == "sk-openai-3333"
                && pet.Brain.Model == "gpt-4o-mini"
                && pet.MainframeTier == 2
                && pet.Saved.BrainProvider == "openai"
                && pet.Saved.PaidModel == "gpt-4o-mini"
                && ReadTrimmed(paidTierPath) == "sk-openai-3333"
                && ReadTrimmed(openaiPath) == "sk-openai-3333"
                && ReadTrimmed(anthropicPath) == "sk-ant-4444"
                && Pet.ProviderModel(pet.Saved, "anthropic", 2) == "claude-haiku-4-5",
                "kind=" + (pet.Brain.Remote?.Kind ?? "null") + " model=" + (pet.Brain.Model ?? "null"));

            pet.SelectCloudProvider("nvidia");
            WriteSecretFile(freeTierPath, "nvapi-switch-1111");
            pet.ForgetCloudProvider("google");
            Check("ForgetCloudProvider(inactive google) removes brain-google-key and preserves active nvidia free key",
                !File.Exists(googlePath)
                && ReadTrimmed(nvidiaPath) == "nvapi-switch-1111"
                && ReadTrimmed(freeTierPath) == "nvapi-switch-1111"
                && pet.Brain.Remote?.Kind == "nvidia"
                && pet.Brain.Remote?.Key == "nvapi-switch-1111",
                "gg=" + (ReadTrimmed(googlePath) ?? "null") + " free=" + (ReadTrimmed(freeTierPath) ?? "null"));

            pet.UseCloud("AIza-legacy-5555", "gemini-2.5-flash", new List<string> { "gemini-2.5-flash" }, 1);
            pet.SelectCloudProvider("openai");
            pet.ForgetCloudProvider("google");
            Check("ForgetCloudProvider(google) clears legacy free tier slot when it held google while keeping active paid openai",
                !File.Exists(googlePath)
                && !File.Exists(freeTierPath)
                && pet.Brain.Remote?.Kind == "openai"
                && ReadTrimmed(paidTierPath) == "sk-openai-3333"
                && ReadTrimmed(activeKeyPath) == "sk-openai-3333",
                "free=" + (ReadTrimmed(freeTierPath) ?? "null") + " active=" + (pet.Brain.Remote?.Kind ?? "null"));

            pet.ForgetCloudProvider("openai");
            Check("ForgetCloudProvider(active openai) clears active brain, paid slot, and brain-key",
                !File.Exists(openaiPath)
                && !File.Exists(paidTierPath)
                && !File.Exists(activeKeyPath)
                && pet.Brain.Remote == null
                && pet.Brain.Model == null
                && pet.Saved.CloudModel == null
                && ReadTrimmed(anthropicPath) == "sk-ant-4444",
                "remote=" + (pet.Brain.Remote?.Kind ?? "null") + " paid=" + (ReadTrimmed(paidTierPath) ?? "null"));

            pet.SelectCloudProvider("anthropic");
            pet.MainframeForgetBrain();
            Check("MainframeForgetBrain clears brain-anthropic-key as well as legacy tier and brain-key",
                !File.Exists(anthropicPath)
                && !File.Exists(paidTierPath)
                && !File.Exists(activeKeyPath)
                && pet.Brain.Remote == null
                && pet.MainframeTier == 2,
                "ant=" + (ReadTrimmed(anthropicPath) ?? "null") + " tier=" + pet.MainframeTier);
        }
        finally
        {
            CapriDesktop.Program.Smoke = previous;
        }
    }

    private static void TestKeysInCollectsInactiveCloudKeys(string root, Func<Settings, string, Pet> makeFixture)
    {
        string dir = Path.Combine(root, "pf-keysin-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string previous = CapriDesktop.Program.Smoke;
        CapriDesktop.Program.Smoke = dir;
        try
        {
            Pet pet = MakePet(makeFixture, new Settings(), dir);
            pet.UseCloud("AIza-inactive-shard-1", "gemini-2.5-flash", new List<string> { "gemini-2.5-flash" }, 1);
            pet.UseCloud("sk-ant-inactive-shard-2", "claude-haiku-4-5", new List<string> { "claude-haiku-4-5" }, 2);
            pet.UseCloud("nvapi-active-shard-3", "meta/llama-3.3-70b-instruct", new List<string> { "meta/llama-3.3-70b-instruct" }, 1);
            WriteSecretFile(Path.Combine(dir, "brain-custom-ep1-key"), "custom-ep1-secret-4");
            List<string> collected = Pet.TestKeysIn(dir);
            Check("Pet.KeysIn collects inactive brain-<kind>-key files alongside legacy and custom keys",
                File.Exists(Path.Combine(dir, "brain-google-key"))
                && File.Exists(Path.Combine(dir, "brain-anthropic-key"))
                && collected.Contains("AIza-inactive-shard-1")
                && collected.Contains("sk-ant-inactive-shard-2")
                && collected.Contains("nvapi-active-shard-3")
                && collected.Contains("custom-ep1-secret-4"),
                "count=" + collected.Count
                + " googleFile=" + File.Exists(Path.Combine(dir, "brain-google-key"))
                + " googleIn=" + collected.Contains("AIza-inactive-shard-1")
                + " antIn=" + collected.Contains("sk-ant-inactive-shard-2"));
        }
        finally
        {
            CapriDesktop.Program.Smoke = previous;
        }
    }

    private static void TestDualModeGoogleAndOpenRouter(string root, Func<Settings, string, Pet> makeFixture)
    {
        string dir = Path.Combine(root, "pf-dual-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string previous = CapriDesktop.Program.Smoke;
        CapriDesktop.Program.Smoke = dir;
        try
        {
            Pet pet = MakePet(makeFixture, new Settings(), dir);
            pet.UseCloud("sk-or-dual-1234", "openai/gpt-4o", new List<string> { "openai/gpt-4o", "meta-llama/llama-3.3-70b:free" }, 2);
            Check("openrouter Paid mode sets tier 2 and PaidModel",
                pet.MainframeTier == 2
                && pet.MainframeBrainKindLabel == "Paid"
                && pet.Saved.PaidModel == "openai/gpt-4o"
                && Pet.ProviderModel(pet.Saved, "openrouter", 2) == "openai/gpt-4o",
                "tier=" + pet.MainframeTier + " paid=" + (pet.Saved.PaidModel ?? "null"));

            pet.SelectCloudProvider("openrouter", 1);
            Check("openrouter Free switch enforces tier 1 and never leaks remembered tier 2 paid model",
                pet.MainframeTier == 1
                && pet.MainframeBrainKindLabel == "Free"
                && pet.Brain.Remote?.Kind == "openrouter"
                && pet.Brain.Remote?.Key == "sk-or-dual-1234"
                && pet.Brain.Model == null
                && pet.Saved.CloudModel == null
                && pet.Saved.FreeModel == null
                && pet.Saved.PaidModel == "openai/gpt-4o"
                && Pet.ProviderModel(pet.Saved, "openrouter", 2) == "openai/gpt-4o",
                "model=" + (pet.Brain.Model ?? "null") + " free=" + (pet.Saved.FreeModel ?? "null"));

            Pet.RememberProviderModel(pet.Saved, "openrouter", "openai/gpt-4o", 1);
            pet.SelectCloudProvider("openrouter", 2);
            pet.SelectCloudProvider("openrouter", 1);
            string freeOnly = Pet.KeyModel(pet.Saved, "openrouter", new List<string> { "meta-llama/llama-3.3-70b:free" }, 1);
            Check("SelectCloudProvider(openrouter, 1) and filtered tier 1 KeyModel never accept non-:free paid model",
                pet.Brain.Model == null && pet.Saved.FreeModel == null && freeOnly == "meta-llama/llama-3.3-70b:free",
                "model=" + (pet.Brain.Model ?? "null") + " freeOnly=" + (freeOnly ?? "null"));

            pet.PickCloud("meta-llama/llama-3.3-70b:free");
            Check("openrouter Free PickCloud saves tier 1 :free model separately from tier 2",
                pet.Brain.Model == "meta-llama/llama-3.3-70b:free"
                && pet.Saved.FreeModel == "meta-llama/llama-3.3-70b:free"
                && pet.Saved.PaidModel == "openai/gpt-4o"
                && Pet.ProviderModel(pet.Saved, "openrouter", 1) == "meta-llama/llama-3.3-70b:free"
                && Pet.ProviderModel(pet.Saved, "openrouter", 2) == "openai/gpt-4o",
                "free=" + (pet.Saved.FreeModel ?? "null") + " paid=" + (pet.Saved.PaidModel ?? "null"));

            pet.SelectCloudProvider("openrouter", 2);
            Check("openrouter Paid switch restores tier 2 paid model",
                pet.MainframeTier == 2
                && pet.MainframeBrainKindLabel == "Paid"
                && pet.Brain.Model == "openai/gpt-4o"
                && pet.Saved.PaidModel == "openai/gpt-4o",
                "tier=" + pet.MainframeTier + " model=" + (pet.Brain.Model ?? "null"));

            pet.SelectCloudProvider("openrouter");
            Check("SelectCloudProvider(openrouter) keeps Paid active when already on openrouter Paid",
                pet.MainframeTier == 2 && pet.Brain.Model == "openai/gpt-4o",
                "tier=" + pet.MainframeTier);

            pet.SelectLocalBrain();
            pet.SelectCloudProvider("openrouter");
            Check("SelectCloudProvider(openrouter) defaults to Free when coming from another provider",
                pet.MainframeTier == 1
                && pet.MainframeBrainKindLabel == "Free"
                && pet.Brain.Model == "meta-llama/llama-3.3-70b:free",
                "tier=" + pet.MainframeTier + " model=" + (pet.Brain.Model ?? "null"));

            pet.UseCloud("AIza-dual-5678", "gemini-2.5-flash", new List<string> { "gemini-2.5-flash", "gemini-2.5-pro" }, 1);
            pet.SelectCloudProvider("google", 2);
            pet.PickCloud("gemini-2.5-pro");
            pet.SelectCloudProvider("google", 1);
            bool googleFreeOk = pet.MainframeTier == 1 && pet.MainframeBrainKindLabel == "Free" && pet.Brain.Model == "gemini-2.5-flash" && pet.Saved.FreeModel == "gemini-2.5-flash";
            pet.SelectCloudProvider("google", 2);
            bool googlePaidOk = pet.MainframeTier == 2 && pet.MainframeBrainKindLabel == "Paid" && pet.Brain.Model == "gemini-2.5-pro" && pet.Saved.PaidModel == "gemini-2.5-pro";
            Check("google dual-mode Free/Paid preserves tier-specific models and syncs tier slots",
                googleFreeOk && googlePaidOk
                && Pet.ProviderModel(pet.Saved, "google", 1) == "gemini-2.5-flash"
                && Pet.ProviderModel(pet.Saved, "google", 2) == "gemini-2.5-pro",
                "freeOk=" + googleFreeOk + " paidOk=" + googlePaidOk);
        }
        finally
        {
            CapriDesktop.Program.Smoke = previous;
        }
    }

    private static void TestNoAiClearingAndZeroStartupWrites(string root, Func<Settings, string, Pet> makeFixture)
    {
        string dir = Path.Combine(root, "pf-noai-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string previous = CapriDesktop.Program.Smoke;
        try
        {
            string startupDir = Path.Combine(dir, "startup");
            Directory.CreateDirectory(startupDir);
            CapriDesktop.Program.Smoke = null;
            WriteSecretFile(Path.Combine(startupDir, "brain-free-key"), "nvapi-startup-9999");
            Pet startupPet = MakePet(makeFixture, new Settings { BrainTier = 1, BrainProvider = "nvidia" }, startupDir);
            startupPet.TestRestoreBrainTier();
            string startupKey = startupPet.ReadProviderKey("nvidia");
            Check("startup RestoreBrainTier and ReadProviderKey write zero files",
                startupKey == "nvapi-startup-9999"
                && !File.Exists(Path.Combine(startupDir, "cross.json"))
                && !File.Exists(Path.Combine(startupDir, "cross-new.json"))
                && !File.Exists(Path.Combine(startupDir, "brain-nvidia-key")),
                "crossExists=" + File.Exists(Path.Combine(startupDir, "cross.json")));

            CapriDesktop.Program.Smoke = dir;
            string py = Path.Combine(dir, "python");
            File.WriteAllText(py, "");
            Pet pet = MakePet(makeFixture, new Settings
            {
                Model = "qwen3:8b",
                PlanPython = py,
                PlanAccounts = Path.Combine(dir, "accounts"),
                PlanModel = "gpt-5.3-codex",
                ProviderEndpoints = new[]
                {
                    new ProviderEndpoint { Id = "ep1", Name = "My Endpoint", Address = "http://127.0.0.1:8080" }
                }
            }, dir);
            pet.UseCloud("nvapi-noai-1234", "meta/llama-3.3-70b-instruct", new List<string> { "meta/llama-3.3-70b-instruct" }, 1);

            pet.SetNoAi(true);
            Check("No AI active keeps RemoteBrainProvider null",
                pet.MainframeNoAi && Brain.Off && pet.MainframeBrainKindLabel == "No AI" && pet.TestRemoteBrainProvider() == null,
                "remote=" + (pet.TestRemoteBrainProvider() ?? "null"));

            pet.SelectLocalBrain();
            Check("SelectLocalBrain clears NoAi/Brain.Off and activates Local",
                !pet.MainframeNoAi && !Brain.Off && pet.MainframeTier == 0 && pet.Brain.Remote == null && pet.Brain.Server == null && pet.MainframeBrainKindLabel == "Local" && pet.TestRemoteBrainProvider() == null,
                "noAi=" + pet.MainframeNoAi + " label=" + pet.MainframeBrainKindLabel);

            pet.SetNoAi(true);
            pet.SelectCloudProvider("nvidia");
            Check("SelectCloudProvider clears NoAi/Brain.Off and activates nvidia",
                !pet.MainframeNoAi && !Brain.Off && pet.Brain.Remote?.Kind == "nvidia" && pet.MainframeBrainKindLabel == "Free" && pet.TestRemoteBrainProvider() == "nvidia",
                "noAi=" + pet.MainframeNoAi + " remote=" + (pet.TestRemoteBrainProvider() ?? "null"));

            pet.SetNoAi(true);
            bool usedEndpoint = pet.UseEndpoint("ep1", "llama-local");
            Check("UseEndpoint clears NoAi/Brain.Off and activates Your server",
                usedEndpoint && !pet.MainframeNoAi && !Brain.Off && pet.MainframeBrainKindLabel == "Your server" && pet.TestRemoteBrainProvider() == "custom:ep1",
                "used=" + usedEndpoint + " noAi=" + pet.MainframeNoAi + " remote=" + (pet.TestRemoteBrainProvider() ?? "null"));

            pet.Brain.SetServer("http://127.0.0.1:1234", null);
            pet.Saved.BrainServer = "http://127.0.0.1:1234";
            pet.SetNoAi(true);
            pet.SelectPlanBrain();
            Check("SelectPlanBrain clears NoAi/Brain.Off/BrainServer and activates Plan",
                !pet.MainframeNoAi && !Brain.Off && pet.Brain.Provider != null && pet.Brain.Server == null && pet.Saved.BrainServer == null && pet.MainframeBrainKindLabel == "Plan" && pet.TestRemoteBrainProvider() == "chatgpt-plan",
                "noAi=" + pet.MainframeNoAi + " server=" + (pet.Brain.Server ?? "null") + " savedServer=" + (pet.Saved.BrainServer ?? "null") + " label=" + pet.MainframeBrainKindLabel + " remote=" + (pet.TestRemoteBrainProvider() ?? "null"));

            pet.Brain.SetServer("http://127.0.0.1:1234", null);
            pet.Saved.BrainServer = "http://127.0.0.1:1234";
            pet.SetNoAi(true);
            pet.SelectPlanBrain(ClaudePlanBrain.Kind);
            string claudeRemoteState = (string)typeof(Pet).GetMethod("RemoteBrainState", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null).Invoke(pet, null);
            Check("SelectPlanBrain(claudecode) activates Claude plan and sets claude-plan remote provider",
                !pet.MainframeNoAi && !Brain.Off && pet.Brain.Provider is ClaudePlanBrain && pet.Brain.Server == null && pet.Saved.BrainServer == null && pet.MainframeBrainKindLabel == "Plan" && pet.MainframeBrainProviderId == ClaudePlanBrain.ProviderId && pet.TestRemoteBrainProvider() == ClaudePlanBrain.ProviderId && claudeRemoteState.Contains("\"provider\":\"claude-plan\""),
                "noAi=" + pet.MainframeNoAi + " server=" + (pet.Brain.Server ?? "null") + " savedServer=" + (pet.Saved.BrainServer ?? "null") + " label=" + pet.MainframeBrainKindLabel + " id=" + (pet.MainframeBrainProviderId ?? "null") + " remote=" + (pet.TestRemoteBrainProvider() ?? "null") + " state=" + claudeRemoteState);

            pet.SelectLocalBrain();
            pet.Brain.SetServer("http://127.0.0.1:1234", null);
            pet.SelectCloudProvider("google", 1);
            Check("RemoteBrainProvider returns null on pending cloud tier even with server configured",
                pet.Brain.Remote == null && pet.MainframeTier == 1 && pet.TestRemoteBrainProvider() == null && pet.MainframeBrainProviderId == "google",
                "remote=" + (pet.TestRemoteBrainProvider() ?? "null"));

            pet.MainframeForgetBrain();
            Check("MainframeBrainProviderId is null when cloud tier has no selected provider",
                pet.Brain.Remote == null && pet.MainframeTier == 1 && pet.MainframeBrainProviderId == null,
                "id=" + (pet.MainframeBrainProviderId ?? "null"));
        }
        finally
        {
            CapriDesktop.Program.Smoke = previous;
        }
    }
}
