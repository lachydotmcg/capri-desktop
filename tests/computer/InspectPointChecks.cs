using System;
using System.Diagnostics;
using CapriDesktop;

internal static class InspectPointChecks
{
    internal static void Run(Action<bool, string> check)
    {
        check(TreeSight.ValidCoordinate(0, 0)
            && TreeSight.ValidCoordinate(-1920, -1080)
            && TreeSight.ValidCoordinate(TreeSight.MaxCoord, -TreeSight.MaxCoord)
            && !TreeSight.ValidCoordinate(TreeSight.MaxCoord + 1, 0)
            && !TreeSight.ValidCoordinate(0, -TreeSight.MaxCoord - 1)
            && !TreeSight.ValidCoordinate(int.MinValue, 0)
            && !TreeSight.ValidCoordinate(0, int.MaxValue),
            "InspectPoint coordinate validation accepts multi-monitor negatives and rejects extremes");

        Func<int, int, PointElement> readerWas = TreeSight.PointReader;
        Func<string, string, bool> skipWas = TreeSight.Skip;
        string smokeWas = Program.Smoke;
        Func<bool> macTrustWas = MacTree.Trusted;
        try
        {
            int calls = 0;
            TreeSight.PointReader = delegate(int x, int y)
            {
                calls++;
                return new PointElement { Role = "button", Name = "Save", App = "Editor", Window = "Notes" };
            };
            TreeSight.Skip = delegate(string app, string window) { return app == "Hidden"; };
            Program.Smoke = null;

            check(TreeSight.InspectPoint(TreeSight.MaxCoord + 10, 5) == null && calls == 0,
                "InspectPoint rejects out-of-range coordinates before invoking reader");

            Program.Smoke = "smoke";
            check(TreeSight.InspectPoint(100, 100) == null && calls == 0,
                "InspectPoint stays disabled when Program.Smoke is active");
            Program.Smoke = null;

            PointElement ok = TreeSight.InspectPoint(100, 120);
            check(ok != null && calls == 1 && ok.Role == "button" && ok.Name == "Save",
                "InspectPoint returns element from reader when guards pass");

            TreeSight.PointReader = delegate(int x, int y)
            {
                return new PointElement { Role = "box", Name = "DM", App = "Hidden", Window = "Private" };
            };
            check(TreeSight.InspectPoint(10, 20) == null,
                "InspectPoint suppresses elements from skipped apps");

            TreeSight.PointReader = delegate(int x, int y) { throw new InvalidOperationException("no bus"); };
            check(TreeSight.InspectPoint(10, 20) == null,
                "InspectPoint returns null when reader throws");

            PointElement full = TreeSight.ParsePoint("{\"role\":\"push button\",\"name\":\"Save\\tFile\",\"description\":\"Writes changes\",\"value\":\"active\",\"bounds\":[10,20,80,32],\"app\":\"Editor\",\"window\":\"Notes\",\"secret\":false,\"focused\":true,\"editable\":false,\"actionable\":true}", true);
            check(full != null && full.Role == "button" && full.Name == "Save File"
                && full.Description == "Writes changes" && full.Value == "active"
                && full.ValidBounds && full.X == 10 && full.Y == 20 && full.Width == 80 && full.Height == 32
                && full.App == "Editor" && full.Window == "Notes"
                && !full.Secret && full.Focused && !full.Editable && full.Actionable,
                "ParsePoint parses full AT-SPI element payload");

            string formatted = full.Format();
            check(formatted.Contains("button \"Save File\"")
                && formatted.Contains("= \"active\"")
                && formatted.Contains("desc \"Writes changes\"")
                && formatted.Contains("app: \"Editor\"")
                && formatted.Contains("window: \"Notes\"")
                && formatted.Contains("[10,20 80x32]")
                && formatted.Contains("(focused)")
                && formatted.Contains("(actionable)"),
                "PointElement.Format includes role, quoted fields, bounds and flags");

            PointElement secret = TreeSight.ParsePoint("{\"role\":\"password text\",\"name\":\"Password\",\"value\":\"hunter2\",\"editable\":true}", false);
            check(secret != null && secret.Role == "box" && secret.Secret && secret.Value == ""
                && !secret.Format().Contains("hunter2") && secret.Format().Contains("(password box)"),
                "ParsePoint and Format never leak secret field values");

            PointElement hiddenEdit = TreeSight.ParsePoint("{\"role\":\"entry\",\"name\":\"Email\",\"value\":\"me@example.com\",\"editable\":true}", true);
            check(hiddenEdit != null && hiddenEdit.Role == "box" && hiddenEdit.Editable && hiddenEdit.Value == "",
                "ParsePoint hides editable field values in discreet mode");

            PointElement minimal = TreeSight.ParsePoint("{\"role\":\"label\"}", false);
            check(minimal != null && minimal.Role == "label" && minimal.Name == "" && !minimal.HasBounds,
                "ParsePoint accepts minimal payloads with missing optional fields");

            PointElement badBounds = TreeSight.ParsePoint("{\"role\":\"button\",\"name\":\"Ok\",\"bounds\":[10,20,-5,32]}", false);
            PointElement nonFinite = TreeSight.ParsePoint("{\"role\":\"button\",\"name\":\"Ok\",\"bounds\":[10,20,1e500,32]}", false);
            PointElement hugeBounds = TreeSight.ParsePoint("{\"role\":\"button\",\"name\":\"Ok\",\"bounds\":[10,20,999999,32]}", false);
            check(badBounds != null && !badBounds.HasBounds && nonFinite != null && !nonFinite.HasBounds && hugeBounds != null && !hugeBounds.HasBounds,
                "ParsePoint drops negative, non-finite and oversized bounds safely");

            string longText = new string('x', 900);
            PointElement clipped = TreeSight.ParsePoint("{\"role\":\"label\",\"name\":\"" + longText + "\",\"description\":\"" + longText + "\",\"value\":\"" + longText + "\",\"app\":\"" + longText + "\",\"window\":\"" + longText + "\"}", false);
            check(clipped != null && clipped.Name.Length == 300 && clipped.Description.Length == 300
                && clipped.Value.Length == 300 && clipped.App.Length == 160 && clipped.Window.Length == 240,
                "ParsePoint caps field lengths");

            check(TreeSight.ParsePoint("{\"role\":\"button\",\"name\":\"Send\",\"app\":\"Hidden\",\"window\":\"DM\"}", false) == null,
                "ParsePoint filters skipped apps");

            string oversized = "{\"role\":\"label\",\"name\":\"" + new string('a', TreeSight.MaxPointOutput) + "\"}";
            foreach (string bad in new[] { null, "", "   ", "not json", "[]", "{}", "{\"role\":\" \",\"name\":\"\"}", "{\"role\":\"button\",\"bounds\":[1,2]} trailing", oversized })
                check(TreeSight.ParsePoint(bad, false) == null,
                    "ParsePoint rejects invalid or oversized payload");

            check(MacTree.ShortRole("AXButton") == "button"
                && MacTree.ShortRole("AXSecureTextField") == "box"
                && MacTree.ShortRole("AXCustomWidget") == "customwidget"
                && MacTree.ShortRole(null) == "",
                "MacTree.ShortRole normalizes known and custom AX roles");

            if (!OperatingSystem.IsMacOS())
            {
                bool trustAsked = false;
                MacTree.Trusted = delegate { trustAsked = true; return true; };
                check(MacTree.InspectPoint(10, 10) == null && !trustAsked,
                    "MacTree.InspectPoint returns null without prompting on non-macOS");
            }

            if (OperatingSystem.IsLinux())
            {
                ProcessStartInfo syntax = new ProcessStartInfo("python3")
                {
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                syntax.ArgumentList.Add("-I");
                syntax.ArgumentList.Add("-c");
                syntax.ArgumentList.Add("import ast, sys; ast.parse(sys.stdin.read())");
                using (Process process = Process.Start(syntax))
                {
                    process.StandardInput.Write(TreeSight.PointScript);
                    process.StandardInput.Close();
                    string err = process.StandardError.ReadToEnd();
                    process.WaitForExit(5000);
                    check(process.ExitCode == 0, "TreeSight.PointScript parses cleanly with python3 ast.parse" + (err.Length > 0 ? ": " + err : ""));
                }
            }
        }
        finally
        {
            TreeSight.PointReader = readerWas;
            TreeSight.Skip = skipWas;
            Program.Smoke = smokeWas;
            MacTree.Trusted = macTrustWas;
        }
    }
}
