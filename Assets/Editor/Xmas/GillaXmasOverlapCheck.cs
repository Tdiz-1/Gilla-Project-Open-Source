// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas: a read-only check that nothing on show overlaps (the user, 2026-12-15: "you need to think about
// everything that expands and stuff should not overlap like monsters"). For every stand / mannequin / bust / prop
// group listed below, each active child's drawn bounds (shrunk 5 cm) are tested against the scene's solid colliders
// that aren't its own (walls, floors' edges, other stands) and against its siblings' bounds. Logs each overlap as
// "[Overlap] ..." and "[Overlap] DONE n overlaps". Changes nothing. Batch: -executeMethod GillaXmasOverlapCheck.Run
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GillaXmasOverlapCheck
{
    private const string Tag = "[Overlap] ";
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const float Shrink = 0.05f;

    private static readonly string[] Groups =
    {
        "Gilla_NewBase/SandboxMap/MonsterStands",
        "Gilla_NewBase/SandboxMap/DummyPads",
        "NewBaseDevices/ModeLobby/MonsterShop",
        "ShopFit/Decor/BundlesRoom/Stands",
        "ShopFit/Decor/LimitedRoom/Rows",
        "ShopFit/Decor/LimitedRoom",
        "ShopFit/Decor/CosmeticsRoom",
        "ShopFit/Decor/Island",
        "ShopFit",
    };

    [MenuItem("Gilla/Xmas/Check Overlaps (read-only)")]
    public static void Run()
    {
        EditorUtility.audioMasterMute = true;
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.SyncTransforms();
        int n = 0, checkedCount = 0;
        var seen = new HashSet<Transform>();
        foreach (string g in Groups)
        {
            Transform parent = FindPath(scene, g);
            if (parent == null) { Debug.LogWarning(Tag + "no " + g); continue; }
            var items = new List<(Transform t, Bounds b)>();
            foreach (Transform c in parent)
            {
                if (!c.gameObject.activeInHierarchy || seen.Contains(c)) continue;
                if (!TryBounds(c, out Bounds b)) continue;
                // the big room shells and whole-room groups aren't items on show
                if (b.size.x > 6f || b.size.z > 6f || b.size.y > 5f) continue;
                seen.Add(c);
                items.Add((c, b));
            }
            foreach (var (t, b) in items)
            {
                checkedCount++;
                Vector3 ext = b.extents - Vector3.one * Shrink;
                if (ext.x <= 0 || ext.y <= 0 || ext.z <= 0) continue;
                var hits = Physics.OverlapBox(b.center, ext, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => h != null && !h.transform.IsChildOf(t) && !t.IsChildOf(h.transform) && !Ignorable(h))
                    .Select(h => Path(h.transform)).Distinct().Take(6).ToList();
                if (hits.Count > 0)
                {
                    n++;
                    Debug.Log(Tag + Path(t) + " " + b.center.ToString("F2") + " size " + b.size.ToString("F2") + " touches: " + string.Join(" | ", hits));
                }
            }
            for (int i = 0; i < items.Count; i++)
                for (int j = i + 1; j < items.Count; j++)
                {
                    Bounds a = items[i].b, c = items[j].b;
                    a.Expand(-2f * Shrink); c.Expand(-2f * Shrink);
                    if (!a.Intersects(c)) continue;
                    n++;
                    Debug.Log(Tag + Path(items[i].t) + " " + items[i].b.center.ToString("F2") + " overlaps " + Path(items[j].t) + " " + items[j].b.center.ToString("F2"));
                }
        }
        Debug.Log(Tag + "DONE " + n + " overlaps (" + checkedCount + " items checked)");
    }

    // floors: a collider whose top is at or under the item's feet; we only want walls / other props
    private static bool Ignorable(Collider h)
    {
        return h.bounds.size.y < 0.06f;
    }

    private static bool TryBounds(Transform t, out Bounds b)
    {
        b = default;
        bool any = false;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
        {
            if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any;
    }

    private static Transform FindPath(Scene s, string path)
    {
        string[] parts = path.Split('/');
        foreach (GameObject root in s.GetRootGameObjects())
        {
            if (root.name != parts[0]) continue;
            Transform t = root.transform;
            for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
            if (t != null) return t;
        }
        return null;
    }

    private static string Path(Transform t)
    {
        string p = t.name;
        for (Transform x = t.parent; x != null; x = x.parent) p = x.name + "/" + p;
        return p;
    }
}
