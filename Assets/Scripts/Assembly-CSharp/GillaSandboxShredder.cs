// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.
// This file was rebuilt from the decompiled build (GillaSandboxShredder and its nested types).

// SANDBOX's shredder (SandboxFit/FloorShredder): a hopper over turning teeth. Idle, its rotor turns slowly
// (Idle Turn) and it hums; busy, it speeds up (Work Turn) and grinds.
//  * the pit kind (Rotor B set: two rollers turning against each other, no belt - the one in the scene) chews
//    what's put between its rollers bit by bit (Meal: a body's skin torn off piece by piece, GillaShreds) and
//    spits what's chewed off back up out of the pit (Spit, GillaPropDebris.Loose).
//  * the belt kind carries what it chews out along BeltA -> BeltB -> BeltC to a spout (Morsel, Rider).
// What lands in its hopper (Holds: the box from Hopper out to its corner, HopperSize) is eaten:
//  * a sandbox prop: its owner's headset sees it in there and shreds it for everyone (GillaSandboxProp.Shred
//    -> TakeProp): a copy of it goes in turning and shrinking (Going), chunks in its look come out.
//  * a body or a part torn off one (GillaCorpse): told to the room once (NetworkApe.RPC_RecycleCorpse with
//    recycler 250 -> Eat) by whoever threw it in, else by the player whose body it is, else by the room's
//    master. One held against the teeth is bitten piece by piece (recycler 251 -> Bitten).
//  * a dummy: its owner kills it there (GillaDummy.Blasted).
//  * you: an ape whose middle gets in is killed (KillCam.Blasted); in the pit, an arm in the rollers is torn
//    off (NetworkApe.TearYou). A monster's thrown back out.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

public class GillaSandboxShredder : MonoBehaviour
{
    // One rigidbody of a body being chewed: its collider shrinks as the skin on it goes.
    private class Weight
    {
        public Rigidbody rb;
        public Collider shape;
        public float round;
        public float tall;
        public int left;
        public bool root;
        public bool done;
    }

    // Something else drawn on a body being chewed (worn things, hair): goes with the nearest skin piece.
    private class Extra
    {
        public Renderer r;
        public bool worn;
        public bool gone;
        public int skin;
        public int piece;
    }

    // A skinned mesh worn on a body being chewed (clothes): its triangles torn off with the skin under them.
    private class Cloth
    {
        public SkinnedMeshRenderer r;
        public Mesh mine;
        public int[][] tris;
        public int[][] owner;
        public Vector2[] photo;
        public Material[] outside;
        public Material[] looks;
    }

    // A body (or a part of one) in the teeth, chewed bit by bit.
    private class Meal
    {
        public GillaCorpse body;
        public int part;
        public bool loose;
        public bool opened;
        public readonly List<GillaShreds.Skin> skins = new List<GillaShreds.Skin>();
        public List<Material[]> looks = new List<Material[]>();
        public List<int[]> weightOf = new List<int[]>();
        public List<Renderer> rest = new List<Renderer>();
        public List<Extra> extras = new List<Extra>();
        public List<Cloth> cloths = new List<Cloth>();
        public List<Weight> weights = new List<Weight>();
        public List<(int, int)> asked = new List<(int, int)>();
        public GillaShardSet set;
        public Transform spray;
        public float age;
        public float since;
        public float buzzed;
        public float slim = 1f;
        public float slimmed;
        public int total;
        public int taken;
        public bool right;
    }

    // A piece chewed off (a bit of skin and meat, or a worn thing): drops through the teeth.
    private class Morsel
    {
        public GameObject go;
        public Mesh mesh;
        public bool ownsMesh;
        public int step;
        public float t;
        public float along;
        public float side;
        public float over;
        public float startAlong;
        public Vector3 from;
        public Vector3 half;
        public Vector3 middle;
        public Vector3 dropFrom;
        public Vector3 scale;
        public Quaternion turned;
        public Quaternion lie;
        public Quaternion dropTurned;
        public Rigidbody body;
        public AudioClip[] thuds;
        public Task baked;
    }

    // Something going into the teeth whole, turning and shrinking (a body eaten whole, a prop's copy).
    private class Going
    {
        public Transform thing;
        public GillaCorpse body;
        public int part;
        public bool copy;
        public float t;
        public float takes;
        public Vector3 from;
        public Vector3 size;
        public Vector3 spin;
        public Quaternion turn;
        public Action done;
    }

    // A little bit that comes out (flesh, a prop's chunk): rides the belt out, or is spat out of the pit.
    private class Rider
    {
        public GameObject go;
        public float along;
        public float startAt;
        public bool flesh;
        public AudioClip[] clatter;
    }

    private const int Solid = -6149;                 // the build's ray mask (~0x1804)

    private readonly List<Meal> meals = new List<Meal>();
    private readonly List<Morsel> morsels = new List<Morsel>();
    private readonly HashSet<GillaCorpse> warmed = new HashSet<GillaCorpse>();
    private readonly List<(int slot, Renderer skin)> foundSkins = new List<(int slot, Renderer skin)>();
    private readonly List<(GillaCorpse corpse, int part, bool right)> inHands = new List<(GillaCorpse corpse, int part, bool right)>();
    private readonly List<(GoreSection section, Vector3 a, Vector3 b, float radius)> dummyShapes = new List<(GoreSection section, Vector3 a, Vector3 b, float radius)>();
    private Vector3 axisFrom;
    private Vector3 axisWay;
    private float axisLong;
    private float tip;
    private float nextWarm;
    private bool dummyWarm;
    private MeshCollider knock;
    private Mesh knockMesh;
    private Vector3 rodFrom;
    private Vector3 rodTo;
    private static readonly Vector3[] ways = Ways();

    [Tooltip("The second roller (the pit kind): it turns against the first, and things are chewed between them.")]
    public Transform rotorB;
    public float nipReach = 0.45f;
    public float hullRadius;
    public float deepOver = 0.6f;
    private Quaternion rotorBRest = Quaternion.identity;
    private float spin = 1f;
    private float tornLeftAt = -10f;
    private float tornRightAt = -10f;
    private bool hulled;
    private readonly List<(GoreSection section, Vector3 a, Vector3 b, float radius)> youShapes = new List<(GoreSection section, Vector3 a, Vector3 b, float radius)>();
    private readonly List<(Rigidbody body, Quaternion rest, Vector3 way, float hand)> hulls = new List<(Rigidbody body, Quaternion rest, Vector3 way, float hand)>();

    public Transform rotor;
    public Vector3 rotorAxis = Vector3.right;
    public Transform hopper;
    public Transform hopperCorner;
    public Transform teeth;
    public Transform beltA;
    public Transform beltB;
    public Transform beltC;
    public Transform spout;
    public Transform spoutAim;
    public Renderer belt;
    public GameObject cleat;
    public float beltSpeed = 0.8f;
    public float idleTurn = 70f;
    public float workTurn = 220f;
    public float cleatStep = 0.32f;
    public AudioClip hum;
    public AudioClip[] grind;
    [Range(0f, 1f)]
    public float humVolume = 0.45f;
    [Range(0f, 1f)]
    public float grindVolume = 0.9f;

    public static GillaSandboxShredder Instance { get; private set; }

    private readonly List<Going> going = new List<Going>();
    private readonly List<Rider> riders = new List<Rider>();
    private readonly List<Transform> cleats = new List<Transform>();
    private readonly Dictionary<(int, int), float> toldAt = new Dictionary<(int, int), float>();
    private readonly HashSet<GillaDummy> shredding = new HashSet<GillaDummy>();
    private AudioSource humSource;
    private AudioSource grindSource;
    private Material beltMat;
    private float beltUvPerMetre;
    private Quaternion cleatTurn = Quaternion.identity;
    private float turned;
    private float work;
    private float nextBodyLook;
    private float crunchedAt = -10f;
    private float clatteredAt = -10f;
    private float beltRun;
    private float youThrownAt = -10f;
    private GillaGoreAssets gore;
    private Mesh cube;
    private bool setUp;
    private Bounds foot;
    private bool footKept;
    private float clock;
    private Quaternion rotorRest = Quaternion.identity;

    // ---------------------------------------------------------------- the teeth

    // Busy chewing: a meal loose in the teeth, or one bitten just now.
    private bool Feeding
    {
        get
        {
            foreach (Meal m in meals)
            {
                if (m.loose)
                {
                    return true;
                }
                if (m.opened && m.since < 0.5f)
                {
                    return true;
                }
            }
            return false;
        }
    }

    // Where its teeth are: a rod along the rotor's axis (the line between both rollers in the pit), tip its reach.
    private void Axis()
    {
        if (rotor == null)
        {
            return;
        }
        Vector3 way = rotorAxis.sqrMagnitude > 1e-05f ? rotorAxis.normalized : Vector3.right;
        float radius;
        MeshFilter mf = rotor.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Bounds b = mf.sharedMesh.bounds;
            Vector3 e = b.extents;
            Vector3 aw = new Vector3(Mathf.Abs(way.x), Mathf.Abs(way.y), Mathf.Abs(way.z));
            float half = e.x * aw.x + e.y * aw.y + e.z * aw.z;
            rodFrom = b.center - way * half;
            rodTo = b.center + way * half;
            Vector3 across = e - Vector3.Scale(e, aw);
            Vector3 s = rotor.lossyScale;
            radius = Mathf.Max(Mathf.Abs(across.x * s.x), Mathf.Max(Mathf.Abs(across.y * s.y), Mathf.Abs(across.z * s.z)));
        }
        else
        {
            // RECOVERY: unsure — the build's rod without a mesh; 0.68 m long, 0.205 m round are its constants.
            rodFrom = -way * 0.34f;
            rodTo = way * 0.34f;
            radius = 0.205f;
        }
        tip = radius;
        if (tip < 0.12f || tip > 0.24f)
        {
            tip = rotorB != null ? nipReach : 0.12f;
        }
        axisFrom = rotor.TransformPoint(rodFrom);
        Vector3 to = rotor.TransformPoint(rodTo);
        if (Pit)
        {
            PitAxis(ref to);
        }
        axisLong = Vector3.Distance(axisFrom, to);
        axisWay = axisLong > 0.0001f ? (to - axisFrom) / axisLong : transform.right;
    }

    // How far inside the teeth's reach at is (> 0: in them).
    private float InTeeth(Vector3 at)
    {
        Vector3 d = at - axisFrom;
        float t = Vector3.Dot(d, axisWay);
        if (t < -0.02f || t > axisLong + 0.02f)
        {
            // RECOVERY: unsure — what the build gives past the rod's ends (a far-outside value).
            return -100f;
        }
        Vector3 off = d - axisWay * t;
        return tip - off.magnitude;
    }

    // The nearest point on the rod to at, inset from its ends.
    private Vector3 OnAxis(Vector3 at, float inset)
    {
        float t = Vector3.Dot(at - axisFrom, axisWay);
        float lo = Mathf.Min(inset, axisLong * 0.5f);
        t = Mathf.Clamp(t, lo, axisLong - lo);
        return axisFrom + axisWay * t;
    }

    private Material Meat
    {
        get
        {
            if (gore == null)
            {
                gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
            }
            if (gore == null)
            {
                return null;
            }
            return gore.freshMeat != null ? gore.freshMeat : gore.chunkMaterial;
        }
    }

    private Meal MealOf(GillaCorpse c, int part)
    {
        foreach (Meal m in meals)
        {
            if (m.body == c && m.part == part)
            {
                return m;
            }
        }
        Meal meal = new Meal { body = c, part = part };
        c.SkinsOf(part, foundSkins, meal.rest);
        Material meat = Meat;
        foreach ((int slot, Renderer skin) s in foundSkins)
        {
            GillaShreds.Skin skin = new GillaShreds.Skin(s.slot, s.skin, meat);
            if (skin.layout != null)
            {
                meal.skins.Add(skin);
            }
            else
            {
                meal.rest.Add(s.skin);
            }
        }
        if (meal.skins.Count > 0)
        {
            meals.Add(meal);
        }
        return meal;
    }

    private bool ReadyToEat(Meal m)
    {
        if (m.skins.Count == 0)
        {
            return false;
        }
        foreach (GillaShreds.Skin s in m.skins)
        {
            if (!s.Built && !s.Ready)
            {
                return false;
            }
        }
        return Application.isPlaying;
    }

    // First bite: its pieces counted, its weights found, what else is drawn on it sorted onto its pieces.
    private void Begin(Meal m)
    {
        if (m.total > 0)
        {
            return;
        }
        foreach (GillaShreds.Skin s in m.skins)
        {
            s.Begin();
            m.total += s.left;
        }
        m.weights.Clear();
        List<Rigidbody> rbs = m.body.WeightsOf(m.part);
        Transform thing = m.body.Thing(m.part);
        if (rbs != null)
        {
            foreach (Rigidbody rb in rbs)
            {
                if (rb == null)
                {
                    continue;
                }
                Weight w = new Weight { rb = rb, root = rb.transform == thing };
                foreach (Collider c in rb.GetComponents<Collider>())
                {
                    if (!c.isTrigger)
                    {
                        w.shape = c;
                        break;
                    }
                }
                if (w.shape is SphereCollider sphere)
                {
                    w.round = sphere.radius;
                }
                else if (w.shape is CapsuleCollider capsule)
                {
                    w.round = capsule.radius;
                    w.tall = capsule.height;
                }
                m.weights.Add(w);
            }
        }
        m.weightOf.Clear();
        foreach (GillaShreds.Skin s in m.skins)
        {
            int n = s.layout != null ? s.layout.pieces.Length : 0;
            int[] of = new int[n];
            for (int p = 0; p < n; p++)
            {
                of[p] = -1;
                Transform bone = s.BoneOf(p);
                Rigidbody rb = bone != null ? bone.GetComponentInParent<Rigidbody>() : null;
                if (rb == null)
                {
                    continue;
                }
                int idx = m.weights.FindIndex(w => w.rb == rb);
                if (idx >= 0)
                {
                    of[p] = idx;
                    m.weights[idx].left++;
                }
            }
            m.weightOf.Add(of);
        }
        foreach (Renderer r in m.rest)
        {
            if (r == null)
            {
                continue;
            }
            bool worn = m.body.WornOn(r.transform);
            if (r is SkinnedMeshRenderer smr && !worn && smr.sharedMesh != null && smr.sharedMesh.isReadable && smr.sharedMesh.vertexCount > 0)
            {
                Cloth c = Dress(m, smr);
                if (c != null)
                {
                    m.cloths.Add(c);
                }
                continue;
            }
            (int skin, int piece) near = Nearest(m, r.bounds.center);
            m.extras.Add(new Extra { r = r, worn = worn, skin = near.skin, piece = near.piece });
        }
    }

    // The skin piece nearest at (not gone).
    private (int skin, int piece) Nearest(Meal m, Vector3 at)
    {
        int bestSkin = -1;
        int bestPiece = -1;
        float best = float.MaxValue;
        for (int s = 0; s < m.skins.Count; s++)
        {
            GillaShreds.Skin skin = m.skins[s];
            if (skin.layout == null)
            {
                continue;
            }
            for (int p = 0; p < skin.layout.pieces.Length; p++)
            {
                if (skin.gone != null && skin.gone[p])
                {
                    continue;
                }
                Vector3 mid = skin.Frame(p).MultiplyPoint3x4(skin.layout.pieces[p].middle);
                float d = (mid - at).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    bestSkin = s;
                    bestPiece = p;
                }
            }
        }
        return (bestSkin, bestPiece);
    }

    // A worn skinned mesh: each triangle owned by the skin piece nearest it.
    private Cloth Dress(Meal m, SkinnedMeshRenderer smr)
    {
        Mesh shared = smr.sharedMesh;
        Cloth c = new Cloth { r = smr, outside = smr.sharedMaterials, photo = shared.uv };
        Mesh baked = new Mesh();
        smr.BakeMesh(baked, true);
        Vector3[] verts = baked.vertices;
        GillaShreds.Kill(baked);
        Matrix4x4 world = smr.transform.localToWorldMatrix;
        int[] keyOf = new int[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            (int skin, int piece) near = Nearest(m, world.MultiplyPoint3x4(verts[i]));
            keyOf[i] = near.skin < 0 ? -1 : (near.skin << 8) | near.piece;
        }
        int subs = shared.subMeshCount;
        c.tris = new int[subs][];
        c.owner = new int[subs][];
        for (int sub = 0; sub < subs; sub++)
        {
            int[] tris = shared.GetTriangles(sub);
            int[] owner = new int[tris.Length / 3];
            for (int t = 0; t < owner.Length; t++)
            {
                int v = tris[t * 3];
                owner[t] = v < keyOf.Length ? keyOf[v] : -1;
            }
            c.tris[sub] = tris;
            c.owner[sub] = owner;
        }
        return c;
    }

    // Every 0.25 s: the skins of bodies near the teeth readied ahead (GillaShreds.Warm), and the dummies' once.
    private void Warm()
    {
        if (clock < nextWarm || teeth == null)
        {
            return;
        }
        nextWarm = clock + 0.25f;
        GillaShreds.Build();
        warmed.RemoveWhere(c => c == null);
        Material meat = Meat;
        Vector3 at = teeth.position;
        List<Renderer> others = new List<Renderer>();
        foreach (GillaCorpse c in GillaCorpse.All)
        {
            if (c == null || warmed.Contains(c) || c.Ripped)
            {
                continue;
            }
            if ((c.MiddleNow - at).sqrMagnitude > 16f)
            {
                continue;
            }
            warmed.Add(c);
            c.SkinsOf(0, foundSkins, others);
            foreach ((int slot, Renderer skin) s in foundSkins)
            {
                GillaShreds.Warm(s.skin, meat);
            }
        }
        if (dummyWarm)
        {
            return;
        }
        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d == null || d.tearing == null || (d.Middle - at).sqrMagnitude > 16f)
            {
                continue;
            }
            dummyWarm = true;
            foreach (SkinnedMeshRenderer r in d.tearing.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r.enabled && r.name.StartsWith("Gilla_"))
                {
                    GillaShreds.Warm(r, meat);
                }
            }
            break;
        }
    }

    // A torn-off limb with a weight deep in the teeth.
    private bool LimbInTeeth(GillaCorpse c, int part)
    {
        if (part == 0 || teeth == null)
        {
            return false;
        }
        if ((c.MiddleNow - teeth.position).sqrMagnitude > 4f)
        {
            return false;
        }
        List<Rigidbody> rbs = c.WeightsOf(part);
        if (rbs == null)
        {
            return false;
        }
        foreach (Rigidbody rb in rbs)
        {
            if (rb == null)
            {
                continue;
            }
            Vector3 com = rb.worldCenterOfMass;
            // RECOVERY: unsure — the build's test reads Holds(com, -0.05) and a -0.2 teeth reach.
            if (Holds(com, -0.05f) && InTeeth(com) >= -0.2f)
            {
                return true;
            }
        }
        return false;
    }

    // A dummy a monster holds against the teeth: blasted there (its owner's call), and kept by the monster.
    private void HeldDummyToTeeth(MonsterPlayer monster, GillaDummy d)
    {
        if (d == null || !d.Alive || d.tearing == null || teeth == null)
        {
            return;
        }
        if ((d.Middle - teeth.position).sqrMagnitude > 3.24f)
        {
            return;
        }
        GillaWounds wounds = GillaWounds.On(d.tearing);
        if (wounds == null)
        {
            return;
        }
        wounds.Shapes(dummyShapes);
        foreach ((GoreSection section, Vector3 a, Vector3 b, float radius) s in dummyShapes)
        {
            for (int i = 0; i <= 4; i++)
            {
                Vector3 p = Vector3.Lerp(s.a, s.b, i / 4f);
                if (InTeeth(p) > -0.8f * s.radius)
                {
                    d.Blasted((teeth.position - d.Middle).normalized, 0);
                    monster.KeepsDummy(d);
                    return;
                }
            }
        }
    }

    // What you hold against the teeth: bitten piece by piece (told to the room, 251), the rest swallowed (250).
    private void HeldToTeeth(float dt)
    {
        if (teeth == null)
        {
            return;
        }
        MonsterPlayer monster = MonsterPlayer.Local;
        if (monster != null)
        {
            HeldDummyToTeeth(monster, monster.HeldDummyNow);
            HeldDummyToTeeth(monster, monster.SecondDummyNow);
        }
        NetworkApe local = NetworkApe.Local;
        int me = local != null ? local.PlayerId : PlayerRef.None.PlayerId;
        GillaCorpse.HeldBy(me, inHands);
        bool online = local != null && local.Object != null && local.Object.IsValid;
        foreach ((GillaCorpse corpse, int part, bool right) h in inHands)
        {
            GillaCorpse c = h.corpse;
            if (c == null || c.Recycling(h.part))
            {
                continue;
            }
            Transform thing = c.Thing(h.part);
            if (thing == null || (thing.position - teeth.position).sqrMagnitude > 3.24f)
            {
                continue;
            }
            Meal meal = MealOf(c, h.part);
            if (meal.skins.Count == 0)
            {
                continue;
            }
            if (!meal.loose && ReadyToEat(meal))
            {
                Begin(meal);
            }
            meal.right = h.right;
            if (meal.total <= 0)
            {
                continue;
            }
            if (!Look(meal, dt, 0.012f, out int s, out int p))
            {
                continue;
            }
            XRNode hand = h.right ? XRNode.RightHand : XRNode.LeftHand;
            if (meal.since >= 0.14f)
            {
                InputDevices.GetDeviceAtXRNode(hand).SendHapticImpulse(0, 0.85f, 0.1f);
            }
            else if (clock - meal.buzzed >= 0.05f)
            {
                meal.buzzed = clock;
                InputDevices.GetDeviceAtXRNode(hand).SendHapticImpulse(0, 0.3f, 0.07f);
            }
            GillaShreds.Skin skin = meal.skins[s];
            skin.chewed[p] = -5f;
            if (meal.total * 0.65f > meal.taken)
            {
                int what = (p | (skin.slot << 6)) & 0xFF;
                if (online)
                {
                    local.RPC_RecycleCorpse(c.Id, (byte)what, 251);
                }
                else
                {
                    Bitten(c.Id, what);
                }
            }
            else
            {
                if (online)
                {
                    local.RPC_RecycleCorpse(c.Id, (byte)h.part, 250);
                }
                else
                {
                    Eat(c.Id, h.part);
                }
            }
        }
    }

    // A bite of a body's skin piece (what: slot << 6 | piece), told by whoever holds it (RPC_RecycleCorpse 251).
    public void Bitten(int corpse, int what)
    {
        if (teeth == null)
        {
            return;
        }
        GillaCorpse c = GillaCorpse.Find(corpse);
        if (c == null)
        {
            return;
        }
        int slot = (what >> 6) & 3;
        // RECOVERY: unsure — the build bites the part the slot names when it's off the body, else the body.
        int part = slot != 0 && c.IsOff(slot) ? slot : 0;
        if (!c.Has(part))
        {
            return;
        }
        Transform thing = c.Thing(part);
        if (thing == null || (thing.position - teeth.position).sqrMagnitude > 16f)
        {
            return;
        }
        Meal meal = MealOf(c, part);
        if (meal.asked.Count <= 79)
        {
            meal.asked.Add((slot, what & 63));
        }
    }

    // The whole of it goes into the teeth: chewed down by Feed.
    private bool StartEating(GillaCorpse c, int part)
    {
        Meal meal = MealOf(c, part);
        if (meal.skins.Count == 0)
        {
            return false;
        }
        c.IntoTeeth(part);
        if (part == 0)
        {
            c.Chewed = true;
        }
        meal.loose = true;
        meal.since = 0f;
        meal.age = 0f;
        return true;
    }

    // Each meal chewed: bites asked for by the room, then (loose ones) pulled into the teeth and bitten down
    // to nothing, its weights shrinking with it; done, it's recycled.
    private void Feed(float dt)
    {
        if (teeth == null)
        {
            return;
        }
        float shrink = dt * 1.1f;
        for (int i = meals.Count - 1; i >= 0; i--)
        {
            Meal m = meals[i];
            if (m.body == null || !m.body.Has(m.part))
            {
                Over(m);
                meals.RemoveAt(i);
                continue;
            }
            if (!m.loose && !m.opened && m.asked.Count == 0)
            {
                Transform thing = m.body.Thing(m.part);
                // RECOVERY: unsure — the build's give-up distance for a meal not begun (4 m here).
                if (thing == null || (thing.position - teeth.position).sqrMagnitude > 16f)
                {
                    Over(m);
                    meals.RemoveAt(i);
                    continue;
                }
            }
            m.since += dt;
            if (m.loose)
            {
                m.body.KeepFor(4f);
            }
            if (!ReadyToEat(m))
            {
                continue;
            }
            if (m.asked.Count > 0)
            {
                Begin(m);
                while (m.asked.Count > 0)
                {
                    (int slot, int piece) ask = m.asked[0];
                    m.asked.RemoveAt(0);
                    int s = m.skins.FindIndex(x => x.slot == ask.slot);
                    if (s < 0)
                    {
                        continue;
                    }
                    GillaShreds.Skin skin = m.skins[s];
                    if (skin.gone == null || ask.piece >= skin.gone.Length || skin.gone[ask.piece])
                    {
                        continue;
                    }
                    Bite(m, s, ask.piece);
                }
            }
            if (!m.loose)
            {
                continue;
            }
            Begin(m);
            m.age += dt;
            m.body.KeepFor(4f);
            Spray(m);
            Pull(m, dt);
            if (m.age < 0.4f)
            {
                continue;
            }
            float late = m.since - 0.6f;
            float eager = Mathf.Clamp01(late);
            bool found = Look(m, dt, 0.35f * eager + 0.012f, out int bs, out int bp);
            if (!found && (late > 2.1f || m.age > 13f))
            {
                found = Closest(m, out bs, out bp);
            }
            if (late > 0.3f && m.slim > 0.35f)
            {
                m.slim = Mathf.Max(m.slim - shrink, 0.35f);
                if (clock - m.slimmed > 0.06f)
                {
                    m.slimmed = clock;
                    for (int w = 0; w < m.weights.Count; w++)
                    {
                        if (!m.weights[w].done)
                        {
                            Fit(m, w);
                        }
                    }
                }
            }
            if (found && m.since >= (m.age > 13f ? 0.05f : 0.14f))
            {
                Bite(m, bs, bp);
            }
            bool left = false;
            foreach (GillaShreds.Skin skin in m.skins)
            {
                if (skin.left >= 1)
                {
                    left = true;
                    break;
                }
            }
            if (!left)
            {
                foreach (Extra x in m.extras)
                {
                    if (!x.gone && x.worn && x.r != null && x.r.enabled)
                    {
                        left = true;
                        break;
                    }
                }
            }
            if (left)
            {
                continue;
            }
            meals.RemoveAt(i);
            foreach (Extra x in m.extras)
            {
                Take(m, x);
            }
            Over(m);
            m.body.Recycled(m.part);
            if (Application.isPlaying)
            {
                Vector3 up = transform.up;
                Blood.Burst(teeth.position + up * 0.3f, up, null, 0.8f);
                Wet(teeth.position, 1f, 0.72f);
            }
        }
    }

    // The piece most chewed at in the teeth's reach (its chewing grows as it's held there, fades out of it).
    private bool Look(Meal m, float dt, float reach, out int skin, out int piece)
    {
        skin = -1;
        piece = -1;
        // RECOVERY: unsure — the build's bite threshold for the chewing a piece builds up.
        float most = 1f;
        bool found = false;
        for (int s = 0; s < m.skins.Count; s++)
        {
            GillaShreds.Skin sk = m.skins[s];
            if (sk.left < 1 || sk.renderer == null || !sk.renderer.enabled || sk.layout == null || sk.gone == null)
            {
                continue;
            }
            for (int p = 0; p < sk.layout.pieces.Length; p++)
            {
                if (sk.gone[p])
                {
                    continue;
                }
                Matrix4x4 frame = sk.Frame(p);
                GillaShreds.Piece pc = sk.layout.pieces[p];
                float best = InTeeth(frame.MultiplyPoint3x4(pc.middle));
                if (pc.feel != null)
                {
                    for (int k = 0; k < pc.feel.Length; k++)
                    {
                        best = Mathf.Max(best, InTeeth(frame.MultiplyPoint3x4(pc.feel[k])));
                    }
                }
                if (best < -reach)
                {
                    sk.chewed[p] = Mathf.Max(sk.chewed[p] - dt * 0.5f, 0f);
                    continue;
                }
                float deep = Mathf.Clamp(best, 0f, 0.2f);
                sk.chewed[p] += (deep * 10f + 1f) * dt;
                if (sk.chewed[p] > most)
                {
                    most = sk.chewed[p];
                    skin = s;
                    piece = p;
                    found = true;
                }
            }
        }
        return found;
    }

    // The piece nearest the teeth, whatever its chewing.
    private bool Closest(Meal m, out int skin, out int piece)
    {
        skin = -1;
        piece = -1;
        float best = float.MinValue;
        for (int s = 0; s < m.skins.Count; s++)
        {
            GillaShreds.Skin sk = m.skins[s];
            if (sk.left < 1 || sk.layout == null || sk.gone == null)
            {
                continue;
            }
            for (int p = 0; p < sk.layout.pieces.Length; p++)
            {
                if (sk.gone[p])
                {
                    continue;
                }
                Vector3 at = sk.Frame(p).MultiplyPoint3x4(sk.layout.pieces[p].middle);
                float d = -(at - OnAxis(at, 0f)).sqrMagnitude;
                if (d > best)
                {
                    best = d;
                    skin = s;
                    piece = p;
                }
            }
        }
        return skin >= 0;
    }

    // A loose meal's weights drawn down into the teeth (over the hopper), box ones turned along them.
    private void Pull(Meal m, float dt)
    {
        float eager = Mathf.Clamp01(m.age / 0.4f);
        Vector3 over = hopper != null ? hopper.position : teeth.position;
        bool any = false;
        foreach (Weight w in m.weights)
        {
            if (w.done || w.rb == null || w.rb.isKinematic)
            {
                continue;
            }
            any = true;
            Draw(w.rb, over, eager, dt);
            if (w.shape is BoxCollider box && Over(w.rb.worldCenterOfMass))
            {
                Turn(w.rb, box, eager, dt);
            }
        }
        if (any)
        {
            return;
        }
        List<Rigidbody> rbs = m.body.WeightsOf(m.part);
        if (rbs == null)
        {
            return;
        }
        foreach (Rigidbody rb in rbs)
        {
            if (rb != null && !rb.isKinematic)
            {
                Draw(rb, over, eager, dt);
            }
        }
    }

    // A box's longest side turned along the teeth.
    private void Turn(Rigidbody rb, BoxCollider box, float eager, float dt)
    {
        Vector3 size = box.size;
        Vector3 local = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
        Vector3 longWay = rb.rotation * local;
        if (Vector3.Dot(longWay, axisWay) < 0f)
        {
            longWay = -longWay;
        }
        Vector3 twist = Vector3.Cross(longWay, axisWay);
        if (twist.sqrMagnitude < 1e-05f)
        {
            return;
        }
        // RECOVERY: unsure — the build's turn gain (0.04 appears with it).
        Vector3 torque = twist * 4f - rb.angularVelocity * 0.5f;
        rb.AddTorque(torque * Mathf.Min(eager * 5f * dt, 1f) / Mathf.Max(dt, 0.04f), ForceMode.Acceleration);
    }

    // Over the hopper's box (seen from above).
    private bool Over(Vector3 at)
    {
        if (hopper == null || hopperCorner == null)
        {
            return false;
        }
        Vector3 a = transform.InverseTransformPoint(hopper.position);
        Vector3 b = transform.InverseTransformPoint(hopperCorner.position);
        Vector3 p = transform.InverseTransformPoint(at);
        Vector3 lo = Vector3.Min(a, b);
        Vector3 hi = Vector3.Max(a, b);
        return p.x >= lo.x && p.x <= hi.x && p.z >= lo.z && p.z <= hi.z && p.y >= lo.y - 0.5f;
    }

    // A weight drawn toward the teeth, shaken as it's chewed.
    private void Draw(Rigidbody rb, Vector3 over, float eager, float dt)
    {
        if (dt <= 0f)
        {
            return;
        }
        Vector3 at = rb.worldCenterOfMass;
        Vector3 target = OnAxis(Over(at) ? at : over, 0.2f);
        float deep = InTeeth(at);
        Vector3 want = (target - at) * 4f;
        if (deep > -0.3f)
        {
            want += -transform.up * 0.1f;
        }
        want = Vector3.ClampMagnitude(want, 0.9f);
        // RECOVERY: unsure — the build's pull gain (0.81 with gravity held off) is read loosely here.
        Vector3 push = (want - rb.linearVelocity) * Mathf.Min(eager * dt * 8.1f, 1f) / dt;
        if (rb.useGravity)
        {
            push -= Physics.gravity * 0.8099999f;
        }
        if (deep > -0.25f)
        {
            float k = Mathf.Clamp01(deep + 0.25f);
            push += Random.insideUnitSphere * 9f * k;
            rb.AddTorque((Random.insideUnitSphere * 30f + axisWay * 6f) * dt * k, ForceMode.VelocityChange);
        }
        rb.AddForce(push, ForceMode.Acceleration);
    }

    // The teeth themselves, solid (a convex roller under the rotor), on while chewing.
    private void Knocks(bool on)
    {
        if (knock == null)
        {
            if (!on || teeth == null || axisLong <= 0f)
            {
                return;
            }
            GameObject go = new GameObject("Teeth");
            go.layer = 2;
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(axisFrom, Quaternion.LookRotation(axisWay, transform.up));
            knockMesh = Roller(0.165f, axisLong);
            knock = go.AddComponent<MeshCollider>();
            knock.convex = true;
            knock.sharedMesh = knockMesh;
            PhysicsMaterial mat = new PhysicsMaterial("Teeth");
            mat.dynamicFriction = 0.2f;
            mat.staticFriction = 0.2f;
            mat.bounciness = 0f;
            mat.frictionCombine = PhysicsMaterialCombine.Minimum;
            knock.sharedMaterial = mat;
        }
        knock.enabled = on;
    }

    // A roller mesh along +z: 14 around, both ends.
    private static Mesh Roller(float radius, float length)
    {
        const int around = 14;
        Vector3[] at = new Vector3[around * 2];
        for (int i = 0; i < around; i++)
        {
            float a = i * 2f * 3.141593f / around;
            Vector3 r = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
            at[i] = r;
            at[i + around] = r + Vector3.forward * length;
        }
        List<int> tris = new List<int>();
        for (int i = 0; i < around; i++)
        {
            int j = (i + 1) % around;
            tris.Add(i); tris.Add(j); tris.Add(i + around);
            tris.Add(j); tris.Add(j + around); tris.Add(i + around);
        }
        for (int i = 1; i < around - 1; i++)
        {
            tris.Add(0); tris.Add(i + 1); tris.Add(i);
            tris.Add(around); tris.Add(around + i); tris.Add(around + i + 1);
        }
        Mesh mesh = new Mesh { name = "Shredder_Teeth" };
        mesh.vertices = at;
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // Blood spurting from the teeth while a loose meal's chewed.
    private void Spray(Meal m)
    {
        if (m.spray != null || m.age < 0.4f || !Application.isPlaying || teeth == null)
        {
            return;
        }
        GameObject go = new GameObject("ShredderBlood");
        go.transform.SetParent(transform, false);
        go.transform.position = teeth.position + transform.up * 0.2f;
        m.spray = go.transform;
        bool whole = m.part == 0;
        float seconds = whole ? 4.5f : 1.4f;
        Blood.Spray(go.transform, transform.up, null, seconds, whole ? 60 : 30, whole ? 16 : 5, 0.8f);
        Destroy(go, seconds + 3f);
    }

    // A piece of skin bitten off: torn off the body as a chunk (skin outside, meat inside) with the cloth on it,
    // the weight under it shrunk, blood.
    private void Bite(Meal m, int s, int piece)
    {
        GillaShreds.Skin skin = m.skins[s];
        if (skin.layout == null)
        {
            return;
        }
        Material meat = Meat;
        if (!m.opened)
        {
            m.opened = true;
            if (m.part == 0)
            {
                m.body.Chewed = true;
            }
            GameObject keep = new GameObject("ShreddedLook");
            m.set = keep.AddComponent<GillaShardSet>();
            m.set.alive = 1;
        }
        while (m.looks.Count <= s)
        {
            m.looks.Add(null);
        }
        if (m.looks[s] == null)
        {
            m.looks[s] = GillaShatter.OwnLook(skin.outside, m.set);
        }
        skin.Open(meat, m.body.gameObject);
        Mesh mesh = skin.Loose(piece, out Vector3 centre, out int[] idx);
        if (mesh != null)
        {
            Material[] own = m.looks[s];
            Material[] mats = new Material[idx.Length];
            for (int i = 0; i < idx.Length; i++)
            {
                mats[i] = idx[i] >= 0 && own != null && idx[i] < own.Length ? own[idx[i]] : meat;
            }
            Morsel b = Chunk(m, "Shred", mesh, true, mats, centre, Quaternion.identity, Vector3.one);
            foreach (Cloth c in m.cloths)
            {
                Tear(m, c, (s << 8) | piece, b.go.transform);
            }
        }
        skin.Take(piece);
        m.since = 0f;
        m.taken++;
        foreach (Extra x in m.extras)
        {
            if (x.skin == s && x.piece == piece)
            {
                Take(m, x);
            }
        }
        if (m.weights.Count > 0 && s < m.weightOf.Count && piece < m.weightOf[s].Length && m.weightOf[s][piece] >= 0)
        {
            Refit(m, m.weightOf[s][piece]);
        }
        if (!Application.isPlaying)
        {
            return;
        }
        Vector3 at = OnAxis(centre, 0.05f);
        Vector3 up = transform.up;
        Blood.Chain(at + up * 0.1f, up + Random.insideUnitSphere * 0.7f, 14, 3, 1f);
        if (m.taken % 3 == 0)
        {
            Blood.Burst(at, up, null, 0.5f);
        }
        if (m.taken % 5 == 2)
        {
            GillaSplatter.Around(at + up * 0.1f, 0.4f, null);
        }
        Wet(at, 0.85f, Random.Range(0.62f, 0.8f));
    }

    // A chunk of a meal (a skin piece, a worn thing) as its own thing, falling through the teeth.
    private Morsel Chunk(Meal m, string name, Mesh mesh, bool own, Material[] looks, Vector3 at, Quaternion turned, Vector3 size)
    {
        GameObject go = new GameObject(name);
        go.layer = 2;
        go.transform.SetPositionAndRotation(at, turned);
        go.transform.localScale = size;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = looks;
        r.shadowCastingMode = ShadowCastingMode.Off;
        GillaShard shard = go.AddComponent<GillaShard>();
        shard.mesh = own ? mesh : null;
        shard.set = m.set;
        if (m.set != null)
        {
            m.set.alive++;
        }
        Morsel b = new Morsel
        {
            go = go,
            mesh = mesh,
            ownsMesh = own,
            from = at,
            dropFrom = at,
            turned = turned,
            dropTurned = turned,
            scale = size,
            thuds = m.body != null ? m.body.DropSounds : null,
        };
        Lay(b);
        if (own && Application.isPlaying)
        {
            int id = mesh.GetInstanceID();
            b.baked = GillaThreads.Run(() =>
            {
                Physics.BakeMesh(id, true);
                return true;
            });
        }
        morsels.Add(b);
        return b;
    }

    // A worn thing (a hat, glasses) comes off with the piece it was on.
    private void Take(Meal m, Extra x)
    {
        if (x.gone)
        {
            return;
        }
        x.gone = true;
        Renderer r = x.r;
        if (r == null || !r.enabled || !r.gameObject.activeInHierarchy)
        {
            return;
        }
        Mesh mesh = GillaShreds.MeshOf(r);
        if (mesh == null || (x.worn && !(r is MeshRenderer)))
        {
            return;
        }
        if (m.set != null)
        {
            Material[] looks = GillaShatter.OwnLook(r.sharedMaterials, m.set);
            Chunk(m, "ShredWorn", mesh, false, looks, r.transform.position, r.transform.rotation, r.transform.lossyScale);
        }
        r.enabled = false;
    }

    // The cloth over a skin piece torn off with it (key: skin << 8 | piece), onto the chunk on.
    private void Tear(Meal m, Cloth c, int key, Transform on)
    {
        if (c.r == null || c.tris == null)
        {
            return;
        }
        bool any = false;
        for (int sub = 0; sub < c.owner.Length && !any; sub++)
        {
            foreach (int o in c.owner[sub])
            {
                if (o == key)
                {
                    any = true;
                    break;
                }
            }
        }
        if (!any)
        {
            return;
        }
        Own(m, c);
        if (c.looks == null && m.set != null)
        {
            c.looks = GillaShatter.OwnLook(c.outside, m.set);
        }
        Mesh baked = new Mesh();
        c.r.BakeMesh(baked, true);
        Vector3[] world = baked.vertices;
        GillaShreds.Kill(baked);
        Matrix4x4 into = on.worldToLocalMatrix * c.r.transform.localToWorldMatrix;
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        Dictionary<int, int> map = new Dictionary<int, int>();
        List<int>[] subTris = new List<int>[c.tris.Length];
        List<Material> mats = new List<Material>();
        for (int sub = 0; sub < c.tris.Length; sub++)
        {
            int[] tris = c.tris[sub];
            int[] owner = c.owner[sub];
            List<int> keep = new List<int>(tris.Length);
            List<int> off = new List<int>();
            List<int> keepOwner = new List<int>(owner.Length);
            for (int t = 0; t < owner.Length; t++)
            {
                if (owner[t] == key)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int v = tris[t * 3 + k];
                        if (v >= world.Length)
                        {
                            continue;
                        }
                        if (!map.TryGetValue(v, out int nv))
                        {
                            nv = verts.Count;
                            map[v] = nv;
                            verts.Add(into.MultiplyPoint3x4(world[v]));
                            uvs.Add(c.photo != null && v < c.photo.Length ? c.photo[v] : Vector2.zero);
                        }
                        off.Add(nv);
                    }
                }
                else
                {
                    keep.Add(tris[t * 3]);
                    keep.Add(tris[t * 3 + 1]);
                    keep.Add(tris[t * 3 + 2]);
                    keepOwner.Add(owner[t]);
                }
            }
            c.tris[sub] = keep.ToArray();
            c.owner[sub] = keepOwner.ToArray();
            if (c.mine != null && sub < c.mine.subMeshCount)
            {
                c.mine.SetTriangles(c.tris[sub], sub, false);
            }
            if (off.Count >= 3 && off.Count % 3 == 0)
            {
                subTris[sub] = off;
                Material[] looks = c.looks ?? c.outside;
                mats.Add(looks != null && sub < looks.Length ? looks[sub] : null);
            }
        }
        if (verts.Count < 3 || mats.Count == 0)
        {
            return;
        }
        Mesh torn = new Mesh { name = "Shred_Cloth" };
        torn.SetVertices(verts);
        torn.SetUVs(0, uvs);
        torn.subMeshCount = mats.Count;
        int at = 0;
        foreach (List<int> l in subTris)
        {
            if (l != null)
            {
                torn.SetTriangles(l, at++);
            }
        }
        torn.RecalculateNormals();
        torn.RecalculateBounds();
        GameObject go = new GameObject("ShredCloth");
        go.layer = 2;
        go.transform.SetParent(on, false);
        go.AddComponent<MeshFilter>().sharedMesh = torn;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = mats.ToArray();
        r.shadowCastingMode = ShadowCastingMode.Off;
        GillaOwnMeshes.Own(on.gameObject, torn);
    }

    private void Refit(Meal m, int which)
    {
        if (which < 0 || which >= m.weights.Count)
        {
            return;
        }
        m.weights[which].left--;
        Fit(m, which);
    }

    // A weight's collider fitted to the skin left on it; none left, it's let go (and its joints with it).
    private void Fit(Meal m, int which)
    {
        Weight w = m.weights[which];
        if (w.done || w.rb == null)
        {
            return;
        }
        if (w.left >= 1)
        {
            bool any = false;
            Bounds b = default;
            Matrix4x4 into = w.rb.transform.worldToLocalMatrix;
            for (int s = 0; s < m.skins.Count && s < m.weightOf.Count; s++)
            {
                GillaShreds.Skin skin = m.skins[s];
                if (skin.layout == null || skin.gone == null)
                {
                    continue;
                }
                int[] of = m.weightOf[s];
                for (int p = 0; p < of.Length; p++)
                {
                    if (of[p] != which || skin.gone[p])
                    {
                        continue;
                    }
                    Vector3 at = into.MultiplyPoint3x4(skin.Frame(p).MultiplyPoint3x4(skin.layout.pieces[p].middle));
                    if (!any)
                    {
                        b = new Bounds(at, Vector3.zero);
                        any = true;
                    }
                    else
                    {
                        b.Encapsulate(at);
                    }
                }
            }
            if (!any)
            {
                return;
            }
            float slim = m.slim;
            if (w.shape is SphereCollider sphere)
            {
                Vector3 e = b.extents;
                sphere.center = b.center;
                sphere.radius = Mathf.Max(w.round * slim, (e.x + e.y + e.z) / 3f * 0.9f * slim);
            }
            else if (w.shape is CapsuleCollider capsule)
            {
                capsule.center = b.center;
                capsule.radius = w.round * slim;
                capsule.height = Mathf.Max(w.tall * slim, capsule.radius * 2f);
            }
            else if (w.shape is BoxCollider box)
            {
                box.center = b.center;
                box.size = Vector3.Max(b.size * slim, Vector3.one * 0.02f);
            }
            if (w.root && m.part == 0)
            {
                m.body.FitBox(b, true, slim);
            }
            return;
        }
        w.done = true;
        Let(m, w.rb);
        if (w.shape != null)
        {
            w.shape.enabled = false;
        }
        foreach (Weight o in m.weights)
        {
            if (o.rb == null || o == w)
            {
                continue;
            }
            foreach (Joint j in o.rb.GetComponents<Joint>())
            {
                if (j.connectedBody == w.rb)
                {
                    GillaShreds.Kill(j);
                }
            }
        }
        if (w.root)
        {
            m.body.FitBox(default, false, 1f);
        }
        else if (m.loose)
        {
            w.rb.isKinematic = true;
        }
    }

    // What leans on a weight let go: its skins and cloth reskinned off it.
    private void Let(Meal m, Rigidbody rb)
    {
        Material meat = Meat;
        foreach (GillaShreds.Skin s in m.skins)
        {
            if (s.renderer == null || !s.renderer.enabled || !s.Built)
            {
                continue;
            }
            if (s.On || s.Leans(rb))
            {
                s.Open(meat, m.body.gameObject);
                s.Let(rb);
            }
        }
        foreach (Cloth c in m.cloths)
        {
            Let(m, c, rb);
        }
    }

    private static void Let(Meal m, Cloth c, Rigidbody rb)
    {
        SkinnedMeshRenderer smr = c.r;
        if (smr == null || smr.sharedMesh == null)
        {
            return;
        }
        Transform[] bones = smr.bones;
        bool[] dead = new bool[bones.Length];
        bool any = false;
        for (int b = 0; b < bones.Length; b++)
        {
            if (bones[b] != null && bones[b].GetComponentInParent<Rigidbody>() == rb)
            {
                dead[b] = true;
                any = true;
            }
        }
        if (!any)
        {
            return;
        }
        BoneWeight[] weights = smr.sharedMesh.boneWeights;
        bool uses = false;
        foreach (BoneWeight w in weights)
        {
            if (GillaShreds.Lost(dead, w.boneIndex0) || GillaShreds.Lost(dead, w.boneIndex1) || GillaShreds.Lost(dead, w.boneIndex2) || GillaShreds.Lost(dead, w.boneIndex3))
            {
                uses = true;
                break;
            }
        }
        if (!uses)
        {
            return;
        }
        Own(m, c);
        Mesh mine = c.mine;
        Vector3[] verts = mine.vertices;
        Vector3[] normals = mine.normals;
        weights = mine.boneWeights;
        Matrix4x4[] poses = GillaShreds.Poses(bones, mine.bindposes);
        if (GillaShreds.Shift(poses, dead, verts, normals, weights, 0, verts.Length, -1, GillaShreds.Reach(smr)))
        {
            mine.SetVertices(verts, 0, verts.Length, (MeshUpdateFlags)9);
            mine.SetNormals(normals, 0, normals.Length, (MeshUpdateFlags)9);
            mine.boneWeights = weights;
        }
    }

    // A cloth on its own copy of its mesh (kept by the body).
    private static void Own(Meal m, Cloth c)
    {
        if (c.mine != null || c.r == null)
        {
            return;
        }
        c.mine = Instantiate(c.r.sharedMesh);
        c.mine.name = "Shred_Cloth";
        c.r.sharedMesh = c.mine;
        if (m.body != null)
        {
            if (!m.body.TryGetComponent(out GillaOwnMeshes own))
            {
                own = m.body.gameObject.AddComponent<GillaOwnMeshes>();
            }
            own.meshes.Add(c.mine);
        }
    }

    // A meal's done with: its skins let go of their layouts, its shard set told.
    private static void Over(Meal m)
    {
        foreach (GillaShreds.Skin s in m.skins)
        {
            s.Done();
        }
        if (m.set != null)
        {
            m.set.Gone();
        }
        m.set = null;
    }

    // 40 ways over a sphere (a Fibonacci spiral).
    private static Vector3[] Ways()
    {
        Vector3[] all = new Vector3[40];
        for (int i = 0; i < all.Length; i++)
        {
            float y = 1f - (i + 0.5f) / 20f;
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            float a = i * 2.39996f;
            all[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        }
        return all;
    }

    // How a chunk lies (flattest way down): its half size and middle that way.
    private void Lay(Morsel b)
    {
        Vector3[] at;
        if (b.mesh != null && b.mesh.isReadable)
        {
            at = b.mesh.vertices;
        }
        else
        {
            Bounds bb = b.mesh != null ? b.mesh.bounds : new Bounds(Vector3.zero, Vector3.one * 0.1f);
            at = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                at[i] = bb.center + Vector3.Scale(bb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            }
        }
        for (int i = 0; i < at.Length; i++)
        {
            at[i] = Vector3.Scale(at[i], b.scale);
        }
        float best = float.MaxValue;
        Quaternion lie = Quaternion.identity;
        foreach (Vector3 w in ways)
        {
            float tall = Across(at, w, out _);
            if (tall < best)
            {
                best = tall;
                lie = Quaternion.FromToRotation(w, Vector3.up);
            }
        }
        float wide = float.MaxValue;
        Quaternion yaw = Quaternion.identity;
        for (int k = 0; k < 12; k++)
        {
            Quaternion q = Quaternion.AngleAxis(k * 15f, Vector3.up);
            Quaternion all = q * lie;
            float x = Across(at, Quaternion.Inverse(all) * Vector3.right, out _);
            if (x < wide)
            {
                wide = x;
                yaw = q;
            }
        }
        lie = yaw * lie;
        if (Random.value < 0.35f)
        {
            // RECOVERY: unsure — the build's tilt for a chunk that doesn't lie flat.
            lie = Quaternion.AngleAxis(Random.Range(-25f, 25f), Vector3.forward) * lie;
        }
        Quaternion back = Quaternion.Inverse(lie);
        float hx = Across(at, back * Vector3.right, out float mx);
        float hy = Across(at, back * Vector3.up, out float my);
        float hz = Across(at, back * Vector3.forward, out float mz);
        b.lie = lie;
        b.half = new Vector3(hx, hy, hz) * 0.5f;
        b.middle = new Vector3(mx, my, mz);
    }

    private static float Across(Vector3[] at, Vector3 way, out float middle)
    {
        float lo = float.MaxValue;
        float hi = float.MinValue;
        foreach (Vector3 v in at)
        {
            float d = Vector3.Dot(v, way);
            lo = Mathf.Min(lo, d);
            hi = Mathf.Max(hi, d);
        }
        if (lo > hi)
        {
            middle = 0f;
            return 0f;
        }
        middle = (lo + hi) * 0.5f;
        return hi - lo;
    }

    // ---------------------------------------------------------------- the belt (the belt kind)

    private float Run
    {
        get
        {
            float run = Length;
            if (spout != null && beltC != null)
            {
                run += Vector3.Distance(spout.position, beltC.position);
            }
            return run;
        }
    }

    private Vector3 OnRun(float s)
    {
        float length = Length;
        if (s <= length || spout == null || beltC == null)
        {
            return OnBelt(s);
        }
        Vector3 to = spout.position - beltC.position;
        float far = to.magnitude;
        if (far < 1e-05f)
        {
            return beltC.position;
        }
        return beltC.position + to * Mathf.Clamp01((s - length) / far);
    }

    // A chunk's pose riding the belt (tilted to the belt under it, lying flat, across at its side).
    private void PoseOnBelt(Morsel b, out Vector3 at, out Quaternion turned)
    {
        float reach = Mathf.Max(b.half.z * 0.7f, 1e-05f);
        Vector3 back = OnRun(b.along - reach);
        Vector3 front = OnRun(b.along + reach);
        Vector3 way = front - back;
        if (way.sqrMagnitude < 1e-05f)
        {
            way = beltB != null && beltA != null ? beltB.position - beltA.position : transform.forward;
        }
        Quaternion on = Quaternion.LookRotation(way.normalized, transform.up);
        turned = on * b.lie;
        Vector3 mid = OnRun(b.along);
        at = mid + on * new Vector3(b.side, b.over + b.half.y + 0.004f, 0f) - on * b.middle;
    }

    // Room on the belt where it drops: nine slots across and along, the first clear of other chunks.
    private void Room(Morsel b)
    {
        // RECOVERY: unsure — the build's belt width and slot spacing (0.2 m, 0.09 m along).
        const float width = 0.2f;
        float best = float.MinValue;
        float bestSide = 0f;
        float bestAlong = 0.1f;
        for (int k = 0; k < 9; k++)
        {
            float side = ((k % 3) - 1) * width * 0.8f * 0.5f;
            float along = 0.1f + (k / 3) * 0.09f;
            float clear = float.MaxValue;
            foreach (Morsel o in morsels)
            {
                if (o == b || o.step != 2)
                {
                    continue;
                }
                float d = new Vector2(o.side - side, o.along - along).magnitude - (o.half.x + b.half.x);
                clear = Mathf.Min(clear, d);
            }
            if (clear > 0.03f)
            {
                bestSide = side;
                bestAlong = along;
                break;
            }
            if (clear > best)
            {
                best = clear;
                bestSide = side;
                bestAlong = along;
            }
        }
        b.side = bestSide;
        b.along = bestAlong;
        b.startAlong = bestAlong;
        b.over = 0f;
    }

    // Chunks falling through the teeth: chewed away in the pit, else onto the belt and off its spout.
    private void Carry(float dt)
    {
        bool beltKind = beltA != null && beltB != null && beltC != null;
        int riding = 0;
        for (int i = morsels.Count - 1; i >= 0; i--)
        {
            Morsel b = morsels[i];
            if (b.go == null)
            {
                morsels.RemoveAt(i);
                continue;
            }
            b.t += dt;
            if (!beltKind)
            {
                if (Chewed(b, b.t))
                {
                    morsels.RemoveAt(i);
                }
                continue;
            }
            Transform t = b.go.transform;
            switch (b.step)
            {
                case 0:
                {
                    if (b.t <= dt * 1.5f)
                    {
                        Room(b);
                    }
                    float k = Mathf.Clamp01(b.t / 0.24f);
                    PoseOnBelt(b, out Vector3 at, out Quaternion turned);
                    t.position = Vector3.Lerp(b.dropFrom, at, k * k);
                    t.rotation = Quaternion.Slerp(b.dropTurned, turned, k);
                    if (k >= 1f)
                    {
                        b.step = 2;
                        b.t = 0f;
                    }
                    break;
                }
                case 2:
                {
                    riding++;
                    b.along += beltSpeed * dt;
                    if (b.along >= Run || riding > 48)
                    {
                        Off(b);
                        break;
                    }
                    PoseOnBelt(b, out Vector3 at, out Quaternion turned);
                    t.SetPositionAndRotation(at, turned);
                    break;
                }
                case 4:
                {
                    // RECOVERY: unsure — the build's lie time and shrink (22 s, 0.8 s).
                    if (b.t < 22f)
                    {
                        break;
                    }
                    float k = Mathf.Clamp01((b.t - 22f) / 0.8f);
                    if (b.body != null && !b.body.isKinematic)
                    {
                        b.body.isKinematic = true;
                    }
                    t.localScale = b.scale * (1f - k);
                    if (k >= 1f)
                    {
                        GillaShreds.Kill(b.go);
                        morsels.RemoveAt(i);
                    }
                    break;
                }
            }
        }
    }

    // A chunk flung off the belt's end: solid now, thudding when it lands, maybe bleeding.
    private void Off(Morsel b)
    {
        b.step = 4;
        b.t = 0f;
        GameObject go = b.go;
        Vector3 aim = spoutAim != null && spout != null ? spoutAim.position - spout.position : transform.forward;
        aim = aim.sqrMagnitude > 1e-05f ? aim.normalized : transform.forward;
        bool solid = b.ownsMesh && b.mesh != null && b.mesh.isReadable && b.mesh.vertexCount >= 4 && (b.baked == null || b.baked.IsCompleted);
        MeshCollider col = go.AddComponent<MeshCollider>();
        col.convex = true;
        col.sharedMesh = solid ? b.mesh : Crate(b.mesh != null ? b.mesh.bounds : new Bounds(Vector3.zero, Vector3.one * 0.1f));
        Rigidbody rb = go.AddComponent<Rigidbody>();
        Vector3 size = b.half * 2f;
        rb.mass = Mathf.Clamp(size.x * size.y * size.z * 800f, 0.2f, 2.5f);
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.8f;
        rb.maxDepenetrationVelocity = 2f;
        Vector3 side = Vector3.Cross(transform.up, aim);
        rb.linearVelocity = aim * Random.Range(1.1f, 1.6f) + side * Random.Range(-0.35f, 0.35f);
        rb.angularVelocity = Random.insideUnitSphere * 6f;
        b.body = rb;
        TornPiece thud = go.AddComponent<TornPiece>();
        thud.dropSounds = b.thuds;
        if (Random.value < 0.35f)
        {
            thud.BleedsFrom(go.transform.position);
        }
        if (Random.value < 0.5f)
        {
            Blood.Chain(go.transform.position + Vector3.up * 0.2f, aim, 6, 1, 1f);
        }
        if (Random.value < 0.2f && Physics.Raycast(go.transform.position, Vector3.down, out RaycastHit hit, 4f, Solid, QueryTriggerInteraction.Ignore))
        {
            GillaSplatter.Around(hit.point + hit.normal * 0.05f, 0.5f, null);
        }
    }

    private static readonly int[] CrateTris =
    {
        0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4,
        2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5,
    };

    // A box hull for a chunk whose own mesh can't be solid.
    private static Mesh Crate(Bounds b)
    {
        Vector3[] at = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            at[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        }
        Mesh mesh = new Mesh { name = "Shred_Hull" };
        mesh.vertices = at;
        mesh.triangles = CrateTris;
        mesh.RecalculateBounds();
        return mesh;
    }

    // Everything being eaten let go (its bodies recycled), every chunk gone.
    private void StopEating()
    {
        foreach (Meal m in meals)
        {
            bool recycle = m.loose && m.body != null && m.body.Has(m.part);
            Over(m);
            if (recycle && gameObject.scene.isLoaded)
            {
                m.body.Recycled(m.part);
            }
        }
        meals.Clear();
        foreach (Morsel b in morsels)
        {
            if (b.go != null)
            {
                GillaShreds.Kill(b.go);
            }
        }
        morsels.Clear();
        if (knock != null)
        {
            knock.enabled = false;
        }
    }

    private void ClearTeeth()
    {
        StopEating();
        if (knock != null)
        {
            GillaShreds.Kill(knock.sharedMaterial);
        }
        GillaShreds.Kill(knockMesh);
    }

    // ---------------------------------------------------------------- the pit (two rollers)

    public bool Pit => rotorB != null;

    private void PitAwake()
    {
        if (rotorB == null && rotor != null && rotor.parent != null)
        {
            // RECOVERY: unsure — the scene's shredder was saved without Rotor B; its second roller's found beside the first.
            Transform b = rotor.parent.Find("RollerB");
            if (b != null && b != rotor)
            {
                rotorB = b;
            }
        }
        if (rotorB != null)
        {
            rotorBRest = rotorB.localRotation;
        }
    }

    private void PitSetup()
    {
        if (rotorB == null || rotor == null)
        {
            return;
        }
        Axis();
        Vector3 axisWorld = rotor.TransformDirection(rotorAxis);
        float side = Vector3.Dot(Vector3.Cross(axisWorld, transform.up), rotorB.position - rotor.position);
        spin = side >= 0f ? 1f : -1f;
        if (Application.isPlaying)
        {
            Hulls();
        }
    }

    // Each roller's solid hull: a kinematic roller turned with it.
    private void Hulls()
    {
        if (hulled)
        {
            return;
        }
        hulled = true;
        Make(rotor, 1f);
        Make(rotorB, -1f);

        void Make(Transform roller, float hand)
        {
            if (roller == null)
            {
                return;
            }
            Vector3 from = roller.TransformPoint(rodFrom);
            Vector3 to = roller.TransformPoint(rodTo);
            Vector3 way = to - from;
            if (way.sqrMagnitude < 1e-05f)
            {
                return;
            }
            GameObject go = new GameObject("Hull");
            go.transform.SetParent(transform, false);
            Quaternion rest = Quaternion.LookRotation(way, transform.up);
            go.transform.SetPositionAndRotation(from, rest);
            // RECOVERY: unsure — Hull Radius wasn't saved in the scene; unset, the roller's own size is used.
            float radius = hullRadius > 0f ? hullRadius : Mathf.Min(tip, 0.24f);
            MeshCollider col = go.AddComponent<MeshCollider>();
            col.convex = true;
            col.sharedMesh = Roller(radius, way.magnitude);
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            hulls.Add((rb, rest, way.normalized, hand));
        }
    }

    private void PitTurn()
    {
        if (rotorB == null || rotor == null)
        {
            return;
        }
        rotor.localRotation = rotorRest * Quaternion.AngleAxis(spin * turned, rotorAxis);
        rotorB.localRotation = rotorBRest * Quaternion.AngleAxis(-spin * turned, rotorAxis);
        foreach ((Rigidbody body, Quaternion rest, Vector3 way, float hand) h in hulls)
        {
            if (h.body != null)
            {
                h.body.MoveRotation(Quaternion.AngleAxis(h.hand * spin * turned, h.way) * h.rest);
            }
        }
    }

    // The pit's teeth: the line between both rollers.
    private void PitAxis(ref Vector3 to)
    {
        Vector3 bFrom = rotorB.TransformPoint(rodFrom);
        Vector3 bTo = rotorB.TransformPoint(rodTo);
        if (Vector3.Dot(bTo - bFrom, to - axisFrom) < 0f)
        {
            Vector3 swap = bFrom;
            bFrom = bTo;
            bTo = swap;
        }
        axisFrom = (axisFrom + bFrom) * 0.5f;
        to = (to + bTo) * 0.5f;
    }

    // A pit-chewed chunk: pulled down between the rollers, turning and shrinking away.
    private bool Chewed(Morsel b, float t)
    {
        float k = t / 0.9f;
        Transform tr = b.go.transform;
        Vector3 down = OnAxis(b.dropFrom, 0.1f) - transform.up * 0.1f;
        tr.position = Vector3.Lerp(b.dropFrom, down, Mathf.Clamp01(k)) + Random.insideUnitSphere * 0.025f;
        tr.rotation = Quaternion.AngleAxis(workTurn * 0.6f * t * 0.35f, axisWay) * b.dropTurned;
        tr.localScale = b.scale * Mathf.Max(1f - 0.92f * k * k, 0f);
        if (k < 1f)
        {
            return false;
        }
        Wet(b.dropFrom, 0.7f, Random.Range(0.6f, 0.75f));
        if (Random.value < 0.4f)
        {
            Blood.Chain(b.dropFrom + transform.up * 0.2f, transform.up + Random.insideUnitSphere * 0.5f, 10, 2, 1f);
        }
        Flesh(Random.Range(1, 3));
        GillaShreds.Kill(b.go);
        return true;
    }

    // Little bits spat back up out of the pit.
    private void Spit()
    {
        for (int i = riders.Count - 1; i >= 0; i--)
        {
            Rider r = riders[i];
            if (r.go == null)
            {
                riders.RemoveAt(i);
                continue;
            }
            if (Time.time < r.startAt)
            {
                continue;
            }
            riders.RemoveAt(i);
            Vector3 up = transform.up;
            Vector3 at = teeth.position + axisWay * (Random.Range(-0.35f, 0.35f) * axisLong) + up * 0.15f;
            r.go.transform.position = at;
            r.go.SetActive(true);
            GillaPropDebris.Loose(r.go, up * Random.Range(2.2f, 4f) + Random.insideUnitSphere * 1.3f);
            if (r.flesh && Random.value < 0.4f)
            {
                Blood.Chain(at, up + Random.insideUnitSphere * 0.4f, 8, 1, 1f);
            }
            if (r.clatter != null && r.clatter.Length > 0 && Time.time - clatteredAt >= 0.15f)
            {
                clatteredAt = Time.time;
                Sfx.Play(r.clatter, at, 0.9f, 0.9f, 1.1f);
            }
        }
    }

    // You in the pit: a monster's thrown back out; an ape's arm in the rollers is torn off, its middle killed.
    private void PitYou(KillCam kc)
    {
        if (kc == null || kc.head == null || kc.Busy || teeth == null)
        {
            return;
        }
        Vector3 up = transform.up;
        Vector3 middle = kc.head.position - up * kc.heldEyesOver * kc.transform.lossyScale.y;
        if (MonsterPlayer.IsMonster)
        {
            if (Deep(middle, 0.3f) && Time.time - youThrownAt > 1f)
            {
                youThrownAt = Time.time;
                Vector3 away = middle - (hopper != null ? hopper.position : teeth.position);
                away = Vector3.ProjectOnPlane(away, up);
                away = away.sqrMagnitude > 1e-05f ? away.normalized : transform.forward;
                kc.Shoved(away * 6f + up * 1.5f);
            }
            return;
        }
        Dismemberment body = PitBody();
        GillaWounds wounds = body != null ? GillaWounds.On(body) : null;
        if (wounds == null)
        {
            if (Deep(middle, 0.2f) || Deep(kc.head.position, 0.1f))
            {
                PitKill(kc);
            }
            return;
        }
        wounds.Shapes(youShapes);
        foreach ((GoreSection section, Vector3 a, Vector3 b, float radius) s in youShapes)
        {
            for (int i = 0; i <= 4; i++)
            {
                Vector3 p = Vector3.Lerp(s.a, s.b, i / 4f);
                if (!Deep(p, s.radius))
                {
                    continue;
                }
                if (s.section == GoreSection.ArmL)
                {
                    PitArm(true);
                }
                else if (s.section == GoreSection.ArmR)
                {
                    PitArm(false);
                }
                else
                {
                    PitKill(kc);
                    return;
                }
                break;
            }
        }
    }

    // In the hopper and down near the rollers.
    private bool Deep(Vector3 world, float reach)
    {
        if (!Holds(world, reach))
        {
            return false;
        }
        return Vector3.Dot(world - teeth.position, transform.up) < deepOver + reach;
    }

    private void PitArm(bool left)
    {
        float at = left ? tornLeftAt : tornRightAt;
        if (Time.time - at < 2f)
        {
            return;
        }
        if (left)
        {
            tornLeftAt = Time.time;
        }
        else
        {
            tornRightAt = Time.time;
        }
        NetworkApe.Crushed(teeth.position + transform.up * 0.3f, transform.up);
        NetworkApe.TearYou(left ? ApePart.ArmL : ApePart.ArmR);
    }

    private void PitKill(KillCam kc)
    {
        Vector3 up = transform.up;
        NetworkApe.Crushed(teeth.position + up * 0.25f, up);
        kc.Blasted(-up, kc.punchesToKill, false);
    }

    // Your own torn body (the copy that tears).
    private static Dismemberment PitBody()
    {
        NetworkBootstrap nb = NetworkBootstrap.Instance;
        if (nb == null || nb.tearing == null || nb.tearing.copies == null)
        {
            return null;
        }
        foreach (Dismemberment d in nb.tearing.copies)
        {
            if (d != null && d.isActiveAndEnabled && d.spawnPieces)
            {
                return d;
            }
        }
        return null;
    }

    // ---------------------------------------------------------------- life

    private void OnEnable()
    {
        Instance = this;
        if (Application.isPlaying)
        {
            Setup();
        }
    }

    private void OnDisable()
    {
        if (Instance == this)
        {
            Instance = null;
        }
        if (humSource != null)
        {
            humSource.Stop();
        }
        if (grindSource != null)
        {
            grindSource.Stop();
        }
        StopEating();
    }

    private void Setup()
    {
        if (setUp)
        {
            return;
        }
        setUp = true;
        if (belt != null)
        {
            beltMat = belt.material;
            MeshFilter mf = belt.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                beltUvPerMetre = UvPerMetre(mf.sharedMesh, belt.transform, beltA, beltB);
            }
        }
        if (cleat != null)
        {
            cleatTurn = cleat.transform.rotation;
            cleat.SetActive(false);
            float length = Length;
            int n = length > 0f ? Mathf.FloorToInt(length / Mathf.Max(cleatStep, 0.1f)) : 0;
            for (int i = 0; i < n; i++)
            {
                GameObject c = Instantiate(cleat, transform);
                c.name = "Cleat " + i;
                c.SetActive(true);
                foreach (Collider col in c.GetComponentsInChildren<Collider>())
                {
                    Destroy(col);
                }
                cleats.Add(c.transform);
            }
        }
        humSource = Loop("Hum", hum, humVolume, 0.8f, 16f);
        grindSource = Loop("Grind", null, grindVolume, 1.2f, 20f);
        PitSetup();
    }

    // How far the belt's texture runs per metre along A -> B (its uv's way along the belt).
    public static float UvPerMetre(Mesh mesh, Transform on, Transform a, Transform b)
    {
        if (mesh == null || on == null || a == null || b == null || !mesh.isReadable)
        {
            return 0f;
        }
        Vector3 way = b.position - a.position;
        if (way.sqrMagnitude < 1e-05f)
        {
            return 0f;
        }
        way.Normalize();
        Vector3[] at = mesh.vertices;
        Vector2[] uv = mesh.uv;
        if (uv == null || uv.Length != at.Length || at.Length < 2)
        {
            return 0f;
        }
        float sum = 0f;
        float weight = 0f;
        int[] tris = mesh.triangles;
        for (int t = 0; t + 2 < tris.Length; t += 3)
        {
            for (int k = 0; k < 3; k++)
            {
                int i = tris[t + k];
                int j = tris[t + (k + 1) % 3];
                float along = Vector3.Dot(on.TransformPoint(at[j]) - on.TransformPoint(at[i]), way);
                if (Mathf.Abs(along) < 0.01f)
                {
                    continue;
                }
                float dv = uv[j].y - uv[i].y;
                if (Mathf.Abs(dv) < 0.02f * Mathf.Abs(along) && Mathf.Abs(uv[j].x - uv[i].x) > Mathf.Abs(dv))
                {
                    dv = uv[j].x - uv[i].x;
                }
                sum += dv / along * Mathf.Abs(along);
                weight += Mathf.Abs(along);
            }
        }
        // RECOVERY: unsure — the build's fallback (-0.3 uv/m) and cut-off (0.05) for a belt it can't read.
        if (weight < 0.05f)
        {
            return -0.3f;
        }
        return sum / weight;
    }

    // A looping sound at the teeth.
    private AudioSource Loop(string name, AudioClip clip, float volume, float near, float far)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(teeth != null ? teeth : transform, false);
        AudioSource s = go.AddComponent<AudioSource>();
        s.clip = clip;
        GillaAudioVolume.Route(s);
        s.loop = clip != null;
        s.playOnAwake = false;
        s.volume = volume;
        s.spatialBlend = 1f;
        s.minDistance = near;
        s.maxDistance = far;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.dopplerLevel = 0f;
        if (clip != null)
        {
            s.pitch = 0.78f;
            s.time = Random.value * clip.length;
            s.Play();
        }
        return s;
    }

    private float Length
    {
        get
        {
            if (beltA == null || beltB == null || beltC == null)
            {
                return 0f;
            }
            return Vector3.Distance(beltA.position, beltB.position) + Vector3.Distance(beltB.position, beltC.position);
        }
    }

    private Vector3 OnBelt(float s)
    {
        if (beltA == null || beltB == null || beltC == null)
        {
            return transform.position;
        }
        float first = Vector3.Distance(beltA.position, beltB.position);
        if (s <= first)
        {
            return first > 1e-05f ? Vector3.Lerp(beltA.position, beltB.position, Mathf.Max(s, 0f) / first) : beltA.position;
        }
        float second = Vector3.Distance(beltB.position, beltC.position);
        return second > 1e-05f ? Vector3.Lerp(beltB.position, beltC.position, Mathf.Clamp01((s - first) / second)) : beltC.position;
    }

    // In its hopper: the box from Hopper to its corner (in its own frame), slack wider.
    public bool Holds(Vector3 world, float slack = 0f)
    {
        if (hopper == null || hopperCorner == null)
        {
            return false;
        }
        Vector3 a = transform.InverseTransformPoint(hopper.position);
        Vector3 b = transform.InverseTransformPoint(hopperCorner.position);
        Vector3 p = transform.InverseTransformPoint(world);
        Vector3 lo = Vector3.Min(a, b) - Vector3.one * slack;
        Vector3 hi = Vector3.Max(a, b) + Vector3.one * slack;
        return p.x >= lo.x && p.x <= hi.x && p.y >= lo.y && p.y <= hi.y && p.z >= lo.z && p.z <= hi.z;
    }

    // Over its hopper or its footprint (reach wider): nothing's spawned there.
    public bool Covers(Vector3 world, float reach)
    {
        if (Holds(world + transform.up * 0.4f, 0.2f))
        {
            return true;
        }
        Bounds f = Footprint();
        if (f.size == Vector3.zero)
        {
            return false;
        }
        Vector3 p = transform.InverseTransformPoint(world);
        Vector3 c = f.center;
        Vector3 e = f.extents;
        return p.x >= c.x - e.x - reach && p.x <= c.x + e.x + reach && p.z >= c.z - e.z - reach && p.z <= c.z + e.z + reach;
    }

    private Bounds Footprint()
    {
        if (footKept)
        {
            return foot;
        }
        Bounds b = Measure();
        if (Application.isPlaying)
        {
            foot = b;
            footKept = true;
        }
        return b;
    }

    // Its meshes' box in its own frame (not the cleats or the pit floor).
    private Bounds Measure()
    {
        bool any = false;
        Bounds all = default;
        Matrix4x4 into = transform.worldToLocalMatrix;
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.name.StartsWith("Cleat") || mf.name == "PitFloor")
            {
                continue;
            }
            Bounds b = GillaOwnBounds.Of(mf);
            Matrix4x4 m = into * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (!any)
                {
                    all = new Bounds(p, Vector3.zero);
                    any = true;
                }
                else
                {
                    all.Encapsulate(p);
                }
            }
        }
        return all;
    }

    private void Update()
    {
        if (!setUp && Application.isPlaying)
        {
            Setup();
        }
        Tick(Time.deltaTime);
    }

    internal void Tick(float dt)
    {
        clock += dt;
        Axis();
        bool busy = going.Count > 0 || Feeding;
        // RECOVERY: unsure — the build's spin-up rate (1/s here).
        work = Mathf.MoveTowards(work, busy ? 1f : 0f, dt);
        if (rotor != null)
        {
            turned += Mathf.Lerp(idleTurn, workTurn, Mathf.Clamp01(work)) * dt;
            rotor.localRotation = rotorRest * Quaternion.AngleAxis(turned, rotorAxis);
        }
        PitTurn();
        RunBelt(dt);
        Sounds();
        if (!Application.isPlaying)
        {
            return;
        }
        // RECOVERY: unsure — where the build turns its solid teeth on (Knocks); here while a meal's loose.
        Knocks(meals.Exists(m => m.loose));
        TakeYours();
        SwallowBodies();
        Warm();
        HeldToTeeth(dt);
        Feed(dt);
        Chew(dt);
        Ride(dt);
        Carry(dt);
    }

    private void Awake()
    {
        if (rotor != null)
        {
            rotorRest = rotor.localRotation;
        }
        PitAwake();
    }

    private void RunBelt(float dt)
    {
        if (beltA == null || beltB == null || beltC == null)
        {
            return;
        }
        beltRun += beltSpeed * dt;
        if (beltMat != null && beltUvPerMetre * beltUvPerMetre > 1e-05f)
        {
            float v = -beltUvPerMetre * beltRun;
            beltMat.mainTextureOffset = new Vector2(0f, v - Mathf.Floor(v));
        }
        float length = Length;
        if (cleats.Count == 0 || length <= 1e-05f)
        {
            return;
        }
        float step = length / cleats.Count;
        float first = Vector3.Distance(beltA.position, beltB.position);
        Vector3 firstWay = beltB.position - beltA.position;
        for (int i = 0; i < cleats.Count; i++)
        {
            float s = Mathf.Repeat(i * step + beltRun, length);
            Vector3 at = OnBelt(s);
            Vector3 way = s <= first ? firstWay : beltC.position - beltB.position;
            cleats[i].SetPositionAndRotation(at, Quaternion.FromToRotation(firstWay, way) * cleatTurn);
        }
    }

    // Grinding while busy (a random grind clip, ramped), quiet after.
    private void Sounds()
    {
        if (grindSource == null || grind == null || grind.Length == 0)
        {
            return;
        }
        bool busy = going.Count > 0 || Feeding;
        if (busy)
        {
            if (grindSource.isPlaying)
            {
                grindSource.volume = Mathf.MoveTowards(grindSource.volume, grindVolume, Time.deltaTime * 4f);
            }
            else
            {
                grindSource.clip = grind[Random.Range(0, grind.Length)];
                grindSource.loop = true;
                grindSource.pitch = Random.Range(0.94f, 1.04f);
                grindSource.volume = grindVolume;
                grindSource.Play();
            }
            return;
        }
        if (grindSource.isPlaying)
        {
            grindSource.volume = Mathf.MoveTowards(grindSource.volume, 0f, Time.deltaTime * 2.5f);
            if (grindSource.volume <= 0.01f)
            {
                grindSource.Stop();
            }
        }
    }

    // You, your dummies and your props in the hopper.
    private void TakeYours()
    {
        KillCam kc = KillCam.Local;
        if (Pit)
        {
            PitYou(kc);
        }
        else if (kc != null && kc.head != null && !kc.Busy && !MonsterPlayer.IsMonster && teeth != null)
        {
            Vector3 up = transform.up;
            Vector3 middle = kc.head.position - up * kc.heldEyesOver * kc.transform.lossyScale.y;
            if (Holds(middle, -0.12f) && !GillaSandbox.SafeAt(middle) && Time.time - youThrownAt > 1f)
            {
                youThrownAt = Time.time;
                Vector3 down = (teeth.position - middle).normalized;
                NetworkApe.Crushed(teeth.position + up * 0.3f, up);
                kc.Blasted(down * 0.3f, kc.punchesToKill, false);
            }
        }
        foreach (GillaDummy d in GillaDummy.All.ToArray())
        {
            if (d == null || !d.Mine || !d.Alive || shredding.Contains(d))
            {
                continue;
            }
            if (!Holds(d.Middle, 0f))
            {
                continue;
            }
            shredding.Add(d);
            d.Blasted(-transform.up * 0.3f, 0);
        }
        shredding.RemoveWhere(d => d == null || !d.Alive);
        foreach (GillaSandboxProp p in GillaSandboxProp.All.ToArray())
        {
            if (p == null || p.Broken || p.item == null || !p.item.Mine || p.item.Hand >= 0)
            {
                continue;
            }
            if (Holds(p.Middle, 0f))
            {
                p.Shred();
            }
        }
    }

    // Bodies (and parts torn off) in the hopper: told to the room once, by whoever's turn it is to tell.
    private void SwallowBodies()
    {
        if (Time.time < nextBodyLook)
        {
            return;
        }
        nextBodyLook = Time.time + 0.1f;
        NetworkApe local = NetworkApe.Local;
        foreach (GillaCorpse c in GillaCorpse.All.ToArray())
        {
            if (c == null)
            {
                continue;
            }
            for (int part = 0; part < GillaCorpse.Parts; part++)
            {
                if (part != 0 && !c.IsOff(part))
                {
                    continue;
                }
                if (c.Ripped || !c.Has(part) || c.Recycling(part) || c.InHand(part))
                {
                    continue;
                }
                Transform thing = c.Thing(part);
                if (thing == null)
                {
                    continue;
                }
                Vector3 at = thing.TryGetComponent(out Rigidbody rb) ? rb.worldCenterOfMass : thing.position;
                if (!Holds(at, 0.15f) && !LimbInTeeth(c, part))
                {
                    continue;
                }
                (int, int) key = (c.Id, part);
                if (toldAt.TryGetValue(key, out float told) && Time.time - told < 1f)
                {
                    continue;
                }
                int thrower = c.ThrownBy(part);
                bool tells;
                if (thrower != int.MinValue && InRoom(thrower))
                {
                    tells = IsYou(thrower);
                }
                else if (InRoom(c.Owner))
                {
                    tells = IsYou(c.Owner);
                }
                else
                {
                    tells = Master();
                }
                if (!tells)
                {
                    continue;
                }
                toldAt[key] = Time.time;
                if (local != null && local.Object != null && local.Object.IsValid)
                {
                    local.RPC_RecycleCorpse(c.Id, (byte)part, 250);
                }
                else
                {
                    Eat(c.Id, part);
                }
            }
        }
    }

    private static bool IsYou(int player)
    {
        NetworkApe local = NetworkApe.Local;
        if (local == null)
        {
            return PlayerRef.None.PlayerId == player;
        }
        return local.PlayerId == player;
    }

    private static bool InRoom(int player)
    {
        if (NetworkApe.Local == null && PlayerRef.None.PlayerId == player)
        {
            return true;
        }
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a != null && a.PlayerId == player)
            {
                return true;
            }
        }
        return false;
    }

    private static bool Master()
    {
        NetworkBootstrap nb = NetworkBootstrap.Instance;
        if (nb == null || nb.Runner == null)
        {
            return true;
        }
        return nb.Runner.IsSharedModeMasterClient;
    }

    // A body (part) told eaten (RPC_RecycleCorpse 250): into the teeth, chewed down there, or (no skin it can
    // tear) pulled down whole turning and shrinking (Going) with blood spraying.
    public void Eat(int corpse, int part)
    {
        if (teeth == null)
        {
            return;
        }
        GillaCorpse c = GillaCorpse.Find(corpse);
        if (c == null || (uint)part > 3u)
        {
            return;
        }
        if (!c.Has(part) || c.Recycling(part))
        {
            return;
        }
        if (part != 0 && !c.IsOff(part))
        {
            return;
        }
        if (c.Ripped)
        {
            return;
        }
        Transform thing = c.Thing(part);
        // RECOVERY: unsure — the build's reach for a body told eaten (4 m here).
        if (thing == null || (thing.position - teeth.position).sqrMagnitude > 16f)
        {
            return;
        }
        if (Application.isPlaying)
        {
            Wet(teeth.position, 1f, 0.62f);
        }
        if (StartEating(c, part))
        {
            return;
        }
        Transform t = c.GoingIn(part);
        if (t == null)
        {
            return;
        }
        bool whole = part == 0;
        Going g = new Going
        {
            thing = t,
            body = c,
            part = part,
            takes = whole ? 1.3f : 0.8f,
            from = t.position,
            turn = t.rotation,
            size = t.localScale,
        };
        // RECOVERY: unsure — the build's spin range (deg/s).
        g.spin = Random.onUnitSphere * Random.Range(whole ? 90f : 150f, whole ? 160f : 260f);
        going.Add(g);
        GameObject go = new GameObject("ShredderBlood");
        go.transform.SetParent(transform, false);
        go.transform.position = teeth.position + transform.up * 0.3f;
        Blood.Spray(go.transform, transform.up, null, g.takes + 0.6f, whole ? 80 : 40, whole ? 6 : 3, whole ? 1f : 0.8f);
        Destroy(go, g.takes + 3f);
    }

    // A prop shredded (GillaSandboxProp.ShreddedHere): a copy of it goes in, chunks in its look come out.
    public void TakeProp(GillaSandboxProp p, Renderer[] looks, Vector3 middle, Vector3 size, AudioClip[] crunch, AudioClip[] clatter)
    {
        if (!Application.isPlaying || teeth == null || p == null)
        {
            return;
        }
        GameObject root = new GameObject("Shredding " + p.name);
        root.transform.SetPositionAndRotation(middle, p.transform.rotation);
        Vector3 rootScale = p.transform.lossyScale;
        root.transform.localScale = rootScale;
        Material look = null;
        if (looks != null)
        {
            foreach (Renderer r in looks)
            {
                if (r == null || !r.enabled)
                {
                    continue;
                }
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null)
                {
                    continue;
                }
                GameObject copy = new GameObject(r.name);
                copy.transform.SetParent(root.transform, false);
                copy.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                Vector3 s = r.transform.lossyScale;
                copy.transform.localScale = new Vector3(
                    rootScale.x != 0f ? s.x / rootScale.x : s.x,
                    rootScale.y != 0f ? s.y / rootScale.y : s.y,
                    rootScale.z != 0f ? s.z / rootScale.z : s.z);
                copy.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                copy.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
                if (look == null && r.sharedMaterials.Length > 0)
                {
                    look = r.sharedMaterials[0];
                }
            }
        }
        // RECOVERY: unsure — which prop field the build's "wood" (plank chunks) and "side" read.
        bool wood = p.breaks;
        float side = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        Going g = new Going
        {
            thing = root.transform,
            copy = true,
            takes = 0.75f,
            from = root.transform.position,
            turn = root.transform.rotation,
            size = root.transform.localScale,
            spin = Random.onUnitSphere * Random.Range(120f, 260f),
        };
        g.done = () =>
        {
            Crunch(crunch, teeth.position, 1f, 0.85f, 1f);
            // RECOVERY: unsure — how many chunks the build makes (8 here).
            const int n = 8;
            for (int i = 0; i < n; i++)
            {
                Vector3 chunk;
                if (wood)
                {
                    chunk = side * new Vector3(Random.Range(0.12f, 0.22f), Random.Range(0.015f, 0.03f), Random.Range(0.1f, 0.2f));
                }
                else if (i < 5)
                {
                    float a = side * Random.Range(0.1f, 0.15f);
                    chunk = new Vector3(a, side * Random.Range(0.03f, 0.05f), a * Random.Range(0.3f, 0.5f));
                }
                else
                {
                    chunk = Vector3.one * side * Random.Range(0.05f, 0.09f);
                }
                AddRider(Cube(), look, chunk, false, clatter, i * 0.18f);
            }
        };
        going.Add(g);
        Crunch(crunch, teeth.position, 0.7f, 0.95f, 1.08f);
    }

    // Things going in whole: pulled down into the teeth, turning and shrinking; in, their flesh comes out.
    private void Chew(float dt)
    {
        if (teeth == null)
        {
            return;
        }
        Vector3 at = teeth.position;
        for (int i = going.Count - 1; i >= 0; i--)
        {
            Going g = going[i];
            if (g.thing == null)
            {
                going.RemoveAt(i);
                continue;
            }
            g.t += dt / Mathf.Max(g.takes, 0.01f);
            float k = Mathf.Clamp01(g.t);
            k = k * k * (3f - 2f * k);
            g.thing.position = Vector3.Lerp(g.from, at, k) + Random.insideUnitSphere * 0.03f * k;
            g.thing.rotation = Quaternion.Euler(g.spin * (g.t * g.takes)) * g.turn;
            g.thing.localScale = g.size * (1f - 0.94f * k * k);
            if (g.t < 1f)
            {
                continue;
            }
            going.RemoveAt(i);
            g.done?.Invoke();
            if (g.copy)
            {
                Destroy(g.thing.gameObject);
                continue;
            }
            if (g.body == null)
            {
                continue;
            }
            g.body.Recycled(g.part);
            bool whole = g.part == 0;
            Vector3 up = transform.up;
            Blood.Burst(at + up * 0.35f, up, null, whole ? 1.1f : 0.6f);
            Wet(at, 1f, 0.72f);
            Flesh(whole ? 12 : 5);
        }
    }

    // Flesh that comes out (on the belt, or spat out of the pit).
    private void Flesh(int count)
    {
        if (gore == null)
        {
            gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
        }
        if (gore == null)
        {
            return;
        }
        for (int i = 0; i < count; i++)
        {
            float s = Random.Range(0.05f, 0.11f);
            Mesh mesh = gore.chunk != null ? gore.chunk : Cube();
            Material mat = i % 4 == 3 ? gore.bone : gore.chunkMaterial;
            // RECOVERY: unsure — the build's per-axis size ranges for a flesh bit.
            Vector3 size = new Vector3(s * Random.Range(0.6f, 1f), s * Random.Range(0.6f, 0.8f), s * Random.Range(0.8f, 1.4f));
            AddRider(mesh, mat, size, true, gore.punchSounds, i * 0.14f);
        }
    }

    private void AddRider(Mesh mesh, Material look, Vector3 size, bool flesh, AudioClip[] clatter, float wait)
    {
        if (riders.Count > 47)
        {
            return;
        }
        if (beltA == null && !Pit)
        {
            return;
        }
        GameObject go = new GameObject(flesh ? "Flesh" : "Bit");
        go.layer = 2;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = look;
        r.shadowCastingMode = ShadowCastingMode.Off;
        go.transform.localScale = size;
        go.transform.rotation = Random.rotation;
        go.SetActive(false);
        riders.Add(new Rider
        {
            go = go,
            along = Random.Range(-0.05f, 0.1f),
            startAt = Time.time + wait,
            flesh = flesh,
            clatter = clatter,
        });
    }

    // Riders: spat out of the pit, or carried along the belt and flung off its spout.
    private void Ride(float dt)
    {
        if (beltA == null || beltB == null || beltC == null)
        {
            if (Pit && teeth != null)
            {
                Spit();
            }
            return;
        }
        float length = Length;
        for (int i = riders.Count - 1; i >= 0; i--)
        {
            Rider r = riders[i];
            if (r.go == null)
            {
                riders.RemoveAt(i);
                continue;
            }
            if (Time.time < r.startAt)
            {
                continue;
            }
            if (!r.go.activeSelf)
            {
                r.go.SetActive(true);
            }
            r.along += beltSpeed * dt;
            if (r.along < length)
            {
                float half = r.go.transform.localScale.y * 0.5f;
                r.go.transform.position = OnBelt(Mathf.Max(r.along, 0f)) + transform.up * (half + 0.01f);
                continue;
            }
            riders.RemoveAt(i);
            Vector3 end = spout != null ? spout.position : beltC.position;
            Vector3 at = end + Random.insideUnitSphere * 0.05f;
            r.go.transform.position = at;
            Vector3 aim = spoutAim != null && spout != null ? spoutAim.position - spout.position : beltC.position - beltB.position;
            aim = aim.sqrMagnitude > 1e-05f ? aim.normalized : transform.forward;
            GillaPropDebris.Loose(r.go, aim * Random.Range(1.6f, 2.8f) + Vector3.up * Random.Range(0.4f, 1.2f) + Random.insideUnitSphere * 0.5f);
            if (r.flesh && Random.value < 0.4f)
            {
                Blood.Chain(at, aim + Vector3.up * 0.3f, 8, 1, 1f);
            }
            if (r.clatter != null && r.clatter.Length > 0 && Time.time - clatteredAt >= 0.15f)
            {
                clatteredAt = Time.time;
                Sfx.Play(r.clatter, at, r.flesh ? 0.45f : 0.55f, 0.95f, 1.15f);
            }
            if (r.flesh && Random.value < 0.25f && Physics.Raycast(at, Vector3.down, out RaycastHit hit, 4f, Solid, QueryTriggerInteraction.Ignore))
            {
                GillaSplatter.Around(hit.point + hit.normal * 0.05f, 0.5f, null);
            }
        }
    }

    private void Crunch(AudioClip[] clips, Vector3 at, float volume, float lo, float hi)
    {
        if (clips == null || clips.Length == 0 || Time.time - crunchedAt < 0.12f)
        {
            return;
        }
        crunchedAt = Time.time;
        Sfx.Play(clips, at, volume, lo, hi);
    }

    private void Wet(Vector3 at, float volume, float pitch)
    {
        if (gore == null)
        {
            gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
        }
        if (gore == null)
        {
            return;
        }
        Crunch(gore.punchSounds, at, volume, pitch, pitch + 0.1f);
    }

    private Mesh Cube()
    {
        if (cube == null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = go.GetComponent<MeshFilter>().sharedMesh;
            Destroy(go);
        }
        return cube;
    }

    private void OnDestroy()
    {
        foreach (Rider r in riders)
        {
            if (r.go != null)
            {
                Destroy(r.go);
            }
        }
        riders.Clear();
        ClearTeeth();
        if (beltMat != null)
        {
            Destroy(beltMat);
        }
    }
}
