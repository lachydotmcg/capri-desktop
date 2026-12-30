using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace CapriDesktop
{
    internal sealed partial class Mods
    {
        internal static bool WithStarters;
        internal const string MailStarter = "email";

        private static readonly string[][] Starters =
        {
            new[] { MailStarter, "Email", "Checks, searches and reads your email, and writes mail for you. Works with Gmail, iCloud, Yahoo, Fastmail and others through an app password.", "\"mail\":{\"type\":\"capri\",\"builtin\":\"mail\"}", "\"accounts\",\"send\",\"network\"", "\"send_mail\"", "Checks, reads and writes your email." },
            new[] { "notion", "Notion", "Searches, reads and edits your Notion pages and databases. You sign in to Notion in your browser.", "\"notion\":{\"type\":\"http\",\"url\":\"https://mcp.notion.com/mcp\"}", "\"accounts\",\"network\"", "", "Searches, reads and edits your Notion pages." },
            new[] { "linear", "Linear", "Finds, makes and updates your Linear issues and projects. You sign in to Linear in your browser.", "\"linear\":{\"type\":\"http\",\"url\":\"https://mcp.linear.app/mcp\"}", "\"accounts\",\"network\"", "", "Finds, makes and updates your Linear issues." },
            new[] { "todoist", "Todoist", "Finds, adds and updates your Todoist tasks and projects. You sign in to Todoist in your browser.", "\"todoist\":{\"type\":\"http\",\"url\":\"https://ai.todoist.net/mcp\"}", "\"accounts\",\"network\"", "", "Finds, adds and updates your tasks and projects." },
            new[] { "github", "GitHub", "Reads and works on repositories, issues and pull requests. Connect with a personal access token limited to the repositories and permissions you choose.", "\"github\":{\"type\":\"http\",\"url\":\"https://api.githubcopilot.com/mcp/\",\"auth\":{\"type\":\"token\"}}", "\"accounts\",\"network\"", "", "Works with your repositories, issues and pull requests." },
            new[] { "atlassian", "Atlassian", "Searches and works with your Jira issues and Confluence pages through Atlassian's hosted service. Your organization may need to approve the connection.", "\"atlassian\":{\"type\":\"http\",\"url\":\"https://mcp.atlassian.com/v2/mcp\"}", "\"accounts\",\"network\"", "", "Works with your Jira issues and Confluence pages." },
            new[] { "monday", "monday.com", "Reads and updates your monday.com boards and items. Sign in in your browser; your account admin may need to approve Capri and its redirect address.", "\"monday\":{\"type\":\"http\",\"url\":\"https://mcp.monday.com/mcp\"}", "\"accounts\",\"network\"", "", "Reads and updates your boards and items." },
            new[] { "miro", "Miro", "Reads and updates your Miro boards. Sign in and choose the team your boards belong to. Enterprise organizations may need an admin to enable MCP first.", "\"miro\":{\"type\":\"http\",\"url\":\"https://mcp.miro.com/\"}", "\"accounts\",\"network\"", "", "Reads and updates boards in your selected Miro team." },
            new[] { "cloudflare-docs", "Cloudflare Docs", "Searches public Cloudflare developer documentation. No account or sign-in is required.", "\"cloudflare-docs\":{\"type\":\"http\",\"url\":\"https://docs.mcp.cloudflare.com/mcp\"}", "\"network\"", "", "Searches public Cloudflare developer documentation. No account required." },
            new[] { "keenable", "Keenable Web Search", "Searches the open web and fetches public pages through Keenable's hosted MCP service. No account or sign-in is required.", "\"keenable\":{\"type\":\"http\",\"url\":\"https://api.keenable.ai/mcp-public\"}", "\"network\"", "", "Searches the open web and reads pages. No account required." },
            new[] { "healthvietnam", "HealthVietnam", "Looks up evidence-based medical guides, WHO clinical and nutrition calculators, and multilingual health topics. No account or sign-in is required.", "\"healthvietnam\":{\"type\":\"http\",\"url\":\"https://healthvietnam.com/mcp\"}", "\"network\"", "", "Looks up medical guides and clinical calculators. No account required." },
            new[] { "context7", "Context7", "Finds current library documentation and code examples. Add a Context7 API key from your dashboard; account limits and available libraries apply.", "\"context7\":{\"type\":\"http\",\"url\":\"https://mcp.context7.com/mcp\",\"auth\":{\"type\":\"token\"}}", "\"accounts\",\"network\"", "", "Finds current library documentation and code examples with your Context7 API key." }
        };

        internal const int Envelope = 0, Page = 1, Checklist = 2, Plug = 3;

        internal sealed class MailProvider
        {
            internal string Name, Tint, Page, PageKey, Note;
            internal ServiceLogo Logo;
            internal string[] Domains = new string[0], Steps = new string[0];
            internal bool Closed, Other;
        }

        internal static readonly MailProvider[] MailProviders =
        {
            new MailProvider { Name = "Gmail", Tint = ServiceLogo.Gmail.Hex, Logo = ServiceLogo.Gmail, Domains = new[] { "gmail.com", "googlemail.com" }, Page = "https://myaccount.google.com/apppasswords", PageKey = "Open Gmail's app password page",
                Steps = new[] { "Turn on 2-Step Verification in your Google Account.", "Open the page below and make an app password called Capri.", "Copy the 16 letters it shows you." } },
            new MailProvider { Name = "iCloud", Tint = ServiceLogo.ICloud.Hex, Logo = ServiceLogo.ICloud, Domains = new[] { "icloud.com", "me.com", "mac.com" }, Page = "https://account.apple.com", PageKey = "Open Apple's account page",
                Steps = new[] { "Two-factor authentication needs to be on.", "Open the page below, then Sign-In and Security.", "Pick App-Specific Passwords, make one called Capri and copy it." } },
            new MailProvider { Name = "Yahoo", Tint = "#6001D2", Domains = new[] { "yahoo.com", "yahoo.", "ymail.com", "rocketmail.com" }, Page = "https://login.yahoo.com/account/security", PageKey = "Open Yahoo's security page",
                Steps = new[] { "Open the page below and sign in.", "Under External connections, press Create app password.", "Type Capri, press Generate password and copy it." } },
            new MailProvider { Name = "AOL", Tint = "#3399FF", Domains = new[] { "aol.com" }, Page = "https://login.aol.com/myaccount/security", PageKey = "Open AOL's security page",
                Steps = new[] { "Open the page below and sign in.", "Press Generate app password, then Get Started.", "Type Capri, press Generate password and copy it." } },
            new MailProvider { Name = "Fastmail", Tint = "#0067B9", Domains = new[] { "fastmail.com", "fastmail.fm" }, Page = "https://app.fastmail.com/settings/security", PageKey = "Open Fastmail's security page",
                Steps = new[] { "App passwords need a paid Fastmail plan.", "On the page below, press Manage app passwords, then New app password.", "Keep Mail, Contacts & Calendars, press Generate password and copy it." } },
            new MailProvider { Name = "Outlook / Hotmail", Tint = "#0078D4", Domains = new[] { "outlook.com", "hotmail.com", "live.com", "msn.com", "outlook.", "hotmail." }, Closed = true, Note = MailAccount.OutlookNote },
            new MailProvider { Name = "Other", Tint = "#00E86E", Other = true,
                Steps = new[] { "Open your email's security settings.", "Make an app password called Capri.", "Copy it. Your email's help pages name its IMAP and SMTP servers." } }
        };

        internal const string AppPasswordLine = "An app password is a separate password just for Capri. Your normal password stays yours.";

        internal static MailProvider OtherMail { get { return MailProviders[MailProviders.Length - 1]; } }

        internal static MailProvider ProviderFor(string address)
        {
            string domain = MailAccount.Domain(address ?? "");
            if (domain.Length == 0) return null;
            foreach (MailProvider provider in MailProviders)
                foreach (string one in provider.Domains)
                    if (domain == one || (one.EndsWith(".", StringComparison.Ordinal) && domain.StartsWith(one, StringComparison.Ordinal) && domain.Length > one.Length)) return provider;
            int dot = domain.LastIndexOf('.');
            return dot > 0 && dot < domain.Length - 2 ? OtherMail : null;
        }

        internal static bool HostsShown(MailProvider picked, string address)
        {
            if (picked == null || picked.Closed) return false;
            if (NeedsHosts(address) && ProviderFor(address) != null) return true;
            return picked.Other && ProviderFor(address) == null;
        }

        internal static string PluginLine(Mod mod)
        {
            if (mod.Starter) foreach (string[] starter in Starters) if (starter[0] == mod.File.Id) return starter[6];
            return mod.File.Description ?? "";
        }

        internal static int PluginPicture(Mod mod)
        {
            if (Builtin(mod, "mail")) return Envelope;
            if (mod.Starter && mod.File.Id == "notion") return Page;
            if (mod.Starter && mod.File.Id == "linear") return Checklist;
            return Plug;
        }

        // Starter services show their own marks; Email keeps its envelope until a known provider is connected.
        internal static ServiceLogo PluginLogo(Mod mod)
        {
            if (mod == null || !mod.Starter) return null;
            if (mod.File.Id == "notion") return ServiceLogo.Notion;
            if (mod.File.Id == "linear") return ServiceLogo.Linear;
            if (mod.File.Id == "todoist") return ServiceLogo.Todoist;
            if (mod.File.Id == "github") return ServiceLogo.GitHub;
            if (mod.File.Id == "atlassian") return ServiceLogo.Atlassian;
            if (mod.File.Id == "monday") return ServiceLogo.Monday;
            if (mod.File.Id == "miro") return ServiceLogo.Miro;
            if (mod.File.Id == "cloudflare-docs") return ServiceLogo.Cloudflare;
            if (mod.File.Id == "context7") return ServiceLogo.Context7;
            if (!Builtin(mod, "mail") || !MailTools.Ready) return null;
            MailProvider provider = ProviderFor(MailTools.Account.Address);
            return provider == null ? null : provider.Logo;
        }

        internal static string PluginState(Mod mod)
        {
            if (!mod.On) return "Off";
            if (Builtin(mod, "mail")) return MailTools.Ready ? "Connected" : "Set up";
            if (PublicStarter(mod) || !Online(mod)) return "On";
            if (Plugins.Trouble(mod.File.Id) == McpSignInNeeded.Said) return "Sign in";
            return Plugins.SignedIn(mod.File.Id) ? "Connected" : "On";
        }

        internal static List<Mod> PluginsOf(List<Mod> all)
        {
            List<Mod> found = all.FindAll(delegate(Mod mod) { return mod.Plugin; });
            List<Mod> starters = found.FindAll(delegate(Mod mod) { return mod.Starter; });
            starters.Sort(delegate(Mod one, Mod other) { return StarterAt(one).CompareTo(StarterAt(other)); });
            starters.AddRange(found.FindAll(delegate(Mod mod) { return !mod.Starter; }));
            return starters;
        }

        private static int StarterAt(Mod mod)
        {
            for (int i = 0; i < Starters.Length; i++) if (Starters[i][0] == mod.File.Id) return i;
            return Starters.Length;
        }

        private string StartersFile { get { return Path.Combine(pluginFolder, "starters.txt"); } }

        private Dictionary<string, string> StartersMade()
        {
            Dictionary<string, string> made = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(StartersFile)) return made;
                foreach (string line in File.ReadAllLines(StartersFile))
                {
                    string[] parts = line.Trim().Split(' ');
                    if (parts.Length == 2) made[parts[0]] = parts[1];
                }
            }
            catch (IOException error) { Brain.Log("mods", -1, error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
            return made;
        }

        private bool IsStarter(string id, string hash)
        {
            string made;
            return StartersMade().TryGetValue(id, out made) && made == hash;
        }

        internal static bool Builtin(Mod mod, string name)
        {
            if (mod == null || !mod.Plugin || mod.Info == null) return false;
            foreach (PluginServer server in mod.Info.Servers) if (server.BuiltIn == name) return true;
            return false;
        }

        internal static bool Online(Mod mod)
        {
            if (mod == null || !mod.Plugin || mod.Info == null) return false;
            foreach (PluginServer server in mod.Info.Servers) if (server.Url != null) return true;
            return false;
        }

        internal static PluginServer TokenServer(Mod mod)
        {
            return mod != null && mod.Plugin && mod.Info != null && mod.Info.Servers.Length == 1 && mod.Info.Servers[0].Online && mod.Info.Servers[0].TokenEntry ? mod.Info.Servers[0] : null;
        }

        internal static bool PublicStarter(Mod mod)
        {
            if (mod == null || !mod.Starter || mod.Info == null || mod.Info.Servers.Length != 1 || mod.Info.Servers[0].TokenEntry) return false;
            string url = mod.Info.Servers[0].Url;
            return (mod.File.Id == "cloudflare-docs" && url == "https://docs.mcp.cloudflare.com/mcp")
                || (mod.File.Id == "keenable" && url == "https://api.keenable.ai/mcp-public")
                || (mod.File.Id == "healthvietnam" && url == "https://healthvietnam.com/mcp");
        }

        internal static string TokenLabel(Mod mod) { return mod.Starter && mod.File.Id == "context7" ? "API key" : "Personal access token"; }
        internal static string TokenPage(Mod mod) { return !mod.Starter ? null : mod.File.Id == "context7" ? "https://context7.com/dashboard" : mod.File.Id == "github" ? "https://github.com/settings/personal-access-tokens" : null; }
        internal static string TokenPageLabel(Mod mod) { return mod.File.Id == "context7" ? "Open Context7's dashboard" : "Open GitHub's token settings"; }

        internal static string TokenSetupNote(Mod mod)
        {
            return mod.File.Id == "context7" && mod.Starter ? "Open your Context7 dashboard, create an API key and paste it below. Your plan limits and available documentation apply. Capri uses it only with Context7."
                : mod.File.Id == "github" && mod.Starter ? "Make a fine-grained GitHub personal access token. Choose only the repositories and permissions you want Capri to use, then paste the token below. Your organization may need to approve it."
                : "Make a personal access token in this service's account settings, with only the access you want Capri to have, then paste it below.";
        }

        internal void AddStarters()
        {
            Dictionary<string, string> made = StartersMade();
            bool wrote = false;
            foreach (string[] starter in Starters)
            {
                string id = starter[0], file = Path.Combine(folder, id + PluginExtension);
                if (made.ContainsKey(id) || File.Exists(file)) continue;
                try
                {
                    Directory.CreateDirectory(folder);
                    string manifest = "{\"name\":\"" + id + "\",\"displayName\":\"" + starter[1] + "\",\"version\":\"1.0.0\",\"author\":{\"name\":\"Capri\"},\"description\":" + PluginJson.Quote(starter[2])
                        + ",\"mcpServers\":{" + starter[3] + "},\"capri\":{\"permissions\":[" + starter[4] + "]" + (starter[5].Length == 0 ? "" : ",\"ask\":[" + starter[5] + "]") + "}}";
                    using (MemoryStream bytes = new MemoryStream())
                    {
                        using (ZipArchive zip = new ZipArchive(bytes, ZipArchiveMode.Create, true))
                        {
                            ZipArchiveEntry entry = zip.CreateEntry(".claude-plugin/plugin.json");
                            entry.LastWriteTime = new DateTimeOffset(2026, 11, 19, 0, 0, 0, TimeSpan.Zero);
                            using (Stream into = entry.Open())
                            {
                                byte[] text = new UTF8Encoding(false).GetBytes(manifest);
                                into.Write(text, 0, text.Length);
                            }
                        }
                        byte[] all = bytes.ToArray();
                        File.WriteAllBytes(file, all);
                        made[id] = HashOf(all);
                        wrote = true;
                    }
                }
                catch (IOException error) { Brain.Log("mods", -1, error.Message); }
                catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
            }
            if (!wrote) return;
            try
            {
                Directory.CreateDirectory(pluginFolder);
                List<string> lines = new List<string>();
                foreach (KeyValuePair<string, string> pair in made) lines.Add(pair.Key + " " + pair.Value);
                File.WriteAllLines(StartersFile, lines.ToArray());
            }
            catch (IOException error) { Brain.Log("mods", -1, error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
        }

        internal static string StarterAbout(Mod mod)
        {
            if (!mod.Starter || mod.On) return null;
            if (Builtin(mod, "mail")) return "STARTER. Turn it on and give her an app password. ";
            if (PublicStarter(mod)) return "STARTER. Turn it on. No account or sign-in required. ";
            if (TokenServer(mod) != null) return "STARTER. Turn it on and add your " + TokenLabel(mod).ToLowerInvariant() + ". ";
            if (Online(mod)) return "STARTER. Turn it on and sign in, in your browser. ";
            return "STARTER. ";
        }

        internal static MailAccount MailFromForm(string address, string password, string incoming, string outgoing, out string problem)
        {
            address = (address ?? "").Trim();
            problem = MailAccount.Unsupported(address);
            if (problem != null) return null;
            MailAccount account = MailAccount.ForAddress(address);
            if (!account.Known)
            {
                int port;
                string host = Host(incoming, 993, out port);
                account.ImapHost = host;
                account.ImapPort = port;
                host = Host(outgoing, 587, out port);
                account.SmtpHost = host;
                account.SmtpPort = port;
                account.SmtpImplicitTls = port == 465;
                account.Password = password ?? "";
            }
            else account.Password = (password ?? "").Replace(" ", "");
            return account;
        }

        private static string Host(string typed, int usual, out int port)
        {
            string text = (typed ?? "").Trim();
            port = usual;
            int colon = text.LastIndexOf(':');
            int given;
            if (colon > 0 && int.TryParse(text.Substring(colon + 1), out given) && given > 0 && given < 65536) { port = given; text = text.Substring(0, colon); }
            return text;
        }

        internal static bool NeedsHosts(string address)
        {
            address = (address ?? "").Trim();
            return address.IndexOf('@') > 0 && MailAccount.Unsupported(address) == null && !MailAccount.ForAddress(address).Known;
        }
    }
}
