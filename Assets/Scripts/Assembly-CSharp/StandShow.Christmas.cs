// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build: StandShow, part (Christmas). See StandShow.cs for the overview.
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class StandShow
{
	// ------------------------------------------------------------------ the Christmas props

	// The hat's renderer (the Snowman's top hat), and the Elf's candy cane: seated in the left hand, its grip,
	// its rest pose, and which way along the hand it points (caneOwn: the grip's forward, in the hand's own frame).
	private void ChristmasProps(Func<string, Transform> find)
	{
		hatSkin = hat != null ? hat.GetComponentInChildren<Renderer>() : null;
		cane = find("Cos_ElfCandyCane");
		if (cane == null) return;
		SeatInLeft(cane, ToyKind.CandyCane, HoldShape.ByKind);
		caneGrip = cane.Find("Grip");
		caneRestPos = cane.localPosition;
		caneRestRot = cane.localRotation;
		caneSkin = cane.GetComponentInChildren<Renderer>();
		if (armL == null) return;
		Transform grip = caneGrip != null ? caneGrip : cane;
		caneOwn = armL.hand.InverseTransformDirection(grip.forward).normalized;
	}

	private void RestChristmasProps()
	{
		if (cane == null) return;
		cane.localPosition = caneRestPos;
		cane.localRotation = caneRestRot;
	}

	// The mouth open (w 0-1) on every skin with a "MouthOpen" blend shape (found once).
	private void OpenMouth(float w)
	{
		if (mouths == null)
		{
			mouths = new List<ValueTuple<SkinnedMeshRenderer, int>>();
			SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
			for (int i = 0; i < skins.Length; i++)
			{
				SkinnedMeshRenderer s = skins[i];
				if (s.sharedMesh == null) continue;
				int shape = s.sharedMesh.GetBlendShapeIndex("MouthOpen");
				if (shape >= 0) mouths.Add(new ValueTuple<SkinnedMeshRenderer, int>(s, shape));
			}
		}
		w = Mathf.Clamp01(w);
		float weight = w * 100f;
		foreach (ValueTuple<SkinnedMeshRenderer, int> m in mouths)
		{
			if (m.Item1 == null) continue;
			if (Mathf.Abs(m.Item1.GetBlendShapeWeight(m.Item2) - weight) > 0.01f)
				m.Item1.SetBlendShapeWeight(m.Item2, weight);
		}
	}

	// No Animator: the whole body lifted by e[4] (a hop up or a sink down), along the stand's up.
	private void LiftBody(float[] e)
	{
		if (animator != null) return;
		if (Mathf.Abs(e[4]) <= 1e-05f) return;
		Transform t = transform;
		t.position = t.position + Frame * Vector3.up * e[4];
	}

	// Relax, with the hand kept on the chest.
	private ArmKey AtEase(Arm a, float wide = 0, float ahead = 0)
	{
		ArmKey k = Relax(a, wide, ahead);
		k.chest = 1f;
		return k;
	}

	// A hand thrown out to the side, palm up (up: how much higher).
	private ArmKey Flourish(Arm a, float up = 0)
	{
		float s = a != null && a.left ? -1f : 1f;
		return Hand(a, new Vector3(s * 0.66f, up + 0.38f, 0.36f), new Vector3(s * 0.5f, -1f, -0.4f), new Vector3(s * 0.72f, 0.22f, 0.66f), new Vector3(s * -0.15f, 1f, 0.2f), 1f, 1f, 0f);
	}

	// ------------------------------------------------------------------ the Snowman

	// The Snowman: shuffles, takes its hat off by the brim, sweeps it round and down in a bow, tosses it
	// (a turn back over), catches it and flourishes (the hat goes with the right hand: GripHat / CarryHat).
	private void Snowman()
	{
		Vector3 inward = new Vector3(-0.8209446f, 0.020023039f, -0.57065666f);
		soften = 0.035f;
		Loop(7.6f, 2);
		// the right hand on the brim
		ArmKey brim = Touch(armR, new Vector3(0.16829364f, 1.168f, 0.17998461f), new Vector3(1f, -0.5f, 0.1f), inward, Vector3.down, 0f, 1f, 0.6f);
		// the hat in the right hand: the fingers in over the brim, turned over by `over` and round by `round`
		ArmKey Hat(Vector3 m, float over, float round)
		{
			Quaternion q = Quaternion.AngleAxis(round, Vector3.up) * Quaternion.AngleAxis(over, Vector3.right);
			return Hand(armR, m, new Vector3(1f, -0.7f, -0.45f), q * inward, q * Vector3.down, 1f, 0f, 0f);
		}

		Key k = K(0f);
		k.l = AtEase(armL, 0.03f);
		k.r = AtEase(armR, 0.03f);
		k.e[2] = 0.28f;
		k.e[3] = 0.28f;
		k.spine = new Vector3(0f, -3f, -2f);
		k.head = new Vector3(2f, -7f, -2f);
		k = K(0.6f);
		k.spine = new Vector3(1f, 3f, 2f);
		k.head = new Vector3(1f, 7f, 2f);
		k.e[4] = -0.01f;
		k = K(0.95f);
		k.r = AtEase(armR, 0.1f, 0.06f);
		k.e[3] = 0.1f;
		k = K(1.6f);
		k.r = brim;
		k.e[3] = 0.12f;
		k.spine = new Vector3(2f, 3f, 1f);
		k.head = new Vector3(5f, 3f, 0f);
		k.e[4] = -0.02f;
		k = K(1.74f);
		k.e[3] = 0.34f;
		// off, and round in a sweep down to the bow
		k = K(2f);
		k.r = Hat(new Vector3(0.43f, 1.36f, 0.36f), 20f, 4f);
		k.spine = new Vector3(-2f, 2f, 0f);
		k.head = new Vector3(3f, 4f, 0f);
		k.e[4] = 0.02f;
		k.l = AtEase(armL, 0.08f);
		k = K(2.25f);
		k.r = Hat(new Vector3(0.54f, 1.08f, 0.34f), 104f, 30f);
		k = K(2.62f);
		k.r = Hat(new Vector3(0.53f, 0.17f, 0.12f), 184f, 48f);
		k.spine = new Vector3(6f, 7f, 2f);
		k.head = new Vector3(11f, 15f, 3f);
		k.e[4] = -0.035f;
		k = K(2.95f);
		k.r = Hat(new Vector3(0.53f, 0.26f, 0.12f), 172f, 46f);
		k.spine = new Vector3(2f, 5f, 1f);
		k.head = new Vector3(7f, 14f, 3f);
		k.e[4] = 0f;
		k = K(3.35f);
		k.spine = new Vector3(1f, 1f, 0f);
		k.head = new Vector3(-2f, -8f, -3f);
		k = K(3.8f);
		k.r = Hat(new Vector3(0.55f, 0.05f, 0.05f), 198f, 48f);
		k.stop = true;
		k.spine = new Vector3(11f, 6f, 2f);
		k.head = new Vector3(6f, 0f, 0f);
		k.e[4] = -0.08f;
		k.l = AtEase(armL, 0.16f, -0.05f);
		// up and away: the toss
		k = K(4.14f);
		k.r = Hat(new Vector3(0.53f, 0.82f, 0.2f), 101f, 28f);
		k.stop = true;
		k.spine = new Vector3(-6f, -2f, 0f);
		k.head = new Vector3(-17f, 0f, 0f);
		k.e[3] = 0.02f;
		k.e[4] = 0.06f;
		k.l = AtEase(armL, 0.24f, 0.04f);
		Key k1 = K(4.52f);
		k1.r = Hand(armR, new Vector3(0.64f, 0.8f, 0.26f), new Vector3(1f, -0.8f, -0.2f), new Vector3(0.2f, 0.9f, 0.3f), new Vector3(-0.75f, 0.2f, -0.3f));
		k1.l = Flourish(armL, -0.24f);
		k1.spine = new Vector3(-4f, 0f, 0f);
		k1.head = new Vector3(-15f, 0f, 0f);
		k1.e[3] = 0.1f;
		k1.e[4] = 0.04f;
		// caught
		Key k2 = K(4.74f);
		k2.r = Hand(armR, new Vector3(0.67f, 0.58f, 0.32f), new Vector3(1f, -0.8f, -0.2f), new Vector3(0.45f, 0.65f, 0.55f), new Vector3(-0.6f, 0.6f, -0.1f));
		k2.spine = new Vector3(2f, 0f, 0f);
		k2.head = new Vector3(1f, 0f, 0f);
		k2.e[4] = -0.01f;
		// ta-da
		Key k3 = K(5.0099998f);
		k3.r = Flourish(armR, -0.14f);
		k3.l = Flourish(armL, -0.14f);
		k3.spine = new Vector3(11f, 0f, 0f);
		k3.head = new Vector3(8f, 0f, 0f);
		k3.e[4] = -0.12f;
		k3.e[2] = 0.12f;
		k3.e[3] = 0.12f;
		Key k4 = K(5.54f);
		k4.r = Flourish(armR, 0.08f);
		k4.l = Flourish(armL, 0.08f);
		k4.spine = new Vector3(-5f, 2f, 2f);
		k4.head = new Vector3(-6f, 3f, 4f);
		k4.e[2] = 0f;
		k4.e[3] = 0f;
		k4.e[4] = 0.035f;
		Key k5 = K(6.0899997f);
		k5.r = Flourish(armR, 0.05f);
		k5.l = Flourish(armL, 0.05f);
		k5.spine = new Vector3(-3f, -2f, -2f);
		k5.head = new Vector3(-4f, -5f, -3f);
		k5.e[4] = 0.015f;
		Key k6 = K(6.89f);
		k6.r = AtEase(armR, 0.03f);
		k6.l = AtEase(armL, 0.03f);
		k6.spine = new Vector3(1f, -2f, -1f);
		k6.head = new Vector3(3f, -4f, -1f);
		k6.e[4] = -0.015f;
		k6.e[2] = 0.28f;
		k6.e[3] = 0.28f;
		// the hat's flight: a turn back over, from leaving the hand to the catch
		Toss toss = new Toss();
		toss.from = 3.99f;
		toss.to = 4.74f;
		toss.turns = -1f;
		toss.apex = 1.7f;
		toss.round = Vector3.right;
		toss.after = new Key[] { k1, k2, k3, k4, k5, k6 };
		tosses.Add(toss);
		GripHat();
		PrepareTosses();
	}

	// Where the hat sits in the right hand (posed at 1.7, the hand on the brim), kept for CarryHat.
	private void GripHat()
	{
		hatGripped = false;
		if (hat == null || armR == null) return;
		Build();
		ready = true;
		PoseAt(1.7f);
		hatInHand = armR.hand.InverseTransformPoint(hat.position);
		hatInHandTurn = Quaternion.Inverse(armR.hand.rotation) * hat.rotation;
		hatGripped = true;
		Rest();
		ready = false;
	}

	// How the thrown thing turns over on its flight: the turn from leaving the hand (ra) to the catch (rb),
	// about its own axis, taken the short way unless that's a big turn against the toss's spin.
	private void Sweep(ref Toss x)
	{
		Quaternion d = x.rb * Quaternion.Inverse(x.ra);
		float angle;
		Vector3 axis;
		d.ToAngleAxis(out angle, out axis);
		if (angle > 180f) angle -= 360f;
		float sign = angle < 0f ? -1f : 1f;
		Vector3 along = axis * sign;
		float with = Vector3.Dot(along, restTurn * x.round);
		if (x.turns < 0f) with = -with;
		if (Mathf.Abs(angle) > 120f && with < 0f)
			angle -= angle < 0f ? -360f : 360f;
		x.sweep = angle;
		x.sweepAxis = axis;
	}

	// The thrown thing's turn u (0-1) of the way through its flight.
	private Quaternion Swept(Toss x, float u)
	{
		Vector3 round = Frame * x.round;
		Quaternion spin = Quaternion.AngleAxis(x.turns * 360f * u, round);
		// RECOVERY: unsure — the four-way product is vectorised in the build; read as spin * stand * sweep * ra.
		return spin * Stand.rotation * Quaternion.AngleAxis(x.sweep * u, x.sweepAxis) * x.ra;
	}

	// 0-1 eased: straight up to 0.68, then an ease out to 1.
	private static float Levels(float u)
	{
		if (u < 0.68f) return u * 1.1904762f;
		float k = (1f - u) / 0.32f;
		return k * (k * -0.19047618f) + 1f;
	}

	// The mouth open (most) as the hat leaves the hand and comes back, and a little after the catch.
	private void Gape(float t, float most)
	{
		if (!flying || tosses.Count == 0) return;
		Toss x = tosses[0];
		float w = Bump(t, x.from - 0.1f, x.from + 0.2f, x.to - 0.1f, x.to + 0.12f) * most
			+ most * 0.6f * Bump(t, x.to + 0.35f, x.to + 0.75f, x.to + 1.3f, x.to + 1.8f);
		OpenMouth(w);
	}

	// The hat in the right hand from the brim (1.7) until it's thrown; after the catch it settles with a tip.
	private void CarryHat(float t)
	{
		if (!hatGripped || hat == null) return;
		if (tosses.Count == 0) return;
		float u = Mathf.Repeat(t, loop);
		if (u > 1.7f && u < tosses[0].from + 0.2f)
		{
			hat.position = armR.hand.TransformPoint(hatInHand);
			hat.rotation = armR.hand.rotation * hatInHandTurn;
			return;
		}
		if (!flying) return;
		Toss x = tosses[0];
		Tip(Settle(u, x.to, 7f, 0.42f, 0.2f));
	}

	// ------------------------------------------------------------------ the Elf

	// How far (degrees) the cane has been twirled by t: four turns from 1.3, over 2.2 seconds.
	private float Twirled(float t)
	{
		return SpinOf(t, loop, 1.3f, 2.2f, 0.4f, 0.5f, 4f);
	}

	// 0-1: how much the cane's being twirled.
	private float Twirling(float t)
	{
		return Bump(t, 1.2f, 1.65f, 3.05f, 3.5f);
	}

	// A left-hand key holding the cane: the cane pointing along `up`, the fingers' side toward `finger`.
	private ArmKey CaneHand(Vector3 m, Vector3 up, Vector3 finger, Vector3 elbow, float chest = 0)
	{
		if (armL == null || cane == null) return Hand(armL, m, elbow, finger, Vector3.right, 1f, chest, 0f);
		Quaternion turn = Quaternion.LookRotation(up.normalized, finger.normalized) * Quaternion.Inverse(Quaternion.LookRotation(caneOwn, armL.fingerOwn));
		return Hand(armL, m, elbow, turn * armL.fingerOwn, turn * armL.palmOwn, 1f, chest, 0f);
	}

	// The Elf's bounce (w how much): eight bobs to the loop, swaying side to side every two.
	private void ElfBounce(float t, float w)
	{
		if (w <= 0.001f) return;
		float u = Mathf.Repeat(t, loop);
		float a = u * 16f / loop * Mathf.PI;
		float bob = 0.5f - Mathf.Cos(a + a) * 0.5f;
		float sway = Mathf.Sin(a);
		if (animator == null)
		{
			Transform tr = transform;
			tr.position = tr.position + Frame * (Vector3.up * (bob * 0.04f) + Vector3.right * (sway * 0.03f)) * w;
		}
		Turn(spine, Vector3.forward, w * -5f * sway);
		Turn(spine, Vector3.right, w * 2.5f * (1f - bob));
		Turn(neck, Vector3.forward, w * 4f * Mathf.Sin(a - 0.5f));
		Turn(shoulderL, Vector3.forward, w * -5f * sway);
		Turn(shoulderR, Vector3.forward, w * -5f * sway);
	}

	// The Elf: bounces along with its candy cane (left hand), twirls it, tosses it (two turns) and catches it,
	// with a flourish of the other hand.
	private void Elf()
	{
		Vector3 fwd = new Vector3(-0.08f, 0.05f, 1f);
		Vector3 low = new Vector3(-1f, -0.7f, -0.2f);
		// the cane's lean: out_ degrees outward from straight up
		static Vector3 Tilt(float out_)
		{
			float r = out_ * 0.017453292f;
			return new Vector3(-Mathf.Sin(r), Mathf.Cos(r), 0.04f);
		}
		// the cane held out in front at height y, leant by tilt
		ArmKey Cane(float y, float tilt, float z = 0.46f)
		{
			return CaneHand(new Vector3(-0.47f, y, z), Tilt(tilt), fwd, low);
		}

		Loop(8f, 4);
		soften = 0.03f;
		ArmKey held = CaneHand(new Vector3(-0.43f, 0.2f, 0.4f), Tilt(8f), new Vector3(-0.1f, 0f, 1f), low, 1f);
		ArmKey easeR = AtEase(armR, 0.08f, 0.05f);
		Key k = K(0f);
		k.r = easeR;
		k.l = held;
		k.e[0] = 1f;
		k.e[2] = 0.7f;
		k.e[3] = 0.3f;
		k.head = new Vector3(1f, -6f, 0f);
		k = K(0.8f);
		k.head = new Vector3(0f, 7f, 0f);
		k.r = AtEase(armR, 0.12f, 0.12f);
		k = K(1.45f);
		k.l = Cane(0.46f, 0f);
		k.e[0] = 0.55f;
		k.e[2] = 0.2f;
		k.spine = new Vector3(0f, -5f, 2f);
		k.head = new Vector3(3f, -17f, 0f);
		k.r = AtEase(armR, 0.2f, 0.02f);
		// the twirl (TwirlCane)
		k = K(2.4f);
		k.l = Cane(0.49f, 0f);
		k.spine = new Vector3(-1f, -3f, 3f);
		k.head = new Vector3(0f, -4f, 3f);
		k = K(3.15f);
		k.l = Cane(0.45f, 0f);
		k.e[0] = 0.3f;
		k.head = new Vector3(5f, -17f, 0f);
		// down, and the toss
		k = K(3.6f);
		k.l = Cane(0.13f, -24f, 0.44f);
		k.stop = true;
		k.e[0] = 0f;
		k.e[2] = 0.62f;
		k.spine = new Vector3(8f, -5f, -4f);
		k.head = new Vector3(8f, -14f, 0f);
		k.e[4] = -0.06f;
		k.r = AtEase(armR, 0.22f, -0.04f);
		k = K(3.86f);
		k.l = Cane(0.7f, 38f);
		k.stop = true;
		k.e[2] = -0.05f;
		k.spine = new Vector3(-5f, -3f, 2f);
		k.head = new Vector3(-17f, -14f, 0f);
		k.e[4] = 0.06f;
		k.r = AtEase(armR, 0.28f, 0.1f);
		Key k1 = K(4.28f);
		k1.l = Cane(0.56f, 4f);
		k1.r = Flourish(armR, -0.14f);
		k1.e[2] = 0f;
		k1.spine = new Vector3(-2f, -3f, 1f);
		k1.head = new Vector3(-8f, -14f, 0f);
		k1.e[4] = 0.02f;
		// caught
		Key k2 = K(4.44f);
		k2.l = Cane(0.5f, 0f);
		k2.e[2] = 0.4f;
		Key k3 = K(4.64f);
		k3.l = Cane(0.24f, -8f);
		k3.stop = true;
		k3.e[2] = 0.72f;
		k3.spine = new Vector3(7f, -3f, -3f);
		k3.head = new Vector3(9f, -11f, 0f);
		k3.e[4] = -0.07f;
		k3.r = Flourish(armR, -0.2f);
		// ta-da: the cane up and out
		ArmKey raised = CaneHand(new Vector3(-0.56f, 0.76f, 0.44f), new Vector3(-0.24f, 1f, -0.3f), new Vector3(-0.12f, 0.3f, 1f), new Vector3(-1f, -0.7f, -0.3f), 1f);
		Key k4 = K(5.12f);
		k4.l = raised;
		k4.r = Flourish(armR, 0f);
		k4.e[0] = 0.5f;
		k4.e[3] = 0f;
		k4.spine = new Vector3(-5f, 4f, 5f);
		k4.head = new Vector3(-7f, 0f, 0f);
		k4.e[4] = 0.07f;
		Key k5 = K(5.94f);
		k5.e[0] = 0.9f;
		k5.spine = new Vector3(-3f, 2f, 2f);
		k5.head = new Vector3(-5f, -4f, 0f);
		k5.e[4] = 0.02f;
		Key k6 = K(6.74f);
		k6.l = held;
		k6.r = easeR;
		k6.e[0] = 1f;
		k6.e[3] = 0.3f;
		k6.head = new Vector3(1f, 5f, 0f);
		k6.spine = Vector3.zero;
		k6.e[4] = 0f;
		// the cane's flight: two turns end over end
		Toss toss = new Toss();
		toss.from = 3.74f;
		toss.to = 4.44f;
		toss.turns = 2f;
		toss.round = Vector3.forward;
		toss.after = new Key[] { k1, k2, k3, k4, k5, k6 };
		tosses.Add(toss);
		PrepareTosses();
	}

	// The cane twirled in the left hand: slid out along the hand while it spins (Twirling), and turned about
	// its grip by Twirled.
	private void TwirlCane(float t)
	{
		if (cane == null || armL == null) return;
		float w = Bump(t, 1.2f, 1.65f, 3.05f, 3.5f);
		float slide = Mathf.SmoothStep(0f, 1f, (w - 0.45f) / 0.55f);
		if (slide > 0.001f)
			cane.position = cane.position + armL.hand.rotation * armL.fingerOwn * (slide * (armL.palmLen * 1.45f));
		float deg = Twirled(t);
		if (Mathf.Repeat(deg + 0.005f, 360f) < 0.01f) return;
		Transform pivot = caneGrip != null ? caneGrip : cane;
		cane.RotateAround(pivot.position, Frame * Vector3.forward, deg);
	}

	// The left wrist circling while it twirls the cane.
	private void TwirlWrist(Arm a, ref Vector3 point)
	{
		if (a != armL) return;
		float w = Twirling(poseTime);
		if (w <= 0.001f) return;
		float r = Twirled(poseTime) * 0.017453292f;
		point += Frame * new Vector3(Mathf.Sin(r), 1f - Mathf.Cos(r), 0f) * (w * 0.022f);
	}

	// ------------------------------------------------------------------ the Evil Santa

	// A laugh (w how much): the mouth open and the body shaking with it, thirty times a loop.
	private void Laugh(float t, float w)
	{
		float a = t * 188.49556f / loop;
		float shake = 0.5f - Mathf.Cos(a) * 0.5f;
		float nod = Mathf.Sin(a - 1.1f);
		OpenMouth((shake * 0.65f + 0.35f) * Mathf.Clamp01(w * 1.15f));
		if (w <= 0.001f) return;
		if (animator == null)
		{
			Transform tr = transform;
			tr.position = tr.position + w * 0.026f * shake * (Frame * Vector3.up);
		}
		Turn(spine, Vector3.right, w * 3.2f * shake);
		Turn(chest, Vector3.right, w * 2.2f * shake);
		Turn(neck, Vector3.right, w * -2.6f * nod);
		Turn(head, Vector3.right, w * -2.2f * nod);
		Turn(shoulderL, Vector3.forward, shake * (liftL * 8f * w));
		Turn(shoulderR, Vector3.forward, shake * (liftR * 8f * w));
	}

	// The Evil Santa: steeples its fingers, gathers them in, then claws at you laughing.
	private void EvilSanta()
	{
		// the fingertips together in front of the chest (down: how much lower)
		ArmKey Steeple(Arm a, float down = 0)
		{
			float s = a != null && a.left ? -1f : 1f;
			return Touch(a, new Vector3(s * 0.05f, 0.57f - down, 0.56f), new Vector3(s, -0.6f, -0.1f), new Vector3(s * -0.38f, 0.88f, 0.24f), new Vector3(s * -0.9f, -0.4f, 0f), 1f, 0f, 1f);
		}
		// the hands drawn in low, palms up
		ArmKey Gather(Arm a)
		{
			float s = a != null && a.left ? -1f : 1f;
			return Hand(a, new Vector3(s * 0.36f, 0.16f, 0.42f), new Vector3(s, -0.6f, -0.5f), new Vector3(s * -0.25f, 0.1f, 1f), new Vector3(s * -0.35f, 1f, 0f), 1f, 1f, 0f);
		}
		// the hands up and out like claws
		ArmKey Claw(Arm a, float up, float wide = 0)
		{
			float s = a != null && a.left ? -1f : 1f;
			return Hand(a, new Vector3((wide + 0.6f) * s, up + 0.62f, 0.36f), new Vector3(s * 0.7f, -1f, -0.2f), new Vector3(s * 0.22f, 0.9f, 0.36f), new Vector3(s * -0.75f, 0.1f, 0.2f), 1f, 1f, 0f);
		}
		void Pose(float t, ArmKey l, ArmKey r, Vector3 spine, Vector3 head, float lift, float laugh, float curl)
		{
			Key k = K(t);
			k.l = l;
			k.r = r;
			k.spine = spine;
			k.head = head;
			k.e[3] = curl;
			k.e[4] = lift;
			k.e[0] = laugh;
			k.e[2] = curl;
		}

		Loop(9f, 3);
		breathDepth = 1.4f;
		soften = 0.05f;
		Pose(0f, Steeple(armL), Steeple(armR), new Vector3(8f, -4f, 0f), new Vector3(-5f, -9f, -3f), -0.03f, 0f, 0.14f);
		Pose(1.1f, Steeple(armL), Steeple(armR), new Vector3(9f, 4f, 0f), new Vector3(-5f, 9f, 3f), -0.035f, 0f, 0.14f);
		Pose(1.75f, Steeple(armL, 0.01f), Steeple(armR, 0.01f), new Vector3(12f, 1f, 0f), new Vector3(-6f, 2f, 0f), -0.045f, 0.3f, 0.16f);
		Pose(2.3f, Steeple(armL, 0.02f), Steeple(armR, 0.02f), new Vector3(13f, 0f, 0f), new Vector3(-6f, -2f, 0f), -0.05f, 0.4f, 0.16f);
		Pose(2.8f, Gather(armL), Gather(armR), new Vector3(18f, 0f, 0f), new Vector3(-3f, 0f, 0f), -0.09f, 0.05f, 0.5f);
		Pose(3.2f, Claw(armL, 0.13f), Claw(armR, 0.13f), new Vector3(-6f, 0f, 0f), new Vector3(-13f, 0f, 0f), 0.05f, 0.9f, 0.4f);
		Pose(3.8f, Claw(armL, 0f, 0.02f), Claw(armR, 0.05f, 0.02f), new Vector3(8f, -6f, 4f), new Vector3(-12f, -8f, 5f), -0.015f, 1f, 0.34f);
		Pose(4.4f, Claw(armL, 0.13f, 0.03f), Claw(armR, 0.12f, 0.03f), new Vector3(-5f, 0f, 0f), new Vector3(-14f, 0f, 0f), 0.045f, 0.85f, 0.46f);
		Pose(5f, Claw(armL, 0.05f, 0.02f), Claw(armR, 0f, 0.02f), new Vector3(9f, 6f, -4f), new Vector3(-12f, 8f, -5f), -0.02f, 1f, 0.34f);
		Pose(5.6f, Claw(armL, 0.1f), Claw(armR, 0.1f), new Vector3(-3f, 1f, 0f), new Vector3(-12f, -2f, 0f), 0.035f, 0.8f, 0.42f);
		Pose(6.4f, Gather(armL), Gather(armR), new Vector3(9f, 0f, 0f), new Vector3(-8f, 0f, 0f), -0.035f, 0.5f, 0.45f);
		Pose(7.1f, Steeple(armL, 0.03f), Steeple(armR, 0.03f), new Vector3(14f, 3f, 0f), new Vector3(-8f, 3f, 2f), -0.05f, 0.25f, 0.16f);
		Pose(8f, Steeple(armL), Steeple(armR), new Vector3(9f, -1f, 0f), new Vector3(-5f, -3f, 0f), -0.035f, 0f, 0.14f);
	}
}
