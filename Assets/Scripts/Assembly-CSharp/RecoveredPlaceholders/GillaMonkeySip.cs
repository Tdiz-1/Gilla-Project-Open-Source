// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL + ARM64). Logic follows the shipped code.
using System;
using UnityEngine;

// The lounge's cocoa-drinking monkey. Procedural animation on the ape rig, no animator: on a loop of sips
// the right hand lifts the mug to the mouth (two-bone IK), the head tips back to drink and swallows, the
// mouth blend shape opens, and between sips the monkey breathes, swirls the mug, pats its belly with the
// free hand on the last sip and glances around (head, then eyes) on a fixed list of glances.
public class GillaMonkeySip : MonoBehaviour
{
	[Serializable]
	public struct Glance
	{
		public int afterSip;

		public float at;

		public float yaw;

		public float pitch;

		public float swirl;

		public Glance(int afterSip, float at, float yaw, float pitch, float swirl = 0f)
		{
			this.afterSip = afterSip;
			this.at = at;
			this.yaw = yaw;
			this.pitch = pitch;
			this.swirl = swirl;
		}
	}

	private struct Moment
	{
		public float held;

		public float tilt;

		public float dip;

		public float back;

		public float open;

		public float gulp;

		public float pat;

		public float toCup;

		public float swirl;

		public float nod;

		public float lean;

		public Vector2 look;

		public Vector2 gaze;
	}

	public SkinnedMeshRenderer skin;

	public Transform spine;

	public Transform neck;

	public Transform head;

	public Transform[] upper = new Transform[2];

	public Transform[] lower = new Transform[2];

	public Transform[] hand = new Transform[2];

	public Transform[] knuckleA = new Transform[2];

	public Transform[] knuckleB = new Transform[2];

	public Transform[] eyes = new Transform[2];

	public Quaternion spineRest = Quaternion.identity;

	public Quaternion neckRest = Quaternion.identity;

	public Quaternion headRest = Quaternion.identity;

	public Quaternion[] upperRest = new Quaternion[2];

	public Quaternion[] lowerRest = new Quaternion[2];

	public Quaternion[] handRest = new Quaternion[2];

	public Quaternion[] eyeRest = new Quaternion[2];

	public Vector3 handFromMug;

	public Quaternion handInMug = Quaternion.identity;

	public Vector3 rim;

	public Vector3 mouthLocal;

	public Vector3 faceLocal = Vector3.forward;

	public Vector3 rimRest;

	public float restTurn = 40f;

	public Vector3 freeWrist;

	public Vector3 freeFingers = Vector3.forward;

	public Vector3 freePalm = Vector3.down;

	public Vector3 freePalmLocal;

	public Vector3 mugElbow = new Vector3(0.9f, -0.5f, -0.1f);

	public Vector3 sipElbow = new Vector3(1f, -0.55f, 0f);

	public Vector3 freeElbow = new Vector3(-0.8f, -0.55f, 0f);

	[Range(0.4f, 2f)]
	public float speed = 1f;

	public float lift = 0.95f;

	public float atMouth = 1f;

	public float drop = 1.05f;

	public float[] longer = new float[4] { 0f, 0.2f, 0.1f, 0.6f };

	public float[] after = new float[4] { 1.8f, 6.9f, 1.8f, 7.3f };

	public float timeOffset;

	public float slope = 44f;

	public float[] tip = new float[4] { 4f, 2f, 4f, 9f };

	public float[] headBack = new float[4] { 5f, 4f, 6f, 11f };

	public float headDip = 8f;

	public float bodyDip = 1.6f;

	public float bow = 0.04f;

	public float reachOpen = 44f;

	public float lipsAt36 = 22f;

	public float lipsPerDegree = 0.44f;

	public float sigh = 26f;

	public float swallow = 3f;

	public float pat = 0.014f;

	public float breath = 0.8f;

	public float breathsPerSecond = 0.25f;

	public float swirl = 2f;

	[Range(0f, 1f)]
	public float forearmTwist = 0.5f;

	public Glance[] glances = new Glance[7]
	{
		new Glance(1, 0.5f, -40f, -5f),
		new Glance(1, 2.5f, 36f, -9f),
		new Glance(1, 3.7f, 50f, -2f),
		new Glance(1, 5.4f, 0f, 0f),
		new Glance(3, 1.7f, 12f, -22f),
		new Glance(3, 3.5f, 20f, 20f, 7f),
		new Glance(3, 5.7f, 0f, 0f)
	};

	public float turnTime = 0.42f;

	public float turnPerDegree = 0.0075f;

	public float eyesFirst = 0.08f;

	public float eyesFurther = 1.25f;

	public float eyeLimit = 30f;

	public float shoulders = 0.12f;

	public float headTilt = 0.1f;

	[NonSerialized]
	public Vector3 lastRim;

	private int openShape = -2;

	private const string OpenShapeName = "MouthOpen";

	public int Sips
	{
		get
		{
			int n = tip == null ? 1 : tip.Length;
			return n > 1 ? n : 1;
		}
	}

	// One whole loop of sips (each sip plus its pause after).
	public float Loop
	{
		get
		{
			float total = 0f;
			for (int k = 0; k < Sips; k++)
			{
				total += Sip(k) + Of(after, k);
			}
			return total;
		}
	}

	// How long sip k takes: lift, hold at the mouth (plus that sip's extra), put down.
	private float Sip(int k)
	{
		return lift + atMouth + Of(longer, k) + drop;
	}

	private void LateUpdate()
	{
		if (skin != null && !skin.isVisible)
		{
			return;
		}
		Pose(Time.time * speed + timeOffset);
	}

	// Smootherstep of x between from and to.
	private static float Ease(float x, float from, float to)
	{
		float t = Mathf.Clamp01((x - from) / Mathf.Max(to - from, 0.0001f));
		return t * t * t * (t * (t * 6f - 15f) + 10f);
	}

	// Rises over a..b, falls over c..d.
	private static float Swell(float x, float a, float b, float c, float d)
	{
		return Ease(x, a, b) * (1f - Ease(x, c, d));
	}

	// The list's entry for i (the last one past the end), or 0.
	private static float Of(float[] list, int i)
	{
		if (list == null || list.Length == 0)
		{
			return 0f;
		}
		return list[Mathf.Min(i, list.Length - 1)];
	}

	private static float Turned(float x)
	{
		x = Mathf.Clamp01(x);
		float t = Mathf.Clamp01(x * (1.6f - 0.6f * x));
		return t * t * t * (t * (t * 6f - 15f) + 10f);
	}

	// Where the glances after sip k have turned the head (yaw, pitch) by time x after that sip. Each glance
	// takes longer the further it turns; moving is how fast it's turning, swirling the glance's mug swirl.
	private Vector2 Look(int k, float x, float early, float shortest, float perDegree, float further, out float moving, out float swirling)
	{
		Vector2 look = Vector2.zero;
		moving = 0f;
		swirling = 0f;
		if (glances == null || glances.Length < 1)
		{
			return look;
		}
		float fromYaw = look.x;
		float fromPitch = look.y;
		for (int i = 0; i < glances.Length; i++)
		{
			Glance g = glances[i];
			if (g.afterSip != k)
			{
				continue;
			}
			float yaw = g.yaw * further;
			float pitch = g.pitch * further;
			float dy = yaw - fromYaw;
			float dp = pitch - fromPitch;
			float far = Mathf.Sqrt(dy * dy + dp * dp);
			float takes = Mathf.Max(far * perDegree + shortest, 0.05f);
			float f = Turned((x - g.at + early) / takes);
			float c = Mathf.Clamp01(f);
			swirling += (g.swirl - swirling) * c;
			moving += far * f * (1f - f);
			look.x += (yaw - look.x) * c;
			look.y += (pitch - look.y) * c;
			fromYaw = yaw;
			fromPitch = pitch;
		}
		return look;
	}

	private Moment At(float t)
	{
		Moment m = default(Moment);
		float loop = Loop;
		float x = Mathf.Clamp(t - loop * Mathf.Floor(t / loop), 0f, loop);
		int k = 0;
		while (k < Sips - 1)
		{
			float seg = Sip(k) + Of(after, k);
			if (x < seg)
			{
				break;
			}
			x -= seg;
			k++;
		}
		float mouthFrom = lift;
		float mouthTo = lift + atMouth + Of(longer, k);
		float down = mouthTo + drop;
		m.held = Swell(x, 0f, mouthFrom, mouthTo, down);
		m.tilt = Of(tip, k) * Swell(x, lift * 0.55f, lift + 0.3f, mouthTo - 0.2f, mouthTo + 0.3f);
		m.back = Of(headBack, k) * Swell(x, lift * 0.95f, lift + 0.55f, mouthTo - 0.12f, mouthTo + 0.6f);
		m.dip = Swell(x, lift * 0.25f, lift * 1.02f, mouthTo + 0.05f, down + 0.1f);
		float lips = lipsAt36 - lipsPerDegree * (m.tilt + slope - 36f);
		float open = (reachOpen + (lips - reachOpen) * Ease(x, lift * 0.9f, lift + 0.12f)) * Ease(x, lift * 0.45f, lift * 0.85f);
		open += (reachOpen * 0.8f - open) * Ease(x, mouthTo - 0.02f, mouthTo + 0.12f);
		m.open = open * (1f - Ease(x, mouthTo + 0.22f, mouthTo + 0.55f));
		m.gulp = Swell(x, mouthTo + 0.3f, mouthTo + 0.48f, mouthTo + 0.52f, mouthTo + 0.8f);
		m.toCup = Swell(x, 0f, 0.18f, lift * 0.75f, lift * 1.05f);
		m.pat = 0f;
		if (Sips == k + 1)
		{
			m.open += sigh * Swell(x, down + 0.05f, down + 0.35f, down + 0.75f, down + 1.2f);
			m.pat = Swell(x, down + 0.15f, down + 0.36f, down + 0.38f, down + 0.56f) + Swell(x, down + 0.58f, down + 0.77f, down + 0.79f, down + 0.98f) * 0.75f;
		}
		float since = x - down;
		float moving;
		float swirling;
		m.look = Look(k, since, 0f, turnTime, turnPerDegree, 1f, out moving, out swirling);
		m.swirl = swirling;
		m.nod = moving * 0.28f;
		m.gaze = Look(k, since, eyesFirst, 0.14f, 0.0016f, eyesFurther, out moving, out swirling);
		m.lean = Look(k, since, -0.12f, turnTime * 1.5f, turnPerDegree * 1.4f, 1f, out moving, out swirling).x * shoulders;
		return m;
	}

	public void Pose(float t)
	{
		if (spine == null || neck == null || head == null)
		{
			return;
		}
		for (int i = 0; i < 2; i++)
		{
			if (upper[i] == null || lower[i] == null || hand[i] == null || knuckleA[i] == null || knuckleB[i] == null || eyes[i] == null)
			{
				return;
			}
		}
		Vector3 fwd = transform.forward;
		Vector3 up = transform.up;
		Vector3 right = transform.right;
		Moment m = At(t);
		spine.localRotation = spineRest;
		neck.localRotation = neckRest;
		head.localRotation = headRest;
		for (int i = 0; i < 2; i++)
		{
			upper[i].localRotation = upperRest[i];
			lower[i].localRotation = lowerRest[i];
			hand[i].localRotation = handRest[i];
			eyes[i].localRotation = eyeRest[i];
		}

		// Body: shoulders turn with the glance, breathing and the dip toward the mug bend the spine.
		float breathe = Mathf.Sin(breathsPerSecond * 6.283185f * t);
		spine.rotation = Quaternion.AngleAxis(m.lean, up) * Quaternion.AngleAxis(breathe * breath + m.dip * bodyDip, right) * spine.rotation;

		// Head turn: a slow idle sway (less while dipping), the glance, minus what the shoulders already took.
		float yaw = (Mathf.Sin(t * 0.6911504f) + Mathf.Sin(t * 1.193805f + 1.3f) * 0.5f) * 1.6f * (1f - m.dip) + m.look.x - m.lean;
		float pitch = m.nod + m.look.y;
		Vector3 flat = Vector3.ProjectOnPlane(head.TransformDirection(faceLocal), up).normalized;
		Vector3 side = Vector3.Cross(up, flat);
		neck.rotation = Quaternion.AngleAxis(yaw * 0.4f, up) * Quaternion.AngleAxis(pitch * 0.45f + m.dip * headDip * 0.55f - m.back * 0.4f, side) * neck.rotation;
		Vector3 side2 = Quaternion.AngleAxis(yaw * 0.4f, up) * side;
		head.rotation = Quaternion.AngleAxis(yaw * 0.6f, up) * Quaternion.AngleAxis(pitch * 0.55f + m.gulp * swallow + (m.dip * headDip * 0.45f - m.back * 0.6f), side2) * head.rotation;
		Vector3 face = head.TransformDirection(faceLocal);
		head.rotation = Quaternion.AngleAxis(-(m.look.x * headTilt), face) * head.rotation;

		// Eyes lead the glance and drop to the mug while it's coming up.
		float eyeYaw = Mathf.Clamp(m.toCup * 14f + (m.gaze.x - m.look.x), -eyeLimit, eyeLimit);
		float eyePitch = m.toCup * 17f + (m.gaze.y - m.look.y);
		Quaternion eyeTurn = Quaternion.AngleAxis(eyeYaw, head.up);
		eyePitch = Mathf.Clamp(eyePitch, eyeLimit * -0.7f, eyeLimit * 0.7f);
		eyeTurn = eyeTurn * Quaternion.AngleAxis(eyePitch, head.right);
		for (int i = 0; i < 2; i++)
		{
			eyes[i].rotation = eyeTurn * eyes[i].rotation;
		}

		// The mug: at rest it swirls in front, held it tips with the head.
		float wob = (1f - m.held) * (m.swirl + swirl);
		float sin = Mathf.Sin(t * 2.827433f);
		float cos = Mathf.Cos(t * 2.827433f);
		Quaternion swirled = Quaternion.AngleAxis(sin * wob, fwd) * Quaternion.AngleAxis(cos * wob, right);
		Quaternion resting = swirled * Quaternion.LookRotation(Quaternion.AngleAxis(restTurn, up) * fwd, up);
		Quaternion drinking = head.rotation * Quaternion.AngleAxis(-slope - m.tilt, Vector3.right);
		Quaternion cup = Quaternion.Slerp(resting, drinking, m.held);
		Vector3 restRim = transform.TransformPoint(rimRest) + up * (breathe * 0.0025f);
		Vector3 rimAt = Vector3.Lerp(restRim, head.TransformPoint(mouthLocal), m.held) + face * (Mathf.Sin(m.held * 3.141593f) * bow);
		Vector3 rimOff = cup * rim;
		lastRim = rimAt;
		Vector3 handOff = cup * handFromMug;
		Vector3 pole = transform.TransformDirection(Vector3.Lerp(mugElbow, sipElbow, m.held));
		Reach(1, rimAt - rimOff + handOff, pole, 0.97f);
		Turn(1, cup * handInMug);

		// The free hand rests on the belly and pats it on the last sip.
		Vector3 fingers = spine.TransformDirection(freeFingers).normalized;
		Vector3 palm = spine.TransformDirection(freePalm).normalized;
		Vector3 wrist = spine.TransformPoint(freeWrist) - palm * (m.pat * pat);
		Reach(0, wrist, transform.TransformDirection(freeElbow), 0.95f);
		Vector3 fingers2 = Quaternion.AngleAxis(m.pat * -14f, Vector3.Cross(fingers, palm)) * fingers;
		Vector3 palm2 = Vector3.ProjectOnPlane(palm, fingers2).normalized;
		Vector3 knuckles = (knuckleA[0].position + knuckleB[0].position) * 0.5f;
		Vector3 reach = knuckles - hand[0].position;
		Vector3 palmNow = hand[0].TransformDirection(freePalmLocal);
		if (reach.sqrMagnitude > 1E-10f)
		{
			Quaternion want = Quaternion.LookRotation(fingers2, palm2);
			Quaternion have = Quaternion.LookRotation(reach.normalized, palmNow);
			Turn(0, want * Quaternion.Inverse(have) * hand[0].rotation);
		}

		if (skin == null)
		{
			return;
		}
		Mesh mesh = skin.sharedMesh;
		if (mesh == null)
		{
			return;
		}
		if (openShape == -2)
		{
			openShape = skin.sharedMesh.GetBlendShapeIndex(OpenShapeName);
		}
		if (openShape < 0)
		{
			return;
		}
		skin.SetBlendShapeWeight(openShape, Mathf.Clamp(m.open, 0f, 100f));
	}

	// Turns bone so the line from it to end points along way.
	private static void Point(Transform bone, Vector3 end, Vector3 way)
	{
		bone.rotation = Quaternion.FromToRotation(end - bone.position, way) * bone.rotation;
	}

	// Two-bone IK for arm s: the hand to target, the elbow bending toward pole. Past softFrom of full
	// reach the arm stops short smoothly (never quite straight).
	private void Reach(int s, Vector3 target, Vector3 pole, float softFrom)
	{
		Vector3 a = upper[s].position;
		Vector3 b = lower[s].position;
		Vector3 elbow = lower[s].position;
		Vector3 c = hand[s].position;
		float upperLen = Mathf.Sqrt((a - b).sqrMagnitude);
		float lowerLen = Vector3.Distance(elbow, c);
		float total = upperLen + lowerLen;
		float most = total * 0.995f;
		float soft = total * softFrom;
		Vector3 to = target - a;
		float dist = to.magnitude;
		float reach = Mathf.Max(dist, Mathf.Abs(upperLen - lowerLen) + 0.0001f);
		if (most > soft && reach > soft)
		{
			reach = soft + (most - soft) * (1f - Mathf.Exp(-(reach - soft) / (most - soft)));
		}
		Vector3 dir = dist > 1E-05f ? to / dist : Vector3.zero;
		float along = (upperLen * upperLen - lowerLen * lowerLen + reach * reach) / (reach + reach);
		float h2 = upperLen * upperLen - along * along;
		if (h2 < 0f)
		{
			h2 = 0f;
		}
		Vector3 bend = Vector3.ProjectOnPlane(pole, dir);
		if (bend.sqrMagnitude < 1E-08f)
		{
			bend = Vector3.ProjectOnPlane(Vector3.down, dir);
		}
		bend = bend.normalized;
		Vector3 knee = a + dir * along + bend * Mathf.Sqrt(h2);
		Point(upper[s], lower[s].position, knee - a);
		Point(lower[s], hand[s].position, a + dir * reach - lower[s].position);
	}

	// Sets hand s to want, and turns the forearm by part (forearmTwist) of the hand's twist about it.
	private void Turn(int s, Quaternion want)
	{
		Vector3 axis = (hand[s].position - lower[s].position).normalized;
		Quaternion delta = want * Quaternion.Inverse(lower[s].rotation * handRest[s]);
		if (delta.w < 0f)
		{
			delta.x = -delta.x;
			delta.y = -delta.y;
			delta.z = -delta.z;
			delta.w = -delta.w;
		}
		// RECOVERY: unsure — the build calls a one-argument libm function here; read as asin (twist angle).
		float twist = Mathf.Asin(delta.x * axis.x + delta.y * axis.y + delta.z * axis.z) * 2f * 57.29578f * forearmTwist;
		lower[s].rotation = Quaternion.AngleAxis(twist, axis) * lower[s].rotation;
		hand[s].rotation = want;
	}
}
