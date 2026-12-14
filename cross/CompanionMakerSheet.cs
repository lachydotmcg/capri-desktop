using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        internal CompanionMakerSheet Maker { get; private set; }

        internal void MakeCompanion()
        {
            if (Maker != null) { Maker.WindowState = WindowState.Normal; Maker.Activate(); return; }
            Pet.MakerFrames();
            Maker = new CompanionMakerSheet(this);
            Maker.Closed += delegate { Maker = null; if (Characters != null) Characters.Reload(); };
            ShowSheet(Maker);
        }

        internal sealed class MakerPreview : Control
        {
            internal Bitmap Strip, Over, Art;
            internal int Count = 1, Cell, OverCount = 1, OverCell = -1, Ledge = -1;
            internal CompanionDrawing Drawing;
            internal bool Marking, Boxing, Footing;
            internal string Empty = "";
            internal Action<System.Drawing.RectangleF> Boxed;
            internal Action<System.Drawing.PointF> Pointed;
            internal Action<float> Footed;
            private Point? from;
            private Rect dragging;

            private Rect Fit(double wide, double high)
            {
                double scale = Math.Min((Bounds.Width - 8) / wide, (Bounds.Height - 8) / high);
                return new Rect((Bounds.Width - wide * scale) / 2, (Bounds.Height - high * scale) / 2, wide * scale, high * scale);
            }

            public override void Render(DrawingContext context)
            {
                Rect box = new Rect(Bounds.Size);
                context.DrawRectangle(MainframeTheme.Well, null, box);
                if (Marking && Drawing != null && Art != null) PaintDrawing(context);
                else if (Strip != null)
                {
                    double wide = Strip.PixelSize.Width / (double)Math.Max(1, Count);
                    Rect at = Fit(wide, Strip.PixelSize.Height);
                    if (Ledge >= 0)
                    {
                        double y = at.Top + Ledge * at.Height / Strip.PixelSize.Height;
                        context.DrawLine(new Pen(MainframeTheme.Faint, 1) { DashStyle = DashStyle.Dash }, new Point(4, y), new Point(box.Width - 5, y));
                    }
                    context.DrawImage(Strip, new Rect(Cell * wide, 0, wide, Strip.PixelSize.Height), at);
                    if (Over != null && OverCell >= 0)
                    {
                        double overWide = Over.PixelSize.Width / (double)Math.Max(1, OverCount);
                        context.DrawImage(Over, new Rect(OverCell * overWide, 0, overWide, Over.PixelSize.Height), at);
                    }
                }
                else if (Empty.Length > 0)
                {
                    FormattedText words = MainframeTheme.Words(Empty, 34.0 / 3, false, MainframeTheme.Faint);
                    words.MaxTextWidth = Math.Max(1, box.Width - 32);
                    words.TextAlignment = TextAlignment.Center;
                    context.DrawText(words, new Point(16, (box.Height - words.Height) / 2));
                }
                context.DrawRectangle(null, new Pen(MainframeTheme.WellEdge, 1), box.Deflate(0.5));
            }

            private Rect DrawingArea()
            {
                int high = Drawing.Art.Height;
                double room = Math.Ceiling(Footing ? high * (CompanionDrawing.FeetLowest - 1) : Math.Max(0, Drawing.FeetRow - high));
                Rect fit = Fit(Drawing.Art.Width, high + room);
                return new Rect(fit.Left, fit.Top, fit.Width, fit.Height * high / (high + room));
            }

            private void PaintDrawing(DrawingContext context)
            {
                Rect at = DrawingArea();
                double scale = at.Width / Drawing.Art.Width;
                context.DrawImage(Art, at);
                Pen mark = new Pen(MainframeTheme.Cyan, 2);
                if (Drawing.Eyes.HasValue)
                {
                    System.Drawing.RectangleF eyes = Drawing.Eyes.Value;
                    context.DrawRectangle(null, mark, new Rect(at.Left + eyes.Left * scale, at.Top + eyes.Top * scale, eyes.Width * scale, eyes.Height * scale));
                }
                System.Drawing.PointF mouth = Drawing.Mouth ?? Drawing.MouthGuess;
                double x = at.Left + mouth.X * scale, y = at.Top + mouth.Y * scale;
                Pen lips = Drawing.Mouth.HasValue ? mark : new Pen(MainframeTheme.Cyan, 2) { DashStyle = DashStyle.Dot };
                context.DrawEllipse(null, lips, new Point(x, y), 6, 6);
                context.DrawLine(lips, new Point(x - 9, y), new Point(x + 9, y));
                Pen ground = Drawing.Feet.HasValue ? mark : new Pen(MainframeTheme.Cyan, 2) { DashStyle = DashStyle.Dot };
                double feet = at.Top + Drawing.FeetRow * scale;
                context.DrawLine(ground, new Point(at.Left - 8, feet), new Point(at.Right + 8, feet));
                if (from.HasValue) context.DrawRectangle(null, new Pen(MainframeTheme.Cyan, 1) { DashStyle = DashStyle.Dash }, dragging);
            }

            private System.Drawing.PointF InDrawing(Point at)
            {
                Rect box = DrawingArea();
                double scale = box.Width / Drawing.Art.Width;
                return new System.Drawing.PointF((float)((at.X - box.Left) / scale), (float)((at.Y - box.Top) / scale));
            }

            protected override void OnPointerPressed(PointerPressedEventArgs e)
            {
                base.OnPointerPressed(e);
                if (!Marking || Drawing == null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
                Point at = e.GetPosition(this);
                if (Footing) { if (Footed != null) Program.Guard(delegate { Footed(InDrawing(at).Y); }); return; }
                if (!Boxing) { if (Pointed != null) Program.Guard(delegate { Pointed(Drawing.Inside(InDrawing(at))); }); return; }
                from = at;
                dragging = new Rect(at, at);
                e.Pointer.Capture(this);
            }

            protected override void OnPointerMoved(PointerEventArgs e)
            {
                base.OnPointerMoved(e);
                if (!from.HasValue) return;
                Point at = e.GetPosition(this);
                dragging = new Rect(new Point(Math.Min(from.Value.X, at.X), Math.Min(from.Value.Y, at.Y)), new Point(Math.Max(from.Value.X, at.X), Math.Max(from.Value.Y, at.Y)));
                InvalidateVisual();
            }

            protected override void OnPointerReleased(PointerReleasedEventArgs e)
            {
                base.OnPointerReleased(e);
                if (!from.HasValue) return;
                System.Drawing.PointF one = InDrawing(from.Value), other = InDrawing(e.GetPosition(this));
                from = null;
                e.Pointer.Capture(null);
                if (Boxed != null) Program.Guard(delegate { Boxed(System.Drawing.RectangleF.FromLTRB(Math.Min(one.X, other.X), Math.Min(one.Y, other.Y), Math.Max(one.X, other.X), Math.Max(one.Y, other.Y))); });
            }
        }

        internal sealed class CompanionMakerSheet : MainframeWindow
        {
            internal const int Wide = 640, Tall = 660;
            private sealed class Posed
            {
                internal string Label, Strip, Over;
                internal int Ledge = -1;
            }
            private static readonly Posed[] Poses =
            {
                new Posed { Label = "Standing", Strip = "idle" },
                new Posed { Label = "Talking", Strip = "idle", Over = "idle_mouth" },
                new Posed { Label = "Blink", Strip = "idle_blink" },
                new Posed { Label = "Sitting", Strip = "perch", Ledge = Pet.SeatRow },
                new Posed { Label = "Sitting talk", Strip = "perch_talk", Ledge = Pet.SeatRow },
                new Posed { Label = "Music", Strip = "perch_music", Ledge = Pet.SeatRow },
                new Posed { Label = "Lying", Strip = "laydown", Ledge = Pet.LedgeRow },
                new Posed { Label = "Asleep", Strip = "laydown_sleep", Ledge = Pet.LedgeRow },
                new Posed { Label = "Walk", Strip = "walk" },
                new Posed { Label = "Held", Strip = "dangle" },
                new Posed { Label = "Glitch", Strip = "perch_glitch", Ledge = Pet.SeatRow },
                new Posed { Label = "Arrive", Strip = "perch_arrive", Ledge = Pet.SeatRow },
                new Posed { Label = "Leave", Strip = "perch_leave", Ledge = Pet.SeatRow }
            };
            private static readonly int[] TalkShapes = { 0, 1, 3, 2, 4, 3, 1, 0, 2, 3 };
            private readonly Mainframe frame;
            private readonly CompanionDraft draft = new CompanionDraft();
            private readonly MakerPreview preview;
            private readonly NeonCaption pose, template, skipped, status;
            private readonly NeonButton play, facesLeft, keepBackground, markEyes, markMouth, markFeet, free, eleven, british, wear, save;
            private readonly NeonButton[] styles;
            private readonly NeonEntry name, nicknames, personality, speaker, speed, voiceId;
            private readonly NeonEntry[] greetings = new NeonEntry[3];
            private readonly DispatcherTimer clock = new DispatcherTimer();
            private int posed, frameAt;
            private string sample;
            private bool busy, again, filling;
            private Action after;
            private string replacing, templateAsked;
            private byte[] shownBytes, shownOverBytes;
            private string shownLabel;
            private CompanionDrawing shownDrawing;
            private int shownArtVersion = -1, artVersion;

            internal CompanionMakerSheet(Mainframe owner) : base("Companion maker")
            {
                frame = owner;
                Steered = true;
                FitsScreen = true;
                ShowInTaskbar = false;
                double zoom = Pet.FrameSize(frame.pet.Saved.MainframeSize) == 0 ? 1 : frame.pet.Saved.MainframeSize / 100.0;
                Label("COMPANION MAKER >", 24, 15, 400, 30, MainframeTheme.Rose, 20, true).Display = true;
                Button("", Wide - 50, 20, 26, 22, Close, "Close").Glyph = 2;
                Label("One drawing in, a companion out. Her safety lines always come after theirs.", 28, 50, 584, 18, MainframeTheme.Faint, 34.0 / 3);
                Label("SAMPLES", 28, 78, 64, 18, MainframeTheme.Rose, 34.0 / 3);
                Button(CompanionSamples.Pip.Name, 96, 74, 74, 24, delegate { LoadSample(CompanionSamples.Pip.Name); }, "Start from the sample companion Pip");
                Button(CompanionSamples.Bramble.Name, 176, 74, 90, 24, delegate { LoadSample(CompanionSamples.Bramble.Name); }, "Start from the sample companion Bramble");
                preview = Put(Page, new MakerPreview { Empty = "Pick a drawing: one PNG of them standing, facing right. Or start from Pip or Bramble." }, 28, 104, 300, 330, "Companion preview");
                preview.Boxed = delegate(System.Drawing.RectangleF eyes) { Marked(); draft.MarkEyes(eyes); Remake(); };
                preview.Pointed = delegate(System.Drawing.PointF mouth) { Marked(); draft.MarkMouth(mouth); Remake(); };
                preview.Footed = delegate(float feet) { Marked(); draft.MarkFeet(feet); Remake(); };
                Button("<", 28, 442, 32, 26, delegate { Pose(posed - 1); }, "Previous pose");
                pose = Label("", 64, 446, 132, 20, MainframeTheme.White, MainframeTheme.Size, true);
                pose.Align = TextAlignment.Center;
                Button(">", 200, 442, 32, 26, delegate { Pose(posed + 1); }, "Next pose");
                play = Button("Pause", 238, 442, 90, 26, delegate { Play(!clock.IsEnabled); });
                Button("Drawing...", 28, 476, 146, 26, PickDrawing, "Pick the drawing they're made from");
                facesLeft = Button("Faces left", 182, 476, 146, 26, delegate { Reread(!draft.FacesLeft, draft.KeepBackground); }, "The drawing faces left, so turn it round");
                markEyes = Button("Mark eyes", 28, 508, 96, 26, delegate { Mark(true, false); }, "Drag a box round their eyes so they blink");
                markMouth = Button("Mark mouth", 130, 508, 96, 26, delegate { Mark(false, false); }, "Click their mouth so it moves when they talk");
                markFeet = Button("Mark feet", 232, 508, 96, 26, delegate { Mark(false, true); }, "Click where their feet touch the ground, so they stand on it");
                keepBackground = Button("Keep background", 28, 540, 146, 26, delegate { Reread(draft.FacesLeft, !draft.KeepBackground); }, "Keep the drawing's background instead of taking it away");
                Button("Clear marks", 182, 540, 146, 26, ClearMarks, "Take the eye, mouth and feet marks off");
                status = Label("", 28, 574, 300, 66, MainframeTheme.Faint, 34.0 / 3);
                status.Wrap = status.Top = true;

                Label("NAME", 344, 104, 268, 16, MainframeTheme.Rose, 34.0 / 3);
                name = Field(344, 122, 268, 26, "Their name", "Companion's name");
                name.Box.MaxLength = 32;
                name.Box.TextChanged += delegate { if (filling) return; draft.Rename(name.Box.Text); replacing = null; ShowPersonality(); };
                Label("ALSO ANSWERS TO", 344, 154, 268, 16, MainframeTheme.Rose, 34.0 / 3);
                nicknames = Field(344, 172, 268, 26, "Optional, with commas", "Other names they answer to");
                nicknames.Box.TextChanged += delegate { if (!filling) draft.WakeNames = nicknames.Box.Text; };
                Label("PERSONALITY", 344, 204, 268, 16, MainframeTheme.Rose, 34.0 / 3);
                Button("<", 344, 222, 26, 24, delegate { Template(-1); }, "Previous personality");
                template = Label("", 374, 225, 208, 18, MainframeTheme.White, MainframeTheme.Size, true);
                template.Align = TextAlignment.Center;
                template.Ellipsis = true;
                Button(">", 586, 222, 26, 24, delegate { Template(1); }, "Next personality");
                personality = Field(344, 250, 268, 120, "", "Personality");
                personality.Box.AcceptsReturn = true;
                personality.Box.TextWrapping = TextWrapping.Wrap;
                personality.Box.VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Top;
                personality.Box.MaxLength = 32 * 1024;
                personality.Box.TextChanged += delegate { if (filling) return; draft.Personality = (personality.Box.Text ?? "").Replace("\r\n", "\n"); templateAsked = null; ShowSkipped(); };
                skipped = Label("", 344, 374, 268, 16, MainframeTheme.Faint, 34.0 / 3);
                Label("GREETINGS", 344, 394, 268, 16, MainframeTheme.Rose, 34.0 / 3);
                string[] cues = { "Morning greeting", "Late at night", "Any other time" };
                for (int i = 0; i < 3; i++)
                {
                    int line = i;
                    greetings[i] = Field(344, 412 + i * 28, 268, 24, cues[i], cues[i] + " greeting");
                    greetings[i].Box.MaxLength = 120;
                    greetings[i].Box.TextChanged += delegate { if (!filling) draft.Greetings[line] = greetings[line].Box.Text; };
                }
                Label("VOICE", 344, 500, 268, 16, MainframeTheme.Rose, 34.0 / 3);
                free = Button("Free voice", 344, 518, 130, 24, delegate { Voice(false); }, "Use the free voice");
                eleven = Button("ElevenLabs", 482, 518, 130, 24, delegate { Voice(true); }, "Use an ElevenLabs voice");
                styles = new NeonButton[CompanionDraft.Voices.Length];
                int[] lefts = { 344, 434, 524 }, widths = { 84, 84, 88 };
                for (int i = 0; i < styles.Length; i++)
                {
                    KeyValuePair<string, int> style = CompanionDraft.Voices[i];
                    styles[i] = Button(style.Key, lefts[i], 548, widths[i], 24, delegate { speaker.Box.Text = style.Value.ToString(CultureInfo.InvariantCulture); }, "Free voice style " + style.Key + ", speaker " + style.Value);
                }
                speaker = Field(344, 578, 84, 24, "Speaker", "Free voice speaker, 0 to 199");
                speaker.Box.MaxLength = 3;
                speed = Field(434, 578, 84, 24, "Speed", "Free voice speed, 0.5 to 2");
                speed.Box.MaxLength = 4;
                british = Button("British", 524, 578, 88, 24, delegate { draft.British = !draft.British; british.Picked = draft.British; british.InvalidateVisual(); }, "Speak with a British accent");
                voiceId = Field(344, 548, 268, 24, "ElevenLabs voice ID", "ElevenLabs voice ID");
                voiceId.Box.MaxLength = 40;
                wear = Button("Make and wear", 344, 612, 130, 28, delegate { Later(Wear); }, "Make this companion and put it on instead of Capri");
                wear.Accent = MainframeTheme.Cyan;
                wear.Loud = true;
                save = Button("Save pack...", 482, 612, 130, 28, delegate { Later(delegate { Save(null); }); }, "Save this companion as a pack file to share");
                clock.Tick += delegate { Program.Guard(Step); };
                Closed += delegate { clock.Stop(); Drop(); draft.Dispose(); };
                Fill();
                Pose(0);
                Play(Program.Smoke == null);
                Opened += delegate { Fit(Wide, Tall, zoom); };
                Fit(Wide, Tall, zoom);
            }

            private NeonCaption Label(string text, int x, int y, int width, int height, IBrush brush, double size = MainframeTheme.Size, bool bold = false)
            {
                return Put(Page, new NeonCaption { Text = text, Ink = brush, Size = size, Bold = bold }, x, y, width, height);
            }

            private NeonButton Button(string text, int x, int y, int width, int height, Action action, string label = null)
            {
                NeonButton button = Put(Page, new NeonButton { Text = text }, x, y, width, height, label ?? text);
                button.Click += delegate { Program.Guard(action); };
                return button;
            }

            private NeonEntry Field(int x, int y, int width, int height, string cue, string label)
            {
                return Put(Page, new NeonEntry(cue), x, y, width, height, label);
            }

            private static void Pick(NeonButton button, bool on) { button.Picked = on; button.InvalidateVisual(); }

            protected override bool PageKey(Key key)
            {
                if (FocusManager?.GetFocusedElement() is TextBox) return false;
                if (key == Avalonia.Input.Key.PageUp || key == Avalonia.Input.Key.PageDown) { Pose(posed + (key == Avalonia.Input.Key.PageUp ? -1 : 1)); return true; }
                return false;
            }

            internal string Said { get { return status.Text; } }
            internal string Showing { get { return Poses[posed].Label + " " + (frameAt + 1) + "/" + preview.Count; } }
            internal CompanionDraft Draft { get { return draft; } }
            internal bool Busy { get { return busy; } }
            internal bool ShowsStrip { get { return preview.Strip != null; } }

            private void Say(string text, bool trouble)
            {
                status.Ink = trouble ? MainframeTheme.Rose : MainframeTheme.Faint;
                status.Text = text;
                status.InvalidateVisual();
            }

            private void Fill()
            {
                filling = true;
                try
                {
                    name.Box.Text = draft.Name;
                    nicknames.Box.Text = draft.WakeNames;
                    personality.Box.Text = draft.Personality ?? "";
                    for (int i = 0; i < 3; i++) greetings[i].Box.Text = draft.Greetings[i] ?? "";
                    speaker.Box.Text = draft.Speaker.ToString(CultureInfo.InvariantCulture);
                    speed.Box.Text = draft.Speed.ToString("0.0#", CultureInfo.InvariantCulture);
                    voiceId.Box.Text = draft.VoiceId;
                }
                finally { filling = false; }
                template.Text = draft.Template >= 0 ? CompanionDraft.Templates[draft.Template].Name : "";
                Pick(facesLeft, draft.FacesLeft);
                Pick(keepBackground, draft.KeepBackground);
                Pick(british, draft.British);
                Voice(draft.ElevenLabs);
                ShowSkipped();
                Ready();
            }

            private void ShowPersonality()
            {
                if ((personality.Box.Text ?? "") == (draft.Personality ?? "")) return;
                filling = true;
                try { personality.Box.Text = draft.Personality ?? ""; }
                finally { filling = false; }
                ShowSkipped();
            }

            private void ShowSkipped()
            {
                int count = draft.Skipped;
                skipped.Ink = count > 0 ? MainframeTheme.Rose : MainframeTheme.Faint;
                skipped.Text = count == 0 ? "Her safety lines go after this." : count + (count == 1 ? " line" : " lines") + " will be skipped for going against her safety lines.";
                skipped.InvalidateVisual();
            }

            private void Template(int by)
            {
                int next = draft.Template + by;
                if (draft.Edited && templateAsked == null)
                {
                    templateAsked = "asked";
                    Say("Press again to replace your edits with the next personality.", true);
                    return;
                }
                templateAsked = null;
                draft.UseTemplate(next);
                Fill();
                Say(CompanionDraft.Templates[draft.Template].Name + ": edit it as much as you like.", false);
            }

            private void Voice(bool elevenLabs)
            {
                draft.ElevenLabs = elevenLabs;
                Pick(free, !elevenLabs);
                Pick(eleven, elevenLabs);
                foreach (NeonButton style in styles) style.IsVisible = !elevenLabs;
                speaker.IsVisible = speed.IsVisible = british.IsVisible = !elevenLabs;
                voiceId.IsVisible = elevenLabs;
            }

            private void Pose(int index)
            {
                posed = (index % Poses.Length + Poses.Length) % Poses.Length;
                frameAt = 0;
                pose.Text = Poses[posed].Label;
                pose.InvalidateVisual();
                ShowStrip();
            }

            private void Play(bool on)
            {
                if (on) clock.Start(); else clock.Stop();
                play.Text = on ? "Pause" : "Play";
            }

            private void Step()
            {
                if (preview.Strip == null || preview.Marking) return;
                frameAt = (frameAt + 1) % Math.Max(1, preview.Count);
                preview.Cell = frameAt;
                if (preview.Over != null) preview.OverCell = TalkShapes[frameAt / 3 % TalkShapes.Length];
                preview.InvalidateVisual();
            }

            private void Drop()
            {
                if (preview.Strip != null) preview.Strip.Dispose();
                if (preview.Over != null) preview.Over.Dispose();
                preview.Strip = preview.Over = null;
                shownBytes = shownOverBytes = null;
                shownLabel = null;
            }

            private static Bitmap Decode(byte[] png)
            {
                using (MemoryStream bytes = new MemoryStream(png)) return new Bitmap(bytes);
            }

            private void ShowArt()
            {
                if (shownDrawing == draft.Drawing && shownArtVersion == artVersion) return;
                if (preview.Art != null) preview.Art.Dispose();
                preview.Art = draft.Drawing == null ? null : Decode(CompanionBody.Png(draft.Drawing.Art));
                shownDrawing = draft.Drawing;
                shownArtVersion = artVersion;
            }

            private void ShowStrip()
            {
                Posed shown = Poses[posed];
                byte[] strip, over = null;
                bool has = draft.Strips.TryGetValue(shown.Strip + ".png", out strip) && (shown.Over == null || draft.Strips.TryGetValue(shown.Over + ".png", out over));
                if (!has || !ReferenceEquals(strip, shownBytes) || !ReferenceEquals(over, shownOverBytes) || shown.Label != shownLabel)
                {
                    Drop();
                    if (has)
                    {
                        preview.Strip = Decode(strip);
                        if (over != null) preview.Over = Decode(over);
                        shownBytes = strip;
                        shownOverBytes = over;
                        shownLabel = shown.Label;
                    }
                }
                Clip clip = null;
                foreach (Clip each in frame.pet.Clips) if (each.Title == shown.Strip) clip = each;
                preview.Count = Math.Max(1, Mods.OwnFramesOf(shown.Strip));
                preview.OverCount = Math.Max(1, Mods.OwnFramesOf(shown.Over ?? ""));
                preview.OverCell = preview.Over == null ? -1 : 0;
                preview.Ledge = shown.Ledge;
                frameAt = Math.Min(frameAt, preview.Count - 1);
                preview.Cell = frameAt;
                preview.Drawing = draft.Drawing;
                ShowArt();
                clock.Interval = TimeSpan.FromMilliseconds(Math.Max(15, (int)Math.Round(1000 / (clip == null ? 24 : clip.OwnFps))));
                preview.InvalidateVisual();
            }

            private void Ready()
            {
                wear.IsEnabled = save.IsEnabled = !busy;
                markEyes.IsEnabled = markMouth.IsEnabled = markFeet.IsEnabled = facesLeft.IsEnabled = keepBackground.IsEnabled = draft.Drawing != null && !busy;
                Pick(markEyes, preview.Marking && preview.Boxing);
                Pick(markMouth, preview.Marking && !preview.Boxing && !preview.Footing);
                Pick(markFeet, preview.Marking && preview.Footing);
            }

            private static void Run(Action work) { Task.Run(delegate { Program.Guard(work); }); }

            private static void Back(Action step) { Dispatcher.UIThread.Post(delegate { Program.Guard(step); }); }

            internal void LoadSample(string which)
            {
                if (busy) { Say("Still drawing. Try again in a moment.", true); return; }
                CompanionSamples.Load(draft, CompanionSamples.Named(which));
                sample = CompanionSamples.Named(which).Name;
                replacing = null;
                artVersion++;
                Fill();
                Say("Loaded " + sample + ". Change anything, then make and wear them.", false);
                Remake();
            }

            private async void PickDrawing()
            {
                try
                {
                    if (!StorageProvider.CanOpen) { Say("Couldn't open the file picker.", true); return; }
                    IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                    {
                        Title = "Pick their drawing", AllowMultiple = false,
                        FileTypeFilter = new[] { new FilePickerFileType("Drawings") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg" } } }
                    });
                    string path = files.Count == 0 ? null : files[0].TryGetLocalPath();
                    foreach (IStorageFile file in files) file.Dispose();
                    if (path != null) Program.Guard(delegate { UseFile(path); });
                }
                catch (Exception) { Say("Couldn't open the file picker.", true); }
            }

            internal void UseFile(string file)
            {
                if (busy) { Say("Still drawing. Try again in a moment.", true); return; }
                bool keep = draft.KeepBackground, left = draft.FacesLeft;
                Say("Reading " + Path.GetFileName(file) + "...", false);
                busy = true;
                Ready();
                Run(delegate
                {
                    CompanionDrawing read = null;
                    string trouble = null;
                    try { read = CompanionDrawing.Read(file, keep, left); }
                    catch (ModException error) { trouble = error.Message; }
                    catch (IOException error) { trouble = "Couldn't read that picture: " + error.Message; }
                    catch (UnauthorizedAccessException error) { trouble = "Couldn't read that picture: " + error.Message; }
                    catch (OutOfMemoryException) { trouble = "That picture is too big to read. Save a smaller copy and try again."; }
                    Back(delegate
                    {
                        busy = false;
                        if (trouble != null) { Say(trouble, true); Ready(); return; }
                        sample = null;
                        draft.Picture = file;
                        draft.UseDrawing(read, false);
                        artVersion++;
                        Say(Path.GetFileName(file) + (read.Keyed ? ", background taken away." : ".") + " Mark the eyes so they blink, and the mouth so they talk. If their feet aren't at the bottom, mark where they stand.", false);
                        Remake();
                    });
                });
            }

            private void Reread(bool left, bool keep)
            {
                if (busy || draft.Drawing == null) return;
                CompanionDrawing read;
                try
                {
                    if (sample != null)
                        using (CapriDesktop.Gdi.Bitmap canvas = CompanionSamples.Draw(CompanionSamples.Named(sample))) read = CompanionDrawing.From(canvas, keep, left);
                    else read = CompanionDrawing.Read(draft.Picture, keep, left);
                }
                catch (ModException error) { Say(error.Message, true); return; }
                catch (IOException error) { Say("Couldn't read that picture again: " + error.Message, true); return; }
                catch (UnauthorizedAccessException error) { Say("Couldn't read that picture again: " + error.Message, true); return; }
                draft.FacesLeft = left;
                draft.KeepBackground = keep;
                draft.UseDrawing(read, true);
                artVersion++;
                Pick(facesLeft, left);
                Pick(keepBackground, keep);
                Remake();
            }

            private void Mark(bool eyes, bool feet)
            {
                if (draft.Drawing == null) return;
                bool same = preview.Marking && preview.Boxing == eyes && preview.Footing == feet;
                preview.Marking = !same;
                preview.Boxing = eyes;
                preview.Footing = feet;
                preview.Drawing = draft.Drawing;
                ShowArt();
                preview.Cursor = preview.Marking ? new Cursor(StandardCursorType.Cross) : Cursor.Default;
                Say(same ? "" : feet ? "Click where their feet touch the ground. Click a little below the drawing to make them float." : eyes ? "Drag a box round both eyes on the drawing." : "Click the middle of their mouth on the drawing.", false);
                Ready();
                preview.InvalidateVisual();
            }

            private void Marked()
            {
                preview.Marking = false;
                preview.Cursor = Cursor.Default;
            }

            private void ClearMarks()
            {
                if (draft.Drawing == null) return;
                Marked();
                draft.MarkEyes(null);
                draft.MarkMouth(null);
                draft.MarkFeet(null);
                Remake();
            }

            internal void Mark(System.Drawing.RectangleF? eyes, System.Drawing.PointF? mouth)
            {
                draft.MarkEyes(eyes);
                draft.MarkMouth(mouth);
                Remake();
            }

            private void Remake()
            {
                if (busy) { again = true; return; }
                CompanionDraft.Job job = draft.Next();
                if (job == null)
                {
                    Ready();
                    ShowStrip();
                    Action next = after;
                    after = null;
                    if (next != null) next();
                    return;
                }
                busy = true;
                again = false;
                Ready();
                Run(delegate
                {
                    Dictionary<string, byte[]> made = null;
                    string trouble = null;
                    try
                    {
                        made = CompanionDraft.Make(job, delegate(int done, int total, string strip)
                        {
                            if (strip != null) Back(delegate { if (busy) Say("Drawing " + strip.Replace('_', ' ') + " (" + (done + 1) + " of " + total + ")...", false); });
                        });
                    }
                    catch (ModException error) { trouble = error.Message; }
                    catch (OutOfMemoryException) { trouble = "Ran out of memory drawing them. Try a smaller drawing."; }
                    catch (ArgumentException error) { trouble = "Couldn't draw them: " + error.Message; }
                    Back(delegate
                    {
                        busy = false;
                        if (trouble != null) { after = null; Say(trouble, true); Ready(); return; }
                        bool kept = draft.Take(job, made);
                        if (kept && !again && after == null) Say(draft.Name.Trim().Length > 0 ? draft.Name.Trim() + " is drawn. Make and wear them, or save the pack." : "Drawn. Name them, then make and wear them.", false);
                        Remake();
                    });
                });
            }

            private void Later(Action step)
            {
                if (draft.Drawing == null) { Say("Pick a drawing first, or start from Pip or Bramble.", true); return; }
                if (!ReadVoice()) return;
                after = step;
                if (!busy) Remake();
                else Say("Still drawing. It'll go on as soon as it's done.", false);
            }

            private bool ReadVoice()
            {
                if (draft.ElevenLabs) { draft.VoiceId = (voiceId.Box.Text ?? "").Trim(); return true; }
                int number;
                double rate;
                if (!int.TryParse((speaker.Box.Text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number)) { Say("The speaker has to be a number from 0 to 199.", true); return false; }
                if (!double.TryParse((speed.Box.Text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out rate)) { Say("The speed has to be a number from 0.5 to 2.", true); return false; }
                draft.Speaker = number;
                draft.Speed = rate;
                return true;
            }

            private bool Allowed()
            {
                try { draft.Check(); }
                catch (ModException error) { Say(error.Message, true); return false; }
                string refused;
                Mod same = CompanionDraft.Clash(frame.pet.ModList, draft.Id, out refused);
                if (refused != null) { Say(refused, true); return false; }
                if (same != null && replacing != draft.Id)
                {
                    replacing = draft.Id;
                    Say("Press again to replace " + same.File.Name + ".", true);
                    return false;
                }
                replacing = null;
                return true;
            }

            internal void Wear()
            {
                if (!Allowed()) return;
                string folder = null;
                try
                {
                    string file;
                    folder = draft.WriteTemporary(out file);
                    bool worn = frame.ImportMod(file);
                    Mod mod = frame.pet.ModList.All.Find(each => each.Pack != null && each.File.Id == draft.Id);
                    Say(worn && mod != null ? Mods.CompanionSays(mod) : "Couldn't put them on. Your mods page says why.", !worn || mod == null);
                }
                catch (ModException error) { Say(error.Message, true); }
                catch (IOException error) { Say("Couldn't make that pack: " + error.Message, true); }
                catch (UnauthorizedAccessException error) { Say("Couldn't make that pack: " + error.Message, true); }
                finally
                {
                    try { if (folder != null && Directory.Exists(folder)) Directory.Delete(folder, true); }
                    catch (IOException error) { Brain.Log("mods", -1, error.Message); }
                    catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
                }
            }

            internal async void Save(string file)
            {
                try { draft.Check(); }
                catch (ModException error) { Say(error.Message, true); return; }
                if (file == null)
                {
                    try
                    {
                        if (!StorageProvider.CanSave) { Say("Couldn't open the save picker.", true); return; }
                        IStorageFile picked = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                        {
                            Title = "Save your companion", SuggestedFileName = draft.Id + Mods.CompanionExtension, DefaultExtension = Mods.CompanionExtension.TrimStart('.'),
                            FileTypeChoices = new[] { new FilePickerFileType("Capri companions") { Patterns = new[] { "*" + Mods.CompanionExtension } } }
                        });
                        if (picked == null) return;
                        file = picked.TryGetLocalPath();
                        picked.Dispose();
                    }
                    catch (Exception) { Say("Couldn't open the save picker.", true); return; }
                    if (file == null) { Say("Save it to a folder on this PC.", true); return; }
                }
                try
                {
                    draft.Write(file);
                    Say("Saved " + Path.GetFileName(file) + ". Import it on any Capri, or share it in the mods directory.", false);
                }
                catch (ModException error) { Say(error.Message, true); }
                catch (IOException error) { Say("Couldn't save that pack: " + error.Message, true); }
                catch (UnauthorizedAccessException error) { Say("Couldn't save that pack: " + error.Message, true); }
            }

            internal void Press(Action step) { Later(step); }

            internal void Refill() { Fill(); }

            internal void Pick(string label)
            {
                int at = Array.FindIndex(Poses, each => each.Label == label);
                if (at >= 0) Pose(at);
            }
        }
    }
}
