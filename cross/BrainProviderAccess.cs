using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Capri.BrainProviderChecks")]

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        internal string TestRemoteBrainProvider() { return RemoteBrainProvider(); }
        internal void TestRestoreBrainTier() { RestoreBrainTier(); }
        internal static System.Collections.Generic.List<string> TestKeysIn(string home) { return KeysIn(home); }
    }
}
