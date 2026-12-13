using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Avalonia.Threading;

namespace CapriDesktop
{
    internal sealed partial class Settings
    {
        [DataMember] internal bool VoiceInMic, CallMode;
    }

    internal sealed partial class Pet
    {
        private HoloCallWindow holoCall, roomWindow;
        private RoomCamera roomCamera;
        private LoopbackCamera capriCamera;
        private GlassCapri cameraPortrait;
        private DispatcherTimer callLoop;
        private DateTime callSince;
        private double turnStarted = double.NegativeInfinity;
        private bool callPaused, wasListening;
        private string callNote;

        internal bool GlassCallMode { get { return Saved.CallMode; } }

        internal bool GlassVoiceInMic { get { return Saved.VoiceInMic && PulseMix.On; } }

        internal string GlassCallNote { get { return callNote; } }

        internal int GlassCallMask()
        {
            RemoteView remote = ReadRemote();
            return (holoCall != null && holoCall.Size == HoloCallSize.Compact ? 1 : 0) | (holoCall != null && holoCall.Size == HoloCallSize.Full ? 2 : 0)
                | (capriCamera != null && capriCamera.On ? 4 : 0) | (roomWindow != null ? 8 : 0) | (remote != null && remote.On && remote.Online.Count > 0 ? 16 : 0);
        }

        internal bool GlassOnHolocall { get { return holoCall != null; } }

        internal TimeSpan GlassCallElapsed { get { return holoCall == null ? TimeSpan.Zero : DateTime.UtcNow - callSince; } }

        internal string GlassCallStatus()
        {
            if (Listening) return "LISTENING";
            if (Talk.Thinks) return "THINKING";
            if (Talk.Aloud || SpeechAudio.Busy) return "SPEAKING";
            return callPaused ? "ON HOLD · TALK TO GO ON" : "ON CALL";
        }

        internal void GlassCallToggle(int mode)
        {
            if (quitting) return;
            callNote = null;
            switch (mode)
            {
                case 0: if (holoCall != null && holoCall.Size == HoloCallSize.Compact) EndHolocall(); else StartHolocall(HoloCallSize.Compact); break;
                case 1: if (holoCall != null && holoCall.Size == HoloCallSize.Full) EndHolocall(); else StartHolocall(HoloCallSize.Full); break;
                case 2: ToggleCapriCamera(); break;
                case 3: ToggleRoom(); break;
            }
        }

        private void StartHolocall(HoloCallSize size)
        {
            if (holoCall != null) { holoCall.Resize(size); return; }
            if (away) ComeBack();
            HoloCallWindow window = new HoloCallWindow(size, GlassCallView);
            window.Status = GlassCallStatus;
            window.Live = delegate { return true; };
            window.Clock = delegate { return (TimeSpan?)GlassCallElapsed; };
            window.EndPressed = EndHolocall;
            window.SizePressed = delegate { if (holoCall != null) holoCall.Resize(holoCall.Size == HoloCallSize.Full ? HoloCallSize.Compact : HoloCallSize.Full); };
            window.Closed += delegate { if (holoCall == window) { holoCall = null; StopCallLoop(); } };
            holoCall = window;
            callSince = DateTime.UtcNow;
            callPaused = false;
            if (Saved.CallMode) HearCall(true);
            window.Show();
            if (callLoop == null)
            {
                callLoop = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
                callLoop.Tick += delegate { Program.Guard(KeepCalling); };
            }
            callLoop.Start();
            if (!Listening) { turnStarted = Now; VoiceTurn(); }
        }

        private void KeepCalling()
        {
            if (holoCall == null && !voiceChat || quitting) { StopCallLoop(); return; }
            bool listening = Listening;
            if (wasListening && !listening && Now - turnStarted < 1500) callPaused = true;
            if (listening) callPaused = false;
            wasListening = listening;
            if (listening || callPaused || micMuted || Listen == null || away) return;
            if (Talk.Thinks || Talk.Aloud || SpeechAudio.MicrophoneHeld || Talk.Reply != null && !Talk.Done) return;
            turnStarted = Now;
            VoiceTurn();
        }

        private void StopCallLoop()
        {
            if (callLoop != null) callLoop.Stop();
            wasListening = false;
            HearCall(false);
        }

        internal void EndHolocall()
        {
            HoloCallWindow window = holoCall;
            holoCall = null;
            StopCallLoop();
            if (StopListening()) Talk.Dismiss();
            if (window != null) window.Close();
        }

        private void HearCall(bool on)
        {
            if (!on) { PulseMix.StopEars(); return; }
            string problem = PulseMix.StartEars();
            if (problem != null) { callNote = problem; Talk.Answer("(call mode)", problem); }
        }

        private void ToggleRoom()
        {
            if (roomWindow != null) { roomWindow.Close(); return; }
            RoomCamera camera = new RoomCamera();
            camera.Start();
            HoloCallWindow window = new HoloCallWindow(HoloCallSize.Room, GlassCallView);
            window.Status = delegate { return holoCall != null ? GlassCallStatus() : "IN YOUR ROOM"; };
            window.Live = delegate { return true; };
            window.Backdrop = delegate { return camera.Frame; };
            window.Note = delegate { return camera.Problem; };
            window.EndPressed = delegate { window.Close(); };
            window.Closed += delegate
            {
                camera.Dispose();
                if (roomWindow == window) { roomWindow = null; roomCamera = null; }
            };
            roomCamera = camera;
            roomWindow = window;
            window.Show();
        }

        private void ToggleCapriCamera()
        {
            if (capriCamera != null && capriCamera.On) { StopCapriCamera(); return; }
            if (cameraPortrait == null) cameraPortrait = new GlassCapri { Live = GlassCallView };
            LoopbackCamera camera = new LoopbackCamera(cameraPortrait);
            string problem = camera.Start();
            if (problem != null) { camera.Dispose(); callNote = problem; Talk.Answer("(capri camera)", problem); return; }
            capriCamera = camera;
        }

        private void StopCapriCamera()
        {
            LoopbackCamera camera = capriCamera;
            capriCamera = null;
            if (camera != null) camera.Dispose();
        }

        internal void GlassToggleCallMode()
        {
            Saved.CallMode = !Saved.CallMode;
            Save();
            if (holoCall != null) HearCall(Saved.CallMode);
        }

        internal void GlassToggleVoiceInMic()
        {
            if (Saved.VoiceInMic) { Saved.VoiceInMic = false; PulseMix.Stop(); Save(); return; }
            string problem = PulseMix.Start();
            if (problem != null) { callNote = problem; Talk.Answer("(voice in mic)", problem); return; }
            Saved.VoiceInMic = true;
            Save();
            Talk.Answer("(voice in mic)", "Pick Capri Mic as your mic in Discord or your call app, and they'll hear you and me together.");
        }

        private void SetUpCalls()
        {
            Ears.Device = delegate { return holoCall != null && Saved.CallMode ? PulseMix.EarsDevice : null; };
            if (Saved.VoiceInMic && Program.Smoke == null && PulseMix.Start() != null) Saved.VoiceInMic = false;
        }

        private void StopCalls()
        {
            HoloCallWindow call = holoCall, room = roomWindow;
            holoCall = roomWindow = null;
            if (callLoop != null) callLoop.Stop();
            if (call != null) call.Close();
            if (room != null) room.Close();
            if (roomCamera != null) roomCamera.Dispose();
            StopCapriCamera();
            PulseMix.StopEars();
            PulseMix.Stop();
        }

        internal void CallChecks(List<string> checks)
        {
            if (GlassCalls.Names.Length != 5 || GlassCalls.ButtonText(GlassCalls.Holocall, false) != "START HOLOCALL" || GlassCalls.ButtonText(GlassCalls.Room, true) != "END ROOM" || GlassCalls.ButtonText(GlassCalls.Camera, false) != "TURN ON CAPRI CAMERA")
                throw new Exception("Her Calls page lost a mode or its words.");
            if (GlassCallMask() != 0) throw new Exception("A call was live before any was started.");
            if (!RoomCamera.Arguments("/dev/video0").Contains("hflip,scale=640:360:force_original_aspect_ratio=increase,crop=640:360,fps=15") || !LoopbackCamera.Arguments("/dev/video9").Contains("v4l2") || LoopbackCamera.Arguments("/dev/video9")[^1] != "/dev/video9")
                throw new Exception("Her webcam room or Capri Camera asked ffmpeg for the wrong thing.");
            if (!LoopbackCamera.Setup.Contains("v4l2loopback")) throw new Exception("Capri Camera didn't say how to set it up.");
            checks.Add("PASS her Calls on Linux: five modes with their START and END words, nothing live at start, a mirrored webcam room and a v4l2loopback Capri Camera");
        }
    }
}
