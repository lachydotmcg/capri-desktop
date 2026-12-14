using System;
using System.Collections.Generic;
using Avalonia.Threading;
using SkiaSharp;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        internal BlockVisionWindow LocalVisionWindow { get; private set; }

        private bool LocalVisionTyped(string words)
        {
            int request = LocalVision.Request(words);
            if (request == 0) return false;
            ExplorePage front = request == 1 ? FrontPage() : null;
            Dispatcher.UIThread.Post(delegate
            {
                Program.Guard(delegate
                {
                    if (quitting) return;
                    if (request == 1) InspectWindow(front);
                    else OpenLocalVision();
                });
            });
            return true;
        }

        internal void OpenLocalVision()
        {
            if (Brain.Off) { LocalVisionNote("Image inspection is paused while No AI is on."); return; }
            ShowLocalVision(null, null);
        }

        private bool WindowInspectionAllowed { get { return Saved.Watch && !Saved.Lite && !Brain.Off && !quitting; } }

        private bool SameFront(ExplorePage front)
        {
            ExplorePage now = FrontPage();
            return now != null && now.Address == front.Address && now.AppId == front.AppId && now.Title == front.Title && now.X == front.X && now.Y == front.Y && now.Width == front.Width && now.Height == front.Height;
        }

        private void InspectWindow(ExplorePage front)
        {
            if (!WindowInspectionAllowed)
            {
                LocalVisionNote(Brain.Off ? "Screen inspection is paused while No AI is on." : Saved.Lite ? "Screen inspection is paused in Lite mode." : "Turn on Watch my screen in Mainframe to inspect a window once.");
                return;
            }
            if (front == null || front.Width < 2 || front.Height < 2) { LocalVisionNote("Focus the app you want to inspect before opening Capri's type box."); return; }
            if (string.IsNullOrWhiteSpace(front.AppId) || PersonalSettings.Skipped(front.AppId, front.Title)) { LocalVisionNote("Capri couldn't inspect this window with your current privacy settings."); return; }
            if ((long)front.Width * front.Height > 24000000) { LocalVisionNote("Capri couldn't get a bounded picture of this window."); return; }
            CapriDesktop.Gdi.Bitmap picture;
            try
            {
                picture = LocalVision.One(delegate { return WindowInspectionAllowed && SameFront(front) && !PersonalSettings.Skipped(front.AppId, front.Title); }, delegate
                {
                    SKBitmap shot = LinuxGames.Grab(new LinuxGame { X = front.X, Y = front.Y, Width = front.Width, Height = front.Height }, PlacerEyes.Wide);
                    return shot == null ? null : new CapriDesktop.Gdi.Bitmap(shot);
                });
            }
            catch (Exception) { LocalVisionNote("Capri couldn't capture this window."); return; }
            if (picture == null) { LocalVisionNote("The window changed or couldn't be read."); return; }
            ShowLocalVision(picture, delegate { return WindowInspectionAllowed && !PersonalSettings.Skipped(front.AppId, front.Title); });
        }

        private void ShowLocalVision(CapriDesktop.Gdi.Bitmap picture, Func<bool> stillAllowed)
        {
            if (LocalVisionWindow != null) LocalVisionWindow.Close();
            BlockVisionWindow window = new BlockVisionWindow(true, picture, stillAllowed);
            LocalVisionWindow = window;
            window.Closed += delegate
            {
                if (LocalVisionWindow == window) LocalVisionWindow = null;
                string draft = window.DraftRequested;
                if (string.IsNullOrEmpty(draft) || quitting || Brain.Off || stillAllowed != null && !stillAllowed()) return;
                string old = (Talk.Typer.Draft ?? "").TrimEnd();
                Talk.Open();
                Talk.Typer.Draft = old.Length == 0 ? draft : old + " " + draft;
                StopExplore();
            };
            window.Show();
        }

        private void LocalVisionNote(string text) { Talk.Notice("(Local vision)", text); }
    }
}
