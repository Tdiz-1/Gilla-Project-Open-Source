// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RobotSaw: the Robot monster's right hand, which turns into a chainsaw. Played by a player, the
// trigger held turns it out (Deploy), runs it (Spin, looped for as long as it's held) and, let go,
// puts it away (Retract); let go part-way out, it folds straight back the way it came (the retract's
// own fold, foldBackSpeed times as fast), and held again as it folds it carries on out from the same
// pose. The Animator's Saw layer plays it, timed by SawTime (normalized time), and is weighted in
// only while the hand isn't at rest, so the robot walks as ever the rest of the time.
// Sounds: the hand turning out and back (from the deploy's and the retract's starts, wherever it's
// joined), and the motor: up to speed as the chain starts to run, its cut sound in its place while
// it's in someone (GillaSawHits), braking away once let go; carried over range, muffled past walls.
// At rest the hand's fingers curl with the grip and its thumb with A or B.
// Another player's robot is worked by their trigger as the network gives it (their HandPoser); on
// show in the GILLA-LAB tube (demo) it goes out, runs and goes away over and over by itself.
// Only the robot you play saws anyone (GillaSawHits, added to yours alone).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public class RobotSaw : MonoBehaviour
{
    public enum Phase
    {
        Rest = 0,
        Deploy = 1,
        Spin = 2,
        Retract = 3
    }

    [Header("Sounds")]
    [Tooltip("The hand turning into the saw, from the deploy's start, and back, from the retract's start (Robot_Transform_Deploy / _Retract).")]
    public AudioClip deploySound;
    [Tooltip("The hand turning into the saw, from the deploy's start, and back, from the retract's start (Robot_Transform_Deploy / _Retract).")]
    public AudioClip retractSound;
    [Tooltip("The saw running, looped for as long as it's out (Robot_Saw_Loop); in someone, Cut in its place (Robot_Saw_Cut).")]
    public AudioClip motorRun;
    [Tooltip("The saw running, looped for as long as it's out (Robot_Saw_Loop); in someone, Cut in its place (Robot_Saw_Cut).")]
    public AudioClip motorCut;
    [Tooltip("(s into the deploy) When it's heard: as its chain starts to run (gilla_robot_saw.py F_CHAIN0, design frame 57), up to full in Spin Up s (the chain's CHAIN_ACC_S, standstill to full speed).")]
    public float motorAt = 1.1f;
    [Tooltip("(s into the deploy) When it's heard: as its chain starts to run (gilla_robot_saw.py F_CHAIN0, design frame 57), up to full in Spin Up s (the chain's CHAIN_ACC_S, standstill to full speed).")]
    public float spinUp = 0.25f;
    [Tooltip("Let go: the chain brakes (gilla_robot_saw.py BRAKE_S), its sound gone in Brake Seconds, dropping to Brake Pitch as it goes.")]
    public float brakeSeconds = 0.2f;
    [Tooltip("Let go: the chain brakes (gilla_robot_saw.py BRAKE_S), its sound gone in Brake Seconds, dropping to Brake Pitch as it goes.")]
    public float brakePitch = 0.7f;
    [Tooltip("How loud its mechanism is, and the saw running (0 to 1).")]
    public float mechVolume = 0.85f;
    [Tooltip("How loud its mechanism is, and the saw running (0 to 1).")]
    public float motorVolume = 0.85f;
    [Tooltip("(m) How far it carries: full within a couple of metres, about a third at a fifth of this, gone at it (a monster's footsteps' fall).")]
    public float range = 40f;
    [Tooltip("On show in the GILLA-LAB's tube (demo): this much as loud, and heard only this far (m).")]
    public float demoVolume = 0.3f;
    [Tooltip("On show in the GILLA-LAB's tube (demo): this much as loud, and heard only this far (m).")]
    public float demoRange = 8f;
    [Tooltip("The robot's Animator (on this object), with its Saw layer.")]
    public Animator animator;
    [Tooltip("The clips' lengths (s), from the imported clips (MonsterSetup).")]
    public float deploySeconds = 1.85f;
    [Tooltip("The clips' lengths (s), from the imported clips (MonsterSetup).")]
    public float spinSeconds = 0.5f;
    [Tooltip("The clips' lengths (s), from the imported clips (MonsterSetup).")]
    public float retractSeconds = 1.6666667f;
    [Tooltip("Let go part-way out, it folds back this many times as fast as it came out (the retract's own fold: gilla_robot_saw.py BACK_SPEED).")]
    public float foldBackSpeed = 1.25f;
    [Tooltip("The retract's fold (gilla_robot_saw.py): where it starts (s: BRAKE_S + REEL_S, the chain braked and reeled in), how long it takes (s), and the deploy's design frame it folds back from (BACK_FROM), of the deploy's all (F_END).")]
    public float foldStarts = 0.7f;
    [Tooltip("The retract's fold (gilla_robot_saw.py): where it starts (s: BRAKE_S + REEL_S, the chain braked and reeled in), how long it takes (s), and the deploy's design frame it folds back from (BACK_FROM), of the deploy's all (F_END).")]
    public float foldSeconds = 0.96666676f;
    [Tooltip("The retract's fold (gilla_robot_saw.py): where it starts (s: BRAKE_S + REEL_S, the chain braked and reeled in), how long it takes (s), and the deploy's design frame it folds back from (BACK_FROM), of the deploy's all (F_END).")]
    public float foldFrom = 62f;
    [Tooltip("The retract's fold (gilla_robot_saw.py): where it starts (s: BRAKE_S + REEL_S, the chain braked and reeled in), how long it takes (s), and the deploy's design frame it folds back from (BACK_FROM), of the deploy's all (F_END).")]
    public float deployFrames = 96f;
    [Tooltip("Held again as it folds: the deploy carries on from the same pose once the fold's at or under this design frame (F_SPROCKET's start, less one).")]
    public float takeOverAt = 46f;
    [Tooltip("On show (GILLA-LAB's try-on tube): out, running, away, over and over, with no trigger.")]
    public bool demo;
    [Tooltip("On show on a stand (the newer build's shop and monster shop): the saw out and kept out, as if held.")]
    public bool keepOut;
    [Tooltip("At rest, how far its fingers curl with the grip and its thumb with A or B (degrees at the knuckle; the joint past it takes Tip More of that).")]
    public float fingerCurl = 55f;
    [Tooltip("At rest, how far its fingers curl with the grip and its thumb with A or B (degrees at the knuckle; the joint past it takes Tip More of that).")]
    public float thumbCurl = 40f;
    [Tooltip("At rest, how far its fingers curl with the grip and its thumb with A or B (degrees at the knuckle; the joint past it takes Tip More of that).")]
    public float tipMore = 1.25f;
    [Tooltip("While the saw's out, the right hand is left out of moving you (no climbing or pushing off with it). Off: you still move with the right hand while it's a saw (the robot walks on its arms, so it needs it).")]
    [SerializeField]
    private bool restHandWhileOut = false;

    // Tests: the trigger, 0 to 1 (below 0: the real one).
    public static float TestTrigger = -1f;

    // The saw of the robot you play (null: you're not playing the robot), and whether it's out: turning out,
    // running or folding away. While it's out that hand is a saw, not a hand: it doesn't grab (MonsterPlayer).
    public static RobotSaw Mine { get; private set; }

    public static bool MineOut
    {
        get { return Mine != null && Mine.isActiveAndEnabled && Mine.phase != Phase.Rest; }
    }

    private static readonly string[] States = { "Rest", "Deploy", "Spin", "Retract" };
    private static readonly int[] StateIds = { Animator.StringToHash("Rest"), Animator.StringToHash("Deploy"), Animator.StringToHash("Spin"), Animator.StringToHash("Retract") };
    private static readonly int TimeId = Animator.StringToHash("SawTime");
    private const string LayerName = "Saw";
    private const float DemoOut = 2.5f;
    private const float DemoRest = 1.6f;

    private AudioSource[] mech;
    private AudioSource run;
    private AudioSource cut;
    private AudioLowPassFilter[] lows;
    private readonly float[] mechGain = new float[2];
    private readonly float[] mechWant = new float[2];
    private int mechNow;
    private int way = 1;
    private float motorGain;
    private float brakeFrom;
    private float cutMix;
    private float bitUntil;
    private const float BiteHolds = 0.35f;   // s the cut sound holds after each bite
    private float nextHear;
    private float heard = 1f;
    private float heardTo = 1f;
    private float muffle;
    private float muffleTo;
    private bool motorOn;
    private bool braking;
    private bool voicesForDemo;
    private AudioClip mechLater;
    private float mechLaterFrom;
    private float mechLaterAt = -1f;
    private GillaSawHits hits;
    private AnimationCurve fall;
    private AnimationCurve wet;
    private AudioListener ears;

    private Phase phase = Phase.Rest;
    private float t;
    private bool held;
    private int layer = -1;
    private int playing = -1;
    private HandPoser hand;
    private Transform[] curled;
    private Vector3[] hinge;
    private Quaternion[] animated;
    private Quaternion[] wrote;
    private float[] curlOf;
    private float grip;
    private float gripVel;
    private float thumb;
    private float thumbVel;
    private float atRest = 1f;
    private bool curlReady;
    private int startFrame;
    private float demoClock;

    public AudioClip MechPlaying
    {
        get
        {
            if (mech == null)
            {
                return null;
            }
            AudioSource s = mech[mechNow];
            return s != null && s.isPlaying ? s.clip : null;
        }
    }

    public float MechTime
    {
        get
        {
            if (mech == null || mech[mechNow] == null)
            {
                return 0f;
            }
            return mech[mechNow].time;
        }
    }

    public bool MotorRunning
    {
        get { return motorOn && !braking; }
    }

    public float MotorLevel
    {
        get { return motorOn ? motorGain : 0f; }
    }

    public bool Braking
    {
        get { return braking; }
    }

    public bool MotorHeard
    {
        get { return motorOn && heard > 0.01f; }
    }

    public float CutShare
    {
        get { return cutMix; }
    }

    public Phase Now
    {
        get { return phase; }
    }

    // How far into this phase it is (0 to 1).
    public float Into
    {
        get
        {
            float len = Length(phase);
            if (len <= 0f)
            {
                return 0f;
            }
            if (phase == Phase.Spin)
            {
                return Mathf.Repeat(t, len) / len;
            }
            return Mathf.Clamp01(t / len);
        }
    }

    public float FingersCurled
    {
        get { return grip * atRest; }
    }

    // The saw's bitten into someone: its cut sound and a buzz in your hand, for a moment.
    public void Bit()
    {
        // held a little past the saw's bite pace (GillaSawHits: a cut a fifth of a second at most), so a blade
        // kept in someone sounds as one cut, not a stutter
        bitUntil = Time.time + BiteHolds;
        if (hand != null && !hand.remote)
        {
            UnityEngine.XR.InputDevice d = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (d.isValid)
            {
                d.SendHapticImpulse(0, 0.8f, 0.06f);
            }
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        TestTrigger = -1f;
    }

    private void Start()
    {
        startFrame = Time.frameCount;
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }
        if (animator != null)
        {
            layer = animator.GetLayerIndex(LayerName);
        }
        FindHand();
        BuildCurl();
        // The robot you play saws: its hand's yours (not another player's from the network).
        if (hand != null && !hand.remote && !demo && GetComponent<GillaSawHits>() == null)
        {
            hits = gameObject.AddComponent<GillaSawHits>();
            hits.saw = this;
            Mine = this;
        }
        else
        {
            hits = GetComponent<GillaSawHits>();
        }
        Show();
    }

    private void OnEnable()
    {
        phase = Phase.Rest;
        t = 0f;
        playing = -1;
        demoClock = 0f;
    }

    private void OnDisable()
    {
        Hush();
        phase = Phase.Rest;
        t = 0f;
        if (animator != null && layer >= 0)
        {
            animator.SetLayerWeight(layer, 0f);
        }
    }

    private void FindHand()
    {
        foreach (HandPoser p in GetComponents<HandPoser>())
        {
            if (p.node == XRNode.RightHand)
            {
                hand = p;
                return;
            }
        }
    }

    // The trigger, 0 to 1: the test's, the demo's own, or the hand's (yours, or another player's).
    private float Trigger()
    {
        if (TestTrigger >= 0f && (hand == null || !hand.remote))
        {
            return TestTrigger;
        }
        if (keepOut)
        {
            return 1f;
        }
        if (demo)
        {
            float cycle = deploySeconds + DemoOut + retractSeconds + DemoRest;
            return Mathf.Repeat(demoClock, cycle) < deploySeconds + DemoOut ? 1f : 0f;
        }
        if (hand == null)
        {
            // A robot no one plays (the map's own, one on a stand): its hand stays a hand.
            return 0f;
        }
        return hand.trigger;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (demo)
        {
            demoClock += dt;
        }
        Phase was = phase;
        float pull = Trigger();
        held = held ? pull > 0.35f : pull > 0.6f;
        switch (phase)
        {
            case Phase.Rest:
                if (held)
                {
                    Go(Phase.Deploy, 0f);
                }
                break;
            case Phase.Deploy:
                if (!held)
                {
                    FoldingBack(t);
                    break;
                }
                t += dt;
                if (t >= deploySeconds)
                {
                    Go(Phase.Spin, t - deploySeconds);
                }
                break;
            case Phase.Spin:
                t += dt;
                if (!held)
                {
                    Go(Phase.Retract, 0f);
                }
                break;
            case Phase.Retract:
                t += dt;
                if (held)
                {
                    float f = FoldFrame(t);
                    if (f <= takeOverAt)
                    {
                        Go(Phase.Deploy, f / Mathf.Max(deployFrames, 1f) * deploySeconds);
                        break;
                    }
                }
                if (t >= retractSeconds)
                {
                    Go(Phase.Rest, 0f);
                }
                break;
        }
        if (restHandWhileOut && phase != Phase.Rest && hand != null && !hand.remote)
        {
            // The saw hand's no hand for climbing while it's out (only if asked: by default the robot
            // keeps moving with its right hand while the saw's out, as it walks on its arms).
            GillaOneArm.Rest(1);
        }
        Sounds(was, dt);
        Show();
    }

    // The deploy's design frame this far into the retract is at: still out (foldFrom and over)
    // till its fold starts, then back down to 0.
    private float FoldFrame(float s)
    {
        if (s < foldStarts)
        {
            return deployFrames;
        }
        float k = Mathf.Clamp01((s - foldStarts) / Mathf.Max(foldSeconds, 0.01f));
        return foldFrom * (1f - k);
    }

    // Let go part-way out: into the retract where its fold is at the same pose (or from its start,
    // the chain braked and reeled in, if it was already that far out).
    private void FoldingBack(float from)
    {
        float frame = from / Mathf.Max(deploySeconds, 0.01f) * deployFrames;
        if (frame >= foldFrom)
        {
            Go(Phase.Retract, 0f);
            return;
        }
        float k = 1f - frame / Mathf.Max(foldFrom, 1f);
        Go(Phase.Retract, foldStarts + k * foldSeconds);
    }

    private void Go(Phase p, float at)
    {
        Phase was = phase;
        phase = p;
        t = Mathf.Max(at, 0f);
        way = 1;
        if (p == Phase.Deploy)
        {
            Mech(deploySound, t, 0f);
            // Taken back out as it was braking: the motor picks up again from where it had got to.
            braking = false;
        }
        else if (p == Phase.Retract)
        {
            Mech(retractSound, t, 0f);
            if (motorOn && !braking)
            {
                braking = true;
                brakeFrom = Time.time;
            }
        }
        else if (p == Phase.Rest && was != Phase.Rest)
        {
            MotorOff();
        }
        Show();
    }

    private float Length(Phase p)
    {
        switch (p)
        {
            case Phase.Deploy:
                return deploySeconds;
            case Phase.Spin:
                return spinSeconds;
            case Phase.Retract:
                return retractSeconds;
            default:
                return 0f;
        }
    }

    // The Animator's Saw layer: the phase's state, at its normalized time; weighted in while out.
    private void Show()
    {
        if (animator == null || layer < 0 || !animator.isActiveAndEnabled)
        {
            return;
        }
        float weight = phase == Phase.Rest ? 0f : 1f;
        animator.SetLayerWeight(layer, weight);
        if (playing != (int)phase)
        {
            playing = (int)phase;
            animator.Play(StateIds[playing], layer, 0f);
        }
        animator.SetFloat(TimeId, phase == Phase.Spin ? Mathf.Repeat(t, Mathf.Max(spinSeconds, 0.01f)) / Mathf.Max(spinSeconds, 0.01f) : Into);
    }

    // ---- sounds ----------------------------------------------------------------------------------

    private void Sounds(Phase was, float dt)
    {
        if (deploySound == null && retractSound == null && motorRun == null)
        {
            return;
        }
        if (mech == null || voicesForDemo != demo)
        {
            MakeVoices();
        }
        Hear();
        if (mechLaterAt >= 0f && Time.time >= mechLaterAt)
        {
            mechLaterAt = -1f;
            Mech(mechLater, mechLaterFrom, 0f);
        }
        // The motor, as the chain starts to run.
        if (phase == Phase.Deploy && t >= motorAt && !motorOn)
        {
            MotorOn();
        }
        if (phase == Phase.Spin && !motorOn)
        {
            MotorOn();
            motorGain = 1f;
        }
        float vol = demo ? demoVolume : 1f;
        heard = Mathf.MoveTowards(heard, heardTo, dt * 4f);
        muffle = Mathf.MoveTowards(muffle, muffleTo, dt * 3f);
        float cutoff = Mathf.Lerp(22000f, 1100f, muffle);
        if (lows != null)
        {
            foreach (AudioLowPassFilter f in lows)
            {
                if (f != null)
                {
                    f.cutoffFrequency = cutoff;
                }
            }
        }
        for (int i = 0; i < 2; i++)
        {
            mechGain[i] = Mathf.MoveTowards(mechGain[i], mechWant[i], dt / 0.08f);
            AudioSource s = mech[i];
            if (s == null)
            {
                continue;
            }
            s.volume = mechVolume * vol * heard * mechGain[i];
            if (mechGain[i] <= 0f && mechWant[i] <= 0f && s.isPlaying)
            {
                s.Stop();
            }
        }
        if (!motorOn)
        {
            return;
        }
        float pitch = 1f;
        if (braking)
        {
            float k = Mathf.Clamp01((Time.time - brakeFrom) / Mathf.Max(brakeSeconds, 0.01f));
            motorGain = 1f - k;
            pitch = Mathf.Lerp(1f, brakePitch, k);
            if (k >= 1f)
            {
                MotorOff();
                return;
            }
        }
        else
        {
            motorGain = Mathf.MoveTowards(motorGain, 1f, dt / Mathf.Max(spinUp, 0.01f));
            pitch = Mathf.Lerp(0.55f, 1f, motorGain);
        }
        bool inSomeone = Time.time < bitUntil || (hits != null && !string.IsNullOrEmpty(hits.Sawing));
        cutMix = Mathf.MoveTowards(cutMix, inSomeone && motorCut != null ? 1f : 0f, dt / 0.08f);
        float m = motorVolume * vol * heard * motorGain;
        if (run != null)
        {
            run.volume = m * (1f - cutMix);
            run.pitch = pitch;
        }
        if (cut != null)
        {
            cut.volume = m * cutMix;
            cut.pitch = pitch;
        }
    }

    private void Mech(AudioClip clip, float from, float delay)
    {
        if (clip == null)
        {
            return;
        }
        if (mech == null)
        {
            MakeVoices();
        }
        if (delay > 0f)
        {
            mechLater = clip;
            mechLaterFrom = from;
            mechLaterAt = Time.time + delay;
            return;
        }
        if (from >= clip.length - 0.02f)
        {
            return;
        }
        int was = mechNow;
        mechNow = 1 - mechNow;
        mechWant[was] = 0f;
        AudioSource s = mech[mechNow];
        if (s == null)
        {
            return;
        }
        s.Stop();
        s.clip = clip;
        s.time = Mathf.Clamp(from, 0f, clip.length - 0.02f);
        s.Play();
        mechWant[mechNow] = 1f;
        mechGain[mechNow] = from > 0.01f ? 0f : 1f;
    }

    private void MotorOn()
    {
        if (motorRun == null)
        {
            return;
        }
        if (mech == null)
        {
            MakeVoices();
        }
        motorOn = true;
        braking = false;
        motorGain = 0f;
        cutMix = 0f;
        if (run != null)
        {
            run.clip = motorRun;
            run.time = 0f;
            run.volume = 0f;
            run.Play();
        }
        if (cut != null && motorCut != null)
        {
            cut.clip = motorCut;
            cut.time = 0f;
            cut.volume = 0f;
            cut.Play();
        }
    }

    private void MotorOff()
    {
        motorOn = false;
        braking = false;
        motorGain = 0f;
        cutMix = 0f;
        if (run != null)
        {
            run.Stop();
        }
        if (cut != null)
        {
            cut.Stop();
        }
    }

    private void Hush()
    {
        MotorOff();
        mechLaterAt = -1f;
        if (mech != null)
        {
            foreach (AudioSource s in mech)
            {
                if (s != null)
                {
                    s.Stop();
                }
            }
        }
        mechWant[0] = mechWant[1] = 0f;
        mechGain[0] = mechGain[1] = 0f;
    }

    private void MakeVoices()
    {
        if (mech != null)
        {
            foreach (AudioSource s in mech)
            {
                if (s != null)
                {
                    Destroy(s.gameObject);
                }
            }
            if (run != null)
            {
                Destroy(run.gameObject);
            }
            if (cut != null)
            {
                Destroy(cut.gameObject);
            }
        }
        voicesForDemo = demo;
        float reach = Reach();
        fall = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(Mathf.Clamp(2f / Mathf.Max(reach, 2.5f), 0.01f, 0.5f), 1f),
            new Keyframe(0.2f, 0.33f),
            new Keyframe(1f, 0f));
        wet = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.1f));
        Transform at = Bone("saw_sprocket");
        if (at == null)
        {
            at = Bone("hand_R");
        }
        if (at == null)
        {
            at = transform;
        }
        List<AudioLowPassFilter> filters = new List<AudioLowPassFilter>();

        AudioSource Voice(string name, bool loop, int priority)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(at, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.priority = priority;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Custom;
            s.maxDistance = reach;
            s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, fall);
            s.SetCustomCurve(AudioSourceCurveType.ReverbZoneMix, wet);
            s.volume = 0f;
            filters.Add(go.AddComponent<AudioLowPassFilter>());
            return s;
        }

        mech = new[] { Voice("SawMech A", false, 90), Voice("SawMech B", false, 90) };
        run = Voice("SawMotor", true, 80);
        cut = Voice("SawCut", true, 80);
        lows = filters.ToArray();
    }

    private float Reach()
    {
        return demo ? demoRange : range;
    }

    // Whether it's heard here, and through a wall.
    private void Hear()
    {
        if (Time.time < nextHear)
        {
            return;
        }
        nextHear = Time.time + 0.15f;
        if (ears == null || !ears.isActiveAndEnabled)
        {
            ears = FindAnyObjectByType<AudioListener>();
        }
        if (ears == null)
        {
            heardTo = 1f;
            muffleTo = 0f;
            return;
        }
        Vector3 a = ears.transform.position;
        Vector3 b = transform.position;
        float d = (a - b).magnitude;
        heardTo = d <= Reach() * 1.1f ? 1f : 0f;
        Transform self = transform;

        bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            float len = dir.magnitude;
            if (len < 0.5f)
            {
                return false;
            }
            RaycastHit[] hitsOn = Physics.RaycastAll(from, dir / len, len - 0.3f, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit h in hitsOn)
            {
                if (h.collider == null || h.collider.transform.IsChildOf(self.root))
                {
                    continue;
                }
                if (h.rigidbody != null && !h.rigidbody.isKinematic)
                {
                    continue;
                }
                return true;
            }
            return false;
        }

        muffleTo = heardTo > 0f && Blocked(a, b) ? 1f : 0f;
    }

    // ---- the hand's fingers at rest ----------------------------------------------------------------

    private Transform Bone(string n)
    {
        foreach (Transform c in GetComponentsInChildren<Transform>(true))
        {
            if (c.name == n)
            {
                return c;
            }
        }
        return null;
    }

    // The saw hand's two fingers (front and rear, knuckle and tip) and its thumb. The fingers hinge
    // on their knuckle line (the front knuckle to the rear one, square to the way each points), as a
    // hand's do, and close toward the palm: the hand's own (its poser's, the catalog's palmR), or,
    // with no poser (on show), the thumb's side of the knuckles. Hinged square to the way they
    // pointed and the way to the thumb's tip, as they were, they swung sideways along the knuckle
    // line: the thumb sits out in front of the front finger, in line with the knuckles, not across
    // the palm (the rig's own fingers bend on that line: their rest pose and the deploy's clench).
    // The thumb hinges square to the way it points and the way to the fingers, as ever.
    private void BuildCurl()
    {
        Transform f1 = Bone("saw_finger_F1");
        Transform f2 = Bone("saw_finger_F2");
        Transform r1 = Bone("saw_finger_R1");
        Transform r2 = Bone("saw_finger_R2");
        Transform t1 = Bone("saw_thumb_1");
        Transform t2 = Bone("saw_thumb_2");
        if (f1 == null || r1 == null || t1 == null)
        {
            return;
        }
        Vector3 thumbTip = t2 != null ? Past(t1, t2) : t1.position;
        Vector3 fingersMid = ((f2 != null ? Past(f1, f2) : f1.position) + (r2 != null ? Past(r1, r2) : r1.position)) * 0.5f;
        Vector3 knuckles = r1.position - f1.position;
        Vector3 palm = Vector3.zero;
        if (hand != null && hand.hand != null && hand.palmNormalLocal.sqrMagnitude > 1e-6f)
        {
            palm = hand.hand.TransformDirection(hand.palmNormalLocal);
        }
        List<Transform> bones = new List<Transform>();
        List<Vector3> axes = new List<Vector3>();
        List<float> share = new List<float>();

        void Add(Transform knuckle, Transform tip, Vector3 toward, float amount, bool onKnuckles)
        {
            if (knuckle == null)
            {
                return;
            }
            Vector3 along = (tip != null ? tip.position : Past(knuckle.parent, knuckle)) - knuckle.position;
            Vector3 closeTo = toward - knuckle.position;
            Vector3 axis = Vector3.Cross(along, closeTo);
            if (onKnuckles)
            {
                Vector3 hingeOn = Vector3.ProjectOnPlane(knuckles, along);
                if (hingeOn.sqrMagnitude > 1e-12f)
                {
                    // the way a turn about it takes the finger (Cross(axis, along)): onto the palm, or
                    // the thumb's side of the knuckles, else it hinges the other way round
                    Vector3 side = palm.sqrMagnitude > 1e-12f ? palm : closeTo;
                    axis = Vector3.Dot(Vector3.Cross(hingeOn, along), side) < 0f ? -hingeOn : hingeOn;
                }
            }
            if (axis.sqrMagnitude < 1e-12f)
            {
                return;
            }
            axis.Normalize();
            bones.Add(knuckle);
            axes.Add(knuckle.InverseTransformDirection(axis));
            share.Add(amount);
            if (tip != null)
            {
                bones.Add(tip);
                axes.Add(tip.InverseTransformDirection(axis));
                share.Add(amount * tipMore);
            }
        }

        Add(f1, f2, thumbTip, 1f, true);
        Add(r1, r2, thumbTip, 1f, true);
        Add(t1, t2, fingersMid, -1f, false);
        curled = bones.ToArray();
        hinge = axes.ToArray();
        curlOf = share.ToArray();
        animated = new Quaternion[curled.Length];
        wrote = new Quaternion[curled.Length];
        for (int i = 0; i < curled.Length; i++)
        {
            animated[i] = curled[i].localRotation;
            wrote[i] = new Quaternion(0f, 0f, 0f, 0f);
        }
        curlReady = curled.Length > 0;
    }

    // A point past b, as far again as b is from a (where a finger's last bone ends).
    private static Vector3 Past(Transform a, Transform b)
    {
        if (a == null)
        {
            return b.position;
        }
        return b.position + (b.position - a.position) * 0.6f;
    }

    private static void Spring(ref float v, ref float vel, float target, float dt)
    {
        const float k = 18f;
        vel += (k * k * (target - v) - 2f * 0.8f * k * vel) * dt;
        v = Mathf.Clamp(v + vel * dt, -0.2f, 1.2f);
    }

    private void LateUpdate()
    {
        if (!curlReady || Time.frameCount == startFrame)
        {
            return;
        }
        float dt = Time.deltaTime;
        float g = hand != null ? Mathf.Max(hand.grip, hand.gripOverride) : 0f;
        float th = hand != null ? hand.thumbPress : 0f;
        if (demo)
        {
            g = 0.2f;
            th = 0f;
        }
        Spring(ref grip, ref gripVel, g, dt);
        Spring(ref thumb, ref thumbVel, th, dt);
        atRest = Mathf.MoveTowards(atRest, phase == Phase.Rest ? 1f : 0f, dt * 6f);
        for (int i = 0; i < curled.Length; i++)
        {
            Transform b = curled[i];
            if (b == null)
            {
                continue;
            }
            // The pose under the curl: the Animator's, this frame, or (when it didn't write the
            // bone, its Saw layer out) the last one it gave.
            Quaternion now = b.localRotation;
            if (now != wrote[i])
            {
                animated[i] = now;
            }
            float amount = curlOf[i];
            float degrees = amount < 0f ? -amount * thumbCurl * thumb : amount * fingerCurl * grip;
            Quaternion q = animated[i] * Quaternion.AngleAxis(degrees * atRest, hinge[i]);
            b.localRotation = q;
            wrote[i] = q;
        }
    }

    private void OnDestroy()
    {
        if (Mine == this) Mine = null;
        Hush();
    }
}
