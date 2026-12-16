// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// SANDBOX's shredder (SandboxFit/Shredder): a hopper over a rotor of teeth, and a conveyor belt that carries
// what it chews out to a spout. Idle, its rotor turns slowly (Idle Turn), its belt runs (its texture scrolled
// at Belt Speed, cleats riding along BeltA -> BeltB -> BeltC, Cleat Step apart) and it hums.
// What lands in its hopper (Holds: the box from Hopper out to its corner, HopperSize) is eaten: pulled down
// into the teeth turning and shrinking (Going), the rotor speeding up (Work Turn) and grinding; then little
// pieces of it (Rider) drop onto the belt, ride it out and fall off the spout (thrown toward SpoutAim) onto
// the floor, where they lie a while and shrink away.
//  * a sandbox prop: its owner's headset sees it in there and shreds it for everyone (GillaSandboxProp.Shred
//    -> RPC_Shredded -> TakeProp): a copy of it goes in, chunks in its look come out. An explosive one blows.
//  * a body or a part torn off one (GillaCorpse): told to the room once, by whoever threw it in, else by the
//    player whose body it is, else by the room's master (NetworkApe.RPC_RecycleCorpse with Code as the
//    recycler: Told); every copy eats it (Eat), wet, and red flesh rides the belt out into a pool of blood.
//  * a dummy: its owner kills it there, whole (GillaDummy.Blasted); its body's then eaten as any other.
//  * you: an ape that gets in dies there (KillCam.Slammed: the machine kills anywhere in the sandbox, as the
//    press does) and respawns as ever, and the body you leave in it is eaten. A monster's thrown back out.
// What's seen runs on every headset alike; only whether something's eaten is decided by one of them.
using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

public class GillaSandboxShredder : MonoBehaviour
{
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
        // where the thing's middle is from its pivot as it went in (in its own frame)
        public Vector3 middle;
    }

    private class Rider
    {
        public GameObject go;
        public float along;
        public float startAt;
        public bool flesh;
        public AudioClip[] clatter;
        public Transform t;
        public MeshFilter filter;
        public MeshRenderer look;
        public Vector3 scale;
        public Vector3 centre;      // its mesh's middle from its pivot, at its scale
        public float half;          // half its height
        public float side;          // how far across the belt it rides
        public Quaternion yaw;
        public Quaternion turn;
        public Vector3 from;
        public Vector3 at;          // its middle
        public Vector3 vel;
        public Vector3 spin;
        public int stage;
        public float since;
        public float lies;
    }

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
    public float beltSpeed = 0.6f;
    public float idleTurn = 40f;
    public float workTurn = 420f;
    public float cleatStep = 0.35f;
    public AudioClip hum;
    public AudioClip[] grind;
    [Range(0f, 1f)]
    public float humVolume = 0.35f;
    [Range(0f, 1f)]
    public float grindVolume = 0.8f;

    // The recycler number NetworkApe.RPC_RecycleCorpse carries for this machine (no recycler has it).
    public const byte Code = 255;

    private const float LookEvery = 0.15f;     // s between looks in the hopper
    private const float TellAgain = 3f;        // s before the same body's told again
    private const float LateEat = 4f;          // a body that's sat in the hopper this long untold is eaten here anyway
    private const float BodyReach = 0.15f;     // how far outside the hopper's box a body's middle still counts (m)
    private const float PropReach = 0.06f;
    private const float DummyReach = 0.1f;
    private const float YouInside = -0.04f;    // your middle this far inside the box: you're in
    private const float YouAgain = 3f;
    private const int MostGoing = 6;
    private const int MostRiders = 48;
    private const int MostCleats = 40;
    private const int FleshBody = 11;          // pieces a whole body comes out as
    private const int FleshPart = 5;
    private const float DropFor = 0.3f;        // s a piece falls from the teeth onto the belt
    private const float EndRoll = 0.05f;       // m at each end of the belt where a cleat turns under
    private const float LieProp = 6f;          // s a piece lies on the floor before it shrinks away
    private const float LieFlesh = 14f;
    private const float ShrinkFor = 0.8f;
    private const float PoolKept = 45f;        // s the pool under the spout stays after the last flesh lands
    private const float PoolMost = 0.9f;
    private const float SeenFrom = 30f;        // m: further off, its belt and rotor aren't moved
    private const int Solid = ~0x1704;

    private const int Waiting = 0;
    private const int Falling = 1;
    private const int Riding = 2;
    private const int Flying = 3;
    private const int Lying = 4;

    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTex = Shader.PropertyToID("_MainTex");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly Predicate<GillaDummy> DoneWith = d => d == null || !d.Alive;

    private readonly List<Going> going = new List<Going>();
    private readonly List<Rider> riders = new List<Rider>();
    private readonly List<Transform> cleats = new List<Transform>();
    private readonly Dictionary<(int, int), float> toldAt = new Dictionary<(int, int), float>();
    private readonly Dictionary<(int, int), float> seenAt = new Dictionary<(int, int), float>();
    private readonly HashSet<GillaDummy> shredding = new HashSet<GillaDummy>();
    private readonly Stack<Rider> spare = new Stack<Rider>();
    private readonly List<(int, int)> stale = new List<(int, int)>();
    private readonly List<(int corpse, int part, float until)> pending = new List<(int corpse, int part, float until)>();
    private AudioSource humSource;
    private AudioSource grindSource;
    private Material beltMat;
    private Vector2 beltUvPerMetre;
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
    private Quaternion rotorRest = Quaternion.identity;

    private Bounds hop;
    private bool hopKept;
    private float wetAt = -10f;
    private float busyTill;
    private int beltTex = -1;
    private Vector2 uvStart;
    private Vector2 beltUv;
    private Vector3 cleatScale = Vector3.one;
    private Vector3 across = Vector3.forward;
    // the riders' way: the belt's points (BeltA, BeltB, BeltC) then the spout's; how far along each one is
    private readonly Vector3[] path = new Vector3[4];
    private readonly float[] upTo = new float[4];
    private readonly Vector3[] ways = new Vector3[3];
    private readonly Vector3[] ups = new Vector3[3];
    private int points;
    private float length;
    private float runOut;
    private float floorY;
    private Vector3 pile;
    private int pool = -1;
    private float poolSize;
    private float poolRoom;
    private float poolUntil;
    private Material fleshMade;

    public static GillaSandboxShredder Instance { get; private set; }

    // How long the belt is, BeltA to BeltC (m).
    private float Length => length;

    private Vector3 Teeth
    {
        get { return (teeth != null ? teeth : rotor != null ? rotor : transform).position; }
    }

    // The way its pieces are thrown off the spout.
    private Vector3 Aim
    {
        get
        {
            if (spout != null && spoutAim != null)
            {
                Vector3 d = spoutAim.position - spout.position;
                if (d.sqrMagnitude > 1e-6f) return d.normalized;
            }
            if (points >= 2) return ways[points - 2];
            return transform.forward;
        }
    }

    private void OnEnable()
    {
        Instance = this;
    }

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    private void Awake()
    {
        Measure();
        Footprint();
    }

    private void Setup()
    {
        if (setUp || !Application.isPlaying) return;
        setUp = true;
        gore = Resources.Load<GillaGoreAssets>("GillaGore");
        rotorRest = rotor != null ? rotor.localRotation : Quaternion.identity;
        Measure();
        Footprint();
        across = transform.TransformDirection(Vector3.forward).normalized;

        points = 0;
        AddPoint(beltA);
        AddPoint(beltB);
        AddPoint(beltC);
        int onBelt = points;
        length = onBelt >= 2 ? upTo[onBelt - 1] : 0f;
        if (onBelt >= 2) AddPoint(spout);
        runOut = points >= 2 ? upTo[points - 1] : 0f;

        // the belt's look, its own copy so its texture can run; how far its texture goes a metre along it
        if (belt != null)
        {
            beltMat = belt.material;
            beltTex = beltMat.HasProperty(BaseMap) ? BaseMap : beltMat.HasProperty(MainTex) ? MainTex : -1;
            if (beltTex != -1)
            {
                uvStart = beltMat.GetTextureOffset(beltTex);
                Vector2 tiling = beltMat.GetTextureScale(beltTex);
                MeshFilter f = belt.GetComponent<MeshFilter>();
                if (f != null && beltA != null && beltB != null)
                {
                    beltUvPerMetre = Vector2.Scale(UvPerMetre(f.sharedMesh, belt.transform, beltA.position, beltB.position), tiling);
                }
            }
        }

        MakeCleats();

        // the floor under the spout, and where the pieces thrown off it land
        floorY = transform.position.y;
        Vector3 end = points > 0 ? path[points - 1] : Teeth;
        Vector3 over = spoutAim != null ? spoutAim.position : end;
        RaycastHit hit;
        if (Physics.Raycast(over + Vector3.up * 0.5f, Vector3.down, out hit, 8f, Solid, QueryTriggerInteraction.Ignore))
        {
            floorY = hit.point.y;
        }
        Vector3 p = end;
        Vector3 v = Aim * 1.55f;
        for (int i = 0; i < 200 && p.y > floorY; i++)
        {
            v += Physics.gravity * 0.02f;
            p += v * 0.02f;
        }
        pile = new Vector3(p.x, floorY, p.z);

        // no hum of its own in this project: the recycler's
        AudioClip humming = hum;
        if (humming == null)
        {
            GillaRecycler r = FindAnyObjectByType<GillaRecycler>();
            if (r != null) humming = r.hum;
        }
        humSource = Loop("Hum", humming, humVolume, 1.2f, 12f);
        grindSource = Loop("Grind", GrindClip(), 0f, 1.5f, 18f);
    }

    // The next point of the riders' way (none at all: skipped).
    private void AddPoint(Transform at)
    {
        if (at == null || points >= path.Length) return;
        Vector3 p = at.position;
        if (points == 0)
        {
            upTo[0] = 0f;
            path[points++] = p;
            return;
        }
        Vector3 d = p - path[points - 1];
        float len = d.magnitude;
        if (len < 0.01f) return;
        Vector3 way = d / len;
        // up off the belt: square to its way and to its width (across, this object's z)
        Vector3 up = Vector3.Cross(way, across);
        if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
        up.Normalize();
        if (up.y < 0f) up = -up;
        ways[points - 1] = way;
        ups[points - 1] = up;
        upTo[points] = upTo[points - 1] + len;
        path[points++] = p;
    }

    // How far a mesh's uv moves for a metre along it from a to b (world points; at: the mesh's transform),
    // read off its faces that lie along that run and face up (the belt's top).
    public static Vector2 UvPerMetre(Mesh mesh, Transform at, Vector3 a, Vector3 b)
    {
        if (mesh == null || at == null || !mesh.isReadable) return Vector2.zero;
        float metres = (b - a).magnitude;
        if (metres < 1e-4f) return Vector2.zero;
        Vector3 la = at.InverseTransformPoint(a);
        Vector3 lb = at.InverseTransformPoint(b);
        Vector3 d = lb - la;
        float len = d.magnitude;
        if (len < 1e-6f) return Vector2.zero;
        Vector3 dir = d / len;
        Vector3 up = at.InverseTransformDirection(Vector3.up).normalized;
        Vector3[] v = mesh.vertices;
        Vector2[] uv = mesh.uv;
        int[] tri = mesh.triangles;
        if (uv == null || uv.Length != v.Length) return Vector2.zero;
        Vector2 sum = Vector2.zero;
        float weight = 0f;
        for (int i = 0; i + 2 < tri.Length; i += 3)
        {
            Vector3 p0 = v[tri[i]];
            Vector3 e1 = v[tri[i + 1]] - p0;
            Vector3 e2 = v[tri[i + 2]] - p0;
            Vector3 n = Vector3.Cross(e1, e2);
            float area = n.magnitude;
            if (area < 1e-8f) continue;
            n /= area;
            if (Mathf.Abs(Vector3.Dot(n, up)) < 0.5f || Mathf.Abs(Vector3.Dot(n, dir)) > 0.2f) continue;
            // over the run, near it
            Vector3 mid = (p0 + v[tri[i + 1]] + v[tri[i + 2]]) / 3f - la;
            float along = Vector3.Dot(mid, dir);
            if (along < 0f || along > len) continue;
            if ((mid - dir * along).sqrMagnitude > 0.25f) continue;
            // dir laid in the face's plane as so much of each edge: the uv moves that much of each edge's
            float a11 = Vector3.Dot(e1, e1);
            float a12 = Vector3.Dot(e1, e2);
            float a22 = Vector3.Dot(e2, e2);
            float det = a11 * a22 - a12 * a12;
            if (Mathf.Abs(det) < 1e-12f) continue;
            float b1 = Vector3.Dot(dir, e1);
            float b2 = Vector3.Dot(dir, e2);
            float s = (b1 * a22 - b2 * a12) / det;
            float t = (b2 * a11 - b1 * a12) / det;
            Vector2 u0 = uv[tri[i]];
            Vector2 du = (uv[tri[i + 1]] - u0) * s + (uv[tri[i + 2]] - u0) * t;
            sum += du * area;
            weight += area;
        }
        if (weight <= 0f) return Vector2.zero;
        // per mesh unit along the run, then per metre of it in the world
        return sum / weight * (len / metres);
    }

    // A looping sound of its own (at the teeth).
    private AudioSource Loop(string name, AudioClip clip, float volume, float near, float far)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(transform, false);
        g.transform.position = Teeth;
        AudioSource s = g.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.playOnAwake = false;
        s.volume = volume;
        s.spatialBlend = 1f;
        s.minDistance = near;
        s.maxDistance = far;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.dopplerLevel = 0f;
        if (clip != null && volume > 0f) s.Play();
        return s;
    }

    // Where s metres along the riders' way is (past the end: on along the last bit), and which way it goes.
    private Vector3 OnBelt(float s, out Vector3 way)
    {
        Vector3 up;
        int seg;
        return OnBelt(s, out way, out up, out seg);
    }

    private Vector3 OnBelt(float s, out Vector3 way, out Vector3 up, out int seg)
    {
        if (points < 2)
        {
            way = Aim;
            up = Vector3.up;
            seg = -1;
            return Teeth;
        }
        int last = points - 2;
        seg = 0;
        while (seg < last && s > upTo[seg + 1]) seg++;
        way = ways[seg];
        up = ups[seg];
        return path[seg] + way * (s - upTo[seg]);
    }

    // Whether a point's in the hopper (slack: m more all round; under 0, that far inside).
    public bool Holds(Vector3 world, float slack = 0f)
    {
        if (hopper == null) return false;
        Bounds b = Measure();
        Vector3 l = transform.InverseTransformPoint(world) - b.center;
        Vector3 half = b.extents + Vector3.one * slack;
        return Mathf.Abs(l.x) <= half.x && Mathf.Abs(l.y) <= half.y && Mathf.Abs(l.z) <= half.z;
    }

    // Whether a point's within reach (m) of the machine.
    public bool Covers(Vector3 world, float reach)
    {
        Bounds b = Footprint();
        b.Expand(reach * 2f);
        return b.Contains(transform.InverseTransformPoint(world));
    }

    // The machine's box (its colliders', in its own space).
    private Bounds Footprint()
    {
        if (footKept) return foot;
        footKept = true;
        bool any = false;
        Bounds b = new Bounds();
        foreach (Collider c in GetComponentsInChildren<Collider>(true))
        {
            MeshCollider mc = c as MeshCollider;
            if (mc != null && mc.sharedMesh != null) Wrap(ref b, ref any, c.transform, mc.sharedMesh.bounds);
            else Wrap(ref b, ref any, null, c.bounds);
        }
        if (!any) b = Measure();
        foot = b;
        return foot;
    }

    // Adds a box (in `from`'s space; none: the world's) to b, in this object's space.
    private void Wrap(ref Bounds b, ref bool any, Transform from, Bounds box)
    {
        Vector3 c = box.center;
        Vector3 e = box.extents;
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            if (from != null) p = from.TransformPoint(p);
            p = transform.InverseTransformPoint(p);
            if (!any)
            {
                b = new Bounds(p, Vector3.zero);
                any = true;
            }
            else
            {
                b.Encapsulate(p);
            }
        }
    }

    // The hopper's box, in this object's space: Hopper its middle, HopperSize one of its corners.
    private Bounds Measure()
    {
        if (hopKept) return hop;
        if (hopper == null) return new Bounds(transform.InverseTransformPoint(Teeth), Vector3.zero);
        hopKept = true;
        Vector3 middle = transform.InverseTransformPoint(hopper.position);
        Vector3 size = new Vector3(1.2f, 0.9f, 0.9f);
        if (hopperCorner != null)
        {
            Vector3 d = transform.InverseTransformPoint(hopperCorner.position) - middle;
            size = new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z)) * 2f;
        }
        hop = new Bounds(middle, size);
        return hop;
    }

    private void Update()
    {
        if (!setUp) Setup();
        if (!setUp) return;
        float dt = Time.deltaTime;
        float now = Time.time;
        if (now >= nextBodyLook)
        {
            nextBodyLook = now + LookEvery;
            SwallowProps();
            ShredDummies();
            SwallowBodies();
            Retry();
            if (pool >= 0 && now > poolUntil)
            {
                GillaSplatter.Unkeep(pool);
                pool = -1;
            }
        }
        TakeYours();
        Chew(dt);
        Ride(dt);
        RunBelt(dt);
        Sounds();
    }

    // The rotor (faster while it works), the belt's texture and its cleats.
    private void RunBelt(float dt)
    {
        bool busy = going.Count > 0 || Time.time < busyTill;
        work = Mathf.MoveTowards(work, busy ? 1f : 0f, (busy ? 3f : 0.7f) * dt);
        turned = Mathf.Repeat(turned + Mathf.Lerp(idleTurn, workTurn, work) * dt, 360f);
        float run = beltSpeed * dt;
        if (length > 0f) beltRun = Mathf.Repeat(beltRun + run, length);
        beltUv.x = Mathf.Repeat(beltUv.x - beltUvPerMetre.x * run, 1f);
        beltUv.y = Mathf.Repeat(beltUv.y - beltUvPerMetre.y * run, 1f);

        Camera eye = Camera.main;
        if (eye != null && (eye.transform.position - transform.position).sqrMagnitude > SeenFrom * SeenFrom) return;
        if (rotor != null) rotor.localRotation = rotorRest * Quaternion.AngleAxis(turned, rotorAxis);
        if (beltMat != null && beltTex != -1) beltMat.SetTextureOffset(beltTex, uvStart + beltUv);
        if (cleats.Count == 0 || length <= 0f) return;
        float step = length / cleats.Count;
        for (int i = 0; i < cleats.Count; i++)
        {
            Transform c = cleats[i];
            if (c == null) continue;
            float s = Mathf.Repeat(i * step + beltRun, length);
            Vector3 way, up;
            int seg;
            Vector3 p = OnBelt(s, out way, out up, out seg);
            // flattened at the belt's ends, as it turns under there
            float roll = Mathf.Clamp01(Mathf.Min(s, length - s) / EndRoll);
            c.SetPositionAndRotation(p, Quaternion.LookRotation(way, up) * cleatTurn);
            c.localScale = new Vector3(cleatScale.x, cleatScale.y * roll, cleatScale.z);
        }
    }

    // Copies of its cleat, spread along the belt (the cleat itself the first).
    private void MakeCleats()
    {
        cleats.Clear();
        if (cleat == null || length <= 0.05f) return;
        Transform model = cleat.transform;
        cleatTurn = Quaternion.Inverse(Quaternion.LookRotation(ways[0], ups[0])) * model.rotation;
        cleatScale = model.localScale;
        int n = Mathf.Clamp(Mathf.RoundToInt(length / Mathf.Max(cleatStep, 0.05f)), 2, MostCleats);
        bool inScene = cleat.scene.IsValid();
        if (inScene)
        {
            cleat.SetActive(true);
            cleats.Add(model);
        }
        for (int i = cleats.Count; i < n; i++)
        {
            GameObject c = Instantiate(cleat, inScene ? model.parent : transform);
            c.name = cleat.name + " " + i;
            cleats.Add(c.transform);
        }
    }

    private void Sounds()
    {
        if (humSource != null)
        {
            humSource.pitch = Mathf.Lerp(0.95f, 1.3f, work);
            humSource.volume = Mathf.Min(1f, humVolume * Mathf.Lerp(1f, 1.3f, work));
        }
        if (grindSource == null) return;
        float v = grindVolume * work;
        if (v > 0.02f)
        {
            if (!grindSource.isPlaying)
            {
                AudioClip clip = GrindClip();
                if (clip == null) return;
                grindSource.clip = clip;
                grindSource.Play();
            }
            grindSource.volume = v;
            grindSource.pitch = Mathf.Lerp(0.9f, 1.05f, work);
        }
        else if (grindSource.isPlaying)
        {
            grindSource.Stop();
        }
    }

    private AudioClip GrindClip()
    {
        if (grind == null || grind.Length == 0) return null;
        AudioClip c = grind[Random.Range(0, grind.Length)];
        if (c != null) return c;
        for (int i = 0; i < grind.Length; i++)
        {
            if (grind[i] != null) return grind[i];
        }
        return null;
    }

    // You in the hopper: an ape dies there (and respawns as ever; the body it leaves is eaten), a monster's
    // thrown back out.
    private void TakeYours()
    {
        KillCam cam = KillCam.Local;
        if (cam == null || cam.head == null) return;
        if (Time.time - youThrownAt < YouAgain) return;
        Vector3 head = cam.head.position;
        if (!Covers(head, 1.5f)) return;
        Vector3 middle = head + Vector3.down * cam.heldEyesOver * MonsterPlayer.ApeSize;
        if (!Holds(middle, YouInside)) return;
        youThrownAt = Time.time;
        if (MonsterPlayer.IsMonster)
        {
            Vector3 away = Vector3.ProjectOnPlane(head - transform.TransformPoint(Measure().center), transform.up);
            if (away.sqrMagnitude < 1e-4f) away = transform.forward;
            cam.Shoved(away.normalized * 3f + Vector3.up * 5f);
            Crunch(grind, head, grindVolume, 0.8f, 0.9f);
            return;
        }
        // killed whole, pushed down into the teeth: the body's made where you were, in the hopper
        Vector3 down = Teeth - middle;
        cam.Slammed(down.sqrMagnitude > 1e-4f ? down.normalized : Vector3.down);
        Wet(head, 1f, 0.8f);
    }

    // Props of this headset's in the hopper (not in a hand): shredded, for everyone.
    private void SwallowProps()
    {
        List<GillaSandboxProp> all = GillaSandboxProp.All;
        for (int i = all.Count - 1; i >= 0; i--)
        {
            if (i >= all.Count) continue;
            GillaSandboxProp p = all[i];
            if (p == null || p.Broken || !p.Mine) continue;
            if (p.item != null && p.item.Hand >= 0) continue;
            if (!Holds(p.Middle, PropReach)) continue;
            p.Shred();
        }
    }

    // Dummies of this headset's in the hopper: killed there, whole (for everyone, by its own RPC); the body's
    // then eaten as any other.
    private void ShredDummies()
    {
        if (shredding.Count > 0) shredding.RemoveWhere(DoneWith);
        List<GillaDummy> all = GillaDummy.All;
        for (int i = all.Count - 1; i >= 0; i--)
        {
            if (i >= all.Count) continue;
            GillaDummy d = all[i];
            if (d == null || !d.Alive || !d.Mine || shredding.Contains(d)) continue;
            // its middle, or its feet (stood on the rotor its middle can be over the hopper's top)
            Vector3 mid = d.Middle;
            if (!Holds(mid, DummyReach) && !Holds(d.transform.position + Vector3.up * 0.1f, DummyReach)) continue;
            shredding.Add(d);
            Vector3 down = Teeth - mid;
            d.Blasted((down.sqrMagnitude > 1e-4f ? down.normalized : Vector3.down) * 1.5f, 0);
        }
    }

    // Bodies and torn parts in the hopper, told to the room (or, untold a while, eaten here anyway).
    private void SwallowBodies()
    {
        List<GillaCorpse> all = GillaCorpse.All;
        float now = Time.time;
        for (int i = all.Count - 1; i >= 0; i--)
        {
            if (i >= all.Count) continue;
            GillaCorpse c = all[i];
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            for (int part = 0; part < GillaCorpse.Parts; part++)
            {
                if (part != 0 && (!c.IsOff(part) || !c.Has(part))) continue;
                Transform thing = part == 0 ? c.transform : c.PartTransform(part);
                if (thing == null || !Covers(thing.position, 2.5f)) continue;
                if (EatingNow(c, part) || c.Recycling(part) || c.InHand(part)) continue;
                if (!Holds(part == 0 ? c.MiddleNow : Middle(thing), BodyReach)) continue;
                (int, int) key = (c.Id, part);
                float at;
                if (!Tells(c, part))
                {
                    if (!seenAt.TryGetValue(key, out at))
                    {
                        seenAt[key] = now;
                    }
                    else if (now - at >= LateEat)
                    {
                        seenAt.Remove(key);
                        Eat(c.Id, part);
                    }
                    continue;
                }
                if (toldAt.TryGetValue(key, out at) && now - at < TellAgain) continue;
                toldAt[key] = now;
                Tell(c.Id, part);
            }
        }
        Prune(toldAt, TellAgain);
        Prune(seenAt, LateEat * 2f);
    }

    // Whether it's this headset that tells of it: whoever threw it in a moment ago (gone: the master), else
    // the player whose body it is (in the room), else the master.
    private static bool Tells(GillaCorpse c, int part)
    {
        int thrower = c.ThrownBy(part);
        if (thrower >= 0) return IsYou(thrower) || (!InRoom(thrower) && Master());
        if (InRoom(c.Owner)) return IsYou(c.Owner);
        return Master();
    }

    private void Prune(Dictionary<(int, int), float> times, float age)
    {
        if (times.Count <= 64) return;
        stale.Clear();
        float now = Time.time;
        foreach (KeyValuePair<(int, int), float> kv in times)
        {
            if (now - kv.Value > age) stale.Add(kv.Key);
        }
        for (int i = 0; i < stale.Count; i++) times.Remove(stale[i]);
    }

    // To the room (everyone eats it), and here at once (it's taken once).
    private void Tell(int corpse, int part)
    {
        NetworkApe local = NetworkApe.Local;
        NetworkRunner runner = Runner();
        if (local != null && runner != null && runner.IsRunning && local.Object != null && local.Object.IsValid && local.Object.HasStateAuthority)
        {
            try
            {
                local.RPC_RecycleCorpse(corpse, (byte)part, Code);
            }
            catch (Exception e)
            {
                Debug.LogWarning("GillaSandboxShredder: couldn't tell the room of a body: " + e.Message);
            }
        }
        Eat(corpse, part);
    }

    // Told by someone (NetworkApe.RPC_RecycleCorpse): eaten if it's at the machine here; a body not made here
    // yet is waited for a moment.
    public void Told(int corpse, int part)
    {
        if (!Application.isPlaying || part < 0 || part >= GillaCorpse.Parts) return;
        GillaCorpse c = GillaCorpse.Find(corpse);
        if (c == null)
        {
            if (pending.Count < 16) pending.Add((corpse, part, Time.time + 2.5f));
            return;
        }
        if (AtMachine(c, part)) Eat(corpse, part);
    }

    private void Retry()
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            (int corpse, int part, float until) p = pending[i];
            GillaCorpse c = GillaCorpse.Find(p.corpse);
            if (c != null)
            {
                pending.RemoveAt(i);
                if (AtMachine(c, p.part)) Eat(p.corpse, p.part);
            }
            else if (Time.time > p.until)
            {
                pending.RemoveAt(i);
            }
        }
    }

    private bool AtMachine(GillaCorpse c, int part)
    {
        Transform thing = part != 0 && c.IsOff(part) ? c.PartTransform(part) : null;
        Vector3 at = thing != null ? thing.position : c.MiddleNow;
        return Covers(at, 1.5f);
    }

    private static NetworkRunner Runner()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        return boot != null ? boot.Runner : null;
    }

    // Whether that player (a PlayerId) is you (offline, you're all there is).
    private static bool IsYou(int player)
    {
        NetworkRunner runner = Runner();
        if (runner == null || !runner.IsRunning) return true;
        return runner.LocalPlayer.PlayerId == player;
    }

    private static bool InRoom(int player)
    {
        NetworkRunner runner = Runner();
        if (runner == null || !runner.IsRunning) return false;
        foreach (PlayerRef p in runner.ActivePlayers)
        {
            if (p.PlayerId == player) return true;
        }
        return false;
    }

    // Whether you're the room's master client (or there's no room).
    private static bool Master()
    {
        NetworkRunner runner = Runner();
        if (runner == null || !runner.IsRunning) return true;
        return GillaNetGuard.IsMaster(runner, runner.LocalPlayer);
    }

    // A body (part 0) or a part torn off it, eaten: pulled down into the teeth. Every headset's copy does it;
    // one already going in isn't taken twice.
    public void Eat(int corpse, int part)
    {
        if (!Application.isPlaying) return;
        if (!setUp) Setup();
        if (part < 0 || part >= GillaCorpse.Parts) return;
        GillaCorpse c = GillaCorpse.Find(corpse);
        if (c == null) return;
        if (part != 0 && !c.IsOff(part)) part = 0;   // still on it: the body goes, with it
        if (EatingNow(c, part) || c.Recycling(part)) return;
        Transform thing = c.GoingIn(part);
        if (thing == null) thing = part == 0 ? c.transform : c.PartTransform(part);
        if (thing == null) return;
        // its middle before its physics goes (a switched-off collider has no bounds)
        Vector3 mid = part == 0 ? c.MiddleNow : Middle(thing);
        Hush(thing);
        MakeRoom();
        Going g = new Going();
        g.thing = thing;
        g.body = c;
        g.part = part;
        g.takes = part == 0 ? 1.8f : 1f;
        g.from = thing.position;
        g.turn = thing.rotation;
        g.size = thing.localScale;
        g.middle = Quaternion.Inverse(thing.rotation) * (mid - thing.position);
        g.spin = Spin();
        going.Add(g);
        Wet(mid, 0.9f, 0.9f);
    }

    // A sandbox prop shredded (GillaSandboxProp.ShreddedHere, on every headset): a copy of it (looks: its
    // renderers; middle, size: its box, in the world) goes into the teeth with a crunch, and chunks of it in
    // its look come out on the belt, clattering (its own sounds).
    public void TakeProp(GillaSandboxProp p, Renderer[] looks, Vector3 middle, Vector3 size, AudioClip[] crunch, AudioClip[] clatter)
    {
        if (!Application.isPlaying) return;
        if (!setUp) Setup();
        Quaternion turn = p != null ? p.transform.rotation : Quaternion.identity;
        Material look = null;
        GameObject copy = CopyOf(looks, middle, turn, p != null ? p.name : "Prop", ref look);
        MakeRoom();
        Going g = new Going();
        g.thing = copy.transform;
        g.copy = true;
        g.takes = Mathf.Lerp(0.9f, 1.6f, Mathf.Clamp01(Mathf.Max(size.x, size.y, size.z) / 1.2f));
        g.from = middle;
        g.turn = turn;
        g.size = Vector3.one;
        g.middle = Vector3.zero;
        g.spin = Spin();
        AudioClip[] bites = crunch != null && crunch.Length > 0 ? crunch : grind;
        Vector3 box = size;
        g.done = () =>
        {
            Crunch(bites, Teeth, 1f, 0.85f, 1.05f);
            Pieces(look, box, clatter);
        };
        going.Add(g);
        Crunch(clatter, middle, 0.6f, 0.9f, 1.1f);
    }

    // What goes in in a prop's place: its meshes, as they are, about a root at its middle (no physics, no
    // network: it's only to be seen).
    private GameObject CopyOf(Renderer[] looks, Vector3 middle, Quaternion turn, string name, ref Material look)
    {
        GameObject root = new GameObject("Shredding " + name);
        Transform rt = root.transform;
        rt.SetParent(transform, true);
        rt.SetPositionAndRotation(middle, turn);
        if (looks == null) return root;
        for (int i = 0; i < looks.Length; i++)
        {
            Renderer r = looks[i];
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            Mesh m = null;
            if (r is MeshRenderer)
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                m = f != null ? f.sharedMesh : null;
            }
            else if (r is SkinnedMeshRenderer)
            {
                m = ((SkinnedMeshRenderer)r).sharedMesh;
            }
            if (m == null) continue;
            if (look == null) look = r.sharedMaterial;
            GameObject g = new GameObject(r.name);
            Transform t = g.transform;
            t.SetParent(rt, false);
            t.SetPositionAndRotation(r.transform.position, r.transform.rotation);
            t.localScale = r.transform.lossyScale;
            g.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer copy = g.AddComponent<MeshRenderer>();
            copy.sharedMaterials = r.sharedMaterials;
            copy.shadowCastingMode = ShadowCastingMode.Off;
        }
        return root;
    }

    // A turn for something going in: mostly the rotor's way round.
    private Vector3 Spin()
    {
        Vector3 axis = rotor != null ? rotor.TransformDirection(rotorAxis) : transform.right;
        if (axis.sqrMagnitude < 1e-6f) axis = transform.right;
        return axis.normalized * Random.Range(160f, 300f) + Random.insideUnitSphere * 60f;
    }

    // At most MostGoing at once: the oldest is finished now.
    private void MakeRoom()
    {
        while (going.Count >= MostGoing)
        {
            Going old = going[0];
            going.RemoveAt(0);
            Finish(old);
        }
    }

    // What's going in: down into the teeth, turning, shrinking; wet as a body goes.
    private void Chew(float dt)
    {
        if (going.Count == 0) return;
        Vector3 at = Teeth;
        for (int i = going.Count - 1; i >= 0; i--)
        {
            Going g = going[i];
            if (g.thing == null)
            {
                going.RemoveAt(i);
                continue;
            }
            g.t += dt / Mathf.Max(g.takes, 0.1f);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(g.t));
            Quaternion turn = Quaternion.Euler(g.spin * (g.t * g.takes)) * g.turn;
            float shrink = 1f - 0.9f * k * k;
            // its middle goes to the teeth (its pivot can be anywhere on it), shaking as it's bitten
            Vector3 goal = at - turn * (g.middle * shrink);
            g.thing.SetPositionAndRotation(Vector3.Lerp(g.from, goal, k) + Random.insideUnitSphere * (k * 0.02f), turn);
            g.thing.localScale = g.size * shrink;
            if (g.body != null && k > 0.3f) Wet(at, 0.5f + 0.4f * k, Random.Range(0.8f, 1.1f));
            if (g.t >= 1f)
            {
                going.RemoveAt(i);
                Finish(g);
            }
        }
    }

    // All the way in: a copy's thrown away, a body's put away (GillaCorpse.Recycled) and comes out as flesh.
    private void Finish(Going g)
    {
        if (g.copy && g.thing != null) Destroy(g.thing.gameObject);
        if (g.body != null)
        {
            g.body.Recycled(g.part);
            Vector3 at = Teeth;
            Wet(at, 1f, 0.85f);
            if (gore != null) Crunch(gore.punchSounds, at, 1f, 0.55f, 0.7f);
            Flesh(g.part == 0 ? FleshBody : FleshPart);
        }
        if (g.done != null) g.done();
    }

    // A body's come out: bits of red flesh (the gore's chunks), now and then a chip of bone.
    private void Flesh(int count)
    {
        Mesh m = gore != null && gore.chunk != null ? gore.chunk : Cube();
        Material flesh = FleshLook();
        Material chip = gore != null && gore.chipMaterial != null ? gore.chipMaterial : flesh;
        float wait = 0.15f;
        for (int i = 0; i < count; i++)
        {
            bool bone = i % 4 == 3;
            float s = bone ? Random.Range(0.03f, 0.05f) : Random.Range(0.05f, 0.1f);
            Vector3 size = new Vector3(s * Random.Range(0.8f, 1.3f), s * Random.Range(0.55f, 0.85f), s * Random.Range(0.8f, 1.3f));
            AddRider(m, bone ? chip : flesh, size, true, null, wait);
            wait += Random.Range(0.1f, 0.22f);
        }
    }

    // A prop's come out: chunks of its box, in its look.
    private void Pieces(Material look, Vector3 size, AudioClip[] clatter)
    {
        float biggest = Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        float volume = Mathf.Abs(size.x * size.y * size.z);
        int n = Mathf.Clamp(Mathf.RoundToInt(4f + volume * 30f), 4, 9);
        float piece = Mathf.Clamp(biggest / 3.5f, 0.04f, 0.15f);
        float wait = 0.1f;
        for (int i = 0; i < n; i++)
        {
            Vector3 s = new Vector3(piece * Random.Range(0.6f, 1.1f), piece * Random.Range(0.5f, 0.9f), piece * Random.Range(0.6f, 1.1f));
            AddRider(Cube(), look, s, false, clatter, wait);
            wait += Random.Range(0.12f, 0.25f);
        }
    }

    private Material FleshLook()
    {
        if (gore != null && gore.chunkMaterial != null) return gore.chunkMaterial;
        if (gore != null && gore.lump != null) return gore.lump;
        if (fleshMade != null) return fleshMade;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) return null;
        fleshMade = new Material(lit);
        fleshMade.name = "ShredderFlesh";
        fleshMade.SetColor(BaseColor, new Color(0.55f, 0.08f, 0.08f, 1f));
        return fleshMade;
    }

    // A piece (size: m) to come out after `wait` s: it falls from the teeth onto the belt, rides it, and is
    // thrown off the spout. Pieces are kept for reuse; at most MostRiders at once (the oldest lying go).
    private void AddRider(Mesh mesh, Material look, Vector3 size, bool flesh, AudioClip[] clatter, float wait)
    {
        if (mesh == null) mesh = Cube();
        if (mesh == null) return;
        if (riders.Count >= MostRiders) Oldest();
        Rider r = null;
        while (spare.Count > 0 && (r == null || r.go == null)) r = spare.Pop();
        if (r == null || r.go == null) r = NewRider();
        r.filter.sharedMesh = mesh;
        r.look.sharedMaterial = look;
        r.look.enabled = look != null;
        Bounds mb = mesh.bounds;
        Vector3 ms = mb.size;
        r.scale = new Vector3(size.x / Mathf.Max(ms.x, 1e-4f), size.y / Mathf.Max(ms.y, 1e-4f), size.z / Mathf.Max(ms.z, 1e-4f));
        r.centre = Vector3.Scale(mb.center, r.scale);
        r.half = size.y * 0.5f;
        r.t.localScale = r.scale;
        r.side = Random.Range(-1f, 1f) * Mathf.Max(0f, 0.15f - size.x * 0.5f);
        r.yaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        r.flesh = flesh;
        r.clatter = clatter;
        r.startAt = Time.time + wait;
        r.stage = Waiting;
        r.along = 0f;
        r.lies = flesh ? LieFlesh : LieProp;
        r.go.SetActive(false);
        riders.Add(r);
        busyTill = Mathf.Max(busyTill, r.startAt + DropFor);
    }

    private Rider NewRider()
    {
        Rider r = new Rider();
        r.go = new GameObject("Shred Piece");
        r.go.layer = gameObject.layer;
        r.t = r.go.transform;
        r.t.SetParent(transform, false);
        r.filter = r.go.AddComponent<MeshFilter>();
        r.look = r.go.AddComponent<MeshRenderer>();
        r.look.shadowCastingMode = ShadowCastingMode.Off;
        r.look.lightProbeUsage = LightProbeUsage.BlendProbes;
        r.look.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return r;
    }

    // Room for another piece: the one that's lain longest goes (none lying: the oldest).
    private void Oldest()
    {
        int best = -1;
        for (int i = 0; i < riders.Count; i++)
        {
            if (riders[i].stage == Lying && (best < 0 || riders[i].since < riders[best].since)) best = i;
        }
        Recycle(best >= 0 ? best : 0);
    }

    private void Recycle(int i)
    {
        Rider r = riders[i];
        riders.RemoveAt(i);
        if (r.go == null) return;
        r.go.SetActive(false);
        spare.Push(r);
    }

    // The pieces: falling onto the belt, riding it, flying off the spout, lying on the floor.
    private void Ride(float dt)
    {
        if (riders.Count == 0) return;
        float now = Time.time;
        Vector3 gravity = Physics.gravity;
        Vector3 way, up;
        int seg;
        for (int i = riders.Count - 1; i >= 0; i--)
        {
            Rider r = riders[i];
            if (r.go == null)
            {
                riders.RemoveAt(i);
                continue;
            }
            switch (r.stage)
            {
                case Waiting:
                    if (now < r.startAt) continue;
                    r.stage = Falling;
                    r.since = now;
                    r.from = Teeth + across * r.side + Random.insideUnitSphere * 0.03f;
                    r.at = r.from;
                    OnBelt(0f, out way, out up, out seg);
                    r.turn = Quaternion.LookRotation(way, up) * r.yaw;
                    r.go.SetActive(true);
                    break;
                case Falling:
                {
                    float k = Mathf.Clamp01((now - r.since) / DropFor);
                    Vector3 to = OnBelt(0f, out way, out up, out seg) + across * r.side + up * r.half;
                    r.at = Vector3.LerpUnclamped(r.from, to, k * k);
                    if (k >= 1f)
                    {
                        r.stage = Riding;
                        r.along = 0f;
                        Clatter(r, r.at, 0.25f);
                    }
                    break;
                }
                case Riding:
                    r.along += beltSpeed * dt;
                    if (r.along >= runOut)
                    {
                        // off the end of the spout
                        r.stage = Flying;
                        r.vel = Aim * Random.Range(1.2f, 1.9f) + Random.insideUnitSphere * 0.3f;
                        r.spin = Random.insideUnitSphere * 600f;
                        break;
                    }
                    r.at = OnBelt(r.along, out way, out up, out seg) + across * r.side + up * r.half;
                    r.turn = Quaternion.LookRotation(way, up) * r.yaw;
                    break;
                case Flying:
                    r.vel += gravity * dt;
                    r.at += r.vel * dt;
                    r.turn = Quaternion.Euler(r.spin * dt) * r.turn;
                    if (r.at.y - r.half <= floorY)
                    {
                        // down on the floor, lying flat
                        r.at.y = floorY + r.half;
                        r.turn = Quaternion.Euler(0f, r.turn.eulerAngles.y, 0f);
                        r.stage = Lying;
                        r.since = now;
                        if (r.flesh)
                        {
                            Bleed();
                            Wet(r.at, 0.45f, 1.15f);
                        }
                        else
                        {
                            Clatter(r, r.at, 0.4f);
                        }
                    }
                    break;
                case Lying:
                {
                    float age = now - r.since;
                    if (age < r.lies) continue;
                    float k = (age - r.lies) / ShrinkFor;
                    if (k >= 1f)
                    {
                        Recycle(i);
                        continue;
                    }
                    r.t.localScale = r.scale * (1f - k);
                    continue;
                }
            }
            r.t.SetPositionAndRotation(r.at - r.turn * r.centre, r.turn);
        }
    }

    private void Clatter(Rider r, Vector3 at, float volume)
    {
        if (r.clatter == null || r.clatter.Length == 0) return;
        if (Time.time - clatteredAt < 0.06f) return;
        clatteredAt = Time.time;
        Sfx.Play(r.clatter, at, volume, 1.15f, 1.45f);
    }

    // Flesh landing under the spout: a pool of blood there, growing with each piece, kept a while after.
    private void Bleed()
    {
        poolUntil = Time.time + PoolKept;
        if (pool >= 0)
        {
            poolSize = Mathf.Min(poolSize + 0.035f, Mathf.Max(poolRoom, 0.1f));
            if (GillaSplatter.Resize(pool, poolSize)) return;
            pool = -1;
        }
        poolSize = 0.18f;
        Vector3 at = pile;
        Vector3 n = Vector3.up;
        Collider on = null;
        RaycastHit hit;
        if (Physics.Raycast(pile + Vector3.up * 0.4f, Vector3.down, out hit, 1.5f, Solid, QueryTriggerInteraction.Ignore))
        {
            at = hit.point;
            n = hit.normal;
            on = hit.collider;
        }
        pool = GillaSplatter.Pool(at, n, on, poolSize, PoolMost, this, out poolRoom);
    }

    // A crunch (one of clips), not too often.
    private void Crunch(AudioClip[] clips, Vector3 at, float volume, float lo, float hi)
    {
        if (clips == null || clips.Length == 0) return;
        if (Time.time - crunchedAt < 0.12f) return;
        crunchedAt = Time.time;
        Sfx.Play(clips, at, volume, lo, hi);
    }

    // Wet at `at`: a squelch (the gore's chew sounds) and now and then a spray of blood, not too often.
    private void Wet(Vector3 at, float volume, float pitch)
    {
        if (Time.time - wetAt < 0.22f) return;
        wetAt = Time.time;
        if (gore == null) gore = Resources.Load<GillaGoreAssets>("GillaGore");
        if (gore == null) return;
        AudioClip[] chew = gore.chewSounds;
        if (chew != null && chew.Length > 0) Sfx.Play(chew, at, volume, pitch * 0.85f, pitch);
        if (gore.spray != null && Random.value < 0.5f)
        {
            Blood.Burst(at + Vector3.up * 0.05f, Vector3.up, gore.spray, 0.5f);
        }
    }

    private bool EatingNow(GillaCorpse c, int part)
    {
        for (int i = 0; i < going.Count; i++)
        {
            Going g = going[i];
            if (g.body == c && (g.part == part || g.part == 0)) return true;
        }
        return false;
    }

    // A thing's middle: its first body's, else its pivot.
    private static Vector3 Middle(Transform thing)
    {
        Rigidbody rb = thing.GetComponentInChildren<Rigidbody>();
        return rb != null ? rb.worldCenterOfMass : thing.position;
    }

    // Going in: no more physics on it (it's carried down), nothing to bump.
    private static void Hush(Transform thing)
    {
        Rigidbody[] bodies = thing.GetComponentsInChildren<Rigidbody>();
        for (int i = 0; i < bodies.Length; i++)
        {
            if (!bodies[i].isKinematic)
            {
                bodies[i].linearVelocity = Vector3.zero;
                bodies[i].angularVelocity = Vector3.zero;
            }
            bodies[i].isKinematic = true;
        }
        Collider[] cols = thing.GetComponentsInChildren<Collider>();
        for (int i = 0; i < cols.Length; i++) cols[i].enabled = false;
    }

    // A unit cube's mesh (the built-in one), kept.
    private Mesh Cube()
    {
        if (cube != null) return cube;
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube = g.GetComponent<MeshFilter>().sharedMesh;
        g.SetActive(false);
        Destroy(g);
        return cube;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        for (int i = 0; i < going.Count; i++)
        {
            Going g = going[i];
            if (g.copy && g.thing != null) Destroy(g.thing.gameObject);
        }
        going.Clear();
        if (pool >= 0) GillaSplatter.Unkeep(pool);
        pool = -1;
        if (beltMat != null) Destroy(beltMat);
        if (fleshMade != null) Destroy(fleshMade);
    }
}
