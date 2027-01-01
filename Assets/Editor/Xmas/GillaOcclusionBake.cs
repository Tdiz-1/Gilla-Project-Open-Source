// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Bakes Main's occlusion culling, and checks it. Occlusion only: no lighting, lightmaps, light probes or reflection
// probes are baked or touched (it won't save if the lighting data changed). Muted.
//
// It sets only the two occlusion static flags and leaves every other static flag as it is:
//   Occludee Static: every still mesh (so it can be hidden when it's out of sight).
//   Occluder Static: every still, solid, opaque mesh (so it can hide what's behind it). Nothing see-through (glass,
//   water, fences, leaves, cut-outs) and nothing that moves, opens or breaks.
//
// Why a plain bake goes wrong here: every place is a closed room you teleport into, and Unity's bake (Umbra) keeps
// only one closed space whole. Every other one it takes for the inside of a solid block, and a camera in there gets
// the view from outside the room: the room's own floor, walls and everything in it are hidden. (Baking Sandbox with
// Don't Splash breaks Sandbox; Sandbox with the lobby breaks the lobby; Sandbox alone is fine.) So each place the
// check finds wrong gets an opening to the sky: in each of its closed rooms, whatever is straight over one standing
// spot (picked where that's least: a roof plane rather than a whole set of walls) is left out as an occluder. It still
// gets hidden when it's out of sight; it just doesn't hide anything itself. If a place is still wrong after that,
// everything straight over every standing spot in it is left out. (Always-open Occlusion Portals cut through a
// ceiling instead don't help: the bake still takes the room for solid. Occlusion Areas don't either.)
// What it leaves on (Dec 2026, by the check): Sandbox 77% fewer meshes drawn, Don't Splash 20%, BTM lobby 5%, BTM maps 8%,
// the base 49%; leaving everything overhead out instead keeps only 77/4/1/6/4%.
//
// The check is GillaOcclusionVerify (each place on its own, standing spots all over it, every way, culling off and on).
// Menu: Gilla/Occlusion/Bake Occlusion (Main). Batch:
//   -executeMethod GillaOcclusionBake.Try    bakes and checks, saves nothing
//   -executeMethod GillaOcclusionBake.Keep   bakes, saves Main and its occlusion data, checks what was saved
//   optional: -gillaOcc <smallest occluder>,<smallest hole> (default 5,0.25); -gillaOccPlain (no openings: the plain bake)
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GillaOcclusionBake
{
    private const string MainPath = "Assets/Scenes/Main.unity";
    private const float BackfaceThreshold = 100f;   // never take a spot for "inside" over the backs of walls
    private const int ProbeLayer = 31;               // the helper colliders for finding what's overhead (gone again before the bake)
    private const int Rounds = 6;
    // A place still wrong after everything overhead is left out: from this round, every mesh in it is left out as
    // an occluder (it can still be hidden); and from the next, every mesh in it is never culled by occlusion at all.
    private const int WholeFrom = 4;
    private const int VisibleFrom = 5;
    private const float Linked = 40f;                // standing spots this close that see each other are in the same room
    private const float Gap = 0.15f;                 // a ball this wide doesn't get through a gap the bake takes for closed
    private static readonly Vector3[] Spread = { Vector3.zero, new Vector3(0.3f, 0f, 0f), new Vector3(-0.3f, 0f, 0f), new Vector3(0f, 0f, 0.3f), new Vector3(0f, 0f, -0.3f) };

    private static int allFrom = 3;                  // the bake round from which a place still wrong gets everything overhead left out
    private static float smallestOccluder = 5f;
    private static float smallestHole = 0.25f;

    [MenuItem("Gilla/Occlusion/Bake Occlusion (Main)")]
    public static void BakeFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Run(true, true);
    }

    public static void Try()
    {
        EditorUtility.audioMasterMute = true;
        Sizes();
        Run(false, Arg("-gillaOccPlain") == null);
    }

    public static void Keep()
    {
        EditorUtility.audioMasterMute = true;
        Sizes();
        Run(true, Arg("-gillaOccPlain") == null);
    }

    // Bakes, checks each place, opens the ones that come out wrong and bakes again (a few rounds); then, if keep, saves
    // the last bake and checks what was saved. Returns the wrongly culled count (-1: failed).
    private static int Run(bool keep, bool openings)
    {
        if (Lightmapping.isRunning)
        {
            Debug.LogError("[OccBake] FAIL a lighting bake is running: not starting");
            return -1;
        }
        List<string> lidIds = new List<string>();
        visibleIds.Clear();
        HashSet<string> opened = new HashSet<string>();
        int wrong = -1;
        for (int round = 0; round < Rounds; round++)
        {
            if (!BakeOnce(lidIds, round, false)) return -1;
            GillaOcclusionVerify.CountMeshes = false;   // quicker; the last check counts
            wrong = GillaOcclusionVerify.Check();
            GillaOcclusionVerify.CountMeshes = true;
            Debug.Log("[OccBake] round " + round + ": " + wrong + " wrongly culled, " + lidIds.Count + " meshes overhead left out as occluders");
            if (!openings || wrong == 0 || round == Rounds - 1) break;

            // the places still wrong get openings (the cheapest per room first; then everything overhead)
            EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);
            GillaPlaces places = Object.FindAnyObjectByType<GillaPlaces>(FindObjectsInactive.Include);
            List<int> which = new List<int>();
            for (int p = 0; p < places.places.Length; p++)
            {
                int n;
                if (GillaOcclusionVerify.LastByPlace.TryGetValue(places.places[p].name, out n) && n > 0) which.Add(p);
            }
            if (which.Count == 0) break;
            int before = lidIds.Count + visibleIds.Count;
            HashSet<Renderer> leave = round + 1 >= WholeFrom ? InPlaces(places, which) : Lids(places, which, round, round + 1 >= allFrom);
            foreach (Renderer r in leave)
            {
                string id = GlobalObjectId.GetGlobalObjectIdSlow(r).ToString();
                if (!lidIds.Contains(id)) lidIds.Add(id);
                if (round + 1 >= VisibleFrom) visibleIds.Add(id);
            }
            foreach (int p in which)
            {
                opened.Add(places.places[p].name);
                if (round + 1 >= WholeFrom) Debug.Log("[OccBake] " + places.places[p].name + " still wrong: every mesh in it " + (round + 1 >= VisibleFrom ? "never culled" : "left out as an occluder"));
            }
            if (lidIds.Count + visibleIds.Count == before)
            {
                Debug.Log("[OccBake] nothing more overhead to leave out: stopping");
                break;
            }
        }
        if (!keep)
        {
            EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);   // nothing saved
            Debug.Log("[OccBake] TRY DONE: " + wrong + " wrongly culled; opened " + (opened.Count > 0 ? string.Join(", ", opened) : "nothing") + " (smallest occluder " + smallestOccluder + ", hole " + smallestHole + ")");
            return wrong;
        }
        if (!BakeOnce(lidIds, -1, true)) return -1;
        EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);   // check what was saved
        wrong = GillaOcclusionVerify.Check();
        EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);   // drop the check's id colours unsaved
        if (wrong > 0) Debug.LogError("[OccBake] STILL WRONG after saving: " + wrong + " wrongly culled (see [OccCheck] above)");
        Debug.Log("[OccBake] KEEP DONE: saved Main; " + wrong + " wrongly culled; opened " + (opened.Count > 0 ? string.Join(", ", opened) : "nothing") + " (smallest occluder " + smallestOccluder + ", hole " + smallestHole + ")");
        return wrong;
    }

    // Opens Main, sets the flags (the lids left out as occluders), bakes; saves if save.
    private static bool BakeOnce(List<string> lidIds, int round, bool save)
    {
        Scene scene = EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);
        LightingDataAsset lightingBefore = Lightmapping.lightingDataAsset;
        HashSet<Renderer> lids = new HashSet<Renderer>();
        foreach (string s in lidIds)
        {
            GlobalObjectId id;
            if (!GlobalObjectId.TryParse(s, out id)) continue;
            Renderer r = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as Renderer;
            if (r != null) lids.Add(r);
        }
        visible.Clear();
        foreach (string s in visibleIds)
        {
            GlobalObjectId id;
            if (!GlobalObjectId.TryParse(s, out id)) continue;
            Renderer r = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as Renderer;
            if (r != null) visible.Add(r);
        }
        int occluders, occludees;
        SetFlags(lids, out occluders, out occludees);
        Debug.Log("[OccBake] " + (save ? "final bake" : "round " + round) + ": " + occluders + " occluders, " + occludees + " occludees, " + lids.Count + "/" + lidIds.Count + " overhead meshes left out as occluders");

        StaticOcclusionCulling.smallestOccluder = smallestOccluder;
        StaticOcclusionCulling.smallestHole = smallestHole;
        StaticOcclusionCulling.backfaceThreshold = BackfaceThreshold;
        double t0 = EditorApplication.timeSinceStartup;
        bool ok = StaticOcclusionCulling.Compute();
        double secs = EditorApplication.timeSinceStartup - t0;
        if (!ok)
        {
            Debug.LogError("[OccBake] FAIL the bake didn't finish (" + secs.ToString("0") + " s)");
            return false;
        }
        Debug.Log("[OccBake] baked in " + secs.ToString("0") + " s");
        if (Lightmapping.lightingDataAsset != lightingBefore)
        {
            Debug.LogError("[OccBake] FAIL the lighting data changed: not saving");
            return false;
        }
        if (save)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                Debug.LogError("[OccBake] FAIL couldn't save Main");
                return false;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[OccBake] SAVED Main");
        }
        return true;
    }

    private static void SetFlags(HashSet<Renderer> lids, out int occluders, out int occludees)
    {
        occluders = 0;
        occludees = 0;
        const StaticEditorFlags Both = StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            GameObject go = r.gameObject;
            StaticEditorFlags was = GameObjectUtility.GetStaticEditorFlags(go);
            StaticEditorFlags f = was & ~Both;
            if (Still(r) && !visible.Contains(r))
            {
                f |= StaticEditorFlags.OccludeeStatic;
                occludees++;
                if (!SeeThrough(r) && !lids.Contains(r))
                {
                    f |= StaticEditorFlags.OccluderStatic;
                    occluders++;
                }
            }
            if (f != was) GameObjectUtility.SetStaticEditorFlags(go, f);
        }
        foreach (Terrain t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            GameObject go = t.gameObject;
            StaticEditorFlags f = GameObjectUtility.GetStaticEditorFlags(go) & ~Both;
            if (!Moves(go)) f |= Both;
            GameObjectUtility.SetStaticEditorFlags(go, f);
        }
    }

    // Meshes of these places that are never culled by occlusion (the last step for a place nothing else fixes).
    private static readonly HashSet<string> visibleIds = new HashSet<string>();
    private static readonly HashSet<Renderer> visible = new HashSet<Renderer>();

    // Every still mesh inside (or over) these places' areas.
    private static HashSet<Renderer> InPlaces(GillaPlaces places, List<int> which)
    {
        HashSet<Renderer> found = new HashSet<Renderer>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!Still(r)) continue;
            Bounds b = r.bounds;
            foreach (int p in which)
            {
                Bounds a = places.places[p].area;
                a.Expand(2f);
                if (b.max.x >= a.min.x && b.min.x <= a.max.x && b.max.z >= a.min.z && b.min.z <= a.max.z && b.max.y >= a.min.y) { found.Add(r); break; }
            }
        }
        return found;
    }

    private static bool Still(Renderer r)
    {
        if (!(r is MeshRenderer)) return false;
        MeshFilter mf = r.GetComponent<MeshFilter>();
        return mf != null && mf.sharedMesh != null && !Moves(r.gameObject);
    }

    // What to leave out as occluders to open these places to the sky. A column is whatever a ray straight up from a
    // standing spot passes through, front or back, up to the sky. Rooms are the groups of standing spots that see each
    // other (in a chain); each room gets its cheapest column. With all, every column. Found with helper colliders that
    // are gone again afterwards; every place is put back on as it was saved.
    private static HashSet<Renderer> Lids(GillaPlaces places, List<int> which, int round, bool all)
    {
        HashSet<Renderer> found = new HashSet<Renderer>();
        Dictionary<GameObject, bool> saved = new Dictionary<GameObject, bool>();
        foreach (GillaPlaces.Place pl in places.places)
        {
            foreach (GameObject go in pl.roots) if (go != null) saved[go] = go.activeSelf;
        }

        // standing spots first, before the helpers exist
        Dictionary<int, List<Vector3>> spots = new Dictionary<int, List<Vector3>>();
        foreach (int p in which)
        {
            GillaOcclusionVerify.Show(places, p);
            Physics.SyncTransforms();
            Bounds a = places.places[p].area;
            int count = Mathf.Clamp(Mathf.RoundToInt(a.size.x * a.size.z / 25f), 60, 600) * (round + 1);
            spots[p] = GillaOcclusionVerify.Points(a, count, 7000 + 100 * round + p);
        }

        // a helper collider on every still, solid mesh over one of these places, as its child so it's on and off with it
        List<GameObject> helpers = new List<GameObject>();
        Dictionary<Collider, Renderer> owner = new Dictionary<Collider, Renderer>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!r.enabled || !Still(r) || SeeThrough(r)) continue;
            Bounds b = r.bounds;
            bool over = false;
            foreach (int p in which)
            {
                Bounds a = places.places[p].area;
                if (b.max.x >= a.min.x && b.min.x <= a.max.x && b.max.z >= a.min.z && b.min.z <= a.max.z && b.max.y >= a.min.y) over = true;
            }
            if (!over) continue;
            GameObject h = new GameObject("GillaOcclusionBake Probe");
            h.hideFlags = HideFlags.HideAndDontSave;
            h.layer = ProbeLayer;
            h.transform.SetParent(r.transform, false);
            MeshCollider mc = h.AddComponent<MeshCollider>();
            mc.sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
            helpers.Add(h);
            owner[mc] = r;
        }

        bool backfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        try
        {
            foreach (int p in which)
            {
                GillaOcclusionVerify.Show(places, p);
                Physics.SyncTransforms();
                List<Vector3> pts = spots[p];
                List<HashSet<Renderer>> columns = new List<HashSet<Renderer>>();
                List<float> costs = new List<float>();
                foreach (Vector3 eye in pts)
                {
                    // five rays a hand apart, so a crack between ceiling pieces (closed, to the bake) isn't taken for
                    // an opening, and what's left out opens a hole the bake counts as one
                    HashSet<Renderer> col = new HashSet<Renderer>();
                    foreach (Vector3 off in Spread)
                    {
                        foreach (RaycastHit h in Physics.RaycastAll(eye + off, Vector3.up, 3000f, 1 << ProbeLayer, QueryTriggerInteraction.Collide))
                        {
                            Renderer r;
                            if (owner.TryGetValue(h.collider, out r)) col.Add(r);
                        }
                    }
                    float cost = 0f;
                    foreach (Renderer r in col) cost += Worth(r);
                    columns.Add(col);
                    costs.Add(cost);
                }
                HashSet<Renderer> here = new HashSet<Renderer>();
                int rooms = 0;
                if (all)
                {
                    foreach (HashSet<Renderer> col in columns) here.UnionWith(col);
                }
                else
                {
                    // rooms: spots that see each other, chained
                    int[] up = new int[pts.Count];
                    for (int i = 0; i < up.Length; i++) up[i] = i;
                    for (int i = 0; i < pts.Count; i++)
                    {
                        for (int j = i + 1; j < pts.Count; j++)
                        {
                            if ((pts[i] - pts[j]).sqrMagnitude > Linked * Linked) continue;
                            int a = Root(up, i), b = Root(up, j);
                            if (a == b) continue;
                            Vector3 d = pts[j] - pts[i];
                            if (!Physics.SphereCast(pts[i], Gap, d.normalized, out RaycastHit hit, d.magnitude, 1 << ProbeLayer, QueryTriggerInteraction.Collide)) up[a] = b;
                        }
                    }
                    Dictionary<int, int> best = new Dictionary<int, int>();
                    for (int i = 0; i < pts.Count; i++)
                    {
                        int room = Root(up, i), had;
                        if (!best.TryGetValue(room, out had) || costs[i] < costs[had]) best[room] = i;
                    }
                    rooms = best.Count;
                    foreach (int i in best.Values)
                    {
                        if (columns[i].Count == 0) continue;   // open to the sky already
                        here.UnionWith(columns[i]);
                        if (costs[i] > 50f) Debug.Log("[OccBake]   a room at " + pts[i].ToString("F1") + " only opens through " + columns[i].Count + " meshes (worth " + costs[i].ToString("0") + ")");
                    }
                }
                List<Renderer> list = new List<Renderer>(here);
                list.Sort((x, y) => Worth(y).CompareTo(Worth(x)));
                Debug.Log("[OccBake] opening " + places.places[p].name + (all ? " (everything overhead)" : " (" + rooms + " rooms)") + ": " + pts.Count + " standing spots, " + here.Count + " meshes overhead left out as occluders");
                for (int i = 0; i < list.Count && i < 12; i++) Debug.Log("[OccBake]   overhead " + PathOf(list[i].transform) + " size " + list[i].bounds.size.ToString("F1"));
                found.UnionWith(here);
            }
        }
        finally
        {
            Physics.queriesHitBackfaces = backfaces;
            foreach (GameObject h in helpers) Object.DestroyImmediate(h);
            foreach (KeyValuePair<GameObject, bool> kv in saved) kv.Key.SetActive(kv.Value);
        }
        return found;
    }

    // Roughly how much a mesh hides as an occluder: a tall, long one (walls) a lot, a flat one (a roof, a ceiling) next to
    // nothing. Plus one for each mesh, so fewer is better.
    private static float Worth(Renderer r)
    {
        Vector3 s = r.bounds.size;
        return 1f + s.y * Mathf.Max(s.x, s.z);
    }

    private static int Root(int[] up, int i)
    {
        while (up[i] != i)
        {
            up[i] = up[up[i]];
            i = up[i];
        }
        return i;
    }

    // Whether you can see through it (glass, water, fences, leaves, anything blended or alpha-cut), so it mustn't hide
    // what's behind it.
    private static bool SeeThrough(Renderer r)
    {
        foreach (Material m in r.sharedMaterials)
        {
            if (m == null) continue;
            if (m.renderQueue >= 2450) return true;
            if (m.IsKeywordEnabled("_ALPHATEST_ON") || m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || m.IsKeywordEnabled("_ALPHABLEND_ON") || m.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON")) return true;
            if (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f) return true;
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return true;
            if (m.HasProperty("_Mode") && m.GetFloat("_Mode") > 0.5f && m.shader != null && m.shader.name == "Standard") return true;
            string s = (m.shader != null ? m.shader.name : "").ToLowerInvariant() + " " + m.name.ToLowerInvariant();
            if (s.Contains("transparent") || s.Contains("cutout") || s.Contains("glass") || s.Contains("water") || s.Contains("fade")
                || s.Contains("leaf") || s.Contains("leaves") || s.Contains("foliage") || s.Contains("grass") || s.Contains("fence")
                || s.Contains("particle") || s.Contains("additive") || s.Contains("hologram") || s.Contains("liquid")) return true;
        }
        return false;
    }

    // Things that move, open, break or switch with the game (a wall that's gone can't hide anything, and a moved
    // object's baked place would be wrong).
    private static bool Moves(GameObject go)
    {
        if (go.GetComponentInParent<Rigidbody>(true) != null) return true;
        if (go.GetComponentInParent<Animator>(true) != null) return true;
        if (go.GetComponentInParent<Animation>(true) != null) return true;
        foreach (MonoBehaviour mb in go.GetComponentsInParent<MonoBehaviour>(true))
        {
            if (mb == null) continue;
            string n = mb.GetType().Name;
            if (n.Contains("Door") || n.Contains("Glass") || n.Contains("Break") || n.Contains("Shatter") || n.Contains("Elevator")
                || n.Contains("Mover") || n.Contains("Spin") || n.Contains("Rotat") || n.Contains("Platform") || n.Contains("Destruct")
                || n == "NetworkObject" || n.Contains("NetworkTransform") || n == "StandShow" || n.Contains("Bob") || n.Contains("Float")) return true;
        }
        return false;
    }

    private static void Sizes()
    {
        string s = Arg("-gillaOcc");
        if (s == null) return;
        string[] v = s.Split(',');
        smallestOccluder = float.Parse(v[0], System.Globalization.CultureInfo.InvariantCulture);
        smallestHole = float.Parse(v[1], System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string Arg(string name)
    {
        string[] a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] == name) return i + 1 < a.Length ? a[i + 1] : "";
        }
        return null;
    }

    private static string PathOf(Transform t)
    {
        string s = t.name;
        for (int i = 0; i < 4 && t.parent != null; i++)
        {
            t = t.parent;
            s = t.name + "/" + s;
        }
        return s;
    }
}
