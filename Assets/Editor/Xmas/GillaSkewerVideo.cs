// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: runs GillaSkewerVideoTest (the SKEWER against a dummy, recorded to a silent MP4) in Play mode,
// then quits. Batch: Unity.exe -batchmode -projectPath P -executeMethod GillaSkewerVideo.Run -logFile L
// (no -quit and no -nographics: it renders and quits by itself). Audio muted throughout; the editor stays offline.
// The video goes to <project>/TestRecordings/SKEWER_vs_Dummy.mp4 (outside Assets: Unity doesn't import it).
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class GillaSkewerVideo
{
    private const string Started = "GillaSkewerVideo.startedAt";
    private const double MostSeconds = 600;

    static GillaSkewerVideo()
    {
        EditorApplication.update += Watch;
    }

    [MenuItem("Gilla/Xmas/Record SKEWER vs Dummy (muted)")]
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
        string path = Path.GetFullPath("TestRecordings/SKEWER_vs_Dummy.mp4");
        if (File.Exists(path)) File.Delete(path);
        SessionState.SetString(GillaSkewerVideoTest.OutKey, path);
        string stills = Path.GetFullPath("TestRecordings/SKEWER_stills");   // not Temp: Unity empties Temp when it quits
        if (Directory.Exists(stills)) Directory.Delete(stills, true);
        SessionState.SetString(GillaSkewerVideoTest.StillsKey, stills);
        SessionState.SetBool(GillaSkewerVideoTest.RunKey, true);
        SessionState.SetBool(GillaSkewerVideoTest.DoneKey, false);
        SessionState.SetBool("GillaSkewerVideo.quit", quitAfter);
        SessionState.SetFloat(Started, (float)EditorApplication.timeSinceStartup);
        Debug.Log("[SkewerTest] entering Play mode (muted, offline) -> " + path);
        EditorApplication.EnterPlaymode();
    }

    // Done (or stuck too long): out of Play mode, and quit if it was a batch run.
    private static void Watch()
    {
        bool quit = SessionState.GetBool("GillaSkewerVideo.quit", false);
        bool running = SessionState.GetBool(GillaSkewerVideoTest.RunKey, false);
        bool done = SessionState.GetBool(GillaSkewerVideoTest.DoneKey, false);
        if (running && EditorApplication.timeSinceStartup - SessionState.GetFloat(Started, 0f) > MostSeconds)
        {
            Debug.LogError("[SkewerTest] FAIL took too long: stopping");
            SessionState.SetBool(GillaSkewerVideoTest.RunKey, false);
            SessionState.SetBool(GillaSkewerVideoTest.DoneKey, true);
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            return;
        }
        if (done && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            SessionState.SetBool(GillaSkewerVideoTest.DoneKey, false);
            EditorUtility.audioMasterMute = true;
            if (quit)
            {
                SessionState.SetBool("GillaSkewerVideo.quit", false);
                EditorApplication.Exit(0);
            }
        }
    }
}
