// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: puts the winter dressing (Assets/Xmas/Prefabs, cut out of the Christmas build's scene)
// into Main, where the Christmas build had it. For each prefab in GillaXmasPlacement.json:
// - under its parent (by hierarchy path; the scene's root group "ChristmasUpdate" when it had none), at the
//   world position, rotation and size it had, or exactly where the object it replaces stands (placeAt);
// - the objects it replaces switched off (deactivate: never deleted, so Remove puts them back);
// - its links to things already in our scene (window glass, TV screens, a pod's head, the shop keys'
//   fingertips) pointed at our objects, the nearest of that path to where the Christmas build had them;
// - its baked lights given a matching Bakery Point Light (the realtime ones are left as they are).
// It also builds lightmap UVs for the meshes rebuilt out of the static batches (Assets/Xmas/Mesh/Unbatched),
// whose own were lost to the batching. Nothing is baked: lighting is the user's to bake.
// Run again and it replaces what it placed before. Remove takes it all out again.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GillaXmasPlace
{
    public const string ScenePath = "Assets/Scenes/Main.unity";
    private const string DataPath = "Assets/Editor/Xmas/GillaXmasPlacement.json";
    private const string RootName = "ChristmasUpdate";
    private const string UnbatchedFolder = "Assets/Xmas/Mesh/Unbatched";

    [Serializable] private class Fixup
    {
        public string go;
        public long compFid;
        public string compKind;
        public string prop;
        public string targetPath;
        public string targetKind;
        public float[] targetWorld;
    }

    [Serializable] private class Item
    {
        public string prefab;
        public string name;
        public string parentPath;
        public float[] worldPos;
        public float[] worldRot;
        public float[] lossyScale;
        public string placeAt;
        public string[] deactivate;
        public Fixup[] fixups;
    }

    [Serializable] private class Data
    {
        public Item[] items;
    }

    private static int warnings;

    [MenuItem("Gilla/Xmas/Place Christmas Dressing")]
    public static void PlaceMenu()
    {
        Place(false);
    }

    [MenuItem("Gilla/Xmas/Remove Christmas Dressing")]
    public static void RemoveMenu()
    {
        Remove(false);
    }

    // Batch mode: -executeMethod GillaXmasPlace.Run (opens Main, places, builds UVs, saves).
    public static void Run()
    {
        EditorUtility.audioMasterMute = true;
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        BuildLightmapUVs();
        Place(true);
    }

    public static void RunRemove()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Remove(true);
    }

    private static Data Load()
    {
        string json = File.ReadAllText(DataPath);
        return JsonUtility.FromJson<Data>(json);
    }

    public static void Place(bool save)
    {
        warnings = 0;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            Debug.LogError("[Xmas] open " + ScenePath + " first (the active scene is " + scene.path + ")");
            return;
        }
        Data data = Load();
        Remove(false);
        GameObject root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        int placed = 0;
        foreach (Item it in data.items)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(it.prefab);
            if (prefab == null) { Warn("missing prefab " + it.prefab); continue; }
            Transform parent = string.IsNullOrEmpty(it.parentPath) ? root.transform : Find(scene, it.parentPath, null);
            if (parent == null) { Warn(it.name + ": parent not found: " + it.parentPath); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.name = it.name;
            go.transform.SetParent(parent, false);
            Vector3 pos = V(it.worldPos);
            Quaternion rot = new Quaternion(it.worldRot[0], it.worldRot[1], it.worldRot[2], it.worldRot[3]);
            if (!string.IsNullOrEmpty(it.placeAt))
            {
                Transform at = Find(scene, it.placeAt, pos);
                if (at != null)
                {
                    pos = at.position;
                    rot = at.rotation;
                }
                else Warn(it.name + ": placeAt not found (using the Christmas build's spot): " + it.placeAt);
            }
            go.transform.SetPositionAndRotation(pos, rot);
            Vector3 want = V(it.lossyScale);
            Vector3 ps = parent.lossyScale;
            go.transform.localScale = new Vector3(want.x / NonZero(ps.x), want.y / NonZero(ps.y), want.z / NonZero(ps.z));
            foreach (string off in it.deactivate ?? new string[0])
            {
                Transform t = Find(scene, off, null);
                if (t == null) { Warn(it.name + ": nothing to switch off at " + off); continue; }
                if (t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(false);
                    Debug.Log("[Xmas] switched off " + off + " (for " + it.name + ")");
                }
            }
            foreach (Fixup f in it.fixups ?? new Fixup[0]) Link(scene, go, it, f);
            AddBakeryLights(go);
            placed++;
            Debug.Log("[Xmas] placed " + it.name + " under " + (string.IsNullOrEmpty(it.parentPath) ? RootName : it.parentPath));
        }
        Screens(scene, true);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[Xmas] placed " + placed + " of " + data.items.Length + " (" + warnings + " warnings)");
        if (save)
        {
            EditorSceneManager.SaveScene(scene);
            long size = new FileInfo(ScenePath).Length;
            Debug.Log("[Xmas] saved " + ScenePath + " (" + (size / (1024f * 1024f)).ToString("0.0") + " MB)");
        }
    }

    public static void Remove(bool save)
    {
        Scene scene = SceneManager.GetActiveScene();
        Data data = Load();
        var names = new HashSet<string>(data.items.Select(i => i.name));
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            if (r.name == RootName)
            {
                UnityEngine.Object.DestroyImmediate(r);
            }
        }
        foreach (Item it in data.items)
        {
            if (!string.IsNullOrEmpty(it.parentPath))
            {
                Transform parent = Find(scene, it.parentPath, null);
                if (parent != null)
                {
                    for (int i = parent.childCount - 1; i >= 0; i--)
                    {
                        Transform c = parent.GetChild(i);
                        if (c.name == it.name && PrefabUtility.IsPartOfPrefabInstance(c.gameObject)) UnityEngine.Object.DestroyImmediate(c.gameObject);
                    }
                }
            }
            foreach (string off in it.deactivate ?? new string[0])
            {
                Transform t = Find(scene, off, null);
                if (t != null && !t.gameObject.activeSelf) t.gameObject.SetActive(true);
            }
        }
        Screens(scene, false);
        EditorSceneManager.MarkSceneDirty(scene);
        if (save) EditorSceneManager.SaveScene(scene);
    }

    // ---- the shop's screens -------------------------------------------------------------------------
    // The Christmas build sells its bundles beside their stands: the Elf's by Stand 9 (where the Elf stand goes),
    // the Snowman's by Stand 8 (the Snowman stand's), the Santa's on the VIP island's screen (the VIP's own moves
    // to the new VIP corner's screen); and the SKEWER on a screen of its own in front of its stand. Our screens 8
    // and 9 were blank. Remove puts every one back as it was.
    private const string SkewerScreen = "ShopFit/BundleScreen Skewer";
    private static readonly string[][] ScreenBundles =
    {
        // path, Christmas bundle, ours before
        new[] { "ShopFit/BundleScreen 9", "Elf", "" },
        new[] { "ShopFit/BundleScreen 8", "Snowman", "" },
        new[] { "ShopFit/VipScreen", "Santa", "VIP" },
    };

    private static void Screens(Scene scene, bool christmas)
    {
        foreach (string[] s in ScreenBundles)
        {
            Transform t = Find(scene, s[0], null);
            Component c = t != null ? t.GetComponent(TypeNamed("GillaBundleStand")) : null;
            if (c == null) { Warn("no bundle screen at " + s[0]); continue; }
            SetString(c, "bundleName", christmas ? s[1] : s[2]);
            if (christmas) Debug.Log("[Xmas] " + s[0] + " sells the " + s[1] + " bundle");
        }
        Transform old = Find(scene, SkewerScreen, null);
        if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        if (!christmas) return;
        Transform from = Find(scene, "ShopFit/BundleScreen 10", null);
        if (from == null) { Warn("no ShopFit/BundleScreen 10 to copy for the SKEWER's screen"); return; }
        GameObject copy = UnityEngine.Object.Instantiate(from.gameObject, from.parent);
        copy.name = "BundleScreen Skewer";
        copy.SetActive(true);
        // the Christmas build's spot: in front of the SKEWER's stand, facing back into the room
        copy.transform.localPosition = new Vector3(-3.75f, 0.82975f, 9.63f);
        copy.transform.localRotation = new Quaternion(0f, 1f, 0f, -4.371139E-08f);
        Component cs = copy.GetComponent(TypeNamed("GillaBundleStand"));
        if (cs != null)
        {
            SetString(cs, "bundleName", "");
            SetString(cs, "monsterName", "Skewer");
        }
        Debug.Log("[Xmas] made " + SkewerScreen + " (sells the SKEWER)");
    }

    private static void SetString(Component c, string field, string value)
    {
        var so = new SerializedObject(c);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Warn(c.GetType().Name + " has no " + field); return; }
        p.stringValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---- links into our scene ----------------------------------------------------------------------

    private static void Link(Scene scene, GameObject instance, Item it, Fixup f)
    {
        Component comp = ComponentBySourceId(instance, f.compFid);
        if (comp == null) { Warn(it.name + ": no component " + f.compKind + " #" + f.compFid + " on " + f.go); return; }
        Transform target = Find(scene, f.targetPath, V(f.targetWorld));
        if (target == null) { Warn(it.name + ": link target not found: " + f.targetPath); return; }
        UnityEngine.Object value;
        if (f.targetKind == "Transform" || f.targetKind == "GameObject") value = f.targetKind == "Transform" ? (UnityEngine.Object)target : target.gameObject;
        else
        {
            Type type = TypeNamed(f.targetKind);
            value = type != null ? target.GetComponent(type) : null;
        }
        if (value == null) { Warn(it.name + ": " + f.targetPath + " has no " + f.targetKind); return; }
        var so = new SerializedObject(comp);
        SerializedProperty p = so.FindProperty(f.prop);
        if (p == null)
        {
            // an array element past the end: grow the array first
            int dot = f.prop.IndexOf(".Array.data[", StringComparison.Ordinal);
            if (dot > 0)
            {
                SerializedProperty arr = so.FindProperty(f.prop.Substring(0, dot));
                int index = int.Parse(f.prop.Substring(dot + 12).TrimEnd(']'));
                if (arr != null && arr.isArray && arr.arraySize <= index) arr.arraySize = index + 1;
                p = so.FindProperty(f.prop);
            }
        }
        if (p == null || p.propertyType != SerializedPropertyType.ObjectReference) { Warn(it.name + ": no field " + f.prop + " on " + f.compKind); return; }
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[Xmas] " + it.name + "/" + f.go + " " + f.compKind + "." + f.prop + " -> " + f.targetPath);
    }

    private static Component ComponentBySourceId(GameObject instance, long fid)
    {
        foreach (Component c in instance.GetComponentsInChildren<Component>(true))
        {
            if (c == null) continue;
            UnityEngine.Object src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(c);
            if (src == null) continue;
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(src, out string _, out long id) && id == fid) return c;
        }
        return null;
    }

    private static Type TypeNamed(string name)
    {
        Type t = Type.GetType("UnityEngine." + name + ", UnityEngine.CoreModule");
        if (t != null) return t;
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            t = asm.GetType(name) ?? asm.GetType("UnityEngine." + name);
            if (t != null) return t;
        }
        return null;
    }

    // ---- lights -----------------------------------------------------------------------------------

    // A baked Unity light in the dressing gets a Bakery Point Light matching it (Bakery bakes only its own
    // lights). Realtime ones are left alone.
    private static void AddBakeryLights(GameObject go)
    {
        foreach (Light l in go.GetComponentsInChildren<Light>(true))
        {
            if (l.lightmapBakeType != LightmapBakeType.Baked && l.lightmapBakeType != LightmapBakeType.Mixed) continue;
            if (l.type != LightType.Point && l.type != LightType.Spot) continue;
            if (l.GetComponent<BakeryPointLight>() != null) continue;
            var b = l.gameObject.AddComponent<BakeryPointLight>();
            b.UID = Guid.NewGuid().GetHashCode();
            b.color = l.color;
            b.intensity = l.intensity;
            b.cutoff = l.range;
            b.realisticFalloff = true;
            b.falloffMinRadius = 0.25f;   // not 0.01: keeps light probes right by the lamp from blowing out
            b.shadowSpread = 0.05f;
            b.samples = 8;
            if (l.type == LightType.Spot)
            {
                b.projMode = BakeryPointLight.ftLightProjectionMode.Cone;
                b.angle = l.spotAngle;
                b.innerAngle = 0f;
            }
            Debug.Log("[Xmas] Bakery light for " + Path(l.transform) + " (" + l.type + ", " + l.intensity + ", range " + l.range + ")");
        }
    }

    // ---- lightmap UVs -----------------------------------------------------------------------------

    public static void BuildLightmapUVs()
    {
        string[] guids = AssetDatabase.FindAssets("t:Mesh", new[] { UnbatchedFolder });
        int n = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (m == null || !m.isReadable || m.vertexCount == 0) continue;
                Unwrapping.GenerateSecondaryUVSet(m);
                EditorUtility.SetDirty(m);
                n++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Xmas] lightmap UVs built for " + n + " meshes in " + UnbatchedFolder);
    }

    // ---- finding things ---------------------------------------------------------------------------

    // The object at a hierarchy path (inactive ones too). Several with the same path: the nearest to `near`.
    private static Transform Find(Scene scene, string path, Vector3? near)
    {
        if (string.IsNullOrEmpty(path)) return null;
        string[] parts = path.Split('/');
        var found = new List<Transform>();
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            if (r.name != parts[0]) continue;
            Walk(r.transform, parts, 1, found);
        }
        if (found.Count == 0) return null;
        if (found.Count == 1 || near == null) return found[0];
        Vector3 at = near.Value;
        return found.OrderBy(t => (t.position - at).sqrMagnitude).First();
    }

    private static void Walk(Transform t, string[] parts, int i, List<Transform> found)
    {
        if (i == parts.Length) { found.Add(t); return; }
        for (int c = 0; c < t.childCount; c++)
        {
            Transform ch = t.GetChild(c);
            if (ch.name == parts[i]) Walk(ch, parts, i + 1, found);
        }
    }

    private static string Path(Transform t)
    {
        string p = t.name;
        while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }

    private static Vector3 V(float[] a)
    {
        return a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;
    }

    private static float NonZero(float f)
    {
        return Mathf.Abs(f) < 1e-6f ? 1f : f;
    }

    private static void Warn(string s)
    {
        warnings++;
        Debug.LogWarning("[Xmas] " + s);
    }
}
