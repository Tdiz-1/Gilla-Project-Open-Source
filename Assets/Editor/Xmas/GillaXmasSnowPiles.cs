// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update, snowballs: checks (and only where something is missing, repairs) what the snowballs need in Main.
// The snow piles, drifts and snow caps you scoop from (GillaSnow, 372 of them in the Christmas build) are already in
// Main where the Christmas build has them, inside the Xmas_WinterCozy, Xmas_WinterFacility, Xmas_WinterMaps and
// Xmas_Island_SantaSnow prefab instances that GillaXmasPlace puts there; the snowball kit (GillaSnowballs, the
// "Snowballs" object) is in Xmas_WinterCozy. So normally this changes nothing. It logs:
// - how many GillaSnow there are, active, and how many have nothing to scoop from (no collider or renderer, or only
//   trigger colliders, which GillaSnow.Near doesn't see);
// - piles / drifts / caps inside those four instances that have lost their GillaSnow: it gives them one back;
// - the kit: there must be one; with none it makes one under the scene's "ChristmasUpdate" group, set up as the
//   Christmas build's; with its mesh, materials or sounds missing it fills them in;
// - the ball mesh's size (GillaSnowballs scales it to the ball's radius) and that Main counts as Christmas (GillaSeason).
// Never touches lights, light probes, lightmaps or Bakery. Saves only when it changed something. Run again: no more changes.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GillaXmasSnowPiles
{
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string Tag = "[SnowPiles] ";
    private const string RootName = "ChristmasUpdate";
    private const int ChristmasBuildHas = 372;

    private static readonly string[] Dressing =
    {
        "Assets/Xmas/Prefabs/Xmas_WinterCozy.prefab",
        "Assets/Xmas/Prefabs/Xmas_WinterFacility.prefab",
        "Assets/Xmas/Prefabs/Xmas_WinterMaps.prefab",
        "Assets/Xmas/Prefabs/Xmas_Island_SantaSnow.prefab",
    };

    private static readonly string[] SnowNames = { "Gilla_SnowPile", "Gilla_SnowDrift", "Gilla_SnowCap", "Gilla_SnowCapRound" };

    // The Christmas build's kit (WinterCozy/Snowballs).
    private const string BallPath = "Assets/Xmas/Mesh/Snowball.asset";
    private const string SnowMatPath = "Assets/Xmas/Material/Gilla_X_XmasGreens.mat";
    private const string SplatMatPath = "Assets/Xmas/Material/Gilla_SnowSplat.mat";
    private const string FleckMatPath = "Assets/Xmas/Material/Gilla_Snowflake.mat";
    private static readonly string[] Makes = { "Gilla_Snow_Crunch_1", "Gilla_Snow_Crunch_2", "Gilla_Snow_Crunch_3" };
    private static readonly string[] Packs = { "Gilla_Snow_Pack_1", "Gilla_Snow_Pack_2" };
    private static readonly string[] Throws = { "Gilla_Snow_Throw_1", "Gilla_Snow_Throw_2", "Gilla_Snow_Throw_3" };
    private static readonly string[] Bursts = { "Gilla_Snow_Splat_1", "Gilla_Snow_Splat_2", "Gilla_Snow_Splat_3" };
    private const string ClipFolder = "Assets/Xmas/AudioClip/";

    [MenuItem("Gilla/Xmas/Check Snow Piles and Snowballs")]
    public static void Menu()
    {
        Check();
    }

    // Batch mode: -executeMethod GillaXmasSnowPiles.Run
    public static void Run()
    {
        Check();
    }

    private static void Check()
    {
        EditorUtility.audioMasterMute = true;
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        int changes = 0;
        GameObject[] roots = scene.GetRootGameObjects();

        // 1. every GillaSnow in Main
        var snows = new List<GillaSnow>();
        foreach (GameObject r in roots) snows.AddRange(r.GetComponentsInChildren<GillaSnow>(true));
        int active = 0, nothing = 0;
        foreach (GillaSnow s in snows)
        {
            if (s.enabled && s.gameObject.activeInHierarchy) active++;
            if (!Scoopable(s.gameObject))
            {
                nothing++;
                Debug.Log(Tag + "nothing to scoop from (no solid collider or renderer): " + PathOf(s.transform));
            }
        }
        Debug.Log(Tag + snows.Count + " snow piles, drifts and caps (GillaSnow) in Main, " + active + " active now (the WinterMaps ones go on and off with their place), "
                  + nothing + " with nothing to scoop from; the Christmas build has " + ChristmasBuildHas);
        if (snows.Count < ChristmasBuildHas) Debug.LogWarning(Tag + "fewer than the Christmas build: is the winter dressing placed (GillaXmasPlace.Run)?");

        // 2. inside the winter dressing: a pile / drift / cap that lost its GillaSnow gets one back
        var dressing = new HashSet<string>(Dressing);
        var instances = new List<GameObject>();
        foreach (GameObject r in roots)
        {
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(go)) continue;
                if (dressing.Contains(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go))) instances.Add(go);
            }
        }
        Debug.Log(Tag + instances.Count + " winter dressing instances in Main (expected " + Dressing.Length + ")");
        foreach (GameObject inst in instances)
        {
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (System.Array.IndexOf(SnowNames, t.name) < 0) continue;
                if (t.GetComponentInParent<GillaSnow>(true) != null) continue;      // it, or what it's part of, is snow already
                if (t.GetComponentInChildren<GillaSnow>(true) != null) continue;    // a group round the snow
                if (!Scoopable(t.gameObject)) continue;
                Undo.AddComponent<GillaSnow>(t.gameObject);
                changes++;
                Debug.Log(Tag + "gave " + PathOf(t) + " its GillaSnow back");
            }
        }

        // 3. the kit
        var kits = new List<GillaSnowballs>();
        foreach (GameObject r in roots) kits.AddRange(r.GetComponentsInChildren<GillaSnowballs>(true));
        GillaSnowballs kit = null;
        if (kits.Count == 0)
        {
            GameObject parent = null;
            foreach (GameObject r in roots) if (r.name == RootName) parent = r;
            if (parent == null)
            {
                parent = new GameObject(RootName);
                SceneManager.MoveGameObjectToScene(parent, scene);
                Debug.Log(Tag + "made the " + RootName + " group");
            }
            var go = new GameObject("Snowballs");
            go.transform.SetParent(parent.transform, false);
            kit = go.AddComponent<GillaSnowballs>();
            kit.biggest = 6;
            kit.packSeconds = 0.6f;
            kit.scoopReach = 0.1f;
            kit.shoveSmallest = 1.2f;
            kit.shoveBiggest = 5f;
            kit.reachSmallest = 0.4f;
            kit.reachBiggest = 1.1f;
            kit.splatSeconds = 9f;
            kit.stainSmallest = 0.075f;
            kit.stainBiggest = 0.17f;
            changes++;
            Debug.Log(Tag + "no snowball kit in Main: made " + PathOf(go.transform) + " (the Christmas build's settings)");
        }
        else
        {
            kit = kits[0];
            if (kits.Count > 1) Debug.LogWarning(Tag + kits.Count + " snowball kits in Main; only one is used (the last one switched on)");
            Debug.Log(Tag + "kit " + PathOf(kit.transform) + (kit.enabled && kit.gameObject.activeInHierarchy ? " (on)" : " (OFF)")
                      + ": biggest " + kit.biggest + ", pack every " + kit.packSeconds + " s, scoop reach " + kit.scoopReach
                      + ", shove " + kit.shoveSmallest + ".." + kit.shoveBiggest + " m/s within " + kit.reachSmallest + ".." + kit.reachBiggest
                      + " m, splats " + kit.splatSeconds + " s, marks " + kit.stainSmallest + ".." + kit.stainBiggest + " m");
        }
        changes += Fill(kit);
        if (kit.ball != null)
        {
            Vector3 e = kit.ball.bounds.extents;
            Debug.Log(Tag + "ball mesh " + kit.ball.name + " extents " + e.ToString("0.000") + " (drawn at 3.5 cm radius, up to "
                      + (0.035f + 0.012f * (kit.biggest - 1)).ToString("0.000") + " m)");
        }
        Debug.Log(Tag + "Main is " + (GillaSeason.IsChristmas("Main") ? "" : "NOT ") + "Christmas (GillaSeason): snowballs " + (GillaSeason.IsChristmas("Main") ? "on" : "off"));

        if (changes > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log(Tag + "saved " + ScenePath);
        }
        Debug.Log(Tag + "DONE " + changes + " changes");
    }

    // The kit's mesh, materials and sounds, where they're missing.
    private static int Fill(GillaSnowballs kit)
    {
        int n = 0;
        if (kit.ball == null) { kit.ball = AssetDatabase.LoadAssetAtPath<Mesh>(BallPath); n += Said(kit.ball != null, "ball", BallPath); }
        if (kit.snow == null) { kit.snow = AssetDatabase.LoadAssetAtPath<Material>(SnowMatPath); n += Said(kit.snow != null, "snow", SnowMatPath); }
        if (kit.splat == null) { kit.splat = AssetDatabase.LoadAssetAtPath<Material>(SplatMatPath); n += Said(kit.splat != null, "splat", SplatMatPath); }
        if (kit.fleck == null) { kit.fleck = AssetDatabase.LoadAssetAtPath<Material>(FleckMatPath); n += Said(kit.fleck != null, "fleck", FleckMatPath); }
        n += Clips(ref kit.makes, Makes, "makes");
        n += Clips(ref kit.packs, Packs, "packs");
        n += Clips(ref kit.throws, Throws, "throws");
        n += Clips(ref kit.bursts, Bursts, "bursts");
        if (n > 0) EditorUtility.SetDirty(kit);
        return n;
    }

    private static int Clips(ref AudioClip[] clips, string[] names, string what)
    {
        bool ok = clips != null && clips.Length > 0;
        if (ok) foreach (AudioClip c in clips) if (c == null) ok = false;
        if (ok) return 0;
        var found = new List<AudioClip>();
        foreach (string s in names)
        {
            AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipFolder + s + ".ogg");
            if (c != null) found.Add(c);
            else Debug.LogWarning(Tag + "missing sound " + ClipFolder + s + ".ogg");
        }
        clips = found.ToArray();
        Debug.Log(Tag + "kit " + what + ": " + found.Count + " sounds");
        return 1;
    }

    private static int Said(bool ok, string what, string path)
    {
        if (ok) Debug.Log(Tag + "kit " + what + " = " + path);
        else Debug.LogWarning(Tag + "kit " + what + ": missing " + path);
        return ok ? 1 : 0;
    }

    // Something GillaSnow.Near can find: a solid collider, or (with no colliders at all) a renderer.
    private static bool Scoopable(GameObject go)
    {
        Collider[] cols = go.GetComponentsInChildren<Collider>(true);
        foreach (Collider c in cols) if (!c.isTrigger) return true;
        return cols.Length == 0 && go.GetComponentsInChildren<Renderer>(true).Length > 0;
    }

    private static string PathOf(Transform t)
    {
        string p = t.name;
        for (Transform u = t.parent; u != null; u = u.parent) p = u.name + "/" + p;
        return p;
    }
}
