// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Moves the lobby's AirFX (the steam, vines and mist: particle systems and their sounds, nothing lightmapped or baked)
// out of Main.unity into its own prefab, Assets/Xmas/Prefabs/AirFX.prefab, placed back where it was. The scene keeps
// a prefab instance of it, so nothing changes in play: only the scene file gets smaller (GitHub takes no file over
// 100 MB, and the Christmas update took Main.unity just past that). Batch:
// Unity.exe -batchmode -projectPath P -executeMethod GillaSceneSplit.Run -logFile L   (it quits by itself)
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class GillaSceneSplit
{
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string PrefabPath = "Assets/Xmas/Prefabs/AirFX.prefab";
    private const string RootName = "AirFX";

    private static void Log(string s) { Debug.Log("[SceneSplit] " + s); }

    public static void Run()
    {
        int code = 1;
        try
        {
            code = Split() ? 0 : 1;
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
        }
        EditorApplication.Exit(code);
    }

    private static bool Split()
    {
        long before = new FileInfo(ScenePath).Length;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject[] found = scene.GetRootGameObjects().Where(g => g.name == RootName).ToArray();
        if (found.Length != 1)
        {
            Log("FAIL: " + found.Length + " root objects named " + RootName);
            return false;
        }
        GameObject root = found[0];
        if (PrefabUtility.IsPartOfPrefabInstance(root))
        {
            Log("already a prefab instance: nothing to do");
            return true;
        }
        if (File.Exists(PrefabPath))
        {
            Log("FAIL: " + PrefabPath + " is there already");
            return false;
        }
        int systems = root.GetComponentsInChildren<ParticleSystem>(true).Length;
        int sounds = root.GetComponentsInChildren<AudioSource>(true).Length;
        int lit = root.GetComponentsInChildren<Renderer>(true).Count(r => r.lightmapIndex >= 0 && r.lightmapIndex < 65534);
        if (lit > 0)
        {
            Log("FAIL: " + lit + " of its renderers are lightmapped: left alone");
            return false;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        GameObject saved = PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction, out bool ok);
        if (!ok || saved == null)
        {
            Log("FAIL: the prefab wasn't saved");
            return false;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            Log("FAIL: the scene wasn't saved");
            return false;
        }
        AssetDatabase.SaveAssets();

        // read it back: the same effects, from the prefab
        scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject again = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
        int systems2 = again != null ? again.GetComponentsInChildren<ParticleSystem>(true).Length : -1;
        int sounds2 = again != null ? again.GetComponentsInChildren<AudioSource>(true).Length : -1;
        bool linked = again != null && PrefabUtility.IsPartOfPrefabInstance(again);
        long after = new FileInfo(ScenePath).Length;
        Log("particle systems " + systems + " -> " + systems2 + ", sounds " + sounds + " -> " + sounds2 + ", prefab instance " + linked);
        Log("Main.unity " + before + " -> " + after + " bytes (GitHub's limit is 104857600)");
        bool good = linked && systems2 == systems && sounds2 == sounds && after < 104857600L;
        Log(good ? "DONE" : "FAIL: check the lines above");
        return good;
    }
}
