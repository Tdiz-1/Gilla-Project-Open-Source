// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored from the shipped build's metadata (GillaWaterBalloon's members; no method bodies survived).
// A water balloon (Gilla_Item_WaterBalloon) from SANDBOX's splash bucket (GillaBalloonBucket): one of its
// colours (the same on everyone's screen, picked from its network id), held and thrown like any item.
// Thrown or dropped hard against something, or swung or thrown into someone, it bursts once for everyone
// (RPC_Burst, looked at first as GillaEgg's break is; Burst for whoever joins after): a pop and a splash,
// its rubber's bits, water flying, a splat up a wall and a puddle on the floor under it. Nobody's hurt or
// pushed. Left lying untouched for `lasts` seconds it goes from the room.
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.Rendering;

public class GillaWaterBalloon : NetworkBehaviour
{
    public GillaItem item;
    [Tooltip("How hard it has to hit something to burst (m/s).")]
    public float breakSpeed = 2.5f;
    [Tooltip("How fast it has to be going to burst on someone (m/s).")]
    public float hitsAt = 1.5f;
    [Tooltip("How long it lies about untouched before it goes (s).")]
    public float lasts = 20f;
    [Tooltip("What's left: its rubber's bits; water on a floor; a splat up a wall.")]
    public GillaEggMess bits;
    [Tooltip("What's left: its rubber's bits; water on a floor; a splat up a wall.")]
    public GillaEggMess puddle;
    [Tooltip("What's left: its rubber's bits; water on a floor; a splat up a wall.")]
    public GillaEggMess splat;
    public AudioClip[] popSounds;
    public AudioClip[] splashSounds;
    [Tooltip("Its rubber: one of these (its bits are the same).")]
    public Material[] colours;

    public static readonly List<GillaWaterBalloon> All = new List<GillaWaterBalloon>();

    private const float BodyDown = 0.62f;     // someone's body: this far down from their head (m)...
    private const float BodyRound = 0.24f;    // ...and this far round
    private const float MonsterRound = 0.65f;
    private const float NotYouFor = 0.5f;     // just let go of, it doesn't burst on you
    private const float BurstReach = 3f;      // burst this near where it is here (m, the network's lag)
    private const float OnSomeone = 2.5f;     // ...on someone this near it
    private const int OnSomething = -2;       // burst on a dummy or a monster: someone with no player number
    private const int Solid = ~0x1704;        // what a puddle lies on: not apes, rigs, mirrors or what's ignored
    private const float Floorish = 0.6f;      // a surface facing this much up is a floor
    private const int Drops = 26;             // water flying out of a burst

    private bool burst;
    private Vector3 lastAt;
    private float letGoAt = -10f;
    private float untouchedSince;
    private int wasHand = -1;
    private int colour = -1;
    private bool leaving;
    private Renderer[] renderers;
    private readonly GillaNetGuard.Holder holder = new GillaNetGuard.Holder();

    // One spray for every balloon's water (made the first time one bursts), and a list to paint bits with.
    private static ParticleSystem spray;
    private static readonly List<Renderer> painting = new List<Renderer>();
    private static readonly Color WaterDeep = new Color(0.45f, 0.7f, 0.95f, 1f);
    private static readonly Color WaterPale = new Color(0.85f, 0.95f, 1f, 1f);

    [Networked]
    private NetworkBool Burst { get; set; }

    public bool Live
    {
        get
        {
            if (Object == null)
            {
                return false;
            }
            if (!Object.Runner)
            {
                return false;
            }
            return Object.Runner.Exists(Object);
        }
    }

    // It's burst (here, or in the room).
    public bool Popped
    {
        get { return burst || (Live && Burst); }
    }

    private void Awake()
    {
        if (item == null)
        {
            item = GetComponent<GillaItem>();
        }
        renderers = GetComponentsInChildren<Renderer>(true);
        lastAt = transform.position;
        untouchedSince = Time.time;
    }

    private void OnEnable()
    {
        All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private void Start()
    {
        // not in a room (Spawned never came): a colour of its own
        if (colour < 0 && colours != null && colours.Length > 0)
        {
            Paint(Random.Range(0, colours.Length));
        }
    }

    public override void Spawned()
    {
        lastAt = transform.position;
        untouchedSince = Time.time;
        if (colours != null && colours.Length > 0)
        {
            // the same colour on everyone's screen with nothing sent: it's from the network id
            Paint((int)(Mix(Object.Id.Raw) % (uint)colours.Length));
        }
        if (Burst)
        {
            // it burst before you came: there's nothing of it to see
            burst = true;
            Hide();
        }
    }

    // Stirs an id's bits, so balloons made one after another aren't the colours in order.
    private static uint Mix(uint x)
    {
        unchecked
        {
            x ^= x >> 16;
            x *= 0x7feb352dU;
            x ^= x >> 15;
            x *= 0x846ca68bU;
            x ^= x >> 16;
        }
        return x;
    }

    private void Paint(int which)
    {
        if (colours == null || which < 0 || which >= colours.Length)
        {
            return;
        }
        colour = which;
        Material m = colours[which];
        if (m == null)
        {
            return;
        }
        if (renderers == null)
        {
            renderers = GetComponentsInChildren<Renderer>(true);
        }
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].sharedMaterial = m;
            }
        }
    }

    private void Update()
    {
        if (Live)
        {
            holder.Watch(Object);
        }
        if (burst)
        {
            // burst here before it was yours: put out of the room once it is
            Finish();
            return;
        }
        if (item == null) return;
        if (item.Hand < 0 && wasHand >= 0)
        {
            letGoAt = Time.time;
        }
        wasHand = item.Hand;
        float dt = Time.deltaTime;
        Vector3 b = transform.position;
        Vector3 a = lastAt;
        Vector3 delta = b - a;
        lastAt = b;
        if (!item.Mine || item.Gone || item.Swallowed)
        {
            // someone else's: how long it's lain about is for them to count (and for you from when it's yours)
            untouchedSince = Time.time;
            leaving = false;
            return;
        }
        if (item.Hand >= 0 || item.Worn || item.InAStash || !item.Still)
        {
            untouchedSince = Time.time;
        }
        else if (lasts < Time.time - untouchedSince)
        {
            Leave();
            return;
        }
        if (dt <= 0f) return;
        float speed = delta.magnitude / dt;
        if (speed < hitsAt) return;
        if (40f < speed) return;   // put somewhere, not thrown
        LooksForSomeone(a, b);
    }

    // Left lying about too long: out of the room (and off this screen).
    private void Leave()
    {
        if (leaving)
        {
            return;
        }
        leaving = true;
        if (item.Net != null && item.Net.Live)
        {
            item.Net.RemoveFromRoom();
            return;
        }
        Destroy(gameObject);
    }

    private void OnCollisionEnter(Collision hit)
    {
        if (burst) return;
        if (item == null) return;
        if (!item.Mine) return;
        if (item.Hand >= 0) return;
        if (hit.contactCount == 0) return;
        if (breakSpeed <= hit.relativeVelocity.magnitude)
        {
            ContactPoint contact = hit.GetContact(0);
            Pop(contact.point, contact.normal, -1, null);
        }
    }

    // Bursts where it is (the bucket's had too many of yours out: GillaBalloonBucket).
    public void Smash()
    {
        if (burst) return;
        Pop(transform.position, Vector3.up, -1, null);
    }

    private void LooksForSomeone(Vector3 a, Vector3 b)
    {
        Vector3 at;
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null) continue;
            if (ape.head == null) continue;
            if (ape == NetworkApe.Local)
            {
                // not on you while you hold it, nor as you throw it
                if (item.Hand >= 0 || Time.time - letGoAt < NotYouFor) continue;
            }
            if (Near(a, b, ape.head.position, BodyDown, BodyRound, out at))
            {
                Pop(at, (at - ape.head.position).normalized, ape.Object.InputAuthority.PlayerId, null);
                return;
            }
        }
        foreach (GillaDummy dummy in GillaDummy.All)
        {
            if (dummy == null) continue;
            if (!dummy.isActiveAndEnabled) continue;
            if (dummy.head == null) continue;
            if (Near(a, b, dummy.head.position, BodyDown, BodyRound, out at))
            {
                Pop(at, (at - dummy.head.position).normalized, -1, dummy);
                return;
            }
        }
        foreach (MonsterBrain brain in MonsterBrain.All)
        {
            if (brain == null) continue;
            if (!brain.isActiveAndEnabled) continue;
            Vector3 middle = brain.Middle;
            if (Near(a, b, middle + Vector3.up * 0.3f, 0.6f, MonsterRound, out at))
            {
                Pop(at, (at - middle).normalized, OnSomething, null);
                return;
            }
        }
    }

    // Whether the way it went this frame (a to b) passed through a body: an upright stick from top down
    // `down`, `round` thick. at: where.
    private static bool Near(Vector3 a, Vector3 b, Vector3 top, float down, float round, out Vector3 at)
    {
        for (int i = 1; i < 4; i++)
        {
            float t = Mathf.Clamp01(i / 3f);
            Vector3 p = Vector3.Lerp(a, b, t);
            float y = Mathf.Clamp(p.y, top.y - down, top.y);
            Vector3 d = new Vector3(p.x - top.x, p.y - y, p.z - top.z);
            if (d.sqrMagnitude < round * round)
            {
                at = p;
                return true;
            }
        }
        at = b;
        return false;
    }

    // Bursts there, for everyone (player: the one it burst on, -1 nobody; dummy: the dummy it burst on).
    private void Pop(Vector3 at, Vector3 normal, int player, GillaDummy dummy)
    {
        if (burst) return;
        if (!Live)
        {
            BurstHere(at, normal, player == -1 && dummy != null ? OnSomething : player);
            return;
        }
        NetworkId id = default;
        if (dummy != null && dummy.Object != null)
        {
            id = dummy.Object.Id;
        }
        RPC_Burst(at, normal, player, id);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Burst(Vector3 at, Vector3 normal, int player, NetworkId dummy, RpcInfo info = default)
    {
        if (!info.IsInvokeLocal && !BurstThere(at, ref player, info.Source))
        {
            return;
        }
        if (player == -1 && dummy.Raw != 0 && Runner != null)
        {
            NetworkObject obj = Runner.FindObject(dummy);
            GillaDummy found = obj != null ? obj.GetComponent<GillaDummy>() : null;
            if (found != null && found.head != null && (found.head.position - at).sqrMagnitude <= OnSomeone * OnSomeone)
            {
                player = OnSomething;
            }
        }
        BurstHere(at, normal, player);
    }

    // A burst from another player's screen is looked at first: it's from whoever has it (with the
    // hand-over's grace), near where it is, not too often; and whoever it's said to have burst on is
    // there (else it's just burst).
    private bool BurstThere(Vector3 at, ref int player, PlayerRef from)
    {
        if (burst || Object == null || !Object.IsValid)
        {
            return false;
        }
        if (from != Object.StateAuthority && !holder.Is(Object, from))
        {
            GillaNetGuard.Ignore(this, "a burst from someone without it", 3);
            return false;
        }
        if (!GillaNetGuard.Spend(from, GillaNetGuard.Kind.Egg, 2f, 4f))
        {
            return false;
        }
        if ((at - transform.position).sqrMagnitude > BurstReach * BurstReach)
        {
            GillaNetGuard.Ignore(this, "a burst far from it", 3);
            return false;
        }
        if (player >= 0)
        {
            NetworkApe ape = null;
            List<NetworkApe> apes = NetworkApe.All;
            for (int i = 0; i < apes.Count; i++)
            {
                NetworkApe a = apes[i];
                if (a != null && a.Object != null && a.Object.InputAuthority.PlayerId == player)
                {
                    ape = a;
                    break;
                }
            }
            if (ape == null || ape.head == null || (ape.head.position - at).sqrMagnitude > OnSomeone * OnSomeone)
            {
                player = -1;   // nobody there: just burst
            }
        }
        else if (player != OnSomething)
        {
            player = -1;
        }
        return true;
    }

    // It bursts here: heard and seen, what's left of it laid about, and (if it's yours) out of the room.
    private void BurstHere(Vector3 at, Vector3 normal, int player)
    {
        if (burst) return;
        burst = true;
        if (normal.sqrMagnitude < 0.0001f)
        {
            normal = Vector3.up;
        }
        Vector3 n = normal.normalized;
        bool onSomeone = player >= 0 || player == OnSomething;
        Sfx.Play(popSounds, at, 0.85f, 0.92f, 1.1f);
        Sfx.Play(splashSounds, at, 0.8f, 0.9f, 1.08f);
        Spray(at, n, onSomeone ? 1.5f : 1f);
        if (bits != null)
        {
            GillaEggMess mess = Instantiate(bits, at + n * 0.04f, Random.rotation);
            Tint(mess);
            mess.Fling(n, 2.4f);
        }
        Lay(at, n, onSomeone);
        Hide();
        if (item == null) return;
        if (item.Hand >= 0)
        {
            GillaHands.Drop(item);
        }
        Collider[] colliders = item.Colliders;
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider c = colliders[i];
            if (c != null)
            {
                c.enabled = false;
            }
        }
        Finish();
    }

    // Burst, it's gone (GillaItemNet takes it out of the room): done by whoever has it.
    private void Finish()
    {
        if (item == null || item.Gone)
        {
            return;
        }
        if (Live)
        {
            if (!Object.HasStateAuthority) return;
            Burst = true;
        }
        item.Recycle();
    }

    // The water: a splat up what it hit (and what runs off that, in a puddle on the floor under it), or a
    // puddle where it burst on a floor, or under whoever it burst on.
    private void Lay(Vector3 at, Vector3 normal, bool onSomeone)
    {
        if (onSomeone)
        {
            Puddle(at, 0.6f);
            return;
        }
        if (normal.y > Floorish)
        {
            Puddle(at + normal * 0.1f, Random.Range(0.85f, 1.15f));
            return;
        }
        if (splat != null)
        {
            Quaternion rot = Quaternion.AngleAxis(Random.Range(-35f, 35f), normal) * Quaternion.FromToRotation(Vector3.up, normal);
            GillaEggMess mess = Instantiate(splat, at + normal * 0.002f, rot);
            Transform t = mess.transform;
            t.localScale = t.localScale * Random.Range(0.9f, 1.2f);
        }
        Puddle(at + normal * 0.05f, 0.7f);
    }

    // A puddle on whatever's under `from` (a little off the floor it burst on; or where it burst, over
    // the floor), that much its size.
    private void Puddle(Vector3 from, float k)
    {
        if (puddle == null) return;
        RaycastHit hit;
        if (!Physics.Raycast(from, Vector3.down, out hit, 3f, Solid, QueryTriggerInteraction.Ignore))
        {
            return;
        }
        Vector3 n = hit.normal;
        Quaternion rot = Quaternion.AngleAxis(Random.Range(0f, 360f), n) * Quaternion.FromToRotation(Vector3.up, n);
        GillaEggMess mess = Instantiate(puddle, hit.point + n * 0.002f, rot);
        Transform t = mess.transform;
        t.localScale = t.localScale * k;
    }

    // Its bits are its colour.
    private void Tint(GillaEggMess mess)
    {
        if (colours == null || colour < 0 || colour >= colours.Length || colours[colour] == null)
        {
            return;
        }
        mess.GetComponentsInChildren(true, painting);
        for (int i = 0; i < painting.Count; i++)
        {
            painting[i].sharedMaterial = colours[colour];
        }
        painting.Clear();
    }

    private void Hide()
    {
        if (renderers == null) return;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].enabled = false;
            }
        }
    }

    // Water flying out of a burst, mostly the way the surface faces (k: how much). Drops of the one spray.
    private static void Spray(Vector3 at, Vector3 n, float k)
    {
        ParticleSystem ps = Sprayer();
        if (ps == null) return;
        int count = Mathf.RoundToInt(Drops * k);
        ParticleSystem.EmitParams drop = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            Vector3 way = (n + Random.insideUnitSphere * 0.9f).normalized;
            float size = Random.Range(0.006f, 0.016f);
            drop.position = at + way * 0.03f;
            drop.velocity = way * (Random.Range(1.2f, 3.4f) * Mathf.Sqrt(k));
            drop.startLifetime = Random.Range(0.35f, 0.8f);
            drop.startSize3D = new Vector3(size, size, size * 2.4f);
            drop.startColor = Color.Lerp(WaterDeep, WaterPale, Random.value);
            ps.Emit(drop, 1);
        }
    }

    // The spray: made once (and again if its scene went), playing always and making nothing itself.
    private static ParticleSystem Sprayer()
    {
        if (spray != null)
        {
            return spray;
        }
        GillaGoreAssets gore = Resources.Load<GillaGoreAssets>("GillaGore");
        Material m = gore != null ? gore.spray : null;
        if (m == null)
        {
            return null;
        }
        GameObject go = new GameObject("BalloonSpray");
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.startSize3D = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1.1f;
        main.maxParticles = 400;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        AnimationCurve shrink = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f));
        sol.size = new ParticleSystem.MinMaxCurve(1f, shrink);
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.alignment = ParticleSystemRenderSpace.Velocity;
        r.mesh = Blood.Drop();
        r.sharedMaterial = m;   // Gilla/GoreSpray takes the drops' colour (as an egg's yolk does: Blood.Yolk)
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.BlendProbes;
        ps.Play();
        spray = ps;
        return spray;
    }
}
