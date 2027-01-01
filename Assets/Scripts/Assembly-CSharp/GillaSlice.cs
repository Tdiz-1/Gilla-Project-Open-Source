// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3): GillaPieceId and GillaSlice (with its Source and Side).
//
// GillaSlice: loose pieces of bodies (a head on the floor, a half, a cut's halves) cut in two along a plane.
//  * GillaPieceId: on a piece, its key (PieceKey.cs), its body, when it was made, and who holds it in which hand.
//  * GillaSlice (static): finds the pieces a blade touches (Touching), and cuts one along a plane (Slice, or Apply
//    for another headset's cut by key): every mesh on it read in the piece's own frame (skins baked), split
//    into the two sides, the cut's outline welded into rings and capped (ear-clipped), each side a piece of its
//    own (Build) pushed apart from the other and out of the floor (OutOfFloor).
//  * HeadsSide / ThisSide: where a point is brought to, out of the walls between it and a head.
using System;
using System.Collections.Generic;
using System.Text;
using Fusion;
using UnityEngine;
using UnityEngine.Rendering;

public class GillaPieceId : MonoBehaviour
{
    public PieceKey key;
    public GillaCorpse body;
    public float bornAt;
    public static readonly Dictionary<PieceKey, GillaPieceId> Out = new Dictionary<PieceKey, GillaPieceId>();
    public static readonly List<GillaPieceId> All = new List<GillaPieceId>();
    private Collider[] colliders;
    internal int heldBy = int.MinValue;
    internal bool heldRight;
    internal Vector3 heldPos;
    internal Quaternion heldRot = Quaternion.identity;

    // RECOVERY: kept for project callers (not in build): the banned GillaChunks still sets and reads these.
    [NonSerialized] public Material blood;
    [NonSerialized] internal bool made;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Out.Clear();
        All.Clear();
    }

    public void Set(PieceKey k, GillaCorpse of)
    {
        if (Out.TryGetValue(key, out GillaPieceId was) && was == this)
        {
            Out.Remove(key);
        }
        key = k;
        body = of;
        bornAt = Time.time;
        colliders = null;
        if (isActiveAndEnabled)
        {
            Out[key] = this;
        }
    }

    public Collider[] Colliders
    {
        get
        {
            if (colliders == null)
            {
                colliders = GetComponentsInChildren<Collider>();
            }
            return colliders;
        }
    }

    public bool Held
    {
        get { return heldBy != int.MinValue; }
    }

    public (int by, bool right) HeldIn
    {
        get { return (heldBy, heldRight); }
    }

    // A piece of its own: not a body (a GillaCorpse), and one of an ape's or a headset's own, or a cut's half.
    public bool OnItsOwn
    {
        get
        {
            if (!isActiveAndEnabled || GetComponent<GillaCorpse>() != null)
            {
                return false;
            }
            return (uint)(key.kind - 3) < 2u || key.path > 1;
        }
    }

    // RECOVERY: kept for project callers (not in build): the banned GillaChunks reads a piece's box.
    public Bounds Bounds
    {
        get
        {
            Renderer[] rs = GetComponentsInChildren<Renderer>();
            if (rs.Length == 0)
            {
                return new Bounds(transform.position, Vector3.zero);
            }
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
            {
                b.Encapsulate(rs[i].bounds);
            }
            return b;
        }
    }

    private void LateUpdate()
    {
        if (heldBy == int.MinValue)
        {
            return;
        }
        Transform hand = GillaCorpse.Hand(heldBy, heldRight);
        if (hand == null)
        {
            return;
        }
        transform.SetPositionAndRotation(hand.position + hand.rotation * heldPos, hand.rotation * heldRot);
    }

    private void OnEnable()
    {
        if ((uint)(key.kind - 1) < 4u && (uint)(key.path - 1) < 63u)
        {
            Out[key] = this;
        }
        if (!All.Contains(this))
        {
            All.Add(this);
        }
    }

    private void OnDisable()
    {
        if (Out.TryGetValue(key, out GillaPieceId was) && was == this)
        {
            Out.Remove(key);
        }
        All.Remove(this);
        heldBy = int.MinValue;
    }
}

public static class GillaSlice
{
    // A mesh on the piece, read in the piece's own frame.
    private class Source
    {
        public string name;
        public Vector3[] at;
        public Vector3[] normals;
        public Vector4[] tangents;
        public Color[] colors;
        public readonly List<Vector4>[] uvs = new List<Vector4>[8];
        public int[][] tris;
        public Material[] materials;
        public bool shadows;
        public bool cut;
        public bool plus;
        public Bounds bounds;
    }

    // One side of a cut mesh: its own vertices (from = the source's vertex each came from, onEdge = the ones
    // made on the plane between two) and triangles per submesh.
    private class Side
    {
        public readonly List<Vector3> at = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Vector4> tangents = new List<Vector4>();
        public readonly List<Color> colors = new List<Color>();
        public readonly List<Vector4>[] uvs = new List<Vector4>[8];
        public List<int>[] tris;
        public readonly Dictionary<int, int> from = new Dictionary<int, int>();
        public readonly Dictionary<long, int> onEdge = new Dictionary<long, int>();

        public int Count
        {
            get
            {
                int n = 0;
                if (tris != null)
                {
                    for (int i = 0; i < tris.Length; i++)
                    {
                        n += tris[i].Count;
                    }
                }
                return n;
            }
        }
    }

    public static string LastRefused;
    // The frames a cut's plane is given in (a body's bones; 0 the piece itself).
    private static readonly string[] Frames = new string[] { "", "spine", "neck", "head", "upperarm_L", "lowerarm_L", "hand_L", "upperarm_R", "lowerarm_R", "hand_R" };
    public static int Made { get; private set; }
    public static float LastOpen;
    public static float WorstOpen;
    public static int BroughtOut { get; private set; }
    private static int countedAt = -1;
    private static int counted;
    private static readonly RaycastHit[] floorHits = new RaycastHit[16];

    // RECOVERY: kept for project callers (not in build): the banned GillaChunks reads it.
    public const float LeastToCut = 0.08f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Made = 0;
        WorstOpen = 0f;
        LastOpen = 0f;
    }

    // Gives the piece its key (and body), the same on every headset.
    public static void Name(GameObject piece, PieceKey key, GillaCorpse body = null)
    {
        if (piece == null || (uint)(key.kind - 1) > 3u || (uint)(key.path - 1) > 62u)
        {
            return;
        }
        if (!piece.TryGetComponent<GillaPieceId>(out GillaPieceId id))
        {
            id = piece.AddComponent<GillaPieceId>();
        }
        id.Set(key, body);
    }

    // How many cut halves are out (counted once a frame).
    public static int SlicesOut
    {
        get
        {
            if (countedAt != Time.frameCount)
            {
                countedAt = Time.frameCount;
                counted = 0;
                for (int i = 0; i < GillaPieceId.All.Count; i++)
                {
                    GillaPieceId p = GillaPieceId.All[i];
                    if (p != null && p.key.path >= 2)
                    {
                        counted++;
                    }
                }
            }
            return counted;
        }
    }

    public static GillaPieceId Find(PieceKey key)
    {
        if (GillaPieceId.Out.TryGetValue(key, out GillaPieceId p) && p != null && p.isActiveAndEnabled)
        {
            return p;
        }
        return null;
    }

    // The nearest piece on its own nobody holds, within reach of at (away: how far).
    public static GillaPieceId NearestFree(Vector3 at, float reach, out float away)
    {
        away = reach;
        GillaPieceId best = null;
        for (int i = 0; i < GillaPieceId.All.Count; i++)
        {
            GillaPieceId p = GillaPieceId.All[i];
            if (p == null || p.Held || !p.OnItsOwn)
            {
                continue;
            }
            Collider[] cs = p.Colliders;
            for (int k = 0; k < cs.Length; k++)
            {
                Collider c = cs[k];
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy)
                {
                    continue;
                }
                float d;
                if (c is MeshCollider mc && !mc.convex)
                {
                    d = Mathf.Sqrt(c.bounds.SqrDistance(at));
                }
                else
                {
                    d = (c.ClosestPoint(at) - at).magnitude;
                }
                if (d < away)
                {
                    away = d;
                    best = p;
                }
            }
        }
        return best;
    }

    // RECOVERY: kept for project callers (not in build): the build's takes out away.
    public static GillaPieceId NearestFree(Vector3 at, float reach)
    {
        return NearestFree(at, reach, out float _);
    }

    // by holds the piece in that hand (pos/rot in the hand's frame); what that hand had is let go where it is.
    public static void HoldIt(PlayerRef by, bool right, PieceKey key, Vector3 pos, Quaternion rot)
    {
        GillaPieceId p = Find(key);
        if (p == null)
        {
            return;
        }
        GillaPieceId had = HeldIn(by.PlayerId, right);
        if (had != null && had != p)
        {
            Free(had, had.transform.position, had.transform.rotation, Vector3.zero, Vector3.zero);
        }
        p.heldBy = by.PlayerId;
        p.heldRight = right;
        p.heldPos = pos;
        p.heldRot = rot;
        foreach (Rigidbody rb in p.GetComponentsInChildren<Rigidbody>())
        {
            if (rb != null)
            {
                rb.isKinematic = true;
            }
        }
    }

    public static void LetGo(PlayerRef by, bool right, Vector3 at, Quaternion rot, Vector3 velocity, Vector3 spin)
    {
        GillaPieceId p = HeldIn(by.PlayerId, right);
        if (p != null)
        {
            Free(p, at, rot, velocity, spin);
        }
    }

    public static GillaPieceId HeldIn(int by, bool right)
    {
        for (int i = 0; i < GillaPieceId.All.Count; i++)
        {
            GillaPieceId p = GillaPieceId.All[i];
            if (p != null && p.heldBy == by && p.heldRight == right)
            {
                return p;
            }
        }
        return null;
    }

    private static void Free(GillaPieceId p, Vector3 at, Quaternion rot, Vector3 velocity, Vector3 spin)
    {
        p.heldBy = int.MinValue;
        p.transform.SetPositionAndRotation(at, rot);
        foreach (Rigidbody rb in p.GetComponentsInChildren<Rigidbody>())
        {
            if (rb == null)
            {
                continue;
            }
            rb.isKinematic = false;
            rb.linearVelocity = velocity;
            rb.angularVelocity = spin;
            rb.WakeUp();
        }
    }

    // The body's gone: its pieces (not bodies themselves) with it.
    public static void GoneWith(GillaCorpse body)
    {
        for (int i = GillaPieceId.All.Count - 1; i >= 0; i--)
        {
            GillaPieceId p = GillaPieceId.All[i];
            if (p == null || p.body != body)
            {
                continue;
            }
            if (p.gameObject != body.gameObject && p.GetComponent<GillaCorpse>() == null)
            {
                UnityEngine.Object.Destroy(p.gameObject);
            }
        }
    }

    public static bool Ready(GillaPieceId p)
    {
        return Sliceable(p);
    }

    private static bool Sliceable(GillaPieceId p)
    {
        if (p == null || !p.isActiveAndEnabled)
        {
            return false;
        }
        if (p.key.Depth > 3)
        {
            return false;
        }
        if (Time.time - p.bornAt < 0.3f)
        {
            return false;
        }
        if (SlicesOut > 79)
        {
            return false;
        }
        if (p.TryGetComponent<GillaCorpse>(out GillaCorpse c))
        {
            return c.SliceReady;
        }
        return true;
    }

    // RECOVERY: kept for project callers (not in build): the banned GillaChunks asks it. The build's Cuttable is
    // GillaRip.Cuttable(Mesh).
    public static bool Cuttable(GillaPieceId p)
    {
        return Sliceable(p);
    }

    // RECOVERY: kept for project callers (not in build): the banned GillaChunks makes a jointed piece whole first;
    // the build cuts what it's given.
    public static GillaPieceId MadeWhole(GillaPieceId piece)
    {
        return piece;
    }

    // The pieces a blade from back to tip (from back0/tip0 last frame) is within reach of, with the point on each
    // nearest the blade. Held ones only when all.
    public static void Touching(Vector3 back, Vector3 tip, float reach, List<(GillaPieceId, Vector3)> found, bool all = false, Vector3? back0 = null, Vector3? tip0 = null)
    {
        found.Clear();
        Vector3 b0 = back0 ?? back;
        Vector3 t0 = tip0 ?? tip;
        int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((back - b0).magnitude, (tip - t0).magnitude) / 0.025f), 1, 8);
        Bounds swept = new Bounds(back, Vector3.zero);
        swept.Encapsulate(tip);
        swept.Encapsulate(b0);
        swept.Encapsulate(t0);
        swept.Expand(reach * 2f);
        for (int i = 0; i < GillaPieceId.All.Count; i++)
        {
            GillaPieceId p = GillaPieceId.All[i];
            if (p == null || (!all && p.Held) || !p.isActiveAndEnabled || !Sliceable(p))
            {
                continue;
            }
            float best = reach;
            bool hit = false;
            Vector3 at = Vector3.zero;
            Collider[] cs = p.Colliders;
            for (int k = 0; k < cs.Length; k++)
            {
                Collider c = cs[k];
                if (c == null || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy || !c.bounds.Intersects(swept))
                {
                    continue;
                }
                if (c is MeshCollider mc && !mc.convex)
                {
                    continue;
                }
                for (int s = steps; s >= 1; s--)
                {
                    float f = (float)s / steps;
                    Vector3 a = Vector3.Lerp(b0, back, f);
                    Vector3 b = Vector3.Lerp(t0, tip, f);
                    for (int j = 0; j <= 8; j++)
                    {
                        Vector3 q = Vector3.Lerp(a, b, j / 8f);
                        Vector3 cp = c.ClosestPoint(q);
                        float d = (cp - q).magnitude;
                        if (d <= best)
                        {
                            hit = true;
                            at = cp;
                            best = d;
                        }
                    }
                    if (hit)
                    {
                        break;
                    }
                }
            }
            if (hit)
            {
                found.Add((p, at));
            }
        }
    }

    // Cuts the piece along the plane (world), giving the plane in the frame it's sent in (frame: a bone of
    // Frames, 0 the piece) so another headset can make the same cut (Apply).
    public static bool Slice(GillaPieceId piece, Vector3 point, Vector3 normal, out byte frame, out Vector3 localPoint, out Vector3 localNormal)
    {
        frame = 0;
        localPoint = Vector3.zero;
        localNormal = Vector3.zero;
        if (!Sliceable(piece))
        {
            return false;
        }
        if (normal.sqrMagnitude < 1e-8f)
        {
            return false;
        }
        Vector3 n = normal.normalized;
        Transform root = FrameOf(piece, point, out frame);
        localPoint = root.InverseTransformPoint(point);
        localNormal = root.InverseTransformDirection(n);
        return Cut(piece, point, n);
    }

    // Another headset's cut (Slice's plane in its frame), on this headset's copy of the piece: not when the
    // plane's far from near (most) or the piece.
    public static bool Apply(PieceKey key, byte frame, Vector3 localPoint, Vector3 localNormal, Vector3 near, float most)
    {
        GillaPieceId p = Find(key);
        if (p == null || frame >= Frames.Length || localNormal.sqrMagnitude < 0.25f)
        {
            return false;
        }
        Transform root = frame != 0 ? Bone(p, Frames[frame]) : p.transform;
        if (root == null)
        {
            root = p.transform;
        }
        Vector3 point = root.TransformPoint(localPoint);
        Vector3 n = root.TransformDirection(localNormal).normalized;
        if ((point - near).sqrMagnitude > most * most)
        {
            return false;
        }
        if ((point - Middle(p)).sqrMagnitude > 4f)
        {
            return false;
        }
        return Cut(p, point, n);
    }

    private static Transform FrameOf(GillaPieceId piece, Vector3 point, out byte frame)
    {
        frame = 0;
        Transform best = piece.transform;
        float bestD = float.MaxValue;
        foreach (Transform t in piece.GetComponentsInChildren<Transform>())
        {
            int i = Array.IndexOf(Frames, t.name);
            if (i < 1)
            {
                continue;
            }
            float d = (t.position - point).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = t;
                frame = (byte)i;
            }
        }
        return best;
    }

    private static Transform Bone(GillaPieceId piece, string name)
    {
        foreach (Transform t in piece.GetComponentsInChildren<Transform>())
        {
            if (t.name == name)
            {
                return t;
            }
        }
        return null;
    }

    private static Vector3 Middle(GillaPieceId piece)
    {
        Renderer[] rs = piece.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0)
        {
            return piece.transform.position;
        }
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++)
        {
            b.Encapsulate(rs[i].bounds);
        }
        return b.center;
    }

    private static bool Cut(GillaPieceId piece, Vector3 point, Vector3 normal)
    {
        return Cut(piece, point, normal, out GameObject _, out GameObject _);
    }

    // RECOVERY: the build's Cut, with the two halves given out (for CutInTwo, which the build hasn't).
    private static bool Cut(GillaPieceId piece, Vector3 point, Vector3 normal, out GameObject a, out GameObject b)
    {
        a = null;
        b = null;
        Transform root = piece.transform;
        if (!Across(piece, point, normal, out float through))
        {
            LastRefused = string.Format("{0}: {1:0.0} cm through the plane, or not past it {2:0.0} cm both ways", piece.name, through * 100f, 1.2f);
            return false;
        }
        Quaternion inv = Quaternion.Inverse(root.rotation);
        Vector3 p = inv * (point - root.position);
        Vector3 ln = inv * normal;
        Vector3 n = ln.magnitude > 1e-5f ? ln.normalized : Vector3.zero;
        List<Mesh> made = new List<Mesh>();
        List<Source> sources = Read(piece, root, point, made);
        if (sources.Count == 0)
        {
            foreach (Mesh m in made)
            {
                UnityEngine.Object.Destroy(m);
            }
            return false;
        }
        foreach (Source s in sources)
        {
            if (!s.cut)
            {
                s.plus = Vector3.Dot(n, s.bounds.center - p) >= 0f;
            }
        }
        List<(Source, Side)> front = new List<(Source, Side)>();
        List<(Source, Side)> back = new List<(Source, Side)>();
        List<(Vector3, Vector3)> segments = new List<(Vector3, Vector3)>();
        foreach (Source s in sources)
        {
            if (s.cut)
            {
                (Side f, Side k) = Split(s, p, n, segments);
                if (f.Count >= 1)
                {
                    front.Add((s, f));
                }
                if (k.Count >= 1)
                {
                    back.Add((s, k));
                }
            }
            else if (s.plus)
            {
                front.Add((s, Whole(s)));
            }
            else
            {
                back.Add((s, Whole(s)));
            }
        }
        foreach (Mesh m in made)
        {
            UnityEngine.Object.Destroy(m);
        }
        int frontCount = 0;
        foreach ((Source, Side) f in front)
        {
            frontCount += f.Item2.Count;
        }
        int backCount = 0;
        foreach ((Source, Side) k in back)
        {
            backCount += k.Item2.Count;
        }
        if (frontCount < 24 || backCount < 24)
        {
            LastRefused = string.Format("{0}: a side of it under {1} triangles ({2} and {3})", piece.name, 24, frontCount, backCount);
            return false;
        }
        List<int> capTris = Cap(segments, p, n, out List<Vector3> capAt, out List<float> capLip);
        TornPiece source = piece.GetComponentInChildren<TornPiece>();
        Rigidbody rb = piece.GetComponentInParent<Rigidbody>();
        if (rb == null)
        {
            rb = piece.GetComponentInChildren<Rigidbody>();
        }
        float mass = 0f;
        foreach (Rigidbody r in piece.GetComponentsInChildren<Rigidbody>())
        {
            mass += r.mass;
        }
        Vector3 going = rb != null && !rb.isKinematic ? rb.linearVelocity : Vector3.zero;
        Vector3 spin = rb != null && !rb.isKinematic ? rb.angularVelocity : Vector3.zero;
        GillaGoreAssets gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
        GillaCorpse body = piece.body != null ? piece.body : piece.GetComponent<GillaCorpse>();
        Vector3 center = rb != null ? rb.worldCenterOfMass : Middle(piece);
        PieceKey key = piece.key;
        // RECOVERY: unsure — Build's nL (the plane's normal, in the piece's frame) isn't read by Build in the build.
        a = Build(piece, new PieceKey(key.kind, key.id, key.part, key.path * 2), root, front, capTris, capAt, capLip, -n, n, gore, source, body, mass, going, spin);
        b = Build(piece, new PieceKey(key.kind, key.id, key.part, key.path * 2 + 1), root, back, capTris, capAt, capLip, n, n, gore, source, body, mass, going, spin);
        if (a != null && b != null)
        {
            Collider ca = a.GetComponent<Collider>();
            Collider cb = b.GetComponent<Collider>();
            if (ca != null && cb != null)
            {
                Physics.IgnoreCollision(ca, cb);
            }
        }
        if (a != null)
        {
            OutOfFloor(a.GetComponent<Rigidbody>(), a.GetComponent<BoxCollider>(), center, null);
        }
        if (b != null)
        {
            OutOfFloor(b.GetComponent<Rigidbody>(), b.GetComponent<BoxCollider>(), center, null);
        }
        Vector3 at = point;
        if (capAt.Count > 0)
        {
            Vector3 sum = Vector3.zero;
            foreach (Vector3 v in capAt)
            {
                sum += v;
            }
            at = root.position + root.rotation * (sum / capAt.Count);
        }
        if (body != null && body.BloodMaterial != null)
        {
            Blood.Chain(at, (normal + UnityEngine.Random.onUnitSphere * 0.4f).normalized, 24, 3, 1f);
        }
        Sfx.Play(body != null ? body.TearSounds : (source != null ? source.dropSounds : null), at, 0.9f, 0.95f, 1.15f);
        Made++;
        if (piece.TryGetComponent<GillaCorpse>(out GillaCorpse c))
        {
            c.Sliced(0);
        }
        else if (body != null && key.kind == 2 && key.path == 1)
        {
            body.Sliced(key.part);
        }
        else
        {
            UnityEngine.Object.Destroy(piece.gameObject);
        }
        return true;
    }

    // RECOVERY: kept for project callers (not in build): the banned GillaChunks cuts pieces in two by this.
    public static bool CutInTwo(GillaPieceId piece, Vector3 point, Vector3 normal, out GameObject a, out GameObject b)
    {
        a = null;
        b = null;
        if (!Sliceable(piece) || normal.sqrMagnitude < 1e-8f)
        {
            return false;
        }
        return Cut(piece, point, normal.normalized, out a, out b);
    }

    // Whether the plane goes through the piece's drawn meshes (through: how deep they are across it), past it
    // 1.2 cm both ways.
    private static bool Across(GillaPieceId piece, Vector3 point, Vector3 normal, out float through)
    {
        float hi = -float.MaxValue;
        float lo = float.MaxValue;
        foreach (Renderer r in piece.GetComponentsInChildren<Renderer>())
        {
            if (r == null || !r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer))
            {
                continue;
            }
            Bounds b = r.bounds;
            Vector3 mn = b.min;
            Vector3 mx = b.max;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) != 0 ? mx.x : mn.x, (i & 2) != 0 ? mx.y : mn.y, (i & 4) != 0 ? mx.z : mn.z);
                float d = Vector3.Dot(normal, corner - point);
                hi = Mathf.Max(hi, d);
                lo = Mathf.Min(lo, d);
            }
        }
        through = hi > lo ? hi - lo : 0f;
        return lo < -0.012f && through > 0.03f && hi > 0.012f;
    }

    // Every drawn mesh on the piece, in root's frame (skins baked at their own size; the baked meshes go in made).
    private static List<Source> Read(GillaPieceId piece, Transform root, Vector3 point, List<Mesh> made)
    {
        List<Source> list = new List<Source>();
        Quaternion invRot = Quaternion.Inverse(root.rotation);
        foreach (Renderer r in piece.GetComponentsInChildren<Renderer>())
        {
            if (r == null || !r.enabled || r.sharedMaterials == null)
            {
                continue;
            }
            Mesh mesh;
            Matrix4x4 toWorld;
            if (r is MeshRenderer)
            {
                if (!r.TryGetComponent<MeshFilter>(out MeshFilter mf) || mf.sharedMesh == null)
                {
                    continue;
                }
                mesh = mf.sharedMesh;
                toWorld = r.transform.localToWorldMatrix;
            }
            else if (r is SkinnedMeshRenderer smr)
            {
                if (smr.sharedMesh == null)
                {
                    continue;
                }
                mesh = new Mesh();
                smr.BakeMesh(mesh, false);
                made.Add(mesh);
                toWorld = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
            }
            else
            {
                continue;
            }
            if (!mesh.isReadable || mesh.vertexCount == 0)
            {
                continue;
            }
            Matrix4x4 m = Matrix4x4.Rotate(invRot) * Matrix4x4.Translate(-root.position) * toWorld;
            Source s = new Source();
            s.name = r.name;
            s.materials = r.sharedMaterials;
            s.shadows = r.shadowCastingMode != ShadowCastingMode.Off;
            Vector3[] v = mesh.vertices;
            int count = v.Length;
            s.at = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                s.at[i] = m.MultiplyPoint3x4(v[i]);
            }
            Vector3[] nr = mesh.normals;
            if (nr != null && nr.Length == count)
            {
                s.normals = new Vector3[count];
                for (int i = 0; i < count; i++)
                {
                    s.normals[i] = m.MultiplyVector(nr[i]).normalized;
                }
            }
            Vector4[] tg = mesh.tangents;
            if (tg != null && tg.Length == count)
            {
                s.tangents = new Vector4[count];
                for (int i = 0; i < count; i++)
                {
                    Vector3 t = m.MultiplyVector(new Vector3(tg[i].x, tg[i].y, tg[i].z)).normalized;
                    s.tangents[i] = new Vector4(t.x, t.y, t.z, tg[i].w);
                }
            }
            Color[] cl = mesh.colors;
            if (cl != null && cl.Length == count)
            {
                s.colors = cl;
            }
            for (int ch = 0; ch < 8; ch++)
            {
                if (!mesh.HasVertexAttribute(VertexAttribute.TexCoord0 + ch))
                {
                    continue;
                }
                List<Vector4> uv = new List<Vector4>();
                mesh.GetUVs(ch, uv);
                if (uv.Count == count)
                {
                    s.uvs[ch] = uv;
                }
            }
            bool flip = m.determinant < 0f;
            s.tris = new int[mesh.subMeshCount][];
            for (int k = 0; k < mesh.subMeshCount; k++)
            {
                int[] t = mesh.GetTriangles(k);
                if (flip)
                {
                    for (int i = 2; i < t.Length; i += 3)
                    {
                        int x = t[i - 1];
                        t[i - 1] = t[i];
                        t[i] = x;
                    }
                }
                s.tris[k] = t;
            }
            Vector3 lo = s.at[0];
            Vector3 hi = s.at[0];
            for (int i = 1; i < count; i++)
            {
                lo = Vector3.Min(lo, s.at[i]);
                hi = Vector3.Max(hi, s.at[i]);
            }
            s.bounds = new Bounds((lo + hi) * 0.5f, hi - lo);
            s.cut = s.bounds.SqrDistance(invRot * (point - root.position)) < 0.2025f;
            list.Add(s);
        }
        return list;
    }

    // A mesh the plane doesn't cross, whole on its side.
    private static Side Whole(Source s)
    {
        Side side = NewSide(s);
        for (int k = 0; k < s.tris.Length; k++)
        {
            int[] t = s.tris[k];
            List<int> into = side.tris[k];
            for (int i = 0; i < t.Length; i++)
            {
                into.Add(Take(side, s, t[i]));
            }
        }
        return side;
    }

    private static Side NewSide(Source s)
    {
        Side side = new Side();
        side.tris = new List<int>[s.tris.Length];
        for (int k = 0; k < s.tris.Length; k++)
        {
            side.tris[k] = new List<int>();
        }
        for (int ch = 0; ch < 8; ch++)
        {
            if (s.uvs[ch] != null)
            {
                side.uvs[ch] = new List<Vector4>();
            }
        }
        return side;
    }

    // The side's copy of the source's vertex i.
    private static int Take(Side side, Source s, int i)
    {
        if (side.from.TryGetValue(i, out int k))
        {
            return k;
        }
        k = side.at.Count;
        side.at.Add(s.at[i]);
        if (s.normals != null)
        {
            side.normals.Add(s.normals[i]);
        }
        if (s.tangents != null)
        {
            side.tangents.Add(s.tangents[i]);
        }
        if (s.colors != null)
        {
            side.colors.Add(s.colors[i]);
        }
        for (int ch = 0; ch < 8; ch++)
        {
            if (s.uvs[ch] != null)
            {
                side.uvs[ch].Add(s.uvs[ch][i]);
            }
        }
        side.from[i] = k;
        return k;
    }

    // The side's vertex on the plane between the source's i and j (t of the way).
    private static int OnEdge(Side side, Source s, int i, int j, float t)
    {
        long key = ((long)Mathf.Min(i, j) << 24) + Mathf.Max(i, j);
        if (side.onEdge.TryGetValue(key, out int k))
        {
            return k;
        }
        t = Mathf.Clamp01(t);
        k = side.at.Count;
        side.at.Add(Vector3.Lerp(s.at[i], s.at[j], t));
        if (s.normals != null)
        {
            side.normals.Add(Vector3.Lerp(s.normals[i], s.normals[j], t).normalized);
        }
        if (s.tangents != null)
        {
            Vector4 a = s.tangents[i];
            Vector4 b = s.tangents[j];
            Vector3 d = Vector3.Lerp(new Vector3(a.x, a.y, a.z), new Vector3(b.x, b.y, b.z), t).normalized;
            side.tangents.Add(new Vector4(d.x, d.y, d.z, a.w));
        }
        if (s.colors != null)
        {
            side.colors.Add(Color.Lerp(s.colors[i], s.colors[j], t));
        }
        for (int ch = 0; ch < 8; ch++)
        {
            if (s.uvs[ch] != null)
            {
                side.uvs[ch].Add(Vector4.Lerp(s.uvs[ch][i], s.uvs[ch][j], t));
            }
        }
        side.onEdge[key] = k;
        return k;
    }

    // The source split by the plane (p, n) into what's in front and behind; the cut's segments added.
    private static (Side, Side) Split(Source s, Vector3 p, Vector3 n, List<(Vector3, Vector3)> segments)
    {
        Side front = NewSide(s);
        Side back = NewSide(s);
        float[] d = new float[s.at.Length];
        for (int i = 0; i < d.Length; i++)
        {
            d[i] = Vector3.Dot(n, s.at[i] - p);
            if (Mathf.Abs(d[i]) < 1e-6f)
            {
                d[i] = 1e-6f;
            }
        }
        for (int k = 0; k < s.tris.Length; k++)
        {
            int[] t = s.tris[k];
            for (int i = 2; i < t.Length; i += 3)
            {
                int i0 = t[i - 2];
                int i1 = t[i - 1];
                int i2 = t[i];
                bool p0 = d[i0] > 0f;
                bool p1 = d[i1] > 0f;
                bool p2 = d[i2] > 0f;
                if (p0 && p1 && p2)
                {
                    front.tris[k].Add(Take(front, s, i0));
                    front.tris[k].Add(Take(front, s, i1));
                    front.tris[k].Add(Take(front, s, i2));
                    continue;
                }
                if (!p0 && !p1 && !p2)
                {
                    back.tris[k].Add(Take(back, s, i0));
                    back.tris[k].Add(Take(back, s, i1));
                    back.tris[k].Add(Take(back, s, i2));
                    continue;
                }
                // the lone vertex first, the winding kept
                int a;
                int b;
                int c;
                if (p0 != p1 && p0 != p2)
                {
                    a = i0;
                    b = i1;
                    c = i2;
                }
                else if (p1 != p0 && p1 != p2)
                {
                    a = i1;
                    b = i2;
                    c = i0;
                }
                else
                {
                    a = i2;
                    b = i0;
                    c = i1;
                }
                Side lone = d[a] > 0f ? front : back;
                Side other = d[a] > 0f ? back : front;
                float tb = d[a] / (d[a] - d[b]);
                float tc = d[a] / (d[a] - d[c]);
                lone.tris[k].Add(Take(lone, s, a));
                lone.tris[k].Add(OnEdge(lone, s, a, b, tb));
                lone.tris[k].Add(OnEdge(lone, s, a, c, tc));
                int eb = OnEdge(other, s, a, b, tb);
                int ec = OnEdge(other, s, a, c, tc);
                other.tris[k].Add(eb);
                other.tris[k].Add(Take(other, s, b));
                other.tris[k].Add(Take(other, s, c));
                other.tris[k].Add(eb);
                other.tris[k].Add(Take(other, s, c));
                other.tris[k].Add(ec);
                segments.Add((Vector3.Lerp(s.at[a], s.at[b], tb), Vector3.Lerp(s.at[a], s.at[c], tc)));
            }
        }
        return (front, back);
    }

    // The cut's cap: its segments welded into rings (open chains joined end to end), the outer rings ear-clipped
    // flat on the plane, each triangle then split in four; at the cap's points, lip how far each is from the
    // outline (0 on it, 1 from 3 cm in). LastOpen/WorstOpen: how much of the outline was left open.
    private static List<int> Cap(List<(Vector3, Vector3)> segments, Vector3 p, Vector3 n, out List<Vector3> at, out List<float> lip)
    {
        at = new List<Vector3>();
        lip = new List<float>();
        List<int> tris = new List<int>();
        LastOpen = 0f;
        if (segments == null || segments.Count < 3)
        {
            return tris;
        }
        Dictionary<Vector3Int, List<int>> cells = new Dictionary<Vector3Int, List<int>>();
        List<Vector3> points = new List<Vector3>();
        Dictionary<int, List<int>> next = new Dictionary<int, List<int>>();
        foreach ((Vector3 a, Vector3 b) in segments)
        {
            int i = PointOf(a);
            int j = PointOf(b);
            if (i == j)
            {
                continue;
            }
            Link(i, j);
            Link(j, i);
        }
        Vector3 u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 w = Vector3.Cross(n, u);
        HashSet<long> used = new HashSet<long>();
        List<List<int>> rings = new List<List<int>>();
        List<List<int>> loose = new List<List<int>>();
        foreach (int k in next.Keys)
        {
            if (next[k].Count != 2)
            {
                Walk(k);
            }
        }
        foreach (int k in next.Keys)
        {
            Walk(k);
        }
        // open chains joined end to end, nearest ends first, while they're within 9 cm
        while (loose.Count > 0)
        {
            int bi = -1;
            int bj = -1;
            bool keepA = false;
            bool keepB = false;
            float best = float.MaxValue;
            for (int i = 0; i < loose.Count; i++)
            {
                List<int> c = loose[i];
                if (c.Count >= 3)
                {
                    float self = (Last(c) - First(c)).magnitude;
                    if (self < best)
                    {
                        best = self;
                        bi = i;
                        bj = i;
                    }
                }
                for (int j = i + 1; j < loose.Count; j++)
                {
                    List<int> o = loose[j];
                    float d1 = (Last(c) - First(o)).magnitude;
                    float d2 = (Last(c) - Last(o)).magnitude;
                    float d3 = (First(c) - First(o)).magnitude;
                    float d4 = (First(c) - Last(o)).magnitude;
                    if (d1 < best)
                    {
                        best = d1;
                        keepA = true;
                        keepB = true;
                        bi = i;
                        bj = j;
                    }
                    if (d2 < best)
                    {
                        best = d2;
                        keepA = true;
                        keepB = false;
                        bi = i;
                        bj = j;
                    }
                    if (d3 < best)
                    {
                        best = d3;
                        keepA = false;
                        keepB = true;
                        bi = i;
                        bj = j;
                    }
                    if (d4 < best)
                    {
                        best = d4;
                        keepA = false;
                        keepB = false;
                        bi = i;
                        bj = j;
                    }
                }
            }
            if (bi < 0 || best > 0.09f)
            {
                break;
            }
            if (bi == bj)
            {
                rings.Add(loose[bi]);
                loose.RemoveAt(bi);
                continue;
            }
            List<int> ca = loose[bi];
            List<int> cb = loose[bj];
            if (!keepA)
            {
                ca.Reverse();
            }
            if (!keepB)
            {
                cb.Reverse();
            }
            ca.AddRange(cb);
            loose.RemoveAt(bj);
        }
        // what's left: closed if its ends are near and it's long for that, open otherwise
        List<List<int>> open = new List<List<int>>();
        foreach (List<int> c in loose)
        {
            float length = Length(c);
            float gap = (Last(c) - First(c)).magnitude;
            if (gap < 0.3f && c.Count >= 3 && length > gap * 2f)
            {
                rings.Add(c);
            }
            else
            {
                open.Add(c);
            }
        }
        if (rings.Count == 0)
        {
            StringBuilder said = new StringBuilder();
            float all = 0f;
            float left = 0f;
            foreach (List<int> c in open)
            {
                float length = Length(c);
                float gap = (Last(c) - First(c)).magnitude;
                all += length;
                left += length < gap * 1.3f ? 0f : length;
                said.Append(string.Format(" {0:0.0} cm (ends {1:0.0} cm apart)", length * 100f, gap * 100f));
            }
            float part = all > 0f ? left / all : 0f;
            LastOpen = part;
            WorstOpen = Mathf.Max(WorstOpen, part);
            if (part > 0.1f)
            {
                Debug.Log(string.Format("[GillaSlice] a cut's outline didn't close anywhere: {0} edges in {1} open chains:{2}", segments.Count, open.Count, said));
            }
            return tris;
        }
        List<Vector2[]> flats = new List<Vector2[]>();
        foreach (List<int> ring in rings)
        {
            Vector2[] flat = new Vector2[ring.Count];
            for (int k = 0; k < ring.Count; k++)
            {
                flat[k] = Flat(ring[k]);
            }
            flats.Add(flat);
        }
        // the outer rings (in no bigger one) filled; the holes in them aren't
        List<int> filled = new List<int>();
        for (int i = 0; i < rings.Count; i++)
        {
            bool inside = false;
            for (int j = 0; j < rings.Count && !inside; j++)
            {
                if (i != j && Mathf.Abs(Area(flats[j])) > Mathf.Abs(Area(flats[i])))
                {
                    inside = Within(flats[i][0], flats[j]);
                }
            }
            if (inside)
            {
                continue;
            }
            filled.Add(i);
            int start = at.Count;
            foreach (int k in rings[i])
            {
                at.Add(points[k]);
            }
            foreach (int t in EarClip(flats[i]))
            {
                tris.Add(t + start);
            }
        }
        float total = 0f;
        foreach ((Vector3 a, Vector3 b) in segments)
        {
            total += (b - a).magnitude;
        }
        StringBuilder openSaid = new StringBuilder();
        float openLength = 0f;
        foreach (List<int> c in open)
        {
            float length = Length(c);
            float gap = (points[c[c.Count - 1]] - points[c[0]]).magnitude;
            if (length < gap * 1.3f)
            {
                continue;
            }
            Vector2 mid = Flat(c[c.Count / 2]);
            bool inFilled = false;
            foreach (int f in filled)
            {
                if (Within(mid, flats[f]))
                {
                    inFilled = true;
                    break;
                }
            }
            if (inFilled)
            {
                continue;
            }
            openLength += length;
            openSaid.Append(string.Format(" {0:0.0} cm (ends {1:0.0} cm apart)", length * 100f, gap * 100f));
        }
        float openPart = total > 0f ? openLength / total : 0f;
        LastOpen = openPart;
        WorstOpen = Mathf.Max(WorstOpen, openPart);
        if (openPart > 0.1f)
        {
            Debug.Log(string.Format("[GillaSlice] {0:0}% of a cut's outline left open ({1:0} cm in all, {2} rings, {3} filled):{4}", LastOpen * 100f, total * 100f, rings.Count, filled.Count, openSaid));
        }
        // each triangle split in four (its edges' middles shared)
        Dictionary<long, int> mids = new Dictionary<long, int>();
        List<Vector3> points3 = at;
        List<int> fine = new List<int>(tris.Count * 4);
        for (int i = 2; i < tris.Count; i += 3)
        {
            int a = tris[i - 2];
            int b = tris[i - 1];
            int c = tris[i];
            int ab = Mid(a, b);
            int bc = Mid(b, c);
            int ca = Mid(c, a);
            fine.Add(a);
            fine.Add(ab);
            fine.Add(ca);
            fine.Add(ab);
            fine.Add(b);
            fine.Add(bc);
            fine.Add(ca);
            fine.Add(bc);
            fine.Add(c);
            fine.Add(ab);
            fine.Add(bc);
            fine.Add(ca);
        }
        // lip: each point's distance from the filled outline, 0 on it, 1 from 3 cm in
        List<(Vector2, Vector2)> edges = new List<(Vector2, Vector2)>();
        foreach (int f in filled)
        {
            Vector2[] poly = flats[f];
            int prev = poly.Length - 1;
            for (int k = 0; k < poly.Length; k++)
            {
                edges.Add((poly[prev], poly[k]));
                prev = k;
            }
        }
        foreach (Vector3 v in at)
        {
            Vector2 q = new Vector2(Vector3.Dot(v - p, u), Vector3.Dot(v - p, w));
            float near = float.MaxValue;
            foreach ((Vector2 a, Vector2 b) in edges)
            {
                Vector2 e = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, e) / Mathf.Max(e.sqrMagnitude, 1e-12f));
                float d = (a + e * t - q).sqrMagnitude;
                if (d < near)
                {
                    near = d;
                }
            }
            lip.Add(Mathf.Clamp01(Mathf.Sqrt(near) / 0.03f));
        }
        return fine;

        // The welded point at v (within 1 mm of one already: that one).
        int PointOf(Vector3 v)
        {
            Vector3Int cell = new Vector3Int(Mathf.FloorToInt(v.x / 0.001f), Mathf.FloorToInt(v.y / 0.001f), Mathf.FloorToInt(v.z / 0.001f));
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    for (int z = -1; z <= 1; z++)
                    {
                        if (!cells.TryGetValue(cell + new Vector3Int(x, y, z), out List<int> here))
                        {
                            continue;
                        }
                        foreach (int i in here)
                        {
                            if ((points[i] - v).sqrMagnitude < 1e-6f)
                            {
                                return i;
                            }
                        }
                    }
                }
            }
            int k = points.Count;
            points.Add(v);
            if (!cells.TryGetValue(cell, out List<int> list))
            {
                list = new List<int>();
                cells[cell] = list;
            }
            list.Add(k);
            return k;
        }

        void Link(int a, int b)
        {
            if (!next.TryGetValue(a, out List<int> list))
            {
                list = new List<int>();
                next[a] = list;
            }
            if (!list.Contains(b))
            {
                list.Add(b);
            }
        }

        Vector2 Flat(int i)
        {
            return new Vector2(Vector3.Dot(points[i] - p, u), Vector3.Dot(points[i] - p, w));
        }

        static long Edge(int a, int b)
        {
            return ((long)Math.Min(a, b) << 20) + Math.Max(a, b);
        }

        // Every chain from start along edges not yet walked: back to start a ring, else a loose chain.
        void Walk(int start)
        {
            foreach (int first in next[start])
            {
                long e = Edge(start, first);
                if (used.Contains(e))
                {
                    continue;
                }
                List<int> chain = new List<int> { start };
                used.Add(e);
                int prev = start;
                int cur = first;
                bool ring = false;
                for (int steps = 0; steps < 20000; steps++)
                {
                    if (cur == start)
                    {
                        ring = true;
                        break;
                    }
                    chain.Add(cur);
                    int to = -1;
                    foreach (int c in next[cur])
                    {
                        if (c != prev && !used.Contains(Edge(cur, c)))
                        {
                            to = c;
                            break;
                        }
                    }
                    if (to < 0)
                    {
                        break;
                    }
                    used.Add(Edge(cur, to));
                    prev = cur;
                    cur = to;
                }
                if (ring)
                {
                    if (chain.Count >= 3)
                    {
                        rings.Add(chain);
                    }
                }
                else if (chain.Count >= 2)
                {
                    loose.Add(chain);
                }
            }
        }

        Vector3 First(List<int> c)
        {
            return points[c[0]];
        }

        Vector3 Last(List<int> c)
        {
            return points[c[c.Count - 1]];
        }

        float Length(List<int> c)
        {
            float length = 0f;
            for (int k = 1; k < c.Count; k++)
            {
                length += (points[c[k]] - points[c[k - 1]]).magnitude;
            }
            return length;
        }

        int Mid(int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (mids.TryGetValue(key, out int k))
            {
                return k;
            }
            k = points3.Count;
            points3.Add((points3[a] + points3[b]) * 0.5f);
            mids[key] = k;
            return k;
        }
    }

    private static float Area(Vector2[] poly)
    {
        float a = 0f;
        for (int i = 0, prev = poly.Length - 1; i < poly.Length; prev = i++)
        {
            a += poly[prev].x * poly[i].y - poly[i].x * poly[prev].y;
        }
        return a * 0.5f;
    }

    private static bool Within(Vector2 q, Vector2[] poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            Vector2 a = poly[i];
            Vector2 b = poly[j];
            if ((a.y > q.y) != (b.y > q.y) && q.x < (b.x - a.x) * (q.y - a.y) / (b.y - a.y + 1e-12f) + a.x)
            {
                inside = !inside;
            }
        }
        return inside;
    }

    // The polygon's triangles (indices into it), wound the way it turns.
    private static List<int> EarClip(Vector2[] poly)
    {
        List<int> tris = new List<int>();
        int n = poly.Length;
        List<int> idx = new List<int>(n);
        bool ccw = Area(poly) > 0f;
        for (int i = 0; i < n; i++)
        {
            idx.Add(ccw ? i : n - 1 - i);
        }
        int guard = n * n;
        int tries = 0;
        int at = 0;
        // RECOVERY: unsure — how the build steps on past a vertex that isn't an ear (read as: the next one round).
        while (idx.Count > 3 && tries < guard)
        {
            tries++;
            int count = idx.Count;
            int a = idx[(at + count - 1) % count];
            int b = idx[at];
            int c = idx[(at + 1) % count];
            Vector2 pa = poly[a];
            Vector2 pb = poly[b];
            Vector2 pc = poly[c];
            float cross = (pb.x - pa.x) * (pc.y - pa.y) - (pb.y - pa.y) * (pc.x - pa.x);
            bool ear = cross > 1e-12f;
            if (ear)
            {
                for (int k = 0; k < count; k++)
                {
                    int q = idx[k];
                    if (q == a || q == b || q == c)
                    {
                        continue;
                    }
                    if (InTriangle(poly[q], pa, pb, pc))
                    {
                        ear = false;
                        break;
                    }
                }
            }
            if (ear)
            {
                tris.Add(a);
                tris.Add(b);
                tris.Add(c);
                idx.RemoveAt(at);
                if (at >= idx.Count)
                {
                    at = 0;
                }
            }
            else
            {
                at = (at + 1) % count;
            }
        }
        if (idx.Count == 3)
        {
            tris.Add(idx[0]);
            tris.Add(idx[1]);
            tris.Add(idx[2]);
        }
        else if (idx.Count >= 4)
        {
            for (int k = 1; k + 1 < idx.Count; k++)
            {
                tris.Add(idx[0]);
                tris.Add(idx[k]);
                tris.Add(idx[k + 1]);
            }
        }
        return tris;
    }

    private static bool InTriangle(Vector2 q, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = (b.x - a.x) * (q.y - a.y) - (b.y - a.y) * (q.x - a.x);
        float d2 = (c.x - b.x) * (q.y - b.y) - (c.y - b.y) * (q.x - b.x);
        float d3 = (a.x - c.x) * (q.y - c.y) - (a.y - c.y) * (q.x - c.x);
        float lo = Mathf.Min(d1, Mathf.Min(d2, d3));
        float hi = Mathf.Max(d1, Mathf.Max(d2, d3));
        return lo >= 0f || hi <= 0f;
    }

    // One side of a cut made a piece of its own: its meshes (each on a child, at root's place), its cap of raw
    // flesh (faces: the way the cap faces, in root's frame), a box, a body pushed away from the other side,
    // its key; out of the walls.
    private static GameObject Build(GillaPieceId was, PieceKey key, Transform root, List<(Source, Side)> parts, List<int> capTris, List<Vector3> capAt, List<float> capLip, Vector3 faces, Vector3 nL, GillaGoreAssets gore, TornPiece source, GillaCorpse body, float mass, Vector3 going, Vector3 spin)
    {
        if (parts == null || parts.Count == 0)
        {
            return null;
        }
        GameObject go = new GameObject("Slice_" + key.ToString());
        go.layer = 2;
        go.transform.SetPositionAndRotation(root.position, root.rotation);
        Rigidbody rb = go.AddComponent<Rigidbody>();
        TornPiece torn = go.AddComponent<TornPiece>();
        GillaOwnMeshes own = go.AddComponent<GillaOwnMeshes>();
        bool any = false;
        Bounds bounds = default;
        foreach ((Source s, Side side) in parts)
        {
            if (side.Count == 0)
            {
                continue;
            }
            Mesh mesh = new Mesh();
            mesh.name = "Slice_" + s.name;
            if (side.at.Count >= 65001)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }
            mesh.SetVertices(side.at);
            if (side.normals.Count == side.at.Count)
            {
                mesh.SetNormals(side.normals);
            }
            if (side.tangents.Count == side.at.Count)
            {
                mesh.SetTangents(side.tangents);
            }
            if (side.colors.Count == side.at.Count)
            {
                mesh.SetColors(side.colors);
            }
            for (int ch = 0; ch < 8; ch++)
            {
                if (side.uvs[ch] != null && side.uvs[ch].Count == side.at.Count)
                {
                    mesh.SetUVs(ch, side.uvs[ch]);
                }
            }
            mesh.subMeshCount = side.tris.Length;
            for (int k = 0; k < side.tris.Length; k++)
            {
                mesh.SetTriangles(side.tris[k], k);
            }
            if (side.normals.Count != side.at.Count)
            {
                mesh.RecalculateNormals();
            }
            mesh.RecalculateBounds();
            if (GillaRip.DrawsFlesh(s.materials))
            {
                GillaRip.FleshChannels(mesh);
            }
            own.meshes.Add(mesh);
            GameObject child = new GameObject(s.name == "SliceFlesh" ? "SliceFleshBefore" : s.name);
            child.layer = 2;
            child.transform.SetParent(go.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = child.AddComponent<MeshRenderer>();
            mr.sharedMaterials = torn.Own(s.materials);
            mr.shadowCastingMode = s.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (any)
            {
                bounds.Encapsulate(mesh.bounds);
            }
            else
            {
                bounds = mesh.bounds;
            }
            any = true;
        }
        if (!any)
        {
            UnityEngine.Object.Destroy(go);
            return null;
        }
        if (capTris.Count >= 3 && gore != null && gore.lump != null)
        {
            Mesh cap = new Mesh();
            cap.name = "SliceFlesh";
            if (capAt.Count >= 65001)
            {
                cap.indexFormat = IndexFormat.UInt32;
            }
            List<Vector3> verts = new List<Vector3>(capAt);
            List<Vector3> normals = new List<Vector3>(capAt.Count);
            List<Vector2> seed = new List<Vector2>(capAt.Count);
            List<Vector4> middle = new List<Vector4>(capAt.Count);
            List<Vector2> edge = new List<Vector2>(capAt.Count);
            List<Vector3> facing = new List<Vector3>(capAt.Count);
            Vector3 center = Vector3.zero;
            foreach (Vector3 v in capAt)
            {
                center += v;
            }
            center /= Mathf.Max(capAt.Count, 1);
            float radius = 0f;
            foreach (Vector3 v in capAt)
            {
                radius = Mathf.Max(radius, (v - center).magnitude);
            }
            // the same on both halves and every headset: from the piece's key
            float seedA = Frac(was.key.id * 0.37f + was.key.path * 0.113f);
            float seedB = Frac(was.key.id * 0.73f + was.key.part * 0.31f + was.key.path * 0.29f);
            float wide = Mathf.Max(radius, 0.01f);
            for (int i = 0; i < capAt.Count; i++)
            {
                normals.Add(faces);
                seed.Add(new Vector2(seedA, seedB));
                middle.Add(new Vector4(center.x, center.y, center.z, wide));
                float l = i < capLip.Count ? capLip[i] : 1f;
                edge.Add(new Vector2(l * 0.34f, 1f));
                facing.Add(faces);
            }
            List<int> tris = new List<int>(capTris.Count);
            for (int i = 2; i < capTris.Count; i += 3)
            {
                int a = capTris[i - 2];
                int b = capTris[i - 1];
                int c = capTris[i];
                Vector3 cross = Vector3.Cross(capAt[b] - capAt[a], capAt[c] - capAt[a]);
                if (cross.sqrMagnitude < 1e-14f)
                {
                    continue;
                }
                bool flip = Vector3.Dot(cross, faces) < 0f;
                tris.Add(a);
                tris.Add(flip ? c : b);
                tris.Add(flip ? b : c);
            }
            cap.SetVertices(verts);
            cap.SetNormals(normals);
            cap.SetUVs(0, seed);
            cap.SetUVs(1, middle);
            cap.SetUVs(2, edge);
            cap.SetUVs(3, facing);
            GillaRip.FleshChannels(cap);
            cap.SetTriangles(tris, 0);
            cap.RecalculateBounds();
            own.meshes.Add(cap);
            GameObject flesh = new GameObject("SliceFlesh");
            flesh.layer = 2;
            flesh.transform.SetParent(go.transform, false);
            flesh.AddComponent<MeshFilter>().sharedMesh = cap;
            MeshRenderer fr = flesh.AddComponent<MeshRenderer>();
            fr.sharedMaterials = torn.Own(new Material[] { gore.lump });
            Material m = fr.sharedMaterial;
            m.SetFloat("_Open", 1f);
            m.SetFloat("_Film", 0.3f);
            m.SetFloat("_Runs", 0.35f);
            m.SetFloat("_Least", 0.15f);
            m.SetFloat("_Pool", 0.45f);
            fr.shadowCastingMode = ShadowCastingMode.Off;
        }
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = bounds.center;
        Vector3 size = bounds.size;
        box.size = Vector3.Max(size * 0.85f, Vector3.one * 0.03f);
        float share = Mathf.Clamp01(size.x * size.y * size.z / Mathf.Max(WholeVolume(parts, bounds), 1e-6f));
        rb.mass = Mathf.Clamp((mass > 0f ? mass : 3f) * Mathf.Max(share, 0.15f), 0.3f, 8f);
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.maxDepenetrationVelocity = 3f;
        rb.linearVelocity = root.rotation * -faces * 0.7f + going + UnityEngine.Random.insideUnitSphere * 0.15f;
        rb.angularVelocity = spin + UnityEngine.Random.insideUnitSphere * 1.5f;
        GorillaLocomotion.Player you = GorillaLocomotion.Player.Instance;
        if (you != null)
        {
            foreach (Collider c in you.GetComponentsInChildren<Collider>(true))
            {
                Physics.IgnoreCollision(box, c);
            }
        }
        torn.dropSounds = source != null ? source.dropSounds : null;
        torn.life = source != null ? source.life : float.PositiveInfinity;
        Name(go, key, body);
        GillaDoor.OutOfSlabs(go.transform, new Bounds(go.transform.TransformPoint(bounds.center), size), rb);
        return go;
    }

    private static float Frac(float x)
    {
        return Mathf.Clamp01(x - Mathf.Floor(x));
    }

    // Moves the body (its box) out of whatever's between it and open (a point it was in the open at).
    public static bool OutOfFloor(Rigidbody rb, BoxCollider box, Vector3 open, Transform skip = null)
    {
        if (rb == null || box == null)
        {
            return false;
        }
        Vector3 at = box.transform.TransformPoint(box.center);
        Vector3 to = ThisSide(open, at, box.gameObject.layer, skip);
        Vector3 by = to - at;
        if (by.sqrMagnitude < 1e-10f)
        {
            return false;
        }
        rb.transform.position += by;
        rb.position = rb.transform.position;
        BroughtOut++;
        return true;
    }

    // What a layer collides with, but layers 2 and 8-12.
    private static int MapFor(int layer)
    {
        int mask = 0;
        for (int i = 0; i < 32; i++)
        {
            if (!Physics.GetIgnoreLayerCollision(layer, i))
            {
                mask |= 1 << i;
            }
        }
        return mask & ~0x1F04;
    }

    // at as it is, if a wall's between it and the head (seen from at); else brought to the head's side (ThisSide).
    public static Vector3 HeadsSide(Vector3 head, Vector3 at, int layer, Transform skip = null)
    {
        Vector3 d = head - at;
        float dist = d.magnitude;
        if (dist < 1e-4f)
        {
            return at;
        }
        int hits = Physics.RaycastNonAlloc(at, d / dist, floorHits, dist, MapFor(layer), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
        {
            Collider c = floorHits[i].collider;
            if (c == null || c.attachedRigidbody != null)
            {
                continue;
            }
            if (skip == null || !c.transform.IsChildOf(skip))
            {
                return at;
            }
        }
        return ThisSide(head, at, layer, skip);
    }

    // to, brought back out (4 cm) of the nearest still wall seen between from and it; up to three times.
    public static Vector3 ThisSide(Vector3 from, Vector3 to, int layer, Transform skip = null)
    {
        for (int round = 0; round < 3; round++)
        {
            Vector3 d = to - from;
            float dist = d.magnitude;
            if (dist < 1e-4f)
            {
                break;
            }
            int hits = Physics.RaycastNonAlloc(from, d / dist, floorHits, dist, MapFor(layer), QueryTriggerInteraction.Ignore);
            if (hits < 1)
            {
                break;
            }
            int best = -1;
            for (int i = 0; i < hits; i++)
            {
                Collider c = floorHits[i].collider;
                if (c == null || c.attachedRigidbody != null)
                {
                    continue;
                }
                if (skip != null && c.transform.IsChildOf(skip))
                {
                    continue;
                }
                if (best < 0 || floorHits[i].distance < floorHits[best].distance)
                {
                    best = i;
                }
            }
            if (best < 0)
            {
                break;
            }
            RaycastHit h = floorHits[best];
            float behind = Vector3.Dot(h.point - to, h.normal);
            if (behind <= 0f)
            {
                break;
            }
            to += h.normal * (behind + 0.04f);
        }
        return to;
    }

    // The whole piece's volume (its meshes' boxes), side's when there are none.
    private static float WholeVolume(List<(Source, Side)> parts, Bounds side)
    {
        bool any = false;
        Bounds b = default;
        foreach ((Source s, Side _) in parts)
        {
            if (any)
            {
                b.Encapsulate(s.bounds);
            }
            else
            {
                b = s.bounds;
            }
            any = true;
        }
        Vector3 size = any ? b.size : side.size;
        return size.x * size.y * size.z;
    }
}

// RECOVERY: kept for project callers (not in build): the banned GillaChunks puts it on what it makes.
public class GillaSliceMade : MonoBehaviour
{
    [NonSerialized] public Mesh mesh;

    private void OnDestroy()
    {
        if (mesh != null)
        {
            Destroy(mesh);
        }
    }
}
