using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
#if !CROSS
using System.CodeDom.Compiler;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.CSharp;
#endif

namespace CapriDesktop
{
    // Code mods' files, approvals, starting and stopping, shared by both apps. Each app compiles them its own way: Windows with
    // its own C# compiler, Mac and Linux with Roslyn (cross/ModCompiler.cs).
    internal sealed partial class Mods
    {
        internal const string CodeExtension = ".capri-code";
        private const int LargestCode = 1024 * 1024;
        private const string ApprovedFile = "approved.txt";
        private static readonly Regex HeaderLine = new Regex(@"^//\s*([a-z-]+)\s*:\s*(.*?)\s*$");
        private readonly Dictionary<string, ICapriMod> running = new Dictionary<string, ICapriMod>();
        private readonly Dictionary<string, ICapriHost> hosts = new Dictionary<string, ICapriHost>();
        internal Func<string, ICapriHost> HostFor;

        internal int Running { get { return running.Count; } }
        internal bool WantsIntro { get { return All.Exists(mod => mod.Code && mod.On && mod.File.Intro); } }
        internal string IntroName
        {
            get
            {
                Mod found = All.Find(mod => mod.Code && mod.On && mod.File.Intro);
                return found == null ? null : found.File.Name ?? found.File.Id;
            }
        }
        internal bool CodeSettled { get; private set; }

        // Mac and Linux refuse a mod that needs Windows-only parts before asking to run it, and let go of a stopped mod's code.
        // Windows has nothing to do for either, so these calls compile away there.
        partial void CheckPlatform(string text);
        partial void Unload(ICapriMod mod);

#if !CROSS
        internal ICapriIntro Intro
        {
            get
            {
                foreach (ICapriMod mod in running.Values)
                {
                    ICapriIntro intro = mod as ICapriIntro;
                    if (intro != null) return intro;
                }
                return null;
            }
        }
#endif

        internal static ModFile ReadCode(string text)
        {
            ModFile read = new ModFile { WakeNames = new string[0] };
            bool marked = false;
            foreach (string raw in (text ?? "").TrimStart('﻿').Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                Match field = HeaderLine.Match(line);
                if (!field.Success) break;
                string value = field.Groups[2].Value;
                switch (field.Groups[1].Value)
                {
                    case "capri-mod": marked = true; int.TryParse(value, out read.Format); break;
                    case "id": read.Id = value; break;
                    case "name": read.Name = value; break;
                    case "version": read.Version = value; break;
                    case "author": read.Author = value; break;
                    case "description": read.Description = value; break;
                    case "intro": read.Intro = value == "yes"; break;
                    case "permissions": read.Permissions = ReadPermissions(value); break;
                    case "requires": ReadRequires(value, read); break;
                }
            }
            if (!marked) throw new ModException("A code mod starts with a // capri-mod: 1 line.");
            CheckDetails(read);
            if (read.NeedsApi > Api) throw new ModException((read.Name ?? read.Id) + " needs a newer Capri: it's written for mod API " + read.NeedsApi + ", and this Capri has " + Api + ".");
            return read;
        }

        // "// requires: api 3, focus-timer": the mod API it needs, and the mods that must be installed and on before it starts.
        private static void ReadRequires(string value, ModFile read)
        {
            List<string> mods = new List<string>();
            foreach (string part in Regex.Split(value ?? "", @"\s*,\s*"))
            {
                string wanted = part.Trim().ToLowerInvariant();
                if (wanted.Length == 0) continue;
                Match api = Regex.Match(wanted, @"^api\s*(\d{1,3})$");
                if (api.Success) { read.NeedsApi = Math.Max(read.NeedsApi, int.Parse(api.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)); continue; }
                if (!Regex.IsMatch(wanted, @"^[a-z0-9][a-z0-9-]{0,47}$")) throw new ModException("\"" + part.Trim() + "\" in // requires: isn't a mod id or an api number, like api 3.");
                if (!mods.Contains(wanted)) mods.Add(wanted);
            }
            read.Requires = mods.ToArray();
        }

        internal const string Loads = "loads code while it runs", Packs = "unpacks hidden text";
        private static readonly string[,] Reach =
        {
            { Loads, @"Assembly\.Load|AssemblyLoadContext|AppDomain\.CreateDomain|ExecuteAssembly|CreateInstanceAndUnwrap|Reflection\.Emit|DynamicMethod|CompileAssembly|CodeDomProvider|CSharpCodeProvider|CSharpCompilation" },
            { Packs, @"FromBase64String|Aes\.|AesManaged|Rijndael|TripleDES|DESCryptoServiceProvider|GZipStream|DeflateStream|BrotliStream" },
            { "unlocks saved secrets", @"ProtectedData|CryptUnprotectData|\.dpapi\b" },
            { "calls Windows directly", @"DllImport|LibraryImport|Marshal\.|GetProcAddress|VirtualAlloc" },
            { "starts programs", @"Process\.Start|ProcessStartInfo|cmd\.exe|powershell" },
            { "uses the network", @"HttpClient|WebClient|WebRequest|TcpClient|UdpClient|Socket\(|ClientWebSocket" },
            { "reaches outside her folder", @"SpecialFolder|Registry|DriveInfo|GetTempPath|GetEnvironmentVariable" },
            { "reads the keyboard", @"GetAsyncKeyState|SetWindowsHookEx|keybd_event|SendKeys" },
            { "changes what her brain is told", @"ICapriBrain|ICapriChat|AddContext|AddTool|\.Sending\b|\.Replying\b|ToolUsing|Personality\.(?:Add|Remove|Clear)\b|(?i:system prompt)" },
        };
        private static readonly Regex[] Places =
        {
            new Regex(@"(?<![A-Za-z0-9+.-])(?:https?|wss?|ftp)://(?:[^\s/@""']*@)?(?<host>[A-Za-z0-9.-]+)", RegexOptions.IgnoreCase),
            new Regex(@"""(?<host>(?:[a-z0-9-]+\.)+(?:com|net|org|io|dev|ai|co|me|app|cloud|xyz|ru|cn|info|biz|site|online|top|gg|tv|ly|sh))(?::[0-9]{1,5})?(?:/[^""]*)?"""),
            new Regex(@"""(?<host>(?:[0-9]{1,3}\.){3}[0-9]{1,3}):[0-9]{1,5}(?:/[^""]*)?"""),
        };
        private static readonly string[] HomeHosts = { "localhost", "127.0.0.1", "0.0.0.0", "schemas.microsoft.com", "www.w3.org", "schemas.openxmlformats.org" };
        private static readonly string[] Sharp =
        {
            Loads, Packs, "unlocks saved secrets", "calls Windows directly", "starts programs", "uses the network",
            "reads the keyboard", "reaches outside her folder"
        };
        private static readonly Regex Blob = new Regex(@"(?<![A-Za-z0-9+/])[A-Za-z0-9+/]{800,}={0,2}");
        private static readonly Regex Quoted = new Regex(@"'(?:[^'\\\n]|\\.){1,10}'|@""(?:[^""]|"""")*""|""(?:[^""\\\n]|\\.)*""");

        internal static string[] Reaching(string text)
        {
            text = text ?? "";
            List<string> found = new List<string>();
            for (int i = 0; i < Reach.GetLength(0); i++) if (Regex.IsMatch(text, Reach[i, 1])) found.Add(Reach[i, 0]);
            if (ModFloor.Settings.IsMatch(text)) found.Add(ModFloor.SettingsReach);
            string[] where = Addresses(text);
            if (where.Length > 0) found.Add("contacts " + string.Join(", ", where, 0, Math.Min(3, where.Length)) + (where.Length > 3 ? " and " + (where.Length - 3) + " more" : ""));
            return found.ToArray();
        }

        internal static string[] Addresses(string text)
        {
            List<string> found = new List<string>();
            foreach (Regex place in Places)
                foreach (Match one in place.Matches(text ?? ""))
                {
                    string host = one.Groups["host"].Value.Trim('.').ToLowerInvariant();
                    if (host.Length < 4 || host.IndexOf('.') < 0 || Array.IndexOf(HomeHosts, host) >= 0 || host.StartsWith("127.", StringComparison.Ordinal) || found.Contains(host)) continue;
                    found.Add(host);
                }
            return found.ToArray();
        }

        internal static void CheckCodeNet(string text)
        {
            if (!Regex.IsMatch(text ?? "", @"HttpClient|WebClient|WebRequest|TcpClient|UdpClient|Socket\(|ClientWebSocket")) return;
            try
            {
                string[] hosts = Addresses(text);
                if (hosts.Length == 0) NetGate.DemandGroup("mod-hosts");
                foreach (string host in hosts) NetGate.Demand(new UriBuilder("https", host).Uri, "mod-hosts");
            }
            catch (System.Net.WebException error) { throw new ModException(error.Message); }
        }

        internal static string Unreadable(string text, out bool packed)
        {
            packed = false;
            if (string.IsNullOrEmpty(text)) return null;
            Match blob = Blob.Match(text);
            if (blob.Success) { packed = true; return "it carries " + blob.Length + " characters of packed data"; }
            string[] rows = Quoted.Replace(text, delegate(Match quote) { return quote.Value[0] == '\'' ? quote.Value : "\"\""; }).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            int longest = 0, code = 0;
            foreach (string row in rows)
            {
                if (row.Trim().Length > 0) code++;
                if (row.Length > longest) longest = row.Length;
            }
            if (longest > 600) return "one of its lines is " + longest + " characters of code";
            if (code <= 3 && text.Length > 4000) return "it's all on " + code + (code == 1 ? " line" : " lines");
            int spaces = 0;
            foreach (char one in text) if (one == ' ' || one == '\t' || one == '\n') spaces++;
            if (text.Length > 4000 && spaces * 20 < text.Length) return "it's minified, with almost no spaces or line breaks";
            return null;
        }

        internal static string Tidied(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            StringBuilder made = new StringBuilder();
            int deep = 0;
            bool fresh = true;
            for (int at = 0; at < text.Length; at++)
            {
                char one = text[at];
                if (one == '"' || one == '\'')
                {
                    bool verbatim = one == '"' && at > 0 && text[at - 1] == '@';
                    if (fresh) { Indent(made, deep); fresh = false; }
                    made.Append(one);
                    for (at++; at < text.Length; at++)
                    {
                        char inside = text[at];
                        made.Append(inside);
                        if (verbatim)
                        {
                            if (inside != '"') continue;
                            if (at + 1 < text.Length && text[at + 1] == '"') { made.Append(text[++at]); continue; }
                            break;
                        }
                        if (inside == '\\' && at + 1 < text.Length) { made.Append(text[++at]); continue; }
                        if (inside == one || inside == '\n') break;
                    }
                    continue;
                }
                if (one == '/' && at + 1 < text.Length && text[at + 1] == '/')
                {
                    if (fresh) { Indent(made, deep); fresh = false; }
                    while (at < text.Length && text[at] != '\n' && text[at] != '\r') made.Append(text[at++]);
                    made.Append(Environment.NewLine);
                    fresh = true;
                    continue;
                }
                if (one == '/' && at + 1 < text.Length && text[at + 1] == '*')
                {
                    if (fresh) { Indent(made, deep); fresh = false; }
                    int opened = at;
                    made.Append(one);
                    for (at++; at < text.Length; at++)
                    {
                        made.Append(text[at]);
                        if (at >= opened + 3 && text[at] == '/' && text[at - 1] == '*') break;
                    }
                    made.Append(Environment.NewLine);
                    fresh = true;
                    continue;
                }
                if (one == '\n' || one == '\r') { if (!fresh) { made.Append(Environment.NewLine); fresh = true; } continue; }
                if ((one == ' ' || one == '\t') && fresh) continue;
                if (one == '}')
                {
                    if (!fresh) made.Append(Environment.NewLine);
                    deep = deep > 0 ? deep - 1 : 0;
                    Indent(made, deep);
                    made.Append(one);
                    made.Append(Environment.NewLine);
                    fresh = true;
                    continue;
                }
                if (fresh) { Indent(made, deep); fresh = false; }
                made.Append(one);
                if (one == '{') { deep++; made.Append(Environment.NewLine); fresh = true; continue; }
                if (one == ';') { made.Append(Environment.NewLine); fresh = true; }
            }
            return made.ToString();
        }

        private static void Indent(StringBuilder made, int deep)
        {
            for (int one = 0; one < deep; one++) made.Append("    ");
        }

        internal static void Look(ModFile read, string text)
        {
            read.Reaches = Reaching(text);
            if (Array.IndexOf(read.Reaches, Packs) >= 0 && Array.IndexOf(read.Reaches, Loads) >= 0)
                throw new ModException((read.Name ?? read.Id) + " unpacks hidden text and loads code while it runs. Together those mean the code you can read isn't the code that would run, so Capri won't approve it.");
            bool packed;
            read.Unreadable = Unreadable(text, out packed);
            read.Tidy = read.Unreadable != null && !packed ? Tidied(text) : null;
            read.AskTwice = read.Unreadable != null && (!packed || Array.IndexOf(read.Reaches, "starts programs") >= 0 || Array.IndexOf(read.Reaches, "calls Windows directly") >= 0);
            read.AskAgain = Array.Exists(read.Reaches, delegate(string reach) { return Array.IndexOf(Sharp, reach) >= 0; });
        }

        internal static string Unclear(ModFile mod)
        {
            string why = mod.Unreadable ?? "it can't be read";
            if (mod.Tidy == null)
                return mod.Name + "'s code can't be read as it is: " + why + ", and it can start programs or call Windows directly, which is how packed data gets run. What Capri listed about it may not show what it really does.\n\n"
                    + "Mods often build in a picture or a sound this way, but packed data can hide anything. If you didn't expect it from this mod, don't run it.\n\nRun it anyway?";
            string copy = Path.Combine(Path.GetTempPath(), "capri-mod-" + mod.Id + "-readable.cs");
            try { File.WriteAllText(copy, mod.Tidy); }
            catch (IOException) { copy = null; }
            catch (UnauthorizedAccessException) { copy = null; }
            return mod.Name + "'s code can't be read as it is: " + why + ". What Capri listed about it, and what you'd see opening the file, may not show what it really does.\n\n"
                + (copy == null ? "" : "She laid it back out so you can read it, and saved that copy here:\n" + copy + "\n\nRead that before you say yes. ")
                + "Generated code can look like this too, so it isn't proof of anything. If you didn't expect it from this mod, don't run it.\n\nRun it anyway?";
        }

        // The mods this one needs that aren't installed and on, by name, or null when it has them all.
        private string MissingRequired(string id)
        {
            Mod mod = All.Find(each => each.File.Id == id);
            if (mod == null || mod.File.Requires == null) return null;
            List<string> missing = new List<string>();
            foreach (string wanted in mod.File.Requires)
                if (!All.Exists(each => each.File.Id == wanted && each.On || each.File.Id == wanted && running.ContainsKey(wanted))) missing.Add(wanted);
            return missing.Count == 0 ? null : string.Join(", ", missing.ToArray());
        }

        internal static string HashOf(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        private static string Words(byte[] bytes) { return new UTF8Encoding(false).GetString(bytes); }

        private Mod LoadCode(string file, HashSet<string> off)
        {
            byte[] bytes = File.ReadAllBytes(file);
            string text = Words(bytes);
            ModFile read = ReadCode(text);
            if (!string.Equals(read.Id, Path.GetFileNameWithoutExtension(file), StringComparison.OrdinalIgnoreCase)) throw new ModException("its file name doesn't match its id, " + read.Id + ".");
            string hash = HashOf(bytes), approved;
            bool same = Approved().TryGetValue(read.Id, out approved) && approved == hash;
            // One dropped into the folder, not approved yet, is refused here if it can't run on this platform.
            if (!same) { CheckPlatform(text); Look(read, text); }
            return new Mod { File = read, Path = file, Code = true, Hash = hash, Changed = !same, On = same && !off.Contains(read.Id) };
        }

        private Mod ImportCode(string file, Func<ModFile, string, bool> ask, HashSet<string> keepOff = null)
        {
            byte[] bytes;
            try
            {
                if (new FileInfo(file).Length > LargestCode) throw new ModException("That code mod is too big.");
                bytes = File.ReadAllBytes(file);
            }
            catch (IOException error) { throw new ModException("Couldn't read that file: " + error.Message); }
            catch (UnauthorizedAccessException error) { throw new ModException("Couldn't read that file: " + error.Message); }
            string text = Words(bytes), hash = HashOf(bytes);
            ModFile read = ReadCode(text);
            CheckPlatform(text);
            Look(read, text);
            bool stay = keepOff != null && keepOff.Contains(read.Id);
            if (!ask(read, hash)) return null;
            offThisRun.Remove(read.Id);
            CheckCodeNet(text);
            ICapriMod made = Compile(text);
            string home = Path.Combine(folder, read.Id + CodeExtension);
            try
            {
                Directory.CreateDirectory(folder);
                string writing = home + ".new";
                File.WriteAllBytes(writing, bytes);
                StopOne(read.Id);
                if (File.Exists(home)) File.Delete(home);
                File.Move(writing, home);
                Approve(read.Id, hash);
                HashSet<string> off = Off();
                if (!stay && off.Remove(read.Id)) WriteOff(off);
            }
            catch (IOException error) { Unload(made); throw new ModException("Couldn't save that mod: " + error.Message); }
            catch (UnauthorizedAccessException error) { Unload(made); throw new ModException("Couldn't save that mod: " + error.Message); }
            Load();
            if (stay) return All.Find(mod => mod.File.Id == read.Id);
            try { StartOne(read.Id, made); }
            catch (ModException error)
            {
                // Saved and approved, but a Start that failed left it not running, so it's off in the list until they turn it on.
                HashSet<string> stopped = Off();
                if (stopped.Add(read.Id)) WriteOff(stopped);
                Load();
                throw new ModException(error.Message.TrimEnd('.') + ". It's saved, and off until you turn it on again.");
            }
            return All.Find(mod => mod.File.Id == read.Id);
        }

        private bool SetCode(Mod mod, bool on, Func<ModFile, string, bool> ask)
        {
            HashSet<string> off = Off();
            if (!on)
            {
                StopOne(mod.File.Id);
                off.Add(mod.File.Id);
                WriteOff(off);
                mod.On = false;
                return true;
            }
            byte[] bytes = File.ReadAllBytes(mod.Path);
            string hash = HashOf(bytes), approved;
            bool same = Approved().TryGetValue(mod.File.Id, out approved) && approved == hash;
            CheckPlatform(Words(bytes));
            if (!same) Look(mod.File, Words(bytes));
            if (!same && !ask(mod.File, hash)) return false;
            MarkStarting(mod.File.Id, true);
            ICapriMod made;
            try { CheckCodeNet(Words(bytes)); made = Compile(Words(bytes)); }
            catch (ModException) { MarkStarting(mod.File.Id, false); throw; }
            StartOne(mod.File.Id, made);
            if (!same) Approve(mod.File.Id, hash);
            if (off.Remove(mod.File.Id)) WriteOff(off);
            mod.Hash = hash;
            mod.Changed = false;
            mod.On = true;
            return true;
        }

        private void RemoveCode(Mod mod)
        {
            StopOne(mod.File.Id);
            Dictionary<string, string> approved = Approved();
            if (approved.Remove(mod.File.Id)) WriteApproved(approved);
        }

        private Dictionary<string, string> Approved()
        {
            Dictionary<string, string> approved = new Dictionary<string, string>();
            string file = Path.Combine(folder, ApprovedFile);
            if (File.Exists(file))
                foreach (string line in File.ReadAllLines(file))
                {
                    string[] parts = line.Split(' ');
                    if (parts.Length == 2) approved[parts[0]] = parts[1];
                }
            return approved;
        }

        private void Approve(string id, string hash)
        {
            Dictionary<string, string> approved = Approved();
            approved[id] = hash;
            WriteApproved(approved);
        }

        private void WriteApproved(Dictionary<string, string> approved)
        {
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> entry in approved) lines.Add(entry.Key + " " + entry.Value);
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, ApprovedFile), lines);
        }

#if !CROSS
        private static ICapriMod Compile(string text)
        {
            CompilerResults built;
            List<Type> mods = new List<Type>();
            // A missing or blocked compiler, or a mod that won't load, fails that mod: at startup this runs on a worker thread,
            // where any other error would end her.
            try
            {
                using (CSharpCodeProvider compiler = new CSharpCodeProvider())
                {
                    CompilerParameters options = new CompilerParameters { GenerateInMemory = true, GenerateExecutable = false, CompilerOptions = "/optimize+" };
                    options.ReferencedAssemblies.AddRange(new[] { "System.dll", "System.Core.dll", "System.Drawing.dll", "System.Windows.Forms.dll", typeof(ICapriMod).Assembly.Location });
                    built = compiler.CompileAssemblyFromSource(options, text);
                }
                foreach (CompilerError error in built.Errors)
                    if (!error.IsWarning) throw new ModException("That code didn't compile, line " + error.Line + ": " + error.ErrorText);
                foreach (Type type in built.CompiledAssembly.GetTypes())
                    if (typeof(ICapriMod).IsAssignableFrom(type) && !type.IsAbstract && !type.IsInterface) mods.Add(type);
            }
            catch (System.Runtime.InteropServices.ExternalException error) { throw new ModException("Couldn't compile that mod: " + error.Message); }
            catch (InvalidOperationException error) { throw new ModException("Couldn't compile that mod: " + error.Message); }
            catch (ArgumentException error) { throw new ModException("Couldn't compile that mod: " + error.Message); }
            catch (ReflectionTypeLoadException error) { throw new ModException("Couldn't load that mod: " + error.Message); }
            catch (TypeLoadException error) { throw new ModException("Couldn't load that mod: " + error.Message); }
            catch (BadImageFormatException error) { throw new ModException("Couldn't load that mod: " + error.Message); }
            catch (System.Security.SecurityException error) { throw new ModException("Couldn't load that mod: " + error.Message); }
            // The compiler writes temp files, so a blocked temp folder or an antivirus lock fails here too.
            catch (IOException error) { throw new ModException("Couldn't compile that mod: " + error.Message); }
            catch (UnauthorizedAccessException error) { throw new ModException("Couldn't compile that mod: " + error.Message); }
            if (mods.Count != 1) throw new ModException("A code mod needs exactly one class that implements ICapriMod. That one has " + mods.Count + ".");
            try { return (ICapriMod)Activator.CreateInstance(mods[0]); }
            catch (Exception error) { throw new ModException("That mod failed while loading: " + Inner(error).Message); }
        }
#endif

        private static Exception Inner(Exception error) { return error is TargetInvocationException && error.InnerException != null ? error.InnerException : error; }

        private void StartOne(string id, ICapriMod made)
        {
            Mod starting = All.Find(delegate(Mod one) { return one.File.Id == id; });
            if (starting != null) CheckCodeNet(Words(File.ReadAllBytes(starting.Path)));
            StopOne(id);
            string missing = MissingRequired(id);
            if (missing != null) { Unload(made); throw new ModException("That mod needs " + missing + " installed and on first."); }
            ICapriHost host = HostFor(id);
            MarkStarting(id, true);
            try { made.Start(host); }
            catch (Exception error)
            {
                Close(host);
                Unload(made);
                Brain.Log("mod " + id, -1, Inner(error).ToString());
                throw new ModException("That mod failed while starting: " + Inner(error).Message);
            }
            finally { MarkStarting(id, false); }
            running[id] = made;
            hosts[id] = host;
        }

        private void StopOne(string id)
        {
            ICapriMod mod;
            if (!running.TryGetValue(id, out mod)) return;
            running.Remove(id);
            try { mod.Stop(); }
            catch (Exception error) { Brain.Log("mod " + id, -1, Inner(error).ToString()); }
            ICapriHost host;
            if (hosts.TryGetValue(id, out host)) { hosts.Remove(id); Close(host); }
            Unload(mod);
        }

        // A stopped mod's hooks, timers, menu items and notes go with its host.
        private static void Close(ICapriHost host)
        {
            IDisposable done = host as IDisposable;
            if (done == null) return;
            try { done.Dispose(); }
            catch (Exception error) { Brain.Log("mods", -1, error.ToString()); }
        }

        internal void StopCode()
        {
            foreach (string id in new List<string>(running.Keys)) StopOne(id);
            Plugins.StopAll();
        }

        internal void StartCode(Action<Action> onWindow)
        {
            List<Mod> wanted = All.FindAll(mod => mod.Code && mod.On);
            CodeSettled = wanted.Count == 0;
            if (wanted.Count == 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                foreach (Mod mod in wanted)
                {
                    Mod starting = mod;
                    try
                    {
                        byte[] bytes = File.ReadAllBytes(starting.Path);
                        if (HashOf(bytes) != starting.Hash) throw new ModException("it changed after it was approved.");
                        MarkStarting(starting.File.Id, true);
                        CheckCodeNet(Words(bytes));
                        ICapriMod made = Compile(Words(bytes));
                        onWindow(delegate
                        {
                            try { StartOne(starting.File.Id, made); }
                            catch (ModException error) { StartFailed(starting, error); }
                        });
                    }
                    catch (Exception error)
                    {
                        if (!(error is ModException || error is IOException || error is UnauthorizedAccessException)) throw;
                        Exception failed = error;
                        MarkStarting(starting.File.Id, false);
                        onWindow(delegate { StartFailed(starting, failed); });
                    }
                }
                onWindow(delegate { CodeSettled = true; });
            });
        }

        private void StartFailed(Mod mod, Exception error)
        {
            mod.On = false;
            string problem = Path.GetFileName(mod.Path) + ": " + error.Message;
            Problems.Add(problem);
            Brain.Log("mods", -1, problem);
        }

        internal bool Heard(string words)
        {
            bool taken = false;
            foreach (KeyValuePair<string, ICapriMod> entry in new List<KeyValuePair<string, ICapriMod>>(running))
            {
                try
                {
                    Mod mod = All.Find(delegate(Mod one) { return one.File.Id == entry.Key; });
                    if (mod != null) CheckCodeNet(Words(File.ReadAllBytes(mod.Path)));
                    if (entry.Value.Heard(words)) taken = true;
                }
                catch (Exception error) { Brain.Log("mod " + entry.Key, -1, Inner(error).ToString()); }
            }
            return taken;
        }
    }

#if !CROSS
    internal sealed partial class Companion
    {
        private const double LongestIntro = 15, IntroWait = 8;
        private IntroScreen introScreen;
        // Her door is due once after an update when Peek isn't the startup choice.
        private bool doorPending;

        private DoorIntro NewDoor(bool popups)
        {
            return new DoorIntro(sleep, wake, idle, herFolder == null ? null : Path.Combine(herFolder, "sounds", "intro"), popups);
        }

        internal string IntroPick
        {
            get
            {
                string picked = preferences.IntroPick;
                if (picked == null || picked == Intros.FromMods) return ModList.WantsIntro ? Intros.FromMods : Intros.Default;
                return Intros.Known(picked) && Intros.Offered(picked) ? picked : Intros.Default;
            }
        }

        internal string IntroModName { get { return ModList.IntroName; } }

        internal void SetIntroPick(string id, bool enable = false)
        {
            if (!Intros.Known(id)) return;
            preferences.IntroPick = id;
            if (enable) preferences.NoIntro = false;
            SavePreferences();
            mainframe.Sync();
        }

        private ICapriIntro PickedIntro(bool live, string pick = null)
        {
            pick = pick ?? IntroPick;
            if (pick == Intros.Door) return NewDoor(live);
            if (pick == Intros.FromMods) return ModList.Intro;
            return Intros.IsArt(pick) ? ArtIntro.Make(pick) : null;
        }

        internal ICapriIntro IntroPreview(string id)
        {
            if (id == Intros.Classic) return new ArrivalIntro(arrive, idle);
            if (id == Intros.Door) return new DoorIntro(sleep, wake, idle, null, false);
            return Intros.IsArt(id) ? ArtIntro.Make(id) : null;
        }

        internal bool IntroRunning { get { return introScreen != null; } }

        internal void PlayIntroNow(string id)
        {
            if (introScreen != null || !Intros.Known(id)) return;
            ICapriIntro intro = id == Intros.Door ? NewDoor(true) : id == Intros.FromMods ? ModList.Intro : Intros.IsArt(id) ? ArtIntro.Make(id) : null;
            if (id != Intros.Classic && intro == null) return;
            bool back = !hidden && !docked && IsHandleCreated;
            Action after = delegate { if (back && hidden && !IsDisposed) SetHidden(false); };
            Action play = delegate
            {
                if (IsDisposed) return;
                if (intro == null || introScreen != null) after();
                else RunIntro(intro, after);
            };
            if (!back) { play(); return; }
            manualHidden = true;
            GlitchOut(delegate { ShowHidden(true); play(); });
        }

        private bool HoldForIntro(Action arrival, bool spawn)
        {
            if (testing || instant || !preferences.Motion || preferences.NoIntro || hidden || FullScreenDisplay) return false;
            string pick = IntroPick;
            if (!doorPending && pick == Intros.Classic) return false;
            if (spawn) SpawnInMiddle();
            WaitForIntro(arrival, IntroWait, pick);
            return true;
        }

        private void WaitForIntro(Action arrival, double patience, string pick)
        {
            if (pill.Visible) pill.Hide();
            veilUntil = clock.Elapsed.TotalSeconds + patience + LongestIntro + 5;
            Play(idle);
            RenderFrame();
            Action release = delegate
            {
                veilUntil = 0;
                drawnClip = null;
                arrival();
            };
            double gaveUpAt = clock.Elapsed.TotalSeconds + patience;
            System.Windows.Forms.Timer wait = new System.Windows.Forms.Timer { Interval = 50 };
            wait.Tick += delegate
            {
                if (IsDisposed) { wait.Dispose(); return; }
                string startup = Intros.AtStartup(pick, doorPending);
                ICapriIntro intro = PickedIntro(true, startup);
                if (doorPending)
                {
                    doorPending = false;
                    preferences.DoorVersion = DoorIntro.Version;
                    SavePreferences();
                }
                bool out_ = clock.Elapsed.TotalSeconds >= gaveUpAt;
                if (intro == null && startup == Intros.FromMods && !ModList.CodeSettled && !out_) return;
                wait.Dispose();
                if (intro == null) release();
                else RunIntro(intro, release);
            };
            wait.Start();
        }

        internal Rectangle IntroStage(out Rectangle her)
        {
            Rectangle body = BodyOnScreen(anchor, Body);
            Rectangle screen = Screen.FromRectangle(body).Bounds;
            body.Offset(-screen.X, -screen.Y);
            her = body;
            return screen;
        }

        private void RunIntro(ICapriIntro intro, Action done)
        {
            Rectangle body;
            Rectangle screen = IntroStage(out body);
            double length = LongestIntro;
            ArtIntro art = intro as ArtIntro;
            Speaker introSound = null;
            try { length = Math.Max(0, Math.Min(LongestIntro, intro.Seconds)); }
            catch (Exception error) { Brain.Log("mod intro", -1, error.ToString()); length = 0; }
            Action finished = delegate
            {
                introScreen = null;
                if (introSound != null) { introSound.Dispose(); introSound = null; }
                DoorIntro door = intro as DoorIntro;
                if (door != null) door.Stop();
                if (art != null) art.Dispose();
                if (done != null) done();
            };
            if (length <= 0) { finished(); return; }
            Action waiting = null;
            if (art != null && !testing && ArtIntro.Waits(art.Id))
            {
                art.WaitForClick();
                waiting = delegate
                {
                    double now = clock.Elapsed.TotalSeconds;
                    if (veilUntil > now) veilUntil = Math.Max(veilUntil, now + LongestIntro + 5);
                };
            }
            if (pill.Visible) pill.Hide();
            IntroScreen playing = new IntroScreen(intro, screen, body, length, finished, waiting);
            introScreen = playing;
            playing.Begin();
            if (introScreen == playing && art != null && art.Id == Intros.Holocall) introSound = PlayHolocallOpeningSound();
        }

        private sealed class IntroScreen : Form
        {
            private readonly ICapriIntro intro;
            private readonly Rectangle her;
            private readonly double length;
            private readonly Action finished, waiting;
            private readonly Rectangle whole;
            private readonly Point offset;
            private readonly System.Diagnostics.Stopwatch ran = new System.Diagnostics.Stopwatch();
            private readonly System.Windows.Forms.Timer beat = new System.Windows.Forms.Timer { Interval = 15 };
            private readonly ArtIntro art;
            private Native.Surface surface;
            private Bitmap desktop;
            private bool over, drawn, clickable;
            private double playhead, lastWall, waited;

            internal IntroScreen(ICapriIntro mod, Rectangle screen, Rectangle body, double seconds, Action done, Action wait)
            {
                intro = mod;
                art = mod as ArtIntro;
                her = body;
                length = seconds;
                finished = done;
                waiting = wait;
                whole = new Rectangle(0, 0, screen.Width, screen.Height);
                Rectangle area = art == null ? whole : Rectangle.Intersect(ArtIntro.Cut(art.Id, whole), whole);
                if (area.Width <= 0 || area.Height <= 0) area = whole;
                offset = area.Location;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                Bounds = new Rectangle(screen.X + area.X, screen.Y + area.Y, area.Width, area.Height);
                beat.Tick += delegate { Frame(); };
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams value = base.CreateParams;
                    value.ExStyle |= 0x00080000 | 0x00000080 | 0x08000000 | 0x00000008;
                    if (!clickable) value.ExStyle |= 0x00000020;
                    return value;
                }
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            internal bool Holding { get { return !over && art != null && art.Holding; } }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left || over || !clickable) return;
                playhead = art.Release(playhead);
                SetClickable(false);
                Frame();
            }

            private void SetClickable(bool value)
            {
                if (clickable == value) return;
                clickable = value;
                int style = Native.GetWindowLong(Handle, -20);
                Native.SetWindowLong(Handle, -20, clickable ? style & ~0x00000020 : style | 0x00000020);
                Cursor = clickable ? Cursors.Hand : Cursors.Default;
            }

            internal void Begin()
            {
                try
                {
                    surface = new Native.Surface(Width, Height);
                    if (art == null)
                    {
                        desktop = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        try { using (Graphics grab = Graphics.FromImage(desktop)) grab.CopyFromScreen(Bounds.Location, Point.Empty, Bounds.Size); }
                        catch (System.ComponentModel.Win32Exception) { using (Graphics grab = Graphics.FromImage(desktop)) grab.Clear(Color.Black); }
                    }
                    intro.Begin(desktop, whole, her);
                    Show();
                }
                catch (Exception error)
                {
                    Brain.Log("mod intro", -1, error.ToString());
                    End();
                    return;
                }
                ran.Start();
                beat.Start();
                Frame();
            }

            private void Frame()
            {
                if (over) return;
                double wall = ran.Elapsed.TotalSeconds, at = wall;
                if (art != null)
                {
                    // Drawn intros keep their own clock: it moves with real time but never past a frame that hasn't been
                    // shown, so a busy startup slows the clip down instead of cutting frames out of it.
                    double step = Math.Max(0, wall - lastWall);
                    lastWall = wall;
                    if (clickable) waited += step;
                    if (art.Holding && waiting != null) waiting();
                    playhead = art.Paced(playhead + step);
                    at = playhead;
                    if (art.Finished(at) || wall - waited >= length * 3 + 5) { End(); return; }
                }
                else if (at >= length) { End(); return; }
                if (drawn && art != null && !art.Changes(at)) return;
                try
                {
                    using (Graphics graphics = Graphics.FromImage(surface.Image))
                    {
                        graphics.Clear(Color.Transparent);
                        graphics.TranslateTransform(-offset.X, -offset.Y);
                        intro.Draw(graphics, whole, her, at);
                    }
                    surface.Show(Handle, Location);
                    if (art != null) SetClickable(art.ClickReady);
                    drawn = true;
                }
                catch (Exception error)
                {
                    Brain.Log("mod intro", -1, error.ToString());
                    End();
                }
            }

            private void End()
            {
                if (over) return;
                over = true;
                beat.Dispose();
                Close();
                Dispose();
                if (surface != null) surface.Dispose();
                if (desktop != null) desktop.Dispose();
                finished();
            }
        }

        private sealed class TestIntro : ICapriIntro
        {
            internal int Drawn;
            internal bool Throws;
            public double Seconds { get { return 0.3; } }
            public void Begin(Bitmap desktop, Rectangle screen, Rectangle her) { }
            public void Draw(Graphics graphics, Rectangle screen, Rectangle her, double at)
            {
                Drawn++;
                if (Throws) throw new Exception("boom");
            }
        }

        private void CheckIntros(List<string> checks, string output)
        {
            Func<Func<bool>, bool> until = delegate(Func<bool> done)
            {
                for (int i = 0; i < 200 && !done(); i++) { Application.DoEvents(); Thread.Sleep(25); }
                return done();
            };
            foreach (bool throws in new[] { false, true })
            {
                TestIntro stub = new TestIntro { Throws = throws };
                bool ended = false;
                RunIntro(stub, delegate { ended = true; });
                if (!until(() => ended) || stub.Drawn == 0 || introScreen != null) throw new Exception("An intro that " + (throws ? "throws" : "runs") + " did not end cleanly.");
            }
            checks.Add("PASS mod intros: an intro plays and ends, and one that throws still ends");
            bool arrived = false;
            Clip clipWas = clip;
            bool settledWas = ModList.CodeSettled;
            WaitForIntro(delegate { arrived = true; }, 0.2, Intros.Classic);
            bool veilHeld = clock.Elapsed.TotalSeconds < veilUntil;
            if (!veilHeld || !until(() => arrived) || clock.Elapsed.TotalSeconds < veilUntil) throw new Exception("Waiting for an intro that never comes did not bring her in.");
            Play(clipWas);
            checks.Add("PASS mod intros: if no intro turns up she's held off screen, then still arrives");
            CheckDoor(checks, output);
            CheckArtIntros(checks, output);
            CheckIntroPicker(checks, output);
            string real = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "..", "..", "mods", "startup-intros" + Mods.CodeExtension));
            if (!File.Exists(real)) { checks.Add("LIMIT mod intros: the Startup Intros file isn't beside this build, so its frames weren't drawn"); return; }
            Mod mod = ModList.Import(real, delegate { return true; });
            ICapriIntro intros = ModList.Intro;
            if (mod == null || intros == null || !ModList.WantsIntro) throw new Exception("Startup Intros did not start as an intro.");
            if (preferences.IntroPick == null && (IntroPick != Intros.FromMods || IntroModName != "Startup Intros")) throw new Exception("With Startup Intros on and nothing picked, her startup animation is " + IntroPick + " from " + IntroModName + ".");
            Size size = new Size(1920, 1080);
            Rectangle spot = new Rectangle(860, 420, 200, 300);
            string[] picks = { "hijack", "shatter", "wake" };
            List<string> timing = new List<string>();
            foreach (string pick in picks)
            {
                if (!ModList.Heard("intro " + pick)) throw new Exception("Startup Intros didn't take intro " + pick);
                const int across = 5, down = 3, cellW = 384, cellH = 216;
                double seconds = intros.Seconds, worst = 0, worstAt = 0;
                using (Bitmap fake = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                using (Bitmap sheet = new Bitmap(across * cellW, down * cellH))
                using (Graphics paper = Graphics.FromImage(sheet))
                using (Bitmap frame = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                using (Graphics pen = Graphics.FromImage(frame))
                {
                    using (Graphics wall = Graphics.FromImage(fake)) wall.Clear(Color.FromArgb(46, 58, 74));
                    intros.Begin(fake, new Rectangle(Point.Empty, size), spot);
                    for (int i = 0; i < across * down; i++)
                    {
                        double at = seconds * i / (across * down - 1) * 0.999;
                        pen.Clear(Color.Transparent);
                        System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
                        intros.Draw(pen, new Rectangle(Point.Empty, size), spot, at);
                        if (i > 0 && took.Elapsed.TotalMilliseconds > worst) { worst = took.Elapsed.TotalMilliseconds; worstAt = at; }
                        Rectangle cell = new Rectangle(i % across * cellW, i / across * cellH, cellW, cellH);
                        using (Brush desktop = new SolidBrush(Color.FromArgb(46, 58, 74))) paper.FillRectangle(desktop, cell);
                        paper.DrawImage(frame, cell);
                        using (Font label = new Font("Consolas", 11f)) paper.DrawString(at.ToString("0.00") + "s", label, Brushes.Yellow, cell.X + 3, cell.Y + 3);
                    }
                    // A frame caught by a garbage collection or a busy PC (83 ms once on 5 Nov) is drawn again, so only a frame
                    // that's slow every time fails. Her frames depend only on the time, and each sound plays once.
                    if (worst > 60)
                    {
                        pen.Clear(Color.Transparent);
                        System.Diagnostics.Stopwatch again = System.Diagnostics.Stopwatch.StartNew();
                        intros.Draw(pen, new Rectangle(Point.Empty, size), spot, worstAt);
                        worst = Math.Min(worst, again.Elapsed.TotalMilliseconds);
                    }
                    sheet.Save(Path.Combine(output, "intro-" + pick + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                timing.Add(pick + " " + seconds.ToString("0.0") + " s, slowest frame " + worst.ToString("0") + " ms");
                if (worst > 60) throw new Exception("An intro frame is too slow: " + timing[timing.Count - 1]);
            }
            for (int i = 0; i < 40; i++) { Application.DoEvents(); Thread.Sleep(10); }
            bool previewed = until(() => introScreen == null) || until(() => introScreen == null);
            ModList.Remove(mod);
            if (!previewed || ModList.Running != 0) throw new Exception("Startup Intros did not clean up.");
            checks.Add("PASS mod intros: all three draw at 1920x1080 (" + string.Join("; ", timing) + ")");
        }

        // Her door from YunoTheAlien: due once after an update and never on a new install, and every frame drawn in time at 1080p,
        // kept as intro-door.png beside the other intros' sheets.
        private void CheckDoor(List<string> checks, string output)
        {
            string doorWas = preferences.DoorVersion, lastWas = preferences.LastVersion;
            bool newsWas = newsPending;
            preferences.DoorVersion = "0.0.1";
            StartNews(true);
            bool updated = doorPending;
            StartNews(true);
            preferences.DoorVersion = null;
            StartNews(false);
            bool fresh = !doorPending && preferences.DoorVersion == DoorIntro.Version;
            preferences.DoorVersion = DoorIntro.Version;
            StartNews(true);
            bool again = doorPending;
            preferences.DoorVersion = doorWas;
            preferences.LastVersion = lastWas;
            newsPending = newsWas;
            doorPending = false;
            SavePreferences();
            if (!updated || !fresh || again) throw new Exception("Her door was due at the wrong time: after an update " + updated + ", new install " + !fresh + ", same version " + again + ".");
            Size size = new Size(1920, 1080);
            Rectangle spot = new Rectangle(860, 420, 200, 300);
            DoorIntro door = NewDoor(false);
            const int across = 5, down = 3, cellW = 384, cellH = 216;
            double worst = 0, worstAt = 0;
            try
            {
                using (Bitmap fake = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                using (Bitmap sheet = new Bitmap(across * cellW, down * cellH))
                using (Graphics paper = Graphics.FromImage(sheet))
                using (Bitmap frame = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                using (Graphics pen = Graphics.FromImage(frame))
                {
                    using (Graphics wall = Graphics.FromImage(fake)) wall.Clear(Color.FromArgb(46, 58, 74));
                    door.Begin(fake, new Rectangle(Point.Empty, size), spot);
                    // Most of the sheet is the door building and opening, then her waking and standing.
                    double[] moments = { 0.5, 1.5, 2.5, 3.5, 4.5, 5.5, 6.5, 7.5, 8.3, 8.8, 9.6, 10.6, 11.6, 12.1, 12.55 };
                    for (int i = 0; i < moments.Length; i++)
                    {
                        double at = moments[i];
                        pen.Clear(Color.Transparent);
                        System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
                        door.Draw(pen, new Rectangle(Point.Empty, size), spot, at);
                        if (i > 0 && took.Elapsed.TotalMilliseconds > worst) { worst = took.Elapsed.TotalMilliseconds; worstAt = at; }
                        Rectangle cell = new Rectangle(i % across * cellW, i / across * cellH, cellW, cellH);
                        using (Brush desktop = new SolidBrush(Color.FromArgb(46, 58, 74))) paper.FillRectangle(desktop, cell);
                        paper.DrawImage(frame, cell);
                        using (Font label = new Font("Consolas", 11f)) paper.DrawString(at.ToString("0.00") + "s", label, Brushes.Yellow, cell.X + 3, cell.Y + 3);
                    }
                    if (worst > 60)
                    {
                        pen.Clear(Color.Transparent);
                        System.Diagnostics.Stopwatch redraw = System.Diagnostics.Stopwatch.StartNew();
                        door.Draw(pen, new Rectangle(Point.Empty, size), spot, worstAt);
                        worst = Math.Min(worst, redraw.Elapsed.TotalMilliseconds);
                    }
                    sheet.Save(Path.Combine(output, "intro-door.png"), System.Drawing.Imaging.ImageFormat.Png);
                    // A close look at the door fully built, and at her asleep in its opening.
                    foreach (double at in new[] { 7.9, 9.4 })
                    {
                        pen.Clear(Color.Transparent);
                        door.Draw(pen, new Rectangle(Point.Empty, size), spot, at);
                        Rectangle near = new Rectangle(spot.X + spot.Width / 2 - 640, spot.Y + spot.Height / 2 - 360, 1280, 720);
                        using (Bitmap close = new Bitmap(near.Width, near.Height))
                        using (Graphics zoom = Graphics.FromImage(close))
                        {
                            zoom.Clear(Color.FromArgb(46, 58, 74));
                            zoom.DrawImage(frame, new Rectangle(Point.Empty, near.Size), near, GraphicsUnit.Pixel);
                            close.Save(Path.Combine(output, "intro-door-" + at.ToString("0.0").Replace('.', '_') + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                    Clip woken = StandsIn(wake) ? idle : wake;
                    foreach (double at in new[] { 11.5, 11.9, 12.2 })
                    {
                        pen.Clear(Color.Transparent);
                        door.Draw(pen, new Rectangle(Point.Empty, size), spot, at);
                        if (door.WakeShown != woken) throw new Exception("Her door woke her in " + (door.WakeShown == null ? "nothing" : door.WakeShown.Title) + " at " + at.ToString("0.0") + " s, not " + woken.Title + ".");
                    }
                }
            }
            finally { door.Stop(); }
            if (worst > 60) throw new Exception("A door intro frame is too slow: " + worst.ToString("0") + " ms at " + worstAt.ToString("0.0") + " s.");
            checks.Add("PASS door intro: due once after an update and not on a new install, she wakes in her " + (StandsIn(wake) ? "standing loop" : "wake strip") + ", " + DoorIntro.Length.ToString("0.0") + " s, slowest frame " + worst.ToString("0") + " ms at 1920x1080");
        }

        private void CheckArtIntros(List<string> checks, string output)
        {
            double plugRate = ArtIntro.Fps(Intros.Plug);
            if (!ArtIntro.FillBetweenFrames(true, 3, 120, plugRate)
                || !ArtIntro.FillBetweenFrames(true, 0, 0, plugRate)
                || ArtIntro.FillBetweenFrames(false, 3, 120, plugRate)
                || ArtIntro.FillBetweenFrames(false, 2, 1, plugRate)
                || !ArtIntro.FillBetweenFrames(false, 3, 1, plugRate))
                throw new Exception("The startup picker can stall after its key frames or streaming playback lost its decode budget.");
            checks.Add("PASS buffered intro previews fill every frame even after slow decoding, while streaming playback keeps its timing budget");
            foreach (Size size in new[] { new Size(1090, 1080), new Size(1090, 1200), new Size(1918, 1198), new Size(2560, 1080), new Size(1280, 1024), new Size(3840, 2160), new Size(1080, 1920) })
            {
                Rectangle screen = new Rectangle(new Point(-size.Width, -120), size);
                Rectangle fit = ArtIntro.Fit(screen);
                bool bottom = fit.Bottom == screen.Bottom, middle = Math.Abs((fit.Left - screen.Left) - (screen.Right - fit.Right)) <= 1;
                bool largest = fit.Width == size.Width || fit.Height == size.Height;
                bool shaped = Math.Abs(fit.Width * (double)ArtIntro.ArtHigh / ArtIntro.ArtWide - fit.Height) <= 1;
                Rectangle plug = ArtIntro.Cut(Intros.Plug, screen);
                if (!screen.Contains(fit) || !bottom || !middle || !largest || !shaped || !fit.Contains(plug))
                    throw new Exception("Startup art doesn't fit screen " + screen + ": " + fit + ", Plug in " + plug + ".");

                Rectangle card = new Rectangle(0, 0, 480, 400), monitor = ArtIntro.Fit(card, size);
                Rectangle preview = ArtIntro.Fit(monitor);
                double scale = Math.Min(card.Width / (double)size.Width, card.Height / (double)size.Height);
                if (!card.Contains(monitor) || !monitor.Contains(preview) || preview.Bottom != monitor.Bottom || Math.Abs(preview.Height - fit.Height * scale) > 1)
                    throw new Exception("Startup art doesn't fit preview " + monitor + " of screen " + screen + ": " + preview + ".");
            }
            List<string> timing = new List<string>();
            foreach (string id in new[] { "plug", "peek", "up-close" })
            {
                int frames = ArtIntro.Frames(id), wanted = id == Intros.Plug ? 245 : id == Intros.Peek ? 93 : 22;
                double fps = ArtIntro.Fps(id);
                int every = ArtIntro.KeyEvery(id);
                Size stored = ArtIntro.Box(id).Size;
                if (frames != wanted) throw new Exception(Intros.NameOf(id) + " has " + frames + " frames inside her, not " + wanted + ".");
                for (int i = 0; i < frames; i++)
                {
                    string name = ArtIntro.Resource(id, i);
                    int wide, high;
                    using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                        if (!Mods.PngSize(stream, out wide, out high) || wide != stored.Width || high != stored.Height) throw new Exception(name + " isn't a " + stored.Width + " x " + stored.Height + " picture.");
                    foreach (string kind in Chunks(name))
                        if (kind != "IHDR" && kind != "PLTE" && kind != "tRNS" && kind != "IDAT" && kind != "IEND") throw new Exception(name + " carries more than its picture: " + kind);
                }
                Size size = new Size(1920, 1080);
                Rectangle screen = new Rectangle(Point.Empty, size), spot = new Rectangle(860, 420, 200, 300);
                const int across = 6, cellW = 320, cellH = 180;
                int down = (frames + across - 1) / across, skipped = 0, draws = 0, slow = 0;
                double decoded = 0;
                double worst = 0, worstAt = 0;
                using (Bitmap fake = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                using (Bitmap frame = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                using (Graphics pen = Graphics.FromImage(frame))
                {
                    using (ArtIntro intro = ArtIntro.Make(id))
                    {
                        if (Math.Abs(intro.Seconds - frames / fps) > 0.001) throw new Exception(Intros.NameOf(id) + " runs " + intro.Seconds + " s.");
                        intro.Begin(fake, screen, spot);
                        if (intro.Shown != 0) throw new Exception(Intros.NameOf(id) + " hadn't got its first frame ready when it began.");
                        bool[] seen = new bool[frames];
                        System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
                        double paced = 0, wall = 0;
                        while (clock.Elapsed.TotalSeconds < intro.Seconds + 0.25 || every > 1 && !intro.Finished(paced) && clock.Elapsed.TotalSeconds < intro.Seconds * 1.2 + 0.25)
                        {
                            double at = clock.Elapsed.TotalSeconds;
                            if (every > 1)
                            {
                                paced = intro.Paced(paced + at - wall);
                                wall = at;
                                at = paced;
                            }
                            if (draws == 0 || intro.Changes(at))
                            {
                                pen.Clear(Color.Transparent);
                                System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
                                intro.Draw(pen, screen, spot, at);
                                double ms = took.Elapsed.TotalMilliseconds;
                                draws++;
                                if (ms > 60) slow++;
                                if (ms > worst) { worst = ms; worstAt = at; }
                                if (intro.Shown >= 0) seen[intro.Shown] = true;
                            }
                            Thread.Sleep(15);
                        }
                        for (int i = 0; i < frames; i += every) if (!seen[i]) skipped++;
                        decoded = intro.DecodeMs;
                        if (intro.Shown != frames - 1) throw new Exception(Intros.NameOf(id) + " stopped on frame " + intro.Shown + " playing in real time, not its last.");
                        pen.Clear(Color.Transparent);
                        intro.Draw(pen, screen, spot, intro.Seconds + 1);
                        if (intro.Shown != frames - 1) throw new Exception(Intros.NameOf(id) + " didn't hold its last frame past its end.");
                    }
                    // A startup so busy that a quarter of a second passes between ticks still shows every drawing, in order,
                    // and only ends once the last one has had its time, the same way her intro window keeps its clock.
                    using (ArtIntro intro = ArtIntro.Make(id))
                    {
                        intro.Begin(fake, screen, spot);
                        bool[] seen = new bool[frames];
                        int last = intro.Shown;
                        if (last >= 0) seen[last] = true;
                        double playhead = 0;
                        System.Diagnostics.Stopwatch guard = System.Diagnostics.Stopwatch.StartNew();
                        while (!intro.Finished(playhead) && guard.Elapsed.TotalSeconds < 60)
                        {
                            playhead = intro.Paced(playhead + 0.25);
                            if (intro.Changes(playhead) || last < 0)
                            {
                                pen.Clear(Color.Transparent);
                                intro.Draw(pen, screen, spot, playhead);
                                if (intro.Shown >= 0)
                                {
                                    bool between = every > 1 && intro.Shown == last + 2 && (last + 1) % every != 0;
                                    if (intro.Shown > last + 1 && !between) throw new Exception(Intros.NameOf(id) + " jumped from frame " + last + " to " + intro.Shown + " on a busy startup.");
                                    if (intro.Shown > last) last = intro.Shown;
                                    seen[intro.Shown] = true;
                                }
                            }
                            Thread.Sleep(2);
                        }
                        int missed = 0;
                        for (int i = 0; i < frames; i += every) if (!seen[i]) missed++;
                        if (!intro.Finished(playhead) || missed > 0) throw new Exception(Intros.NameOf(id) + " missed " + missed + " of its " + frames + " frames on a busy startup, or never finished (last " + last + ").");
                    }
                    if (ArtIntro.Waits(id))
                        using (ArtIntro intro = ArtIntro.Make(id))
                        {
                            intro.WaitForClick();
                            intro.Begin(fake, screen, spot);
                            if (intro.ClickReady || intro.Release(0) != 0 || !intro.Holding)
                                throw new Exception(Intros.NameOf(id) + " accepts clicks before showing its chip.");
                            double playhead = 0;
                            for (int i = 0; i < 160; i++)
                            {
                                playhead = intro.Paced(playhead + 0.05);
                                if (intro.Changes(playhead) || intro.Shown < 0)
                                {
                                    pen.Clear(Color.Transparent);
                                    intro.Draw(pen, screen, spot, playhead);
                                }
                                Thread.Sleep(2);
                            }
                            if (!intro.ClickReady || intro.Finished(playhead)) throw new Exception(Intros.NameOf(id) + " didn't wait on its chip for a click: frame " + intro.Shown + " of " + frames + ", chip " + intro.Chip + ".");
                            Rectangle chip = ArtIntro.Cut(id, screen);
                            int solid = 0;
                            for (int y = chip.Top; y < chip.Bottom; y += 4)
                                for (int x = chip.Left; x < chip.Right; x += 4)
                                    if (frame.GetPixel(x, y).A > 0) solid++;
                            if (solid < 100) throw new Exception(Intros.NameOf(id) + " waits on a chip with only " + solid + " solid spots to click.");
                            playhead = intro.Release(playhead);
                            int after = -1;
                            System.Diagnostics.Stopwatch guard = System.Diagnostics.Stopwatch.StartNew();
                            while (!intro.Finished(playhead) && guard.Elapsed.TotalSeconds < 30)
                            {
                                playhead = intro.Paced(playhead + 0.05);
                                if (intro.Changes(playhead))
                                {
                                    pen.Clear(Color.Transparent);
                                    intro.Draw(pen, screen, spot, playhead);
                                    if (after < 0 && intro.Shown != intro.Chip) after = intro.Shown;
                                }
                                Thread.Sleep(2);
                            }
                            if (intro.Holding || after < intro.Arm || !intro.Finished(playhead)) throw new Exception(Intros.NameOf(id) + " didn't go from its chip straight to her arm and finish after the click: first frame " + after + ", arm " + intro.Arm + ".");
                            timing.Add(Intros.NameOf(id) + " waits on frame " + (intro.Chip + 1) + " until clicked, then plays from " + (intro.Arm + 1));
                        }
                    using (Bitmap sheet = new Bitmap(across * cellW, down * cellH))
                    using (Graphics paper = Graphics.FromImage(sheet))
                    {
                        for (int i = 0; i < frames; i++)
                        {
                            Rectangle cell = new Rectangle(i % across * cellW, i / across * cellH, cellW, cellH);
                            using (Brush desktop = new SolidBrush(Color.FromArgb(46, 58, 74))) paper.FillRectangle(desktop, cell);
                            using (Bitmap made = ArtIntro.Render(id, i, size))
                            {
                                if (made == null) throw new Exception(Intros.NameOf(id) + " couldn't render frame " + i + " for the contact sheet.");
                                paper.DrawImage(made, cell);
                            }
                            using (Font label = new Font("Consolas", 10f)) paper.DrawString((i + 1).ToString(), label, Brushes.Yellow, cell.X + 3, cell.Y + 3);
                        }
                        sheet.Save(Path.Combine(output, "intro-" + id + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                int sample = id == Intros.Plug ? 160 : id == Intros.Peek ? 82 : 5;
                using (Bitmap wide = ArtIntro.Render(id, sample, new Size(2560, 1080)))
                    if (wide == null || wide.GetPixel(100, 540).A != 0 || wide.GetPixel(2459, 540).A != 0) throw new Exception(Intros.NameOf(id) + " spilt past its art on an ultrawide screen.");
                using (Bitmap exact = ArtIntro.Render(id, sample, size))
                {
                    double[] truth = Looks(exact);
                    foreach (Size scaled in new[] { new Size(1366, 768), new Size(2560, 1440), new Size(3840, 2160), new Size(480, 270) })
                        using (Bitmap made = ArtIntro.Render(id, sample, scaled))
                        {
                            if (made == null || made.Size != scaled) throw new Exception(Intros.NameOf(id) + " didn't make a " + scaled.Width + " x " + scaled.Height + " frame.");
                            double[] looks = Looks(made);
                            for (int i = 0; i < truth.Length; i++)
                                if (Math.Abs(looks[i] - truth[i]) > 3) throw new Exception(Intros.NameOf(id) + " scaled to " + scaled.Width + " x " + scaled.Height + " doesn't look like itself in part " + i / 2 + ": " + looks[i].ToString("0.0") + " against " + truth[i].ToString("0.0") + ".");
                        }
                }
                if (slow > 2) throw new Exception(Intros.NameOf(id) + " drew " + slow + " of its " + draws + " frames slowly, the slowest " + worst.ToString("0") + " ms at " + worstAt.ToString("0.00") + " s.");
                if (skipped > 2) throw new Exception(Intros.NameOf(id) + " skipped " + skipped + " of its " + (frames + every - 1) / every + " drawn frames playing in real time, in " + draws + " draws, the slowest " + worst.ToString("0") + " ms, decoding in " + decoded.ToString("0") + " ms.");
                timing.Add(Intros.NameOf(id) + " " + frames + " frames at " + fps + " fps in " + draws + " draws, " + (frames / fps).ToString("0.0") + " s, slowest " + worst.ToString("0") + " ms, " + slow + " over 60 ms, " + skipped + " skipped, " + decoded.ToString("0") + " ms a decode");
            }
            checks.Add("PASS hand-drawn intros play in real time at 1920x1080, drawn only when a new frame is ready, with frames made ahead off the drawing thread; they scale cleanly from 768p to 4K and sit on the bottom of wide, tall and 4K screens, and a startup busy enough to tick only every 0.25 s still shows every drawn frame before ending, dropping only made-up in-betweens of a 60 fps clip (" + string.Join("; ", timing) + ")");
            CheckHolocallStartup(checks, output);
        }

        // Her call opening as a startup: its black is see-through over the desktop, its colour stays solid, and a busy
        // startup still shows all of it. Kept as intro-holocall.png over a desktop-coloured ground.
        private void CheckHolocallStartup(List<string> checks, string output)
        {
            ArtFrame.SmokeClearBlack(checks);
            int frames = ArtIntro.Frames(Intros.Holocall);
            if (frames < 150) throw new Exception("Her Holocall opening has " + frames + " frames inside her.");
            Size size = new Size(1920, 1080);
            Rectangle screen = new Rectangle(Point.Empty, size), spot = new Rectangle(860, 420, 200, 300);
            foreach (Size tall in new[] { new Size(1090, 1080), new Size(1090, 1200), new Size(1918, 1198) })
            {
                Rectangle fit = ArtIntro.Fit(new Rectangle(Point.Empty, tall));
                using (Bitmap flash = ArtIntro.Render(Intros.Holocall, 0, tall))
                using (Bitmap later = ArtIntro.Render(Intros.Holocall, 120, tall))
                    if (flash == null || later == null || flash.GetPixel(fit.Left + 5, fit.Top - 1).A != 0
                        || flash.GetPixel(fit.Left + 5, fit.Top + 5).A != 255 || later.GetPixel(fit.Left + 5, fit.Top + 5).A != 255
                        || later.GetPixel(fit.Left + fit.Width / 2, fit.Top + fit.Height / 2).A != 0)
                        throw new Exception("Her Holocall startup lost its art or transparent desktop at " + tall.Width + " x " + tall.Height + ".");
            }
            using (Bitmap open = ArtIntro.Render(Intros.Holocall, 0, size))
            using (Bitmap face = ArtIntro.Render(Intros.Holocall, 120, size))
            {
                if (open == null || face == null) throw new Exception("Her Holocall opening didn't draw.");
                if (open.GetPixel(5, 5).A != 255) throw new Exception("The Holocall opening's white flash went see-through.");
                Color corner = face.GetPixel(size.Width - 5, size.Height - 5), centre = face.GetPixel(size.Width / 2, size.Height / 2), hair = face.GetPixel(5, 5);
                if (corner.A != 0 || centre.A != 0) throw new Exception("The Holocall opening's black still covers the desktop: alpha " + corner.A + " and " + centre.A + ".");
                if (hair.A != 255 || hair.R < 200) throw new Exception("The Holocall opening's hair lost its colour: " + hair + ".");
                int clear = 0, solid = 0;
                for (int y = 0; y < size.Height; y += 8)
                    for (int x = 0; x < size.Width; x += 8)
                    {
                        byte a = face.GetPixel(x, y).A;
                        if (a == 0) clear++; else if (a == 255) solid++;
                    }
                using (Bitmap shown = new Bitmap(size.Width, size.Height))
                using (Graphics paper = Graphics.FromImage(shown))
                {
                    using (Brush desktop = new SolidBrush(Color.FromArgb(46, 58, 74))) paper.FillRectangle(desktop, screen);
                    paper.DrawImage(face, screen);
                    shown.Save(Path.Combine(output, "intro-holocall.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                int spots = (size.Width / 8) * (size.Height / 8);
                if (clear < spots / 4 || solid < spots / 5) throw new Exception("The Holocall opening keyed out " + clear + " and kept " + solid + " of " + spots + " spots.");
            }
            using (Bitmap fake = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            using (Bitmap frame = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            using (Graphics pen = Graphics.FromImage(frame))
            using (ArtIntro intro = ArtIntro.Make(Intros.Holocall))
            {
                intro.Begin(fake, screen, spot);
                bool[] seen = new bool[frames];
                int last = intro.Shown;
                if (last >= 0) seen[last] = true;
                double playhead = 0;
                System.Diagnostics.Stopwatch guard = System.Diagnostics.Stopwatch.StartNew();
                while (!intro.Finished(playhead) && guard.Elapsed.TotalSeconds < 90)
                {
                    playhead = intro.Paced(playhead + 0.25);
                    if (intro.Changes(playhead) || last < 0)
                    {
                        pen.Clear(Color.Transparent);
                        intro.Draw(pen, screen, spot, playhead);
                        if (intro.Shown > last + 1) throw new Exception("Her Holocall opening jumped from frame " + last + " to " + intro.Shown + " on a busy startup.");
                        if (intro.Shown > last) last = intro.Shown;
                        if (intro.Shown >= 0) seen[intro.Shown] = true;
                    }
                    Thread.Sleep(2);
                }
                int missed = 0;
                foreach (bool one in seen) if (!one) missed++;
                if (!intro.Finished(playhead) || missed > 0) throw new Exception("Her Holocall opening missed " + missed + " of " + frames + " frames on a busy startup (last " + last + ").");
            }
            checks.Add("PASS her Holocall opening as a startup: black is see-through over the desktop and her colour solid (intro-holocall.png), its one white flash frame stays, and a busy startup shows all " + frames + " frames before it ends");
        }

        private static double[] Looks(Bitmap picture)
        {
            const int parts = 4;
            double[] looks = new double[parts * parts * 2];
            long[] counted = new long[parts * parts];
            System.Drawing.Imaging.BitmapData data = picture.LockBits(new Rectangle(Point.Empty, picture.Size), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try
            {
                int[] row = new int[picture.Width];
                for (int y = 0; y < picture.Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                    int band = y * parts / picture.Height * parts;
                    for (int x = 0; x < row.Length; x++)
                    {
                        int pixel = row[x], part = band + x * parts / row.Length;
                        looks[part * 2] += (pixel >> 24) & 255;
                        looks[part * 2 + 1] += ((pixel >> 16) & 255) + ((pixel >> 8) & 255) + (pixel & 255);
                        counted[part]++;
                    }
                }
            }
            finally { picture.UnlockBits(data); }
            for (int part = 0; part < counted.Length; part++)
            {
                looks[part * 2] /= Math.Max(1, counted[part]);
                looks[part * 2 + 1] /= Math.Max(1, counted[part]) * 3.0;
            }
            return looks;
        }

        private void CheckIntroPicker(List<string> checks, string output)
        {
            Func<Func<bool>, bool> until = delegate(Func<bool> done)
            {
                for (int i = 0; i < 280 && !done(); i++) { Application.DoEvents(); Thread.Sleep(25); }
                return done();
            };
            string pickWas = preferences.IntroPick;
            bool noIntroWas = preferences.NoIntro;
            try
            {
                preferences.IntroPick = null;
                string first = ModList.WantsIntro ? Intros.FromMods : Intros.Plug;
                if (IntroPick != first) throw new Exception("With nothing picked her startup animation is " + IntroPick + ", not " + first + ".");
                preferences.IntroPick = "nonsense";
                if (IntroPick != Intros.Plug) throw new Exception("An unknown pick didn't fall back to Plug in.");
                if (Intros.AtStartup(Intros.Plug, true) != Intros.Plug || Intros.AtStartup(Intros.Peek, true) != Intros.Peek || Intros.AtStartup(Intros.Holocall, true) != Intros.Holocall || Intros.AtStartup(Intros.Classic, true) != Intros.Door)
                    throw new Exception("The once-after-update Door intro changed startup selection.");
                preferences.IntroPick = Intros.Classic;
                if (PickedIntro(false) != null) throw new Exception("Classic picked a full-screen intro.");
                foreach (string id in new[] { "plug", "peek", "up-close", Intros.Door, Intros.Holocall })
                {
                    preferences.IntroPick = id;
                    ICapriIntro picked = PickedIntro(false);
                    ArtIntro art = picked as ArtIntro;
                    DoorIntro door = picked as DoorIntro;
                    bool right = id == Intros.Door ? door != null : art != null && art.Id == id;
                    if (art != null) art.Dispose();
                    if (door != null) door.Stop();
                    if (!right || IntroPick != id) throw new Exception("Picking " + id + " didn't pick its intro.");
                }
                preferences.IntroPick = Intros.Classic;
                mainframe.Sync();
                if (mainframe.IntroPickShown != "Classic") throw new Exception("Her startup animation button shows " + mainframe.IntroPickShown + ".");
                Rectangle row = mainframe.IntroSwitchBounds, button = mainframe.IntroPickBounds;
                if (row.IntersectsWith(button) || Math.Abs(row.Top - button.Top) > 2 || button.Left < row.Right) throw new Exception("Her startup animation button isn't beside Glitch in at startup: " + row + " and " + button);
                mainframe.OpenIntroPicker();
                if (!mainframe.IntroPickerOpen) throw new Exception("Her startup animation picker didn't open.");
                if (!until(() => mainframe.IntroPreviewsReady)) throw new Exception("Her startup animation picker's hand-drawn previews weren't all made within 7 s.");
                List<string> wanted = new List<string>(Intros.Built);
                if (IntroModName != null) wanted.Add(Intros.FromMods);
                string[] cards = mainframe.IntroCards;
                if (string.Join(",", cards) != string.Join(",", wanted.ToArray())) throw new Exception("Her picker shows " + string.Join(", ", cards) + ".");
                if (mainframe.IntroCardPicked != Intros.Classic) throw new Exception("Her picker didn't mark Classic as picked.");
                string crowded = mainframe.IntroPickerCrowded;
                if (crowded != null) throw new Exception("Her startup animation picker: " + crowded);
                mainframe.TickIntroPicker(0);
                using (Bitmap early = mainframe.IntroCardPicture("peek"))
                {
                    for (double t = 0; t <= 2.4; t += 0.1) mainframe.TickIntroPicker(t);
                    foreach (string id in Intros.Built)
                        if (mainframe.IntroCardDrawn(id) == 0) throw new Exception("Her picker's " + Intros.NameOf(id) + " preview never drew.");
                    mainframe.TickIntroPicker(0.5);
                    using (Bitmap later = mainframe.IntroCardPicture("peek"))
                    {
                        int changed = 0;
                        for (int y = 0; y < later.Height; y += 9)
                            for (int x = 0; x < later.Width; x += 9)
                                if (later.GetPixel(x, y) != early.GetPixel(x, y)) changed++;
                        if (changed < 40) throw new Exception("Her picker's Peek preview didn't move: " + changed + " samples changed.");
                    }
                }
                const int cellW = 480, cellH = 270;
                using (Bitmap sheet = new Bitmap(cellW * 2, cellH * ((Intros.Built.Length + 1) / 2)))
                using (Graphics paper = Graphics.FromImage(sheet))
                {
                    double[] moments = { 1.2, 2.7, 0.7, 1.2, 11.6, 2.4 };
                    for (int i = 0; i < Intros.Built.Length; i++)
                    {
                        mainframe.TickIntroPicker(moments[i]);
                        using (Bitmap card = mainframe.IntroCardPicture(Intros.Built[i])) paper.DrawImage(card, new Rectangle(i % 2 * cellW, i / 2 * cellH, cellW, cellH));
                    }
                    sheet.Save(Path.Combine(output, "intro-picker.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                mainframe.TickIntroPicker(1.1);
                mainframe.IntroPickerShot(Path.Combine(output, "intro-sheet.png"));
                if (!File.Exists(Path.Combine(output, "intro-sheet.png"))) throw new Exception("Her startup animation picker couldn't be pictured.");
                mainframe.PickIntroCard("up-close");
                if (IntroPick != "up-close" || preferences.IntroPick != "up-close" || mainframe.IntroCardPicked != "up-close" || mainframe.IntroPickShown != "Up close") throw new Exception("Picking Up close in her picker didn't stick: " + IntroPick + ", " + mainframe.IntroPickShown + ".");
                mainframe.PickIntroCard(Intros.Holocall);
                if (IntroPick != Intros.Holocall || preferences.IntroPick != Intros.Holocall || mainframe.IntroCardPicked != Intros.Holocall || mainframe.IntroPickShown != "Holocall")
                    throw new Exception("Picking Holocall in her picker didn't stick.");
                preferences.NoIntro = true;
                mainframe.Sync();
                mainframe.OpenIntroPicker();
                if (!mainframe.IntroPickerNote.Contains("off")) throw new Exception("Her picker didn't say Glitch in at startup is off: " + mainframe.IntroPickerNote);
                preferences.NoIntro = noIntroWas;
                mainframe.Sync();
                bool shownWas = !hidden;
                mainframe.PickIntroCard("peek");
                mainframe.PlayIntroCard();
                if (shownWas && outro != null)
                {
                    outroAt = clock.Elapsed.TotalSeconds - 1;
                    Tick();
                }
                bool played = until(() => introScreen != null);
                bool back = until(() => introScreen == null && (!shownWas || !hidden));
                if (!played || !back) throw new Exception("Play on screen " + (played ? "didn't bring her back" : "didn't play Peek") + ".");
                mainframe.CloseIntroPicker();
                if (mainframe.IntroPickerOpen) throw new Exception("Her startup animation picker didn't close.");
            }
            finally
            {
                mainframe.CloseIntroPicker();
                preferences.IntroPick = pickWas;
                preferences.NoIntro = noIntroWas;
                SavePreferences();
                mainframe.Sync();
            }
            checks.Add("PASS startup animation picker: Classic, Peek, Up close and Door each preview live beside Glitch in at startup, a pick sticks and shows on the button, and Play on screen plays it and brings her back");
        }

        private void CheckModReading(List<string> checks, Func<string, string, string> sample, Func<string, string, string> code)
        {
            Mods mods = ModList;
            string mixed = Mods.Tidied("class A{void B(){var s=\"a{b;c}\";var v=@\"x\"\"{;\"\"y\";// a; brace } here\nC();}}").Replace("\r", "");
            if (mixed != "class A{\n    void B(){\n        var s=\"a{b;c}\";\n        var v=@\"x\"\"{;\"\"y\";\n        // a; brace } here\n        C();\n    }\n}\n") throw new Exception("Laying out packed code moved a brace or semicolon inside a string or comment: " + mixed);
            string minified = "";
            for (int i = 0; i < 80; i++) minified += "int v" + i + "=1;";
            string blob = "var x = \"" + new string('A', 900) + "\";", words = "var s = \"" + new string('a', 300) + " " + new string('b', 400) + "\";\nC();";
            bool packed, wordsPacked, minifiedPacked;
            if (Mods.Unreadable(blob, out packed) == null || !packed || Mods.Unreadable(words, out wordsPacked) != null || Mods.Unreadable(minified, out minifiedPacked) == null || minifiedPacked || Mods.Unreadable("class A\n{\n    void B() { }\n}\n", out packed) != null) throw new Exception("Unreadable code wasn't told from readable code.");
            string where = string.Join(",", Mods.Addresses("var u = \"https://api.example.com/v1\"; var l = \"http://localhost:5000\"; var h = \"discord.com\"; var v = \"1.2.3.4\";"));
            if (where != "api.example.com,discord.com") throw new Exception("A mod's addresses came out wrong: " + where);
            ModFile tight = new ModFile { Id = "smoke-tight", Name = "Tight" };
            Mods.Look(tight, minified);
            string unclear = Mods.Unclear(tight), copy = Path.Combine(Path.GetTempPath(), "capri-mod-smoke-tight-readable.cs");
            if (!tight.AskTwice || tight.Tidy == null || !File.Exists(copy) || unclear.IndexOf(copy, StringComparison.Ordinal) < 0 || File.ReadAllText(copy).Split('\n').Length < 80) throw new Exception("Minified code didn't get a readable copy and a second question.");
            File.Delete(copy);
            ModFile seen = null;
            int asked = 0;
            Func<ModFile, string, bool> was = mainframe.ModAsk;
            mainframe.ModAsk = delegate(ModFile asking, string fingerprint) { asked++; seen = asking; return false; };
            try
            {
                bool let = mainframe.ImportMod(sample("packed" + Mods.CodeExtension, code("packed", "public class M : ICapriMod { public void Start(ICapriHost h) { System.Reflection.Assembly.Load(Convert.FromBase64String(\"AA==\")); } public bool Heard(string w) { return false; } public void Stop() { } }")));
                if (let || asked != 0 || mods.All.Count != 0 || mainframe.ModStatusText.IndexOf("won't approve it", StringComparison.Ordinal) < 0) throw new Exception("A mod that unpacks hidden text and loads code was asked about or let in: " + mainframe.ModStatusText);
                mainframe.ImportMod(sample("reader" + Mods.CodeExtension, code("reader", "public class M : ICapriMod { public void Start(ICapriHost h) { new System.Net.WebClient().DownloadString(\"https://example.com/x\"); } public bool Heard(string w) { return false; } public void Stop() { } }")));
                if (asked != 1 || seen == null || seen.Unreadable != null || seen.AskTwice || !seen.AskAgain || mods.All.Count != 0 || Mods.Consent(seen, "x").IndexOf("Reading its code, Capri sees that it:\n- uses the network\n- contacts example.com\n", StringComparison.Ordinal) < 0) throw new Exception("The code mod question didn't say what its code reaches for: " + (seen == null ? "not asked" : string.Join(" / ", seen.Reaches)));
            }
            finally { mainframe.ModAsk = was; }
            List<string> questions = new List<string>();
            Func<string, string, bool> answer = delegate(string title, string text)
            {
                questions.Add(title);
                return title != Mods.RiskyTitle;
            };
            if (Mods.ApproveRun(seen, "fixture", answer) || questions.Count != 2 || !Mods.Risky(seen).Contains("uses the network"))
                throw new Exception("A readable code mod with wider access ran after the second question was declined.");
            ModFile both = new ModFile { Id = "smoke-tight-network", Name = "Tight network", AskTwice = true, AskAgain = true, Unreadable = "packed" };
            questions.Clear();
            if (Mods.ApproveRun(both, "fixture", answer) || questions.Count != 3 || questions[1] != "Run code you can't read?")
                throw new Exception("A code mod can need both additional questions.");
            questions.Clear();
            try
            {
                if (!Mods.ApproveRun(tight, "fixture", answer) || questions.Count != 2)
                    throw new Exception("A code mod with only the unreadable warning got the wider-access question.");
            }
            finally { File.Delete(copy); }
            checks.Add("PASS code mods with wider access require separate consent alongside any unreadable-code question");
            checks.Add("PASS code mods: before asking she lists what a mod's code reaches for and the addresses it contacts, says when its code can't be read, lays minified code back out and asks a second time, and refuses one that unpacks hidden text and loads code without asking");
        }

        internal void CheckCodeMods(List<string> checks, string output)
        {
            Mods mods = ModList;
            int asked = 0;
            bool answer = false;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { asked++; return answer; };
            Func<string, string, string> sample = delegate(string name, string body)
            {
                string file = Path.Combine(output, name);
                File.WriteAllText(file, body);
                return file;
            };
            Func<string, string, string> code = delegate(string id, string body)
            {
                return "// capri-mod: 1\n// id: " + id + "\n// name: " + id + "\n// version: 1\n// author: Smoke\n// description: A test.\nusing System; using System.IO; using CapriDesktop;\n" + body;
            };
            try
            {
                foreach (Mod old in mods.All.ToArray()) mods.Remove(old);
                string body = "public class M : ICapriMod { ICapriHost c; public void Start(ICapriHost h) { c = h; File.AppendAllText(Path.Combine(h.Folder, \"started\"), \"x\"); } public bool Heard(string w) { if (w != \"mod check\") return false; c.Say(\"Code mod online.\"); return true; } public void Stop() { File.WriteAllText(Path.Combine(c.Folder, \"stopped\"), \"x\"); } }";
                string file = sample("hello" + Mods.CodeExtension, code("hello", body));
                string started = Path.Combine(mods.Folder, "hello-data", "started"), stopped = Path.Combine(mods.Folder, "hello-data", "stopped");
                if (mainframe.ImportMod(file) || asked != 1 || mods.All.Count != 0 || mods.Running != 0 || File.Exists(started)) throw new Exception("A code mod ran without being approved.");
                checks.Add("PASS code mods: saying no leaves nothing installed and runs nothing");
                answer = true;
                if (!mainframe.ImportMod(file)) throw new Exception("An approved code mod was refused: " + mainframe.ModStatusText);
                if (mods.Running != 1 || !File.Exists(started) || !mods.All[0].Code || !mods.All[0].On) throw new Exception("An approved code mod did not start.");
                if (mods.Heard("something else")) throw new Exception("A mod took a line it didn't want.");
                string replyWas = reply;
                Hear("mod check", "mod check", "> you: ");
                for (int i = 0; i < 20 && reply != "Code mod online."; i++) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(50); }
                if (reply != "Code mod online.") throw new Exception("A code mod's line wasn't said. Reply: " + replyWas + " -> " + reply);
                checks.Add("PASS code mods: approved code compiles, starts, hears what they say and speaks through her");
                mods.StopCode();
                File.AppendAllText(mods.All[0].Path, "\n// changed");
                mods.Load();
                if (!mods.All[0].Changed || mods.All[0].On) throw new Exception("A changed code mod kept its approval.");
                int startsWere = File.ReadAllText(started).Length;
                bool started2 = false;
                mods.StartCode(delegate(Action act) { act(); started2 = true; });
                Thread.Sleep(300);
                if (started2 || mods.Running != 0 || File.ReadAllText(started).Length != startsWere) throw new Exception("A changed code mod ran.");
                answer = false;
                if (mainframe.SwitchModForTest(0) || mods.Running != 0 || mods.All[0].On) throw new Exception("A changed code mod turned on after they said no.");
                answer = true;
                if (!mainframe.SwitchModForTest(0) || mods.Running != 1 || !mods.All[0].On || mods.All[0].Changed) throw new Exception("Approving a changed code mod did not run it.");
                checks.Add("PASS code mods: any edit needs approving again, and until then it stays off");
                mods.StopCode();
                mods.Load();
                List<Action> queued = new List<Action>();
                mods.StartCode(delegate(Action act) { lock (queued) queued.Add(act); });
                for (int i = 0; i < 600; i++)
                {
                    lock (queued) if (queued.Count >= 2) break;
                    Thread.Sleep(50);
                }
                lock (queued)
                {
                    if (queued.Count < 2) throw new Exception("An approved code mod did not compile at start.");
                    foreach (Action act in queued) act();
                }
                if (!mods.CodeSettled) throw new Exception("Code mods never said they'd settled.");
                if (mods.Running != 1) throw new Exception("An approved code mod did not come back after a restart: " + string.Join(" | ", mods.Problems));
                if (!mainframe.SwitchModForTest(0) || mods.Running != 0 || !File.Exists(stopped)) throw new Exception("Turning a code mod off did not stop it.");
                mods.Load();
                if (mods.All[0].On || mods.All[0].Changed) throw new Exception("Off did not last, or looked like an edit.");
                mods.Remove(mods.All[0]);
                checks.Add("PASS code mods: approved ones start with her, and off stops them and stays off");
                string[,] bad =
                {
                    { "broken", "public class M : ICapriMod { nope }", "compile" },
                    { "none", "public class M { }", "exactly one" },
                    { "twoclasses", "public class A : ICapriMod { public void Start(ICapriHost h) { } public bool Heard(string w) { return false; } public void Stop() { } } public class B : A { }", "exactly one" },
                    { "throws", "public class M : ICapriMod { public void Start(ICapriHost h) { throw new Exception(\"boom\"); } public bool Heard(string w) { return false; } public void Stop() { } }", "boom" },
                    { "maker", "public class M : ICapriMod { public M() { throw new Exception(\"bang\"); } public void Start(ICapriHost h) { } public bool Heard(string w) { return false; } public void Stop() { } }", "bang" }
                };
                for (int i = 0; i < bad.GetLength(0); i++)
                {
                    bool let = mainframe.ImportMod(sample(bad[i, 0] + Mods.CodeExtension, code(bad[i, 0], bad[i, 1])));
                    if (bad[i, 0] == "throws")
                    {
                        if (let || mods.Running != 0 || mainframe.ModStatusText.IndexOf(bad[i, 2], StringComparison.Ordinal) < 0 || mods.All.Count != 1 || mods.All[0].On || !mainframe.ModStatusText.EndsWith("It's saved, and off until you turn it on again.", StringComparison.Ordinal) || !mainframe.ModStatusHovers) throw new Exception("A mod that throws at start was let run, or still showed On: " + mainframe.ModStatusText);
                        if (Brain.LogPath != null && (!File.Exists(Brain.LogPath) || File.ReadAllText(Brain.LogPath).IndexOf("off until you turn it on again", StringComparison.Ordinal) < 0)) throw new Exception("A mod that failed to start left no line in errors.txt.");
                        checks.Add("PASS code mods: one whose Start fails is saved but shows off and says so, its reason goes to errors.txt, and the Mods status line takes the mouse so a long error shows in full on hover");
                        foreach (Mod left in mods.All.ToArray()) mods.Remove(left);
                    }
                    else if (let || mods.All.Count != 0 || mainframe.ModStatusText.IndexOf(bad[i, 2], StringComparison.Ordinal) < 0) throw new Exception("A bad code mod was let in: " + bad[i, 0] + ": " + mainframe.ModStatusText);
                }
                string thrower = code("thrower", "public class M : ICapriMod { public void Start(ICapriHost h) { } public bool Heard(string w) { throw new Exception(\"boom\"); } public void Stop() { throw new Exception(\"boom\"); } }");
                if (!mainframe.ImportMod(sample("thrower" + Mods.CodeExtension, thrower))) throw new Exception("A mod that throws later was refused.");
                if (mods.Heard("anything") || mods.All.Count != 1) throw new Exception("A throwing mod took a line.");
                mods.Remove(mods.All[0]);
                if (mods.Running != 0) throw new Exception("A throwing mod could not be removed.");
                if (mainframe.ImportMod(sample("noheader" + Mods.CodeExtension, "using System;"))) throw new Exception("A file with no details was let in.");
                checks.Add("PASS code mods: broken code is refused with its reason, and a mod that throws can't take her down");
                CheckModReading(checks, sample, code);
                CheckModHooks(checks, output);
                CheckIntros(checks, output);
            }
            finally
            {
                mainframe.ModAsk = askWas;
                mods.StopCode();
                foreach (Mod left in mods.All.ToArray()) mods.Remove(left);
            }
        }
    }
#endif
}
