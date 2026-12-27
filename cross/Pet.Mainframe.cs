using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        internal Mods ModList { get; private set; }
        internal static volatile string SkinFolder;
        internal static volatile string[] SkinAccessories = Array.Empty<string>();
        internal static volatile bool LegacyArt;

        private void StartMods()
        {
            LegacyArt = Saved.LegacyStand;
            Mods.WithStarters = Program.Smoke == null;
            ModList = new Mods(Program.Smoke ?? folder);
            Chores.Skills = ModList.SkillsFor;
            Hands.SkillNote = delegate { return ModList.SkillNote; };
            Hands.ReadSkill = ModList.SkillText;
            ModList.OnWindow = action => Dispatcher.UIThread.Post(() => Program.Guard(action));
            Hands.RecipeTools = ModList.RecipeTools;
            Hands.RunRecipe = ModList.RunRecipe;
            Hands.MakeTool = ModList.MakeTool;
            ModList.SkinChanged = Reskinned;
            Reskinned();
            StartCodeMods();
        }

        private void Reskinned()
        {
            foreach (Clip shown in Clips) shown.Reload();
            RebuildMoves();
            blinkWith = null;
            herPointer?.ReloadArt();
            if (body == null) return;
            // Swaps can invalidate both a60-cell frame and a blink/mouth overlay before the next paint tick.
            body.Shown = clip;
            if (body.Shown != null) body.Cell %= body.Shown.Count;
            body.Mouth = idle.Old ? mouth : idleMouth;
            body.Talking = clip == idle ? Talk.MouthCell(Now) : -1;
            body.InvalidateVisual();
        }

        internal static bool HasArt(string name)
        {
            return typeof(Pet).Assembly.GetManifestResourceInfo(name) != null;
        }

        private static bool SkinShips(string title)
        {
            string skin = SkinFolder;
            return skin != null && title != null && File.Exists(Path.Combine(skin, title + ".png"));
        }

        internal static PixelSize ArtSize(string name)
        {
            using (Stream stream = typeof(Pet).Assembly.GetManifestResourceStream(name))
            using (Avalonia.Media.Imaging.Bitmap art = new Avalonia.Media.Imaging.Bitmap(stream)) return art.PixelSize;
        }

        internal static Avalonia.Media.Imaging.Bitmap ReadArt(string name)
        {
            string skin = SkinFolder;
            // A skin's idle_legacy.png for Legacy stand comes first, then its own strip of that name.
            string stand = Mods.StandArt(name, LegacyArt);
            if (skin != null && name.StartsWith("Capri.Sprite.", StringComparison.Ordinal))
                foreach (string wanted in stand != name ? new[] { stand, name } : new[] { name })
                {
                    string file = Path.Combine(skin, wanted.Substring("Capri.Sprite.".Length));
                    try
                    {
                        if (File.Exists(file)) using (MemoryStream stream = new MemoryStream(File.ReadAllBytes(file))) return Finished(Dressed(stream, name));
                    }
                    catch (Exception error)
                    {
                        if (!(error is IOException || error is UnauthorizedAccessException || error is ArgumentException || error is InvalidOperationException || error is NotSupportedException)) throw;
                        Brain.Log("mods", -1, "Skin picture " + wanted + ": " + error.Message);
                    }
                }
            using (Stream stream = typeof(Pet).Assembly.GetManifestResourceStream(Mods.StandArt(name, LegacyArt)))
            {
                if (stream == null) throw new FileNotFoundException("Capri's animation is missing: " + name);
                return Finished(Dressed(stream, name));
            }
        }

        // Each layer above her outfit that has this strip is drawn over it in order, before her colours go on: an accessory as it
        // is, and a whole skin only where it changes her own art, so its ears or hat go on over the outfit like on Windows.
        private static Stream Dressed(Stream art, string name)
        {
            string[] layers = SkinAccessories;
            if (layers.Length == 0 || !name.StartsWith("Capri.Sprite.", StringComparison.Ordinal)) return art;
            List<byte[]> found = new List<byte[]>();
            foreach (string folder in layers)
            {
                bool whole = folder.StartsWith("~", StringComparison.Ordinal);
                string file = Path.Combine(folder.TrimStart('=', '~'), name.Substring("Capri.Sprite.".Length));
                try
                {
                    if (!File.Exists(file)) continue;
                    byte[] bytes = whole ? Changes(file, name) : File.ReadAllBytes(file);
                    if (bytes != null) found.Add(bytes);
                }
                catch (Exception error)
                {
                    if (!(error is IOException || error is UnauthorizedAccessException || error is ArgumentException)) throw;
                    Brain.Log("mods", -1, "Accessory picture " + name + ": " + error.Message);
                }
            }
            if (found.Count == 0) return art;
            using (SkiaSharp.SKBitmap bottom = SkiaSharp.SKBitmap.Decode(art))
            {
                if (bottom == null) throw new ArgumentException("That picture couldn't be read.");
                using (SkiaSharp.SKCanvas canvas = new SkiaSharp.SKCanvas(bottom))
                    foreach (byte[] bytes in found)
                        using (SkiaSharp.SKBitmap layer = SkiaSharp.SKBitmap.Decode(bytes))
                        {
                            if (layer == null || layer.Width != bottom.Width || layer.Height != bottom.Height) continue;
                            canvas.DrawBitmap(layer, 0, 0);
                        }
                using (SkiaSharp.SKImage image = SkiaSharp.SKImage.FromBitmap(bottom))
                using (SkiaSharp.SKData png = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
                    return new MemoryStream(png.ToArray());
            }
        }

        // What a whole skin changes from her own art for one strip, as a PNG, worked out once per strip and kept.
        private static readonly Dictionary<string, byte[]> changes = new Dictionary<string, byte[]>();

        private static byte[] Changes(string file, string name)
        {
            string key = file + "|" + File.GetLastWriteTimeUtc(file).Ticks;
            byte[] kept;
            lock (changes) if (changes.TryGetValue(key, out kept)) return kept;
            int width, height;
            int[] top = Pixels(File.ReadAllBytes(file), out width, out height);
            int[] under;
            int ownWidth, ownHeight;
            using (Stream stream = typeof(Pet).Assembly.GetManifestResourceStream(Mods.BaseArt(name, width, height)))
            {
                if (stream == null) return null;
                using (MemoryStream bytes = new MemoryStream())
                {
                    stream.CopyTo(bytes);
                    under = Pixels(bytes.ToArray(), out ownWidth, out ownHeight);
                }
            }
            if (ownWidth != width || ownHeight != height) return null;
            int[] result = SkinLayers.Changed(top, under, width, height);
            SkiaSharp.SKImageInfo info = new SkiaSharp.SKImageInfo(width, height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Unpremul);
            using (SkiaSharp.SKBitmap made = new SkiaSharp.SKBitmap(info))
            {
                System.Runtime.InteropServices.Marshal.Copy(result, 0, made.GetPixels(), result.Length);
                using (SkiaSharp.SKImage image = SkiaSharp.SKImage.FromBitmap(made))
                using (SkiaSharp.SKData png = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
                    kept = png.ToArray();
            }
            lock (changes) changes[key] = kept;
            return kept;
        }

        // A picture's pixels as ARGB ints, not premultiplied, like Windows' 32bpp ARGB bitmaps.
        private static int[] Pixels(byte[] picture, out int width, out int height)
        {
            using (SkiaSharp.SKCodec codec = SkiaSharp.SKCodec.Create(new MemoryStream(picture)))
            {
                if (codec == null) throw new ArgumentException("That picture couldn't be read.");
                width = codec.Info.Width;
                height = codec.Info.Height;
                SkiaSharp.SKImageInfo info = new SkiaSharp.SKImageInfo(width, height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Unpremul);
                using (SkiaSharp.SKBitmap art = new SkiaSharp.SKBitmap(info))
                {
                    if (codec.GetPixels(info, art.GetPixels()) != SkiaSharp.SKCodecResult.Success) throw new ArgumentException("That picture couldn't be read.");
                    int[] pixels = new int[width * height];
                    System.Runtime.InteropServices.Marshal.Copy(art.GetPixels(), pixels, 0, pixels.Length);
                    return pixels;
                }
            }
        }

        internal static Avalonia.Media.Imaging.Bitmap ReadLeftArt(string primary, PixelSize expected)
        {
            const string lead = "Capri.Sprite.";
            string left = primary.Replace(".png", "_flipped.png"), skin = SkinFolder;
            // A skin's own strip must never turn into bundled art when she faces the other way.
            Avalonia.Media.Imaging.Bitmap made;
            if (skin != null && File.Exists(Path.Combine(skin, primary.Substring(lead.Length))))
            {
                string file = Path.Combine(skin, left.Substring(lead.Length));
                if (!File.Exists(file)) return null;
                using (MemoryStream bytes = new MemoryStream(File.ReadAllBytes(file))) made = Finished(bytes);
            }
            else made = ReadArt(left);
            if (made.PixelSize == expected) return made;
            made.Dispose();
            return null;
        }

        private static Avalonia.Media.Imaging.Bitmap Finished(Stream stream)
        {
            if (!ArtColors.Active) return new Avalonia.Media.Imaging.Bitmap(stream);
            using (SkiaSharp.SKCodec codec = SkiaSharp.SKCodec.Create(stream))
            {
                if (codec == null) throw new ArgumentException("That picture couldn't be read.");
                SkiaSharp.SKImageInfo info = new SkiaSharp.SKImageInfo(codec.Info.Width, codec.Info.Height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Unpremul);
                using (SkiaSharp.SKBitmap art = new SkiaSharp.SKBitmap(info))
                {
                    if (codec.GetPixels(info, art.GetPixels()) != SkiaSharp.SKCodecResult.Success) throw new ArgumentException("That picture couldn't be read.");
                    int[] pixels = new int[info.Width * info.Height];
                    System.Runtime.InteropServices.Marshal.Copy(art.GetPixels(), pixels, 0, pixels.Length);
                    ArtColors.Apply(pixels);
                    System.Runtime.InteropServices.Marshal.Copy(pixels, 0, art.GetPixels(), pixels.Length);
                    using (SkiaSharp.SKImage image = SkiaSharp.SKImage.FromBitmap(art))
                    using (SkiaSharp.SKData png = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
                    using (MemoryStream made = new MemoryStream(png.ToArray())) return new Avalonia.Media.Imaging.Bitmap(made);
                }
            }
        }

        private Mainframe mainframe;
        private MenuItem hideItem;
        private string[] frameModels = Array.Empty<string>();
        private string frameModelServer, frameModelKey, frameModelProvider;
        private int brainRequests;
        private int brainPending;
        private int pcPending;
        private int cloudRequests;
        private int localRequests;
        private string frameProblem;
        internal event Action SettingsChanged;
        internal Mainframe Frame { get { return mainframe; } }
        internal int MainframeTier { get { return Math.Clamp(Saved.BrainTier ?? (Brain.Remote == null ? 0 : Cloud.MediumKind(Brain.Remote.Kind) ? 1 : 2), 0, 2); } }
        internal bool MainframeNoAi { get { return Saved.NoAi; } }
        internal string MainframeBrainKindLabel
        {
            get
            {
                if (Saved.NoAi) return "No AI";
                if (Brain.Remote != null && Brain.Remote.Pass != null) return Brain.Remote.Pass.PassPill;
                if (Brain.Provider != null) return "Plan";
                if (Brain.Remote != null) return (MainframeTier == 1 || (MainframeTier == 0 && Cloud.MediumKind(Brain.Remote.Kind))) ? "Free" : "Paid";
                if (MainframeTier == 0 && (Brain.Server != null || (EndpointIdOf(Saved.BrainProvider) != null && EndpointFor(Saved, EndpointIdOf(Saved.BrainProvider)) != null))) return "Your server";
                if (MainframeTier == 1) return "Free";
                if (MainframeTier == 2) return "Paid";
                return "Local";
            }
        }
        internal string MainframeBrainKey { get { return Brain.Remote?.Key; } }
        internal string MainframeBrainName { get { return Saved.NoAi ? "No AI" : Brain.Remote != null && Brain.Remote.Pass != null ? Brain.Remote.Pass.PassName + " pass: " + Brain.Remote.Pass.PassModel : Brain.Remote != null ? Brain.Remote.Name + (string.IsNullOrEmpty(Brain.Model) ? "" : " \u00b7 " + Brain.Model) : ClaudePlan ? "Claude plan · " + Plans.Shown(ClaudePlanBrain.Kind, Brain.Model, true) : Brain.Model ?? "Her brain isn't set up yet"; } }
        internal string MainframeBrainProviderId
        {
            get
            {
                if (Saved.NoAi) return "no-ai";
                if (Brain.Provider != null) return ClaudePlan ? ClaudePlanBrain.ProviderId : "chatgpt-plan";
                if (Brain.Remote != null) return Brain.Remote.Kind;
                if (MainframeTier > 0) return ValidCloudKind(Saved.BrainProvider) ? Saved.BrainProvider : null;
                string customId = EndpointIdOf(Saved.BrainProvider);
                if (customId != null && EndpointFor(Saved, customId) != null && MainframeTier == 0) return Saved.BrainProvider;
                if (MainframeTier == 0 && Brain.Server != null) return "new-custom";
                return "local";
            }
        }
        internal static string CloudSignupUrl(string kind)
        {
            return kind == "nvidia" ? "https://build.nvidia.com/settings/api-keys" : kind == "google" ? "https://aistudio.google.com/apikey" : kind == "openrouter" ? "https://openrouter.ai/keys" : null;
        }
        internal string MainframeBrainNote { get { return BrainNote(false); } }

        private string BrainNote(bool phone)
        {
            if (Saved.NoAi) return "No brain runs, and nothing is sent anywhere.";
            if (Brain.Remote != null && Brain.Remote.Pass != null) return Brain.Remote.CodeNote;
            string note = MainframeProblem ?? (Brain.Provider != null ? (ClaudePlan ? "Claude plan \u00b7 Claude Code" : "ChatGPT plan \u00b7 retained account") : MainframeTier > 0 && MainframeConnecting ? "Checking the key..." : MainframeProblem ?? MainframeProgress ?? (Brain.Remote != null ? phone ? RemoteBrainKeys.Saved : "Key saved, ends " + Voice.Tail(MainframeBrainKey) : MainframeTier > 0 ? "Paste a brain key and press Connect." : Brain.Server != null ? Brain.Server : Brain.Model == null ? "Set up her brain, or open Ollama and press Refresh." : Brain.Local != null ? "Local model \u00b7 on this computer" : "Local model \u00b7 Ollama"));
            return Brain.Brief(note) ?? note;
        }
        internal bool MainframeConnecting { get { return brainPending > 0; } }
        internal string MainframeProblem { get { return frameProblem; } }
        internal string MainframeVoiceKey { get { return voice.Key; } }
        internal string MainframeCloudVoiceProvider { get { return CloudProviderPick(); } }
        internal string MainframeFishKey { get { return fishVoice.Key; } }
        internal string MainframeFishVoiceId { get { return Saved.FishVoiceId; } }
        internal string MainframeCloudVoiceGuideUrl { get { return CloudVoiceGuideUrl(CloudProviderPick()); } }
        internal string MainframeSystemVoiceNote { get { return systemVoice.Ready ? "This computer's own voice" : systemVoice.OnMac ? "Needs macOS's say · text only" : "Install espeak-ng · text only"; } }
        internal string MainframeVoiceName
        {
            get
            {
                string picked = CloudProviderPick();
                if (picked == Speakers.Fish) return fishVoice.Ready ? "Fish Audio · " + FishName() : null;
                if (picked == Speakers.OpenAi) return openAiVoice.Ready ? "OpenAI · " + openAiVoice.Speaker : null;
                return voice.Ready ? VoiceName() : null;
            }
        }
        internal string MainframeVoiceProblem { get { return voiceProblem; } }
        internal bool MainframePulling { get { return pulling; } }
        internal string MainframeProgress { get { return pulling ? Pulling : null; } }
        internal bool MainframeInputSetup { get { return OperatingSystem.IsLinux() && !ComputerJobs.Supported && !(Program.Smoke == null ? InputReady() : fingers); } }
        internal bool MainframeRetainedVoiceReady { get { return ownedVoice.Ready; } }
        internal int MainframeVoiceMode { get { return Saved.Silent || Speakers.Known(Saved.VoiceProvider) == Speakers.Off ? 0 : Speakers.Known(Saved.VoiceProvider) == Speakers.Local ? 2 : Speakers.Known(Saved.VoiceProvider) == Speakers.Owned ? 1 : Speakers.Known(Saved.VoiceProvider) == Speakers.SystemVoice ? 4 : 3; } }
        internal string MainframeUpdate { get { return updateChecking ? "Checking for updates..." : updateNote ?? UpdateNews ?? (updatePage == null ? "" : "An update is available."); } }
        internal string MainframeLocalAddress { get { return localVoice.Url ?? ""; } }
        internal string MainframeLocalModel { get { return localVoice.Model ?? ""; } }
        internal string MainframeLocalVoice { get { return localVoice.Speaker ?? ""; } }
        internal string MainframeLocalFormat { get { return LocalSpeaker.Known(localVoice.Format); } }
        internal string[] MainframeModels { get { return ClaudePlan ? Plans.ClaudeModels : Brain.Remote != null ? cloudModels?.ToArray() ?? Array.Empty<string>() : MainframeTier == 0 && (Brain.Provider != null || CurrentServerModels()) ? frameModels : Array.Empty<string>(); } }
        internal string[] MainframeVoiceIds
        {
            get { var ids = new List<string>(); if (voices != null) foreach (VoiceEntry entry in voices.Voices) ids.Add(entry.Id); return ids.ToArray(); }
        }
        internal string[] MainframeVoices
        {
            get { var names = new List<string>(); if (voices != null) foreach (VoiceEntry entry in voices.Voices) names.Add(entry.Name ?? entry.Id); return names.ToArray(); }
        }
        internal string[] MainframeSpeechIds { get { var ids = new List<string> { "" }; if (voices != null) foreach (VoiceModel model in voices.Models) ids.Add(model.Id); return ids.ToArray(); } }
        internal string[] MainframeSpeechModels { get { var names = new List<string> { "Default model" }; if (voices != null) foreach (VoiceModel model in voices.Models) names.Add(model.Name ?? model.Id); return names.ToArray(); } }
        internal void SetSpeechModel(string model) { voice.Model = Saved.SpeechModel = string.IsNullOrEmpty(model) ? null : model; Save(); }

        internal static int FrameSize(int size) { return Array.IndexOf(new[] { 0, 100, 125, 150, 175, 200 }, size) >= 0 ? size : 0; }
        internal void SetMainframeSize(int size) { Saved.MainframeSize = FrameSize(size); Save(); }
        internal void SetMainframeColours(int look)
        {
            if (Saved.MainframeColours == MainframeTheme.ClampLook(look)) return;
            Saved.MainframeColours = MainframeTheme.ClampLook(look);
            Save();
            MainframeTheme.UseLook(Saved.MainframeColours);
            MainframeTheme.Repaint(mainframe);
        }
        internal void SetAdvancedSettings(bool on) { Saved.AdvancedSettings = on; Save(); }
        internal void SetReplyLength(int index) { SetReplies(index <= 0 ? Brain.Wordiness : index == 1 ? 0 : 3); }
        internal void SetThinking(int level) { if (Brain.SetThinking(level)) { Saved.ThinkingPicks = Brain.Picks; Save(); } }
        // What's wrong with it, or null once it's saved for the brain she's on.
        internal string SetThinkingExtra(string typed)
        {
            string problem = Brain.SetThinkingExtra(typed);
            if (problem != null) return problem;
            Saved.ThinkingPicks = Brain.Picks;
            Save();
            NotifySettings();
            return null;
        }
        internal void NotifySettings()
        {
            if (Dispatcher.UIThread.CheckAccess()) { RemoteBrainsChanged(); SettingsChanged?.Invoke(); }
            else Dispatcher.UIThread.Post(() => { RemoteBrainsChanged(); SettingsChanged?.Invoke(); });
        }
        internal void OpenMainframe()
        {
            if (mainframe == null)
            {
                mainframe = new Mainframe(this);
                mainframe.Closed += (_, _) => mainframe = null;
                mainframe.Show();
                if (Program.Smoke == null && !QuietPng) { RefreshBrains(); if (voices == null) ListVoices(); }
            }
            else { mainframe.Show(); mainframe.WindowState = WindowState.Normal; mainframe.Activate(); }
        }
        internal void CloseMainframe() { mainframe?.Shut(); }
        private string MainframeTool(string page)
        {
            if (!Dispatcher.UIThread.CheckAccess()) return Dispatcher.UIThread.Invoke(() => MainframeTool(page));
            if (page == "personality" || page == "files" || page == "notes")
            {
                OpenFiles(page == "notes" ? 1 : 0);
                return "Opened Capri file editor.";
            }
            OpenMainframe();
            mainframe.OpenPage(page);
            return "Opened the Mainframe.";
        }
        private string ImportModTool(string path)
        {
            if (!Dispatcher.UIThread.CheckAccess()) return Dispatcher.UIThread.Invoke(() => ImportModTool(path));
            if (!File.Exists(path)) return "Couldn't import " + Mods.FileName(path) + ": it isn't there any more.";
            OpenMainframe();
            mainframe.OpenPage("mods");
            mainframe.ImportMod(path);
            return mainframe.ModStatusText;
        }
        private string MoveMainframe(string which)
        {
            OpenMainframe();
            var all = Screens.All;
            var from = mainframe.Screens.ScreenFromWindow(mainframe) ?? ScreenHere();
            int at = PickScreen(all, from, which);
            if (at < 0) return all.Count < 2 ? "There's no other screen to go to." : "There's no screen like that to go to.";
            var area = all[at].WorkingArea;
            double scale = all[at].Scaling;
            mainframe.Position = new PixelPoint(area.X + Math.Max(0, (area.Width - (int)(mainframe.Width * scale)) / 2), area.Y + Math.Max(0, (area.Height - (int)(mainframe.Height * scale)) / 2));
            return "Moved the Mainframe.";
        }
        internal void MainframeRefresh()
        {
            frameProblem = null;
            if (Brain.Remote != null) { cloudRequests++; cloudListing = false; cloudModels = null; }
            RefreshBrains();
        }
        internal void MainframeUpdateCheck() { CheckUpdate(true); }
        internal UninstallPlan MainframeUninstallPlan(bool wipe) { return Uninstall.Live(wipe); }
        internal void MainframeUninstall(bool wipe)
        {
            if (Program.Smoke != null) return;
            if (Uninstall.Start(Uninstall.Live(wipe), Environment.ProcessId)) Quit();
            else Talk.Answer("(uninstall)", "I couldn't start the helper that removes me, so nothing changed. You can delete my app by hand.");
        }
        internal void MainframeSetupInput() { if (HyprlandDesktop.Current != null) { Talk.Answer("(input)", ComputerJobs.Available ? "Native compositor input is ready." : "The native compositor input helper is unavailable. Check the Linux package and compositor protocol support; no global input setup was applied."); return; } CopyFingersSetup(); }
        private bool CurrentServerModels()
        {
            Brain.GetServer(out string address, out string key);
            return frameModelServer == address && frameModelKey == key && frameModelProvider == EndpointIdOf(Saved.BrainProvider);
        }

        internal void MainframePickListedModel(string model)
        {
            if (Array.IndexOf(MainframeModels, model) >= 0) MainframePickModel(model);
        }

        internal void MainframePickModel(string model)
        {
            if (string.IsNullOrWhiteSpace(model) || Saved.NoAi) return;
            if (Brain.Provider != null)
            {
                if (model == Brain.Model || Array.IndexOf(MainframeModels, model) < 0) return;
                if (ClaudePlan) Saved.ClaudePlanModel = model;
                else Saved.PlanModel = model;
                SelectPlan(); Save(); NotifySettings(); return;
            }
            if (MainframeTier > 0 && Brain.Remote == null) return;
            if (Brain.Remote != null) PickCloud(model.Trim());
            else if (Brain.Server != null) PickServerModel(model.Trim());
            else PickBrain(model.Trim());
        }
        private string CloudProviderPick() { string picked = Speakers.Known(Saved.VoiceProvider); return picked == Speakers.Fish || picked == Speakers.OpenAi ? picked : Speakers.ElevenLabs; }
        internal static string CloudVoiceGuideUrl(string provider) { return provider == Speakers.Fish ? "https://fish.audio/app/api-keys" : provider == Speakers.OpenAi ? "https://platform.openai.com/api-keys" : "https://elevenlabs.io/app/settings/api-keys"; }
        internal void MainframeCloudVoicePick(string provider) { SetVoiceProvider(provider); SetSpeak(true); }
        internal void MainframeVoiceModePick(int mode)
        {
            if (mode == 0) SetSpeak(false);
            else { SetVoiceProvider(mode == 1 ? Speakers.Owned : mode == 2 ? Speakers.Local : mode == 4 ? Speakers.SystemVoice : CloudProviderPick()); SetSpeak(true); }
        }
        internal void MainframeForgetVoice() { ForgetVoice(); Save(); }
        internal void MainframeLoadVoices() { if (voices == null && Program.Smoke == null) ListVoices(); }
        internal void MainframeToggleHidden() { if (Away) ComeBack(); else HideAway(); }
        internal NativeMenu TrayMenu()
        {
            var menu = new NativeMenu();
            Action fill = () => { if (OperatingSystem.IsLinux() && Program.Smoke == null) InputReady(); Sync(); hideItem.Header = Away ? Lingo.Of("Show Capri") : Lingo.Of("Hide Capri"); FillMenu(menu, ContextMenu.Items); };
            fill(); menu.NeedsUpdate += (_, _) => fill(); return menu;
        }
        private void FillMenu(NativeMenu menu, System.Collections.IEnumerable source)
        {
            menu.Items.Clear();
            foreach (object value in source)
            {
                if (OperatingSystem.IsLinux() && ReferenceEquals(source, securityMenu.Items) && value is Control && !((Control)value).IsVisible) continue;
                var row = value as MenuItem;
                if (row == null) { menu.Items.Add(new NativeMenuItemSeparator()); continue; }
                var item = new NativeMenuItem(Lingo.Of(row.Header as string ?? "")) { IsEnabled = row.IsEnabled, IsChecked = row.IsChecked,
                    ToggleType = row.ToggleType,
                    ToolTip = ToolTip.GetTip(row) is string tip ? Lingo.Of(tip) : null };
                if (row.Items.Count > 0) { item.Menu = new NativeMenu(); FillMenu(item.Menu, row.Items); }
                item.Click += (_, _) => row.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
                menu.Items.Add(item);
            }
        }

        internal static bool ValidCloudKind(string kind)
        {
            return kind == "luna" || kind == "nvidia" || kind == "google" || kind == "openrouter" || kind == "openai" || kind == "anthropic" || kind == "deepseek" || kind == "xai" || kind == "opencode";
        }
        private string ProviderKeyFile(string kind) { return ValidCloudKind(kind) ? Path.Combine(Program.Smoke ?? folder, "brain-" + kind + "-key") : null; }
        internal string ReadProviderKey(string kind)
        {
            kind = (kind ?? "").Trim().ToLowerInvariant();
            if (!ValidCloudKind(kind)) return null;
            string key = ReadSecret(ProviderKeyFile(kind));
            if (key != null && Cloud.KindOf(key) == kind) return key;
            foreach (string legacy in new[] { TierKeyFile(1), TierKeyFile(2), BrainKeyFile })
            {
                key = ReadSecret(legacy);
                if (key != null && Cloud.KindOf(key) == kind) return key;
            }
            return null;
        }
        private void WriteProviderKey(string kind, string key)
        {
            string path = ProviderKeyFile(kind);
            if (path != null) WriteSecret(path, key, "brain key");
        }
        private void ClearLegacyCloudKeyIfKind(string path, string kind)
        {
            string existing = ReadSecret(path);
            if (existing != null && Cloud.KindOf(existing) == kind) WriteSecret(path, null, "brain key");
        }
        private int CloudTierFor(string kind, int tier)
        {
            if (!Cloud.MediumKind(kind)) return 2;
            if (kind == "nvidia" || kind == "luna") return 1;
            if (tier == 1 || tier == 2) return tier;
            return Brain.Remote?.Kind == kind && MainframeTier == 2 ? 2 : 1;
        }
        private static string CloudProviderModel(Settings saved, string kind, int tier)
        {
            string model = ProviderModel(saved, kind, tier);
            if (kind == "openrouter" && tier == 1 && model != null && !model.EndsWith(":free", StringComparison.Ordinal)) return null;
            return model;
        }
        private string TierKeyFile(int tier) { return Path.Combine(Program.Smoke ?? folder, tier == 1 ? "brain-free-key" : "brain-paid-key"); }
        private void KeepBrainTier()
        {
            if (Brain.Remote == null || Brain.Remote.Pass != null) return;
            int tier = MainframeTier;
            if (tier == 0) tier = Cloud.MediumKind(Brain.Remote.Kind) ? 1 : 2;
            WriteProviderKey(Brain.Remote.Kind, Brain.Remote.Key);
            WriteSecret(TierKeyFile(tier), Brain.Remote.Key, "brain key");
            if (tier == 1) Saved.FreeModel = Brain.Remote.Model;
            else Saved.PaidModel = Brain.Remote.Model;
            Saved.BrainProvider = Brain.Remote.Kind;
            RememberProviderModel(Saved, ProviderKind(Saved, Brain.Remote.Kind), Brain.Remote.Model, tier);
        }
        private void RestoreBrainTier()
        {
            Saved.MainframeSize = FrameSize(Saved.MainframeSize);
            Saved.MainframeColours = MainframeTheme.ClampLook(Saved.MainframeColours);
            MainframeTheme.UseLook(Saved.MainframeColours);
            Saved.MemorySize = Brain.MemorySize;
            Saved.ReplyLength = Brain.ReplyLength;
            if (!Saved.BrainTier.HasValue) Saved.BrainTier = Brain.Remote == null ? 0 : Cloud.MediumKind(Brain.Remote.Kind) ? 1 : 2;
            if (MainframeTier == 0) { Brain.Remote = null; Brain.Model = Brain.Server == null ? Saved.Model : Saved.ServerModel; }
            else if (Brain.Remote == null) Brain.Model = null;
            Brain.Off = Saved.NoAi;
            if (Saved.NoAi) { Brain.Remote = null; Brain.Model = null; }
        }
        internal void SetBrainTier(int tier)
        {
            CancelPointsRedeem();
            EndPointsPass(true, false);
            tier = Math.Clamp(tier, 0, 2);
            string savedCustom = Saved.BrainProvider;
            if (EndpointIdOf(savedCustom) == null || EndpointFor(Saved, EndpointIdOf(savedCustom)) == null) savedCustom = null;
            CancelAccountConnection();
            ++asking;
            if (MainframeTier == tier && Brain.Provider == null && !Saved.NoAi) return;
            // Picking any brain switches No AI off, like Windows.
            Saved.NoAi = false;
            Brain.Off = false;
            StopNativeListening();
            Brain.Provider?.Cancel();
            Brain.Provider = null;
            Saved.NativePlan = false;
            brainRequests++;
            cloudRequests++;
            frameProblem = null;
            KeepBrainTier();
            Brain.Cancel();
            Saved.BrainTier = tier;
            cloudModels = null;
            cloudListing = false;
            string key = tier == 0 ? null : ReadSecret(TierKeyFile(tier));
            string kind = Cloud.KindOf(key);
            string model = kind == null ? (tier == 1 ? Saved.FreeModel : Saved.PaidModel) : TierModel(Saved, kind, tier);
            ProviderEndpoint custom = null;
            if (tier == 0)
            {
                custom = savedCustom == null ? LegacyEndpointForServer() : EndpointFor(Saved, EndpointIdOf(savedCustom));
            }
            string customProvider = custom == null ? null : EndpointProviderId(custom.Id);
            Brain.Remote = key == null || kind == null ? null : new Cloud(key, model);
            if (Brain.Remote != null) WriteProviderKey(Brain.Remote.Kind, Brain.Remote.Key);
            if (customProvider != null)
            {
                string customAddress = Brain.ServerAddress(custom.Address);
                string customKey = ReadEndpointKey(custom.Id);
                Brain.SetServer(customAddress, EndpointKeySafe(customAddress, customKey) ? customKey : null);
                Saved.BrainProvider = customProvider;
                Brain.Model = ProviderModel(Saved, customProvider, 0);
            }
            else
            {
                Saved.BrainProvider = tier == 0 ? null : savedCustom ?? (Brain.Remote == null ? null : Brain.Remote.Kind);
                Brain.Model = Brain.Remote?.Model ?? (tier == 0 ? Brain.Server == null ? Saved.Model : Saved.ServerModel : null);
            }
            Saved.CloudModel = Brain.Remote?.Model;
            WriteSecret(BrainKeyFile, key, "brain key");
            Save();
            if (Program.Smoke == null)
            {
                if (Brain.Remote != null) ListCloud();
                else if (tier == 0) { RefreshBrains(); if (Brain.Model == null) FindBrain(); }
            }
        }
        // No AI on (Windows' OFF rung): she stays on their desktop with no brain at all, and their downloaded brain, keys and
        // ChatGPT plan stay where they are. Off: the brain they had before comes back, the way picking its tier does.
        internal void SetNoAi(bool on)
        {
            CancelPointsRedeem();
            EndPointsPass(true, false);
            CancelAccountConnection();
            if (Saved.NoAi == on) { NotifySettings(); return; }
            if (!on)
            {
                if (Saved.NativePlan && TerminalJobs.Supported)
                {
                    try { Brain.Off = false; SelectPlan(); Saved.NoAi = false; Save(); if (Program.Smoke == null) RefreshBrains(); return; }
                    catch (Exception error) { Saved.NativePlan = false; Brain.Log(Plans.Plan(Saved.PlanKind ?? "codex"), -1, error.Message); }
                }
                SetBrainTier(MainframeTier);
                return;
            }
            KeepBrainTier();
            pullStopped = true;
            StopNativeListening();
            ComputerJobs.Stop();
            Brain.Provider?.Cancel();
            Brain.Provider = null;
            Brain.Cancel();
            ++asking;
            Talk?.Dismiss(false);
            brainRequests++;
            cloudRequests++;
            localRequests++;
            frameProblem = null;
            Saved.NoAi = true;
            Brain.Off = true;
            Brain.Remote = null;
            Brain.Model = null;
            cloudModels = null;
            cloudListing = false;
            frameModels = Array.Empty<string>();
            Save();
            if (Program.Smoke == null) RefreshBrains();
            else ShowNoAi();
        }
        internal void SelectCloudProvider(string kind, int tier = -1)
        {
            kind = (kind ?? "").Trim().ToLowerInvariant();
            if (!ValidCloudKind(kind)) return;
            CancelPointsRedeem();
            EndPointsPass(true, false);
            int pickedTier = CloudTierFor(kind, tier);
            CancelAccountConnection();
            ++asking;
            if (!Saved.NoAi && Brain.Provider == null && Saved.BrainProvider == kind && MainframeTier == pickedTier && Brain.Remote?.Kind == kind) return;
            Saved.NoAi = false;
            Brain.Off = false;
            brainRequests++;
            cloudRequests++;
            frameProblem = null;
            KeepBrainTier();
            StopProviderWork();
            cloudModels = null;
            cloudListing = false;
            string key = ReadProviderKey(kind);
            string model = key == null ? null : CloudProviderModel(Saved, kind, pickedTier);
            Saved.BrainTier = pickedTier;
            Saved.BrainProvider = kind;
            if (key != null)
            {
                WriteProviderKey(kind, key);
                WriteSecret(TierKeyFile(pickedTier), key, "brain key");
                WriteSecret(BrainKeyFile, key, "brain key");
                Brain.Remote = new Cloud(key, model);
                Brain.Model = model;
                Saved.CloudModel = model;
                if (pickedTier == 1) Saved.FreeModel = model;
                else Saved.PaidModel = model;
            }
            else
            {
                Brain.Remote = null;
                Brain.Model = null;
                Saved.CloudModel = null;
                WriteSecret(BrainKeyFile, null, "brain key");
            }
            Save();
            NotifySettings();
            if (Program.Smoke == null && Brain.Remote != null) ListCloud();
        }
        internal void ConnectLuna()
        {
            SaveBrainKey(Brain.LunaKey, 1);
        }
        internal void SelectLocalBrain()
        {
            CancelPointsRedeem();
            EndPointsPass(true, false);
            CancelAccountConnection();
            ++asking;
            brainRequests++;
            cloudRequests++;
            localRequests++;
            frameProblem = null;
            KeepBrainTier();
            Saved.NoAi = false;
            Brain.Off = false;
            StopProviderWork();
            Brain.Remote = null;
            Brain.SetServer(null, null);
            Saved.BrainProvider = null;
            Saved.BrainServer = null;
            Saved.CloudModel = null;
            Saved.BrainTier = 0;
            cloudModels = null;
            cloudListing = false;
            WriteSecret(BrainKeyFile, null, "brain key");
            WriteServerPair(ServerPairFile, null, null);
            WriteSecret(ServerKeyFile, null, "provider key");
            Brain.Model = Saved.Model;
            Save();
            NotifySettings();
            if (Program.Smoke == null)
            {
                RefreshBrains();
                if (Brain.Model == null) FindBrain();
            }
        }
        internal void SelectPlanBrain(string kind = "codex")
        {
            if (kind != ClaudePlanBrain.Kind && (string.IsNullOrEmpty(Saved.PlanAccounts) || string.IsNullOrEmpty(Saved.PlanModel) || !File.Exists(Saved.PlanPython)))
                throw new BrainException("Configure the retained ChatGPT account and Python runtime before selecting ChatGPT plan.");
            CancelPointsRedeem();
            EndPointsPass(true, false);
            CancelAccountConnection();
            ++asking;
            brainRequests++;
            cloudRequests++;
            frameProblem = null;
            KeepBrainTier();
            Saved.NoAi = false;
            Brain.Off = false;
            ownedVoice?.Cancel();
            Saved.PlanKind = kind;
            SelectPlan();
            Brain.SetServer(null, null);
            Saved.BrainServer = null;
            Saved.BrainProvider = null;
            Saved.CloudModel = null;
            Saved.BrainTier = 0;
            cloudModels = null;
            cloudListing = false;
            WriteSecret(BrainKeyFile, null, "brain key");
            Save();
            NotifySettings();
        }
        internal void ForgetCloudProvider(string kind)
        {
            kind = (kind ?? "").Trim().ToLowerInvariant();
            if (!ValidCloudKind(kind)) return;
            CancelPointsRedeem();
            EndPointsPass(true, false);
            WriteProviderKey(kind, null);
            ClearLegacyCloudKeyIfKind(TierKeyFile(1), kind);
            ClearLegacyCloudKeyIfKind(TierKeyFile(2), kind);
            ClearLegacyCloudKeyIfKind(BrainKeyFile, kind);
            if (Brain.Remote == null || Brain.Remote.Kind != kind) return;
            ++asking;
            brainRequests++;
            cloudRequests++;
            cloudListing = false;
            cloudModels = null;
            frameProblem = null;
            StopProviderWork();
            Brain.Remote = null;
            Brain.Model = null;
            Saved.CloudModel = null;
            if (MainframeTier == 1) Saved.FreeModel = null;
            else if (MainframeTier == 2) Saved.PaidModel = null;
            Save();
            NotifySettings();
        }
        internal void MainframeForgetBrain()
        {
            CancelPointsRedeem();
            if (pointsShop != null && pointsShop.HasPass) { EndPointsPass(true, false); return; }
            int tier = MainframeTier;
            string activeKind = Brain.Remote?.Kind ?? (ValidCloudKind(Saved.BrainProvider) ? Saved.BrainProvider : null);
            if (activeKind != null)
            {
                WriteProviderKey(activeKind, null);
                ClearLegacyCloudKeyIfKind(TierKeyFile(tier), activeKind);
            }
            else WriteSecret(TierKeyFile(tier), null, "brain key");
            ForgetBrainKey();
            Saved.BrainTier = tier;
            Brain.Model = null;
            Save();
        }

        private sealed class PhoneKey
        {
            internal string Device, Id, Key;
            internal int Tier, Request;
            internal long Started;
            internal Func<bool> Current;
        }

        private PhoneKey phoneKey;
        private readonly Dictionary<string, Func<bool>> remoteBrains = new Dictionary<string, Func<bool>>(StringComparer.Ordinal);
        private string remoteBrainSent;
        private int remoteBrainVersion = -1;
        private bool remoteBrainQueued;
        private DispatcherTimer remoteBrainTimer;
        private readonly System.Diagnostics.Stopwatch remoteBrainClock = System.Diagnostics.Stopwatch.StartNew();
        private Action<string, RemoteJson.Map, Func<bool>> remoteBrainHeard;
        internal Func<string, bool, List<string>> BrainKeyCheck;
        internal Func<long> RemoteBrainNow;

        private long BrainTime { get { return RemoteBrainNow == null ? remoteBrainClock.ElapsedMilliseconds : RemoteBrainNow(); } }

        private Func<bool> RemoteBrainCurrent(RemoteLink link, int generation, Func<bool> session)
        {
            return delegate { return RemoteLinkCurrent(link, generation) && session(); };
        }

        private void RemoteBrainsOn(RemoteLink link, int generation)
        {
            remoteBrainHeard = delegate(string device, RemoteJson.Map message, Func<bool> session)
            {
                Func<bool> current = RemoteBrainCurrent(link, generation, session);
                Dispatcher.UIThread.Post(delegate
                {
                    lock (remoteGate)
                    {
                        if (!current()) return;
                        link.BrainDo(session, delegate { RemoteBrainAsk(device, message, current); });
                    }
                });
            };
            link.BrainRequested += remoteBrainHeard;
        }

        private void RemoteBrainsOff(RemoteLink link)
        {
            if (link != null) link.BrainRequested -= remoteBrainHeard;
            remoteBrainHeard = null;
            DropPhoneKey(null);
            remoteBrains.Clear();
            remoteBrainSent = null;
            remoteBrainVersion = -1;
            if (remoteBrainTimer != null) remoteBrainTimer.Stop();
        }

        private void BrainSend(string device, Func<bool> current, string json)
        {
            if (current()) remoteLink.SendBrain(device, json, current);
        }

        private void BrainKeyNote(string device, Func<bool> current, string id, string state, string text, string key)
        {
            BrainSend(device, current, RemoteBrainKeys.Note(id, state, RemoteTurn.Out(BrainKeyText(text, key), 200), key));
        }

        private static string BrainKeyText(string text, string key) { return RemoteBrainKeys.Hide(RemoteBrainKeys.Hide(text, key), Cloud.IsCode(key) ? key.ToUpperInvariant() : null); }

        private void RemoteBrainAsk(string device, RemoteJson.Map message, Func<bool> current)
        {
            string re;
            RemoteBrainKeys.Ask ask = RemoteBrainKeys.Read(device, message, out re);
            if (ask == null) { BrainSend(device, current, RemoteMessages.Error("bad-message", re)); return; }
            remoteBrains[device] = current;
            RemoteBrainTick();
            if (ask.Type == "brain.get") { BrainSend(device, current, RemoteBrainState()); return; }
            if (ask.Type == "brain.use")
            {
                bool changed = ask.Tier != MainframeTier || Brain.Provider != null;
                SetBrainTier(ask.Tier);
                if (!changed) BrainSend(device, current, RemoteBrainState());
                return;
            }
            if (phoneKey != null || pcPending > 0) { BrainKeyNote(device, current, ask.Id, "failed", RemoteBrainKeys.StillChecking, ask.Key); return; }
            string key = ask.Key;
            string kind = Cloud.KindOf(key);
            string problem = Plans.Is(kind) ? RemoteBrainKeys.PlanHere : kind != null && ask.Tier == 1 && !Cloud.MediumKind(kind) ? RemoteBrainKeys.PaidNote : null;
            if (problem != null) { BrainKeyNote(device, current, ask.Id, "failed", problem, key); return; }
            PhoneKey asked = new PhoneKey { Device = device, Id = ask.Id, Key = key, Tier = ask.Tier, Current = current, Started = BrainTime };
            phoneKey = asked;
            SaveBrainKey(key, ask.Tier, asked);
            if (phoneKey != asked) return;
            BrainKeyNote(device, current, ask.Id, "checking", RemoteBrainKeys.Checking, key);
            if (remoteBrainTimer == null)
            {
                remoteBrainTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
                remoteBrainTimer.Tick += delegate { RemoteBrainTick(); };
            }
            remoteBrainTimer.Start();
        }

        private void DropPhoneKey(string problem)
        {
            PhoneKey asked = phoneKey;
            if (asked == null) return;
            phoneKey = null;
            if (asked.Request == brainRequests) brainRequests++;
            if (remoteBrainTimer != null) remoteBrainTimer.Stop();
            if (problem != null) BrainKeyNote(asked.Device, asked.Current, asked.Id, "failed", problem, asked.Key);
        }

        private void RemoteBrainTakenOver() { lock (remoteGate) DropPhoneKey(RemoteBrainKeys.TakenOver); }

        private void RemoteBrainTick()
        {
            lock (remoteGate)
            {
                PhoneKey asked = phoneKey;
                if (asked == null) return;
                if (!asked.Current()) DropPhoneKey(null);
                else if (asked.Request != brainRequests) DropPhoneKey(RemoteBrainKeys.TakenOver);
                else if (BrainTime - asked.Started > 90000) DropPhoneKey(RemoteBrainKeys.TooSlow);
            }
        }

        private string RemoteBrainProvider()
        {
            if (Saved.NoAi) return null;
            if (Brain.Provider != null) return ClaudePlan ? ClaudePlanBrain.ProviderId : "chatgpt-plan";
            if (Brain.Remote != null) return Brain.Remote.Kind;
            if (MainframeTier > 0) return null;
            if (EndpointIdOf(Saved.BrainProvider) != null) return Saved.BrainProvider;
            if (Brain.Server != null) return "server";
            return null;
        }

        private string RemoteBrainState()
        {
            string medium = ReadSecret(TierKeyFile(1)), max = ReadSecret(TierKeyFile(2));
            Func<string, string> clean = delegate(string text)
            {
                text = BrainKeyText(BrainKeyText(text, medium), max);
                text = BrainKeyText(text, MainframeBrainKey);
                if (phoneKey != null) text = BrainKeyText(text, phoneKey.Key);
                return RemoteTurn.Out(text, 200);
            };
            return RemoteBrainKeys.State(MainframeTier, clean(MainframeBrainName), clean(BrainNote(true)), medium != null, max != null, clean(RemoteBrainProvider()), clean(Brain.Model));
        }

        private void RemoteBrainsChanged()
        {
            lock (remoteGate)
            {
                RemoteBrainTick();
                if (remoteBrainQueued || remoteBrains.Count == 0) return;
                remoteBrainQueued = true;
            }
            Dispatcher.UIThread.Post(delegate
            {
                lock (remoteGate)
                {
                    remoteBrainQueued = false;
                    foreach (string device in new List<string>(remoteBrains.Keys)) if (!remoteBrains[device]()) remoteBrains.Remove(device);
                    if (remoteBrains.Count == 0) return;
                    string state = RemoteBrainState();
                    if (state == remoteBrainSent && remoteBrainVersion == brainRequests) return;
                    remoteBrainSent = state;
                    remoteBrainVersion = brainRequests;
                    foreach (KeyValuePair<string, Func<bool>> watch in remoteBrains) BrainSend(watch.Key, watch.Value, state);
                }
            });
        }

        private void RemoteKeyNotice(PhoneKey asked)
        {
            string phone = "A phone";
            foreach (RemoteDevice device in remoteLink.Devices()) if (device.Id == asked.Device) phone = device.Name;
            string words = BrainKeyText(RemoteBrainKeys.Notice(phone, asked.Tier), asked.Key);
            remoteNote = words;
            NotifySettings();
            Talk.Notice("(Capri Remote)", words);
        }
    }
}
