// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Runs GillaSlideTest (a VR-style run, then hands planted / lifted: does the ape slide like on ice? "[SlideTest] ...")
// in Play mode, then quits. Batch: Unity.exe -batchmode -projectPath P -executeMethod GillaSlide.Run -logFile L
// (no -quit: it quits by itself). Audio muted; the editor stays offline.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class GillaSlide
{
    private const string Started = "GillaSlide.startedAt";
    private const string QuitKey = "GillaSlide.quit";
    private const double MostSeconds = 420;

    static GillaSlide()
    {
        EditorApplication.update += Watch;
    }

    [MenuItem("Gilla/Xmas/Slide Test: Run Then Stop (muted)")]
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
        SessionState.SetBool(GillaSlideTest.RunKey, true);
        SessionState.SetBool(GillaSlideTest.DoneKey, false);
        SessionState.SetBool(QuitKey, quitAfter);
        SessionState.SetFloat(Started, (float)EditorApplication.timeSinceStartup);
        Debug.Log("[SlideTest] entering Play mode (muted, offline)");
        EditorApplication.EnterPlaymode();
    }

    private static void Watch()
    {
        bool running = SessionState.GetBool(GillaSlideTest.RunKey, false);
        bool done = SessionState.GetBool(GillaSlideTest.DoneKey, false);
        bool quit = SessionState.GetBool(QuitKey, false);
        if (running && EditorApplication.timeSinceStartup - SessionState.GetFloat(Started, 0f) > MostSeconds)
        {
            Debug.LogError("[SlideTest] FAIL took too long: stopping");
            SessionState.SetBool(GillaSlideTest.RunKey, false);
            SessionState.SetBool(GillaSlideTest.DoneKey, true);
            done = true;
        }
        if (!done) return;
        if (EditorApplication.isPlaying)
        {
            EditorApplication.ExitPlaymode();
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        SessionState.SetBool(GillaSlideTest.DoneKey, false);
        if (quit)
        {
            SessionState.SetBool(QuitKey, false);
            EditorApplication.Exit(0);
        }
    }
}
