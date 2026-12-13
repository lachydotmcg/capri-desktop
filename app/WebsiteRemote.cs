using System;
using System.Collections.Generic;
#if !CROSS
using System.IO;
using System.Windows.Forms;
#endif

namespace CapriDesktop
{
    internal static class WebsiteRemote
    {
        internal static bool Command(string type)
        {
            return type == "website.list" || type == "website.save" || type == "website.preview" || type == "website.run" || type == "website.pause" || type == "website.remove";
        }

        internal static string State(WebsiteChecks service, string id)
        {
            List<RemoteJson.Writer> rows = new List<RemoteJson.Writer>();
            foreach (WebsiteCheck check in service.List())
                rows.Add(new RemoteJson.Writer().Text("id", check.Id).Text("name", check.SharedName).Text("url", check.Stock ? "Finnhub · " + check.Symbol : check.Topic ? "Topic watch" : check.Url).Text("focus", check.Focus).Number("hours", check.Hours)
                    .Flag("agent", check.UsesBrain).Flag("stock", check.Stock).Text("source", check.Source)
                    .Flag("paused", check.Paused).Number("next", When(check.Next)).Number("checked", When(check.Checked)).Number("changed", When(check.Changed))
                    .Text("result", check.Result).Text("before", check.Before).Text("after", check.After));
            return new RemoteJson.Writer().Text("type", "website.state").Text("re", id).Text("disabled", service.Disabled).Text("busy", service.Busy).Objects("list", rows).ToString();
        }

        private static long When(long at)
        {
            long epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;
            return at <= epoch ? 0 : (at - epoch) / TimeSpan.TicksPerMillisecond;
        }

        internal static string Result(string id, WebsiteReply reply, string check = null)
        {
            return new RemoteJson.Writer().Text("type", "website.result").Text("re", id).Flag("ok", reply.Error == null).Text("error", reply.Error).Text("preview", reply.Preview).Text("check", check).ToString();
        }

        internal static void Respond(WebsiteChecks service, RemoteJson.Map message, Action<string> send)
        {
            string request = message.Text("id"), check = message.Text("check"), type = message.Text("type");
            if (!Command(type) || !RemoteMessages.IdOk(request)) return;
            try
            {
                if (type == "website.list") { send(State(service, request)); return; }
                if (check != null && !RemoteMessages.IdOk(check)) throw new WebsiteProblem("That website check is no longer available.");
                if (type == "website.preview")
                {
                    service.Preview(message.Text("url"), message.Text("focus"), reply => send(Result(request, reply)));
                    return;
                }
                if (type == "website.save")
                {
                    double hours;
                    if (!message.Number("hours", out hours) || hours != Math.Floor(hours) || hours < 1 || hours > 168) throw new WebsiteProblem("Choose one of the available intervals.");
                    WebsiteCheck saved = service.Save(check, message.Text("name"), message.Text("url"), message.Text("focus"), (int)hours, remote: true);
                    send(Result(request, new WebsiteReply(null), saved.Id));
                    return;
                }
                if (type == "website.run")
                {
                    service.Run(check, reply => send(Result(request, reply, check)), true);
                    return;
                }
                if (type == "website.pause")
                {
                    if (!message.Is("paused", true) && !message.Is("paused", false)) throw new WebsiteProblem("Choose whether to pause or resume this check.");
                    service.Pause(check, message.Is("paused", true), true);
                }
                else service.Remove(check, true);
                send(Result(request, new WebsiteReply(null), check));
            }
            catch (WebsiteProblem error) { send(Result(request, new WebsiteReply(error.Message))); }
        }
    }

#if !CROSS
    internal sealed partial class Companion
    {
        private WebsiteChecks websiteChecks;
        private WebsiteChecksWindow websiteChecksWindow;
        private DateTime websiteBalloonUntil;
        private string websiteBalloonCheck;

        private void StartWebsiteChecks()
        {
            if (testing || websiteChecks != null) return;
            websiteChecks = new WebsiteChecks(Path.Combine(Path.GetDirectoryName(settingsPath), "website-checks.dat"), brain);
            Hands.AlertDraft = OpenAlertDraft;
            websiteChecks.Changed += WebsiteChecksChanged;
            websiteChecks.Found += WebsiteChecksFound;
        }

        private void StopWebsiteChecks()
        {
            WebsiteChecks checks = websiteChecks;
            websiteChecks = null;
            if (checks == null) return;
            checks.Changed -= WebsiteChecksChanged;
            checks.Found -= WebsiteChecksFound;
            checks.Dispose();
        }

        private string OpenAlertDraft(string task, string ticker)
        {
            if (InvokeRequired) return (string)Invoke(new Func<string, string, string>(OpenAlertDraft), task, ticker);
            OpenWebsiteChecks();
            if (websiteChecksWindow == null) return "Couldn't open Website checks.";
            return websiteChecksWindow.BeginAlert(task, ticker);
        }

        internal void OpenWebsiteChecks()
        {
            StartWebsiteChecks();
            if (websiteChecks == null) return;
            if (websiteChecksWindow == null || websiteChecksWindow.IsDisposed)
            {
                websiteChecksWindow = new WebsiteChecksWindow(websiteChecks);
                if (Icon != null) websiteChecksWindow.Icon = Icon;
                websiteChecksWindow.Show(this);
            }
            if (websiteChecksWindow.WindowState == FormWindowState.Minimized) websiteChecksWindow.WindowState = FormWindowState.Normal;
            websiteChecksWindow.Activate();
        }

        private void WebsiteChecksChanged()
        {
            RemoteLink link = remoteLink;
            if (link != null && !NetGate.Offline && NetGate.On("remote")) link.JobBroadcast("{\"type\":\"website.updated\"}");
        }

        private void WebsiteChecksFound(WebsiteCheck check)
        {
            Post(delegate
            {
                if (websiteChecks == null || websiteChecks.Disabled != null || !websiteChecks.CurrentAlert(check)) return;
                if (!Hushed)
                {
                    balloonPage = null;
                    balloonUpdate = false;
                    balloonMainframe = false;
                    websiteBalloonUntil = DateTime.UtcNow.AddSeconds(20);
                    websiteBalloonCheck = check.Id;
                    tray.ShowBalloonTip(8000, check.Notice, check.Stock ? check.Result + ". Open Website checks for the two quotes."
                        : check.UsesBrain ? "Open Website checks to review the evidence." : "Open Website checks to see what changed.", ToolTipIcon.Info);
                }
                RemoteLink link = remoteLink;
                if (link != null && NetGate.On("remote") && NetGate.On("push"))
                    link.Notify("website-change", check.UsesBrain ? "Capri found a match" : "Website changed", "Open Website checks to see what changed.", check.Id, null, null);
            });
        }

        private bool WebsiteChecksBalloon()
        {
            if (websiteBalloonUntil < DateTime.UtcNow) return false;
            websiteBalloonUntil = DateTime.MinValue;
            OpenWebsiteChecks();
            if (websiteChecksWindow != null && !websiteChecksWindow.IsDisposed) websiteChecksWindow.SelectCheck(websiteBalloonCheck);
            return true;
        }

        private void WebsiteChecksHeard(string device, RemoteJson.Map message)
        {
            if (!WebsiteRemote.Command(message.Text("type"))) return;
            RemoteLink link = remoteLink;
            Post(delegate
            {
                if (link == null || remoteLink != link || !link.HasSession(device) || websiteChecks == null || NetGate.Offline || !NetGate.On("remote")) return;
                WebsiteRemote.Respond(websiteChecks, message, delegate(string reply)
                {
                    if (remoteLink == link && link.HasSession(device) && !NetGate.Offline && NetGate.On("remote")) link.JobSend(device, reply, false);
                });
            });
        }
    }
#endif
}
