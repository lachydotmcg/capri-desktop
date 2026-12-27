using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    [DataContract]
    internal sealed class ProviderEndpointEntry
    {
        [DataMember] public string Id;
        [DataMember] public string Name;
        [DataMember] public string Address;
        [DataMember(EmitDefaultValue = false)] public string Key;
        [DataMember(EmitDefaultValue = false)] public string Credential;
    }

    [DataContract]
    internal sealed class ProviderModelEntry
    {
        [DataMember] public string Provider;
        [DataMember] public string Model;
        [DataMember] public int Tier;
    }

    [DataContract]
    internal sealed class ProviderKeySlot
    {
        [DataMember] public string Provider;
        [DataMember] public string Key;
    }

    internal sealed class BrainProviderSpec
    {
        internal readonly string Id;
        internal readonly string Label;
        internal readonly string Badge;
        internal readonly string Summary;
        internal readonly bool DualMode;
        internal readonly bool CloudApi;
        internal readonly bool Plan;
        internal readonly string SignupUrl;

        internal BrainProviderSpec(string id, string label, string badge, string summary, bool dualMode, bool cloudApi, bool plan, string signupUrl)
        {
            Id = id;
            Label = label;
            Badge = badge;
            Summary = summary;
            DualMode = dualMode;
            CloudApi = cloudApi;
            Plan = plan;
            SignupUrl = signupUrl;
        }
    }

    internal sealed partial class Preferences
    {
        [DataMember(EmitDefaultValue = false)] public ProviderEndpointEntry[] ProviderEndpoints;
        [DataMember(EmitDefaultValue = false)] public ProviderModelEntry[] ProviderModels;
        [DataMember(EmitDefaultValue = false)] public ProviderKeySlot[] ProviderKeys;
        [DataMember(EmitDefaultValue = false)] public string BrainProviderKind;
    }

    internal static class BrainProviders
    {
        internal const string CustomProviderPrefix = "custom:";

        internal static bool ValidCloudKind(string kind)
        {
            return kind == "luna" || kind == "nvidia" || kind == "google" || kind == "openrouter" || kind == "openai" || kind == "anthropic" || kind == "deepseek" || kind == "xai" || kind == "opencode";
        }

        internal static bool KnownProvider(string provider)
        {
            return ValidCloudKind(provider) || provider == "local" || Plans.Is(provider) || provider == "claude-plan" || provider == "chatgpt-plan" || provider == "no-ai" || CustomProvider(provider);
        }

        internal static bool ValidEndpointId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 32) return false;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                bool letter = c >= 'a' && c <= 'z';
                bool digit = c >= '0' && c <= '9';
                if (!letter && !digit && c != '-') return false;
                if (c == '-' && (i == 0 || i == id.Length - 1 || id[i - 1] == '-')) return false;
            }
            return true;
        }

        internal static string EndpointProviderId(string id)
        {
            return ValidEndpointId(id) ? CustomProviderPrefix + id : null;
        }

        internal static string EndpointIdOf(string provider)
        {
            if (string.IsNullOrEmpty(provider) || !provider.StartsWith(CustomProviderPrefix, StringComparison.Ordinal)) return null;
            string id = provider.Substring(CustomProviderPrefix.Length);
            return ValidEndpointId(id) ? id : null;
        }

        internal static bool CustomProvider(string provider)
        {
            return EndpointIdOf(provider) != null;
        }

        internal static string EndpointSlug(string name)
        {
            string typed = (name ?? "").Trim().ToLowerInvariant();
            StringBuilder slug = new StringBuilder();
            for (int i = 0; i < typed.Length; i++)
            {
                char c = typed[i];
                if (c >= 'a' && c <= 'z' || c >= '0' && c <= '9') slug.Append(c);
                else if (slug.Length > 0 && slug[slug.Length - 1] != '-') slug.Append('-');
            }
            string clean = slug.ToString().Trim('-');
            if (clean.Length > 24) clean = clean.Substring(0, 24).TrimEnd('-');
            return clean.Length == 0 ? "endpoint" : clean;
        }

        internal static string DefaultEndpointName(string address)
        {
            Uri uri;
            if (!string.IsNullOrEmpty(address) && Uri.TryCreate(address, UriKind.Absolute, out uri) && !string.IsNullOrEmpty(uri.Host)) return uri.Host;
            return "Custom provider";
        }

        internal static bool ParseLegacyProvider(string protectedPair, Func<string, string> unprotect, out string address, out string key)
        {
            address = null;
            key = null;
            if (string.IsNullOrEmpty(protectedPair) || unprotect == null) return false;
            string pair = unprotect(protectedPair);
            if (pair == null) return false;
            int split = pair.IndexOf('\n');
            if (split < 0) return false;
            address = Brain.ServerAddress(pair.Substring(0, split));
            key = pair.Substring(split + 1);
            if (key.Length == 0) key = null;
            if (address == null || key != null && (Regex.IsMatch(key, @"\s|[\x00-\x1f\x7f]") || !Brain.ServerKeySafe(address)))
            {
                address = null;
                key = null;
                return false;
            }
            return true;
        }

        internal static ProviderEndpointEntry EndpointFor(ProviderEndpointEntry[] endpoints, string id)
        {
            if (endpoints == null || !ValidEndpointId(id)) return null;
            for (int i = 0; i < endpoints.Length; i++)
            {
                ProviderEndpointEntry endpoint = endpoints[i];
                if (endpoint != null && endpoint.Id == id) return endpoint;
            }
            return null;
        }

        internal static ProviderEndpointEntry EndpointFor(Preferences prefs, string id)
        {
            return EndpointFor(prefs == null ? null : prefs.ProviderEndpoints, id);
        }

        internal static ProviderEndpointEntry EndpointByAddress(Preferences prefs, string address)
        {
            string normalized = Brain.ServerAddress(address);
            if (prefs == null || prefs.ProviderEndpoints == null || normalized == null) return null;
            for (int i = 0; i < prefs.ProviderEndpoints.Length; i++)
            {
                ProviderEndpointEntry endpoint = prefs.ProviderEndpoints[i];
                if (endpoint != null && Brain.ServerAddress(endpoint.Address) == normalized) return endpoint;
            }
            return null;
        }

        internal static string UniqueEndpointId(Preferences prefs, string name)
        {
            string baseId = EndpointSlug(name);
            string id = baseId;
            for (int n = 2; EndpointFor(prefs, id) != null; n++)
            {
                string suffix = "-" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
                int room = 32 - suffix.Length;
                string stem = baseId.Length > room ? baseId.Substring(0, room).TrimEnd('-') : baseId;
                id = (stem.Length == 0 ? "endpoint" : stem) + suffix;
            }
            return id;
        }

        internal static bool MigrateLegacyProvider(Preferences prefs, Func<string, string> protect, Func<string, string> unprotect)
        {
            if (prefs == null) return false;
            string address, key;
            if (!ParseLegacyProvider(prefs.BrainProvider, unprotect, out address, out key)) return false;
            bool changed = false;
            ProviderEndpointEntry existing = EndpointByAddress(prefs, address);
            if (existing == null)
            {
                string epName = DefaultEndpointName(address);
                string id = UniqueEndpointId(prefs, epName);
                string sealedKey = key == null || protect == null ? null : protect(key);
                List<ProviderEndpointEntry> list = new List<ProviderEndpointEntry>();
                if (prefs.ProviderEndpoints != null)
                {
                    for (int i = 0; i < prefs.ProviderEndpoints.Length; i++)
                    {
                        if (prefs.ProviderEndpoints[i] != null) list.Add(prefs.ProviderEndpoints[i]);
                    }
                }
                existing = new ProviderEndpointEntry { Id = id, Name = epName, Address = address, Key = sealedKey };
                list.Add(existing);
                prefs.ProviderEndpoints = list.ToArray();
                changed = true;
            }
            else if (key != null && string.IsNullOrEmpty(existing.Key) && protect != null)
            {
                existing.Key = protect(key);
                changed = true;
            }
            string providerId = EndpointProviderId(existing.Id);
            if (prefs.ProviderOn && prefs.Tier == 0 && EndpointIdOf(prefs.BrainProviderKind) == null)
            {
                prefs.BrainProviderKind = providerId;
                changed = true;
            }
            if (!string.IsNullOrEmpty(prefs.ProviderModel) && ModelFor(prefs, providerId, 0) == null)
            {
                RememberModel(prefs, providerId, prefs.ProviderModel, 0);
                changed = true;
            }
            return changed;
        }

        private static bool SameOrigin(string oldAddress, string address)
        {
            Uri previous, next;
            return Uri.TryCreate(Brain.ServerAddress(oldAddress), UriKind.Absolute, out previous)
                && Uri.TryCreate(address, UriKind.Absolute, out next)
                && string.Equals(previous.Scheme, next.Scheme, StringComparison.OrdinalIgnoreCase)
                && string.Equals(previous.IdnHost, next.IdnHost, StringComparison.OrdinalIgnoreCase)
                && previous.Port == next.Port;
        }

        private static bool HasOtherAddress(Preferences prefs, string id, string address)
        {
            if (prefs == null || prefs.ProviderEndpoints == null || address == null) return false;
            for (int i = 0; i < prefs.ProviderEndpoints.Length; i++)
            {
                ProviderEndpointEntry ep = prefs.ProviderEndpoints[i];
                if (ep != null && ep.Id != id && Brain.ServerAddress(ep.Address) == address) return true;
            }
            return false;
        }

        internal static string SaveEndpoint(Preferences prefs, string id, string name, string typedAddress, string plainKey, Func<string, string> protect, out string problem)
        {
            problem = null;
            if (prefs == null) { problem = "No settings available."; return null; }
            ProviderEndpointEntry previous = string.IsNullOrEmpty(id) ? null : EndpointFor(prefs, id);
            if (!string.IsNullOrEmpty(id) && previous == null) { problem = "Pick a provider first."; return null; }
            string address = Brain.ServerAddress(typedAddress);
            if (address == null) { problem = "That address doesn't work. Try https://... or http://localhost:1234."; return null; }
            if (HasOtherAddress(prefs, previous == null ? null : previous.Id, address)) { problem = "You already have that provider."; return null; }
            string key = (plainKey ?? "").Trim();
            if (key.Length == 0) key = null;
            if (key != null && Regex.IsMatch(key, @"\s|[\x00-\x1f\x7f]")) { problem = "That key doesn't work. Paste it on one line."; return null; }
            if (key != null && !Brain.ServerKeySafe(address)) { problem = "Use https:// for a provider elsewhere. A key over plain http isn't safe."; return null; }
            string trimmedName = (name ?? "").Trim();
            string cleanName = trimmedName.Length == 0 ? DefaultEndpointName(address) : trimmedName;
            string sealedKey = key == null || protect == null ? null : protect(key);
            if (previous != null)
            {
                bool sameAddress = Brain.ServerAddress(previous.Address) == address;
                bool sameOrigin = SameOrigin(previous.Address, address);
                ProviderEndpointEntry updated = new ProviderEndpointEntry
                {
                    Id = previous.Id,
                    Name = cleanName,
                    Address = address,
                    Key = sealedKey != null ? sealedKey : (sameOrigin && Brain.ServerKeySafe(address) ? previous.Key : null),
                    Credential = previous.Credential
                };
                ProviderEndpointEntry[] next = (ProviderEndpointEntry[])prefs.ProviderEndpoints.Clone();
                for (int i = 0; i < next.Length; i++)
                {
                    if (next[i] != null && next[i].Id == previous.Id)
                    {
                        next[i] = updated;
                        break;
                    }
                }
                prefs.ProviderEndpoints = next;
                if (!sameAddress) ClearModels(prefs, EndpointProviderId(previous.Id), null);
                return previous.Id;
            }
            string newId = UniqueEndpointId(prefs, cleanName);
            List<ProviderEndpointEntry> list = new List<ProviderEndpointEntry>();
            if (prefs.ProviderEndpoints != null)
            {
                for (int i = 0; i < prefs.ProviderEndpoints.Length; i++)
                {
                    if (prefs.ProviderEndpoints[i] != null) list.Add(prefs.ProviderEndpoints[i]);
                }
            }
            list.Add(new ProviderEndpointEntry { Id = newId, Name = cleanName, Address = address, Key = sealedKey });
            prefs.ProviderEndpoints = list.ToArray();
            return newId;
        }

        internal static bool RemoveEndpoint(Preferences prefs, string id, Func<string, string> unprotect)
        {
            if (prefs == null || prefs.ProviderEndpoints == null || !ValidEndpointId(id)) return false;
            ProviderEndpointEntry removed = null;
            List<ProviderEndpointEntry> kept = new List<ProviderEndpointEntry>();
            for (int i = 0; i < prefs.ProviderEndpoints.Length; i++)
            {
                ProviderEndpointEntry ep = prefs.ProviderEndpoints[i];
                if (ep == null) continue;
                if (ep.Id == id) removed = ep;
                else kept.Add(ep);
            }
            if (removed == null) return false;
            prefs.ProviderEndpoints = kept.Count == 0 ? null : kept.ToArray();
            string providerId = EndpointProviderId(id);
            ClearModels(prefs, providerId, null);
            string legacyAddress, legacyKey;
            if (ParseLegacyProvider(prefs.BrainProvider, unprotect, out legacyAddress, out legacyKey) && legacyAddress == Brain.ServerAddress(removed.Address))
            {
                prefs.BrainProvider = null;
            }
            if (prefs.BrainProviderKind == providerId)
            {
                prefs.BrainProviderKind = null;
                prefs.ProviderOn = false;
                prefs.ProviderModel = null;
            }
            return true;
        }

        internal static string EndpointKey(ProviderEndpointEntry endpoint, Func<string, string> unprotect)
        {
            if (endpoint == null || string.IsNullOrEmpty(endpoint.Key) || unprotect == null) return null;
            return unprotect(endpoint.Key);
        }

        internal static string ModelFor(Preferences prefs, string provider, int? tier)
        {
            if (prefs == null || prefs.ProviderModels == null || string.IsNullOrEmpty(provider)) return null;
            for (int i = 0; i < prefs.ProviderModels.Length; i++)
            {
                ProviderModelEntry pick = prefs.ProviderModels[i];
                if (pick != null && pick.Provider == provider && (tier == null || pick.Tier == tier.Value) && !string.IsNullOrEmpty(pick.Model)) return pick.Model;
            }
            return null;
        }

        internal static string CloudModelFor(Preferences prefs, string kind, int tier)
        {
            string model = ModelFor(prefs, kind, tier);
            if (kind == "openrouter" && tier == 1 && model != null && !model.EndsWith(":free", StringComparison.Ordinal)) return null;
            return model;
        }

        internal static void RememberModel(Preferences prefs, string provider, string model, int tier)
        {
            if (prefs == null || string.IsNullOrEmpty(provider) || string.IsNullOrEmpty(model)) return;
            List<ProviderModelEntry> picks = new List<ProviderModelEntry>();
            if (prefs.ProviderModels != null)
            {
                for (int i = 0; i < prefs.ProviderModels.Length; i++)
                {
                    ProviderModelEntry pick = prefs.ProviderModels[i];
                    if (pick != null && !(pick.Provider == provider && (pick.Tier == tier || pick.Tier == 0))) picks.Add(pick);
                }
            }
            picks.Add(new ProviderModelEntry { Provider = provider, Model = model, Tier = tier });
            prefs.ProviderModels = picks.ToArray();
        }

        internal static void RememberActiveEndpointModel(Preferences prefs, string model)
        {
            if (prefs == null) return;
            prefs.ProviderModel = model;
            if (string.IsNullOrEmpty(model)) return;
            string endpointProvider = EndpointIdOf(prefs.BrainProviderKind) != null ? prefs.BrainProviderKind : "server";
            RememberModel(prefs, endpointProvider, model, 0);
        }

        internal static void ClearModels(Preferences prefs, string provider, int? tier)
        {
            if (prefs == null || prefs.ProviderModels == null || string.IsNullOrEmpty(provider)) return;
            List<ProviderModelEntry> picks = new List<ProviderModelEntry>();
            for (int i = 0; i < prefs.ProviderModels.Length; i++)
            {
                ProviderModelEntry pick = prefs.ProviderModels[i];
                if (pick != null && !(pick.Provider == provider && (tier == null || pick.Tier == tier.Value))) picks.Add(pick);
            }
            prefs.ProviderModels = picks.Count == 0 ? null : picks.ToArray();
        }

        internal static void AdoptLegacyKeys(Preferences prefs, Func<string, string> unprotect)
        {
            if (prefs == null || unprotect == null) return;
            AdoptLegacySlot(prefs, prefs.NvidiaKey, unprotect);
            AdoptLegacySlot(prefs, prefs.PaidKey, unprotect);
        }

        private static void AdoptLegacySlot(Preferences prefs, string sealedKey, Func<string, string> unprotect)
        {
            if (string.IsNullOrEmpty(sealedKey)) return;
            string plain = unprotect(sealedKey);
            string kind = Cloud.KindOf(plain);
            if (!ValidCloudKind(kind)) return;
            if (FindKeySlot(prefs, kind) == null) UpsertKeySlot(prefs, kind, sealedKey);
        }

        private static ProviderKeySlot FindKeySlot(Preferences prefs, string provider)
        {
            if (prefs == null || prefs.ProviderKeys == null || string.IsNullOrEmpty(provider)) return null;
            for (int i = 0; i < prefs.ProviderKeys.Length; i++)
            {
                ProviderKeySlot slot = prefs.ProviderKeys[i];
                if (slot != null && slot.Provider == provider) return slot;
            }
            return null;
        }

        private static void UpsertKeySlot(Preferences prefs, string provider, string sealedKey)
        {
            List<ProviderKeySlot> slots = new List<ProviderKeySlot>();
            if (prefs.ProviderKeys != null)
            {
                for (int i = 0; i < prefs.ProviderKeys.Length; i++)
                {
                    ProviderKeySlot existing = prefs.ProviderKeys[i];
                    if (existing != null && existing.Provider != provider) slots.Add(existing);
                }
            }
            if (!string.IsNullOrEmpty(sealedKey)) slots.Add(new ProviderKeySlot { Provider = provider, Key = sealedKey });
            prefs.ProviderKeys = slots.Count == 0 ? null : slots.ToArray();
        }

        internal static string KeyFor(Preferences prefs, string provider, Func<string, string> unprotect)
        {
            if (prefs == null || string.IsNullOrEmpty(provider) || unprotect == null) return null;
            ProviderKeySlot slot = FindKeySlot(prefs, provider);
            if (slot != null && !string.IsNullOrEmpty(slot.Key))
            {
                string stored = unprotect(slot.Key);
                if (!string.IsNullOrEmpty(stored)) return stored;
            }
            string nvidia = string.IsNullOrEmpty(prefs.NvidiaKey) ? null : unprotect(prefs.NvidiaKey);
            if (nvidia != null && Cloud.KindOf(nvidia) == provider) return nvidia;
            string paid = string.IsNullOrEmpty(prefs.PaidKey) ? null : unprotect(prefs.PaidKey);
            if (paid != null && Cloud.KindOf(paid) == provider) return paid;
            return null;
        }

        internal static void SetKey(Preferences prefs, string provider, string plainKey, int tier, Func<string, string> protect, Func<string, string> unprotect)
        {
            if (prefs == null || string.IsNullOrEmpty(provider) || protect == null) return;
            AdoptLegacyKeys(prefs, unprotect);
            string sealedKey = string.IsNullOrEmpty(plainKey) ? null : protect(plainKey);
            UpsertKeySlot(prefs, provider, sealedKey);
            prefs.BrainProviderKind = provider;
            if (tier == 1)
            {
                prefs.NvidiaKey = sealedKey;
                prefs.Tier = 1;
            }
            else if (tier == 2)
            {
                if (Plans.Is(provider) || provider == "claude-plan" || provider == "chatgpt-plan")
                {
                    prefs.PaidPlan = sealedKey;
                    prefs.PlanPicked = true;
                }
                else
                {
                    prefs.PaidKey = sealedKey;
                    prefs.PlanPicked = false;
                }
                prefs.Tier = 2;
            }
            prefs.TextKey = prefs.Tier == 1 ? prefs.NvidiaKey : prefs.Tier == 2 ? (prefs.PlanPicked ? prefs.PaidPlan : prefs.PaidKey) : null;
        }

        internal static void ForgetProviderKey(Preferences prefs, string provider, int tier, Func<string, string> unprotect)
        {
            if (prefs == null || string.IsNullOrEmpty(provider)) return;
            UpsertKeySlot(prefs, provider, null);
            ClearModels(prefs, provider, null);
            if (unprotect != null)
            {
                string nvidia = string.IsNullOrEmpty(prefs.NvidiaKey) ? null : unprotect(prefs.NvidiaKey);
                if (nvidia != null && Cloud.KindOf(nvidia) == provider)
                {
                    prefs.NvidiaKey = null;
                    prefs.NvidiaModel = null;
                }
                string paid = string.IsNullOrEmpty(prefs.PaidKey) ? null : unprotect(prefs.PaidKey);
                if (paid != null && Cloud.KindOf(paid) == provider)
                {
                    prefs.PaidKey = null;
                    prefs.PaidModel = null;
                }
                string plan = string.IsNullOrEmpty(prefs.PaidPlan) ? null : unprotect(prefs.PaidPlan);
                string planKind = Plans.KindOf(plan);
                if (planKind != null && (planKind == provider || (planKind == "claudecode" && provider == "claude-plan") || (planKind == "codex" && provider == "chatgpt-plan")))
                {
                    prefs.PaidPlan = null;
                    prefs.PlanModel = null;
                    prefs.PlanPicked = false;
                }
            }
            if (prefs.BrainProviderKind == provider) prefs.BrainProviderKind = null;
        }

        internal static int ActiveTier(Preferences prefs, Cloud remote)
        {
            if (prefs != null && (prefs.Tier == 0 || prefs.Tier == 1 || prefs.Tier == 2)) return prefs.Tier;
            if (remote == null) return 0;
            return Cloud.MediumKind(remote.Kind) ? 1 : 2;
        }

        internal static string PlanProviderId(string kind)
        {
            if (kind == "claudecode" || kind == "claude-plan") return "claude-plan";
            if (kind == "codex" || kind == "chatgpt-plan") return "chatgpt-plan";
            return null;
        }

        internal static string ActiveProviderId(Preferences prefs, Cloud remote, string serverAddress, Func<string, string> unprotect)
        {
            if (prefs != null && prefs.NoAi) return "no-ai";
            if (remote != null) return remote.Plan ? PlanProviderId(remote.Kind) : remote.Kind;
            int tier = ActiveTier(prefs, remote);
            if (tier == 2 && prefs != null && prefs.PlanPicked)
            {
                string plan = unprotect == null || string.IsNullOrEmpty(prefs.PaidPlan) ? null : Plans.KindOf(unprotect(prefs.PaidPlan));
                if (plan != null) return PlanProviderId(plan);
            }
            if (tier > 0 && prefs != null && ValidCloudKind(prefs.BrainProviderKind)) return prefs.BrainProviderKind;
            if (tier > 0 && prefs != null && unprotect != null)
            {
                string kind = Cloud.KindOf(unprotect(tier == 1 ? prefs.NvidiaKey : prefs.PaidKey));
                if (ValidCloudKind(kind)) return kind;
                return null;
            }
            if (tier == 0 && prefs != null)
            {
                string customId = EndpointIdOf(prefs.BrainProviderKind);
                if (customId != null && EndpointFor(prefs, customId) != null) return prefs.BrainProviderKind;
                if (serverAddress != null)
                {
                    ProviderEndpointEntry byAddr = EndpointByAddress(prefs, serverAddress);
                    return byAddr != null ? EndpointProviderId(byAddr.Id) : "new-custom";
                }
            }
            return "local";
        }

        internal static string RemoteBrainProvider(Preferences prefs, Cloud remote, string serverAddress, string activeModel, Func<string, string> unprotect)
        {
            if (prefs != null && prefs.NoAi) return null;
            if (remote != null) return remote.Plan ? PlanProviderId(remote.Kind) : remote.Kind;
            int tier = ActiveTier(prefs, remote);
            if (tier == 2 && prefs != null && prefs.PlanPicked)
            {
                string plan = unprotect == null || string.IsNullOrEmpty(prefs.PaidPlan) ? null : Plans.KindOf(unprotect(prefs.PaidPlan));
                if (plan != null) return PlanProviderId(plan);
            }
            if (tier > 0) return null;
            if (prefs != null)
            {
                string customId = EndpointIdOf(prefs.BrainProviderKind);
                if (customId != null && EndpointFor(prefs, customId) != null) return prefs.BrainProviderKind;
            }
            if (serverAddress != null) return "server";
            if (!string.IsNullOrEmpty(activeModel)) return "local";
            return null;
        }

        internal static string RemoteBrainState(Preferences prefs, Cloud remote, string serverAddress, string activeModel, string brainShown, string brainNoted, Func<string, string> scrub, Func<string, string> unprotect)
        {
            int tier = ActiveTier(prefs, remote);
            Func<string, string> clean = scrub ?? delegate(string text) { return text; };
            string provider = RemoteBrainProvider(prefs, remote, serverAddress, activeModel, unprotect);
            string model = prefs != null && prefs.NoAi ? null : activeModel;
            bool mediumKey = prefs != null && !string.IsNullOrEmpty(prefs.NvidiaKey);
            bool maxKey = prefs != null && (!string.IsNullOrEmpty(prefs.PaidKey) || (prefs.PlanPicked && !string.IsNullOrEmpty(prefs.PaidPlan)));
            return RemoteBrainKeys.State(tier, clean(brainShown), clean(brainNoted), mediumKey, maxKey, clean(provider), clean(model));
        }

        internal static string CapabilityLabel(Preferences prefs, Cloud remote, string serverAddress)
        {
            if (prefs != null && prefs.NoAi) return "No AI";
            if (remote != null && remote.Plan) return "Plan";
            if (remote != null && remote.Kind == "local") return "Local";
            int tier = ActiveTier(prefs, remote);
            if (remote != null) return (tier == 1 || (tier == 0 && Cloud.MediumKind(remote.Kind))) ? "Free" : "Paid";
            if (tier == 0 && (serverAddress != null || (prefs != null && EndpointIdOf(prefs.BrainProviderKind) != null && EndpointFor(prefs, EndpointIdOf(prefs.BrainProviderKind)) != null))) return "Your server";
            if (tier == 1) return "Free";
            if (tier == 2) return prefs != null && prefs.PlanPicked ? "Plan" : "Paid";
            return "Local";
        }

        internal static string GlassHomeBrainLabel(Preferences prefs, Cloud remote, string serverAddress)
        {
            return CapabilityLabel(prefs, remote, serverAddress).ToUpperInvariant();
        }

        internal static string GlassSetupBrainSummary(string brainCapability, string voiceMode)
        {
            if (string.IsNullOrEmpty(brainCapability) && string.IsNullOrEmpty(voiceMode)) return "Pick her brain and her voice";
            string brainText = string.IsNullOrEmpty(brainCapability) ? "No" : brainCapability.ToUpperInvariant();
            string voiceText = string.IsNullOrEmpty(voiceMode) ? "No" : voiceMode.ToUpperInvariant();
            return brainText + " brain · " + voiceText + " voice";
        }

        internal static string GlassSetupCardTitle(string capability, string brainNameText)
        {
            if (string.IsNullOrEmpty(capability)) return "LOCAL";
            return capability.ToUpperInvariant();
        }

        internal static string GlassSetupCardAbout(string capability, string brainNameText, string brainNoteText)
        {
            if (string.Equals(capability, "No AI", StringComparison.OrdinalIgnoreCase)) return "No AI · no brain at all";
            string name = (brainNameText ?? "").Trim();
            string note = (brainNoteText ?? "").Trim();
            if (name.Length > 0 && note.Length > 0) return name + " · " + note;
            return name.Length > 0 ? name : note;
        }

        internal static void KeepKeys(Preferences oldPrefs, Preferences freshPrefs)
        {
            if (oldPrefs == null || freshPrefs == null) return;
            freshPrefs.BrainProviderKind = oldPrefs.BrainProviderKind;
            if (oldPrefs.ProviderEndpoints != null)
            {
                ProviderEndpointEntry[] copied = new ProviderEndpointEntry[oldPrefs.ProviderEndpoints.Length];
                for (int i = 0; i < oldPrefs.ProviderEndpoints.Length; i++)
                {
                    ProviderEndpointEntry src = oldPrefs.ProviderEndpoints[i];
                    copied[i] = src == null ? null : new ProviderEndpointEntry { Id = src.Id, Name = src.Name, Address = src.Address, Key = src.Key, Credential = src.Credential };
                }
                freshPrefs.ProviderEndpoints = copied;
            }
            if (oldPrefs.ProviderModels != null)
            {
                ProviderModelEntry[] copied = new ProviderModelEntry[oldPrefs.ProviderModels.Length];
                for (int i = 0; i < oldPrefs.ProviderModels.Length; i++)
                {
                    ProviderModelEntry src = oldPrefs.ProviderModels[i];
                    copied[i] = src == null ? null : new ProviderModelEntry { Provider = src.Provider, Model = src.Model, Tier = src.Tier };
                }
                freshPrefs.ProviderModels = copied;
            }
            if (oldPrefs.ProviderKeys != null)
            {
                ProviderKeySlot[] copied = new ProviderKeySlot[oldPrefs.ProviderKeys.Length];
                for (int i = 0; i < oldPrefs.ProviderKeys.Length; i++)
                {
                    ProviderKeySlot src = oldPrefs.ProviderKeys[i];
                    copied[i] = src == null ? null : new ProviderKeySlot { Provider = src.Provider, Key = src.Key };
                }
                freshPrefs.ProviderKeys = copied;
            }
        }

        internal static string[] CollectSecrets(Preferences prefs, Func<string, string> unprotect)
        {
            if (prefs == null || unprotect == null) return new string[0];
            List<string> secrets = new List<string>();
            AddSecret(secrets, unprotect(prefs.VoiceKey));
            AddSecret(secrets, unprotect(prefs.TextKey));
            AddSecret(secrets, unprotect(prefs.NvidiaKey));
            AddSecret(secrets, unprotect(prefs.PaidKey));
            AddSecret(secrets, unprotect(prefs.ServerKey));
            AddSecret(secrets, unprotect(prefs.AsideKey));
            string legacyAddress, legacyKey;
            if (ParseLegacyProvider(prefs.BrainProvider, unprotect, out legacyAddress, out legacyKey)) AddSecret(secrets, legacyKey);
            if (prefs.ProviderKeys != null)
            {
                for (int i = 0; i < prefs.ProviderKeys.Length; i++)
                {
                    ProviderKeySlot slot = prefs.ProviderKeys[i];
                    if (slot != null && !string.IsNullOrEmpty(slot.Key)) AddSecret(secrets, unprotect(slot.Key));
                }
            }
            if (prefs.ProviderEndpoints != null)
            {
                for (int i = 0; i < prefs.ProviderEndpoints.Length; i++)
                {
                    ProviderEndpointEntry ep = prefs.ProviderEndpoints[i];
                    if (ep != null && !string.IsNullOrEmpty(ep.Key)) AddSecret(secrets, unprotect(ep.Key));
                }
            }
            return secrets.ToArray();
        }

        private static void AddSecret(List<string> secrets, string plain)
        {
            if (!string.IsNullOrEmpty(plain) && !Cloud.IsLuna(plain) && !secrets.Contains(plain)) secrets.Add(plain);
        }

        internal static readonly BrainProviderSpec[] Catalog =
        {
            new BrainProviderSpec("luna", "Free GPT-6 Luna", "Free", "Built-in cloud brain. No API key needed. 20 replies + 20 glances/day (up to 250/day with a Luna Pass).", false, false, false, null),
            new BrainProviderSpec("local", "Local", "Local", "Run models on your computer through Ollama.", false, false, false, null),
            new BrainProviderSpec("nvidia", "NVIDIA", "Free", "Free NVIDIA API key. Rate limited; good to try.", false, true, false, "https://build.nvidia.com/settings/api-keys"),
            new BrainProviderSpec("google", "Google AI Studio", "Free / Paid", "Google Gemini models on Free tier or Paid credits.", true, true, false, "https://aistudio.google.com/apikey"),
            new BrainProviderSpec("openrouter", "OpenRouter", "Free / Paid", "OpenRouter models on Free (:free) or Paid credits.", true, true, false, "https://openrouter.ai/keys"),
            new BrainProviderSpec("openai", "OpenAI", "Paid", "OpenAI API key with paid credits.", false, true, false, null),
            new BrainProviderSpec("anthropic", "Anthropic", "Paid", "Anthropic Claude API key with paid credits.", false, true, false, null),
            new BrainProviderSpec("deepseek", "DeepSeek", "Paid", "DeepSeek API key with paid credits.", false, true, false, null),
            new BrainProviderSpec("xai", "xAI", "Paid", "xAI Grok API key with paid credits.", false, true, false, null),
            new BrainProviderSpec("opencode", "OpenCode Go", "Paid", "Experimental: OpenCode Go plan key (oc_sk_...).", false, true, false, null),
            new BrainProviderSpec("claude-plan", "Claude plan", "Plan", "Use your retained Claude plan sign-in.", false, false, true, null),
            new BrainProviderSpec("chatgpt-plan", "ChatGPT plan", "Plan", "Use your retained ChatGPT plan sign-in.", false, false, true, null),
            new BrainProviderSpec("no-ai", "No AI", "No AI", "No brain runs, and nothing is sent anywhere.", false, false, false, null)
        };

        internal static BrainProviderSpec FindSpec(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (Catalog[i].Id == id) return Catalog[i];
            }
            return null;
        }

        internal static int DualTier(Preferences prefs, Cloud remote, string kind, int? pickedOverride)
        {
            if (pickedOverride.HasValue) return pickedOverride.Value == 2 ? 2 : 1;
            bool matchActive = (remote != null && remote.Kind == kind) || (prefs != null && prefs.BrainProviderKind == kind);
            if (matchActive && prefs != null && prefs.Tier == 2) return 2;
            return 1;
        }

        internal static string[] FilterCloudModels(string kind, int tier, string[] listed)
        {
            if (listed == null) return new string[0];
            if (kind == "openrouter" && tier == 1)
            {
                List<string> free = new List<string>();
                for (int i = 0; i < listed.Length; i++)
                {
                    if (!string.IsNullOrEmpty(listed[i]) && listed[i].EndsWith(":free", StringComparison.Ordinal)) free.Add(listed[i]);
                }
                return free.ToArray();
            }
            string[] copy = new string[listed.Length];
            Array.Copy(listed, copy, listed.Length);
            return copy;
        }

        internal static string ResolveSheetSelection(string currentSelectedId, string activeProviderId, string pendingCloudKind, bool customPending, ProviderEndpointEntry[] endpoints)
        {
            if (!string.IsNullOrEmpty(pendingCloudKind)) return pendingCloudKind;
            if (customPending || currentSelectedId == "new-custom") return "new-custom";
            string customId = EndpointIdOf(currentSelectedId);
            if (customId != null && EndpointFor(endpoints, customId) == null) return string.IsNullOrEmpty(activeProviderId) ? "local" : activeProviderId;
            if (!string.IsNullOrEmpty(currentSelectedId)) return currentSelectedId;
            return string.IsNullOrEmpty(activeProviderId) ? "local" : activeProviderId;
        }

        internal static string ResolveSheetSelection(string currentSelectedId, string activeProviderId, string pendingCloudKind, bool customPending, Preferences prefs)
        {
            return ResolveSheetSelection(currentSelectedId, activeProviderId, pendingCloudKind, customPending, prefs == null ? null : prefs.ProviderEndpoints);
        }

        internal static string CloudDetailStatus(Preferences prefs, string kind, int tier, bool connecting, string problem, Func<string, string> unprotect)
        {
            if (connecting) return "Checking key...";
            if (!string.IsNullOrEmpty(problem)) return problem;
            string key = KeyFor(prefs, kind, unprotect);
            if (!string.IsNullOrEmpty(key))
            {
                string tail = key.Length >= 4 ? key.Substring(key.Length - 4) : key;
                return "Key saved, ends " + tail;
            }
            return "Paste a brain API key and press Connect.";
        }

        internal static bool ShouldSwitchDualTier(bool hasSavedKey, bool activeProviderMatch, int currentDualTier, int targetTier, bool hasPendingKey)
        {
            if (!hasSavedKey || hasPendingKey) return false;
            return !activeProviderMatch || currentDualTier != targetTier;
        }

        internal static string ConnectModelFor(Preferences prefs, string provider, int tier, string incomingKey, List<string> found, string defaultModel, Func<string, string> unprotect)
        {
            if (string.IsNullOrEmpty(incomingKey) || found == null || string.IsNullOrEmpty(provider)) return defaultModel;
            string existingKey = KeyFor(prefs, provider, unprotect);
            if (!string.Equals(existingKey, incomingKey, StringComparison.Ordinal)) return defaultModel;
            string remembered = CloudModelFor(prefs, provider, tier);
            if (string.IsNullOrEmpty(remembered) || !found.Contains(remembered)) return defaultModel;
            if (provider == "openrouter" && tier == 1 && !remembered.EndsWith(":free", StringComparison.Ordinal)) return defaultModel;
            return remembered;
        }
    }
}
