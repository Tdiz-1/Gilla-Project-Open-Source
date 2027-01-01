// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Editor-only tool (Christmas update, not part of the game). Lighting fixes on the open scene (Main).
// Nothing here bakes, clears or rebakes lightmaps, and nothing touches ambient, exposure, the skybox or other
// global lighting. The two Apply jobs change only the scene and don't save it (save it yourself); both log
// every change to the console and to Temp/GillaBridge/xmas_*.txt, and running either again changes nothing.
//
// Gilla > Xmas > Lighting > 1. Backrooms: Point Lights (ApplyBackroomsLights)
//   In "Normal Backrooms" (Gilla_NewBase/Tunnels/Backrooms) and "Be The Monster Backrooms"
//   (Gilla_NewBase/ModeBackrooms) only: every ceiling area light (a Rectangle Light + BakeryLightMesh, named
//   "PointLight") is replaced by a point light just under its fixture: a "CeilingPointLight" next to it with a
//   Unity Point Light (Range 10, Baked, Soft shadows, switched off like every other Bakery-paired Unity light in
//   Main, so it can never light anything a second time in real time) and a matching Bakery Point Light (same
//   colour and intensity, cutoff 10, physical falloff). The area light's GameObject is switched off, not
//   deleted (its panel mesh is a different object and stays): 4. Revert brings it all back.
//   Intensity (1-5) by where the light is: each light's spot on the floor and four spots 1.5 m round it are
//   lit by every light in range that can see them (static colliders block), as if all were intensity 1; the
//   median light gets 2.5 and the others are scaled towards the same brightness
//   (2.5 x (median / theirs) ^ 0.7), so lights close together (Office, Corkscrew), low ceilings (Crawl) go
//   down, sparse and tall rooms (Showroom, House, Sunk) go up, never under 1 or over 5.
//   The point light's falloff min size is the fixture's own size (radius of a disc as big as the panel,
//   0.1-1 m): Bakery then lights things next to it as the panel would (1/(d^2+r^2)) instead of
//   burning a bright ring into the ceiling round each panel and into the walls next to it; from a metre
//   or two away it's the same as a bare point light.
//
// Gilla > Xmas > Lighting > 2. Light Probes: Fixes (ApplyProbeFixes)
//   - Sandbox: the Unity Light of a spot that's lit twice (an enabled Unity light drawn in real time on a
//     GameObject whose Bakery light is baked into the lightmaps and probes) is switched off. Main has none now:
//     its 10 Realtime Sandbox spots are marked baked by Bakery's storage when the scene loads (see below).
//   - Light probes already placed (GillaLightProbes) get the probe placer's new rules
//     (GillaLightProbePlacer.LightExclusion): moved down out of a light's hot spot or dropped; dropped when up in a
//     ceiling or inside a lamp. Run 1 first, so the rules see the Backrooms' new lights.
//   - Renderers: lit, probe-lit renderers with light probes off get Blend Probes; probe anchors far from
//     their renderer are cleared. (Main has none of either now; the check stays for what's added later.)
//   Then bake (Bakery: Render, or Render Light Probes) and run 3.
//
// Gilla > Xmas > Lighting > 3. Light Probes: Clamp L1 (after baking) (ClampProbeL1)
//   Bakery's L1 probes store a strongly one-sided light as an L1 as big as ~1.8 x L0; URP's
//   L0*0.282 + dot(L1,n)*0.326 then goes below zero on the far side, which URP shows as black. This scales
//   each probe's L1 (per colour) down to at most 0.8 of the point where the far side reaches zero, so the far
//   side keeps 20% of the probe's ambient. The average light of every probe (L0) is unchanged. Run it after
//   every probe bake (a bake writes new probes); it saves the scene's lighting data. Running it twice changes
//   nothing the second time.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class GillaBackroomsLighting
{
    // ---- Backrooms point lights
    public const float LightRange = 10f;          // Unity Light range = Bakery cutoff
    public const float MinIntensity = 1f;
    public const float MaxIntensity = 5f;
    public const float TypicalIntensity = 2.5f;   // the median light
    public const float Evenness = 0.7f;           // 0 = all 2.5, 1 = fully even floor light (direct light only)
    public const bool FixtureSizedFalloff = true; // false: falloff min size 0.01 like Main's other Bakery point lights
    const float SampleAcross = 1.5f;              // the four spots round a light's own spot
    const float SurfaceSearch = 12f;              // how far a light looks for the floor under it
    const float ReuseWithin = 0.25f;              // a CeilingPointLight this near where it belongs is that fixture's

    public static readonly string[] AreaRoots = { "Gilla_NewBase/Tunnels/Backrooms", "Gilla_NewBase/ModeBackrooms" };
    public static readonly string[] AreaNames = { "Normal Backrooms", "Be The Monster Backrooms" };

    // ---- probe fixes
    const string SandboxRoot = "Gilla_NewBase/SandboxMap";
    const float AnchorTooFar = 10f;               // a probe anchor this much further than the renderer's own size
    // Opaque shaders that take their light from light probes when not lightmapped (URP's lit ones, and the Gilla
    // ones whose vertex stage uses GillaCore's GILLA_TRANSFER_GI -> SampleSH). See-through effects (glass, water,
    // gore, splats, halos) are left out on purpose: their probes may well be off by design.
    static readonly HashSet<string> ProbeLitShaders = new HashSet<string>
    {
        "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Universal Render Pipeline/Complex Lit",
        "Universal Render Pipeline/Baked Lit", "Gilla/ApeFur", "Gilla/ApeWounded", "Gilla/MonsterWounded", "Gilla/RimLit",
        "Gilla/Rock", "Gilla/Ore", "Gilla/Gold", "Gilla/Statue", "Gilla/SkinScales", "Gilla/SkinSmoke", "Gilla/SkinVoid", "Gilla/PickWet",
    };

    // ---- L1 clamp
    public const float FarSideKeep = 0.2f;        // share of a probe's ambient its far side keeps at least
    const float ShL0 = 0.282095f;                 // URP evaluates SH as L0*0.282095 + dot(L1, n)*0.325735
    const float ShL1 = 0.325735f;

    const string Tag = "[GillaXmasLighting] ";
    const string UndoName = "Gilla Xmas lighting";

    [MenuItem("Gilla/Xmas/Lighting/1. Backrooms: Point Lights")]
    static void BackroomsMenu() { ApplyBackroomsLights(); }

    [MenuItem("Gilla/Xmas/Lighting/2. Light Probes: Fixes")]
    static void ProbesMenu() { ApplyProbeFixes(); }

    [MenuItem("Gilla/Xmas/Lighting/3. Light Probes: Clamp L1 (after baking)")]
    static void ClampMenu() { ClampProbeL1(); }

    [MenuItem("Gilla/Xmas/Lighting/4. Backrooms: Revert to Area Lights")]
    static void RevertMenu() { RevertBackroomsLights(); }

    // =====================================================================================================
    // 1. Backrooms
    // =====================================================================================================

    sealed class Fixture
    {
        public int area;
        public string section, path, key;
        public Transform old;
        public Light oldLight;
        public BakeryLightMesh oldMesh;
        public GameObject mine;                   // its CeilingPointLight, if made before
        public Vector3 pos, fwd, ax, ay;
        public float radius, size;
        public float h = float.PositiveInfinity;  // light to the surface under it
        public readonly List<Vector3> sp = new List<Vector3>();
        public readonly List<Vector3> sn = new List<Vector3>();
        public float E, intensity;
        public int seen;                          // lights that reach its spots
    }

    public static void ApplyBackroomsLights()
    {
        var log = new Log("xmas_backrooms_lights.txt", "ApplyBackroomsLights");
        try
        {
            if (BakeryBaking()) { log.Warn("Bakery is baking: cancel it first. Nothing changed."); return; }
            List<Fixture> fx = Collect(log);
            if (fx == null) return;
            if (fx.Count == 0) { log.Warn("No Backrooms area lights found to replace. Nothing changed."); return; }
            Measure(fx, log);
            ChooseIntensities(fx, log);

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            int group = Undo.GetCurrentGroup();
            int made = 0, updated = 0, same = 0, switchedOff = 0;
            var dirty = new HashSet<Scene>();
            foreach (Fixture f in fx)
            {
                string what;
                bool created = f.mine == null;
                bool changed = Build(f, out what);
                if (created) made++; else if (changed) updated++; else same++;
                if (f.old.gameObject.activeSelf)
                {
                    Undo.RecordObject(f.old.gameObject, UndoName);
                    f.old.gameObject.SetActive(false);
                    switchedOff++;
                    what += "; area light switched off";
                }
                if (created || changed || what.EndsWith("switched off", StringComparison.Ordinal))
                {
                    dirty.Add(f.old.gameObject.scene);
                    log.Line(AreaNames[f.area] + " | " + f.path + " " + V(f.old.position) + " " + f.size.ToString("0.00") + " m2 I" +
                             f.oldMesh.intensity.ToString("0.#") + " -> " + what);
                }
            }
            Undo.CollapseUndoOperations(group);
            foreach (Scene s in dirty) EditorSceneManager.MarkSceneDirty(s);

            log.Line("");
            log.Line("Made " + made + " CeilingPointLights, updated " + updated + ", " + same + " already right; switched off " + switchedOff + " area lights.");
            Summary(fx, log);
            log.Line("Not saved: save the scene, then bake with Bakery, then run 2 (probe fixes, if not run yet: then bake the probes) and 3 (L1 clamp).");
        }
        catch (Exception e) { log.Error(e.ToString()); }
        finally { log.Save(); }
    }

    static List<Fixture> Collect(Log log)
    {
        var fx = new List<Fixture>();
        bool anyRoot = false;
        for (int a = 0; a < AreaRoots.Length; a++)
        {
            Transform root = FindPath(AreaRoots[a]);
            if (root == null) { log.Warn(AreaNames[a] + ": '" + AreaRoots[a] + "' isn't in the open scene(s)."); continue; }
            anyRoot = true;
            if (!root.gameObject.activeInHierarchy)
                log.Warn(AreaNames[a] + " is switched off in the hierarchy: its colliders don't count, so the intensities would be guessed badly. Switch it on and run this again.");
            foreach (Light l in root.GetComponentsInChildren<Light>(true))
            {
                if (l.type != LightType.Rectangle && l.type != LightType.Disc) continue;
                var mesh = l.GetComponent<BakeryLightMesh>();
                string path = PathOf(l.transform);
                if (mesh == null) { log.Line(AreaNames[a] + " | " + path + ": area light with no BakeryLightMesh (Bakery doesn't bake it): left alone"); continue; }
                Transform t = l.transform;
                var f = new Fixture { area = a, old = t, oldLight = l, oldMesh = mesh, path = path };
                f.fwd = t.forward;
                f.ax = t.right;
                f.ay = t.up;
                f.pos = t.position + f.fwd * GillaLightProbePlacer.CeilingLightDrop;
                Vector3 s = t.lossyScale;
                float w = l.type == LightType.Disc ? l.areaSize.x * 2f * Mathf.Abs(s.x) : l.areaSize.x * Mathf.Abs(s.x);
                float d = l.type == LightType.Disc ? l.areaSize.x * 2f * Mathf.Abs(s.y) : l.areaSize.y * Mathf.Abs(s.y);
                f.size = l.type == LightType.Disc ? Mathf.PI * w * w * 0.25f : w * d;
                f.radius = FixtureSizedFalloff ? Mathf.Clamp(Mathf.Sqrt(f.size / Mathf.PI), 0.1f, 1f) : 0.01f;
                string rel = path.Length > AreaRoots[a].Length + 1 ? path.Substring(AreaRoots[a].Length + 1) : path;
                f.section = rel.Contains("/") ? rel.Substring(0, rel.IndexOf('/')) : "(top)";
                f.key = a + "|" + path + "|" + V(t.position);
                f.mine = FindMine(t, f.pos);
                if (!t.gameObject.activeSelf && f.mine == null)
                {
                    log.Line(AreaNames[a] + " | " + path + " " + V(t.position) + ": already switched off (not by this tool): left alone");
                    continue;
                }
                string extra = Extras(t);
                if (extra != null)
                {
                    log.Warn(AreaNames[a] + " | " + path + ": its GameObject also holds " + extra + ", so it isn't switched off or replaced: do this one by hand.");
                    continue;
                }
                fx.Add(f);
            }
        }
        if (!anyRoot) { log.Warn("Neither Backrooms is in the open scene(s): open Main first. Nothing changed."); return null; }
        fx.Sort((x, y) => string.CompareOrdinal(x.key, y.key));
        return fx;
    }

    // Anything on an area light's GameObject besides the light itself (switching it off would hide that too).
    static string Extras(Transform t)
    {
        if (t.childCount > 0) return t.childCount + " child object(s)";
        foreach (Component c in t.GetComponents<Component>())
        {
            if (c == null) return "a missing script";
            if (c is Transform || c is Light || c is BakeryLightMesh) continue;
            if (c.GetType().Name == "UniversalAdditionalLightData") continue;
            return c.GetType().Name;
        }
        return null;
    }

    static GameObject FindMine(Transform old, Vector3 expected)
    {
        Transform parent = old.parent;
        IEnumerable<Transform> siblings = parent != null
            ? parent.Cast<Transform>()
            : old.gameObject.scene.GetRootGameObjects().Select(g => g.transform);
        foreach (Transform c in siblings)
            if (c != old && c.name == GillaLightProbePlacer.CeilingLightName && c.GetComponent<BakeryPointLight>() != null &&
                (c.position - expected).sqrMagnitude < ReuseWithin * ReuseWithin)
                return c.gameObject;
        return null;
    }

    // Where each light's light lands: its own spot (straight out from the fixture) and up to four spots round it.
    static void Measure(List<Fixture> fx, Log log)
    {
        var phys = new Phys();
        try
        {
            foreach (Fixture f in fx)
            {
                RaycastHit hit;
                if (phys.Cast(f.pos, f.fwd, SurfaceSearch, out hit))
                {
                    f.h = hit.distance;
                    f.sp.Add(hit.point + hit.normal * 0.02f);
                    f.sn.Add(hit.normal);
                }
                foreach (Vector3 dir in new[] { f.ax, -f.ax, f.ay, -f.ay })
                {
                    float reach = SampleAcross;
                    if (phys.Cast(f.pos, dir, SampleAcross, out hit)) reach = hit.distance - 0.15f;   // a wall: stop short of it
                    if (reach < 0.3f) continue;
                    if (phys.Cast(f.pos + dir * reach, f.fwd, SurfaceSearch, out hit))
                    {
                        f.sp.Add(hit.point + hit.normal * 0.02f);
                        f.sn.Add(hit.normal);
                    }
                }
            }

            // how brightly the spots of each light are lit by all the lights, all at intensity 1
            const float cell = LightRange;
            var grid = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < fx.Count; i++)
            {
                Vector3Int k = Vector3Int.FloorToInt(fx[i].pos / cell);
                if (!grid.TryGetValue(k, out List<int> l)) grid[k] = l = new List<int>();
                l.Add(i);
            }
            for (int i = 0; i < fx.Count; i++)
            {
                Fixture f = fx[i];
                if (i % 50 == 0 && !Application.isBatchMode)
                    EditorUtility.DisplayProgressBar("Backrooms lights", "Light " + i + " / " + fx.Count, i / (float)fx.Count);
                float sum = 0f;
                var seen = new HashSet<int>();
                for (int s = 0; s < f.sp.Count; s++)
                {
                    Vector3 p = f.sp[s], n = f.sn[s];
                    Vector3Int k = Vector3Int.FloorToInt(p / cell);
                    for (int x = -1; x <= 1; x++)
                        for (int y = -1; y <= 1; y++)
                            for (int z = -1; z <= 1; z++)
                            {
                                if (!grid.TryGetValue(k + new Vector3Int(x, y, z), out List<int> l)) continue;
                                foreach (int j in l)
                                {
                                    Vector3 d = fx[j].pos - p;
                                    float dist = d.magnitude;
                                    if (dist < 1e-3f || dist >= LightRange) continue;
                                    float cos = Vector3.Dot(n, d / dist);
                                    if (cos <= 0f) continue;
                                    float win = 1f - Mathf.Pow(dist / LightRange, 4f);
                                    float e = cos / (dist * dist + fx[j].radius * fx[j].radius) * win * win;
                                    if (e < 1e-4f) continue;
                                    if (phys.Blocked(p, fx[j].pos)) continue;
                                    sum += e;
                                    seen.Add(j);
                                }
                            }
                }
                f.E = f.sp.Count > 0 ? sum / f.sp.Count : 0f;
                f.seen = seen.Count;
            }
        }
        finally
        {
            phys.Dispose();
            if (!Application.isBatchMode) EditorUtility.ClearProgressBar();
        }
        int noFloor = fx.Count(f => float.IsInfinity(f.h));
        if (noFloor > fx.Count / 3)
            log.Warn(noFloor + " of " + fx.Count + " lights found nothing under them within " + SurfaceSearch + " m: are the Backrooms' colliders missing or switched off? The intensities below are unreliable.");
    }

    static void ChooseIntensities(List<Fixture> fx, Log log)
    {
        float[] lit = fx.Where(f => f.E > 0f).Select(f => f.E).OrderBy(e => e).ToArray();
        if (lit.Length == 0)
        {
            log.Warn("No light reaches any spot (physics found no surfaces): every light gets " + TypicalIntensity + ".");
            foreach (Fixture f in fx) f.intensity = TypicalIntensity;
            return;
        }
        float median = lit.Length % 2 == 1 ? lit[lit.Length / 2] : 0.5f * (lit[lit.Length / 2 - 1] + lit[lit.Length / 2]);
        foreach (Fixture f in fx)
        {
            float i = f.E > 0f ? TypicalIntensity * Mathf.Pow(median / f.E, Evenness) : MaxIntensity;
            i = Mathf.Clamp(i, MinIntensity, MaxIntensity);
            f.intensity = Mathf.Round(i * 20f) / 20f;
        }
        log.Line("Median spot brightness (all lights at 1): " + median.ToString("0.0000") + "; that light gets " + TypicalIntensity + ".");
    }

    // Makes or updates the fixture's CeilingPointLight. Returns whether anything changed.
    static bool Build(Fixture f, out string what)
    {
        GameObject go = f.mine;
        bool created = go == null;
        Light ul;
        BakeryPointLight bp;
        string before = null;
        if (created)
        {
            go = new GameObject(GillaLightProbePlacer.CeilingLightName);
            go.layer = f.old.gameObject.layer;
            if (f.old.parent != null) go.transform.SetParent(f.old.parent, false);
            else SceneManager.MoveGameObjectToScene(go, f.old.gameObject.scene);
            go.transform.SetPositionAndRotation(f.pos, Quaternion.identity);
            go.transform.SetSiblingIndex(f.old.GetSiblingIndex() + 1);
            ul = go.AddComponent<Light>();
            Type urp = UrpLightDataType();
            if (urp != null && go.GetComponent(urp) == null) go.AddComponent(urp);
            bp = go.AddComponent<BakeryPointLight>();
        }
        else
        {
            ul = go.GetComponent<Light>();
            if (ul == null) ul = Undo.AddComponent<Light>(go);
            bp = go.GetComponent<BakeryPointLight>();
            before = Describe(go, ul, bp);
            Undo.RecordObject(go.transform, UndoName);
            Undo.RecordObject(ul, UndoName);
            Undo.RecordObject(bp, UndoName);
            if ((go.transform.position - f.pos).sqrMagnitude > 1e-8f) go.transform.position = f.pos;
        }

        // Unity light: like every other Bakery-paired Unity light in Main (Baked, soft shadows, switched off)
        Light src = f.oldLight;
        ul.type = LightType.Point;
        ul.color = src.color;
        ul.useColorTemperature = src.useColorTemperature;
        ul.colorTemperature = src.colorTemperature;
        ul.intensity = f.intensity;
        ul.range = LightRange;
        ul.lightmapBakeType = LightmapBakeType.Baked;
        ul.shadows = LightShadows.Soft;
        ul.shadowStrength = src.shadowStrength;
        ul.shadowBias = src.shadowBias;
        ul.shadowNormalBias = src.shadowNormalBias;
        ul.shadowNearPlane = src.shadowNearPlane;
        ul.bounceIntensity = f.oldMesh.indirectIntensity;
        ul.renderMode = LightRenderMode.Auto;
        ul.cullingMask = src.cullingMask;
        ul.renderingLayerMask = src.renderingLayerMask;
        ul.enabled = false;

        // Bakery light: what Bakery's "match lightmapped to real-time" gives for URP, but the falloff min size
        // (see FixtureSizedFalloff)
        BakeryLightMesh m = f.oldMesh;
        bp.color = m.color;
        bp.intensity = f.intensity;
        bp.cutoff = LightRange;
        bp.realisticFalloff = true;
        bp.falloffMinRadius = f.radius;
        bp.legacySampling = true;
        bp.samples = 8;
        bp.shadowSpread = 0.05f;
        bp.projMode = BakeryPointLight.ftLightProjectionMode.Omni;
        bp.cookie = null;
        bp.cubemap = null;
        bp.iesFile = null;
        bp.angle = 30f;
        bp.innerAngle = 0f;
        bp.bitmask = m.bitmask;
        bp.bakeToIndirect = false;
        bp.shadowmask = false;
        bp.shadowmaskFalloff = false;
        bp.shadowmaskGroupID = 0;
        bp.indirectIntensity = m.indirectIntensity;
        bp.directionMode = BakeryPointLight.Direction.NegativeY;
        bp.correctCookieDistortion = false;
        if (bp.UID == 0) bp.UID = StableHash(f.key);
        bp.enabled = true;
        if (!go.activeSelf) go.SetActive(true);

        string after = Describe(go, ul, bp);
        if (created)
        {
            Undo.RegisterCreatedObjectUndo(go, UndoName);
            what = "made " + PathOf(go.transform) + " at " + V(f.pos) + ": " + after + Why(f);
            return true;
        }
        bool changed = before != after;
        what = changed ? "updated " + PathOf(go.transform) + ": " + before + " => " + after + Why(f)
                       : "already right (" + after + ")";
        return changed;
    }

    static string Describe(GameObject go, Light ul, BakeryPointLight bp)
    {
        if (ul == null || bp == null) return "(incomplete)";
        return "I " + bp.intensity.ToString("0.00") + " / Unity " + ul.intensity.ToString("0.00") + ", cutoff " + bp.cutoff.ToString("0.#") +
               " / range " + ul.range.ToString("0.#") + ", falloff min " + bp.falloffMinRadius.ToString("0.00") + ", colour " + C(bp.color) +
               ", Unity light " + (ul.enabled ? "ON" : "off") + " " + ul.lightmapBakeType + (go.activeSelf ? "" : " (object off)") + " at " + V(go.transform.position);
    }

    static string Why(Fixture f)
    {
        return " [spots " + f.sp.Count + ", seen by " + f.seen + " lights, floor " + (float.IsInfinity(f.h) ? "none within " + SurfaceSearch + " m" : f.h.ToString("0.00") + " m") +
               ", brightness at 1: " + f.E.ToString("0.0000") + "]";
    }

    static void Summary(List<Fixture> fx, Log log)
    {
        for (int a = 0; a < AreaRoots.Length; a++)
        {
            var mine = fx.Where(f => f.area == a).ToList();
            if (mine.Count == 0) continue;
            var I = mine.Select(f => f.intensity).OrderBy(v => v).ToList();
            log.Line(AreaNames[a] + ": " + mine.Count + " ceiling point lights, intensity " + I.First().ToString("0.00") + " - " + I.Last().ToString("0.00") +
                     " (median " + I[I.Count / 2].ToString("0.00") + "; " + I.Count(v => v <= MinIntensity) + " at " + MinIntensity + ", " + I.Count(v => v >= MaxIntensity) + " at " + MaxIntensity + ")");
            foreach (var g in mine.GroupBy(f => f.section).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var gi = g.Select(f => f.intensity).OrderBy(v => v).ToList();
                var gh = g.Where(f => !float.IsInfinity(f.h)).Select(f => f.h).OrderBy(v => v).ToList();
                log.Line("   " + g.Key + ": " + gi.Count + " lights, " + gi.First().ToString("0.00") + " - " + gi.Last().ToString("0.00") + " (median " + gi[gi.Count / 2].ToString("0.00") +
                         "), floor " + (gh.Count > 0 ? gh[gh.Count / 2].ToString("0.0") + " m under the light" : "not found") +
                         (gh.Count < gi.Count ? " (" + (gi.Count - gh.Count) + " found no floor within " + SurfaceSearch + " m)" : ""));
            }
            int beyond = mine.Count(f => f.h > LightRange * 0.9f);
            if (beyond > 0)
                log.Warn(AreaNames[a] + ": " + beyond + " lights are " + (LightRange * 0.9f).ToString("0") + "+ m above whatever's under them (or find nothing): with a cutoff of " + LightRange +
                         " m their light hardly reaches it, e.g. " + string.Join(", ", mine.Where(f => f.h > LightRange * 0.9f).Take(3).Select(f => f.path)));
        }
    }

    public static void RevertBackroomsLights()
    {
        var log = new Log("xmas_backrooms_revert.txt", "RevertBackroomsLights");
        try
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UndoName + " (revert)");
            int group = Undo.GetCurrentGroup();
            int back = 0, removed = 0;
            var dirty = new HashSet<Scene>();
            for (int a = 0; a < AreaRoots.Length; a++)
            {
                Transform root = FindPath(AreaRoots[a]);
                if (root == null) continue;
                var pairs = new List<KeyValuePair<Transform, GameObject>>();
                foreach (Light l in root.GetComponentsInChildren<Light>(true))
                {
                    if ((l.type != LightType.Rectangle && l.type != LightType.Disc) || l.GetComponent<BakeryLightMesh>() == null) continue;
                    GameObject mine = FindMine(l.transform, l.transform.position + l.transform.forward * GillaLightProbePlacer.CeilingLightDrop);
                    if (mine != null) pairs.Add(new KeyValuePair<Transform, GameObject>(l.transform, mine));
                }
                foreach (var kv in pairs.OrderBy(p => PathOf(p.Key) + V(p.Key.position), StringComparer.Ordinal))
                {
                    dirty.Add(kv.Key.gameObject.scene);
                    log.Line(AreaNames[a] + " | " + PathOf(kv.Value.transform) + " " + V(kv.Value.transform.position) + " removed; area light " + V(kv.Key.position) + " switched back on");
                    Undo.DestroyObjectImmediate(kv.Value);
                    removed++;
                    if (!kv.Key.gameObject.activeSelf)
                    {
                        Undo.RecordObject(kv.Key.gameObject, UndoName);
                        kv.Key.gameObject.SetActive(true);
                        back++;
                    }
                }
            }
            Undo.CollapseUndoOperations(group);
            foreach (Scene s in dirty) EditorSceneManager.MarkSceneDirty(s);
            log.Line("Removed " + removed + " CeilingPointLights, switched " + back + " area lights back on. Not saved.");
        }
        catch (Exception e) { log.Error(e.ToString()); }
        finally { log.Save(); }
    }

    // =====================================================================================================
    // 2. Probe fixes
    // =====================================================================================================

    public static void ApplyProbeFixes()
    {
        var log = new Log("xmas_probe_fixes.txt", "ApplyProbeFixes");
        try
        {
            if (BakeryBaking()) { log.Warn("Bakery is baking: cancel it first. Nothing changed."); return; }
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UndoName + " (probes)");
            int group = Undo.GetCurrentGroup();
            var dirty = new HashSet<Scene>();

            WarnIfBackroomsNotDone(log);
            FixSandboxDoubleLights(log, dirty);
            FixProbePositions(log, dirty);
            FixRenderers(log, dirty);

            Undo.CollapseUndoOperations(group);
            foreach (Scene s in dirty) EditorSceneManager.MarkSceneDirty(s);
            log.Line("Not saved: save the scene, bake (Bakery Render, or Render Light Probes), then run 3. Light Probes: Clamp L1.");
        }
        catch (Exception e) { log.Error(e.ToString()); }
        finally { log.Save(); }
    }

    static void WarnIfBackroomsNotDone(Log log)
    {
        int left = 0;
        foreach (string r in AreaRoots)
        {
            Transform root = FindPath(r);
            if (root == null) continue;
            foreach (Light l in root.GetComponentsInChildren<Light>(false))
                if ((l.type == LightType.Rectangle || l.type == LightType.Disc) && l.GetComponent<BakeryLightMesh>() != null) left++;
        }
        if (left > 0)
            log.Warn(left + " Backrooms area lights are still on: the probe rules below use them as they are. Run 1. Backrooms: Point Lights first, then this again.");
    }

    // A Unity light that's on and real-time on a GameObject whose Bakery light is baked: the place is lit by the
    // lightmap / probes AND in real time. Only in the Sandbox (asked for); any others are only reported.
    // A light isn't drawn in real time when Unity takes it as fully baked: the scene's lighting data says so, or
    // Bakery's storage says so when the scene loads (with "apply via lighting data asset" off, ftLightmapsStorage
    // marks every light in its bakedLights list as baked in Awake/Start, in the editor and in the game). Main's 10
    // Sandbox spots are missing from the lighting data but ARE in Bakery's list, so they're not lit twice and stay
    // as they are; this only switches off a light that neither covers.
    static void FixSandboxDoubleLights(Log log, HashSet<Scene> dirty)
    {
        log.Line("-- Sandbox: Unity lights that light twice");
        var linked = new HashSet<Light>();
        foreach (ftLightmapsStorage st in Resources.FindObjectsOfTypeAll<ftLightmapsStorage>())
        {
            if (!InLoadedScene(st) || !st.enabled || !st.gameObject.activeInHierarchy || !st.refreshOnAwakeAndStart) continue;
            bool manualLink = (st.rnmMaps0 != null && st.rnmMaps0.Count > 0 && !st.tripleSH) || !st.applyViaLightingDataAsset;   // as in ftLightmaps.RefreshScene
            if (!manualLink || st.bakedLights == null) continue;
            for (int i = 0; i < st.bakedLights.Count; i++)
            {
                Light l = st.bakedLights[i];
                if (l == null) continue;
                int channel = st.bakedLightChannels != null && i < st.bakedLightChannels.Count ? st.bakedLightChannels[i] : -1;
                if (channel < 0) linked.Add(l);   // fully baked (a shadowmask channel would still draw its direct light)
            }
        }
        var found = new List<Light>();
        int byBakery = 0;
        foreach (Light l in Resources.FindObjectsOfTypeAll<Light>())
        {
            if (!InLoadedScene(l) || !l.enabled || !l.gameObject.activeInHierarchy) continue;
            if (l.type == LightType.Rectangle || l.type == LightType.Disc || l.type == LightType.Directional) continue;
            var b = l.GetComponent<BakeryPointLight>();
            if (b == null || !b.enabled || b.intensity <= 0f) continue;
            LightBakingOutput o = l.bakingOutput;
            if (o.isBaked && o.lightmapBakeType == LightmapBakeType.Baked && !linked.Contains(l)) continue;   // the lighting data: not drawn in real time
            if (linked.Contains(l))
            {
                if (!(o.isBaked && o.lightmapBakeType == LightmapBakeType.Baked) || l.lightmapBakeType != LightmapBakeType.Baked)
                {
                    byBakery++;
                    log.Line("not lit twice (Bakery's storage marks it baked when the scene loads), left alone: " + PathOf(l.transform) + " " + V(l.transform.position) +
                             " (" + l.type + ", set to " + l.lightmapBakeType + ")");
                }
                continue;
            }
            found.Add(l);
        }
        if (byBakery > 0)
            log.Line(byBakery + " enabled Unity lights are set to Realtime/Mixed or missing from the lighting data but are in Bakery's baked-light list, so they're not drawn in real time: nothing to do.");
        found.Sort((x, y) => string.CompareOrdinal(PathOf(x.transform) + V(x.transform.position), PathOf(y.transform) + V(y.transform.position)));
        int off = 0;
        foreach (Light l in found)
        {
            string p = PathOf(l.transform);
            var b = l.GetComponent<BakeryPointLight>();
            string desc = p + " " + V(l.transform.position) + " (" + l.type + ", " + l.lightmapBakeType + ", intensity " + l.intensity.ToString("0.##") +
                          ", range " + l.range.ToString("0.#") + "; Bakery " + b.intensity.ToString("0.##") + ", cutoff " + b.cutoff.ToString("0.#") + ")";
            if (!(p + "/").StartsWith(SandboxRoot + "/", StringComparison.Ordinal))
            {
                log.Warn("also lit twice, outside the Sandbox, NOT changed: " + desc);
                continue;
            }
            Undo.RecordObject(l, UndoName);
            l.enabled = false;
            dirty.Add(l.gameObject.scene);
            off++;
            log.Line("Unity Light switched off (its Bakery light stays): " + desc);
        }
        log.Line("Sandbox: " + off + " Unity lights switched off" + (off == 0 ? " (none left lighting twice)" : "") + ".");
    }

    static void FixProbePositions(Log log, HashSet<Scene> dirty)
    {
        log.Line("-- Light probes (" + GillaLightProbePlacer.RootName + ")");
        var groups = new List<LightProbeGroup>();
        foreach (LightProbeGroup g in Resources.FindObjectsOfTypeAll<LightProbeGroup>())
        {
            if (!InLoadedScene(g)) continue;
            Transform r = g.transform;
            while (r.parent != null) r = r.parent;
            if (r.name == GillaLightProbePlacer.RootName) groups.Add(g);
        }
        if (groups.Count == 0) { log.Warn("No " + GillaLightProbePlacer.RootName + " in the open scene(s): no probes to fix."); return; }
        groups.Sort((x, y) => string.CompareOrdinal(PathOf(x.transform), PathOf(y.transform)));

        var settings = new GillaLightProbePlacer.Settings();
        var avoid = GillaLightProbePlacer.LightExclusion.Build(settings.pointLightClearance, settings.areaLightClearance);
        log.Line("Rules from " + avoid.PointLights + " Bakery point lights, " + avoid.AreaLights + " Bakery area lights, " + avoid.CeilingLights + " ceiling lights, " + avoid.Lamps + " lamps.");

        var phys = new Phys();
        try
        {
            // pass 1: what each probe needs
            var verdicts = new List<GillaLightProbePlacer.LightExclusion.Verdict[]>();
            var moves = new List<Vector3[]>();
            var details = new List<string[]>();
            var worlds = new List<Vector3[]>();
            int total = 0;
            const float cell = 0.7f;
            var kept = new Dictionary<Vector3Int, List<Vector3>>();
            foreach (LightProbeGroup g in groups)
            {
                Vector3[] local = g.probePositions;
                var w = new Vector3[local.Length];
                var v = new GillaLightProbePlacer.LightExclusion.Verdict[local.Length];
                var mv = new Vector3[local.Length];
                var dt = new string[local.Length];
                for (int i = 0; i < local.Length; i++)
                {
                    w[i] = g.transform.TransformPoint(local[i]);
                    float floorY = phys.FloorBelow(w[i]);
                    GillaLightProbePlacer.LightExclusion.Reason why;
                    v[i] = avoid.Resolve(w[i], floorY, out mv[i], out why, out dt[i]);
                    if (v[i] == GillaLightProbePlacer.LightExclusion.Verdict.Keep) GillaLightProbePlacer.Keep(kept, w[i], cell);
                }
                total += local.Length;
                worlds.Add(w); verdicts.Add(v); moves.Add(mv); details.Add(dt);
            }

            // pass 2: moves that land somewhere free, in a fixed order
            int moved = 0, dropped = 0, droppedLight = 0, droppedCeiling = 0, droppedLamp = 0, inBackrooms = 0;
            for (int gi = 0; gi < groups.Count; gi++)
            {
                LightProbeGroup g = groups[gi];
                var keep = new List<Vector3>();
                bool changed = false;
                for (int i = 0; i < worlds[gi].Length; i++)
                {
                    Vector3 p = worlds[gi][i];
                    var v = verdicts[gi][i];
                    string where = PathOf(g.transform) + " #" + i + " " + V(p);
                    if (v == GillaLightProbePlacer.LightExclusion.Verdict.Keep) { keep.Add(g.transform.InverseTransformPoint(p)); continue; }
                    changed = true;
                    if (InBackrooms(p)) inBackrooms++;
                    string d = details[gi][i] ?? "";
                    if (v == GillaLightProbePlacer.LightExclusion.Verdict.Move)
                    {
                        Vector3 q = moves[gi][i];
                        string no = null;
                        if (GillaLightProbePlacer.Crowded(kept, q, cell, settings.layerStep * 0.4f)) no = "a probe is already within " + (settings.layerStep * 0.4f).ToString("0.0#") + " m of there";
                        else if (phys.Touching(q, settings.wallClearance)) no = "touches geometry there";
                        else if (phys.Inside(q)) no = "inside geometry there";
                        if (no == null)
                        {
                            keep.Add(g.transform.InverseTransformPoint(q));
                            GillaLightProbePlacer.Keep(kept, q, cell);
                            moved++;
                            log.Line("probe " + where + " moved down to " + V(q) + ": " + d);
                            continue;
                        }
                        d += "; can't move it down (" + no + ")";
                    }
                    dropped++;
                    if (d.StartsWith("in the ceiling", StringComparison.Ordinal)) droppedCeiling++;
                    else if (d.StartsWith("inside lamp", StringComparison.Ordinal)) droppedLamp++;
                    else droppedLight++;
                    log.Line("probe " + where + " removed: " + d);
                }
                if (changed)
                {
                    Undo.RecordObject(g, UndoName);
                    g.probePositions = keep.ToArray();
                    dirty.Add(g.gameObject.scene);
                }
            }
            log.Line("Probes: " + total + " checked, " + moved + " moved down out of a light's hot spot, " + dropped + " removed (" + droppedLight + " too near a light, " +
                     droppedCeiling + " up in a ceiling, " + droppedLamp + " inside a lamp); " + inBackrooms + " of those changes in the Backrooms. " +
                     (moved + dropped > 0 ? "Bake the light probes again." : "Nothing to change."));
        }
        finally { phys.Dispose(); }
    }

    static bool InBackrooms(Vector3 p)
    {
        foreach (string r in AreaRoots)
        {
            Transform root = FindPath(r);
            if (root == null) continue;
            Bounds b;
            if (AreaBounds(root, out b) && b.Contains(p)) return true;
        }
        return false;
    }

    static readonly Dictionary<Transform, Bounds?> areaBounds = new Dictionary<Transform, Bounds?>();

    static bool AreaBounds(Transform root, out Bounds b)
    {
        Bounds? cached;
        if (!areaBounds.TryGetValue(root, out cached) || cached == null)
        {
            bool any = false;
            Bounds bb = default;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds);
            }
            cached = any ? bb : (Bounds?)null;
            areaBounds[root] = cached;
        }
        b = cached ?? default;
        return cached != null;
    }

    static void FixRenderers(Log log, HashSet<Scene> dirty)
    {
        log.Line("-- Renderers lit by light probes");
        int probesOn = 0, anchors = 0, reported = 0;
        var all = Resources.FindObjectsOfTypeAll<Renderer>().Where(r => InLoadedScene(r) && (r is MeshRenderer || r is SkinnedMeshRenderer))
                           .OrderBy(r => PathOf(r.transform), StringComparer.Ordinal).ToList();
        foreach (Renderer r in all)
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            var mr = r as MeshRenderer;
            bool lightmapped = mr != null && (GameObjectUtility.GetStaticEditorFlags(r.gameObject) & StaticEditorFlags.ContributeGI) != 0 && mr.receiveGI == ReceiveGI.Lightmaps;
            string p = PathOf(r.transform);
            if (!lightmapped && r.lightProbeUsage == LightProbeUsage.Off)
            {
                Material[] mats = r.sharedMaterials;
                int lit = mats.Count(m => m != null && m.shader != null && ProbeLitShaders.Contains(m.shader.name));
                if (lit > 0 && lit == mats.Length)
                {
                    Undo.RecordObject(r, UndoName);
                    r.lightProbeUsage = LightProbeUsage.BlendProbes;
                    dirty.Add(r.gameObject.scene);
                    probesOn++;
                    log.Line("renderer " + p + ": light probes were off on a lit, probe-lit renderer -> Blend Probes");
                }
                else if (lit > 0)
                {
                    reported++;
                    log.Warn("renderer " + p + ": light probes off, some of its materials are lit (" + string.Join(", ", mats.Where(m => m != null && m.shader != null).Select(m => m.shader.name).Distinct()) + "): NOT changed, check it");
                }
            }
            Transform a = r.probeAnchor;
            if (a != null && r.lightProbeUsage != LightProbeUsage.Off)
            {
                float far = Vector3.Distance(a.position, r.bounds.center) - r.bounds.extents.magnitude;
                if (far > AnchorTooFar)
                {
                    Undo.RecordObject(r, UndoName);
                    r.probeAnchor = null;
                    dirty.Add(r.gameObject.scene);
                    anchors++;
                    log.Line("renderer " + p + ": probe anchor " + PathOf(a) + " was " + far.ToString("0.0") + " m outside it -> cleared (uses its own centre)");
                }
            }
        }
        log.Line("Renderers: " + all.Count + " checked, light probes switched on for " + probesOn + ", " + anchors + " far-off probe anchors cleared, " + reported + " reported." +
                 (probesOn + anchors == 0 ? " Nothing clearly wrong (probes off only on the lamp halos and water, which are see-through effects)." : ""));
    }

    // =====================================================================================================
    // 3. L1 clamp
    // =====================================================================================================

    public static void ClampProbeL1()
    {
        var log = new Log("xmas_probe_l1_clamp.txt", "ClampProbeL1");
        try
        {
            if (BakeryBaking()) { log.Warn("Bakery is baking: run this after it's finished. Nothing changed."); return; }
            LightProbes lp = LightmapSettings.lightProbes;
            if (lp == null || lp.count == 0) { log.Warn("The open scene has no baked light probes: bake them first. Nothing changed."); return; }
            SphericalHarmonicsL2[] sh = lp.bakedProbes;
            float limit = (1f - FarSideKeep) * ShL0 / ShL1;   // largest |L1| / L0 allowed
            int changed = 0, withL2 = 0, wasBlack = 0, channels = 0;
            float worst = 0f, sumCut = 0f;
            for (int i = 0; i < sh.Length; i++)
            {
                SphericalHarmonicsL2 s = sh[i];
                bool l2 = false;
                for (int c = 0; c < 3 && !l2; c++)
                    for (int k = 4; k < 9; k++)
                        if (Mathf.Abs(s[c, k]) > 1e-6f) { l2 = true; break; }
                if (l2) { withL2++; continue; }
                bool any = false, black = false;
                for (int c = 0; c < 3; c++)
                {
                    float l0 = s[c, 0];
                    float x = s[c, 3], y = s[c, 1], z = s[c, 2];
                    float m = Mathf.Sqrt(x * x + y * y + z * z);
                    float lim = limit * Mathf.Max(l0, 0f);
                    if (m <= lim * 1.0001f + 1e-9f) continue;
                    if (l0 > 0f) worst = Mathf.Max(worst, m / l0);
                    if (m * ShL1 > Mathf.Max(l0, 0f) * ShL0) black = true;
                    float f = m > 0f ? lim / m : 0f;
                    s[c, 1] = y * f;
                    s[c, 2] = z * f;
                    s[c, 3] = x * f;
                    sumCut += 1f - f;
                    channels++;
                    any = true;
                }
                if (any) { sh[i] = s; changed++; }
                if (black) wasBlack++;
            }
            log.Line("Probes: " + sh.Length + "; L2 probes left alone: " + withL2 + " (use Bakery's own L2 de-ringing for those).");
            if (changed == 0) { log.Line("Every L1 probe is already within the limit (|L1| <= " + limit.ToString("0.000") + " x L0). Nothing changed."); return; }
            lp.bakedProbes = sh;
            EditorUtility.SetDirty(lp);
            LightingDataAsset lda = Lightmapping.lightingDataAsset;
            if (lda != null) EditorUtility.SetDirty(lda);
            AssetDatabase.SaveAssetIfDirty(lp);
            if (lda != null) AssetDatabase.SaveAssetIfDirty(lda);
            log.Line("Clamped " + changed + " probes (" + wasBlack + " of them went black on their far side): |L1| <= " + limit.ToString("0.000") + " x L0 per colour, " +
                     "so the far side keeps " + (FarSideKeep * 100f).ToString("0") + "% of the probe's ambient; L0 (each probe's average light) unchanged. " +
                     "Largest |L1|/L0 was " + worst.ToString("0.00") + "; L1 cut by " + (100f * sumCut / Mathf.Max(1, channels)).ToString("0") + "% on average where cut. " +
                     "Saved the lighting data" + (lda != null ? " (" + AssetDatabase.GetAssetPath(lda) + ")" : "") + ". Run this again after every probe bake.");
        }
        catch (Exception e) { log.Error(e.ToString()); }
        finally { log.Save(); }
    }

    // =====================================================================================================
    // helpers
    // =====================================================================================================

    sealed class Log
    {
        readonly StringBuilder sb = new StringBuilder();
        readonly string file;
        public Log(string file, string title)
        {
            this.file = file;
            Line("=== " + title + " " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        }
        public void Line(string s) { sb.AppendLine(s); if (s.Length > 0) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", Tag + s); }
        public void Warn(string s) { sb.AppendLine("WARNING: " + s); Debug.LogFormat(LogType.Warning, LogOption.NoStacktrace, null, "{0}", Tag + s); }
        public void Error(string s) { sb.AppendLine("ERROR: " + s); Debug.LogError(Tag + s); }
        public void Save()
        {
            try
            {
                Directory.CreateDirectory("Temp/GillaBridge");
                File.WriteAllText(Path.Combine("Temp/GillaBridge", file), sb.ToString());
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", Tag + "full log: Temp/GillaBridge/" + file);
            }
            catch (Exception) { }
        }
    }

    // Physics queries against the static solid colliders only (what the probe placer uses too).
    sealed class Phys : IDisposable
    {
        readonly HashSet<Collider> statics;
        readonly int mask;
        readonly bool oldBackfaces;
        readonly RaycastHit[] buf = new RaycastHit[256];

        public Phys()
        {
            Physics.SyncTransforms();
            Bounds unused;
            statics = GillaLightProbePlacer.StaticColliders(false, out mask, out unused);
            oldBackfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = false;
        }

        public void Dispose() { Physics.queriesHitBackfaces = oldBackfaces; }

        public bool Cast(Vector3 o, Vector3 dir, float max, out RaycastHit best)
        {
            best = default;
            int n = Physics.RaycastNonAlloc(o, dir, buf, max, mask, QueryTriggerInteraction.Ignore);
            float bd = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                if (!statics.Contains(buf[i].collider) || buf[i].distance >= bd) continue;
                bd = buf[i].distance;
                best = buf[i];
            }
            return bd < float.PositiveInfinity;
        }

        public bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float len = d.magnitude - 0.05f;
            if (len <= 0f) return false;
            int n = Physics.RaycastNonAlloc(from, d.normalized, buf, len, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (statics.Contains(buf[i].collider)) return true;
            return false;
        }

        // The floor a probe stands over: the first static surface under it (NegativeInfinity if none).
        public float FloorBelow(Vector3 p)
        {
            RaycastHit h;
            return Cast(p, Vector3.down, 200f, out h) ? h.point.y : float.NegativeInfinity;
        }

        public bool Touching(Vector3 p, float r) { return GillaLightProbePlacer.Touching(p, r, mask, statics); }
        public bool Inside(Vector3 p) { return GillaLightProbePlacer.Inside(p, mask, statics); }
    }

    static Type urpLightData;
    static bool urpLooked;

    static Type UrpLightDataType()
    {
        if (!urpLooked)
        {
            urpLooked = true;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                urpLightData = a.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalLightData");
                if (urpLightData != null) break;
            }
        }
        return urpLightData;
    }

    static bool BakeryBaking()
    {
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = a.GetType("ftRenderLightmap");
            if (t == null) continue;
            FieldInfo f = t.GetField("bakeInProgress", BindingFlags.Public | BindingFlags.Static);
            return f != null && (bool)f.GetValue(null);
        }
        return false;
    }

    static bool InLoadedScene(Component c)
    {
        return c != null && c.gameObject.scene.IsValid() && c.gameObject.scene.isLoaded && !EditorUtility.IsPersistent(c);
    }

    static Transform FindPath(string path)
    {
        int slash = path.IndexOf('/');
        string first = slash < 0 ? path : path.Substring(0, slash);
        string rest = slash < 0 ? null : path.Substring(slash + 1);
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded) continue;
            foreach (GameObject g in s.GetRootGameObjects())
            {
                if (g.name != first) continue;
                Transform t = rest == null ? g.transform : g.transform.Find(rest);
                if (t != null) return t;
            }
        }
        return null;
    }

    static string PathOf(Transform t) { return GillaLightProbePlacer.LightExclusion.PathOf(t); }

    static string V(Vector3 v) { return "(" + v.x.ToString("0.00") + ", " + v.y.ToString("0.00") + ", " + v.z.ToString("0.00") + ")"; }

    static string C(Color c) { return "(" + c.r.ToString("0.##") + ", " + c.g.ToString("0.##") + ", " + c.b.ToString("0.##") + ")"; }

    static int StableHash(string s)
    {
        unchecked
        {
            uint h = 2166136261;
            foreach (char ch in s) { h ^= ch; h *= 16777619; }
            int r = (int)h;
            return r == 0 ? 1 : r;
        }
    }
}
