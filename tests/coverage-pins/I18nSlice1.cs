using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CapriDesktop;

internal static class I18nSlice1
{
    private const BindingFlags AllStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private static int ThemeHandlerCount()
    {
        FieldInfo field = typeof(Lingo).GetField("Changed", AllStatic);
        Delegate changed = field == null ? null : (Delegate)field.GetValue(null);
        if (changed == null) return 0;
        return changed.GetInvocationList().Count(handler => handler.Method.DeclaringType == typeof(MainframeTheme));
    }

    private static void Require(bool good, string why)
    {
        if (!good) throw new Exception(why);
    }

    internal static void Check(Action<string> pass)
    {
        Func<string, string> oldBundled = Lingo.Bundled;
        string oldTongue = Lingo.Tongue;
        try
        {
            Lingo.Bundled = Pet.WordTable;
            Lingo.Use("German");

            NeonEntry entry = new NeonEntry("API key");
            Require(entry.Cue == "API key", "NeonEntry.Cue should preserve raw English key, got: " + entry.Cue);
            Require((entry.Box.Watermark as string) == "API-Schlüssel", "NeonEntry constructor should translate Box.Watermark to German, got: " + entry.Box.Watermark);

            entry.Cue = "Email address";
            Require(entry.Cue == "Email address", "NeonEntry.Cue setter should preserve raw English key, got: " + entry.Cue);
            Require((entry.Box.Watermark as string) == "E-Mail-Adresse", "NeonEntry.Cue setter should translate Box.Watermark to German, got: " + entry.Box.Watermark);

            Lingo.Use("Spanish");
            entry.Reword();
            Require(entry.Cue == "Email address", "NeonEntry.Reword should preserve raw English key, got: " + entry.Cue);
            Require((entry.Box.Watermark as string) == "Dirección de correo", "NeonEntry.Reword should retranslate Box.Watermark to Spanish, got: " + entry.Box.Watermark);

            Lingo.Use(null);
            entry.Reword();
            Require((entry.Box.Watermark as string) == "Email address", "NeonEntry.Reword should restore English Box.Watermark, got: " + entry.Box.Watermark);

            Require(ThemeHandlerCount() == 1, "MainframeTheme should attach exactly 1 Lingo.Changed handler, got: " + ThemeHandlerCount());
            MainframeTheme.AttachLingo();
            MainframeTheme.AttachLingo();
            Require(ThemeHandlerCount() == 1, "MainframeTheme.AttachLingo should be idempotent, got: " + ThemeHandlerCount());
            MainframeTheme.DetachLingo();
            Require(ThemeHandlerCount() == 0, "MainframeTheme.DetachLingo should detach handler, got: " + ThemeHandlerCount());
            MainframeTheme.DetachLingo();
            Require(ThemeHandlerCount() == 0, "MainframeTheme.DetachLingo should be idempotent, got: " + ThemeHandlerCount());
            MainframeTheme.AttachLingo();
            Require(ThemeHandlerCount() == 1, "MainframeTheme.AttachLingo should re-attach handler cleanly, got: " + ThemeHandlerCount());

            Task.Run(delegate { Lingo.Use("German"); }).GetAwaiter().GetResult();
            Require(Lingo.Tongue == "German", "Background Lingo.Use should complete cleanly with MainframeTheme subscribed");

            Lingo.Use("German");
            Require(Mainframe.ScoreQuery("Volume", "AUDIO", "Lautstärke") == 1000, "exact localized German match should score 1000");
            Require(Mainframe.ScoreQuery("Volume", "AUDIO", "laut") == 900, "prefix localized German match should score 900");
            Require(Mainframe.ScoreQuery("Advanced Settings", "MAINFRAME", "einstellungen erweiterte") == 800, "word-start localized German match should score 800");
            Require(Mainframe.ScoreQuery("Volume", "AUDIO", "Volume") == 1000, "English exact match should still score 1000");
            Require(Mainframe.ScoreQuery("Volume", "AUDIO", "   ") == 0, "blank query should score 0");

            Lingo.Use("Spanish");
            Require(Mainframe.ScoreQuery("Volume", "AUDIO", "Volumen") == 1000, "exact localized Spanish match should score 1000");
            Require(Mainframe.ScoreQuery("Advanced Settings", "MAINFRAME", "avanzados ajustes") == 800, "word-start localized Spanish match should score 800");
            Require(Mainframe.ScoreQuery("Volume", "AUDIO", "Lautstärke") == 0, "previous language translation should not match after switch");

            Lingo.Use(null);
            Require(Mainframe.ScoreQuery("Volume", "AUDIO", "Volumen") == 0, "localized query should not match in English");

            pass("i18n slice 1: NeonEntry preserves rawCue and translates on construct/Cue/Reword, MainframeTheme attaches/detaches Lingo.Changed idempotently, and Mainframe search matches localized found.Local labels");
        }
        finally
        {
            Lingo.Bundled = oldBundled;
            Lingo.Use(oldTongue);
            MainframeTheme.AttachLingo();
        }
    }
}
