// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
// A deep mines' lift car: it waits at its bottom landing (GillaElevator) with its door open. Stay in it Board For
// seconds (nobody in the landing's doorway) and its door and the gate drop and it carries you up Path (its parent's
// space, facing Yaw at each point), speeding up and slowing down at Accel within each point's Limit, pausing Stop For
// seconds at its Stops, to the top landing, where its door (the front one if Front At Top, else the side one) opens to
// let you out. It goes back down empty once it's shut with nobody in it or behind the top gate (sooner when you're
// near the bottom landing). Another player riding up is followed (the car goes up with them, so they're seen in it).
// You ride it like a moving floor: each move takes you (GorillaLocomotion.Player.Turn / Carry), loose items and
// limp apes in it along. Between Hidden From and Hidden To (m along its way) GillaMineZones.Hidden is set (the mines
// aren't drawn in its tunnel). Its light, its winch's hum and its clunks are on it; it isn't networked.
// Fallen / Landing: you dropped out of it mid-way (GillaOutOfMap / GillaTeleport put you on its top landing);
// LeftBehind: someone's eyes in its tunnel away from the car (they can't be there on foot).
using System.Collections.Generic;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.XR;

[DefaultExecutionOrder(-50)]
public class GillaLiftCar : MonoBehaviour
{
    private enum State
    {
        Bottom = 0,
        Ride = 1,
        Follow = 2,
        Top = 3,
        Back = 4
    }

    [Tooltip("Its way up, point by point (its parent's space): from the bottom landing to the top one.")]
    public Vector3[] path = new Vector3[0];
    [Tooltip("Which way it faces at each point (degrees about up, in its parent's space).")]
    public float[] yaw = new float[0];
    [Tooltip("The fastest it goes from each point (m/s); 2 where there's none.")]
    public float[] limit = new float[0];
    [Tooltip("Points of Path it stops at on the way (a clunk, Stop For seconds).")]
    public int[] stops = new int[0];
    public float stopFor = 0.6f;
    [Tooltip("How quickly it speeds up (m/s a second; it slows down 2.5 times as quickly).")]
    public float accel = 2f;
    [Tooltip("Between these (m along its way) it's in its own tunnel: none of the mines is drawn for its rider.")]
    public float hiddenFrom = 8.7f;
    public float hiddenTo = 195.46f;
    public GillaElevator bottom;
    public GillaElevator top;
    [Tooltip("Inside it, in its own space: who's in it.")]
    public Vector3 insideCentre = new Vector3(0f, 1.25f, 0f);
    public Vector3 insideSize = new Vector3(2f, 2.4f, 1.9f);
    [Tooltip("Its door to the bottom landing, and its other door (they lift to open).")]
    public Transform frontDoor;
    public Transform sideDoor;
    [Tooltip("The front door opens at the top too (else the side door does).")]
    public bool frontAtTop;
    public float doorRise = 2f;
    [Tooltip("How long its door takes to open or shut (s).")]
    public float doorTime = 1.4f;
    [Tooltip("The light riding with it: this bright on the move, this standing.")]
    public Light rideLight;
    public float rideBright = 1.2f;
    public float standingBright = 0.45f;
    [Tooltip("Within this far of it (m) it's lit while it stands.")]
    public float nearFor = 20f;
    [Tooltip("Its winch's hum (played while it moves), and its clunk.")]
    public AudioSource motor;
    public AudioSource clunk;
    [Tooltip("How long you're in it at the bottom before its door shuts (s).")]
    public float boardFor = 1.5f;
    [Tooltip("How long after it left the bottom it may turn back for you once you're near the bottom landing (s).")]
    public float backAfter = 12f;
    [Tooltip("Within this far of the bottom landing (m) you're near it.")]
    public float nearBottom = 40f;

    // When you last rode it to the top (Time.time).
    public static float RodeAt = -1f;

    private static GillaLiftCar carrier;
    private static GillaLiftCar hider;

    private State state;
    private float s;
    private float v;
    private float L;
    private float shut;
    private float facingNow;
    private float[] along = new float[0];
    private float[] fastest = new float[0];
    private float[] heading = new float[0];
    private Vector3[] way = new Vector3[0];
    private float boardedAt = -1f;
    private float openAt;
    private float holdUntil;
    private float departedAt;
    private float arrivedAt;
    private float pausedUntil = -1f;
    private float lastRider;
    private float glow;
    private float doorWas;
    private float riderAt = -1f;
    private int doorWay;
    private int litBottom = -1;
    private int litTop = -1;
    private bool near;
    private Vector3 lo;
    private Vector3 hi;
    private static readonly Vector3 Far = new Vector3(100000f, 100000f, 100000f);
    private static readonly List<GillaLiftCar> cars = new List<GillaLiftCar>();
    private static GillaLiftCar fellFrom;
    private bool aboard;
    private readonly List<Transform> loose = new List<Transform>();
    private readonly Dictionary<Transform, (Vector3, float)> doors = new Dictionary<Transform, (Vector3, float)>();
    private static readonly XRNode[] Hands = new XRNode[] { XRNode.LeftHand, XRNode.RightHand };

    // When you last arrived at the top in it.
    public float LastRode { get; private set; }

    // You're in it while it carries you.
    public static bool Carrying
    {
        get { return carrier != null; }
    }

    public float Along
    {
        get { return s; }
    }

    public float Length
    {
        get { return L; }
    }

    public bool Riding
    {
        get { return state == State.Ride; }
    }

    public bool AtBottom
    {
        get { return state == State.Bottom; }
    }

    public bool AtTop
    {
        get { return state == State.Top; }
    }

    public float DoorsOpen
    {
        get { return 1f - shut; }
    }

    public string Doing
    {
        get { return state.ToString(); }
    }

    // You fell out of a car on its way (set when you leave it away from the top; GillaTeleport clears it).
    public static bool Fallen { get; set; }

    private void Awake()
    {
        if (!cars.Contains(this))
        {
            cars.Add(this);
        }
        if (fellFrom == null || fellFrom == this)
        {
            Fallen = false;
        }
        Measure();
        s = 0f;
        // RECOVERY: guard added (the build places it unconditionally and would throw on a path under 2 points).
        if (way.Length >= 2)
        {
            Place(0f);
        }
        if (rideLight != null)
        {
            rideLight.enabled = false;
            rideLight.intensity = 0f;
        }
    }

    private void OnDisable()
    {
        if (hider == this)
        {
            hider = null;
            GillaMineZones.Hidden = false;
        }
        if (carrier == this)
        {
            carrier = null;
        }
    }

    private void OnDestroy()
    {
        cars.Remove(this);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        RodeAt = -1f;
        fellFrom = null;
        hider = null;
        carrier = null;
        Fallen = false;
        cars.Clear();
    }

    // Where to put you back after you fell out of a car: in front of its top landing, and which way it faces.
    public static bool Landing(out Vector3 feet, out Vector3 facing)
    {
        feet = Vector3.zero;
        facing = Vector3.zero;
        GillaLiftCar c = fellFrom;
        if (c == null || c.top == null)
        {
            return false;
        }
        facing = c.top.transform.forward;
        feet = c.top.transform.position;
        feet.x += facing.x * 1.4f;
        feet.z += facing.z * 1.4f;
        return true;
    }

    // Eyes in some car's tunnel, away from the car, and seeing nothing but tunnel from there.
    public static bool LeftBehind(Vector3 eyes, int mask)
    {
        for (int i = 0; i < cars.Count; i++)
        {
            GillaLiftCar c = cars[i];
            if (c != null && c.isActiveAndEnabled && c.InTunnelAlone(eyes, mask))
            {
                return true;
            }
        }
        return false;
    }

    private bool InTunnelAlone(Vector3 p, int mask)
    {
        if (way == null || way.Length < 2)
        {
            return false;
        }
        if (p.x < lo.x - 8f || p.y < lo.y - 8f || p.z < lo.z - 8f || p.x > hi.x + 8f || p.y > hi.y + 8f || p.z > hi.z + 8f)
        {
            return false;
        }
        if (In(p, 0f))
        {
            return false;
        }
        if (!In(p, 0.3f))
        {
            float at = OnWay(p);
            if (at >= 0f && Mathf.Abs(at - s) > 0.5f)
            {
                return true;
            }
        }
        return SeesTunnel(p, mask);
    }

    // From p (on the way near its point closest to it), whether there's a clear line to a place a few metres up or
    // down the way (away from the car): then p is out in the tunnel.
    private bool SeesTunnel(Vector3 p, int mask)
    {
        Vector3 lift = Vector3.up * insideCentre.y;
        Vector3 feet = p - lift;
        int best = -1;
        float bestD = 64f;
        for (int i = 0; i < way.Length; i += 2)
        {
            float d = (way[i] - feet).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = i;
            }
        }
        if (best < 0)
        {
            return false;
        }
        bool backfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        try
        {
            for (int k = -3; k != 4; k++)
            {
                float at = along[best] + (k + k);
                if (at < 0f || at > L || Mathf.Abs(at - s) < 1.7f)
                {
                    continue;
                }
                Vector3 target = PointAt(at, out float _) + lift;
                Vector3 side = Vector3.Cross(target - p, Vector3.up);
                if (side.sqrMagnitude > 0.0001f)
                {
                    side = side.normalized;
                }
                else
                {
                    side = Vector3.right;
                }
                Vector3 off = side * 0.06f;
                if (Physics.Linecast(p + off, target + off, mask, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }
                if (!Physics.Linecast(p - off, target - off, mask, QueryTriggerInteraction.Ignore))
                {
                    return true;
                }
            }
            return false;
        }
        finally
        {
            Physics.queriesHitBackfaces = backfaces;
        }
    }

    // Its way in the world, how far along it each point is, which way it faces there, the fastest it may be going
    // at each (within Limit, 0 at its stops and its end, slow enough to stop at them at Accel), and its bounds.
    private void Measure()
    {
        int n = path.Length;
        Transform parent = transform.parent;
        way = new Vector3[n];
        heading = new float[n];
        for (int i = 0; i < n; i++)
        {
            way[i] = parent != null ? parent.TransformPoint(path[i]) : path[i];
            float y = i < yaw.Length ? yaw[i] : 0f;
            heading[i] = y + (parent != null ? parent.eulerAngles.y : 0f);
        }
        along = new float[n];
        fastest = new float[n];
        for (int i = 0; i < n - 1; i++)
        {
            along[i + 1] = along[i] + (way[i] - way[i + 1]).magnitude;
        }
        if (n >= 1)
        {
            L = along[n - 1];
            for (int i = 0; i < n; i++)
            {
                fastest[i] = i < limit.Length ? (limit[i] < 0f ? 0f : limit[i]) : 2f;
            }
            fastest[n - 1] = 0f;
        }
        else
        {
            L = 0f;
        }
        for (int i = 0; i < stops.Length; i++)
        {
            int k = stops[i];
            if (k >= 0 && k < n)
            {
                fastest[k] = 0f;
            }
        }
        for (int i = 1; i < n; i++)
        {
            float can = Mathf.Sqrt(fastest[i - 1] * fastest[i - 1] + (accel + accel) * (along[i] - along[i - 1]));
            if (can < fastest[i])
            {
                fastest[i] = can;
            }
        }
        for (int i = n - 2; i >= 0; i--)
        {
            float can = Mathf.Sqrt(fastest[i + 1] * fastest[i + 1] + (accel + accel) * (along[i + 1] - along[i]));
            if (can < fastest[i])
            {
                fastest[i] = can;
            }
        }
        Vector3 first = n > 0 ? way[0] : transform.position;
        lo = first;
        hi = first;
        for (int i = 0; i < n; i++)
        {
            lo = Vector3.Min(lo, way[i]);
            hi = Vector3.Max(hi, way[i]);
        }
        lo += new Vector3(-2.5f, -2.5f, -2.5f);
        hi += new Vector3(2.5f, 2.5f, 2.5f);
    }

    private void Update()
    {
        if (path.Length < 2)
        {
            return;
        }
        float now = Time.time;
        float dt = Time.deltaTime;
        Player gt = Player.Instance;
        KillCam kc = KillCam.Local;
        bool down = kc != null && kc.Busy && !kc.Knocked;
        Vector3 head;
        bool away;
        if (gt == null || down || gt.headCollider == null)
        {
            head = Far;
            away = true;
        }
        else
        {
            head = gt.headCollider.transform.position;
            away = false;
        }
        bool youIn = In(head, state == State.Ride ? 0.3f : 0f);
        bool othersIn = Others();
        switch (state)
        {
            case State.Bottom:
                AtTheBottom(now, dt, youIn, othersIn);
                break;
            case State.Ride:
                if (youIn)
                {
                    Carry(now, dt, gt);
                }
                else
                {
                    // Out of it on the way: it follows whoever's left in it, else goes back down. Knocked down
                    // and carried off by someone (the kill cam's holder), it follows too.
                    State next = othersIn ? State.Follow : State.Back;
                    if (!othersIn && down)
                    {
                        next = kc.HeldBy != null ? State.Follow : State.Back;
                    }
                    state = next;
                    lastRider = now;
                }
                break;
            case State.Follow:
                if (youIn)
                {
                    state = State.Ride;
                    Carry(now, dt, gt);
                }
                else
                {
                    Follow(now, dt, head, false, othersIn);
                }
                break;
            case State.Top:
                AtTheTop(now, dt, head, youIn || othersIn, youIn);
                break;
            case State.Back:
                if (youIn)
                {
                    state = State.Ride;
                    Carry(now, dt, gt);
                }
                else
                {
                    Back(now, dt);
                }
                break;
        }
        if (state == State.Ride)
        {
            aboard = true;
            Fallen = false;
        }
        else if (aboard && !down)
        {
            // You just left it: away from the top and still near it, you fell out on the way.
            aboard = false;
            bool fell = false;
            if (!away && !youIn && state != State.Top && gt.locomotionEnabledLayers.value != 0)
            {
                fell = (head - transform.position).sqrMagnitude < 25f;
            }
            Fallen = fell;
            if (Fallen)
            {
                fellFrom = this;
            }
        }
        if (state == State.Ride)
        {
            carrier = this;
            if (s > 4.5f && s < L - 4f)
            {
                hider = this;
                GillaMineZones.Hidden = true;
            }
            else if (hider == this)
            {
                hider = null;
                GillaMineZones.Hidden = false;
            }
        }
        else
        {
            if (carrier == this)
            {
                carrier = null;
            }
            if (hider == this)
            {
                hider = null;
                GillaMineZones.Hidden = false;
            }
        }
        near = (head - transform.position).sqrMagnitude < nearFor * nearFor;
        Show(dt);
    }

    // Carrying you up, and arriving.
    private void Carry(float now, float dt, Player gt)
    {
        Go(1f, now, dt, gt);
        if (s >= L)
        {
            Arrive(now, true);
        }
    }

    private void AtTheBottom(float now, float dt, bool youIn, bool othersIn)
    {
        if (!youIn && !othersIn)
        {
            boardedAt = -1f;
            Doors(0f, dt);
            return;
        }
        if (boardedAt < 0f)
        {
            boardedAt = now;
        }
        if (now - boardedAt < boardFor || (bottom != null && bottom.SomeoneAt()))
        {
            Doors(0f, dt);
            return;
        }
        Doors(1f, dt);
        if (shut < 1f)
        {
            return;
        }
        lastRider = now;
        departedAt = now;
        state = youIn ? State.Ride : State.Follow;
        v = 0f;
        Clunk(0.6f);
        if (youIn)
        {
            Buzz(0.6f, 0.15f);
        }
    }

    // Going up with another player in it (riderAt: the furthest along it of others seen on its way).
    private void Follow(float now, float dt, Vector3 head, bool youIn, bool othersIn)
    {
        if (othersIn || riderAt >= 0f)
        {
            lastRider = now;
        }
        else if (now - lastRider > 2f)
        {
            state = State.Back;
            return;
        }
        if (!youIn && NearBottom(head) && s > hiddenFrom && now - departedAt > backAfter)
        {
            state = State.Back;
            return;
        }
        Go(1f, now, dt, null);
        if (!othersIn && riderAt >= 0f)
        {
            float gap = Mathf.Abs(riderAt - s);
            if (gap > 0.5f)
            {
                float to;
                if (s > hiddenFrom && gap > 6f && riderAt < hiddenTo && riderAt > hiddenFrom && s < hiddenTo)
                {
                    // Far behind them in the tunnel, where nobody sees it: straight to them.
                    to = riderAt;
                }
                else
                {
                    float step = dt + dt;
                    float next = gap > step ? s + (riderAt - s < 0f ? -step : step) : riderAt;
                    to = Mathf.Clamp(next, 0f, L);
                }
                MoveTo(to, null);
            }
        }
        if (s >= L)
        {
            Arrive(now, false);
        }
    }

    private void AtTheTop(float now, float dt, Vector3 head, bool anyoneIn, bool youIn)
    {
        if (openAt > now)
        {
            return;
        }
        bool keep = (top != null && top.YouBehind()) || anyoneIn;
        float toward;
        if (keep)
        {
            toward = 0f;
        }
        else if (shut >= 0.999f)
        {
            toward = 1f;
        }
        else if (holdUntil > now)
        {
            toward = 0f;
        }
        else
        {
            toward = top != null && top.SomeoneAt() ? 0f : 1f;
        }
        Doors(toward, dt);
        if (shut >= 1f && !keep)
        {
            state = State.Back;
            return;
        }
        if (youIn)
        {
            return;
        }
        if (NearBottom(head) && now - arrivedAt > 4f)
        {
            state = State.Back;
        }
    }

    private void Back(float now, float dt)
    {
        if (s >= L - 0.002f && top != null && top.YouBehind())
        {
            state = State.Top;
            return;
        }
        if (shut < 1f)
        {
            Doors(1f, dt);
            return;
        }
        if (s > hiddenFrom && s < hiddenTo)
        {
            // Nobody sees it in its tunnel: straight to its foot.
            MoveTo(hiddenFrom, null);
            v = Mathf.Min(v, FastestAt(s));
        }
        Go(-1f, now, dt, null);
        if (s <= 0f)
        {
            state = State.Bottom;
            boardedAt = -1f;
            v = 0f;
            Clunk(0.5f);
        }
    }

    private void Arrive(float now, bool you)
    {
        v = 0f;
        s = L;
        state = State.Top;
        arrivedAt = now;
        openAt = now + 0.4f;
        holdUntil = openAt + doorTime + 2.5f;
        if (you)
        {
            LastRode = now;
            RodeAt = now;
            Buzz(0.5f, 0.12f);
        }
        Clunk(0.5f);
    }

    // One frame's way along it (dir 1 up, -1 down), its speed eased toward the fastest there; a stop pauses it.
    private void Go(float dir, float now, float dt, Player rider)
    {
        if (pausedUntil > now)
        {
            v = 0f;
            return;
        }
        float f = FastestAt(s);
        float a = accel * dt * (v > f ? 2.5f : 1f);
        v = Mathf.MoveTowards(v, f, a);
        float next = Mathf.Clamp(s + Mathf.Max(v, 0.3f) * dir * dt, 0f, L);
        float end = dir <= 0f ? 0f : L;
        float left = dir <= 0f ? next : L - next;
        if (left < 0.002f)
        {
            next = end;
        }
        for (int i = 0; i < stops.Length; i++)
        {
            int k = stops[i];
            if (k < 1 || k >= along.Length - 1)
            {
                continue;
            }
            float at = along[k];
            bool reaches = dir > 0f ? (s < at - 0.0001f && next >= at) : (s > at + 0.0001f && next <= at);
            if (reaches)
            {
                v = 0f;
                pausedUntil = now + stopFor;
                Clunk(0.45f);
                if (rider != null)
                {
                    Buzz(0.45f, 0.12f);
                }
                next = at;
                break;
            }
        }
        if (next != s)
        {
            MoveTo(next, rider);
        }
    }

    // Puts it at `at` along its way, taking its rider and whatever's loose in it along.
    private void MoveTo(float at, Player rider)
    {
        Vector3 was = transform.position;
        float wasYaw = facingNow;
        FindLoose();
        s = at;
        Place(at);
        if (rider != null)
        {
            Take(rider, was, wasYaw);
        }
        TakeLoose(was, wasYaw);
        Physics.SyncTransforms();
    }

    // Your items lying loose in it, and the limp apes in it.
    private void FindLoose()
    {
        loose.Clear();
        foreach (GillaItem item in GillaItem.All)
        {
            if (item == null || !item.Mine || item.Hand >= 0 || item.Worn || item.Swallowed || item.Gone)
            {
                continue;
            }
            if (item.Body == null || item.Body.isKinematic)
            {
                continue;
            }
            if (In(item.transform.position + Vector3.up * 0.1f, 0.02f))
            {
                loose.Add(item.transform);
            }
        }
        foreach (NetworkApe a in NetworkApe.All)
        {
            GillaLimp limp = a == null || a.IsLocal ? null : a.Limp;
            if (limp == null || !limp.IsDown)
            {
                continue;
            }
            if (In(limp.Middle + Vector3.up * 0.1f, 0.02f))
            {
                loose.Add(limp.Root);
            }
        }
    }

    private void TakeLoose(Vector3 was, float wasYaw)
    {
        if (loose.Count == 0)
        {
            return;
        }
        Quaternion turn = Quaternion.Euler(0f, Mathf.DeltaAngle(wasYaw, facingNow), 0f);
        foreach (Transform t in loose)
        {
            Vector3 at = transform.position;
            t.SetPositionAndRotation(at + turn * (t.position - was), turn * t.rotation);
        }
    }

    // Takes you along with it (or, knocked down, your body: KillCam.Carried).
    private void Take(Player gt, Vector3 was, float wasYaw)
    {
        float turn = Mathf.DeltaAngle(wasYaw, facingNow);
        KillCam kc = KillCam.Local;
        if (kc != null && kc.Knocked)
        {
            kc.Carried(was, transform.position, turn);
            return;
        }
        Vector3 head = gt.headCollider.transform.position;
        if (Mathf.Abs(turn) > 1e-5f)
        {
            gt.Turn(turn);
        }
        Vector3 at = transform.position;
        Vector3 to = at + Quaternion.Euler(0f, turn, 0f) * (head - was);
        gt.Carry(to - gt.headCollider.transform.position);
    }

    private void Place(float at)
    {
        Vector3 p = PointAt(at, out facingNow);
        transform.SetPositionAndRotation(p, Quaternion.Euler(0f, facingNow, 0f));
    }

    // The point of its way at or before `at` (binary search of along).
    private int Seg(float at)
    {
        int low = 0;
        int high = along.Length - 1;
        while (high - low > 1)
        {
            int mid = (low + high) >> 1;
            if (along[mid] <= at)
            {
                low = mid;
            }
            else
            {
                high = mid;
            }
        }
        return low;
    }

    private Vector3 PointAt(float at, out float facing)
    {
        int i = Seg(at);
        float span = along[i + 1] - along[i];
        float k = span > 1e-5f ? Mathf.Clamp01((at - along[i]) / span) : 0f;
        facing = heading[i] + k * Mathf.DeltaAngle(heading[i], heading[i + 1]);
        return Vector3.Lerp(way[i], way[i + 1], k);
    }

    private float FastestAt(float at)
    {
        int i = Seg(at);
        float span = along[i + 1] - along[i];
        float k = span > 1e-5f ? Mathf.Clamp01((at - along[i]) / span) : 0f;
        return Mathf.Lerp(fastest[i], fastest[i + 1], k);
    }

    // p inside the car (its own box, grown by grace each way).
    private bool In(Vector3 p, float grace)
    {
        Vector3 local = transform.InverseTransformPoint(p) - insideCentre;
        Vector3 half = insideSize * 0.5f + Vector3.one * grace;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    // Another player's head in it. Following, riderAt is the furthest along its way of those seen on it.
    private bool Others()
    {
        riderAt = -1f;
        State st = state;
        bool any = false;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a == null || a.IsLocal || a.head == null)
            {
                continue;
            }
            Vector3 p = a.head.position;
            any |= In(p, 0f);
            if (st != State.Follow)
            {
                continue;
            }
            if (p.x < lo.x || p.y < lo.y || p.z < lo.z || p.x > hi.x || p.y > hi.y || p.z > hi.z)
            {
                continue;
            }
            float at = OnWay(p);
            if (at > riderAt)
            {
                riderAt = at;
            }
        }
        return any;
    }

    // How far along its way a head at p would be in the car (-1: it wouldn't be in it anywhere near).
    private float OnWay(Vector3 p)
    {
        Vector3 feet = p - Vector3.up * insideCentre.y;
        int n = way.Length;
        int best = -1;
        float bestD = 4f;
        for (int i = 0; i < n; i += 2)
        {
            float d = (way[i] - feet).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = i;
            }
        }
        if (best < 0)
        {
            return -1f;
        }
        float at = along[best];
        int from = Mathf.Max(best, 3) - 3;
        int to = Mathf.Min(best + 3, n - 1);
        float closest = float.MaxValue;
        for (int i = from; i < to; i++)
        {
            Vector3 a = way[i];
            Vector3 ab = way[i + 1] - a;
            float t = Mathf.Clamp01(Vector3.Dot(feet - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            float d = (a + ab * t - feet).sqrMagnitude;
            if (d < closest)
            {
                closest = d;
                at = along[i] + (along[i + 1] - along[i]) * t;
            }
        }
        Vector3 there = PointAt(at, out float facing);
        Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, facing, 0f)) * (p - there) - insideCentre;
        Vector3 half = insideSize * 0.5f + Vector3.one * 0.35f;
        if (Mathf.Abs(local.x) > half.x || Mathf.Abs(local.y) > half.y || Mathf.Abs(local.z) > half.z)
        {
            return -1f;
        }
        return at;
    }

    private bool NearBottom(Vector3 head)
    {
        if (bottom == null)
        {
            return false;
        }
        return (head - bottom.transform.position).sqrMagnitude < nearBottom * nearBottom;
    }

    // Its door toward shut (1) or open (0), at its pace; the landing's gate sound as it starts to move.
    private void Doors(float toward, float dt)
    {
        float step = dt / Mathf.Max(doorTime, 0.1f);
        float was = shut;
        shut = Mathf.MoveTowards(shut, toward, step);
        int dir = shut > was ? 1 : (shut < was ? -1 : 0);
        if (dir != 0 && dir != doorWay)
        {
            GillaElevator at = s <= 0.001f ? bottom : (s >= L - 0.001f ? top : null);
            if (at != null && at.doorSound != null)
            {
                at.doorSound.Play();
            }
        }
        doorWay = dir;
    }

    private void Show(float dt)
    {
        float end = L - 0.001f;
        if (bottom != null)
        {
            bottom.Gate(s > 0.001f ? 1f : shut);
        }
        if (top != null)
        {
            top.Gate(s < end ? 1f : shut);
        }
        float front = 0f;
        if (s <= 0.001f || (s >= end && frontAtTop))
        {
            front = 1f - shut;
        }
        Door(frontDoor, front);
        Door(sideDoor, s >= end && !frontAtTop ? 1f - shut : 0f);
        if (bottom != null && bottom.lamps != null && bottom.lamps.Length != 0)
        {
            Lit(bottom, ref litBottom);
        }
        if (top != null && top.lamps != null && top.lamps.Length != 0)
        {
            Lit(top, ref litTop);
        }

        // Moving (between its ends, shut, not paused at a stop): lit at ride brightness, the winch humming.
        // Standing: lit dimmer while you're near (still full while it holds you at a stop), the winch quiet.
        bool still = true;
        float target = 1f;
        if ((state == State.Ride || state == State.Follow || state == State.Back) && shut >= 1f)
        {
            bool paused = Time.time < pausedUntil;
            if (!paused && s > 0.001f && (s < end || state == State.Back))
            {
                still = false;
            }
        }
        if (still && state != State.Ride)
        {
            target = near ? standingBright / Mathf.Max(rideBright, 0.01f) : 0f;
        }
        glow = Mathf.MoveTowards(glow, target, dt / 0.6f);
        if (rideLight != null)
        {
            bool on = glow > 0.001f;
            if (rideLight.enabled != on)
            {
                rideLight.enabled = on;
            }
            if (on)
            {
                rideLight.intensity = glow * rideBright;
            }
        }
        if (motor != null)
        {
            if (still)
            {
                if (motor.isPlaying)
                {
                    motor.Stop();
                }
            }
            else
            {
                if (!motor.isPlaying)
                {
                    motor.Play();
                }
                motor.pitch = Mathf.Max(v, 0.3f) * 0.035f + 0.85f;
            }
        }
    }

    // A landing's lamps: as many lit as the car is of the way along.
    private void Lit(GillaElevator at, ref int shown)
    {
        int lit = L > 0f ? Mathf.RoundToInt(s / L * at.lamps.Length) : 0;
        if (lit == shown)
        {
            return;
        }
        shown = lit;
        at.Lamps(lit);
    }

    // A door lifted `open` of Door Rise (eased), from where it was first seen (shut).
    private void Door(Transform d, float open)
    {
        if (d == null)
        {
            return;
        }
        if (!doors.TryGetValue(d, out (Vector3, float) e))
        {
            e = (d.localPosition, -1f);
        }
        if (Mathf.Approximately(e.Item2, open))
        {
            return;
        }
        d.localPosition = e.Item1 + Vector3.up * (doorRise * Mathf.SmoothStep(0f, 1f, open));
        doors[d] = (e.Item1, open);
    }

    private void Clunk(float volume)
    {
        if (clunk == null || clunk.clip == null)
        {
            return;
        }
        clunk.PlayOneShot(clunk.clip, volume);
    }

    private static void Buzz(float strength, float seconds)
    {
        for (int i = 0; i < Hands.Length; i++)
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(Hands[i]);
            if (device.isValid)
            {
                device.SendHapticImpulse(0u, strength, seconds);
            }
        }
    }
}
