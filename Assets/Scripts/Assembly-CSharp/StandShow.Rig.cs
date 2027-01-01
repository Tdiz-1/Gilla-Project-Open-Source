// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build: StandShow, part (Rig). See StandShow.cs for the overview.
// The body frame (stand space, rest turn), the small key helpers (Hand, Touch, Relax, Idle, OnChest), easing
// (Window, Spin, Smooth), the arm IK (Reach, Spread, Twist), Turn and LookAt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

public partial class StandShow
{
	// A point in the body's rest frame, in stand space.
	private Vector3 Body(Vector3 m)
	{
		return restOrigin + restTurn * m;
	}

	// A world point in the body's rest frame.
	private Vector3 BodyOf(Vector3 world)
	{
		Quaternion back = Quaternion.Inverse(restTurn);
		return back * (ToStand(world) - restOrigin);
	}

	// A body point as a hand key's `at`: from the shoulder, in the rest frame, in arm lengths.
	private Vector3 At(Arm a, Vector3 m)
	{
		if (a == null) return Vector3.zero;
		Quaternion back = Quaternion.Inverse(restTurn);
		return back * (Body(m) - a.shoulderAt) / a.Length;
	}

	private ArmKey Hand(Arm a, Vector3 m, Vector3 elbow, Vector3 finger, Vector3 palm, float on = 1, float chest = 0, float head = 0)
	{
		ArmKey k;
		k.at = At(a, m);
		k.on = on;
		k.elbow = elbow.normalized;
		k.finger = finger.normalized;
		k.palm = palm.normalized;
		k.chest = chest;
		k.head = head;
		return k;
	}

	// A key whose fingertip touches `tip`: the wrist goes back along the fingers by the hand's length (pads:
	// how far along the fingers the touch is).
	private ArmKey Touch(Arm a, Vector3 tip, Vector3 elbow, Vector3 finger, Vector3 palm, float chest = 0, float head = 0, float pads = 1)
	{
		float back = a != null ? a.palmLen * Mathf.Lerp(1.2f, 1.9f, pads) : 0.2f;
		return Hand(a, tip - back * finger.normalized, elbow, finger, palm, 1f, chest, head);
	}

	private static float SinkOf(Act a)
	{
		return a == Act.Nerd ? 0.42f : 0f;
	}

	private static ArmKey Idle(Arm a)
	{
		if (a != null) return a.idle;
		ArmKey k;
		k.on = 0f;
		k.at = Vector3.zero;
		k.elbow = Vector3.down;
		k.finger = Vector3.forward;
		k.palm = Vector3.down;
		k.chest = 0f;
		k.head = 0f;
		return k;
	}

	// Eases in over a..b and out over c..d.
	private static float Window(float t, float a, float b, float c, float d)
	{
		float S(float x)
		{
			x = Mathf.Clamp01(x);
			return x * x * x * (x * (x * 6f - 15f) + 10f);
		}

		return S((t - a) / Mathf.Max(b - a, 0.0001f)) * (1f - S((t - c) / Mathf.Max(d - c, 0.0001f)));
	}

	// Degrees turned by t: `turns` full turns eased over from..to of each loop.
	private static float Spin(float t, float loopLen, float from, float to, float turns)
	{
		float u = Mathf.Repeat(t, loopLen);
		return turns * 360f * Smooth((u - from) / Mathf.Max(to - from, 0.0001f));
	}

	private static Bounds Bounds(Transform t)
	{
		Renderer[] rs = t.GetComponentsInChildren<Renderer>();
		if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
		Bounds b = rs[0].bounds;
		for (int i = 0; i < rs.Length; i++)
		{
			b.Encapsulate(rs[i].bounds);
		}
		return b;
	}

	// The point of the box's surface out from its middle along `ahead`.
	private static Vector3 FrontOf(Bounds b, Vector3 ahead)
	{
		Vector3 e = b.extents;
		return b.center + ahead * (Mathf.Abs(ahead.x) * e.x + Mathf.Abs(ahead.y) * e.y + Mathf.Abs(ahead.z) * e.z);
	}

	private Transform FindBone(string n)
	{
		foreach (Transform t in GetComponentsInChildren<Transform>(true))
		{
			if (t.name == n) return t;
		}
		return null;
	}

	// Smootherstep of x clamped to 0..1.
	private static float Smooth(float x)
	{
		x = Mathf.Clamp01(x);
		return x * x * x * (x * (x * 6f - 15f) + 10f);
	}

	// How far in front of the body the chest's surface is at (x, y) (rest frame), bare or in the suit.
	private static float ChestFront(float x, float y, bool suit)
	{
		float[] mid = suit ? SuitMid : ChestMid;
		float[] side = suit ? SuitSide : ChestSide;
		float f = Mathf.Clamp((y - ChestY[0]) / (ChestY[1] - ChestY[0]), 0f, ChestY.Length - 1.001f);
		int i = Mathf.FloorToInt(f);
		float u = f - i;
		float m = Mathf.Lerp(mid[i], mid[i + 1], u);
		float s = Mathf.Lerp(side[i], side[i + 1], u);
		return Mathf.Lerp(m, s, Mathf.Clamp01((Mathf.Abs(x) - 0.08f) / 0.08f));
	}

	private static Vector3 OnChest(float x, float y, bool suit, float out_)
	{
		return new Vector3(x, y, ChestFront(x, y, suit) + out_);
	}

	// The hand hanging at the side.
	private ArmKey Relax(Arm a, float wide = 0, float ahead = 0)
	{
		float s = a != null && a.left ? -1f : 1f;
		return Hand(a, new Vector3((wide + 0.36f) * s, 0.07f, ahead + 0.2f), new Vector3(s, -0.6f, -0.55f), new Vector3(s * 0.12f, -0.8f, 0.55f), new Vector3(-s, -0.1f, 0.2f), 1f, 0f, 0f);
	}

	// A finger shape's value, finger and joint clamped into the table.
	private static float Of(float[][] shape, int finger, int joint)
	{
		float[] row = shape[Mathf.Clamp(finger, 0, shape.Length - 1)];
		return row[Mathf.Clamp(joint, 0, row.Length - 1)];
	}

	// The body's rest frame in the world.
	protected Quaternion Frame
	{
		get { return Stand.rotation * restTurn; }
	}

	protected Matrix4x4 StandMatrix
	{
		get { return Matrix4x4.TRS(Stand.position, Stand.rotation, Vector3.one); }
	}

	protected Vector3 ToStand(Vector3 world)
	{
		return Quaternion.Inverse(Stand.rotation) * (world - Stand.position);
	}

	protected Vector3 FromStand(Vector3 local)
	{
		return Stand.position + Stand.rotation * local;
	}

	// Turns two bones by `by` (degrees about the body's right, up and back), `first` of it on lower and the
	// rest on upper; all of it on whichever one there is.
	private void Turn(Transform lower, Transform upper, Vector3 by, float first)
	{
		if (by.sqrMagnitude < 1e-8f) return;
		Quaternion f = Frame;

		Quaternion Q(float k)
		{
			return Quaternion.AngleAxis(by.y * k, f * Vector3.up) * Quaternion.AngleAxis(by.x * k, f * Vector3.right) * Quaternion.AngleAxis(-(by.z * k), f * Vector3.forward);
		}

		if (lower != null && upper != null)
		{
			lower.rotation = Q(first) * lower.rotation;
			upper.rotation = Q(1f - first) * upper.rotation;
		}
		else if (lower != null)
		{
			lower.rotation = Q(1f) * lower.rotation;
		}
		else if (upper != null)
		{
			upper.rotation = Q(1f) * upper.rotation;
		}
	}

	// A stand point in the world now, riding `onChest` on the chest and `onHead` on the head as they move.
	protected Vector3 PointNow(Vector3 standPoint, float onChest, float onHead)
	{
		Vector3 p = FromStand(standPoint);
		if (onChest <= 0f && onHead <= 0f) return p;
		if (onChest > 0f)
		{
			Transform c = chest != null ? chest : spine;
			if (c != null)
			{
				Vector3 rode = c.localToWorldMatrix.MultiplyPoint3x4(chestRestToStand.inverse.MultiplyPoint3x4(standPoint));
				p = Vector3.Lerp(p, rode, onChest);
			}
		}
		if (onHead > 0f && head != null)
		{
			Vector3 rode = head.localToWorldMatrix.MultiplyPoint3x4(headRestToStand.inverse.MultiplyPoint3x4(standPoint));
			p = Vector3.Lerp(p, rode, onHead);
		}
		return p;
	}

	// A key's `at` back in stand space.
	protected Vector3 KeyPoint(Arm a, Vector3 at)
	{
		return a.shoulderAt + restTurn * (at * a.Length);
	}

	// The arm IK: the wrist to the key's point (softly held within reach), the elbow out the keyed way, the
	// forearm in the bend's plane, the hand turned as keyed; blended from the bones' own turns by k.on.
	private void Reach(Arm a, ArmKey k)
	{
		if (k.on <= 0.001f) return;
		Quaternion upperWas = a.upper.localRotation;
		Quaternion lowerWas = a.lower.localRotation;
		Quaternion handWas = a.hand.localRotation;
		Quaternion f = Frame;
		Vector3 target = Target(a, k);
		Vector3 s = a.upper.position;
		float lenA = Vector3.Distance(a.upper.position, a.lower.position);
		float lenB = Vector3.Distance(a.lower.position, a.hand.position);
		if (k.on > 0.001f) LiftShoulder(a, target, k.on);
		s = a.upper.position;
		lenA = Vector3.Distance(a.upper.position, a.lower.position);

		// How far to reach: soft beyond 92% of the arm, never inside what the elbow can fold to.
		Vector3 d = target - s;
		float dist = d.magnitude;
		float most = (lenA + lenB) * 0.92f;
		float c = dist;
		if (dist > most)
		{
			float soft = (lenA + lenB) * 0.065f;
			c = most + soft * (1f - Mathf.Exp(-(dist - most) / soft));
		}
		c = Mathf.Max(c, Mathf.Abs(lenA - lenB) + 0.0001f);
		Vector3 dir = d.sqrMagnitude > 1e-10f ? d.normalized : f * Vector3.forward;

		// The elbow's way: the keyed one off the reach line, eased into a default (out and down) when short.
		Vector3 bend = Vector3.ProjectOnPlane(f * k.elbow, dir);
		Vector3 fallback = Vector3.ProjectOnPlane(f * new Vector3(a.left ? -0.7f : 0.7f, -0.7f, -0.2f), dir).normalized;
		float w = Mathf.Min(bend.magnitude / 0.45f, 1f);
		Vector3 pole = Vector3.Slerp(fallback, bend.sqrMagnitude > 1e-10f ? bend.normalized : fallback, w * w * (3f - 2f * w));
		if (pole.sqrMagnitude < 1e-8f) pole = fallback;
		pole = pole.normalized;

		float cos = Mathf.Clamp((lenA * lenA + c * c - lenB * lenB) / (2f * lenA * c), -1f, 1f);
		Vector3 elbowAt = s + dir * (lenA * cos) + pole * (lenA * Mathf.Sqrt(1f - cos * cos));
		a.upper.rotation = Quaternion.FromToRotation(a.lower.position - s, elbowAt - s) * a.upper.rotation;

		Vector3 upperDir = (elbowAt - s).normalized;
		Vector3 wrist = s + dir * c;
		Vector3 fore = wrist - elbowAt;
		Vector3 foreDir = fore.normalized;
		Vector3 foreNow = (a.hand.position - a.lower.position).normalized;
		Vector3 hinge = Vector3.Cross(upperDir, foreDir);
		if (hinge.sqrMagnitude < 1e-8f) hinge = Vector3.Cross(upperDir, pole);
		hinge = hinge.normalized;
		Vector3 flat = Vector3.ProjectOnPlane(foreNow, hinge);
		if (flat.sqrMagnitude < 1e-8f) flat = upperDir;
		flat = flat.normalized;
		a.lower.rotation = Quaternion.FromToRotation(foreNow, flat) * a.lower.rotation;
		a.lower.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(flat, foreDir, hinge), hinge) * a.lower.rotation;

		// The hand: fingers and palm as keyed (each by how long its key vector is), else along the forearm
		// and as the palm is now.
		Vector3 along = fore.normalized;
		float fingerOn = Mathf.Min(k.finger.magnitude, 1f);
		bool fingered = false;
		Vector3 fingerDir = along;
		if (fingerOn > 0.001f)
		{
			fingerDir = Vector3.Slerp(along, (f * k.finger).normalized, fingerOn);
			fingered = true;
		}
		float palmOn = Mathf.Min(k.palm.magnitude, 1f);
		Vector3 palmDir = a.hand.rotation * a.palmOwn;
		if (palmOn > 0.001f)
		{
			palmDir = Vector3.Slerp(palmDir, (f * k.palm).normalized, palmOn);
		}
		Vector3 up = Vector3.ProjectOnPlane(palmDir, fingerDir);
		if (up.sqrMagnitude < 1e-6f) up = Vector3.ProjectOnPlane(f * Vector3.down, fingerDir);
		Quaternion handTo = Quaternion.LookRotation(fingerDir, up.normalized) * Quaternion.Inverse(Quaternion.LookRotation(a.fingerOwn, a.palmOwn));
		a.hand.rotation = handTo;
		if (fingered || palmOn > 0.001f) Spread(a, handTo);

		if (k.on < 0.999f)
		{
			a.upper.localRotation = Quaternion.Slerp(upperWas, a.upper.localRotation, k.on);
			a.lower.localRotation = Quaternion.Slerp(lowerWas, a.lower.localRotation, k.on);
			a.hand.localRotation = Quaternion.Slerp(handWas, a.hand.localRotation, k.on);
		}
	}

	// The wrist's world target for a key (riding on the chest / head), as the act aims it.
	private Vector3 Target(Arm a, ArmKey k)
	{
		Vector3 p = PointNow(KeyPoint(a, k.at), k.chest, k.head);
		AimOfAct(a, ref p);
		return p;
	}

	// Shares the hand's twist about the forearm (against how it was bound) out over the arm: a third to the
	// upper arm, two thirds to the forearm, faded out past 110 degrees and smoothed over time; then the hand
	// goes to handTo.
	private void Spread(Arm a, Quaternion handTo)
	{
		if (!a.hasBind) return;
		Vector3 along = (a.hand.position - a.lower.position).normalized;
		Quaternion bound = a.lower.rotation * (Quaternion.Inverse(a.lowerBind) * a.handBind);
		Quaternion q = a.hand.rotation * Quaternion.Inverse(bound);
		Vector3 v = Vector3.Project(new Vector3(q.x, q.y, q.z), along);
		float deg = Mathf.Atan2(v.magnitude, Mathf.Abs(q.w)) * 2f * Mathf.Rad2Deg;
		if (Vector3.Dot(along, v) < 0f) deg = -deg;
		if (q.w < 0f) deg = -deg;
		float u = Mathf.Clamp01((Mathf.Abs(deg) - 110f) / 70f);
		deg *= 1f - u * u * (3f - 2f * u);

		float dt = poseTime - a.twistAt;
		if (dt < 0.25f && a.twistKnown && dt > 0f)
		{
			float k = 1f - Mathf.Exp(dt / -0.08f);
			a.twistHalf = Mathf.Lerp(a.twistHalf, deg, k);
			deg = Mathf.Lerp(a.twist, a.twistHalf, k);
		}
		else
		{
			a.twistHalf = deg;
		}
		a.twist = deg;
		a.twistAt = poseTime;
		a.twistKnown = true;

		Vector3 upperAxis = (a.lower.position - a.upper.position).normalized;
		Vector3 lowerAxis = (a.hand.position - a.lower.position).normalized;
		Quaternion lowerNow = a.lower.rotation;
		a.upper.rotation = Quaternion.AngleAxis(deg / 3f, upperAxis) * a.upper.rotation;
		a.lower.rotation = Quaternion.AngleAxis(deg * 2f / 3f, lowerAxis) * lowerNow;
		a.hand.rotation = handTo;
	}

	// The child's twist about `along` now against how it was bound (degrees, signed).
	private static float Twist(Quaternion parentBind, Quaternion childBind, Quaternion parentNow, Quaternion childNow, Vector3 along)
	{
		Quaternion bound = Quaternion.Inverse(parentBind) * childBind;
		Quaternion now = Quaternion.Inverse(parentNow) * childNow;
		Quaternion q = Quaternion.Inverse(bound) * now;
		Vector3 v = Vector3.Project(new Vector3(q.x, q.y, q.z), along);
		float deg = Mathf.Atan2(v.magnitude, Mathf.Abs(q.w)) * 2f * Mathf.Rad2Deg;
		if (Vector3.Dot(along, v) < 0f) deg = -deg;
		if (q.w < 0f) deg = -deg;
		return deg;
	}

	// Turns the face toward a point (world), on: how much; 35% of it on the neck, the rest on the head.
	protected void LookAt(Vector3 point, float on)
	{
		if (head == null || on <= 0.001f) return;
		Vector3 to = point - head.position;
		if (to.sqrMagnitude < 1e-6f) return;
		Vector3 face = head.rotation * faceOwn;
		Quaternion turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(face, to.normalized), Mathf.Clamp01(on));
		if (neck != null)
		{
			neck.rotation = Quaternion.Slerp(Quaternion.identity, turn, 0.35f) * neck.rotation;
		}
		head.rotation = Quaternion.Slerp(Quaternion.identity, turn, neck != null ? 0.65f : 1f) * head.rotation;
	}
}
