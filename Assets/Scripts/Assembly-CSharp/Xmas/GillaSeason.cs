// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL), not the original source.
// Christmas update: which season the map is dressed for. The Christmas scenes are "Christmas" and its
// loading scene "LoadingChristmas". In play the answer is kept per active scene; in the editor it's asked each time.
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GillaSeason
{
    private static Scene seen;
    private static bool christmas;

    public static bool Christmas
    {
        get
        {
            Scene s = SceneManager.GetActiveScene();
            if (!Application.isPlaying || s != seen)
            {
                christmas = IsChristmas(s.name);
                if (Application.isPlaying) seen = s;
            }
            return christmas;
        }
    }

    public static bool IsChristmas(string sceneName)
    {
        // RECOVERY: the build has separate "Main" and "Christmas" scenes; this project has only Main, and it
        // carries the build's Christmas dressing, so Main counts as Christmas too (not in the build).
        return sceneName == "Christmas" || sceneName == "LoadingChristmas" || sceneName == "Main";
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        seen = default(Scene);
        christmas = false;
    }
}
