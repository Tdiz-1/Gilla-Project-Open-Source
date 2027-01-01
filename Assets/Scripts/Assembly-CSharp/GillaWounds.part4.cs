// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// This file: carve skin weights, carve mesh helpers, putting the carve walls, carve rings (cut across),
// carved eyes, carved nubs and the limb cut plane.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaWounds
{
	// ---------------------------------------------------------------- skin weights for the carve walls

	private static void SkinWeights(CarveIn c, List<Vector3> verts, int[] wb, float[] ww)
	{
		for (int i = 0; i < wb.Length; i++)
		{
			wb[i] = -1;
			ww[i] = 0f;
		}
		if (c.boneT == null || c.boneT.Length == 0 || verts.Count == 0)
		{
			return;
		}
		Vector3 lo = verts[0];
		Vector3 hi = verts[0];
		for (int i = 1; i < verts.Count; i++)
		{
			lo = Vector3.Min(lo, verts[i]);
			hi = Vector3.Max(hi, verts[i]);
		}
		Vector3 size = hi - lo;
		float h = Mathf.Max(c.cell * 2f, c.radius * 0.6f);
		Vector3 ext = size + Vector3.one * (h * 4f);
		float g = Mathf.Max(h, Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z)) / 40f);
		int cx = Mathf.CeilToInt(ext.x / g);
		int cy = Mathf.CeilToInt(ext.y / g);
		int cz = Mathf.CeilToInt(ext.z / g);
		int nx = cx + 2;
		int ny = cy + 2;
		int nxy = nx * ny;
		int total = nxy * (cz + 2);
		int[] gb = new int[total * 4];
		for (int i = 0; i < gb.Length; i++)
		{
			gb[i] = -1;
		}
		float[] gw = new float[total * 4];
		Vector3 o = lo - Vector3.one * (2f * g);
		Vector3 top = new Vector3(o.x + g * (cx + 1), o.y + g * (cy + 1), o.z + g * (cz + 1));
		for (int s = 0; s < c.skin.Length; s++)
		{
			if (c.off[s] || c.weights[s] == null || c.boneMap[s] == null)
			{
				continue;
			}
			int[] map = c.boneMap[s];
			int[] pts = c.points[s];
			Vector3[] vs = c.skin[s].vs;
			BoneWeight[] bws = c.weights[s];
			foreach (int p in pts)
			{
				Vector3 v = vs[p];
				if (v.x < o.x || v.y < o.y || v.z < o.z || v.x >= top.x || v.y >= top.y || v.z >= top.z)
				{
					continue;
				}
				BoneWeight bw = bws[p];
				Vector3 f = (v - o) / g;
				int ix = (int)f.x;
				int iy = (int)f.y;
				int iz = (int)f.z;
				float tx = f.x - ix;
				float ty = f.y - iy;
				float tz = f.z - iz;
				for (int k = 0; k < 8; k++)
				{
					int ax = k & 1;
					int ay = (k >> 1) & 1;
					int az = k >> 2;
					float w = (ax == 0 ? 1f - tx : tx) * (ay == 0 ? 1f - ty : ty) * (az == 1 ? tz : 1f - tz);
					if (w <= 0f)
					{
						continue;
					}
					int at = ((iz + az) * ny + (iy + ay)) * nx + ix + ax;
					GridAdd(gb, gw, at, 4, map, bw.boneIndex0, bw.weight0 * w);
					GridAdd(gb, gw, at, 4, map, bw.boneIndex1, bw.weight1 * w);
					GridAdd(gb, gw, at, 4, map, bw.boneIndex2, bw.weight2 * w);
					GridAdd(gb, gw, at, 4, map, bw.boneIndex3, bw.weight3 * w);
				}
			}
		}
		bool[] known = new bool[total];
		List<int> frontier = new List<int>();
		for (int cell = 0; cell < total; cell++)
		{
			float sum = 0f;
			for (int k = 0; k < 4; k++)
			{
				if (gb[cell * 4 + k] >= 0)
				{
					sum += gw[cell * 4 + k];
				}
			}
			if (sum > 1E-06f)
			{
				for (int k = 0; k < 4; k++)
				{
					gw[cell * 4 + k] /= sum;
				}
				known[cell] = true;
				frontier.Add(cell);
			}
		}
		if (frontier.Count == 0)
		{
			return;
		}
		List<int> next = new List<int>();
		bool[] queued = new bool[total];
		int[] offsets = new int[6] { 1, -1, nx, -nx, nxy, -nxy };
		while (frontier.Count > 0)
		{
			next.Clear();
			foreach (int cell in frontier)
			{
				int x = cell % nx;
				int y = cell / nx % ny;
				int z = cell / nxy;
				for (int dir = 0; dir < 6; dir++)
				{
					if (AtGridEdge_F3(dir, x, y, z, nx, ny, cz))
					{
						continue;
					}
					int nb = cell + offsets[dir];
					if (known[nb] || queued[nb])
					{
						continue;
					}
					queued[nb] = true;
					next.Add(nb);
				}
			}
			foreach (int cell in next)
			{
				int x = cell % nx;
				int y = cell / nx % ny;
				int z = cell / nxy;
				for (int dir = 0; dir < 6; dir++)
				{
					if (AtGridEdge_F3(dir, x, y, z, nx, ny, cz))
					{
						continue;
					}
					int nb = cell + offsets[dir];
					if (!known[nb])
					{
						continue;
					}
					for (int k = 0; k < 4; k++)
					{
						int bone = gb[nb * 4 + k];
						if (bone >= 0)
						{
							GridAddBone(gb, gw, cell, 4, bone, gw[nb * 4 + k]);
						}
					}
				}
				float sum = 0f;
				for (int k = 0; k < 4; k++)
				{
					if (gb[cell * 4 + k] >= 0)
					{
						sum += gw[cell * 4 + k];
					}
				}
				if (sum > 0f)
				{
					for (int k = 0; k < 4; k++)
					{
						gw[cell * 4 + k] /= sum;
					}
				}
			}
			foreach (int cell in next)
			{
				known[cell] = true;
			}
			List<int> swap = frontier;
			frontier = next;
			next = swap;
		}
		int[] candB = new int[32];
		float[] candW = new float[32];
		for (int i = 0; i < verts.Count; i++)
		{
			Vector3 f = (verts[i] - o) / g;
			int ix = Mathf.Clamp((int)f.x, 0, cx);
			int iy = Mathf.Clamp((int)f.y, 0, cy);
			int iz = Mathf.Clamp((int)f.z, 0, cz);
			float tx = Mathf.Clamp01(f.x - ix);
			float ty = Mathf.Clamp01(f.y - iy);
			float tz = Mathf.Clamp01(f.z - iz);
			int n = 0;
			for (int k = 0; k < 8; k++)
			{
				int ax = k & 1;
				int ay = (k >> 1) & 1;
				int az = k >> 2;
				float w = (ax == 0 ? 1f - tx : tx) * (ay == 0 ? 1f - ty : ty) * (az == 1 ? tz : 1f - tz);
				if (w <= 0f)
				{
					continue;
				}
				int cell = ((iz + az) * ny + (iy + ay)) * nx + ix + ax;
				for (int slot = 0; slot < 4; slot++)
				{
					int bone = gb[cell * 4 + slot];
					if (bone < 0)
					{
						continue;
					}
					int idx = Array.IndexOf(candB, bone, 0, n);
					if (idx >= 0)
					{
						candW[idx] += w * gw[cell * 4 + slot];
					}
					else
					{
						// RECOVERY: unsure — no bound check against candB.Length (32) seen; 8 corners x 4 slots cannot pass it.
						candB[n] = bone;
						candW[n] = w * gw[cell * 4 + slot];
						n++;
					}
				}
			}
			if (n < 1)
			{
				continue;
			}
			float total2 = 0f;
			for (int j = 0; j < n; j++)
			{
				total2 += candW[j];
			}
			if (total2 <= 1E-06f)
			{
				continue;
			}
			for (int k = 0; k < 3; k++)
			{
				int best = -1;
				for (int j = 0; j < n; j++)
				{
					if (candW[j] > 0f && (best < 0 || candW[j] > candW[best]))
					{
						best = j;
					}
				}
				if (best < 0)
				{
					break;
				}
				wb[i * 3 + k] = candB[best];
				ww[i * 3 + k] = candW[best] / total2;
				candW[best] = 0f;
			}
		}
	}

	// The six neighbour directions of SkinWeights' grid: +x, -x, +y, -y, +z, -z (inlined in the build).
	private static bool AtGridEdge_F3(int dir, int x, int y, int z, int nx, int ny, int cz)
	{
		switch (dir)
		{
		case 0:
			return x == nx - 1;
		case 1:
			return x == 0;
		case 2:
			return y == ny - 1;
		case 3:
			return y == 0;
		case 4:
			return z == cz + 1;
		default:
			return z == 0;
		}
	}

	private static void GridAdd(int[] gb, float[] gw, int at, int K, int[] map, int bone, float much)
	{
		if (bone < 0 || much <= 0f || bone >= map.Length || map[bone] < 0)
		{
			return;
		}
		GridAddBone(gb, gw, at, K, map[bone], much);
	}

	private static void GridAddBone(int[] gb, float[] gw, int at, int K, int bone, float much)
	{
		int b0 = K * at;
		int empty = -1;
		int weakest = -1;
		float least = float.MaxValue;
		for (int i = 0; i < K; i++)
		{
			int g = gb[b0 + i];
			if (g == bone)
			{
				gw[b0 + i] += much;
				return;
			}
			if (g < 0)
			{
				if (empty < 0)
				{
					empty = i;
				}
			}
			else if (gw[b0 + i] < least)
			{
				least = gw[b0 + i];
				weakest = i;
			}
		}
		if (empty >= 0)
		{
			gb[b0 + empty] = bone;
			gw[b0 + empty] = much;
		}
		else if (least < much)
		{
			gb[b0 + weakest] = bone;
			gw[b0 + weakest] = much;
		}
	}

	// ---------------------------------------------------------------- carve mesh helpers

	private static void CarveSmooth(List<Vector3> verts, List<int> tris, int rounds)
	{
		int n = verts.Count;
		int[] deg = new int[n];
		foreach (int t in tris)
		{
			deg[t] += 2;
		}
		int[] start = new int[n + 1];
		for (int i = 0; i < n; i++)
		{
			start[i + 1] = start[i] + deg[i];
		}
		int[] adj = new int[start[n]];
		int[] fill = new int[n];
		for (int b = 0; b + 2 < tris.Count; b += 3)
		{
			for (int k = 0; k < 3; k++)
			{
				int a = tris[b + k];
				int n1 = tris[b + (k + 1) % 3];
				int n2 = tris[b + (k + 2) % 3];
				adj[start[a] + fill[a]++] = n1;
				adj[start[a] + fill[a]++] = n2;
			}
		}
		Vector3[] tmp = new Vector3[n];
		for (int pass = 0; pass < rounds * 2; pass++)
		{
			float f = (pass & 1) == 0 ? 0.5f : -0.53f;
			verts.CopyTo(tmp);
			for (int i = 0; i < n; i++)
			{
				int cnt = start[i + 1] - start[i];
				if (cnt == 0)
				{
					continue;
				}
				Vector3 sum = Vector3.zero;
				for (int j = start[i]; j < start[i + 1]; j++)
				{
					sum += tmp[adj[j]];
				}
				Vector3 avg = sum / cnt;
				verts[i] = tmp[i] + (avg - tmp[i]) * f;
			}
		}
	}

	private static void EdgeCrossing(float a, float b, float x, float y, float z, int along, ref float sx, ref float sy, ref float sz, ref int m)
	{
		if (a < 0f == b >= 0f)
		{
			float t = a / (a - b);
			float px = x;
			float py = y;
			float pz = z;
			switch (along)
			{
			case 0:
				px += t;
				break;
			case 1:
				py += t;
				break;
			default:
				pz += t;
				break;
			}
			sx += px;
			sy += py;
			sz += pz;
			m++;
		}
	}

	private static void CarveQuad(List<int> tris, int q0, int q1, int q2, int q3, bool asListed)
	{
		if (q0 == 0 || q1 == 0 || q2 == 0 || q3 == 0)
		{
			return;
		}
		q0--;
		q1--;
		q2--;
		q3--;
		if (asListed)
		{
			tris.Add(q0);
			tris.Add(q1);
			tris.Add(q2);
			tris.Add(q0);
			tris.Add(q2);
			tris.Add(q3);
		}
		else
		{
			tris.Add(q0);
			tris.Add(q2);
			tris.Add(q1);
			tris.Add(q0);
			tris.Add(q3);
			tris.Add(q2);
		}
	}

	private static Vector3 FieldFacing(byte[] d, int nx, int ny, int nz, int i, int j, int k, float fx, float fy, float fz)
	{
		Vector3 g = Vector3.zero;
		for (int c = 0; c < 8; c++)
		{
			float wx = (c & 1) == 0 ? 1f - fx : fx;
			float wy = ((c >> 1) & 1) == 0 ? 1f - fy : fy;
			float wz = c < 4 ? 1f - fz : fz;
			float w = wz * (wx * wy);
			if (w <= 0f)
			{
				continue;
			}
			int ci = i + (c & 1);
			int cj = j + ((c >> 1) & 1);
			int ck = k + (c >> 2);
			int idx = (ck * ny + cj) * nx + ci;
			int xp = ci + 1 < nx ? d[idx + 1] : d[idx];
			int xm = ci > 0 ? d[idx - 1] : d[idx];
			int yp = cj + 1 < ny ? d[idx + nx] : d[idx];
			int ym = cj > 0 ? d[idx - nx] : d[idx];
			int zp = ck + 1 < nz ? d[idx + nx * ny] : d[idx];
			int zm = ck > 0 ? d[idx - nx * ny] : d[idx];
			g += w * new Vector3(xp - xm, yp - ym, zp - zm);
		}
		if (g.sqrMagnitude <= 1E-12f)
		{
			return Vector3.up;
		}
		return -g.normalized;
	}

	// ---------------------------------------------------------------- putting the built carve walls on the body

	private void PutCarve(CarveIn c, CarveOut o)
	{
		CarveField f = carve;
		GillaGoreAssets a = Assets;
		if (f == null || a == null || a.lump == null)
		{
			return;
		}
		f.builtD = c.d;
		f.builtVersion = c.version;
		f.builtN = c.n;
		f.builtMin = c.min;
		if (o != null)
		{
			f.wrong = o.wrong;
			f.faces = o.faces;
			f.iso = o.iso;
			f.outside = o.outside;
			f.noPart = o.noPart;
			f.unseen = o.unseen;
			f.lost = 0;
			if (o.depth != null)
			{
				f.depth = o.depth;
				f.depthKey = o.depthKey;
			}
		}
		if (wallMat == null)
		{
			Material m = new Material(a.lump);
			m.name = a.lump.name + "_Here";
			wallMat = m;
			wallMat.SetFloat(DownThereId, 0.6f);
			wallMat.SetFloat(OpenId, 0.2f);
			wallMat.SetFloat(TopUnderId, -0.02f);
			wallMat.SetFloat(PushBackId, 0.002f);
		}
		List<(GameObject go, Mesh mesh, GoreSection section)> old = new List<(GameObject go, Mesh mesh, GoreSection section)>(f.walls);
		f.walls.Clear();
		if (o != null)
		{
			foreach (CarveMesh cm in o.meshes)
			{
				// <>c__DisplayClass122_0: m, bone, other, <>4__this
				CarveMesh m = cm;
				if (m.boneA < 0 || m.boneA >= c.boneT.Length || CarveGoneOn(m.section))
				{
					f.lost += m.faces.Count / 3;
					continue;
				}
				Transform bone = c.boneT[m.boneA];
				Transform other = (m.boneB >= 0 && m.boneB < c.boneT.Length) ? c.boneT[m.boneB] : null;
				if (bone == null || (m.boneB >= 0 && other == null))
				{
					f.lost += m.faces.Count / 3;
					continue;
				}
				Matrix4x4 bind = c.boneBind[m.boneA];
				Matrix4x4 otherBind = (other != null) ? c.boneBind[m.boneB] : Matrix4x4.identity;
				Mesh mesh = new Mesh();
				mesh.name = "Gore_Carve";
				if (m.verts.Count >= 65001)
				{
					mesh.indexFormat = IndexFormat.UInt32;
				}
				mesh.SetVertices(m.verts);
				mesh.SetNormals(m.normals);
				mesh.SetUVs(0, m.uv);
				mesh.SetUVs(1, m.opening);
				mesh.SetUVs(2, m.skinDepth);
				mesh.SetUVs(3, m.wayOut);
				mesh.SetUVs(4, m.bends ?? new List<Vector2>(new Vector2[m.verts.Count]));
				mesh.SetTriangles(m.faces, 0);
				mesh.RecalculateBounds();
				wallMeshes.Add(mesh);
				// <PutCarve>b__0 (with <PutCarve>b__1 inside it)
				int idx = old.FindIndex(x => x.section == m.section && x.go != null && x.go.transform.parent == bone && pieces.Exists(y => y.go == x.go) && (x.go.TryGetComponent<GillaWoundBend>(out GillaWoundBend xb) ? xb.other == other : other == null));
				GameObject go;
				if (idx >= 0)
				{
					go = old[idx].go;
					Mesh was = old[idx].mesh;
					old.RemoveAt(idx);
					go.GetComponent<MeshFilter>().sharedMesh = mesh;
					if (was != null)
					{
						wallMeshes.Remove(was);
						UnityEngine.Object.Destroy(was);
					}
					if (other != null && go.TryGetComponent<GillaWoundBend>(out GillaWoundBend bend))
					{
						bend.bind = otherBind;
						bend.Bend();
					}
				}
				else
				{
					go = new GameObject("GoreBone_Carve");
					go.layer = (skins.Length != 0) ? skins[0].gameObject.layer : gameObject.layer;
					go.transform.SetParent(bone, false);
					go.transform.SetLocalPositionAndRotation(new Vector3(bind.m03, bind.m13, bind.m23), bind.rotation);
					go.transform.localScale = bind.lossyScale;
					go.AddComponent<MeshFilter>().sharedMesh = mesh;
					MeshRenderer r = go.AddComponent<MeshRenderer>();
					r.sharedMaterial = wallMat;
					r.shadowCastingMode = ShadowCastingMode.Off;
					if (other != null)
					{
						GillaWoundBend bend = go.AddComponent<GillaWoundBend>();
						bend.other = other;
						bend.bind = otherBind;
						bend.Bend();
					}
					pieces.Add((go, m.section));
				}
				f.walls.Add((go, mesh, m.section));
			}
		}
		foreach ((GameObject go, Mesh mesh, GoreSection section) w in old)
		{
			DropCarveWall(w.go, w.mesh);
		}
	}

	// ---------------------------------------------------------------- carved across (head / torso rings)

	public bool CarvedAcross(GoreSection section, out GillaRip.Along cut, out float carved)
	{
		cut = default(GillaRip.Along);
		carved = 0f;
		CarveField f = carve;
		if (f == null || f.d == null)
		{
			return false;
		}
		if (corpse == null)
		{
			return false;
		}
		if (section == GoreSection.Head)
		{
			Find();
			if (Gone(GoreSection.Head))
			{
				return false;
			}
			if (SawnOff(ApePart.Head))
			{
				return false;
			}
		}
		else
		{
			if (section != GoreSection.Torso)
			{
				return false;
			}
			Find();
		}
		CarveRing[] rings = CarveRingsOf(section);
		if (rings == null)
		{
			return false;
		}
		int best = -1;
		for (int i = 0; i < rings.Length; i++)
		{
			float v = CarvedOf(rings[i], f);
			if (v > carved)
			{
				best = i;
				carved = v;
			}
		}
		if (best < 0 || carved < 0.6f)
		{
			return false;
		}
		CarveRing r = rings[best];
		cut = GillaRip.Along.Across(r.n, Vector3.Dot(r.n, r.mid));
		return true;
	}

	private static float CarvedOf(CarveRing ring, CarveField f)
	{
		Vector3 min = f.Min;
		float total = 0f;
		float carved = 0f;
		for (int a = 0; a < 24; a++)
		{
			float r = ring.reach[a];
			if (r <= 0f)
			{
				continue;
			}
			float ang = (a + 0.5f) * 0.2617994f;
			Vector3 dir = ring.side * Mathf.Cos(ang) + ring.side2 * Mathf.Sin(ang);
			for (int s = 0; s < 6; s++)
			{
				float along = r * (s + 0.5f) / 6f;
				Vector3 p = ring.mid + dir * along;
				total += along;
				if (FieldAt(f.d, f.n, min, f.cell, p) < 0f)
				{
					carved += along;
				}
			}
		}
		return total > 0f ? carved / total : 0f;
	}

	private CarveRing[] CarveRingsOf(GoreSection section)
	{
		CarveField f = carve;
		long key = CarveSkinKey();
		if (f.rings == null || f.ringsKey != key)
		{
			f.rings = new CarveRing[2][];
			f.ringsKey = key;
		}
		int i = section != GoreSection.Head ? 1 : 0;
		if (f.rings[i] == null)
		{
			f.rings[i] = MakeRings(section);
		}
		return f.rings[i];
	}

	private CarveRing[] MakeRings(GoreSection section)
	{
		CarveRing[] empty = new CarveRing[0];
		if (!bones.ContainsKey("head") || !bones.ContainsKey("spine"))
		{
			return empty;
		}
		bool hasNeck = bones.ContainsKey("neck");
		Vector3 spine = Bind("spine");
		Vector3 neck = Bind(hasNeck ? "neck" : "head");
		Vector3 head = Bind("head");
		Vector3 axis = section == GoreSection.Head ? head - neck : neck - spine;
		if (axis.sqrMagnitude < 1E-08f)
		{
			axis = head - spine;
		}
		if (axis.sqrMagnitude < 1E-08f)
		{
			return empty;
		}
		axis = axis.normalized;
		List<Vector3> pts = new List<Vector3>();
		for (int i = 0; i < whole.Count; i++)
		{
			SkinnedMeshRenderer skin = whole[i].skin;
			if (skin == null)
			{
				continue;
			}
			if (!skin.name.EndsWith(PartName(section)))
			{
				continue;
			}
			if (CarveSkinOff(i))
			{
				continue;
			}
			CarveSkinRead(i, out Mesh mesh, out Skin s, out int[] points, out Vector3[] _, out BoneWeight[] _);
			if (mesh == null)
			{
				continue;
			}
			foreach (int p in points)
			{
				if (p < s.vs.Length)
				{
					pts.Add(s.vs[p]);
				}
			}
		}
		if (pts.Count < 32)
		{
			return empty;
		}
		float lo = float.MaxValue;
		float hi = float.MinValue;
		foreach (Vector3 p in pts)
		{
			float d = Vector3.Dot(axis, p);
			lo = Mathf.Min(lo, d);
			hi = Mathf.Max(hi, d);
		}
		float start;
		float end;
		if (section != GoreSection.Head)
		{
			string[] names = new string[2] { "upperarm_L", "upperarm_R" };
			float sum = 0f;
			int cnt = 0;
			foreach (string name in names)
			{
				if (bones.ContainsKey(name))
				{
					sum += Vector3.Dot(axis, Bind(name));
					cnt++;
				}
			}
			float top = cnt > 0 ? Mathf.Min(sum / cnt, hi) : hi + (hi - lo) * -0.25f;
			float span = top - lo;
			if (span <= 0f)
			{
				return empty;
			}
			end = top + span * -0.2f;
			start = lo + span * 0.12f;
		}
		else
		{
			float span = hi - lo;
			float d = Vector3.Dot(axis, head);
			end = Mathf.Clamp(d, lo + 0.2f * span, lo + 0.45f * span);
			start = lo + span * 0.06f;
		}
		if (end <= start)
		{
			return empty;
		}
		Vector3 across = Mathf.Abs(axis.x) < 0.9f ? Vector3.right : Vector3.forward;
		Vector3 side = Vector3.Cross(axis, across).normalized;
		Vector3 side2 = Vector3.Cross(axis, side);
		float len = end - start;
		float half = Mathf.Max(len * 0.5f / 5f, 0.012f);
		List<CarveRing> rings = new List<CarveRing>();
		List<Vector3> near = new List<Vector3>();
		for (int k = 0; k < 6; k++)
		{
			float t = Mathf.Clamp01(k / 5f);
			near.Clear();
			float h = start + len * t;
			Vector3 sum = Vector3.zero;
			foreach (Vector3 p in pts)
			{
				float dd = Vector3.Dot(axis, p) - h;
				if (dd < -half || dd > half)
				{
					continue;
				}
				Vector3 q = p - axis * dd;
				near.Add(q);
				sum += q;
			}
			if (near.Count < 8)
			{
				continue;
			}
			CarveRing ring = new CarveRing();
			ring.n = axis;
			ring.mid = sum / near.Count;
			ring.side = side;
			ring.side2 = side2;
			ring.reach = new float[24];
			foreach (Vector3 q in near)
			{
				Vector3 off = q - ring.mid;
				float y = Vector3.Dot(off, side2);
				float x = Vector3.Dot(off, side);
				float ang = Mathf.Atan2(y, x);
				if (ang < 0f)
				{
					ang += (float)Math.PI * 2f;
				}
				int idx = Mathf.Min((int)(ang / ((float)Math.PI * 2f) * 24f), 23);
				ring.reach[idx] = Mathf.Max(ring.reach[idx], Mathf.Sqrt(y * y + x * x));
			}
			float[] was = (float[])ring.reach.Clone();
			for (int i = 0; i < 24; i++)
			{
				if (was[i] > 0f)
				{
					continue;
				}
				float v = 0f;
				for (int s = 1; s < 24 && v <= 0f; s++)
				{
					v = was[(i - s + 24) % 24];
				}
				float v2 = 0f;
				for (int s = 1; s < 24 && v2 <= 0f; s++)
				{
					v2 = was[(i + s) % 24];
				}
				ring.reach[i] = (v + v2) * 0.5f;
			}
			rings.Add(ring);
		}
		return rings.ToArray();

		Vector3 Bind(string bone)
		{
			return bones[bone].bind.inverse.MultiplyPoint3x4(Vector3.zero);
		}
	}

	// ---------------------------------------------------------------- carved eyes

	private void CarveEyes()
	{
		CarveField f = carve;
		if (f == null || f.d == null)
		{
			return;
		}
		if (whole.Count == 0)
		{
			return;
		}
		float thresh = f.radius * 0.5f;
		Vector3 min = f.Min;
		for (int i = 0; i < eyeNames.Length; i++)
		{
			string name = eyeNames[i];
			if (!bones.TryGetValue(name, out (Transform bone, Matrix4x4 bind) entry))
			{
				continue;
			}
			Transform eye = entry.bone;
			if (eye == null)
			{
				continue;
			}
			bool done = false;
			foreach ((Transform eye, Vector3 was) e in eyesOut)
			{
				done |= e.eye == eye;
			}
			if (done)
			{
				continue;
			}
			if (!eyeBalls.TryGetValue(name, out Vector4 ball))
			{
				ball = EyeBall(name);
				eyeBalls[name] = ball;
			}
			if (!(ball.w > 0f))
			{
				continue;
			}
			Vector3 middle = new Vector3(ball.x, ball.y, ball.z);
			for (int j = 0; j < eyeLooks.Length; j++)
			{
				Vector3 p = middle + eyeLooks[j] * ball.w;
				if (FieldAt(f.d, f.n, min, f.cell, p) < thresh)
				{
					ApeFace face = eye.GetComponentInParent<ApeFace>();
					Vector3 scale = (face != null) ? face.Unswelled(eye) : eye.localScale;
					eyesOut.Add((eye, scale));
					eye.localScale = Vector3.zero;
					break;
				}
			}
		}
	}

	private static Vector3[] EyeLooks()
	{
		List<Vector3> list = new List<Vector3>();
		list.Add(Vector3.zero);
		for (int x = -1; x < 2; x++)
		{
			for (int y = -1; y < 2; y++)
			{
				for (int z = -1; z < 2; z++)
				{
					if ((x | y | z) != 0)
					{
						list.Add(new Vector3(x, y, z).normalized);
					}
				}
			}
		}
		return list.ToArray();
	}

	private Vector4 EyeBall(string name)
	{
		if (!bones.TryGetValue(name, out (Transform bone, Matrix4x4 bind) entry))
		{
			return Vector4.zero;
		}
		Vector3 at = entry.bind.inverse.MultiplyPoint3x4(Vector3.zero);
		Vector3 far;
		if (bones.TryGetValue((name == "eye_L") ? "eye_R" : "eye_L", out (Transform bone, Matrix4x4 bind) otherEye))
		{
			far = otherEye.bind.inverse.MultiplyPoint3x4(Vector3.zero);
		}
		else
		{
			far = at + Vector3.one * 1000f;
		}
		List<Vector3> pts = new List<Vector3>();
		foreach ((SkinnedMeshRenderer skin, Mesh mesh, Material[] mats) w in whole)
		{
			Mesh mesh = w.mesh;
			Material[] mats = w.mats;
			if (mesh == null || mats == null)
			{
				continue;
			}
			if (!mesh.isReadable)
			{
				continue;
			}
			Vector3[] verts = Vertices(mesh);
			HashSet<int> seen = new HashSet<int>();
			for (int sub = 0; sub < mesh.subMeshCount && sub < mats.Length; sub++)
			{
				if (mats[sub] == null)
				{
					continue;
				}
				if (!mats[sub].name.Contains("Eye"))
				{
					continue;
				}
				int[] tris = mesh.GetTriangles(sub);
				foreach (int t in tris)
				{
					if (!seen.Add(t))
					{
						continue;
					}
					Vector3 v = verts[t];
					if ((v - at).sqrMagnitude < (v - far).sqrMagnitude)
					{
						pts.Add(v);
					}
				}
			}
		}
		if (pts.Count == 0)
		{
			return Vector4.zero;
		}
		Vector3 sum = Vector3.zero;
		foreach (Vector3 p in pts)
		{
			sum += p;
		}
		Vector3 mid = sum / pts.Count;
		float radius = 0f;
		foreach (Vector3 p in pts)
		{
			radius = Mathf.Max(radius, Vector3.Distance(p, mid));
		}
		return new Vector4(mid.x, mid.y, mid.z, radius);
	}

	// ---------------------------------------------------------------- carved nubs (stump caps inside the carve)

	private void CarveNubs()
	{
		if (!HasBone("spine"))
		{
			return;
		}
		float near = carve.radius * 0.25f;
		if (copy != null && copy.parts != null)
		{
			for (int i = 0; i < copy.parts.Length; i++)
			{
				CarveNub(copy.parts[i].stump, near);
			}
		}
		if (corpse != null)
		{
			GameObject[] stumps = corpse.stumps;
			for (int i = 0; i < stumps.Length; i++)
			{
				CarveNub(stumps[i], near);
			}
		}
	}

	private void CarveNub(GameObject nub, float near)
	{
		if (nub == null || !nub.activeSelf)
		{
			return;
		}
		if (CarveGone(OnBody("spine", nub.transform.position)) < near)
		{
			nub.SetActive(false);
		}
	}

	// ---------------------------------------------------------------- the cut plane across an arm

	internal bool AcrossLimb(GoreSection section, Vector3 at, out GillaRip.Along along)
	{
		along = default(GillaRip.Along);
		Find();
		string side;
		if (section == GoreSection.ArmL)
		{
			side = "_L";
		}
		else
		{
			if (section != GoreSection.ArmR)
			{
				return false;
			}
			side = "_R";
		}
		if (!bones.TryGetValue("upperarm" + side, out (Transform bone, Matrix4x4 bind) upper))
		{
			return false;
		}
		if (!bones.TryGetValue("lowerarm" + side, out (Transform bone, Matrix4x4 bind) lower))
		{
			return false;
		}
		if (!bones.TryGetValue("hand" + side, out (Transform bone, Matrix4x4 bind) hand))
		{
			return false;
		}
		Vector3 pu = upper.bind.inverse.MultiplyPoint3x4(Vector3.zero);
		Vector3 pl = lower.bind.inverse.MultiplyPoint3x4(Vector3.zero);
		Vector3 ph = hand.bind.inverse.MultiplyPoint3x4(Vector3.zero);
		Vector3 tip = ph + (ph - pl) * 0.45f;
		float d0 = ToSegment(at, pu, pl, out Vector3 n0);
		float d1 = ToSegment(at, pl, ph, out Vector3 n1);
		float d2 = ToSegment(at, ph, tip, out Vector3 n2);
		Vector3 a;
		Vector3 b;
		Vector3 nearest;
		if (d2 < d1 && d2 < d0)
		{
			a = ph;
			b = tip;
			nearest = n2;
		}
		else if (d0 > d1)
		{
			a = pl;
			b = ph;
			nearest = n1;
		}
		else
		{
			a = pu;
			b = pl;
			nearest = n0;
		}
		Vector3 dir = b - a;
		float sq = dir.sqrMagnitude;
		if (sq < 1E-10f)
		{
			return false;
		}
		float len = Mathf.Sqrt(sq);
		Vector3 n = (len > 1E-05f) ? dir / len : Vector3.zero;
		float t = Vector3.Dot(nearest - a, n);
		if (t < len * 0.08f)
		{
			t = len * 0.08f;
		}
		else if (t > len * 0.92f)
		{
			t = len * 0.92f;
		}
		Vector3 p = a + n * t;
		along = GillaRip.Along.Across(n, Vector3.Dot(n, p));
		return true;
	}
}
