using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        private void MakeCompanion()
        {
            using (CompanionMakerSheet sheet = new CompanionMakerSheet(this, SheetZoom(CompanionMakerSheet.Wide, CompanionMakerSheet.Tall))) sheet.ShowDialog(this);
        }

        // The maker's preview: a strip playing with a dashed line where her ledge is, or the drawing itself while its eyes or
        // mouth are being marked.
        private sealed class MakerPreview : Control
        {
            internal Bitmap Strip, Over;
            internal int Count = 1, Cell, OverCount = 1, OverCell = -1, Ledge = -1;
            internal CompanionDrawing Drawing;
            internal bool Marking, Boxing, Footing;
            internal string Empty = "";
            internal Action<RectangleF> Boxed;
            internal Action<PointF> Pointed;
            internal Action<float> Footed;
            private Point? from;
            private Rectangle dragging;

            internal MakerPreview()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Well;
                AccessibleRole = AccessibleRole.Animation;
            }

            private RectangleF Fit(int wide, int high)
            {
                float scale = Math.Min((Width - 8) / (float)wide, (Height - 8) / (float)high);
                return new RectangleF((Width - wide * scale) / 2, (Height - high * scale) / 2, wide * scale, high * scale);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                using (Brush fill = new SolidBrush(Well)) g.FillRectangle(fill, ClientRectangle);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                if (Marking && Drawing != null) PaintDrawing(g);
                else if (Strip != null)
                {
                    int wide = Strip.Width / Math.Max(1, Count);
                    RectangleF at = Fit(wide, Strip.Height);
                    if (Ledge >= 0)
                        using (Pen dash = new Pen(Faint, 1) { DashStyle = DashStyle.Dash })
                        {
                            float y = at.Top + Ledge * at.Height / Strip.Height;
                            g.DrawLine(dash, 4, y, Width - 5, y);
                        }
                    g.DrawImage(Strip, at, new RectangleF(Cell * wide, 0, wide, Strip.Height), GraphicsUnit.Pixel);
                    if (Over != null && OverCell >= 0)
                    {
                        int overWide = Over.Width / Math.Max(1, OverCount);
                        g.DrawImage(Over, at, new RectangleF(OverCell * overWide, 0, overWide, Over.Height), GraphicsUnit.Pixel);
                    }
                }
                else if (Empty.Length > 0) TextRenderer.DrawText(g, Empty, Font, Rectangle.Inflate(ClientRectangle, -16, -16), Faint, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                using (Pen rim = new Pen(WellEdge)) g.DrawRectangle(rim, 0, 0, Width - 1, Height - 1);
            }

            private RectangleF DrawingArea()
            {
                int high = Drawing.Art.Height, room = (int)Math.Ceiling(Footing ? high * (CompanionDrawing.FeetLowest - 1) : Math.Max(0, Drawing.FeetRow - high));
                RectangleF fit = Fit(Drawing.Art.Width, high + room);
                return new RectangleF(fit.Left, fit.Top, fit.Width, fit.Height * high / (high + room));
            }

            private void PaintDrawing(Graphics g)
            {
                RectangleF at = DrawingArea();
                float scale = at.Width / Drawing.Art.Width;
                g.DrawImage(Drawing.Art, at);
                using (Pen mark = new Pen(Cyan, 2))
                {
                    if (Drawing.Eyes.HasValue)
                    {
                        RectangleF eyes = Drawing.Eyes.Value;
                        g.DrawRectangle(mark, at.Left + eyes.Left * scale, at.Top + eyes.Top * scale, eyes.Width * scale, eyes.Height * scale);
                    }
                    PointF mouth = Drawing.Mouth ?? Drawing.MouthGuess;
                    float x = at.Left + mouth.X * scale, y = at.Top + mouth.Y * scale;
                    if (!Drawing.Mouth.HasValue) mark.DashStyle = DashStyle.Dot;
                    g.DrawEllipse(mark, x - 6, y - 6, 12, 12);
                    g.DrawLine(mark, x - 9, y, x + 9, y);
                }
                using (Pen ground = new Pen(Cyan, 2))
                {
                    if (!Drawing.Feet.HasValue) ground.DashStyle = DashStyle.Dot;
                    float feet = at.Top + Drawing.FeetRow * scale;
                    g.DrawLine(ground, at.Left - 8, feet, at.Right + 8, feet);
                }
                if (from.HasValue)
                    using (Pen drag = new Pen(Cyan, 1) { DashStyle = DashStyle.Dash }) g.DrawRectangle(drag, dragging);
            }

            private PointF InDrawing(Point at)
            {
                RectangleF box = DrawingArea();
                float scale = box.Width / Drawing.Art.Width;
                return new PointF((at.X - box.Left) / scale, (at.Y - box.Top) / scale);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (!Marking || Drawing == null || e.Button != MouseButtons.Left) return;
                if (Footing) { if (Footed != null) Footed(InDrawing(e.Location).Y); return; }
                if (!Boxing) { if (Pointed != null) Pointed(Drawing.Inside(InDrawing(e.Location))); return; }
                from = e.Location;
                dragging = new Rectangle(e.Location, Size.Empty);
                Capture = true;
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (!from.HasValue) return;
                dragging = Rectangle.FromLTRB(Math.Min(from.Value.X, e.X), Math.Min(from.Value.Y, e.Y), Math.Max(from.Value.X, e.X), Math.Max(from.Value.Y, e.Y));
                Invalidate();
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (!from.HasValue) return;
                PointF one = InDrawing(from.Value), other = InDrawing(e.Location);
                from = null;
                Capture = false;
                if (Boxed != null) Boxed(RectangleF.FromLTRB(Math.Min(one.X, other.X), Math.Min(one.Y, other.Y), Math.Max(one.X, other.X), Math.Max(one.Y, other.Y)));
            }
        }

        private sealed class CompanionMakerSheet : ModSheet
        {
            internal const int Wide = 640, Tall = 660;
            // What the pose stepper plays: a strip, an overlay on it, and the ledge row to dash.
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
                new Posed { Label = "Sitting", Strip = "perch", Ledge = Companion.SeatRow },
                new Posed { Label = "Sitting talk", Strip = "perch_talk", Ledge = Companion.SeatRow },
                new Posed { Label = "Music", Strip = "perch_music", Ledge = Companion.SeatRow },
                new Posed { Label = "Lying", Strip = "laydown", Ledge = Companion.LedgeRow },
                new Posed { Label = "Asleep", Strip = "laydown_sleep", Ledge = Companion.LedgeRow },
                new Posed { Label = "Walk", Strip = "walk" },
                new Posed { Label = "Held", Strip = "dangle" },
                new Posed { Label = "Glitch", Strip = "perch_glitch", Ledge = Companion.SeatRow },
                new Posed { Label = "Arrive", Strip = "perch_arrive", Ledge = Companion.SeatRow },
                new Posed { Label = "Leave", Strip = "perch_leave", Ledge = Companion.SeatRow }
            };
            private static readonly int[] TalkShapes = { 0, 1, 3, 2, 4, 3, 1, 0, 2, 3 };
            private readonly CompanionDraft draft = new CompanionDraft();
            private readonly MakerPreview preview = new MakerPreview();
            private readonly Label pose, template, skipped, status;
            private readonly Key play, facesLeft, keepBackground, markEyes, markMouth, markFeet, free, eleven, british, wear, save;
            private readonly Key[] styles;
            private readonly Entry name, nicknames, personality, speaker, speed, voiceId;
            private readonly Entry[] greetings = new Entry[3];
            private readonly Timer clock = new Timer();
            private int posed, frame;
            private string sample;
            private bool busy, again, filling;
            private Action after;
            private string replacing, templateAsked;
            private Bitmap shownStrip, shownOver;
            private byte[] shownBytes, shownOverBytes;
            private string shownLabel;

            internal CompanionMakerSheet(Mainframe owner, float zoom) : base(owner, zoom, "Companion maker", "COMPANION MAKER >", Wide, Tall)
            {
                Words("One drawing in, a companion out. Her safety lines always come after theirs.", 28, 50, 584, 18, Small(), Faint);
                Words("SAMPLES", 28, 78, 64, 18, Small(), Rose);
                Make(CompanionSamples.Pip.Name, 96, 74, 74, 24, delegate { LoadSample(CompanionSamples.Pip.Name); }).AccessibleName = "Start from the sample companion Pip";
                Make(CompanionSamples.Bramble.Name, 176, 74, 90, 24, delegate { LoadSample(CompanionSamples.Bramble.Name); }).AccessibleName = "Start from the sample companion Bramble";
                preview.Bounds = Box(28, 104, 300, 330);
                preview.Empty = "Pick a drawing: one PNG of them standing, facing right. Or start from Pip or Bramble.";
                preview.Font = Small();
                preview.Boxed = delegate(RectangleF eyes) { Marked(); draft.MarkEyes(eyes); Remake(); };
                preview.Pointed = delegate(PointF mouth) { Marked(); draft.MarkMouth(mouth); Remake(); };
                preview.Footed = delegate(float feet) { Marked(); draft.MarkFeet(feet); Remake(); };
                Controls.Add(preview);
                Make("<", 28, 442, 32, 26, delegate { Pose(posed - 1); }).AccessibleName = "Previous pose";
                pose = Words("", 64, 446, 132, 20, Type(10f * Zoom, true), White);
                Make(">", 200, 442, 32, 26, delegate { Pose(posed + 1); }).AccessibleName = "Next pose";
                play = Make("Pause", 238, 442, 90, 26, delegate { Play(!clock.Enabled); });
                Make("Drawing...", 28, 476, 146, 26, delegate { PickDrawing(); }).AccessibleName = "Pick the drawing they're made from";
                facesLeft = Make("Faces left", 182, 476, 146, 26, delegate { Reread(!draft.FacesLeft, draft.KeepBackground); });
                facesLeft.StateValue = true;
                facesLeft.AccessibleName = "The drawing faces left, so turn it round";
                markEyes = Make("Mark eyes", 28, 508, 96, 26, delegate { Mark(true, false); });
                markEyes.AccessibleName = "Drag a box round their eyes so they blink";
                markMouth = Make("Mark mouth", 130, 508, 96, 26, delegate { Mark(false, false); });
                markMouth.AccessibleName = "Click their mouth so it moves when they talk";
                markFeet = Make("Mark feet", 232, 508, 96, 26, delegate { Mark(false, true); });
                markFeet.AccessibleName = "Click where their feet touch the ground, so they stand on it";
                keepBackground = Make("Keep background", 28, 540, 146, 26, delegate { Reread(draft.FacesLeft, !draft.KeepBackground); });
                keepBackground.StateValue = true;
                keepBackground.AccessibleName = "Keep the drawing's background instead of taking it away";
                Make("Clear marks", 182, 540, 146, 26, delegate { ClearMarks(); }).AccessibleName = "Take the eye, mouth and feet marks off";
                status = Words("", 28, 574, 300, 66, Small(), Faint);

                Words("NAME", 344, 104, 268, 16, Small(), Rose);
                name = Field(344, 122, 268, 26, "Their name", "Companion's name");
                name.Box.MaxLength = 32;
                name.Box.TextChanged += delegate { if (filling) return; draft.Rename(name.Box.Text); replacing = null; ShowPersonality(); };
                Words("ALSO ANSWERS TO", 344, 154, 268, 16, Small(), Rose);
                nicknames = Field(344, 172, 268, 26, "Optional, with commas", "Other names they answer to");
                nicknames.Box.TextChanged += delegate { if (!filling) draft.WakeNames = nicknames.Box.Text; };
                Words("PERSONALITY", 344, 204, 268, 16, Small(), Rose);
                Make("<", 344, 222, 26, 24, delegate { Template(-1); }).AccessibleName = "Previous personality";
                template = Words("", 374, 225, 208, 18, Type(9.5f * Zoom, true), White);
                Make(">", 586, 222, 26, 24, delegate { Template(1); }).AccessibleName = "Next personality";
                personality = Field(344, 250, 268, 120, "", "Personality");
                personality.Box.Multiline = true;
                personality.Box.AcceptsReturn = true;
                personality.Box.ScrollBars = ScrollBars.Vertical;
                personality.Box.MaxLength = 32 * 1024;
                personality.Box.TextChanged += delegate { if (filling) return; draft.Personality = personality.Box.Text.Replace("\r\n", "\n"); templateAsked = null; ShowSkipped(); };
                skipped = Words("", 344, 374, 268, 16, Small(), Faint);
                Words("GREETINGS", 344, 394, 268, 16, Small(), Rose);
                string[] cues = { "Morning greeting", "Late at night", "Any other time" };
                for (int i = 0; i < 3; i++)
                {
                    int line = i;
                    greetings[i] = Field(344, 412 + i * 28, 268, 24, cues[i], cues[i] + " greeting");
                    greetings[i].Box.MaxLength = 120;
                    greetings[i].Box.TextChanged += delegate { if (!filling) draft.Greetings[line] = greetings[line].Box.Text; };
                }
                Words("VOICE", 344, 500, 268, 16, Small(), Rose);
                free = Make("Free voice", 344, 518, 130, 24, delegate { Voice(false); });
                free.AccessibleName = "Use the free voice";
                eleven = Make("ElevenLabs", 482, 518, 130, 24, delegate { Voice(true); });
                eleven.AccessibleName = "Use an ElevenLabs voice";
                styles = new Key[CompanionDraft.Voices.Length];
                int[] lefts = { 344, 434, 524 }, widths = { 84, 84, 88 };
                for (int i = 0; i < styles.Length; i++)
                {
                    KeyValuePair<string, int> style = CompanionDraft.Voices[i];
                    styles[i] = Make(style.Key, lefts[i], 548, widths[i], 24, delegate { speaker.Box.Text = style.Value.ToString(CultureInfo.InvariantCulture); });
                    styles[i].AccessibleName = "Free voice style " + style.Key + ", speaker " + style.Value;
                }
                speaker = Field(344, 578, 84, 24, "Speaker", "Free voice speaker, 0 to 199");
                speaker.Box.MaxLength = 3;
                speed = Field(434, 578, 84, 24, "Speed", "Free voice speed, 0.5 to 2");
                speed.Box.MaxLength = 4;
                british = Make("British", 524, 578, 88, 24, delegate { draft.British = !draft.British; british.Pick(draft.British); });
                british.StateValue = true;
                british.AccessibleName = "Speak with a British accent";
                voiceId = Field(344, 548, 268, 24, "ElevenLabs voice ID", "ElevenLabs voice ID");
                voiceId.Box.MaxLength = 40;
                wear = Make("Make and wear", 344, 612, 130, 28, delegate { Later(Wear); });
                wear.Accent = Cyan;
                wear.Loud = true;
                wear.AccessibleName = "Make this companion and put it on instead of Capri";
                save = Make("Save pack...", 482, 612, 130, 28, delegate { Later(delegate { Save(null); }); });
                save.AccessibleName = "Save this companion as a pack file to share";
                clock.Tick += delegate { Step(); };
                FormClosed += delegate { clock.Stop(); clock.Dispose(); Drop(); draft.Dispose(); };
                Fill();
                Pose(0);
                Play(true);
                Frame.Fit(this);
            }

            private Entry Field(int x, int y, int width, int height, string cue, string label)
            {
                Entry made = new Entry { Bounds = Box(x, y, width, height), Cue = cue };
                made.Box.AccessibleName = made.AccessibleName = label;
                Controls.Add(made);
                return made;
            }

            internal string Said { get { return status.Text; } }
            internal string Showing { get { return Poses[posed].Label + " " + (frame + 1) + "/" + preview.Count; } }
            internal CompanionDraft Draft { get { return draft; } }
            internal bool Busy { get { return busy; } }

            private void Say(string text, bool trouble)
            {
                status.ForeColor = trouble ? Rose : Faint;
                status.Text = text;
            }

            // Puts the draft into the boxes without each box writing itself back.
            private void Fill()
            {
                filling = true;
                try
                {
                    name.Box.Text = draft.Name;
                    nicknames.Box.Text = draft.WakeNames;
                    personality.Box.Text = Lines(draft.Personality);
                    for (int i = 0; i < 3; i++) greetings[i].Box.Text = draft.Greetings[i] ?? "";
                    speaker.Box.Text = draft.Speaker.ToString(CultureInfo.InvariantCulture);
                    speed.Box.Text = draft.Speed.ToString("0.0#", CultureInfo.InvariantCulture);
                    voiceId.Box.Text = draft.VoiceId;
                }
                finally { filling = false; }
                template.Text = draft.Template >= 0 ? CompanionDraft.Templates[draft.Template].Name : "";
                facesLeft.Pick(draft.FacesLeft);
                keepBackground.Pick(draft.KeepBackground);
                british.Pick(draft.British);
                Voice(draft.ElevenLabs);
                ShowSkipped();
                Ready();
            }

            private void ShowPersonality()
            {
                if (personality.Box.Text == Lines(draft.Personality)) return;
                filling = true;
                try { personality.Box.Text = Lines(draft.Personality); }
                finally { filling = false; }
                ShowSkipped();
            }

            // A text box breaks lines only at Windows line endings.
            private static string Lines(string text) { return (text ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n"); }

            private void ShowSkipped()
            {
                int count = draft.Skipped;
                skipped.ForeColor = count > 0 ? Rose : Faint;
                skipped.Text = count == 0 ? "Her safety lines go after this." : count + (count == 1 ? " line" : " lines") + " will be skipped for going against her safety lines.";
            }

            // The first press after an edit only warns, so edits aren't lost to one stray click.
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
                free.Pick(!elevenLabs);
                eleven.Pick(elevenLabs);
                foreach (Key style in styles) style.Visible = !elevenLabs;
                speaker.Visible = speed.Visible = british.Visible = !elevenLabs;
                voiceId.Visible = elevenLabs;
            }

            private void Pose(int index)
            {
                posed = (index % Poses.Length + Poses.Length) % Poses.Length;
                frame = 0;
                pose.Text = Poses[posed].Label;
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
                frame = (frame + 1) % Math.Max(1, preview.Count);
                preview.Cell = frame;
                if (preview.Over != null) preview.OverCell = TalkShapes[frame / 3 % TalkShapes.Length];
                preview.AccessibleName = Showing;
                preview.Invalidate();
            }

            private void Drop()
            {
                preview.Strip = preview.Over = null;
                if (shownStrip != null) shownStrip.Dispose();
                if (shownOver != null) shownOver.Dispose();
                shownStrip = shownOver = null;
                shownBytes = shownOverBytes = null;
                shownLabel = null;
            }

            private static Bitmap Decode(byte[] png)
            {
                using (MemoryStream bytes = new MemoryStream(png))
                using (Bitmap read = new Bitmap(bytes))
                    return new Bitmap(read);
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
                        shownStrip = Decode(strip);
                        if (over != null) shownOver = Decode(over);
                        shownBytes = strip;
                        shownOverBytes = over;
                        shownLabel = shown.Label;
                    }
                }
                CapriDesktop.Clip clip = Array.Find(CapriDesktop.Clip.Every(), each => each.Title == shown.Strip);
                preview.Strip = shownStrip;
                preview.Count = Math.Max(1, Mods.OwnFramesOf(shown.Strip));
                preview.Over = shownOver;
                preview.OverCount = Math.Max(1, Mods.OwnFramesOf(shown.Over ?? ""));
                preview.OverCell = shownOver == null ? -1 : 0;
                preview.Ledge = shown.Ledge;
                frame = Math.Min(frame, preview.Count - 1);
                preview.Cell = frame;
                preview.Drawing = draft.Drawing;
                clock.Interval = Math.Max(15, (int)Math.Round(1000 / (clip == null ? 24 : clip.OwnFps)));
                preview.AccessibleName = Showing;
                preview.Invalidate();
            }

            private void Ready()
            {
                wear.Enabled = save.Enabled = !busy;
                markEyes.Enabled = markMouth.Enabled = markFeet.Enabled = facesLeft.Enabled = keepBackground.Enabled = draft.Drawing != null && !busy;
                markEyes.Pick(preview.Marking && preview.Boxing);
                markMouth.Pick(preview.Marking && !preview.Boxing && !preview.Footing);
                markFeet.Pick(preview.Marking && preview.Footing);
            }

            internal void LoadSample(string which)
            {
                if (busy) { Say("Still drawing. Try again in a moment.", true); return; }
                CompanionSamples.Load(draft, CompanionSamples.Named(which));
                sample = CompanionSamples.Named(which).Name;
                replacing = null;
                Fill();
                Say("Loaded " + sample + ". Change anything, then make and wear them.", false);
                Remake();
            }

            private void PickDrawing()
            {
                using (OpenFileDialog picker = new OpenFileDialog { Title = "Pick their drawing", Filter = "Drawings (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" })
                {
                    if (picker.ShowDialog(this) != DialogResult.OK) return;
                    UseFile(picker.FileName);
                }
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
                        Say(Path.GetFileName(file) + (read.Keyed ? ", background taken away." : ".") + " Mark the eyes so they blink, and the mouth so they talk. If their feet aren't at the bottom, mark where they stand.", false);
                        Remake();
                    });
                });
            }

            // The same picture read again another way, with its marks kept where they were on it.
            private void Reread(bool left, bool keep)
            {
                if (busy || draft.Drawing == null) return;
                CompanionDrawing read;
                try
                {
                    if (sample != null)
                        using (Bitmap canvas = CompanionSamples.Draw(CompanionSamples.Named(sample))) read = CompanionDrawing.From(canvas, keep, left);
                    else read = CompanionDrawing.Read(draft.Picture, keep, left);
                }
                catch (ModException error) { Say(error.Message, true); return; }
                catch (IOException error) { Say("Couldn't read that picture again: " + error.Message, true); return; }
                catch (UnauthorizedAccessException error) { Say("Couldn't read that picture again: " + error.Message, true); return; }
                draft.FacesLeft = left;
                draft.KeepBackground = keep;
                draft.UseDrawing(read, true);
                facesLeft.Pick(left);
                keepBackground.Pick(keep);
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
                preview.Cursor = preview.Marking ? Cursors.Cross : Cursors.Default;
                Say(same ? "" : feet ? "Click where their feet touch the ground. Click a little below the drawing to make them float." : eyes ? "Drag a box round both eyes on the drawing." : "Click the middle of their mouth on the drawing.", false);
                Ready();
                preview.Invalidate();
            }

            private void Marked()
            {
                preview.Marking = false;
                preview.Cursor = Cursors.Default;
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

            internal void Mark(RectangleF? eyes, PointF? mouth)
            {
                draft.MarkEyes(eyes);
                draft.MarkMouth(mouth);
                Remake();
            }

            // Makes whatever the last change left stale, off her thread, and keeps going until nothing is.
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
                    catch (System.Runtime.InteropServices.ExternalException error) { trouble = "Couldn't draw them: " + error.Message; }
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

            // Runs a step once every strip is made, waiting for the drawing if it's still going.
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
                if (draft.ElevenLabs) { draft.VoiceId = voiceId.Box.Text.Trim(); return true; }
                int number;
                double rate;
                if (!int.TryParse(speaker.Box.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number)) { Say("The speaker has to be a number from 0 to 199.", true); return false; }
                if (!double.TryParse(speed.Box.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out rate)) { Say("The speed has to be a number from 0.5 to 2.", true); return false; }
                draft.Speaker = number;
                draft.Speed = rate;
                return true;
            }

            // Checks the pack and its id against what's installed. A companion with the same id asks for a second press.
            private bool Allowed()
            {
                try { draft.Check(); }
                catch (ModException error) { Say(error.Message, true); return false; }
                string refused;
                Mod same = CompanionDraft.Clash(Frame.capri.ModList, draft.Id, out refused);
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
                    bool worn = Frame.ImportMod(file);
                    Mod mod = Frame.capri.ModList.All.Find(each => each.Pack != null && each.File.Id == draft.Id);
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

            internal void Save(string file)
            {
                try { draft.Check(); }
                catch (ModException error) { Say(error.Message, true); return; }
                if (file == null)
                    using (SaveFileDialog picker = new SaveFileDialog { Title = "Save your companion", Filter = "Capri companions (*" + Mods.CompanionExtension + ")|*" + Mods.CompanionExtension, DefaultExt = Mods.CompanionExtension.TrimStart('.'), AddExtension = true, FileName = draft.Id + Mods.CompanionExtension, InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) })
                    {
                        if (picker.ShowDialog(this) != DialogResult.OK) return;
                        file = picker.FileName;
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

            protected override bool ProcessCmdKey(ref Message message, Keys keys)
            {
                if (!(ActiveControl is Entry || ActiveControl is TextBox) && (keys == Keys.PageUp || keys == Keys.PageDown)) { Pose(posed + (keys == Keys.PageUp ? -1 : 1)); return true; }
                return base.ProcessCmdKey(ref message, keys);
            }
        }
    }
}
