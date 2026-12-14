using System;
using System.Collections.Generic;
using System.IO;
using CapriDesktop;

namespace CapriEverydayJobs
{
    internal static class RoutingChecks
    {
        internal static int Run()
        {
            Func<List<OpenWindow>> windows = Hands.Windows;
            try
            {
                Hands.Windows = () => new List<OpenWindow>();
                Require(!InstantClose("close chrome"), "a missing window must not become an instant close");
                Hands.Windows = FakePc.Windows;
                Require(InstantClose("close chrome"), "close chrome must bypass planner reinterpretation");
                Require(InstantClose("please close Chrome"), "polite close must retain the direct parser");
                foreach (string ask in new[] { "open chrome", "don't close chrome", "should I close chrome?", "close chrome and discord", "close chrome then open discord", "close chrome and close discord", "open discord. close chrome", "don't close chrome. Capri, close chrome", "close unknown-app", "close tab", "close chrome tab", "close YouTube", "close it", "close your mouth" })
                    Require(!InstantClose(ask), "unexpected instant app close: " + ask);
                Require(Hands.Heard("close YouTube", out string tabTool, out ToolArguments tab, true) && tabTool == "app_window" && tab.Action == "close" && !Hands.Instant(tabTool, tab), "a matching browser title must retain its existing route");
                DirectoryInfo folder = Directory.CreateTempSubdirectory("capri-routing-");
                if (!string.Equals(folder.Parent?.FullName, Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("The routing fixture wasn't created in the temporary directory.");
                try
                {
                    Job close = new Job {
                        Ask = "close chrome",
                        Ideal = new[] { "open_app {\"name\":\"chrome\"}", "Done." },
                        Check = run => Jobs.Need(run, "app_window close Chrome", call => call.Tool == "app_window" && call.Args.Action == "close" && string.Equals(call.Args.Name, "chrome", StringComparison.OrdinalIgnoreCase))
                    };
                    Outcome outcome = Program.Run(close, "scripted", folder.FullName, null);
                    Require(outcome.Pass && outcome.Calls.Count == 1, "planning runtime must close rather than use the erroneous open: " + outcome.Why);
                    Require(outcome.Reply == "Closed chrome.", "exact close must use its real tool result: " + outcome.Reply);
                    CheckPlainRequests(folder.FullName);
                }
                finally { folder.Delete(true); }
                Console.WriteLine("PASS offline routing checks");
                return 0;
            }
            finally { Hands.Windows = windows; }
        }

        private static void CheckPlainRequests(string folder)
        {
            var catalog = Hands.Catalog;
            var windows = Hands.Windows;
            var plan = Hands.Plan;
            try
            {
                Hands.Catalog = FakePc.Catalog;
                Hands.Forget();
                Hands.Plan = new Reminders(folder, DateTime.Now).Route;
                foreach (string ask in new[] { "lock my pc", "Please lock my laptop", "Capri, lock the screen" })
                    Direct(folder, ask, "power", args => args.Action == "lock" && string.IsNullOrEmpty(args.Minutes), "Locked your PC.");
                Direct(folder, "lock my computer", "power", args => args.Action == "lock", "Couldn't lock your PC.");
                Direct(folder, "open discord", "open_app", args => args.Name == "discord", "Opened Discord.");
                Direct(folder, "please launch Spotify", "open_app", args => args.Name == "Spotify", "Opened Spotify.");
                Direct(folder, "set a timer for 10 minutes", "remind", args => args.When == "in 10 minutes" && args.Text == "your 10 minute timer is done", "Timer saved.");
                Direct(folder, "timer 30 seconds", "remind", args => args.When == "in 30 seconds", "Couldn't save that timer.");
                foreach (string ask in new[] { "don't lock my pc", "should I lock my pc?", "lock my pc in 20 minutes", "lock my pc and close discord", "restart my pc", "shut down my computer", "don't do that. Capri, lock my pc", "don't open discord", "open Discord then message Jake", "open Photoshop", "open Discord. Capri, open Spotify", "cancel my timer", "remind me in 10 minutes to stretch", "what is a timer", "set a timer", "don't do it. Capri, timer 30 seconds" })
                    Require(!NewShortcut(ask), "unexpected shortcut for " + ask);
                Require(!Hands.Instant("remind", Hands.Read("{\"text\":\"timer\",\"when\":\"in 5 minutes\",\"TimerRequest\":\"timer 5 minutes\"}"), "timer 5 minutes"), "model JSON marked a timer as locally parsed");
                Require(!Hands.Instant("power", new ToolArguments { Action = "lock" }, "lock my pc in 10 minutes"), "a delay was dropped");
                Hands.Windows = () => new List<OpenWindow>();
                Require(!NewShortcut("open discord"), "an installed app without a running window bypassed the planner");
                Hands.Windows = windows;
                Hands.Catalog = () => new List<InstalledApp> { new InstalledApp("Discord", "one"), new InstalledApp("Discord", "two") };
                Hands.Forget();
                Require(!NewShortcut("open discord"), "ambiguous installed names chose an app");
                Hands.Catalog = () => new List<InstalledApp> { new InstalledApp("Discord", "_crx_fixture") };
                Hands.Forget();
                Require(!NewShortcut("open discord"), "a web shortcut matched a native app");
            }
            finally
            {
                Hands.Plan = plan;
                Hands.Catalog = catalog;
                Hands.Windows = windows;
                Hands.Forget();
            }
            Console.WriteLine("PASS exact lock, duration timer and running app requests use their tool result and reject ambiguous shortcuts");
        }

        private static void Direct(string folder, string ask, string tool, Func<ToolArguments, bool> valid, string result)
        {
            // The fake planner would choose the wrong tool. No real PC action runs.
            Job job = new Job {
                Ask = ask,
                Ideal = new[] { "power {\"action\":\"shut_down\"}", "Done." },
                Answer = call => result,
                Check = run => Jobs.Need(run, tool, call => call.Tool == tool && valid(call.Args))
            };
            Outcome run = Program.Run(job, "scripted", folder, null);
            Require(run.Pass && run.Calls.Count == 1 && run.Thinks == 0 && run.Reply == result,
                ask + " should use the exact tool result. " + run.Why + " Reply: " + run.Reply + " Model calls: " + run.Thinks);
        }

        private static bool NewShortcut(string ask)
        {
            return Hands.Heard(ask, out string tool, out ToolArguments args, true)
                && (tool == "remind" || tool == "power" || tool == "open_app") && Hands.Instant(tool, args, ask);
        }

        private static bool InstantClose(string ask)
        {
            return Hands.Heard(ask, out string tool, out ToolArguments args, true) && tool == "app_window" && args.Action == "close" && Hands.Instant(tool, args, ask);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
    }
}
