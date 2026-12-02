// GillaChunks: Crush's fist breaks a body into chunks where it lands (the user, 2026-12-01: not a blast that
// throws them, as dynamite does: "where ever you hit the player explodes that into pieces ... not little
// pieces more like chunks and the more they keep hitting the gore parts the smaller they go").
//  * Flatten: a body's drawn meshes (skins baked as they're posed now) made one loose piece where it was.
//  * BreakBody: a body flattened and cut into chunks (BodyCuts cuts), half the cuts gathered round where it
//    was hit (so that's where it breaks most), half splitting the biggest chunk left.
//  * BreakPiece: a chunk (or any loose piece) hit again: broken into PieceCuts more where it was hit.
// The cuts are GillaSlice's (its pieces, so a saw cuts chunks and a fist breaks saw pieces), never below its
// floor (GillaSlice.LeastToCut / LeastSide). GillaChunker makes them one cut a frame (no frame does them
// all), the chunks held still where they are till they're all made, then let fall with a small push.
// Each headset breaks its own copy alike (the same seed, the same hit); the chunks' keys follow GillaSlice's
// (a body's: PieceKey.Body, its id, ChunkPart), so a later hit on one is the same chunk everywhere.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class GillaChunks
{
    public const int BodyCuts = 6;        // a body: about 7 chunks
    public const int PieceCuts = 2;       // a chunk hit again: about 3
    public const byte ChunkPart = 7;      // a body's chunks' part, in their keys (not one of its own parts)
    private const float Push = 1.2f;      // m/s they part with (no more)
    private const float Life = 45f;
    private const float FreshFor = 0.6f;  // s a chunk rests before a hit breaks it again

    // A body broken into chunks round where it was hit (push: the way the fist was going).
    public static void BreakBody(GillaCorpse body, Vector3 at, Vector3 push, int seed)
    {
        if (body == null)
        {
            return;
        }
        Material blood = body.BloodMaterial;
        GillaPieceId whole = Flatten(body.gameObject, "Chunks_" + body.Id, blood);
        if (whole == null)
        {
            return;
        }
        GillaSlice.Name(whole.gameObject, new PieceKey(PieceKey.Body, body.Id, ChunkPart, 0), null);
        whole.blood = blood;
        body.gameObject.SetActive(false);
        Object.Destroy(body.gameObject, 0.5f);
        if (blood != null)
        {
            Blood.Burst(at, Vector3.up, blood, 1f);
            Vector3 way = push.sqrMagnitude > 1e-6f ? push.normalized : Vector3.forward;
            Blood.Burst(at, way, blood, 0.8f);
        }
        GillaSplatter.Around(at, 1.2f, null);
        GillaChunker.Begin(new List<GillaPieceId> { whole }, at, push, seed, BodyCuts);
    }

    // A loose piece hit again: broken smaller where it was hit (false when it's as small as they go).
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
        if (!GillaSlice.Cuttable(piece))
        {
            // a torn arm (jointed) or the like: made one piece first
            if (piece.GetComponentInChildren<Joint>() == null && piece.GetComponentInChildren<TornArm>() == null && piece.GetComponentInParent<TornArm>() == null)
            {
                return false;
            }
            GameObject was = piece.GetComponentInParent<TornArm>() != null ? piece.GetComponentInParent<TornArm>().gameObject : piece.gameObject;
            GillaPieceId flat = Flatten(was, was.name, piece.blood);
            if (flat == null)
            {
                return false;
            }
            GillaSlice.Name(flat.gameObject, piece.key, piece.body);
            flat.blood = piece.blood;
            Object.Destroy(was);
            piece = flat;
            if (!GillaSlice.Cuttable(piece))
            {
                Release(piece, at, push);
                return false;
            }
        }
        if (piece.blood != null)
        {
            Blood.Burst(at, Vector3.up, piece.blood, 0.5f);
        }
        GillaChunker.Begin(new List<GillaPieceId> { piece }, at, push, seed, PieceCuts);
        return true;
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
        GameObject root = new GameObject(name);
        root.layer = 2;
        root.transform.position = from.transform.position;
        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        TornPiece tp = root.AddComponent<TornPiece>();
        tp.life = Life;
        Bounds whole = new Bounds(root.transform.position, Vector3.zero);
        bool any = false;
        for (int i = 0; i < rs.Length; i++)
        {
            Renderer r = rs[i];
            if (r == null || !r.enabled)
            {
                continue;
            }
            Mesh mesh;
            bool baked = false;
            Vector3 scale = Vector3.one;
            if (r is SkinnedMeshRenderer smr)
            {
                if (smr.sharedMesh == null || !smr.sharedMesh.isReadable)
                {
                    continue;
                }
                mesh = new Mesh();
                mesh.name = smr.sharedMesh.name + "_Chunk";
                smr.BakeMesh(mesh, true);
                baked = true;
            }
            else if (r is MeshRenderer)
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null || !f.sharedMesh.isReadable)
                {
                    continue;
                }
                mesh = f.sharedMesh;
                scale = r.transform.lossyScale;
            }
            else
            {
                continue;
            }
            if (mesh.vertexCount == 0)
            {
                if (baked) Object.Destroy(mesh);
                continue;
            }
            GameObject c = new GameObject(r.name);
            c.layer = root.layer;
            c.transform.SetParent(root.transform, false);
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
        rb.mass = 8f;
        tp.BleedsFrom(whole.center);
        Object.Destroy(root, Life);
        GillaPieceId id = root.AddComponent<GillaPieceId>();
        id.made = true;
        id.blood = blood;
        return id;
    }

    // Let fall, parting from where it was hit (gently: nothing's thrown).
    internal static void Release(GillaPieceId p, Vector3 at, Vector3 push)
    {
        if (p == null)
        {
            return;
        }
        Rigidbody rb = p.GetComponent<Rigidbody>();
        if (rb == null || p.Held)
        {
            return;
        }
        rb.isKinematic = false;
        Vector3 away = p.Bounds.center - at;
        away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.up;
        Vector3 going = push.sqrMagnitude > 1e-6f ? push.normalized : Vector3.zero;
        rb.linearVelocity = (away * 0.8f + going * 0.5f + Vector3.up * 0.4f) * Push;
        rb.angularVelocity = Random.insideUnitSphere * 2f;
    }
}

// One break's cuts, one a frame; the chunks held still till they're all made, then let fall.
public class GillaChunker : MonoBehaviour
{
    private readonly List<GillaPieceId> pieces = new List<GillaPieceId>();
    private readonly HashSet<GillaPieceId> wontCut = new HashSet<GillaPieceId>();
    private Vector3 at;
    private Vector3 push;
    private System.Random rng;
    private int cutsLeft;
    private int step;
    private int tries;

    public static void Begin(List<GillaPieceId> start, Vector3 at, Vector3 push, int seed, int cuts)
    {
        GameObject go = new GameObject("GillaChunker");
        GillaChunker c = go.AddComponent<GillaChunker>();
        c.at = at;
        c.push = push;
        c.rng = new System.Random(seed * 7919 + 17);
        c.cutsLeft = cuts;
        foreach (GillaPieceId p in start)
        {
            c.Hold(p);
        }
    }

    private void Hold(GillaPieceId p)
    {
        if (p == null)
        {
            return;
        }
        pieces.Add(p);
        Rigidbody rb = p.GetComponent<Rigidbody>();
        if (rb != null && !p.Held)
        {
            rb.isKinematic = true;
        }
    }

    private void Update()
    {
        pieces.RemoveAll(p => p == null);
        if (cutsLeft <= 0 || pieces.Count == 0 || tries > 24)
        {
            Done();
            return;
        }
        GillaPieceId p = Pick(step % 2 == 0);
        if (p == null)
        {
            Done();
            return;
        }
        tries++;
        Bounds b = p.Bounds;
        Vector3 size = b.size;
        float least = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
        // near the hit (its nearest point) or through the middle of the biggest, a little off
        Vector3 point = step % 2 == 0 ? b.ClosestPoint(at) : b.center;
        point += Jitter() * (0.25f * least);
        point = b.ClosestPoint(point);
        // square-ish to its longest side, turned a little: it breaks into chunks, not slivers
        Vector3 longest = size.x >= size.y && size.x >= size.z ? Vector3.right : (size.y >= size.z ? Vector3.up : Vector3.forward);
        Vector3 normal = (longest + Jitter() * 0.6f).normalized;
        if (GillaSlice.CutInTwo(p, point, normal, out GameObject a, out GameObject c))
        {
            cutsLeft--;
            step++;
            pieces.Remove(p);
            if (a != null) Hold(a.GetComponent<GillaPieceId>());
            if (c != null) Hold(c.GetComponent<GillaPieceId>());
        }
        else
        {
            wontCut.Add(p);
        }
    }

    // The next to cut: near the hit (the nearest still big enough), else the biggest.
    private GillaPieceId Pick(bool nearHit)
    {
        GillaPieceId best = null;
        float bestScore = float.MaxValue;
        foreach (GillaPieceId p in pieces)
        {
            if (p == null || wontCut.Contains(p) || !GillaSlice.Cuttable(p))
            {
                continue;
            }
            Bounds b = p.Bounds;
            Vector3 s = b.size;
            if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) < GillaSlice.LeastToCut * 1.6f)
            {
                continue;   // halves of it would be under the floor
            }
            float volume = s.x * s.y * s.z;
            float score = nearHit ? b.SqrDistance(at) - volume * 1e-3f : -volume;
            if (score < bestScore)
            {
                bestScore = score;
                best = p;
            }
        }
        return best;
    }

    private Vector3 Jitter()
    {
        return new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);
    }

    private void Done()
    {
        foreach (GillaPieceId p in pieces)
        {
            GillaChunks.Release(p, at, push);
        }
        pieces.Clear();
        Destroy(gameObject);
    }
}
