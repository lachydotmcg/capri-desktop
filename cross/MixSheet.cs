using System;
using System.Collections.Generic;
using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        internal MixSheet Mix { get; private set; }

        internal void OpenMix()
        {
            if (Mix != null) { Mix.Sync(); Mix.WindowState = WindowState.Normal; Mix.Activate(); return; }
            Mix = new MixSheet(pet);
            Mix.Closed += delegate { Mix = null; };
            ShowSheet(Mix);
        }
    }

    internal sealed class MixSheet : MainframeWindow
    {
        internal const int Wide = 600, Tall = 490;
        internal const string Off = "Off. Turn on Her voice in your mic above.";
        internal const string Far = "Capri-Mic";
        internal static Func<string> Listening = delegate { return Music.Run("pactl", new[] { "-f", "json", "list", "source-outputs" }); };
        internal static Func<string> SourceIndex = delegate { return Music.Run("pactl", new[] { "-f", "json", "list", "sources" }); };
        private readonly Pet pet;
        private readonly NeonSwitch onOff;
        private readonly NeonCaption input, output, state, callHead, pickStep, live, elsewhere, note;
        private readonly NeonCaption[] steps = new NeonCaption[5];
        private readonly Avalonia.Threading.DispatcherTimer ticks = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private bool syncing;

        internal MixSheet(Pet owner) : base("Her voice in your mic")
        {
            pet = owner;
            Steered = true;
            FitsScreen = true;
            ShowInTaskbar = false;
            double zoom = Pet.FrameSize(pet.Saved.MainframeSize) == 0 ? 1 : pet.Saved.MainframeSize / 100.0;
            Put(Page, new NeonCaption { Text = "VOICE IN YOUR MIC >", Ink = MainframeTheme.Rose, Size = 20, Bold = true, Display = true }, 24, 15, 400, 29);
            NeonButton shut = Put(Page, new NeonButton { Glyph = 2 }, Wide - 54, 20, 26, 22, "Close");
            shut.Click += delegate { Close(); };
            note = Line("", 28, 52, MainframeTheme.Faint, 34.0 / 3);
            onOff = Put(Page, new NeonSwitch { Text = "Her voice in your mic", Switch = 96 }, 28, 78, Wide - 56, 22, "Her voice in your mic");
            onOff.IsCheckedChanged += delegate { if (!syncing) Program.Guard(delegate { pet.GlassToggleVoiceInMic(); Sync(); }); };
            Line("Input", 28, 115, MainframeTheme.Rose);
            input = Line("", 120, 115, MainframeTheme.White);
            AutomationProperties.SetName(input, "Input: the mic that goes in with her voice");
            Line("Output", 28, 143, MainframeTheme.Rose);
            output = Line(Far, 120, 143, MainframeTheme.White);
            AutomationProperties.SetName(output, "Output: the virtual mic she plays into, which your call app hears");
            state = Line("", 28, 174, MainframeTheme.Faint);
            callHead = Line("", 28, 208, MainframeTheme.White, 15, true);
            steps[0] = Line("", 28, 240, MainframeTheme.White);
            pickStep = Line("", 28, 266, MainframeTheme.White);
            for (int i = 1; i < steps.Length; i++) steps[i] = Line("", 28, 266 + 26 * i, MainframeTheme.White);
            live = Line("", 28, 404, MainframeTheme.Faint);
            elsewhere = Line("Roblox or any other app: pick " + Far + " as its mic.", 28, 438, MainframeTheme.Faint);
            ticks.Tick += delegate { Program.Guard(Sync); };
            Opened += delegate { Fit(Wide, Tall, zoom); ticks.Start(); };
            Closed += delegate { ticks.Stop(); };
            Sync();
            Fit(Wide, Tall, zoom);
        }

        private NeonCaption Line(string text, int x, int y, IBrush ink, double size = MainframeTheme.Size, bool bold = false)
        {
            return Put(Page, new NeonCaption { Text = text, Ink = ink, Size = size, Bold = bold, Ellipsis = true }, x, y, Wide - x - 28, 22);
        }

        private static void Retext(NeonCaption caption, string text, IBrush ink = null)
        {
            caption.Text = text;
            if (ink != null) caption.Ink = ink;
            caption.InvalidateVisual();
        }

        internal static List<string> Hearing(string outputs, string sources)
        {
            List<string> apps = new List<string>();
            try
            {
                int ours = -1;
                using (JsonDocument parsed = JsonDocument.Parse(sources ?? "[]"))
                    foreach (JsonElement source in parsed.RootElement.EnumerateArray())
                        if (source.TryGetProperty("name", out JsonElement name) && name.GetString() == PulseMix.Source && source.TryGetProperty("index", out JsonElement index)) ours = index.GetInt32();
                if (ours < 0) return apps;
                using (JsonDocument parsed = JsonDocument.Parse(outputs ?? "[]"))
                    foreach (JsonElement output in parsed.RootElement.EnumerateArray())
                    {
                        if (!output.TryGetProperty("source", out JsonElement source) || source.ValueKind != JsonValueKind.Number || source.GetInt32() != ours) continue;
                        if (!output.TryGetProperty("properties", out JsonElement properties) || !properties.TryGetProperty("application.process.binary", out JsonElement binary)) continue;
                        string app = AppName(binary.GetString());
                        if (!string.IsNullOrEmpty(app) && !apps.Contains(app)) apps.Add(app);
                    }
            }
            catch (JsonException) { }
            catch (InvalidOperationException) { }
            return apps;
        }

        internal static string AppName(string process)
        {
            string name = (process ?? "").ToLowerInvariant();
            foreach (CallApp app in CallApps.All) if (app.Has(process)) return app.Name;
            if (name.StartsWith("discord", StringComparison.Ordinal)) return "Discord";
            if (name.StartsWith("roblox", StringComparison.Ordinal) || name == "sober") return "Roblox";
            if (name == "obs") return "OBS";
            return process;
        }

        internal void Sync()
        {
            CallApp app = CallApps.Current;
            bool isDiscord = app.Name == "Discord", on = pet.Saved.VoiceInMic && PulseMix.On;
            Retext(callHead, "IN " + app.Caption + " >");
            string[] lines = isDiscord ? new[] {
                "1   User Settings (the cog by your name) > Voice & Video",
                "3   Output Device: your headphones, like before", "4   Echo Cancellation: Off",
                "5   Noise Suppression: None. Both can cut her voice after the first line.",
                "6   Mic Test > Let's Check: you'll hear you, and her as she talks"
            } : new[] {
                "1   Open the call or meeting's audio settings",
                "3   Speaker: your headphones, like before", "4   If her voice cuts off, turn off noise filtering",
                "5   Try a mic test in your call app",
                "6   Join the call and check they hear both of you"
            };
            for (int i = 0; i < steps.Length; i++) Retext(steps[i], lines[i]);
            Retext(pickStep, (isDiscord ? "2   Input Device: " : "2   Microphone: ") + Far);
            syncing = true;
            onOff.Checked = on;
            syncing = false;
            Retext(note, "Your mic and her voice go into one virtual mic, and " + app.Name + " hears that.");
            Retext(input, PulseMix.CallMic() ?? "No mic found");
            Retext(state, on ? "On: your mic and her voice are going in." : Off, on ? MainframeTheme.Cyan : MainframeTheme.Hot);
            List<string> hearing = on ? Hearing(Listening(), SourceIndex()) : new List<string>();
            bool heard = hearing.Contains(app.Name);
            string apps = string.Join(", ", hearing.ToArray()), verb = hearing.Count > 1 ? " hear" : " hears";
            Retext(live, !on ? "" : heard ? apps + verb + " it now." : hearing.Count > 0 ? apps + verb + " it now. " + app.Name + " doesn't yet." : "No app is listening to " + Far + " yet.", heard ? MainframeTheme.Cyan : MainframeTheme.Faint);
        }

        internal string Showing { get { return state.Text + " | " + live.Text; } }
    }
}
