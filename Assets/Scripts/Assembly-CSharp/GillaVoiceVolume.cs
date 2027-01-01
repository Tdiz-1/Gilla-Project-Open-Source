// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of GillaVoiceVolume), not the original source.
// How loud the others' voices play, in percent (100 = as sent, 0..200), kept on the device
// ("Gilla.VoiceVolume"). Factor is a plain cached float so the audio thread may read it (VoiceBoost
// multiplies its gain by it); Ready() loads it (main thread only).
using UnityEngine;

public static class GillaVoiceVolume
{
    // RECOVERY: kept for project callers (not in build) — the build clamps to 0..200 inline.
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
            int p = Mathf.Clamp(value, 0, 200);
            percent = p;
            factor = p / 100f;
            PlayerPrefs.SetInt(Key, percent);
            PlayerPrefs.Save();
        }
    }

    // Safe on any thread: 1 till Ready() has run.
    public static float Factor { get { return factor; } }

    public static void Ready()
    {
        if (loaded) return;
        loaded = true;
        percent = Mathf.Clamp(PlayerPrefs.GetInt(Key, 100), 0, 200);
        factor = percent / 100f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        loaded = false;
        factor = 1f;
    }
}
