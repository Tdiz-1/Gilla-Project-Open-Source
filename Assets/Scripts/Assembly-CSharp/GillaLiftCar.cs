// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The deep mines' lift car: a mesh cage with a plank floor that waits at the bottom landing (GillaElevator,
// in the mother lode's wall) with its front door and the landing's gate up. Walk in and stay Board For
// seconds: the door and gate drop and it carries you up its own tunnel along Path (its parent's space,
// facing Yaw at each point), speeding up and slowing down at Accel within each point's Limit, pausing
// Stop For seconds at its Stops, to the top landing in the dig site's wall, where its side door lifts to
// let you out. There's no way down from the top: once nobody's been in it or at the top landing for Back
// After seconds (sooner when you're near the bottom), it shuts and goes back down empty.
// You ride it like a moving floor: each frame it moves (before GorillaLocomotion.Player's Update) it
// moves your player by the same motion, your body, your hands' last places and your velocity's reference
// with it, so you stand in it, walk about in it and hold on to it without being thrown. Between Hidden
// From and Hidden To (m along its way) you're in its tunnel, where none of the mines can be seen
// (GillaMineZones.Hidden); after that the dig site is got ready (GillaMineZones / GillaCaveSwitch /
// GillaPlaces.Prepare) before its door opens. A light rides with it, its winch hums, it clunks at stops.
// It isn't networked: each player's car is their own. Another player riding up is followed (their ape's
// place along the way), so here too they're seen in the car, not floating up through the rock.
using System.Collections.Generic;
using System.Reflection;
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

    // Sounds made here for its AudioSources that have no clip.
    internal enum Sound
    {
        Motor = 0,
        Clunk = 1,
        Gate = 2
    }

    [Tooltip("Its way up, point by point (its parent's space): from the bottom landing to the top one.")]
    public Vector3[] path = new Vector3[0];
    [Tooltip("Which way it faces at each point (degrees about up, in its parent's space).")]
    public float[] yaw = new float[0];
    [Tooltip("The fastest it goes from each point (m/s; the last one's 0, it stops there).")]
    public float[] limit = new float[0];
    [Tooltip("Points of Path it stops at on the way up (a clunk, Stop For seconds).")]
    public int[] stops = new int[0];
    public float stopFor = 0.6f;
    [Tooltip("How quickly it speeds up and slows down (m/s a second).")]
    public float accel = 2f;
    [Tooltip("Between these (m along its way) it's in its own tunnel: none of the mines is drawn for its rider.")]
    public float hiddenFrom = 8.7f;
    public float hiddenTo = 195.46f;
    public GillaElevator bottom;
    public GillaElevator top;
    [Tooltip("Inside it, in its own space: who's in it.")]
    public Vector3 insideCentre = new Vector3(0f, 1.25f, 0f);
    public Vector3 insideSize = new Vector3(2f, 2.4f, 1.9f);
    [Tooltip("Its door to the bottom landing, and its door to the top one (they lift to open).")]
    public Transform frontDoor;
    public Transform sideDoor;
    public float doorRise = 2f;
    [Tooltip("How long its door takes to open or shut (s).")]
    public float doorTime = 1.4f;
    [Tooltip("The light riding with it: this bright on the move, this standing.")]
    public Light rideLight;
    public float rideBright = 1.2f;
    public float standingBright = 0.45f;
    [Tooltip("Within this far of it (m) it's lit and heard.")]
    public float nearFor = 20f;
    [Tooltip("Its winch's hum (looped while it moves), and its clunk.")]
    public AudioSource motor;
    public AudioSource clunk;
    [Tooltip("How long you're in it at the bottom before its door shuts (s).")]
    public float boardFor = 1.5f;
    [Tooltip("How long it waits at the top with nobody in it or at the landing before it goes back down (s).")]
    public float backAfter = 12f;
    [Tooltip("Within this far of the bottom landing (m), it comes back down a few seconds after it's emptied.")]
    public float nearBottom = 40f;

    // When you last rode it (Time.time).
    public static float RodeAt = -100f;

    // A standing ape's eyes over the floor (m): a head this high over the way is in the car there.
    private const float HeadHigh = 1.45f;
    // How far from the way (m) such a point may be and still be on it.
    private const float OnWayMost = 1.2f;
    private const float Creep = 0.3f;
    private const float ComeBackSoon = 3f;
    private const float LostFor = 3f;
    private const float HoldOpen = 2.5f;
    private const int Chunk = 16;
    private const int Rate = 22050;

    private State state;
    private float s;
    private float v;
    private float L;
    private float shut = 1f;
    private float facingNow;
    private float[] along;
    private float[] fastest;
    private float[] heading;
    private Vector3[] way;
    private float boardedAt = -1f;
    private float openAt = -100f;
    private float holdUntil = -100f;
    private float departedAt = -100f;
    private float arrivedAt = -100f;
    private float pausedUntil = -100f;
    private float lastRider = -100f;
    private float glow;
    private float doorWas = 1f;
    private float riderAt;
    private int doorWay;
    private int litBottom = -1;
    private int litTop = -1;
    private bool near;
    private Vector3 lo;
    private Vector3 hi;
    private static readonly Vector3 Far = new Vector3(0f, -1000000f, 0f);
    private readonly Dictionary<Transform, (Vector3 at, float shown)> doors = new Dictionary<Transform, (Vector3 at, float shown)>();
    private static readonly XRNode[] Hands = { XRNode.LeftHand, XRNode.RightHand };

    private int seg;
    // The fastest it may be going at each point on its way back down.
    private float[] fastestDown;
    // The other player whose ride it follows, and where their head is in it (its own space).
    private NetworkApe followed;
    private Vector3 followOffset;
    // Other players' apes seen in it: where their heads were in it (its own space), and when.
    private readonly Dictionary<NetworkApe, (Vector3 at, float seen)> inside = new Dictionary<NetworkApe, (Vector3 at, float seen)>();
    private readonly List<NetworkApe> stale = new List<NetworkApe>();
    private Vector3[] chunkLo;
    private Vector3[] chunkHi;
    private bool youInNow;
    private bool hid;
    private float nextPrepare;
    private float motorVolume = 0.55f;
    private Rigidbody gtBody;
    private Player gtBodyOf;

    // Player's own "last" places, carried with the car (Player keeps them private).
    private static FieldInfo[] lasts;
    private static bool lastsLooked;
    private static AudioClip[] made;

    // You're in it while it carries you up.
    public static bool Carrying { get; private set; }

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
        get
        {
            switch (state)
            {
                case State.Bottom: return boardedAt >= 0f ? "boarding at the bottom" : "waiting at the bottom";
                case State.Ride: return Time.time < pausedUntil ? "stopped on the way up" : "carrying you up";
                case State.Follow: return "following a rider up";
                case State.Top: return "waiting at the top";
                case State.Back: return "going back down";
            }
            return "";
        }
    }

    private void Awake()
    {
        if (motor != null) motorVolume = motor.volume;
        if (bottom == null || top == null)
        {
            Transform p = transform.parent;
            GillaElevator[] found = p != null ? p.GetComponentsInChildren<GillaElevator>(true) : new GillaElevator[0];
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i].end == GillaElevator.End.Bottom && bottom == null) bottom = found[i];
                if (found[i].end == GillaElevator.End.Top && top == null) top = found[i];
            }
        }
        Measure();
        state = State.Bottom;
        doorWay = 0;
        s = 0f;
        v = 0f;
        glow = standingBright;
        if (way != null) Place(0f);
    }

    private void OnDisable()
    {
        Carrying = false;
        youInNow = false;
        if (hid)
        {
            hid = false;
            GillaMineZones.Hidden = false;
        }
        if (motor != null && motor.isPlaying) motor.Stop();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Carrying = false;
        RodeAt = -100f;
        made = null;
    }

    // Its way in the world, how far along it each point is, which way it faces there, and the fastest it
    // may be going at each (each point within the limits either side of it, 0 at its stops and its end,
    // and slow enough before each of those to stop at them at Accel).
    private void Measure()
    {
        int n = path != null ? path.Length : 0;
        if (n < 2)
        {
            way = null;
            L = 0f;
            return;
        }
        Transform parent = transform.parent;
        float baseYaw = parent != null ? parent.eulerAngles.y : 0f;
        float ownYaw = transform.eulerAngles.y;
        way = new Vector3[n];
        along = new float[n];
        heading = new float[n];
        fastest = new float[n];
        for (int i = 0; i < n; i++)
        {
            way[i] = parent != null ? parent.TransformPoint(path[i]) : path[i];
            heading[i] = yaw != null && i < yaw.Length ? baseYaw + yaw[i] : ownYaw;
            along[i] = i == 0 ? 0f : along[i - 1] + Vector3.Distance(way[i - 1], way[i]);
        }
        L = along[n - 1];
        fastestDown = new float[n];
        for (int i = 0; i < n; i++)
        {
            float here = Lim(i);
            float before = i > 0 ? Lim(i - 1) : here;
            fastest[i] = Mathf.Min(here, before);
            fastestDown[i] = i == n - 1 ? before : fastest[i];
        }
        fastest[n - 1] = 0f;
        // Going back down: slow enough at each point to come to rest at the bottom (and to get down to
        // each slower stretch below it) at Accel.
        float ad = Mathf.Max(accel, 0.1f);
        fastestDown[0] = 0f;
        for (int i = 1; i < n; i++)
        {
            float d = along[i] - along[i - 1];
            fastestDown[i] = Mathf.Min(fastestDown[i], Mathf.Sqrt(fastestDown[i - 1] * fastestDown[i - 1] + 2f * ad * d));
        }
        if (stops != null)
        {
            for (int k = 0; k < stops.Length; k++)
            {
                if (stops[k] > 0 && stops[k] < n) fastest[stops[k]] = 0f;
            }
        }
        float a = Mathf.Max(accel, 0.1f);
        for (int i = n - 2; i >= 0; i--)
        {
            float d = along[i + 1] - along[i];
            fastest[i] = Mathf.Min(fastest[i], Mathf.Sqrt(fastest[i + 1] * fastest[i + 1] + 2f * a * d));
        }
        // Boxes round the way, and round each run of it, to find quickly who's on it.
        Vector3 grow = Vector3.one * (OnWayMost + 0.1f);
        int chunks = (n - 2) / Chunk + 1;
        chunkLo = new Vector3[chunks];
        chunkHi = new Vector3[chunks];
        lo = way[0];
        hi = way[0];
        for (int c = 0; c < chunks; c++)
        {
            int first = c * Chunk;
            int last = Mathf.Min(first + Chunk, n - 1);
            Vector3 cl = way[first];
            Vector3 ch = way[first];
            for (int i = first; i <= last; i++)
            {
                cl = Vector3.Min(cl, way[i]);
                ch = Vector3.Max(ch, way[i]);
            }
            chunkLo[c] = cl - grow;
            chunkHi[c] = ch + grow;
            lo = Vector3.Min(lo, chunkLo[c]);
            hi = Vector3.Max(hi, chunkHi[c]);
        }
        seg = 0;
    }

    private float Lim(int i)
    {
        if (limit == null || i >= limit.Length) return 6f;
        return Mathf.Max(0f, limit[i]);
    }

    private void Update()
    {
        if (way == null) return;
        float now = Time.time;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Player gt = Player.Instance;
        Vector3 head = Far;
        if (gt != null && gt.headCollider != null) head = gt.headCollider.transform.position;
        bool youCan = gt != null && gt.isActiveAndEnabled && !MonsterPlayer.IsMonster && !(KillCam.Local != null && KillCam.Local.Busy);
        // Riding, a little leeway (a lean); otherwise in means in (not just by its shut door).
        bool youIn = youCan && In(head, state == State.Ride ? 0.5f : 0.05f);
        youInNow = youIn;
        bool othersIn = Others();
        near = youIn || (head - transform.position).sqrMagnitude <= nearFor * nearFor;
        switch (state)
        {
            case State.Bottom:
                AtTheBottom(now, dt, youIn, othersIn);
                break;
            case State.Ride:
                Doors(1f, dt);
                Go(1f, now, dt, youIn ? gt : null);
                if (s >= L - 0.001f) Arrive(now, youIn);
                break;
            case State.Follow:
                Follow(now, dt, head, youIn, othersIn);
                break;
            case State.Top:
                AtTheTop(now, dt, head, youIn || othersIn, youIn);
                break;
            case State.Back:
                Back(now, dt);
                break;
        }
        Carrying = state == State.Ride && youIn;
        if (Carrying) RodeAt = now;
        Mines(now);
        Show(dt);
    }

    // Waiting at the bottom with its door open: someone in it a moment shuts it, and off it goes (you in
    // it: up with you; only others: after them, as they go up on their own screens).
    private void AtTheBottom(float now, float dt, bool youIn, bool othersIn)
    {
        doorWay = 0;
        if (!youIn && !othersIn)
        {
            boardedAt = -1f;
            Doors(0f, dt);
            return;
        }
        if (boardedAt < 0f) boardedAt = now;
        if (!youIn)
        {
            // Theirs has left already (theirs shut before this one): go after them now.
            NetworkApe who;
            Vector3 offset;
            float a;
            if (LeftInTheirs(now, out who, out offset, out a))
            {
                Doors(1f, 1000f);
                Depart(now, false);
                followed = who;
                followOffset = offset;
                riderAt = a;
                return;
            }
        }
        bool someoneAt = bottom != null && bottom.SomeoneAt();
        if (now - boardedAt < boardFor || someoneAt)
        {
            Doors(0f, dt);
            return;
        }
        Doors(1f, dt);
        if (shut >= 1f) Depart(now, youIn);
    }

    private void Depart(float now, bool you)
    {
        state = you ? State.Ride : State.Follow;
        departedAt = now;
        v = 0f;
        boardedAt = -1f;
        riderAt = 0f;
        lastRider = now;
        pausedUntil = now + 0.3f;
        // Whom it follows (only others in it): the one in it now, where they stand in it.
        followed = null;
        if (!you)
        {
            foreach (KeyValuePair<NetworkApe, (Vector3 at, float seen)> kv in inside)
            {
                if (kv.Key != null && kv.Value.seen >= now - 0.001f)
                {
                    followed = kv.Key;
                    followOffset = kv.Value.at;
                    break;
                }
            }
        }
        Clunk(0.8f);
        if (you) Buzz(0.25f, 0.15f);
    }

    // Another player's riding up (on their screen): this one keeps up with their ape along the way (where
    // the car would be for their head to be where it was in it), or anyone else's riding it.
    private void Follow(float now, float dt, Vector3 head, bool youIn, bool othersIn)
    {
        doorWay = 0;
        Doors(1f, dt);
        float a = -1f;
        if (followed != null && followed.head != null)
        {
            Vector3 origin = followed.head.position - (transform.TransformPoint(followOffset) - transform.position);
            a = OnWayPoint(origin);
            if (a < s - 3f || a > s + 12f) a = -1f;
        }
        if (a < 0f) a = RiderAlong(s - 3f, s + 12f);
        if (a >= 0f)
        {
            lastRider = now;
            if (a > riderAt) riderAt = a;
        }
        else if (now - lastRider > LostFor)
        {
            // Lost them (they left, or went another way): back down empty.
            state = State.Back;
            departedAt = now;
            v = 0f;
            followed = null;
            return;
        }
        float target = Mathf.Min(riderAt, L);
        if (shut >= 1f && target > s + 0.001f)
        {
            float step = (target - s) * (1f - Mathf.Exp(-8f * dt));
            step = Mathf.Min(step, 16f * dt);
            v = step / dt;
            MoveTo(s + step, youIn ? Player.Instance : null);
        }
        else
        {
            v = 0f;
        }
        if (L - s < 0.3f && riderAt >= L - 0.6f)
        {
            MoveTo(L, youIn ? Player.Instance : null);
            Arrive(now, false);
        }
    }

    // At the top with its side door open, letting its riders out. Nobody in it or at the landing for Back
    // After seconds (Come Back Soon, with you near the bottom): it shuts and goes back down. Nobody's taken
    // down: while anyone's in it, it waits.
    private void AtTheTop(float now, float dt, Vector3 head, bool anyoneIn, bool youIn)
    {
        doorWay = 1;
        bool someoneAt = top != null && top.SomeoneAt();
        if (anyoneIn || someoneAt) lastRider = now;
        float idle = now - lastRider;
        bool goBack = now >= holdUntil && (idle >= backAfter || (idle >= ComeBackSoon && !youIn && NearBottom(head)));
        if (!goBack)
        {
            Doors(0f, dt);
            return;
        }
        Doors(1f, dt);
        if (shut >= 1f)
        {
            state = State.Back;
            departedAt = now;
            v = 0f;
            Clunk(0.6f);
        }
    }

    // Back down to the bottom, empty (if someone did get in at the top, it takes them with it).
    private void Back(float now, float dt)
    {
        doorWay = 1;
        Doors(1f, dt);
        if (shut < 1f) return;
        Go(-1f, now, dt, youInNow ? Player.Instance : null);
        if (s <= 0.001f)
        {
            MoveTo(0f, youInNow ? Player.Instance : null);
            state = State.Bottom;
            arrivedAt = now;
            openAt = now;
            v = 0f;
            boardedAt = -1f;
            doorWay = 0;
            Clunk(0.7f);
        }
    }

    // At the top: its side door opens.
    private void Arrive(float now, bool you)
    {
        state = State.Top;
        s = L;
        v = 0f;
        followed = null;
        arrivedAt = now;
        openAt = now;
        holdUntil = now + HoldOpen;
        lastRider = now;
        doorWay = 1;
        Clunk(1f);
        if (you)
        {
            RodeAt = now;
            Buzz(0.35f, 0.12f);
            Prepare();
        }
    }

    // Along its way (dir +1 up, -1 down), speeding up at Accel to the fastest it may go there (down: within
    // each point's limit, slowing to stop at the bottom), stopping at its stops on the way up.
    private void Go(float dir, float now, float dt, Player rider)
    {
        if (now < pausedUntil)
        {
            v = 0f;
            return;
        }
        float a = Mathf.Max(accel, 0.1f);
        float want = FastestAt(s, dir > 0f ? fastest : fastestDown);
        want = Mathf.Max(want, Creep);
        v = Mathf.Min(want, v + a * dt);
        float to = s + dir * v * dt;
        if (dir > 0f)
        {
            float stopAt = NextStop(s);
            if (stopAt >= 0f && to >= stopAt)
            {
                to = stopAt;
                v = 0f;
                pausedUntil = now + stopFor;
                Clunk(0.55f);
                if (rider != null) Buzz(0.2f, 0.1f);
            }
            to = Mathf.Min(to, L);
        }
        else
        {
            to = Mathf.Max(to, 0f);
        }
        MoveTo(to, rider);
    }

    private void MoveTo(float to, Player rider)
    {
        Vector3 was = transform.position;
        float wasYaw = facingNow;
        s = Mathf.Clamp(to, 0f, L);
        Place(s);
        if (rider != null) Take(rider, was, wasYaw);
        if (near || rider != null) Physics.SyncTransforms();
    }

    // Moves your player with the car (it moved from `was`, facing `wasYaw`): turned with it and carried with
    // it, and with your body and Player's last places (hands, head, your velocity's), so to Player it's as
    // if the floor you're on never moved.
    private void Take(Player gt, Vector3 was, float wasYaw)
    {
        if (gt == null) return;
        Transform root = gt.transform;
        Transform headT = gt.headCollider != null ? gt.headCollider.transform : root;
        float dy = Mathf.DeltaAngle(wasYaw, facingNow);
        if (Mathf.Abs(dy) > 0.0001f) gt.Turn(dy);   // turns you about your head, and your hands' last places
        Vector3 h = headT.position;
        Vector3 to = transform.position + Quaternion.Euler(0f, dy, 0f) * (h - was);
        Vector3 by = to - h;
        if (by.sqrMagnitude < 1e-12f) return;
        root.position += by;
        if (gtBodyOf != gt)
        {
            gtBodyOf = gt;
            gtBody = root.GetComponent<Rigidbody>();
        }
        if (gtBody != null) gtBody.position = root.position;
        CarryLasts(gt, by);
    }

    private static void CarryLasts(Player gt, Vector3 by)
    {
        if (!lastsLooked)
        {
            lastsLooked = true;
            string[] names = { "lastPosition", "lastHeadPosition", "lastLeftHandPosition", "lastRightHandPosition" };
            List<FieldInfo> found = new List<FieldInfo>();
            for (int i = 0; i < names.Length; i++)
            {
                FieldInfo f = typeof(Player).GetField(names[i], BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f != null && f.FieldType == typeof(Vector3)) found.Add(f);
            }
            lasts = found.Count == names.Length ? found.ToArray() : null;
            if (lasts == null) Debug.LogWarning("[GillaLiftCar] Player's last places aren't there to carry: its hands are reset each frame of a ride instead");
        }
        if (lasts == null)
        {
            gt.InitializeValues();
            return;
        }
        for (int i = 0; i < lasts.Length; i++)
        {
            Vector3 p = (Vector3)lasts[i].GetValue(gt);
            lasts[i].SetValue(gt, p + by);
        }
    }

    private void Place(float at)
    {
        float facing;
        Vector3 p = PointAt(at, out facing);
        facingNow = facing;
        transform.SetPositionAndRotation(p, Quaternion.Euler(0f, facing, 0f));
    }

    // The segment of the way (from point i to i + 1) that holds `at`.
    private int Seg(float at)
    {
        int n = along.Length;
        if (at <= 0f) return 0;
        if (at >= L) return n - 2;
        int i = Mathf.Clamp(seg, 0, n - 2);
        if (at < along[i] || at > along[i + 1])
        {
            if (i + 2 < n && at >= along[i + 1] && at <= along[i + 2])
            {
                i++;
            }
            else if (i > 0 && at >= along[i - 1] && at <= along[i])
            {
                i--;
            }
            else
            {
                int a = 0;
                int b = n - 2;
                while (a < b)
                {
                    int mid = (a + b + 1) >> 1;
                    if (along[mid] <= at) a = mid;
                    else b = mid - 1;
                }
                i = a;
            }
        }
        seg = i;
        return i;
    }

    private Vector3 PointAt(float at, out float facing)
    {
        int i = Seg(at);
        float span = along[i + 1] - along[i];
        float t = span > 1e-6f ? Mathf.Clamp01((at - along[i]) / span) : 0f;
        facing = Mathf.LerpAngle(heading[i], heading[i + 1], t);
        return Vector3.LerpUnclamped(way[i], way[i + 1], t);
    }

    private float FastestAt(float at)
    {
        return FastestAt(at, fastest);
    }

    private float FastestAt(float at, float[] profile)
    {
        int i = Seg(at);
        float span = along[i + 1] - along[i];
        float t = span > 1e-6f ? Mathf.Clamp01((at - along[i]) / span) : 0f;
        return Mathf.Lerp(profile[i], profile[i + 1], t);
    }

    // The next stop on the way up past `from` (m along), or -1.
    private float NextStop(float from)
    {
        if (stops == null) return -1f;
        float best = -1f;
        for (int k = 0; k < stops.Length; k++)
        {
            int i = stops[k];
            if (i <= 0 || i >= along.Length) continue;
            float at = along[i];
            if (at > from + 0.001f && (best < 0f || at < best)) best = at;
        }
        return best;
    }

    // A point inside it (Inside Centre / Size in its own space, grown by `grace` m).
    private bool In(Vector3 p, float grace)
    {
        Vector3 local = transform.InverseTransformPoint(p) - insideCentre;
        Vector3 half = insideSize * 0.5f;
        return Mathf.Abs(local.x) <= half.x + grace && Mathf.Abs(local.y) <= half.y + grace && Mathf.Abs(local.z) <= half.z + grace;
    }

    // Anyone else in it (noting where each stands in it).
    private bool Others()
    {
        float now = Time.time;
        bool any = false;
        List<NetworkApe> all = NetworkApe.All;
        for (int i = 0; i < all.Count; i++)
        {
            NetworkApe a = all[i];
            if (a == null || a.head == null || a.IsLocal) continue;
            Vector3 p = a.head.position;
            if (!In(p, 0.1f)) continue;
            any = true;
            inside[a] = (transform.InverseTransformPoint(p), now);
        }
        if (inside.Count > 0)
        {
            stale.Clear();
            foreach (KeyValuePair<NetworkApe, (Vector3 at, float seen)> kv in inside)
            {
                if (kv.Key == null || now - kv.Value.seen > 2f) stale.Add(kv.Key);
            }
            for (int i = 0; i < stale.Count; i++) inside.Remove(stale[i]);
        }
        return any;
    }

    // Someone who was in it a moment ago has gone on along the way, out of its back: their own car's left
    // with them. Who, where they stood in it, and how far along they are.
    private bool LeftInTheirs(float now, out NetworkApe who, out Vector3 offset, out float at)
    {
        who = null;
        offset = Vector3.zero;
        at = -1f;
        foreach (KeyValuePair<NetworkApe, (Vector3 at, float seen)> kv in inside)
        {
            NetworkApe a = kv.Key;
            if (a == null || a.head == null || now - kv.Value.seen > 0.75f) continue;
            Vector3 p = a.head.position;
            if (In(p, 0.1f)) continue;
            Vector3 origin = p - (transform.TransformPoint(kv.Value.at) - transform.position);
            float along = OnWayPoint(origin);
            if (along < 0.3f || along > 12f) continue;
            who = a;
            offset = kv.Value.at;
            at = along;
            return true;
        }
        return false;
    }

    // The furthest along the way (between `from` and `to`, m) that another player's ape is in the car there.
    private float RiderAlong(float from, float to)
    {
        float best = -1f;
        List<NetworkApe> all = NetworkApe.All;
        for (int i = 0; i < all.Count; i++)
        {
            NetworkApe a = all[i];
            if (a == null || a.head == null || a.IsLocal) continue;
            float at = OnWay(a.head.position);
            if (at >= 0f && at >= from && at <= to && at > best) best = at;
        }
        return best;
    }

    // How far along the way (m) a head at p would be riding in the car (its floor HeadHigh under it on the
    // way, within OnWayMost), or -1.
    private float OnWay(Vector3 p)
    {
        return OnWayPoint(p - Vector3.up * HeadHigh);
    }

    // How far along the way (m) the car's own place q is (within OnWayMost of it), or -1.
    private float OnWayPoint(Vector3 q)
    {
        if (q.x < lo.x || q.y < lo.y || q.z < lo.z || q.x > hi.x || q.y > hi.y || q.z > hi.z) return -1f;
        float best = OnWayMost * OnWayMost;
        float bestAt = -1f;
        int n = way.Length;
        for (int c = 0; c < chunkLo.Length; c++)
        {
            Vector3 cl = chunkLo[c];
            Vector3 ch = chunkHi[c];
            if (q.x < cl.x || q.y < cl.y || q.z < cl.z || q.x > ch.x || q.y > ch.y || q.z > ch.z) continue;
            int first = c * Chunk;
            int last = Mathf.Min(first + Chunk, n - 1);
            for (int i = first; i < last; i++)
            {
                Vector3 a = way[i];
                Vector3 ab = way[i + 1] - a;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 1e-8f ? Mathf.Clamp01(Vector3.Dot(q - a, ab) / len2) : 0f;
                float d2 = (a + ab * t - q).sqrMagnitude;
                if (d2 < best)
                {
                    best = d2;
                    bestAt = along[i] + (along[i + 1] - along[i]) * t;
                }
            }
        }
        return bestAt;
    }

    private bool NearBottom(Vector3 head)
    {
        if (bottom == null) return false;
        return (head - bottom.transform.position).sqrMagnitude <= nearBottom * nearBottom;
    }

    // Its door (the one at the landing it's at) toward open (0) or shut (1), and that landing's gate with it.
    private void Doors(float toward, float dt)
    {
        float was = shut;
        shut = Mathf.MoveTowards(shut, toward, dt / Mathf.Max(0.05f, doorTime));
        Transform use = doorWay == 0 ? frontDoor : sideDoor;
        Transform other = doorWay == 0 ? sideDoor : frontDoor;
        Door(use, 1f - shut);
        Door(other, 0f);
        GillaElevator at = doorWay == 0 ? bottom : top;
        GillaElevator away = doorWay == 0 ? top : bottom;
        if (at != null) at.Gate(shut);
        if (away != null && away != at) away.Gate(1f);
        if (was != shut)
        {
            if (shut < was && was >= 1f) openAt = Time.time;
            if (shut >= 1f || shut <= 0f) Clunk(0.3f);
        }
        doorWas = was;
    }

    // Light, hum and the landings' lamps.
    private void Show(float dt)
    {
        bool onTheWay = state == State.Ride || state == State.Back || state == State.Follow;
        bool moving = onTheWay && v > 0.05f && Time.time >= pausedUntil;
        glow = Mathf.MoveTowards(glow, onTheWay ? rideBright : standingBright, dt * 1.5f);
        if (rideLight != null)
        {
            if (rideLight.enabled != near) rideLight.enabled = near;
            if (near) rideLight.intensity = glow;
        }
        if (motor != null)
        {
            if (near && moving && motor.isActiveAndEnabled)
            {
                if (motor.clip == null) motor.clip = Made(Sound.Motor);
                motor.loop = true;
                float k = Mathf.Clamp01(v / 10f);
                motor.pitch = 0.75f + 0.45f * k;
                motor.volume = motorVolume * (0.55f + 0.45f * k);
                if (!motor.isPlaying && motor.clip != null) motor.Play();
            }
            else if (motor.isPlaying)
            {
                motor.Stop();
            }
        }
        Lit(bottom, ref litBottom);
        Lit(top, ref litTop);
    }

    // A landing's lamps: lit as far as the car's come to it, the next one blinking while it comes.
    private void Lit(GillaElevator at, ref int shown)
    {
        if (at == null || at.lamps == null || L <= 0f) return;
        int n = at.lamps.Length;
        float frac = at == top ? s / L : 1f - s / L;
        int lit = Mathf.Clamp(Mathf.FloorToInt(frac * n + 0.001f), 0, n);
        bool coming = at == top ? state == State.Ride || state == State.Follow : state == State.Back;
        if (coming && lit < n && Mathf.Repeat(Time.time, 0.8f) < 0.4f) lit++;
        if (lit == shown) return;
        shown = lit;
        at.Lamps(lit);
    }

    // One of its doors this open (0 shut, 1 up by Door Rise).
    private void Door(Transform d, float open)
    {
        if (d == null) return;
        (Vector3 at, float shown) entry;
        if (!doors.TryGetValue(d, out entry)) entry = (d.localPosition, 0f);
        if (Mathf.Abs(entry.shown - open) < 0.0001f) return;
        Vector3 up = d.parent != null ? d.parent.InverseTransformDirection(transform.up) : Vector3.up;
        d.localPosition = entry.at + up * (doorRise * open);
        doors[d] = (entry.at, open);
    }

    private void Clunk(float volume)
    {
        if (clunk == null || !near || !clunk.isActiveAndEnabled) return;
        AudioClip c = clunk.clip != null ? clunk.clip : Made(Sound.Clunk);
        if (c != null) clunk.PlayOneShot(c, volume);
    }

    private static void Buzz(float strength, float seconds)
    {
        for (int i = 0; i < Hands.Length; i++)
        {
            InputDevice d = InputDevices.GetDeviceAtXRNode(Hands[i]);
            if (d.isValid) d.SendHapticImpulse(0, strength, seconds);
        }
    }

    // Keeps the mines out of sight in its tunnel while it carries you, and the dig site ready as it nears it.
    private void Mines(float now)
    {
        bool hide = Carrying && s > hiddenFrom && s < hiddenTo;
        if (hide != hid)
        {
            hid = hide;
            GillaMineZones.Hidden = hide;
        }
        if (Carrying && now >= nextPrepare)
        {
            nextPrepare = now + 0.25f;
            // The whole way up the cave's kept on for where you'll come out (GillaCaveSwitch would switch
            // it off a little after you'd left its boxes, and all back on at once at the top); past the
            // tunnel, the dig site's drawn and its place switched in.
            GillaCaveSwitch.Prepare(TopDoorway());
            if (s >= hiddenTo) Prepare();
        }
    }

    private Vector3 TopDoorway()
    {
        return top != null ? top.transform.TransformPoint(top.doorwayCentre) : way[way.Length - 1] + Vector3.up * HeadHigh;
    }

    // The dig site, where its door's about to open: switched on and drawn now.
    private void Prepare()
    {
        Vector3 at = TopDoorway();
        GillaMineZones.Prepare(at);
        GillaCaveSwitch.Prepare(at);
        GillaPlaces.Prepare(at);
    }

    // ---- sounds made here, for its sources (and the landings' gates) that have none ------------------
    internal static AudioClip Made(Sound which)
    {
        if (made == null) made = new AudioClip[3];
        int k = (int)which;
        if (made[k] != null) return made[k];
        float[] d;
        switch (which)
        {
            case Sound.Motor: d = MotorHum(); break;
            case Sound.Clunk: d = HeavyClunk(); break;
            default: d = GateRattle(); break;
        }
        AudioClip clip = AudioClip.Create("Lift" + which, d.Length, 1, Rate, false);
        clip.SetData(d, 0);
        made[k] = clip;
        return clip;
    }

    // The winch: a 2 s loop of a mains-ish hum, its harmonics, a gear whine and a slow rattle (every
    // frequency a whole number of cycles in it, so it loops without a seam).
    private static float[] MotorHum()
    {
        int n = Rate * 2;
        float[] d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float w = 2f * Mathf.PI * t;
            float hum = Mathf.Sin(w * 55f) * 0.5f + Mathf.Sin(w * 110f) * 0.3f + Mathf.Sin(w * 165f) * 0.15f;
            float whine = Mathf.Sin(w * 420f + Mathf.Sin(w * 3f) * 2f) * 0.06f;
            float rattle = 0.75f + 0.25f * Mathf.Sin(w * 7f) * Mathf.Sin(w * 11.5f);
            d[i] = (hum * rattle + whine) * 0.6f;
        }
        return d;
    }

    // Steel stopping on steel: a low thud, a short ring and a knock of noise.
    private static float[] HeavyClunk()
    {
        int n = (int)(Rate * 0.7f);
        float[] d = new float[n];
        System.Random rng = new System.Random(5);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float w = 2f * Mathf.PI * t;
            float thud = Mathf.Sin(w * 68f) * Mathf.Exp(-t * 14f);
            float ring = (Mathf.Sin(w * 311f) * 0.5f + Mathf.Sin(w * 523f) * 0.35f + Mathf.Sin(w * 847f) * 0.25f) * Mathf.Exp(-t * 9f) * 0.35f;
            float knock = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 90f) * 0.6f;
            d[i] = Mathf.Clamp((thud + ring + knock) * 0.75f, -1f, 1f);
        }
        return d;
    }

    // A rusty mesh gate sliding in its runners: a rattle of knocks and a low squeal.
    private static float[] GateRattle()
    {
        float length = 1.4f;
        int n = (int)(Rate * length);
        float[] d = new float[n];
        System.Random rng = new System.Random(9);
        float lp = 0f;
        float knock = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float env = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((length - t) / 0.35f);
            float noise = (float)rng.NextDouble() * 2f - 1f;
            lp += (noise - lp) * 0.25f;
            if (rng.NextDouble() < 0.0016) knock = 0.6f + (float)rng.NextDouble() * 0.4f;
            knock *= 0.9985f;
            float metal = Mathf.Sin(2f * Mathf.PI * (1850f + 300f * Mathf.Sin(t * 9f)) * t) * knock * 0.35f;
            float squeal = Mathf.Sin(2f * Mathf.PI * (760f + 90f * Mathf.Sin(t * 2.7f)) * t) * 0.07f;
            d[i] = (lp * (0.25f + knock * 0.6f) + metal + squeal) * env;
        }
        return d;
    }
}
