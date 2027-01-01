// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas: brings Main.unity's map parts in line with the Christmas update (the user, 2026-12-15: "update all the
// map parts like new parts expanded areas of shop the new colors and stuff"). The plan, GillaXmasSync.json, comes from
// comparing the two scenes object by object:
//   moves      our objects that sit elsewhere in the update (the LIMITED room's new layout in its 3 m deeper wing,
//              the busts, the monster shop's stands and screens, the Sandbox's monster stands 3.5 m apart, tunnel
//              cable trays and fans, ...), set to the update's world pose;
//   hides      what the update switched off or took out (shop vines, island coin piles, the Cowboy stand, ...);
//   swaps      renderers whose materials changed (winter soil/leaves, blue strips, stand furs, the VIP statue's Santa
//              fur, ...); recolour: our materials whose tint/finish changed (rust paint, dark steel, orange strips...);
//   stands / screens: the bundles room's stands and screens as the update has them (Snowman, Nerd, Boss);
//   meshswaps  parts whose mesh changed (the VIP statue's Santa jacket, the West Wing 3 m deeper, ...).
// No lights, light probes, reflection probes, lightmaps or lighting settings are touched (bare lights stay put).
// Targets are found by hierarchy path, the nearest to the position they had when the plan was made (many objects
// share a path), all before anything changes. Safe to run twice: once the West Wing has its new mesh only the moves
// of objects with a path of their own are redone; everything else sets a state. Batch: -executeMethod GillaXmasSync.Run
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GillaXmasSync
{
    private const string Tag = "[XmasSync] ";
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string PlanPath = "Assets/Editor/Xmas/GillaXmasSync.json";
    private const string WingPath = "Gilla_NewBase/ShopWings/ShopWestWing";
    private const string WingMesh = "Assets/Xmas/Mesh/ShopWestWing_Xmas.asset";
    private const float Near = 0.1f;

    [Serializable] private class Move { public string path; public float[] at; public float[] pos; public float[] rot; public float[] scale; }
    [Serializable] private class Hide { public string path; public float[] at; public string why; public bool show; }
    [Serializable] private class Swap { public string path; public float[] at; public string[] mats; }
    [Serializable] private class KC { public string key; public float[] value; }
    [Serializable] private class KF { public string key; public float value; }
    [Serializable] private class Recolour { public string material; public KC[] colors; public KF[] floats; public int slots; }
    [Serializable] private class Stand { public string path; public float[] at; public float[] pos; public float[] rot; public bool show; }
    [Serializable] private class ScreenSet { public string path; public string bundle; }
    [Serializable] private class MeshSwap { public string path; public float[] at; public string mesh; public bool skinned; public bool collider; }
    [Serializable] private class Plan
    {
        public Move[] moves; public Hide[] hides; public Swap[] swaps; public Recolour[] recolour;
        public Stand[] stands; public ScreenSet[] screens; public MeshSwap[] meshswaps;
    }

    private static Dictionary<string, List<Transform>> index;
    private static int changes, misses;

    [MenuItem("Gilla/Xmas/Sync Map With The Update")]
    public static void Run()
    {
        EditorUtility.audioMasterMute = true;
        changes = 0; misses = 0;
        Plan plan = JsonUtility.FromJson<Plan>(File.ReadAllText(PlanPath));
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        BuildIndex(scene);

        Transform wing = Find(WingPath, null);
        MeshFilter wingMf = wing != null ? wing.GetComponent<MeshFilter>() : null;
        bool moved = wingMf != null && wingMf.sharedMesh != null && AssetDatabase.GetAssetPath(wingMf.sharedMesh) == WingMesh;
        if (moved) Debug.Log(Tag + "the West Wing already has its new mesh: the moves were done before (only unique ones redone)");

        // resolve every target first (positions change below)
        // (on a second run only the moves of objects whose path is their own: a shared path can't be told apart
        // once they've moved; GillaXmasPlace re-placing its prefabs gets them back to the update's spots this way)
        // (identical objects stacked on one spot share a path and a position: each entry claims its own)
        var moveT = new List<(Move, Transform)>();
        var claimed = new HashSet<Transform>();
        foreach (Move m in plan.moves)
        {
            if (moved && (!index.TryGetValue(m.path, out List<Transform> same) || same.Count != 1)) continue;
            Transform t = Find(m.path, moved ? null : m.at, claimed);
            if (t != null) moveT.Add((m, t));
        }
        var hideT = new List<(Hide, Transform)>();
        claimed = new HashSet<Transform>();
        foreach (Hide h in plan.hides) { Transform t = Find(h.path, h.at, claimed); if (t != null) hideT.Add((h, t)); }
        var swapT = new List<(Swap, Transform)>();
        claimed = new HashSet<Transform>();
        foreach (Swap s in plan.swaps) { Transform t = Find(s.path, s.at, claimed); if (t != null) swapT.Add((s, t)); }
        var standT = new List<(Stand, Transform)>();
        foreach (Stand s in plan.stands) { Transform t = Find(s.path, null); if (t != null) standT.Add((s, t)); }
        var screenT = new List<(ScreenSet, Transform)>();
        foreach (ScreenSet s in plan.screens) { Transform t = Find(s.path, null); if (t != null) screenT.Add((s, t)); }
        var meshT = new List<(MeshSwap, Transform)>();
        foreach (MeshSwap s in plan.meshswaps) { Transform t = Find(s.path, s.at); if (t != null) meshT.Add((s, t)); }

        // moves, parents first (a child's target is its own world pose)
        foreach (var (m, t) in moveT.OrderBy(x => x.Item1.path.Count(c => c == '/')))
            Place(t, V(m.pos), Q(m.rot), m.scale, m.path);

        foreach (var (h, t) in hideT)
        {
            if (t.gameObject.activeSelf == h.show) continue;
            Undo.RecordObject(t.gameObject, "sync");
            t.gameObject.SetActive(h.show);
            Note((h.show ? "shown " : "hidden ") + h.path + " (" + h.why + ")");
        }

        var matCache = new Dictionary<string, Material>();
        foreach (var (s, t) in swapT)
        {
            Renderer r = t.GetComponent<Renderer>();
            if (r == null) { Miss("no renderer on " + s.path); continue; }
            Material[] want = new Material[s.mats.Length];
            bool ok = true;
            for (int i = 0; i < want.Length; i++)
            {
                if (!matCache.TryGetValue(s.mats[i], out want[i]))
                    matCache[s.mats[i]] = want[i] = AssetDatabase.LoadAssetAtPath<Material>(s.mats[i]);
                if (want[i] == null) { Miss("no material " + s.mats[i] + " for " + s.path); ok = false; }
            }
            if (!ok || r.sharedMaterials.SequenceEqual(want)) continue;
            Undo.RecordObject(r, "sync");
            r.sharedMaterials = want;
            Note("materials of " + s.path + " -> " + string.Join(", ", want.Select(x => x.name)));
        }

        foreach (Recolour rc in plan.recolour)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(rc.material);
            if (mat == null) { Miss("no material " + rc.material); continue; }
            bool any = false;
            foreach (KC c in rc.colors ?? new KC[0])
            {
                if (!mat.HasProperty(c.key)) continue;
                Color want = new Color(c.value[0], c.value[1], c.value[2], c.value.Length > 3 ? c.value[3] : 1f);
                if (mat.GetColor(c.key) == want) continue;
                mat.SetColor(c.key, want); any = true;
            }
            foreach (KF f in rc.floats ?? new KF[0])
            {
                if (!mat.HasProperty(f.key) || Mathf.Approximately(mat.GetFloat(f.key), f.value)) continue;
                mat.SetFloat(f.key, f.value); any = true;
            }
            if (!any) continue;
            EditorUtility.SetDirty(mat);
            Note("recoloured " + rc.material + " (" + rc.slots + " slots in the update)");
        }

        foreach (var (s, t) in standT)
        {
            Place(t, V(s.pos), Q(s.rot), null, s.path);
            if (t.gameObject.activeSelf != s.show)
            {
                Undo.RecordObject(t.gameObject, "sync");
                t.gameObject.SetActive(s.show);
                Note((s.show ? "shown " : "hidden ") + s.path);
            }
        }

        foreach (var (s, t) in screenT)
        {
            bool found = false;
            foreach (MonoBehaviour mb in t.GetComponents<MonoBehaviour>())
            {
                if (mb == null) continue;
                var so = new SerializedObject(mb);
                SerializedProperty p = so.FindProperty("bundleName");
                if (p == null || p.propertyType != SerializedPropertyType.String) continue;
                found = true;
                if (p.stringValue == s.bundle) break;
                string was = p.stringValue;
                p.stringValue = s.bundle;
                so.ApplyModifiedProperties();
                Note("screen " + s.path + " sells " + s.bundle + " (was " + was + ")");
                break;
            }
            if (!found) Miss("no bundleName on " + s.path);
        }

        foreach (var (s, t) in meshT)
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(s.mesh);
            if (mesh == null) { Miss("no mesh " + s.mesh); continue; }
            var smr = t.GetComponent<SkinnedMeshRenderer>();
            var mf = t.GetComponent<MeshFilter>();
            if (smr != null)
            {
                if (mesh.bindposes.Length != smr.bones.Length) { Miss(s.path + ": " + mesh.name + " has " + mesh.bindposes.Length + " bind poses, the renderer " + smr.bones.Length + " bones: skipped"); continue; }
                if (smr.sharedMesh == mesh) continue;
                Undo.RecordObject(smr, "sync");
                smr.sharedMesh = mesh;
            }
            else if (mf != null)
            {
                if (mf.sharedMesh == mesh) continue;
                Undo.RecordObject(mf, "sync");
                mf.sharedMesh = mesh;
            }
            else { Miss("no mesh renderer on " + s.path); continue; }
            if (s.collider)
            {
                var mc = t.GetComponent<MeshCollider>();
                if (mc != null && mc.sharedMesh != mesh) { Undo.RecordObject(mc, "sync"); mc.sharedMesh = mesh; }
            }
            Note("mesh of " + s.path + " -> " + mesh.name);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log(Tag + "DONE " + changes + " changes, " + misses + " not found/skipped");
    }

    private static void Place(Transform t, Vector3 pos, Quaternion rot, float[] scale, string path)
    {
        bool posSame = (t.position - pos).sqrMagnitude < 1e-6f;
        bool rotSame = Quaternion.Angle(t.rotation, rot) < 0.05f;
        bool scaleSame = true;
        Vector3 want = Vector3.one;
        if (scale != null && scale.Length == 3)
        {
            want = V(scale);
            Vector3 have = t.lossyScale;
            for (int i = 0; i < 3; i++)
                if (Mathf.Abs(have[i] - want[i]) > 0.02f * Mathf.Max(1f, Mathf.Abs(want[i]))) scaleSame = false;
        }
        if (posSame && rotSame && scaleSame) return;
        Undo.RecordObject(t, "sync");
        if (!scaleSame)
        {
            Vector3 ps = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(Div(want.x, ps.x), Div(want.y, ps.y), Div(want.z, ps.z));
        }
        t.SetPositionAndRotation(pos, rot);
        Note("moved " + path + " to " + pos.ToString("F2"));
    }

    private static float Div(float a, float b)
    {
        return Mathf.Abs(b) > 1e-6f ? a / b : a;
    }

    private static void BuildIndex(Scene s)
    {
        index = new Dictionary<string, List<Transform>>();
        foreach (GameObject root in s.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string p = PathOf(t);
                if (!index.TryGetValue(p, out List<Transform> l)) index[p] = l = new List<Transform>();
                l.Add(t);
            }
    }

    private static string PathOf(Transform t)
    {
        string p = t.name;
        for (Transform x = t.parent; x != null; x = x.parent) p = x.name + "/" + p;
        return p;
    }

    private static Transform Find(string path, float[] at, HashSet<Transform> claimed = null)
    {
        if (!index.TryGetValue(path, out List<Transform> l) || l.Count == 0) { Miss("not found: " + path); return null; }
        if (at == null || at.Length < 3) return l[0];
        Vector3 a = V(at);
        Transform best = null;
        float bd = float.MaxValue;
        foreach (Transform t in l)
        {
            if (claimed != null && claimed.Contains(t)) continue;
            float d = (t.position - a).magnitude;
            if (d < bd) { bd = d; best = t; }
        }
        if (best == null || bd > Near) { Miss("nothing (left) at " + a.ToString("F2") + " for " + path + (best != null ? " (nearest " + bd.ToString("F2") + " m)" : "")); return null; }
        claimed?.Add(best);
        return best;
    }

    private static Vector3 V(float[] v) { return new Vector3(v[0], v[1], v[2]); }

    private static Quaternion Q(float[] q) { return new Quaternion(q[0], q[1], q[2], q[3]).normalized; }

    private static void Note(string s) { changes++; Debug.Log(Tag + s); }

    private static void Miss(string s) { misses++; Debug.LogWarning(Tag + s); }
}
