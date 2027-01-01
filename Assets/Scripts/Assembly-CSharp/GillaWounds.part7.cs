// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// This file: the wound work queue (waiting / busy / after), stepping the background crater and bone jobs onto the
// meshes, wound spots, and the crater set-up (Prep, BoneOf, UnderSkinAlong, FitToBody, Inward...).
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public partial class GillaWounds
{
	// The look for a torn-off piece: the first skin's materials picked by slot, with the flesh material last.
	public Material[] PieceLook(int[] slots, Material flesh)
	{
		Find();
		Open();
		Material[] shared = skins[0].sharedMaterials;
		Material[] result = new Material[slots.Length + 1];
		for (int i = 0; i < slots.Length; i++)
		{
			int slot = slots[i];
			result[i] = slot < shared.Length ? shared[slot] : flesh;
		}
		result[slots.Length] = flesh;
		return result;
	}

	// Wounds are still being made (busy bodies, or adds waiting their turn).
	public static bool Coming => busy.Count > 0 || waiting.Count > 0;

	// Anything at all still queued, including the "after" callbacks.
	public static bool Pending => busy.Count > 0 || waiting.Count > 0 || after.Count > 0;

	private static bool Waits(GillaWounds w)
	{
		foreach (var item in waiting)
		{
			if (item.on == w)
			{
				return true;
			}
		}
		return false;
	}

	// Runs the queued AddSoon calls (all of them, or only those for one body); with a budget it stops once this frame
	// has added enough.
	private static void AddWaiting(bool budget, GillaWounds only = null)
	{
		adding = true;
		int n = waiting.Count;
		if (n >= 1)
		{
			do
			{
				if (budget && AddedEnough)
				{
					break;
				}
				var item = waiting.Dequeue();
				if (!(item.on == null))
				{
					if (only != null && item.on != only)
					{
						waiting.Enqueue(item);
					}
					else
					{
						item.on.AddNow(item.section, item.point, item.radius, item.burst);
					}
				}
				n--;
			}
			while (n != 0);
		}
		adding = false;
	}

	// Calls `then` once every wound in flight is done: right away if nothing is queued, after finishing everything
	// now if there's no kill cam, otherwise from Pump once the queue empties.
	public static void ThenAll(Action then)
	{
		if (busy.Count == 0 && after.Count == 0 && waiting.Count == 0)
		{
			then();
			return;
		}
		if (KillCam.Local == null)
		{
			FinishAll();
			then();
			return;
		}
		after.Enqueue((then, Time.frameCount));
	}

	public static void Later(Action then)
	{
		if (KillCam.Local == null)
		{
			FinishAll();
			then();
			return;
		}
		after.Enqueue((then, Time.frameCount));
	}

	// Per frame: start waiting adds, step every busy body within the time budget, run one pending "open" action, and
	// when everything is idle run one queued "after" callback (at most one heavy thing per frame).
	public static void Pump()
	{
		if (waiting.Count >= 1)
		{
			AddWaiting(true);
		}
		putFor.Restart();
		for (int i = busy.Count; i > 0;)
		{
			i--;
			GillaWounds w = busy[i];
			if (w == null)
			{
				busy.RemoveAt(i);
			}
			else if (w.Step(true) && !Waits(w))
			{
				busy.RemoveAt(i);
			}
		}
		Opened();
		if (busy.Count != 0 || waiting.Count != 0)
		{
			return;
		}
		if (after.Count < 1)
		{
			return;
		}
		// An "after" callback waits at least one frame after it was queued.
		if (Time.frameCount <= after.Peek().frame)
		{
			return;
		}
		if (HeavyFrame == Time.frameCount)
		{
			return;
		}
		HeavyFrame = Time.frameCount;
		Run(after.Dequeue().then);
	}

	private static bool PutEnough(bool budget)
	{
		if (budget && putFor.IsRunning)
		{
			return putFor.Elapsed.TotalMilliseconds > 1.0;
		}
		return false;
	}

	// Runs the one pending "opening" action (a wound's then), marking this frame as heavy.
	private static void Opened()
	{
		if (opening != null)
		{
			Action then = opening;
			opening = null;
			HeavyFrame = Time.frameCount;
			Run(then);
		}
	}

	private static void Run(Action then)
	{
		try
		{
			then();
		}
		catch (Exception e)
		{
			Debug.LogException(e);
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Fresh()
	{
		busy.Clear();
		after.Clear();
		waiting.Clear();
		opening = null;
		addFrame = -1;
		adding = false;
	}

	// Finishes this body's wounds now, waiting on the background jobs (up to 8 rounds).
	public void Finish()
	{
		if (Waits(this))
		{
			AddWaiting(false, this);
		}
		if (busy.Contains(this))
		{
			for (int tries = 0; tries != 8; tries++)
			{
				bool done = Step(false);
				Opened();
				if (done)
				{
					break;
				}
				if (squashing != null)
				{
					foreach (var s in squashing)
					{
						if (s.made != null)
						{
							s.made.Wait();
						}
					}
				}
				foreach (Soon s in soons)
				{
					if (s.made != null)
					{
						s.made.Wait();
					}
				}
				if (breaking != null)
				{
					foreach (var b in breaking)
					{
						if (b.made != null)
						{
							b.made.Wait();
						}
					}
				}
			}
			busy.Remove(this);
		}
	}

	public static void FinishAll()
	{
		if (waiting.Count >= 1)
		{
			AddWaiting(false);
		}
		GillaWounds[] all = busy.ToArray();
		for (int i = 0; i < all.Length; i++)
		{
			GillaWounds w = all[i];
			if (w != null)
			{
				w.Finish();
			}
		}
		busy.Clear();
		while (after.Count > 0)
		{
			Run(after.Dequeue().then);
		}
	}

	// Marks the bones near a wound to be broken again.
	private void Mark(int wound)
	{
		float reach = wounds[wound].w * 1.5f * Mathf.Max(axes[wound].w, 1.4f);
		reach += reach;
		for (int i = breakable.Count - 1; i >= 0; i--)
		{
			Broken b = breakable[i];
			if (b.filter == null)
			{
				breakable.RemoveAt(i);
				continue;
			}
			Bounds box = BoneBounds(b.whole);
			box.Expand(reach);
			if (b.left != null)
			{
				Vector4 at = wounds[wound];
				if (!box.Contains(new Vector3(at.x, at.y, at.z)))
				{
					continue;
				}
			}
			if (!toBreak.Contains(b))
			{
				toBreak.Add(b);
			}
		}
	}

	// One step of this body's background work: puts finished squash jobs, starts/puts the bone-break jobs, then puts
	// the finished craters in order. True when nothing is left.
	private bool Step(bool budget)
	{
		if (squashing != null && squashing.TrueForAll(x => x.made.IsCompleted))
		{
			using (PutMark.Auto())
			{
				while (squashing.Count >= 1 && !PutEnough(budget))
				{
					var last = squashing[squashing.Count - 1];
					squashing.RemoveAt(squashing.Count - 1);
					if (last.made.IsFaulted)
					{
						Debug.LogException(last.made.Exception);
					}
					else
					{
						PutSquashed(last.b, last.made.Result);
					}
				}
			}
			if (squashing.Count < 1)
			{
				squashing = null;
			}
		}

		if (breaking != null)
		{
			if (breaking.TrueForAll(x => x.made.IsCompleted))
			{
				using (PutMark.Auto())
				{
					while (breaking.Count >= 1 && !PutEnough(budget))
					{
						var last = breaking[breaking.Count - 1];
						breaking.RemoveAt(breaking.Count - 1);
						if (last.made.IsFaulted)
						{
							Debug.LogException(last.made.Exception);
						}
						else if (last.b.filter != null && last.b.version == last.version)
						{
							BreakPut(last.b, last.made.Result);
						}
					}
				}
				if (breaking.Count == 0)
				{
					breaking = null;
					brokenUpTo = breakingUpTo;
				}
			}
		}
		else if (toBreak.Count < 1)
		{
			brokenUpTo = serials;
		}
		else
		{
			// Snapshot the wounds for the jobs.
			Vector4[] w = (Vector4[])wounds.Clone();
			Vector4[] ax = (Vector4[])axes.Clone();
			Vector4[] sd = (Vector4[])sides.Clone();
			int n = count;
			breaking = new List<(Broken b, int version, Task<BoneOut> made)>(toBreak.Count);
			foreach (Broken b in toBreak)
			{
				float gone = b.gone;
				float thick = b.thick;
				Vector4 cut = b.cut;
				Mesh m = b.whole;
				BoneShape known;
				lock (boneShapes)
				{
					boneShapes.TryGetValue(m, out known);
				}
				Task<BoneOut> made;
				if (known != null)
				{
					made = Task.Run(() => BreakMath(known, w, ax, sd, n, gone, thick, cut));
				}
				else
				{
					// The mesh arrays have to be read here on the main thread; the shape is worked out in the job.
					Vector3[] at = m.vertices;
					Vector3[] faces = m.normals;
					int[] corners = m.triangles;
					Bounds bounds = m.bounds;
					made = Task.Run(() => BreakMath(Shaped(m, at, faces, corners, bounds), w, ax, sd, n, gone, thick, cut));
				}
				breaking.Add((b, b.version, made));
			}
			toBreak.Clear();
			breakingUpTo = serials;
		}

		bool changed = false;
		for (int i = 0; i < soons.Count; i++)
		{
			if (PutEnough(budget))
			{
				break;
			}
			Soon s = soons[i];
			if (s.then != null)
			{
				// A wound with an "opening" action waits while another one is pending or a heavy thing ran this frame.
				if (opening != null)
				{
					continue;
				}
				if (budget && HeavyFrame == Time.frameCount)
				{
					continue;
				}
			}
			if (s.gone)
			{
				soons.RemoveAt(i);
				opening = s.then ?? opening;
				i--;
				if (s.burst)
				{
					Burst(s.section, s.point);
				}
				continue;
			}
			if (s.made != null && !s.made.IsCompleted)
			{
				continue;
			}
			if (s.serial > brokenUpTo)
			{
				continue;
			}
			soons.RemoveAt(i);
			opening = s.then ?? opening;
			i--;
			if (Gone(s.section) && !s.stump)
			{
				continue;
			}
			using (PutMark.Auto())
			{
				bool put;
				if (s.made == null)
				{
					put = true;
				}
				else if (s.made.IsFaulted)
				{
					Debug.LogException(s.made.Exception);
					put = false;
				}
				else
				{
					put = PutCrater(s.crater, s.made.Result);
				}
				if (put)
				{
					Draw(s.at, s.wound, s.axis, s.side);
					KnockOutEyes(s.section, s.at);
					if (s.burst)
					{
						Burst(s.section, s.point);
					}
					changed = true;
				}
			}
		}
		if (changed)
		{
			Uniforms();
		}
		if (soons.Count != 0 || breaking != null)
		{
			return false;
		}
		return toBreak.Count == 0;
	}

	// The small satellite spots round a wound (which = 0..2), placed by the wound's seed.
	private static Vector4 Spot(Vector4 w, Vector4 axis, Vector4 s, int which)
	{
		float k = which;
		float seed = s.w;
		float size = w.w;
		float dist = size * (Frac(seed * (k + 1f) * 1.37f) * 0.9f + 1.7f);
		float angle = k * 2.1f + seed * (k * 2.3f + 1.7f);
		float sin = Mathf.Sin(angle);
		float cos = Mathf.Cos(angle);
		Vector3 side = new Vector3(s.x, s.y, s.z);
		Vector3 across = Vector3.Cross(new Vector3(axis.x, axis.y, axis.z), side);
		Vector3 v = (side * cos + across * sin) * dist;
		return new Vector4(v.x, v.y, v.z, size * (Frac(seed * (k + 2f) * 2.11f) * 0.4f + 0.4f));

		static float Frac(float x)
		{
			return x - Mathf.Floor(x);
		}
	}

	public static int MeshesReady => carrying.Count;

	// Test: one wound on the chest, head and both arms.
	public void Practice()
	{
		Find();
		var spots = new (GoreSection section, Vector3 point)[4]
		{
			(GoreSection.Torso, new Vector3(0f, -0.08f, 0.14f)),
			(GoreSection.Head, new Vector3(0f, -0.12f, 0.33f)),
			(GoreSection.ArmL, new Vector3(-0.153f, 0.01f, 0.205f)),
			(GoreSection.ArmR, new Vector3(0.154f, 0.009f, 0.203f))
		};
		for (int i = 0; i < spots.Length; i++)
		{
			GoreSection section = spots[i].section;
			Add(section, NearestSkin(section, spots[i].point), -1f);
		}
	}

	// Which way a wound goes into the body: for head and chest towards the middle line (or the fitted limb's bone),
	// for limbs straight in against the skin.
	private Vector3 Inward(GoreSection section, Vector3 point)
	{
		Vector3 normal = SkinNormal(section, point);
		if ((byte)section > 1)
		{
			return -normal;
		}
		Vector3 target = section == GoreSection.Head
			? new Vector3(0f, -0.02f, 0.36f)
			: new Vector3(0f, 0.01f, Mathf.Clamp(point.z, 0.07f, 0.21f));
		if (fitted != null)
		{
			MonsterGore.Limb limb = LimbNear(section, point);
			if (limb != null)
			{
				ToSegment(point, limb.from, limb.to, out target);
			}
		}
		Vector3 toward = Vector3.Normalize(target - point);
		return Vector3.Normalize(toward - normal);
	}

	// The normal of the skin point nearest `point` on this section.
	private Vector3 SkinNormal(GoreSection section, Vector3 point)
	{
		string name = PartName(section);
		Vector3 best = Vector3.up;
		if (fitted != null)
		{
			Vector3[] verts = Vertices(fittedMesh);
			Vector3[] norms = Normals(fittedMesh);
			byte[] sectionOf = fitted.sectionOf;
			int[] pts = SkinPoints(fittedMesh, null);
			float nearest = float.MaxValue;
			for (int i = 0; i < pts.Length; i++)
			{
				int v = pts[i];
				if (sectionOf[v] != (byte)section)
				{
					continue;
				}
				float d = (verts[v] - point).sqrMagnitude;
				if (d < nearest)
				{
					best = norms[v];
					nearest = d;
				}
			}
			return best;
		}
		float near = float.MaxValue;
		foreach (var w in whole)
		{
			if (w.skin == null || w.mesh == null)
			{
				continue;
			}
			if (!w.skin.name.EndsWith(name))
			{
				continue;
			}
			Vector3[] verts = Vertices(w.mesh);
			Vector3[] norms = Normals(w.mesh);
			int[] pts = SkinPoints(w.mesh, w.mats);
			for (int i = 0; i < pts.Length; i++)
			{
				int v = pts[i];
				float d = (verts[v] - point).sqrMagnitude;
				if (d < near)
				{
					best = norms[v];
					near = d;
				}
			}
		}
		return best;
	}

	// Shrinks a wound's radius and length to fit inside the body at that spot.
	private void FitToBody(Vector3 point, Vector3 inward, ref float radius, ref float length)
	{
		float depth = ToOutside(point + inward * 0.002f, inward);
		Vector3 up = Mathf.Abs(inward.y) < 0.9f ? Vector3.up : Vector3.right;
		Vector3 side = Vector3.Normalize(Vector3.Cross(inward, up));
		Vector3 side2 = Vector3.Cross(inward, side);
		Vector3 mid = point + inward * Mathf.Min(depth * 0.5f, radius);
		float across = Mathf.Min(ToOutside(mid, side), ToOutside(mid, -side));
		float across2 = Mathf.Min(ToOutside(mid, side2), ToOutside(mid, -side2));
		float room = Mathf.Min(Mathf.Min(across, across2), depth);
		radius = Mathf.Max(Mathf.Min(radius, room * 0.75f), 0.006f);
		length = Mathf.Max(Mathf.Min(length, depth * 0.65f / (radius * 1.12f)), 0.6f);
	}

	// How far from `from` along `way` until the ray leaves the skin (back-facing hit), capped at 0.2.
	private float ToOutside(Vector3 from, Vector3 way)
	{
		float best = 0.2f;
		foreach (var w in whole)
		{
			Vector3[] verts = Vertices(w.mesh);
			int[] tris = SkinTriangles(w.mesh, w.mats);
			for (int i = 0; i < tris.Length; i += 3)
			{
				Vector3 a = verts[tris[i]];
				if ((a - from).sqrMagnitude > 0.08000001f)
				{
					continue;
				}
				Vector3 e1 = verts[tris[i + 1]] - a;
				Vector3 e2 = verts[tris[i + 2]] - a;
				if (Vector3.Dot(Vector3.Cross(e1, e2), way) <= 0f)
				{
					continue;
				}
				Vector3 p = Vector3.Cross(way, e2);
				float det = Vector3.Dot(e1, p);
				if (Mathf.Abs(det) < 1e-12f)
				{
					continue;
				}
				Vector3 s = from - a;
				float u = Vector3.Dot(s, p) / det;
				if (u < 0f || u > 1f)
				{
					continue;
				}
				Vector3 q = Vector3.Cross(s, e1);
				float v = Vector3.Dot(way, q) / det;
				if (v < 0f)
				{
					continue;
				}
				float t = Vector3.Dot(e2, q) / det;
				if (u + v <= 1f && t > 0.0005f && t < best)
				{
					best = t;
				}
			}
		}
		return best;
	}

	// Builds a 64x64 grid (across side/side2, 3 radii wide) of where the skin crosses the wound's axis, and returns a
	// lookup: how far a point is under the skin along the axis, -1..1 in radii (-1 = off the grid / no skin there).
	private static Func<Vector3, float> UnderSkinAlong(Skin[] skin, Vector3 from, Vector3 axis, Vector3 side, Vector3 side2, float radius, float pocket)
	{
		float half = radius * 3f;
		float size = (half + half) * 0.015625f;
		List<Vector2>[] grid = new List<Vector2>[4096];
		for (int s = 0; s < skin.Length; s++)
		{
			Bounds box = skin[s].box;
			Vector3 c = box.center - from;
			Vector3 e = box.extents;
			if (Mathf.Abs(Vector3.Dot(c, side)) - (Mathf.Abs(e.x * side.x) + Mathf.Abs(e.y * side.y) + Mathf.Abs(e.z * side.z)) > half)
			{
				continue;
			}
			if (Mathf.Abs(Vector3.Dot(c, side2)) - (Mathf.Abs(e.x * side2.x) + Mathf.Abs(e.y * side2.y) + Mathf.Abs(e.z * side2.z)) > half)
			{
				continue;
			}
			int[] tris = skin[s].tris;
			Vector3[] vs = skin[s].vs;
			for (int i = 0; i < tris.Length; i += 3)
			{
				Vector3 a = vs[tris[i]] - from;
				Vector3 b = vs[tris[i + 1]] - from;
				Vector3 cc = vs[tris[i + 2]] - from;
				float ua = Vector3.Dot(a, side);
				float ub = Vector3.Dot(b, side);
				float uc = Vector3.Dot(cc, side);
				float va = Vector3.Dot(a, side2);
				float vb = Vector3.Dot(b, side2);
				float vc = Vector3.Dot(cc, side2);
				float minU = Mathf.Min(Mathf.Min(ub, uc), ua);
				float maxU = Mathf.Max(Mathf.Max(ub, uc), ua);
				float minV = Mathf.Min(Mathf.Min(vb, vc), va);
				float maxV = Mathf.Max(Mathf.Max(vb, vc), va);
				if (maxU < -half || minU > half || maxV < -half || minV > half)
				{
					continue;
				}
				float det = (ub - ua) * (vc - va) - (uc - ua) * (vb - va);
				if (Mathf.Abs(det) < 1e-12f)
				{
					continue;
				}
				float sign = Vector3.Dot(Vector3.Cross(b - a, cc - a), axis) < 0f ? 1f : -1f;
				float da = Vector3.Dot(a, axis);
				float db = Vector3.Dot(b, axis);
				float dc = Vector3.Dot(cc, axis);
				int x1 = Mathf.Min(Mathf.FloorToInt((maxU + half) / size), 63);
				int y0 = Mathf.Max(Mathf.FloorToInt((minV + half) / size), 0);
				int y1 = Mathf.Min(Mathf.FloorToInt((maxV + half) / size), 63);
				int x0 = Mathf.Max(Mathf.FloorToInt((half + minU) / size), 0);
				for (int y = y0; y <= y1; y++)
				{
					for (int x = x0; x <= x1; x++)
					{
						float cu = (x + 0.5f) * size - half;
						float cv = (y + 0.5f) * size - half;
						float w0 = ((ub - cu) * (vc - cv) - (uc - cu) * (vb - cv)) / det;
						if (w0 < 0f)
						{
							continue;
						}
						float w1 = ((uc - cu) * (va - cv) - (ua - cu) * (vc - cv)) / det;
						if (w1 < 0f)
						{
							continue;
						}
						float w2 = 1f - w0 - w1;
						if (w2 < 0f)
						{
							continue;
						}
						int cell = y * 64 + x;
						List<Vector2> list = grid[cell];
						if (list == null)
						{
							list = new List<Vector2>(2);
							grid[cell] = list;
						}
						list.Add(new Vector2(da * w0 + db * w1 + dc * w2, sign));
					}
				}
			}
		}
		return delegate (Vector3 q)
		{
			Vector3 d = q - from;
			int y = Mathf.FloorToInt((half + Vector3.Dot(d, side2)) / size);
			if (y > 63)
			{
				return -1f;
			}
			int x = Mathf.FloorToInt((half + Vector3.Dot(d, side)) / size);
			if (x > 63 || (x | y) < 0)
			{
				return -1f;
			}
			List<Vector2> list = grid[x + y * 64];
			if (list == null)
			{
				return -1f;
			}
			float t = Vector3.Dot(d, axis);
			float above = float.MaxValue;
			float below = float.MaxValue;
			float nearest = float.MaxValue;
			float ahead = 0f;
			float behind = 0f;
			bool any = false;
			foreach (Vector2 h in list)
			{
				if (h.x > t)
				{
					if (h.y > 0f)
					{
						above = Mathf.Min(above, h.x - t);
					}
					ahead -= h.y;
				}
				else
				{
					if (h.y < 0f)
					{
						below = Mathf.Min(below, t - h.x);
					}
					behind += h.y;
					any = true;
				}
				nearest = Mathf.Min(nearest, Mathf.Abs(h.x - t));
			}
			if (!(behind > 0f) && !(any && ahead > 0f))
			{
				if (above + below < pocket)
				{
					float f = Mathf.Min(below, above) / radius;
					if (!(f >= 0f))
					{
						return 0f;
					}
					return f <= 1f ? f : 1f;
				}
				nearest = -nearest;
			}
			float r = nearest / radius;
			if (r < -1f)
			{
				return -1f;
			}
			return r <= 1f ? r : 1f;
		};
	}

	// The bone a wound at `middle` hangs off: the fitted limb's bone, or spine/head, or whichever arm bone is nearer.
	private (Transform, Matrix4x4) BoneOf(GoreSection section, Vector3 middle)
	{
		if (fitted != null)
		{
			MonsterGore.Limb limb = LimbNear(section, middle) ?? fitted.limbs[0];
			var found = bones[limb.bone];
			return (found.bone, found.bind);
		}
		string name = null;
		if (section == GoreSection.Torso)
		{
			name = "spine";
		}
		else if (section == GoreSection.Head)
		{
			name = "head";
		}
		if (name != null)
		{
			var found = bones.ContainsKey(name) ? bones[name] : bones["spine"];
			return (found.bone, found.bind);
		}
		string suffix = section == GoreSection.ArmL ? "_L" : "_R";
		var upper = bones["upperarm" + suffix];
		var lower = bones["lowerarm" + suffix];
		Vector3 a = upper.bind.inverse.MultiplyPoint3x4(lower.bone.localPosition * 0.5f) - middle;
		Vector3 b = lower.bind.inverse.MultiplyPoint3x4(Vector3.up * 0.09f) - middle;
		var pick = a.sqrMagnitude >= b.sqrMagnitude ? lower : upper;
		return (pick.bone, pick.bind);
	}

	// Builds and puts one crater right away (no background job).
	private void Wall(int w, GoreSection section)
	{
		CraterIn c = Prep(w, section);
		if (c != null)
		{
			CraterOut o = Crater(c);
			PutCrater(c, o);
		}
	}

	// Gathers everything the crater job needs for wound slot `w` (main-thread data: bones, skin copies, lump mesh).
	private CraterIn Prep(int w, GoreSection section)
	{
		GillaGoreAssets a = Assets;
		if (a == null || a.lump == null)
		{
			return null;
		}
		Vector4 wound = wounds[w];
		Vector4 ax = axes[w];
		var found = BoneOf(section, new Vector3(wound.x, wound.y, wound.z));
		if (found.Item1 == null)
		{
			return null;
		}
		CraterIn c = new CraterIn();
		c.bone = found.Item1;
		c.w = w;
		c.section = section;
		c.middle = new Vector3(wound.x, wound.y, wound.z);
		c.axis = new Vector3(ax.x, ax.y, ax.z);
		c.radius = wound.w;
		c.length = ax.w;
		float under = wound.w * ax.w * 0.12f;
		c.bind = found.Item2;
		c.openingAt = c.middle - c.axis * under;
		Vector4 sd = sides[w];
		c.side = new Vector3(sd.x, sd.y, sd.z);
		c.side2 = Vector3.Cross(c.axis, c.side);
		c.shape = sides[w].w;
		c.pocket = section == GoreSection.Head ? wound.w * 0.7f : 0f;
		c.thin = c.shape < 0f ? 3f : 1f;
		if (fitted != null && stumps[w])
		{
			c.cut = cuts[(int)section];
			string key = section == GoreSection.ArmL ? "upperarm_L" : "upperarm_R";
			if (bones.TryGetValue(key, out var arm))
			{
				c.bone = arm.bone;
				c.bind = arm.bind;
			}
		}
		c.skin = new Skin[whole.Count];
		for (int i = 0; i < whole.Count; i++)
		{
			var entry = whole[i];
			Skin s = new Skin();
			s.vs = Vertices(entry.mesh);
			s.tris = SkinTriangles(entry.mesh, entry.mats);
			s.box = Box(entry.mesh);
			c.skin[i] = s;
		}
		if (a.chunk != null && a.chunk.isReadable)
		{
			if (lumpFrom != a.chunk)
			{
				lumpAt = a.chunk.vertices;
				lumpTris = a.chunk.triangles;
				lumpFrom = a.chunk;
			}
			c.lump = lumpAt;
			c.lumpTris = lumpTris;
		}
		if (fitted == null || !stumps[w])
		{
			c.other = BendsWith(section, c.openingAt, wound.w * 3f, ref c.bone, ref c.bind, out c.otherBind, out c.places);
		}
		return c;
	}
}
