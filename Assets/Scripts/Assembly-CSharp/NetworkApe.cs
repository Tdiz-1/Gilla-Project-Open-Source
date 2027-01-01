// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL) -- not the original source.
// NetworkApe: fields, nested types and [Networked] state, exactly as the build declares them.
using System;
using System.Collections;
using System.Collections.Generic;
using Fusion;
using Photon.Voice.Fusion;
using UnityEngine;

[DefaultExecutionOrder(200)]
public partial class NetworkApe : NetworkBehaviour
{
	private struct RigPose
	{
		public float t;

		public Vector3 head;

		public Vector3 left;

		public Vector3 right;

		public Quaternion headRot;

		public Quaternion leftRot;

		public Quaternion rightRot;
	}

	public Transform head;

	public Transform leftHand;

	public Transform rightHand;

	public GameObject ape;

	public ApeColor color;

	public ApeFace face;

	public HandPoser fingersL;

	public HandPoser fingersR;

	public Dismemberment tearing;

	public Material tagMaterial;









	private int appliedRgb = -1;

	private int appliedTorn = -1;

	private float tornOffSince = -1f;

	private static readonly ApePart[] AllParts = (ApePart[])Enum.GetValues(typeof(ApePart));

	private byte tornHere;

	private float tornHereAt;

	// RECOVERY: internal (private in the build) for project callers: GillaPickaxe, MonsterPlayer.
	internal GillaHeldApe drawn;

	private GillaLimp limp;

	private GillaPoseSmoothing smoothing;

	private int appliedMonster;

	private int appliedSkin;

	private long appliedCos = -1;

	private int appliedMouth = -1;

	private int weighedMouth = -1;

	private CosmeticWearer wearer;

	private readonly byte[] cos = new byte[9];

	private readonly byte[] said = new byte[9];

	private long weighedCos = -1;

	private int weighedOwned = -1;

	private bool weighedTrusted;

	private bool someHidden;

	private float recheckAt;



	private bool started;

	private bool extra;

	// RECOVERY: internal (private in the build) for project callers: GillaPickaxe, MonsterPlayer.
	internal int owner;

	// RECOVERY: internal (private in the build) for project callers: GillaPickaxe, MonsterPlayer, sandbox Tank/Sander.
	internal PlayerRef ownerRef;

	private MonsterAvatar monsterBody;

	private ApeAvatarDriver driver;

	private int punches;

	private int seenHits;

	private float hiddenTill;

	private float bodyLeftAt = -10f;

	private float rippedAt = 0f;

	private float bodyHereAt = 0f;

	private Dismemberment tornFrom;

	private VoicePitch pitch;

	private NameTag nameTag;

	private string sentName;

	private string sentId;

	private NetworkString<_32> knownId;

	private string accountId = "";

	private AudioSource voiceOut;

	private bool mutedHere;

	private bool mutedByUs;

	public static readonly List<NetworkApe> All = new List<NetworkApe>();

	private byte brokenHere;

	private float brokenHereAt;

	private float bladeDrawn;

	private int bladeDrawnFrame = -10;

	private bool hookNamed;

	private bool hookLeftKept;

	private Vector3 hookLeftAt;

	private Quaternion hookLeftTurn = Quaternion.identity;

	private Transform hookLeft;

	private float blade2Drawn;

	private int blade2Frame = -10;

	private NetworkString<_32> accountIdOf;

	private string accountIdText = "";


	private PlayerRef lastHolder;

	private float lastHeldAt = -100f;



	private float catchSeen = 0f;

	private float notHeldAt = -1f;

	private float notHeldSaidAt = -100f;

	// The smallest and largest sizes sold in the size menu (ModMenu.SoldSizes), 0 if none.
	private static readonly float SoldLeast = SoldBound(false);

	private static readonly float SoldMost = SoldBound(true);

	public static bool InvisibleHere;

	private readonly HashSet<Renderer> unseenOff = new HashSet<Renderer>();

	private readonly List<Renderer> unseenFound = new List<Renderer>();

	private static int freezeFrame;

	private static bool othersFreeze;












	private float groupAt = -999f;

	private static readonly MonsterPlayer.ProngCut[] prongsTaken = new MonsterPlayer.ProngCut[4];

	private SkewerBlades.Ride skewerRide;

	private SkewerBlades.Ride skewerRide2;

	public static readonly Vector3 Dropped = Vector3.down * 0.5f;

	private static GillaGoreAssets gore;

	private int splashesSeen = -1;

	private float splashLookAt;

	private Dismemberment healedFrom;

	private Dismemberment[] oneCopy;

	private int woundsSeen = -1;

	private int clearsSeen = -1;

	private float reconcileAt;

	private float squashedAt = -10f;

	private static byte tearsComing;

	private float holdLostFor;

	public static bool PoseAtTickTime = true;

	public static Action<NetworkApe> AfterLocalTick;

	public static Action BeforeRigPose;

	private readonly RigPose[] rigPoses = new RigPose[12];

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

	private float healedHereAt = 0f;

	private float clearedHereAt = 0f;






	private string nameShown;

	private NetworkString<_32> nameFrom;



	private int titleShown;

	private int levelShown = -1;

	private int streakShown;

	private float knockedHereAt = -100f;





	private static readonly byte HeadBit = 1;


	private string photonUser = "";


	private float accountSince;

	private static readonly string[] StaffTitles = new string[] { "OwnerTag", "CreatorTag", "DevTag", "ModeratorTag", "AdminTag" };

	private string uidKeyFor;

	private string uidKeyText = "";
















	private float skinShownAt = -10f;

	private static byte grinnerNumber;

	private GillaPoseCodec.Words poseSent;

	private bool poseFresh = true;

	private int poseStill;

	private static int poseAt = -1;

	private GillaLivCameraRemote livCam;

	private string livCamName = "";

	// RECOVERY: unsure -- the build fills this from a static data blob the dump doesn't show; -10 (long ago) like the other times.
	private readonly float[] sawnHereAt = new float[] { -10f, -10f, -10f };

	[Networked]
	private NetworkString<_32> Nick { get; set; }

	[Networked]
	private int FurRgb { get; set; }

	[Networked]
	private byte VoiceStep { get; set; }

	[Networked]
	private int FingersL { get; set; }

	[Networked]
	private int FingersR { get; set; }

	[Networked]
	private byte Torn { get; set; }

	[Networked]
	private byte Broken { get; set; }

	[Networked]
	private byte SawnParts { get; set; }

	[Networked]
	private Vector4 SawHead { get; set; }

	[Networked]
	private Vector4 SawArmL { get; set; }

	[Networked]
	private Vector4 SawArmR { get; set; }

	[Networked]
	private int Doors { get; set; }

	[Networked]
	private int DoorsVersion { get; set; }

	[Networked]
	private int DoorsBy { get; set; }

	[Networked]
	private int ModeShut { get; set; }

	[Networked]
	private int ModeBroken { get; set; }

	[Networked]
	private int ModeDoorsVersion { get; set; }

	[Networked]
	private int ModeDoorsBy { get; set; }

	[Networked]
	private byte Monster { get; set; }

	[Networked]
	private byte MonsterSkin { get; set; }

	[Networked]
	private NetworkBool Caught { get; set; }

	[Networked]
	private PlayerRef Holder { get; set; }

	[Networked]
	private NetworkBool HolderRight { get; set; }

	[Networked]
	private Vector3 HolderEyes { get; set; }

	[Networked]
	private byte HolderBlade { get; set; }

	[Networked]
	private Quaternion HolderTurn { get; set; }

	[Networked]
	private Quaternion HolderBody { get; set; }

	[Networked]
	private byte HolderBlade2 { get; set; }

	[Networked]
	private Vector3 HolderEyes2 { get; set; }

	[Networked]
	private Quaternion HolderTurn2 { get; set; }

	[Networked]
	private byte HolderThick { get; set; }

	[Networked]
	private byte HolderHook { get; set; }

	[Networked]
	private byte PlacesHeld { get; set; }

	[Networked]
	private PlayerRef HoldsLeft { get; set; }

	[Networked]
	private PlayerRef HoldsRight { get; set; }

	[Networked]
	[Capacity(6)]
	private NetworkArray<PlayerRef> HoldsOnBlades => default;

	[Networked]
	private byte Hits { get; set; }

	[Networked]
	private NetworkBool Down { get; set; }

	[Networked]
	private byte CosHead { get; set; }

	[Networked]
	private byte CosFace { get; set; }

	[Networked]
	private byte CosEyes { get; set; }

	[Networked]
	private byte CosBody { get; set; }

	[Networked]
	private byte CosHands { get; set; }

	[Networked]
	private byte CosBack { get; set; }

	[Networked]
	private NetworkString<_32> CloudId { get; set; }

	[Networked]
	private ushort LevelNow { get; set; }

	[Networked]
	private byte CosSkin { get; set; }

	[Networked]
	private byte CosToy { get; set; }

	[Networked]
	private byte Title { get; set; }

	[Networked]
	private float Size { get; set; }

	[Networked]
	private byte ToyHeld { get; set; }

	[Networked]
	private NetworkBool HammerOut { get; set; }

	[Networked]
	private byte SnowHeld { get; set; }

	[Networked]
	private byte CocoaHeld { get; set; }

	[Networked]
	private int WoundsMade { get; set; }

	[Networked]
	private int WoundsCleared { get; set; }

	[Networked]
	[Capacity(24)]
	private NetworkArray<Vector4> Wounds => default;

	[Networked]
	private int SplashesMade { get; set; }

	[Networked]
	[Capacity(16)]
	private NetworkArray<Vector4> Splashes => default;

	[Networked]
	private NetworkBool NoPunches { get; set; }

	[Networked]
	private byte LivCam { get; set; }

	[Networked]
	private Vector3 LivCamAt { get; set; }

	[Networked]
	private Quaternion LivCamTurn { get; set; }

	[Networked]
	private ushort Smashed { get; set; }

	[Networked]
	private int GameBuild { get; set; }

	[Networked]
	private NetworkBool FreezesMonsters { get; set; }

	[Networked]
	private NetworkBool Invisible { get; set; }

	[Networked]
	private byte CosMouth { get; set; }

	[Networked]
	private float WalkingAt { get; set; }

	[Networked]
	private int Streak { get; set; }

	[Networked]
	private byte StreakBack { get; set; }

	[Networked]
	private int PoseCell { get; set; }

	[Networked]
	private int PoseHeadX { get; set; }

	[Networked]
	private int PoseHeadY { get; set; }

	[Networked]
	private int PoseHeadZ { get; set; }

	[Networked]
	private int PoseHeadTurn { get; set; }

	[Networked]
	private int PoseLeftA { get; set; }

	[Networked]
	private int PoseLeftB { get; set; }

	[Networked]
	private int PoseRightA { get; set; }

	[Networked]
	private int PoseRightB { get; set; }

	[Networked]
	private byte PoseBeat { get; set; }

	// .cctor: min (or max) of ModMenu.SoldSizes, as the build's static constructor computes it.
	private static float SoldBound(bool most)
	{
		float[] sizes = ModMenu.SoldSizes;
		if (sizes == null || sizes.Length == 0)
		{
			return 0f;
		}
		float v = sizes[0];
		for (int i = 1; i < sizes.Length; i++)
		{
			v = most ? Mathf.Max(v, sizes[i]) : Mathf.Min(v, sizes[i]);
		}
		return v;
	}
}
