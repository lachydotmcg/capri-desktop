using System;
using System.Collections.Generic;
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
        private static readonly object Gate = new object();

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
            [DataMember(Name = "message")] public string Message;
            [DataMember(Name = "error")] public string Error;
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
            [DataMember(Name = "message")] public string Message;
            [DataMember(Name = "error")] public string Error;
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
        private static DeviceKey LoadOrCreateKey(string dataDir, out string publicKeyB64)
        {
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
                key.Dispose();
                key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                SecretFile.Write(keyPath, Convert.ToBase64String(key.ExportPkcs8PrivateKey()), "Max pass key");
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
        private static DeviceKey LoadOrCreateKey(string dataDir, out string publicKeyB64)
        {
            string keyPath = Path.Combine(dataDir, "max-device.key");
            byte[] blob = null;
            if (File.Exists(keyPath))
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
                CngKeyCreationParameters p = new CngKeyCreationParameters { ExportPolicy = CngExportPolicies.AllowPlaintextExport };
                key = CngKey.Create(CngAlgorithm.ECDsaP256, null, p);
                blob = key.Export(CngKeyBlobFormat.EccPrivateBlob);
                try
                {
                    Directory.CreateDirectory(dataDir);
                    byte[] sealedBytes = ProtectedData.Protect(blob, null, DataProtectionScope.CurrentUser);
                    File.WriteAllBytes(keyPath, sealedBytes);
                }
                catch (Exception) { }
            }
            // BCRYPT_ECCKEY_BLOB: 4-byte magic + 4-byte cbKey (32) + X (32) + Y (32) + D (32).
            byte[] pub = new byte[65];
            pub[0] = 4;
            Buffer.BlockCopy(blob, 8, pub, 1, 64);
            publicKeyB64 = Base64Url(pub);
            return key;
        }
#endif

        private static string PostJson(string path, string body, out int status)
        {
            status = 0;
            if (!Enabled) throw new BrainException(OffMessage, true);
            if (Run != null) return Run(path, body, out status);
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(WorkerBase.TrimEnd('/') + path);
            req.Method = "POST";
            req.ContentType = "application/json";
            req.UserAgent = "Capri-Desktop";
            req.Headers["capri-max"] = "1";
            req.Timeout = 15000;
            req.ReadWriteTimeout = 15000;
            byte[] data = Encoding.UTF8.GetBytes(body);
            req.ContentLength = data.Length;
            using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    status = (int)resp.StatusCode;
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

        internal static string EnsureDevice(string dataDir, out string error)
        {
            error = null;
            if (!Enabled) { error = OffMessage; return null; }
            if (string.IsNullOrEmpty(dataDir)) { error = "No Capri data folder."; return null; }
            lock (Gate)
            {
                string idPath = Path.Combine(dataDir, "max-device.id");
                string pub;
                using (DeviceKey key = LoadOrCreateKey(dataDir, out pub))
                {
                    if (File.Exists(idPath))
                    {
                        try
                        {
                            string existing = (File.ReadAllText(idPath, Encoding.UTF8) ?? "").Trim();
                            Guid g;
                            if (existing.Length == 36 && Guid.TryParse(existing, out g)) return existing;
                        }
                        catch (Exception) { }
                    }
                    try
                    {
                        int status;
                        string raw = PostJson("/max/device", "{\"public_key\":\"" + pub + "\"}", out status);
                        DeviceReply reply = Parse<DeviceReply>(raw);
                        if (status == 200 && reply != null && !string.IsNullOrEmpty(reply.Device))
                        {
                            try { File.WriteAllText(idPath, reply.Device, new UTF8Encoding(false)); } catch (Exception) { }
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
        }

        internal static void RegisterInBackground(string dataDir)
        {
            if (!Enabled || string.IsNullOrEmpty(dataDir)) return;
            try { string ignored; EnsureDevice(dataDir, out ignored); } catch (Exception) { }
        }

        private static string SignProofJson(string dataDir, string path, string device, string purpose)
        {
            string nonce = Guid.NewGuid().ToString("D");
            long ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string payload = "capri-max-v1\nPOST\n" + path + "\n" + device + "\n" + ts + "\n" + nonce + "\n" + purpose;
            string sig;
            lock (Gate)
            {
                string pub;
#if CROSS
                using (ECDsa dsa = LoadOrCreateKey(dataDir, out pub))
                    sig = Base64Url(dsa.SignData(Encoding.UTF8.GetBytes(payload), HashAlgorithmName.SHA256));
#else
                using (CngKey key = LoadOrCreateKey(dataDir, out pub))
                using (ECDsaCng dsa = new ECDsaCng(key))
                {
                    dsa.HashAlgorithm = CngAlgorithm.Sha256;
                    byte[] rawSig = dsa.SignData(Encoding.UTF8.GetBytes(payload));
                    sig = Base64Url(rawSig);
                }
#endif
            }
            return "{\"timestamp\":" + ts + ",\"nonce\":\"" + nonce + "\",\"signature\":\"" + sig + "\"}";
        }

        private static PointsServerResult PostPoints(string dataDir, string path, string purpose, string extraFields)
        {
            if (!Enabled) return new PointsServerResult { Message = OffMessage };
            string regError;
            string device = EnsureDevice(dataDir, out regError);
            if (device == null) return new PointsServerResult { Ok = false, Message = regError ?? "Couldn't reach the points server." };
            string proof = SignProofJson(dataDir, path, device, purpose);
            string json = "{\"device\":\"" + device + "\"" + (string.IsNullOrEmpty(extraFields) ? "" : "," + extraFields) + ",\"proof\":" + proof + "}";
            try
            {
                int status;
                string raw = PostJson(path, json, out status);
                PointsReply reply = Parse<PointsReply>(raw);
                if (reply == null) return new PointsServerResult { Ok = false, Message = "Couldn't read points server response." };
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
                    Error = reply.Error,
                    Message = reply.Message
                };
            }
            catch (Exception)
            {
                return new PointsServerResult { Ok = false, Message = "Couldn't reach the points server." };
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
            string pass = passIndex == 3 ? "ember_day" : passIndex == 2 ? "ember_hour" : passIndex == 1 ? "day" : "hour";
            string redemption = Guid.NewGuid().ToString("D");
            string proof = SignProofJson(dataDir, "/max/redeem", device, pass + "\n" + redemption);
            string json = "{\"device\":\"" + device + "\",\"pass\":\"" + pass + "\",\"redemption\":\"" + redemption + "\",\"proof\":" + proof + "}";
            try
            {
                int status;
                string raw = PostJson("/max/redeem", json, out status);
                RedeemReply reply = Parse<RedeemReply>(raw);
                if (status == 200 && reply != null && !string.IsNullOrEmpty(reply.Code))
                {
                    DateTimeOffset exp = reply.Expires > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(reply.Expires) : DateTimeOffset.UtcNow.AddHours((passIndex == 1 || passIndex == 3) ? 24 : 1);
                    return new MaxRedeemResult { Ok = true, Code = reply.Code, Expires = exp, Balance = reply.Balance };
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
