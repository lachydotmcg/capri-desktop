using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        private static byte[] SmokeGif(int width, int height, int[] fills, int[] hundredths)
        {
            using (MemoryStream gif = new MemoryStream())
            {
                Action<int> word = delegate(int value) { gif.WriteByte((byte)(value & 255)); gif.WriteByte((byte)((value >> 8) & 255)); };
                byte[] head = Encoding.ASCII.GetBytes("GIF89a");
                gif.Write(head, 0, head.Length);
                word(width);
                word(height);
                gif.WriteByte(0x91);
                gif.WriteByte(0);
                gif.WriteByte(0);
                byte[] palette = { 0, 0, 0, 0, 200, 0, 220, 0, 220, 255, 255, 255 };
                gif.Write(palette, 0, palette.Length);
                byte[] loop = { 0x21, 0xFF, 0x0B, 0x4E, 0x45, 0x54, 0x53, 0x43, 0x41, 0x50, 0x45, 0x32, 0x2E, 0x30, 0x03, 0x01, 0x00, 0x00, 0x00 };
                gif.Write(loop, 0, loop.Length);
                for (int frame = 0; frame < fills.Length; frame++)
                {
                    gif.WriteByte(0x21);
                    gif.WriteByte(0xF9);
                    gif.WriteByte(4);
                    gif.WriteByte(0x04);
                    word(hundredths[frame]);
                    gif.WriteByte(0);
                    gif.WriteByte(0);
                    gif.WriteByte(0x2C);
                    word(0);
                    word(0);
                    word(width);
                    word(height);
                    gif.WriteByte(0);
                    gif.WriteByte(2);
                    List<byte> packed = new List<byte>();
                    int bits = 0, filled = 0;
                    Action<int> code = delegate(int value)
                    {
                        bits |= value << filled;
                        filled += 3;
                        while (filled >= 8) { packed.Add((byte)(bits & 255)); bits >>= 8; filled -= 8; }
                    };
                    for (int pixel = 0; pixel < width * height; pixel++) { code(4); code(fills[frame]); }
                    code(5);
                    if (filled > 0) packed.Add((byte)(bits & 255));
                    for (int at = 0; at < packed.Count; at += 255)
                    {
                        int size = Math.Min(255, packed.Count - at);
                        gif.WriteByte((byte)size);
                        for (int b = 0; b < size; b++) gif.WriteByte(packed[at + b]);
                    }
                    gif.WriteByte(0);
                }
                gif.WriteByte(0x3B);
                return gif.ToArray();
            }
        }

        private static bool Green(Color c) { return c.A > 200 && c.G > 150 && c.R < 90 && c.B < 90; }

        private static bool Magenta(Color c) { return c.A > 200 && c.R > 150 && c.B > 150 && c.G < 90; }

        private void SmokeGifs(List<string> checks, string output)
        {
            string folder = Path.Combine(output, "gifs-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string shelf = Path.Combine(folder, "shelf"), loose = Path.Combine(folder, "loose");
            string folderWas = GifShelf.Folder;
            Func<double> nowWas = GifShelf.Now;
            double fake = 1000;
            bool manualWas = manualHidden, fullWas = fullScreenHidden, shownHere = false;
            try
            {
                Directory.CreateDirectory(shelf);
                Directory.CreateDirectory(loose);
                GifShelf.Folder = shelf;
                GifShelf.Now = delegate { return fake; };
                GifShelf.Rested();
                byte[] party = SmokeGif(40, 30, new[] { 1, 2 }, new[] { 10, 10 }), wave = SmokeGif(20, 20, new[] { 3 }, new[] { 0 });
                string partyFile = Path.Combine(loose, "party.gif"), waveFile = Path.Combine(loose, "wave.gif"), notGif = Path.Combine(loose, "notes.gif"), big = Path.Combine(loose, "big.gif"), longFile = Path.Combine(loose, "long.gif");
                File.WriteAllBytes(partyFile, party);
                File.WriteAllBytes(waveFile, wave);
                File.WriteAllText(notGif, "these are my notes, not a GIF");
                using (FileStream huge = new FileStream(big, FileMode.Create, FileAccess.Write))
                {
                    byte[] magic = Encoding.ASCII.GetBytes("GIF89a");
                    huge.Write(magic, 0, magic.Length);
                    huge.SetLength(GifShelf.MostBytes + 1);
                }
                int[] many = new int[GifShelf.MostFrames + 1], quick = new int[many.Length];
                for (int i = 0; i < many.Length; i++) { many[i] = i % 2 + 1; quick[i] = 2; }
                File.WriteAllBytes(longFile, SmokeGif(2, 2, many, quick));

                if (GifShelf.Names().Count != 0 || GifShelf.Note() != "" || Hands.Gifted) throw new Exception("An empty GIF shelf still listed GIFs.");
                string kept, again, louder, waved;
                string[] added = { GifShelf.Add(partyFile, null, out kept), GifShelf.Add(partyFile, null, out again), GifShelf.Add(partyFile, "PARTY", out louder), GifShelf.Add(waveFile, "  wave/<>|*?!  ", out waved) };
                string listed = string.Join(",", GifShelf.Names().ToArray());
                if (Array.Exists(added, line => line != null) || kept != "party" || again != "party 2" || louder != "PARTY 3" || waved != "wave" || listed != "party,party 2,PARTY 3,wave"
                    || !File.Exists(Path.Combine(shelf, "party 2.gif")) || !File.Exists(Path.Combine(shelf, "PARTY 3.gif")) || !File.Exists(Path.Combine(shelf, "wave.gif")) || File.ReadAllBytes(Path.Combine(shelf, "party.gif")).Length != party.Length)
                    throw new Exception("Adding GIFs didn't keep each under a clean, unique name: " + string.Join(" | ", added) + " / " + listed);
                if (GifShelf.Clean(new string('x', 60)).Length != GifShelf.Longest || GifShelf.Clean("con") != "con gif" || GifShelf.Clean("...") != "gif" || GifShelf.Clean("Cat  Dance!!.") != "Cat Dance" || GifShelf.Clean("a/b\\c:d") != "a b c d")
                    throw new Exception("GIF names weren't cleaned into safe file names: " + GifShelf.Clean("Cat  Dance!!.") + " / " + GifShelf.Clean("con"));
                string renamed, clash, cased;
                string[] changed = { GifShelf.Rename("party 2", "Dance Party", out renamed), GifShelf.Rename("PARTY 3", "wave", out clash), GifShelf.Remove("wave 2"), GifShelf.Rename("wave", "Wave", out cased) };
                string missing = GifShelf.Remove("nope");
                listed = string.Join(",", GifShelf.Names().ToArray());
                if (Array.Exists(changed, line => line != null) || renamed != "Dance Party" || clash != "wave 2" || cased != "Wave" || File.Exists(Path.Combine(shelf, "wave 2.gif"))
                    || Path.GetFileName(Directory.GetFiles(shelf, "wave.gif")[0]) != "Wave.gif" || missing == null || !missing.StartsWith("There's no GIF called \"nope\"", StringComparison.Ordinal) || listed != "Dance Party,party,Wave")
                    throw new Exception("Renaming or removing GIFs went wrong: " + string.Join(" | ", changed) + " / " + missing + " / " + listed);
                string skipped;
                string notOne = GifShelf.Add(notGif, null, out skipped), tooBig = GifShelf.Add(big, null, out skipped), tooLong = GifShelf.Add(longFile, null, out skipped);
                if (notOne != "notes.gif isn't a GIF." || tooBig != "big.gif is over 8 MB." || tooLong != "long.gif has over " + GifShelf.MostFrames + " frames." || GifShelf.Names().Count != 3)
                    throw new Exception("A file that isn't a GIF she can keep was taken: " + notOne + " / " + tooBig + " / " + tooLong);
                for (int i = GifShelf.Names().Count; i < GifShelf.Most; i++) File.WriteAllBytes(Path.Combine(shelf, "filler " + i + ".gif"), wave);
                string full = GifShelf.Add(partyFile, null, out skipped);
                if (full == null || !full.StartsWith("Her shelf is full", StringComparison.Ordinal) || GifShelf.Names().Count != GifShelf.Most) throw new Exception("Her GIF shelf took more than " + GifShelf.Most + ": " + full);
                checks.Add("PASS her GIF shelf: Add GIFs copies .gif files into her gifs folder named after each file, cleans names to safe file names of at most " + GifShelf.Longest + " characters and keeps them unique, renames and removes them, and refuses a file that isn't a GIF, one over 8 MB, one over " + GifShelf.MostFrames + " frames and a " + (GifShelf.Most + 1) + "th GIF");

                foreach (string file in Directory.GetFiles(shelf)) File.Delete(file);
                Hands.Kit bare = Hands.KitFor();
                string emptySaid = Hands.Do("send_gif", new ToolArguments());
                if (Hands.Gifted || bare.Tools.Contains("\"name\":\"send_gif\"") || bare.ClaudeTools.Contains("\"name\":\"send_gif\"") || bare.Listing.Contains("send_gif{") || bare.Brief.Contains("- send_gif:")
                    || Hands.Note.Contains("send_gif") || Hands.Prompt.Contains("send_gif") || emptySaid != GifShelf.Empty || box.HasGif)
                    throw new Exception("With no GIFs saved, send_gif still reached her brains: " + emptySaid);
                File.WriteAllBytes(Path.Combine(shelf, "party.gif"), party);
                File.WriteAllBytes(Path.Combine(shelf, "wave.gif"), wave);
                Hands.Kit kit = Hands.KitFor();
                int spec = -1;
                for (int i = 0; i < Hands.Count; i++) if (Hands.Name(i) == "send_gif") spec = i;
                string description = spec < 0 ? "" : Hands.Description(spec);
                if (spec < 0 || !Hands.Gifted || ReferenceEquals(kit, bare) || !kit.Tools.Contains("\"name\":\"send_gif\"") || !kit.ClaudeTools.Contains("{\"name\":\"send_gif\",\"description\":") || !kit.Listing.Contains("send_gif{\"name\": \"...\"}")
                    || !kit.Brief.Contains("\n- send_gif: send one of the GIFs they saved for you") || !Hands.Note.Contains("send_gif: \"party\", \"wave\". You can send one on your own now and then") || !Hands.Prompt.Contains("send_gif: \"party\", \"wave\". When they ask you to send a GIF, call send_gif.") || Hands.Prompt.Contains("on your own")
                    || !description.Contains("saved for you") || !description.Contains("on your own") || !description.Contains("not every reply") || description.Length > 1024
                    || !Hands.ElevenLabsTool(spec).Contains("\"name\":\"send_gif\"") || Agent.Version < 40 || !Hands.Valid("send_gif", new ToolArguments()) || !Hands.Valid("send_gif", null))
                    throw new Exception("send_gif didn't reach her brains with her GIFs' names: " + kit.Brief);
                Hands.Phoned = true;
                Hands.Kit phoneKit = Hands.KitFor();
                string phoneNote = Hands.Note, phoneSaid = Hands.Do("send_gif", new ToolArguments { Name = "party" });
                Hands.Phoned = false;
                string inTurn = PhoneTurn(delegate { return Hands.Gifs; }, "hi", true), offTurn = PhoneTurn(delegate { return Hands.Gifs; }, "hi", false), jobSaid;
                remoteJobPhone = new RemoteAsker();
                try { jobSaid = Hands.Do("send_gif", new ToolArguments()); }
                finally { remoteJobPhone = null; }
                if (phoneKit.Tools.Contains("\"name\":\"send_gif\"") || phoneNote.Contains("\"party\"") || phoneSaid != GifShelf.OnPhone || inTurn != "" || offTurn.IndexOf("\"party\"", StringComparison.Ordinal) < 0 || Hands.Phoned || jobSaid != GifShelf.OnPhone || box.HasGif)
                    throw new Exception("A turn from Capri Remote could see or send her GIFs: " + phoneSaid + " / " + jobSaid);
                checks.Add("PASS send_gif is a tool in every brain's list, her hands' pick and voice chat's agent (version " + Agent.Version + ") with her GIFs' names in front of them, says she can send one on her own now and then, and stays out of their tools with no GIFs saved and out of Capri Remote's turns");

                if (docked) { checks.Add("LIMIT GIF bubble: she's in Gaming Mode's HUD here, so the bubble checks were skipped"); return; }
                if (hidden)
                {
                    manualHidden = false;
                    fullScreenHidden = false;
                    ApplyHidden(false);
                    shownHere = true;
                }
                CloseTalk();
                GifShelf.Rested();
                fake += 100;
                string byName = Hands.Do("send_gif", new ToolArguments { Name = "Party.gif" });
                bool oldCard = typeof(Companion).Assembly.GetType("CapriDesktop.GifCard") != null;
                foreach (Form open in Application.OpenForms) if (open.Text == "Capri's GIF") oldCard = true;
                if (byName != "Sent \"party\". It plays in my speech bubble, right under what I say." || !box.HasGif || box.GifName != "party" || box.GifStarted >= 0 || oldCard)
                    throw new Exception("send_gif by name didn't put that GIF in her bubble: " + byName + (oldCard ? ", and the old GIF card is still there" : ""));
                fake += 10;
                string tooSoon = Hands.Do("send_gif", new ToolArguments { Name = "wave" });
                string unknown = Hands.Do("send_gif", new ToolArguments { Name = "dancing banana" });
                if (tooSoon != GifShelf.Again || box.GifName != "party") throw new Exception("A second GIF inside " + GifShelf.Rest + " seconds wasn't held back: " + tooSoon);
                if (unknown != GifShelf.Again) throw new Exception("An unknown GIF skipped the wait: " + unknown);
                fake += GifShelf.Rest + 1;
                unknown = Hands.Do("send_gif", new ToolArguments { Name = "dancing banana" });
                if (unknown != "There's no GIF called \"dancing banana\". Your GIFs: \"party\", \"wave\"." || box.GifName != "party") throw new Exception("An unknown GIF's name didn't get her real names back: " + unknown);
                checks.Add("PASS send_gif by name puts that GIF in her speech bubble with no card of its own, an unknown name gets her real names back and another GIF inside " + GifShelf.Rest + " seconds is held with a line saying she just sent one");

                // The real thing: her reply types out, then the GIF plays under it in the same bubble, and screen readers hear both.
                List<string> heardLines = new List<string>();
                Action<string, string> heardWas = Reader.Heard;
                Func<long> readerClockWas = Reader.Clock;
                long readerNow = 5000000;
                double paceWas = pace;
                int bubbleTimeWas = preferences.BubbleTime;
                string heardWasLine = heard, promptWas = box.Prompt;
                Reader.Clock = delegate { return readerNow; };
                Reader.Heard = delegate(string where, string line) { lock (heardLines) heardLines.Add(where + ": " + line); };
                Reader.Forget();
                try
                {
                    float s = TalkScale();
                    double now = clock.Elapsed.TotalSeconds;
                    box.Prompt = "> you: ";
                    heard = "Kay, what do you think of Thomas?";
                    reply = "Thomas is an absolute legend, choom.";
                    replyStart = now;
                    pace = 20;
                    replyDone = -1;
                    talkState = TalkState.Talking;
                    box.Leaving = -1;
                    UpdateTalk(now + 0.5);
                    int typingHeight = box.Image == null ? 0 : box.Image.Height;
                    bool waited = box.GifBox.IsEmpty && box.GifStarted < 0 && box.HasGif;
                    double typed = now + 3;
                    UpdateTalk(typed);
                    Bitmap shot = box.Image;
                    if (shot == null || !box.Visible) throw new Exception("Her bubble didn't show with the GIF.");
                    shot.Save(Path.Combine(output, "gif-bubble.png"), ImageFormat.Png);
                    int shotHeight = shot.Height;
                    Rectangle gifAt = box.GifBox, panelAt = new Rectangle(box.PanelOnScreen.X - box.Left, box.PanelOnScreen.Y - box.Top, box.PanelOnScreen.Width, box.PanelOnScreen.Height);
                    Point middle = new Point(gifAt.Left + gifAt.Width / 2, gifAt.Top + gifAt.Height / 2);
                    float textBottom = panelAt.Top + 12 * s + 19 * s * (1 + box.VisibleLines);
                    Color first = gifAt.IsEmpty ? Color.Empty : shot.GetPixel(middle.X, middle.Y), beside = gifAt.IsEmpty ? Color.Empty : shot.GetPixel(gifAt.Left - (int)(6 * s), middle.Y), under = gifAt.IsEmpty ? Color.Empty : shot.GetPixel(middle.X, gifAt.Bottom + (int)(3 * s));
                    bool inside = panelAt.Contains(gifAt) && gifAt.Top >= textBottom - 2 && gifAt.Top <= textBottom + 8 * s && Math.Abs(gifAt.Left - (panelAt.Left + 24 * s)) <= 2;
                    if (!waited || gifAt.IsEmpty || box.GifStarted != typed || shotHeight != typingHeight || !inside || !Green(first) || beside.A < 200 || beside.R > 60 || under.A < 200 || under.R > 60 || box.GifOnScreen.Size != gifAt.Size)
                        throw new Exception("The GIF didn't draw inside her bubble under her words once they typed out: waited " + waited + ", at " + gifAt + " in " + panelAt + ", text ends " + textBottom + ", height " + shotHeight + " then " + typingHeight + ", frame " + first + ", beside " + beside + ", under " + under);
                    GifFrames playing = box.Gif;
                    UpdateTalk(typed + 0.15);
                    int secondFrame = box.GifFrameShown;
                    Color second = box.Image.GetPixel(middle.X, middle.Y);
                    UpdateTalk(typed + 0.25);
                    int thirdFrame = box.GifFrameShown;
                    Color third = box.Image.GetPixel(middle.X, middle.Y);
                    if (secondFrame != 1 || !Magenta(second) || thirdFrame != 0 || !Green(third) || !ReferenceEquals(playing, box.Gif))
                        throw new Exception("The GIF in her bubble didn't move through its frames over time: " + secondFrame + " " + second + " / " + thirdFrame + " " + third);
                    string read;
                    lock (heardLines) read = string.Join(" | ", heardLines.ToArray());
                    if (read != "Capri says: Thomas is an absolute legend, choom. Sent a GIF: party.") throw new Exception("Her line with a GIF went to screen readers wrong: " + read);
                    Point click = new Point(box.GifOnScreen.Left + box.GifOnScreen.Width / 2 - box.Left, box.GifOnScreen.Top + box.GifOnScreen.Height / 2 - box.Top);
                    IntPtr point = new IntPtr((click.Y << 16) | (click.X & 0xFFFF));
                    Native.SendMessage(box.Handle, 0x0201, new IntPtr(1), point);
                    Native.SendMessage(box.Handle, 0x0202, IntPtr.Zero, point);
                    bool leaving = box.Leaving >= 0;
                    UpdateTalk(Math.Max(box.Leaving, typed) + 0.3);
                    bool framesGone = false;
                    try { if (playing.Frame(0).Width < 0) framesGone = false; }
                    catch (ArgumentException) { framesGone = true; }
                    if (!leaving || box.HasGif || box.Visible || !framesGone) throw new Exception("A click on the GIF didn't close her bubble and let go of its frames: leaving " + leaving + ", GIF " + box.HasGif + ", up " + box.Visible);
                    checks.Add("PASS a GIF she sends goes inside her speech bubble: the bubble keeps room for it from her first letter, the GIF plays right under her words once they've typed out, moving through its frames by their delays, screen readers hear her line with the GIF's name, and a click closes the bubble and lets go of its frames (a picture is gif-bubble.png)");

                    // A bubble with a GIF stays until the GIF has played about twice, even when her words alone would have gone.
                    preferences.BubbleTime = 0;
                    GifFrames steady = GifFrames.Read(SmokeGif(64, 48, new[] { 1, 2 }, new[] { 150, 150 }), SpeechBox.GifRoom(s), s);
                    now = clock.Elapsed.TotalSeconds;
                    box.ShowGif(steady, "steady");
                    gifTicket = asking;
                    gifSentAt = now;
                    heard = "nice";
                    reply = "Ha, nice.";
                    replyStart = now;
                    pace = 30;
                    replyDone = -1;
                    talkState = TalkState.Talking;
                    box.Leaving = -1;
                    UpdateTalk(now + 1);
                    double words = BubbleHold(reply.Length), stay = box.GifStay;
                    UpdateTalk(now + 1 + stay - 0.1);
                    bool held = box.Leaving < 0 && box.HasGif;
                    UpdateTalk(now + 1 + stay + 0.05);
                    UpdateTalk(now + 1 + stay + 0.4);
                    if (stay != 6 || words >= stay - 0.5 || !held || box.HasGif || box.Visible) throw new Exception("Her bubble didn't stay up for its GIF: words " + words + " s, GIF " + stay + " s, held " + held + ", still up " + box.Visible);
                    GifFrames slow = GifFrames.Read(SmokeGif(4, 4, new[] { 1, 2, 3 }, new[] { 500, 500, 500 }), SpeechBox.GifRoom(1), 1), still = GifFrames.Read(wave, SpeechBox.GifRoom(1), 1);
                    if (slow == null || still == null) throw new Exception("A test GIF didn't decode.");
                    int stillLoop = still.Loop;
                    box.ShowGif(slow, "slow");
                    double slowStay = box.GifStay;
                    box.ShowGif(still, "still");
                    double stillStay = box.GifStay;
                    DropGif();
                    if (slowStay != SpeechBox.GifLongest || stillStay != SpeechBox.GifLeast || stillLoop != 100)
                        throw new Exception("A GIF's time in her bubble wasn't about two loops between " + SpeechBox.GifLeast + " and " + SpeechBox.GifLongest + " s: " + slowStay + " / " + stillStay + ", a 0 delay counted " + stillLoop + " ms");
                    checks.Add("PASS her bubble stays up for its GIF's two loops, at least " + SpeechBox.GifLeast + " s and at most " + SpeechBox.GifLongest + " s, even when her words alone would have gone sooner");

                    // A GIF that won't open leaves her words alone in a bubble with no gap.
                    preferences.BubbleTime = bubbleTimeWas;
                    CloseTalk();
                    File.WriteAllBytes(Path.Combine(shelf, "broken.gif"), Encoding.ASCII.GetBytes("GIF89a these bytes aren't a picture"));
                    GifShelf.Rested();
                    string brokenSaid = Hands.Do("send_gif", new ToolArguments { Name = "broken" });
                    File.Delete(Path.Combine(shelf, "broken.gif"));
                    now = clock.Elapsed.TotalSeconds;
                    heard = "Kay, what do you think of Thomas?";
                    reply = "Thomas is an absolute legend, choom.";
                    replyStart = now;
                    pace = 20;
                    replyDone = -1;
                    talkState = TalkState.Talking;
                    box.Leaving = -1;
                    UpdateTalk(now + 2.8);
                    UpdateTalk(now + 3.2);
                    Bitmap failed = box.Image;
                    if (failed == null) throw new Exception("Her bubble didn't show after a GIF failed.");
                    failed.Save(Path.Combine(output, "gif-bubble-failed.png"), ImageFormat.Png);
                    int failedHeight = failed.Height, gap = shotHeight - failedHeight;
                    if (brokenSaid != "Couldn't play \"broken\": it didn't open as a GIF." || box.HasGif || !box.GifBox.IsEmpty || Math.Abs(gap - gifAt.Height - 8 * s) > 1.5f)
                        throw new Exception("A GIF that wouldn't open left more than her words: " + brokenSaid + ", heights " + shotHeight + " with a GIF, " + failedHeight + " without");
                    checks.Add("PASS a GIF that won't open leaves a text-only bubble with no gap where it would have been (a picture is gif-bubble-failed.png)");
                }
                finally
                {
                    CloseTalk();
                    Reader.Heard = heardWas;
                    Reader.Clock = readerClockWas;
                    Reader.Forget();
                    pace = paceWas;
                    preferences.BubbleTime = bubbleTimeWas;
                    heard = heardWasLine;
                    box.Prompt = promptWas;
                }

                // Her bubble with a GIF still fits on the screen and over or under her like it always does: near each edge,
                // on a portrait monitor, with a long reply and on a small screen, at 100%, 150% and 200%.
                byte[] tommas = SmokeGif(240, 180, new[] { 1, 2 }, new[] { 10, 10 });
                Action<IntPtr, Bitmap, Point> none = delegate { };
                string longReply = "Thomas is an absolute legend, choom. He showed up to the raid with no armour, a frying pan and a playlist of sea shanties, carried the whole squad through the last boss, then logged off without saying a word. Preem behaviour. I'd trust him with my save file, and that's saying something because I don't trust anyone with my save file.";
                Rectangle wide = new Rectangle(0, 0, 1920, 1040), portrait = new Rectangle(0, 0, 1080, 1880), small = new Rectangle(0, 0, 1366, 728);
                object[][] places =
                {
                    new object[] { "middle", wide, new Point(900, 700), false, "gif-bubble-middle", 1 },
                    new object[] { "top edge", wide, new Point(900, 40), false, "gif-bubble-top", -1 },
                    new object[] { "left edge", wide, new Point(20, 700), false, null, 1 },
                    new object[] { "right edge", wide, new Point(1900, 700), false, null, 1 },
                    new object[] { "portrait", portrait, new Point(540, 900), false, "gif-bubble-portrait", 1 },
                    new object[] { "portrait top", portrait, new Point(1060, 30), false, null, -1 },
                    new object[] { "long reply", wide, new Point(900, 900), true, "gif-bubble-long", 1 },
                    new object[] { "long reply, small screen", small, new Point(683, 600), true, null, 0 }
                };
                List<string> misses = new List<string>();
                foreach (float scale in new[] { 1f, 1.5f, 2f })
                    foreach (object[] place in places)
                        using (SpeechBox look = new SpeechBox())
                        using (SpeechBox plain = new SpeechBox())
                        {
                            Rectangle area = (Rectangle)place[1];
                            Point head = (Point)place[2], feet = new Point(head.X, head.Y + (int)(240 * scale));
                            string name = (string)place[0], words = (bool)place[3] ? longReply : "Thomas is an absolute legend, choom.";
                            foreach (SpeechBox one in new[] { look, plain })
                            {
                                one.Layer = none;
                                one.State = TalkState.Online;
                                one.Heard = "Kay, what do you think of Thomas?";
                                one.Reply = words;
                                one.Revealed = words.Length;
                            }
                            look.ShowGif(GifFrames.Read(tommas, SpeechBox.GifRoom(scale), scale), "tommas");
                            look.Update(100, scale, head, feet, area);
                            plain.Update(100, scale, head, feet, area);
                            Rectangle bubble = look.Bounds, gifOn = look.GifOnScreen, panelOn = look.PanelOnScreen;
                            string where = name + " at " + (int)(scale * 100) + "%";
                            if (look.Image == null || gifOn.IsEmpty) { misses.Add(where + ": no GIF drawn"); continue; }
                            Color centre = look.Image.GetPixel(gifOn.Left - bubble.Left + gifOn.Width / 2, gifOn.Top - bubble.Top + gifOn.Height / 2);
                            float ratio = gifOn.Width / (float)gifOn.Height;
                            int grew = look.Image.Height - plain.Image.Height;
                            bool flipped = bubble.Top >= head.Y;
                            if (!area.Contains(bubble)) misses.Add(where + ": bubble " + bubble + " leaves " + area);
                            if (!panelOn.Contains(gifOn)) misses.Add(where + ": GIF " + gifOn + " outside its bubble " + panelOn);
                            if (!Green(centre)) misses.Add(where + ": GIF frame not drawn, " + centre);
                            if (Math.Abs(ratio - 4 / 3f) > 0.03f) misses.Add(where + ": GIF lost its shape, " + gifOn.Size);
                            if (gifOn.Width > SpeechBox.GifRoom(scale).Width + 1) misses.Add(where + ": GIF wider than her line, " + gifOn.Width);
                            if (!look.Scrollable && !plain.Scrollable && Math.Abs(grew - gifOn.Height - 8 * scale) > 1.5f) misses.Add(where + ": the bubble grew " + grew + " for a " + gifOn.Height + " GIF");
                            int side = (int)place[5];
                            if (side != 0 && (side < 0) != flipped) misses.Add(where + ": bubble " + bubble + (flipped ? " flipped under her" : " stayed over her") + " with her head at " + head);
                            if (!flipped && bubble.Bottom > head.Y + 1) misses.Add(where + ": bubble " + bubble + " covers her head at " + head);
                            if (flipped && bubble.Top < feet.Y - 1 && bubble.Bottom < area.Bottom) misses.Add(where + ": flipped bubble " + bubble + " sits over her body above " + feet);
                            if (scale == 1.5f && place[4] != null) look.Image.Save(Path.Combine(output, (string)place[4] + ".png"), ImageFormat.Png);
                        }
                if (misses.Count > 0) throw new Exception("Her bubble with a GIF went wrong: " + string.Join(" / ", misses.ToArray()));
                checks.Add("PASS her bubble with a GIF grows to fit it, keeps the GIF's shape no wider than her line, and stays on screen over her head or flipped under her near the top, near the left and right edges, on a portrait 1080 x 1920 monitor and with a long reply on a small screen, at 100%, 150% and 200% (pictures are gif-bubble-middle.png, gif-bubble-top.png, gif-bubble-portrait.png and gif-bubble-long.png)");

                fake += 100;
                GifShelf.Rested();
                System.Collections.Generic.HashSet<string> picked = new System.Collections.Generic.HashSet<string>();
                for (int i = 0; i < 24 && picked.Count < 2; i++)
                {
                    GifShelf.Rested();
                    string any = Hands.Do("send_gif", new ToolArguments());
                    if (!any.StartsWith("Sent \"", StringComparison.Ordinal) || !box.HasGif) throw new Exception("send_gif with no name didn't send one: " + any);
                    picked.Add(box.GifName);
                    DropGif();
                }
                if (!picked.SetEquals(new[] { "party", "wave" })) throw new Exception("send_gif with no name didn't pick at random: " + string.Join(", ", new List<string>(picked).ToArray()));
                checks.Add("PASS send_gif with no name picks one of her GIFs at random");

                string help = SelfKnow.Matching("how do I add gifs for you?") ?? "";
                if (!help.StartsWith("Her GIFs:", StringComparison.Ordinal) || help.IndexOf("Mainframe > Settings > HABITS > Her GIFs", StringComparison.Ordinal) < 0) throw new Exception("Her help didn't say where her GIFs are: " + help);
                Button entry = mainframe.GifsKey;
                if (entry == null || entry.Text != "Her GIFs" || !(entry.AccessibleName ?? "").StartsWith("Her GIFs:", StringComparison.Ordinal)) throw new Exception("Her Mainframe has no Her GIFs key under HABITS.");
                string habits = mainframe.HabitsPicture(Path.Combine(output, "habits-row.png"));
                if (habits != null) throw new Exception(habits);
                typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(entry, new object[] { EventArgs.Empty });
                string shown = null;
                for (int i = 0; i < 150; i++)
                {
                    Application.DoEvents();
                    shown = mainframe.GifsShown;
                    if (shown != null && shown.Contains("party") && shown.Contains("wave")) break;
                    Thread.Sleep(20);
                }
                mainframe.CloseGifs();
                if (shown == null || !shown.Contains("2 of " + GifShelf.Most + " GIFs") || !shown.Contains("party") || !shown.Contains("wave")) throw new Exception("Her GIFs key didn't open a list of her GIFs: " + shown);
                float machine = mainframe.Px(1000) / 1000f;
                string[] adding = { Path.Combine(loose, "cat dance.gif"), notGif };
                File.WriteAllBytes(adding[0], party);
                List<string> wrongs = new List<string>();
                foreach (float zoom in new[] { 1f, 1.5f, 2f })
                {
                    foreach (string file in Directory.GetFiles(shelf)) File.Delete(file);
                    File.WriteAllBytes(Path.Combine(shelf, "party.gif"), party);
                    File.WriteAllBytes(Path.Combine(shelf, "wave.gif"), wave);
                    string wrong = mainframe.GifsAt(zoom / machine, zoom == 1.5f ? null : Path.Combine(output, "gif-window-" + (int)(zoom * 100) + ".png"), adding);
                    if (wrong != null) wrongs.Add((int)(zoom * 100) + "% " + wrong);
                }
                if (wrongs.Count > 0) throw new Exception("The HER GIFS window went wrong: " + string.Join(" / ", wrongs.ToArray()));
                checks.Add("PASS Her GIFs under HABITS opens HER GIFS, which lists her GIFs by name with a count, adds picked .gif files under their own names and says why one was refused, renames one in place (Esc cancels) and removes one on a second click, fitting at 100%, 150% and 200% (pictures are habits-row.png, gif-window-100.png and gif-window-200.png)");
            }
            finally
            {
                DropGif();
                mainframe.CloseGifs();
                GifShelf.Folder = folderWas;
                GifShelf.Now = nowWas;
                GifShelf.Rested();
                Hands.Phoned = false;
                if (shownHere)
                {
                    manualHidden = manualWas;
                    fullScreenHidden = fullWas;
                    ApplyHidden(manualWas || fullWas);
                }
                try { Directory.Delete(folder, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
