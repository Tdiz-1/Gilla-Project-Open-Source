// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source), brought up to the shipped
// build's (its metadata; no method bodies survived):
//  - it stands like an ape on its paws (Stance / StepPaw: its hands planted on the floor, stepping as it's
//    moved, hanging when there's no floor in reach), measured from its own avatar (MeasureStance);
//  - it can be pushed: hands that touch it (yours and every ape's: Touches) push it about and turn it,
//    on the headset that owns it (Simulate: sliding on the floor, falling off ledges); another headset
//    shows your own hand's push at once (Predict) and smooths the owner's (Render); Shove knocks it;
//  - saws bite into it and through it (SawBite / SawThrough), doors cut it in two (CutByDoor), things
//    crush it (Crush), a monster bites its head off (Bitten): all for everyone, by its own RPCs;
//  - a player with too many dummies about has the extras left out here (Judge / Allow).
// Offline (no runner) everything just happens here.
using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using Random = UnityEngine.Random;

[DefaultExecutionOrder(86)]
public partial class GillaDummy : NetworkBehaviour
{
    private enum Mode
    {
        Standing = 0,
        Held = 1,
        Eaten = 2,
        Gone = 3
    }

    [Tooltip("Where its eyes are and its hands: what its ape is laid on (ApeAvatarDriver).")]
    public Transform head;
    [Tooltip("Where its eyes are and its hands: what its ape is laid on (ApeAvatarDriver).")]
    public Transform leftHand;
    [Tooltip("Where its eyes are and its hands: what its ape is laid on (ApeAvatarDriver).")]
    public Transform rightHand;
    public Dismemberment tearing;
    public ApeColor colour;
    [Tooltip("Its eyes over the floor, stood (m).")]
    public float eyeHeight = 1.2f;
    public static readonly List<GillaDummy> All = new List<GillaDummy>();
    private const int FirstBody = 50000;
    private const float EyesOverHand = 0.36f;
    private const float ThrownDies = 4f;
    private const float GoneAfter = 1.5f;
    private static int offline;
    private static readonly Color[] Furs = new[] { new Color(0.85f, 0.32f, 0.1f, 1f), new Color(0.2f, 0.45f, 0.95f, 1f), new Color(0.75f, 0.1f, 0.12f, 1f), new Color(0.25f, 0.7f, 0.2f, 1f), new Color(0.55f, 0.2f, 0.8f, 1f), new Color(0.95f, 0.75f, 0.1f, 1f), new Color(0.1f, 0.65f, 0.7f, 1f), new Color(0.9f, 0.9f, 0.9f, 1f) };
    private Mode mode;
    private PlayerRef holder;
    private Vector3 heldEyes;
    private bool holderRight;
    private MonsterBrain eater;
    private float eatenAt;
    private float biteAt = -1f;
    private float goneAt;
    internal int hits;
    private int offlineBody;
    private Quaternion standFacing = Quaternion.identity;
    private float phase;
    private bool paintPending;
    // How it's moving (the owner's: pushed, falling; another headset's: your own hand's push, shown).
    private Vector3 vel;
    private float yawVel;
    private Vector3 predict;
    private Vector3 shown;
    private Vector3 shownVel;
    private Vector3 headAt;
    private Vector3 headSmooth;
    private bool shownSet;
    // Its stance, measured from its avatar: its eyes over the floor, its arms' reach, its shoulders
    // (from its eyes, facing forward), how high its palms are over the floor, its palms turned down.
    private float stanceH;
    private float reach;
    private Vector3 shoulderL;
    private Vector3 shoulderR;
    private float palmUp;
    private Quaternion palmDownL = Quaternion.identity;
    private Quaternion palmDownR = Quaternion.identity;
    private Paw pawL;
    private Paw pawR;
    // Whether it's let be here (its owner hasn't too many: Judge), and when that was last looked at.
    private bool allowed;
    private bool refused;
    private float ownerAskedAt = -10f;
    private bool blown;
    private const int Solid = -5893;

    [Networked]
    private int Rgb { get; set; }

    private bool Live
    {
        get
        {
            if (Object == null)
            {
                return false;
            }
            NetworkObject obj = Object;
            if (!obj.Runner)
            {
                return false;
            }
            return obj.Runner.Exists(obj);
        }
    }

    public bool Mine
    {
        get
        {
            if (!Live)
            {
                return true;
            }
            return Object.HasStateAuthority;
        }
    }

    public bool Standing
    {
        get { return mode == Mode.Standing; }
    }

    public bool Alive
    {
        get
        {
            if (mode == Mode.Gone || refused)
            {
                return false;
            }
            return !blown;
        }
    }

    public int Hits
    {
        get { return hits; }
    }

    public int BodyId
    {
        get
        {
            if (!Live)
            {
                return offlineBody;
            }
            if (!Object.Id.IsValid)
            {
                return FirstBody;
            }
            return (int)(Object.Id.Raw % 40000u) + FirstBody;
        }
    }

    public Vector3 Middle
    {
        get
        {
            if (head != null)
            {
                return head.position + Vector3.down * EyesOverHand;
            }
            return transform.position + Vector3.up;
        }
    }

    public bool IsTorn(ApePart part)
    {
        if (tearing != null)
        {
            return tearing.IsTorn(part);
        }
        return false;
    }

    public bool HeldBy(PlayerRef who, bool right)
    {
        if (mode == Mode.Held && holder.RawEncoded == who.RawEncoded)
        {
            return holderRight == right;
        }
        return false;
    }

    private void Awake()
    {
        int n = offline;
        offline = n + 1;
        offlineBody = n % 9000 + 90000;
        standFacing = Flat(transform.rotation);
        phase = Random.Range(0f, 10f);
        MeasureStance();
        if (tearing != null)
        {
            GillaRip.Prepare(tearing);
        }
    }

    // Its stance from its own avatar, as it's made (the rest pose): its arms' length, where its shoulders
    // are from its eyes, how its driver holds a hand (its pitch) so a palm can be laid flat.
    private void MeasureStance()
    {
        stanceH = Mathf.Max(eyeHeight, 0.3f);
        reach = 0.75f;
        shoulderL = new Vector3(-0.22f, -0.3f, -0.05f);
        shoulderR = new Vector3(0.22f, -0.3f, -0.05f);
        palmUp = 0.03f;
        float pitch = 60f;
        ApeAvatarDriver driver = GetComponentInChildren<ApeAvatarDriver>(true);
        if (driver != null)
        {
            pitch = driver.handPitch;
            stretch = Mathf.Clamp(driver.maxStretch * 0.75f, 1.1f, 1.8f);
            palmUp = Mathf.Clamp(driver.handDepth, 0.005f, 0.08f);
            Vector3 eyes = head != null ? head.position : transform.position + Vector3.up * stanceH;
            if (driver.eyeL != null && driver.eyeR != null)
            {
                eyes = (driver.eyeL.position + driver.eyeR.position) * 0.5f;
            }
            Quaternion back = Quaternion.Inverse(Flat(transform.rotation));
            float scale = Mathf.Max(transform.lossyScale.y, 0.01f);
            if (driver.upperArmL != null)
            {
                shoulderL = back * (driver.upperArmL.position - eyes) / scale;
            }
            if (driver.upperArmR != null)
            {
                shoulderR = back * (driver.upperArmR.position - eyes) / scale;
            }
            float l = ArmLength(driver.upperArmL, driver.forearmL, driver.handL);
            float r = ArmLength(driver.upperArmR, driver.forearmR, driver.handR);
            float arm = Mathf.Max(l, r) / scale;
            if (arm > 0.1f)
            {
                reach = arm;
            }
        }
        // A palm flat on the floor, its fingers forward: the hand's target turned so its driver's
        // controller frame (fingers pitched down, palm to the side) lays the palm down.
        float p = pitch * Mathf.Deg2Rad;
        Vector3 f = Vector3.forward;
        Vector3 sideL = Vector3.right;
        Vector3 sideR = Vector3.left;
        palmDownL = Quaternion.LookRotation(f * Mathf.Cos(p) + sideL * Mathf.Sin(p), -f * Mathf.Sin(p) + sideL * Mathf.Cos(p));
        palmDownR = Quaternion.LookRotation(f * Mathf.Cos(p) + sideR * Mathf.Sin(p), -f * Mathf.Sin(p) + sideR * Mathf.Cos(p));
    }

    private static float ArmLength(Transform upper, Transform fore, Transform hand)
    {
        if (upper == null || fore == null || hand == null)
        {
            return 0f;
        }
        return Vector3.Distance(upper.position, fore.position) + Vector3.Distance(fore.position, hand.position);
    }

    // The yaw of a turn only (level).
    private static Quaternion Flat(Quaternion q)
    {
        Vector3 f = q * Vector3.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 1e-6f)
        {
            return Quaternion.identity;
        }
        return Quaternion.LookRotation(f.normalized, Vector3.up);
    }

    private void OnEnable()
    {
        if (!All.Contains(this))
        {
            All.Add(this);
        }
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private void Start()
    {
        if (Live)
        {
            return;
        }
        Color fur = Furs[Random.Range(0, Furs.Length)];
        if (colour != null)
        {
            colour.furColor = fur;
            paintPending = true;
        }
    }

    public override void Spawned()
    {
        standFacing = Flat(transform.rotation);
        shownSet = false;
        allowed = false;
        refused = false;
        ownerAskedAt = -10f;
        if (Object != null && Object.HasStateAuthority && Rgb == 0)
        {
            Color fur = Furs[Random.Range(0, Furs.Length)];
            int r = Mathf.RoundToInt(fur.r * 255f);
            int g = Mathf.RoundToInt(fur.g * 255f);
            int b = Mathf.RoundToInt(fur.b * 255f);
            Rgb = r << 16 | g << 8 | b | 0x1000000;
        }
        if (Rgb == 0)
        {
            return;
        }
        int rgb = Rgb;
        Paint(new Color((rgb >> 16 & 0xff) / 255f, (rgb >> 8 & 0xff) / 255f, (rgb & 0xff) / 255f, 1f));
    }

    // After the network has moved it (its NetworkTransform): another headset's copy is shown smoothly,
    // where its owner has it plus your own hand's push on it (predict).
    public override void Render()
    {
        if (Mine || mode != Mode.Standing)
        {
            return;
        }
        Vector3 want = transform.position + predict;
        if (!shownSet)
        {
            shown = want;
            shownVel = Vector3.zero;
            return;
        }
        if ((want - shown).sqrMagnitude > 4f)
        {
            shown = want;
            shownVel = Vector3.zero;
            return;
        }
        shown = Vector3.SmoothDamp(shown, want, ref shownVel, 0.06f, 30f, Time.deltaTime);
    }

    // Whether this dummy's let be here: a player's (its owner's) first few are; more than that (a
    // headset spawning them without end) are left out here, looked at again now and then.
    private void Judge()
    {
        if (!Live || Object == null || !Object.IsValid)
        {
            allowed = true;
            refused = false;
            return;
        }
        if (allowed && !refused)
        {
            return;
        }
        if (Time.time - ownerAskedAt < 2f)
        {
            return;
        }
        ownerAskedAt = Time.time;
        Allow(Object.StateAuthority, MostEach);
    }

    private const int MostEach = 12;

    private void Allow(PlayerRef by, int most)
    {
        int others = 0;
        for (int i = 0; i < All.Count; i++)
        {
            GillaDummy d = All[i];
            if (d == null || d == this || !d.allowed || d.refused || d.Object == null || !d.Object.IsValid)
            {
                continue;
            }
            if (d.Object.StateAuthority == by)
            {
                others++;
            }
        }
        bool ok = others < most;
        allowed = ok;
        if (ok == !refused)
        {
            return;
        }
        refused = !ok;
        if (tearing != null)
        {
            tearing.gameObject.SetActive(ok && mode != Mode.Gone);
        }
        if (refused)
        {
            GillaNetGuard.Refuse(this, "more than " + most + " dummies from one player");
        }
    }

    private void Paint(Color c)
    {
        if (colour != null)
        {
            colour.furColor = c;
            paintPending = true;
        }
    }

    public void Grab(PlayerRef by, bool right, Vector3 eyesFromHand)
    {
        if (!Live)
        {
            Grabbed(by, right, eyesFromHand);
            return;
        }
        RPC_Grab(by, right, eyesFromHand);
    }

    public void Release(Vector3 at, Vector3 velocity)
    {
        if (!Live)
        {
            Released(at, velocity);
            return;
        }
        RPC_Release(at, velocity);
    }

    public void Punch(GoreSection section, Vector3 point)
    {
        if (!Live)
        {
            Punched(section, point, true);
            return;
        }
        RPC_Punch((byte)section, point);
    }

    public void Wound(GoreSection section, Vector3 point)
    {
        if (!Live)
        {
            Punched(section, point, false);
            return;
        }
        RPC_Wound((byte)section, point);
    }

    public void Stab(GoreSection section, Vector3 point, float radius, byte does)
    {
        if (!Live)
        {
            Stabbed(section, point, radius, does);
            return;
        }
        RPC_Stab((byte)section, point, radius, does);
    }

    public void Tear(ApePart part)
    {
        if (!Live)
        {
            Torn(part);
            return;
        }
        RPC_Tear((byte)part);
    }

    public void Rip(PlayerRef by, byte seed, bool plusInRight, Quaternion rotRight, Quaternion rotLeft)
    {
        if (!Live)
        {
            Ripped(by, seed, plusInRight, rotRight, rotLeft);
            return;
        }
        RPC_Rip(by, seed, plusInRight, rotRight, rotLeft);
    }

    public void Blasted(Vector3 velocity, byte torn, bool apart = false)
    {
        byte seed = (byte)GillaRip.PickSeed();
        if (!Live)
        {
            Blown(velocity, torn, apart, seed);
            return;
        }
        RPC_Blasted(velocity, torn, apart, seed);
    }

    public void Eaten(MonsterBrain brain)
    {
        if (Live)
        {
            if (brain != null && brain.net != null && brain.net.Live)
            {
                RPC_Eaten(brain.net.Object.Id);
                return;
            }
        }
        if (mode == Mode.Standing && brain != null)
        {
            eater = brain;
            mode = Mode.Eaten;
            eatenAt = Time.time;
            biteAt = -1f;
        }
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Grab(PlayerRef by, NetworkBool right, Vector3 eyesFromHand, RpcInfo info = default)
    {
        if (!Real(eyesFromHand) || !Heard(info, 1))
        {
            return;
        }
        if (!info.IsInvokeLocal && info.Source != by)
        {
            GillaNetGuard.Ignore(this, "a grab for someone else", 2);
            return;
        }
        Grabbed(by, right, eyesFromHand);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Release(Vector3 at, Vector3 velocity, RpcInfo info = default)
    {
        if (!Real(at) || !Real(velocity) || !Heard(info, 1))
        {
            return;
        }
        Released(at, Vector3.ClampMagnitude(velocity, 30f));
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Punch(byte section, Vector3 point, RpcInfo info = default)
    {
        if (!SaneWound(section, point) || !Heard(info, 1))
        {
            return;
        }
        Punched((GoreSection)section, point, true);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Wound(byte section, Vector3 point, RpcInfo info = default)
    {
        if (!SaneWound(section, point) || !Heard(info, 1))
        {
            return;
        }
        Punched((GoreSection)section, point, false);
    }
}
