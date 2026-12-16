// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's saw cuts through a part (rebuilt from its metadata: no method bodies survived).
// A saw through a head or an arm cuts its skin in two along the blade's plane (GillaRip, in the body's
// rest-pose space): what's past the plane comes off as the piece (SawPiece: baked where it is, its cut
// end raw flesh; an ape's arm a TornArm of what's left of it), what's this side stays on the body, its
// skin cut there and its cut end capped with flesh (a skin of its own on the same bones: SawnFleshSkins).
// The cuts are begun as soon as the saw bites (a kerf: SawAhead / BeginSaw, on worker threads), so they
// are ready when it's through (SawReady / SawSkinReady / SawPartReady; GillaSaw.WhenCut waits on them).
// A part sawn again (what's left of it) is cut again, its earlier flesh split along the new plane too
// (EarlierFlesh / FleshSide). Everything a cut made is the wounds' own (sawnMade) and goes on Clear.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;
using Random = UnityEngine.Random;

public partial class GillaWounds
{
    private const int SawSeed = 0;
    private const int MostSawBegun = 8;
    private const float SawPieceLife = 40f;
    private static readonly int RipOnId = Shader.PropertyToID("_RipOn");
    private static readonly ProfilerMarker LandMark = new ProfilerMarker("Gilla.Wound.Land");
    private static readonly ProfilerMarker PrepMark = new ProfilerMarker("Gilla.Wound.Prep");
    private static readonly ProfilerMarker MarkMark = new ProfilerMarker("Gilla.Wound.Mark");
    private static readonly ProfilerMarker SawMark = new ProfilerMarker("Gilla.Wound.Saw");

    // What the saw made here (meshes, materials, objects: destroyed on Clear), the flesh skins capping the
    // parts' cut ends, and the plane each part was sawn at (body space; its normal out to the piece).
    private readonly List<UnityEngine.Object> sawnMade = new List<UnityEngine.Object>();
    private readonly List<SkinnedMeshRenderer> sawnFlesh = new List<SkinnedMeshRenderer>();
    private readonly Dictionary<ApePart, GillaRip.Along> sawnAt = new Dictionary<ApePart, GillaRip.Along>();
    private readonly List<(SkinnedMeshRenderer skin, Mesh mesh, Material[] mats, bool on)> sawnFrom = new List<(SkinnedMeshRenderer, Mesh, Material[], bool)>();
    private readonly List<(Mesh mesh, GillaRip.Along along)> sawBegun = new List<(Mesh, GillaRip.Along)>();
    private CancellationTokenSource sawDrop;
    // Every mesh any saw cut made (so a body made from a copy owns its own copies of them).
    private static readonly HashSet<Mesh> sawMeshes = new HashSet<Mesh>();

    // How long the last saw cut waited on its halves, the worst wait, and why the last one wasn't made.
    public static float LastSawWaitMs;
    public static float WorstSawWaitMs;
    public static string LastSawRefused = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void FreshSaws()
    {
        sawMeshes.Clear();
        LastSawWaitMs = 0f;
        WorstSawWaitMs = 0f;
        LastSawRefused = "";
        ForgetPoses();
    }

    // ---- the kerf's plane ---------------------------------------------------------------------------
    public void Kerf(int slot, GoreSection section, GillaRip.Along along, Vector3 middle, Vector3 way, Vector3 half, bool now)
    {
        Vector3 n = along.IsMiddle && along.n.sqrMagnitude < 0.25f ? Vector3.right : along.n;
        Kerf(slot, section, n, middle, way, half, now);
        if (slot < 0 || slot >= Kerfs || !kerfCuts[slot].on)
        {
            return;
        }
        KerfCut k = kerfCuts[slot];
        if (!SameCut(k.along, along))
        {
            k.along = along;
            k.meshes.Clear();
            SawAhead(k);
        }
    }

    public int KerfOn(GoreSection section, GillaRip.Along along)
    {
        return KerfOn(section, along.n);
    }

    // A kerf on a part: its cut begun now (the part's skin, along the blade), so it's ready when through.
    private void SawAhead(KerfCut k)
    {
        if (k == null || !k.on)
        {
            return;
        }
        ApePart part;
        if (!GillaSaw.PartOf(k.section, out part) || Gone(k.section))
        {
            return;
        }
        if (sawDrop == null)
        {
            sawDrop = new CancellationTokenSource();
        }
        List<Mesh> begun = BeginSaw(k.section, k.along, sawDrop.Token);
        for (int i = 0; i < begun.Count; i++)
        {
            if (!k.meshes.Contains(begun[i]))
            {
                k.meshes.Add(begun[i]);
            }
        }
    }

    // Whether the kerf's skins (this section's) are cut by it.
    private bool KerfCuts(SkinnedMeshRenderer s, GoreSection section)
    {
        if (s == null)
        {
            return false;
        }
        List<SkinnedMeshRenderer> on = SectionSkins(section);
        return on.Contains(s);
    }

    // ---- ready ------------------------------------------------------------------------------------------
    internal bool SawReady(GoreSection section, GillaRip.Along along)
    {
        Find();
        List<SkinnedMeshRenderer> on = SectionSkins(section);
        for (int i = 0; i < on.Count; i++)
        {
            if (!SawSkinReady(on[i], along))
            {
                return false;
            }
        }
        return true;
    }

    // The skin's halves along the plane are cut (begun now if they weren't). A skin that can't be cut
    // (none, unreadable) is ready: the cut's made the old way.
    internal static bool SawSkinReady(SkinnedMeshRenderer skin, GillaRip.Along along)
    {
        if (skin == null || skin.sharedMesh == null || !skin.sharedMesh.isReadable)
        {
            return true;
        }
        Mesh m = skin.sharedMesh;
        GillaWounds w = skin.GetComponentInParent<GillaWounds>();
        if (w != null)
        {
            along = w.SnapAlong(m, along);
        }
        if (!GillaRip.IsBegun(m, SawSeed, along))
        {
            if (w != null)
            {
                w.Begin(m, along);
            }
            else
            {
                GillaRip.Begin(m, SawSeed, along, CancellationToken.None);
            }
        }
        return GillaRip.IsReady(m, SawSeed, along);
    }

    internal static bool SawPartReady(Dismemberment copy, ApePart part, GillaRip.Along along)
    {
        if (copy == null)
        {
            return true;
        }
        Dismemberment.Part p = copy.Find(part);
        if (p == null || p.renderer == null || (p.torn && !p.sawn))
        {
            return true;
        }
        return SawSkinReady(p.renderer, along);
    }

    // The section's skins start being cut along the plane (worker threads); the meshes begun.
    internal List<Mesh> BeginSaw(GoreSection section, GillaRip.Along along, CancellationToken drop)
    {
        Find();
        List<Mesh> begun = new List<Mesh>();
        List<SkinnedMeshRenderer> on = SectionSkins(section);
        for (int i = 0; i < on.Count; i++)
        {
            BeginOn(on[i], along, drop, begun);
        }
        return begun;
    }

    private void BeginOn(SkinnedMeshRenderer s, GillaRip.Along along, CancellationToken drop, List<Mesh> begun)
    {
        if (s == null || s.sharedMesh == null || !s.sharedMesh.isReadable)
        {
            return;
        }
        Mesh m = s.sharedMesh;
        GillaRip.Along a = SnapAlong(m, along);
        if (!GillaRip.IsBegun(m, SawSeed, a))
        {
            GillaRip.Begin(m, SawSeed, a, drop);
            Begun(m, a);
        }
        begun.Add(m);
    }

    private void Begin(Mesh m, GillaRip.Along along)
    {
        if (sawDrop == null)
        {
            sawDrop = new CancellationTokenSource();
        }
        GillaRip.Begin(m, SawSeed, along, sawDrop.Token);
        Begun(m, along);
    }

    private void Begun(Mesh m, GillaRip.Along along)
    {
        sawBegun.Add((m, along));
        while (sawBegun.Count > MostSawBegun)
        {
            GillaRip.Forget(sawBegun[0].mesh, SawSeed, sawBegun[0].along);
            sawBegun.RemoveAt(0);
        }
    }

    // A plane near enough one already begun on this mesh is that one (the blade sways a little as it
    // goes through; the cut's the one it started).
    private GillaRip.Along SnapAlong(Mesh m, GillaRip.Along along)
    {
        for (int i = sawBegun.Count - 1; i >= 0; i--)
        {
            if (sawBegun[i].mesh == m && SameCut(sawBegun[i].along, along))
            {
                return sawBegun[i].along;
            }
        }
        return along;
    }

    private static bool SameCut(GillaRip.Along a, GillaRip.Along b)
    {
        if (a.IsMiddle != b.IsMiddle)
        {
            return false;
        }
        if (a.IsMiddle)
        {
            return true;
        }
        float d = Vector3.Dot(a.n, b.n);
        if (Mathf.Abs(d) < 0.995f)
        {
            return false;
        }
        float off = d > 0f ? b.off : -b.off;
        return Mathf.Abs(a.off - off) < 0.012f;
    }

    // ---- the cut ----------------------------------------------------------------------------------------
    // A saw's through an ape copy's arm: what's past the plane comes off as a torn arm of what's left of
    // it, the rest stays on, cut. False when it can't be cut so (the caller takes the arm off whole).
    internal bool SawArm(ApePart part, GillaRip.Along along, Vector3 impulse, out GameObject piece, out Vector3 cutAt, out Vector3 outWay)
    {
        piece = null;
        cutAt = Vector3.zero;
        outWay = Vector3.zero;
        Find();
        if (copy == null || part == ApePart.Head)
        {
            return false;
        }
        Dismemberment.Part p = copy.Find(part);
        if (p == null || p.renderer == null)
        {
            LastSawRefused = "no arm";
            return false;
        }
        SkinnedMeshRenderer skin = p.renderer;
        GillaRip.Half cut;
        int keep;
        if (!Halves(part, skin, ref along, out cut, out GillaRip.Half gone, out keep))
        {
            return false;
        }
        List<Mesh> earlier = EarlierFlesh(part, skin, along, keep);
        piece = copy.spawnPieces ? SawArmPiece(part, along, impulse, out cutAt, out outWay, gone, keep, earlier) : null;
        if (piece == null)
        {
            CutEnds(part, along, gone, keep, out cutAt, out outWay);
            DropAll(earlier);
        }
        KeepCut(part, skin, cut, along, keep);
        return true;
    }

    private GameObject SawArmPiece(ApePart part, GillaRip.Along along, Vector3 impulse, out Vector3 cutAt, out Vector3 outWay, GillaRip.Half cut, int keep, List<Mesh> earlier)
    {
        CutEnds(part, along, cut, keep, out cutAt, out outWay);
        Dismemberment.Part p = copy.Find(part);
        SkinnedMeshRenderer skin = p.renderer;
        Mesh goneSkin = cut.skin;
        if (goneSkin == null || goneSkin.vertexCount == 0)
        {
            return null;
        }
        string name = "Torn_" + part.ToString() + (copy.pieceOwner >= 0 ? "_" + copy.pieceOwner : "");
        Material[] ripped = PieceMaterials(skin.sharedMaterials, out List<Material> temp);
        Mesh was = skin.sharedMesh;
        Mesh own = UnityEngine.Object.Instantiate(goneSkin);
        own.name = name;
        TornArm arm;
        skin.sharedMesh = own;
        try
        {
            arm = TornArm.Make(skin, name, part == ApePart.ArmL, ripped, copy.transform.forward, impulse, Random.insideUnitSphere * 3f);
        }
        finally
        {
            skin.sharedMesh = was;
        }
        // its own copies of the materials (drawing the flesh at its cut): it was left drawing the temporary
        // ones destroyed just below, and showed magenta
        if (arm != null && arm.Piece != null)
        {
            TornPiece owner = arm.Piece;
            arm.CopyMaterials(m =>
            {
                Material[] own = owner.Own(m);
                Rip(own);
                return own;
            });
        }
        for (int i = 0; i < temp.Count && (arm == null || arm.Piece != null); i++)
        {
            UnityEngine.Object.Destroy(temp[i]);
        }
        if (arm == null)
        {
            UnityEngine.Object.Destroy(own);
            return SawPiece(part, skin, along, impulse, true, copy.dropSounds, copy.pieceLifetime, copy.transform, out cutAt, out outWay, cut, keep, earlier);
        }
        GameObject go = arm.gameObject;
        GillaOwnMeshes.Own(go, own);
        // its cut end: the flesh baked where it is, on the arm's link nearest the cut
        Transform near = ArmLink(skin, part, cutAt);
        List<Mesh> flesh = new List<Mesh>();
        if (cut.inside != null)
        {
            flesh.Add(cut.inside);
        }
        flesh.AddRange(earlier);
        for (int i = 0; i < flesh.Count; i++)
        {
            Mesh baked = Bake(skin, flesh[i], "Torn_Flesh");
            if (baked == null)
            {
                continue;
            }
            GameObject f = FleshObject(baked, skin.transform, skin.gameObject.layer);
            if (f == null)
            {
                continue;
            }
            GillaOwnMeshes.Own(go, baked);
            if (near != null)
            {
                f.transform.SetParent(near, true);
                arm.TakeGore(f.transform, near);
            }
            else
            {
                f.transform.SetParent(go.transform, true);
            }
            MeshRenderer fr = f.GetComponent<MeshRenderer>();
            if (fr != null && arm.Piece != null)
            {
                fr.sharedMaterials = arm.Piece.Own(fr.sharedMaterials);
            }
        }
        DropAll(earlier);
        if (arm.Piece != null)
        {
            arm.Piece.dropSounds = copy.dropSounds;
            arm.Piece.life = copy.pieceLifetime;
            arm.Piece.BleedsFrom(cutAt);
        }
        arm.OutOfDoors();
        IgnoreBody(null, arm, copy.transform);
        Spurts(go.transform, cutAt, -outWay);
        return go;
    }

    // A saw's through a part of a body (a copy's head, any part of a body): what's past the plane comes
    // off as a piece baked where it is, the rest stays on, cut. owner: the body whose colliders it's
    // let through. False when it can't be cut so.
    internal bool SawBodyPart(ApePart part, SkinnedMeshRenderer skin, GillaRip.Along along, Vector3 impulse, AudioClip[] dropSounds, Transform owner, out GameObject piece, out Vector3 cutAt, out Vector3 outWay)
    {
        piece = null;
        cutAt = Vector3.zero;
        outWay = Vector3.zero;
        Find();
        GillaRip.Half cut;
        GillaRip.Half gone;
        int keep;
        if (!Halves(part, skin, ref along, out cut, out gone, out keep))
        {
            return false;
        }
        List<Mesh> earlier = EarlierFlesh(part, skin, along, keep);
        bool throwIt = copy == null || copy.spawnPieces;
        float life = copy != null ? copy.pieceLifetime : SawPieceLife;
        piece = SawPiece(part, skin, along, impulse, throwIt, dropSounds, life, owner, out cutAt, out outWay, gone, keep, earlier);
        DropAll(earlier);
        KeepCut(part, skin, cut, along, keep);
        return true;
    }

    // Both halves of the skin along the plane (waiting for them if they're not done yet), and the side
    // the body keeps.
    private bool Halves(ApePart part, SkinnedMeshRenderer skin, ref GillaRip.Along along, out GillaRip.Half cut, out GillaRip.Half gone, out int keep)
    {
        cut = null;
        gone = null;
        keep = 1;
        if (skin == null || skin.sharedMesh == null)
        {
            LastSawRefused = "no skin to saw";
            return false;
        }
        Mesh m = skin.sharedMesh;
        if (!m.isReadable)
        {
            LastSawRefused = m.name + " isn't readable";
            return false;
        }
        if (!bones.ContainsKey("spine"))
        {
            LastSawRefused = "no spine";
            return false;
        }
        along = SnapAlong(m, along);
        keep = KeepSign(along);
        using (SawMark.Auto())
        {
            Stopwatch clock = Stopwatch.StartNew();
            try
            {
                cut = GillaRip.Cut(m, keep, SawSeed, along);
                gone = GillaRip.Cut(m, -keep, SawSeed, along);
            }
            catch (Exception e)
            {
                LastSawRefused = "the cut failed: " + e.Message;
                Debug.LogException(e);
                return false;
            }
            LastSawWaitMs = (float)clock.Elapsed.TotalMilliseconds;
            WorstSawWaitMs = Mathf.Max(WorstSawWaitMs, LastSawWaitMs);
        }
        if (gone == null || gone.skin == null || gone.skin.vertexCount == 0 || cut == null)
        {
            LastSawRefused = "nothing past the cut";
            return false;
        }
        LastSawRefused = "";
        return true;
    }

    // The side of the plane the body keeps: the spine's (the body's middle).
    private int KeepSign(GillaRip.Along along)
    {
        (Transform bone, Matrix4x4 bind) spine;
        Vector3 middle = Vector3.zero;
        if (bones.TryGetValue("spine", out spine))
        {
            middle = spine.bind.inverse.MultiplyPoint3x4(Vector3.zero);
        }
        return along.In(middle).x >= 0f ? 1 : -1;
    }

    // Where the cut is (world) and the way out of it to the piece.
    private void CutEnds(ApePart part, GillaRip.Along along, GillaRip.Half cut, int keep, out Vector3 cutAt, out Vector3 outWay)
    {
        Vector3 body = cut != null ? cut.middle : along.Out(Vector3.zero);
        string bone = BodyBone(SectionOf(part), body);
        cutAt = WorldPoint(bone, body);
        outWay = WorldWay(bone, along.Way(Vector3.right * -keep));
    }

    // What's past the plane, as a piece: the skin's half (and the flesh at its cut end) baked where it is.
    private GameObject SawPiece(ApePart part, SkinnedMeshRenderer skin, GillaRip.Along along, Vector3 impulse, bool throwIt, AudioClip[] dropSounds, float life, Transform owner, out Vector3 cutAt, out Vector3 outWay, GillaRip.Half cut, int keep, List<Mesh> earlier)
    {
        CutEnds(part, along, cut, keep, out cutAt, out outWay);
        if (!throwIt || skin == null || cut == null || cut.skin == null)
        {
            return null;
        }
        string name = "Torn_" + part.ToString() + (copy != null && copy.pieceOwner >= 0 ? "_" + copy.pieceOwner : "");
        Mesh baked = Bake(skin, cut.skin, name);
        if (baked == null || baked.vertexCount == 0)
        {
            if (baked != null)
            {
                UnityEngine.Object.Destroy(baked);
            }
            return null;
        }
        GameObject go = new GameObject(name);
        go.layer = 2;
        go.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
        go.AddComponent<MeshFilter>().sharedMesh = baked;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = baked.bounds.center;
        box.size = Vector3.Max(baked.bounds.size * 0.85f, Vector3.one * 0.03f);
        Rigidbody rb = go.AddComponent<Rigidbody>();
        rb.mass = part == ApePart.Head ? 3f : 2f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        // speculative till the gore budget looks it over (the newest few continuous, the rest discrete)
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.linearVelocity = impulse;
        rb.angularVelocity = Random.insideUnitSphere * 3f;
        TornPiece tp = go.AddComponent<TornPiece>();
        tp.dropSounds = dropSounds;
        tp.life = life > 0f ? life : SawPieceLife;
        Material[] ripped = PieceMaterials(skin.sharedMaterials, out List<Material> temp);
        mr.sharedMaterials = tp.Own(ripped);
        for (int i = 0; i < temp.Count; i++)
        {
            UnityEngine.Object.Destroy(temp[i]);
        }
        Rip(mr.sharedMaterials);
        GillaOwnMeshes.Own(go, baked);
        List<Mesh> flesh = new List<Mesh>();
        if (cut.inside != null)
        {
            flesh.Add(cut.inside);
        }
        if (earlier != null)
        {
            flesh.AddRange(earlier);
        }
        for (int i = 0; i < flesh.Count; i++)
        {
            Mesh f = Bake(skin, flesh[i], "Torn_Flesh");
            if (f == null)
            {
                continue;
            }
            GameObject fo = FleshObject(f, skin.transform, 2);
            if (fo == null)
            {
                UnityEngine.Object.Destroy(f);
                continue;
            }
            fo.transform.SetParent(go.transform, true);
            MeshRenderer fr = fo.GetComponent<MeshRenderer>();
            fr.sharedMaterials = tp.Own(fr.sharedMaterials);
            GillaOwnMeshes.Own(go, f);
        }
        IgnoreBody(box, null, owner);
        GillaDoor.OutOfSlabs(go.transform, mr.bounds, rb);
        tp.BleedsFrom(cutAt);
        Spurts(go.transform, cutAt, -outWay);
        return go;
    }

    // Blood from the piece's cut end a while (its own anchor, so it goes with it).
    private void Spurts(Transform on, Vector3 at, Vector3 way)
    {
        Material blood = copy != null ? copy.bloodMaterial : (corpse != null ? corpse.BloodMaterial : null);
        if (blood == null || on == null)
        {
            return;
        }
        GameObject anchorGo = new GameObject("BloodAnchor");
        Transform anchor = anchorGo.transform;
        anchor.SetParent(on, false);
        anchor.position = at;
        Vector3 dir = way.sqrMagnitude > 1e-8f ? way.normalized : Vector3.down;
        Blood.Spray(anchor, dir, blood, 2f, 45, 3, 1f);
    }

    // The piece doesn't hit the body it came off, nor you.
    private static void IgnoreBody(Collider c, TornArm arm, Transform owner)
    {
        if (c == null && arm == null)
        {
            return;
        }
        List<Collider> others = new List<Collider>();
        if (owner != null)
        {
            Rigidbody body = owner.GetComponentInParent<Rigidbody>();
            Transform root = body != null ? body.transform : owner;
            others.AddRange(root.GetComponentsInChildren<Collider>(true));
        }
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player != null)
        {
            others.AddRange(player.GetComponentsInChildren<Collider>(true));
        }
        for (int i = 0; i < others.Count; i++)
        {
            if (others[i] == null || others[i] == c)
            {
                continue;
            }
            if (arm != null)
            {
                arm.Ignore(others[i]);
            }
            else
            {
                Physics.IgnoreCollision(c, others[i]);
            }
        }
    }

    // What stays: the skin cut along the plane, its cut end raw (its own materials, ripped), capped with
    // flesh on the same bones; the plane kept for the stump.
    private void KeepCut(ApePart part, SkinnedMeshRenderer skin, GillaRip.Half cut, GillaRip.Along along, int keep)
    {
        if (skin == null || cut == null)
        {
            return;
        }
        bool known = false;
        for (int i = 0; i < sawnFrom.Count; i++)
        {
            known |= sawnFrom[i].skin == skin;
        }
        if (!known)
        {
            sawnFrom.Add((skin, skin.sharedMesh, skin.sharedMaterials, skin.enabled));
        }
        Mesh made = cut.skin;
        if (made == null || made.vertexCount == 0 || made.triangles.Length == 0)
        {
            skin.enabled = false;
        }
        else
        {
            Mesh own = UnityEngine.Object.Instantiate(made);
            own.name = BaseName(skin.sharedMesh.name) + "_Sawn";
            MadeHere(own);
            sawMeshes.Add(own);
            skin.sharedMesh = own;
            Material[] mats = skin.sharedMaterials;
            skin.sharedMaterials = Ripped(mats, Told(mats));
        }
        GillaGoreAssets a = Assets;
        if (cut.inside != null && a != null && a.lump != null && skin.enabled)
        {
            Mesh flesh = UnityEngine.Object.Instantiate(cut.inside);
            flesh.name = "Corpse_SawnFlesh_" + part.ToString();
            MadeHere(flesh);
            sawMeshes.Add(flesh);
            Material fm = FleshOpen(a.lump, a.lump.name + "_Sawn");
            MadeHere(fm);
            GameObject go = Skinned("SawnFlesh_" + part.ToString(), flesh, skin, fm);
            if (go != null)
            {
                MadeHere(go);
                sawnFlesh.Add(go.GetComponent<SkinnedMeshRenderer>());
            }
        }
        // the plane, its normal out to the piece
        sawnAt[part] = keep > 0 ? GillaRip.Along.Across(-along.n, -along.off) : along;
    }

    private void MadeHere(UnityEngine.Object o)
    {
        if (o != null && !sawnMade.Contains(o))
        {
            sawnMade.Add(o);
        }
    }

    // The flesh skins capping the parts' cut ends.
    internal IEnumerable<SkinnedMeshRenderer> SawnFleshSkins()
    {
        for (int i = 0; i < sawnFlesh.Count; i++)
        {
            if (sawnFlesh[i] != null)
            {
                yield return sawnFlesh[i];
            }
        }
    }

    // Whether a saw cut here made this (a mesh, a material, an object).
    internal bool MadeBySaw(UnityEngine.Object o)
    {
        return o != null && sawnMade.Contains(o);
    }

    // Whether any saw cut made this mesh (on any body).
    internal static bool SawMade(Mesh m)
    {
        return m != null && sawMeshes.Contains(m);
    }

    // A made mesh's name back to its source's ("Ape_Head_Half_Sawn" -> "Ape_Head").
    private static string BaseName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return "Mesh";
        }
        string[] tails = { "_Sawn", "_Half", "_Inside", "(Clone)", " (Instance)" };
        bool cut = true;
        while (cut)
        {
            cut = false;
            for (int i = 0; i < tails.Length; i++)
            {
                if (name.EndsWith(tails[i], StringComparison.Ordinal) && name.Length > tails[i].Length)
                {
                    name = name.Substring(0, name.Length - tails[i].Length).TrimEnd();
                    cut = true;
                }
            }
        }
        return name;
    }

    // Whether these materials already draw the rip (a cut skin's own, ripped).
    private bool Told(Material[] mats)
    {
        if (mats == null || mats.Length == 0)
        {
            return false;
        }
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null)
            {
                continue;
            }
            if (!sawnMade.Contains(mats[i]) || !mats[i].HasProperty(RipOnId) || mats[i].GetFloat(RipOnId) < 0.5f)
            {
                return false;
            }
        }
        return true;
    }

    // The skin's materials, ripped (its own copies, drawing the flesh at the cut: Gilla/ApeWounded's _RipOn),
    // still getting the wounds and kerfs (they're among the skin's materials). told: they're that already.
    private Material[] Ripped(Material[] mats, bool told)
    {
        if (mats == null || told)
        {
            return mats;
        }
        Material[] now = new Material[mats.Length];
        GillaGoreAssets a = Assets;
        for (int i = 0; i < mats.Length; i++)
        {
            Material m = mats[i];
            if (m == null)
            {
                continue;
            }
            if (OwnLook(m))
            {
                now[i] = m;
                continue;
            }
            Material r;
            if (m.HasProperty(RipOnId))
            {
                r = new Material(m);
                r.name = m.name + "_Sawn";
            }
            else if (a != null && a.wound != null)
            {
                r = WoundedCopy(m);
                r.name = m.name + "_Sawn";
            }
            else
            {
                now[i] = m;
                continue;
            }
            r.SetFloat(RipOnId, 1f);
            MadeHere(r);
            if (!skinMats.Contains(r))
            {
                skinMats.Add(r);
            }
            now[i] = r;
        }
        Uniforms();
        KerfUniforms();
        return now;
    }

    // A piece's materials before it owns them (temp: copies made here, to destroy once it has its own).
    private static Material[] PieceMaterials(Material[] mats, out List<Material> temp)
    {
        temp = new List<Material>();
        if (mats == null)
        {
            return new Material[0];
        }
        Material[] now = new Material[mats.Length];
        GillaGoreAssets a = Assets;
        for (int i = 0; i < mats.Length; i++)
        {
            Material m = mats[i];
            if (m != null && !m.HasProperty(RipOnId) && !OwnLook(m) && a != null && a.wound != null)
            {
                m = WoundedCopy(m);
                temp.Add(m);
            }
            now[i] = m;
        }
        return now;
    }

    private static void Rip(Material[] mats)
    {
        if (mats == null)
        {
            return;
        }
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] != null && mats[i].HasProperty(RipOnId))
            {
                mats[i].SetFloat(RipOnId, 1f);
            }
        }
    }

    // The flesh at the cut ends of a part sawn before: split along the new plane, this side kept on the
    // body, the other side's meshes given back (skinned, as they were) for the piece.
    private List<Mesh> EarlierFlesh(ApePart part, SkinnedMeshRenderer skin, GillaRip.Along along, int keep)
    {
        List<Mesh> past = new List<Mesh>();
        string tag = "SawnFlesh_" + part.ToString();
        for (int i = sawnFlesh.Count - 1; i >= 0; i--)
        {
            SkinnedMeshRenderer r = sawnFlesh[i];
            if (r == null)
            {
                sawnFlesh.RemoveAt(i);
                continue;
            }
            if (r.name != tag || r.sharedMesh == null)
            {
                continue;
            }
            Split(r, past, along, keep, () => sawnFlesh.Remove(r));
        }
        return past;
    }

    private void Split(SkinnedMeshRenderer r, List<Mesh> past, GillaRip.Along along, int keep, Action gone)
    {
        Mesh m = r.sharedMesh;
        Mesh here = FleshSide(m, along, keep, m.name);
        Mesh there = FleshSide(m, along, -keep, m.name + "_Off");
        if (there != null)
        {
            MadeHere(there);
            past.Add(there);
        }
        if (here == null)
        {
            GameObject go = r.gameObject;
            gone();
            UnityEngine.Object.Destroy(go);
            return;
        }
        MadeHere(here);
        sawMeshes.Add(here);
        r.sharedMesh = here;
    }

    // The part of a mesh on one side of the plane (sign: +1 the frame's +x), the triangles across it cut
    // at it: positions, normals, weights and every UV channel carried. Null when nothing's on that side.
    private static Mesh FleshSide(Mesh m, GillaRip.Along along, int sign, string name)
    {
        if (m == null || !m.isReadable)
        {
            return null;
        }
        Vector3[] oAt = m.vertices;
        int n = oAt.Length;
        if (n == 0)
        {
            return null;
        }
        Vector3[] oN = m.normals;
        bool hasN = oN != null && oN.Length == n;
        BoneWeight[] oW = m.boneWeights;
        bool hasW = oW != null && oW.Length == n;
        List<Vector4>[] oUv = new List<Vector4>[4];
        for (int c = 0; c < 4; c++)
        {
            List<Vector4> l = new List<Vector4>();
            m.GetUVs(c, l);
            oUv[c] = l.Count == n ? l : null;
        }
        float[] d = new float[n];
        for (int i = 0; i < n; i++)
        {
            d[i] = along.In(oAt[i]).x * sign;
        }
        int[] map = new int[n];
        for (int i = 0; i < n; i++)
        {
            map[i] = -1;
        }
        List<Vector3> at = new List<Vector3>(n);
        List<Vector3> normals = new List<Vector3>(hasN ? n : 0);
        List<BoneWeight> weights = new List<BoneWeight>(hasW ? n : 0);
        List<Vector4>[] uvs = new List<Vector4>[4];
        for (int c = 0; c < 4; c++)
        {
            uvs[c] = oUv[c] != null ? new List<Vector4>(n) : null;
        }
        Dictionary<long, int> crossed = new Dictionary<long, int>();

        int Keep(int i)
        {
            if (map[i] >= 0)
            {
                return map[i];
            }
            map[i] = at.Count;
            at.Add(oAt[i]);
            if (hasN) normals.Add(oN[i]);
            if (hasW) weights.Add(oW[i]);
            for (int c = 0; c < 4; c++)
            {
                if (uvs[c] != null) uvs[c].Add(oUv[c][i]);
            }
            return map[i];
        }

        int Cross(int inside, int outside)
        {
            long key = ((long)inside << 32) | (uint)outside;
            int found;
            if (crossed.TryGetValue(key, out found))
            {
                return found;
            }
            float t;
            if (!Crossing(along, oAt[inside], oAt[outside], out t))
            {
                t = 0f;
            }
            found = at.Count;
            at.Add(Vector3.Lerp(oAt[inside], oAt[outside], t));
            if (hasN) normals.Add(Vector3.Lerp(oN[inside], oN[outside], t).normalized);
            if (hasW) weights.Add(GillaRip.MixWeights(oW[inside], oW[outside], t));
            for (int c = 0; c < 4; c++)
            {
                if (uvs[c] != null) uvs[c].Add(Vector4.Lerp(oUv[c][inside], oUv[c][outside], t));
            }
            crossed[key] = found;
            return found;
        }

        int subs = m.subMeshCount;
        List<int>[] tris = new List<int>[subs];
        int total = 0;
        for (int s = 0; s < subs; s++)
        {
            int[] t = m.GetTriangles(s);
            List<int> now = new List<int>(t.Length);
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                int a = t[i], b = t[i + 1], c = t[i + 2];
                bool ia = d[a] >= 0f, ib = d[b] >= 0f, ic = d[c] >= 0f;
                int count = (ia ? 1 : 0) + (ib ? 1 : 0) + (ic ? 1 : 0);
                if (count == 0)
                {
                    continue;
                }
                if (count == 3)
                {
                    now.Add(Keep(a)); now.Add(Keep(b)); now.Add(Keep(c));
                    continue;
                }
                // turn the triangle so its odd one out comes first (winding kept)
                int p = a, q = b, r = c;
                bool ip = ia, iq = ib, ir = ic;
                bool odd = count == 1;
                if (ip != odd)
                {
                    if (iq == odd) { p = b; q = c; r = a; ip = ib; iq = ic; ir = ia; }
                    else { p = c; q = a; r = b; ip = ic; iq = ia; ir = ib; }
                }
                if (count == 1)
                {
                    // p in, q and r out
                    int kp = Keep(p);
                    int pq = Cross(p, q);
                    int pr = Cross(p, r);
                    now.Add(kp); now.Add(pq); now.Add(pr);
                }
                else
                {
                    // p out, q and r in
                    int kq = Keep(q);
                    int kr = Keep(r);
                    int qp = Cross(q, p);
                    int rp = Cross(r, p);
                    now.Add(qp); now.Add(kq); now.Add(kr);
                    now.Add(qp); now.Add(kr); now.Add(rp);
                }
            }
            tris[s] = now;
            total += now.Count;
        }
        if (total == 0)
        {
            return null;
        }
        Mesh made = new Mesh();
        made.name = name;
        if (at.Count > 65000)
        {
            made.indexFormat = IndexFormat.UInt32;
        }
        made.SetVertices(at);
        if (hasN) made.SetNormals(normals);
        for (int c = 0; c < 4; c++)
        {
            if (uvs[c] != null) made.SetUVs(c, uvs[c]);
        }
        if (hasW)
        {
            made.boneWeights = weights.ToArray();
            made.bindposes = m.bindposes;
        }
        made.subMeshCount = subs;
        for (int s = 0; s < subs; s++)
        {
            made.SetTriangles(tris[s], s);
        }
        made.RecalculateBounds();
        return made;
    }

    // Where the segment a..b crosses the plane (t along it, 0..1); false when it doesn't.
    private static bool Crossing(GillaRip.Along along, Vector3 a, Vector3 b, out float found)
    {
        float da = along.In(a).x;
        float db = along.In(b).x;
        found = 0f;
        if ((da >= 0f) == (db >= 0f) || Mathf.Abs(da - db) < 1e-9f)
        {
            return false;
        }
        found = Mathf.Clamp01(da / (da - db));
        return true;
    }

    // ---- pieces of a cut ------------------------------------------------------------------------------
    // A skinned mesh on the skin's bones, baked where it is now (in the skin's own space).
    private static Mesh Bake(SkinnedMeshRenderer skin, Mesh m, string name)
    {
        if (skin == null || m == null)
        {
            return null;
        }
        Mesh was = skin.sharedMesh;
        Mesh baked = new Mesh();
        baked.name = name;
        skin.sharedMesh = m;
        try
        {
            skin.BakeMesh(baked, false);
        }
        finally
        {
            skin.sharedMesh = was;
        }
        if (m.subMeshCount > 1 && baked.subMeshCount != m.subMeshCount)
        {
            baked.subMeshCount = m.subMeshCount;
        }
        baked.RecalculateBounds();
        return baked;
    }

    // A baked flesh mesh as an object where the skin is (the flesh's material, opened).
    private static GameObject FleshObject(Mesh baked, Transform at, int layer)
    {
        GillaGoreAssets a = Assets;
        if (a == null || a.lump == null || baked == null)
        {
            return null;
        }
        GameObject go = new GameObject("GoreBone_SawnFlesh");
        go.layer = layer;
        go.transform.SetPositionAndRotation(at.position, at.rotation);
        go.AddComponent<MeshFilter>().sharedMesh = baked;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        // one shared look for every piece's cut end (each piece makes its own copy of it: TornPiece.Own),
        // not a new material each cut that nothing ever let go of
        if (sawnPieceFlesh == null || sawnPieceFleshFrom != a.lump)
        {
            sawnPieceFlesh = FleshOpen(a.lump, a.lump.name + "_SawnPiece");
            sawnPieceFleshFrom = a.lump;
        }
        r.sharedMaterial = sawnPieceFlesh;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    private static Material sawnPieceFlesh;
    private static Material sawnPieceFleshFrom;

    // The flesh material for a cut's end: a copy of the crater flesh, opened, wet.
    private static Material FleshOpen(Material lump, string name)
    {
        if (lump == null)
        {
            return null;
        }
        Material m = new Material(lump);
        m.name = name;
        m.SetFloat("_Open", 1f);
        m.SetFloat("_Film", 0.26f);
        m.SetFloat("_Runs", 0.3f);
        m.SetFloat("_Least", 0.1f);
        m.SetFloat("_Pool", 0.45f);
        return m;
    }

    // A skin of its own on the same bones as this one (a cut's flesh cap that moves with it).
    private static GameObject Skinned(string name, Mesh mesh, SkinnedMeshRenderer skin, Material mat)
    {
        if (mesh == null || skin == null)
        {
            return null;
        }
        GameObject go = new GameObject(name);
        go.layer = skin.gameObject.layer;
        go.transform.SetParent(skin.transform, false);
        SkinnedMeshRenderer s = go.AddComponent<SkinnedMeshRenderer>();
        s.sharedMesh = mesh;
        s.bones = skin.bones;
        s.rootBone = skin.rootBone;
        s.localBounds = skin.localBounds;
        s.updateWhenOffscreen = true;
        s.shadowCastingMode = ShadowCastingMode.Off;
        s.sharedMaterial = mat;
        return go;
    }

    // The skin's bone nearest a point (world).
    private static Transform NearestBone(SkinnedMeshRenderer skin, Vector3 at)
    {
        Transform best = null;
        float most = float.MaxValue;
        Transform[] bs = skin != null ? skin.bones : null;
        if (bs == null)
        {
            return null;
        }
        for (int i = 0; i < bs.Length; i++)
        {
            if (bs[i] == null) continue;
            float d = (bs[i].position - at).sqrMagnitude;
            if (d < most)
            {
                most = d;
                best = bs[i];
            }
        }
        return best;
    }

    // The arm's bone (of the three a torn arm's links copy) nearest a point (world).
    private static Transform ArmLink(SkinnedMeshRenderer skin, ApePart part, Vector3 at)
    {
        string side = part == ApePart.ArmL ? "_L" : "_R";
        Transform best = null;
        float most = float.MaxValue;
        Transform[] bs = skin != null ? skin.bones : null;
        if (bs == null)
        {
            return null;
        }
        for (int i = 0; i < bs.Length; i++)
        {
            Transform b = bs[i];
            if (b == null || (b.name != "upperarm" + side && b.name != "lowerarm" + side && b.name != "hand" + side))
            {
                continue;
            }
            float d = (b.position - at).sqrMagnitude;
            if (d < most)
            {
                most = d;
                best = b;
            }
        }
        return best;
    }

    private static void DropAll(List<Mesh> meshes)
    {
        // they're the wounds' own (sawnMade): nothing else to do with them
    }

    // ---- the sections' skins and bones -------------------------------------------------------------
    private static GoreSection SectionOf(ApePart part)
    {
        return part == ApePart.Head ? GoreSection.Head : (part == ApePart.ArmL ? GoreSection.ArmL : GoreSection.ArmR);
    }

    // The skins a section is drawn with: a part's own skin (and the flesh capping it), else the body's.
    private List<SkinnedMeshRenderer> SectionSkins(GoreSection section)
    {
        List<SkinnedMeshRenderer> on = new List<SkinnedMeshRenderer>();
        ApePart part;
        bool isPart = GillaSaw.PartOf(section, out part);
        if (isPart)
        {
            SkinnedMeshRenderer s = PartSkin(part);
            if (s != null)
            {
                on.Add(s);
            }
            return on;
        }
        if (skins == null)
        {
            return on;
        }
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer s = skins[i];
            if (s == null || !Drawn(s))
            {
                continue;
            }
            if (IsPartSkin(s))
            {
                continue;
            }
            on.Add(s);
        }
        return on;
    }

    private SkinnedMeshRenderer PartSkin(ApePart part)
    {
        if (copy != null)
        {
            Dismemberment.Part p = copy.Find(part);
            return p != null ? p.renderer : null;
        }
        if (corpse != null)
        {
            int i = GillaCorpse.Part(part);
            if (corpse.IsOff(i))
            {
                return null;
            }
            Transform t = corpse.PartTransform(i);
            return t != null ? t.GetComponent<SkinnedMeshRenderer>() : null;
        }
        if (skins == null)
        {
            return null;
        }
        string end = PartName(SectionOf(part));
        for (int i = 0; i < skins.Length; i++)
        {
            if (skins[i] != null && skins[i].name.EndsWith(end, StringComparison.Ordinal))
            {
                return skins[i];
            }
        }
        return null;
    }

    private bool IsPartSkin(SkinnedMeshRenderer s)
    {
        for (int p = 0; p <= (int)ApePart.ArmR; p++)
        {
            if (PartSkin((ApePart)p) == s)
            {
                return true;
            }
        }
        return false;
    }

    // The skin drawing this mesh (or the mesh made of it).
    private SkinnedMeshRenderer SkinOf(Mesh source)
    {
        Find();
        if (source == null || skins == null)
        {
            return null;
        }
        Mesh carried;
        carrying.TryGetValue(source, out carried);
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer s = skins[i];
            if (s != null && (s.sharedMesh == source || (carried != null && s.sharedMesh == carried)))
            {
                return s;
            }
        }
        return null;
    }

    // Whether the skin's drawn (on, in the world, with a mesh).
    private static bool Drawn(SkinnedMeshRenderer skin)
    {
        return skin != null && skin.enabled && skin.gameObject.activeInHierarchy && skin.sharedMesh != null;
    }

    // Shows or hides what's drawn under it (not the object itself: what holds it keeps going).
    private static void Show(GameObject go, bool on)
    {
        if (go == null)
        {
            return;
        }
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length; i++)
        {
            rs[i].enabled = on;
        }
    }

    // The bone a body point of a section moves with (the section's nearest bone, by its rest pose).
    internal string BodyBone(GoreSection section, Vector3 body)
    {
        Find();
        string[] names;
        switch (section)
        {
            case GoreSection.Head: names = new[] { "head", "neck" }; break;
            case GoreSection.ArmL: names = new[] { "upperarm_L", "lowerarm_L", "hand_L" }; break;
            case GoreSection.ArmR: names = new[] { "upperarm_R", "lowerarm_R", "hand_R" }; break;
            default: names = new[] { "spine", "spine_01", "spine_02", "pelvis", "neck" }; break;
        }
        string best = null;
        float most = float.MaxValue;
        for (int i = 0; i < names.Length; i++)
        {
            (Transform bone, Matrix4x4 bind) b;
            if (!bones.TryGetValue(names[i], out b) || b.bone == null)
            {
                continue;
            }
            Vector3 at = b.bind.inverse.MultiplyPoint3x4(Vector3.zero);
            float d = (at - body).sqrMagnitude;
            if (d < most)
            {
                most = d;
                best = names[i];
            }
        }
        return best ?? SawBone(section, Vector3.zero);
    }

    internal bool HasBone(string name)
    {
        Find();
        return name != null && bones.ContainsKey(name);
    }

    // ---- stumps: what's left of a sawn part ------------------------------------------------------------
    // The part was sawn with some of it left on (its plane's kept).
    internal bool Stump(ApePart part)
    {
        return sawnAt.ContainsKey(part);
    }

    internal bool HasStumps
    {
        get { return sawnAt.Count > 0; }
    }

    // A body made from this copy takes its sawn parts' planes (what's left of them is on it too).
    internal void TakeStumps(GillaWounds from)
    {
        if (from == null || from == this)
        {
            return;
        }
        foreach (KeyValuePair<ApePart, GillaRip.Along> kv in from.sawnAt)
        {
            sawnAt[kv.Key] = kv.Value;
        }
    }

    // The sawn parts' planes as they are now (a body made from this copy keeps them: the copy's are let
    // go when it's put back together).
    internal Dictionary<ApePart, GillaRip.Along> StumpPlanes()
    {
        return new Dictionary<ApePart, GillaRip.Along>(sawnAt);
    }

    internal void TakeStumps(Dictionary<ApePart, GillaRip.Along> planes)
    {
        if (planes == null)
        {
            return;
        }
        foreach (KeyValuePair<ApePart, GillaRip.Along> kv in planes)
        {
            sawnAt[kv.Key] = kv.Value;
        }
    }

    // Whether a body point is on what's left of the part (this side of its cut, within margin).
    internal bool OnStump(ApePart part, Vector3 body, float margin)
    {
        GillaRip.Along a;
        if (!sawnAt.TryGetValue(part, out a))
        {
            return false;
        }
        return a.In(body).x <= margin;
    }

    // Whether the part was sawn (off, or partly).
    private bool SawnOff(ApePart p)
    {
        if (sawnAt.ContainsKey(p))
        {
            return true;
        }
        return copy != null && copy.IsSawn(p);
    }

    // A limb's shape (world: from a to b, radius) for the part, unless it's off; what's left of a sawn
    // part only up to its cut.
    private void AddLimb(List<(GoreSection section, string bone, Vector3 a, Vector3 b, float radius)> into, ApePart part, GoreSection section, string bone, Vector3 a, Vector3 b, float radius)
    {
        if (into == null)
        {
            return;
        }
        if (Off(part))
        {
            if (!Stump(part) || bone == null || !bones.ContainsKey(bone))
            {
                return;
            }
            Vector3 ba = OnBody(bone, a);
            Vector3 bb = OnBody(bone, b);
            bool ina = OnStump(part, ba, 0f);
            bool inb = OnStump(part, bb, 0f);
            if (!ina && !inb)
            {
                return;
            }
            if (ina != inb)
            {
                float t;
                GillaRip.Along cutAt = sawnAt[part];
                if (Crossing(cutAt, ba, bb, out t))
                {
                    Vector3 mid = Vector3.Lerp(a, b, t);
                    if (ina) b = mid; else a = mid;
                }
            }
        }
        into.Add((section, bone, a, b, radius));
    }

    // Every shape the body's hit on (world capsules: the head, the middle, the arms; stumps as far as
    // they're left).
    public void Shapes(List<(GoreSection section, string bone, Vector3 a, Vector3 b, float radius)> into)
    {
        Find();
        if (into == null || !bones.ContainsKey("head") || !bones.ContainsKey("spine"))
        {
            return;
        }
        float size = bones["spine"].bone.lossyScale.x;
        AddLimb(into, ApePart.Head, GoreSection.Head, "head", World("head", new Vector3(0f, -0.04f, 0.345f)), World("head", new Vector3(0f, -0.02f, 0.37f)), 0.082f * size);
        into.Add((GoreSection.Torso, "spine", World("spine", new Vector3(0f, 0.004f, 0.075f)), World("spine", new Vector3(0f, 0.004f, 0.205f)), 0.078f * size));
        for (int i = 0; i < 2; i++)
        {
            ApePart part = i == 0 ? ApePart.ArmL : ApePart.ArmR;
            GoreSection sec = i == 0 ? GoreSection.ArmL : GoreSection.ArmR;
            string suffix = i == 0 ? "_L" : "_R";
            if (!bones.ContainsKey("upperarm" + suffix) || !bones.ContainsKey("lowerarm" + suffix) || !bones.ContainsKey("hand" + suffix))
            {
                continue;
            }
            Transform upper = bones["upperarm" + suffix].bone;
            Transform lower = bones["lowerarm" + suffix].bone;
            Transform hand = bones["hand" + suffix].bone;
            AddLimb(into, part, sec, "upperarm" + suffix, upper.position, lower.position, 0.04f * size);
            AddLimb(into, part, sec, "lowerarm" + suffix, lower.position, hand.position, 0.034f * size);
            AddLimb(into, part, sec, "hand" + suffix, hand.position, HandTip(suffix, lower, hand, size), 0.04f * size);
        }
    }

    // ---- going ------------------------------------------------------------------------------------------
    // Everything the saw cut made here goes; the skins are as they were.
    private void ForgetSawn()
    {
        if (sawDrop != null)
        {
            try
            {
                sawDrop.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
            sawDrop.Dispose();
            sawDrop = null;
        }
        for (int i = 0; i < sawBegun.Count; i++)
        {
            GillaRip.Forget(sawBegun[i].mesh, SawSeed, sawBegun[i].along);
        }
        sawBegun.Clear();
        for (int i = 0; i < sawnFrom.Count; i++)
        {
            var f = sawnFrom[i];
            if (f.skin == null)
            {
                continue;
            }
            // still drawing what the saw made: back to what it was (Clear may have put it back already)
            if (f.skin.sharedMesh == null || sawnMade.Contains(f.skin.sharedMesh))
            {
                f.skin.sharedMesh = f.mesh;
            }
            Material[] mats = f.skin.sharedMaterials;
            bool made = false;
            for (int k = 0; k < mats.Length; k++)
            {
                made |= mats[k] != null && sawnMade.Contains(mats[k]);
            }
            if (made)
            {
                f.skin.sharedMaterials = f.mats;
            }
            f.skin.enabled = f.on;
        }
        sawnFrom.Clear();
        for (int i = 0; i < sawnMade.Count; i++)
        {
            UnityEngine.Object o = sawnMade[i];
            if (o == null)
            {
                continue;
            }
            if (o is Material mat)
            {
                skinMats.Remove(mat);
            }
            if (o is Mesh mesh)
            {
                sawMeshes.Remove(mesh);
            }
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(o);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(o);
            }
        }
        sawnMade.Clear();
        sawnFlesh.Clear();
        sawnAt.Clear();
    }

    // Put away (a copy hidden): its saw's half-made cuts are let go, its slots close.
    private void OnDisable()
    {
        if (sawDrop != null)
        {
            try
            {
                sawDrop.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
            sawDrop.Dispose();
            sawDrop = null;
        }
        for (int i = sawBegun.Count - 1; i >= 0; i--)
        {
            if (!GillaRip.IsReady(sawBegun[i].mesh, SawSeed, sawBegun[i].along))
            {
                GillaRip.Forget(sawBegun[i].mesh, SawSeed, sawBegun[i].along);
                sawBegun.RemoveAt(i);
            }
        }
        if (kerfsOn > 0)
        {
            EndKerfs();
        }
    }
}
