using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
#if CROSS
using DeviceKey = System.Security.Cryptography.ECDsa;
#else
using DeviceKey = System.Security.Cryptography.CngKey;
#endif

namespace CapriDesktop
{
    internal sealed class MaxRedeemResult
    {
        internal bool Ok;
        internal string Code;
        internal DateTimeOffset Expires;
        internal string Message;
        internal int? Balance;
        internal int ChatLimit, GlanceLimit, WatchMin;
    }

    internal sealed class PointsServerResult
    {
        internal bool Ok;
        internal bool HasState;
        internal int Balance, Lifetime, Owned, Follows, Milestones, Flips, Amount, Flip, Payout, TreatId, TreatCount;
        internal int[] Today;
        internal bool[] Heads;
        internal Dictionary<int, int> Treats;
        internal bool HasEmber, EmberOpen;
        internal bool HasLuna, LunaOpen, LunaPassesOpen;
        internal string LunaTier, LunaResets;
        internal int LunaChatsLeft, LunaChatsMax, LunaGlancesLeft, LunaGlancesMax, LunaWatchMin, LunaStreak;
        internal long LunaExpires, LunaEnds;
        internal string Error, Message;
    }

    // Registers this computer with a P-256 device key (DPAPI-sealed on Windows, a file only they can read on Mac and Linux)
    // and redeems Max passes from the shared daily pool
    // on the Capri Worker (/max/device and /max/redeem).
    internal static class MaxPass
    {
        internal delegate string Transport(string path, string body, out int status);
        internal static Transport Run;
        internal static Func<bool> Allowed;
        internal const string OffMessage = "Points and rewards are off.";
        internal static bool Enabled { get { return Allowed == null || Allowed(); } }
        internal static string WorkerBase = "https://capri-reactions.lachydotmcg.workers.dev";
        internal static string DataDir;
        internal static Func<long> UtcNowMs;
        private static readonly object Gate = new object();
        private static long clockOffsetMs;
        private static string cachedDataDir;
        private static string cachedDeviceId;
        private static string cachedPublicKeyB64;
        private static DeviceKey cachedKey;
        private static readonly object SignGate = new object();

        private static void ClearKeyCacheLocked()
        {
            if (cachedKey != null)
            {
                try { cachedKey.Dispose(); } catch (Exception) { }
                cachedKey = null;
            }
            cachedDataDir = null;
            cachedDeviceId = null;
            cachedPublicKeyB64 = null;
        }

        internal static void ResetKeyCache()
        {
            lock (Gate) ClearKeyCacheLocked();
        }

        internal static void ResetClockOffset() { lock (Gate) clockOffsetMs = 0; }

        private static long LocalUtcMs()
        {
            Func<long> clock = UtcNowMs;
            return clock != null ? clock() : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        private static long SignedNowMs()
        {
            lock (Gate) return LocalUtcMs() + clockOffsetMs;
        }

        private static void ApplyServerClock(long serverMs)
        {
            if (serverMs <= 0) return;
            long offset = serverMs - LocalUtcMs();
            lock (Gate) clockOffsetMs = Math.Abs(offset) < 15000 ? 0 : offset;
        }

        private static long? ParseHttpDate(WebHeaderCollection headers)
        {
            if (headers == null) return null;
            string raw = headers["Date"];
            DateTimeOffset parsed;
            if (!string.IsNullOrEmpty(raw) && DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out parsed))
                return parsed.ToUnixTimeMilliseconds();
            return null;
        }

        private static void WriteAtomic(string path, byte[] bytes)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string temp = path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            try
            {
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(path))
                {
                    try { File.Replace(temp, path, null); }
                    catch (Exception) { File.Delete(path); File.Move(temp, path); }
                }
                else File.Move(temp, path);
            }
            catch (Exception)
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
                throw;
            }
        }

        private static void WriteAtomicText(string path, string text)
        {
            WriteAtomic(path, new UTF8Encoding(false).GetBytes(text ?? ""));
        }

        private static string ReadSavedId(string idPath)
        {
            if (!File.Exists(idPath)) return null;
            try
            {
                string existing = (File.ReadAllText(idPath, Encoding.UTF8) ?? "").Trim();
                Guid g;
                return existing.Length == 36 && Guid.TryParse(existing, out g) ? existing : null;
            }
            catch (Exception) { return null; }
        }

        private static string ReadSavedPub(string pubPath)
        {
            if (!File.Exists(pubPath)) return null;
            try
            {
                string existing = (File.ReadAllText(pubPath, Encoding.UTF8) ?? "").Trim();
                return existing.Length > 0 ? existing : null;
            }
            catch (Exception) { return null; }
        }

        private static void BackupStaleId(string dataDir, string oldId)
        {
            if (string.IsNullOrEmpty(dataDir) || string.IsNullOrEmpty(oldId)) return;
            try
            {
                string oldPath = Path.Combine(dataDir, "max-device.id.old");
                List<string> lines = new List<string>();
                if (File.Exists(oldPath))
                {
                    foreach (string line in File.ReadAllLines(oldPath, Encoding.UTF8))
                    {
                        string trimmed = (line ?? "").Trim();
                        if (trimmed.Length > 0 && !lines.Contains(trimmed)) lines.Add(trimmed);
                    }
                }
                if (!lines.Contains(oldId))
                {
                    lines.Add(oldId);
                    WriteAtomicText(oldPath, string.Join(Environment.NewLine, lines.ToArray()) + Environment.NewLine);
                }
            }
            catch (Exception) { }
        }

        private static void SaveDeviceFiles(string dataDir, string deviceId, string pub)
        {
            try { WriteAtomicText(Path.Combine(dataDir, "max-device.id"), deviceId); } catch (Exception) { }
            if (!string.IsNullOrEmpty(pub))
            {
                try { WriteAtomicText(Path.Combine(dataDir, "max-device.pub"), pub); } catch (Exception) { }
            }
        }

        private static void ConfirmDeviceBinding(string dataDir)
        {
            if (string.IsNullOrEmpty(dataDir)) return;
            string pubPath = Path.Combine(dataDir, "max-device.pub");
            if (File.Exists(pubPath)) return;
            lock (Gate)
            {
                if (File.Exists(pubPath)) return;
                try
                {
                    string pub;
                    bool created;
                    using (DeviceKey key = LoadOrCreateKey(dataDir, out pub, out created))
                    {
                        if (!created && !string.IsNullOrEmpty(pub))
                            WriteAtomicText(pubPath, pub);
                    }
                }
                catch (Exception) { }
            }
        }

        [DataContract]
        private sealed class DeviceReply
        {
            [DataMember(Name = "device")] public string Device;
            [DataMember(Name = "message")] public string Message;
            [DataMember(Name = "error")] public string Error;
        }

        [DataContract]
        private sealed class RedeemReply
        {
            [DataMember(Name = "code")] public string Code;
            [DataMember(Name = "pass")] public string Pass;
            [DataMember(Name = "expires")] public long Expires;
            [DataMember(Name = "balance")] public int? Balance;
            [DataMember(Name = "chat_limit")] public int ChatLimit;
            [DataMember(Name = "glance_limit")] public int GlanceLimit;
            [DataMember(Name = "watch_min")] public int WatchMin;
            [DataMember(Name = "message")] public string Message;
            [DataMember(Name = "error")] public string Error;
            [DataMember(Name = "reason")] public string Reason;
            [DataMember(Name = "server_time")] public long? ServerTime;
        }

        [DataContract]
        private sealed class LunaStateReply
        {
            [DataMember(Name = "tier")] public string Tier;
            [DataMember(Name = "chats_left")] public int ChatsLeft;
            [DataMember(Name = "chats_max")] public int ChatsMax;
            [DataMember(Name = "glances_left")] public int GlancesLeft;
            [DataMember(Name = "glances_max")] public int GlancesMax;
            [DataMember(Name = "watch_min")] public int WatchMin;
            [DataMember(Name = "streak")] public int Streak;
            [DataMember(Name = "expires")] public long Expires;
            [DataMember(Name = "ends")] public long Ends;
            [DataMember(Name = "resets")] public string Resets;
        }

        [DataContract]
        private sealed class PointsReply
        {
            [DataMember(Name = "ok")] public bool Ok;
            [DataMember(Name = "balance")] public int? Balance;
            [DataMember(Name = "lifetime")] public int Lifetime;
            [DataMember(Name = "owned")] public int Owned;
            [DataMember(Name = "follows")] public int Follows;
            [DataMember(Name = "milestones")] public int Milestones;
            [DataMember(Name = "flips")] public int Flips;
            [DataMember(Name = "today")] public int[] Today;
            [DataMember(Name = "amount")] public int Amount;
            [DataMember(Name = "flip")] public int Flip;
            [DataMember(Name = "heads")] public bool[] Heads;
            [DataMember(Name = "payout")] public int Payout;
            [DataMember(Name = "treat")] public int Treat;
            [DataMember(Name = "count")] public int Count;
            [DataMember(Name = "ember_open")] public bool? EmberOpen;
            [DataMember(Name = "luna_open")] public bool? LunaOpen;
            [DataMember(Name = "luna_passes_open")] public bool? LunaPassesOpen;
            [DataMember(Name = "luna_ends")] public long LunaEnds;
            [DataMember(Name = "luna")] public LunaStateReply Luna;
            [DataMember(Name = "message")] public string Message;
            [DataMember(Name = "error")] public string Error;
            [DataMember(Name = "reason")] public string Reason;
            [DataMember(Name = "server_time")] public long? ServerTime;
        }

        private static readonly Regex TreatsBlock = new Regex("\"treats\"\\s*:\\s*\\{([^}]*)\\}", RegexOptions.Compiled);
        private static readonly Regex TreatEntry = new Regex("\"(\\d+)\"\\s*:\\s*(\\d+)", RegexOptions.Compiled);

        private static Dictionary<int, int> ParseTreats(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            Match block = TreatsBlock.Match(raw);
            if (!block.Success) return null;
            Dictionary<int, int> map = new Dictionary<int, int>();
            foreach (Match m in TreatEntry.Matches(block.Groups[1].Value))
            {
                int id, count;
                if (int.TryParse(m.Groups[1].Value, out id) && int.TryParse(m.Groups[2].Value, out count))
                    map[id] = count;
            }
            return map;
        }

        private static readonly byte[] SealEntropy = Encoding.UTF8.GetBytes("capri-pts-seal-v1");

        internal static string SealLocal(int balance, int lifetime, int owned, int follows, int milestones)
        {
#if CROSS
            return null;
#else
            try
            {
                string raw = balance + "|" + lifetime + "|" + owned + "|" + follows + "|" + milestones;
                byte[] sealedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(raw), SealEntropy, DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(sealedBytes);
            }
            catch (Exception) { return null; }
#endif
        }

        internal static bool VerifyLocal(string seal, int balance, int lifetime, int owned, int follows, int milestones)
        {
            if (string.IsNullOrEmpty(seal)) return false;
#if CROSS
            return true;
#else
            try
            {
                byte[] plain = ProtectedData.Unprotect(Convert.FromBase64String(seal), SealEntropy, DataProtectionScope.CurrentUser);
                string expected = balance + "|" + lifetime + "|" + owned + "|" + follows + "|" + milestones;
                return string.Equals(Encoding.UTF8.GetString(plain), expected, StringComparison.Ordinal);
            }
            catch (Exception) { return false; }
#endif
        }

        private static string Base64Url(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

#if CROSS
        private static DeviceKey LoadOrCreateKey(string dataDir, out string publicKeyB64, out bool created)
        {
            created = false;
            string keyPath = Path.Combine(dataDir, "max-device.key");
            ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            string saved = SecretFile.Read(keyPath);
            bool loaded = false;
            if (saved != null)
            {
                try
                {
                    int read;
                    key.ImportPkcs8PrivateKey(Convert.FromBase64String(saved), out read);
                    loaded = key.KeySize == 256;
                }
                catch (Exception) { }
            }
            if (!loaded)
            {
                if (saved != null || File.Exists(keyPath))
                    Brain.Log("points", 0, "Max device key was unreadable; generating a fresh device key.");
                key.Dispose();
                key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                if (!SecretFile.Write(keyPath, Convert.ToBase64String(key.ExportPkcs8PrivateKey()), "Max pass key"))
                {
                    key.Dispose();
                    throw new IOException("Couldn't save Max pass key.");
                }
                created = true;
            }
            ECParameters point = key.ExportParameters(false);
            byte[] pub = new byte[65];
            pub[0] = 4;
            Buffer.BlockCopy(point.Q.X, 0, pub, 1, 32);
            Buffer.BlockCopy(point.Q.Y, 0, pub, 33, 32);
            publicKeyB64 = Base64Url(pub);
            return key;
        }
#else
        private static DeviceKey LoadOrCreateKey(string dataDir, out string publicKeyB64, out bool created)
        {
            created = false;
            string keyPath = Path.Combine(dataDir, "max-device.key");
            bool hadFile = File.Exists(keyPath);
            byte[] blob = null;
            if (hadFile)
            {
                try
                {
                    byte[] sealedBytes = File.ReadAllBytes(keyPath);
                    blob = ProtectedData.Unprotect(sealedBytes, null, DataProtectionScope.CurrentUser);
                }
                catch (Exception) { blob = null; }
            }
            CngKey key = null;
            if (blob != null && blob.Length >= 72)
            {
                try { key = CngKey.Import(blob, CngKeyBlobFormat.EccPrivateBlob); }
                catch (Exception) { key = null; }
            }
            if (key == null)
            {
                if (hadFile)
                    Brain.Log("points", 0, "Max device key could not be decrypted; generating a fresh device key.");
                CngKeyCreationParameters p = new CngKeyCreationParameters { ExportPolicy = CngExportPolicies.AllowPlaintextExport };
                key = CngKey.Create(CngAlgorithm.ECDsaP256, null, p);
                blob = key.Export(CngKeyBlobFormat.EccPrivateBlob);
                try
                {
                    byte[] sealedBytes = ProtectedData.Protect(blob, null, DataProtectionScope.CurrentUser);
                    WriteAtomic(keyPath, sealedBytes);
                }
                catch (Exception ex)
                {
                    key.Dispose();
                    Brain.Log("points", 0, "Failed to save Max device key: " + ex.Message);
                    throw;
                }
                created = true;
            }
            // BCRYPT_ECCKEY_BLOB: 4-byte magic + 4-byte cbKey (32) + X (32) + Y (32) + D (32).
            byte[] pub = new byte[65];
            pub[0] = 4;
            Buffer.BlockCopy(blob, 8, pub, 1, 64);
            publicKeyB64 = Base64Url(pub);
            return key;
        }
#endif

        private static string PostJson(string path, string body, out int status, out long? headerServerTime)
        {
            status = 0;
            headerServerTime = null;
            if (!Enabled) throw new BrainException(OffMessage, true);
            if (Run != null) return Run(path, body, out status);
            HttpWebRequest req = (HttpWebRequest)NetGate.Open(WorkerBase.TrimEnd('/') + path);
            req.Method = "POST";
            req.ContentType = "application/json";
            req.UserAgent = "Capri-Desktop";
            req.Headers["capri-max"] = "1";
            req.Timeout = 15000;
            req.ReadWriteTimeout = 15000;
            byte[] data = Encoding.UTF8.GetBytes(body);
            req.ContentLength = data.Length;
            using (Stream s = NetGate.Stream(req)) s.Write(data, 0, data.Length);
            try
            {
                using (HttpWebResponse resp = NetGate.Response(req, redirects: false))
                {
                    status = (int)resp.StatusCode;
                    headerServerTime = ParseHttpDate(resp.Headers);
                    using (StreamReader r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return r.ReadToEnd();
                }
            }
            catch (WebException ex)
            {
                HttpWebResponse err = ex.Response as HttpWebResponse;
                if (err != null)
                {
                    using (err)
                    {
                        status = (int)err.StatusCode;
                        headerServerTime = ParseHttpDate(err.Headers);
                        using (StreamReader r = new StreamReader(err.GetResponseStream(), Encoding.UTF8)) return r.ReadToEnd();
                    }
                }
                throw;
            }
        }

        private static T Parse<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                    return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(ms);
            }
            catch (Exception) { return null; }
        }

        private static DeviceKey GetCachedKeyLocked(string dataDir, out string publicKeyB64, out bool created, bool reload)
        {
            if (!reload && cachedKey != null && !string.IsNullOrEmpty(cachedPublicKeyB64)
                && string.Equals(cachedDataDir, dataDir, StringComparison.OrdinalIgnoreCase))
            {
                publicKeyB64 = cachedPublicKeyB64;
                created = false;
                return cachedKey;
            }
            ClearKeyCacheLocked();
            DeviceKey loaded = LoadOrCreateKey(dataDir, out publicKeyB64, out created);
            cachedDataDir = dataDir;
            cachedPublicKeyB64 = publicKeyB64;
            cachedKey = loaded;
            return loaded;
        }

        internal static string EnsureDevice(string dataDir, out string error)
        {
            return EnsureDevice(dataDir, out error, false);
        }

        private static string EnsureDevice(string dataDir, out string error, bool forceRefresh)
        {
            error = null;
            if (!Enabled) { error = OffMessage; return null; }
            if (string.IsNullOrEmpty(dataDir)) { error = "No Capri data folder."; return null; }
            if (!forceRefresh)
            {
                string quickId = cachedDeviceId;
                if (quickId != null && cachedKey != null && string.Equals(cachedDataDir, dataDir, StringComparison.OrdinalIgnoreCase))
                    return quickId;
            }
            lock (Gate)
            {
                string idPath = Path.Combine(dataDir, "max-device.id");
                string pubPath = Path.Combine(dataDir, "max-device.pub");
                string pub;
                bool created;
                try { GetCachedKeyLocked(dataDir, out pub, out created, forceRefresh); }
                catch (Exception)
                {
                    error = "Couldn't save this PC's device key.";
                    return null;
                }
                string existing = !forceRefresh && cachedDeviceId != null && string.Equals(cachedDataDir, dataDir, StringComparison.OrdinalIgnoreCase)
                    ? cachedDeviceId
                    : ReadSavedId(idPath);
                string savedPub = ReadSavedPub(pubPath);
                bool keyChanged = created || (!string.IsNullOrEmpty(savedPub) && !string.Equals(savedPub, pub, StringComparison.Ordinal));
                if (!forceRefresh && !keyChanged && existing != null)
                {
                    cachedDeviceId = existing;
                    return existing;
                }
                try
                {
                    int status;
                    long? headerServerTime;
                    string raw = PostJson("/max/device", "{\"public_key\":\"" + pub + "\"}", out status, out headerServerTime);
                    if (headerServerTime.HasValue && Math.Abs(headerServerTime.Value - SignedNowMs()) > 60000)
                        ApplyServerClock(headerServerTime.Value);
                    DeviceReply reply = Parse<DeviceReply>(raw);
                    if (status == 200 && reply != null && !string.IsNullOrEmpty(reply.Device))
                    {
                        if (existing != null && !string.Equals(existing, reply.Device, StringComparison.Ordinal))
                        {
                            BackupStaleId(dataDir, existing);
                            Brain.Log("points", 0, "Device ID updated after key mismatch; previous ID kept in max-device.id.old.");
                        }
                        SaveDeviceFiles(dataDir, reply.Device, pub);
                        cachedDeviceId = reply.Device;
                        return reply.Device;
                    }
                    error = (reply != null && !string.IsNullOrEmpty(reply.Message)) ? reply.Message
                        : (reply != null && !string.IsNullOrEmpty(reply.Error)) ? reply.Error
                        : "Couldn't register this PC for Max passes.";
                    return null;
                }
                catch (Exception)
                {
                    error = "Couldn't reach the Max pass server.";
                    return null;
                }
            }
        }

        internal static void RegisterInBackground(string dataDir)
        {
            if (!Enabled || string.IsNullOrEmpty(dataDir)) return;
            try { string ignored; EnsureDevice(dataDir, out ignored); } catch (Exception) { }
        }

        private static string SignPayload(string dataDir, string payload)
        {
            byte[] data = Encoding.UTF8.GetBytes(payload);
            DeviceKey key;
            lock (Gate)
            {
                string pub;
                bool created;
                key = GetCachedKeyLocked(dataDir, out pub, out created, false);
            }
            lock (SignGate)
            {
#if CROSS
                return Base64Url(key.SignData(data, HashAlgorithmName.SHA256));
#else
                using (ECDsaCng dsa = new ECDsaCng(key))
                {
                    dsa.HashAlgorithm = CngAlgorithm.Sha256;
                    byte[] rawSig = dsa.SignData(data);
                    return Base64Url(rawSig);
                }
#endif
            }
        }

        private static string Sha256Hex(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(bytes ?? new byte[0]);
                StringBuilder sb = new StringBuilder(digest.Length * 2);
                for (int i = 0; i < digest.Length; i++) sb.Append(digest[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        internal static bool SignLunaRequest(HttpWebRequest request, string method, string path, byte[] bodyBytes, out string error, out long signedAt, bool forceRefresh = false)
        {
            error = null;
            signedAt = 0;
            string dir = DataDir;
            string device = EnsureDevice(dir, out error, forceRefresh);
            if (device == null) return false;
            string nonce = Guid.NewGuid().ToString("D");
            long ts = SignedNowMs();
            signedAt = ts;
            string purpose = "luna\n" + Sha256Hex(bodyBytes);
            string payload = "capri-max-v1\n" + method + "\n" + path + "\n" + device + "\n" + ts + "\n" + nonce + "\n" + purpose;
            string sig;
            try { sig = SignPayload(dir, payload); }
            catch (Exception) { error = "Couldn't access this PC's device key."; return false; }
            request.Headers["capri-device"] = device;
            request.Headers["capri-max-time"] = ts.ToString(CultureInfo.InvariantCulture);
            request.Headers["capri-max-nonce"] = nonce;
            request.Headers["capri-max-signature"] = sig;
            return true;
        }

        internal static bool TrySyncClockFromHeaders(WebHeaderCollection headers, long signedAt)
        {
            long? serverTime = ParseHttpDate(headers);
            if (serverTime.HasValue && Math.Abs(serverTime.Value - signedAt) > 60000)
            {
                ApplyServerClock(serverTime.Value);
                return true;
            }
            return false;
        }

        private static string SignProofJson(string dataDir, string path, string device, string purpose, out long signedAt)
        {
            string nonce = Guid.NewGuid().ToString("D");
            long ts = SignedNowMs();
            signedAt = ts;
            string payload = "capri-max-v1\nPOST\n" + path + "\n" + device + "\n" + ts + "\n" + nonce + "\n" + purpose;
            string sig = SignPayload(dataDir, payload);
            return "{\"timestamp\":" + ts + ",\"nonce\":\"" + nonce + "\",\"signature\":\"" + sig + "\"}";
        }

        private static PointsServerResult PostPoints(string dataDir, string path, string purpose, string extraFields)
        {
            if (!Enabled) return new PointsServerResult { Message = OffMessage };
            string regError;
            string device = EnsureDevice(dataDir, out regError);
            if (device == null) return new PointsServerResult { Ok = false, Message = regError ?? "Couldn't reach the points server." };
            bool retriedClock = false, retriedKey = false;
            while (true)
            {
                long signedAt;
                string proof;
                try { proof = SignProofJson(dataDir, path, device, purpose, out signedAt); }
                catch (Exception) { return new PointsServerResult { Ok = false, Message = "Couldn't access this PC's device key." }; }
                string json = "{\"device\":\"" + device + "\"" + (string.IsNullOrEmpty(extraFields) ? "" : "," + extraFields) + ",\"proof\":" + proof + "}";
                try
                {
                    int status;
                    long? headerServerTime;
                    string raw = PostJson(path, json, out status, out headerServerTime);
                    PointsReply reply = Parse<PointsReply>(raw);
                    if (reply == null) return new PointsServerResult { Ok = false, Message = "Couldn't read points server response." };
                    if (status == 401 && string.Equals(reply.Error, "bad_proof", StringComparison.Ordinal))
                    {
                        long? serverTime = reply.ServerTime.HasValue ? reply.ServerTime : headerServerTime;
                        if (!retriedClock && serverTime.HasValue && (string.Equals(reply.Reason, "clock_skew", StringComparison.Ordinal) || Math.Abs(serverTime.Value - signedAt) > 60000))
                        {
                            ApplyServerClock(serverTime.Value);
                            Brain.Log("points", 0, "PC clock offset detected (" + (serverTime.Value - LocalUtcMs()) + " ms); retrying " + path + " with synced time.");
                            retriedClock = true;
                            continue;
                        }
                        if (!retriedKey && !string.Equals(reply.Reason, "clock_skew", StringComparison.Ordinal) && !string.Equals(reply.Reason, "replay", StringComparison.Ordinal))
                        {
                            retriedKey = true;
                            string recoverErr;
                            string recovered = EnsureDevice(dataDir, out recoverErr, true);
                            if (!string.IsNullOrEmpty(recovered) && !string.Equals(recovered, device, StringComparison.Ordinal))
                            {
                                device = recovered;
                                continue;
                            }
                        }
                        Brain.Log("points", 0, "Device proof refused (" + (reply.Reason ?? "unknown") + ") on " + path + ".");
                    }
                    else if (status > 0 && status != 401)
                    {
                        if (headerServerTime.HasValue && Math.Abs(headerServerTime.Value - SignedNowMs()) > 60000)
                            ApplyServerClock(headerServerTime.Value);
                        ConfirmDeviceBinding(dataDir);
                    }
                    return new PointsServerResult
                    {
                        Ok = status == 200 && reply.Ok,
                        HasState = reply.Balance.HasValue,
                        Balance = reply.Balance ?? 0,
                        Lifetime = reply.Lifetime,
                        Owned = reply.Owned,
                        Follows = reply.Follows,
                        Milestones = reply.Milestones,
                        Flips = reply.Flips,
                        Today = reply.Today,
                        Amount = reply.Amount,
                        Flip = reply.Flip,
                        Heads = reply.Heads,
                        Payout = reply.Payout,
                        TreatId = reply.Treat,
                        TreatCount = reply.Count,
                        Treats = ParseTreats(raw),
                        HasEmber = reply.EmberOpen.HasValue,
                        EmberOpen = reply.EmberOpen.HasValue && reply.EmberOpen.Value,
                        HasLuna = reply.LunaOpen.HasValue || reply.LunaPassesOpen.HasValue || reply.Luna != null,
                        LunaOpen = reply.LunaOpen.HasValue ? reply.LunaOpen.Value : true,
                        LunaPassesOpen = reply.LunaPassesOpen.HasValue ? reply.LunaPassesOpen.Value : true,
                        LunaTier = reply.Luna != null ? reply.Luna.Tier : null,
                        LunaChatsLeft = reply.Luna != null ? reply.Luna.ChatsLeft : 0,
                        LunaChatsMax = reply.Luna != null ? reply.Luna.ChatsMax : 0,
                        LunaGlancesLeft = reply.Luna != null ? reply.Luna.GlancesLeft : 0,
                        LunaGlancesMax = reply.Luna != null ? reply.Luna.GlancesMax : 0,
                        LunaWatchMin = reply.Luna != null && reply.Luna.WatchMin > 0 ? reply.Luna.WatchMin : 30,
                        LunaStreak = reply.Luna != null && reply.Luna.Streak > 0 ? reply.Luna.Streak : 1,
                        LunaExpires = reply.Luna != null ? reply.Luna.Expires : 0,
                        LunaEnds = reply.LunaEnds > 0 ? reply.LunaEnds : (reply.Luna != null ? reply.Luna.Ends : 0),
                        LunaResets = reply.Luna != null ? reply.Luna.Resets : null,
                        Error = reply.Error,
                        Message = reply.Message
                    };
                }
                catch (Exception)
                {
                    return new PointsServerResult { Ok = false, Message = "Couldn't reach the points server." };
                }
            }
        }

        internal static PointsServerResult PointsState(string dataDir)
        {
            return PostPoints(dataDir, "/points/state", "state", null);
        }

        internal static PointsServerResult PointsEarn(string dataDir, string kind, int id, bool doubleFlip)
        {
            string purpose = "earn\n" + kind + "\n" + id + "\n" + (doubleFlip ? "1" : "0");
            string fields = "\"kind\":\"" + kind + "\",\"id\":" + id + ",\"double_flip\":" + (doubleFlip ? "true" : "false");
            return PostPoints(dataDir, "/points/earn", purpose, fields);
        }

        internal static PointsServerResult PointsBuy(string dataDir, int item)
        {
            return PostPoints(dataDir, "/points/buy", "buy\n" + item, "\"item\":" + item);
        }

        internal static PointsServerResult PointsTreat(string dataDir, int treatId)
        {
            return PostPoints(dataDir, "/points/treat", "treat\n" + treatId, "\"treat\":" + treatId);
        }

        internal static PointsServerResult PointsFlip(string dataDir, int stake, int coins)
        {
            return PostPoints(dataDir, "/points/flip", "flip\n" + stake + "\n" + coins, "\"stake\":" + stake + ",\"coins\":" + coins);
        }

        internal static MaxRedeemResult Redeem(string dataDir, int passIndex)
        {
            if (!Enabled) return new MaxRedeemResult { Message = OffMessage };
            string regError;
            string device = EnsureDevice(dataDir, out regError);
            if (device == null) return new MaxRedeemResult { Ok = false, Message = regError ?? "Couldn't register this PC." };
            string pass = passIndex == 5 ? "luna_week" : passIndex == 4 ? "luna_day" : passIndex == 3 ? "ember_day" : passIndex == 2 ? "ember_hour" : passIndex == 1 ? "day" : "hour";
            string redemption = Guid.NewGuid().ToString("D");
            bool retriedClock = false, retriedKey = false;
            while (true)
            {
                long signedAt;
                string proof;
                try { proof = SignProofJson(dataDir, "/max/redeem", device, pass + "\n" + redemption, out signedAt); }
                catch (Exception) { return new MaxRedeemResult { Ok = false, Message = "Couldn't access this PC's device key." }; }
                string json = "{\"device\":\"" + device + "\",\"pass\":\"" + pass + "\",\"redemption\":\"" + redemption + "\",\"proof\":" + proof + "}";
                try
                {
                    int status;
                    long? headerServerTime;
                    string raw = PostJson("/max/redeem", json, out status, out headerServerTime);
                    RedeemReply reply = Parse<RedeemReply>(raw);
                    if (status == 401 && reply != null && string.Equals(reply.Error, "bad_proof", StringComparison.Ordinal))
                    {
                        long? serverTime = reply.ServerTime.HasValue ? reply.ServerTime : headerServerTime;
                        if (!retriedClock && serverTime.HasValue && (string.Equals(reply.Reason, "clock_skew", StringComparison.Ordinal) || Math.Abs(serverTime.Value - signedAt) > 60000))
                        {
                            ApplyServerClock(serverTime.Value);
                            Brain.Log("points", 0, "PC clock offset detected (" + (serverTime.Value - LocalUtcMs()) + " ms); retrying /max/redeem with synced time.");
                            retriedClock = true;
                            continue;
                        }
                        if (!retriedKey && !string.Equals(reply.Reason, "clock_skew", StringComparison.Ordinal) && !string.Equals(reply.Reason, "replay", StringComparison.Ordinal))
                        {
                            retriedKey = true;
                            string recoverErr;
                            string recovered = EnsureDevice(dataDir, out recoverErr, true);
                            if (!string.IsNullOrEmpty(recovered) && !string.Equals(recovered, device, StringComparison.Ordinal))
                            {
                                device = recovered;
                                continue;
                            }
                        }
                        Brain.Log("points", 0, "Device proof refused (" + (reply.Reason ?? "unknown") + ") on /max/redeem.");
                    }
                    else if (status > 0 && status != 401)
                    {
                        if (headerServerTime.HasValue && Math.Abs(headerServerTime.Value - SignedNowMs()) > 60000)
                            ApplyServerClock(headerServerTime.Value);
                        ConfirmDeviceBinding(dataDir);
                    }
                    if (status == 200 && reply != null && !string.IsNullOrEmpty(reply.Code))
                    {
                        DateTimeOffset exp = reply.Expires > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(reply.Expires) : DateTimeOffset.UtcNow.AddHours(passIndex == 5 ? 168 : (passIndex == 1 || passIndex == 3 || passIndex == 4) ? 24 : 1);
                        return new MaxRedeemResult { Ok = true, Code = reply.Code, Expires = exp, Balance = reply.Balance, ChatLimit = reply.ChatLimit, GlanceLimit = reply.GlanceLimit, WatchMin = reply.WatchMin };
                    }
                    string msg = (reply != null && !string.IsNullOrEmpty(reply.Message)) ? reply.Message
                        : (reply != null && !string.IsNullOrEmpty(reply.Error)) ? reply.Error
                        : "Couldn't redeem a Max pass right now.";
                    return new MaxRedeemResult { Ok = false, Message = msg, Balance = reply != null ? reply.Balance : null };
                }
                catch (Exception)
                {
                    return new MaxRedeemResult { Ok = false, Message = "Couldn't reach the Max pass server." };
                }
            }
        }
    }
}
