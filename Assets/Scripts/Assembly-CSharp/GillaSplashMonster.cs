// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL and ARM64). Logic follows the shipped code.
using System.Collections.Generic;
using Fusion;
using UnityEngine;

// DON'T SPLASH's water monster (the mako): it prowls its pool, hears splashes, rushes whoever made one,
// follows them while they've something in the water, and has them. In the deep variants it swims
// (swimming controller, dives under, breaches up to bite). The state authority thinks; everyone shows it.
public partial class GillaSplashMonster : NetworkBehaviour
{
    public const byte Prowl = 0;
    public const byte Hear = 1;
    public const byte Rush = 2;
    public const byte Search = 3;
    public const byte Kill = 4;

    public MonsterBrain brain;
    [Header("Moving (m/s)")]
    public float prowlSpeed = 1.7f;
    [Tooltip("Its top speed coming for a splash: your fastest swing is 6.5 (the user, 2026-11-02, of its run: \"make it faster\"; it was 18).")]
    public float rushSpeed = 32f;
    public float accel = 55f;
    [Tooltip("How much faster it is each round of a game after the first, as a share of its speed (the user, 2026-11-04: \"as each round happens, make the mako faster\"), up to round 7.")]
    public float fasterEachRound = 0.12f;
    [Tooltip("Turning on the spot after a splash before it comes (s).")]
    public float hearSeconds = 0.45f;
    public float searchSeconds = 3f;
    [Tooltip("How much nearer to it someone else's splash has to be than whoever it's after, as a share of the way to them, to take it off them.")]
    public float switchShare = 0.4f;
    [Tooltip("A loud splash (someone falling in, a slap) this near (m) takes it off whoever it's after.")]
    public float switchNear = 3f;
    [Tooltip("Whoever it's after out of the water this long (s): it's lost them, and anyone else's splash will do.")]
    public float lostAfter = 1.5f;
    [Tooltip("How far ahead (s of their swimming) it goes for whoever it's following.")]
    public float lead = 0.25f;
    [Tooltip("Whoever it's after out of the water this long (s): it stops following where their head is.")]
    public float stillIn = 1.2f;
    [Tooltip("How close its mouth gets (m, across the water) to something of yours in it to have you.")]
    public float reach = 1.5f;
    [Header("How it sits in the water (m down from standing on the pool's floor; less than 0, up out of it)")]
    [Tooltip("Prowling: how high the top of its back is over its feet as it walks (m): it's sunk till that's just under the water, only its dorsal fin out of it, however deep its pool is.")]
    public float prowlBack = 2.48f;
    [Tooltip("The top of its back at the fin's foot (its `fin` bone): what's kept at the water as it prowls, where its wake comes off.")]
    public Transform prowlMark;
    [Tooltip("Coming for a splash, looking for it, and having you: its feet on the pool's floor, all of it over the water.")]
    public float rushSink;
    [Header("Deep water (the deep variants)")]
    [Tooltip("Hunting in a deep pool: how far down it swims, at least (m).")]
    public float swimSink = 1f;
    [Tooltip("Its swimming animations (used where the variant swims).")]
    public AnimatorOverrideController swimming;
    [Tooltip("Swimming: how high its back is over its root (m).")]
    public float swimBack = 1.456f;
    [Tooltip("Breaching to bite: how far back from you it comes up (m).")]
    public float breachAhead = 2.6f;
    [Tooltip("Breaching: room it needs in the pool past you (m).")]
    public float breachRoom = 4f;
    [Header("Sounds")]
    [Tooltip("As it hears a splash (one of them, pitched down).")]
    public AudioClip[] hearSounds;
    [Tooltip("Its body ploughing through the water as it rushes.")]
    public AudioClip[] surgeSounds;

    public static readonly List<GillaSplashMonster> All = new List<GillaSplashMonster>();
    private byte state;
    private int poolIndex;
    private int kills;
    private int seenKills;
    private PlayerRef victim;
    private float stateT;
    private float speed;
    private float animSpeed;
    private float pace = 1f;
    private float sink;
    private float lookWeight;
    private float wait;
    private float yawVel;
    private float repathAt;
    private float nextWake;
    private float surgeAt;
    private Vector3 target;
    private Vector3 look;
    // whoever it's after (the one whose splash it went for), and when it last knew they were in the water
    private PlayerRef quarry = PlayerRef.None;
    private float quarryHeard = -10f;
    private float heardTime = -10f;
    // where their head was last frame (flat) and how fast it's going, for leading them
    private Vector3 quarryWas;
    private Vector3 quarryVel;
    private bool quarryTracked;
    private bool chasing;
    private Vector3 heardAt;
    private PlayerRef heardFrom = PlayerRef.None;
    private readonly List<Vector3> path = new List<Vector3>();
    private GillaSplashPool pool;
    private Transform model;
    private Transform hat;
    private Vector3 modelRest;
    private Vector3 lastPos;
    private Quaternion modelTurn = Quaternion.identity;
    private float killSeconds;
    private float killSink;
    private float tilt;
    private float tiltVel;
    private float lastSink;
    // the point (model space) it pitches about as it dives and comes up
    private static readonly Vector3 TiltAbout = new Vector3(0f, 1.05f, -0.15f);
    private RuntimeAnimatorController walking;
    private Transform rootBone;
    private Vector3 killFrom;
    private Vector3 killRest;
    private bool carrying;
    private static readonly int KillHash = Animator.StringToHash("Kill");

    [Networked] private byte NetState { get; set; }
    [Networked] private float NetSpeed { get; set; }
    [Networked] private float NetPace { get; set; }
    [Networked] private float NetSink { get; set; }
    [Networked] private Vector3 NetLook { get; set; }
    [Networked] private float NetLookWeight { get; set; }
    [Networked] private int NetKills { get; set; }
    [Networked] private PlayerRef NetVictim { get; set; }
    [Networked] public byte NetPool { get; set; }

    public bool Live
    {
        get
        {
            if (Object == null) return false;
            if (!Object.Runner) return false;
            return Object.Runner.Exists(Object);
        }
    }

    private bool Authority
    {
        get
        {
            if (!Live) return true;
            return Object != null && Object.HasStateAuthority;
        }
    }

    public byte State { get { return state; } }

    public int PoolIndex
    {
        get { return Live ? NetPool : poolIndex; }
        set
        {
            poolIndex = value;
            if (Live && Object != null && Object.HasStateAuthority)
            {
                NetPool = (byte)value;
            }
        }
    }

    public bool Hunting { get { return (byte)(state - 1) < 3; } }

    public Vector3 Mouth
    {
        get
        {
            if (brain != null && brain.face != null)
            {
                return brain.face.position;
            }
            return transform.position + transform.forward;
        }
    }

    public Vector3 Mark
    {
        get
        {
            if (prowlMark != null) return prowlMark.position;
            return Mouth;
        }
    }

    // 1, plus fasterEachRound for each round of the game after the first (up to round 7).
    public float RoundPace
    {
        get
        {
            GillaSplashGame game = GillaSplashGame.Current;
            if (game != null && game.Live)
            {
                int round = Mathf.Min(game.Round, 7);
                return fasterEachRound * Mathf.Max(round - 1, 0) + 1f;
            }
            return 1f;
        }
    }

    // It swims: the variant swims and it has its swimming animations.
    private bool Deep
    {
        get
        {
            if (swimming == null) return false;
            return GillaSplashModes.Current.Swims;
        }
    }

    private GillaSplashPool Pool
    {
        get
        {
            if (pool != null && pool.index == PoolIndex) return pool;
            pool = GillaSplashPool.All.Find(p => p.index == PoolIndex);
            return pool;
        }
    }

    // How far down it sits with its back at the water, swimming.
    private float SurfaceSink
    {
        get
        {
            GillaSplashPool p = Pool;
            return swimBack - (p != null ? p.Footing : 0.65f);
        }
    }

    private void Awake()
    {
        if (brain == null) brain = GetComponent<MonsterBrain>();
        brain.Puppet = true;
        if (brain.animator != null)
        {
            model = brain.animator.transform;
        }
        hat = transform.Find("SantaHat");
        if (model != null)
        {
            modelRest = model.localPosition;
            modelTurn = model.localRotation;
        }
        if (brain.animator != null)
        {
            walking = brain.animator.runtimeAnimatorController;
        }
        if (model != null)
        {
            Transform[] bones = model.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i].name == "root")
                {
                    rootBone = bones[i];
                    break;
                }
            }
        }
        float ks = brain.killSeconds;
        sink = prowlBack + -0.65f;
        lastSink = sink;
        killSeconds = ks > 0f ? ks : 3.4f;
        lastPos = transform.position;
    }

    private void OnEnable()
    {
        All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    // Grabbed on sight: the kill cam takes you (and you die out of a game), and it has you.
    public void Catch()
    {
        if (state == Kill) return;
        KillCam cam = KillCam.Local;
        if (cam == null || cam.Busy) return;
        if (!cam.Begin(brain, Sent())) return;
        brain.PlayKill();
        if (Live && !(Object != null && Object.HasStateAuthority))
        {
            RPC_Caught();
            return;
        }
        StartKill(Live ? Runner.LocalPlayer : PlayerRef.None);
    }

    // Where the kill cam sends you after: in a game, the lobby (and you're out of the race); else the spawn.
    private static Transform Sent()
    {
        GillaSplashGame game = GillaSplashGame.Current;
        GillaSplashLobby lobby = GillaSplashLobby.Current;
        if (game != null && game.Live && lobby != null && lobby.lobby != null)
        {
            if (game.Phase == 2)
            {
                game.RPC_Died();
            }
            return lobby.lobby;
        }
        GillaSplashDirector director = GillaSplashDirector.Instance;
        if (director == null) return null;
        return director.spawn;
    }

    private void StartKill(PlayerRef who)
    {
        state = Kill;
        stateT = 0f;
        speed = 0f;
        path.Clear();
        victim = who;
        kills++;
        Vector3? face = null;
        if (Live && Runner.LocalPlayer != who)
        {
            brain.PlayKill();
            foreach (NetworkApe ape in NetworkApe.All)
            {
                if (ape != null && ape.Owner == who && ape.head != null)
                {
                    face = ape.head.position;
                    break;
                }
            }
        }
        else if (KillCam.Local != null && KillCam.Local.head != null)
        {
            face = KillCam.Local.head.position;
        }
        if (!face.HasValue) return;
        Vector3 at = face.Value;
        if (Deep)
        {
            // Comes up under you: as far down as gets its mouth to you, no deeper than the pool lets it.
            GillaSplashPool p = Pool;
            float extra = 0f;
            if (p != null)
            {
                float most = Mathf.Max(p.depth - swimBack + -4f + -0.15f, 0f);
                float want = p.Surface + 0.15f - at.y;
                extra = Mathf.Clamp(want, 0f, most);
            }
            float s = SurfaceSink + extra;
            tiltVel = 0f;
            tilt = 0f;
            killSink = s;
            sink = s;
            LineUp(at);
            return;
        }
        if (Flat(Mouth - at).magnitude > reach && Pool != null)
        {
            transform.position = Floor(Pool.FreeNear(at));
        }
        Face(at, 1f);
    }

    // Swimming up to bite: faces you, turning in 45° steps until there's water behind it to come up
    // from and ahead of it to go into, and puts itself breachAhead back from you.
    private void LineUp(Vector3 at)
    {
        GillaSplashPool p = Pool;
        Vector3 pos = transform.position;
        float dx = at.x - pos.x;
        float dz = at.z - pos.z;
        float turn = 0f;
        if (model != null)
        {
            turn = modelTurn.eulerAngles.y;
        }
        float yaw;
        if (dx * dx + dz * dz > 0.0001f)
        {
            yaw = Quaternion.LookRotation(new Vector3(dx, 0f, dz), Vector3.up).eulerAngles.y;
        }
        else
        {
            yaw = transform.eulerAngles.y + turn;
        }
        float y;
        Vector3 forward;
        int i = 0;
        while (true)
        {
            y = yaw;
            if (i != 8)
            {
                int k = (i + 1) >> 1;
                y = yaw + ((i & 1) == 0 ? k : -k) * 45f;
            }
            forward = Quaternion.Euler(0f, y, 0f) * Vector3.forward;
            if (i == 8 || p == null) break;
            if (p.Over(at - forward * breachAhead) && p.Over(at + forward * breachRoom)) break;
            i++;
        }
        transform.rotation = Quaternion.Euler(0f, y - turn, 0f);
        transform.position = Floor(at - forward * breachAhead);
    }

    // Swimming, the kill clip moves the rig's root: carry the monster with it (the authority), and keep
    // the root where it was, so it lunges out of the water and not out of its own body.
    private void LateUpdate()
    {
        Animator anim = brain.animator;
        if (!Deep || rootBone == null || model == null || anim == null)
        {
            carrying = false;
            return;
        }
        int now = anim.GetCurrentAnimatorStateInfo(0).shortNameHash;
        bool moving = anim.IsInTransition(0);
        int next = moving ? anim.GetNextAnimatorStateInfo(0).shortNameHash : 0;
        bool inKill = now == KillHash || next == KillHash;
        // leaving the kill clip for something else
        bool leaving = now == KillHash && moving && next != KillHash;
        if (!inKill && !leaving)
        {
            carrying = false;
            return;
        }
        Vector3 local = model.InverseTransformPoint(rootBone.position);
        if (!carrying)
        {
            killRest = local;
            carrying = true;
            killFrom = transform.position;
        }
        Vector3 moved = model.TransformVector(new Vector3(local.x - killRest.x, 0f, local.z - killRest.z));
        if (!leaving && Authority && state == Kill)
        {
            transform.position = Floor(killFrom + moved);
        }
        Vector3 root = rootBone.position;
        rootBone.position = new Vector3(root.x - moved.x, root.y, root.z - moved.z);
    }

    private void Begin(byte s)
    {
        state = s;
        stateT = 0f;
        if (s != Prowl) return;
        wait = Random.Range(0.5f, 2.5f);
    }

    private void Update()
    {
        brain.Puppet = true;
        // A pit has no water: no monster in it.
        bool pit = GillaSplashModes.Current.pit;
        if (model != null && model.gameObject.activeSelf == pit)
        {
            model.gameObject.SetActive(!pit);
        }
        if (hat != null && hat.gameObject.activeSelf == pit)
        {
            hat.gameObject.SetActive(!pit);
        }
        if (pit)
        {
            brain.ShowChasing(false);
            return;
        }
        RuntimeAnimatorController controller = Deep ? swimming : walking;
        if (brain.animator != null && controller != null && state != Kill && brain.animator.runtimeAnimatorController != controller)
        {
            brain.animator.runtimeAnimatorController = controller;
        }
        float dt = Time.deltaTime;
        if (Authority && !MonsterBrain.Frozen)
        {
            Think(dt);
        }
        Show(dt);
    }

    private void Think(float dt)
    {
        GillaSplashPool p = Pool;
        chasing = false;
        stateT += dt;
        float roundPace = RoundPace;
        float back = prowlBack;
        float footing = p != null ? p.Footing : 0.65f;
        float rush = rushSpeed;
        float modePace = GillaSplashModes.Current.pace;
        bool deepPool = p != null && p.depth > p.Footing + 1f;
        if (p != null)
        {
            transform.position = Floor(transform.position);
        }
        float wantSink = back - footing;
        float want = 0f;
        float lookTo = 0f;
        float rushWant;

        if (state <= Hear)
        {
            if (state == Prowl)
            {
                if (path.Count != 0)
                {
                    want = roundPace * prowlSpeed;
                }
                else
                {
                    wait -= dt;
                    if (wait <= 0f && p != null)
                    {
                        target = p.RandomSpot(transform.position, 6f);
                        path.AddRange(p.Path(transform.position, target));
                        wait = Random.Range(2f, 5f);
                    }
                }
            }
            else
            {
                wantSink = deepPool ? swimSink : rushSink;
                Face(target, dt);
                lookTo = 1f;
                if (stateT >= hearSeconds)
                {
                    stateT = 0f;
                    state = Rush;
                    repathAt = 0f;
                }
            }
        }
        else if (state == Rush)
        {
            wantSink = deepPool ? swimSink : rushSink;
            Vector3 at;
            chasing = Following(p, out at);
            if (chasing)
            {
                float fx = at.x - target.x;
                float fz = at.z - target.z;
                if (fx * fx + fz * fz > 0.09f)
                {
                    repathAt = Mathf.Min(repathAt, Time.time + 0.1f);
                }
                target = at;
            }
            if (Time.time >= repathAt && p != null)
            {
                path.Clear();
                path.AddRange(p.Path(transform.position, target));
                repathAt = Time.time + (chasing ? 0.4f : 0.25f);
            }
            rushWant = roundPace * rush * modePace;
            if (chasing)
            {
                if (deepPool)
                {
                    wantSink = Dive(p);
                }
                lookTo = 1f;
                if (path.Count == 0)
                {
                    Face(target, dt);
                }
                want = rushWant;
            }
            else
            {
                lookTo = 1f;
                if (Flat(target - transform.position).magnitude < 0.6f || path.Count == 0)
                {
                    stateT = 0f;
                    state = Search;
                    path.Clear();
                }
                else
                {
                    want = rushWant;
                }
            }
        }
        else if (state == Search)
        {
            wantSink = deepPool ? swimSink : rushSink;
            lookTo = 0.8f;
            if (stateT >= searchSeconds)
            {
                Begin(Prowl);
                wait = Random.Range(1f, 3f);
                quarry = PlayerRef.None;
            }
        }
        else if (state == Kill)
        {
            wantSink = rushSink;
            if (stateT >= killSeconds)
            {
                if (Time.time - heardTime < 2f)
                {
                    // someone splashed while it had you: straight after them
                    target = heardAt;
                    quarry = heardFrom;
                    quarryTracked = false;
                    quarryHeard = Time.time;
                    state = Rush;
                    stateT = 0f;
                    repathAt = 0f;
                }
                else
                {
                    Begin(Prowl);
                    wait = Random.Range(2f, 4f);
                    quarry = PlayerRef.None;
                }
            }
        }

        bool deep = Deep;
        if (deep)
        {
            if ((byte)(state - 1) <= 2)
            {
                wantSink = p != null ? Dive(p) : 0f;
            }
            else
            {
                wantSink = 0f;
            }
            if (state == Kill)
            {
                wantSink = killSink;
            }
            else if (wantSink <= SurfaceSink + 0.5f)
            {
                wantSink = SurfaceSink;
            }
        }

        float rate = want > speed ? accel : accel * 1.5f;
        speed = Mathf.MoveTowards(speed, want, roundPace * rate * dt);

        if (path.Count >= 1)
        {
            if (speed > 0.01f)
            {
                Vector3 next = path[0];
                Vector3 pos = transform.position;
                float dx = next.x - pos.x;
                float dz = next.z - pos.z;
                if (path.Count == 1 && !chasing)
                {
                    // easing into the last point
                    speed = Mathf.Min(speed, Mathf.Max(prowlSpeed, Mathf.Sqrt(dx * dx + dz * dz) * 4f));
                }
                float step = speed * dt;
                float sq = dx * dx + dz * dz;
                float dist = Mathf.Sqrt(sq);
                if (dist <= step)
                {
                    transform.position = Floor(path[0]);
                    path.RemoveAt(0);
                }
                else
                {
                    Vector3 dir = dist > 1e-05f ? new Vector3(dx / dist, 0f, dz / dist) : Vector3.zero;
                    transform.position = Floor(pos + dir * step);
                }
                if (sq > 0.0001f)
                {
                    Vector3 now = transform.position;
                    Face(new Vector3(now.x + dx, now.y, now.z + dz), dt);
                }
            }
        }
        else if (path.Count == 0 && state == Prowl)
        {
            speed = Mathf.MoveTowards(speed, 0f, accel * dt);
        }

        float sinkRate;
        if (wantSink < sink)
        {
            sinkRate = 4f;
        }
        else
        {
            sinkRate = deepPool && (byte)(state - 1) < 3 ? 5f : 0.5f;
        }
        sink = Mathf.MoveTowards(sink, wantSink, sinkRate * dt);

        if (state == Search)
        {
            Vector3 mouth = Mouth;
            Quaternion sweep = Quaternion.Euler(0f, Mathf.Sin(stateT * 1.7f) * 70f, 0f);
            look = mouth + sweep * transform.forward * 4f;
        }
        else
        {
            look = target + Vector3.up * 0.3f;
        }
        lookWeight = Mathf.MoveTowards(lookWeight, lookTo, dt * 3f);

        float walk = brain.walkSpeed;
        float run = Mathf.Max(brain.runSpeed, walk + 0.1f);
        float pc;
        if (speed > walk)
        {
            float k = 0f;
            if (walk != run) k = Mathf.Clamp01((speed - walk) / (run - walk));
            animSpeed = k + 1f;
            pc = Mathf.Min(speed / Mathf.Max(brain.clipRunSpeed, 0.01f), 3.2f);
        }
        else
        {
            animSpeed = speed / Mathf.Max(walk, 0.01f);
            pc = walk / Mathf.Max(brain.clipWalkSpeed, 0.01f);
        }
        pc = Mathf.Max(pc, 0.5f);
        pace = deep ? 1f : pc;
    }

    // A splash heard: it goes for it, unless it's after someone else and this one doesn't take it off
    // them (nearer to it by switchShare of the way to them, or a loud one within switchNear, or they've
    // been out of the water lostAfter).
    private void Heard(Vector3 at, PlayerRef from, bool loud)
    {
        if (MonsterBrain.Frozen) return;
        heardAt = at;
        heardFrom = from;
        heardTime = Time.time;
        byte s = state;
        if (s == Kill) return;
        if (s == Search)
        {
            After(at, from);
            state = Rush;
            stateT = 0f;
            repathAt = 0f;
            return;
        }
        if (s == Prowl)
        {
            After(at, from);
            state = Hear;
            stateT = 0f;
            Screech();
            return;
        }
        if (quarry == from)
        {
            target = at;
            quarryHeard = Time.time;
        }
        else
        {
            Vector3 pos = transform.position;
            if (Time.time - quarryHeard <= lostAfter)
            {
                float toThem = Flat(target - pos).magnitude;
                float toSplash = Flat(at - pos).magnitude;
                bool nearer = toSplash < toThem * switchShare;
                bool close = loud && toSplash < switchNear;
                if (!nearer && !close) return;
            }
            After(at, from);
        }
        repathAt = Mathf.Min(repathAt, Time.time + 0.12f);
    }

    private void After(Vector3 at, PlayerRef from)
    {
        target = at;
        quarry = from;
        quarryTracked = false;
        quarryHeard = Time.time;
    }

    // Keeps after whoever it's after: while they've something in the water it knows they're there;
    // while their head's over the pool and they were in it lately (stillIn), it goes for where they're
    // headed (their head, led by lead seconds of how fast it's going, at most 2.5 m).
    private bool Following(GillaSplashPool p, out Vector3 at)
    {
        at = target;
        if (p == null || quarry == PlayerRef.None) return false;
        NetworkApe ape = NetworkApe.Find(quarry);
        if (ape == null || ape.head == null) return false;
        Vector3 inWater;
        if (QuarryAt(p, out inWater))
        {
            quarryHeard = Time.time;
        }
        Vector3 head = ape.head.position;
        float dt = Time.deltaTime;
        if (quarryTracked)
        {
            if (dt > 0f)
            {
                Vector3 vel = new Vector3((head.x - quarryWas.x) / dt, 0f, (head.z - quarryWas.z) / dt);
                float k = Mathf.Clamp01(1f - Mathf.Exp(dt * -8f));
                quarryVel = quarryVel + (vel - quarryVel) * k;
            }
        }
        else
        {
            quarryVel = Vector3.zero;
            quarryTracked = true;
        }
        quarryWas = new Vector3(head.x, 0f, head.z);
        if (Time.time - quarryHeard > stillIn) return false;
        if (!p.Over(ape.head.position)) return false;
        at = ape.head.position + Vector3.ClampMagnitude(quarryVel * lead, 2.5f);
        return true;
    }

    // Where whoever it's after has something in the pool's water (under their head, or a hand); false
    // when they've nothing in it.
    private bool QuarryAt(GillaSplashPool p, out Vector3 at)
    {
        at = target;
        if (p == null || quarry == PlayerRef.None) return false;
        NetworkApe ape = NetworkApe.Find(quarry);
        if (ape == null || ape.head == null) return false;
        Vector3[] parts = new Vector3[3];
        int count = 0;
        parts[count++] = ape.head.position + Vector3.down * 0.55f;
        if (ape.leftHand != null) parts[count++] = ape.leftHand.position;
        if (ape.rightHand != null) parts[count++] = ape.rightHand.position;
        for (int i = 0; i < count; i++)
        {
            Vector3 part = parts[i];
            if (GillaSplashPool.At(part) == p && p.In(part, 0.05f))
            {
                at = part;
                return true;
            }
        }
        return false;
    }

    // Turns to face a point across the water: at once (dt >= 1), else smoothly (quicker rushing).
    private void Face(Vector3 at, float dt)
    {
        Vector3 pos = transform.position;
        float dx = at.x - pos.x;
        float dz = at.z - pos.z;
        if (dx * dx + dz * dz < 0.0001f) return;
        float y;
        if (dt >= 1f)
        {
            y = Quaternion.LookRotation(new Vector3(dx, 0f, dz), Vector3.up).eulerAngles.y;
        }
        else
        {
            float cur = transform.eulerAngles.y;
            float wantYaw = Quaternion.LookRotation(new Vector3(dx, 0f, dz), Vector3.up).eulerAngles.y;
            float smooth = state == Rush ? 0.08f : 0.25f;
            y = Mathf.SmoothDamp(cur, cur + Mathf.DeltaAngle(cur, wantYaw), ref yawVel, smooth, 720f, dt);
        }
        transform.rotation = Quaternion.Euler(0f, y, 0f);
    }

    // On its pool's floor.
    private Vector3 Floor(Vector3 p)
    {
        GillaSplashPool pl = Pool;
        float y = p.y;
        if (pl != null)
        {
            y = pl.Surface - pl.Footing;
        }
        return new Vector3(p.x, y, p.z);
    }

    // Swimming after someone: down far enough to keep its mouth under them, at least swimSink, and no
    // nearer the floor than 0.8 m.
    private float Dive(GillaSplashPool p)
    {
        float mouthY = Mouth.y;
        float up = mouthY + sink - transform.position.y;
        float want = up + transform.position.y - target.y + 0.4f;
        if (want < swimSink) return swimSink;
        float most = p.depth - p.Footing + -0.8f;
        return want > most ? most : want;
    }

    private static Vector3 Flat(Vector3 v)
    {
        return new Vector3(v.x, 0f, v.z);
    }

    private void Screech()
    {
        Sfx.Play(hearSounds, Mouth, 1f, 0.72f, 0.82f);
    }

    private void Show(float dt)
    {
        float anim = animSpeed;
        if (MonsterBrain.Frozen && Authority)
        {
            anim = 0f;
        }
        brain.ShowPuppet(anim, pace, look, lookWeight);
        brain.ShowChasing(state == Rush);
        Vector3 pos = transform.position;
        Vector3 last = lastPos;
        lastPos = transform.position;
        float moved = 0f;
        float was = lastSink;
        lastSink = sink;
        if (dt > 0f)
        {
            float dx = pos.x - last.x;
            float dz = pos.z - last.z;
            moved = Mathf.Sqrt(dx * dx + dz * dz) / dt;
        }
        bool deep = Deep;
        if (deep)
        {
            if (state == Kill)
            {
                tilt = 0f;
                tiltVel = 0f;
            }
            else
            {
                // pitches nose-down diving and nose-up coming up
                float sinkVel = dt > 0f ? (sink - was) / dt : 0f;
                float wantTilt = Mathf.Clamp(Mathf.Atan2(sinkVel, Mathf.Max(moved, 2f)) * 57.29578f, -35f, 35f);
                tilt = Mathf.SmoothDamp(tilt, wantTilt, ref tiltVel, 0.3f, 200f, dt);
            }
        }
        else
        {
            tilt = 0f;
            tiltVel = 0f;
        }
        if (model != null)
        {
            Quaternion pitch = Quaternion.AngleAxis(tilt, modelTurn * Vector3.right);
            Vector3 pivot = modelTurn * TiltAbout;
            model.localRotation = pitch * modelTurn;
            model.localPosition = modelRest + Vector3.down * sink + pivot - pitch * pivot;
        }
        // deep under, no wake
        if (deep && sink > SurfaceSink + 0.6f) return;
        if (moved > 0.3f && Time.time >= nextWake)
        {
            GillaSplashPool.Ripple(Mark, Mathf.Clamp01(moved / 12f + 0.2f));
            nextWake = Time.time + (moved > 6f ? 0.09f : 0.6f);
        }
        if (moved > 6f && Time.time >= surgeAt)
        {
            Sfx.Play(surgeSounds, Mouth, 1f, 0.8f, 0.95f);
            surgeAt = Time.time + 0.16f;
        }
    }
}
