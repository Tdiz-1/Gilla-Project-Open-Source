// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's monster on show (TryOnTube.ShowMonster / Showing / Rest / Round, fields monsterRest,
// monsterRestTurn, rested, monster, monsterShown): on GILLA-LAB's MONSTERS tab the tube shows the monster
// you'd play as in place of the little ape (MonsterCatalog.Entry.choosable: "show the different monster
// models you can play as as if they were a cosmetic"), the little ape's size, floating and turning the same.
// The model is MonsterDisplay.Make(e, true), as in the build (its model alone, idling, its right hand held
// up to be seen); MonsterModel below is the fallback when that can't make one (a prefab with no Model).
using System.Collections.Generic;
using UnityEngine;

public partial class TryOnTube
{
    private Vector3 monsterRest;
    private Quaternion monsterRestTurn = Quaternion.identity;
    private bool rested;
    // The monster model on show (null: the little ape is).
    private GameObject monster;
    private MonsterCatalog.Entry monsterShown;
    // The little ape's bounds at rest, in its parent's space (measured once, while it's showing).
    private Bounds little;
    private bool littleKnown;

    // The monster on show (its catalog name), or "" when it's the little ape.
    public string Showing
    {
        get { return monsterShown != null && monster != null ? monsterShown.name : ""; }
    }

    // Where the little ape stands, taken once (before it starts floating), whoever asks first.
    private void Rest()
    {
        if (rested) return;
        rested = true;
        if (ape != null)
        {
            apeRest = ape.transform.localPosition;
            apeRestTurn = ape.transform.localRotation;
        }
        monsterRest = apeRest;
        monsterRestTurn = apeRestTurn;
    }

    // Shows this monster in the tube in place of the little ape (null: the little ape again).
    // The monster in the tube in that skin (a GillaMonsterSkins number; 0: its own look).
    public void SkinMonster(int skin)
    {
        if (monster != null)
        {
            GillaMonsterSkins.Apply(monster, skin);
        }
    }

    public void ShowMonster(MonsterCatalog.Entry e)
    {
        if (e == monsterShown && (e == null || monster != null)) return;
        Rest();
        if (monster != null)
        {
            Destroy(monster);
            monster = null;
        }
        monsterShown = null;
        if (e == null || e.prefab == null || ape == null)
        {
            if (ape != null && !ape.gameObject.activeSelf) ape.gameObject.SetActive(true);
            return;
        }
        MonsterDisplay shown = MonsterDisplay.Make(e, true);
        GameObject go = shown != null ? shown.gameObject : MonsterModel(e);
        if (go == null)
        {
            if (!ape.gameObject.activeSelf) ape.gameObject.SetActive(true);
            return;
        }
        Transform apeT = ape.transform;
        // The little ape's size and footing at rest, measured while it's out (it's hidden while a monster is).
        if (!littleKnown && ape.gameObject.activeInHierarchy)
        {
            Vector3 floated = apeT.localPosition;
            Quaternion floatedTurn = apeT.localRotation;
            apeT.localPosition = apeRest;
            apeT.localRotation = apeRestTurn;
            Bounds b = Round(ape.gameObject);
            apeT.localPosition = floated;
            apeT.localRotation = floatedTurn;
            if (b.size.y > 0.01f)
            {
                little = new Bounds(apeT.parent != null ? apeT.parent.InverseTransformPoint(b.center) : b.center,
                    apeT.parent != null ? apeT.parent.InverseTransformVector(b.size) : b.size);
                littleKnown = true;
            }
        }
        Bounds littleNow = little;
        if (littleKnown && apeT.parent != null)
        {
            Vector3 size = apeT.parent.TransformVector(little.size);
            littleNow = new Bounds(apeT.parent.TransformPoint(little.center), new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)));
        }

        Transform t = go.transform;
        t.SetParent(apeT.parent, false);
        t.localPosition = apeRest;
        t.localRotation = apeRestTurn;
        t.localScale = Vector3.one;
        Layer(go, ape.gameObject.layer);
        Bounds big = Measure(go);
        float tall = littleKnown ? littleNow.size.y * 1.15f : 0.35f;
        float wide = ringRadius > 0f ? ringRadius * 1.5f : tall;
        float k = 1f;
        if (big.size.y > 0.0001f) k = tall / big.size.y;
        float across = Mathf.Max(big.size.x, big.size.z) * k;
        if (across > wide && across > 0.0001f) k *= wide / across;
        t.localScale = Vector3.one * k;
        // Its feet where the little ape's are, its middle over the turntable's.
        big = Measure(go);
        Vector3 middle = littleKnown ? littleNow.center : t.position;
        float floor = littleKnown ? littleNow.min.y : t.position.y;
        Vector3 shift = new Vector3(middle.x - big.center.x, floor - big.min.y, middle.z - big.center.z);
        t.position += shift;
        monsterRest = t.localPosition;
        monsterRestTurn = t.localRotation;
        monster = go;
        monsterShown = e;
        ape.gameObject.SetActive(false);
    }

    // What a monster on show takes up: a MonsterDisplay's once posed, else what's drawn of it.
    private static Bounds Measure(GameObject go)
    {
        if (go != null && go.GetComponent<MonsterDisplay>() != null)
        {
            Bounds b = MonsterDisplay.Posed(go);
            if (b.size.sqrMagnitude > 1e-8f)
            {
                return b;
            }
        }
        return Round(go);
    }

    // Everything drawn of it, in the world.
    private static Bounds Round(GameObject go)
    {
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        bool any = false;
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(false);
        for (int i = 0; i < rs.Length; i++)
        {
            Renderer r = rs[i];
            if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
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

    private static void Layer(GameObject go, int layer)
    {
        Transform[] all = go.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            all[i].gameObject.layer = layer;
        }
    }

    // A still copy of a monster for showing (what MonsterDisplay.Make(e, true) gave in the build):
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
