namespace CapriDesktop
{
    internal static class GlassLook
    {
        internal static int Shade { get { return 0; } }

        internal static float Off { get { return OffIn(Shade); } }

        internal static float OffIn(int look) { return look > 0 ? .62f : .45f; }
    }
}
