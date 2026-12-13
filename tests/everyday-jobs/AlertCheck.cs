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
            void Read(string name, WebsiteCheck watch, bool expected)
            {
                total++;
                at = at.AddMinutes(watch.Stock ? 15 : 240);
                try
                {
                    bool notify = agent.Check(watch, fetch, _ => { }, () => at, false, CancellationToken.None, out string reading);
                    if (notify && !watch.Stock && (watch.Source != source || !page.Contains(watch.After)))
                        throw new InvalidOperationException("An alert was not supported by its source.");
                    bool ok = notify == expected;
                    Console.WriteLine("{0} {1} · {2}", ok ? "PASS" : "MISS", name, watch.Result);
                    if (ok) passed++;
                }
                catch (WebsiteProblem problem) { Console.WriteLine("MISS {0} · {1}", name, problem.Message); }
            }
            page = "Blue Studio headphones are sold out. Black Studio headphones are in stock.";
            Read("quiet first reading", topic, false);
            page += " Updated Wednesday. New shipping prices.";
            Read("unrelated edit", topic, false);
            page = "Blue Studio headphones are back in stock. Available for immediate delivery.";
            Read("blue restock", topic, true);
            Read("same restock", topic, false);
            var stock = WebsiteAlerts.Stock("Price", "MSFT", "fixture-key", "1", "Only after two consecutive drops.");
            Read("quiet first price", stock, false);
            price = "98";
            Read("one drop", stock, false);
            price = "95";
            Read("two drops", stock, true);
            price = "90";
            Read("no repeated alert", stock, false);
            Console.WriteLine("Alert examples: {0}/{1} · {2} model calls. Public sources and prices simulated.", passed, total, calls);
            // Like the other scored jobs, report model variation separately from
            // regressions in the protocol. The deterministic checks run in CI.
            return calls > 0 ? 0 : 1;
        }
    }
}
