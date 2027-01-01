// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Editor-only: keeps Main.unity under GitHub's 100 MB file limit by turning big top-level parts of the map into
// prefabs (Assets/ScenePrefabs/), the way AirFX was in V82. The scene keeps each part as a prefab instance, so
// the game is the same. Before and after, it records every renderer's lightmap, static flags, mesh and
// materials, and every object's component count, and logs anything that changed.
// Menu: Gilla > Repo > Split Main Scene Under 100 MB. Batch: -executeMethod GillaSceneSplitMaps.Batch
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GillaSceneSplitMaps
{
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string Folder = "Assets/ScenePrefabs";
    private const long Limit = 95L * 1024 * 1024; // some room under GitHub's 100 MB

    // First these (the ones asked for), then the extras only while the scene is still too big.
    private static readonly string[] First = { "ShopFit", "WinterMaps", "WinterFacility" };
    private static readonly string[] Extras = { "WinterCozy", "NewBaseDevices", "ModeBoardFit", "BoardFit", "ModeLabFit" };

    public static void Batch()
    {
        int code = 1;
        try { code = Run() ? 0 : 1; }
        catch (System.Exception e) { Debug.LogException(e); }
        EditorApplication.Exit(code);
    }

    [MenuItem("Gilla/Repo/Split Main Scene Under 100 MB")]
    private static void Menu() { Run(); }

    public static bool Run()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Directory.CreateDirectory(Folder);
        Debug.Log("[SceneSplit] Main.unity is " + Mb(new FileInfo(ScenePath).Length) + " before");
        Dictionary<string, string> before = Snapshot(scene);

        foreach (string name in First) Make(scene, name);
        Save(scene);
        foreach (string name in Extras)
        {
            if (new FileInfo(ScenePath).Length <= Limit) break;
            Make(scene, name);
            Save(scene);
        }

        // reopen from disk, so what's compared is what was saved
        scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Dictionary<string, string> after = Snapshot(scene);
        int changed = 0, gone = 0;
        StringBuilder sb = new StringBuilder();
        foreach (KeyValuePair<string, string> kv in before)
        {
            string now;
            if (!after.TryGetValue(kv.Key, out now)) { gone++; if (gone <= 20) sb.AppendLine("  GONE " + kv.Key); continue; }
            if (now != kv.Value) { changed++; if (changed <= 20) sb.AppendLine("  CHANGED " + kv.Key + "\n    was " + kv.Value + "\n    now " + now); }
        }
        long size = new FileInfo(ScenePath).Length;
        Debug.Log("[SceneSplit] compared " + before.Count + " objects: " + changed + " changed, " + gone + " gone, " + (after.Count - before.Count + gone) + " new\n" + sb);
        if (size > Limit) { Debug.LogError("[SceneSplit] STILL TOO BIG: Main.unity is " + Mb(size)); return false; }
        Debug.Log("[SceneSplit] DONE: Main.unity is " + Mb(size) + (changed + gone == 0 ? ", nothing changed in the scene" : ", CHECK THE CHANGES ABOVE"));
        return changed + gone == 0;
    }

    private static void Make(Scene scene, string name)
    {
        GameObject root = null;
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go.name != name) continue;
            if (root != null) { Debug.LogError("[SceneSplit] two roots named " + name + ": skipped"); return; }
            root = go;
        }
        if (root == null) { Debug.LogWarning("[SceneSplit] no root named " + name); return; }
        if (PrefabUtility.IsPartOfPrefabInstance(root) && PrefabUtility.IsOutermostPrefabInstanceRoot(root))
        {
            Debug.Log("[SceneSplit] " + name + " is a prefab already");
            return;
        }
        string path = Folder + "/Main_" + name + ".prefab";
        bool ok;
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, path, InteractionMode.AutomatedAction, out ok);
        Debug.Log("[SceneSplit] " + name + (ok ? " -> " + path + " (" + Mb(new FileInfo(path).Length) + ")" : ": FAILED to make a prefab"));
    }

    private static void Save(Scene scene)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[SceneSplit] saved: Main.unity is " + Mb(new FileInfo(ScenePath).Length));
    }

    // Every object by its path (and its index among same-named siblings): components, and for a renderer its
    // lightmap, mesh, materials and static flags.
    private static Dictionary<string, string> Snapshot(Scene scene)
    {
        Dictionary<string, string> all = new Dictionary<string, string>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string key = PathOf(t);
                while (all.ContainsKey(key)) key += "+";
                StringBuilder v = new StringBuilder();
                v.Append(t.gameObject.activeSelf ? "on" : "off").Append(" static=").Append((int)GameObjectUtility.GetStaticEditorFlags(t.gameObject));
                v.Append(" layer=").Append(t.gameObject.layer).Append(" pos=").Append(t.localPosition.ToString("F4")).Append(" comps=");
                foreach (Component c in t.GetComponents<Component>()) v.Append(c == null ? "MISSING" : c.GetType().Name).Append(',');
                Renderer r = t.GetComponent<Renderer>();
                if (r != null)
                {
                    v.Append(" lm=").Append(r.lightmapIndex).Append(' ').Append(r.lightmapScaleOffset.ToString("F5"));
                    v.Append(" mats=");
                    foreach (Material m in r.sharedMaterials) v.Append(m == null ? "null" : m.name).Append(',');
                    MeshFilter f = t.GetComponent<MeshFilter>();
                    if (f != null) v.Append(" mesh=").Append(f.sharedMesh == null ? "null" : f.sharedMesh.name);
                }
                all[key] = v.ToString();
            }
        }
        return all;
    }

    private static string PathOf(Transform t)
    {
        string p = t.name + "#" + t.GetSiblingIndex();
        while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }

    private static string Mb(long bytes)
    {
        return (bytes / 1048576.0).ToString("F1") + " MB";
    }
}
