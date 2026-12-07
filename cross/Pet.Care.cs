using System;
using System.IO;
using System.Runtime.Serialization;
using System.Threading;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember] internal bool LegacyStand;
        [DataMember] internal string CareSwitches;
        [DataMember] internal int[] CareTimes;
        [DataMember] internal long CareNight;
        [DataMember] internal bool NoHeadPats;
        [DataMember] internal bool NoFollowUps;
        [DataMember] internal bool NoKeepAwake;
        [DataMember] internal string Vault;

        internal bool CareOn(CareKind kind)
        {
            string switches = CareSwitches != null && CareSwitches.Length == 7 ? CareSwitches : "1101111";
            return switches[(int)kind] == '1';
        }

        internal int CareTime(CareKind kind)
        {
            int[] defaults = { 60, 90, 25, 1, 360, 120, 60 };
            int at = (int)kind;
            if (CareTimes == null || CareTimes.Length != 7) return defaults[at];
            int value = CareTimes[at];
            return kind == CareKind.Late ? value >= 0 && value < 24 ? value : 1 : value > 0 ? value : defaults[at];
        }

        internal void SetCare(CareKind kind, bool on, int time)
        {
            char[] switches = new char[7];
            int[] times = new int[7];
            for (int i = 0; i < 7; i++) { switches[i] = CareOn((CareKind)i) ? '1' : '0'; times[i] = CareTime((CareKind)i); }
            switches[(int)kind] = on ? '1' : '0'; times[(int)kind] = time;
            CareSwitches = new string(switches); CareTimes = times;
        }
    }

    internal sealed partial class Pet
    {
        private Care care;
        private CareLines careLines;
        private bool careChecking, careNudge;
        private double careAt, careGameAt, careAbsentAt;
        private bool? careAbsent;
        private string careGame;
        private double inputFrom, inputUntil;
        private double inputHandled = double.NegativeInfinity;
        private bool inputSampled;
        private int inputTurn, answerTurn;
        private readonly FollowUp followUp = new FollowUp();
        internal Action<Action> FollowQueue = run => ThreadPool.QueueUserWorkItem(_ => run());
        internal bool HeadPats { get { return !Saved.NoHeadPats; } }
        internal bool LegacyStand { get { return Saved.LegacyStand; } }
        internal bool FollowUps { get { return !Saved.NoFollowUps; } }

        private void StartCare()
        {
            careLines = new CareLines(Path.Combine(Program.Smoke ?? folder, "check-ins.md"));
            careLines.Create();
            care = new Care(() => Now, () => DateTime.Now, careLines.Pick);
        }

        internal bool CareOn(CareKind kind) { return Saved.CareOn(kind); }
        internal int CareTime(CareKind kind) { return Saved.CareTime(kind); }
        internal void SetCare(CareKind kind, bool on) { Saved.SetCare(kind, on, CareTime(kind)); if (!on && kind == CareKind.Bored) ForgetNudges(); Save(); }
        internal void SetCareTime(CareKind kind, int time) { Saved.SetCare(kind, CareOn(kind), time); Save(); }
        internal void SetHeadPats(bool on) { Saved.NoHeadPats = !on; ForgetPets(); Save(); }
        // Her art swaps the way a skin's does, so it shows on the next frame with no restart.
        internal void SetLegacyStand(bool on) { Saved.LegacyStand = on; LegacyArt = on; Reskinned(); Save(); }
        internal void SetFollowUps(bool on) { Saved.NoFollowUps = !on; if (!on) Answered(); Save(); }
        internal void OpenCare()
        {
            if (careLines.Create()) Limbs.Launch(OperatingSystem.IsMacOS() ? "open" : "xdg-open", new[] { Path.Combine(Program.Smoke ?? folder, "check-ins.md") });
            else Talk.Answer("(check-ins)", "Couldn't open check-ins.md.");
        }

        private void CheckHabits(double now)
        {
            if (quitting || careChecking || now < careAt) return;
            careAt = now + 0.5;
            careChecking = true;
            // On Linux her Discord status looks for a game too, while Discord shows it. A Mac's window list is an Automation
            // request, so there only Game check-ins look.
            bool shown = OperatingSystem.IsLinux() && presence != null && !Saved.NoDiscord && presence.Status.StartsWith("Showing", StringComparison.Ordinal);
            if (!shown && !CareOn(CareKind.Game)) { careGame = null; careGameAt = now; }
            bool games = (CareOn(CareKind.Game) || shown) && now >= careGameAt;
            if (games) careGameAt = now + 15;
            bool sessions = now >= careAbsentAt;
            if (sessions) careAbsentAt = now + 5;
            Func<double> read = Idle;
            Func<bool?> absent = Absent;
            bool? gone = careAbsent;
            ThreadPool.QueueUserWorkItem(delegate
            {
                double quiet = -1;
                double from = Now, until = from;
                string playing = careGame;
                try { quiet = read(); until = Now; }
                catch (Exception) { }
                try { if (sessions && !IdleKnown(quiet)) gone = absent(); if (games) playing = Hands.GameOpen(); }
                catch (Exception) { }
                Dispatcher.UIThread.Post(delegate
                {
                    careChecking = false;
                    if (quitting) return;
                    if (games) careGame = playing;
                    careAbsent = gone;
                    if (IdleKnown(quiet))
                    {
                        ObserveInput(from, until, quiet);
                        CheckCare(Now, (long)((quiet + Now - until) * 1000));
                        CheckNews((long)((quiet + Now - until) * 1000));
                    }
                    else
                    {
                        CheckCare(Now, CareQuiet(quiet, gone));
                        CheckNews(CareQuiet(quiet, gone));
                    }
                    PointsPulse(IdleKnown(quiet) ? (long)((quiet + Now - until) * 1000) : CareQuiet(quiet, gone));
                    CheckFollowUp(Now);
                });
            });
        }

        internal static bool IdleKnown(double quiet) { return quiet >= 0 && !double.IsInfinity(quiet); }
        internal static long CareQuiet(double quiet, bool? absent) { return IdleKnown(quiet) ? (long)(quiet * 1000) : absent == true ? Care.Away + 1 : 0; }

        internal void CheckCare(double now, long quiet)
        {
            bool free = quiet <= 60000 && !away && !Hushed && CanPop && !JobActive && !FullScreen();
            string line = care.Check(!Saved.NoCheckIns, CareOn, CareTime, ref Saved.CareNight, quiet, free, careGame, noticed, nudgeGap / NudgeGap);
            if (line == null) return;
            if (care.Said == CareKind.Late) Save();
            if (care.Said == CareKind.Bored) Nudge(now, Mouse(), line);
            else SayOwn(asking, "(check-in)", line);
        }

        internal void ObserveInput(double from, double until, double quiet)
        {
            if (quiet < 0 || double.IsNaN(quiet) || double.IsInfinity(quiet)) return;
            double first = from - quiet - 0.002, last = until - quiet + 0.002;
            bool changed = inputSampled && first > inputUntil;
            if ((changed || !inputSampled) && first > inputHandled) InputChanged();
            if (!inputSampled || changed || last < inputFrom) { inputFrom = first; inputUntil = last; }
            else { inputFrom = Math.Max(inputFrom, first); inputUntil = Math.Min(inputUntil, last); }
            inputSampled = true;
        }

        private void InputChanged() { inputTurn++; followUp.Drop(); }
        internal void Typed() { inputHandled = Now; InputChanged(); }
        internal void Answered() { answerTurn++; followUp.Drop(); }
        private bool FollowAllowed { get { return FollowUps && !quitting && !away && !Hushed && !JobActive && !Talk.Typing && !meeting.Asking; } }

        internal void HoldFollowUp(string line) { followUp.Hold(line, answerTurn, inputTurn, 0); }

        internal void CheckFollowUp(double now)
        {
            string line = followUp.Take(now, answerTurn, inputTurn, 0, FollowAllowed, Talk.Finished);
            if (line != null) Reply(asking, "(follow-up)", line, null, true);
        }

        internal bool ShowReply(int ticket, string heard, string said, double seconds, string after, bool following, int input, int answer, RemoteTurn phone = null, string label = null)
        {
            try
            {
                if (ticket != asking || following && (!FollowAllowed || input != inputTurn || answer != answerTurn)) return false;
                if (HoldNews(ticket)) return false;
                if (!RemoteReply(ticket, heard, said, following, phone)) return false;
                bool current = answer == answerTurn;
                Talk.Answer(label ?? heard, said, seconds);
                selfTools.Replied(ticket);
                if (ticket == newsTicket) KeepNews();
                if (following) Brain.Followed(said);
                else if (current && input == inputTurn && FollowAllowed) HoldFollowUp(after);
                return true;
            }
            finally { if (!following) RemoteEnd(phone); }
        }

        internal void PresentReply(int ticket, string heard, string said, double seconds, string after, bool following, int input, int answer, Action shown, RemoteTurn phone = null, string label = null)
        {
            if (!following) { if (ShowReply(ticket, heard, said, seconds, after, false, input, answer, phone, label)) shown(); return; }
            Func<double> read = Idle;
            FollowQueue(delegate
            {
                double from = Now, quiet = -1;
                try { quiet = read(); }
                catch (Exception) { }
                double until = Now;
                Action finish = delegate
                {
                    if (quiet < 0 || double.IsNaN(quiet) || double.IsInfinity(quiet)) return;
                    ObserveInput(from, until, quiet);
                    if (ShowReply(ticket, heard, said, seconds, after, true, input, answer, phone, label)) shown();
                };
                if (Dispatcher.UIThread.CheckAccess()) finish(); else Dispatcher.UIThread.Post(finish);
            });
        }
    }
}
