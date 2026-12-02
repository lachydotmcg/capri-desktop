using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal static partial class UiShots
    {
        internal static int Run(string[] args)
        {
            try
            {
                if (args.Length < 2) throw new ArgumentException("Use --ui-shots folder.");
                string folder = Path.GetFullPath(args[1]);
                Directory.CreateDirectory(folder);
                Application.EnableVisualStyles();
                GlassLook.Forced = true;
                Bitmap face = CompanionArt.Face();
                List<string> checks = new List<string>();
                List<string> failed = new List<string>();
                Part("call", delegate { CallPanel.Smoke(checks, Path.Combine(folder, "call"), face); }, failed);
                Part("talk", delegate { Talk(Path.Combine(folder, "talk"), face, checks); }, failed);
                Part("popups", delegate { Popups(Path.Combine(folder, "popups"), checks); }, failed);
                Part("other", delegate { Other(Path.Combine(folder, "other"), face, checks); }, failed);
                Part("holo", delegate { Holo(Path.Combine(folder, "holo"), face, checks); }, failed);
                foreach (string line in checks) Console.WriteLine(line);
                foreach (string line in failed) Console.Error.WriteLine(line);
                return failed.Count == 0 ? 0 : 1;
            }
            catch (Exception error) { Console.Error.WriteLine(error.ToString()); return 1; }
        }

        private static void Part(string name, Action draw, List<string> failed)
        {
            try { draw(); }
            catch (Exception error) { failed.Add("FAIL ui shots " + name + ": " + error); }
        }

        static partial void Talk(string folder, Bitmap face, List<string> checks);
        static partial void Popups(string folder, List<string> checks);
        static partial void Other(string folder, Bitmap face, List<string> checks);
    }
}
