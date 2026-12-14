using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.Serialization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember] internal bool ExploreAway;
        [DataMember] internal int ExploreAfter;
    }

    internal sealed class ExplorePage
    {
        internal string Address, AppId, Title;
        internal int X, Y, Width, Height, Fullscreen;
    }

    internal sealed partial class Pet
    {
        internal const double ExploreFor = 1800;
        private static readonly Regex Browsers = new Regex(@"^(firefox|librewolf|waterfox|floorp|zen|zen-browser|chromium|google-chrome|chrome|brave-browser|brave|vivaldi|vivaldi-stable|opera|microsoft-edge|thorium|helium|epiphany|org\.gnome\.epiphany|falkon|qutebrowser)$", RegexOptions.IgnoreCase);
        private DispatcherTimer exploreTimer;
        private bool exploring, exploreBusy, exploreTired;
        private double exploreAt, exploreBegan;
        private string exploreWindow;
        private IDisposable exploreHold;
        private double exploreOwnAt = double.NegativeInfinity;

        internal bool ExploreAway { get { return Saved.ExploreAway; } }

        internal int ExploreAfter { get { return Saved.ExploreAfter > 0 ? Saved.ExploreAfter : 300; } }

        internal bool Exploring { get { return exploring; } }

        private void SetUpExplore()
        {
            AddCrossSetting("explore_away", "explore_after");
            if (Program.Smoke != null) return;
            exploreTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            exploreTimer.Tick += delegate { Program.Guard(CheckExplore); };
            exploreTimer.Start();
        }

        internal void SetExploreAway(bool on)
        {
            Saved.ExploreAway = on;
            if (!on) StopExplore();
            Save();
        }

        internal void SetExploreAfter(int seconds)
        {
            if (seconds > 0) Saved.ExploreAfter = seconds;
            Saved.ExploreAway = seconds > 0;
            if (seconds <= 0) StopExplore();
            Save();
        }

        internal static bool ExploreAllowed(ExplorePage page)
        {
            return page != null && page.Fullscreen == 0 && page.Width >= 320 && page.Height >= 240 && Browsers.IsMatch(page.AppId ?? "");
        }

        internal static ExplorePage ReadPage(string json)
        {
            try
            {
                using JsonDocument active = JsonDocument.Parse(json);
                JsonElement row = active.RootElement;
                if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty("address", out JsonElement address)) return null;
                JsonElement at = row.GetProperty("at"), size = row.GetProperty("size");
                return new ExplorePage
                {
                    Address = address.GetString(), AppId = row.TryGetProperty("class", out JsonElement app) ? app.GetString() : "", Title = row.TryGetProperty("title", out JsonElement title) ? title.GetString() : "",
                    X = at[0].GetInt32(), Y = at[1].GetInt32(), Width = size[0].GetInt32(), Height = size[1].GetInt32(),
                    Fullscreen = row.TryGetProperty("fullscreen", out JsonElement full) && full.ValueKind == JsonValueKind.Number ? full.GetInt32() : 0
                };
            }
            catch (Exception error) when (error is JsonException || error is InvalidOperationException || error is FormatException || error is IndexOutOfRangeException || error is System.Collections.Generic.KeyNotFoundException) { return null; }
        }

        private bool ExploreFree()
        {
            return Saved.ExploreAway && !away && !quitting && !dragging && !pressed && !riding && !Listening && !JobActive && !Talk.Typing && holoCall == null && !Hushed && !fullScreenNow && ExploreHands;
        }

        private bool ExploreHands
        {
            get { return HyprlandDesktop.Current != null ? ArchInput.Available : Desk is IDeskHands && (Desk is X11Desk || Fingers.Problem == null); }
        }

        private ExplorePage FrontPage()
        {
            HyprlandDesktop hyprland = HyprlandDesktop.Current;
            if (hyprland == null) return DeskHands.Page(DeskHands.Front(Desk));
            try { return ReadPage(hyprland.Query("j/activewindow")); }
            catch (Exception error) when (error is InvalidOperationException || error is System.IO.IOException || error is OperationCanceledException) { return null; }
        }

        private void CheckExplore()
        {
            if (!Saved.ExploreAway) { StopExplore(); return; }
            double quiet = Idle();
            double now = Now;
            if (exploring && quiet >= 0 && quiet < ExploreAfter && quiet >= now - exploreOwnAt - 1.5) quiet = ExploreAfter;
            if (quiet >= 0 && quiet < ExploreAfter) exploreTired = false;
            if (exploring && now - exploreBegan >= ExploreFor) exploreTired = true;
            if (exploreTired || quiet < ExploreAfter || !ExploreFree()) { StopExplore(); return; }
            if (exploreBusy || now < exploreAt) return;
            exploreAt = now + 4 + random.NextDouble() * 5;
            ExplorePage page = FrontPage();
            if (!ExploreAllowed(page) || exploring && page.Address != exploreWindow) { StopExplore(); return; }
            int x = page.X + page.Width / 4 + random.Next(Math.Max(1, page.Width / 2)), y = page.Y + page.Height / 4 + random.Next(Math.Max(1, page.Height / 2));
            if (!exploring)
            {
                exploring = true;
                exploreBegan = now;
                exploreWindow = page.Address;
                exploreHold = InControl.Hold();
            }
            HerPointer.Point(new PixelPoint(x, y));
            if (!HerPointer.IsVisible) { HerPointer.Show(); Look.OnTopAgain(HerPointer); }
            int amount = 180 + random.Next(240);
            if (HyprlandDesktop.Current == null && Desk is X11Desk)
            {
                bool moved = DeskHands.Pointer(Desk, new PixelPoint(x, y)) && Wheel(Desk, Math.Max(1, amount / 60));
                exploreOwnAt = Now;
                if (!moved) StopExplore();
                return;
            }
            exploreBusy = true;
            Task.Run(delegate
            {
                bool moved = false;
                try
                {
                    HyprlandDesktop hyprland = HyprlandDesktop.Current;
                    if (hyprland != null && hyprland.MovePointer(x, y))
                    {
                        WaylandIdle.Own();
                        moved = Scroll(amount);
                    }
                    else if (hyprland == null && DeskHands.Pointer(Desk, new PixelPoint(x, y))) moved = Wheel(Desk, Math.Max(1, amount / 60));
                }
                catch (Exception) { }
                Dispatcher.UIThread.Post(delegate { exploreBusy = false; exploreOwnAt = Now; if (!moved) StopExplore(); });
            });
        }

        private static bool Scroll(int amount)
        {
            try
            {
                using Process helper = Process.Start(ComputerProcess.Start(ArchInput.Helper, new[] { "scroll" }));
                if (helper == null) return false;
                helper.StandardError.ReadToEndAsync();
                byte[] bytes = Encoding.ASCII.GetBytes(amount.ToString());
                helper.StandardInput.BaseStream.Write(Encoding.ASCII.GetBytes(bytes.Length + "\n"));
                helper.StandardInput.BaseStream.Write(bytes);
                helper.StandardInput.BaseStream.Flush();
                var ready = helper.StandardOutput.ReadLineAsync();
                if (!ready.Wait(3000) || ready.Result != "READY") { helper.Kill(true); return false; }
                WaylandIdle.Own();
                helper.StandardInput.Write("G");
                helper.StandardInput.Flush();
                if (!helper.WaitForExit(5000)) { helper.Kill(true); return false; }
                WaylandIdle.Own();
                return helper.ExitCode == 0;
            }
            catch (Exception) { return false; }
        }

        private static bool Wheel(Desk desk, int notches)
        {
            if (desk is X11Desk x11) return x11.Wheel(notches);
            try { Fingers.Scroll(notches); return true; }
            catch (Exception error) when (error is InvalidOperationException || error is OperationCanceledException || error is System.IO.IOException) { return false; }
        }

        private void StopExplore()
        {
            if (!exploring && !exploreBusy) return;
            exploring = false;
            exploreWindow = null;
            if (exploreHold != null) { exploreHold.Dispose(); exploreHold = null; }
            if (herPointer != null && herPointer.IsVisible && !JobActive) herPointer.Park();
        }

        internal void ExploreChecks(List<string> checks)
        {
            ExplorePage firefox = ReadPage("{\"address\":\"0x1\",\"class\":\"firefox\",\"title\":\"News\",\"at\":[0,0],\"size\":[1200,900],\"fullscreen\":0}");
            ExplorePage kitty = ReadPage("{\"address\":\"0x2\",\"class\":\"kitty\",\"title\":\"zsh\",\"at\":[0,0],\"size\":[1200,900],\"fullscreen\":0}");
            ExplorePage video = ReadPage("{\"address\":\"0x3\",\"class\":\"firefox\",\"title\":\"Film\",\"at\":[0,0],\"size\":[1920,1080],\"fullscreen\":2}");
            if (!ExploreAllowed(firefox) || ExploreAllowed(kitty) || ExploreAllowed(video) || ReadPage("[]") != null) throw new Exception("Explore picked the wrong windows.");
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            WaylandIdle.Heard("ready", start);
            WaylandIdle.Heard("idle", start);
            WaylandIdle.Own();
            WaylandIdle.Heard("resumed", System.Diagnostics.Stopwatch.GetTimestamp());
            bool before = Saved.ExploreAway;
            SetExploreAfter(120);
            if (!Saved.ExploreAway || ExploreAfter != 120 || LevelOf("explore_after") != 2) throw new Exception("Explore after didn't save.");
            SetExploreAway(before);
            checks.Add("PASS explore while away on Linux: only a browser page in front, never a terminal or full screen, her own scrolls don't count as you coming back, and Explore after saves");
        }
    }
}
