// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// Updated to the shipped build's layout: Part.sawn / Part.sawPlane (saw cuts), pieceOwner, Shatter
// (a part blown apart rather than torn off), Sawn / Saw (a part cut off by a saw: the piece and the
// cut plane), StumpNow, Off and Flesh.
using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using Random = UnityEngine.Random;

[DefaultExecutionOrder(-200)]
public partial class Dismemberment : MonoBehaviour
{
    [Serializable]
    public class Part
    {
        public ApePart id;
        [Tooltip("The part's own mesh. Empty when this copy has no such part (the first-person body has no head).")]
        public SkinnedMeshRenderer renderer;
        [Tooltip("Where it tears: the neck or shoulder end of the part.")]
        public Transform joint;
        [Tooltip("Points from the body out along the part (shoulder -> elbow, neck -> head).")]
        public Transform jointOut;
        [Tooltip("Bloody cap on the body, hidden until the part is torn.")]
        public GameObject stump;
        [HideInInspector]
        public bool torn;
        [HideInInspector]
        public bool sawn;
        // The saw's cut, in the joint's own space: xyz the plane's normal (pointing out, to the piece),
        // w its distance from the joint along it. Zero when it was torn, not sawn.
        [HideInInspector]
        public Vector4 sawPlane;
        // The bone the cut went through, and the cut's middle in that bone's space.
        [NonSerialized]
        public Transform sawnOn;
        [NonSerialized]
        public Vector3 sawnAt;
        // Blown apart (Shatter): no whole piece came off.
        [NonSerialized]
        public bool burst;
    }

    public Part[] parts;
    [Tooltip("Only one copy of a player should throw the torn piece (the full-body one); the others just hide the part.")]
    public bool spawnPieces = true;
    public Material bloodMaterial;
    public Material fleshMaterial;
    [Tooltip("Torn pieces disappear after this many seconds.")]
    public float pieceLifetime = 45f;
    [Header("Sound")]
    [Tooltip("One is picked at random when a part comes off (played by the copy that sprays, so it never doubles).")]
    public AudioClip[] tearSounds;
    [Range(0, 1)]
    public float tearVolume = 1f;
    [Tooltip("A torn piece landing on the floor.")]
    public AudioClip[] dropSounds;
    [Header("Blood")]
    [Tooltip("How long the stump keeps spurting, seconds.")]
    public float bleedSeconds = 4f;
    [Tooltip("Heartbeat spurts over that time, each weaker than the last.")]
    public int bleedPulses = 6;
    [Tooltip("Droplets in the first gush.")]
    public int gushDroplets = 110;
    // Whose body this is (their PlayerRef's PlayerId), set at runtime by whoever wears it; -1 = nobody's
    // (a dummy, the warm-up ape). The pieces it throws are named for it.
    [HideInInspector]
    public int pieceOwner = -1;

    private readonly HashSet<ApePart> sawnAgain = new HashSet<ApePart>();
    private readonly List<GameObject> pieces = new List<GameObject>();
    private static readonly ProfilerMarker TearMark = new ProfilerMarker("Gilla.Tear");
    private static readonly ProfilerMarker TearPieceMark = new ProfilerMarker("Gilla.Tear.Piece");
    private static readonly ProfilerMarker TearCapsMark = new ProfilerMarker("Gilla.Tear.Caps");
    private static readonly ProfilerMarker TearSoundMark = new ProfilerMarker("Gilla.Tear.Sound");
    private static readonly ProfilerMarker TearBloodMark = new ProfilerMarker("Gilla.Tear.Blood");
    private static readonly ProfilerMarker TearStainsMark = new ProfilerMarker("Gilla.Tear.Stains");
    private static readonly ProfilerMarker TearStrandsMark = new ProfilerMarker("Gilla.Tear.Strands");
    private List<SkinnedMeshRenderer> capped;
    private Material capFlesh;
    private static Material anyFlesh;

    public event Action<ApePart, GameObject> PartTorn;
    public event Action PartsReset;

    // The flesh material the bodies' cut caps draw with (the first one found on any body).
    public static Material Flesh { get { return anyFlesh; } }

    // How many parts are off.
    public int Off
    {
        get
        {
            int n = 0;
            if (parts != null)
            {
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i] != null && parts[i].torn) n++;
                }
            }
            return n;
        }
    }

    private void Awake()
    {
        SetCaps();
    }

    public void SetCaps()
    {
        if (capped == null)
        {
            capped = new List<SkinnedMeshRenderer>();
            SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length; i++)
            {
                SkinnedMeshRenderer s = skins[i];
                if (s.sharedMesh == null) continue;
                Material[] mats = s.sharedMaterials;
                Material last = null;
                if (mats.Length != 0 && s.sharedMesh.subMeshCount == mats.Length)
                    last = mats[mats.Length - 1];
                if (last == null) continue;
                if (last.name.Contains("Flesh"))
                {
                    capped.Add(s);
                    anyFlesh = last;
                    capFlesh = last;
                }
            }
        }
        if (parts == null) return;

        bool anyTorn = false;
        for (int i = 0; i < parts.Length; i++)
            anyTorn = parts[i].torn || anyTorn;

        foreach (SkinnedMeshRenderer s in capped)
        {
            SkinnedMeshRenderer skin = s;
            if (skin == null) continue;
            if (skin.sharedMesh == null) continue;
            bool owned = Array.Exists(parts, p => p.renderer == skin);
            int count = skin.sharedMesh.subMeshCount;
            Material[] mats = skin.sharedMaterials;
            int lastIndex = count - 1;
            bool cap = anyTorn && !owned;
            if (cap == (mats.Length <= lastIndex))
            {
                Material[] arr = new Material[cap ? count : lastIndex];
                Array.Copy(mats, arr, Mathf.Min(mats.Length, arr.Length));
                if (cap)
                    arr[lastIndex] = capFlesh;
                skin.sharedMaterials = arr;
            }
        }
    }

    public static Material[] WithCaps(SkinnedMeshRenderer skin)
    {
        Material[] mats = skin.sharedMaterials;
        int count = skin.sharedMesh != null ? skin.sharedMesh.subMeshCount : 0;
        if (anyFlesh != null)
        {
            int len = mats.Length;
            if (count - 1 == len)
            {
                Material[] arr = new Material[count];
                mats.CopyTo(arr, 0);
                arr[len] = anyFlesh;
                mats = arr;
            }
        }
        return mats;
    }

    public bool IsTorn(ApePart id)
    {
        Part p = Find(id);
        return p != null && p.torn;
    }

    // Whether the part came off to a saw (not torn or blown off).
    public bool IsSawn(ApePart id)
    {
        Part p = Find(id);
        return p != null && p.torn && p.sawn;
    }

    // Whether the part, already sawn off, has been sawn again (its stump cut shorter).
    public bool SawnAgain(ApePart id)
    {
        return sawnAgain.Contains(id);
    }

    public void Tear(ApePart id, Vector3 impulse)
    {
        Tear(id, impulse, 7f, false, Vector3.zero, 0);
    }

    // spin: how fast the piece tumbles (rad/s, about a random axis).
    public void Tear(ApePart id, Vector3 impulse, float spin)
    {
        Tear(id, impulse, spin, false, Vector3.zero, 0);
    }

    // Blown apart (a blast, a burst): the part doesn't come off whole, it goes into gore from `from`,
    // pushed by `push`. seed keeps every copy's chunks the same.
    public void Shatter(ApePart id, Vector3 from, Vector3 push, int seed)
    {
        Tear(id, push, 12f, true, from, seed);
    }

    private void Tear(ApePart id, Vector3 impulse, float spin, bool burst, Vector3 from, int seed)
    {
        TearMark.Begin();
        try
        {
            Part p = Find(id);
            if (p == null || p.torn) return;
            p.torn = true;
            p.burst = burst;
            bool tearing = !burst && GillaPull.Tearing(this, id);
            GameObject piece = null;
            TearPieceMark.Begin();
            if (p.renderer != null)
            {
                if (spawnPieces && p.renderer.enabled && !burst)
                    piece = SpawnPiece(p, impulse, spin);
                p.renderer.enabled = false;
            }
            TearPieceMark.End();
            if (p.stump != null)
                p.stump.SetActive(true);
            TearCapsMark.Begin();
            SetCaps();
            TearCapsMark.End();
            if (spawnPieces && p.joint != null)
            {
                TearSoundMark.Begin();
                Sfx.Play(tearSounds, p.joint.position, tearVolume, 0.9f, 1.08f);
                if (tearing)
                    GillaPull.WetSnap(p.joint.position);
                TearSoundMark.End();
                TearBloodMark.Begin();
                if (bloodMaterial != null)
                {
                    Blood.Burst(p.joint.position, SprayDir(p), bloodMaterial, p.id != ApePart.Head ? 0.6f : 1f);
                    Blood.Spray(p.joint, SprayDir(p), bloodMaterial, bleedSeconds, gushDroplets, bleedPulses, 1f);
                }
                if (burst)
                    Burst(p, from, impulse, seed);
                TearBloodMark.End();
                TearStainsMark.Begin();
                GillaSplatter.Around(p.joint.position, (p.id == ApePart.Head ? 1.2f : 0.9f) * (burst ? 1.4f : 1f), this);
                // blood round the stump on this body, and the piece drips from where it came off
                GillaSplatter.Stump(this, p.joint.position, 0.08f);
                TornPiece bleeds = piece != null ? piece.GetComponent<TornPiece>() : null;
                if (bleeds != null)
                    bleeds.BleedsFrom(p.joint.position);
                TearStainsMark.End();
                if (piece != null)
                {
                    TearStrandsMark.Begin();
                    Vector3 scale = transform.lossyScale;
                    Vector3 outWay = p.jointOut != null ? p.jointOut.position - p.joint.position : Vector3.zero;
                    bool head = p.id == ApePart.Head;
                    GillaStrands.Between(p.joint, piece.transform, p.joint.position, outWay, Vector3.zero, 0f,
                        scale.y * (head ? 0.065f : 0.05f), head ? 18 : 15, 0f);
                    TearStrandsMark.End();
                }
            }
            PartTorn?.Invoke(id, piece);
        }
        finally
        {
            TearMark.End();
        }
    }

    // A saw has cut the part off: piece is what came off (made by the saw from the part's mesh, or null
    // to have one thrown here when this copy throws pieces), at the cut's middle, outWay pointing from
    // the body out along the part (the cut's normal, to the piece). A part that's already off is sawn
    // again: the stump's cut shorter, the new piece taken.
    public void Sawn(ApePart id, GameObject piece, Vector3 at, Vector3 outWay)
    {
        Part p = Find(id);
        if (p == null) return;
        Vector3 n = outWay.sqrMagnitude > 1e-8f ? outWay.normalized : SprayDir(p);
        if (p.torn)
        {
            if (!p.sawn) return;
            sawnAgain.Add(id);
            SetSawPlane(p, at, n);
            if (piece != null && !pieces.Contains(piece))
                pieces.Add(piece);
            if (piece != null)
                MirrorSurface.Loose(piece);
            if (spawnPieces && bloodMaterial != null)
                Blood.Burst(at, n, bloodMaterial, 0.5f);
            PartTorn?.Invoke(id, piece);
            return;
        }
        p.torn = true;
        p.sawn = true;
        p.burst = false;
        SetSawPlane(p, at, n);
        if (p.renderer != null)
        {
            if (piece == null && spawnPieces && p.renderer.enabled)
                piece = SpawnPiece(p, n * 1.5f, 3f);
            p.renderer.enabled = false;
        }
        if (piece != null && !pieces.Contains(piece))
            pieces.Add(piece);
        if (piece != null)
            MirrorSurface.Loose(piece);
        if (p.stump != null)
            p.stump.SetActive(true);
        SetCaps();
        if (spawnPieces)
        {
            Sfx.Play(tearSounds, at, tearVolume * 0.8f, 0.95f, 1.12f);
            if (bloodMaterial != null)
            {
                Blood.Burst(at, n, bloodMaterial, p.id != ApePart.Head ? 0.6f : 1f);
                Transform spurt = p.sawnOn != null ? p.sawnOn : p.joint;
                if (spurt != null)
                    Blood.Spray(spurt, n, bloodMaterial, bleedSeconds, gushDroplets, bleedPulses, 1f);
            }
            GillaSplatter.Around(at, p.id == ApePart.Head ? 1.2f : 0.9f, this);
        }
        PartTorn?.Invoke(id, piece);
    }

    // Saws the part off along the plane through `at` with the normal `normal` (either way: it's turned
    // to point out along the part): the whole part is thrown off as its piece (going `impulse`), and the
    // cut is kept (sawn, sawPlane) for the stump's and the piece's gore. Returns the piece (null when this
    // copy doesn't throw pieces, or the part was already off).
    public GameObject Saw(ApePart id, Vector3 at, Vector3 normal, Vector3 impulse)
    {
        Part p = Find(id);
        if (p == null) return null;
        Vector3 along = p.joint != null && p.jointOut != null ? p.jointOut.position - p.joint.position : SprayDir(p);
        Vector3 n = normal.sqrMagnitude > 1e-8f ? normal.normalized : along.normalized;
        // Out, to the piece: away from the joint (the shoulder or neck stays on the body's side of the cut).
        // Only when the cut goes through the joint itself is it the upper part's way (a bent arm's upper part
        // can run along the cut, and turned that way the hand stayed on and the shoulder end came off).
        float jointSide = p.joint != null ? Vector3.Dot(n, at - p.joint.position) : 0f;
        if (Mathf.Abs(jointSide) > 0.01f)
        {
            if (jointSide < 0f) n = -n;
        }
        else if (Vector3.Dot(n, along) < 0f)
        {
            n = -n;
        }
        // its skin cut along the plane where it can be (Dismemberment.Along: what's left stays on)
        GameObject cut;
        if (SawAlongHere(id, at, n, impulse, out cut)) return cut;
        if (p.torn)
        {
            Sawn(id, null, at, n);
            return null;
        }
        GameObject piece = null;
        if (p.renderer != null && spawnPieces && p.renderer.enabled)
            piece = SpawnPiece(p, impulse, 3f);
        Sawn(id, piece, at, n);
        return piece;
    }

    // The saw's cut of a sawn part in world space: xyz its normal (out, to the piece), w the plane's
    // offset (dot(normal, point) for points on it). False when the part wasn't sawn.
    public bool SawPlaneOf(ApePart id, out Vector4 plane)
    {
        plane = Vector4.zero;
        Part p = Find(id);
        if (p == null || !p.sawn || p.joint == null) return false;
        Vector3 n = p.joint.TransformDirection(new Vector3(p.sawPlane.x, p.sawPlane.y, p.sawPlane.z));
        if (n.sqrMagnitude < 1e-8f) return false;
        n.Normalize();
        Vector3 on = p.joint.position + n * p.sawPlane.w * p.joint.lossyScale.y;
        plane = new Vector4(n.x, n.y, n.z, Vector3.Dot(n, on));
        return true;
    }

    private void SetSawPlane(Part p, Vector3 at, Vector3 n)
    {
        p.sawnOn = NearestBone(p, at);
        p.sawnAt = p.sawnOn != null ? p.sawnOn.InverseTransformPoint(at) : at;
        if (p.joint != null)
        {
            Vector3 ln = p.joint.InverseTransformDirection(n).normalized;
            float s = Mathf.Max(p.joint.lossyScale.y, 1e-5f);
            float off = Vector3.Dot(n, at - p.joint.position) / s;
            p.sawPlane = new Vector4(ln.x, ln.y, ln.z, off);
        }
        else
        {
            p.sawPlane = new Vector4(n.x, n.y, n.z, Vector3.Dot(n, at));
        }
    }

    // The part's bone nearest the point (of its skin's bones), else its joint.
    private static Transform NearestBone(Part p, Vector3 at)
    {
        Transform best = p.joint;
        float most = best != null ? (best.position - at).sqrMagnitude : float.MaxValue;
        if (p.renderer != null)
        {
            Transform[] bones = p.renderer.bones;
            if (bones != null)
            {
                for (int i = 0; i < bones.Length; i++)
                {
                    Transform b = bones[i];
                    if (b == null) continue;
                    if (p.joint != null && b != p.joint && !b.IsChildOf(p.joint)) continue;
                    float d = (b.position - at).sqrMagnitude;
                    if (d < most)
                    {
                        most = d;
                        best = b;
                    }
                }
            }
        }
        return best;
    }

    private Vector3 SprayDir(Part p)
    {
        Part head = Find(ApePart.Head);
        Vector3 dir;
        if (p.id != ApePart.Head && head != null && head.joint != null && p.joint != null)
            dir = p.joint.position - head.joint.position;
        else if (p.jointOut != null && p.joint != null)
            dir = p.jointOut.position - p.joint.position;
        else
            dir = Vector3.zero;
        Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized;
        return (Vector3.up + flat * 0.8f).normalized;
    }

    public void ResetAll()
    {
        if (parts != null)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                Part p = parts[i];
                p.torn = false;
                p.sawn = false;
                p.sawPlane = Vector4.zero;
                p.sawnOn = null;
                p.sawnAt = Vector3.zero;
                p.burst = false;
                if (p.renderer != null)
                    p.renderer.enabled = true;
                if (p.stump != null)
                    p.stump.SetActive(false);
                if (p.joint != null)
                {
                    foreach (Transform child in p.joint)
                    {
                        if (child.name == "Blood")
                            Destroy(child.gameObject);
                    }
                }
            }
        }
        sawnAgain.Clear();
        foreach (GameObject go in pieces)
        {
            if (go != null)
                Destroy(go);
        }
        pieces.Clear();
        PartsReset?.Invoke();
        SetCaps();
    }

    public void Take(GameObject piece)
    {
        pieces.Remove(piece);
    }

    public List<GameObject> TakePieces()
    {
        List<GameObject> result = new List<GameObject>(pieces);
        pieces.Clear();
        return result;
    }

    // One of the open stumps (pick wraps round them): where it is. False when nothing's off.
    public bool StumpNow(int pick, out Vector3 at)
    {
        at = transform.position;
        if (parts == null) return false;
        int count = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].torn && parts[i].joint != null) count++;
        }
        if (count == 0) return false;
        int want = ((pick % count) + count) % count;
        for (int i = 0; i < parts.Length; i++)
        {
            Part p = parts[i];
            if (!p.torn || p.joint == null) continue;
            if (want-- != 0) continue;
            if (p.sawn && p.sawnOn != null)
                at = p.sawnOn.TransformPoint(p.sawnAt);
            else
                at = p.joint.position;
            return true;
        }
        return false;
    }

    public Part Find(ApePart id)
    {
        if (parts != null)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].id == id)
                    return parts[i];
            }
        }
        return null;
    }

    // The part goes to bits: chunks of flesh thrown from it (away from `from`, by `push`) and a bigger
    // spray. Seeded, so every copy throws the same.
    private void Burst(Part p, Vector3 from, Vector3 push, int seed)
    {
        if (p.joint == null) return;
        Vector3 middle;
        if (p.renderer != null)
            middle = p.renderer.bounds.center;
        else if (p.jointOut != null)
            middle = (p.joint.position + p.jointOut.position) * 0.5f;
        else
            middle = p.joint.position;
        Vector3 away = middle - from;
        if (from == Vector3.zero || away.sqrMagnitude < 1e-6f) away = SprayDir(p);
        away.Normalize();
        if (bloodMaterial != null)
        {
            Blood.Burst(middle, away, bloodMaterial, p.id == ApePart.Head ? 1.4f : 1f);
            Blood.Burst(p.joint.position, SprayDir(p), bloodMaterial, 0.8f);
        }
        // As the build: the part breaks into shards of itself (GillaShatter), seeded the same on every
        // copy. Only when it can't (no skin, no flesh to cut its inside with) lumps of flesh instead.
        if (Shards(p, from, push, seed)) return;
        Material flesh = fleshMaterial != null ? fleshMaterial : anyFlesh;
        if (flesh == null) return;
        System.Random rng = new System.Random(seed ^ ((int)p.id * 7919));
        float size = Mathf.Max(transform.lossyScale.y, 0.01f);
        int chunks = p.id == ApePart.Head ? 6 : 4;
        for (int i = 0; i < chunks; i++)
        {
            Vector3 jitter = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f);
            GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            chunk.name = "Chunk_" + p.id.ToString();
            chunk.layer = 2;
            chunk.transform.position = middle + jitter * 0.12f * size;
            chunk.transform.rotation = Quaternion.Euler(jitter * 360f);
            float s = (0.03f + (float)rng.NextDouble() * 0.04f) * size;
            chunk.transform.localScale = new Vector3(s, s * (0.6f + (float)rng.NextDouble() * 0.6f), s);
            Renderer r = chunk.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = flesh;
            Collider c = chunk.GetComponent<Collider>();
            Rigidbody rb = chunk.AddComponent<Rigidbody>();
            rb.mass = 0.1f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.linearVelocity = push + (away + jitter) * (2f + (float)rng.NextDouble() * 3f);
            rb.angularVelocity = jitter * 20f;
            TornPiece tp = chunk.AddComponent<TornPiece>();
            tp.dropSounds = dropSounds;
            tp.life = Mathf.Min(pieceLifetime, 20f);
            tp.minSpeed = 1.5f;
            if (c != null) IgnoreOwnColliders(c, null);
            pieces.Add(chunk);
        }
    }

    // The part's skin to shards (GillaShatter.Part), thrown away from `from` with `push`: not hitting its
    // own body or you. False when it can't be shattered.
    private bool Shards(Part p, Vector3 from, Vector3 push, int seed)
    {
        SkinnedMeshRenderer skin = p.renderer;
        if (skin == null || skin.sharedMesh == null || Dismemberment.Flesh == null) return false;
        List<Collider> notWith = new List<Collider>();
        Rigidbody parentBody = GetComponentInParent<Rigidbody>();
        if (parentBody != null) notWith.AddRange(parentBody.GetComponentsInChildren<Collider>(true));
        notWith.AddRange(GetComponentsInChildren<Collider>(true));
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player != null) notWith.AddRange(player.GetComponentsInChildren<Collider>(true));
        // it's baked where it is: drawn for the read (it's hidden already)
        bool was = skin.enabled;
        skin.enabled = true;
        try
        {
            GillaShatter.Part(skin, skin.sharedMaterials, from == Vector3.zero ? p.joint.position : from, push,
                p.id == ApePart.Head ? 14 : 9, 0.012f, seed ^ ((int)p.id * 7919), dropSounds, notWith.ToArray(),
                bloodMaterial, Vector3.zero, 0f);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            return false;
        }
        finally
        {
            skin.enabled = was;
        }
        return true;
    }

    private void IgnoreOwnColliders(Collider c, TornArm arm)
    {
        Rigidbody parentBody = GetComponentInParent<Rigidbody>();
        if (parentBody != null)
        {
            Collider[] cols = parentBody.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (arm != null) arm.Ignore(cols[i]);
                else if (c != null) Physics.IgnoreCollision(c, cols[i]);
            }
        }
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player != null)
        {
            Collider[] cols = player.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (arm != null) arm.Ignore(cols[i]);
                else if (c != null) Physics.IgnoreCollision(c, cols[i]);
            }
        }
    }

    private GameObject SpawnPiece(Part p, Vector3 impulse, float spin)
    {
        TornArm arm = null;
        BoxCollider box = null;
        SkinnedMeshRenderer skin = p.renderer;
        string pieceName = "Torn_" + p.id.ToString() + (pieceOwner >= 0 ? "_" + pieceOwner : "");
        if (p.id != ApePart.Head)
        {
            arm = TornArm.Make(skin, pieceName, p.id == ApePart.ArmL, WithCaps(skin), transform.forward, impulse,
                Random.insideUnitSphere * spin);
        }

        GameObject go;
        Rigidbody rb;
        MeshRenderer mr;
        if (arm != null)
        {
            go = arm.gameObject;
            rb = null;
            mr = null;
        }
        else
        {
            Mesh mesh = new Mesh();
            mesh.name = pieceName;
            skin.BakeMesh(mesh, false);
            mesh.RecalculateBounds();
            go = new GameObject(pieceName);
            go.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = WithCaps(skin);
            box = go.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = mesh.bounds.extents * 2f * 0.85f;
            go.layer = 2;
            rb = go.AddComponent<Rigidbody>();
            rb.mass = p.id != ApePart.Head ? 2f : 3f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;   // (was ContinuousDynamic: cheaper, and the budget's own)
            rb.linearVelocity = impulse;
            rb.angularVelocity = Random.insideUnitSphere * spin;
        }

        IgnoreOwnColliders(box, arm);

        TornPiece tp;
        if (arm != null)
            tp = arm.Piece;
        else
            tp = go.AddComponent<TornPiece>();
        tp.dropSounds = dropSounds;
        tp.life = pieceLifetime;
        if (arm != null)
            arm.CopyMaterials(tp.Own);
        else
            mr.sharedMaterials = tp.Own(mr.sharedMaterials);

        if (p.joint != null)
        {
            if (p.stump != null)
            {
                GameObject stumpCopy = Instantiate(p.stump, p.stump.transform.position, p.stump.transform.rotation, go.transform);
                stumpCopy.SetActive(true);
                Vector3 a = p.stump.transform.lossyScale;
                Vector3 b = go.transform.lossyScale;
                stumpCopy.transform.localScale = new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);
                Transform[] ts = stumpCopy.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < ts.Length; i++)
                    ts[i].gameObject.layer = 2;
            }
            if (bloodMaterial != null)
            {
                GameObject anchorGo = new GameObject("BloodAnchor");
                Transform anchor = anchorGo.transform;
                anchor.SetParent(go.transform, false);
                anchor.position = p.joint.position;
                Vector3 dir;
                if (p.jointOut != null)
                    dir = (p.joint.position - p.jointOut.position).normalized;
                else
                    dir = Vector3.down;
                Blood.Spray(anchor, dir, bloodMaterial, 2f, 45, 3, 1f);
            }
        }

        if (arm != null)
            arm.OutOfDoors();
        else
            GillaDoor.OutOfSlabs(go.transform, mr.bounds, rb);

        pieces.Add(go);
        MirrorSurface.Loose(go);   // a mirror shows it (and leaves it out where it can't see it)
        // known to everyone by whose it is and which part (when this copy's owner is known)
        if (pieceOwner >= 0)
            GillaSlice.Name(go, new PieceKey(PieceKey.Ape, pieceOwner, (byte)p.id, 0), null);
        return go;
    }
}
