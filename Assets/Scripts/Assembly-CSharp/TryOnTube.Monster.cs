// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL and its ARM64): TryOnTube's monster on show. On GILLA-LAB's
// MONSTERS tab the tube shows the monster you'd play as (MonsterDisplay.Make(e, true): its model alone, its
// right hand held up) in place of the little ape, in a skin (GillaMonsterSkins), sized to 1.2 times the
// little ape's height (at most 0.6 m across), its feet where the little ape's are, floating and turning the same.
using System.Collections.Generic;
using UnityEngine;

public partial class TryOnTube
{
    private Vector3 monsterRest;
    private Quaternion monsterRestTurn;
    private bool rested;
    // The monster on show (null: the little ape is).
    private MonsterDisplay monster;
    private MonsterCatalog.Entry monsterShown;
    private int skinShown;

    // The monster on show (its catalog name), or "you" when it's the little ape.
    public string Showing
    {
        get { return monster != null && monsterShown != null ? monsterShown.name : "you"; }
    }

    // The skin of the monster on show (0 when it's the little ape).
    public int ShowingSkin
    {
        get { return monster != null ? skinShown : 0; }
    }

    // RECOVERY: kept for project callers (not in build): CosmeticTerminal still sets the skin after ShowMonster.
    public void SkinMonster(int skin)
    {
        ShowMonster(monsterShown, skin);
    }

    // Shows this monster (in this GillaMonsterSkins skin; 0: its own look) in the tube in place of the little
    // ape (null: the little ape again).
    public void ShowMonster(MonsterCatalog.Entry e, int skin = 0)
    {
        if (monsterShown == e && skinShown == skin && (e == null || monster != null)) return;
        monsterShown = e;
        skinShown = skin;
        if (monster != null)
        {
            Destroy(monster.gameObject);
        }
        monster = null;
        if (ape == null) return;
        Rest();
        if (e != null)
        {
            monster = MonsterDisplay.Make(e, true);
        }
        if (monster == null)
        {
            ape.gameObject.SetActive(true);
            return;
        }
        if (skin >= 1)
        {
            GillaMonsterSkins.Apply(monster.gameObject, skin);
        }
        // The little ape's size and footing at rest, measured with it out for a moment.
        ape.gameObject.SetActive(true);
        ape.transform.SetLocalPositionAndRotation(apeRest, apeRestTurn);
        Bounds little = Round(ape.gameObject);
        ape.gameObject.SetActive(false);

        Transform t = monster.transform;
        t.SetParent(ape.transform.parent, false);
        t.SetLocalPositionAndRotation(apeRest, apeRestTurn);
        int layer = ape.gameObject.layer;
        foreach (Transform part in monster.GetComponentsInChildren<Transform>(true))
        {
            part.gameObject.layer = layer;
        }
        foreach (Renderer r in monster.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Bounds big = MonsterDisplay.Posed(monster.gameObject);
        float tall = little.size.y * 1.2f / Mathf.Max(big.size.y, 0.01f);
        float wide = 0.6f / Mathf.Max(Mathf.Max(big.size.x, big.size.z), 0.01f);
        t.localScale = Vector3.one * Mathf.Min(tall, wide);
        // Its feet where the little ape's are, its middle over the little ape's.
        big = MonsterDisplay.Posed(monster.gameObject);
        t.position += new Vector3(little.center.x - big.center.x, little.min.y - big.min.y, little.center.z - big.center.z);
        monsterRest = t.localPosition;
        monsterRestTurn = t.localRotation;
        Float();
    }

    // Everything drawn of it, in the world.
    private static Bounds Round(GameObject go)
    {
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        bool any = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (!any)
            {
                b = r.bounds;
                any = true;
            }
            else
            {
                b.Encapsulate(r.bounds);
            }
        }
        return b;
    }

    // RECOVERY: kept for project callers (not in build): CosmeticTerminal.Lab still makes its monster from this.
    // A still copy of a monster for showing:
    // made under an inactive parent so none of its scripts wake, then stripped to its bones and
    // renderers, posed on its idle animation's first frame. Null if it has no prefab.
    internal static GameObject MonsterModel(MonsterCatalog.Entry e)
    {
        if (e == null || e.prefab == null) return null;
        GameObject holder = new GameObject("MonsterShowHolder");
        holder.SetActive(false);
        GameObject go = Instantiate(e.prefab, holder.transform, false);
        go.name = "Show_" + e.name;
        Strip(go);
        go.transform.SetParent(null, false);
        Destroy(holder);
        Animator anim = go.GetComponentInChildren<Animator>(true);
        if (anim != null)
        {
            AnimationClip idle = null;
            RuntimeAnimatorController rc = anim.runtimeAnimatorController;
            if (rc != null)
            {
                AnimationClip[] clips = rc.animationClips;
                for (int i = 0; i < clips.Length && idle == null; i++)
                {
                    if (clips[i] != null && clips[i].name.IndexOf("Idle", System.StringComparison.OrdinalIgnoreCase) >= 0) idle = clips[i];
                }
                if (idle == null && clips.Length > 0) idle = clips[0];
            }
            Vector3 at = anim.transform.localPosition;
            Quaternion turn = anim.transform.localRotation;
            if (idle != null)
            {
                idle.SampleAnimation(anim.gameObject, 0f);
            }
            anim.transform.localPosition = at;
            anim.transform.localRotation = turn;
            anim.enabled = false;
        }
        SkinnedMeshRenderer[] skins = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skins.Length; i++)
        {
            skins[i].updateWhenOffscreen = true;
        }
        return go;
    }

    // Takes everything but its looks off a monster copy: scripts (its own and the networking's), physics,
    // sound, lights and effects.
    // RECOVERY: kept for project callers (not in build), with MonsterModel.
    private static void Strip(GameObject go)
    {
        List<Component> left = new List<Component>();
        for (int pass = 0; pass < 4; pass++)
        {
            go.GetComponentsInChildren(true, left);
            bool more = false;
            for (int i = 0; i < left.Count; i++)
            {
                Component c = left[i];
                if (c == null || Keep(c)) continue;
                // Scripts first (they may need the rest), the networking object last of the scripts,
                // joints before bodies.
                bool now;
                if (pass == 0) now = c is MonoBehaviour && !(c is Fusion.NetworkObject);
                else if (pass == 1) now = c is MonoBehaviour || c is Joint;
                else now = true;
                if (!now)
                {
                    more = true;
                    continue;
                }
                DestroyImmediate(c);
            }
            left.Clear();
            if (!more && pass >= 2) break;
        }
        ParticleSystem[] ps = go.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < ps.Length; i++)
        {
            ps[i].gameObject.SetActive(false);
        }
        Light[] lights = go.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            lights[i].enabled = false;
        }
    }

    private static bool Keep(Component c)
    {
        return c is Transform || c is Renderer || c is MeshFilter || c is Animator || c is ParticleSystem
            || c is Light || c is LODGroup;
    }
}
