// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// StandShow: the figure on a shop stand acting out a little loop of its own (the bundles room's apes and
// monsters: ShopFit/Decor/BundlesRoom/Stands/Stand Boss, Cowboy, Nerd, VIP, Robot, Crush, Rot,
// Pickaxe, and the monster shop's). It replaces the older ApeIdle wobble on those stands.
// The apes (BludApe_Armature: spine, neck, head, shoulders, two-bone arms, three-joint fingers) are posed
// from key poses: the spine and head turned in the body's own frame, each hand reached for with a two-bone
// IK (an elbow hint, the fingers' and palm's way, the forearm sharing the hand's twist), its target riding
// on the chest or head as they move, fingers curled by shape; the keys run through a Catmull-Rom curve,
// baked at 30 a second, looping, with breaths that fit the loop. Each act has its business with its
// cosmetics: the Nerd bites his apple down to the core (Bite0..4) between pushing his glasses up and
// tosses it for a fresh one; the Boss nods to a beat, lifts his iced shades and tugs his chain; the Cowboy
// twirls his revolver, fires twice, blows the smoke off and tips his hat; the VIP flips his coin (StandCoin),
// once fumbling it, straightens his tie and tips his fedora. Thrown things fly a real arc (gravity, the
// spin they leave the hand with) and are caught where the hand will be.
// The monsters (Robot, Rot, Crush, Pickaxe) keep their Animator's idle and get moves on top of
// it: the Robot's saw hand runs out over and over (RobotSaw's own show) while he braces and leans into
// it; Crush hefts and slams; Rot sways, lolls and reaches; Pickaxe looks his pick over and taps it. All of
// them glance at a player who comes close. Nothing here touches the network or the shop: it's for show.
using System;
using System.Collections.Generic;
using UnityEngine;

public class StandShow : MonoBehaviour
{
	private struct Toss
	{
		public float from;

		public float to;

		public float turns;

		public float miss;

		public float boost;

		public Vector3 a;

		public Vector3 b;

		public Vector3 v;

		public Quaternion ra;

		public Quaternion rb;

		public Key[] after;
	}

	private struct Knuckle
	{
		public Transform bone;

		public Vector3 axis;

		public float most;

		public int finger;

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
		// 8 and 9 are the update's Paragon and Snare (not brought over); kept so the numbers match.
		Unused8 = 8,
		Unused9 = 9,
		Snowman = 10,
		Elf = 11,
		Skewer = 12
	}

	// A hand's key: where it goes (`at`, in the body's frame, ape metres from the spine; for an arm with a
	// prop point it's the prop point), how much of it (on: 0 = as posed), the elbow's way, the fingers'
	// way, the palm's way, and how much the point rides on the chest / head as they move.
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

	// A key pose at t seconds: the spine's and head's turn (degrees: x down, y right, z roll), the hands,
	// the act's extras (e), and stop: the motion comes to rest here (no carry through).
	protected class Key
	{
		public float t;

		public Vector3 spine;

		public Vector3 head;

		public ArmKey l;

		public ArmKey r;

		public float[] e;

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

		// The shoulder (the upper arm's root) in the body's frame.
		public Vector3 shoulderAt;

		public float upperLen;

		public float lowerLen;

		// The fingers' way and the palm's way, in the hand's own space.
		public Vector3 fingerOwn;

		public Vector3 palmOwn;

		public Quaternion upperBind;

		public Quaternion lowerBind;

		public Quaternion handBind;

		public bool hasBind;

		public ArmKey idle;

		// Wrist to fingertip (ape metres).
		public float palmLen;

		public float twist;

		public float twistAt;

		public bool twistKnown;

		public float twistHalf;

		// The point the act aims with this hand (a prop's), in the hand's space; zero: the wrist.
		public Vector3 aimOwn;

		// The forearm's length way, in its own space.
		public Vector3 along;

		public float Length => upperLen + lowerLen;
	}

	// Extras' channels (Key.e): grips, pointing index fingers, then four for the act.
	private const int GripL = 0;
	private const int GripR = 1;
	private const int PointL = 2;
	private const int PointR = 3;
	private const int XA = 4;
	private const int XB = 5;
	private const int XC = 6;
	private const int XD = 7;
	private const int Extras = 8;
	// Table channels: spine and head (quaternions), the two hands (15 each), the extras.
	private const int ChSpine = 0;
	private const int ChHead = 4;
	private const int ChL = 8;
	private const int ChR = 23;
	private const int ChX = 38;
	private const int Channels = ChX + Extras;
	private const float BakeRate = 30f;
	private const float ApeHead = 0.63f;      // spine to head on the bundle apes (m): one ape metre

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

	// Pivots (in the prop's parent's space) and hand targets (body frame) of the props.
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

	// The coin on the curled index by the thumb, and lying in the palm (the hand's space).
	private Vector3 coinOnThumb;

	private Vector3 coinInPalm;

	private Quaternion coinOnThumbTurn;

	private Quaternion coinInPalmTurn;

	private Transform jawBone;

	[NonSerialized]
	private Vector3[] lookPath;

	private Vector3 thrownMiddle;

	[NonSerialized]
	private bool flying;

	// The ape's chest: how far out its front is (ape metres) at heights above the spine, in the middle and
	// at the side; the suit's (the VIP's) a little further out.
	private static readonly float[] ChestY = new float[] { -0.10f, 0.00f, 0.10f, 0.20f, 0.30f, 0.40f, 0.50f, 0.60f };

	private static readonly float[] ChestMid = new float[] { 0.15f, 0.17f, 0.19f, 0.21f, 0.21f, 0.19f, 0.14f, 0.08f };

	private static readonly float[] ChestSide = new float[] { 0.08f, 0.10f, 0.12f, 0.13f, 0.13f, 0.10f, 0.05f, 0.01f };

	private static readonly float[] SuitMid = new float[] { 0.17f, 0.19f, 0.21f, 0.23f, 0.23f, 0.21f, 0.16f, 0.09f };

	private static readonly float[] SuitSide = new float[] { 0.10f, 0.12f, 0.14f, 0.15f, 0.15f, 0.12f, 0.07f, 0.02f };

	// A relaxed hand's curl (index, pinkie, thumb), and a pointing one's.
	private static readonly float[] Relaxed = new float[] { 0.15f, 0.25f, 0.1f };

	private static readonly float[] Pointing = new float[] { -0.15f, 0.85f, 0.55f };

	private List<Knuckle> knucklesL;

	private List<Knuckle> knucklesR;

	private Transform shoulderL;

	private Transform shoulderR;

	private Quaternion shoulderRestL;

	private Quaternion shoulderRestR;

	private float liftL;

	private float liftR;

	public Act act;

	public float speed = 1f;

	public Transform stand;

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

	[NonSerialized]
	protected bool ready;

	private Vector3 restOrigin;

	private Quaternion restTurn;

	// The chest's and head's rest pose, taking stand points into their own space.
	private Matrix4x4 chestRestToStand;

	private Matrix4x4 headRestToStand;

	private float loop = 8f;

	private float breath;

	private float breathDepth;

	private float soften;

	private Vector3 sunk;

	private List<Key> keys;

	private float[][] table;

	private float[] times;

	private static readonly int[] QuatAt = new int[] { ChSpine, ChHead };

	private float[][] baked;

	private readonly float[] now = new float[Channels];

	private float clock;

	private float poseTime;

	private readonly float[] trailing = new float[Channels];

	[NonSerialized]
	private Transform[] driven;

	[NonSerialized]
	private Quaternion[] animated;

	[NonSerialized]
	private Quaternion[] written;

	[NonSerialized]
	private Quaternion[] smoothed;

	[NonSerialized]
	private Quaternion[] halfway;

	private float smoothAt;

	// The way the figure faces, in the stand's space (from its head to its eyes).
	private Vector3 faceOwn;

	// Made in Prepare.
	private Vector3 restScale = Vector3.one;
	private Quaternion bodyTurn = Quaternion.identity;
	private Vector3 spineAt;
	private float unit = 1f;
	private Vector3 headB;
	private Vector3 eyesB;
	private Vector3 mouthB;
	private Vector3 bridgeB;
	private Vector3 shadesHinge;
	private Vector3 hatSide;
	private Vector3 tieSide;
	private Renderer[] bites;
	private Transform biteAt;
	private Transform muzzle;
	private Vector3 spinPivot;
	private Vector3 spinAxis;
	private Vector3 gunFwdOwn;
	private Vector3 gunUpOwn;
	private Vector3 shadesUp;
	private bool[] stepped = new bool[Extras];
	private int breaths = 3;
	private Dictionary<string, Transform> bones;
	private Matrix4x4 standNow;
	private Matrix4x4 standInv;
	private Quaternion bodyNow;
	private Vector3 viewer;
	private float viewerOn;
	// The last time one of its renderers was drawn (Wanted).
	private float lastSeen = -10f;
	private float sawOut;
	private float lastFresh = -1f;
	private int freshFrame = -1;

	private Transform thrown => act == Act.Nerd ? apple : coin;

	private Renderer thrownSkin => act == Act.Nerd ? appleSkin : coinSkin;

	public float[] TossMisses
	{
		get
		{
			float[] o = new float[tosses.Count];
			for (int i = 0; i < o.Length; i++) o[i] = tosses[i].miss;
			return o;
		}
	}

	public float[] TossSpeeds
	{
		get
		{
			float[] o = new float[tosses.Count];
			for (int i = 0; i < o.Length; i++) o[i] = tosses[i].v.magnitude;
			return o;
		}
	}

	public float[] TossTimes
	{
		get
		{
			float[] o = new float[tosses.Count];
			for (int i = 0; i < o.Length; i++) o[i] = tosses[i].from;
			return o;
		}
	}

	private bool IsMonster => animator != null || (act >= Act.Robot && act <= Act.Pickaxe) || act == Act.Skewer;

	public float LoopLength => loop;

	// The frame the poses are made in: the figure's parent (it moves with the bundle's hover), else the stand.
	protected Transform Stand
	{
		get
		{
			if (transform.parent != null) return transform.parent;
			return stand != null ? stand : transform;
		}
	}

	protected Quaternion Frame
	{
		get
		{
			Transform s = Stand;
			return s == transform ? restTurn : s.rotation * restTurn;
		}
	}

	protected Matrix4x4 StandMatrix
	{
		get
		{
			Transform s = Stand;
			Matrix4x4 rest = Matrix4x4.TRS(restOrigin, restTurn, restScale);
			return s == transform ? rest : s.localToWorldMatrix * rest;
		}
	}

	// ------------------------------------------------------------------ little curves

	// 0 before a, up to 1 by b, 1 till c, down to 0 by d (seconds on the loop, wrapping).
	private static float Window(float t, float a, float b, float c, float d)
	{
		if (t < a || t > d) return 0f;
		if (t < b) return b > a ? (t - a) / (b - a) : 1f;
		if (t <= c) return 1f;
		return d > c ? 1f - (t - c) / (d - c) : 0f;
	}

	// Degrees turned by `turns` turns eased in and out between from and to.
	private static float Spin(float t, float loopLen, float from, float to, float turns)
	{
		float span = to - from;
		if (span <= 0f) return 0f;
		float u = Mathf.Repeat(t - from, Mathf.Max(loopLen, span));
		return Smooth(Mathf.Clamp01(u / span)) * turns * 360f;
	}

	// The coin between lying on the thumb (0) and in the palm (1), in the hand's space.
	private void CoinInHand(float palmward)
	{
		if (coin == null || armR == null)
		{
			return;
		}
		float k = Smooth(Mathf.Clamp01(palmward));
		coin.localPosition = Vector3.Lerp(coinOnThumb, coinInPalm, k);
		coin.localRotation = Quaternion.Slerp(coinOnThumbTurn, coinInPalmTurn, k);
	}

	private static Bounds Bounds(Transform t)
	{
		Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
		bool any = false;
		Bounds b = new Bounds(t.position, Vector3.zero);
		for (int i = 0; i < rs.Length; i++)
		{
			if (rs[i] == null) continue;
			if (!any)
			{
				b = rs[i].bounds;
				any = true;
			}
			else
			{
				b.Encapsulate(rs[i].bounds);
			}
		}
		return b;
	}

	// The middle of a box's face the way `ahead` points (world).
	private static Vector3 FrontOf(Bounds b, Vector3 ahead)
	{
		Vector3 d = ahead.sqrMagnitude > 0.0001f ? ahead.normalized : Vector3.forward;
		Vector3 e = b.extents;
		float reach = Mathf.Abs(d.x) * e.x + Mathf.Abs(d.y) * e.y + Mathf.Abs(d.z) * e.z;
		return b.center + d * reach;
	}

	// ------------------------------------------------------------------ the props' business

	// Hat tipped forward by deg about its back (the brim dips: a "howdy").
	private void Tip(float deg)
	{
		if (hat == null) return;
		Quaternion q = Quaternion.AngleAxis(deg, hatSide);
		hat.localPosition = hatPivot + q * (hatRestPos - hatPivot);
		hat.localRotation = q * hatRestRot;
	}

	// The neckwear tugged: the VIP's tie straightened (a wiggle about its knot), the Boss's chain pulled out.
	private void Tug(float deg)
	{
		if (tie != null)
		{
			Quaternion q = Quaternion.AngleAxis(deg, tieSide);
			tie.localPosition = tieKnot + q * (tieRestPos - tieKnot);
			tie.localRotation = q * tieRestRot;
		}
		if (chain != null && chain.parent != null)
		{
			Vector3 side = chain.parent.InverseTransformDirection(BodyDir(Vector3.right));
			Quaternion q = Quaternion.AngleAxis(-deg, side);
			chain.localPosition = chainTop + q * (chainRestPos - chainTop);
			chain.localRotation = q * chainRestRot;
		}
	}

	// The shades lifted up off the eyes by deg, about the ears.
	private void Lift(float deg)
	{
		if (shades == null) return;
		Quaternion q = Quaternion.AngleAxis(-deg, hatSide);
		shades.localPosition = shadesHinge + q * (shadesRestPos - shadesHinge);
		shades.localRotation = q * shadesRestRot;
	}

	// The glasses pushed up the nose (k: 0 where they sat, 1 pushed home).
	private void Push(float k)
	{
		if (shades == null) return;
		float slip = 0.012f * (1f - Mathf.Clamp01(k));
		shades.localPosition = shadesRestPos - shadesUp * slip;
		shades.localRotation = shadesRestRot;
	}

	// The jaw open by deg (a monster's jaw bone; an ape's chin dips a little instead).
	private void Jaw(float deg)
	{
		if (Mathf.Abs(deg) < 0.01f) return;
		if (jawBone != null)
		{
			Turn(jawBone, Vector3.right, deg);
		}
		else if (head != null)
		{
			Turn(head, Vector3.right, deg * 0.2f);
		}
	}


	// ------------------------------------------------------------------ the Christmas acts

	// The Snowman's hat off and back on: it goes with the right hand (w 0-1: how far it's in the hand; 0 = on
	// the head). It sits in the hand the way it would with the hand on its brim (the brim key), worked out
	// afresh each frame from where that key puts the hand, so it's the same grip every time round.
	private ArmKey snowBrim;
	private bool snowBrimSet;

	private void HatInHand(float w)
	{
		if (hat == null || hat.parent == null) return;
		hat.localPosition = hatRestPos;
		hat.localRotation = hatRestRot;
		Transform hand = armR != null ? armR.hand : null;
		if (hand == null || !snowBrimSet || w <= 0.001f) return;
		Vector3 wrist = Target(armR, snowBrim);
		Quaternion turn = HandTurn(armR, snowBrim);
		Quaternion inv = Quaternion.Inverse(turn);
		Vector3 gripPos = inv * (hat.position - wrist);
		Quaternion gripRot = inv * hat.rotation;
		float s = Smooth(w);
		hat.position = Vector3.Lerp(hat.position, hand.position + hand.rotation * gripPos, s);
		hat.rotation = Quaternion.Slerp(hat.rotation, hand.rotation * gripRot, s);
	}

	// Cold: a shudder through the spine and head (w how cold). Kept to 6-9 shakes a second and a degree or
	// so (faster than that, at a headset's frame rate, reads as jitter rather than a shiver); whole
	// cycles to the loop, so it carries on through the loop's end.
	private void Shiver(float t, float w)
	{
		if (w <= 0.001f) return;
		float k = w * soften;
		float fast = Osc(t, Mathf.PI * 2f * 6f) * 0.6f + Osc(t, Mathf.PI * 2f * 9f) * 0.4f;
		Turn(spine, Vector3.forward, fast * 1f * k);
		Turn(head, Vector3.forward, -fast * 0.8f * k);
		Turn(head, Vector3.right, 4f * k);
		Jaw((0.5f + 0.5f * Osc(t, Mathf.PI * 2f * 6f)) * 2f * k);
	}

	// The Snowman: hugs itself against the cold, shivering; then takes its top hat off by the brim, raises it and
	// tips it forward with a bow, and puts it back (the hat in the right hand all the while: HatInHand; the hand
	// keeps the grip it took on the brim, so the hat only tips as far as the wrist does).
	private void Snowman()
	{
		Loop(10f, 4);
		ArmKey restL = Idle(armL);
		ArmKey restR = Idle(armR);
		Vector3 shL = armL != null ? armL.shoulderAt : new Vector3(-0.22f, 0.42f, -0.04f);
		Vector3 shR = armR != null ? armR.shoulderAt : new Vector3(0.22f, 0.42f, -0.04f);
		// each hand on the other arm, just below the shoulder
		Vector3 fHugL = new Vector3(1f, -0.1f, -0.35f).normalized;
		ArmKey hugL = Touch(armL, shR + new Vector3(-0.02f, -0.13f, 0.11f), new Vector3(-0.5f, -0.85f, 0.15f), fHugL, Perp(Vector3.back, fHugL), 0.8f, 0f, 0.9f);
		Vector3 fHugR = new Vector3(-1f, -0.1f, -0.35f).normalized;
		ArmKey hugR = Touch(armR, shL + new Vector3(0.02f, -0.17f, 0.13f), new Vector3(0.5f, -0.85f, 0.15f), fHugR, Perp(Vector3.back, fHugR), 0.8f, 0f, 0.9f);
		ArmKey rubL = hugL; rubL.at += new Vector3(0f, -0.04f, 0f);
		ArmKey rubR = hugR; rubR.at += new Vector3(0f, 0.035f, 0f);
		// the brim's right side, toward the front: the hand beside the face (not across it), fingers over the
		// brim pointing in, palm down on it
		Vector3 fBrim = new Vector3(-1f, 0.15f, -0.35f).normalized;
		ArmKey brim = Touch(armR, hatFront + new Vector3(0.22f, -0.008f, -0.14f), new Vector3(1f, -0.6f, 0f), fBrim, Perp(Vector3.down, fBrim), 0f, 1f, 0.8f);
		snowBrim = brim;
		snowBrimSet = true;
		ArmKey raised = brim; raised.at += new Vector3(0.02f, 0.12f, 0.04f);
		// the hat tipped forward in the raised hand (the wrist turned 22 degrees: crown forward, front down)
		Quaternion tipFwd = Quaternion.AngleAxis(22f, Vector3.right);
		ArmKey sweep = raised; sweep.at += new Vector3(0.03f, -0.02f, 0.05f); sweep.finger = tipFwd * raised.finger; sweep.palm = tipFwd * raised.palm;
		Key k = K(0f);
		k = K(0.6f); k.l = hugL; k.r = hugR; k.e[GripL] = 0.5f; k.e[GripR] = 0.5f; k.e[XB] = 0.6f; k.spine = new Vector3(4f, 0f, 0f); k.head = new Vector3(6f, 0f, 0f);
		k = K(1.1f); k.l = rubL; k.r = rubR; k.e[XB] = 1f;
		k = K(1.5f); k.l = hugL; k.r = hugR;
		k = K(1.9f); k.l = rubL; k.r = rubR;
		k = K(2.3f); k.l = hugL; k.r = hugR; k.e[XB] = 0.8f;
		k = K(2.8f); k.l = restL; k.r = restR; k.e[GripL] = 0f; k.e[GripR] = 0f; k.e[XB] = 0f; k.spine = Vector3.zero; k.head = Vector3.zero;
		// the hat
		k = K(3.6f); k.r = brim; k.e[GripR] = 0.55f; k.head = new Vector3(4f, 0f, 0f);
		k = K(4.1f); k.r = raised; k.e[XA] = 1f; k.head = new Vector3(2f, 0f, 0f); k.stop = true;
		k = K(4.7f); k.r = sweep; k.e[XA] = 1f; k.spine = new Vector3(12f, 0f, 0f); k.head = new Vector3(10f, 0f, 0f);
		k = K(5.3f); k.r = sweep; k.spine = new Vector3(13f, 0f, 0f); k.head = new Vector3(11f, 0f, 0f); k.stop = true;
		k = K(5.9f); k.r = raised; k.spine = Vector3.zero; k.head = new Vector3(2f, 0f, 0f);
		k = K(6.4f); k.r = brim; k.e[XA] = 0f; k.stop = true;
		k = K(6.9f); k.r = restR; k.e[GripR] = 0f; k.head = Vector3.zero;
		// a last shiver
		k = K(8.0f); k.e[XB] = 0.7f; k.head = new Vector3(5f, 0f, 0f);
		k = K(8.7f); k.e[XB] = 0f; k.head = Vector3.zero;
	}

	// The Elf's bounce: a dip on each beat, the head rocking side to side every two (w how much). An even
	// count of beats to the loop (the rock comes round with it), each dip eased in and out (Beat).
	private void ElfBeat(float t, float w)
	{
		if (w <= 0.001f) return;
		int beats = 2 * Mathf.Max(1, Mathf.RoundToInt(loop / 1f));
		float period = loop / beats;
		float dip = Beat(Mathf.Repeat(t, period) / period);
		float rock = Mathf.Sin(t / period * Mathf.PI);
		Turn(spine, Vector3.right, dip * 1.1f * w);
		Turn(spine, Vector3.forward, rock * 3f * w);
		Turn(head, Vector3.forward, -rock * 6f * w);
		Turn(head, Vector3.right, -dip * 1.1f * w);
	}

	// The Elf: bops to a beat, waves its candy cane over its head (the cane's on its left hand:
	// hand_L/Cos_ElfCandyCane), the other hand on its hip, then a tip of the hat with that hand.
	private void Elf()
	{
		Loop(8f, 4);
		ArmKey restL = Idle(armL);
		ArmKey restR = Idle(armR);
		Vector3 fHip = new Vector3(-0.2f, -0.5f, 1f).normalized;
		ArmKey hip = Hand(armR, new Vector3(0.2f, 0.02f, 0.04f), new Vector3(1f, 0f, -0.2f), fHip, Perp(Vector3.left, fHip));
		// the cane held up as it's held at rest (fist round it, fingers forward, palm in, so it stays upright),
		// the hand above and out from the shoulder, clear of the head; swayed by turning the fist side to side
		Vector3 fUp = new Vector3(0.05f, 0.3f, 1f).normalized;
		ArmKey caneUp = Hand(armL, new Vector3(-0.42f, 0.98f, 0.16f), new Vector3(-1f, -0.25f, -0.2f), fUp, Perp(Vector3.right, fUp));
		ArmKey caneOut = caneUp; caneOut.at += new Vector3(-0.06f, -0.02f, 0f);
		caneOut.palm = Quaternion.AngleAxis(-18f, fUp) * caneUp.palm;
		ArmKey caneIn = caneUp; caneIn.at += new Vector3(0.05f, -0.01f, 0f);
		caneIn.palm = Quaternion.AngleAxis(18f, fUp) * caneUp.palm;
		// the brim's right side, toward the front: the hand beside the face (not across it), fingers over the
		// brim pointing in, palm down on it
		Vector3 fBrim = new Vector3(-1f, 0.15f, -0.35f).normalized;
		ArmKey brim = Touch(armR, hatFront + new Vector3(0.16f, -0.008f, -0.05f), new Vector3(1f, -0.6f, 0f), fBrim, Perp(Vector3.down, fBrim), 0f, 1f, 0.8f);
		Key k = K(0f); k.e[XC] = 1f; k.e[GripL] = 0.6f;
		k = K(0.6f); k.r = hip; k.e[GripR] = 0.2f;
		k = K(1.3f); k.l = caneUp; k.head = new Vector3(-6f, 0f, 0f);
		k = K(1.7f); k.l = caneOut;
		k = K(2.1f); k.l = caneIn;
		k = K(2.5f); k.l = caneOut;
		k = K(2.9f); k.l = caneIn;
		k = K(3.4f); k.l = restL; k.head = Vector3.zero;
		k = K(3.9f); k.r = hip;
		k = K(4.4f); k.r = brim; k.e[GripR] = 0.45f;
		k = K(4.8f); k.e[XB] = 1f; k.head = new Vector3(8f, 0f, 0f); k.stop = true;
		k = K(5.3f); k.e[XB] = 0f; k.head = Vector3.zero;
		k = K(5.9f); k.r = hip; k.e[GripR] = 0.2f;
		k = K(6.9f); k.r = restR; k.e[GripR] = 0f;
	}

	// SKEWER on its stand: its Animator idles; it turns its blades over, checks their points, and lunges a
	// little at whoever's looking (the moves are in SkewerMoves).
	private void Skewer()
	{
		Loop(9f, 3);
	}

	// 0-1: how ready it is (the lunge at the end of the loop).
	private float SkewerReady(float t)
	{
		return Bump(Mathf.Repeat(t, loop) / Mathf.Max(0.01f, loop), 0.62f, 0.7f, 0.78f, 0.9f);
	}

	private void SkewerMoves(float t)
	{
		float k = soften;
		float x = Mathf.Repeat(t, loop) / Mathf.Max(0.01f, loop);
		// turns its head to look its blades over, then at you; a low crouch before the lunge
		float look = Bump(x, 0.1f, 0.18f, 0.38f, 0.48f);
		Turn(head, Vector3.up, look * 16f * k);
		Turn(head, Vector3.right, look * 7f * k);
		float ready = SkewerReady(t);
		Turn(spine, Vector3.right, ready * 6f * k);
		Turn(head, Vector3.right, -ready * 4f * k);
	}

	// ------------------------------------------------------------------ the acts

	private void Nerd()
	{
		Loop(12f, 4);
		stepped[XA] = true;      // the apple's bites
		ArmKey held = Idle(armL);
		ArmKey down = held;
		ArmKey bite = AppleAt(mouthB + new Vector3(0f, -0.01f, 0.04f));
		ArmKey rest = Idle(armR);
		Vector3 fPush = new Vector3(0f, 0.35f, -1f).normalized;
		ArmKey push = Touch(armR, bridgeB + new Vector3(0f, 0.004f, 0.03f), new Vector3(0.75f, -0.65f, -0.1f), fPush, Perp(fPush, Vector3.down), 0f, 1f, 1f);
		// down: the apple held a little lower and nearer, to look at
		down.on = 1f;
		down.at = held.at + new Vector3(0.05f, -0.06f, -0.04f);
		Quaternion toFace = Quaternion.AngleAxis(-25f, Vector3.right);
		down.finger = toFace * held.finger;
		down.palm = toFace * held.palm;
		Key k = K(0f);
		float[] at = new float[] { 1.3f, 3.6f, 7.0f, 8.8f };
		float[] back = new float[] { 2.3f, 4.6f, 8.0f, 9.8f };
		for (int i = 0; i < 4; i++)
		{
			k = K(at[i] - 0.5f); k.head = new Vector3(8f, -3f, 0f); k.l = down; k.e[XB] = 0f;
			k = K(at[i]); k.l = bite; k.spine = new Vector3(5f, 0f, 0f); k.head = new Vector3(5f, 0f, 0f);
			k = K(at[i] + 0.22f); k.head = new Vector3(11f, 0f, 0f); k.e[XA] = i + 1; k.e[XB] = 1f; k.stop = true;
			k = K(back[i]); k.l = down; k.spine = new Vector3(2f, 0f, 0f); k.head = new Vector3(14f, -6f, 2f); k.e[XB] = 1f;
			k = K(back[i] + 0.7f); k.l = held; k.head = new Vector3(4f, 0f, 0f); k.e[XB] = 0f;
			if (i >= 2) k.e[XC] = 1f - 0.3f * (i - 1);     // the glasses slipping down the nose again
			if (i == 1)
			{
				// the glasses: up the nose with the right index
				k = K(5.25f); k.r = push; k.e[PointR] = 1f; k.head = new Vector3(-3f, 0f, 0f); k.e[XC] = 0f;
				k = K(5.6f); k.r = push; k.r.at += new Vector3(0f, 0.012f, -0.004f); k.e[XC] = 1f; k.head = new Vector3(-6f, 0f, 0f); k.stop = true;
				k = K(6.2f); k.r = rest; k.e[PointR] = 0f; k.head = new Vector3(0f, 4f, 0f);
			}
		}
		// the core: a look at it, then up it goes and comes down a fresh one
		k = K(10.15f); k.l = down; k.head = new Vector3(16f, -10f, 4f); k.spine = new Vector3(3f, 0f, -2f);
		ArmKey dip = down;
		dip.at += new Vector3(0f, -0.07f, 0.03f);
		ArmKey flick = down;
		flick.at += new Vector3(0f, 0.07f, 0.06f);
		k = K(10.45f); k.l = dip; k.head = new Vector3(6f, 0f, 0f);
		k = K(10.62f); k.l = flick; k.e[GripL] = -0.3f; k.head = new Vector3(-12f, 0f, 0f);
		k = K(10.95f); k.l = down; k.e[GripL] = -0.2f; k.head = new Vector3(-8f, 0f, 0f);
		k = K(11.24f); k.l = dip; k.e[GripL] = 0f; k.e[XA] = 0f; k.head = new Vector3(8f, 0f, 0f); k.stop = true;
		k = K(11.7f); k.l = held; k.head = Vector3.zero; k.spine = Vector3.zero; k.e[XC] = 0.15f;
		Toss toss = new Toss();
		toss.from = 10.62f;
		toss.to = 11.24f;
		toss.turns = 1.5f;
		toss.boost = 1f;
		tosses.Add(toss);
	}

	// A left-hand key that puts the apple's bite (BiteAt) at a point, the apple turned to the mouth.
	private ArmKey AppleAt(Vector3 point)
	{
		ArmKey k = Idle(armL);
		if (armL == null) return k;
		k.on = 1f;
		k.at = point;
		k.elbow = new Vector3(-0.7f, -0.7f, -0.15f);
		if (biteAt != null && armL.hand != null)
		{
			// the hand turned so the bite faces back at the mouth, the palm inward and up
			Vector3 biteOwn = armL.hand.InverseTransformDirection(biteAt.position - armL.hand.position);
			if (biteOwn.sqrMagnitude > 1e-8f)
			{
				Quaternion want = Quaternion.LookRotation(new Vector3(0.1f, 0.25f, -1f).normalized, new Vector3(0.6f, 0.6f, 0.2f))
					* Quaternion.Inverse(Quaternion.LookRotation(biteOwn.normalized, armL.palmOwn));
				k.finger = want * armL.fingerOwn;
				k.palm = want * armL.palmOwn;
			}
		}
		k.head = 0.6f;
		return k;
	}

	private void PrepareTosses()
	{
		Transform t = thrown;
		if (t == null || tosses.Count == 0)
		{
			tosses.Clear();
			return;
		}
		Vector3 g = Vector3.down * 9.81f;
		for (int i = 0; i < tosses.Count; i++)
		{
			Toss s = tosses[i];
			// where it leaves the hand, and where the hand will have it
			PoseAt(s.from);
			s.a = ToStand(t.position);
			s.ra = Quaternion.Inverse(Frame) * t.rotation;
			PoseAt(s.to);
			s.b = ToStand(t.position);
			s.rb = Quaternion.Inverse(Frame) * t.rotation;
			float time = Mathf.Max(0.1f, s.to - s.from);
			if (s.miss > 0f)
			{
				// a fumble: it lands short of the palm, hops off it and is caught on the hop
				time *= 0.82f;
			}
			Vector3 gs = Quaternion.Inverse(Frame) * g;
			float sc = Mathf.Max(0.0001f, StandMatrix.lossyScale.y);
			gs /= sc;
			gs *= Mathf.Max(0.1f, s.boost <= 0f ? 1f : s.boost);
			s.v = (s.b - s.a - 0.5f * gs * time * time) / time;
			tosses[i] = s;
		}
		// the look follows the first toss's path
		Toss first = tosses[0];
		lookPath = new Vector3[9];
		float tt = Mathf.Max(0.1f, first.to - first.from);
		Vector3 gg = (Quaternion.Inverse(Frame) * Vector3.down * 9.81f) / Mathf.Max(0.0001f, StandMatrix.lossyScale.y);
		for (int i = 0; i < lookPath.Length; i++)
		{
			float u = tt * i / (lookPath.Length - 1);
			lookPath[i] = first.a + first.v * u + 0.5f * gg * u * u;
		}
		thrownMiddle = lookPath[lookPath.Length / 2];
	}

	// The thrown thing on its arc while it's in the air (true while flying).
	private void FlyThrown(float t)
	{
		flying = false;
		Transform th = thrown;
		if (th == null) return;
		for (int i = 0; i < tosses.Count; i++)
		{
			Toss s = tosses[i];
			if (s.v == Vector3.zero && s.a == Vector3.zero) continue;
			if (t < s.from || t >= s.to) continue;
			float time = s.to - s.from;
			float fly = s.miss > 0f ? time * 0.82f : time;
			float u = t - s.from;
			Vector3 gs = (Quaternion.Inverse(Frame) * Vector3.down * 9.81f) / Mathf.Max(0.0001f, StandMatrix.lossyScale.y);
			gs *= Mathf.Max(0.1f, s.boost <= 0f ? 1f : s.boost);
			Vector3 p;
			float k;
			if (u <= fly)
			{
				p = s.a + s.v * u + 0.5f * gs * u * u;
				k = u / time;
			}
			else
			{
				// the hop off the palm: a little arc up and back into it
				float hop = time - fly;
				float w = (u - fly) / Mathf.Max(0.01f, hop);
				Vector3 landed = s.a + s.v * fly + 0.5f * gs * fly * fly;
				p = Vector3.Lerp(landed, s.b, w) + Vector3.up * (s.miss * unit * 4f * w * (1f - w));
				k = u / time;
			}
			float spin = s.turns * 360f * k;
			Quaternion from = Frame * s.ra;
			Quaternion to = Frame * s.rb;
			Vector3 axis = BodyDir(Vector3.right);
			th.position = FromStand(p);
			th.rotation = Quaternion.AngleAxis(spin, axis) * Quaternion.Slerp(from, to, Smooth(k));
			flying = true;
			return;
		}
	}

	// Whether a toss has the thrown thing in the air at t.
	private bool InFlight(float t)
	{
		if (thrown == null) return false;
		for (int i = 0; i < tosses.Count; i++)
		{
			Toss s = tosses[i];
			if (s.v == Vector3.zero && s.a == Vector3.zero) continue;
			if (t >= s.from && t < s.to) return true;
		}
		return false;
	}

	// Where to look at the thrown thing (world): a touch ahead of it along its arc.
	private Vector3 ThrownLook(float t)
	{
		for (int i = 0; i < tosses.Count; i++)
		{
			Toss s = tosses[i];
			if (t < s.from || t >= s.to) continue;
			float time = Mathf.Max(0.1f, s.to - s.from);
			float u = Mathf.Min(t - s.from + 0.1f, time);
			Vector3 gs = (Quaternion.Inverse(Frame) * Vector3.down * 9.81f) / StandScale();
			gs *= Mathf.Max(0.1f, s.boost <= 0f ? 1f : s.boost);
			return FromStand(s.a + s.v * u + 0.5f * gs * u * u);
		}
		if (lookPath != null && lookPath.Length > 0) return FromStand(thrownMiddle);
		return head != null ? head.position + BodyDir(Vector3.forward) : transform.position;
	}

	private static float Smooth(float x)
	{
		x = Mathf.Clamp01(x);
		return x * x * (3f - 2f * x);
	}

	// How far out the chest's front is (ape metres) at x across, y above the spine.
	private static float ChestFront(float x, float y, bool suit)
	{
		float[] mid = suit ? SuitMid : ChestMid;
		float[] side = suit ? SuitSide : ChestSide;
		int n = ChestY.Length;
		float m, s;
		if (y <= ChestY[0])
		{
			m = mid[0];
			s = side[0];
		}
		else if (y >= ChestY[n - 1])
		{
			m = mid[n - 1];
			s = side[n - 1];
		}
		else
		{
			int i = 0;
			while (i < n - 2 && y > ChestY[i + 1]) i++;
			float u = (y - ChestY[i]) / (ChestY[i + 1] - ChestY[i]);
			m = Mathf.Lerp(mid[i], mid[i + 1], u);
			s = Mathf.Lerp(side[i], side[i + 1], u);
		}
		float across = Mathf.Clamp01(Mathf.Abs(x) / 0.18f);
		return Mathf.Lerp(m, s, across * across);
	}

	private static Vector3 OnChest(float x, float y, bool suit, float out_)
	{
		return new Vector3(x, y, ChestFront(x, y, suit) + out_);
	}

	// An arm let hang loose, a little out (wide) and forward (ahead).
	private ArmKey Relax(Arm a, float wide = 0f, float ahead = 0f)
	{
		if (a == null) return default(ArmKey);
		float s = a.left ? -1f : 1f;
		float len = a.Length / Mathf.Max(0.0001f, unit);
		ArmKey k = new ArmKey();
		k.on = 1f;
		k.at = a.shoulderAt + new Vector3(s * (0.1f + wide), -len * 0.86f, 0.05f + ahead);
		k.elbow = new Vector3(s * 0.35f, 0f, -1f).normalized;
		k.finger = new Vector3(s * 0.1f, -1f, 0.15f).normalized;
		k.palm = Perp(new Vector3(-s, 0f, 0f), k.finger);
		return k;
	}

	private void Cowboy()
	{
		Loop(10f, 4);
		ArmKey held = Idle(armL);
		ArmKey up = held;
		up.on = 1f;
		up.at += new Vector3(0.02f, 0.08f, 0.04f);
		ArmKey restR = Idle(armR);
		Vector3 sh = armL != null ? armL.shoulderAt : new Vector3(-0.22f, 0.42f, -0.04f);
		float gun = GunLength();
		ArmKey aim = GunHand(armL, sh + new Vector3(0.08f, 0.04f, 0.62f + gun), Vector3.forward, Vector3.up, new Vector3(-0.55f, -0.8f, 0f));
		ArmKey kick = GunHand(armL, sh + new Vector3(0.08f, 0.04f + gun * 0.4f, 0.56f + gun * 0.9f), new Vector3(0f, 0.45f, 1f).normalized, new Vector3(0f, 1f, -0.45f).normalized, new Vector3(-0.55f, -0.8f, 0f));
		ArmKey blow = GunHand(armL, mouthB + new Vector3(-0.015f, 0.07f, 0.1f), new Vector3(0f, 1f, 0.12f).normalized, new Vector3(0.3f, 0f, -1f).normalized, new Vector3(-0.8f, -0.6f, 0.1f));
		blow.head = 0.4f;
		Vector3 fBrim = new Vector3(-0.25f, 0.15f, -1f).normalized;
		ArmKey brim = Touch(armR, hatFront + new Vector3(0.06f, -0.005f, 0f), new Vector3(0.8f, -0.55f, -0.1f), fBrim, Perp(Vector3.down, fBrim), 0f, 1f, 0.8f);
		Key k = K(0f);
		k = K(0.8f); k.l = up; k.head = new Vector3(10f, -8f, 0f);
		k = K(2.4f); k.l = up; k.head = new Vector3(12f, -10f, 0f);         // the twirl (SpinRevolver) in between
		k = K(2.9f); k.l = aim; k.head = new Vector3(2f, -4f, 0f); k.spine = new Vector3(0f, -6f, 0f); k.stop = true;
		k = K(3.15f); k.l = kick; k.e[XC] = 1f;
		k = K(3.5f); k.l = aim; k.e[XC] = 0f; k.stop = true;
		k = K(3.95f); k.l = aim;
		k = K(4.2f); k.l = kick; k.e[XC] = 1f;
		k = K(4.55f); k.l = aim; k.e[XC] = 0f; k.stop = true;
		k = K(5.3f); k.l = blow; k.head = new Vector3(6f, 0f, 0f); k.spine = new Vector3(2f, 0f, 0f);
		k = K(5.55f); k.e[XD] = 1f; k.head = new Vector3(9f, 0f, 0f);
		k = K(6.0f); k.e[XD] = 0f; k.head = new Vector3(4f, 0f, 0f);
		k = K(6.6f); k.l = held; k.spine = Vector3.zero; k.head = Vector3.zero;
		k = K(7.3f); k.r = brim; k.e[GripR] = 0.35f;
		k = K(7.7f); k.e[XB] = 1f; k.head = new Vector3(9f, 0f, 0f); k.spine = new Vector3(3f, 0f, 0f); k.r = brim; k.r.at += new Vector3(0f, -0.02f, 0.02f); k.stop = true;
		k = K(8.3f); k.e[XB] = 0f; k.head = new Vector3(-2f, 0f, 0f); k.spine = Vector3.zero; k.r = brim;
		k = K(8.9f); k.r = restR; k.e[GripR] = 0f; k.head = Vector3.zero;
	}

	// A key for the gun hand: the muzzle at m, pointing along `muzzle` with the gun's top along `top`.
	private ArmKey GunHand(Arm a, Vector3 m, Vector3 muzzle, Vector3 top, Vector3 elbow)
	{
		ArmKey k = Idle(a);
		if (a == null) return k;
		k.on = 1f;
		k.at = m;
		k.elbow = elbow.normalized;
		if (gunFwdOwn.sqrMagnitude > 1e-8f)
		{
			Quaternion want = Quaternion.LookRotation(muzzle.normalized, Perp(top, muzzle))
				* Quaternion.Inverse(Quaternion.LookRotation(gunFwdOwn, gunUpOwn));
			k.finger = want * a.fingerOwn;
			k.palm = want * a.palmOwn;
		}
		else
		{
			k.finger = muzzle.normalized;
			k.palm = Perp(a.left ? Vector3.right : Vector3.left, muzzle);
		}
		return k;
	}

	// Wrist to muzzle (ape metres), as the gun's held.
	private float GunLength()
	{
		if (armL == null || armL.aimOwn == Vector3.zero || armL.hand == null) return 0.3f;
		return armL.hand.TransformVector(armL.aimOwn).magnitude / StandScale() / Mathf.Max(0.0001f, unit);
	}

	// Degrees round after `from`: up to speed over rampUp, steady, slowing over rampDown, `turns` in all.
	private static float SpinOf(float t, float loopLen, float from, float span, float rampUp, float rampDown, float turns)
	{
		if (span <= 0f) return 0f;
		float u = Mathf.Repeat(t - from, Mathf.Max(loopLen, span));
		if (u >= span) return 0f;
		rampUp = Mathf.Clamp(rampUp, 0f, span * 0.5f);
		rampDown = Mathf.Clamp(rampDown, 0f, span * 0.5f);
		float total = turns * 360f;
		float top = total / Mathf.Max(0.0001f, span - 0.5f * (rampUp + rampDown));
		float a;
		if (u < rampUp)
		{
			a = 0.5f * top * u * u / Mathf.Max(0.0001f, rampUp);
		}
		else if (u < span - rampDown)
		{
			a = 0.5f * top * rampUp + top * (u - rampUp);
		}
		else
		{
			float d = span - u;
			a = total - 0.5f * top * d * d / Mathf.Max(0.0001f, rampDown);
		}
		return a;
	}

	// The revolver twirled round its pivot (round the trigger finger), three turns, eased.
	private void SpinRevolver(float t)
	{
		if (revolver == null) return;
		float deg = SpinOf(t, loop, 1.05f, 1.25f, 0.25f, 0.35f, 3f);
		if (Mathf.Abs(deg) < 0.01f)
		{
			return;
		}
		Quaternion q = Quaternion.AngleAxis(-deg, spinAxis);
		revolver.localPosition = spinPivot + q * (revolverRestPos - spinPivot);
		revolver.localRotation = q * revolverRestRot;
	}

	private void Vip()
	{
		Loop(10f, 4);
		stepped[XA] = true;      // the coin: on the thumb or in the palm
		ArmKey restR = Idle(armR);
		ArmKey restL = Idle(armL);
		Vector3 fFlip = new Vector3(-0.25f, 0.12f, 1f).normalized;
		ArmKey flip = Hand(armR, new Vector3(0.12f, 0.1f, 0.4f), new Vector3(0.7f, -0.7f, -0.2f), fFlip, Perp(new Vector3(-1f, 0.5f, 0f), fFlip));
		ArmKey flick = flip;
		flick.at += new Vector3(0f, 0.04f, 0.02f);
		flick.finger = new Vector3(-0.25f, 0.4f, 1f).normalized;
		flick.palm = Perp(new Vector3(-1f, 0.5f, 0f), flick.finger);
		Vector3 fCatch = new Vector3(-0.3f, 0.05f, 1f).normalized;
		ArmKey catchIt = Hand(armR, new Vector3(0.1f, 0.14f, 0.42f), new Vector3(0.7f, -0.7f, -0.2f), fCatch, Perp(Vector3.up, fCatch));
		ArmKey look = catchIt;
		look.at += new Vector3(-0.02f, 0.08f, -0.04f);
		Vector3 fTie = new Vector3(0.3f, 0.45f, -1f).normalized;
		ArmKey knot = Touch(armL, tieKnotB + new Vector3(0f, 0f, 0.015f), new Vector3(-0.8f, -0.6f, -0.1f), fTie, Perp(Vector3.right, fTie), 1f, 0f, 0.7f);
		Vector3 fBrim = new Vector3(0.25f, 0.15f, -1f).normalized;
		ArmKey brim = Touch(armL, hatFront + new Vector3(-0.06f, -0.005f, 0f), new Vector3(-0.8f, -0.55f, -0.1f), fBrim, Perp(Vector3.down, fBrim), 0f, 1f, 0.8f);
		Key k = K(0f); k.e[XA] = 1f; k.e[GripR] = 0.45f;
		// first flip
		k = K(0.8f); k.r = flip; k.head = new Vector3(6f, 6f, 0f);
		k = K(1.2f); k.e[XA] = 0f; k.e[GripR] = 0.25f;
		k = K(1.5f); k.r = flick; k.e[GripR] = -0.2f; k.head = new Vector3(-14f, 4f, 0f);
		k = K(1.8f); k.r = catchIt; k.head = new Vector3(-10f, 4f, 0f);
		k = K(2.1f); k.r = catchIt; k.e[XA] = 1f; k.e[GripR] = 0f; k.head = new Vector3(14f, 8f, 0f); k.stop = true;
		k = K(2.8f); k.r = look; k.head = new Vector3(20f, 10f, 0f); k.spine = new Vector3(3f, 0f, 0f);
		k = K(3.4f); k.r = flip; k.e[GripR] = 0.4f; k.head = new Vector3(4f, 0f, 0f); k.spine = Vector3.zero;
		// second flip: fumbled on the palm, caught on the hop
		k = K(3.8f); k.e[XA] = 0f; k.e[GripR] = 0.25f;
		k = K(4.1f); k.r = flick; k.e[GripR] = -0.2f; k.head = new Vector3(-14f, 4f, 0f);
		k = K(4.45f); k.r = catchIt; k.head = new Vector3(-6f, 4f, 0f);
		k = K(4.75f); k.r = catchIt; k.e[XA] = 1f; k.e[GripR] = 0.1f; k.head = new Vector3(16f, 8f, 0f); k.stop = true;
		Key[] relief = new Key[3];
		relief[0] = Later(5.2f); relief[0].head = new Vector3(10f, -8f, 0f);
		relief[1] = Later(5.45f); relief[1].head = new Vector3(10f, 8f, 0f);
		relief[2] = Later(5.7f); relief[2].head = new Vector3(6f, 0f, 0f);
		k = K(6.4f); k.r = restR; k.e[GripR] = 0.45f; k.head = Vector3.zero;
		// the tie straightened, the fedora tipped
		k = K(6.9f); k.l = knot; k.e[GripL] = 0.4f; k.head = new Vector3(14f, 0f, 0f);
		k = K(7.15f); k.e[XB] = 1f;
		k = K(7.35f); k.e[XB] = -0.6f;
		k = K(7.55f); k.e[XB] = 0.4f;
		k = K(7.75f); k.e[XB] = 0f; k.head = new Vector3(2f, 0f, 0f);
		k = K(8.2f); k.l = brim; k.e[GripL] = 0.35f;
		k = K(8.6f); k.e[XC] = 1f; k.head = new Vector3(9f, 0f, 0f); k.spine = new Vector3(3f, 0f, 0f); k.l = brim; k.l.at += new Vector3(0f, -0.02f, 0.02f); k.stop = true;
		k = K(9.1f); k.e[XC] = 0f; k.head = new Vector3(-2f, 0f, 0f); k.spine = Vector3.zero; k.l = brim;
		k = K(9.6f); k.l = restL; k.e[GripL] = 0f; k.head = Vector3.zero;
		Toss one = new Toss();
		one.from = 1.5f; one.to = 2.1f; one.turns = 5f; one.boost = 1f;
		tosses.Add(one);
		Toss two = new Toss();
		two.from = 4.1f; two.to = 4.75f; two.turns = 6f; two.boost = 1f; two.miss = 0.05f; two.after = relief;
		tosses.Add(two);
	}

	private void Boss()
	{
		Loop(8f, 3);
		ArmKey restR = Idle(armR);
		ArmKey restL = Idle(armL);
		Vector3 fShade = new Vector3(-0.35f, 0.3f, -1f).normalized;
		ArmKey shade = Touch(armR, shadesBridge + new Vector3(0.055f, 0f, 0.02f), new Vector3(0.8f, -0.6f, -0.1f), fShade, Perp(Vector3.left, fShade), 0f, 1f, 0.9f);
		ArmKey shadeUp = shade;
		shadeUp.at += new Vector3(0f, 0.05f, -0.01f);
		Vector3 fChain = new Vector3(0.3f, -0.2f, -1f).normalized;
		ArmKey grab = Touch(armL, chainFront + new Vector3(-0.02f, 0f, 0.02f), new Vector3(-0.8f, -0.6f, -0.15f), fChain, Perp(Vector3.up, fChain), 1f, 0f, 0.7f);
		ArmKey pull = grab;
		pull.at += new Vector3(0f, 0.02f, 0.07f);
		pull.chest = 0.5f;
		Key k = K(0f); k.e[XC] = 1f;
		k = K(1.2f); k.r = shade; k.e[PointR] = 1f; k.head = new Vector3(2f, 6f, 0f);
		k = K(1.95f); k.r = shadeUp; k.e[XA] = 1f; k.head = new Vector3(-5f, 10f, 0f); k.stop = true;
		k = K(2.9f); k.r = shadeUp; k.e[XA] = 1f; k.head = new Vector3(-4f, 14f, 0f);
		k = K(3.45f); k.r = shade; k.e[XA] = 0f; k.head = new Vector3(0f, 6f, 0f);
		k = K(4.0f); k.r = restR; k.e[PointR] = 0f; k.head = Vector3.zero;
		k = K(4.8f); k.l = grab; k.e[GripL] = 0.6f; k.head = new Vector3(8f, 0f, 0f);
		k = K(5.25f); k.l = pull; k.e[XB] = 1f; k.spine = new Vector3(-4f, 0f, 0f); k.head = new Vector3(-7f, -4f, 0f);
		k = K(5.6f); k.l = grab; k.e[XB] = 0.4f;
		k = K(5.95f); k.l = pull; k.e[XB] = 1f; k.stop = true;
		k = K(6.6f); k.l = restL; k.e[GripL] = 0f; k.e[XB] = 0f; k.spine = Vector3.zero; k.head = new Vector3(-2f, 0f, 0f);
		k = K(7.4f); k.head = Vector3.zero;
	}

	// The Boss's nod to the beat (an even count of beats to the loop): 0-1, a quick dip on each beat.
	private void BossBeat(float t)
	{
		int beats = Mathf.Max(1, Mathf.RoundToInt(loop / 0.6f));
		float period = loop / beats;
		float u = Mathf.Repeat(t, period) / period;
		float nod = Mathf.Exp(-u * 6f) * Mathf.Sin(Mathf.Min(u * 6f, 1f) * Mathf.PI * 0.5f + 0.4f);
		float on = Mathf.Clamp01(now[ChX + XC]) * soften;
		if (on <= 0f) return;
		Turn(head, Vector3.right, nod * 5f * on);
		Turn(spine, Vector3.right, nod * 1.5f * on);
		// a sway every two beats
		float sway = Mathf.Sin(t / period * Mathf.PI);
		Turn(spine, Vector3.forward, sway * 2.5f * on);
		Turn(head, Vector3.forward, -sway * 2f * on);
	}

	private void Robot()
	{
		Loop(9f, 3);
		if (saw != null && Application.isPlaying)
		{
			// out, running and away again by itself, as in the GILLA-LAB tube
			saw.demo = true;
		}
	}

	private void Rot()
	{
		Loop(6f, 2);
	}

	private void Crush()
	{
		Loop(7f, 3);
	}

	private void Pickaxe()
	{
		Loop(8f, 3);
	}

	private static float Of(float[] by, int finger)
	{
		if (by == null || by.Length == 0) return 0f;
		return by[Mathf.Clamp(finger, 0, by.Length - 1)];
	}

	// A finger's curl from a hand shape (w of it over the relaxed hand), x the loop's share gone, with a
	// little life in it (flex) that doesn't move every finger together.
	private float Shape(float[] shape, float w, float x, int finger, float flex = 0.05f, float phase = 0f)
	{
		float baseCurl = Mathf.Lerp(Of(Relaxed, finger), Of(shape, finger), Mathf.Clamp01(w));
		float life = flex * Mathf.Sin((x * breaths + finger * 0.37f + phase) * Mathf.PI * 2f);
		return baseCurl + life;
	}

	// The apes' fingers: relaxed, gripping (GripL/R) or pointing the index (PointL/R), relative to the pose.
	private void ApeFingers(float t, float[] e)
	{
		float x = loop > 0f ? t / loop : 0f;
		float gl = e[GripL];
		float gr = e[GripR];
		float pl = Mathf.Clamp01(e[PointL]);
		float pr = Mathf.Clamp01(e[PointR]);
		if (knucklesL != null)
		{
			Curl(knucklesL, (float d, int f) => Mathf.Lerp(gl + Shape(Relaxed, 0f, x, f, 0.04f, 0f) - Of(Relaxed, f), Of(Pointing, f), pl), t, 0.03f);
		}
		if (knucklesR != null)
		{
			Curl(knucklesR, (float d, int f) => Mathf.Lerp(gr + Shape(Relaxed, 0f, x, f, 0.04f, 0.5f) - Of(Relaxed, f), Of(Pointing, f), pr), t, 0.03f);
		}
	}

	private void MonsterProps(Func<string, Transform> find)
	{
		saw = GetComponentInChildren<RobotSaw>(true);
		sawNose = find("saw_nose");
		jawBone = find("jaw");
	}

	// The monster's bones written each frame on top of its Animator's pose.
	private void MonsterDriven(List<Transform> list)
	{
		string[] names = new string[]
		{
			"spine", "spine_01", "spine_02", "chest", "neck", "head", "jaw",
			"shoulder_L", "shoulder_R", "clavicle_L", "clavicle_R",
			"upperarm_L", "upperarm_R", "lowerarm_L", "lowerarm_R", "lowerarm_twist_L", "lowerarm_twist_R",
			"hand_L", "hand_R"
		};
		for (int i = 0; i < names.Length; i++)
		{
			Transform b = FindBone(names[i]);
			if (b != null && !list.Contains(b)) list.Add(b);
		}
	}

	// A wave with a whole number of cycles to the loop (so it loops).
	private float Wave(float t, int times, float phase = 0f)
	{
		return Mathf.Sin((t / Mathf.Max(0.01f, loop) * times + phase) * Mathf.PI * 2f);
	}

	// Sin(t * radPerSecond + phase), its speed nudged to a whole number of cycles to the loop: a quick
	// wobble that carries on through the loop's end instead of jumping there.
	private float Osc(float t, float radPerSecond, float phase = 0f)
	{
		float len = Mathf.Max(0.01f, loop);
		float cycles = Mathf.Max(1f, Mathf.Round(radPerSecond * len / (Mathf.PI * 2f)));
		return Mathf.Sin(t / len * cycles * Mathf.PI * 2f + phase);
	}

	// One beat's dip (u: 0-1 through the beat): eased down to 1 over its first fifth, eased back to 0 by
	// its end; starting and ending still, so one beat runs into the next with no jump.
	private static float Beat(float u)
	{
		u = Mathf.Repeat(u, 1f);
		const float down = 0.2f;
		return u < down ? Smooth(u / down) : 1f - Smooth((u - down) / (1f - down));
	}

	// 0 before a, eased up to 1 by b, 1 till c, eased down to 0 by d.
	private float Bump(float t, float a, float b, float c, float d)
	{
		return Smooth(Window(t, a, b, c, d));
	}

	// A knock at `from` ringing out: size, period (s), dying away over fade (s).
	private float Settle(float t, float from, float size, float period, float fade)
	{
		float u = Mathf.Repeat(t - from, Mathf.Max(0.01f, loop));
		if (u > fade * 5f) return 0f;
		return size * Mathf.Exp(-u / Mathf.Max(0.01f, fade)) * Mathf.Sin(u / Mathf.Max(0.01f, period) * Mathf.PI * 2f);
	}

	// The monsters' moves, on top of their Animator's idle.
	private void MonsterMotion(float t)
	{
		float k = soften;
		// everyone breathes and sways a little
		Turn(spine, Vector3.right, Wave(t, breaths) * 1.2f * k);
		Turn(spine, Vector3.forward, Wave(t, 1, 0.25f) * 1.5f * k);
		switch (act)
		{
			case Act.Robot: RobotMoves(t); break;
			case Act.Crush: CrushMoves(t); break;
			case Act.Rot: RotMoves(t); break;
			case Act.Pickaxe: PickaxeMoves(t); break;
			case Act.Skewer: SkewerMoves(t); break;
			default: RotMoves(t); break;
		}
	}

	private void MonsterFingers(float t)
	{
		float grip = 0f;
		float twitch = 0f;
		switch (act)
		{
			case Act.Crush: grip = Heft(t) > 0.05f ? 0.5f : 0.15f; break;
			case Act.Rot: twitch = 0.25f; grip = 0.1f + 0.15f * Wave(t, 3); break;
			case Act.Pickaxe: grip = 0.2f + 0.3f * Inspect(t); break;
			case Act.Robot: grip = 0.1f; break;
			case Act.Skewer: grip = 0.15f + 0.25f * SkewerReady(t); break;
		}
		float g = grip * soften;
		float tw = twitch * soften;
		if (knucklesL != null)
		{
			Curl(knucklesL, (float d) => g + tw * Mathf.Sin(t * 7f + d * 2f), t, 0f);
		}
		if (knucklesR != null)
		{
			Curl(knucklesR, (float d) => g + tw * Mathf.Sin(t * 6.3f + d * 2f + 1f), t, 0f);
		}
	}

	// The Robot's saw motor (0-1): the saw's own while it runs, else the stand's guess.
	private float Rev(float t)
	{
		if (saw != null && saw.isActiveAndEnabled)
		{
			return Mathf.Clamp01(saw.MotorLevel);
		}
		return Bump(t, 2.5f, 2.8f, 5.2f, 5.6f);
	}

	private void RobotMoves(float t)
	{
		float k = soften;
		bool outNow = saw != null && saw.isActiveAndEnabled && saw.Now != RobotSaw.Phase.Rest;
		float wantOut = saw != null && saw.isActiveAndEnabled ? (outNow ? 1f : 0f) : Bump(t, 2f, 2.6f, 5.6f, 6.4f);
		sawOut = Mathf.MoveTowards(sawOut, wantOut, Time.deltaTime * 2.5f);
		float rev = Rev(t);
		float shake = rev * (Mathf.Sin(t * 71f) * 0.6f + Mathf.Sin(t * 43f) * 0.4f);
		// the saw arm up and forward, the other braced out, leaning in as it runs
		ArmTurns(armR, 28f * sawOut * k, 6f * sawOut * k, -14f * sawOut * k + shake * 1.5f * k, 0f, shake * 2f * k);
		ArmTurns(armL, 8f * sawOut * k, 12f * sawOut * k, -10f * sawOut * k, 0f, 0f);
		Turn(spine, Vector3.right, (5f * rev + 2f * sawOut) * k);
		Turn(spine, Vector3.up, 8f * sawOut * k);
		Turn(chest != spine ? chest : spine, Vector3.up, shake * 0.8f * k);
		if (sawNose != null && sawOut > 0.05f)
		{
			LookAt(sawNose.position, 0.55f * sawOut * k);
		}
	}

	// Crush's hammer: up over his shoulder (1), the slam through (to -0.3), held, back.
	private float Heft(float t)
	{
		if (t < 1.8f) return 0f;
		if (t < 3.0f) return Smooth((t - 1.8f) / 1.2f);
		if (t < 3.22f)
		{
			float u = (t - 3.0f) / 0.22f;
			return Mathf.Lerp(1f, -0.3f, u * u);
		}
		if (t < 4.6f) return -0.3f;
		if (t < 6.0f) return Mathf.Lerp(-0.3f, 0f, Smooth((t - 4.6f) / 1.4f));
		return 0f;
	}

	private void CrushMoves(float t)
	{
		float k = soften;
		float h = Heft(t);
		float up = Mathf.Max(0f, h);
		float down = Mathf.Max(0f, -h);
		float ring = Settle(t, 3.22f, 1f, 0.16f, 0.25f);
		ArmTurns(armR, (100f * up - 25f * down) * k, 15f * up * k, -(60f * up + 20f * down) * k, 20f * up * k, -15f * up * k);
		ArmTurns(armL, 20f * down * k, 10f * up * k, -25f * down * k, 0f, 0f);
		Turn(spine, Vector3.right, (-8f * up + 18f * down + ring * 3f) * k);
		Turn(spine, Vector3.up, 10f * up * k);
		Turn(head, Vector3.right, (12f * down + ring * 2f) * k);
		Jaw(10f * up * k + 6f * Mathf.Abs(ring) * k);
		sunk = Vector3.down * (0.05f * down + 0.01f * Mathf.Abs(ring)) * unit * k;
	}

	private void RotMoves(float t)
	{
		float k = soften;
		float reach = Bump(t, 0.6f, 1.6f, 3.6f, 4.6f);
		float twitch = Settle(t, 2.1f, 1f, 0.12f, 0.12f) + Settle(t, 4.9f, 0.8f, 0.1f, 0.1f);
		Turn(spine, Vector3.forward, Wave(t, 1) * 5f * k);
		Turn(spine, Vector3.right, (6f + 4f * reach) * k);
		Turn(neck != null ? neck : head, Vector3.forward, Wave(t, 1, 0.4f) * 10f * k);
		Turn(head, Vector3.right, (Wave(t, 2, 0.1f) * 6f + twitch * 8f) * k);
		ArmTurns(armL, (55f * reach + Wave(t, 3) * 4f) * k, 5f * k, -12f * reach * k, 0f, twitch * 10f * k);
		ArmTurns(armR, (62f * reach + Wave(t, 3, 0.5f) * 4f) * k, 5f * k, -15f * reach * k, 0f, -twitch * 10f * k);
		Jaw((Bump(t, 1.2f, 1.5f, 2.6f, 3.0f) * 24f + Mathf.Abs(twitch) * 6f) * k);
	}

	// Pickaxe looking his pick over (0-1).
	private float Inspect(float t)
	{
		return Bump(t, 1.0f, 1.8f, 4.6f, 5.6f);
	}

	private void PickaxeMoves(float t)
	{
		float k = soften;
		float look = Inspect(t);
		float taps = Settle(t, 2.6f, 1f, 0.18f, 0.12f) + Settle(t, 3.3f, 1f, 0.18f, 0.12f) + Settle(t, 4.0f, 1f, 0.18f, 0.12f);
		float rest = Bump(t, 5.8f, 6.4f, 7.2f, 7.8f);
		ArmTurns(armR, (45f * look + 70f * rest) * k, (-8f * look + 20f * rest) * k, (-50f * look - 70f * rest + taps * 12f) * k, 25f * look * k, taps * 10f * k);
		Turn(spine, Vector3.up, -10f * look * k);
		if (armR != null && armR.hand != null)
		{
			LookAt(armR.hand.position, 0.65f * look * k);
		}
		Turn(head, Vector3.forward, 8f * look * k);
		Jaw(Mathf.Abs(taps) * 8f * k);
	}

	private void MonsterLook(float t)
	{
		if (viewerOn > 0.001f)
		{
			LookAt(viewer, viewerOn * 0.6f * soften);
		}
	}

	private void RoutineOf(Act which)
	{
		switch (which)
		{
			case Act.Nerd: Nerd(); break;
			case Act.Boss: Boss(); break;
			case Act.Cowboy: Cowboy(); break;
			case Act.Vip: Vip(); break;
			case Act.Robot: Robot(); break;
			case Act.Rot: Rot(); break;
			case Act.Crush: Crush(); break;
			case Act.Pickaxe: Pickaxe(); break;
			case Act.Snowman: Snowman(); break;
			case Act.Elf: Elf(); break;
			case Act.Skewer: Skewer(); break;
			default: Loop(8f, 3); break;
		}
	}

	// The act's props, found by name.
	private void PropsOfAct(Func<string, Transform> find)
	{
		apple = Named("Cos_Apple");
		if (apple != null)
		{
			appleRestPos = apple.localPosition;
			appleRestRot = apple.localRotation;
			List<Renderer> list = new List<Renderer>();
			for (int i = 0; i < 8; i++)
			{
				Transform b = apple.Find("Bite" + i);
				if (b == null) break;
				Renderer r = b.GetComponent<Renderer>();
				if (r != null) list.Add(r);
			}
			bites = list.ToArray();
			biteAt = apple.Find("BiteAt");
			appleSkin = bites.Length > 0 ? bites[0] : apple.GetComponentInChildren<Renderer>(true);
		}
		revolver = Named("Cos_Revolver");
		if (revolver != null)
		{
			revolverRestPos = revolver.localPosition;
			revolverRestRot = revolver.localRotation;
			revolverSpin = revolver.Find("Spin");
			muzzle = revolver.Find("Muzzle");
			revolverSkin = revolver.GetComponentInChildren<Renderer>(true);
			Transform grip = revolver.Find("Grip");
			Transform parent = revolver.parent;
			if (parent != null)
			{
				Vector3 pivot = revolverSpin != null ? revolverSpin.position : revolver.position;
				spinPivot = parent.InverseTransformPoint(pivot);
				// round the gun's own side
				spinAxis = parent.InverseTransformDirection(revolver.right).normalized;
				Vector3 from = grip != null ? grip.position : revolver.position;
				Vector3 to = muzzle != null ? muzzle.position : revolver.position + revolver.forward * 0.3f;
				gunFwdOwn = parent.InverseTransformDirection(to - from).normalized;
				gunUpOwn = Perp(parent.InverseTransformDirection(revolver.up), gunFwdOwn);
			}
		}
		hat = Contains("Hat", "Fedora");
		tie = Contains("Tie", null);
		chain = Contains("Chain", null);
		shades = Contains("Shades", "Glasses");
		coin = Contains("StandCoin", null);
		if (coin != null)
		{
			coinSkin = coin.GetComponentInChildren<Renderer>(true);
		}
	}

	private void Props(Func<string, Transform> find)
	{
		PropsOfAct(find);
		MonsterProps(find);
		Vector3 fwd = BodyDir(Vector3.forward);
		Vector3 up = BodyDir(Vector3.up);
		if (hat != null && hat.parent != null)
		{
			hatRestPos = hat.localPosition;
			hatRestRot = hat.localRotation;
			Bounds b = Bounds(hat);
			hatPivot = hat.parent.InverseTransformPoint(FrontOf(b, -fwd));
			hatSide = hat.parent.InverseTransformDirection(BodyDir(Vector3.right)).normalized;
			hatFront = BodyOf(FrontOf(b, fwd) - up * b.extents.y * 0.55f);
		}
		else
		{
			hatFront = headB + new Vector3(0f, 0.2f, 0.24f);
			if (head != null) hatSide = head.InverseTransformDirection(BodyDir(Vector3.right)).normalized;
		}
		if (tie != null && tie.parent != null)
		{
			tieRestPos = tie.localPosition;
			tieRestRot = tie.localRotation;
			Bounds b = Bounds(tie);
			Vector3 knot = FrontOf(b, up);
			knot += fwd * b.extents.z * 0.5f;
			tieKnot = tie.parent.InverseTransformPoint(knot);
			tieSide = tie.parent.InverseTransformDirection(fwd).normalized;
		}
		Vector3 tieAt = tie != null ? BodyOf(FrontOf(Bounds(tie), up) + fwd * Bounds(tie).extents.z) : OnChest(0f, 0.42f, true, 0f);
		if (chain != null && chain.parent != null)
		{
			chainRestPos = chain.localPosition;
			chainRestRot = chain.localRotation;
			Bounds b = Bounds(chain);
			chainTop = chain.parent.InverseTransformPoint(FrontOf(b, up) - fwd * b.extents.z);
			chainFront = BodyOf(FrontOf(b, fwd) - up * b.extents.y * 0.5f);
		}
		else
		{
			chainFront = OnChest(0f, 0.25f, false, 0.02f);
		}
		if (shades != null && shades.parent != null)
		{
			shadesRestPos = shades.localPosition;
			shadesRestRot = shades.localRotation;
			Bounds b = Bounds(shades);
			Vector3 bridge = FrontOf(b, fwd);
			shadesBridge = BodyOf(bridge);
			shadesHinge = shades.parent.InverseTransformPoint(bridge - fwd * Mathf.Max(0.05f * unit, b.size.z));
			shadesUp = shades.parent.InverseTransformDirection(up).normalized * unit;
		}
		else
		{
			shadesBridge = bridgeB;
		}
		// the tie's knot in the body's frame for the hand (kept apart from its pivot)
		if (tie != null)
		{
			tieKnotB = tieAt;
		}
		else
		{
			tieKnotB = OnChest(0f, 0.4f, true, 0f);
		}
		// the coin's two places in the right hand
		if (coin != null && armR != null && armR.hand != null)
		{
			Transform h = armR.hand;
			Vector3 f, p;
			HandFrame(armR, out f, out p);
			Vector3 palmMid = h.position + f * (armR.palmLen * unit * 0.4f) * StandScale() + p * 0.012f * unit * StandScale();
			Transform thumb = FindBone("thumb3_R");
			Vector3 thumbTip = thumb != null ? thumb.position + p * 0.008f * unit * StandScale() : palmMid + f * 0.03f * unit * StandScale();
			if (coin.parent == h)
			{
				coinInPalm = h.InverseTransformPoint(palmMid);
				coinOnThumb = h.InverseTransformPoint(thumbTip);
				Vector3 pOwn = h.InverseTransformDirection(p);
				coinInPalmTurn = Quaternion.FromToRotation(Vector3.up, pOwn);
				coinOnThumbTurn = Quaternion.FromToRotation(Vector3.up, pOwn) * Quaternion.AngleAxis(25f, Vector3.right);
			}
			else
			{
				coinInPalm = coin.localPosition;
				coinOnThumb = coin.localPosition;
				coinInPalmTurn = coin.localRotation;
				coinOnThumbTurn = coin.localRotation;
			}
		}
	}

	private Vector3 tieKnotB;
	// The way the face points, in the head's own space.
	private Vector3 headFaceOwn = Vector3.forward;

	private void RestPropsOfAct()
	{
		if (apple != null)
		{
			apple.localPosition = appleRestPos;
			apple.localRotation = appleRestRot;
		}
		if (revolver != null)
		{
			revolver.localPosition = revolverRestPos;
			revolver.localRotation = revolverRestRot;
		}
		if (hat != null)
		{
			hat.localPosition = hatRestPos;
			hat.localRotation = hatRestRot;
		}
		if (tie != null)
		{
			tie.localPosition = tieRestPos;
			tie.localRotation = tieRestRot;
		}
		if (chain != null)
		{
			chain.localPosition = chainRestPos;
			chain.localRotation = chainRestRot;
		}
		if (shades != null)
		{
			shades.localPosition = shadesRestPos;
			shades.localRotation = shadesRestRot;
		}
	}

	private void RestProps()
	{
		RestPropsOfAct();
		flying = false;
	}

	// Where the act's head goes: the apple, the gun, the coin, the thrown thing; else a glance at you.
	private void LookOfAct(float t, float[] extra)
	{
		switch (act)
		{
			case Act.Nerd:
				if (flying)
				{
					LookAt(ThrownLook(t), 0.8f);
				}
				else if (biteAt != null && extra[XB] > 0.3f)
				{
					LookAt(biteAt.position, 0.25f * Mathf.Clamp01(extra[XB]));
				}
				break;
			case Act.Cowboy:
				if (revolver != null)
				{
					float spinning = Window(t, 0.8f, 1.05f, 2.3f, 2.6f);
					if (spinning > 0f) LookAt(revolver.position, 0.6f * spinning);
				}
				break;
			case Act.Vip:
				if (flying)
				{
					LookAt(ThrownLook(t), 0.85f);
				}
				break;
			case Act.Boss:
				BossBeat(t);
				break;
			case Act.Snowman:
				Shiver(t, Mathf.Clamp01(extra[XB]));
				break;
			case Act.Elf:
				ElfBeat(t, Mathf.Clamp01(now[ChX + XC]) * soften);
				break;
			default:
				if (IsMonster) MonsterLook(t);
				break;
		}
	}

	private void Look(float t, float[] extra)
	{
		LookOfAct(t, extra);
		if (!IsMonster && viewerOn > 0.001f && !flying)
		{
			// a glance at whoever's close (less while the act's busy with its hands)
			float busy = Mathf.Max(now[ChL], now[ChR + 0]);
			LookAt(viewer, viewerOn * (0.45f - 0.25f * busy) * soften);
		}
		// chewing
		if (extra[XB] > 0f && act == Act.Nerd)
		{
			Jaw(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 2f * 3.2f)) * 8f * Mathf.Clamp01(extra[XB]) * soften);
		}
	}

	// The act's props as the moment has them.
	private void HoldOfAct(float t, float[] extra)
	{
		switch (act)
		{
			case Act.Nerd:
				if (bites != null && bites.Length > 0)
				{
					int stage = Mathf.Clamp(Mathf.FloorToInt(extra[XA] + 0.001f), 0, bites.Length - 1);
					for (int i = 0; i < bites.Length; i++)
					{
						bool on = i == stage;
						if (bites[i].enabled != on) bites[i].enabled = on;
					}
					appleSkin = bites[stage];
				}
				Push(extra[XC]);
				break;
			case Act.Boss:
				Lift(Mathf.Clamp01(extra[XA]) * 32f);
				Tug(Mathf.Clamp01(extra[XB]) * 14f);
				break;
			case Act.Cowboy:
				SpinRevolver(t);
				Tip(Mathf.Clamp01(extra[XB]) * 16f);
				break;
			case Act.Vip:
				if (!flying) CoinInHand(extra[XA]);
				Tug(extra[XB] * 9f);
				Tip(Mathf.Clamp01(extra[XC]) * 16f);
				break;
			case Act.Snowman:
				HatInHand(Mathf.Clamp01(extra[XA]));
				break;
			case Act.Elf:
				Tip(Mathf.Clamp(extra[XB], -1f, 1f) * 10f);
				break;
		}
	}

	private void Hold(float t, float[] extra)
	{
		HoldOfAct(t, extra);
		FlyThrown(t);
	}

	// The act's prop point for a hand: the Nerd's apple bite, the Cowboy's muzzle. The wrist for the rest.
	private void AimOfAct(Arm a, ref Vector3 point)
	{
		if (a == null || a.hand == null) return;
		a.aimOwn = Vector3.zero;
		if (act == Act.Nerd && a.left && biteAt != null)
		{
			a.aimOwn = a.hand.InverseTransformPoint(biteAt.position);
		}
		else if (act == Act.Cowboy && a.left && muzzle != null)
		{
			a.aimOwn = a.hand.InverseTransformPoint(muzzle.position);
		}
		if (a.aimOwn != Vector3.zero)
		{
			Vector3 world = a.hand.TransformPoint(a.aimOwn);
			point = BodyOf(world);
		}
	}

	// A new key at t, carrying on from the last one.
	protected Key K(float t)
	{
		Key k = Later(t);
		keys.Add(k);
		return k;
	}

	// A key at t like the last one, kept aside (a toss's after-keys).
	private Key Later(float t)
	{
		Key prev = keys.Count > 0 ? keys[keys.Count - 1] : null;
		Key k = new Key();
		k.t = Mathf.Clamp(t, 0f, loop);
		if (prev != null)
		{
			k.spine = prev.spine;
			k.head = prev.head;
			k.l = prev.l;
			k.r = prev.r;
			k.e = (float[])prev.e.Clone();
		}
		else
		{
			k.l = Idle(armL);
			k.r = Idle(armR);
			k.e = new float[Extras];
		}
		return k;
	}

	// The loop's length, and how many breaths fit in it.
	protected void Loop(float seconds, int breaths)
	{
		loop = Mathf.Max(1f, seconds);
		this.breaths = Mathf.Max(1, breaths);
		breath = loop / this.breaths;
		breathDepth = IsMonster ? 1.4f : 1f;
	}

	// The keys in order, a fumbled toss's after-keys in with them, made into a table.
	private void Build()
	{
		for (int i = 0; i < tosses.Count; i++)
		{
			Key[] after = tosses[i].after;
			if (after == null || tosses[i].miss <= 0f) continue;
			for (int j = 0; j < after.Length; j++)
			{
				if (after[j] != null) keys.Add(after[j]);
			}
		}
		if (keys.Count == 0)
		{
			K(0f);
		}
		keys.Sort((x, y) => x.t.CompareTo(y.t));
		if (keys[0].t > 0f)
		{
			Key first = Later(0f);
			first.spine = Vector3.zero;
			first.head = Vector3.zero;
			first.l = Idle(armL);
			first.r = Idle(armR);
			first.e = new float[Extras];
			keys.Insert(0, first);
		}
		times = new float[keys.Count];
		table = new float[keys.Count][];
		for (int i = 0; i < keys.Count; i++)
		{
			Key k = keys[i];
			times[i] = k.t;
			float[] row = new float[Channels];
			Quaternion sp = Quaternion.Euler(k.spine);
			Quaternion hd = Quaternion.Euler(k.head);
			PutQ(row, ChSpine, sp);
			PutQ(row, ChHead, hd);
			PutArm(row, ChL, k.l);
			PutArm(row, ChR, k.r);
			for (int j = 0; j < Extras; j++)
			{
				row[ChX + j] = k.e != null && j < k.e.Length ? k.e[j] : 0f;
			}
			if (i > 0)
			{
				// same side as the key before (no long way round)
				for (int q = 0; q < QuatAt.Length; q++)
				{
					if (Side(row, table[i - 1], QuatAt[q]) < 0f)
					{
						for (int c = 0; c < 4; c++) row[QuatAt[q] + c] = -row[QuatAt[q] + c];
					}
				}
			}
			table[i] = row;
		}
	}

	private static void PutQ(float[] row, int c, Quaternion q)
	{
		row[c] = q.x;
		row[c + 1] = q.y;
		row[c + 2] = q.z;
		row[c + 3] = q.w;
	}

	private static Quaternion GetQ(float[] row, int c)
	{
		Quaternion q = new Quaternion(row[c], row[c + 1], row[c + 2], row[c + 3]);
		float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
		if (m < 1e-6f) return Quaternion.identity;
		return new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
	}

	private static void PutArm(float[] row, int c, ArmKey k)
	{
		row[c] = k.on;
		row[c + 1] = k.at.x; row[c + 2] = k.at.y; row[c + 3] = k.at.z;
		row[c + 4] = k.elbow.x; row[c + 5] = k.elbow.y; row[c + 6] = k.elbow.z;
		row[c + 7] = k.finger.x; row[c + 8] = k.finger.y; row[c + 9] = k.finger.z;
		row[c + 10] = k.palm.x; row[c + 11] = k.palm.y; row[c + 12] = k.palm.z;
		row[c + 13] = k.chest;
		row[c + 14] = k.head;
	}

	private static ArmKey GetArm(float[] row, int c)
	{
		ArmKey k = new ArmKey();
		k.on = Mathf.Clamp01(row[c]);
		k.at = new Vector3(row[c + 1], row[c + 2], row[c + 3]);
		k.elbow = new Vector3(row[c + 4], row[c + 5], row[c + 6]);
		k.finger = new Vector3(row[c + 7], row[c + 8], row[c + 9]);
		k.palm = new Vector3(row[c + 10], row[c + 11], row[c + 12]);
		k.chest = Mathf.Clamp01(row[c + 13]);
		k.head = Mathf.Clamp01(row[c + 14]);
		return k;
	}

	private static float Dot4(float[] a, float[] b, int c)
	{
		return a[c] * b[c] + a[c + 1] * b[c + 1] + a[c + 2] * b[c + 2] + a[c + 3] * b[c + 3];
	}

	// +1 if a sample's quaternion at c is on the reference's side, -1 if it's the long way round.
	private static float Side(float[] sample, float[] reference, int c)
	{
		return Dot4(sample, reference, c) < 0f ? -1f : 1f;
	}

	// The keys sampled at 30 a second over the loop.
	private void Bake()
	{
		int frames = Mathf.Max(2, Mathf.CeilToInt(loop * BakeRate) + 1);
		baked = new float[frames][];
		for (int f = 0; f < frames; f++)
		{
			float[] row = new float[Channels];
			SampleKeys(Mathf.Min(loop, f / BakeRate), row);
			baked[f] = row;
		}
	}

	// The baked pose at t (between its two nearest frames).
	private void Sample(float t, float[] into)
	{
		if (baked == null || baked.Length == 0)
		{
			SampleKeys(t, into);
			return;
		}
		float f = Mathf.Repeat(t, loop) * BakeRate;
		int i = Mathf.Clamp((int)f, 0, baked.Length - 1);
		int j = i + 1 < baked.Length ? i + 1 : 0;
		float u = Mathf.Clamp01(f - i);
		float[] a = baked[i];
		float[] b = baked[j];
		for (int c = 0; c < Channels; c++)
		{
			into[c] = a[c] + (b[c] - a[c]) * u;
		}
		for (int q = 0; q < QuatAt.Length; q++)
		{
			int c = QuatAt[q];
			if (Side(b, a, c) < 0f)
			{
				for (int n = 0; n < 4; n++) into[c + n] = a[c + n] - (b[c + n] + a[c + n]) * u;
			}
		}
		for (int x = 0; x < Extras; x++)
		{
			if (stepped[x]) into[ChX + x] = a[ChX + x];
		}
	}

	// The keys at t: Catmull-Rom through them (no carrying through a stop key), the extras eased between
	// keys (stepped ones held till the next).
	private void SampleKeys(float t, float[] into)
	{
		int n = keys.Count;
		if (n == 1)
		{
			Array.Copy(table[0], into, Channels);
			return;
		}
		t = Mathf.Clamp(t, 0f, loop);
		int i = n - 1;
		for (int k = 0; k < n - 1; k++)
		{
			if (t < times[k + 1])
			{
				i = k;
				break;
			}
		}
		float t1 = times[i];
		int i0 = i - 1;
		float t0;
		if (i0 < 0)
		{
			i0 = n - 1;
			t0 = times[i0] - loop;
		}
		else
		{
			t0 = times[i0];
		}
		int i2 = i + 1;
		float t2;
		if (i2 >= n)
		{
			i2 -= n;
			t2 = times[i2] + loop;
		}
		else
		{
			t2 = times[i2];
		}
		int i3 = i + 2;
		float t3;
		if (i3 >= n)
		{
			i3 -= n;
			t3 = times[i3] + loop;
		}
		else
		{
			t3 = times[i3];
		}
		float h1 = Mathf.Max(0.0001f, t2 - t1);
		float h0 = Mathf.Max(0.0001f, t1 - t0);
		float h2 = Mathf.Max(0.0001f, t3 - t2);
		float u = Mathf.Clamp01((t - t1) / h1);
		float[] p0 = table[i0];
		float[] p1 = table[i];
		float[] p2 = table[i2];
		float[] p3 = table[i3];
		bool stop1 = keys[i].stop;
		bool stop2 = keys[i2].stop;
		float u2 = u * u;
		float u3 = u2 * u;
		float hA = 2f * u3 - 3f * u2 + 1f;
		float hB = u3 - 2f * u2 + u;
		float hC = -2f * u3 + 3f * u2;
		float hD = u3 - u2;
		for (int c = 0; c < ChX; c++)
		{
			float a0 = p0[c], a1 = p1[c], a2 = p2[c], a3 = p3[c];
			if (IsQuat(c))
			{
				// the neighbours' quaternions on this key's side
				int qBase = c - ((c - ChSpine) % 4);
				a0 *= Side(p0, p1, qBase);
				a2 *= Side(p2, p1, qBase);
				a3 *= Side(p3, p1, qBase);
			}
			float m1 = stop1 ? 0f : Slope(a0, a1, a2, h0, h1) * h1;
			float m2 = stop2 ? 0f : Slope(a1, a2, a3, h1, h2) * h1;
			into[c] = hA * a1 + hB * m1 + hC * a2 + hD * m2;
		}
		for (int q = 0; q < QuatAt.Length; q++)
		{
			Quaternion qq = GetQ(into, QuatAt[q]);
			PutQ(into, QuatAt[q], qq);
		}
		float e = Smooth(u);
		for (int x = 0; x < Extras; x++)
		{
			int c = ChX + x;
			into[c] = stepped[x] ? p1[c] : Mathf.Lerp(p1[c], p2[c], e);
		}
	}

	private static bool IsQuat(int c)
	{
		return c >= ChSpine && c < ChHead + 4;
	}

	// The slope at b from its neighbours a (ha before) and c (hc after).
	private static float Slope(float a, float b, float c, float ha, float hc)
	{
		return ((b - a) / ha * hc + (c - b) / hc * ha) / (ha + hc);
	}

	// Poses the figure at t seconds into its loop.
	public void PoseAt(float t)
	{
		if (!ready)
		{
			Prepare();
			if (!ready) return;
		}
		poseTime = Mathf.Repeat(t, loop);
		standNow = StandMatrix;
		standInv = standNow.inverse;
		bodyNow = Frame * bodyTurn;
		Fresh();
		Sample(poseTime, now);
		Rest();
		Routine();
		Wrote();
	}

	// What the Animator (if any) put on the bones since we last wrote them.
	private void Fresh()
	{
		if (driven == null) return;
		bool any = false;
		for (int i = 0; i < driven.Length; i++)
		{
			Transform b = driven[i];
			if (b == null) continue;
			Quaternion q = b.localRotation;
			if (q != written[i])
			{
				if (animator != null && freshFrame >= 0 && Time.frameCount - freshFrame > 2)
				{
					// back after a gap (culled, disabled): ease over from where it was
					halfway[i] = smoothed[i];
					smoothAt = Time.time;
				}
				animated[i] = q;
				any = true;
			}
		}
		if (any)
		{
			freshFrame = Time.frameCount;
			lastFresh = Time.time;
		}
		float k = Mathf.Clamp01((Time.time - smoothAt) / 0.25f);
		for (int i = 0; i < driven.Length; i++)
		{
			smoothed[i] = k < 1f ? Quaternion.Slerp(halfway[i], animated[i], Smooth(k)) : animated[i];
		}
	}

	private void Wrote()
	{
		if (driven == null) return;
		for (int i = 0; i < driven.Length; i++)
		{
			if (driven[i] != null) written[i] = driven[i].localRotation;
		}
	}

	// The bones back to their base pose (the Animator's, or as they were made) and the props home.
	private void Rest()
	{
		if (driven != null)
		{
			for (int i = 0; i < driven.Length; i++)
			{
				if (driven[i] != null) driven[i].localRotation = smoothed[i];
			}
		}
		RestFingers();
		RestProps();
		sunk = Vector3.zero;
	}

	// Everything this moment does to the figure.
	private void Routine()
	{
		float t = poseTime;
		float[] extra = trailingExtras;
		for (int x = 0; x < Extras; x++) extra[x] = now[ChX + x];
		float k = soften;
		// the breath: the chest rises, the shoulders with it
		float b = Mathf.Sin(t / Mathf.Max(0.01f, breath) * Mathf.PI * 2f);
		if (IsMonster)
		{
			MonsterMotion(t);
			MonsterFingers(t);
			Look(t, extra);
			Breathe(b, k);
		}
		else
		{
			// the body first (everything after reaches for points in the world)
			Breathe(b, k);
			Quaternion sp = GetQ(now, ChSpine);
			Quaternion hd = GetQ(now, ChHead);
			Quaternion one = Quaternion.identity;
			sp = Quaternion.Slerp(one, sp, k);
			hd = Quaternion.Slerp(one, hd, k);
			TurnBy(spine, chest != spine ? chest : null, sp, 0.6f);
			Turn(spine, Vector3.right, -b * 1.1f * breathDepth * k);
			TurnBy(neck, head, hd, 0.35f);
			flying = InFlight(t);
			Look(t, extra);
			ArmKey l = GetArm(now, ChL);
			ArmKey r = GetArm(now, ChR);
			l.on *= k;
			r.on *= k;
			if (armL != null && l.on > 0.001f) Reach(armL, l);
			else liftL = Mathf.MoveTowards(liftL, 0f, Time.deltaTime * 40f);
			if (armR != null && r.on > 0.001f) Reach(armR, r);
			else liftR = Mathf.MoveTowards(liftR, 0f, Time.deltaTime * 40f);
			ApeFingers(t, extra);
			// the props, now the hands are where they go (a thrown thing flies on its own)
			Hold(t, extra);
		}
	}

	// The breath's rise: the shoulders up a touch, the whole figure a few millimetres (and any sink).
	private void Breathe(float b, float k)
	{
		if (shoulderL != null) Turn(shoulderL, Vector3.forward, -b * 0.8f * k);
		if (shoulderR != null) Turn(shoulderR, Vector3.forward, b * 0.8f * k);
		Vector3 bob = Vector3.up * (b * 0.003f * unit * breathDepth * k) + sunk;
		transform.localPosition = restOrigin + restTurn * Vector3.Scale(restScale, bob);
	}

	private readonly float[] trailingExtras = new float[Extras];

	private Vector3 Body(Vector3 m)
	{
		return spineAt + bodyTurn * (m * unit);
	}

	private Vector3 BodyOf(Vector3 world)
	{
		return Quaternion.Inverse(bodyTurn) * (ToStand(world) - spineAt) / Mathf.Max(0.0001f, unit);
	}

	// A point near the arm's shoulder (ape metres from it, body frame) in the body's frame.
	private Vector3 At(Arm a, Vector3 m)
	{
		return (a != null ? a.shoulderAt : Vector3.zero) + m;
	}

	private ArmKey Hand(Arm a, Vector3 m, Vector3 elbow, Vector3 finger, Vector3 palm, float on = 1f, float chest = 0f, float head = 0f)
	{
		return Reach(m, elbow, finger, palm, on, chest, head);
	}

	// A key that puts the index fingertip on `tip` (pads: how much of the finger's length reaches it).
	private ArmKey Touch(Arm a, Vector3 tip, Vector3 elbow, Vector3 finger, Vector3 palm, float chest = 0f, float head = 0f, float pads = 1f)
	{
		Vector3 f = finger.sqrMagnitude > 1e-8f ? finger.normalized : Vector3.forward;
		Vector3 p = Perp(palm, f);
		float len = a != null ? a.palmLen : 0.17f;
		// the pad, not the nail: a little off the surface along the palm's way
		Vector3 wrist = tip - f * len * Mathf.Clamp(pads, 0.3f, 1.2f) - p * 0.012f;
		return Reach(wrist, elbow, f, p, 1f, chest, head);
	}

	// How far below its pose the figure settles (each breath's dip, ape metres).
	private static float SinkOf(Act a)
	{
		switch (a)
		{
			case Act.Crush: return 0.012f;
			case Act.Rot: return 0.01f;
			case Act.Pickaxe: return 0.008f;
			case Act.Robot: return 0.004f;
			default: return 0.006f;
		}
	}

	private static ArmKey Idle(Arm a)
	{
		return a != null ? a.idle : default(ArmKey);
	}

	private Transform FindBone(string n)
	{
		if (bones == null)
		{
			bones = new Dictionary<string, Transform>();
			Transform[] all = GetComponentsInChildren<Transform>(true);
			for (int i = 0; i < all.Length; i++)
			{
				if (!bones.ContainsKey(all[i].name)) bones[all[i].name] = all[i];
			}
		}
		Transform t;
		return bones.TryGetValue(n, out t) ? t : null;
	}

	private Transform Named(string n)
	{
		return FindBone(n);
	}

	// The first child whose name has `a` (or `b`) in it, not a bone, not a glass lens.
	private Transform Contains(string a, string b)
	{
		Transform[] all = GetComponentsInChildren<Transform>(true);
		for (int i = 0; i < all.Length; i++)
		{
			string n = all[i].name;
			if (n.StartsWith("Glass_")) continue;
			if (n.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0 || (b != null && n.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0))
			{
				return all[i];
			}
		}
		return null;
	}

	// Which way the shoulder lifts the arm (about the body's forward): +1 the right, -1 the left.
	private float LiftWay(Transform shoulder, Arm a)
	{
		if (shoulder == null || a == null || a.upper == null) return a != null && a.left ? -1f : 1f;
		Vector3 out_ = a.upper.position - shoulder.position;
		Vector3 swing = Vector3.Cross(BodyDir(Vector3.forward), out_);
		return Vector3.Dot(swing, BodyDir(Vector3.up)) >= 0f ? 1f : -1f;
	}

	// A shrug toward a high target (on: how much the hand's keyed).
	private void LiftShoulder(Arm a, Vector3 target, float on)
	{
		Transform sh = a.left ? shoulderL : shoulderR;
		if (sh == null) return;
		Vector3 tb = BodyOf(target);
		float want = Mathf.Clamp01((tb.y - a.shoulderAt.y + 0.05f) / 0.35f) * 14f * on;
		float lift = a.left ? liftL : liftR;
		lift = Mathf.MoveTowards(lift, want, Time.deltaTime * 60f);
		if (a.left) liftL = lift;
		else liftR = lift;
		Turn(sh, Vector3.forward, lift * LiftWay(sh, a));
	}

	private void RestFingers()
	{
		if (IsMonster) return;      // the Animator's (restored with the driven bones)
		RestKnuckles(knucklesL);
		RestKnuckles(knucklesR);
	}

	private static void RestKnuckles(List<Knuckle> hand)
	{
		if (hand == null) return;
		for (int i = 0; i < hand.Count; i++)
		{
			if (hand[i].bone != null) hand[i].bone.localRotation = hand[i].rest;
		}
	}

	// The hand's finger joints (index, pinkie, thumb: three each), each bending toward the palm.
	private List<Knuckle> Fingers(Arm a, float scale)
	{
		List<Knuckle> list = new List<Knuckle>();
		if (a == null || a.hand == null) return list;
		string side = a.left ? "_L" : "_R";
		string[] names = new string[] { "index", "pinkie", "thumb" };
		float[][] most = new float[][]
		{
			new float[] { 70f, 85f, 60f },
			new float[] { 75f, 90f, 60f },
			new float[] { 30f, 40f, 45f }
		};
		Vector3 f, p;
		HandFrame(a, out f, out p);
		for (int fi = 0; fi < names.Length; fi++)
		{
			for (int j = 1; j <= 3; j++)
			{
				Transform bone = FindBone(names[fi] + j + side);
				if (bone == null) continue;
				Transform next = FindBone(names[fi] + (j + 1) + side);
				Vector3 dir;
				if (next != null) dir = next.position - bone.position;
				else if (bone.parent != null && bone.parent != a.hand) dir = bone.position - bone.parent.position;
				else dir = f;
				if (dir.sqrMagnitude < 1e-10f) dir = f;
				// toward the palm: round the finger's way crossed with the palm's
				Vector3 axisW = Vector3.Cross(dir.normalized, p);
				if (axisW.sqrMagnitude < 1e-8f) axisW = Vector3.Cross(f, p);
				Knuckle k = new Knuckle();
				k.bone = bone;
				k.axis = bone.InverseTransformDirection(axisW.normalized);
				k.most = most[fi][j - 1] * scale;
				k.finger = fi;
				k.rest = bone.localRotation;
				list.Add(k);
			}
		}
		return list;
	}

	// Turns a bone about one of the body's axes (degrees).
	private void Turn(Transform bone, Vector3 bodyAxis, float deg)
	{
		if (bone == null || Mathf.Abs(deg) < 0.0001f) return;
		bone.rotation = Quaternion.AngleAxis(deg, BodyDir(bodyAxis)) * bone.rotation;
	}

	// Turns a bone about the way to its child (a roll).
	private static void Roll(Transform bone, Transform child, float deg)
	{
		if (bone == null || child == null || Mathf.Abs(deg) < 0.0001f) return;
		Vector3 axis = child.position - bone.position;
		if (axis.sqrMagnitude < 1e-10f) return;
		bone.rotation = Quaternion.AngleAxis(deg, axis.normalized) * bone.rotation;
	}

	// An arm turned forward (raised ahead), outward, bent at the elbow, rolled, the wrist bent (degrees).
	private void ArmTurns(Arm a, float forward, float outward, float bend, float roll, float wrist)
	{
		if (a == null || a.upper == null) return;
		float s = a.left ? -1f : 1f;
		Turn(a.upper, Vector3.right, -forward);
		Turn(a.upper, Vector3.forward, s * outward);
		if (a.lower != null)
		{
			Roll(a.upper, a.lower, roll * s);
			Turn(a.lower, Vector3.right, bend);
		}
		if (a.hand != null)
		{
			Turn(a.hand, Vector3.right, wrist);
		}
	}

	// Curls a hand: amountAt(how far along the finger, 0-1) of each joint's most, with a wave down it.
	private void Curl(List<Knuckle> hand, Func<float, float> amountAt, float t, float wave)
	{
		if (hand == null) return;
		for (int i = 0; i < hand.Count; i++)
		{
			Knuckle k = hand[i];
			if (k.bone == null) continue;
			float along = (i % 3) / 2f;
			float a = Mathf.Clamp(amountAt(along) + wave * Mathf.Sin(t * 2.3f + i * 0.9f), -0.35f, 1f);
			k.bone.localRotation = k.bone.localRotation * Quaternion.AngleAxis(a * k.most, k.axis);
		}
	}

	// Curls a hand: amountAt(along, finger) of each joint's most.
	private void Curl(List<Knuckle> hand, Func<float, int, float> amountAt, float t, float wave)
	{
		if (hand == null) return;
		for (int i = 0; i < hand.Count; i++)
		{
			Knuckle k = hand[i];
			if (k.bone == null) continue;
			float along = (i % 3) / 2f;
			float a = Mathf.Clamp(amountAt(along, k.finger) + wave * Mathf.Sin(t * 2.3f + i * 0.9f), -0.35f, 1f);
			k.bone.localRotation = k.bone.localRotation * Quaternion.AngleAxis(a * k.most, k.axis);
		}
	}

	private void Awake()
	{
		// the older idle wobble these stands had: this does its job now
		ApeIdle older = GetComponent<ApeIdle>();
		if (older != null)
		{
			older.enabled = false;
		}
		Prepare();
	}

	// Finds the bones and props, measures the body, makes the act's keys and bakes them.
	public void Prepare()
	{
		if (ready) return;
		restOrigin = transform.localPosition;
		restTurn = transform.localRotation;
		restScale = transform.localScale;
		bones = null;
		Func<string, Transform> find = FindBone;
		animator = GetComponentInChildren<Animator>(true);
		if (animator != null && Application.isPlaying)
		{
			// on a stand: the idle (Speed 0) of its locomotion
			for (int i = 0; i < animator.parameterCount; i++)
			{
				AnimatorControllerParameter par = animator.GetParameter(i);
				if (par.name == "Speed" && par.type == AnimatorControllerParameterType.Float)
				{
					animator.SetFloat("Speed", 0f);
				}
			}
		}
		spine = find("spine");
		chest = find("chest");
		if (chest == null) chest = find("spine_02");
		if (chest == null) chest = spine;
		neck = find("neck");
		head = find("head");
		if (spine == null && head == null)
		{
			// nothing to pose
			return;
		}
		if (spine == null) spine = neck != null ? neck : head;
		spineRest = spine.localRotation;
		chestRest = chest != null ? chest.localRotation : Quaternion.identity;
		neckRest = neck != null ? neck.localRotation : Quaternion.identity;
		headRest = head != null ? head.localRotation : Quaternion.identity;
		standNow = StandMatrix;
		standInv = standNow.inverse;
		// the way it faces: head to eyes, flat (else its own forward)
		Transform eyeL = find("eye_L");
		Transform eyeR = find("eye_R");
		Vector3 eyes = Vector3.zero;
		bool haveEyes = eyeL != null || eyeR != null;
		if (eyeL != null && eyeR != null) eyes = (eyeL.position + eyeR.position) * 0.5f;
		else if (eyeL != null) eyes = eyeL.position;
		else if (eyeR != null) eyes = eyeR.position;
		Vector3 headW = head != null ? head.position : spine.position + transform.up * 0.6f;
		faceOwn = Vector3.forward;
		if (haveEyes)
		{
			Vector3 f = ToStand(eyes) - ToStand(headW);
			f.y = 0f;
			if (f.sqrMagnitude > 1e-8f) faceOwn = f.normalized;
		}
		bodyTurn = Quaternion.LookRotation(faceOwn, Vector3.up);
		bodyNow = Frame * bodyTurn;
		spineAt = ToStand(spine.position);
		float tall = (ToStand(headW) - spineAt).magnitude;
		unit = tall > 0.0001f ? Mathf.Clamp(tall / ApeHead, 0.1f, 20f) : 1f;
		headB = BodyOf(headW);
		eyesB = haveEyes ? BodyOf(eyes) : headB + new Vector3(0f, 0.11f, 0.13f);
		mouthB = eyesB + new Vector3(0f, -0.13f, 0.02f);
		if (head != null) headFaceOwn = head.InverseTransformDirection(BodyDir(Vector3.forward)).normalized;
		bridgeB = eyesB + new Vector3(0f, 0.01f, 0.05f);
		// the chest's and head's rest, for keys that ride on them
		if (chest != null) chestRestToStand = (standInv * chest.localToWorldMatrix).inverse;
		if (head != null) headRestToStand = (standInv * head.localToWorldMatrix).inverse;
		// arms, shoulders, fingers
		armL = MakeArm(find, true);
		armR = MakeArm(find, false);
		shoulderL = find("shoulder_L");
		if (shoulderL == null) shoulderL = find("clavicle_L");
		shoulderR = find("shoulder_R");
		if (shoulderR == null) shoulderR = find("clavicle_R");
		shoulderRestL = shoulderL != null ? shoulderL.localRotation : Quaternion.identity;
		shoulderRestR = shoulderR != null ? shoulderR.localRotation : Quaternion.identity;
		knucklesL = Fingers(armL, 1f);
		knucklesR = Fingers(armR, 1f);
		Props(find);
		// the arms' prop points and their rest keys in that convention
		FixIdle(armL);
		FixIdle(armR);
		// the bones written every frame
		List<Transform> list = new List<Transform>();
		Transform[] mine = new Transform[] { spine, chest, neck, head, shoulderL, shoulderR, jawBone };
		for (int i = 0; i < mine.Length; i++)
		{
			if (mine[i] != null && !list.Contains(mine[i])) list.Add(mine[i]);
		}
		Arm[] arms = new Arm[] { armL, armR };
		for (int i = 0; i < arms.Length; i++)
		{
			if (arms[i] == null) continue;
			Transform[] parts = new Transform[] { arms[i].upper, arms[i].lower, arms[i].hand };
			for (int j = 0; j < parts.Length; j++)
			{
				if (parts[j] != null && !list.Contains(parts[j])) list.Add(parts[j]);
			}
		}
		if (IsMonster)
		{
			MonsterDriven(list);
			List<Knuckle>[] hands = new List<Knuckle>[] { knucklesL, knucklesR };
			for (int h = 0; h < hands.Length; h++)
			{
				if (hands[h] == null) continue;
				for (int i = 0; i < hands[h].Count; i++)
				{
					if (hands[h][i].bone != null && !list.Contains(hands[h][i].bone)) list.Add(hands[h][i].bone);
				}
			}
		}
		driven = list.ToArray();
		animated = new Quaternion[driven.Length];
		written = new Quaternion[driven.Length];
		smoothed = new Quaternion[driven.Length];
		halfway = new Quaternion[driven.Length];
		for (int i = 0; i < driven.Length; i++)
		{
			Quaternion q = driven[i].localRotation;
			animated[i] = q;
			written[i] = q;
			smoothed[i] = q;
			halfway[i] = q;
		}
		smoothAt = -10f;
		// the act
		keys = new List<Key>();
		tosses.Clear();
		for (int i = 0; i < stepped.Length; i++) stepped[i] = false;
		breathDepth = 1f;
		RoutineOf(act);
		breathDepth *= SinkOf(act) / 0.006f;
		Build();
		Bake();
		if (Application.isPlaying)
		{
			WidenBounds();
			if (act == Act.Skewer)
			{
				// on a stand the SKEWER shows its blades out (SkewerBlades holds them out by itself, silently)
				SkewerBlades[] blades = GetComponentsInChildren<SkewerBlades>(true);
				for (int i = 0; i < blades.Length; i++)
				{
					blades[i].keepOut = true;
				}
			}
		}
		ready = true;
		float keep = soften;
		soften = 1f;
		PrepareTosses();
		soften = keep;
		// back to the pose it was made in until it starts
		Rest();
		RestKnuckles(knucklesL);
		RestKnuckles(knucklesR);
		Wrote();
	}

	// The arm's rest key (on 0), its point in the act's convention (a prop point for a holding hand).
	private void FixIdle(Arm a)
	{
		if (a == null || a.hand == null) return;
		Vector3 at = a.hand.position;
		Vector3 point = KeyPoint(a, at);
		Vector3 f, p;
		HandFrame(a, out f, out p);
		ArmKey k = new ArmKey();
		k.on = 0f;
		k.at = point;
		Vector3 elbow = a.lower != null ? BodyOf(a.lower.position) - (a.shoulderAt + BodyOf(a.hand.position)) * 0.5f : new Vector3(a.left ? -0.5f : 0.5f, -0.5f, -0.5f);
		k.elbow = elbow.sqrMagnitude > 1e-8f ? elbow.normalized : new Vector3(a.left ? -0.5f : 0.5f, -0.5f, -0.5f).normalized;
		k.finger = BodyDirOf(f);
		k.palm = BodyDirOf(p);
		a.idle = k;
	}

	private Arm MakeArm(Func<string, Transform> find, bool left)
	{
		string s = left ? "_L" : "_R";
		Transform upper = find("upperarm" + s);
		Transform lower = find("lowerarm" + s);
		Transform hand = find("hand" + s);
		if (upper == null || lower == null || hand == null) return null;
		Arm a = new Arm();
		a.left = left;
		a.upper = upper;
		a.lower = lower;
		a.hand = hand;
		a.index = find("index1" + s);
		a.pinkie = find("pinkie1" + s);
		a.upperRest = upper.localRotation;
		a.lowerRest = lower.localRotation;
		a.handRest = hand.localRotation;
		a.upperBind = upper.localRotation;
		a.lowerBind = lower.localRotation;
		a.handBind = hand.localRotation;
		a.hasBind = true;
		a.shoulderAt = BodyOf(upper.position);
		a.upperLen = (ToStand(lower.position) - ToStand(upper.position)).magnitude;
		a.lowerLen = (ToStand(hand.position) - ToStand(lower.position)).magnitude;
		Vector3 f, p;
		HandFrame(a, out f, out p);
		a.fingerOwn = hand.InverseTransformDirection(f).normalized;
		a.palmOwn = hand.InverseTransformDirection(p).normalized;
		Transform tip = find("index3" + s);
		float len = tip != null ? (ToStand(tip.position) - ToStand(hand.position)).magnitude * 1.15f : 0.17f * unit;
		a.palmLen = len / Mathf.Max(0.0001f, unit);
		a.along = hand.localPosition.sqrMagnitude > 1e-10f ? hand.localPosition.normalized : Vector3.up;
		return a;
	}

	// The hand's fingers' way and its palm's way (world), from its finger roots.
	private static void HandFrame(Arm a, out Vector3 finger, out Vector3 palm)
	{
		Transform h = a.hand;
		Vector3 i = a.index != null ? a.index.position : h.position + h.up * 0.05f;
		Vector3 p = a.pinkie != null ? a.pinkie.position : i;
		Vector3 mid = (i + p) * 0.5f;
		finger = mid - h.position;
		if (finger.sqrMagnitude < 1e-10f) finger = h.up;
		finger.Normalize();
		Vector3 across = i - p;
		if (across.sqrMagnitude < 1e-10f) across = h.right;
		palm = a.left ? Vector3.Cross(across, finger) : Vector3.Cross(finger, across);
		if (palm.sqrMagnitude < 1e-10f) palm = h.forward;
		palm.Normalize();
	}

	protected static ArmKey Reach(Vector3 at, Vector3 elbow, Vector3 finger, Vector3 palm, float on = 1f, float chest = 0f, float head = 0f)
	{
		ArmKey k = new ArmKey();
		k.on = on;
		k.at = at;
		k.elbow = elbow.sqrMagnitude > 1e-8f ? elbow.normalized : Vector3.down;
		k.finger = finger.sqrMagnitude > 1e-8f ? finger.normalized : Vector3.forward;
		k.palm = Perp(palm, k.finger);
		k.chest = chest;
		k.head = head;
		return k;
	}

	private static Vector3 Perp(Vector3 v, Vector3 to)
	{
		Vector3 n = to.sqrMagnitude > 1e-8f ? to.normalized : Vector3.forward;
		Vector3 p = v - n * Vector3.Dot(v, n);
		if (p.sqrMagnitude < 1e-8f)
		{
			p = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right);
		}
		return p.normalized;
	}

	private void OnEnable()
	{
		soften = 0f;
		if (!ready) Prepare();
		// each stand at its own place in its loop, so they don't all move together
		clock = Mathf.Repeat(transform.position.x * 1.7f + transform.position.z * 2.3f, Mathf.Max(1f, loop));
	}

	private void OnDisable()
	{
		if (!ready) return;
		Rest();
		RestKnuckles(knucklesL);
		RestKnuckles(knucklesR);
		transform.localPosition = restOrigin;
		if (coin != null) CoinInHand(1f);
		Wrote();
	}

	private void LateUpdate()
	{
		if (!ready) return;
		float dt = Time.deltaTime;
		clock += dt * Mathf.Max(0f, speed);
		soften = Mathf.MoveTowards(soften, 1f, dt / 0.8f);
		// Nobody's looking: its loop runs on, but it isn't posed till it's about to be seen again (a shop
		// full of stands costs nothing from the other end of the map).
		if (!Wanted()) return;
		Watch(dt);
		PoseAt(clock);
	}

	// Whether to pose it this frame: one of its renderers was drawn in the last half second, or it's close,
	// or it's within 75 degrees of where the camera faces (wider than any headset's view), so it's posed
	// before it comes into view; posing only once a renderer had been drawn showed its stale pose for a
	// frame, then a jump to the right one.
	private bool Wanted()
	{
		if (Seen() > 0)
		{
			lastSeen = Time.time;
			return true;
		}
		if (Time.time - lastSeen < 0.5f) return true;
		Camera cam = Camera.main;
		if (cam == null) return false;
		Vector3 d = transform.position - cam.transform.position;
		float dist = d.magnitude;
		if (dist < 3f) return true;
		if (dist > 25f) return false;
		return Vector3.Dot(d / dist, cam.transform.forward) > 0.26f;
	}

	// The monsters' skinned meshes are culled by a box (updateWhenOffscreen off) made for their idle: grown
	// here to hold what the act does with them (an arm out, a hammer up, a saw out), else a reaching arm
	// blinks out at the edge of the view. The apes' meshes measure themselves (updateWhenOffscreen on).
	private void WidenBounds()
	{
		SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
		for (int i = 0; i < skins.Length; i++)
		{
			SkinnedMeshRenderer s = skins[i];
			if (s == null || s.updateWhenOffscreen) continue;
			Bounds b = s.localBounds;
			float most = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
			// each side out by 30% of its biggest size
			b.Expand(most * 0.6f);
			s.localBounds = b;
		}
	}

	private Renderer[] seenBy;

	// How many of its renderers a camera drew last frame.
	private int Seen()
	{
		if (seenBy == null) seenBy = GetComponentsInChildren<Renderer>(true);
		int n = 0;
		for (int i = 0; i < seenBy.Length; i++)
		{
			Renderer r = seenBy[i];
			if (r != null && r.isVisible) n++;
		}
		return n;
	}

	// Whoever's close in front (the local player's eyes): where, and how much to glance at them.
	private void Watch(float dt)
	{
		Vector3 eyes;
		float want = 0f;
		Camera cam = Camera.main;
		if (cam != null)
		{
			eyes = cam.transform.position;
			Vector3 from = head != null ? head.position : transform.position;
			Vector3 d = eyes - from;
			float dist = d.magnitude;
			Vector3 fwd = BodyDir(Vector3.forward);
			float ahead = dist > 0.001f ? Vector3.Dot(d / dist, fwd) : 0f;
			if (dist < 4.5f && ahead > 0.1f)
			{
				want = Mathf.Clamp01((4.5f - dist) / 2f) * Mathf.Clamp01((ahead - 0.1f) / 0.4f);
			}
			viewer = Vector3.Lerp(viewer == Vector3.zero ? eyes : viewer, eyes, 1f - Mathf.Exp(-dt * 6f));
		}
		viewerOn = Mathf.MoveTowards(viewerOn, want, dt / 0.6f);
	}

	protected Vector3 ToStand(Vector3 world)
	{
		return standInv.MultiplyPoint3x4(world);
	}

	protected Vector3 FromStand(Vector3 local)
	{
		return standNow.MultiplyPoint3x4(local);
	}

	// A body-frame way in the world.
	private Vector3 BodyDir(Vector3 d)
	{
		return bodyNow * d;
	}

	private Vector3 BodyDirOf(Vector3 world)
	{
		Vector3 v = Quaternion.Inverse(bodyNow) * world;
		return v.sqrMagnitude > 1e-10f ? v.normalized : Vector3.forward;
	}

	private float StandScale()
	{
		return Mathf.Max(0.0001f, standNow.lossyScale.y);
	}

	// Turns a two-bone run (lower, upper) by a body-frame turn (euler degrees), `first` of it on the lower.
	private void Turn(Transform lower, Transform upper, Vector3 by, float first)
	{
		TurnBy(lower, upper, Quaternion.Euler(Wrap(by.x), Wrap(by.y), Wrap(by.z)), first);
	}

	private void TurnBy(Transform lower, Transform upper, Quaternion q, float first)
	{
		Quaternion w = bodyNow * q * Quaternion.Inverse(bodyNow);
		if (lower == null && upper == null) return;
		if (lower == null || upper == null)
		{
			Transform one = lower != null ? lower : upper;
			one.rotation = w * one.rotation;
			return;
		}
		float share = Mathf.Clamp01(first);
		lower.rotation = Quaternion.Slerp(Quaternion.identity, w, share) * lower.rotation;
		if (share < 1f)
		{
			upper.rotation = Quaternion.Slerp(Quaternion.identity, w, 1f - share) * upper.rotation;
		}
	}

	private static float Wrap(float deg)
	{
		return Mathf.DeltaAngle(0f, deg);
	}

	// A stand point as it is now that the chest / head it rides on have moved.
	protected Vector3 PointNow(Vector3 standPoint, float onChest, float onHead)
	{
		Vector3 p = standPoint;
		if (onChest > 0.001f && chest != null)
		{
			Vector3 rode = (standInv * chest.localToWorldMatrix).MultiplyPoint3x4(chestRestToStand.MultiplyPoint3x4(standPoint));
			p = Vector3.Lerp(p, rode, Mathf.Clamp01(onChest));
		}
		if (onHead > 0.001f && head != null)
		{
			Vector3 rode = (standInv * head.localToWorldMatrix).MultiplyPoint3x4(headRestToStand.MultiplyPoint3x4(standPoint));
			p = Vector3.Lerp(p, rode, Mathf.Clamp01(onHead));
		}
		return p;
	}

	// A wrist's world point in the arm's key convention (body frame).
	protected Vector3 KeyPoint(Arm a, Vector3 at)
	{
		Vector3 point = BodyOf(at);
		AimOfAct(a, ref point);
		return point;
	}

	// Reaches the hand for its key: two-bone IK to the wrist, the hand turned as keyed, its twist shared
	// with the forearm, the shoulder shrugging for a high reach, all blended over its pose by `on`.
	private void Reach(Arm a, ArmKey k)
	{
		if (a.upper == null || a.lower == null || a.hand == null) return;
		Vector3 target = Target(a, k);
		LiftShoulder(a, target, k.on);
		Quaternion u0 = a.upper.rotation;
		Quaternion l0 = a.lower.rotation;
		Quaternion h0 = a.hand.rotation;
		Vector3 s = a.upper.position;
		Vector3 e0 = a.lower.position;
		Vector3 w0 = a.hand.position;
		float lenA = (e0 - s).magnitude;
		float lenB = (w0 - e0).magnitude;
		Vector3 d = target - s;
		float dist = d.magnitude;
		if (dist < 1e-5f || lenA < 1e-5f || lenB < 1e-5f) return;
		Vector3 dir = d / dist;
		dist = Mathf.Clamp(dist, Mathf.Abs(lenA - lenB) + 1e-3f, (lenA + lenB) * 0.999f);
		float cosS = Mathf.Clamp((lenA * lenA + dist * dist - lenB * lenB) / (2f * lenA * dist), -1f, 1f);
		Vector3 pole = BodyDir(k.elbow.sqrMagnitude > 1e-8f ? k.elbow : Vector3.down);
		Vector3 bend = pole - dir * Vector3.Dot(pole, dir);
		if (bend.sqrMagnitude < 1e-8f)
		{
			bend = BodyDir(Vector3.down) - dir * Vector3.Dot(BodyDir(Vector3.down), dir);
			if (bend.sqrMagnitude < 1e-8f) bend = BodyDir(Vector3.back);
		}
		bend.Normalize();
		Vector3 elbow = s + dir * (cosS * lenA) + bend * (Mathf.Sqrt(1f - cosS * cosS) * lenA);
		a.upper.rotation = Quaternion.FromToRotation(a.lower.position - s, elbow - s) * a.upper.rotation;
		Vector3 wrist = s + dir * dist;
		a.lower.rotation = Quaternion.FromToRotation(a.hand.position - a.lower.position, wrist - a.lower.position) * a.lower.rotation;
		Quaternion want = HandTurn(a, k);
		Spread(a, want);
		Quaternion u1 = a.upper.rotation;
		Quaternion l1 = a.lower.rotation;
		Quaternion h1 = a.hand.rotation;
		float on = Mathf.Clamp01(k.on);
		if (on < 0.999f)
		{
			a.upper.rotation = Quaternion.Slerp(u0, u1, on);
			a.lower.rotation = Quaternion.Slerp(l0, l1, on);
			a.hand.rotation = Quaternion.Slerp(h0, h1, on);
		}
	}

	// The hand's world turn for a key (its fingers and palm as keyed).
	private Quaternion HandTurn(Arm a, ArmKey k)
	{
		Vector3 f = BodyDir(k.finger.sqrMagnitude > 1e-8f ? k.finger.normalized : Vector3.forward);
		Vector3 p = BodyDir(Perp(k.palm, k.finger.sqrMagnitude > 1e-8f ? k.finger : Vector3.forward));
		Vector3 fo = a.fingerOwn.sqrMagnitude > 1e-8f ? a.fingerOwn : Vector3.up;
		Vector3 po = Perp(a.palmOwn.sqrMagnitude > 1e-8f ? a.palmOwn : Vector3.forward, fo);
		return Quaternion.LookRotation(f, p) * Quaternion.Inverse(Quaternion.LookRotation(fo, po));
	}

	// The wrist's world target for a key (riding on the chest / head; a prop point moved back to the wrist).
	private Vector3 Target(Arm a, ArmKey k)
	{
		Vector3 standPoint = PointNow(Body(k.at), k.chest, k.head);
		Vector3 world = FromStand(standPoint);
		return Aim(a, world, k);
	}

	// Gives the hand's twist about the forearm half to the forearm, then turns the hand as wanted.
	private void Spread(Arm a, Quaternion handTo)
	{
		Quaternion handLocal = Quaternion.Inverse(a.lower.rotation) * handTo;
		float tw = Twist(Quaternion.identity, a.handBind, Quaternion.identity, handLocal, a.along);
		if (a.twistKnown)
		{
			// the same way round as last time (no flip through 180)
			tw += 360f * Mathf.Round((a.twist - tw) / 360f);
		}
		tw = Mathf.Clamp(tw, -150f, 150f);
		a.twist = tw;
		a.twistAt = poseTime;
		a.twistKnown = true;
		a.twistHalf = tw * 0.5f;
		Vector3 axis = a.hand.position - a.lower.position;
		if (axis.sqrMagnitude > 1e-10f)
		{
			a.lower.rotation = Quaternion.AngleAxis(a.twistHalf, axis.normalized) * a.lower.rotation;
		}
		a.hand.rotation = handTo;
	}

	// The child's twist about `along` (in the parent's space) now, against how it was bound (degrees).
	private static float Twist(Quaternion parentBind, Quaternion childBind, Quaternion parentNow, Quaternion childNow, Vector3 along)
	{
		Quaternion bound = Quaternion.Inverse(parentBind) * childBind;
		Quaternion nowRel = Quaternion.Inverse(parentNow) * childNow;
		Quaternion delta = nowRel * Quaternion.Inverse(bound);
		Vector3 v = new Vector3(delta.x, delta.y, delta.z);
		Vector3 ax = along.sqrMagnitude > 1e-10f ? along.normalized : Vector3.up;
		float proj = Vector3.Dot(v, ax);
		float angle = 2f * Mathf.Atan2(proj, delta.w) * Mathf.Rad2Deg;
		return Mathf.DeltaAngle(0f, angle);
	}

	// Turns the neck and head to look at a point (world), on: how much; within what a neck can do (the
	// turn measured from where the face points now, so it adds to the act's own head turns).
	protected void LookAt(Vector3 point, float on)
	{
		if (head == null || on <= 0.001f) return;
		Vector3 to = point - head.position;
		if (to.sqrMagnitude < 1e-6f) return;
		Vector3 want = BodyDirOf(to.normalized);
		Vector3 face = BodyDirOf(head.TransformDirection(headFaceOwn));
		float wantYaw = Mathf.Clamp(Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg, -65f, 65f);
		float wantPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(want.y, -1f, 1f)) * Mathf.Rad2Deg, -35f, 40f);
		float faceYaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
		float facePitch = -Mathf.Asin(Mathf.Clamp(face.y, -1f, 1f)) * Mathf.Rad2Deg;
		float k = Mathf.Clamp01(on);
		float yaw = Mathf.DeltaAngle(faceYaw, wantYaw) * k;
		float pitch = Mathf.DeltaAngle(facePitch, wantPitch) * k;
		Turn(neck, head, new Vector3(pitch, yaw, 0f), 0.4f);
	}

	// The wrist for a keyed point: a prop point (aimOwn) taken back to the wrist the keyed hand turn puts it at.
	private Vector3 Aim(Arm a, Vector3 keyed, ArmKey k)
	{
		if (a.aimOwn == Vector3.zero) return keyed;
		Quaternion want = HandTurn(a, k);
		Vector3 offset = want * Vector3.Scale(a.aimOwn, a.hand.lossyScale);
		return keyed - offset;
	}

	// The wrist for a keyed point with the hand as it is now.
	private Vector3 Aim(Arm a, Vector3 keyed)
	{
		if (a == null || a.aimOwn == Vector3.zero || a.hand == null) return keyed;
		return keyed - a.hand.TransformVector(a.aimOwn);
	}

#if UNITY_EDITOR
	// Editor tests only: the figure's measurements in the frame its keys use (ape metres from the spine: x right,
	// y up, z forward), so poses can be checked against the body they're for.
	public string DescribeBody()
	{
		if (!ready) Prepare();
		System.Text.StringBuilder s = new System.Text.StringBuilder();
		s.Append(name).Append(" act=").Append(act).Append(" loop=").Append(loop.ToString("0.0")).Append(" unit=").Append(unit.ToString("0.000"));
		s.Append(" head=").Append(headB.ToString("F3")).Append(" eyes=").Append(eyesB.ToString("F3")).Append(" mouth=").Append(mouthB.ToString("F3"));
		if (chest != null) s.Append(" chest=").Append(BodyOf(chest.position).ToString("F3"));
		s.Append(" hatFront=").Append(hatFront.ToString("F3"));
		if (hat != null)
		{
			Bounds b = Bounds(hat);
			s.Append(" hat=").Append(hat.name).Append(" centre=").Append(BodyOf(b.center).ToString("F3")).Append(" size=").Append((b.size / Mathf.Max(0.0001f, unit)).ToString("F3"));
		}
		foreach (Arm a in new[] { armL, armR })
		{
			if (a == null) continue;
			s.Append(a.left ? " | L" : " | R");
			s.Append(" shoulder=").Append(a.shoulderAt.ToString("F3"));
			s.Append(" upper=").Append((a.upperLen / Mathf.Max(0.0001f, unit)).ToString("0.000"));
			s.Append(" lower=").Append((a.lowerLen / Mathf.Max(0.0001f, unit)).ToString("0.000"));
			s.Append(" palm=").Append(a.palmLen.ToString("0.000"));
			s.Append(" idleAt=").Append(a.idle.at.ToString("F3")).Append(" idleFinger=").Append(a.idle.finger.ToString("F2")).Append(" idlePalm=").Append(a.idle.palm.ToString("F2"));
			s.Append(" aimOwn=").Append(a.aimOwn.ToString("F3"));
		}
		return s.ToString();
	}
#endif
}
