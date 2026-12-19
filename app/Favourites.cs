using System;
using System.Collections.Generic;

namespace CapriDesktop
{
    internal static class Favourites
    {
        internal const string FileName = FavouritesShared.FileName;
        internal static string Kept;

        private static readonly FavouritesShared.Store store = new FavouritesShared.Store { KeepPicks = true };

        internal static string KindOf(string said) { return FavouritesShared.KindOf(said); }

        internal static string Name(string kind) { return FavouritesShared.Name(kind); }

        internal static List<string> Choices(string kind)
        {
            if (!FavouritesShared.KnownKind(kind)) return new List<string>();
            lock (store.Gate)
            {
                FavouritesShared.Load(store, Kept);
                return FavouritesShared.Choices(kind, store.Counts);
            }
        }

        internal static void Pick(string kind, string program)
        {
            if (string.IsNullOrEmpty(kind) || string.IsNullOrEmpty(program)) return;
            lock (store.Gate) { FavouritesShared.Load(store, Kept); store.Picks[kind] = FavouritesShared.Plain(program); FavouritesShared.Write(store, Kept); }
        }

        internal static void ClearPick(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return;
            lock (store.Gate) { FavouritesShared.Load(store, Kept); if (store.Picks.Remove(kind)) FavouritesShared.Write(store, Kept); }
        }

        internal static string KindForApp(string name, string id) { return FavouritesShared.KindForApp(name, id); }

        internal static void Remember(string name, string id)
        {
            string kind = KindForApp(name, id);
            if (kind == null) return;
            string kept = !string.IsNullOrWhiteSpace(name) ? name : id;
            Pick(kind, kept);
        }

        internal static void NotThat(string kind, string program)
        {
            if (string.IsNullOrEmpty(kind) || string.IsNullOrEmpty(program)) return;
            lock (store.Gate)
            {
                FavouritesShared.Load(store, Kept);
                string had;
                string plain = FavouritesShared.Plain(program);
                store.Refused[kind] = store.Refused.TryGetValue(kind, out had) && had.Length > 0 ? had + "|" + plain : plain;
                FavouritesShared.Write(store, Kept);
            }
        }

        private static bool Turned(string kind, string program)
        {
            string had;
            if (!store.Refused.TryGetValue(kind ?? "", out had) || string.IsNullOrEmpty(had)) return false;
            foreach (string one in had.Split('|'))
                if (string.Equals(one, program, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        internal static string Ask(string kind)
        {
            if (!string.IsNullOrEmpty(Picked(kind))) return null;
            List<string> all = Choices(kind);
            List<string> worth = new List<string>();
            lock (store.Gate)
            {
                foreach (string one in all)
                {
                    double had;
                    if (store.Counts.TryGetValue(one, out had) && had >= 2 && !Turned(kind, one)) worth.Add(one);
                }
            }
            return worth.Count >= 2 ? worth[0] : null;
        }

        internal static string Picked(string kind)
        {
            lock (store.Gate)
            {
                FavouritesShared.Load(store, Kept);
                string had;
                return store.Picks.TryGetValue(kind ?? "", out had) && had.Length > 0 ? had : null;
            }
        }

        internal static string Best(string kind)
        {
            string told = Picked(kind);
            if (told != null) return told;
            if (!FavouritesShared.KnownKind(kind)) return null;
            lock (store.Gate) { FavouritesShared.Load(store, Kept); return FavouritesShared.Best(kind, store.Counts); }
        }

        internal static void Seen(string program, DateTime now)
        {
            FavouritesShared.Seen(store, Kept, FavouritesShared.Plain(program), now);
        }

        internal static void SheOpened(string program)
        {
            FavouritesShared.SheOpened(store, FavouritesShared.Plain(program), DateTime.Now);
        }

        internal static void Save() { FavouritesShared.Save(store, Kept); }
    }
}
