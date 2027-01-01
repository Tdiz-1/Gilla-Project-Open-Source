// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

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
// Keeping away from lights (Christmas update): lamps, ceiling panels and ceilings have no colliders,
// so the collider tests above never saw them, and the grid's columns land on the same odd metres as
// the lamps. A probe a few centimetres from a Bakery point light (1/d^2 falloff down to 1 cm) bakes
// hundreds of times brighter than the room and lights every moving thing near it like a flash; a
// probe up in a ceiling (rooms whose ceiling has no collider count as open air) bakes black. So now
// (LightExclusion, below):
//  - a probe nearer than ~1 m to an enabled Bakery point light (0.6 m for lights with a falloff min
//    size of 0.4 m or more), or 0.8 m to a Bakery area light's rectangle, is moved straight down out
//    of that distance when the light is above it, otherwise dropped;
//  - a probe 0.05-0.75 m above the plane of the nearest ceiling light (within 4 m across; downward
//    area lights and the Backrooms' "CeilingPointLight"s) whose own floor is below that ceiling, and
//    with no ceiling light of its storey above it, is in the ceiling: dropped;
//  - a probe inside a lamp (a small renderer named ...Lamp/Bulb, or a small baked-emissive one,
//    with no collider of its own) is dropped.
// GillaBackroomsLighting.ApplyProbeFixes runs the same rules over the probes already placed.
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

    // The Backrooms' ceiling lights made by GillaBackroomsLighting.ApplyBackroomsLights: a Bakery point light
    // this far under the middle of its ceiling panel. They mark the ceiling for the "in the ceiling" rule.
    public const string CeilingLightName = "CeilingPointLight";
    public const float CeilingLightDrop = 0.1f;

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
        public bool avoidLights = true;          // keep probes out of lights' hot spots, lamps and ceilings (see top)
        public float pointLightClearance = 1.0f; // m from a Bakery point light (less its falloff min size, at least 0.6)
        public float areaLightClearance = 0.8f;  // m from a Bakery area light's rectangle
    }

    public class Result
    {
        public readonly List<Vector3> positions = new List<Vector3>();
        public int columns, floors, indoorFloors, openFloors, skippedInside, skippedTooLow, skippedTouching;
        public int doors, doorProbes;
        public int skippedNearLight, movedFromLight, skippedInCeiling, skippedInLamp;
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
        settings.avoidLights = EditorGUILayout.Toggle(new GUIContent("Keep away from lights", "Probes too near a Bakery light are moved down or dropped (they'd bake far too bright); probes up in a ceiling or inside a lamp are dropped."), settings.avoidLights);
        if (settings.avoidLights)
        {
            settings.pointLightClearance = EditorGUILayout.Slider(new GUIContent("  From point lights (m)", "Less the light's falloff min size, at least 0.6 m."), settings.pointLightClearance, 0.6f, 2f);
            settings.areaLightClearance = EditorGUILayout.Slider(new GUIContent("  From area lights (m)", "From the light's rectangle."), settings.areaLightClearance, 0.3f, 2f);
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("Preview Count", GUILayout.Height(26))) preview = Compute(settings);
        if (preview != null)
        {
            EditorGUILayout.LabelField("Probes", preview.positions.Count.ToString("N0"));
            EditorGUILayout.LabelField("Floors found", preview.floors.ToString("N0") + "  (" + preview.indoorFloors.ToString("N0") + " indoor, " + preview.openFloors.ToString("N0") + " open air)");
            EditorGUILayout.LabelField("Skipped", preview.skippedInside + " inside geometry, " + preview.skippedTooLow + " gaps too low, " + preview.skippedTouching + " touching geometry");
            if (settings.avoidLights)
                EditorGUILayout.LabelField("Lights", preview.movedFromLight + " moved down from a light, " + preview.skippedNearLight + " dropped near a light, " +
                                                     preview.skippedInCeiling + " in a ceiling, " + preview.skippedInLamp + " in a lamp");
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
            Debug.Log("[GillaProbes] Placed " + r.positions.Count + " light probes in " + groups + " groups under '" + RootName + "'. " +
                      (settings.avoidLights ? "Near lights: " + r.movedFromLight + " moved down, " + r.skippedNearLight + " dropped; " + r.skippedInCeiling + " in a ceiling and " + r.skippedInLamp + " in a lamp dropped. " : "") +
                      "Save the scene, then bake light probes in Bakery.");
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

    // The static solid colliders of the loaded scenes (what the probes are placed against), the layers they're
    // on and their bounds.
    public static HashSet<Collider> StaticColliders(bool includeInactive, out int mask, out Bounds bounds)
    {
        var statics = new HashSet<Collider>();
        mask = 0;
        bool any = false;
        bounds = default;
        foreach (Scene scene in LoadedScenes())
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Collider c in root.GetComponentsInChildren<Collider>(includeInactive))
                {
                    if (c.isTrigger || !c.enabled) continue;
                    if (!includeInactive && !c.gameObject.activeInHierarchy) continue;
                    if (GameObjectUtility.GetStaticEditorFlags(c.gameObject) == 0) continue;   // moving things don't shape the probe layout
                    if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;
                    if (root.name == RootName) continue;
                    statics.Add(c);
                    mask |= 1 << c.gameObject.layer;
                    if (!any) { bounds = c.bounds; any = true; } else bounds.Encapsulate(c.bounds);
                }
        return statics;
    }

    public static Result Compute(Settings s)
    {
        var result = new Result();
        Physics.SyncTransforms();

        int mask;
        Bounds bounds;
        HashSet<Collider> statics = StaticColliders(s.includeInactive, out mask, out bounds);
        result.colliders = statics.Count;
        result.bounds = bounds;
        if (statics.Count == 0) return result;
        LightExclusion avoid = s.avoidLights ? LightExclusion.Build(s.pointLightClearance, s.areaLightClearance) : null;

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

                        float lastKeptY = float.NegativeInfinity;
                        foreach (float hgt in heights)
                        {
                            Vector3 p = new Vector3(x, floorY + hgt, z);
                            if (avoid != null)
                            {
                                Vector3 moved;
                                LightExclusion.Reason why;
                                string detail;
                                LightExclusion.Verdict v = avoid.Resolve(p, floorY, out moved, out why, out detail);
                                if (v == LightExclusion.Verdict.Drop) { Count(result, why); continue; }
                                if (v == LightExclusion.Verdict.Move)
                                {
                                    // moved down onto (or next to) the probe below it: that one covers the spot
                                    if (moved.y - lastKeptY < s.layerStep * 0.4f) { result.skippedNearLight++; continue; }
                                    p = moved;
                                    result.movedFromLight++;
                                }
                            }
                            if (Touching(p, s.wallClearance, mask, statics)) { result.skippedTouching++; continue; }
                            if (Inside(p, mask, statics)) { result.skippedInside++; continue; }
                            result.positions.Add(p);
                            lastKeptY = p.y;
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
            try { AddDoorProbes(s, result, mask, statics, avoid); }
            finally { Physics.queriesHitBackfaces = oldBackfaces; }
        }
        return result;
    }

    static void Count(Result r, LightExclusion.Reason why)
    {
        if (why == LightExclusion.Reason.Ceiling) r.skippedInCeiling++;
        else if (why == LightExclusion.Reason.Lamp) r.skippedInLamp++;
        else r.skippedNearLight++;
    }

    // Every door's moving panel (the non-static renderers under a behaviour whose name has "Door" in it:
    // GillaDoor's panel, GillaProximityDoor...): probes out from both of its faces, low, middle and high, so
    // a door is lit on each face by the side it faces instead of by whatever the grid had nearest.
    static void AddDoorProbes(Settings s, Result result, int mask, HashSet<Collider> statics, LightExclusion avoid)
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
                            if (avoid != null)
                            {
                                Vector3 moved;
                                LightExclusion.Reason why;
                                string detail;
                                LightExclusion.Verdict v = avoid.Resolve(p, floor, out moved, out why, out detail);
                                if (v == LightExclusion.Verdict.Drop) { Count(result, why); continue; }
                                if (v == LightExclusion.Verdict.Move) { p = moved; result.movedFromLight++; }
                            }
                            if (Crowded(near, p, cell, s.tooClose)) continue;
                            if (Touching(p, s.wallClearance, mask, statics)) continue;
                            if (Inside(p, mask, statics)) continue;
                            result.positions.Add(p);
                            Keep(near, p, cell);
                            result.doorProbes++;
                        }
                }
    }

    public static void Keep(Dictionary<Vector3Int, List<Vector3>> cells, Vector3 p, float cell)
    {
        Vector3Int k = Vector3Int.FloorToInt(p / cell);
        if (!cells.TryGetValue(k, out List<Vector3> l)) cells[k] = l = new List<Vector3>();
        l.Add(p);
    }

    public static bool Crowded(Dictionary<Vector3Int, List<Vector3>> cells, Vector3 p, float cell, float within)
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

    public static bool Touching(Vector3 p, float radius, int mask, HashSet<Collider> statics)
    {
        int n = Physics.OverlapSphereNonAlloc(p, radius, overlapBuffer, mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (statics.Contains(overlapBuffer[i])) return true;
        return false;
    }

    static readonly Vector3[] insideDirs = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up, Vector3.down };

    // Inside a closed mesh: most directions hit the inside (back) of a surface first.
    public static bool Inside(Vector3 p, int mask, HashSet<Collider> statics)
    {
        bool old = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        try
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
        finally { Physics.queriesHitBackfaces = old; }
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

    // Where probes mustn't go because of the lights (see the top of the file). Built once from the loaded
    // scenes' enabled, active Bakery lights, ceiling lights and lamps; Resolve says what to do with one probe.
    public sealed class LightExclusion
    {
        public enum Verdict { Keep, Move, Drop }
        public enum Reason { None, Light, Ceiling, Lamp }

        public const float CeilingSearch = 4f;     // m (across) to the ceiling light whose plane is used
        public const float CeilingAbove = 0.05f;   // a probe more than this above that plane...
        public const float CeilingWindow = 0.75f;  // ...and no more than this is in the ceiling
        public const float Storey = 3f;            // ceiling lights further above / below than this are another storey's
        public const float LampMaxSize = 2f;       // largest side of a lamp's bounds (m)
        public const float LampMargin = 0.1f;      // m around a lamp's bounds
        public const float MinAboveFloor = 0.2f;   // a probe moved down stays this far above its floor
        public const float MaxMove = 1.5f;         // and moves no further than this

        struct Emitter
        {
            public bool rect;
            public Vector3 c, ax, ay;              // centre; rect: half-size axes (world)
            public float hx, hy;                   // rect half sizes along ax, ay
            public Bounds box;                     // light meshes without an area light: their bounds
            public bool useBox;
            public float clear;                    // keep-out distance (m)
            public float lowestY;                  // lowest point of the emitter
            public string name;
        }

        struct Marker { public Vector3 p; public float planeY; public string name; }

        readonly List<Emitter> emitters = new List<Emitter>();
        readonly List<Marker> markers = new List<Marker>();
        readonly List<Bounds> lamps = new List<Bounds>();
        readonly List<string> lampNames = new List<string>();
        const float Cell = 2f;
        readonly Dictionary<Vector3Int, List<int>> emitterCells = new Dictionary<Vector3Int, List<int>>();
        readonly Dictionary<Vector3Int, List<int>> lampCells = new Dictionary<Vector3Int, List<int>>();
        readonly Dictionary<Vector2Int, List<int>> markerCells = new Dictionary<Vector2Int, List<int>>();

        public int PointLights { get; private set; }
        public int AreaLights { get; private set; }
        public int CeilingLights { get { return markers.Count; } }
        public int Lamps { get { return lamps.Count; } }

        public static string PathOf(Transform t)
        {
            string s = t != null ? t.name : "";
            for (Transform p = t != null ? t.parent : null; p != null; p = p.parent) s = p.name + "/" + s;
            return s;
        }

        static bool InLoadedScene(Component c)
        {
            return c != null && c.gameObject.scene.IsValid() && c.gameObject.scene.isLoaded && !EditorUtility.IsPersistent(c);
        }

        static int Order(Vector3 a, string an, Vector3 b, string bn)
        {
            int c = a.x.CompareTo(b.x);
            if (c == 0) c = a.y.CompareTo(b.y);
            if (c == 0) c = a.z.CompareTo(b.z);
            if (c == 0) c = string.CompareOrdinal(an, bn);
            return c;
        }

        // Every light and lamp is gathered first and sorted by place, so the result never depends on the order
        // Unity hands the objects over in.
        public static LightExclusion Build(float pointClearance, float areaClearance)
        {
            var x = new LightExclusion();
            var em = new List<Emitter>();
            var mk = new List<Marker>();
            var lp = new List<KeyValuePair<Bounds, string>>();

            foreach (BakeryPointLight b in Resources.FindObjectsOfTypeAll<BakeryPointLight>())
            {
                if (!InLoadedScene(b) || !b.enabled || !b.gameObject.activeInHierarchy || b.intensity <= 0f) continue;
                var e = new Emitter
                {
                    c = b.transform.position,
                    clear = Mathf.Max(0.6f, pointClearance - Mathf.Max(0f, b.falloffMinRadius)),
                    name = PathOf(b.transform),
                };
                e.lowestY = e.c.y;
                em.Add(e);
                x.PointLights++;
                if (b.gameObject.name == CeilingLightName)
                    mk.Add(new Marker { p = b.transform.position, planeY = b.transform.position.y + CeilingLightDrop, name = e.name });
            }

            foreach (BakeryLightMesh m in Resources.FindObjectsOfTypeAll<BakeryLightMesh>())
            {
                if (!InLoadedScene(m) || !m.gameObject.activeInHierarchy || m.intensity <= 0f) continue;   // (it can't be switched off: it switches itself back on)
                Light l = m.GetComponent<Light>();
                var e = new Emitter { clear = areaClearance, name = PathOf(m.transform) };
                Transform t = m.transform;
                if (l != null && (l.type == LightType.Rectangle || l.type == LightType.Disc))
                {
                    Vector3 s = t.lossyScale;
                    Vector2 size = l.areaSize;
                    if (l.type == LightType.Disc) size = new Vector2(size.x * 2f, size.x * 2f);   // a disc's areaSize.x is its radius
                    e.rect = true;
                    e.c = t.position;
                    e.ax = t.right;
                    e.ay = t.up;
                    e.hx = Mathf.Abs(size.x * s.x) * 0.5f;
                    e.hy = Mathf.Abs(size.y * s.y) * 0.5f;
                    e.lowestY = e.c.y - Mathf.Abs(e.ax.y) * e.hx - Mathf.Abs(e.ay.y) * e.hy;
                    if (t.forward.y < -0.7f) mk.Add(new Marker { p = t.position, planeY = t.position.y, name = e.name });   // a ceiling light
                }
                else
                {
                    Renderer r = m.GetComponent<Renderer>();
                    if (r == null) continue;
                    e.useBox = true;
                    e.box = r.bounds;
                    e.c = e.box.center;
                    e.lowestY = e.box.min.y;
                }
                em.Add(e);
                x.AreaLights++;
            }

            // Unity area lights with no Bakery light on them (not baked by Bakery, but still a ceiling fixture)
            foreach (Light l in Resources.FindObjectsOfTypeAll<Light>())
            {
                if (!InLoadedScene(l) || !l.gameObject.activeInHierarchy) continue;
                if (l.type != LightType.Rectangle && l.type != LightType.Disc) continue;
                if (l.GetComponent<BakeryLightMesh>() != null) continue;
                if (l.transform.forward.y < -0.7f) mk.Add(new Marker { p = l.transform.position, planeY = l.transform.position.y, name = PathOf(l.transform) });
            }

            // Lamps with no collider: small renderers named ...Lamp/Bulb, or small ones that glow into the bake
            foreach (MeshRenderer r in Resources.FindObjectsOfTypeAll<MeshRenderer>())
            {
                if (!InLoadedScene(r) || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Bounds b = r.bounds;
                if (Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) > LampMaxSize) continue;
                if (r.GetComponent<Collider>() != null) continue;
                if (!IsLamp(r)) continue;
                b.Expand(LampMargin * 2f);
                lp.Add(new KeyValuePair<Bounds, string>(b, PathOf(r.transform)));
            }

            em.Sort((a, b) => Order(a.c, a.name, b.c, b.name));
            mk.Sort((a, b) => Order(a.p, a.name, b.p, b.name));
            lp.Sort((a, b) => Order(a.Key.center, a.Value, b.Key.center, b.Value));
            foreach (Emitter e in em) x.Add(e);
            foreach (Marker m in mk) x.AddMarker(m.p, m.planeY, m.name);
            foreach (var kv in lp)
            {
                x.lamps.Add(kv.Key);
                x.lampNames.Add(kv.Value);
                int li = x.lamps.Count - 1;
                foreach (Vector3Int k in CellsOf(kv.Key.min, kv.Key.max)) Add(x.lampCells, k, li);
            }
            return x;
        }

        static bool IsLamp(Renderer r)
        {
            string n = r.gameObject.name;
            if (n.IndexOf("Halo", StringComparison.OrdinalIgnoreCase) >= 0) return false;   // the see-through glow round a lamp
            if (n.IndexOf("Lamp", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Bulb", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            Transform p = r.transform.parent;
            if (p != null && (p.name.IndexOf("Lamp", StringComparison.OrdinalIgnoreCase) >= 0 || p.name.IndexOf("Bulb", StringComparison.OrdinalIgnoreCase) >= 0) &&
                p.name.IndexOf("Lamps", StringComparison.OrdinalIgnoreCase) < 0) return true;  // a lamp's parts, not a "...Lamps" folder
            if ((GameObjectUtility.GetStaticEditorFlags(r.gameObject) & StaticEditorFlags.ContributeGI) == 0) return false;
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null) continue;
                if ((m.globalIlluminationFlags & MaterialGlobalIlluminationFlags.BakedEmissive) != 0 && m.IsKeywordEnabled("_EMISSION")) return true;
            }
            return false;
        }

        void Add(Emitter e)
        {
            emitters.Add(e);
            int i = emitters.Count - 1;
            Vector3 lo, hi;
            if (e.useBox) { lo = e.box.min; hi = e.box.max; }
            else if (e.rect)
            {
                Vector3 ext = new Vector3(Mathf.Abs(e.ax.x) * e.hx + Mathf.Abs(e.ay.x) * e.hy,
                                          Mathf.Abs(e.ax.y) * e.hx + Mathf.Abs(e.ay.y) * e.hy,
                                          Mathf.Abs(e.ax.z) * e.hx + Mathf.Abs(e.ay.z) * e.hy);
                lo = e.c - ext; hi = e.c + ext;
            }
            else { lo = hi = e.c; }
            Vector3 m = Vector3.one * e.clear;
            foreach (Vector3Int k in CellsOf(lo - m, hi + m)) Add(emitterCells, k, i);
        }

        void AddMarker(Vector3 p, float planeY, string name)
        {
            markers.Add(new Marker { p = p, planeY = planeY, name = name });
            Vector2Int k = new Vector2Int(Mathf.FloorToInt(p.x / CeilingSearch), Mathf.FloorToInt(p.z / CeilingSearch));
            if (!markerCells.TryGetValue(k, out List<int> l)) markerCells[k] = l = new List<int>();
            l.Add(markers.Count - 1);
        }

        static IEnumerable<Vector3Int> CellsOf(Vector3 lo, Vector3 hi)
        {
            Vector3Int a = Vector3Int.FloorToInt(lo / Cell), b = Vector3Int.FloorToInt(hi / Cell);
            for (int x = a.x; x <= b.x; x++)
                for (int y = a.y; y <= b.y; y++)
                    for (int z = a.z; z <= b.z; z++)
                        yield return new Vector3Int(x, y, z);
        }

        static void Add(Dictionary<Vector3Int, List<int>> cells, Vector3Int k, int i)
        {
            if (!cells.TryGetValue(k, out List<int> l)) cells[k] = l = new List<int>();
            l.Add(i);
        }

        static float Distance(ref Emitter e, Vector3 p)
        {
            if (e.useBox) return Mathf.Sqrt(e.box.SqrDistance(p));
            if (!e.rect) return Vector3.Distance(p, e.c);
            Vector3 d = p - e.c;
            float u = Mathf.Clamp(Vector3.Dot(d, e.ax), -e.hx, e.hx);
            float v = Mathf.Clamp(Vector3.Dot(d, e.ay), -e.hy, e.hy);
            return Vector3.Distance(p, e.c + e.ax * u + e.ay * v);
        }

        // Too near a light: which (the nearest by how far inside its keep-out), and how low the probe would
        // have to go to clear every light it's too near (movable: all of them are above it).
        bool TooClose(Vector3 p, out float targetY, out bool movable, out string detail)
        {
            targetY = float.PositiveInfinity;
            movable = true;
            detail = null;
            if (!emitterCells.TryGetValue(Vector3Int.FloorToInt(p / Cell), out List<int> l)) return false;
            bool any = false;
            float worst = 0f;
            foreach (int i in l)
            {
                Emitter e = emitters[i];
                float d = Distance(ref e, p);
                if (d >= e.clear) continue;
                any = true;
                if (e.lowestY < p.y - 0.05f) movable = false;   // the light isn't above the probe
                targetY = Mathf.Min(targetY, e.lowestY - e.clear - 0.01f);
                if (e.clear - d > worst) { worst = e.clear - d; detail = e.name + " (" + d.ToString("0.00") + " m, keep " + e.clear.ToString("0.0#") + ")"; }
            }
            return any;
        }

        // Up in a ceiling: just above the plane of the nearest ceiling light (across, within 4 m, on this storey), with the
        // probe's own floor under that ceiling. A ceiling light of this storey above the probe means the room goes on up
        // there (a ramp, a step in the ceiling, a tall room next to a low one): then it's not in a ceiling.
        bool InCeiling(Vector3 p, float floorY, out string detail)
        {
            detail = null;
            if (markers.Count == 0) return false;
            Vector2Int k = new Vector2Int(Mathf.FloorToInt(p.x / CeilingSearch), Mathf.FloorToInt(p.z / CeilingSearch));
            int best = -1;
            float bestAcross = float.PositiveInfinity;
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    if (!markerCells.TryGetValue(new Vector2Int(k.x + x, k.y + z), out List<int> l)) continue;
                    foreach (int i in l)
                    {
                        Marker m = markers[i];
                        float across = new Vector2(p.x - m.p.x, p.z - m.p.z).magnitude;
                        if (across > CeilingSearch) continue;
                        float up = m.planeY - p.y;
                        if (Mathf.Abs(up) > Storey) continue;   // another storey's lights
                        if (up > CeilingAbove) return false;     // a ceiling light above it on this storey
                        if (across < bestAcross || (across == bestAcross && i < best)) { bestAcross = across; best = i; }
                    }
                }
            if (best < 0) return false;
            Marker c = markers[best];
            float dy = p.y - c.planeY;
            if (dy <= CeilingAbove || dy > CeilingWindow) return false;
            if (floorY >= c.planeY - 0.05f) return false;   // stands on a floor above that ceiling: another level
            detail = (dy).ToString("0.00") + " m above the ceiling of " + c.name;
            return true;
        }

        bool InLamp(Vector3 p, out string detail)
        {
            detail = null;
            if (!lampCells.TryGetValue(Vector3Int.FloorToInt(p / Cell), out List<int> l)) return false;
            foreach (int i in l)
                if (lamps[i].Contains(p)) { detail = lampNames[i]; return true; }
            return false;
        }

        // floorY: the floor the probe stands over (float.NegativeInfinity if unknown).
        public Verdict Resolve(Vector3 p, float floorY, out Vector3 moved, out Reason reason, out string detail)
        {
            moved = p;
            reason = Reason.None;
            if (InLamp(p, out detail)) { reason = Reason.Lamp; detail = "inside lamp " + detail; return Verdict.Drop; }
            if (InCeiling(p, floorY, out detail)) { reason = Reason.Ceiling; detail = "in the ceiling, " + detail; return Verdict.Drop; }
            float targetY;
            bool movable;
            if (!TooClose(p, out targetY, out movable, out detail)) { detail = null; return Verdict.Keep; }
            reason = Reason.Light;
            detail = "near light " + detail;
            if (!movable || float.IsInfinity(targetY)) return Verdict.Drop;
            Vector3 q = new Vector3(p.x, targetY, p.z);
            if (p.y - q.y > MaxMove || q.y < floorY + MinAboveFloor) return Verdict.Drop;
            string d2;
            float t2;
            bool m2;
            if (InLamp(q, out d2) || TooClose(q, out t2, out m2, out d2) || InCeiling(q, floorY, out d2)) return Verdict.Drop;
            moved = q;
            return Verdict.Move;
        }
    }
}
