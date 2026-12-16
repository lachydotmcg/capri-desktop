using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using CapriSetup;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        internal const int KindInstalled = 0, KindLoose = 1, KindStore = 2;
        internal const string AppsPage = "ms-settings:appsfeatures";
        internal static Action<string, Removal> Starter = CapriSetup.Program.Launch;

        internal static int GoodbyeKind(bool packaged, bool installed) { return packaged ? KindStore : installed ? KindInstalled : KindLoose; }

        internal int Goodbye { get { return GoodbyeKind(Packaged.Is, CapriSetup.Program.Installed(Application.ExecutablePath)); } }

        internal static string ForgetBlock(int kind, string home, string local)
        {
            string usual = Path.Combine(local, "Capri");
            bool shared = CapriSetup.Program.Same(home ?? usual, usual);
            if (kind == KindStore && !shared) return "Windows removes the Store copy's saved data when it uninstalls her.";
            if (kind != KindInstalled && File.Exists(Path.Combine(usual, ".capri-install"))) return "Capri is also installed on this PC. To delete what she knows, uninstall her in Settings > Apps > Installed apps.";
            return null;
        }

        internal string ForgetNote { get { return ForgetBlock(Goodbye, herFolder, CapriSetup.Program.Local); } }

        internal static Removal Farewell(int kind, bool forget, string exe, int id, long started)
        {
            Removal plan = new Removal { Copy = kind != KindInstalled, Forget = forget, After = id, Started = started };
            if (kind == KindLoose) plan.App = exe;
            return kind == KindStore && !forget ? null : plan;
        }

        internal string Uninstall(bool forget)
        {
            int kind = Goodbye;
            if (kind == KindStore)
            {
                try { using (Process.Start(new ProcessStartInfo(AppsPage) { UseShellExecute = true })) { } }
                catch (System.ComponentModel.Win32Exception error) { return "Capri couldn't open Installed apps. " + error.Message; }
            }
            Removal plan;
            using (Process me = Process.GetCurrentProcess()) plan = Farewell(kind, forget && ForgetNote == null, Application.ExecutablePath, me.Id, me.StartTime.ToUniversalTime().Ticks);
            if (plan != null)
            {
                // Her own file goes to the temp copy that removes her; Capri.exe is only the starter.
                try { Starter(CapriSetup.Program.Self, plan); }
                catch (IOException error) { return "Capri couldn't start her uninstaller. " + error.Message; }
                catch (UnauthorizedAccessException error) { return "Capri couldn't start her uninstaller. " + error.Message; }
                catch (System.ComponentModel.Win32Exception error) { return "Capri couldn't start her uninstaller. " + error.Message; }
            }
            Quit();
            return null;
        }
    }

    internal sealed partial class Mainframe
    {
        private Key uninstallKey;

        private void BuildUninstall(int y)
        {
            Section("UNINSTALL >", 0, y);
            uninstallKey = Make("Uninstall Capri", 28, y + 24, 328, 22, delegate { ShowUninstall(); });
            uninstallKey.Accent = Hot;
            uninstallKey.AccessibleName = "Uninstall Capri: remove her from this PC, and choose whether everything she knows goes too";
            Label hint = Caption("Removes her from this PC. You choose whether\nher memories, chats and keys go too.", 28, y + 54, Look.Mono(8.5f, FontStyle.Regular, GraphicsUnit.Point), Faint);
            hint.AutoSize = false;
            hint.Bounds = new Rectangle(28, y + 54, 328, 36);
        }

        internal static string UninstallWords(int kind)
        {
            if (kind == Companion.KindStore) return "Installed apps opens and Capri closes. Find CapriAI (the Microsoft Store copy), then choose Uninstall.";
            if (kind == Companion.KindLoose) return "She closes, then this copy of Capri.exe and her Start with Windows entry are deleted.";
            return "She closes, then her app, brain and voice downloads, shortcuts and Installed apps entry are removed.";
        }

        internal const string ForgetWords = "Her memories, notes, chats, keys, settings, mods, her computer and her downloads. Your clips and Obsidian vault stay.";

        internal void ShowUninstall()
        {
            int kind = capri.Goodbye;
            string blocked = capri.ForgetNote;
            using (Form dialog = new Form())
            {
                dialog.SuspendLayout();
                dialog.AutoScaleMode = AutoScaleMode.None;
                dialog.Text = "Uninstall Capri";
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.MaximizeBox = false;
                dialog.MinimizeBox = false;
                dialog.ShowInTaskbar = false;
                dialog.StartPosition = FormStartPosition.Manual;
                dialog.BackColor = Neon.Sheet;
                dialog.ForeColor = Neon.SheetInk;
                dialog.Font = Look.Mono(9f, FontStyle.Regular, GraphicsUnit.Point);
                dialog.ClientSize = new Size(520, 204);
                Label say = Hint(UninstallWords(kind), 38, 34);
                CheckBox wipe = new CheckBox { Text = "Also delete everything she knows", Bounds = new Rectangle(16, 82, 488, 24), FlatStyle = FlatStyle.Flat, BackColor = Neon.Sheet, ForeColor = Neon.SheetInk };
                wipe.AccessibleName = "Also delete everything she knows: " + ForgetWords;
                Label wipeNote = Hint(blocked ?? (kind == Companion.KindStore ? "Leave this unchecked to keep her shared data. " + ForgetWords : ForgetWords), 110, 42);
                wipe.Enabled = blocked == null;
                wipe.Visible = blocked == null || kind != Companion.KindStore;
                Button go = DialogButton(kind == Companion.KindStore ? "Open Settings" : "Uninstall", 16, 158, 180, Hot);
                Button cancel = DialogButton("Cancel", 404, 158, 100, Neon.SheetDim);
                wipe.CheckedChanged += delegate { go.Text = kind == Companion.KindStore ? (wipe.Checked ? "Forget, then Settings" : "Open Settings") : wipe.Checked ? "Uninstall and forget" : "Uninstall"; };
                go.Click += delegate
                {
                    string problem = capri.Uninstall(wipe.Checked);
                    if (problem != null) { Notice.Tell(dialog, problem, "Capri couldn't uninstall", true); return; }
                    dialog.Close();
                };
                cancel.Click += delegate { dialog.Close(); };
                dialog.CancelButton = cancel;
                dialog.Controls.AddRange(new Control[] { Heading("UNINSTALL CAPRI >", 12), say, wipe, wipeNote, go, cancel });
                Form owner = MainframeGlass.VisibleWindow ?? (Form)this;
                Fit(dialog);
                Rectangle area = Screen.FromControl(owner).WorkingArea;
                int x = owner.Left + (owner.Width - dialog.Width) / 2, y = owner.Top + (owner.Height - dialog.Height) / 2;
                dialog.Location = new Point(Math.Max(area.Left, Math.Min(area.Right - dialog.Width, x)), Math.Max(area.Top, Math.Min(area.Bottom - dialog.Height, y)));
                dialog.ShowDialog(owner);
            }
        }

        internal string UninstallShown { get { return uninstallKey == null ? "missing" : uninstallKey.Text + " | " + (uninstallKey.Accent == Hot ? "hot" : "plain"); } }
    }
}
