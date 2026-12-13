using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;

namespace CapriDesktop
{
    internal sealed partial class WebsiteAlerts
    {
        // A watch plans its search from the user's words alone. Page text and model
        // responses to that text can never set the next query or provide a URL.
        private List<Source> Search(WebsiteCheck check, WebsiteFetch fetch, Action<Uri> allow, CancellationToken stop)
        {
            if (!NetGate.On("searches")) throw new WebsiteProblem("Allow Searches and music in Privacy to watch topics.");
            if (string.IsNullOrEmpty(check.Query))
                check.Query = Ask("Turn the user's watch into one short public web search query. Keep product names, locations and topics. "
                    + "Omit notification instructions, schedules, private information and assumptions about the outcome. No URLs, explanations, or quotes. "
                    + "If the task needs a private account, local data, a transaction, or a live stock price, return NONE.",
                    check.Condition, stop);
            string query = WebsiteText.Clean(check.Query, 121);
            if (query.Length < 2 || query.Length > 120 || query != check.Query || query.Equals("NONE", StringComparison.OrdinalIgnoreCase)
                || Regex.IsMatch(query, @"[:/\\@<>{}\[\]\x00-\x1f]"))
                throw new WebsiteProblem("Try a public topic. For share prices, choose Stock alert.");
            string words = Uri.EscapeDataString(query);
            List<Source> sources = new List<Source>();
            Action<Uri> permit = delegate(Uri uri)
            {
                if (!NetGate.On("searches")) throw new WebsiteProblem("Searches are blocked in Privacy.");
                allow(uri);
            };
            Uri search = WebsiteFetch.Address("https://html.duckduckgo.com/html/?q=" + words);
            permit(search);
            WebsiteResponse results = TryRead(fetch, search, permit, stop);
            if (results != null && results.Html)
            {
                foreach (Uri link in Links(results.Text))
                {
                    Uri final = link;
                    WebsiteResponse page = TryRead(fetch, link, delegate(Uri uri) { permit(uri); final = uri; }, stop);
                    if (page == null) continue;
                    string text;
                    try { text = WebsiteText.Extract(page, ""); }
                    catch (WebsiteProblem) { continue; }
                    if (text.Length < 30 || Regex.IsMatch(text, @"(?i)\b(verify you are human|enable javascript and cookies|access denied|just a moment\.\.\.)\b")) continue;
                    sources.Add(new Source { Url = final.AbsoluteUri, Text = WebsiteText.Clean(text, 1900) });
                    if (sources.Count == 2) break;
                }
            }
            if (sources.Count == 0)
            {
                // A search challenge, empty result, or unreadable site is never
                // evidence of a change. Try published headlines as a second source.
                Uri feed = WebsiteFetch.Address("https://news.google.com/rss/search?q=" + words);
                permit(feed);
                WebsiteResponse news = TryRead(fetch, feed, permit, stop);
                if (news != null) ReadHeadlines(news.Text, sources);
            }
            stop.ThrowIfCancellationRequested();
            if (!NetGate.On("searches")) throw new WebsiteProblem("Searches are blocked in Privacy.");
            if (sources.Count == 0) throw new WebsiteProblem("No readable sources this time. Keeping the previous reading.");
            return sources;
        }

        private static WebsiteResponse TryRead(WebsiteFetch fetch, Uri uri, Action<Uri> permit, CancellationToken stop)
        {
            try { return fetch.Read(uri, permit, stop); }
            catch (WebsiteProblem) { }
            catch (IOException) { }
            catch (SocketException) { }
            catch (AuthenticationException) { }
            catch (AggregateException) { }
            stop.ThrowIfCancellationRequested();
            return null;
        }

        internal static List<Uri> Links(string html)
        {
            List<Uri> found = new List<Uri>();
            // Ignore sponsored links, UI links and non-HTTPS destinations. As with
            // manually entered pages, every DNS result and redirect is checked.
            foreach (Match tag in Regex.Matches(html ?? "", @"<a\s[^>]{1,4096}>", RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(250)))
            {
                if (!Regex.IsMatch(tag.Value, @"\bclass\s*=\s*[""'][^""']*\bresult__a\b", RegexOptions.IgnoreCase)) continue;
                Match href = Regex.Match(tag.Value, @"\bhref\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase);
                string value = WebUtility.HtmlDecode(href.Groups[1].Value);
                if (value.StartsWith("//", StringComparison.Ordinal)) value = "https:" + value;
                try
                {
                    Uri url = WebsiteFetch.Address(value);
                    if ((url.IdnHost == "duckduckgo.com" || url.IdnHost == "html.duckduckgo.com") && url.AbsolutePath == "/l/")
                    {
                        string target = Regex.Match(url.Query, @"[?&]uddg=([^&]+)").Groups[1].Value;
                        url = WebsiteFetch.Address(Uri.UnescapeDataString(target));
                    }
                    if (url.IdnHost == "duckduckgo.com" || url.IdnHost.EndsWith(".duckduckgo.com", StringComparison.OrdinalIgnoreCase)
                        || found.Exists(other => other.AbsoluteUri == url.AbsoluteUri)) continue;
                    found.Add(url);
                    if (found.Count == 3) break;
                }
                catch (WebsiteProblem) { }
                catch (UriFormatException) { }
            }
            return found;
        }

        private static void ReadHeadlines(string text, List<Source> sources)
        {
            try
            {
                XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = WebsiteFetch.BytesMost };
                using (XmlReader reader = XmlReader.Create(new StringReader(text ?? ""), settings))
                {
                    while (sources.Count < 8 && reader.ReadToFollowing("item"))
                    {
                        string title = null, link = null;
                        using (XmlReader item = reader.ReadSubtree())
                        {
                            while (item.Read())
                            {
                                if (item.NodeType != XmlNodeType.Element || item.Depth != 1) continue;
                                if (item.LocalName == "title") title = item.ReadString();
                                else if (item.LocalName == "link") link = item.ReadString();
                            }
                        }
                        if (string.IsNullOrWhiteSpace(title)) continue;
                        Uri address;
                        try { address = WebsiteFetch.Address(link); }
                        catch (WebsiteProblem) { continue; }
                        sources.Add(new Source { Url = address.AbsoluteUri, Text = WebsiteText.Clean(title, 250) });
                    }
                }
            }
            catch (XmlException) { sources.Clear(); }
        }
    }
}
