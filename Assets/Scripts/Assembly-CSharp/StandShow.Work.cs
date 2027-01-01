// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build: StandShow, part (Work). See StandShow.cs for the overview.
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class StandShow
{
	// =================================================================== Construction props

	private void WorkProps(Func<string, Transform> find)
	{
		GoggleProps(find);
		HammerProps(find);
		RollProps(find);
	}

	private void HammerProps(Func<string, Transform> find)
	{
		hammer = act == Act.Construction ? find("Cos_Hammer") : null;
		if (hammer != null && armL != null)
		{
			SeatInLeft(hammer, ToyKind.CandyCane, HoldShape.Hammer);
			hammerShaftOwn = armL.hand.InverseTransformDirection(hammer.up).normalized;
			hammerFaceOwn = armL.hand.InverseTransformDirection(hammer.forward).normalized;
		}
		else
		{
			hammer = null;
		}
	}

	// The left hand placed so the hammer's shaft and face point along `shaft` and `face` (stand space).
	private ArmKey HammerHand(Vector3 m, Vector3 shaft, Vector3 face, Vector3 elbow)
	{
		if (armL == null || hammer == null) return OnHip(armL);
		Quaternion grip = Quaternion.LookRotation(shaft.normalized, face.normalized)
			* Quaternion.Inverse(Quaternion.LookRotation(hammerShaftOwn, hammerFaceOwn));
		return Hand(armL, m, elbow, grip * armL.fingerOwn, grip * armL.palmOwn, 1f, 0f, 0f);
	}

	// The hammer rested on the shoulder; `lift` tips it up a little.
	private ArmKey Shouldered(float lift = 0)
	{
		Quaternion q = Quaternion.AngleAxis(lift * -8f, Vector3.right);
		return HammerHand(HammerAt + HammerShift * lift, q * HammerShaft, q * HammerFace, HammerElbow);
	}

	private void GoggleProps(Func<string, Transform> find)
	{
		goggles = act == Act.Construction ? find("Cos_SafetyGoggles") : null;
		if (goggles == null) return;
		gogglesRestPos = goggles.localPosition;
		gogglesRestRot = goggles.localRotation;
		Transform parent = goggles.parent;
		gogglePivotOwn = parent.InverseTransformPoint(FromStand(Body(GogglePivot)));
		goggleAxisOwn = parent.InverseTransformDirection(Frame * Vector3.right);
		goggleAheadOwn = parent.InverseTransformDirection(Frame * Vector3.forward);
	}

	private void RestWorkProps()
	{
		if (goggles != null)
		{
			goggles.localPosition = gogglesRestPos;
			goggles.localRotation = gogglesRestRot;
		}
		RestRoll();
	}

	// How far the goggles stand off the face while being lifted (u = 0 on the eyes, 1 up on the forehead).
	private static float GoggleOut(float u)
	{
		return Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI) * 0.09f + Smooth(u) * -0.03f;
	}

	private static Quaternion GoggleTurnAt(float u)
	{
		return Quaternion.AngleAxis(u * -40f, Vector3.right);
	}

	// Where a point of the goggles at `rest` (stand space) sits at lift `u`.
	private static Vector3 GoggleAt(Vector3 rest, float u)
	{
		return GogglePivot + GoggleTurnAt(u) * (rest - GogglePivot) + Vector3.forward * GoggleOut(u);
	}

	private void MoveGoggles(float u)
	{
		if (goggles == null || Mathf.Abs(u) < 0.0001f) return;
		Transform parent = goggles.parent;
		goggles.RotateAround(parent.TransformPoint(gogglePivotOwn), parent.TransformDirection(goggleAxisOwn), u * -40f);
		goggles.position = goggles.position + parent.TransformDirection(goggleAheadOwn) * GoggleOut(u);
	}

	// The right hand pinching the goggles' rim at lift `u`.
	private ArmKey Goggled(float u, float pads = 0.7f)
	{
		Quaternion q = GoggleTurnAt(u);
		return Touch(armR, GoggleAt(GoggleGrip, u), new Vector3(1f, -0.45f, -0.35f), q * GripFinger, q * GripPalm, 0f, 1f, pads);
	}

	// The right hand's back wiping across the brow.
	private ArmKey Wipe(float x, float y = 0.985f)
	{
		return Hand(armR, new Vector3(x, y, x * -1.6f * x + 0.335f), new Vector3(0.55f, -0.55f, 0.65f),
			new Vector3(-1f, 0.1f, 0.08f), new Vector3(0.05f, 0.3f, 1f), 1f, 0f, 1f);
	}

	private ArmKey OnHip(Arm a)
	{
		float s = a == null ? 1f : (a.left ? -1f : 1f);
		return Touch(a, new Vector3(0.3f * s, 0.17f, -0.05f), new Vector3(s, 0.05f, -0.4f),
			new Vector3(-0.1f * s, -0.4f, -0.9f), new Vector3(-s, 0f, -0.1f), 0f, 0f, 0.45f);
	}

	// `k` with its hand turned part way (s) from `from`'s hand turn to `to`'s.
	private static ArmKey Turned(ArmKey k, ArmKey from, ArmKey to, float s)
	{
		Quaternion q = Quaternion.Slerp(Quaternion.LookRotation(from.finger, from.palm), Quaternion.LookRotation(to.finger, to.palm), s);
		k.finger = q * Vector3.forward;
		k.palm = q * Vector3.up;
		return k;
	}

	// =================================================================== Construction

	// Hammer on the shoulder; the right hand lifts the safety goggles, wipes the brow, puts them back.
	private void Construction()
	{
		Loop(9f, 3);
		soften = 0.035f;
		ArmKey hold = hammer != null ? Shouldered(0f) : OnHip(armL);
		ArmKey restR = Relax(armR, 0.03f);
		ArmKey restR2 = Relax(armR, 0.07f, 0.05f);
		ArmKey g0 = Goggled(0f, 0.7f);
		ArmKey g1 = Goggled(1f, 0.7f);
		ArmKey wipe0 = Wipe(-0.16f);
		Vector3 fwd = Vector3.forward;
		Vector3 up = Vector3.up;
		Key k;

		k = K(0f);
		k.l = hold;
		k.r = restR;
		k.r.chest = 1f;
		k.spine = new Vector3(0f, -2f, 0f);
		k.head = new Vector3(2f, -7f, -1f);

		k = K(0.7f);
		k.spine = new Vector3(0f, 2f, 0f);
		k.head = new Vector3(0f, 8f, 1f);

		k = K(0.95f);
		k.r = restR2;
		k.r.chest = 1f;
		k.head = new Vector3(-1f, 4f, 0f);

		k = K(1.4f);
		k.r = Turned(Hand(armR, new Vector3(0.37f, 0.6f, 0.17f), new Vector3(1f, -0.55f, -0.35f), fwd, up, 1f, 0f, 0f), restR2, g0, 0.7f);
		k.spine = new Vector3(-1f, 0f, 0f);

		k = K(1.75f);
		k.r = g0;
		k.head = new Vector3(-2f, 1f, 1f);

		k = K(1.88f);
		k.r = Goggled(0.03f, 0.7f);
		k.e[0] = 0.03f;

		k = K(2.08f);
		k.r = Goggled(0.32f, 0.7f);
		k.e[0] = 0.32f;
		k.head = new Vector3(-5f, 0f, 1f);

		k = K(2.3f);
		k.r = Goggled(0.72f, 0.7f);
		k.e[0] = 0.72f;
		k.head = new Vector3(-8f, 0f, 0f);
		k.e[4] = 0.01f;

		k = K(2.5f);
		k.r = g1;
		k.e[0] = 1f;
		k.head = new Vector3(-6f, 0f, 0f);

		k = K(2.68f);
		k.r = Goggled(1f, 0.5f);

		k = K(2.98f);
		k.r = Turned(Hand(armR, new Vector3(0.06f, 1.04f, 0.48f), new Vector3(0.6f, -0.5f, 0.6f), fwd, up, 1f, 0f, 1f), g1, wipe0, 0.65f);
		k.head = new Vector3(4f, 3f, 0f);
		k.e[4] = 0f;

		k = K(3.25f);
		k.r = wipe0;
		k.spine = new Vector3(3f, 1f, 0f);
		k.head = new Vector3(11f, 7f, 2f);

		k = K(3.75f);
		k.r = Wipe(-0.03f);
		k.head = new Vector3(13f, 2f, 0f);

		k = K(4.25f);
		k.r = Wipe(0.1f);
		k.head = new Vector3(12f, -4f, -2f);

		k = K(4.72f);
		k.r = Wipe(0.21f, 0.95f);
		k.head = new Vector3(8f, -6f, -2f);

		k = K(5.08f);
		k.r = Turned(Hand(armR, new Vector3(0.44f, 0.42f, 0.3f), new Vector3(1f, -0.7f, -0.3f), fwd, up, 1f, 0f, 0f), wipe0, g1, 0.45f);
		k.spine = new Vector3(4f, 0f, 0f);
		k.head = new Vector3(5f, -2f, 0f);
		k.e[4] = -0.012f;

		k = K(5.42f);
		k.r = Turned(Hand(armR, new Vector3(0.4f, 0.72f, 0.2f), new Vector3(1f, -0.55f, -0.35f), fwd, up, 1f, 0f, 0f), wipe0, g1, 0.85f);
		k.head = Vector3.zero;
		k.spine = Vector3.zero;
		k.e[4] = 0f;

		k = K(5.7f);
		k.r = g1;
		k.head = new Vector3(-3f, 0f, 0f);

		k = K(5.88f);
		k.r = Goggled(0.82f, 0.7f);
		k.e[0] = 0.82f;

		k = K(6.1f);
		k.r = Goggled(0.4f, 0.7f);
		k.e[0] = 0.4f;
		k.head = Vector3.zero;

		k = K(6.3f);
		k.r = g0;
		k.e[0] = 0f;
		k.head = new Vector3(4f, 0f, 0f);

		k = K(6.4f);
		k.r = Goggled(-0.04f, 0.7f);
		k.e[0] = -0.04f;
		k.stop = true;
		k.head = new Vector3(6f, 0f, 1f);
		k.e[4] = -0.008f;

		k = K(6.58f);
		k.r = g0;
		k.e[0] = 0f;
		k.head = new Vector3(1f, 0f, 0f);
		k.e[4] = 0f;

		k = K(6.78f);
		k.r = Goggled(0.01f, 0.7f);
		k.e[0] = 0.01f;

		k = K(6.9f);
		k.r = Goggled(0f, 0.5f);
		k.e[0] = 0f;

		k = K(7.35f);
		k.r = Turned(Hand(armR, new Vector3(0.42f, 0.46f, 0.26f), new Vector3(1f, -0.65f, -0.3f), fwd, up, 1f, 0f, 0f), g0, restR, 0.55f);
		k.head = new Vector3(6f, 2f, 1f);

		k = K(7.75f);
		k.l = Shouldered(1f);
		k.spine = new Vector3(-1f, 1f, 0f);
		k.head = new Vector3(-2f, 1f, 0f);

		k = K(8.1f);
		k.l = hold;
		k.r = restR;
		k.r.chest = 1f;
		k.spine = new Vector3(0f, -1f, 0f);
		k.head = new Vector3(1f, -3f, 0f);

		k = K(8.6f);
		k.spine = new Vector3(0f, -2f, 0f);
		k.head = new Vector3(2f, -6f, -1f);
	}

	// The puff of relief after the wipe.
	private void Phew(float t)
	{
		OpenMouth(Bump(t, 4.8f, 5.05f, 5.2f, 5.6f) * 0.35f);
	}

	private void WorkFingers(float t)
	{
		// Right hand: loose, opening to take the goggles, pinching them, cupped for the wipe, splayed after.
		Curl(knucklesR, (float x, int f, int j) =>
		{
			float c = Of(Loose, f, j) + Mathf.Sin((x * 5f / loop + 0.3f) * 6.2831855f) * 0.03f;
			c = Mathf.Lerp(c, Of(Open, f, j), Bump(x, 1.25f, 1.5f, 1.62f, 1.75f) + Bump(x, 2.55f, 2.68f, 2.75f, 2.95f)
				+ Bump(x, 5.3f, 5.5f, 5.55f, 5.7f) + Bump(x, 6.85f, 6.92f, 6.96f, 7.08f));
			c = Mathf.Lerp(c, Of(Pinch, f, j), Bump(x, 1.66f, 1.82f, 2.55f, 2.7f) + Bump(x, 5.6f, 5.75f, 6.86f, 6.98f));
			c = Mathf.Lerp(c, Of(Cup, f, j), Bump(x, 2.88f, 3.15f, 4.65f, 4.95f));
			c = Mathf.Lerp(c, Of(Splay, f, j), Bump(x, 4.88f, 4.98f, 5.02f, 5.3f));
			if (f == 0) c += Bump(x, 6.32f, 6.4f, 6.42f, 6.52f) * 0.1f;
			return c;
		}, t, 0.03f);
		// Left hand: clenched on the hammer (or on the hip, two fingers tapping).
		Curl(knucklesL, (float x, int f, int j) =>
		{
			float tap = 0f;
			if (f == 0)
				tap = Bump(x, 0.3f, 0.38f, 0.38f, 0.5f) + Bump(x, 0.62f, 0.7f, 0.7f, 0.82f)
					+ Bump(x, 7.9f, 7.98f, 7.98f, 8.1f) + Bump(x, 8.22f, 8.3f, 8.3f, 8.42f);
			else if (f == 1)
				tap = Bump(x, 0.42f, 0.5f, 0.5f, 0.62f) + Bump(x, 0.74f, 0.82f, 0.82f, 0.94f)
					+ Bump(x, 8.02f, 8.1f, 8.1f, 8.22f) + Bump(x, 8.34f, 8.42f, 8.42f, 8.54f);
			if (hammer != null) return Of(Clench, f, j) + Mathf.Sin((x * 3f / loop + 0.2f) * 6.2831855f) * 0.02f;
			return Of(Hip, f, j) + Mathf.Sin((x * 3f / loop + 0.2f) * 6.2831855f) * 0.02f + (j == 0 ? 1f : 0.6f) * (tap * -0.26f);
		}, t - 0.28f, 0.04f);
	}

	// =================================================================== Bandage props

	// Which axis of `size` is the biggest (rank 0), the middle (1) or the smallest (2).
	private static int AxisOf(Vector3 size, int rank)
	{
		int first = size.y > size.x ? 1 : 0;
		float firstV = size.y > size.x ? size.y : size.x;
		int big = size.z > firstV ? 2 : first;
		int rest = size.z > firstV ? first : 2;
		float restV = rest == 0 ? size.x : (rest == 2 ? size.z : size.y);
		int low = size.y > size.x ? 0 : 1;
		float lowV = size.y > size.x ? size.x : size.y;
		int mid = restV > lowV ? rest : low;
		int small = restV > lowV ? low : rest;
		return rank == 0 ? big : (rank == 1 ? mid : small);
	}

	private static Vector3 Unit(int i)
	{
		return i == 0 ? Vector3.right : (i == 1 ? Vector3.up : Vector3.forward);
	}

	private void RollProps(Func<string, Transform> find)
	{
		roll = act == Act.Bandage ? find("StandRoll") : null;
		rollSeenSet = false;
		if (roll == null) return;
		rollRestPos = roll.localPosition;
		rollRestRot = roll.localRotation;
		MeshFilter mf = roll.GetComponent<MeshFilter>();
		Vector3 size = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.size : Vector3.one;
		rollAxisOwn = Unit(AxisOf(size, 0));
		int side = AxisOf(size, 1);
		rollSideOwn = Unit(side);
		rollRound = roll.TransformVector(rollSideOwn * (size[side] * 0.5f)).magnitude;
		rollStrip = roll.Find("Strip");
		Transform tail = roll.Find("Tail");
		tailSkin = tail != null ? tail.GetComponent<Renderer>() : null;
		stripSkin = rollStrip != null ? rollStrip.GetComponent<Renderer>() : null;
		if (rollStrip == null) return;
		stripRestPos = rollStrip.localPosition;
		stripRestRot = rollStrip.localRotation;
		stripRestScale = rollStrip.localScale;
		MeshFilter sf = rollStrip.GetComponent<MeshFilter>();
		Bounds b = sf != null && sf.sharedMesh != null
			? sf.sharedMesh.bounds
			: new Bounds(new Vector3(0f, 0f, 0.05f), new Vector3(0.05f, 0.002f, 0.1f));
		size = b.size;
		stripAlongIndex = AxisOf(size, 0);
		float sign = b.center[stripAlongIndex] < 0f ? -1f : 1f;
		stripAlongOwn = sign * Unit(stripAlongIndex);
		stripAcrossOwn = Unit(AxisOf(size, 1));
		stripStartOwn = b.center - stripAlongOwn * b.extents[stripAlongIndex];
		stripWorldLen = rollStrip.TransformVector(Unit(stripAlongIndex) * size[stripAlongIndex]).magnitude;
	}

	private void RestRoll()
	{
		if (roll != null)
		{
			roll.localPosition = rollRestPos;
			roll.localRotation = rollRestRot;
		}
		if (rollStrip != null)
		{
			rollStrip.localPosition = stripRestPos;
			rollStrip.localRotation = stripRestRot;
			rollStrip.localScale = stripRestScale;
		}
		if (stripSkin != null) stripSkin.enabled = false;
		if (tailSkin != null) tailSkin.enabled = true;
	}

	// =================================================================== Bandage timing

	// The roll's angle round the forearm (radians): three turns between 1.15s and 6.15s, eased at both ends.
	private static float WrapTurn(float t)
	{
		static float S(float u) => u * u * u + u * -0.5f * u * u * u;
		float x = Mathf.Clamp(t - 1.15f, 0f, 5f);
		float d = x < 0.35f ? S(x / 0.35f) * 0.35f : (x > 4.65f ? 4.65f - S((5f - x) / 0.35f) * 0.35f : x - 0.175f);
		return d * (Mathf.PI * 6f) / 4.65f;
	}

	private static float WrapOn(float t)
	{
		return Window(t, 0.75f, 1.15f, 6.4f, 6.9f);
	}

	private static float PinchOn(float t)
	{
		return Window(t, 0.45f, 1.05f, 6.5f, 6.85f);
	}

	private static float PatOn(float t)
	{
		return Window(t, 6.6f, 6.9f, 7.4f, 7.75f);
	}

	// =================================================================== Bandage geometry

	// The left forearm being wrapped: its elbow, its direction, an up and an ahead square to it, its length.
	private bool Forearm(out Vector3 elbow, out Vector3 along, out Vector3 up, out Vector3 ahead, out float length)
	{
		elbow = Vector3.zero;
		along = Vector3.zero;
		up = Vector3.zero;
		ahead = Vector3.zero;
		length = 0f;
		if (armL == null) return false;
		elbow = armL.lower.position;
		Vector3 d = armL.hand.position - elbow;
		length = d.magnitude;
		if (length < 0.0001f) return false;
		along = d / length;
		up = Vector3.ProjectOnPlane(Frame * Vector3.up, along).normalized;
		ahead = Vector3.Cross(along, up);
		return true;
	}

	// Where the roll is at time t: round the forearm at the wrap angle, walking from wrist to elbow.
	private Vector3 RollTarget(float t, Vector3 elbow, Vector3 along, Vector3 up, Vector3 ahead, float length, out Vector3 rad)
	{
		float a = WrapTurn(t);
		rad = up * Mathf.Cos(a) + ahead * Mathf.Sin(a);
		float r = rollRound + 0.088f + 0.006f + Smooth((t - 1.15f) / 0.4f) * 0.022f + Smooth((t - 6.15f) / 0.3f) * 0.07f;
		return elbow + along * (Mathf.Lerp(0.84f, 0.42f, a / (Mathf.PI * 6f)) * length) + rad * r;
	}

	private static Vector3 WrapFinger(Vector3 along, Vector3 rad)
	{
		return (-along - rad * 0.5f).normalized;
	}

	// `want`, turned toward `from` until it is at most `most` degrees off it.
	private static Vector3 Limit(Vector3 want, Vector3 from, float most)
	{
		float angle = Vector3.Angle(want, from);
		if (angle <= most || angle > 179f) return want;
		return Vector3.Slerp(from, want, most / angle).normalized;
	}

	// Two-bone elbow for shoulder `s`, wrist `wrist`, bone lengths la and lb, bending toward `hint`.
	private static Vector3 ElbowFor(Vector3 s, Vector3 wrist, float la, float lb, Vector3 hint)
	{
		Vector3 d = wrist - s;
		float dist = d.magnitude;
		float reach = Mathf.Clamp(dist, Mathf.Abs(la - lb) + 0.0001f, (la + lb) * 0.985f);
		Vector3 dir = d.sqrMagnitude > 0f ? d.normalized : Vector3.forward;
		Vector3 bend = Vector3.ProjectOnPlane(hint, dir);
		bend = bend.sqrMagnitude > 0f ? bend.normalized : Vector3.Cross(dir, Vector3.up).normalized;
		float cos = Mathf.Clamp((la * la + reach * reach - lb * lb) / (2f * la * reach), -1f, 1f);
		return s + dir * (cos * la) + bend * (Mathf.Sqrt(1f - cos * cos) * la);
	}

	// The finger direction the right hand can manage holding the roll at `at` (p: its palm direction).
	private Vector3 WrapHand(Arm a, Vector3 at, Vector3 along, Vector3 rad, out Vector3 p)
	{
		Vector3 want = WrapFinger(along, rad);
		float la = Vector3.Distance(a.upper.position, a.lower.position);
		float lb = Vector3.Distance(a.lower.position, a.hand.position);
		Vector3 hint = Frame * WrapElbow;
		Vector3 finger = want;
		p = Vector3.ProjectOnPlane(Frame * WrapPalm, finger).normalized;
		for (int i = 0; i < 5; i++)
		{
			Vector3 wrist = at - finger * (a.palmLen * 1.2f) - p * (a.palmLen * 0.45f);
			Vector3 elbow = ElbowFor(a.upper.position, wrist, la, lb, hint);
			Vector3 fore = (wrist - elbow).normalized;
			finger = Vector3.Slerp(finger, Limit(want, fore, 60f), 0.7f).normalized;
			p = Vector3.ProjectOnPlane(Frame * WrapPalm, finger).normalized;
		}
		return finger;
	}

	// Moves the right wrist's aim point onto the wrap (and, after, onto the pats).
	private void WrapAim(Arm a, ref Vector3 point)
	{
		if (a != armR) return;
		float t = Mathf.Repeat(poseTime, loop);
		float wrap = WrapOn(t);
		float pat = PatOn(t);
		if (wrap <= 0.001f && pat <= 0.001f) return;
		if (!Forearm(out Vector3 elbow, out Vector3 along, out Vector3 up, out Vector3 ahead, out float length)) return;
		if (wrap > 0.001f)
		{
			Vector3 target = RollTarget(t, elbow, along, up, ahead, length, out Vector3 rad);
			Vector3 finger = WrapHand(a, target, along, rad, out Vector3 p);
			Vector3 wrist = target - finger * (a.palmLen * 1.2f) - p * (a.palmLen * 0.45f);
			point = Vector3.Lerp(point, wrist, wrap);
		}
		if (pat > 0.001f)
		{
			float b1 = Bump(t, 6.88f, 7.02f, 7.06f, 7.2f);
			float b2 = Bump(t, 7.22f, 7.37f, 7.41f, 7.6f);
			Vector3 pf = (Frame * PatFinger).normalized;
			float lift = (1f - b1 - b2) * 0.03f + 0.092f;
			Vector3 pos = elbow + along * (length * 0.42f) + up * lift;
			point = Vector3.Lerp(point, pos - pf * (a.palmLen * 1.9f), pat);
		}
	}

	// Turns the right hand onto the wrap, then seats and spins the roll in it and lays the strip.
	private void WrapRoll(float time)
	{
		if (roll == null || armR == null) return;
		float t = Mathf.Repeat(time, loop);
		bool ok = Forearm(out Vector3 elbow, out Vector3 along, out Vector3 up, out Vector3 ahead, out float length);
		float wrap = WrapOn(t);
		Vector3 axis = along;
		if (ok)
		{
			Vector3 finger0 = WrapFinger(along, up);
			Vector3 palm0 = Vector3.ProjectOnPlane(Frame * WrapPalm, finger0).normalized;
			axis = Vector3.Dot(along, Vector3.Cross(finger0, palm0)) < 0f ? -along : along;
			if (wrap > 0.001f)
			{
				RollTarget(t, elbow, along, up, ahead, length, out Vector3 rad);
				Vector3 fore = (armR.hand.position - armR.lower.position).normalized;
				Vector3 f = Limit(WrapFinger(along, rad), fore, 60f);
				Vector3 pl = Vector3.ProjectOnPlane(Frame * WrapPalm, f).normalized;
				// RECOVERY: unsure — the build multiplies these two with NEON shuffles; order read as turn * inverse(rest).
				Quaternion q = Quaternion.LookRotation(f, pl) * Quaternion.Inverse(Quaternion.LookRotation(armR.fingerOwn, armR.palmOwn));
				armR.hand.rotation = Quaternion.Slerp(armR.hand.rotation, q, wrap);
			}
		}
		Vector3 handFinger = armR.hand.rotation * armR.fingerOwn;
		Vector3 handPalm = armR.hand.rotation * armR.palmOwn;
		float pinch = PinchOn(t);
		Vector3 handPos = armR.hand.position;
		float palmLen = armR.palmLen;
		Vector3 spinAxis = Vector3.Cross(handFinger, handPalm).normalized;
		if (ok && pinch > 0.001f) spinAxis = Vector3.Slerp(spinAxis, axis, pinch).normalized;
		Vector3 side = Vector3.ProjectOnPlane(handPalm, spinAxis);
		if (side.sqrMagnitude < 1e-6f) side = Vector3.ProjectOnPlane(handFinger, spinAxis);
		Quaternion spin = Quaternion.AngleAxis(WrapTurn(t) * Mathf.Rad2Deg * 4f / -3f, spinAxis);
		roll.rotation = spin * Quaternion.LookRotation(spinAxis, side.normalized) * Quaternion.Inverse(Quaternion.LookRotation(rollAxisOwn, rollSideOwn));
		Vector3 at = handPos + handFinger * (palmLen * Mathf.Lerp(1.05f, 1.2f, pinch)) + handPalm * (palmLen * Mathf.Lerp(0.55f, 0.45f, pinch));
		roll.position = at;
		rollSeen = at;
		rollSeenSet = true;
		bool laying = ok && t >= 1.15f && t < 6.45f;
		if (stripSkin != null) stripSkin.enabled = laying;
		if (tailSkin != null) tailSkin.enabled = !laying;
		if (laying) LayStrip(t, at, elbow, along, length);
	}

	// Stretches the strip from the roll at `at` down onto the forearm's surface.
	private void LayStrip(float t, Vector3 at, Vector3 elbow, Vector3 along, float length)
	{
		if (rollStrip == null) return;
		float d = Mathf.Clamp(Vector3.Dot(at - elbow, along), 0f, length);
		Vector3 core = elbow + along * d;
		Vector3 off = Vector3.ProjectOnPlane(at - core, along);
		float away = off.magnitude;
		if (away < 0.0001f) return;
		Vector3 rad = off / away;
		Vector3 tangent = Vector3.Cross(along, rad);
		float a = Mathf.Acos(Mathf.Min(0.088f / away, 1f));
		Vector3 contact = core + (rad * Mathf.Cos(a) - tangent * Mathf.Sin(a)) * 0.088f;
		Vector3 toward = (contact - at).normalized;
		Vector3 from = at + toward * (rollRound * 0.5f);
		Vector3 end = Vector3.Lerp(from, contact, Smooth((t - 1.15f) * 4f));
		Vector3 span = from - end;
		float len = Mathf.Max(span.magnitude, 0.0001f);
		Vector3 dir = span / len;
		Vector3 flat = Vector3.ProjectOnPlane(along, dir);
		if (flat.sqrMagnitude < 1e-6f) flat = rad;
		rollStrip.rotation = Quaternion.LookRotation(dir, flat.normalized) * Quaternion.Inverse(Quaternion.LookRotation(stripAlongOwn, stripAcrossOwn));
		Vector3 scale = stripRestScale;
		scale[stripAlongIndex] = len * scale[stripAlongIndex] / Mathf.Max(stripWorldLen, 0.0001f);
		rollStrip.localScale = scale;
		rollStrip.position = end - rollStrip.TransformVector(stripStartOwn);
	}

	// The head follows the roll while wrapping.
	private void WrapLook(float time)
	{
		float t = Mathf.Repeat(time, loop);
		float w = WrapOn(t);
		if (rollSeenSet && w > 0.001f) LookAt(rollSeen, w * 0.3f);
	}

	// =================================================================== Bandage

	// The left arm held out to be wrapped.
	private ArmKey Bound(float lift = 0, float turn = 0)
	{
		return Hand(armL, new Vector3(0.07f, 0.425f + lift, 0.55f), new Vector3(-0.75f, -0.55f, 0.1f),
			new Vector3(0.86f, 0.1f, 0.5f), new Vector3(0.05f + turn, -1f, 0.1f - turn), 1f, 1f, 0f);
	}

	// The wrapped arm turned to look at (palmUp 0 palm down, 1 palm up).
	private ArmKey Shown(float palmUp)
	{
		Vector3 palm = Vector3.Slerp(new Vector3(0.05f, -1f, 0.1f), new Vector3(-0.09f, 0.66f, -0.75f), palmUp);
		return Hand(armL, new Vector3(0.05f, 0.53f, 0.57f), new Vector3(-0.75f, -0.55f, 0.1f), new Vector3(0.8f, 0.3f, 0.5f), palm, 1f, 1f, 0f);
	}

	// The right hand over the left forearm.
	private ArmKey Over(float x, float up, float z)
	{
		return Hand(armR, new Vector3(x, up, z), new Vector3(1f, -0.4f, -0.3f), new Vector3(-0.86f, -0.3f, -0.45f), WrapPalm, 1f, 1f, 0f);
	}

	// Wraps a bandage round the left forearm, pats it, and turns the arm over to look at it.
	private void Bandage()
	{
		soften = 0.03f;
		Loop(10f, 3);
		ArmKey restL = Relax(armL, 0.03f);
		ArmKey restR = Relax(armR, 0.03f);
		ArmKey bound = Bound();
		ArmKey over = Over(0.14f, 0.7f, 0.64f);
		Key k;

		k = K(0f);
		k.l = restL;
		k.l.chest = 1f;
		k.r = restR;
		k.r.chest = 1f;
		k.head = new Vector3(2f, -1f, 0f);
		k.spine = Vector3.zero;

		k = K(0.35f);
		k.head = new Vector3(6f, -4f, 0f);

		k = K(0.95f);
		k.l = bound;
		k.r = over;
		k.spine = new Vector3(5f, -3f, 0f);
		k.head = new Vector3(22f, -5f, 0f);

		k = K(2.8f);
		k.l = Bound(0.005f, 0.08f);
		k.head = new Vector3(23f, -4f, 0f);

		k = K(4.5f);
		k.l = Bound(-0.005f, -0.06f);
		k.head = new Vector3(21f, -7f, 0f);

		k = K(6.15f);
		k.l = bound;
		k.head = new Vector3(20f, -5f, 0f);

		k = K(6.45f);
		k.stop = true;
		k.spine = new Vector3(3f, -3f, 0f);
		k.head = new Vector3(17f, -4f, 0f);

		k = K(6.7f);
		k.r = Over(0.2f, 0.68f, 0.62f);
		k.spine = new Vector3(5f, -3f, 0f);
		k.head = new Vector3(23f, -5f, 0f);

		k = K(6.95f);
		k.r = Touch(armR, new Vector3(-0.15f, 0.49f, 0.42f), new Vector3(1f, -0.3f, -0.3f), PatFinger, PatPalm, 1f, 0f, 1f);
		k.head = new Vector3(24f, -5f, 0f);

		k = K(7.45f);
		k.head = new Vector3(23f, -4f, 0f);

		k = K(7.8f);
		k.l = Shown(0.15f);
		k.r = restR;
		k.r.chest = 1f;
		k.spine = new Vector3(2f, -2f, 0f);
		k.head = new Vector3(10f, -8f, -2f);

		k = K(7.85f);
		k.l = Shown(0.85f);
		k.head = new Vector3(9f, -9f, -3f);

		k = K(8.7f);
		k.l = Shown(0.95f);
		k.head = new Vector3(10f, -8f, -2f);

		k = K(8.95f);
		k.l = Shown(0.3f);
		k.head = new Vector3(14f, -6f, 0f);

		k = K(9.15f);
		k.head = new Vector3(7f, -5f, 0f);

		k = K(9.55f);
		k.l = restL;
		k.l.chest = 1f;
		k.head = new Vector3(3f, -2f, 0f);
		k.spine = Vector3.zero;
	}

	private void WrapFingers(float t)
	{
		// Right hand: on the hip shape, pinching the roll while wrapping, pads down for the pats.
		Curl(knucklesR, (float x, int f, int j) =>
		{
			float u = Mathf.Repeat(x, loop);
			float c = Of(Hip, f, j) + Mathf.Sin((x * 4f / loop + 0.1f) * 6.2831855f) * 0.02f;
			c = Mathf.Lerp(c, Of(Pinch, f, j), PinchOn(u));
			c = Mathf.Lerp(c, Of(Pads, f, j), PatOn(u));
			return c;
		}, t, 0.03f);
		// Left hand (the one being wrapped): loose, splayed while held out, two quick fists at the end.
		Curl(knucklesL, (float x, int f, int j) =>
		{
			float loose = Of(Loose, f, j);
			float splay = Of(Splay, f, j);
			float held = Bump(x, 0.55f, 1.1f, 6.5f, 6.95f);
			float fist = Of(Fist, f, j);
			float clench = Bump(x, 7.95f, 8.1f, 8.16f, 8.3f) + Bump(x, 8.42f, 8.56f, 8.62f, 8.76f);
			splay += Mathf.Sin(((x + f * 0.04f) * 12f / loop + 0.2f) * 6.2831855f) * 0.04f;
			float c = loose + Mathf.Sin((x * 3f / loop + 0.4f) * 6.2831855f) * 0.02f;
			c = Mathf.Lerp(c, splay, held);
			return Mathf.Lerp(c, fist, clench);
		}, t - 0.28f, 0.035f);
	}
}
