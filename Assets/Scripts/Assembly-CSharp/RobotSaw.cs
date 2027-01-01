// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RobotSaw: the Robot monster's right hand, which turns into a chainsaw. Rebuilt from the decompiled build
// (ISIL + ARM64 of the shipped RobotSaw), method by method.
// Held trigger: Deploy (the hand turns out), then Spin (looped for as long as it's held); let go while
// spinning: Retract. Let go part-way out, the deploy plays backwards (foldBackSpeed times as fast) and, held
// again as the retract folds, the deploy takes over from the same pose (takeOverAt). The Animator's Saw
// layer plays the phase's state at its normalized time (SawTime).
// Sounds: two crossfaded "Mechanism" voices for the hand turning out / back, the motor ("Running") and its
// cut sound ("Cutting") equal-power crossfaded while the saw's in someone (GillaSawHits.Sawing, or a bite
// from the network: Bit). Heard only on your side of the backrooms, not from the shop rooms or through a
// monster-dread wall, muffled (low-pass) when a wall's between. On a stand (keepOut) it's silent.
// At rest its fingers curl with the grip and the thumb with A/B (built a few frames in, once at rest).
// Only the robot you play in first person saws anyone (GillaSawHits is added to it alone).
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
    [Tooltip("(s into the deploy) When the motor starts, held; up to full in Spin Up s.")]
    public float motorAt = 1.1f;
    [Tooltip("(s into the deploy) When the motor starts, held; up to full in Spin Up s.")]
    public float spinUp = 0.25f;
    [Tooltip("Let go: the motor's gone in Brake Seconds, its pitch dropping to Brake Pitch as it goes.")]
    public float brakeSeconds = 0.2f;
    [Tooltip("Let go: the motor's gone in Brake Seconds, its pitch dropping to Brake Pitch as it goes.")]
    public float brakePitch = 0.7f;
    [Tooltip("How loud its mechanism is, and the saw running (0 to 1).")]
    public float mechVolume = 0.85f;
    [Tooltip("How loud its mechanism is, and the saw running (0 to 1).")]
    public float motorVolume = 0.85f;
    [Tooltip("(m) How far it carries.")]
    public float range = 40f;
    [Tooltip("On show (demo): this much as loud, and heard only this far (m).")]
    public float demoVolume = 0.3f;
    [Tooltip("On show (demo): this much as loud, and heard only this far (m).")]
    public float demoRange = 8f;

    private AudioSource[] mech;
    private AudioSource run;
    private AudioSource cut;
    private AudioLowPassFilter[] lows;
    private readonly float[] mechGain = new float[2];
    private readonly float[] mechWant = new float[2];
    private int mechNow;
    private int way;
    private float motorGain;
    private float brakeFrom = 1f;
    private float cutMix;
    private float bitUntil = -1f;
    private float nextHear;
    private float heard;
    private float heardTo;
    private float muffle;
    private float muffleTo;
    private bool motorOn;
    private bool braking;
    private bool voicesForDemo;
    private AudioClip mechLater;
    private float mechLaterFrom;
    private float mechLaterAt;
    private GillaSawHits hits;
    private static AnimationCurve fall;
    private static AnimationCurve wet;
    private static AudioListener ears;
    public static readonly string[] States = { "Rest", "Deploy", "Spin", "Retract" };

    [Tooltip("The robot's Animator (on this object), with its Saw layer.")]
    public Animator animator;
    [Tooltip("The clips' lengths (s).")]
    public float deploySeconds = 1.85f;
    [Tooltip("The clips' lengths (s).")]
    public float spinSeconds = 0.5f;
    [Tooltip("The clips' lengths (s).")]
    public float retractSeconds = 1.6666667f;
    [Tooltip("Let go part-way out, the deploy plays back this many times as fast as it came out.")]
    public float foldBackSpeed = 1.25f;
    [Tooltip("The retract's fold: where it starts (s), how long it takes (s), and the deploy's frame it folds back from, of the deploy's all.")]
    public float foldStarts = 0.7f;
    [Tooltip("The retract's fold: where it starts (s), how long it takes (s), and the deploy's frame it folds back from, of the deploy's all.")]
    public float foldSeconds = 0.96666676f;
    [Tooltip("The retract's fold: where it starts (s), how long it takes (s), and the deploy's frame it folds back from, of the deploy's all.")]
    public float foldFrom = 62f;
    [Tooltip("The retract's fold: where it starts (s), how long it takes (s), and the deploy's frame it folds back from, of the deploy's all.")]
    public float deployFrames = 96f;
    [Tooltip("Held again as it folds: the deploy carries on from the same pose once the fold's at or under this frame.")]
    public float takeOverAt = 46f;
    [Tooltip("On show: out, running, away, over and over, with no trigger.")]
    public bool demo;
    [Tooltip("On show on a stand: the saw out and kept out, as if held (silent).")]
    public bool keepOut;
    [Tooltip("At rest, how far its fingers curl with the grip and its thumb with A or B (degrees; the tip joints take Tip More of that).")]
    public float fingerCurl = 55f;
    [Tooltip("At rest, how far its fingers curl with the grip and its thumb with A or B (degrees; the tip joints take Tip More of that).")]
    public float thumbCurl = 40f;
    [Tooltip("At rest, how far its fingers curl with the grip and its thumb with A or B (degrees; the tip joints take Tip More of that).")]
    public float tipMore = 1.25f;
    // RECOVERY: kept for the scene's serialized data (not in build; unused).
    [SerializeField]
    private bool restHandWhileOut = false;

    // Tests: the trigger, 0 to 1 (below 0: the real one).
    public static float TestTrigger = -1f;

    private Phase phase;
    private float t;
    private bool held;
    private int layer = -1;
    private int playing;
    private HandPoser hand;
    private Transform[] curled;
    private Vector3[] hinge;
    private Quaternion[] animated;
    private Quaternion[] wrote;
    private float grip;
    private float gripVel;
    private float thumb;
    private float thumbVel;
    private float atRest = 1f;
    private bool curlReady;
    private int startFrame;
    private static readonly int TimeId = Animator.StringToHash("SawTime");
    private static readonly int[] StateIds =
    {
        Animator.StringToHash(States[0]), Animator.StringToHash(States[1]),
        Animator.StringToHash(States[2]), Animator.StringToHash(States[3])
    };

    // RECOVERY: kept for project callers (not in build): the saw of the robot you play in first person
    // (set in Start where the build adds GillaSawHits), and whether it's out.
    public static RobotSaw Mine { get; private set; }

    // RECOVERY: kept for project callers (not in build).
    public static bool MineOut
    {
        get { return Mine != null && Mine.isActiveAndEnabled && Mine.phase != Phase.Rest; }
    }

    // The saw's bitten into someone (from the network): its cut sound for a moment.
    public void Bit()
    {
        bitUntil = Time.time + 0.35f;
    }

    public AudioClip MechPlaying
    {
        get
        {
            if (mech == null)
            {
                return null;
            }
            if (!mech[mechNow].isPlaying || mechWant[mechNow] <= 0f)
            {
                return null;
            }
            return mech[mechNow].clip;
        }
    }

    public float MechTime
    {
        get
        {
            if (mech == null)
            {
                return 0f;
            }
            return mech[mechNow].time;
        }
    }

    public bool MotorRunning
    {
        get { return motorOn && run != null && run.isPlaying; }
    }

    public float MotorLevel
    {
        get { return motorGain; }
    }

    public bool Braking
    {
        get { return braking && run != null && run.isPlaying; }
    }

    public bool MotorHeard
    {
        get
        {
            if (run == null)
            {
                return false;
            }
            if (!run.isPlaying && !cut.isPlaying)
            {
                return false;
            }
            return motorGain > 0f;
        }
    }

    public float CutShare
    {
        get { return cutMix; }
    }

    private void OnDisable()
    {
        Hush();
    }

    // ---- sounds ----------------------------------------------------------------------------------

    private void Sounds(Phase was, float dt)
    {
        if (deploySound == null && retractSound == null && motorRun == null)
        {
            return;
        }
        if (keepOut)
        {
            Hush();
            return;
        }
        if (mech == null)
        {
            MakeVoices();
        }

        // The mechanism: the deploy's sound going out (from where it's got to), the retract's going back
        // (let go part-way out: from the retract's matching pose), and the retract's from a full spin.
        int nowWay;
        if (phase == Phase.Deploy)
        {
            int want = held ? 1 : -1;
            if (was == Phase.Deploy && want == way)
            {
                nowWay = want;
            }
            else if (held)
            {
                Mech(deploySound, t, 0f);
                nowWay = 1;
            }
            else
            {
                FoldingBack(t);
                nowWay = -1;
            }
        }
        else
        {
            if (was == Phase.Spin && phase == Phase.Retract)
            {
                Mech(retractSound, 0f, 0f);
            }
            nowWay = 0;
        }
        way = nowWay;
        if (mechLater != null && Time.time >= mechLaterAt)
        {
            AudioClip later = mechLater;
            mechLater = null;
            Mech(later, mechLaterFrom, 0f);
        }

        // The motor: on while held and the chain's running; let go, it brakes.
        if (held && (phase == Phase.Spin || (phase == Phase.Deploy && t >= motorAt)))
        {
            if (!motorOn)
            {
                MotorOn();
            }
        }
        else if (motorOn)
        {
            MotorOff();
        }
        float rate = motorOn ? spinUp : brakeSeconds;
        motorGain = Mathf.MoveTowards(motorGain, motorOn ? 1f : 0f, dt / Mathf.Max(rate, 0.01f));
        if (!motorOn && motorGain <= 0f && (run.isPlaying || cut.isPlaying))
        {
            run.Stop();
            cut.Stop();
            braking = false;
        }

        // In someone: the cut sound in the running's place.
        bool biting = (hits != null && hits.Sawing != null) || Time.time < bitUntil;
        float cutWant = biting && motorOn && motorCut != null ? 1f : 0f;
        cutMix = Mathf.MoveTowards(cutMix, cutWant, dt / 0.08f);

        for (int i = 0; i < 2; i++)
        {
            mechGain[i] = Mathf.MoveTowards(mechGain[i], mechWant[i], dt / 0.04f);
            if (mechGain[i] <= 0f && mech[i].isPlaying)
            {
                mech[i].Stop();
            }
        }

        if (Time.time >= nextHear)
        {
            nextHear = Time.time + 0.2f;
            Hear();
        }
        heard = Mathf.MoveTowards(heard, heardTo, dt / 0.1f);
        muffle = Mathf.MoveTowards(muffle, muffleTo, dt * 4f);
        if (voicesForDemo != demo)
        {
            Reach();
        }
        float vol = demo ? demoVolume : 1f;
        float m = Mathf.Clamp01(muffle);
        // equal-power crossfade, running to cutting
        float a = cutMix * Mathf.PI * 0.5f;
        float runShare = Mathf.Cos(a);
        float cutShare = Mathf.Sin(a);
        float k = heard * vol * (1f + m * -0.2f);
        mech[0].volume = k * mechVolume * mechGain[0];
        mech[1].volume = k * mechVolume * mechGain[1];
        run.volume = runShare * (motorGain * (k * motorVolume));
        cut.volume = cutShare * (motorGain * (k * motorVolume));

        float pitch;
        if (braking)
        {
            float f = Mathf.Clamp01(motorGain / Mathf.Max(brakeFrom, 0.01f));
            pitch = brakePitch + (1f - brakePitch) * f;
        }
        else
        {
            pitch = 1f;
        }
        run.pitch = pitch;
        if (!braking)
        {
            // the cut wavers a little as it bogs in
            pitch = 1f + (Mathf.PerlinNoise(Time.time * 2.3f, 0.37f) - 0.5f) * 0.07f;
        }
        cut.pitch = pitch;

        float cutoff = 22000f + Mathf.Clamp01(muffle) * -21400f;
        foreach (AudioLowPassFilter lp in lows)
        {
            lp.enabled = muffle > 0.01f;
            lp.cutoffFrequency = cutoff;
        }
    }

    // Let go part-way out: the retract's sound from where its fold is at the same pose, or, if it was out
    // past the fold's start, from the fold's start once the deploy's played back that far.
    private void FoldingBack(float from)
    {
        float frame = deployFrames * (from / Mathf.Max(deploySeconds, 0.001f));
        if (frame > foldFrom)
        {
            float delay = deploySeconds * ((frame - foldFrom) / deployFrames) / Mathf.Max(foldBackSpeed, 0.1f);
            Mech(retractSound, foldStarts, delay);
            return;
        }
        Mech(retractSound, foldStarts + (1f - frame / foldFrom) * foldSeconds, 0f);
    }

    private void Mech(AudioClip clip, float from, float delay)
    {
        mechWant[mechNow] = 0f;
        mechLater = null;
        if (clip == null || clip.length <= from)
        {
            return;
        }
        if (delay > 0f)
        {
            mechLater = clip;
            mechLaterFrom = from;
            mechLaterAt = Time.time + delay;
            return;
        }
        mechNow = 1 - mechNow;
        AudioSource s = mech[mechNow];
        s.Stop();
        s.clip = clip;
        s.time = from < 0f ? 0f : from;
        s.Play();
        mechWant[mechNow] = 1f;
        mechGain[mechNow] = 1f;
    }

    private void MotorOn()
    {
        if (motorRun == null)
        {
            return;
        }
        motorOn = true;
        braking = false;
        if (run.isPlaying)
        {
            return;
        }
        run.clip = motorRun;
        run.time = Random.Range(0f, motorRun.length * 0.98f);
        run.Play();
        if (motorCut == null)
        {
            return;
        }
        cut.clip = motorCut;
        cut.time = Random.Range(0f, motorCut.length * 0.98f);
        cut.Play();
    }

    private void MotorOff()
    {
        motorOn = false;
        braking = true;
        brakeFrom = Mathf.Max(motorGain, 0.01f);
    }

    private void Hush()
    {
        if (mech == null)
        {
            return;
        }
        foreach (AudioSource s in mech)
        {
            s.Stop();
        }
        run.Stop();
        cut.Stop();
        mechWant[0] = 0f;
        mechWant[1] = 0f;
        mechGain[0] = 0f;
        mechGain[1] = 0f;
        mechLater = null;
        cutMix = 0f;
        motorGain = 0f;
        motorOn = false;
        braking = false;
        way = 0;
    }

    private void MakeVoices()
    {
        Transform at = null;
        int made = 0;
        if (fall == null)
        {
            fall = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.035f, 1f),
                new Keyframe(0.18f, 0.35f),
                new Keyframe(0.45f, 0.12f),
                new Keyframe(0.78f, 0.04f),
                new Keyframe(1f, 0f));
        }
        if (wet == null)
        {
            wet = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.25f, 1.1f),
                new Keyframe(1f, 1.1f));
        }
        // From the saw's sprocket (else the hand).
        at = transform;
        foreach (Transform c in GetComponentsInChildren<Transform>(true))
        {
            if (c.name == "saw_sprocket")
            {
                at = c;
                break;
            }
            if (c.name == "hand_R")
            {
                at = c;
            }
        }
        if (hits == null)
        {
            hits = GetComponent<GillaSawHits>();
        }
        lows = new AudioLowPassFilter[4];

        AudioSource Voice(string name, bool loop, int priority)
        {
            GameObject go = new GameObject("RobotSaw_" + name);
            go.transform.SetParent(at, false);
            AudioSource s = go.AddComponent<AudioSource>();
            GillaAudioVolume.Route(s, GillaAudioVolume.Kind.Sfx);
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.priority = priority;
            s.rolloffMode = AudioRolloffMode.Custom;
            s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, fall);
            s.SetCustomCurve(AudioSourceCurveType.ReverbZoneMix, wet);
            s.volume = 0f;
            AudioLowPassFilter lp = go.AddComponent<AudioLowPassFilter>();
            lp.enabled = false;
            lows[made++] = lp;
            return s;
        }

        AudioSource[] voices = new AudioSource[2];
        voices[0] = Voice("Mechanism", false, 100);
        voices[1] = Voice("Mechanism2", false, 100);
        mech = voices;
        run = Voice("Running", true, 64);
        cut = Voice("Cutting", true, 64);
        Reach();
    }

    // How far it carries (less on show).
    private void Reach()
    {
        voicesForDemo = demo;
        AudioSource[] all = { mech[0], mech[1], run, cut };
        foreach (AudioSource s in all)
        {
            s.maxDistance = demo ? demoRange : range;
        }
    }

    // Whether it's heard here, and through a wall.
    private void Hear()
    {
        if (ears == null || !ears.isActiveAndEnabled)
        {
            ears = FindAnyObjectByType<AudioListener>();
        }
        Vector3 at = run.transform.position;
        heardTo = 1f;
        muffleTo = 0f;
        if (!GillaBackroomsSwitch.OnYourSide(at))
        {
            heardTo = 0f;
            return;
        }
        if (ears == null)
        {
            return;
        }
        Vector3 ear = ears.transform.position;
        if (ShopRooms.Holds(ear) || MonsterDread.ShutOut(ear, at))
        {
            heardTo = 0f;
            return;
        }
        if ((ear - at).sqrMagnitude < 1f)
        {
            return;
        }
        Transform self = transform.root;

        bool Blocked(Vector3 a, Vector3 b)
        {
            // layers 2, 8, 9, 10 and 12 left out (-5893 = ~0x1704), triggers ignored
            RaycastHit hit;
            return Physics.Linecast(a, b, out hit, -5893, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(self);
        }

        Vector3 from = at + Vector3.up * 0.1f;
        muffleTo = Blocked(ear, from) ? 1f : (Blocked(from, ear) ? 1f : 0f);
    }

    public Phase Now
    {
        get { return phase; }
    }

    // How far into this phase it is (s).
    public float Into
    {
        get { return t; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        TestTrigger = -1f;
    }

    private void Start()
    {
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }
        if (animator != null)
        {
            layer = animator.GetLayerIndex("Saw");
        }
        foreach (HandPoser p in GetComponents<HandPoser>())
        {
            if (p.node == XRNode.RightHand)
            {
                hand = p;
            }
        }
        // The robot you play in first person saws.
        MonsterAvatar avatar = GetComponentInParent<MonsterAvatar>();
        if (avatar != null && avatar.firstPerson)
        {
            if (GetComponent<GillaSawHits>() == null)
            {
                gameObject.AddComponent<GillaSawHits>().saw = this;
            }
            Mine = this; // RECOVERY: kept for project callers (not in build)
        }
        hits = GetComponent<GillaSawHits>();
        startFrame = Time.frameCount;
    }

    private void OnEnable()
    {
        playing = 0;
        held = false;
        phase = Phase.Rest;
        t = 0f;
    }

    // The trigger, 0 to 1: the test's, on a stand held, the demo's own, or the hand's.
    private float Trigger()
    {
        if (TestTrigger >= 0f)
        {
            return TestTrigger;
        }
        if (keepOut)
        {
            return 1f;
        }
        if (demo)
        {
            // an 8 s loop: held from 1.2 s to 5.6 s
            float c = Mathf.Repeat(Time.time, 8f);
            if (c < 1.2f)
            {
                return 0f;
            }
            return c < 5.6f ? 1f : 0f;
        }
        return hand != null ? hand.trigger : 0f;
    }

    private void Update()
    {
        if (animator == null || layer < 0 || !animator.isActiveAndEnabled || !animator.isInitialized)
        {
            return;
        }
        float dt = Time.deltaTime;
        float pull = Trigger();
        Phase was = phase;
        held = held ? pull > 0.35f : pull > 0.6f;
        switch (was)
        {
            case Phase.Rest:
                if (held)
                {
                    Go(Phase.Deploy, 0f);
                }
                break;
            case Phase.Deploy:
                // let go part-way: the deploy plays back
                t += held ? dt : -(dt * foldBackSpeed);
                if (t >= deploySeconds)
                {
                    Go(Phase.Spin, Mathf.Repeat(t - deploySeconds, spinSeconds));
                }
                else if (t <= 0f)
                {
                    Go(Phase.Rest, 0f);
                }
                break;
            case Phase.Spin:
                if (held)
                {
                    t = Mathf.Repeat(t + dt, spinSeconds);
                }
                else
                {
                    Go(Phase.Retract, 0f);
                }
                break;
            case Phase.Retract:
                t += dt;
                float f = FoldFrame(t);
                if (held && f <= takeOverAt)
                {
                    Go(Phase.Deploy, f / deployFrames * deploySeconds);
                }
                else if (t >= retractSeconds)
                {
                    Go(held ? Phase.Deploy : Phase.Rest, 0f);
                }
                break;
        }
        Show();
        Sounds(was, dt);
    }

    // The deploy's frame this far into the retract is at: out (no frame) till its fold starts, then back to 0.
    private float FoldFrame(float s)
    {
        if (s < foldStarts)
        {
            return float.MaxValue;
        }
        return foldFrom * (1f - Mathf.Clamp01((s - foldStarts) / Mathf.Max(foldSeconds, 0.001f)));
    }

    private void Go(Phase p, float at)
    {
        phase = p;
        t = at;
    }

    // ---- the hand's fingers at rest ----------------------------------------------------------------

    private void LateUpdate()
    {
        if (animator == null || !animator.isInitialized)
        {
            return;
        }
        if (!curlReady)
        {
            // built once at rest, a few frames in (the Animator's pose settled)
            if (phase != Phase.Rest || Time.frameCount < startFrame + 3)
            {
                return;
            }
            BuildCurl();
        }
        if (curled == null)
        {
            return;
        }
        float dt = Time.deltaTime;
        atRest = Mathf.MoveTowards(atRest, phase == Phase.Rest ? 1f : 0f, dt * 12f);
        float g = 0f;
        float th = 0f;
        if (hand != null && !demo)
        {
            g = hand.grip;
            th = hand.thumbPress;
        }
        Spring(ref grip, ref gripVel, g, dt);
        Spring(ref thumb, ref thumbVel, th, dt);
        for (int i = 0; i < curled.Length; i++)
        {
            Transform b = curled[i];
            // The pose under the curl: the Animator's, when it wrote the bone this frame.
            Quaternion now = b.localRotation;
            if (Quaternion.Dot(now, wrote[i]) <= 0.999999f)
            {
                animated[i] = b.localRotation;
            }
            // 0-3 the fingers (knuckle, tip, knuckle, tip), 4-5 the thumb
            float amount = i > 3 ? thumb * thumbCurl : grip * fingerCurl;
            float tip = i % 2 == 1 ? tipMore : 1f;
            Quaternion q = animated[i] * Quaternion.AngleAxis(amount * tip * atRest, hinge[i]);
            b.localRotation = q;
            wrote[i] = q;
        }
    }

    // The saw hand's two fingers (front F and rear R, knuckle and tip) and its thumb. The fingers hinge on
    // their knuckle line (front knuckle to rear, square to the way each points), the thumb square to the
    // way it points and the way to a spot ahead of the palm; each turned whichever way closes it (the
    // fingers forward along the shell, the thumb toward that spot).
    private void BuildCurl()
    {
        curlReady = true;
        Transform f1 = Bone("saw_finger_F1");
        Transform f2 = Bone("saw_finger_F2");
        Transform r1 = Bone("saw_finger_R1");
        Transform r2 = Bone("saw_finger_R2");
        Transform t1 = Bone("saw_thumb_1");
        Transform t2 = Bone("saw_thumb_2");
        Transform shellF = Bone("saw_shell_F");
        Transform shellB = Bone("saw_shell_B");
        Transform handR = Bone("hand_R");
        if (f1 == null || f2 == null || r1 == null || r2 == null || t1 == null || t2 == null || shellF == null || shellB == null || handR == null)
        {
            return;
        }
        Vector3 fwd = (shellF.position - shellB.position).normalized;
        Vector3 f1At = f1.position;
        Vector3 r1At = r1.position;
        Vector3 mid = (f1.position + r1.position) * 0.5f;
        Vector3 palm = handR.position;
        float size = Vector3.Distance(handR.position, mid);
        curled = new Transform[6] { f1, f2, r1, r2, t1, t2 };
        // where each bone points to
        Vector3[] ends = new Vector3[6];
        ends[0] = f2.position;
        ends[1] = Past(f1, f2);
        ends[2] = r2.position;
        ends[3] = Past(r1, r2);
        ends[4] = t2.position;
        ends[5] = Past(t1, t2);
        hinge = new Vector3[curled.Length];
        animated = new Quaternion[curled.Length];
        wrote = new Quaternion[curled.Length];
        Vector3 knuckles = f1At - r1At;
        // the spot the thumb closes toward: past the knuckles' middle, ahead along the shell
        Vector3 toward = palm + (mid - palm) * 0.55f + fwd * size * 0.6f;
        for (int i = 0; i < curled.Length; i++)
        {
            Transform b = curled[i];
            Vector3 along = ends[i] - b.position;
            Vector3 axis;
            if (i <= 3)
            {
                axis = Vector3.ProjectOnPlane(knuckles, along);
            }
            else
            {
                axis = Vector3.Cross(along, toward - b.position);
            }
            if (axis.sqrMagnitude < 1e-10f)
            {
                axis = Vector3.Cross(along, fwd);
            }
            axis.Normalize();
            Vector3 turned = Quaternion.AngleAxis(30f, axis) * along - along;
            bool flip;
            if (i < 4)
            {
                flip = Vector3.Dot(fwd, turned) <= 0f;
            }
            else
            {
                float closer = Vector3.Distance(b.position + along + turned, toward);
                float other = Vector3.Distance(b.position + along - turned, toward);
                flip = !(closer < other);
            }
            if (flip)
            {
                axis = -axis;
            }
            hinge[i] = b.InverseTransformDirection(axis);
            Quaternion q = b.localRotation;
            wrote[i] = q;
            animated[i] = q;
        }

        Transform Bone(string n)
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

        // A point past b, as far again as b is from a (where a finger's last bone ends).
        static Vector3 Past(Transform a, Transform b)
        {
            return b.position + (b.position - a.position);
        }
    }

    private static void Spring(ref float v, ref float vel, float target, float dt)
    {
        vel += ((target - v) * 289f + vel * -22.1f) * dt;
        v = Mathf.Clamp(v + vel * dt, -0.25f, 1.25f);
    }

    public float FingersCurled
    {
        get { return grip * atRest; }
    }

    // The Animator's Saw layer: the phase's state, at its normalized time (the spin's wrapped).
    private void Show()
    {
        int state = StateIds[(int)phase];
        float len;
        switch (phase)
        {
            case Phase.Deploy:
                len = deploySeconds;
                break;
            case Phase.Spin:
                len = spinSeconds;
                break;
            case Phase.Retract:
                len = retractSeconds;
                break;
            default:
                len = 1f;
                break;
        }
        float n = phase == Phase.Rest ? 0f : Mathf.Clamp01(t / Mathf.Max(len, 0.001f));
        if (n >= 1f && phase == Phase.Spin)
        {
            n = 0f;
        }
        if (playing != state || animator.GetCurrentAnimatorStateInfo(layer).shortNameHash != state)
        {
            animator.Play(state, layer, n);
            playing = state;
        }
        animator.SetFloat(TimeId, n);
    }
}
