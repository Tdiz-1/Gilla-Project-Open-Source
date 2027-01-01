// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update, Halls and the Backrooms: the two things the Christmas build has there that Main was missing.
// The rest of their Christmas dressing (WinterMaps/School1, School2, Backrooms1, Backrooms2 and
// WinterFacility/EveryRoomBackrooms) is already in Main through the Xmas_WinterMaps and Xmas_WinterFacility prefabs.
// - Vending machines: all 20 panels (material slot 2) given the Christmas build's red or green
//   (Assets/Xmas/Material/Gilla_VendPanelXmasRed / Gilla_VendPanelXmasGreen, URP Unlit), machine by machine as it has them.
//   Each machine is found by its hierarchy path and where it stands. The panel it had is written to the log.
// - Places (GillaPlaces): the WinterMaps groups switched on and off with their place, as in the Christmas build:
//   SANDBOX + Sandbox1; DON'T SPLASH + Splash2, Splash1; BE THE MONSTER's maps + Plant2, School1, Backrooms1, Plant1,
//   School2, Backrooms2, Cave2; the base + Facility1. Each points into the Xmas_WinterMaps prefab instance in Main.
//   (The Christmas build also has one empty entry there; it does nothing, so it isn't copied, and empty entries in
//   those four places are dropped.)
// Never touches lights, light probes, lightmaps or Bakery. Run again and it changes nothing more.
// Run it again after GillaXmasPlace / GillaXmasIntegrate (they remake the WinterMaps instance, which empties those Places entries).
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GillaXmasHallsBackrooms
{
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string RedPath = "Assets/Xmas/Material/Gilla_VendPanelXmasRed.mat";
    private const string GreenPath = "Assets/Xmas/Material/Gilla_VendPanelXmasGreen.mat";
    private const string WinterMapsPrefab = "Assets/Xmas/Prefabs/Xmas_WinterMaps.prefab";
    private const string Tag = "[XmasHallsBackrooms] ";
    private const int PanelSlot = 2;
    private const float Near = 0.3f;   // the two closest machines stand 1.1 m apart

    private struct Vend
    {
        public readonly string path;
        public readonly Vector3 at;
        public readonly bool red;

        public Vend(string path, float x, float y, float z, bool red)
        {
            this.path = path;
            at = new Vector3(x, y, z);
            this.red = red;
        }
    }

    // The Christmas build's vending machines (the VendingMachine renderer's world position) and their panel colour.
    private static readonly Vend[] Vends =
    {
        new Vend("Gilla_NewBase/ModeBackrooms/ModeBackroomsOffice/ModeBackroomsOfficeProps/Gilla_VendingMachine/VendingMachine", 363.370f, -18.000f, 106.400f, true),
        new Vend("Gilla_NewBase/ModeMap/Props/Gilla_VendingMachine/VendingMachine", 235.500f, 2.200f, 100.420f, false),
        new Vend("Gilla_NewBase/ModeMap/Props/Gilla_VendingMachine/VendingMachine", 236.600f, 2.200f, 100.420f, true),
        new Vend("Gilla_NewBase/ModeMap/Props/Gilla_VendingMachine/VendingMachine", 243.400f, 2.200f, 100.420f, false),
        new Vend("Gilla_NewBase/ModeMap/Props/Gilla_VendingMachine/VendingMachine", 260.600f, 2.200f, 133.580f, true),
        new Vend("Gilla_NewBase/ModeMap/Props/Gilla_VendingMachine/VendingMachine", 261.000f, 2.200f, 114.580f, false),
        new Vend("Gilla_NewBase/ModeMap/Props/Gilla_VendingMachine/VendingMachine", 264.900f, -4.400f, 90.420f, true),
        new Vend("Gilla_NewBase/ModeMap/Props/Gilla_VendingMachine/VendingMachine", 266.000f, -4.400f, 90.420f, false),
        new Vend("Gilla_NewBase/ModeSchool/ModeSchoolProps/Gilla_VendingMachine/VendingMachine", 588.300f, 0.000f, 75.300f, false),
        new Vend("Gilla_NewBase/ModeSchool/ModeSchoolProps/Gilla_VendingMachine/VendingMachine", 608.600f, 0.000f, 120.300f, true),
        new Vend("Gilla_NewBase/Tunnels/Backrooms/BackroomsSlanted/BackroomsSlantedProps/Gilla_VendingMachine/VendingMachine", -60.345f, -19.781f, 75.500f, true),
        new Vend("Gilla_NewBase/Tunnels/DistrictProps/Gilla_VendingMachine/VendingMachine", 70.000f, -4.400f, 186.920f, true),
        new Vend("Gilla_NewBase/Tunnels/StoreProps/Gilla_VendingMachine/VendingMachine", -47.530f, -9.400f, 133.200f, false),
        new Vend("Gilla_NewBase/Tunnels/StoreProps/Gilla_VendingMachine/VendingMachine", -22.530f, -4.400f, 136.800f, true),
        new Vend("Gilla_NewBase/Tunnels/StoreProps/Gilla_VendingMachine/VendingMachine", -21.400f, -4.400f, 123.580f, false),
        new Vend("Gilla_NewBase/Tunnels/StoreProps/Gilla_VendingMachine/VendingMachine", -12.530f, -4.400f, 134.400f, true),
        new Vend("Gilla_NewBase/Tunnels/StoreProps/Gilla_VendingMachine/VendingMachine", -12.530f, -4.400f, 145.200f, false),
        new Vend("Gilla_NewBase/Tunnels/StoreProps/Gilla_VendingMachine/VendingMachine", 8.600f, -4.400f, 133.470f, false),
        new Vend("Gilla_NewBase/Tunnels/StoreProps/Gilla_VendingMachine/VendingMachine", 18.400f, -4.400f, 114.580f, true),
        new Vend("Gilla_NewBase/Tunnels/StoreProps/Gilla_VendingMachine/VendingMachine", 19.500f, -4.400f, 114.580f, false),
    };

    private struct PlaceRoots
    {
        public readonly string place;
        public readonly int index;
        public readonly string[] groups;

        public PlaceRoots(string place, int index, params string[] groups)
        {
            this.place = place;
            this.index = index;
            this.groups = groups;
        }
    }

    // GillaPlaces places (name, index in the Christmas build) and the WinterMaps groups it switches with them.
    private static readonly PlaceRoots[] Roots =
    {
        new PlaceRoots("SANDBOX", 0, "Sandbox1"),
        new PlaceRoots("DON'T SPLASH", 1, "Splash2", "Splash1"),
        new PlaceRoots("BE THE MONSTER's maps", 3, "Plant2", "School1", "Backrooms1", "Plant1", "School2", "Backrooms2", "Cave2"),
        new PlaceRoots("the base", 4, "Facility1"),
    };

    private static int changes;
    private static int warnings;

    [MenuItem("Gilla/Xmas/Halls and Backrooms Christmas (vending panels, Places)")]
    public static void Menu()
    {
        if (EditorApplication.isPlaying) { Debug.LogError(Tag + "not in play mode"); return; }
        if (SceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        Apply(false);
    }

    // Batch: -executeMethod GillaXmasHallsBackrooms.Run (opens Main, applies, saves). Audio muted.
    public static void Run()
    {
        EditorUtility.audioMasterMute = true;
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Apply(true);
    }

    private static void Apply(bool save)
    {
        changes = 0;
        warnings = 0;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            Debug.LogError(Tag + "open " + ScenePath + " first (the active scene is " + scene.path + ")");
            return;
        }
        VendingPanels(scene);
        PlacesRoots(scene);
        if (changes > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (save) EditorSceneManager.SaveScene(scene);
        }
        Debug.Log(Tag + "DONE " + changes + " changes" + (warnings > 0 ? " (" + warnings + " warnings)" : ""));
    }

    private static void Warn(string message)
    {
        warnings++;
        Debug.LogWarning(Tag + message);
    }

    private static string PathOf(Transform t)
    {
        string p = t.name;
        for (Transform u = t.parent; u != null; u = u.parent) p = u.name + "/" + p;
        return p;
    }

    private static bool IsPanel(Material m)
    {
        return m != null && m.name.Contains("VendPanel");
    }

    private static void VendingPanels(Scene scene)
    {
        var red = AssetDatabase.LoadAssetAtPath<Material>(RedPath);
        var green = AssetDatabase.LoadAssetAtPath<Material>(GreenPath);
        if (red == null || green == null)
        {
            Warn("vending panels skipped: missing " + (red == null ? RedPath + " " : "") + (green == null ? GreenPath : ""));
            return;
        }
        var byPath = new Dictionary<string, List<MeshRenderer>>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.gameObject.name != "VendingMachine") continue;
                string p = PathOf(r.transform);
                if (!byPath.TryGetValue(p, out List<MeshRenderer> list)) byPath[p] = list = new List<MeshRenderer>();
                list.Add(r);
            }
        }
        foreach (Vend v in Vends)
        {
            MeshRenderer best = null;
            float bestD = float.MaxValue;
            if (byPath.TryGetValue(v.path, out List<MeshRenderer> list))
            {
                foreach (MeshRenderer r in list)
                {
                    float d = Vector3.Distance(r.transform.position, v.at);
                    if (d < bestD) { bestD = d; best = r; }
                }
            }
            string where = v.path + " at " + v.at;
            if (best == null || bestD > Near)
            {
                Warn("no vending machine at " + where + (best != null ? " (nearest " + bestD.ToString("0.00") + " m away)" : ""));
                continue;
            }
            Material want = v.red ? red : green;
            Material[] mats = best.sharedMaterials;
            if (mats.Length <= PanelSlot)
            {
                Warn(where + ": only " + mats.Length + " material slots, left as it is");
                continue;
            }
            Material had = mats[PanelSlot];
            if (had == want) continue;
            if (!IsPanel(had))
            {
                Warn(where + ": slot " + PanelSlot + " is " + (had != null ? had.name : "empty") + ", not a vending panel; left as it is");
                continue;
            }
            mats[PanelSlot] = want;
            best.sharedMaterials = mats;
            EditorUtility.SetDirty(best);
            changes++;
            Debug.Log(Tag + "vending panel " + where + ": " + had.name + " -> " + want.name);
        }
    }

    private static Transform FindWinterMaps(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(go)) continue;
                if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) == WinterMapsPrefab) return t;
            }
        }
        return null;
    }

    private static void PlacesRoots(Scene scene)
    {
        GillaPlaces places = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            places = root.GetComponentInChildren<GillaPlaces>(true);
            if (places != null) break;
        }
        if (places == null) { Warn("Places skipped: no GillaPlaces in the scene"); return; }
        Transform winter = FindWinterMaps(scene);
        if (winter == null) { Warn("Places skipped: no " + WinterMapsPrefab + " instance in the scene (run GillaXmasPlace first)"); return; }

        var so = new SerializedObject(places);
        SerializedProperty list = so.FindProperty("places");
        foreach (PlaceRoots pr in Roots)
        {
            int index = -1;
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == pr.place) { index = i; break; }
            }
            if (index < 0)
            {
                if (pr.index < list.arraySize)
                {
                    index = pr.index;
                    Warn("no place named \"" + pr.place + "\"; using places[" + index + "] (" + list.GetArrayElementAtIndex(index).FindPropertyRelative("name").stringValue + ")");
                }
                else
                {
                    Warn("no place named \"" + pr.place + "\"; its groups left out");
                    continue;
                }
            }
            SerializedProperty roots = list.GetArrayElementAtIndex(index).FindPropertyRelative("roots");
            // empty entries (left behind when GillaXmasPlace remade the WinterMaps instance) do nothing: drop them
            for (int j = roots.arraySize - 1; j >= 0; j--)
            {
                if (roots.GetArrayElementAtIndex(j).objectReferenceValue != null) continue;
                roots.DeleteArrayElementAtIndex(j);
                changes++;
                Debug.Log(Tag + "Places \"" + pr.place + "\" (places[" + index + "]): empty root entry " + j + " removed");
            }
            foreach (string g in pr.groups)
            {
                Transform t = winter.Find(g);
                if (t == null) { Warn("no " + winter.name + "/" + g + " for " + pr.place); continue; }
                bool there = false;
                for (int j = 0; j < roots.arraySize; j++)
                {
                    if (roots.GetArrayElementAtIndex(j).objectReferenceValue == t.gameObject) { there = true; break; }
                }
                if (there) continue;
                int at = roots.arraySize;
                roots.arraySize = at + 1;
                roots.GetArrayElementAtIndex(at).objectReferenceValue = t.gameObject;
                changes++;
                Debug.Log(Tag + "Places \"" + pr.place + "\" (places[" + index + "]): + " + winter.name + "/" + g + " (roots " + (at + 1) + ")");
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
