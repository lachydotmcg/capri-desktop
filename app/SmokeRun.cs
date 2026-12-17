using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace CapriDesktop
{
    internal sealed class SmokeOptions
    {
        internal string[] Only = new string[0];
        internal string[] Groups = new string[0];
        internal bool Steps, NoSteps;
        internal int Shard, Shards, Step = -1;
        // --machine RAM GB,threads[,VRAM GB]: the PC she reads, with the worker held to that RAM and that many cores.
        internal long MachineRam, MachineVram = -1;
        internal int MachineThreads;
        internal bool RunSteps { get { return Steps || Step >= 0 || (!NoSteps && Only.Length == 0 && Groups.Length == 0); } }

        internal static SmokeOptions Parse(string[] args)
        {
            SmokeOptions options = new SmokeOptions();
            for (int i = 2; i < args.Length; i++)
            {
                if (args[i] == "--steps") options.Steps = true;
                else if (args[i] == "--no-steps") options.NoSteps = true;
                else if (args[i] == "--shard" && i + 1 < args.Length)
                {
                    string[] parts = args[++i].Split('/');
                    if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out options.Shard)
                        || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out options.Shards) || options.Shards < 1 || options.Shard >= options.Shards)
                        throw new ArgumentException("--shard needs a part and a count like 0/4.");
                }
                else if (args[i] == "--only" && i + 1 < args.Length)
                {
                    options.Only = args[++i].Split(',');
                    foreach (string name in options.Only)
                        if (name.Trim().Length == 0) throw new ArgumentException("--only needs a comma list of section names.");
                }
                else if (args[i] == "--group" && i + 1 < args.Length)
                {
                    options.Groups = args[++i].Split(',');
                    foreach (string name in options.Groups)
                    {
                        string trimmed = name.Trim();
                        if (trimmed.Length == 0) throw new ArgumentException("--group needs a comma list of group names.");
                        if (SmokeRun.GroupSections(trimmed) == null)
                            throw new ArgumentException("Unknown smoke group: " + trimmed + ". Known groups: " + string.Join(", ", SmokeRun.GroupNames) + ".");
                    }
                }
                else if (args[i] == "--machine" && i + 1 < args.Length)
                {
                    string[] parts = args[++i].Split(',');
                    double ram, vram = -1;
                    if (parts.Length < 2 || parts.Length > 3 || !double.TryParse(parts[0], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out ram) || ram < 1 || ram > 1024
                        || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out options.MachineThreads) || options.MachineThreads < 1 || options.MachineThreads > 256
                        || parts.Length == 3 && (!double.TryParse(parts[2], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out vram) || vram > 1024))
                        throw new ArgumentException("--machine needs RAM in GB, threads and optionally VRAM in GB, like 7.8,4,0.125.");
                    options.MachineRam = (long)(ram * (1L << 30));
                    if (vram >= 0) options.MachineVram = (long)(vram * (1L << 30));
                }
                else if (args[i] == "--step" && i + 1 < args.Length)
                {
                    if (!int.TryParse(args[++i], NumberStyles.None, CultureInfo.InvariantCulture, out options.Step) || options.Step < 0 || options.Step > SmokeRun.MaxStep)
                        throw new ArgumentException("--step needs a step number from 0 to " + SmokeRun.MaxStep + ".");
                }
                else throw new ArgumentException("Unknown smoke option: " + args[i]);
            }
            if (options.Steps && (options.NoSteps || options.Only.Length != 0 || options.Groups.Length != 0 || options.Step >= 0))
                throw new ArgumentException("--steps runs the steps alone; use --only, --group, --step or --no-steps for other runs.");
            if (options.Step >= 0 && (options.NoSteps || options.Only.Length != 0 || options.Groups.Length != 0 || options.Shards != 0))
                throw new ArgumentException("--step runs one step on its own without --no-steps, --only, --group or --shard.");
            if (options.Shards != 0 && (!options.NoSteps || options.Only.Length != 0 || options.Groups.Length != 0))
                throw new ArgumentException("--shard splits the sections, so it goes with --no-steps and without --only or --group.");
            if (options.Groups.Length != 0) options.Only = SmokeRun.ExpandGroups(options.Only, options.Groups);
            return options;
        }
    }

    internal static class SmokeRun
    {
        internal const int MaxStep = 22;
        private const string WorkerVariable = "CAPRI_SMOKE_WORKER";
        private static readonly KeyValuePair<string, string[]>[] GroupTable =
        {
            new KeyValuePair<string, string[]>("UI", new[]
            {
                "SmokeBrainLayout", "HologramChecks", "SmokeVault", "SmokeResources", "SmokeSpend", "SmokeSheetScale",
                "SmokeFirstRun", "SmokePersonal", "SmokeTreeEyes", "SmokeBlockPlacer", "SmokeMainframeWheel", "SmokeMainframeFit",
                "SmokeMainframeSlide", "SmokeTouch", "SmokeMainframeKeyboard", "SmokeMainframeKey", "SmokeStartFailure", "SmokeInstallerErrors", "SmokeLongMenus", "SmokeMenuScreens", "SmokeMenuDismiss", "SmokeSettingsSearch",
                "SmokeMainframeColours", "SmokeGlassPalette", "SmokeCursorScale", "SmokeTips", "SmokeOverlayDraw", "SmokeReader", "SmokeScanner", "SmokeScannerKeys", "SmokePanelTeleport", "SmokeSwitcherPerch", "SmokeNoteEditor",
                "SmokeFileEditor", "SmokeMenuTidy", "SmokeMinis", "SmokeIcons", "SmokeChaosScreen", "SmokeMemoryWindow", "SmokeGifs",
                "SmokeWorkspaceTool", "SmokeWorkspace", "SmokeWorkspaceLiveModes", "SmokeWorkspaceStream",
                "SmokeWorkspaceFolders", "SmokeWorkspaceWindow", "SmokeWorkspaceLook", "SmokeWorkspacePickers",
                "SmokeWorkspaceWords", "SmokeSetupFiles", "SmokeSetupWindow", "SmokePackageMarker", "SmokePackaged",
                "SmokeGlassCallRow", "SmokeGlassCalls", "SmokeGlassCapri", "SmokeGlassFrame", "SmokeGlassHome", "SmokeGlassIcons", "SmokeGlassLive", "SmokeKeepSize", "SmokeMainframeIdle", "SmokeGlassMods", "SmokeGlassMotion", "SmokeGlassSound", "SmokeMainframeMotion", "SmokeGlassText", "SmokeGlassQuick", "SmokeGlassCasino", "SmokeTreats", "SmokePad", "SmokeGlassRows", "SmokeGlassSettings", "SmokeGlassSheets", "SmokeErrorLog", "SmokePowerSaver", "SmokePerformance", "SmokePerf", "SmokeMenuWait"
            }),
            new KeyValuePair<string, string[]>("Animations", new[]
            {
                "SmokeMoves", "SmokeFacing", "SmokeStanding", "SmokeLegacyStand", "SmokeGlitchUnder", "SmokeGlitchFilm",
                "SmokeOldStand", "SmokeStandFilm", "SmokeSleepWake", "SmokeTeleportLanding", "SmokeClickEffect", "SmokeThrows", "SmokeRoam",
                "SmokeReactions", "SmokeRibbons", "SmokeEmotes", "SmokeEmoteFilms", "SmokeStarvedPaint",
                "SmokeEmoteStarved", "SmokeStarvedFlood", "SmokeBeatCost", "SmokeTimerStarve", "SmokeGivingWay",
                "SmokeHeadPats", "SmokePopTimes", "SmokeHaul"
            }),
            new KeyValuePair<string, string[]>("Brain", new[]
            {
                "SmokeReportedLogic", "SmokeRepeats", "SmokeOwnDelivery", "SmokeJealous", "SmokeCommentDelivery",
                "SmokeTypingRepeats", "SmokeComments", "SmokeAppMemory", "SmokeOpening", "SmokeBrowserNamed", "SmokeBrowserJob", "SmokeBrowserDefault", "SmokeLineChanges",
                "SmokeAdminKeys", "SmokeLanguages", "SmokeLanguagePair", "SmokeAutoReply", "SmokeReplyLine",
                "SmokeLanguageTool", "SmokeLocalBrains", "SmokeBrainLooks", "SmokeCloudBrains", "SmokeCacheUsage", "SmokeCloudPicker",
                "SmokeProviders", "SmokeLogTimeouts", "SmokeFreeKeys", "SmokeMedium", "SmokeBrainBodies", "SmokeSaid",
                "SmokeLingo", "SmokeBetterModels", "SmokePlanBrain", "SmokeLeaks", "SmokeWorkingOut",
                "SmokeLocalWorkingOut", "SmokePlannerChecks", "SmokeSettingTurns", "SmokeMoreSettings",
                "SmokeOwnSettings", "SmokeSettingsTool", "SmokeOwnSliders", "SmokeEverydayAsks", "SmokeHelpForTools",
                "SmokeClaims", "SmokeSighted", "SmokeActions", "SmokeActionEnds", "SmokeChoiceGates", "SmokeMixedAsks",
                "SmokeFiles", "SmokeRequests", "SmokeCare", "SmokeReminders", "SmokeSavedLists",
                "SmokeCalendarReminders", "SmokeCrashReports", "SmokeCrashLoop", "SmokeNews", "SmokeSelfKnow", "SmokeToolKit", "SmokeUnreadableSettings",
                "SmokeFetch", "SmokeSaveLog", "SmokeHeldSettings", "SmokeFolderNotices", "SmokeBrainNotes", "SmokeToolCallErrors",
                "SmokeBrainOnlyText", "SmokeShownToYou", "SmokeJobPanelFixes", "SmokeRateLimits", "SmokeThinking",
                "SmokeSpecialLetters", "SmokeWordingFixes", "SmokeHelpQuotes", "SmokeSmallWording", "SmokePrivacy",
                "SmokeRedaction", "SmokeLiteUse", "SmokeLite", "SmokeWhySlow", "SmokeWeakPc", "SmokeHeartbeat", "SmokeShard"
            }),
            new KeyValuePair<string, string[]>("Voice", new[]
            {
                "SmokeSounds", "SmokeVoiceWaits", "SmokeAnswerVoice", "SmokeVoiceCuts", "SmokeVoiceLanguages",
                "SmokeVoiceBack", "SmokeQuietMic", "SmokeTongueVoices", "SmokePiperVoices", "SmokePiperVoiceRun", "SmokeSound", "SmokeDeviceChoices",
                "SmokeSlowDevices", "SmokeDucking", "SmokeVoiceInMic", "SmokeCallMic", "SmokeMicDelivery",
                "SmokeMicSources", "SmokeMicTest", "SmokeHearingStatus", "SmokeSoundWarnings", "SmokeFreeze",
                "SmokeListenCapri", "ListenCapriChecks", "SmokeRapidVoice", "SmokeAppVolume", "SmokeCallMode", "SmokeCallApps",
                "SmokeCallErrands", "SmokeCallFriends", "SmokeCallModeUi", "SmokeHusk", "SmokeCallDisplay", "SmokeHolo",
                "SmokeCallJob", "SmokeCallRestart", "SmokeListen", "SmokeTalkLogic", "SmokeTalkSettings",
                "SmokeTalkBrain", "SmokeVoiceDetails", "SmokeHearingReasons", "SmokeCallHearing", "SmokeCallNoise",
                "SmokeVoiceCredit", "SmokeMusicApp", "SmokePlaylistFolders", "SmokeHonestMusic", "SmokeLooseCalls"
            }),
            new KeyValuePair<string, string[]>("Mods", new[]
            {
                "SmokeMods", "SmokeMiniApps", "SmokeShardLive", "SmokeCompanionMaker", "SmokeCompanionLeftovers", "SmokeModsFit", "SmokeModAsk", "SmokeModDrop", "SmokeCapriCodes"
            }),
            new KeyValuePair<string, string[]>("Games", new[]
            {
                "GamingChecks", "SmokeGameWatch", "SmokeGameWindows", "SmokeBrowserGame", "SmokeSayNow",
                "SmokeStreamChat", "SmokeGameHolds", "SmokeGameFocus", "SmokeGameClicks", "SmokeGameAsks",
                "SmokeGameEnter", "SmokeJobEars", "SmokeWindowTool", "SmokeWindowReal", "SmokePcStatus",
                "SmokeInternetStatus", "SmokeOpensOnce", "SmokeStoreLaunch", "SmokeClickStops",
                "SmokeKeepsAppsOpen", "SmokeGameNotes", "SmokeLongJob", "SmokeFrames", "SmokeGameKeys", "SmokeDecision", "SmokeParallel", "SmokeMinecraftPilot",
                "SmokeGameSpeed", "SmokeScanKeys", "SmokeGameCombo", "SmokeAntiCheat", "SmokeSameFrames",
                "SmokeGameControls", "SmokePausedExplore", "SmokeMiniChoices", "SmokeLookout", "SmokeGameGlances", "SmokeNightCity",
                "SmokeGameSense", "SmokeAsideTools", "SmokeAsideGame", "SmokeStores", "SmokeLauncherGames",
                "SmokeBlockedEngine", "SmokeClips", "SmokeClipOptions", "SmokeClipPanel", "SmokeClipPopup",
                "SmokeClipToggle", "SmokeGameEars", "SmokePlayJobs", "SmokeInk", "SmokeJobTeleport",
                "SmokeJobProblems", "SmokeSteering", "SmokeControlSign", "SmokeCamera", "CheckOcr"
            }),
            new KeyValuePair<string, string[]>("Remote", new[]
            {
                "SmokeRemoteBrains", "SmokeRemote", "SmokeRemotePictures", "SmokeRemoteJobs", "SmokeWebsiteChecks", "SmokeRemoteCall",
                "SmokeRoomHost"
            })
        };
        internal static readonly string[] GroupNames = BuildGroupNames();

        private static string[] BuildGroupNames()
        {
            string[] names = new string[GroupTable.Length];
            for (int i = 0; i < GroupTable.Length; i++) names[i] = GroupTable[i].Key;
            return names;
        }

        internal static KeyValuePair<string, string[]>[] AllGroups() { return (KeyValuePair<string, string[]>[])GroupTable.Clone(); }

        internal static string[] GroupSections(string group)
        {
            foreach (KeyValuePair<string, string[]> entry in GroupTable)
                if (string.Equals(entry.Key, group, StringComparison.OrdinalIgnoreCase)) return entry.Value;
            return null;
        }

        internal static string GroupOf(string section)
        {
            foreach (KeyValuePair<string, string[]> entry in GroupTable)
                foreach (string name in entry.Value)
                    if (string.Equals(name, section, StringComparison.OrdinalIgnoreCase)) return entry.Key;
            return null;
        }

        internal static string[] ExpandGroups(string[] only, string[] groups)
        {
            List<string> merged = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string item in only)
            {
                string trimmed = item.Trim();
                if (trimmed.Length != 0 && seen.Add(trimmed)) merged.Add(trimmed);
            }
            foreach (string group in groups)
            {
                string[] sections = GroupSections(group.Trim());
                if (sections == null) continue;
                foreach (string section in sections)
                    if (seen.Add(section)) merged.Add(section);
            }
            return merged.ToArray();
        }
        // Sections run inside another, so --only can name a child and its parent still runs to reach it.
        private static readonly Dictionary<string, string[]> Children = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "SmokeReactions", new[] { "SmokeReactQuick", "SmokeReactFeed", "SmokeReactFade", "SmokeReactMoods", "SmokeReactWritten", "SmokeReactBrain", "SmokeReactVoice", "SmokeReactMotion", "SmokeReactSwitch", "SmokeReactBanners" } },
            { "SmokeThrows", new[] { "SmokeThrowReads", "SmokeThrowSlow", "SmokeThrowFast", "SmokeThrowUp", "SmokeThrowSlam", "SmokeThrowStanding", "SmokeThrowCatch", "SmokeThrowCalm", "SmokeThrowGrudge", "SmokeThrowDodges", "SmokeThrowSorry", "SmokeThrowPat", "SmokeThrowAlone" } },
            { "SmokeCloudPicker", new[] { "SmokePickerRejectedKeys", "SmokePickerGemini", "SmokePickerClears", "SmokePickerSavedGemini", "SmokePickerQueuedChoices", "SmokePickerLegacyKeys", "SmokePickerPending-new-key", "SmokePickerPending-unrecognised-key", "SmokePickerPending-tier", "SmokePickerPending-forget", "SmokePickerPending-local", "SmokePickerRefresh", "SmokePickerOldRefresh" } }
        };
        private static string folder, kind, current;
        private static DateTime began;
        private static int limit;
        private static readonly object progressLock = new object();
        private static Thread watched, watcher;
        private static SmokeOptions options;
        private static readonly HashSet<string> matched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> sectionsDone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, bool> stepsDone = new Dictionary<int, bool>();
        private static readonly Stack<bool> selected = new Stack<bool>();
        // What each open section interrupted, so leaving a child goes back to its parent's (or step's) deadline.
        private static readonly Stack<string[]> outer = new Stack<string[]>();
        private sealed class SectionTime
        {
            internal long Started, Children, Recovered;
            internal string Name, Parent;
        }
        private static readonly Stack<SectionTime> timings = new Stack<SectionTime>();
        internal static bool Worker { get { return Environment.GetEnvironmentVariable(WorkerVariable) == "1"; } }
        private static string ownAsync;
        // The last time she showed or moved one of her own windows in a way Windows carries out later on its thread, and from where.
        internal static string OwnAsync { get { return Volatile.Read(ref ownAsync); } }

        internal static void NoteAsync(IntPtr window, string what)
        {
            if (!Worker) return;
            int process;
            Native.GetWindowThreadProcessId(window, out process);
            if (process != Process.GetCurrentProcess().Id) return;
            List<string> found = new List<string>();
            foreach (string line in Environment.StackTrace.Split('\n'))
            {
                string frame = line.Trim();
                if (frame.StartsWith("at ", StringComparison.Ordinal)) frame = frame.Substring(3);
                int place = frame.IndexOf(" in ", StringComparison.Ordinal);
                if (place > 0) frame = frame.Substring(0, place);
                if (frame.StartsWith("CapriDesktop.", StringComparison.Ordinal) && frame.IndexOf(".NoteAsync", StringComparison.Ordinal) < 0) found.Add(frame);
                if (found.Count == 6) break;
            }
            Volatile.Write(ref ownAsync, what + " on thread " + Thread.CurrentThread.ManagedThreadId + " from " + string.Join(" < ", found.ToArray()));
        }
        internal static int NextStep
        {
            get
            {
                int next = options != null && options.Step >= 0 ? StartStep(options.Step) : 0;
                while (stepsDone.ContainsKey(next)) next++;
                return next;
            }
        }

        internal static void Start(string output, SmokeOptions settings)
        {
            folder = output;
            options = settings;
            matched.Clear(); sectionsDone.Clear(); stepsDone.Clear(); selected.Clear(); outer.Clear(); timings.Clear();
            string path = Path.Combine(folder, "sections-done.txt");
            if (File.Exists(path)) foreach (string name in File.ReadAllLines(path)) sectionsDone.Add(name);
            path = Path.Combine(folder, "steps-done.txt");
            if (File.Exists(path)) foreach (string line in File.ReadAllLines(path))
            {
                string[] pieces = line.Split(' ');
                int step;
                if (pieces.Length == 2 && int.TryParse(pieces[1], out step)) stepsDone[step] = pieces[0] == "PASS";
            }
            Begin("startup", "startup", 60);
            watched = Thread.CurrentThread;
            if (watcher == null)
            {
                watcher = new Thread(Watch);
                watcher.IsBackground = true;
                watcher.Start();
            }
        }

        // A step or section 10 s from running out of time notes where the UI thread is stuck in hangs.txt, so its timeout
        // can say what hung. A step only flushes its checks when it ends, so without this a timeout says nothing more.
        private static void Watch()
        {
            long noted = 0;
            while (true)
            {
                Thread.Sleep(1000);
                string phase, name;
                long start;
                int seconds;
                lock (progressLock) { phase = kind; name = current; start = began.Ticks; seconds = limit; }
                if (phase != "step" && phase != "section" || start == noted || seconds < 30 || DateTime.UtcNow.Ticks - start < TimeSpan.FromSeconds(seconds - 10).Ticks) continue;
                noted = start;
                string where = Heartbeat.Where(watched);
                try { File.AppendAllText(Path.Combine(folder, "hangs.txt"), phase + " " + name + ":" + (where.Length == 0 ? " Stuck at: (couldn't read it)" : where) + Environment.NewLine); }
                catch (IOException) { }
            }
        }

        // What the worker noted in hangs.txt for the step or section that just timed out, if anything.
        private static string Stuck(string[] active)
        {
            try
            {
                string path = Path.Combine(folder, "hangs.txt");
                if (!File.Exists(path)) return "";
                string[] lines = File.ReadAllLines(path);
                string mark = active[0] + " " + active[1] + ":";
                return lines.Length != 0 && lines[lines.Length - 1].StartsWith(mark, StringComparison.Ordinal) ? "." + lines[lines.Length - 1].Substring(mark.Length) : "";
            }
            catch (IOException) { return ""; }
        }

        // Whether -Only names this section itself, for one that otherwise runs inside a step.
        internal static bool Named(string name)
        {
            foreach (string item in options.Only) if (string.Equals(name, item.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        internal static bool Wants(string name)
        {
            // --steps runs the steps alone, with the sections inside them.
            if (options.Steps || options.Step >= 0) return kind == "step" || (selected.Count != 0 && selected.Peek());
            if (options.Shards != 0 && selected.Count == 0) return ShardOf(name, options.Shards) == options.Shard;
            bool wanted = options.Only.Length == 0 || (selected.Count != 0 && selected.Peek());
            foreach (string item in options.Only)
                if (string.Equals(name, item.Trim(), StringComparison.OrdinalIgnoreCase)) { matched.Add(item); wanted = true; }
            string[] children;
            if (Children.TryGetValue(name, out children)) foreach (string child in children)
                foreach (string item in options.Only)
                    if (string.Equals(child, item.Trim(), StringComparison.OrdinalIgnoreCase)) { matched.Add(item); wanted = true; }
            return wanted;
        }

        internal static int ShardOf(string name, int shards)
        {
            uint hash = 2166136261;
            foreach (char letter in name.ToLowerInvariant()) hash = unchecked((hash ^ letter) * 16777619);
            return (int)(hash % (uint)shards);
        }

        internal static bool EnterSection(string name)
        {
            if (!Wants(name) || sectionsDone.Contains(name)) return false;
            bool whole = options.Only.Length == 0 || (selected.Count != 0 && selected.Peek());
            foreach (string item in options.Only)
                if (string.Equals(name, item.Trim(), StringComparison.OrdinalIgnoreCase)) whole = true;
            selected.Push(whole);
            outer.Push(new[] { kind, current, limit.ToString(CultureInfo.InvariantCulture) });
            Begin("section", name, 180);
            timings.Push(new SectionTime { Started = Stopwatch.GetTimestamp(), Name = name, Parent = timings.Count == 0 ? "" : timings.Peek().Name, Recovered = RecoveredChildren(name) });
            return true;
        }

        internal static void LeaveSection(string name, List<string> checks)
        {
            RecordTime(name);
            Flush(checks);
            sectionsDone.Add(name);
            File.AppendAllText(Path.Combine(folder, "sections-done.txt"), name + Environment.NewLine);
            selected.Pop();
            string[] back = outer.Pop();
            if (back[0] == "section" || back[0] == "step") { kind = null; Begin(back[0], back[1], int.Parse(back[2], CultureInfo.InvariantCulture)); }
            else Begin("startup", "between sections", 60);
        }

        private static List<string> SavedTimes()
        {
            string path = Path.Combine(folder, "smoke-timings.txt");
            List<string> lines = new List<string>();
            if (!File.Exists(path)) return lines;
            string[] saved = File.ReadAllText(path).Split('\n');
            for (int i = 1; i < saved.Length - 1; i++) lines.Add(saved[i].TrimEnd('\r'));
            return lines;
        }

        private static long RecoveredChildren(string name)
        {
            List<string> lines;
            try { lines = SavedTimes(); }
            catch (IOException) { return 0; }
            catch (UnauthorizedAccessException) { return 0; }
            string depth = (timings.Count + 1).ToString(CultureInfo.InvariantCulture);
            long recovered = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                string[] parts = lines[i].Split('\t');
                double milliseconds;
                if (parts.Length == 5 && parts[1] == depth && string.Equals(parts[4], name, StringComparison.OrdinalIgnoreCase)
                    && double.TryParse(parts[2], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out milliseconds))
                    recovered += (long)Math.Round(milliseconds * Stopwatch.Frequency / 1000.0);
            }
            return recovered;
        }

        private static void RecordTime(string name)
        {
            SectionTime time = timings.Pop();
            long elapsed = Stopwatch.GetTimestamp() - time.Started;
            long total = elapsed + time.Recovered;
            if (timings.Count != 0)
            {
                timings.Peek().Children += elapsed;
                timings.Peek().Recovered += time.Recovered;
            }
            double milliseconds = 1000.0 / Stopwatch.Frequency;
            string row = name + "\t" + timings.Count.ToString(CultureInfo.InvariantCulture)
                + "\t" + (total * milliseconds).ToString("F3", CultureInfo.InvariantCulture)
                + "\t" + (Math.Max(0L, elapsed - time.Children) * milliseconds).ToString("F3", CultureInfo.InvariantCulture)
                + "\t" + time.Parent;
            try
            {
                string path = Path.Combine(folder, "smoke-timings.txt");
                List<string> lines = new List<string>(new[] { "section\tdepth\tinclusive_ms\town_ms\tparent" });
                lines.AddRange(SavedTimes());
                lines.Add(row);
                AtomicLines(path, lines.ToArray());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal static void ValidateSelection(List<string> checks)
        {
            foreach (string item in options.Only)
                if (!matched.Contains(item)) checks.Add("FAIL --only: no section matches " + item.Trim());
            Flush(checks);
        }

        internal static void Begin(string phase, string name, int seconds)
        {
            if (kind == phase && current == name) return;
            lock (progressLock) { kind = phase; current = name; began = DateTime.UtcNow; limit = seconds; }
            WriteProgress();
        }

        private static void WriteProgress()
        {
            AtomicLines(Path.Combine(folder, "progress.txt"), new[] {
                kind == "step" ? "step " + current : kind + " " + current,
                "started " + began.ToString("O", CultureInfo.InvariantCulture),
                "limit " + limit + " s",
                kind + "\t" + current + "\t" + began.Ticks + "\t" + limit,
                Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture)
            });
        }

        internal static void Flush(List<string> checks)
        {
            AtomicLines(Path.Combine(folder, "smoke-test.txt"), checks.ToArray());
        }

        private static void AtomicLines(string path, string[] lines)
        {
            string temporary = path + ".new";
            File.WriteAllLines(temporary, lines);
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(path)) File.Replace(temporary, path, null);
                    else File.Move(temporary, path);
                    return;
                }
                catch (IOException) { if (attempt == 9) throw; Thread.Sleep(10); }
            }
        }

        internal static List<string> Checks()
        {
            string path = Path.Combine(folder, "smoke-test.txt");
            return File.Exists(path) ? new List<string>(File.ReadAllLines(path)) : new List<string>();
        }

        internal static int StepSeconds(int step)
        {
            int testLimit;
            if (Fault("HANG", step) && int.TryParse(Environment.GetEnvironmentVariable("CAPRI_SMOKE_TEST_SECONDS"), out testLimit) && testLimit > 0 && testLimit <= 60) return testLimit;
            // Step 0 exercises many UI/render paths and two media joins. Step 1 includes four 60 s transcode waits,
            // a 30 s fake voice-server wait, and the Mainframe/voice integration checks. Step 22 runs the talk, Listen for
            // Capri, voice switch and gaming checks, each waiting on her voice, which took over 60 s on a busy PC.
            // Step 1 had 600 s until 5 Nov, when a three-screen PC ran out of it twice about two thirds through, its
            // thread busy redrawing the Mainframe the whole time, so it gets 25 minutes. A real hang still fails.
            return step == 0 ? 180 : step == 1 ? 1500 : step == 22 ? 180 : 60;
        }

        // 0-13 exchange asynchronous chat/voice results. Glances (14) and screen/cloud checks (17) have their own fixtures.
        internal static int Needs(int step)
        {
            if (step == 0 || step == 14 || step == 17) return -1;
            bool passed;
            return stepsDone.TryGetValue(step - 1, out passed) && passed ? -1 : step - 1;
        }

        internal static int LastStep { get { return options != null && options.Step >= 0 ? options.Step : MaxStep; } }

        internal static int StartStep(int target)
        {
            int at = target;
            while (at > 0)
            {
                int need = Needs(at);
                if (need < 0) break;
                at = need;
            }
            return at;
        }

        internal static void StepDone(int step, bool passed, List<string> checks)
        {
            Flush(checks);
            stepsDone[step] = passed;
            File.AppendAllText(Path.Combine(folder, "steps-done.txt"), (passed ? "PASS " : "FAIL ") + step + Environment.NewLine);
            Begin("startup", "between steps", 60);
        }

        internal static void StepFailed(int step, Exception error, List<string> checks)
        {
            checks.Add("FAIL step " + step + ": " + error.Message);
            File.AppendAllText(Path.Combine(folder, "failure.txt"), "step " + step + ": " + error + Environment.NewLine);
            StepDone(step, false, checks);
            Begin("recover", step.ToString(CultureInfo.InvariantCulture), 10);
            // Exiting the worker also stops blocked callbacks, audio, menus and every board it opened. The supervisor
            // starts a fresh Companion on the same desktop; no failed step's hooks or pending replies survive.
            Environment.Exit(2);
        }

        internal static void Inject(int step)
        {
            if (Fault("THROW", step)) throw new InvalidOperationException("deliberate smoke test exception");
            if (Fault("HANG", step)) new ManualResetEvent(false).WaitOne();
        }

        private static bool Fault(string name, int step)
        {
            return Environment.GetEnvironmentVariable("CAPRI_SMOKE_TEST_" + name) == step.ToString(CultureInfo.InvariantCulture);
        }

        internal static void Complete(List<string> checks)
        {
            Flush(checks);
            Begin("done", "closing", 10);
        }

        internal static int Child(string[] args)
        {
            try
            {
                if (args.Length == 4 && args[1] == "pipes")
                {
                    using (StreamWriter errors = new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)))
                    using (StreamWriter output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)))
                    {
                        errors.Write(new string('e', 131072)); errors.Flush();
                        output.Write(new string('o', 131072)); output.Flush();
                        using (Process tar = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "tar.exe"), "-xf " + Quote(args[2]) + " -C " + Quote(args[3])) { UseShellExecute = false, CreateNoWindow = true }))
                        {
                            tar.WaitForExit();
                            return tar.ExitCode;
                        }
                    }
                }
                if (args.Length == 3 && args[1] == "hang")
                {
                    using (Process child = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ping.exe"), "-t 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true }))
                    {
                        File.WriteAllText(args[2] + ".new", child.Id.ToString(CultureInfo.InvariantCulture));
                        File.Move(args[2] + ".new", args[2]);
                        while (true) Thread.Sleep(1000);
                    }
                }
                Console.Error.WriteLine("Unknown smoke child arguments.");
                return 2;
            }
            catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
        }

        internal static int Run(string[] args)
        {
            string output = Path.GetFullPath(args[1]);
            Directory.CreateDirectory(output);
            string identity = WindowsIdentity.GetCurrent().User.Value;
            using (Mutex mutex = new Mutex(false, "Local\\Capri.Desktop." + identity + ".Test"))
            {
                bool held;
                try { held = mutex.WaitOne(0); } catch (AbandonedMutexException) { held = true; }
                if (!held)
                {
                    File.WriteAllText(Path.Combine(output, "failure.txt"), "Another smoke test holds Capri's test lock. This run did not start.");
                    return 1;
                }
                try { return RunLocked(args, output); }
                finally { mutex.ReleaseMutex(); }
            }
        }

        private static int RunLocked(string[] args, string output)
        {
            folder = output;
            foreach (string name in new[] { "smoke-test.txt", "failure.txt", "progress.txt", "sections-done.txt", "steps-done.txt", "hangs.txt" })
                File.Delete(Path.Combine(folder, name));
            try { File.Delete(Path.Combine(folder, "smoke-timings.txt")); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            List<string> checks = new List<string>();
            long peak = 0;
            try
            {
                options = SmokeOptions.Parse(args);
                // Kept short: on GitHub's runner the run folder plus her longest download path (the "Hey Capri" encoder in its
                // staging folder) reached Windows' 260-letter limit with a full GUID here, so the pack read as missing files.
                string runtime = "data-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                for (int attempt = 0; attempt < 100; attempt++)
                {
                    using (SmokeJob job = new SmokeJob(options.MachineRam, options.MachineThreads))
                    using (Process child = new Process())
                    {
                        ProcessStartInfo start = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName);
                        start.UseShellExecute = false;
                        start.CreateNoWindow = true;
                        start.WindowStyle = ProcessWindowStyle.Hidden;
                        List<string> arguments = new List<string>();
                        foreach (string arg in args) arguments.Add(Quote(arg));
                        start.Arguments = string.Join(" ", arguments.ToArray());
                        start.EnvironmentVariables[WorkerVariable] = "1";
                        start.EnvironmentVariables["CAPRI_SMOKE_DATA"] = Path.Combine(folder, runtime + "-" + attempt);
                        child.StartInfo = start;
                        child.Start();
                        job.Assign(child);
                        string[] active = null;
                        string stamp = null;
                        Stopwatch deadline = Stopwatch.StartNew();
                        int seconds = 60;
                        bool timedOut = false;
                        while (!child.WaitForExit(100))
                        {
                            string[] progress = ReadProgress(child.Id);
                            if (progress != null && progress[2] != stamp)
                            {
                                active = progress; stamp = progress[2];
                                seconds = int.Parse(progress[3], CultureInfo.InvariantCulture);
                                deadline.Restart();
                            }
                            if (deadline.Elapsed.TotalSeconds < seconds) continue;
                            timedOut = true;
                            job.Stop();
                            if (!child.WaitForExit(5000)) throw new Exception("The smoke worker did not stop.");
                            break;
                        }
                        string[] last = ReadProgress(child.Id);
                        if (last != null) active = last;
                        peak = Math.Max(peak, job.Peak);
                        checks = Checks();
                        if (active != null && active[0] == "done")
                        {
                            if (timedOut) checks.Add("FAIL smoke shutdown: timed out after " + seconds + " s");
                            else if (child.ExitCode != 0 && !checks.Exists(IsFailure)) checks.Add("FAIL smoke worker exited " + child.ExitCode);
                            break;
                        }
                        if (active != null && active[0] == "recover")
                        {
                            if (timedOut)
                            {
                                checks.Add("LIMIT smoke worker needed a forced exit after failed step " + active[1]);
                                Flush(checks);
                            }
                            continue;
                        }
                        string reason = timedOut ? "timed out after " + seconds + " s" : "worker exited " + child.ExitCode;
                        if (active == null || active[0] == "startup") { checks.Add("FAIL smoke startup: " + reason); break; }
                        if (timedOut) reason += Stuck(active);
                        if (active[0] == "section")
                        {
                            checks.Add("FAIL section " + active[1] + ": " + reason);
                            File.AppendAllText(Path.Combine(folder, "sections-done.txt"), active[1] + Environment.NewLine);
                        }
                        else if (active[0] == "step")
                        {
                            checks.Add("FAIL step " + active[1] + ": " + reason);
                            File.AppendAllText(Path.Combine(folder, "steps-done.txt"), "FAIL " + active[1] + Environment.NewLine);
                        }
                        else { checks.Add("FAIL smoke recovery: " + reason); break; }
                        File.AppendAllText(Path.Combine(folder, "failure.txt"), checks[checks.Count - 1] + Environment.NewLine);
                        Flush(checks);
                    }
                    if (attempt == 99) checks.Add("FAIL smoke exceeded its recovery limit");
                }
            }
            catch (Exception error)
            {
                checks = Checks();
                checks.Add("FAIL smoke: " + error.Message);
                File.AppendAllText(Path.Combine(folder, "failure.txt"), error + Environment.NewLine);
            }
            if (options != null && options.MachineRam > 0) checks.Add(MachineLine(peak));
            bool failed = checks.Exists(IsFailure);
            checks.Add("TOTAL PASS " + checks.FindAll(delegate(string line) { return line.StartsWith("PASS ", StringComparison.Ordinal); }).Count
                + " / LIMIT " + checks.FindAll(delegate(string line) { return line.StartsWith("LIMIT ", StringComparison.Ordinal); }).Count
                + " / FAIL " + checks.FindAll(IsFailure).Count
                + " / SKIP " + checks.FindAll(delegate(string line) { return line.StartsWith("SKIP ", StringComparison.Ordinal); }).Count);
            Flush(checks);
            Begin("finished", failed ? "failed" : "passed", 0);
            return failed ? 1 : 0;
        }

        private static bool IsFailure(string line) { return line.StartsWith("FAIL ", StringComparison.Ordinal); }

        // Her own share of a weak PC: the worker and everything it started, at their peak, against an eighth of its RAM. She
        // peaked near 260 MB in November 2026, so going past 1 GB means something real grew.
        internal static string MachineLine(long peak)
        {
            long budget = options.MachineRam / 8;
            string cores = options.MachineThreads < Environment.ProcessorCount ? options.MachineThreads + " of this runner's " + Environment.ProcessorCount + " threads" : Environment.ProcessorCount + " threads";
            string said = string.Format(CultureInfo.InvariantCulture, "{0:0} MB of committed memory at her peak, under a {1:0.0} GB job cap on {2} (budget {3:0} MB)", peak / 1048576.0, options.MachineRam / 1073741824.0, cores, budget / 1048576.0);
            if (peak <= 0) return "FAIL weak PC lane: the job didn't report her peak memory";
            return peak > budget ? "FAIL weak PC lane: " + said : "PASS weak PC lane: " + said;
        }

        private static string[] ReadProgress(int process)
        {
            try
            {
                string[] lines;
                using (FileStream file = new FileStream(Path.Combine(folder, "progress.txt"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (StreamReader reader = new StreamReader(file)) lines = reader.ReadToEnd().Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
                if (lines.Length < 5 || lines[4] != process.ToString(CultureInfo.InvariantCulture)) return null;
                string[] parts = lines[3].Split('\t');
                return parts.Length == 4 ? parts : null;
            }
            catch (IOException) { return null; }
        }

        internal static string Quote(string value)
        {
            StringBuilder quoted = new StringBuilder("\"");
            int slashes = 0;
            foreach (char letter in value)
            {
                if (letter == '\\') { slashes++; continue; }
                quoted.Append('\\', letter == '"' ? slashes * 2 + 1 : slashes);
                quoted.Append(letter);
                slashes = 0;
            }
            quoted.Append('\\', slashes * 2);
            return quoted.Append('"').ToString();
        }
    }

    internal sealed class SmokeJob : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] private struct BasicLimits
        {
            internal long ProcessTime, JobTime;
            internal uint Flags;
            internal UIntPtr Minimum, Maximum;
            internal uint Processes;
            internal UIntPtr Affinity;
            internal uint Priority, Scheduling;
        }
        [StructLayout(LayoutKind.Sequential)] private struct Limits
        {
            internal BasicLimits Basic;
            internal ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes;
            internal UIntPtr ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetInformationJobObject(IntPtr job, int info, ref Limits limits, int size);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool TerminateJobObject(IntPtr job, uint code);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool QueryInformationJobObject(IntPtr job, int info, out Limits limits, int size, IntPtr returned);
        private IntPtr handle;
        // A memory cap holds the worker and its children to that much committed memory together, and fewer cores pins them to
        // the first ones, as on a smaller PC.
        internal SmokeJob(long memory = 0, int cores = 0)
        {
            handle = CreateJobObject(IntPtr.Zero, null);
            Limits limits = new Limits(); limits.Basic.Flags = 0x2000;
            if (memory > 0) { limits.Basic.Flags |= 0x200; limits.JobMemory = new UIntPtr((ulong)memory); }
            if (cores > 0 && cores < Math.Min(64, Environment.ProcessorCount)) { limits.Basic.Flags |= 0x10; limits.Basic.Affinity = new UIntPtr((1UL << cores) - 1); }
            if (handle == IntPtr.Zero || !SetInformationJobObject(handle, 9, ref limits, Marshal.SizeOf(typeof(Limits))))
            {
                Dispose();
                throw new System.ComponentModel.Win32Exception();
            }
        }
        internal void Assign(Process process)
        {
            if (!AssignProcessToJobObject(handle, process.Handle))
            {
                int error = Marshal.GetLastWin32Error();
                if (!process.HasExited) process.Kill();
                throw new System.ComponentModel.Win32Exception(error);
            }
        }
        internal void Stop() { if (!TerminateJobObject(handle, 99)) throw new System.ComponentModel.Win32Exception(); }
        internal long Peak
        {
            get
            {
                Limits limits;
                return QueryInformationJobObject(handle, 9, out limits, Marshal.SizeOf(typeof(Limits)), IntPtr.Zero) ? (long)limits.PeakJobMemory.ToUInt64() : 0;
            }
        }
        public void Dispose() { if (handle != IntPtr.Zero) { CloseHandle(handle); handle = IntPtr.Zero; } }
    }
}
