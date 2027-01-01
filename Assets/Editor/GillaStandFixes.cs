// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Stand fixes for the open scene (Main), found by hierarchy path; run from Gilla/Xmas/Apply Stand Fixes.
// - The monster shop's Robot and Pickaxe put where the Christmas build has them on their stands (ours sat off
//   the plinth's middle: by 0.05 and 0.08, in their parents' units).
// - The ApeIdle left on the bundles room's Boss and VIP taken off: StandShow replaced it there (and only switched
//   it off as the game started), so it was a second animation script on the figure doing nothing.
// Every change is logged and undoable (Edit > Undo Gilla Stand Fixes); anything not found is skipped and logged.
// Running it again changes nothing that's already right. The scene is marked changed but not saved.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GillaStandFixes
{
    private const string Tag = "[GillaStandFixes] ";
    private const string UndoName = "Gilla Stand Fixes";

    private struct Move
    {
        public string path;
        public Vector3 to;
    }

    // Local positions, from the Christmas build's scene.
    private static readonly Move[] Moves =
    {
        new Move { path = "NewBaseDevices/ModeLobby/MonsterShop/Stand Robot/Monster Robot/Robot", to = new Vector3(0.017100424f, 0.063811064f, 0.012464003f) },
        new Move { path = "NewBaseDevices/ModeLobby/MonsterShop/Stand Pickaxe/Monster Pickaxe/Pickaxe", to = new Vector3(-0.012178691f, -0.009742558f, -0.13688178f) },
    };

    // Figures whose ApeIdle StandShow replaced.
    private static readonly string[] NoApeIdle =
    {
        "ShopFit/Decor/BundlesRoom/Stands/Stand Boss/Bundle Boss/Boss",
        "ShopFit/Decor/BundlesRoom/Stands/Stand VIP/Bundle VIP/VIP",
    };

    [MenuItem("Gilla/Xmas/Apply Stand Fixes")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning(Tag + "the game is playing: stop it first. Nothing changed.");
            return;
        }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogWarning(Tag + "no scene open. Nothing changed.");
            return;
        }
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(UndoName);
        int changed = 0;
        int skipped = 0;

        foreach (Move m in Moves)
        {
            GameObject go = Find(scene, m.path);
            if (go == null)
            {
                skipped++;
                continue;
            }
            Transform t = go.transform;
            Vector3 was = t.localPosition;
            if ((was - m.to).sqrMagnitude < 1e-12f)
            {
                Debug.Log(Tag + m.path + ": already at " + Show(m.to) + ", left as it is.", go);
                continue;
            }
            Undo.RecordObject(t, UndoName);
            t.localPosition = m.to;
            if (PrefabUtility.IsPartOfPrefabInstance(t))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            }
            Debug.Log(Tag + m.path + ": local position " + Show(was) + " -> " + Show(m.to), go);
            changed++;
        }

        HashSet<GameObject> done = new HashSet<GameObject>();
        foreach (string path in NoApeIdle)
        {
            GameObject go = Find(scene, path);
            if (go == null)
            {
                skipped++;
                continue;
            }
            done.Add(go);
            ApeIdle[] idles = go.GetComponents<ApeIdle>();
            if (idles.Length == 0)
            {
                Debug.Log(Tag + path + ": no ApeIdle on it, nothing to do.", go);
                continue;
            }
            if (go.GetComponent<StandShow>() == null)
            {
                // without a StandShow the ApeIdle is all the motion it has: not ours to take off
                Debug.LogWarning(Tag + path + ": has no StandShow, so its ApeIdle is left on. Skipped.", go);
                skipped++;
                continue;
            }
            foreach (ApeIdle idle in idles)
            {
                if (TakeOff(idle, path))
                {
                    changed++;
                }
                else
                {
                    skipped++;
                }
            }
        }

        // any other figure with both on it: only reported (not on the list above, so left alone)
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (StandShow show in root.GetComponentsInChildren<StandShow>(true))
            {
                if (done.Contains(show.gameObject)) continue;
                if (show.GetComponent<ApeIdle>() == null) continue;
                Debug.Log(Tag + "note: " + PathOf(show.transform) + " has both StandShow and ApeIdle (StandShow switches the ApeIdle off when the game starts). Not changed.", show);
            }
        }

        Undo.CollapseUndoOperations(group);
        if (changed > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }
        Debug.Log(Tag + "done in " + scene.name + ": " + changed + " change(s), " + skipped + " skipped. The scene is not saved.");
    }

    // Takes an ApeIdle off its figure (undoably); one that comes with a prefab and can't come off an instance is
    // switched off instead.
    private static bool TakeOff(ApeIdle idle, string path)
    {
        GameObject go = idle.gameObject;
        bool fromPrefab = PrefabUtility.IsPartOfPrefabInstance(idle) && !PrefabUtility.IsAddedComponentOverride(idle);
        if (!fromPrefab)
        {
            try
            {
                bool wasOn = idle.enabled;
                Undo.DestroyObjectImmediate(idle);
                Debug.Log(Tag + path + ": removed ApeIdle (it was " + (wasOn ? "enabled" : "disabled") + ").", go);
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning(Tag + path + ": couldn't remove ApeIdle (" + e.Message + "); switching it off instead.", go);
            }
        }
        if (idle == null)
        {
            return false;
        }
        if (!idle.enabled)
        {
            Debug.Log(Tag + path + ": ApeIdle comes with its prefab and is already off, left as it is.", go);
            return false;
        }
        Undo.RecordObject(idle, UndoName);
        idle.enabled = false;
        if (PrefabUtility.IsPartOfPrefabInstance(idle))
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(idle);
        }
        Debug.Log(Tag + path + ": switched ApeIdle off (it comes with its prefab, so it can't be removed here).", go);
        return true;
    }

    // The one object at a hierarchy path in the scene, inactive ones too (null, logged, if there's none or more
    // than one).
    private static GameObject Find(Scene scene, string path)
    {
        string[] names = path.Split('/');
        List<Transform> at = new List<Transform>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == names[0]) at.Add(root.transform);
        }
        for (int i = 1; i < names.Length && at.Count > 0; i++)
        {
            List<Transform> next = new List<Transform>();
            foreach (Transform t in at)
            {
                for (int c = 0; c < t.childCount; c++)
                {
                    Transform child = t.GetChild(c);
                    if (child.name == names[i]) next.Add(child);
                }
            }
            at = next;
        }
        if (at.Count == 0)
        {
            Debug.LogWarning(Tag + "not found, skipped: " + path);
            return null;
        }
        if (at.Count > 1)
        {
            Debug.LogWarning(Tag + at.Count + " objects at " + path + " (which one is meant is unclear), skipped.");
            return null;
        }
        return at[0].gameObject;
    }

    private static string PathOf(Transform t)
    {
        string path = t.name;
        for (Transform p = t.parent; p != null; p = p.parent)
        {
            path = p.name + "/" + path;
        }
        return path;
    }

    private static string Show(Vector3 v)
    {
        return "(" + v.x.ToString("R") + ", " + v.y.ToString("R") + ", " + v.z.ToString("R") + ")";
    }
}
