using System;
using System.Collections.Generic;
using System.IO;

namespace CapriDesktop
{
    internal class AnimationStrip<TFrame>
    {
        internal string Title;
        internal bool Left;
        internal int OwnCount, OwnFps, Wide, High, Fps;
        internal bool Fixed;
        internal List<TFrame> Frames;
        internal bool Changed, Retimed;
        internal string From;
        internal bool Move, Loop, OwnLoop;
        internal string MoveStrip;

        internal string File { get { return Move && MoveStrip != null ? MoveStrip : Title + (Left ? "_flipped" : "") + ".png"; } }
        internal string Shown { get { return Move ? Title + " (move)" : Title + (Left ? " (facing left)" : ""); } }
        internal int Count { get { return Frames == null ? OwnCount : Frames.Count; } }
        internal int Most { get { return Fixed ? OwnCount : Math.Min(Mods.MostFrames, Mods.WidestStrip / Math.Max(1, Wide)); } }
    }

    internal sealed class AnimationClip
    {
        internal string Title;
        internal int OwnCount;
        internal double OwnFps;
    }

    internal sealed class AnimationFrameState
    {
        internal int Frame;
        internal int Count;
        internal string NameText;
        internal string AboutText;
        internal bool LoopsVisible;
        internal bool LoopsPicked;
        internal string OwnText;
        internal string OwnAccessibleName;
        internal string AtText;
        internal string PreviewAccessibleName;
        internal bool CanDuplicateOrAdd;
        internal bool CanRemove;
        internal bool CanEarlier;
        internal bool CanLater;
        internal bool CanSlower;
        internal bool CanFaster;
        internal int IntervalMs;
    }

    internal static class AnimationsShared
    {
        internal static string EditFolder { get { return Path.Combine(Path.GetTempPath(), "capri-animations"); } }

        internal static int MoveFrames(int width, int height, int cellWide, int cellHigh)
        {
            if (cellWide <= 0 || height != cellHigh || width > Mods.WidestStrip || width % cellWide != 0) return 0;
            int frames = width / cellWide;
            return frames >= 1 && frames <= Mods.MostFrames ? frames : 0;
        }

        internal static void Discover<TStrip, TFrame>(
            List<TStrip> strips,
            IEnumerable<AnimationClip> clips,
            Mod outfit,
            string baseFolder,
            int cellWide,
            int cellHigh,
            Func<string, Stream> openSprite,
            Func<string, bool> hasArt,
            Func<int, int, int> moveFrames = null) where TStrip : AnimationStrip<TFrame>, new()
        {
            ModFrames[] baseRates = outfit == null || outfit.File == null ? null : outfit.File.Frames;
            HashSet<string> seen = new HashSet<string>();
            if (clips != null)
            {
                foreach (AnimationClip clip in clips)
                {
                    if (clip == null) continue;
                    string title = clip.Title;
                    if (title == null || !seen.Add(title)) continue;
                    int wide, high;
                    using (Stream own = openSprite("Capri.Sprite." + title + ".png"))
                        if (!Mods.PngSize(own, out wide, out high)) continue;
                    foreach (bool left in new[] { false, true })
                    {
                        if (left && !hasArt("Capri.Sprite." + title + "_flipped.png")) continue;
                        TStrip strip = new TStrip();
                        strip.Title = title;
                        strip.Left = left;
                        strip.OwnCount = clip.OwnCount;
                        strip.OwnFps = Math.Max(1, (int)Math.Round(clip.OwnFps));
                        strip.Wide = wide / Math.Max(1, clip.OwnCount);
                        strip.High = high;
                        strip.Fixed = Array.IndexOf(Mods.FixedFrames, title) >= 0;
                        strip.Fps = RateIn(baseRates, title, strip.OwnFps);
                        strips.Add(strip);
                    }
                }
            }
            strips.Sort(delegate(TStrip one, TStrip other)
            {
                int order = string.CompareOrdinal(one.Title, other.Title);
                return order != 0 ? order : one.Left.CompareTo(other.Left);
            });
            if (outfit == null || outfit.File == null || outfit.File.Moves == null || baseFolder == null) return;
            foreach (ModMove move in outfit.File.Moves)
            {
                if (move == null || string.IsNullOrEmpty(move.Strip)) continue;
                int wide = 0, high = 0;
                try
                {
                    using (FileStream reading = new FileStream(Path.Combine(baseFolder, move.Strip), FileMode.Open, FileAccess.Read))
                        if (!Mods.PngSize(reading, out wide, out high)) continue;
                }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                int frames = moveFrames != null ? moveFrames(wide, high) : Mods.MoveFrames(wide, high);
                if (frames > 0)
                {
                    TStrip added = new TStrip();
                    added.Title = move.Name;
                    added.Move = true;
                    added.Loop = move.Loop;
                    added.OwnLoop = move.Loop;
                    added.MoveStrip = move.Strip;
                    added.OwnCount = frames;
                    added.OwnFps = move.Fps;
                    added.Fps = move.Fps;
                    added.Wide = cellWide;
                    added.High = cellHigh;
                    strips.Add(added);
                }
            }
        }

        internal static int RateIn(ModFrames[] baseRates, string title, int own)
        {
            if (baseRates != null) foreach (ModFrames rate in baseRates) if (rate != null && rate.Strip == title) return rate.Fps;
            return own;
        }

        internal static string MoveTrouble<TStrip, TFrame>(List<TStrip> strips, string name) where TStrip : AnimationStrip<TFrame>
        {
            string trouble = Mods.MoveNameTrouble(name);
            if (trouble != null) return trouble;
            foreach (TStrip strip in strips) if (strip.Title == name) return "There's already a move called " + name + ". Pick another name.";
            int moves = 0;
            foreach (TStrip strip in strips) if (strip.Move) moves++;
            if (moves >= Mods.MostMoves) return "A skin can add up to " + Mods.MostMoves + " moves.";
            return null;
        }

        internal static TStrip AddMove<TStrip, TFrame>(List<TStrip> strips, string name, List<TFrame> frames, int fps, bool loop, int cellWide, int cellHigh) where TStrip : AnimationStrip<TFrame>, new()
        {
            TStrip made = new TStrip();
            made.Title = name;
            made.Move = true;
            made.Loop = loop;
            made.OwnLoop = loop;
            made.OwnCount = frames.Count;
            made.OwnFps = fps;
            made.Fps = fps;
            made.Wide = cellWide;
            made.High = cellHigh;
            made.Frames = frames;
            made.Changed = true;
            made.From = "your pictures";
            strips.Add(made);
            return made;
        }

        internal static bool Dirty<TStrip, TFrame>(bool movesDropped, List<TStrip> strips) where TStrip : AnimationStrip<TFrame>
        {
            if (movesDropped) return true;
            foreach (TStrip strip in strips) if (strip.Changed || strip.Retimed) return true;
            return false;
        }

        internal static string Fits<TFrame>(AnimationStrip<TFrame> strip, int count)
        {
            if (strip.Fixed && count != strip.OwnCount) return strip.Shown + " keeps her " + strip.OwnCount + " cells.";
            if (count < 1) return strip.Shown + " needs at least one frame.";
            if (count > strip.Most) return strip.Shown + " can have up to " + strip.Most + " frames.";
            return null;
        }

        internal static string RawFile<TFrame>(AnimationStrip<TFrame> strip, string baseFolder)
        {
            if (baseFolder == null) return null;
            string file = Path.Combine(baseFolder, strip.File);
            if (strip.Left && !File.Exists(file))
            {
                string fallback = Path.Combine(baseFolder, strip.Title + ".png");
                if (File.Exists(fallback)) file = fallback;
            }
            return File.Exists(file) ? file : null;
        }

        internal static void ResetState<TFrame>(AnimationStrip<TFrame> strip, string baseFolder, ModFrames[] baseRates, bool own)
        {
            strip.Changed = own && baseFolder != null && File.Exists(Path.Combine(baseFolder, strip.File));
            strip.Retimed = false;
            strip.Fps = own ? strip.OwnFps : RateIn(baseRates, strip.Title, strip.OwnFps);
            strip.Loop = strip.OwnLoop;
        }

        internal static string StripMisfit<TFrame>(AnimationStrip<TFrame> strip, string file, int wide, int high)
        {
            return Path.GetFileName(file) + " is " + wide + " x " + high + ". Each frame of " + strip.Shown + " is " + strip.Wide + " x " + strip.High + ", and a strip is frames side by side.";
        }

        internal static Dictionary<string, byte[]> Pack<TStrip, TFrame>(
            List<TStrip> strips,
            string baseFolder,
            ModFrames[] baseRates,
            Func<List<TFrame>, int, int, byte[]> encode,
            Func<string, bool> hasArt,
            out ModFrames[] rates,
            out ModMove[] moves) where TStrip : AnimationStrip<TFrame>
        {
            List<ModMove> moving = new List<ModMove>();
            Dictionary<string, byte[]> files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            if (baseFolder != null && Directory.Exists(baseFolder))
                foreach (string file in Directory.GetFiles(baseFolder, "*.png")) files[Path.GetFileName(file)] = File.ReadAllBytes(file);
            Dictionary<string, int> speeds = new Dictionary<string, int>(StringComparer.Ordinal);
            if (baseRates != null) foreach (ModFrames rate in baseRates) if (rate != null && rate.Strip != null) speeds[rate.Strip] = rate.Fps;
            foreach (TStrip strip in strips)
            {
                if (strip.Changed && strip.Frames != null) files[strip.File] = encode(strip.Frames, strip.Wide, strip.High);
                if (strip.Move)
                {
                    moving.Add(new ModMove { Name = strip.Title, Strip = strip.File, Fps = strip.Fps, Loop = strip.Loop });
                    continue;
                }
                if (strip.Retimed && !strip.Left)
                {
                    if (strip.Fps == strip.OwnFps) speeds.Remove(strip.Title);
                    else speeds[strip.Title] = strip.Fps;
                }
            }
            List<ModFrames> made = new List<ModFrames>();
            foreach (KeyValuePair<string, int> speed in speeds) made.Add(new ModFrames { Strip = speed.Key, Fps = speed.Value });
            rates = made.Count == 0 ? null : made.ToArray();
            HashSet<string> kept = new HashSet<string>(moving.ConvertAll(move => move.Strip));
            foreach (string name in new List<string>(files.Keys))
                if (!kept.Contains(name) && !hasArt("Capri.Sprite." + name)) files.Remove(name);
            moves = moving.Count == 0 ? null : moving.ToArray();
            return files;
        }

        internal static AnimationFrameState ShowFrame<TFrame>(AnimationStrip<TFrame> strip, int frame)
        {
            int count = strip.Count;
            int clamped = count == 0 ? 0 : Math.Max(0, Math.Min(frame, count - 1));
            AnimationFrameState state = new AnimationFrameState();
            state.Frame = clamped;
            state.Count = count;
            state.NameText = strip.Shown + (strip.Changed || strip.Retimed ? "  *" : "");
            state.AboutText = strip.Move
                ? count + " frames at " + strip.Fps + " fps, " + strip.Wide + " x " + strip.High + " each. " + (strip.Loop ? "It loops until you tell her to stop." : "It plays once, then she's back to her idle.")
                : count + " frames at " + strip.Fps + " fps, " + strip.Wide + " x " + strip.High + " each, from " + (strip.From ?? "her own art") + (strip.Fixed ? ". Her mouth shapes and drawings keep their cells." : strip.Left ? ". Leave it out and she mirrors facing right." : ".");
            state.LoopsVisible = strip.Move;
            state.LoopsPicked = strip.Move && strip.Loop;
            state.OwnText = strip.Move ? "Remove move" : "Her own";
            state.OwnAccessibleName = strip.Move ? "Take this move out of the skin" : "Go back to her own art for this strip";
            state.AtText = "Frame " + (clamped + 1) + " of " + count;
            state.PreviewAccessibleName = strip.Shown + ", frame " + (clamped + 1) + " of " + count;
            state.CanDuplicateOrAdd = !strip.Fixed && count < strip.Most;
            state.CanRemove = !strip.Fixed && count > 1;
            state.CanEarlier = clamped > 0;
            state.CanLater = clamped < count - 1;
            state.CanSlower = !strip.Fixed && !strip.Left && strip.Fps > 1;
            state.CanFaster = !strip.Fixed && !strip.Left && strip.Fps < Mods.FastestFps;
            state.IntervalMs = Math.Max(15, 1000 / Math.Max(1, strip.Fps));
            return state;
        }

        internal static int Step(int current, int count, int by)
        {
            if (count <= 0) return 0;
            return ((current + by) % count + count) % count;
        }

        internal static int NextFps(int fps, int by)
        {
            int steps = by * (fps >= 30 ? 5 : fps >= 10 ? 2 : 1);
            return Math.Max(1, Math.Min(Mods.FastestFps, fps + steps));
        }

        internal static void Retime<TStrip, TFrame>(List<TStrip> strips, AnimationStrip<TFrame> strip, int by) where TStrip : AnimationStrip<TFrame>
        {
            int fps = NextFps(strip.Fps, by);
            foreach (TStrip twin in strips)
                if (twin.Title == strip.Title) { twin.Fps = fps; twin.Retimed = true; }
        }

        internal static int Natural(string one, string other)
        {
            string a = Path.GetFileNameWithoutExtension(one), b = Path.GetFileNameWithoutExtension(other);
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int startA = i, startB = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    string numberA = a.Substring(startA, i - startA).TrimStart('0'), numberB = b.Substring(startB, j - startB).TrimStart('0');
                    int order = numberA.Length != numberB.Length ? numberA.Length.CompareTo(numberB.Length) : string.CompareOrdinal(numberA, numberB);
                    if (order != 0) return order;
                    continue;
                }
                int letters = char.ToLowerInvariant(a[i]).CompareTo(char.ToLowerInvariant(b[j]));
                if (letters != 0) return letters;
                i++;
                j++;
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }

        internal static string Clamp(string text) { return text.Length <= 40 ? text : text.Substring(0, 40).TrimEnd(); }

        internal static string DefaultSkinName(string baseName)
        {
            return baseName == null ? "My animations" : Clamp(baseName.EndsWith(" (edited)", StringComparison.Ordinal) ? baseName : baseName + " (edited)");
        }

        internal static ModFile SkinDetails(string id, string title, string baseName, ModFrames[] rates, ModMove[] moves)
        {
            return new ModFile
            {
                Id = id,
                Name = Clamp(title),
                Version = "1",
                Description = baseName == null ? "Her animations, changed in her animation editor." : Clamp("Made from " + baseName) + " in her animation editor.",
                Frames = rates,
                Moves = moves
            };
        }

        internal static string Showing<TFrame>(AnimationStrip<TFrame> strip, int frame)
        {
            return strip.Shown + " " + (frame + 1) + "/" + strip.Count + " " + strip.Fps;
        }

        internal static string StripLead<TFrame>(AnimationStrip<TFrame> strip)
        {
            string file = strip.File;
            return file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? file.Substring(0, file.Length - 4) : file;
        }

        internal static string FrameFileName<TFrame>(AnimationStrip<TFrame> strip, int index)
        {
            return StripLead(strip) + "_" + (index + 1).ToString("000") + ".png";
        }

        internal static string EditFilePath<TFrame>(AnimationStrip<TFrame> strip, bool whole, int frame)
        {
            return Path.Combine(EditFolder, whole ? StripLead(strip) + ".png" : FrameFileName(strip, frame));
        }

        private static byte[] PngHeader(int width, int height)
        {
            return new byte[]
            {
                137, 80, 78, 71, 13, 10, 26, 10,
                0, 0, 0, 13, 73, 72, 68, 82,
                (byte)(width >> 24), (byte)(width >> 16), (byte)(width >> 8), (byte)width,
                (byte)(height >> 24), (byte)(height >> 16), (byte)(height >> 8), (byte)height
            };
        }

        private static void Assert(bool ok, string message)
        {
            if (!ok) throw new Exception("AnimationsShared check failed: " + message);
        }

        internal static void Checks(List<string> checks)
        {
            string root = Path.Combine(Path.GetTempPath(), "capri-anim-shared-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                int cellWide = 116, cellHigh = 384;
                Dictionary<string, byte[]> sprites = new Dictionary<string, byte[]>(StringComparer.Ordinal);
                sprites["Capri.Sprite.walk.png"] = PngHeader(cellWide * 10, cellHigh);
                sprites["Capri.Sprite.idle.png"] = PngHeader(cellWide * 60, cellHigh);
                sprites["Capri.Sprite.mouth.png"] = PngHeader(cellWide * 5, cellHigh);
                sprites["Capri.Sprite.perch.png"] = PngHeader(cellWide * 8, cellHigh);
                HashSet<string> flipped = new HashSet<string>(StringComparer.Ordinal) { "Capri.Sprite.perch_flipped.png" };

                File.WriteAllBytes(Path.Combine(root, "happy_wave.png"), PngHeader(cellWide * 4, cellHigh));
                File.WriteAllBytes(Path.Combine(root, "bad_move.png"), PngHeader(10, 10));
                File.WriteAllBytes(Path.Combine(root, "stray.png"), PngHeader(cellWide, cellHigh));

                Mod outfit = new Mod
                {
                    File = new ModFile
                    {
                        Id = "outfit",
                        Name = "Outfit",
                        Frames = new[] { new ModFrames { Strip = "idle", Fps = 30 }, new ModFrames { Strip = "missing", Fps = 12 } },
                        Moves = new[]
                        {
                            new ModMove { Name = "happy_wave", Strip = "happy_wave.png", Fps = 14, Loop = true },
                            new ModMove { Name = "bad_move", Strip = "bad_move.png", Fps = 12, Loop = false },
                            new ModMove { Name = "missing_move", Strip = "none.png", Fps = 12, Loop = false }
                        }
                    }
                };

                List<AnimationStrip<string>> strips = new List<AnimationStrip<string>>();
                Discover<AnimationStrip<string>, string>(
                    strips,
                    new[]
                    {
                        new AnimationClip { Title = "walk", OwnCount = 10, OwnFps = 12 },
                        new AnimationClip { Title = "idle", OwnCount = 60, OwnFps = 24 },
                        new AnimationClip { Title = "idle", OwnCount = 60, OwnFps = 24 },
                        new AnimationClip { Title = "mouth", OwnCount = 5, OwnFps = 12 },
                        new AnimationClip { Title = "perch", OwnCount = 8, OwnFps = 15.6 },
                        new AnimationClip { Title = "absent", OwnCount = 4, OwnFps = 10 }
                    },
                    outfit,
                    root,
                    cellWide,
                    cellHigh,
                    delegate(string name) { byte[] raw; return sprites.TryGetValue(name, out raw) ? new MemoryStream(raw) : null; },
                    delegate(string name) { return sprites.ContainsKey(name) || flipped.Contains(name); },
                    delegate(int wide, int high) { return MoveFrames(wide, high, cellWide, cellHigh); });

                Assert(strips.Count == 6, "Expected 6 discovered strips, got " + strips.Count);
                Assert(strips[0].Title == "idle" && !strips[0].Left && strips[0].Fps == 30 && strips[0].OwnFps == 24, "idle rate override failed");
                Assert(strips[1].Title == "mouth" && strips[1].Fixed && strips[1].Most == 5, "mouth fixed strip failed");
                Assert(strips[2].Title == "perch" && !strips[2].Left && strips[2].OwnFps == 16, "perch right failed");
                Assert(strips[3].Title == "perch" && strips[3].Left && strips[3].File == "perch_flipped.png" && strips[3].Shown == "perch (facing left)", "perch left failed");
                Assert(strips[4].Title == "walk" && !strips[4].Left, "walk sort order failed");
                Assert(strips[5].Title == "happy_wave" && strips[5].Move && strips[5].Loop && strips[5].OwnCount == 4 && strips[5].Shown == "happy_wave (move)", "move discovery failed");

                Assert(!Dirty<AnimationStrip<string>, string>(false, strips), "fresh strips should not be dirty");
                Assert(Dirty<AnimationStrip<string>, string>(true, strips), "dropped moves should mark dirty");

                Assert(MoveTrouble<AnimationStrip<string>, string>(strips, "Bad!") != null, "invalid move name accepted");
                Assert(MoveTrouble<AnimationStrip<string>, string>(strips, "happy_wave").Contains("already a move"), "duplicate move accepted");
                List<AnimationStrip<string>> full = new List<AnimationStrip<string>>(strips);
                for (int i = 1; i < Mods.MostMoves; i++) AddMove<AnimationStrip<string>, string>(full, "move_" + i, new List<string> { "f0" }, 12, false, cellWide, cellHigh);
                Assert(MoveTrouble<AnimationStrip<string>, string>(full, "one_more").Contains("up to " + Mods.MostMoves), "move cap not enforced");

                AnimationStrip<string> idle = strips[0], mouth = strips[1], perchLeft = strips[3], move = strips[5];
                Assert(Fits(mouth, 6).Contains("keeps her 5 cells"), "fixed strip count check failed");
                Assert(Fits(idle, 0).Contains("at least one"), "zero frame check failed");
                Assert(Fits(idle, idle.Most + 1).Contains("up to"), "max frame check failed");
                Assert(Fits(idle, 60) == null, "valid frame count rejected");

                File.WriteAllBytes(Path.Combine(root, "perch.png"), PngHeader(cellWide, cellHigh));
                Assert(RawFile(perchLeft, root) == Path.Combine(root, "perch.png"), "left strip raw fallback failed");
                idle.Changed = true;
                idle.Retimed = true;
                ResetState(idle, root, outfit.File.Frames, false);
                Assert(!idle.Changed && !idle.Retimed && idle.Fps == 30, "ResetState(own=false) failed");
                File.WriteAllBytes(Path.Combine(root, "idle.png"), PngHeader(cellWide, cellHigh));
                ResetState(idle, root, outfit.File.Frames, true);
                Assert(idle.Changed && !idle.Retimed && idle.Fps == 24, "ResetState(own=true) failed");

                Retime(strips, strips[2], 1);
                Assert(strips[2].Fps == 18 && strips[2].Retimed && perchLeft.Fps == 18 && perchLeft.Retimed, "Retime did not sync twins");
                Assert(NextFps(9, 1) == 10 && NextFps(10, 1) == 12 && NextFps(30, 1) == 35 && NextFps(1, -1) == 1 && NextFps(Mods.FastestFps, 1) == Mods.FastestFps, "NextFps stepping failed");
                Assert(Step(0, 4, -1) == 3 && Step(3, 4, 1) == 0 && Step(2, 0, 1) == 0, "Step modulo failed");

                perchLeft.Frames = new List<string> { "a", "b" };
                perchLeft.Changed = true;
                idle.Changed = false;
                idle.Fps = 24;
                idle.Retimed = true;
                ModFrames[] rates;
                ModMove[] moves;
                Dictionary<string, byte[]> packed = Pack<AnimationStrip<string>, string>(
                    strips,
                    root,
                    outfit.File.Frames,
                    delegate(List<string> frames, int wide, int high) { return new byte[] { (byte)frames.Count }; },
                    delegate(string name) { return sprites.ContainsKey(name) || flipped.Contains(name); },
                    out rates,
                    out moves);
                Assert(packed.Count == 4 && packed.ContainsKey("idle.png") && packed.ContainsKey("perch.png") && packed.ContainsKey("happy_wave.png") && packed["perch_flipped.png"].Length == 1 && !packed.ContainsKey("bad_move.png") && !packed.ContainsKey("stray.png"), "Pack file filtering failed");
                Assert(rates != null && rates.Length == 2 && Array.Exists(rates, r => r.Strip == "perch" && r.Fps == 18) && Array.Exists(rates, r => r.Strip == "missing" && r.Fps == 12) && !Array.Exists(rates, r => r.Strip == "idle"), "Pack rates failed");
                Assert(moves != null && moves.Length == 1 && moves[0].Name == "happy_wave" && moves[0].Strip == "happy_wave.png" && moves[0].Loop, "Pack moves failed");

                AnimationFrameState moveState = ShowFrame(move, 99);
                Assert(moveState.Frame == 3 && moveState.NameText == "happy_wave (move)" && moveState.LoopsVisible && moveState.LoopsPicked && moveState.OwnText == "Remove move" && moveState.AtText == "Frame 4 of 4" && !moveState.CanLater && moveState.CanEarlier, "ShowFrame move state failed");
                AnimationFrameState fixedState = ShowFrame(mouth, -5);
                Assert(fixedState.Frame == 0 && !fixedState.LoopsVisible && fixedState.OwnText == "Her own" && !fixedState.CanDuplicateOrAdd && !fixedState.CanRemove && !fixedState.CanSlower && !fixedState.CanFaster && fixedState.AboutText.Contains("keep their cells"), "ShowFrame fixed state failed");
                AnimationFrameState leftState = ShowFrame(perchLeft, 0);
                Assert(leftState.NameText == "perch (facing left)  *" && !leftState.CanSlower && !leftState.CanFaster && leftState.AboutText.Contains("mirrors facing right"), "ShowFrame left state failed");

                string[] names = { "frame_10.png", "frame_2.png", "frame_01.png", "frame_1.png", "Frame_a.png", "frame.png" };
                Array.Sort(names, Natural);
                Assert(names[0] == "frame.png" && names[1] == "frame_01.png" && names[2] == "frame_1.png" && names[3] == "frame_2.png" && names[4] == "frame_10.png" && names[5] == "Frame_a.png", "Natural sort order failed: " + string.Join(", ", names));

                Assert(EditFolder == Path.Combine(Path.GetTempPath(), "capri-animations"), "EditFolder mismatch");
                Assert(FrameFileName(perchLeft, 4) == "perch_flipped_005.png", "FrameFileName failed");
                Assert(EditFilePath(idle, true, 2) == Path.Combine(EditFolder, "idle.png"), "EditFilePath whole failed");
                Assert(EditFilePath(idle, false, 2) == Path.Combine(EditFolder, "idle_003.png"), "EditFilePath frame failed");
                Assert(DefaultSkinName(null) == "My animations" && DefaultSkinName("Neon") == "Neon (edited)" && DefaultSkinName("Neon (edited)") == "Neon (edited)", "DefaultSkinName failed");
                Assert(Clamp("0123456789012345678901234567890123456789 extra") == "0123456789012345678901234567890123456789", "Clamp failed");
                Assert(Showing(idle, 0) == "idle 1/60 24", "Showing failed");
                Assert(StripMisfit(idle, "/tmp/bad.png", 10, 20).Contains("bad.png is 10 x 20"), "StripMisfit failed");
                ModFile details = SkinDetails("id", "Title", "Base", rates, moves);
                Assert(details.Id == "id" && details.Name == "Title" && details.Description == "Made from Base in her animation editor.", "SkinDetails failed");

                checks.Add("PASS AnimationsShared: strip discovery, move checks, dirty/fits/pack, frame state, step/retime, natural sort and edit paths");
            }
            finally
            {
                try { if (Directory.Exists(root)) Directory.Delete(root, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
