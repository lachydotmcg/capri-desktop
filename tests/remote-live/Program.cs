using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    internal static class Program
    {
        private static int Main()
        {
            List<string> checks = new List<string>();
            RemoteCall.SmokeListening(checks);
            RemoteCall.SmokeLook(checks);
            RemoteCall.SmokeFace(checks);
            CheckEnvelope(checks);
            CheckRegexTimeouts(checks);
            CheckPieces(checks);
            CheckCallers(checks);
            foreach (string line in checks) Console.WriteLine(line);
            Console.WriteLine("ALL " + checks.Count + " CHECKS PASSED");
            return 0;
        }

        private static void CheckEnvelope(List<string> checks)
        {
            byte[] keyBytes = new byte[32];
            RemoteKey key = new RemoteKey(keyBytes, keyBytes);
            int[] sizes = { 0, 1, 15, 16, 17, 31, 32, 44000 };
            foreach (int size in sizes)
            {
                long predicted = RemoteCrypto.Envelope(size);
                long actual = RemoteCrypto.Seal(key, RemoteCrypto.KindSession, RemoteCrypto.PcToPhone, 0, new byte[size]).Length;
                if (predicted != actual) throw new Exception("Envelope mismatch for " + size + ": got " + predicted + ", expected " + actual);
            }
            long maxExpected = 56L + 16L * ((long)int.MaxValue / 16 + 1);
            long maxActual = RemoteCrypto.Envelope(int.MaxValue);
            if (maxActual != maxExpected) throw new Exception("Envelope overflowed for int.MaxValue: got " + maxActual + ", expected " + maxExpected);
            bool threw = false;
            try { RemoteCrypto.Envelope(-1); }
            catch (ArgumentOutOfRangeException) { threw = true; }
            if (!threw) throw new Exception("Envelope accepted negative length.");
            checks.Add("PASS RemoteCrypto.Envelope matches sealed bytes across block boundaries, avoids int.MaxValue overflow, and rejects negative length");
        }

        private static void CheckRegexTimeouts(List<string> checks)
        {
            TimeSpan expected = TimeSpan.FromSeconds(1);
            foreach (string name in new[] { "Ends", "Worded" })
            {
                FieldInfo field = typeof(RemoteCall).GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
                if (field == null) throw new Exception("Missing RemoteCall." + name);
                Regex regex = field.GetValue(null) as Regex;
                if (regex == null) throw new Exception("RemoteCall." + name + " is not a Regex.");
                if (regex.MatchTimeout != expected) throw new Exception("RemoteCall." + name + " timeout was " + regex.MatchTimeout + ", expected " + expected);
            }
            checks.Add("PASS RemoteCall.Ends and RemoteCall.Worded enforce a 1-second MatchTimeout");
        }

        private static void CheckPieces(List<string> checks)
        {
            if (RemoteCall.Pieces(null).Count != 0 || RemoteCall.Pieces("   ").Count != 0) throw new Exception("Empty input produced pieces.");
            List<string> normal = RemoteCall.Pieces("First sentence is long enough. Second sentence is also long enough.");
            if (normal.Count != 2 || normal[0] != "First sentence is long enough." || normal[1] != "Second sentence is also long enough.") throw new Exception("Normal split mismatch.");
            List<string> joined = RemoteCall.Pieces("Oh. That makes total sense now.");
            if (joined.Count != 1 || joined[0] != "Oh. That makes total sense now.") throw new Exception("Short leading piece was not joined.");
            List<string> wordlessTail = RemoteCall.Pieces("Here is a full sentence. ...");
            if (wordlessTail.Count != 1 || wordlessTail[0] != "Here is a full sentence. ...") throw new Exception("Wordless tail was not joined.");
            string manyText = "";
            for (int i = 1; i <= 12; i++) manyText += "Sentence number " + i + " is long enough. ";
            List<string> capped = RemoteCall.Pieces(manyText);
            if (capped.Count != RemoteCall.MostPieces) throw new Exception("Pieces exceeded cap: " + capped.Count);
            List<string> cjk = RemoteCall.Pieces("\u3053\u3093\u306b\u3061\u306f\u3001\u4eca\u65e5\u306f\u3044\u3044\u5929\u6c17\u3067\u3059\u306d\u3002\u305d\u308c\u3067\u306f\u307e\u305f\u3042\u3068\u3067\u8a71\u3057\u307e\u3057\u3087\u3046\u3002");
            if (cjk.Count != 2) throw new Exception("CJK split mismatch: " + cjk.Count);
            checks.Add("PASS RemoteCall.Pieces handles empty, normal, short, wordless-tail, capped, and CJK inputs");
        }

        private static void CheckCallers(List<string> checks)
        {
            RemoteLink link = new RemoteLink(RemoteState.Fresh(), "ws://127.0.0.1:1", "Test PC", "test", null);
            using (RemoteCall call = new RemoteCall(link, delegate { return ""; }, delegate { }))
            {
                call.Heard("phone", "{\"type\":\"call.start\"}");
                List<RemoteWatcher> callers = call.Callers();
                if (callers.Count != 1 || callers[0].Device != "phone") throw new Exception("Callers did not report active phone.");
            }
            link.Stop();
            checks.Add("PASS RemoteCall.Callers reports active RemoteWatcher entries under CROSS");
        }
    }
}
