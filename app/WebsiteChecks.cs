using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace CapriDesktop
{
    [DataContract]
    internal sealed class WebsiteCheck
    {
        [DataMember] internal string Id = "", Name = "", Url = "", Focus = "";
        [DataMember] internal int Hours;
        [DataMember] internal bool Paused;
        [DataMember] internal long Next, Checked, Changed;
        [DataMember] internal string Baseline, Before, After, Result;
        [DataMember(EmitDefaultValue = false)] internal string Condition, Evidence, Symbol, QuoteKey, Query, Source, EvidenceSource, Seen;
        [DataMember(EmitDefaultValue = false)] internal bool Matched, Topic;
        [DataMember(EmitDefaultValue = false)] internal decimal Price, PreviousPrice, MinimumDrop;
        [DataMember(EmitDefaultValue = false)] internal int ConsecutiveDrops;
        [DataMember(EmitDefaultValue = false)] internal long QuoteTime;

        internal bool Stock { get { return !string.IsNullOrEmpty(Symbol); } }
        internal bool UsesBrain { get { return Topic || Stock || !string.IsNullOrEmpty(Condition); } }
        internal string SharedName { get { return Topic && Name == WebsiteText.Clean(Condition, 50) ? "Topic watch" : Name; } }
        internal string Notice { get { return Stock ? Symbol + " fell" : UsesBrain ? "Your condition was met" : "Website changed"; } }

        internal WebsiteCheck Copy() { return (WebsiteCheck)MemberwiseClone(); }
        internal WebsiteCheck Visible()
        {
            WebsiteCheck copy = Copy();
            copy.QuoteKey = null;
            return copy;
        }
    }

    internal sealed class WebsiteReply
    {
        internal readonly string Error, Preview;
        internal WebsiteReply(string error, string preview = null) { Error = error; Preview = preview; }
    }

    internal static class WebsiteText
    {
        internal const int Most = 24000, FocusMost = 110, PreviewMost = 900, NoticeMost = 156;
        private static readonly HashSet<string> Ignored = new HashSet<string>(new[] { "script", "style", "template", "title", "head", "svg", "noscript", "nav", "footer", "iframe" }, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> Blocks = new HashSet<string>(new[] { "body", "article", "section", "main", "div", "p", "li", "ul", "ol", "td", "th", "tr", "br", "hr", "h1", "h2", "h3", "h4", "h5", "h6", "dt", "dd", "blockquote", "pre" }, StringComparer.OrdinalIgnoreCase);

        internal static string Clean(string text, int max)
        {
            StringBuilder read = new StringBuilder();
            bool gap = false;
            foreach (char c in text ?? "")
            {
                if (char.IsWhiteSpace(c) || char.IsControl(c)) { gap = read.Length > 0; continue; }
                if (char.GetUnicodeCategory(c) == UnicodeCategory.Format) continue;
                if (gap) { read.Append(' '); gap = false; }
                read.Append(c);
                if (read.Length >= max) break;
            }
            if (read.Length > 0 && char.IsHighSurrogate(read[read.Length - 1])) read.Length--;
            return read.ToString().TrimEnd();
        }

        internal static string Extract(WebsiteResponse response, string focus)
        {
            string text = response.Html ? Visible(response.Text ?? "") : response.Text;
            text = Clean(text, WebsiteFetch.BytesMost);
            if (text.Length == 0) throw new WebsiteProblem("This page has no readable text in its response.");
            if (focus.Length == 0) return Clean(text, Most);
            int spot = text.IndexOf(focus, StringComparison.OrdinalIgnoreCase);
            if (spot < 0) return "";
            int start = Math.Max(0, spot - 44);
            return Clean(text.Substring(start, Math.Min(text.Length - start, spot - start + focus.Length + 300)), Most);
        }

        private static string Visible(string html)
        {
            StringBuilder text = new StringBuilder();
            for (int cursor = 0; cursor < html.Length;)
            {
                int open = html.IndexOf('<', cursor);
                if (open < 0) { text.Append(html, cursor, html.Length - cursor); break; }
                text.Append(html, cursor, open - cursor);
                if (open + 4 <= html.Length && string.CompareOrdinal(html, open, "<!--", 0, 4) == 0)
                {
                    int end = html.IndexOf("-->", open + 4, StringComparison.Ordinal);
                    if (end < 0) break;
                    cursor = end + 3;
                    continue;
                }
                int mark = open + 1;
                bool close = mark < html.Length && html[mark] == '/';
                if (close) mark++;
                if (mark < html.Length && html[mark] != '!' && html[mark] != '?' && !char.IsLetter(html[mark])) { text.Append('<'); cursor = open + 1; continue; }
                int tagEnd = mark;
                while (tagEnd < html.Length && (char.IsLetterOrDigit(html[tagEnd]) || html[tagEnd] == '-' || html[tagEnd] == ':')) tagEnd++;
                int endTag = TagEnd(html, tagEnd);
                if (endTag < 0) break;
                string name = html.Substring(mark, tagEnd - mark);
                cursor = endTag + 1;
                if (!close && Ignored.Contains(name) && html[endTag - 1] != '/')
                {
                    cursor = Closing(html, cursor, name);
                    text.Append(' ');
                }
                else if (Blocks.Contains(name)) text.Append(' ');
            }
            return WebUtility.HtmlDecode(text.ToString());
        }

        private static int TagEnd(string text, int at)
        {
            char quote = '\0';
            for (int i = at; i < text.Length; i++)
            {
                char c = text[i];
                if (c == quote) quote = '\0';
                else if (quote == '\0')
                {
                    if (c == '>') return i;
                    if (c == '\'' || c == '"') quote = c;
                }
            }
            return -1;
        }

        private static int Closing(string html, int from, string name)
        {
            string closing = "</" + name;
            int at = from;
            while (at < html.Length)
            {
                at = html.IndexOf(closing, at, StringComparison.OrdinalIgnoreCase);
                if (at < 0) break;
                at += closing.Length;
                if (at >= html.Length) break;
                if (html[at] != '>' && !char.IsWhiteSpace(html[at])) continue;
                int end = TagEnd(html, at);
                if (end >= 0) return end + 1;
                break;
            }
            return html.Length;
        }

        internal static void Difference(string before, string after, out string oldPart, out string newPart)
        {
            int prefix = 0, suffix = 0, max = Math.Min(before.Length, after.Length);
            while (prefix < max && before[prefix] == after[prefix]) prefix++;
            while (suffix < max - prefix && before[before.Length - 1 - suffix] == after[after.Length - 1 - suffix]) suffix++;
            oldPart = Excerpt(before, prefix, suffix);
            newPart = Excerpt(after, prefix, suffix);
        }

        private static string Excerpt(string text, int prefix, int suffix)
        {
            if (text.Length == 0) return "Focus text missing";
            int start = Math.Max(0, prefix - 34), end = Math.Min(text.Length, Math.Max(prefix + 36, text.Length - suffix + 22));
            if (start > 0 && char.IsLowSurrogate(text[start])) start--;
            return (start > 0 ? "…" : "") + Clean(text.Substring(start, end - start), NoticeMost) + (end < text.Length || end - start > NoticeMost ? "…" : "");
        }
    }

    internal sealed class WebsiteChecks : IDisposable
    {
        internal const string Feature = "website-checks";
        internal const int Most = 8;
        internal static readonly int[] Hours = { 1, 4, 12, 24, 168 };
        private readonly object gate = new object();
        private readonly WebsiteFetch fetch;
        private readonly WebsiteAlerts alerts;
        private readonly Func<DateTime> now;
        private readonly Func<string> available;
        private readonly Action<Uri> net;
        private readonly string file;
        private readonly Timer timer;
        private List<WebsiteCheck> rows;
        private Visit busy;
        private bool disposed;
        private DateTime lastManual;
        private string networkStatus;

        internal event Action Changed;
        internal event Action<WebsiteCheck> Found;

        private sealed class Visit
        {
            internal WebsiteCheck Check;
            internal volatile Uri Target;
            internal bool Preview, Manual;
            internal Action<WebsiteReply> Answer;
            internal readonly CancellationTokenSource Stop = new CancellationTokenSource();
        }

        internal WebsiteChecks(string file, Brain brain = null) : this(file, new WebsiteFetch(), () => DateTime.UtcNow, Access, Demand, true, brain == null ? null : new WebsiteAlerts(brain)) { }

        internal WebsiteChecks(string file, WebsiteFetch fetch, Func<DateTime> clock, Func<string> available, Action<Uri> net, bool scheduled, WebsiteAlerts alerts = null)
        {
            this.alerts = alerts;
            this.file = file; this.fetch = fetch; now = clock; this.available = available; this.net = net;
            rows = Load();
            networkStatus = available();
            if (scheduled)
            {
                NetGate.Changed += NetworkChanged;
                timer = new Timer(delegate { Tick(); }, null, 1000, 15000);
            }
        }

        private static string Access()
        {
            if (NetGate.Offline) return "Your PC is in Offline mode.";
            return NetGate.On(Feature) ? null : "Website checks are blocked in your PC’s Privacy settings.";
        }

        private static void Demand(Uri uri)
        {
            string why = Access() ?? NetGate.Check(uri);
            if (why != null) throw new WebsiteProblem(why == "Offline" ? "Your PC is in Offline mode." : "Privacy settings block this page on your PC.");
        }

        private void NetworkChanged()
        {
            Visit visit;
            string current = available();
            bool changed;
            lock (gate)
            {
                visit = busy;
                changed = current != networkStatus;
                networkStatus = current;
            }
            if (visit != null)
            {
                try
                {
                    if (visit.Check.Topic && !NetGate.On("searches")) Cancel(visit);
                    else if (visit.Target != null) net(visit.Target);
                    else if (available() != null) Cancel(visit);
                }
                catch (WebsiteProblem) { Cancel(visit); }
            }
            if (changed) Notify();
        }

        internal string Disabled { get { return available(); } }
        internal string Busy { get { lock (gate) return busy == null ? null : busy.Preview ? "preview" : busy.Check.Id; } }

        internal List<WebsiteCheck> List()
        {
            lock (gate) return rows.ConvertAll(check => check.Visible());
        }

        internal WebsiteCheck Save(string id, string name, string url, string focus, int hours, string condition = null, bool remote = false)
        {
            string rule = WebsiteAlerts.Rule(condition);
            if (remote && rule.Length != 0) throw new WebsiteProblem(WebsiteAlerts.LocalOnly);
            return SaveCheck(id, new WebsiteCheck { Name = name, Url = WebsiteFetch.Address(url).AbsoluteUri, Hours = hours,
                Focus = WebsiteText.Clean(focus, WebsiteText.FocusMost), Condition = rule }, remote);
        }

        internal WebsiteCheck SaveTopic(string id, string name, string task, int hours)
        {
            return SaveCheck(id, WebsiteAlerts.Topic(name, task, hours), false);
        }

        internal WebsiteCheck SaveStock(string id, string name, string symbol, string key, string minimum, string condition)
        {
            return SaveCheck(id, WebsiteAlerts.Stock(name, symbol, key, minimum, condition), false);
        }

        private WebsiteCheck SaveCheck(string id, WebsiteCheck draft, bool remote)
        {
            WebsiteCheck changed;
            Visit cancel = null;
            lock (gate)
            {
                if (disposed) throw new WebsiteProblem("Website checks are closing.");
                if (!draft.Stock && Array.IndexOf(Hours, draft.Hours) < 0) throw new WebsiteProblem("Choose one of the available intervals.");
                WebsiteCheck old = id == null ? null : Find(id);
                if (id != null && old == null) throw new WebsiteProblem("This website check was removed.");
                if (remote && old != null && old.UsesBrain) throw new WebsiteProblem(WebsiteAlerts.LocalOnly);
                if (old == null && rows.Count >= Most) throw new WebsiteProblem("Your PC can keep up to " + Most + " website checks.");
                if (draft.Stock) WebsiteAlerts.UseKey(draft, old);
                bool same = old != null && old.Url == draft.Url && old.Focus == draft.Focus && old.Symbol == draft.Symbol
                    && old.Topic == draft.Topic && (old.Condition ?? "") == draft.Condition && old.MinimumDrop == draft.MinimumDrop;
                changed = same ? old.Copy() : draft;
                if (!same)
                {
                    changed.Id = old == null ? Guid.NewGuid().ToString("N") : old.Id;
                    changed.Paused = old != null && old.Paused;
                }
                changed.Name = WebsiteText.Clean(draft.Name, 66);
                if (changed.Name.Length == 0) changed.Name = draft.Stock ? draft.Symbol + " · Price drop" : draft.Topic ? WebsiteText.Clean(draft.Condition, 50) : WebsiteText.Clean(new Uri(draft.Url).IdnHost, 66);
                changed.QuoteKey = draft.QuoteKey;
                changed.Hours = draft.Hours;
                if (changed.Paused) changed.Next = 0;
                else if (!same) changed.Next = now().Ticks;
                else if (old.Hours != draft.Hours) changed.Next = Next(changed, now()).Ticks;
                Write(Replace(old, changed));
                if (busy != null && busy.Check == old) cancel = busy;
            }
            Cancel(cancel);
            Notify();
            return changed.Visible();
        }

        internal void Pause(string id, bool paused, bool remote = false)
        {
            Visit cancel = null;
            lock (gate)
            {
                WebsiteCheck old = Required(id);
                if (remote && old.UsesBrain && !paused) throw new WebsiteProblem(WebsiteAlerts.LocalOnly);
                if (old.Paused == paused) return;
                WebsiteCheck changed = old.Copy();
                changed.Paused = paused;
                changed.Next = paused ? 0 : now().Ticks;
                Write(Replace(old, changed));
                if (busy != null && busy.Check == old) cancel = busy;
            }
            Cancel(cancel);
            Notify();
        }

        internal void Remove(string id, bool remote = false)
        {
            Visit cancel = null;
            lock (gate)
            {
                WebsiteCheck current = Required(id);
                if (remote && current.UsesBrain) throw new WebsiteProblem(WebsiteAlerts.LocalOnly);
                Write(Replace(current, null));
                if (busy != null && busy.Check == current) cancel = busy;
            }
            Cancel(cancel);
            Notify();
        }

        private WebsiteCheck Find(string id) { return rows.Find(check => check.Id == id); }

        private WebsiteCheck Required(string id)
        {
            WebsiteCheck check = disposed ? null : Find(id);
            if (check == null) throw new WebsiteProblem("This website check is no longer available.");
            return check;
        }

        private List<WebsiteCheck> Replace(WebsiteCheck old, WebsiteCheck changed)
        {
            List<WebsiteCheck> next = new List<WebsiteCheck>(rows);
            if (old != null) next.Remove(old);
            if (changed != null) next.Add(changed);
            return next;
        }

        private static DateTime Next(WebsiteCheck check, DateTime after)
        {
            return check.Stock ? after.AddMinutes(WebsiteAlerts.StockMinutes) : after.AddHours(check.Hours);
        }

        internal void Preview(string url, string focus, Action<WebsiteReply> answer, string condition = null)
        {
            lock (gate)
            {
                WebsiteCheck check = new WebsiteCheck { Url = WebsiteFetch.Address(url).AbsoluteUri, Focus = WebsiteText.Clean(focus, WebsiteText.FocusMost), Condition = WebsiteAlerts.Rule(condition) };
                Start(check, true, true, answer);
            }
            Notify();
        }

        internal void PreviewTopic(string task, Action<WebsiteReply> answer)
        {
            lock (gate) Start(WebsiteAlerts.Topic("", task, 1), true, true, answer);
            Notify();
        }

        internal void PreviewStock(string id, string symbol, string key, Action<WebsiteReply> answer)
        {
            lock (gate)
            {
                WebsiteCheck check = WebsiteAlerts.Stock("", symbol, key, "", "");
                WebsiteAlerts.UseKey(check, id == null ? null : Required(id));
                Start(check, true, true, answer);
            }
            Notify();
        }

        internal void Run(string id, Action<WebsiteReply> answer, bool remote = false)
        {
            lock (gate)
            {
                WebsiteCheck check = Required(id);
                if (remote && check.UsesBrain) throw new WebsiteProblem(WebsiteAlerts.LocalOnly);
                Start(check, false, true, answer);
            }
            Notify();
        }

        internal bool CurrentAlert(WebsiteCheck check)
        {
            lock (gate)
            {
                WebsiteCheck current = disposed ? null : Find(check.Id);
                return current != null && !current.Paused && check.Changed == current.Changed && current.After == check.After;
            }
        }

        internal void Tick()
        {
            lock (gate)
            {
                if (disposed || available() != null || busy != null) return;
                long due = now().Ticks;
                WebsiteCheck first = rows.Where(row => !row.Paused && row.Next <= due).OrderBy(row => row.Next).FirstOrDefault();
                if (first == null) return;
                try { Start(first, false, false, null); }
                catch (WebsiteProblem) { return; }
            }
            Notify();
        }

        private void Start(WebsiteCheck check, bool preview, bool manual, Action<WebsiteReply> answer)
        {
            string why = available();
            if (disposed || why != null) throw new WebsiteProblem(why ?? "Website checks are closing.");
            if (busy != null) throw new WebsiteProblem("A website check is already running. Try again when it finishes.");
            if (manual && (now() - lastManual).TotalSeconds < 12) throw new WebsiteProblem("Wait a few seconds before checking another page.");
            if (manual && !preview && TimeSpan.FromTicks(now().Ticks - check.Checked).TotalSeconds < 60) throw new WebsiteProblem("Wait a minute before running this check again.");
            if (manual) lastManual = now();
            Visit visit = new Visit { Check = check, Preview = preview, Manual = manual, Answer = answer };
            busy = visit;
            ThreadPool.QueueUserWorkItem(delegate { Work(visit); });
        }

        private void Work(Visit visit)
        {
            string read = null, problem = null;
            WebsiteCheck trial = visit.Check.Copy();
            bool notify = false;
            try
            {
                Action<Uri> allow = delegate(Uri address)
                {
                    visit.Stop.Token.ThrowIfCancellationRequested();
                    lock (gate) visit.Target = address;
                    net(address);
                };
                if (trial.UsesBrain)
                {
                    if (alerts == null) throw new WebsiteProblem("Choose a brain for background alerts.");
                    notify = alerts.Check(trial, fetch, allow, now, visit.Preview, visit.Stop.Token, out read);
                }
                else
                {
                    WebsiteResponse reply = fetch.Read(WebsiteFetch.Address(trial.Url), allow, visit.Stop.Token);
                    read = WebsiteText.Extract(reply, trial.Focus);
                }
            }
            catch (WebsiteProblem error) { problem = error.Message; }
            catch (OperationCanceledException) { problem = "The check stopped or timed out."; }
            catch (AuthenticationException) { problem = "Couldn't verify the page’s HTTPS connection."; }
            catch (SocketException) { problem = "Couldn't connect to the page."; }
            catch (AggregateException) { problem = "Couldn't find a public address for the page."; }
            catch (Exception error) { Brain.Log("website-checks", -1, error.GetType().Name); problem = "Couldn't check this page."; }

            WebsiteCheck changed = null;
            lock (gate)
            {
                if (busy == visit) busy = null;
                if (disposed || visit.Stop.IsCancellationRequested || available() != null || !visit.Preview && Find(visit.Check.Id) != visit.Check)
                    problem = "This check stopped before it finished.";
                else if (!visit.Preview)
                {
                    WebsiteCheck completed = problem == null ? trial : visit.Check.Copy();
                    DateTime at = now();
                    completed.Checked = at.Ticks;
                    if (!completed.Paused && (!visit.Manual || completed.Next <= at.Ticks)) completed.Next = Next(completed, at).Ticks;
                    if (problem != null) completed.Result = problem;
                    else if (completed.UsesBrain)
                    {
                        if (notify)
                        {
                            completed.Changed = completed.Checked;
                            changed = completed;
                        }
                    }
                    else
                    {
                        completed.Result = read.Length == 0 ? "Focus text missing" : completed.Baseline == null ? "First reading saved" : "No change";
                        if (completed.Baseline != null && !string.Equals(completed.Baseline, read, StringComparison.Ordinal))
                        {
                            completed.Changed = completed.Checked;
                            completed.Result = "Changed";
                            WebsiteText.Difference(completed.Baseline, read, out completed.Before, out completed.After);
                            changed = completed;
                        }
                        completed.Baseline = read;
                    }
                    try { Write(Replace(visit.Check, completed)); }
                    catch (WebsiteProblem error) { problem = error.Message; changed = null; }
                }
            }
            visit.Stop.Dispose();
            if (visit.Answer != null) visit.Answer(new WebsiteReply(problem, problem != null ? null : read.Length == 0 ? "Focus text missing" : WebsiteText.Clean(read, WebsiteText.PreviewMost)));
            Notify();
            Action<WebsiteCheck> found = Found;
            if (changed != null && found != null) found(changed.Visible());
        }

        private static DataContractJsonSerializer Serializer() { return new DataContractJsonSerializer(typeof(List<WebsiteCheck>)); }

        private List<WebsiteCheck> Load()
        {
            if (!File.Exists(file)) return new List<WebsiteCheck>();
            try
            {
                FileInfo saved = new FileInfo(file);
                if (saved.Length > 2 * 1024 * 1024) return new List<WebsiteCheck>();
                using (MemoryStream input = new MemoryStream(ReadSavedBytes(file)))
                {
                    List<WebsiteCheck> kept = (List<WebsiteCheck>)Serializer().ReadObject(input);
                    return kept == null ? new List<WebsiteCheck>() : kept.Where(ValidSaved).GroupBy(row => row.Id).Select(g => g.First()).Take(Most).ToList();
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (CryptographicException) { }
            catch (SerializationException) { }
            return new List<WebsiteCheck>();
        }

        private static bool ValidSaved(WebsiteCheck row)
        {
            Guid id;
            if (row == null || !Guid.TryParseExact(row.Id, "N", out id) || row.Name == null || row.Url == null || row.Focus == null) return false;
            try
            {
                if (WebsiteAlerts.Rule(row.Condition) != (row.Condition ?? "")) return false;
                if (row.Stock) return WebsiteAlerts.ValidStock(row);
                if (Array.IndexOf(Hours, row.Hours) < 0 || row.QuoteKey != null) return false;
                if (row.Topic) return row.Url.Length == 0 && !string.IsNullOrEmpty(row.Condition);
                WebsiteFetch.Address(row.Url);
                return true;
            }
            catch (WebsiteProblem) { return false; }
        }

        private static byte[] ReadSavedBytes(string file)
        {
#if CROSS
            return WebsiteDisk.Read(file);
#else
            return ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser);
#endif
        }

        private static void WriteSavedBytes(string file, string temp, byte[] bytes)
        {
#if CROSS
            WebsiteDisk.Write(file, temp, bytes);
#else
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(temp, ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser));
#endif
        }

        private void Write(List<WebsiteCheck> next)
        {
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (MemoryStream save = new MemoryStream())
                {
                    Serializer().WriteObject(save, next);
                    WriteSavedBytes(file, temp, save.ToArray());
                }
                if (File.Exists(file)) File.Replace(temp, file, null);
                else File.Move(temp, file);
                rows = next;
            }
            catch (IOException) { throw new WebsiteProblem("Couldn't save website checks on your PC."); }
            catch (UnauthorizedAccessException) { throw new WebsiteProblem("Couldn't save website checks on your PC."); }
            catch (CryptographicException) { throw new WebsiteProblem("Couldn't protect the saved checks on your PC."); }
            finally { try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        private static void Cancel(Visit visit)
        {
            if (visit == null) return;
            try { visit.Stop.Cancel(); } catch (ObjectDisposedException) { }
        }

        private void Notify() { Action changed = Changed; if (changed != null) changed(); }

        public void Dispose()
        {
            Visit visit;
            lock (gate) { disposed = true; visit = busy; }
            if (timer != null) { timer.Dispose(); NetGate.Changed -= NetworkChanged; }
            Cancel(visit);
        }
    }
}
