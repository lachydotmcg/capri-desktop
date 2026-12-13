using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using CapriDesktop;

namespace CapriEverydayJobs
{
    // The public runner's actual model. Web responses and prices are fixed so
    // the ground truth is identical across models and no accounts are needed.
    internal static class AlertCheck
    {
        // Manual diagnostic only. Never emit fetched text, URLs or model output
        // in the public log. This isn't a deterministic release check.
        internal static int Live()
        {
            var brain = new Brain { Model = "capri" };
            brain.SetServer("http://127.0.0.1:8080", null);
            var watch = WebsiteAlerts.Topic("", "Keep an eye on space exploration news and tell me about NASA missions.", 4);
            int calls = 0;
            bool web = false, news = false;
            var agent = new WebsiteAlerts(() => true, (system, user, token) =>
            {
                calls++;
                var reply = brain.AssessAlert(system, user, token);
                if (calls == 2)
                {
                    var verdict = System.Text.RegularExpressions.Regex.Match(reply, @"^(MATCH|SAME|WAIT|UNKNOWN)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    Console.WriteLine("Live watch: decision = {0}, contains a reference = {1}",
                        verdict.Success ? verdict.Value.ToUpperInvariant() : "unrecognized",
                        System.Text.RegularExpressions.Regex.IsMatch(reply, @"\b[Rr]\d+\b"));
                }
                return reply;
            }, null);
            using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            try
            {
                bool sent = agent.Check(watch, new WebsiteFetch(), uri =>
                {
                    NetGate.Demand(uri);
                    if (uri.Host == "html.duckduckgo.com") web = true;
                    if (uri.Host == "news.google.com") news = true;
                }, () => DateTime.UtcNow, false, deadline.Token, out _);
                bool sourced = !string.IsNullOrEmpty(watch.Evidence) && watch.Baseline.Contains(watch.Evidence)
                    && Uri.TryCreate(watch.EvidenceSource, UriKind.Absolute, out var resolved) && resolved.Scheme == "https";
                Console.WriteLine("Live watch: exact source excerpt = {0}, model calls = {1}, first reading quiet = {2}", sourced, calls, !sent);
                return web && calls == 2 && sourced && !sent ? 0 : 1;
            }
            catch (Exception error)
            {
                Console.WriteLine("Live watch: no verified reading ({0}, {1} model calls)", error.GetType().Name, calls);
                return 1;
            }
            finally { Console.WriteLine("Live watch: public search attempted = {0}, news fallback attempted = {1}", web, news); }
        }

        internal static int Run()
        {
            var brain = new Brain { Model = "capri" };
            brain.SetServer("http://127.0.0.1:8080", null);
            string page = "", price = "100";
            int calls = 0;
            var at = new DateTime(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc);
            var agent = new WebsiteAlerts(() => true, (system, user, token) =>
            {
                string reply = brain.AssessAlert(system, user, token);
                Console.WriteLine("Brain {0}: {1}", ++calls, WebsiteText.Clean(reply, 180));
                return reply;
            }, (uri, key, token) => "{\"t\":" + new DateTimeOffset(at).ToUnixTimeSeconds() + ",\"c\":" + price + "}");
            const string source = "https://fixture.example/blue";
            var fetch = new WebsiteFetch(_ => Task.FromResult(new[] { IPAddress.Parse("1.1.1.1") }), (uri, ip, timeout, token) =>
            {
                if (uri.Host == "html.duckduckgo.com")
                    return new WebsiteResponse { Status = 200, Html = true, Text = "<a class='result__a' href='" + source + "'>Fixture store</a>" };
                if (uri.AbsoluteUri != source) throw new InvalidOperationException("Unexpected destination");
                return new WebsiteResponse { Status = 200, Text = page };
            }, _ => false);
            var topic = WebsiteAlerts.Topic("Restock", "Only let me know when the blue Studio headphones are back in stock.", 4);
            int passed = 0, total = 0;
            void Read(string name, WebsiteCheck watch, bool expected, string evidence = null, string before = null)
            {
                total++;
                at = at.AddMinutes(watch.Stock ? 15 : 240);
                try
                {
                    bool notify = agent.Check(watch, fetch, _ => { }, () => at, false, CancellationToken.None, out string reading);
                    if (notify && !watch.Stock && (watch.Source != source || !page.Contains(watch.After)))
                        throw new InvalidOperationException("An alert was not supported by its source.");
                    bool ok = notify == expected;
                    if (evidence != null)
                    {
                        bool relevant = watch.Evidence?.Contains(evidence, StringComparison.OrdinalIgnoreCase) == true
                            && watch.Matched == (before != null)
                            && (before == null || watch.Before?.Contains(before, StringComparison.OrdinalIgnoreCase) == true);
                        if (!relevant) Console.WriteLine("Unexpected evidence: {0} -> {1} (matched = {2})", watch.Before, watch.Evidence, watch.Matched);
                        ok &= relevant;
                    }
                    Console.WriteLine("{0} {1} · {2}", ok ? "PASS" : "MISS", name, watch.Result);
                    if (ok) passed++;
                }
                catch (WebsiteProblem problem) { Console.WriteLine("MISS {0} · {1}", name, problem.Message); }
            }
            page = "Blue Studio headphones are sold out. Black Studio headphones are in stock.";
            const string empty = "Blue Studio headphones are sold out", restocked = "Blue Studio headphones are back in stock";
            Read("quiet first reading", topic, false, empty);
            page += " Updated Wednesday. New shipping prices.";
            Read("unrelated edit", topic, false, empty);
            page = "Blue Studio headphones are back in stock. Available for immediate delivery.";
            Read("blue restock", topic, true, restocked, empty);
            Read("same restock", topic, false, restocked, empty);
            var stock = WebsiteAlerts.Stock("Price", "MSFT", "fixture-key", "1", "Only after two consecutive drops.");
            Read("quiet first price", stock, false);
            price = "98";
            Read("one drop", stock, false);
            price = "95";
            Read("two drops", stock, true);
            price = "90";
            Read("no repeated alert", stock, false);
            var gigs = WebsiteAlerts.Topic("", "Keep an eye on live music in Sydney. Tell me when a new concert is confirmed there.", 24);
            page = "No Sydney concert dates are confirmed yet. Melbourne dates are on sale.";
            const string pending = "No Sydney concert dates", announced = "concert is confirmed in Sydney";
            Read("quiet first topic", gigs, false, pending);
            page += " New concert announced in Perth.";
            Read("different city", gigs, false, pending);
            page = "A new concert is confirmed in Sydney on January 20 at the City Theatre. Tickets go on sale tomorrow.";
            Read("new concert in requested city", gigs, true, announced, pending);
            Read("same announcement", gigs, false, announced, pending);
            Console.WriteLine("Alert examples: {0}/{1} · {2} model calls. Public sources and prices simulated.", passed, total, calls);
            // Like the other scored jobs, report model variation separately from
            // regressions in the protocol. The deterministic checks run in CI.
            return calls > 0 ? 0 : 1;
        }
    }
}
