namespace CapriDesktop
{
    [System.Runtime.Serialization.DataContract]
    internal sealed class Settings
    {
        [System.Runtime.Serialization.DataMember] internal bool Offline;
        [System.Runtime.Serialization.DataMember] internal bool PointsOff;
        [System.Runtime.Serialization.DataMember] internal bool CrashReports;
        [System.Runtime.Serialization.DataMember] internal long CrashesSentThrough;
        [System.Runtime.Serialization.DataMember] internal string[] NetOff;
        [System.Runtime.Serialization.DataMember] internal string[] NetSeen;
    }

    internal static class Brain
    {
        internal static string LocalAddress(string address)
        {
            return System.Uri.TryCreate(address, System.UriKind.Absolute, out var uri) && uri.IsLoopback ? address : null;
        }
        internal static string Explain(System.Exception error) { return error.Message; }
        internal static void Log(string what, int ms, string line) { }
    }

    internal static class CompanionPack
    {
        internal const string ElevenLabs = null;
    }
}
