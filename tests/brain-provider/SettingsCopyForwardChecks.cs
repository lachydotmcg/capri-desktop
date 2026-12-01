using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using CapriDesktop;

internal static class SettingsCopyForwardChecks
{
    private static int failures;

    private static void Check(string name, bool good, string shown)
    {
        Console.WriteLine("{0} {1} [{2}]", good ? "PASS" : "FAIL", name, shown);
        if (!good) failures++;
    }

    private static Pet.NewSettings Sidecar(Pet.NewSettings newer, out string json)
    {
        using (MemoryStream stream = new MemoryStream())
        {
            new DataContractJsonSerializer(typeof(Pet.NewSettings)).WriteObject(stream, newer);
            byte[] bytes = stream.ToArray();
            json = Encoding.UTF8.GetString(bytes);
            using (MemoryStream read = new MemoryStream(bytes))
                return (Pet.NewSettings)new DataContractJsonSerializer(typeof(Pet.NewSettings)).ReadObject(read);
        }
    }

    private static string Endpoints(ProviderEndpoint[] endpoints)
    {
        if (endpoints == null) return "null";
        List<string> parts = new List<string>();
        foreach (ProviderEndpoint endpoint in endpoints)
            parts.Add(endpoint == null ? "null" : endpoint.Id + "=" + endpoint.Name + "@" + endpoint.Address + "/" + (endpoint.Credential == null ? "null" : endpoint.Credential.Length.ToString()));
        return string.Join(",", parts.ToArray());
    }

    internal static int Run(string root)
    {
        failures = 0;
        string folder = Path.Combine(root, "copy-forward");
        Directory.CreateDirectory(folder);
        ProviderEndpoint endpoint = new ProviderEndpoint { Id = "fixture", Name = "Fixture", Address = "http://localhost:8042", Credential = new string('a', 32) };
        Settings saved = new Settings { VoiceProvider = "off", HistoryRetention = Retention.Limited, ProviderEndpoints = new[] { endpoint } };

        string json;
        Pet.NewSettings copy = Sidecar(Pet.Newest(saved), out json);
        Check("Newest serializes the history retention choice",
            json.Contains("\"HistoryRetention\":\"limited-v1\"", StringComparison.Ordinal),
            "json=" + json);

        string offJson;
        Sidecar(Pet.Newest(new Settings { VoiceProvider = "off" }), out offJson);
        Check("Newest writes no retention field for keep-all", !offJson.Contains("HistoryRetention", StringComparison.Ordinal), "json=" + offJson);

        Settings recovered = Pet.Kept(new Settings { VoiceProvider = "off" }, copy);
        Check("Kept recovers the history retention choice when the primary lacks it", recovered.HistoryRetention == Retention.Limited,
            "retention=" + (recovered.HistoryRetention ?? "null"));

        Settings own = Pet.Kept(new Settings { VoiceProvider = "off", HistoryRetention = Retention.Limited }, new Pet.NewSettings());
        Check("Kept keeps the retention the primary carries", own.HistoryRetention == Retention.Limited,
            "retention=" + (own.HistoryRetention ?? "null"));

        Check("a named provider endpoint keeps its id and credential in the sidecar",
            copy.ProviderEndpoints != null && copy.ProviderEndpoints.Length == 1 && copy.ProviderEndpoints[0].Id == "fixture"
            && copy.ProviderEndpoints[0].Credential == endpoint.Credential && copy.ProviderEndpoints[0].Name == "Fixture"
            && copy.ProviderEndpoints[0].Address == "http://localhost:8042",
            "endpoints=" + Endpoints(copy.ProviderEndpoints));

        Check("Kept recovers the named provider endpoint",
            recovered.ProviderEndpoints != null && recovered.ProviderEndpoints.Length == 1 && recovered.ProviderEndpoints[0].Id == "fixture"
            && recovered.ProviderEndpoints[0].Credential == endpoint.Credential,
            "endpoints=" + Endpoints(recovered.ProviderEndpoints));

        string main = Path.Combine(folder, "cross.json"), sidecar = Path.Combine(folder, "cross-new.json");
        File.WriteAllText(main, "{\"VoiceProvider\":\"off\"}");
        File.WriteAllText(sidecar, json);
        string notice;
        bool blocked;
        Settings loaded = Pet.ReadSettings(main, out notice, out blocked);
        Check("the retention choice comes back through the settings files",
            notice == null && !blocked && loaded.HistoryRetention == Retention.Limited,
            "notice=" + (notice ?? "null") + " retention=" + (loaded.HistoryRetention ?? "null"));
        Check("the sidecar alone never enables pruning", !Retention.Enabled(main), "enabled=" + Retention.Enabled(main));

        loaded.HistoryRetention = null;
        string primaryJson;
        using (MemoryStream stream = new MemoryStream())
        {
            new DataContractJsonSerializer(typeof(Settings)).WriteObject(stream, loaded);
            primaryJson = Encoding.UTF8.GetString(stream.ToArray());
        }
        string sidecarKeptJson;
        Sidecar(Pet.Newest(loaded), out sidecarKeptJson);
        Check("a sidecar-only recovered choice stays out of primary serialization while surviving in Newest",
            !primaryJson.Contains("HistoryRetention", StringComparison.Ordinal)
            && sidecarKeptJson.Contains("\"HistoryRetention\":\"limited-v1\"", StringComparison.Ordinal),
            "primary=" + primaryJson + " sidecar=" + sidecarKeptJson);
        return failures;
    }
}
