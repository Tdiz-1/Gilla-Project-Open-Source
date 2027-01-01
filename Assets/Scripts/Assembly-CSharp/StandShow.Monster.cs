// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build: StandShow, part (Monster). See StandShow.cs for the overview.
// The monsters keep their Animator's idle; on top of it each act turns the spine, shoulders and arms
// (ArmTurns), curls the fingers (Curl) and looks at its own tool (MonsterLook), all keyed to the loop
// by bumps (Bump: a Window over the loop's time) and waves (Wave: whole sines over the loop).
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class StandShow
{
	// =================================================================== the acts' keys

	private void Robot()
	{
		Loop(7.2f, 3);
		Key k = K(0f);
		k.l = Idle(armL);
		k.r = Idle(armR);
		k.head = new Vector3(3f, -6f, 0f);
		k = K(3.4f);
		k.head = new Vector3(2f, 7f, -2f);
	}

	private void Rot()
	{
		Loop(7.2f, 3);
		breathDepth = 2.2f;
		Key k = K(0f);
		k.l = Idle(armL);
		k.r = Idle(armR);
		k.spine = new Vector3(5f, 0f, 3f);
		k.head = new Vector3(6f, -12f, 6f);
		k = K(2.4f);
		k.spine = new Vector3(6f, 0f, -3f);
		k.head = new Vector3(8f, 12f, -6f);
		k = K(4.8f);
		k.spine = new Vector3(4f, 0f, 0f);
		k.head = new Vector3(-2f, 0f, 0f);
	}

	private void Crush()
	{
		Loop(8.4f, 3);
		breathDepth = 1.6f;
		Key k = K(0f);
		k.l = Idle(armL);
		k.r = Idle(armR);
		k.head = new Vector3(2f, -6f, 0f);
		k = K(2f);
		k.head = new Vector3(3f, 6f, -2f);
		k = K(6.6f);
		k.head = new Vector3(1f, -2f, 2f);
	}

	private void Pickaxe()
	{
		Loop(8f, 3);
		breathDepth = 1.4f;
		Key k = K(0f);
		k.l = Idle(armL);
		k.r = Idle(armR);
		k.head = new Vector3(2f, -4f, 0f);
		k = K(6.7f);
		k.head = new Vector3(0f, 9f, 2f);
		k = K(7.3f);
		k.head = new Vector3(1f, -2f, 0f);
	}

	private void Skewer()
	{
		Loop(8.4f, 3);
		breathDepth = 1.8f;
		Key k = K(0f);
		k.l = Idle(armL);
		k.r = Idle(armR);
		k.head = new Vector3(2f, 3f, 0f);
		k = K(4.9f);
		k.head = new Vector3(2f, -8f, 2f);
		k = K(7.4f);
		k.head = new Vector3(0f, 0f, 0f);
	}

	private void Auger()
	{
		Loop(9.6f, 3);
		breathDepth = 1.6f;
		Key k = K(0f);
		k.l = Idle(armL);
		k.r = Idle(armR);
		k.head = new Vector3(2f, 2f, 0f);
		k = K(5.3f);
		k.head = new Vector3(1f, -6f, 1f);
		k = K(8.6f);
		k.head = new Vector3(2f, 1f, 0f);
	}

	private void Grapple()
	{
		Loop(9.6f, 3);
		breathDepth = 1.6f;
		Key k = K(0f);
		k.l = Idle(armL);
		k.r = Idle(armR);
		k.head = new Vector3(2f, 2f, 0f);
		k = K(5.4f);
		k.head = new Vector3(1f, 6f, 1f);
		k = K(8.6f);
		k.head = new Vector3(2f, 1f, 0f);
	}

	private void Brute()
	{
		Loop(9.6f, 3);
		breathDepth = 1.8f;
		Key k = K(0f);
		k.l = Idle(armL);
		k.r = Idle(armR);
		k.head = new Vector3(1f, -3f, 0f);
		k = K(4.2f);
		k.head = new Vector3(3f, 2f, 2f);
		k = K(7.2f);
		k.head = new Vector3(-1f, -2f, 0f);
	}

	// =================================================================== the monster rig

	// Robot, Rot, Crush, Pickaxe, Skewer, Auger, Grapple, Brute.
	private bool IsMonster
	{
		get { return (uint)act < 16u && ((0xE4F0 >> (int)act) & 1) != 0; }
	}

	// The shoulders (and which way they lift), the finger joints, and each act's tool points.
	private void MonsterProps(Func<string, Transform> find)
	{
		shoulderL = find("shoulder_L") ?? find("clavicle_L");
		shoulderR = find("shoulder_R") ?? find("clavicle_R");
		shoulderRestL = shoulderL != null ? shoulderL.localRotation : Quaternion.identity;
		shoulderRestR = shoulderR != null ? shoulderR.localRotation : Quaternion.identity;
		liftL = LiftWay(shoulderL, armL);
		liftR = LiftWay(shoulderR, armR);
		if (IsMonster)
		{
			float scale = act == Act.Brute ? 1.35f : 1f;
			knucklesL = Fingers(armL, scale);
			// the right hand's fingers only where that hand has no tool in it
			knucklesR = (act == Act.Rot || act == Act.Skewer || act == Act.Auger || act == Act.Brute) ? Fingers(armR, scale) : null;
		}
		else
		{
			knucklesL = Fingers(armL, 0.8f);
			knucklesR = Fingers(armR, 0.8f);
		}
		if (act == Act.Skewer)
		{
			bladeL = find("blade_L");
			bladeTipL = find("bladetip_L");
			bladeR = find("blade_R");
			bladeTipR = find("bladetip_R");
		}
		if (act == Act.Auger)
		{
			drillShown = GetComponentInChildren<AugerDrill>(true);
			drillRoot = find("drill_R");
			drillTip = find("drilltip_R");
			drillRight = drillRoot != null;
			if (!drillRight)
			{
				drillRoot = find("drill_L");
				drillTip = find("drilltip_L");
			}
		}
		if (act == Act.Grapple)
		{
			hookShown = GetComponentInChildren<GrappleHook>(true);
			hookTip = find("hooktip_R");
		}
	}

	// Which way the shoulder bone turns (about the body's forward) to lift its arm: +1 or -1 (0: none).
	private float LiftWay(Transform shoulder, Arm a)
	{
		if (shoulder == null || a == null) return 0f;
		Quaternion keep = shoulder.localRotation;
		float y = a.upper.position.y;
		shoulder.rotation = Quaternion.AngleAxis(10f, Frame * Vector3.forward) * shoulder.rotation;
		float way = a.upper.position.y > y ? 1f : -1f;
		shoulder.localRotation = keep;
		return way;
	}

	// Lifts the arm's shoulder a little as its hand reaches up (up to 13 degrees).
	private void LiftShoulder(Arm a, Vector3 target, float on)
	{
		Transform shoulder = a.left ? shoulderL : shoulderR;
		float way = a.left ? liftL : liftR;
		if (shoulder == null || way == 0f) return;
		Vector3 d = target - a.upper.position;
		if (d.sqrMagnitude < 1e-08f) return;
		Vector3 dir = d.normalized;
		float up = Mathf.Clamp01(Vector3.Dot(dir, Vector3.up) + 0.1f);
		float deg = up * (up * 13f) * (3f - 2f * up) * on;
		shoulder.rotation = Quaternion.AngleAxis(way * deg, Frame * Vector3.forward) * shoulder.rotation;
	}

	private void RestFingers()
	{
		if (shoulderL != null) shoulderL.localRotation = shoulderRestL;
		if (shoulderR != null) shoulderR.localRotation = shoulderRestR;
		RestKnuckles(knucklesL);
		RestKnuckles(knucklesR);
	}

	private static void RestKnuckles(List<Knuckle> hand)
	{
		if (hand == null) return;
		foreach (Knuckle k in hand)
		{
			if (k.bone != null) k.bone.localRotation = k.rest;
		}
	}

	// The hand's finger joints (index, pinkie, thumb: 1 to 4 each, found by name), each with the axis
	// that bends it toward the palm, and how far it bends at most.
	private List<Knuckle> Fingers(Arm a, float scale)
	{
		Transform B(string n)
		{
			foreach (Transform b in GetComponentsInChildren<Transform>(true))
			{
				if (b.name == n) return b;
			}
			return null;
		}

		if (a == null) return null;
		string side = a.left ? "_L" : "_R";
		Vector3 finger, palm;
		HandFrame(a, out finger, out palm);
		Vector3 mid = (a.index.position + a.pinkie.position) * 0.5f;
		Vector3 across = a.index.position - a.pinkie.position;
		Vector3 wrist = a.hand.position;
		float palmLen = a.palmLen;
		List<Knuckle> list = new List<Knuckle>();
		string[] names = new string[] { "index", "pinkie", "thumb" };
		float[][] most = new float[][]
		{
			new float[] { 50f, 60f, 45f, 40f },
			new float[] { 55f, 65f, 50f, 45f },
			new float[] { 30f, 28f, 22f }
		};
		// a point in the middle of the palm, a little in front of it
		Vector3 center = wrist + (mid - wrist) * 0.55f + palm * palmLen * 0.6f;
		for (int f = 0; f < names.Length; f++)
		{
			List<Transform> bones = new List<Transform>();
			for (int j = 1; j < 5; j++)
			{
				Transform b = B(names[f] + j.ToString() + side);
				if (b != null) bones.Add(b);
			}
			for (int i = 0; i < bones.Count; i++)
			{
				Transform bone = bones[i];
				Vector3 to;
				if (i + 1 < bones.Count)
				{
					to = bones[i + 1].position;
				}
				else
				{
					// the last joint: on past it, 0.8 of the joint before
					Transform before = i != 0 ? bones[i - 1] : a.hand;
					to = bone.position + (bone.position - before.position) * 0.8f;
				}
				Vector3 dir = to - bone.position;
				if (dir.sqrMagnitude < 1e-08f) continue;
				Vector3 axisW = f == 2 ? Vector3.Cross(dir, center - bone.position) : Vector3.ProjectOnPlane(across, dir);
				if (axisW.sqrMagnitude < 1e-10f) axisW = Vector3.Cross(dir, palm);
				Vector3 axis = axisW.normalized;
				// bent 30 degrees about it, the joint's tip must go toward the palm
				Vector3 moved = Quaternion.AngleAxis(30f, axis) * dir - dir;
				bool toward;
				if (f == 2)
				{
					toward = (bone.position + dir + moved - center).magnitude < (bone.position + dir - moved - center).magnitude;
				}
				else
				{
					toward = Vector3.Dot(moved, palm) > 0f;
				}
				if (!toward) axis = -axis;
				Knuckle k = new Knuckle();
				k.bone = bone;
				k.axis = bone.InverseTransformDirection(axis);
				k.most = most[f][Mathf.Min(i, most[f].Length - 1)] * scale;
				k.finger = f;
				k.joint = i;
				k.rest = bone.localRotation;
				list.Add(k);
			}
		}
		return list;
	}

	// The bones a monster's moves write on top of its Animator: the finger joints and the shoulders.
	private void MonsterDriven(List<Transform> list)
	{
		if (knucklesL != null)
		{
			foreach (Knuckle k in knucklesL) list.Add(k.bone);
		}
		if (knucklesR != null)
		{
			foreach (Knuckle k in knucklesR) list.Add(k.bone);
		}
		list.Add(shoulderL);
		list.Add(shoulderR);
	}

	// Turns a bone about one of the body's axes (degrees).
	private void Turn(Transform bone, Vector3 bodyAxis, float deg)
	{
		if (bone == null || Mathf.Abs(deg) < 0.0001f) return;
		bone.rotation = Quaternion.AngleAxis(deg, Frame * bodyAxis) * bone.rotation;
	}

	// Turns a bone about the way to its child (a roll).
	private static void Roll(Transform bone, Transform child, float deg)
	{
		if (bone == null || child == null || Mathf.Abs(deg) < 0.0001f) return;
		Vector3 axis = child.position - bone.position;
		if (axis.sqrMagnitude < 1e-10f) return;
		bone.rotation = Quaternion.AngleAxis(deg, axis.normalized) * bone.rotation;
	}

	// An arm raised forward, out to its side, bent at the elbow, the forearm rolled, the wrist bent (degrees).
	private void ArmTurns(Arm a, float forward, float outward, float bend, float roll, float wrist)
	{
		if (a == null) return;
		Turn(a.upper, Vector3.right, -forward);
		Turn(a.upper, Vector3.forward, a.left ? -outward : outward);
		Turn(a.lower, Vector3.right, -bend);
		Roll(a.lower, a.hand, a.left ? -roll : roll);
		Turn(a.hand, Vector3.right, -wrist);
	}

	// Curls a hand: amountAt(the time, a little later for each finger) of each joint's most.
	private void Curl(List<Knuckle> hand, Func<float, float> amountAt, float t, float wave)
	{
		Curl(hand, (x, f) => amountAt(x), t, wave);
	}

	private void Curl(List<Knuckle> hand, Func<float, int, int, float> amountAt, float t, float wave)
	{
		if (hand == null) return;
		foreach (Knuckle k in hand)
		{
			float a = Mathf.Clamp(amountAt(t - k.finger * wave, k.finger, k.joint), -0.2f, 1.3f);
			if (k.bone != null) k.bone.localRotation = k.bone.localRotation * Quaternion.AngleAxis(k.most * a, k.axis);
		}
	}

	private void Curl(List<Knuckle> hand, Func<float, int, float> amountAt, float t, float wave)
	{
		if (hand == null) return;
		foreach (Knuckle k in hand)
		{
			float a = Mathf.Clamp(amountAt(t - k.finger * wave, k.finger), -0.15f, 1f);
			if (k.bone != null) k.bone.localRotation = k.bone.localRotation * Quaternion.AngleAxis(k.most * a, k.axis);
		}
	}

	// `times` whole sines over the loop.
	private float Wave(float t, int times, float phase = 0)
	{
		return Mathf.Sin((times * t / loop + phase) * 6.2831855f);
	}

	// A window (a..b up, c..d down) at the loop's time.
	private float Bump(float t, float a, float b, float c, float d)
	{
		return Window(Mathf.Repeat(t, loop), a, b, c, d);
	}

	// A shake that starts at `from` (seconds in the loop) and dies away.
	private float Settle(float t, float from, float size, float period, float fade)
	{
		float since = Mathf.Repeat(t, loop) - from;
		if (since <= 0f) return 0f;
		float rise = 1f - Mathf.Exp(since / -0.06f);
		float die = Mathf.Exp(-since / fade);
		return Mathf.Sin(since * 6.2831855f / period) * (die * (rise * size));
	}

	private void MonsterMotion(float t)
	{
		switch (act)
		{
			case Act.Robot: RobotMoves(t); break;
			case Act.Rot: RotMoves(t); break;
			case Act.Crush: CrushMoves(t); break;
			case Act.Pickaxe: PickaxeMoves(t); break;
			case Act.Skewer: SkewerMoves(t); break;
			case Act.Auger: AugerMoves(t); break;
			case Act.Grapple: GrappleMoves(t); break;
			case Act.Brute: BruteMoves(t); break;
		}
	}

	private void MonsterFingers(float t)
	{
		switch (act)
		{
			case Act.Robot:
				Curl(knucklesL, x => 0.35f + Wave(x, 3, 0.1f) * 0.25f + Rev(x) * 0.3f, t - 0.28f, 0.05f);
				break;
			case Act.Crush:
				Curl(knucklesL, x => 0.3f + Wave(x, 2, 0.3f) * 0.25f + Heft(x) * 0.35f, t - 0.28f, 0.06f);
				break;
			case Act.Rot:
				Curl(knucklesL, x => 0.35f + Wave(x, 2) * 0.35f, t - 0.28f, 0.12f);
				Curl(knucklesR, x => 0.35f + Wave(x, 2, 0.45f) * 0.35f, t - 0.28f, 0.12f);
				break;
			case Act.Pickaxe:
				Curl(knucklesL, x => 0.3f + Wave(x, 2, 0.6f) * 0.2f + Inspect(x) * 0.35f, t - 0.28f, 0.06f);
				break;
			case Act.Skewer:
				Curl(knucklesR, x => 0.6f + Wave(x, 2, 0.2f) * 0.12f + Eye(x) * 0.3f, t - 0.28f, 0.07f);
				Curl(knucklesL, x => 0.6f + Wave(x, 2, 0.7f) * 0.12f + Flick(x) * 0.3f, t - 0.28f, 0.07f);
				break;
			case Act.Auger:
				// the free hand, then the drill's
				Curl(drillRight ? knucklesL : knucklesR, x => 0.35f + Wave(x, 2, 0.25f) * 0.18f + Bore(x) * 0.35f, t - 0.28f, 0.06f);
				Curl(drillRight ? knucklesR : knucklesL, x => HandOut(x) * (0.15f + Flex(x) * 0.75f + Wave(x, 3, 0.4f) * 0.1f), t - 0.28f, 0.09f);
				break;
			case Act.Grapple:
				Curl(knucklesL, x => 0.3f + Wave(x, 2, 0.35f) * 0.15f + SlingLift(x) * 0.25f + ClawOut(x) * 0.5f, t - 0.28f, 0.1f);
				break;
			case Act.Brute:
				Curl(knucklesR, x => (1f - GripLift(x)) * (0.25f + Wave(x, 2, 0.2f) * 0.1f) - GripLift(x) * 0.1f + GripShutting(x) * 1.05f, t - 0.28f, 0.03f);
				Curl(knucklesL, x => (1f - FistUp(x)) * (0.28f + Wave(x, 2, 0.6f) * 0.14f) + FistUp(x), t - 0.28f, 0.05f);
				break;
		}
	}

	// =================================================================== Robot (the saw arm)

	// The saw's two revs.
	private float Rev(float t)
	{
		return Bump(t, 1.6f, 1.95f, 2.25f, 2.8f) + Bump(t, 5.2f, 5.55f, 5.85f, 6.4f);
	}

	private void RobotMoves(float t)
	{
		float r(float lag) => Rev(t - lag);
		float sway(float lag) => Wave(t - lag, 1);
		float slow(float lag) => Wave(t - lag, 2, 0.15f);

		Turn(spine, Vector3.up, sway(0f) * 5f);
		Turn(spine, Vector3.right, slow(0f) * 2f + r(0f) * 5f);
		ArmTurns(armR, 22f + slow(0.06f) * 3f + r(0.06f) * 4f, 6f, 58f + slow(0.13f) * 4f - r(0.13f) * 14f, sway(0.13f) * 6f, 8f + r(0.2f) * 5f);
		ArmTurns(armL, 6f + sway(0.46f) * 3f, 3f, 14f + slow(0.53f) * 6f + r(0.13f) * 8f, 0f, slow(0.2f) * 6f);
	}

	// =================================================================== Crush (the hammer)

	private float Heft(float t)
	{
		return Bump(t, 3.6f, 4.55f, 4.8f, 5.25f);
	}

	private void CrushMoves(float t)
	{
		float heft(float lag) => Heft(t - lag);
		float swing(float lag) => Wave(t - lag, Mathf.Max(1, Mathf.RoundToInt(loop / 2.1f)));
		float after(float lag) => Settle(t - lag, 5.25f, 16f, 2.1f, 0.9f);
		float calm(float lag) => 1f - heft(lag);

		Turn(spine, Vector3.right, heft(0f) * -5f);
		Turn(spine, Vector3.up, swing(0.2f) * -2.5f * calm(0f));
		ArmTurns(armR, swing(0.06f) * 7f * calm(0.06f) + after(0.06f) + heft(0.06f) * 38f, 0f, swing(0.28f) * 3f * calm(0.13f) + after(0.13f) * 0.3f + heft(0.13f) * 40f, 0f, 0f);
		ArmTurns(armL, swing(0.36f) * -3f, 0f, swing(0.43f) * 4f + 6f + heft(0.13f) * 6f, 0f, swing(0.2f) * 4f);
	}

	// =================================================================== Rot

	private void RotMoves(float t)
	{
		float b = Wave(t, Mathf.Max(1, Mathf.RoundToInt(loop / breath)));
		Turn(shoulderL, Vector3.forward, b * 3f);
		Turn(shoulderR, Vector3.forward, b * -3f);
		ArmTurns(armL, 5f + Wave(t - 0.06f, 2) * 3f, 0f, 12f + Wave(t - 0.13f, 2) * 8f, 0f, Wave(t - 0.2f, 2) * 8f);
		ArmTurns(armR, 5f + Wave(t - 0.06f, 2, 0.5f) * 3f, 0f, 12f + Wave(t - 0.13f, 2, 0.5f) * 8f, 0f, Wave(t - 0.2f, 2, 0.5f) * 8f);
	}

	// =================================================================== Pickaxe

	// The pick held up and looked at.
	private float Inspect(float t)
	{
		return Bump(t, 1.2f, 2.3f, 4.6f, 5.6f);
	}

	private void PickaxeMoves(float t)
	{
		float look(float lag) => Inspect(t - lag);

		Turn(spine, Vector3.up, look(0f) * 6f + Wave(t, 2) * 1.5f);
		Turn(spine, Vector3.right, look(0f) * 4f);
		ArmTurns(armR, look(0.06f) * 30f, look(0.06f) * 12f, look(0.13f) * 48f, (Wave(t - 0.2f, 2, 0.1f) * 16f - 20f) * look(0.13f), look(0.2f) * 6f);
		ArmTurns(armL, look(0.31f) * 10f, 0f, look(0.38f) * 22f + Wave(t - 0.13f, 2, 0.4f) * 5f, 0f, 0f);
	}

	// =================================================================== Skewer (the blades)

	// The right blade held up to the eye.
	private float Eye(float t)
	{
		return Bump(t, 1f, 2f, 3.7f, 4.8f);
	}

	// The left blade flicked.
	private float Flick(float t)
	{
		return Bump(t, 5.65f, 6f, 6.05f, 6.55f);
	}

	private void SkewerMoves(float t)
	{
		float eye(float lag) => Eye(t - lag);
		float flick(float lag) => Flick(t - lag);
		float after(float lag) => Settle(t - lag, 6.1f, 11f, 0.5f, 0.35f);
		float rest(float lag) => 1f - eye(lag);

		float turnOver = Wave(t - 0.13f, 2, 0.15f);
		float b = Wave(t, Mathf.Max(1, Mathf.RoundToInt(loop / breath)));
		Turn(shoulderL, Vector3.forward, b * 1.5f);
		Turn(shoulderR, Vector3.forward, b * -1.5f);
		Turn(spine, Vector3.up, Wave(t, 1, 0.1f) * 3.5f + eye(0f) * 5f + flick(0f) * -3f);
		Turn(spine, Vector3.right, eye(0f) * 4f + Wave(t, 2, 0.3f) * 1.2f);
		ArmTurns(armR,
			eye(0.06f) * 32f + Wave(t - 0.06f, 2) * 3f * rest(0.06f),
			eye(0.06f) * -16f,
			eye(0.13f) * 92f + Wave(t - 0.13f, 2) * 4f * rest(0.13f),
			(turnOver * 26f - 28f) * eye(0.13f),
			eye(0.2f) * 8f + Wave(t - 0.2f, 3, 0.4f) * 5f * eye(0.2f));
		ArmTurns(armL,
			Wave(t - 0.06f, 2, 0.5f) * 3f,
			flick(0.06f) * 20f + after(0.06f) * 0.6f,
			flick(0.13f) * 12f + Wave(t - 0.13f, 2, 0.5f) * 4f,
			flick(0.13f) * 20f,
			0f);
		if (armL != null) Turn(armL.hand, Vector3.forward, -(flick(0.2f) * 32f + after(0.2f) * 1.5f));
	}

	// =================================================================== Auger (the drill)

	private float Bore(float t)
	{
		return Bump(t, 0.9f, 1.9f, 3.9f, 4.9f);
	}

	private float Jab(float t)
	{
		return Bump(t, 2.3f, 2.7f, 3.05f, 3.5f);
	}

	private float Revs(float t)
	{
		return Bump(t, 1.7f, 2.2f, 3.6f, 4.1f);
	}

	private float HandOut(float t)
	{
		return Bump(t, 5.75f, 6f, 7.75f, 7.95f);
	}

	private float HandUp(float t)
	{
		return Bump(t, 5.5f, 6.85f, 7.05f, 8.35f);
	}

	private float Flex(float t)
	{
		return Bump(t, 6.7f, 7f, 7.2f, 7.65f);
	}

	private void AugerMoves(float t)
	{
		float up(float lag) => Bore(t - lag);
		float push(float lag) => Jab(t - lag);
		float hand(float lag) => HandUp(t - lag);
		float rest(float lag) => Mathf.Clamp01(1f - up(lag) - hand(lag));

		Arm work = drillRight ? armR : armL;
		Arm free = drillRight ? armL : armR;
		float b = Wave(t, Mathf.Max(1, Mathf.RoundToInt(loop / breath)));
		Turn(shoulderL, Vector3.forward, b * 1.5f);
		Turn(shoulderR, Vector3.forward, b * -1.5f);
		float yaw = Wave(t, 1, 0.2f) * 3f + up(0f) * 6f + hand(0f) * 3f;
		Turn(spine, Vector3.up, drillRight ? yaw : -yaw);
		Turn(spine, Vector3.right, up(0f) * 3f + push(0f) * 4f + Wave(t, 2, 0.3f) * 1.2f);
		ArmTurns(work,
			up(0.06f) * 45f + push(0.06f) * 12f + hand(0.06f) * 30f + Wave(t - 0.06f, 2) * 3f * rest(0.06f),
			up(0.06f) * -8f - hand(0.06f) * 6f,
			up(0.13f) * 52f + push(0.13f) * -18f + hand(0.13f) * 95f + Wave(t - 0.13f, 2) * 4f * rest(0.13f),
			(Wave(t - 0.13f, 2, 0.15f) * 8f - 10f) * up(0.13f) + hand(0.13f) * -50f,
			up(0.2f) * 4f + hand(0.2f) * 10f);
		ArmTurns(free,
			Wave(t - 0.06f, 2, 0.5f) * 4f + up(0.36f) * 6f,
			2f,
			10f + Wave(t - 0.13f, 2, 0.5f) * 4f + up(0.43f) * 10f,
			0f,
			Wave(t - 0.2f, 2, 0.5f) * 4f);
		if (drillShown != null)
		{
			// the drill out (its trigger held) but from 5.4 to 8 s, and its motor's revs
			float at = Mathf.Repeat(t, loop);
			drillShown.showTrigger = (at >= 5.4f && at < 8f) ? 0f : 1f;
			drillShown.showRev = Revs(t);
		}
	}

	// =================================================================== Grapple (the hook)

	// A window twice over the loop: from each of the two slings' times (SlingFrom).
	private float Slings(float t, float a, float b, float c, float d)
	{
		float s = 0f;
		for (int i = 0; i < SlingFrom.Length; i++)
		{
			float from = SlingFrom[i];
			s += Bump(t, from + a, from + b, from + c, from + d);
		}
		return s;
	}

	private float SlingLift(float t)
	{
		return Slings(t, 0f, 0.55f, 1.9f, 2.6f);
	}

	private float HookAim(float t)
	{
		return Slings(t, 0f, 0.55f, 1.9f, 2.6f);
	}

	private float SlingCock(float t)
	{
		return Slings(t, 0.18f, 0.49f, 0.53f, 0.67f);
	}

	private float SlingFlick(float t)
	{
		return Slings(t, 0.53f, 0.61f, 0.67f, 1.05f);
	}

	private float SlingTug(float t)
	{
		return Slings(t, 1.27f, 1.37f, 1.47f, 1.89f);
	}

	private float ClawOut(float t)
	{
		return Bump(t, 3.2f, 4f, 4.6f, 5.4f);
	}

	// How far out the hook is (its reach's share): out fast, held, back in.
	private float HookOut(float t)
	{
		float at = Mathf.Repeat(t, loop);
		for (int i = 0; i < SlingFrom.Length; i++)
		{
			float x = at - SlingFrom[i] - 0.7f;
			if (x <= 0f || x >= 1.2f) continue;
			if (x < 0.22f)
			{
				float k = 1f - x / 0.22f;
				return (1f - k * k) * 0.22f;
			}
			float held = x - 0.22f;
			if (held < 0.48f) return 0.22f;
			float back = (held - 0.48f) * 2f;
			return (1f - back * back * (3f - 2f * back)) * 0.22f;
		}
		return 0f;
	}

	private void GrappleMoves(float t)
	{
		float lift(float lag) => SlingLift(t - lag);
		float cock(float lag) => SlingCock(t - lag);
		float flick(float lag) => SlingFlick(t - lag);
		float tug(float lag) => SlingTug(t - lag);
		float claw(float lag) => ClawOut(t - lag);
		float rest(float lag) => Mathf.Clamp01(1f - lift(lag));

		float b = Wave(t, Mathf.Max(1, Mathf.RoundToInt(loop / breath)));
		Turn(shoulderL, Vector3.forward, b * 1.5f);
		Turn(shoulderR, Vector3.forward, b * -1.5f);
		Turn(spine, Vector3.up, Wave(t, 1, 0.2f) * 3f + lift(0f) * 4f + claw(0f) * -5f);
		Turn(spine, Vector3.right, lift(0f) * 2f + cock(0f) * 2f + flick(0f) * -2.5f + tug(0f) * 3f + Wave(t, 2, 0.3f) * 1.2f);
		ArmTurns(armR,
			lift(0.06f) * 52f - cock(0.06f) * 5f + flick(0.06f) * 8f + tug(0.06f) * 5f + Wave(t - 0.06f, 2) * 3f * rest(0.06f),
			lift(0.06f) * 5f + rest(0.06f) * -15f,
			lift(0.13f) * 14f + cock(0.13f) * 22f - flick(0.13f) * 14f + tug(0.13f) * 18f + Wave(t - 0.13f, 2) * 4f * rest(0.13f),
			0f,
			lift(0.2f) * 4f + cock(0.2f) * -6f + flick(0.2f) * 8f);
		if (armR != null) Turn(armR.upper, Vector3.up, lift(0.06f) * -27f);
		ArmTurns(armL,
			Wave(t - 0.06f, 2, 0.5f) * 4f + claw(0.06f) * 24f,
			claw(0.06f) * -10f - 24f,
			12f + Wave(t - 0.13f, 2, 0.5f) * 4f + claw(0.13f) * 45f,
			claw(0.13f) * -10f,
			claw(0.2f) * 10f);
		if (hookShown != null) hookShown.showOut = HookOut(t);
	}

	// =================================================================== Brute (the grab and the fist)

	private float GripLift(float t)
	{
		return Bump(t, 0.5f, 1.7f, 4.8f, 6f);
	}

	private float GripShutting(float t)
	{
		return Bump(t, 1.9f, 3.7f, 4.7f, 5.5f) * 0.72f + GripGone(t) * 0.28f;
	}

	private float GripGone(float t)
	{
		return Bump(t, 3.7f, 3.83f, 4.7f, 5.5f);
	}

	private float GripStrain(float t)
	{
		return Bump(t, 2.4f, 3.45f, 3.7f, 3.82f);
	}

	private float FistUp(float t)
	{
		return Bump(t, 6.4f, 7f, 7.9f, 8.8f);
	}

	private float FistBack(float t)
	{
		return Bump(t, 6.7f, 7.25f, 7.33f, 7.51f);
	}

	private float FistOut(float t)
	{
		return Bump(t, 7.35f, 7.53f, 7.65f, 8.45f);
	}

	private void BruteMoves(float t)
	{
		float grip(float lag) => GripLift(t - lag);
		float goes(float lag) => Bump(t - lag, 3.7f, 3.82f, 3.86f, 4.4f);
		float up(float lag) => FistUp(t - lag);
		float back(float lag) => FistBack(t - lag);
		float fist(float lag) => FistOut(t - lag);

		// the strain of the grip: a fast shake (9 a second)
		float shake = GripStrain(t) * Mathf.Sin(t * 56.548668f);
		float b = Wave(t, Mathf.Max(1, Mathf.RoundToInt(loop / breath)));
		Turn(shoulderL, Vector3.forward, b * 2f);
		Turn(shoulderR, Vector3.forward, b * -2f);
		Turn(spine, Vector3.up, Wave(t, 1, 0.2f) * 2.5f + grip(0f) * -5f - back(0f) * 6f + fist(0f) * 9f);
		Turn(spine, Vector3.right, grip(0f) * 3f + GripStrain(t) * 2.5f - goes(0f) * 3f - back(0f) * 2f + fist(0f) * 5f + Wave(t, 2, 0.3f) * 1.2f);
		ArmTurns(armR,
			grip(0.06f) * 44f + goes(0.06f) * 4f + Wave(t - 0.06f, 2) * 3f * (1f - grip(0.06f)),
			(1f - grip(0.06f)) * -12f + grip(0.06f) * -10f,
			grip(0.13f) * 34f + goes(0.13f) * 6f + (Wave(t - 0.13f, 2) * 4f + 9f) * (1f - grip(0.13f)),
			shake * 1.5f - grip(0.13f) * 20f,
			shake * 1.2f + grip(0.2f) * 8f);
		ArmTurns(armL,
			up(0.06f) * 14f - back(0.06f) * 20f + fist(0.06f) * 48f + Wave(t - 0.06f, 2, 0.5f) * 3f * (1f - up(0.06f)),
			(1f - up(0.06f)) * -12f - up(0.06f) * 4f,
			up(0.13f) * 58f + back(0.13f) * 12f + fist(0.13f) * -54f + (Wave(t - 0.13f, 2, 0.5f) * 4f + 9f) * (1f - up(0.13f)),
			0f,
			up(0.2f) * 4f);
	}

	// =================================================================== the look

	// A point along a blade (f of the way from its root to its tip).
	private static Vector3 BladeAt(Transform root, Transform tip, float f)
	{
		if (tip != null) return Vector3.Lerp(root.position, tip.position, f);
		return root.position;
	}

	// Each monster looks at its own tool as it uses it.
	private void MonsterLook(float t)
	{
		switch (act)
		{
			case Act.Robot:
				if (sawNose != null) LookAt(sawNose.position, 0.25f + Rev(t) * 0.25f);
				break;
			case Act.Crush:
				if (armR != null) LookAt(armR.hand.position, Heft(t) * 0.45f);
				break;
			case Act.Pickaxe:
				if (armR != null) LookAt(armR.hand.position, Inspect(t) * 0.7f);
				break;
			case Act.Skewer:
				if (bladeR != null) LookAt(BladeAt(bladeR, bladeTipR, 0.45f), Eye(t) * 0.85f);
				if (bladeL != null) LookAt(BladeAt(bladeL, bladeTipL, 0.45f), Bump(t, 5.4f, 5.8f, 6.4f, 7f) * 0.35f);
				break;
			case Act.Auger:
			{
				if (drillRoot != null) LookAt(BladeAt(drillRoot, drillTip, 0.6f), Bore(t) * 0.85f);
				Arm work = drillRight ? armR : armL;
				if (work != null) LookAt(work.hand.position, HandUp(t) * 0.75f);
				break;
			}
			case Act.Grapple:
				if (hookShown != null && hookShown.Point != null && hookShown.Point.position != Vector3.zero)
				{
					// the hook's point while it's out, else its tip on the arm
					Transform at = (hookShown.showOut > 0.01f || hookTip == null) ? hookShown.Point : hookTip;
					LookAt(at.position, HookAim(t) * 0.85f);
				}
				if (armL != null) LookAt(armL.hand.position, ClawOut(t) * 0.6f);
				break;
			case Act.Brute:
				if (armR != null) LookAt(armR.hand.position, GripLift(t) * 0.7f);
				break;
		}
	}
}
