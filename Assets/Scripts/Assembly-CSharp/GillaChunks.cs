// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaChunks: Crush's fist breaks a body into chunks where it lands (the user, 2026-12-01: "where ever you
// hit the player explodes that into pieces ... not little pieces more like chunks and the more they keep
// hitting the gore parts the smaller they go"; 2026-12-15: "it should gore explode instantly", and the gore
// mustn't come out smaller than the ape).
//  * Flatten: a body's drawn meshes (skins baked as they're posed now, at their own size) made one loose piece
//    where it was (a torn arm made whole before a cut: GillaSlice.MadeWhole).
//  * FlattenParts: the same, a loose piece a part: its middle, its head, its arms (the skins of those names),
//    each with what's drawn nearest it (what it wears, the meat in it, its stumps). Each is a few thousand
//    triangles, under GillaSlice's cap even on Quest (a whole ape is about 9800, over it: it wasn't cut).
//  * BreakBody: a body (or a half of one) burst into its parts at once (GillaCorpse.LoosenParts), thrown out
//    from where it was hit (the way the fist was going, hardest nearest it), and broken into chunks as they
//    fly (BodyCuts cuts, most round where it was hit, so that part breaks smallest); the blood is there too.
//  * BreakPiece: a chunk (or any loose piece) hit again: knocked, and broken into PieceCuts more as it goes.
//  * Knock: a piece hit that won't break (too small, too fresh): pushed from where it was hit, bleeding there.
// The cuts are GillaSlice's (its pieces, so a saw cuts chunks and a fist breaks saw pieces), never below its
// floor (GillaSlice.LeastToCut / LeastSide). GillaChunker makes as many a frame as fit its time (a body's are
// all made within a few frames), nothing held still: the pieces fly from the first frame and part as they're
// cut. Each cut is worked out in the piece's own frame (where it was hit on it, its own box), so wherever it
// has flown it's cut alike on every headset (the same seed, the same hit); the chunks' keys follow
// GillaSlice's (a body's parts: PieceKey.Body, its id, PartsFrom + the part), so a later hit on one is the
// same chunk everywhere. How many lie about and for how long is the gore budget's (GillaGoreBudget).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class GillaChunks
{
    public const int BodyCuts = 6;        // a body: its parts and about 6 chunks more
    public const int PieceCuts = 2;       // a chunk hit again: about 3
    public const byte ChunkPart = 7;      // a body flattened whole (before the parts): kept for what reads it
    // A body's parts as loose pieces, in their keys: PartsFrom + 0 its middle, 1 its head, 2 and 3 its left and
    // right arms, 4 what's drawn with none of them. Clear of the parts' own (1-3), ChunkPart, a half's
    // (GillaCorpse.HalfPart) and the re-sawn stumps' (20-59).
    public const byte PartsFrom = 60;
    public const int PartKinds = 5;
    private const float Life = GillaGoreBudget.PieceLife;
    private const float FreshFor = 0.6f;  // s a chunk rests before a hit breaks it again
    // How a body bursts (m/s): out from where it was hit (most for what's nearest it), a share of the fist's
    // way, up, and a tumble; never faster than MostBurst.
    private const float BurstOut = 2.5f;
    private const float BurstOutNear = 5.5f;
    private const float BurstUp = 1.5f;
    private const float MostBurst = 11f;
    private const float BurstSpin = 6f;
    private const float BodyMass = 8f;
    // A chunk cut off a piece in the air: parted from where it was hit (m/s).
    internal const float Kick = 1.5f;

    // The skins a body's parts are (its middle, head, arms), by the end of their names (Gilla_Torso...).
    private static readonly string[] PartSkins = { "_Torso", "_Head", "_ArmL", "_ArmR" };
    // The bone each part's piece is turned as (its own frame: alike on every headset, however it lies).
    private static readonly string[] PartBones = { "spine", "head", "upperarm_L", "upperarm_R" };
    private static readonly List<MeshFilter> filters = new List<MeshFilter>();

    // Whether a key's part is one of a body's parts made loose (FlattenParts).
    public static bool IsPartKey(byte part)
    {
        return part >= PartsFrom && part < PartsFrom + PartKinds;
    }

    // A body broken where it was hit (push: the way the fist was going): burst into its parts there and then,
    // and those broken into chunks as they fly.
    public static void BreakBody(GillaCorpse body, Vector3 at, Vector3 push, int seed)
    {
        if (body == null)
        {
            return;
        }
        Material blood = body.BloodMaterial;
        List<GillaPieceId> parts = GillaCorpse.LoosenParts(body, "Chunks_" + body.Id);
        if (parts == null || parts.Count == 0)
        {
            return;
        }
        // where it was hit, on it (a lagging copy's hit point may be a little off the body here)
        Bounds b = parts[0].Bounds;
        for (int i = 1; i < parts.Count; i++)
        {
            b.Encapsulate(parts[i].Bounds);
        }
        if (!b.Contains(at))
        {
            at = b.ClosestPoint(at);
        }
        push = Vector3.ClampMagnitude(push, 14f);
        System.Random rng = new System.Random(seed * 7919 + 17);
        for (int i = 0; i < parts.Count; i++)
        {
            GillaPieceId p = parts[i];
            Burst(p, at, push, rng);
            TornPiece tp = p.GetComponent<TornPiece>();
            if (tp != null)
            {
                tp.BleedsFrom(p.Bounds.ClosestPoint(at));
            }
        }
        Vector3 way = push.sqrMagnitude > 1e-6f ? push.normalized : Vector3.forward;
        if (blood != null)
        {
            Blood.Burst(at, (way + Vector3.up * 0.5f).normalized, blood, 1.4f);
            Blood.Burst(at, way, blood, 0.9f);
        }
        Blood.Impact(at, (way + Vector3.up * 0.6f).normalized, 1.2f);
        GillaSplatter.Around(at, 1.6f, null);
        GillaChunker.Begin(parts, at, push, seed, BodyCuts);
    }

    // Thrown out from where the body was hit: the nearer it the harder, a share of the fist's way, up, tumbling.
    private static void Burst(GillaPieceId p, Vector3 at, Vector3 push, System.Random rng)
    {
        Rigidbody rb = p != null ? p.GetComponent<Rigidbody>() : null;
        if (rb == null || p.Held)
        {
            return;
        }
        rb.isKinematic = false;
        // fast, and a moment after made: speculative, not through the floor (the gore budget's after that)
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        Vector3 away = p.Bounds.center - at;
        float d = away.magnitude;
        away = d > 1e-4f ? away / d : Vector3.up;
        float near = Mathf.Clamp01(1f - d / 0.8f);
        Vector3 v = away * Mathf.Lerp(BurstOut, BurstOutNear, near) + push * Mathf.Lerp(0.2f, 0.45f, near) + Vector3.up * BurstUp + Jitter(rng) * 0.8f;
        rb.linearVelocity = Vector3.ClampMagnitude(v, MostBurst);
        rb.angularVelocity = Jitter(rng) * BurstSpin;
    }

    internal static Vector3 Jitter(System.Random rng)
    {
        return new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);
    }

    // A loose piece hit again: knocked, and broken smaller where it was hit as it goes (false when it's as small
    // as they go, or just made).
    public static bool BreakPiece(GillaPieceId piece, Vector3 at, Vector3 push, int seed)
    {
        if (piece == null)
        {
            return false;
        }
        // just made (by this swing, as like as not): one hit breaks a thing once, the next hit smaller
        if (Time.time - piece.bornAt < FreshFor)
        {
            return false;
        }
        // a torn arm (jointed) or the like: made one piece first
        piece = GillaSlice.MadeWhole(piece);
        if (piece == null || !GillaSlice.Cuttable(piece))
        {
            return false;
        }
        if (piece.blood != null)
        {
            Blood.Burst(at, Vector3.up, piece.blood, 0.5f);
        }
        Rigidbody rb = piece.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic && !piece.Held)
        {
            rb.linearVelocity += Vector3.ClampMagnitude(push, 14f) * 0.3f;
        }
        GillaChunker.Begin(new List<GillaPieceId> { piece }, at, push, seed, PieceCuts);
        return true;
    }

    // A loose piece hit (that doesn't break): pushed from where it was hit, blood there.
    public static void Knock(GillaPieceId piece, Vector3 at, Vector3 push)
    {
        if (piece == null || piece.Held)
        {
            return;
        }
        Rigidbody rb = piece.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            Vector3 hit = Vector3.ClampMagnitude(push, 14f) * Mathf.Clamp(rb.mass, 0.1f, 4f) * 0.35f;
            rb.AddForceAtPosition(hit, at, ForceMode.Impulse);
        }
        if (piece.blood != null)
        {
            Vector3 way = push.sqrMagnitude > 1e-6f ? push.normalized : Vector3.up;
            Blood.Burst(at, (way + Vector3.up * 0.5f).normalized, piece.blood, 0.35f);
        }
    }

    // What a renderer draws, as a mesh where it is now and the scale to draw it at: a skin baked as it's posed,
    // its own size (useScale false: the skin's scale is in the vertices, so it's drawn at scale 1 where the
    // skin is; with true it came out in the skin's unscaled space, an ape's 0.56 of its size at scale 1, toward
    // its feet), a mesh as it is (at its own scale). False: nothing of the body to draw (no readable mesh, or
    // the particles, strands and the like hung on it).
    private static bool MeshOf(Renderer r, out Mesh mesh, out bool baked, out Vector3 scale)
    {
        mesh = null;
        baked = false;
        scale = Vector3.one;
        if (r == null || !r.enabled)
        {
            return false;
        }
        if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
        {
            return false;
        }
        if (r is SkinnedMeshRenderer smr)
        {
            if (smr.sharedMesh == null || !smr.sharedMesh.isReadable)
            {
                return false;
            }
            mesh = new Mesh();
            mesh.name = smr.sharedMesh.name + "_Chunk";
            smr.BakeMesh(mesh, false);
            baked = true;
        }
        else if (r is MeshRenderer)
        {
            MeshFilter f = r.GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null || !f.sharedMesh.isReadable)
            {
                return false;
            }
            mesh = f.sharedMesh;
            scale = r.transform.lossyScale;
        }
        else
        {
            return false;
        }
        if (mesh.vertexCount == 0)
        {
            if (baked)
            {
                Object.Destroy(mesh);
            }
            mesh = null;
            return false;
        }
        return true;
    }

    // The mesh drawn under a piece (its root `under`, scale 1) where the renderer it's from is, with the piece's
    // own copies of its materials.
    private static MeshRenderer Holder(Renderer r, Mesh mesh, bool baked, Vector3 scale, Transform under, TornPiece tp)
    {
        GameObject c = new GameObject(r.name);
        c.layer = under.gameObject.layer;
        c.transform.SetParent(under, false);
        c.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
        c.transform.localScale = scale;
        c.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = c.AddComponent<MeshRenderer>();
        mr.sharedMaterials = tp.Own(r.sharedMaterials);
        mr.shadowCastingMode = r.shadowCastingMode;
        if (baked)
        {
            c.AddComponent<GillaSliceMade>().mesh = mesh;
        }
        return mr;
    }

    // A loose piece's root where it's made, held still (kinematic) till it's let go.
    private static GameObject NewRoot(string name, Vector3 at, Quaternion turned, out Rigidbody rb, out TornPiece tp)
    {
        GameObject root = new GameObject(name);
        root.layer = 2;
        root.transform.SetPositionAndRotation(at, turned);
        rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        // discrete while it's held still (kinematic); the gore budget makes the newest pieces continuous
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        rb.solverIterations = GillaGoreBudget.PieceSolver;
        rb.solverVelocityIterations = GillaGoreBudget.PieceVelocitySolver;
        tp = root.AddComponent<TornPiece>();
        tp.life = Life;
        return root;
    }

    // Everything drawn under from (on, with a readable mesh) as one loose piece where it is now, held still
    // (kinematic) till it's let go. Its materials its own copies.
    public static GillaPieceId Flatten(GameObject from, string name, Material blood)
    {
        if (from == null)
        {
            return null;
        }
        Renderer[] rs = from.GetComponentsInChildren<Renderer>(false);
        GameObject root = NewRoot(name, from.transform.position, Quaternion.identity, out Rigidbody rb, out TornPiece tp);
        Bounds whole = new Bounds(root.transform.position, Vector3.zero);
        bool any = false;
        for (int i = 0; i < rs.Length; i++)
        {
            if (!MeshOf(rs[i], out Mesh mesh, out bool baked, out Vector3 scale))
            {
                continue;
            }
            MeshRenderer mr = Holder(rs[i], mesh, baked, scale, root.transform, tp);
            if (!any)
            {
                whole = mr.bounds;
                any = true;
            }
            else
            {
                whole.Encapsulate(mr.bounds);
            }
        }
        if (!any)
        {
            Object.Destroy(root);
            return null;
        }
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = whole.center - root.transform.position;
        box.size = Vector3.Max(whole.size * 0.85f, Vector3.one * 0.03f);
        rb.mass = BodyMass;
        tp.BleedsFrom(whole.center);
        // gone when its life's out (TornPiece, the gore budget's): not while it's in someone's hand
        GillaPieceId id = root.AddComponent<GillaPieceId>();
        id.made = true;
        id.blood = blood;
        return id;
    }

    // Everything drawn under from as loose pieces where it is now, one a part (kinds: which, PartsFrom's
    // order): the skins of its middle, head and arms, each with what's drawn nearest it. Held still (kinematic)
    // till they're let go, and never knocking each other apart as they go (they're made overlapping where the
    // parts meet). Empty when nothing's drawn.
    public static List<GillaPieceId> FlattenParts(GameObject from, string name, Material blood, out List<int> kinds)
    {
        List<GillaPieceId> made = new List<GillaPieceId>();
        kinds = new List<int>();
        if (from == null)
        {
            return made;
        }
        Renderer[] rs = from.GetComponentsInChildren<Renderer>(false);
        int n = rs.Length;
        int[] kindOf = new int[n];
        Mesh[] meshes = new Mesh[n];
        bool[] bakedOf = new bool[n];
        Vector3[] scales = new Vector3[n];
        Bounds[] boxes = new Bounds[n];
        Bounds[] partBox = new Bounds[PartKinds];
        bool[] has = new bool[PartKinds];
        bool anyPart = false;
        for (int i = 0; i < n; i++)
        {
            kindOf[i] = -2;   // nothing to draw
            if (!MeshOf(rs[i], out meshes[i], out bakedOf[i], out scales[i]))
            {
                continue;
            }
            Transform t = rs[i].transform;
            boxes[i] = WorldBox(meshes[i].bounds, Matrix4x4.TRS(t.position, t.rotation, scales[i]));
            kindOf[i] = -1;
            if (rs[i] is SkinnedMeshRenderer)
            {
                for (int k = 0; k < PartSkins.Length; k++)
                {
                    if (!rs[i].name.EndsWith(PartSkins[k]))
                    {
                        continue;
                    }
                    kindOf[i] = k;
                    Add(ref partBox[k], ref has[k], boxes[i]);
                    anyPart = true;
                    break;
                }
            }
        }
        // the rest go with the part they're in or nearest (a hat with the head, the meat in the middle with it),
        // or all together when there are no parts' skins (the last kind)
        for (int i = 0; i < n; i++)
        {
            if (kindOf[i] != -1)
            {
                continue;
            }
            int best = PartKinds - 1;
            if (anyPart)
            {
                Vector3 c = boxes[i].center;
                float bestD = float.MaxValue;
                for (int k = 0; k < PartSkins.Length; k++)
                {
                    if (!has[k])
                    {
                        continue;
                    }
                    float d = partBox[k].SqrDistance(c) * 100f + (partBox[k].center - c).sqrMagnitude;
                    if (d < bestD)
                    {
                        bestD = d;
                        best = k;
                    }
                }
            }
            kindOf[i] = best;
        }
        // the parts' boxes now with all that's theirs, and how big they are (their share of the body's weight)
        Bounds[] all = new Bounds[PartKinds];
        bool[] used = new bool[PartKinds];
        for (int i = 0; i < n; i++)
        {
            if (kindOf[i] >= 0)
            {
                Add(ref all[kindOf[i]], ref used[kindOf[i]], boxes[i]);
            }
        }
        float volume = 0f;
        for (int k = 0; k < PartKinds; k++)
        {
            if (used[k])
            {
                volume += Volume(all[k]);
            }
        }
        Transform[] bones = from.GetComponentsInChildren<Transform>(true);
        List<Collider> cols = new List<Collider>();
        for (int k = 0; k < PartKinds; k++)
        {
            if (!used[k])
            {
                continue;
            }
            // its frame: its bone's (where it is on the part, and how it's turned, alike on every headset however
            // the body lies: a saw's slice of it is sent in it), else its middle, turned as the body is
            Vector3 pivot = all[k].center;
            Quaternion turned = from.transform.rotation;
            if (k < PartBones.Length)
            {
                for (int b = 0; b < bones.Length; b++)
                {
                    if (bones[b] != null && bones[b].name == PartBones[k])
                    {
                        pivot = bones[b].position;
                        turned = bones[b].rotation;
                        break;
                    }
                }
            }
            GameObject root = NewRoot(name + (k < PartSkins.Length ? PartSkins[k] : "_Rest"), pivot, turned, out Rigidbody rb, out TornPiece tp);
            for (int i = 0; i < n; i++)
            {
                if (kindOf[i] == k)
                {
                    Holder(rs[i], meshes[i], bakedOf[i], scales[i], root.transform, tp);
                }
            }
            Bounds local = LocalBox(root.transform);
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = local.center;
            box.size = Vector3.Max(local.size * 0.85f, Vector3.one * 0.03f);
            rb.mass = Mathf.Max(0.5f, BodyMass * (volume > 1e-6f ? Volume(all[k]) / volume : 1f));
            // the parts start overlapping where they meet: not flung apart by that
            rb.maxDepenetrationVelocity = 3f;
            tp.BleedsFrom(all[k].center);
            GillaPieceId id = root.AddComponent<GillaPieceId>();
            id.made = true;
            id.blood = blood;
            made.Add(id);
            kinds.Add(k);
            cols.Add(box);
        }
        for (int a = 0; a < cols.Count; a++)
        {
            for (int b = a + 1; b < cols.Count; b++)
            {
                Physics.IgnoreCollision(cols[a], cols[b], true);
            }
        }
        return made;
    }

    private static void Add(ref Bounds into, ref bool any, Bounds b)
    {
        if (any)
        {
            into.Encapsulate(b);
        }
        else
        {
            into = b;
            any = true;
        }
    }

    private static float Volume(Bounds b)
    {
        Vector3 s = b.size;
        return Mathf.Max(s.x, 0.01f) * Mathf.Max(s.y, 0.01f) * Mathf.Max(s.z, 0.01f);
    }

    // A box (local) put down by m, as a box in that space.
    private static Bounds WorldBox(Bounds local, Matrix4x4 m)
    {
        Bounds b = new Bounds(m.MultiplyPoint3x4(local.center), Vector3.zero);
        Vector3 e = local.extents;
        for (int c = 0; c < 8; c++)
        {
            Vector3 corner = local.center + new Vector3((c & 1) != 0 ? e.x : -e.x, (c & 2) != 0 ? e.y : -e.y, (c & 4) != 0 ? e.z : -e.z);
            b.Encapsulate(m.MultiplyPoint3x4(corner));
        }
        return b;
    }

    // What's drawn under a piece, as a box in the piece's own space (however it lies in the world).
    internal static Bounds LocalBox(Transform root)
    {
        Bounds b = new Bounds(Vector3.zero, Vector3.zero);
        bool any = false;
        if (root == null)
        {
            return b;
        }
        Matrix4x4 toRoot = root.worldToLocalMatrix;
        filters.Clear();
        root.GetComponentsInChildren(false, filters);
        for (int i = 0; i < filters.Count; i++)
        {
            MeshFilter f = filters[i];
            if (f == null || f.sharedMesh == null)
            {
                continue;
            }
            Add(ref b, ref any, WorldBox(f.sharedMesh.bounds, toRoot * f.transform.localToWorldMatrix));
        }
        filters.Clear();
        return b;
    }

    // The meshes a flattened piece shares with what it was made from (that's about to be destroyed) are the
    // piece's from then: taken out of what destroyed them with it (GillaOwnMeshes, GillaSliceMade) and owned
    // by the piece, so they aren't destroyed from under it.
    internal static void HandOver(GameObject from, GillaPieceId to)
    {
        if (from == null || to == null)
        {
            return;
        }
        HashSet<Mesh> used = new HashSet<Mesh>();
        foreach (MeshFilter f in to.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f != null && f.sharedMesh != null) used.Add(f.sharedMesh);
        }
        foreach (GillaOwnMeshes own in from.GetComponentsInChildren<GillaOwnMeshes>(true))
        {
            for (int i = own.meshes.Count - 1; i >= 0; i--)
            {
                Mesh m = own.meshes[i];
                if (m != null && used.Contains(m))
                {
                    own.meshes.RemoveAt(i);
                    GillaOwnMeshes.Own(to.gameObject, m);
                }
            }
        }
        foreach (GillaSliceMade made in from.GetComponentsInChildren<GillaSliceMade>(true))
        {
            if (made.mesh != null && used.Contains(made.mesh))
            {
                GillaOwnMeshes.Own(to.gameObject, made.mesh);
                made.mesh = null;
            }
        }
    }
}

// One break's cuts: as many a frame as fit (FrameMs, MostAFrame), the pieces flying all the while (nothing's
// held still: they were thrown as the break began, and each cut parts its two from where it was hit). Each cut
// is worked out in its piece's own frame (where it was hit on it, its own box), so however it's flown it's cut
// alike on every headset (the same seed, the same hit).
public class GillaChunker : MonoBehaviour
{
    private const int MostAFrame = 4;
    private const int MostTries = 24;
    private readonly List<GillaPieceId> pieces = new List<GillaPieceId>();
    // Where it was hit, in each piece's own space (a cut's halves are made in the space of the piece they're
    // cut from, so theirs is the same).
    private readonly Dictionary<GillaPieceId, Vector3> hitOn = new Dictionary<GillaPieceId, Vector3>();
    private readonly HashSet<GillaPieceId> wontCut = new HashSet<GillaPieceId>();
    private System.Random rng;
    private int cutsLeft;
    private int step;
    private int tries;

    // The time a frame's cuts may take (ms): at least one's made each frame however long it takes.
    private static float FrameMs
    {
        get { return Application.platform == RuntimePlatform.Android ? 4f : 8f; }
    }

    public static void Begin(List<GillaPieceId> start, Vector3 at, Vector3 push, int seed, int cuts)
    {
        GameObject go = new GameObject("GillaChunker");
        GillaChunker c = go.AddComponent<GillaChunker>();
        c.rng = new System.Random(seed * 7919 + 17);
        c.cutsLeft = cuts;
        foreach (GillaPieceId p in start)
        {
            if (p == null || c.hitOn.ContainsKey(p))
            {
                continue;
            }
            c.pieces.Add(p);
            c.hitOn[p] = p.transform.InverseTransformPoint(at);
        }
    }

    private void Update()
    {
        float started = Time.realtimeSinceStartup;
        int made = 0;
        while (true)
        {
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                if (pieces[i] == null)
                {
                    pieces.RemoveAt(i);
                }
            }
            if (cutsLeft <= 0 || pieces.Count == 0 || tries > MostTries)
            {
                Destroy(gameObject);
                return;
            }
            if (made >= MostAFrame || (made > 0 && (Time.realtimeSinceStartup - started) * 1000f >= FrameMs))
            {
                return;
            }
            if (!Step())
            {
                Destroy(gameObject);
                return;
            }
            made++;
        }
    }

    // One cut: two in three round where it was hit (that part goes smallest), the third through the biggest
    // piece left (so nothing stays whole far from it). False when there's nothing left to cut.
    private bool Step()
    {
        bool nearHit = step % 3 != 2;
        GillaPieceId p = Pick(nearHit, out Bounds box);
        if (p == null)
        {
            return false;
        }
        tries++;
        Vector3 hit = hitOn[p];
        Vector3 size = box.size;
        float least = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
        // through its point nearest the hit (in from its skin a little, and a little off), or the middle of
        // the biggest; square-ish to its longest side, turned a little: it breaks into chunks, not slivers
        Vector3 point = nearHit ? Vector3.Lerp(box.ClosestPoint(hit), box.center, 0.3f) : Vector3.Lerp(box.center, box.ClosestPoint(hit), 0.35f);
        point += GillaChunks.Jitter(rng) * (0.25f * least);
        point = box.ClosestPoint(point);
        Vector3 longest = size.x >= size.y && size.x >= size.z ? Vector3.right : (size.y >= size.z ? Vector3.up : Vector3.forward);
        Vector3 normal = (longest + GillaChunks.Jitter(rng) * 0.6f).normalized;
        Transform t = p.transform;
        Vector3 hitWorld = t.TransformPoint(hit);
        if (GillaSlice.CutInTwo(p, t.TransformPoint(point), t.TransformDirection(normal), out GameObject a, out GameObject c))
        {
            cutsLeft--;
            step++;
            pieces.Remove(p);
            hitOn.Remove(p);
            Took(a, hit, hitWorld);
            Took(c, hit, hitWorld);
        }
        else
        {
            wontCut.Add(p);
        }
        return true;
    }

    // A chunk a cut made: one of the break's (where it was hit, the same in its space), parted from there.
    private void Took(GameObject made, Vector3 hit, Vector3 hitWorld)
    {
        GillaPieceId id = made != null ? made.GetComponent<GillaPieceId>() : null;
        if (id == null)
        {
            return;
        }
        pieces.Add(id);
        hitOn[id] = hit;
        Rigidbody rb = made.GetComponent<Rigidbody>();
        if (rb == null || rb.isKinematic || id.Held)
        {
            return;
        }
        Vector3 away = id.Bounds.center - hitWorld;
        away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.up;
        rb.linearVelocity += away * GillaChunks.Kick;
        rb.angularVelocity += Random.insideUnitSphere * 3f;
    }

    // The next to cut: near the hit (the nearest still big enough), else the biggest. Its box is in its own
    // space (however it's turned as it flies).
    private GillaPieceId Pick(bool nearHit, out Bounds bestBox)
    {
        GillaPieceId best = null;
        float bestScore = float.MaxValue;
        bestBox = default;
        for (int i = 0; i < pieces.Count; i++)
        {
            GillaPieceId p = pieces[i];
            if (p == null || wontCut.Contains(p) || !GillaSlice.Cuttable(p))
            {
                continue;
            }
            Bounds box = GillaChunks.LocalBox(p.transform);
            float scale = Mathf.Max(Mathf.Abs(p.transform.lossyScale.x), 1e-4f);
            Vector3 s = box.size * scale;
            if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) < GillaSlice.LeastToCut * 1.6f)
            {
                continue;   // halves of it would be under the floor
            }
            float volume = s.x * s.y * s.z;
            float score = nearHit ? box.SqrDistance(hitOn[p]) * scale * scale - volume * 1e-3f : -volume;
            if (score < bestScore)
            {
                bestScore = score;
                best = p;
                bestBox = box;
            }
        }
        return best;
    }
}
