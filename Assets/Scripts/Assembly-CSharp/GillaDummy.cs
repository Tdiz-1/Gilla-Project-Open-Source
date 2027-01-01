// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL of the shipped GillaDummy), not the original source:
//  - it stands like an ape on its paws (Stance / StepPaw / AirPaw), measured from its own avatar
//    (MeasureStance: how low it crouches so its paws reach the floor);
//  - its owner moves it (Simulate): shoves (Shove / Fling) slide it on the floor, it falls off ledges,
//    rides sandbox slides; other headsets show the owner's and their own shove at once (predict);
//  - it's carried (Grab / Hook / Skewer), let down (Release / PutDown), eaten or picked by a monster
//    (Eaten / InJaws / Floored / OnPick), and hurt for everyone by its own RPCs: punches, stabs, saws,
//    chops, drills, crushes, door cuts, blasts, rips, bites (GillaDummy.Gore.cs and part2.cs);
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
    private const float ThrownDies = 4f;       // let go this fast (m/s), it dies
    private const float GoneAfter = 1.5f;      // despawned this long after it died
    private const float MostShove = 6f;        // a shove's most (m/s)
    private const float MostFling = 30f;       // a fling's most (m/s)
    private const float HeldEyesMost = 2.5f;   // eyes this far from the hand that holds it, at most
    private const float ChopHoldFor = 0.45f;     // a chop's or a drill's bite holds it still this long
    private const int Solid = -5893;
    private static int offline;
    private static readonly Color[] Furs = new[] { new Color(0.85f, 0.32f, 0.1f, 1f), new Color(0.2f, 0.45f, 0.95f, 1f), new Color(0.75f, 0.1f, 0.12f, 1f), new Color(0.25f, 0.7f, 0.2f, 1f), new Color(0.55f, 0.2f, 0.8f, 1f), new Color(0.95f, 0.75f, 0.1f, 1f), new Color(0.1f, 0.65f, 0.7f, 1f), new Color(0.9f, 0.9f, 0.9f, 1f) };

    private Mode mode;
    private PlayerRef holder;
    private Vector3 heldEyes;
    private Vector3 heldEyes2;
    private bool holderRight;
    private bool onHook;
    private bool onBlade;
    private bool onBlade2;
    private BladeRide ride;
    private BladeRide ride2;
    private Quaternion bladeTook = Quaternion.identity;
    private Quaternion bladeTook2 = Quaternion.identity;
    private Quaternion bodyTook = Quaternion.identity;
    private Quaternion loll = Quaternion.identity;
    private bool dangling;
    private Vector3 dangleL;
    private Vector3 dangleLWas;
    private Vector3 dangleR;
    private Vector3 dangleRWas;
    private int hungFrame = -10;
    private Quaternion hungTurned = Quaternion.identity;
    private bool twoSeam;
    private bool twoTurnSeam;
    private bool wasTwo;
    // being carried in a hand: where its eyes and paws were against the hand when it was picked up
    private bool carrySet;
    private Vector3 carryEyes;
    private Quaternion carryTurn = Quaternion.identity;
    private Vector3 carryL;
    private Vector3 carryR;
    private Quaternion carryRotL = Quaternion.identity;
    private Quaternion carryRotR = Quaternion.identity;
    private float carriedAt;
    private MonsterBrain eater;
    private float eatenAt;
    private float biteAt = -1f;
    private float goneAt;
    internal int hits;
    private int offlineBody;
    private Quaternion standFacing = Quaternion.identity;
    private float phase;
    private bool paintPending;
    // how it's moving (the owner's), and a shove shown at once on another headset (predict)
    private Vector3 vel;
    private float yawVel;
    private bool flung;
    private bool slid;
    private Vector3 predict;
    private Vector3 shownVel;
    private Vector3 shownWas;
    private bool shownSet;
    private Vector3 headAt;
    private Vector3 headSmooth;
    private Vector3 lurchVel;
    private Vector3 lurch;
    private float rightedAt = -10f;
    // its stance, measured from its avatar
    private float stanceH;
    private float reach;
    private Vector3 shoulderL;
    private Vector3 shoulderR;
    private float palmUp = 0.03f;
    private Quaternion palmDownL = Quaternion.identity;
    private Quaternion palmDownR = Quaternion.identity;
    private Paw pawL;
    private Paw pawR;
    private ApeAvatarDriver driver;
    // floored by a monster's pick (lying on the floor), and the way it faces on the pick
    private bool floored;
    private bool landed;
    private Vector3 floorEyes;
    private Vector3 floorVel;
    private Vector3 pickFront;
    private bool pickFrontSet;
    // the back's bone (BackFrame) and how worn things are turned on it
    private Transform spine;
    private Quaternion wornTurn = Quaternion.identity;
    private bool blown;
    private float chopHeldTill = -10f;
    // who last did something to it, and when (a kill of it counts for them)
    private PlayerRef lastBy;
    private float lastByAt = -100f;

    [Networked]
    private int Rgb { get; set; }

    // A crush is bursting it (the crush's own blood is on its way).
    public bool Bursting { get; private set; }

    private bool Live
    {
        get
        {
            if (Object == null)
            {
                return false;
            }
            NetworkObject obj = Object;
            return obj.Runner;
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
            if (mode == Mode.Gone)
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
            return (int)(Object.Id.Raw % 40000u) + FirstBody;
        }
    }

    // Its chest: under its eyes (as it's turned, when it's carried).
    public Vector3 Middle
    {
        get
        {
            if (head == null)
            {
                return transform.position + Vector3.up;
            }
            if (mode == Mode.Held)
            {
                return head.position + head.rotation * Vector3.down * EyesOverHand;
            }
            return head.position + Vector3.down * EyesOverHand;
        }
    }

    public Quaternion BodyTurn
    {
        get { return tearing != null ? tearing.transform.rotation : transform.rotation; }
    }

    // On a skewer's blade.
    public bool OnBlade
    {
        get { return mode == Mode.Held && onBlade; }
    }

    // A chop's or drill's bite is holding it still.
    public bool ChopHolds
    {
        get { return Time.time < chopHeldTill; }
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
        if (mode == Mode.Held && holder == who)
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
        if (tearing != null)
        {
            GillaRip.Prepare(tearing);
        }
        MeasureStance();
    }

    // Its stance from its own avatar (the rest pose): where its shoulders are from its eyes and its arms'
    // reach; then how low it stands so its paws reach the floor beside it, leaning forward (14°).
    private void MeasureStance()
    {
        reach = 0.7f;
        shoulderL = new Vector3(-0.155f, -0.24f, -0.13f);
        shoulderR = new Vector3(0.155f, -0.24f, -0.13f);
        stanceH = eyeHeight * 0.65f;
        driver = GetComponentInChildren<ApeAvatarDriver>(true);
        if (driver != null)
        {
            palmUp = driver.handDepth + 0.006f;
            if (driver.eyeL != null && driver.eyeR != null && driver.upperArmL != null && driver.upperArmR != null && driver.forearmL != null && driver.handL != null)
            {
                Quaternion back = Quaternion.Inverse(Flat(driver.transform.rotation));
                // RECOVERY: unsure: the eyes are the middle of the two eye bones, moved back by the driver's eyeBack
                Vector3 eyes = (driver.eyeL.position + driver.eyeR.position) * 0.5f - driver.transform.forward * driver.eyeBack;
                shoulderL = back * (driver.upperArmL.position - eyes);
                shoulderR = back * (driver.upperArmR.position - eyes);
                reach = Vector3.Distance(driver.upperArmL.position, driver.forearmL.position) + Vector3.Distance(driver.forearmL.position, driver.handL.position) + 0.07f;
            }
        }
        // A palm flat on the floor, fingers forward: the hand's target turned so its driver's controller frame
        // (fingers pitched down, palm to the side) lays the palm down.
        // RECOVERY: unsure: the build builds these from the driver's hand pitch and trim with NEON maths the
        // decompiler lost; this is the same idea.
        float p = (driver != null ? driver.handPitch : 60f) * Mathf.Deg2Rad;
        Vector3 f = Vector3.forward;
        palmDownL = Quaternion.LookRotation(f * Mathf.Cos(p) + Vector3.right * Mathf.Sin(p), -f * Mathf.Sin(p) + Vector3.right * Mathf.Cos(p));
        palmDownR = Quaternion.LookRotation(f * Mathf.Cos(p) + Vector3.left * Mathf.Sin(p), -f * Mathf.Sin(p) + Vector3.left * Mathf.Cos(p));
        // How low it stands: its eyes come down (a centimetre at a time, not under 0.45 m) until both paws,
        // set beside it on the floor, are within 82% of its reach from its shoulders, leant forward 14°.
        Quaternion lean = Quaternion.Euler(14f, 0f, 0f);
        float h = eyeHeight;
        while (h > 0.45f)
        {
            Vector3 sl = new Vector3(0f, h, 0f) + lean * shoulderL;
            Vector3 sr = new Vector3(0f, h, 0f) + lean * shoulderR;
            Vector3 pl = new Vector3(shoulderL.x - 0.24f, palmUp, 0.14f + shoulderL.z);
            Vector3 pr = new Vector3(shoulderR.x + 0.24f, palmUp, 0.14f + shoulderR.z);
            float far = Mathf.Max((pl - sl).magnitude, (pr - sr).magnitude);
            if (far <= reach * 0.82f)
            {
                break;
            }
            h -= 0.01f;
        }
        stanceH = Mathf.Max(h, 0.45f);
    }

    // The yaw of a turn only (level).
    private static Quaternion Flat(Quaternion q)
    {
        Vector3 f = q * Vector3.forward;
        f.y = 0f;
        if (f.sqrMagnitude <= 1e-6f)
        {
            return Quaternion.identity;
        }
        return Quaternion.LookRotation(f.normalized, Vector3.up);
    }

    private void OnEnable()
    {
        All.Add(this);
        if (tearing != null)
        {
            tearing.PartTorn += OnPartTorn;
        }
    }

    private void OnDisable()
    {
        All.Remove(this);
        if (tearing != null)
        {
            tearing.PartTorn -= OnPartTorn;
        }
    }

    // A part torn off it is its body's (its corpse picks it up when it dies).
    private void OnPartTorn(ApePart part, GameObject piece)
    {
        if (mode == Mode.Gone)
        {
            return;
        }
        GillaCorpse.Torn(tearing, BodyId, (int)part, piece);
    }

    private void Start()
    {
        if (Live)
        {
            return;
        }
        Paint(Furs[Random.Range(0, Furs.Length)]);
    }

    public override void Spawned()
    {
        standFacing = Flat(transform.rotation);
        if (Object != null && Object.HasStateAuthority && Rgb == 0)
        {
            Color fur = Furs[Random.Range(0, Furs.Length)];
            int r = Mathf.Clamp(Mathf.RoundToInt(fur.r * 255f), 0, 255);
            int g = Mathf.Clamp(Mathf.RoundToInt(fur.g * 255f), 0, 255);
            int b = Mathf.Clamp(Mathf.RoundToInt(fur.b * 255f), 0, 255);
            Rgb = r << 16 | g << 8 | b | 0x1000000;
        }
        if (Rgb != 0)
        {
            int rgb = Rgb;
            Paint(new Color((rgb >> 16 & 0xff) / 255f, (rgb >> 8 & 0xff) / 255f, (rgb & 0xff) / 255f, 1f));
        }
    }

    private void Paint(Color c)
    {
        if (colour == null)
        {
            return;
        }
        colour.furColor = c;
        paintPending = true;
    }

    // ---- what's done to it (for everyone: by its RPCs; offline, here) -------------------------------------
    public void Grab(PlayerRef by, bool right, Vector3 eyesFromHand)
    {
        if (Live)
        {
            RPC_Grab(by, right, eyesFromHand);
            return;
        }
        Grabbed(by, right, eyesFromHand);
    }

    // On a skewer's blade, along it (0 at its root, 1 at its tip), as thick as the body is there.
    public void Skewer(PlayerRef by, bool right, Vector3 eyesFromPoint, float along, float thick, Quaternion bladeTurn, Quaternion bodyTurn)
    {
        if (Live)
        {
            RPC_Skewer(by, right, eyesFromPoint, BladeByte(along), ThickByte(thick), bladeTurn, bodyTurn);
            return;
        }
        Skewered(by, right, eyesFromPoint, along, thick, bladeTurn, bodyTurn);
    }

    // On the other blade too (both of its holder's blades through it).
    public void Skewer2(PlayerRef by, bool right, Vector3 eyesFromPoint, float along, float thick, Quaternion bladeTurn)
    {
        if (Live)
        {
            RPC_Skewer2(by, right, eyesFromPoint, BladeByte(along), ThickByte(thick), bladeTurn);
            return;
        }
        Skewered2(by, right, eyesFromPoint, along, thick, bladeTurn);
    }

    // Off that blade (still on the other).
    public void SkewerOut(PlayerRef by, bool right)
    {
        if (Live)
        {
            RPC_SkewerOut(right);
            return;
        }
        OutOf(by, right);
    }

    // A blade's gone in (and out, when comesOut): the slit it opens.
    public void SkewerStab(GoreSection section, Vector3 point, Vector3 way, Vector3 wide, bool comesOut, GoreSection outSection, Vector3 outPoint, Vector3 outWay, float thick)
    {
        if (Live)
        {
            RPC_SkewerStab((byte)section, point, way, wide, comesOut ? (byte)outSection : (byte)255, outPoint, outWay, ThickByte(thick));
            return;
        }
        SlitOpen(section, point, way, wide, comesOut, outSection, outPoint, outWay, thick, PlayerRef.None);
    }

    // How thick the body is where a blade's through it, in 5 mm (1..255).
    private static byte ThickByte(float thick)
    {
        return (byte)Mathf.Clamp(Mathf.RoundToInt(thick * 200f), 1, 255);
    }

    // Where along a blade (0..1) as a byte (1..255: 0 is none): the build's NetworkApe.BladeByte.
    private static byte BladeByte(float along)
    {
        return NetworkApe.BladeByte(along);
    }

    // Caught on a grapple hook's point.
    public void Hook(PlayerRef by, Vector3 eyesFromPoint)
    {
        if (Live)
        {
            RPC_Hook(by, eyesFromPoint);
            return;
        }
        Hooked(by, eyesFromPoint);
    }

    // The hook's tore a gash in it (only for everyone: offline the hook's own carving is all).
    public void HookGash(GoreSection section, Vector3 entry, Vector3 way, float radius, float taper, float thick, float depth)
    {
        if (Live)
        {
            RPC_HookGash((byte)section, entry, way, radius, taper, thick, depth);
        }
    }

    public void HookProngs(int parts, Vector4 a0, Vector4 b0, Vector3 c0, Vector4 a1, Vector4 b1, Vector3 c1, Vector4 a2, Vector4 b2, Vector3 c2, Vector4 a3, Vector4 b3, Vector3 c3)
    {
        if (Live)
        {
            RPC_HookProngs(parts, a0, b0, c0, a1, b1, c1, a2, b2, c2, a3, b3, c3);
        }
    }

    // Killed on the hook (reels: reeled in to its holder).
    public void HookKill(PlayerRef by, bool reels)
    {
        if (Live)
        {
            RPC_HookKill(reels);
            return;
        }
        HookKilled(by, reels);
    }

    public void Release(Vector3 at, Vector3 velocity)
    {
        if (Live)
        {
            RPC_Release(at, velocity);
            return;
        }
        Released(at, velocity);
    }

    public void Punch(GoreSection section, Vector3 point)
    {
        if (Live)
        {
            RPC_Punch((byte)section, point);
            return;
        }
        Punched(section, point, true);
    }

    public void Wound(GoreSection section, Vector3 point)
    {
        if (Live)
        {
            RPC_Wound((byte)section, point);
            return;
        }
        Punched(section, point, false);
    }

    public void Stab(GoreSection section, Vector3 point, float radius, byte does)
    {
        if (Live)
        {
            RPC_Stab((byte)section, point, radius, does);
            return;
        }
        Stabbed(section, point, radius, does);
    }

    public void Tear(ApePart part)
    {
        if (Live)
        {
            RPC_Tear((byte)part);
            return;
        }
        Torn(part);
    }

    // Knocked (6 m/s at most): its owner moves it so; another headset shows it at once a little.
    public void Shove(Vector3 velocity)
    {
        if (mode != Mode.Standing || !Fine(velocity))
        {
            return;
        }
        velocity = Vector3.ClampMagnitude(velocity, MostShove);
        if (Mine)
        {
            Shoved(velocity);
            return;
        }
        predict += new Vector3(velocity.x, 0f, velocity.z) * 0.08f;
        RPC_Shove(velocity);
    }

    private void Shoved(Vector3 velocity)
    {
        if (mode != Mode.Standing)
        {
            return;
        }
        vel += velocity;
        // a hard shove turns it a little
        yawVel += Random.Range(-1.5f, 1.5f) * Mathf.Min(velocity.magnitude / MostShove, 1f);
    }

    // Thrown (its owner's: 30 m/s at most), spinning a little; it flies until it lands.
    public void Fling(Vector3 velocity)
    {
        if (mode != Mode.Standing || !Mine || !Fine(velocity))
        {
            return;
        }
        vel = Vector3.ClampMagnitude(velocity, MostFling);
        flung = true;
        yawVel += Random.Range(-2.5f, 2.5f);
    }

    // Put where it's to stand (its owner's), facing that way.
    public void PutAt(Vector3 at, Quaternion facing)
    {
        if (mode != Mode.Standing || !Mine)
        {
            return;
        }
        standFacing = Flat(facing);
        NetworkTransform nt;
        if (Live && TryGetComponent(out nt))
        {
            nt.Teleport(at, standFacing);
        }
        transform.SetPositionAndRotation(at, standFacing);
        yawVel = 0f;
        shownSet = false;
        slid = false;
        predict = Vector3.zero;
        vel = Vector3.zero;
        pawR = default(Paw);
        pawL = default(Paw);
    }

    // The frame what's worn on its back is modelled in (its spine bone, turned as back cosmetics are put
    // on it), and its size there; false when its avatar has no spine.
    public bool BackFrame(out Vector3 at, out Quaternion turn, out float scale)
    {
        at = Vector3.zero;
        turn = Quaternion.identity;
        scale = 1f;
        if (spine == null)
        {
            // the ape's own skin (the one with a "head" bone too, not a worn thing's), and its "spine" bone
            SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length && spine == null; i++)
            {
                SkinnedMeshRenderer skin = skins[i];
                if (skin == null)
                {
                    continue;
                }
                Transform[] bones = skin.bones;
                Transform found = null;
                bool hasHead = false;
                for (int b = 0; b < bones.Length; b++)
                {
                    Transform bone = bones[b];
                    if (bone == null)
                    {
                        continue;
                    }
                    if (bone.name == "spine")
                    {
                        found = bone;
                    }
                    else
                    {
                        hasHead |= bone.name == "head";
                    }
                }
                if (found == null || !hasHead)
                {
                    continue;
                }
                spine = found;
                wornTurn = CosmeticWearer.OnBone(skin, found);
            }
        }
        if (spine == null)
        {
            return false;
        }
        at = spine.position;
        turn = spine.rotation * wornTurn;
        scale = Mathf.Abs(spine.lossyScale.x);
        return true;
    }

    // How far `at` is from its body (0 inside), and the nearest point of its pole (its middle, from a
    // little over its feet up past its eyes), its body 0.24 m round.
    public float FromBody(Vector3 at, out Vector3 onPole)
    {
        Vector3 p = transform.position + predict;
        float bottom = p.y + 0.15f;
        float top = p.y + stanceH + 0.15f;
        onPole = new Vector3(p.x, Mathf.Clamp(at.y, bottom, top), p.z);
        float d = (at - onPole).magnitude - 0.24f;
        return d < 0f ? 0f : d;
    }

    // Its head bitten off (a monster player's teeth).
    public void Bitten()
    {
        if (Live)
        {
            RPC_Bitten();
            return;
        }
        BittenOff();
    }

    public void Rip(PlayerRef by, byte seed, bool plusInRight, Quaternion rotRight, Quaternion rotLeft)
    {
        if (Live)
        {
            RPC_Rip(by, seed, plusInRight, rotRight, rotLeft);
            return;
        }
        Ripped(by, seed, plusInRight, rotRight, rotLeft);
    }

    public void Blasted(Vector3 velocity, byte torn, bool apart = false)
    {
        byte seed = (byte)GillaRip.PickSeed();
        if (Live)
        {
            RPC_Blasted(velocity, torn, apart, seed);
            return;
        }
        Blown(velocity, torn, apart, seed);
    }

    // ---- saws, chops, drills --------------------------------------------------------------------------
    // The saw's blade bites into the section: a slot in it (slot: which of the saw's, -1 any free one).
    public void SawBite(GoreSection section, int slot, GillaRip.Along along, Vector3 middle, Vector3 way, Vector3 half)
    {
        if (Live)
        {
            RPC_SawBite((byte)section, (byte)slot, along.n, along.off, middle, way, half);
            return;
        }
        SawBitten(section, slot, along, middle, way, half, false);
    }

    // Sawn through the section along the plane: the part comes off cut there; through its middle, it dies
    // cut in two.
    public void SawThrough(GoreSection section, GillaRip.Along along)
    {
        if (Live)
        {
            RPC_SawThrough((byte)section, along.n, along.off);
            return;
        }
        SawnThrough(section, along, default(Vector3));
    }

    // A skewer's chop biting in (as a saw's bite), its blade there; stage 8 holds it still a moment.
    public void ChopBite(GoreSection section, int slot, GillaRip.Along along, Vector3 middle, Vector3 way, Vector3 half, Vector3 blade, byte stage)
    {
        if (Live)
        {
            RPC_ChopBite((byte)section, (byte)slot, along.n, along.off, middle, way, half, blade, stage);
            return;
        }
        SawBitten(section, slot, along, middle, way, half, false);
        ChopHeld(stage);
    }

    private void ChopHeld(byte stage)
    {
        if ((stage & 8) != 0)
        {
            chopHeldTill = Time.time + ChopHoldFor;
        }
    }

    // Chopped through: as sawn through, the part flung off the way the chop went.
    public void ChopThrough(GoreSection section, GillaRip.Along along, Vector3 going)
    {
        if (Live)
        {
            RPC_ChopThrough((byte)section, along.n, along.off, going);
            return;
        }
        chopHeldTill = -10f;
        SawnThrough(section, GillaRip.Along.Across(along.n, along.off), ChopFling(going));
    }

    // A drill's bite (only for everyone: offline the drill's own carving is all); stage 4 holds it still.
    public void DrillBite(GoreSection section, int slot, Vector3 entry, Vector3 way, float radius, float taper, float thick, float depth, byte stage)
    {
        if (Live)
        {
            RPC_DrillBite((byte)section, (byte)slot, entry, way, radius, taper, thick, depth, stage);
            return;
        }
        DrillHeld(stage);
    }

    // Drilled through: the part comes off (the plane n, off), flung the way it went.
    public void DrillThrough(GoreSection section, int slot, Vector3 entry, Vector3 way, float radius, float taper, float thick, float depth, Vector3 n, float off, Vector3 going)
    {
        if (Live)
        {
            RPC_DrillThrough((byte)section, (byte)slot, entry, way, radius, taper, thick, depth, n, off, going);
            return;
        }
        DrilledThrough(section, slot, entry, way, radius, taper, thick, depth, n, off, ChopFling(going), false, false);
    }

    private void DrillHeld(byte stage)
    {
        if ((stage & 4) != 0)
        {
            chopHeldTill = Time.time + ChopHoldFor;
        }
    }

    // How a chopped-off part is flung: the build's NetworkApe.ChopFling.
    private static Vector3 ChopFling(Vector3 going)
    {
        return NetworkApe.ChopFling(going);
    }

    // ---- crushes, doors, monsters ---------------------------------------------------------------------
    // Something heavy on a section (point in the body's own space, way the way it pushed).
    public void Crush(GoreSection section, Vector3 point, Vector3 way)
    {
        if (Live)
        {
            RPC_Crushed((byte)section, point, way);
            return;
        }
        CrushedHere(section, point, way.sqrMagnitude > 1e-5f ? way.normalized : Vector3.down);
    }

    // A door's slab (or a saw) has gone through it along the plane: it dies cut in two there.
    public void CutByDoor(Vector3 normal, float off, byte door)
    {
        byte seed = (byte)GillaRip.PickSeed();
        if (Live)
        {
            RPC_DoorCut(seed, normal, off, door);
            return;
        }
        DoorCutHere(seed, normal, off, door);
    }

    public void Eaten(MonsterBrain brain)
    {
        if (Live && brain != null && brain.net != null && brain.net.Live)
        {
            RPC_Eaten(brain.net.Object.Id);
            return;
        }
        EatenBy(brain);
    }

    // Who did it (a kill of it within a while counts for them).
    private void By(RpcInfo info)
    {
        lastBy = info.Source;
        lastByAt = Time.time;
    }

    // RECOVERY: kept for project callers (not in build): CrushHammer's fist and the sandbox wrecker break a
    // dummy "into chunks" (GillaChunks, which the build hasn't); the build's dummy has no such death, so it
    // is blasted instead (dies, thrown the way it was hit, for everyone).
    public void Chunked(Vector3 at, Vector3 push)
    {
        Blasted(Vector3.ClampMagnitude(push, 14f), 0);
    }
}
