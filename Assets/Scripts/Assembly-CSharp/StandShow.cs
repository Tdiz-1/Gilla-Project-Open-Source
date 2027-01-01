// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (cpp2il ISIL of StandShow, 302 methods), method by method.
// StandShow: the figure on a show stand acting out a little loop of its own (the bundles room's apes and
// the monster shop's monsters). The apes are posed from key poses (spine, head, two IK'd hands, fingers by
// shape), keyed per act, baked and looped with breaths; each act has its props (apple, revolver, hat, tie,
// chain, shades, coin, goggles, hammer, tape roll, cane, Christmas hat). The monsters keep their Animator's
// idle and get moves on top of it. Nothing here touches the network or the shop: it's for show.
// The class is split by group of acts over partial files:
//   StandShow.cs            nested types, fields, static tables
//   StandShow.Rig.cs        body frame, small key helpers, the arm IK (Reach, Spread, Twist), LookAt
//   StandShow.Pose.cs       keys (K, Loop), Build/Bake/Sample, PoseAt, Fresh, Rest
//   StandShow.Setup.cs      Awake/Prepare/MakeArm, LateUpdate, Routine and the per-act dispatch
//   StandShow.Classic.cs    Nerd, Cowboy, Vip, Boss, Pvp and the thrown props
//   StandShow.Work.cs       Construction (goggles, hammer) and Bandage (tape roll)
//   StandShow.Christmas.cs  Snowman, Elf, EvilSanta (hat, cane, mouth)
//   StandShow.Monster.cs    Robot, Rot, Crush, Pickaxe, Skewer, Auger, Grapple, Brute and the finger rig
//   StandShow.Hands.cs      baked clips, ape fingers, the toy held in the left hand
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class StandShow : MonoBehaviour
{
	// A thrown thing's flight: leaves the hand at `from`, is caught at `to` (seconds in the loop).
	private struct Toss
	{
		public float from;
		public float to;
		public float turns;
		public float miss;
		public float boost;
		public float apex;
		public float sweep;
		public Vector3 a;
		public Vector3 b;
		public Vector3 v;
		public Vector3 round;
		public Vector3 sweepAxis;
		public Quaternion ra;
		public Quaternion rb;
		public Key[] after;
	}

	[Flags]
	private enum ClipKind : byte
	{
		Turn = 1,
		Place = 2,
		Size = 4,
		Stretch = 8,
		Shape = 16,
		Shown = 32
	}

	private class ClipTrack
	{
		public ClipKind kind;
		public int at;
		public Transform bone;
		public Vector3 size;
		public Renderer drawn;
		public SkinnedMeshRenderer[] skins;
		public int[] shapes;
		public float weight = -1f;
	}

	private class BakedClip
	{
		public int frames;
		public int channels;
		public float fps;
		public ClipTrack[] tracks;
		public short[] data;
		public float[] low;
		public float[] step;
		public float[] now;
	}

	private struct Knuckle
	{
		public Transform bone;
		public Vector3 axis;
		public float most;
		public int finger;
		public int joint;
		public Quaternion rest;
	}

	public enum Act
	{
		Nerd = 0,
		Boss = 1,
		Cowboy = 2,
		Vip = 3,
		Robot = 4,
		Rot = 5,
		Crush = 6,
		Pickaxe = 7,
		Snowman = 8,
		Elf = 9,
		Skewer = 10,
		EvilSanta = 11,
		Pvp = 12,
		Auger = 13,
		Grapple = 14,
		Brute = 15,
		Bandage = 16,
		Construction = 17
	}

	// A hand's key: where it goes (`at`, in the body's frame), how much of it (on), the elbow's way, the
	// fingers' way, the palm's way, and how much the point rides on the chest / head as they move.
	protected struct ArmKey
	{
		public float on;
		public Vector3 at;
		public Vector3 elbow;
		public Vector3 finger;
		public Vector3 palm;
		public float chest;
		public float head;
	}

	// A key pose at t seconds: spine and head turn (degrees), the hands, the act's extras, and stop.
	protected class Key
	{
		public float t;
		public Vector3 spine;
		public Vector3 head;
		public ArmKey l;
		public ArmKey r;
		public float[] e = new float[5];
		public bool stop;
	}

	protected class Arm
	{
		public bool left;
		public Transform upper;
		public Transform lower;
		public Transform hand;
		public Transform index;
		public Transform pinkie;
		public Quaternion upperRest;
		public Quaternion lowerRest;
		public Quaternion handRest;
		public Vector3 shoulderAt;
		public float upperLen;
		public float lowerLen;
		public Vector3 fingerOwn;
		public Vector3 palmOwn;
		public Quaternion upperBind;
		public Quaternion lowerBind;
		public Quaternion handBind;
		public bool hasBind;
		public ArmKey idle;
		public float palmLen;
		public float twist;
		public float twistAt;
		public bool twistKnown;
		public float twistHalf;

		public float Length
		{
			get { return upperLen + lowerLen; }
		}
	}

	// ---- Classic acts' props ----
	private Transform apple;
	private Transform revolver;
	private Transform revolverSpin;
	private Transform hat;
	private Transform tie;
	private Transform chain;
	private Transform shades;
	private Transform sawNose;
	private Renderer appleSkin;
	private Vector3 appleRestPos;
	private Vector3 revolverRestPos;
	private Vector3 hatRestPos;
	private Vector3 tieRestPos;
	private Vector3 chainRestPos;
	private Vector3 shadesRestPos;
	private Quaternion appleRestRot;
	private Quaternion revolverRestRot;
	private Quaternion hatRestRot;
	private Quaternion tieRestRot;
	private Quaternion chainRestRot;
	private Quaternion shadesRestRot;
	private Vector3 hatPivot;
	private Vector3 hatFront;
	private Vector3 tieKnot;
	private Vector3 chainFront;
	private Vector3 chainTop;
	private Vector3 shadesBridge;
	private RobotSaw saw;
	private readonly List<Toss> tosses = new List<Toss>();
	private Transform coin;
	private Renderer coinSkin;
	private Renderer revolverSkin;
	private Vector3 coinOnThumb;
	private Vector3 coinInPalm;
	private Quaternion coinOnThumbTurn;
	private Quaternion coinInPalmTurn;
	private Transform jawBone;
	private Vector3[] lookPath;
	private Vector3 thrownMiddle;
	private bool flying;

	// Chest surface (front depth by height), from the ape's mesh.
	private static readonly float[] ChestY = { 0.12f, 0.2f, 0.28f, 0.36f, 0.44f, 0.52f, 0.6f };
	private static readonly float[] ChestMid = { 0.145f, 0.161f, 0.162f, 0.175f, 0.176f, 0.162f, 0.153f };
	private static readonly float[] ChestSide = { 0.105f, 0.133f, 0.136f, 0.149f, 0.144f, 0.128f, 0.109f };
	private static readonly float[] SuitMid = { 0.166f, 0.181f, 0.185f, 0.194f, 0.195f, 0.186f, 0.17f };
	private static readonly float[] SuitSide = { 0.149f, 0.161f, 0.16f, 0.169f, 0.175f, 0.147f, 0.13f };

	// ---- Construction (goggles, hammer) ----
	private static readonly Vector3 GogglePivot = new Vector3(0f, 1.02f, -0.07f);
	private static readonly Vector3 GoggleGrip = new Vector3(0.19f, 0.905f, 0.265f);
	private static readonly Vector3 GripFinger = new Vector3(-0.3f, 0.45f, 0.84f);
	private static readonly Vector3 GripPalm = new Vector3(-0.92f, 0.1f, -0.3f);

	// Finger shapes: per finger (index, middle, ring, pinkie) the curl of the first joint, the next two
	// joints' share, and the thumb's three joints.
	private static readonly float[][] Fist = { new[] { 0.95f, 1f, 0.95f, 0.9f }, new[] { 1f, 1.05f, 1f, 0.95f }, new[] { -0.2f, -0.12f, -0.05f } };
	private static readonly float[][] Pinch = { new[] { 0.22f, 0.5f, 0.6f, 0.6f }, new[] { 0.52f, 0.58f, 0.52f, 0.48f }, new[] { 0.28f, 0.4f, 0.42f } };
	private static readonly float[][] Open = { new[] { 0.04f, 0.06f, 0.06f, 0.06f }, new[] { 0.08f, 0.1f, 0.1f, 0.1f }, new[] { -0.1f, -0.06f, -0.04f } };
	private static readonly float[][] Splay = { new[] { -0.16f, -0.12f, -0.08f, -0.06f }, new[] { -0.14f, -0.12f, -0.08f, -0.06f }, new[] { -0.18f, -0.14f, -0.1f } };
	private static readonly float[][] Loose = { new[] { 0.18f, 0.22f, 0.2f, 0.18f }, new[] { 0.22f, 0.28f, 0.26f, 0.22f }, new[] { 0.1f, 0.1f, 0.08f } };
	private static readonly float[][] Pads = { new[] { 0.14f, 0.18f, 0.16f, 0.14f }, new[] { 0.2f, 0.24f, 0.22f, 0.2f }, new[] { 0.06f, 0.08f, 0.08f } };
	private static readonly float[][] Cup = { new[] { 0.3f, 0.34f, 0.3f, 0.26f }, new[] { 0.36f, 0.4f, 0.36f, 0.32f }, new[] { 0.08f, 0.1f, 0.1f } };
	private static readonly float[][] Clench = { new[] { 0.6f, 0.62f, 0.55f, 0.5f }, new[] { 0.62f, 0.66f, 0.6f, 0.55f }, new[] { 0.35f, 0.4f, 0.35f } };
	private static readonly float[][] Hip = { new[] { 0.32f, 0.38f, 0.34f, 0.3f }, new[] { 0.36f, 0.42f, 0.38f, 0.34f }, new[] { 0.16f, 0.2f, 0.18f } };

	private Transform goggles;
	private Vector3 gogglesRestPos;
	private Vector3 gogglePivotOwn;
	private Vector3 goggleAxisOwn;
	private Vector3 goggleAheadOwn;
	private Quaternion gogglesRestRot;

	private static readonly Vector3 HammerAt = new Vector3(-0.44f, 0.48f, 0.34f);
	private static readonly Vector3 HammerShaft = new Vector3(-0.3f, 0.32f, -0.9f);
	private static readonly Vector3 HammerFace = new Vector3(-0.1f, 0.94f, 0.32f);
	private static readonly Vector3 HammerElbow = new Vector3(-0.8f, -0.6f, 0.15f);
	private static readonly Vector3 HammerShift = new Vector3(0f, 0.035f, 0.02f);
	private Transform hammer;
	private Vector3 hammerShaftOwn;
	private Vector3 hammerFaceOwn;

	// ---- Bandage (tape roll) ----
	private static readonly Vector3 WrapPalm = new Vector3(0f, -0.5f, -0.85f);
	private static readonly Vector3 WrapElbow = new Vector3(1f, -0.4f, -0.3f);
	private static readonly Vector3 PatFinger = new Vector3(-0.75f, -0.55f, 0.2f);
	private static readonly Vector3 PatPalm = new Vector3(-0.6f, -0.3f, -0.75f);
	private Transform roll;
	private Transform rollStrip;
	private Renderer stripSkin;
	private Renderer tailSkin;
	private Vector3 rollRestPos;
	private Vector3 stripRestPos;
	private Vector3 stripRestScale;
	private Vector3 rollAxisOwn;
	private Vector3 rollSideOwn;
	private Vector3 stripAlongOwn;
	private Vector3 stripAcrossOwn;
	private Vector3 stripStartOwn;
	private Vector3 rollSeen;
	private Quaternion rollRestRot;
	private Quaternion stripRestRot;
	private float rollRound;
	private float stripWorldLen;
	private int stripAlongIndex;
	private bool rollSeenSet;

	// ---- Christmas (cane, hat, mouth) ----
	private Transform cane;
	private Transform caneGrip;
	private Renderer caneSkin;
	private Renderer hatSkin;
	private Vector3 caneRestPos;
	private Vector3 caneOwn;
	private Quaternion caneRestRot;
	private List<ValueTuple<SkinnedMeshRenderer, int>> mouths;
	private Vector3 hatInHand;
	private Quaternion hatInHandTurn;
	private bool hatGripped;

	// ---- Baked clips ----
	private BakedClip clip;
	private Vector3 clipRestAt;
	private Quaternion clipRestTurn;
	private float clipScale;

	// ---- Hands ----
	private static readonly float[] Relaxed = { 0.22f, 0.28f, 0.12f };
	private ToyHold leftHold;
	private Vector3 leftThumbOut;
	private Vector3 leftThumbRoll;
	private float leftClosed;
	private Vector3 guardAt;
	private bool guardKnown;

	// ---- Monsters ----
	private List<Knuckle> knucklesL;
	private List<Knuckle> knucklesR;
	private Transform shoulderL;
	private Transform shoulderR;
	private Quaternion shoulderRestL;
	private Quaternion shoulderRestR;
	private float liftL;
	private float liftR;
	private Transform bladeL;
	private Transform bladeTipL;
	private Transform bladeR;
	private Transform bladeTipR;
	private AugerDrill drillShown;
	private Transform drillRoot;
	private Transform drillTip;
	private bool drillRight = true;
	private static readonly float[] SlingFrom = { 0.4f, 6f };
	private GrappleHook hookShown;
	private Transform hookTip;

	// ---- Serialized (the scene sets these) ----
	public Act act;
	public float speed = 1f;
	public Transform stand;

	// ---- The rig and the loop ----
	protected Transform spine;
	protected Transform chest;
	protected Transform neck;
	protected Transform head;
	protected Quaternion spineRest;
	protected Quaternion chestRest;
	protected Quaternion neckRest;
	protected Quaternion headRest;
	protected Arm armL;
	protected Arm armR;
	protected Animator animator;
	protected bool ready;
	private Vector3 restOrigin;
	private Quaternion restTurn;
	private Matrix4x4 chestRestToStand;
	private Matrix4x4 headRestToStand;
	private float loop = 8f;
	private float breath = 3.2f;
	private float breathDepth = 1f;
	private float soften = 0.09f;
	private Vector3 sunk;
	private List<Key> keys;
	private float[][] table;
	private float[] times;
	// The two quaternion channels of a baked row (spine at 13, head at 28; see Build).
	private static readonly int[] QuatAt = { 13, 28 };
	private float[][] baked;
	private readonly float[] now = new float[41];
	private float clock;
	private float poseTime;
	private Renderer[] seenBy;
	private int stagger = -1;
	private static int staggers;
	private readonly float[] trailing = new float[41];
	private readonly float[] extraNow = new float[5];
	private Transform[] driven;
	private Quaternion[] animated;
	private Quaternion[] written;
	private Quaternion[] smoothed;
	private Quaternion[] halfway;
	private float smoothAt;
	private Vector3 faceOwn = Vector3.forward;
}
