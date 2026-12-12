using System;
using System.Collections.Generic;

namespace CapriDesktop
{
    internal sealed class GlassBandButton
    {
        internal string Label;
        internal Action Press;
        internal Func<bool> Shown, Dimmed;
    }

    internal sealed class GlassSection
    {
        internal string Id, Name, Icon, Hue, BandNote, Hint;
        internal bool Advanced;
        internal readonly List<GlassBandButton> Band = new List<GlassBandButton>();
        internal readonly List<GlassRow> Rows = new List<GlassRow>();
    }

    internal sealed class GlassRow
    {
        internal static readonly string[] Empty = new string[0];
        internal string Id, Label, Kind, Hint;
        internal bool Advanced, Secret;
        internal Func<string> Value = delegate { return ""; };
        internal Func<string[]> Options = delegate { return Empty; };
        internal Func<int> Index = delegate { return -1; };
        internal Func<int, bool> OptionEnabled = delegate { return false; };
        internal Action<int> Step, Pick;
        internal Func<bool> On, Picking;
        internal Action Flip, Press, Open;
        internal Func<string> Text = delegate { return ""; };
        internal Func<string> Cue = delegate { return ""; };
        internal Func<string> Button = delegate { return ""; };
        internal Func<string> Note = delegate { return ""; };
        internal Action<string> Submit;
        internal Func<bool> Shown = delegate { return true; };
        internal Func<bool> Dimmed = delegate { return false; };
        internal Func<bool> Busy = delegate { return false; };
    }
}
