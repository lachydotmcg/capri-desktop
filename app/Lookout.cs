using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace CapriDesktop
{
    internal sealed class Lookout
    {
        internal const string Lost = LookoutShared.Lost;
        private readonly LookoutShared shared = new LookoutShared
        {
            Frame = Decode,
            Trace = LogTrace,
            ThreadName = "Lookout"
        };

        internal Func<byte[]> Shot { get { return shared.Shot; } set { shared.Shot = value; } }
        internal Func<string, string, byte[], string> See { get { return shared.See; } set { shared.See = value; } }
        internal Action<string> Speak { get { return shared.Speak; } set { shared.Speak = value; } }
        internal Func<string> Unseeing { get { return shared.Unseeing; } set { shared.Unseeing = value; } }
        internal Func<bool> Free { get { return shared.Free; } set { shared.Free = value; } }
        internal Func<bool> Done { get { return shared.Done; } set { shared.Done = value; } }
        internal Func<long> Clock { get { return shared.Clock; } set { shared.Clock = value; } }
        internal Action<string> Failed { get { return shared.Failed; } set { shared.Failed = value; } }
        internal bool Automatic { get { return shared.Automatic; } set { shared.Automatic = value; } }
        internal int Count { get { return shared.Count; } }

        internal string Run(ToolArguments args) { return shared.Run(args); }
        internal bool Tick() { return shared.Tick(); }
        internal void Deliver() { shared.Deliver(); }

        private static void LogTrace(string line)
        {
            Action<string> trace = Job.Trace;
            if (trace != null) trace(line);
        }

        private static LookoutFrame Decode(byte[] jpeg)
        {
            if (jpeg == null || jpeg.Length == 0) throw new InvalidOperationException("No screen picture.");
            byte[] pixels;
            using (MemoryStream stream = new MemoryStream(jpeg))
            using (Bitmap frame = new Bitmap(stream)) pixels = GameSense.Bgra(frame, 480, 270);
            if (pixels == null) throw new InvalidOperationException("No screen pixels.");
            return new LookoutFrame { Pixels = pixels, Jpeg = jpeg };
        }

        internal static bool Changed(byte[] before, byte[] after) { return LookoutShared.Changed(before, after); }
        internal static string Read(string reply, int[] numbers, out int hit) { return LookoutShared.Read(reply, numbers, out hit); }
        internal static string Read(string reply, int[] numbers, out int hit, out List<int> happening) { return LookoutShared.Read(reply, numbers, out hit, out happening); }
    }

    internal sealed partial class Companion
    {
        private readonly Lookout lookout = new Lookout();
        private Func<string, string, byte[], string> lookoutTest;

        private string AskLookout(string system, string instruction, int limit, byte[] jpeg)
        {
            Func<string, string, byte[], string> test = lookoutTest;
            return test != null ? test(system, instruction, jpeg) : brain.Quick(system, instruction, limit, jpeg);
        }

        private void WireLookout()
        {
            lookout.Automatic = !testing;
            lookout.Unseeing = Unseeing;
            lookout.Done = delegate { return quitting; };
            lookout.Shot = CommentShot;
            lookout.See = delegate(string system, string instruction, byte[] jpeg) { return AskLookout(system, instruction, 120, jpeg); };
            lookout.Free = LookoutFree;
            lookout.Speak = LookoutSay;
            Hands.WatchFor = lookout.Run;
        }

        private bool LookoutFree()
        {
            double now = clock.Elapsed.TotalSeconds;
            if (Asleep || napAsked || napping || ownNap) return false;
            if (quitting || dragging || pressed || typer.Visible || menu.Visible || outro != null || pushing || transcribing) return false;
            if (speaker.Busy || now < voiceUntil || (speech != null && working == null) || unchecked(Environment.TickCount - micTalked) < 1500) return false;
            return working != null || (talkState != TalkState.Thinking && talkState != TalkState.Talking);
        }

        private void LookoutSay(string line)
        {
            if (Asleep || napAsked || napping || ownNap) return;
            reminderUp = true;
            bool bubbleOnly = InChat || Hushed || preferences.Quiet;
            if (docked) Commentary.Stage.Say(line);
            if (working != null)
            {
                asideShown = line;
                asideUntil = clock.Elapsed.TotalSeconds + BubbleHold(line.Length);
                UpdateTalk(clock.Elapsed.TotalSeconds);
                if (!bubbleOnly && job != null) SayAside(line, job);
            }
            else Remark("lookout", line, bubbleOnly);
            if (IsHandleCreated) Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }
    }
}
