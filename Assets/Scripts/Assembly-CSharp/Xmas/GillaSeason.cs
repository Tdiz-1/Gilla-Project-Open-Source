// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: which season the map is dressed for.
// Rebuilt from the Christmas build's member list (GillaSeason: Christmas, IsChristmas, OurMapIsChristmas).
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GillaSeason
{
    // The base map (Main) carries the winter dressing; the loading screen asks before it loads.
    public const bool OurMapIsChristmas = true;

    private static Scene seen;
    private static bool christmas;

    public static bool Christmas
    {
        get
        {
            Scene s = SceneManager.GetActiveScene();
            if (s != seen)
            {
                seen = s;
                christmas = IsChristmas(s.name);
            }
            return christmas;
        }
    }

    public static bool IsChristmas(string sceneName)
    {
        if (!OurMapIsChristmas) return false;
        // The loading scene shows the season of the map it's about to open.
        return sceneName == "Main" || sceneName == "Loading" || string.IsNullOrEmpty(sceneName);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        seen = default;
        christmas = false;
    }
}
