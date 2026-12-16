// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// SkewerBlades: the SKEWER monster's two arm blades (blade_L / blade_R, under its hands, out along each bone's +Y
// to bladetip_L / bladetip_R). Played by a player, each hand's trigger shoots its blade out (Out Seconds to full)
// to Stretch times its length and holds it there for as long as it's held; let go, it slides back in (In Seconds).
// Another player's SKEWER is worked by their trigger as the network gives it (their HandPoser); on a stand or in a
// display (keepOut / demo) the blades are out by themselves. A SKEWER no one plays (the map's own) keeps them in.
//
// What's stuck on a blade rides it at a point Along it (0 at the hand, 1 at the tip): HoldPoint() is that point
// while something's on the blade, and the hand's own grip point otherwise, so MonsterAvatar.Grip() hands it out
// and everything that hangs off a monster's hand (a held player's view, a held dummy, a corpse) hangs off the
// blade instead. The played SKEWER's MonsterPlayer decides what's on a blade and where (MonsterPlayer.Skewer.cs);
// everyone else hears it from the network (NetworkApe.Skewer.cs). Keep() holds that point where it is on the blade
// (fixed to the blade bone, whatever the blade's length does) for someone who's been let go on the SKEWER's own
// headset but hasn't heard it yet, so they're let go from where they hung, not from the hand.
// Riding() tells what hangs off a hold point that it's a blade's: it then stays fixed to it, turned as it was
// when the blade went in (the shipped game: tip the blade over and who's on it is upside down).
//
// Runs after the Animator and the avatar's arm posing (DefaultExecutionOrder 82), so the blades' lengths stand
// on whatever pose the frame took.
using UnityEngine;
using UnityEngine.XR;

[DefaultExecutionOrder(82)]
public class SkewerBlades : MonoBehaviour
{
    [Header("Blades")]
    [Tooltip("Seconds from in to all the way out, the trigger pulled.")]
    public float outSeconds = 0.13f;
    [Tooltip("Seconds from out to all the way back in, the trigger let go.")]
    public float inSeconds = 0.2f;
    [Tooltip("All the way out, each blade's this many times its length.")]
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

    // Tests: each blade's trigger, 0 to 1 (below 0: the real one). Yours only.
    public static readonly float[] TestTrigger = { -1f, -1f };

    // The blades of the SKEWER you play (null: you're not playing it).
    public static SkewerBlades Mine { get; private set; }

    private const float DemoOut = 1.6f;
    private const float DemoIn = 1.2f;
    private const float Hear = 30f;

    private readonly Transform[] blade = new Transform[2];
    private readonly Transform[] tip = new Transform[2];
    private readonly Transform[] proxy = new Transform[2];
    private readonly Transform[] grips = new Transform[2];
    private readonly Vector3[] restScale = new Vector3[2];
    private readonly Vector3[] restTip = new Vector3[2];
    private readonly float[] drawn = new float[2];
    private readonly float[] outSince = new float[2];
    private readonly bool[] wantOut = new bool[2];
    private readonly float[] along = new float[2];
    private readonly HandPoser[] posers = new HandPoser[2];
    private readonly Vector3[] lastTip = new Vector3[2];
    private readonly Vector3[] tipVel = new Vector3[2];
    // Kept (Keep): the point stays where it was on the blade, in the blade bone's own frame (unscaled).
    private readonly bool[] kept = new bool[2];
    private readonly Vector3[] keptAt = new Vector3[2];
    private bool ready;
    private bool posersFound;
    private bool mine;
    private float demoClock;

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
        return body != null ? body.Blades : null;
    }

    private void Awake()
    {
        Find();
    }

    private void OnEnable()
    {
        for (int i = 0; i < 2; i++)
        {
            drawn[i] = keepOut ? 1f : 0f;
            wantOut[i] = keepOut;
            along[i] = 0f;
            kept[i] = false;
        }
        demoClock = 0f;
    }

    private void OnDisable()
    {
        if (Mine == this) Mine = null;
        for (int i = 0; i < 2; i++)
        {
            drawn[i] = 0f;
            along[i] = 0f;
            kept[i] = false;
        }
        Apply();
    }

    private void OnDestroy()
    {
        if (Mine == this) Mine = null;
        for (int i = 0; i < 2; i++)
        {
            if (proxy[i] != null) Destroy(proxy[i].gameObject);
        }
    }

    private void Find()
    {
        if (ready) return;
        string[] names = { "_L", "_R" };
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            for (int i = 0; i < 2; i++)
            {
                if (t.name == "blade" + names[i]) blade[i] = t;
                else if (t.name == "bladetip" + names[i]) tip[i] = t;
            }
        }
        for (int i = 0; i < 2; i++)
        {
            if (blade[i] == null) continue;
            restScale[i] = blade[i].localScale;
            restTip[i] = tip[i] != null ? tip[i].localPosition : new Vector3(0f, 0.45f, 0f);
            var go = new GameObject(i == 0 ? "BladeHold_L" : "BladeHold_R");
            go.transform.SetParent(transform, false);
            proxy[i] = go.transform;
            proxy[i].position = blade[i].position;
            lastTip[i] = Tip(i == 1);
        }
        ready = blade[0] != null && blade[1] != null;
    }

    // The avatar's hand posers (MonsterAvatar adds them after the model's made): whose trigger works each blade,
    // and whether this is the SKEWER you play.
    private void FindPosers()
    {
        if (posersFound) return;
        foreach (HandPoser p in GetComponents<HandPoser>())
        {
            if (p.node == XRNode.LeftHand) posers[0] = p;
            else if (p.node == XRNode.RightHand) posers[1] = p;
        }
        if (posers[0] == null && posers[1] == null) return;
        posersFound = true;
        HandPoser any = posers[1] != null ? posers[1] : posers[0];
        mine = !any.remote && !demo && !keepOut;
        if (mine) Mine = this;
    }

    // The grip point MonsterAvatar would give for this hand, kept to stand in when nothing's on the blade.
    public void SetGrip(bool right, Transform grip)
    {
        grips[I(right)] = grip;
    }

    private float Trigger(int i)
    {
        if (keepOut) return 1f;
        if (demo)
        {
            float cycle = outSeconds + DemoOut + inSeconds + DemoIn;
            return Mathf.Repeat(demoClock + i * 0.35f, cycle) < outSeconds + DemoOut ? 1f : 0f;
        }
        if (mine && TestTrigger[i] >= 0f) return TestTrigger[i];
        HandPoser p = posers[i];
        return p != null ? p.trigger : 0f;
    }

    private void LateUpdate()
    {
        if (!ready) return;
        FindPosers();
        float dt = Time.deltaTime;
        demoClock += dt;
        for (int i = 0; i < 2; i++)
        {
            bool want = Trigger(i) > 0.5f;
            if (want != wantOut[i])
            {
                wantOut[i] = want;
                if (want) outSince[i] = Time.time;
                if (!keepOut && Heard()) Sfx.Play(want ? outSounds : inSounds, blade[i].position, soundVolume, 0.95f, 1.05f);
            }
            float speed = want ? 1f / Mathf.Max(outSeconds, 0.01f) : 1f / Mathf.Max(inSeconds, 0.01f);
            drawn[i] = Mathf.MoveTowards(drawn[i], want ? 1f : 0f, speed * dt);
        }
        Apply();
        for (int i = 0; i < 2; i++)
        {
            Vector3 t = Tip(i == 1);
            if (dt > 0.0001f) tipVel[i] = Vector3.Lerp(tipVel[i], (t - lastTip[i]) / dt, 1f - Mathf.Exp(-30f * dt));
            lastTip[i] = t;
            PlaceProxy(i);
        }
    }

    private bool Heard()
    {
        // the blades' own sounds only when someone's near enough to hear them (a crowd of stands stays quiet)
        Camera c = Camera.main;
        return c == null || (c.transform.position - transform.position).sqrMagnitude < Hear * Hear;
    }

    private void Apply()
    {
        if (!ready) return;
        for (int i = 0; i < 2; i++)
        {
            float k = Mathf.SmoothStep(0f, 1f, drawn[i]);
            Vector3 s = restScale[i];
            s.y *= Mathf.Lerp(1f, stretch, k);
            blade[i].localScale = s;
        }
    }

    private void PlaceProxy(int i)
    {
        Transform p = proxy[i];
        if (p == null) return;
        Transform g = grips[i];
        if (kept[i] && along[i] > 0f && blade[i] != null)
        {
            Transform b = blade[i];
            p.position = b.position + b.rotation * keptAt[i];
            p.rotation = g != null ? g.rotation : b.rotation;
        }
        else if (along[i] > 0f)
        {
            p.position = At(i == 1, along[i]);
            p.rotation = g != null ? g.rotation : blade[i].rotation;
        }
        else if (g != null)
        {
            p.SetPositionAndRotation(g.position, g.rotation);
        }
        else
        {
            p.SetPositionAndRotation(blade[i].position, blade[i].rotation);
        }
    }

    // ---- what the rest of the game asks ---------------------------------------------------------------

    private static int I(bool right)
    {
        return right ? 1 : 0;
    }

    public bool Ready
    {
        get { return ready; }
    }

    public float Drawn(bool right)
    {
        return drawn[I(right)];
    }

    // Out far enough to stab with (or to keep someone on).
    public bool Out(bool right)
    {
        return ready && drawn[I(right)] > 0.6f && wantOut[I(right)];
    }

    // The trigger's held for it.
    public bool Wanted(bool right)
    {
        return wantOut[I(right)];
    }

    // How long ago it was sent out (seconds; it's going in: a long time).
    public float OutFor(bool right)
    {
        return wantOut[I(right)] ? Time.time - outSince[I(right)] : float.MaxValue;
    }

    public Vector3 Root(bool right)
    {
        Transform b = blade[I(right)];
        return b != null ? b.position : transform.position;
    }

    public Vector3 Tip(bool right)
    {
        int i = I(right);
        Transform b = blade[i];
        if (b == null) return transform.position;
        return b.TransformPoint(restTip[i]);
    }

    // The point f (0 at the hand, 1 at the tip) along it.
    public Vector3 At(bool right, float f)
    {
        return Vector3.LerpUnclamped(Root(right), Tip(right), f);
    }

    // Root to tip, normalized.
    public Vector3 Way(bool right)
    {
        Vector3 d = Tip(right) - Root(right);
        float m = d.magnitude;
        return m > 1e-5f ? d / m : transform.forward;
    }

    // Across its flat (world), for which way a stab's slit runs.
    public Vector3 Wide(bool right)
    {
        Transform b = blade[I(right)];
        if (b == null) return transform.right;
        return b.TransformDirection(right ? wideR : wideL).normalized;
    }

    public float Length(bool right)
    {
        return (Tip(right) - Root(right)).magnitude;
    }

    // How fast its tip's moving (world, smoothed).
    public Vector3 TipVelocity(bool right)
    {
        return tipVel[I(right)];
    }

    // Where along it whatever's on it rides (0: nothing's on it).
    public float Along(bool right)
    {
        return along[I(right)];
    }

    public void SetAlong(bool right, float f)
    {
        int i = I(right);
        along[i] = f <= 0f ? 0f : Mathf.Clamp(f, 0.05f, 1.05f);
        kept[i] = false;
        PlaceProxy(i);
    }

    // What's on it stays where it is on the blade now (fixed to the blade bone: the blade going in under it
    // doesn't pull it toward the hand) till SetAlong says otherwise. For one who's been let go on the SKEWER's
    // own headset (its along gone to nothing) but hasn't heard it yet: they hang where they were till they're
    // let go from there, not from the hand (NetworkApe.ShowSkewer).
    public void Keep(bool right)
    {
        int i = I(right);
        if (kept[i] || along[i] <= 0f || blade[i] == null) return;
        Transform b = blade[i];
        keptAt[i] = Quaternion.Inverse(b.rotation) * (At(right, along[i]) - b.position);
        kept[i] = true;
        PlaceProxy(i);
    }

    public bool Kept(bool right)
    {
        return kept[I(right)];
    }

    // Along, as the network carries it: 0 nothing on it, else 1..255 over 0..1.05.
    public byte AlongByte(bool right)
    {
        float f = along[I(right)];
        if (f <= 0f) return 0;
        return (byte)Mathf.Clamp(Mathf.RoundToInt(f / 1.05f * 254f) + 1, 1, 255);
    }

    public void SetAlongByte(bool right, byte b)
    {
        SetAlong(right, b == 0 ? 0f : (b - 1) / 254f * 1.05f);
    }

    // What hangs off this hand: the blade's point while something's on it, the hand's grip otherwise.
    public Transform HoldPoint(bool right, Transform grip)
    {
        int i = I(right);
        if (grip != null) grips[i] = grip;
        if (proxy[i] == null) return grip;
        PlaceProxy(i);
        return proxy[i];
    }

    // Is this a blade's hold point with someone on it (HoldPoint() while something's on the blade)? What hangs
    // there keeps where it is on the blade and how it's turned, turning with it (a dummy, a held player's view).
    public static bool Riding(Transform t)
    {
        if (t == null) return false;
        Transform p = t.parent;
        SkewerBlades b = p != null ? p.GetComponent<SkewerBlades>() : null;
        if (b == null) return false;
        for (int i = 0; i < 2; i++)
        {
            if (b.proxy[i] == t) return b.along[i] > 0f;
        }
        return false;
    }

    // The fraction along it nearest a point.
    public float AlongNearest(bool right, Vector3 at)
    {
        Vector3 r = Root(right);
        Vector3 d = Tip(right) - r;
        float l2 = d.sqrMagnitude;
        if (l2 < 1e-8f) return 0f;
        return Mathf.Clamp01(Vector3.Dot(at - r, d) / l2);
    }

    // ---- sounds (where, on everyone's machine: NetworkApe.RPC_SkewerHit) -----------------------------

    public void StabSound(Vector3 at)
    {
        Sfx.Play(stabSounds, at, stabVolume, 0.9f, 1.05f);
    }

    public void PullSound(Vector3 at)
    {
        Sfx.Play(pullSounds, at, pullVolume, 0.9f, 1.05f);
    }

    public void ChopSound(Vector3 at, bool bone)
    {
        if (bone && boneSounds != null && boneSounds.Length > 0)
        {
            Sfx.Play(boneSounds, at, boneVolume, 0.9f, 1.05f);
            return;
        }
        if (chopSounds != null && chopSounds.Length > 0) Sfx.Play(chopSounds, at, chopVolume, 0.9f, 1.05f);
        else Sfx.Play(stabSounds, at, stabVolume * 0.8f, 0.75f, 0.85f);
    }
}
