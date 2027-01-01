// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build: StandShow, part (Classic). See StandShow.cs for the overview.
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class StandShow
{
	// The thing the act throws: Cowboy's revolver, VIP's coin, Snowman's hat, Elf's cane, else the apple.
	private Transform thrown
	{
		get
		{
			switch (act)
			{
				case Act.Cowboy: return revolver;
				case Act.Vip: return coin;
				case Act.Snowman: return hat;
				case Act.Elf: return cane;
				default: return apple;
			}
		}
	}

	private Renderer thrownSkin
	{
		get
		{
			switch (act)
			{
				case Act.Cowboy: return revolverSkin;
				case Act.Vip: return coinSkin;
				case Act.Snowman: return hatSkin;
				case Act.Elf: return caneSkin;
				default: return appleSkin;
			}
		}
	}

	// The coin in the right hand: on the thumb (0) to in the palm (1).
	private void CoinInHand(float palmward)
	{
		if (coin == null || armR == null)
		{
			return;
		}
		float u = Mathf.Clamp01(palmward);
		coin.position = armR.hand.TransformPoint(Vector3.Lerp(coinOnThumb, coinInPalm, u));
		coin.rotation = armR.hand.rotation * Quaternion.Slerp(coinOnThumbTurn, coinInPalmTurn, u);
	}

	// The hat tipped by deg about the body's right axis, round its pivot.
	private void Tip(float deg)
	{
		if (Mathf.Abs(deg) < 0.01f || hat == null)
		{
			return;
		}
		Vector3 pivot = hat.parent.TransformPoint(hatPivot);
		hat.RotateAround(pivot, Frame * Vector3.right, deg);
	}

	// The tie swung by deg about the body's forward axis, round its knot.
	private void Tug(float deg)
	{
		if (Mathf.Abs(deg) < 0.01f || tie == null)
		{
			return;
		}
		Vector3 knot = FromStand(Body(tieKnot));
		tie.RotateAround(knot, Frame * Vector3.forward, deg);
	}

	// The chain lifted by deg (about the body's right axis, the other way), round its top.
	private void Lift(float deg)
	{
		if (Mathf.Abs(deg) < 0.01f || chain == null)
		{
			return;
		}
		Vector3 top = chain.parent.TransformPoint(chainTop);
		chain.RotateAround(top, Frame * Vector3.right, -deg);
	}

	// The shades pushed up the nose by k (0..1: 18 mm at the figure's scale), along the head's up.
	private void Push(float k)
	{
		if (Mathf.Abs(k) < 0.001f || shades == null)
		{
			return;
		}
		Vector3 at = shades.position;
		Vector3 up = head != null ? head.up : Vector3.up;
		shades.position = at + up * (transform.lossyScale.y * 0.018f * k);
	}

	// The jaw dropped by deg (found once, by name).
	private void Jaw(float deg)
	{
		if (Mathf.Abs(deg) < 0.01f)
		{
			return;
		}
		Transform jaw;
		if (jawBone != null)
		{
			jaw = jawBone;
		}
		else
		{
			jaw = FindBone("jaw");
			jawBone = jaw;
		}
		if (jaw != null)
		{
			jaw.rotation = Quaternion.AngleAxis(-deg, Frame * Vector3.right) * jaw.rotation;
		}
	}

	// Nerd: an 8 s loop (2 breaths). The apple in the left hand: three bites (each one up to the mouth, a
	// chew, back down), the apple tossed up after each (the last one with a backward turn) and caught; the
	// right index pushing the glasses up the nose at the start. e[0] is the left grip, e[2] the right.
	private void Nerd()
	{
		// The apple's key: the left hand at `mouth` raised by up and back by back, the fingers tipped up by flick.
		Vector3 mouth = default;
		ArmKey Apple(float up, float back = 0f, float flick = 0f)
		{
			return Hand(armL, mouth + new Vector3(0f, up, -back), new Vector3(-0.7f, -1f, -0.2f), new Vector3(0.25f, 0.12f + flick * 0.55f, 1f).normalized, Vector3.up, 1f, 0f, 0f);
		}

		soften = 0.025f;
		Loop(8f, 2);
		// the right index on the glasses' bridge: the fingertip half a palm along the finger from the hand
		float palm = armR != null ? armR.palmLen : 0.15f;
		Vector3 finger = new Vector3(0.55f, -0.03f, 0.83f).normalized;
		Vector3 bridge = new Vector3(0.62f, -0.072f, 0.33f) - finger * (palm * 0.5f);
		ArmKey push = Hand(armR, bridge + Vector3.up * 0.02f, new Vector3(1f, 0.1f, -0.6f), finger, new Vector3(0.05f, -1f, 0f), 1f, 0f, 0f);
		mouth = new Vector3(-0.22f, 0.3f, 0.55f);

		Key k = K(0f);
		k.spine = new Vector3(6f, 0f, 8f);
		k.head = new Vector3(10f, -4f, 3f);
		k.l = Apple(0f);
		k.r = push;
		k.e[0] = 0.55f;
		k.e[2] = 0.38f;

		k = K(0.35f);
		k.l = Apple(0.01f);

		float t = 0.85f;
		for (int i = 0; i < 3; i++)
		{
			// the bite
			k = K(t);
			k.l = Apple(-0.27f, 0.07f, -0.6f);
			k.stop = true;
			k.e[2] = 0.42f;
			k.e[0] = 0.6f;
			k.spine = new Vector3(11f, 2f, 8f);
			k.head = new Vector3(16f, -4f, 3f);

			k = K(t + 0.24f);
			k.l = Apple(0.17f, -0.02f, 0.9f);
			k.stop = true;
			k.e[2] = -0.08f;
			k.e[0] = 0.9f;
			k.spine = new Vector3(2f, -1f, 8f);
			k.head = new Vector3(-4f, -4f, 3f);

			// tossed up at `from`, caught at t
			float from = t + 0.12f;
			t = from + 0.5f;

			Key a0 = K(t - 0.14f);
			a0.l = Apple(0.035f, 0f, 0.1f);
			a0.e[2] = 0.12f;
			a0.head = new Vector3(4f, -4f, 3f);

			Key a1 = K(t);
			a1.l = Apple(0f);
			a1.e[2] = 0.5f;

			Key a2 = K(t + 0.2f);
			a2.l = Apple(-0.19f, 0.02f, -0.2f);
			a2.stop = true;
			a2.e[2] = 0.46f;
			a2.spine = new Vector3(10f, 1f, 8f);
			a2.head = new Vector3(14f, -4f, 3f);

			Key a3 = K(t + 0.42f);
			a3.l = Apple(-0.15f, 0.01f, -0.1f);
			a3.e[2] = 0.4f;
			a3.spine = new Vector3(8f, 0f, 8f);
			a3.e[0] = 0.7f;

			Toss toss = new Toss();
			toss.from = from;
			toss.to = t;
			toss.turns = i == 2 ? -1f : 0f;
			toss.after = new Key[] { a0, a1, a2, a3 };
			tosses.Add(toss);

			t += 0.82f;
		}

		float end = tosses[tosses.Count - 1].to + 0.42f;
		k = K(end + 0.55f);
		k.l = Apple(0f);
		k.e[2] = 0.38f;
		k.e[0] = 0.4f;
		k.spine = new Vector3(6f, 0f, 8f);
		k.head = new Vector3(10f, -4f, 3f);

		k = K(end + 1.2f);
		k.e[0] = 0f;
		k.head = new Vector3(-3f, 7f, -3f);
		k.spine = new Vector3(4f, 3f, 8f);

		k = K(end + 1.9f);
		k.head = new Vector3(-4f, 4f, 2f);

		k = K(7.5f);
		k.e[0] = 0.55f;
		k.head = new Vector3(10f, -4f, 3f);
		k.spine = new Vector3(6f, 0f, 8f);

		PrepareTosses();
	}

	// Works out each toss from the keyed poses: when it really leaves the hand (the hand's fastest rise near
	// `from`), its start point and speed, when the hand meets it again on the way down (`to`), how far the
	// pure arc misses the hand there, and the thing's turn at both ends. Two passes: the first shifts a
	// toss's after-keys so the catch key lands when the arc comes back down to the hand; the second (with
	// the keys rebuilt) measures the catch. Then the thrown thing's middle is sampled at 60 per second over
	// the loop and smoothed (a 23-tap gaussian, wrapping) into lookPath, for the eyes to follow.
	private void PrepareTosses()
	{
		// Where the thrown thing's middle is (stand space) with the figure posed at `time`.
		Vector3 Held(float time)
		{
			PoseAt(time);
			return ToStand(thrown.TransformPoint(thrownMiddle));
		}

		if (thrown == null || tosses.Count == 0)
		{
			return;
		}
		thrownMiddle = thrownSkin != null ? thrown.InverseTransformPoint(thrownSkin.bounds.center) : Vector3.zero;
		ready = true;
		flying = false;
		const float h = 1f / 240f;
		for (int pass = 0; pass < 2; pass++)
		{
			Build();
			for (int i = 0; i < tosses.Count; i++)
			{
				Toss x = tosses[i];
				// the release: where the hand rises fastest within 0.1 s of the keyed release
				float best = -float.MaxValue;
				float release = x.from;
				for (float s = x.from - 0.1f; s <= x.from + 0.1f; s += h)
				{
					float up = (Held(s + h).y - Held(s - h).y) / (1f / 120f);
					if (up > best)
					{
						best = up;
						release = s;
					}
				}
				x.from = release;
				x.a = Held(x.from);
				Vector3 ahead = Held(x.from + h);
				Vector3 behind = Held(x.from - h);
				x.v = (ahead - behind) / (1f / 120f) + Vector3.up * x.boost;
				if (x.apex > 0f)
				{
					// thrown to reach `apex` above the figure's rest origin
					x.v.y = Mathf.Sqrt(Mathf.Max(x.apex + restOrigin.y - x.a.y, 0.05f) * 19.62f);
				}
				PoseAt(x.from);
				// RECOVERY: unsure — product order read as Inverse(stand) * thrown (vectorised in the ARM)
				x.ra = Quaternion.Inverse(Stand.rotation) * thrown.rotation;
				if (pass != 0)
				{
					// the catch: the first moment (after 0.2 s, on the way down) the arc is at or below the hand
					float to = x.to;
					for (float u = 0.2f; u <= 1f; u += h)
					{
						if (x.v.y + u * -9.81f > 0f)
						{
							continue;
						}
						float c = x.from + u;
						if (x.a.y + u * x.v.y + u * u * -4.905f <= Held(c).y)
						{
							to = c;
							break;
						}
					}
					float time = to - x.from;
					Vector3 b = Held(to);
					x.to = to;
					x.v.x = (b.x - x.a.x) / time;
					x.v.z = (b.z - x.a.z) / time;
					x.miss = (x.a + x.v * time + Vector3.down * (time * time * 4.905f) - b).magnitude;
					PoseAt(x.to);
					x.rb = Quaternion.Inverse(Stand.rotation) * thrown.rotation;
					if (x.round != Vector3.zero)
					{
						Sweep(ref x);
					}
				}
				else
				{
					// move the after-keys so the catch key (after[1]) comes when the arc is back at the hand
					Key[] after = x.after;
					float caughtAt = after[1].t;
					Vector3 there = Held(caughtAt);
					float d = x.v.y * x.v.y + (there.y - x.a.y) * -19.62f;
					if (d > 0f)
					{
						float shift = x.from + (x.v.y + Mathf.Sqrt(d)) / 9.81f - caughtAt;
						foreach (Key k in after)
						{
							k.t += shift;
						}
					}
				}
				tosses[i] = x;
			}
		}
		flying = true;
		int n = (int)Mathf.Ceil(loop * 60f);
		Vector3[] raw = new Vector3[n];
		lookPath = null;
		for (int j = 0; j < n; j++)
		{
			PoseAt(j / 60f);
			raw[j] = ToStand(thrown.TransformPoint(thrownMiddle));
		}
		lookPath = new Vector3[n];
		for (int j = 0; j < n; j++)
		{
			float sum = 0f;
			Vector3 at = Vector3.zero;
			for (int k = -11; k < 12; k++)
			{
				float w = Mathf.Exp(k * -0.5f * k / 12.96f);
				sum += w;
				at += raw[((j + k) % n + n) % n] * w;
			}
			lookPath[j] = at / sum;
		}
		Rest();
		ready = false;
	}

	// The thrown thing on its arc while a toss has it in the air: spun (or swept, for a toss with a round)
	// from its release turn to its catch turn, and in the last 0.06 s eased into where the hand holds it.
	private void FlyThrown(float t)
	{
		if (thrown == null || !flying)
		{
			return;
		}
		float now = Mathf.Repeat(t, loop);
		foreach (Toss x in tosses)
		{
			if (now <= x.from || now >= x.to)
			{
				continue;
			}
			float s = now - x.from;
			Vector3 flown = FromStand(x.a + x.v * s + Vector3.down * (s * 4.905f * s));
			Vector3 held = thrown.TransformPoint(thrownMiddle);
			float time = x.to - x.from;
			float home = Mathf.Clamp01(1f - Smooth((time - s) / 0.06f));
			Transform it = thrown;
			float k = s / time;
			Quaternion turn;
			if (x.round == Vector3.zero)
			{
				Quaternion spin = Quaternion.AngleAxis(x.turns * 360f * k, Frame * Vector3.right);
				turn = spin * Quaternion.Slerp(Stand.rotation * x.ra, Stand.rotation * x.rb, k);
			}
			else
			{
				if (x.apex > 0f)
				{
					// a high toss: most of the sweep on the way up, the rest eased in on the way down
					if (k < 0.68f)
					{
						k *= 1.190476f;
					}
					else
					{
						float d = (1f - k) / 0.32f;
						k = 1f + d * d * -0.190476f;
					}
				}
				turn = Swept(x, k);
			}
			it.rotation = turn;
			Vector3 middle = thrown.TransformPoint(thrownMiddle);
			it.position = it.position + (Vector3.Lerp(flown, held, home) - middle);
			break;
		}
	}

	// Where the eyes follow the thrown thing (world): the smoothed path 0.08 s behind, Catmull-Rom between
	// its 60-per-second samples; without a path, the thing itself.
	private Vector3 ThrownLook(float t)
	{
		if (lookPath != null && lookPath.Length > 3)
		{
			int n = lookPath.Length;
			float f = Mathf.Repeat(t - 0.08f, loop) * 60f;
			int i = (int)Mathf.Floor(f);
			Vector3 p0 = lookPath[((i - 1) % n + n) % n];
			Vector3 p1 = lookPath[i % n];
			Vector3 p2 = lookPath[(i + 1) % n];
			Vector3 p3 = lookPath[(i + 2) % n];
			float u = f - i;
			Vector3 p = 0.5f * (2f * p1 + (p2 - p0) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (u * u)
				+ (3f * p1 - p0 - 3f * p2 + p3) * (u * u * u));
			return FromStand(p);
		}
		if (thrownSkin != null)
		{
			return thrownSkin.bounds.center;
		}
		return thrown.position;
	}

	public float[] TossMisses
	{
		get { return tosses.ConvertAll((Toss x) => x.miss).ToArray(); }
	}

	public float[] TossSpeeds
	{
		get { return tosses.ConvertAll((Toss x) => x.v.magnitude).ToArray(); }
	}

	public float[] TossTimes
	{
		get { return tosses.ConvertAll((Toss x) => x.to - x.from).ToArray(); }
	}

	// Cowboy: an 11 s loop (3 breaths). The revolver in the left hand: held low, drawn and aimed, then
	// tossed up spinning (a backward turn) from 5.77 s and caught at 6.22 s, settled, aimed again and
	// put down. The right arm hangs relaxed. SpinRevolver twirls it round the trigger guard meanwhile.
	private void Cowboy()
	{
		soften = 0.03f;
		Loop(11f, 3);
		ArmKey low = Gun(new Vector3(-0.34f, 0.1f, 0.28f), new Vector3(0.05f, -0.75f, 0.65f), new Vector3(0f, 0.65f, 0.75f), new Vector3(-1f, -0.5f, -0.45f));
		ArmKey aim = Gun(new Vector3(-0.18f, 0.45f, 0.74f), new Vector3(0.05f, 0f, 1f), Vector3.up, new Vector3(-0.6f, -0.8f, 0f));
		ArmKey aimed = Gun(new Vector3(-0.15f, 0.5f, 0.78f), new Vector3(0.1f, 0.04f, 1f), Vector3.up, new Vector3(-0.6f, -0.8f, 0f));

		Key k = K(0f);
		k.l = low;
		k.r = Relax(armR);
		k.e[3] = 0.25f;
		k.head = new Vector3(2f, -6f, 0f);
		k = K(0.9f);
		k.head = new Vector3(0f, 8f, 0f);
		k = K(1.6f);
		k.l = aim;
		k.spine = new Vector3(2f, -5f, 0f);
		k.head = new Vector3(3f, -3f, 1f);
		k.e[1] = 0.2f;
		k = K(4.75f);
		k.l = aim;
		k = K(5.1f);
		k.l = aim;
		// the toss: dipped, flicked up and let go, caught and settled
		k = K(5.65f);
		k.l = Toss(0.16f, -0.15f);
		k.stop = true;
		k.e[1] = 0.5f;
		k.spine = new Vector3(3f, -2f, 0f);
		k.head = new Vector3(6f, -2f, 0f);
		k = K(5.89f);
		k.l = Toss(0.5f, 0.6f);
		k.stop = true;
		k.e[1] = 0.85f;
		k.spine = new Vector3(-2f, -2f, 0f);
		k.head = new Vector3(-6f, -2f, 0f);
		Key a0 = K(6.08f);
		a0.l = Toss(0.4f, 0f);
		Key a1 = K(6.22f);
		a1.l = Toss(0.37f, 0f);
		Key a2 = K(6.4f);
		a2.l = Toss(0.27f, -0.05f);
		a2.stop = true;
		a2.spine = new Vector3(2f, -2f, 0f);
		a2.head = new Vector3(4f, -2f, 0f);
		Key a3 = K(6.97f);
		a3.l = aimed;
		a3.e[1] = 0f;
		a3.head = new Vector3(3f, -4f, 3f);
		a3.spine = new Vector3(3f, -6f, 0f);
		Key a4 = K(7.72f);
		a4.l = aimed;
		Key a5 = K(8.52f);
		a5.l = low;
		a5.head = new Vector3(0f, 0f, 0f);
		a5.spine = Vector3.zero;
		Key a6 = K(8.92f);
		a6.head = new Vector3(8f, 0f, 0f);
		Key a7 = K(9.32f);
		a7.head = new Vector3(1f, -3f, 0f);

		Toss toss = new Toss();
		toss.from = 5.77f;
		toss.to = 6.22f;
		toss.turns = -1f;
		toss.after = new Key[] { a0, a1, a2, a3, a4, a5, a6, a7 };
		tosses.Add(toss);
		PrepareTosses();

		// the revolver in the left hand (GunHand), its muzzle along `muzzle`, its top along `top`
		ArmKey Gun(Vector3 m, Vector3 muzzle, Vector3 top, Vector3 elbow)
		{
			return GunHand(armL, m, muzzle, top, elbow);
		}

		// a toss key: the hand at height y, the muzzle tipped up by `tip`
		ArmKey Toss(float y, float tip)
		{
			return GunHand(armL, new Vector3(-0.26f, y, 0.52f), new Vector3(0.05f, tip, 1f), new Vector3(0f, 1f, -tip), new Vector3(-0.8f, -0.6f, 0f));
		}
	}

	// A hand key holding the revolver: the hand turned so its muzzle points along `muzzle` and its top
	// along `top` (body frame), from where the revolver's Muzzle sits in the hand. Without the revolver's
	// parts, a plain key with the fingers along `muzzle`.
	private ArmKey GunHand(Arm a, Vector3 m, Vector3 muzzle, Vector3 top, Vector3 elbow)
	{
		Transform tip = revolver != null ? revolver.Find("Muzzle") : null;
		Transform grip = revolver != null ? revolver.Find("Grip") : null;
		if (a == null || tip == null || revolverSpin == null || grip == null)
		{
			return Hand(a, m, elbow, muzzle, Vector3.right);
		}
		Vector3 fwd = a.hand.InverseTransformDirection(tip.forward).normalized;
		Vector3 up = Vector3.ProjectOnPlane(a.hand.InverseTransformDirection(tip.up), fwd).normalized;
		Quaternion turn = Quaternion.LookRotation(muzzle.normalized, top.normalized) * Quaternion.Inverse(Quaternion.LookRotation(fwd, up));
		return Hand(a, m, elbow, turn * a.fingerOwn, turn * a.palmOwn);
	}

	// Degrees turned at t by a spin of `turns` starting at `from` and lasting `span`, easing in over
	// rampUp and out over rampDown (constant speed between).
	private static float SpinOf(float t, float loopLen, float from, float span, float rampUp, float rampDown, float turns)
	{
		float u = Mathf.Repeat(t, loopLen) - from;
		if (u <= 0f)
		{
			return 0f;
		}
		if (u >= span)
		{
			return turns * 360f;
		}
		float rate = turns / Mathf.Max(span - (rampUp + rampDown) * 0.5f, 0.001f);
		if (u < rampUp)
		{
			return rate * rampUp * I(u / rampUp) * 360f;
		}
		if (u > span - rampDown)
		{
			return (turns - rate * rampDown * I((span - u) / rampDown)) * 360f;
		}
		return rate * (rampUp * 0.5f + (u - rampUp)) * 360f;

		// the ease's integral: x^3 - x^4 / 2
		static float I(float x)
		{
			return x * x * x - 0.5f * x * x * x * x;
		}
	}

	// The revolver twirled round the trigger guard on the finger: pulled onto the guard (1.8-4.9 s),
	// then 8 turns from 2 s over 2.75 s.
	private void SpinRevolver(float t)
	{
		if (revolver == null || revolverSpin == null || armL == null)
		{
			return;
		}
		if (guardKnown)
		{
			float onGuard = Bump(t, 1.8f, 2.1f, 4.5f, 4.9f);
			if (onGuard > 0f)
			{
				revolver.position = revolver.position + onGuard * (armL.hand.TransformPoint(guardAt) - revolverSpin.position);
			}
		}
		float spin = SpinOf(t, loop, 2f, 2.75f, 0.3f, 0.55f, 8f);
		if (Mathf.Repeat(spin + 0.005f, 360f) < 0.01f)
		{
			return;
		}
		revolver.RotateAround(revolverSpin.position, armL.hand.rotation * armL.palmOwn, -spin);
	}

	// VIP: flips a coin off the right thumb twice in the loop, catching it in the cupped hand and looking at it.
	private void Vip()
	{
		Loop(9f, 3);
		soften = 0.03f;

		// The right fist with the coin on the thumb, `up`/`fwd` off its rest.
		ArmKey Fist(float up, float fwd = 0f)
		{
			return Hand(armR, new Vector3(0.45f, up + 0.27f, fwd + 0.38f), new Vector3(1f, -0.7f, -0.3f), new Vector3(-0.45f, 0.05f, 0.9f), new Vector3(-1f, 0f, 0.15f), 1f, 0f, 0f);
		}

		// The right hand cupped, palm up, to catch it.
		ArmKey Cup(float up)
		{
			return Hand(armR, new Vector3(0.41f, up + 0.24f, 0.42f), new Vector3(1f, -0.7f, -0.2f), new Vector3(-0.35f, 0.12f, 0.93f), Vector3.up, 1f, 0f, 0f);
		}

		Key k = K(0f);
		k.l = Relax(armL, 0f, 0f);
		k.r = Fist(0f);
		k.e[0] = 0.3f;
		k.e[1] = 0f;
		k.e[2] = 0.25f;
		k.e[3] = 0.6f;
		k.spine = new Vector3(-2f, 0f, 0f);
		k.head = new Vector3(4f, -4f, 0f);

		float t = 0.9f;
		for (int i = 0; i < 2; i++)
		{
			// RECOVERY: unsure — the build has the fist's height folded to 0.235 (and 0.32/0.39 below); Fist(-0.035f)
			// and Fist(0.05f, 0.01f) give the same within a float ulp.
			k = K(t);
			k.r = Fist(-0.035f);
			k.stop = true;
			k.e[0] = 0.55f;
			k.e[1] = 0f;
			k.e[3] = 0.65f;

			k = K(t + 0.14f);
			k.r = Fist(0.05f, 0.01f);
			k.stop = true;
			k.e[3] = 0.5f;
			k.e[0] = 0.85f;
			k.head = new Vector3(-6f, -3f, 0f);

			// the flip: leaves the thumb at `from`, lands in the cup at t
			float from = t + 0.07f;
			t = from + 0.58f;

			Key c0 = K(t - 0.18f);
			c0.r = Cup(0.04f);
			c0.e[1] = 1f;
			c0.e[3] = -0.08f;
			c0.head = new Vector3(2f, -3f, 0f);

			Key c1 = K(t);
			c1.r = Cup(0f);
			c1.e[3] = 0.15f;

			Key c2 = K(t + 0.16f);
			c2.r = Cup(-0.05f);
			c2.stop = true;
			c2.e[3] = 0.6f;
			c2.head = new Vector3(8f, -3f, 0f);

			Key c3 = K(t + 0.45f);
			c3.r = Cup(-0.03f);
			c3.e[3] = 0.6f;

			Key c4 = K(t + 0.85f);
			c4.r = Cup(-0.01f);
			c4.e[0] = 0.9f;
			c4.e[3] = 0.02f;
			c4.head = new Vector3(14f, -2f, 0f);
			c4.spine = new Vector3(1f, 0f, 0f);

			Key c5 = K(t + 1.35f);
			c5.e[3] = 0.04f;

			Key c6 = K(t + 1.7f);
			c6.r = Cup(0f);
			c6.e[0] = 0.5f;
			c6.e[3] = 0.62f;

			Key c7 = K(t + 2.1f);
			c7.r = Fist(0f);
			c7.e[0] = 0.3f;
			c7.e[1] = 0f;
			c7.head = new Vector3(4f, -4f, 0f);
			c7.spine = new Vector3(-2f, 0f, 0f);

			Toss toss = new Toss();
			toss.from = from;
			toss.to = t;
			toss.turns = 5f;
			toss.boost = 2f;
			toss.after = new Key[] { c0, c1, c2, c3, c4, c5, c6, c7 };
			tosses.Add(toss);

			t += 2.5f;
		}

		k = K(7.9f);
		k.head = new Vector3(-3f, 10f, -2f);
		k.e[0] = 0f;

		k = K(8.6f);
		k.head = new Vector3(2f, -2f, 0f);
		k.e[0] = 0.3f;

		PrepareTosses();
	}

	// BOSS: tugs the gold chain, nods to a beat, dusts off the left shoulder and pushes the shades up.
	private void Boss()
	{
		Loop(12.631579f, 4); // 12 / 0.95 in the build's constant

		// The left hand flicking dust off the right shoulder (flick: how far through the flick).
		ArmKey Dust(float flick)
		{
			return Touch(armL, new Vector3(flick + 0.22f, flick * -0.3f + 0.64f, flick * 0.5f + 0.14f), new Vector3(-0.2f, -0.6f, 1f), new Vector3(0.6f, 0.39f, -0.7f), new Vector3(0.2f, -0.9f, 0.35f), 1f, 0f, 0.5f);
		}

		Vector3 front = chain != null ? chainFront : new Vector3(0f, 0.45f, 0.33f);
		Vector3 bridge = shades != null ? shadesBridge : new Vector3(0.12f, 0.95f, 0.35f);

		ArmKey grip = Touch(armR, front + new Vector3(0.04f, 0f, 0.02f), new Vector3(1f, -0.8f, 0f), new Vector3(-0.75f, 0.55f, 0.35f), new Vector3(0f, 0.7f, -0.7f), 1f, 0f, 0.7f);
		ArmKey tug = Touch(armR, front + new Vector3(0.05f, -0.03f, 0.16f), new Vector3(1f, -0.8f, 0f), new Vector3(-0.7f, 0.5f, 0.5f), new Vector3(0f, 0.75f, -0.65f), 0.6f, 0f, 0.7f);
		ArmKey hold = Hand(armR, new Vector3(0.22f, 0.3f, 0.46f), new Vector3(1f, -0.8f, -0.2f), new Vector3(-0.2f, 0.25f, 1f), Vector3.up, 1f, 0f, 0f);
		ArmKey push = Touch(armR, bridge, new Vector3(1f, -0.6f, -0.2f), new Vector3(-0.15f, 0.25f, 1f), new Vector3(-1f, 0f, 0f), 0f, 1f, 0.5f);

		Key k = K(0f);
		k.l = Relax(armL, 0.04f, 0f);
		k.r = Relax(armR, 0.04f, 0f);
		k.e[2] = 0.3f;
		k.e[3] = 0.3f;
		k.head = new Vector3(0f, -5f, 0f);

		k = K(1.4f);
		k.r = grip;
		k.e[3] = 0.65f;
		k.head = new Vector3(8f, 0f, 0f);

		k = K(2.1f);
		k.r = tug;
		k.e[0] = 20f;
		k.head = new Vector3(15f, 0f, 0f);
		k.spine = new Vector3(-3f, 0f, 0f);

		k = K(3f);
		k.r = tug;
		k.e[0] = 22f;
		k.head = new Vector3(14f, -3f, 0f);

		k = K(3.7f);
		k.r = grip;
		k.e[0] = 0f;
		k.head = new Vector3(4f, 0f, 0f);
		k.spine = Vector3.zero;

		k = K(4.3f);
		k.r = Relax(armR, 0.04f, 0f);
		k.e[3] = 0.3f;
		k.head = new Vector3(0f, 6f, 0f);

		k = K(5f);
		k.r = hold;
		k.e[3] = 0.4f;
		k.head = new Vector3(2f, 0f, 8f);

		k = K(6.6f);
		k.r = hold;
		k.head = new Vector3(1f, 2f, 6f);

		k = K(7.2f);
		k.r = Relax(armR, 0.04f, 0f);
		k.e[3] = 0.3f;
		k.head = new Vector3(0f, 0f, 0f);

		k = K(8f);
		k.l = Dust(0f);
		k.e[2] = 0.12f;
		k.head = new Vector3(10f, 22f, 0f);

		k = K(8.25f);
		k.l = Dust(0.06f);

		k = K(8.5f);
		k.l = Dust(0f);

		k = K(8.75f);
		k.l = Dust(0.06f);

		k = K(9.6f);
		k.l = Relax(armL, 0.04f, 0f);
		k.e[2] = 0.3f;
		k.head = new Vector3(0f, 4f, 0f);

		k = K(10.2f);
		k.r = push;
		k.e[3] = 0.35f;
		k.head = new Vector3(2f, 0f, 0f);

		k = K(10.6f);
		k.e[1] = 1f;
		k.head = new Vector3(-3f, 0f, 0f);

		k = K(11.45f);
		k.r = Relax(armR, 0.04f, 0f);
		k.e[1] = 0f;
		k.e[3] = 0.3f;

		k = K(12.1f);
		k.head = new Vector3(0f, -8f, 0f);
	}

	// The Boss's nod and sway to a 95 bpm beat, on top of the keyed pose.
	private void BossBeat(float t)
	{
		float ph = t * 95f / 60f * Mathf.PI;
		float c = Mathf.Cos(ph + ph);
		Quaternion f = Frame;
		if (neck != null)
		{
			float nod = 0.5f - c * 0.5f;
			neck.rotation = Quaternion.AngleAxis(nod * 5f, f * Vector3.right) * neck.rotation;
		}
		if (spine != null)
		{
			spine.rotation = Quaternion.AngleAxis(Mathf.Sin(ph) * 2.2f, f * Vector3.forward) * spine.rotation;
		}
	}

	// PvP's drum tap: 19 taps over the loop, each a quick rise (0.35 of the beat), a hold to half, a fall to 0.62.
	private float PvpTap(float t)
	{
		float u = Mathf.Repeat(t, loop);
		float x = u * 19f / loop;
		float f = x - Mathf.Floor(x);
		if (f < 0.35f)
		{
			float s = Mathf.Clamp01(f / 0.35f);
			return s * s * (3f - 2f * s);
		}
		if (f < 0.5f)
		{
			return 1f;
		}
		if (f < 0.62f)
		{
			float d = (f - 0.5f) / 0.12f;
			return 1f - d * d;
		}
		return 0f;
	}

	// PvP: a 9.5 s loop (5 deep breaths), the hands at rest, the head and body looking round, e[3] the tap.
	private void Pvp()
	{
		ArmKey floor;
		ArmKey drum;

		void Pose(float t, Vector3 head, Vector3 body, float tap, bool hold)
		{
			Key k = K(t);
			k.l = floor;
			k.r = drum;
			k.head = head;
			k.spine = body;
			k.e[3] = tap;
			k.stop = hold;
		}

		breathDepth = 1.8f;
		Loop(9.5f, 5);
		floor = Idle(armL);
		floor.on = 1f;
		drum = Idle(armR);
		drum.on = 1f;
		Pose(0f, new Vector3(6f, -4f, 0f), Vector3.zero, 1f, false);
		Pose(1.7f, new Vector3(7f, -2f, 0f), Vector3.zero, 1f, true);
		Pose(2.15f, new Vector3(-2f, -32f, -4f), new Vector3(0f, -6f, 0f), 1f, false);
		Pose(3.3f, new Vector3(-1f, -30f, -3f), new Vector3(0f, -6f, 0f), 1f, true);
		Pose(3.5f, new Vector3(-1f, -30f, -3f), new Vector3(0f, -6f, 0f), 0f, false);
		Pose(3.95f, new Vector3(1f, 27f, 3f), new Vector3(0f, 5f, 0f), 0f, false);
		Pose(5f, new Vector3(2f, 25f, 3f), new Vector3(0f, 5f, 0f), 0f, true);
		Pose(5.45f, new Vector3(18f, 22f, 2f), new Vector3(3f, 4f, 0f), 1f, false);
		Pose(6.9f, new Vector3(17f, 21f, 2f), new Vector3(3f, 4f, 0f), 1f, true);
		Pose(7.35f, new Vector3(-5f, 6f, -2f), new Vector3(-2f, 1f, 0f), 0f, false);
		Pose(8.6f, new Vector3(-4f, 5f, -2f), new Vector3(-2f, 1f, 0f), 0f, true);
		Pose(9.1f, new Vector3(6f, -4f, 0f), Vector3.zero, 1f, false);
	}
}
