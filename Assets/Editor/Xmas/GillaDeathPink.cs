// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Runs GillaDeathPinkTest (you die six ways; anything that would draw pink is logged "[DeathPink] ...") in Play
// mode, then quits. Batch: Unity.exe -batchmode -projectPath P -executeMethod GillaDeathPink.Run -logFile L
// (no -quit: it quits by itself). Audio muted; the editor stays offline.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class GillaDeathPink
{
    private const string Started = "GillaDeathPink.startedAt";
    private const string QuitKey = "GillaDeathPink.quit";
    private const double MostSeconds = 420;

    static GillaDeathPink()
    {
        EditorApplication.update += Watch;
    }

    [MenuItem("Gilla/Xmas/Check Dying For Pink (muted)")]
    public static void Menu()
    {
        Begin(false);
    }

    public static void Run()
    {
        Begin(true);
    }

    private static void Begin(bool quitAfter)
    {
        EditorUtility.audioMasterMute = true;
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
        SessionState.SetBool(GillaDeathPinkTest.RunKey, true);
        SessionState.SetBool(GillaDeathPinkTest.DoneKey, false);
        SessionState.SetBool(QuitKey, quitAfter);
        SessionState.SetFloat(Started, (float)EditorApplication.timeSinceStartup);
        Debug.Log("[DeathPink] entering Play mode (muted, offline)");
        EditorApplication.EnterPlaymode();
    }

    private static void Watch()
    {
        bool running = SessionState.GetBool(GillaDeathPinkTest.RunKey, false);
        bool done = SessionState.GetBool(GillaDeathPinkTest.DoneKey, false);
        bool quit = SessionState.GetBool(QuitKey, false);
        if (running && EditorApplication.timeSinceStartup - SessionState.GetFloat(Started, 0f) > MostSeconds)
        {
            Debug.LogError("[DeathPink] FAIL took too long: stopping");
            SessionState.SetBool(GillaDeathPinkTest.RunKey, false);
            SessionState.SetBool(GillaDeathPinkTest.DoneKey, true);
            done = true;
        }
        if (!done) return;
        if (EditorApplication.isPlaying)
        {
            EditorApplication.ExitPlaymode();
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        SessionState.SetBool(GillaDeathPinkTest.DoneKey, false);
        if (quit)
        {
            SessionState.SetBool(QuitKey, false);
            EditorApplication.Exit(0);
        }
    }
}
