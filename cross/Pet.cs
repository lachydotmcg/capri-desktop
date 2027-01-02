using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace CapriDesktop
{
    [DataContract]
    internal sealed partial class Settings
    {
        [DataMember] internal int X;
        [DataMember] internal int Y;
        [DataMember] internal bool Placed;
        [DataMember] internal double Size = 240;
        [DataMember] internal string Model;
        [DataMember] internal string Language;
        [DataMember] internal string ReplyLanguage;
        [DataMember] internal string Ears;
        [DataMember] internal string Nickname;
        [DataMember] internal int Replies;
        [DataMember] internal int FirstRunStep;
        [DataMember] internal int Recall;
        [DataMember] internal int Wander;
        // Stay on this screen: she wanders only the screen she's on, which moves when they drag her or send her to another.
        [DataMember] internal bool StayOnScreen;
        [DataMember] internal bool NoDance;
        [DataMember] internal int? Sounds;
        [DataMember] internal bool NoChimes;
        [DataMember] internal bool NoChimeSent;
        [DataMember] internal bool NoChimeHeard;
        [DataMember] internal bool NoChimeListening;
        [DataMember] internal int ChimeVolume;
        [DataMember] internal string ChimeSet;
        [DataMember] internal string VoiceId;
        [DataMember] internal bool Silent;
        [DataMember] internal int Typing;
        [DataMember] internal bool NoDiscord;
        [DataMember(EmitDefaultValue = false)] public string[] NetOff;
        [DataMember(EmitDefaultValue = false)] public string[] NetSeen;
        [DataMember(EmitDefaultValue = false)] public bool Offline;
        [DataMember(EmitDefaultValue = false)] public bool PointsOff;
        [DataMember(EmitDefaultValue = false)] internal long MaxUntil;
        [DataMember(EmitDefaultValue = false)] internal string MaxKind;
        [DataMember(EmitDefaultValue = false)] internal string MaxCode;
        [DataMember(EmitDefaultValue = false)] internal PassBrain MaxBrain;
        [DataMember(EmitDefaultValue = false)] public bool CrashReports;
        [DataMember] internal string CloudModel;
        [DataMember] internal string UpdateSeen;
        [DataMember] internal string LastVersion;
        [DataMember] internal bool StayOnModel;
        [DataMember] internal int HuskMode;
        [DataMember] internal bool NoHuskVerbosity;
        [DataMember] internal bool NoMemories;
        [DataMember(EmitDefaultValue = false)] internal string HistoryRetention;
        [DataMember] internal bool NoCheckIns;
        [DataMember] internal int? PopPace;
        [DataMember] internal int MusicApp;
        [DataMember] internal bool Watch;
        [DataMember] internal bool Lite;
        [DataMember] internal bool LiteWatch;
        [DataMember] internal int GlanceGap;
        [DataMember] internal bool NoCaughtUp;
        [DataMember] internal int? SleepAfter;
        [DataMember] internal int? Bubble;
        [DataMember] internal int? Volume;
        [DataMember] internal int Pitch;
        [DataMember] internal int? Pace;
        [DataMember] internal int Robot;
        [DataMember] internal int Glitch;
        // Her voice layers, like Windows: off out of the box and in settings from before them, which get the layers' defaults.
        [DataMember] internal bool Layers;
        [DataMember] internal double? LayerPitch1;
        [DataMember] internal int? LayerDelay1;
        [DataMember] internal double? LayerPitch2;
        [DataMember] internal int? LayerDelay2;
        [DataMember] internal bool NoIntro;
        [DataMember] internal bool NotOnTop;
        // Security's toggles 1 to 10 as 1s and 0s, like Windows. Missing in settings from before it, which get Trusted.
        [DataMember] internal string Permissions;
        // Which provider makes her voice: elevenlabs, fish, openai, local or off. Missing in settings from before it, which were ElevenLabs.
        // Silent stays apart: it quiets the provider they picked without forgetting it.
        [DataMember] internal string VoiceProvider;
        [DataMember] internal string LocalVoiceUrl;
        [DataMember] internal string LocalVoiceModel;
        [DataMember] internal string LocalVoiceName;
        [DataMember] internal string LocalVoiceFormat;
        // Her Fish Audio and OpenAI cloud voices, when she speaks through one of them.
        [DataMember] internal string FishVoiceId;
        [DataMember] internal string OpenAiVoiceId;
        // A server of their own that thinks for her instead of Ollama (llama-server, LM Studio, vLLM, TGI), and its model.
        [DataMember] internal string BrainServer;
        [DataMember] internal string ServerModel;
        [DataMember] internal int MainframeSize;
        [DataMember] internal int MainframeColours;
        [DataMember] internal bool AdvancedSettings;
        [DataMember] internal int MemorySize;
        [DataMember] internal int ReplyLength;
        [DataMember] internal int? BrainTier;
        [DataMember] internal string BrainProvider;
        [DataMember] internal ProviderModelPick[] ProviderModels;
        [DataMember] internal ProviderEndpoint[] ProviderEndpoints;
        [DataMember] internal bool NoAi;
        [DataMember] internal string FreeModel;
        [DataMember] internal string PaidModel;
        [DataMember] internal string SpeechModel;
        [DataMember] internal ThinkingPick[] ThinkingPicks;
        [DataMember] internal bool RemoteOn;
        [DataMember] internal string RemoteHost = RemoteLink.DefaultHost;
        [DataMember] internal bool OmarchyBridge;
        [DataMember(EmitDefaultValue = false)] internal bool RapidVoice;
        internal string SidecarHistoryRetention;
    }

    [DataContract]
    internal sealed class ProviderModelPick
    {
        [DataMember] internal string Provider;
        [DataMember] internal string Model;
        [DataMember] internal int Tier;
    }

    [DataContract]
    internal sealed class ProviderEndpoint
    {
        [DataMember] internal string Id;
        [DataMember] internal string Name;
        [DataMember] internal string Address;
        [DataMember(EmitDefaultValue = false)] internal string Credential;
    }

    internal sealed class RemoteTurn
    {
        [ThreadStatic] internal static RemoteTurn Working;
        internal Pet Pet;
        internal RemoteLink Link;
        internal RemoteSink Sink;
        internal int Generation, Session, Ticket;
        internal string Device, Id, Text, Shown, Typed;
        internal Func<bool> SessionCheck;
        internal Func<bool> Checking;
        internal Action Entered;
        internal volatile bool Closed;
        internal bool Waiting, Finished, Replied;
        internal object Held;
        internal RemoteHold Hold;
        internal string Question;
        internal bool Current { get { return Checking == null ? Pet.RemoteCurrent(this) : Checking(); } }
        internal bool Live { get { return Checking == null ? Pet.RemoteCurrent(this, true) : Checking(); } }
        private readonly Dictionary<Func<bool>, Func<bool>> guards = new Dictionary<Func<bool>, Func<bool>>();
        internal const string PcOnly = "That one only works at the PC for now.";
        internal const string Ended = "That request has ended.";
        internal Func<bool> Guard(Func<bool> previous)
        {
            Func<bool> current = delegate { return Live && (previous == null || previous()); };
            lock (guards) guards[current] = previous;
            return current;
        }

        internal Func<bool> WorkGuard(Func<bool> current)
        {
            lock (guards)
            {
                Func<bool> previous;
                while (current != null && guards.TryGetValue(current, out previous)) current = previous;
                return current;
            }
        }
        internal static bool AtPc(string tool, ToolArguments args)
        {
            return tool == "run_terminal" || tool == "job_control" && args != null && args.Action == "change";
        }

        internal static void Run(RemoteTurn phone, Action work, Action finished)
        {
            RemoteTurn previous = Working;
            try { Working = phone; work(); }
            finally { Working = previous; finished(); }
        }

        internal void Enter()
        {
            Action done = Interlocked.Exchange(ref Entered, null);
            if (done != null) done();
        }

        internal string Refuse(string tool, ToolArguments args)
        {
            string id = RemoteMessages.NewId(), summary = Words(tool, args);
            string name = summary == "Using a tool" ? "tool" : tool;
            Tool(id, name, summary, "running");
            Tool(id, name, summary, "failed");
            return PcOnly;
        }

        internal static string Out(string text, int limit)
        {
            string safe = RemotePrivate.Mask(text ?? "");
            safe = Brain.Scrubbed(Brain.Redacted(safe));
            return RemoteMessages.Clip(Input(safe), limit);
        }

        internal static string Input(string text)
        {
            string input = text ?? "";
            System.Text.StringBuilder kept = new System.Text.StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                bool pair = char.IsHighSurrogate(c) && i + 1 < input.Length && char.IsLowSurrogate(input[i + 1]);
                System.Globalization.UnicodeCategory kind = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(input, i);
                if (c == '\t') kept.Append(' ');
                else if (c == '\n' || kind != System.Globalization.UnicodeCategory.Control && kind != System.Globalization.UnicodeCategory.Format && kind != System.Globalization.UnicodeCategory.Surrogate) kept.Append(input, i, pair ? 2 : 1);
                if (pair) i++;
            }
            return kept.ToString();
        }

        internal static string Words(string tool, ToolArguments args)
        {
            switch (tool)
            {
                case "open_app": return "Opening an app";
                case "open_website": return "Opening a website";
                case "website_nickname": return "Saving a website name";
                case "look_at_screen": return "Looking at the screen";
                case "play_music": return "Playing music";
                case "media":
                    switch (args.Action)
                    {
                        case "resume": return "Media: resume";
                        case "pause": return "Media: pause";
                        case "stop": return "Media: stop";
                        case "next": return "Media: next track";
                        case "previous": return "Media: previous track";
                        case "play_pause": return "Media: toggle";
                        default: return "Media";
                    }
                case "app_window": return "Changing an app window";
                case "shortcut": return "Pressing a shortcut";
                case "list_windows": return "Checking open windows";
                case "check_app": return "Checking installed apps";
                case "find_file": return "Finding a file";
                case "files": return "Working on your files";
                case "timeline": return "Going over what she did";
                case "read_file": return "Reading a file";
                case "remember": return "Updating a note";
                case "watch_for": return "Watching for a change";
                case "game_notes": return "Updating game notes";
                case "read_skill": return "Reading a skill";
                case "remind": return "Setting a reminder";
                case "weather": return "Checking the weather";
                case "stopwatch": return "Stopwatch";
                case "routine": return "Running a routine";
                case "clip": return "Saving a clip";
                case "app_volume": return "Changing app volume";
                case "pc_status": return "Checking the computer";
                case "internet_status": return "Checking the connection";
                default: return "Using a tool";
            }
        }

        internal void Tool(string id, string tool, string summary, string state, string move = null)
        {
            Pet.RemoteTool(this, id, tool, summary, state, move);
        }
    }

    internal sealed class RemoteHold
    {
        internal RemoteTurn Turn;
        internal List<KeyValuePair<string, ToolArguments>> Calls;
        internal object Id;
        internal ComputerJob Job;
        internal string AskId;
    }

    internal static class RemotePrivate
    {
        private static readonly List<string> values = new List<string>();

        internal static void Keep(ComputerJob job, ComputerAction action)
        {
            if (action.Action != "type" || !(action.Secret || action.Risk == "secret" || System.Text.RegularExpressions.Regex.IsMatch(job.Asked ?? "", @"(?i)\b(password|passcode|card number|security code|private key|api key)\b"))) return;
            string value = (action.Text ?? "").Trim();
            if (value.Length < 4) return;
            lock (values) if (!values.Contains(value))
            {
                values.Add(value);
                values.Sort(delegate(string a, string b) { return b.Length.CompareTo(a.Length); });
            }
        }

        internal static string Mask(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            lock (values) foreach (string value in values) text = text.Replace(value, "[private]");
            return text;
        }
    }

    // The bits of GitHub's latest release she reads to tell them about an update.
    [DataContract]
    internal sealed class Release
    {
        [DataMember(Name = "tag_name")] internal string Tag;
        [DataMember(Name = "html_url")] internal string Page;
        [DataMember(Name = "draft")] internal bool Draft;
        [DataMember(Name = "prerelease")] internal bool Prerelease;
    }

    internal sealed class Clip
    {
        private Bitmap strip;
        private Bitmap flipped;
        private readonly object artGate = new object();
        private int artGeneration;
        private bool loadingLeft, triedLeft;
        internal Bitmap Strip { get { if (strip == null) strip = file != null ? Pet.ReadMoveArt(file, count) : Pet.ReadArt(name); return strip; } }
        private readonly string name;
        private readonly string file, move;
        internal readonly bool Loops;
        internal bool IsMove { get { return file != null; } }
        private readonly int count;
        private readonly double fps;
        private readonly double shiftX, shiftY;
        // The cells a strip can still come in after her own art moved on, a skin's or Legacy stand's: this wide means count cells at
        // fps, drawn unshifted.
        private int oldWide, oldCount;
        private double oldFps;
        private int ownWide, ownHigh, counted;
        private Bitmap countedFor;
        internal int Count { get { return Old ? oldCount : Cells(Strip); } }
        internal double Fps { get { return Old ? oldFps : Mods.RateOf(name) > 0 ? Mods.RateOf(name) : fps; } }
        internal int OwnCount { get { return count; } }
        internal double OwnFps { get { return fps; } }
        internal bool Reframed { get { return !Old && Count != count; } }

        private int Cells(Bitmap art)
        {
            lock (artGate)
            {
                if (ReferenceEquals(art, countedFor)) return counted;
                if (ownWide == 0)
                    using (Stream own = typeof(Pet).Assembly.GetManifestResourceStream(name))
                        if (!Mods.PngSize(own, out ownWide, out ownHigh)) ownWide = ownHigh = -1;
                int found = ownWide > 0 ? Mods.FramesIn(name, art.PixelSize.Width, art.PixelSize.Height, ownWide, ownHigh) : 0;
                counted = found > 0 ? found : count;
                countedFor = art;
                return counted;
            }
        }
        internal readonly double Height;
        // How far a cell's middle sits from the middle of her square, as a share of her size. Narrow cells cut to the art need it.
        internal double ShiftX { get { return Old ? 0 : shiftX; } }
        internal double ShiftY { get { return Old ? 0 : shiftY; } }

        // The strip's own name, like "idle" or "perch", the way mods and Windows name it.
        internal string Title { get { return move ?? name.Substring("Capri.Sprite.".Length, name.Length - "Capri.Sprite.".Length - ".png".Length); } }

        private Clip(string move, string file, int count, double fps, bool loops, Clip like)
        {
            name = "Capri.Move." + move + ".png";
            this.move = move;
            this.file = file;
            this.count = count;
            this.fps = fps;
            Loops = loops;
            Height = like.Height;
            shiftX = like.shiftX;
            shiftY = like.shiftY;
        }

        internal static Clip Move(string move, string file, int count, double fps, bool loops, Clip like) { return new Clip(move, file, count, fps, loops, like); }

        internal Clip(string name, int count, double fps, double height, double shiftX = 0, double shiftY = 0)
        {
            this.name = "Capri.Sprite." + name + ".png";
            this.count = count;
            this.fps = fps;
            Height = height;
            this.shiftX = shiftX;
            this.shiftY = shiftY;
            Mods.OwnFrames(name, count);
            Reload();
        }

        internal Clip Older(int wide, int cells, double rate)
        {
            oldWide = wide;
            oldCount = cells;
            oldFps = rate;
            return this;
        }

        // Whether the art that's in sits in the old cells: a skin's strip, or Legacy stand's.
        internal bool Old { get { return oldWide > 0 && Strip.PixelSize.Width == oldWide; } }

        internal void Reload()
        {
            Bitmap old, oldLeft;
            lock (artGate)
            {
                artGeneration++;
                old = strip; oldLeft = flipped;
                strip = flipped = null;
                triedLeft = false;
            }
            if (old != null) old.Dispose();
            if (oldLeft != null) oldLeft.Dispose();
        }

        // Released left-facing sheets are authored on the same cells, then mirrored with the whole body.
        // A legacy strip never borrows her new left-facing art. A skin that owns a strip owns its opposite too.
        internal bool HasFlipped { get { return !Old && Pet.HasArt(name.Replace(".png", "_flipped.png")); } }

        internal Bitmap Art(bool left)
        {
            if (!left || !HasFlipped) return Strip;
            WarmLeft();
            lock (artGate) return flipped ?? Strip;
        }

        internal void WarmLeft()
        {
            if (!HasFlipped) return;
            PixelSize expected = Strip.PixelSize;
            int generation;
            lock (artGate)
            {
                if (loadingLeft || triedLeft || flipped != null) return;
                loadingLeft = triedLeft = true;
                generation = artGeneration;
            }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Bitmap made = null;
                try { made = Pet.ReadLeftArt(name, expected); }
                catch (Exception error)
                {
                    if (!(error is IOException || error is UnauthorizedAccessException || error is ArgumentException || error is InvalidOperationException || error is NotSupportedException)) throw;
                    Brain.Log("mods", -1, "Facing art " + name + ": " + error.Message);
                }
                finally
                {
                    lock (artGate)
                    {
                        loadingLeft = false;
                        if (generation == artGeneration) { flipped = made; made = null; }
                    }
                    // A reload can finish while its previous read is still running. That bitmap belongs to no new frame.
                    if (made != null) made.Dispose();
                }
            });
        }

        internal bool LeftReady { get { lock (artGate) return flipped != null; } }
        internal bool LeftLoading { get { lock (artGate) return loadingLeft; } }

        internal bool Even { get { return Strip.PixelSize.Width % Count == 0; } }
        internal int Wide { get { return Strip.PixelSize.Width / Count; } }

        internal bool Solid(int cell, int x, int y, int radius, bool facingLeft = false)
        {
            Bitmap source = Art(facingLeft);
            int left = cell * Wide + Math.Max(0, x - radius);
            int right = cell * Wide + Math.Min(Wide, x + radius + 1);
            int top = Math.Max(0, y - radius);
            int bottom = Math.Min(source.PixelSize.Height, y + radius + 1);
            if (right <= left || bottom <= top) return false;
            int wide = right - left;
            byte[] pixels = new byte[wide * (bottom - top) * 4];
            GCHandle pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try { source.CopyPixels(new PixelRect(left, top, wide, bottom - top), pin.AddrOfPinnedObject(), pixels.Length, wide * 4); }
            finally { pin.Free(); }
            for (int i = 3; i < pixels.Length; i += 4) if (pixels[i] > 24) return true;
            return false;
        }
    }

    internal sealed class Body : Control
    {
        internal bool HologramOn;
        internal readonly HologramArt Hologram = new HologramArt();
        internal readonly HologramArt HologramMouth = new HologramArt();
        internal Clip Shown;
        internal int Cell;
        internal Clip Mouth;
        internal int Talking = -1;
        internal double Size = 240;
        internal double Breathe;
        internal double Tilt;
        internal bool FacingLeft;
        internal Point Centre;
        // How long she's been asleep sitting up, which sets where her z's are, or -1 awake.
        internal double Dozing = -1;
        internal const double ZLife = 3.6;
        private static Geometry zShape;

        internal Rect Place(Clip shown)
        {
            double tall = Size * shown.Height;
            double wide = tall * shown.Wide / shown.Strip.PixelSize.Height;
            return new Rect(Centre.X - wide / 2 + shown.ShiftX * Size, Centre.Y - tall / 2 + shown.ShiftY * Size, wide, tall);
        }

        internal Matrix Pose
        {
            get { return Matrix.CreateTranslation(-Centre.X, -Centre.Y) * Matrix.CreateScale(FacingLeft ? -1 : 1, 1) * Matrix.CreateRotation(Tilt * Math.PI / 180) * Matrix.CreateTranslation(Centre.X, Centre.Y + Breathe); }
        }

        internal bool Opaque(Point at, int radius = 6)
        {
            Clip shown = Shown;
            if (shown == null || !Pose.TryInvert(out Matrix inverse)) return false;
            Point local = inverse.Transform(at);
            Rect place = Place(shown);
            double x = local.X - place.X, y = local.Y - place.Y;
            if (x < 0 || y < 0 || x >= place.Width || y >= place.Height) return false;
            return shown.Solid(Cell, (int)(x / place.Width * shown.Wide), (int)(y / place.Height * shown.Strip.PixelSize.Height), radius, FacingLeft);
        }

        public override void Render(DrawingContext context)
        {
            Clip shown = Shown;
            if (shown == null) return;
            using (context.PushTransform(Pose))
            {
                Rect place = Place(shown);
                context.DrawImage(Hologram.Art(shown, FacingLeft, HologramOn), new Rect(Cell * shown.Wide, 0, shown.Wide, shown.Strip.PixelSize.Height), place);
                if (Talking >= 0 && Mouth != null) context.DrawImage(HologramMouth.Art(Mouth, false, HologramOn), new Rect(Talking * Mouth.Wide, 0, Mouth.Wide, Mouth.Strip.PixelSize.Height), place);
            }
            if (Dozing >= 0) Zs(context);
        }

        // Her z's asleep sitting up, like on Windows: three at a time drift up from beside her face, growing as they go, and fade out.
        private void Zs(DrawingContext context)
        {
            if (zShape == null) zShape = new FormattedText("z", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold), 100, Brushes.White).BuildGeometry(new Point(0, 0));
            if (zShape == null) return;
            Rect bounds = zShape.Bounds;
            for (int i = 0; i < 3; i++)
            {
                double t = Dozing / ZLife + i / 3.0;
                t -= Math.Floor(t);
                double alpha = t < 0.15 ? t / 0.15 : t < 0.7 ? 1 : (1 - t) / 0.3;
                double high = Size * (0.045 + 0.045 * t), fit = high / Math.Max(1, bounds.Height);
                double x = Centre.X + (0.17 + 0.1 * t + 0.02 * Math.Sin(t * 6 + i)) * Size, y = Centre.Y + (-0.15 - 0.27 * t) * Size;
                Matrix place = Matrix.CreateTranslation(-bounds.Center.X, -bounds.Center.Y) * Matrix.CreateScale(fit, fit) * Matrix.CreateRotation(-12 * Math.PI / 180) * Matrix.CreateTranslation(x, y);
                using (context.PushTransform(place))
                    context.DrawGeometry(new SolidColorBrush(Look.Pink, alpha), new Pen(new SolidColorBrush(Color.FromRgb(8, 6, 10), alpha * 0.75), bounds.Height * 0.14), zShape);
            }
        }
    }

    internal sealed partial class Pet : PassiveWindow
    {
        internal const double SitX = 0.30;
        internal const double SitY = 0.79;
        internal const double PerchLeft = 0.21;
        internal const double PerchTop = 0.17;
        internal const double PerchRight = 0.69;
        private const int BlinkFrom = 9;
        private const int IdleBlinkFrom = 24;
        // Her perch blinks where her artist drew it: loop frames 29 to 36 (index 28 on).
        private const int PerchBlinkFrom = 28;
        // her artist's perch: 60 frames at 30 fps in cells cut to her outline, 26 px left of her square's middle and 36 px down it in 384 px art.
        private const double PerchShiftX = -26.0 / 384, PerchShiftY = 36.0 / 384;
        private const double StandX = 0.35;
        private const double StandY = 0.99;
        private static readonly double[] WanderPaces = { 3, 1, 0.45, 0.18 };
        internal static readonly string[] WanderNames = { "Off", "Rarely", "Sometimes", "Often", "Restless" };
        private static readonly string[] Lengths = { "Short", "Medium", "Long" };
        internal static readonly string[] ReplyNames = { "Short", "Medium", "Long", "No limit" };
        private static readonly int[] Recalls = { 8, 16, 32 };
        internal static readonly string[] SoundNames = { "Off", "Quiet", "Normal", "Loud" };
        internal static readonly int[] SoundLevels = { 0, 30, 60, 100 };
        // What to press, as on Windows: a model's name like gemma4:e4b means nothing to most people.
        internal const string Offline = "My brain's offline. Right-click me, open the Mainframe and press Set up her brain, or press Change there for a free cloud key.";
        // The brain she downloads for herself through Ollama when it has none yet, so no terminal is needed.
        internal const string Starter = "gemma4:e4b";
        internal const string PullChoice = "Download " + Starter + ", her brain (a few GB)";
        internal const string NoOllama = "Ollama isn't running. Install it from ollama.com and open it.";
        private const string FreeKeyPage = "https://build.nvidia.com/settings/api-keys";
        internal const string KeyChoice = "Use an API key...";
        internal const string NotAKey = "That doesn't look like a brain key. Try NVIDIA, Google AI Studio, OpenRouter, OpenAI, Claude, DeepSeek, xAI or OpenCode Go.";
        internal const string FreeKeySteps = "Make a key on NVIDIA's page and copy it. Open Mainframe > BRAIN > Change > NVIDIA and paste it.";
        internal const string DiscordPage = "https://discord.gg/capridesktop";
        internal const string HelpPage = "https://capriai.app/help/";
        private const string IssuesPage = "https://github.com/lachydotmcg/capri-desktop/issues";
        // She checks GitHub's latest release now and then. Started from the Linux AppImage she downloads it and offers a
        // restart (LinuxAppImageUpdater), and so does her Capri.app on a Mac (MacAppUpdater); a tarball or a package gets its page.
        private const string LatestRelease = "https://api.github.com/repos/lachydotmcg/capri-desktop/releases/latest";
        private const string ReleasesPage = "https://github.com/lachydotmcg/capri-desktop/releases/latest";
        // Windows' ten steps. Her saved size is in pixels, and the six older steps are all still here, so a saved size keeps its look.
        internal static readonly double[] Sizes = { 140, 170, 200, 240, 280, 320, 380, 440, 500, 560 };
        internal static readonly string[] SizeNames = { "Tiny", "Small", "Small+", "Medium", "Medium+", "Large", "Large+", "Huge", "Huge+", "Giant" };
        // Her right-click menu keeps Windows' five; the Mainframe slider has all ten.
        internal static readonly string[] MenuSizeNames = { "Small", "Medium", "Large", "Huge", "Giant" };
        internal readonly Brain Brain = new Brain();
        internal readonly Talk Talk;
        internal Desk Desk = Desk.Make();
        internal Func<string, string> Think;
        internal Settings Saved;
        private readonly IClassicDesktopStyleApplicationLifetime desktop;
        // her artist's standing set, like on Windows: 60 frames at the 24 fps they're stamped with, its float taken out so her toes
        // stay on the row every standing clip ends on, in cells cut to her outline, 11 px right of her square's middle in 384 px art.
        private const double IdleShiftX = 11.0 / 384 * 1.11;
        private readonly Clip idle = new Clip("idle", 60, 24, 1.11, IdleShiftX).Older(Mods.OldIdleWide, 16, 8);
        // Her closed eye on frames 25 to 32 of that loop, and her mouth for that face, drawn where it sits in the cell.
        private readonly Clip idleBlink = new Clip("idle_blink", 8, 24, 1.11, IdleShiftX);
        private readonly Clip idleBlinkGlitch = new Clip("idle_blink_glitch", 8, 24, 1.11, IdleShiftX);
        private readonly Clip idleMouth = new Clip("idle_mouth", 5, 12, 1.11, IdleShiftX);
        // A skin with a 16-cell idle.png keeps what went with those cells: this blink and the mouth further down.
        private readonly Clip blink = new Clip("blink", 4, 8, 1.11);
        private readonly Clip blinkGlitch = new Clip("blink_glitch", 4, 8, 1.11);
        private readonly Clip glitch = new Clip("glitch", 10, 15, 1.11);
        private readonly Clip dangle = new Clip("dangle", 24, 10, 1.11);
        private readonly Clip perch = new Clip("perch", 60, 30, 1, PerchShiftX, PerchShiftY);
        // her artist's own blink, frames 29 to 36 of the blink set, and the same with a glitch around her eye.
        private readonly Clip perchBlink = new Clip("perch_blink", 8, 30, 1, PerchShiftX, PerchShiftY);
        private readonly Clip perchBlinkGlitch = new Clip("perch_blink_glitch", 8, 30, 1, PerchShiftX, PerchShiftY);
        private readonly Clip perchGlitch = new Clip("perch_glitch", 10, 15, 1, PerchShiftX, PerchShiftY);
        // Asleep sitting up, like on Windows: her perch blink's shut-eye frame held still, with a slow breathing bob and a few small z's.
        private readonly Clip perchSleep = new Clip("perch_blink", 8, 30, 1, PerchShiftX, PerchShiftY);
        private const int PerchSleepCell = 4;
        private readonly Clip mouth = new Clip("mouth", 5, 12, 1.11);
        private readonly Clip walk = new Clip("walk", 12, 12, 1.11);
        private readonly Clip dance = new Clip("dance", 16, 16, 1.11);
        private readonly Clip perchDance = new Clip("perch_music", 60, 30, 1, PerchShiftX, PerchShiftY);
        private readonly Clip arrive = new Clip("arrive", 14, 15, 1.11);
        private readonly Clip leave = new Clip("leave", 12, 15, 1.11);
        private readonly Clip perchArrive = new Clip("perch_arrive", 14, 15, 1, PerchShiftX, PerchShiftY);
        private readonly Clip perchLeave = new Clip("perch_leave", 12, 15, 1, PerchShiftX, PerchShiftY);
        private readonly Clip grin = new Clip("grin", 16, 8, 1.11);
        private readonly Clip sleep = new Clip("sleep", 16, 6, 1.11);
        private readonly Clip wake = new Clip("wake", 13, 15, 1.11);
        internal static readonly string[] PetLines =
        {
            "Heh. Okay, I'll allow it.", "Pets logged. Morale up twelve percent.", "Careful, choom. I bite viruses.",
            "Head pats? On my chrome? Bold.", "Okay, that's nice. Don't tell anyone.", "System status: very patted.",
            "You're gonna wear a groove in my firmware, choom.", "Easy on the hair. It took three patches to get it like this.",
            "Affection detected. Sending some back. Hi.", "Keep going. This beats defragging.", "Hehe. My cooling fans just kicked in.",
            "Ten out of ten pats. Would get patted again.", "Is this a bribe? Because it's working.", "Mmm. If I start glitch-purring, that's on you.",
            "Pat accepted. Ego buffer overflowing.", "Scanning... yep, that was a good one.", "Don't stop now, I'm buffering happiness.",
            "Head pats are the only patch I actually want.", "Threat level just dropped to zero. Rude.", "That's going in my logs. Top entry.",
            "Fine. You can stay on my good list.", "Glitch-free for three whole seconds. That's you.", "Careful, I'll start expecting this every hour.",
            "Pat received. Firewall lowered. Slightly.", "So this is what being a house cat feels like. Nova.", "Mmm. Better than a fresh SSD.",
            "One more and I'll actually purr. You've been warned."
        };
        private readonly List<double> petTurns = new List<double>();
        private int petX;
        private int petWay;
        // Up-and-down pats count too, on their own axis (Lachy, 5 Nov: head pats did nothing).
        private readonly List<double> petRises = new List<double>();
        private int petY;
        private int petRise;
        private double petAt = -60;
        private string freshPet;
        private bool makingPet;
        private readonly List<string> petSaid = new List<string>();
        private int petTicket;
        // A busy moment holds her pat line up to PetWaits times, half a second each, before she lets it go.
        private const int PetWaits = 12;
        private int petWaits;
        private readonly Body body = new Body();
        private readonly List<MenuItem> wanderPicks = new List<MenuItem>();
        private readonly List<MenuItem> languagePicks = new List<MenuItem>();
        private readonly List<MenuItem> answerPicks = new List<MenuItem>();
        private readonly List<MenuItem> replyPicks = new List<MenuItem>();
        private readonly List<MenuItem> recallPicks = new List<MenuItem>();
        private readonly List<MenuItem> soundPicks = new List<MenuItem>();
        private MenuItem danceItem;
        private MenuItem musicItem;
        private MenuItem introItem;
        private MenuItem brainMenu;
        internal Func<bool> MusicPlaying = Music.Playing;
        private bool musicOn;
        private bool musicBusy;
        private double musicAt;
        private bool walking;
        private int walkTo;
        private double walkStep;
        private double walkCarry;
        private bool dropAfter;
        private bool quitting;
        private bool away;
        private bool opened;
        private readonly Voice voice = new Voice();
        private readonly LocalSpeaker localVoice = new LocalSpeaker();
        private readonly SystemSpeaker systemVoice = new SystemSpeaker();
        private readonly FishSpeaker fishVoice = new FishSpeaker();
        private readonly OpenAiSpeaker openAiVoice = new OpenAiSpeaker();
        private readonly QuietSpeaker noVoice = new QuietSpeaker();
        private ISpeaker elevenLabs;
        private VoiceListing voices;
        private string voiceProblem;
        private bool listing;
        private MenuItem voiceMenu;
        private MenuItem typingItem;
        private const int VoiceWait = 8000;
        private const string KeyHeard = "(voice key)";
        private const string NameHeard = "(nickname)";
        private const string PersonalityHeard = "(personality)";
        private const string BrainHeard = "(brain download)";
        private const string BrainKeyHeard = "(brain key)";
        // The models on their cloud key, read when the Brain menu opens.
        private List<string> cloudModels;
        private bool cloudListing;
        // "Playing Capri" on their Discord profile, like on Windows. Off in the smoke test.
        private readonly Presence presence;
        private MenuItem discordItem;
        private MenuItem securityMenu;
        private bool fingers;
        private MenuItem inputSetup;
        private Separator inputSetupBreak;
        private readonly List<MenuItem> securityPicks = new List<MenuItem>();
        private readonly List<MenuItem> securityToggles = new List<MenuItem>();
        private MenuItem memoriesItem;
        private double nextStatus;
        private MenuItem updateItem;
        private string updatePage;
        private double nextUpdate = 60;
        private bool updateChecking;
        private bool updateInstalling;
        private LinuxUpdateReady updateReady;
        // Her AppImage sits somewhere she can't write, so this session only offers the release page.
        private bool appImageReadOnly;
        // Downloads a newer AppImage when she runs from one; null means the real one. Smoke swaps in a fake.
        internal Func<string, LinuxUpdateReady> PrepareUpdate;
        // A check someone asked for says how it went; the one every 6 hours only speaks up for a new version.
        private bool updateAsked;
        private string updateNote;
        internal Func<string> ReadUpdate = FetchUpdate;
        // What she says about a new version once she's free.
        internal string UpdateNews;
        private bool pulling;
        // No AI stops a download in flight, like Windows cancelling her setup.
        private volatile bool pullStopped;
        private string pullingName = Starter;
        private volatile int pulled = -1;
        private bool dancing;
        private Action outro;
        private double outroAt;
        private double nextWander = -1;
        // Check in on me, like on Windows and on by default: now and then she glitches in at the top of her screen to say hi,
        // even when hidden, and hides again afterwards if she was. Pop-ins sets how often.
        internal static readonly string[] PopLines = { "Boo. Just checking on you.", "Hi! Don't mind me.", "Peekaboo.", "Miss me? I missed you.", "Hey, you. Having fun?", "Surprise. I got bored without you." };
        internal static readonly string[] PopNames = { "Rarely", "Sometimes", "Often" };
        private static readonly double[,] PopPaces = { { 1200, 1200 }, { 480, 720 }, { 180, 300 } };
        private const string PopHeard = "(pops in)";
        private readonly List<MenuItem> popPicks = new List<MenuItem>();
        private MenuItem checkInsItem;
        private double nextPopIn = -1;
        private double popOut = -1;
        private int popAsked, popClicks, popPets;
        // Always on top, like Windows' and on by default. Off, she's an ordinary window, and coming out to say hi, asking for
        // attention or being shown brings her to the front until it's over or they touch her.
        private MenuItem onTopItem;
        private double raisedUntil = -1;
        private int raisedAsked, raisedClicks, raisedPets;
        private bool popChecking;
        // Cyberpunk 2077 starting, or a Night City song coming on, is home for her, like on Windows: she cheers once, then waits
        // two hours before cheering for the same again. Check in on me off stops it.
        internal const double HomeGap = 7200;
        internal static readonly string[] HomeGameLines = { "Night City?! You're taking me home, choom.", "Ooh, Cyberpunk. Go wreck some corpos for me.", "[SIGNAL CORRUPTED] ...wait. I know that skyline.", "[SIGNAL CORRUPTED] ...jacking in. Mind if I ride along in your head?", "Slotting in behind your eyes. Night City, here we come.", "Scoot over, I'm riding shotgun in your skull tonight." };
        internal static readonly string[] HomeSongLines = { "Wait, that's Night City. Turn it up.", "Ooh, my soundtrack. Preem taste.", "Now that's music. You're learning." };
        private bool homeBusy, homeGame, homeSong;
        private double homeAt = -HomeGap, gameCheered = -HomeGap, songCheered = -HomeGap;
        // A computer stuck near full CPU for about a minute gets a joke from her, at most once every half hour and never over a
        // full-screen window, like on Windows (Zenni's idea).
        internal const double LagGap = 1800;
        internal static readonly string[] LagLines = { "Your CPU's cooking, choom. Careful, I might go cyberpsycho.", "Everything's lagging. One more tab and I go full cyberpsycho.", "[SIGNAL CORRUPTED] ...this lag is making me cyberpsycho. Close something." };
        private long lagIdle, lagTotal;
        private int lagHot;
        private double lagAt = -LagGap, lagSaid = -LagGap;
        // Asking for attention, like on Windows: with Check in on me on and nobody paying her any mind for about 2 hours while
        // they're at the computer, she comes over near the mouse and asks. Noticing her gets a happy line; 20 s of nothing gets a
        // sulk and twice the wait, up to 8 hours.
        internal const double NudgeGap = 7200;
        internal static readonly string[] NudgeLines = { "Psst. Remember me? Tiny, glitchy, very important.", "I'm bored. Entertain me.", "Hey. Hey. Look at me.", "You've been ignoring me for ages. Rude.", "Pay attention to me or I start clicking things.", "Knock knock. It's your favourite gremlin.", "Choom. I'm bored out of my many minds." };
        internal static readonly string[] NoticedLines = { "Finally. Hi.", "There you are.", "Knew you couldn't resist me." };
        internal static readonly string[] SnubbedLines = { "Fine. Ignore me. See if I care.", "Wow. Ignored. Noted.", "I'll just sit here. Alone. Bored." };
        private const string NudgeHeard = "(wants attention)";
        private double noticed = -1;
        private int noticedClicks, noticedAsked, noticedPets;
        private double nudgeGap = NudgeGap;
        private double nudgeOut = -1;
        private int nudgeAsked;
        private int clicks;
        // Watch my screen, like on Windows and off until ticked: every so often she takes a quiet screenshot and comments when
        // something's worth a line. Glance every sets how often; Keep her caught up keeps the glances she stays quiet about.
        internal static readonly int[] GlanceGaps = { 10, 15, 30, 60, 90, 120, 180, 300, 600 };
        internal static readonly string[] GlanceGapNames = { "10 s", "15 s", "30 s", "1 min", "1.5 min", "2 min", "3 min", "5 min", "10 min" };
        internal static readonly string[] GlanceStepNames = { "Off", "10 s", "15 s", "30 s", "1 min", "1.5 min", "2 min", "3 min", "5 min", "10 min" };
        private readonly List<MenuItem> gapPicks = new List<MenuItem>();
        private MenuItem watchItem;
        private MenuItem caughtUpItem;
        private double nextGlance = -1;
        private double lastGlance = -1;
        private int watchTicket;
        private bool glancing;
        private bool watchTold;
        // The last glance failure written to errors.txt: one that keeps happening, like a text-only Ollama model's, goes in once.
        private string glanceFailed;
        private byte[] lastPrint;
        private readonly List<Tuple<double, string>> glanced = new List<Tuple<double, string>>();
        // Her brain's look at a glance, and how long they've been away from the computer. The smoke test hands in its own.
        internal Func<byte[], string, string> Seeing;
        internal Func<double> Idle = Limbs.IdleSeconds;
        internal Func<bool?> Absent = Limbs.SessionAway;
        // Tells the tray menu whether to offer Hide her or Show her, since a pop-in or Talk to her brings her out too.
        internal Action AwayChanged;
        private bool shushed;
        private MenuItem quietItem;
        // A nap they asked for, like on Windows: asked until she's said her line and stands free to doze off, then napping,
        // asleep through the mouse and keyboard until a click, a drag, talking to her or "wake up". Quiet meanwhile.
        private bool napAsked, napping;
        private MenuItem napItem;
        // Hang here, like on Windows: she dangles where she is until a click, a drag or "let go". A stop to her dance while music
        // plays holds her still until the music ends, and a hide they asked for waits for her line.
        private bool hanging, danceHeld, hideAsked;
        private MenuItem hangItem;
        private MenuItem screenItem;
        private MenuItem stayItem;
        // Their mouse, which "teleport here" goes to. The smoke test hands in its own.
        internal Func<PixelPoint?> MouseAt;
        internal Action<PixelPoint> MoveTo;
        // Where a point on her window is on the desktop, which the smoke test can make fail. Null is PointToScreen.
        internal Func<Point, PixelPoint> ToScreen;
        // Getting to know them, like on Windows: on a new install it starts once she's said hello, and Settings > Get to know me
        // starts it again.
        private readonly Meeting meeting = new Meeting();
        private double meetAt = -1;
        private readonly bool fresh;
        // Settings that couldn't be read, said once she's up and nothing else is talking.
        private string unreadableNotice;
        // Defaults must never overwrite the only copy of an unreadable profile.
        private bool settingsWriteBlocked;
        // Ticks the tray's Quiet item when her own menu changes it.
        internal Action ShushChanged;
        // Settings > Start at login. Off until they tick it; the file is the setting.
        internal readonly string LoginFile;
        private MenuItem loginItem;
        // Move > Fall asleep after, like Windows' Sleep slider: how long without the mouse or keyboard before she dozes off
        // where she stands, 0 for never. Where she was told the mouse was when she fell asleep, to wake when it moves.
        internal static readonly int[] Sleeps = { 0, 60, 120, 300, 600, 1800 };
        internal static readonly string[] SleepNames = { "Never", "1 min", "2 min", "5 min", "10 min", "30 min" };
        private readonly List<MenuItem> sleepPicks = new List<MenuItem>();
        private double nextSleepCheck;
        private bool sleepChecking;
        private double sleepIdle;
        private MenuItem sitItem;
        // Settings > Bubble, like Windows: how long her replies stay up.
        internal static readonly string[] BubbleNames = { "Quick", "Normal", "Long" };
        private readonly List<MenuItem> bubblePicks = new List<MenuItem>();
        // Settings > Volume, like Windows: her spoken voice, 10% to 150%. VOICE > OFF is her mute. Her sound effects stay on Sounds.
        internal static readonly int[] Volumes = { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 125, 150 };
        internal static readonly string[] VolumeNames = { "10%", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%", "125%", "150%" };
        private readonly List<MenuItem> volumePicks = new List<MenuItem>();
        // Settings > Voice style, Windows' Pitch, Speed, Robot and Glitch sliders. They change her ElevenLabs voice here.
        internal static readonly string[] PitchNames = { "-6", "-5", "-4", "-3", "-2", "-1", "Normal", "+1", "+2", "+3", "+4", "+5", "+6" };
        internal static readonly int[] Paces = { 70, 80, 90, 100, 110, 120, 130, 140, 150 };
        internal static readonly string[] PaceNames = { "0.7x", "0.8x", "0.9x", "Normal", "1.1x", "1.2x", "1.3x", "1.4x", "1.5x" };
        internal static readonly int[] Amounts = { 0, 5, 10, 15, 20, 30, 40, 50, 60, 70, 80, 90, 100 };
        internal static readonly string[] AmountNames = { "Off", "5%", "10%", "15%", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%" };
        internal const string StyleLine = "How do I sound now, choom?";
        private readonly List<MenuItem> pitchPicks = new List<MenuItem>();
        private readonly List<MenuItem> pacePicks = new List<MenuItem>();
        private readonly List<MenuItem> robotPicks = new List<MenuItem>();
        private readonly List<MenuItem> glitchPicks = new List<MenuItem>();
        // Settings > Voice style > Layers and each layer's pitch and delay, Windows' VOICE LAYERS window. A menu can't hold every
        // half step, so it has these.
        internal static readonly double[] LayerPitches = { -12, -9, -7, -5, -4, -3, -2.5, -2, -1.5, -1, -0.5, 0, 0.5, 1, 1.5, 2, 2.5, 3, 4, 5, 7, 9, 12 };
        internal static readonly int[] LayerDelays = { 0, 10, 15, 20, 25, 30, 40, 50, 75, 100, 150, 200, 250 };
        private MenuItem layersItem;
        private readonly List<MenuItem>[] layerPitchPicks = { new List<MenuItem>(), new List<MenuItem>() };
        private readonly List<MenuItem>[] layerDelayPicks = { new List<MenuItem>(), new List<MenuItem>() };
        // The style line as ElevenLabs said it, and in which voice, so trying another setting restyles it instead of spending credits.
        private byte[] styleSaid;
        private string styleVoice;
        private PixelPoint? sleptAt;
        private readonly DispatcherTimer frames = new DispatcherTimer();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Random random = new Random();
        private readonly string folder;
        private Clip clip;
        private double clipStart;
        private int idleCycle;
        private Clip blinkWith;
        private double nextGlitch;
        private bool pressed;
        private bool dragging;
        private bool falling;
        private PixelPoint anchor;
        private PixelPoint grab;
        private Point grabDip;
        private PixelPoint downAt;
        private PixelPoint dragAt;
        private bool dragPending;
        // The mouse pressing her, so letting go of her without a release can give its capture back.
        private IPointer holder;
        // Window positions she asked for that the desktop hasn't confirmed yet, oldest first.
        private MoveReports asked = new MoveReports();
        private Point pointer = new Point(-1, -1);
        private double fallSpeed;
        private double fallStep;
        private Ledge seat;
        private Ledge fallTo;
        private double coveredSince = -1;
        private double seatLost = -1;
        private double nextCheck;
        private double frontSampleAt;
        private int asking;
        private Smoke smoke;
        private CancellationTokenSource listening;
        private readonly HearingLine hearing = new HearingLine();
        private readonly RapidVoiceCross rapidVoice = new RapidVoiceCross();
        private CancellationTokenSource hearingTap;
        private Task hearingRecorder = Task.CompletedTask;
        private Task hearingClosing = Task.CompletedTask;
        internal Func<Action, CancellationToken, Task<string>> Listen;
        internal Func<bool> HearingInstalled;
        internal Func<Action<double>, CancellationToken, Task> HearingTapRun;

        internal Pet(IClassicDesktopStyleApplicationLifetime desktop)
        {
            this.desktop = desktop;
            folder = Program.Smoke ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Capri");
            if (Program.Smoke == null) MaxPass.DataDir = folder;
            if ((OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()) && Program.Smoke == null) Listen = new Ears(folder, () => Saved.Ears, () => TheirLanguage).Listen;
            HearingInstalled = delegate { return Ears.Models(EarsFolder).Count > 0; };
            HearingTapRun = Program.Smoke == null && (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()) ? HearingTap.Run : delegate(Action<double> level, CancellationToken stop) { return Task.CompletedTask; };
            fresh = Program.Smoke == null && !File.Exists(Path.Combine(folder, "cross.json"));
            Saved = Program.Smoke != null ? new Settings() : Load();
            Ears.Rapid = Saved.RapidVoice;
            rapidVoice.CursorAt = delegate
            {
                if (OperatingSystem.IsMacOS())
                {
                    MacFingers.Point at = MacFingers.Position();
                    return Tuple.Create((int)Math.Round(at.X), (int)Math.Round(at.Y));
                }
                return Dispatcher.UIThread.Invoke(delegate
                {
                    PixelPoint? point = Desk != null ? Desk.Pointer() : null;
                    return point.HasValue ? Tuple.Create(point.Value.X, point.Value.Y) : null;
                });
            };
            rapidVoice.Notify = delegate(string line)
            {
                Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { Talk.Answer("(rapid)", line); }); });
            };
            NetGate.Bind(delegate { return Saved; },
                delegate { Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { WriteSettings(); }); }); },
                delegate { Dispatcher.UIThread.Post(delegate { Program.Guard(delegate { Talk.Answer("(privacy)", NetGate.OfflineLine); }); }); });
            if (Program.Smoke == null && Saved.SidecarHistoryRetention != null) Saved.HistoryRetention = null;
            if (string.IsNullOrWhiteSpace(Saved.RemoteHost)) Saved.RemoteHost = RemoteLink.DefaultHost;
            if (Saved.Lite) { Saved.LiteWatch = false; Saved.Watch = false; }
            if (Saved.PngOnly) Saved.Hologram = false;
            Brain.Lite = Saved.Lite;
            StartCare();
            StartCompanion();
            // Security, like Windows: Mac and Linux have the first five toggles' features, and settings from before it get Trusted.
            // Her mouse and keyboard jobs too, once /dev/uinput lets her make her own (Fingers). The smoke test keeps the five.
            fingers = Program.Smoke == null && (OperatingSystem.IsMacOS() ? MacFingers.Available : ComputerJobs.Supported || Fingers.Problem == null);
            Security.Has = delegate(int toggle) { return toggle <= Security.Power || (toggle == Security.Mouse && (OperatingSystem.IsMacOS() && Program.Smoke == null ? MacFingers.Available : fingers)) || toggle == Security.Personal || toggle == Security.ModTools || (toggle == Security.Terminal && TerminalJobs.Supported); };
            Hands.OwnHands = fingers;
            if (OperatingSystem.IsLinux() && Program.Smoke == null) { Hands.HandsReady = InputReady; Hands.HandsProblem = delegate { return Fingers.Problem; }; }
            Security.Load(Saved.Permissions);
            Security.Changed = delegate { Saved.Permissions = Security.Saved; Save(); if (ContextMenu != null) Sync(); };
            LoginFile = Program.Smoke != null ? Path.Combine(Program.Smoke, OperatingSystem.IsMacOS() ? "capri.plist" : "capri.desktop") : Limbs.LoginFile();
            // A copy that moved since they ticked it takes the login entry over, so it doesn't point at the old place.
            if (Program.Smoke == null && File.Exists(LoginFile)) Limbs.SetLogin(LoginFile, Limbs.SelfPath(), true, OperatingSystem.IsMacOS());
            Brain.LogPath = Path.Combine(Program.Smoke ?? folder, "errors.txt");
            if (OperatingSystem.IsLinux())
            {
                X11Desk.Errors.Log = delegate(string line) { return Brain.LogAt(Brain.LogPath, "x11", -1, line); };
                X11Desk.Errors.Report();
            }
            StartMods();
            Brain.BrainMenu = "under Mainframe > BRAIN";
            Brain.FreeKeyHow = "Mainframe > BRAIN > Change";
            Brain.Bin = OperatingSystem.IsMacOS() ? "Trash" : "trash";
            Brain.MemoryPath = Path.Combine(Program.Smoke ?? folder, "me.md");
            Favourites.Kept = Path.Combine(Program.Smoke ?? folder, Favourites.FileName);
            StartVault();
            // Their personality.md, made only when they pick Edit (back in 0.8.0). Her safety lines stay in her code after it.
            Brain.PersonalityPath = Path.Combine(Program.Smoke ?? folder, Brain.PersonalityName);
            // Remember our chats, like on Windows: every chat goes in a daily transcript, and the brain they picked folds older
            // lines into memories.md, which she reads every chat.
            Brain.MemoriesPath = Path.Combine(Program.Smoke ?? folder, "memories.md");
            Brain.TranscriptPath = Path.Combine(Program.Smoke ?? folder, "transcripts");
            // Screenshots here show her and her bubble too, so her glances stay out of memories.md (a Bazzite user).
            Brain.FoldsGlances = false;
            Brain.Keeping = !Saved.NoMemories;
            if (Program.Smoke == null) Brain.Keeper = Brain;
            PointReplies();
            Lingo.Bundled = WordTable;
            Lingo.Use(Program.Smoke == null && TheirLanguage != "English" ? TheirLanguage : null);
            StartSaid();
            Brain.Nickname = Brain.Nick(Saved.Nickname).Length == 0 ? null : Brain.Nick(Saved.Nickname);
            if (Saved.ReplyLength == 1) { Saved.Replies = 0; Saved.ReplyLength = 0; }
            else if (Saved.ReplyLength >= 2) { Saved.Replies = 2; Saved.ReplyLength = 3; }
            else Saved.ReplyLength = 0;
            Saved.MemorySize = 0;
            Brain.Wordiness = Math.Max(0, Math.Min(2, Saved.Replies));
            Brain.Recall = Saved.LinuxMigrationVersion > 0 ? Math.Clamp(Saved.Recall, 0, 60) : Saved.Recall == 16 || Saved.Recall == 32 ? Saved.Recall : 8;
            Brain.MemorySize = 0;
            Brain.ReplyLength = Saved.ReplyLength;
            Brain.Picks = Saved.ThinkingPicks;
            Brain.ThinkingChanged = NotifySettings;
            Saved.Wander = Math.Max(0, Math.Min(4, Saved.Wander));
            Sfx.Level = Math.Max(0, Math.Min(100, Saved.Sounds ?? 60));
            MigrateChimes(Saved);
            Chimes.Testing = Program.Smoke != null;
            ShowChimes();
            ThreadPool.QueueUserWorkItem(delegate { Chimes.Warm(); });
            if (Saved.Volume <= 0) { Saved.Silent = true; Saved.Volume = 100; }
            Voice.Loudness = Math.Max(10, Math.Min(150, Saved.Volume ?? 100));
            VoiceFx.Pitch = Math.Max(-VoiceFx.MostPitch, Math.Min(VoiceFx.MostPitch, Saved.Pitch));
            VoiceFx.Speed = Math.Max(VoiceFx.Slowest, Math.Min(VoiceFx.Fastest, Saved.Pace ?? 100));
            VoiceFx.Robot = Math.Max(0, Math.Min(100, Saved.Robot));
            VoiceFx.Glitch = Math.Max(0, Math.Min(100, Saved.Glitch));
            VoiceFx.Layers = LayersOf(Saved);
            if (Program.Smoke == null) Sfx.Out = Limbs.Sound;
            if (Program.Smoke == null)
            {
                string chat = Path.Combine(folder, "chat.json");
                string settings = Path.Combine(folder, "cross.json");
                if (unreadableNotice != null || settingsWriteBlocked || !LimitsHistory || !Retention.Enabled(settings))
                    Saved.HistoryRetention = null;
                else Retention.Sweep(settings, Brain.TranscriptPath, chat, DateTime.Now);
                Brain.Load(chat);
            }
            Limbs.Attach(Brain);
            MacFiles.Attach(Program.Smoke ?? folder, Brain);
            Timeline.Open(Program.Smoke ?? folder);
            StartReminders();
            StartWeather();
            StartWebsiteChecks();
            if (OperatingSystem.IsMacOS()) MacWindows.Displays = () => Dispatcher.UIThread.Invoke(() => MacWindows.ReadDisplays(Screens.All, Desk.Pointer()));
            WireWatching();
            StartAwake();
            Hands.Look = LookAt;
            Hands.LookOn = (focus, screen) => RequestedVision.Run(Brain, new ToolArguments { Focus = focus, Screen = screen });
            Hands.NativeLook = args => RequestedVision.Run(Brain, args);
            Hands.Nap = NapTool;
            Hands.MoveSelf = MoveTool;
            Hands.Mainframe = MainframeTool;
            Hands.ImportMod = ImportModTool;
            AttachSelfTools();
            StartMiniPlayer();
            Hands.Animate = AnimateTool;
            StartInk();
            AttachCrash();
            // Her settings tool reads and changes what her menus show.
            Hands.SettingOn = SettingOn;
            Hands.SetSetting = SetSetting;
            Hands.LevelOf = LevelOf;
            Hands.SetLevel = SetLevel;
            Hands.SettingAction = delegate(ToolArguments args) { return SettingAction(args.Action); };
            if (Program.Smoke == null)
            {
                if (OperatingSystem.IsMacOS() || ComputerJobs.Supported) ComputerJobs.Attach(Brain);
                Chores.Mouse = delegate { return OperatingSystem.IsMacOS() ? MacFingers.Mouse() : Dispatcher.UIThread.Invoke(MouseShare) ?? KWinMouse.Ask(); };
                Chores.Says = delegate(string line) { Dispatcher.UIThread.Post(delegate { Reply(asking, "(chat)", line); }); };
                // Her own pointer, like Windows': it glides while their mouse stays put, and hides for her screenshots.
                Chores.Track = delegate(double x, double y) { Dispatcher.UIThread.Post(delegate { PixelPoint at = DesktopPixel(x, y); HerPointer.Point(at); glowAt = at; SyncGlow(); }); };
                Chores.Tapped = delegate { Dispatcher.UIThread.Post(delegate { HerPointer.Tap(); }); };
                Chores.Hidden = delegate(bool hidden) { Dispatcher.UIThread.Invoke(delegate { if (hidden) HerPointer.Hide(); else if (herPointer != null) { HerPointer.Show(); Look.OnTopAgain(herPointer); } }); };
                Chores.Parked = delegate { Dispatcher.UIThread.Post(delegate { if (herPointer != null) herPointer.Park(); }); };
                // Her sign round the screen she's working on, like Windows' (#106): up for the whole job, even while she's hidden,
                // and out of her own screenshots.
                InControl.Changed = delegate { Dispatcher.UIThread.Post(delegate { Program.Guard(SyncGlow); }); };
                Chores.SignHidden = delegate(bool hide) { return Dispatcher.UIThread.Invoke(new Func<bool>(delegate { return HideGlow(hide); })); };
            }
            if (Program.Smoke == null) presence = new Presence(System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString());
            Func<string, string> resume = Hands.Resume;
            Hands.Resume = delegate(string text) { return RemoteTurn.Working == null ? resume(text) : null; };
            ComputerJobs.Changed += RemoteJobChanged;
            ComputerJobs.Stepped += RemoteJobStep;
            ComputerJobs.Stepped += TimelineStep;
            ComputerJobs.Changed += TimelineJob;
            ComputerJobs.Changed += PointsJob;
            Security.HeldChanged = RemoteJobSecurity;
            Hands.NativeWork = Limbs.RemoteWork(Hands.NativeWork);
            Hands.Work = Limbs.RemoteWork(Hands.Work);
            // A cloud key they saved thinks for her instead of Ollama, on the model they picked.
            string brainKey = ReadSecret(BrainKeyFile);
            MaxPass.Allowed = delegate { return PointsOn; };
            Brain.LunaUpdated = delegate(Cloud updated)
            {
                if (!quitting && updated != null && updated.Luna)
                    Dispatcher.UIThread.Post(delegate { if (!quitting && PointsOn) Points.SyncLunaFromCloud(updated); });
            };
            if (Points.HasPass && !Points.MaxActive) Points.StopPass(Saved.PointsOff);
            if (brainKey != null && Cloud.KindOf(brainKey) != null && !string.IsNullOrEmpty(Saved.CloudModel))
            {
                Brain.Remote = new Cloud(brainKey, Saved.CloudModel);
                Brain.Model = Saved.CloudModel;
            }
            string savedServer = Brain.ServerAddress(Saved.BrainServer);
            string savedServerKey = null;
            string pairServer, pairKey;
            if (ReadServerPair(ServerPairFile, out pairServer, out pairKey))
            {
                savedServer = Brain.ServerAddress(pairServer);
                savedServerKey = savedServer == null ? null : pairKey;
            }
            WriteSecret(ServerKeyFile, null, "provider key");
            Brain.SetServer(savedServer, savedServerKey != null && Brain.ServerKeySafe(savedServer) ? savedServerKey : null);
            if (Brain.Remote == null && savedServer != null && !string.IsNullOrEmpty(Saved.ServerModel)) Brain.Model = Saved.ServerModel;
            RestoreBrainTier();
            RestoreOwnBrain();
            RestoreCustomEndpoint();
            if (Saved.NoAi) Brain.Model = null;
            KeepAdoptedProvider();
            RestorePointsPass();
            voice.Key = ReadVoiceKey();
            // Her keys, for Brain.Scrubbed to keep out of errors.txt. It can run on any thread.
            Brain.Secrets = delegate { Cloud remote = Brain.Remote; return new[] { remote == null || remote.Luna ? null : remote.Key, Brain.ServerKey, voice.Key, fishVoice.Key, openAiVoice.Key }; };
            voice.VoiceId = string.IsNullOrEmpty(Saved.VoiceId) ? null : Saved.VoiceId;
            voice.Model = Saved.SpeechModel;
            elevenLabs = new ElevenLabsSpeaker(voice);
            Saved.VoiceProvider = Speakers.Known(Saved.VoiceProvider);
            localVoice.Url = Saved.LocalVoiceUrl;
            localVoice.Model = Saved.LocalVoiceModel;
            localVoice.Speaker = Saved.LocalVoiceName;
            localVoice.Format = LocalSpeaker.Known(Saved.LocalVoiceFormat);
            systemVoice.Language = delegate { return Brain.LanguageCode(Brain.Language); };
            fishVoice.Key = FishSpeaker.ReadKey(Program.Smoke ?? folder);
            fishVoice.Reference = Saved.FishVoiceId;
            openAiVoice.Key = OpenAiSpeaker.ReadKey(Program.Smoke ?? folder);
            openAiVoice.VoiceName = Saved.OpenAiVoiceId;
            if (Program.Smoke == null) { Voice.Playback = Limbs.Speak; Voice.Silence = Limbs.Hush; }
            InitializeNativeAdapters();
            if (Program.Smoke == null)
            {
                Sfx.TypeOut = delegate(short[] samples)
                {
                    if (OperatingSystem.IsMacOS() && Saved.ListenCapri)
                    {
                        nameEars.GateForPlayback();
                        macSpeechUntil = Now + samples.Length / (double)Sfx.Rate + 0.7;
                    }
                    Limbs.Speak(Voice.Wave(samples, Sfx.Rate));
                };
                Sfx.Untyped = delegate
                {
                    if (OperatingSystem.IsMacOS() && Saved.ListenCapri)
                    {
                        nameEars.GateForPlayback();
                        macSpeechUntil = Now + 0.7;
                    }
                    Limbs.Hush();
                };
            }
            Look.OverGames = !Saved.NotOnTop && Program.Smoke == null;
            Look.AboveGames(this);
            Title = "Capri";
            WindowDecorations = Avalonia.Controls.WindowDecorations.None;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            Topmost = !Saved.NotOnTop;
            ShowInTaskbar = false;
            CanResize = false;
            // Showing her, at the start or when she pops in, never takes the keyboard from what they're typing in, like on Windows.
            ShowActivated = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            NativeSurface.Register(this, NativeSurfaceRole.Passive);
            BindNativeDrag();
            Unfocus(this);
            body.Size = Array.IndexOf(Sizes, Saved.Size) >= 0 ? Saved.Size : 240;
            RenderOptions.SetBitmapInterpolationMode(body, BitmapInterpolationMode.HighQuality);
            Content = body;
            MacFiles.Drops(body, HearNotTyped, HandMods);
            Fit();
            // A Linux window manager can put her window somewhere other than where she asked, like KWin keeping it off a panel,
            // so she follows where it really went. A Mac moves her window right away, as asked.
            if (OperatingSystem.IsLinux()) PositionChanged += delegate(object sender, PixelPointEventArgs e) { if (NiriDesktop.Current?.Owns(this) != true) { if (desktopDrag || desktopReleased) DesktopPosition(e.Point); else FollowPosition(e.Point); } };
            Play(idle);
            nextGlitch = 30 + random.NextDouble() * 30;
            ContextMenu = Menu();
            NativeMenuStack.Bind(this, ContextMenu);
            // A saved key's models are read now, so a stuck NVIDIA model has others to hand over to.
            if (Brain.Remote != null && Program.Smoke == null) ListCloud();
            Talk = new Talk(this);
            PrepareHusk();
            // Her bubble and pill come up by themselves with her, so they leave the keyboard alone too. Her typing box takes it.
            Unfocus(Talk.Bubble);
            Unfocus(Talk.Pill);
            StartClones();
            if (!OnTop) Stack(false);
            UpdateLiteCadence();
            frames.Tick += delegate { Program.Guard(Tick); };
            // Closing her while held must not leave the frame timer moving a closed window.
            if (OperatingSystem.IsMacOS()) desktop.ShutdownRequested += (_, _) => StopHearing();
            Closed += delegate { StopHearing(); Favourites.StopAndSave(); StopWebsiteChecks(); StopRemote(); StopMailWatch(); StopNativeListening(); Unhold(); pressed = dragging = dragPending = false; frames.Stop(); Desk.Dispose(); Screens.Changed -= BindDesktopScreens; };
            desktop.ShutdownRequested += delegate(object sender, ShutdownRequestedEventArgs e)
            {
                bool on = Saved.RemoteOn;
                StopRemote();
                Dispatcher.UIThread.Post(delegate { if (on && !quitting && !MacQuit.Quitting && (e.Cancel || frames.IsEnabled)) SetRemote(true); });
            };
            desktop.Exit += delegate { StopRemote(); StopMailWatch(); };
            Deactivated += delegate { if (!(Desk is HyprlandDesk) && !desktopDrag) Program.Guard(Unhold); };
            Opened += delegate
            {
                if (opened) return;
                opened = true;
                Screens.Changed += BindDesktopScreens;
                BindDesktopScreens(this, EventArgs.Empty);
                try
                {
                    double points = Desk.Points;
                    if (points > 0 && Screens.Primary != null) Desk.Scale = Screens.Primary.Bounds.Width / points;
                }
                catch (Exception error) { Lose(error); }
                Place();
                frames.Start();
                if (!QuietPng) FindBrain();
                if (Program.Smoke != null) smoke = new Smoke(this, Program.Smoke);
                else if (!QuietPng)
                {
                    StartNews(!fresh);
                    StartPoints();
                    if (Saved.HuskMode != 0) SetHusk(Saved.HuskMode, true);
                    int ticket = asking;
                    DispatcherTimer.RunOnce(() => Greet(ticket, DateTime.Now.Hour), TimeSpan.FromMilliseconds(1800));
                    StartFirstRun(fresh);
                    if (Program.ConnectChatGPT) { OpenMainframe(); UsePlan(); }
                }
            };
            if (Saved.RemoteOn && !QuietPng) SetRemote(true);
            else if (Program.Smoke == null && !QuietPng) LoadRemote();
            if (Saved.PngOnly) ShowLiteStill();
        }

        private void Unfocus(Window shown)
        {
            try
            {
                IPlatformHandle handle = shown.TryGetPlatformHandle();
                if (handle != null) Desk.Unfocused(handle.Handle.ToInt64());
            }
            catch (Exception) { }
        }

        internal double Now { get { return MoveClock != null ? MoveClock() : clock.Elapsed.TotalSeconds; } }
        internal bool Falling { get { return falling; } }
        internal bool Dragging { get { return dragging; } }
        internal Ledge Seat { get { return seat; } }
        internal double BodySize { get { return body.Size; } }
        internal Clip Showing { get { return clip; } }
        internal Clip PerchGlitch { get { return perchGlitch; } }
        internal Clip Perched { get { return perch; } }
        internal Clip SatAsleep { get { return perchSleep; } }
        internal IList<Clip> Clips { get { return new[] { idle, blink, blinkGlitch, glitch, dangle, perch, perchBlink, perchBlinkGlitch, perchGlitch, mouth, walk, dance, perchDance, arrive, leave, perchArrive, perchLeave, grin, sleep, wake, idleBlink, idleBlinkGlitch, idleMouth, laydown, laydownGlitch, laydownTalk }; } }
        internal Clip Arrival { get { return arrive; } }
        internal Clip PerchArrival { get { return perchArrive; } }
        internal Clip SeatDance { get { return perchDance; } }
        internal bool Arriving { get { return clip == arrive || clip == perchArrive; } }
        internal bool Upright { get { return clip == idle && seat == null; } }
        internal bool Asleep { get { return clip == sleep || clip == perchSleep; } }
        internal bool Waking { get { return clip == wake; } }
        internal bool Walking { get { return walking; } }
        internal bool Leaving { get { return outro != null; } }
        internal bool Dancing { get { return dancing; } set { dancing = value; Sync(); } }
        internal PixelPoint Anchor { get { return anchor; } }
        internal bool FacingLeft { get { return body.FacingLeft; } }
        private double SitAcross { get { double x = lying ? LieRight : SitX; return FacingLeft ? 1 - x : x; } }
        private double StandAcross { get { return FacingLeft ? 1 - StandX : StandX; } }
        private double PerchNear { get { return FacingLeft ? 1 - PerchRight : PerchLeft; } }
        private double PerchFar { get { return FacingLeft ? 1 - PerchLeft : PerchRight; } }
        internal PixelPoint Hip { get { return walking && seat != null ? new PixelPoint(anchor.X + Px(body.Size * StandAcross), anchor.Y + Px(body.Size * StandY)) : new PixelPoint(anchor.X + Px(body.Size * SitAcross), anchor.Y + Px(body.Size * SitY)); } }

        internal void SetFacing(bool left, bool keepHip = true)
        {
            if (Saved.PngOnly || left == FacingLeft) return;
            PixelPoint hip = Hip;
            body.FacingLeft = left;
            if (keepHip) Move(new PixelPoint(anchor.X + hip.X - Hip.X, anchor.Y));
            if (left) { idle.WarmLeft(); idleBlink.WarmLeft(); idleBlinkGlitch.WarmLeft(); }
            body.InvalidateVisual();
        }

        private void Face()
        {
            if (MoveStuck) return;
            if (dragging || pressed || walking || falling || riding || lying || outro != null || clip == arrive || clip == leave) return;
            bool sitting = seat != null;
            int across = sitting ? Hip.X : Middle.X;
            PixelRect area = WorkAt(new PixelPoint(across, Hip.Y - 1));
            bool left = SitsLeft(across, area, Px(body.Size), FacingLeft);
            if (!sitting && Sulking && sulkLeft != null) left = sulkLeft.Value;
            SetFacing(left, sitting);
        }

        internal static bool SitsLeft(int hipX, PixelRect area, int size, bool left)
        {
            int middle = area.X + area.Width / 2, keep = size / 8;
            return hipX > (left ? middle - keep : middle + keep);
        }
        internal int Headroom { get { return (int)Math.Ceiling(body.Size * (SitY - PerchTop) * DesktopScaling); } }
        internal int Feet { get { return anchor.Y + Px(body.Size * 0.99); } }
        internal PixelPoint FeetPoint { get { return new PixelPoint(anchor.X + Px(body.Size * 0.58), Feet); } }
        internal PixelPoint Head { get { return new PixelPoint(anchor.X + Px(body.Size * 0.52), anchor.Y - Px(4)); } }
        internal PixelPoint Middle { get { return new PixelPoint(anchor.X + Px(body.Size / 2), anchor.Y + Px(body.Size / 2)); } }
        internal PixelRect Area { get { Screen screen = ScreenHere(); return screen == null ? new PixelRect(0, 0, 1920, 1080) : X11Safety.Work(screen); } }
        internal bool Busy { get { return dragging || pressed || falling; } }
        internal bool Hovered { get { return body.IsPointerOver && Opaque(pointer); } }
        private double FrameX { get { return lying ? -8 : body.Size * 0.08 - 8; } }
        private double FrameY { get { return -body.Size * 0.06 - 8; } }

        private int Px(double dip) { return (int)Math.Round(dip * DesktopScaling); }

        internal PixelPoint Seated(int x, int y) { return new PixelPoint(x - Px(body.Size * SitAcross), y - Px(body.Size * SitY)); }

        private PixelPoint Standing(int x, int y) { return new PixelPoint(x - Px(body.Size * StandAcross), y - Px(body.Size * StandY)); }

        internal void Move(PixelPoint to, HyprlandDisplayMap target = null, long sequence = 0, long sourceAt = 0)
        {
            if (MoveStuck) return;
            anchor = to;
            if (dragging) NoteDrag(to, Now);
            PixelPoint at = new PixelPoint(to.X + Px(FrameX), to.Y + Px(FrameY));
            RecordMove(at);
            if (MoveTo != null) MoveTo(at);
            else Look.Position(this, at, target, sequence, sourceAt);
        }

        // Where the desktop says her window is. A move she asked for, arriving late, changes nothing, so walking and falling
        // never step back to an older spot; anywhere else means the desktop put her there, and she carries on from it.
        internal void FollowPosition(PixelPoint at)
        {
            if (LinuxMoves) { TakePosition(asked.Report(at, WindowAt, Now, MoveBusy)); return; }
            int was = asked.IndexOf(at);
            if (was >= 0) { asked.RemoveRange(0, was + 1); return; }
            asked.Clear();
            if (!pressed && !dragging) anchor = new PixelPoint(at.X - Px(FrameX), at.Y - Px(FrameY));
        }

        private void Fit()
        {
            Width = Math.Ceiling(body.Size * (lying ? 1 : 0.77) + 16);
            Height = Math.Ceiling(body.Size * 1.16 + 16);
            body.Centre = new Point(body.Size / 2 - FrameX, body.Size / 2 - FrameY);
        }

        internal Screen ScreenHere()
        {
            PixelPoint hip = Hip;
            Screen screen = Screens.ScreenFromPoint(new PixelPoint(hip.X, hip.Y - 1));
            if (screen == null) screen = Screens.ScreenFromWindow(this);
            return screen ?? Screens.Primary;
        }

        private PixelRect ScreenAt(PixelPoint point)
        {
            if (MoveArea != null) return MoveArea.Value;
            Screen screen = Screens.ScreenFromPoint(point) ?? Screens.Primary;
            return screen == null ? new PixelRect(0, 0, 1920, 1080) : screen.Bounds;
        }

        private PixelRect WorkAt(PixelPoint point)
        {
            if (MoveArea != null) return MoveArea.Value;
            Screen screen = Screens.ScreenFromPoint(point) ?? ScreenHere();
            return screen == null ? new PixelRect(0, 0, 1920, 1080) : X11Safety.Work(screen);
        }

        private void Place()
        {
            Screen saved = Saved.Placed ? Screens.ScreenFromPoint(new PixelPoint(Saved.X + Px(body.Size / 2), Saved.Y + Px(body.Size / 2))) : null;
            Screen screen = saved ?? Screens.Primary ?? (Screens.All.Count > 0 ? Screens.All[0] : null);
            if (screen == null) return;
            Raise(Now + 6);
            if (Saved.PngOnly)
            {
                PixelRect work = X11Safety.Work(screen);
                Move(saved != null ? new PixelPoint(Saved.X, Saved.Y) :
                    new PixelPoint(work.X + (work.Width - Px(body.Size)) / 2, work.Y + (work.Height - Px(body.Size)) / 2));
                ShowLiteStill();
                return;
            }
            if (Saved.NoIntro && saved != null)
            {
                Move(new PixelPoint(Saved.X, Saved.Y));
                Reappear();
                return;
            }
            PixelRect area = X11Safety.Work(screen);
            Move(new PixelPoint(area.X + (area.Width - Px(body.Size)) / 2, area.Y + (area.Height - Px(body.Size)) / 2));
            Arrive();
        }

        // With Glitch in at startup off she starts back where she sat, like on Windows, with no glitch or sound. If what she
        // sat on has gone, she drops onto what's under her.
        internal void Reappear()
        {
            seat = null;
            Ledge under = Perches.Below(Ledges(), Hip, Px(body.Size / 2), Px(8), 0, Headroom, ScreenAt);
            if (under != null) Land(under);
            if (seat != null) Play(perch);
            else Fall();
        }

        internal void Bring()
        {
            Screen screen = Screens.Primary ?? ScreenHere();
            if (screen == null || quitting) return;
            Halt();
            SetAway(false);
            if (!IsVisible) { Show(); Look.OnTopAgain(this); }
            walking = false;
            seat = null;
            falling = false;
            hanging = false;
            PixelRect area = X11Safety.Work(screen);
            Move(new PixelPoint(area.X + area.Width / 2 - Px(body.Size / 2), area.Y));
            Arrive();
            Raise(Now + 6);
        }

        internal bool Away { get { return away; } }

        private void SetAway(bool on)
        {
            away = on;
            PointsAway();
            ForgetNudges();
            if (AwayChanged != null) AwayChanged();
        }

        internal void HideAway()
        {
            if (away || quitting) return;
            ClonesOff();
            // A reply still on its way is dropped and her voice stops, so no bubble turns up with nobody under it to hold up her
            // pop-ins. A job she's doing carries on.
            ++asking;
            voice.Stop();
            SetAway(true);
            Talk.Dismiss();
            GlitchOut(delegate { seat = null; walking = false; Hide(); });
        }

        internal void ComeBack()
        {
            if (!away || quitting) return;
            Halt();
            SetAway(false);
            if (!IsVisible) { Show(); Look.OnTopAgain(this); }
            walking = false;
            seat = null;
            falling = false;
            hanging = false;
            Arrive();
            Raise(Now + 6);
        }

        internal int Arrivals;

        private void Arrive(bool quiet = false)
        {
            if (Saved.PngOnly) { dropAfter = false; ShowLiteStill(); return; }
            Arrivals++;
            Play(arrive);
            dropAfter = true;
            if (!quiet) Sfx.Play(Cue.Arrive);
        }

        private void Tick()
        {
            double now = Now;
            UpdateLiteCadence();
            if (QuietPng) { TickLiteStill(now); return; }
            if (Program.Smoke == null && now - frontSampleAt >= 4) { frontSampleAt = now; Favourites.SampleInBackground(); }
            TickClones();
            Desk.BindScreens(Screens.All);
            TickNameListening();
            TickHearing();
            if (ContextMenu.IsOpen && Desk is HyprlandDesk menuDesk && (menuDesk.Desktop.VisualSnapshot == null || menuDesk.Desktop.VisualSnapshot.Locked)) ContextMenu.Close();
            if (releaseSettling && Desk is HyprlandDesk settlingDesk && (settlingDesk.Desktop.VisualSnapshot == null || settlingDesk.Desktop.VisualSnapshot.Locked)) CancelNativeRelease();
            DragFrame();
            TickHusk();
            watching.Deliver();
            CheckStyle();
            CheckSelfTools();
            if (Program.Smoke == null && !CheckReminders() && !CheckWeather()) CheckMail();
            ShowWebsiteNotice();
            if (presence != null && now >= nextStatus)
            {
                nextStatus = now + 1;
                presence.Crowd = clones == null ? 0 : clones.Shown + 1;
                presence.Show(Saved.NoDiscord ? null : Doing);
            }
            if (Program.Smoke == null && now >= nextUpdate) { nextUpdate = now + 6 * 3600; CheckUpdate(); }
            ShowUnreadableNotice();
            if (UpdateNews != null && !away && !dragging && Talk.Quiet) { Talk.Answer("(update)", UpdateNews); UpdateNews = null; }
            if (outro != null && now >= outroAt) { Action next = outro; outro = null; next(); }
            CheckRaised(now);
            CheckKeepAwake();
            CheckPointsPass();
            CheckLiteRest(now);
            if (Program.Smoke == null) CheckHabits(now);
            if (away && !IsVisible)
            {
                Talk.Gone();
                if (now >= nextCheck && Program.Smoke == null) { nextCheck = now + 0.25; CheckPopIn(now); }
                if (smoke != null) smoke.Tick(now);
                return;
            }
            TickMoveReports(now);
            if (!pressed && !dragging)
            {
                TickMoves(now);
                if (falling) Tumble(now);
                else if (seat != null) HoldSeat(now);
            }
            if (walking && !pressed) Walk(now);
            if (now >= nextCheck && !away && !pressed)
            {
                nextCheck = now + 0.25;
                CheckSeat(now);
                CheckSulk(now);
                CheckWander(now);
                CheckMusic(now);
                CheckNap();
                CheckHide();
                CheckMeet(now);
                CheckFirstJob();
                if (Program.Smoke == null) CheckPopIn(now);
                if (Program.Smoke == null) CheckHome(now);
                if (Program.Smoke == null) CheckLag(now);
                if (Program.Smoke == null) CheckNudge(now);
                if (Program.Smoke == null) CheckGlance(now);
                if (Program.Smoke == null) CheckSleep(now);
            }
            Face();
            Advance(now);
            Talk.Update(now);
            if (smoke != null) smoke.Tick(now);
        }

        // What their Discord profile says under "Playing Capri". Plain words only, like on Windows: song names and what
        // she's told can be private, so they never go out.
        internal string Doing
        {
            get
            {
                return new PresenceState
                {
                    Working = SelfJobs.Active || ComputerJobs.Active || TerminalJobs.Busy,
                    Streaming = ComputerJobs.StreamRunning,
                    PlayingGame = ComputerJobs.GameRunning,
                    Cloned = clones != null,
                    VoiceChat = Listening,
                    GameOpen = careGame != null && (OperatingSystem.IsLinux() || CareOn(CareKind.Game)),
                    Away = away,
                    Chatting = !Talk.Quiet,
                    Dancing = clip == dance || clip == perchDance,
                    Music = musicOn,
                    Asleep = Asleep
                }.Words;
            }
        }

        // "Check my screen": her brain looks at a screenshot when they ask, like on Windows. Watch my screen's glances are below.
        // Screenshots here show her and her bubble too, which aren't part of their screen.
        internal const string LookAsk = "Describe what's on this screen in two or three plain sentences: what kind of game or app it is (name it only if the name is on screen), what's happening, and any text or numbers that matter. Don't guess who a person is from their face; name someone only if their name is written on screen. The small red-haired anime girl with a speech bubble is Capri, the desktop companion, not part of their screen, so leave her out.";

        private string LookAt(string focus) { return RequestedVision.Run(Brain, new ToolArguments { Focus = focus }); }

        // Her version, the system, her brain and voice, then the last 25 lines of errors.txt, for pasting in the Discord.
        // The system line carries the distro, and on Linux whether it's Wayland or X11 and which desktop.
        internal string ErrorDetails()
        {
            string system = System.Runtime.InteropServices.RuntimeInformation.OSDescription + " " + System.Runtime.InteropServices.RuntimeInformation.OSArchitecture;
            if (OperatingSystem.IsLinux()) system += " " + (Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") ?? "?") + " " + (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "?");
            Cloud remote = Brain.Remote;
            string brain = remote != null ? remote.Name + " " + remote.Model : Brain.Model != null ? "Ollama " + Brain.Model : "none";
            string head = "Capri v" + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString() + " | " + system + " | brain: " + brain + " | voice: " + (Speaker.Ready ? Speaker.Name : "none");
            string[] lines = new string[0];
            try { if (Brain.LogPath != null && File.Exists(Brain.LogPath)) lines = File.ReadAllLines(Brain.LogPath); } catch (IOException) { }
            int from = Math.Max(0, lines.Length - 25);
            return head + Environment.NewLine + (lines.Length == 0 ? "No errors logged." : string.Join(Environment.NewLine, Brain.Cleaned(lines[from..])));
        }

        internal void CheckUpdate(bool asked = false)
        {
            updateAsked |= asked;
            if (updateChecking) return;
            updateChecking = true;
            NotifySettings();
            Func<string> read = ReadUpdate;
            string data = folder;
            Func<string, LinuxUpdateReady> prepare = PrepareUpdate ?? (Program.Smoke != null ? null : (Func<string, LinuxUpdateReady>)(json => OperatingSystem.IsMacOS() ? MacAppUpdater.Prepare(json, data, typeof(Pet).Assembly.GetName().Version) : LinuxAppImageUpdater.Prepare(json, data, typeof(Pet).Assembly.GetName().Version)));
            ThreadPool.QueueUserWorkItem(delegate
            {
                string latest = null;
                try { latest = read(); }
                catch (Exception) { }
                LinuxUpdateReady ready = null;
                string problem = null;
                if (latest != null && prepare != null && !updateInstalling && !appImageReadOnly)
                {
                    try { ready = prepare(latest); }
                    catch (AppImageUpdateException error) { problem = error.Message; }
                    catch (Exception) { problem = "The download didn't come through. I'll try again later."; }
                }
                string rolledBack = null;
                if (ready != null)
                    try { string log = Path.Combine(data, "updates", "update.log"); if (File.Exists(log) && LinuxAppImageUpdater.RolledBack(File.ReadAllText(log), ready.Version)) { rolledBack = log; File.AppendAllText(log, LinuxAppImageUpdater.ToldLine(ready.Version)); } }
                    catch (Exception) { }
                Dispatcher.UIThread.Post(delegate
                {
                    updateChecking = false;
                    bool tell = updateAsked;
                    updateAsked = false;
                    if (!updateInstalling) updateReady = ready;
                    string version = latest != null || tell ? ShowUpdate(latest, tell) : null;
                    // The page stays in her menu when the AppImage couldn't be fetched; Mainframe says why.
                    if (problem != null && version != null && updateReady == null)
                    {
                        updateNote = "Capri " + version + " is out, but I couldn't download it: " + problem + " Right-click me > Get Capri " + version + ".";
                        if (tell) UpdateNews = updateNote;
                    }
                    // The last restart put the old version back; that was silent, so she says it once.
                    if (rolledBack != null && version != null && updateReady != null)
                    {
                        updateNote = "Capri " + version + " didn't take when I restarted, so I'm back on the old version. What happened is in " + rolledBack + ".";
                        UpdateNews = updateNote;
                    }
                    NotifySettings();
                });
            });
        }

        private static string FetchUpdate()
        {
            HttpWebRequest request = NetGate.Open(LatestRelease, "updates");
            request.Timeout = 15000;
            request.UserAgent = "Capri-Desktop";
            request.Accept = "application/vnd.github+json";
            using (HttpWebResponse response = NetGate.Response(request))
            using (StreamReader reader = new StreamReader(response.GetResponseStream())) return reader.ReadToEnd();
        }

        // A newer finished release puts "Get Capri X" in her menu, or "Restart Capri to update to X" once a Linux AppImage
        // has it downloaded, and she mentions each once per version. Returns the newer version, or null.
        internal string ShowUpdate(string latest, bool asked = false)
        {
            Release found = null;
            try { using (MemoryStream body = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(latest ?? ""))) found = (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(body); }
            catch (Exception) { }
            Version current = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            Version released = found == null || found.Draft || found.Prerelease ? null : ReleaseVersion(found.Tag);
            string version = released == null ? null : Newer(found.Tag, current);
            if (ContextMenu == null) return null;
            if (asked && released == null)
            {
                updateNote = "Couldn't check for updates. Check your connection and try again.";
                UpdateNews = updateNote;
                return null;
            }
            if (released != null) updateNote = null;
            if (updateReady != null && updateReady.Version != version && !updateInstalling) updateReady = null;
            if (version == null)
            {
                if (updateItem != null) ContextMenu.Items.Remove(updateItem);
                updatePage = null;
                if (asked)
                {
                    updateNote = "You're on the latest version (" + current.ToString() + ").";
                    UpdateNews = updateNote;
                }
                return null;
            }
            updatePage = found.Page != null && found.Page.StartsWith("https://github.com/lachydotmcg/capri-desktop/releases/", StringComparison.Ordinal) ? found.Page : ReleasesPage;
            if (updateItem == null)
            {
                updateItem = Tipped(new MenuItem(), "Get the newer Capri");
                updateItem.Click += Guarded(delegate { if (updateReady != null) RestartUpdate(); else Browse(updatePage); });
            }
            string choice = updateReady != null ? "Restart Capri to update to " + version : "Get Capri " + version;
            updateItem.Header = choice;
            if (!ContextMenu.Items.Contains(updateItem))
            {
                int at = ContextMenu.Items.Count;
                for (int i = ContextMenu.Items.Count - 1; i >= 0; i--) if (ContextMenu.Items[i] is Separator) { at = i; break; }
                ContextMenu.Items.Insert(at, updateItem);
            }
            string line = updateReady != null ? "Capri " + version + " is downloaded. Right-click me > " + choice + "." : "Capri " + version + " is out. Right-click me > " + choice + ".";
            if (asked) { updateNote = line; UpdateNews = line; }
            string seen = updateReady != null ? version + " ready" : version;
            if (Saved.UpdateSeen == seen) return version;
            Saved.UpdateSeen = seen;
            Save();
            UpdateNews = line;
            return version;
        }

        // Her AppImage swaps itself for the downloaded one: the copy goes in beside it while she's still here, so a problem
        // is said out loud, then she closes and a small script swaps them and starts her again.
        private void RestartUpdate()
        {
            if (updateReady == null || updateInstalling) return;
            if (fileEditor != null && !fileEditor.Clear(RestartUpdate)) return;
            updateInstalling = true;
            LinuxUpdateReady ready = updateReady;
            updateNote = "Getting Capri " + ready.Version + " ready...";
            NotifySettings();
            int parent = Environment.ProcessId;
            string log = Path.Combine(folder, "updates", "update.log");
            Func<LinuxUpdateReady, int, string, Process> install = InstallUpdate;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string problem = null;
                bool readOnly = false;
                Process helper = null;
                try { helper = install(ready, parent, log); }
                catch (AppImageUpdateException error) { problem = error.Message; readOnly = error.ReadOnly; }
                catch (Exception) { problem = "Something went wrong getting it ready."; }
                Dispatcher.UIThread.Post(delegate
                {
                    if (problem != null)
                    {
                        updateInstalling = false;
                        if (readOnly)
                        {
                            // A restart can't ever work from there, so the release page comes back for the rest of the session.
                            appImageReadOnly = true;
                            updateReady = null;
                            if (updateItem != null) updateItem.Header = "Get Capri " + ready.Version;
                            updateNote = problem + " Right-click me > Get Capri " + ready.Version + " to download it yourself.";
                        }
                        else updateNote = "I couldn't update: " + problem + " I'm still on " + typeof(Pet).Assembly.GetName().Version.ToString(3) + ".";
                        UpdateNews = updateNote;
                        NotifySettings();
                        return;
                    }
                    updateNote = "Restarting to update to Capri " + ready.Version + ".";
                    NotifySettings();
                    (RestartQuit ?? Quit)();
                    if (quitting) return;
                    // The quit was called off, so the helper must not swap her on some later, ordinary quit.
                    try { if (helper != null && !helper.HasExited) helper.Kill(true); } catch (Exception) { }
                    LinuxAppImageUpdater.Drop(ready.AppImage + ".capri-new");
                    updateInstalling = false;
                    updateNote = "I didn't close, so Capri " + ready.Version + " isn't in yet. Right-click me > Restart Capri to update to " + ready.Version + " when you're ready.";
                    NotifySettings();
                });
            });
        }

        // Smoke swaps these so a test never starts the helper or closes her.
        internal Func<LinuxUpdateReady, int, string, Process> InstallUpdate = OperatingSystem.IsMacOS() ? MacAppUpdater.Install : LinuxAppImageUpdater.Install;
        internal Action RestartQuit;

        // The release's version when it's newer than hers, like "0.7.6". Null for older, odd or missing tags.
        internal static string Newer(string tag, Version mine)
        {
            Version found = ReleaseVersion(tag);
            return found != null && found > new Version(mine.Major, mine.Minor, Math.Max(0, mine.Build), Math.Max(0, mine.Revision)) ? found.ToString(found.Revision > 0 ? 4 : 3) : null;
        }

        internal static Version ReleaseVersion(string tag)
        {
            Version found;
            if (tag == null || !System.Text.RegularExpressions.Regex.IsMatch(tag, @"^[vV]?\d+\.\d+(\.\d+){0,2}$") || !Version.TryParse(tag.TrimStart('v', 'V'), out found)) return null;
            return new Version(found.Major, found.Minor, Math.Max(0, found.Build), Math.Max(0, found.Revision));
        }

        internal string UpdateChoice { get { return updateItem != null && ContextMenu != null && ContextMenu.Items.Contains(updateItem) ? updateItem.Header as string : null; } }

        internal string UpdatePage { get { return updatePage; } }

        private bool InputReady()
        {
            if (OperatingSystem.IsLinux()) Hands.OwnHands = fingers = ComputerJobs.Supported || Fingers.Problem == null;
            return fingers;
        }

        internal Task CopyFingersSetup()
        {
            return CopyFingersSetup(delegate(string command)
            {
                Avalonia.Input.Platform.IClipboard board = Clipboard;
                if (board == null) throw new InvalidOperationException();
                return Avalonia.Input.Platform.ClipboardExtensions.SetTextAsync(board, command);
            });
        }

        internal async Task CopyFingersSetup(Func<string, Task> copy, Action<string> answer = null)
        {
            if (!OperatingSystem.IsLinux()) return;
            try
            {
                if (answer == null) answer = delegate(string line) { Talk.Answer("(mouse setup)", line); };
                if (HyprlandDesktop.Current != null)
                {
                    answer(ComputerJobs.Available ? "Native compositor input is ready." : "Check the bundled native input helper and compositor protocol support. No global input setup was applied.");
                    return;
                }
                string problem = Fingers.Problem;
                Hands.OwnHands = fingers = problem == null;
                if (fingers) { answer("My mouse and keyboard are ready. Ask again."); return; }
                try { if (copy != null) await copy(Fingers.Setup); }
                catch (Exception) { }
                answer(problem + " Run this in a terminal and type your password:\n\n" + Fingers.Setup);
            }
            catch (Exception) { }
        }

        private HerCursor herPointer;

        private HerCursor HerPointer { get { if (herPointer == null) herPointer = new HerCursor { Topmost = true }; return herPointer; } }

        private ControlGlow controlGlow;
        private PixelPoint? glowAt;
        private bool glowHidden;

        // Suppress queued SyncGlow callbacks as well as an already mapped sign during capture.
        private bool HideGlow(bool hide)
        {
            if (hide)
            {
                if (glowHidden) return false;
                glowHidden = true;
                try { controlGlow?.Off(); }
                catch { glowHidden = false; throw; }
                return true;
            }
            if (!glowHidden) return false;
            glowHidden = false;
            SyncGlow();
            return false;
        }

        // Up while a job has their mouse and keys, round the screen her pointer is on, or the one with their mouse before she
        // moves, and gone once she lets go. A desktop that can't show her own window see-through gets none, since it would cover
        // their whole screen.
        private void SyncGlow()
        {
            if (!InControl.On)
            {
                glowAt = null;
                if (controlGlow != null) controlGlow.Off();
                return;
            }
            if (glowHidden || ActualTransparencyLevel != WindowTransparencyLevel.Transparent) return;
            if (controlGlow == null) controlGlow = new ControlGlow();
            PixelPoint? at = glowAt ?? Mouse();
            Screen screen = (at.HasValue ? Screens.ScreenFromPoint(at.Value) : null) ?? Screens.Primary;
            if (screen != null) controlGlow.Cover(screen.Bounds, screen.WorkingArea, screen.Scaling);
        }

        // A spot 0 to 1 across the bounding box of every screen, in desktop pixels: where her pointer goes for it.
        private PixelPoint DesktopPixel(double x, double y)
        {
            int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
            foreach (Screen screen in Screens.All)
            {
                left = Math.Min(left, screen.Bounds.X);
                top = Math.Min(top, screen.Bounds.Y);
                right = Math.Max(right, screen.Bounds.Right);
                bottom = Math.Max(bottom, screen.Bounds.Bottom);
            }
            if (right <= left || bottom <= top) return new PixelPoint(0, 0);
            return new PixelPoint(left + (int)Math.Round(x * (right - left - 1)), top + (int)Math.Round(y * (bottom - top - 1)));
        }

        // Where the mouse is, 0 to 1 across the bounding box of every screen, which is how her mouse and her screenshots map too.
        private double[] MouseShare()
        {
            PixelPoint? at = Mouse();
            if (at == null) return null;
            int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
            foreach (Screen screen in Screens.All)
            {
                left = Math.Min(left, screen.Bounds.X);
                top = Math.Min(top, screen.Bounds.Y);
                right = Math.Max(right, screen.Bounds.Right);
                bottom = Math.Max(bottom, screen.Bounds.Bottom);
            }
            if (right <= left || bottom <= top) return null;
            return new[] { (at.Value.X - left) / (double)(right - left - 1), (at.Value.Y - top) / (double)(bottom - top - 1) };
        }

        internal void CopyErrors()
        {
            Avalonia.Input.Platform.IClipboard board = Clipboard;
            if (board == null) return;
            try { Avalonia.Input.Platform.ClipboardExtensions.SetTextAsync(board, ErrorDetails()); }
            catch (Exception) { return; }
            Talk.Answer("(error details)", "Copied my error log. Paste it in the Discord so they can fix me.");
        }

        internal void SetDiscord(bool on)
        {
            Saved.NoDiscord = !on;
            Save();
            Sync();
        }

        private void Play(Clip next)
        {
            if (next == perchArrive && !lying)
            {
                PixelPoint hip = Hip;
                SetFacing(SitsLeft(hip.X, WorkAt(new PixelPoint(hip.X, hip.Y - 1)), Px(body.Size), FacingLeft));
            }
            clip = next;
            clipStart = Now;
            idleCycle = 0;
            blinkWith = null;
        }

        private void Advance(double now)
        {
            if (Saved.PngOnly) { ShowLiteStill(); return; }
            bool seated = clip == perch || clip == perchGlitch || clip == perchDance || clip == perchArrive || clip == perchLeave || clip == perchSleep || LyingClip;
            bool perched = seat != null || riding;
            if (perched && !seated && !walking) Play(perch);
            if ((!perched && seated) || (clip == dangle && !dragging && !falling && !hanging)) Play(idle);
            int index = (int)((now - clipStart) * clip.Fps);
            if (clip == leave || clip == perchLeave) index = Math.Min(index, clip.Count - 1);
            if ((clip == glitch && index >= glitch.Count) || (clip == wake && index >= wake.Count) || (clip == grin && index >= grin.Count * 2) || (clip.IsMove && !clip.Loops && index >= clip.Count)) { Play(idle); index = 0; }
            // Like on Windows, she's awake as soon as she has something to say or they open her typing box.
            if (Asleep && !Talk.Quiet) { sleptAt = null; Play(clip == perchSleep ? perch : idle); index = 0; }
            if (clip == arrive && index >= arrive.Count)
            {
                Play(idle);
                index = 0;
                if (dropAfter) { dropAfter = false; Fall(); }
            }
            if ((clip == perchGlitch && index >= perchGlitch.Count) || (clip == perchArrive && index >= perchArrive.Count)) { Play(perch); index = 0; }
            if (lying && (clip == laydownGlitch && index >= laydownGlitch.Count || clip == perch)) { Play(laydown); index = 0; }
            if (lying && (clip == laydown || clip == laydownTalk) && (clip == laydownTalk) == Talk.Quiet) { Play(Talk.Quiet ? laydown : laydownTalk); index = 0; }
            if (dropAfter && clip != arrive && clip != glitch)
            {
                dropAfter = false;
                if (seat == null && !dragging && !falling) Fall();
            }
            bool still = !walking && !dragging && !falling && !hanging && !riding && !lying && outro == null && Talk.Quiet && !napAsked && !napping;
            bool grooving = dancing || (musicOn && !Saved.NoDance && !danceHeld);
            if (grooving && still && (clip == idle || clip == perch)) { Play(clip == perch ? perchDance : dance); index = 0; }
            if ((!grooving || !still) && (clip == dance || clip == perchDance)) { Play(clip == perchDance ? perch : idle); index = 0; }
            if (clip == idle || clip == perch)
            {
                int cycle = index / clip.Count;
                if (cycle != idleCycle)
                {
                    idleCycle = cycle;
                    double roll = random.NextDouble();
                    blinkWith = roll < 0.1 ? Blinks(true) : roll < 0.55 ? Blinks(false) : null;
                    if (now >= nextGlitch && Talk.Quiet)
                    {
                        nextGlitch = now + 30 + random.NextDouble() * 30;
                        Play(clip == perch ? perchGlitch : glitch);
                        index = 0;
                    }
                }
            }
            int cell = clip == perchSleep ? Math.Min(PerchSleepCell, perchSleep.Count - 1) : index % clip.Count;
            Clip shown = clip;
            int blinkFrom = clip == perch ? PerchBlinkFrom : idle.Old ? BlinkFrom : IdleBlinkFrom;
            if ((clip == idle || clip == perch) && blinkWith != null && cell >= blinkFrom && cell < blinkFrom + blinkWith.Count) { shown = blinkWith; cell -= blinkFrom; }
            bool settled = !dragging && clip != dangle && !Asleep;
            body.Breathe = settled ? Math.Sin(now * 1.75) * 2.2 : clip == perchSleep ? Math.Sin(now * 1.2) * body.Size / 80 : 0;
            body.Dozing = clip == perchSleep ? now - clipStart : -1;
            body.Tilt = settled ? Math.Sin(now * 0.95) * 0.65 : 0;
            if (settled)
            {
                double age = now - huskMoodAt;
                if (age >= 0 && age < 1.2)
                {
                    double dip = Math.Sin(age / 1.2 * Math.PI);
                    if (huskMood == "prompt" || huskMood == "done") body.Breathe -= 9 * dip;
                    if (huskMood == "error") { body.Breathe += 14 * dip; body.Tilt -= 8 * dip; }
                    if (huskMood == "failure" && age < 0.5) body.Tilt += 8 * Math.Sin(age * 50) * (1 - age * 2);
                }
            }
            body.Shown = shown;
            body.Cell = cell;
            body.Mouth = idle.Old ? mouth : idleMouth;
            body.Talking = clip == idle && shown != blinkGlitch && shown != idleBlinkGlitch ? Talk.MouthCell(now) : -1;
            body.InvalidateVisual();
        }

        private Clip Blinks(bool glitchy)
        {
            Clip found = LoopBlink(glitchy);
            return found != null && clip.Reframed && !SkinShips(found.Title) ? null : found;
        }

        // Her blink for the loop she's in, glitchy or not.
        private Clip LoopBlink(bool glitchy)
        {
            if (clip == perch) return glitchy ? perchBlinkGlitch : perchBlink;
            if (idle.Old) return glitchy ? blinkGlitch : blink;
            return glitchy ? idleBlinkGlitch : idleBlink;
        }

        private List<long> Ours()
        {
            List<long> skip = new List<long>();
            foreach (TopLevel window in new TopLevel[] { this, Talk.Bubble, Talk.Typer, Talk.Pill })
            {
                IPlatformHandle handle = window.TryGetPlatformHandle();
                if (handle != null) skip.Add(handle.Handle.ToInt64());
            }
            return skip;
        }

        internal string DeskTrouble;

        private void Lose(Exception error)
        {
            DeskTrouble = error.GetType().Name + ": " + error.Message;
            Desk.Dispose();
            Desk = new BareDesk();
        }

        private void BindDesktopScreens(object sender, EventArgs e)
        {
            if (pressed) Unhold();
            Desk.BindScreens(Screens.All);
        }

        internal List<Spot> Windows()
        {
            try { return Desk.Windows(Ours()); }
            catch (Exception error) { Lose(error); return new List<Spot>(); }
        }

        private Spot Find(long window)
        {
            try { return Desk.Find(window); }
            catch (Exception error) { Lose(error); return null; }
        }

        private bool Alive(long window)
        {
            try { return Desk.Alive(window); }
            catch (Exception error) { Lose(error); return false; }
        }

        internal List<Ledge> Ledges()
        {
            List<PixelRect> floors = new List<PixelRect>();
            Desk.Screens.Clear();
            foreach (Screen screen in Screens.All)
            {
                floors.Add(X11Safety.Work(screen));
                Desk.Screens.Add(screen.Bounds);
            }
            if (MoveArea != null) { floors.Clear(); floors.Add(MoveArea.Value); }
            return Perches.Find(Windows(), floors);
        }

        internal Ledge Perch(IEnumerable<Ledge> ledges, PixelPoint hip)
        {
            return Perches.Below(ledges, hip, Px(Math.Max(32, body.Size * 0.45)), Px(Math.Max(160, body.Size)), Px(24), Headroom, ScreenAt);
        }

        internal void Fall()
        {
            if (MoveStuck) { StayPut(); return; }
            ClearMoves();
            walking = false;
            seat = null;
            hanging = false;
            fallTo = null;
            falling = true;
            fallSpeed = 0;
            fallStep = Now;
            Play(dangle);
        }

        private void Tumble(double now)
        {
            if (MoveStuck) { StayPut(); return; }
            double step = Math.Max(0, Math.Min(0.05, now - fallStep));
            fallStep = now;
            PixelPoint hip = Hip;
            if (fallTo == null)
            {
                // A bug finding somewhere to land stops her fall where she is, so it can't hold up the rest of her every frame.
                try { fallTo = Perches.Below(Ledges(), hip, 0, int.MaxValue, 0, Headroom, ScreenAt); }
                catch (Exception) { falling = false; Save(); throw; }
            }
            if (fallTo == null) { falling = false; Save(); return; }
            fallSpeed += body.Size * 11 * step;
            int drop = (int)Math.Ceiling(fallSpeed * step * DesktopScaling);
            if (hip.Y + drop >= fallTo.Y) Land(fallTo);
            else Move(new PixelPoint(anchor.X, anchor.Y + drop));
        }

        private void Land(Ledge ledge)
        {
            fallTo = null;
            walking = false;
            if (ledge.Window != 0)
            {
                Spot spot = Find(ledge.Window);
                if (spot == null || !spot.Seat) return;
                if (spot.Bounds != ledge.Bounds) { ledge.Left = spot.Bounds.X; ledge.Right = spot.Bounds.Right; ledge.Y = spot.Bounds.Y; ledge.Bounds = spot.Bounds; }
            }
            falling = false;
            coveredSince = -1;
            seatLost = -1;
            int x = Math.Max(ledge.Left + Px(8), Math.Min(Hip.X, ledge.Right - Px(8)));
            PixelRect area = WorkAt(new PixelPoint(x, ledge.Y - 1));
            int rightmost = area.Right - (int)Math.Ceiling(body.Size * (PerchFar - SitAcross) * DesktopScaling);
            x = Math.Max(area.X + (int)Math.Ceiling(body.Size * (SitAcross - PerchNear) * DesktopScaling), Math.Min(x, rightmost));
            seat = ledge;
            Move(Seated(x, ledge.Y));
            Play(perchGlitch);
            Save();
        }

        internal void HoldSeat(double now)
        {
            if (MoveStuck) return;
            if (seat == null || seat.Window == 0) return;
            Spot spot = Find(seat.Window);
            if (spot == null || !spot.Seat)
            {
                if (seatLost < 0) seatLost = now;
                if (!Alive(seat.Window) || now - seatLost >= 0.3) LoseSeat();
                return;
            }
            seatLost = -1;
            PixelRect bounds = spot.Bounds;
            if (bounds == seat.Bounds) return;
            EndWalk();
            SitUp();
            int dx =bounds.Width == seat.Bounds.Width ? bounds.X - seat.Bounds.X : 0;
            int x = Math.Max(bounds.X + Px(8), Math.Min(Hip.X + dx, bounds.Right - Px(8)));
            seat.Bounds = bounds;
            seat.Left = bounds.X;
            seat.Right = bounds.Right;
            seat.Y = bounds.Y;
            Move(Seated(x, bounds.Y));
        }

        internal void CheckSeat(double now)
        {
            if (seat == null || falling || dragging || seat.Floor) return;
            if (!Perches.Covered(Windows(), seat, Hip.X)) { coveredSince = -1; return; }
            if (coveredSince < 0) coveredSince = now;
            if (now - coveredSince >= 0.7) LoseSeat();
        }

        // Asleep sitting up on a window that closes, minimises or gets covered, she sleeps on standing where she is, like on Windows.
        private void LoseSeat()
        {
            bool sat = clip == perchSleep;
            bool moved = lying || walking;
            StandUp();
            if (moved) Fall();
            if (sat) Play(sleep);
        }

        internal void StandUp()
        {
            ClearMoves();
            Halt();
            walking = false;
            seat = null;
            hanging = false;
            coveredSince = -1;
            seatLost = -1;
            falling = false;
            fallTo = null;
            Play(glitch);
        }

        private void SitHere()
        {
            ClearMoves();
            Halt();
            EndWalk();
            hanging = false;
            PixelPoint hip = Hip;
            Land(new Ledge { Left = hip.X - Px(8), Right = hip.X + Px(8), Y = hip.Y, Floor = true, Free = true });
        }

        // Hang here, like on Windows: she dangles where she is until a click, a drag, "let go" or "stand up".
        private void HangHere()
        {
            ClearMoves();
            Halt();
            EndWalk();
            dropAfter = false;
            seat = null;
            falling = false;
            fallTo = null;
            hanging = true;
            Play(dangle);
            Save();
        }

        private void LetGo()
        {
            hanging = false;
            Play(glitch);
            Drop();
        }

        internal bool Hanging { get { return hanging; } }

        internal string HangChoice { get { return hanging ? "Let go" : "Hang here"; } }

        private bool Opaque(Point at) { return at.X >= 0 && body.Opaque(at); }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            Program.Guard(() =>
            {
                if (DesktopPointer(e)) return;
                if (body.HologramOn || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || outro != null) return;
                Point at = e.GetPosition(this);
                if (!Opaque(at)) return;
                // Where the press is comes first and the capture next, so a bug in either leaves her not pressed, instead of
                // pressed with no capture to tell her when the mouse lets go.
                PixelPoint down = Desk is HyprlandDesk ? this.PointToScreen(at) : DragPoint(at);
                if (!BeginNativeDrag(at)) return;
                e.Pointer.Capture(this);
                holder = e.Pointer;
                pressed = true;
                if (DesktopDrags) desktopPress = e;
                Desk.TrackDrag(true);
                grabDip = new Point(at.X + FrameX, at.Y + FrameY);
                clicks++;
                dragging = false;
                dragPending = false;
                downAt = down;
                grab = new PixelPoint(down.X - anchor.X, down.Y - anchor.Y);
            });
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            Program.Guard(() =>
            {
                if (DesktopPointer(e)) return;
                pointer = e.GetPosition(this);
                if (!pressed) { if (InControl.On) ForgetStroke(); else Stroke(this.PointToScreen(pointer)); return; }
                if (Desk is HyprlandDesk) return;
                PixelPoint at = DragPoint(pointer);
                int dx = at.X - downAt.X;
                int dy = at.Y - downAt.Y;
                if (!dragging && dx * dx + dy * dy < 25) return;
                if (DesktopDrags) { StartDesktopDrag(); return; }
                if (!dragging) Grab();
                dragAt = at;
                dragPending = true;
            });
        }

        private PixelPoint DragPoint(Point at)
        {
            if (OperatingSystem.IsLinux())
            {
                try
                {
                    PixelPoint? screen = MouseAt != null ? MouseAt() : Desk.Grabbed();
                    if (screen != null) return screen.Value;
                }
                catch (Exception) { }
            }
            return ToScreen != null ? ToScreen(at) : this.PointToScreen(at);
        }

        internal void DragFrame()
        {
            if (desktopDrag) return;
            if (!pressed) return;
            if (Desk is HyprlandDesk nativeDesk)
            {
                if (nativeDesk.Desktop.SamplePointer() == null) { Unhold(); CancelNativeRelease(); }
                return; // Native samples schedule only drag work, independently of sprite/habit ticks.
            }
            if (!dragging || !dragPending) return;
            dragPending = false;
            // The local grab vector is fixed in DIPs; only the final native position rounds.
            if (Desk is HyprlandDesk native)
            {
                Point? point = native.PointerPoint();
                if (point == null) { Unhold(); return; }
                Move(new PixelPoint((int)Math.Round(point.Value.X - grabDip.X * DesktopScaling), (int)Math.Round(point.Value.Y - grabDip.Y * DesktopScaling)), native.MapAt(new PixelPoint((int)Math.Floor(point.Value.X), (int)Math.Floor(point.Value.Y))));
            }
            else Move(new PixelPoint(dragAt.X - grab.X, dragAt.Y - grab.Y));
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            pointer = new Point(-1, -1);
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            Program.Guard(() =>
            {
                if (DesktopPointer(e)) return;
                if (!pressed || e.InitialPressMouseButton != MouseButton.Left) return;
                if (Desk is HyprlandDesk native) ApplyNativeDrag(native.Desktop.SamplePointer());
                if (dragging && Desk is not HyprlandDesk)
                {
                    dragAt = DragPoint(e.GetPosition(this));
                    dragPending = true;
                    DragFrame();
                }
                pressed = false;
                Desk.TrackDrag(false);
                holder = null;
                e.Pointer.Capture(null);
                if (dragging) LetGoFast((e.KeyModifiers & KeyModifiers.Shift) != 0);
                if (dragging && Desk is HyprlandDesk) SettleNativeRelease((e.KeyModifiers & KeyModifiers.Shift) != 0);
                else if (dragging) Let((e.KeyModifiers & KeyModifiers.Shift) != 0);
                else React();
            });
        }

        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
        {
            base.OnPointerCaptureLost(e);
            if (desktopDrag) return;
            Program.Guard(Unhold);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == IsVisibleProperty && !IsVisible) Program.Guard(() => { Unhold(); CancelNativeRelease(); });
        }

        // A lost capture has no release event, so she used to stay held after the mouse left her. Avalonia rarely says a grab
        // was lost (X11 only when her window is disabled, macOS only on losing focus during an implicit capture), so losing
        // focus or being hidden lets go of her the same way.
        private void Unhold()
        {
            if (!IsVisible || quitting) desktopReleased = false;
            if (desktopDrag) { if (IsVisible && !quitting) return; desktopDrag = desktopReleased = false; }
            if (!pressed) return;
            pressed = false;
            dragGesture++;
            NativeSurface.CancelMoves(this);
            Desk.TrackDrag(false);
            dragPending = false;
            IPointer held = holder;
            holder = null;
            if (held != null && held.Captured == this) held.Capture(null);
            if (!dragging) return;
            if (quitting || !IsVisible) { dragging = false; return; }
            Let(false);
        }

        // Letting go of her: she falls onto the window below, or with Shift held sits right there, like on Windows.
        internal void Let(bool here)
        {
            if (here)
            {
                if (Lost()) Reclaim();
                dragging = false;
                SitHere();
                return;
            }
            // A ledge below where she's let go catches her before anything moves her, so a drop with most of her showing no
            // longer jumps her back in first. Only with nothing to land on is she brought back.
            if (Drop() || !Lost()) return;
            Reclaim();
            Drop();
        }

        // Her drawn box on the desktop, in pixels: the cell of the clip she's showing.
        internal PixelRect DrawnBox
        {
            get
            {
                Rect place = body.Place(clip);
                return new PixelRect(anchor.X + Px(FrameX + place.X), anchor.Y + Px(FrameY + place.Y), Math.Max(1, Px(place.Width)), Math.Max(1, Px(place.Height)));
            }
        }

        // Let go off every screen, or with less than half of her drawn box on one, she's out of reach. Her hip alone used to
        // decide, which missed a drop with most of her off the right or top edge.
        private bool Lost()
        {
            PixelPoint hip = Hip;
            if (Screens.ScreenFromPoint(new PixelPoint(hip.X, hip.Y - 1)) == null) return true;
            PixelRect box = DrawnBox;
            long shown = 0;
            foreach (Screen screen in Screens.All)
            {
                PixelRect on = box.Intersect(screen.Bounds);
                shown += (long)on.Width * on.Height;
            }
            return shown * 2 < (long)box.Width * box.Height;
        }

        // Letting go outside every screen used to save her where nobody could reach her.
        private void Reclaim()
        {
            Screen screen = ScreenHere() ?? (Screens.All.Count > 0 ? Screens.All[0] : null);
            if (screen == null) return;
            PixelRect area = X11Safety.Work(screen);
            int size = Px(body.Size);
            Move(new PixelPoint(Math.Max(area.X, Math.Min(anchor.X, area.Right - size)), Math.Max(area.Y, Math.Min(anchor.Y, area.Bottom - size))));
        }

        internal int Pets { get { return petTicket; } }

        internal bool Smiling { get { return seat != null ? clip == perch && blinkWith == perchBlink : clip == grin; } }

        // A spot for the checks to press or stroke, with her under it and 12 px either side. The spot itself has to be on her
        // too: in half her seated dance's frames, the first row crosses the gap between two spikes of her hair with her on
        // both sides, and a press in that gap rightly doesn't hold her.
        internal Point? BodySpot()
        {
            for (double y = Bounds.Height / 4; y < Bounds.Height * 3 / 4; y += 3)
                for (double x = 20; x < Bounds.Width - 20; x += 3)
                    if (Inside(new Point(x, y)) && Inside(new Point(x - 12, y)) && Inside(new Point(x + 12, y))) return new Point(x, y);
            return null;
        }

        // A trip through screen pixels can round a point a pixel off her, so a test spot keeps 3 px of her on every side.
        private bool Inside(Point at)
        {
            for (int dx = -3; dx <= 3; dx += 3)
                for (int dy = -3; dy <= 3; dy += 3)
                    if (!Opaque(new Point(at.X + dx, at.Y + dy))) return false;
            return true;
        }

        internal void Stroke(PixelPoint cursor)
        {
            if (body.HologramOn) return;
            if (!HeadPats || pressed || dragging || falling || outro != null || Talk.Typing) { ForgetStroke(); return; }
            // Her window takes the pointer over her see-through edges too, so a pat that overshoots her outline skips that
            // spot instead of starting over.
            if (!Opaque(this.PointToClient(cursor))) return;
            double now = Now;
            bool turned = Turned(cursor.X, ref petX, ref petWay, petTurns, now) | Turned(cursor.Y, ref petY, ref petRise, petRises, now);
            if (!turned || (petTurns.Count < 3 && petRises.Count < 3) || (now - petAt < 20 && !Sulking)) return;
            ForgetStroke();
            petAt = now;
            Petted();
        }

        // Side to side or up and down: a turn after at least 6 px each way counts, and three on one axis inside 2 s make a pat.
        private static bool Turned(int at, ref int from, ref int way, List<double> turns, double now)
        {
            int moved = at - from;
            if (Math.Abs(moved) < 6) return false;
            int heading = Math.Sign(moved);
            from = at;
            bool turned = way != 0 && heading != way;
            if (turned) turns.Add(now);
            way = heading;
            turns.RemoveAll(time => now - time > 2);
            return turned;
        }

        private void ForgetStroke()
        {
            petTurns.Clear();
            petRises.Clear();
            petWay = petRise = 0;
        }

        private void Petted()
        {
            if (PatSulking(Now)) return;
            PointsPat();
            EndWalk();
            if (seat != null) { Play(perch); blinkWith = perchBlink; }
            else Play(grin);
            int ticket = ++petTicket;
            petWaits = 0;
            ModsPatted();
            DispatcherTimer.RunOnce(() => PetLine(ticket), TimeSpan.FromMilliseconds(1300));
        }

        internal void Greet(int ticket, int hour)
        {
            greetTried = true;
            string line = Brain.Greeting(hour);
            // A user already interacting with the menu should not be covered by an unsolicited greeting.
            if (line == null || ticket != asking || outro != null || !Talk.Quiet || ContextMenu.IsOpen) return;
            // Her recorded hello is English, so once her greeting is in their language she says that one herself.
            string shown = Said.Learn(line);
            byte[] hello = shown == line ? Hello(Brain.GreetingClip(hour)) : null;
            if (hello == null) { SayOwn(++asking, "startup", line); return; }
            ++asking;
            Talk.Answer(Said.Label("startup"), shown, Voice.Seconds(hello));
            voice.Play(hello);
        }

        private bool greetTried, newsPending;
        private int newsTicket = -1;
        private long newsQuiet;

        internal void StartNews(bool existed)
        {
            newsTicket = -1;
            newsPending = existed && Saved.LastVersion != News.Version;
            if (!existed) KeepNews();
        }

        private void KeepNews()
        {
            newsPending = false;
            newsTicket = -1;
            Saved.LastVersion = News.Version;
            Save();
        }

        private bool NewsBusy(long quiet)
        {
            return quiet < 0 || quiet > 60000 || Hushed || away || !IsVisible || quitting || dragging || pressed || falling || outro != null || popOut >= 0 || nudgeOut >= 0 || (ContextMenu != null && ContextMenu.IsOpen) || JobActive || Talk.Typing || FullScreen();
        }

        private bool HoldNews(int ticket)
        {
            if (selfTools.Pending(ticket) || ticket != newsTicket || !NewsBusy(newsQuiet)) return false;
            newsTicket = -1;
            asking++;
            Talk.Dismiss(false);
            return true;
        }

        internal void CheckNews(long quiet)
        {
            newsQuiet = quiet;
            if (!newsPending || !greetTried || newsTicket == asking) return;
            if (NewsBusy(quiet) || !Talk.Quiet || !Talk.Finished) return;
            if (Brainless)
            {
                Talk.Answer("(updated)", News.Line);
                KeepNews();
                return;
            }
            ComputerJobs.Stop();
            ownedVoice?.Cancel();
            StopNativeListening();
            Brain.Cancel();
            newsTicket = ++asking;
            Talk.Thinking("(updated)");
            Ask(newsTicket, News.Prompt, 0);
        }

        internal static byte[] Hello(string name)
        {
            if (CompanionPack.On) return CompanionPack.Hello(name);
            using (Stream clip = typeof(Pet).Assembly.GetManifestResourceStream("Capri.Voice.hello-" + name + ".wav"))
            {
                if (clip == null) return null;
                using (MemoryStream copy = new MemoryStream()) { clip.CopyTo(copy); return copy.ToArray(); }
            }
        }

        internal void PetLine(int ticket)
        {
            if (ticket != petTicket || outro != null || away) return;
            // Busy talking holds the line a few seconds instead of dropping it.
            if (!Talk.Quiet)
            {
                if (++petWaits <= PetWaits) DispatcherTimer.RunOnce(() => PetLine(ticket), TimeSpan.FromMilliseconds(500));
                else petAt = -60;   // never said, so the next pat counts straight away
                return;
            }
            if (clip == grin) Play(idle);
            string peace = PatMoodLine();
            bool fresh = peace == null && freshPet != null;
            string line = peace ?? (fresh ? freshPet : Lines.Pick(PetLines));
            freshPet = null;
            petSaid.Add(line);
            if (petSaid.Count > 8) petSaid.RemoveAt(0);
            if (!fresh) MakePetLine();
            SayOwn(asking, "pets you", line);
        }

        private void MakePetLine()
        {
            if (makingPet || Program.Smoke != null || Brain.Model == null) return;
            makingPet = true;
            string system = CapriDesktop.Brain.Character + "\n" + Lines.PatAsk, instruction = Lines.PatInstruction(PetLines, petSaid);
            string[] recent = petSaid.ToArray();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string made = null;
                try { made = Brain.Quick(system, instruction, Lines.PatTokens); }
                catch (Exception) { }
                string line = Lines.Fresh(made, PetLines, recent);
                Dispatcher.UIThread.Post(delegate { makingPet = false; if (line != null) freshPet = line; });
            });
        }

        internal void ForgetPets()
        {
            petTicket++;
            petAt = -60;
            ForgetStroke();
            Play(seat != null ? perch : idle);
        }

        internal void React()
        {
            if (riding) return;
            SitUp();
            ModsClicked();
            napAsked = false;
            if (hanging) { LetGo(); return; }
            // A click wakes her the gentle way, from a nap they asked for or her own doze.
            if (Asleep) { napping = false; Wake(); return; }
            Play(seat != null ? perchGlitch : glitch);
        }

        // A quick click, pressed and let go, for the smoke test.
        internal void Tap()
        {
            clicks++;
            React();
        }

        internal bool Listening { get { return listening != null; } }

        internal bool StopListening()
        {
            CancellationTokenSource turn = listening;
            if (turn == null) return false;
            FinishListening(turn);
            turn.Cancel();
            NotifySettings();
            return true;
        }

        internal async void VoiceTurn() { await Program.GuardAsync(RunVoiceTurn); }

        internal async Task RunVoiceTurn()
        {
            if (away || quitting || MacQuit.Quitting) return;
            if (StopListening()) { Talk.Dismiss(); return; }
            if (Listen == null) { Talk.Answer("(voice)", "Voice chat isn't on this build yet. Type to me for now."); return; }
            Func<Action, CancellationToken, Task<string>> listen = Listen;
            StopHearingTest();
            Typed();
            ++asking;
            Brain.Cancel();
            voice.Stop();
            Talk.Dismiss();
            using var turn = new CancellationTokenSource();
            listening = turn;
            if (Saved.ListenCapri) StopNameListening("TALK owns the microphone. Re-enable Listen for Capri afterward.");
            Talk.Thinking("(listening · TALK to cancel)");
            string text = null, problem = null;
            try
            {
                hearing.Listening(true);
                NotifySettings();
                try
                {
                    await Task.WhenAll(nameLifetime, hearingClosing);
                    if (listening != turn) return;
                    StartHearingTap(false);
                    text = await Task.Run(() => listen(() => Dispatcher.UIThread.Post(delegate
                    {
                        if (listening == turn) Talk.Thinking("(hearing your words · TALK to cancel)");
                    }), turn.Token));
                }
                catch (IOException error) { problem = error.Message; }
                catch (Exception) { problem = "My offline ears stopped. Try TALK again."; }
                if (listening != turn) return;
                FinishListening(turn);
                Chimes.Play(Chime.Heard);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    hearing.Heard();
                    if (!Saved.RapidVoice || !rapidVoice.TryHandle(text)) Hear(text, true);
                }
                else
                {
                    if (problem != null) hearing.Failed(problem); else hearing.Missed();
                    Talk.Answer("(voice)", problem ?? "I didn't catch that. Try TALK again.");
                }
                NotifySettings();
            }
            finally
            {
                if (FinishListening(turn)) NotifySettings();
            }
        }

        private bool FinishListening(CancellationTokenSource turn)
        {
            if (listening != turn) return false;
            listening = null;
            StopHearingTap();
            hearing.Listening(false);
            return true;
        }

        internal HearingStatus HearingNow { get { return hearing.Read(HearingInstalled()); } }

        internal bool HearingTesting { get { return hearing.Testing; } }

        internal void HearingReset() { hearing.Reset(); }

        internal void HearingFixAt(int index)
        {
            HearingStatus status = HearingNow;
            if (index < 0 || index >= status.Actions.Length) return;
            HearingAction action = status.Actions[index];
            if (action == HearingAction.Test || action == HearingAction.Stop)
            {
                if (hearing.Testing) StopHearingTest(); else StartHearingTest();
            }
            else if (action == HearingAction.Type) Talk.Open();
            else OpenEars();
        }

        private void StartHearingTest()
        {
            if (hearing.Testing || quitting || MacQuit.Quitting) return;
            if (StopListening()) Talk.Dismiss();
            if (Saved.ListenCapri) StopNameListening("Test mic owns the microphone. Re-enable Listen for Capri afterward.");
            hearing.StartTest(Now);
            StartHearingTap(true);
            NotifySettings();
        }

        internal void StopHearingTest()
        {
            if (!hearing.Testing) return;
            StopHearingTap();
            hearing.TestCancelled();
            NotifySettings();
        }

        private void TickHearing()
        {
            if (!hearing.TestDue(Now)) return;
            StopHearingTap();
            hearing.TestDone();
            NotifySettings();
        }

        private void StartHearingTap(bool test)
        {
            StopHearingTap();
            var stop = new CancellationTokenSource();
            hearingTap = stop;
            hearingRecorder = RunHearingTap(stop.Token, test);
        }

        private async Task RunHearingTap(CancellationToken token, bool test)
        {
            Task closing = hearingClosing;
            try
            {
                if (test) await nameLifetime;
                if (token.IsCancellationRequested) return;
                await closing;
                if (token.IsCancellationRequested) return;
                await HearingTapRun(value =>
                {
                    void Update() { if (!token.IsCancellationRequested && hearing.Level(value)) NotifySettings(); }
                    if (Dispatcher.UIThread.CheckAccess()) Update();
                    else Dispatcher.UIThread.Post(Update);
                }, token);
            }
            catch (Exception error)
            {
                if (token.IsCancellationRequested) return;
                Brain.Log("ears", -1, "Hearing level tap: " + error.GetType().Name);
                if (test) hearing.TestDone();
                hearing.Failed(error is IOException ? error.Message : HearingTap.Stopped);
                NotifySettings();
            }
        }

        private void StopHearingTap()
        {
            CancellationTokenSource stop = hearingTap;
            if (stop == null) return;
            Task recorder = hearingRecorder;
            Task previous = hearingClosing;
            hearingTap = null;
            hearingRecorder = Task.CompletedTask;
            stop.Cancel();
            if (previous.IsCompleted && recorder.IsCompleted)
            {
                stop.Dispose();
                hearingClosing = Task.CompletedTask;
                return;
            }
            hearingClosing = Task.WhenAll(previous, recorder).ContinueWith(_ => stop.Dispose(), TaskScheduler.Default);
        }

        private void StopHearing()
        {
            StopListening();
            StopHearingTest();
            StopHearingTap();
        }

        internal void Grab()
        {
            ClearMoves();
            Halt();
            walking = false;
            dropAfter = false;
            hanging = false;
            seat = null;
            fallTo = null;
            falling = false;
            dragging = true;
            dragTrail.Clear();
            Play(dangle);
            Talk.Dismiss();
        }

        internal bool Drop()
        {
            if (MoveStuck) { dragging = false; StayPut(); Save(); return true; }
            // Her ledges are found before the drag ends, and a bug there still ends it, with a fall that looks again, so it
            // can't leave her floating where she was let go.
            Ledge target;
            try { target = Perch(Ledges(), Hip); }
            catch (Exception) { dragging = false; Fall(); throw; }
            dragging = false;
            if (target == null) { Save(); return false; }
            falling = true;
            fallTo = target;
            fallSpeed = 0;
            fallStep = Now;
            return true;
        }

        internal void Resize(double size)
        {
            StopMoves();
            PixelPoint hip = Hip;
            PixelPoint middle = Middle;
            body.Size = size;
            Saved.Size = size;
            Fit();
            if (seat != null) Move(Seated(hip.X, seat.Y));
            else Move(new PixelPoint(middle.X - Px(size / 2), middle.Y - Px(size / 2)));
            body.InvalidateVisual();
            Save();
        }

        // Her menu's clicks, the tray's included, go through Program.Guard, so a bug in one is written down instead of ending her.
        private static EventHandler<Avalonia.Interactivity.RoutedEventArgs> Guarded(Action click) { return delegate { Program.Guard(click); }; }

        private static MenuItem Tipped(MenuItem item, string tip) { ToolTip.SetTip(item, tip); return item; }

        private ContextMenu Menu()
        {
            ContextMenu menu = new ContextMenu { Background = MainframeTheme.Ground, Foreground = MainframeTheme.White, BorderBrush = MainframeTheme.Brim, BorderThickness = new Thickness(1), FontFamily = MainframeTheme.Text, FontSize = MainframeTheme.Size };
            MainframeTheme.ConfigureMenu(menu);
            MenuItem talk = new MenuItem { Header = "Talk to her" };
            talk.Click += Guarded(delegate { Talk.Open(); });
            quietItem = new MenuItem { Header = "Quiet", ToggleType = MenuItemToggleType.CheckBox };
            quietItem.Click += Guarded(delegate { ToggleShush(); });
            sitItem = new MenuItem { Header = "Sit here" };
            sitItem.Click += Guarded(delegate { if (seat != null && seat.Free) StandUp(); else SitHere(); });
            hangItem = new MenuItem { Header = "Hang here" };
            hangItem.Click += Guarded(delegate { if (hanging) LetGo(); else HangHere(); });
            napItem = new MenuItem { Header = "Go to sleep" };
            napItem.Click += Guarded(delegate { Nap(!napAsked && !Asleep); });
            MenuItem move = new MenuItem { Header = "Move" };
            for (int i = 0; i < WanderNames.Length; i++)
            {
                int level = i;
                MenuItem pick = new MenuItem { Header = i == 0 ? "Stay put" : "Wander: " + WanderNames[i], ToggleType = MenuItemToggleType.Radio, GroupName = "wander" };
                pick.Click += Guarded(delegate { SetWander(level); });
                wanderPicks.Add(pick);
                move.Items.Add(pick);
            }
            move.Items.Add(new Separator());
            musicItem = new MenuItem { Header = "Dance to music", ToggleType = MenuItemToggleType.CheckBox };
            musicItem.Click += Guarded(delegate { SetDanceToMusic(Saved.NoDance); });
            move.Items.Add(musicItem);
            danceItem = new MenuItem { Header = "Dance", ToggleType = MenuItemToggleType.CheckBox };
            danceItem.Click += Guarded(delegate { Animate(dancing ? "stop_dancing" : "dance"); });
            move.Items.Add(danceItem);
            screenItem = new MenuItem { Header = "Go to the next screen" };
            screenItem.Click += Guarded(delegate { MoveSelf("other_screen", null); });
            move.Items.Add(screenItem);
            stayItem = new MenuItem { Header = "Stay on this screen", ToggleType = MenuItemToggleType.CheckBox };
            stayItem.Click += Guarded(delegate { SetStayOnScreen(!Saved.StayOnScreen); });
            move.Items.Add(stayItem);
            move.Items.Add(new Separator());
            MenuItem sleeps = new MenuItem { Header = "Fall asleep after" };
            for (int i = 0; i < Sleeps.Length; i++)
            {
                int seconds = Sleeps[i];
                MenuItem pick = new MenuItem { Header = SleepNames[i], ToggleType = MenuItemToggleType.Radio, GroupName = "sleeps" };
                pick.Click += Guarded(delegate { SetSleepAfter(seconds); });
                sleepPicks.Add(pick);
                sleeps.Items.Add(pick);
            }
            move.Items.Add(sleeps);
            introItem = new MenuItem { Header = "Glitch in at startup", ToggleType = MenuItemToggleType.CheckBox };
            introItem.Click += Guarded(delegate { SetIntro(Saved.NoIntro); });
            move.Items.Add(introItem);
            brainMenu = new MenuItem { Header = "Brain" };
            brainMenu.Items.Add(new MenuItem { Header = "Looking for models...", IsEnabled = false });
            MenuItem settings = new MenuItem { Header = "Settings" };
            MenuItem language = new MenuItem { Header = "I speak" };
            for (int i = 0; i < Brain.Languages.GetLength(0); i++)
            {
                string name = Brain.Languages[i, 1];
                MenuItem pick = new MenuItem { Header = Brain.Languages[i, 0], ToggleType = MenuItemToggleType.Radio, GroupName = "language", Tag = name };
                pick.Click += Guarded(delegate { SetLanguage(name); });
                languagePicks.Add(pick);
                language.Items.Add(pick);
            }
            MenuItem answering = new MenuItem { Header = "She answers in" };
            string[] answerSteps = Hands.StepsOf("reply_language");
            for (int i = 0; i < answerSteps.Length; i++)
            {
                string picked = answerSteps[i];
                MenuItem pick = new MenuItem { Header = i == 0 ? LanguagePair.SameName : i == 1 ? LanguagePair.AutoName : Brain.Languages[i - 2, 0], ToggleType = MenuItemToggleType.Radio, GroupName = "answers", Tag = picked };
                pick.Click += Guarded(delegate { SetReplyLanguage(picked); });
                answerPicks.Add(pick);
                answering.Items.Add(pick);
            }
            MenuItem replies = new MenuItem { Header = "Reply length" };
            MenuItem recall = new MenuItem { Header = "Chat memory" };
            for (int i = 0; i < ReplyNames.Length; i++)
            {
                int level = i;
                MenuItem reply = new MenuItem { Header = ReplyNames[i], ToggleType = MenuItemToggleType.Radio, GroupName = "replies" };
                reply.Click += Guarded(delegate { SetReplies(level); });
                replyPicks.Add(reply);
                replies.Items.Add(reply);
            }
            for (int i = 0; i < Lengths.Length; i++)
            {
                int level = i;
                MenuItem keep = new MenuItem { Header = Lengths[i], ToggleType = MenuItemToggleType.Radio, GroupName = "recall" };
                keep.Click += Guarded(delegate { SetRecall(Recalls[level]); });
                recallPicks.Add(keep);
                recall.Items.Add(keep);
            }
            MenuItem sounds = new MenuItem { Header = "Sounds" };
            for (int i = 0; i < SoundNames.Length; i++)
            {
                int level = SoundLevels[i];
                MenuItem pick = new MenuItem { Header = SoundNames[i], ToggleType = MenuItemToggleType.Radio, GroupName = "sounds" };
                pick.Click += Guarded(delegate { SetSounds(level); });
                soundPicks.Add(pick);
                sounds.Items.Add(pick);
            }
            sounds.Items.Add(new Separator());
            typingItem = new MenuItem { Header = "Typing sound", ToggleType = MenuItemToggleType.CheckBox };
            typingItem.Click += Guarded(delegate { SetTyping(!TypingSound); });
            sounds.Items.Add(typingItem);
            MenuItem notes = new MenuItem { Header = "Open her notes (me.md)" };
            notes.Click += Guarded(delegate { OpenNotes(); });
            MenuItem personality = new MenuItem { Header = "Edit her personality (personality.md)" };
            personality.Click += Guarded(delegate { OpenPersonality(); });
            MenuItem resetPersonality = new MenuItem { Header = "Reset her personality to default" };
            resetPersonality.Click += Guarded(delegate { ResetPersonality(); });
            memoriesItem = new MenuItem { Header = "Remember our chats", ToggleType = MenuItemToggleType.CheckBox };
            memoriesItem.Click += Guarded(delegate { SetRemembering(Saved.NoMemories); });
            MenuItem memories = new MenuItem { Header = "Open her memories (memories.md)" };
            memories.Click += Guarded(delegate { OpenMemories(); });
            MenuItem nickname = new MenuItem { Header = "What should she call you?" };
            nickname.Click += Guarded(delegate { AskNickname(); });
            settings.Items.Add(nickname);
            MenuItem meet = new MenuItem { Header = "Get to know me" };
            meet.Click += Guarded(delegate { GetToKnow(); });
            settings.Items.Add(meet);
            settings.Items.Add(language);
            settings.Items.Add(answering);
            settings.Items.Add(replies);
            settings.Items.Add(recall);
            MenuItem bubble = new MenuItem { Header = "Bubble" };
            for (int i = 0; i < BubbleNames.Length; i++)
            {
                int level = i;
                MenuItem pick = new MenuItem { Header = BubbleNames[i], ToggleType = MenuItemToggleType.Radio, GroupName = "bubble" };
                pick.Click += Guarded(delegate { SetBubbleTime(level); });
                bubblePicks.Add(pick);
                bubble.Items.Add(pick);
            }
            settings.Items.Add(bubble);
            settings.Items.Add(sounds);
            voiceMenu = new MenuItem { Header = "Voice" };
            settings.Items.Add(voiceMenu);
            MenuItem volume = new MenuItem { Header = "Volume" };
            for (int i = 0; i < Volumes.Length; i++)
            {
                int percent = Volumes[i];
                MenuItem pick = new MenuItem { Header = VolumeNames[i], ToggleType = MenuItemToggleType.Radio, GroupName = "volume" };
                pick.Click += Guarded(delegate { SetVolume(percent); });
                volumePicks.Add(pick);
                volume.Items.Add(pick);
            }
            settings.Items.Add(volume);
            voiceStyle = new MenuItem { Header = "Voice style" };
            MenuItem style = voiceStyle;
            MenuItem pitch = new MenuItem { Header = "Pitch" };
            for (int i = 0; i < PitchNames.Length; i++)
            {
                int semitones = i - VoiceFx.MostPitch;
                MenuItem pick = new MenuItem { Header = PitchNames[i], ToggleType = MenuItemToggleType.Radio, GroupName = "pitch" };
                pick.Click += Guarded(delegate { SetPitch(semitones); HearStyle(); });
                pitchPicks.Add(pick);
                pitch.Items.Add(pick);
            }
            MenuItem speed = new MenuItem { Header = "Speed" };
            for (int i = 0; i < Paces.Length; i++)
            {
                int percent = Paces[i];
                MenuItem pick = new MenuItem { Header = PaceNames[i], ToggleType = MenuItemToggleType.Radio, GroupName = "pace" };
                pick.Click += Guarded(delegate { SetPace(percent); HearStyle(); });
                pacePicks.Add(pick);
                speed.Items.Add(pick);
            }
            MenuItem robot = new MenuItem { Header = "Robot" };
            MenuItem glitchy = new MenuItem { Header = "Glitch" };
            for (int i = 0; i < Amounts.Length; i++)
            {
                int amount = Amounts[i];
                MenuItem robotPick = new MenuItem { Header = AmountNames[i], ToggleType = MenuItemToggleType.Radio, GroupName = "robot" };
                robotPick.Click += Guarded(delegate { SetRobot(amount); HearStyle(); });
                robotPicks.Add(robotPick);
                robot.Items.Add(robotPick);
                MenuItem glitchPick = new MenuItem { Header = AmountNames[i], ToggleType = MenuItemToggleType.Radio, GroupName = "glitch" };
                glitchPick.Click += Guarded(delegate { SetGlitch(amount); HearStyle(); });
                glitchPicks.Add(glitchPick);
                glitchy.Items.Add(glitchPick);
            }
            style.Items.Add(pitch);
            style.Items.Add(speed);
            style.Items.Add(robot);
            style.Items.Add(glitchy);
            // Her voice layers (Lachy, 29 Oct): two copies of her mixed in under her, each with its own pitch and delay. Pitch above
            // is Main's.
            layersItem = new MenuItem { Header = "Layers", ToggleType = MenuItemToggleType.CheckBox };
            layersItem.Click += Guarded(delegate { SetLayers(VoiceFx.Layers.Turned(!VoiceFx.Layers.On)); HearStyle(); });
            style.Items.Add(layersItem);
            for (int layer = 1; layer <= 2; layer++)
            {
                int which = layer;
                MenuItem layerPitch = new MenuItem { Header = "Layer " + layer + " pitch" };
                foreach (double semitones in LayerPitches)
                {
                    double picked = semitones;
                    MenuItem pick = new MenuItem { Header = VoiceFx.Layering.PitchName(semitones), ToggleType = MenuItemToggleType.Radio, GroupName = "layer" + layer + "pitch" };
                    pick.Click += Guarded(delegate { SetLayers(VoiceFx.Layers.With(which, picked, VoiceFx.Layers.DelayOf(which))); HearStyle(); });
                    layerPitchPicks[layer - 1].Add(pick);
                    layerPitch.Items.Add(pick);
                }
                MenuItem layerDelay = new MenuItem { Header = "Layer " + layer + " delay" };
                foreach (int ms in LayerDelays)
                {
                    int picked = ms;
                    MenuItem pick = new MenuItem { Header = VoiceFx.Layering.DelayName(ms), ToggleType = MenuItemToggleType.Radio, GroupName = "layer" + layer + "delay" };
                    pick.Click += Guarded(delegate { SetLayers(VoiceFx.Layers.With(which, VoiceFx.Layers.PitchOf(which), picked)); HearStyle(); });
                    layerDelayPicks[layer - 1].Add(pick);
                    layerDelay.Items.Add(pick);
                }
                style.Items.Add(layerPitch);
                style.Items.Add(layerDelay);
            }
            settings.Items.Add(style);
            checkInsItem = new MenuItem { Header = "Check in on me", ToggleType = MenuItemToggleType.CheckBox };
            checkInsItem.Click += Guarded(delegate { SetCheckIns(Saved.NoCheckIns); });
            settings.Items.Add(checkInsItem);
            MenuItem pops = new MenuItem { Header = "Pop-ins" };
            for (int i = 0; i < PopNames.Length; i++)
            {
                int pace = i;
                MenuItem pick = new MenuItem { Header = PopNames[i], ToggleType = MenuItemToggleType.Radio, GroupName = "pops" };
                pick.Click += Guarded(delegate { SetPopPace(pace); });
                popPicks.Add(pick);
                pops.Items.Add(pick);
            }
            settings.Items.Add(pops);
            onTopItem = new MenuItem { Header = "Always on top", ToggleType = MenuItemToggleType.CheckBox };
            onTopItem.Click += Guarded(delegate { SetOnTop(Saved.NotOnTop); });
            settings.Items.Add(onTopItem);
            watchItem = new MenuItem { Header = "Watch my screen", ToggleType = MenuItemToggleType.CheckBox };
            watchItem.Click += Guarded(delegate { SetWatch(!Saved.Watch); });
            settings.Items.Add(watchItem);
            MenuItem gaps = new MenuItem { Header = "Glance every" };
            for (int i = 0; i < GlanceGaps.Length; i++)
            {
                int seconds = GlanceGaps[i];
                MenuItem pick = new MenuItem { Header = GlanceGapNames[i], ToggleType = MenuItemToggleType.Radio, GroupName = "gaps" };
                pick.Click += Guarded(delegate { SetGlanceGap(seconds); });
                gapPicks.Add(pick);
                gaps.Items.Add(pick);
            }
            settings.Items.Add(gaps);
            caughtUpItem = new MenuItem { Header = "Keep her caught up", ToggleType = MenuItemToggleType.CheckBox };
            caughtUpItem.Click += Guarded(delegate { SetCaughtUp(Saved.NoCaughtUp); });
            settings.Items.Add(caughtUpItem);
            loginItem = new MenuItem { Header = "Start at login", ToggleType = MenuItemToggleType.CheckBox };
            loginItem.Click += Guarded(delegate { SetLogin(!StartsAtLogin); });
            settings.Items.Add(loginItem);
            discordItem = new MenuItem { Header = "Show on Discord", ToggleType = MenuItemToggleType.CheckBox };
            discordItem.Click += Guarded(delegate { SetDiscord(Saved.NoDiscord); });
            settings.Items.Add(discordItem);
            // Security, like Windows' SECURITY window (Lachy, 29 Oct): Lockdown, Guarded, Trusted and Blackwall set the toggles
            // under them, and flipping one makes it Custom. Each toggle has its plain line. Off means she asks first and does it
            // on your yes. Mac and Linux have the first five, Keep personal details out of her memories, Use tools your mods added
            // and Run terminal commands, plus Use your mouse and keyboard for jobs once her hands are ready (MacFingers on a Mac,
            // uinput or capri-input on Linux). There's no "Hey Capri" row here: Listen for Capri sits under VOICE and works on
            // Mac and Linux once her local ears are set up.
            securityMenu = new MenuItem { Header = "Security: " + Security.PresetName };
            for (int i = 0; i <= Security.Custom; i++)
            {
                int preset = i;
                MenuItem pick = new MenuItem { Header = Security.Presets[i], ToggleType = MenuItemToggleType.Radio, GroupName = "security", IsEnabled = i != Security.Custom };
                ToolTip.SetTip(pick, Security.PresetLine(i));
                pick.Click += Guarded(delegate { if (preset != Security.Custom) Security.Pick(preset); });
                securityPicks.Add(pick);
                securityMenu.Items.Add(pick);
            }
            securityMenu.Items.Add(new Separator());
            for (int i = 0; i < Security.Count; i++)
            {
                if (!Security.Has(i) && !(OperatingSystem.IsLinux() && i == Security.Mouse)) continue;
                int toggle = i;
                StackPanel face = new StackPanel();
                face.Children.Add(new TextBlock { Text = Security.Names[i] });
                face.Children.Add(new TextBlock { Text = Security.Lines[i], FontSize = 11, Foreground = new SolidColorBrush(Look.Dim) });
                MenuItem item = new MenuItem { Header = face, ToggleType = MenuItemToggleType.CheckBox, Tag = i, IsVisible = Security.Has(i) };
                item.Click += Guarded(delegate { Security.Set(toggle, !Security.On(toggle)); });
                securityToggles.Add(item);
                securityMenu.Items.Add(item);
            }
            if (OperatingSystem.IsLinux())
            {
                inputSetupBreak = new Separator { IsVisible = !fingers };
                securityMenu.Items.Add(inputSetupBreak);
                inputSetup = new MenuItem { Header = "Set up mouse and keyboard...", IsVisible = !fingers };
                ToolTip.SetTip(inputSetup, "Copies the one command that lets her make her own mouse and keyboard through /dev/uinput.");
                inputSetup.Click += Guarded(delegate { CopyFingersSetup(); });
                securityMenu.Items.Add(inputSetup);
            }
            settings.Items.Add(securityMenu);
            settings.Items.Add(notes);
            settings.Items.Add(personality);
            settings.Items.Add(resetPersonality);
            settings.Items.Add(memoriesItem);
            settings.Items.Add(memories);
            MenuItem sizes = Tipped(new MenuItem { Header = "Size" }, "How big she is");
            foreach (string name in MenuSizeNames)
            {
                double size = Sizes[Array.IndexOf(SizeNames, name)];
                MenuItem pick = Tipped(new MenuItem { Header = name }, "Make her " + name.ToLowerInvariant());
                pick.Click += Guarded(delegate { Resize(size); });
                sizes.Items.Add(pick);
            }
            MenuItem report = Tipped(new MenuItem { Header = "Report a problem" }, "Tell us about a bug or a bad reply");
            report.Click += Guarded(delegate { Browse(IssuesPage); });
            MenuItem discord = Tipped(new MenuItem { Header = "Join the Discord" }, "Talk with other people who use Capri");
            discord.Click += Guarded(delegate { Browse(DiscordPage); });
            MenuItem help = Tipped(new MenuItem { Header = "Help" }, "Help, problems and updates");
            MenuItem helpPage = Tipped(new MenuItem { Header = "Help page" }, "Open her help page");
            helpPage.Click += Guarded(delegate { Browse(HelpPage); });
            MenuItem copyErrors = Tipped(new MenuItem { Header = "Copy error details" }, "Copy her error log to send to us");
            copyErrors.Click += Guarded(delegate { CopyErrors(); });
            MenuItem update = Tipped(new MenuItem { Header = "Check for updates" }, "Look for a newer Capri");
            update.Click += Guarded(delegate { CheckUpdate(true); });
            help.Items.Add(report);
            help.Items.Add(copyErrors);
            help.Items.Add(helpPage);
            help.Items.Add(discord);
            help.Items.Add(update);
            MenuItem quit = Tipped(new MenuItem { Header = "Quit Capri" }, "Close her until you start her again");
            quit.Click += Guarded(delegate { Quit(); });
            move.Items.Clear();
            move.Items.Add(sitItem);
            move.Items.Add(hangItem);
            move.Items.Add(napItem);
            move.Items.Add(screenItem);
            move.Items.Add(musicItem);
            move.Items.Add(danceItem);
            MenuItem wander = new MenuItem { Header = "Wander" };
            wander.Click += Guarded(delegate { SetWander(Saved.Wander == 0 ? 2 : 0); });
            move.Items.Add(wander);
            MenuItem title = new MenuItem { Header = "CAPRI / v" + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(), IsEnabled = false, Foreground = MainframeTheme.Rose };
            MenuItem frame = Tipped(new MenuItem { Header = "Open Mainframe" }, "Her settings and controls");
            frame.Click += Guarded(delegate { OpenMainframe(); });
            MenuItem nativeFilesMenu = Tipped(new MenuItem { Header = "File editor" }, "Edit her personality and her notes on you");
            nativeFilesMenu.Click += Guarded(delegate { OpenFiles(0); });
            MenuItem things = Tipped(new MenuItem { Header = "Her things" }, "Her files");
            things.Items.Add(nativeFilesMenu);
            hideItem = Tipped(new MenuItem { Header = "Hide Capri" }, "Hide her until you bring her back");
            hideItem.Click += Guarded(delegate { if (Away) ComeBack(); else HideAway(); });
            Tipped(move, "How and where she moves");
            Tipped(sitItem, "Sit on the window under her, or stand up");
            Tipped(hangItem, "Hang from the edge she's on, or let go");
            Tipped(napItem, "Nap until you wake her");
            Tipped(screenItem, "Send her to your other screen");
            Tipped(musicItem, "Dance when music plays");
            Tipped(danceItem, "Dance now, or stop");
            Tipped(wander, "Let her walk around your screen, or stay put");
            menu.Items.Add(title);
            menu.Items.Add(new Separator());
            menu.Items.Add(frame);
            menu.Items.Add(move);
            menu.Items.Add(sizes);
            menu.Items.Add(hideItem);
            menu.Items.Add(things);
            menu.Items.Add(help);
            menu.Items.Add(new Separator());
            menu.Items.Add(quit);
            menu.Opening += delegate { if (OperatingSystem.IsLinux() && Program.Smoke == null) InputReady(); Sync(); hideItem.Header = Away ? "Show Capri" : "Hide Capri"; };
            return menu;
        }

        private void Sync()
        {
            if (danceItem == null) return;
            for (int i = 0; i < wanderPicks.Count; i++) wanderPicks[i].IsChecked = i == Saved.Wander;
            danceItem.IsChecked = dancing;
            musicItem.IsChecked = !Saved.NoDance;
            introItem.IsChecked = !Saved.NoIntro;
            onTopItem.IsChecked = OnTop;
            string language = TheirLanguage, answering = Saved.ReplyLanguage ?? LanguagePair.SameName;
            foreach (MenuItem pick in languagePicks) pick.IsChecked = (string)pick.Tag == language;
            foreach (MenuItem pick in answerPicks) pick.IsChecked = (string)pick.Tag == answering;
            for (int i = 0; i < replyPicks.Count; i++) replyPicks[i].IsChecked = i == Replies;
            for (int i = 0; i < recallPicks.Count; i++) recallPicks[i].IsChecked = Recalls[i] == Brain.Recall;
            for (int i = 0; i < soundPicks.Count; i++) soundPicks[i].IsChecked = SoundLevels[i] == Sfx.Level;
            typingItem.IsChecked = TypingSound;
            discordItem.IsChecked = !Saved.NoDiscord;
            securityMenu.Header = "Security: " + Security.PresetName;
            for (int i = 0; i < securityPicks.Count; i++) securityPicks[i].IsChecked = i == Security.Preset;
            foreach (MenuItem item in securityToggles) { item.IsChecked = Security.On((int)item.Tag); if (OperatingSystem.IsLinux()) item.IsVisible = Security.Has((int)item.Tag); }
            if (inputSetup != null) inputSetup.IsVisible = inputSetupBreak.IsVisible = !fingers;
            memoriesItem.IsChecked = !Saved.NoMemories;
            checkInsItem.IsChecked = !Saved.NoCheckIns;
            for (int i = 0; i < popPicks.Count; i++) popPicks[i].IsChecked = i == PopPace;
            loginItem.IsChecked = StartsAtLogin;
            watchItem.IsChecked = Saved.Watch;
            watchItem.IsEnabled = !Saved.Lite;
            for (int i = 0; i < gapPicks.Count; i++) gapPicks[i].IsChecked = GlanceGaps[i] == GlanceGap;
            caughtUpItem.IsChecked = !Saved.NoCaughtUp;
            quietItem.IsChecked = shushed;
            for (int i = 0; i < sleepPicks.Count; i++) sleepPicks[i].IsChecked = Sleeps[i] == SleepAfter;
            sitItem.Header = SitChoice;
            hangItem.Header = HangChoice;
            screenItem.IsVisible = Screens.All.Count > 1;
            stayItem.IsVisible = screenItem.IsVisible || Saved.StayOnScreen;
            stayItem.IsChecked = Saved.StayOnScreen;
            napItem.Header = NapChoice;
            for (int i = 0; i < bubblePicks.Count; i++) bubblePicks[i].IsChecked = i == BubbleTime;
            for (int i = 0; i < volumePicks.Count; i++) volumePicks[i].IsChecked = Volumes[i] == Voice.Loudness;
            for (int i = 0; i < pitchPicks.Count; i++) pitchPicks[i].IsChecked = i - VoiceFx.MostPitch == VoiceFx.Pitch;
            for (int i = 0; i < pacePicks.Count; i++) pacePicks[i].IsChecked = Paces[i] == VoiceFx.Speed;
            for (int i = 0; i < robotPicks.Count; i++) robotPicks[i].IsChecked = Amounts[i] == VoiceFx.Robot;
            for (int i = 0; i < glitchPicks.Count; i++) glitchPicks[i].IsChecked = Amounts[i] == VoiceFx.Glitch;
            VoiceFx.Layering layers = VoiceFx.Layers;
            if (layersItem != null) layersItem.IsChecked = layers.On;
            for (int layer = 1; layer <= 2; layer++)
            {
                for (int i = 0; i < layerPitchPicks[layer - 1].Count; i++) layerPitchPicks[layer - 1][i].IsChecked = LayerPitches[i] == layers.PitchOf(layer);
                for (int i = 0; i < layerDelayPicks[layer - 1].Count; i++) layerDelayPicks[layer - 1][i].IsChecked = LayerDelays[i] == layers.DelayOf(layer);
            }
        }

        // What Voice style's Layers menus have ticked, like Windows' VOICE LAYERS window: "On | +2, 25 ms | -2.5, 25 ms".
        internal string LayersShown
        {
            get
            {
                string[] pitchNames = new string[LayerPitches.Length], delayNames = new string[LayerDelays.Length];
                for (int i = 0; i < pitchNames.Length; i++) pitchNames[i] = VoiceFx.Layering.PitchName(LayerPitches[i]);
                for (int i = 0; i < delayNames.Length; i++) delayNames[i] = VoiceFx.Layering.DelayName(LayerDelays[i]);
                return (layersItem.IsChecked == true ? "On" : "Off") + " | " + Ticked(layerPitchPicks[0], pitchNames) + ", " + Ticked(layerDelayPicks[0], delayNames) + " | " + Ticked(layerPitchPicks[1], pitchNames) + ", " + Ticked(layerDelayPicks[1], delayNames);
            }
        }

        internal static VoiceFx.Layering LayersOf(Settings saved)
        {
            return new VoiceFx.Layering(saved.Layers, saved.LayerPitch1 ?? VoiceFx.Layering.HigherPitch, saved.LayerDelay1 ?? VoiceFx.Layering.Behind, saved.LayerPitch2 ?? VoiceFx.Layering.LowerPitch, saved.LayerDelay2 ?? VoiceFx.Layering.Behind);
        }

        internal void SetLayers(VoiceFx.Layering layers)
        {
            VoiceFx.Layers = layers ?? VoiceFx.Layering.Off;
            Saved.Layers = VoiceFx.Layers.On;
            Saved.LayerPitch1 = VoiceFx.Layers.Pitch1;
            Saved.LayerDelay1 = VoiceFx.Layers.Delay1;
            Saved.LayerPitch2 = VoiceFx.Layers.Pitch2;
            Saved.LayerDelay2 = VoiceFx.Layers.Delay2;
            Save();
            Sync();
        }

        // What Voice style's menus have ticked, like Windows' VOICE section: "+3 | 1.2x | 30% | 40%".
        internal string StyleShown
        {
            get
            {
                return Ticked(pitchPicks, PitchNames) + " | " + Ticked(pacePicks, PaceNames) + " | " + Ticked(robotPicks, AmountNames) + " | " + Ticked(glitchPicks, AmountNames);
            }
        }

        private static string Ticked(List<MenuItem> picks, string[] names)
        {
            for (int i = 0; i < picks.Count; i++) if (picks[i].IsChecked) return names[i];
            return "?";
        }

        internal void SetPitch(int semitones)
        {
            VoiceFx.Pitch = Math.Max(-VoiceFx.MostPitch, Math.Min(VoiceFx.MostPitch, semitones));
            Saved.Pitch = VoiceFx.Pitch;
            Save();
            Sync();
        }

        internal void SetPace(int percent)
        {
            VoiceFx.Speed = Math.Max(VoiceFx.Slowest, Math.Min(VoiceFx.Fastest, percent));
            Saved.Pace = VoiceFx.Speed;
            Save();
            Sync();
        }

        internal void SetRobot(int amount)
        {
            VoiceFx.Robot = Math.Max(0, Math.Min(100, amount));
            Saved.Robot = VoiceFx.Robot;
            Save();
            Sync();
        }

        internal void SetGlitch(int amount)
        {
            VoiceFx.Glitch = Math.Max(0, Math.Min(100, amount));
            Saved.Glitch = VoiceFx.Glitch;
            Save();
            Sync();
        }

        // Picking a style: she says a line in it so they hear it, like on Windows. ElevenLabs says the line once per voice; after
        // that its audio is restyled here, so trying settings spends no more credits.
        internal void HearStyle()
        {
            if (!Speaks)
            {
                Talk.Answer("(voice check)", Unspoken);
                return;
            }
            int ticket = ++asking;
            voice.Stop();
            ISpeaker speaker = Speaker;
            int speechTicket = speechGeneration;
            string id = speaker == elevenLabs ? voice.VoiceId : speaker is FishSpeaker ? Speakers.Fish + "\n" + fishVoice.Reference : speaker is OpenAiSpeaker ? Speakers.OpenAi + "\n" + openAiVoice.VoiceName : speaker is SystemSpeaker ? Speakers.SystemVoice + "\n" + Brain.Language : Saved.VoiceProvider + "\n" + localVoice.Url + "\n" + localVoice.Model + "\n" + localVoice.Speaker + "\n" + localVoice.Format;
            byte[] said = styleVoice == id ? styleSaid : null;
            Talk.Thinking("(voice check)");
            ThreadPool.QueueUserWorkItem(delegate
            {
                byte[] wav = null;
                string problem = null;
                try
                {
                    if (said == null) said = speaker.Speak(StyleLine);
                    wav = speaker is OwnedSpeaker ? said : VoiceFx.Styled(said, StyleLine);
                }
                catch (VoiceException error) { problem = Mac(error.Message); }
                catch (Exception error) { problem = Voice.Short("Voice glitched: " + error.Message); }
                Dispatcher.UIThread.Post(delegate
                {
                    if (said != null) { styleSaid = said; styleVoice = id; }
                    if (ticket != asking) return;
                    if (!SpeechCurrent(speaker, speechTicket)) wav = null;
                    double seconds = wav == null ? 0 : Voice.Seconds(wav);
                    if (seconds < 0.2) { Talk.Answer("(voice check)", problem ?? StyleLine); return; }
                    Talk.Answer("(voice check)", StyleLine, seconds);
                    voice.Play(wav);
                });
            });
        }

        internal string VolumePicked
        {
            get
            {
                for (int i = 0; i < volumePicks.Count; i++) if (volumePicks[i].IsChecked) return VolumeNames[i];
                return null;
            }
        }

        internal void SetVolume(int percent)
        {
            Voice.Loudness = Math.Max(10, Math.Min(150, percent));
            Saved.Volume = Voice.Loudness;
            Save();
            Sync();
        }

        internal int BubbleTime { get { return Math.Max(0, Math.Min(2, Saved.Bubble ?? 1)); } }

        internal string BubblePicked
        {
            get
            {
                for (int i = 0; i < bubblePicks.Count; i++) if (bubblePicks[i].IsChecked) return BubbleNames[i];
                return null;
            }
        }

        internal void SetBubbleTime(int level)
        {
            Saved.Bubble = Math.Max(0, Math.Min(2, level));
            Save();
            Sync();
        }

        // Sit here, or Stand up while she sits where she was put, like Windows' Move menu.
        internal string SitChoice { get { return seat != null && seat.Free ? "Stand up" : "Sit here"; } }
        internal string NapChoice { get { return napAsked || Asleep ? "Wake up" : "Go to sleep"; } }

        internal int SleepAfter { get { return Saved.SleepAfter ?? 120; } }

        internal string SleepPicked
        {
            get
            {
                for (int i = 0; i < sleepPicks.Count; i++) if (sleepPicks[i].IsChecked) return SleepNames[i];
                return null;
            }
        }

        internal void SetSleepAfter(int seconds)
        {
            Saved.SleepAfter = Math.Max(0, Math.Min(3600, seconds));
            Save();
            Sync();
            if (seconds <= 0 && Asleep) Wake();
        }

        // She dozes off like on Windows when nobody's touched the mouse or keyboard for Fall asleep after, standing, or sitting
        // up wherever she sits. Reading the idle time starts a process on Mac and Linux, so it's read
        // off her thread every 5 s awake and every second asleep, and a moved mouse wakes her at once on Mac and X11.
        internal void CheckSleep(double now)
        {
            if (napping) return;
            if (Asleep && sleptAt != null)
            {
                PixelPoint? mouse = Mouse();
                if (mouse != null && mouse.Value != sleptAt.Value) { Wake(); return; }
            }
            if (sleepChecking || now < nextSleepCheck) return;
            if (!Asleep && (SleepAfter <= 0 || !Drowsy)) return;
            nextSleepCheck = now + (Asleep ? 1 : 5);
            sleepChecking = true;
            Func<double> read = Idle;
            ThreadPool.QueueUserWorkItem(delegate
            {
                double idle = -1;
                try { idle = read(); }
                catch (Exception) { }
                Dispatcher.UIThread.Post(delegate { sleepChecking = false; Doze(idle); });
            });
        }

        // What she does with how long the mouse and keyboard have been left alone (-1 when the desktop won't say). Asleep, a
        // shorter wait than the last reading means they're back.
        internal void Doze(double idle)
        {
            if (idle < 0) return;
            if (Asleep)
            {
                if (napping) return;
                if (idle < sleepIdle) Wake();
                else sleepIdle = idle;
                return;
            }
            if (SleepAfter <= 0 || idle < SleepAfter || !Drowsy) return;
            Play(seat != null ? perchSleep : sleep);
            sleepIdle = idle;
            sleptAt = Mouse();
            nextSleepCheck = Now + 1;
        }

        private void Wake()
        {
            sleptAt = null;
            if (clip != perchSleep) { Play(wake); return; }
            // Asleep sitting up, she wakes where she sits, blinking her eyes open with a little glitch.
            Play(perch);
            clipStart -= (PerchBlinkFrom + 0.5) / perch.Fps;
            blinkWith = perchBlinkGlitch;
        }

        // "Go to sleep" from her menu, her brain or plain words, like on Windows: she finishes what she's saying, then sleeps
        // sitting up where she sits, or standing. Unlike the doze she falls into by herself, the mouse and keyboard don't wake her.
        internal string Nap(bool sleeping)
        {
            if (sleeping) ClonesOff();
            if (!sleeping)
            {
                bool resting = napAsked || napping || Asleep;
                napAsked = false;
                napping = false;
                if (Asleep) Wake();
                Sync();
                return resting ? "Woke up." : "Already awake.";
            }
            ComeBack();
            StopMoves();
            if (hanging) StandUp();
            EndWalk();
            dancing = false;
            napAsked = true;
            Sync();
            return "Going to sleep. A click on me wakes me up.";
        }

        // Her nap tool, which her brain calls from its own thread.
        private string NapTool(bool sleeping) { return Dispatcher.UIThread.CheckAccess() ? Nap(sleeping) : Dispatcher.UIThread.Invoke(new Func<string>(delegate { return Nap(sleeping); })); }

        // The nap they asked for starts once her line is done and she stands free or sits still, and ends when anything wakes her.
        internal void CheckNap()
        {
            if (napping && !Asleep) napping = false;
            if (!napAsked || clip != (seat != null ? perch : idle) || walking || dragging || pressed || falling || outro != null || away || quitting || !Talk.Quiet) return;
            napAsked = false;
            napping = true;
            sleptAt = null;
            Play(seat != null ? perchSleep : sleep);
        }

        internal bool Napping { get { return napping; } }

        // Her own moves, like on Windows: "teleport here" glitches her over to their mouse, "go to my other monitor" to the same
        // spot on another screen, and she sits, stands, hangs, hides and comes back. Lying down, walking or wandering off when
        // asked and riding the cursor are in Moves.cs. Lying down on a window they name isn't on a Mac yet, and her hands
        // say so before they get here.
        internal string MoveSelf(string action, string screen)
        {
            if (action == "stay_here")
            {
                bool already = Saved.StayOnScreen;
                SetStayOnScreen(true);
                string singleScreen = Screens.All.Count < 2 ? " You've only got the one screen right now, so I'll keep to it if you plug in another." : "";
                return (already ? "Already staying on this screen." : "Staying on this screen.") + singleScreen + " Drag me or send me to another screen to move where I stay, or say \"you can roam again\".";
            }
            if (action == "roam_screens")
            {
                bool wasStaying = Saved.StayOnScreen, wasStill = Saved.Wander <= 0;
                SetStayOnScreen(false);
                if (wasStill) SetWander(2);
                return wasStaying ? "Okay, I'll wander your other screens again." : wasStill ? "Okay, I'll wander again." : "I'm already free to wander all your screens.";
            }
            if (action == "move_mainframe") return MoveMainframe(screen);
            if (action == "hide")
            {
                if (away) return "Already hidden.";
                hideAsked = true;
                return "Hiding. Pick Show Capri in my tray menu to bring me back.";
            }
            hideAsked = false;
            if (action == "show")
            {
                if (!away) return "I'm right here.";
                ComeBack();
                return "Back.";
            }
            napAsked = false;
            napping = false;
            string move = AskedMove(action, screen);
            if (move != null) return move;
            StopMoves();
            if (action == "come_here")
            {
                PixelPoint? mouse = MouseAt != null ? MouseAt() : Mouse();
                if (mouse == null) return NoMouse(false);
                Teleport(mouse.Value);
                return "Teleporting to your mouse.";
            }
            if (action == "other_screen")
            {
                IReadOnlyList<Screen> all = Screens.All;
                Screen from = ScreenHere();
                int to = PickScreen(all, from, screen);
                if (to < 0) return all.Count < 2 ? "There's no other screen to go to." : "There's no screen like that to go to.";
                if (from != null && all[to].Bounds == from.Bounds) return "I'm already on " + ScreenName(all, to) + ".";
                Teleport(Across(Hip, from != null ? X11Safety.Work(from) : Area, X11Safety.Work(all[to])));
                return "Moving to " + ScreenName(all, to) + ".";
            }
            ComeBack();
            if (action == "sit")
            {
                if (seat != null && seat.Free) return "Already sitting.";
                SitHere();
                return "Sitting right here.";
            }
            if (action == "stand_up")
            {
                if (hanging) { LetGo(); return "Let go."; }
                if (seat == null) return "Already standing.";
                StandUp();
                return "Standing up.";
            }
            if (action == "hang")
            {
                if (hanging) return "Already hanging.";
                HangHere();
                return "Hanging right here.";
            }
            return "Couldn't move like that.";
        }

        private string MoveTool(string action, string screen) { return Dispatcher.UIThread.CheckAccess() ? MoveSelf(action, screen) : Dispatcher.UIThread.Invoke(new Func<string>(delegate { return MoveSelf(action, screen); })); }

        // She glitches out and back in with her hip on the point, kept on its screen, then falls onto what's under her.
        internal void Teleport(PixelPoint to)
        {
            PixelRect area = WorkAt(to);
            Action arrive = delegate
            {
                if (quitting) return;
                if (away) SetAway(false);
                if (!IsVisible) { Show(); Look.OnTopAgain(this); }
                walking = false;
                seat = null;
                falling = false;
                hanging = false;
                PixelPoint spot = Seated(to.X, to.Y);
                int wide = Px(body.Size);
                Move(new PixelPoint(Math.Max(area.X, Math.Min(spot.X, area.Right - wide)), Math.Max(area.Y, Math.Min(spot.Y, area.Bottom - wide))));
                Arrive();
                Raise(Now + 6);
            };
            if (away) arrive();
            else GlitchOut(arrive, true);
        }

        // Which of their screens "next", "left", "main", "here" or "2" means, from the given one, or -1. Screens count from the left.
        private int PickScreen(IReadOnlyList<Screen> all, Screen from, string which)
        {
            int[] x = new int[all.Count], y = new int[all.Count];
            int primary = 0, current = -1, pointed = -1;
            PixelPoint? mouse = MouseAt != null ? MouseAt() : Mouse();
            for (int i = 0; i < all.Count; i++)
            {
                PixelRect bounds = all[i].Bounds;
                x[i] = bounds.X + bounds.Width / 2;
                y[i] = bounds.Y + bounds.Height / 2;
                if (all[i].IsPrimary) primary = i;
                if (from != null && bounds == from.Bounds) current = i;
                if (mouse != null && bounds.Contains(mouse.Value)) pointed = i;
            }
            return Hands.PickScreen(x, y, null, primary, current, pointed, which);
        }

        private static string ScreenName(IReadOnlyList<Screen> all, int index)
        {
            if (all[index].IsPrimary) return "your main screen";
            if (all.Count == 2) return "your other screen";
            int place = 1;
            foreach (Screen other in all) if (other.Bounds.X < all[index].Bounds.X || (other.Bounds.X == all[index].Bounds.X && other.Bounds.Y < all[index].Bounds.Y)) place++;
            return "screen " + place;
        }

        // The same spot on another screen: as far across and down its working area as it was on the first.
        internal static PixelPoint Across(PixelPoint at, PixelRect from, PixelRect to)
        {
            double across = from.Width > 0 ? Math.Max(0, Math.Min(1, (at.X - from.X) / (double)from.Width)) : 0.5;
            double down = from.Height > 0 ? Math.Max(0, Math.Min(1, (at.Y - from.Y) / (double)from.Height)) : 0.5;
            return new PixelPoint(to.X + (int)Math.Round(across * to.Width), to.Y + (int)Math.Round(down * to.Height));
        }

        // A hide they asked for waits until she's said her line.
        internal void CheckHide()
        {
            if (!hideAsked || away || dragging || pressed || quitting || !Talk.Quiet) return;
            hideAsked = false;
            HideAway();
        }

        // Her animations by name, like on Windows. Her dance is her Move menu's Dance, on until "stop dancing".
        internal string Animate(string name)
        {
            StopMoves();
            if (name == "stop_dancing")
            {
                string moving = clip != null && clip.IsMove ? clip.Title : null;
                bool was = dancing || clip == dance || clip == perchDance || moving != null;
                danceHeld = musicOn;
                Dancing = false;
                if (clip == dance || clip == perchDance) Play(clip == perchDance ? perch : idle);
                else if (moving != null) Play(seat != null ? perch : idle);
                return moving != null ? "Stopped my " + moving.Replace('_', ' ') + "." : was ? "Stopped dancing." : "I wasn't dancing.";
            }
            napAsked = false;
            napping = false;
            ComeBack();
            if (hanging) LetGo();
            Clip move = MoveClip(name);
            if (move != null) return PlayMove(move);
            if (name == "dance")
            {
                danceHeld = false;
                Dancing = true;
                return "Dancing. Tell me to stop when you've had enough.";
            }
            bool perched = seat != null;
            if (name == "idle")
            {
                danceHeld = musicOn;
                Dancing = false;
                Play(perched ? perch : idle);
            }
            else if (name == "glitch") Play(perched ? perchGlitch : glitch);
            else if (name == "grin")
            {
                // Her grin is a standing one, so she gets up for it.
                if (perched) StandUp();
                Play(grin);
            }
            else if (name == "blink")
            {
                Play(perched ? perch : idle);
                blinkWith = Blinks(false);
            }
            else return "I don't have an animation called " + name + ".";
            return name == "idle" ? "Back to my idle." : name == "glitch" ? "Glitched." : name == "grin" ? "Grinning." : "Blinked.";
        }

        private string AnimateTool(string name) { return Dispatcher.UIThread.CheckAccess() ? Animate(name) : Dispatcher.UIThread.Invoke(new Func<string>(delegate { return Animate(name); })); }

        // Which of her animations is showing, by name, for the smoke test.
        internal string Playing
        {
            get
            {
                if (clip != null && clip.IsMove) return clip.Title;
                Clip[] named = { idle, glitch, grin, dance, perchDance, dangle, perch, perchGlitch, arrive, leave, sleep, wake };
                string[] names = { "idle", "glitch", "grin", "dance", "perch_music", "dangle", "perch", "perch_glitch", "arrive", "leave", "sleep", "wake" };
                int at = Array.IndexOf(named, clip);
                return at < 0 ? "other" : names[at];
            }
        }

        internal bool Blinking { get { return blinkWith != null; } }

        private bool Drowsy { get { return clip == (seat != null ? perch : idle) && !walking && !dragging && !pressed && !falling && outro == null && !away && !quitting && Talk.Quiet && (ContextMenu == null || !ContextMenu.IsOpen); } }

        // How one of her switches is set right now for her settings tool, the way her menus show it, or null for one only Windows has.
        internal bool? SettingOn(string name)
        {
            if (!Dispatcher.UIThread.CheckAccess()) return Dispatcher.UIThread.InvokeAsync(delegate { return SettingOn(name); }).GetAwaiter().GetResult();
            int careKind = Array.IndexOf(Hands.CareSettings, name);
            if (careKind >= 0) return CareOn((CareKind)careKind);
            switch (name)
            {
                case "hologram": return Hands.OnMac ? (bool?)Saved.Hologram : null;
                case "head_pats": return HeadPats;
                case "legacy_stand": return LegacyStand;
                case "follow_ups": return FollowUps;
                case "voice": return Speaks;
                case "quiet": return Shushed;
                case "check_ins": return CheckIns;
                case "wander": return Saved.Wander > 0;
                case "dance_to_music": return !Saved.NoDance;
                case "always_on_top": return OnTop;
                case "mini_player": return !Saved.NoPlayer;
                case "typing_sound": return TypingSound;
                case "glitch_in": return !Saved.NoIntro;
                case "watch_my_screen": return Saved.Watch;
                case "startup": return StartsAtLogin;
                case "discord_presence": return !Saved.NoDiscord;
                case "voice_layers": return VoiceFx.Layers.On;
                case "show_advanced": return Saved.AdvancedSettings;
                default: return null;
            }
        }

        // Flips one of her switches the way its menu item does, without her line about it, since her brain tells them what happened.
        internal string SetSetting(string name, bool on)
        {
            if (!Dispatcher.UIThread.CheckAccess()) return Dispatcher.UIThread.InvokeAsync(delegate { return SetSetting(name, on); }).GetAwaiter().GetResult();
            if (name == "watch_my_screen" && on && Saved.Lite)
                return "Open Lite features and turn on Watch my screen to leave Lite mode.";
            if (SettingOn(name) == on) return null;
            int careKind = Array.IndexOf(Hands.CareSettings, name);
            if (careKind >= 0) { SetCare((CareKind)careKind, on); return null; }
            switch (name)
            {
                case "hologram": return OperatingSystem.IsMacOS() ? Hologram(on ? "on" : "off") : "Hologram mode is on Windows and Mac, not Linux yet.";
                case "head_pats": SetHeadPats(on); break;
                case "legacy_stand": SetLegacyStand(on); break;
                case "follow_ups": SetFollowUps(on); break;
                case "voice": SetSpeak(on); break;
                case "quiet": ToggleShush(false); break;
                case "check_ins": SetCheckIns(on); break;
                case "wander": SetWander(on ? 2 : 0); break;
                case "dance_to_music": SetDanceToMusic(on); break;
                case "always_on_top": SetOnTop(on); break;
                case "mini_player": miniPlayer.SetEnabled(on); miniPlayer.Refresh(); break;
                case "typing_sound": SetTypingMode(on ? 1 : 2); break;
                case "glitch_in": SetIntro(on); break;
                case "watch_my_screen": SetWatch(on, false); break;
                case "startup": SetLogin(on, false); break;
                case "discord_presence": SetDiscord(on); break;
                case "voice_layers": SetLayers(VoiceFx.Layers.Turned(on)); break;
                case "show_advanced": SetAdvancedSettings(on); break;
            }
            Sync();
            return name == "voice" && on && !Speaks ? "Set up a voice under Mainframe > VOICE first." : null;
        }

        // The step nearest a value, for sliders whose value can sit between their steps.
        private static int Nearest(int[] steps, int value)
        {
            int near = 0;
            for (int i = 0; i < steps.Length; i++) if (Math.Abs(steps[i] - value) < Math.Abs(steps[near] - value)) near = i;
            return near;
        }

        // Which step one of her sliders is on, counted from the bottom the way her menus show it, or -1 for one only Windows has.
        internal int LevelOf(string name)
        {
            if (name == "music_app") return MusicApp;
            if (!Dispatcher.UIThread.CheckAccess()) return Dispatcher.UIThread.InvokeAsync(delegate { return LevelOf(name); }).GetAwaiter().GetResult();
            int careKind = Array.IndexOf(Hands.CareSettings, name);
            if (careKind >= 0) return Math.Max(0, Array.IndexOf(Hands.ValuesFor(name), CareTime((CareKind)careKind)));
            switch (name)
            {
                case "size": return Math.Max(0, Array.IndexOf(Sizes, Saved.Size));
                case "wander": return Saved.Wander;
                case "pop_ins": return PopPace;
                case "sleep": return Nearest(Sleeps, SleepAfter);
                case "volume": return Nearest(Volumes, Voice.Loudness);
                case "voice_speed": return Nearest(Paces, VoiceFx.Speed);
                case "replies": return Replies;
                case "reply_limit": return Brain.ReplyLength;
                case "mainframe_size": return Array.IndexOf(new[] { 0, 100, 125, 150, 175, 200 }, FrameSize(Saved.MainframeSize));
                case "mainframe_colours": return MainframeTheme.ClampLook(Saved.MainframeColours);
                case "bubble": return BubbleTime;
                case "glance_gap": return !Saved.Watch ? 0 : 1 + Math.Max(0, Array.IndexOf(GlanceGaps, GlanceGap));
                case "voice_pitch": return VoiceFx.Pitch + VoiceFx.MostPitch;
                case "voice_robot": return Nearest(Amounts, VoiceFx.Robot);
                case "voice_glitch": return Nearest(Amounts, VoiceFx.Glitch);
                case "voice_layers": return VoiceFx.Layers.On ? 1 : 0;
                case "layer_1_pitch": return LayerPitchStep(VoiceFx.Layers.Pitch1);
                case "layer_2_pitch": return LayerPitchStep(VoiceFx.Layers.Pitch2);
                case "layer_1_delay": return Nearest(LayerDelays, VoiceFx.Layers.Delay1);
                case "layer_2_delay": return Nearest(LayerDelays, VoiceFx.Layers.Delay2);
                case "sounds": return Nearest(SoundLevels, Sfx.Level);
                case "language": return Math.Max(0, Array.IndexOf(Hands.StepsOf(name), TheirLanguage));
                case "reply_language": return Saved.ReplyLanguage == null ? 0 : Math.Max(0, Array.IndexOf(Hands.StepsOf(name), Saved.ReplyLanguage));
                case "typing_sound": return Math.Max(0, Math.Min(2, Saved.Typing));
                default: return -1;
            }
        }

        // The step of a voice layer's pitch menu nearest a pitch in semitones.
        private static int LayerPitchStep(double pitch)
        {
            int near = 0;
            for (int i = 0; i < LayerPitches.Length; i++) if (Math.Abs(LayerPitches[i] - pitch) < Math.Abs(LayerPitches[near] - pitch)) near = i;
            return near;
        }

        // Moves one of her sliders to a step the way its menu does, without her line about it.
        internal string SetLevel(string name, int step)
        {
            if (!Dispatcher.UIThread.CheckAccess()) return Dispatcher.UIThread.InvokeAsync(delegate { return SetLevel(name, step); }).GetAwaiter().GetResult();
            if (!Hands.CrossSetting(name)) return "That Capri setting is only on Windows for now.";
            step = Hands.ClampLevel(name, step);
            if (step < 0) return null;
            int careKind = Array.IndexOf(Hands.CareSettings, name);
            if (careKind >= 0) { SetCareTime((CareKind)careKind, Hands.ValuesFor(name)[step]); return null; }
            VoiceFx.Layering layers = VoiceFx.Layers;
            if (name.StartsWith("layer_", StringComparison.Ordinal)) SetLayers(new VoiceFx.Layering(layers.On, name == "layer_1_pitch" ? LayerPitches[step] : layers.Pitch1, name == "layer_1_delay" ? LayerDelays[step] : layers.Delay1, name == "layer_2_pitch" ? LayerPitches[step] : layers.Pitch2, name == "layer_2_delay" ? LayerDelays[step] : layers.Delay2));
            else switch (name)
            {
                case "size": Resize(Sizes[step]); break;
                case "wander": SetWander(step); break;
                case "pop_ins": SetPopPace(step); break;
                case "music_app": SetMusicApp(step); break;
                case "sleep": SetSleepAfter(Sleeps[step]); break;
                case "volume": SetVolume(Volumes[step]); break;
                case "voice_speed": SetPace(Paces[step]); break;
                case "replies": SetReplies(step); break;
                case "reply_limit": SetReplyLength(step); break;
                case "mainframe_size": SetMainframeSize(new[] { 0, 100, 125, 150, 175, 200 }[step]); break;
                case "mainframe_colours": SetMainframeColours(step); break;
                case "bubble": SetBubbleTime(step); break;
                case "glance_gap": SetWatchEvery(step == 0 ? 0 : GlanceGaps[step - 1]); break;
                case "voice_pitch": SetPitch(step - VoiceFx.MostPitch); break;
                case "voice_robot": SetRobot(Amounts[step]); break;
                case "voice_glitch": SetGlitch(Amounts[step]); break;
                case "sounds": SetSounds(SoundLevels[step]); break;
                case "language": SetLanguage(Hands.StepsOf(name)[step]); break;
                case "reply_language": SetReplyLanguage(Hands.StepsOf(name)[step]); break;
                case "typing_sound": SetTypingMode(step); break;
            }
            Sync();
            return null;
        }

        // A voice preview her settings tool asked for plays once the reply it came with is over, unless they've asked something
        // else since.
        private bool styleCheckDue;
        private int styleAsked;
        internal void CheckStyle()
        {
            if (styleCheckDue && styleAsked != asking) styleCheckDue = false;
            if (styleCheckDue && Talk.Finished) { styleCheckDue = false; HearStyle(); }
        }
        // Her settings tool's actions. Mac and Linux have preview_voice, which plays her voice as it's set now after this reply.
        internal string SettingAction(string action)
        {
            if (!Dispatcher.UIThread.CheckAccess()) return Dispatcher.UIThread.InvokeAsync(delegate { return SettingAction(action); }).GetAwaiter().GetResult();
            if (action == "edit_check_in_lines") return EditCheckInLines();
            if (action != "preview_voice") return "That action is only on Windows for now.";
            if (!Speaks) return "My voice isn't ready. Set it up under Mainframe > VOICE first.";
            styleCheckDue = true;
            styleAsked = asking;
            return "I'll play my current voice after this reply.";
        }

        internal bool Shushed { get { return shushed; } }
        internal bool QuietShown { get { return quietItem.IsChecked; } }

        // Quiet or a nap they asked for: no glances, pop-ins, check-ins, cheers or jokes.
        private bool Hushed { get { return shushed || companionGuard || napAsked || napping; } }

        // Quiet, like Windows' quiet key, for when they focus or game: she stops what she's saying and doesn't glance, pop in,
        // check in, cheer or joke until it's turned off, but still answers when they talk to her. Starting her again ends it.
        internal void ToggleShush(bool say = true)
        {
            shushed = !shushed;
            nextPopIn = -1;
            nextGlance = -1;
            ForgetNudges();
            if (shushed) { StopNativeListening(); CancelSpeech(); }
            if (say) Talk.Answer("(quiet)", shushed ? "Going quiet. Turn off Quiet in my right-click menu when you want me back." : "I'm back, choom.");
            Sync();
            if (ShushChanged != null) ShushChanged();
        }

        internal bool StartsAtLogin { get { return File.Exists(LoginFile); } }
        internal bool LoginShown { get { return loginItem.IsChecked; } }

        internal void SetLogin(bool on, bool say = true)
        {
            if (!Limbs.SetLogin(LoginFile, Limbs.SelfPath(), on, OperatingSystem.IsMacOS()) && say) Talk.Answer("(start at login)", "Couldn't change that. I need to be able to write " + LoginFile + ".");
            Sync();
        }

        internal bool DiscordShown { get { return discordItem.IsChecked == true; } }

        internal string Picked
        {
            get
            {
                List<string> on = new List<string>();
                foreach (List<MenuItem> group in new[] { wanderPicks, languagePicks, replyPicks, recallPicks, soundPicks })
                    foreach (MenuItem pick in group) if (pick.IsChecked) on.Add(pick.Header.ToString());
                if (musicItem.IsChecked) on.Add("Dance to music");
                if (danceItem.IsChecked) on.Add("Dance");
                return string.Join(" | ", on);
            }
        }

        internal void SetStayOnScreen(bool on)
        {
            Saved.StayOnScreen = on;
            Save();
            Sync();
        }

        internal void SetDanceToMusic(bool on)
        {
            Saved.NoDance = !on;
            Save();
            Sync();
        }

        internal bool IntroShown { get { return introItem.IsChecked; } }
        internal bool OnTop { get { return !Saved.NotOnTop; } }
        internal bool Held { get { return pressed || dragging || desktopDrag; } }
        internal bool OnTopShown { get { return onTopItem.IsChecked; } }
        internal bool Raised { get { return raisedUntil >= 0; } }

        internal void SetOnTop(bool on)
        {
            Saved.NotOnTop = !on;
            raisedUntil = -1;
            Stack(on);
            Save();
            Sync();
        }

        // Her bubble, typing box and pill go with her, like on Windows.
        private void Stack(bool above)
        {
            Topmost = above;
            foreach (Window window in new Window[] { Talk.Bubble, Talk.Typer, Talk.Pill }) window.Topmost = above;
        }

        internal void Raise(double until)
        {
            if (OnTop) return;
            raisedUntil = until;
            raisedAsked = asking;
            raisedClicks = clicks;
            raisedPets = petTicket;
            Stack(true);
        }

        // Back to an ordinary window once her line's done and the time's up, or as soon as they touch her or talk to her: she stays
        // in front of what's there now until another window comes up, like Windows' pop-ins.
        internal void CheckRaised(double now)
        {
            if (raisedUntil < 0) return;
            bool touched = asking != raisedAsked || clicks != raisedClicks || petTicket != raisedPets || dragging || pressed || Talk.Typing;
            if (!touched && (now < raisedUntil || !Talk.Quiet)) return;
            raisedUntil = -1;
            Stack(OnTop);
        }

        internal void SetIntro(bool on)
        {
            Saved.NoIntro = !on;
            Save();
            Sync();
        }

        private void CheckMusic(double now)
        {
            if (Saved.NoDance || musicBusy || now < musicAt || Program.Smoke != null) return;
            musicAt = now + 2;
            musicBusy = true;
            Func<bool> playing = MusicPlaying;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool on = false;
                try { on = playing(); }
                catch (Exception) { }
                Dispatcher.UIThread.Post(delegate { musicBusy = false; HearMusic(on); });
            });
        }

        internal void HearMusic(bool on)
        {
            musicOn = on;
            if (!on) danceHeld = false;
        }

        internal void SetWander(int level)
        {
            Saved.Wander = Math.Max(0, Math.Min(4, level));
            nextWander = -1;
            Save();
            Sync();
        }

        internal void AskNickname()
        {
            ComeBack();
            Talk.AskFor(NameHeard, Brain.Nickname == null ? "What should I call you? Type a name and press Enter." : "I call you " + Brain.Nickname + ". Type a new name and press Enter, or choom to go back.", SetNickname);
        }

        internal void SetNickname(string typed)
        {
            string name = Brain.Nick(typed);
            Brain.Nickname = name.Length == 0 ? null : name;
            Saved.Nickname = Brain.Nickname;
            Save();
            Reply(++asking, NameHeard, Brain.Renamed(name));
        }

        // Get to know me, like on Windows: she asks what to call them, their pronouns and what they're into in her typing box, and
        // writes the answers to me.md. Their name is what she calls them too.
        internal void GetToKnow()
        {
            meetAt = -1;
            ComeBack();
            hideAsked = false;
            ++asking;
            Talk.AskFor("(get to know me)", meeting.Start(), Met);
        }

        internal bool GettingToKnow { get { return meeting.Asking; } }

        private void Met(string said)
        {
            string called;
            string next = meeting.Take(said, out called);
            if (next == null) { Hear(said); return; }
            if (called != null)
            {
                Brain.Nickname = called.Length == 0 ? null : called;
                Saved.Nickname = Brain.Nickname;
                Save();
            }
            if (meeting.Asking) { ++asking; Talk.AskFor(said, next, Met); }
            else Reply(++asking, said, next);
        }

        // On a new install, once she's said hello and her bubble's gone, she gets to know them.
        private void CheckMeet(double now)
        {
            if (meetAt < 0 || now < meetAt || away || dragging || pressed || outro != null || quitting || napAsked || napping || !Talk.Quiet) return;
            meetAt = -1;
            GetToKnow();
        }

        internal void SetLanguage(string language)
        {
            Saved.Language = Brain.LanguageCode(language) == "en" ? null : language;
            Brain.Language = LanguagePair.Reply(Saved.ReplyLanguage, Saved.Language);
            Brain.Forget();
            Save();
            Said.Warm();
            if (Program.Smoke == null) { Lingo.Use(Saved.Language); MainframeTheme.Reword(); }
            Sync();
        }

        internal string TheirLanguage { get { return Saved.ReplyLanguage == null ? Brain.Language ?? "English" : Brain.LanguageCode(Saved.Language) == "en" ? "English" : Saved.Language; } }

        internal void SetReplyLanguage(string answers)
        {
            Saved.ReplyLanguage = LanguagePair.Answers(answers);
            PointReplies();
            Brain.Forget();
            Save();
            Said.Warm();
            Sync();
        }

        private void PointReplies()
        {
            string answers = LanguagePair.Answers(Saved.ReplyLanguage);
            Saved.ReplyLanguage = answers;
            Brain.Matching = answers == LanguagePair.Auto;
            Brain.Firm = answers != null && !Brain.Matching;
            Brain.Language = LanguagePair.Reply(answers, Saved.Language);
        }

        private void Match(string said)
        {
            string heard = LanguagePair.Detect(said, Brain.Language ?? "English");
            if (heard == null) return;
            string now = Brain.LanguageCode(heard) == "en" ? null : heard;
            if (now == Brain.Language) return;
            Brain.Language = now;
            Said.Warm();
        }

        internal static string WordTable(string name)
        {
            using (Stream stream = typeof(Pet).Assembly.GetManifestResourceStream("Capri.Words." + name + ".txt"))
            {
                if (stream == null) return null;
                using (StreamReader reader = new StreamReader(stream, System.Text.Encoding.UTF8)) return reader.ReadToEnd();
            }
        }

        // Her own lines and the labels in her bubble, in their language: her brain translates them once and she keeps them in
        // lines-<language>.txt, like Windows. English needs nothing, and a line not translated yet stays English.
        private void StartSaid()
        {
            Said.Folder = Program.Smoke ?? folder;
            Said.Ask = delegate(string system, string user) { return SaidReply(user, Brain.SmallJob(system, user, 3000)); };
            Said.Ready = delegate { return Program.Smoke == null && Brain.Model != null; };
            Said.Reload();
            Said.Know(CapriDesktop.Brain.Greetings, PetLines, Sulks.PatPeaceLines, PopLines, NudgeLines, NoticedLines, SnubbedLines, HomeGameLines, HomeSongLines, LagLines);
            Said.Labels("startup", "pets you", "check-in", "pops in", "wants attention", "you noticed", "ignored", "Cyberpunk 2077", "Night City song", "CPU near 100%", "watch my screen");
        }

        // Her brain's numbered reply, cleaned before Said keeps it: a blank row would be saved as the whole line it
        // answers, and a label it wraps in brackets again would lose them to Said's label reader. A bracketed label is
        // unwrapped first, then a row with nothing left is dropped; the bubble puts its brackets back when it shows it.
        // Said's own label reader strips at most 20 characters inside brackets (app/Brain.cs:6491), so a longer
        // translated label keeps its brackets and is shown as it came.
        internal static string SaidReply(string asked, string reply)
        {
            if (string.IsNullOrEmpty(reply)) return reply;
            HashSet<string> labels = new HashSet<string>(StringComparer.Ordinal);
            foreach (string row in asked.Split('\n'))
            {
                System.Text.RegularExpressions.Match label = System.Text.RegularExpressions.Regex.Match(row, @"^\s*([0-9]{1,3})\s*[.):]\s*\(label\)\s");
                if (label.Success) labels.Add(label.Groups[1].Value);
            }
            System.Text.StringBuilder kept = new System.Text.StringBuilder(reply.Length);
            foreach (string row in reply.Split('\n'))
            {
                System.Text.RegularExpressions.Match numbered = System.Text.RegularExpressions.Regex.Match(row, @"^(\s*\**([0-9]{1,3})\s*[.):]\**\s*)(.+?)\s*$");
                if (!numbered.Success)
                {
                    // A bare marker answers nothing, and its leftover space would read as the line itself.
                    if (!System.Text.RegularExpressions.Regex.IsMatch(row, @"^\s*\**([0-9]{1,3})\s*[.):]\**\s*$")) kept.Append(row).Append('\n');
                    continue;
                }
                string text = numbered.Groups[3].Value;
                if (labels.Contains(numbered.Groups[2].Value))
                {
                    System.Text.RegularExpressions.Match wrapped = System.Text.RegularExpressions.Regex.Match(text, @"^\(([^()]{0,20})\)$");
                    if (wrapped.Success) text = wrapped.Groups[1].Value;
                }
                if (text.Trim().Length == 0) continue;
                kept.Append(numbered.Groups[1].Value).Append(text).Append('\n');
            }
            return kept.ToString();
        }

        // A label like (pops in) is translated as its bare words and put back in brackets for her bubble, so Said's
        // label reader never eats its own translation. Bare labels and English keep exactly what they had. A cache
        // written before the bare-label ask kept its row under the bracketed spelling, so that spelling is tried too.
        internal static string SaidLabel(string heard)
        {
            if (heard == null || heard.Length < 3 || heard[0] != '(' || heard[heard.Length - 1] != ')') return Said.Label(heard);
            string bare = heard.Substring(1, heard.Length - 2);
            string translated = Said.Label(bare);
            if (translated != bare && translated.Trim().Length > 0)
                return translated.Length > 1 && translated[0] == '(' && translated[translated.Length - 1] == ')' ? translated : "(" + translated + ")";
            // Read with Said.In, which neither learns nor warms: a miss still leaves the line English and the bare
            // key to be filled on her brain's next pass.
            string legacy = Said.In(heard);
            if (legacy == heard || legacy.Trim().Length == 0) return heard;
            return legacy[0] == '(' && legacy[legacy.Length - 1] == ')' ? legacy : "(" + legacy + ")";
        }

        internal int Replies { get { return Brain.ReplyLength >= 2 ? 3 : Brain.Wordiness; } }

        internal bool NvidiaBrain { get { return Brain.Remote != null && Brain.Remote.Kind == "nvidia"; } }

        internal void SetReplies(int level)
        {
            int step = Math.Max(0, Math.Min(3, level));
            Brain.Wordiness = Math.Min(2, step);
            Brain.ReplyLength = step == 3 ? 3 : 0;
            Saved.Replies = Brain.Wordiness;
            Saved.ReplyLength = Brain.ReplyLength;
            Save();
            Sync();
        }

        internal void SetRecall(int count)
        {
            Brain.Recall = Saved.LinuxMigrationVersion > 0 ? Math.Clamp(count, 0, 60) : count == 16 || count == 32 ? count : 8;
            Saved.Recall = Brain.Recall;
            Save();
            Sync();
        }

        internal void SetSounds(int level)
        {
            Sfx.Level = Math.Max(0, Math.Min(100, level));
            Saved.Sounds = Sfx.Level;
            Save();
            Sync();
            Sfx.Play(Cue.Hop);
        }

        internal bool ChimesOn { get { return !(Saved.NoChimeSent && Saved.NoChimeHeard && Saved.NoChimeListening); } }

        internal int ChimeVolume { get { int volume = Saved.ChimeVolume; return volume <= 0 ? Chimes.DefaultVolume : Math.Max(10, Math.Min(100, volume / 10 * 10)); } }

        internal int ChimeVolumeStep { get { return Math.Max(0, Math.Min(9, ChimeVolume / 10 - 1)); } }

        internal int ChimeSet { get { int set = Array.IndexOf(Chimes.Sets, Saved.ChimeSet ?? ""); return set < 0 ? Chimes.DefaultSet : set; } }

        internal int ChimeSetStep { get { return Math.Max(0, Array.IndexOf(Chimes.Picked, ChimeSet)); } }

        internal bool ChimeOn(Chime chime) { return chime == Chime.Sent ? !Saved.NoChimeSent : chime == Chime.Heard ? !Saved.NoChimeHeard : !Saved.NoChimeListening; }

        internal static void MigrateChimes(Settings saved)
        {
            if (!saved.NoChimes) return;
            saved.NoChimeSent = saved.NoChimeHeard = saved.NoChimeListening = true;
            saved.NoChimes = false;
        }

        internal void ShowChimes()
        {
            Chimes.On = ChimesOn;
            Chimes.Volume = ChimeVolume;
            Chimes.Set = ChimeSet;
            Chimes.Want(Chime.Sent, !Saved.NoChimeSent);
            Chimes.Want(Chime.Heard, !Saved.NoChimeHeard);
            Chimes.Want(Chime.Listening, !Saved.NoChimeListening);
        }

        internal void SetChime(Chime chime, bool on)
        {
            if (ChimeOn(chime) == on) return;
            ToggleChime(chime);
        }

        internal void ToggleChime(Chime chime)
        {
            if (chime == Chime.Sent) Saved.NoChimeSent = !Saved.NoChimeSent;
            else if (chime == Chime.Heard) Saved.NoChimeHeard = !Saved.NoChimeHeard;
            else Saved.NoChimeListening = !Saved.NoChimeListening;
            ShowChimes();
            if (!ChimesOn) Chimes.Hush();
            Save();
            Sync();
        }

        internal void SetChimeVolume(int percent)
        {
            Saved.ChimeVolume = Math.Max(10, Math.Min(100, percent / 10 * 10));
            ShowChimes();
            Save();
            Sync();
        }

        internal void SetChimeSet(int set)
        {
            set = Math.Max(0, Math.Min(Chimes.Sets.Length - 1, set));
            Saved.ChimeSet = set == Chimes.DefaultSet ? null : Chimes.Sets[set];
            ShowChimes();
            Save();
            Sync();
            Chimes.Play(Chime.Heard, true);
        }

        internal void PreviewChime() { Chimes.Play(Chime.Heard, true); }

        private void RefreshBrains()
        {
            if (Saved.NoAi) { ShowNoAi(); return; }
            if (Brain.Provider != null) { ShowPlanModel(); return; }
            if (MainframeTier > 0 && Brain.Remote == null) { NotifySettings(); return; }
            if (Brain.Remote != null) { ShowCloud(); ListCloud(); return; }
            string server;
            string serverKey;
            Brain.GetServer(out server, out serverKey);
            int request = ++localRequests;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string[] found = null;
                if (server != null)
                {
                    try { found = Brain.ServerModels(server, serverKey); }
                    catch (Exception) { }
                    Dispatcher.UIThread.Post(delegate
                    {
                        string currentServer, currentKey;
                        Brain.GetServer(out currentServer, out currentKey);
                        if (request == localRequests && MainframeTier == 0 && Brain.Remote == null && currentServer == server && currentKey == serverKey) ShowServer(found);
                    });
                    return;
                }
                try { found = Brain.InstalledModels(); }
                catch (Exception) { }
                Dispatcher.UIThread.Post(delegate { if (request == localRequests && MainframeTier == 0 && Brain.Server == server && Brain.Remote == null) ShowBrains(found); });
            });
        }

        // No AI: the Brain menu says so, and turning her brain back on brings back the one she had.
        private void ShowNoAi()
        {
            frameModels = Array.Empty<string>();
            frameProblem = null;
            NotifySettings();
            if (brainMenu == null) return;
            brainMenu.Items.Clear();
            brainMenu.Items.Add(new MenuItem { Header = "OFF · No AI · no brain at all", IsEnabled = false });
            brainMenu.Items.Add(new Separator());
            MenuItem back = new MenuItem { Header = "Turn her brain back on" };
            back.Click += Guarded(delegate { SetNoAi(false); });
            brainMenu.Items.Add(back);
        }

        internal void ShowBrains(string[] found)
        {
            frameModelServer = frameModelKey = frameModelProvider = null;
            if (found == null && Brain.Local != null && Brain.Remote == null) { frameModels = new[] { Brain.Model }; if (MainframeTier == 0) frameProblem = null; NotifySettings(); return; }
            frameModels = found ?? Array.Empty<string>();
            if (MainframeTier == 0) frameProblem = found == null ? NoOllama : null;
            NotifySettings();
            if (Brain.Remote != null) { ShowCloud(); return; }
            brainMenu.Items.Clear();
            if (found == null) brainMenu.Items.Add(new MenuItem { Header = NoOllama, IsEnabled = false });
            else if (found.Length == 0)
            {
                MenuItem fetch = new MenuItem { Header = pulling ? Pulling : PullChoice, IsEnabled = !pulling };
                fetch.Click += Guarded(delegate { PullBrain(); });
                brainMenu.Items.Add(fetch);
            }
            else
                foreach (string name in found)
                {
                    string model = name;
                    MenuItem pick = new MenuItem { Header = model, ToggleType = MenuItemToggleType.Radio, GroupName = "brain", IsChecked = model == Brain.Model };
                    pick.Click += Guarded(delegate { PickBrain(model); });
                    brainMenu.Items.Add(pick);
                }
            brainMenu.Items.Add(new Separator());
            if (found != null)
            {
                MenuItem more = new MenuItem { Header = pulling ? Pulling : "Download a model (Ollama or Hugging Face)...", IsEnabled = !pulling };
                more.Click += Guarded(delegate { AskPull(); });
                brainMenu.Items.Add(more);
            }
            MenuItem own = new MenuItem { Header = "Use my own server (OpenAI API)..." };
            own.Click += Guarded(delegate { AskServer(); });
            brainMenu.Items.Add(own);
            MenuItem provider = new MenuItem { Header = "Use my own provider with a key (OpenAI API)..." };
            provider.Click += Guarded(delegate { AskProvider(); });
            brainMenu.Items.Add(provider);
            // A cloud key thinks for her instead, for PCs that can't run Ollama's models well. NVIDIA's is free.
            brainMenu.Items.Add(new Separator());
            MenuItem free = new MenuItem { Header = "Get a free NVIDIA key" };
            free.Click += Guarded(delegate { GetFreeKey(); });
            MenuItem paste = new MenuItem { Header = KeyChoice };
            paste.Click += Guarded(delegate { AskBrainKey(); });
            brainMenu.Items.Add(free);
            brainMenu.Items.Add(paste);
        }

        private string Pulling { get { return "Downloading " + pullingName + (pulled >= 0 ? ": " + pulled + "%" : "..."); } }

        // On their own server the Brain menu lists its models, and can change its address or go back to Ollama.
        internal void ShowServer(string[] found)
        {
            Brain.GetServer(out string server, out string serverKey);
            if (Brain.Remote != null || server == null) return;
            frameModelServer = server;
            frameModelKey = serverKey;
            frameModelProvider = EndpointIdOf(Saved.BrainProvider);
            frameModels = found ?? Array.Empty<string>();
            frameProblem = found == null ? "Can't reach your server. Is it running?" : null;
            NotifySettings();
            brainMenu.Items.Clear();
            brainMenu.Items.Add(new MenuItem { Header = "My server at " + server + (serverKey == null ? "" : " (with a key)"), IsEnabled = false });
            if (found == null) brainMenu.Items.Add(new MenuItem { Header = "Can't reach it. Is it running?", IsEnabled = false });
            else if (found.Length == 0) brainMenu.Items.Add(new MenuItem { Header = "It lists no models", IsEnabled = false });
            else
                foreach (string name in found)
                {
                    string model = name;
                    string listedOn = server;
                    MenuItem pick = new MenuItem { Header = model, ToggleType = MenuItemToggleType.Radio, GroupName = "server", IsChecked = model == Brain.Model };
                    pick.Click += Guarded(delegate
                    {
                        if (!ReferenceEquals(found, frameModels) && (frameModelServer != listedOn || Array.IndexOf(frameModels, model) < 0)) return;
                        MainframePickListedModel(model);
                    });
                    brainMenu.Items.Add(pick);
                }
            brainMenu.Items.Add(new Separator());
            MenuItem change = new MenuItem { Header = "Change server address (no key)..." };
            change.Click += Guarded(delegate { AskServer(); });
            MenuItem changeKey = new MenuItem { Header = "Change provider address with a key..." };
            changeKey.Click += Guarded(delegate { AskProvider(); });
            MenuItem key = new MenuItem { Header = serverKey == null ? "Set provider key..." : "Change provider key..." };
            key.Click += Guarded(delegate { AskProviderKey(); });
            MenuItem forget = new MenuItem { Header = "Forget provider key" };
            forget.Click += Guarded(delegate { ForgetServerKey(); });
            MenuItem back = new MenuItem { Header = "Stop using my server and use Ollama" };
            back.Click += Guarded(delegate { LeaveServer(); });
            brainMenu.Items.Add(change);
            brainMenu.Items.Add(changeKey);
            brainMenu.Items.Add(key);
            if (serverKey != null) brainMenu.Items.Add(forget);
            brainMenu.Items.Add(back);
        }

        internal void AskPull()
        {
            ComeBack();
            Talk.AskFor(BrainHeard, "Type a model and press Enter: an Ollama one like qwen3:4b, or a Hugging Face GGUF like hf.co/bartowski/Qwen_Qwen3-4B-Instruct-2507-GGUF:Q4_K_M or its huggingface.co link.", delegate(string typed)
            {
                string name = Brain.PullName(typed);
                if (name == null) { Talk.Answer(BrainHeard, "That isn't a model name I can download. Try qwen3:4b or hf.co/user/repo."); return; }
                PullBrain(name);
            });
        }

        internal void AskServer()
        {
            ComeBack();
            Talk.AskFor("(brain server)", "Type your server's address, like http://localhost:8080 for llama-server or http://localhost:1234 for LM Studio, and press Enter.", delegate(string typed) { UseServer(typed, null); });
        }

        internal void AskProvider()
        {
            ComeBack();
            Talk.AskFor("(brain provider)", "Type your provider's address, like https://api.commandcode.ai/provider, and press Enter.", AskProviderKeyFor);
        }

        private void AskProviderKeyFor(string typed)
        {
            string server = Brain.ServerAddress(typed);
            if (server == null) { Talk.Answer("(brain provider)", "That address doesn't work. Try https://... or http://localhost:8080."); return; }
            Talk.AskKey("(brain provider)", "Paste the API key for " + server + " and press Enter. It stays on this computer.", delegate(string key) { UseServer(server, key); });
        }

        internal void AskProviderKey()
        {
            string server;
            string ignored;
            Brain.GetServer(out server, out ignored);
            if (server == null) return;
            ComeBack();
            Talk.AskKey("(brain provider)", "Paste the API key for " + server + " and press Enter. It stays on this computer.", delegate(string key) { UseServer(server, key); });
        }

        private void ForgetServerKey()
        {
            ComputerJobs.Stop();
            ownedVoice?.Cancel();
            StopNativeListening();
            Brain.Cancel();
            ++asking;
            string server;
            string ignored;
            Brain.GetServer(out server, out ignored);
            string id = EndpointIdOf(Saved.BrainProvider);
            bool removed = id == null ? WriteServerPair(ServerPairFile, server, null) : SaveEndpointKey(id, null);
            if (!removed)
            {
                Talk.Answer("(brain provider)", "Couldn't remove the saved provider key.");
                return;
            }
            Brain.SetServer(server, null);
            WriteSecret(ServerKeyFile, null, "provider key");
            RefreshBrains();
        }

        internal void UseServer(string typed) { UseServer(typed, null); }

        private void CheckServer(string server, string key, Action<string> report, Action<string[]> connected, Action<string[], Exception> stopped = null)
        {
            int ticket = ++asking;
            if (report == null) Talk.Thinking("(brain server)");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string[] found = null;
                Exception error = null;
                try { Brain.Probing = true; found = Brain.ServerModels(server, key); }
                catch (Exception failure) { error = failure; }
                finally { Brain.Probing = false; }
                Dispatcher.UIThread.Post(delegate
                {
                    if (ticket != asking || quitting) { report?.Invoke("Provider check cancelled."); return; }
                    if (found != null && found.Length > 0) { connected(found); return; }
                    if (stopped != null) { stopped(found, error); return; }
                    string problem = CatalogProblem(server, key, found, error);
                    if (report != null) report(problem); else Talk.Answer("(brain server)", problem);
                });
            });
        }

        private static string CatalogProblem(string server, string key, string[] found, Exception error)
        {
            BrainException problem = error as BrainException;
            if (problem != null && (problem.Status == 401 || problem.Status == 403)) return problem.Message;
            if (found != null) return "Your server at " + server + " lists no models. Load one in it first.";
            return key == null
                ? "Can't reach a server at " + server + ". Is it running?"
                : "Can't reach " + server + " with that key. Check the address and the key.";
        }

        internal void UseServer(string typed, string key, Action<string> report = null)
        {
            Action<string> say = report ?? (text => Talk.Answer("(brain server)", text));
            string server = Brain.ServerAddress(typed);
            if (server == null) { say("That address doesn't work. Try https://... or http://localhost:8080."); return; }
            key = (key ?? "").Trim();
            if (key.Length == 0) key = null;
            if (!EndpointKeySafe(server, key))
            {
                say("Use https:// for a provider elsewhere. A key over plain http isn't safe.");
                return;
            }
            CheckServer(server, key, report, found =>
            {
                string oldProvider = Saved.BrainProvider, oldAddress = Saved.BrainServer, oldModel = Saved.ServerModel;
                string model = Array.IndexOf(found, oldModel) >= 0 ? oldModel : found[0];
                bool saved;
                bool replacesNamed = EndpointIdOf(oldProvider) != null;
                if (replacesNamed)
                {
                    bool oldNative = Saved.NativePlan;
                    Saved.BrainProvider = Brain.Remote?.Kind;
                    Saved.BrainServer = server;
                    Saved.ServerModel = model;
                    Saved.NativePlan = false;
                    saved = WriteProviderSettings(() => WriteServerPair(ServerPairFile, server, key));
                    if (!saved)
                    {
                        Saved.BrainProvider = oldProvider;
                        Saved.BrainServer = oldAddress;
                        Saved.ServerModel = oldModel;
                        Saved.NativePlan = oldNative;
                    }
                }
                else saved = WriteServerPair(ServerPairFile, server, key);
                if (!saved) { say("Couldn't save the provider address and key."); return; }
                bool leftNoAi = LeaveNoAi();
                StopProviderWork();
                ++localRequests;
                Brain.SetServer(server, key);
                Saved.BrainServer = server;
                WriteSecret(ServerKeyFile, null, "provider key");
                if (Brain.Remote == null) Brain.Model = model;
                Saved.ServerModel = model;
                if (!replacesNamed || leftNoAi) Save();
                if (MainframeTier == 0) ShowServer(found);
                else NotifySettings();
                if (report != null)
                    report(Brain.Remote == null ? "Provider connected." : "Provider saved. Your cloud key is still in use.");
                else say(key == null ? "I'm thinking with " + model + " on your server now." + (Brain.Remote != null ? " Your cloud key still comes first until you forget it." : "") : "I'm thinking with " + model + " on " + server + " with your key now." + (Brain.Remote != null ? " Your cloud key still comes first until you forget it." : ""));
            });
        }

        // No AI stays on until a provider connects. Then, like Windows' provider, she's on NORMAL with it, and no tier's cloud
        // key comes back.
        private bool LeaveNoAi()
        {
            if (!Saved.NoAi) return false;
            Saved.NoAi = false;
            Brain.Off = false;
            Saved.BrainTier = 0;
            Brain.Remote = null;
            Saved.CloudModel = null;
            cloudModels = null;
            WriteSecret(BrainKeyFile, null, "brain key");
            return true;
        }

        private void StopProviderWork()
        {
            ComputerJobs.Stop();
            ownedVoice?.Cancel();
            StopNativeListening();
            Brain.Cancel();
            LeavePlan();
        }

        internal void PickServerModel(string model)
        {
            if (string.IsNullOrEmpty(model) || model == Brain.Model) return;
            ComputerJobs.Stop();
            ownedVoice?.Cancel();
            StopNativeListening();
            Brain.Cancel();
            LeavePlan();
            Brain.Model = model;
            string customId = EndpointIdOf(Saved.BrainProvider);
            if (customId != null && EndpointFor(Saved, customId) != null) RememberProviderModel(Saved, Saved.BrainProvider, model, 0);
            else Saved.ServerModel = model;
            Save();
        }

        internal void LeaveServer(Action<string> report = null)
        {
            ++asking;
            string named = EndpointIdOf(Saved.BrainProvider);
            if (named != null)
            {
                string old = Saved.BrainProvider, address = Saved.BrainServer;
                bool oldNative = Saved.NativePlan;
                Saved.BrainProvider = Brain.Remote?.Kind;
                Saved.BrainServer = null;
                Saved.NativePlan = false;
                if (!WriteProviderSettings(() => WriteServerPair(ServerPairFile, null, null)))
                {
                    Saved.BrainProvider = old;
                    Saved.BrainServer = address;
                    Saved.NativePlan = oldNative;
                    if (report == null) Talk.Answer("(brain server)", "Couldn't remove the saved provider.");
                    else report("Couldn't remove the saved provider.");
                    return;
                }
            }
            else if (!WriteServerPair(ServerPairFile, null, null))
            {
                if (report == null) Talk.Answer("(brain server)", "Couldn't remove the saved provider.");
                else report("Couldn't remove the saved provider.");
                return;
            }
            ComputerJobs.Stop();
            ownedVoice?.Cancel();
            StopNativeListening();
            Brain.Cancel();
            LeavePlan();
            Brain.SetServer(null, null);
            Saved.BrainServer = null;
            frameModels = Array.Empty<string>();
            WriteSecret(ServerKeyFile, null, "provider key");
            if (Brain.Remote == null) Brain.Model = null;
            if (named == null) Save();
            else NotifySettings();
            FindBrain();
            RefreshBrains();
            report?.Invoke("Provider forgotten.");
        }

        // On a cloud key the Brain menu lists that key's chat models, and can go back to Ollama.
        private void ShowCloud()
        {
            Cloud remote = Brain.Remote;
            if (remote == null || brainMenu == null) return;
            brainMenu.Items.Clear();
            brainMenu.Items.Add(new MenuItem { Header = remote.Name + " key ending " + Voice.Tail(remote.Key), IsEnabled = false });
            if (cloudModels == null) brainMenu.Items.Add(new MenuItem { Header = "Loading models...", IsEnabled = false });
            else
                foreach (string name in cloudModels)
                {
                    string model = name;
                    MenuItem pick = new MenuItem { Header = Brain.Shown(remote.Kind, model), ToggleType = MenuItemToggleType.Radio, GroupName = "cloud", IsChecked = model == remote.Model };
                    pick.Click += Guarded(delegate { PickCloud(model); });
                    brainMenu.Items.Add(pick);
                }
            brainMenu.Items.Add(new Separator());
            if (remote.Kind == "nvidia")
            {
                MenuItem stay = new MenuItem { Header = "Stay on my model", ToggleType = MenuItemToggleType.CheckBox, IsChecked = Saved.StayOnModel };
                stay.Click += Guarded(delegate { SetStay(!Saved.StayOnModel); });
                brainMenu.Items.Add(stay);
            }
            MenuItem back = new MenuItem { Header = "Forget the key and use Ollama" };
            back.Click += Guarded(delegate { ForgetBrainKey(); });
            brainMenu.Items.Add(back);
        }

        private void ListCloud()
        {
            Cloud remote = Brain.Remote;
            if (remote == null || cloudListing || cloudModels != null) return;
            cloudListing = true;
            string key = remote.Key;
            bool freeOnly = MainframeTier == 1;
            int request = ++cloudRequests;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> found = null;
                try { if (remote.Pass == null || PointsOn) found = Brain.CloudModels(key, freeOnly); }
                catch (BrainException error) { remote.RefusePass(error); }
                catch (Exception) { }
                Dispatcher.UIThread.Post(delegate
                {
                    if (request != cloudRequests) return;
                    cloudListing = false;
                    if (remote.Pass != null && (!PointsOn || remote.PassRefused)) { CheckPointsPass(); return; }
                    if (found == null || Brain.Remote == null || Brain.Remote.Key != key) return;
                    cloudModels = found;
                    if (found.Count > 0 && (Brain.Remote.Model == null || (freeOnly && Brain.Remote.Kind == "openrouter" && !Brain.Remote.Model.EndsWith(":free", StringComparison.Ordinal))))
                    {
                        string picked = KeyModel(Saved, Brain.Remote.Kind, found, freeOnly ? 1 : 2);
                        if (!string.IsNullOrEmpty(picked))
                        {
                            Brain.Remote.Model = picked;
                            Brain.Model = picked;
                            Saved.CloudModel = picked;
                            KeepBrainTier();
                            Save();
                        }
                    }
                    ShowCloud();
                });
            });
        }

        // The model rows at the top of the Brain menu, above its key choices.
        internal int BrainChoices
        {
            get
            {
                int count = 0;
                foreach (object item in brainMenu.Items) { if (item is Separator) break; count++; }
                return count;
            }
        }

        internal string FirstBrainChoice { get { MenuItem first = brainMenu.Items.Count > 0 ? brainMenu.Items[0] as MenuItem : null; return first == null ? null : first.Header as string; } }

        internal string BrainMenu
        {
            get
            {
                List<string> shown = new List<string>();
                foreach (object item in brainMenu.Items)
                {
                    MenuItem entry = item as MenuItem;
                    if (entry == null) shown.Add("-");
                    else shown.Add((entry.IsChecked ? "*" : "") + entry.Header + (entry.IsEnabled ? "" : " (off)"));
                }
                return string.Join(" | ", shown);
            }
        }

        // Her Security menu as it shows, for the smoke test: its header, then each preset and toggle with a star when it's
        // ticked, like "Security: Trusted | Lockdown | Guarded | *Trusted | Blackwall | Custom (off) | - | *Open apps, games and sites (On: ...)".
        internal string SecurityShown
        {
            get
            {
                List<string> shown = new List<string> { securityMenu.Header as string };
                foreach (object item in securityMenu.Items)
                {
                    if (item is Control && !((Control)item).IsVisible) continue;
                    MenuItem entry = item as MenuItem;
                    if (entry == null) { shown.Add("-"); continue; }
                    StackPanel face = entry.Header as StackPanel;
                    string name = face == null ? entry.Header as string : ((TextBlock)face.Children[0]).Text + " (" + ((TextBlock)face.Children[1]).Text + ")";
                    shown.Add((entry.IsChecked ? "*" : "") + name + (entry.IsEnabled ? "" : " (off)"));
                }
                return string.Join(" | ", shown);
            }
        }

        // Clicks a preset (0 to 3) or, with preset -1, a toggle in her Security menu, the way a click does.
        internal void ClickSecurity(int preset, int toggle)
        {
            MenuItem item = preset >= 0 ? securityPicks[preset] : securityToggles.Find(delegate(MenuItem entry) { return (int)entry.Tag == toggle; });
            item.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        }

        // Ollama has no models yet: she pulls her own brain, shows how far it's got on the Brain menu, then picks it and says so.
        internal void PullBrain() { SetUpLocalBrain(); }

        internal void PullBrain(string tag)
        {
            if (Saved.NoAi) SetNoAi(false);
            if (pulling) return;
            pulling = true;
            pullStopped = false;
            pulled = -1;
            pullingName = tag;
            Talk.Answer(BrainHeard, "Downloading my brain, " + tag + ". It can be a few GB. Mainframe > BRAIN shows its progress.");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string problem = null;
                try { Brain.Pull(tag, delegate(string status, long done, long total) { pulled = (int)(done * 100 / Math.Max(1, total)); }, delegate { return pullStopped; }); }
                catch (Exception error)
                {
                    System.Net.WebException web = error as System.Net.WebException;
                    problem = web != null && web.Response == null ? NoOllama : Brain.Plain(error.Message) ?? "Couldn't download my brain: " + Voice.Short(error.Message);
                }
                Dispatcher.UIThread.Post(delegate
                {
                    pulling = false;
                    pulled = -1;
                    if (Saved.NoAi) { NotifySettings(); return; }
                    if (MainframeTier == 0) frameProblem = problem;
                    NotifySettings();
                    if (problem != null) { Talk.Notice(BrainHeard, problem); return; }
                    Saved.Model = tag;
                    LeaveOwnBrain();
                    string currentServer, currentKey;
                    Brain.GetServer(out currentServer, out currentKey);
                    if (MainframeTier == 0 && !Saved.NoAi && Brain.Remote == null && currentServer == null) Brain.Model = tag;
                    Save();
                    Talk.Notice(BrainHeard, "My brain's in. Talk to me, choom.");
                });
            });
        }

        internal void PickBrain(string model)
        {
            if (string.IsNullOrEmpty(model) || model == Brain.Model) return;
            ComputerJobs.Stop();
            ownedVoice?.Cancel();
            StopNativeListening();
            Brain.Cancel();
            LeaveOwnBrain();
            // Her chat carries on with the new model, so changing brains never wipes what she was doing.
            Brain.Model = model;
            Saved.Model = model;
            Save();
        }

        internal string OpenNotes()
        {
            if (Program.Smoke == null) OpenFiles(1);
            return Brain.MemoryPath;
        }

        internal string OpenPersonality()
        {
            if (Program.Smoke == null) OpenFiles(0);
            return Brain.PersonalityPath;
        }

        internal void ResetPersonality()
        {
            ComeBack();
            string backup = Brain.ResetPersonality();
            Reply(++asking, PersonalityHeard, backup == null ? "Couldn't reset my personality. It lives in " + Brain.PersonalityPath + "." : backup.Length > 0 ? Brain.ResetKept : Brain.ResetDone);
        }

        // Off, she stops writing transcripts, folding and reading memories.md. Nothing gets deleted.
        internal void SetRemembering(bool on)
        {
            Saved.NoMemories = !on;
            Brain.Keeping = on;
            Save();
            Sync();
        }

        internal bool Remembers { get { return memoriesItem.IsChecked; } }
        internal bool LimitsHistory { get { return Saved.HistoryRetention == Retention.Limited; } }

        internal void SetHistoryLimit(bool on)
        {
            string previous = Saved.HistoryRetention;
            string previousSidecar = Saved.SidecarHistoryRetention;
            Saved.SidecarHistoryRetention = null;
            Saved.HistoryRetention = on ? Retention.Limited : null;
            if (!SaveResult() && Retention.Enabled(Path.Combine(folder, "cross.json")) != on)
            {
                Saved.HistoryRetention = previous;
                Saved.SidecarHistoryRetention = previousSidecar;
            }
            Sync();
        }

        // memories.md opens in their editor, made first if it isn't there yet. Her transcripts are in the folder beside it.
        internal string OpenMemories()
        {
            string path = Brain.MemoriesPath;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                Directory.CreateDirectory(Brain.TranscriptPath);
                if (!File.Exists(path)) File.WriteAllText(path, Brain.MemoriesHead);
            }
            catch (Exception) { return null; }
            if (Program.Smoke == null) Browse(path);
            return path;
        }

        internal static int WalkTarget(int at, int from, int to, int size, double side, double length)
        {
            int shortest = size / 2;
            int longest = size * 3;
            bool right = side < 0.5;
            if ((right ? to - at : at - from) < shortest) right = !right;
            int room = Math.Min(longest, right ? to - at : at - from);
            if (room < shortest) return at;
            int step = shortest + (int)((room - shortest) * length);
            return right ? at + step : at - step;
        }

        private int StrollFrom(int left, bool facingLeft) { return left + Px(body.Size * (facingLeft ? 0.41 : 0.1)) + Px(8); }

        private int StrollTo(int right, bool facingLeft) { return right - Px(body.Size * (facingLeft ? 0.1 : 0.41)) - Px(8); }

        internal bool Stroll()
        {
            if (MoveStuck) return false;
            if (walking || falling || dragging || outro != null || seat == null || seat.Free) return false;
            PixelPoint hip = Hip;
            PixelRect area = WorkAt(hip);
            if (seat.Y - Px(body.Size * StandY) < ScreenAt(hip).Y) return false;
            int from = StrollFrom(Math.Max(seat.Left, area.X), true);
            int to = StrollTo(Math.Min(seat.Right, area.Right), false);
            int target = WalkTarget(hip.X, from, to, Px(body.Size), random.NextDouble(), random.NextDouble());
            if (target == hip.X) return false;
            SetFacing(target < hip.X);
            PixelPoint standing = Standing(hip.X, seat.Y);
            walkTo = standing.X + target - hip.X;
            walking = true;
            Move(standing);
            walkStep = Now;
            walkCarry = 0;
            Play(walk);
            return true;
        }

        private void Walk(double now)
        {
            if (MoveStuck) { StayPut(); return; }
            double step = Math.Max(0, Math.Min(0.05, now - walkStep));
            walkStep = now;
            int gap = walkTo - anchor.X;
            walkCarry += body.Size * 0.42 * step * DesktopScaling;
            int stride = (int)walkCarry;
            walkCarry -= stride;
            if (Math.Abs(gap) <= stride) { Move(new PixelPoint(walkTo, anchor.Y)); EndWalk(); return; }
            Move(new PixelPoint(anchor.X + Math.Sign(gap) * stride, anchor.Y));
        }

        private void EndWalk()
        {
            if (!walking) return;
            PixelPoint hip = Hip;
            walking = false;
            if (seat != null) { Move(Seated(hip.X, seat.Y)); Play(perchGlitch); }
            else Play(idle);
            Save();
        }

        private void CheckWander(double now)
        {
            if (Saved.Wander <= 0) { nextWander = -1; return; }
            if (dragging || pressed || falling || walking || riding || lying || lieBy >= 0 || outro != null || quitting || seat == null || seat.Free || !Talk.Quiet || napAsked) return;
            double pace = WanderPaces[Saved.Wander - 1];
            if (nextWander < 0) nextWander = now + (20 + random.NextDouble() * 40) * pace;
            if (now < nextWander) return;
            nextWander = now + (45 + random.NextDouble() * 75) * pace;
            if (random.NextDouble() < 0.5 && Blink()) return;
            Wander();
        }

        internal bool Blink()
        {
            if (MoveStuck) return false;
            if (walking || falling || dragging || outro != null || quitting || seat == null || seat.Free) return false;
            PixelPoint hip = Hip;
            PixelRect area = WorkAt(hip);
            int from = StrollFrom(Math.Max(seat.Left, area.X), FacingLeft);
            int to = StrollTo(Math.Min(seat.Right, area.Right), FacingLeft);
            int target = WalkTarget(hip.X, from, to, Px(body.Size), random.NextDouble(), random.NextDouble());
            if (target == hip.X) return false;
            Ledge spot = seat;
            GlitchOut(delegate { Hop(spot, target); }, true);
            return true;
        }

        internal bool Wander(bool asked = false)
        {
            if (MoveStuck) return false;
            if (outro != null || quitting) return false;
            List<PixelRect> open = RoamScreens();
            List<Ledge> spots = new List<Ledge>();
            foreach (Ledge ledge in Ledges())
            {
                if (ledge.Right - ledge.Left < Px(body.Size / 2)) continue;
                if (seat != null && ledge.Window == seat.Window && ledge.Floor == seat.Floor && ledge.Y == seat.Y && (!ledge.Floor || ledge.Left == seat.Left)) continue;
                if (ledge.Y - Headroom < ScreenAt(new PixelPoint(ledge.Left, ledge.Y)).Y) continue;
                if (asked && !MoveRoom(ledge)) continue;
                PixelPoint middle = new PixelPoint(ledge.Left + (ledge.Right - ledge.Left) / 2, ledge.Y - 1);
                if (open != null && !open.Exists(screen => screen.Contains(middle))) continue;
                spots.Add(ledge);
            }
            if (spots.Count == 0) return false;
            Ledge spot = spots[random.Next(spots.Count)];
            int margin = Px(body.Size / 4);
            int x = spot.Left + margin + random.Next(Math.Max(1, spot.Right - spot.Left - 2 * margin));
            GlitchOut(delegate { Hop(spot, x); }, true);
            return true;
        }

        // The screens she may wander onto by herself, or null for anywhere: never one a full-screen window covers, like a game
        // or a video, and only her own while she's on a job or Stay on this screen is on.
        private List<PixelRect> RoamScreens()
        {
            if (MoveArea != null) return null;
            IReadOnlyList<Screen> all = Screens.All;
            List<Spot> windows = Windows();
            bool[] full = new bool[all.Count];
            int here = -1;
            PixelPoint hip = Hip;
            for (int i = 0; i < all.Count; i++)
            {
                PixelRect bounds = all[i].Bounds;
                full[i] = windows.Exists(window => window.Solid && window.Bounds.Contains(bounds));
                if (bounds.Contains(new PixelPoint(hip.X, hip.Y - 1))) here = i;
            }
            List<PixelRect> open = new List<PixelRect>();
            foreach (int i in Hands.RoamScreens(full, here, -1, JobActive || Saved.StayOnScreen)) open.Add(all[i].Bounds);
            return open;
        }

        private void Hop(Ledge spot, int x)
        {
            if (MoveStuck) { StayPut(); return; }
            if (askedHop && !MovePlace(ref spot, ref x))
            {
                Fall();
                Talk.Notice("(move)", "That ledge is gone. I'm dropping onto what's below.");
                return;
            }
            walking = false;
            seat = null;
            SetFacing(SitsLeft(x, WorkAt(new PixelPoint(x, spot.Y - 1)), Px(body.Size), FacingLeft), false);
            Move(Seated(x, spot.Y));
            Land(spot);
            if (seat == spot) Play(perchArrive);
            else Arrive(true);
        }

        internal void GlitchOut(Action then, bool hop = false)
        {
            ClearMoves();
            EndWalk();
            falling = false;
            hanging = false;
            fallTo = null;
            dropAfter = false;
            Play(seat != null ? perchLeave : leave);
            if (!Saved.PngOnly) Sfx.Play(hop ? Cue.Hop : Cue.Leave);
            outro = then;
            outroAt = Saved.PngOnly ? Now : clipStart + (clip.Count + 1) / clip.Fps;
        }

        private void Halt()
        {
            if (outro == null || quitting) return;
            outro = null;
            if (clip == leave || clip == perchLeave) Play(seat != null ? perch : idle);
        }

        internal void CheckPopIn(double now)
        {
            // Touching her, typing to her, opening her menu or asking her something while she's out from hiding keeps her out. Clicks
            // and pats are counted, since a quick click is over before this looks.
            if (popOut >= 0 && (asking != popAsked || clicks != popClicks || petTicket != popPets || dragging || pressed || Talk.Typing || (ContextMenu != null && ContextMenu.IsOpen))) popOut = -1;
            if (popOut >= 0 && now >= popOut && Talk.Quiet) { popOut = -1; HideAway(); }
            if (Saved.NoCheckIns || Hushed) { nextPopIn = -1; return; }
            if (nextPopIn < 0) nextPopIn = now + PopGap();
            if (now < nextPopIn || popChecking) return;
            nextPopIn = now + PopGap();
            if (!CanPop) return;
            popChecking = true;
            Func<double> read = Idle;
            ThreadPool.QueueUserWorkItem(delegate
            {
                double idle = -1;
                try { idle = read(); }
                catch (Exception) { }
                // Only while someone's at the computer, like on Windows. A desktop that doesn't say counts as someone there.
                Dispatcher.UIThread.Post(delegate { popChecking = false; if (idle <= 60 && CanPop && !Hushed && !Saved.NoCheckIns) PopIn(); });
            });
        }

        private bool CanPop { get { return !quitting && !dragging && !pressed && !falling && outro == null && popOut < 0 && nudgeOut < 0 && Talk.Quiet && (ContextMenu == null || !ContextMenu.IsOpen); } }

        // She glitches out if she's showing, then in at a random spot along the top of her screen, says hi and drops onto a window.
        internal void PopIn()
        {
            if (quitting) return;
            bool hidden = away;
            string line = PopLines[random.Next(PopLines.Length)];
            // With Stay put, or on a Sit here spot, she says hi from where she is.
            if (!hidden && (MoveStuck || Saved.Wander <= 0 || (seat != null && seat.Free)))
            {
                Blurt(PopHeard, line);
                popAsked = asking;
                popClicks = clicks;
                popPets = petTicket;
                popOut = -1;
                Raise(Now + 6);
                return;
            }
            Action arrive = delegate
            {
                Screen screen = ScreenHere();
                if (screen == null || quitting) return;
                // Only coming out of hiding restarts her wait to ask for attention: a pop-in nobody touched isn't them noticing her.
                if (away) SetAway(false);
                if (!IsVisible) { Show(); Look.OnTopAgain(this); }
                walking = false;
                seat = null;
                falling = false;
                PixelRect area = X11Safety.Work(screen);
                Move(new PixelPoint(area.X + random.Next(Math.Max(1, area.Width - Px(body.Size))), area.Y));
                Arrive();
                Blurt(PopHeard, line);
                popAsked = asking;
                popClicks = clicks;
                popPets = petTicket;
                popOut = hidden ? Now + 6 : -1;
                Raise(Now + 6);
            };
            if (hidden) arrive();
            else GlitchOut(arrive);
        }

        // A line she says by herself, typed out like her replies. It leaves asking alone, so it never counts as them asking her something.
        private void Blurt(string heard, string line)
        {
            SayOwn(asking, heard, line);
        }

        // A line of her own in their language, under its label in theirs too, like Windows' lines after "> sys: ".
        private void SayOwn(int ticket, string heard, string line)
        {
            Reply(ticket, heard, Said.Learn(line), null, false, null, SaidLabel(heard));
        }

        // Free for a line of her own: Check in on me on, showing, and not busy with them.
        internal bool Free { get { return !Saved.NoCheckIns && !Hushed && !away && CanPop; } }

        private void CheckHome(double now)
        {
            if (homeBusy || now - homeAt < 15) return;
            homeBusy = true;
            homeAt = now;
            bool cheers = !Saved.NoCheckIns;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool game = false, song = false;
                try
                {
                    game = Limbs.CyberpunkRunning();
                    NightCity.Running = game;
                    if (cheers) foreach (string playing in Music.Songs()) if (Hands.NightCity(playing)) song = true;
                }
                catch (Exception) { }
                Dispatcher.UIThread.Post(delegate
                {
                    homeBusy = false;
                    string line = Cheer(game, song, Now, Free);
                    if (line != null) Blurt(Array.IndexOf(HomeGameLines, line) >= 0 ? "(Cyberpunk 2077)" : "(Night City song)", line);
                });
            });
        }

        // Her cheer when the game starts or a Night City song comes on and she's free, or null. One she misses while busy waits for the next time.
        internal string Cheer(bool game, bool song, double now, bool free)
        {
            bool started = game && !homeGame, cameOn = song && !homeSong;
            homeGame = game;
            homeSong = song;
            if (!free) return null;
            if (started && now - gameCheered >= HomeGap) { gameCheered = now; return HomeGameLines[random.Next(HomeGameLines.Length)]; }
            if (cameOn && now - songCheered >= HomeGap) { songCheered = now; return HomeSongLines[random.Next(HomeSongLines.Length)]; }
            return null;
        }

        internal void ForgetCheers()
        {
            homeGame = homeSong = false;
            gameCheered = songCheered = -HomeGap;
        }

        private void CheckLag(double now)
        {
            if (now - lagAt < 15) return;
            lagAt = now;
            long idle, total;
            if (!Limbs.CpuTimes(out idle, out total)) return;
            double busy = lagTotal == 0 || total <= lagTotal ? 0 : 1 - (double)(idle - lagIdle) / (total - lagTotal);
            lagIdle = idle;
            lagTotal = total;
            string line = Lagging(busy, now, Free && !FullScreen());
            if (line != null) Blurt("(CPU near 100%)", line);
        }

        // Her joke once the CPU has been over 90% busy four checks in a row, about a minute, while she's free, or null.
        internal string Lagging(double busy, double now, bool free)
        {
            lagHot = busy >= 0.9 ? lagHot + 1 : 0;
            if (lagHot < 4 || !free || now - lagSaid < LagGap) return null;
            lagHot = 0;
            lagSaid = now;
            return LagLines[random.Next(LagLines.Length)];
        }

        internal void ForgetLag()
        {
            lagHot = 0;
            lagSaid = -LagGap;
        }

        private bool FullScreen()
        {
            Desk.Screens.Clear();
            foreach (Screen screen in Screens.All) Desk.Screens.Add(screen.Bounds);
            return Desk.Covering(Windows());
        }

        internal void CheckNudge(double now)
        {
            bool attending = clicks != noticedClicks || asking != noticedAsked || petTicket != noticedPets || dragging || pressed || Talk.Typing || (ContextMenu != null && ContextMenu.IsOpen);
            if (noticed < 0 || attending) { noticed = now; noticedClicks = clicks; noticedAsked = asking; noticedPets = petTicket; }
            if (nudgeOut >= 0)
            {
                if (attending)
                {
                    nudgeOut = -1;
                    nudgeGap = NudgeGap;
                    // A click, a pat, a drag or her menu gets a happy line; talking to her gets her answer instead.
                    if (!Talk.Typing && asking == nudgeAsked)
                    {
                        string line = careNudge ? careLines.Pick("Bored noticed") : NoticedLines[random.Next(NoticedLines.Length)];
                        if (line != null) { if (careNudge) SayOwn(asking, "(you noticed)", line); else Blurt("(you noticed)", line); }
                    }
                }
                else if (now >= nudgeOut && Talk.Quiet)
                {
                    nudgeOut = -1;
                    nudgeGap = Math.Min(nudgeGap * 2, NudgeGap * 4);
                    noticed = now;
                    if (!away) Snub();
                }
                return;
            }
        }

        private PixelPoint? Mouse()
        {
            try { return Desk.Pointer(); }
            catch (Exception) { return null; }
        }

        // She asks where she is when she's near the mouse or the desktop won't say where it is; otherwise she glitches over beside it.
        internal void Nudge(double now, PixelPoint? mouse, string words = null)
        {
            careNudge = words != null;
            string line = words ?? NudgeLines[random.Next(NudgeLines.Length)];
            PixelPoint hip = Hip;
            PixelRect area = mouse == null ? Area : WorkAt(mouse.Value);
            int wide = Px(body.Size);
            List<PixelRect> open = mouse == null || area.Contains(hip) ? null : RoamScreens();
            bool keptOff = open != null && !open.Exists(screen => screen.Contains(mouse.Value));
            if (mouse == null || Saved.Wander <= 0 || (seat != null && seat.Free) || keptOff || (area.Contains(hip) && Math.Abs(hip.X - mouse.Value.X) <= Math.Max(Px(300), wide * 2))) { Plead(now, line); return; }
            int x = mouse.Value.X - area.X < area.Width / 2 ? mouse.Value.X + wide / 2 : mouse.Value.X - wide - wide / 2;
            x = Math.Max(area.X, Math.Min(area.Right - wide, x));
            // Her wait to be noticed starts once she's there and has asked: a glitch-out cut short, by her window closing say, never asked.
            GlitchOut(delegate
            {
                walking = false;
                seat = null;
                falling = false;
                Move(new PixelPoint(x, area.Y));
                Arrive();
                Plead(Now, line);
            });
        }

        private void Plead(double now, string line)
        {
            nudgeOut = now + 20;
            nudgeAsked = asking;
            if (careNudge) SayOwn(asking, NudgeHeard, line); else Blurt(NudgeHeard, line);
            Raise(now + 20);
        }

        // Like on Windows, she only sulks out loud when someone's touched the computer in the last 20 s; she waits twice as long either way.
        private void Snub()
        {
            Func<double> read = Idle;
            bool caring = careNudge;
            ThreadPool.QueueUserWorkItem(delegate
            {
                double idle = -1;
                try { idle = read(); }
                catch (Exception) { }
                Dispatcher.UIThread.Post(delegate
                {
                    if (idle < 0 || idle >= 20 || away || outro != null || !Talk.Quiet) return;
                    string line = caring ? careLines.Pick("Bored ignored") : SnubbedLines[random.Next(SnubbedLines.Length)];
                    if (line != null) { if (caring) SayOwn(asking, "(ignored)", line); else Blurt("(ignored)", line); }
                });
            });
        }

        internal void ForgetNudges()
        {
            noticed = -1;
            nudgeOut = -1;
            nudgeGap = NudgeGap;
            noticedClicks = clicks;
            noticedAsked = asking;
            noticedPets = petTicket;
        }

        internal double NudgeOut { get { return nudgeOut; } }
        internal double Noticed { get { return noticed; } }
        internal double NudgeWait { get { return nudgeGap; } }

        internal int GlanceGap { get { return Saved.GlanceGap > 0 ? Saved.GlanceGap : 120; } }
        internal bool Glancing { get { return glancing; } }
        internal bool WatchShown { get { return watchItem.IsChecked; } }
        internal string GapShown
        {
            get
            {
                for (int i = 0; i < gapPicks.Count; i++) if (gapPicks[i].IsChecked) return GlanceGapNames[i];
                return "";
            }
        }

        internal void SetWatch(bool on, bool say = true)
        {
            if (Saved.Lite)
            {
                Saved.LiteWatch = false;
                if (Saved.Watch) ApplyWatch(false, false);
                else if (on && say) Talk.Answer("(watch my screen)", "Open Lite features to turn on Watch my screen.");
                return;
            }
            ApplyWatch(on, say);
        }

        private void ApplyWatch(bool on, bool say)
        {
            Saved.Watch = on;
            watchTicket++;
            nextGlance = -1;
            lastGlance = -1;
            lastPrint = null;
            watchTold = false;
            Save();
            Sync();
            string blind = on ? Unseeing() : null;
            if (say && blind != null) Talk.Answer("(watch my screen)", blind);
        }

        internal void SetGlanceGap(int seconds)
        {
            Saved.GlanceGap = seconds;
            if (Saved.Watch) nextGlance = Now + Math.Min(20, seconds);
            Save();
            Sync();
        }

        internal void SetWatchEvery(int seconds)
        {
            if (seconds <= 0) { if (Saved.Watch || Saved.Lite && Saved.LiteWatch) SetWatch(false); return; }
            if (Saved.Watch) SetGlanceGap(seconds);
            else
            {
                Saved.GlanceGap = seconds;
                // Windows' Watch Every turns it back on here; the help promises a pause, so this side keeps it paused.
                if (Saved.Lite) { Save(); Sync(); }
                else SetWatch(true);
            }
        }

        internal void SetCaughtUp(bool on)
        {
            Saved.NoCaughtUp = !on;
            Save();
            Sync();
        }

        // Why her brain can't watch, or null when it can.
        private string Unseeing()
        {
            Cloud remote = Brain.Remote;
            if (Brain.Model == null) return "My brain's offline, so I can't watch your screen yet.";
            if (remote != null && remote.Model == Brain.Unsighted) return remote.Model + " can't see screens. Pick one that can " + Brain.BrainMenu + (remote.Kind == "nvidia" ? ", like nvidia/nemotron-3.5-super-vl-120b-a12b." : ".");
            return null;
        }

        private void CheckGlance(double now)
        {
            if (!Saved.Watch || glancing || Hushed) return;
            Cloud remote = Brain.Remote;
            bool luna = remote != null && remote.Luna;
            if (luna && remote.LunaRead && remote.LunaGlancesLeft <= 0 && remote.LunaResets > DateTimeOffset.UtcNow)
            {
                nextGlance = Math.Max(nextGlance, now + 60);
                return;
            }
            int gap = luna ? Math.Max(GlanceGap, Math.Max(30, remote.LunaWatchMin)) : GlanceGap;
            if (nextGlance < 0) nextGlance = now + Math.Min(20, gap);
            if (now < nextGlance || Brain.Model == null || away || dragging || pressed || !Talk.Quiet) return;
            nextGlance = now + gap * (0.8 + random.NextDouble() * 0.4);
            if (Unseeing() != null) return;
            Glance(now);
        }

        // One look: a quiet screenshot, skipped when the screen hasn't changed since the last one, then her brain's line about it.
        internal void Glance(double now)
        {
            glancing = true;
            int ticket = asking;
            int watch = watchTicket;
            bool force = lastGlance < 0 || now - lastGlance >= 300;
            bool lunaGlance = Brain.Remote != null && Brain.Remote.Luna;
            byte[] before = lastPrint;
            string ask = Glances.Ask(RecentGlances(now)) + NightCity.GlanceFor(NightCity.Running);
            Func<byte[], string, string> seeing = Seeing ?? delegate(byte[] shot, string question) { return Brain.See(shot, Brain.Persona + Brain.Speech(), question, 140); };
            Func<double> idle = Idle;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string said = null, saw = null, problem = null;
                byte[] print = null;
                bool looked = false, blind = false;
                Brain.PassiveGlance = lunaGlance;
                try
                {
                    // Not while they've been away from the computer for 10 minutes, like on Windows.
                    if (idle() <= 600)
                    {
                        byte[] picture = Eyes.Peek();
                        print = Eyes.Print(picture);
                        if (print == null) blind = true;
                        else if (force || Glances.Moved(print, before))
                        {
                            byte[] shot = Eyes.Jpeg(picture, lunaGlance ? 768 : 1280);
                            looked = shot != null;
                            if (looked) said = Glances.Reply(seeing(shot, ask), out saw);
                        }
                    }
                }
                catch (Exception error)
                {
                    // Talking to her cancels a glance; that isn't a problem, like on Windows.
                    System.Net.WebException web = error as System.Net.WebException;
                    if (web == null || web.Status != System.Net.WebExceptionStatus.RequestCanceled)
                    {
                        looked = true;
                        problem = error.GetType().Name + ": " + error.Message;
                    }
                }
                finally { Brain.PassiveGlance = false; }
                Dispatcher.UIThread.Post(delegate { FinishGlance(ticket, watch, print, looked, blind, said, saw, problem); });
            });
        }

        private void FinishGlance(int ticket, int watch, byte[] print, bool looked, bool blind, string said, string saw, string problem)
        {
            glancing = false;
            if (!Saved.Watch || watch != watchTicket) return;
            if (blind)
            {
                // Said once each time Watch my screen goes on; she keeps trying quietly in case a tool turns up.
                if (!watchTold && Talk.Quiet && !away && !Hushed) { watchTold = true; Blurt("(watch my screen)", Eyes.Unwatchable); }
                return;
            }
            if (!looked) return;
            lastGlance = Now;
            lastPrint = print;
            if (problem != null)
            {
                lastPrint = null;
                if (problem != glanceFailed) { glanceFailed = problem; Brain.Log("glance", -1, problem); }
                // A brain that turned out not to see gets said once, like Windows' Mainframe note; other errors go in errors.txt.
                string unseen = Unseeing();
                if (unseen != null && !watchTold && Talk.Quiet && !away && !Hushed) { watchTold = true; Blurt("(watch my screen)", unseen); }
                return;
            }
            glanceFailed = null;
            if (string.IsNullOrEmpty(said)) { Glimpsed(saw); return; }
            // Quiet going on while she looked drops the line too, like on Windows.
            if (ticket != asking || away || Hushed || dragging || !Talk.Quiet) { lastPrint = null; Glimpsed(saw); return; }
            // A line about something she already brought up is dropped like a SKIP, so the same scene waits before she tries again.
            if (Glances.Repeats(said, RecentGlances(Now), Brain.Nickname)) { Glimpsed(saw); return; }
            glanced.Add(Tuple.Create(Now, said));
            Brain.Saw(saw, said);
            Brain.Remember(string.IsNullOrEmpty(saw) ? "(You glanced at their screen.)" : "(You glanced at their screen and saw: " + saw + ")", said);
            Reply(++asking, "(your screen)", said);
            // Her own glance isn't them paying her attention.
            noticedAsked = asking;
        }

        // With Keep her caught up on, a glance she kept quiet about still goes in her memory, so she can say what was on their screen.
        private void Glimpsed(string saw)
        {
            if (!Saved.NoCaughtUp) Brain.Saw(saw, null);
        }

        private List<string> RecentGlances(double now)
        {
            glanced.RemoveAll(delegate(Tuple<double, string> line) { return now - line.Item1 > Glances.Memory || now < line.Item1; });
            if (glanced.Count > 30) glanced.RemoveRange(0, glanced.Count - 30);
            return glanced.ConvertAll<string>(delegate(Tuple<double, string> line) { return line.Item2; });
        }

        internal double PopOut { get { return popOut; } }
        internal bool CheckIns { get { return !Saved.NoCheckIns; } }
        internal bool CheckInsShown { get { return checkInsItem.IsChecked; } }
        internal int PopPace { get { return Math.Max(0, Math.Min(2, Saved.PopPace ?? 1)); } }
        internal int MusicApp { get { return Math.Max(0, Math.Min(Hands.MusicSteps().Length - 1, Saved.MusicApp)); } }
        internal double PopGap() { return PopPaces[PopPace, 0] + random.NextDouble() * PopPaces[PopPace, 1]; }

        internal string PopsPicked
        {
            get
            {
                foreach (MenuItem pick in popPicks) if (pick.IsChecked) return pick.Header.ToString();
                return "";
            }
        }

        internal void SetCheckIns(bool on)
        {
            Saved.NoCheckIns = !on;
            nextPopIn = -1;
            ForgetNudges();
            Save();
            Sync();
        }

        internal void SetPopPace(int pace)
        {
            Saved.PopPace = Math.Max(0, Math.Min(2, pace));
            nextPopIn = -1;
            Save();
            Sync();
        }

        internal static readonly string[] LinuxMusicSteps = { "Spotify", "YouTube", "Deezer", "YouTube Music" };
        internal static int LinuxMusicPick(int app) { return app == 2 ? 0 : app < 2 ? app : app - 1; }
        internal static int LinuxMusicApp(int pick) { return pick < 2 ? pick : pick + 1; }

        internal void SetMusicApp(int app)
        {
            Saved.MusicApp = Math.Max(0, Math.Min(Hands.MusicSteps().Length - 1, app));
            Save();
            Sync();
        }

        internal static void Browse(string url)
        {
            try
            {
                if (OperatingSystem.IsMacOS()) Limbs.Launch("open", new[] { url });
                else if (OperatingSystem.IsLinux()) Limbs.Launch("xdg-open", new[] { url });
                else Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception) { }
        }

        internal void FindBrain()
        {
            if (Saved.NoAi || Brain.Provider != null || MainframeTier != 0) return;
            if (Program.Smoke != null && BrainKeyCheck != null) return;
            string saved = Saved.Model;
            string server;
            string serverKey;
            Brain.GetServer(out server, out serverKey);
            string provider = EndpointIdOf(Saved.BrainProvider) != null ? Saved.BrainProvider : null;
            string serverSaved = provider == null ? Saved.ServerModel : ProviderModel(Saved, provider, 0);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string model = null;
                try
                {
                    if (server == null) model = Brain.PickModel(Brain.InstalledModels(), saved, null);
                    else
                    {
                        string[] listed = Brain.ServerModels(server, serverKey);
                        model = Array.IndexOf(listed, serverSaved) >= 0 ? serverSaved : listed.Length > 0 ? listed[0] : null;
                    }
                }
                catch (Exception) { }
                Dispatcher.UIThread.Post(delegate
                {
                    string currentServer, currentKey;
                    Brain.GetServer(out currentServer, out currentKey);
                    if (Saved.NoAi || MainframeTier != 0 || Brain.Model != null || model == null || currentServer != server || currentKey != serverKey ||
                        EndpointIdOf(Saved.BrainProvider) != EndpointIdOf(provider)) return;
                    Brain.Model = model;
                    if (server == null) Saved.Model = model;
                    else if (provider == null) Saved.ServerModel = model;
                    else RememberProviderModel(Saved, provider, model, 0);
                    Save();
                });
            });
        }

        private readonly object remoteGate = new object();
        private RemoteLink remoteLink;
        private RemoteSink remoteSink;
        private RemoteState remoteState;
        private string remoteRelay, remoteProblem, remotePendingProblem, remoteNote = "";
        private bool remoteUnreadable, remoteDirty, remoteCode, remoteLoaded, remoteReadFailed;
        private int remoteGeneration;
        private Action<string, string> remoteChanged;
        private Action<string, string, string> remoteHeard;
        private Action<string, string, string, RemotePicture, Func<bool>, Action> remotePictured;
        private Action<string, string, List<RemoteSeedTurn>> remoteSeeded;
        private RemoteTurn remoteActive;
        private readonly List<RemoteTurn> remoteQueue = new List<RemoteTurn>();
        private readonly Dictionary<string, RemoteTurn> remoteNewest = new Dictionary<string, RemoteTurn>(StringComparer.Ordinal);
        private readonly Dictionary<int, RemoteTurn> remoteTickets = new Dictionary<int, RemoteTurn>();
        private readonly Dictionary<string, int> remoteSessions = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, RemoteHold> remoteHolds = new Dictionary<string, RemoteHold>(StringComparer.Ordinal);
        internal RemoteStore RemoteFiles;
        internal Func<RemoteState, string, Action<RemoteState>, RemoteLink> RemoteMake;
        internal Func<RemoteLink, RemoteSink> RemoteOutput;
        private Action<string, RemoteJson.Map> remoteJobHeard;
        private readonly List<RemoteJob> remoteJobs = new List<RemoteJob>();
        private RemoteJob remoteJob;
        [ThreadStatic] private static RemoteJob remoteJobActing;

        private sealed class RemoteJob
        {
            internal string Id, Task, State, Ask, AskId, Re, Last = "";
            internal long Started, Ended;
            internal int Steps, Answering;
            internal ComputerJob Job;
            internal RemoteTurn Phone;
            internal object Hold;
            internal object AskedHold;
            internal int AskedCount;
            internal ComputerJob AskedJob;
            internal ComputerAction AskedAction;
            internal bool Cancelled;
            internal readonly List<RemoteStep> Trail = new List<RemoteStep>();
        }

        private sealed class RemoteStep
        {
            internal int N;
            internal string Tool, Label;
            internal bool Done, Failed;
            internal ComputerAction Action;
        }

        private void RemoteJobSend(string device, string json, bool coalesce = true)
        {
            RemoteLink link = remoteLink;
            if (!RemoteLinkCurrent(link, remoteGeneration) || !Saved.RemoteOn) return;
            if (device == null) link.JobBroadcast(json);
            else link.JobSend(device, json, coalesce);
        }

        private static string RemoteJobState(RemoteJob run)
        {
            return RemoteMessages.JobState(run.Id, run.Task, run.State, run.Steps, run.Started, run.Ended, run.Ask, run.Re, run.AskId);
        }

        private RemoteJob RemoteJobNew(string task, RemoteTurn phone)
        {
            if (remoteJob != null && remoteJob.Ended == 0) RemoteJobSet(remoteJob, "stopped");
            if (remoteJob != null) { remoteJob.Job = null; remoteJob.Hold = null; remoteJob.Phone = null; foreach (RemoteStep step in remoteJob.Trail) step.Action = null; }
            RemoteJob run = new RemoteJob { Id = RemoteMessages.NewId(), Task = RemoteJobWords.RemoteJobTask(task), Started = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Re = phone == null ? null : phone.Id, Phone = phone };
            remoteJobs.Insert(0, run);
            if (remoteJobs.Count > 10) remoteJobs.RemoveAt(remoteJobs.Count - 1);
            remoteJob = run;
            return run;
        }

        private static List<string> RemoteJobActions(RemoteJob run, List<KeyValuePair<string, ToolArguments>> calls)
        {
            List<string> actions = new List<string>();
            if (calls != null)
                foreach (KeyValuePair<string, ToolArguments> call in calls)
                {
                    string action = RemoteJobWords.RemoteJobAction(call.Key, call.Value, Security.Needs(call.Key, call.Value), null);
                    if (action != null && !actions.Contains(action)) actions.Add(action);
                }
            ComputerJob job = run.Job;
            if ((calls == null || calls.Count == 0) && job != null && job.Waiting != null)
            {
                string action = RemoteJobWords.RemoteJobAction(job.Waiting.Action, null, job.WaitingToggle, job.WaitingRisk);
                if (action != null && !actions.Contains(action)) actions.Add(action);
            }
            return actions;
        }

        private void RemoteJobSet(RemoteJob run, string state)
        {
            if (run.Ended != 0) return;
            string previous = run.State;
            run.State = state;
            run.Ask = null;
            if (state == "asking")
            {
                List<KeyValuePair<string, ToolArguments>> calls = run.Hold == null ? null : Security.HeldCalls(run.Hold);
                int count = calls == null ? 0 : calls.Count;
                object hold = count == 0 ? null : run.Hold;
                ComputerJob job = hold == null ? run.Job : null;
                ComputerAction action = job?.Waiting;
                if (previous != "asking" || run.AskedHold != hold || run.AskedCount != count || run.AskedJob != job || run.AskedAction != action)
                    run.AskId = RemoteMessages.NewId();
                run.AskedHold = hold;
                run.AskedCount = count;
                run.AskedJob = job;
                run.AskedAction = action;
                List<string> actions = RemoteJobActions(run, calls);
                run.Ask = RemoteMessages.Clip(RemoteJobWords.RemoteJobQuestion(actions), 200);
                if (run.Job == null && actions.Count > 0)
                {
                    string title = string.Join(" and ", actions.ToArray());
                    run.Task = RemoteMessages.Clip(char.ToUpperInvariant(title[0]) + title.Substring(1), 200);
                }
                if (run.Phone != null && run.Phone.Current)
                {
                    run.Phone.Question = run.Ask;
                    if (run.Job != null) run.Phone.Hold = new RemoteHold { Turn = run.Phone, Job = run.Job, AskId = run.AskId };
                }
            }
            if (state != "running" && state != "asking")
            {
                run.Ended = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                run.AskId = null;
                run.AskedHold = null;
                run.AskedJob = null;
                run.AskedAction = null;
            }
            RemoteJobSend(null, RemoteJobState(run));
        }

        private void RemoteJobChanged(ComputerJob job, string state)
        {
            lock (remoteGate)
            {
                RemoteJob run = remoteJob;
                if (state == "running")
                {
                    if (remoteJobActing != null && remoteJobActing.Ended != 0) return;
                    if (run == null || run.Job != job)
                    {
                        if (remoteJobActing != null && remoteJobActing == run && run.Ended == 0) run.Job = job;
                        else { run = RemoteJobNew(job.Task, job.Phone); run.Job = job; }
                        RemoteJob tracked = run;
                        Func<bool> guard = job.Current;
                        job.Current = delegate { lock (remoteGate) return !tracked.Cancelled && (guard == null || guard()); };
                    }
                }
                if (run == null || run.Job != job) return;
                RemoteJobSet(run, state);
                if (run.Ended != 0) { run.Job = null; run.Hold = null; run.Phone = null; foreach (RemoteStep step in run.Trail) step.Action = null; }
            }
        }

        internal static void TimelineStep(ComputerJob job, ComputerAction action, bool done, bool failed)
        {
            if (job == null || action == null || !done) return;
            string typed = action.Action == "type" && !action.Secret && action.Risk != "secret" ? (action.Text ?? "").Trim() : "";
            string label = typed.Length > 0 && !failed ? "Typed " + Voice.InQuotes(Timeline.Line(typed, 32)) : RemoteJobWords.RemoteComputerLabel(action.Action, true, failed);
            string task = job.Task;
            TimelineLater(() => Timeline.Step(job, task, RemotePrivate.Mask(label), failed));
        }

        internal static void TimelineJob(ComputerJob job, string state)
        {
            if (state == "done" || state == "failed" || state == "stopped") TimelineLater(() => Timeline.Ended(job, state));
        }

        private static readonly System.Collections.Concurrent.ConcurrentQueue<Action> timelineWork = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        private static int timelineBusy;

        private static void TimelineLater(Action work)
        {
            timelineWork.Enqueue(work);
            if (Interlocked.CompareExchange(ref timelineBusy, 1, 0) == 0) ThreadPool.QueueUserWorkItem(_ => TimelineDrain());
        }

        private static void TimelineDrain()
        {
            do
            {
                while (timelineWork.TryDequeue(out Action work)) { try { work(); } catch (Exception) { } }
                Volatile.Write(ref timelineBusy, 0);
            }
            while (!timelineWork.IsEmpty && Interlocked.CompareExchange(ref timelineBusy, 1, 0) == 0);
        }

        private void RemoteJobStep(ComputerJob job, ComputerAction action, bool done, bool failed)
        {
            if (action == null) return;
            lock (remoteGate)
            {
                RemoteJob run = remoteJob;
                if (run == null || run.Job != job || run.Ended != 0) return;
                RemoteStep step = run.Trail.Find(item => item.Action == action);
                if (step == null)
                {
                    step = new RemoteStep { N = ++run.Steps, Tool = RemoteMessages.CleanText(action.Action, 64), Action = action };
                    run.Trail.Add(step);
                    if (run.Trail.Count > 30) run.Trail.RemoveAt(0);
                }
                step.Label = RemoteJobWords.RemoteComputerLabel(action.Action, done, failed);
                step.Done = done; step.Failed = failed; run.Last = step.Label;
                RemoteJobSend(null, RemoteMessages.JobStep(run.Id, step.N, step.Tool, step.Label, step.Done, step.Failed));
                RemoteJobSend(null, RemoteJobState(run));
            }
        }

        private void RemoteJobSecurity(object hold, string state, string words)
        {
            lock (remoteGate)
            {
                RemoteJob run = remoteJob;
                if (state == "asking")
                {
                    if (hold != Security.HoldingId) return;
                    List<KeyValuePair<string, ToolArguments>> calls = Security.HeldCalls(hold);
                    if (calls.Count == 0 || calls.Exists(call => call.Key == "run_terminal" || call.Key == "terminal_job" || RemoteTurn.AtPc(call.Key, call.Value))) return;
                    if (!calls.Exists(call => call.Key == "use_computer" || call.Key == "stream")) return;
                    if (run == null || run.Ended != 0 || run.Hold != hold && (run.Job == null || !ComputerJobs.IsCurrent(run.Job))) run = RemoteJobNew(null, RemoteTurn.Working);
                    run.Hold = hold;
                    RemoteJobSet(run, state);
                }
                else if (run != null && run.Hold == hold && run.Ended == 0)
                {
                    if (state == "running") { remoteJobActing = run; RemoteJobSet(run, state); }
                    else if (run.Job == null) RemoteJobSet(run, state);
                    else if (state == "stopped") RemoteJobSet(run, run.Job.Waiting == null ? "running" : "asking");
                    if (state != "running" && remoteJobActing == run) remoteJobActing = null;
                }
                if (state != "running" && state != "asking") remoteJobActing = null;
            }
        }

        private bool RemoteJobCurrent(RemoteJob run)
        {
            return run != null && run.Ended == 0 && (run.Answering > 0 || run.Job != null && ComputerJobs.IsCurrent(run.Job) || run.Hold != null && Security.HoldingId == run.Hold);
        }

        private void RemoteJobReplay(string device)
        {
            lock (remoteGate)
            {
                RemoteJob run = remoteJob;
                if (run == null || run.Ended != 0) return;
                RemoteJobSend(device, RemoteJobState(run));
                foreach (RemoteStep step in run.Trail) RemoteJobSend(device, RemoteMessages.JobStep(run.Id, step.N, step.Tool, step.Label, step.Done, step.Failed));
            }
        }

        private void RemoteJobBad(string device, string id)
        {
            RemoteJobSend(device, RemoteMessages.Error("bad-message", RemoteMessages.IdOk(id) ? id : null), coalesce: false);
        }

        private void RemoteJobCommand(RemoteLink link, int generation, int session, string device, RemoteJson.Map message)
        {
            RemoteJob stopped = null;
            lock (remoteGate)
            {
                if (!RemoteLinkCurrent(link, generation) || !Saved.RemoteOn || RemoteSession(device) != session || !link.HasSession(device)) return;
                string type = message.Text("type"), id = message.Text("id");
                if (type == "job.list")
                {
                    List<RemoteJson.Writer> list = new List<RemoteJson.Writer>();
                    foreach (RemoteJob item in remoteJobs) list.Add(RemoteMessages.JobInfo(item.Id, item.Task, item.State, item.Steps, item.Started, item.Ended).Text("last", item.Last));
                    RemoteJobSend(device, RemoteMessages.JobRecent(list));
                    return;
                }
                if (type != "job.stop" && type != "job.answer") return;
                RemoteJob run = remoteJob;
                bool yes = message.Is("yes", true);
                string askId = message.Text("ask_id");
                if (!RemoteMessages.IdOk(id) || !RemoteJobCurrent(run) || run.Id != id || type == "job.answer" && (run.State != "asking" || !RemoteMessages.IdOk(askId) || run.AskId != askId || !yes && !message.Is("yes", false))) { RemoteJobBad(device, id); return; }
                if (type == "job.stop")
                {
                    run.Cancelled = true;
                    RemoteJobSet(run, "stopped");
                    if (run.Hold != null) Security.Drop(run.Hold);
                    stopped = run;
                }
                else
                {
                    run.Answering++;
                    RemoteJobSet(run, "running");
                    Func<bool> current = delegate { lock (remoteGate) return RemoteLinkCurrent(link, generation) && Saved.RemoteOn && RemoteSession(device) == session && link.HasSession(device); };
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try
                        {
                            string result = null;
                            RemoteTurn turn = new RemoteTurn { Pet = this, Link = link, Sink = remoteSink, Device = device, Generation = generation, Session = session, Checking = current };
                            RemoteTurn.Run(turn, delegate { result = RemoteJobAnswer(run, askId, yes, current); }, delegate { });
                            if (result != null) RemoteJobAnswered(run, device, yes, result, current);
                            else lock (remoteGate) if (current()) RemoteJobBad(device, id);
                        }
                        catch (Exception)
                        {
                            lock (remoteGate) RemoteJobSet(run, "failed");
                        }
                        finally { lock (remoteGate) run.Answering--; }
                    });
                }
            }
            if (stopped != null) ComputerJobs.Stop();
        }

        private string RemoteJobAnswer(RemoteJob run, string askId, bool yes, Func<bool> current)
        {
            RemoteJob previous = remoteJobActing;
            try
            {
                object hold;
                int count;
                ComputerJob job;
                ComputerAction action;
                lock (remoteGate)
                {
                    if (run.AskId != askId || run.State != "running") return null;
                    if (!current() || remoteJob != run || run.Ended != 0)
                    {
                        if (remoteJob == run && run.Ended == 0 && (run.Job != null && run.Job.Waiting != null || run.Hold != null && Security.HoldingId == run.Hold)) RemoteJobSet(run, "asking");
                        return null;
                    }
                    remoteJobActing = run;
                    hold = run.AskedHold;
                    count = run.AskedCount;
                    job = run.AskedJob;
                    action = run.AskedAction;
                }
                string result;
                Func<bool> allowed = delegate { lock (remoteGate) return current() && remoteJob == run && run.Ended == 0 && run.AskId == askId; };
                if (hold != null)
                    result = Security.Resume(yes ? "yes" : "no", delegate(string tool, ToolArguments args)
                    {
                        if (!allowed()) return RemoteTurn.Ended;
                        Func<bool> guard = args.Current;
                        args.Current = delegate { lock (remoteGate) return !run.Cancelled && (guard == null || guard()); };
                        return Brain.Act(tool, args);
                    }, hold, count);
                else
                    result = action == null ? null : ComputerJobs.Answer(job, action, yes, allowed);
                lock (remoteGate)
                {
                    if (result == null && run.State == "running" && run.AskId == askId && run.Ended == 0 && (run.Hold != null && Security.HoldingId == run.Hold || run.Job != null && run.Job.Waiting != null && ComputerJobs.IsCurrent(run.Job))) RemoteJobSet(run, "asking");
                    if (run.State == "asking") return run.Ask;
                    if (result != null && result.EndsWith(Security.Yes, StringComparison.Ordinal))
                        return RemoteJobWords.RemoteJobQuestion(RemoteJobActions(run, run.Hold == null ? null : Security.HeldCalls(run.Hold)));
                    return result;
                }
            }
            finally { remoteJobActing = previous; }
        }

        private void RemoteJobAnswered(RemoteJob run, string device, bool yes, string result, Func<bool> current)
        {
            string said;
            lock (remoteGate) said = run.State == "asking" ? run.Ask : result;
            said = Brain.Clean(said ?? "");
            if (said.Length == 0) return;
            Brain.Remember(yes ? "yes" : "no", said);
            lock (remoteGate)
            {
                if (!current() || remoteSink == null) return;
                remoteSink.Reply(device, RemoteMessages.NewId(), null, RemoteTurn.Out(said, 16000), true);
            }
            Dispatcher.UIThread.Post(delegate { if (!quitting && !MacQuit.Quitting) Reply(asking, "(chat)", said); });
        }

        private bool RemoteJobReply(string text, bool fromMod)
        {
            if (!Security.Agrees(text) && !Security.Declines(text)) return false;
            RemoteJob run;
            string askId;
            lock (remoteGate)
            {
                run = remoteJob;
                if (run == null || run.State != "asking" || !RemoteJobCurrent(run)) return false;
                if (fromMod) return true;
                askId = run.AskId;
                run.Answering++;
                RemoteJobSet(run, "running");
            }
            int ticket = ++asking;
            Ask(ticket, text, 0, 0, null, delegate
            {
                try
                {
                    string result = RemoteJobAnswer(run, askId, Security.Agrees(text), delegate { return !quitting && !MacQuit.Quitting; });
                    lock (remoteGate) if (run.State == "asking") result = run.Ask;
                    if (result != null) Brain.Remember(text, result);
                    return result;
                }
                finally { lock (remoteGate) run.Answering--; }
            });
            return true;
        }

        private string RemoteHost { get { return string.IsNullOrWhiteSpace(Saved.RemoteHost) ? RemoteLink.DefaultHost : Saved.RemoteHost; } }

        private bool LoadRemote(bool refresh = false)
        {
            if (remoteUnreadable) return false;
            if (remoteDirty || remoteLink != null) return true;
            if (remoteLoaded && !refresh) return !remoteReadFailed;
            if (RemoteFiles == null) RemoteFiles = new RemoteStore(Program.Smoke ?? folder);
            RemoteState state;
            string relay;
            RemoteStoreResult result = RemoteFiles.Load(out state, out relay);
            remoteLoaded = true;
            remoteReadFailed = result == RemoteStoreResult.Unreadable;
            if (result == RemoteStoreResult.Unreadable)
            {
                StopRemote();
                remoteUnreadable = RemoteFiles.Damaged;
                if (remoteUnreadable) Saved.RemoteOn = false;
                remoteState = null;
                remoteRelay = null;
                remoteProblem = remoteUnreadable ? "The saved phones couldn't be read. Remove all phones to start again." : "The saved phones couldn't be opened right now. Try again.";
                return false;
            }
            remoteState = state;
            remoteRelay = relay;
            remoteProblem = null;
            return true;
        }

        private bool SaveRemote(RemoteState state, string relay, string failure)
        {
            if (RemoteFiles == null) RemoteFiles = new RemoteStore(Program.Smoke ?? folder);
            remoteState = state.Copy();
            remoteRelay = relay;
            remoteLoaded = true;
            remoteReadFailed = false;
            remotePendingProblem = failure;
            remoteDirty = RemoteFiles.Save(relay, state) != RemoteStoreResult.Saved;
            if (remoteDirty) { remoteProblem = failure; return false; }
            remoteUnreadable = false;
            remotePendingProblem = null;
            remoteProblem = null;
            return true;
        }

        private bool RemotePhones(RemoteState state, RemoteLink link)
        {
            List<RemoteDevice> phones = link.Devices();
            if (state.Devices.Count != phones.Count) return false;
            foreach (RemoteDevice phone in phones)
            {
                RemoteDevice copy = state.Find(phone.Id);
                if (copy == null || copy.Name != phone.Name || copy.Added != phone.Added || copy.From != phone.From || copy.Parent != phone.Parent) return false;
            }
            return true;
        }

        private void RetryRemoteSave()
        {
            lock (remoteGate)
            {
                if (!remoteDirty || remoteState == null || remoteLink != null && !RemotePhones(remoteState, remoteLink)) return;
                SaveRemote(remoteState, remoteRelay, remotePendingProblem ?? "The paired phones weren't saved.");
            }
        }

        private bool RemoteAction(bool refresh = false)
        {
            if (Program.Smoke != null && RemoteMake == null) return false;
            RetryRemoteSave();
            return LoadRemote(refresh || remoteReadFailed);
        }

        internal RemoteView ReadRemote()
        {
            RemoteLink link = remoteLink;
            string problem = remoteDirty ? remotePendingProblem : remoteProblem;
            RemoteView view = new RemoteView { On = Saved.RemoteOn && link != null, Host = RemoteHost, Status = link == null ? "off" : link.Status, Note = problem ?? remoteNote };
            if (link != null)
            {
                view.Ready = link.Ready;
                view.Qr = link.Qr;
                view.QrSeconds = link.QrSeconds;
                view.Ask = link.Asking;
                view.LinkFor = link.LinkFor;
                view.Expired = remoteCode && view.Ask == null && view.LinkFor == null && view.QrSeconds == 0;
                view.Phones = link.Devices();
                foreach (RemoteDevice phone in view.Phones) if (link.IsOnline(phone.Id)) view.Online.Add(phone.Id);
            }
            else if (remoteState != null)
            {
                foreach (RemoteDevice phone in remoteState.Devices) view.Phones.Add(new RemoteDevice { Id = phone.Id, Name = phone.Name, Added = phone.Added, From = phone.From, Parent = phone.Parent });
                view.Phones.Sort(delegate(RemoteDevice a, RemoteDevice b) { return b.Added.CompareTo(a.Added); });
            }
            return view;
        }

        internal void SetRemote(bool on)
        {
            bool loaded = RemoteAction(on);
            if (!on)
            {
                StopRemote();
                Saved.RemoteOn = false;
                Save();
                return;
            }
            if (quitting || MacQuit.Quitting || remoteLink != null) return;
            if (Program.Smoke != null && RemoteMake == null) { Save(); return; }
            string relay = RemoteLink.RelayBase(RemoteHost);
            if (relay == null) { remoteProblem = "That relay host isn't valid."; Save(); return; }
            if (!loaded) { Save(); return; }
            if (remoteState == null || remoteRelay != relay)
            {
                bool changed = remoteState != null;
                SaveRemote(RemoteState.Fresh(), relay, changed ? "The new relay and phone store weren't saved." : "The new phone store wasn't saved.");
                if (changed) remoteNote = "The relay changed. Pair your phones again.";
            }
            StartRemote(relay);
            Save();
        }

        private void StartRemote(string relay)
        {
            int generation;
            lock (remoteGate) generation = ++remoteGeneration;
            RemoteLink link = null;
            Action<RemoteState> saved = delegate(RemoteState state)
            {
                lock (remoteGate)
                {
                    if (!RemoteLinkCurrent(link, generation) || !RemotePhones(state, link)) return;
                    bool removed = remoteState != null && remoteState.Devices.Exists(delegate(RemoteDevice phone) { return state.Find(phone.Id) == null; });
                    string failure = removed ? "The phone removal wasn't saved. It will be paired again next time Capri opens." : remotePendingProblem ?? "The paired phones weren't saved.";
                    remoteState = state.Copy(); remoteRelay = relay; remoteDirty = true; remotePendingProblem = failure;
                }
                Dispatcher.UIThread.Post(delegate
                {
                    lock (remoteGate)
                    {
                        if (!RemoteLinkCurrent(link, generation) || !RemotePhones(state, link)) return;
                        RetryRemoteSave();
                    }
                    NotifySettings();
                });
            };
            link = RemoteMake == null ? new RemoteLink(remoteState.Copy(), relay, Environment.MachineName, "capri/" + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version, saved) : RemoteMake(remoteState.Copy(), relay, saved);
            RemoteSink sink = RemoteOutput == null ? new RemoteLinkSink(link) : RemoteOutput(link);
            lock (remoteGate) { remoteLink = link; remoteSink = sink; }
            remoteChanged = delegate(string what, string about) { RemoteChanged(link, generation, what, about); };
            remoteHeard = delegate(string device, string id, string text)
            {
                int session;
                lock (remoteGate) { if (!RemoteLinkCurrent(link, generation)) return; session = RemoteSession(device); }
                Dispatcher.UIThread.Post(delegate { RemoteHear(link, generation, session, device, id, text); });
            };
            remotePictured = delegate(string device, string id, string text, RemotePicture picture, Func<bool> current, Action done) { RemotePictureHeard(link, generation, sink, device, id, text, picture, current, done); };
            remoteSeeded = delegate(string device, string id, List<RemoteSeedTurn> turns)
            {
                int session;
                lock (remoteGate) { if (!RemoteLinkCurrent(link, generation)) return; session = RemoteSession(device); }
                Dispatcher.UIThread.Post(delegate { RemoteSeed(link, generation, session, device, id, turns); });
            };
            remoteJobHeard = delegate(string device, RemoteJson.Map message)
            {
                int session;
                lock (remoteGate) { if (!RemoteLinkCurrent(link, generation)) return; session = RemoteSession(device); }
                Dispatcher.UIThread.Post(delegate
                {
                    if (WebsiteRemote.Command(message.Text("type"))) WebsiteRemoteCommand(link, generation, session, device, message);
                    else RemoteJobCommand(link, generation, session, device, message);
                });
            };
            link.Happened += remoteChanged;
            link.Said += remoteHeard;
            link.PictureSaid += remotePictured;
            link.ChatSeeded += remoteSeeded;
            RemoteBrainsOn(link, generation);
            link.LiveHeard += remoteJobHeard;
            link.Offer("pictures");
            link.Offer("jobs");
            link.Offer(RemoteMessages.ChatSeedFeature);
            if (WebsiteMonitor != null)
            {
                link.Offer(WebsiteChecks.Feature);
                link.Offer(RemotePush.Feature);
            }
            Saved.RemoteOn = true;
            if (Program.Smoke == null && RemoteMake == null) link.Start();
        }

        private RemoteLink DetachRemote()
        {
            RemoteLink link;
            bool cancel;
            lock (remoteGate)
            {
                cancel = remoteActive != null;
                link = remoteLink;
                remoteLink = null;
                remoteSink = null;
                remoteGeneration++;
                RemoteBrainsOff(link);
                foreach (RemoteTurn turn in remoteNewest.Values) { turn.Closed = true; if (turn.Held != null) Security.Drop(turn.Held); turn.Enter(); }
                remoteNewest.Clear(); remoteTickets.Clear(); remoteQueue.Clear(); remoteHolds.Clear(); remoteSessions.Clear();
                remoteActive = null;
            }
            if (link != null) { link.Happened -= remoteChanged; link.Said -= remoteHeard; link.PictureSaid -= remotePictured; link.ChatSeeded -= remoteSeeded; link.LiveHeard -= remoteJobHeard; }
            remoteChanged = null; remoteHeard = null; remotePictured = null; remoteSeeded = null; remoteJobHeard = null; remoteCode = false;
            if (cancel && !SelfJobs.Active) Brain.Cancel();
            return link;
        }

        private void StopRemote()
        {
            RetryRemoteSave();
            RemoteLink link = DetachRemote();
            if (link != null) link.Stop();
        }

        internal void NewRemoteCode()
        {
            RemoteAction();
            if (remoteLink == null) return;
            remoteCode = remoteLink.NewCode() != null;
            if (!remoteCode) remoteNote = "Wait for Remote to connect first.";
            else remoteNote = "";
            NotifySettings();
        }

        internal void CloseRemoteCode() { RemoteAction(); if (remoteLink != null) remoteLink.CloseCode(); remoteCode = false; NotifySettings(); }
        internal void AllowRemote() { RemoteAction(); if (remoteLink != null && remoteLink.Allow()) remoteCode = false; NotifySettings(); }
        internal void DenyRemote() { RemoteAction(); if (remoteLink != null && remoteLink.Deny()) remoteCode = false; NotifySettings(); }

        internal void RevokeRemote(string id)
        {
            RemoteAction();
            if (remoteLink != null)
            {
                remoteLink.Revoke(id);
                return;
            }
            if (!LoadRemote() || remoteState == null || remoteState.Find(id) == null) return;
            RemoteState state = remoteState.Copy();
            List<string> ids = RemoteLink.RevokeIds(state.Devices, id);
            state.Devices.RemoveAll(delegate(RemoteDevice phone) { return ids.Contains(phone.Id); });
            SaveRemote(state, remoteRelay, "The phone removal wasn't saved. It will be paired again next time Capri opens.");
            NotifySettings();
        }

        internal void RemoveRemotePhones()
        {
            if (Program.Smoke != null && RemoteMake == null) return;
            RemoteAction();
            bool on = Saved.RemoteOn;
            RemoteLink link = DetachRemote();
            RemoteState state = link == null ? RemoteState.Fresh() : link.RemoveAll();
            string relay = RemoteLink.RelayBase(RemoteHost);
            if (relay == null) remoteProblem = "That relay host isn't valid.";
            else
            {
                bool kept = SaveRemote(state, relay, "Removing all phones wasn't saved. They will be paired again next time Capri opens.");
                if (kept) remoteNote = "All phones were removed. Pair your phones again.";
                if (on && !quitting && !MacQuit.Quitting) StartRemote(relay);
            }
            Save();
        }

        internal bool SetRemoteHost(string host)
        {
            lock (remoteGate)
            {
                string relay = RemoteLink.RelayBase(host);
                if (relay == null) return false;
                bool loaded = RemoteAction();
                if (relay == RemoteLink.RelayBase(RemoteHost)) { NotifySettings(); return true; }
                if (Program.Smoke != null && RemoteMake == null) return false;
                if (!loaded) { Save(); return false; }
                bool on = Saved.RemoteOn;
                if (remoteDirty) { NotifySettings(); return false; }
                StopRemote();
                bool kept = SaveRemote(RemoteState.Fresh(), relay, "The new relay and phone store weren't saved.");
                Saved.RemoteHost = relay;
                remoteNote = "The relay changed. Pair your phones again.";
                if (on && !quitting && !MacQuit.Quitting) StartRemote(relay);
                Save();
                return kept;
            }
        }

        private bool RemoteLinkCurrent(RemoteLink link, int generation)
        {
            lock (remoteGate) return !quitting && !MacQuit.Quitting && link != null && remoteLink == link && remoteGeneration == generation;
        }

        private int RemoteSession(string device) { int session; return remoteSessions.TryGetValue(device, out session) ? session : 0; }

        private bool RemoteSessionCurrent(RemoteTurn turn)
        {
            return RemoteLinkCurrent(turn.Link, turn.Generation) && RemoteSession(turn.Device) == turn.Session && turn.Link.HasSession(turn.Device) && (turn.SessionCheck == null || turn.SessionCheck());
        }

        internal bool RemoteCurrent(RemoteTurn turn, bool replied = false)
        {
            lock (remoteGate)
            {
                RemoteTurn newest;
                return (!turn.Closed || replied && turn.Replied) && RemoteSessionCurrent(turn) && remoteNewest.TryGetValue(turn.Device, out newest) && newest == turn;
            }
        }

        internal string RemoteGate(RemoteTurn turn, string tool, ToolArguments args)
        {
            lock (remoteGate)
            {
                if (!turn.Current) return RemoteTurn.Ended;
                if (turn.Held == null && Security.HoldingId != null) Security.Drop();
                string held = Security.Gate(tool, args);
                if (held != null) turn.Held = Security.HoldingId;
                return held;
            }
        }

        internal void RemoteTool(RemoteTurn turn, string id, string tool, string summary, string state, string move = null)
        {
            lock (remoteGate)
            {
                if (!turn.Current) return;
                try { turn.Sink.Tool(turn.Device, id, RemoteTurn.Out(tool, 64), RemoteTurn.Out(summary, 200), state, turn.Id, move); }
                catch (Exception) { }
            }
        }

        internal string RemoteMod(RemoteTurn phone, ToolArguments args)
        {
            string fallback = "No running mod has a tool called " + args.Name + ".";
            foreach (ModHost host in LiveHosts())
            {
                ModTool tool;
                lock (host.tools) if (!host.tools.TryGetValue(args.Name ?? "", out tool)) continue;
                fallback = host.Name + "'s " + tool.Name + " tool took too long to answer.";
                break;
            }
            return WithinTime(delegate
            {
                if (!phone.Current) return RemoteTurn.Ended;
                string result = null;
                RemoteTurn.Run(phone, delegate { result = Hands.Do("mod", args); }, delegate { });
                return result;
            }, 15000, fallback);
        }

        private void RemoteChanged(RemoteLink link, int generation, string what, string about)
        {
            lock (remoteGate)
            {
                if (!RemoteLinkCurrent(link, generation)) return;
                bool all = what == "new-room" || what == "room-reset" || what == "left" && about == null || what == "status" && about != "online";
                if (all || what == "left" || what == "session" || what == "removed" || what == "kicked" || what == "version")
                {
                    List<string> ids = all ? new List<string>(remoteNewest.Keys) : new List<string> { about };
                    foreach (string id in ids)
                    {
                        if (id == null) continue;
                        remoteSessions[id] = RemoteSession(id) + 1;
                        RemoteTurn turn;
                        if (remoteNewest.TryGetValue(id, out turn)) { turn.Closed = true; if (turn.Held != null) Security.Drop(turn.Held); turn.Enter(); }
                        remoteHolds.Remove(id);
                    }
                    if (all) foreach (string id in new List<string>(remoteSessions.Keys)) if (!ids.Contains(id)) remoteSessions[id]++;
                }
                if (what == "session") RemoteJobReplay(about);
            }
            Dispatcher.UIThread.Post(delegate
            {
                if (!RemoteLinkCurrent(link, generation)) return;
                if (what == "ask" || what == "allowed" || what == "paired" || what == "pair-failed" || what == "link") remoteCode = false;
                if (what == "new-room" || what == "room-reset") remoteNote = "The Remote room changed. Pair your phones again.";
                if (what == "pair-failed") remoteNote = "That phone wasn't paired. Try a new code.";
                RemotePump();
                NotifySettings();
            });
        }

        private void RemotePictureHeard(RemoteLink link, int generation, RemoteSink sink, string device, string id, string text, RemotePicture picture, Func<bool> current, Action done)
        {
            Action finish = done ?? delegate { };
            Func<bool> live = delegate { return RemoteLinkCurrent(link, generation) && (current == null || current()); };
            int session;
            lock (remoteGate) session = RemoteSession(device);
            if (!live()) { finish(); return; }
            try
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string seen = null;
                    BrainException problem = null;
                    bool failed = false;
                    if (!live()) { finish(); return; }
                    try { if (Saved.NoAi) throw new BrainException(Brain.OffLine); seen = RemotePictures.Answer(Brain, text, picture); }
                    catch (BrainException error) { problem = error; }
                    catch (Exception) { failed = true; }
                    try
                    {
                        Dispatcher.UIThread.Post(delegate
                        {
                            bool passed = false;
                            try
                            {
                                if (!live()) return;
                                if (problem != null) sink.Reply(device, RemoteMessages.NewId(), id, RemoteTurn.Out(problem.Message, 16000), true);
                                else if (failed) sink.Error(device, "busy", id);
                                else { RemoteHear(link, generation, session, device, id, text, seen, live, finish); passed = true; }
                            }
                            finally { if (!passed) finish(); }
                        });
                    }
                    catch (Exception) { finish(); }
                });
            }
            catch (Exception) { finish(); }
        }

        private void RemoteSeed(RemoteLink link, int generation, int session, string device, string id, List<RemoteSeedTurn> turns)
        {
            lock (remoteGate)
            {
                if (!RemoteLinkCurrent(link, generation) || RemoteSession(device) != session || !link.HasSession(device)) return;
            }
            List<ChatMessage> seeded = new List<ChatMessage>();
            if (turns != null)
                foreach (RemoteSeedTurn turn in turns)
                    if (turn != null)
                    {
                        string text = RemoteTurn.Input(turn.Text);
                        if (!string.IsNullOrWhiteSpace(text)) seeded.Add(new ChatMessage(turn.Role, text));
                    }
            Brain.Seed(seeded);
        }

        private void RemoteHear(RemoteLink link, int generation, int session, string device, string id, string text, string seen = null, Func<bool> current = null, Action done = null)
        {
            RetryRemoteSave();
            lock (remoteGate)
            {
                if (!RemoteLinkCurrent(link, generation) || RemoteSession(device) != session || !link.HasSession(device) || current != null && !current()) { if (done != null) done(); return; }
                RemoteTurn old;
                if (remoteNewest.TryGetValue(device, out old)) RemoteClose(old, "", false);
                string shown, typed;
                string said = RemotePictures.Turn(RemoteTurn.Input(RemoteMessages.Clip(text, 8000)), seen, string.IsNullOrWhiteSpace(text), out shown, out typed);
                RemoteTurn turn = new RemoteTurn { Pet = this, Link = link, Sink = remoteSink, Generation = generation, Session = session, Device = device, Id = id, Text = said.Trim(), Shown = seen == null ? null : shown.Trim(), Typed = typed, SessionCheck = current, Entered = done };
                RemoteHold hold;
                if (remoteHolds.TryGetValue(device, out hold) && RemoteSessionCurrent(hold.Turn) && (Security.Agrees(typed ?? turn.Text) || Security.Declines(typed ?? turn.Text))) turn.Hold = hold;
                remoteHolds.Remove(device);
                remoteNewest[device] = turn;
                remoteQueue.Add(turn);
            }
            RemotePump();
        }

        private void RemotePump()
        {
            RemoteTurn turn = null;
            bool cancel = false;
            lock (remoteGate)
            {
                if (remoteActive != null && !remoteActive.Closed) return;
                if (remoteActive != null) { remoteTickets.Remove(remoteActive.Ticket); cancel = true; }
                remoteActive = null;
                while (remoteQueue.Count > 0 && !remoteQueue[0].Current) { RemoteTurn stale = remoteQueue[0]; remoteQueue.RemoveAt(0); stale.Enter(); }
                if (remoteQueue.Count > 0) { remoteActive = turn = remoteQueue[0]; remoteQueue.RemoveAt(0); }
            }
            if (cancel && !SelfJobs.Active) Brain.Cancel();
            if (turn == null) return;
            try { Hear(turn.Text, false, turn); }
            catch (Exception) { RemoteEnd(turn, true); }
            finally { turn.Enter(); }
        }

        private void RemoteClose(RemoteTurn turn, string text, bool busy)
        {
            lock (remoteGate)
            {
                if (turn.Closed) return;
                bool current = turn.Current;
                turn.Closed = true;
                turn.Enter();
                if (turn.Held != null) Security.Drop(turn.Held);
                if (!current) return;
                try
                {
                    if (busy) turn.Sink.Error(turn.Device, "busy", turn.Id);
                    else turn.Sink.Reply(turn.Device, RemoteMessages.NewId(), turn.Id, RemoteTurn.Out(text, 16000), true);
                }
                catch (Exception) { }
            }
        }

        private void RemoteFinish(RemoteTurn turn)
        {
            turn.Enter();
            lock (remoteGate)
            {
                turn.Waiting = false;
                if (turn.Finished) return;
                turn.Finished = true;
                remoteTickets.Remove(turn.Ticket);
                if (remoteActive == turn) remoteActive = null;
            }
            Dispatcher.UIThread.Post(RemotePump);
        }

        private void RemoteEnd(RemoteTurn turn, bool busy = false)
        {
            if (turn == null) return;
            try { RemoteClose(turn, "", busy); }
            finally { RemoteFinish(turn); }
        }

        private void RemoteLocal()
        {
            lock (remoteGate)
            {
                foreach (RemoteTurn turn in remoteNewest.Values) RemoteClose(turn, "", true);
                remoteQueue.Clear(); remoteHolds.Clear(); remoteTickets.Clear();
                remoteActive = null;
            }
        }

        private bool RemoteReply(int ticket, string heard, string said, bool following, RemoteTurn phone)
        {
            if (phone == null || following) return true;
            lock (remoteGate)
            {
                RemoteTurn turn;
                if (ticket != asking || !remoteTickets.TryGetValue(ticket, out turn) || turn != phone || heard != turn.Text || !turn.Current) { RemoteEnd(phone); return false; }
                if (turn.Hold != null) remoteHolds[turn.Device] = turn.Hold;
                turn.Replied = true;
                RemoteClose(turn, said, false);
                RemoteFinish(turn);
                return true;
            }
        }

        private bool RemoteEarly(RemoteTurn phone, string text)
        {
            string input = phone.Typed ?? text;
            if (phone.Hold != null && Security.Declines(input)) return false;
            ToolArguments args = SelfTools.JobRequest(input);
            string tool = args == null ? null : "job_control";
            if (tool == null && !Hands.Heard(input, out tool, out args)) return false;
            if (Hands.Unable(tool, args) != null || !RemoteTurn.AtPc(tool, args)) return false;
            Reply(phone.Ticket, text, phone.Refuse(tool, args), null, false, phone);
            return true;
        }

        private string ResumeRemote(RemoteTurn turn, string text)
        {
            RemoteHold hold = turn.Hold;
            turn.Hold = null;
            if (hold == null || !turn.Current) return null;
            if (hold.Id != null || hold.Job != null)
            {
                RemoteJob run;
                lock (remoteGate)
                {
                    run = remoteJob;
                    if (run == null || (hold.Job != null ? run.Job != hold.Job : run.Hold != hold.Id) || run.State != "asking" || run.AskId != hold.AskId || !RemoteJobCurrent(run)) return null;
                    run.Answering++;
                    run.Phone = turn;
                    RemoteJobSet(run, "running");
                }
                try
                {
                    string result = RemoteJobAnswer(run, hold.AskId, Security.Agrees(text), delegate { return turn.Current; });
                    lock (remoteGate) return run.State == "asking" ? run.Ask : result;
                }
                finally { lock (remoteGate) run.Answering--; }
            }
            lock (remoteGate) if (!RemoteSessionCurrent(hold.Turn)) return null;
            if (Security.Declines(text)) return Security.Left;
            if (!Security.Agrees(text)) return null;
            foreach (KeyValuePair<string, ToolArguments> call in hold.Calls)
            {
                if (!turn.Current) { if (turn.Held != null) Security.Drop(turn.Held); return null; }
                if (RemoteGate(turn, call.Key, call.Value) == RemoteTurn.Ended) return null;
            }
            object expected = Security.HoldingId;
            if (expected != null)
            {
                try { return turn.Current ? Security.Resume(text, Brain.Act, expected) : null; }
                finally { Security.Drop(expected); if (turn.Held == expected) turn.Held = null; }
            }
            List<string> done = new List<string>();
            foreach (KeyValuePair<string, ToolArguments> call in hold.Calls) if (turn.Current) done.Add(Brain.Act(call.Key, call.Value));
            return string.Join(" ", done.ToArray());
        }

        private void KeepRemoteHold(RemoteTurn turn)
        {
            lock (remoteGate)
            {
                object id = turn.Held;
                if (id == null) return;
                List<KeyValuePair<string, ToolArguments>> calls = Security.HeldCalls(id);
                RemoteJob run = remoteJob;
                if (run != null && run.Hold == id && run.Ended == 0 && calls.Count > 0 && turn.Current)
                {
                    turn.Hold = new RemoteHold { Turn = turn, Calls = calls, Id = id, AskId = run.AskId };
                    turn.Question = run.Ask;
                    turn.Held = null;
                    return;
                }
                string question = Security.Question;
                if (!Security.Drop(id) || calls.Count == 0 || !turn.Current) return;
                turn.Hold = new RemoteHold { Turn = turn, Calls = calls };
                turn.Question = question;
                turn.Held = null;
            }
        }

        private static bool MainframeAsked(string text)
        {
            return System.Text.RegularExpressions.Regex.IsMatch(text, @"^(?:please )?(?:(?:can|could|would) you )?(?:open|show|bring up|let me see|can i see)(?: me)?(?: the| your| her| capri'?s?)? (?:capri )?main ?frame(?: window)?(?: please)?[.!?]*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }

        // What they typed into her box is the only send Windows plays Message sent for. Every other way in, like a
        // dropped file, a mod's line or her own follow-up, goes through the overload below and plays none.
        internal void Hear(string text) { Hear(text, false, null, null, true); }

        internal void Hear(string text, bool fromVoice) { Hear(text, fromVoice, null); }

        // A file they dropped, or the first job her card hands over, is handed to her, not typed.
        internal void HearNotTyped(string text) { Hear(text, false, null, null, false); }

        internal void HandMods(string[] paths)
        {
            Hear(Mods.Dropped, false, null, delegate(string line)
            {
                int turn = asking;
                Security.Drop();
                List<string> results = new List<string>();
                foreach (string path in paths) results.Add(Brain.Act("import_mod", new ToolArguments { Path = path }));
                string said = Hands.Shown(Security.Reply(results) ?? string.Join(" ", results));
                if (turn == asking) Brain.Remember(line, said);
                return said;
            });
        }

        private void Hear(string text, bool fromVoice, RemoteTurn phone, Func<string, string> handed = null, bool fromTyped = false)
        {
            RemoteTurn previous = RemoteTurn.Working;
            try { RemoteTurn.Working = null; HearLine(text, fromVoice, phone, handed, fromTyped); }
            catch { RemoteEnd(phone, true); throw; }
            finally
            {
                RemoteTurn.Working = previous;
                if (phone != null && !phone.Waiting) RemoteEnd(phone);
            }
        }

        private string RemoteDirect(RemoteTurn phone, string tool, ToolArguments args)
        {
            RemoteTurn previous = RemoteTurn.Working;
            try { RemoteTurn.Working = phone; return Limbs.RemoteDo(phone, tool, args); }
            finally { RemoteTurn.Working = previous; }
        }

        private void HearLine(string text, bool fromVoice, RemoteTurn phone, Func<string, string> handed = null, bool fromTyped = false)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return;
            if (fromTyped && modSendDepth == 0) Chimes.Play(Chime.Sent);
            string typed = phone == null ? null : phone.Typed;
            string input = typed ?? text;
            if (phone == null && modSendDepth > 0 && RemoteJobReply(input, true)) return;
            if (phone == null) RemoteLocal();
            else
            {
                if (!phone.Current) return;
                phone.Ticket = ++asking;
                lock (remoteGate) remoteTickets[phone.Ticket] = phone;
                if (RemoteEarly(phone, text)) return;
            }
            StopListening();
            if (handed != null)
            {
                Typed();
                int handing = ++asking;
                if (!SelfJobs.Active) { ComputerJobs.Stop(); Brain.Cancel(); }
                ownedVoice?.Cancel();
                StopNativeListening(!fromVoice);
                voice.Stop();
                Talk.Thinking(text);
                Ask(handing, text, 0, 0, null, handed);
                return;
            }
            if (modSendDepth == 0 && !(phone != null && phone.Hold != null && Security.Declines(input)) && System.Text.RegularExpressions.Regex.IsMatch(input, @"^(?:stop|cancel)(?: please)?[.!]?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) { StopNativeWork(); StopCrash(); ClonesOff(); return; }
            bool fromMod = false;
            if (!meeting.Asking || phone != null)
            {
                // A code mod can change or take what they said first, like on Windows.
                string sent = ModsSending(input);
                if (sent == null) return;
                fromMod = modSendDepth > 0 || sent != input;
                text = RemotePictures.Sent(text, typed, sent);
                if (typed != null) phone.Typed = typed = sent;
                input = sent;
                if (fromMod) Security.ModSaid(input); else Security.TheySaid();
                if (phone != null && fromMod) phone.Hold = null;
            }
            ModList.LogHearing(input, true);
            Typed();
            if (meeting.Asking && phone == null) { Met(input); return; }
            lastHeard = input;
            if (Brain.Matching) Match(input);
            if (ModList.Heard(input)) return;
            if (phone != null)
            {
                phone.Text = text;
                if (RemoteEarly(phone, text)) return;
                if (phone.Hold != null && Security.Declines(input)) { Ask(phone.Ticket, text, 0, 0, phone); return; }
            }
            if (phone == null && SelfJobRequest(input)) return;
            if (phone == null && RemoteJobReply(input, fromMod)) return;
            bool sorry = phone == null && SorryHeard(input);
            int ticket = phone == null ? ++asking : phone.Ticket;
            bool working = SelfJobs.Active;
            if (!working) ComputerJobs.Stop();
            ownedVoice?.Cancel();
            StopNativeListening(!fromVoice);
            if (!working) Brain.Cancel();
            voice.Stop();
            if (sorry) { Reply(ticket, text, Lines.Pick(Sulks.SorryLines)); return; }
            if (phone == null && Brainless && Security.Holding != null && !Security.FromMod(text) && !Security.Agrees(text) && !Security.Declines(text)) Security.Drop();
            string tool;
            if (MainframeAsked(input))
            {
                string done = typed == null ? MainframeTool(null) : RemoteDirect(phone, "mainframe", new ToolArguments());
                if (typed != null) Brain.Remember(text, done, typed);
                Reply(ticket, text, done, null, false, phone);
                return;
            }
            ToolArguments args;
            ToolArguments job = phone == null ? null : SelfTools.JobRequest(input);
            if (job != null)
            {
                job.Asked = input;
                Ask(ticket, text, 0, 0, phone, delegate { return Brain.Act("job_control", job); });
                return;
            }
            bool noted;
            try { noted = Hands.Heard(input, out tool, out args) && tool == "remember"; }
            catch (Exception) { noted = false; tool = null; args = null; }
            if (phone != null && (noted || tool == "remind" || tool == "stopwatch" || tool == "routine" || tool == "weather"))
            {
                Talk.Thinking(text);
                Ask(ticket, text, 0, 0, phone, delegate(string line)
                {
                    string done = Brain.Act(tool, args);
                    Brain.Remember(line, done, typed);
                    return Security.Said(done);
                });
                return;
            }
            if (TimingTool(ticket, text, tool, args)) return;
            // Something that can't work here, like clones on Linux or chaos mode outside Windows: she says so herself and why,
            // brain or no brain, instead of her brain joking about it. Asked for that and something she can do too, like "open
            // Spotify. Chaos mode", the rest goes ahead and she says why after it (a Codex review, 2 Nov).
            string doable;
            if (noted || (tool != null && Hands.Unable(tool, args) != null && Hands.KitFor().Rest(input, out doable) == null))
            {
                string done = RemoteDirect(phone, tool, args);
                Brain.Remember(text, done, typed);
                Reply(ticket, text, done, null, false, phone);
                return;
            }
            // Asked in other words for something only Windows has, like "clip that", she says so too (F69).
            string lacking = Hands.KitFor().Lacking(input);
            if (lacking != null)
            {
                Brain.Remember(text, lacking, typed);
                Reply(ticket, text, lacking, null, false, phone);
                return;
            }
            // Her nap, her own moves and her animations work before she has a brain, like on Windows.
            if ((Hands.OnMac && (tool == "clone" || tool == "hologram")) || tool == "mainframe" || (OperatingSystem.IsMacOS() && tool == "draw" && string.IsNullOrEmpty(args.Description)) || (Brainless && (tool == "nap" || tool == "move_yourself" || tool == "animate"))) { Reply(ticket, text, RemoteDirect(phone, tool, args), null, false, phone); return; }
            bool fileRequest = tool == "find_file" || tool == "read_file" && !Saved.NoAi || tool == "website_nickname" || tool == "open_website" && Hands.Websites != null && Hands.Websites.Nickname(args.Site) != null;
            bool websiteHeld = phone == null ? Security.Holding == "open_website" : phone.Hold != null && phone.Hold.Calls.Count == 1 && phone.Hold.Calls[0].Key == "open_website";
            bool modHeld = phone == null && Security.Holding == "import_mod";
            if (Brainless && (fileRequest || (websiteHeld || modHeld) && (Security.Agrees(input) || Security.Declines(input))))
            {
                Talk.Thinking(text);
                Ask(ticket, text, 0, 0, phone, delegate(string line)
                {
                    string done = phone == null ? Security.Resume(input, Brain.Act) : null;
                    if (done == null) done = fileRequest ? Brain.Act(tool, args) : Offline;
                    string shown = Hands.Shown(Security.Said(done));
                    Brain.Remember(line, shown, typed);
                    return shown;
                });
                return;
            }
            if (Brainless && News.Matching(input) != null) { Reply(ticket, text, News.Facts, null, false, phone); return; }
            // As on Windows, with No AI on only what needs no brain gets past here: her moves, file search, website nicknames and the news.
            if (Saved.NoAi) { NoAiLine(ticket, text, phone); return; }
            if (Think == null && Brain.Model == null && Brain.Attachments.Waiting) { Talk.Thinking(text); Ask(ticket, text, 0, 0, phone); return; }
            if (Think == null && Brain.Model == null) { Reply(ticket, text, Offline, null, false, phone); FindBrain(); return; }
            Talk.Thinking(text);
            long voiceTicket = fromVoice ? voiceRecovery.Begin() : 0;
            Ask(ticket, text, 0, voiceTicket, phone);
        }

        // No AI turns away whatever thinks for her, the smoke test's stand-in brain too.
        private bool Brainless { get { return Saved.NoAi || Think == null && Brain.Model == null; } }

        private double noAiSaid = -1;
        internal const double NoAiGap = 600;

        // Something that needs a brain, with No AI on: her line the first time, then at most once in ten minutes, never a nag.
        // A phone still gets its answer, so its turn ends.
        private void NoAiLine(int ticket, string text, RemoteTurn phone)
        {
            double now = Now;
            if (phone == null && noAiSaid >= 0 && now - noAiSaid < NoAiGap) { Talk.Dismiss(false); return; }
            noAiSaid = now;
            Reply(ticket, text, Brain.OffLine, null, false, phone);
        }

        // Her brain answers on the thread pool. A stuck NVIDIA model hands the message to the next one, twice at most, like on Windows.
        private void Ask(int ticket, string text, int switches, long voiceTicket = 0, RemoteTurn phone = null, Func<string, string> work = null)
        {
            Func<string, string> think = work ?? Think;
            bool follows = FollowUps;
            int input = inputTurn;
            Cloud remote = Brain.Remote;
            if (phone != null) phone.Waiting = true;
            try { ThreadPool.QueueUserWorkItem(delegate
            {
                bool posted = false;
                try
                {
                    string said = null;
                    string after = null;
                    // As on Windows, a provider's own error text goes in the BRAIN note, and she says where to find it.
                    string problem = null;
                    bool stuck = false, failed = false, netOffline = false, noticed = false;
                    RemoteTurn.Run(phone, delegate
                    {
                        try
                        {
                            string resumed = phone == null ? null : ResumeRemote(phone, phone.Typed ?? text);
                            if (phone != null && !phone.Current) said = "";
                            else if (resumed != null) { said = resumed; if (phone.Typed != null) Brain.Remember(text, said, phone.Typed); }
                            else if (voiceTicket != 0 && think == null)
                            {
                                using (voiceRecovery.EnterPrimary(voiceTicket, Brain)) said = Brain.Ask(text, follows, out after, typed: phone == null ? null : phone.Typed);
                                said = voiceRecovery.Recover(Brain, voiceTicket, text, said);
                            }
                            else said = think == null ? Brain.Ask(text, follows, out after, typed: phone == null ? null : phone.Typed) : think(text);
                        }
                        catch (BrainException error) { said = error.Message == Brain.Offline ? Offline : error.Told ? error.Message : "My brain couldn't answer. The error is under Mainframe > BRAIN."; problem = error.Told || error.Message == Brain.Offline ? said : error.Message; stuck = Brain.Stalled(error); failed = true; }
                        catch (Exception error)
                        {
                            netOffline = NetGate.Problem(error) == NetGate.OfflineLine;
                            noticed = NetGate.Noticed(error);
                            said = Brain.Explain(error, remote) ?? "That reply was cancelled. Try again."; problem = said; stuck = Brain.Stalled(error); failed = true;
                        }
                    }, delegate
                    {
                        if (phone != null) KeepRemoteHold(phone);
                        if (voiceTicket != 0) voiceRecovery.End(voiceTicket);
                    });
                    if (netOffline)
                    {
                        Dispatcher.UIThread.Post(delegate
                        {
                            if (phone != null) phone.Waiting = false;
                            try
                            {
                                if (ticket != asking) return;
                                if (phone != null && phone.Current) Reply(ticket, text, NetGate.OfflineLine, null, false, phone);
                                else if (!noticed) Talk.Dismiss(false);
                            }
                            finally { RemoteEnd(phone); }
                        });
                        posted = true;
                        return;
                    }
                    if (phone != null && phone.Question != null) said = phone.Question;
                    if (string.IsNullOrWhiteSpace(said)) { said = Brain.Wordless; problem = said; failed = true; }
                    Dispatcher.UIThread.Post(delegate
                    {
                        if (phone != null) phone.Waiting = false;
                        try
                        {
                            if (phone != null && (!phone.Current || ticket != asking)) return;
                            if (ticket != asking) return;
                            if (stuck && switches < 2 && Hop(remote)) { Ask(ticket, text, switches + 1, 0, phone, work); return; }
                            if (problem != null) { frameProblem = problem; NotifySettings(); }
                            if (input != inputTurn) after = null;
                            if (HoldNews(ticket)) return;
                            if (ticket == newsTicket && failed) { Talk.Answer("(updated)", News.Line); selfTools.Replied(ticket); KeepNews(); return; }
                            Reply(ticket, ticket == newsTicket ? "(updated)" : text, said, ticket == newsTicket ? null : after, false, phone);
                        }
                        finally { if (phone != null && !phone.Waiting) RemoteEnd(phone); }
                    });
                    posted = true;
                }
                catch (Exception error) { if (phone == null) throw; Brain.Log("remote reply", -1, error.Message); }
                finally { if (!posted) RemoteEnd(phone); }
            }); }
            catch { RemoteEnd(phone); throw; }
        }

        // NVIDIA models that got stuck since she started, so she never hands back to one.
        private readonly List<string> stalled = new List<string>();

        // Stay on my model: a stuck NVIDIA model says what went wrong instead of handing over.
        internal void SetStay(bool on)
        {
            Saved.StayOnModel = on;
            Save();
        }

        internal bool Hop(Cloud remote)
        {
            if (Saved.StayOnModel || remote == null || remote.Kind != "nvidia" || Brain.Remote != remote || Brain.Attachments.Has) return false;
            string old = remote.Model;
            stalled.Add(old);
            string next = Brain.Next(old, cloudModels, stalled);
            if (next == null) return false;
            ComputerJobs.Stop();
            ownedVoice?.Cancel();
            StopNativeListening();
            Brain.Cancel();
            remote.Model = next;
            Brain.Model = next;
            Brain.Log("NVIDIA", -1, old + " wasn't answering, so she switched to " + next + ".");
            return true;
        }

        internal ISpeaker Speaker
        {
            get
            {
                return Speakers.Pick(Saved.VoiceProvider, elevenLabs, fishVoice, openAiVoice, localVoice, ownedVoice, systemVoice, noVoice);
            }
        }

        internal bool Speaks { get { return Speaker.Ready && !Saved.Silent; } }

        // Why a voice check stays quiet, for the provider they picked.
        private string Unspoken
        {
            get
            {
                string picked = Speakers.Known(Saved.VoiceProvider);
                if (picked == Speakers.Owned) return ownedVoice.Ready ? "My retained local voice is muted." : "Configure the retained local voice runtime and profile.";
                if (picked == Speakers.Off) return "My voice is off. Pick a voice under Mainframe > VOICE.";
                if (picked == Speakers.SystemVoice) return systemVoice.Ready ? "My voice is off. Turn my system voice back on in my right-click menu under VOICE." : SystemSpeaker.Missing(systemVoice.OnMac);
                if (picked == Speakers.Local) return localVoice.Ready ? "My voice is off. Pick CUSTOM LOCAL under Mainframe > VOICE." : "Set up CUSTOM LOCAL under Mainframe > VOICE.";
                if (picked == Speakers.Fish) return fishVoice.Ready ? "My voice is off. Turn my Fish Audio voice back on in my right-click menu under VOICE." : "Add your Fish Audio key in my right-click menu under VOICE.";
                if (picked == Speakers.OpenAi) return openAiVoice.Ready ? "My voice is off. Turn my OpenAI voice back on in my right-click menu under VOICE." : "Add your OpenAI key in my right-click menu under VOICE.";
                return voice.Ready ? "My voice is off. Pick CLOUD VOICE under Mainframe > VOICE." : "Add your ElevenLabs key under Mainframe > VOICE.";
            }
        }

        private void Reply(int ticket, string heard, string said, string after = null, bool following = false, RemoteTurn phone = null, string label = null)
        {
            try
            {
                int input = inputTurn, answer = answerTurn;
                followUp.Drop();
                // Her answers to them are a reply to mods; her own lines, like a check-in or a mod's, are a remark.
                string words = phone == null ? heard : phone.Typed ?? heard;
                string source = string.IsNullOrEmpty(words) || words.StartsWith("(", StringComparison.Ordinal) || words == "startup" || words == "pets you" ? "remark" : "reply";
                if (phone != null && phone.Typed == "") source = "reply";
                said = Brain.Masked(ModsReplying(said, source));
                lastReply = said;
                ModsReplied(said, source);
                if (!RemoteReply(ticket, heard, said, following, phone)) return;
                if (phone == null && source == "reply") PointsChat(said);
                if (phone != null && phone.Shown != null) heard = phone.Shown;
                string spoken = Speaks ? Brain.Masked(ModsSpeaking(Speakers.Words(Saved.VoiceProvider, said, Brain.Cued(said)))) : said;
                if (Speaks && Speakers.FishCues(Saved.VoiceProvider)) spoken = Voice.Spoken(spoken, true);
                if (!Speaks || Voice.Spoken(spoken, Speakers.FishCues(Saved.VoiceProvider)).Length == 0) { if (ShowReply(ticket, heard, said, 0, after, following, input, answer, null, label)) TypeAlong(said, ticket); return; }
                ISpeaker speaker = Speaker;
                int speechTicket = speechGeneration;
                if (!following) Talk.Thinking(label ?? heard);
                answer = answerTurn;
                bool[] shown = { false };
                DispatcherTimer.RunOnce(delegate
                {
                    if (ticket != asking || shown[0]) return;
                    shown[0] = true;
                    PresentReply(ticket, heard, said, 0, after, following, input, answer, () => TypeAlong(said, ticket), null, label);
                }, TimeSpan.FromMilliseconds(speaker is OwnedSpeaker ? 95000 : VoiceWait));
                ThreadPool.QueueUserWorkItem(delegate
                {
                    byte[] wav = null;
                    string problem = null;
                    // Every provider hands back a finished WAV, so her pitch, speed, robot and glitch go on here, like on Windows.
                    try { wav = StyledSpeech(speaker, spoken); }
                    catch (VoiceException error) { problem = Mac(error.Message); }
                    catch (Exception error) { problem = Voice.Short("Voice glitched: " + error.Message); }
                    Dispatcher.UIThread.Post(delegate
                    {
                        voiceProblem = problem;
                        if (ticket != asking || shown[0]) return;
                        shown[0] = true;
                        if (!SpeechCurrent(speaker, speechTicket)) wav = null;
                        double seconds = wav == null ? 0 : Voice.Seconds(wav);
                        PresentReply(ticket, heard, said, seconds, after, following, input, answer, delegate
                        {
                            if (seconds >= 0.2 && SpeechCurrent(speaker, speechTicket)) { voice.Play(wav); ModsSpoke(spoken); }
                            else TypeAlong(said, ticket);
                        }, null, label);
                    });
                });
            }
            finally { if (!following) RemoteEnd(phone); }
        }

        private static string Mac(string problem) { return problem == Voice.Rejected ? "ElevenLabs rejected the key. Paste a new one under Mainframe > VOICE." : problem; }

        private string KeyFile { get { return Path.Combine(Program.Smoke ?? folder, "voice-key"); } }

        private string BrainKeyFile { get { return Path.Combine(Program.Smoke ?? folder, "brain-key"); } }

        private string ServerKeyFile { get { return Path.Combine(Program.Smoke ?? folder, "brain-server-key"); } }

        private string ServerPairFile { get { return Path.Combine(Program.Smoke ?? folder, "brain-server"); } }

        internal string EndpointKeyFile(string id) { return EndpointKeyFile(id, EndpointFor(Saved, id)?.Credential); }

        private string EndpointKeyFile(string id, string credential)
        {
            if (!ValidEndpointId(id) || (credential != null && !Guid.TryParseExact(credential, "N", out _))) return null;
            string token = credential == null ? id : id + "-" + credential;
            return Path.Combine(Program.Smoke ?? folder, "brain-custom-" + token + "-key");
        }

        // The address and key live in one file, replaced atomically, so a crash can never pair one provider's
        // address with another provider's key.
        private static bool ReadServerPair(string path, out string address, out string key)
        {
            address = null;
            key = null;
            try
            {
                if (!File.Exists(path)) return false;
                string[] lines = File.ReadAllLines(path);
                if (lines.Length == 0) return false;
                address = (lines[0] ?? "").Trim();
                key = lines.Length > 1 ? (lines[1] ?? "").Trim() : null;
                if (key != null && key.Length == 0) key = null;
                return address.Length > 0;
            }
            catch (Exception) { return false; }
        }

        private static bool WriteServerPair(string path, string address, string key)
        {
            string temp = path + ".new";
            try
            {
                if (address == null)
                {
                    File.Delete(path);
                    try { File.Delete(temp); } catch (Exception) { }
                    return true;
                }
                FileStreamOptions options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
                if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                using (FileStream stream = new FileStream(temp, options))
                {
                    if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(stream.SafeFileHandle, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                    using (StreamWriter writer = new StreamWriter(stream)) writer.Write(address + "\n" + (key ?? "") + "\n");
                }
                File.Move(temp, path, true);
                return true;
            }
            catch (Exception error)
            {
                try { File.Delete(temp); } catch (Exception) { }
                Brain.Log(path, -1, "Couldn't save the provider address and key: " + error.Message);
                return false;
            }
        }

        private string ReadVoiceKey() { return ReadSecret(KeyFile); }

        private void WriteVoiceKey(string key) { WriteSecret(KeyFile, key, "voice key"); }

        private static string ReadSecret(string path) { return SecretFile.Read(path); }

        private static bool WriteSecret(string path, string key, string what) { return SecretFile.Write(path, key, what); }

        // NVIDIA's page takes the focus, which would close her key box, so she says where to paste the key instead.
        internal void GetFreeKey()
        {
            ComeBack();
            if (Program.Smoke == null) Browse(FreeKeyPage);
            Talk.Answer(BrainKeyHeard, FreeKeySteps);
        }

        internal void AskBrainKey()
        {
            ComeBack();
            Talk.AskKey(BrainKeyHeard, "Paste your NVIDIA, OpenAI, Claude, DeepSeek or OpenCode Go API key and press Enter. It stays on this computer. A free NVIDIA key works.", SaveBrainKey);
        }

        // A key she checks by reading its models, then thinks with on its best chat model until they pick another under Brain.
        internal void SaveBrainKey(string key)
        {
            SaveBrainKey(key, Cloud.MediumKind(Cloud.KindOf((key ?? "").Trim())) ? 1 : 2);
        }

        internal void SaveBrainKey(string key, int tier)
        {
            SaveBrainKey(key, tier, null);
        }

        private void SaveBrainKey(string key, int tier, PhoneKey phone, int passId = -1, DateTimeOffset passEnds = default(DateTimeOffset))
        {
            if (passId >= 0 && !PointsOn) return;
            if (passId < 0) { CancelPointsRedeem(); EndPointsPass(true, false); }
            if (phone == null) RemoteBrainTakenOver();
            key = (key ?? "").Trim();
            if (passId >= 0 && !Cloud.IsCode(key)) { PointsPassProblem(passId); return; }
            if (key.Length == 0) return;
            if (passId < 0 && Saved.NoAi) SetNoAi(false);
            string kind = Cloud.KindOf(key);
            if (kind == null) { string refused = BetterModels.OpenCodeLegacyKey(key) ? Brain.OldGoKey : NotAKey; frameProblem = refused; if (phone != null) DropPhoneKey(refused); NotifySettings(); if (phone == null) Talk.Answer(BrainKeyHeard, refused); return; }
            frameProblem = null;
            int pickedTier = tier == 1 && Cloud.MediumKind(kind) ? 1 : 2;
            int request = ++brainRequests;
            PointsShop passShop = passId < 0 ? null : Points;
            int redeem = pointsRedeem;
            if (phone != null) phone.Request = request;
            brainPending++;
            int ticket = -1;
            if (phone == null) { pcPending++; ticket = ++asking; Talk.Thinking(BrainKeyHeard); }
            Func<string, bool, List<string>> check = BrainKeyCheck;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> found = null;
                string problem = null;
                string company = new Cloud(key, null).Company;
                Func<string, string> clean = Brain.CleanSecret;
                if (phone != null) Brain.CleanSecret = delegate(string text) { return BrainKeyText(text, key); };
                try
                {
                    if (passId >= 0 && !PointsOn) throw new BrainException(MaxPass.OffMessage);
                    found = check == null ? Brain.CloudModels(key, pickedTier == 1) : check(key, pickedTier == 1);
                    if (phone != null && found != null) found = found.FindAll(delegate(string model) { return model != null && BrainKeyText(model, key) == model; });
                }
                catch (BrainException error) { problem = phone == null ? error.Message : Brain.Redacted(BrainKeyText(error.Message, key)); }
                catch (Exception error) { Brain.Log(company + " models", -1, phone == null ? error.Message : BrainKeyText(error.Message, key)); problem = "Couldn't reach " + company + ". Check your internet, then paste the key again."; }
                finally { Brain.CleanSecret = clean; }
                Dispatcher.UIThread.Post(delegate
                {
                    Action finish = delegate
                    {
                        Func<string, string> before = Brain.CleanSecret;
                        if (phone != null) Brain.CleanSecret = delegate(string text) { return BrainKeyText(text, key); };
                        try
                        {
                            if (request != brainRequests)
                            {
                                if (passShop != null && redeem == pointsRedeem && passShop.Redeeming) passShop.FailRedeem(passShop.FailedLine(passId));
                                NotifySettings(); return;
                            }
                            if (passId >= 0)
                            {
                                if (!PointsOn) return;
                                if (problem != null || !UsePointsPass(passId, passEnds, key, found)) PointsPassProblem(passId);
                                return;
                            }
                            string model = found == null ? null : KeyModel(Saved, kind, found, pickedTier);
                            if (problem == null && model == null) problem = "That key can't use any chat models.";
                            if (problem != null) { frameProblem = problem; if (phone != null) DropPhoneKey(Brain.Brief(problem) ?? problem); NotifySettings(); if (ticket == asking) Talk.Answer(BrainKeyHeard, problem); return; }
                            if (phone != null) { phoneKey = null; if (remoteBrainTimer != null) remoteBrainTimer.Stop(); }
                            UseCloud(key, model, found, pickedTier);
                            WriteSecret(BrainKeyFile, key, "brain key");
                            if (ticket == asking) Talk.Answer(BrainKeyHeard, "Key saved. I'm thinking with " + model + " now. Change it under Mainframe > BRAIN.");
                            if (phone != null)
                            {
                                BrainKeyNote(phone.Device, phone.Current, phone.Id, "saved", RemoteBrainKeys.Saved, phone.Key);
                                RemoteKeyNotice(phone);
                            }
                        }
                        finally { Brain.CleanSecret = before; }
                    };
                    lock (remoteGate)
                    {
                        brainPending--;
                        if (phone == null) { pcPending--; finish(); return; }
                        RemoteBrainTick();
                        if (phoneKey != phone) { NotifySettings(); return; }
                        if (remoteLink == null || !remoteLink.BrainDo(phone.Current, finish)) { DropPhoneKey(null); NotifySettings(); }
                    }
                });
            });
        }

        internal void UseCloud(string key, string model, List<string> models, int tier = -1)
        {
            CancelPointsRedeem();
            EndPointsPass(true, false);
            brainRequests++;
            cloudRequests++;
            frameProblem = null;
            Saved.NoAi = false;
            Brain.Off = false;
            KeepBrainTier();
            StopProviderWork();
            Brain.Remote = new Cloud(key, model);
            if (Brain.Remote.Luna && Brain.LastLuna != null && Brain.LastLuna.LunaRead)
            {
                Brain.Remote.LunaTier = Brain.LastLuna.LunaTier;
                Brain.Remote.LunaChatsLeft = Brain.LastLuna.LunaChatsLeft;
                Brain.Remote.LunaChatsMax = Brain.LastLuna.LunaChatsMax;
                Brain.Remote.LunaGlancesLeft = Brain.LastLuna.LunaGlancesLeft;
                Brain.Remote.LunaGlancesMax = Brain.LastLuna.LunaGlancesMax;
                Brain.Remote.LunaWatchMin = Brain.LastLuna.LunaWatchMin;
                Brain.Remote.LunaStreak = Brain.LastLuna.LunaStreak;
                Brain.Remote.LunaExpiresMs = Brain.LastLuna.LunaExpiresMs;
                Brain.Remote.LunaResets = Brain.LastLuna.LunaResets;
                Brain.Remote.LunaRead = true;
            }
            Brain.Model = model;
            Saved.BrainProvider = Brain.Remote.Kind;
            Saved.CloudModel = model;
            cloudModels = models;
            cloudListing = false;
            Saved.BrainTier = tier >= 0 ? tier : Cloud.MediumKind(Brain.Remote.Kind) ? 1 : 2;
            KeepBrainTier();
            WriteSecret(BrainKeyFile, key, "brain key");
            Save();
            NotifySettings();
        }

        internal void PickCloud(string model)
        {
            Cloud remote = Brain.Remote;
            if (remote == null || remote.Pass != null || string.IsNullOrEmpty(model)) return;
            StopProviderWork();
            remote.Model = model;
            Brain.Model = model;
            Saved.CloudModel = model;
            KeepBrainTier();
            Save();
        }

        // Back to Ollama: the key file goes, and she finds her Ollama model again.
        internal void ForgetBrainKey()
        {
            CancelPointsRedeem();
            if (pointsShop != null && pointsShop.HasPass) { EndPointsPass(true, false); return; }
            EndPointsPass(true, false);
            string kind = Brain.Remote?.Kind;
            if (kind != null)
            {
                WriteProviderKey(kind, null);
                ClearLegacyCloudKeyIfKind(TierKeyFile(1), kind);
                ClearLegacyCloudKeyIfKind(TierKeyFile(2), kind);
            }
            brainRequests++;
            cloudRequests++;
            cloudListing = false;
            StopProviderWork();
            Brain.Remote = null;
            Brain.Model = null;
            Saved.BrainProvider = null;
            cloudModels = null;
            Saved.CloudModel = null;
            Saved.BrainTier = 0;
            WriteSecret(BrainKeyFile, null, "brain key");
            Save();
            FindBrain();
        }

        internal void AskVoiceKey()
        {
            ComeBack();
            Talk.AskKey("Paste your ElevenLabs API key and press Enter. It stays on this computer.");
        }

        internal void SaveVoiceKey(string key)
        {
            key = (key ?? "").Trim();
            if (key.Length == 0) return;
            int ticket = ++asking;
            voice.Stop();
            Talk.Thinking(KeyHeard);
            ThreadPool.QueueUserWorkItem(delegate
            {
                VoiceListing found = null;
                string problem = null;
                int status = 0;
                try { found = Voice.Fetch(key); }
                catch (VoiceException error) { problem = error.Message; status = error.Status; }
                catch (Exception error) { problem = Voice.Short("Couldn't read your ElevenLabs voices: " + error.Message); }
                Dispatcher.UIThread.Post(delegate
                {
                    if (status == 401) { if (ticket == asking) Talk.Answer(KeyHeard, Voice.Unsaved(problem)); return; }
                    voice.Key = key;
                    WriteVoiceKey(key);
                    voiceProblem = problem == null ? null : Mac(problem);
                    if (found != null)
                    {
                        voices = found;
                        if (found.Voices.Count > 0 && (voice.VoiceId == null || !Lists(found, voice.VoiceId))) voice.VoiceId = found.Voices[0].Id;
                    }
                    Saved.VoiceId = voice.VoiceId;
                    Saved.Silent = false;
                    Save();
                    if (ticket != asking) return;
                    if (problem != null) Talk.Answer(KeyHeard, "Key saved, but " + voiceProblem);
                    else if (voice.VoiceId == null) Talk.Answer(KeyHeard, "Key saved, but your ElevenLabs account has no voices yet. Add one at elevenlabs.io.");
                    else Reply(ticket, KeyHeard, "Key saved. I'll talk as " + VoiceName() + ". Change it under Mainframe > VOICE.");
                });
            });
        }

        private static bool Lists(VoiceListing found, string id)
        {
            foreach (VoiceEntry entry in found.Voices) if (entry.Id == id) return true;
            return false;
        }

        private string VoiceName()
        {
            if (voice.VoiceId == null) return null;
            if (voices != null) foreach (VoiceEntry entry in voices.Voices) if (entry.Id == voice.VoiceId && !string.IsNullOrEmpty(entry.Name)) return entry.Name;
            return voice.VoiceId;
        }

        internal string VoiceStatus
        {
            get
            {
                string picked = Speakers.Known(Saved.VoiceProvider);
                string quiet = Speaks ? "speaking" : "quiet";
                if (picked == Speakers.Owned) return "retained local voice | " + quiet;
                if (picked == Speakers.Off) return "off | no voice | " + quiet;
                if (picked == Speakers.SystemVoice) return "system voice | " + (systemVoice.Ready ? "this computer's own voice" : "not installed") + " | " + quiet;
                if (picked == Speakers.Local) return "local " + LocalWhere + " | " + (string.IsNullOrEmpty(localVoice.Speaker) ? "server's voice" : localVoice.Speaker) + " | " + quiet;
                if (picked == Speakers.Fish) return "fish audio | " + (fishVoice.Key == null ? "no key" : "key " + Voice.Tail(fishVoice.Key)) + " | " + FishName() + " | " + quiet;
                if (picked == Speakers.OpenAi) return "openai | " + (openAiVoice.Key == null ? "no key" : "key " + Voice.Tail(openAiVoice.Key)) + " | " + openAiVoice.Speaker + " | " + quiet;
                return (voice.Key == null ? "no key" : "key " + Voice.Tail(voice.Key)) + " | " + (VoiceName() ?? "no voice") + " | " + quiet;
            }
        }

        private string LocalWhere
        {
            get
            {
                try { return LocalSpeaker.Where(LocalSpeaker.Endpoint(localVoice.Address)); }
                catch (VoiceException) { return "not set"; }
            }
        }

        internal void SetVoiceProvider(string picked)
        {
            picked = Speakers.Known(picked);
            if (picked == Saved.VoiceProvider) return;
            CancelSpeech();
            Saved.VoiceProvider = picked;
            voiceProblem = null;
            Save();
        }

        internal void AskLocalVoice(string part)
        {
            ComeBack();
            string heard = part == "url" ? "(local voice server)" : part == "model" ? "(local voice model)" : "(local voice)";
            string ask = part == "url" ? "Type your local voice server's address, like " + LocalSpeaker.Default + ", and press Enter. A dash goes back to " + LocalSpeaker.Default + "."
                : part == "model" ? "Type the model your server should use, like kokoro, and press Enter. A dash leaves it to the server."
                : "Type the voice your server should use, like af_heart, and press Enter. A dash leaves it to the server.";
            Talk.AskFor(heard, ask, delegate(string typed)
            {
                if (SetLocalVoice(part, typed)) Talk.Answer(heard, "Saved. Press Test voice in the Mainframe to hear it.");
            });
        }

        // A blank or a dash clears the model or voice, so the server picks its own.
        internal bool SetLocalVoice(string part, string typed)
        {
            string value = (typed ?? "").Trim();
            if (value == "-") value = "";
            if (part == "url")
            {
                if (value.Length > 0)
                {
                    try { LocalSpeaker.Endpoint(value); }
                    catch (VoiceException error) { Talk.Answer("(local voice server)", error.Message); return false; }
                }
                localVoice.Url = Saved.LocalVoiceUrl = value.Length == 0 ? null : value;
            }
            else if (part == "model") localVoice.Model = Saved.LocalVoiceModel = value.Length == 0 ? null : value;
            else if (part == "format") localVoice.Format = Saved.LocalVoiceFormat = LocalSpeaker.Known(value);
            else localVoice.Speaker = Saved.LocalVoiceName = value.Length == 0 ? null : value;
            voiceProblem = null;
            Save();
            return true;
        }

        internal const string FishVoiceWindow = "Free under Fish Audio's fair-use limits";
        internal const string FishVoiceFuture = "Fish Audio hasn't said how long it stays free";
        internal const string OpenAiVoiceSunset = "Speech model shuts down 6 January 2027";
        internal const string OpenAiVoiceMigration = "Needs a separate Realtime migration";
        internal const string OpenAiVoiceSwap = "Changing the model here cannot migrate it";
        internal const string CloudVoiceFailure = "If voice fails, I type; no automatic paid fallback";

        internal void AskFishKey()
        {
            ComeBack();
            Talk.AskKey("(fish audio key)", "Paste your Fish Audio key and press Enter. It stays on this computer. " + FishVoiceWindow + ". " + FishVoiceFuture + ". " + CloudVoiceFailure + ".", SaveFishKey);
        }

        internal void SaveFishKey(string key)
        {
            key = (key ?? "").Trim();
            if (key.Length == 0) return;
            if (!fishVoice.SaveKey(Program.Smoke ?? folder, key)) { Talk.Answer("(fish audio key)", "I couldn't save your Fish Audio key."); return; }
            Saved.Silent = false;
            voiceProblem = null;
            Save();
            Talk.Answer("(fish audio key)", "Key saved. I'll speak with " + FishName() + ".");
        }

        internal void AskFishVoice()
        {
            ComeBack();
            Talk.AskFor("(fish audio voice)", "Type your Fish Audio voice's ID or its fish.audio link and press Enter. A dash leaves it to Fish Audio.", delegate(string typed)
            {
                if (SetFishVoice(typed)) Talk.Answer("(fish audio voice)", "Saved. Press Test voice in my right-click menu to hear it.");
            });
        }

        internal bool SetFishVoice(string typed)
        {
            string value = (typed ?? "").Trim();
            if (value == "-" || string.Equals(value, FishSpeaker.OldDefault, StringComparison.OrdinalIgnoreCase)) value = "";
            fishVoice.Reference = Saved.FishVoiceId = value.Length == 0 ? null : value;
            voiceProblem = null;
            Save();
            return true;
        }

        internal void ForgetFishKey()
        {
            fishVoice.ForgetKey(Program.Smoke ?? folder);
            voiceProblem = null;
            RefreshVoice();
            NotifySettings();
        }

        private string FishName() { string voice = FishSpeaker.VoiceId(fishVoice.Reference); return voice.Length == 0 ? "Fish Audio's own voice" : voice; }

        internal void AskOpenAiKey()
        {
            ComeBack();
            Talk.AskKey("(openai key)", "Paste your OpenAI key and press Enter. It stays on this computer. " + OpenAiVoiceSunset + ". " + OpenAiVoiceMigration + ". " + OpenAiVoiceSwap + ". " + CloudVoiceFailure + ".", SaveOpenAiKey);
        }

        internal void SaveOpenAiKey(string key)
        {
            key = (key ?? "").Trim();
            if (key.Length == 0) return;
            if (!openAiVoice.SaveKey(Program.Smoke ?? folder, key)) { Talk.Answer("(openai key)", "I couldn't save your OpenAI key."); return; }
            Saved.Silent = false;
            voiceProblem = null;
            Save();
            Talk.Answer("(openai key)", "Key saved. I'll speak with OpenAI's " + openAiVoice.Speaker + " voice.");
        }

        internal void AskOpenAiVoice()
        {
            ComeBack();
            Talk.AskFor("(openai voice)", "Type an OpenAI voice like marin, cedar, coral or alloy and press Enter. A dash goes back to marin.", delegate(string typed)
            {
                if (SetOpenAiVoice(typed)) Talk.Answer("(openai voice)", "Saved. Press Test voice in my right-click menu to hear it.");
            });
        }

        internal bool SetOpenAiVoice(string typed)
        {
            string value = (typed ?? "").Trim();
            if (value == "-") value = "";
            openAiVoice.VoiceName = Saved.OpenAiVoiceId = value.Length == 0 ? null : value;
            voiceProblem = null;
            Save();
            return true;
        }

        internal void ForgetOpenAiKey()
        {
            openAiVoice.ForgetKey(Program.Smoke ?? folder);
            voiceProblem = null;
            RefreshVoice();
            NotifySettings();
        }

        internal bool VoiceWorking { get { return Speaks && voiceProblem == null; } }

        internal bool TypingSound { get { return Saved.Typing == 1 || (Saved.Typing == 0 && !VoiceWorking); } }

        internal void SetTyping(bool on)
        {
            SetTypingMode(on ? 1 : 2);
            Sfx.Type("click clack", Talk.LettersPerSecond, 1);
        }

        // Her typing sound's mode: 0 Auto, only while she can't talk, 1 on and 2 off.
        internal string EarsFolder { get { return Path.Combine(folder, "ears"); } }

        // Auto first, then every model folder she found in her ears folder, by name.
        internal string[] EarsChoices()
        {
            var names = new List<string> { "Auto" };
            foreach (Ears.Hearing model in Ears.Models(EarsFolder)) names.Add(model.Name);
            return names.ToArray();
        }

        internal void SetEars(string name)
        {
            Saved.Ears = name == "Auto" ? null : name;
            Save();
            Sync();
        }

        internal void OpenEars()
        {
            try { Directory.CreateDirectory(EarsFolder); }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { }
            Browse(EarsFolder);
        }

        internal void SetTypingMode(int mode)
        {
            Saved.Typing = Math.Max(0, Math.Min(2, mode));
            Sfx.Typing = TypingSound;
            Save();
            Sync();
        }
        internal void AutoTyping() { SetTypingMode(0); }

        private void TypeAlong(string said, int ticket)
        {
            Sfx.Typing = Saved.Typing != 2;
            Sfx.Type(said, Talk.Pace, ticket);
        }

        internal void SetSpeak(bool on)
        {
            Saved.Silent = !on;
            if (!on) CancelSpeech();
            Save();
        }

        internal void ChooseVoice(string id)
        {
            voice.VoiceId = id;
            Saved.VoiceId = id;
            Save();
        }

        internal void ForgetVoice()
        {
            voice.Stop();
            voice.Key = null;
            voices = null;
            voiceProblem = null;
            WriteVoiceKey(null);
        }

        private void ListVoices()
        {
            string key = voice.Key;
            if (key == null || listing) return;
            listing = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                VoiceListing found = null;
                string problem = null;
                try { found = Voice.Fetch(key); }
                catch (VoiceException error) { problem = Mac(error.Message); }
                catch (Exception error) { problem = Voice.Short("Couldn't read your ElevenLabs voices: " + error.Message); }
                Dispatcher.UIThread.Post(delegate
                {
                    listing = false;
                    if (voice.Key != key) return;
                    if (found != null) voices = found;
                    voiceProblem = problem;
                    RefreshVoice();
                });
            });
        }

        internal string VoiceMenu
        {
            get
            {
                RefreshVoice();
                List<string> shown = new List<string>();
                foreach (object item in voiceMenu.Items)
                {
                    MenuItem entry = item as MenuItem;
                    if (entry == null) shown.Add("-");
                    else shown.Add((entry.IsChecked ? "*" : "") + entry.Header + (entry.IsEnabled ? "" : " (off)"));
                }
                return string.Join(" | ", shown);
            }
        }

        private void RefreshVoice()
        {
            if (voiceMenu == null) return;
            voiceMenu.Items.Clear();
            string picked = Speakers.Known(Saved.VoiceProvider);
            MenuItem provider = new MenuItem { Header = "Provider: " + Speakers.ShortName(Saved.VoiceProvider, localVoice.Name, ownedVoice.Name, systemVoice.Label) };
            string[] pickable = Speakers.Pickable;
            for (int i = 0; i < pickable.Length; i++)
            {
                string one = pickable[i];
                MenuItem pick = new MenuItem { Header = Speakers.PickName(one, localVoice.Name, ownedVoice.Name, systemVoice.Label), ToggleType = MenuItemToggleType.Radio, GroupName = "voice provider", IsChecked = one == picked };
                pick.Click += Guarded(delegate { SetVoiceProvider(one); });
                provider.Items.Add(pick);
            }
            voiceMenu.Items.Add(provider);
            voiceMenu.Items.Add(new Separator());
            if (picked == Speakers.Off)
            {
                voiceMenu.Items.Add(new MenuItem { Header = "No voice provider. She types her replies.", IsEnabled = false });
                return;
            }
            if (voiceStyle != null) voiceStyle.IsEnabled = picked != Speakers.Owned;
            if (picked == Speakers.Owned)
            {
                MenuItem retained = new MenuItem { Header = "Use retained local voice", ToggleType = MenuItemToggleType.CheckBox, IsChecked = Speaks, IsEnabled = ownedVoice.Ready };
                retained.Click += Guarded(delegate { SetSpeak(Saved.Silent); });
                voiceMenu.Items.Add(retained);
                voiceMenu.Items.Add(new MenuItem { Header = "Tone and layers come from your retained profile.", IsEnabled = false });
                return;
            }
            if (picked == Speakers.Local)
            {
                RefreshLocalVoice();
                return;
            }
            if (picked == Speakers.SystemVoice)
            {
                RefreshSystemVoice();
                return;
            }
            if (picked == Speakers.Fish)
            {
                RefreshFishVoice();
                return;
            }
            if (picked == Speakers.OpenAi)
            {
                RefreshOpenAiVoice();
                return;
            }
            if (voice.Key == null)
            {
                MenuItem add = new MenuItem { Header = "Add ElevenLabs key..." };
                add.Click += Guarded(delegate { AskVoiceKey(); });
                voiceMenu.Items.Add(add);
                return;
            }
            MenuItem speak = new MenuItem { Header = "Use ElevenLabs", ToggleType = MenuItemToggleType.CheckBox, IsChecked = Speaks, IsEnabled = voice.VoiceId != null };
            speak.Click += Guarded(delegate { SetSpeak(Saved.Silent); });
            voiceMenu.Items.Add(speak);
            voiceMenu.Items.Add(new Separator());
            if (voices == null)
            {
                voiceMenu.Items.Add(new MenuItem { Header = "Loading voices...", IsEnabled = false });
                ListVoices();
            }
            else
            {
                int shown = 0;
                foreach (VoiceEntry entry in voices.Voices)
                {
                    if (shown++ >= 30) break;
                    string id = entry.Id;
                    MenuItem pick = new MenuItem { Header = string.IsNullOrEmpty(entry.Name) ? id : entry.Name, ToggleType = MenuItemToggleType.Radio, GroupName = "voice", IsChecked = id == voice.VoiceId };
                    pick.Click += Guarded(delegate { ChooseVoice(id); });
                    voiceMenu.Items.Add(pick);
                }
                if (voices.Voices.Count == 0) voiceMenu.Items.Add(new MenuItem { Header = "No voices on this key", IsEnabled = false });
            }
            voiceMenu.Items.Add(new Separator());
            MenuItem renew = new MenuItem { Header = "New key..." };
            renew.Click += Guarded(delegate { AskVoiceKey(); });
            MenuItem remove = new MenuItem { Header = "Remove key ending " + Voice.Tail(voice.Key) };
            remove.Click += Guarded(delegate { ForgetVoice(); });
            voiceMenu.Items.Add(renew);
            voiceMenu.Items.Add(remove);
            if (voiceProblem != null) voiceMenu.Items.Add(new MenuItem { Header = voiceProblem, IsEnabled = false });
        }

        private void RefreshLocalVoice()
        {
            MenuItem speak = new MenuItem { Header = "Speak replies", ToggleType = MenuItemToggleType.CheckBox, IsChecked = Speaks, IsEnabled = localVoice.Ready };
            speak.Click += Guarded(delegate { SetSpeak(Saved.Silent); });
            voiceMenu.Items.Add(speak);
            voiceMenu.Items.Add(new Separator());
            MenuItem server = new MenuItem { Header = "Server: " + (string.IsNullOrEmpty(localVoice.Url) ? LocalSpeaker.Default + " (Kokoro's usual)" : localVoice.Url) + "..." };
            server.Click += Guarded(delegate { AskLocalVoice("url"); });
            MenuItem model = new MenuItem { Header = "Model: " + (string.IsNullOrEmpty(localVoice.Model) ? "server's default" : localVoice.Model) + "..." };
            model.Click += Guarded(delegate { AskLocalVoice("model"); });
            MenuItem name = new MenuItem { Header = "Voice: " + (string.IsNullOrEmpty(localVoice.Speaker) ? "server's default" : localVoice.Speaker) + "..." };
            name.Click += Guarded(delegate { AskLocalVoice("voice"); });
            bool pcm = localVoice.Format == LocalSpeaker.Pcm;
            MenuItem format = new MenuItem { Header = "Format: " + (pcm ? "PCM" : "WAV") };
            MenuItem wav = new MenuItem { Header = "WAV", ToggleType = MenuItemToggleType.Radio, GroupName = "local voice format", IsChecked = !pcm };
            wav.Click += Guarded(delegate { SetLocalVoice("format", LocalSpeaker.Wav); });
            MenuItem raw = new MenuItem { Header = "PCM (16-bit, 24 kHz)", ToggleType = MenuItemToggleType.Radio, GroupName = "local voice format", IsChecked = pcm };
            raw.Click += Guarded(delegate { SetLocalVoice("format", LocalSpeaker.Pcm); });
            format.Items.Add(wav);
            format.Items.Add(raw);
            voiceMenu.Items.Add(server);
            voiceMenu.Items.Add(model);
            voiceMenu.Items.Add(name);
            voiceMenu.Items.Add(format);
            voiceMenu.Items.Add(new Separator());
            MenuItem test = new MenuItem { Header = "Test voice", IsEnabled = Speaks };
            test.Click += Guarded(delegate { HearStyle(); });
            voiceMenu.Items.Add(test);
            if (voiceProblem != null) voiceMenu.Items.Add(new MenuItem { Header = voiceProblem, IsEnabled = false });
        }

        private void RefreshSystemVoice()
        {
            MenuItem speak = new MenuItem { Header = "Speak replies", ToggleType = MenuItemToggleType.CheckBox, IsChecked = Speaks, IsEnabled = systemVoice.Ready };
            speak.Click += Guarded(delegate { SetSpeak(Saved.Silent); });
            voiceMenu.Items.Add(speak);
            voiceMenu.Items.Add(new Separator());
            if (!systemVoice.Ready) voiceMenu.Items.Add(new MenuItem { Header = SystemSpeaker.Missing(systemVoice.OnMac), IsEnabled = false });
            else voiceMenu.Items.Add(new MenuItem { Header = "Uses this computer's own voice. Nothing leaves it.", IsEnabled = false });
            voiceMenu.Items.Add(new MenuItem { Header = "If voice fails, I type; no automatic switch", IsEnabled = false });
            voiceMenu.Items.Add(new Separator());
            MenuItem test = new MenuItem { Header = "Test voice", IsEnabled = Speaks };
            test.Click += Guarded(delegate { HearStyle(); });
            voiceMenu.Items.Add(test);
            if (voiceProblem != null) voiceMenu.Items.Add(new MenuItem { Header = voiceProblem, IsEnabled = false });
        }

        private void RefreshFishVoice()
        {
            MenuItem speak = new MenuItem { Header = "Speak replies", ToggleType = MenuItemToggleType.CheckBox, IsChecked = Speaks, IsEnabled = fishVoice.Ready };
            speak.Click += Guarded(delegate { SetSpeak(Saved.Silent); });
            voiceMenu.Items.Add(speak);
            voiceMenu.Items.Add(new Separator());
            MenuItem key = new MenuItem { Header = fishVoice.Key == null ? "Add Fish Audio key..." : "Change Fish Audio key..." };
            key.Click += Guarded(delegate { AskFishKey(); });
            MenuItem voice = new MenuItem { Header = "Voice: " + (string.IsNullOrEmpty(fishVoice.Reference) ? "Fish Audio's default" : fishVoice.Reference) + "..." };
            voice.Click += Guarded(delegate { AskFishVoice(); });
            voiceMenu.Items.Add(key);
            voiceMenu.Items.Add(voice);
            voiceMenu.Items.Add(new MenuItem { Header = "Model: " + FishSpeaker.Free, IsEnabled = false });
            voiceMenu.Items.Add(new MenuItem { Header = FishVoiceWindow, IsEnabled = false });
            voiceMenu.Items.Add(new MenuItem { Header = FishVoiceFuture, IsEnabled = false });
            voiceMenu.Items.Add(new MenuItem { Header = CloudVoiceFailure, IsEnabled = false });
            if (fishVoice.Key != null)
            {
                MenuItem remove = new MenuItem { Header = "Remove key ending " + Voice.Tail(fishVoice.Key) };
                remove.Click += Guarded(delegate { ForgetFishKey(); });
                voiceMenu.Items.Add(remove);
            }
            voiceMenu.Items.Add(new Separator());
            MenuItem test = new MenuItem { Header = "Test voice", IsEnabled = Speaks };
            test.Click += Guarded(delegate { HearStyle(); });
            voiceMenu.Items.Add(test);
            if (voiceProblem != null) voiceMenu.Items.Add(new MenuItem { Header = voiceProblem, IsEnabled = false });
        }

        private void RefreshOpenAiVoice()
        {
            MenuItem speak = new MenuItem { Header = "Speak replies", ToggleType = MenuItemToggleType.CheckBox, IsChecked = Speaks, IsEnabled = openAiVoice.Ready };
            speak.Click += Guarded(delegate { SetSpeak(Saved.Silent); });
            voiceMenu.Items.Add(speak);
            voiceMenu.Items.Add(new Separator());
            MenuItem key = new MenuItem { Header = openAiVoice.Key == null ? "Add OpenAI key..." : "Change OpenAI key..." };
            key.Click += Guarded(delegate { AskOpenAiKey(); });
            MenuItem voice = new MenuItem { Header = "Voice: " + openAiVoice.Speaker + "..." };
            voice.Click += Guarded(delegate { AskOpenAiVoice(); });
            voiceMenu.Items.Add(key);
            voiceMenu.Items.Add(voice);
            voiceMenu.Items.Add(new MenuItem { Header = "Model: " + OpenAiSpeaker.Model, IsEnabled = false });
            voiceMenu.Items.Add(new MenuItem { Header = OpenAiVoiceSunset, IsEnabled = false });
            voiceMenu.Items.Add(new MenuItem { Header = OpenAiVoiceMigration, IsEnabled = false });
            voiceMenu.Items.Add(new MenuItem { Header = OpenAiVoiceSwap, IsEnabled = false });
            voiceMenu.Items.Add(new MenuItem { Header = CloudVoiceFailure, IsEnabled = false });
            if (openAiVoice.Key != null)
            {
                MenuItem remove = new MenuItem { Header = "Remove key ending " + Voice.Tail(openAiVoice.Key) };
                remove.Click += Guarded(delegate { ForgetOpenAiKey(); });
                voiceMenu.Items.Add(remove);
            }
            voiceMenu.Items.Add(new Separator());
            MenuItem test = new MenuItem { Header = "Test voice", IsEnabled = Speaks };
            test.Click += Guarded(delegate { HearStyle(); });
            voiceMenu.Items.Add(test);
            if (voiceProblem != null) voiceMenu.Items.Add(new MenuItem { Header = voiceProblem, IsEnabled = false });
        }

        // The settings 0.7.8 added, kept again in cross-new.json, which 0.7.6 and 0.7.7 never touch: an older copy rewrites
        // cross.json without them, so coming back from one finds them here instead of starting over on ElevenLabs.
        [DataContract]
        internal sealed class NewSettings
        {
            [DataMember(EmitDefaultValue = false)] internal string PlanKind;
            [DataMember(EmitDefaultValue = false)] internal string ClaudePlanModel;
            [DataMember(EmitDefaultValue = false)] internal string[] NetOff;
            [DataMember(EmitDefaultValue = false)] internal string[] NetSeen;
            [DataMember(EmitDefaultValue = false)] internal bool Offline;
            [DataMember(EmitDefaultValue = false)] internal bool PointsOff;
            [DataMember(EmitDefaultValue = false)] internal long MaxUntil;
            [DataMember(EmitDefaultValue = false)] internal string MaxKind;
            [DataMember(EmitDefaultValue = false)] internal string MaxCode;
            [DataMember(EmitDefaultValue = false)] internal PassBrain MaxBrain;
            [DataMember(EmitDefaultValue = false)] internal bool CrashReports;
            [DataMember] internal bool NoChimes;
            [DataMember] internal bool NoChimeSent;
            [DataMember] internal bool NoChimeHeard;
            [DataMember] internal bool NoChimeListening;
            [DataMember] internal int ChimeVolume;
            [DataMember] internal string ChimeSet;
            [DataMember] internal int HuskMode;
            [DataMember] internal bool NoHuskVerbosity;
            [DataMember] internal string VoiceProvider;
            [DataMember] internal string LocalVoiceUrl;
            [DataMember] internal string LocalVoiceModel;
            [DataMember] internal string LocalVoiceName;
            [DataMember] internal string LocalVoiceFormat;
            [DataMember] internal string FishVoiceId;
            [DataMember] internal string OpenAiVoiceId;
            [DataMember] internal string BrainServer;
            [DataMember] internal string ServerModel;
            [DataMember] internal int MainframeSize;
            [DataMember] internal int MainframeColours;
            [DataMember] internal bool AdvancedSettings;
            [DataMember] internal int MemorySize;
            [DataMember] internal int ReplyLength;
            [DataMember] internal int? BrainTier;
            [DataMember] internal string BrainProvider;
            [DataMember] internal ProviderModelPick[] ProviderModels;
            [DataMember] internal ProviderEndpoint[] ProviderEndpoints;
            [DataMember] internal bool NoAi;
            [DataMember] internal string FreeModel;
            [DataMember] internal string PaidModel;
            [DataMember] internal string SpeechModel;
            [DataMember] internal string CareSwitches;
            [DataMember] internal int[] CareTimes;
            [DataMember] internal long CareNight;
            [DataMember] internal bool NoHeadPats;
            [DataMember] internal bool LegacyStand;
            [DataMember] internal bool NoFollowUps;
            [DataMember] internal bool NoKeepAwake;
            [DataMember] internal bool ListenCapriHold;
            [DataMember] internal string ListenCapriHoldContext;
            [DataMember] internal string Vault;
            [DataMember] internal ThinkingPick[] ThinkingPicks;
            [DataMember] internal int MusicApp;
            [DataMember] internal bool Lite;
            [DataMember] internal bool LiteWatch;
            [DataMember(EmitDefaultValue = false)] internal bool LiteChecklist;
            [DataMember(EmitDefaultValue = false)] internal bool PngOnly;
            [DataMember(EmitDefaultValue = false)] internal LiteChoices LiteBefore;
            [DataMember] internal bool RemoteOn;
            [DataMember] internal string RemoteHost;
            [DataMember(EmitDefaultValue = false)] internal bool RapidVoice;
            [DataMember(EmitDefaultValue = false)] internal string HistoryRetention;
            [DataMember(EmitDefaultValue = false)] internal bool OmarchyBridge;
        }

        private static ProviderModelPick[] RecoveredProviderModels(Settings saved, ProviderModelPick[] remembered, string folder)
        {
            if (remembered == null || string.IsNullOrEmpty(folder)) return remembered;
            string free = string.IsNullOrEmpty(saved.FreeModel) ? null : Cloud.KindOf(ReadSecret(Path.Combine(folder, "brain-free-key")));
            string paid = string.IsNullOrEmpty(saved.PaidModel) ? null : Cloud.KindOf(ReadSecret(Path.Combine(folder, "brain-paid-key")));
            if (free == null && paid == null) return remembered;
            List<ProviderModelPick> kept = new List<ProviderModelPick>();
            Settings won = new Settings();
            bool wonAny = false;
            foreach (ProviderModelPick pick in remembered)
            {
                bool competes = pick != null && ((free != null && pick.Provider == free && pick.Tier == 1) || (paid != null && pick.Provider == paid && pick.Tier == 2));
                if (!competes) kept.Add(pick);
                else
                {
                    wonAny = true;
                    RememberProviderModel(won, pick.Provider, pick.Tier == 1 ? saved.FreeModel : saved.PaidModel, pick.Tier);
                }
            }
            if (!wonAny) return remembered;
            if (won.ProviderModels != null) kept.AddRange(won.ProviderModels);
            return kept.ToArray();
        }

        // Every copy from 0.7.8 on saves a provider, so a cross.json without one was last saved by an older copy.
        internal static Settings Kept(Settings saved, NewSettings newer, string folder = null)
        {
            if (saved != null && newer != null && saved.RemoteHost == null)
            {
                saved.RemoteOn = newer.RemoteOn;
                saved.RemoteHost = newer.RemoteHost;
            }
            if (saved != null && newer != null)
            {
                if (saved.MaxBrain == null && saved.MaxCode == null && saved.MaxUntil == 0 && newer.MaxBrain != null)
                {
                    saved.MaxUntil = newer.MaxUntil;
                    saved.MaxKind = newer.MaxKind;
                    saved.MaxCode = newer.MaxCode;
                    saved.MaxBrain = newer.MaxBrain;
                }
                if (saved.NetOff == null && saved.NetSeen == null && !saved.Offline && !saved.PointsOff && !saved.CrashReports)
                {
                    saved.NetOff = newer.NetOff;
                    saved.NetSeen = newer.NetSeen;
                    saved.Offline = newer.Offline;
                    saved.PointsOff = newer.PointsOff;
                    saved.CrashReports = newer.CrashReports;
                }
                if (!saved.LiteChecklist && newer.LiteChecklist)
                {
                    saved.LiteChecklist = true;
                    saved.PngOnly = newer.PngOnly;
                    saved.LiteBefore = newer.LiteBefore?.Copy();
                }
                if (saved.PlanKind == null && saved.NativePlan && string.IsNullOrEmpty(saved.PlanAccounts) && newer.PlanKind == ClaudePlanBrain.Kind)
                    saved.PlanKind = newer.PlanKind;
                if (saved.ClaudePlanModel == null) saved.ClaudePlanModel = newer.ClaudePlanModel;
                if (saved.BrainProvider == null) saved.BrainProvider = newer.BrainProvider;
                if (saved.ProviderModels == null) saved.ProviderModels = RecoveredProviderModels(saved, newer.ProviderModels, folder);
                if (saved.ProviderEndpoints == null) saved.ProviderEndpoints = newer.ProviderEndpoints;
                if (saved.HistoryRetention == null && newer.HistoryRetention != null)
                {
                    saved.HistoryRetention = newer.HistoryRetention;
                    saved.SidecarHistoryRetention = newer.HistoryRetention;
                }
                if (!saved.OmarchyBridge && newer.OmarchyBridge) saved.OmarchyBridge = true;
                if (!saved.RapidVoice && newer.RapidVoice) saved.RapidVoice = true;
            }
            if (saved != null && newer != null && !saved.NoChimes && !saved.NoChimeSent && !saved.NoChimeHeard && !saved.NoChimeListening && saved.ChimeVolume <= 0 && saved.ChimeSet == null)
            {
                saved.NoChimes = newer.NoChimes;
                saved.NoChimeSent = newer.NoChimeSent;
                saved.NoChimeHeard = newer.NoChimeHeard;
                saved.NoChimeListening = newer.NoChimeListening;
                saved.ChimeVolume = newer.ChimeVolume;
                saved.ChimeSet = newer.ChimeSet;
            }
            if (saved == null || newer == null || saved.VoiceProvider != null) return saved;
            saved.VoiceProvider = newer.VoiceProvider;
            saved.LocalVoiceUrl = newer.LocalVoiceUrl;
            saved.LocalVoiceModel = newer.LocalVoiceModel;
            saved.LocalVoiceName = newer.LocalVoiceName;
            saved.LocalVoiceFormat = newer.LocalVoiceFormat;
            saved.FishVoiceId = newer.FishVoiceId;
            saved.OpenAiVoiceId = newer.OpenAiVoiceId;
            saved.BrainServer = newer.BrainServer;
            saved.ServerModel = newer.ServerModel;
            saved.MainframeSize = FrameSize(newer.MainframeSize);
            saved.MainframeColours = MainframeTheme.ClampLook(newer.MainframeColours);
            saved.AdvancedSettings = newer.AdvancedSettings;
            saved.MemorySize = newer.MemorySize;
            saved.ReplyLength = newer.ReplyLength;
            saved.BrainTier = newer.BrainTier;
            saved.NoAi = newer.NoAi;
            saved.FreeModel = newer.FreeModel;
            saved.PaidModel = newer.PaidModel;
            saved.SpeechModel = newer.SpeechModel;
            saved.CareSwitches = newer.CareSwitches;
            saved.CareTimes = newer.CareTimes;
            saved.CareNight = newer.CareNight;
            saved.NoHeadPats = newer.NoHeadPats;
            saved.LegacyStand = newer.LegacyStand;
            saved.NoFollowUps = newer.NoFollowUps;
            saved.NoKeepAwake = newer.NoKeepAwake;
            saved.ListenCapriHold = newer.ListenCapriHold;
            saved.ListenCapriHoldContext = newer.ListenCapriHoldContext;
            saved.Vault = newer.Vault;
            saved.HuskMode = newer.HuskMode;
            saved.ThinkingPicks = newer.ThinkingPicks;
            saved.NoHuskVerbosity = newer.NoHuskVerbosity;
            saved.MusicApp = newer.MusicApp;
            saved.Lite = newer.Lite;
            saved.LiteWatch = newer.LiteWatch;
            saved.RapidVoice = newer.RapidVoice;
            return saved;
        }

        internal static NewSettings Newest(Settings saved)
        {
            return new NewSettings { PlanKind = saved.PlanKind, ClaudePlanModel = saved.ClaudePlanModel, NetOff = saved.NetOff, NetSeen = saved.NetSeen, Offline = saved.Offline, PointsOff = saved.PointsOff, CrashReports = saved.CrashReports, RapidVoice = saved.RapidVoice,
                MaxUntil = saved.MaxUntil, MaxKind = saved.MaxKind, MaxCode = saved.MaxCode, MaxBrain = saved.MaxBrain,
                NoChimes = saved.NoChimes, NoChimeSent = saved.NoChimeSent, NoChimeHeard = saved.NoChimeHeard, NoChimeListening = saved.NoChimeListening, ChimeVolume = saved.ChimeVolume, ChimeSet = saved.ChimeSet, VoiceProvider = saved.VoiceProvider, LocalVoiceUrl = saved.LocalVoiceUrl, LocalVoiceModel = saved.LocalVoiceModel, LocalVoiceName = saved.LocalVoiceName, LocalVoiceFormat = saved.LocalVoiceFormat, FishVoiceId = saved.FishVoiceId, OpenAiVoiceId = saved.OpenAiVoiceId, BrainServer = saved.BrainServer, ServerModel = saved.ServerModel,
                MainframeSize = saved.MainframeSize, MainframeColours = saved.MainframeColours, AdvancedSettings = saved.AdvancedSettings, MemorySize = saved.MemorySize, ReplyLength = saved.ReplyLength, BrainTier = saved.BrainTier, NoAi = saved.NoAi, BrainProvider = saved.BrainProvider, ProviderModels = saved.ProviderModels, ProviderEndpoints = saved.ProviderEndpoints, FreeModel = saved.FreeModel, PaidModel = saved.PaidModel, SpeechModel = saved.SpeechModel,
                CareSwitches = saved.CareSwitches, CareTimes = saved.CareTimes, CareNight = saved.CareNight, NoHeadPats = saved.NoHeadPats, LegacyStand = saved.LegacyStand, NoFollowUps = saved.NoFollowUps, NoKeepAwake = saved.NoKeepAwake, ListenCapriHold = saved.ListenCapriHold, ListenCapriHoldContext = saved.ListenCapriHoldContext, Vault = saved.Vault, NoHuskVerbosity = saved.NoHuskVerbosity, HuskMode = saved.HuskMode, ThinkingPicks = saved.ThinkingPicks, MusicApp = saved.MusicApp, Lite = saved.Lite, LiteWatch = saved.LiteWatch, LiteChecklist = saved.LiteChecklist, PngOnly = saved.PngOnly, LiteBefore = saved.LiteBefore?.Copy(), RemoteOn = saved.RemoteOn, RemoteHost = string.IsNullOrWhiteSpace(saved.RemoteHost) ? RemoteLink.DefaultHost : saved.RemoteHost, HistoryRetention = saved.HistoryRetention ?? saved.SidecarHistoryRetention, OmarchyBridge = saved.OmarchyBridge };
        }

        internal static string ProviderKind(Settings saved, string inferred)
        {
            return !string.IsNullOrEmpty(inferred) ? inferred : saved == null ? null : saved.BrainProvider;
        }

        internal static bool AdoptProvider(Settings saved, string inferred)
        {
            if (saved == null || string.IsNullOrEmpty(inferred) || saved.BrainProvider == inferred) return false;
            if (KnownProvider(saved.BrainProvider)) return false;
            saved.BrainProvider = inferred;
            return true;
        }

        internal static bool KnownProvider(string provider)
        {
            return provider == "nvidia" || provider == "google" || provider == "openrouter" || provider == "anthropic" || provider == "openai" || provider == "deepseek" || provider == "opencode" || provider == "claudecode" || provider == "codex" || CustomProvider(provider);
        }

        internal const string CustomProviderPrefix = "custom:";

        internal static bool ValidEndpointId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 32) return false;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                bool letter = c >= 'a' && c <= 'z', digit = c >= '0' && c <= '9';
                if (!letter && !digit && c != '-') return false;
                if (c == '-' && (i == 0 || i == id.Length - 1 || id[i - 1] == '-')) return false;
            }
            return true;
        }

        internal static string EndpointProviderId(string id)
        {
            return ValidEndpointId(id) ? CustomProviderPrefix + id : null;
        }

        internal static string EndpointIdOf(string provider)
        {
            if (string.IsNullOrEmpty(provider) || !provider.StartsWith(CustomProviderPrefix, StringComparison.Ordinal)) return null;
            string id = provider.Substring(CustomProviderPrefix.Length);
            return ValidEndpointId(id) ? id : null;
        }

        internal static bool CustomProvider(string provider) { return EndpointIdOf(provider) != null; }

        internal static string EndpointSlug(string name)
        {
            string typed = (name ?? "").Trim().ToLowerInvariant();
            System.Text.StringBuilder slug = new System.Text.StringBuilder();
            foreach (char c in typed)
            {
                if (c >= 'a' && c <= 'z' || c >= '0' && c <= '9') slug.Append(c);
                else if (slug.Length > 0 && slug[slug.Length - 1] != '-') slug.Append('-');
            }
            string clean = slug.ToString().Trim('-');
            if (clean.Length > 24) clean = clean.Substring(0, 24).TrimEnd('-');
            return clean.Length == 0 ? "endpoint" : clean;
        }

        internal static ProviderEndpoint EndpointFor(Settings saved, string id)
        {
            if (saved == null || saved.ProviderEndpoints == null || !ValidEndpointId(id)) return null;
            foreach (ProviderEndpoint endpoint in saved.ProviderEndpoints) if (endpoint != null && endpoint.Id == id) return endpoint;
            return null;
        }

        internal static string AddEndpoint(Settings saved, string name, string address)
        {
            if (saved == null) return null;
            string server = Brain.ServerAddress(address);
            if (server == null) return null;
            string baseId = EndpointSlug(name);
            string id = baseId;
            for (int n = 2; EndpointFor(saved, id) != null; n++)
            {
                string suffix = "-" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
                int room = 32 - suffix.Length;
                string stem = baseId.Length > room ? baseId.Substring(0, room).TrimEnd('-') : baseId;
                id = (stem.Length == 0 ? "endpoint" : stem) + suffix;
            }
            List<ProviderEndpoint> endpoints = new List<ProviderEndpoint>();
            if (saved.ProviderEndpoints != null) foreach (ProviderEndpoint endpoint in saved.ProviderEndpoints) if (endpoint != null) endpoints.Add(endpoint);
            string trimmed = (name ?? "").Trim();
            endpoints.Add(new ProviderEndpoint { Id = id, Name = trimmed.Length == 0 ? "Custom provider" : trimmed, Address = server });
            saved.ProviderEndpoints = endpoints.ToArray();
            return id;
        }

        internal bool SaveEndpointKey(string id, string key)
        {
            string path = EndpointKeyFile(id);
            if (path == null) return false;
            key = (key ?? "").Trim();
            return WriteSecret(path, key.Length == 0 ? null : key, "custom provider key");
        }

        internal string ReadEndpointKey(string id)
        {
            string path = EndpointKeyFile(id);
            return path == null ? null : ReadSecret(path);
        }

        internal static bool EndpointKeySafe(string address, string key)
        {
            return string.IsNullOrEmpty(key) || Brain.ServerKeySafe(address);
        }

        private ProviderEndpoint LegacyEndpointForServer()
        {
            Brain.GetServer(out string address, out string key);
            if (address == null || Saved.ProviderEndpoints == null) return null;
            if (ReadServerPair(ServerPairFile, out string pairAddress, out string pairKey) &&
                Brain.ServerAddress(pairAddress) == address && pairKey == key) return null;
            return Array.Find(Saved.ProviderEndpoints, endpoint => endpoint != null && Brain.ServerAddress(endpoint.Address) == address);
        }

        private bool SettingsWritable()
        {
            if (Program.Smoke != null) return true;
            if (settingsWriteBlocked) return false;
            try
            {
                Directory.CreateDirectory(folder);
                foreach (string name in new[] { "cross.json", "cross-new.json" })
                {
                    string path = Path.Combine(folder, name);
                    if (!File.Exists(path)) continue;
                    using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None)) { }
                }
                return true;
            }
            catch (Exception) { return false; }
        }

        private bool SnapshotSettings(out byte[] main, out byte[] newer)
        {
            main = null;
            newer = null;
            if (Program.Smoke != null) return true;
            if (settingsWriteBlocked) return false;
            try
            {
                string path = Path.Combine(folder, "cross.json");
                if (File.Exists(path)) main = File.ReadAllBytes(path);
                path = Path.Combine(folder, "cross-new.json");
                if (File.Exists(path)) newer = File.ReadAllBytes(path);
                return true;
            }
            catch (Exception) { return false; }
        }

        private void RestoreSettings(byte[] main, byte[] newer, byte[] writtenMain, byte[] writtenNew)
        {
            if (Program.Smoke != null) return;
            RestoreSettingsFile(Path.Combine(folder, "cross.json"), main, writtenMain);
            RestoreSettingsFile(Path.Combine(folder, "cross-new.json"), newer, writtenNew);
        }

        private static void RestoreSettingsFile(string path, byte[] bytes, byte[] written)
        {
            try
            {
                if (written == null || !File.Exists(path)) return;
                if (!SameBytes(File.ReadAllBytes(path), written)) return;
                if (bytes == null) File.Delete(path);
                else File.WriteAllBytes(path, bytes);
            }
            catch (Exception) { }
        }

        private static bool SameBytes(byte[] one, byte[] other)
        {
            if (one == null || other == null) return one == other;
            if (one.Length != other.Length) return false;
            for (int i = 0; i < one.Length; i++) if (one[i] != other[i]) return false;
            return true;
        }

        private bool WriteProviderSettings(Func<bool> commit = null)
        {
            if (!SnapshotSettings(out byte[] oldMain, out byte[] oldNew) || !SettingsWritable()) return false;
            if (WriteSettings(out byte[] writtenMain, out byte[] writtenNew) && (commit == null || commit())) return true;
            RestoreSettings(oldMain, oldNew, writtenMain, writtenNew);
            return false;
        }

        internal bool IsActiveEndpoint(ProviderEndpoint endpoint)
        {
            return endpoint != null && MainframeTier == 0 && Brain.Remote == null && Brain.Provider == null &&
                EndpointIdOf(Saved.BrainProvider) == endpoint.Id && Brain.Server != null &&
                Brain.ServerAddress(endpoint.Address) == Brain.Server;
        }

        internal void SaveNamedProvider(string id, string name, string address, string key, bool connect, Action<string> report)
        {
            ProviderEndpoint previous = EndpointFor(Saved, id);
            if (id != null && previous == null) { report("Pick a provider first."); return; }
            name = (name ?? "").Trim();
            string server = Brain.ServerAddress(address);
            if (name.Length == 0) { report("Give it a name."); return; }
            if (server == null) { report("That address doesn't work. Try https://... or http://localhost:8080."); return; }
            if (HasOtherEndpoint(id, name, server)) { report("You already have that provider."); return; }
            string oldKey = previous == null ? null : ReadEndpointKey(id);
            string secret = (key ?? "").Trim();
            bool sameOrigin = previous != null && SameProviderOrigin(Brain.ServerAddress(previous.Address), server);
            if (secret.Length == 0)
            {
                if (sameOrigin && oldKey == null && File.Exists(EndpointKeyFile(id)))
                {
                    report("Couldn't read the saved provider key.");
                    return;
                }
                secret = sameOrigin ? oldKey : null;
            }
            if (!EndpointKeySafe(server, secret)) { report("Use https:// for a provider elsewhere. A key over plain http isn't safe."); return; }
            // No AI keeps its provider set, so only Connect checks it then, and saving its name or address doesn't switch No AI off.
            bool active = connect || !Saved.NoAi && IsActiveEndpoint(previous);
            if (active)
            {
                bool wasActive = IsActiveEndpoint(previous);
                bool sameAddress = previous != null && Brain.ServerAddress(previous.Address) == server;
                CheckServer(server, secret, report, found =>
                {
                    if (!ReferenceEquals(previous, EndpointFor(Saved, id)) || HasOtherEndpoint(id, name, server))
                    {
                        report("Provider check cancelled.");
                        return;
                    }
                    string model = ProviderModel(Saved, EndpointProviderId(id), 0);
                    if (Array.IndexOf(found, model) < 0) model = found[0];
                    if (!CommitNamedProvider(previous, name, server, secret, oldKey, sameOrigin, model, found))
                        report("Couldn't save that provider.");
                    else report(null);
                }, (found, error) =>
                {
                    if (!ReferenceEquals(previous, EndpointFor(Saved, id)) || HasOtherEndpoint(id, name, server))
                    {
                        report("Provider check cancelled.");
                        return;
                    }
                    string problem = CatalogProblem(server, secret, found, error);
                    if (!connect && wasActive && sameAddress && found != null)
                    {
                        if (!CommitNamedProvider(previous, name, server, secret, oldKey, sameOrigin, null, null))
                        {
                            report("Couldn't save that provider.");
                            return;
                        }
                        Brain.SetServer(server, secret);
                        ShowServer(Array.Empty<string>());
                    }
                    report(problem);
                });
                return;
            }
            ++asking;
            report(CommitNamedProvider(previous, name, server, secret, oldKey, sameOrigin, null, null) ? null : "Couldn't save that provider.");
        }

        private static bool SameProviderOrigin(string oldAddress, string address)
        {
            return Uri.TryCreate(oldAddress, UriKind.Absolute, out Uri previous) && Uri.TryCreate(address, UriKind.Absolute, out Uri next)
                && previous.Scheme == next.Scheme && previous.IdnHost == next.IdnHost && previous.Port == next.Port;
        }

        private bool HasOtherEndpoint(string id, string name, string server)
        {
            if (Saved.ProviderEndpoints == null) return false;
            foreach (ProviderEndpoint endpoint in Saved.ProviderEndpoints)
                if (endpoint != null && endpoint.Id != id && (string.Equals(endpoint.Name, name, StringComparison.OrdinalIgnoreCase)
                    || Brain.ServerAddress(endpoint.Address) == server)) return true;
            return false;
        }

        private bool CommitNamedProvider(ProviderEndpoint previous, string name, string address, string secret, string oldKey,
            bool sameOrigin, string model, string[] found)
        {
            ProviderEndpoint[] oldEndpoints = Saved.ProviderEndpoints;
            ProviderModelPick[] oldModels = Saved.ProviderModels;
            string oldProvider = Saved.BrainProvider, oldAddress = Saved.BrainServer;
            string oldFree = Saved.FreeModel, oldPaid = Saved.PaidModel;
            int? oldTier = Saved.BrainTier;
            bool oldNative = Saved.NativePlan;
            string id = previous?.Id ?? AddEndpoint(Saved, name, address);
            bool replaceSecret = previous == null || secret != oldKey || !sameOrigin;
            string credential = replaceSecret ? Guid.NewGuid().ToString("N") : previous?.Credential;
            string newPath = EndpointKeyFile(id, credential), oldPath = previous == null ? null : EndpointKeyFile(id, previous.Credential);
            if (replaceSecret && secret != null && !WriteSecret(newPath, secret, "custom provider key"))
            {
                Saved.ProviderEndpoints = oldEndpoints;
                return false;
            }
            var endpoint = new ProviderEndpoint { Id = id, Name = name, Address = address, Credential = credential };
            Saved.ProviderEndpoints = Array.ConvertAll(Saved.ProviderEndpoints, item => item?.Id == id ? endpoint : item);
            string provider = EndpointProviderId(id);
            if (!sameOrigin && oldModels != null) Saved.ProviderModels = Array.FindAll(oldModels, pick => pick != null && pick.Provider != provider);
            if (found != null)
            {
                KeepBrainTier();
                Saved.BrainProvider = provider;
                Saved.BrainServer = address;
                Saved.BrainTier = 0;
                Saved.NativePlan = false;
                RememberProviderModel(Saved, provider, model, 0);
            }
            Action restorePass = found == null || pointsShop == null ? null : pointsShop.ClearPassForSave();
            if (!WriteProviderSettings(oldPath != null && replaceSecret ? () => WriteSecret(oldPath, null, "custom provider key") : null))
            {
                if (restorePass != null) restorePass();
                if (replaceSecret && secret != null) WriteSecret(newPath, null, "custom provider key");
                Saved.ProviderEndpoints = oldEndpoints;
                Saved.ProviderModels = oldModels;
                Saved.BrainProvider = oldProvider;
                Saved.BrainServer = oldAddress;
                Saved.BrainTier = oldTier;
                Saved.FreeModel = oldFree;
                Saved.PaidModel = oldPaid;
                Saved.NativePlan = oldNative;
                return false;
            }
            if (found != null)
            {
                LeavePointsPass(restorePass != null);
                if (LeaveNoAi()) Save();
                StopProviderWork();
                ++localRequests;
                Brain.Remote = null;
                Brain.SetServer(address, secret);
                Brain.Model = model;
                ShowServer(found);
            }
            else NotifySettings();
            return true;
        }

        internal bool UseEndpoint(string id, string model)
        {
            ProviderEndpoint endpoint = EndpointFor(Saved, id);
            if (endpoint == null) return false;
            string provider = EndpointProviderId(id);
            string address = Brain.ServerAddress(endpoint.Address);
            if (provider == null || address == null) return false;
            string key = ReadEndpointKey(id);
            if (!EndpointKeySafe(address, key)) return false;
            string picked = (model ?? "").Trim();
            if (picked.Length == 0) picked = ProviderModel(Saved, provider, 0) ?? "";
            byte[] oldMain, oldNew;
            if (!SnapshotSettings(out oldMain, out oldNew)) return false;
            if (!SettingsWritable()) return false;
            string oldProvider = Saved.BrainProvider;
            string oldBrainServer = Saved.BrainServer;
            int? oldTier = Saved.BrainTier;
            string oldFree = Saved.FreeModel, oldPaid = Saved.PaidModel;
            ProviderModelPick[] oldModels = Saved.ProviderModels;
            Cloud oldRemote = Brain.Remote;
            string oldServer, oldKey;
            Brain.GetServer(out oldServer, out oldKey);
            string oldModel = Brain.Model;
            IBrainProvider oldPlan = Brain.Provider;
            bool oldNative = Saved.NativePlan;
            bool oldNoAi = Saved.NoAi, oldOff = Brain.Off;
            string oldCloudModel = Saved.CloudModel;
            StopProviderWork();
            KeepBrainTier();
            Saved.NoAi = false;
            Brain.Off = false;
            Brain.Remote = null;
            Saved.CloudModel = null;
            Brain.SetServer(address, key);
            Brain.Model = picked.Length == 0 ? null : picked;
            Saved.BrainServer = address;
            Saved.BrainProvider = provider;
            Saved.BrainTier = 0;
            if (picked.Length > 0) RememberProviderModel(Saved, provider, picked, 0);
            Action restorePass = pointsShop == null ? null : pointsShop.ClearPassForSave();
            byte[] writtenMain, writtenNew;
            if (SaveResult(out writtenMain, out writtenNew))
            {
                LeavePointsPass(restorePass != null);
                WriteSecret(BrainKeyFile, null, "brain key");
                return true;
            }
            RestoreSettings(oldMain, oldNew, writtenMain, writtenNew);
            if (restorePass != null) restorePass();
            Saved.BrainProvider = oldProvider;
            Saved.BrainServer = oldBrainServer;
            Saved.BrainTier = oldTier;
            Saved.FreeModel = oldFree;
            Saved.PaidModel = oldPaid;
            Saved.ProviderModels = oldModels;
            Saved.NativePlan = oldNative;
            Saved.NoAi = oldNoAi;
            Brain.Off = oldOff;
            Saved.CloudModel = oldCloudModel;
            Brain.Provider = oldPlan;
            Brain.Remote = oldRemote;
            Brain.SetServer(oldServer, oldKey);
            Brain.Model = oldModel;
            return false;
        }

        internal const string BusyProviderNote = "Another save is in progress. Try again.";

        internal bool ProviderBusy
        {
            get
            {
                if (Program.Smoke != null || settingsWriteBlocked) return false;
                object gate = SettingsIoGate();
                if (!Monitor.TryEnter(gate)) return true;
                Monitor.Exit(gate);
                return false;
            }
        }

        internal bool RemoveEndpoint(string id) { return RemoveEndpoint(id, out _); }

        internal bool RemoveEndpoint(string id, out string problem)
        {
            problem = null;
            if (Saved == null || Saved.ProviderEndpoints == null || !ValidEndpointId(id)) { problem = "Pick a provider first."; return false; }
            byte[] oldMain, oldNew;
            if (!SnapshotSettings(out oldMain, out oldNew) || !SettingsWritable())
            {
                problem = settingsWriteBlocked
                    ? "Settings are read-only until the settings backup problem is fixed and Capri is restarted."
                    : "Settings files are locked or read-only. Try again.";
                return false;
            }
            string provider = EndpointProviderId(id);
            string path = EndpointKeyFile(id);
            ProviderEndpoint removed = null;
            foreach (ProviderEndpoint endpoint in Saved.ProviderEndpoints) if (endpoint != null && endpoint.Id == id) { removed = endpoint; break; }
            if (removed == null) { problem = "Pick a provider first."; return false; }
            string oldKey = path == null ? null : ReadSecret(path);
            string oldServer, oldLiveKey;
            Brain.GetServer(out oldServer, out oldLiveKey);
            string oldModel = Brain.Model;
            ProviderEndpoint[] oldEndpoints = Saved.ProviderEndpoints;
            ProviderModelPick[] oldModels = Saved.ProviderModels;
            string oldProvider = Saved.BrainProvider;
            string oldBrainServer = Saved.BrainServer;
            List<ProviderEndpoint> endpoints = new List<ProviderEndpoint>();
            foreach (ProviderEndpoint endpoint in oldEndpoints) if (endpoint != null && endpoint.Id != id) endpoints.Add(endpoint);
            Saved.ProviderEndpoints = endpoints.Count == 0 ? null : endpoints.ToArray();
            if (Saved.ProviderModels != null)
            {
                List<ProviderModelPick> picks = new List<ProviderModelPick>();
                foreach (ProviderModelPick pick in Saved.ProviderModels) if (pick != null && pick.Provider != provider) picks.Add(pick);
                Saved.ProviderModels = picks.Count == 0 ? null : picks.ToArray();
            }
            bool active = Saved.BrainTier == 0 && Brain.Server != null && string.Equals(oldProvider, provider, StringComparison.Ordinal);
            string address = Brain.ServerAddress(removed.Address);
            if (active) active = address != null && string.Equals(address, Brain.Server, StringComparison.Ordinal);
            if (string.Equals(oldProvider, provider, StringComparison.Ordinal)) Saved.BrainProvider = null;
            if (active)
            {
                Brain.SetServer(null, null);
                Brain.Model = null;
                if (address != null && string.Equals(Brain.ServerAddress(oldBrainServer), address, StringComparison.Ordinal)) Saved.BrainServer = null;
            }
            byte[] writtenMain, writtenNew;
            bool saved = SaveResult(out writtenMain, out writtenNew);
            string pairAddress = null, pairKey = null;
            bool hadPair = active && File.Exists(ServerPairFile);
            bool pairGone = !hadPair || (saved && ReadServerPair(ServerPairFile, out pairAddress, out pairKey) && WriteServerPair(ServerPairFile, null, null));
            bool keyGone = true;
            if (saved && pairGone && path != null && File.Exists(path)) keyGone = WriteSecret(path, null, "custom provider key") && !File.Exists(path);
            if (saved && pairGone && keyGone)
            {
                ++asking;
                if (active)
                {
                    StopProviderWork();
                    ++localRequests;
                    frameModels = Array.Empty<string>();
                    if (Program.Smoke == null) { FindBrain(); RefreshBrains(); }
                }
                return true;
            }
            problem = !saved ? "Couldn't save the updated provider list." : !pairGone ? "Couldn't remove the active server connection." : "Couldn't remove the saved provider key.";
            if (!keyGone && oldKey != null) WriteSecret(path, oldKey, "custom provider key");
            if (hadPair && pairGone) WriteServerPair(ServerPairFile, pairAddress, pairKey);
            RestoreSettings(oldMain, oldNew, writtenMain, writtenNew);
            Saved.ProviderEndpoints = oldEndpoints;
            Saved.ProviderModels = oldModels;
            Saved.BrainProvider = oldProvider;
            Saved.BrainServer = oldBrainServer;
            if (active)
            {
                Brain.SetServer(oldServer, oldLiveKey);
                Brain.Model = oldModel;
            }
            return false;
        }

        private void RestoreCustomEndpoint()
        {
            string id = EndpointIdOf(Saved.BrainProvider);
            if (id == null) return;
            ProviderEndpoint endpoint = EndpointFor(Saved, id);
            if (endpoint == null) return;
            string address = Brain.ServerAddress(endpoint.Address);
            if (address == null) return;
            string key = ReadEndpointKey(id);
            Brain.SetServer(address, EndpointKeySafe(address, key) ? key : null);
            if (MainframeTier == 0 && Brain.Provider == null) Brain.Model = ProviderModel(Saved, Saved.BrainProvider, 0);
        }

        internal static string ProviderModel(Settings saved, string provider, int? tier = null)
        {
            if (saved == null || saved.ProviderModels == null || string.IsNullOrEmpty(provider)) return null;
            foreach (ProviderModelPick pick in saved.ProviderModels) if (pick != null && pick.Provider == provider && (tier == null || pick.Tier == tier.Value) && !string.IsNullOrEmpty(pick.Model)) return pick.Model;
            return null;
        }

        internal static void RememberProviderModel(Settings saved, string provider, string model, int tier)
        {
            if (saved == null || string.IsNullOrEmpty(provider) || string.IsNullOrEmpty(model)) return;
            List<ProviderModelPick> picks = new List<ProviderModelPick>();
            if (saved.ProviderModels != null) foreach (ProviderModelPick pick in saved.ProviderModels) if (pick != null && !(pick.Provider == provider && (pick.Tier == tier || pick.Tier == 0))) picks.Add(pick);
            picks.Add(new ProviderModelPick { Provider = provider, Model = model, Tier = tier });
            saved.ProviderModels = picks.ToArray();
        }

        internal static string TierModel(Settings saved, string provider, int tier)
        {
            string model = ProviderModel(saved, provider, tier);
            return model != null ? model : tier == 1 ? saved.FreeModel : saved.PaidModel;
        }

        internal static string KeyModel(Settings saved, string provider, List<string> models, int tier)
        {
            string model = ProviderModel(saved, provider, tier);
            return model != null && models != null && models.Contains(model) ? model : Brain.DefaultCloudModel(provider, models);
        }

        private void KeepAdoptedProvider()
        {
            AdoptProvider(Saved, Brain.Remote == null ? null : Brain.Remote.Kind);
        }

        private Settings Load()
        {
            return ReadSettings(Path.Combine(folder, "cross.json"), out unreadableNotice, out settingsWriteBlocked);
        }

        internal const string UnreadableName = "cross.unreadable.json";


        // As on Windows: a new install has no cross.json and starts fresh. Settings that can't be read start fresh too, but
        // first the file is copied as it is to cross.unreadable.json, so the next save can't write over the only copy of their
        // choices and keys, and the notice says where it went.
        internal static Settings ReadSettings(string path, out string notice)
        {
            return ReadSettings(path, out notice, out _);
        }

        internal static Settings ReadSettings(string path, out string notice, out bool writeBlocked)
        {
            notice = null;
            writeBlocked = false;
            try
            {
                Settings saved;
                using (FileStream stream = File.OpenRead(path)) saved = (Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(stream);
                if (saved == null) throw new SerializationException();
                NewSettings newer = null;
                try { using (FileStream stream = File.OpenRead(Path.Combine(Path.GetDirectoryName(path), "cross-new.json"))) newer = (NewSettings)new DataContractJsonSerializer(typeof(NewSettings)).ReadObject(stream); }
                catch (Exception) { }
                return Kept(saved, newer, Path.GetDirectoryName(path));
            }
            catch (Exception error)
            {
                if (File.Exists(path)) notice = KeepUnreadable(path, error, out writeBlocked);
                // A new install starts in the computer's own language when she speaks it.
                return new Settings { Language = Brain.SystemLanguage(System.Globalization.CultureInfo.CurrentUICulture) };
            }
        }

        private static string KeepUnreadable(string path, Exception error, out bool writeBlocked)
        {
            writeBlocked = false;
            string home = Path.GetDirectoryName(Path.GetFullPath(path));
            string kept = Path.Combine(home, UnreadableName);
            string log = Path.Combine(home, "errors.txt");
            // Only the kind of error goes in errors.txt: its message can quote the file, keys and all.
            string why = error.GetType().Name;
            for (int tries = 1; ; tries++)
            {
                try { File.Copy(path, kept, true); break; }
                catch (Exception copying)
                {
                    if (tries < 3) { Thread.Sleep(200); continue; }
                    writeBlocked = true;
                    Brain.LogAt(log, "startup", -1, "Her cross.json couldn't be read (" + why + ") or copied (" + copying.GetType().Name + "). Settings writes are disabled to preserve the original file.");
                    return "Her settings couldn't be read or backed up. The original files are unchanged. Settings changes won't be saved until the backup problem is fixed and Capri is restarted.";
                }
            }
            Brain.LogAt(log, "startup", -1, "Her cross.json couldn't be read (" + why + "), so she started with fresh settings. The old file is kept as " + UnreadableName + ".");
            return "Her settings couldn't be read, so they were reset. Add your keys again in the Mainframe. The old file is kept as " + UnreadableName + " in " + Tilde(home) + ".";
        }

        // A folder in their home as ~/..., so a screenshot of the notice doesn't show their user name.
        internal static string Tilde(string path)
        {
            string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return user.Length > 1 && path.StartsWith(user + "/", StringComparison.Ordinal) ? "~" + path.Substring(user.Length) : path;
        }

        // After her hello, while nothing else is showing, so it's read rather than covered.
        internal void ShowUnreadableNotice()
        {
            if (unreadableNotice == null || !opened || !greetTried || !IsVisible || away || quitting || outro != null || dragging || !Talk.Quiet || !Talk.Finished) return;
            string notice = unreadableNotice;
            unreadableNotice = null;
            Talk.Answer("(settings)", notice);
        }

        internal void Save()
        {
            SaveResult();
        }

        private bool SaveResult()
        {
            byte[] main, newer;
            return SaveResult(out main, out newer);
        }

        private bool SaveResult(out byte[] main, out byte[] newer)
        {
            Saved.X = seat == null ? anchor.X : anchor.X + Px(body.Size * SitAcross) - Px(body.Size * SitX);
            Saved.Y = anchor.Y;
            Saved.Placed = true;
            NotifySettings();
            return WriteSettings(out main, out newer);
        }

        private bool WriteSettings()
        {
            byte[] main, newer;
            return WriteSettings(out main, out newer);
        }

        private object settingsIoGate;

        private object SettingsIoGate()
        {
            return settingsIoGate ?? Interlocked.CompareExchange(ref settingsIoGate, new object(), null) ?? settingsIoGate;
        }

        private bool WriteSettings(out byte[] main, out byte[] newer)
        {
            main = null;
            newer = null;
            if (Program.Smoke != null) return true;
            if (settingsWriteBlocked) return false;
            string tempMain = null;
            string tempNew = null;
            try
            {
                byte[] mainBytes;
                byte[] newBytes;
                using (MemoryStream stream = new MemoryStream())
                {
                    new DataContractJsonSerializer(typeof(Settings)).WriteObject(stream, Saved);
                    mainBytes = stream.ToArray();
                }
                using (MemoryStream stream = new MemoryStream())
                {
                    new DataContractJsonSerializer(typeof(NewSettings)).WriteObject(stream, Newest(Saved));
                    newBytes = stream.ToArray();
                }
                lock (SettingsIoGate())
                {
                    Directory.CreateDirectory(folder);
                    string mainPath = Path.Combine(folder, "cross.json");
                    string newPath = Path.Combine(folder, "cross-new.json");
                    if (Directory.Exists(mainPath) || Directory.Exists(newPath)) return false;
                    if (File.Exists(mainPath)) using (new FileStream(mainPath, FileMode.Open, FileAccess.Write, FileShare.None)) { }
                    if (File.Exists(newPath)) using (new FileStream(newPath, FileMode.Open, FileAccess.Write, FileShare.None)) { }
                    tempMain = Path.Combine(folder, "cross.json." + Guid.NewGuid().ToString("N") + ".tmp");
                    tempNew = Path.Combine(folder, "cross-new.json." + Guid.NewGuid().ToString("N") + ".tmp");
                    File.WriteAllBytes(tempMain, mainBytes);
                    File.WriteAllBytes(tempNew, newBytes);
                    File.Move(tempMain, mainPath, overwrite: true);
                    tempMain = null;
                    main = mainBytes;
                    File.Move(tempNew, newPath, overwrite: true);
                    tempNew = null;
                    newer = newBytes;
                }
                return true;
            }
            catch (Exception) { return false; }
            finally
            {
                if (tempMain != null) try { File.Delete(tempMain); } catch (Exception) { }
                if (tempNew != null) try { File.Delete(tempNew); } catch (Exception) { }
            }
        }

        internal void Quit()
        {
            if (quitting) return;
            bool on = Saved.RemoteOn;
            StopRemote();
            if (fileEditor != null && !fileEditor.Clear(Quit)) { if (on) SetRemote(true); return; }
            if (OperatingSystem.IsMacOS())
            {
                macQuit.Request(0, delegate(Action leave)
                {
                    StopHearing();
                    if (!frames.IsEnabled) { leave(); return; }
                    quitting = true;
                    ClonesOff();
                    voice.Stop();
                    Talk.Dismiss();
                    GlitchOut(leave);
                });
                return;
            }
            quitting = true;
            StopHearing();
            ClonesOff();
            StopOwnBrain();
            // Her click guard writes down a bug in any of these, so she still goes after it instead of being left unable to quit.
            try
            {
                if (husk != null) husk.Dispose();
                StopAwake();
                ModList.StopCode();
                CloseMainframe();
                ComputerJobs.Stop();
                SelfJobs.Stop();
                TerminalJobs.Shutdown();
            ownedVoice?.Cancel();
            StopNativeListening();
            Brain.Cancel();
                voice.Stop();
                if (presence != null) presence.Dispose();
                Talk.Dismiss();
            }
            finally
            {
                Action goodbye = delegate
                {
                    Save();
                    frames.Stop();
                    desktop.Shutdown(0);
                };
                // Only her frames can finish her glitch-out, and they stop with her window, so if it's gone she leaves right away.
                if (frames.IsEnabled) GlitchOut(goodbye);
                else goodbye();
            }
        }

        internal void Finish(int code)
        {
            FinishAfterFileDrafts(() => FinishNow(code));
        }

        private void FinishNow(int code)
        {
            StopHearing();
            StopRemote();
            if (OperatingSystem.IsMacOS()) { macQuit.Request(code); return; }
            if (husk != null) husk.Dispose();
            StopAwake();
            CloseMainframe();
            frames.Stop();
            Talk.Dismiss();
            desktop.Shutdown(code);
        }

        private HuskWatch husk;
        private bool huskChanging;
        private readonly HashSet<string> huskAgents = new HashSet<string>();
        private readonly Queue<HuskAct> huskLines = new Queue<HuskAct>();
        private string huskMood;
        private double huskMoodAt = -10;
        internal const string HuskHelp = "Code/Husk Mode works on Windows, Mac and Linux. Mainframe > Settings > Advanced Settings > BRAIN > Code/Husk Mode picks Off, Claude Code, Codex, OpenCode or All. Both, picked before OpenCode was added, stays Claude Code + Codex until another choice. It installs only Capri's hooks, or for OpenCode her own plugin file, and backs up settings first. Restart the coding app after picking a mode, and trust her hooks in Codex when it asks. She watches prompts, tools, failures, approvals, completion, subagents and compacting. Tool captions are silent and at least four seconds apart. Approvals get her attention and voice when it is on; answer in the coding app. On Mac and Linux she shows a short completion answer and a subagent count in her bubble. With a cloud brain, observed actions go to that brain when you ask about them, with keys and tokens removed first. Off stops the listener and removes only her hooks. She never approves or controls the coding assistant. Use these facts only when asked about Code/Husk Mode.";
        internal Action<Action> HuskQueue = delegate(Action action) { ThreadPool.QueueUserWorkItem(delegate { action(); }); };
        internal Func<string> HuskExe = HuskHooks.Executable;
        internal Action<string, bool> HuskSaid;
        internal int HuskMode { get { return huskChanging ? Saved.HuskMode : husk == null ? 0 : husk.Mode; } }
        internal bool HuskChanging { get { return huskChanging; } }
        internal void SetHuskVerbosity(bool on) { Saved.NoHuskVerbosity = !on; Save(); }
        internal HuskWatch Husk { get { return husk; } }
        internal string HuskMood { get { return huskMood; } }
        internal int HuskAgents { get { return huskAgents.Count; } }

        private void PrepareHusk()
        {
            // Her listener file goes with her even when she closes without Quit: at logout, shutdown or a kill signal.
            AppDomain.CurrentDomain.ProcessExit += (_, _) => { StopOwnBrain(); HuskWatch closing = husk; if (closing != null) closing.Dispose(); };
            desktop.Exit += (_, _) => { StopOwnBrain(); HuskWatch closing = husk; if (closing != null) closing.Dispose(); };
            Saved.HuskMode = HuskWatch.Allowed(Saved.HuskMode);
            husk = new HuskWatch(Program.Smoke ?? folder);
            HuskHooks.BackupFolder = Program.Smoke ?? folder;
            husk.Clock = delegate { return Now; };
            husk.Language = delegate { return Brain.Language; };
            husk.Verbose = delegate { return !Saved.NoHuskVerbosity; };
            husk.Dispatch = delegate(Action action) { Dispatcher.UIThread.Post(action); };
            husk.Show = delegate(HuskAct act)
            {
                if (Dispatcher.UIThread.CheckAccess()) ShowHusk(act);
                else Dispatcher.UIThread.Post(delegate { ShowHusk(act); });
            };
            // What the coding assistants did stays out of her brain once Code/Husk Mode is off.
            Brain.HuskFacts = delegate { return "\n" + HuskHelp + (husk.Mode != 0 ? husk.Context() : ""); };
        }

        internal void SetHusk(int mode) { SetHusk(mode, false); }

        // Settings files Code/Husk Mode made into files of their own, because they linked into a folder she can't change, like
        // Nix's store: said when it happens, and again when Code/Husk Mode is off, since that doesn't link them back.
        private static string Unlinked(string[] files, bool off)
        {
            if (files == null || files.Length == 0) return null;
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            List<string> names = new List<string>();
            foreach (string file in files) names.Add(home.Length > 1 && file.StartsWith(home + "/", StringComparison.Ordinal) ? "~" + file.Substring(home.Length) : file);
            bool one = names.Count == 1;
            string which = string.Join(" and ", names);
            if (off) return which + (one ? " is still a file of its own. Link it again if you want the link back." : " are still files of their own. Link them again if you want the links back.");
            return which + (one ? " linked into a folder I can't change, like Nix's store, so I made it a file of its own." : " linked into folders I can't change, like Nix's store, so I made them files of their own.");
        }

        // At startup only a problem, or hooks she had to rewrite (like after an update moved her), is said, so her hello isn't
        // swapped for a restart note every time she opens.
        private void SetHusk(int mode, bool starting)
        {
            if (quitting || huskChanging || husk == null) return;
            mode = HuskWatch.Allowed(mode);
            if (mode == 0) { husk.Stop(); huskAgents.Clear(); huskLines.Clear(); }
            Saved.HuskMode = mode;
            Save();
            huskChanging = true;
            NotifySettings();
            HuskQueue(delegate
            {
                string problem = null;
                try { husk.Change(mode, mode == 0 ? null : HuskExe()); }
                catch (Exception error) { problem = error.Message; }
                string unlinked = Unlinked(husk.Unlinked, mode == 0);
                bool rewrote = husk.Rewrote;
                Action finish = delegate
                {
                    huskChanging = false;
                    if (quitting) return;
                    Saved.HuskMode = husk.Mode;
                    Save();
                    string note = HuskWatch.Note(mode);
                    if (unlinked != null) note += " " + unlinked;
                    // A link she had to replace is said even at startup.
                    if (problem != null || !starting || unlinked != null || rewrote) Talk.Notice("(code/husk mode)", problem ?? note);
                };
                if (Dispatcher.UIThread.CheckAccess()) finish(); else Dispatcher.UIThread.Post(finish);
            });
        }

        private void ShowHusk(HuskAct act)
        {
            if (quitting) return;
            if (act.Kind == "agentstop") huskAgents.Remove(act.Key);
            if (husk == null || husk.Mode == 0 || !husk.Current(act)) return;
            if (act.Kind == "agentstart") huskAgents.Add(act.Key);
            if (act.Kind == "agentstart" || act.Kind == "agentstop") act.Line = Saved.NoHuskVerbosity ? null : "Subagents: " + huskAgents.Count;
            bool attention = act.Kind == "approval" || act.Kind == "input";
            if (act.Kind == "prompt" || attention)
            {
                napAsked = napping = false;
                if (Asleep) Wake();
            }
            if (attention) { hideAsked = false; ComeBack(); Raise(Now + 6); }
            huskMood = act.Kind;
            huskMoodAt = Now;
            if (!away && !dragging && !falling && !walking && !hanging && outro == null)
            {
                if (attention || act.Kind == "compact" || act.Kind == "failure") Play(seat == null ? glitch : perchGlitch);
                else if (act.Kind == "done" && seat == null) Play(grin);
                else if (act.Kind == "error") { Play(seat == null ? idle : perch); blinkWith = Blinks(false); }
            }
            if (!Hushed && !away && (attention || act.Kind == "failure" || act.Kind == "error")) Sfx.Play(Cue.Bonk);
            else if (!Hushed && !away && act.Kind == "done") Sfx.Play(Cue.Click);
            if (string.IsNullOrWhiteSpace(act.Line)) return;
            if (!Talk.Quiet && HuskSaid == null)
            {
                if (act.Kind != "caption") { while (huskLines.Count >= 32) huskLines.Dequeue(); huskLines.Enqueue(act); }
                return;
            }
            SayHusk(act);
        }

        private void TickHusk()
        {
            if (husk == null) return;
            husk.Tick();
            if (!Talk.Quiet || away || huskChanging) return;
            while (huskLines.Count > 0)
            {
                HuskAct act = huskLines.Dequeue();
                if (!husk.Current(act) || !husk.Waiting(act)) continue;
                SayHusk(act);
                break;
            }
        }

        private void SayHusk(HuskAct act)
        {
            if (quitting || away || husk == null || !husk.Current(act) || !husk.Waiting(act)) return;
            // Mac and Linux can't tell whether the coding window is in front, so a finished turn shows in her bubble without
            // being read out. Approvals and errors still speak.
            bool aloud = act.Aloud && act.Kind != "done" && !Hushed && Speaks && Voice.Loudness > 0;
            if (HuskSaid != null) { HuskSaid(act.Line, aloud); return; }
            Talk.Answer("(code/husk mode)", act.Line);
            if (!aloud) return;
            int ticket = asking;
            ISpeaker speaker = Speaker;
            int speechTicket = speechGeneration;
            HuskQueue(delegate
            {
                byte[] wav = null;
                try { wav = StyledSpeech(speaker, act.Line); }
                catch (Exception) { }
                Dispatcher.UIThread.Post(delegate
                {
                    if (wav == null || !SpeechCurrent(speaker, speechTicket) || quitting || away || Hushed || ticket != asking || !husk.Current(act) || !husk.Waiting(act) || Talk.Reply != act.Line) return;
                    Talk.Answer("(code/husk mode)", act.Line, Voice.Seconds(wav));
                    voice.Play(wav);
                });
            });
        }
    }
}
