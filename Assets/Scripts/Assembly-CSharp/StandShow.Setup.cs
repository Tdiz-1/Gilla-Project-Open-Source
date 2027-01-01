// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build: StandShow, part (Setup). See StandShow.cs for the overview.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

public partial class StandShow
{
	public float LoopLength
	{
		get { return loop; }
	}

	// The frame the poses are made in: the set stand, else the figure's grandparent, else its parent.
	protected Transform Stand
	{
		get
		{
			if (stand != null)
			{
				return stand;
			}
			if (transform.parent != null && transform.parent.parent != null)
			{
				return transform.parent.parent;
			}
			return transform.parent;
		}
	}

	private void Awake()
	{
		Prepare();
	}

	// Finds the rig and the act's props, measures the rest pose against the stand, then keys and bakes the act.
	// A figure with a baked clip (PrepareClip) needs none of it.
	public void Prepare()
	{
		Transform[] all = null;
		Transform Find(string n)
		{
			foreach (Transform t in all)
			{
				if (t.name == n)
				{
					return t;
				}
			}
			return null;
		}

		if (ready)
		{
			return;
		}
		if (PrepareClip())
		{
			ready = true;
			return;
		}
		animator = GetComponentInChildren<Animator>();
		StandGrip grip = GetComponent<StandGrip>();
		if (grip != null)
		{
			grip.Open();
		}
		all = GetComponentsInChildren<Transform>(true);
		spine = Find("spine");
		chest = Find("chest");
		neck = Find("neck");
		head = Find("head");
		spineRest = spine != null ? spine.localRotation : Quaternion.identity;
		chestRest = chest != null ? chest.localRotation : Quaternion.identity;
		neckRest = neck != null ? neck.localRotation : Quaternion.identity;
		headRest = head != null ? head.localRotation : Quaternion.identity;
		if (act == Act.Nerd)
		{
			transform.position = transform.position + Vector3.down * 0.42f;
		}
		sunk = transform.localPosition;
		Transform s = Stand;
		restTurn = Quaternion.Inverse(s.rotation) * transform.rotation;
		restOrigin = ToStand(transform.position);
		Matrix4x4 toStand = StandMatrix.inverse;
		Transform chestBone = chest != null ? chest : (spine != null ? spine : transform);
		chestRestToStand = toStand * chestBone.localToWorldMatrix;
		Transform headBone = head != null ? head : transform;
		headRestToStand = toStand * headBone.localToWorldMatrix;
		// (the build works restTurn out a second time here, the same way)
		restTurn = Quaternion.Inverse(s.rotation) * transform.rotation;
		armL = MakeArm(Find, true);
		armR = MakeArm(Find, false);
		PropsOfAct(Find);
		MonsterProps(Find);
		ThumbForHold();
		FingerInGuard();
		// the monsters (Robot, Rot, Crush, Pickaxe, Skewer, Auger, Grapple, Brute) move past their meshes' bounds
		if ((int)act <= 15 && ((1 << (int)act) & 0xE4F0) != 0 && Application.isPlaying)
		{
			WidenBounds();
		}
		keys = new List<Key>();
		Routine();
		Build();
		ready = true;
	}

	private void WidenBounds()
	{
		SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
		for (int i = 0; i < skins.Length; i++)
		{
			SkinnedMeshRenderer skin = skins[i];
			Transform root = skin.rootBone != null ? skin.rootBone : skin.transform;
			float scale = Mathf.Abs(root.lossyScale.x);
			if (scale < 1e-6f)
			{
				continue;
			}
			Bounds b = skin.localBounds;
			b.Expand(2f / scale);
			skin.localBounds = b;
		}
	}

	// An arm's bones (by the rig's names), its rest, lengths, hand axes, idle key and the skin's bind pose.
	private Arm MakeArm(Func<string, Transform> find, bool left)
	{
		string side = left ? "_L" : "_R";
		Arm a = new Arm();
		a.left = left;
		a.upper = find("upperarm" + side);
		a.lower = find("lowerarm" + side);
		a.hand = find("hand" + side);
		a.index = find("index1" + side);
		a.pinkie = find("pinkie1" + side);
		if (a.upper == null || a.lower == null || a.hand == null || a.index == null || a.pinkie == null)
		{
			return null;
		}
		a.upperRest = a.upper.localRotation;
		a.lowerRest = a.lower.localRotation;
		a.handRest = a.hand.localRotation;
		a.shoulderAt = ToStand(a.upper.position);
		a.upperLen = Vector3.Distance(a.upper.position, a.lower.position);
		a.lowerLen = Vector3.Distance(a.lower.position, a.hand.position);
		a.palmLen = Vector3.Distance(a.hand.position, (a.index.position + a.pinkie.position) * 0.5f);
		Vector3 finger;
		Vector3 palm;
		HandFrame(a, out finger, out palm);
		a.fingerOwn = a.hand.InverseTransformDirection(finger);
		a.palmOwn = a.hand.InverseTransformDirection(palm);

		// the idle key: where the hand hangs at rest, in the body's frame
		Quaternion toBody = Quaternion.Inverse(Stand.rotation * restTurn);
		Vector3 shoulder = a.upper.position;
		Vector3 wrist = a.hand.position;
		Vector3 at = Quaternion.Inverse(restTurn) * (ToStand(a.hand.position) - a.shoulderAt) / a.Length;
		Vector3 elbow = (toBody * (a.lower.position - (shoulder + wrist) * 0.5f)).normalized;
		Vector3 fingerWay = (toBody * finger).normalized;
		Vector3 palmWay = (toBody * palm).normalized;
		a.idle = new ArmKey
		{
			on = 0f,
			at = at,
			elbow = elbow,
			finger = fingerWay,
			palm = palmWay,
			chest = 0f,
			head = 0f
		};

		// the bind pose of the first skin that has all three bones
		SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
		for (int i = 0; i < skins.Length; i++)
		{
			SkinnedMeshRenderer skin = skins[i];
			Transform[] bones = skin.bones;
			Matrix4x4[] binds = skin.sharedMesh != null ? skin.sharedMesh.bindposes : null;
			int iu = Array.IndexOf(bones, a.upper);
			int il = Array.IndexOf(bones, a.lower);
			int ih = Array.IndexOf(bones, a.hand);
			if (binds != null && (iu | il | ih) >= 0 && Mathf.Max(iu, Mathf.Max(il, ih)) < binds.Length)
			{
				a.upperBind = binds[iu].inverse.rotation;
				a.lowerBind = binds[il].inverse.rotation;
				a.handBind = binds[ih].inverse.rotation;
				a.hasBind = true;
				return a;
			}
		}
		return a;
	}

	// The hand's finger and palm directions (world), as the avatar driver works them out.
	private static void HandFrame(Arm a, out Vector3 finger, out Vector3 palm)
	{
		Vector3 knuckles;
		ApeAvatarDriver.HandFrame(a.hand, a.index, a.pinkie, a.left, out finger, out palm, out knuckles);
	}

	private void OnEnable()
	{
		// each stand starts at its own point in the loop (by where it stands)
		Vector3 p = transform.position;
		clock = Mathf.Repeat(p.x * 1.3f + p.z * 0.7f, 30f);
	}

	private void LateUpdate()
	{
		if (!ready)
		{
			return;
		}
		clock += Time.deltaTime * speed;
		int seen = Seen();
		if (seen == 0)
		{
			return;
		}
		// seen only from close by but off screen: one frame in eight, staggered
		if (seen == 1 && ((Time.frameCount + stagger) & 7) != 0)
		{
			return;
		}
		PoseAt(clock);
	}

	// 0: too far from the camera (25 m); 1: near but none of its renderers is on screen; 2: on screen.
	private int Seen()
	{
		if (stagger < 0)
		{
			stagger = staggers++ % 8;
		}
		Camera cam = Camera.main;
		if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > 625f)
		{
			return 0;
		}
		if (seenBy == null)
		{
			seenBy = GetComponentsInChildren<Renderer>(true);
		}
		if (seenBy.Length == 0)
		{
			return 2;
		}
		for (int i = 0; i < seenBy.Length; i++)
		{
			Renderer r = seenBy[i];
			if (r != null && r.isVisible)
			{
				return 2;
			}
		}
		return 1;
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
			case Act.EvilSanta: EvilSanta(); break;
			case Act.Pvp: Pvp(); break;
			case Act.Auger: Auger(); break;
			case Act.Grapple: Grapple(); break;
			case Act.Brute: Brute(); break;
			case Act.Bandage: Bandage(); break;
			case Act.Construction: Construction(); break;
		}
	}

	private void Routine()
	{
		if (head != null)
		{
			faceOwn = head.InverseTransformDirection(Frame * Vector3.forward);
		}
		RoutineOf(act);
		if (keys.Count == 0)
		{
			K(0f);
		}
	}

	// The acts' props, found by name: their rest poses and the points the hands and head go for.
	private void PropsOfAct(Func<string, Transform> find)
	{
		apple = find("Cos_Apple");
		if (apple != null)
		{
			SeatInLeft(apple, ToyKind.Apple);
			appleRestPos = apple.localPosition;
			appleRestRot = apple.localRotation;
			// the bitten stages: only the whole apple shows
			foreach (Transform bite in apple)
			{
				if (bite.name.StartsWith("Bite"))
				{
					bite.gameObject.SetActive(bite.name == "Bite0");
				}
			}
			Transform whole = apple.Find("Bite0");
			appleSkin = whole != null ? whole.GetComponent<Renderer>() : null;
		}
		revolver = find("Cos_Revolver");
		if (revolver != null)
		{
			SeatInLeft(revolver, ToyKind.Revolver);
			revolverRestPos = revolver.localPosition;
			revolverRestRot = revolver.localRotation;
			revolverSpin = revolver.Find("Spin");
		}
		hat = find("Cos_OutlawHat") ?? find("Cos_VIPFedora") ?? find("Cos_SnowTopHat");
		if (hat != null)
		{
			hatRestPos = hat.localPosition;
			hatRestRot = hat.localRotation;
			Bounds b = Bounds(hat);
			Vector3 fwd = Frame * Vector3.forward;
			Transform parent = hat.parent;
			// the brim's back edge (the hat tips round it) and the brim's front (the hand's grip)
			hatPivot = parent.InverseTransformPoint(new Vector3(b.center.x, b.center.y - b.extents.y, b.center.z) - fwd * (b.extents.magnitude * 0.25f));
			hatFront = BodyOf(FrontOf(b, fwd) + Vector3.down * (b.extents.y * 0.8f));
		}
		tie = find("Cos_VIPTie");
		if (tie != null)
		{
			tieRestPos = tie.localPosition;
			tieRestRot = tie.localRotation;
			Bounds b = Bounds(tie);
			Vector3 fwd = Frame * Vector3.forward;
			tieKnot = BodyOf(FrontOf(b, fwd) + Vector3.up * (b.extents.y * 0.82f));
		}
		chain = find("Cos_IcedChain");
		if (chain != null)
		{
			chainRestPos = chain.localPosition;
			chainRestRot = chain.localRotation;
			Bounds b = Bounds(chain);
			Vector3 fwd = Frame * Vector3.forward;
			chainFront = BodyOf(FrontOf(b, fwd) + Vector3.down * (b.extents.y * 0.75f));
			chainTop = chain.parent.InverseTransformPoint(new Vector3(b.center.x, b.center.y + b.extents.y, b.center.z) - fwd * (b.extents.magnitude * 0.3f));
		}
		shades = find("Cos_IcedShades");
		if (shades != null)
		{
			shadesRestPos = shades.localPosition;
			shadesRestRot = shades.localRotation;
			Bounds b = Bounds(shades);
			Vector3 side = Frame * Vector3.right;
			Vector3 fwd = Frame * Vector3.forward;
			shadesBridge = BodyOf(FrontOf(b, side) + fwd * (b.extents.magnitude * 0.25f));
		}
		sawNose = find("saw_nose");
		saw = GetComponentInChildren<RobotSaw>(true);
		// the Robot's saw stays out on the stand (silent)
		if (saw != null && act == Act.Robot)
		{
			saw.keepOut = true;
		}
		revolverSkin = revolver != null ? revolver.GetComponentInChildren<Renderer>() : null;
		coin = find("StandCoin");
		coinSkin = coin != null ? coin.GetComponent<Renderer>() : null;
		if (coin != null && armR != null)
		{
			// the coin's two places in the right hand: on the thumb (flipping) and in the palm
			Transform thumb = find("thumb3_R") ?? find("thumb2_R");
			Vector3 finger;
			Vector3 palm;
			HandFrame(armR, out finger, out palm);
			Vector3 across = Vector3.ProjectOnPlane(armR.index.position - armR.pinkie.position, finger).normalized;
			Vector3 indexAt = armR.index.position;
			Vector3 pinkieAt = armR.pinkie.position;
			if (coinSkin != null)
			{
				// RECOVERY: unsure — the build reads the coin's bounds here but nothing it works out from them is used
				Bounds coinBounds = coinSkin.bounds;
			}
			Vector3 tip = (thumb != null ? thumb : armR.index).position;
			Vector3 handAt = armR.hand.position;
			coinOnThumb = armR.hand.InverseTransformPoint(tip + across * 0.012f + finger * 0.01f);
			Vector3 middle = (indexAt + pinkieAt) * 0.5f;
			coinInPalm = armR.hand.InverseTransformPoint(handAt + (middle - handAt) * 0.6f + palm * (armR.palmLen * 0.16f));
			coinOnThumbTurn = Quaternion.Inverse(armR.hand.rotation) * Quaternion.LookRotation(finger, across);
			coinInPalmTurn = Quaternion.Inverse(armR.hand.rotation) * Quaternion.LookRotation(finger, palm);
		}
		ChristmasProps(find);
		WorkProps(find);
	}

	private void Props(Func<string, Transform> find)
	{
		PropsOfAct(find);
	}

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
		RestChristmasProps();
		RestWorkProps();
	}

	private void RestProps()
	{
		RestPropsOfAct();
	}

	// The act's head and body on top of the keys: the monsters' look, the Christmas acts' mouths and bounces,
	// the Bandage's look at the roll, the Construction's goggles.
	private void LookOfAct(float t, float[] extra)
	{
		switch (act)
		{
			case Act.Boss:
				BossBeat(t);
				break;
			case Act.Robot:
			case Act.Rot:
			case Act.Crush:
			case Act.Pickaxe:
			case Act.Skewer:
			case Act.Auger:
			case Act.Grapple:
			case Act.Brute:
				MonsterLook(t);
				break;
			case Act.Snowman:
				LiftBody(extra);
				Gape(t, 0.55f);
				break;
			case Act.Elf:
				LiftBody(extra);
				ElfBounce(t, extra[0]);
				Gape(t, 0.5f);
				break;
			case Act.EvilSanta:
				LiftBody(extra);
				Laugh(t, extra[0]);
				break;
			case Act.Bandage:
				LiftBody(extra);
				WrapLook(t);
				break;
			case Act.Construction:
				LiftBody(extra);
				MoveGoggles(extra[0]);
				OpenMouth(Bump(t, 4.8f, 5.05f, 5.2f, 5.6f) * 0.35f);
				break;
		}
	}

	private void Look(float t, float[] extra)
	{
		LookOfAct(t, extra);
	}

	// The act's props as the moment has them (and the head on the thrown thing).
	private void HoldOfAct(float t, float[] extra)
	{
		switch (act)
		{
			case Act.Nerd:
				FlyThrown(t);
				if (apple != null)
				{
					LookAt(ThrownLook(t), extra[0]);
				}
				break;
			case Act.Boss:
				Lift(extra[0]);
				Push(extra[1]);
				break;
			case Act.Cowboy:
				SpinRevolver(t);
				FlyThrown(t);
				if (revolver != null)
				{
					LookAt(ThrownLook(t), extra[1]);
				}
				break;
			case Act.Vip:
				CoinInHand(extra[1]);
				FlyThrown(t);
				if (coin != null)
				{
					LookAt(ThrownLook(t), extra[0]);
				}
				break;
			case Act.Pickaxe:
				Jaw(extra[1]);
				break;
			case Act.Snowman:
				CarryHat(t);
				FlyThrown(t);
				break;
			case Act.Elf:
				TwirlCane(t);
				FlyThrown(t);
				break;
			case Act.Bandage:
				WrapRoll(t);
				break;
		}
	}

	private void Hold(float t, float[] extra)
	{
		HoldOfAct(t, extra);
	}

	private Vector3 Aim(Arm a, Vector3 keyed)
	{
		AimOfAct(a, ref keyed);
		return keyed;
	}

	// The act's hand target on top of the key: the Elf's cane twirl, the Bandage's wrap.
	private void AimOfAct(Arm a, ref Vector3 point)
	{
		if (act == Act.Elf)
		{
			TwirlWrist(a, ref point);
		}
		if (act == Act.Bandage)
		{
			WrapAim(a, ref point);
		}
	}
}
