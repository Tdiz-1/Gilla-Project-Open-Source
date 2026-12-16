// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaSlice: loose pieces of bodies (a head on the floor, a chunk) cut in two by a saw's blade.
//
//  * PieceKey: which piece it is, the same on every headset: its kind (an ape's, a body's, one of
//    this headset's own), whose (the player or the body), which part, and the path of cuts that
//    made it from the part (each cut's two halves its children).
//  * GillaPieceId: on a piece, its key; and, held, who has it in which hand.
//  * GillaSlice (static): finds the pieces a blade touches, and cuts one along a plane: every mesh
//    on it split into the two sides, the cut capped with raw flesh (the loops it leaves, ear-clipped),
//    each side a piece of its own that falls apart from the other. Slice() also gives the plane in
//    the piece's own frame, so another headset can make the same cut (Apply) on its own copy.
// A piece in several jointed bodies (a torn arm) is made one whole piece first (MadeWhole: baked as it's
// posed), and a body's half loose pieces, a part each (GillaCorpse.LoosenHalf), so anything loose can be cut,
// and its halves cut again: a saw held in a piece keeps cutting it (its own pace, GillaSawHits), down to
// LeastToCut. Skins are baked at their own size (BakeMesh useScale false: Read), so what's cut stays the size
// it was.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public struct PieceKey : IEquatable<PieceKey>
{
    public const byte Ape = 1;
    public const byte Body = 2;
    public const byte Here = 3;
    public byte kind;
    public byte part;
    public int id;
    public int path;

    public PieceKey(byte kind, int id, byte part, int path)
    {
        this.kind = kind;
        this.id = id;
        this.part = part;
        this.path = path;
    }

    // One of the halves a cut makes of it (side 0 the plane's front, 1 its back).
    public PieceKey Child(int side)
    {
        return new PieceKey(kind, id, part, path * 2 + 1 + (side != 0 ? 1 : 0));
    }

    // How many cuts made it.
    public int Depth
    {
        get
        {
            int d = 0;
            int p = path;
            while (p > 0 && d < 31)
            {
                p = (p - 1) / 2;
                d++;
            }
            return d;
        }
    }

    public bool Valid
    {
        get { return kind != 0; }
    }

    public bool Equals(PieceKey o)
    {
        return kind == o.kind && part == o.part && id == o.id && path == o.path;
    }

    public override bool Equals(object o)
    {
        return o is PieceKey k && Equals(k);
    }

    public override int GetHashCode()
    {
        unchecked
        {
            int h = kind;
            h = h * 397 ^ part;
            h = h * 397 ^ id;
            h = h * 397 ^ path;
            return h;
        }
    }

    public override string ToString()
    {
        return "piece " + kind + ":" + id + ":" + part + ":" + path;
    }
}

public class GillaPieceId : MonoBehaviour
{
    public PieceKey key;
    [NonSerialized] public GillaCorpse body;
    [NonSerialized] public float bornAt;
    [NonSerialized] public Material blood;
    // Pieces made by a cut, out at once.
    public static int Out { get; private set; }
    public static readonly List<GillaPieceId> All = new List<GillaPieceId>();
    private Collider[] colliders;
    private int heldBy = -1;
    private bool heldRight;
    private Vector3 heldPos;
    private Quaternion heldRot = Quaternion.identity;
    internal bool made;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        All.Clear();
        Out = 0;
    }

    public void Set(PieceKey k, GillaCorpse of)
    {
        key = k;
        body = of;
        bornAt = Time.time;
        colliders = null;
    }

    public Collider[] Colliders
    {
        get
        {
            if (colliders == null || colliders.Length == 0 || colliders[0] == null)
            {
                colliders = GetComponentsInChildren<Collider>();
            }
            return colliders;
        }
    }

    public bool Held
    {
        get { return heldBy >= 0; }
    }

    public (int by, bool right) HeldIn
    {
        get { return (heldBy, heldRight); }
    }

    // Lying loose (not held, falling as it will).
    public bool OnItsOwn
    {
        get
        {
            Rigidbody rb = GetComponent<Rigidbody>();
            return !Held && rb != null && !rb.isKinematic;
        }
    }

    // Its drawn parts' bounds (the list kept, not made again each time a saw or a fist looks it over).
    private static readonly List<Renderer> boundsOf = new List<Renderer>();

    public Bounds Bounds
    {
        get
        {
            Bounds b = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            boundsOf.Clear();
            GetComponentsInChildren(false, boundsOf);
            foreach (Renderer r in boundsOf)
            {
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                {
                    continue;   // the gore pool's blood and the like on it aren't it
                }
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
            boundsOf.Clear();
            return b;
        }
    }

    internal void Hold(int by, bool right, Vector3 pos, Quaternion rot)
    {
        heldBy = by;
        heldRight = right;
        heldPos = pos;
        heldRot = rot;
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
        }
    }

    internal void Drop()
    {
        heldBy = -1;
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
        }
    }

    private void LateUpdate()
    {
        if (heldBy < 0)
        {
            return;
        }
        Transform hand = GillaSlice.HandOf(heldBy, heldRight);
        if (hand == null)
        {
            Drop();
            return;
        }
        transform.SetPositionAndRotation(hand.TransformPoint(heldPos), hand.rotation * heldRot);
    }

    private void OnEnable()
    {
        All.Add(this);
        if (made)
        {
            Out++;
        }
    }

    private void OnDisable()
    {
        All.Remove(this);
        if (made)
        {
            Out = Mathf.Max(Out - 1, 0);
        }
    }
}

public static class GillaSlice
{
    private class Source
    {
        public string name;
        public List<Vector3> at = new List<Vector3>();
        public List<Vector3> normals = new List<Vector3>();
        public List<Vector4> tangents = new List<Vector4>();
        public List<Color> colors = new List<Color>();
        public List<Vector2> uvs = new List<Vector2>();
        public List<int[]> tris = new List<int[]>();
        public List<Material> materials = new List<Material>();
        public bool shadows;
        public bool cut;
        public Bounds bounds;
    }

    private class Side
    {
        public readonly List<Vector3> at = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<Color> colors = new List<Color>();
        public readonly List<List<int>> tris = new List<List<int>>();
        public readonly Dictionary<int, int> from = new Dictionary<int, int>();
        public readonly Dictionary<long, int> onEdge = new Dictionary<long, int>();

        public int Count
        {
            get { return at.Count; }
        }
    }

    public static string LastRefused = "";
    // Cuts this frame (one a frame: a cut's a few ms).
    private const int FramesApart = 1;
    // No limit on how many pieces (the user, 2026-12-01: "remove the cut piece limit so make a limit on how
    // small they can go"): only how small (LeastToCut, LeastSide below). MostDepth only keeps a piece's key
    // (its path of cuts, an int) from running over. How often a saw cuts is the saw's (GillaSawHits: per
    // piece, and its own bite pace), not a global wait here; how many lie about is the gore budget's.
    private const int MostDepth = 12;
    // The most triangles a piece may have to be cut (each cut is on the main thread): fewer on Quest.
    private static int MostTriangles
    {
        get { return Application.platform == RuntimePlatform.Android ? 8000 : 24000; }
    }
    // Never too small (the user, 2026-12-01: "there can be tiny pieces just not so tiny"): a piece under
    // LeastToCut (its longest side, m) isn't cut, and a cut that would leave a side thinner than LeastSide
    // (m, along the blade's normal) isn't made.
    public const float LeastToCut = 0.08f;
    public const float LeastSide = 0.03f;
    public static float LastOpen;
    public static float WorstOpen;
    private static int lastCutFrame = -10;
    private static int counted;
    private static int countedAt = -1;
    private static int hereIds = 1;

    public static int Made { get; private set; }

    public static int SlicesOut
    {
        get { return GillaPieceId.Out; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Made = 0;
        LastRefused = "";
        LastOpen = 0f;
        WorstOpen = 0f;
        lastCutFrame = -10;
        counted = 0;
        countedAt = -1;
        hereIds = 1;
    }

    // Marks a piece as this one (its key, the body it's from).
    public static void Name(GameObject piece, PieceKey key, GillaCorpse body)
    {
        if (piece == null)
        {
            return;
        }
        GillaPieceId id = piece.GetComponent<GillaPieceId>();
        if (id == null)
        {
            id = piece.AddComponent<GillaPieceId>();
        }
        // A key's one piece: an older piece still about with it (the same part off the same ape a
        // life ago) is this headset's own from now on, so the new one's the one everyone means.
        if (key.kind != PieceKey.Here && key.Valid)
        {
            foreach (GillaPieceId other in GillaPieceId.All)
            {
                if (other != null && other != id && other.key.Equals(key))
                {
                    float born = other.bornAt;
                    other.Set(new PieceKey(PieceKey.Here, hereIds++, 0, 0), other.body);
                    other.bornAt = born;
                }
            }
        }
        id.Set(key, body);
    }

    public static GillaPieceId Find(PieceKey key)
    {
        foreach (GillaPieceId p in GillaPieceId.All)
        {
            if (p != null && p.key.Equals(key))
            {
                return p;
            }
        }
        return null;
    }

    public static GillaPieceId NearestFree(Vector3 at, float reach, ICollection<GillaPieceId> away = null)
    {
        GillaPieceId best = null;
        float bestD = reach * reach;
        foreach (GillaPieceId p in GillaPieceId.All)
        {
            if (p == null || p.Held || (away != null && away.Contains(p)))
            {
                continue;
            }
            Vector3 c = p.Bounds.ClosestPoint(at);
            float d = (c - at).sqrMagnitude;
            if (d <= bestD)
            {
                bestD = d;
                best = p;
            }
        }
        return best;
    }

    // Held in a player's hand (by: their player id; pos/rot the piece's in the hand's space).
    public static void HoldIt(Fusion.PlayerRef by, bool right, PieceKey key, Vector3 pos, Quaternion rot)
    {
        GillaPieceId p = Find(key);
        if (p == null)
        {
            return;
        }
        GillaPieceId had = HeldIn(by.PlayerId, right);
        if (had != null && had != p)
        {
            had.Drop();
        }
        p.Hold(by.PlayerId, right, pos, rot);
    }

    public static void LetGo(Fusion.PlayerRef by, bool right, Vector3 at, Quaternion rot, Vector3 velocity, Vector3 spin)
    {
        GillaPieceId p = HeldIn(by.PlayerId, right);
        if (p != null)
        {
            Free(p, at, rot, velocity, spin);
        }
    }

    public static GillaPieceId HeldIn(int by, bool right)
    {
        foreach (GillaPieceId p in GillaPieceId.All)
        {
            if (p != null && p.Held && p.HeldIn.by == by && p.HeldIn.right == right)
            {
                return p;
            }
        }
        return null;
    }

    private static void Free(GillaPieceId p, Vector3 at, Quaternion rot, Vector3 velocity, Vector3 spin)
    {
        p.Drop();
        p.transform.SetPositionAndRotation(at, rot);
        Rigidbody rb = p.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.position = at;
            rb.rotation = rot;
            rb.linearVelocity = velocity;
            rb.angularVelocity = spin;
        }
    }

    internal static Transform HandOf(int by, bool right)
    {
        NetworkApe local = NetworkApe.Local;
        if (local != null && local.Object != null && local.Object.IsValid && local.Object.InputAuthority.PlayerId == by)
        {
            GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
            if (gt != null)
            {
                return right ? gt.rightHandFollower : gt.leftHandFollower;
            }
        }
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a != null && a.Object != null && a.Object.IsValid && a.Object.InputAuthority.PlayerId == by)
            {
                return right ? a.rightHand : a.leftHand;
            }
        }
        return null;
    }

    // A body gone: its pieces with it.
    public static void GoneWith(GillaCorpse body)
    {
        if (body == null)
        {
            return;
        }
        for (int i = GillaPieceId.All.Count - 1; i >= 0; i--)
        {
            GillaPieceId p = GillaPieceId.All[i];
            if (p != null && p.body == body)
            {
                UnityEngine.Object.Destroy(p.gameObject);
            }
        }
    }

    // Whether this piece may be cut now.
    public static bool Ready(GillaPieceId p)
    {
        if (p == null || (!Sliceable(p) && !Jointed(p)))
        {
            return false;
        }
        if (Time.frameCount - lastCutFrame < FramesApart)
        {
            LastRefused = "a cut this frame";
            return false;
        }
        return true;
    }

    private static bool Sliceable(GillaPieceId p)
    {
        if (p == null || !p.isActiveAndEnabled)
        {
            return false;
        }
        if (p.key.Depth >= MostDepth)
        {
            LastRefused = "cut enough";
            return false;
        }
        if (p.GetComponentInChildren<Joint>() != null || p.GetComponentInParent<TornArm>() != null || p.GetComponentInChildren<TornArm>() != null)
        {
            LastRefused = "jointed";
            return false;
        }
        if (p.GetComponentsInChildren<Rigidbody>().Length > 1)
        {
            LastRefused = "several bodies";
            return false;
        }
        if (p.GetComponentInChildren<Renderer>() == null)
        {
            LastRefused = "nothing drawn";
            return false;
        }
        Vector3 size = p.Bounds.size;
        if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < LeastToCut)
        {
            LastRefused = "too small";
            return false;
        }
        return true;
    }

    // What's within reach of a blade or a fist this frame (kept, not made again every frame).
    private static readonly Collider[] near = new Collider[128];

    // The pieces within reach of the segment back-tip: those already named, and loose torn pieces
    // (named here, as this headset's own, the first time they're touched). all: held ones too.
    // halves: given, the bodies' halves within reach too (a saw slices them as pieces: GillaCorpse.LoosenHalf).
    public static void Touching(Vector3 back, Vector3 tip, float reach, List<GillaPieceId> found, bool all, Vector3? back0 = null, Vector3? tip0 = null, List<GillaCorpse> halves = null)
    {
        if (found == null)
        {
            return;
        }
        if (countedAt != Time.frameCount)
        {
            countedAt = Time.frameCount;
            counted = 0;
        }
        int n = Physics.OverlapCapsuleNonAlloc(back, tip, reach, near, ~0, QueryTriggerInteraction.Ignore);
        for (int k = 0; k < n; k++)
        {
            Collider c = near[k];
            near[k] = null;
            if (c == null)
            {
                continue;
            }
            GillaPieceId p = c.GetComponentInParent<GillaPieceId>();
            if (p == null)
            {
                TornPiece torn = c.GetComponentInParent<TornPiece>();
                if (torn == null || torn.GetComponent<Rigidbody>() == null)
                {
                    if (halves != null)
                    {
                        GillaCorpse body = c.GetComponentInParent<GillaCorpse>();
                        if (body != null && body.SlicedAsPiece && !halves.Contains(body))
                        {
                            halves.Add(body);
                        }
                    }
                    continue;
                }
                Name(torn.gameObject, new PieceKey(PieceKey.Here, hereIds++, 0, 0), null);
                p = torn.GetComponent<GillaPieceId>();
                p.bornAt = Time.time - 10f;   // it's no new piece: cut at once
            }
            if (p == null || found.Contains(p) || (!all && p.Held))
            {
                continue;
            }
            found.Add(p);
            counted++;
        }
    }

    // Cuts the piece along the plane through point square to normal (world). The plane in the
    // piece's own frame (frame 0: its root) is given back, for others to make the same cut.
    public static bool Slice(GillaPieceId piece, Vector3 point, Vector3 normal, out byte frame, out Vector3 localPoint, out Vector3 localNormal)
    {
        frame = 0;
        localPoint = Vector3.zero;
        localNormal = Vector3.up;
        if (piece == null || normal.sqrMagnitude < 1e-8f)
        {
            return false;
        }
        if (!Ready(piece))
        {
            return false;
        }
        // jointed (a torn arm): made one whole piece first, everywhere alike (Apply does the same)
        piece = MadeWhole(piece);
        if (piece == null)
        {
            return false;
        }
        Transform root = FrameOf(piece, point, out frame);
        localPoint = root.InverseTransformPoint(point);
        localNormal = root.InverseTransformDirection(normal).normalized;
        return Cut(piece, point, normal.normalized);
    }

    // Another headset's cut, on this one's copy of the piece: by its key, or the nearest free piece
    // within most of near.
    public static bool Apply(PieceKey key, byte frame, Vector3 localPoint, Vector3 localNormal, Vector3 near, float most)
    {
        GillaPieceId p = Find(key);
        if (p == null && key.kind == PieceKey.Body && (key.part == GillaCorpse.HalfPart || GillaChunks.IsPartKey(key.part)))
        {
            // a body's half, not loose pieces here yet: made them as the saw's headset made them (a part each),
            // and the one cut is the part the key names
            GillaCorpse half = GillaCorpse.Find(key.id);
            if (half != null && half.SlicedAsPiece)
            {
                GillaCorpse.LoosenHalf(half);
                p = Find(key);
                if (p == null)
                {
                    return false;   // the half's still a body here (held): not some other piece near it cut instead
                }
            }
        }
        if (p == null)
        {
            p = NearestFree(near, most);
        }
        p = MadeWhole(p);
        if (p == null || !Sliceable(p))
        {
            return false;
        }
        Transform root = frame == 0 ? p.transform : FrameOf(p, near, out byte _);
        Vector3 point = root.TransformPoint(localPoint);
        Vector3 normal = root.TransformDirection(localNormal);
        return Cut(p, point, normal.normalized);
    }

    private static Transform FrameOf(GillaPieceId piece, Vector3 point, out byte frame)
    {
        frame = 0;
        return piece.transform;
    }

    private static Transform Bone(GillaPieceId piece, string name)
    {
        foreach (Transform t in piece.GetComponentsInChildren<Transform>(true))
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
        return piece.Bounds.center;
    }

    private static bool Cut(GillaPieceId piece, Vector3 point, Vector3 normal)
    {
        return CutInTwo(piece, point, normal, out GameObject _, out GameObject _);
    }

    // Whether a piece is one GillaSlice can cut (whole, one body, drawn, not too small), now or later.
    public static bool Cuttable(GillaPieceId p)
    {
        return Sliceable(p);
    }

    // In several jointed bodies (a torn arm), so made whole before it's cut.
    private static bool Jointed(GillaPieceId p)
    {
        if (p == null || !p.isActiveAndEnabled || p.key.Depth >= MostDepth)
        {
            return false;
        }
        return p.GetComponentInChildren<Joint>() != null || p.GetComponentInParent<TornArm>() != null || p.GetComponentInChildren<TornArm>() != null
            || p.GetComponentsInChildren<Rigidbody>().Length > 1;
    }

    // The piece as one whole, single-bodied piece a cut can be made in: itself when it is one; a jointed one
    // (a torn arm) baked as it's posed into one (GillaChunks.Flatten), with its key, its body, its blood and
    // how it was going, the jointed one gone. Null when it can't be.
    public static GillaPieceId MadeWhole(GillaPieceId piece)
    {
        if (piece == null || !Jointed(piece))
        {
            return piece;
        }
        TornArm arm = piece.GetComponentInParent<TornArm>();
        GameObject was = arm != null ? arm.gameObject : piece.gameObject;
        if (piece.Held)
        {
            LastRefused = "jointed, in a hand";
            return null;
        }
        Rigidbody wasRb = piece.GetComponentInChildren<Rigidbody>();
        Vector3 going = wasRb != null ? wasRb.linearVelocity : Vector3.zero;
        Vector3 spin = wasRb != null ? wasRb.angularVelocity : Vector3.zero;
        GillaPieceId flat = GillaChunks.Flatten(was, was.name, piece.blood);
        if (flat == null)
        {
            LastRefused = "jointed, nothing to make whole";
            return null;
        }
        PieceKey key = piece.key;
        GillaCorpse body = piece.body;
        Material blood = piece.blood;
        TornPiece source = piece.GetComponentInParent<TornPiece>();
        TornPiece made = flat.GetComponent<TornPiece>();
        if (source != null && made != null)
        {
            made.dropSounds = source.dropSounds;
            made.hardHitSpeed = source.hardHitSpeed;
            made.minSpeed = source.minSpeed;
        }
        // the jointed one's meshes go with the whole one (it shares them): not destroyed with the jointed one
        GillaChunks.HandOver(was, flat);
        if (body != null && key.kind == PieceKey.Body && key.path == 0 && key.part >= 1 && key.part <= 3)
        {
            body.Sliced(key.part);   // not the body's part any more
        }
        was.SetActive(false);
        UnityEngine.Object.Destroy(was);
        Name(flat.gameObject, key, body);
        flat.blood = blood;
        flat.bornAt = Time.time - 10f;
        Rigidbody rb = flat.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.mass = 3f;
            rb.isKinematic = false;
            rb.linearVelocity = going;
            rb.angularVelocity = spin;
        }
        return flat;
    }

    // Cuts the piece in two along the plane (world) now, whatever the saws' pace: the halves (either may be
    // null), the piece itself gone at the frame's end. False when it isn't cut (LastRefused says why).
    public static bool CutInTwo(GillaPieceId piece, Vector3 point, Vector3 normal, out GameObject a, out GameObject b)
    {
        a = null;
        b = null;
        if (piece == null || normal.sqrMagnitude < 1e-8f || !Sliceable(piece))
        {
            return false;
        }
        normal = normal.normalized;
        // too big to cut here: said before its meshes are baked and read (a saw held in one tries each frame)
        if (Triangles(piece) > MostTriangles)
        {
            LastRefused = "too many triangles";
            return false;
        }
        float started = Time.realtimeSinceStartup;
        Transform root = piece.transform;
        Vector3 p = root.InverseTransformPoint(point);
        Vector3 n = root.InverseTransformDirection(normal).normalized;
        List<Source> sources = Read(piece, root, out int triangles);
        if (sources.Count == 0 || triangles > MostTriangles)
        {
            LastRefused = sources.Count == 0 ? "no meshes" : "too many triangles";
            return false;
        }
        if (!Across(piece, sources, p, n))
        {
            LastRefused = "the plane misses it";
            return false;
        }
        lastCutFrame = Time.frameCount;
        List<Side> plus = new List<Side>();
        List<Side> minus = new List<Side>();
        List<(Vector3 a, Vector3 b)> segments = new List<(Vector3, Vector3)>();
        foreach (Source s in sources)
        {
            Split(s, p, n, segments, out Side front, out Side backSide);
            plus.Add(front);
            minus.Add(backSide);
        }
        List<Vector3> capAt;
        List<int> capTris;
        List<Vector2> capLip;
        Cap(segments, p, n, out capAt, out capTris, out capLip);
        Rigidbody rb = piece.GetComponent<Rigidbody>();
        float mass = rb != null ? rb.mass : 1f;
        Vector3 going = rb != null ? rb.linearVelocity : Vector3.zero;
        Vector3 spin = rb != null ? rb.angularVelocity : Vector3.zero;
        Bounds whole = Whole(sources);
        float volume = Mathf.Max(WholeVolume(plus, whole) + WholeVolume(minus, whole), 1e-6f);
        if (fleshFrom == null)
        {
            fleshFrom = Resources.Load<GillaGoreAssets>("GillaGore");   // loaded once, not each cut
        }
        GillaGoreAssets gore = fleshFrom;
        TornPiece source = piece.GetComponent<TornPiece>();
        a = Build(piece, piece.key.Child(0), root, sources, plus, capAt, capTris, capLip, -n, n, gore, source, piece.body, mass * WholeVolume(plus, whole) / volume, going + root.TransformDirection(n) * 0.6f, spin);
        b = Build(piece, piece.key.Child(1), root, sources, minus, capAt, capTris, capLip, n, n, gore, source, piece.body, mass * WholeVolume(minus, whole) / volume, going - root.TransformDirection(n) * 0.6f, spin);
        if (a == null && b == null)
        {
            LastRefused = "nothing either side";
            return false;
        }
        Made++;
        // a body's own part (off it, path 0) cut: not the body's part any more
        if (piece.body != null && piece.key.kind == PieceKey.Body && piece.key.path == 0 && piece.key.part >= 1 && piece.key.part <= 3)
        {
            piece.body.Sliced(piece.key.part);
        }
        // gone now, not only at the frame's end: its key no longer finds it (Find), and nothing cuts it again
        // this frame (it was, by the saw's own RPC: two of each half)
        piece.enabled = false;
        UnityEngine.Object.Destroy(piece.gameObject);
        LastOpen = (Time.realtimeSinceStartup - started) * 1000f;
        WorstOpen = Mathf.Max(WorstOpen, LastOpen);
        return true;
    }

    // Whether the plane passes through the piece's meshes with at least LeastSide of it each side (no
    // slivers). p and n are in the piece's own (root) space.
    private static bool Across(GillaPieceId piece, List<Source> sources, Vector3 p, Vector3 n)
    {
        float most = 0f;
        float least = 0f;
        foreach (Source s in sources)
        {
            foreach (Vector3 v in s.at)
            {
                float d = Vector3.Dot(v - p, n);
                if (d > most) most = d;
                if (d < least) least = d;
            }
        }
        float metres = piece != null ? piece.transform.TransformVector(n).magnitude : 1f;   // the root's units to metres
        float side = LeastSide / Mathf.Max(metres, 1e-6f);
        if (most > 1e-4f && least < -1e-4f && (most < side || -least < side))
        {
            LastRefused = "it'd leave a sliver";
            return false;
        }
        return most > 1e-4f && least < -1e-4f;
    }

    // How many triangles the piece draws (its meshes' own counts: nothing baked or read).
    private static readonly List<Renderer> countOf = new List<Renderer>();

    private static int Triangles(GillaPieceId piece)
    {
        int n = 0;
        countOf.Clear();
        piece.GetComponentsInChildren(false, countOf);
        for (int i = 0; i < countOf.Count; i++)
        {
            Renderer r = countOf[i];
            Mesh mesh = null;
            if (r is SkinnedMeshRenderer smr)
            {
                mesh = smr.sharedMesh;
            }
            else if (r is MeshRenderer)
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                mesh = f != null ? f.sharedMesh : null;
            }
            if (mesh == null)
            {
                continue;
            }
            for (int sm = 0; sm < mesh.subMeshCount; sm++)
            {
                n += (int)(mesh.GetIndexCount(sm) / 3);
            }
        }
        countOf.Clear();
        return n;
    }

    // The piece's meshes, as they're posed now, in the root's space.
    private static List<Source> Read(GillaPieceId piece, Transform root, out int triangles)
    {
        triangles = 0;
        List<Source> made = new List<Source>();
        Matrix4x4 toRoot = root.worldToLocalMatrix;
        foreach (Renderer r in piece.GetComponentsInChildren<Renderer>())
        {
            Mesh mesh = null;
            bool baked = false;
            Matrix4x4 m;
            if (r is SkinnedMeshRenderer smr)
            {
                if (smr.sharedMesh == null)
                {
                    continue;
                }
                mesh = new Mesh();
                // baked as it's drawn, its size and all (useScale false: the skin's scale is in the vertices,
                // so it's placed by its position and turn alone). Baked with true it came out in the skin's
                // unscaled space, put down at scale 1: an ape's (Gilla is 1.8 under the ape) 0.56 of its
                // size, pulled toward its feet: the saw's pieces shrank and jumped as they were cut
                smr.BakeMesh(mesh, false);
                baked = true;
                m = toRoot * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            }
            else if (r is MeshRenderer)
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null)
                {
                    continue;
                }
                mesh = f.sharedMesh;
                m = toRoot * r.transform.localToWorldMatrix;
            }
            else
            {
                continue;
            }
            if (!mesh.isReadable)
            {
                if (baked)
                {
                    UnityEngine.Object.Destroy(mesh);
                }
                continue;
            }
            Source s = new Source();
            s.name = r.name;
            s.shadows = r.shadowCastingMode != ShadowCastingMode.Off;
            Vector3[] vs = mesh.vertices;
            Vector3[] ns = mesh.normals;
            Vector2[] uv = mesh.uv;
            Color[] cs = mesh.colors;
            Matrix4x4 nm = m.inverse.transpose;
            for (int i = 0; i < vs.Length; i++)
            {
                s.at.Add(m.MultiplyPoint3x4(vs[i]));
                s.normals.Add(ns.Length == vs.Length ? nm.MultiplyVector(ns[i]).normalized : Vector3.up);
                s.uvs.Add(uv.Length == vs.Length ? uv[i] : Vector2.zero);
                s.colors.Add(cs.Length == vs.Length ? cs[i] : Color.white);
            }
            Material[] mats = r.sharedMaterials;
            for (int sm = 0; sm < mesh.subMeshCount; sm++)
            {
                int[] t = mesh.GetTriangles(sm);
                triangles += t.Length / 3;
                s.tris.Add(t);
                // a submesh with no material of its own (a cut's hidden flesh cap past the renderer's list) or an
                // empty slot is flesh, never the last material again or nothing (pink)
                Material slot = sm < mats.Length ? mats[sm] : null;
                s.materials.Add(slot != null ? slot : FleshLook());
            }
            Bounds b = new Bounds(s.at.Count > 0 ? s.at[0] : Vector3.zero, Vector3.zero);
            foreach (Vector3 v in s.at)
            {
                b.Encapsulate(v);
            }
            s.bounds = b;
            if (baked)
            {
                UnityEngine.Object.Destroy(mesh);
            }
            made.Add(s);
        }
        return made;
    }

    private static Bounds Whole(List<Source> sources)
    {
        Bounds b = sources[0].bounds;
        foreach (Source s in sources)
        {
            b.Encapsulate(s.bounds);
        }
        return b;
    }

    private static Side NewSide(Source s)
    {
        Side side = new Side();
        for (int i = 0; i < s.tris.Count; i++)
        {
            side.tris.Add(new List<int>());
        }
        return side;
    }

    // A source vertex onto a side (once).
    private static int Take(Side side, Source s, int i)
    {
        if (side.from.TryGetValue(i, out int at))
        {
            return at;
        }
        at = side.Count;
        side.at.Add(s.at[i]);
        side.normals.Add(s.normals[i]);
        side.uvs.Add(s.uvs[i]);
        side.colors.Add(s.colors[i]);
        side.from[i] = at;
        return at;
    }

    // The point where edge i-j meets the plane (t along it), onto a side (once per edge).
    private static int OnEdge(Side side, Source s, int i, int j, float t)
    {
        long key = i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i;
        if (side.onEdge.TryGetValue(key, out int at))
        {
            return at;
        }
        if (i > j)
        {
            int k = i;
            i = j;
            j = k;
            t = 1f - t;
        }
        at = side.Count;
        side.at.Add(Vector3.Lerp(s.at[i], s.at[j], t));
        side.normals.Add(Vector3.Lerp(s.normals[i], s.normals[j], t).normalized);
        side.uvs.Add(Vector2.Lerp(s.uvs[i], s.uvs[j], t));
        side.colors.Add(Color.Lerp(s.colors[i], s.colors[j], t));
        side.onEdge[key] = at;
        return at;
    }

    // Each triangle onto the side it's on, or clipped into both; the cut's segments gathered.
    private static void Split(Source s, Vector3 p, Vector3 n, List<(Vector3, Vector3)> segments, out Side front, out Side back)
    {
        front = NewSide(s);
        back = NewSide(s);
        float[] d = new float[s.at.Count];
        for (int i = 0; i < d.Length; i++)
        {
            d[i] = Vector3.Dot(s.at[i] - p, n);
        }
        for (int sm = 0; sm < s.tris.Count; sm++)
        {
            int[] t = s.tris[sm];
            for (int k = 0; k + 2 < t.Length; k += 3)
            {
                int a = t[k];
                int b = t[k + 1];
                int c = t[k + 2];
                bool fa = d[a] >= 0f;
                bool fb = d[b] >= 0f;
                bool fc = d[c] >= 0f;
                if (fa && fb && fc)
                {
                    front.tris[sm].Add(Take(front, s, a));
                    front.tris[sm].Add(Take(front, s, b));
                    front.tris[sm].Add(Take(front, s, c));
                    continue;
                }
                if (!fa && !fb && !fc)
                {
                    back.tris[sm].Add(Take(back, s, a));
                    back.tris[sm].Add(Take(back, s, b));
                    back.tris[sm].Add(Take(back, s, c));
                    continue;
                }
                // Rotate so the odd one out is first.
                int o, x, y;
                bool oddFront;
                if (fa != fb && fa != fc)
                {
                    o = a; x = b; y = c; oddFront = fa;
                }
                else if (fb != fa && fb != fc)
                {
                    o = b; x = c; y = a; oddFront = fb;
                }
                else
                {
                    o = c; x = a; y = b; oddFront = fc;
                }
                float tx = d[o] / (d[o] - d[x]);
                float ty = d[o] / (d[o] - d[y]);
                Side lone = oddFront ? front : back;
                Side pair = oddFront ? back : front;
                int lo = Take(lone, s, o);
                int lx = OnEdge(lone, s, o, x, tx);
                int ly = OnEdge(lone, s, o, y, ty);
                lone.tris[sm].Add(lo);
                lone.tris[sm].Add(lx);
                lone.tris[sm].Add(ly);
                int px = Take(pair, s, x);
                int py = Take(pair, s, y);
                int qx = OnEdge(pair, s, o, x, tx);
                int qy = OnEdge(pair, s, o, y, ty);
                pair.tris[sm].Add(qx);
                pair.tris[sm].Add(px);
                pair.tris[sm].Add(py);
                pair.tris[sm].Add(qx);
                pair.tris[sm].Add(py);
                pair.tris[sm].Add(qy);
                segments.Add((Vector3.Lerp(s.at[o], s.at[x], tx), Vector3.Lerp(s.at[o], s.at[y], ty)));
            }
        }
        s.cut = true;
    }

    // The cut's face: its segments joined into loops on the plane, each ear-clipped. capAt the
    // points (root space), capTris the triangles, capLip each point's place on the plane (UVs).
    private static void Cap(List<(Vector3 a, Vector3 b)> segments, Vector3 p, Vector3 n, out List<Vector3> capAt, out List<int> capTris, out List<Vector2> capLip)
    {
        capAt = new List<Vector3>();
        capTris = new List<int>();
        capLip = new List<Vector2>();
        if (segments.Count < 3)
        {
            return;
        }
        Vector3 u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 w = Vector3.Cross(n, u);
        const float q = 2000f;
        Dictionary<long, int> points = new Dictionary<long, int>();
        List<Vector3> at = new List<Vector3>();

        int PointOf(Vector3 v)
        {
            long key = ((long)Mathf.RoundToInt(Vector3.Dot(v - p, u) * q) << 32) ^ (uint)Mathf.RoundToInt(Vector3.Dot(v - p, w) * q);
            if (points.TryGetValue(key, out int i))
            {
                return i;
            }
            i = at.Count;
            at.Add(v);
            points[key] = i;
            return i;
        }

        Dictionary<int, List<int>> next = new Dictionary<int, List<int>>();
        HashSet<long> used = new HashSet<long>();

        void Link(int a, int b)
        {
            if (!next.TryGetValue(a, out List<int> l))
            {
                l = new List<int>();
                next[a] = l;
            }
            l.Add(b);
        }

        long Edge(int a, int b)
        {
            return a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
        }

        foreach (var s in segments)
        {
            int a = PointOf(s.a);
            int b = PointOf(s.b);
            if (a == b)
            {
                continue;
            }
            Link(a, b);
            Link(b, a);
        }
        List<List<int>> rings = new List<List<int>>();
        foreach (int start in new List<int>(next.Keys))
        {
            foreach (int first in next[start])
            {
                if (used.Contains(Edge(start, first)))
                {
                    continue;
                }
                List<int> ring = new List<int> { start };
                used.Add(Edge(start, first));
                int prev = start;
                int cur = first;
                int guard = 0;
                while (cur != start && guard++ < 10000)
                {
                    ring.Add(cur);
                    int go = -1;
                    foreach (int cand in next[cur])
                    {
                        if (cand != prev && !used.Contains(Edge(cur, cand)))
                        {
                            go = cand;
                            break;
                        }
                    }
                    if (go < 0)
                    {
                        break;
                    }
                    used.Add(Edge(cur, go));
                    prev = cur;
                    cur = go;
                }
                if (ring.Count >= 3)
                {
                    rings.Add(ring);
                }
            }
        }
        foreach (List<int> ring in rings)
        {
            List<Vector2> flat = new List<Vector2>(ring.Count);
            foreach (int i in ring)
            {
                Vector3 d = at[i] - p;
                flat.Add(new Vector2(Vector3.Dot(d, u), Vector3.Dot(d, w)));
            }
            if (Mathf.Abs(Area(flat)) < 1e-8f)
            {
                continue;
            }
            List<int> tri = EarClip(flat);
            int baseAt = capAt.Count;
            for (int k = 0; k < ring.Count; k++)
            {
                capAt.Add(at[ring[k]]);
                capLip.Add(flat[k] * 6f);
            }
            foreach (int t in tri)
            {
                capTris.Add(baseAt + t);
            }
        }
    }

    private static float Area(List<Vector2> poly)
    {
        float a = 0f;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            a += poly[j].x * poly[i].y - poly[i].x * poly[j].y;
        }
        return a * 0.5f;
    }

    private static bool Within(Vector2 q, List<Vector2> poly)
    {
        bool odd = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            if ((poly[i].y > q.y) != (poly[j].y > q.y) && q.x < (poly[j].x - poly[i].x) * (q.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
            {
                odd = !odd;
            }
        }
        return odd;
    }

    // Triangles over a simple polygon (indices into it), by clipping its ears.
    private static List<int> EarClip(List<Vector2> poly)
    {
        List<int> result = new List<int>();
        List<int> left = new List<int>();
        bool ccw = Area(poly) > 0f;
        for (int i = 0; i < poly.Count; i++)
        {
            left.Add(ccw ? i : poly.Count - 1 - i);
        }
        int guard = 0;
        while (left.Count > 3 && guard++ < poly.Count * poly.Count + 8)
        {
            bool clipped = false;
            for (int k = 0; k < left.Count; k++)
            {
                int ia = left[(k + left.Count - 1) % left.Count];
                int ib = left[k];
                int ic = left[(k + 1) % left.Count];
                Vector2 a = poly[ia];
                Vector2 b = poly[ib];
                Vector2 c = poly[ic];
                float turn = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                if (turn <= 1e-12f)
                {
                    continue;
                }
                bool ear = true;
                foreach (int o in left)
                {
                    if (o == ia || o == ib || o == ic)
                    {
                        continue;
                    }
                    if (InTriangle(poly[o], a, b, c))
                    {
                        ear = false;
                        break;
                    }
                }
                if (!ear)
                {
                    continue;
                }
                result.Add(ia);
                result.Add(ib);
                result.Add(ic);
                left.RemoveAt(k);
                clipped = true;
                break;
            }
            if (!clipped)
            {
                // Not simple (crossing itself): fan what's left.
                for (int k = 1; k + 1 < left.Count; k++)
                {
                    result.Add(left[0]);
                    result.Add(left[k]);
                    result.Add(left[k + 1]);
                }
                left.Clear();
            }
        }
        if (left.Count == 3)
        {
            result.Add(left[0]);
            result.Add(left[1]);
            result.Add(left[2]);
        }
        return result;
    }

    private static bool InTriangle(Vector2 q, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = (q.x - b.x) * (a.y - b.y) - (a.x - b.x) * (q.y - b.y);
        float d2 = (q.x - c.x) * (b.y - c.y) - (b.x - c.x) * (q.y - c.y);
        float d3 = (q.x - a.x) * (c.y - a.y) - (c.x - a.x) * (q.y - a.y);
        bool neg = d1 < 0f || d2 < 0f || d3 < 0f;
        bool pos = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(neg && pos);
    }

    // One side made a piece: its meshes in one (a submesh a material, the cap last, facing `faces`),
    // a body, a hull, the source's thuds; named as the half it is.
    private static GameObject Build(GillaPieceId was, PieceKey key, Transform root, List<Source> sources, List<Side> parts, List<Vector3> capAt, List<int> capTris, List<Vector2> capLip, Vector3 faces, Vector3 nL, GillaGoreAssets gore, TornPiece source, GillaCorpse body, float mass, Vector3 going, Vector3 spin)
    {
        List<Vector3> vs = new List<Vector3>();
        List<Vector3> ns = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<Color> cs = new List<Color>();
        List<List<int>> subs = new List<List<int>>();
        List<Material> mats = new List<Material>();
        bool shadows = false;
        for (int si = 0; si < parts.Count; si++)
        {
            Side side = parts[si];
            if (side.Count == 0)
            {
                continue;
            }
            int baseAt = vs.Count;
            vs.AddRange(side.at);
            ns.AddRange(side.normals);
            uv.AddRange(side.uvs);
            cs.AddRange(side.colors);
            shadows |= sources[si].shadows;
            for (int sm = 0; sm < side.tris.Count; sm++)
            {
                if (side.tris[sm].Count == 0)
                {
                    continue;
                }
                List<int> t = new List<int>(side.tris[sm].Count);
                foreach (int i in side.tris[sm])
                {
                    t.Add(baseAt + i);
                }
                Material m = sources[si].materials[sm];
                int at = mats.IndexOf(m);
                if (at < 0)
                {
                    mats.Add(m);
                    subs.Add(t);
                }
                else
                {
                    subs[at].AddRange(t);
                }
            }
        }
        if (vs.Count < 3 || subs.Count == 0)
        {
            return null;
        }
        // The cap, facing out of this side.
        if (capTris.Count >= 3)
        {
            int baseAt = vs.Count;
            for (int i = 0; i < capAt.Count; i++)
            {
                vs.Add(capAt[i]);
                ns.Add(faces);
                uv.Add(capLip[i]);
                cs.Add(Color.white);
            }
            List<int> t = new List<int>(capTris.Count);
            for (int k = 0; k + 2 < capTris.Count; k += 3)
            {
                int a = baseAt + capTris[k];
                int b = baseAt + capTris[k + 1];
                int c = baseAt + capTris[k + 2];
                Vector3 nn = Vector3.Cross(vs[b] - vs[a], vs[c] - vs[a]);
                if (Vector3.Dot(nn, faces) >= 0f)
                {
                    t.Add(a);
                    t.Add(b);
                    t.Add(c);
                }
                else
                {
                    t.Add(a);
                    t.Add(c);
                    t.Add(b);
                }
            }
            mats.Add(FleshLook());
            subs.Add(t);
        }
        Mesh mesh = new Mesh();
        mesh.name = "GillaSlice";
        if (vs.Count > 65000)
        {
            mesh.indexFormat = IndexFormat.UInt32;
        }
        mesh.SetVertices(vs);
        mesh.SetNormals(ns);
        mesh.SetUVs(0, uv);
        mesh.SetColors(cs);
        mesh.subMeshCount = subs.Count;
        for (int i = 0; i < subs.Count; i++)
        {
            mesh.SetTriangles(subs[i], i);
        }
        mesh.RecalculateBounds();
        GameObject go = new GameObject((was != null ? was.name : "Piece") + (key.path % 2 == 1 ? "+" : "-"));
        go.layer = was != null ? was.gameObject.layer : 0;
        go.transform.SetPositionAndRotation(root.position, root.rotation);
        go.transform.localScale = root.lossyScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = mats.ToArray();
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        // A box round it, not a convex hull of the mesh: cooking a hull of thousands of triangles on the main
        // thread, two pieces a cut, was the hitch when a saw sliced what it had just cut off.
        BoxCollider hull = go.AddComponent<BoxCollider>();
        hull.center = mesh.bounds.center;
        hull.size = Vector3.Max(mesh.bounds.size * 0.9f, Vector3.one * 0.02f);
        Rigidbody rb = go.AddComponent<Rigidbody>();
        rb.mass = Mathf.Max(mass, 0.05f);
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        // speculative till the gore budget looks it over (the newest few continuous, the rest discrete)
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.solverIterations = GillaGoreBudget.PieceSolver;
        rb.solverVelocityIterations = GillaGoreBudget.PieceVelocitySolver;
        rb.linearVelocity = going;
        rb.angularVelocity = spin;
        go.AddComponent<GillaSliceMade>().mesh = mesh;
        TornPiece tp = go.AddComponent<TornPiece>();
        // its own copies of the materials: the piece it was cut from owned the ones it drew with, and destroyed
        // them as it went (just after this cut), leaving the halves magenta
        r.sharedMaterials = tp.Own(r.sharedMaterials);
        if (source != null)
        {
            tp.dropSounds = source.dropSounds;
            tp.hardHitSpeed = source.hardHitSpeed;
            tp.minSpeed = source.minSpeed;
            tp.life = source.life;
        }
        // it drips from the cut (the cap's middle; no cap: its own middle)
        if (capAt.Count > 0)
        {
            Vector3 mid = Vector3.zero;
            for (int i = 0; i < capAt.Count; i++)
            {
                mid += capAt[i];
            }
            tp.BleedsFrom(go.transform.TransformPoint(mid / capAt.Count));
        }
        else
        {
            tp.BleedsFrom(r.bounds.center);
        }
        // gone when its life's out (TornPiece: the gore budget's, never longer than GillaGoreBudget.PieceLife),
        // not while it's in someone's hand
        tp.life = Mathf.Max(5f, Mathf.Min(tp.life, GillaGoreBudget.PieceLife));
        GillaPieceId id = go.AddComponent<GillaPieceId>();
        id.made = true;
        id.Set(key, body);
        id.blood = was != null ? was.blood : null;
        if (was != null && was.Held)
        {
            var h = was.HeldIn;
            if (key.path % 2 == 1)
            {
                Transform hand = HandOf(h.by, h.right);
                if (hand != null)
                {
                    id.Hold(h.by, h.right, hand.InverseTransformPoint(go.transform.position), Quaternion.Inverse(hand.rotation) * go.transform.rotation);
                }
            }
        }
        return go;
    }

    // What a cut's flesh (and a slot with no material) is drawn with: the saw's opened flesh, the gore's
    // crater flesh, else the plain particle material: never nothing (pink).
    private static GillaGoreAssets fleshFrom;

    private static Material FleshLook()
    {
        if (Dismemberment.Flesh != null)
        {
            return Dismemberment.Flesh;
        }
        if (fleshFrom == null)
        {
            fleshFrom = Resources.Load<GillaGoreAssets>("GillaGore");
        }
        return GillaParticleMaterial.Or(fleshFrom != null ? fleshFrom.lump : null);
    }

    // The share of the whole a side's points take up (by their bounds' volume).
    private static float WholeVolume(List<Side> parts, Bounds side)
    {
        bool any = false;
        Bounds b = new Bounds();
        foreach (Side s in parts)
        {
            foreach (Vector3 v in s.at)
            {
                if (!any)
                {
                    b = new Bounds(v, Vector3.zero);
                    any = true;
                }
                else
                {
                    b.Encapsulate(v);
                }
            }
        }
        if (!any)
        {
            return 0f;
        }
        Vector3 size = b.size;
        return Mathf.Max(size.x, 0.001f) * Mathf.Max(size.y, 0.001f) * Mathf.Max(size.z, 0.001f);
    }
}

// A sliced piece's own mesh, let go with it.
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
