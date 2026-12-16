// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored from the shipped build's metadata (NetworkBootstrap's members; no method bodies survived).
// The mic in a room: the voice recorder owns it then, so your mouth (MicLevel) follows the recorder's
// loudness (VoiceToMic). The Quest's mic can stop delivering (after the system menu, or by itself):
// WatchMic notices it standing still while recording and starts the recording over, waiting longer
// each time so it never loops; coming back to the app starts it over too (OnApplicationFocus).
using UnityEngine;

public partial class NetworkBootstrap
{
    private const float MicLookEvery = 0.5f;
    private const float MicFirstWait = 3f;
    private const float MicMostWait = 60f;

    private float micLookAt;
    private float micRestartAt = -1f;
    private int micLastPos = -1;
    private float micStuckFor;
    private float micWaitMost = MicFirstWait;

    // The recorder's loudness to your mouth while it has the mic.
    private void VoiceToMic()
    {
        if (voice == null) return;
        if (mic == null) return;
        if (!mic.externalOnly) return;
        float level;
        if (voice.LevelMeter == null)
        {
            level = 0f;
        }
        else
        {
            level = voice.LevelMeter.CurrentAvgAmp;
        }
        if (level <= 1e-07f) level = 1e-07f;
        float log = Mathf.Log10(level);
        float minDb = mic.minDb;
        float result = 0f;
        if (minDb != mic.maxDb)
        {
            float t = (log * 20f - minDb) / (mic.maxDb - minDb);
            if (t >= 0f)
            {
                result = 1f;
                if (t <= 1f) result = t;
            }
        }
        mic.ExternalLevel = result;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused || voice == null) return;
        if (runner != null && runner.IsRunning)
        {
            micRestartAt = Time.unscaledTime + 0.5f;
        }
    }

    private void WatchMic()
    {
        float now = Time.unscaledTime;
        if (voice == null || runner == null || !runner.IsRunning)
        {
            micLastPos = -1;
            micStuckFor = 0f;
            return;
        }
        if (micRestartAt > 0f && now >= micRestartAt)
        {
            micRestartAt = -1f;
            micStuckFor = 0f;
            if (voice.RecordingEnabled)
            {
                voice.RestartRecording();
            }
        }
        if (now < micLookAt) return;
        float dt = micLookAt > 0f ? now - micLookAt + MicLookEvery : MicLookEvery;
        micLookAt = now + MicLookEvery;
        bool recording = voice.RecordingEnabled && micAllowed;
        bool live = Microphone.devices.Length > 0 && Microphone.IsRecording(null);
        int pos = live ? Microphone.GetPosition(null) : -1;
        if (MicStalled(recording, live, pos, dt, micWaitMost, ref micLastPos, ref micStuckFor))
        {
            Debug.LogWarning(string.Format("[Network] the mic stood still for {0:0.0} s while recording: starting it over", micStuckFor));
            micStuckFor = 0f;
            micWaitMost = Mathf.Min(micWaitMost * 2f, MicMostWait);
            voice.RestartRecording();
        }
    }

    // Whether the mic's stuck: recording, Unity's mic live, but its position hasn't moved for most seconds.
    public static bool MicStalled(bool recording, bool live, int pos, float dt, float most, ref int last, ref float stuck)
    {
        if (!recording || !live || pos < 0)
        {
            last = pos;
            stuck = 0f;
            return false;
        }
        if (pos == last)
        {
            stuck += Mathf.Max(0f, dt);
        }
        else
        {
            stuck = 0f;
        }
        last = pos;
        return stuck >= most;
    }
}
