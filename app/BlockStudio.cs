using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace CapriDesktop
{
    internal static class BlockStudio
    {
        private static string Read(string name)
        {
            using (Stream input = typeof(BlockStudio).Assembly.GetManifestResourceStream("Capri.Blueprints." + name))
            {
                if (input == null) throw new IOException("Missing blueprint resource.");
                using (StreamReader reader = new StreamReader(input, new UTF8Encoding(false, true)))
                    return reader.ReadToEnd().Replace("\r\n", "\n");
            }
        }

        private static string Digest(string value)
        {
            using (SHA256 hash = SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }

        internal static string Target(string file)
        {
            if (!string.Equals(Path.GetExtension(file), ".html", StringComparison.OrdinalIgnoreCase) ||
                file.IndexOf(':', 2) >= 0)
                throw new FormatException("Choose a filename ending in .html.");
            return PlacerEyes.LocalFile(file, true);
        }

        internal static string Page(BlockBlueprint model)
        {
            string layout = Read("studio.html").Replace("@@LICENSE@@", WebUtility.HtmlEncode(Read("LICENSE")));
            string style = Read("studio.css");
            string code = Read("core.js") + "\n;\n" + Read("studio.js").Replace("@@TEMPLATE@@", Convert.ToBase64String(Encoding.UTF8.GetBytes(layout)));
            if (style.IndexOf("</style", StringComparison.OrdinalIgnoreCase) >= 0 || code.IndexOf("</script", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new IOException("Unexpected markup in blueprint resources.");
            return layout.Replace("@@CSSHASH@@", Digest(style)).Replace("@@JSHASH@@", Digest(code))
                .Replace("@@DATA@@", Convert.ToBase64String(Encoding.UTF8.GetBytes(model.Json())))
                .Replace("@@STYLE@@", style).Replace("@@CODE@@", code);
        }
    }
}
