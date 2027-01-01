// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: a check of what the update brought in, run in the editor or in batch
// (-executeMethod GillaXmasCheck.Run). Changes nothing; audio muted. Every finding is logged "[XmasCheck]":
//   - Fusion: every monster in MonsterCatalog is in the network prefab table (FusionPrefab label);
//   - missing scripts and missing references in Main, Loading and every prefab under Assets/Xmas;
//   - pink: renderers (particles, trails and lines too) with no material, an error shader, a shader this
//     pipeline can't draw, or a built-in-pipeline shader (Standard, Legacy, Mobile...);
//   - the catalogs: every cosmetic's model, every bundle's items, names unique; the SKEWER's entry.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GillaXmasCheck
{
    private static int problems;
    private static readonly List<string> lines = new List<string>();

    [MenuItem("Gilla/Xmas/Check Christmas Update")]
    public static void Menu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Check();
    }

    public static void Run()
    {
        EditorUtility.audioMasterMute = true;
        int n = 0;
        try { n = Check(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(2); return; }
        EditorApplication.Exit(n == 0 ? 0 : 1);
    }

    private static void Bad(string s) { problems++; lines.Add("PROBLEM " + s); Debug.LogWarning("[XmasCheck] PROBLEM " + s); }
    private static void Ok(string s) { lines.Add("ok " + s); Debug.Log("[XmasCheck] ok " + s); }

    public static int Check()
    {
        problems = 0;
        lines.Clear();
        Fusion();
        Catalogs();
        string[] prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Xmas" }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
        int prefabProblems = problems;
        foreach (string p in prefabs)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(p);
            try { Look(root, p); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        Ok(prefabs.Length + " prefabs under Assets/Xmas looked at (" + (problems - prefabProblems) + " problems)");
        foreach (string scenePath in new[] { "Assets/Scenes/Loading.unity", "Assets/Scenes/Main.unity" })
        {
            Scene s = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int before = problems;
            foreach (GameObject r in s.GetRootGameObjects()) Look(r, scenePath);
            Ok(scenePath + " looked at (" + (problems - before) + " problems)");
        }
        string report = "Temp/GillaXmasCheck.txt";
        File.WriteAllLines(report, lines);
        Debug.Log("[XmasCheck] DONE: " + problems + " problem(s). Report: " + Path.GetFullPath(report));
        return problems;
    }

    private static void Fusion()
    {
        NetworkProjectConfig config = NetworkProjectConfig.Global;
        if (config == null || config.PrefabTable == null) { Bad("no Fusion NetworkProjectConfig / prefab table"); return; }
        MonsterCatalog cat = MonsterCatalog.Get();
        if (cat == null) { Bad("no MonsterCatalog"); return; }
        for (int i = 0; i < cat.monsters.Length; i++)
        {
            MonsterCatalog.Entry e = cat.monsters[i];
            if (e == null || e.prefab == null) { Bad("monster " + (i + 1) + " (" + (e != null ? e.name : "?") + ") has no prefab"); continue; }
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(e.prefab));
            NetworkObjectGuid ng;
            if (!NetworkObjectGuid.TryParse(guid, out ng)) { Bad("monster " + e.name + ": bad guid " + guid); continue; }
            NetworkPrefabId id = config.PrefabTable.GetId(ng);
            if (!id.IsValid) Bad("monster " + e.name + " (" + AssetDatabase.GetAssetPath(e.prefab) + ") isn't in Fusion's prefab table");
            else Ok("monster " + (i + 1) + " " + e.name + " is network prefab " + id.AsIndex);
            if (e.prefab.GetComponent<NetworkObject>() == null) Bad("monster " + e.name + " has no NetworkObject");
        }
    }

    private static void Catalogs()
    {
        CosmeticCatalog c = CosmeticCatalog.Get();
        if (c == null) { Bad("no CosmeticCatalog"); return; }
        var names = new HashSet<string>();
        for (int i = 0; i < c.cosmetics.Length; i++)
        {
            CosmeticCatalog.Entry e = c.cosmetics[i];
            if (e == null) { Bad("cosmetic " + (i + 1) + " is empty"); continue; }
            if (!names.Add(e.name)) Bad("cosmetic name used twice: " + e.name);
            if (e.slot != CosmeticSlot.Eyes && e.slot != CosmeticSlot.Hands && e.prefab == null) Bad("cosmetic " + (i + 1) + " " + e.name + " has no model");
            if (e.slot == CosmeticSlot.Eyes && e.eyeTexture == null && e.eyeMaterial == null) Bad("eyes " + e.name + " have no texture or material");
        }
        Ok(c.cosmetics.Length + " cosmetics (ids 1-" + c.cosmetics.Length + ")");
        foreach (CosmeticCatalog.Bundle b in c.bundles)
        {
            foreach (string item in b.items)
            {
                if (!names.Contains(item)) Bad("bundle " + b.name + " has an item that isn't a cosmetic: " + item);
            }
            Ok("bundle " + b.name + " (" + b.items.Length + " items, sold " + b.sold + ", sold now " + CosmeticCatalog.SoldNow(b) + ")");
        }
        MonsterCatalog m = MonsterCatalog.Get();
        if (m != null)
        {
            int at = Array.FindIndex(m.monsters, x => x != null && x.name == "Skewer");
            if (at < 0) Bad("no Skewer in MonsterCatalog");
            else
            {
                MonsterCatalog.Entry s = m.monsters[at];
                Ok("Skewer is monster " + (at + 1) + (s.firstPersonMesh != null ? ", with its first person mesh" : ""));
                if (s.firstPersonMesh == null) Bad("Skewer has no first person mesh");
                if (s.prefab != null && s.prefab.GetComponentInChildren<SkewerBlades>(true) == null) Bad("Skewer's prefab has no SkewerBlades");
            }
            if (MonsterChoice.SkuFor("Skewer") == null) Bad("Skewer isn't sold (MonsterChoice.Skus)");
            if (MonsterChoice.LevelFor("Skewer") != 100) Bad("Skewer doesn't unlock at level 100 (MonsterChoice.AtLevel)");
            else Ok("Skewer unlocks at level 100 (and is sold)");
        }
    }

    private static readonly string[] BuiltInShaders = { "Standard", "Standard (Specular setup)", "Legacy Shaders/", "Mobile/", "Particles/Standard", "Nature/", "Autodesk Interactive" };

    private static void Look(GameObject root, string where)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            GameObject go = t.gameObject;
            int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if (missing > 0) Bad(where + ": " + PathOf(t) + " has " + missing + " missing script(s)");
            foreach (Component comp in go.GetComponents<Component>())
            {
                if (comp == null) continue;
                MissingRefs(comp, where, t);
                Renderer r = comp as Renderer;
                if (r != null) Pink(r, where, t);
            }
        }
    }

    private static void MissingRefs(Component comp, string where, Transform t)
    {
        if (comp is Transform) return;
        var so = new SerializedObject(comp);
        SerializedProperty p = so.GetIterator();
        while (p.NextVisible(true))
        {
            if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
            if (p.objectReferenceValue == null && p.objectReferenceInstanceIDValue != 0)
            {
                Bad(where + ": " + PathOf(t) + " " + comp.GetType().Name + "." + p.propertyPath + " points at something missing");
            }
        }
    }

    private static void Pink(Renderer r, string where, Transform t)
    {
        if (!r.enabled && !(r is ParticleSystemRenderer)) return;
        Material[] mats = r.sharedMaterials;
        if (r is ParticleSystemRenderer psr)
        {
            ParticleSystem ps = r.GetComponent<ParticleSystem>();
            if (ps == null || !ps.emission.enabled) return;
            if (psr.renderMode == ParticleSystemRenderMode.None) return;
            mats = new[] { psr.sharedMaterial };   // the trail material only matters with trails on
        }
        if (mats.Length == 0) { Bad(where + ": " + PathOf(t) + " " + r.GetType().Name + " has no materials"); return; }
        for (int i = 0; i < mats.Length; i++)
        {
            Material m = mats[i];
            string what = where + ": " + PathOf(t) + " " + r.GetType().Name + " material " + i;
            if (m == null) { Bad(what + " is empty (draws pink)"); continue; }
            Shader s = m.shader;
            if (s == null || s.name == "Hidden/InternalErrorShader") { Bad(what + " (" + m.name + ") has a broken shader"); continue; }
            if (!s.isSupported) Bad(what + " (" + m.name + ") shader " + s.name + " isn't supported here");
            foreach (string b in BuiltInShaders)
            {
                if (s.name == b || (b.EndsWith("/") && s.name.StartsWith(b)))
                {
                    Bad(what + " (" + m.name + ") uses the built-in pipeline's " + s.name + " (pink in URP)");
                    break;
                }
            }
        }
    }

    private static string PathOf(Transform t)
    {
        string s = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
        return s;
    }
}
