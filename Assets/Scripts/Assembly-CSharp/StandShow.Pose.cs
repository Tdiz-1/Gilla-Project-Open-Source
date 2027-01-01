// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build: StandShow, part (Pose). See StandShow.cs for the overview.
// The keys, their table and bake, sampling the loop, posing the figure at a moment, and the bones' rest.
//
// A row of the table / bake is 41 floats (Build's V and A, read back by PoseAt's V and A):
//   0..2   spine turn (euler degrees)      3..5   head turn (euler degrees)
//   6..20  left hand, 21..35 right hand:  +0 on, +1..3 at, +4..6 elbow, +7..10 hand turn (quaternion,
//          LookRotation(finger, palm)), +11 has-a-hand-turn (1/0), +12 (0), +13 chest, +14 head
//   36..40 the act's extras
// The quaternion channels (QuatAt = 13, 28) are kept on one side (Side/Dot4) when blended.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

public partial class StandShow
{
	// A new key at t carrying on from the last one (spine, head, both hands and a copy of the extras).
	protected Key K(float t)
	{
		Key k = new Key();
		k.t = t;
		int last = keys.Count - 1;
		if (last >= 0)
		{
			Key prev = keys[last];
			k.spine = prev.spine;
			k.head = prev.head;
			k.l = prev.l;
			k.r = prev.r;
			Array.Copy(prev.e, k.e, 5);
		}
		keys.Add(k);
		return k;
	}

	// The loop's length, and the breath's period (the loop shared by `breaths`).
	protected void Loop(float seconds, int breaths)
	{
		loop = seconds;
		breath = seconds / (breaths > 1 ? breaths : 1);
	}

	protected static ArmKey Reach(Vector3 at, Vector3 elbow, Vector3 finger, Vector3 palm, float on = 1, float chest = 0, float head = 0)
	{
		ArmKey k;
		k.on = on;
		k.at = at;
		k.elbow = elbow;
		k.finger = finger;
		k.palm = palm;
		k.chest = chest;
		k.head = head;
		return k;
	}

	// The keys in time order, made into rows; each quaternion kept on the previous row's side; then baked.
	private void Build()
	{
		keys.Sort((x, y) => x.t.CompareTo(y.t));
		int n = keys.Count;
		times = new float[n];
		table = new float[n][];
		for (int i = 0; i < n; i++)
		{
			times[i] = keys[i].t;
			float[] f = new float[41];
			table[i] = f;
			int j = 0;

			void V(Vector3 v)
			{
				f[j++] = v.x;
				f[j++] = v.y;
				f[j++] = v.z;
			}

			void A(ArmKey a)
			{
				f[j++] = a.on;
				V(a.at);
				V(a.elbow);
				float sq = a.finger.sqrMagnitude;
				Quaternion q;
				if (sq > 1e-6f)
				{
					Vector3 up = Vector3.ProjectOnPlane(a.palm, a.finger);
					if (up.sqrMagnitude <= 1e-6f)
					{
						up = Vector3.Cross(a.finger, Vector3.right);
					}
					q = Quaternion.LookRotation(a.finger, up);
				}
				else
				{
					q = Quaternion.identity;
				}
				f[j++] = q.x;
				f[j++] = q.y;
				f[j++] = q.z;
				f[j++] = q.w;
				f[j++] = sq > 1e-6f ? 1f : 0f;
				f[j++] = 0f;
				f[j++] = a.chest;
				f[j++] = a.head;
			}

			V(keys[i].spine);
			V(keys[i].head);
			A(keys[i].l);
			A(keys[i].r);
			for (int c = 0; c < 5; c++)
			{
				f[j++] = keys[i].e[c];
			}
		}
		for (int q = 0; q < QuatAt.Length; q++)
		{
			int c = QuatAt[q];
			for (int i = 1; i < n; i++)
			{
				if (Dot4(table[i], table[i - 1], c) < 0f)
				{
					float[] row = table[i];
					for (int m = 0; m < 4; m++)
					{
						row[c + m] = -row[c + m];
					}
				}
			}
		}
		Bake();
	}

	private static float Dot4(float[] a, float[] b, int c)
	{
		return a[c] * b[c] + a[c + 1] * b[c + 1] + a[c + 2] * b[c + 2] + a[c + 3] * b[c + 3];
	}

	// -1 if channel c is in a quaternion that's the long way round from the reference's, else 1.
	private static float Side(float[] sample, float[] reference, int c)
	{
		for (int q = 0; q < QuatAt.Length; q++)
		{
			int at = QuatAt[q];
			if (at <= c && c < at + 4)
			{
				return Dot4(sample, reference, at) < 0f ? -1f : 1f;
			}
		}
		return 1f;
	}

	// The keys sampled at 60 a second (at least 8 frames), then softened by a looping Gaussian
	// (sigma = soften seconds, out to 3 sigma).
	private void Bake()
	{
		int n = Mathf.Max(Mathf.CeilToInt(loop * 60f), 8);
		float[][] raw = new float[n][];
		for (int i = 0; i < n; i++)
		{
			raw[i] = new float[41];
			SampleKeys(loop * i / n, raw[i]);
		}
		float sigma = soften * n / loop;
		int r = Mathf.CeilToInt(sigma * 3f);
		float[] kernel = new float[r * 2 + 1];
		float sum = 0f;
		for (int k = -r; k <= r; k++)
		{
			// RECOVERY: unsure — the build calls PLT 0x6B5B650 here (and in Fresh); read as expf
			float w = Mathf.Exp(k * -0.5f * k / (sigma * sigma));
			sum += w;
			kernel[k + r] = w;
		}
		baked = new float[n][];
		for (int i = 0; i < n; i++)
		{
			float[] row = new float[41];
			baked[i] = row;
			for (int k = -r; k <= r; k++)
			{
				float[] src = raw[((i + k) % n + n) % n];
				float w = kernel[k + r] / sum;
				for (int c = 0; c < 41; c++)
				{
					row[c] += w * src[c] * Side(src, raw[i], c);
				}
			}
		}
	}

	// The baked loop at t: Catmull-Rom through the four nearest frames (wrapping), neighbours'
	// quaternions on the frame's side.
	private void Sample(float t, float[] into)
	{
		if (baked == null)
		{
			SampleKeys(t, into);
			return;
		}
		t = Mathf.Repeat(t, loop);
		int n = baked.Length;
		float f = t / loop * n;
		int i = Mathf.FloorToInt(f);
		float u = f - i;
		float u2 = u * u;
		float u3 = u * u2;
		float[] p0 = baked[((i - 1) % n + n) % n];
		float[] p1 = baked[i % n];
		float[] p2 = baked[(i + 1) % n];
		float[] p3 = baked[(i + 2) % n];
		for (int c = 0; c < 41; c++)
		{
			float a = p0[c] * Side(p0, p1, c);
			float b = p1[c];
			float cc = p2[c] * Side(p2, p1, c);
			float d = p3[c] * Side(p3, p1, c);
			into[c] = 0.5f * (2f * b + (cc - a) * u + (2f * a - 5f * b + 4f * cc - d) * u2 + (3f * b - a - 3f * cc + d) * u3);
		}
	}

	// The keys at t (wrapping round the loop): a Hermite curve with monotone slopes (Slope), flat at
	// a stop key; neighbours' quaternions on this key's side.
	private void SampleKeys(float t, float[] into)
	{
		int n = times.Length;

		// Key k's time, counting whole loops for k outside 0..n-1.
		float T(int k)
		{
			return times[(k % n + n) % n] + Mathf.Floor((float)k / n) * loop;
		}

		float[] P(int k)
		{
			return table[(k % n + n) % n];
		}

		bool Stops(int k)
		{
			return keys[(k % n + n) % n].stop;
		}

		if (n == 1)
		{
			Array.Copy(table[0], into, 41);
			return;
		}
		t = Mathf.Repeat(t, loop);
		int found = n - 1;
		for (int k = 0; k < n; k++)
		{
			if (times[k] > t)
			{
				found = k - 1;
				break;
			}
		}
		int i = found >= 0 ? found : n - 1;
		float t1 = T(i);
		float t2 = T(i + 1);
		float t0 = T(i - 1);
		float t3 = T(i + 2);
		float span = t2 - t1;
		float h;
		float u;
		if (span > 1e-5f)
		{
			// before the first key: the last key, one loop back
			u = Mathf.Clamp01((t + (found >= 0 ? 0f : loop) - t1) / span);
			h = span;
		}
		else
		{
			u = 0f;
			h = 1e-5f;
		}
		float[] p0 = P(i - 1);
		float[] p1 = P(i);
		float[] p2 = P(i + 1);
		float[] p3 = P(i + 2);
		bool stop1 = Stops(i);
		bool stop2 = Stops(i + 1);
		float u2 = u * u;
		float u3 = u * u2;
		float h00 = 2f * u3 - 3f * u2 + 1f;
		float h10 = u3 - 2f * u2 + u;
		float h01 = 3f * u2 - 2f * u3;
		float h11 = u3 - u2;
		for (int c = 0; c < 41; c++)
		{
			float a = p0[c];
			float s0 = Side(p0, p1, c);
			float b = p1[c];
			float cc = p2[c] * Side(p2, p1, c);
			float d = p3[c] * Side(p3, p1, c);
			float m1 = 0f;
			float m2 = 0f;
			if (!stop1)
			{
				m1 = span * Slope(a * s0, b, cc, t1 - t0, h);
			}
			if (!stop2)
			{
				m2 = span * Slope(b, cc, d, h, t3 - t2);
			}
			into[c] = h00 * b + h10 * m1 + h01 * cc + h11 * m2;
		}
	}

	// The slope at b (Fritsch-Carlson: weighted harmonic mean of the two sides, 0 at a turn).
	private static float Slope(float a, float b, float c, float ha, float hc)
	{
		ha = Mathf.Max(ha, 1e-5f);
		hc = Mathf.Max(hc, 1e-5f);
		float d0 = (b - a) / ha;
		float d1 = (c - b) / hc;
		if (d0 * d1 <= 0f)
		{
			return 0f;
		}
		return 3f * (ha + hc) / ((ha + 2f * hc) / d0 + (hc + 2f * ha) / d1);
	}

	// Poses the figure (and its props) at t seconds into its loop.
	public void PoseAt(float t)
	{
		int j = 0;

		Vector3 V()
		{
			Vector3 v = new Vector3(now[j], now[j + 1], now[j + 2]);
			j += 3;
			return v;
		}

		// A hand: on/at/elbow/chest/head from now; its turn from `trailing` (0.07 s behind), scaled by how
		// much the key has a hand turn.
		ArmKey A()
		{
			int at = j++;
			ArmKey k;
			k.on = Mathf.Clamp01(now[at]);
			k.at = V();
			k.elbow = V();
			int q = j;
			j += 8;
			k.chest = Mathf.Clamp01(now[q + 6]);
			k.head = Mathf.Clamp01(now[q + 7]);
			k.finger = Vector3.zero;
			k.palm = Vector3.zero;
			float has = now[at + 11];
			if (has >= 0f)
			{
				float x = trailing[at + 7];
				float y = trailing[at + 8];
				float z = trailing[at + 9];
				float w = trailing[at + 10];
				float m = Mathf.Sqrt(x * x + y * y + z * z + w * w);
				float on = has > 1f ? 1f : has;
				if (m > 1e-5f && on > 0.001f)
				{
					Quaternion turn = new Quaternion(x / m, y / m, z / m, w / m);
					k.finger = on * (turn * Vector3.forward);
					k.palm = on * (turn * Vector3.up);
				}
			}
			return k;
		}

		if (!ready)
		{
			Prepare();
		}
		if (clip != null)
		{
			ClipAt(t);
			return;
		}
		poseTime = t;
		if (animator == null)
		{
			Rest();
		}
		else
		{
			Fresh();
			RestPropsOfAct();
		}
		Sample(t, now);
		Sample(t - 0.07f, trailing);
		Vector3 spineTurn = V();
		Vector3 headTurn = V();
		ArmKey l = A();
		ArmKey r = A();
		for (int c = 0; c < 5; c++)
		{
			extraNow[c] = now[j++];
		}
		// the breath: the spine bends back a little, the head nods with it
		float b = breathDepth * Mathf.Sin(t / breath * Mathf.PI * 2f);
		Turn(spine, chest, spineTurn + new Vector3(b * -1.2f, 0f, 0f), 0.6f);
		Turn(neck, head, headTurn + new Vector3(b * 0.6f, 0f, 0f), 0.35f);
		if (IsMonster)
		{
			MonsterMotion(t);
		}
		LookOfAct(t, extraNow);
		if (armL != null)
		{
			Reach(armL, l);
		}
		if (armR != null)
		{
			Reach(armR, r);
		}
		HoldOfAct(t, extraNow);
		if (IsMonster)
		{
			MonsterFingers(t);
		}
		else
		{
			ApeFingers(t, extraNow);
		}
		if (animator != null)
		{
			Wrote();
		}
	}

	// The bones the Animator drives: what it put on them since we last wrote them, eased (two chained
	// exponential steps, 0.05 s) unless the last pose is more than 0.25 s away (then it snaps).
	// Leaves the bones at the eased Animator pose.
	private void Fresh()
	{
		if (driven == null)
		{
			List<Transform> list = new List<Transform>();
			list.Add(spine);
			list.Add(chest);
			list.Add(neck);
			list.Add(head);
			Arm[] arms = new Arm[] { armL, armR };
			for (int i = 0; i < arms.Length; i++)
			{
				Arm a = arms[i];
				if (a != null)
				{
					list.Add(a.upper);
					list.Add(a.lower);
					list.Add(a.hand);
				}
			}
			list.Add(FindBone("jaw"));
			MonsterDriven(list);
			list.RemoveAll(x => x == null);
			driven = list.ToArray();
			animated = new Quaternion[driven.Length];
			written = new Quaternion[driven.Length];
			for (int i = 0; i < driven.Length; i++)
			{
				Quaternion q = driven[i].localRotation;
				written[i] = q;
				animated[i] = q;
			}
		}
		float gap = poseTime - smoothAt;
		float dt = Mathf.Clamp(gap, 0f, 0.1f);
		bool going;
		float keep;
		if (smoothed == null)
		{
			smoothed = new Quaternion[driven.Length];
			halfway = new Quaternion[driven.Length];
			keep = Mathf.Exp(dt / -0.05f);
			going = false;
		}
		else
		{
			going = Mathf.Abs(gap) <= 0.25f;
			keep = Mathf.Exp(dt / -0.05f);
		}
		float step = 1f - keep;
		for (int i = 0; i < driven.Length; i++)
		{
			Quaternion q = driven[i].localRotation;
			if (Quaternion.Dot(q, written[i]) <= 0.999999f)
			{
				animated[i] = q;
			}
			halfway[i] = going ? Quaternion.Slerp(halfway[i], animated[i], step) : animated[i];
			smoothed[i] = going ? Quaternion.Slerp(smoothed[i], halfway[i], step) : animated[i];
			driven[i].localRotation = smoothed[i];
		}
		smoothAt = poseTime;
	}

	// What we left on the driven bones (to tell the Animator's next write from ours).
	private void Wrote()
	{
		if (driven == null)
		{
			return;
		}
		for (int i = 0; i < driven.Length; i++)
		{
			written[i] = driven[i].localRotation;
		}
	}

	// The figure back to its made pose (no Animator): sunk, the spine to the head, the arms, the
	// fingers and the act's props.
	private void Rest()
	{
		transform.localPosition = sunk;
		if (spine != null)
		{
			spine.localRotation = spineRest;
		}
		if (chest != null)
		{
			chest.localRotation = chestRest;
		}
		if (neck != null)
		{
			neck.localRotation = neckRest;
		}
		if (head != null)
		{
			head.localRotation = headRest;
		}
		RestArm(armL);
		RestArm(armR);
		RestFingers();
		RestPropsOfAct();
	}

	private static void RestArm(Arm a)
	{
		if (a == null)
		{
			return;
		}
		a.upper.localRotation = a.upperRest;
		a.lower.localRotation = a.lowerRest;
		a.hand.localRotation = a.handRest;
	}
}
