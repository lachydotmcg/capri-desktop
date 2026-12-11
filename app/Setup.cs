using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using CapriDesktop;
using Microsoft.Win32;

namespace CapriSetup
{
    // A reason setup wrote itself, plain enough to show as it is. Anything else that's thrown is Windows' or .NET's own
    // words, which go only in Copy error details.
    internal sealed class SetupProblem : IOException
    {
        internal SetupProblem(string message) : base(message) { }
    }

    internal static class Program
    {
        internal static string InstallPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Capri"); } }
        internal const string RegistryPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\Capri.Desktop";
        internal static readonly string[] Packs = { "brain", "voice", "ears", "wake" };

        internal static bool Wanted(string file, string[] args)
        {
            if (RemovalWanted(file, args)) return true;
            if (Array.IndexOf(args, "--silent") >= 0 || Array.IndexOf(args, "--package") >= 0) return true;
            if (args.Length > 0 && Array.IndexOf(new[] { "--close", "--update", "--verify", "--verify-voice" }, args[0]) >= 0) return true;
            string name = Path.GetFileNameWithoutExtension(file);
            return name.IndexOf("setup", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static bool RemovalWanted(string file, string[] args)
        {
            return IsUninstaller(file) || args.Length > 0 && (args[0] == "--uninstall" || args[0] == "--remove-files" || args[0] == "--remove-copy" ||
                args[0] == "--silent" && Array.IndexOf(args, "--uninstall") >= 0);
        }

        private static bool IsUninstaller(string file) { return string.Equals(Path.GetFileNameWithoutExtension(file), "Uninstall", StringComparison.OrdinalIgnoreCase); }

        internal static int Run(string[] args)
        {
            string exe = Application.ExecutablePath;
            if (args.Length == 2 && args[0] == "--close") return CloseFolder(args[1]);
            // A silent command she can't read exits 2, and one that fails exits 1, each with the reason on stderr.
            int mode;
            string package;
            bool forget;
            try { mode = SetupFiles.Mode(args, out package, out forget); }
            catch (ArgumentException error) { Console.Error.WriteLine(error.Message); return 2; }
            try
            {
                if (mode == 2) return RemoveFiles(true, forget);
                if (mode == 1)
                {
                    if (IsUninstaller(exe)) { Console.Error.WriteLine("Use --uninstall with --silent to remove Capri."); return 2; }
                    string unsaved = Install(false, true);
                    // She's installed by now, so the marker says who carries her even when her shortcut couldn't be saved.
                    SetupFiles.Mark(InstallPath, package ?? "manual");
                    if (unsaved != null) throw new IOException("Capri is installed, but her shortcut could not be saved: " + unsaved);
                    return 0;
                }
            }
            catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length > 0 && (args[0] == "--remove-files" || args[0] == "--remove-copy"))
            {
                Removal plan = Removal.Read(args);
                if (plan == null) return InvalidRemoval();
                if (!plan.Wait())
                {
                    Notice.Tell(null, "Capri is still open. Quit Capri, then try removing her again.", RemoveCaption, true);
                    return 1;
                }
                return plan.Copy ? RemoveCopy(plan) : RemoveFiles(false, plan.Forget);
            }
            bool removing = Removing(exe, args);
            if (!removing && RemovalWanted(exe, args)) return InvalidRemoval();
            if (args.Length > 0 && args[0] == "--update") return Update(args);
            if (args.Length == 2 && args[0] == "--verify") return Verify(args[1]);
            if (args.Length == 2 && args[0] == "--verify-voice") return VerifyVoice(args[1]);
            using (SetupWindow window = new SetupWindow(removing)) Application.Run(window);
            return 0;
        }

        private static int InvalidRemoval()
        {
            Notice.Tell(null, "That uninstall command is invalid.", RemoveCaption, true);
            return 2;
        }

        internal static bool Removing(string file, string[] args)
        {
            return args.Length == 1 && args[0] == "--uninstall" || args.Length == 0 && IsUninstaller(file);
        }

        internal static string UninstallCommand(string folder, bool silent)
        {
            return "\"" + Path.Combine(folder, "Uninstall.exe") + "\" " + (silent ? "--silent --uninstall" : "--uninstall");
        }

        internal static string UninstallCopy() { return Path.Combine(Path.GetTempPath(), "Capri-Uninstall-" + Guid.NewGuid().ToString("N") + ".exe"); }

        [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(IntPtr context);

        internal const string UpdateCaption = "Capri couldn't update";
        internal const string RemoveCaption = "Capri could not be removed";
        internal const string UpdateNext = "Open Capri from the Start menu. If she won't open, run Capri's installer again.";
        internal const string RemoveNext = "Restart your PC, then remove Capri again in Settings > Apps > Installed apps.";
        internal const string InstallCaption = "Capri couldn't install";
        internal const string InstallNext = "Your files are still here. Restart your PC, then run Capri's installer again.";

        // What an update or removal that failed says: her own reason as it is, or a plain line and what to try for one from
        // Windows, then where to send the details. With `keys` it points at Copy error details; Windows' plain box has only OK.
        internal static string Problem(Exception error, string doing, string next, bool keys)
        {
            string said = error is SetupProblem ? error.Message : "Something went wrong while " + doing + " Capri.\n\n" + next;
            return said + "\n\n" + (keys ? ProblemKeys.Next + ProblemKeys.Then(false) : "If it keeps happening, the help page at capriai.app/help says what to do.");
        }

        internal static void Failed(Exception error, string caption, string doing, string next, IWin32Window owner = null)
        {
            try { Notice.Tell(owner, Problem(error, doing, next, true), caption, true, Problem(error, doing, next, false), ProblemKeys.For(caption.Substring(6), error, false)); }
            catch (Exception) { Notice.Tell(owner, Problem(error, doing, next, false), caption, true); }
        }

        internal static int Update(string[] args)
        {
            try
            {
                int parent;
                long started;
                if (args.Length != 3 || !int.TryParse(args[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out parent) || parent <= 0 || !long.TryParse(args[2], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out started) || started <= 0) throw new SetupProblem("The update command is invalid.");
                Process process = null;
                try { process = Process.GetProcessById(parent); } catch (ArgumentException) { }
                if (process != null)
                    using (process)
                    {
                        bool same = false;
                        try { same = process.StartTime.ToUniversalTime().Ticks == started; } catch (InvalidOperationException) { }
                        if (same && !process.WaitForExit(60000)) throw new SetupProblem("Capri is still closing. Try the update again.");
                    }
                Install(false);
                using (Process launched = Process.Start(new ProcessStartInfo(Path.Combine(InstallPath, "Capri.exe")) { UseShellExecute = true, WorkingDirectory = InstallPath }))
                    if (launched == null) throw new SetupProblem("Capri updated but couldn't restart. Open her from the Start menu.");
                return 0;
            }
            catch (Exception error) { Failed(error, UpdateCaption, "updating", UpdateNext); return 1; }
        }

        // Her own file: CapriCore.dll when Capri.exe started her, or the installer or Uninstall.exe run by itself.
        internal static string Self { get { return typeof(Program).Assembly.Location; } }

        internal static byte[] Payload() { return File.ReadAllBytes(Self); }

        // Capri.exe is a small native starter that never changes, so antivirus and firewalls see the same program after
        // every update; she runs from CapriCore.dll beside it. Her installer (native, Capri-Setup.exe) takes both from the
        // release and runs her from them, so an install lays the two files running now. Run any other way (her Store
        // copy, or a 32-bit Windows, where the starter can't run), she installs whole as Capri.exe, as before.
        internal const string CoreName = "CapriCore.dll";
        internal const string StarterSha = "c29d978a851b66e99535b4c3f6b468025b46f6a33047a30f3945fe84fcc76b22";

        internal static bool Pair(out byte[] starter, out byte[] core)
        {
            starter = core = null;
            if (!Environment.Is64BitOperatingSystem) return false;
            try
            {
                if (!CapriDesktop.Updater.Split) return false;
                starter = File.ReadAllBytes(Application.ExecutablePath);
                core = Payload();
                string sum;
                using (SHA256 sha = SHA256.Create()) sum = BitConverter.ToString(sha.ComputeHash(starter)).Replace("-", "").ToLowerInvariant();
                if (sum == StarterSha && core != null && core.Length > 1024 && core[0] == 77 && core[1] == 90) return true;
            }
            catch (Exception) { }
            starter = core = null;
            return false;
        }

        // Written through a .new file; a file already holding these bytes is left alone, so Capri.exe keeps its date too.
        private static void Lay(string target, byte[] bytes)
        {
            if (File.Exists(target) && new FileInfo(target).Length == bytes.Length && Same(File.ReadAllBytes(target), bytes)) return;
            string temporary = target + ".new";
            try
            {
                File.WriteAllBytes(temporary, bytes);
                if (File.Exists(target)) File.Replace(temporary, target, null); else File.Move(temporary, target);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        private static bool Same(byte[] one, byte[] two)
        {
            if (one.Length != two.Length) return false;
            for (int i = 0; i < one.Length; i++) if (one[i] != two[i]) return false;
            return true;
        }

        private static int Verify(string output)
        {
            try
            {
                output = Path.GetFullPath(output);
                Directory.CreateDirectory(output);
                CheckUninstallRouting(output);
                byte[] bytes = Payload();
                if (bytes.Length < 1024 || bytes[0] != 77 || bytes[1] != 90) throw new InvalidDataException("Application payload is not a Windows executable.");
                // Under the starter she lays her core and the starter beside it, as an install does.
                bool split = CapriDesktop.Updater.Split;
                File.WriteAllBytes(Path.Combine(output, split ? CoreName : "Capri.exe"), bytes);
                if (split) File.WriteAllBytes(Path.Combine(output, "Capri.exe"), File.ReadAllBytes(Application.ExecutablePath));
                using (SHA256 sha = SHA256.Create()) File.WriteAllText(Path.Combine(output, "payload.sha256"), BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant());
                if (!Ours(Path.Combine(output, "Capri.exe"))) throw new InvalidDataException("The installer doesn't recognise its own Capri.exe.");
                if (Ours(Path.Combine(Environment.SystemDirectory, "notepad.exe")) || Ours(Path.Combine(output, "missing.exe"))) throw new InvalidDataException("The installer takes other programs for Capri.");
                string home = Path.Combine(output, "Capri");
                if (!Inside(Path.Combine(home, "Capri.exe"), home) || !Inside(Path.Combine(home, "brain", "llama-server.exe"), home + "\\") || Inside(Path.Combine(output, "Capri2", "Capri.exe"), home) || Inside(Path.Combine(Environment.SystemDirectory, "notepad.exe"), home) || Inside(home, home)) throw new InvalidDataException("The uninstaller would close the wrong programs.");
                string link = Path.Combine(output, "Capri.lnk");
                File.WriteAllText(link, "an old shortcut");
                File.SetAttributes(link, FileAttributes.ReadOnly);
                string unsaved = Shortcut(link, Path.Combine(output, "Capri.exe"));
                if (unsaved != null || !string.Equals(LinkTarget(link), Path.Combine(output, "Capri.exe"), StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The installer can't save her shortcut. " + unsaved);
                File.Delete(link);
                if (Shortcut(Path.Combine(output, "missing", "Capri.lnk"), Path.Combine(output, "Capri.exe")) == null) throw new InvalidDataException("A shortcut Windows can't save counts as saved.");
                using (SetupWindow preview = new SetupWindow(false))
                {
                    preview.Show();
                    Application.DoEvents();
                    Snap(preview, Path.Combine(output, "installer.png"));
                    preview.Speaking(127L << 20, VoicePack.Size, Megabytes(127L << 20) + " of " + Megabytes(VoicePack.Size));
                    Application.DoEvents();
                    if (!preview.Saying("FREE VOICE", "Installing her free voice", "This may take some time. Other voices are under Mainframe > VOICE.")) throw new InvalidDataException("The installer doesn't name her free voice or say where to pick other voices.");
                    Snap(preview, Path.Combine(output, "installer-speech.png"));
                    preview.Close();
                }
                using (SetupWindow farewell = new SetupWindow(true))
                {
                    farewell.Show();
                    Application.DoEvents();
                    Snap(farewell, Path.Combine(output, "installer-remove.png"));
                    farewell.Close();
                }
                foreach (bool uninstall in new[] { false, true })
                    using (SetupWindow doubled = new SetupWindow(uninstall, 192))
                    {
                        doubled.StartPosition = FormStartPosition.Manual;
                        doubled.Location = Screen.PrimaryScreen.WorkingArea.Location;
                        doubled.Show();
                        Application.DoEvents();
                        Snap(doubled, Path.Combine(output, uninstall ? "installer-remove-200.png" : "installer-200.png"));
                        doubled.Close();
                    }
                // Her notices, which stand in for Windows' grey boxes, fit their message under their title with OK below it.
                using (Notice told = new Notice("Capri has been removed.\n\nHer memories, chats and settings were kept in " + InstallPath + ", in case you come back.", "Capri", false))
                using (Notice failed = new Notice("There's a Capri.exe in " + InstallPath + " that isn't this Capri. Move it out of that folder, then install again.", "Capri couldn't install", true))
                using (Notice wiped = new Notice(Forgotten(0, InstallPath), "Capri", false))
                using (Notice stuck = new Notice(Forgotten(3, InstallPath), "Capri", true))
                {
                    told.Show();
                    failed.Show();
                    wiped.Show();
                    stuck.Show();
                    Application.DoEvents();
                    if (!wiped.Fits || !stuck.Fits || !stuck.Said.Contains(InstallPath)) throw new InvalidDataException("Her uninstall's goodbye doesn't fit or name her folder: " + wiped.Said + " / " + stuck.Said);
                    if (!told.Fits || !failed.Fits || !told.Said.StartsWith("CAPRI\nCapri has been removed.", StringComparison.Ordinal) || !failed.Said.StartsWith("CAPRI COULDN'T INSTALL\n", StringComparison.Ordinal)) throw new InvalidDataException("A notice doesn't fit or show its message: " + told.Said + " / " + failed.Said);
                    Snap(told, Path.Combine(output, "notice.png"));
                    Snap(failed, Path.Combine(output, "notice-error.png"));
                    told.Close();
                    failed.Close();
                }
                if (Array.IndexOf(Packs, "brain") < 0 || Array.IndexOf(Packs, "voice") < 0 || Array.IndexOf(Packs, "ears") < 0 || Array.IndexOf(Packs, "wake") < 0) throw new InvalidDataException("The uninstaller would leave one of her packs behind.");
                File.WriteAllText(Path.Combine(output, "packaging-test.txt"), "PASS the installer wrote " + (split ? "her core as CapriCore.dll beside the Capri.exe starter" : "itself as Capri.exe") + "\nPASS PE signature\nPASS SHA-256 computed\nPASS an unmarked Capri.exe is recognised as Capri, other programs aren't\nPASS installer and uninstaller windows rendered\nPASS her notices show their title, message and OK in her look, sized to fit the message\nPASS the installer says it's installing the local speech model, that it may take some time, and that an API key gives a better, faster voice\nPASS the uninstaller closes Capri and anything running from her folder, like her brain, and nothing else\nPASS her shortcut is saved through Windows' own shell link, even over an old read-only one, and points at Capri.exe\nPASS a shortcut Windows won't save comes back as its reason instead of stopping the install\nPASS the uninstaller removes her brain, voice, ears and wake packs\nLIMIT installation and uninstallation were not performed\n");
                return 0;
            }
            catch (Exception error) { Directory.CreateDirectory(output); File.WriteAllText(Path.Combine(output, "failure.txt"), error.ToString()); return 1; }
        }

        private static void CheckUninstallRouting(string folder)
        {
            string app = Path.Combine(folder, "Capri.exe"), uninstaller = Path.Combine(folder, "Uninstall.exe");
            if (RemovalWanted(app, new string[0]) || RemovalWanted(app, new[] { "--update", "17", "42" }) || RemovalWanted("Capri-Setup.exe", new[] { "--silent", "--package", "winget" }))
                throw new InvalidDataException("An ordinary launch or update would enter uninstall.");
            if (!RemovalWanted(uninstaller, new string[0]) || !Removing(uninstaller, new string[0]) || !RemovalWanted(app, new[] { "--uninstall" }) || !Removing(app, new[] { "--uninstall" }))
                throw new InvalidDataException("Opening the installed uninstaller would skip its removal choices.");
            if (!RemovalWanted(app, new[] { "--silent", "--uninstall" }) || !RemovalWanted(app, new[] { "--uninstall", "--silent" }) || !RemovalWanted(app, new[] { "--uninstall", "--unexpected" }) || Removing(app, new[] { "--uninstall", "--unexpected" }))
                throw new InvalidDataException("A silent or malformed uninstall would fall through to launch or interactive setup.");
            string package;
            bool forget;
            if (SetupFiles.Mode(new[] { "--silent", "--uninstall" }, out package, out forget) != 2 || forget ||
                SetupFiles.Mode(new[] { "--uninstall", "--silent", "--forget" }, out package, out forget) != 2 || !forget)
                throw new InvalidDataException("A silent uninstall would lose a keep-data or wipe-data choice.");
            foreach (string operation in new[] { "--remove-files", "--remove-copy" })
            {
                string[] keep = { operation }, wipe = { operation, "--forget" };
                if (!RemovalWanted(app, keep) || !RemovalWanted(app, wipe) || Removal.Read(keep).Forget || !Removal.Read(wipe).Forget)
                    throw new InvalidDataException("The uninstaller would lose a keep-data or wipe-data choice.");
            }
        }

        // A shortcut Windows won't save, often because of an antivirus, doesn't stop the install. She's installed either way,
        // so its reason comes back for the installer to show. Null means every shortcut was saved.
        internal static string Install(bool desktop, bool quiet = false)
        {
            string destination = InstallPath;
            string marker = Path.Combine(destination, ".capri-install");
            string existing = Path.Combine(destination, "Capri.exe");
            if (Directory.Exists(destination) && !File.Exists(marker) && File.Exists(existing) && !Ours(existing)) throw new SetupProblem("There's a Capri.exe in " + destination + " that isn't this Capri. Move it out of that folder, then install again.");
            // Her input helper lives a moment after she closes, so a copy on its way out gets a few seconds. A copy started as
            // administrator can't be closed from here, so Windows is asked to close it as administrator (Splinter, 6 Nov).
            foreach (Process process in Process.GetProcessesByName("Capri"))
            {
                using (process)
                {
                    bool held;
                    if (!string.Equals(SetupFiles.FileOf(process, out held), existing, StringComparison.OrdinalIgnoreCase)) continue;
                    if (Gone(process, 3000)) continue;
                    if (!held) throw new SetupProblem("Quit Capri from her tray menu, then install again.");
                    if (quiet) throw new SetupProblem(AdminCopy);
                    CloseAsAdmin(destination);
                    if (!Gone(process, 5000)) throw new SetupProblem(AdminCopy);
                }
            }
            Directory.CreateDirectory(destination);
            // Best-effort: an uninstaller still exiting, or antivirus holding its old copy, mustn't fail the install.
            try { SetupFiles.ClearOld(Path.Combine(destination, "Uninstall.exe")); SetupFiles.ClearOld(Path.Combine(destination, CoreName)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            string version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            File.WriteAllText(marker, "Capri desktop companion " + version);
            string target = Path.Combine(destination, "Capri.exe");
            byte[] starter, core;
            bool pair = Pair(out starter, out core);
            // Under the starter her code is a library and can't stand in for Capri.exe, so a starter that isn't hers stops here.
            if (!pair && CapriDesktop.Updater.Split) throw new SetupProblem("Capri's files aren't the ones her installer expects. Download Capri's installer again.");
            if (!pair)
            {
                Lay(target, Payload());
                try { if (File.Exists(Path.Combine(destination, CoreName))) File.Delete(Path.Combine(destination, CoreName)); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                File.Copy(Self, Path.Combine(destination, "Uninstall.exe"), true);
            }
            else
            {
                Lay(Path.Combine(destination, CoreName), core);
                Lay(target, starter);
                // Her uninstaller is the starter too, with her core beside it.
                File.WriteAllBytes(Path.Combine(destination, "Uninstall.exe"), starter);
            }
            string unsaved = Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs, Environment.SpecialFolderOption.Create), "Capri.lnk"), target);
            string onDesktop = desktop ? Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolderOption.Create), "Capri.lnk"), target) : null;
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RegistryPath))
            {
                key.SetValue("DisplayName", "Capri");
                key.SetValue("DisplayVersion", version);
                key.SetValue("Publisher", "Capri fan project");
                key.SetValue("InstallLocation", destination);
                key.SetValue("DisplayIcon", Path.Combine(destination, "Capri.exe"));
                key.SetValue("UninstallString", UninstallCommand(destination, false));
                // Package managers like winget remove her through this one, with no window.
                key.SetValue("QuietUninstallString", UninstallCommand(destination, true));
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", new FileInfo(Self).Length * 2 / 1024, RegistryValueKind.DWord);
            }
            return unsaved ?? onDesktop;
        }

        // A window drawn on a plain backdrop and cut to its own shape, the way the screen shows it.
        private static void Snap(Form form, string path)
        {
            using (Bitmap bitmap = new Bitmap(form.Width, form.Height))
            using (Bitmap sheet = new Bitmap(form.Width + 48, form.Height + 48))
            {
                form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                using (Graphics graphics = Graphics.FromImage(sheet))
                {
                    graphics.Clear(Color.FromArgb(44, 47, 56));
                    if (form.Region != null)
                        using (Region shape = form.Region.Clone())
                        {
                            shape.Translate(24, 24);
                            graphics.SetClip(shape, CombineMode.Replace);
                        }
                    graphics.DrawImageUnscaled(bitmap, 24, 24);
                }
                sheet.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        // Fetches the real voice pack into a test folder, the same way an install does.
        private static int VerifyVoice(string data)
        {
            try
            {
                data = Path.GetFullPath(data);
                Directory.CreateDirectory(data);
                FetchVoice(data, delegate { }, delegate { return false; });
                if (!VoicePack.Complete(VoicePack.Folder(data))) throw new SetupProblem("The local speech model is missing files after installing.");
                File.WriteAllText(Path.Combine(data, "voice-test.txt"), "PASS the local speech model downloaded, matched its SHA-256 and unpacked where Capri looks for it\n");
                return 0;
            }
            catch (Exception error) { Directory.CreateDirectory(data); File.WriteAllText(Path.Combine(data, "failure.txt"), error.ToString()); return 1; }
        }

        internal static string Megabytes(long bytes) { return (bytes >> 20) + " MB"; }

        // Her local speech model goes where Capri's own download puts it, under the same file names, so either can finish
        // a download the other started.
        internal static void FetchVoice(string data, Action<string, long, long> progress, Func<bool> stopped)
        {
            string folder = VoicePack.Folder(data);
            if (VoicePack.Complete(folder)) return;
            string root = Path.GetDirectoryName(folder);
            Directory.CreateDirectory(root);
            long needed = VoicePack.Size * 3 + (64L << 20);
            string drive = Path.GetPathRoot(root);
            if (new DriveInfo(drive).AvailableFreeSpace < needed) throw new SetupProblem("The local speech model needs " + Megabytes(needed) + " free on " + drive.TrimEnd('\\') + ".");
            string zip = folder + ".zip";
            string part = zip + ".part";
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            long have = File.Exists(part) ? new FileInfo(part).Length : 0;
            if (have > VoicePack.Size) { File.Delete(part); have = 0; }
            int stalls = 0;
            while (have < VoicePack.Size)
            {
                long before = have;
                try
                {
                    HttpWebRequest request = (HttpWebRequest)NetGate.Open(VoicePack.Url, "packs");
                    request.UserAgent = "Capri-Setup";
                    request.Timeout = 30000;
                    request.ReadWriteTimeout = 60000;
                    if (have > 0) request.AddRange(have);
                    using (HttpWebResponse response = (HttpWebResponse)NetGate.Response(request))
                    {
                        if (have > 0 && response.StatusCode != HttpStatusCode.PartialContent) have = 0;
                        using (Stream body = response.GetResponseStream())
                        using (FileStream file = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write))
                        {
                            byte[] buffer = new byte[1 << 16];
                            long shown = 0;
                            int read;
                            while ((read = body.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                if (stopped()) throw new OperationCanceledException();
                                file.Write(buffer, 0, read);
                                have += read;
                                if (have - shown >= (1L << 20)) { shown = have; progress("Downloading", have, VoicePack.Size); }
                            }
                        }
                    }
                }
                catch (WebException) { if (stopped()) throw new OperationCanceledException(); }
                catch (IOException) { if (stopped()) throw new OperationCanceledException(); }
                if (have < VoicePack.Size)
                {
                    stalls = have > before ? 0 : stalls + 1;
                    if (stalls >= 4) throw new SetupProblem("The download keeps stopping. Check your connection.");
                    Thread.Sleep(1500 * stalls);
                }
            }
            progress("Checking", VoicePack.Size, VoicePack.Size);
            string sum;
            using (SHA256 sha = SHA256.Create())
            using (FileStream file = File.OpenRead(part)) sum = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
            if (have != VoicePack.Size || sum != VoicePack.Sha) { File.Delete(part); throw new SetupProblem("The download came down damaged. Try again from the Mainframe."); }
            if (File.Exists(zip)) File.Delete(zip);
            File.Move(part, zip);
            progress("Unpacking", VoicePack.Size, VoicePack.Size);
            string staging = folder + ".new";
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            ZipFile.ExtractToDirectory(zip, staging);
            VoicePack.Seal(staging);
            if (!VoicePack.Complete(staging)) throw new SetupProblem("The download is missing files.");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.Move(staging, folder);
            File.Delete(zip);
        }

        internal static bool Ours(string path)
        {
            try
            {
                FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);
                return info.ProductName == "Capri" && string.Equals(info.OriginalFilename, "Capri.exe", StringComparison.OrdinalIgnoreCase);
            }
            catch (FileNotFoundException) { return false; }
        }

        // Her shortcuts go through Windows' own shell link instead of Windows Script Host, and an old read-only one is
        // replaced. When Windows still won't save one, its reason comes back instead of an error.
        internal static string Shortcut(string path, string target)
        {
            try
            {
                if (File.Exists(path)) File.SetAttributes(path, File.GetAttributes(path) & ~FileAttributes.ReadOnly);
                IShellLinkW link = (IShellLinkW)new ShellLink();
                try
                {
                    link.SetPath(target);
                    link.SetWorkingDirectory(Path.GetDirectoryName(target));
                    link.SetDescription("Capri desktop companion");
                    link.SetIconLocation(target, 0);
                    ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Save(path, true);
                }
                finally { Marshal.FinalReleaseComObject(link); }
                return null;
            }
            catch (Exception error) { return error.Message; }
        }

        internal static string LinkTarget(string path)
        {
            IShellLinkW link = (IShellLinkW)new ShellLink();
            try
            {
                ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Load(path, 0);
                System.Text.StringBuilder target = new System.Text.StringBuilder(1024);
                link.GetPath(target, target.Capacity, IntPtr.Zero, 0);
                return target.ToString();
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink { }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder file, int size, IntPtr found, int flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder name, int size);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder folder, int size);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder arguments, int size);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int show);
            void SetShowCmd(int show);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder icon, int size, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string icon, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string relative, int reserved);
            void Resolve(IntPtr window, int flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }

        internal static void BeginUninstall(bool forget)
        {
            using (Process me = Process.GetCurrentProcess()) Launch(Self, new Removal { Forget = forget, After = me.Id, Started = me.StartTime.ToUniversalTime().Ticks });
        }

        internal static void Launch(string exe, Removal plan)
        {
            // Under the starter her code is a library, so the copy that removes her is the starter with her core beside it.
            if (CapriDesktop.Updater.Split)
            {
                string folder = Path.Combine(Path.GetTempPath(), "Capri-Uninstall-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                string starterCopy = Path.Combine(folder, "Capri-Uninstall.exe");
                File.Copy(Application.ExecutablePath, starterCopy);
                File.Copy(Self, Path.Combine(folder, CoreName));
                StartRemoval(starterCopy, plan);
                return;
            }
            string temporary = UninstallCopy();
            File.Copy(exe, temporary);
            StartRemoval(temporary, plan);
        }

        private static void StartRemoval(string exe, Removal plan)
        {
            using (Process started = Process.Start(new ProcessStartInfo(exe, plan.Arguments()) { UseShellExecute = Packaged.Is, WorkingDirectory = Path.GetDirectoryName(exe) }))
                if (started == null) throw new SetupProblem("Capri couldn't start her uninstaller.");
        }

        internal static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }

        internal static bool Installed(string exe)
        {
            try { return File.Exists(Path.Combine(InstallPath, ".capri-install")) && string.Equals(Path.GetFullPath(exe), Path.Combine(InstallPath, "Capri.exe"), StringComparison.OrdinalIgnoreCase); }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
        }

        internal static string Forgotten(int left, string folder)
        {
            return left == 0 ? "Capri has been removed, along with everything she knew on this PC." : "Capri has been removed, but a few of her files were still in use. Restart your PC, then delete " + folder + ".";
        }

        internal static int RemoveCopy(Removal plan)
        {
            try
            {
                string data = Path.Combine(Local, "Capri");
                if (plan.Forget && File.Exists(Path.Combine(data, ".capri-install"))) throw new SetupProblem("Capri is also installed on this PC, so her memories were kept. Remove her in Settings > Apps > Installed apps and tick Also delete everything she knows.");
                if (plan.App != null)
                {
                    string app = Path.GetFullPath(plan.App);
                    if (!Ours(app) || Installed(app) || app.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0) throw new SetupProblem("That isn't a copy of Capri this can remove.");
                    CloseCopy(app);
                    SetupFiles.RemoveApp(app);
                }
                int left = 0;
                if (plan.Forget)
                {
                    foreach (string folder in Forgetting.Folders(Local)) if (Directory.Exists(folder)) CloseEverything(folder);
                    left = Forgetting.Wipe(Local, null);
                }
                Notice.Tell(null, plan.Forget ? Forgotten(left, data) : "This copy of Capri has been removed.\n\nHer memories, chats and settings were kept in " + data + ".", "Capri", left > 0);
                return 0;
            }
            catch (Exception error) { Failed(error, RemoveCaption, "removing", RemoveNext); return 1; }
        }

        private static void CloseCopy(string app)
        {
            foreach (Process process in Process.GetProcesses())
                using (process)
                {
                    try
                    {
                        bool held;
                        if (!Same(SetupFiles.FileOf(process, out held), app) || Gone(process, 0)) continue;
                        process.Kill();
                        process.WaitForExit(5000);
                    }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                    catch (NotSupportedException) { }
                }
        }

        private static int RemoveFiles(bool silent, bool forget)
        {
            try
            {
                string destination = Path.GetFullPath(InstallPath);
                string expected = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Capri"));
                if (!Same(destination, expected) || !File.Exists(Path.Combine(destination, ".capri-install"))) throw new SetupProblem("The Capri install marker could not be verified.");
                if (CloseEverything(destination))
                {
                    if (silent) throw new SetupProblem(AdminCopy);
                    CloseAsAdmin(destination);
                    if (CloseEverything(destination)) throw new SetupProblem(AdminCopy);
                }
                string uninstaller = Path.Combine(destination, "Uninstall.exe");
                bool self = Same(Application.ExecutablePath, uninstaller);
                SetupFiles.Retire(uninstaller, self);
                // Under the starter the uninstaller runs from her core in this folder, so it's moved aside the same way.
                string core = Path.Combine(destination, CoreName), coreAside = null;
                if (CapriDesktop.Updater.Split && string.Equals(Path.GetFullPath(Self), core, StringComparison.OrdinalIgnoreCase)) coreAside = SetupFiles.SetAside(core);
                try
                {
                    SetupFiles.RemoveApp(Path.Combine(destination, "Capri.exe"));
                    foreach (string pack in Packs)
                    {
                        string folder = Path.Combine(destination, pack);
                        Patiently(delegate { if (Directory.Exists(folder)) Directory.Delete(folder, true); });
                    }
                    DeleteShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Capri.lnk"), destination);
                    DeleteShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Capri.lnk"), destination);
                    SetupFiles.Unmark(destination);
                }
                catch
                {
                    // Her uninstall entry still points at the uninstaller, so it goes back for the next try.
                    SetupFiles.Unretire(uninstaller, Application.ExecutablePath);
                    if (coreAside != null) SetupFiles.PutBack(coreAside, core);
                    throw;
                }
                Registry.CurrentUser.DeleteSubKeyTree(RegistryPath, false);
                File.Delete(Path.Combine(destination, ".capri-install"));
                int left = forget ? Forgetting.Wipe(Local, self ? uninstaller + ".old" : null) : 0;
                if (!silent && Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Capri Camera")))
                {
                    try
                    {
                        using (Process camera = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--camera-remove") { UseShellExecute = true, Verb = "runas" }))
                            if (camera != null) camera.WaitForExit(60000);
                    }
                    catch (System.ComponentModel.Win32Exception) { }
                }
                if (silent && left > 0) Console.Error.WriteLine(Forgotten(left, destination));
                if (!silent) Notice.Tell(null, forget ? Forgotten(left, destination) : "Capri has been removed.\n\nHer memories, chats and settings were kept in " + destination + ", in case you come back.", "Capri", left > 0);
                return 0;
            }
            catch (Exception error) { if (silent) Console.Error.WriteLine(error.Message); else Failed(error, RemoveCaption, "removing", RemoveNext); return 1; }
        }

        // Capri and anything running from her folder, like her brain's engine, hold its files, so they're closed first.
        // Nothing outside the folder is touched. It says whether one was started as administrator, which this copy can't close.
        internal static bool CloseEverything(string folder)
        {
            int self;
            bool locked = false;
            using (Process me = Process.GetCurrentProcess()) self = me.Id;
            foreach (Process process in Process.GetProcesses())
            {
                using (process)
                {
                    try
                    {
                        bool held;
                        if (process.Id == self || !Inside(SetupFiles.FileOf(process, out held), folder)) continue;
                        if (held) { locked = true; continue; }
                        process.Kill();
                        process.WaitForExit(5000);
                    }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                    catch (NotSupportedException) { }
                }
            }
            return locked;
        }

        internal const string AdminCopy = "Capri is running as administrator, so setup can't close her. Quit her from her tray menu, then try again.";

        // Starts this setup again as administrator only to close what runs from her folder, and waits for it. No to Windows'
        // prompt leaves her running, so it says how to quit her instead. The caller checks she's gone.
        private static void CloseAsAdmin(string folder)
        {
            try
            {
                using (Process helper = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--close \"" + folder.TrimEnd('\\') + "\"") { UseShellExecute = true, Verb = "runas" }))
                    if (helper == null || !helper.WaitForExit(30000)) throw new SetupProblem(AdminCopy);
            }
            catch (System.ComponentModel.Win32Exception) { throw new SetupProblem(AdminCopy); }
        }

        private static bool Gone(Process process, int wait)
        {
            try { return process.WaitForExit(wait); }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }

        // The administrator copy CloseAsAdmin starts. It only closes things in a folder named Capri with her install marker.
        internal static int CloseFolder(string folder)
        {
            try
            {
                folder = Path.GetFullPath(folder);
                if (!SetupFiles.Closable(folder)) return 2;
                return CloseEverything(folder) ? 1 : 0;
            }
            catch (Exception) { return 1; }
        }

        // Paths are compared as the files they are, so a junction, its real folder, a subst drive and a short name all come
        // to one path: compared as text, a Capri started by her real path wasn't closed and her shortcuts stayed (Yuno, 26 Nov).
        internal static bool Inside(string file, string folder)
        {
            if (string.IsNullOrEmpty(file) || string.IsNullOrEmpty(folder)) return false;
            return Final(file).StartsWith(Final(folder).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool Same(string a, string b)
        {
            return !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) && string.Equals(Final(a).TrimEnd('\\'), Final(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }

        // The path Windows ends at for a file or folder that is there; for one that isn't, its nearest folder that is, with
        // the rest added back.
        internal static string Final(string path)
        {
            string full;
            try { full = Path.GetFullPath(path); } catch (Exception) { return path ?? ""; }
            string rest = "";
            for (string at = full; !string.IsNullOrEmpty(at); at = Path.GetDirectoryName(at))
            {
                string found = FinalOf(at);
                if (found != null) return rest.Length == 0 ? found : Path.Combine(found, rest);
                string name = Path.GetFileName(at);
                if (string.IsNullOrEmpty(name)) break;
                rest = rest.Length == 0 ? name : Path.Combine(name, rest);
            }
            return full;
        }

        private static string FinalOf(string path)
        {
            try
            {
                if (!File.Exists(path) && !Directory.Exists(path)) return null;
                // No access asked for, every sharing mode, and backup semantics so a folder opens too.
                using (Microsoft.Win32.SafeHandles.SafeFileHandle handle = CreateFile(path, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero))
                {
                    if (handle.IsInvalid) return null;
                    System.Text.StringBuilder named = new System.Text.StringBuilder(1024);
                    int length = GetFinalPathNameByHandle(handle, named, named.Capacity, 0);
                    if (length <= 0 || length >= named.Capacity) return null;
                    string said = named.ToString();
                    if (said.StartsWith(@"\\?\UNC\", StringComparison.Ordinal)) return @"\\" + said.Substring(8);
                    return said.StartsWith(@"\\?\", StringComparison.Ordinal) ? said.Substring(4) : said;
                }
            }
            catch (Exception) { return null; }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string name, int access, int share, IntPtr security, int disposition, int flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern int GetFinalPathNameByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle handle, System.Text.StringBuilder path, int size, int flags);

        // A file can stay locked for a moment after the program holding it closes.
        private static void Patiently(Action remove)
        {
            SetupFiles.Patiently(remove);
        }

        // A shortcut that can't be read or removed stays behind instead of stopping the rest of the uninstall.
        private static void DeleteShortcut(string path, string destination)
        {
            try { if (File.Exists(path) && Same(LinkTarget(path), Path.Combine(destination, "Capri.exe"))) File.Delete(path); }
            catch (Exception) { }
        }
    }

    internal sealed class Removal
    {
        internal bool Copy;
        internal bool Forget;
        internal string App;
        internal int After;
        internal long Started;

        internal static Removal Read(string[] args)
        {
            if (args.Length == 0 || (args[0] != "--remove-files" && args[0] != "--remove-copy")) return null;
            Removal plan = new Removal { Copy = args[0] == "--remove-copy" };
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i] == "--forget" && !plan.Forget) plan.Forget = true;
                else if (args[i] == "--app" && plan.Copy && plan.App == null && i + 1 < args.Length && args[i + 1].Length > 0 && !args[i + 1].StartsWith("--", StringComparison.Ordinal)) plan.App = args[++i];
                else if (args[i] == "--after" && plan.After == 0 && i + 2 < args.Length)
                {
                    if (!int.TryParse(args[i + 1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out plan.After) || plan.After <= 0) return null;
                    if (!long.TryParse(args[i + 2], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out plan.Started) || plan.Started <= 0) return null;
                    i += 2;
                }
                else return null;
            }
            return plan;
        }

        internal string Arguments()
        {
            System.Text.StringBuilder line = new System.Text.StringBuilder(Copy ? "--remove-copy" : "--remove-files");
            if (Forget) line.Append(" --forget");
            if (App != null) line.Append(" --app \"").Append(App).Append('"');
            if (After > 0) line.Append(" --after ").Append(After.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(' ').Append(Started.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return line.ToString();
        }

        internal bool Wait()
        {
            if (After <= 0) return true;
            Process process;
            try { process = Process.GetProcessById(After); }
            catch (ArgumentException) { return true; }
            using (process)
            {
                try { return process.StartTime.ToUniversalTime().Ticks != Started || process.WaitForExit(60000); }
                catch (InvalidOperationException) { return true; }
                catch (System.ComponentModel.Win32Exception) { return false; }
            }
        }
    }

    // Her installer in her Mainframe's look: a borderless window cut at the corners with a red rim and hot red strokes over her
    // wine glow, INSTALL CAPRI in rose for its title, its options on a band, cyan tick boxes, and a solid cyan Install Capri
    // (a red Remove Capri). It drags from anywhere that isn't a control and lays itself out for the screen's scale.
    internal sealed class SetupWindow : Form
    {
        private readonly bool removing;
        private float s;
        private readonly System.Collections.Generic.List<Spot> spots = new System.Collections.Generic.List<Spot>();
        private Font type;
        private readonly PictureBox chip;
        private readonly Plate primary;
        private readonly Tick desktop;
        private readonly Tick launch;
        private readonly Tick forget;
        private readonly Label section;
        private readonly Label status;
        private readonly Label stage;
        private readonly Label note;
        private readonly Plate cancel;
        private long got, total;
        private string noShortcut;
        private bool fetching;
        private volatile bool stopping;

        internal SetupWindow(bool uninstall) : this(uninstall, Arrange.DpiAt(MousePosition)) { }

        internal SetupWindow(bool uninstall, int dpi)
        {
            removing = uninstall;
            s = dpi / 96f;
            Text = removing ? "Remove Capri" : "Install Capri";
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Neon.Ground;
            ForeColor = Neon.White;
            DoubleBuffered = true;
            using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.Chip.ico")) if (source != null) Icon = new Icon(source);
            LabelAt(removing ? "REMOVE CAPRI" : "INSTALL CAPRI", 24, 14, 420, 32, Face.Display, 15f, Neon.Rose);
            Glyph(1, 680 - 86, delegate { WindowState = FormWindowState.Minimized; });
            Glyph(2, 680 - 54, delegate { Close(); });
            LabelAt(removing ? "See you around." : "Unofficial\nDesktop Mate!", 32, 64, 420, 124, Face.Display, 30f, Neon.White);
            chip = new PictureBox();
            chip.SizeMode = PictureBoxSizeMode.Zoom;
            chip.BackColor = Color.Transparent;
            using (Stream image = Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.Chip.png")) if (image != null) using (Bitmap loaded = new Bitmap(image)) chip.Image = new Bitmap(loaded);
            Place(chip, 462, 74, 180, 112, Face.Kept, 0);
            LabelAt(removing ? "Remove the app and its shortcuts for this Windows user.\nQuit Capri from the tray before continuing." : File.Exists(Path.Combine(Program.InstallPath, "settings.json")) ? "Right-click for her menu." : "She'll show you around when she opens.", 34, 198, 610, 50, Face.Plain, 11f, Neon.Faint);
            section = LabelAt("OPTIONS", 34, 254, 400, 20, Face.Bold, 10f, Neon.White);
            desktop = new Tick();
            desktop.Text = "Add a desktop shortcut";
            desktop.Visible = !removing;
            Place(desktop, 34, 284, 340, 26, Face.Kept, 0);
            launch = new Tick();
            launch.Text = "Open Capri when finished";
            launch.Checked = true;
            launch.Visible = !removing;
            Place(launch, 34, 314, 340, 26, Face.Kept, 0);
            forget = new Tick();
            forget.Text = "Also delete everything she knows";
            forget.AccessibleName = "Also delete everything she knows: her memories, chats, notes, keys, settings, mods, her computer and her downloads";
            forget.Visible = removing;
            Place(forget, 34, 284, 604, 26, Face.Kept, 0);
            status = LabelAt(removing ? Keeping(false) : "", 34, 352, 604, 22, Face.Plain, 9.5f, Neon.Faint);
            forget.CheckedChanged += delegate { status.Text = Keeping(forget.Checked); };
            stage = LabelAt("", 34, 282, 604, 28, Face.Bold, 13f, Neon.White);
            stage.Visible = false;
            note = LabelAt("", 34, 314, 604, 22, Face.Plain, 10f, Neon.Faint);
            note.Visible = false;
            primary = new Plate();
            primary.Text = removing ? "Remove Capri" : "Install Capri";
            primary.Accent = removing ? Neon.Hot : Neon.Cyan;
            primary.Solid = true;
            primary.Click += Perform;
            Place(primary, 450, 400, 194, 42, Face.Bold, 11.5f);
            cancel = new Plate();
            cancel.Text = "Cancel";
            Place(cancel, 318, 400, 116, 42, Face.Bold, 11f);
            cancel.Click += delegate
            {
                if (!fetching) { Close(); return; }
                // Skipping the speech model still leaves Capri installed; she can fetch it later from her Mainframe.
                stopping = true;
                cancel.Enabled = false;
                status.Text = "Skipping it…";
            };
            AcceptButton = primary;
            CancelButton = cancel;
            Lay(Location);
        }

        internal static string Keeping(bool forget) { return forget ? "Her memories, chats, notes, keys, settings, mods and downloads go too." : "Her memories, chats and settings stay, in case you come back."; }

        internal bool Wiping { get { return forget.Checked; } set { forget.Checked = value; } }

        private enum Face { Kept, Plain, Bold, Display }

        private sealed class Spot
        {
            internal Control Control;
            internal Rectangle Box;
            internal Face Face;
            internal float Points;
            internal Font Made;
        }

        private void Place(Control control, int x, int y, int width, int height, Face face, float points)
        {
            spots.Add(new Spot { Control = control, Box = new Rectangle(x, y, width, height), Face = face, Points = points });
            Controls.Add(control);
        }

        private void Lay(Point at)
        {
            Bounds = new Rectangle(at, new Size(Px(680), Px(470)));
            Font was = type;
            type = Typed(Face.Plain, 10.5f);
            Font = type;
            foreach (Spot spot in spots)
            {
                spot.Control.Bounds = Box(spot.Box.X, spot.Box.Y, spot.Box.Width, spot.Box.Height);
                Plate plate = spot.Control as Plate;
                if (plate != null) plate.Unit = s;
                if (spot.Face == Face.Kept) continue;
                Font old = spot.Made;
                spot.Made = Typed(spot.Face, spot.Points);
                spot.Control.Font = spot.Made;
                if (old != null) old.Dispose();
            }
            if (was != null) was.Dispose();
            Neon.Clip(this, 16 * s, 6 * s);
            Invalidate(true);
        }

        private Font Typed(Face face, float points)
        {
            using (Font chosen = face == Face.Display ? Neon.Display(points) : Neon.Type(points, face == Face.Bold))
                return new Font(chosen.FontFamily, chosen.Size * s * 96f / 72f, chosen.Style, GraphicsUnit.Pixel);
        }

        // Without a title bar it keeps a taskbar button that minimizes and restores it, and Alt + Space's menu.
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams value = base.CreateParams;
                value.Style = (value.Style | 0x00020000 | 0x00080000) & ~0x00010000;
                return value;
            }
        }

        private int Px(float value) { return (int)Math.Round(value * s); }

        private Rectangle Box(int x, int y, int width, int height) { return new Rectangle(Px(x), Px(y), Px(width), Px(height)); }

        private Label LabelAt(string text, int x, int y, int width, int height, Face face, float points, Color color)
        {
            Label label = new Neon.Caption();
            label.Text = text;
            label.ForeColor = color;
            Place(label, x, y, width, height, face, points);
            return label;
        }

        // Minimize and close, top right like the Mainframe's. They're for the mouse, so Enter still means the main button.
        private void Glyph(int glyph, int x, EventHandler click)
        {
            Plate mark = new Plate();
            mark.Glyph = glyph;
            mark.TabStop = false;
            mark.AccessibleName = glyph == 1 ? "Minimize" : "Close";
            mark.Click += click;
            Place(mark, x, 14, 30, 26, Face.Kept, 0);
        }

        // It drags from anywhere that isn't a control.
        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            if (message.Msg != 0x02E0) return;
            int dpi = (int)(message.WParam.ToInt64() & 0xFFFF);
            if (dpi <= 0 || dpi == (int)Math.Round(s * 96)) return;
            s = dpi / 96f;
            Lay(new Point(Marshal.ReadInt32(message.LParam, 0), Marshal.ReadInt32(message.LParam, 4)));
        }

        protected override void OnPaintBackground(PaintEventArgs e) { Neon.Backdrop(e.Graphics, ClientSize, 210 * s); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics graphics = e.Graphics;
            if (section.Visible)
            {
                // Its options sit on a dark band under a teal rule with a red tick, like a Mainframe section.
                RectangleF band = new RectangleF(section.Left - 14 * s, section.Top - 5 * s, ClientSize.Width - section.Left - 6 * s, 24 * s);
                using (Brush fill = new SolidBrush(Neon.Band)) graphics.FillRectangle(fill, band);
                using (Brush rule = new SolidBrush(Neon.Rule)) graphics.FillRectangle(rule, band.Left, band.Top, band.Width, Math.Max(1, (int)s));
                using (Brush tick = new SolidBrush(Neon.Hot)) graphics.FillRectangle(tick, band.Left, band.Top + 7 * s, 2.5f * s, band.Height - 13 * s);
            }
            using (Brush line = new SolidBrush(Neon.Edge)) graphics.FillRectangle(line, Px(34), Px(384), ClientSize.Width - Px(68), Math.Max(1, (int)s));
            Neon.Frame(graphics, ClientSize, s, 16 * s, 6 * s, 64 * s, 34 * s);
            if (!fetching || total <= 0) return;
            // The download's progress: a dark well filling with cyan segments.
            int tall = Px(7);
            Rectangle bar = new Rectangle(status.Left, status.Top - tall - Px(8), status.Width, tall);
            using (Brush track = new SolidBrush(Neon.Well)) graphics.FillRectangle(track, bar);
            int filled = (int)(bar.Width * Math.Min(1.0, (double)got / total));
            using (Brush fill = new SolidBrush(Neon.Cyan)) graphics.FillRectangle(fill, bar.X, bar.Y, filled, bar.Height);
            using (Brush gap = new SolidBrush(Neon.Well))
                for (int x = bar.X + Px(10); x < bar.X + filled; x += Px(10)) graphics.FillRectangle(gap, x, bar.Y, Math.Max(1, Px(2)), bar.Height);
            using (Pen rim = new Pen(Neon.WellEdge, Math.Max(1, (int)s))) graphics.DrawRectangle(rim, bar.X, bar.Y, bar.Width - 1, bar.Height - 1);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            stopping = true;
            base.OnFormClosing(e);
        }

        private void Perform(object sender, EventArgs e)
        {
            primary.Enabled = false;
            try
            {
                if (removing) { Program.BeginUninstall(forget.Checked); Close(); return; }
                status.Text = "Making a little room for Capri…";
                noShortcut = Program.Install(desktop.Checked);
                try { SetupFiles.Mark(Program.InstallPath, "manual"); }
                catch (Exception error)
                {
                    string marker = "Capri is installed, but the package marker couldn't be cleared. Delete " + SetupFiles.Marker + " in " + Program.InstallPath + " to let her update herself.";
                    try { Notice.Tell(this, marker, "Capri", true, ProblemKeys.For("couldn't clear the package marker", error, false)); }
                    catch (Exception) { Notice.Tell(this, marker, "Capri", true); }
                }
            }
            catch (Exception error) { status.Text = "Capri could not finish. Your files are still here."; primary.Enabled = true; Program.Failed(error, removing ? Program.RemoveCaption : Program.InstallCaption, removing ? "removing" : "installing", removing ? Program.RemoveNext : Program.InstallNext, this); return; }
            // She opens straight away and fetches her free voice herself while she shows them around, like the Store copy.
            Finish();
        }

        // Without her shortcut she's still installed, so they're told why and shown Capri.exe to pin.
        private void Finish()
        {
            string app = Path.Combine(Program.InstallPath, "Capri.exe");
            if (noShortcut != null)
            {
                Notice.Tell(this, "Capri is installed, but Windows wouldn't let the installer save her shortcut:\n" + noShortcut + "\n\nShe's in " + Program.InstallPath + ". Right-click Capri.exe there and pick Pin to Start.", "Capri", false);
                try { using (Process.Start("explorer.exe", "/select,\"" + app + "\"")) { } }
                catch (System.ComponentModel.Win32Exception) { }
            }
            if (launch.Checked) Process.Start(new ProcessStartInfo(app) { UseShellExecute = true });
            Close();
        }

        // Her local speech model comes with the install, and the window says so plainly while it downloads.
        private void FetchVoice()
        {
            Speaking(0, VoicePack.Size, "Starting the download…");
            Thread worker = new Thread(delegate()
            {
                string failed = null;
                try
                {
                    Program.FetchVoice(Program.InstallPath, delegate(string what, long have, long size)
                    {
                        string detail = what == "Downloading" ? Program.Megabytes(have) + " of " + Program.Megabytes(size) : what == "Checking" ? "Checking the download…" : "Unpacking…";
                        Post(delegate { Speaking(have, size, detail); });
                    }, delegate { return stopping; });
                }
                catch (OperationCanceledException) { failed = ""; }
                catch (Exception error) { failed = error.Message; }
                Post(delegate { Fetched(failed); });
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private void Post(Action action)
        {
            try { if (!IsDisposed) BeginInvoke(action); } catch (InvalidOperationException) { }
        }

        internal void Speaking(long have, long size, string detail)
        {
            fetching = true;
            desktop.Visible = false;
            launch.Visible = false;
            // The Mainframe's own words for it, so people can find it again under VOICE.
            section.Text = "FREE VOICE";
            stage.Text = "Installing her free voice";
            note.Text = "This may take some time. Other voices are under Mainframe > VOICE.";
            stage.Visible = true;
            note.Visible = true;
            if (!stopping) cancel.Text = "Skip";
            primary.Text = "Installing…";
            primary.Enabled = false;
            got = have;
            total = size;
            if (!stopping) status.Text = detail;
            Invalidate();
        }

        internal bool Saying(string title, string heading, string warning) { return stage.Visible && note.Visible && section.Text == title && stage.Text == heading && note.Text == warning; }

        internal string Misfit()
        {
            Rectangle area = new Rectangle(0, 0, Px(680), Px(470));
            Size most = SystemInformation.MaxWindowTrackSize;
            if (ClientSize.Width < Math.Min(area.Width, most.Width) || ClientSize.Height < Math.Min(area.Height, most.Height)) return "the window is " + ClientSize.Width + " x " + ClientSize.Height + ", smaller than its " + area.Width + " x " + area.Height + " layout";
            System.Collections.Generic.List<Control> shown = new System.Collections.Generic.List<Control>();
            foreach (Control control in Controls) if (control.Visible) shown.Add(control);
            for (int i = 0; i < shown.Count; i++)
            {
                Control control = shown[i];
                string name = control.Text.Length > 0 ? control.Text.Replace("\n", " ") : control.GetType().Name;
                if (!area.Contains(control.Bounds)) return name + " is outside the window";
                for (int j = i + 1; j < shown.Count; j++)
                    if (control.Bounds.IntersectsWith(shown[j].Bounds)) return name + " overlaps " + (shown[j].Text.Length > 0 ? shown[j].Text.Replace("\n", " ") : shown[j].GetType().Name);
                if (control.Text.Length == 0) continue;
                Size needed;
                int room;
                if (control is Label) { needed = ((Label)control).GetPreferredSize(new Size(control.Width, 0)); room = control.Width; }
                else
                {
                    needed = TextRenderer.MeasureText(control.Text, control.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    room = control is Tick ? control.Width - (int)Math.Ceiling(27.5f * s) : control.Width - Px(12);
                }
                if (needed.Width > room || needed.Height > control.Height) return name + " needs " + needed.Width + " x " + needed.Height + " but has " + room + " x " + control.Height;
            }
            return null;
        }

        private void Fetched(string failed)
        {
            fetching = false;
            if (string.IsNullOrEmpty(failed)) { Finish(); return; }
            stage.Text = "Couldn't install the local speech model";
            note.Text = "Capri is installed. Get it later in the Mainframe, or add an API key.";
            status.Text = failed;
            cancel.Visible = false;
            primary.Text = "Finish";
            primary.Click -= Perform;
            primary.Click += delegate { Finish(); };
            primary.Enabled = true;
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && chip.Image != null) chip.Image.Dispose();
            base.Dispose(disposing);
            if (!disposing) return;
            foreach (Spot spot in spots) if (spot.Made != null) spot.Made.Dispose();
            if (type != null) type.Dispose();
        }

        // A tick box in her look: a small dark box with a red rim that fills cyan with a dark tick when it's on, its words in
        // white beside it. The rim lights up under the mouse or with keyboard focus.
        private sealed class Tick : CheckBox
        {
            private bool hot;

            internal Tick()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                Cursor = Look.Hand;
                UseMnemonic = false;
            }

            protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }

            protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                SetupWindow window = Parent as SetupWindow;
                float s = window != null ? window.s : DeviceDpi / 96f;
                Graphics graphics = e.Graphics;
                Neon.Behind(graphics, this, 210 * s);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float side = 16 * s;
                RectangleF box = new RectangleF(1.5f * s, (Height - side) / 2f, side, side);
                bool lit = hot || (Focused && ShowFocusCues);
                using (GraphicsPath plate = Neon.Cut(box, 0, 0, 4 * s, 0))
                {
                    using (Brush fill = new SolidBrush(Checked ? Neon.Cyan : Neon.Well)) graphics.FillPath(fill, plate);
                    using (Pen rim = new Pen(Checked ? (lit ? Color.FromArgb(190, 252, 254) : Neon.Cyan) : lit ? Neon.Hot : Neon.WellEdge, Math.Max(1f, 1.2f * s))) graphics.DrawPath(rim, plate);
                }
                if (Checked)
                    using (Pen tick = new Pen(Neon.OnInk, 1.8f * s))
                    {
                        tick.LineJoin = LineJoin.Miter;
                        graphics.DrawLines(tick, new[] { new PointF(box.Left + side * 0.22f, box.Top + side * 0.52f), new PointF(box.Left + side * 0.42f, box.Top + side * 0.72f), new PointF(box.Left + side * 0.78f, box.Top + side * 0.3f) });
                    }
                int left = (int)(box.Right + 10 * s);
                TextRenderer.DrawText(graphics, Text, Font, new Rectangle(left, 0, Width - left, Height), Neon.White, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
