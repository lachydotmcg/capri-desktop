using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using CapriDesktop;

internal static class VerifierRegressions
{
    private static readonly BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static int failures;
    private static void Check(string name, bool ok)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
        if (!ok) failures++;
    }
    private static void Set(Pet pet, string name, object value) { typeof(Pet).GetField(name, Fields).SetValue(pet, value); }
    private static void Call(Pet pet, string name) { typeof(Pet).GetMethod(name, Fields, null, Type.EmptyTypes, null).Invoke(pet, null); }
    private static string Hash(string path) { return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))); }
    private static Pet Fixture(Settings saved, string folder)
    {
        Pet pet = (Pet)RuntimeHelpers.GetUninitializedObject(typeof(Pet));
        pet.Saved = saved;
        Set(pet, "Brain", new Brain());
        Set(pet, "folder", folder);
        Set(pet, "accountGate", new object());
        Set(pet, "remoteGate", new object());
        Set(pet, "remoteBrains", new Dictionary<string, Func<bool>>(StringComparer.Ordinal));
        Set(pet, "nameEars", new OwnedNameEars());
        Set(pet, "voiceRecovery", new VoiceActionRecovery());
        Set(pet, "nameStatus", "Name listening stopped. Turn Listen for Capri on to resume.");
        Set(pet, "body", new Body());
        return pet;
    }
    internal static int Run(string root)
    {
        failures = 0;
        string previous = CapriDesktop.Program.Smoke;
        try
        {
            AppBuilder.Configure<Application>().UseStandardRuntimePlatformSubsystem()
                .UseWindowingSubsystem(() => { }, "Offscreen checks").UseSkia().UseHarfBuzz().SetupWithoutStarting();
            string recovered = Path.Combine(root, "recovered");
            Directory.CreateDirectory(recovered);
            CapriDesktop.Program.Smoke = recovered;
            Settings backup = new Settings { VoiceProvider = "off", BrainProvider = "nvidia", ProviderModels = new[] { new ProviderModelPick { Provider = "nvidia", Model = "nv-old" } } };
            Settings old = Pet.Kept(new Settings { VoiceProvider = "off", BrainTier = 1, FreeModel = "google-model" }, Pet.Newest(backup));
            Pet pet = Fixture(old, recovered);
            pet.Brain.Remote = new Cloud("AIza-google", "google-model");
            Call(pet, "KeepBrainTier");
            Check("old copy cannot attribute a Google model to NVIDIA", Pet.ProviderModel(old, "nvidia") == "nv-old" && Pet.ProviderModel(old, "google") == "google-model");

            Settings bad = new Settings { BrainTier = 1, BrainProvider = "garbage", ProviderModels = new[] { new ProviderModelPick { Provider = "nvidia", Model = "nv-old" } } };
            pet = Fixture(bad, recovered);
            pet.Brain.Remote = new Cloud("nvapi-test", "nv-current");
            Call(pet, "KeepBrainTier");
            Check("invalid provider cannot steal an active model", bad.FreeModel == "nv-current" && Pet.ProviderModel(bad, "nvidia") == "nv-current" && Pet.ProviderModel(bad, "garbage") == null);

            string tiers = Path.Combine(root, "tiers");
            Directory.CreateDirectory(tiers);
            CapriDesktop.Program.Smoke = tiers;
            File.WriteAllText(Path.Combine(tiers, "brain-free-key"), "sk-or-free");
            File.WriteAllText(Path.Combine(tiers, "brain-paid-key"), "sk-or-paid");
            Settings saved = new Settings { VoiceProvider = "off", BrainTier = 2, FreeModel = "vendor/free:free", PaidModel = "vendor/paid" };
            pet = Fixture(saved, tiers);
            pet.Brain.Remote = new Cloud("sk-or-paid", "vendor/paid");
            pet.Brain.Model = "vendor/paid";
            pet.SetBrainTier(1);
            Check("medium retains the free model on first migration", pet.Brain.Model == "vendor/free:free");
            pet.SetBrainTier(2);
            Check("switching back preserves the free slot", saved.FreeModel == "vendor/free:free" && saved.PaidModel == "vendor/paid");

            string mixed = Path.Combine(root, "recovered-same-provider");
            Directory.CreateDirectory(mixed);
            CapriDesktop.Program.Smoke = mixed;
            File.WriteAllText(Path.Combine(mixed, "cross.json"), "{\"VoiceProvider\":\"off\",\"BrainTier\":2,\"FreeModel\":\"google-new\",\"PaidModel\":\"vendor/paid\"}");
            File.WriteAllText(Path.Combine(mixed, "cross-new.json"), "{\"BrainProvider\":\"nvidia\",\"ProviderModels\":[{\"Provider\":\"nvidia\",\"Model\":\"nv-old\",\"Tier\":1},{\"Provider\":\"google\",\"Model\":\"google-old\",\"Tier\":1}]}");
            File.WriteAllText(Path.Combine(mixed, "brain-free-key"), "AIza-free");
            File.WriteAllText(Path.Combine(mixed, "brain-paid-key"), "sk-or-paid");
            string recoveredNotice;
            bool recoveredBlocked;
            Settings recoveredSettings = Pet.ReadSettings(Path.Combine(mixed, "cross.json"), out recoveredNotice, out recoveredBlocked);
            Pet recoveredPet = Fixture(recoveredSettings, mixed);
            recoveredPet.Brain.Remote = new Cloud("sk-or-paid", "vendor/paid");
            recoveredPet.Brain.Model = "vendor/paid";
            recoveredPet.SetBrainTier(1);
            Call(recoveredPet, "KeepBrainTier");
            Check("recovered tier slot beats same-provider sidecar memory", recoveredNotice == null && !recoveredBlocked &&
                recoveredPet.Brain.Model == "google-new" && recoveredSettings.FreeModel == "google-new" &&
                Pet.ProviderModel(recoveredSettings, "nvidia", 1) == "nv-old" && Pet.ProviderModel(recoveredSettings, "google", 1) == "google-new");

            CapriDesktop.Program.Smoke = null;
            Call(recoveredPet, "WriteSettings");
            string persistedNotice;
            bool persistedBlocked;
            Settings persisted = Pet.ReadSettings(Path.Combine(mixed, "cross.json"), out persistedNotice, out persistedBlocked);
            Check("recovered provider memory survives a settings write", persistedNotice == null && !persistedBlocked &&
                persisted.FreeModel == "google-new" && Pet.ProviderModel(persisted, "nvidia", 1) == "nv-old" &&
                Pet.ProviderModel(persisted, "google", 1) == "google-new");
            CapriDesktop.Program.Smoke = mixed;

            string olderSave = Path.Combine(root, "older-version-save");
            Directory.CreateDirectory(olderSave);
            CapriDesktop.Program.Smoke = olderSave;
            string olderMain = Path.Combine(olderSave, "cross.json"), olderSidecar = Path.Combine(olderSave, "cross-new.json");
            string olderText = "{\"VoiceProvider\":\"off\",\"BrainTier\":1,\"FreeModel\":\"google-live\",\"PaidModel\":\"paid-live\",\"CloudModel\":\"google-live\"}";
            File.WriteAllText(olderMain, olderText);
            File.WriteAllText(olderSidecar, olderText);
            File.WriteAllText(Path.Combine(olderSave, "brain-free-key"), "AIza-free");
            File.WriteAllText(Path.Combine(olderSave, "brain-paid-key"), "sk-or-paid");
            string olderNotice;
            bool olderBlocked;
            Settings olderSettings = Pet.ReadSettings(olderMain, out olderNotice, out olderBlocked);
            Check("an older version's save recovers with no provider memory", olderNotice == null && !olderBlocked && olderSettings.BrainProvider == null && olderSettings.ProviderModels == null &&
                olderSettings.VoiceProvider == "off" && olderSettings.BrainTier == 1 && olderSettings.FreeModel == "google-live" && olderSettings.PaidModel == "paid-live");
            Pet olderPet = Fixture(olderSettings, olderSave);
            olderPet.Brain.Remote = new Cloud("AIza-free", "google-live");
            olderPet.Brain.Model = "google-live";
            Call(olderPet, "RestoreBrainTier");
            Check("an older version's tier slot beats the key's provider", olderPet.Brain.Model == "google-live" && Pet.TierModel(olderSettings, "google", 1) == "google-live" &&
                Pet.TierModel(olderSettings, "openai", 1) == "google-live" && Pet.ProviderModel(olderSettings, "google") == null);
            CapriDesktop.Program.Smoke = null;
            Call(olderPet, "KeepAdoptedProvider");
            Check("an older version's save survives startup unchanged", File.ReadAllText(olderMain) == olderText && File.ReadAllText(olderSidecar) == olderText);
            Call(olderPet, "WriteSettings");
            string olderPersistedNotice;
            bool olderPersistedBlocked;
            Settings olderPersisted = Pet.ReadSettings(olderMain, out olderPersistedNotice, out olderPersistedBlocked);
            Check("an older version's save keeps every setting through the next write", olderPersistedNotice == null && !olderPersistedBlocked && olderPersisted.BrainProvider == "google" &&
                olderPersisted.VoiceProvider == "off" && olderPersisted.BrainTier == 1 && olderPersisted.FreeModel == "google-live" && olderPersisted.PaidModel == "paid-live" &&
                Pet.ProviderModel(olderPersisted, "google") == null);
            CapriDesktop.Program.Smoke = olderSave;

            string emptyTier = Path.Combine(root, "empty-tier");
            Directory.CreateDirectory(emptyTier);
            File.WriteAllText(Path.Combine(emptyTier, "cross.json"), "{\"VoiceProvider\":\"off\",\"BrainTier\":2,\"FreeModel\":\"\",\"PaidModel\":\"paid-live\"}");
            File.WriteAllText(Path.Combine(emptyTier, "cross-new.json"), "{\"ProviderModels\":[{\"Provider\":\"google\",\"Model\":\"google-memory\",\"Tier\":1}]}");
            File.WriteAllText(Path.Combine(emptyTier, "brain-free-key"), "AIza-free");
            File.WriteAllText(Path.Combine(emptyTier, "brain-paid-key"), "sk-or-paid");
            string emptyNotice;
            bool emptyBlocked;
            Settings emptySaved = Pet.ReadSettings(Path.Combine(emptyTier, "cross.json"), out emptyNotice, out emptyBlocked);
            Check("recovery inherits memory for an empty tier slot", emptyNotice == null && !emptyBlocked && emptySaved.FreeModel == "" &&
                Pet.ProviderModel(emptySaved, "google", 1) == "google-memory" && Pet.TierModel(emptySaved, "google", 1) == "google-memory");

            string otherTier = Path.Combine(root, "other-tier");
            Directory.CreateDirectory(otherTier);
            File.WriteAllText(Path.Combine(otherTier, "cross.json"), "{\"VoiceProvider\":\"off\",\"BrainTier\":2,\"FreeModel\":\"google-live\",\"PaidModel\":\"nv-live\"}");
            File.WriteAllText(Path.Combine(otherTier, "cross-new.json"), "{\"ProviderModels\":[{\"Provider\":\"google\",\"Model\":\"google-stale\",\"Tier\":1},{\"Provider\":\"nvidia\",\"Model\":\"nv-stale\",\"Tier\":2},{\"Provider\":\"nvidia\",\"Model\":\"nv-free-memory\",\"Tier\":1},{\"Provider\":\"google\",\"Model\":\"google-paid-memory\",\"Tier\":2}]}");
            File.WriteAllText(Path.Combine(otherTier, "brain-free-key"), "AIza-free");
            File.WriteAllText(Path.Combine(otherTier, "brain-paid-key"), "nvapi-paid");
            string otherNotice;
            bool otherBlocked;
            Settings otherSaved = Pet.ReadSettings(Path.Combine(otherTier, "cross.json"), out otherNotice, out otherBlocked);
            Check("recovery retains the other tier's provider memory", otherNotice == null && !otherBlocked &&
                Pet.ProviderModel(otherSaved, "google", 1) == "google-live" && Pet.ProviderModel(otherSaved, "nvidia", 2) == "nv-live" &&
                Pet.ProviderModel(otherSaved, "nvidia", 1) == "nv-free-memory" && Pet.ProviderModel(otherSaved, "google", 2) == "google-paid-memory");

            string untiered = Path.Combine(root, "untiered-provider-memory");
            Directory.CreateDirectory(untiered);
            CapriDesktop.Program.Smoke = untiered;
            File.WriteAllText(Path.Combine(untiered, "cross.json"), "{\"VoiceProvider\":\"off\",\"BrainTier\":2,\"FreeModel\":\"vendor/free:free\",\"PaidModel\":\"vendor/paid\",\"ProviderModels\":[{\"Provider\":\"openrouter\",\"Model\":\"vendor/stale\"}]}");
            File.WriteAllText(Path.Combine(untiered, "brain-free-key"), "sk-or-free");
            File.WriteAllText(Path.Combine(untiered, "brain-paid-key"), "sk-or-paid");
            string untieredNotice;
            bool untieredBlocked;
            Settings untieredSettings = Pet.ReadSettings(Path.Combine(untiered, "cross.json"), out untieredNotice, out untieredBlocked);
            Pet untieredPet = Fixture(untieredSettings, untiered);
            untieredPet.Brain.Remote = new Cloud("sk-or-paid", "vendor/paid");
            untieredPet.Brain.Model = "vendor/paid";
            bool slots = Pet.TierModel(untieredSettings, "openrouter", 1) == "vendor/free:free" && Pet.TierModel(untieredSettings, "openrouter", 2) == "vendor/paid";
            untieredPet.SetBrainTier(1);
            bool usedFree = untieredPet.Brain.Model == "vendor/free:free";
            untieredPet.SetBrainTier(2);
            Check("untiered memory cannot override either tier", untieredNotice == null && !untieredBlocked && slots && usedFree &&
                untieredPet.Brain.Model == "vendor/paid" && untieredSettings.FreeModel == "vendor/free:free" && untieredSettings.PaidModel == "vendor/paid");

            string missingKey = Path.Combine(root, "missing-key-with-memory");
            Directory.CreateDirectory(missingKey);
            CapriDesktop.Program.Smoke = missingKey;
            Settings missingSettings = new Settings { VoiceProvider = "off", BrainTier = 0, FreeModel = "free-slot", ProviderModels = new[] { new ProviderModelPick { Provider = "nvidia", Model = "nv-memory", Tier = 1 } } };
            Pet missingPet = Fixture(missingSettings, missingKey);
            missingPet.SetBrainTier(1);
            Check("a missing key with provider memory cannot crash", missingPet.Brain.Remote == null && missingPet.Brain.Model == null && missingSettings.FreeModel == "free-slot");

            Settings unknown = new Settings { BrainTier = 1, BrainProvider = "garbage", ProviderModels = new[] { new ProviderModelPick { Provider = "google", Model = "google-old", Tier = 1 } } };
            Pet unknownPet = Fixture(unknown, missingKey);
            unknownPet.Brain.Remote = new Cloud("nvapi-active", "nv-current");
            Call(unknownPet, "KeepBrainTier");
            Check("garbage cannot receive the active provider's model", unknown.BrainProvider == "nvidia" && Pet.ProviderModel(unknown, "nvidia", 1) == "nv-current" &&
                Pet.ProviderModel(unknown, "garbage", 1) == null && Pet.ProviderModel(unknown, "google", 1) == "google-old");

            CapriDesktop.Program.Smoke = null;
            string failed = Path.Combine(root, "failed-backup");
            Directory.CreateDirectory(failed);
            string main = Path.Combine(failed, "cross.json"), newer = Path.Combine(failed, "cross-new.json");
            File.WriteAllText(main, "{bad");
            File.WriteAllText(newer, "{newer");
            Directory.CreateDirectory(Path.Combine(failed, Pet.UnreadableName));
            string beforeMain = Hash(main), beforeNewer = Hash(newer), notice;
            bool blocked;
            Settings loaded = Pet.ReadSettings(main, out notice, out blocked);
            pet = Fixture(loaded, failed);
            Set(pet, "settingsWriteBlocked", blocked);
            Pet.AdoptProvider(loaded, "nvidia");
            Call(pet, "WriteSettings");
            Check("failed backup prevents settings writes", blocked && Hash(main) == beforeMain && Hash(newer) == beforeNewer);

            string race = Path.Combine(root, "race");
            Directory.CreateDirectory(race);
            main = Path.Combine(race, "cross.json");
            File.WriteAllText(main, "{\"VoiceProvider\":\"off\",\"Nickname\":\"old\"}");
            loaded = Pet.ReadSettings(main, out notice, out blocked);
            pet = Fixture(loaded, race);
            string newerWriter = "{\"VoiceProvider\":\"off\",\"Nickname\":\"newer-writer\"}";
            File.WriteAllText(main, newerWriter);
            Pet.AdoptProvider(loaded, "nvidia");
            Call(pet, "KeepAdoptedProvider");
            Check("startup adoption leaves a concurrent save alone", File.ReadAllText(main) == newerWriter && Pet.ReadSettings(main, out notice, out blocked).Nickname == "newer-writer");

            string recoveredOld = Path.Combine(root, "recovered-old-sidecar");
            Directory.CreateDirectory(recoveredOld);
            File.WriteAllText(Path.Combine(recoveredOld, "cross.json"), "{\"Nickname\":\"legacy-nick\",\"CloudModel\":\"google-live\"}");
            File.WriteAllText(Path.Combine(recoveredOld, "cross-new.json"), "{\"VoiceProvider\":\"off\",\"BrainTier\":1,\"FreeModel\":\"google-live\",\"PaidModel\":\"paid-live\",\"RemoteHost\":\"wss://old.example\"}");
            string oldNotice;
            bool oldBlocked;
            Settings restoredOld = Pet.ReadSettings(Path.Combine(recoveredOld, "cross.json"), out oldNotice, out oldBlocked);
            Check("an old sidecar restores settings absent from an old primary", oldNotice == null && !oldBlocked &&
                restoredOld.Nickname == "legacy-nick" && restoredOld.CloudModel == "google-live" && restoredOld.VoiceProvider == "off" &&
                restoredOld.BrainTier == 1 && restoredOld.FreeModel == "google-live" && restoredOld.PaidModel == "paid-live" &&
                restoredOld.RemoteHost == "wss://old.example" && restoredOld.BrainProvider == null && restoredOld.ProviderModels == null);

            ProviderState(root);
        }
        finally { CapriDesktop.Program.Smoke = previous; }
        return failures;
    }

    private sealed class CatalogServer : IDisposable
    {
        private readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        internal readonly string Address;
        internal volatile int StatusCode = 200;
        internal volatile string Body = "{\"data\":[{\"id\":\"m1\"}]}";

        internal CatalogServer()
        {
            listener.Start();
            Address = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;
            new Thread(Serve) { IsBackground = true }.Start();
        }

        private void Serve()
        {
            while (true)
            {
                TcpClient client;
                try { client = listener.AcceptTcpClient(); }
                catch { return; }
                try
                {
                    using (client)
                    using (NetworkStream stream = client.GetStream())
                    {
                        byte[] buffer = new byte[4096];
                        int seen = 0;
                        while (seen < buffer.Length)
                        {
                            int read = stream.Read(buffer, seen, buffer.Length - seen);
                            if (read <= 0) break;
                            seen += read;
                            if (Encoding.ASCII.GetString(buffer, 0, seen).Contains("\r\n\r\n")) break;
                        }
                        string payload = Body;
                        int code = StatusCode;
                        string status = code == 401 ? "401 Unauthorized" : code == 403 ? "403 Forbidden" : "200 OK";
                        byte[] bytes = Encoding.UTF8.GetBytes(payload);
                        string head = "HTTP/1.1 " + status + "\r\nContent-Type: application/json\r\nContent-Length: " + bytes.Length + "\r\nConnection: close\r\n\r\n";
                        byte[] header = Encoding.ASCII.GetBytes(head);
                        stream.Write(header, 0, header.Length);
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush();
                    }
                }
                catch { }
            }
        }

        public void Dispose() { listener.Stop(); }
    }

    private static string SaveNamedAndWait(Pet pet, string id, string name, string address, string key, bool connect)
    {
        bool done = false;
        string problem = null;
        pet.SaveNamedProvider(id, name, address, key, connect, text => { problem = text; done = true; });
        if (!SpinWait.SpinUntil(() => { Dispatcher.UIThread.RunJobs(); return done; }, 5000))
            throw new TimeoutException("provider save did not complete");
        return problem;
    }

    private static MenuItem FindModelItem(MenuItem menu, string header)
    {
        foreach (object item in menu.Items)
            if (item is MenuItem entry && entry.Header as string == header) return entry;
        return null;
    }

    private static void ProviderState(string root)
    {
        string previous = CapriDesktop.Program.Smoke;
        CapriDesktop.Program.Smoke = null;
        try
        {
            using (CatalogServer server = new CatalogServer())
            {
                string home = Path.Combine(root, "provider-errors");
                Directory.CreateDirectory(home);
                Settings saved = new Settings { VoiceProvider = "off" };
                string id = Pet.AddEndpoint(saved, "Local", server.Address);
                Pet pet = Fixture(saved, home);
                Set(pet, "brainMenu", new MenuItem());
                Set(pet, "away", true);
                Set(pet, "followUp", new FollowUp());
                string initialProblem = SaveNamedAndWait(pet, id, "Local", server.Address, "good-key", true);
                Check("active custom provider saves initial working key",
                    initialProblem == null && pet.ReadEndpointKey(id) == "good-key" && pet.Brain.ServerKey == "good-key" && pet.IsActiveEndpoint(Pet.EndpointFor(saved, id)),
                    "problem=" + (initialProblem ?? "null") + " key=" + (pet.ReadEndpointKey(id) ?? "null"));

                server.StatusCode = 401;
                server.Body = "{\"error\":{\"message\":\"unauthorized secret\"}}";
                string p401 = SaveNamedAndWait(pet, id, "Local", server.Address, "bad-key-401", false);
                Check("401 preserves rejection error without wiping working key",
                    p401 != null && !p401.StartsWith("Can't reach ", StringComparison.Ordinal) && pet.ReadEndpointKey(id) == "good-key" && pet.Brain.ServerKey == "good-key",
                    "problem=" + (p401 ?? "null") + " key=" + (pet.ReadEndpointKey(id) ?? "null"));

                server.StatusCode = 403;
                server.Body = "{\"error\":{\"message\":\"forbidden key\"}}";
                string p403 = SaveNamedAndWait(pet, id, "Local", server.Address, "bad-key-403", false);
                Check("403 preserves rejection error without wiping working key",
                    p403 != null && !p403.StartsWith("Can't reach ", StringComparison.Ordinal) && pet.ReadEndpointKey(id) == "good-key" && pet.Brain.ServerKey == "good-key",
                    "problem=" + (p403 ?? "null") + " key=" + (pet.ReadEndpointKey(id) ?? "null"));

                server.StatusCode = 200;
                server.Body = "{\"data\":[]}";
                string emptyProblem = SaveNamedAndWait(pet, id, "Local", server.Address, "updated-empty-key", false);
                Check("key-only save on active provider persists key when catalog is empty",
                    emptyProblem != null && emptyProblem.Contains("lists no models", StringComparison.Ordinal) &&
                    pet.ReadEndpointKey(id) == "updated-empty-key" && pet.Brain.ServerKey == "updated-empty-key",
                    "problem=" + (emptyProblem ?? "null") + " key=" + (pet.ReadEndpointKey(id) ?? "null"));
            }

            string menuDir = Path.Combine(root, "menu-refresh");
            Directory.CreateDirectory(menuDir);
            Settings menuSaved = new Settings { VoiceProvider = "off" };
            string menuId = Pet.AddEndpoint(menuSaved, "Alpha", "https://alpha.example");
            Pet menuPet = Fixture(menuSaved, menuDir);
            MenuItem brainMenu = new MenuItem();
            Set(menuPet, "brainMenu", brainMenu);
            menuSaved.BrainProvider = Pet.EndpointProviderId(menuId);
            menuPet.Brain.SetServer("https://alpha.example", "k1");
            menuPet.Brain.Model = "m1";
            menuPet.ShowServer(new[] { "m1", "m2" });
            MenuItem openM1 = FindModelItem(brainMenu, "m1");
            MenuItem openM2 = FindModelItem(brainMenu, "m2");
            menuPet.ShowServer(new[] { "m1", "m2", "m3" });
            openM2.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            bool pickedAcrossRefresh = menuPet.Brain.Model == "m2";
            menuPet.ShowServer(new[] { "m2", "m3" });
            openM1.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            bool rejectedRemovedModel = menuPet.Brain.Model == "m2";
            menuPet.Brain.SetServer("https://beta.example", "k2");
            menuPet.Brain.Model = "beta-model";
            menuPet.ShowServer(new[] { "m2", "beta-model" });
            openM2.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            bool rejectedChangedServer = menuPet.Brain.Model == "beta-model";
            Check("open server menu honors still-listed model across refresh and rejects removed or other-server picks",
                pickedAcrossRefresh && rejectedRemovedModel && rejectedChangedServer,
                "refresh=" + pickedAcrossRefresh + " removed=" + rejectedRemovedModel + " server=" + rejectedChangedServer);

            string atomicDir = Path.Combine(root, "atomic-settings");
            Directory.CreateDirectory(atomicDir);
            Pet atomicPet = Fixture(new Settings { VoiceProvider = "off", ReplyLength = 2 }, atomicDir);
            Call(atomicPet, "Save");
            string mainPath = Path.Combine(atomicDir, "cross.json");
            string sidePath = Path.Combine(atomicDir, "cross-new.json");
            string priorMain = Hash(mainPath);
            string priorSide = Hash(sidePath);
            atomicPet.Saved.ReplyLength = 7;
            MethodInfo writeSettings = typeof(Pet).GetMethod("WriteSettings", Fields, null, Type.EmptyTypes, null);
            bool lockedWriteOk;
            using (new FileStream(sidePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                lockedWriteOk = (bool)writeSettings.Invoke(atomicPet, null);
            bool lockedIntact = !lockedWriteOk && Hash(mainPath) == priorMain && Hash(sidePath) == priorSide &&
                Directory.GetFiles(atomicDir, "*.tmp").Length == 0;
            File.Delete(sidePath);
            Directory.CreateDirectory(sidePath);
            atomicPet.Saved.ReplyLength = 9;
            bool dirWriteOk = (bool)writeSettings.Invoke(atomicPet, null);
            string readNotice;
            bool readBlocked;
            Settings reloaded = Pet.ReadSettings(mainPath, out readNotice, out readBlocked);
            bool dirIntact = !dirWriteOk && Hash(mainPath) == priorMain && reloaded.ReplyLength == 2 &&
                Directory.GetFiles(atomicDir, "*.tmp").Length == 0;
            Check("atomic WriteSettings leaves prior valid settings intact on failed write",
                lockedIntact && dirIntact,
                "locked=" + lockedIntact + " dir=" + dirIntact);
            Directory.Delete(sidePath);

            string removeDir = Path.Combine(root, "remove-problem");
            Directory.CreateDirectory(removeDir);
            Settings removeSaved = new Settings { VoiceProvider = "off" };
            string removeId = Pet.AddEndpoint(removeSaved, "ToRemove", "https://remove.example");
            Pet removePet = Fixture(removeSaved, removeDir);
            Call(removePet, "Save");
            string removeSide = Path.Combine(removeDir, "cross-new.json");
            bool missingOk = removePet.RemoveEndpoint("missing", out string missingProblem);
            bool badOk = removePet.RemoveEndpoint("../evil", out string badProblem);
            bool lockedRemoveOk;
            string lockedProblem;
            CustomProviderList providerList = new CustomProviderList(removePet);
            providerList.Select(1);
            bool listForgetOk;
            using (new FileStream(removeSide, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                lockedRemoveOk = removePet.RemoveEndpoint(removeId, out lockedProblem);
                listForgetOk = providerList.Forget();
            }
            Check("RemoveEndpoint returns actionable error string and CustomProviderList forwards it",
                !missingOk && !string.IsNullOrWhiteSpace(missingProblem) &&
                !badOk && !string.IsNullOrWhiteSpace(badProblem) &&
                !lockedRemoveOk && !string.IsNullOrWhiteSpace(lockedProblem) &&
                !listForgetOk && providerList.Problem == lockedProblem,
                "missing=" + (missingProblem ?? "null") + " locked=" + (lockedProblem ?? "null") + " sheet=" + (providerList.Problem ?? "null"));
        }
        finally { CapriDesktop.Program.Smoke = previous; }
    }

    private static void Check(string name, bool ok, string detail)
    {
        Console.WriteLine("{0} {1} [{2}]", ok ? "PASS" : "FAIL", name, detail);
        if (!ok) failures++;
    }
}
