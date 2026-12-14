using System.Collections.Generic;
using Avalonia.Controls;
using System.Linq;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        internal void OpenWebsites() { OpenWebsiteChecks(); }

        internal void OpenPrivacySheet() { OpenPrivacy(); }
    }

    internal sealed partial class Pet
    {
        internal void GlassOpenWorkspace()
        {
            string said = WorkspaceTool(new ToolArguments { Action = "open" });
            if (!string.IsNullOrEmpty(said)) Talk.Answer("(workspace)", said);
        }

        private MenuItem PrivacyMenu()
        {
            MenuItem privacy = new MenuItem { Header = "Privacy settings" };
            ToolTip.SetTip(privacy, "Choose where Capri can connect");
            privacy.Items.Add(new MenuItem { Header = "Offline" });
            privacy.SubmenuOpened += delegate { Program.Guard(delegate { FillPrivacyMenu(privacy); }); };
            return privacy;
        }

        internal void FillPrivacyMenu(MenuItem menu)
        {
            menu.Items.Clear();
            MenuItem offline = new MenuItem { Header = "Offline", ToggleType = MenuItemToggleType.CheckBox, IsChecked = NetGate.Offline };
            ToolTip.SetTip(offline, "Stop all outside connections. Local connections still work.");
            offline.Click += delegate { Program.Guard(delegate { NetGate.Offline = !NetGate.Offline; }); };
            menu.Items.Add(offline);
            foreach (NetPlace[] group in new[] { NetGate.Places, NetGate.Groups })
            {
                menu.Items.Add(new Separator());
                foreach (NetPlace place in group)
                {
                    string id = place.Id;
                    MenuItem item = new MenuItem { Header = place.Name, ToggleType = MenuItemToggleType.CheckBox, IsChecked = id == "points" ? PointsOn : NetGate.On(id) };
                    ToolTip.SetTip(item, place.Sends);
                    item.Click += delegate { Program.Guard(delegate { if (id == "points") SetPointsOn(!PointsOn); else NetGate.Set(id, !NetGate.On(id)); }); };
                    menu.Items.Add(item);
                }
            }
            string[] seen = NetGate.Seen();
            if (seen.Length > 0) menu.Items.Add(new Separator());
            foreach (string host in seen)
            {
                string id = host;
                MenuItem item = new MenuItem { Header = id, ToggleType = MenuItemToggleType.CheckBox, IsChecked = NetGate.On(id) };
                item.Click += delegate { Program.Guard(delegate { NetGate.Set(id, !NetGate.On(id)); }); };
                menu.Items.Add(item);
            }
        }

        internal void HomeToolChecks(List<string> checks)
        {
            string[] wanted = { "workspace", "maker", "websites", "litechoices", "room", "pad", "blocks", "callmode", "extras", "mixer", "modrules", "discord" };
            string[] missing = wanted.Where(id => !GlassHome.All.Any(tool => tool.Id == id)).ToArray();
            if (missing.Length > 0) throw new System.Exception("Her Linux Home is missing " + string.Join(", ", missing) + ".");
            Mainframe frame = GlassModel;
            frame.ChooseCharacter();
            Mainframe.CharacterShelf shelf = frame.Characters;
            if (shelf == null || shelf.Count != 1 + ModList.All.Count(mod => mod.Pack != null) || shelf.Heading != (ModList.CompanionOn == null ? "Capri" : ModList.CompanionOn.Pack.Name) || shelf.CanWear) throw new System.Exception("Her Characters shelf didn't open on her current character.");
            shelf.SelectId(null);
            if (shelf.Heading != "Capri" || !shelf.HasArt || shelf.CanShare) throw new System.Exception("Her Characters shelf didn't show Capri standing.");
            shelf.ImportPack("not-a-pack.txt");
            if (shelf.StatusText != "Choose a " + Mods.CompanionExtension + " pack.") throw new System.Exception("Her Characters shelf took a file that isn't a companion pack.");
            shelf.Close();
            frame.ShowExtras();
            ExtrasSheet extras = frame.Extras;
            string shown = extras.Showing;
            if (shown.Length != 4 || shown[0] != (Saved.Watch ? '1' : '0') || shown[2] != (ClipsOn ? '1' : '0')) throw new System.Exception("EXTRAS didn't show her four extras as they are: " + shown);
            extras.Close();
            frame.OpenMix();
            if (frame.Mix == null || !frame.Mix.Showing.StartsWith(Saved.VoiceInMic && PulseMix.On ? "On:" : MixSheet.Off, System.StringComparison.Ordinal)) throw new System.Exception("VOICE MIXER didn't say whether her voice is in your mic.");
            frame.Mix.Close();
            List<string> heard = MixSheet.Hearing("[{\"source\":12,\"properties\":{\"application.process.binary\":\"Discord\"}},{\"source\":3,\"properties\":{\"application.process.binary\":\"obs\"}}]", "[{\"index\":12,\"name\":\"" + PulseMix.Source + "\"}]");
            if (heard.Count != 1 || heard[0] != "Discord") throw new System.Exception("VOICE MIXER didn't see which apps hear Capri-Mic.");
            MenuItem privacy = PrivacyMenu();
            FillPrivacyMenu(privacy);
            if (privacy.Items.Count < 3 + NetGate.Places.Length + NetGate.Groups.Length || ((MenuItem)privacy.Items[0]).IsChecked != NetGate.Offline || ((MenuItem)privacy.Items[2]).IsChecked != (NetGate.Places[0].Id == "points" ? PointsOn : NetGate.On(NetGate.Places[0].Id)))
                throw new System.Exception("Her Privacy menu lost the offline switch or a connection.");
            checks.Add("PASS her Privacy settings menu has the offline switch and every connection on Linux; PRIVACY on Home opens the connection switches");
            checks.Add("PASS her Home opens CHARACTERS, WORKSPACE, WEBSITE CHECKS, CAPRI LITE, ROOM CAMERA, NEONI PAD, BLOCK PLACER, CALL MODE, EXTRAS, VOICE MIXER and MOD RULES on Linux; the shelf shows who she is, EXTRAS her four extras, and VOICE MIXER which apps hear Capri-Mic");
        }
    }
}
