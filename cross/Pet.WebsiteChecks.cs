using System;
using System.IO;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        internal WebsiteChecks WebsiteMonitor { get; private set; }
        private string websiteNotice;

        private void StartWebsiteChecks()
        {
            if (Program.Smoke != null || WebsiteMonitor != null || !OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS()) return;
            WebsiteMonitor = new WebsiteChecks(Path.Combine(folder, "website-checks", "checks.dat"), Brain);
            Hands.AlertDraft = OpenAlertDraft;
            WebsiteMonitor.Changed += WebsiteChecksChanged;
            WebsiteMonitor.Found += WebsiteChecksFound;
        }

        private string OpenAlertDraft(string task, string ticker)
        {
            if (!Dispatcher.UIThread.CheckAccess()) return Dispatcher.UIThread.Invoke(() => OpenAlertDraft(task, ticker));
            if (WebsiteMonitor == null) return "Couldn't open Website checks.";
            OpenMainframe();
            return mainframe.BeginAlert(task, ticker);
        }

        private void StopWebsiteChecks()
        {
            WebsiteChecks checks = WebsiteMonitor;
            WebsiteMonitor = null;
            if (checks == null) return;
            checks.Changed -= WebsiteChecksChanged;
            checks.Found -= WebsiteChecksFound;
            checks.Dispose();
        }

        private void WebsiteChecksChanged()
        {
            Dispatcher.UIThread.Post(() => Program.Guard(() =>
            {
                if (WebsiteMonitor == null) return;
                NotifySettings();
                lock (remoteGate)
                {
                    if (WebsiteRemoteAllowed()) remoteLink?.JobBroadcast("{\"type\":\"website.updated\"}");
                }
            }));
        }

        private void WebsiteChecksFound(WebsiteCheck check)
        {
            Dispatcher.UIThread.Post(() => Program.Guard(() =>
            {
                if (WebsiteMonitor == null || WebsiteMonitor.Disabled != null || quitting || !WebsiteMonitor.CurrentAlert(check)) return;
                websiteNotice = check.Id;
                lock (remoteGate)
                {
                    if (WebsiteRemoteAllowed() && NetGate.On(RemotePush.Feature))
                        remoteLink?.Notify("website-change", check.UsesBrain ? "Capri found a match" : "Website changed", "Open Website checks to see what changed.", check.Id, null, null);
                }
            }));
        }

        private void ShowWebsiteNotice()
        {
            if (websiteNotice == null || WebsiteMonitor == null || WebsiteMonitor.Disabled != null || !CanPop || Hushed || away) return;
            WebsiteCheck current = WebsiteMonitor.List().Find(row => row.Id == websiteNotice);
            websiteNotice = null;
            if (current == null || current.Paused) return;
            Blurt("(website checks)", current.Stock ? current.Result + ". Open Website checks for the two quotes."
                : current.UsesBrain ? "I found a match. Open Website checks to see the evidence."
                : "A website changed. Open Website checks in the Mainframe to see what's different.");
        }

        private bool WebsiteRemoteAllowed()
        {
            return Saved.RemoteOn && !NetGate.Offline && NetGate.On("remote");
        }

        private void WebsiteRemoteCommand(RemoteLink link, int generation, int session, string device, RemoteJson.Map message)
        {
            WebsiteChecks checks = WebsiteMonitor;
            if (checks == null || !WebsiteRemoteCurrent(link, generation, session, device)) return;
            WebsiteRemote.Respond(checks, message, reply =>
            {
                lock (remoteGate)
                {
                    if (WebsiteMonitor == checks && WebsiteRemoteCurrent(link, generation, session, device))
                        link.JobSend(device, reply, false);
                }
            });
        }

        private bool WebsiteRemoteCurrent(RemoteLink link, int generation, int session, string device)
        {
            lock (remoteGate)
                return WebsiteRemoteAllowed() && RemoteLinkCurrent(link, generation) && RemoteSession(device) == session && link.HasSession(device);
        }
    }
}
