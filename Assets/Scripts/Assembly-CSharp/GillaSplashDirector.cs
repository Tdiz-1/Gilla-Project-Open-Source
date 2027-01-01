// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Fusion;
using UnityEngine;

// DON'T SPLASH: puts out the platforms of the shared layout (per map variant, GillaSplashModes), spawns the
// pools' water monsters, and handles you in the water: splashes and wakes the monsters hear, drag, breath,
// the pit variant's fall, riding the floating platforms, and asking the game to sink what you stand on.
public partial class GillaSplashDirector : MonoBehaviour
{
    public GillaSplashPool[] pools = new GillaSplashPool[0];
    [Tooltip("One of each kind of platform, off (GillaSplashLayout.Kinds, in order): what's put out is copies.")]
    public GameObject[] kinds = new GameObject[0];
    [Tooltip("Each level's tiles for a platform's deck and sides, and the black of an outline.")]
    public Material[] decks = new Material[0];
    [Tooltip("Each level's tiles for a platform's deck and sides, and the black of an outline.")]
    public Material[] sides = new Material[0];
    public Material outline;
    [Tooltip("Gilla_SplashMonster: one made for each pool.")]
    public GameObject monsterPrefab;
    [Tooltip("The dock: where you start (the mode's PLAY puts you here) and where you're put back when it has you.")]
    public Transform spawn;
    [Header("You in the water")]
    [Tooltip("How fast it takes your speed away while you're in it up to your body (per second).")]
    public float drag = 1.6f;
    [Tooltip("While you're in it: how often it hears you (s), moving about; every second, keeping still.")]
    public float noiseEvery = 0.25f;
    [Tooltip("How long (s) you can keep your head under before the pool's monster comes for you (a variant's own breath wins).")]
    public float breath = 1f;
    [Tooltip("Something big falling in, a hand dipping in, moving about in it.")]
    public AudioClip[] splashSounds;
    [Tooltip("Something big falling in, a hand dipping in, moving about in it.")]
    public AudioClip[] dipSounds;
    [Tooltip("Something big falling in, a hand dipping in, moving about in it.")]
    public AudioClip[] wadeSounds;
    [Tooltip("A platform going under.")]
    public AudioClip[] sinkSounds;

    private readonly List<GameObject> local = new List<GameObject>();
    private float offlineFor;
    private float nextCheck;
    private readonly bool[] wasIn = new bool[4];
    private readonly Vector3[] lastAt = new Vector3[4];
    private readonly float[] nextWake = new float[4];
    private readonly Dictionary<Transform, (Vector3 at, float next)> others = new Dictionary<Transform, ValueTuple<Vector3, float>>();
    private Vector3 lastNoise;
    private float nextNoise;
    private float underFor;
    private Renderer murk;
    private Material murkMat;
    private AudioLowPassFilter muffle;
    private readonly float[] asked = new float[128];
    private readonly float[] sunk = new float[128];
    private static readonly int SunkId = Shader.PropertyToID("_GillaSunk");
    private readonly List<GameObject> standing = new List<GameObject>();
    private readonly List<int> standingKinds = new List<int>();
    private readonly List<GillaSinkPlatform> sinkers = new List<GillaSinkPlatform>();
    private Transform[] hallGroups = new Transform[0];
    // Per style (NORMAL, SKYRISE, DEEP END), per kind: the copies put away.
    private Stack<GameObject>[][] spare;
    private bool[] hasPlatforms;
    // A pool that lost its platforms: its footprint map is cleared later, one pool a frame.
    private bool[] stale;
    private int hallsOut = int.MinValue;
    private int built;
    private int builtCheck;
    private int standingStyle;
    private readonly Dictionary<GillaSplashMonster, Transform[]> limbs = new Dictionary<GillaSplashMonster, Transform[]>();
    private readonly Dictionary<Transform, (Vector3 at, float next)> wading = new Dictionary<Transform, ValueTuple<Vector3, float>>();
    // Whoever rides the floating platforms: (head height last frame, falling speed, platform under them).
    private readonly Dictionary<UnityEngine.Object, (float headY, float speed, GillaSinkPlatform on)> riders = new Dictionary<UnityEngine.Object, ValueTuple<float, float, GillaSinkPlatform>>();
    // Your hands and feet holding on to a floating platform: the platform, where (world, then this
    // frame's move) and where on it.
    private readonly GillaSinkPlatform[] heldBy = new GillaSinkPlatform[3];
    private readonly Vector3[] heldAt = new Vector3[3];
    private readonly Vector3[] heldIn = new Vector3[3];
    private static readonly Collider[] nearby = new Collider[16];
    private AudioSource wind;
    private AudioLowPassFilter windCut;
    private float windLevel;

    public static GillaSplashDirector Instance { get; private set; }

    public int Style { get; private set; }

    public IReadOnlyList<GameObject> Standing { get { return standing; } }

    public IReadOnlyList<GillaSinkPlatform> Sinkers { get { return sinkers; } }

    public Transform HallGroup(int hall)
    {
        return hallGroups[hall];
    }

    public GillaSplashLayout.Hall[] Halls
    {
        get
        {
            return pools.Select(p => new GillaSplashLayout.Hall
            {
                water = p.area,
                pillars = p.standing.Select(s => new Vector3(s.at.x, s.at.y, s.half.x)).ToArray()
            }).ToArray();
        }
    }

    private void Awake()
    {
        Instance = this;
        Prepare();
        Shader.SetGlobalFloatArray(SunkId, sunk);
        for (int i = 0; i < pools.Length; i++)
        {
            GillaSplashPool pool = pools[i];
            if (pool != null)
            {
                pool.Lay(new List<GillaSplashPool.Footprint>());
            }
        }
    }

    private void Prepare()
    {
        if (spare != null) return;
        spare = Enumerable.Range(0, 3)
            .Select(s => GillaSplashLayout.KindsOf(s).Select(_ => new Stack<GameObject>()).ToArray())
            .ToArray();
        hasPlatforms = new bool[pools.Length];
        stale = new bool[pools.Length];
        hallGroups = new Transform[pools.Length];
        Transform root = new GameObject("Platforms").transform;
        root.SetParent(transform, false);
        for (int i = 0; i < pools.Length; i++)
        {
            hallGroups[i] = new GameObject("Hall " + (i + 1).ToString()).transform;
            hallGroups[i].SetParent(root, false);
        }
    }

    public void Preview(int style, int round, int seed)
    {
        Prepare();
        style = Usable(style);
        Style = style;
        System.Random rng = new System.Random(seed);
        Put(Halls.SelectMany(hall => GillaSplashLayout.MakeHall(hall, style, round, rng, k => Laid(style, k))).ToList());
        while (LayStale())
        {
        }
    }

    // The style if this map has its variant (its shell and kinds), else NORMAL.
    private int Usable(int style)
    {
        GillaSplashModes modes = GillaSplashModes.Find();
        if (modes != null)
        {
            return modes.Has(style) ? style : 0;
        }
        return 0;
    }

    // The platform models of the style put out now: the variant's own, or the director's.
    private GameObject[] KindsOut
    {
        get
        {
            if (Style != 0)
            {
                GillaSplashModes modes = GillaSplashModes.Find();
                if (modes != null && modes.modes != null && Style < modes.modes.Length && modes.modes[Style] != null)
                {
                    return modes.modes[Style].kinds;
                }
            }
            return kinds;
        }
    }

    // Whether this kind has a model in this style (the layout leaves out the ones it hasn't).
    public bool Laid(int style, int kind)
    {
        GillaSplashModes modes = GillaSplashModes.Find();
        GameObject[] these = kinds;
        if (style != 0 && modes != null && modes.modes != null && style < modes.modes.Length)
        {
            these = modes.modes[style].kinds;
        }
        if (kind < 0 || these == null || kind >= these.Length)
        {
            return true;
        }
        return these[kind] != null;
    }

    // Clears one stale pool's footprint map; true if there was one.
    private bool LayStale()
    {
        int i = Array.IndexOf(stale, true);
        if (i >= 0)
        {
            stale[i] = false;
            pools[i].Lay(new List<GillaSplashPool.Footprint>());
        }
        return i >= 0;
    }

    private void FollowLayout()
    {
        GillaSplashGame game = GillaSplashGame.Current;
        if (game == null || !game.Live || game.Layouts == 0) return;
        if (game.Layouts == built && game.LayoutCheck == builtCheck) return;
        if (game.LayoutCheck != game.CheckNow()) return;
        built = game.Layouts;
        builtCheck = game.LayoutCheck;
        Style = Usable(game.Map);
        List<GillaSplashLayout.Spot> spots = new List<GillaSplashLayout.Spot>(game.PlatformCount);
        for (int i = 0; i < game.PlatformCount; i++)
        {
            spots.Add(GillaSplashLayout.Unpack(game.Platforms[i]));
        }
        Put(spots);
    }

    private void Put(List<GillaSplashLayout.Spot> spots)
    {
        Stopwatch watch = Stopwatch.StartNew();
        for (int i = 0; i < standing.Count; i++)
        {
            standing[i].SetActive(false);
            spare[standingStyle][standingKinds[i]].Push(standing[i]);
        }
        standing.Clear();
        standingKinds.Clear();
        sinkers.Clear();
        Array.Clear(sunk, 0, sunk.Length);
        Array.Clear(asked, 0, asked.Length);
        Shader.SetGlobalFloatArray(SunkId, sunk);
        standingStyle = Style;

        // The variant: its shell on, the pools reshaped (true if that changed anything).
        GillaSplashModes modes = GillaSplashModes.Find();
        bool changed = modes != null ? modes.Show(Style, pools) : false;
        GillaSplashModes.Mode mode = GillaSplashModes.Current;
        GameObject[] models = KindsOut;
        GillaSplashLayout.Kind[] kindsNow = GillaSplashLayout.KindsOf(Style);
        List<GillaSplashPool.Footprint>[] lays = pools.Select(_ => new List<GillaSplashPool.Footprint>()).ToArray();
        bool[] stood = new bool[pools.Length];
        float y = pools.Length != 0 ? pools[0].HomeY : 0f;

        for (int i = 0; i < spots.Count; i++)
        {
            GillaSplashLayout.Spot spot = spots[i];
            if (spot.kind < 0 || spot.kind >= models.Length || spot.kind >= kindsNow.Length) continue;
            if (models[spot.kind] == null) continue;
            int hall = Array.FindIndex(pools, p =>
                spot.x >= p.area.x && spot.x - (p.area.x + p.area.width) < 0f &&
                spot.z >= p.area.y && spot.z < p.area.y + p.area.height);
            if (hall < 0) continue;

            GillaSplashLayout.Kind info = kindsNow[spot.kind];
            Stack<GameObject> stack = spare[Style][spot.kind];
            GameObject go = stack.Count > 0 ? stack.Pop() : Instantiate(models[spot.kind], hallGroups[hall]);
            Transform t = go.transform;
            t.SetParent(hallGroups[hall], false);
            t.localPosition = new Vector3(spot.x, y + GillaSplashLayout.Lift(Style, in spot), spot.z);
            t.localRotation = GillaSplashLayout.Turn(Style, in spot);

            if (info.Tiled)
            {
                MeshRenderer[] renderers = go.GetComponentsInChildren<MeshRenderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    MeshRenderer renderer = renderers[r];
                    if (renderer.name == "Hanger") continue;
                    bool frame = renderer.name == "Frame";
                    Material[] mats = new Material[2];
                    mats[0] = frame ? outline : decks[hall];
                    mats[1] = frame ? outline : sides[hall];
                    renderer.sharedMaterials = mats;
                }
            }

            GillaSinkPlatform sink = go.GetComponent<GillaSinkPlatform>();
            if (sink != null)
            {
                sink.index = i;
                sink.home = t.localPosition;
                sink.homeTurn = t.localRotation;
                float over = sink.over;
                float keel = sink.keel;
                float depth;
                if (mode.Swims && keel > 0f)
                {
                    // Floating: it goes under as far as its keel and size let it in this variant's water.
                    float size = info.across > info.along ? info.across : info.along;
                    depth = Mathf.Max(over + 0.6f, mode.depth - keel + -0.1f + size * -0.035f);
                }
                else
                {
                    depth = Mathf.Max(mode.fall, over + 0.6f);
                }
                sink.depth = depth;
                sink.drops = mode.drops;
                sink.sway = mode.sway;
                sink.Buoy(mode.Swims, new Vector2(info.across, info.along));
                sinkers.Add(sink);
            }
            go.SetActive(true);
            standing.Add(go);
            standingKinds.Add(spot.kind);
            stood[hall] = true;
            if (mode.stands)
            {
                lays[hall].Add(new GillaSplashPool.Footprint
                {
                    at = new Vector2(spot.x, spot.z),
                    half = new Vector2(info.across, info.along) * 0.5f,
                    yaw = spot.yaw,
                    which = info.safe ? 0 : i + 1
                });
            }
        }

        for (int p = 0; p < pools.Length; p++)
        {
            if (stood[p])
            {
                pools[p].Lay(lays[p]);
                stale[p] = false;
            }
            else if (changed || hasPlatforms[p])
            {
                stale[p] = true;
            }
            hasPlatforms[p] = stood[p];
        }
        hallsOut = int.MinValue;
        Physics.SyncTransforms();
        UnityEngine.Debug.Log(string.Format("[GillaSplashDirector] {0} platforms out, {1} that sink, in {2} ms", standing.Count, sinkers.Count, watch.ElapsedMilliseconds));
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
        ClearLocal();
        if (murkMat != null)
        {
            Destroy(murkMat);
        }
    }

    private void Update()
    {
        FollowLayout();
        LayStale();
        Spawning();
        You(Time.deltaTime);
        Wakes(Time.deltaTime);
        Weighing(Time.deltaTime);
        Sinking();
        Wading(Time.deltaTime);
        HallsOut();
    }

    // The floating platforms (variants with water to swim): whoever stands on them pushes them down.
    private void Weighing(float dt)
    {
        GillaSplashModes.Mode mode = GillaSplashModes.Current;
        if (!mode.Swims || sinkers.Count == 0 || dt <= 0f)
        {
            if (riders.Count > 0)
            {
                riders.Clear();
            }
            return;
        }
        GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
        if (gt != null && gt.bodyCollider != null && gt.headCollider != null)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            GillaSinkPlatform on = null;
            if (gt.IsHandTouching(true) && !gt.leftHandDisabled)
            {
                on = Touch(gt.leftHandFollower.position, 0.12f, null, ref sum, ref n);
            }
            if (gt.IsHandTouching(false) && !gt.rightHandDisabled)
            {
                on = Touch(gt.rightHandFollower.position, 0.12f, on, ref sum, ref n);
            }
            CapsuleCollider body = gt.bodyCollider;
            Vector3 feet = body.transform.TransformPoint(body.center) + Vector3.down * (body.height * 0.5f * body.transform.lossyScale.y);
            on = Touch(feet, 0.1f, on, ref sum, ref n);
            Ride(gt, gt.headCollider.transform.position.y, dt, on, sum, n);
        }
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape.IsLocal || ape.head == null) continue;
            Vector3 sum = Vector3.zero;
            int n = 0;
            GillaSinkPlatform on = null;
            if (ape.leftHand != null)
            {
                on = Touch(ape.leftHand.position, 0.1f, null, ref sum, ref n);
            }
            if (ape.rightHand != null)
            {
                on = Touch(ape.rightHand.position, 0.1f, on, ref sum, ref n);
            }
            Ride(ape, ape.head.position.y, dt, on, sum, n);
        }
        if (riders.Count > 64)
        {
            riders.Clear();
        }
    }

    // A floating platform just under this point (only the one already found counts), adding where it's touched.
    private static GillaSinkPlatform Touch(Vector3 at, float reach, GillaSinkPlatform on, ref Vector3 sum, ref int n)
    {
        RaycastHit hit;
        if (Physics.Raycast(at + Vector3.up * 0.06f, Vector3.down, out hit, reach + 0.06f, ~0x1700, QueryTriggerInteraction.Ignore))
        {
            GillaSinkPlatform p = hit.rigidbody != null ? hit.rigidbody.GetComponent<GillaSinkPlatform>() : null;
            if (p != null && p.floats && (on == null || p == on))
            {
                sum += hit.point;
                n++;
                on = p;
            }
        }
        return on;
    }

    // Presses the platform where it's touched; landing on it from a fall presses harder (up to 8 m/s).
    private void Ride(UnityEngine.Object who, float headY, float dt, GillaSinkPlatform on, Vector3 sum, int n)
    {
        float speed = 0f;
        GillaSinkPlatform was = null;
        (float headY, float speed, GillaSinkPlatform on) last;
        if (riders.TryGetValue(who, out last))
        {
            speed = last.speed + ((last.headY - headY) / dt - last.speed) * 0.5f;
            was = last.on;
        }
        riders[who] = (headY, speed, on);
        if (n >= 1 && on != null)
        {
            float landing = 0f;
            if (!(speed < 0f) && on != was)
            {
                landing = speed > 8f ? 8f : speed;
            }
            on.Press(sum / n, landing);
        }
    }

    // Only the halls near you (or all of them, mid-race, else none) have their platforms out.
    private void HallsOut()
    {
        Camera cam = Camera.main;
        GillaSplashPool pool = null;
        if (cam != null)
        {
            pool = GillaSplashPool.Near(cam.transform.position, 24f);
        }
        GillaSplashGame game = GillaSplashGame.Current;
        int want = -2;
        if (game != null && game.Live && game.Phase == 2)
        {
            want = -1;
        }
        if (pool != null)
        {
            want = pool.index;
        }
        if (want == hallsOut) return;
        hallsOut = want;
        for (int i = 0; i < hallGroups.Length; i++)
        {
            bool on = want == -1;
            if (want >= 0)
            {
                on = Math.Abs(i - want) < 2;
            }
            if (hallGroups[i].gameObject.activeSelf != on)
            {
                hallGroups[i].gameObject.SetActive(on);
            }
        }
    }

    // The monsters' hands and feet, wading: ripples and spray where they push through the water.
    private void Wading(float dt)
    {
        if (dt <= 0f) return;
        foreach (GillaSplashMonster monster in GillaSplashMonster.All)
        {
            if (monster == null) continue;
            Transform[] arr;
            if (!limbs.TryGetValue(monster, out arr))
            {
                Transform[] all = monster.GetComponentsInChildren<Transform>(true);
                arr = new string[] { "hand_L", "hand_R", "foot_L", "foot_R" }
                    .Select(n => all.FirstOrDefault(t => t.name == n)).ToArray();
                limbs[monster] = arr;
            }
            if ((monster.State & 0xFE) != 2) continue;
            for (int j = 0; j < arr.Length; j++)
            {
                Transform limb = arr[j];
                if (limb == null) continue;
                Vector3 pos = limb.position;
                Vector3 fwd = monster.transform.forward;
                float reach = j < 2 ? 0.7f : 0.65f;
                float drop = j < 2 ? 0.17f : 0.35f;
                Vector3 p = pos + fwd * reach + Vector3.down * drop;
                (Vector3 at, float next) prev;
                Vector3 prevAt = p;
                float next = 0f;
                if (wading.TryGetValue(limb, out prev))
                {
                    prevAt = prev.at;
                    next = prev.next;
                }
                GillaSplashPool pool = GillaSplashPool.At(p);
                if (pool != null && p.y < pool.Surface + 0.3f)
                {
                    float surface = pool.Surface;
                    float dx = p.x - prevAt.x;
                    float dz = p.z - prevAt.z;
                    if (Mathf.Sqrt(dx * dx + dz * dz) / dt > 1.2f && p.y > surface + -2f && Time.time >= next)
                    {
                        float s = pool.Surface;
                        GillaSplashPool.Ripple(new Vector3(p.x, s, p.z), 0.35f);
                        GillaVoxelSplash.Emit(new Vector3(p.x, s, p.z), 0.32f);
                        next = Time.time + 0.14f;
                    }
                }
                wading[limb] = (p, next);
            }
        }
        if (limbs.Count > 8)
        {
            limbs.Clear();
            wading.Clear();
        }
    }

    private static void Wake(Vector3 at, Vector3 was, float dt, ref float next)
    {
        if (dt <= 0f || Time.time < next) return;
        GillaSplashPool pool = GillaSplashPool.At(at);
        if (pool == null || !pool.In(at, -0.03f)) return;
        float dx = at.x - was.x;
        float dz = at.z - was.z;
        float speed = Mathf.Sqrt(dx * dx + dz * dz) / dt;
        if (speed < 0.35f) return;
        next = Time.time + 0.14f;
        at.y = pool.Surface;
        GillaSplashPool.Ripple(at, Mathf.Clamp(speed / 6f, 0.12f, 0.35f));
    }

    // Everyone else's hands and head moving through the water.
    private void Wakes(float dt)
    {
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape.IsLocal) continue;
            Transform[] parts = new Transform[] { ape.leftHand, ape.rightHand, ape.head };
            for (int i = 0; i < parts.Length; i++)
            {
                Transform t = parts[i];
                if (t == null) continue;
                (Vector3 at, float next) prev;
                Vector3 was;
                float next;
                if (others.TryGetValue(t, out prev))
                {
                    was = prev.at;
                    next = prev.next;
                }
                else
                {
                    was = t.position;
                    next = 0f;
                }
                Wake(t.position, was, dt, ref next);
                others[t] = (t.position, next);
            }
        }
        if (others.Count > 64)
        {
            others.Clear();
        }
    }
}
