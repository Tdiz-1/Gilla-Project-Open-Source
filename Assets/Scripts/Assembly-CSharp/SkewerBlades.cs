// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled shipped build (IL2CPP ISIL + ARM64 disassembly of SkewerBlades and its nested
// Pin / Ride / Rider types). Members marked "RECOVERY: kept for project callers" are not in the build; they stay
// as thin wrappers so the project's older callers keep compiling until they are rebuilt too.
//
// SkewerBlades: the SKEWER monster's two arm blades (blade_L / blade_R, each with its bladetip_L / bladetip_R
// child). A blade is scaled along its own bone axis by how far it's drawn: 1 - (1 - drawn)^3 of its length (never
// below 0.002), times Stretch (1.4 when played; 1 on a stand or display). Drawn starts at 0, so the blades are
// collapsed into the hands and can't be seen until the trigger pulls them out (0.6 to send out, below 0.35 to
// pull back in; a blade stuck in someone stays out while it's pinned).
//
// What rides a blade rides a point (SkewerPoint_L/R, a child of the blade bone, so it goes in and out with the
// blade) at a fraction Along it; each blade also has a world copy of that point (SkewerHold_L/R, unscaled) for
// things to hang off. Several things can ride one blade (Rider, one point each). A chop that sticks pins the
// blade to the wound for a moment (Pin): the monster's hand is held so the blade stays in.
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(82)]
public class SkewerBlades : MonoBehaviour
{
    // ---- nested types (as the build has them) -------------------------------------------------------

    // A chop that's stuck: the blade held to a point on a body (a GillaWounds bone, in its body space) or on a
    // plain frame (a dummy's part), till `until`.
    private class Pin
    {
        public GillaWounds w;
        public string bone;
        public Transform frame;
        public Vector3 at;
        public Vector3 axis;
        public Vector3 handAt;
        public Quaternion handTurn;
        public float f;
        public float until;
        public float pinned;
        public bool has;
    }

    // Something riding a blade (a corpse, a dummy, a held player): its own point on the blade.
    private class Rider
    {
        public Object who;
        public Transform point;
        public float along = 0.5f;
        public float thick;
        public int frame = -10;
    }

    // How something on a blade slides along it: pushed down it by the blade going in, then (driven) sliding
    // by its own weight and grip.
    public struct Ride
    {
        public float along;
        public float going;
        public float thick;
        public bool driven;
        public float since;
        public float drivenAt;
        public Vector3 rootWas;
        public bool known;

        // Slid all the way off the tip.
        public bool Off
        {
            get { return driven && along >= 0.9999f; }
        }

        // Still being pushed on by the blade (or only just driven).
        public bool Pushing
        {
            get { return !driven || since - drivenAt < 0.5f; }
        }

        public void Begin(float at, float thickness)
        {
            along = Mathf.Clamp(at, 0.2f, 1f);
            thick = thickness;
            since = 0f;
            going = 0f;
            known = false;
            driven = false;
        }

        public float Step(Vector3 root, Vector3 tip, float length, float dt, float lo = 0.2f, float hi = 1f, bool both = false)
        {
            if (dt <= 0f) return along;
            if (length < 0.001f) return along;
            Vector3 d = tip - root;
            float m = d.magnitude;
            if (m < 0.0001f) return along;
            // how fast the blade's root is coming toward what's on it, along the blade
            float rootSpeed = known ? Vector3.Dot(d / m, root - rootWas) / dt : 0f;
            since += dt;
            rootWas = root;
            known = true;
            float low = Mathf.Clamp(lo, 0.2f, 1f);
            float high = Mathf.Max(low, Mathf.Min(hi, 1f));
            if (driven)
            {
                Slide(ref along, ref going, root, tip, length, dt, thick, low, high);
                return along;
            }
            float k = length / 0.7f;
            float least;
            if (both && (1f - along) * length >= k * 0.14f + thick)
            {
                least = 0f;
            }
            else
            {
                least = k * 1.6f;
            }
            float push = Mathf.Min(Mathf.Max(rootSpeed, least), k * 6f);
            along = Mathf.MoveTowards(along, low, push * dt / length);
            along = Mathf.Min(along, high);
            bool down = along <= low + 0.0001f || since > 0.6f;
            // driven once it's down to the hand (or 0.6 s on), or the blade's stopped pushing it
            driven = down || rootSpeed < k * 0.3f;
            if (!driven) return along;
            going = 0f;
            drivenAt = since;
            return along;
        }
    }

    // ---- serialized -----------------------------------------------------------------------------------

    [Header("Blades")]
    [Tooltip("Seconds from in to all the way out, the trigger pulled.")]
    public float outSeconds = 0.13f;
    [Tooltip("Seconds from out to all the way back in, the trigger let go.")]
    public float inSeconds = 0.2f;
    [Tooltip("All the way out, each blade's this many times its length (played only; 1 on a stand).")]
    public float stretch = 1.4f;
    [Tooltip("On show (a display): out and in by itself, over and over.")]
    public bool demo;
    [Tooltip("On a stand: both blades out, and kept out.")]
    public bool keepOut;

    [Header("Sounds")]
    public AudioClip[] outSounds;
    public AudioClip[] inSounds;
    public float soundVolume = 0.7f;
    [Tooltip("A blade going into someone.")]
    public AudioClip[] stabSounds;
    public float stabVolume = 0.9f;
    [Tooltip("Someone coming off a blade.")]
    public AudioClip[] pullSounds;
    public float pullVolume = 0.85f;
    [Tooltip("A blade chopped across someone (none: the stab sounds, lower).")]
    public AudioClip[] chopSounds;
    public float chopVolume = 1f;
    [Tooltip("A chop that's reached bone.")]
    public AudioClip[] boneSounds;
    public float boneVolume = 0.9f;

    [Header("The blades' flats (blade bone space)")]
    public Vector3 wideL = new Vector3(-0.684f, 0f, -0.729f);
    public Vector3 wideR = new Vector3(0.668f, 0f, -0.744f);

    // Tests: each blade's trigger, 0 to 1 (below 0: the real one).
    public static readonly float[] TestTrigger = { -1f, -1f };

    // ---- state (build field order) --------------------------------------------------------------------

    private readonly Transform[] blade = new Transform[2];
    private readonly Transform[] tip = new Transform[2];
    private readonly Transform[] point = new Transform[2];
    private readonly Transform[] proxy = new Transform[2];
    private readonly Vector3[] axis = new Vector3[2];
    private readonly float[] restLength = new float[2];
    private readonly int[] scaleAxis = { -1, -1 };
    private readonly float[] drawn = new float[2];
    private readonly float[] along = new float[2];
    private readonly float[] outAt = { -10f, -10f };
    private readonly bool[] wantOut = new bool[2];
    private readonly HandPoser[] posers = new HandPoser[2];
    private bool ready;
    private readonly List<Rider>[] riders = { new List<Rider>(), new List<Rider>() };
    private readonly Vector3[] freeRoot = new Vector3[2];
    private readonly Vector3[] freeTip = new Vector3[2];
    private readonly Pin[] pins = { new Pin(), new Pin() };
    private MonsterAvatar pinBody;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        TestTrigger[0] = -1f;
        TestTrigger[1] = -1f;
        Mine = null;
    }

    // The SKEWER blades on a monster's body (null: it isn't one).
    public static SkewerBlades On(MonsterAvatar body)
    {
        return body != null ? body.GetComponentInChildren<SkewerBlades>() : null;
    }

    // The SKEWER blades a player plays with (yours: your MonsterPlayer's; anyone else's: on their monster body).
    public static SkewerBlades Of(NetworkApe by)
    {
        if (by == null) return null;
        if (by == NetworkApe.Local)
        {
            // Yours: MonsterPlayer.Local's own (it finds them on the body you wear, SkewerGrips).
            return MonsterPlayer.Local != null ? MonsterPlayer.Local.Blades : null;
        }
        return On(by.MonsterBody);
    }

    public static void StabSound(NetworkApe by, Vector3 at)
    {
        SkewerBlades b = Of(by);
        if (b != null) b.StabSound(at);
    }

    public void StabSound(Vector3 at)
    {
        Sfx.Play(stabSounds, at, stabVolume, 0.92f, 1.08f);
    }

    // Someone coming off a blade: the pull sound (none: the stab sounds, lower) and a spurt of blood after them.
    public void OffSound(Vector3 at, Vector3 way)
    {
        bool pulls = pullSounds != null && pullSounds.Length > 0;
        if (pulls) Sfx.Play(pullSounds, at, pullVolume, 0.9f, 1.08f);
        else Sfx.Play(stabSounds, at, stabVolume * 0.8f, 0.7f, 0.8f);
        Vector3 w = way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.down;
        Vector3 dir = (w + Vector3.down * 0.35f).normalized;
        Blood.Chain(at, dir, 10, 1);
    }

    // How far along a blade something `thick` can be pushed before it's coming off the tip.
    public static float Farthest(float thick, float length)
    {
        if (length < 0.001f) return 0.9f;
        float f = 1f - (length * 0.03f / 0.7f + thick) / length;
        return Mathf.Clamp(f, 0.2f, 0.9f);
    }

    // Someone held by two points (both blades, or a blade and a hand): one turn and one eye position from both.
    public static void Two(Transform p1, Quaternion took1, Vector3 eyes1, Transform p2, Quaternion took2, Vector3 eyes2, out Quaternion turned, out Vector3 eyes)
    {
        Quaternion a = p1.rotation * Quaternion.Inverse(took1);
        Quaternion b = p2.rotation * Quaternion.Inverse(took2);
        turned = Quaternion.Slerp(a, b, 0.5f);
        Vector3 seen = turned * (eyes1 - eyes2);
        Vector3 gap = p2.position - p1.position;
        float k = Mathf.Clamp01((seen.magnitude - 0.06f) / 0.1f);
        if (k > 0f && gap.sqrMagnitude > 1e-6f)
        {
            Quaternion fix = Quaternion.FromToRotation(seen, gap);
            turned = Quaternion.Slerp(Quaternion.identity, fix, k) * turned;
        }
        eyes = (p1.position + turned * eyes1 + p2.position + turned * eyes2) * 0.5f;
    }

    // How much of something `thick` at `along` is still on the blade (1 all of it, 0 off the tip).
    public static float Grip(float along, float thick, float length)
    {
        if (thick < 0.001f || length < 0.001f) return along < 1f ? 1f : 0f;
        return Mathf.Clamp01((1f - along) * length / thick);
    }

    // Something on a blade sliding along it under its own weight: down a blade that's tipped down, held by its
    // grip on the blade; coming off the tip slides easier.
    public static void Slide(ref float along, ref float going, Vector3 root, Vector3 tip, float length, float dt, float thick = 0f, float from = 0.2f, float to = 1f)
    {
        Vector3 d = tip - root;
        float m = d.magnitude;
        if (m < 0.0001f || dt <= 0f || length < 0.001f) return;
        Vector3 w = d / m;
        float down = Vector3.Dot(w, Vector3.down);
        float grip = Grip(along, thick, length);
        float off = 1f - grip;
        float stick = (1f - off) * 0.15f;
        float push = 0f;
        if (Mathf.Abs(down) > stick)
        {
            push = (off + off + 1f) * 1.2f * (down - (down < 0f ? -stick : stick));
        }
        float drag = push == 0f ? 8f : 3.5f;
        going = (going + push * dt) * Mathf.Exp(-(drag * (off * -0.65f + 1f)) * dt);
        going = Mathf.Clamp(going, -0.25f, (off * 2.2f + 1f) * 0.25f);
        along += going * dt / length;
        if (along <= from)
        {
            along = from;
            if (going < 0f) going = 0f;
        }
        else if (along >= to)
        {
            along = to;
            if (to < 1f && going > 0f) going = 0f;
        }
    }

    private void Awake()
    {
        Find();
    }

    // The avatar's hand posers: whose trigger works each blade (and whose fist closes on it).
    private void Start()
    {
        foreach (HandPoser p in GetComponents<HandPoser>())
        {
            if (p.node == UnityEngine.XR.XRNode.RightHand) posers[1] = p;
            else if (p.node == UnityEngine.XR.XRNode.LeftHand) posers[0] = p;
        }
        // RECOVERY: kept for project callers (not in build) - the SKEWER you play.
        HandPoser any = posers[1] != null ? posers[1] : posers[0];
        if (any != null && !any.remote && !demo && !keepOut) Mine = this;
    }

    private void Find()
    {
        if (ready) return;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            int side;
            if (t.name.EndsWith("_L")) side = 0;
            else if (t.name.EndsWith("_R")) side = 1;
            else continue;
            if (t.name.StartsWith("blade_")) blade[side] = t;
            else if (t.name.StartsWith("bladetip_")) tip[side] = t;
        }
        for (int i = 0; i < 2; i++)
        {
            if (blade[i] == null || tip[i] == null || tip[i].parent != blade[i]) continue;
            Vector3 lp = tip[i].localPosition;
            restLength[i] = lp.magnitude;
            axis[i] = restLength[i] > 1e-6f ? lp / restLength[i] : Vector3.up;
            // the bone axis the blade runs along (scaled on its own), or none (-1: scaled all over)
            Vector3 a = axis[i];
            float ax = Mathf.Abs(a.x), ay = Mathf.Abs(a.y), az = Mathf.Abs(a.z);
            int big;
            if (ax > ay) big = ax > az ? 0 : 2;
            else big = ay > az ? 1 : 2;
            scaleAxis[i] = Mathf.Abs(a[big]) > 0.99f ? big : -1;

            Transform p = new GameObject(i == 0 ? "SkewerPoint_L" : "SkewerPoint_R").transform;
            p.SetParent(blade[i], false);
            point[i] = p;
            SetAlong(i == 1, 0.5f);

            Transform h = new GameObject(i == 0 ? "SkewerHold_L" : "SkewerHold_R").transform;
            proxy[i] = h;
            h.SetParent(transform, false);
            h.SetPositionAndRotation(p.position, p.rotation);
        }
        ready = blade[0] != null || blade[1] != null;
    }

    // Enabled: in (and so out of sight) unless it's on a stand.
    private void OnEnable()
    {
        for (int i = 0; i < wantOut.Length; i++)
        {
            wantOut[i] = keepOut;
            drawn[i] = keepOut ? 1f : 0f;
        }
        Apply();
    }

    // Both blades out now, and kept out (a stand).
    public void KeepOut()
    {
        keepOut = true;
        for (int i = 0; i < wantOut.Length; i++)
        {
            wantOut[i] = true;
            drawn[i] = 1f;
        }
        Apply();
    }

    private float Trigger(int i)
    {
        float test = TestTrigger[i];
        if (test >= 0f) return test;
        if (keepOut) return 1f;
        if (demo)
        {
            // a 4.6 s cycle: out from 1 s to 3.6 s, the left blade 0.6 s ahead
            float c = Mathf.Repeat(Time.time + (i == 0 ? 0.6f : 0f), 4.6f);
            return c >= 1f && c < 3.6f ? 1f : 0f;
        }
        HandPoser p = posers[i];
        return p != null ? p.trigger : 0f;
    }

    private void LateUpdate()
    {
        if (!ready) return;
        float dt = Time.deltaTime;
        for (int i = 0; i < 2; i++)
        {
            if (blade[i] == null) continue;
            float t = Trigger(i);
            bool was = wantOut[i];
            if (!was && t >= 0.6f) wantOut[i] = true;
            else if (was && t < 0.35f && !Stuck(i)) wantOut[i] = false;
            bool now = wantOut[i];
            if (!was && now)
            {
                outAt[i] = Time.time;
                if (drawn[i] < 0.5f) Sfx.Play(outSounds, blade[i].position, soundVolume, 0.94f, 1.06f);
            }
            else if (was && !now)
            {
                if (drawn[i] > 0.5f) Sfx.Play(inSounds, blade[i].position, soundVolume, 0.94f, 1.06f);
            }
            float secs = now ? outSeconds : inSeconds;
            drawn[i] = Mathf.MoveTowards(drawn[i], now ? 1f : 0f, dt / Mathf.Max(secs, 0.001f));
            // the fist closes round the blade while it's out
            if (posers[i] != null) posers[i].toyGrip = now ? 1f : 0f;
        }
        Apply();
        for (int i = 0; i < 2; i++)
        {
            if (blade[i] == null || tip[i] == null) continue;
            freeRoot[i] = blade[i].position;
            freeTip[i] = tip[i].position;
        }
        Pins(dt);
        PutCorpsesOnBlades();
        for (int i = 0; i < 2; i++)
        {
            if (proxy[i] == null || point[i] == null) continue;
            proxy[i].SetPositionAndRotation(point[i].position, point[i].rotation);
            // RECOVERY: kept for project callers (not in build) - Keep() holds the point fixed to the bone.
            if (kept[i] && blade[i] != null) proxy[i].position = blade[i].position + blade[i].rotation * keptAt[i];
        }
        // RECOVERY: kept for project callers (not in build) - the tips' smoothed velocity for TipVelocity().
        for (int i = 0; i < 2; i++)
        {
            Vector3 tp = Tip(i == 1);
            if (dt > 0.0001f) tipVel[i] = Vector3.Lerp(tipVel[i], (tp - lastTip[i]) / dt, 1f - Mathf.Exp(-30f * dt));
            lastTip[i] = tp;
        }
    }

    // Each blade's length from how far it's drawn: collapsed to 0.002 of it when in, so it can't be seen.
    private void Apply()
    {
        for (int i = 0; i < 2; i++)
        {
            if (blade[i] == null) continue;
            float d = 1f - drawn[i];
            float k = 1f - d * d * d;
            if (k < 0.002f) k = 0.002f;
            Vector3 s = Vector3.one;
            int ax = scaleAxis[i];
            if (ax < 0)
            {
                s *= k;
            }
            else
            {
                s[ax] = k * Stretch;
            }
            blade[i].localScale = s;
        }
    }

    public float Stretch
    {
        get
        {
            if (keepOut || demo) return 1f;
            return stretch;
        }
    }

    private static int I(bool right)
    {
        return right ? 1 : 0;
    }

    public bool Has(bool right)
    {
        return ready && blade[I(right)] != null && tip[I(right)] != null;
    }

    public float Drawn(bool right)
    {
        return drawn[I(right)];
    }

    // Out far enough to stab with (or to keep someone on).
    public bool Out(bool right)
    {
        return Has(right) && wantOut[I(right)] && drawn[I(right)] >= 0.9f;
    }

    // The trigger's held for it (or it's stuck in someone).
    public bool Held(bool right)
    {
        return wantOut[I(right)];
    }

    // Seconds since it was last sent out.
    public float OutFor(bool right)
    {
        return Time.time - outAt[I(right)];
    }

    public Vector3 Root(bool right)
    {
        Transform b = blade[I(right)];
        return b != null ? b.position : transform.position;
    }

    public Vector3 Tip(bool right)
    {
        Transform t = tip[I(right)];
        return t != null ? t.position : transform.position;
    }

    // The point f (0 at the hand, 1 at the tip) along it.
    public Vector3 At(bool right, float f)
    {
        Vector3 r = Root(right);
        return r + (Tip(right) - r) * f;
    }

    // Root to tip, normalized (collapsed: the bone's own axis).
    public Vector3 Way(bool right)
    {
        Vector3 d = Tip(right) - Root(right);
        if (d.sqrMagnitude > 1e-10f) return d.normalized;
        int i = I(right);
        return blade[i].rotation * axis[i];
    }

    // Across its flat (world), square to its way.
    public Vector3 Wide(bool right)
    {
        Vector3 w = Way(right);
        int i = I(right);
        Vector3 flat = right ? wideR : wideL;
        if (flat.sqrMagnitude <= 0.0001f) flat = new Vector3(0.69f, 0f, right ? -0.72f : 0.72f);
        Vector3 a = Vector3.ProjectOnPlane(blade[i].rotation * flat, w);
        if (a.sqrMagnitude > 1e-6f) return a.normalized;
        Vector3 c = Mathf.Abs(w.y) < 0.9f ? Vector3.up : Vector3.right;
        return Vector3.Cross(w, c).normalized;
    }

    // Its length all the way out (whatever it's drawn now).
    public float FullLength(bool right)
    {
        int i = I(right);
        Transform b = blade[i];
        if (b == null) return 0f;
        Vector3 v = b.parent.TransformVector(b.localRotation * (axis[i] * restLength[i]));
        return v.magnitude * (scaleAxis[i] < 0 ? 1f : Stretch);
    }

    public Transform Point(bool right)
    {
        return point[I(right)];
    }

    public Transform Proxy(bool right)
    {
        return proxy[I(right)];
    }

    public float Along(bool right)
    {
        return along[I(right)];
    }

    // The blade's own point to f along it (0 hand, 1 tip).
    public void SetAlong(bool right, float f)
    {
        int i = I(right);
        along[i] = Mathf.Clamp01(f);
        // RECOVERY: kept for project callers (not in build) - SetAlong(…, 0) meant "nothing on it".
        heldOn[i] = f > 0f;
        kept[i] = false;
        Transform p = point[i];
        if (p != null) p.localPosition = axis[i] * (restLength[i] * along[i]);
    }

    private Rider RiderOf(int i, Object who, bool make)
    {
        List<Rider> list = riders[i];
        for (int k = list.Count - 1; k >= 0; k--)
        {
            Rider r = list[k];
            if (r.who == null || r.point == null)
            {
                if (r.point != null) Destroy(r.point.gameObject);
                list.RemoveAt(k);
            }
            else if (r.who == who)
            {
                return r;
            }
        }
        if (!make || who == null || blade[i] == null) return null;
        Transform p = new GameObject((i == 0 ? "SkewerPoint_L " : "SkewerPoint_R ") + who.name).transform;
        p.SetParent(blade[i], false);
        Rider made = new Rider();
        made.who = who;
        made.point = p;
        p.localPosition = axis[i] * (restLength[i] * made.along);
        list.Add(made);
        return made;
    }

    // `who`'s own point on the blade (made the first time it's asked for).
    public Transform Point(bool right, Object who)
    {
        if (who == null || !ready) return Point(right);
        Rider r = RiderOf(I(right), who, true);
        return r != null ? r.point : Point(right);
    }

    public float Along(bool right, Object who)
    {
        if (who != null && ready)
        {
            Rider r = RiderOf(I(right), who, false);
            if (r != null) return r.along;
        }
        return Along(right);
    }

    public void SetAlong(bool right, Object who, float f, float thick)
    {
        if (who == null)
        {
            SetAlong(right, f);
            return;
        }
        if (!ready) return;
        int i = I(right);
        Rider r = RiderOf(i, who, true);
        if (r == null) return;
        r.along = Mathf.Clamp01(f);
        r.thick = thick < 0f ? 0f : thick;
        r.frame = Time.frameCount;
        if (r.point != null) r.point.localPosition = axis[i] * (restLength[i] * r.along);
    }

    // How many are on it now (set this frame or the last few).
    public int Riders(bool right)
    {
        if (!ready) return 0;
        int n = 0;
        foreach (Rider r in riders[I(right)])
        {
            if (r.who != null && Time.frameCount - r.frame < 4) n++;
        }
        return n;
    }

    // The room `who` (this thick, at `along`) has on the blade between the others on it: lo..hi along it.
    public void Room(bool right, Object who, float along, float thick, bool driving, out float lo, out float hi)
    {
        lo = 0.2f;
        hi = 1f;
        if (!ready) return;
        float length = FullLength(right);
        if (length < 0.001f) return;
        float half = thick * 0.7f / length;
        float under = 0f;
        foreach (Rider r in riders[I(right)])
        {
            if (r.who == null || r.who == who) continue;
            if (Time.frameCount - r.frame > 3) continue;
            bool below;
            if (r.along < along) below = true;
            else if (r.along != along) below = false;
            else below = who == null || r.who.GetInstanceID() < who.GetInstanceID();
            if (below)
            {
                float theirs = r.thick * 0.7f / length;
                lo = Mathf.Max(lo, r.along + theirs);
                under += theirs;
            }
            else
            {
                hi = Mathf.Min(hi, r.along - half);
            }
        }
        if (driving) lo = Mathf.Min(lo, under + 0.2f);
        hi = Mathf.Max(hi, lo);
    }

    // n points along it from `from` to the tip.
    public void Points(bool right, List<Vector3> into, float from = 0.2f, int n = 7)
    {
        into.Clear();
        if (!Has(right)) return;
        Vector3 r = Root(right);
        Vector3 d = Tip(right) - r;
        for (int k = 0; k < n; k++)
        {
            float t = n == 1 ? 1f : Mathf.Clamp01(k / (float)(n - 1));
            float f = Mathf.Clamp01(from + (1f - from) * t);
            into.Add(r + d * f);
        }
    }

    // The fraction along it nearest a point.
    public float AlongNearest(bool right, Vector3 at)
    {
        Vector3 r = Root(right);
        Vector3 d = Tip(right) - r;
        float l2 = d.sqrMagnitude;
        if (l2 <= 1e-8f) return 0f;
        return Mathf.Clamp01(Vector3.Dot(at - r, d) / l2);
    }

    // Where its root and tip were after this frame's pose (before anything's pinned).
    public Vector3 FreeRoot(bool right)
    {
        return freeRoot[I(right)];
    }

    public Vector3 FreeTip(bool right)
    {
        return freeTip[I(right)];
    }

    // ---- chops (the network carries a chop's stage as a byte) -----------------------------------------

    // bit 0 gone in, bit 1 reached bone, bit 2 right blade, bit 3 come out; the top 4 bits how far along
    // (0.2..1) it chopped.
    public static byte ChopStage(bool right, float f, bool goneIn, bool bone, bool outNow)
    {
        int s = (int)System.Math.Round((f - 0.2f) / 0.8f * 15f);
        if (s > 15) s = 15;
        if (s < 0) s = 0;
        int b = (goneIn ? 1 : 0) | (bone ? 2 : 0) | (right ? 4 : 0) | (outNow ? 8 : 0);
        return (byte)(b | (s << 4));
    }

    public static float ChopAlong(byte stage)
    {
        float k = (stage >> 4) / 15f;
        if (k > 1f) k = 1f;
        return k * 0.8f + 0.2f;
    }

    public void ChopSound(Vector3 at, float k)
    {
        bool none = chopSounds == null || chopSounds.Length == 0;
        float m = k < 0f ? 0.65f : (k > 1f ? 1f : k * 0.35f + 0.65f);
        if (none) Sfx.Play(stabSounds, at, stabVolume * m, 0.78f, 0.9f);
        else Sfx.Play(chopSounds, at, chopVolume * m, 0.9f, 1.06f);
    }

    public void BoneSound(Vector3 at)
    {
        bool noBone = boneSounds == null || boneSounds.Length == 0;
        if (noBone)
        {
            AudioClip[] clips = chopSounds != null && chopSounds.Length > 0 ? chopSounds : stabSounds;
            Sfx.Play(clips, at, stabVolume * 0.7f, 0.6f, 0.7f);
        }
        else
        {
            Sfx.Play(boneSounds, at, boneVolume, 0.92f, 1.05f);
        }
    }

    // Someone else's SKEWER's chop, as the network tells it (yours did its own).
    public static void ChopSeen(NetworkApe by, GillaWounds w, GoreSection section, Vector3 middle, Vector3 way, Vector3 half, Vector3 bladeWay, byte stage)
    {
        if (by == null || by == NetworkApe.Local) return;
        SkewerBlades b = Of(by);
        if (b != null) b.Chopped(w, section, middle, way, half, bladeWay, stage);
    }

    // Someone else's SKEWER's chops all let go.
    public static void ChopsOut(NetworkApe by)
    {
        if (by == null || by == NetworkApe.Local) return;
        SkewerBlades b = Of(by);
        if (b != null)
        {
            b.Unpin(false);
            b.Unpin(true);
        }
    }

    // A chop across a body (middle / way / half in its body space): its sounds, and the blade pinned in it.
    public void Chopped(GillaWounds w, GoreSection section, Vector3 middle, Vector3 way, Vector3 half, Vector3 bladeWay, byte stage)
    {
        bool right = (stage & 4) != 0;
        if ((stage & 8) != 0) Unpin(right);
        if (w == null) return;
        if (way.sqrMagnitude < 0.25f) return;
        // RECOVERY: unsure - the build offsets the middle along the chop's way by half.z (literal reading).
        Vector3 body = middle + way.normalized * half.z;
        string bone = WoundsBodyBone(w, section, body);
        if (!WoundsHasBone(w, bone)) return;
        Vector3 at = WoundsWorld(w, bone, body);
        if ((stage & 1) != 0) ChopSound(at, 0.8f);
        if ((stage & 2) != 0) BoneSound(at);
        if ((stage & 8) != 0) return;
        if (bladeWay.sqrMagnitude <= 0.25f) return;
        PinTo(right, w, bone, body, bladeWay.normalized, ChopAlong(stage), 0.45f);
    }

    // ---- pins ------------------------------------------------------------------------------------------

    // The blade's point f along it held to `at` on a wounds bone (body space), lying along `axis`, for `hold` s.
    public void PinTo(bool right, GillaWounds w, string bone, Vector3 at, Vector3 axis, float f, float hold)
    {
        Pin p = pins[I(right)];
        if (p == null) return;
        p.w = w;
        p.bone = bone;
        p.frame = null;
        p.at = at;
        p.axis = axis;
        p.f = Mathf.Clamp01(f);
        p.until = Time.time + hold;
    }

    // The same, to a point on a plain frame (its local space).
    public void PinTo(bool right, Transform frame, Vector3 at, Vector3 axis, float f, float hold)
    {
        Pin p = pins[I(right)];
        if (p == null) return;
        p.w = null;
        p.bone = null;
        p.frame = frame;
        p.at = at;
        p.axis = axis;
        p.f = Mathf.Clamp01(f);
        p.until = Time.time + hold;
    }

    public void Unpin(bool right)
    {
        Pin p = pins[I(right)];
        if (p != null) p.until = 0f;
    }

    // Stuck in something that's still there: the blade stays out though the trigger's let go.
    private bool Stuck(int i)
    {
        Pin p = pins[i];
        if (Time.time >= p.until) return false;
        if (p.frame != null) return p.frame.gameObject.activeInHierarchy;
        return p.w != null && p.w.isActiveAndEnabled && WoundsHasBone(p.w, p.bone);
    }

    // How much the hand's held to the pin now (0..1).
    public float Pinned(bool right)
    {
        Pin p = pins[I(right)];
        return p != null ? p.pinned : 0f;
    }

    // Each pinned blade: the hand moved and turned so the blade's point stays in the wound along its line,
    // eased in quickly (0.03 s) and out slower (0.12 s).
    private void Pins(float dt)
    {
        for (int i = 0; i < 2; i++)
        {
            Pin p = pins[i];
            bool alive;
            if (p.frame != null) alive = p.frame.gameObject.activeInHierarchy;
            else alive = p.w != null && p.w.isActiveAndEnabled && WoundsHasBone(p.w, p.bone);
            if (alive && Time.time < p.until && blade[i] != null)
            {
                p.pinned = Mathf.MoveTowards(p.pinned, 1f, dt / 0.03f);
            }
            else
            {
                if (p.pinned <= 0f)
                {
                    p.has = false;
                    continue;
                }
                p.pinned = Mathf.MoveTowards(p.pinned, 0f, dt / 0.12f);
            }
            if (pinBody == null) pinBody = GetComponentInParent<MonsterAvatar>();
            Transform hand = pinBody != null ? pinBody.HandBone(i == 1) : null;
            if (hand == null || blade[i] == null || tip[i] == null) continue;
            Vector3 handAt;
            Quaternion handTurn;
            if (alive)
            {
                Vector3 at, way;
                if (p.frame != null)
                {
                    at = p.frame.TransformPoint(p.at);
                    way = p.frame.TransformDirection(p.axis);
                }
                else
                {
                    at = WoundsWorld(p.w, p.bone, p.at);
                    way = WoundsWorld(p.w, p.bone, p.at + p.axis * 0.05f) - at;
                }
                Vector3 bladeWay = tip[i].position - blade[i].position;
                if (way.sqrMagnitude < 1e-10f) continue;
                if (bladeWay.sqrMagnitude < 1e-10f) continue;
                Quaternion fix = Quaternion.FromToRotation(bladeWay, way);
                handTurn = fix * hand.rotation;
                Vector3 r = blade[i].position;
                Vector3 onBlade = r + (tip[i].position - r) * p.f;
                handAt = at - fix * (onBlade - hand.position);
                p.handAt = handAt;
                p.handTurn = handTurn;
                p.has = true;
            }
            else
            {
                if (!p.has) continue;
                handAt = p.handAt;
                handTurn = p.handTurn;
            }
            if (p.pinned < 0.999f)
            {
                handAt = Vector3.Lerp(hand.position, handAt, Mathf.Clamp01(p.pinned));
                handTurn = Quaternion.Slerp(hand.rotation, handTurn, p.pinned);
            }
            pinBody.PinHand(i == 1, handAt, handTurn);
        }
    }

    // ---- stand-ins for build calls the project's other classes don't have yet ---------------------------

    // RECOVERY: stand-in for GillaCorpse.PutOnBlades(this) (missing in the project's GillaCorpse).
    private void PutCorpsesOnBlades()
    {
    }

    // RECOVERY: stand-ins for GillaWounds.HasBone / World / BodyBone (missing in the project's GillaWounds).
    // "Body" space is the skinned mesh's bind space: a bone's bind pose takes it to the bone, the bone to world.
    private static readonly Dictionary<(int, string), (Transform bone, Matrix4x4 bind)> woundBones = new Dictionary<(int, string), (Transform, Matrix4x4)>();

    private static bool WoundsBone(GillaWounds w, string bone, out Transform t, out Matrix4x4 bind)
    {
        t = null;
        bind = Matrix4x4.identity;
        if (w == null || string.IsNullOrEmpty(bone)) return false;
        (int, string) key = (w.GetInstanceID(), bone);
        if (woundBones.TryGetValue(key, out (Transform bone, Matrix4x4 bind) found) && found.bone != null)
        {
            t = found.bone;
            bind = found.bind;
            return true;
        }
        foreach (SkinnedMeshRenderer smr in w.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh mesh = smr.sharedMesh;
            if (mesh == null) continue;
            Transform[] bones = smr.bones;
            Matrix4x4[] binds = mesh.bindposes;
            for (int k = 0; k < bones.Length && k < binds.Length; k++)
            {
                if (bones[k] != null && bones[k].name == bone)
                {
                    t = bones[k];
                    bind = binds[k];
                    woundBones[key] = (t, bind);
                    return true;
                }
            }
        }
        return false;
    }

    private static bool WoundsHasBone(GillaWounds w, string bone)
    {
        Transform t;
        Matrix4x4 bind;
        return WoundsBone(w, bone, out t, out bind) && t != null;
    }

    private static Vector3 WoundsWorld(GillaWounds w, string bone, Vector3 body)
    {
        Transform t;
        Matrix4x4 bind;
        if (!WoundsBone(w, bone, out t, out bind)) return body;
        return t.TransformPoint(bind.MultiplyPoint3x4(body));
    }

    // RECOVERY: unsure - the build picks among the section's own limb bones by nearest segment; this takes the
    // nearest bone (bind-space origin) on the section's side.
    private static string WoundsBodyBone(GillaWounds w, GoreSection section, Vector3 body)
    {
        if (w == null) return null;
        string side = section == GoreSection.ArmL || section == GoreSection.LegL ? "_L"
            : section == GoreSection.ArmR || section == GoreSection.LegR ? "_R" : null;
        string best = null;
        float bestD = float.MaxValue;
        foreach (SkinnedMeshRenderer smr in w.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh mesh = smr.sharedMesh;
            if (mesh == null) continue;
            Transform[] bones = smr.bones;
            Matrix4x4[] binds = mesh.bindposes;
            for (int k = 0; k < bones.Length && k < binds.Length; k++)
            {
                if (bones[k] == null) continue;
                string n = bones[k].name;
                bool sided = n.EndsWith("_L") || n.EndsWith("_R");
                if (side != null ? !n.EndsWith(side) : sided) continue;
                Vector3 o = binds[k].inverse.MultiplyPoint3x4(Vector3.zero);
                float d = (o - body).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = n;
                }
            }
        }
        return best;
    }

    // ---- RECOVERY: kept for project callers (not in build) ----------------------------------------------

    // The blades of the SKEWER you play (null: you're not playing it).
    public static SkewerBlades Mine { get; private set; }

    private readonly Transform[] grips = new Transform[2];
    private readonly bool[] heldOn = new bool[2];
    private readonly bool[] kept = new bool[2];
    private readonly Vector3[] keptAt = new Vector3[2];
    private readonly Vector3[] lastTip = new Vector3[2];
    private readonly Vector3[] tipVel = new Vector3[2];

    // RECOVERY: kept for project callers (not in build)
    public bool Ready
    {
        get { return ready; }
    }

    // RECOVERY: kept for project callers (not in build)
    public void SetGrip(bool right, Transform grip)
    {
        grips[I(right)] = grip;
    }

    // RECOVERY: kept for project callers (not in build) - the build's Held().
    public bool Wanted(bool right)
    {
        return Held(right);
    }

    // RECOVERY: kept for project callers (not in build) - root to tip as it's drawn now.
    public float Length(bool right)
    {
        return (Tip(right) - Root(right)).magnitude;
    }

    // RECOVERY: kept for project callers (not in build)
    public Vector3 TipVelocity(bool right)
    {
        return tipVel[I(right)];
    }

    // RECOVERY: kept for project callers (not in build) - the point held where it is on the bone.
    public void Keep(bool right)
    {
        int i = I(right);
        if (kept[i] || !heldOn[i] || blade[i] == null) return;
        Transform b = blade[i];
        keptAt[i] = Quaternion.Inverse(b.rotation) * (At(right, along[i]) - b.position);
        kept[i] = true;
    }

    // RECOVERY: kept for project callers (not in build)
    public bool Kept(bool right)
    {
        return kept[I(right)];
    }

    // RECOVERY: kept for project callers (not in build) - Along as the old network byte (0: nothing on it).
    public byte AlongByte(bool right)
    {
        int i = I(right);
        if (!heldOn[i]) return 0;
        return (byte)Mathf.Clamp(Mathf.RoundToInt(along[i] / 1.05f * 254f) + 1, 1, 255);
    }

    // RECOVERY: kept for project callers (not in build)
    public void SetAlongByte(bool right, byte b)
    {
        SetAlong(right, b == 0 ? 0f : (b - 1) / 254f * 1.05f);
    }

    // RECOVERY: kept for project callers (not in build) - what hangs off this hand: the blade's hold point
    // while something's on it, the hand's grip otherwise.
    public Transform HoldPoint(bool right, Transform grip)
    {
        int i = I(right);
        if (grip != null) grips[i] = grip;
        if (!heldOn[i] || proxy[i] == null) return grip != null ? grip : grips[i];
        return proxy[i];
    }

    // RECOVERY: kept for project callers (not in build) - is this a blade's hold point with someone on it?
    public static bool Riding(Transform t)
    {
        if (t == null) return false;
        Transform p = t.parent;
        SkewerBlades b = p != null ? p.GetComponent<SkewerBlades>() : null;
        if (b == null) return false;
        for (int i = 0; i < 2; i++)
        {
            if (b.proxy[i] == t) return b.heldOn[i];
        }
        return false;
    }

    // RECOVERY: kept for project callers (not in build) - the build's OffSound (sound and a spurt of blood).
    public void PullSound(Vector3 at)
    {
        OffSound(at, Vector3.zero);
    }

    // RECOVERY: kept for project callers (not in build) - the build's ChopSound / BoneSound.
    public void ChopSound(Vector3 at, bool bone)
    {
        if (bone) BoneSound(at);
        else ChopSound(at, 0.8f);
    }
}
