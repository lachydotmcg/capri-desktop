using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Platform.Storage;

namespace CapriDesktop
{
    // SHARD in her Settings, like Windows' (app/Shard.cs): Export shard saves her as one .capri-shard file, and Import shard puts
    // one on her after she asks. A shard from either app goes into the other.
    internal sealed partial class Mainframe
    {
        // The smoke test hands over the file and the answer here instead of a picker and her box.
        internal Func<bool, string> ShardPick;
        internal Func<bool> ShardAnswer;
        internal string ShardSaid { get; private set; }

        private void BuildShard(int y)
        {
            Section("SHARD", 0, y);
            var export = Key("Export shard", 28, y + 27, 160, 22, ExportShard);
            AutomationProperties.SetName(export, "Export shard: save her personality, memories, voice and looks as one file, without your keys");
            var import = Key("Import shard", 196, y + 27, 160, 22, ImportShard);
            AutomationProperties.SetName(import, "Import shard: put a saved shard on her, after saving who she is now");
            Caption("Carry her to another PC or keep a copy. Keys never go in.", 28, y + 57, 328, 18, MainframeTheme.Faint, 34.0 / 3).Ellipsis = true;
        }

        private async void ExportShard()
        {
            try
            {
                string file = ShardPick != null ? ShardPick(true) : await PickShard(true);
                if (file != null && !closed) TellShard(pet.ExportShard(file));
            }
            catch (Exception error) { if (!closed) TellShard("Couldn't save her shard: " + error.Message); }
        }

        private async void ImportShard()
        {
            try
            {
                string file = ShardPick != null ? ShardPick(false) : await PickShard(false);
                if (file == null || closed || Refused(true)) return;
                if (!(ShardAnswer != null ? ShardAnswer() : RunBox("Import shard", Shard.Ask, "Put it on", "Cancel"))) return;
                TellShard(pet.ImportShard(file));
                ModsChanged();
                Sync();
            }
            catch (Exception error) { if (!closed) TellShard("Couldn't put the shard on: " + error.Message); }
        }

        private void TellShard(string said)
        {
            ShardSaid = said;
            if (ShardPick == null) RunBox("Her shard", said, null, "OK");
        }

        private async Task<string> PickShard(bool saving)
        {
            if (saving ? !StorageProvider.CanSave : !StorageProvider.CanOpen) { TellShard("Couldn't open the file picker."); return null; }
            var kind = new[] { new FilePickerFileType("Capri shards") { Patterns = new[] { "*" + Shard.Extension } } };
            IStorageFolder start = await StorageProvider.TryGetWellKnownFolderAsync(WellKnownFolder.Documents);
            if (saving)
            {
                IStorageFile picked = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = "Save her shard", SuggestedFileName = Shard.Named(DateTime.Now), DefaultExtension = Shard.Extension.TrimStart('.'),
                    FileTypeChoices = kind, ShowOverwritePrompt = true, SuggestedStartLocation = start
                });
                string path = picked?.TryGetLocalPath();
                picked?.Dispose();
                // Some Linux pickers hand back the name as typed, without the ending.
                return path == null || path.EndsWith(Shard.Extension, StringComparison.OrdinalIgnoreCase) ? path : path + Shard.Extension;
            }
            IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Pick her shard", AllowMultiple = false, FileTypeFilter = kind, SuggestedStartLocation = start });
            string chosen = files.Count == 0 ? null : files[0].TryGetLocalPath();
            foreach (IStorageFile file in files) file.Dispose();
            if (files.Count > 0 && chosen == null) TellShard("That shard needs to be a file on this PC.");
            return chosen;
        }
    }
}
