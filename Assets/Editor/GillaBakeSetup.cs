// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Editor-only tool (not part of the game). Gets Main ready for a quicker Bakery bake:
//  1. Bakery's settings (on the scene's ftLightmapsStorage): 20 texels per unit, 2 bounces, 20 GI samples,
//     GPU priority very high. (Was 35 / 4 / 45 / high: ~4 hours for the base alone.)
//  1b. Static on for still meshes that aren't (walls, floors and fittings brought in from a newer build come
//     in partly non-static): nothing on them or above them moves, hides or toggles them, they aren't
//     see-through or a glow, a cosmetic, a ragdoll's bone end or a statue.
//  2. Static off for what moves, hides or breaks while playing (ore you mine, items, physics props, sandbox
//     props, door panels, turntables, stand figures, turning stands, arrows...): a baked object leaves its
//     shadow and light behind when it moves or goes. They're lit by the light probes instead.
//  3. Small still things (under 1 m: cans, books, small rocks, buttons, fittings) stay static, so they
//     still cast their baked shadow, but take no lightmap space: Receive GI = Light Probes (Bakery honours
//     it: Project Settings > Bakery "Use 'Receive GI' values" is on).
//  4. Checks every probe-lit renderer has a light probe within 6 m (GillaLightProbes).
// Gilla > Lighting > Faster Bake Setup (Apply) does it (undoable).
// Refuses while Bakery is baking. The report also goes to Temp/GillaBridge/bakesetup.txt.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class GillaBakeSetup
{
    const float SmallSize = 1.0f;      // largest side (m) of a still thing lit by probes
    const float ProbeReach = 6f;       // a probe-lit renderer wants a probe this near

    public const float TexelsPerUnit = 20f;
    public const int Bounces = 2;
    public const int GISamples = 20;
    public const float Priority = 3f;  // "Very high"

    // On it or a parent: it (and all under it) moves, hides, breaks or is picked up while playing.
    static readonly HashSet<string> Movers = new HashSet<string>
    {
        "GillaOre", "GillaOreField", "GillaItem", "GillaItemNet", "NetworkTransform", "PressKey", "GillaDummy",
        "MonsterBrain", "MonsterNet", "MonsterAvatar", "MonsterPlayer", "ApeIdle", "ApeAvatarDriver",
        "GillaSandboxProp", "GillaPickaxe", "GillaMinePick", "GillaBackpack", "CosmeticToy",
        "GillaHotDog", "StandShow", "GillaFaceViewer", "GillaMenuArrow", "GillaLiftCar", "ScrollDrum",
        "CosmeticMotion", "CosmeticWearer", "SlideOrb", "GillaFuse", "GillaHover", "GillaSinkPlatform",
        "FollowRotation", "RobotSaw", "GillaSaw", "GillaSlice", "MonsterPick", "MonsterPickThrow", "GillaTablet",
        "HandPoser", "TrackedPose", "GillaFlicker", "GillaProximityDoor",
    };

    // Behaviours that move only some of their parts: those fields' objects (and all under them).
    static readonly Dictionary<string, string[]> MovingParts = new Dictionary<string, string[]>
    {
        { "GillaDoor", new[] { "panel" } },
        { "TryOnTube", new[] { "turntable", "ring" } },
        { "GillaSkinCrate", new[] { "turntable" } },
        { "GillaAtm", new[] { "orbs" } },
        { "GillaFuseBox", new[] { "press" } },
        { "GillaSandboxPress", new[] { "ram", "rod", "button" } },
        { "GillaElevator", new[] { "gate" } },
        { "GillaLiftCar", new[] { "frontDoor", "sideDoor" } },
    };

    [MenuItem("Gilla/Lighting/Faster Bake Setup (Apply)")]
    static void ApplyMenu() { Debug.Log(Run(true)); }

    // GillaLightProbePlacer with its default settings, over everything static now (the Halls, the sandbox,
    // the deep mines included): replaces GillaLightProbes.
    [MenuItem("Gilla/Lighting/Re-place Light Probes (Defaults)")]
    static void ProbesMenu()
    {
        if (Baking()) { Debug.Log(Write(new StringBuilder("[GillaBakeSetup] Bakery is baking: cancel it first.\n"))); return; }
        var r = GillaLightProbePlacer.Compute(new GillaLightProbePlacer.Settings());
        int groups = GillaLightProbePlacer.Apply(r);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        var log = new StringBuilder();
        log.AppendLine("[GillaProbes] placed " + r.positions.Count + " light probes in " + groups + " groups (" + r.floors + " floors, " +
                       r.indoorFloors + " indoor, " + r.openFloors + " open air; skipped " + r.skippedInside + " inside, " + r.skippedTooLow + " too low, " +
                       r.skippedTouching + " touching). From " + r.colliders + " static colliders. " + r.doorProbes + " of them out from the faces of " + r.doors + " door panels.");
        Debug.Log(Write(log));
    }

    static Type FindType(string name)
    {
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = a.GetType(name);
            if (t != null) return t;
        }
        return null;
    }

    static bool Baking()
    {
        Type t = FindType("ftRenderLightmap");
        FieldInfo f = t != null ? t.GetField("bakeInProgress", BindingFlags.Public | BindingFlags.Static) : null;
        return f != null && (bool)f.GetValue(null);
    }

    public static string Run(bool apply)
    {
        var log = new StringBuilder();
        log.AppendLine("[GillaBakeSetup] " + (apply ? "APPLY" : "REPORT ONLY"));
        if (Baking())
        {
            log.AppendLine("Bakery is baking right now: cancel the bake first, then run this again.");
            return Write(log);
        }
        int group = Undo.GetCurrentGroup();

        // ---- 1. Bakery settings
        Component storage = null;
        foreach (MonoBehaviour mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (mb != null && mb.GetType().Name == "ftLightmapsStorage" && mb.gameObject.scene == EditorSceneManager.GetActiveScene()) { storage = mb; break; }
        if (storage == null) log.AppendLine("No Bakery storage in the scene (ftLightmapsStorage): settings not changed. Open Bakery's window once to make it.");
        else
        {
            var so = new SerializedObject(storage);
            log.AppendLine(Setting(so, "renderSettingsTexelsPerUnit", TexelsPerUnit, apply, "texels per unit"));
            log.AppendLine(Setting(so, "renderSettingsBounces", Bounces, apply, "bounces"));
            log.AppendLine(Setting(so, "renderSettingsGISamples", GISamples, apply, "GI samples"));
            log.AppendLine(Setting(so, "renderSettingsPriority", Priority, apply, "GPU priority (3 = very high)"));
            if (apply)
            {
                Undo.RecordObject(storage, "Faster bake setup");
                so.ApplyModifiedProperties();
                // an open Bakery window reads them again (it'd write its own back otherwise)
                Type rl = FindType("ftRenderLightmap");
                object inst = rl != null ? rl.GetField("instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) : null;
                if (inst != null) rl.GetMethod("LoadRenderSettings", BindingFlags.Public | BindingFlags.Instance)?.Invoke(inst, null);
            }
        }

        // ---- 2/3. renderers
        var moving = new HashSet<Transform>();
        foreach (MonoBehaviour mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mb == null) continue;
            string[] fields;
            if (!MovingParts.TryGetValue(mb.GetType().Name, out fields)) continue;
            foreach (string f in fields)
            {
                FieldInfo fi = mb.GetType().GetField(f, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (fi == null) continue;
                object v = fi.GetValue(mb);
                if (v is Transform tv && tv != null) moving.Add(tv);
                else if (v is Transform[] ta) foreach (Transform x in ta) if (x != null) moving.Add(x);
                else if (v is GameObject gv && gv != null) moving.Add(gv.transform);
            }
        }

        // ---- 1b. still geometry static: a mesh nothing can move, hide or switch (no mover on it or above it,
        // not see-through or a glow, not a cosmetic, a ragdoll's bone end or a statue) is baked. Content brought
        // in from a newer build comes with some of its walls, floors and fittings not static: they'd be missed by
        // the bake and lit like props.
        int madeStatic = 0;
        var madeSamples = new List<string>();
        foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            GameObject go = r.gameObject;
            if (go.scene != EditorSceneManager.GetActiveScene()) continue;
            if (GameObjectUtility.GetStaticEditorFlags(go) != 0) continue;
            if (SkipNamePrefixes.Any(p => go.name.StartsWith(p, StringComparison.Ordinal))) continue;
            if (TransparentOrFx(r)) continue;
            if (MoverWhy(go.transform, moving) != null || StillSkipWhy(go.transform) != null) continue;
            madeStatic++;
            if (madeSamples.Count < 25) madeSamples.Add(PathOf(go.transform));
            if (apply)
            {
                Undo.RecordObject(go, "Faster bake setup");
                GameObjectUtility.SetStaticEditorFlags(go, (StaticEditorFlags)~0);
            }
        }
        log.AppendLine((apply ? "Made static " : "Would make static ") + madeStatic + " still meshes that weren't, e.g. " + string.Join(" | ", madeSamples.Take(12)));

        var unstatic = new Dictionary<string, List<string>>();
        var probeLit = new List<Renderer>();
        int smallCount = 0, alreadyProbe = 0, keptLightmapped = 0;
        var smallSamples = new List<string>();
        foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            GameObject go = r.gameObject;
            if (go.scene != EditorSceneManager.GetActiveScene()) continue;
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
            bool gi = (flags & StaticEditorFlags.ContributeGI) != 0;
            string why = MoverWhy(go.transform, moving);
            if (why != null)
            {
                if (flags != 0)
                {
                    if (!unstatic.ContainsKey(why)) unstatic[why] = new List<string>();
                    unstatic[why].Add(PathOf(go.transform));
                    if (apply)
                    {
                        Undo.RecordObject(go, "Faster bake setup");
                        GameObjectUtility.SetStaticEditorFlags(go, 0);
                    }
                }
                probeLit.Add(r);
                continue;
            }
            if (!gi) continue;
            if (r.receiveGI == ReceiveGI.LightProbes) { alreadyProbe++; probeLit.Add(r); continue; }
            if (!Small(r) || Emissive(r)) { keptLightmapped++; continue; }
            smallCount++;
            if (smallSamples.Count < 30) smallSamples.Add(go.name);
            probeLit.Add(r);
            if (apply)
            {
                Undo.RecordObject(r, "Faster bake setup");
                r.receiveGI = ReceiveGI.LightProbes;
            }
        }

        // Footstep surfaces with no mesh (the Halls' floors and ceilings are only these "Sounds ..." boxes): still,
        // so static, or the light probe placer (static colliders only) finds no floor there.
        int surfaces = 0;
        foreach (MonoBehaviour mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mb == null) continue;
            string n = mb.GetType().Name;
            if (n != "GillaSurface" && n != "Surface") continue;
            GameObject go = mb.gameObject;
            if (go.scene != EditorSceneManager.GetActiveScene() || GameObjectUtility.GetStaticEditorFlags(go) != 0) continue;
            if (go.GetComponent<Renderer>() != null || go.GetComponent<Collider>() == null) continue;
            if (MoverWhy(go.transform, moving) != null) continue;
            surfaces++;
            if (apply)
            {
                Undo.RecordObject(go, "Faster bake setup");
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }
        }
        log.AppendLine((apply ? "Marked static " : "Would mark static ") + surfaces + " still footstep-surface colliders with no mesh (so probes get placed over them).");

        int unstaticCount = unstatic.Values.Sum(l => l.Count);
        log.AppendLine((apply ? "Static turned off on " : "Would turn static off on ") + unstaticCount + " renderers that move, hide or break:");
        foreach (var kv in unstatic.OrderByDescending(k => k.Value.Count))
            log.AppendLine("  " + kv.Value.Count + " x " + kv.Key + "  e.g. " + string.Join(" | ", kv.Value.Take(3)));
        log.AppendLine((apply ? "Lit by probes now (still static, still casting baked shadows): " : "Would light by probes (still static, still casting baked shadows): ")
                       + smallCount + " small still things (under " + SmallSize + " m), e.g. " + string.Join(", ", smallSamples.Distinct().Take(20)));
        log.AppendLine("Already probe-lit: " + alreadyProbe + ". Kept lightmapped (bigger, or glowing): " + keptLightmapped + ".");

        // ---- 4. probes near everything probe-lit
        var probes = new List<Vector3>();
        foreach (LightProbeGroup g in UnityEngine.Object.FindObjectsByType<LightProbeGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (Vector3 p in g.probePositions) probes.Add(g.transform.TransformPoint(p));
        var cells = new Dictionary<Vector3Int, List<Vector3>>();
        foreach (Vector3 p in probes)
        {
            var k = Vector3Int.FloorToInt(p / ProbeReach);
            if (!cells.TryGetValue(k, out var l)) cells[k] = l = new List<Vector3>();
            l.Add(p);
        }
        var far = new Dictionary<string, int>();
        var farSamples = new List<string>();
        foreach (Renderer r in probeLit)
        {
            Vector3 c = Centre(r);
            if (!Near(cells, c))
            {
                string a = Area(r.transform); far[a] = far.TryGetValue(a, out int n) ? n + 1 : 1;
                if (farSamples.Count < 10)
                {
                    float best = float.MaxValue;
                    foreach (Vector3 p in probes) best = Mathf.Min(best, (p - c).sqrMagnitude);
                    RaycastHit hit;
                    string floor = Physics.Raycast(c + Vector3.up * 0.5f, Vector3.down, out hit, 4f) ? PathOf(hit.collider.transform) + (GameObjectUtility.GetStaticEditorFlags(hit.collider.gameObject) == 0 ? " (NOT static)" : "") : "no floor under it";
                    farSamples.Add("    " + r.name + " at " + c.ToString("F1") + ", nearest probe " + Mathf.Sqrt(best).ToString("F1") + " m, floor: " + floor);
                }
            }
        }
        log.AppendLine("Light probes: " + probes.Count + ". Probe-lit renderers with no probe within " + ProbeReach + " m: " + far.Values.Sum() +
                       (far.Count > 0 ? " (" + string.Join(", ", far.OrderByDescending(k => k.Value).Take(12).Select(k => k.Key + " " + k.Value)) + ")" : ""));
        foreach (string f in farSamples) log.AppendLine(f);

        if (apply)
        {
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            log.AppendLine("Done. Save the scene, then bake (Force rebuild geometry stays on for this bake: the geometry changed).");
        }
        return Write(log);
    }

    static string Setting(SerializedObject so, string prop, float value, bool apply, string label)
    {
        SerializedProperty p = so.FindProperty(prop);
        if (p == null) return "  " + label + ": not found";
        string was = p.propertyType == SerializedPropertyType.Integer ? p.intValue.ToString() : p.floatValue.ToString();
        if (apply)
        {
            if (p.propertyType == SerializedPropertyType.Integer) p.intValue = (int)value; else p.floatValue = value;
        }
        return "  " + label + ": " + was + " -> " + value;
    }

    // Things that don't move but aren't made static by 1b either: screens drawn while playing, shop and menu
    // stands, machines that turn or hide parts, the server panel that's hidden in public rooms. (Already static
    // ones stay as they are.)
    static readonly HashSet<string> StillSkip = new HashSet<string>
    {
        "GillaDoorButton", "ShopStand", "ShopScroll", "TryOnTube", "CosmeticTerminal", "GillaGlass", "GillaRecycler",
        "GillaBoombox", "GillaFuseBox", "GillaOreVeins", "GillaComputer", "GillaMenuStand", "GillaBundleStand",
        "GillaLivCamera", "GillaLivDock", "GillaStash", "GillaAtm", "KillCam", "GillaLevelPanel", "GillaLeaderboard",
        "GillaBoltShop", "GillaReviewBoard", "GillaTerms", "GillaLinkButton", "GillaModeButton", "GillaSplashGate",
        "GillaSplashPool", "GillaMapVote", "GillaQuestBoard", "GillaCaveSwitch", "GillaBackroomsSwitch", "NetworkObject",
        "NetworkBehaviour", "MirrorSurface", "GillaSonar", "LampHalo", "GillaSandboxShredder", "GillaServerPanel",
        "GillaSkinCrate", "GillaPoll",
    };
    static readonly string[] SkipNamePrefixes = { "Cos_", "BoneEnd", "Gilla_Head", "Gilla_Torso", "Gilla_Arm", "Halos", "Shop_" };

    static string StillSkipWhy(Transform t)
    {
        for (Transform c = t; c != null; c = c.parent)
            foreach (Component comp in c.GetComponents<Component>())
            {
                if (comp == null) continue;
                if (comp is ParticleSystem) return "particles";
                string n = comp.GetType().Name;
                if (StillSkip.Contains(n)) return n;
            }
        return null;
    }

    static bool TransparentOrFx(Renderer r)
    {
        foreach (Material m in r.sharedMaterials)
        {
            if (m == null) continue;
            if (m.renderQueue >= 2450) return true;
            string s = m.shader ? m.shader.name : "";
            if (s.Contains("LampHalo") || s.Contains("Glow") || s.Contains("FX") || s.Contains("Hologram") || s.Contains("Dither") || s.Contains("Sonar") ||
                s.Contains("Particles") || s.Contains("NameTag") || s.Contains("Toast") || s.Contains("Hud") || s.Contains("Dread") || s.Contains("Mirror") ||
                s.Contains("Fade")) return true;
        }
        return false;
    }

    static string MoverWhy(Transform t, HashSet<Transform> moving)
    {
        for (Transform c = t; c != null; c = c.parent)
        {
            if (moving.Contains(c)) return "moving part (" + c.name + ")";
            foreach (Component comp in c.GetComponents<Component>())
            {
                if (comp == null) continue;
                if (comp is Rigidbody) return "Rigidbody";
                if (comp is Animator || comp is Animation) return "animated";
                if (comp is Joint) return "joint";
                if (comp is CharacterController) return "CharacterController";
                if (comp is Cloth) return "cloth";
                string n = comp.GetType().Name;
                if (Movers.Contains(n)) return n;
            }
        }
        return null;
    }

    // Pieces of something bigger (a pipe run, a trim, a tiled floor or wall) stay lightmapped like the rest of
    // it, or the seams between probe-lit and lightmapped pieces would show.
    static readonly string[] Architecture =
    {
        "Pipe", "Rail", "Trim", "Beam", "Tile", "Panel", "Wall", "Floor", "Baseboard", "Skirting", "Strip", "Moulding",
        "Molding", "Cornice", "Step", "Stair", "Curb", "Kerb", "Ledge", "Pillar", "Column", "Duct", "Cable", "Wire",
        "Gutter", "Plank", "Brick", "Slab", "Shell", "Frame", "Edge", "Border", "Line", "Seam", "Cap", "Ceiling",
    };

    static bool Small(Renderer r)
    {
        var mf = r.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return false;
        Vector3 s = Vector3.Scale(mf.sharedMesh.bounds.size, r.transform.lossyScale);
        float[] d = { Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z) };
        Array.Sort(d);
        if (d[2] > SmallSize) return false;
        if (d[0] < 0.06f && d[2] > 0.3f) return false;          // thin and flat: a tile, a plate, a trim
        string n = r.gameObject.name + "/" + (r.transform.parent != null ? r.transform.parent.name : "");
        foreach (string a in Architecture)
            if (n.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0 && !n.Contains("Light") && !n.Contains("Lamp")) return false;
        return true;
    }

    static bool Emissive(Renderer r)
    {
        if (r.GetComponent("BakeryLightMesh") != null) return true;
        foreach (Material m in r.sharedMaterials)
        {
            if (m == null) continue;
            if (m.IsKeywordEnabled("_EMISSION") && (m.globalIlluminationFlags & MaterialGlobalIlluminationFlags.EmissiveIsBlack) == 0) return true;
        }
        return false;
    }

    static Vector3 Centre(Renderer r)
    {
        var mf = r.GetComponent<MeshFilter>();
        return mf != null && mf.sharedMesh != null ? r.transform.TransformPoint(mf.sharedMesh.bounds.center) : r.transform.position;
    }

    static bool Near(Dictionary<Vector3Int, List<Vector3>> cells, Vector3 c)
    {
        var k = Vector3Int.FloorToInt(c / ProbeReach);
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                    if (cells.TryGetValue(k + new Vector3Int(x, y, z), out var l))
                        foreach (Vector3 p in l) if ((p - c).sqrMagnitude <= ProbeReach * ProbeReach) return true;
        return false;
    }

    static string Area(Transform t)
    {
        string p = PathOf(t);
        string[] parts = p.Split('/');
        return string.Join("/", parts.Take(Math.Min(3, parts.Length - 1)));
    }

    static string Write(StringBuilder log)
    {
        string text = log.ToString();
        try { System.IO.Directory.CreateDirectory("Temp/GillaBridge"); System.IO.File.WriteAllText("Temp/GillaBridge/bakesetup.txt", text); } catch (Exception) { }
        return text;
    }

    private static string PathOf(Transform t)
    {
        string s = t != null ? t.name : "";
        for (Transform p = t != null ? t.parent : null; p != null; p = p.parent) s = p.name + "/" + s;
        return s;
    }
}

// Keeps Main.unity under GitHub's 100 MB a file: after every light probe bake Bakery keeps a second copy of
// every probe in the scene (ftLightmapsStorage.prevBakedProbes / prevBakedProbePos: ~400 bytes a probe as
// text, over 20 MB at 50,000 probes). That copy is editor-only and only read by a sector-only bake (baking
// one BakerySector, keeping the other sectors' probes); a full Render never reads it, and the probes
// themselves are in the scene's lighting data (Main/LightingData.asset). So, while the scene has no BakerySector, the copy is
// emptied whenever the scene's saved.
[InitializeOnLoad]
public static class GillaBakeryProbeCopy
{
    static GillaBakeryProbeCopy()
    {
        EditorSceneManager.sceneSaving += OnSaving;
    }

    private static void OnSaving(UnityEngine.SceneManagement.Scene scene, string path)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        bool sectors = false;
        var storages = new List<ftLightmapsStorage>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.GetComponentInChildren<BakerySector>(true) != null) sectors = true;
            storages.AddRange(root.GetComponentsInChildren<ftLightmapsStorage>(true));
        }
        if (sectors) return;
        foreach (ftLightmapsStorage s in storages)
        {
            if (s == null) continue;
            int n = s.prevBakedProbes != null ? s.prevBakedProbes.Length : 0;
            if (n == 0 && (s.prevBakedProbePos == null || s.prevBakedProbePos.Length == 0)) continue;
            s.prevBakedProbes = null;
            s.prevBakedProbePos = null;
            Debug.Log("[GillaBakeSetup] emptied Bakery's spare copy of " + n + " light probes before saving " + scene.name + " (it's only for sector bakes; the probes are in its lighting data)");
        }
    }
}
