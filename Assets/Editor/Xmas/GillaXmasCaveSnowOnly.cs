// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas: the map-wide snow shows on cave rock (Gilla/Rock) only in the BE THE MONSTER caves, never in the base
// cave or the deep mines (the user, 2026-12-15: "Only BTM caves"). Gilla/Rock draws the snow where its _SnowHere is
// on; this turns it on for the rock under Gilla_NewBase/ModeCave (and its Christmas dressing, Xmas_WinterMaps Cave1 /
// Cave2) and off everywhere else. A rock material used both there and elsewhere gets a snowy copy
// (Assets/Xmas/Material/<name>_BTMSnow.mat) for the BTM caves' renderers only. Safe to run twice. No lighting is
// touched (materials only). Batch: -executeMethod GillaXmasCaveSnowOnly.Run
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GillaXmasCaveSnowOnly
{
    private const string Tag = "[CaveSnowOnly] ";
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string VariantDir = "Assets/Xmas/Material";
    private const string Prop = "_SnowHere";

    [MenuItem("Gilla/Xmas/Cave Snow: BTM Caves Only")]
    public static void Run()
    {
        EditorUtility.audioMasterMute = true;
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Shader rock = Shader.Find("Gilla/Rock");
        if (rock == null) { Debug.LogError(Tag + "FAIL no Gilla/Rock shader"); return; }

        List<Transform> btmRoots = new List<Transform>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "Gilla_NewBase") Add(btmRoots, root.transform.Find("ModeCave"));
            if (root.name == "ChristmasUpdate")
            {
                Transform wm = root.transform.Find("Xmas_WinterMaps");
                if (wm != null) { Add(btmRoots, wm.Find("Cave1")); Add(btmRoots, wm.Find("Cave2")); }
            }
        }
        if (btmRoots.Count == 0) { Debug.LogError(Tag + "FAIL can't find Gilla_NewBase/ModeCave"); return; }
        foreach (Transform t in btmRoots) Debug.Log(Tag + "BTM caves root: " + PathOf(t));

        // every rock slot in the scene, sorted into the BTM caves' and everyone else's
        var btmUse = new Dictionary<Material, List<(Renderer r, int slot)>>();
        var otherUse = new Dictionary<Material, int>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool inBtm = false;
                foreach (Transform b in btmRoots) inBtm |= r.transform.IsChildOf(b);
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null || m.shader != rock) continue;
                    if (inBtm)
                    {
                        if (!btmUse.TryGetValue(m, out var list)) btmUse[m] = list = new List<(Renderer, int)>();
                        list.Add((r, i));
                    }
                    else
                    {
                        otherUse.TryGetValue(m, out int n);
                        otherUse[m] = n + 1;
                    }
                }
            }
        }

        int changes = 0;
        bool sceneChanged = false;
        // off everywhere outside the BTM caves (a variant made here is only ever used inside them)
        foreach (KeyValuePair<Material, int> kv in otherUse)
        {
            if (kv.Key.GetFloat(Prop) > 0.5f)
            {
                kv.Key.SetFloat(Prop, 0f);
                EditorUtility.SetDirty(kv.Key);
                changes++;
                Debug.Log(Tag + kv.Key.name + ": snow OFF (" + kv.Value + " slots outside the BTM caves)");
            }
            else
            {
                Debug.Log(Tag + kv.Key.name + ": stays bare (" + kv.Value + " slots outside the BTM caves)");
            }
        }
        foreach (KeyValuePair<Material, List<(Renderer r, int slot)>> kv in btmUse)
        {
            Material m = kv.Key;
            Material snowy = m;
            if (otherUse.ContainsKey(m))
            {
                // shared with the base cave / deep mines: the BTM caves get their own snowy copy
                string path = VariantDir + "/" + m.name + "_BTMSnow.mat";
                snowy = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (snowy == null)
                {
                    Directory.CreateDirectory(VariantDir);
                    snowy = new Material(m) { name = m.name + "_BTMSnow" };
                    AssetDatabase.CreateAsset(snowy, path);
                    changes++;
                    Debug.Log(Tag + "made " + path + " (a copy of " + m.name + ", which the base cave / deep mines use too)");
                }
            }
            if (snowy.GetFloat(Prop) < 0.5f)
            {
                snowy.SetFloat(Prop, 1f);
                EditorUtility.SetDirty(snowy);
                changes++;
                Debug.Log(Tag + snowy.name + ": snow ON");
            }
            if (snowy == m)
            {
                Debug.Log(Tag + m.name + ": BTM caves only (" + kv.Value.Count + " slots), snow on");
                continue;
            }
            foreach ((Renderer r, int slot) use in kv.Value)
            {
                Material[] mats = use.r.sharedMaterials;
                if (mats[use.slot] == snowy) continue;
                mats[use.slot] = snowy;
                use.r.sharedMaterials = mats;
                EditorUtility.SetDirty(use.r);
                if (PrefabUtility.IsPartOfPrefabInstance(use.r)) PrefabUtility.RecordPrefabInstancePropertyModifications(use.r);
                sceneChanged = true;
                changes++;
            }
            Debug.Log(Tag + m.name + " -> " + snowy.name + " on " + kv.Value.Count + " BTM cave slots");
        }

        AssetDatabase.SaveAssets();
        if (sceneChanged)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log(Tag + "saved " + ScenePath);
        }
        Debug.Log(Tag + "DONE " + changes + " changes (" + btmUse.Count + " rock materials in the BTM caves, " + otherUse.Count + " elsewhere)");
    }

    private static void Add(List<Transform> list, Transform t)
    {
        if (t != null) list.Add(t);
    }

    private static string PathOf(Transform t)
    {
        string p = t.name;
        for (Transform up = t.parent; up != null; up = up.parent) p = up.name + "/" + p;
        return p;
    }
}
