using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal static partial class UiShots
    {
        static partial void Other(string folder, Bitmap face, List<string> checks)
        {
            string scratch = Path.Combine(Path.GetTempPath(), "Capri-ui-shots-" + Guid.NewGuid().ToString("N"));
            string project = Path.Combine(scratch, "Studio");
            Directory.CreateDirectory(project);
            try
            {
                string attachment = Path.Combine(project, "timing-notes.txt");
                File.WriteAllText(attachment, "Target update interval: one second.");
                foreach (int scale in new[] { 100, 150, 200 })
                {
                    string data = Path.Combine(scratch, scale.ToString());
                    using (Workspace work = new Workspace(data, "Capri-ui-shots-" + Guid.NewGuid().ToString("N")) { Home = Path.Combine(scratch, "Home") })
                    using (WorkspaceWindow window = new WorkspaceWindow(work, delegate { return false; }, scale / 100f, false))
                    {
                        window.PathAlias = delegate(string path) { return path.Replace(scratch, @"C:\Workspace"); };
                        window.ShowInTaskbar = false;
                        window.Location = new Point(SystemInformation.VirtualScreen.Right + 64, SystemInformation.VirtualScreen.Top);
                        Size expected = new Size(WorkspaceWindow.Wide * scale / 100, WorkspaceWindow.Tall * scale / 100);
                        window.MaximumSize = expected;
                        window.Show();
                        if (window.ClientSize != expected)
                        {
                            const int noMove = 0x0002, noZOrder = 0x0004, noActivate = 0x0010;
                            if (!Native.SetWindowPos(window.Handle, IntPtr.Zero, 0, 0, expected.Width, expected.Height, noMove | noZOrder | noActivate)
                                || window.ClientSize != expected)
                                throw new InvalidOperationException("Could not set the Workspace capture size to " + expected + ".");
                        }
                        string prefix = Path.Combine(folder, "workspace-" + scale + "-");
                        if (window.Chat == null || window.ItemCount != 0)
                            throw new InvalidOperationException("Workspace did not open into an empty chat.");

                        using (Bitmap fresh = WorkspaceShot(window, prefix + "fresh.png", expected))
                        {
                            WorkspaceChat chat = work.NewChat(project, false);
                            chat.Title = "Studio clock";
                            work.Trust(chat, true);
                            work.Add(chat, new WorkspaceItem { Kind = "user", Text = "Can you review the clock update interval?" });
                            work.Add(chat, new WorkspaceItem { Kind = "tool", Name = "Read", Id = "read-clock", Turn = "review", Text = "Read Clock.cs", Input = HuskJson.Write(HuskJson.Map("file_path", Path.Combine(project, "Clock.cs"))) });
                            work.Add(chat, new WorkspaceItem { Kind = "result", Id = "read-clock", Turn = "review", Text = "The clock updates once per second." });
                            work.Add(chat, new WorkspaceItem { Kind = "text", Text = "## Clock review\n\nThe display and timer both use a **one-second interval**.\n\n```cs\nvar interval = TimeSpan.FromSeconds(1);\n```" });
                            window.ShowChat(chat);
                            window.AddPaths(new string[0], new[] { attachment });
                            if (!window.Chips.Contains("file timing-notes.txt"))
                                throw new InvalidOperationException("Workspace did not show the mock attachment.");

                            using (Bitmap conversation = WorkspaceShot(window, prefix + "conversation.png", expected))
                            {
                                WorkspaceShotsDiffer(fresh, conversation, window.Named("Conversation").Bounds);
                                WorkspaceItem approval = new WorkspaceItem
                                {
                                    Kind = "approval", Name = "Bash", Text = "Bash: dotnet test",
                                    Input = HuskJson.Write(HuskJson.Map("command", "dotnet test", "description", "Run the clock tests"))
                                };
                                approval.Ask = new WorkspaceApproval { Item = approval };
                                using (approval.Ask.Answered)
                                {
                                    work.Add(chat, approval);
                                    window.RefreshChat();
                                    if (window.Find("Allow") == null || window.Find("Deny") == null)
                                        throw new InvalidOperationException("Workspace did not show the pending approval controls.");
                                    using (Bitmap pending = WorkspaceShot(window, prefix + "approval.png", expected))
                                        WorkspaceShotsDiffer(conversation, pending, window.Named("Conversation").Bounds);
                                }
                            }
                        }
                    }
                }
            }
            finally { Directory.Delete(scratch, true); }
            checks.Add("PASS ui shots Workspace empty chat, conversation with attachment, and pending approval at 100%, 150%, and 200%");
        }

        private static Bitmap WorkspaceShot(WorkspaceWindow window, string path, Size expected)
        {
            window.FlushChanges();
            window.ScrollToEnd();
            window.Refresh();
            LookShots.Flush();
            window.Picture(path);
            Bitmap shot = new Bitmap(path);
            if (shot.Size != new Size(expected.Width + 2 * LookShots.Margin, expected.Height + 2 * LookShots.Margin))
            {
                shot.Dispose();
                throw new InvalidOperationException("Unexpected Workspace screenshot size: " + path);
            }
            Color inside = shot.GetPixel(LookShots.Margin + window.Z(8), LookShots.Margin + window.Z(64));
            if (inside.R < 10 || inside.R <= inside.G || inside.R >= 128 || inside.B >= 128)
            {
                shot.Dispose();
                throw new InvalidOperationException("Missing Workspace glass background: " + path);
            }
            return shot;
        }

        private static void WorkspaceShotsDiffer(Bitmap previous, Bitmap next, Rectangle transcript)
        {
            transcript.Offset(LookShots.Margin, LookShots.Margin);
            int changed = 0;
            for (int y = transcript.Top; y < transcript.Bottom; y += 4)
                for (int x = transcript.Left; x < transcript.Right; x += 4)
                    if (previous.GetPixel(x, y).ToArgb() != next.GetPixel(x, y).ToArgb() && ++changed >= 20) return;
            throw new InvalidOperationException("Workspace screenshot did not show the changed conversation.");
        }
    }
}
