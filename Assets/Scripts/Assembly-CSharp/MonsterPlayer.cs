// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of the shipped Gilla build), not the original source.
// MonsterPlayer: you as the monster (BE THE MONSTER). This file holds the build's fields, nested types and
// stored properties; the methods are in the other MonsterPlayer.*.cs parts, in the build's order:
//   Kills (squeeze, bursts, chops, piece cuts), Climb (reach, picks, walls), ApeBodies (doors as slabs),
//   Moves (auger), Wiring (grapple hook, prongs), Skewer (blades), part2 (core), part3 (walking, hands),
//   part4 (carrying, punches, holding), part5 (second hand, dummies, bodies, touch), part6 (bite, input).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Fusion;
using GorillaLocomotion;

[DefaultExecutionOrder(-50)]
public partial class MonsterPlayer : MonoBehaviour
{
    // ---- nested types (the build's) ----

    // A skewer blade's chop going on, one per hand.
    private sealed class Chop
    {
        public NetworkApe ape;
        public GillaDummy dummy;
        public GillaCorpse body;
        public GillaWounds w;
        public GoreSection section;
        public int slot;
        public GillaRip.Along along;
        public string bone;
        public Vector3 entry;
        public Vector3 way;
        public Vector3 blade;
        public Vector3 going;
        public float units;
        public float halfLength;
        public float through;
        public float depth;
        public float power;
        public float f;
        public float movedAt;
        public float sentAt = 0f;
        public float bledAt = 0f;
        public float waitFrom = -1f;
        public float metAt;
        public Vector3 skinAt;
        public Vector3 bladeAt;
        public bool boneSaid;

        public UnityEngine.Object Who => ape != null ? ape : (dummy != null ? (UnityEngine.Object)dummy : body);
    }

    // A blade's sweep this frame: from where it was (a, t) through the substeps (a0, t0 .. a1, t1).
    private struct Sweep
    {
        public Vector3 a;
        public Vector3 t;
        public Vector3 a0;
        public Vector3 t0;
        public Vector3 a1;
        public Vector3 t1;
        public bool on;
        public int back;
        public int steps;

        public void At(int s, out Vector3 A, out Vector3 T)
        {
            if (s > 0)
            {
                float u = s / (float)steps;
                A = Vector3.Lerp(a0, a1, u);
                T = Vector3.Lerp(t0, t1, u);
            }
            else
            {
                float u = (back + s) / (float)back;
                A = Vector3.Lerp(a, a0, u);
                T = Vector3.Lerp(t, t0, u);
            }
        }

        public float U(int s)
        {
            return s / (float)(s > 0 ? steps : back);
        }

        public int From(bool then, bool now, int was)
        {
            if (on)
            {
                if (was > 0 || (was == 0 && !then)) return 1 - back;
                if (was != 0 && !then) return steps + 1;
            }
            return now ? steps + 1 : 1;
        }
    }

    // What a blade's end looked at last frame: which side of a part it was on.
    private struct LookEnd
    {
        public UnityEngine.Object of;
        public int which;
        public bool clear;
        public Vector3 side;

        public static int Of(List<LookEnd> last, ref int next, UnityEngine.Object of, int which, out Vector3 side)
        {
            int n = last.Count;
            if (n >= 1)
            {
                for (int k = 0; k < last.Count; k++)
                {
                    int idx = (k + next) % n;
                    if (last[idx].which == which && ReferenceEquals(last[idx].of, of))
                    {
                        next = idx + 1;
                        side = last[idx].side;
                        return last[idx].clear ? 1 : -1;
                    }
                    n = last.Count;
                }
            }
            side = Vector3.zero;
            return 0;
        }
    }

    // A blade's cut into a loose piece (GillaPieceId), one per hand.
    private sealed class PieceCut
    {
        public GillaPieceId piece;
        public PieceKey key;
        public Transform frame;
        public Vector3 entry;
        public Vector3 way;
        public Vector3 normal;
        public Vector3 blade;
        public Vector3 going;
        public float thick;
        public float depth;
        public float power;
        public float f;
        public float bledAt;
        public bool boneSaid;
    }

    // The auger's bore going on.
    private sealed class Boring
    {
        public NetworkApe ape;
        public GillaDummy dummy;
        public GillaCorpse body;
        public GillaWounds w;
        public GoreSection section;
        public GoreSection saidSection;
        public int slot;
        public string bone;
        public Vector3 tip;
        public Vector3 axis;
        public Vector3 entry;
        public Vector3 saidTip;
        public Vector3 going;
        public float radius;
        public float taper;
        public float thick;
        public float depth;
        public float metre;
        public float chord;
        public float cap;
        public float speedNow;
        public float sentAt = 0f;
        public float bledAt = 0f;
        public bool inBone;
        public bool cutting;
        public bool boneDue;
        public bool freshWord;
        public float[] carved;
        public int victim = -1;
        public float diedAt = -10f;
        public float killDepth;
        public float killThick;
        public GoreSection killSection;
        public Vector3 killEntry;
        public Vector3 killAxis;
        public bool bodyUntold;
        public float tellAt;

        public UnityEngine.Object Who => ape != null ? ape : (dummy != null ? (UnityEngine.Object)dummy : body);
    }

    // Where the auger's line is in a part.
    private struct Against
    {
        public GoreSection section;
        public bool tipIn;
        public bool core;
        public float inside;
        public float thick;
        public float width;
    }

    // The grapple hook's hub cut.
    public struct HookCut
    {
        public bool ok;
        public GoreSection section;
        public Vector3 entry;
        public Vector3 way;
        public float radius;
        public float taper;
        public float thick;
        public float depth;
    }

    // One prong's cut of the grapple hook (sent packed, see ProngsOf).
    public struct ProngCut
    {
        public GoreSection section;
        public Vector3 entry;
        public Vector3 way;
        public Vector3 wide;
        public float radius;
        public float depth;
        public bool comesOut;
        public int prong;
    }

    // Someone stacked on a skewer blade behind the first.
    private sealed class Skewered
    {
        public NetworkApe who;
        public GillaDummy d;
        public SkewerBlades.Ride ride;
        public float along;
        public float saidAlong = -1f;
        public float offFor;
        public float stabbedAt;

        public UnityEngine.Object Key => who != null ? (UnityEngine.Object)who : d;
    }

    // ---- fields (the build's, in its order) ----
    private readonly bool[] squeezeIn = new bool[2];
    private readonly bool[] squeezeSpurted = new bool[2];
    private readonly bool[] squeezeSpent = new bool[2];
    private readonly NetworkApe[] squeezedApe = new NetworkApe[2];
    private readonly GillaDummy[] squeezedDummy = new GillaDummy[2];
    private readonly int[] squeezedBody = new int[] { -1, -1 };
    private readonly float[] squeezedFor = new float[2];
    private readonly float[] squeezePulseAt = new float[2];
    private int squeezeFrame = -10;
    public static float TestSqueezeL = -1f;
    public static float TestSqueezeR = -1f;
    private NetworkApe burstApe;
    private float burstApeAt = -10f;
    private readonly float[] swungOne = new float[3];
    private readonly float[] swungTwo = new float[3];
    private readonly float[] hard = new float[3];
    private readonly float[] hardAt = new float[3];
    private float hardDt;
    private readonly Chop[] chops = new Chop[2];
    private readonly Vector3[] freeRootWas = new Vector3[2];
    private readonly Vector3[] freeTipWas = new Vector3[2];
    private readonly Vector3[] ctlWasAt = new Vector3[2];
    private readonly Vector3[] rootNow = new Vector3[2];
    private readonly Vector3[] tipNow = new Vector3[2];
    private readonly Vector3[] drawnRootGo = new Vector3[2];
    private readonly Vector3[] drawnTipGo = new Vector3[2];
    private readonly Vector3[] ctlRootGo = new Vector3[2];
    private readonly Vector3[] ctlTipGo = new Vector3[2];
    private readonly Quaternion[] ctlWasTurn = new Quaternion[] { Quaternion.identity, Quaternion.identity };
    private readonly bool[] freeKnown = new bool[2];
    private readonly Vector3[] ctlRootWent = new Vector3[2];
    private readonly Vector3[] ctlTipWent = new Vector3[2];
    private readonly Vector3[] sweptA = new Vector3[2];
    private readonly Vector3[] sweptT = new Vector3[2];
    private readonly int[] sweptOn = new int[] { -1, -1 };
    private readonly List<LookEnd>[] lookEnds = { new List<LookEnd>(64), new List<LookEnd>(64) };
    private readonly List<LookEnd> endsNow = new List<LookEnd>(64);
    private readonly float[] choppedAt = new float[] { -10f, -10f };
    private readonly List<(GoreSection, Vector3, Vector3, float)> chopShapes = new List<(GoreSection, Vector3, Vector3, float)>();
    private readonly List<(NetworkApe, GillaDummy, GillaCorpse, GillaWounds, Transform)> chopCands = new List<(NetworkApe, GillaDummy, GillaCorpse, GillaWounds, Transform)>();
    private readonly Dictionary<UnityEngine.Object, float> chopKilled = new Dictionary<UnityEngine.Object, float>();
    private readonly Dictionary<int, float> chopKilledOwners = new Dictionary<int, float>();
    private readonly PieceCut[] pieceCuts = new PieceCut[2];
    // The pickaxe's points that sweep for the wall (MonsterPick's own points, in its space).
    private static readonly Vector3[] PickPoints = new Vector3[]
    {
        MonsterPick.SpikeTip, MonsterPick.EdgeTip, MonsterPick.Balance,
        (MonsterPick.Balance + MonsterPick.SpikeTip) * 0.5f, (MonsterPick.Balance + MonsterPick.EdgeTip) * 0.5f, MonsterPick.Balance * 0.5f,
    };
    // RECOVERY: unsure: the build fills these six from an array-initializer blob that the dump doesn't show.
    private static readonly float[] PickRadii = new float[] { 0.015f, 0.02f, 0.05f, 0.04f, 0.04f, 0.04f };
    private readonly Vector3[] reachAt = new Vector3[2];
    private readonly Vector3[] reachHead = new Vector3[2];
    private readonly Quaternion[] reachRig = new Quaternion[] { Quaternion.identity, Quaternion.identity };
    private readonly int[] reachFrame = new int[] { -10, -10 };
    private Quaternion pickTurnWas = Quaternion.identity;
    private bool pickTurnKnown;
    private bool pickKnocking;
    private bool pickWasIn;
    private bool spikeAimKnown;
    private Vector3 spikeSwing;
    private Vector3 spikeAimWas;
    private float spikeSwungAt = -10f;
    private readonly Vector3[] ballFrom = new Vector3[7];
    private readonly Vector3[] ballOff = new Vector3[7];
    private readonly float[] ballR = new float[7];
    private static readonly RaycastHit[] reachHits = new RaycastHit[32];
    private static readonly Collider[] barrierIn = new Collider[8];
    private bool wallIn;
    private bool flicking;
    private bool flung;
    private bool floorKnown;
    private bool handIn;
    private bool leftGripWas;
    private Vector3 handAt;
    private Vector3 handPoint;
    private Vector3 handLocal;
    private Vector3 leftTouchNormal;
    private Vector3 flickWas;
    private Collider handOn;
    private float handSince;
    private float handLeftAt = -10f;
    private float leftGripAt = -10f;
    private float flickEndedAt = -10f;
    private int handFrame;
    private int leftGripFrame = -10;
    private int leftTouchFrame = -10;
    private Vector3 wallHand;
    private Vector3 wallTip;
    private Vector3 wallPoint;
    private Vector3 wallAxis;
    private Vector3 wallFaces;
    private Vector3 wallLocal;
    private Vector3 wallRel;
    private Vector3 wallFix;
    private Vector3 climbVel;
    private Vector3 flickPeak;
    private Vector3 flungPlanar;
    private Quaternion wallTurn = Quaternion.identity;
    private Quaternion wallRig = Quaternion.identity;
    private Collider wallOn;
    private FollowRotation wallTurnKeeper;
    private float wallSince;
    private float wallLeftAt = -10f;
    private float floorY;
    private float flungAt;
    private int wallFrame;
    private int embedsOffFloor;
    [Header("BE THE MONSTER's doors")]
    [Tooltip("How fast the part of a door you've got that meets an ape must be going to squash them (m/s).")]
    public float squashSpeed = 2.5f;
    [Tooltip("How near a door you've got an ape's head or middle has to come for it to meet them (m).")]
    public float squashReach = 0.25f;
    [Tooltip("The fastest you can throw a door (m/s).")]
    public float maxDoorThrow = 8f;
    private GillaDoor slabDoor;
    private bool slabRight;
    private Matrix4x4 slabWas;
    private bool slabWasSet;
    private GillaDoor slabThrown;
    private float slabThrownTill;
    private Vector3 slabThrownFrom;
    private readonly Dictionary<int, float> squashed = new Dictionary<int, float>();
    private static readonly GoreSection[] Severable = new GoreSection[] { GoreSection.Head, GoreSection.Torso };
    private AugerDrill drill;
    private MonsterAvatar drillOf;
    private Boring boring;
    private Vector3 drillBaseNow;
    private Vector3 drillTipNow;
    private Vector3 drillTipWas;
    private Vector3 drillCtlAt;
    private Quaternion drillCtlTurn;
    private bool drillKnown;
    private bool drillTipWasKnown;
    private float boredAt = -10f;
    private float boneSaidAt = -10f;
    private float severAt = -10f;
    private int severVersion = -1;
    private int drillSlot = 1;
    private readonly Dictionary<GillaWounds, float[]> carvedIn = new Dictionary<GillaWounds, float[]>();
    private GrappleHook hook;
    private MonsterAvatar hookOf;
    private bool hooked;
    private bool hookBody;
    private Transform hookLeft;
    private bool pulling;
    private bool zipping;
    private int pullFrame = -10;
    private float pullNear;
    private float pullNearAt;
    private float rope;
    private static readonly Vector4[] wordA = new Vector4[4];
    private static readonly Vector4[] wordB = new Vector4[4];
    private static readonly Vector3[] wordC = new Vector3[4];
    private NetworkApe headKilled;
    private float headKillAt;
    private float headKillSeen = float.NaN;
    private readonly ProngCut[] prongCuts = new ProngCut[8];
    private int prongCutCount;
    private static readonly float[] crossAt = new float[4];
    private static readonly bool[] crossOut = new bool[4];
    private SkewerBlades blades;
    private MonsterAvatar bladesOf;
    private readonly bool[] onBlade = new bool[2];
    private readonly float[] bladeAlong = new float[] { 0.5f, 0.5f };
    private readonly float[] bladeLostAt = new float[] { -10f, -10f };
    private readonly float[] stabbedAt = new float[] { -10f, -10f };
    private readonly SkewerBlades.Ride[] rides = new SkewerBlades.Ride[2];
    private readonly float[] saidAlong = new float[] { -1f, -1f };
    private readonly float[] offFor = new float[2];
    private readonly Vector3[] tipWas = new Vector3[2];
    private readonly Vector3[] tipGoing = new Vector3[2];
    private readonly bool[] tipKnown = new bool[2];
    private readonly bool[] inHeld = new bool[2];
    private readonly Vector3[] tipInHand = new Vector3[2];
    private readonly Vector3[] handWasAt = new Vector3[2];
    private readonly Vector3[] handTipGoing = new Vector3[2];
    private readonly Quaternion[] handWasTurn = new Quaternion[2];
    private readonly List<Vector3> bladePts = new List<Vector3>();
    private bool twoIn;
    private float twoInAt;
    private readonly Quaternion[] tookOf = new Quaternion[] { Quaternion.identity, Quaternion.identity };
    private readonly Vector3[] eyesOf = new Vector3[2];
    private readonly List<Skewered>[] stacked = { new List<Skewered>(), new List<Skewered>() };
    private static readonly RaycastHit[] wallHits = new RaycastHit[8];
    public static bool OwnerPunches;
    public static bool MenuPunches;
    [Header("The rig (set by GillaSetup / Gilla > Monsters > Add Map Monsters To Open Scene)")]
    public GorillaLocomotion.Player locomotion;
    public Rigidbody body;
    public Transform head;
    public Transform leftTarget;
    public Transform rightTarget;
    public Transform leftFollower;
    public Transform rightFollower;
    [Tooltip("The ape avatars you wear (first-person and the mirror's): hidden while you're a monster.")]
    public GameObject[] apeBodies;
    [Header("Monster play")]
    [Tooltip("The ape's eye height over the floor (m): a crawling monster's size is its eye height over this.")]
    public float apeEyeHeight = 0.5f;
    [Tooltip("Your own arm's reach, shoulder to controller (m): a monster held up by its arms (MonsterCatalog's hangs) is sized by its reach over this, so its hands are where yours are.")]
    public float apeReach = 0.6f;
    [Tooltip("How close a hand must be to a player's head to pick them up, or to a part to grab it (m, at Skull3's size).")]
    public float grabRadius = 0.45f;
    [Tooltip("How close the hand you see must be to the skin you see of someone, to pick them up (m, at your size): on them (GillaSkin). A new name: grabTouch, 0.12 m off the body's shapes (GillaWounds' capsules), tested with a point a hand's length out from the palm, went 2026-11-09.")]
    public float skinTouch = 0.07f;
    [Tooltip("How close a hand must be to a body's or a part's own shapes (GillaCorpse) to take it (m, at your size, more as you're bigger): on it. They went by grabRadius, so a part lying about was in a big monster's hand from a metre and a half off (the user, 2026-11-12: \"I can grab a body part from literally 10 feet away when I'm the monster\").")]
    public float bodyTouch = 0.16f;
    [Tooltip("A grip that's just closed still takes hold of whoever the hand comes onto, this long after (s): it needn't close the very frame it gets there.")]
    public float graspFor = 0.25f;
    [Tooltip("How much farther apart your hands must pull to tear a part off, or rip someone in two (m of your own arm: it's scaled with the rig). (A new name: Main and the sandboxes keep the old one's saved value.)")]
    public float pullApart = 0.2f;
    [Range(0.1f, 0.95f)]
    public float snapsAt = 0.5f;
    private bool snapped;
    public float mouthReach = 0.2f;
    public float mouthPull = 0.15f;
    [Tooltip("How many punches before you can rip someone in half: your other hand's grip on their middle, and a pull of your hands apart (a body you can rip whatever's happened to it).")]
    public int punchesBeforeRip;
    [Tooltip("The fastest you can throw a player you let go of (m/s): thrown hard enough into a wall, they die (KillCam).")]
    public float hardestThrow = 14f;
    [Tooltip("How fast the hand that has someone must be going into a wall, a floor or anything solid to kill them with it (m/s of your own arm: it's scaled with the rig).")]
    public float slamSwing = 2.5f;
    [Tooltip("How far out from your hand the body you've got reaches, for what it hits (m, at an ape's own size).")]
    public float heldReach = 0.2f;
    [Tooltip("Someone in each hand: how fast your hands must be closing on each other to smash the two together and kill both (m/s of your own arm: it's scaled with the rig).")]
    public float smashSwing = 2f;
    [Tooltip("Someone in each hand: how close their middles must come, as you see them, for the two to meet (m, at Skull3's size).")]
    public float smashMeet = 0.42f;
    [Tooltip("How fast your free hand must have been going lately (punchSwingLasts), against the one that's holding them, to punch a player you hold (m/s of your own arm: it's scaled with the rig).")]
    public float punchSwing = 1.5f;
    [Tooltip("How long a swing still counts after its fastest (s): a hand slows as it gets there, with nothing there to stop it.")]
    public float punchSwingLasts = 0.2f;
    [Tooltip("How far off their body your fist can be and still land (m of your own arm: it's scaled with the rig, their body isn't).")]
    public float punchReach = 0.12f;
    [Tooltip("How long after a punch the next can land (s), so one swing's one punch.")]
    public float punchEvery = 0.35f;
    [Tooltip("How fast your hand must have been going lately (punchSwingLasts), against the rest of you, to punch someone you aren't holding (m/s of your own arm: it's scaled with the rig). More than a punch at someone you hold: a hand reaching out to grab someone's going about that fast.")]
    public float freePunchSwing = 2f;
    [Tooltip("How fast a punch at someone you aren't holding sends them, on top of how they were going (m/s): the speed of your arm, this much at least and at most.")]
    public float punchShoveLeast = 2.5f;
    [Tooltip("How fast a punch at someone you aren't holding sends them, on top of how they were going (m/s): the speed of your arm, this much at least and at most.")]
    public float punchShoveMost = 4.5f;
    [Tooltip("Knocked flat, the fastest they can go along the floor from it, however fast they were running (m/s).")]
    public float punchShoveLimit = 5f;
    [Tooltip("Having let go of someone, how long before a swing can land (s): the throw's swing is still going, and they're still right there.")]
    public float punchAfterThrow = 0.6f;
    [Tooltip("Someone who's died in your hand stays in it this long at most, for their body to be made there (s).")]
    public float heldDeadFor = 1.5f;
    [Tooltip("The fastest you can throw a body or a part of one (m/s).")]
    public float maxBodyThrow = 9f;
    [Tooltip("Hold the left X button this long to be the ape again (s).")]
    public float backHold = 1f;
    [Tooltip("How much faster you are as a monster (the user, 2026-11-04: \"make the person who is the monster slightly faster than the other players\"): your launches on your arms, or your run on the stick.")]
    public float faster = 1.15f;
    private MonsterCatalog.Entry entry;
    private bool locomotionWasOn = true;
    private MonsterAvatar worn;
    private int wornSkins = -1;
    private CharacterController walker;
    private Vector3 planar;
    private float vy;
    private float backT;
    private float killCooldown;
    private float standHeight;
    private float wornFor;
    private float standEyes;
    private float crawlSize = 1f;
    private bool fitted;
    private float lift;
    private float standHeadY;
    private float tallerFor;
    private float crouchK;
    private float crouchDrop;
    private float standCapsule;
    private float jumpReadyAt;
    private float groundedAt = -10f;
    private float jumpAskedAt = -10f;
    private float crouchClickAt = -10f;
    private bool jumpArmed = true;
    private bool crouchOn;
    public static Vector2? TestRightStick;
    private bool eyeLevel;
    private Transform feetMark;
    public static bool EyeLevelForTest;
    private Vector3 floatBy;
    private bool floatThrough;
    private int floatFrame = -10;
    private RigidbodyInterpolation interp = RigidbodyInterpolation.Interpolate;
    private float maxArm;
    private float unstick;
    private float minCast;
    private float velLimit;
    private float maxJump;
    private float jumpBy;
    private Vector3 offL;
    private Vector3 offR;
    private bool crawling;
    private bool gripL;
    private bool gripR;
    private bool wasGripL;
    private bool wasGripR;
    private bool ripping;
    private bool ripWhole;
    private Vector3 lastL;
    private Vector3 lastR;
    private Vector3 velL;
    private Vector3 velR;
    private Vector3 throwL;
    private Vector3 throwR;
    private Vector3 lastRealL;
    private Vector3 lastRealR;
    private Vector3 realVelL;
    private Vector3 realVelR;
    private float punchIn;
    private float swungFor;
    private Vector3 swung;
    private Quaternion turnWas = Quaternion.identity;
    private bool justSnapped;
    private readonly Vector3[] armWas = new Vector3[2];
    private readonly Vector3[] armSwung = new Vector3[2];
    private readonly Vector3[] armNow = new Vector3[2];
    private readonly Vector3[] drawnWas = new Vector3[2];
    private readonly Vector3[] drawnNow = new Vector3[2];
    private readonly float[] armSwungAt = new float[2];
    private readonly float[] armLostAt = new float[] { -10f, -10f };
    private readonly int[] deadBody = new int[] { -1, -1 };
    private readonly float[] deadSince = new float[2];
    private NetworkApe held;
    private GillaDummy heldDummy;
    private bool heldRight;
    private float heldSince;
    private NetworkApe second;
    private GillaDummy secondDummy;
    private bool secondRight;
    private float secondSince;
    private ApePart ripPart;
    private float ripStart;
    private float ripStartReal;
    private readonly int[] bodyOf = new int[] { -1, -1 };
    private readonly int[] bodyPart = new int[] { -1, -1 };
    private readonly GillaPieceId[] pieceIn = new GillaPieceId[2];
    private int ripBody = -1;
    private int ripBodyPart;
    private bool ripBodyRight;
    private float ripBodyStart;
    private float ripBodyStartReal;
    private int awaitBody = -1;
    private int awaitPart;
    private bool awaitRight;
    private float awaitUntil;
    private float nextAtRest;
    public static int TestGrips = -1;
    public static float TestBite = -1f;
    public static Vector2? TestStick;
    public static Action TestEachFrame;
    private float snaredTill;
    private float struggleBuzz;
    private Vector3 snaredAt;
    private Vector3 snaredHead;
    private bool wasSnared;
    private float walkingAt = -1f;
    private Vector3 roomVel;
    private Vector3 roomWas;
    private int fistsFrame = -10;
    private bool spawnRoomTold;
    private bool shopTold;
    public static bool TestAnyHandPunches;
    private readonly List<Vector3> touching = new List<Vector3>(4);
    private float closedL = -10f;
    private float closedR = -10f;
    // In eye spreads (MouthNow scales it by the worn body's EyeSpread), read from the build's binary.
    private static readonly Vector3 MouthFromEyes = new Vector3(0f, -0.5654122f, 0.5555556f);
    private bool biteHeld;
    private float biteFrom;
    private float bitFor;
    private int biteFrame = -10;
    private NetworkApe bitten;
    private GillaDummy bittenDummy;
    private float chewAt;
    private float gnawAt;
    private bool chewed;
    private bool spurted;

    // RECOVERY: kept for the scene (Main.unity stores them; not in the build, nothing reads them).
    [HideInInspector] public float skewerThrust = 1.2f;
    [HideInInspector] public float skewerChop = 3f;
    [HideInInspector] public float skewerSlide = 0.45f;
    [HideInInspector] public float skewerFriction = 0.6f;
    [HideInInspector] public float skewerLowest = 0.3f;
    [HideInInspector] public float skewerMonsterHarm = 60f;
    [HideInInspector] public float neverHeldAfter = 3f;

    // ---- stored properties (the build's auto-properties) ----
    public int SqueezedApart { get; private set; }
    public int PunchedApart { get; private set; }
    public string LastBurst { get; private set; } = "";
    public int Chops { get; private set; }
    public int ChopsThrough { get; private set; }
    public string LastChop { get; private set; } = "";
    public string LastNoChop { get; private set; } = "";
    public string LastChopOut { get; private set; } = "";
    public int PiecesCut { get; private set; }
    public int Carves { get; private set; }
    public int CarvesThrough { get; private set; }
    public int Severed { get; private set; }
    public string LastSever { get; private set; } = "";
    public string LastCarve { get; private set; } = "";
    public string LastCarveOut { get; private set; } = "";
    public string LastOnInBody { get; private set; } = "";
    public string CarveRefused { get; private set; } = "";
    public int Hooks { get; private set; }
    public string LastHook { get; private set; } = "";
    public GoreSection LastHookPart { get; private set; }
    public int HookStabs { get; private set; }
    public int HookJabs { get; private set; }
    public int HookHeadKills { get; private set; }
    public int Stabs { get; private set; }
    public static MonsterPlayer Local { get; private set; }
    public static int Current { get; private set; }
    public static float ApeSize { get; private set; } = 1f;
    public float SpawnRoomToldAt { get; private set; } = -999f;
    public float ShopToldAt { get; private set; } = -999f;
    // RECOVERY: static here (the build's is per instance) because the owner's GillaMonsterKillTest reads MonsterPlayer.HeadsBitten.
    public static int HeadsBitten { get; private set; }

    // RECOVERY: kept for project callers (not in build): GillaMonsterKills reads these; the build's are DummyInHand / DummyInOtherHand.
    internal GillaDummy HeldDummyNow => heldDummy;
    internal GillaDummy SecondDummyNow => secondDummy;

    public static event Action RigChanging;
    public static event Action RigChanged;
}
