// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update, batch only: opens Main, runs GillaBackroomsLighting's two scene jobs (1. Backrooms: Point Lights,
// 2. Light Probes: Fixes) and saves Main. Nothing is baked: the new Backrooms lights and the probe fixes show up
// after your next Bakery bake (then run Gilla > Xmas > Lighting > 3. Light Probes: Clamp L1).
// Batch: Unity.exe -batchmode -nographics -quit -projectPath P -executeMethod GillaXmasLightingRun.Run -logFile L
// The tool's change logs (Temp/GillaBridge/xmas_*.txt) are copied to Logs/GillaXmas, since Unity empties Temp on quit.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class GillaXmasLightingRun
{
    public static void Run()
    {
        EditorUtility.audioMasterMute = true;
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
        GillaBackroomsLighting.ApplyBackroomsLights();
        GillaBackroomsLighting.ApplyProbeFixes();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        long bytes = new FileInfo(scene.path).Length;
        Debug.Log("[XmasLighting] Main saved " + saved + ", " + bytes + " bytes (" + (bytes / 1048576.0).ToString("0.00") + " MiB)");
        string from = Path.GetFullPath("Temp/GillaBridge");
        string to = Path.GetFullPath("Logs/GillaXmas");
        if (Directory.Exists(from))
        {
            Directory.CreateDirectory(to);
            foreach (string f in Directory.GetFiles(from, "xmas_*.txt"))
            {
                File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            }
            Debug.Log("[XmasLighting] logs copied to " + to);
        }
    }
}
