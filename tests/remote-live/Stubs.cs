using System;
using System.Collections.Generic;
using System.IO;
using System.Net;

namespace CapriDesktop
{
    internal static class MemoryBook
    {
        internal const string Feature = "memory";
        internal static bool Ready { get { return false; } }
        internal static void Queue(Action job) { }
        internal static List<string> Answer(RemoteJson.Map message) { return new List<string>(); }
    }

    internal static class WebsiteRemote
    {
        internal static bool Command(string type) { return false; }
    }

    internal static class NetGate
    {
        internal static event Action Changed;
        internal static string Check(Uri uri, string source) { return null; }
        internal static void Demand(Uri uri, string source = null) { }
        internal static HttpWebRequest Open(string url, string source = null) { return (HttpWebRequest)WebRequest.Create(url); }
        internal static Stream Stream(HttpWebRequest request) { return request.GetRequestStream(); }
        internal static HttpWebResponse Response(HttpWebRequest request, string source = null, bool redirects = true)
        {
            request.AllowAutoRedirect = redirects;
            return (HttpWebResponse)request.GetResponse();
        }
    }
}
