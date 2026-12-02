using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace CapriDesktop
{
    internal static partial class UiShots
    {
        internal static void Holo(string folder, Bitmap face, List<string> checks)
        {
            Directory.CreateDirectory(folder);
            if (Environment.GetEnvironmentVariable("CAPRI_HOLO_OLD") == "1") GlassLook.Forced = false;
            HoloArt art = null;
            try { art = new HoloArt(typeof(HoloArt).Assembly, false); }
            catch (Exception) { art = null; }
            if (art == null)
            {
                string root = Environment.GetEnvironmentVariable("CAPRI_HOLO_ART") ?? "/home/user/capri-desktop/assets/holocall";
                art = new HoloArt(delegate(string name) { return File.OpenRead(Path.Combine(root, name)); }, false);
            }
            using (art)
            {
                HoloInk.Family = delegate(string role) { return null; };
                foreach (float scale in new[] { 1f, 1.5f, 2f })
                {
                    string tag = ((int)(scale * 100)).ToString();
                    HoloView idle = new HoloView { InCall = true, CanTalk = true, CanMute = true, CanEnd = true, CanCamera = true, CallName = "Squad VC", Elapsed = TimeSpan.FromSeconds(267), Listening = true };
                    HoloView speaking = new HoloView { InCall = true, CanTalk = true, TalkOn = true, CanMute = true, CanEnd = true, CanCamera = true, CallName = "Squad VC", Speaking = true, Caption = "ok so the shader bug is your normals, they're flipped on the back faces", Elapsed = TimeSpan.FromSeconds(267) };
                    HoloView muted = new HoloView { InCall = true, CanTalk = true, CanMute = true, Muted = true, CanCamera = true, CameraOn = true, CallName = "Squad VC", Elapsed = TimeSpan.FromSeconds(267) };
                    Compact(folder, "holocall-idle-" + tag, art, HoloPose.Idle, idle, scale, HoloAction.None);
                    Compact(folder, "holocall-speaking-" + tag, art, HoloPose.Speaking, speaking, scale, HoloAction.None);
                    Compact(folder, "holocall-muted-" + tag, art, HoloPose.Idle, muted, scale, HoloAction.Mic);
                    Full(folder, "fullsize-speaking-" + tag, art, speaking, scale, HoloAction.None);
                    Full(folder, "fullsize-exit-" + tag, art, idle, scale, HoloAction.Exit);
                }
                using (Bitmap picture = new Bitmap(art.Pose(HoloPose.Idle)))
                    File.WriteAllBytes(Path.Combine(folder, "holocall-camera.jpg"), HoloInk.CameraFrame(picture));
            }
            checks.Add("PASS ui shots holo: Holocall and Full size frames at 100/150/200");
        }

        private static void Compact(string folder, string name, HoloArt art, HoloPose pose, HoloView view, float scale, HoloAction hover)
        {
            Size size = HoloInk.CompactSize(scale);
            using (Bitmap picture = HoloInk.Scaled(art.Pose(pose), HoloInk.FaceSize(scale), true))
            using (Bitmap layer = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb))
            using (Bitmap sheet = new Bitmap(size.Width + 40, size.Height + 40, PixelFormat.Format32bppArgb))
            {
                HoloScene scene = new HoloScene { Face = picture, Time = 1, View = view, Hover = hover };
                using (Graphics canvas = Graphics.FromImage(layer)) { canvas.Clear(Color.Transparent); HoloInk.DrawCompact(canvas, scale, scene); }
                using (Graphics canvas = Graphics.FromImage(sheet))
                {
                    canvas.Clear(Color.FromArgb(52, 54, 66));
                    canvas.DrawImageUnscaled(layer, 20, 20);
                }
                sheet.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
            }
        }

        private static void Full(string folder, string name, HoloArt art, HoloView view, float scale, HoloAction hover)
        {
            Size size = new Size((int)(960 * scale), (int)(540 * scale));
            using (Bitmap picture = HoloInk.Scaled(art.Pose(view.Speaking ? HoloPose.Speaking : HoloPose.Idle), size, true))
            using (Bitmap layer = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb))
            {
                HoloScene scene = new HoloScene { Face = picture, Time = 1, View = view, Hover = hover, ChipShare = 1 };
                using (Graphics canvas = Graphics.FromImage(layer)) { canvas.Clear(Color.Transparent); HoloInk.DrawFull(canvas, size, scene); }
                layer.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
            }
        }
    }
}
