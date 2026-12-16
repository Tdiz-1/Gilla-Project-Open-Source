// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// VOICE CHAT on the computer's SETTINGS page, kept on the device. Off: you hear nobody's voice and nobody
// hears yours. GillaVoiceVolume.Factor is 0 while it's off (GillaVoiceClient keeps every remote voice at
// that), and GillaVoiceGate holds your frames back (the mic keeps running, as with push to talk, so your
// mouth and level meter still work). On (the default): as before.
using UnityEngine;

public static class GillaVoiceChat
{
    private const string Key = "Gilla.VoiceChat";
    private static bool loaded;
    private static volatile bool on = true;

    public static bool On
    {
        get
        {
            Ready();
            return on;
        }
        set
        {
            Ready();
            if (on == value) return;
            on = value;
            PlayerPrefs.SetInt(Key, value ? 1 : 0);
            PlayerPrefs.Save();
            Debug.Log("[GillaVoiceChat] voice chat " + (value ? "on" : "off"));
        }
    }

    // Safe on any thread (the audio thread reads it through GillaVoiceVolume.Factor): true till Ready() has run.
    public static bool Heard { get { return on; } }

    public static void Ready()
    {
        if (loaded) return;
        loaded = true;
        on = PlayerPrefs.GetInt(Key, 1) != 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        loaded = false;
        on = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AtStart()
    {
        Ready();
    }
}
