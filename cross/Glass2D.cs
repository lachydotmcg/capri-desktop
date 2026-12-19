using System;
using System.Collections.Generic;
using System.Drawing;
using SkiaSharp;

namespace CapriDesktop
{
    // Glass2D: Skia-backed GlassCanvas renderer for Linux.
    // Real renderer implementation in progress; stub Checks method for now.
    internal static class GlassSkia
    {
        internal static void Checks(List<string> checks)
        {
            // ponytail: full Glass2D renderer checks when renderer is complete
            checks.Add("SKIP Glass2D renderer checks (renderer in progress)");
        }
    }

    internal static class GlassPreview
    {
        internal static void Checks(List<string> checks)
        {
            // ponytail: renderer fixture checks when Glass2D is complete
            checks.Add("SKIP GlassPreview checks (renderer in progress)");
        }
    }
}
