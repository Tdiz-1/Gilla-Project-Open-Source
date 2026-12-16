// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's bodies sawn, cut in two along a plane, punched, crushed, blown apart and fed to the
// recycler (rebuilt from its metadata: no method bodies survived).
//  * DoorCut: a body cut in two along a plane (world) by a door's slab or a saw through its middle: a
//    GillaDoorCut runs it (its meshes cut on worker threads, GillaRip.Begin), then makes the halves here,
//    one a frame: FirstHalf (held back, unseen) and SecondHalf (the body's gone, the halves apart), each
//    half the body's own meshes cut along the plane (MakeHalf / CopyBones / TakeWorn along it). The plane's
//    in the body's rest-pose (mesh) space by then, as GillaRip cuts in.
//  * SawBite / SawThrough: a saw's kerf in a section (GillaWounds.Kerf), and through it: a part comes off
//    cut along the blade (SawPartNow: GillaWounds.SawBodyPart, the stump left on), the middle cuts the body
//    in two (a sawn DoorCut). Planes and boxes in the body's own space (as RPC_SawCorpse sends them).
//  * PunchBite / Crush: a punch's wound, a crush's dent (GillaWounds.Crush), knocking off what's worn there.
//  * Shatter: a part blown to bits (GillaShatter).
//  * ThrownBy / InHand / Recycling / GoingIn / Recycled: what the recycler asks of a body and its parts.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Fusion;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

public partial class GillaCorpse
{
    // Debug: bodies never go on their own (no timers).
    public static bool StayPut;
    private const byte SawDoor = 255;
    private const float ThrownFor = 6f;
    private int sawnParts;
    private readonly HashSet<int> sawnAgain = new HashSet<int>();
    private readonly int[] thrownBy = new int[] { -1, -1, -1, -1 };
    private readonly float[] thrownAt = new float[4];
    private readonly bool[] recycling = new bool[4];
    private readonly List<(Rigidbody rb, bool was)> pinned = new List<(Rigidbody, bool)>();
    private Dictionary<ApePart, GillaRip.Along> madeStumps;
    private static readonly ProfilerMarker NewMark = new ProfilerMarker("Gilla.Corpse.New");
    private static readonly ProfilerMarker SkinsMark = new ProfilerMarker("Gilla.Corpse.Skins");
    private static readonly ProfilerMarker WearMark = new ProfilerMarker("Gilla.Corpse.Wear");
    private static readonly ProfilerMarker PartsMark = new ProfilerMarker("Gilla.Corpse.Parts");
    private static readonly ProfilerMarker WeighMark = new ProfilerMarker("Gilla.Corpse.Weigh");
    private static readonly ProfilerMarker DoorsMark = new ProfilerMarker("Gilla.Corpse.Doors");
    private static readonly ProfilerMarker NoiseMark = new ProfilerMarker("Gilla.Corpse.Noise");
    private static readonly ProfilerMarker SkeletonMark = new ProfilerMarker("Gilla.Corpse.Skeleton");

    // ---- what it is now -------------------------------------------------------------------------------
    internal Bounds BoxNow
    {
        get { return box != null ? WorldBox() : new Bounds(transform.position, Vector3.one * 0.4f); }
    }

    // Its top (world height): its box's, or its head's when that's higher.
    internal float TopNow
    {
        get
        {
            Bounds b = BoxNow;
            float top = b.max.y;
            Transform head = HeadBone;
            if (head != null && Has(1) && !IsOff(1))
            {
                top = Mathf.Max(top, HeadNow.y + 0.12f * Mathf.Max(0.2f, transform.lossyScale.y));
            }
            return top;
        }
    }

    internal Material BloodMaterial
    {
        get { return blood; }
    }

    internal AudioClip[] TearSounds
    {
        get { return tearSounds; }
    }

    public AudioClip[] DropSounds
    {
        get { return dropSounds; }
    }

    public Transform SpineBone
    {
        get { return Bone("spine"); }
    }

    // Its wounds, when it can be punched (whole, not being torn).
    public GillaWounds Punchable
    {
        get { return Woundable ? Hurt : null; }
    }

    // Its wounds, when it can be sawn (whole, not being torn or cut).
    public GillaWounds Sawable
    {
        get { return Woundable && GetComponent<GillaDoorCut>() == null ? Hurt : null; }
    }

    // It can be cut in two now (the prepared cuts are ready, it's not being torn).
    internal bool SliceReady
    {
        get { return GillaRip.Ready && !ripping && !Ripped && Has(0); }
    }

    public bool IsSawn(int i)
    {
        return i >= 0 && i < 4 && (sawnParts & (1 << i)) != 0;
    }

    // ---- body space (rest pose: what its meshes are made in) ------------------------------------------
    public Vector3 WorldWay(Vector3 body)
    {
        Transform spine;
        Matrix4x4 bind;
        if (bones.TryGetValue("spine", out spine) && binds.TryGetValue("spine", out bind))
        {
            return spine.TransformVector(bind.MultiplyVector(body)).normalized;
        }
        return transform.TransformDirection(body).normalized;
    }

    public Vector3 WorldPoint(Vector3 body)
    {
        Transform spine;
        Matrix4x4 bind;
        if (bones.TryGetValue("spine", out spine) && binds.TryGetValue("spine", out bind))
        {
            return spine.TransformPoint(bind.MultiplyPoint3x4(body));
        }
        return transform.TransformPoint(body);
    }

    private Vector3 BodyOf(Vector3 world)
    {
        Transform spine;
        Matrix4x4 bind;
        if (bones.TryGetValue("spine", out spine) && binds.TryGetValue("spine", out bind))
        {
            return bind.inverse.MultiplyPoint3x4(spine.InverseTransformPoint(world));
        }
        return transform.InverseTransformPoint(world);
    }

    // A body-space plane in the world.
    private GillaRip.Along WorldAlong(GillaRip.Along body)
    {
        Vector3 n = WorldWay(body.n);
        Vector3 p = WorldPoint(body.n * body.off);
        return GillaRip.Along.Across(n, Vector3.Dot(n, p));
    }

    // ---- cut in two along a plane --------------------------------------------------------------------
    // The body (id) is cut in two along the plane (world: GillaRip.Along.Across(normal, off)) by a door's
    // slab coming down (door: its GillaDoor.Code) or, door 255, a saw through its middle.
    public static void DoorCut(int id, int seed, GillaRip.Along along, byte door)
    {
        using (DoorsMark.Auto())
        {
            GillaCorpse c = Find(id);
            if (c == null || c.IsHalf || c.Ripped || c.ripping || !c.Has(0))
            {
                return;
            }
            if (c.GetComponent<GillaDoorCut>() != null)
            {
                return;
            }
            GillaDoor by = door != SawDoor ? GillaDoor.Number(door) : null;
            GillaDoorCut cut = c.gameObject.AddComponent<GillaDoorCut>();
            cut.Begin(c, Mathf.Abs(seed) % GillaRip.Seeds, along, by, door == SawDoor);
        }
    }

    // Held still where it is (kinematic) while it's cut, or let go as it was.
    internal void Pin(bool held)
    {
        if (held)
        {
            if (pinned.Count > 0)
            {
                return;
            }
            Rigidbody[] rbs = GetComponentsInChildren<Rigidbody>();
            for (int i = 0; i < rbs.Length; i++)
            {
                if (rbs[i] == null) continue;
                pinned.Add((rbs[i], rbs[i].isKinematic));
                if (!rbs[i].isKinematic)
                {
                    rbs[i].linearVelocity = Vector3.zero;
                    rbs[i].angularVelocity = Vector3.zero;
                }
                rbs[i].isKinematic = true;
            }
            return;
        }
        for (int i = 0; i < pinned.Count; i++)
        {
            if (pinned[i].rb == null) continue;
            pinned[i].rb.isKinematic = pinned[i].was;
            if (!pinned[i].was)
            {
                pinned[i].rb.WakeUp();
            }
        }
        pinned.Clear();
    }

    // The meshes a cut in two cuts (its skins but the arms, which go whole with the half they're on).
    internal List<Mesh> CutMeshes()
    {
        List<Mesh> meshes = new List<Mesh>();
        SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>();
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer r = skins[i];
            if (r == null || !r.enabled || r.sharedMesh == null || !r.sharedMesh.isReadable) continue;
            if (r.name.EndsWith("ArmL") || r.name.EndsWith("ArmR") || r.name.StartsWith("SawnFlesh_")) continue;
            if (!meshes.Contains(r.sharedMesh)) meshes.Add(r.sharedMesh);
        }
        return meshes;
    }

    // The first half (the plane's +normal side; along in body space), held back unseen till the second.
    internal GillaCorpse FirstHalf(int seed, GillaRip.Along along, out List<ValueTuple<Rigidbody, Vector3, Vector3>> kept)
    {
        kept = null;
        if (Ripped || !Has(0))
        {
            return null;
        }
        using (RipMark.Auto())
        {
            Stopwatch clock = Stopwatch.StartNew();
            ripping = true;
            Vector3 going = GoingNow;
            Vector3 plusX = WorldWay(along.n);
            GillaCorpse plus = MakeHalf(1, Mathf.Abs(seed) % GillaRip.Seeds, going + plusX * 0.4f, along);
            kept = plus.KeepBack();
            LastRipMs = (float)clock.Elapsed.TotalMilliseconds;
            return plus;
        }
    }

    // The second half: the body's gone, the halves apart (way: the way the slab or blade went through).
    internal GillaCorpse SecondHalf(GillaCorpse plus, List<ValueTuple<Rigidbody, Vector3, Vector3>> kept, int seed, GillaRip.Along along, Vector3 way)
    {
        if (plus == null || Ripped)
        {
            ripping = false;
            return null;
        }
        using (RipMark.Auto())
        {
            Stopwatch clock = Stopwatch.StartNew();
            Vector3 going = GoingNow;
            Vector3 plusX = WorldWay(along.n);
            Vector3 through = way.sqrMagnitude > 1e-6f ? way.normalized * 0.2f : Vector3.zero;
            GillaCorpse minus = MakeHalf(-1, Mathf.Abs(seed) % GillaRip.Seeds, going - plusX * 0.4f + through, along);
            if (kept != null)
            {
                plus.LetGoOn(kept);
            }
            Apart(plus, minus, plusX);
            ripping = false;
            LastRipMs = Mathf.Max(LastRipMs, (float)clock.Elapsed.TotalMilliseconds);
            return minus;
        }
    }

    // A half cut along the plane (sign: which side of it), its meshes the body's cut there.
    private GillaCorpse MakeHalf(int sign, int seed, Vector3 velocity, GillaRip.Along along)
    {
        if (along.IsMiddle)
        {
            return MakeHalf(sign, seed, velocity);
        }
        using (HalfMark.Auto())
        {
            Stopwatch stages = Stopwatch.StartNew();
            float into = Mathf.Min(Vector3.Dot(velocity, outOfDoor), 0f);
            GillaCorpse half = New(HalfId(Id, sign));
            half.Owner = Id;
            half.goneAt = goneAt;
            half.blood = blood;
            half.MadeAt = Time.time;
            half.tearSounds = tearSounds;
            half.dropSounds = dropSounds;
            GameObject go = half.gameObject;
            go.transform.SetPositionAndRotation(transform.position, transform.rotation);
            half.parts[0] = go.transform;
            float tNew = (float)stages.Elapsed.TotalMilliseconds;
            half.CopyBones(this, sign, seed, along);
            float tBones = (float)stages.Elapsed.TotalMilliseconds;
            half.TakeWorn(this, sign, along, velocity);
            float tWorn = (float)stages.Elapsed.TotalMilliseconds;
            GillaGoreAssets gore = Resources.Load<GillaGoreAssets>("GillaGore");
            SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>();
            GillaRip.Half headCut = null;
            GillaRip.Half bodyCut = null;
            Bounds local = default;
            bool any = false;
            for (int i = 0; i < skins.Length; i++)
            {
                SkinnedMeshRenderer r = skins[i];
                if (!r.enabled || r.sharedMesh == null) continue;
                bool isHead = r.name.EndsWith("Head");
                bool armL = r.name.EndsWith("ArmL");
                bool armR = r.name.EndsWith("ArmR");
                if (armL || armR)
                {
                    // an arm goes whole with the half it's on
                    int part = armL ? 2 : 3;
                    int side = along.In(r.sharedMesh.bounds.center).x >= 0f ? 1 : -1;
                    if (side == sign)
                    {
                        half.parts[part] = half.CopySkin(r).transform;
                        half.ArmStump(this, part);
                    }
                    continue;
                }
                if (!r.sharedMesh.isReadable || r.name.StartsWith("SawnFlesh_"))
                {
                    // can't be cut (or a saw cut's own flesh): it goes with the side its middle's on
                    int side = along.In(r.sharedMesh.bounds.center).x >= 0f ? 1 : -1;
                    if (side == sign)
                    {
                        half.CopySkin(r);
                    }
                    continue;
                }
                GillaRip.Half cut = GillaRip.Cut(r.sharedMesh, sign, seed, along);
                if (cut == null || cut.skin == null || cut.skin.vertexCount == 0)
                {
                    continue;
                }
                SkinnedMeshRenderer copy = half.CopySkin(r);
                copy.sharedMesh = cut.skin;
                copy.sharedMaterials = half.Torn(r.sharedMaterials);
                copy.localBounds = cut.skin.bounds;
                if (isHead)
                {
                    if (r.transform == parts[1] && !off[1])
                    {
                        half.parts[1] = copy.transform;
                    }
                    headCut = cut;
                }
                else
                {
                    Mesh baked = new Mesh();
                    copy.BakeMesh(baked, false);
                    baked.RecalculateBounds();
                    foreach (Vector3 corner in Corners(baked.bounds))
                    {
                        Vector3 p = go.transform.InverseTransformPoint(copy.transform.position + copy.transform.rotation * corner);
                        if (any)
                        {
                            local.Encapsulate(p);
                        }
                        else
                        {
                            local = new Bounds(p, Vector3.zero);
                            any = true;
                        }
                    }
                    Destroy(baked);
                    if (bodyCut == null || r.name.EndsWith("Torso"))
                    {
                        bodyCut = cut;
                    }
                }
                if (cut.inside != null && gore != null)
                {
                    half.AddInside(cut, copy, isHead ? "head" : "spine", gore);
                }
            }

            float tSkins = (float)stages.Elapsed.TotalMilliseconds;
            if (gore != null && gore.pieces != null)
            {
                for (int i = 0; i < gore.pieces.Length; i++)
                {
                    GillaGoreAssets.Piece piece = gore.pieces[i];
                    if (piece.section == GoreSection.ArmL || piece.section == GoreSection.ArmR) continue;
                    if (piece.mesh == null || piece.material != gore.bone) continue;
                    GillaRip.Half cut = piece.section == GoreSection.Head ? headCut : bodyCut;
                    if (cut == null) continue;
                    Transform on;
                    if (!half.bones.TryGetValue(piece.bone, out on)) continue;
                    Matrix4x4 bind;
                    if (!half.binds.TryGetValue(piece.bone, out bind)) continue;
                    int count = holes == null ? 0 : holeCount;
                    // the bone meshes are made in the body's space (put under their bone by its bind, as
                    // AddBone does), so they're cut along the same plane
                    var made = GillaRip.Bones(piece.mesh, piece.gone, 0.0045f, sign, seed, holes, holeWays, holeSides, count, cut.middle, cut.across, along);
                    half.coming.Add((made, on, bind, piece.mesh.name, piece.material));
                }
            }

            float tGore = (float)stages.Elapsed.TotalMilliseconds;
            if (!any)
            {
                local = new Bounds(box != null ? box.center : Vector3.zero, Vector3.one * 0.2f);
            }
            half.box = go.AddComponent<BoxCollider>();
            half.box.center = local.center;
            half.box.size = Vector3.Max(local.size * 0.85f, Vector3.one * 0.1f);
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = 7f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            // the gore budget's body physics: enough solver steps for its joints, speculative (not continuous)
            GillaGoreBudget.BodyPhysics(rb);
            rb.maxDepenetrationVelocity = 3f;
            Vector3 vel = velocity - outOfDoor * into;
            rb.linearVelocity = vel;
            rb.angularVelocity = WorldWay(along.n) * Random.Range(-0.6f, 0.6f) + Random.insideUnitSphere * 0.4f;
            IgnoreYou(half.box);
            half.Ragdoll(rb, vel);
            for (int i = 0; i < 3; i++)
            {
                if (off[i + 1])
                {
                    IgnorePart(half.box, parts[i + 1]);
                }
            }
            TornPiece torn = go.AddComponent<TornPiece>();
            torn.dropSounds = dropSounds;
            // What took the time (ms, each stage's own): said when a half is slow to make, so the next play
            // shows where a body cut in two hitches.
            float total = (float)stages.Elapsed.TotalMilliseconds;
            LastHalfStages = string.Format("new {0:F0}, skeleton {1:F0}, worn {2:F0}, skins {3:F0}, bones {4:F0}, physics {5:F0} (all {6:F0})",
                tNew, tBones - tNew, tWorn - tBones, tSkins - tWorn, tGore - tSkins, total - tGore, total);
            if (total > SlowHalfMs)
            {
                UnityEngine.Debug.LogWarning("[GillaCorpse] a half took " + total.ToString("F0") + " ms: " + LastHalfStages);
            }
            return half;
        }
    }

    // How long the last half took to make, stage by stage (MakeHalf), and what's slow enough to say.
    public static string LastHalfStages = "";
    private const float SlowHalfMs = 30f;

    // The skeleton copied for a half cut along a plane: the gore on its bones cut to its side.
    private void CopyBones(GillaCorpse c, int sign, int seed, GillaRip.Along along)
    {
        if (along.IsMiddle)
        {
            CopyBones(c, sign, seed);
            return;
        }
        using (CopyBonesMark.Auto())
        {
            foreach (KeyValuePair<string, Matrix4x4> pair in c.binds)
            {
                binds[pair.Key] = pair.Value;
            }
            Transform src = c.transform.Find("Skeleton");
            GameObject skel = new GameObject("Skeleton");
            skel.layer = 2;
            Transform skelT = skel.transform;
            skelT.SetParent(transform, false);
            if (src == null)
            {
                return;
            }
            skelT.localScale = src.localScale;
            skeleton[src] = skelT;
            List<(GillaWoundBend made, Transform other, Matrix4x4 bind)> bends = new List<(GillaWoundBend, Transform, Matrix4x4)>();
            CopyAlong(src, skelT, sign, seed, along, c, bends);
            foreach (var bend in bends)
            {
                Transform mapped = null;
                if (bend.other != null)
                {
                    Transform t;
                    mapped = skeleton.TryGetValue(bend.other, out t) ? t : null;
                }
                bend.made.other = mapped;
                bend.made.bind = bend.bind;
                bend.made.Bend();
            }
        }
    }

    private void CopyAlong(Transform from, Transform to, int sign, int seed, GillaRip.Along along, GillaCorpse c, List<(GillaWoundBend made, Transform other, Matrix4x4 bind)> bends)
    {
        foreach (Transform child in from)
        {
            if (child.name.StartsWith("GoreBone_"))
            {
                MeshFilter filter;
                MeshRenderer renderer;
                if (!child.TryGetComponent<MeshFilter>(out filter) || !child.TryGetComponent<MeshRenderer>(out renderer) || filter.sharedMesh == null)
                {
                    continue;
                }
                // a crater's walls (made in the body's space, put under their bone by its bind) cut to this
                // side; the body's own inside and bones are made again for the half
                if (child.name != "GoreBone_Wall" && !child.name.Contains("arm_"))
                {
                    continue;
                }
                Mesh whole = filter.sharedMesh;
                Mesh trimmed = whole.isReadable ? GillaRip.Trim(whole, sign, seed, along) : null;
                if (trimmed == null)
                {
                    continue;
                }
                GameObject go = new GameObject(child.name);
                go.layer = 2;
                go.transform.SetParent(to, false);
                go.transform.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
                go.transform.localScale = child.localScale;
                go.AddComponent<MeshFilter>().sharedMesh = trimmed;
                MeshRenderer made = go.AddComponent<MeshRenderer>();
                made.sharedMaterials = Copies(renderer.sharedMaterials);
                made.shadowCastingMode = renderer.shadowCastingMode;
                GillaWoundBend bend;
                if (child.TryGetComponent<GillaWoundBend>(out bend))
                {
                    GillaWoundBend madeBend = go.AddComponent<GillaWoundBend>();
                    bends.Add((madeBend, bend.other, bend.bind));
                }
                continue;
            }
            if (child.name.StartsWith("Blood") || child.name.StartsWith("Worn_"))
            {
                continue;
            }
            GameObject copy = new GameObject(child.name);
            copy.layer = 2;
            Transform t = copy.transform;
            t.SetParent(to, false);
            t.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
            t.localScale = child.localScale;
            skeleton[child] = t;
            if (!bones.ContainsKey(child.name))
            {
                bones[child.name] = t;
            }
            CopyAlong(child, t, sign, seed, along, c, bends);
        }
    }

    // What it wore, to the half it's on (along the plane, body space); what the plane goes through is
    // knocked off.
    private void TakeWorn(GillaCorpse c, int sign, GillaRip.Along along, Vector3 velocity)
    {
        if (along.IsMiddle)
        {
            TakeWorn(c, sign);
            return;
        }
        List<Transform> worn = new List<Transform>();
        Transform[] all = c.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name.StartsWith("Worn_")) worn.Add(all[i]);
        }
        foreach (Transform t in worn)
        {
            if (t == null || t.parent == null) continue;
            Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
            int plus = 0;
            int minus = 0;
            if (renderers.Length == 0)
            {
                if (along.In(c.BodyOf(t.position)).x >= 0f) plus++; else minus++;
            }
            for (int i = 0; i < renderers.Length; i++)
            {
                foreach (Vector3 corner in Corners(renderers[i].bounds))
                {
                    if (along.In(c.BodyOf(corner)).x >= 0f) plus++; else minus++;
                }
            }
            bool across = plus > 0 && minus > 0 && Mathf.Min(plus, minus) >= Mathf.Max(2, (plus + minus) / 4);
            if (across)
            {
                if (sign > 0)
                {
                    c.KnockOff(t, velocity + c.WorldWay(along.n) * Random.Range(-0.6f, 0.6f) + Vector3.up * 0.8f);
                }
                continue;
            }
            int side = plus >= minus ? 1 : -1;
            if (side != sign) continue;
            Transform onto;
            if (!bones.TryGetValue(t.parent.name, out onto)) continue;
            t.SetParent(onto, true);
        }
    }

    // ---- what it wears --------------------------------------------------------------------------------
    private bool InWorn(Transform t)
    {
        while (t != null && t != transform)
        {
            if (t.name.StartsWith("Worn_"))
            {
                return true;
            }
            t = t.parent;
        }
        return false;
    }

    // Something it wore knocked off it: a thing of its own, falling (its skinned parts baked as they are).
    private void KnockOff(Transform worn, Vector3 velocity)
    {
        if (worn == null || !InWorn(worn))
        {
            return;
        }
        GillaWornOff gone = worn.gameObject.AddComponent<GillaWornOff>();
        gone.body = this;
        SkinnedMeshRenderer[] skinned = worn.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skinned.Length; i++)
        {
            SkinnedMeshRenderer s = skinned[i];
            if (s == null || s.sharedMesh == null) continue;
            Mesh baked = new Mesh();
            baked.name = "Corpse_Worn_" + s.name;
            s.BakeMesh(baked, true);
            baked.RecalculateBounds();
            Material[] mats = s.sharedMaterials;
            bool on = s.enabled;
            GameObject holder = s.gameObject;
            DestroyImmediate(s);
            holder.AddComponent<MeshFilter>().sharedMesh = baked;
            MeshRenderer mr = holder.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.enabled = on;
            gone.baked.Add(baked);
        }
        worn.SetParent(null, true);
        MirrorSurface.Loose(worn.gameObject);
        Renderer[] rs = worn.GetComponentsInChildren<Renderer>(true);
        Bounds b = new Bounds(worn.position, Vector3.one * 0.05f);
        for (int i = 0; i < rs.Length; i++)
        {
            if (i == 0) b = rs[i].bounds; else b.Encapsulate(rs[i].bounds);
        }
        BoxCollider col = worn.gameObject.AddComponent<BoxCollider>();
        Vector3 scale = worn.lossyScale;
        Vector3 inv = new Vector3(1f / Mathf.Max(Mathf.Abs(scale.x), 1e-4f), 1f / Mathf.Max(Mathf.Abs(scale.y), 1e-4f), 1f / Mathf.Max(Mathf.Abs(scale.z), 1e-4f));
        col.center = worn.InverseTransformPoint(b.center);
        Vector3 size = Quaternion.Inverse(worn.rotation) * b.size;
        col.size = Vector3.Max(Vector3.Scale(new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)), inv) * 0.8f, Vector3.one * 0.02f);
        Rigidbody rb = worn.gameObject.AddComponent<Rigidbody>();
        rb.mass = 0.4f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;   // not continuous: it's small and slow
        rb.linearVelocity = Vector3.ClampMagnitude(velocity, 8f);
        rb.angularVelocity = Random.insideUnitSphere * 6f;
        GillaDoor.OutOfSlabs(worn, b, rb);
    }

    // What it wears near a point (world) knocked off, pushed `way`.
    private void KnockOffNear(Vector3 at, Vector3 way, float reach)
    {
        List<Transform> near = new List<Transform>();
        Transform[] all = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (!t.name.StartsWith("Worn_")) continue;
            Renderer r = t.GetComponentInChildren<Renderer>();
            Bounds b = r != null ? r.bounds : new Bounds(t.position, Vector3.one * 0.1f);
            if (b.SqrDistance(at) <= reach * reach) near.Add(t);
        }
        Vector3 push = (way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.up) * 2.5f + Vector3.up * 1.5f;
        for (int i = 0; i < near.Count; i++)
        {
            KnockOff(near[i], push + Random.insideUnitSphere * 0.8f);
        }
    }

    // ---- punches, crushes, bits -----------------------------------------------------------------------
    // A punch's wound on the body (section, point in its own space).
    public static void PunchBite(int id, GoreSection section, Vector3 point)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return;
        }
        GillaWounds w = c.Punchable;
        if (w == null)
        {
            return;
        }
        c.Stab(section, point, -1f);
        Vector3 at = c.WorldOn(section, point);
        if (c.blood != null)
        {
            Blood.Burst(at, Vector3.up, c.blood, 0.5f);
        }
        GillaGoreAssets gore = Resources.Load<GillaGoreAssets>("GillaGore");
        Sfx.Play(gore != null ? gore.punchSounds : null, at, 1f, 0.9f, 1.1f);
    }

    // A crush on the body (section, point in its own space, the way it was hit): dented there, what it
    // wears there knocked off.
    public static void Crush(int id, GoreSection section, Vector3 point, Vector3 way)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return;
        }
        GillaWounds w = c.Punchable;
        if (w == null)
        {
            return;
        }
        Vector3 landed = w.Crush(section, point, way);
        w.Holes(out c.holes, out c.holeWays, out c.holeSides, out c.holeCount);
        c.KnockOffNear(c.WorldOn(section, landed), c.WorldWay(way), 0.16f * Mathf.Max(0.3f, c.transform.lossyScale.y));
    }

    // A part of the body blown to bits from `from` (world), pushed; seeded so every headset's the same.
    public void Shatter(ApePart which, Vector3 from, Vector3 push, int seed)
    {
        int i = Part(which);
        if (i < 1 || i > 3 || off[i] || parts[i] == null)
        {
            return;
        }
        SkinnedMeshRenderer skin = parts[i].GetComponent<SkinnedMeshRenderer>();
        if (skin == null || skin.sharedMesh == null)
        {
            return;
        }
        Transform wound = wounds[i];
        Vector3 at = wound != null ? wound.position : skin.bounds.center;
        Material[] mats = skin.sharedMaterials;
        Collider[] notWith = GetComponentsInChildren<Collider>();
        try
        {
            GillaShatter.Part(skin, mats, from, push, which == ApePart.Head ? 14 : 9, 0.012f, seed, dropSounds, notWith, blood, Vector3.zero, 0f);
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogException(e);
        }
        skin.enabled = false;
        off[i] = true;
        parts[i] = null;
        told[i] = true;
        if (limbs[i] != null)
        {
            foreach (Collider col in limbs[i])
            {
                if (col != null) col.enabled = false;
            }
        }
        foreach (Transform t in skin.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("SawnFlesh_")) t.gameObject.SetActive(false);
        }
        Transform hold = which == ApePart.Head ? HeadBone : null;
        if (hold != null)
        {
            for (int k = hold.childCount - 1; k >= 0; k--)
            {
                Transform child = hold.GetChild(k);
                if (child.name.StartsWith("Worn_")) KnockOff(child, push * 0.5f + Vector3.up);
            }
        }
        if (stumps[i] != null)
        {
            stumps[i].SetActive(true);
        }
        if (blood != null)
        {
            Blood.Burst(at, (push.normalized + Vector3.up).normalized, blood, 1f);
        }
        Sfx.Play(tearSounds, at, 1f, 0.85f, 1f);
        GillaSplatter.Around(at, 1.4f, null);
        List<(int, bool)> drop = new List<(int, bool)>();
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == this && kv.Value.part == i) drop.Add(kv.Key);
        }
        foreach ((int, bool) key in drop) holds.Remove(key);
    }

    // ---- sawn ------------------------------------------------------------------------------------------
    // A saw's bite into the body's section (slot: which of the body's two kerfs, -1 any free one), along
    // the blade (body space), the kerf's box (middle, the way in, half its size); bleeding if asked.
    public static void SawBite(int id, GoreSection section, int slot, GillaRip.Along along, Vector3 middle, Vector3 way, Vector3 half, bool bleed)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return;
        }
        GillaWounds w = c.Sawable;
        if (w == null)
        {
            return;
        }
        if (slot < 0 || slot >= GillaWounds.Kerfs)
        {
            slot = w.KerfOn(section, along);
            if (slot < 0)
            {
                slot = w.FreeKerf(section);
            }
        }
        w.Kerf(slot, section, along, middle, way, half, false);
        if (bleed)
        {
            GillaSaw.Spurt(w, section, middle, way, half, c.blood);
        }
    }

    // A saw through the body's section along the blade (body space): a part comes off cut there (once
    // its cut's ready); through the middle, the body's cut in two along it. A part sawn off already is
    // sawn again where its stump's left (SawSkin): shorter, as a live player's is.
    public static void SawThrough(int id, GoreSection section, GillaRip.Along along)
    {
        GillaCorpse c = Find(id);
        if (c == null || c.Ripped || c.ripping)
        {
            return;
        }
        ApePart part;
        if (GillaSaw.PartOf(section, out part))
        {
            int i = Part(part);
            SkinnedMeshRenderer skin = c.SawSkin(i, part);
            if (skin == null)
            {
                return;
            }
            GillaSaw.WhenCut(() => skin == null || GillaWounds.SawSkinReady(skin, along), () => SawPartNow(id, part, along));
            return;
        }
        GillaWounds w = c.Hurt;
        if (w != null)
        {
            w.EndKerfs();
        }
        // the same seed on every headset (the body's): the same cut
        DoorCut(id, (id & 0x7fffffff) % GillaRip.Seeds, c.WorldAlong(along), SawDoor);
    }

    // A blade's plane in the world (dot(normal, p) == off) laid in the body's own space by the bone the
    // section's saw cut moves with (near the kerf's middle, body space), as its kerfs and cuts are.
    internal GillaRip.Along SawAlong(GoreSection section, Vector3 normal, float off, Vector3 middle)
    {
        if (normal.sqrMagnitude < 1e-10f)
        {
            return GillaRip.Along.Middle;
        }
        Vector3 n = normal.normalized;
        GillaWounds w = Woundable ? Hurt : null;
        Vector3 mid = WorldOn(section, middle);
        Vector3 on = mid - n * (Vector3.Dot(n, mid) - off);
        if (w == null)
        {
            Vector3 bn = BodyOf(on + n) - BodyOf(on);
            if (bn.sqrMagnitude < 1e-12f)
            {
                return GillaRip.Along.Middle;
            }
            bn.Normalize();
            return GillaRip.Along.Across(bn, Vector3.Dot(bn, BodyOf(on)));
        }
        string bone = w.SawBone(section, mid);
        Vector3 bodyN = w.BodyWay(bone, n);
        Vector3 bodyAt = w.BodyPoint(bone, on);
        return GillaRip.Along.Across(bodyN, Vector3.Dot(bodyN, bodyAt));
    }

    private static void SawPartNow(int id, ApePart part, GillaRip.Along along)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return;
        }
        int i = Part(part);
        // the part's own skin while it's on; its stump once it's sawn off (sawn again)
        SkinnedMeshRenderer skin = c.SawSkin(i, part);
        bool again = c.off[i];
        GillaWounds w = c.Hurt;
        if (skin == null || w == null)
        {
            return;
        }
        GoreSection section = part == ApePart.Head ? GoreSection.Head : (part == ApePart.ArmL ? GoreSection.ArmL : GoreSection.ArmR);
        foreach (int slot in new List<int>(w.OpenKerfs()))
        {
            if (w.KerfSection(slot) == section) w.EndKerf(slot);
        }
        GameObject piece;
        Vector3 cutAt;
        Vector3 outWay;
        if (!w.SawBodyPart(part, skin, along, Vector3.zero, c.dropSounds, c.transform, out piece, out cutAt, out outWay))
        {
            // couldn't be cut there: it comes off whole (a stump that won't cut stays as it is)
            if (!again)
            {
                c.Detach(i);
                c.sawnParts |= 1 << i;
            }
            return;
        }
        c.sawnParts |= 1 << i;
        // what's left on is cut again by a later saw
        c.stumpSkins[i] = skin;
        if (piece == null)
        {
            return;
        }
        Rigidbody rb = piece.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = c.GoingNow + outWay * 1.2f + Vector3.up * 0.6f;
            GillaGoreBudget.BodyPhysics(rb);
        }
        TornPiece tp = piece.GetComponent<TornPiece>();
        if (!again)
        {
            c.Keep(i, piece);
            // a piece everyone knows by the body and part (a saw slicing it tells the room by this)
            GillaSlice.Name(piece, new PieceKey(PieceKey.Body, c.Id, (byte)i, 0), c);
        }
        else
        {
            // sawn again: the part off it (lying there, or in a hand) stays the body's; this piece is a loose
            // one of its own (its own materials, timing out), known by the body, the part and how many times
            // it's been sawn, alike on every headset
            int n = Mathf.Min(c.recuts[i]++, 9);
            GillaSlice.Name(piece, new PieceKey(PieceKey.Body, c.Id, (byte)(20 + i * 10 + n), 0), c);
        }
        if (tp != null)
        {
            tp.enabled = true;
            tp.dropSounds = c.dropSounds;
        }
        // what's past the cut no longer stops anything on the body
        if (c.limbs[i] != null)
        {
            foreach (Collider col in c.limbs[i])
            {
                if (col == null) continue;
                if (along.In(c.BodyOf(col.transform.position)).x * Mathf.Sign(Vector3.Dot(c.WorldWay(along.n), outWay)) > 0f)
                {
                    col.enabled = false;
                }
            }
        }
        Sfx.Play(c.tearSounds, cutAt, 0.8f, 0.95f, 1.12f);
        if (c.blood != null)
        {
            Blood.Burst(cutAt, outWay, c.blood, part != ApePart.Head ? 0.6f : 1f);
            Transform spurt = c.wounds[i] != null ? c.wounds[i] : skin.transform;
            Blood.Spray(spurt, -outWay, c.blood, 3f, 70, 4, 1f);
        }
        GillaSplatter.Around(cutAt, part == ApePart.Head ? 1.2f : 0.9f, null);
        Vector3 scale = c.transform.lossyScale;
        GillaStrands.Between(skin.transform, piece.transform, cutAt, outWay, Vector3.zero, (part == ApePart.Head ? 0.065f : 0.05f) * scale.y, part == ApePart.Head ? 18 : 15, 0, 0f);
    }

    // A part (a piece off it) sliced in two (GillaSlice): it's not the body's any more.
    internal void Sliced(int part)
    {
        if (part < 1 || part > 3)
        {
            return;
        }
        List<(int, bool)> drop = new List<(int, bool)>();
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == this && kv.Value.part == part) drop.Add(kv.Key);
        }
        foreach ((int, bool) key in drop) holds.Remove(key);
        if (off[part])
        {
            parts[part] = null;
        }
        told[part] = true;
        recycling[part] = false;
        if (IsSawn(part))
        {
            sawnAgain.Add(part);
        }
    }

    // ---- skins of its own ------------------------------------------------------------------------------
    // A skin whose bones aren't all in the skeleton (a loose cosmetic): each bone that isn't follows the
    // nearest of its parents that is.
    private SkinnedMeshRenderer CopyLoose(SkinnedMeshRenderer smr)
    {
        Transform onto;
        if (!skeleton.TryGetValue(smr.transform, out onto))
        {
            onto = transform;
        }
        SkinnedMeshRenderer copy = onto.gameObject.AddComponent<SkinnedMeshRenderer>();
        copy.sharedMesh = smr.sharedMesh;
        copy.sharedMaterials = Copies(Dismemberment.WithCaps(smr));
        Transform[] src = smr.bones;
        Transform[] mapped = new Transform[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            Transform t = src[i];
            while (t != null && !skeleton.TryGetValue(t, out mapped[i]))
            {
                t = t.parent;
            }
            if (mapped[i] == null)
            {
                mapped[i] = onto;
            }
        }
        copy.bones = mapped;
        Transform root;
        if (smr.rootBone != null && skeleton.TryGetValue(smr.rootBone, out root))
        {
            copy.rootBone = root;
        }
        copy.localBounds = smr.localBounds;
        copy.updateWhenOffscreen = true;
        copy.shadowCastingMode = smr.shadowCastingMode;
        GillaSplatter.CarryOver(smr, copy);
        OwnMesh(copy);
        return copy;
    }

    // A skin drawing a mesh another body's wounds made (a dented or a sawn one, which go when they do):
    // given a copy of its own.
    private void OwnMesh(SkinnedMeshRenderer r)
    {
        if (r == null || r.sharedMesh == null)
        {
            return;
        }
        Mesh m = r.sharedMesh;
        bool crushed = GillaWounds.IsCrushed(m);
        if (!crushed && !GillaWounds.SawMade(m))
        {
            return;
        }
        Mesh own = Instantiate(m);
        own.name = m.name;
        if (crushed)
        {
            GillaWounds.CrushedToo(own);
        }
        r.sharedMesh = own;
        GillaOwnMeshes.Own(gameObject, own);
    }

    // ---- parts ---------------------------------------------------------------------------------------
    // Whether the body still has that part on it.
    public static bool HasPart(int id, ApePart part)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return false;
        }
        int i = Part(part);
        return c.parts[i] != null && !c.off[i];
    }

    // A piece not wanted: gone, its own meshes with it.
    private static void Drop(GameObject piece)
    {
        if (piece == null)
        {
            return;
        }
        List<MeshFilter> meshes = new List<MeshFilter>(piece.GetComponentsInChildren<MeshFilter>(true));
        TornArm arm;
        if (piece.TryGetComponent<TornArm>(out arm))
        {
            arm.AddMeshes(meshes);
        }
        piece.SetActive(false);
        Destroy(piece);
        for (int i = 0; i < meshes.Count; i++)
        {
            Mesh m = meshes[i] != null ? meshes[i].sharedMesh : null;
            if (m != null && (m.name.StartsWith("Corpse_") || m.name.StartsWith("Torn_")))
            {
                Destroy(m);
            }
        }
    }

    // How far a point (world) is from the part (0 the body).
    internal float HowFar(int part, Vector3 at)
    {
        if (part <= 0)
        {
            return Distance(box, at);
        }
        if (part > 3 || parts[part] == null)
        {
            return float.MaxValue;
        }
        return off[part] ? Distance(parts[part], at) : LimbDistance(part, at);
    }

    // ---- the recycler's -------------------------------------------------------------------------------
    // Who threw the part (0 the body) a moment ago (a PlayerId), else -1.
    public int ThrownBy(int part)
    {
        if (part < 0 || part > 3)
        {
            return -1;
        }
        if (thrownBy[part] < 0 || Time.time - thrownAt[part] > ThrownFor)
        {
            return -1;
        }
        return thrownBy[part];
    }

    private void Thrown(int part, int by)
    {
        if (part < 0 || part > 3)
        {
            return;
        }
        thrownBy[part] = by;
        thrownAt[part] = Time.time;
    }

    // Whether someone's holding the part (0 the body).
    public bool InHand(int part)
    {
        if (part == 0)
        {
            return InAHand;
        }
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == this && kv.Value.part == part)
            {
                return true;
            }
        }
        TornArm arm = ArmOf(part);
        return arm != null && arm.InHand;
    }

    // Whether the part (0 the body) is going into a recycler.
    public bool Recycling(int part)
    {
        if (part < 0 || part > 3)
        {
            return false;
        }
        return recycling[part] || recycling[0];
    }

    // The part (0 the body) goes into a recycler: let go of, its physics off; what's carried in.
    public Transform GoingIn(int part)
    {
        if (part < 0 || part > 3)
        {
            return null;
        }
        if (part != 0 && !off[part])
        {
            part = 0;
        }
        Transform thing = part == 0 ? transform : parts[part];
        if (thing == null)
        {
            return null;
        }
        recycling[part] = true;
        List<(int, bool)> drop = new List<(int, bool)>();
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == this && (part == 0 || kv.Value.part == part)) drop.Add(kv.Key);
        }
        foreach ((int, bool) key in drop) holds.Remove(key);
        GillaPull.Done(this);
        return thing;
    }

    // The part (0 the body) is all the way in: gone.
    public void Recycled(int part)
    {
        if (part < 0 || part > 3)
        {
            return;
        }
        if (part == 0)
        {
            bool other = false;
            for (int i = 0; i < All.Count; i++)
            {
                GillaCorpse o = All[i];
                if (o != null && o != this && o.Owner == Owner) other = true;
            }
            if (other) gameObject.SetActive(false);
            else GoIn(0f);
            return;
        }
        Transform t = parts[part];
        recycling[part] = false;
        if (t == null || !off[part])
        {
            return;
        }
        parts[part] = null;
        told[part] = true;
        Drop(t.gameObject);
    }
}
