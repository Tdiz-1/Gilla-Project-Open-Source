// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Runs GillaWoundLookTest (a dummy given punch, stab, torn and sawn wounds, photographed to TestRecordings/WOUND_stills)
// in Play mode, then quits. Batch: Unity.exe -batchmode -projectPath P -executeMethod GillaWoundLook.Run -logFile L
// (no -quit: it quits by itself). Audio muted; the editor stays offline.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class GillaWoundLook
{
    private const string Started = "GillaWoundLook.startedAt";
    private const string QuitKey = "GillaWoundLook.quit";
    private const double MostSeconds = 420;

    static GillaWoundLook()
    {
        EditorApplication.update += Watch;
    }

    [MenuItem("Gilla/Xmas/Wound Look Stills (muted)")]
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
        SessionState.SetBool(GillaWoundLookTest.RunKey, true);
        SessionState.SetBool(GillaWoundLookTest.DoneKey, false);
        SessionState.SetBool(QuitKey, quitAfter);
        SessionState.SetFloat(Started, (float)EditorApplication.timeSinceStartup);
        Debug.Log("[WoundLook] entering Play mode (muted, offline)");
        EditorApplication.EnterPlaymode();
    }

    private static void Watch()
    {
        bool running = SessionState.GetBool(GillaWoundLookTest.RunKey, false);
        bool done = SessionState.GetBool(GillaWoundLookTest.DoneKey, false);
        bool quit = SessionState.GetBool(QuitKey, false);
        if (running && EditorApplication.timeSinceStartup - SessionState.GetFloat(Started, 0f) > MostSeconds)
        {
            Debug.LogError("[WoundLook] FAIL took too long: stopping");
            SessionState.SetBool(GillaWoundLookTest.RunKey, false);
            SessionState.SetBool(GillaWoundLookTest.DoneKey, true);
            done = true;
        }
        if (!done) return;
        if (EditorApplication.isPlaying)
        {
            EditorApplication.ExitPlaymode();
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        SessionState.SetBool(GillaWoundLookTest.DoneKey, false);
        if (quit)
        {
            SessionState.SetBool(QuitKey, false);
            EditorApplication.Exit(0);
        }
    }
}
