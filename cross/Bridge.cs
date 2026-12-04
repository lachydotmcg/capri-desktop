using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    internal static class Bridge
    {
        internal static Func<ProcessStartInfo, Process> Launch = Process.Start;
        private const int ErrorLineLimit = 12;
        private const int ErrorCharLimit = 240;
        private static readonly Regex QuerySecret = new Regex(@"(https?://[^\s?#]+)\?[^\s#]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        private static readonly ConditionalWeakTable<Process, Queue<string>> Errors = new ConditionalWeakTable<Process, Queue<string>>();

        internal static Process Start(string python, string worker, string kind, string resource, string cache = null)
        {
            Process process = Launch(Command(python, worker, kind, resource, cache));
            WatchStderr(process);
            return process;
        }

        internal static void WatchStderr(Process process)
        {
            if (process == null) return;
            Queue<string> lines = Errors.GetOrCreateValue(process);
            process.ErrorDataReceived += (sender, args) =>
            {
                if (string.IsNullOrWhiteSpace(args.Data)) return;
                string line = Redact(args.Data.Trim());
                if (line.Length > ErrorCharLimit) line = line.Substring(0, ErrorCharLimit);
                lock (lines)
                {
                    if (lines.Count >= ErrorLineLimit) lines.Dequeue();
                    lines.Enqueue(line);
                }
            };
            process.BeginErrorReadLine();
        }

        internal static string ErrorTail(Process process)
        {
            if (process == null || !Errors.TryGetValue(process, out Queue<string> lines)) return null;
            lock (lines) return lines.Count == 0 ? null : string.Join(" | ", lines);
        }

        internal static void LogError(string kind, Process process)
        {
            string tail = ErrorTail(process);
            if (!string.IsNullOrEmpty(tail)) Brain.Log("bridge", -1, kind + ": " + tail);
        }

        private static string Redact(string text)
        {
            try { return QuerySecret.Replace(text, "$1?[redacted]"); }
            catch (RegexMatchTimeoutException) { return text; }
        }

        internal static ProcessStartInfo Command(string python, string worker, string kind, string resource, string cache = null)
        {
            if (!Path.IsPathFullyQualified(python) || !File.Exists(python)) throw new InvalidOperationException("Configure the retained local Python runtime first.");
            string script = Path.Combine(AppContext.BaseDirectory, "bridge", worker);
            if (!File.Exists(script)) throw new InvalidOperationException("The packaged native bridge is missing.");
            ProcessStartInfo start = new ProcessStartInfo(OperatingSystem.IsMacOS() ? python : "/usr/bin/python3") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            if (OperatingSystem.IsMacOS()) { start.ArgumentList.Add("-B"); start.ArgumentList.Add("-E"); start.ArgumentList.Add("-S"); }
            start.ArgumentList.Add("-u"); start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "bridge", "sandbox.py"));
            foreach (string value in new[] { "--kind", kind, "--python", python, "--worker", script, "--resource", resource }) start.ArgumentList.Add(value);
            if (cache != null) { start.ArgumentList.Add("--cache"); start.ArgumentList.Add(cache); }
            foreach (string name in new[] { "DISPLAY", "WAYLAND_DISPLAY", "HYPRLAND_INSTANCE_SIGNATURE", "DBUS_SESSION_BUS_ADDRESS", "PYTHONPATH", "PYTHONHOME", "OPENAI_API_KEY", "ANTHROPIC_API_KEY" }) start.Environment.Remove(name);
            return start;
        }

        internal static string ReadLine(StreamReader reader, int limit)
        {
            System.Text.StringBuilder line = new System.Text.StringBuilder();
            while (true)
            {
                int value = reader.Read();
                if (value < 0) return line.Length == 0 ? null : throw new IOException("The bridge ended within a message.");
                if (value == '\n') return line.ToString().TrimEnd('\r');
                if (line.Length >= limit) throw new IOException("The bridge message exceeded its limit.");
                line.Append((char)value);
            }
        }

        internal static void Kill(Process process)
        {
            try { if (!process.HasExited) process.Kill(true); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
    }
}
