// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// Rebuilt from the decompiled build (round 3): every method body follows the build's code.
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

    // How many times each part (by ApePart) has been sawn again after it was sawn off.
    [NonSerialized]
    private int[] sawnAgain = new int[3];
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
    // This copy's own caps material for each capped skin (made once, from the flesh material).
    private readonly Dictionary<SkinnedMeshRenderer, Material> capsByJoint = new Dictionary<SkinnedMeshRenderer, Material>();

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
                    if (parts[i].torn) n++;
                }
            }
            return n;
        }
    }

    private void Awake()
    {
        SetCaps();
    }

    private void OnDestroy()
    {
        foreach (Material m in capsByJoint.Values)
        {
            if (m != null && GillaWounds.IsCaps(m))
                Destroy(m);
        }
        capsByJoint.Clear();
    }

    // The part's bit in the caps' open mask.
    public static int CapBit(ApePart id)
    {
        switch (id)
        {
            case ApePart.Head: return 1;
            case ApePart.ArmL: return 2;
            case ApePart.ArmR: return 4;
            default: return 0;
        }
    }

    // The body's skins (the ones not belonging to a part) get the flesh caps as their last material while
    // anything is torn off (not sawn), the caps open where it was; without, they draw without it.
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
                if (mats.Length == 0 || s.sharedMesh.subMeshCount != mats.Length) continue;
                Material last = mats[mats.Length - 1];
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

        int open = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].torn && !parts[i].sawn)
                open |= CapBit(parts[i].id);
        }

        foreach (SkinnedMeshRenderer s in capped)
        {
            SkinnedMeshRenderer skin = s;
            if (skin == null) continue;
            if (skin.sharedMesh == null) continue;
            bool owned = Array.Exists(parts, p => p.renderer == skin);
            int count = skin.sharedMesh.subMeshCount;
            Material[] mats = skin.sharedMaterials;
            bool cap = open != 0 && !owned;
            Material caps = null;
            if (cap)
            {
                caps = CapsFor(skin);
                GillaWounds.CapsOpen(caps, open);
            }
            int last = count - 1;
            bool missing = last >= mats.Length;
            if ((cap && missing) || (!cap && !missing) || (cap && !missing && mats[last] != caps))
            {
                Material[] arr = new Material[cap ? count : last];
                Array.Copy(mats, arr, Mathf.Min(mats.Length, arr.Length));
                if (cap)
                {
                    if (GillaWounds.IsCaps(caps))
                        skin.sharedMesh = GillaWounds.SaysWhere(skin.sharedMesh);
                    arr[last] = caps;
                    if (TryGetComponent(out GillaWounds w))
                        w.TakeCaps(caps);
                }
                skin.sharedMaterials = arr;
            }
        }
    }

    private Material CapsFor(SkinnedMeshRenderer skin)
    {
        if (capsByJoint.TryGetValue(skin, out Material m) && m != null)
            return m;
        m = GillaWounds.CapCopy(capFlesh, skin);
        capsByJoint[skin] = m;
        return m;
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

    public void Tear(ApePart id, Vector3 impulse)
    {
        Tear(id, impulse, 7f, false, Vector3.zero, 0);
    }

    // spin: how fast the piece tumbles (rad/s, about a random axis).
    public void Tear(ApePart id, Vector3 impulse, float spin)
    {
        Tear(id, impulse, spin, false, Vector3.zero, 0);
    }

    // Blown apart: the part doesn't come off whole, it goes to bits from `from`, pushed by `push`.
    // seed keeps every copy's bits the same.
    public void Shatter(ApePart id, Vector3 from, Vector3 push, int seed)
    {
        Tear(id, push, 7f, true, from, seed);
    }

    private void Tear(ApePart id, Vector3 impulse, float spin, bool burst, Vector3 from, int seed)
    {
        TearMark.Begin();
        Part p = Find(id);
        if (p == null || p.torn)
        {
            TearMark.End();
            return;
        }
        p.torn = true;
        if (!burst)
            GillaSquish.Pause(this, null);
        bool tearing = GillaPull.Tearing(this, id);
        if (id == ApePart.Head && !burst)
            GillaSqueeze.Done(this, true);
        GameObject piece = null;
        if (p.renderer != null)
        {
            if (spawnPieces && p.renderer.enabled)
            {
                TearPieceMark.Begin();
                if (burst)
                    Burst(p, from, impulse, seed);
                else
                    piece = SpawnPiece(p, impulse, spin);
                TearPieceMark.End();
            }
            p.renderer.enabled = false;
        }
        p.burst = burst;
        if (p.stump != null)
            p.stump.SetActive(!burst);
        TearCapsMark.Begin();
        SetCaps();
        TearCapsMark.End();
        if (spawnPieces && p.joint != null)
        {
            bool head = id == ApePart.Head;
            TearSoundMark.Begin();
            Sfx.Play(tearSounds, p.joint.position, tearVolume, 0.9f, 1.08f);
            if (tearing)
                GillaPull.WetSnap(p.joint.position);
            TearSoundMark.End();
            TearBloodMark.Begin();
            if (bloodMaterial != null)
            {
                Blood.Burst(p.joint.position, SprayDir(p), bloodMaterial, !head ? 0.6f : 1f);
                Blood.Spray(p.joint, SprayDir(p), bloodMaterial, bleedSeconds, gushDroplets, bleedPulses, 1f);
            }
            TearBloodMark.End();
            TearStainsMark.Begin();
            GillaSplatter.Around(p.joint.position, head ? 1.2f : 0.9f, this);
            GillaSplatter.Stump(this, p.joint.position, head ? 0.1f : 0.075f);
            TearStainsMark.End();
            if (piece != null)
            {
                TearStrandsMark.Begin();
                Vector3 scale = transform.lossyScale;
                Vector3 outWay = p.jointOut != null ? p.jointOut.position - p.joint.position : Vector3.zero;
                // RECOVERY: unsure — the build passes "along" from a small Vector3 helper it inlines; zero used.
                GillaStrands.Between(p.joint, piece.transform, p.joint.position, outWay, Vector3.zero,
                    scale.y * (head ? 0.065f : 0.05f), 0f, head ? 18 : 15, scale.y);
                TearStrandsMark.End();
            }
        }
        PartTorn?.Invoke(id, piece);
        if (id == ApePart.Head && piece != null)
            KeepOff(GillaLooseHull.Add(piece.transform));
        TearMark.End();
    }

    // The hulls never hit this body's own colliders, nor the local player's.
    private void KeepOff(List<Collider> hulls)
    {
        if (hulls == null || hulls.Count == 0) return;
        Rigidbody rb = GetComponentInParent<Rigidbody>();
        GorillaLocomotion.Player you = GorillaLocomotion.Player.Instance;
        for (int i = 0; i < hulls.Count; i++)
        {
            Collider h = hulls[i];
            if (rb != null)
            {
                foreach (Collider c in rb.GetComponentsInChildren<Collider>(true))
                    Physics.IgnoreCollision(h, c);
            }
            if (you != null)
            {
                foreach (Collider c in you.GetComponentsInChildren<Collider>(true))
                    Physics.IgnoreCollision(h, c);
            }
        }
    }

    // A saw has cut the part off along the blade's plane: piece is what came off (null: none thrown here),
    // at the cut's middle (world), outWay from the body out to the piece. A sawn arm sawn again counts it.
    public void Sawn(ApePart id, GameObject piece, Vector3 at, Vector3 outWay, GillaRip.Along along)
    {
        Part p = Find(id);
        if (p == null) return;
        if (p.torn)
        {
            if (id == ApePart.Head || !p.sawn) return;
            sawnAgain[(int)id]++;
        }
        else if (!p.sawn)
        {
            p.torn = true;
            p.sawn = true;
        }
        // RECOVERY: unsure — the build packs the blade's plane here (normal and offset); the exact packing was not read.
        p.sawPlane = new Vector4(along.n.x, along.n.y, along.n.z, along.off);
        p.sawnOn = NearestBone(p, at);
        p.sawnAt = p.sawnOn != null ? p.sawnOn.InverseTransformPoint(at) : Vector3.zero;
        SetCaps();
        if (piece != null)
        {
            pieces.Add(piece);
            if (pieceOwner >= 0)
                GillaSlice.Name(piece, new PieceKey(3, pieceOwner, (byte)((int)id + (sawnAgain[(int)id] << 2)), 1), null);
        }
        if (spawnPieces)
        {
            Sfx.Play(tearSounds, at, tearVolume, 0.9f, 1.08f);
            if (bloodMaterial != null)
            {
                Vector3 dir = outWay + Vector3.up * 0.5f;
                dir = dir.magnitude > 1e-5f ? dir.normalized : Vector3.zero;
                Blood.Burst(at, dir, bloodMaterial, 0.7f);
                GameObject go = new GameObject("Blood");
                Transform t = go.transform;
                t.SetParent(NearestBone(p, at), true);
                t.position = at;
                Blood.Spray(t, outWay, bloodMaterial, bleedSeconds, gushDroplets, bleedPulses, 1f);
                Destroy(go, bleedSeconds + 1.5f);
                if (piece != null)
                {
                    GameObject anchorGo = new GameObject("BloodAnchor");
                    Transform anchor = anchorGo.transform;
                    anchor.SetParent(piece.transform, true);
                    anchor.position = at;
                    Blood.Spray(anchor, -outWay, bloodMaterial, 2f, 45, 3, 1f);
                }
            }
            GillaSplatter.Around(at, 0.9f, this);
        }
        PartTorn?.Invoke(id, piece);
    }

    // The part's bone nearest the point (the joint when it has no closer one).
    private static Transform NearestBone(Part p, Vector3 at)
    {
        Transform best = p.joint;
        float most = best != null ? (best.position - at).sqrMagnitude : float.PositiveInfinity;
        if (p.renderer != null)
        {
            Transform[] bones = p.renderer.bones;
            if (bones != null)
            {
                for (int i = 0; i < bones.Length; i++)
                {
                    Transform b = bones[i];
                    if (b == null) continue;
                    float d = (b.position - at).sqrMagnitude;
                    if (d < most)
                    {
                        most = d;
                        best = b;
                    }
                }
            }
            if (best == null)
                best = p.renderer.transform;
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
        Array.Clear(sawnAgain, 0, sawnAgain.Length);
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
        at = Vector3.zero;
        int n = Off;
        if (n == 0) return false;
        int want = ((pick % n) + n) % n;
        for (int i = 0; i < parts.Length; i++)
        {
            Part p = parts[i];
            if (!p.torn) continue;
            if (want-- != 0) continue;
            if (p.sawn && p.sawnOn != null)
                at = p.sawnOn.TransformPoint(p.sawnAt);
            else if (p.joint != null)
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

    // The part goes to bits (GillaShatter) from `from`, pushed by `push`; seeded, so every copy throws the same.
    // Your own head on your own rig is never blown apart here.
    private void Burst(Part p, Vector3 from, Vector3 push, int seed)
    {
        bool head = p.id == ApePart.Head;
        List<Collider> notWith = new List<Collider>();
        Rigidbody parentBody = GetComponentInParent<Rigidbody>();
        if (parentBody != null) notWith.AddRange(parentBody.GetComponentsInChildren<Collider>(true));
        GorillaLocomotion.Player you = GorillaLocomotion.Player.Instance;
        if (head && you != null && transform.IsChildOf(you.transform)) return;
        if (you != null) notWith.AddRange(you.GetComponentsInChildren<Collider>(true));
        if (head)
            GillaSqueeze.AsSeen(this, null);
        Material[] caps = WithCaps(p.renderer);
        GillaShatter.Part(p.renderer, caps, from, push, head ? 9 : 5, head ? 0.5f : 0.55f, seed, dropSounds,
            notWith, bloodMaterial, Vector3.zero, 0f, null, null, null);
        if (head)
            GillaSqueeze.PutBack();
    }

    private GameObject SpawnPiece(Part p, Vector3 impulse, float spin)
    {
        TornArm arm = null;
        List<Collider> hulls = null;
        SkinnedMeshRenderer skin = p.renderer;
        string pieceName = "Torn_" + p.id;
        if (p.id != ApePart.Head)
        {
            arm = TornArm.Make(skin, pieceName, p.id == ApePart.ArmL, WithCaps(skin), transform.forward, impulse,
                Random.insideUnitSphere * spin);
        }

        GameObject go;
        Rigidbody rb = null;
        MeshRenderer mr = null;
        if (arm != null)
        {
            go = arm.gameObject;
        }
        else
        {
            Mesh mesh = new Mesh { name = "Torn_" + p.id };
            skin.BakeMesh(mesh, false);
            mesh.RecalculateBounds();
            go = new GameObject("Torn_" + p.id);
            go.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = WithCaps(skin);
            go.layer = 2;
            hulls = GillaLooseHull.Add(go.transform);
            rb = go.AddComponent<Rigidbody>();
            rb.mass = p.id == ApePart.Head ? 3f : 2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.angularDamping = 0.5f;
            rb.linearVelocity = impulse;
            rb.angularVelocity = Random.insideUnitSphere * spin;
        }

        void Clear(Collider c)
        {
            if (arm != null)
            {
                arm.Ignore(c);
            }
            else if (hulls != null)
            {
                for (int i = 0; i < hulls.Count; i++)
                    Physics.IgnoreCollision(hulls[i], c);
            }
        }
        Rigidbody parentBody = GetComponentInParent<Rigidbody>();
        if (parentBody != null)
        {
            foreach (Collider c in parentBody.GetComponentsInChildren<Collider>(true))
                Clear(c);
        }
        GorillaLocomotion.Player you = GorillaLocomotion.Player.Instance;
        if (you != null)
        {
            foreach (Collider c in you.GetComponentsInChildren<Collider>(true))
                Clear(c);
        }

        TornPiece tp = arm != null ? arm.Piece : go.AddComponent<TornPiece>();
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
                Vector3 dir = p.jointOut != null ? (p.joint.position - p.jointOut.position).normalized : Vector3.down;
                Blood.Spray(anchor, dir, bloodMaterial, 2f, 45, 3, 1f);
            }
            tp.BleedsFrom(p.joint.position);
        }

        if (arm != null)
        {
            arm.OutOfDoors();
            Part head = Find(ApePart.Head);
            if (head != null && head.joint != null)
            {
                Vector3 h = head.jointOut != null
                    ? head.joint.position + (head.jointOut.position - head.joint.position) * 0.5f
                    : head.joint.position;
                arm.OutOfWalls(h, transform.root);
            }
        }
        else
        {
            GillaDoor.OutOfSlabs(go.transform, mr.bounds, rb);
        }

        pieces.Add(go);
        return go;
    }
}
