using System;

namespace CapriDesktop
{
    // Capri.exe's way in: the native starter hosts .NET and calls this, a static int method taking one string, on its thread.
    public static class Entry
    {
        public static int Start(string commandLine)
        {
            string[] all = Environment.GetCommandLineArgs();
            string[] args = new string[Math.Max(0, all.Length - 1)];
            Array.Copy(all, 1, args, 0, args.Length);
            return Program.Main(args);
        }
    }
}
