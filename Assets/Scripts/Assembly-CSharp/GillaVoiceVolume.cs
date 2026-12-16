// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// How loud the others' voices play, in percent (100 = as sent), kept on the device. Factor is a
// plain cached float so the audio thread may read it; Ready() loads it (main thread only).
// GillaVoiceClient applies it to every remote voice it links (the Speaker's AudioSource volume up to
// 100%, its VoiceBoost gain above), so nothing else should multiply by it too.
using UnityEngine;

public static class GillaVoiceVolume
{
    public const int Least = 0;
    public const int Most = 200;
    private const string Key = "Gilla.VoiceVolume";

    private static bool loaded;
    private static int percent = 100;
    private static float factor = 1f;

    public static int Percent
    {
        get
        {
            Ready();
            return percent;
        }
        set
        {
            Ready();
            int p = Mathf.Clamp(value, Least, Most);
            if (p == percent) return;
            percent = p;
            factor = p / 100f;
            PlayerPrefs.SetInt(Key, p);
            PlayerPrefs.Save();
        }
    }

    // Safe on any thread: 1 till Ready() has run.
    // 0 while VOICE CHAT is off (GillaVoiceChat).
    public static float Factor { get { return GillaVoiceChat.Heard ? factor : 0f; } }

    public static void Ready()
    {
        if (loaded) return;
        loaded = true;
        percent = Mathf.Clamp(PlayerPrefs.GetInt(Key, 100), Least, Most);
        factor = percent / 100f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        loaded = false;
        percent = 100;
        factor = 1f;
    }
}
