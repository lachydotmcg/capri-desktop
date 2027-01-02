using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        internal PointsSheet PointsWindow { get; private set; }

        internal void OpenPoints(int tab = -1)
        {
            if (!pet.PointsOn) return;
            if (PointsWindow == null)
            {
                PointsSheet sheet = new PointsSheet(pet);
                PointsWindow = sheet;
                sheet.Closed += delegate { PointsWindow = null; };
                ShowSheet(sheet);
            }
            else { PointsWindow.WindowState = WindowState.Normal; PointsWindow.Activate(); }
            if (tab >= 0) PointsWindow.Pick(tab);
        }
    }

    internal sealed class PointsSheet : MainframeWindow
    {
        internal const int Wide = 380, Max = 0, Daily = 1, OneTime = 2, Rewards = 3;
        internal static readonly string[] Tabs = { "MAX", "DAILY", "ONE-TIME", "REWARDS" };
        private static readonly string[] Pays = { "+5 / HOUR", "+5 / 10 REPLIES", "+3 / 5 PATS", "+4 EACH", "+3 EACH", "+6 A JOB" };
        private static readonly int[] Looks = { 0, 1, 2, 3, PointsShop.Frame };
        private static readonly IBrush Gold = MainframeTheme.Brush("#F4D646");
        private readonly Pet pet;
        private readonly NeonButton[] tabs = new NeonButton[Tabs.Length];
        private readonly List<Control>[] parts = { new List<Control>(), new List<Control>(), new List<Control>(), new List<Control>() };
        private readonly double[] tall = { 380, 0, 0, 380 };
        private readonly DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private readonly NeonCaption balance, note;
        private readonly NeonSwitch doubling;
        private readonly int[] missions;
        private readonly int[] miles;
        internal readonly Dictionary<string, Control> Rows = new Dictionary<string, Control>();
        private int confirm = -1;
        private string buyNote;
        private bool syncing, closed;
        internal int Tab { get; private set; } = Max;

        internal PointsSheet(Pet owner) : base("points")
        {
            pet = owner;
            ShowInTaskbar = false;
            Put(Page, new NeonCaption { Text = "POINTS >", Size = 20, Bold = true, Display = true }, 24, 15, 150, 29);
            balance = Text(-1, "Balance", "", 180, 20, 142, 22, MainframeTheme.Cyan, MainframeTheme.Size, true, TextAlignment.Right);
            var close = Put(Page, new NeonButton { Glyph = 2 }, Wide - 50, 20, 26, 22, "Close");
            close.Click += delegate { Close(); };
            note = Text(-1, "Note", "", 28, 52, 328, 16, MainframeTheme.Faint, 34.0 / 3);
            for (int i = 0; i < Tabs.Length; i++)
            {
                int at = i;
                tabs[i] = Put(Page, new NeonButton { Text = Tabs[i], Accent = MainframeTheme.Cyan, TextSize = 12 }, 28 + 84 * i, 76, 76, 24, Tabs[i]);
                tabs[i].Click += delegate { Pick(at); };
            }

            Head(Max, "MAX INTELLIGENCE >", null);
            Text(Max, "Max line", "Her Claude brain, not her free one", 28, 142, 328, 18, MainframeTheme.Rose, 34.0 / 3);
            Text(Max, "Max state", "", 28, 162, 328, 18, MainframeTheme.Cyan, 34.0 / 3);
            for (int i = 0; i < PointsShop.Passes.Length; i++)
            {
                int at = i, y = 192 + 56 * i;
                Text(Max, "Pass name " + i, PointsShop.Passes[i], 28, y, 80, 22, MainframeTheme.Rose, 44.0 / 3, true);
                Text(Max, "Pass replies " + i, "up to " + PointsShop.PassReplies[i] + " replies", 112, y + 2, 150, 18, MainframeTheme.Faint, 34.0 / 3);
                NeonButton pass = Key(Max, "Pass " + i, PointsShop.PassPrices[i] + " PTS", 276, y, 80, 24, delegate { pet.RedeemPointsPass(at); });
                pass.Accent = MainframeTheme.Cyan;
                AutomationProperties.SetName(pass, "Redeem a " + PointsShop.Passes[i].ToLowerInvariant() + " Max pass for " + PointsShop.PassPrices[i] + " points");
                Text(Max, "Pass why " + i, "", 28, y + 26, 328, 18, Gold, 34.0 / 3);
            }
            Text(Max, "Pool", "", 28, 304, 200, 18, MainframeTheme.Cyan, 34.0 / 3, true);
            Text(Max, "Pool note", "shared daily pool", 232, 304, 124, 18, MainframeTheme.Faint, 34.0 / 3, false, TextAlignment.Right);
            Wrapped(Max, "Max note", "Max passes come from a shared daily pool, and her Claude brain stays on until yours ends.", 28, 330, 328, 34);
            Head(Max, "FREE GPT-6 LUNA \u00b7 7-DAY EVENT >", "no API key", 374);
            Text(Max, "Luna state", "", 28, 404, 220, 20, MainframeTheme.Cyan, 34.0 / 3, true);
            NeonButton useLuna = Key(Max, "Use Free Luna", "Use Free Luna", 252, 400, 104, 26, delegate { pet.ConnectLuna(); });
            useLuna.Accent = MainframeTheme.Cyan;
            AutomationProperties.SetName(useLuna, "Use Free GPT-6 Luna");
            Head(Max, "GPT-6 LUNA PASSES >", "same points \u00b7 lasts longer", 442);
            for (int i = 0; i < PointsShop.LunaPasses.Length; i++)
            {
                int passId = PointsShop.LunaFirst + i, at = passId, y = 472 + 56 * i;
                Text(Max, "Pass name " + passId, PointsShop.LunaPasses[i], 28, y, 80, 22, MainframeTheme.Cyan, 44.0 / 3, true);
                Text(Max, "Pass replies " + passId, PointsShop.LunaDetails[i], 112, y + 2, 150, 18, MainframeTheme.Faint, 34.0 / 3);
                NeonButton pass = Key(Max, "Pass " + passId, PointsShop.LunaPrices[i] + " PTS", 276, y, 80, 24, delegate { pet.RedeemPointsPass(at); });
                pass.Accent = MainframeTheme.Cyan;
                AutomationProperties.SetName(pass, "Redeem a " + PointsShop.LunaPasses[i].ToLowerInvariant() + " GPT-6 Luna pass for " + PointsShop.LunaPrices[i] + " points");
                Text(Max, "Pass why " + passId, "", 28, y + 26, 328, 18, Gold, 34.0 / 3);
            }
            tall[Max] = 592;

            Head(Daily, "DAILY >", null);
            Text(Daily, "Today", "", 150, 116, 206, 18, MainframeTheme.Cyan, 34.0 / 3, false, TextAlignment.Right);
            doubling = Put(Page, new NeonSwitch { Text = "Double or Nothing", Switch = 120 }, 28, 144, 328, 24, "Double or Nothing");
            Rows["Double or Nothing"] = doubling; parts[Daily].Add(doubling);
            doubling.IsCheckedChanged += delegate { if (!syncing) { pet.Points.SetDouble(doubling.Checked); Sync(); } };
            Text(Daily, "Double note", "Each payout flips ×2 or ×0. Your balance is never bet.", 28, 172, 328, 16, MainframeTheme.Faint, 34.0 / 3);
            Text(Daily, "Flips", "", 28, 190, 328, 16, MainframeTheme.Faint, 34.0 / 3);
            var shown = new List<int>();
            foreach (int id in Pet.PointsMissions) if (id != PointsShop.Computer || ComputerJobs.Supported || Program.Smoke != null) shown.Add(id);
            missions = shown.ToArray();
            for (int i = 0; i < missions.Length; i++)
            {
                int id = missions[i], y = 218 + 46 * i;
                Text(Daily, "Mission " + id, PointsShop.Missions[id].ToUpperInvariant(), 28, y, 168, 18, MainframeTheme.White, MainframeTheme.Size, true);
                Text(Daily, "Mission today " + id, "", 200, y, 90, 18, MainframeTheme.Faint, 34.0 / 3, false, TextAlignment.Right);
                Text(Daily, "Mission pay " + id, Pays[id], 296, y, 60, 18, MainframeTheme.Cyan, 34.0 / 3, true, TextAlignment.Right);
                Text(Daily, "Mission state " + id, "", 28, y + 20, 328, 16, MainframeTheme.Faint, 34.0 / 3);
            }
            tall[Daily] = 218 + 46 * missions.Length + 14;

            Head(OneTime, "FOLLOW >", "once each");
            const int firstFollow = 142, followHeight = 50, milestoneHeight = 28;
            for (int i = 0; i < PointsShop.Follows.Length; i++)
            {
                int at = i, y = firstFollow + followHeight * i;
                Text(OneTime, "Follow " + i, PointsShop.Follows[i].Name, 28, y, 224, 18, MainframeTheme.White, 12).Ellipsis = false;
                Text(OneTime, "Follow pay " + i, "+" + PointsShop.Follows[i].Pay, 296, y + 22, 60, 16, MainframeTheme.Cyan, 34.0 / 3, true, TextAlignment.Right);
                NeonButton open = Key(OneTime, "Open " + i, "OPEN", 256, y - 2, 44, 22, delegate { pet.OpenPointsFollow(at); });
                AutomationProperties.SetName(open, "Open " + PointsShop.Follows[i].Url);
                NeonButton check = Key(OneTime, "Check " + i, "CHECK", 304, y - 2, 52, 22, delegate { Check(at); });
                check.Accent = MainframeTheme.Cyan;
                AutomationProperties.SetName(check, "Check " + PointsShop.Follows[i].Name);
                Text(OneTime, "Follow state " + i, "", 28, y + 22, 264, 16, MainframeTheme.Faint, 34.0 / 3);
            }
            int followNote = firstFollow + followHeight * PointsShop.Follows.Length + 2;
            Wrapped(OneTime, "Follow note", "CHECK: open the profile, then she takes one photo of your screen and her AI looks for the follow.", 28, followNote, 328, 34);
            Head(OneTime, "MILESTONES >", "for good", followNote + 42);
            var reachable = new List<int>();
            foreach (int id in PointsShop.MileOrder) if (id != PointsShop.BoardWins) reachable.Add(id);
            miles = reachable.ToArray();
            int firstMilestone = followNote + 72;
            tall[OneTime] = firstMilestone + milestoneHeight * miles.Length + 14;
            for (int i = 0; i < miles.Length; i++)
            {
                int id = miles[i], y = firstMilestone + milestoneHeight * i;
                Text(OneTime, "Milestone " + id, PointsShop.Milestones[id], 28, y, 168, 18, MainframeTheme.White);
                Text(OneTime, "Milestone progress " + id, "", 200, y, 90, 18, MainframeTheme.Faint, 34.0 / 3, false, TextAlignment.Right);
                Text(OneTime, "Milestone pay " + id, "+" + PointsShop.MilePay[id], 296, y, 60, 18, MainframeTheme.Cyan, 34.0 / 3, true, TextAlignment.Right);
            }

            Head(Rewards, "LOOKS >", "on her Mainframe");
            for (int i = 0; i < Looks.Length; i++)
            {
                int id = Looks[i], y = 142 + 34 * i;
                Text(Rewards, "Look kind " + id, id == PointsShop.Frame ? "FRAME" : "TITLE", 28, y + 2, 50, 16, MainframeTheme.Faint, 34.0 / 3);
                Text(Rewards, "Look " + id, PointsShop.Rewards[id], 82, y, 170, 20, MainframeTheme.White, MainframeTheme.Size, true);
                NeonButton look = Key(Rewards, "Look button " + id, "", 256, y - 2, 100, 24, delegate { Choose(id); });
                AutomationProperties.SetName(look, PointsShop.Rewards[id] + (id == PointsShop.Frame ? " frame" : " title"));
            }
            Text(Rewards, "Buy note", "", 28, 316, 328, 16, Gold, 34.0 / 3);
            Wrapped(Rewards, "Looks note", "Titles show by your points on her Mainframe, and the gold frame lines its corners.", 28, 340, 328, 34);

            pet.PointsChanged += Changed;
            clock.Tick += delegate { Program.Guard(Sync); };
            Opened += delegate { Pick(Tab); clock.Start(); };
            Closed += delegate { closed = true; clock.Stop(); pet.PointsChanged -= Changed; };
            Reveal(Max);
            Sync();
        }

        private void Changed() { if (!closed) { if (!pet.PointsOn) Close(); else Sync(); } }

        private NeonCaption Text(int part, string name, string text, double x, double y, double width, double height, IBrush ink, double size = MainframeTheme.Size, bool bold = false, TextAlignment align = TextAlignment.Left)
        {
            var caption = Put(Page, new NeonCaption { Text = text, Ink = ink, Size = size, Bold = bold, Align = align, Ellipsis = true }, x, y, width, height, name);
            Rows[name] = caption;
            if (part >= 0) parts[part].Add(caption);
            return caption;
        }

        private void Wrapped(int part, string name, string text, double x, double y, double width, double height)
        {
            var caption = Put(Page, new NeonCaption { Text = text, Ink = MainframeTheme.Faint, Size = 34.0 / 3, Wrap = true, Top = true }, x, y, width, height, name);
            Rows[name] = caption;
            parts[part].Add(caption);
        }

        private void Head(int part, string title, string aside, double y = 112)
        {
            var head = Put(Page, new NeonHead { Text = title }, 14, y, 352, 24, title);
            Rows[title] = head;
            parts[part].Add(head);
            if (aside != null) Text(part, title + " aside", aside, 236, y + 4, 120, 18, MainframeTheme.Faint, 34.0 / 3, false, TextAlignment.Right);
        }

        private NeonButton Key(int part, string name, string text, double x, double y, double width, double height, Action action)
        {
            var key = Put(Page, new NeonButton { Text = text, TextSize = 12 }, x, y, width, height, name);
            key.Click += delegate { action(); Sync(); };
            Rows[name] = key;
            parts[part].Add(key);
            return key;
        }

        internal void Pick(int tab)
        {
            if (tab < 0 || tab >= Tabs.Length) return;
            confirm = -1;
            buyNote = null;
            Reveal(tab);
            Fit(Wide, tall[tab], Pet.FrameSize(pet.Saved.MainframeSize) == 0 ? 1 : pet.Saved.MainframeSize / 100.0);
            Sync();
        }

        private void Reveal(int tab)
        {
            Tab = tab;
            for (int i = 0; i < parts.Length; i++) foreach (Control control in parts[i]) control.IsVisible = i == tab;
            for (int i = 0; i < tabs.Length; i++) { tabs[i].Picked = i == tab; tabs[i].InvalidateVisual(); }
        }

        private void Check(int id)
        {
            var clear = new List<Window> { this };
            if (Owner is Window frame) clear.Add(frame);
            pet.CheckPointsFollow(clear.ToArray(), id);
        }

        private void Choose(int id)
        {
            PointsShop shop = pet.Points;
            buyNote = null;
            if (shop.Owned(id)) { confirm = -1; shop.Equip(id); return; }
            string reason = shop.BuyReason(id);
            if (reason != null) { confirm = -1; buyNote = reason; return; }
            if (confirm != id) { confirm = id; return; }
            confirm = -1;
            pet.BuyPoints(id, delegate(string said) { buyNote = said; if (!closed) Sync(); });
        }

        internal static string PassWhy(PointsShop shop, int i)
        {
            if (!shop.Enabled) return MaxPass.OffMessage;
            if (!PointsShop.FundedMax) return PointsShop.PassLock;
            if (PointsShop.IsLunaPass(i))
            {
                if (!shop.LunaPassesOpen) return "GPT-6 Luna is offline right now";
                if (shop.LunaEventOpen) return "Free for everyone until " + (shop.LunaEventEnds > DateTimeOffset.MinValue ? shop.LunaEventEnds.ToLocalTime().ToString("MMM d") : "Jan 10");
                if (shop.Redeeming) return "Redeeming...";
                if (shop.LunaPassActive) return "Luna pass already active";
                int needLuna = PointsShop.PassCost(i) - shop.Balance;
                return needLuna > 0 ? "Need " + needLuna + " more points" : null;
            }
            if (shop.Redeeming) return "Redeeming...";
            if (shop.HasPass) return "One pass at a time";
            int need = PointsShop.PassPrices[i] - shop.Balance;
            return need > 0 ? "Need " + need + " more points" : null;
        }

        internal static string MissionState(PointsShop shop, int id, DateTimeOffset now)
        {
            int today = shop.Today(id, now), max = PointsShop.Limits[id], progress = shop.Progress(id), goal = PointsShop.Goals[id];
            bool capped = today >= max;
            int meter = goal == 1 ? today : capped ? goal : progress, meterMax = goal == 1 ? max : goal;
            string value = id == PointsShop.Company ? (meter / 60000) + "/60 MIN" : meter + "/" + meterMax;
            string status = shop.Status(id, now);
            if (capped) status = "DONE · BACK AT MIDNIGHT";
            else if (id == PointsShop.Company) status = status == null ? "COUNTING" : status == "Paused while you're away" ? "PAUSED WHILE YOU’RE AWAY" : "PAUSED · ASLEEP OR HIDDEN";
            else if (status == null) status = meter > 0 ? "ON ITS WAY" : "NOT STARTED";
            return value + " · " + status.ToUpperInvariant();
        }

        internal static string LookLabel(PointsShop shop, int id, bool confirming)
        {
            if (shop.Equipped(id)) return "EQUIPPED";
            if (shop.Owned(id)) return "EQUIP";
            return confirming ? "BUY " + PointsShop.Prices[id] + "?" : PointsShop.Prices[id] + " PTS";
        }

        internal void Sync()
        {
            if (closed || syncing) return;
            syncing = true;
            try
            {
                PointsShop shop = pet.Points;
                DateTimeOffset now = shop.Now;
                balance.Text = shop.BalanceText + " PTS";
                note.Text = shop.Note ?? "Earn them with her. Spend them on Max passes and looks.";
                note.Ink = shop.Note == null ? MainframeTheme.Faint : Gold;

                ((NeonCaption)Rows["Max line"]).Text = shop.MaxActive ? shop.PassName + " pass: " + shop.PassModel : "Her Claude brain, not her free one";
                ((NeonCaption)Rows["Max state"]).Text = shop.MaxActive ? shop.PassNote : "Smarter replies · reads your screen · longer jobs";
                for (int i = 0; i < PointsShop.Passes.Length; i++)
                {
                    string why = PassWhy(shop, i);
                    Rows["Pass " + i].IsEnabled = why == null;
                    ((NeonCaption)Rows["Pass why " + i]).Text = why ?? "";
                }
                ((NeonCaption)Rows["Luna state"]).Text = shop.LunaChatsLeft + "/" + shop.LunaChatsMax + " replies \u00b7 " + shop.LunaGlancesLeft + "/" + shop.LunaGlancesMax + " glances";
                Rows["Use Free Luna"].IsEnabled = shop.LunaEventOpen && !(pet.Brain.Remote != null && pet.Brain.Remote.Luna);
                for (int i = 0; i < PointsShop.LunaPasses.Length; i++)
                {
                    int passId = PointsShop.LunaFirst + i;
                    string why = PassWhy(shop, passId);
                    Rows["Pass " + passId].IsEnabled = why == null;
                    ((NeonCaption)Rows["Pass why " + passId]).Text = why ?? "";
                }
                var pool = (NeonCaption)Rows["Pool"];
                pool.Text = shop.MaxActive ? shop.PassPill : shop.MaxNote == null ? "MAX PASSES OPEN" : shop.Redeeming ? "SWITCHING TO YOUR PASS" : "PASS NOT ACTIVE";
                ((NeonCaption)Rows["Max note"]).Text = shop.MaxNote ?? "Max passes come from a shared daily pool, and her Claude brain stays on until yours ends.";
                pool.Ink = !string.IsNullOrEmpty(shop.MaxNote) && !shop.MaxActive && !shop.Redeeming ? Gold : MainframeTheme.Cyan;

                ((NeonCaption)Rows["Today"]).Text = "+" + shop.TodayTotal(now) + " today · resets at midnight";
                doubling.Checked = shop.Double;
                string flips = shop.FlipsLeft(now) + " flips left today";
                if (shop.LastFlip >= 0) flips += shop.LastFlip == 2 ? " · last WIN +" + shop.LastGain : " · last NOTHING +0";
                ((NeonCaption)Rows["Flips"]).Text = flips;
                foreach (int id in missions)
                {
                    ((NeonCaption)Rows["Mission today " + id]).Text = "TODAY " + shop.Today(id, now) + "/" + PointsShop.Limits[id] + (id == PointsShop.Company ? " H" : "");
                    var state = (NeonCaption)Rows["Mission state " + id];
                    state.Text = MissionState(shop, id, now);
                    state.Ink = state.Text.Contains("PAUSED") || state.Text.Contains("COOLDOWN") ? Gold : state.Text.Contains("DONE") || state.Text.Contains("NOT STARTED") ? MainframeTheme.Faint : MainframeTheme.Cyan;
                }

                for (int i = 0; i < PointsShop.Follows.Length; i++)
                {
                    string said = shop.FollowState(i);
                    bool done = said == PointsShop.Done, checking = said == PointsShop.Checking, failed = said == PointsShop.NoFollow || said == PointsShop.Blind;
                    var check = (NeonButton)Rows["Check " + i];
                    check.Text = done ? "DONE" : checking ? "…" : failed ? "AGAIN" : "CHECK";
                    check.IsEnabled = !done && !checking;
                    var state = (NeonCaption)Rows["Follow state " + i];
                    state.Text = done ? "DONE" : checking ? "CHECKING THE PHOTO…" : failed ? said : "Click OPEN, then CHECK";
                    state.Ink = done ? MainframeTheme.Cyan : failed ? Gold : MainframeTheme.Faint;
                }
                foreach (int id in miles)
                {
                    bool done = shop.MileDone(id);
                    var progress = (NeonCaption)Rows["Milestone progress " + id];
                    progress.Text = done ? "DONE" : shop.MileProgress(id, now) + " / " + PointsShop.MileGoals[id];
                    progress.Ink = done ? MainframeTheme.Cyan : MainframeTheme.Faint;
                }

                foreach (int id in Looks)
                {
                    var look = (NeonButton)Rows["Look button " + id];
                    look.Text = LookLabel(shop, id, confirm == id);
                    look.Accent = shop.Equipped(id) || confirm == id ? MainframeTheme.Cyan : MainframeTheme.Rose;
                    look.Picked = shop.Equipped(id);
                }
                ((NeonCaption)Rows["Buy note"]).Text = buyNote ?? "";
                foreach (Control control in Page.Children) control.InvalidateVisual();
            }
            finally { syncing = false; }
        }

        internal string Crowded()
        {
            Rect page = new Rect(0, 0, Wide, tall[Tab]);
            var shown = new List<Control>();
            foreach (Control control in Page.Children) if (control.IsVisible) shown.Add(control);
            for (int i = 0; i < shown.Count; i++)
            {
                Rect box = Box(shown[i]);
                if (!page.Contains(box)) return "Outside: " + NameOf(shown[i]);
                string wrong = shown[i] is NeonCaption caption ? caption.TextFits() : shown[i] is NeonButton button ? button.TextFits() : shown[i] is NeonSwitch toggle ? toggle.TextFits() : null;
                if (wrong != null) return "Text: " + wrong;
                for (int j = i + 1; j < shown.Count; j++)
                {
                    Rect overlap = box.Intersect(Box(shown[j]));
                    if (overlap.Width > 0.5 && overlap.Height > 0.5) return NameOf(shown[i]) + " / " + NameOf(shown[j]);
                }
            }
            return null;
        }

        private static Rect Box(Control control)
        {
            double x = Canvas.GetLeft(control), y = Canvas.GetTop(control);
            NeonHead head = control as NeonHead;
            return head == null ? new Rect(x, y, control.Width, control.Height) : new Rect(x + 14, y + 5, MainframeTheme.Words(head.Text, 40.0 / 3, true).Width, 19);
        }

        private static string NameOf(Control control)
        {
            return AutomationProperties.GetName(control) ?? (control as NeonCaption == null ? control.GetType().Name : ((NeonCaption)control).Text);
        }
    }
}
