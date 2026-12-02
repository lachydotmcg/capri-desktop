using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal static partial class UiShots
    {
        static partial void Talk(string folder, Bitmap face, List<string> checks)
        {
            Directory.CreateDirectory(folder);
            int saved = 0;
            foreach (float s in new[] { 1f, 1.5f, 2f })
            {
                string size = ((int)Math.Round(s * 100)).ToString();
                saved += TypeShots(folder, s, size);
                saved += SpeechShots(folder, s, size);
                saved += TaskShots(folder, s, size);
            }
            checks.Add("PASS ui shots talk " + saved + " pictures");
        }

        private static int TypeShots(string folder, float s, string size)
        {
            int count = 0;
            foreach (bool edit in new[] { false, true })
                foreach (int state in new[] { 0, 1, 2 })
                {
                    if (edit && state == 2) continue;
                    using (TypeBox box = new TypeBox(edit))
                    {
                        Type type = typeof(TypeBox);
                        BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic;
                        type.GetField("scale", any).SetValue(box, s);
                        type.GetField("typed", any).SetValue(box, Neon.Type(15 * s, false, System.Drawing.GraphicsUnit.Pixel));
                        type.GetField("label", any).SetValue(box, Neon.Type(12.5f * s, true, System.Drawing.GraphicsUnit.Pixel));
                        box.Width = (int)SpeechBox.PanelWidth(s);
                        if (state == 1) box.Draft = edit ? "open my notes and write the shopping list" : "what's the weather like";
                        if (state == 2) box.CallMode = true;
                        type.GetMethod("Arrange", any).Invoke(box, null);
                        box.CreateControl();
                        using (Bitmap picture = new Bitmap(box.Width, box.Height))
                        {
                            box.DrawToBitmap(picture, new Rectangle(0, 0, box.Width, box.Height));
                            using (Graphics paint = Graphics.FromImage(picture))
                                foreach (Control child in box.Controls)
                                {
                                    if (!Wanted(child)) continue;
                                    using (Bitmap part = new Bitmap(child.Width, child.Height))
                                    {
                                        child.DrawToBitmap(part, new Rectangle(0, 0, child.Width, child.Height));
                                        paint.DrawImage(part, child.Left, child.Top);
                                    }
                                }
                            picture.Save(Path.Combine(folder, (edit ? "edit" : "type") + "-" + (state == 0 ? "empty" : state == 1 ? "typed" : "call") + "-" + size + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                            count++;
                        }
                    }
                }
            return count;
        }

        private static bool Wanted(Control child)
        {
            MethodInfo state = typeof(Control).GetMethod("GetState", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(int) }, null);
            return state == null || (bool)state.Invoke(child, new object[] { 2 });
        }

        private static int SpeechShots(string folder, float s, string size)
        {
            int count = 0;
            string longer = "Sure. I opened your notes and started the list: milk, eggs, bread, two lemons, coffee beans and the good soap. I can also set a reminder for Saturday morning so you don't forget the market, and move the rest of the week around it if you like. Say the word and I'll add what's missing from last week's list too.";
            string[] names = { "short", "long", "ask", "askcard" };
            for (int state = 0; state < names.Length; state++)
                using (SpeechBox box = new SpeechBox())
                {
                    box.State = TalkState.Talking;
                    box.Heard = "put milk and eggs on my list";
                    box.Prompt = "> you: ";
                    box.Reply = state == 1 ? longer : state == 0 ? "Done. Milk and eggs are on your list." : state == 2 ? "Want me to send that message to Dad now?" : "I'd like to close your browser window to finish this.";
                    box.Revealed = box.Reply.Length;
                    if (state == 2) box.Choose(delegate(bool yes) { });
                    if (state == 3) box.Choose(delegate(bool yes) { }, "Close window", new[] { "Firefox: capri notes", "Unsaved tabs: 2" });
                    Point at;
                    Rectangle area = new Rectangle(0, 0, 900, 700);
                    using (Bitmap picture = box.Render(s, new Point(300, 400), new Point(300, 640), area, true, out at))
                        picture.Save(Path.Combine(folder, "speech-" + names[state] + "-" + size + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    count++;
                }
            return count;
        }

        private static int TaskShots(string folder, float s, string size)
        {
            int count = 0;
            List<JobStep> steps = new List<JobStep>
            {
                new JobStep { Label = "Opened Notepad", Finished = true },
                new JobStep { Label = "Typed the shopping list", Finished = true },
                new JobStep { Label = "Saving the file as list.txt" }
            };
            using (Bitmap picture = TaskPanel.Frame("write my shopping list in notepad and save it", steps, null, null, "", true, 1, s, true, "MIC: ON"))
            { picture.Save(Path.Combine(folder, "task-running-" + size + ".png"), System.Drawing.Imaging.ImageFormat.Png); count++; }
            List<JobStep> snag = new List<JobStep>(steps);
            snag[2] = new JobStep { Label = "Couldn't click or type there. Run Capri as administrator.", Finished = true, Failed = true };
            using (Bitmap picture = TaskPanel.Frame("write my shopping list in notepad and save it", snag, null, "failed", "Couldn't get it done.", false, 1, s))
            { picture.Save(Path.Combine(folder, "task-failed-" + size + ".png"), System.Drawing.Imaging.ImageFormat.Png); count++; }
            using (Bitmap picture = TaskPanel.Frame("write my shopping list in notepad and save it", steps.GetRange(0, 2), "thinking about what to do next", null, "", true, 1, s))
            { picture.Save(Path.Combine(folder, "task-thinking-" + size + ".png"), System.Drawing.Imaging.ImageFormat.Png); count++; }
            return count;
        }
    }
}
