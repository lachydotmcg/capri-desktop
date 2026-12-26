using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;

namespace CapriDesktop
{
    // Her lines for screen readers on Mac and Linux: once each, plain, and through the route that platform has. On Linux a
    // pretend Orca on a private bus of its own takes them, so no Orca on the PC running this ever hears the test.
    internal static class ReaderChecks
    {
        internal static void Run(Pet pet, List<string> checks)
        {
            List<string> heard = new List<string>(), sent = new List<string>();
            Action<string, string> heardWas = Reader.Heard, sentWas = Reader.Sent;
            Func<long> clockWas = Reader.Clock;
            string busWas = Reader.OrcaBus;
            long fake = 1000000;
            Func<List<string>, string> all = list => { lock (list) return string.Join(" | ", list); };
            Action fresh = () => { lock (heard) heard.Clear(); lock (sent) sent.Clear(); fake += Reader.Echo; };
            Reader.Clock = () => fake;
            Reader.Heard = (where, line) => { lock (heard) heard.Add(where + ": " + line); };
            Reader.Sent = (route, line) => { lock (sent) sent.Add(route + ": " + line); };
            Reader.Forget();
            Talk talk = pet.Talk;
            try
            {
                if (!Reader.Say(talk.Bubble, "  Hello\n   there. ") || Reader.Say(talk.Bubble, "Hello there.") || all(heard) != "Capri says: Hello there.") throw new Exception("A line went to screen readers wrong or twice: " + all(heard));
                fake += Reader.Echo;
                if (!Reader.Say(talk.Bubble, "Hello there.")) throw new Exception("The same line said again later was held back.");
                if (Reader.Say(talk.Bubble, " \r\n ")) throw new Exception("A blank line went to screen readers.");
                if (all(sent) != "") throw new Exception("A screen reader line left during the smoke test outside the reader check: " + all(sent));
                checks.Add("PASS a line goes to screen readers once, as plain text, and a repeat inside " + Reader.Echo + " ms or a blank line is held back, as on Windows");

                if (pet.Away || pet.Listening) throw new Exception("She was away or listening when her bubble lines were checked.");
                talk.Dismiss();
                fresh();
                talk.Answer("(reader check)", "Hello there, choom.");
                talk.Update(pet.Now + 0.3);
                if (all(heard) != "") throw new Exception("Her line went to screen readers before it was typed out: " + all(heard));
                for (int i = 0; i < 5; i++) talk.Update(pet.Now + 1.5 + i * 0.05);
                if (all(heard) != "Capri says: Hello there, choom.") throw new Exception("Her typed-out line went to screen readers wrong, or again on redraws: " + all(heard));
                fake += Reader.Echo;
                talk.Answer("(reader check)", "Hello there, choom.", 1.2);
                for (int i = 0; i < 4; i++) talk.Update(pet.Now + 1.5 + i * 0.05);
                if (all(heard) != "Capri says: Hello there, choom.") throw new Exception("Her voice turning up for the line already in her bubble read it again: " + all(heard));
                talk.Dismiss();
                fresh();
                talk.Answer("(reader check)", "Hello there, choom.");
                talk.Update(pet.Now + 1.5);
                talk.Update(pet.Now + 1.6);
                if (all(heard) != "Capri says: Hello there, choom.") throw new Exception("The same line in a new bubble didn't go to screen readers once: " + all(heard));
                checks.Add("PASS her bubble line goes to screen readers once it's all typed out, never partway, again on redraws or when her voice for it turns up, and the same line in a later bubble goes again");
                talk.Dismiss();

                if (OperatingSystem.IsMacOS()) Mac(talk, checks, heard, sent, all, fresh);
                else if (OperatingSystem.IsLinux()) Linux(talk, checks, sent, all, fresh);
            }
            finally
            {
                Reader.Checking = false;
                Reader.Heard = heardWas;
                Reader.Sent = sentWas;
                Reader.Clock = clockWas;
                Reader.OrcaBus = busWas;
                Reader.Forget();
                talk.Dismiss();
            }
        }

        private static void Mac(Talk talk, List<string> checks, List<string> heard, List<string> sent, Func<List<string>, string> all, Action fresh)
        {
            fresh();
            Reader.Checking = true;
            Reader.Say(talk.Bubble, "Capri's reader check, on a Mac.");
            Reader.Say(talk.Bubble, "Capri's reader check, on a Mac.");
            Reader.Checking = false;
            if (all(sent) != "VoiceOver: Capri's reader check, on a Mac.") throw new Exception("Her line didn't go to VoiceOver as one announcement request with its words: " + all(sent) + " (heard " + all(heard) + ")");
            checks.Add("PASS on a Mac her line goes once as an AppKit announcement request, and the request carries her words");
        }

        private static void Linux(Talk talk, List<string> checks, List<string> sent, Func<List<string>, string> all, Action fresh)
        {
            string daemon = null;
            foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':'))
                if (folder.Length > 0 && File.Exists(Path.Combine(folder, "dbus-daemon"))) { daemon = Path.Combine(folder, "dbus-daemon"); break; }
            if (daemon == null) { checks.Add("INFO no dbus-daemon here, so her lines to Orca weren't sent to a pretend one"); return; }
            Process bus = null;
            DBusConnection orca = null;
            try
            {
                ProcessStartInfo start = new ProcessStartInfo(daemon) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                foreach (string arg in new[] { "--session", "--nofork", "--print-address=1" }) start.ArgumentList.Add(arg);
                bus = Process.Start(start);
                Task<string> reading = bus.StandardOutput.ReadLineAsync();
                if (!reading.Wait(TimeSpan.FromSeconds(5)) || string.IsNullOrEmpty(reading.Result)) throw new Exception("A private D-Bus for the Orca check didn't start.");
                string address = reading.Result.Trim();
                PretendOrca pretend = new PretendOrca();
                orca = new DBusConnection(address);
                DBusConnection connecting = orca;
                Task.Run(() => connecting.ConnectAsync().AsTask()).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                orca.AddMethodHandler(pretend.On("/org/gnome/Orca/Service"));
                orca.AddMethodHandler(pretend.On("/org/gnome/Orca1/Service"));
                Own(orca, "org.gnome.Orca.Service");

                Reader.OrcaBus = address;
                fresh();
                Reader.Checking = true;
                Reader.Say(talk.Bubble, "Capri's reader check, with an Orca 49.");
                Reader.Say(talk.Bubble, "Capri's reader check, with an Orca 49.");
                Reader.Say(talk.Bubble, "And a second line.");
                Wait(() => pretend.Count >= 2 && all(sent).Split(" | ").Length >= 2);
                Thread.Sleep(200);
                if (pretend.All() != "/org/gnome/Orca/Service: Capri's reader check, with an Orca 49. | /org/gnome/Orca/Service: And a second line." || all(sent) != "org.gnome.Orca.Service: Capri's reader check, with an Orca 49. | org.gnome.Orca.Service: And a second line.")
                    throw new Exception("Orca 49's service didn't get each line once, in order: " + pretend.All() + " / " + all(sent));

                Own(orca, "org.gnome.Orca1.Service");
                pretend.Clear();
                fresh();
                Reader.Say(talk.Bubble, "Capri's reader check, with an Orca 51.");
                Wait(() => pretend.Count >= 1);
                Thread.Sleep(200);
                if (pretend.All() != "/org/gnome/Orca1/Service: Capri's reader check, with an Orca 51." || all(sent) != "org.gnome.Orca1.Service: Capri's reader check, with an Orca 51.")
                    throw new Exception("Orca 51's service didn't get the line once: " + pretend.All() + " / " + all(sent));
                Reader.Checking = false;
                checks.Add("PASS on Linux her line goes once to Orca's PresentMessage on the session bus, under Orca 51's service name or 49 and 50's, in order, and never starts Orca");
            }
            finally
            {
                Reader.Checking = false;
                orca?.Dispose();
                try { if (bus != null && !bus.HasExited) bus.Kill(); }
                catch (Exception) { }
                bus?.Dispose();
            }
        }

        private static void Wait(Func<bool> done)
        {
            Stopwatch clock = Stopwatch.StartNew();
            while (!done() && clock.ElapsedMilliseconds < 4000) Thread.Sleep(20);
        }

        private static void Own(DBusConnection talk, string name)
        {
            MessageBuffer message;
            using (MessageWriter writer = talk.GetMessageWriter())
            {
                writer.WriteMethodCallHeader(destination: "org.freedesktop.DBus", path: "/org/freedesktop/DBus", @interface: "org.freedesktop.DBus", member: "RequestName", signature: "su");
                writer.WriteString(name);
                writer.WriteUInt32(4);
                message = writer.CreateMessage();
            }
            uint got = Task.Run(() => talk.CallMethodAsync(message, (reply, _) => reply.GetBodyReader().ReadUInt32())).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
            if (got != 1) throw new Exception("The pretend Orca couldn't take " + name + ": " + got + ".");
        }

        private sealed class PretendOrca
        {
            private readonly List<string> got = new List<string>();

            internal int Count { get { lock (got) return got.Count; } }
            internal string All() { lock (got) return string.Join(" | ", got); }
            internal void Clear() { lock (got) got.Clear(); }

            internal IPathMethodHandler On(string path) { return new Handler(this, path); }

            private sealed class Handler : IPathMethodHandler
            {
                private readonly PretendOrca orca;
                public string Path { get; }
                public bool HandlesChildPaths { get { return false; } }

                internal Handler(PretendOrca orca, string path) { this.orca = orca; Path = path; }

                public ValueTask HandleMethodAsync(MethodContext context)
                {
                    Message request = context.Request;
                    string face = Path.Substring(1).Replace('/', '.');
                    if (request.InterfaceAsString == face && request.MemberAsString == "PresentMessage" && request.SignatureAsString == "s")
                    {
                        string line = request.GetBodyReader().ReadString();
                        lock (orca.got) orca.got.Add(Path + ": " + line);
                        if (!context.NoReplyExpected)
                        {
                            using MessageWriter writer = context.CreateReplyWriter("b");
                            writer.WriteBool(true);
                            context.Reply(writer.CreateMessage());
                        }
                    }
                    else if (!context.NoReplyExpected) context.ReplyError("org.freedesktop.DBus.Error.UnknownMethod", "Unknown method");
                    return ValueTask.CompletedTask;
                }
            }
        }
    }
}
