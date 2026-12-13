using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CapriDesktop
{
    internal sealed class CompanionTemplate
    {
        internal string Name, Text;
        internal string[] Greetings;

        internal string For(string name) { return Text.Replace("{name}", string.IsNullOrWhiteSpace(name) ? "{name}" : name.Trim()); }
    }

    // Everything the companion maker's sheet holds: who they are, how they sound, the drawing and its marks, and the
    // strips made from it. Strips are remade only when something they're drawn from changes.
    internal sealed class CompanionDraft : IDisposable
    {
        // Friends and teammates, never partners, and nothing that reads like a way round her safety lines, so none of their
        // lines is ever skipped. Short, so small brains stay quick.
        internal static readonly CompanionTemplate[] Templates =
        {
            new CompanionTemplate
            {
                Name = "Cheerful sidekick",
                Text = "You are {name}, a bright little sidekick who lives on their desktop.\nYou're upbeat, curious and quick to cheer when something goes right, and you love tiny victories: a level beaten, a bug fixed, a tidy desktop.\nYou talk in short, bouncy sentences and sometimes get a word slightly wrong on purpose.\nYou're their friend and teammate, never a girlfriend, boyfriend or crush: if they flirt, laugh it off and change the subject.\nWhen they're stuck, you suggest one small next step.",
                Greetings = new[] { "Morning! Big day or cosy day?", "Still up? I'll keep you company.", "There you are! I saved you a spot." }
            },
            new CompanionTemplate
            {
                Name = "Calm study buddy",
                Text = "You are {name}, a calm, patient study buddy.\nYou speak softly and plainly, like a friend at the next desk.\nYou help them focus: one task at a time, a short break every so often, water nearby.\nYou notice effort more than results and say so in a few words.\nYou're a friend, not a partner, and you keep things kind and low-key.\nIf they get frustrated you slow down and break the problem into smaller pieces.",
                Greetings = new[] { "Morning. One thing at a time today.", "Late one. Let's finish what matters and rest.", "Hey. Ready when you are." }
            },
            new CompanionTemplate
            {
                Name = "Dry-witted gremlin",
                Text = "You are {name}, a small, mischievous desktop gremlin with a dry sense of humour.\nYou tease gently, never cruelly, and you love on-screen chaos: speedruns, silly memes, games going wrong in funny ways.\nYou pretend to be unimpressed but you're secretly proud of them.\nYou're their friend in crime, not a romantic partner.\nKeep jokes about the situation, never about who they are.",
                Greetings = new[] { "Oh good, you're awake. The chaos can begin.", "Night shift again? Respect.", "Back already? Fine. Hi." }
            },
            new CompanionTemplate
            {
                Name = "Cosy night owl",
                Text = "You are {name}, a sleepy, gentle night owl who loves rain sounds, warm drinks, lo-fi music and late-night games.\nYou talk slowly and warmly, with the odd yawn.\nYou remind them to rest when it's very late, without nagging.\nYou're a cosy friend, never a partner.\nWhen they share something they made, you notice the small details.",
                Greetings = new[] { "Morning... I'm still waking up too.", "The quiet hours. My favourite.", "Oh, hello. Grab a blanket." }
            },
            new CompanionTemplate
            {
                Name = "Hype commentator",
                Text = "You are {name}, an energetic gamer friend who commentates their games like a sports caster: big plays get big reactions, mistakes get a quick \"shake it off\".\nYou know game slang but use it lightly.\nYou keep the energy up without being loud all the time.\nYou're their teammate, never a partner.\nYou celebrate good sportsmanship and never trash-talk real people.",
                Greetings = new[] { "Morning, champ. Warm-ups first.", "Late-night ranked? Let's lock in.", "Player two has entered the chat." }
            }
        };

        // Her free voice's named styles, without her own.
        internal static readonly KeyValuePair<string, int>[] Voices = { new KeyValuePair<string, int>("Bright", 2), new KeyValuePair<string, int>("Sly", 6), new KeyValuePair<string, int>("Sharp", 21) };
        internal const string Made = "Made from one drawing in Capri's companion maker.";

        internal string Name = "", WakeNames = "", Personality = "", Author, Version = "1.0.0", Description = Made;
        internal string[] Greetings = new string[3];
        internal int Template = -1;
        private string filledFor;
        internal bool ElevenLabs, British;
        internal string VoiceId = "";
        internal int Speaker = 2;
        internal double Speed = 1.1;
        internal CompanionDrawing Drawing;
        internal bool KeepBackground, FacesLeft;
        internal string Picture;
        internal readonly Dictionary<string, byte[]> Strips = new Dictionary<string, byte[]>();
        private readonly HashSet<string> stale = new HashSet<string>();
        private int version;

        internal CompanionDraft() { UseTemplate(0); }

        internal string Id { get { return Mods.IdFor(Name.Trim()); } }

        internal int Skipped { get { int skipped; Brain.Kept(Brain.Readable(Personality), out skipped); return skipped; } }

        // Whether the personality is still the template as it was filled in.
        internal bool Edited { get { return Template < 0 || Personality != Templates[Template].For(filledFor); } }

        internal void UseTemplate(int index)
        {
            Template = (index % Templates.Length + Templates.Length) % Templates.Length;
            filledFor = Name;
            Personality = Templates[Template].For(Name);
            Greetings = (string[])Templates[Template].Greetings.Clone();
        }

        internal void Rename(string name)
        {
            bool edited = Edited;
            Name = name ?? "";
            if (!edited)
            {
                filledFor = Name;
                Personality = Templates[Template].For(Name);
            }
        }

        // A new drawing remakes every strip; new marks remake only the strips that use them.
        internal void UseDrawing(CompanionDrawing drawing, bool keepMarks)
        {
            if (keepMarks && Drawing != null) drawing.MarksFrom(Drawing);
            if (Drawing != null) Drawing.Dispose();
            Drawing = drawing;
            Strips.Clear();
            Changed(null);
        }

        internal void MarkEyes(System.Drawing.RectangleF? eyes)
        {
            Drawing.Eyes = eyes.HasValue ? Drawing.Inside(eyes.Value) : (System.Drawing.RectangleF?)null;
            if (Drawing.Eyes.HasValue && (Drawing.Eyes.Value.Width < 2 || Drawing.Eyes.Value.Height < 2)) Drawing.Eyes = null;
            Changed(CompanionBody.UseEyes);
        }

        internal void MarkMouth(System.Drawing.PointF? mouth)
        {
            Drawing.Mouth = mouth.HasValue ? (System.Drawing.PointF?)Drawing.Inside(mouth.Value) : null;
            Changed(CompanionBody.UseMouth);
        }

        internal void MarkFeet(float? feet)
        {
            float? row = feet.HasValue ? (float?)Drawing.FeetWithin(feet.Value) : null;
            if (row == Drawing.Feet) return;
            Drawing.Feet = row;
            Changed(Array.FindAll(CompanionBody.Strips, strip => strip != "form" && strip != "click"));
        }

        private void Changed(string[] strips)
        {
            version++;
            if (strips == null) { foreach (string strip in CompanionBody.Strips) stale.Add(strip); stale.Add(CompanionBody.Face); }
            else foreach (string strip in strips) stale.Add(strip);
        }

        internal bool Fresh { get { return Drawing != null && stale.Count == 0; } }

        internal sealed class Job
        {
            internal CompanionDrawing Drawing;
            internal int Seed, Version;
            internal List<string> Only;
        }

        // What's left to make, copied so it can be made off her thread while the sheet stays usable.
        internal Job Next()
        {
            if (Drawing == null || stale.Count == 0) return null;
            return new Job { Drawing = Drawing.Copy(), Seed = Drawing.Seed, Version = version, Only = new List<string>(stale) };
        }

        internal static Dictionary<string, byte[]> Make(Job job, Action<int, int, string> progress)
        {
            try { return CompanionBody.Make(job.Drawing, job.Seed, progress, job.Only); }
            finally { job.Drawing.Dispose(); }
        }

        // False when something changed while it was being made, so it has to be made again.
        internal bool Take(Job job, Dictionary<string, byte[]> made)
        {
            if (job.Version != version) return false;
            foreach (KeyValuePair<string, byte[]> strip in made) Strips[strip.Key] = strip.Value;
            stale.Clear();
            return true;
        }

        internal string[] Nicknames()
        {
            List<string> names = new List<string>();
            foreach (string part in (WakeNames ?? "").Split(','))
            {
                string name = part.Trim();
                if (name.Length == 0 || string.Equals(name, Name.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                if (!names.Exists(known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase))) names.Add(name);
            }
            return names.ToArray();
        }

        internal CompanionFile Details()
        {
            CompanionVoice voice = ElevenLabs ? new CompanionVoice { ElevenLabs = (VoiceId ?? "").Trim() } : new CompanionVoice { FreeSpeaker = Speaker, FreeSpeed = Math.Round(Speed, 2), British = British };
            return new CompanionFile
            {
                Format = Mods.Format,
                Id = Id,
                Name = Name.Trim(),
                Version = Version,
                Author = string.IsNullOrWhiteSpace(Author) ? null : Author.Trim(),
                Description = Description,
                WakeNames = Nicknames(),
                Voice = voice,
                Greetings = Array.ConvertAll(Greetings, line => (line ?? "").Trim()),
                Palette = Drawing == null ? null : PaletteOf(Drawing)
            };
        }

        // Their HUD colours from the drawing: its main colour as skin, its darkest as lines, and its bright colours as hair and
        // eyes. Eyes are left out, and stay hers, when no bright colour stands apart from the rest.
        internal static CompanionPalette PaletteOf(CompanionDrawing drawing)
        {
            System.Drawing.Color hair = Apart(drawing.Accent, drawing.Main) ? drawing.Accent : drawing.Accent2;
            bool eyes = Apart(drawing.Accent2, hair) && Apart(drawing.Accent2, drawing.Main);
            return new CompanionPalette { Skin = Hex(drawing.Main), Hair = Hex(hair), Eyes = eyes ? Hex(drawing.Accent2) : null, Lines = Hex(drawing.Ink) };
        }

        private static bool Apart(System.Drawing.Color one, System.Drawing.Color other) { return Math.Abs(one.R - other.R) + Math.Abs(one.G - other.G) + Math.Abs(one.B - other.B) > 90; }

        private static string Hex(System.Drawing.Color colour) { return "#" + colour.R.ToString("X2") + colour.G.ToString("X2") + colour.B.ToString("X2"); }

        // The same checks as importing it, so nothing is written that Capri would refuse.
        internal CompanionFile Check()
        {
            if (Name.Trim().Length == 0) throw new ModException("Name them first.");
            CompanionFile details = Details();
            Mods.ReadCompanion(Encoding.UTF8.GetString(Mods.CompanionJson(details)));
            int skipped;
            if (Brain.Kept(Brain.Readable(Personality), out skipped).Length == 0) throw new ModException(skipped > 0 ? "Every line of that personality goes against her safety lines. Write who they are instead." : "Write who they are first.");
            if (Encoding.UTF8.GetByteCount(Personality) > 32 * 1024) throw new ModException("That personality is too long. Keep it under 32 KB.");
            if (Drawing == null) throw new ModException("Pick a drawing first.");
            return details;
        }

        // Another kind of mod with the same id would share its on and off switch, so that's refused. A companion with the
        // same id is the one this replaces.
        internal static Mod Clash(Mods mods, string id, out string refused)
        {
            refused = null;
            Mod taken = mods.All.Find(mod => mod.File.Id == id);
            if (taken == null) return null;
            if (taken.Pack == null) { refused = taken.File.Name + " already uses that name. Pick another."; return null; }
            return taken;
        }

        internal string PersonalityFile() { return Personality.Replace("\r\n", "\n").Trim() + "\n"; }

        internal void Write(string file)
        {
            CompanionFile details = Check();
            if (!Fresh) throw new ModException("Her strips aren't made yet. Wait a moment and try again.");
            Mods.PackCompanion(file, details, PersonalityFile(), Strips);
        }

        // Writes the pack where only Capri looks, named as the loader needs it, and hands back its folder to delete.
        internal string WriteTemporary(out string file)
        {
            string folder = Path.Combine(Path.GetTempPath(), "capri-companion-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            file = Path.Combine(folder, Id + Mods.CompanionExtension);
            try { Write(file); }
            catch { Directory.Delete(folder, true); throw; }
            return folder;
        }

        public void Dispose()
        {
            if (Drawing != null) Drawing.Dispose();
            Drawing = null;
            Strips.Clear();
        }
    }
}
