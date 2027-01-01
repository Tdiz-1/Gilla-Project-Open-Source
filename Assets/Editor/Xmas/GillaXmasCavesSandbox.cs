// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update, the caves and the Sandbox: what Main still needed to look as the Christmas build's do.
// - THE CAVES (Gilla_NewBase/ModeCave), the base's cave and the deep mines: their Christmas dressing (WinterMaps/Cave1,
//   Cave2, WinterFacility/EveryRoomCave) is already in Main through the Xmas_WinterMaps / Xmas_WinterFacility instances.
//   The snow on their rock is drawn by Gilla/Rock itself from the map's snow globals (GillaSnowTexGlobal), so no
//   material changes there: this only checks the shader has no errors and the rock materials use it.
// - The Sandbox (Gilla_NewBase/SandboxMap): its dressing (WinterMaps/Sandbox1) and the SKEWER stand are already in.
//   The Christmas build shows its monster statues in snow: each statue's body material swapped for its "BodyStand"
//   one (Gilla/LitSnowTex, Assets/Xmas/Material/<Monster>_BodyStand.mat), as the SKEWER stand already has. Done here
//   for the CRUSH, ROBOT, GRINNER, ROT and PICKAXE stands, and only for those five renderers.
// Never touches lights, light probes, lightmaps, reflection probes or Bakery; nothing in the Sandbox's props, press,
// shredder or buttons. Saves only when it changed something. Run again: no more changes.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GillaXmasCavesSandbox
{
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string Tag = "[CavesSandbox] ";
    private const string Stands = "Gilla_NewBase/SandboxMap/MonsterStands/";
    private const string StandMaterials = "Assets/Xmas/Material/";

    // (statue renderer under the stands, the body material it has now, the Christmas build's)
    private static readonly string[,] Statues =
    {
        { "Stand CRUSH/Monster Crush/Crush/Model/Crush", "Crush_Body", "Crush_BodyStand" },
        { "Stand ROBOT/Monster Robot/Robot/Model/Robot", "Robot_Body", "Robot_BodyStand" },
        { "Stand GRINNER/Monster Grinner/Grinner/Model/Monster_Grinner", "Grinner_Body", "Grinner_BodyStand" },
        { "Stand ROT/Monster Rot/Rot/Model/Rot", "Rot_Body", "Rot_BodyStand" },
        { "Stand PICKAXE/Monster Pickaxe/Pickaxe/Model/Monster_Pickaxe", "Pickaxe_Body", "Pickaxe_BodyStand" },
    };

    // The cave rock materials (all on Gilla/Rock in both builds).
    private static readonly string[] RockMaterials =
    {
        "Assets/Material/Gilla_CaveRock.mat",
        "Assets/Restored/Material/CaveRock.mat",
        "Assets/Restored/Material/CaveRock_0.mat",
        "Assets/Restored/Material/CaveRock_1.mat",
        "Assets/Restored/Material/CaveRock_2.mat",
        "Assets/Restored/Material/CaveRock_3.mat",
        "Assets/Restored/Material/CaveRock_4.mat",
        "Assets/Restored/Material/CaveRock_5.mat",
        "Assets/Restored/Material/Gilla_BaseCaveRock.mat",
        "Assets/Restored/Material/Gilla_BaseCaveRockLower.mat",
        "Assets/Restored/Material/Gilla_DeepRock_blackdeep.mat",
        "Assets/Restored/Material/Gilla_DeepRock_drowned.mat",
        "Assets/Restored/Material/Gilla_DeepRock_motherlode.mat",
        "Assets/Restored/Material/Gilla_DeepRock_rift.mat",
        "Assets/Restored/Material/Gilla_DeepRock_warren.mat",
        "Assets/Restored/Material/Gilla_LiftTunnelRock.mat",
    };

    // Christmas dressing these maps rely on (already placed by GillaXmasPlace, as prefab instances under
    // "ChristmasUpdate"): checked, never changed.
    private const string Group = "ChristmasUpdate/";
    private static readonly string[] Dressing =
    {
        "Xmas_WinterMaps/Cave1", "Xmas_WinterMaps/Cave2", "Xmas_WinterMaps/Sandbox1",
        "Xmas_WinterFacility/EveryRoomCave", "Xmas_WinterCozy/Snow Texture Over The Map",
    };

    [MenuItem("Gilla/Xmas/Caves and Sandbox")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogError(Tag + "not in play mode"); return; }
        EditorUtility.audioMasterMute = true;
        int changes = 0;
        try
        {
            CheckRock();

            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            if (!scene.IsValid() || !scene.isLoaded) { Debug.LogError(Tag + "could not open " + ScenePath); return; }

            CheckDressing(scene);
            changes += StatuesInSnow(scene);

            if (changes > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (EditorSceneManager.SaveScene(scene))
                {
                    Debug.Log(Tag + "saved " + ScenePath);
                }
                else
                {
                    Debug.LogError(Tag + "could not save " + ScenePath);
                }
            }
            else
            {
                Debug.Log(Tag + "nothing to change, scene not saved");
            }
        }
        catch (Exception e)
        {
            Debug.LogError(Tag + "failed: " + e);
        }
        finally
        {
            EditorUtility.audioMasterMute = true;
            Debug.Log(Tag + "DONE " + changes + " changes");
        }
    }

    // Gilla/Rock compiles, and every cave rock material is on it (so they all get the snow).
    private static void CheckRock()
    {
        Shader rock = Shader.Find("Gilla/Rock");
        if (rock == null) { Debug.LogError(Tag + "shader Gilla/Rock not found"); return; }
        if (ShaderUtil.ShaderHasError(rock))
        {
            foreach (ShaderMessage m in ShaderUtil.GetShaderMessages(rock))
            {
                Debug.LogError(Tag + "Gilla/Rock " + m.severity + " (" + m.platform + ") " + m.file + ":" + m.line + " " + m.message);
            }
        }
        else
        {
            Debug.Log(Tag + "Gilla/Rock compiles (snow from GillaSnowTexGlobal's globals in its forward pass)");
        }
        int on = 0;
        foreach (string path in RockMaterials)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { Debug.LogWarning(Tag + "missing rock material " + path); continue; }
            if (m.shader != rock) { Debug.LogWarning(Tag + path + " is on " + (m.shader != null ? m.shader.name : "no shader") + ", not Gilla/Rock (no snow on it)"); continue; }
            on++;
        }
        Debug.Log(Tag + on + "/" + RockMaterials.Length + " cave rock materials on Gilla/Rock");
    }

    private static void CheckDressing(Scene scene)
    {
        foreach (string item in Dressing)
        {
            string path = Group + item;
            List<GameObject> found = FindAll(scene, path);
            if (found.Count == 0)
            {
                Debug.LogWarning(Tag + "missing Christmas dressing " + path + " (GillaXmasPlace puts it there)");
                continue;
            }
            GameObject go = found[0];
            int renderers = go.GetComponentsInChildren<Renderer>(true).Length;
            Debug.Log(Tag + "found " + path + (go.activeInHierarchy ? "" : " (inactive)") + ", " + renderers + " renderers");
        }
    }

    private static int StatuesInSnow(Scene scene)
    {
        int changes = 0;
        for (int i = 0; i < Statues.GetLength(0); i++)
        {
            string path = Stands + Statues[i, 0];
            string from = Statues[i, 1];
            string to = Statues[i, 2];
            string matPath = StandMaterials + to + ".mat";
            Material stand = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (stand == null) { Debug.LogError(Tag + "missing " + matPath); continue; }

            List<GameObject> found = FindAll(scene, path);
            if (found.Count != 1) { Debug.LogWarning(Tag + path + ": " + found.Count + " matches, skipped"); continue; }
            Renderer r = found[0].GetComponent<SkinnedMeshRenderer>();
            if (r == null) r = found[0].GetComponent<Renderer>();
            if (r == null) { Debug.LogWarning(Tag + path + ": no renderer, skipped"); continue; }

            Material[] mats = r.sharedMaterials;
            bool has = false, changed = false;
            for (int s = 0; s < mats.Length; s++)
            {
                if (mats[s] == stand) { has = true; continue; }
                if (mats[s] != null && mats[s].name == from)
                {
                    Debug.Log(Tag + path + " slot " + s + ": " + from + " -> " + to);
                    mats[s] = stand;
                    changed = true;
                }
            }
            if (changed)
            {
                r.sharedMaterials = mats;
                EditorUtility.SetDirty(r);
                if (PrefabUtility.IsPartOfPrefabInstance(r))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
                changes++;
            }
            else if (has)
            {
                Debug.Log(Tag + path + ": already " + to);
            }
            else
            {
                Debug.LogWarning(Tag + path + ": has no " + from + " (" + Names(mats) + "), left as it is");
            }
        }
        return changes;
    }

    private static string Names(Material[] mats)
    {
        var n = new List<string>();
        foreach (Material m in mats) n.Add(m != null ? m.name : "none");
        return string.Join(", ", n);
    }

    // Every object at this hierarchy path (names separated by '/'), inactive ones too.
    private static List<GameObject> FindAll(Scene scene, string path)
    {
        string[] parts = path.Split('/');
        var level = new List<Transform>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == parts[0]) level.Add(root.transform);
        }
        for (int p = 1; p < parts.Length && level.Count > 0; p++)
        {
            var next = new List<Transform>();
            foreach (Transform t in level)
            {
                for (int c = 0; c < t.childCount; c++)
                {
                    Transform child = t.GetChild(c);
                    if (child.name == parts[p]) next.Add(child);
                }
            }
            level = next;
        }
        var result = new List<GameObject>();
        foreach (Transform t in level) result.Add(t.gameObject);
        return result;
    }
}
