using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    // A reason she can say out loud. Anything else that goes wrong is told as a plain connection problem.
    internal sealed class AppImageUpdateException : Exception
    {
        internal AppImageUpdateException(string message, bool readOnly = false) : base(message) { ReadOnly = readOnly; }
        // The AppImage's folder can't be written at all, so a restart can never work this session.
        internal readonly bool ReadOnly;
    }

    internal sealed class LinuxUpdateReady
    {
        internal string Version;
        internal string Path;
        internal string AppImage;
        internal string Hash;
        internal long Size;
        internal bool Mac;
    }

    internal sealed class LinuxUpdatePlan
    {
        internal string Version;
        internal string AppUrl;
        internal string SumsUrl;
        internal long Size;
    }

    // Kelv's AppImage updater (12 Nov). Only a Capri started straight from its AppImage replaces itself; a tarball, a
    // package or a source build belongs to whoever put it there, so those still get the release page. Like Windows, she
    // downloads quietly when a newer release is out, and nothing changes on disk beside the AppImage until they pick
    // Restart Capri to update.
    internal static class LinuxAppImageUpdater
    {
        internal static readonly string AppName = NameFor(RuntimeInformation.ProcessArchitecture);
        internal const string SumsName = "SHA256SUMS.txt";
        private const long Largest = 512L * 1024 * 1024;
        private static readonly string[] RuntimeNames = { "APPIMAGE", "APPDIR", "OWD", "ARGV0", "APPIMAGE_UUID" };

        [DataContract]
        internal sealed class ReleaseDocument
        {
            [DataMember(Name = "tag_name")] internal string Tag;
            [DataMember(Name = "draft")] internal bool Draft;
            [DataMember(Name = "prerelease")] internal bool Prerelease;
            [DataMember(Name = "assets")] internal ReleaseFile[] Assets;
        }

        [DataContract]
        internal sealed class ReleaseFile
        {
            [DataMember(Name = "name")] internal string Name;
            [DataMember(Name = "browser_download_url")] internal string Url;
            [DataMember(Name = "size")] internal long Size;
        }

        // The AppImage she was started from, or null when she wasn't started from one.
        internal static string Image()
        {
            if (!OperatingSystem.IsLinux()) return null;
            string image = Environment.GetEnvironmentVariable("APPIMAGE");
            if (string.IsNullOrEmpty(image) || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APPDIR")) || !Path.IsPathRooted(image)) return null;
            if (!string.Equals(Limbs.SelfPath(), image, StringComparison.Ordinal) || !File.Exists(image)) return null;
            return Path.GetFullPath(image);
        }

        internal static string NameFor(Architecture cpu)
        {
            if (cpu == Architecture.X64) return "Capri-linux-x64.AppImage";
            if (cpu == Architecture.Arm64) return "Capri-linux-arm64.AppImage";
            return null;
        }

        // Null when the release isn't newer than mine. Throws for a release she shouldn't install.
        internal static LinuxUpdatePlan Pick(string json, Version mine, string name)
        {
            ReleaseDocument release = null;
            try { using (MemoryStream input = new MemoryStream(Encoding.UTF8.GetBytes(json ?? ""))) release = (ReleaseDocument)new DataContractJsonSerializer(typeof(ReleaseDocument)).ReadObject(input); }
            catch (Exception) { }
            if (release == null || Pet.ReleaseVersion(release.Tag) == null) throw new AppImageUpdateException("GitHub's answer didn't name a Capri version.");
            if (release.Draft || release.Prerelease) throw new AppImageUpdateException("That release isn't finished yet.");
            string version = Pet.Newer(release.Tag, mine);
            if (version == null) return null;
            ReleaseFile app = name == null ? null : Find(release.Assets, name), sums = Find(release.Assets, SumsName);
            if (app == null) throw new AppImageUpdateException("Capri " + version + " has no Linux AppImage for this computer's CPU.");
            if (sums == null) throw new AppImageUpdateException("Capri " + version + " has no checksum list, so I won't install it.");
            if (app.Size <= 0 || app.Size > Largest) throw new AppImageUpdateException("The AppImage's size looks wrong, so I won't install it.");
            if (!Official(app.Url) || !Official(sums.Url)) throw new AppImageUpdateException("The AppImage isn't on Capri's GitHub releases, so I won't install it.");
            return new LinuxUpdatePlan { Version = version, AppUrl = app.Url, SumsUrl = sums.Url, Size = app.Size };
        }

        internal static ReleaseFile Find(ReleaseFile[] assets, string name)
        {
            ReleaseFile found = null;
            if (assets == null) return null;
            foreach (ReleaseFile asset in assets)
                if (asset != null && string.Equals(asset.Name, name, StringComparison.Ordinal))
                {
                    if (found != null) throw new AppImageUpdateException("The release lists " + name + " twice, so I won't install it.");
                    found = asset;
                }
            return found;
        }

        // The same addresses the Windows updater takes: https on github.com, under this repo's release downloads.
        internal static bool Official(string address)
        {
            Uri uri;
            return Uri.TryCreate(address, UriKind.Absolute, out uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host == "github.com" && uri.IsDefaultPort
                && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 && uri.Query.Length == 0
                && uri.AbsolutePath.StartsWith("/lachydotmcg/capri-desktop/releases/download/", StringComparison.Ordinal)
                && !uri.AbsolutePath.Contains("/../", StringComparison.Ordinal);
        }

        // GitHub sends release files on to its download host. Like Windows, she follows a move only to another https address.
        internal static Uri Moved(Uri from, string location)
        {
            Uri next;
            if (string.IsNullOrEmpty(location) || !Uri.TryCreate(from, location, out next) || next.Scheme != Uri.UriSchemeHttps || next.UserInfo.Length != 0)
                throw new AppImageUpdateException("The download moved somewhere I won't follow.");
            return next;
        }

        internal static string Checksum(string text, string name, string what = "the AppImage")
        {
            string found = null;
            foreach (string line in (text ?? "").Split('\n'))
            {
                Match match = Regex.Match(line.TrimEnd('\r'), @"^([a-fA-F0-9]{64})[ \t]+\*?(.+)$");
                if (!match.Success || !string.Equals(match.Groups[2].Value, name, StringComparison.Ordinal)) continue;
                if (found != null) throw new AppImageUpdateException("The checksum list names " + what + " twice, so I won't install it.");
                found = match.Groups[1].Value.ToLowerInvariant();
            }
            if (found == null) throw new AppImageUpdateException("The checksum list doesn't include " + what + ", so I won't install it.");
            return found;
        }

        // Downloads and checks the newer AppImage into her data folder. Null when there's nothing newer.
        internal static LinuxUpdateReady Prepare(string json, string dataFolder, Version mine)
        {
            string image = Image(), name = AppName;
            if (image == null || name == null) return null;
            string directory = Path.Combine(dataFolder, "updates");
            LinuxUpdatePlan plan = Pick(json, mine, name);
            if (plan == null) { Tidy(directory, null); return null; }
            string sums;
            using (MemoryStream memory = new MemoryStream())
            {
                Fetch(plan.SumsUrl, memory, 1024 * 1024, -1);
                sums = Encoding.UTF8.GetString(memory.ToArray());
            }
            string hash = Checksum(sums, name);
            Directory.CreateDirectory(directory);
            string destination = Path.Combine(directory, "Capri-" + plan.Version + ".AppImage");
            Tidy(directory, destination);
            LinuxUpdateReady ready = new LinuxUpdateReady { Version = plan.Version, Path = destination, AppImage = image, Hash = hash, Size = plan.Size };
            if (File.Exists(destination))
            {
                if (Matches(destination, plan.Size, hash)) return ready;
                File.Delete(destination);
            }
            string partial = destination + ".partial";
            try
            {
                using (FileStream target = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    Fetch(plan.AppUrl, target, plan.Size, plan.Size);
                    target.Flush(true);
                }
                if (!Matches(partial, plan.Size, hash)) throw new AppImageUpdateException("The download didn't match its checksum, so I won't install it.");
                File.Move(partial, destination, true);
                return ready;
            }
            finally { if (File.Exists(partial)) File.Delete(partial); }
        }

        // Older downloads and leftover partial files go, so the folder holds one AppImage at most.
        private static void Tidy(string directory, string keep)
        {
            if (!Directory.Exists(directory)) return;
            foreach (string file in Directory.GetFiles(directory, "Capri-*.AppImage*"))
                if (!string.Equals(file, keep, StringComparison.Ordinal))
                    try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        internal static void Fetch(string address, Stream target, long limit, long expected, Func<string, bool> trusted = null, string outside = "The AppImage isn't on Capri's GitHub releases, so I won't install it.")
        {
            if (!(trusted ?? Official)(address)) throw new AppImageUpdateException(outside);
            Uri uri = new Uri(address);
            using (CancellationTokenSource stop = new CancellationTokenSource(TimeSpan.FromMinutes(10)))
            using (HttpClientHandler handler = new HttpClientHandler { AllowAutoRedirect = false })
            using (HttpClient client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) })
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Capri-Desktop");
                for (int hop = 0; hop < 6; hop++)
                {
                    NetGate.Demand(uri, "updates");
                    using (HttpResponseMessage response = client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, stop.Token).GetAwaiter().GetResult())
                    {
                        int status = (int)response.StatusCode;
                        if (status == 301 || status == 302 || status == 303 || status == 307 || status == 308)
                        {
                            uri = Moved(uri, response.Headers.Location == null ? null : response.Headers.Location.OriginalString);
                            continue;
                        }
                        long? length = response.Content.Headers.ContentLength;
                        if (status != 200 || (length.HasValue && length.Value > limit) || (expected >= 0 && length.HasValue && length.Value != expected))
                            throw new AppImageUpdateException("The download didn't come through whole. I'll try again later.");
                        using (Stream source = response.Content.ReadAsStream(stop.Token))
                        {
                            byte[] buffer = new byte[65536];
                            long total = 0;
                            int count;
                            while ((count = source.ReadAsync(buffer, 0, buffer.Length, stop.Token).GetAwaiter().GetResult()) > 0)
                            {
                                total += count;
                                if (total > limit) throw new AppImageUpdateException("The download was bigger than the release said, so I stopped it.");
                                target.Write(buffer, 0, count);
                            }
                            if ((expected >= 0 && total != expected) || (length.HasValue && total != length.Value))
                                throw new AppImageUpdateException("The download didn't come through whole. I'll try again later.");
                        }
                        return;
                    }
                }
            }
            throw new AppImageUpdateException("The download moved too many times.");
        }

        internal static bool Matches(string path, long size, string hash)
        {
            using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (SHA256 sha = SHA256.Create())
                return file.Length == size && string.Equals(Convert.ToHexString(sha.ComputeHash(file)), hash, StringComparison.OrdinalIgnoreCase);
        }

        // Copies the checked AppImage beside the old one while she's still running, so a folder she can't write to or a full
        // disk is said out loud instead of after she's gone. Then a small sh script waits for her to close, swaps the two
        // files, and starts the new one.
        internal static Process Install(LinuxUpdateReady update, int parent, string log)
        {
            if (update == null || parent <= 0 || !File.Exists(update.Path)) throw new AppImageUpdateException("The download is gone. Check for updates again.");
            if (!Matches(update.Path, update.Size, update.Hash)) throw new AppImageUpdateException("The download didn't match its checksum, so I won't install it. Check for updates again.");
            string app = update.AppImage;
            if (!File.Exists(app)) throw new AppImageUpdateException("The AppImage I started from isn't there any more.");
            string folder = Path.GetDirectoryName(app);
            string next = app + ".capri-new";
            try
            {
                if (File.Exists(next)) File.Delete(next);
                using (FileStream source = new FileStream(update.Path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (FileStream target = new FileStream(next, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    source.CopyTo(target);
                    target.Flush(true);
                }
                File.SetUnixFileMode(next, CopyMode(File.GetUnixFileMode(app)));
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Drop(next);
                if (ReadOnlyError(error)) throw new AppImageUpdateException(folder + " is read-only for me, so I can't swap the AppImage there.", true);
                if (FullError(error)) throw new AppImageUpdateException("The disk with the AppImage is full, so I couldn't copy the update next to it.");
                throw new AppImageUpdateException("I couldn't copy the update next to the AppImage.");
            }
            if (!Matches(next, update.Size, update.Hash)) { Drop(next); throw new AppImageUpdateException("The copy next to the AppImage didn't match its checksum, so I left the old one alone."); }
            ProcessStartInfo start = new ProcessStartInfo("/bin/sh") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = folder };
            foreach (string part in new[] { "-c", Script, "capri-update", app, next, parent.ToString(System.Globalization.CultureInfo.InvariantCulture), log ?? "/dev/null", update.Version })
                start.ArgumentList.Add(part);
            string appDir = Environment.GetEnvironmentVariable("APPDIR");
            Clean(start.Environment, appDir, appDir != null && appDir.Contains("/appimage_extracted_", StringComparison.Ordinal));
            Process helper = null;
            try { helper = Process.Start(start); }
            catch (Exception) { }
            if (helper == null) { Drop(next); throw new AppImageUpdateException("The update helper didn't start, so nothing changed."); }
            return helper;
        }

        internal static void Drop(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); else if (Directory.Exists(path)) Directory.Delete(path, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        // .NET on Linux gives EACCES and EPERM as UnauthorizedAccessException and other errors as an IOException whose
        // HResult is the errno: 30 is EROFS, 28 ENOSPC, 122 EDQUOT.
        internal static bool ReadOnlyError(Exception error)
        {
            return error is UnauthorizedAccessException || (error is IOException && (error.HResult == 30 || (error.Message ?? "").Contains("Read-only file system", StringComparison.Ordinal)));
        }

        internal static bool FullError(Exception error)
        {
            return error is IOException && (error.HResult == 28 || error.HResult == 122 || (error.Message ?? "").Contains("No space left", StringComparison.Ordinal) || (error.Message ?? "").Contains("quota", StringComparison.OrdinalIgnoreCase));
        }

        // The copy is about to be run, so nobody but its owner may write to it, whatever the AppImage's own mode was.
        internal static UnixFileMode CopyMode(UnixFileMode app)
        {
            return (app | UnixFileMode.UserRead | UnixFileMode.UserExecute) & ~(UnixFileMode.GroupWrite | UnixFileMode.OtherWrite | UnixFileMode.SetUser | UnixFileMode.SetGroup);
        }

        // The last line the swap script wrote says this version was tried and the old one put back, and nobody has been told.
        internal static bool RolledBack(string log, string version)
        {
            string last = null;
            foreach (string line in (log ?? "").Split('\n')) if (line.Trim().Length > 0) last = line.Trim();
            return last != null && version != null && last.Contains("Capri " + version + " didn't take", StringComparison.Ordinal) && last.EndsWith("so the old one is back.", StringComparison.Ordinal);
        }

        internal static string ToldLine(string version)
        {
            return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + " Told them Capri " + version + " didn't take.\n";
        }

        // The new AppImage starts clean: none of the old one's runtime variables, and nothing that points into its mount,
        // which is gone once she closes. An extract-and-run start keeps that mode, since FUSE may be missing.
        internal static void Clean(IDictionary<string, string> environment, string appDir, bool extracted)
        {
            foreach (string name in RuntimeNames) environment.Remove(name);
            string mount = (appDir ?? "").TrimEnd('/');
            if (mount.Length > 1 && mount.StartsWith("/", StringComparison.Ordinal))
                foreach (string name in new List<string>(environment.Keys))
                {
                    string value = environment[name];
                    if (value == null) continue;
                    List<string> kept = new List<string>();
                    bool changed = false;
                    foreach (string entry in value.Split(':'))
                    {
                        if (entry == mount || entry.StartsWith(mount + "/", StringComparison.Ordinal)) changed = true;
                        else kept.Add(entry);
                    }
                    if (!changed) continue;
                    if (kept.Count == 0 || (kept.Count == 1 && kept[0].Length == 0)) environment.Remove(name);
                    else environment[name] = string.Join(":", kept);
                }
            if (extracted) environment["APPIMAGE_EXTRACT_AND_RUN"] = "1";
        }

        // $1 the AppImage, $2 the checked copy beside it, $3 her process id, $4 the log, $5 the new version. Every path is
        // quoted and every file command takes --, so spaces and odd characters stay part of the name. A line ending
        // "so the old one is back." is what RolledBack looks for.
        internal const string Script = @"app=$1
next=$2
parent=$3
log=$4
version=$5
backup=""$app.capri-backup.$$""
note() { printf '%s %s\n' ""$(date '+%Y-%m-%d %H:%M:%S')"" ""$*"" >>""$log"" 2>/dev/null || :; }
launch() { nohup ""$1"" >/dev/null 2>&1 & child=$!; }
waited=0
while kill -0 ""$parent"" 2>/dev/null; do
    waited=$((waited + 1))
    if [ ""$waited"" -gt 600 ]; then
        rm -f -- ""$next""
        note ""Capri was still open after 2 minutes, so nothing changed.""
        exit 1
    fi
    sleep 0.2 2>/dev/null || sleep 1
done
if ! mv -f -- ""$app"" ""$backup""; then
    rm -f -- ""$next""
    note ""Couldn't move $app aside, so nothing changed.""
    launch ""$app""
    exit 1
fi
if ! mv -f -- ""$next"" ""$app""; then
    mv -f -- ""$backup"" ""$app""
    rm -f -- ""$next""
    note ""Capri $version didn't take: it couldn't be put in place, so the old one is back.""
    launch ""$app""
    exit 1
fi
launch ""$app""
sleep 4
if kill -0 ""$child"" 2>/dev/null; then
    rm -f -- ""$backup""
    note ""Updated $app to Capri $version.""
    exit 0
fi
if mv -f -- ""$backup"" ""$app""; then
    note ""Capri $version didn't take: it closed within 4 seconds, so the old one is back.""
else
    note ""Capri $version closed within 4 seconds. The old one is at $backup.""
fi
launch ""$app""
exit 1
";

        // Window-free, with no network: addresses, the checksum list, which releases she takes, the environment the new
        // AppImage starts with, and on Linux and Mac the swap script itself on fake AppImages in a temp folder.
        internal static void Checks(List<string> checks)
        {
            string[] good = {
                "https://github.com/lachydotmcg/capri-desktop/releases/download/v0.9.1/Capri-linux-x64.AppImage",
                "https://github.com/lachydotmcg/capri-desktop/releases/download/v0.9.1/SHA256SUMS.txt",
            };
            string[] bad = {
                null, "", "not a url",
                "http://github.com/lachydotmcg/capri-desktop/releases/download/v0.9.1/Capri-linux-x64.AppImage",
                "https://github.com:8443/lachydotmcg/capri-desktop/releases/download/v0.9.1/Capri-linux-x64.AppImage",
                "https://user@github.com/lachydotmcg/capri-desktop/releases/download/v0.9.1/Capri-linux-x64.AppImage",
                "https://github.com.evil.example/lachydotmcg/capri-desktop/releases/download/v0.9.1/Capri-linux-x64.AppImage",
                "https://evil.example/lachydotmcg/capri-desktop/releases/download/v0.9.1/Capri-linux-x64.AppImage",
                "https://github.com/someone/capri-desktop/releases/download/v0.9.1/Capri-linux-x64.AppImage",
                "https://github.com/lachydotmcg/capri-desktop/releases/download/../../someone/x/releases/download/a",
                "https://github.com/lachydotmcg/capri-desktop/releases/download/v0.9.1/Capri-linux-x64.AppImage#x",
                "https://github.com/lachydotmcg/capri-desktop/releases/download/v0.9.1/Capri-linux-x64.AppImage?x=1",
                "https://github.com/lachydotmcg/capri-desktop/archive/v0.9.1.zip",
                "file:///lachydotmcg/capri-desktop/releases/download/v0.9.1/Capri-linux-x64.AppImage",
            };
            foreach (string address in good) if (!Official(address)) throw new Exception("A real release address was refused: " + address);
            foreach (string address in bad) if (Official(address)) throw new Exception("An address outside Capri's releases was taken: " + address);
            Uri asset = new Uri(good[0]);
            if (Moved(asset, "https://release-assets.githubusercontent.com/x?sig=1").Host != "release-assets.githubusercontent.com" || Moved(asset, "/elsewhere").AbsoluteUri != "https://github.com/elsewhere")
                throw new Exception("A move to an https address was refused.");
            foreach (string location in new[] { null, "", "http://release-assets.githubusercontent.com/x", "https://a:b@release-assets.githubusercontent.com/x", "ftp://example.com/x" })
            {
                bool refused = false;
                try { Moved(asset, location); } catch (AppImageUpdateException) { refused = true; }
                if (!refused) throw new Exception("A move she shouldn't follow was taken: " + location);
            }
            checks.Add("PASS appimage update addresses: only https github.com under capri-desktop's release downloads, with no port, user, query or fragment; a move goes only to https");

            string x64 = NameFor(Architecture.X64), arm64 = NameFor(Architecture.Arm64);
            if (x64 != "Capri-linux-x64.AppImage" || arm64 != "Capri-linux-arm64.AppImage" || NameFor(Architecture.X86) != null || NameFor(Architecture.Arm) != null)
                throw new Exception("The AppImage for a CPU was named wrongly.");
            checks.Add("PASS appimage per CPU: x64 takes Capri-linux-x64.AppImage, arm64 takes Capri-linux-arm64.AppImage, 32-bit CPUs take none; on " + RuntimeInformation.ProcessArchitecture + " she looks for " + (AppName ?? "none"));

            string a = new string('a', 64), b = new string('B', 64), c = new string('c', 64);
            var sums = new Dictionary<string, string>
            {
                { a + " Capri.exe\n" + b + " Capri-linux-x64.AppImage\n", b.ToLowerInvariant() },
                { a + "  Capri.exe\r\n" + c + "  Capri-linux-x64.AppImage\r\n", c },
                { c + " *Capri-linux-x64.AppImage", c },
                { a + "\tCapri-linux-x64.AppImage\n" + b + " Capri-linux-x64.AppImage.zsync\n", a },
                { a + " Capri-linux-arm64.AppImage\n" + c + " Capri-linux-x64.AppImage\n", c },
            };
            foreach (KeyValuePair<string, string> pair in sums)
                if (Checksum(pair.Key, x64) != pair.Value) throw new Exception("The checksum list was misread: " + pair.Key.Replace("\n", "|"));
            string mixed = a + " Capri-linux-x64.AppImage\n" + b + " Capri-linux-arm64.AppImage\n" + c + " Capri-linux-arm64.tar.gz\n";
            if (Checksum(mixed, x64) != a || Checksum(mixed, arm64) != b.ToLowerInvariant()) throw new Exception("A checksum list with both CPUs gave one CPU the other's hash.");
            foreach (string text in new[] { "", null, a + " Capri.exe\n", a + " Capri-linux-x64.AppImage\n" + b + " Capri-linux-x64.AppImage\n", "abc Capri-linux-x64.AppImage\n", a + " capri-linux-x64.appimage\n", a + " Capri-linux-arm64.AppImage\n" })
            {
                bool refused = false;
                try { Checksum(text, x64); } catch (AppImageUpdateException) { refused = true; }
                if (!refused) throw new Exception("A checksum list without exactly one AppImage line was taken: " + (text ?? "null").Replace("\n", "|"));
            }
            bool armRefused = false;
            try { Checksum(a + " Capri-linux-x64.AppImage\n", arm64); } catch (AppImageUpdateException) { armRefused = true; }
            if (!armRefused) throw new Exception("An arm64 Capri took the x64 AppImage's checksum.");
            checks.Add("PASS appimage checksum list: one or two spaces, a tab, CRLF and a leading star read; each CPU gets its own line; the name missing, listed twice, in other case or only for the other CPU is refused");

            Version mine = new Version(0, 9, 0, 0);
            Func<string, string, string> release = (tag, rest) => "{\"tag_name\":\"" + tag + "\",\"draft\":false,\"prerelease\":false,\"assets\":[" + rest + "]}";
            Func<string, long, string> file = (name, size) => "{\"name\":\"" + name + "\",\"size\":" + size + ",\"browser_download_url\":\"https://github.com/lachydotmcg/capri-desktop/releases/download/v9/" + name + "\"}";
            string both = file(x64, 59394552) + "," + file(SumsName, 596);
            foreach (string tag in new[] { "v0.8.9", "v0.9.0", "0.9.0.0", "v0.1.12" })
                if (Pick(release(tag, both), mine, x64) != null) throw new Exception("An older or the same release was offered: " + tag);
            LinuxUpdatePlan plan = Pick(release("v0.9.1", both), mine, x64);
            if (plan == null || plan.Version != "0.9.1" || plan.Size != 59394552 || !plan.AppUrl.EndsWith("/" + x64, StringComparison.Ordinal) || !plan.SumsUrl.EndsWith("/" + SumsName, StringComparison.Ordinal))
                throw new Exception("A newer release wasn't picked up whole.");
            if (Pick(release("v0.9.0.1", both), mine, x64)?.Version != "0.9.0.1" || Pick(release("V1.0", both), mine, x64)?.Version != "1.0.0") throw new Exception("A four-part or two-part newer version was missed.");
            string every = file(x64, 59394552) + "," + file(arm64, 57000000) + "," + file("Capri-linux-arm64.tar.gz", 50000000) + "," + file(SumsName, 700);
            LinuxUpdatePlan onX64 = Pick(release("v0.9.1", every), mine, x64), onArm64 = Pick(release("v0.9.1", every), mine, arm64);
            if (onX64 == null || !onX64.AppUrl.EndsWith("/" + x64, StringComparison.Ordinal) || onX64.Size != 59394552
                || onArm64 == null || !onArm64.AppUrl.EndsWith("/" + arm64, StringComparison.Ordinal) || onArm64.Size != 57000000)
                throw new Exception("A release with both CPUs' AppImages gave a CPU the wrong one.");
            var refusals = new Dictionary<string, string>
            {
                { "junk tag", release("nightly", both) }, { "suffix tag", release("v0.9.1-beta", both) }, { "five parts", release("v0.9.1.0.1", both) },
                { "no tag", "{\"assets\":[" + both + "]}" }, { "not json", "not json" }, { "nothing", null },
                { "draft", release("v0.9.1", both).Replace("\"draft\":false", "\"draft\":true") },
                { "prerelease", release("v0.9.1", both).Replace("\"prerelease\":false", "\"prerelease\":true") },
                { "no appimage", release("v0.9.1", file(SumsName, 596)) },
                { "no checksum list", release("v0.9.1", file(x64, 59394552)) },
                { "appimage twice", release("v0.9.1", both + "," + file(x64, 59394552)) },
                { "checksum list twice", release("v0.9.1", both + "," + file(SumsName, 596)) },
                { "empty appimage", release("v0.9.1", file(x64, 0) + "," + file(SumsName, 596)) },
                { "oversize appimage", release("v0.9.1", file(x64, Largest + 1) + "," + file(SumsName, 596)) },
                { "foreign address", release("v0.9.1", both.Replace("https://github.com/lachydotmcg/", "https://github.com/someone/")) },
                { "only the arm64 appimage", release("v0.9.1", file(arm64, 57000000) + "," + file(SumsName, 596)) },
            };
            foreach (KeyValuePair<string, string> pair in refusals)
            {
                bool refused = false;
                try { Pick(pair.Value, mine, x64); } catch (AppImageUpdateException) { refused = true; }
                if (!refused) throw new Exception("A release she shouldn't install was taken: " + pair.Key);
            }
            var otherCpu = new Dictionary<string, string> { { "only the x64 appimage", arm64 }, { "no appimage for a 32-bit CPU", NameFor(Architecture.Arm) } };
            foreach (KeyValuePair<string, string> pair in otherCpu)
            {
                bool refused = false;
                try { Pick(release("v0.9.1", pair.Key == "only the x64 appimage" ? both : every), mine, pair.Value); } catch (AppImageUpdateException) { refused = true; }
                if (!refused) throw new Exception("A release she shouldn't install was taken: " + pair.Key);
            }
            checks.Add("PASS appimage releases: older, same, newer, four-part and junk versions; with both CPUs' AppImages each CPU takes its own; a draft, a prerelease, a missing AppImage or checksum list, only the other CPU's AppImage, either listed twice, and an empty or oversize AppImage are refused");

            string folder = Path.Combine(Path.GetTempPath(), "capri-appimage-check-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string sample = Path.Combine(folder, "sample.AppImage");
                File.WriteAllText(sample, "capri");
                string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("capri")));
                if (!Matches(sample, 5, hash.ToLowerInvariant()) || Matches(sample, 6, hash) || Matches(sample, 5, new string('0', 64))) throw new Exception("The size and SHA-256 check disagreed with a known file.");
                checks.Add("PASS appimage download check: the right size and SHA-256 pass, a wrong size or hash fails");

                string mount = "/tmp/.mount_CapriAb12";
                var environment = new Dictionary<string, string>
                {
                    { "APPIMAGE", "/home/me/Apps/Capri-linux-x64.AppImage" }, { "APPDIR", mount }, { "OWD", "/home/me" }, { "ARGV0", "./Capri" }, { "APPIMAGE_UUID", "x" },
                    { "PATH", mount + "/usr/bin:/usr/local/bin:/usr/bin" }, { "LD_LIBRARY_PATH", mount + "/usr/lib" }, { "XDG_DATA_DIRS", "/usr/share:" + mount + "/usr/share" },
                    { "PYTHONHOME", mount }, { "NEAR", mount + "Z/usr/bin" }, { "HOME", "/home/me" }, { "WAYLAND_DISPLAY", "wayland-1" },
                };
                Clean(environment, mount + "/", false);
                string left = string.Join(",", new List<string>(environment.Keys));
                if (left != "PATH,XDG_DATA_DIRS,NEAR,HOME,WAYLAND_DISPLAY" || environment["PATH"] != "/usr/local/bin:/usr/bin" || environment["XDG_DATA_DIRS"] != "/usr/share" || environment["NEAR"] != mount + "Z/usr/bin")
                    throw new Exception("The new AppImage would start with the old one's variables: " + left);
                var plain = new Dictionary<string, string> { { "PATH", "/usr/bin:/bin" } };
                Clean(plain, "/", true);
                if (plain["PATH"] != "/usr/bin:/bin" || plain["APPIMAGE_EXTRACT_AND_RUN"] != "1") throw new Exception("A root APPDIR emptied PATH, or extract-and-run was lost.");
                checks.Add("PASS appimage restart environment: the runtime's variables and anything inside the old mount go, PATH keeps the rest, extract-and-run carries over");

                var modes = new Dictionary<UnixFileMode, UnixFileMode>
                {
                    { (UnixFileMode)Convert.ToInt32("755", 8), (UnixFileMode)Convert.ToInt32("755", 8) },
                    { (UnixFileMode)Convert.ToInt32("777", 8), (UnixFileMode)Convert.ToInt32("755", 8) },
                    { (UnixFileMode)Convert.ToInt32("664", 8), (UnixFileMode)Convert.ToInt32("744", 8) },
                    { (UnixFileMode)Convert.ToInt32("4777", 8), (UnixFileMode)Convert.ToInt32("755", 8) },
                    { (UnixFileMode)Convert.ToInt32("600", 8), (UnixFileMode)Convert.ToInt32("700", 8) },
                };
                foreach (KeyValuePair<UnixFileMode, UnixFileMode> pair in modes)
                    if (CopyMode(pair.Key) != pair.Value) throw new Exception("The copy's mode from " + Convert.ToString((int)pair.Key, 8) + " was " + Convert.ToString((int)CopyMode(pair.Key), 8));
                checks.Add("PASS appimage copy mode: owner can read and run it, group and others never write to it, setuid and setgid go");

                if (!ReadOnlyError(new UnauthorizedAccessException("denied")) || !ReadOnlyError(new IOException("x", 30)) || !ReadOnlyError(new IOException("Read-only file system : '/opt/x'"))
                    || ReadOnlyError(new IOException("x", 28)) || ReadOnlyError(new IOException("No space left on device")) || ReadOnlyError(new IOException("x", 5))
                    || !FullError(new IOException("x", 28)) || !FullError(new IOException("x", 122)) || !FullError(new IOException("No space left on device : '/x'"))
                    || FullError(new IOException("x", 30)) || FullError(new UnauthorizedAccessException("denied")) || FullError(new IOException("x", 5)))
                    throw new Exception("A read-only folder and a full disk were told apart wrongly.");
                if (!new AppImageUpdateException("x", true).ReadOnly || new AppImageUpdateException("x").ReadOnly) throw new Exception("The read-only mark was lost.");
                checks.Add("PASS appimage copy errors: no write access and a read-only filesystem count as read-only, a full disk or quota as full, anything else as neither");

                string rolled = "2026-11-13 09:00:00 Capri 9.9.9 didn't take: it closed within 4 seconds, so the old one is back.\n";
                if (!RolledBack(rolled, "9.9.9") || !RolledBack(rolled + "\n\n", "9.9.9") || RolledBack(rolled, "9.9.10") || RolledBack(rolled, null) || RolledBack("", "9.9.9") || RolledBack(null, "9.9.9")
                    || RolledBack(rolled + "2026-11-13 09:01:00 Updated /x to Capri 9.9.9.\n", "9.9.9") || RolledBack(rolled + ToldLine("9.9.9"), "9.9.9")
                    || !RolledBack("2026-11-13 09:00:00 Capri 9.9.9 didn't take: it couldn't be put in place, so the old one is back.", "9.9.9")
                    || RolledBack("2026-11-13 09:00:00 Capri 9.9.9 closed within 4 seconds. The old one is at /x.capri-backup.1.", "9.9.9"))
                    throw new Exception("The update log was read back wrongly.");
                checks.Add("PASS appimage rollback notice: a last log line saying this version didn't take is told once; another version, a later success or a told line is not");

                if (OperatingSystem.IsWindows()) { checks.Add("LIMIT appimage swap script runs only on Linux and Mac"); return; }
                Process syntax = Process.Start(new ProcessStartInfo("/bin/sh") { ArgumentList = { "-n", "-c", Script }, UseShellExecute = false });
                if (!syntax.WaitForExit(10000) || syntax.ExitCode != 0) throw new Exception("sh -n rejected the swap script.");
                string odd = Path.Combine(folder, "dir with 'quotes' and -dash");
                Directory.CreateDirectory(odd);
                string app = Path.Combine(odd, "-Capri it's.AppImage"), log = Path.Combine(folder, "update.log");
                Func<string, string, int> swap = (fresh, version) =>
                {
                    File.WriteAllText(app, "#!/bin/sh\nsleep 6\n");
                    File.SetUnixFileMode(app, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                    File.WriteAllText(app + ".capri-new", fresh);
                    File.SetUnixFileMode(app + ".capri-new", UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                    Process parent = Process.Start(new ProcessStartInfo("/bin/sh") { ArgumentList = { "-c", "sleep 1" }, UseShellExecute = false });
                    var start = new ProcessStartInfo("/bin/sh") { UseShellExecute = false };
                    foreach (string part in new[] { "-c", Script, "capri-update", app, app + ".capri-new", parent.Id.ToString(), log, "9.9.9" }) start.ArgumentList.Add(part);
                    Process helper = Process.Start(start);
                    if (!helper.WaitForExit(30000)) { helper.Kill(); throw new Exception("The swap script didn't finish (" + version + ")."); }
                    parent.WaitForExit(1000);
                    return helper.ExitCode;
                };
                string working = "#!/bin/sh\n# new\nsleep 6\n";
                if (swap(working, "working") != 0 || File.ReadAllText(app) != working || File.Exists(app + ".capri-new") || Directory.GetFiles(odd, "*capri-backup*").Length != 0 || !File.ReadAllText(log).Contains("to Capri 9.9.9.") || RolledBack(File.ReadAllText(log), "9.9.9"))
                    throw new Exception("The swap script didn't put a working AppImage in place cleanly: " + File.ReadAllText(log));
                string broken = "#!/bin/sh\nexit 3\n";
                if (swap(broken, "broken") != 1 || File.ReadAllText(app) != "#!/bin/sh\nsleep 6\n" || File.Exists(app + ".capri-new") || Directory.GetFiles(odd, "*capri-backup*").Length != 0 || !RolledBack(File.ReadAllText(log), "9.9.9"))
                    throw new Exception("The swap script didn't roll a broken AppImage back, or its log line can't be read back: " + File.ReadAllText(log));
                checks.Add("PASS appimage swap script: sh -n passes; with spaces, quotes and a leading dash in the path it waits for her, swaps, starts the new one and keeps it, or puts the old one back when the new one dies and logs it so she can tell them");
            }
            finally { try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
    }
}
