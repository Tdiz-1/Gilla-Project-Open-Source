// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (Update, Shove, Puff and Splat from the raw ARM64: their ISIL was cut short).
// Christmas update: snowballs. Grip a hand in snow (GillaSnow) to scoop one; keep it in the snow to pack it
// bigger (every packSeconds, up to `biggest`); let go with a swing to throw it. Throws are sent to everyone
// (NetworkApe.RPC_Snowball) and each client flies its own copy; what you hold is shown to others through
// NetworkApe.SnowHeld (left size in the low 4 bits, right in the high 4), with the fingers closed round it
// (ToyHold.Snowball .. SnowballBig). A hit bursts into a puff, leaves a splat that melts (splatSeconds) on
// fixed ground, puts snow on the ape or dummy it hit (GillaSplatter.Stain, Stuff.Snow: the snow layer of
// their Gilla/ApeWounded stain sheet, stainSmallest..stainBiggest), and shoves you when it bursts near you
// (your own balls, or anyone's while punching is on; reachSmallest..reachBiggest, shoveSmallest..shoveBiggest,
// through KillCam.Shoved). No snowballs in a PvP room or as the monster.
using System.Collections.Generic;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.XR;

public class GillaSnowballs : MonoBehaviour
{
    private class Flight
    {
        public Vector3 at;
        public Vector3 velocity;
        public int size;
        public float t;
        public NetworkApe by;      // null: your own throw
        public Transform model;
    }

    public Mesh ball;
    public Material snow;
    public Material splat;
    public Material fleck;
    public AudioClip[] makes = new AudioClip[0];
    public AudioClip[] packs = new AudioClip[0];
    public AudioClip[] throws = new AudioClip[0];
    public AudioClip[] bursts = new AudioClip[0];
    [Range(1f, 15f)] public int biggest = 6;
    public float packSeconds = 0.6f;
    public float scoopReach = 0.16f;
    public float shoveSmallest = 1.2f;
    public float shoveBiggest = 5f;
    public float reachSmallest = 0.4f;
    public float reachBiggest = 1.1f;
    public float splatSeconds = 9f;
    public float stainSmallest = 0.075f;
    public float stainBiggest = 0.17f;

    private static GillaSnowballs kit;
    private static Player gt;
    private readonly int[] held = new int[2];
    private readonly Transform[] heldBall = new Transform[2];
    private readonly float[] packing = new float[2];
    private readonly List<Flight> flights = new List<Flight>();
    private readonly List<(Transform, float, float)> splats = new List<(Transform, float, float)>();
    private readonly Dictionary<NetworkApe, Transform[]> shown = new Dictionary<NetworkApe, Transform[]>();
    private ParticleSystem puff;
    private Mesh quad;
    private int worldMask;
    private static readonly ToyHold[] holds = new ToyHold[16];
    private HandPoser[] posers = new HandPoser[0];

    public static byte NetState
    {
        get
        {
            if (kit == null) return 0;
            return (byte)(kit.held[0] | (kit.held[1] << 4));
        }
    }

    public static bool HeldIn(int h)
    {
        return kit != null && h >= 0 && h <= 1 && kit.held[h] > 0;
    }

    public static bool TryMake(int h, Vector3 at)
    {
        if (kit == null || !kit.isActiveAndEnabled) return false;
        if (MonsterPlayer.IsMonster || GillaPvpVote.InPvpRoom) return false;
        if (h < 0 || h > 1 || kit.held[h] > 0) return false;
        if (!GillaSnow.Near(at, kit.scoopReach)) return false;
        kit.held[h] = 1;
        kit.packing[h] = 0f;
        Sfx.Play(kit.makes, at, 0.5f, 0.92f, 1.08f);
        Buzz(h, 0.35f, 0.06f);
        return true;
    }

    public static void Release(int h, Vector3 velocity)
    {
        if (kit == null || h < 0 || h > 1 || kit.held[h] < 1) return;
        int size = kit.held[h];
        kit.held[h] = 0;
        kit.packing[h] = 0f;
        Transform b = kit.heldBall[h];
        Transform hand = Hand(h);
        Vector3 from;
        if (b != null && b.gameObject.activeSelf) from = b.position;
        else if (hand != null) from = hand.position;
        else from = Vector3.zero;
        if (b != null) b.gameObject.SetActive(false);
        if (hand == null && b == null) return;
        if (velocity.sqrMagnitude > 625f) velocity = velocity / velocity.magnitude * 25f;
        kit.Launch(from, velocity, size, null);
        NetworkApe me = NetworkApe.Local;
        if (me != null && me.Object != null && me.Object.IsValid) me.RPC_Snowball(from, velocity, (byte)size);
    }

    // Someone else's throw (from NetworkApe.RPC_Snowball).
    public static void ShowThrow(NetworkApe by, Vector3 from, Vector3 velocity, int size)
    {
        if (kit == null || !kit.isActiveAndEnabled) return;
        size = Mathf.Clamp(size, 1, kit.biggest);
        kit.Launch(from, velocity, size, by);
    }

    // What another ape holds (NetworkApe.Render), with its fingers closed round it.
    public static void Show(NetworkApe ape, byte state, Transform left, Transform right)
    {
        if (kit == null || ape == null) return;
        kit.shown.TryGetValue(ape, out Transform[] balls);
        if (state == 0)
        {
            if (balls == null) return;
        }
        else if (balls == null)
        {
            balls = new Transform[2];
            kit.shown[ape] = balls;
        }
        int l = state & 15, r = (state >> 4) & 15;
        for (int h = 0; h < 2; h++)
        {
            int size = h == 0 ? l : r;
            Transform hand = h == 0 ? left : right;
            HandPoser fingers = h == 0 ? ape.fingersL : ape.fingersR;
            ToyHold hold = null;
            if (size > 0 && hand != null && hand.gameObject.activeInHierarchy)
            {
                if (balls[h] == null) balls[h] = kit.Model("Snowball_Theirs");
                if (!balls[h].gameObject.activeSelf) balls[h].gameObject.SetActive(true);
                int s = Mathf.Min(size, kit.biggest);
                kit.Pose(balls[h], hand, h == 0, s);
                hold = kit.HoldOf(s);
            }
            else if (balls[h] != null && balls[h].gameObject.activeSelf)
            {
                balls[h].gameObject.SetActive(false);
            }
            // RECOVERY: unsure — the build's hidden branch reaches the same Grip call; no hold (null) assumed there.
            Grip(fingers, hold);
        }
    }

    public static void Gone(NetworkApe ape)
    {
        if (kit == null) return;
        if (!kit.shown.TryGetValue(ape, out Transform[] balls)) return;
        for (int i = 0; i < balls.Length; i++)
        {
            if (balls[i] != null) Destroy(balls[i].gameObject);
        }
        kit.shown.Remove(ape);
    }

    private void OnEnable()
    {
        kit = this;
        worldMask = ~LayerMask.GetMask("PlayerRig", "FirstPerson", "MirrorOnly", "Buttons", "Apes", "Ignore Raycast");
        if (puff == null) puff = MakePuff();
    }

    private void OnDisable()
    {
        if (kit == this) kit = null;
        for (int h = 0; h < 2; h++)
        {
            held[h] = 0;
            if (heldBall[h] != null) heldBall[h].gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        foreach (Flight f in flights)
        {
            if (f.model != null) Destroy(f.model.gameObject);
        }
        foreach ((Transform t, float, float) s in splats)
        {
            if (s.t != null) Destroy(s.t.gameObject);
        }
        foreach (Transform[] balls in shown.Values)
        {
            for (int i = 0; i < balls.Length; i++)
            {
                if (balls[i] != null) Destroy(balls[i].gameObject);
            }
        }
        for (int i = 0; i < heldBall.Length; i++)
        {
            if (heldBall[i] != null) Destroy(heldBall[i].gameObject);
        }
        if (quad != null) Destroy(quad);
    }

    // Your own hands (GillaHands: TryMake on a grip in snow, Release as the grip opens). Here a ball kept in
    // the snow packs bigger, and what you hold is drawn in your hand. In a PvP room or as the monster you hold
    // none; while the kill cam is busy what you hold is dropped.
    private void LateUpdate()
    {
        bool blocked = GillaPvpVote.InPvpRoom || MonsterPlayer.IsMonster;
        bool dying = true;
        if (!blocked) dying = KillCam.Local != null && KillCam.Local.Busy;
        for (int h = 0; h < 2; h++)
        {
            bool has;
            if (held[h] >= 1 && blocked)
            {
                held[h] = 0;
                packing[h] = 0f;
                has = false;
            }
            else
            {
                has = held[h] > 0;
                if (has && dying)
                {
                    Release(h, Vector3.zero);
                    continue;
                }
            }
            Transform b = heldBall[h];
            Transform hand = has ? Hand(h) : null;
            if (hand == null)
            {
                if (b != null && b.gameObject.activeSelf) b.gameObject.SetActive(false);
                continue;
            }
            if (b == null)
            {
                b = Model("Snowball_Held");
                heldBall[h] = b;
            }
            if (!b.gameObject.activeSelf) b.gameObject.SetActive(true);
            Pose(b, hand, h == 0, held[h]);
            Grip(h, HoldOf(held[h]));
            if (held[h] < biggest && GillaSnow.Near(b.position, Radius(held[h])))
            {
                packing[h] += Time.deltaTime;
                if (packing[h] >= packSeconds)
                {
                    held[h]++;
                    packing[h] = 0f;
                    Pose(b, hand, h == 0, held[h]);
                    Sfx.Play(packs, b.position, 0.45f, 0.95f, 1.05f);
                    Buzz(h, 0.25f, 0.08f);
                }
                continue;
            }
            packing[h] = Mathf.Max(0f, packing[h] - Time.deltaTime);
        }
    }

    private void Pose(Transform b, Transform hand, bool left, int size)
    {
        // the Snowball mesh is 10 cm across
        b.localScale = Vector3.one * (Radius(size) * 2f / 0.1f);
        ToyHold hold = HoldOf(size);
        b.SetPositionAndRotation(hold.At(hand, left), hand.rotation);
    }

    // How the fingers close round a ball of this size: from ToyHold.Snowball (smallest) to SnowballBig
    // (biggest); the place goes evenly with the size, the fingers open as 1/radius does. Made once a size.
    public ToyHold HoldOf(int size)
    {
        int i = Mathf.Clamp(size, 1, holds.Length - 1);
        if (holds[i] != null) return holds[i];
        int most = Mathf.Max(biggest, 2);
        float bend = (1f / Radius(1) - 1f / Radius(i)) / (1f / Radius(1) - 1f / Radius(most));
        bend = Mathf.Clamp01(bend);
        float t = biggest < 2 ? 0f : Mathf.Clamp01((i - 1f) / (biggest - 1f));
        holds[i] = ToyHold.Between(ToyHold.Snowball, ToyHold.SnowballBig, t, bend);
        return holds[i];
    }

    // Sets (or, with no hold, clears if it is one of ours) the hold a hand's fingers close round.
    private static void Grip(HandPoser fingers, ToyHold hold)
    {
        if (fingers == null) return;
        if (hold != null)
        {
            fingers.heldHold = hold;
            return;
        }
        if (System.Array.IndexOf(holds, fingers.heldHold) >= 0) fingers.heldHold = null;
    }

    // Your own hand's fingers (the local HandPosers of that hand).
    private void Grip(int h, ToyHold hold)
    {
        if (hold != null && (posers.Length == 0 || System.Array.Exists(posers, p => p == null)))
        {
            posers = System.Array.FindAll(Object.FindObjectsByType<HandPoser>(FindObjectsSortMode.None), p => !p.remote);
        }
        XRNode node = h == 0 ? XRNode.LeftHand : XRNode.RightHand;
        for (int i = 0; i < posers.Length; i++)
        {
            HandPoser p = posers[i];
            if (p != null && p.node == node) Grip(p, hold);
        }
    }

    // The ball's radius in metres: 7.5 cm scooped, 40% more of that for each packing.
    private static float Radius(int size)
    {
        return (1f + (size - 1) * 0.4f) * 0.075f;
    }

    // 0 for the smallest ball, 1 for the biggest.
    private float Big(int size)
    {
        if (biggest < 2) return 0f;
        return Mathf.Clamp01((size - 1f) / (biggest - 1f));
    }

    private static Transform Hand(int h)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null)
        {
            Transform t = h == 0 ? boot.leftHand : boot.rightHand;
            if (t != null) return t;
        }
        if (gt == null)
        {
            gt = Object.FindAnyObjectByType<Player>();
            if (gt == null) return null;
        }
        return h == 0 ? gt.leftHandFollower : gt.rightHandFollower;
    }

    private static Transform YourHead()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.head != null) return boot.head;
        if (Camera.main != null) return Camera.main.transform;
        return null;
    }

    private static void Buzz(int h, float amplitude, float seconds)
    {
        InputDevice d = InputDevices.GetDeviceAtXRNode(h == 0 ? XRNode.LeftHand : XRNode.RightHand);
        d.SendHapticImpulse(0, amplitude, seconds);
    }

    private Transform Model(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = ball;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = snow;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
        return go.transform;
    }

    private void Launch(Vector3 from, Vector3 velocity, int size, NetworkApe by)
    {
        if (flights.Count >= 48)
        {
            Flight oldest = flights[0];
            if (oldest.model != null) Destroy(oldest.model.gameObject);
            flights.RemoveAt(0);
        }
        Flight f = new Flight();
        f.at = from;
        f.velocity = velocity;
        f.size = size;
        f.by = by;
        f.model = Model("Snowball_Flying");
        f.model.position = from;
        f.model.localScale = Vector3.one * (Radius(size) * 2f / 0.1f);
        f.model.rotation = Random.rotation;
        flights.Add(f);
        float speed = velocity.magnitude;
        if (speed > 2f)
        {
            Sfx.Play(throws, from, Mathf.Clamp(speed * 0.04f, 0.12f, 0.4f), 0.95f, 1.1f);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        NetworkApe local = NetworkApe.Local;
        Transform head = YourHead();
        float drag = Mathf.Exp(dt * -0.12f);
        for (int i = flights.Count - 1; i >= 0; i--)
        {
            Flight f = flights[i];
            f.t += dt;
            f.velocity = (f.velocity + Physics.gravity * dt) * drag;
            Vector3 step = f.velocity * dt;
            float len = step.magnitude;
            Vector3 dir = len > 1e-6f ? step / len : Vector3.down;
            float first = float.MaxValue;
            Vector3 point = Vector3.zero;
            Vector3 normal = Vector3.up;
            bool onApe = false;
            float r = Radius(f.size);
            bool fixedGround = false;
            if (len > 1e-6f && Physics.SphereCast(f.at, r * 0.6f, dir, out RaycastHit hit, len, worldMask, QueryTriggerInteraction.Ignore))
            {
                first = hit.distance;
                point = hit.point;
                normal = hit.normal;
                Collider c = hit.collider;
                if (c.attachedRigidbody == null)
                {
                    // a splat only stays on what doesn't move (and not on a convex mesh, usually a prop)
                    MeshCollider mc = hit.collider as MeshCollider;
                    fixedGround = mc == null || !mc.convex;
                }
            }

            // other apes (not the thrower for its first quarter second)
            bool onPlayer = false;
            int player = 0;
            foreach (NetworkApe ape in NetworkApe.All)
            {
                if (ape == null || ape == local) continue;
                if (ape.head == null || !ape.head.gameObject.activeInHierarchy) continue;
                if (ape == f.by && f.t < 0.25f) continue;
                float was = first;
                Struck(f.at, dir, len, ape.head.position, ape.SizeNow, r, ref first, ref point, ref normal, ref onApe);
                if (first < was)
                {
                    player = ape.owner;
                    onPlayer = true;
                }
            }
            // you (not by your own ball for its first quarter second)
            if (head != null && !(f.by == null && f.t < 0.25f))
            {
                float was = first;
                Struck(f.at, dir, len, head.position, local != null ? local.SizeNow : 1f, r, ref first, ref point, ref normal, ref onApe);
                if (first < was)
                {
                    player = local != null ? local.owner : Fusion.PlayerRef.None.PlayerId;
                    onPlayer = true;
                }
            }
            // the dummies
            GillaDummy dummy = null;
            foreach (GillaDummy d in GillaDummy.All)
            {
                if (d == null || !d.Alive) continue;
                if (d.head == null || !d.head.gameObject.activeInHierarchy) continue;
                float was = first;
                Struck(f.at, dir, len, d.head.position, 1f, r, ref first, ref point, ref normal, ref onApe);
                if (first < was)
                {
                    onPlayer = false;
                    dummy = d;
                }
            }

            if (first <= len)
            {
                Burst(point, normal, f.velocity, f.size, f.by == null, fixedGround && !onApe);
                Mark(point, f.size, onPlayer, player, dummy);
                if (f.model != null) Destroy(f.model.gameObject);
                flights.RemoveAt(i);
                continue;
            }
            f.at += step;
            if (f.model != null) f.model.position = f.at;
            if (f.t > 6f)
            {
                if (f.model != null) Destroy(f.model.gameObject);
                flights.RemoveAt(i);
            }
        }

        // splats melt away over their last 1.5 seconds
        for (int i = splats.Count - 1; i >= 0; i--)
        {
            (Transform t, float born, float scale) = splats[i];
            float left = splatSeconds - (Time.time - born);
            if (left <= 0f || t == null)
            {
                if (t != null) Destroy(t.gameObject);
                splats.RemoveAt(i);
            }
            else if (left < 1.5f)
            {
                t.localScale = Vector3.one * (scale * left / 1.5f);
            }
        }
    }

    // An ape's head (sphere) and body (a bigger sphere 42 cm under it), both grown with its size.
    private static void Struck(Vector3 a, Vector3 dir, float len, Vector3 head, float size, float r, ref float first, ref Vector3 point, ref Vector3 normal, ref bool onApe)
    {
        Ball(a, dir, len, head, 0.18f * size + r, ref first, ref point, ref normal, ref onApe);
        Ball(a, dir, len, head - Vector3.up * (0.42f * size), 0.24f * size + r, ref first, ref point, ref normal, ref onApe);
    }

    private static void Ball(Vector3 a, Vector3 dir, float len, Vector3 c, float radius, ref float first, ref Vector3 point, ref Vector3 normal, ref bool onApe)
    {
        Vector3 m = a - c;
        float cc = Vector3.Dot(m, m) - radius * radius;
        float b = Vector3.Dot(m, dir);
        float t = 0f;
        if (cc > 0f)
        {
            if (b > 0f) return;
            float disc = b * b - cc;
            if (disc < 0f) return;
            t = Mathf.Max(0f, -b - Mathf.Sqrt(disc));
        }
        if (t > len || t >= first) return;
        first = t;
        point = a + dir * t;
        Vector3 n = point - c;
        float mag = n.magnitude;
        normal = mag > 1e-5f ? n / mag : -dir;
        onApe = true;
    }

    private void Burst(Vector3 at, Vector3 normal, Vector3 velocity, int size, bool yours, bool leavesSplat)
    {
        Puff(at, normal, size);
        float volume = Mathf.Clamp(size * 0.07f + 0.3f, 0.3f, 0.75f);
        Sfx.Play(bursts, at, volume, 1.08f - size * 0.04f, 1.16f - size * 0.04f);
        if (leavesSplat) Splat(at, normal, size);
        Shove(at, velocity, size, yours);
    }

    // Snow left on the player or dummy it hit: GillaSplatter paints it into the snow layer of their
    // Gilla/ApeWounded stain sheet (each client marks its own copy, as each flies its own copy of the throw).
    private void Mark(Vector3 at, int size, bool onPlayer, int player, GillaDummy dummy)
    {
        float stain = Mathf.Lerp(stainSmallest, stainBiggest, Big(size));
        if (onPlayer)
        {
            GillaSplatter.Stain(player, at, stain, GillaSplatter.Stuff.Snow);
            return;
        }
        if (dummy != null && dummy.tearing != null)
        {
            GillaSplatter.Stain(dummy.tearing, at, stain, GillaSplatter.Stuff.Snow);
        }
    }

    // A burst near your body (the line from your head 1.2 m down) pushes you away from it, partly along the
    // ball's way and a little up: harder the bigger the ball and the nearer, much less as the monster.
    // Your own balls always; other people's only while punching is on.
    private void Shove(Vector3 at, Vector3 velocity, int size, bool yours)
    {
        KillCam kc = KillCam.Local;
        if (kc == null || kc.Busy) return;
        if (!yours && !GillaPlayerPunching.On) return;
        Transform head = YourHead();
        if (head == null) return;
        Vector3 top = head.position;
        Vector3 seg = top + Vector3.up * -1.2f - top;
        float along = Mathf.Clamp01(Vector3.Dot(at - top, seg) / Vector3.Dot(seg, seg));
        Vector3 nearest = top + seg * along;
        float reach = Mathf.Lerp(reachSmallest, reachBiggest, Big(size));
        Vector3 away = nearest - at;
        float dist = away.magnitude;
        if (dist > reach) return;
        Vector3 way = dist > 0.001f ? away / dist : Vector3.up;
        if (velocity.sqrMagnitude > 0.25f)
        {
            way = (way * 0.55f + velocity.normalized * 0.45f).normalized;
        }
        way = (way + Vector3.up * 0.2f).normalized;
        float strength = Mathf.Lerp(shoveSmallest, shoveBiggest, Big(size)) * ((1f - dist / reach) * 0.65f + 0.35f);
        if (MonsterPlayer.IsMonster) strength *= 0.35f;
        kc.Shoved(way * strength);
    }

    private void Puff(Vector3 at, Vector3 normal, int size)
    {
        if (puff == null) return;
        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
        int n = size * 6 + 12;
        ep.startColor = new Color(1f, 1f, 1f, 1f);
        float k = Mathf.Sqrt((size - 1) * 0.4f + 1f);
        Vector3 from = at + normal * 0.03f;
        for (int i = 0; i < n; i++)
        {
            Vector3 dir = (normal + Random.insideUnitSphere * 0.9f).normalized;
            ep.position = from + Random.insideUnitSphere * (k * 0.07f);
            ep.velocity = dir * (Random.Range(0.8f, 2.8f) * k);
            ep.startSize = Random.Range(0.045f, 0.11f) * k;
            ep.startLifetime = Random.Range(0.55f, 1.05f);
            puff.Emit(ep, 1);
        }
    }

    private void Splat(Vector3 at, Vector3 normal, int size)
    {
        if (splat == null) return;
        if (quad == null) quad = Quad();
        GameObject go = new GameObject("SnowSplat");
        go.transform.SetParent(transform, false);
        Quaternion turn = Quaternion.LookRotation(-normal, Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        go.transform.SetPositionAndRotation(at + normal * 0.004f, turn);
        float s = (1f + (size - 1) * 0.45f) * 0.2f * Random.Range(0.85f, 1.15f);
        go.transform.localScale = Vector3.one * s;
        go.AddComponent<MeshFilter>().sharedMesh = quad;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = splat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
        splats.Add((go.transform, Time.time, s));
        if (splats.Count >= 25)
        {
            Transform oldest = splats[0].Item1;
            if (oldest != null) Destroy(oldest.gameObject);
            splats.RemoveAt(0);
        }
    }

    private static Mesh Quad()
    {
        Mesh m = new Mesh();
        m.name = "SnowSplat";
        m.vertices = new Vector3[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        m.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        m.normals = new Vector3[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        // RECOVERY: unsure — the triangle order comes from an array-initialiser blob not read here.
        m.triangles = new int[] { 0, 2, 1, 1, 2, 3 };
        m.RecalculateBounds();
        return m;
    }

    private ParticleSystem MakePuff()
    {
        GameObject go = new GameObject("SnowPuff");
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1.1f;
        main.maxParticles = 800;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = fleck;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }
}
