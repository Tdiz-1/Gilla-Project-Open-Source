// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's additions to NetworkApe: its newer networked state, the runtime state that goes with
// it and the small read-only views other code asks for. (Reconstructed from the build's metadata; the
// older version's state is in NetworkApe.cs and is untouched: the Unity-serialized fields are the same.)
using System;
using System.Collections.Generic;
using Fusion;
using Photon.Voice.Fusion;
using UnityEngine;

public partial class NetworkApe
{
    // ---- networked (Fusion state, not Unity-serialized) -------------------------------------------
    // Parts that came off in gore (a blast, a crush) rather than whole, as Torn's bits.
    [Networked] private byte Broken { get; set; }
    // Parts a saw took off (Torn's bits), and where each was cut: xyz the cut's normal in the head's
    // space (out, to the piece), w the plane's offset there (dot(normal, point) in the head's space).
    [Networked] private byte SawnParts { get; set; }
    [Networked] private Vector4 SawHead { get; set; }
    [Networked] private Vector4 SawArmL { get; set; }
    [Networked] private Vector4 SawArmR { get; set; }
    // Who this player holds in each hand (a monster holding apes), so the held can tell they still are.
    [Networked] private PlayerRef HoldsLeft { get; set; }
    [Networked] private PlayerRef HoldsRight { get; set; }
    // A moderator's ban hammer is out in their hand.
    [Networked] private NetworkBool HammerOut { get; set; }
    // The owner's wounds, so a late joiner (or one who missed an RPC) sees the same body: the last 24,
    // each xyz the body-space point and w its section (whole part) and radius (fraction, see WoundCode).
    [Networked] private int WoundsMade { get; set; }
    [Networked] private int WoundsCleared { get; set; }
    [Networked, Capacity(WoundsKept)] private NetworkArray<Vector4> Wounds => default;
    // What's splashed on the owner (GillaSplatter's body splats), the last 16.
    [Networked] private int SplashesMade { get; set; }
    [Networked, Capacity(SplashesKept)] private NetworkArray<Vector4> Splashes => default;
    // The owner's LIV camera as others see it: its state (0: not out), where and how it's turned.
    [Networked] private byte LivCam { get; set; }
    [Networked] private Vector3 LivCamAt { get; set; }
    [Networked] private Quaternion LivCamTurn { get; set; }
    // The owner's peer pass (GillaPeerCheck), its bytes packed four to an int.
    [Networked, Capacity(PassWordsKept)] private NetworkArray<int> PassWords => default;
    [Networked] private short PassLength { get; set; }

    private const int WoundsKept = 24;
    private const int SplashesKept = 16;
    private const int PassWordsKept = 87;
    private const int MostPassBytes = PassWordsKept * 4;

    // ---- runtime ----------------------------------------------------------------------------------
    // A second ape of a player who already has one here (a respawn racing a despawn): kept out of All.
    private bool extra;
    // Muted by the moderators (the owner says so: GillaModeration's mute), not by you.
    private bool mutedByUs;
    private byte brokenHere;
    private float brokenHereAt = -10f;
    private VoiceNetworkObject voiceIn;
    private PlayerRef lastHolder = PlayerRef.None;
    private float lastHeldAt = -10f;
    // The least and most a player may be sized to (ModMenu's sizes: the owners' smallest and largest).
    private static readonly float SoldLeast = 0.1f;
    private static readonly float SoldMost = 2f;
    // Jumps (how far the head went at once), for whether a far hit was really from far.
    private Vector3 lastHeadAt;
    private Vector3 spanFrom;
    private float spanAt;
    private float jumpedAt = -10f;
    private bool headSeen;
    // Rate budgets per sender: mesh work (saws, slices), harm, and the owner's own body events.
    private static readonly Dictionary<PlayerRef, Budget> meshBudgets = new Dictionary<PlayerRef, Budget>();
    private static readonly Dictionary<PlayerRef, Budget> harmBudgets = new Dictionary<PlayerRef, Budget>();
    private static readonly Dictionary<PlayerRef, Budget> ownBudgets = new Dictionary<PlayerRef, Budget>();
    private float moderatedAt = -100f;
    // How a part torn off in someone's hand drops (no fling).
    private static readonly Vector3 Dropped = new Vector3(0f, -0.3f, 0f);
    private int splashesSeen;
    private float splashLookAt;
    private Dismemberment healedFrom;
    private static readonly Dismemberment[] oneCopy = new Dismemberment[1];
    private int woundsSeen;
    private int clearsSeen;
    private float reconcileAt;
    private float bodySaidAt = -10f;
    private float holdLostFor;
    // Pose: see NetworkApe.Pose.cs.
    public static bool PoseAtTickTime = true;
    public static event Action AfterLocalTick;
    public static Action BeforeRigPose;
    private readonly RigPose[] rigPoses = new RigPose[RigPosesKept];
    private int rigPoseCount;
    private int rigPoseLast = -1;
    private int tickInFrame;
    private float anchorTime;
    private float anchorAlpha;
    private float lookBack = 1f / 72f;
    private bool anchorKnown;
    private float tornShownAt = -10f;
    private float monsterShownAt = -10f;
    private float nextWeigh;
    private float healedHereAt = -10f;
    private float clearedHereAt = -10f;
    private float nickShownAt = -10f;
    private float titleShownAt = -10f;
    private int shownTitle = -1;
    private string photonUser;
    private bool proofFake;
    private float accountSince;
    private float proofChecksFrom;
    private int proofChecksMade;
    private int sentPassVersion = -1;
    private float passSince;
    private float nextPassLook;
    private int passSeen = -1;
    private GillaPeerCheck.Verdict passVerdict;
    private uint passEnds;
    private string passPlayFabId;
    private uint passIssued;
    private byte[] passBytes;
    private float nextPassAsk;
    private GillaLivCameraRemote livCam;
    private NetworkString<_32> livCamNick;
    private string livCamName = "";
    private float yankedAt = -10f;
    private readonly float[] sawnHereAt = { -10f, -10f, -10f };

    private struct Budget
    {
        public float left;
        public float at;
    }

    // ---- views --------------------------------------------------------------------------------------
    // The monster they're shown as here (none while a body of theirs is fresh: it's drawn as the ape).
    private byte MonsterShown
    {
        get
        {
            if (!Live) return 0;
            return Monster;
        }
    }

    public CosmeticWearer Wearer { get { return wearer; } }

    // Who holds them now, while it's still so (Holder, as the owner last said it).
    public PlayerRef HolderNow
    {
        get
        {
            if (!Live) return PlayerRef.None;
            return Holder;
        }
    }

    // The owner said the moderators have muted them (their voice doesn't go out; this keeps it quiet
    // here too, in case it does).
    // Muted by the moderators: yours as they've told you (GillaModeration.Silenced), anyone's as the
    // server's published list says (GillaOwned.ServerMutedIfKnown: nobody without the server's data).
    public bool MutedByModerators { get { return mutedByUs || GillaOwned.ServerMutedIfKnown(accountId); } }

    // How big they are: the owner's ape size, as far as anyone may be.
    public float SizeNow
    {
        get
        {
            if (!Live) return 1f;
            if (Object.HasStateAuthority) return SaneSize(MonsterPlayer.ApeSize);
            return SizeAllowed(SaneSize(Size));
        }
    }

    // What the saw has taken off them (Torn's bits).
    private byte Sawn
    {
        get
        {
            if (!Live) return 0;
            return SawnParts;
        }
    }

    public bool IsTorn(ApePart part)
    {
        return IsTorn((int)part);
    }

    // Whether the part came off in gore (shattered), not whole.
    public bool IsBroken(ApePart part)
    {
        if (!Live) return false;
        int bit = TornBit(part);
        return ((brokenHere | Broken) & bit) != 0;
    }

    private Vector3 Fling(ApePart part)
    {
        return Fling((int)part);
    }
}
