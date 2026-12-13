using System;
using System.IO;

namespace CapriDesktop
{
    internal static class WebsiteDisk
    {
        private const UnixFileMode FileModePrivate = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        private const UnixFileMode DirectoryModePrivate = FileModePrivate | UnixFileMode.UserExecute;

        private static void Prepare(string file, bool create)
        {
            var directory = new DirectoryInfo(Path.GetDirectoryName(file));
            if (directory.LinkTarget != null || new FileInfo(file).LinkTarget != null)
                throw new IOException("Website checks cannot use linked storage.");
            if (OperatingSystem.IsWindows())
            {
                if (create) directory.Create();
                return;
            }
            if (create) Directory.CreateDirectory(directory.FullName, DirectoryModePrivate);
            if ((File.GetUnixFileMode(directory.FullName) & ~DirectoryModePrivate) != 0)
                throw new IOException("Website checks storage must be private.");
        }

        internal static byte[] Read(string file)
        {
            Prepare(file, false);
            using FileStream input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(input.SafeFileHandle) & ~FileModePrivate) != 0)
                throw new IOException("Website checks storage must be private.");
            if (input.Length > 2 * 1024 * 1024) throw new IOException("Website checks storage is too large.");
            byte[] bytes = new byte[input.Length];
            input.ReadExactly(bytes);
            return bytes;
        }

        internal static void Write(string file, string temp, byte[] bytes)
        {
            Prepare(file, true);
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = FileModePrivate;
            using FileStream output = new FileStream(temp, options);
            output.Write(bytes);
            output.Flush(true);
        }
    }
}
