using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        internal void CheckBrainTier(int expected)
        {
            string expectedLabel = expected == 0 ? "Local" : expected == 1 ? "Free" : "Paid";
            if (brainKind.Text != expectedLabel)
                throw new Exception("The saved brain tier did not show capability label " + expectedLabel + " (got " + brainKind.Text + ").");
        }

        internal void TypeBrainKey(string key)
        {
            string kind = Cloud.KindOf((key ?? "").Trim());
            if (!BrainSheetOpen) OpenBrain(kind ?? "nvidia");
            else if (kind != null && BrainProviders.ValidCloudKind(kind)) SelectSheetProvider(kind);
            TypeSheetKey(key);
        }

        internal void PressBrainConnect()
        {
            if (!BrainSheetOpen) OpenBrain();
            PressSheetButton("Connect");
        }

        internal void CheckMediumPanel(List<string> checks, string output, string name)
        {
            ShowSettings(false);
            foreach (int percent in new[] { 100, 150, 200 })
            {
                LayoutScale(96, 100);
                SizeMainframe(percent);
                string crowded = TextFits() ?? Overlap();
                if (!TiersFit || crowded != null) throw new Exception("The BRAIN card does not fit at " + percent + "%: " + (crowded ?? TiersProblem));
                OpenBrain();
                try
                {
                    if (brainSheet != null && !brainSheet.IsDisposed)
                    {
                        string sheetProblem = brainSheet.Crowded();
                        if (sheetProblem != null) throw new Exception("The Change her brain sheet does not fit at " + percent + "%: " + sheetProblem);
                    }
                }
                finally { CloseBrain(); }
                if (percent == 200) continue;
                Directory.CreateDirectory(output);
                using (Bitmap panel = new Bitmap(Width, Height))
                {
                    DrawToBitmap(panel, new Rectangle(Point.Empty, Size));
                    DrawRims(panel);
                    using (Bitmap brain = panel.Clone(new Rectangle(0, 0, Width, voiceHead.Top), panel.PixelFormat))
                        brain.Save(Path.Combine(output, name + "-" + percent + ".png"), ImageFormat.Png);
                }
            }
            checks.Add("PASS " + name + " BRAIN card and Change her brain sheet fit at 100%, 150% and 200%; 100% and 150% previews saved");
        }
    }

    internal partial class Companion
    {
        [DataContract]
        private sealed class BrainSettings0710
        {
            [DataMember] public int Tier;
            [DataMember] public bool Tiered;
            [DataMember] public string NvidiaKey;
            [DataMember] public string NvidiaModel;
            [DataMember] public string PaidKey;
            [DataMember] public string PaidModel;
            [DataMember] public string TextKey;
            [DataMember] public string TextModel;
            [DataMember] public string Model;
            [DataMember] public bool NvidiaGlm = true;
        }

        private void SmokeMedium(List<string> checks, string output)
        {
            Preferences wasPreferences = preferences;
            Cloud wasRemote = brain.Remote;
            Engine wasLocal = brain.Local;
            string wasModel = brain.Model;
            List<string> wasModels = cloudModels;
            Func<string, string> wasThink = Think;
            bool wasFinding = finding, wasSettings = mainframe.SettingsShown;
            string wasNvidia = Brain.Nvidia, wasGoogle = Brain.Google, wasRouter = Brain.OpenRouter, wasOpenAi = Brain.OpenAi, wasAnthropic = Brain.Anthropic, wasDeepSeek = Brain.DeepSeek;
            int wasSize = preferences.MainframeSize;
            bool mainframeShownWas = mainframe.Visible;
            FormWindowState mainframeStateWas = mainframe.WindowState;
            List<TcpListener> servers = new List<TcpListener>();
            Func<string, List<string>, string> serve = delegate(string catalog, List<string> asked)
            {
                TcpListener server;
                string address = FakeServer(new[] { catalog }, asked, out server);
                servers.Add(server);
                return address;
            };
            string nvidiaCatalog = "{\"data\":[{\"id\":\"nvidia/nemotron-3.5-super-vl-120b-a12b\"},{\"id\":\"openai/gpt-oss-20b\"}]}";
            string googleCatalog = "{\"data\":[{\"id\":\"gemini-90-pro\"},{\"id\":\"gemini-89-flash-lite\"},{\"id\":\"gemini-90-flash\"},{\"id\":\"gemini-91-flash-preview\"}]}";
            string routerCatalog = "{\"data\":[{\"id\":\"paid/vision\",\"architecture\":{\"input_modalities\":[\"text\",\"image\"],\"output_modalities\":[\"text\"]},\"supported_parameters\":[\"tools\"]},{\"id\":\"a/text:free\"},{\"id\":\"z/vision:free\",\"architecture\":{\"input_modalities\":[\"text\",\"image\"],\"output_modalities\":[\"text\"]},\"supported_parameters\":[\"tools\"]}]}";
            try
            {
                Think = delegate { return "Connected."; };
                finding = true;
                mainframe.Restore();
                mainframe.ShowSettings(false);
                foreach (bool split in new[] { true, false })
                {
                    string[] keys = { "nvapi-medium-migration", "AIza-medium-migration", "sk-or-medium-migration", "sk-proj-medium-migration", null };
                    string[] models = { "meta/llama-3.2-11b-vision-instruct", "gemini-90-pro", "paid/vision", "gpt-90-mini", null };
                    for (int i = 0; i < keys.Length; i++)
                    {
                        int expected = i == 0 ? 1 : i == 4 ? 0 : 2;
                        BrainSettings0710 old = new BrainSettings0710 { Tier = expected, Tiered = split, Model = "gemma4:e4b", TextKey = keys[i] == null ? null : Voice.Protect(keys[i]), TextModel = models[i] };
                        if (split)
                        {
                            old.NvidiaKey = Voice.Protect(i == 0 ? keys[i] : "nvapi-medium-inactive");
                            old.NvidiaModel = i == 0 ? models[i] : "openai/gpt-oss-20b";
                            old.PaidKey = Voice.Protect(expected == 2 ? keys[i] : "sk-proj-medium-inactive");
                            old.PaidModel = expected == 2 ? models[i] : "gpt-90-mini";
                        }
                        using (MemoryStream json = new MemoryStream())
                        {
                            new DataContractJsonSerializer(typeof(BrainSettings0710)).WriteObject(json, old);
                            json.Position = 0;
                            preferences = (Preferences)new DataContractJsonSerializer(typeof(Preferences)).ReadObject(json);
                        }
                        SplitKeys();
                        brain.Remote = TierCloud();
                        ShowTiers();
                        mainframe.CheckBrainTier(expected);
                        if (preferences.Tier != expected || expected == 0 && (brain.Remote != null || preferences.Model != old.Model) || expected != 0 && (brain.Remote == null || brain.Remote.Key != keys[i] || brain.Remote.Model != models[i]))
                            throw new Exception("A 0.7.10 brain setup changed its tier, key, model or badge.");
                        Mirror();
                        SavePreferences();
                        Preferences reloaded = LoadPreferences();
                        if (reloaded.Tier != expected || Voice.Unprotect(reloaded.TextKey) != keys[i] || reloaded.TextModel != models[i]) throw new Exception("The active key mirror did not survive saving.");
                        using (MemoryStream json = new MemoryStream())
                        {
                            new DataContractJsonSerializer(typeof(Preferences)).WriteObject(json, preferences);
                            string protectedJson = Encoding.UTF8.GetString(json.ToArray());
                            foreach (string key in keys) if (key != null && protectedJson.Contains(key)) throw new Exception("Settings exposed an unprotected test key.");
                            json.Position = 0;
                            BrainSettings0710 older = (BrainSettings0710)new DataContractJsonSerializer(typeof(BrainSettings0710)).ReadObject(json);
                            if (older.Tier != expected || older.NvidiaKey != preferences.NvidiaKey || older.NvidiaModel != preferences.NvidiaModel || older.PaidKey != preferences.PaidKey || older.PaidModel != preferences.PaidModel || older.TextKey != preferences.TextKey || older.TextModel != preferences.TextModel)
                                throw new Exception("An older version could not read the saved brain slots and mirror.");
                        }
                        if (split && (preferences.NvidiaKey != old.NvidiaKey || preferences.NvidiaModel != old.NvidiaModel || preferences.PaidKey != old.PaidKey || preferences.PaidModel != old.PaidModel)) throw new Exception("Migration changed an active or inactive slot.");
                    }
                }
                checks.Add("PASS 0.7.10 migration and downgrade: NVIDIA keeps tier 1, Google/OpenRouter/OpenAI keep tier 2 and paid models, Local keeps tier 0 and its local model; badges, encrypted active/inactive slots and JSON names survive saving");

                preferences = new Preferences { Tiered = true, NvidiaGlm = true, Tier = 1, Silent = true, PaidKey = Voice.Protect("sk-proj-medium-kept"), PaidModel = "gpt-90-mini" };
                brain.Remote = null;
                brain.Local = null;
                cloudModels = null;
                ShowTiers();
                mainframe.OpenBrain("nvidia");
                string keptPaid = preferences.PaidKey;
                foreach (string key in new[] { "nvapi-medium-connect", "AIza-medium-connect", "AQ.medium-connect", "sk-or-medium-connect" })
                {
                    string kind = Cloud.KindOf(key);
                    List<string> asked = new List<string>();
                    string address = serve(kind == "nvidia" ? nvidiaCatalog : kind == "google" ? googleCatalog : routerCatalog, asked);
                    if (kind == "nvidia") Brain.Nvidia = address;
                    else if (kind == "google") Brain.Google = address;
                    else Brain.OpenRouter = address;
                    mainframe.SelectSheetProvider(kind);
                    if (kind == "google" || kind == "openrouter") mainframe.PressSheetButton("Free tier");
                    mainframe.TypeSheetKey(key);
                    mainframe.PressSheetButton("Connect");
                    WaitVoice(delegate { return brain.Remote != null && brain.Remote.Key == key && !mainframe.Status.Contains("Checking key..."); }, "The provider key did not connect to its fake provider.");
                    mainframe.CheckBrainTier(1);
                    if (asked.Count != 1 || preferences.Tier != 1 || Voice.Unprotect(preferences.NvidiaKey) != key || preferences.TextKey != preferences.NvidiaKey || preferences.PaidKey != keptPaid || preferences.PaidModel != "gpt-90-mini" || LoadPreferences().NvidiaModel != brain.Model)
                        throw new Exception("A Free tier connection used the wrong slot or changed the saved Paid setup.");
                    if (mainframe.Status.Contains(Mainframe.NvidiaNote) != (kind == "nvidia")) throw new Exception("The NVIDIA slowness note appeared for the wrong key.");
                    if (kind == "nvidia") mainframe.CheckMediumPanel(checks, output, "nvidia");
                    if (kind == "google")
                    {
                        if (brain.Model != "gemini-90-flash" || !cloudModels.Contains("gemini-90-pro")) throw new Exception("Google Free did not prefer stable Flash or lost the other models.");
                        if (key.StartsWith("AIza", StringComparison.Ordinal)) mainframe.CheckMediumPanel(checks, output, "gemini");
                        mainframe.PickBrain(cloudModels.IndexOf("gemini-90-pro"));
                        if (preferences.NvidiaModel != "gemini-90-pro" || TierCloud().Model != "gemini-90-pro" || preferences.PaidModel != "gpt-90-mini") throw new Exception("A Google Free model choice did not stay in its own slot.");
                    }
                    if (kind == "openrouter")
                    {
                        if (brain.Model != "z/vision:free" || cloudModels.Count != 2 || Array.Exists(mainframe.BrainChoices, model => !model.EndsWith(":free", StringComparison.Ordinal))) throw new Exception("Free OpenRouter listed a paid model or missed its seeing/tool free default.");
                        string modelWas = brain.Model;
                        if (!ChooseCustomModel("paid/vision", null).Contains("MAX INTELLIGENCE") || brain.Model != modelWas) throw new Exception("A custom model bypassed the Free tier restriction.");
                        mainframe.PickBrain(cloudModels.IndexOf("a/text:free"));
                        if (preferences.NvidiaModel != "a/text:free" || preferences.PaidModel != "gpt-90-mini") throw new Exception("A Free OpenRouter model choice changed the Paid slot.");
                        Brain.OpenRouter = serve("{\"data\":[{\"id\":\"paid/only\"}]}", new List<string>());
                        ConnectText("sk-or-medium-no-free");
                        WaitVoice(delegate { return !mainframe.Status.Contains("Checking key..."); }, "An OpenRouter key without free models did not finish.");
                        if (brain.Remote.Key != key || !mainframe.Status.Contains(Brain.Brief(Brain.NoFreeModels))) throw new Exception("A paid-only OpenRouter list silently replaced a working Free key.");
                        mainframe.ShowCloud(brain.Remote, cloudModels);
                    }
                }
                checks.Add("PASS Change her brain Free tier connects NVIDIA, Google AI Studio, and OpenRouter (:free guard), saves per-provider keys, and preserves Paid slots");

                mainframe.OpenBrain("nvidia");
                SelectCloudProvider("nvidia", 1);
                SelectCloudProvider("google", 1);
                if (brain.Remote == null || brain.Remote.Kind != "google" || brain.Model != "gemini-90-pro")
                    throw new Exception("Switching back to Google did not restore its saved key and model.");
                SelectCloudProvider("nvidia", 1);
                if (brain.Remote == null || brain.Remote.Kind != "nvidia" || !brain.Model.StartsWith("nvidia/", StringComparison.Ordinal) && !brain.Model.StartsWith("openai/", StringComparison.Ordinal))
                    throw new Exception("Switching nvidia -> google -> nvidia did not restore nvidia's key and model.");
                checks.Add("PASS per-provider keys switch nvidia -> google -> nvidia without re-pasting keys and restore each provider's model");

                foreach (string key in new[] { "AIza-medium-max", "sk-or-medium-max", "nvapi-medium-max" })
                {
                    string kind = Cloud.KindOf(key);
                    List<string> asked = new List<string>();
                    string address = serve(kind == "google" ? googleCatalog : kind == "openrouter" ? routerCatalog : nvidiaCatalog, asked);
                    if (kind == "google") Brain.Google = address;
                    else if (kind == "openrouter") Brain.OpenRouter = address;
                    else Brain.Nvidia = address;
                    ConnectText(key, 2);
                    WaitVoice(delegate { return brain.Remote.Key == key; }, "A supported Paid key did not connect.");
                    mainframe.CheckBrainTier(2);
                    if (preferences.Tier != 2 || Voice.Unprotect(preferences.PaidKey) != key || preferences.PaidModel != brain.Model) throw new Exception("Paid tier rerouted a key into Free.");
                    if (kind == "openrouter")
                    {
                        if (!cloudModels.Contains("paid/vision")) throw new Exception("Paid OpenRouter lost paid models.");
                        mainframe.PickBrain(cloudModels.IndexOf("paid/vision"));
                        if (TierCloud().Model != "paid/vision" || LoadPreferences().PaidModel != "paid/vision") throw new Exception("Paid OpenRouter did not preserve a paid model.");
                    }
                }
                mainframe.ShowTiers(0, null, null);
                mainframe.CheckBrainTier(0);
                checks.Add("PASS Paid mode accepts Google AI Studio, OpenRouter (including paid models), and NVIDIA while preserving per-provider keys and models");
            }
            finally
            {
                mainframe.CloseBrain();
                ++cloudListing;
                ++asking;
                CloseTalk();
                foreach (TcpListener server in servers) server.Stop();
                Brain.Nvidia = wasNvidia; Brain.Google = wasGoogle; Brain.OpenRouter = wasRouter; Brain.OpenAi = wasOpenAi; Brain.Anthropic = wasAnthropic; Brain.DeepSeek = wasDeepSeek;
                preferences = wasPreferences;
                brain.Remote = wasRemote; brain.Local = wasLocal; brain.Model = wasModel; cloudModels = wasModels;
                Think = wasThink; finding = wasFinding;
                mainframe.LayoutScale(0, 0);
                mainframe.SizeMainframe(wasSize);
                mainframe.ShowSettings(wasSettings);
                mainframe.Sync();
                ShowTiers();
                if (wasRemote != null) mainframe.ShowCloud(wasRemote, wasModels); else mainframe.Searching();
                SavePreferences();
                if (!mainframeShownWas) mainframe.Hide();
                else if (mainframe.WindowState != mainframeStateWas) mainframe.WindowState = mainframeStateWas;
            }
        }
    }
}
