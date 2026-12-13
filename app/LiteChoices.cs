using System;
using System.Runtime.Serialization;

namespace CapriDesktop
{
    // The same settings back the Lite checklist and the existing controls. Selecting a preset only stages it.
    [Flags]
    internal enum LitePart { Power = 1, Art = 2, Brain = 4, Voice = 8, Watch = 16, Walk = 32, Online = 64 }

    [DataContract]
    internal sealed class LiteChoices
    {
        internal static readonly LitePart[] Parts = { LitePart.Power, LitePart.Art, LitePart.Brain, LitePart.Voice, LitePart.Watch, LitePart.Walk, LitePart.Online };
        internal static readonly string[] Labels = { "Full power", "Animation", "AI replies", "Voice", "Watch my screen", "Wandering", "Online access" };
        internal static readonly string[] Detail = {
            "Off pauses local models and screen watching.",
            "Off keeps a still image of your character.",
            "Off ends an active Max pass and stops replies.",
            "Off silences replies. Listening has its own switch.",
            "Let her look at your screen in the background.",
            "Let her walk around on her own.",
            "Uses Privacy rules. Off keeps local connections."
        };
        [DataMember] internal int Bits;
        [DataMember] internal int Pace;

        internal LiteChoices() { }
        internal LiteChoices(bool full, bool art, bool ai, bool speak, bool watch, int pace, bool online)
        {
            Set(LitePart.Power, full);
            Set(LitePart.Art, art);
            Set(LitePart.Brain, ai);
            Set(LitePart.Voice, speak);
            Set(LitePart.Watch, watch && full);
            Set(LitePart.Walk, pace > 0);
            Set(LitePart.Online, online);
            Pace = pace;
        }

        internal LiteChoices Copy() { return new LiteChoices { Bits = Bits & 127, Pace = Math.Max(0, Math.Min(4, Pace)) }; }
        internal bool Has(LitePart part) { return (Bits & (int)part) != 0; }
        internal bool Same(LiteChoices other) { return other != null && Bits == other.Bits && (!Has(LitePart.Walk) || WalkLevel == other.WalkLevel); }
        internal int WalkLevel { get { return !Has(LitePart.Walk) ? 0 : Pace < 1 || Pace > 4 ? 2 : Pace; } }

        internal void Set(LitePart part, bool enabled)
        {
            if (enabled) Bits |= (int)part;
            else Bits &= ~(int)part;
            if (part == LitePart.Power && !enabled) Bits &= ~(int)LitePart.Watch;
            if (part == LitePart.Watch && enabled) Bits |= (int)LitePart.Power;
        }

        internal LiteChoices Light()
        {
            LiteChoices copy = Copy();
            copy.Set(LitePart.Power, false);
            return copy;
        }

        internal string Changes(LiteChoices from)
        {
            if (Same(from)) return "No changes.";
            if (Bits == 0) return "Still image only. Ends calls and any Max pass. AI, watching and online access off.";
            string[] sensitive = { "AI", "voice", "screen watching", "outside connections" };
            LitePart[] checks = { LitePart.Brain, LitePart.Voice, LitePart.Watch, LitePart.Online };
            var start = new System.Collections.Generic.List<string>();
            for (int i = 0; i < checks.Length; i++) if (Has(checks[i]) && !from.Has(checks[i])) start.Add(sensitive[i]);
            if (Has(LitePart.Power) && !from.Has(LitePart.Power)) start.Add("previous game settings");
            if (start.Count > 0) return "Turns on " + string.Join(", ", start.ToArray()) + ".";
            if (!Has(LitePart.Brain) && from.Has(LitePart.Brain)) return "Turns AI off and ends any active Max pass.";
            if (!Has(LitePart.Power)) return "Lite pauses local models and background screen watching.";
            return "Apply these choices to your desktop.";
        }

        internal static void Check()
        {
            for (int bits = 0; bits < 128; bits++)
            {
                var current = new LiteChoices { Bits = bits, Pace = 4 };
                var light = current.Light();
                if (current.Bits != bits || light.Has(LitePart.Watch) || light.Has(LitePart.Power) || (light.Bits & ~bits) != 0)
                    throw new Exception("Lite restored a disabled feature or changed the saved setup.");
                light.Set(LitePart.Power, true);
                if (light.Has(LitePart.Watch)) throw new Exception("Full power silently re-enabled Watch.");
                light.Set(LitePart.Watch, true);
                if (!light.Has(LitePart.Power)) throw new Exception("Screen watching was offered while Lite was active.");
                if (!current.Copy().Same(current)) throw new Exception("Could not restore the saved feature checklist.");
            }
        }
    }
}
