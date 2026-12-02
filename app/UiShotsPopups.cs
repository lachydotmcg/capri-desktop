using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal static partial class UiShots
    {
        static partial void Popups(string folder, List<string> checks)
        {
            Directory.CreateDirectory(folder);
            int made = 0;
            foreach (float scale in new[] { 1f, 1.5f, 2f })
            {
                string size = ((int)(scale * 100)).ToString();
                Notice.Unit = scale;
                try
                {
                    KeyValuePair<string, Action<Button>>[] keys =
                    {
                        new KeyValuePair<string, Action<Button>>("Copy error details", null),
                        new KeyValuePair<string, Action<Button>>("Help page", null)
                    };
                    using (Notice plain = new Notice("Capri saved your settings and will use them the next time she starts.", "Settings saved", false))
                        Snap(plain, Path.Combine(folder, "notice-plain-" + size + ".png"));
                    using (Notice failed = new Notice("Capri couldn't reach her brain. Check that the address is right and that the server is running, then try again.", "Something went wrong", true, keys))
                        Snap(failed, Path.Combine(folder, "notice-error-" + size + ".png"));
                }
                finally { Notice.Unit = 0; }
                using (Question ask = new Question("Delete this chat? Capri will forget everything you said in it, and it can't be brought back.", "Delete chat", scale))
                {
                    ask.Lay(new Rectangle(0, 0, 1920, 1080), Rectangle.Empty);
                    Snap(ask, Path.Combine(folder, "question-" + size + ".png"));
                }
                using (Mainframe.HintCard tip = new Mainframe.HintCard())
                {
                    Rectangle area = new Rectangle(0, 0, 1920, 1080), control = new Rectangle(120, 400, 92, 46);
                    if (!tip.Place("Mute", scale, control, area)) throw new Exception("A short hover tip did not fit at " + size);
                    if (tip.Height > (int)Math.Ceiling(52 * scale)) throw new Exception("A short hover tip came out too tall at " + size);
                    Snap(tip, Path.Combine(folder, "tip-short-" + size + ".png"));
                    if (!tip.Place("Volume", "Mainframe > Settings > VOICE > Volume sets how loud Capri speaks. Turn it down if she is too loud, or up if you can't hear her over a call.", scale, control, area)) throw new Exception("A long hover tip did not fit at " + size);
                    Snap(tip, Path.Combine(folder, "tip-long-" + size + ".png"));
                }
                using (ContextMenuStrip menu = new ContextMenuStrip { Renderer = new Mainframe.MenuLook(), ShowImageMargin = false, ShowCheckMargin = true })
                {
                    menu.Font = new Font(menu.Font.FontFamily, 9f * scale, FontStyle.Regular, GraphicsUnit.Point);
                    menu.Items.Add("Open Capri");
                    ToolStripMenuItem on = new ToolStripMenuItem("Start with Windows") { Checked = true };
                    menu.Items.Add(on);
                    menu.Items.Add("Mute microphone");
                    menu.Items.Add(new ToolStripMenuItem("Pause for an hour") { Enabled = false });
                    menu.Items.Add(new ToolStripSeparator());
                    ToolStripMenuItem more = new ToolStripMenuItem("Look");
                    more.DropDownItems.Add("Wine");
                    menu.Items.Add(more);
                    menu.Items.Add("Quit");
                    menu.CreateControl();
                    menu.Size = menu.GetPreferredSize(Size.Empty);
                    menu.Items[2].Select();
                    Snap(menu, Path.Combine(folder, "menu-" + size + ".png"));
                }
                made += 5;
            }
            checks.Add("PASS ui shots popups: " + made + " window stills drawn in glass");
        }

        private static void Snap(Control window, string path)
        {
            using (Bitmap shot = new Bitmap(Math.Max(1, window.Width), Math.Max(1, window.Height)))
            {
                window.CreateControl();
                ToolStrip strip = window as ToolStrip;
                if (strip == null) window.DrawToBitmap(shot, new Rectangle(Point.Empty, window.Size));
                using (Graphics g = Graphics.FromImage(shot))
                {
                    if (strip != null)
                    {
                        strip.Renderer.DrawToolStripBackground(new ToolStripRenderEventArgs(g, strip));
                        Strip(g, strip);
                    }
                    else Children(g, window, Point.Empty);
                }
                shot.Save(path, ImageFormat.Png);
            }
        }

        private static void Children(Graphics g, Control parent, Point at)
        {
            foreach (Control child in parent.Controls)
            {
                if (child.Width <= 0 || child.Height <= 0) continue;
                child.CreateControl();
                using (Bitmap part = new Bitmap(child.Width, child.Height))
                {
                    child.DrawToBitmap(part, new Rectangle(Point.Empty, child.Size));
                    g.DrawImageUnscaled(part, at.X + child.Left, at.Y + child.Top);
                }
                Children(g, child, new Point(at.X + child.Left, at.Y + child.Top));
            }
        }

        private static void Strip(Graphics g, ToolStrip strip)
        {
            ToolStripRenderer look = strip.Renderer;
            foreach (ToolStripItem item in strip.Items)
            {
                GraphicsState saved = g.Save();
                g.TranslateTransform(item.Bounds.X, item.Bounds.Y);
                g.SetClip(new Rectangle(0, 0, item.Width, item.Height));
                ToolStripSeparator line = item as ToolStripSeparator;
                if (line != null) { look.DrawSeparator(new ToolStripSeparatorRenderEventArgs(g, line, false)); g.Restore(saved); continue; }
                look.DrawMenuItemBackground(new ToolStripItemRenderEventArgs(g, item));
                ToolStripMenuItem row = (ToolStripMenuItem)item;
                int pad = item.Height / 4;
                if (row.Checked) look.DrawItemCheck(new ToolStripItemImageRenderEventArgs(g, item, new Rectangle(pad / 2, 0, item.Height, item.Height)));
                if (row.HasDropDownItems) look.DrawArrow(new ToolStripArrowRenderEventArgs(g, item, new Rectangle(item.Width - item.Height, 0, item.Height, item.Height), item.Enabled ? strip.ForeColor : Color.Gray, ArrowDirection.Right));
                g.Restore(saved);
                saved = g.Save();
                g.SetClip(item.Bounds);
                look.DrawItemText(new ToolStripItemTextRenderEventArgs(g, item, item.Text, new Rectangle(item.Bounds.X + item.Height + pad, item.Bounds.Y, item.Width - item.Height * 2, item.Height), item.Enabled ? strip.ForeColor : Color.Gray, item.Font, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix));
                g.Restore(saved);
            }
            look.DrawToolStripBorder(new ToolStripRenderEventArgs(g, strip));
        }
    }
}
