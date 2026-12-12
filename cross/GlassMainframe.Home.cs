using System;
using System.Collections.Generic;
using Avalonia.Controls;

namespace CapriDesktop
{
    internal sealed partial class MainframeGlass
    {
        private readonly Dictionary<string, Window> sheets = new Dictionary<string, Window>(StringComparer.Ordinal);
        private bool portraitBound;

        internal void BindPortrait()
        {
            if (portraitBound) return;
            portraitBound = true;
            Portrait.Live = delegate { return Capri == null ? null : Capri.GlassCallView(); };
            Portrait.Visible = delegate
            {
                Window shown = Shown();
                return shown == null || (shown.IsVisible && shown.WindowState != WindowState.Minimized);
            };
            Portrait.Loaded = delegate { PortraitReady = true; Changed(); };
        }

        internal void ToggleMotion()
        {
            GlassMotion.Setting = GlassMotion.Effective == GlassMotionMode.Full ? GlassMotionMode.Reduced : GlassMotionMode.Full;
            Changed();
        }

        internal void OpenMenu(ContextMenu menu)
        {
            Window shown = Shown();
            if (menu == null || shown == null || !shown.IsVisible) return;
            menu.Open(shown);
        }

        internal void OpenSheet(string kind)
        {
            Pet pet = Capri;
            if (pet == null) return;
            Window open;
            if (sheets.TryGetValue(kind, out open))
            {
                open.WindowState = WindowState.Normal;
                open.Activate();
                return;
            }
            pet.GlassSheetsReady();
            double zoom = Pet.FrameSize(pet.Saved.MainframeSize) == 0 ? 1 : pet.Saved.MainframeSize / 100.0;
            Window sheet;
            switch (kind)
            {
                case "resources": sheet = new ResourcesSheet(pet); break;
                case "spend": sheet = new MainframeSheet(pet, "spend", "spend", "SPEND >"); break;
                case "security": sheet = new MainframeSheet(pet, "SECURITY", "security"); break;
                case "layers": sheet = new MainframeSheet(pet, "VOICE LAYERS", "layers"); break;
                case "brain": sheet = new MainframeSheet(pet, "Change her brain", "brain", "CHANGE HER BRAIN"); break;
                case "server": sheet = new MainframeSheet(pet, "CUSTOM LOCAL", "server"); break;
                case "thinking": sheet = new MainframeSheet(pet, "EXTRA REQUEST JSON", "thinking"); break;
                case "vault": sheet = new MainframeSheet(pet, "MEMORY VAULT", "vault"); break;
                case "uninstall": sheet = new MainframeSheet(pet, "UNINSTALL CAPRI", "uninstall"); break;
                case "memory": sheet = new MemorySheet(pet); break;
                case "remote": sheet = new RemoteSheet(pet.ReadRemote, pet.SetRemote, pet.NewRemoteCode, pet.CloseRemoteCode, pet.AllowRemote, pet.DenyRemote, pet.RevokeRemote, pet.RemoveRemotePhones, pet.SetRemoteHost, zoom); break;
                default: return;
            }
            sheets[kind] = sheet;
            sheet.Closed += delegate { sheets.Remove(kind); };
            Window shown = Shown();
            if (shown != null && shown.IsVisible) sheet.Show(shown);
            else sheet.Show();
        }
    }
}
