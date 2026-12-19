using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CapriDesktop
{
    // Which app they reach for by kind, learned from the app in front, like Windows (app/Favourites.cs). Windows keeps
    // this in apps-used.txt as tab-separated rows, and so does this: faded, then a count for each program. Mac has no
    // front-app signal in the shared surface, so only Linux learns; the rest of the capability works on both.
    internal static class Favourites
    {
        internal const string FileName = FavouritesShared.FileName;
        internal static string Kept;

        internal static readonly bool Learning = !OperatingSystem.IsMacOS();

        internal static Func<DateTime> Now = delegate { return DateTime.Now; };
        internal static Func<string> Front = delegate { return FrontProgram(); };

        private static readonly FavouritesShared.Store store = new FavouritesShared.Store { KeepPicks = false };
        private static int sampling, stopping, observationVersion;

        internal static string KindOf(string said) { return FavouritesShared.KindOf(said); }

        internal static string Best(string kind)
        {
            if (!FavouritesShared.KnownKind(kind)) return null;
            lock (store.Gate) { FavouritesShared.Load(store, Kept); return FavouritesShared.Best(kind, store.Counts); }
        }

        internal static void Seen(string program, DateTime now)
        {
            FavouritesShared.Seen(store, Kept, Plain(program), now);
        }

        internal static void SheOpened(string program)
        {
            string plain = Plain(program);
            if (plain.Length == 0) return;
            lock (store.Gate)
            {
                FavouritesShared.SheOpened(store, plain, Now());
                observationVersion++;
            }
        }

        // What the app in front is called: the same program name her window list uses, so Best can find its app.
        internal static string FrontProgram()
        {
            if (!Learning) return null;
            try
            {
                IntPtr front = Hands.Foreground();
                if (front == IntPtr.Zero) return null;
                foreach (OpenWindow window in Hands.Windows())
                    if (window.Handle == front) return window.Program;
            }
            catch (Exception) { }
            return null;
        }

        internal static void Sample()
        {
            if (!Learning || Volatile.Read(ref stopping) != 0) return;
            int version;
            lock (store.Gate) version = observationVersion;
            string program = Front();
            lock (store.Gate)
            {
                if (stopping == 0 && observationVersion == version) Seen(program, Now());
            }
        }

        // A slow desktop command or file write can outlive several ticks. Keep only one sample in flight.
        internal static Task SampleInBackground()
        {
            if (!Learning || Volatile.Read(ref stopping) != 0 || Interlocked.CompareExchange(ref sampling, 1, 0) != 0)
                return null;
            return Task.Run(() =>
            {
                try { Sample(); }
                catch (Exception) { }
                finally { Volatile.Write(ref sampling, 0); }
            });
        }

        internal static void Save() { FavouritesShared.Save(store, Kept); }

        internal static void StopAndSave()
        {
            Volatile.Write(ref stopping, 1);
            Save();
        }

        // Start over from what's on disk, which is also how a check reads its own file back.
        internal static void Reload()
        {
            lock (store.Gate)
            {
                observationVersion++;
                FavouritesShared.Reset(store);
            }
        }

        // Her own opens arrive as an app id, argv: for a .desktop entry or exec:, not a program name, so they're
        // reduced the same way the sampler's window program is: the executable without its folder or extension.
        private static string Plain(string program)
        {
            string name = (program ?? "").Trim();
            if (name.Length == 0) return "";
            if (name.StartsWith("argv:", StringComparison.Ordinal))
            {
                try
                {
                    string[] argv = JsonSerializer.Deserialize<string[]>(name.Substring(5));
                    if (argv != null && argv.Length > 0) name = argv[0];
                }
                catch (Exception) { }
            }
            else if (name.StartsWith("exec:", StringComparison.Ordinal)) name = name.Substring(5);
            return FavouritesShared.Plain(name);
        }
    }
}
