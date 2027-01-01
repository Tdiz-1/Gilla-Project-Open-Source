// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// This file: the saw side of the wounds - limbs cut short by earlier saws, the saw's readiness (rips worked out ahead),
// the open kerfs (the slot a blade leaves in the skin, its walls of flesh), which bone a saw is on, and sawing an arm or
// the head off.
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaWounds
{
    // ---------------------------------------------------------------- limbs left by earlier saws

    // A limb (bone a..b, body space) for the list, cut short where an earlier saw took the rest of it.
    private void AddLimb(List<(GoreSection section, Vector3 a, Vector3 b, float radius)> into, ApePart part, GoreSection section, string bone, Vector3 a, Vector3 b, float radius)
    {
        float lo = 0f;
        float hi = 1f;
        if (part != ApePart.Head && sawnAt[(int)part].Count >= 1 && bones.ContainsKey(bone))
        {
            Vector3 ba = OnBody(bone, a);
            Vector3 bb = OnBody(bone, b);
            Vector3 dB = bb - ba;
            float lenB = dB.magnitude;
            float scale = lenB / Mathf.Max((b - a).magnitude, 0.0001f);
            Vector3 dir = lenB > 1e-5f ? dB / lenB : Vector3.zero;
            float rr = scale * radius;
            foreach ((GillaRip.Along along, int keep) in sawnAt[(int)part])
            {
                float c = Vector3.Dot(dir, along.n);
                float s2 = 1f - c * c;
                if (s2 < 0f)
                {
                    s2 = 0f;
                }
                float ia = along.In(ba).x;
                float ib = along.In(bb).x;
                float pad = rr * (Mathf.Sqrt(s2) / Mathf.Max(Mathf.Abs(c), 0.25f) + 0.6f);
                float fa = ia * keep - pad;
                float fb = ib * keep - pad;
                if (fa < 0f && fb < 0f)
                {
                    return;
                }
                if (fa >= 0f && fb >= 0f)
                {
                    continue;
                }
                float t = fa / (fa - fb);
                if (fa < 0f)
                {
                    lo = Mathf.Max(lo, t);
                }
                else
                {
                    hi = Mathf.Min(hi, t);
                }
            }
        }
        if (hi - lo < 0.001f)
        {
            return;
        }
        float t0 = Mathf.Clamp01(lo);
        float t1 = Mathf.Clamp01(hi);
        into.Add((section, a + (b - a) * t0, a + (b - a) * t1, radius));
    }

    // Whether a body point is on the part that's left (every earlier saw of the part keeps it), by margin.
    internal bool OnStump(ApePart part, Vector3 body, float margin)
    {
        if (part == ApePart.Head)
        {
            return true;
        }
        foreach ((GillaRip.Along along, int keep) in sawnAt[(int)part])
        {
            if (along.In(body).x * keep < margin)
            {
                return false;
            }
        }
        return true;
    }

    // Whether the arm's hand is still on the copy (an earlier saw left it).
    internal static bool HandStillOn(Dismemberment copy, ApePart part)
    {
        if (part == ApePart.Head || copy == null)
        {
            return false;
        }
        if (!copy.TryGetComponent(out GillaWounds w))
        {
            return false;
        }
        w.Find();
        string side = part == ApePart.ArmL ? "_L" : "_R";
        if (w.sawnAt[(int)part].Count == 0)
        {
            return false;
        }
        if (!w.bones.TryGetValue("lowerarm" + side, out (Transform bone, Matrix4x4 bind) lo))
        {
            return false;
        }
        if (!w.bones.TryGetValue("hand" + side, out (Transform bone, Matrix4x4 bind) hand))
        {
            return false;
        }
        Vector3 pa = lo.bind.inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 pb = hand.bind.inverse.MultiplyPoint3x4(Vector3.zero);
        return w.OnStump(part, pb + (pb - pa) * 0.2f, 0f);
    }

    // ---------------------------------------------------------------- kerfs

    public int KerfCount => kerfsOn;

    // How deep a kerf is and how deep it's going (x now, y wanted), -1 when the slot's empty.
    public Vector2 KerfDepth(int slot)
    {
        if ((uint)slot > 1u)
        {
            return new Vector2(-1f, -1f);
        }
        KerfCut k = kerfCuts[slot];
        if (k == null)
        {
            return new Vector2(-1f, -1f);
        }
        return new Vector2(k.d.w * 2f, k.wantD.w * 2f);
    }

    // Whether the rips of the kerf on this plane are all worked out (true when there's no kerf there).
    internal bool SawReady(GoreSection section, GillaRip.Along along)
    {
        int i = KerfOn(section, along);
        if (i < 0)
        {
            return true;
        }
        KerfCut k = kerfCuts[i];
        if (k == null)
        {
            return true;
        }
        foreach (Mesh m in k.meshes)
        {
            if (!GillaRip.IsReady(m, 9, k.along))
            {
                return false;
            }
        }
        return true;
    }

    // Whether the skin's rip along the plane is worked out; starts it when it isn't.
    internal static bool SawSkinReady(SkinnedMeshRenderer skin, GillaRip.Along along)
    {
        Mesh m = skin != null ? Unwounded(skin.sharedMesh) : null;
        if (m == null || !m.isReadable)
        {
            return true;
        }
        if (GillaRip.IsReady(m, 9, along))
        {
            return true;
        }
        GillaRip.Begin(m, 9, along, default(CancellationToken));
        return false;
    }

    internal static bool SawPartReady(Dismemberment copy, ApePart part, GillaRip.Along along)
    {
        if (copy == null)
        {
            return true;
        }
        Dismemberment.Part p = copy.Find(part);
        if (p == null || p.renderer == null)
        {
            return true;
        }
        return SawSkinReady(p.renderer, along);
    }

    // Starts the rips a saw along the plane will want, for every skin the section cuts; the meshes begun.
    internal List<Mesh> BeginSaw(GoreSection section, GillaRip.Along along, CancellationToken drop)
    {
        List<Mesh> begun = new List<Mesh>();
        Find();
        if (fitted != null)
        {
            return begun;
        }
        if (skins == null)
        {
            return begun;
        }
        if (section == GoreSection.Head && Headless)
        {
            return begun;
        }
        if (Gone(section))
        {
            if (!GillaSaw.ArmOf(section, out ApePart part) || !Stump(part))
            {
                return begun;
            }
        }
        foreach (SkinnedMeshRenderer s in skins)
        {
            if (s != null && KerfCuts(s, section))
            {
                BeginOn(s);
            }
        }
        if (section <= GoreSection.Torso)
        {
            foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (WornSawable_F5(r, section))
                {
                    BeginOn(r);
                }
            }
        }
        return begun;

        void BeginOn(SkinnedMeshRenderer s)
        {
            Mesh m = Unwounded(s.sharedMesh);
            if (m == null || !m.isReadable || begun.Contains(m))
            {
                return;
            }
            begun.Add(m);
            if (!GillaRip.IsReady(m, 9, along))
            {
                GillaRip.Begin(m, 9, along, drop);
            }
        }
    }

    // A skin under the ape that isn't one of its own (a suit worn over it) the saw cuts too (inlined twice in the build).
    private bool WornSawable_F5(SkinnedMeshRenderer r, GoreSection section)
    {
        return r != null && r.enabled && r.sharedMesh != null && Array.IndexOf(skins, r) < 0
            && r.name != "SuitTrim"
            && KerfCuts(r, section)
            && r.GetComponentInParent<CosmeticToy>() == null;
    }

    public bool KerfWalled(int slot)
    {
        if ((uint)slot > 1u)
        {
            return false;
        }
        KerfCut k = kerfCuts[slot];
        if (k == null || !k.walled)
        {
            return false;
        }
        return k.walls.Count > 0;
    }

    // Opens (or moves) the kerf in a slot: the blade's box at middle, going way, half its size.
    public void Kerf(int slot, GoreSection section, GillaRip.Along along, Vector3 middle, Vector3 way, Vector3 half, bool now = false)
    {
        if ((uint)slot > 1u)
        {
            return;
        }
        Find();
        if (fitted != null)
        {
            return;
        }
        if (section == GoreSection.Head && Headless)
        {
            return;
        }
        if (Gone(section) && !(GillaSaw.ArmOf(section, out ApePart part) && Stump(part)))
        {
            return;
        }
        Open();
        KerfCut k = kerfCuts[slot];
        if (k != null && (k.section != section || Vector3.Dot(k.along.n, along.n) < 0.999f || Mathf.Abs(k.along.off - along.off) > 0.0005f))
        {
            EndKerf(slot);
            k = null;
        }
        Vector3 n = along.n;
        float nl = n.magnitude;
        n = nl > 1e-5f ? n / nl : Vector3.zero;
        Vector3 d = Vector3.ProjectOnPlane(way, n);
        float dl = d.magnitude;
        d = dl > 1e-5f ? d / dl : Vector3.zero;
        float hx = Mathf.Max(half.x, 0.0005f);
        float hz = Mathf.Max(half.z, 0.0005f);
        if (k == null)
        {
            k = new KerfCut
            {
                section = section,
                along = along
            };
            kerfCuts[slot] = k;
            kerfsOn++;
            foreach (SkinnedMeshRenderer s in skins)
            {
                if (s != null && KerfCuts(s, section))
                {
                    Mesh m = Unwounded(s.sharedMesh);
                    if (m != null && m.isReadable)
                    {
                        k.meshes.Add(m);
                        GillaRip.Begin(m, 9, along, default(CancellationToken));
                    }
                }
            }
            if (section <= GoreSection.Torso)
            {
                foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (WornSawable_F5(r, section))
                    {
                        Mesh m = Unwounded(r.sharedMesh);
                        if (m != null && m.isReadable && !k.meshes.Contains(m))
                        {
                            GillaRip.Begin(m, 9, along, default(CancellationToken));
                        }
                    }
                }
            }
            if (!now)
            {
                k.c = new Vector4(middle.x - d.x * half.z, middle.y - d.y * half.z, middle.z - d.z * half.z, hx);
                k.d = new Vector4(d.x, d.y, d.z, 0.0005f);
            }
        }
        k.n = new Vector4(n.x, n.y, n.z, Mathf.Max(half.y, 0.001f));
        k.wantC = new Vector4(middle.x, middle.y, middle.z, hx);
        k.wantD = new Vector4(d.x, d.y, d.z, hz);
        if (now)
        {
            k.c = k.wantC;
            k.d = k.wantD;
        }
        KerfUniforms();
        foreach ((GameObject go, Material mat, SkinnedMeshRenderer skin) w in k.walls)
        {
            if (w.mat != null)
            {
                KerfBox(w.mat, k);
            }
        }
    }

    // The kerfs open: slot, section, plane, middle, way and half size (as last asked for).
    // RECOVERY: kept for project callers (not in build) — the build returns a plain
    // IEnumerable<(int, GoreSection, Along, Vector3, Vector3, Vector3)>. The result is wrapped in OpenKerfList so that
    // older callers that read it as the open slot numbers (new List<int>(w.OpenKerfs())) still compile.
    internal OpenKerfList OpenKerfs()
    {
        return new OpenKerfList(OpenKerfsBuild());
    }

    private IEnumerable<(int, GoreSection, GillaRip.Along, Vector3, Vector3, Vector3)> OpenKerfsBuild()
    {
        for (int i = 0; i < 2; i++)
        {
            KerfCut k = kerfCuts[i];
            if (k != null)
            {
                yield return (i, k.section, k.along, (Vector3)k.wantC, (Vector3)k.wantD, new Vector3(k.wantC.w, k.n.w, k.wantD.w));
            }
        }
    }

    public void EndKerf(int slot)
    {
        if ((uint)slot > 1u)
        {
            return;
        }
        KerfCut k = kerfCuts[slot];
        if (k == null)
        {
            return;
        }
        foreach ((GameObject go, Material mat, SkinnedMeshRenderer skin) w in k.walls)
        {
            if (w.go != null)
            {
                UnityEngine.Object.Destroy(w.go);
            }
            if (w.mat != null)
            {
                UnityEngine.Object.Destroy(w.mat);
            }
        }
        foreach (Mesh m in k.made)
        {
            if (m != null)
            {
                UnityEngine.Object.Destroy(m);
            }
        }
        kerfCuts[slot] = null;
        kerfsOn--;
        KerfUniforms();
    }

    public void EndKerfs()
    {
        EndKerf(0);
        EndKerf(1);
        foreach ((GameObject go, SkinnedMeshRenderer skin) f in sawnFlesh)
        {
            if (f.go != null)
            {
                UnityEngine.Object.Destroy(f.go);
            }
        }
        sawnFlesh.Clear();
        foreach (UnityEngine.Object o in sawnMade)
        {
            if (o != null)
            {
                UnityEngine.Object.Destroy(o);
            }
        }
        sawnMade.Clear();
        foreach (List<(GillaRip.Along along, int keep)> list in sawnAt)
        {
            list.Clear();
        }
    }

    // The slot of the kerf on this section and plane, -1 when there's none.
    public int KerfOn(GoreSection section, GillaRip.Along along)
    {
        for (int i = 0; i < kerfCuts.Length; i++)
        {
            KerfCut k = kerfCuts[i];
            if (k != null && k.section == section && Vector3.Dot(k.along.n, along.n) > 0.999f && Mathf.Abs(k.along.off - along.off) < 0.0005f)
            {
                return i;
            }
        }
        return -1;
    }

    // An empty slot, else the one the section takes over (arms and legs slot 1, head and torso slot 0).
    public int FreeKerf(GoreSection section)
    {
        for (int i = 0; i < 2; i++)
        {
            if (kerfCuts[i] == null)
            {
                return i;
            }
        }
        return section > GoreSection.Torso ? 1 : 0;
    }

    // Whether a skin is one a kerf on the section cuts (by its name's end).
    private bool KerfCuts(SkinnedMeshRenderer s, GoreSection section)
    {
        bool l = s.name.EndsWith("ArmL");
        bool r = s.name.EndsWith("ArmR");
        if (section == GoreSection.ArmL)
        {
            return l;
        }
        if (section == GoreSection.ArmR)
        {
            return r;
        }
        if (l || r)
        {
            return false;
        }
        return s.name.EndsWith("Head") || s.name.EndsWith("Torso");
    }

    // The mesh a skin had before it was wounded (the wounded copy it carries maps back to it).
    internal static Mesh Unwounded(Mesh m)
    {
        foreach (KeyValuePair<Mesh, Mesh> kv in carrying)
        {
            if (kv.Value == m)
            {
                return kv.Key;
            }
        }
        return m;
    }

    private void KerfUniforms()
    {
        foreach (Material mat in skinMats)
        {
            if (mat == null)
            {
                continue;
            }
            for (int i = 0; i < 2; i++)
            {
                KerfCut k = kerfCuts[i];
                mat.SetVector(KerfCIds[i], k != null ? k.c : Vector4.zero);
                mat.SetVector(KerfNIds[i], k != null ? k.n : new Vector4(1f, 0f, 0f, 0f));
                mat.SetVector(KerfDIds[i], k != null ? k.d : new Vector4(0f, 0f, 1f, 0f));
            }
        }
    }

    private static void KerfBox(Material m, KerfCut k)
    {
        m.SetFloat(KerfOnId, 1f);
        m.SetVector(KerfCId, k.c);
        m.SetVector(KerfNId, k.n);
        m.SetVector(KerfDId, k.d);
    }

    // Each frame: the kerfs ease toward where they're wanted, get their walls once the rips are done, and their walls
    // (and the sawn flesh) show only while their skins do.
    private void KerfPump()
    {
        bool live = isActiveAndEnabled && gameObject.activeInHierarchy;
        float e = Mathf.Clamp01(1f - Mathf.Exp(Time.deltaTime / -0.12f));
        bool changed = false;
        for (int i = 0; i < 2; i++)
        {
            KerfCut k = kerfCuts[i];
            if (k == null)
            {
                continue;
            }
            if ((k.c - k.wantC).sqrMagnitude > 1e-12f || Mathf.Abs(k.d.w - k.wantD.w) > 1e-6f)
            {
                k.c += (k.wantC - k.c) * e;
                k.d = new Vector4(k.wantD.x, k.wantD.y, k.wantD.z, k.d.w + (k.wantD.w - k.d.w) * e);
                foreach ((GameObject go, Material mat, SkinnedMeshRenderer skin) w in k.walls)
                {
                    if (w.mat != null)
                    {
                        KerfBox(w.mat, k);
                    }
                }
                changed = true;
            }
            if (!k.walled)
            {
                bool all = true;
                foreach (Mesh m in k.meshes)
                {
                    all &= GillaRip.IsReady(m, 9, k.along);
                }
                if (all)
                {
                    Walls(k);
                }
            }
            foreach ((GameObject go, Material mat, SkinnedMeshRenderer skin) w in k.walls)
            {
                Show(w.go, live && Drawn(w.skin));
            }
        }
        foreach ((GameObject go, SkinnedMeshRenderer skin) f in sawnFlesh)
        {
            Show(f.go, live && Drawn(f.skin));
        }
        if (changed)
        {
            KerfUniforms();
        }
    }

    private static bool Drawn(SkinnedMeshRenderer skin)
    {
        return skin != null && skin.enabled && skin.gameObject.activeInHierarchy;
    }

    // The ape's skin drawing the mesh: the first one shown, else the first one at all.
    private SkinnedMeshRenderer SkinOf(Mesh source)
    {
        SkinnedMeshRenderer best = null;
        if (skins == null)
        {
            return null;
        }
        foreach (SkinnedMeshRenderer s in skins)
        {
            if (s == null)
            {
                continue;
            }
            if (Unwounded(s.sharedMesh) != source)
            {
                continue;
            }
            if (Drawn(s))
            {
                return s;
            }
            if (best == null)
            {
                best = s;
            }
        }
        return best;
    }

    private static void Show(GameObject go, bool on)
    {
        if (go != null && go.activeSelf != on)
        {
            go.SetActive(on);
        }
    }

    private void OnDisable()
    {
        foreach (KerfCut k in kerfCuts)
        {
            if (k == null)
            {
                continue;
            }
            foreach ((GameObject go, Material mat, SkinnedMeshRenderer skin) w in k.walls)
            {
                Show(w.go, false);
            }
        }
        foreach ((GameObject go, SkinnedMeshRenderer skin) f in sawnFlesh)
        {
            Show(f.go, false);
        }
    }

    // The open-flesh copy of the lump material (the inside of a cut).
    private static Material FleshOpen(Material lump, string name)
    {
        Material m = new Material(lump);
        m.name = name;
        m.SetFloat("_Open", 1f);
        m.SetFloat("_Film", 0.3f);
        m.SetFloat("_Runs", 0.35f);
        m.SetFloat("_Least", 0.15f);
        m.SetFloat("_Pool", 0.45f);
        return m;
    }

    // A skin of its own on the same bones as this one (a kerf's wall that moves with it).
    private static GameObject Skinned(string name, Mesh mesh, SkinnedMeshRenderer skin, Material mat)
    {
        GameObject go = new GameObject(name);
        go.layer = skin.gameObject.layer;
        go.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
        go.transform.localScale = skin.transform.lossyScale;
        SkinnedMeshRenderer s = go.AddComponent<SkinnedMeshRenderer>();
        s.sharedMesh = mesh;
        s.bones = skin.bones;
        s.rootBone = skin.rootBone;
        s.updateWhenOffscreen = true;
        s.shadowCastingMode = ShadowCastingMode.Off;
        s.sharedMaterial = mat;
        return go;
    }

    // The kerf's walls: each side's inside (the rip's cap) pushed out to the blade's side, skinned with the ape.
    private void Walls(KerfCut k)
    {
        if (k == null)
        {
            return;
        }
        k.walled = true;
        GillaGoreAssets a = Assets;
        if (a == null || a.lump == null)
        {
            return;
        }
        const string name = "SawKerfWall";
        foreach (Mesh m in k.meshes)
        {
            SkinnedMeshRenderer skin = SkinOf(m);
            if (skin == null)
            {
                continue;
            }
            int[] keeps = new int[2] { 1, -1 };
            foreach (int keep in keeps)
            {
                GillaRip.Half half = GillaRip.Cut(m, keep, 9, k.along);
                if (half == null || half.inside == null)
                {
                    continue;
                }
                Mesh wall = UnityEngine.Object.Instantiate(half.inside);
                if (wall == null)
                {
                    continue;
                }
                wall.name = name;
                Vector3[] verts = wall.vertices;
                Vector3 n = k.along.n;
                float nl = n.magnitude;
                n = nl > 1e-5f ? n / nl : Vector3.zero;
                Vector3 push = n * (k.c.w * keep);
                for (int i = 0; i < verts.Length; i++)
                {
                    verts[i] += push;
                }
                wall.vertices = verts;
                wall.SetUVs(5, verts);
                wall.RecalculateBounds();
                k.made.Add(wall);
                Material mat = FleshOpen(a.lump, name);
                KerfBox(mat, k);
                GameObject go = Skinned(name, wall, skin, mat);
                k.walls.Add((go, mat, skin));
            }
        }
    }

    // ---------------------------------------------------------------- bones a saw is on

    // A little past the hand (world): where the arm's last segment ends.
    private Vector3 HandTip(string side)
    {
        Vector3 hand = bones["hand" + side].bind.inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 lower = bones["lowerarm" + side].bind.inverse.MultiplyPoint3x4(Vector3.zero);
        return World("hand" + side, hand + (hand - lower) * 0.45f);
    }

    // The bone a saw at a world point is on: the head, the spine, or the arm segment nearest.
    internal string SawBone(GoreSection section, Vector3 world)
    {
        Find();
        string side;
        switch (section)
        {
            case GoreSection.ArmL:
                side = "_L";
                break;
            case GoreSection.Torso:
                return "spine";
            case GoreSection.Head:
                return "head";
            default:
                side = "_R";
                break;
        }
        if (!bones.TryGetValue("upperarm" + side, out (Transform bone, Matrix4x4 bind) up)
            || !bones.TryGetValue("lowerarm" + side, out (Transform bone, Matrix4x4 bind) lo)
            || !bones.TryGetValue("hand" + side, out (Transform bone, Matrix4x4 bind) hand))
        {
            return "spine";
        }
        float t1 = ToSegment(world, up.bone.position, lo.bone.position, out _);
        float t2 = ToSegment(world, lo.bone.position, hand.bone.position, out _);
        float t3 = ToSegment(world, hand.bone.position, HandTip(side), out _);
        if (t3 < t2 && t3 < t1)
        {
            return "hand" + side;
        }
        return (t1 <= t2 ? "upperarm" : "lowerarm") + side;
    }

    // The same, for a point in body space (the bones where they were bound).
    internal string BodyBone(GoreSection section, Vector3 body)
    {
        Find();
        string side;
        switch (section)
        {
            case GoreSection.ArmL:
                side = "_L";
                break;
            case GoreSection.Torso:
                return "spine";
            case GoreSection.Head:
                return "head";
            default:
                side = "_R";
                break;
        }
        if (!bones.TryGetValue("upperarm" + side, out (Transform bone, Matrix4x4 bind) up)
            || !bones.TryGetValue("lowerarm" + side, out (Transform bone, Matrix4x4 bind) lo)
            || !bones.TryGetValue("hand" + side, out (Transform bone, Matrix4x4 bind) hand))
        {
            return "spine";
        }
        Vector3 pu = up.bind.inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 pl = lo.bind.inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 ph = hand.bind.inverse.MultiplyPoint3x4(Vector3.zero);
        float t1 = ToSegment(body, pu, pl, out _);
        float t2 = ToSegment(body, pl, ph, out _);
        float t3 = ToSegment(body, ph, ph + (ph - pl) * 0.45f, out _);
        if (t3 < t2 && t3 < t1)
        {
            return "hand" + side;
        }
        return (t1 <= t2 ? "upperarm" : "lowerarm") + side;
    }

    internal bool HasBone(string name)
    {
        Find();
        return bones.TryGetValue(name, out (Transform bone, Matrix4x4 bind) b) && b.bone != null;
    }

    // ---------------------------------------------------------------- sawing a part off

    // Saws an arm along the plane; whether it was cut (piece is the arm that fell, when one did).
    internal bool SawArm(ApePart part, GillaRip.Along along, Vector3 impulse, out GameObject piece, out Vector3 cutAt, out Vector3 outWay)
    {
        piece = SawArmPiece(part, along, impulse, out cutAt, out outWay, out bool cut);
        return cut;
    }

    private GameObject SawArmPiece(ApePart part, GillaRip.Along along, Vector3 impulse, out Vector3 cutAt, out Vector3 outWay, out bool cut)
    {
        cutAt = Vector3.zero;
        outWay = Vector3.zero;
        cut = false;
        Find();
        Dismemberment.Part p = copy != null ? copy.Find(part) : null;
        if (p == null || p.renderer == null || (p.torn && !GillaSaw.Resawable(copy, part)))
        {
            LastSawRefused = string.Format("{0}: no such part, or off whole", part);
            return null;
        }
        Component owner = copy.GetComponentInParent<Rigidbody>();
        Transform ownerTransform = owner != null ? owner.transform : copy.transform;
        return SawPiece(part, p.renderer, along, impulse, copy.spawnPieces, copy.dropSounds, copy.pieceLifetime, ownerTransform, out cutAt, out outWay, out cut);
    }

    // Saws a part (the head) off a skin of its own; whether it was cut.
    internal bool SawBodyPart(ApePart part, SkinnedMeshRenderer skin, GillaRip.Along along, Vector3 impulse, AudioClip[] dropSounds, Transform owner, out GameObject piece, out Vector3 cutAt, out Vector3 outWay)
    {
        Find();
        piece = SawPiece(part, skin, along, impulse, true, dropSounds, 45f, owner, out cutAt, out outWay, out bool cut);
        return cut;
    }

    // The skins of the sawn flesh still shown.
    internal IEnumerable<SkinnedMeshRenderer> SawnFleshSkins()
    {
        foreach ((GameObject go, SkinnedMeshRenderer skin) f in sawnFlesh)
        {
            if (f.go == null)
            {
                continue;
            }
            SkinnedMeshRenderer r = f.go.GetComponent<SkinnedMeshRenderer>();
            if (r != null && r.enabled)
            {
                yield return r;
            }
        }
    }

    // A piece of sawn flesh went away (it's no longer this ape's to show or hide).
    internal void FleshGone(GameObject flesh)
    {
        for (int i = sawnFlesh.Count - 1; i >= 0; i--)
        {
            if (sawnFlesh[i].go == flesh)
            {
                sawnFlesh.RemoveAt(i);
            }
        }
    }

    internal bool MadeBySaw(UnityEngine.Object o)
    {
        return o != null && sawnMade.Contains(o);
    }
}
