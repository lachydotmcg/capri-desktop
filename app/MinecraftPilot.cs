using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    internal enum MinecraftActionKind
    {
        None,
        StopAll,
        HoldMove,     // forward, back, left, right, sprint, sprint_jump, bridge
        StepMove,     // brief directional micro-step
        SneakToggle,  // on / off
        ShieldToggle, // on / off
        MineToggle,   // continuous LMB hold (optional + forward for strip mine)
        MineBlock,    // auto-stop LMB hold via crosshair pixel diff
        Turn,         // calibrated exact-degree yaw/pitch snap using options.txt sensitivity
        LevelView,    // exact snap straight down + 90 deg up
        Attack,       // LMB burst (1..5x)
        JumpCrit,     // timed Space + falling-edge LMB crit
        Place,        // RMB burst (1..5x)
        Eat,          // 1.75 s RMB hold
        Jump,         // Space tap(s)
        PillarUp,     // snap straight down + N x (jump + place under feet)
        WaterClutch,  // snap straight down + rapid RMB burst
        HotbarSlot,   // 1..9
        HotbarStep,   // +1 / -1 scroll
        KeyTap,       // inventory, offhand, drop, drop_stack, f5, f3, esc
        ChatSend      // open chat, type message, press Enter
    }

    internal sealed class MinecraftCommand
    {
        internal MinecraftActionKind Kind;
        internal string Direction; // "forward", "back", "left", "right", "sprint", "sprint_jump", "bridge", "strip_mine"
        internal bool Flag;
        internal double YawDeg;    // + right, - left
        internal double PitchDeg;  // + up, - down
        internal int Count = 1;
        internal int Slot;         // 1..9
        internal string Text;
        internal string Label;
    }

    internal sealed class MinecraftConfig
    {
        internal double MouseSensitivity = 0.5;
        internal bool InvertY;
        internal string Forward = "w";
        internal string Back = "s";
        internal string Left = "a";
        internal string Right = "d";
        internal string Jump = "space";
        internal string Sneak = "shift";
        internal string Sprint = "ctrl";
        internal string Inventory = "e";
        internal string Drop = "q";
        internal string SwapOffhand = "f";
        internal string Chat = "t";
        internal string Perspective = "f5";
        internal readonly string[] Hotbar = { "1", "2", "3", "4", "5", "6", "7", "8", "9" };

        // Exact Minecraft Java Edition MouseHandler.java formula:
        //   f = mouseSensitivity * 0.6 + 0.2
        //   degreesPerCount = f * f * f * 8.0 * 0.15 = 1.2 * f^3
        internal double DegreesPerCount
        {
            get
            {
                double clamped = Math.Max(0.0, Math.Min(1.0, MouseSensitivity));
                double f = clamped * 0.6 + 0.2;
                return Math.Max(0.005, f * f * f * 1.2);
            }
        }

        internal int CountsForDegrees(double degrees)
        {
            return (int)Math.Round(degrees / DegreesPerCount);
        }

        internal static MinecraftConfig Parse(string content)
        {
            MinecraftConfig cfg = new MinecraftConfig();
            if (string.IsNullOrEmpty(content)) return cfg;
            foreach (string raw in Regex.Split(content, "\r?\n"))
            {
                int sep = raw.IndexOf(':');
                if (sep <= 0) continue;
                string k = raw.Substring(0, sep).Trim();
                string v = raw.Substring(sep + 1).Trim();
                if (k == "mouseSensitivity")
                {
                    double sens;
                    if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out sens) && sens >= 0 && sens <= 2)
                        cfg.MouseSensitivity = sens;
                }
                else if (k == "invertYMouse") cfg.InvertY = string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
                else if (k == "key_key.forward") cfg.Forward = MapKey(v, cfg.Forward);
                else if (k == "key_key.back") cfg.Back = MapKey(v, cfg.Back);
                else if (k == "key_key.left") cfg.Left = MapKey(v, cfg.Left);
                else if (k == "key_key.right") cfg.Right = MapKey(v, cfg.Right);
                else if (k == "key_key.jump") cfg.Jump = MapKey(v, cfg.Jump);
                else if (k == "key_key.sneak") cfg.Sneak = MapKey(v, cfg.Sneak);
                else if (k == "key_key.sprint") cfg.Sprint = MapKey(v, cfg.Sprint);
                else if (k == "key_key.inventory") cfg.Inventory = MapKey(v, cfg.Inventory);
                else if (k == "key_key.drop") cfg.Drop = MapKey(v, cfg.Drop);
                else if (k == "key_key.swapOffhand") cfg.SwapOffhand = MapKey(v, cfg.SwapOffhand);
                else if (k == "key_key.chat") cfg.Chat = MapKey(v, cfg.Chat);
                else if (k == "key_key.togglePerspective") cfg.Perspective = MapKey(v, cfg.Perspective);
                else if (k.StartsWith("key_key.hotbar.", StringComparison.Ordinal))
                {
                    int idx;
                    if (int.TryParse(k.Substring("key_key.hotbar.".Length), NumberStyles.None, CultureInfo.InvariantCulture, out idx) && idx >= 1 && idx <= 9)
                        cfg.Hotbar[idx - 1] = MapKey(v, cfg.Hotbar[idx - 1]);
                }
            }
            return cfg;
        }

        internal static string MapKey(string mcKey, string fallback)
        {
            if (string.IsNullOrEmpty(mcKey) || !mcKey.StartsWith("key.keyboard.", StringComparison.OrdinalIgnoreCase)) return fallback;
            string part = mcKey.Substring("key.keyboard.".Length).ToLowerInvariant();
            if (part == "unknown") return fallback;
            if (part == "left.shift" || part == "right.shift") return "shift";
            if (part == "left.control" || part == "right.control") return "ctrl";
            if (part == "left.alt" || part == "right.alt") return "alt";
            if (part == "space" || part == "tab" || part == "escape" || part == "enter" || part == "slash") return part;
            if (part.Length == 1 && ((part[0] >= 'a' && part[0] <= 'z') || (part[0] >= '0' && part[0] <= '9'))) return part;
            if (Regex.IsMatch(part, @"^f\d{1,2}$")) return part;
            return fallback;
        }
    }

    // Lightweight local Minecraft game-state telemetry (~2-35 ms, zero mods required):
    // - Bottom HUD pixel probe (hearts, hunger, air/underwater, lava/fire, dark cave, damage flash)
    // - Live .minecraft/logs/latest.log tail (chat, deaths, advancements)
    // - Optional F3 debug overlay OCR (XYZ, Facing yaw/pitch, Biome, Targeted Block)
    internal sealed class MinecraftTelemetry
    {
        internal int Hearts = -1;       // 0..10 estimated from bottom-left crimson HUD strip (-1 if unreadable)
        internal int Hunger = -1;       // 0..10 estimated from bottom-right amber HUD strip (-1 if unreadable)
        internal bool Underwater;
        internal bool LavaNear;
        internal bool DarkCave;
        internal bool HurtNow;
        internal string Xyz;
        internal string Facing;
        internal string Biome;
        internal string TargetedBlock;
        internal readonly List<string> RecentLog = new List<string>();
        internal string ActiveHolds;
        internal double CaptureMs;

        internal string FormatForBrain()
        {
            StringBuilder sb = new StringBuilder(512);
            sb.Append("Game: Minecraft Java Edition\n");
            if (!string.IsNullOrEmpty(ActiveHolds)) sb.Append("Active held keys: ").Append(ActiveHolds).Append('\n');
            if (Hearts >= 0) sb.Append("Estimated health: ").Append(Hearts).Append("/10 hearts\n");
            if (Hunger >= 0) sb.Append("Estimated hunger: ").Append(Hunger).Append("/10 shanks\n");
            List<string> hazards = new List<string>();
            if (HurtNow) hazards.Add("TAKING DAMAGE");
            if (LavaNear) hazards.Add("LAVA/FIRE VISIBLE");
            if (Underwater) hazards.Add("UNDERWATER");
            if (DarkCave) hazards.Add("DARK CAVE/NIGHT");
            sb.Append("Hazards: ").Append(hazards.Count > 0 ? string.Join(", ", hazards.ToArray()) : "none").Append('\n');
            if (!string.IsNullOrEmpty(Xyz)) sb.Append("XYZ: ").Append(Xyz).Append('\n');
            if (!string.IsNullOrEmpty(Facing)) sb.Append("Facing: ").Append(Facing).Append('\n');
            if (!string.IsNullOrEmpty(Biome)) sb.Append("Biome: ").Append(Biome).Append('\n');
            if (!string.IsNullOrEmpty(TargetedBlock)) sb.Append("Targeted block: ").Append(TargetedBlock).Append('\n');
            if (RecentLog.Count > 0)
            {
                sb.Append("Recent game log:\n");
                for (int i = 0; i < RecentLog.Count; i++) sb.Append("- ").Append(RecentLog[i]).Append('\n');
            }
            return sb.ToString();
        }

        internal static MinecraftTelemetry Capture(Sight sight, string minecraftDir = null, Bitmap suppliedFrame = null)
        {
            Stopwatch sw = Stopwatch.StartNew();
            MinecraftTelemetry t = new MinecraftTelemetry
            {
                HurtNow = Computer.Flinched,
                ActiveHolds = MinecraftPilot.ActiveBadges
            };

            string mcDir = minecraftDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");
            ReadLatestLog(Path.Combine(Path.Combine(mcDir, "logs"), "latest.log"), t.RecentLog);

            Bitmap owned = null;
            Bitmap frame = suppliedFrame;
            try
            {
                if (frame == null && sight != null && sight.Bounds.Width >= 320 && sight.Bounds.Height >= 200)
                {
                    try { owned = Companion.Grab(sight.Bounds); frame = owned; } catch (Exception) { }
                }
                if (frame != null)
                {
                    ProbePixels(frame, t);
                    ProbeF3Overlay(frame, t);
                }
            }
            finally
            {
                if (owned != null) owned.Dispose();
            }
            sw.Stop();
            t.CaptureMs = sw.Elapsed.TotalMilliseconds;
            return t;
        }

        internal static void ReadLatestLog(string logPath, List<string> into)
        {
            if (into == null || string.IsNullOrEmpty(logPath) || !File.Exists(logPath)) return;
            try
            {
                using (FileStream fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    long len = fs.Length;
                    long start = Math.Max(0, len - 6144);
                    fs.Seek(start, SeekOrigin.Begin);
                    using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        string tail = sr.ReadToEnd();
                        string[] lines = Regex.Split(tail, "\r?\n");
                        for (int i = lines.Length - 1; i >= 0 && into.Count < 4; i--)
                        {
                            string line = lines[i].Trim();
                            if (line.Length == 0) continue;
                            Match chat = Regex.Match(line, @"\[CHAT\]\s*(.+)$");
                            if (chat.Success) { into.Insert(0, chat.Groups[1].Value.Trim()); continue; }
                            if (line.IndexOf("was slain", StringComparison.OrdinalIgnoreCase) >= 0
                                || line.IndexOf("fell from", StringComparison.OrdinalIgnoreCase) >= 0
                                || line.IndexOf("blew up", StringComparison.OrdinalIgnoreCase) >= 0
                                || line.IndexOf("tried to swim in lava", StringComparison.OrdinalIgnoreCase) >= 0
                                || line.IndexOf("has made the advancement", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                int idx = line.IndexOf("]: ", StringComparison.Ordinal);
                                into.Insert(0, idx > 0 ? line.Substring(idx + 3).Trim() : line);
                            }
                        }
                    }
                }
            }
            catch (Exception) { }
        }

        // Fast ~2 ms LockBits scan of the Minecraft window:
        // - Bottom HUD bar (hearts red, hunger amber, air cyan)
        // - Centre/lower scene (lava orange-red, underwater blue tint, dark cave luminance)
        internal static void ProbePixels(Bitmap frame, MinecraftTelemetry t)
        {
            if (frame == null || frame.Width < 160 || frame.Height < 120) return;
            int w = frame.Width, h = frame.Height;
            BitmapData data = frame.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                int hudTop = Math.Max(0, h - (int)(h * 0.16));
                int hudBot = Math.Max(hudTop + 1, h - (int)(h * 0.05));
                int midX = w / 2;
                int halfBar = Math.Max(60, Math.Min(w / 3, (int)(h * 0.28)));
                int heartLeft = Math.Max(0, midX - halfBar);
                int heartRight = Math.Max(heartLeft + 10, midX - 8);
                int hungerLeft = Math.Min(w - 10, midX + 8);
                int hungerRight = Math.Min(w, midX + halfBar);

                int[] heartBins = new int[10];
                int[] hungerBins = new int[10];
                int airCyan = 0;
                byte[] rowBuf = new byte[stride];

                for (int y = hudTop; y < hudBot; y += 2)
                {
                    Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * stride), rowBuf, 0, stride);
                    for (int x = heartLeft; x < heartRight; x += 2)
                    {
                        int off = x * 4;
                        int b = rowBuf[off], g = rowBuf[off + 1], r = rowBuf[off + 2];
                        if (r > 175 && g < 55 && b < 55)
                        {
                            int bin = Math.Min(9, (x - heartLeft) * 10 / Math.Max(1, heartRight - heartLeft));
                            heartBins[bin]++;
                        }
                    }
                    for (int x = hungerLeft; x < hungerRight; x += 2)
                    {
                        int off = x * 4;
                        int b = rowBuf[off], g = rowBuf[off + 1], r = rowBuf[off + 2];
                        if (r > 130 && g > 65 && g < 155 && b < 70 && r > g + 25)
                        {
                            int bin = Math.Min(9, (x - hungerLeft) * 10 / Math.Max(1, hungerRight - hungerLeft));
                            hungerBins[bin]++;
                        }
                        if (b > 170 && g > 140 && r < 95) airCyan++;
                    }
                }

                int hearts = 0, hunger = 0;
                for (int i = 0; i < 10; i++)
                {
                    if (heartBins[i] >= 3) hearts++;
                    if (hungerBins[i] >= 3) hunger++;
                }
                if (hearts > 0) t.Hearts = hearts;
                if (hunger > 0) t.Hunger = hunger;

                // Scene hazard scan (coarse 16px grid over middle 70% of frame: < 0.5 ms).
                int samples = 0, lavaPx = 0, bluePx = 0;
                long lumSum = 0;
                int yStart = h / 6, yEnd = h * 5 / 6;
                int xStart = w / 6, xEnd = w * 5 / 6;
                int stepY = Math.Max(8, (yEnd - yStart) / 24);
                int stepX = Math.Max(8, (xEnd - xStart) / 32);
                for (int y = yStart; y < yEnd; y += stepY)
                {
                    Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * stride), rowBuf, 0, stride);
                    for (int x = xStart; x < xEnd; x += stepX)
                    {
                        int off = x * 4;
                        int b = rowBuf[off], g = rowBuf[off + 1], r = rowBuf[off + 2];
                        lumSum += (r * 3 + g * 6 + b) / 10;
                        if (r > 205 && g > 75 && g < 170 && b < 45) lavaPx++;
                        if (b > 110 && b > r + 40 && g > r + 15) bluePx++;
                        samples++;
                    }
                }
                if (samples > 0)
                {
                    double meanLum = (double)lumSum / samples;
                    t.DarkCave = meanLum < 36.0;
                    t.LavaNear = lavaPx > samples * 0.08;
                    t.Underwater = airCyan >= 10 || (bluePx > samples * 0.55 && meanLum < 120);
                }
            }
            finally
            {
                frame.UnlockBits(data);
            }
        }

        // Fast F3 debug text detector + local Windows OCR (~25 ms ONLY when F3 text is actually open, 0 ms when off).
        internal static void ProbeF3Overlay(Bitmap frame, MinecraftTelemetry t)
        {
            if (frame == null || !Ocr.Ready || frame.Width < 400 || frame.Height < 260) return;
            // Quick check: Minecraft F3 draws crisp bright-white text over semi-transparent dark grey strips in top-left.
            int probeW = Math.Min(frame.Width / 2, 520);
            int probeH = Math.Min(frame.Height / 2, 300);
            int whiteText = 0;
            for (int y = 8; y < Math.Min(70, probeH); y += 3)
                for (int x = 8; x < Math.Min(200, probeW); x += 4)
                {
                    Color c = frame.GetPixel(x, y);
                    if (c.R > 215 && c.G > 215 && c.B > 215) whiteText++;
                }
            if (whiteText < 18) return;

            try
            {
                using (Bitmap leftCrop = frame.Clone(new Rectangle(0, 0, probeW, probeH), PixelFormat.Format32bppArgb))
                {
                    List<string> lines = Ocr.Lines(leftCrop, 1, 120);
                    ParseF3Lines(lines, t);
                }
                // Targeted Block lives on the right half of F3 screen.
                int rightW = Math.Min(frame.Width / 2, 460);
                int rightY = frame.Height / 5;
                int rightH = Math.Min(frame.Height - rightY, 300);
                if (t.Xyz != null && rightW > 120 && rightH > 80)
                {
                    using (Bitmap rightCrop = frame.Clone(new Rectangle(frame.Width - rightW, rightY, rightW, rightH), PixelFormat.Format32bppArgb))
                    {
                        List<string> rightLines = Ocr.Lines(rightCrop, 1, 100);
                        ParseF3Lines(rightLines, t);
                    }
                }
            }
            catch (Exception) { }
        }

        internal static void ParseF3Lines(IList<string> lines, MinecraftTelemetry t)
        {
            if (lines == null || t == null) return;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = (lines[i] ?? "").Trim();
                if (line.Length == 0) continue;
                Match xyz = Regex.Match(line, @"\bXYZ:\s*([-+]?\d+(?:\.\d+)?)\s*/\s*([-+]?\d+(?:\.\d+)?)\s*/\s*([-+]?\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
                if (xyz.Success) t.Xyz = xyz.Groups[1].Value + " / " + xyz.Groups[2].Value + " / " + xyz.Groups[3].Value;
                Match facing = Regex.Match(line, @"\bFacing:\s*(north|south|east|west)[^\n]*", RegexOptions.IgnoreCase);
                if (facing.Success) t.Facing = facing.Value.Substring("Facing:".Length).Trim();
                Match biome = Regex.Match(line, @"\bBiome:\s*([a-z0-9_:-]+)", RegexOptions.IgnoreCase);
                if (biome.Success) t.Biome = biome.Groups[1].Value;
                Match target = Regex.Match(line, @"\b(minecraft:[a-z0-9_]+)\b", RegexOptions.IgnoreCase);
                if (target.Success && !line.StartsWith("Biome:", StringComparison.OrdinalIgnoreCase))
                    t.TargetedBlock = target.Groups[1].Value;
            }
        }
    }

    internal static partial class Computer
    {
        internal static void MinecraftTurnCounts(int dx, int dy) { Turn(dx, dy); }
        internal static void MinecraftHoldKey(string keyName, bool down)
        {
            short[] codes;
            if (!Modifiers(keyName, out codes) || codes.Length == 0) return;
            Hold(codes, down);
        }
        internal static void MinecraftTapKey(string keyName, int holdMs = 55)
        {
            short[] codes;
            if (!Modifiers(keyName, out codes) || codes.Length == 0) return;
            Hold(codes, true);
            try { Thread.Sleep(Math.Max(15, holdMs)); }
            finally { Hold(codes, false); }
        }
        internal static void MinecraftMouseButton(string button, bool down)
        {
            int flag = button == "right" ? (down ? 0x0008 : 0x0010)
                : button == "middle" ? (down ? 0x0020 : 0x0040)
                : (down ? 0x0002 : 0x0004);
            Mouse(flag, 0);
        }
        internal static void MinecraftWheel(int notches) { Wheel(notches); }
        internal static void MinecraftTypeChat(string chatKey, string text)
        {
            MinecraftTapKey(chatKey, 45);
            Thread.Sleep(70);
            Write(text ?? "");
            Thread.Sleep(35);
            MinecraftTapKey("enter", 45);
        }
    }

    // Hands-free xQc-speed Minecraft Java Edition pilot:
    // - Reads exact options.txt sensitivity & keybinds (zero 360-spin calibration lag!)
    // - Runs continuous toggleable holds (forward/sprint/sprint-jump/back/strafe/sneak/shield/mine/bridge)
    //   with 40 ms foreground/Esc watchdog so keys NEVER get stuck.
    // - Executes instant zero-LLM voice reflexes (~15-80 ms) + local Nemotron 3.5 Decision 8B tactical steps.
    internal static class MinecraftPilot
    {
        private static readonly object stateGate = new object();
        private static readonly object cfgGate = new object();
        private static MinecraftConfig cachedCfg;
        private static DateTime cachedWrite;
        private static string cachedPath;

        private static bool holdForward, holdBack, holdLeft, holdRight, holdSprint, holdSneak, holdSprintJump, holdMine, holdShield, holdBridge;
        private static IntPtr holdWindow;
        private static long holdStartedTick;
        private static Thread watchdog;

        // Testable hooks so deterministic smoke tests run without moving the real cursor or sending Win32 input.
        internal static Func<IntPtr> FrontWindowFunc = delegate { return Hands.Foreground(); };
        internal static Func<IntPtr, string> WindowTitleFunc = ReadWindowTitle;
        internal static Func<IntPtr, string> WindowProgramFunc = ReadWindowProgram;
        internal static Action<int, int> TurnCountsFunc = Computer.MinecraftTurnCounts;
        internal static Action<string, bool> HoldKeyFunc = Computer.MinecraftHoldKey;
        internal static Action<string, int> TapKeyFunc = Computer.MinecraftTapKey;
        internal static Action<string, bool> MouseButtonFunc = Computer.MinecraftMouseButton;
        internal static Action<int> WheelFunc = Computer.MinecraftWheel;
        internal static Action<string, string> ChatTypeFunc = Computer.MinecraftTypeChat;
        internal static Func<string, string, string, string, Sight, string> MouseHoldFunc = Computer.MouseHold;
        internal static Func<string> OptionsPathFunc = DefaultOptionsPath;

        private static string DefaultOptionsPath()
        {
            return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft"), "options.txt");
        }

        private static string ReadWindowTitle(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return "";
            Sight s = Computer.Glimpse();
            return s != null && s.Window == hwnd ? (s.Title ?? "") : "";
        }

        private static string ReadWindowProgram(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return "";
            Sight s = Computer.Glimpse();
            return s != null && s.Window == hwnd ? (s.Program ?? "") : "";
        }

        internal static MinecraftConfig LoadConfig()
        {
            string path = OptionsPathFunc();
            lock (cfgGate)
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return cachedCfg ?? new MinecraftConfig();
                DateTime stamp = File.GetLastWriteTimeUtc(path);
                if (cachedCfg != null && cachedPath == path && stamp == cachedWrite) return cachedCfg;
                try
                {
                    cachedCfg = MinecraftConfig.Parse(File.ReadAllText(path));
                    cachedPath = path;
                    cachedWrite = stamp;
                }
                catch (Exception)
                {
                    if (cachedCfg == null) cachedCfg = new MinecraftConfig();
                }
                return cachedCfg;
            }
        }

        internal static bool IsMinecraftWindow(string program, string title)
        {
            string p = (program ?? "").Trim();
            string t = (title ?? "").Trim();
            if (Regex.IsMatch(p, @"minecraftlauncher", RegexOptions.IgnoreCase) || Regex.IsMatch(t, @"^Minecraft Launcher\b", RegexOptions.IgnoreCase))
                return false;
            if (Regex.IsMatch(p, @"^(?:javaw?|minecraft\.windows)(?:\.exe)?$", RegexOptions.IgnoreCase)
                && (t.IndexOf("minecraft", StringComparison.OrdinalIgnoreCase) >= 0 || Regex.IsMatch(p, @"minecraft\.windows", RegexOptions.IgnoreCase)))
                return true;
            return Regex.IsMatch(t, @"^Minecraft\b|\bMinecraft\s+\d+\.\d+", RegexOptions.IgnoreCase);
        }

        internal static bool IsMinecraftFront(out Sight sight)
        {
            sight = null;
            IntPtr front = FrontWindowFunc();
            if (front == IntPtr.Zero) return false;
            string prog = WindowProgramFunc(front);
            string title = WindowTitleFunc(front);
            if (!IsMinecraftWindow(prog, title)) return false;
            Rectangle bounds = Native.WindowBounds(front);
            sight = new Sight { Window = front, Program = prog, Title = title, Bounds = bounds };
            return true;
        }

        internal static bool AnyHoldActive
        {
            get
            {
                lock (stateGate)
                    return holdForward || holdBack || holdLeft || holdRight || holdSprint || holdSneak || holdSprintJump || holdMine || holdShield || holdBridge;
            }
        }

        internal static string ActiveBadges
        {
            get
            {
                lock (stateGate)
                {
                    List<string> tags = new List<string>();
                    if (holdBridge) tags.Add("BRIDGE");
                    else if (holdSprintJump) tags.Add("SPRINT JUMP");
                    else if (holdSprint && holdForward) tags.Add("SPRINT");
                    else if (holdForward) tags.Add("WALK");
                    if (holdBack && !holdBridge) tags.Add("BACK");
                    if (holdLeft) tags.Add("LEFT");
                    if (holdRight) tags.Add("RIGHT");
                    if (holdSneak && !holdBridge) tags.Add("SNEAK");
                    if (holdShield) tags.Add("SHIELD");
                    if (holdMine) tags.Add("MINING");
                    return string.Join(" · ", tags.ToArray());
                }
            }
        }

        internal static void ReleaseAll()
        {
            MinecraftConfig cfg = LoadConfig();
            bool f, b, l, r, sp, sn, m, sh;
            lock (stateGate)
            {
                f = holdForward; b = holdBack; l = holdLeft; r = holdRight;
                sp = holdSprint; sn = holdSneak; m = holdMine; sh = holdShield;
                holdForward = holdBack = holdLeft = holdRight = holdSprint = holdSneak = holdSprintJump = holdMine = holdShield = holdBridge = false;
                holdWindow = IntPtr.Zero;
            }
            if (m) SafeMouse("left", false);
            if (sh) SafeMouse("right", false);
            if (f) SafeHold(cfg.Forward, false);
            if (b) SafeHold(cfg.Back, false);
            if (l) SafeHold(cfg.Left, false);
            if (r) SafeHold(cfg.Right, false);
            if (sp) SafeHold(cfg.Sprint, false);
            if (sn) SafeHold(cfg.Sneak, false);
            SpeedrunHud.SetActiveState("");
        }

        private static void SafeHold(string key, bool down) { try { HoldKeyFunc(key, down); } catch (Exception) { } }
        private static void SafeMouse(string btn, bool down) { try { MouseButtonFunc(btn, down); } catch (Exception) { } }

        private static void EnsureWatchdog()
        {
            lock (stateGate)
            {
                holdStartedTick = Stopwatch.GetTimestamp();
                if (watchdog != null && watchdog.IsAlive) return;
                watchdog = new Thread(WatchLoop) { IsBackground = true, Name = "Capri Minecraft pilot" };
                watchdog.Start();
            }
        }

        private static void WatchLoop()
        {
            long lastJump = 0, lastBridge = 0;
            while (true)
            {
                Thread.Sleep(40);
                bool active, sj, br;
                IntPtr win;
                long started;
                lock (stateGate)
                {
                    active = holdForward || holdBack || holdLeft || holdRight || holdSprint || holdSneak || holdSprintJump || holdMine || holdShield || holdBridge;
                    sj = holdSprintJump;
                    br = holdBridge;
                    win = holdWindow;
                    started = holdStartedTick;
                }
                if (!active) return;

                long now = Stopwatch.GetTimestamp();
                double elapsedSec = (double)(now - started) / Stopwatch.Frequency;
                IntPtr curFront = FrontWindowFunc();
                if (Computer.Interrupted || elapsedSec > 60.0 || (win != IntPtr.Zero && curFront != win))
                {
                    ReleaseAll();
                    return;
                }

                if (sj && (double)(now - lastJump) / Stopwatch.Frequency >= 0.46)
                {
                    lastJump = now;
                    MinecraftConfig cfg = LoadConfig();
                    try { TapKeyFunc(cfg.Jump, 55); } catch (Exception) { }
                }
                if (br && (double)(now - lastBridge) / Stopwatch.Frequency >= 0.18)
                {
                    lastBridge = now;
                    SafeMouse("right", true);
                    Thread.Sleep(18);
                    SafeMouse("right", false);
                }
            }
        }

        // Zero-LLM rapid voice command parser for hands-free Minecraft gameplay.
        internal static MinecraftCommand TryCommand(string text)
        {
            string clean = RapidVoice.CleanUtterance(text);
            if (clean.Length == 0) return null;
            string low = clean.ToLowerInvariant();

            // 1. Emergency stop / freeze (0 ms kill-switch)
            if (Regex.IsMatch(low, @"^(?:stop|halt|freeze|whoa|woah|cancel|let go|hands off|stop everything|stop moving|stop running|stop walking)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.StopAll, Label = "Stop all" };

            // 2. Chat sending ("say gg boys", "say in chat hello", "chat gg")
            Match chat = Regex.Match(clean, @"^(?:say\s+in\s+chat|type\s+in\s+chat|in\s+chat\s+say|chat|say)\s+(.+)$", RegexOptions.IgnoreCase);
            if (chat.Success && chat.Groups[1].Value.Trim().Length > 0)
                return new MinecraftCommand { Kind = MinecraftActionKind.ChatSend, Text = chat.Groups[1].Value.Trim(), Label = "Chat" };

            if (low.Length > 52) return null;

            // 3. Continuous movement & agility holds
            if (Regex.IsMatch(low, @"^(?:sprint\s+jump|run\s+and\s+jump|jump\s+run|bunny\s*hop|bhop|sprint\s+jump\s+forward)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.HoldMove, Direction = "sprint_jump", Label = "Sprint jump" };
            if (Regex.IsMatch(low, @"^(?:sprint|run|run\s+forward|sprint\s+forward|go\s+fast|run\s+run(?:\s+run)?|go\s+go(?:\s+go)?)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.HoldMove, Direction = "sprint", Label = "Sprint forward" };
            if (Regex.IsMatch(low, @"^(?:forward|go|go\s+forward|walk|walk\s+forward|move\s+forward)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.HoldMove, Direction = "forward", Label = "Walk forward" };
            if (Regex.IsMatch(low, @"^(?:back|back\s+up|go\s+back|walk\s+back|move\s+back|retreat|back\s+back)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.HoldMove, Direction = "back", Label = "Walk back" };
            if (Regex.IsMatch(low, @"^(?:strafe\s+left|go\s+left|walk\s+left|move\s+left)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.HoldMove, Direction = "left", Label = "Strafe left" };
            if (Regex.IsMatch(low, @"^(?:strafe\s+right|go\s+right|walk\s+right|move\s+right)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.HoldMove, Direction = "right", Label = "Strafe right" };
            if (Regex.IsMatch(low, @"^(?:speed\s*bridge|bridge|bridge\s+back|start\s+bridging)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.HoldMove, Direction = "bridge", Label = "Speed bridge" };

            // Brief micro-steps / dodges
            Match step = Regex.Match(low, @"^(?:step|nudge|dodge|tap)\s+(forward|back|left|right)$");
            if (step.Success)
                return new MinecraftCommand { Kind = MinecraftActionKind.StepMove, Direction = step.Groups[1].Value, Label = "Step " + step.Groups[1].Value };

            // Sneak / Shield toggles
            if (Regex.IsMatch(low, @"^(?:crouch|sneak|shift|hold\s+shift|hold\s+sneak|crouch\s+down)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.SneakToggle, Flag = true, Label = "Sneak ON" };
            if (Regex.IsMatch(low, @"^(?:stand|stand\s+up|uncrouch|unsneak|stop\s+crouching|stop\s+sneaking|let\s+go\s+of\s+shift)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.SneakToggle, Flag = false, Label = "Sneak OFF" };
            if (Regex.IsMatch(low, @"^(?:shield|block|raise\s+shield|hold\s+shield|shield\s+up)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.ShieldToggle, Flag = true, Label = "Shield UP" };
            if (Regex.IsMatch(low, @"^(?:drop\s+shield|lower\s+shield|stop\s+blocking|unshield)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.ShieldToggle, Flag = false, Label = "Shield DOWN" };

            // 4. Exact calibrated camera turns (with explicit degree support!)
            if (Regex.IsMatch(low, @"^(?:turn\s+around|180|one\s+eighty|behind|behind\s+you|spin\s+around|flip\s+around)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Turn, YawDeg = 180, Label = "Turn 180°" };
            if (Regex.IsMatch(low, @"^(?:level|level\s+out|look\s+straight|horizon|center|centre|look\s+ahead)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.LevelView, Label = "Level view" };

            Match degTurn = Regex.Match(low, @"^(?:look|turn)\s+(left|right|up|down)\s+(\d{1,3})(?:\s*deg(?:rees?)?)?$");
            if (degTurn.Success)
            {
                double deg = Math.Max(5, Math.Min(180, double.Parse(degTurn.Groups[2].Value, CultureInfo.InvariantCulture)));
                string dir = degTurn.Groups[1].Value;
                return new MinecraftCommand
                {
                    Kind = MinecraftActionKind.Turn,
                    YawDeg = dir == "right" ? deg : dir == "left" ? -deg : 0,
                    PitchDeg = dir == "up" ? deg : dir == "down" ? -deg : 0,
                    Label = "Look " + dir + " " + ((int)deg).ToString(CultureInfo.InvariantCulture) + "°"
                };
            }

            if (Regex.IsMatch(low, @"^(?:hard\s+left|sharp\s+left|left\s+90|turn\s+hard\s+left)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Turn, YawDeg = -90, Label = "Look left 90°" };
            if (Regex.IsMatch(low, @"^(?:hard\s+right|sharp\s+right|right\s+90|turn\s+hard\s+right)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Turn, YawDeg = 90, Label = "Look right 90°" };
            if (Regex.IsMatch(low, @"^(?:tiny\s+left|little\s+left|slightly\s+left|bit\s+left)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Turn, YawDeg = -15, Label = "Look left 15°" };
            if (Regex.IsMatch(low, @"^(?:tiny\s+right|little\s+right|slightly\s+right|bit\s+right)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Turn, YawDeg = 15, Label = "Look right 15°" };
            if (Regex.IsMatch(low, @"^(?:look\s+left|turn\s+left|left)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Turn, YawDeg = -45, Label = "Look left 45°" };
            if (Regex.IsMatch(low, @"^(?:look\s+right|turn\s+right|right)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Turn, YawDeg = 45, Label = "Look right 45°" };
            if (Regex.IsMatch(low, @"^(?:look\s+straight\s+down|straight\s+down|look\s+at\s+feet|feet)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Turn, PitchDeg = -90, Label = "Look straight down" };
            if (Regex.IsMatch(low, @"^(?:look\s+straight\s+up|straight\s+up|look\s+at\s+sky)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Turn, PitchDeg = 90, Label = "Look straight up" };
            if (Regex.IsMatch(low, @"^(?:tiny\s+up|little\s+up|slightly\s+up)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Turn, PitchDeg = 15, Label = "Look up 15°" };
            if (Regex.IsMatch(low, @"^(?:tiny\s+down|little\s+down|slightly\s+down)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Turn, PitchDeg = -15, Label = "Look down 15°" };
            if (Regex.IsMatch(low, @"^(?:look\s+up|up)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Turn, PitchDeg = 30, Label = "Look up 30°" };
            if (Regex.IsMatch(low, @"^(?:look\s+down|down)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Turn, PitchDeg = -30, Label = "Look down 30°" };

            // 5. Combat, Mining, Building & Clutch Combos
            if (Regex.IsMatch(low, @"^(?:crit|crit\s+him|crit\s+it|jump\s+crit|critical|crit\s+hit)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.JumpCrit, Label = "Jump crit" };

            if (Regex.IsMatch(low, @"^(?:(?:hit|attack|swing|smack|punch|kill|bang|boom|click)(?:\s+(?:him|it|them|that|here))?[\s,]*){1,5}$"))
            {
                int hits = Math.Max(1, Math.Min(5, Regex.Matches(low, @"\b(?:hit|attack|swing|smack|punch|kill|bang|boom|click)\b").Count));
                return new MinecraftCommand { Kind = MinecraftActionKind.Attack, Count = hits, Label = hits > 1 ? "Attack x" + hits : "Attack" };
            }

            if (Regex.IsMatch(low, @"^(?:strip\s+mine|dig\s+forward|mine\s+forward)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.MineToggle, Flag = true, Direction = "strip_mine", Label = "Strip mine" };
            if (Regex.IsMatch(low, @"^(?:keep\s+mining|hold\s+mine|keep\s+digging|auto\s+mine)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.MineToggle, Flag = true, Label = "Hold mine" };
            if (Regex.IsMatch(low, @"^(?:mine|mine\s+this|mine\s+it|break|break\s+this|break\s+it|dig|dig\s+this|chop|chop\s+this|chop\s+it)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.MineBlock, Label = "Mine block" };

            if (Regex.IsMatch(low, @"^(?:water|water\s+bucket|mlg|clutch|mlg\s+water|bucket\s+clutch)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.WaterClutch, Label = "MLG water clutch" };

            Match pillar = Regex.Match(low, @"^(?:pillar|pillar\s+up|tower|tower\s+up|build\s+up)(?:\s+(once|twice|two|three|four|five|[1-5]))?$");
            if (pillar.Success)
            {
                int n = ParseSmallCount(pillar.Groups[1].Value, 2);
                return new MinecraftCommand { Kind = MinecraftActionKind.PillarUp, Count = n, Label = "Pillar up x" + n };
            }

            if (Regex.IsMatch(low, @"^(?:(?:place|use|build|right\s+click)(?:\s+(?:block|it|this|here))?[\s,]*){1,5}$"))
            {
                int uses = Math.Max(1, Math.Min(5, Regex.Matches(low, @"\b(?:place|use|build|right\s+click)\b").Count));
                return new MinecraftCommand { Kind = MinecraftActionKind.Place, Count = uses, Label = uses > 1 ? "Place x" + uses : "Place / use" };
            }

            if (Regex.IsMatch(low, @"^(?:eat|eat\s+food|heal|eat\s+up)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.Eat, Label = "Eat food" };

            if (Regex.IsMatch(low, @"^(?:(?:jump|hop)[\s,]*){1,4}$"))
            {
                int jumps = Math.Max(1, Math.Min(4, Regex.Matches(low, @"\b(?:jump|hop)\b").Count));
                return new MinecraftCommand { Kind = MinecraftActionKind.Jump, Count = jumps, Label = jumps > 1 ? "Jump x" + jumps : "Jump" };
            }

            // 6. Hotbar slots & utility keys
            Match slot = Regex.Match(low, @"^(?:slot|hotbar|switch\s+to(?:\s+slot)?|equip(?:\s+slot)?|item)?\s*([1-9]|one|two|three|four|five|six|seven|eight|nine)$");
            if (slot.Success)
            {
                int num = ParseSlot(slot.Groups[1].Value);
                if (num >= 1 && num <= 9)
                    return new MinecraftCommand { Kind = MinecraftActionKind.HotbarSlot, Slot = num, Label = "Slot " + num };
            }
            if (Regex.IsMatch(low, @"^(?:next\s+slot|next\s+item|scroll\s+right)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.HotbarStep, Count = -1, Label = "Next slot" };
            if (Regex.IsMatch(low, @"^(?:prev(?:ious)?\s+slot|prev(?:ious)?\s+item|last\s+slot|scroll\s+left)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.HotbarStep, Count = 1, Label = "Previous slot" };

            if (Regex.IsMatch(low, @"^(?:inventory|open\s+inventory|close\s+inventory|bag)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.KeyTap, Text = "inventory", Label = "Inventory" };
            if (Regex.IsMatch(low, @"^(?:offhand|swap|swap\s+hand|swap\s+hands|switch\s+hand)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.KeyTap, Text = "offhand", Label = "Swap offhand" };
            if (Regex.IsMatch(low, @"^(?:drop\s+stack|drop\s+all)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.KeyTap, Text = "drop_stack", Label = "Drop stack" };
            if (Regex.IsMatch(low, @"^(?:drop|drop\s+it|drop\s+item|throw\s+it)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.KeyTap, Text = "drop", Label = "Drop item" };
            if (Regex.IsMatch(low, @"^(?:third\s+person|f5|camera\s+view|perspective)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.KeyTap, Text = "perspective", Label = "Toggle F5" };
            if (Regex.IsMatch(low, @"^(?:f3|debug|coordinates|coords|show\s+coords)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.KeyTap, Text = "f3", Label = "Toggle F3" };
            if (Regex.IsMatch(low, @"^(?:pause|escape|esc|menu)$"))
                return new MinecraftCommand { Kind = MinecraftActionKind.KeyTap, Text = "escape", Label = "Pause / Esc" };

            return null;
        }

        private static int ParseSmallCount(string token, int fallback)
        {
            switch ((token ?? "").ToLowerInvariant())
            {
                case "once": case "1": return 1;
                case "twice": case "two": case "2": return 2;
                case "three": case "3": return 3;
                case "four": case "4": return 4;
                case "five": case "5": return 5;
                default: return fallback;
            }
        }

        private static int ParseSlot(string token)
        {
            switch ((token ?? "").ToLowerInvariant())
            {
                case "1": case "one": return 1;
                case "2": case "two": return 2;
                case "3": case "three": return 3;
                case "4": case "four": return 4;
                case "5": case "five": return 5;
                case "6": case "six": return 6;
                case "7": case "seven": return 7;
                case "8": case "eight": return 8;
                case "9": case "nine": return 9;
                default: return 0;
            }
        }

        internal static string Execute(MinecraftCommand cmd, Sight sight, out double execMs)
        {
            execMs = 0;
            if (cmd == null) return "Nothing to do.";
            if (!Security.On(Security.Mouse))
                return Security.Gate("use_computer", new ToolArguments { Task = cmd.Label }) ?? "Mouse and keyboard control is turned off under Security.";

            IntPtr win = sight != null ? sight.Window : FrontWindowFunc();
            if (win != IntPtr.Zero && Computer.AboveHer(win)) return Computer.AdminWindow;

            Stopwatch sw = Stopwatch.StartNew();
            MinecraftConfig cfg = LoadConfig();
            Computer.Arm();
            string result = "Done.";

            switch (cmd.Kind)
            {
                case MinecraftActionKind.StopAll:
                    ReleaseAll();
                    result = "Stopped all holds.";
                    break;

                case MinecraftActionKind.HoldMove:
                    ApplyMovementHold(cmd.Direction, cfg, win);
                    result = cmd.Label + " active.";
                    break;

                case MinecraftActionKind.StepMove:
                    string stepKey = cmd.Direction == "back" ? cfg.Back : cmd.Direction == "left" ? cfg.Left : cmd.Direction == "right" ? cfg.Right : cfg.Forward;
                    TapKeyFunc(stepKey, 260);
                    result = "Stepped " + cmd.Direction + ".";
                    break;

                case MinecraftActionKind.SneakToggle:
                    lock (stateGate) { holdSneak = cmd.Flag; if (cmd.Flag) holdWindow = win; }
                    SafeHold(cfg.Sneak, cmd.Flag);
                    if (cmd.Flag) EnsureWatchdog();
                    SpeedrunHud.SetActiveState(ActiveBadges);
                    result = cmd.Flag ? "Sneaking." : "Standing up.";
                    break;

                case MinecraftActionKind.ShieldToggle:
                    lock (stateGate) { holdShield = cmd.Flag; if (cmd.Flag) holdWindow = win; }
                    SafeMouse("right", cmd.Flag);
                    if (cmd.Flag) EnsureWatchdog();
                    SpeedrunHud.SetActiveState(ActiveBadges);
                    result = cmd.Flag ? "Shield raised." : "Shield lowered.";
                    break;

                case MinecraftActionKind.MineToggle:
                    lock (stateGate)
                    {
                        holdMine = cmd.Flag;
                        if (cmd.Direction == "strip_mine") { holdForward = true; holdBack = false; }
                        if (cmd.Flag) holdWindow = win;
                    }
                    if (cmd.Direction == "strip_mine") SafeHold(cfg.Forward, true);
                    SafeMouse("left", cmd.Flag);
                    if (cmd.Flag) EnsureWatchdog();
                    SpeedrunHud.SetActiveState(ActiveBadges);
                    result = cmd.Direction == "strip_mine" ? "Strip mining." : "Mining.";
                    break;

                case MinecraftActionKind.MineBlock:
                    result = MouseHoldFunc("left", "4.5", null, "yes", sight);
                    break;

                case MinecraftActionKind.Turn:
                    int dx = cfg.CountsForDegrees(cmd.YawDeg);
                    int dy = cfg.CountsForDegrees(cfg.InvertY ? cmd.PitchDeg : -cmd.PitchDeg);
                    TurnCountsFunc(dx, dy);
                    result = cmd.Label + ".";
                    break;

                case MinecraftActionKind.LevelView:
                    // Snap straight down to floor clamp (-90 deg), then raise exact +90 deg using options.txt sensitivity.
                    int down90 = cfg.CountsForDegrees(cfg.InvertY ? -105 : 105);
                    int up90 = cfg.CountsForDegrees(cfg.InvertY ? 90 : -90);
                    TurnCountsFunc(0, down90);
                    Thread.Sleep(25);
                    TurnCountsFunc(0, up90);
                    result = "Levelled view.";
                    break;

                case MinecraftActionKind.Attack:
                    for (int i = 0; i < cmd.Count && !Computer.Interrupted; i++)
                    {
                        SafeMouse("left", true);
                        Thread.Sleep(25);
                        SafeMouse("left", false);
                        if (i + 1 < cmd.Count) Thread.Sleep(45);
                    }
                    result = cmd.Count > 1 ? "Attacked " + cmd.Count + " times." : "Attacked.";
                    break;

                case MinecraftActionKind.JumpCrit:
                    // Java Edition critical hit: jump, wait ~330 ms to pass apex onto falling edge, then strike!
                    TapKeyFunc(cfg.Jump, 55);
                    Thread.Sleep(330);
                    if (!Computer.Interrupted)
                    {
                        SafeMouse("left", true);
                        Thread.Sleep(25);
                        SafeMouse("left", false);
                    }
                    result = "Landed jump crit.";
                    break;

                case MinecraftActionKind.Place:
                    for (int i = 0; i < cmd.Count && !Computer.Interrupted; i++)
                    {
                        SafeMouse("right", true);
                        Thread.Sleep(25);
                        SafeMouse("right", false);
                        if (i + 1 < cmd.Count) Thread.Sleep(45);
                    }
                    result = cmd.Count > 1 ? "Placed " + cmd.Count + " times." : "Placed.";
                    break;

                case MinecraftActionKind.Eat:
                    lock (stateGate) { if (holdMine) { holdMine = false; SafeMouse("left", false); } }
                    SafeMouse("right", true);
                    try { Computer.Pause(1750); }
                    finally { SafeMouse("right", false); }
                    SpeedrunHud.SetActiveState(ActiveBadges);
                    result = "Ate food.";
                    break;

                case MinecraftActionKind.Jump:
                    for (int i = 0; i < cmd.Count && !Computer.Interrupted; i++)
                    {
                        TapKeyFunc(cfg.Jump, 65);
                        if (i + 1 < cmd.Count) Thread.Sleep(380);
                    }
                    result = cmd.Count > 1 ? "Jumped " + cmd.Count + " times." : "Jumped.";
                    break;

                case MinecraftActionKind.PillarUp:
                    int lookFloor = cfg.CountsForDegrees(cfg.InvertY ? -105 : 105);
                    TurnCountsFunc(0, lookFloor);
                    Thread.Sleep(25);
                    int placed = 0;
                    for (int i = 0; i < cmd.Count && !Computer.Interrupted; i++)
                    {
                        TapKeyFunc(cfg.Jump, 60);
                        Thread.Sleep(110);
                        SafeMouse("right", true);
                        Thread.Sleep(25);
                        SafeMouse("right", false);
                        placed++;
                        if (i + 1 < cmd.Count) Thread.Sleep(240);
                    }
                    result = "Pillared up " + placed + " blocks.";
                    break;

                case MinecraftActionKind.WaterClutch:
                    int mlgDown = cfg.CountsForDegrees(cfg.InvertY ? -105 : 105);
                    TurnCountsFunc(0, mlgDown);
                    for (int i = 0; i < 3 && !Computer.Interrupted; i++)
                    {
                        SafeMouse("right", true);
                        Thread.Sleep(18);
                        SafeMouse("right", false);
                        Thread.Sleep(25);
                    }
                    result = "MLG water clutch fired.";
                    break;

                case MinecraftActionKind.HotbarSlot:
                    int idx = Math.Max(0, Math.Min(8, cmd.Slot - 1));
                    TapKeyFunc(cfg.Hotbar[idx], 45);
                    result = "Slot " + cmd.Slot + ".";
                    break;

                case MinecraftActionKind.HotbarStep:
                    WheelFunc(cmd.Count);
                    result = cmd.Count < 0 ? "Next hotbar slot." : "Previous hotbar slot.";
                    break;

                case MinecraftActionKind.KeyTap:
                    if (cmd.Text == "drop_stack")
                    {
                        SafeHold("ctrl", true);
                        try { TapKeyFunc(cfg.Drop, 45); }
                        finally { SafeHold("ctrl", false); }
                    }
                    else
                    {
                        string key = cmd.Text == "inventory" ? cfg.Inventory
                            : cmd.Text == "offhand" ? cfg.SwapOffhand
                            : cmd.Text == "drop" ? cfg.Drop
                            : cmd.Text == "perspective" ? cfg.Perspective
                            : cmd.Text == "f3" ? "f3"
                            : "escape";
                        if (cmd.Text == "inventory" || cmd.Text == "escape") ReleaseAll();
                        TapKeyFunc(key, 45);
                    }
                    result = cmd.Label + ".";
                    break;

                case MinecraftActionKind.ChatSend:
                    ReleaseAll();
                    ChatTypeFunc(cfg.Chat, cmd.Text);
                    result = "Sent chat: " + cmd.Text;
                    break;
            }

            sw.Stop();
            execMs = sw.Elapsed.TotalMilliseconds;
            return result;
        }

        private static void ApplyMovementHold(string direction, MinecraftConfig cfg, IntPtr win)
        {
            // Release conflicting directional keys cleanly before pressing new direction.
            bool releaseF = false, releaseB = false, releaseL = false, releaseR = false, releaseSp = false;
            bool pressF = false, pressB = false, pressL = false, pressR = false, pressSp = false, pressSn = false;

            lock (stateGate)
            {
                holdWindow = win;
                if (direction == "forward" || direction == "sprint" || direction == "sprint_jump")
                {
                    if (holdBack) { holdBack = false; releaseB = true; }
                    if (holdBridge) holdBridge = false;
                    holdForward = true; pressF = true;
                    bool wantSprint = direction == "sprint" || direction == "sprint_jump";
                    if (wantSprint) { holdSprint = true; pressSp = true; }
                    else if (holdSprint) { holdSprint = false; releaseSp = true; }
                    holdSprintJump = direction == "sprint_jump";
                }
                else if (direction == "back")
                {
                    if (holdForward) { holdForward = false; releaseF = true; }
                    if (holdSprint) { holdSprint = false; releaseSp = true; }
                    holdSprintJump = false;
                    holdBridge = false;
                    holdBack = true; pressB = true;
                }
                else if (direction == "left")
                {
                    if (holdRight) { holdRight = false; releaseR = true; }
                    holdLeft = true; pressL = true;
                }
                else if (direction == "right")
                {
                    if (holdLeft) { holdLeft = false; releaseL = true; }
                    holdRight = true; pressR = true;
                }
                else if (direction == "bridge")
                {
                    if (holdForward) { holdForward = false; releaseF = true; }
                    if (holdSprint) { holdSprint = false; releaseSp = true; }
                    holdSprintJump = false;
                    holdSneak = true; pressSn = true;
                    holdBack = true; pressB = true;
                    holdBridge = true;
                }
            }

            if (releaseF) SafeHold(cfg.Forward, false);
            if (releaseB) SafeHold(cfg.Back, false);
            if (releaseL) SafeHold(cfg.Left, false);
            if (releaseR) SafeHold(cfg.Right, false);
            if (releaseSp) SafeHold(cfg.Sprint, false);
            if (pressSn) SafeHold(cfg.Sneak, true);
            if (pressF) SafeHold(cfg.Forward, true);
            if (pressB) SafeHold(cfg.Back, true);
            if (pressL) SafeHold(cfg.Left, true);
            if (pressR) SafeHold(cfg.Right, true);
            if (pressSp) SafeHold(cfg.Sprint, true);
            EnsureWatchdog();
            SpeedrunHud.SetActiveState(ActiveBadges);
        }

        // Translates a Nemotron 3.5 Decision 8B Minecraft tactical choice into a concrete MinecraftCommand.
        internal static MinecraftCommand FromDecisionChoice(string choice)
        {
            switch (choice ?? "")
            {
                case "walk_forward": return new MinecraftCommand { Kind = MinecraftActionKind.HoldMove, Direction = "forward", Label = "Walk forward" };
                case "sprint_forward": return new MinecraftCommand { Kind = MinecraftActionKind.HoldMove, Direction = "sprint", Label = "Sprint forward" };
                case "sprint_jump": return new MinecraftCommand { Kind = MinecraftActionKind.HoldMove, Direction = "sprint_jump", Label = "Sprint jump" };
                case "walk_back": return new MinecraftCommand { Kind = MinecraftActionKind.HoldMove, Direction = "back", Label = "Back up" };
                case "turn_left": return new MinecraftCommand { Kind = MinecraftActionKind.Turn, YawDeg = -45, Label = "Turn left 45°" };
                case "turn_right": return new MinecraftCommand { Kind = MinecraftActionKind.Turn, YawDeg = 45, Label = "Turn right 45°" };
                case "turn_180": return new MinecraftCommand { Kind = MinecraftActionKind.Turn, YawDeg = 180, Label = "Turn 180°" };
                case "look_up": return new MinecraftCommand { Kind = MinecraftActionKind.Turn, PitchDeg = 30, Label = "Look up" };
                case "look_down": return new MinecraftCommand { Kind = MinecraftActionKind.Turn, PitchDeg = -30, Label = "Look down" };
                case "level_view": return new MinecraftCommand { Kind = MinecraftActionKind.LevelView, Label = "Level view" };
                case "mine_block": return new MinecraftCommand { Kind = MinecraftActionKind.MineBlock, Label = "Mine block" };
                case "attack_hit": return new MinecraftCommand { Kind = MinecraftActionKind.Attack, Count = 2, Label = "Attack x2" };
                case "jump_crit": return new MinecraftCommand { Kind = MinecraftActionKind.JumpCrit, Label = "Jump crit" };
                case "place_block": return new MinecraftCommand { Kind = MinecraftActionKind.Place, Count = 1, Label = "Place block" };
                case "eat_food": return new MinecraftCommand { Kind = MinecraftActionKind.Eat, Label = "Eat food" };
                case "raise_shield": return new MinecraftCommand { Kind = MinecraftActionKind.ShieldToggle, Flag = true, Label = "Shield UP" };
                case "pillar_up": return new MinecraftCommand { Kind = MinecraftActionKind.PillarUp, Count = 2, Label = "Pillar up x2" };
                case "water_clutch": return new MinecraftCommand { Kind = MinecraftActionKind.WaterClutch, Label = "Water clutch" };
                case "crouch": return new MinecraftCommand { Kind = MinecraftActionKind.SneakToggle, Flag = true, Label = "Sneak ON" };
                case "stop_all": return new MinecraftCommand { Kind = MinecraftActionKind.StopAll, Label = "Stop all" };
                default:
                    if (!string.IsNullOrEmpty(choice) && choice.StartsWith("slot_", StringComparison.Ordinal))
                    {
                        int n;
                        if (int.TryParse(choice.Substring(5), NumberStyles.None, CultureInfo.InvariantCulture, out n) && n >= 1 && n <= 9)
                            return new MinecraftCommand { Kind = MinecraftActionKind.HotbarSlot, Slot = n, Label = "Slot " + n };
                    }
                    return null;
            }
        }

        // Runs a fast local tactical decision via Nemotron 3.5 Decision 8B + local HUD/log/F3 telemetry (~500 ms).
        // Returns null if Nemotron escalates (so caller falls back cleanly to cloud vision).
        internal static string RunTacticalStep(string goal, Sight sight, DecisionBrain decisionBrain, out double decisionMs)
        {
            decisionMs = 0;
            if (decisionBrain == null || !decisionBrain.Enabled) return null;
            MinecraftTelemetry state = MinecraftTelemetry.Capture(sight);
            DecisionStep step = decisionBrain.DecideMinecraftStep(goal, new List<string>(), state);
            if (step == null || string.IsNullOrEmpty(step.Tool) || step.Tool == "escalate") return null;
            decisionMs = step.LatencyMs;
            if (step.Tool == "done") return "Done.";
            MinecraftCommand cmd = FromDecisionChoice(step.Tool);
            if (cmd == null) return null;
            double execMs;
            string acted = Execute(cmd, sight, out execMs);
            SpeedrunHud.Step(0, cmd.Label + " (" + ((int)Math.Round(execMs)).ToString(CultureInfo.InvariantCulture) + " ms)", decisionMs, true);
            return acted;
        }

        internal static void Smoke(List<string> checks, string folder)
        {
            Func<IntPtr> frontWas = FrontWindowFunc;
            Func<IntPtr, string> titleWas = WindowTitleFunc;
            Func<IntPtr, string> progWas = WindowProgramFunc;
            Action<int, int> turnWas = TurnCountsFunc;
            Action<string, bool> holdWas = HoldKeyFunc;
            Action<string, int> tapWas = TapKeyFunc;
            Action<string, bool> mouseWas = MouseButtonFunc;
            Action<int> wheelWas = WheelFunc;
            Action<string, string> chatWas = ChatTypeFunc;
            Func<string, string, string, string, Sight, string> mouseHoldWas = MouseHoldFunc;
            Func<string> optWas = OptionsPathFunc;
            int presetWas = Security.Preset;
            bool mousePermWas = Security.On(Security.Mouse);
            try
            {
                Security.Pick(Security.Trusted);

                // 1. Exact Minecraft Java MouseHandler sensitivity & custom options.txt keybind parsing.
                MinecraftConfig cfg = MinecraftConfig.Parse(
                    "mouseSensitivity:0.3762213885784149\ninvertYMouse:false\nkey_key.forward:key.keyboard.w\nkey_key.sneak:key.keyboard.left.shift\nkey_key.sprint:key.keyboard.left.control\nkey_key.swapOffhand:key.keyboard.r\n");
                int c90 = cfg.CountsForDegrees(90);
                int c180 = cfg.CountsForDegrees(180);
                if (c90 < 965 || c90 > 980 || c180 < 1935 || c180 > 1955 || cfg.SwapOffhand != "r")
                    throw new Exception("MinecraftConfig sensitivity/keybind math wrong: c90=" + c90 + " c180=" + c180 + " offhand=" + cfg.SwapOffhand);

                // 2. Window matching catches Java Edition & ignores Minecraft Launcher.
                if (!IsMinecraftWindow("javaw", "Minecraft* 1.21.4 - Singleplayer")
                    || IsMinecraftWindow("MinecraftLauncher", "Minecraft Launcher"))
                    throw new Exception("IsMinecraftWindow misclassified game vs launcher.");

                // 3. Voice command parsing covers movement holds, exact snaps, combat, mining, pillar, clutch, hotbar, chat.
                if (TryCommand("sprint jump").Direction != "sprint_jump"
                    || TryCommand("turn around").YawDeg != 180
                    || TryCommand("look left 60").YawDeg != -60
                    || TryCommand("bang bang bang").Count != 3
                    || TryCommand("crit him").Kind != MinecraftActionKind.JumpCrit
                    || TryCommand("pillar up three").Count != 3
                    || TryCommand("mlg water").Kind != MinecraftActionKind.WaterClutch
                    || TryCommand("slot seven").Slot != 7
                    || TryCommand("speed bridge").Direction != "bridge"
                    || TryCommand("say gg boys").Text != "gg boys"
                    || TryCommand("stop").Kind != MinecraftActionKind.StopAll)
                    throw new Exception("MinecraftPilot.TryCommand failed to parse core voice commands.");

                // 4. Deterministic execution & active hold tracking + clean StopAll release.
                string tempOpt = Path.Combine(folder, "mc-smoke-options.txt");
                Directory.CreateDirectory(folder);
                File.WriteAllText(tempOpt, "mouseSensitivity:0.3762213885784149\nkey_key.forward:key.keyboard.w\nkey_key.back:key.keyboard.s\nkey_key.sneak:key.keyboard.left.shift\nkey_key.sprint:key.keyboard.left.control\nkey_key.jump:key.keyboard.space\n");
                OptionsPathFunc = delegate { return tempOpt; };
                lock (cfgGate) cachedCfg = null;

                List<string> events = new List<string>();
                IntPtr fakeHwnd = new IntPtr(4242);
                FrontWindowFunc = delegate { return fakeHwnd; };
                WindowProgramFunc = delegate { return "javaw"; };
                WindowTitleFunc = delegate { return "Minecraft 1.21.4 - Singleplayer"; };
                TurnCountsFunc = delegate(int x, int y) { events.Add("turn:" + x + "," + y); };
                HoldKeyFunc = delegate(string k, bool d) { events.Add((d ? "down:" : "up:") + k); };
                TapKeyFunc = delegate(string k, int ms) { events.Add("tap:" + k); };
                MouseButtonFunc = delegate(string b, bool d) { events.Add((d ? "mdown:" : "mup:") + b); };
                WheelFunc = delegate(int n) { events.Add("wheel:" + n); };
                ChatTypeFunc = delegate(string k, string msg) { events.Add("chat:" + msg); };
                MouseHoldFunc = delegate { events.Add("mine_auto"); return "Let go: block broke."; };

                Sight mcSight = new Sight { Window = fakeHwnd, Program = "javaw", Title = "Minecraft 1.21.4 - Singleplayer", Bounds = new Rectangle(0, 0, 1280, 720) };
                double execMs;
                Execute(TryCommand("sprint jump"), mcSight, out execMs);
                if (!AnyHoldActive || ActiveBadges.IndexOf("SPRINT JUMP", StringComparison.Ordinal) < 0)
                    throw new Exception("Sprint jump hold did not register active badge: " + ActiveBadges);

                Execute(TryCommand("turn left 90"), mcSight, out execMs);
                if (!events.Exists(delegate(string e) { return e.StartsWith("turn:-97", StringComparison.Ordinal); }))
                    throw new Exception("Turn left 90 did not send calibrated mouse counts: " + string.Join("|", events.ToArray()));

                Execute(TryCommand("stop"), mcSight, out execMs);
                if (AnyHoldActive || ActiveBadges.Length != 0)
                    throw new Exception("Stop did not release active Minecraft holds: " + ActiveBadges);

                // 5. Local telemetry: HUD pixel heart/hunger/lava probe + F3 parser + Nemotron tactical step.
                MinecraftTelemetry tele = new MinecraftTelemetry();
                using (Bitmap synth = new Bitmap(640, 360, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(synth))
                    {
                        g.Clear(Color.FromArgb(80, 120, 90));
                        // Draw 6 crimson hearts in bottom-left HUD strip and 4 amber hunger shanks in bottom-right.
                        using (SolidBrush red = new SolidBrush(Color.FromArgb(220, 20, 20)))
                            for (int i = 0; i < 6; i++) g.FillRectangle(red, 224 + i * 9, 314, 7, 7);
                        using (SolidBrush amb = new SolidBrush(Color.FromArgb(190, 105, 30)))
                            for (int i = 0; i < 4; i++) g.FillRectangle(amb, 330 + i * 9, 314, 7, 7);
                    }
                    MinecraftTelemetry.ProbePixels(synth, tele);
                }
                MinecraftTelemetry.ParseF3Lines(new[] { "XYZ: 120.5 / 64.0 / -42.1", "Facing: north (Towards negative Z) (179.2 / -3.4)", "Biome: minecraft:plains", "minecraft:oak_log" }, tele);
                if (tele.Hearts < 4 || tele.Hunger < 3 || tele.TargetedBlock != "minecraft:oak_log" || tele.Xyz != "120.5 / 64.0 / -42.1")
                    throw new Exception("MinecraftTelemetry probe/F3 parse failed: hearts=" + tele.Hearts + " hunger=" + tele.Hunger + " block=" + tele.TargetedBlock);

                DecisionEngine eng = new DecisionEngine(folder);
                DecisionBrain db = new DecisionBrain(eng);
                db.ModeGetter = delegate { return DecisionBrain.ModeLocal; };
                db.Transport = delegate(string u, string b, string reqJson)
                {
                    if (reqJson.IndexOf("minecraft:oak_log", StringComparison.Ordinal) < 0)
                        throw new Exception("Nemotron Minecraft state omitted Targeted Block.");
                    return "{\"answers\":{\"move\":{\"type\":\"choice\",\"choice\":\"mine_block\",\"probabilities\":{\"mine_block\":0.96,\"escalate\":0.02},\"confidence\":0.96}}}";
                };
                DecisionStep tac = db.DecideMinecraftStep("chop that oak tree", new List<string>(), tele);
                if (tac == null || tac.Tool != "mine_block")
                    throw new Exception("DecisionBrain.DecideMinecraftStep failed to select mine_block.");

                // 6. Render Minecraft Speedrun HUD screenshots (100% + 150% DPI) with active SPRINT JUMP hold badge!
                string hudDir = Path.Combine(folder, "minecraft-hud");
                SpeedrunSnapshot mcSnap = new SpeedrunSnapshot
                {
                    Badge = "MINECRAFT · REFLEX",
                    VoiceHeard = "sprint jump! crit him!",
                    VoiceSttMs = 121,
                    ReflexMs = 14,
                    ActiveState = "SPRINT JUMP · SHIELD",
                    ElapsedMs = 135,
                    TotalSteps = 2,
                    Running = true
                };
                mcSnap.Lanes.Add(new SpeedrunLaneSnapshot { Label = "Minecraft", Action = "Landed jump crit.", State = SpeedrunLaneState.Running, ElapsedMs = 135, Steps = 2, DirectUia = true });
                SpeedrunHud.Shot(mcSnap, 1f, Path.Combine(hudDir, "minecraft-hud-100.png"));
                SpeedrunHud.Shot(mcSnap, 1.5f, Path.Combine(hudDir, "minecraft-hud-150.png"));
            }
            finally
            {
                ReleaseAll();
                FrontWindowFunc = frontWas;
                WindowTitleFunc = titleWas;
                WindowProgramFunc = progWas;
                TurnCountsFunc = turnWas;
                HoldKeyFunc = holdWas;
                TapKeyFunc = tapWas;
                MouseButtonFunc = mouseWas;
                WheelFunc = wheelWas;
                ChatTypeFunc = chatWas;
                MouseHoldFunc = mouseHoldWas;
                OptionsPathFunc = optWas;
                lock (cfgGate) cachedCfg = null;
                if (presetWas >= Security.Lockdown && presetWas <= Security.Blackwall) Security.Pick(presetWas);
                else Security.Set(Security.Mouse, mousePermWas);
            }
            checks.Add("PASS minecraft pilot: exact options.txt sensitivity & keybinds, continuous movement/bridge/shield/mine holds + watchdog, 180/90/45 deg snaps, jump-crit/pillar/MLG combos, local HUD+F3 telemetry + Nemotron tactical routing, and live Minecraft HUD render");
        }
    }
}
