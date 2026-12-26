using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using CapriDesktop;

internal static class SystemVoiceChecks
{
    private static int failures;
    private static string folder;

    private static void Check(string name, bool good, string shown)
    {
        Console.WriteLine("{0} {1} [{2}]", good ? "PASS" : "FAIL", name, shown);
        if (!good) failures++;
    }

    private static string Problem(Func<byte[]> speak)
    {
        try { speak(); return null; }
        catch (VoiceException error) { return error.Message; }
    }

    private static byte[] Tone(int seconds, bool streamed)
    {
        short[] samples = new short[22050 * seconds];
        for (int i = 0; i < samples.Length; i++) samples[i] = (short)(Math.Sin(i / 20.0) * 8000);
        byte[] wav = Voice.Wave(samples, 22050);
        if (streamed)
        {
            BitConverter.GetBytes(0x7FFFF024).CopyTo(wav, 4);
            BitConverter.GetBytes(0x7FFFF000).CopyTo(wav, 40);
        }
        return wav;
    }

    private static string Script(string name, string body, byte[] wav)
    {
        string path = Path.Combine(folder, name);
        if (wav != null) File.WriteAllBytes(path + ".wav", wav);
        File.WriteAllText(path, "#!/bin/sh\n" + body.Replace("@WAV", "'" + path + ".wav'").Replace("@DIR", "'" + folder + "'").Replace("@ME", "'" + path + "'"));
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    private const string Espeak = "for a in \"$@\"; do printf '%s\\n' \"$a\" >> @ME.args; done\n"
        + "case \"$1\" in --voices=fr) echo 'Pty Language'; echo ' 5  fr-fr  --/M  French  roa/fr  (fr 5)'; exit 0;; --voices=*) echo 'Pty Language'; exit 0;; esac\n"
        + "cat > @ME.in\ncat @WAV\n";

    private const string Say = "for a in \"$@\"; do printf '%s\\n' \"$a\" >> @ME.args; done\n"
        + "if [ \"$1\" = \"-v\" ] && [ \"$2\" = \"?\" ]; then echo 'Alex                en_US    # Most people recognize me by my voice.'; echo 'Thomas              fr_FR    # Bonjour, je m'\\''appelle Thomas.'; exit 0; fi\n"
        + "out=''; while [ $# -gt 0 ]; do if [ \"$1\" = \"-o\" ]; then out=\"$2\"; fi; shift; done\n"
        + "cat > @ME.in\ncat @WAV > \"$out\"\n";

    private static string[] Lines(string path)
    {
        return File.Exists(path) ? File.ReadAllLines(path) : new string[0];
    }

    private static string Seen(string program) { return string.Join(" ", Lines(program + ".args")); }

    private static void Reset(string program)
    {
        foreach (string leftover in new[] { ".args", ".in" }) if (File.Exists(program + leftover)) File.Delete(program + leftover);
    }

    private static SystemSpeaker Speaker(string program, bool mac, string language)
    {
        SystemSpeaker speaker = new SystemSpeaker { Tool = program, OnMac = mac, Scratch = Path.Combine(folder, "scratch") };
        if (language != null) speaker.Language = delegate { return language; };
        return speaker;
    }

    private static int Alive(string pidFile)
    {
        for (int i = 0; i < 40; i++)
        {
            string[] lines = Lines(pidFile);
            if (lines.Length > 0) return int.Parse(lines[0].Trim());
            Thread.Sleep(50);
        }
        return -1;
    }

    private static bool Gone(int pid)
    {
        for (int i = 0; i < 60; i++)
        {
            if (!Directory.Exists("/proc/" + pid)) return true;
            string state = "";
            try { state = File.ReadAllText("/proc/" + pid + "/stat"); }
            catch (IOException) { return true; }
            if (state.Contains(") Z")) return true;
            Thread.Sleep(50);
        }
        return false;
    }

    private static bool Proper(byte[] wav, int rate)
    {
        int found;
        short[] samples = LocalSpeaker.Pcm16(wav, out found);
        return wav.Length > 44 && samples != null && found == rate && BitConverter.ToInt32(wav, 4) == wav.Length - 8 && BitConverter.ToInt32(wav, 40) == wav.Length - 44 && BitConverter.ToInt32(wav, 40) == samples.Length * 2;
    }

    internal static int Run()
    {
        folder = Path.Combine(Path.GetTempPath(), "capri-system-voice-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "scratch"));
        try
        {
            ProviderChecks();
            RunChecks();
            MacChecks();
            ListingChecks();
            RealChecks();
        }
        finally { Directory.Delete(folder, true); }
        return failures;
    }

    private static void ProviderChecks()
    {
        SystemSpeaker system = new SystemSpeaker { Tool = Path.Combine(folder, "nowhere"), OnMac = false };
        NamedSpeaker eleven = new NamedSpeaker("ElevenLabs"), none = new NamedSpeaker("none"), other = new NamedSpeaker("other");
        Check("a saved system provider stays itself", Speakers.Known(Speakers.SystemVoice) == "system" && Speakers.SystemVoice == "system", Speakers.Known(Speakers.SystemVoice));
        Check("an empty or unknown provider is still ElevenLabs, never the system voice", Speakers.Known(null) == Speakers.ElevenLabs && Speakers.Known("") == Speakers.ElevenLabs && Speakers.Known("System") == Speakers.ElevenLabs, Speakers.Known("System"));
        Check("the picker lists the system voice once, just before Off", Array.IndexOf(Speakers.Pickable, Speakers.SystemVoice) == Speakers.Pickable.Length - 2 && Speakers.Pickable[Speakers.Pickable.Length - 1] == Speakers.Off && Speakers.Pickable.Length == 7, string.Join(",", Speakers.Pickable));
        Check("the system voice resolves to its own speaker even when it isn't there, with no silent switch", Speakers.Pick(Speakers.SystemVoice, eleven, other, other, other, other, system, none) == system && !system.Ready, Speakers.Pick(Speakers.SystemVoice, eleven, other, other, other, other, system, none).Name);
        Check("every other saved provider still resolves as before", Speakers.Pick(Speakers.ElevenLabs, eleven, other, other, other, other, system, none) == eleven && Speakers.Pick(Speakers.Off, eleven, other, other, other, other, system, none) == none && Speakers.Pick("bogus", eleven, other, other, other, other, system, none) == eleven, "");
        Check("the menu and heading call it System voice", Speakers.PickName(Speakers.SystemVoice, "Local server", "Retained local voice") == "System voice" && Speakers.ShortName(Speakers.SystemVoice, "Local server", "Retained local voice") == "System voice", Speakers.PickName(Speakers.SystemVoice, "Local server", "Retained local voice"));
        Check("the menu can carry what the voice still needs", Speakers.PickName(Speakers.SystemVoice, "Local server", "Retained local voice", "System voice (needs the espeak-ng package)") == "System voice (needs the espeak-ng package)", "");
        Check("her cues are dropped for the system voice", !Speakers.FishCues(Speakers.SystemVoice) && Speakers.Words(Speakers.SystemVoice, "Hey choom.", "[laughing] Hey choom.") == "Hey choom." && Voice.Spoken("[laughing] Hey choom.", false) == "Hey choom.", Speakers.Words(Speakers.SystemVoice, "Hey choom.", "[laughing] Hey choom."));
        Check("without espeak-ng on Linux the menu says it needs the espeak-ng package", system.Label == "System voice (needs the espeak-ng package)" && SystemSpeaker.Missing(false).Contains("espeak-ng package"), system.Label);
        SystemSpeaker mac = new SystemSpeaker { Tool = Path.Combine(folder, "nowhere"), OnMac = true };
        Check("without say on a Mac the menu says so in plain words", !mac.Ready && mac.Label.StartsWith("System voice (") && SystemSpeaker.Missing(true).Contains("say"), mac.Label);
        string espeak = Script("present", "exit 0\n", null);
        Check("it is ready only when its program is really there", Speaker(espeak, false, null).Ready && Speaker(espeak, false, null).Label == "System voice" && !Speaker(Path.Combine(folder, "absent"), false, null).Ready && Speaker(espeak, false, null).Name == "System voice", Speaker(espeak, false, null).Label);
    }

    private static void RunChecks()
    {
        string program = Script("espeak-ng", Espeak, Tone(2, true));
        SystemSpeaker speaker = Speaker(program, false, "en");
        byte[] wav = speaker.Speak("Hello there, choom.");
        Check("a streamed WAV with placeholder lengths comes back as a proper one", Proper(wav, 22050) && Voice.Seconds(wav) > 1.9 && Voice.Seconds(wav) < 2.1, Voice.Seconds(wav).ToString("0.00") + " s");
        Check("her playback reads what it returned", Voice.Samples(wav, out int rate).Length == 44100 && rate == 22050, rate.ToString());
        Check("the program is run with an argument list that holds no text, and English adds no voice", Seen(program) == "--stdout" && File.ReadAllText(program + ".in") == Voice.Sayable("Hello there, choom."), Seen(program));
        string[] hostile = { "-rf --help", "--version", "-v nope", "$(touch HIT)", "`touch HIT`", "'; touch HIT; '", "\"quoted\" | piped > out", "line one\nline two", "-" };
        bool every = true;
        string last = "";
        foreach (string text in hostile)
        {
            Reset(program);
            byte[] said = speaker.Speak(text);
            last = Seen(program) + " | " + File.ReadAllText(program + ".in");
            every &= Proper(said, 22050) && Seen(program) == "--stdout" && File.ReadAllText(program + ".in") == Voice.Sayable(text);
        }
        Check("a line that starts with a dash, quotes or shell characters only ever reaches standard input", every, last);
        Check("no shell ran anything she said", !File.Exists(Path.Combine(Environment.CurrentDirectory, "HIT")) && !File.Exists(Path.Combine(folder, "HIT")), "");
        Reset(program);
        string empty = Problem(() => speaker.Speak("   "));
        string nothing = Problem(() => speaker.Speak(""));
        string nulled = Problem(() => speaker.Speak(null));
        Check("an empty line is refused in plain words before any program runs", empty != null && nothing != null && nulled != null && !File.Exists(program + ".args"), empty);
        Check("it needs no scratch file for Linux", Directory.GetFileSystemEntries(Path.Combine(folder, "scratch")).Length == 0, "");

        SystemSpeaker missing = Speaker(Path.Combine(folder, "absent"), false, "en");
        string absent = Problem(() => missing.Speak("Hi."));
        Check("a missing program is a plain message that names the package", !missing.Ready && absent != null && absent.Contains("espeak-ng"), absent);

        string failing = Script("failing", "echo boom >&2\ncat > /dev/null\nexit 3\n", null);
        string failed = Problem(() => Speaker(failing, false, "en").Speak("Hi."));
        Check("a nonzero exit is a plain message without its raw output", failed != null && failed.Contains("stopped") && failed.Contains("3") && !failed.Contains("boom"), failed);

        string silent = Script("silent", "cat > /dev/null\nexit 0\n", null);
        string quiet = Problem(() => Speaker(silent, false, "en").Speak("Hi."));
        Check("a program that makes no sound is a plain message", quiet != null && quiet.Contains("no sound"), quiet);

        string noise = Script("noise", "cat > /dev/null\necho 'this is not a wav file at all, just words'\n", null);
        string notWav = Problem(() => Speaker(noise, false, "en").Speak("Hi."));
        Check("output that isn't a WAV is a plain message", notWav != null && notWav.Contains("can't read"), notWav);

        string flood = Script("flood", "cat > /dev/null\nhead -c 5000000 /dev/zero\n", null);
        SystemSpeaker big = Speaker(flood, false, "en");
        big.Biggest = 100000;
        Stopwatch floodClock = Stopwatch.StartNew();
        string floodMessage = Problem(() => big.Speak("Hi."));
        Check("oversized output is stopped and refused", floodMessage != null && floodMessage.Contains("more sound") && floodClock.Elapsed.TotalSeconds < 10, floodMessage);

        string hung = Script("hung", "echo $$ > @ME.pid\nsleep 30 &\necho $! > @ME.child\nwait\n", null);
        SystemSpeaker slow = Speaker(hung, false, "en");
        slow.Patience = 1000;
        Stopwatch clock = Stopwatch.StartNew();
        string slowMessage = Problem(() => slow.Speak("Hi."));
        int parent = Alive(hung + ".pid"), child = Alive(hung + ".child");
        Check("a program that hangs is stopped within its time limit", slowMessage != null && slowMessage.Contains("took over") && clock.Elapsed.TotalSeconds < 10, slowMessage + " " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s");
        Check("the hung program and what it started are killed", parent > 0 && child > 0 && Gone(parent) && Gone(child), parent + " " + child);

        SystemSpeaker french = Speaker(program, false, "fr");
        Reset(program);
        french.Speak("Bonjour.");
        Check("her language is spoken when the system has a voice for it", Seen(program) == "--voices=fr --stdout -v fr", Seen(program));
        SystemSpeaker unknown = Speaker(program, false, "xx");
        Reset(program);
        unknown.Speak("Hi.");
        Check("a language with no voice uses the system's default voice", Seen(program) == "--voices=xx --stdout", Seen(program));
        SystemSpeaker unset = Speaker(program, false, null);
        Reset(program);
        unset.Speak("Hi.");
        Check("no language set uses the default voice with no lookup", Seen(program) == "--stdout", Seen(program));
        Check("no scratch file is left on any Linux path", Directory.GetFileSystemEntries(Path.Combine(folder, "scratch")).Length == 0, "");
    }

    private static void MacChecks()
    {
        string scratch = Path.Combine(folder, "scratch");
        string program = Script("say", Say, Tone(2, false));
        SystemSpeaker speaker = Speaker(program, true, "en");
        byte[] wav = speaker.Speak("-rf --help $(touch HIT) \"hi\"");
        string[] args = Lines(program + ".args");
        Check("say writes a WAV file in 16-bit little-endian PCM, and its text goes in through standard input", args.Length == 5 && args[0] == "-o" && args[1].StartsWith(scratch + Path.DirectorySeparatorChar) && args[1].EndsWith(".wav") && args[2] == "--data-format=LEI16@22050" && args[3] == "-f" && args[4] == "-" && File.ReadAllText(program + ".in") == Voice.Sayable("-rf --help $(touch HIT) \"hi\""), string.Join(" ", args));
        Check("the file it wrote comes back as a proper WAV", Proper(wav, 22050) && Voice.Seconds(wav) > 1.9, Voice.Seconds(wav).ToString("0.00") + " s");
        Check("its scratch folder is gone after a good run", Directory.GetFileSystemEntries(scratch).Length == 0, string.Join(",", Directory.GetFileSystemEntries(scratch)));
        Reset(program);
        Speaker(program, true, "fr").Speak("Bonjour.");
        string seen = Seen(program);
        Check("her language picks the Mac's own voice for it by name", seen.StartsWith("-v ? -v Thomas -o ") && seen.EndsWith("--data-format=LEI16@22050 -f -"), seen);
        Reset(program);
        Speaker(program, true, "ja").Speak("Hi.");
        Check("a language the Mac has no voice for uses its default voice", !Seen(program).Contains("-v Thomas") && Seen(program).StartsWith("-v ? -o "), Seen(program));

        string failing = Script("say-failing", "out=''; while [ $# -gt 0 ]; do if [ \"$1\" = \"-o\" ]; then out=\"$2\"; fi; shift; done\necho partial > \"$out\"\ncat > /dev/null\nexit 2\n", null);
        string failed = Problem(() => Speaker(failing, true, "en").Speak("Hi."));
        Check("a failed say run is a plain message and leaves nothing behind", failed != null && failed.Contains("stopped") && Directory.GetFileSystemEntries(scratch).Length == 0, failed);

        string flood = Script("say-flood", "out=''; while [ $# -gt 0 ]; do if [ \"$1\" = \"-o\" ]; then out=\"$2\"; fi; shift; done\ncat > /dev/null\nhead -c 300000 /dev/zero > \"$out\"\n", null);
        SystemSpeaker big = Speaker(flood, true, "en");
        big.Biggest = 100000;
        string floodMessage = Problem(() => big.Speak("Hi."));
        Check("an oversized file is refused and removed", floodMessage != null && floodMessage.Contains("more sound") && Directory.GetFileSystemEntries(scratch).Length == 0, floodMessage);

        string nothing = Script("say-nothing", "cat > /dev/null\nexit 0\n", null);
        string noFile = Problem(() => Speaker(nothing, true, "en").Speak("Hi."));
        Check("say finishing without a file is a plain message", noFile != null && noFile.Contains("no sound") && Directory.GetFileSystemEntries(scratch).Length == 0, noFile);

        string hung = Script("say-hung", "out=''; while [ $# -gt 0 ]; do if [ \"$1\" = \"-o\" ]; then out=\"$2\"; fi; shift; done\necho partial > \"$out\"\necho $$ > @ME.pid\nsleep 30 &\nwait\n", null);
        SystemSpeaker slow = Speaker(hung, true, "en");
        slow.Patience = 1000;
        string slowMessage = Problem(() => slow.Speak("Hi."));
        int pid = Alive(hung + ".pid");
        Check("a hung say is killed and its scratch folder removed", slowMessage != null && slowMessage.Contains("took over") && pid > 0 && Gone(pid) && Directory.GetFileSystemEntries(scratch).Length == 0, slowMessage);
        string absent = Problem(() => Speaker(Path.Combine(folder, "absent"), true, "en").Speak("Hi."));
        Check("a missing say is a plain message and leaves nothing behind", absent != null && absent.Contains("say") && Directory.GetFileSystemEntries(scratch).Length == 0, absent);
    }

    private static void ListingChecks()
    {
        string listing = "Alex                en_US    # Most people recognize me by my voice.\n"
            + "Amélie              fr_CA    # Bonjour, je m'appelle Amélie.\n"
            + "Bad News            en_US    # The light you see at the end of the tunnel.\n"
            + "Eddy (Spanish (Spain)) es_ES    # ¡Hola! Me llamo Eddy.\n"
            + "Thomas              fr_FR    # Bonjour, je m'appelle Thomas.\n"
            + "Nora                nb_NO    # Hei, jeg heter Nora.\n"
            + "Kyoko               ja_JP    # こんにちは、私の名前はKyokoです。\n";
        Check("a Mac voice is found by the language's own code", SystemSpeaker.MacVoice(listing, "fr") == "Amélie" && SystemSpeaker.MacVoice(listing, "es") == "Eddy (Spanish (Spain))" && SystemSpeaker.MacVoice(listing, "ja") == "Kyoko", SystemSpeaker.MacVoice(listing, "fr"));
        Check("Norwegian finds the Mac's Bokmål voice", SystemSpeaker.MacVoice(listing, "no") == "Nora", SystemSpeaker.MacVoice(listing, "no"));
        Check("no voice for a language, or nothing listed, is no name", SystemSpeaker.MacVoice(listing, "de") == null && SystemSpeaker.MacVoice("", "fr") == null && SystemSpeaker.MacVoice(null, "fr") == null && SystemSpeaker.MacVoice(listing, "") == null, "");
        Check("a voice name is never read as an option", SystemSpeaker.SayArguments("-evil", "/tmp/a.wav")[1] == "-evil" && SystemSpeaker.SayArguments("-evil", "/tmp/a.wav")[0] == "-v", string.Join(" ", SystemSpeaker.SayArguments("-evil", "/tmp/a.wav")));
        string rows = "Pty Language       Age/Gender VoiceName          File                 Other Languages\n 5  fr-fr           --/M      French_(France)    roa/fr-fr            (fr 5)\n 5  cmn             --/M      Chinese            sit/cmn              (zh-cmn 5)(zh 5)\n 5  chr-US-Qaaa-x-west --/M   Cherokee           x/chr\n";
        Check("espeak-ng offers a voice only when a row is that language or its alias", SystemSpeaker.Offers(rows, "fr") && SystemSpeaker.Offers(rows, "zh") && SystemSpeaker.Offers(rows, "cmn") && !SystemSpeaker.Offers(rows, "ch") && !SystemSpeaker.Offers(rows, "de") && !SystemSpeaker.Offers("Pty Language Age/Gender\n", "fr") && !SystemSpeaker.Offers("", "fr") && !SystemSpeaker.Offers(null, "fr"), "");
    }

    private static void RealChecks()
    {
        SystemSpeaker real = new SystemSpeaker { OnMac = false, Scratch = Path.Combine(folder, "scratch") };
        if (!real.Ready) { Console.WriteLine("SKIP real espeak-ng synthesis [espeak-ng isn't installed here]"); return; }
        Stopwatch clock = Stopwatch.StartNew();
        byte[] wav = real.Speak("Hello there. This is her system voice speaking.");
        int rate;
        short[] samples = Voice.Samples(wav, out rate);
        int loud = 0;
        foreach (short sample in samples) loud = Math.Max(loud, Math.Abs((int)sample));
        double seconds = Voice.Seconds(wav);
        Check("the real espeak-ng speaks a sentence as a proper 16-bit mono WAV her playback accepts", Proper(wav, 22050) && seconds > 1.5 && seconds < 8 && loud > 1000 && wav[22] == 1 && wav[34] == 16, seconds.ToString("0.00") + " s, " + rate + " Hz, peak " + loud + ", " + clock.ElapsedMilliseconds + " ms");
        byte[] dashed = real.Speak("-rf --help --version");
        Check("the real espeak-ng speaks a line that starts with a dash instead of reading it as options", Proper(dashed, 22050) && Voice.Seconds(dashed) > 0.5, Voice.Seconds(dashed).ToString("0.00") + " s");
        real.Language = delegate { return "fr"; };
        byte[] bonjour = real.Speak("Bonjour, ceci est sa voix du système.");
        Check("the real espeak-ng speaks her language when it has a voice for it", Proper(bonjour, 22050) && Voice.Seconds(bonjour) > 1, Voice.Seconds(bonjour).ToString("0.00") + " s");
        real.Language = delegate { return "xx"; };
        byte[] fallback = real.Speak("Hello there.");
        Check("the real espeak-ng uses its default voice for a language it has none for", Proper(fallback, 22050) && Voice.Seconds(fallback) > 0.3, Voice.Seconds(fallback).ToString("0.00") + " s");
        Check("the real run left no scratch file", Directory.GetFileSystemEntries(Path.Combine(folder, "scratch")).Length == 0, "");
    }
}
