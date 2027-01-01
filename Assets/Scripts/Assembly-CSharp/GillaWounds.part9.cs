// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// This file: broken bones (BreakBones / Break / BreakMath / BreakPut), wound-shape maths (OutOf, WobbleOf, Jag,
// Lumps), the bone-shape cache (ShapeOf / WillShape / Shaped / ShapeFrom / BoneBounds), Burst, Chunks and Clear.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaWounds
{
	// Breaks every bone near wound `wound`; bones not broken yet are always rebuilt.
	private void BreakBones(int wound)
	{
		if (breakable.Count < 1)
		{
			return;
		}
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
			if (b.left == null || box.Contains((Vector3)wounds[wound]))
			{
				Break(b);
			}
		}
	}

	private void Break(Broken b)
	{
		BoneShape s = ShapeOf(b.whole);
		BoneOut o = BreakMath(s, wounds, axes, sides, count, b.gone, b.thick, b.cut);
		BreakPut(b, o);
	}

	// Which bone triangles stay (state 1) or go (state 2) around the wounds, then the kept mesh plus the broken
	// rim walls (when thick > 0). Runs off the main thread.
	private static BoneOut BreakMath(BoneShape s, Vector4[] wounds, Vector4[] axes, Vector4[] sides, int count, float gone, float thick, Vector4 cut)
	{
		int n = s.middles.Length;
		bool noCut = cut == Vector4.zero;
		byte[] state = new byte[n];
		byte[] nearest = new byte[n];
		float[] dist = new float[n];

		float OutOfWound(Vector3 p, int i)
		{
			return OutOf(p, wounds[i], axes[i], sides[i]);
		}

		for (int t = 0; t < n; t++)
		{
			if (count < 1)
			{
				continue;
			}
			float best = 1.5f;
			int bi = -1;
			for (int w = 0; w < count; w++)
			{
				if (wounds[w].w < 0.001f)
				{
					continue;
				}
				Vector3 m = s.middles[t];
				float reach = wounds[w].w * 1.5f * Mathf.Max(axes[w].w, 1.4f);
				Vector3 d = m - (Vector3)wounds[w];
				if (d.sqrMagnitude > reach * reach)
				{
					continue;
				}
				float ow = OutOfWound(m, w);
				if (ow < best)
				{
					best = ow;
					bi = w;
				}
			}
			if (bi < 0)
			{
				continue;
			}
			nearest[t] = (byte)bi;
			dist[t] = best;
			byte st;
			if (!noCut)
			{
				Vector3 m = s.middles[t];
				float jag = Jag(m, wounds[bi].w);
				float along = cut.x * m.x + cut.y * m.y + cut.z * m.z + jag * wounds[bi].w * 0.35f;
				st = along > cut.w ? (byte)2 : (byte)1;
			}
			else if (best <= 0.4f)
			{
				st = 2;
			}
			else
			{
				float jag = Jag(s.middles[t], wounds[bi].w);
				st = best / gone + jag >= 1f ? (byte)1 : (byte)2;
			}
			state[t] = st;
		}

		// slivers: a kept triangle with fewer than two kept / open neighbours goes too (two passes)
		for (int pass = 0; pass < 2; pass++)
		{
			for (int t = 0; t < n; t++)
			{
				if (state[t] != 1)
				{
					continue;
				}
				int open = 0;
				for (int e = 0; e < 3; e++)
				{
					int nb = s.across[t * 3 + e];
					if (nb < 0 || state[nb] != 2)
					{
						open++;
					}
				}
				if (open < 2)
				{
					state[t] = 2;
				}
			}
		}

		// keep only kept pieces still joined to the far-off (or cut-side) part of the bone
		bool[] reached = new bool[n];
		Stack<int> stack = new Stack<int>();
		for (int t = 0; t < n; t++)
		{
			if (state[t] == 1 && (!noCut || dist[t] > 1.25f))
			{
				reached[t] = true;
				stack.Push(t);
			}
		}
		while (stack.Count > 0)
		{
			int t = stack.Pop();
			for (int e = 0; e < 3; e++)
			{
				int nb = s.across[t * 3 + e];
				if (nb >= 0 && state[nb] == 1 && !reached[nb])
				{
					reached[nb] = true;
					stack.Push(nb);
				}
			}
		}
		for (int t = 0; t < n; t++)
		{
			if (state[t] == 1 && !reached[t])
			{
				state[t] = 2;
			}
		}

		List<Vector3> verts = new List<Vector3>();
		List<Vector3> faces = new List<Vector3>();
		List<Vector2> uv = new List<Vector2>();
		List<Vector4> opening = new List<Vector4>();
		List<Vector2> depth = new List<Vector2>();
		List<Vector3> wayOut = new List<Vector3>();
		List<int> index = new List<int>();

		int Put(Vector3 at, Vector3 face, int w, float isBreak, float byBreak)
		{
			Vector4 wo = wounds[w];
			Vector4 ax = axes[w];
			verts.Add(at);
			faces.Add(face);
			uv.Add(new Vector2(isBreak, byBreak));
			float under = wo.w * ax.w * 0.12f;
			opening.Add(new Vector4(wo.x - ax.x * under, wo.y - ax.y * under, wo.z - ax.z * under, wounds[w].w));
			float d = ((at.x - wo.x) * ax.x + (at.y - wo.y) * ax.y + (at.z - wo.z) * ax.z + under) / (wo.w * ax.w * 1.12f);
			d = d < 0f ? 0f : (d > 1f ? 1f : d);
			depth.Add(new Vector2(d, OutOfWound(at, w)));
			wayOut.Add(new Vector3(-ax.x, -ax.y, -ax.z));
			return verts.Count - 1;
		}

		// points on the border between kept and gone
		bool[] edge = new bool[s.points];
		for (int t = 0; t < n; t++)
		{
			if (state[t] != 1)
			{
				continue;
			}
			for (int e = 0; e < 3; e++)
			{
				int nb = s.across[t * 3 + e];
				if (nb >= 0 && state[nb] == 2)
				{
					edge[s.point[s.corners[t * 3 + e]]] = true;
					int e2 = e == 2 ? 0 : e + 1;
					edge[s.point[s.corners[t * 3 + e2]]] = true;
				}
			}
		}

		int[] map = new int[s.points];
		for (int i = 0; i < map.Length; i++)
		{
			map[i] = -1;
		}

		for (int t = 0; t < n; t++)
		{
			if (state[t] != 1)
			{
				continue;
			}
			for (int e = 0; e < 3; e++)
			{
				int c = s.corners[t * 3 + e];
				int p = s.point[c];
				int v = map[p];
				if (v < 0)
				{
					v = Put(s.at[c], s.faces[c], nearest[t], 0f, edge[p] ? 1f : 0f);
					map[p] = v;
				}
				index.Add(v);
			}
			if (thick <= 0f)
			{
				continue;
			}
			// the broken rim: a wall `thick` deep along each kept/gone border edge
			for (int e = 0; e < 3; e++)
			{
				int nb = s.across[t * 3 + e];
				if (nb < 0 || state[nb] != 2)
				{
					continue;
				}
				int e2 = e == 2 ? 0 : e + 1;
				int a = s.corners[t * 3 + e];
				int b = s.corners[t * 3 + e2];
				Vector3 pa = s.at[a];
				Vector3 pb = s.at[b];
				Vector3 na = s.faces[a].normalized;
				Vector3 nbn = s.faces[b].normalized;
				Vector3 along = pb - pa;
				Vector3 side = Vector3.Cross(along, s.faces[a] + s.faces[b]).normalized;
				if (Vector3.Dot(side, s.middles[t] - (pa + pb) * 0.5f) < 0f)
				{
					side = -side;
				}
				int w = nearest[t];
				int i0 = Put(pa, side, w, 1f, 1f);
				int i1 = Put(pb, side, w, 1f, 1f);
				Vector3 pb2 = pb - nbn * thick;
				int i2 = Put(pb2, side, w, 1f, 1f);
				Vector3 pa2 = pa - na * thick;
				int i3 = Put(pa2, side, w, 1f, 1f);
				// RECOVERY: unsure — the winding test and index order are read from a garbled ISIL stretch
				bool up = Vector3.Dot(Vector3.Cross(along, pb2 - pa), side) > 0f;
				index.Add(i0);
				index.Add(up ? i1 : i2);
				index.Add(up ? i2 : i1);
				index.Add(i0);
				index.Add(up ? i2 : i3);
				index.Add(up ? i3 : i2);
			}
		}

		BoneOut o = new BoneOut();
		o.verts = verts;
		o.faces = faces;
		o.wayOut = wayOut;
		o.uv = uv;
		o.depth = depth;
		o.opening = opening;
		o.index = index;
		return o;
	}

	private void BreakPut(Broken b, BoneOut o)
	{
		Mesh mesh = new Mesh();
		mesh.name = "Gore_Bone";
		mesh.SetVertices(o.verts);
		mesh.SetNormals(o.faces);
		mesh.SetUVs(0, o.uv);
		mesh.SetUVs(1, o.opening);
		mesh.SetUVs(2, o.depth);
		mesh.SetUVs(3, o.wayOut);
		mesh.SetTriangles(o.index, 0);
		mesh.RecalculateBounds();
		Mesh kept = ShortOfCut(b.section, mesh);
		if (b.left != null)
		{
			wallMeshes.Remove(b.left);
			UnityEngine.Object.Destroy(b.left);
		}
		wallMeshes.Add(kept);
		b.left = kept;
		b.version++;
		b.filter.sharedMesh = kept;
		Renderer r;
		if (b.filter.TryGetComponent<Renderer>(out r))
		{
			r.enabled = true;
		}
	}

	public void HoleOf(int i, out Vector3 hole, out Vector3 wayOut, out float across)
	{
		Vector4 axis = axes[i];
		Transform t = walls[i].transform;
		float back = wounds[i].w * axes[i].w * 0.12f;
		Vector3 at = new Vector3(wounds[i].x - axis.x * back, wounds[i].y - axis.y * back, wounds[i].z - axis.z * back);
		hole = t.TransformPoint(at);
		wayOut = t.TransformDirection(new Vector3(-axis.x, -axis.y, -axis.z)).normalized;
		// RECOVERY: unsure — which lossyScale component the ISIL multiplies by is unclear; x as before
		across = wounds[i].w * t.lossyScale.x;
	}

	// How many triangles of the broken bones are still within `much` of a wound.
	public int BoneLeftIn(float much)
	{
		int found = 0;
		foreach (Broken b in breakable)
		{
			if (b.left == null)
			{
				continue;
			}
			Vector3[] vs = b.left.vertices;
			int[] tris = b.left.triangles;
			for (int k = 0; k < tris.Length; k += 3)
			{
				Vector3 p = (vs[tris[k]] + vs[tris[k + 1]] + vs[tris[k + 2]]) / 3f;
				for (int w = 0; w < count; w++)
				{
					if (wounds[w].w < 0.001f)
					{
						continue;
					}
					if (OutOf(p, w) < much)
					{
						found++;
						break;
					}
				}
			}
		}
		return found;
	}

	private float OutOf(Vector3 p, int i)
	{
		return OutOf(p, wounds[i], axes[i], sides[i]);
	}

	// How far p is outside a wound, in wound radii (1 = on its wobbly rim). side.w < 0 squashes it 3:1.
	internal static float OutOf(Vector3 p, Vector4 wound, Vector4 way, Vector4 side)
	{
		float dx = p.x - wound.x;
		float dy = p.y - wound.y;
		float dz = p.z - wound.z;
		float along = dx * way.x + dy * way.y + dz * way.z;
		float cx = way.y * side.z - way.z * side.y;
		float cy = way.z * side.x - way.x * side.z;
		float cz = way.x * side.y - way.y * side.x;
		dx -= way.x * along;
		dy -= way.y * along;
		dz -= way.z * along;
		float across = side.x * dx + side.y * dy + side.z * dz;
		float up = (side.w < 0f ? 3f : 1f) * (cx * dx + cy * dy + cz * dz);
		float wob = WobbleOf(Mathf.Atan2(up, across), side.w);
		float l = along / way.w;
		return Mathf.Sqrt(l * l + (across * across + up * up) / (wob * wob)) / wound.w;
	}

	public void Holes(out Vector4[] holes, out Vector4[] ways, out Vector4[] holeSides, out int many)
	{
		holes = (Vector4[])wounds.Clone();
		ways = (Vector4[])axes.Clone();
		holeSides = (Vector4[])sides.Clone();
		many = count;
	}

	public Vector3 PlusX()
	{
		Find();
		(Transform bone, Matrix4x4 bind) spine = bones["spine"];
		Vector3 v = spine.bind.MultiplyVector(Vector3.right);
		return spine.bone.TransformVector(v).normalized;
	}

	private static float WobbleOf(float round, float shape)
	{
		float much = shape < 0f ? 0.35f : 1f;
		float a = Mathf.Sin(round + round + shape);
		float b = Mathf.Sin(round * 3f + shape * 2.1f);
		float c = Mathf.Sin(round * 5f + shape * 3.7f);
		float d = Mathf.Sin(round * 7f + shape * 5.3f);
		float e = Mathf.Sin(round * 11f + shape * 7.9f);
		float f = Mathf.Sin(round * 17f + shape * 11.1f);
		return much * (f * 0.014f + (e * 0.022f + (d * 0.035f + (c * 0.05f + (a * 0.16f + b * 0.1f))))) + 1f;
	}

	internal static float Jag(Vector3 p, float radius)
	{
		float big = Lumps(p / (radius * 0.55f));
		float small = Lumps(p / (radius * 0.22f) + Vector3.one * 17.3f);
		return (big - 0.5f) * 0.9f + (small - 0.5f) * 0.5f;
	}

	// Smooth value noise in [0,1]: a hashed lattice, smoothstepped and blended.
	internal static float Lumps(Vector3 p)
	{
		int x = (int)Math.Floor(p.x);
		int y = (int)Math.Floor(p.y);
		int z = (int)Math.Floor(p.z);
		float fx = p.x - x;
		float fy = p.y - y;
		float fz = p.z - z;
		fx = Mathf.Clamp01(fx * fx * (3f - (fx + fx)));
		fy = Mathf.Clamp01(fy * fy * (3f - (fy + fy)));
		fz = Mathf.Clamp01(fz * fz * (3f - (fz + fz)));

		float At(int i, int j, int k)
		{
			uint h = unchecked((uint)((x + i) * 0x466F45D) ^ (uint)((y + j) * 0x127409F) ^ (uint)((z + k) * 0x4F9FFB7));
			h ^= h >> 13;
			h = unchecked(h * 0x4BF19F61);
			return ((h & 0xFFFF) ^ (h >> 16)) / 65535f;
		}

		float x00 = At(0, 0, 0) + (At(1, 0, 0) - At(0, 0, 0)) * fx;
		float x10 = At(0, 1, 0) + (At(1, 1, 0) - At(0, 1, 0)) * fx;
		float x01 = At(0, 0, 1) + (At(1, 0, 1) - At(0, 0, 1)) * fx;
		float x11 = At(0, 1, 1) + (At(1, 1, 1) - At(0, 1, 1)) * fx;
		float y0 = x00 + (x10 - x00) * fy;
		float y1 = x01 + (x11 - x01) * fy;
		return y0 + (y1 - y0) * fz;
	}

	internal static BoneShape ShapeOf(Mesh m)
	{
		lock (boneShapes)
		{
			BoneShape known;
			if (boneShapes.TryGetValue(m, out known))
			{
				return known;
			}
		}
		return Shaped(m, m.vertices, m.normals, m.triangles, m.bounds);
	}

	// Reads the mesh (main thread) when its shape isn't known yet, so it can be shaped off-thread.
	internal static bool WillShape(Mesh m, out Vector3[] at, out Vector3[] faces, out int[] corners, out Bounds bounds)
	{
		faces = null;
		at = null;
		corners = null;
		bounds = default(Bounds);
		lock (boneShapes)
		{
			if (boneShapes.ContainsKey(m))
			{
				return false;
			}
		}
		at = m.vertices;
		faces = m.normals;
		corners = m.triangles;
		bounds = m.bounds;
		return true;
	}

	private static Bounds BoneBounds(Mesh m)
	{
		lock (boneShapes)
		{
			BoneShape known;
			if (boneShapes.TryGetValue(m, out known) && known != null)
			{
				return known.bounds;
			}
		}
		return m.bounds;
	}

	internal static BoneShape Shaped(Mesh m, Vector3[] at, Vector3[] faces, int[] corners, Bounds bounds)
	{
		BoneShape shape = ShapeFrom(at, faces, corners, bounds);
		lock (boneShapes)
		{
			boneShapes[m] = shape;
		}
		return shape;
	}

	// Welds points (1/50000 grid), finds each triangle's middle and its neighbour across each edge.
	private static BoneShape ShapeFrom(Vector3[] at, Vector3[] faces, int[] corners, Bounds bounds)
	{
		BoneShape shape = new BoneShape();
		shape.at = at;
		shape.faces = faces;
		shape.corners = corners;
		shape.bounds = bounds;
		shape.point = new int[at.Length];
		Dictionary<Vector3Int, int> weld = new Dictionary<Vector3Int, int>();
		for (int i = 0; i < at.Length; i++)
		{
			Vector3Int key = new Vector3Int(
				(int)Math.Round((double)(at[i].x * 50000f)),
				(int)Math.Round((double)(at[i].y * 50000f)),
				(int)Math.Round((double)(at[i].z * 50000f)));
			int id;
			if (!weld.TryGetValue(key, out id))
			{
				id = weld.Count;
				weld[key] = id;
			}
			shape.point[i] = id;
		}
		shape.points = weld.Count;

		int len = corners.Length;
		int tris = len / 3;
		shape.middles = new Vector3[tris];
		shape.across = new int[tris * 3];
		Dictionary<long, int> open = new Dictionary<long, int>();
		if (len >= 3)
		{
			for (int t = 0; t < tris; t++)
			{
				int a = corners[t * 3];
				int b = corners[t * 3 + 1];
				int c = corners[t * 3 + 2];
				shape.middles[t] = (at[a] + at[b] + at[c]) / 3f;
				for (int e = 0; e < 3; e++)
				{
					int k = t * 3 + e;
					int e2 = e == 2 ? 0 : e + 1;
					int p1 = shape.point[corners[k]];
					int p2 = shape.point[corners[t * 3 + e2]];
					int lo = p1 < p2 ? p1 : p2;
					int hi = p1 > p2 ? p1 : p2;
					shape.across[k] = -1;
					long key = ((long)lo << 32) | (uint)hi;
					int other;
					if (open.TryGetValue(key, out other))
					{
						shape.across[k] = other / 3;
						shape.across[other] = t;
						open.Remove(key);
					}
					else
					{
						open[key] = k;
					}
				}
			}
		}
		return shape;
	}

	// A punch-through: blood spray from the wound, flung chunks and chips, the punch sound.
	public void Burst(GoreSection section, Vector3 point)
	{
		using (BurstMark.Auto())
		{
			Find();
			if (copy != null)
			{
				if (!copy.spawnPieces)
				{
					return;
				}
			}
			else if (fitted == null && corpse == null)
			{
				return;
			}
			if (Gone(section))
			{
				return;
			}
			(Transform, Matrix4x4) found = BoneOf(section, point);
			Transform bone = found.Item1;
			Matrix4x4 bind = found.Item2;
			if (bone == null)
			{
				return;
			}

			Vector3 at = bone.TransformPoint(bind.MultiplyPoint3x4(point));
			Vector3 inner = point + Inward(section, point) * 0.02f;
			Vector3 innerAt = bone.TransformPoint(bind.MultiplyPoint3x4(inner));
			Vector3 outward = (at - innerAt).normalized;

			Material blood = Assets != null && Assets.spray != null ? Assets.spray : (copy != null ? copy.bloodMaterial : null);
			AudioClip[] clips;
			if (Assets != null && Assets.punchSounds != null && Assets.punchSounds.Length != 0)
			{
				clips = Assets.punchSounds;
			}
			else
			{
				clips = copy != null ? copy.tearSounds : null;
			}

			float scale = 1f;
			if (fitted != null)
			{
				float s = bone.lossyScale.x / fitted.units / 1.8f;
				scale = s < 0.5f ? 0.5f : (s > 3f ? 3f : s);
			}

			// your own head: just the sound, no spray in your face
			if (section == GoreSection.Head)
			{
				GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
				if (player != null && transform.IsChildOf(player.transform))
				{
					Sfx.Play(clips, at, 1f, 0.93f, 1.07f);
					return;
				}
			}

			if (blood != null)
			{
				Transform t = new GameObject("WoundBlood").transform;
				t.SetParent(bone, true);
				t.position = at;
				Blood.Punch(t, (outward + Vector3.up * 0.15f).normalized, blood);
				UnityEngine.Object.Destroy(t.gameObject, 5f);
			}

			GillaGoreAssets a = Assets;
			if (a != null && a.chunk != null)
			{
				Chunks(at, outward, a.chunk, a.chunkMaterial, 11, scale * 0.009f, scale * 0.028f, 1f, 38f);
				if (a.chipMaterial != null)
				{
					Chunks(at, outward, a.chunk, a.chipMaterial, 5, scale * 0.009f, scale * 0.012f, 1.25f, 38f);
				}
			}
			Sfx.Play(clips, at, 1f, 0.93f, 1.07f);
		}
	}

	// Gore chunks flung from a wound: a one-shot mesh particle burst that tumbles, bounces and is gone in 5 s.
	public static void Chunks(Vector3 at, Vector3 outward, Mesh looks, Material material, int many, float smallest, float biggest, float fast, float spread = 38f)
	{
		float share = Blood.Share(many);
		if (share <= 0f)
		{
			return;
		}
		int n = (int)Math.Round((double)(share * many));
		if (n <= 1)
		{
			n = 1;
		}

		GameObject go = new GameObject("GoreChunks");
		go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(outward, Vector3.up));
		MirrorSurface.Loose(go);
		ParticleSystem ps = go.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

		ParticleSystem.MainModule main = ps.main;
		main.duration = 0.2f;
		main.loop = false;
		main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
		main.startSpeed = new ParticleSystem.MinMaxCurve(fast * 1.2f, fast * 4.2f);
		main.startSize = new ParticleSystem.MinMaxCurve(smallest, biggest);
		main.startRotation3D = true;
		ParticleSystem.MinMaxCurve spin = new ParticleSystem.MinMaxCurve(0f, 6.283185f);
		main.startRotationZ = spin;
		main.startRotationY = spin;
		main.startRotationX = spin;
		main.gravityModifier = 1.1f;
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.maxParticles = n;

		ParticleSystem.EmissionModule emission = ps.emission;
		emission.rateOverTime = 0f;
		emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)n) });

		ParticleSystem.ShapeModule shape = ps.shape;
		shape.shapeType = ParticleSystemShapeType.Cone;
		shape.angle = spread;
		shape.radius = 0.03f;

		ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
		rot.enabled = true;
		rot.separateAxes = true;
		ParticleSystem.MinMaxCurve turn = new ParticleSystem.MinMaxCurve(-8f, 8f);
		rot.z = turn;
		rot.y = turn;
		rot.x = turn;

		ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
		size.enabled = true;
		size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));

		ParticleSystem.CollisionModule collision = ps.collision;
		collision.enabled = true;
		collision.type = ParticleSystemCollisionType.World;
		collision.mode = ParticleSystemCollisionMode.Collision3D;
		collision.quality = ParticleSystemCollisionQuality.Medium;
		collision.collidesWith = -5893;
		collision.enableDynamicColliders = false;
		collision.dampen = 0.75f;
		collision.bounce = 0.12f;
		collision.lifetimeLoss = 0f;

		ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
		renderer.renderMode = ParticleSystemRenderMode.Mesh;
		renderer.mesh = looks;
		renderer.sharedMaterial = material;
		renderer.shadowCastingMode = ShadowCastingMode.Off;
		renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
		ps.Play();
		UnityEngine.Object.Destroy(go, 5f);
	}

	// Heals everything: ends cuts and carving, drops wounds, bones, walls and pieces, gives the skins back.
	public void Clear()
	{
		EndKerfs();
		EndCarve();
		had.Clear();
		soons.Clear();
		toBreak.Clear();
		breaking = null;
		squashing = null;
		breakingUpTo = serials;
		brokenUpTo = serials;
		busy.Remove(this);
		Array.Clear(drawnOn, 0, 6);
		count = 0;

		foreach ((Transform eye, Vector3 was) e in eyesOut)
		{
			if (e.eye != null)
			{
				e.eye.localScale = e.was;
			}
		}
		eyesOut.Clear();

		foreach (Material m in skinMats)
		{
			if (!IsCaps(m))
			{
				Unwound(m);
			}
		}
		skinMats.Clear();

		if (boneMat != null)
		{
			UnityEngine.Object.Destroy(boneMat);
		}
		if (gutMat != null)
		{
			UnityEngine.Object.Destroy(gutMat);
		}
		if (wallMat != null)
		{
			UnityEngine.Object.Destroy(wallMat);
		}
		wallMat = null;
		gutMat = null;
		boneMat = null;

		foreach (Mesh m in wallMeshes)
		{
			if (m != null)
			{
				UnityEngine.Object.Destroy(m);
			}
		}
		wallMeshes.Clear();

		foreach ((GameObject go, GoreSection section) p in pieces)
		{
			if (p.go != null)
			{
				UnityEngine.Object.Destroy(p.go);
			}
		}
		pieces.Clear();
		breakable.Clear();

		Array.Clear(showing, 0, showing.Length);
		Array.Clear(armOff, 0, armOff.Length);
		Array.Clear(cuts, 0, cuts.Length);

		foreach ((SkinnedMeshRenderer skin, Mesh mesh, Material[] mats) w in whole)
		{
			if (w.skin == null)
			{
				continue;
			}
			w.skin.sharedMesh = w.mesh;
			w.skin.sharedMaterials = w.mats;
			if (w.mats == null)
			{
				continue;
			}
			for (int i = 0; i < w.mats.Length; i++)
			{
				if (w.mats[i] == null)
				{
					Debug.LogWarning("[GillaWounds] " + name + "'s " + w.skin.name + " made whole with a material that's gone");
					break;
				}
			}
		}
		whole.Clear();
		ForgetCrushed();

		foreach (Material m in wounded.Values)
		{
			if (m != null)
			{
				UnityEngine.Object.Destroy(m);
			}
		}
		wounded.Clear();
		hurt = false;
		if (copy != null)
		{
			copy.SetCaps();
		}
	}
}
