// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (round 3). The mic in a room: the voice chat records only while
// it's on (GillaVoiceChat.On) and the microphone's allowed (VoiceToMic, FollowVoiceChat); your mouth (MicLevel)
// follows the recorder's loudness while the recorder has the mic. The Quest's mic can stop delivering (after
// the system menu, or by itself): WatchMic notices it standing still while recording and starts it afresh,
// waiting longer each time (3 s, doubling, at most 60 s) so it never loops; the headset giving the game its
// focus back starts it afresh too (OnApplicationFocus).
using UnityEngine;
using Photon.Voice.Unity;

public partial class NetworkBootstrap
{
    private const float MicFirstWait = 3f;
    private const float MicMostWait = 60f;

    private float micRestartAt = -1f;
    private int micLastPos = -1;
    private float micStuckFor;
    private float micWaitMost = MicFirstWait;
    private bool voiceChatWas;

    // The voice chat records while it's on and the microphone's allowed (once in a voice room).
    private void VoiceToMic()
    {
        if (voice == null)
        {
            micAllowed = true;
            return;
        }
        micAllowed = MicLevel.Allowed;
        bool on = GillaVoiceChat.On && micAllowed;
        voice.RecordWhenJoined = on;
        VoiceConnection connection = runner != null ? runner.GetComponent<VoiceConnection>() : null;
        if (connection != null && connection.ClientState == Photon.Realtime.ClientState.Joined)
        {
            voice.RecordingEnabled = on;
        }
    }

    // The voice chat turned on or off (GillaVoiceChat.On): the recorder follows; off, the mic goes back to
    // your mouth (MicLevel) alone.
    private void FollowVoiceChat()
    {
        bool on = GillaVoiceChat.On;
        if (on == voiceChatWas) return;
        voiceChatWas = on;
        VoiceToMic();
        if (voice == null || mic == null || runner == null || !runner.IsRunning) return;
        if (runner.GetComponent<VoiceConnection>() == null) return;
        if (on)
        {
            mic.externalOnly = true;
            return;
        }
        voice.RecordWhenJoined = false;
        voice.RecordingEnabled = false;
        GillaVoiceRecall.LetGo();
        if (voice != null && mic != null && mic.externalOnly)
        {
            mic.Restart();
        }
    }

    // The recorder's loudness to your mouth while it has the mic.
    // RECOVERY: kept for project callers (not in build as its own method: the build's Update does it).
    private void MouthFromVoice()
    {
        if (voice == null || mic == null || !mic.externalOnly) return;
        float level = voice.LevelMeter == null ? 0f : voice.LevelMeter.CurrentAvgAmp;
        if (level <= 1e-07f) level = 1e-07f;
        float db = Mathf.Log10(level) * 20f;
        float result = 0f;
        if (mic.minDb != mic.maxDb)
        {
            result = Mathf.Clamp01((db - mic.minDb) / (mic.maxDb - mic.minDb));
        }
        mic.ExternalLevel = result;
    }

    // The headset gave the game its focus back: the voice chat's mic starts afresh a moment later.
    private void OnApplicationFocus(bool focused)
    {
        if (focused)
        {
            micRestartAt = Time.unscaledTime + 1.5f;
        }
    }

    // Each frame: the voice chat's on/off, the focus restart, your mouth, and a mic that stopped delivering.
    private void WatchMic()
    {
        // RECOVERY: unsure — the build's Update calls these itself; here they ride along with WatchMic.
        FollowVoiceChat();
        float now = Time.unscaledTime;
        if (micRestartAt >= 0f && now >= micRestartAt)
        {
            micRestartAt = -1f;
            if (voice != null && voice.RecordingEnabled)
            {
                Debug.Log("[Network] the voice chat's mic started afresh: the headset gave the game its focus back");
                voice.RestartRecording();
            }
        }
        MouthFromVoice();

        VoiceConnection connection = runner != null ? runner.GetComponent<VoiceConnection>() : null;
        if (voice == null || !voice.RecordingEnabled || voice.MicrophoneType != Recorder.MicType.Unity
            || !micAllowed || !Application.isFocused || micRestartAt >= 0f
            || connection == null || connection.ClientState != Photon.Realtime.ClientState.Joined)
        {
            micLastPos = -1;
            micStuckFor = 0f;
            return;
        }
        string device = voice.MicrophoneDevice.IDString;
        bool live = Microphone.IsRecording(device);
        int pos = live ? Microphone.GetPosition(device) : -1;
        if (live && pos != micLastPos && micLastPos >= 0)
        {
            micWaitMost = MicFirstWait;   // it delivered: the next stall gets the first wait again
        }
        if (MicStalled(true, live, pos, Time.unscaledDeltaTime, micWaitMost, ref micLastPos, ref micStuckFor))
        {
            Debug.LogWarning(string.Format("[Network] the voice chat's mic hasn't delivered for {0:0} s: starting it afresh", micWaitMost));
            micWaitMost = Mathf.Min(micWaitMost + micWaitMost, MicMostWait);
            voice.RestartRecording();
        }
    }

    // Whether the mic's stuck: recording, Unity's mic live, and its position hasn't moved for most seconds
    // (then last and stuck start over).
    // RECOVERY: unsure — what last and stuck are left at when it isn't recording is read as -1 and 0.
    public static bool MicStalled(bool recording, bool live, int pos, float dt, float most, ref int last, ref float stuck)
    {
        if (!recording || !live)
        {
            last = -1;
            stuck = 0f;
            return false;
        }
        if (last != pos)
        {
            last = pos;
            stuck = 0f;
            return false;
        }
        stuck += dt;
        if (stuck - most < 0f) return false;
        last = -1;
        stuck = 0f;
        return true;
    }
}
