// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: runs GillaUiShotsTest in Play mode (offline, muted) and quits. It saves what the in-game screens
// draw (computer tabs, What's New pages, GillaCAM, other boards) to <project>/TestRecordings/UI_screens.
// Batch: Unity.exe -batchmode -projectPath P -executeMethod GillaUiShots.Run -logFile L   (no -quit, no -nographics)
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class GillaUiShots
{
    static GillaUiShots()
    {
        EditorApplication.update += Watch;
    }

    [MenuItem("Gilla/Xmas/Save In-Game Screens (muted)")]
    public static void Menu() { Begin(false); }

    public static void Run() { Begin(true); }

    private static void Begin(bool quitAfter)
    {
        EditorUtility.audioMasterMute = true;
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
        string dir = Path.GetFullPath("TestRecordings/UI_screens");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        SessionState.SetString(GillaUiShotsTest.OutKey, dir);
        SessionState.SetBool(GillaUiShotsTest.RunKey, true);
        SessionState.SetBool(GillaUiShotsTest.DoneKey, false);
        SessionState.SetBool("GillaUiShots.quit", quitAfter);
        SessionState.SetFloat("GillaUiShots.startedAt", (float)EditorApplication.timeSinceStartup);
        EditorApplication.EnterPlaymode();
    }

    private static void Watch()
    {
        bool running = SessionState.GetBool(GillaUiShotsTest.RunKey, false);
        if (running && EditorApplication.timeSinceStartup - SessionState.GetFloat("GillaUiShots.startedAt", 0f) > 300)
        {
            Debug.LogError("[UiShots] FAIL took too long: stopping");
            SessionState.SetBool(GillaUiShotsTest.RunKey, false);
            SessionState.SetBool(GillaUiShotsTest.DoneKey, true);
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            return;
        }
        if (SessionState.GetBool(GillaUiShotsTest.DoneKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            SessionState.SetBool(GillaUiShotsTest.DoneKey, false);
            if (SessionState.GetBool("GillaUiShots.quit", false))
            {
                SessionState.SetBool("GillaUiShots.quit", false);
                EditorApplication.Exit(0);
            }
        }
    }
}
