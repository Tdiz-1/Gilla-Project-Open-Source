// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// This part: getting a carve ready off the main thread (PrepCarve, the skins it reads, the flesh that closes cuts),
// the "is this point under the skin" depth test (CarveDepth / CarveDepth3), and the wall mesher (CarveWalls).
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public partial class GillaWounds
{
	// A 2D bucket grid of the skin's triangles, seen down one axis. Vote casts a line along that axis through a point
	// and counts the skin it crosses on either side, to tell whether the point is inside the body.
	private sealed class CarveDepth
	{
		private readonly Vector3 from;

		private readonly Vector3 axis;

		private readonly Vector3 side;

		private readonly Vector3 side2;

		private readonly float half;

		private readonly float size;

		private readonly int cells;

		private readonly int[] start;

		private readonly int[] items;

		private readonly Skin[] skin;

		private readonly Vector3[][] across;

		public int Used
		{
			get
			{
				int used = 0;
				for (int i = 0; i < across.Length; i++)
				{
					if (across[i] != null)
					{
						used++;
					}
				}
				return used;
			}
		}

		public CarveDepth(Skin[] skin, bool[] off, Vector3 from, Vector3 axis, Vector3 extents, float size)
		{
			this.skin = skin;
			this.from = from;
			float mag = Mathf.Sqrt(axis.x * axis.x + axis.y * axis.y + axis.z * axis.z);
			this.axis = mag > 1E-05f ? axis / mag : Vector3.zero;
			Vector3 other = Mathf.Abs(this.axis.x) < 0.9f ? Vector3.right : Vector3.up;
			Vector3 s = Vector3.Cross(this.axis, other);
			float sm = Mathf.Sqrt(s.x * s.x + s.y * s.y + s.z * s.z);
			side = sm > 1E-05f ? s / sm : Vector3.zero;
			side2 = Vector3.Cross(this.axis, side);
			float cellSize = Mathf.Max(size, 1E-05f);
			float alongSide = Mathf.Abs(extents.x * side.x) + Mathf.Abs(extents.y * side.y) + Mathf.Abs(extents.z * side.z);
			float alongSide2 = Mathf.Abs(extents.x * side2.x) + Mathf.Abs(extents.y * side2.y) + Mathf.Abs(extents.z * side2.z);
			half = (alongSide > alongSide2 ? alongSide : alongSide2) + (size + size);
			int n = (int)Mathf.Ceil((half + half) / cellSize);
			n = n < 192 ? n : 192;
			n = n > 8 ? n : 8;
			cells = n;
			this.size = (half + half) / n;

			across = new Vector3[skin.Length][];
			for (int i = 0; i < skin.Length; i++)
			{
				if (!off[i] && skin[i].vs != null && skin[i].tris != null)
				{
					// Skip skins whose box can't reach the grid.
					Vector3 d = skin[i].box.center - from;
					Vector3 e = skin[i].box.extents;
					float out1 = Mathf.Abs(d.x * side.x + d.y * side.y + d.z * side.z) - (Mathf.Abs(e.x * side.x) + Mathf.Abs(e.y * side.y) + Mathf.Abs(e.z * side.z));
					if (!(out1 > half))
					{
						float out2 = Mathf.Abs(d.x * side2.x + d.y * side2.y + d.z * side2.z) - (Mathf.Abs(e.x * side2.x) + Mathf.Abs(e.y * side2.y) + Mathf.Abs(e.z * side2.z));
						if (!(out2 > half))
						{
							Vector3[] vs = skin[i].vs;
							Vector3[] a = new Vector3[vs.Length];
							for (int k = 0; k < vs.Length; k++)
							{
								Vector3 p = vs[k] - from;
								a[k] = new Vector3(p.x * side.x + p.y * side.y + p.z * side.z, p.x * side2.x + p.y * side2.y + p.z * side2.z, p.x * this.axis.x + p.y * this.axis.y + p.z * this.axis.z);
							}
							across[i] = a;
						}
					}
				}
				// Items pack the skin into the top byte, so only the first 128 skins count.
				if (i > 126)
				{
					break;
				}
			}

			// Two passes over every triangle's cells: count, then fill.
			int[] counts = new int[cells * cells + 1];
			for (int pass = 0; pass < 2; pass++)
			{
				if (pass == 1)
				{
					int total = 0;
					for (int c = 0; c < cells * cells; c++)
					{
						int had = counts[c];
						counts[c] = total;
						total += had;
					}
					counts[cells * cells] = total;
					start = (int[])counts.Clone();
					items = new int[total];
				}
				for (int i = 0; i < across.Length; i++)
				{
					Vector3[] a = across[i];
					if (a == null)
					{
						continue;
					}
					int[] tris = skin[i].tris;
					int tag = i << 24;
					for (int t = 0; t + 2 < tris.Length; t += 3)
					{
						Vector3 p0 = a[tris[t]];
						Vector3 p1 = a[tris[t + 1]];
						Vector3 p2 = a[tris[t + 2]];
						float minX = Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x));
						float minY = Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y));
						float maxX = Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x));
						float maxY = Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y));
						if (maxX < -half || maxY < -half || minX > half || minY > half)
						{
							continue;
						}
						int x1 = (int)Mathf.Floor((maxX + half) / this.size);
						x1 = cells - 1 < x1 ? cells - 1 : x1;
						int y0 = (int)Mathf.Floor((minY + half) / this.size);
						y0 = y0 < 0 ? 0 : y0;
						int y1 = (int)Mathf.Floor((maxY + half) / this.size);
						y1 = cells - 1 < y1 ? cells - 1 : y1;
						int x0 = (int)Mathf.Floor((minX + half) / this.size);
						x0 = x0 < 0 ? 0 : x0;
						for (int y = y0; y <= y1; y++)
						{
							for (int x = x0; x <= x1; x++)
							{
								int cell = y * cells + x;
								if (pass == 1)
								{
									items[counts[cell]++] = tag | t;
								}
								else
								{
									counts[cell]++;
								}
							}
						}
					}
				}
			}
		}

		// 2: inside (skin crossed on both sides, or a pocket thinner than "pocket"), 1: inside, -1: outside,
		// -2: no idea. dist: how far along the line the nearest skin is.
		public int Vote(Vector3 q, float pocket, out float dist)
		{
			dist = 10000f;
			Vector3 p = q - from;
			float u = p.x * side.x + p.y * side.y + p.z * side.z;
			float v = p.x * side2.x + p.y * side2.y + p.z * side2.z;
			float w = p.x * axis.x + p.y * axis.y + p.z * axis.z;
			int cx = (int)Mathf.Floor((u + half) / size);
			int cy = (int)Mathf.Floor((v + half) / size);
			if ((cx | cy) < 0 || cx >= cells || cy >= cells)
			{
				return -2;
			}
			int cell = cells * cy + cx;
			int s = start[cell];
			int e = start[cell + 1];
			if (e <= s)
			{
				return -2;
			}
			bool any = false;
			bool belowAny = false;
			float below = 0f;
			float above = 0f;
			float nearAbove = float.MaxValue;
			float nearBelow = float.MaxValue;
			float nearest = float.MaxValue;
			for (int k = s; k < e; k++)
			{
				int item = items[k];
				int i = item >> 24;
				int t = item & 0xFFFFFF;
				Vector3[] a = across[i];
				int[] tris = skin[i].tris;
				Vector3 a0 = a[tris[t]];
				Vector3 a1 = a[tris[t + 1]];
				Vector3 a2 = a[tris[t + 2]];
				float d1 = (a1.x - a0.x) * (a2.y - a0.y);
				float d2 = (a1.y - a0.y) * (a2.x - a0.x);
				if (Mathf.Abs(d1 - d2) < 1E-14f)
				{
					continue;
				}
				float d = d1 - d2;
				float l0 = ((a1.x - u) * (a2.y - v) - (a1.y - v) * (a2.x - u)) / d;
				if (l0 < 0f)
				{
					continue;
				}
				float l1 = ((a0.y - v) * (a2.x - u) - (a0.x - u) * (a2.y - v)) / d;
				if (l1 < 0f)
				{
					continue;
				}
				float l2 = 1f - l0 - l1;
				if (l2 < 0f)
				{
					continue;
				}
				float z = a0.z * l0 + a1.z * l1 + a2.z * l2;
				float facing = d < 0f ? 1f : -1f;
				if (z > w)
				{
					if (d < 0f)
					{
						nearAbove = Mathf.Min(nearAbove, z - w);
					}
					above -= facing;
				}
				else
				{
					if (facing < 0f)
					{
						nearBelow = Mathf.Min(nearBelow, w - z);
					}
					below += facing;
					belowAny = true;
				}
				nearest = Mathf.Min(nearest, Mathf.Abs(z - w));
				any = true;
			}
			if (!any)
			{
				return -2;
			}
			dist = nearest;
			if (below > 0f)
			{
				return above > 0f ? 2 : 1;
			}
			if (above > 0f)
			{
				return belowAny ? 1 : -1;
			}
			if (nearAbove + nearBelow < pocket)
			{
				dist = Mathf.Min(nearBelow, nearAbove);
				return 2;
			}
			return -2;
		}
	}

	// Three CarveDepth grids, down x, y and z; their votes are weighed together.
	private sealed class CarveDepth3
	{
		private readonly CarveDepth x;

		private readonly CarveDepth y;

		private readonly CarveDepth z;

		public string madeWith = "";

		public CarveDepth3(Skin[] skin, bool[] off, Skin[] closers, Bounds box, float size)
		{
			if (closers != null && closers.Length != 0)
			{
				Skin[] all = new Skin[skin.Length + closers.Length];
				bool[] allOff = new bool[all.Length];
				Array.Copy(skin, all, skin.Length);
				Array.Copy(off, allOff, off.Length);
				Array.Copy(closers, 0, all, skin.Length, closers.Length);
				skin = all;
				off = allOff;
			}
			x = new CarveDepth(skin, off, box.center, Vector3.right, box.extents, size);
			y = new CarveDepth(skin, off, box.center, Vector3.up, box.extents, size);
			z = new CarveDepth(skin, off, box.center, Vector3.forward, box.extents, size);
		}

		private static float Weight(int vote)
		{
			switch (vote)
			{
			case -2:
				return -1f;
			case -1:
				return -0.4f;
			case 0:
				return -0.4f;
			case 1:
				return 0.4f;
			case 2:
				return 1f;
			default:
				return -0.4f;
			}
		}

		// How far under the skin q is (negative: outside), from the grids that agree with the overall vote.
		public float Under(Vector3 q, float pocket)
		{
			int vx = x.Vote(q, pocket, out float dx);
			int vy = y.Vote(q, pocket, out float dy);
			int vz = z.Vote(q, pocket, out float dz);
			float sum = Weight(vx) + Weight(vy) + Weight(vz);
			bool inside = sum > 0f;
			float best = 10000f;
			if ((vx < 1) ^ inside)
			{
				best = dx > best ? best : dx;
			}
			if ((vy < 1) ^ inside)
			{
				best = best < dy ? best : dy;
			}
			if ((vz < 1) ^ inside)
			{
				best = best < dz ? best : dz;
			}
			return inside ? best : -best;
		}

		public string Say(Vector3 q, float radius)
		{
			int vx = x.Vote(q, 0f, out float dx);
			int vy = y.Vote(q, 0f, out float dy);
			int vz = z.Vote(q, 0f, out float dz);
			string votes = string.Format("{0:0.00} (x {1} at {2:0.00}, y {3} at {4:0.00}, z {5} at {6:0.00}; ", new object[7]
			{
				Under(q, 0f) / radius,
				vx,
				Mathf.Min(dx / radius, 99f),
				vy,
				Mathf.Min(dy / radius, 99f),
				vz,
				Mathf.Min(dz / radius, 99f)
			});
			return votes + string.Format("skins on its lines x {0}, y {1}, z {2})", x.Used, y.Used, z.Used);
		}
	}

	// Copies everything a carve needs out of the live scene, so CarveWalls can run on a worker thread.
	private CarveIn PrepCarve()
	{
		GillaGoreAssets a = Assets;
		CarveField f = carve;
		if (a == null || a.lump == null || whole == null || whole.Count == 0 || f == null || f.d == null)
		{
			return null;
		}
		CarveIn c = new CarveIn();
		c.d = (byte[])f.d.Clone();
		c.min = f.Min;
		c.axis = f.axis;
		c.cell = f.cell;
		c.radius = f.radius;
		c.n = f.n;
		c.shift = f.shift;
		c.version = f.version;
		c.been = new List<(Vector3 tip, GoreSection section)>(f.been);
		c.skin = new Skin[whole.Count];
		c.points = new int[whole.Count][];
		c.normals = new Vector3[whole.Count][];
		c.off = new bool[whole.Count];
		c.weights = new BoneWeight[whole.Count][];
		c.boneMap = new int[whole.Count][];
		c.sectionBone = new int[6];
		c.allowed = new bool[6];

		// The bones the walls may follow, numbered as they're first met.
		Dictionary<Transform, int> index = new Dictionary<Transform, int>();
		List<Transform> boneList = new List<Transform>();
		List<Matrix4x4> bindList = new List<Matrix4x4>();
		int Number(Transform bone, Matrix4x4 bind)
		{
			if (bone == null)
			{
				return -1;
			}
			if (index.TryGetValue(bone, out int n))
			{
				return n;
			}
			n = boneList.Count;
			index.Add(bone, n);
			boneList.Add(bone);
			bindList.Add(bind);
			return n;
		}

		// Bones of parts that are off: the walls must not follow them.
		HashSet<Transform> gone = new HashSet<Transform>();
		(GoreSection section, string bone)[] parts = new (GoreSection, string)[3]
		{
			(GoreSection.ArmL, "upperarm_L"),
			(GoreSection.ArmR, "upperarm_R"),
			(GoreSection.Head, "head")
		};
		for (int p = 0; p < parts.Length; p++)
		{
			if (CarveGoneOn(parts[p].section) && bones.TryGetValue(parts[p].bone, out (Transform bone, Matrix4x4 bind) b) && b.bone != null)
			{
				Transform[] under = b.bone.GetComponentsInChildren<Transform>(true);
				for (int k = 0; k < under.Length; k++)
				{
					gone.Add(under[k]);
				}
			}
		}

		bool any = false;
		for (int i = 0; i < whole.Count; i++)
		{
			SkinnedMeshRenderer skin = whole[i].skin;
			CarveSkinRead(i, out Mesh mesh, out c.skin[i], out c.points[i], out c.normals[i], out BoneWeight[] weights);
			c.off[i] = mesh == null || CarveSkinOff(i);

			// What was read, for CarveSay.
			string prefix = c.madeWith != null ? c.madeWith + ", " : string.Empty;
			string name = skin != null ? skin.name : "gone";
			string state;
			if (mesh == null)
			{
				state = " no mesh";
			}
			else if (c.off[i])
			{
				state = string.Concat(" off (", skin == null ? "gone" : (skin.enabled ? "torn" : "not drawn"), ")");
			}
			else
			{
				state = string.Format(" {0} points", c.skin[i].vs != null ? c.skin[i].vs.Length : 0);
			}
			c.madeWith = string.Concat(prefix, name, state, CarveSkinSaid(skin, mesh, c.skin[i]));

			if (c.off[i])
			{
				continue;
			}
			if (any)
			{
				c.bodyBox.Encapsulate(c.skin[i].box);
			}
			else
			{
				c.bodyBox = c.skin[i].box;
			}
			if (weights != null && c.skin[i].vs != null && weights.Length == c.skin[i].vs.Length)
			{
				Transform[] skinBones = skin.bones;
				int[] map = new int[skinBones.Length];
				for (int k = 0; k < skinBones.Length; k++)
				{
					int got = -1;
					if (skinBones[k] != null && !gone.Contains(skinBones[k]) && bones.TryGetValue(skinBones[k].name, out (Transform bone, Matrix4x4 bind) b))
					{
						got = Number(b.bone, b.bind);
					}
					map[k] = got;
				}
				c.weights[i] = weights;
				c.boneMap[i] = map;
			}
			any = true;
		}

		// The bone each carved part should follow: the one nearest the middle of where the tip has been in it.
		bool anyAllowed = false;
		foreach ((Vector3 tip, GoreSection section) been in c.been)
		{
			int s = (int)been.section;
			if (s > 5 || c.allowed[s] || CarveGoneOn(been.section))
			{
				continue;
			}
			if (s == 0 && Headless)
			{
				continue;
			}
			Vector3 sum = Vector3.zero;
			int many = 0;
			foreach ((Vector3 tip, GoreSection section) other in c.been)
			{
				if (other.section == been.section)
				{
					sum += other.tip;
					many++;
				}
			}
			(Transform bone, Matrix4x4 bind) = BoneOf(been.section, sum / (many > 1 ? many : 1));
			int num = Number(bone, bind);
			if (num < 0)
			{
				continue;
			}
			c.sectionBone[s] = num;
			c.allowed[s] = true;
			anyAllowed = true;
		}
		c.boneT = boneList.ToArray();
		c.boneBind = bindList.ToArray();
		if (!any)
		{
			return null;
		}

		// Flesh already in the cuts closes the skin there, so the depth test sees a closed body.
		List<Skin> closers = new List<Skin>();
		long closerKey = 0L;
		Renderer[] renderers = GetComponentsInChildren<Renderer>(false);
		for (int i = 0; i < renderers.Length; i++)
		{
			Renderer r = renderers[i];
			if (!r.enabled)
			{
				continue;
			}
			if (r.name != "GoreBone_Inside" && r.name != "SawnFlesh")
			{
				continue;
			}
			Mesh m;
			if (r is SkinnedMeshRenderer sk)
			{
				m = sk.sharedMesh;
			}
			else
			{
				m = r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null;
			}
			if (m == null)
			{
				continue;
			}
			if (!f.closers.TryGetValue(m, out Skin closer))
			{
				closer = CloserOf(m);
				f.closers[m] = closer;
			}
			if (closer.vs == null)
			{
				continue;
			}
			closers.Add(closer);
			closerKey = (closerKey ^ m.GetHashCode()) * 1099511628211L + 1;
		}
		c.closers = closers.ToArray();
		f.closedBy = closers.Count;
		c.depthKey = CarveSkinKey() ^ (closerKey * 31);
		c.depth = f.depth != null && f.depthKey == c.depthKey ? f.depth : null;
		return anyAllowed ? c : null;
	}

	// The flesh pieces in cuts carry their body-space points in uv channel 5.
	private static Skin CloserOf(Mesh mesh)
	{
		if (mesh == null || !mesh.isReadable)
		{
			return default(Skin);
		}
		List<Vector3> at = new List<Vector3>();
		mesh.GetUVs(5, at);
		if (at.Count == 0 || at.Count != mesh.vertexCount)
		{
			return default(Skin);
		}
		int[] tris = mesh.triangles;
		if (tris == null || tris.Length <= 2)
		{
			return default(Skin);
		}
		Vector3[] vs = at.ToArray();
		Vector3 lo = vs[0];
		Vector3 hi = vs[0];
		for (int i = 1; i < vs.Length; i++)
		{
			lo = Vector3.Min(lo, vs[i]);
			hi = Vector3.Max(hi, vs[i]);
		}
		Skin s = default(Skin);
		s.vs = vs;
		s.tris = tris;
		s.box = new Bounds((lo + hi) * 0.5f, hi - lo);
		return s;
	}

	private bool CarveGoneOn(GoreSection s)
	{
		if (!Gone(s))
		{
			return false;
		}
		if (s < GoreSection.ArmL)
		{
			return true;
		}
		return !Stump(s == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR);
	}

	// Is this skin a part that was sawn off (so the body keeps a stump drawn by it)?
	private bool StumpSkin(SkinnedMeshRenderer skin)
	{
		if (copy == null || copy.parts == null)
		{
			return false;
		}
		for (int i = 0; i < copy.parts.Length; i++)
		{
			Dismemberment.Part p = copy.parts[i];
			if (p.renderer == skin)
			{
				return p.sawn;
			}
		}
		return false;
	}

	// The mesh skin i draws now: the saw's cut copy if it has one, else the mesh it had.
	private Mesh CarveSkinMesh(int i)
	{
		(SkinnedMeshRenderer skin, Mesh mesh, Material[] mats) w = whole[i];
		if (w.skin != null && w.skin.sharedMesh != null && w.skin.sharedMesh != w.mesh && sawnMade.Contains(w.skin.sharedMesh))
		{
			return w.skin.sharedMesh;
		}
		return w.mesh;
	}

	private bool CarveSkinShown()
	{
		int i = 0;
		while (i < whole.Count && CarveSkinOff(i))
		{
			i++;
		}
		return i < whole.Count;
	}

	private static string CarveSkinSaid(SkinnedMeshRenderer skin, Mesh read, Skin s)
	{
		if (read == null)
		{
			return string.Empty;
		}
		StringBuilder said = new StringBuilder(string.Concat(new string[6]
		{
			" [read ",
			read.name,
			", box ",
			s.box.min.ToString("F3"),
			" to ",
			s.box.max.ToString("F3")
		}));
		if (s.vs != null && s.vs.Length != 0)
		{
			Vector3 lo = s.vs[0];
			Vector3 hi = s.vs[0];
			for (int i = 1; i < s.vs.Length; i++)
			{
				lo = Vector3.Min(lo, s.vs[i]);
				hi = Vector3.Max(hi, s.vs[i]);
			}
			said.Append(", its points " + lo.ToString("F3") + " to " + hi.ToString("F3"));
		}
		if (skin != null)
		{
			Mesh drawn = skin.sharedMesh;
			if (drawn != read)
			{
				if (drawn == null)
				{
					said.Append("; drawn: none");
				}
				else
				{
					said.Append(string.Format("; drawn: ANOTHER, {0} {1} points, box {2} to {3}", drawn.name, drawn.vertexCount, drawn.bounds.min.ToString("F3"), drawn.bounds.max.ToString("F3")));
				}
			}
		}
		said.Append(']');
		return said.ToString();
	}

	// Skins that are hidden, or torn off and not sawn, don't count for the carve.
	private bool CarveSkinOff(int i)
	{
		(SkinnedMeshRenderer skin, Mesh mesh, Material[] mats) w = whole[i];
		if (w.mesh == null || w.skin == null || !w.skin.enabled)
		{
			return true;
		}
		if (!TornSkin(w.skin))
		{
			return false;
		}
		return !StumpSkin(w.skin);
	}

	// Changes whenever the meshes the skins draw, or which of them are off, change (an FNV-1a hash).
	private long CarveSkinKey()
	{
		long key = -3750763034362895579L;
		for (int i = 0; i < whole.Count; i++)
		{
			Mesh m = CarveSkinMesh(i);
			key = (key ^ (m != null ? m.GetHashCode() : 0)) * 1099511628211L;
			key = (key ^ (CarveSkinOff(i) ? 1 : 2)) * 1099511628211L;
		}
		return key;
	}

	private void CarveSkinRead(int i, out Mesh mesh, out Skin s, out int[] points, out Vector3[] faces, out BoneWeight[] weights)
	{
		(SkinnedMeshRenderer skin, Mesh mesh, Material[] mats) w = whole[i];
		mesh = CarveSkinMesh(i);
		s = default(Skin);
		points = null;
		faces = null;
		weights = null;
		if (mesh == null)
		{
			s.vs = new Vector3[0];
			s.tris = new int[0];
			points = new int[0];
			return;
		}
		if (mesh != w.mesh && carve != null)
		{
			// A sawn copy: read it once, without the caches (they're for the imported meshes).
			if (!carve.sawnSkins.TryGetValue(mesh, out SawnSkin sawn))
			{
				sawn = new SawnSkin();
				Skin read = default(Skin);
				read.vs = mesh.vertices;
				read.tris = UncachedSkinTriangles(mesh, w.mats);
				read.box = mesh.bounds;
				sawn.skin = read;
				sawn.points = UncachedSkinPoints(mesh, w.mats);
				sawn.normals = mesh.normals;
				sawn.weights = mesh.boneWeights;
				carve.sawnSkins[mesh] = sawn;
			}
			s = sawn.skin;
			points = sawn.points;
			faces = sawn.normals;
			weights = sawn.weights;
			return;
		}
		s.vs = Vertices(mesh);
		s.tris = SkinTriangles(mesh, w.mats);
		s.box = Box(mesh);
		points = SkinPoints(mesh, w.mats);
		faces = Normals(mesh);
		if (!boneWeights.TryGetValue(mesh, out weights))
		{
			weights = mesh.boneWeights;
			boneWeights[mesh] = weights;
		}
	}

	private static int[] UncachedSkinTriangles(Mesh m, Material[] mats)
	{
		List<int> list = new List<int>();
		for (int i = 0; i < m.subMeshCount && i < mats.Length; i++)
		{
			string name = mats[i] != null ? mats[i].name : string.Empty;
			if (!name.Contains("Eye") && !name.Contains("Flesh") && !name.Contains("Bone"))
			{
				list.AddRange(m.GetTriangles(i));
			}
		}
		return list.ToArray();
	}

	private static int[] UncachedSkinPoints(Mesh m, Material[] mats)
	{
		HashSet<int> set = new HashSet<int>();
		for (int i = 0; i < m.subMeshCount && i < mats.Length; i++)
		{
			string name = mats[i] != null ? mats[i].name : string.Empty;
			if (!name.Contains("Eye") && !name.Contains("Flesh") && !name.Contains("Bone"))
			{
				int[] tris = m.GetTriangles(i);
				for (int t = 0; t < tris.Length; t++)
				{
					set.Add(tris[t]);
				}
			}
		}
		int[] found = new int[set.Count];
		set.CopyTo(found);
		return found;
	}

	// Meshes the carved field (surface nets: one point per cell the surface passes through, a quad per edge it
	// crosses), smooths it, then splits it into meshes by the bones (at most two) that should carry each face.
	// Runs on a worker thread: touches nothing but c.
	private static CarveOut CarveWalls(CarveIn c)
	{
		if (c == null || c.n.x < 3 || c.n.y < 3 || c.n.z < 3)
		{
			return null;
		}
		int nx = c.n.x;
		int ny = c.n.y;
		int nz = c.n.z;
		byte[] d = c.d;
		float iso = c.radius * 0.2f / c.cell * 16f + 128f;
		int cx = nx - 1;
		int cy = ny - 1;
		int cz = nz - 1;
		int slice = nx * ny;
		int[] index = new int[cx * cy * cz]; // the cell's point, plus one (0: none)
		List<Vector3> verts = new List<Vector3>();
		List<Vector3> normals = new List<Vector3>();
		float[] g = new float[8];
		for (int z = 0; z < cz; z++)
		{
			for (int y = 0; y < cy; y++)
			{
				for (int x = 0; x < cx; x++)
				{
					int p = x + nx * (y + ny * z);
					g[0] = d[p] - iso;
					g[1] = d[p + 1] - iso;
					g[2] = d[p + nx] - iso;
					g[3] = d[p + nx + 1] - iso;
					g[4] = d[p + slice] - iso;
					g[5] = d[p + slice + 1] - iso;
					g[6] = d[p + slice + nx] - iso;
					g[7] = d[p + slice + nx + 1] - iso;
					bool below = g[0] < 0f;
					bool mixed = false;
					for (int k = 1; k < 8; k++)
					{
						if (g[k] < 0f != below)
						{
							mixed = true;
							break;
						}
					}
					if (!mixed)
					{
						continue;
					}
					// Where the surface crosses the cell's twelve edges, averaged.
					Vector3 sum = Vector3.zero;
					int many = 0;
					for (int e = 0; e < 12; e++)
					{
						int a = EdgeFrom_F2[e];
						int b = EdgeTo_F2[e];
						if (g[a] < 0f == g[b] < 0f)
						{
							continue;
						}
						float t = g[a] / (g[a] - g[b]);
						Vector3 ca = new Vector3(a & 1, (a >> 1) & 1, (a >> 2) & 1);
						Vector3 cb = new Vector3(b & 1, (b >> 1) & 1, (b >> 2) & 1);
						sum += ca + (cb - ca) * t;
						many++;
					}
					Vector3 f = sum / many;
					verts.Add(new Vector3(c.min.x + (x + 0.5f + f.x) * c.cell, c.min.y + (y + 0.5f + f.y) * c.cell, c.min.z + (z + 0.5f + f.z) * c.cell));
					normals.Add(FieldFacing(d, nx, ny, nz, x, y, z, f.x, f.y, f.z));
					index[x + cx * (y + cy * z)] = verts.Count;
				}
			}
		}
		if (verts.Count == 0)
		{
			return null;
		}

		// A quad across every edge the surface crosses, between the four cells around it.
		List<int> tris = new List<int>(verts.Count * 6);
		for (int z = 1; z < cz; z++)
		{
			for (int y = 1; y < cy; y++)
			{
				if (nx < 2)
				{
					break;
				}
				for (int x = 0; x < cx; x++)
				{
					int p = x + nx * (y + ny * z);
					if (iso > d[p + 1] != iso <= d[p])
					{
						continue;
					}
					CarveQuad(tris, index[x + cx * (y - 1 + cy * (z - 1))], index[x + cx * (y + cy * (z - 1))], index[x + cx * (y + cy * z)], index[x + cx * (y - 1 + cy * z)], iso > d[p + 1]);
				}
			}
		}
		for (int z = 1; z < cz; z++)
		{
			if (ny < 2)
			{
				break;
			}
			for (int y = 0; y < cy; y++)
			{
				for (int x = 1; x < cx; x++)
				{
					int p = x + nx * (y + ny * z);
					if (iso > d[p] != iso <= d[p + nx])
					{
						continue;
					}
					CarveQuad(tris, index[x - 1 + cx * (y + cy * (z - 1))], index[x + cx * (y + cy * (z - 1))], index[x + cx * (y + cy * z)], index[x - 1 + cx * (y + cy * z)], iso > d[p]);
				}
			}
		}
		if (nz >= 2)
		{
			for (int z = 0; z < cz; z++)
			{
				for (int y = 1; y < cy; y++)
				{
					for (int x = 1; x < cx; x++)
					{
						int p = x + nx * (y + ny * z);
						if (iso > d[p + slice] != iso <= d[p])
						{
							continue;
						}
						CarveQuad(tris, index[x - 1 + cx * (y - 1 + cy * z)], index[x + cx * (y - 1 + cy * z)], index[x + cx * (y + cy * z)], index[x - 1 + cx * (y + cy * z)], iso > d[p + slice]);
					}
				}
			}
		}
		if (tris.Count == 0)
		{
			return null;
		}
		CarveSmooth(verts, tris, 2);

		CarveDepth3 depth = c.depth;
		if (depth == null)
		{
			depth = new CarveDepth3(c.skin, c.off, c.closers, c.bodyBox, c.cell * 0.75f);
			depth.madeWith = string.Format("{0}; {1} closers; its box {2} out {3}", c.madeWith, c.closers != null ? c.closers.Length : 0, c.bodyBox.center.ToString("F3"), c.bodyBox.extents.ToString("F3"));
		}

		// Mouths: skin points the carve has eaten, and which way is out of the body there.
		List<(Vector3 at, Vector3 way)> mouths = new List<(Vector3, Vector3)>();
		Vector3 top = new Vector3(c.min.x + nx * c.cell, c.min.y + ny * c.cell, c.min.z + nz * c.cell);
		for (int i = 0; i < c.skin.Length; i++)
		{
			if (c.off[i])
			{
				continue;
			}
			int[] points = c.points[i];
			Vector3[] faces = c.normals[i];
			Vector3[] vs = c.skin[i].vs;
			if (points == null || vs == null)
			{
				continue;
			}
			for (int k = 0; k < points.Length; k++)
			{
				int p = points[k];
				Vector3 v = vs[p];
				if (v.x > top.x || v.y > top.y || v.z > top.z || v.x < c.min.x || v.y < c.min.y || v.z < c.min.z)
				{
					continue;
				}
				if (FieldAt(c.d, c.n, c.min, c.cell, v) >= 0f)
				{
					continue;
				}
				Vector3 way;
				if (faces != null && p < faces.Length && faces[p].sqrMagnitude > 1E-08f)
				{
					way = Vector3.Normalize(faces[p]);
				}
				else
				{
					way = -c.axis;
				}
				mouths.Add((v, way));
			}
		}
		float bucket = c.radius * 2f;
		Dictionary<Vector3Int, List<int>> buckets = new Dictionary<Vector3Int, List<int>>();
		for (int i = 0; i < mouths.Count; i++)
		{
			Vector3Int key = Vector3Int.FloorToInt(mouths[i].at / bucket);
			if (!buckets.TryGetValue(key, out List<int> list))
			{
				list = new List<int>();
				buckets[key] = list;
			}
			list.Add(i);
		}
		int NearestMouth(Vector3 p)
		{
			if (mouths == null || mouths.Count == 0)
			{
				return -1;
			}
			Vector3Int at = Vector3Int.FloorToInt(p / bucket);
			int best = -1;
			float near = float.MaxValue;
			for (int dz = -1; dz < 2; dz++)
			{
				for (int dy = -1; dy < 2; dy++)
				{
					for (int dx = -1; dx < 2; dx++)
					{
						if (!buckets.TryGetValue(new Vector3Int(at.x + dx, at.y + dy, at.z + dz), out List<int> list))
						{
							continue;
						}
						foreach (int m in list)
						{
							float far = (mouths[m].at - p).sqrMagnitude;
							if (far < near)
							{
								near = far;
								best = m;
							}
						}
					}
				}
			}
			if (best < 0)
			{
				// None close by: look at them all.
				for (int m = 0; m < mouths.Count; m++)
				{
					float far = (mouths[m].at - p).sqrMagnitude;
					if (far < near)
					{
						near = far;
						best = m;
					}
				}
			}
			return best;
		}

		// Each wall point: the part it's in (only parts the tip has carved), and how far under the skin it is.
		int[] sectionOf = new int[verts.Count];
		float[] under = new float[verts.Count];
		for (int i = 0; i < verts.Count; i++)
		{
			GoreSection s = WalledNear(c, verts[i]);
			sectionOf[i] = (byte)s > 5 ? -1 : (c.allowed[(int)s] ? (int)s : -1);
			under[i] = depth.Under(verts[i], s == GoreSection.Head ? c.radius * 0.7f : 0f);
		}
		int[] wb = new int[verts.Count * 3];
		float[] ww = new float[verts.Count * 3];
		SkinWeights(c, verts, wb, ww);

		// Which bones each face follows.
		int faceCount = tris.Count / 3;
		int[] faceA = new int[faceCount];
		int[] faceB = new int[faceCount];
		int[] faceSection = new int[faceCount];
		int[] faceMesh = new int[faceCount];
		Dictionary<long, int> meshOf = new Dictionary<long, int>();
		List<(int a, int b)> keys = new List<(int, int)>();
		List<int> keyFaces = new List<int>();
		int[] heldBy = new int[9];
		float[] held = new float[9];
		int outside = 0;
		int noPart = 0;
		int unseen = 0;
		if (tris.Count >= 3)
		{
			for (int f = 0; f < faceCount; f++)
			{
				faceMesh[f] = -1;
				int t = f * 3;
				int v0 = tris[t];
				int v1 = tris[t + 1];
				int v2 = tris[t + 2];
				float r = c.radius;
				if (under[v0] < r * -0.1f && under[v1] < r * -0.1f && under[v2] < r * -0.1f)
				{
					outside++;
					continue;
				}
				int section = sectionOf[v0];
				if (section < 0)
				{
					section = sectionOf[v1];
					if (section < 0)
					{
						section = sectionOf[v2];
						if (section < 0)
						{
							noPart++;
							continue;
						}
					}
				}
				if (under[v0] < r * -0.02f && under[v1] < r * -0.02f && under[v2] < r * -0.02f)
				{
					unseen++;
				}
				int many = 0;
				for (int k = 0; k < 3; k++)
				{
					int v = tris[t + k];
					for (int j = 0; j < 3; j++)
					{
						int bone = wb[v * 3 + j];
						if (bone < 0)
						{
							continue;
						}
						int had = Array.IndexOf(heldBy, bone, 0, many);
						if (had >= 0)
						{
							held[had] += ww[v * 3 + j];
						}
						else
						{
							heldBy[many] = bone;
							held[many] = ww[v * 3 + j];
							many++;
						}
					}
				}
				int first = -1;
				int second = -1;
				float most = 0f;
				float next = 0f;
				for (int k = 0; k < many; k++)
				{
					if (held[k] > most)
					{
						second = first;
						next = most;
						most = held[k];
						first = heldBy[k];
					}
					else if (held[k] > next)
					{
						next = held[k];
						second = heldBy[k];
					}
				}
				int lo;
				int hi;
				if (first < 0)
				{
					first = c.sectionBone[section];
					second = -1;
					lo = first;
					hi = -1;
				}
				else if (second < 0)
				{
					lo = first;
					hi = -1;
				}
				else if (next < (most + next) * 0.08f)
				{
					second = -1;
					lo = first;
					hi = -1;
				}
				else
				{
					lo = first < second ? first : second;
					hi = first > second ? first : second;
				}
				long meshKey = ((long)(lo + 1) << 21) | (long)(hi + 1);
				if (!meshOf.TryGetValue(meshKey, out int m))
				{
					m = keys.Count;
					meshOf[meshKey] = m;
					keys.Add((lo, hi));
					keyFaces.Add(0);
				}
				keyFaces[m] = keyFaces[m] + 1;
				faceMesh[f] = m;
				faceA[f] = first;
				faceB[f] = second;
				faceSection[f] = section;
			}
		}
		CarveOut o = new CarveOut();
		o.depth = depth;
		o.iso = faceCount;
		o.outside = outside;
		o.depthKey = c.depthKey;
		o.noPart = noPart;
		o.unseen = unseen;
		if (keys.Count == 0)
		{
			return o;
		}

		// Keep the 16 meshes with the most faces; the faces of the rest go to a kept one sharing a bone.
		List<int> order = new List<int>();
		for (int i = 0; i < keys.Count; i++)
		{
			order.Add(i);
		}
		order.Sort((int x, int y) => keyFaces[y].CompareTo(keyFaces[x]));
		bool[] kept = new bool[keys.Count];
		for (int i = 0; i < order.Count; i++)
		{
			kept[order[i]] = true;
			if (i > 14)
			{
				break;
			}
		}
		if (order.Count > 16 && tris.Count >= 3)
		{
			for (int f = 0; f < faceCount; f++)
			{
				int m = faceMesh[f];
				if (m < 0 || kept[m])
				{
					continue;
				}
				int to = -1;
				bool tryFirst = true;
				do
				{
					int bone = tryFirst ? faceA[f] : faceB[f];
					if (bone >= 0)
					{
						for (int r = 0; r < 16; r++)
						{
							(int a, int b) k = keys[order[r]];
							if (k.a == bone || k.b == bone)
							{
								to = order[r];
								break;
							}
						}
					}
					bool again = tryFirst && to < 0;
					tryFirst = false;
					if (!again)
					{
						break;
					}
				}
				while (true);
				if (to < 0)
				{
					to = order[0];
				}
				faceMesh[f] = to;
			}
		}

		// Which way each two-bone mesh bends, and which part has most of its faces.
		float[] bend = new float[keys.Count];
		int[] sectionFaces = new int[keys.Count * 6];
		if (tris.Count >= 3)
		{
			for (int f = 0; f < faceCount; f++)
			{
				int m = faceMesh[f];
				if (m < 0)
				{
					continue;
				}
				sectionFaces[m * 6 + faceSection[f]]++;
				(int a, int b) k = keys[m];
				if (k.b < 0)
				{
					continue;
				}
				for (int j = 0; j < 3; j++)
				{
					int v = tris[f * 3 + j];
					bend[m] += WeightOn(wb, ww, v, k.a) - WeightOn(wb, ww, v, k.b);
				}
			}
		}
		int[] localOf = new int[verts.Count];
		int[] ownedBy = new int[verts.Count];
		for (int i = 0; i < verts.Count; i++)
		{
			ownedBy[i] = -1;
		}
		int[] slot = new int[keys.Count];
		int slots = 0;
		foreach (int m in order)
		{
			slot[m] = kept[m] ? slots : -1;
			slots += kept[m] ? 1 : 0;
		}
		int[] touches = new int[verts.Count]; // a bit per kept mesh with a face on the point
		if (tris.Count >= 3)
		{
			for (int f = 0; f < faceCount; f++)
			{
				int m = faceMesh[f];
				if (m < 0 || slot[m] < 0)
				{
					continue;
				}
				int bit = 1 << slot[m];
				touches[tris[f * 3]] |= bit;
				touches[tris[f * 3 + 1]] |= bit;
				touches[tris[f * 3 + 2]] |= bit;
			}
		}

		foreach (int m in order)
		{
			if (!kept[m])
			{
				continue;
			}
			(int a, int b) k = keys[m];
			int boneA = k.b >= 0 && bend[m] < 0f ? k.b : k.a;
			int boneB = k.b < 0 ? -1 : (boneA == k.a ? k.b : k.a);
			int most = 0;
			for (int s = 1; s < 6; s++)
			{
				if (sectionFaces[m * 6 + s] > sectionFaces[m * 6 + most])
				{
					most = s;
				}
			}
			CarveMesh mesh = new CarveMesh();
			mesh.section = (GoreSection)most;
			mesh.boneA = boneA;
			mesh.boneB = boneB;
			if (boneB >= 0)
			{
				mesh.bends = new List<Vector2>();
			}
			int mine = 1 << slot[m];
			if (tris.Count >= 3)
			{
				for (int f = 0; f < faceCount; f++)
				{
					int fm = faceMesh[f];
					if (fm < 0)
					{
						continue;
					}
					int ia = tris[f * 3];
					int ib = tris[f * 3 + 1];
					int ic = tris[f * 3 + 2];
					if (fm == m)
					{
						o.faces++;
						Vector3 pa = verts[ia];
						Vector3 facing = Vector3.Cross(verts[ib] - pa, verts[ic] - pa);
						Vector3 smooth = normals[ia] + normals[ib] + normals[ic];
						if (facing.x * smooth.x + facing.y * smooth.y + facing.z * smooth.z < 0f)
						{
							o.wrong++;
						}
					}
					else if (((touches[ia] | touches[ib] | touches[ic]) & mine) == 0)
					{
						// Faces of other meshes along the seam are drawn by both.
						continue;
					}
					for (int j = 0; j < 3; j++)
					{
						int v = tris[f * 3 + j];
						if (ownedBy[v] != m)
						{
							ownedBy[v] = m;
							localOf[v] = mesh.verts.Count;
							Vector3 p = verts[v];
							int mouth = NearestMouth(p);
							Vector3 at;
							Vector3 way;
							if (mouth >= 0)
							{
								at = mouths[mouth].at;
								way = mouths[mouth].way;
							}
							else
							{
								at = p - c.axis * Mathf.Max(under[v], 0f);
								way = -c.axis;
							}
							mesh.verts.Add(p);
							mesh.normals.Add(normals[v]);
							mesh.uv.Add(c.shift);
							mesh.opening.Add(new Vector4(at.x, at.y, at.z, c.radius * 1.3f));
							mesh.skinDepth.Add(new Vector2(Mathf.Clamp01((p - at).magnitude / (c.radius * 4f)), Mathf.Clamp(under[v] / c.radius, -1f, 1f)));
							mesh.wayOut.Add(way);
							if (mesh.bends != null)
							{
								float onA = WeightOn(wb, ww, v, boneA);
								float onB = WeightOn(wb, ww, v, boneB);
								float both = onA + onB;
								float t = both > 0.0001f ? onB / both : (wb[v * 3] == boneB ? 1f : 0f);
								mesh.bends.Add(new Vector2(t, 0f));
							}
						}
						mesh.faces.Add(localOf[v]);
					}
				}
			}
			if (mesh.faces.Count > 0)
			{
				o.meshes.Add(mesh);
			}
		}
		return o;
	}

	// The twelve edges of a cell, by corner (corner bits: x 1, y 2, z 4).
	private static readonly int[] EdgeFrom_F2 = new int[12] { 0, 2, 4, 6, 0, 1, 4, 5, 0, 1, 2, 3 };

	private static readonly int[] EdgeTo_F2 = new int[12] { 1, 3, 5, 7, 2, 3, 6, 7, 4, 5, 6, 7 };

	// How much of point p's (three) weights go to the given bone.
	private static float WeightOn(int[] wb, float[] ww, int p, int bone)
	{
		float much = 0f;
		for (int k = 0; k < 3; k++)
		{
			if (wb[p * 3 + k] == bone)
			{
				much += ww[p * 3 + k];
			}
		}
		return much;
	}
}
