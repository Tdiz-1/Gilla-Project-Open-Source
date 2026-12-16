// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: snowballs. Grip a hand in snow (GillaSnow) to scoop one; keep gripping in the snow to
// pack it bigger (every packSeconds, up to `biggest`); let go with a swing to throw it. Throws are sent to
// everyone (NetworkApe.RPC_Snowball) and each client flies its own copy; what you hold is shown to others
// through NetworkApe.SnowHeld (left size in the low 4 bits, right in the high 4). A hit bursts into a puff,
// leaves a splat that melts (splatSeconds) on what it hit, a white mark that melts on an ape or dummy it hit
// (GillaSplatter.Stuff.Snow, stainSmallest..stainBiggest), and shoves whoever is within reach of the burst
// (reachSmallest..reachBiggest, shoveSmallest..shoveBiggest m/s, falling off with distance). It never hurts.
// Light for Quest: the ball and splat objects are pooled, at most MostFlights in the air and MostSplats down,
// one particle system for every puff, and the sounds go through Sfx (pooled sources).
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
        public NetworkApe by;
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
    public float scoopReach = 0.1f;
    public float shoveSmallest = 1.2f;
    public float shoveBiggest = 5f;
    public float reachSmallest = 0.6f;
    public float reachBiggest = 1.6f;
    public float splatSeconds = 9f;
    public float stainSmallest = 0.15f;
    public float stainBiggest = 0.5f;

    private const float Gravity = 9.81f;
    private const float MostSpeed = 22f;
    private const float FlightSeconds = 6f;
    private const int MostFlights = 24;
    private const int MostSplats = 24;
    private const int MostSpare = 32;
    private const float HeadRadius = 0.16f;
    private const float BodyRadius = 0.24f;
    private const float BodyBelowHead = 0.38f;

    private static GillaSnowballs kit;
    private static Player gt;
    private readonly int[] held = new int[2];
    private readonly Transform[] heldBall = new Transform[2];
    private readonly float[] packing = new float[2];
    private readonly List<Flight> flights = new List<Flight>();
    private readonly List<(Transform t, float born, float scale)> splats = new List<(Transform, float, float)>();
    private readonly Dictionary<NetworkApe, Transform[]> shown = new Dictionary<NetworkApe, Transform[]>();
    private readonly List<NetworkApe> stale = new List<NetworkApe>();
    private readonly Stack<Transform> spareBalls = new Stack<Transform>();
    private readonly Stack<Transform> spareSplats = new Stack<Transform>();
    private ParticleSystem puff;
    private Mesh quad;
    private int worldMask;
    private float ballRadius = 0.05f;   // the ball mesh's own radius (Snowball is about 10 cm across)

    public static byte NetState => kit == null ? (byte)0 : (byte)((Mathf.Clamp(kit.held[0], 0, 15)) | (Mathf.Clamp(kit.held[1], 0, 15) << 4));

    public static bool HeldIn(int h) => kit != null && h >= 0 && h < 2 && kit.held[h] > 0;

    public static bool TryMake(int h, Vector3 at)
    {
        if (kit == null || h < 0 || h > 1 || kit.held[h] > 0 || GillaCocoa.HeldIn(h)) return false;
        if (!GillaSeason.Christmas) return false;   // the snow is the Christmas dressing's
        if (!GillaSnow.Near(at, kit.scoopReach)) return false;
        kit.held[h] = 1;
        kit.packing[h] = 0f;
        kit.Play(kit.makes, at, 0.7f);
        Buzz(h, 0.25f, 0.06f);
        return true;
    }

    public static void Release(int h, Vector3 velocity)
    {
        if (kit == null || h < 0 || h > 1 || kit.held[h] <= 0) return;
        int size = kit.held[h];
        kit.held[h] = 0;
        Transform hand = Hand(h);
        Vector3 from = kit.heldBall[h] != null ? kit.heldBall[h].position : (hand != null ? hand.position : Vector3.zero);
        if (kit.heldBall[h] != null) kit.heldBall[h].gameObject.SetActive(false);
        velocity = Vector3.ClampMagnitude(velocity, MostSpeed);
        NetworkApe me = NetworkApe.Local;
        kit.Launch(from, velocity, size, me);
        if (velocity.sqrMagnitude > 1f) kit.Play(kit.throws, from, 0.6f);
        if (me != null && me.Object != null && me.Object.IsValid) me.RPC_Snowball(from, velocity, (byte)size);
    }

    // Someone else's throw (from NetworkApe.RPC_Snowball).
    public static void ShowThrow(NetworkApe by, Vector3 from, Vector3 velocity, int size)
    {
        if (kit == null) return;
        size = Mathf.Clamp(size, 1, Mathf.Max(1, kit.biggest));
        kit.Launch(from, Vector3.ClampMagnitude(velocity, MostSpeed), size, by);
        if (velocity.sqrMagnitude > 1f) kit.Play(kit.throws, from, 0.5f);
    }

    // What another ape holds (NetworkApe.Render).
    public static void Show(NetworkApe ape, byte state, Transform left, Transform right)
    {
        if (kit == null || ape == null) return;
        int l = state & 15, r = (state >> 4) & 15;
        if (l == 0 && r == 0 && !kit.shown.ContainsKey(ape)) return;
        if (!kit.shown.TryGetValue(ape, out Transform[] balls))
        {
            balls = new Transform[2];
            kit.shown[ape] = balls;
        }
        for (int h = 0; h < 2; h++)
        {
            int size = h == 0 ? l : r;
            Transform hand = h == 0 ? left : right;
            if (size == 0 || hand == null)
            {
                if (balls[h] != null) balls[h].gameObject.SetActive(false);
                continue;
            }
            if (balls[h] == null) balls[h] = kit.Model("Snowball (held by another)");
            balls[h].gameObject.SetActive(true);
            kit.Pose(balls[h], hand, h == 0, Mathf.Min(size, Mathf.Max(1, kit.biggest)));
        }
    }

    public static void Gone(NetworkApe ape)
    {
        if (kit == null || ape == null) return;
        if (kit.shown.TryGetValue(ape, out Transform[] balls))
        {
            for (int i = 0; i < balls.Length; i++) kit.Spare(balls[i]);
            kit.shown.Remove(ape);
        }
    }

    private void OnEnable()
    {
        kit = this;
        worldMask = Physics.DefaultRaycastLayers;
        if (ball != null)
        {
            Vector3 e = ball.bounds.extents;
            float most = Mathf.Max(e.x, Mathf.Max(e.y, e.z));
            if (most > 1e-4f) ballRadius = most;
        }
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
        for (int i = 0; i < flights.Count; i++) if (flights[i].model != null) Destroy(flights[i].model.gameObject);
        flights.Clear();
        for (int i = 0; i < splats.Count; i++) if (splats[i].t != null) Destroy(splats[i].t.gameObject);
        splats.Clear();
        foreach (var kv in shown) foreach (Transform t in kv.Value) if (t != null) Destroy(t.gameObject);
        shown.Clear();
        while (spareBalls.Count > 0) { Transform t = spareBalls.Pop(); if (t != null) Destroy(t.gameObject); }
        while (spareSplats.Count > 0) { Transform t = spareSplats.Pop(); if (t != null) Destroy(t.gameObject); }
        if (quad != null) Destroy(quad);
    }

    // Your own hands (GillaHands takes and lets go: TryMake on a grip in snow, Release as the grip opens);
    // here a ball kept in the snow packs bigger, and what you hold is drawn in your hand.
    private void LateUpdate()
    {
        gt = Player.Instance;
        if (gt == null) return;
        if (gt.bodyCollider != null) worldMask = Physics.DefaultRaycastLayers & ~(1 << gt.bodyCollider.gameObject.layer);
        float dt = Time.deltaTime;
        for (int h = 0; h < 2; h++)
        {
            Transform hand = Hand(h);
            if (hand == null) continue;
            if (held[h] > 0)
            {
                if (held[h] < biggest && GillaSnow.Near(hand.position, scoopReach))
                {
                    packing[h] += dt;
                    if (packing[h] >= packSeconds)
                    {
                        packing[h] = 0f;
                        held[h]++;
                        Play(packs, hand.position, 0.55f);
                        Buzz(h, 0.2f + 0.05f * held[h], 0.05f);
                    }
                }
                if (heldBall[h] == null) heldBall[h] = Model(h == 0 ? "Snowball (left hand)" : "Snowball (right hand)");
                heldBall[h].gameObject.SetActive(true);
                Pose(heldBall[h], hand, h == 0, held[h]);
            }
            else if (heldBall[h] != null && heldBall[h].gameObject.activeSelf)
            {
                heldBall[h].gameObject.SetActive(false);
            }
        }
        // drop what we show for apes that left
        if (shown.Count > 0)
        {
            stale.Clear();
            foreach (var kv in shown) if (kv.Key == null) stale.Add(kv.Key);
            for (int i = 0; i < stale.Count; i++)
            {
                Transform[] balls = shown[stale[i]];
                for (int j = 0; j < balls.Length; j++) Spare(balls[j]);
                shown.Remove(stale[i]);
            }
        }
    }

    private void Pose(Transform b, Transform hand, bool left, int size)
    {
        float r = Radius(size);
        b.SetPositionAndRotation(hand.position + hand.up * -0.02f + hand.forward * (0.03f + r * 0.6f), hand.rotation);
        b.localScale = Vector3.one * Scale(r);
    }

    // The ball's radius in metres: 5 cm scooped (10 cm across), 3.5 cm more for each packing, so the biggest
    // (6) is 45 cm across. (Was 3.5 cm + 1.2 cm a packing, 7 to 19 cm across: the user found that far too small.)
    private static float Radius(int size)
    {
        return 0.05f + 0.035f * Mathf.Max(0, size - 1);
    }

    // The scale that draws the ball mesh at that radius (the mesh isn't a unit sphere).
    private float Scale(float radius)
    {
        return radius / Mathf.Max(1e-4f, ballRadius);
    }

    // 0 for the smallest ball, 1 for the biggest.
    private float Big(int size)
    {
        return biggest <= 1 ? 1f : Mathf.Clamp01((size - 1f) / (biggest - 1f));
    }

    private static Transform Hand(int h)
    {
        Player p = gt != null ? gt : Player.Instance;
        if (p == null) return null;
        return h == 0 ? p.leftHandFollower : p.rightHandFollower;
    }

    private static Transform YourHead()
    {
        Player p = gt != null ? gt : Player.Instance;
        return p != null && p.headCollider != null ? p.headCollider.transform : null;
    }

    private static void Buzz(int h, float amplitude, float seconds)
    {
        InputDevice d = InputDevices.GetDeviceAtXRNode(h == 0 ? XRNode.LeftHand : XRNode.RightHand);
        if (d.isValid) d.SendHapticImpulse(0, Mathf.Clamp01(amplitude), seconds);
    }

    // A ball to draw (from the spares when there are some).
    private Transform Model(string name)
    {
        while (spareBalls.Count > 0)
        {
            Transform t = spareBalls.Pop();
            if (t == null) continue;
            t.name = name;
            t.gameObject.SetActive(true);
            return t;
        }
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = ball;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = snow;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
        return go.transform;
    }

    private void Spare(Transform t)
    {
        if (t == null) return;
        if (spareBalls.Count >= MostSpare)
        {
            Destroy(t.gameObject);
            return;
        }
        t.gameObject.SetActive(false);
        spareBalls.Push(t);
    }

    private void Launch(Vector3 from, Vector3 velocity, int size, NetworkApe by)
    {
        if (flights.Count >= MostFlights)
        {
            Spare(flights[0].model);
            flights.RemoveAt(0);
        }
        var f = new Flight { at = from, velocity = velocity, size = size, t = 0f, by = by };
        f.model = Model("Snowball (flying)");
        f.model.SetPositionAndRotation(from, Random.rotation);
        f.model.localScale = Vector3.one * Scale(Radius(size));
        flights.Add(f);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        for (int i = flights.Count - 1; i >= 0; i--)
        {
            Flight f = flights[i];
            f.t += dt;
            Vector3 v0 = f.velocity;
            f.velocity += Vector3.down * Gravity * dt;
            Vector3 step = (v0 + f.velocity) * 0.5f * dt;
            float len = step.magnitude;
            bool done = f.t > FlightSeconds;
            if (len > 1e-5f && !done)
            {
                Vector3 dir = step / len;
                float r = Radius(f.size);
                float first = len;
                Vector3 point = f.at + step, normal = -dir;
                bool onApe = false;
                bool hitWorld = Physics.SphereCast(f.at, r * 0.8f, dir, out RaycastHit hit, len, worldMask, QueryTriggerInteraction.Ignore);
                if (hitWorld && hit.distance < first)
                {
                    first = hit.distance;
                    point = hit.point;
                    normal = hit.normal;
                }
                NetworkApe struckApe = null;
                // other apes (and you, when someone else threw it)
                for (int a = 0; a < NetworkApe.All.Count; a++)
                {
                    NetworkApe ape = NetworkApe.All[a];
                    if (ape == null || ape == f.by || ape.head == null) continue;
                    Transform ownHead = ape == NetworkApe.Local ? YourHead() : null;
                    Vector3 head = ownHead != null ? ownHead.position : ape.head.position;
                    float was = first;
                    Struck(f.at, dir, len, head, 1f, r, ref first, ref point, ref normal, ref onApe);
                    if (first < was) struckApe = ape;
                }
                GillaDummy dummy = null;
                for (int d = 0; d < GillaDummy.All.Count; d++)
                {
                    GillaDummy gd = GillaDummy.All[d];
                    if (gd == null) continue;
                    float was = first;
                    Ball(f.at, dir, len, gd.transform.position + Vector3.up * 1.1f, 0.35f + r, ref first, ref point, ref normal, ref onApe);
                    if (first < was) { dummy = gd; struckApe = null; }
                }
                if (first < len)
                {
                    bool yours = f.by == NetworkApe.Local;
                    bool onSomeone = onApe && (struckApe != null || dummy != null);
                    Burst(point, normal, f.velocity, f.size, yours, !onSomeone);
                    if (onSomeone) Mark(point, f.size, struckApe, dummy);
                    done = true;
                }
                else
                {
                    f.at += step;
                }
            }
            if (done)
            {
                Spare(f.model);
                flights.RemoveAt(i);
                continue;
            }
            if (f.model != null) f.model.position = f.at;
        }
        // splats melt away
        float now = Time.time;
        for (int i = splats.Count - 1; i >= 0; i--)
        {
            var s = splats[i];
            if (s.t == null) { splats.RemoveAt(i); continue; }
            float age = now - s.born;
            if (age > splatSeconds)
            {
                SpareSplat(s.t);
                splats.RemoveAt(i);
            }
            else if (age > splatSeconds - 1f)
            {
                s.t.localScale = Vector3.one * (s.scale * Mathf.Clamp01(splatSeconds - age));
            }
        }
    }

    // A head (sphere) and body (sphere under it) of an ape.
    private static void Struck(Vector3 a, Vector3 dir, float len, Vector3 head, float size, float r, ref float first, ref Vector3 point, ref Vector3 normal, ref bool onApe)
    {
        float was = first;
        Ball(a, dir, len, head, HeadRadius * size + r, ref first, ref point, ref normal, ref onApe);
        Ball(a, dir, len, head + Vector3.down * BodyBelowHead * size, BodyRadius * size + r, ref first, ref point, ref normal, ref onApe);
        if (first < was) onApe = true;
    }

    private static void Ball(Vector3 a, Vector3 dir, float len, Vector3 c, float radius, ref float first, ref Vector3 point, ref Vector3 normal, ref bool onApe)
    {
        Vector3 m = a - c;
        float b = Vector3.Dot(m, dir);
        float cc = Vector3.Dot(m, m) - radius * radius;
        if (cc > 0f && b > 0f) return;
        float disc = b * b - cc;
        if (disc < 0f) return;
        float t = Mathf.Max(0f, -b - Mathf.Sqrt(disc));
        if (t >= first || t > len) return;
        first = t;
        point = a + dir * t;
        normal = (point - c).normalized;
        onApe = true;
    }

    private void Burst(Vector3 at, Vector3 normal, Vector3 velocity, int size, bool yours, bool leavesSplat)
    {
        Play(bursts, at, Mathf.Lerp(0.45f, 0.9f, Big(size)));
        Puff(at, normal, size);
        if (leavesSplat) Splat(at, normal, size);
        Shove(at, velocity, size, yours);
    }

    // A white mark that melts where it hit an ape or a dummy (GillaSplatter: each client marks its own copy
    // of them, as each flies its own copy of the throw), and a buzz in both hands when it's you.
    private void Mark(Vector3 at, int size, NetworkApe ape, GillaDummy dummy)
    {
        float stain = Mathf.Lerp(stainSmallest, stainBiggest, Big(size));
        if (ape != null && ape.Object != null && ape.Object.IsValid)
        {
            GillaSplatter.Stain(ape.Object.InputAuthority.PlayerId, at, stain, GillaSplatter.Stuff.Snow);
            if (ape == NetworkApe.Local)
            {
                Buzz(0, 0.35f, 0.08f);
                Buzz(1, 0.35f, 0.08f);
            }
        }
        if (dummy != null && dummy.tearing != null)
        {
            GillaSplatter.Stain(dummy.tearing, at, stain, GillaSplatter.Stuff.Snow);
        }
    }

    // Whoever is within reach of the burst is pushed along the ball's way and out from it, harder the bigger
    // the ball and the nearer: you (by someone else's ball; your own never push you) and the dummies (by your
    // own ball only, so one client sends each push).
    private void Shove(Vector3 at, Vector3 velocity, int size, bool yours)
    {
        float big = Big(size);
        float reach = Mathf.Max(0.01f, Mathf.Lerp(reachSmallest, reachBiggest, big));
        float strength = Mathf.Lerp(shoveSmallest, shoveBiggest, big);
        if (strength <= 0f) return;
        if (yours)
        {
            for (int d = 0; d < GillaDummy.All.Count; d++)
            {
                GillaDummy gd = GillaDummy.All[d];
                if (gd == null) continue;
                Vector3 middle = gd.transform.position + Vector3.up * 1.1f;
                float away = Mathf.Max(0f, Vector3.Distance(at, middle) - 0.35f);
                if (away >= reach) continue;
                gd.Shove(Way(velocity, middle - at) * (strength * (1f - away / reach) * 0.5f));
            }
            return;
        }
        if (MonsterPlayer.IsMonster) return;
        Player p = gt != null ? gt : Player.Instance;
        Transform head = YourHead();
        if (p == null || head == null) return;
        Rigidbody rb = p.GetComponent<Rigidbody>();
        if (rb == null) return;
        Vector3 body = head.position + Vector3.down * BodyBelowHead;
        float near = Mathf.Min(Vector3.Distance(at, head.position) - HeadRadius, Vector3.Distance(at, body) - BodyRadius);
        near = Mathf.Max(0f, near);
        if (near >= reach) return;
        float k = strength * (1f - near / reach);
        Vector3 push = Way(velocity, body - at) * k + Vector3.up * (k * 0.15f);
        p.Launch(rb.linearVelocity + push, 0.08f);
    }

    // Level: mostly the way the ball flew, some away from where it burst.
    private static Vector3 Way(Vector3 velocity, Vector3 away)
    {
        velocity.y = 0f;
        away.y = 0f;
        Vector3 w = Vector3.zero;
        if (velocity.sqrMagnitude > 1e-4f) w += velocity.normalized;
        if (away.sqrMagnitude > 1e-4f) w += away.normalized * 0.5f;
        return w.sqrMagnitude > 1e-4f ? w.normalized : Vector3.zero;
    }

    private void Puff(Vector3 at, Vector3 normal, int size)
    {
        if (puff == null) puff = MakePuff();
        if (puff == null) return;
        var ep = new ParticleSystem.EmitParams { applyShapeToPosition = true, position = at + normal * 0.02f };
        int n = 6 + size * 3;
        for (int i = 0; i < n; i++)
        {
            Vector3 v = (normal + Random.insideUnitSphere * 0.8f).normalized * Random.Range(0.6f, 1.8f + 0.3f * size);
            ep.velocity = v;
            ep.startSize = Random.Range(0.015f, 0.03f + 0.006f * size);
            puff.Emit(ep, 1);
        }
    }

    private void Splat(Vector3 at, Vector3 normal, int size)
    {
        if (splat == null) return;
        if (quad == null) quad = Quad();
        if (splats.Count >= MostSplats)
        {
            SpareSplat(splats[0].t);
            splats.RemoveAt(0);
        }
        Transform t = null;
        while (t == null && spareSplats.Count > 0) t = spareSplats.Pop();
        if (t == null)
        {
            var go = new GameObject("Snow splat");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = splat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            t = go.transform;
        }
        float s = Mathf.Lerp(stainSmallest, stainBiggest, Big(size)) * 2f;
        t.SetPositionAndRotation(at + normal * 0.004f, Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
        t.localScale = Vector3.one * s;
        t.gameObject.SetActive(true);
        splats.Add((t, Time.time, s));
    }

    private void SpareSplat(Transform t)
    {
        if (t == null) return;
        if (spareSplats.Count >= MostSplats)
        {
            Destroy(t.gameObject);
            return;
        }
        t.gameObject.SetActive(false);
        spareSplats.Push(t);
    }

    private static Mesh Quad()
    {
        var m = new Mesh { name = "Snow splat quad" };
        m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        m.RecalculateBounds();
        return m;
    }

    private ParticleSystem MakePuff()
    {
        var go = new GameObject("Snow puffs");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
        main.startSpeed = 0f;
        main.gravityModifier = 0.5f;
        main.maxParticles = 160;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = new Color(0.95f, 0.97f, 1f, 1f);
        var em = ps.emission;
        em.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = GillaParticleMaterial.Or(fleck);
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        ps.Play();
        return ps;
    }

    private void Play(AudioClip[] clips, Vector3 at, float volume)
    {
        Sfx.Play(clips, at, volume, 0.92f, 1.08f);
    }
}
