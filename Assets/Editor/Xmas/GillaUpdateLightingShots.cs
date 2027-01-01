// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: runs GillaUpdateLightingShotsTest in Play mode (offline, muted): one picture per lit area, with the
// update's lighting (GillaUpdateLighting) or, for comparison, the scene's own. Pictures go to
// TestRecordings/UpdateLighting/<update|old>, or to the folder after -gillaShotsOut on the command line.
// Batch (no -quit, no -nographics): -executeMethod GillaUpdateLightingShots.RunUpdate (or .RunOld)
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class GillaUpdateLightingShots
{
    static GillaUpdateLightingShots()
    {
        EditorApplication.update += Watch;
    }

    [MenuItem("Gilla/Xmas/Lighting/Update Lightmaps: Pictures (muted)")]
    public static void Menu() { Begin(false, false); }

    public static void RunUpdate() { Begin(false, true); }

    public static void RunOld() { Begin(true, true); }

    private static void Begin(bool old, bool quitAfter)
    {
        EditorUtility.audioMasterMute = true;
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
        string root = "TestRecordings/UpdateLighting";
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-gillaShotsOut") root = args[i + 1];
        }
        string dir = Path.GetFullPath(Path.Combine(root, old ? "old" : "update"));
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        SessionState.SetString(GillaUpdateLightingShotsTest.OutKey, dir);
        SessionState.SetBool(GillaUpdateLightingShotsTest.OldKey, old);
        SessionState.SetBool(GillaUpdateLightingShotsTest.RunKey, true);
        SessionState.SetBool(GillaUpdateLightingShotsTest.DoneKey, false);
        SessionState.SetBool("GillaLightShots.quit", quitAfter);
        SessionState.SetFloat("GillaLightShots.startedAt", (float)EditorApplication.timeSinceStartup);
        EditorApplication.EnterPlaymode();
    }

    private static void Watch()
    {
        bool running = SessionState.GetBool(GillaUpdateLightingShotsTest.RunKey, false);
        if (running && EditorApplication.timeSinceStartup - SessionState.GetFloat("GillaLightShots.startedAt", 0f) > 600)
        {
            Debug.LogError("[LightShots] FAIL took too long: stopping");
            SessionState.SetBool(GillaUpdateLightingShotsTest.RunKey, false);
            SessionState.SetBool(GillaUpdateLightingShotsTest.DoneKey, true);
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            return;
        }
        if (SessionState.GetBool(GillaUpdateLightingShotsTest.DoneKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            SessionState.SetBool(GillaUpdateLightingShotsTest.DoneKey, false);
            if (SessionState.GetBool("GillaLightShots.quit", false))
            {
                SessionState.SetBool("GillaLightShots.quit", false);
                EditorApplication.Exit(0);
            }
        }
    }
}
