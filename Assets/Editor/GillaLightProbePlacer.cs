// Editor-only tool (not part of the game).
//
// Fills the loaded scene(s) with light probes so moving things (players, monsters, held items)
// pick up the baked lighting. Probes are only placed - bake them with Bakery (Render Light Probes)
// or Unity's lightmapper afterwards.
//
// How it places them: a grid of downward rays against the static solid colliders finds every
// floor in every column (stacked levels included). Above each floor it stacks probes up to the
// ceiling, skipping spots inside props or walls. Open-air areas (no ceiling) get wider spacing and
// fewer layers. Probes are grouped into 64 m chunks under one "GillaLightProbes" object, which is
// replaced every time the tool runs, so you can tweak the settings and run it again.
//
// Menu: Gilla > Lighting > Auto Place Light Probes
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GillaLightProbePlacer : EditorWindow
{
    public const string RootName = "GillaLightProbes";

    // The defaults are tuned for what's lit by probes in Gilla: apes (~1.2 m), monsters (~2.5 m), held things
    // and the moving panels of doors. 2 m columns land inside the corridors and doorways a 3 m grid stepped
    // over (a door between two of its columns took its light from the next rooms, one side going black); the
    // layers sit at a hand's, a head's and a monster's height; and every door panel gets probes of its own a
    // little way out from both faces, so each face takes the light of the side it faces.
    [Serializable]
    public class Settings
    {
        public float spacing = 2f;              // metres between probe columns indoors
        public int openAirSpacingMultiplier = 2; // open areas use every Nth column
        public float firstHeight = 0.5f;         // first probe above the floor
        public float layerStep = 1.5f;           // vertical gap between probe layers
        public float maxHeightAboveFloor = 7f;   // never place probes higher than this above a floor
        public int openAirLayers = 3;            // layers above floors with no ceiling
        public float openAirClearance = 15f;     // no ceiling within this = open air
        public float minClearance = 0.8f;        // gaps lower than this (under tables etc.) are skipped
        public float minFloorSlope = 0.7f;       // normal.y a surface needs to count as a floor (0.7 ~ 45 degrees)
        public float wallClearance = 0.15f;      // probes closer than this to geometry are dropped
        public bool doorProbes = true;           // probes out from both faces of every moving door panel
        public float doorOut = 0.45f;            // how far out from a panel's face (m)
        public float tooClose = 0.35f;           // a door probe this near one already placed isn't added
        public bool includeInactive = false;
    }

    public class Result
    {
        public readonly List<Vector3> positions = new List<Vector3>();
        public int columns, floors, indoorFloors, openFloors, skippedInside, skippedTooLow, skippedTouching;
        public int doors, doorProbes;
        public Bounds bounds;
        public int colliders;
    }

    Settings settings = new Settings();
    Result preview;
    Vector2 scroll;

    static void Open()
    {
        var w = GetWindow<GillaLightProbePlacer>("Light Probes");
        w.minSize = new Vector2(380, 420);
    }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox("Places light probes over every floor of the loaded scene(s), using the static solid colliders. " +
                                "It only places them: bake with Bakery afterwards. Running it again replaces the previous '" + RootName + "'.", MessageType.Info);

        EditorGUILayout.LabelField("Spacing", EditorStyles.boldLabel);
        settings.spacing = EditorGUILayout.Slider(new GUIContent("Indoor spacing (m)", "Distance between probe columns. Smaller = more detail and more probes."), settings.spacing, 1f, 8f);
        settings.openAirSpacingMultiplier = EditorGUILayout.IntSlider(new GUIContent("Open-air spacing x", "Open areas (no ceiling) use this many times the indoor spacing."), settings.openAirSpacingMultiplier, 1, 4);

        EditorGUILayout.LabelField("Height", EditorStyles.boldLabel);
        settings.firstHeight = EditorGUILayout.Slider("First probe above floor (m)", settings.firstHeight, 0.2f, 1.5f);
        settings.layerStep = EditorGUILayout.Slider("Layer step (m)", settings.layerStep, 1f, 5f);
        settings.maxHeightAboveFloor = EditorGUILayout.Slider("Max height above floor (m)", settings.maxHeightAboveFloor, 2f, 20f);
        settings.openAirLayers = EditorGUILayout.IntSlider("Layers in open air", settings.openAirLayers, 1, 6);

        EditorGUILayout.LabelField("Filtering", EditorStyles.boldLabel);
        settings.minClearance = EditorGUILayout.Slider(new GUIContent("Min gap height (m)", "Skip gaps lower than this, e.g. under tables and beds."), settings.minClearance, 0.3f, 2.5f);
        settings.wallClearance = EditorGUILayout.Slider(new GUIContent("Keep away from geometry (m)", "Probes this close to a surface are dropped so they don't bake dark."), settings.wallClearance, 0.05f, 0.5f);
        settings.includeInactive = EditorGUILayout.Toggle("Include inactive colliders", settings.includeInactive);

        EditorGUILayout.Space();
        if (GUILayout.Button("Preview Count", GUILayout.Height(26))) preview = Compute(settings);
        if (preview != null)
        {
            EditorGUILayout.LabelField("Probes", preview.positions.Count.ToString("N0"));
            EditorGUILayout.LabelField("Floors found", preview.floors.ToString("N0") + "  (" + preview.indoorFloors.ToString("N0") + " indoor, " + preview.openFloors.ToString("N0") + " open air)");
            EditorGUILayout.LabelField("Skipped", preview.skippedInside + " inside geometry, " + preview.skippedTooLow + " gaps too low, " + preview.skippedTouching + " touching geometry");
            EditorGUILayout.LabelField("From colliders", preview.colliders.ToString("N0") + " static, area " + preview.bounds.size.x.ToString("0") + " x " + preview.bounds.size.z.ToString("0") + " m");
            if (preview.positions.Count > 40000)
                EditorGUILayout.HelpBox("That's a lot of probes for Quest (memory and bake time). Consider a larger spacing.", MessageType.Warning);
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("Place Probes", GUILayout.Height(34)))
        {
            Result r = Compute(settings);
            int groups = Apply(r);
            preview = r;
            Debug.Log("[GillaProbes] Placed " + r.positions.Count + " light probes in " + groups + " groups under '" + RootName + "'. Save the scene, then bake light probes in Bakery.");
        }
        if (GUILayout.Button("Remove Placed Probes"))
        {
            int n = RemoveExisting();
            Debug.Log("[GillaProbes] Removed " + n + " '" + RootName + "' object(s).");
        }
        EditorGUILayout.EndScrollView();
    }

    static IEnumerable<Scene> LoadedScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.isLoaded) yield return s;
        }
    }

    public static Result Compute(Settings s)
    {
        var result = new Result();
        Physics.SyncTransforms();

        var statics = new HashSet<Collider>();
        int mask = 0;
        bool any = false;
        Bounds bounds = default;
        foreach (Scene scene in LoadedScenes())
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Collider c in root.GetComponentsInChildren<Collider>(s.includeInactive))
                {
                    if (c.isTrigger || !c.enabled) continue;
                    if (!s.includeInactive && !c.gameObject.activeInHierarchy) continue;
                    if (GameObjectUtility.GetStaticEditorFlags(c.gameObject) == 0) continue;   // moving things don't shape the probe layout
                    if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;
                    if (root.name == RootName) continue;
                    statics.Add(c);
                    mask |= 1 << c.gameObject.layer;
                    if (!any) { bounds = c.bounds; any = true; } else bounds.Encapsulate(c.bounds);
                }
        result.colliders = statics.Count;
        result.bounds = bounds;
        if (!any) return result;

        bool oldBackfaces = Physics.queriesHitBackfaces;
        try
        {
            float top = bounds.max.y + 1f;
            float rayLength = bounds.size.y + 2f;
            int nx = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / s.spacing));
            int nz = Mathf.Max(1, Mathf.CeilToInt(bounds.size.z / s.spacing));
            int mul = Mathf.Max(1, s.openAirSpacingMultiplier);
            for (int ix = 0; ix < nx; ix++)
            {
                if (ix % 20 == 0 && EditorUtility.DisplayCancelableProgressBar("Placing light probes", "Column " + ix + " / " + nx, ix / (float)nx))
                    break;
                for (int iz = 0; iz < nz; iz++)
                {
                    float x = bounds.min.x + (ix + 0.5f) * s.spacing;
                    float z = bounds.min.z + (iz + 0.5f) * s.spacing;
                    result.columns++;

                    Physics.queriesHitBackfaces = false;
                    RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, top, z), Vector3.down, rayLength, mask, QueryTriggerInteraction.Ignore);
                    if (hits.Length == 0) continue;
                    Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                    float lastFloorY = float.PositiveInfinity;
                    foreach (RaycastHit h in hits)
                    {
                        if (!statics.Contains(h.collider) || h.normal.y < s.minFloorSlope) continue;
                        float floorY = h.point.y;
                        if (lastFloorY - floorY < 0.3f) continue;   // overlapping colliders at the same floor
                        lastFloorY = floorY;

                        // Clearance up to the ceiling. With backfaces on, hitting the INSIDE of something
                        // first means this "floor" is enclosed (e.g. the floor under a closed prop).
                        Physics.queriesHitBackfaces = true;
                        Vector3 start = new Vector3(x, floorY + 0.05f, z);
                        bool hitBack;
                        float clearance = NearestStaticHit(start, Vector3.up, s.openAirClearance, mask, statics, out hitBack);
                        if (hitBack) { result.skippedInside++; continue; }
                        bool open = clearance >= s.openAirClearance;
                        if (!open && clearance < s.minClearance) { result.skippedTooLow++; continue; }
                        if (open && (ix % mul != 0 || iz % mul != 0)) continue;

                        result.floors++;
                        if (open) result.openFloors++; else result.indoorFloors++;

                        float limit = open ? Mathf.Min(s.maxHeightAboveFloor, s.firstHeight + (s.openAirLayers - 1) * s.layerStep)
                                           : Mathf.Min(s.maxHeightAboveFloor, clearance - 0.3f);
                        var heights = new List<float>();
                        if (limit < s.firstHeight) heights.Add(Mathf.Max(0.15f, clearance * 0.5f));
                        else for (float y = s.firstHeight; y <= limit + 1e-3f; y += s.layerStep) heights.Add(y);
                        // Tall rooms: add one probe just under the ceiling so high climbing spots are covered.
                        if (!open && clearance - 0.3f <= s.maxHeightAboveFloor && heights.Count > 0 && clearance - 0.4f - heights[heights.Count - 1] > s.layerStep * 0.6f)
                            heights.Add(clearance - 0.4f);

                        foreach (float hgt in heights)
                        {
                            Vector3 p = new Vector3(x, floorY + hgt, z);
                            if (Touching(p, s.wallClearance, mask, statics)) { result.skippedTouching++; continue; }
                            if (Inside(p, mask, statics)) { result.skippedInside++; continue; }
                            result.positions.Add(p);
                        }
                    }
                }
            }
        }
        finally
        {
            Physics.queriesHitBackfaces = oldBackfaces;
            EditorUtility.ClearProgressBar();
        }
        if (s.doorProbes)
        {
            Physics.queriesHitBackfaces = true;
            try { AddDoorProbes(s, result, mask, statics); }
            finally { Physics.queriesHitBackfaces = oldBackfaces; }
        }
        return result;
    }

    // Every door's moving panel (the non-static renderers under a behaviour whose name has "Door" in it:
    // GillaDoor's panel, GillaProximityDoor...): probes out from both of its faces, low, middle and high, so
    // a door is lit on each face by the side it faces instead of by whatever the grid had nearest.
    static void AddDoorProbes(Settings s, Result result, int mask, HashSet<Collider> statics)
    {
        var near = new Dictionary<Vector3Int, List<Vector3>>();
        float cell = Mathf.Max(0.5f, s.tooClose * 2f);
        foreach (Vector3 p in result.positions) Keep(near, p, cell);
        var seen = new HashSet<Renderer>();
        foreach (Scene scene in LoadedScenes())
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(s.includeInactive))
                {
                    if (mb == null || mb.GetType().Name.IndexOf("Door", StringComparison.Ordinal) < 0) continue;
                    if (!s.includeInactive && !mb.gameObject.activeInHierarchy) continue;
                    bool any = false;
                    Bounds b = default;
                    // GillaDoor names its moving panel; others: whatever under it isn't static (the frame is)
                    var panelField = mb.GetType().GetField("panel", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    Transform panel = panelField != null ? panelField.GetValue(mb) as Transform : null;
                    Transform under = panel != null ? panel : mb.transform;
                    foreach (Renderer r in under.GetComponentsInChildren<Renderer>(s.includeInactive))
                    {
                        if (r == null || !(r is MeshRenderer) || seen.Contains(r)) continue;
                        if (panel == null && GameObjectUtility.GetStaticEditorFlags(r.gameObject) != 0) continue;
                        seen.Add(r);
                        if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                    }
                    if (!any || b.size.y < 1f) continue;
                    result.doors++;
                    // the panel's thin way: the shorter of its two flat sides
                    Vector3 across = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
                    float half = Mathf.Min(b.extents.x, b.extents.z);
                    float floor = b.min.y;
                    float[] heights = { 0.5f, Mathf.Min(1.5f, b.size.y * 0.55f), b.size.y - 0.35f };
                    foreach (float side in new[] { -1f, 1f })
                        foreach (float h in heights)
                        {
                            if (h < 0.3f) continue;
                            Vector3 p = new Vector3(b.center.x, floor + h, b.center.z) + across * side * (half + s.doorOut);
                            if (Crowded(near, p, cell, s.tooClose)) continue;
                            if (Touching(p, s.wallClearance, mask, statics)) continue;
                            if (Inside(p, mask, statics)) continue;
                            result.positions.Add(p);
                            Keep(near, p, cell);
                            result.doorProbes++;
                        }
                }
    }

    static void Keep(Dictionary<Vector3Int, List<Vector3>> cells, Vector3 p, float cell)
    {
        Vector3Int k = Vector3Int.FloorToInt(p / cell);
        if (!cells.TryGetValue(k, out List<Vector3> l)) cells[k] = l = new List<Vector3>();
        l.Add(p);
    }

    static bool Crowded(Dictionary<Vector3Int, List<Vector3>> cells, Vector3 p, float cell, float within)
    {
        Vector3Int k = Vector3Int.FloorToInt(p / cell);
        float w2 = within * within;
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                    if (cells.TryGetValue(k + new Vector3Int(x, y, z), out List<Vector3> l))
                        foreach (Vector3 q in l) if ((q - p).sqrMagnitude < w2) return true;
        return false;
    }

    // Distance to the nearest static hit along a ray (maxDistance if none). backface = that hit was the inside of a surface.
    static float NearestStaticHit(Vector3 origin, Vector3 dir, float maxDistance, int mask, HashSet<Collider> statics, out bool backface)
    {
        backface = false;
        float best = maxDistance;
        foreach (RaycastHit h in Physics.RaycastAll(origin, dir, maxDistance, mask, QueryTriggerInteraction.Ignore))
        {
            if (!statics.Contains(h.collider) || h.distance >= best) continue;
            best = h.distance;
            backface = Vector3.Dot(h.normal, dir) > 0f;
        }
        return best;
    }

    static readonly Collider[] overlapBuffer = new Collider[64];

    static bool Touching(Vector3 p, float radius, int mask, HashSet<Collider> statics)
    {
        int n = Physics.OverlapSphereNonAlloc(p, radius, overlapBuffer, mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (statics.Contains(overlapBuffer[i])) return true;
        return false;
    }

    static readonly Vector3[] insideDirs = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up, Vector3.down };

    // Inside a closed mesh: most directions hit the inside (back) of a surface first.
    static bool Inside(Vector3 p, int mask, HashSet<Collider> statics)
    {
        int back = 0, hit = 0;
        foreach (Vector3 d in insideDirs)
        {
            bool isBack;
            float dist = NearestStaticHit(p, d, 60f, mask, statics, out isBack);
            if (dist < 60f) { hit++; if (isBack) back++; }
        }
        return back >= 3 && back * 2 > hit;
    }

    public static int Apply(Result r)
    {
        RemoveExisting();
        Scene scene = SceneManager.GetActiveScene();
        var root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Place light probes");

        const float chunk = 64f;   // probes are grouped per 64 m square so each group stays editable
        var chunks = new Dictionary<Vector2Int, List<Vector3>>();
        foreach (Vector3 p in r.positions)
        {
            var key = new Vector2Int(Mathf.FloorToInt(p.x / chunk), Mathf.FloorToInt(p.z / chunk));
            if (!chunks.TryGetValue(key, out List<Vector3> list)) chunks[key] = list = new List<Vector3>();
            list.Add(p);
        }
        foreach (var kv in chunks.OrderBy(k => k.Key.x).ThenBy(k => k.Key.y))
        {
            var go = new GameObject("Probes " + kv.Key.x + "," + kv.Key.y);
            go.transform.SetParent(root.transform, false);
            var group = go.AddComponent<LightProbeGroup>();
            group.probePositions = kv.Value.ToArray();   // root and chunks sit at the origin, so local = world
        }
        EditorSceneManager.MarkSceneDirty(scene);
        return chunks.Count;
    }

    public static int RemoveExisting()
    {
        int n = 0;
        foreach (Scene scene in LoadedScenes())
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == RootName) { Undo.DestroyObjectImmediate(root); EditorSceneManager.MarkSceneDirty(scene); n++; }
        return n;
    }
}
