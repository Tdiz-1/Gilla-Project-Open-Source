// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, Cpp2IL ISIL + ARM64).
// A water balloon (Gilla_Item_WaterBalloon) from SANDBOX's splash bucket (GillaBalloonBucket): one of its
// colours (the same on everyone's screen, picked from its network id), held and thrown like any item.
// Thrown or dropped hard against something, swung or thrown into someone (an ape, a dummy, a monster), or
// left lying untouched for `lasts` seconds, it bursts once for everyone (RPC_Burst, looked at first; Burst
// for whoever joins after): a pop and a splash, water drops (Blood.Water), its rubber's bits, a wet stain
// on whoever it burst on (GillaSplatter.Stain, Stuff.Water: their Gilla/ApeWounded stain sheet), and a
// splat up a wall or a puddle on the floor under it (only where the puddle fits). Nobody's hurt or pushed.
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class GillaWaterBalloon : NetworkBehaviour
{
    public GillaItem item;
    [Tooltip("How hard it has to hit something to burst (m/s).")]
    public float breakSpeed = 2.5f;
    [Tooltip("How fast it has to be going to burst on someone (m/s).")]
    public float hitsAt = 1.5f;
    [Tooltip("How long it lies about untouched before it bursts (s).")]
    public float lasts = 20f;
    [Tooltip("How big a wet stain it leaves on whoever it bursts on (m).")]
    public float stain = 0.2f;
    [Tooltip("What's left: its rubber's bits; water on a floor; a splat up a wall.")]
    public GillaEggMess bits;
    [Tooltip("What's left: its rubber's bits; water on a floor; a splat up a wall.")]
    public GillaEggMess puddle;
    [Tooltip("What's left: its rubber's bits; water on a floor; a splat up a wall.")]
    public GillaEggMess splat;
    public AudioClip[] popSounds;
    public AudioClip[] splashSounds;
    [Tooltip("Its rubber: one of these (its bits are the same).")]
    public Material[] colours = new Material[0];

    public static readonly List<GillaWaterBalloon> All = new List<GillaWaterBalloon>();

    private bool burst;
    private Vector3 lastAt;
    private float letGoAt = -10f;
    private float untouchedSince;
    private int wasHand = -1;
    private int colour = -1;
    private static readonly RaycastHit[] downs = new RaycastHit[16];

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

    // It's burst here.
    public bool Popped
    {
        get { return burst; }
    }

    private void Awake()
    {
        if (item == null)
        {
            item = GetComponent<GillaItem>();
        }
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
        if (Live || colour >= 0)
        {
            return;
        }
        if (colours == null || colours.Length < 1)
        {
            return;
        }
        Paint(Random.Range(0, colours.Length));
    }

    public override void Spawned()
    {
        lastAt = transform.position;
        untouchedSince = Time.time;
        uint id = Object.Id.Raw;
        if (colours != null && colours.Length >= 1)
        {
            // the same colour on everyone's screen with nothing sent: it's from the network id
            Paint((int)(Mix(id) % (uint)colours.Length));
        }
        if (Burst)
        {
            // it burst before you came: there's nothing of it to see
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
        colour = which;
        if (which < 0 || colours == null || which >= colours.Length)
        {
            return;
        }
        Material m = colours[which];
        if (m == null)
        {
            return;
        }
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].sharedMaterial = m;
        }
    }

    private void Update()
    {
        if (burst || item == null)
        {
            return;
        }
        if (item.Hand < 0 && wasHand >= 0)
        {
            letGoAt = Time.time;
        }
        if (item.Hand >= 0)
        {
            untouchedSince = Time.time;
        }
        wasHand = item.Hand;
        float dt = Time.deltaTime;
        Vector3 b = transform.position;
        Vector3 a = lastAt;
        Vector3 delta = b - a;
        lastAt = b;
        if (!item.Mine || item.Gone || item.Swallowed)
        {
            return;
        }
        if (dt <= 0f)
        {
            return;
        }
        if (item.Hand < 0 && Time.time - untouchedSince > lasts)
        {
            // left lying about too long: it bursts where it is
            Pop(b, Vector3.up, -1, null);
            return;
        }
        float speed = delta.magnitude / dt;
        if (speed < hitsAt || speed > 40f)
        {
            return;   // too slow, or put somewhere rather than thrown
        }
        LooksForSomeone(a, b);
    }

    private void OnCollisionEnter(Collision hit)
    {
        if (burst || item == null || !item.Mine || item.Hand >= 0)
        {
            return;
        }
        if (hit.contactCount == 0)
        {
            return;
        }
        untouchedSince = Time.time;
        if (hit.relativeVelocity.magnitude < breakSpeed)
        {
            return;
        }
        ContactPoint contact = hit.GetContact(0);
        Pop(contact.point, contact.normal, -1, null);
    }

    // Bursts where it is (the bucket's had too many of yours out: GillaBalloonBucket).
    public void Smash()
    {
        if (burst)
        {
            return;
        }
        Pop(transform.position, Vector3.up, -1, null);
    }

    // The way it went this frame (a to b) through someone: an ape (not you while you hold it or just after
    // you let go), a dummy, or a monster.
    private void LooksForSomeone(Vector3 a, Vector3 b)
    {
        Vector3 at;
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape.head == null)
            {
                continue;
            }
            if (ape == NetworkApe.Local && (item.Hand >= 0 || Time.time - letGoAt < 0.5f))
            {
                continue;
            }
            if (Near(a, b, ape.head.position, 0.62f, 0.24f, out at))
            {
                Pop(at, (at - ape.head.position).normalized, ape.owner, null);
                return;
            }
        }
        foreach (GillaDummy dummy in GillaDummy.All)
        {
            if (dummy == null || !dummy.Alive || dummy.head == null)
            {
                continue;
            }
            if (Near(a, b, dummy.head.position, 0.62f, 0.24f, out at))
            {
                Pop(at, (at - dummy.head.position).normalized, -1, dummy);
                return;
            }
        }
        foreach (MonsterBrain brain in MonsterBrain.All)
        {
            if (brain == null || brain.Dead)
            {
                continue;
            }
            Vector3 middle = brain.Middle;
            if (Near(a, b, middle + Vector3.up * 0.3f, 0.6f, 0.65f, out at))
            {
                Pop(at, (at - middle).normalized, -1, null);
                return;
            }
        }
    }

    // Whether the way it went this frame (a to b) passed through a body: an upright stick from top down
    // `down`, `round` thick (looked at in thirds). at: where (else b).
    private static bool Near(Vector3 a, Vector3 b, Vector3 top, float down, float round, out Vector3 at)
    {
        Vector3 d = b - a;
        float lowest = top.y - down;
        float rr = round * round;
        for (int i = 1; i <= 3; i++)
        {
            float t = Mathf.Clamp01(i / 3f);
            Vector3 p = a + d * t;
            float y = Mathf.Clamp(p.y, lowest, top.y);
            float dx = p.x - top.x;
            float dy = p.y - y;
            float dz = p.z - top.z;
            if (dx * dx + dy * dy + dz * dz < rr)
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
        if (burst)
        {
            return;
        }
        if (!Live)
        {
            BurstHere(at, normal, player, dummy);
            return;
        }
        NetworkId id = default;
        if (dummy != null && dummy.Object != null)
        {
            id = dummy.Object.Id;
        }
        RPC_Burst(at, normal, player, id);
    }

    // A burst from another player's screen is looked at first: at a real place; and whoever (or whichever
    // dummy) it's said to have burst on is within 6 m of it (else it's just burst).
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Burst(Vector3 at, Vector3 normal, int player, NetworkId dummy, RpcInfo info = default)
    {
        GillaDummy found = null;
        if (dummy.Raw != 0 && Runner != null)
        {
            NetworkObject obj = Runner.FindObject(dummy);
            if (obj != null)
            {
                found = obj.GetComponent<GillaDummy>();
            }
        }
        if (!info.IsInvokeLocal)
        {
            if (!float.IsFinite(at.x) || !float.IsFinite(at.y) || !float.IsFinite(at.z)
                || !float.IsFinite(normal.x) || !float.IsFinite(normal.y) || !float.IsFinite(normal.z))
            {
                return;
            }
            if (player >= 0)
            {
                NetworkApe ape = NetworkApe.All.Find(a => a != null && a.owner == player);
                if (ape == null || ape.head == null || (ape.head.position - at).sqrMagnitude > 36f)
                {
                    player = -1;
                }
            }
            if (found != null && (found.head == null || (found.head.position - at).sqrMagnitude > 36f))
            {
                found = null;
            }
        }
        BurstHere(at, normal, player, found);
    }

    // It bursts here: heard and seen, the one it burst on wet, what's left of it laid about, and (if it's
    // yours) out of the room.
    private void BurstHere(Vector3 at, Vector3 normal, int player, GillaDummy dummy)
    {
        if (burst)
        {
            return;
        }
        burst = true;
        if (normal.sqrMagnitude < 0.0001f)
        {
            normal = Vector3.up;
        }
        Vector3 n = normal.normalized;
        Sfx.Play(popSounds, at, 0.75f, 0.92f, 1.1f);
        Sfx.Play(splashSounds, at, 0.85f, 0.92f, 1.08f);
        Blood.Water(at, n);
        Material rubber = colour >= 0 && colours != null && colour < colours.Length ? colours[colour] : null;
        if (bits != null)
        {
            GillaEggMess mess = Instantiate(bits, at + n * 0.04f, Random.rotation);
            if (rubber != null)
            {
                Renderer[] renderers = mess.GetComponentsInChildren<Renderer>();
                for (int i = 0; i < renderers.Length; i++)
                {
                    renderers[i].sharedMaterial = rubber;
                }
            }
            mess.Fling(n, 3.2f);
            MirrorSurface.Loose(mess.gameObject);
        }
        if (player >= 0)
        {
            GillaSplatter.Stain(player, at, stain, GillaSplatter.Stuff.Water);
        }
        if (dummy != null && dummy.tearing != null)
        {
            GillaSplatter.Stain(dummy.tearing, at, stain, GillaSplatter.Stuff.Water);
        }
        Lay(at, n, player >= 0 || dummy != null);
        Hide();
        if (item == null)
        {
            return;
        }
        if (Live && (Object == null || !Object.HasStateAuthority))
        {
            return;   // whoever has it takes it out of the room
        }
        if (Live)
        {
            Burst = true;
        }
        if (item.Hand >= 0)
        {
            GillaHands.Drop(item);
        }
        Collider[] colliders = item.Colliders;
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliders[i].enabled = false;
            }
        }
        item.Recycle();
    }

    // The water: a splat up a wall it hit (not on someone), else a puddle on the floor under where it burst
    // (only where one fits).
    private void Lay(Vector3 at, Vector3 normal, bool onSomeone)
    {
        if (!onSomeone && normal.y <= 0.6f)
        {
            if (splat == null)
            {
                return;
            }
            Quaternion rot = Quaternion.AngleAxis(Random.Range(-35f, 35f), normal) * Quaternion.FromToRotation(Vector3.up, normal);
            GillaEggMess mess = Instantiate(splat, at + normal * 0.002f, rot);
            Transform t = mess.transform;
            t.localScale = t.localScale * Random.Range(0.9f, 1.2f);
            mess.gameObject.layer = 0;
            return;
        }
        if (puddle == null)
        {
            return;
        }
        float size = onSomeone ? 0.7f : Random.Range(0.85f, 1.15f);
        if (!Floor(at + normal * 0.05f, size, out Vector3 on, out Vector3 up, out float fits))
        {
            return;
        }
        Quaternion turn = Quaternion.AngleAxis(Random.Range(0f, 360f), up) * Quaternion.FromToRotation(Vector3.up, up);
        GillaEggMess pool = Instantiate(puddle, on + up * 0.002f, turn);
        Transform p = pool.transform;
        p.localScale = p.localScale * fits;
        pool.gameObject.layer = 0;
    }

    // The floor under `from` (within 4 m; nearest first) a puddle that big (or, failing that, 55% of it)
    // lies flat on: a floor-ish surface of something that stays put.
    private static bool Floor(Vector3 from, float size, out Vector3 on, out Vector3 up, out float fits)
    {
        on = from;
        up = Vector3.up;
        fits = size;
        int n = Physics.RaycastNonAlloc(from, Vector3.down, downs, 4f, ~0x1704, QueryTriggerInteraction.Ignore);
        if (n < 1)
        {
            return false;
        }
        float round = size * 0.2f;
        float last = -1f;
        for (int pass = 0; pass < n; pass++)
        {
            // the next nearest
            int best = -1;
            for (int i = 0; i < n; i++)
            {
                if (downs[i].distance <= last) continue;
                if (best < 0 || downs[i].distance < downs[best].distance) best = i;
            }
            if (best < 0)
            {
                return false;
            }
            RaycastHit hit = downs[best];
            last = hit.distance;
            if (hit.normal.y < 0.6f || Loose(hit.collider))
            {
                continue;
            }
            bool whole = true;
            while (true)
            {
                float k = whole ? 1f : 0.55f;
                if (Holds(hit.point, hit.normal, round * k))
                {
                    on = hit.point;
                    up = hit.normal;
                    fits = k * size;
                    return true;
                }
                if (!whole) break;
                whole = false;
            }
        }
        return false;
    }

    // Whether the floor's there all round: six points `round` out from `on` each find it just under them.
    private static bool Holds(Vector3 on, Vector3 up, float round)
    {
        Vector3 side = Vector3.Cross(up, Vector3.forward);
        if (side.sqrMagnitude < 0.0001f)
        {
            side = Vector3.Cross(up, Vector3.right);
        }
        side = side.normalized;
        Vector3 over = on + up * 0.15f;
        for (int i = 0; i < 6; i++)
        {
            Vector3 way = Quaternion.AngleAxis(i * 60f, up) * side;
            if (!Physics.Raycast(over + way * round, -up, 0.19f, ~0x1704, QueryTriggerInteraction.Ignore))
            {
                return false;
            }
        }
        return true;
    }

    // What moves or is someone (not a floor for a puddle): a rigidbody, an item, a bucket, an ape, a dummy.
    private static bool Loose(Collider c)
    {
        if (c.attachedRigidbody != null) return true;
        if (c.GetComponentInParent<GillaItem>() != null) return true;
        if (c.GetComponentInParent<GillaBalloonBucket>() != null) return true;
        if (c.GetComponentInParent<NetworkApe>() != null) return true;
        return c.GetComponentInParent<GillaDummy>() != null;
    }

    // Where it sits from a hand (in the hand's own turn): its ball resting just off the palm, along `palm`.
    public Vector3 OnPalm(Vector3 palm, Quaternion handTurn)
    {
        SphereCollider ball = GetComponentInChildren<SphereCollider>(true);
        if (ball == null)
        {
            return palm * 0.02f;
        }
        Transform t = ball.transform;
        Vector3 s = t.lossyScale;
        float r = ball.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        Vector3 middle = Quaternion.Inverse(handTurn) * (t.TransformPoint(ball.center) - transform.position);
        return palm * (r + 0.02f) - middle;
    }

    private void Hide()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = false;
        }
    }
}
