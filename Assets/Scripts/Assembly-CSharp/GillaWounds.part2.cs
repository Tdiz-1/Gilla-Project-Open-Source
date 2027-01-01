// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// This file: the carve field (the sharp tools' voxel cut inside the body): what it says about itself, painting the
// tool's shape into it, growing its window, the lumpy noise of its walls, sending it to the GPU, and what becomes
// of its walls when a part is sawn or torn off.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaWounds
{
	// the name of the wall pieces the carve's walls are drawn with (PutCarve makes them under this name)
	private const string CarveWallNameF1 = "GoreBone_Carve";

	// ---- what the carve says about itself ----

	public bool Carved => carve != null;

	public bool CarveWalled => carve != null && carve.walls.Count > 0;

	public int CarveWallPieces => carve != null ? carve.walls.Count : 0;

	public int CarveWallPoints
	{
		get
		{
			if (carve == null)
			{
				return 0;
			}
			int n = 0;
			foreach (var w in carve.walls)
			{
				if (w.mesh != null)
				{
					n += w.mesh.vertexCount;
				}
			}
			return n;
		}
	}

	public Vector2Int CarveWinding => carve != null ? new Vector2Int(carve.wrong, carve.faces) : Vector2Int.zero;

	public Vector3Int CarveBox => carve != null ? carve.n : Vector3Int.zero;

	public float CarveCell => carve != null ? carve.cell : 0f;

	public float CarveRadius => carve != null ? carve.radius : 0f;

	public float CarveTaper => carve != null ? carve.taper : 0f;

	public Texture CarveTexture => carve != null ? carve.tex : null;

	public int CarveVersion => carve != null ? carve.version : 0;

	public string CarveFieldSaid
	{
		get
		{
			if (carve == null)
			{
				return "no field";
			}
			return string.Format("its field at {0} of {1}, {2} cubes of {3:0.0000}, radius {4:0.0000}, taper {5:0.00}, v{6}", carve.at, carve.most, carve.n, carve.cell, carve.radius, carve.taper, carve.version);
		}
	}

	// How deep the carve is at a world point on a section (its field's distance, in metres; 10000 out of it).
	public float CarveGoneAt(GoreSection section, Vector3 world)
	{
		string bone = SawBone(section, world);
		if (!HasBone(bone))
		{
			return 10000f;
		}
		return CarveGone(OnBody(bone, world));
	}

	// How far under the skin a world point is, as the depth field has it, in carve radii; votes says how it got that.
	public float CarveDepthAt(GoreSection section, Vector3 world, out string votes)
	{
		votes = "no depth kept";
		CarveField f = carve;
		if (f == null || f.depth == null)
		{
			return float.NaN;
		}
		string bone = SawBone(section, world);
		if (!HasBone(bone))
		{
			votes = "no bone";
			return float.NaN;
		}
		Vector3 body = OnBody(bone, world);
		float r = Mathf.Max(f.radius, 1E-05f);
		votes = f.depth.Say(body, r);
		return f.depth.Under(body, 0f) / r;
	}

	public int CarveWallsOn(GoreSection section, bool drawn = false)
	{
		if (carve == null)
		{
			return 0;
		}
		int n = 0;
		foreach (var w in carve.walls)
		{
			if (w.section != section)
			{
				continue;
			}
			if (drawn && (w.mesh == null || w.mesh.vertexCount < 1))
			{
				continue;
			}
			n++;
		}
		return n;
	}

	public string CarveSay()
	{
		CarveField f = carve;
		if (f == null)
		{
			return "not carved";
		}
		Find();
		StringBuilder sb = new StringBuilder();
		sb.Append("skins:");
		for (int i = 0; i < whole.Count; i++)
		{
			Mesh mesh = CarveSkinMesh(i);
			SkinnedMeshRenderer skin = whole[i].skin;
			string name = skin != null ? skin.name : "gone";
			string off = CarveSkinOff(i) ? " (off)" : "";
			int points = mesh != null ? mesh.vertexCount : 0; // RECOVERY: unsure — what it shows with no mesh
			sb.Append(string.Format(" {0}{1} {2}", name, off, points));
		}
		sb.Append("; been in:");
		HashSet<GoreSection> seen = new HashSet<GoreSection>();
		foreach (var b in f.been)
		{
			if (!seen.Add(b.section))
			{
				continue;
			}
			string note = (CarveGoneOn(b.section) || (b.section == GoreSection.Head && Headless)) ? " (gone)" : "";
			sb.Append(string.Format(" {0}{1}", b.section, note));
		}
		sb.Append(string.Format("; bones spine {0}, head {1}; changed {2}, walls made for {3}{4}; walls:", bones.ContainsKey("spine"), bones.ContainsKey("head"), f.version, f.builtVersion, (f.making != null) ? ", making" : ""));
		foreach (GoreSection s in Enum.GetValues(typeof(GoreSection)))
		{
			int n = CarveWallsOn(s, true);
			if (n >= 1)
			{
				sb.Append(string.Format(" {0} {1}", s, n));
			}
		}
		string faces = string.Format("; faces {0} of {1} ({2} outside the body, {3} in no part that has walls, {4} drawn nowhere, {5} on bones gone)", f.faces, f.iso, f.outside, f.noPart, f.unseen, f.lost);
		string closed = string.Format("; its skin closed by {0} pieces of the flesh in its cuts", f.closedBy);
		sb.Append(string.Concat(faces, closed, "; its depth made with: ", (f.depth != null) ? f.depth.madeWith : "none kept"));
		return sb.ToString();
	}

	// The carve field's distance at a body-space point (metres; 10000 out of the field).
	public float CarveGone(Vector3 body)
	{
		CarveField f = carve;
		if (f == null || f.d == null)
		{
			return 10000f;
		}
		return FieldAt(f.d, f.n, f.Min, f.cell, body);
	}

	private static float FieldAt(byte[] d, Vector3Int n, Vector3 min, float cell, Vector3 body)
	{
		float fx = (body.x - min.x) / cell - 0.5f;
		float fy = (body.y - min.y) / cell - 0.5f;
		float fz = (body.z - min.z) / cell - 0.5f;
		int i = Mathf.FloorToInt(fx);
		int j = Mathf.FloorToInt(fy);
		int k = Mathf.FloorToInt(fz);
		if (i < 0 || j < 0 || k < 0 || i >= n.x - 1 || j >= n.y - 1 || k >= n.z - 1)
		{
			return 10000f;
		}
		float tx = fx - i;
		float ty = fy - j;
		float tz = fz - k;
		int row = n.x;
		int slab = n.x * n.y;
		int at = (k * n.y + j) * n.x + i;
		float c00 = Mathf.Lerp(d[at], d[at + 1], tx);
		float c10 = Mathf.Lerp(d[at + row], d[at + row + 1], tx);
		float c01 = Mathf.Lerp(d[at + slab], d[at + slab + 1], tx);
		float c11 = Mathf.Lerp(d[at + slab + row], d[at + slab + row + 1], tx);
		float c = Mathf.Lerp(Mathf.Lerp(c00, c10, ty), Mathf.Lerp(c01, c11, ty), tz);
		return (c - 128f) * 0.0625f * cell;
	}

	// ---- carving ----

	// One stroke of a sharp tool: its tip is depth into the body along way from entry, its shaft reaching back out.
	// slot is which of the two passes (hands) it is; a pass that carved just now sweeps (now) or eases to the new spot.
	public void Carve(int slot, GoreSection section, Vector3 entry, Vector3 way, float radius, float taper, float depth, bool fresh, bool now)
	{
		if (slot < 0 || slot >= carvePasses.Length || radius <= 0f || way.sqrMagnitude < 1E-08f)
		{
			return;
		}
		Find();
		if (fitted != null)
		{
			return;
		}
		if (section == GoreSection.Head && Headless)
		{
			return;
		}
		if (Gone(section))
		{
			return;
		}
		Open();
		way = way.normalized;
		taper = Mathf.Max(taper, 0.05f);
		if (carve == null)
		{
			CarveBegin(radius, taper, way, entry);
			if (carve == null)
			{
				return;
			}
		}
		CarvePass p = carvePasses[slot];
		float d = Mathf.Max(depth, 0f);
		float reach = radius * 1.6f;
		if (p.easing)
		{
			CarveEaseOn(p, 1f);
		}
		Vector3 tip = entry + way * d;
		Vector3 back = entry - way * reach;
		if (p.has && !fresh && Time.time - p.at < 1f)
		{
			if (now)
			{
				CarveSweep(p.tip, p.back, tip, back, radius, taper, section);
			}
			else
			{
				p.easing = true;
				p.fromTip = p.tip;
				p.fromBack = p.back;
				p.from = Time.time;
				p.section = section;
				p.steps = CarveStepsBetween(p.tip, p.back, tip, back, radius, taper);
				p.done = 0;
			}
		}
		else
		{
			CarvePaint(tip, back, radius, taper);
			Been(tip, section);
		}
		p.tip = tip;
		p.has = true;
		p.back = back;
		p.radius = radius;
		p.taper = taper;
		p.at = Time.time;
	}

	// Takes another body's carve as this one's own (a copy of its field).
	internal void CarveFrom(GillaWounds from)
	{
		if (from == null || from.carve == null || from.carve.d == null)
		{
			return;
		}
		Find();
		if (fitted != null)
		{
			return;
		}
		Open();
		EndCarve();
		CarveField src = from.carve;
		CarveField f = new CarveField();
		f.origin = src.origin;
		f.cell = src.cell;
		f.radius = src.radius;
		f.taper = src.taper;
		f.at = src.at;
		f.n = src.n;
		f.most = src.most;
		f.d = (byte[])src.d.Clone();
		f.axis = src.axis;
		f.shift = src.shift;
		f.dirty = true;
		f.boxed = true;
		f.version = 1;
		f.been.AddRange(src.been);
		carve = f;
		CarveUpload();
	}

	public void EndCarve()
	{
		CarveField f = carve;
		if (f != null)
		{
			foreach (var w in f.walls)
			{
				DropCarveWall(w.go, w.mesh);
			}
			f.walls.Clear();
		}
		carve = null;
		foreach (CarvePass p in carvePasses)
		{
			p.has = false;
			p.easing = false;
		}
		CarveUniforms();
		if (f != null && f.tex != null)
		{
			UnityEngine.Object.Destroy(f.tex);
		}
	}

	// A part is sawn off along a plane: the walls on that part go with the piece (cut to its side of the plane),
	// the walls on other parts that reach into the piece's box are copied onto it.
	internal void CarveSawn(GoreSection section, GillaRip.Along along, int keep, GameObject piece, Bounds? part = null)
	{
		CarveField f = carve;
		if (f == null)
		{
			return;
		}
		TornPiece torn = piece != null ? piece.GetComponent<TornPiece>() : null;
		Bounds box = part ?? default(Bounds);
		box.Expand(f.radius * 4f);
		for (int i = f.walls.Count - 1; i >= 0; i--)
		{
			GameObject go = f.walls[i].go;
			Mesh mesh = f.walls[i].mesh;
			GoreSection sec = f.walls[i].section;
			if (sec == section)
			{
				f.walls.RemoveAt(i);
				int at = pieces.FindIndex(x => x.go == go);
				if (at >= 0)
				{
					pieces.RemoveAt(at);
				}
				wallMeshes.Remove(mesh);
				Mesh past = (piece != null && go != null && mesh != null) ? CarvePast(mesh, along, keep) : null;
				if (past == null)
				{
					if (go != null)
					{
						go.transform.SetParent(null, true);
						go.SetActive(false);
						UnityEngine.Object.Destroy(go);
					}
					if (mesh != null)
					{
						UnityEngine.Object.Destroy(mesh);
					}
					continue;
				}
				MeshFilter mf = go.GetComponent<MeshFilter>();
				mf.sharedMesh = past;
				UnityEngine.Object.Destroy(mesh);
				if (!go.TryGetComponent<GillaWoundBend>(out var bend))
				{
					bend = go.AddComponent<GillaWoundBend>();
				}
				if (bend.other != null)
				{
					bend.Freeze();
				}
				if (mf.sharedMesh == past)
				{
					bend.Keep(past);
				}
				else
				{
					UnityEngine.Object.Destroy(past);
				}
				go.transform.SetParent(piece.transform, true);
				if (torn != null)
				{
					foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
					{
						r.sharedMaterials = torn.Own(r.sharedMaterials);
					}
				}
			}
			else if (piece != null && part.HasValue && go != null && mesh != null)
			{
				Mesh past = CarvePast(mesh, along, keep, box);
				if (past != null)
				{
					CarveCopyPast(go, past, piece, torn);
				}
			}
		}
		if (piece != null)
		{
			// the piece's walls are cut away on the body's side of the plane
			Vector4 plane = new Vector4(along.n.x, along.n.y, along.n.z, along.off) * (-keep);
			foreach (Renderer r in piece.GetComponentsInChildren<Renderer>(true))
			{
				if (r.name != CarveWallNameF1)
				{
					continue;
				}
				foreach (Material m in r.sharedMaterials)
				{
					if (m != null && m.HasProperty(CutPlaneId))
					{
						m.SetVector(CutPlaneId, plane);
					}
				}
			}
		}
		f.builtVersion = -1;
	}

	private void CarveCopyPast(GameObject from, Mesh past, GameObject piece, TornPiece torn)
	{
		GameObject go = new GameObject(CarveWallNameF1);
		go.layer = from.layer;
		go.transform.SetParent(from.transform.parent, false);
		go.transform.SetLocalPositionAndRotation(from.transform.localPosition, from.transform.localRotation);
		go.transform.localScale = from.transform.localScale;
		MeshFilter mf = go.AddComponent<MeshFilter>();
		mf.sharedMesh = past;
		MeshRenderer mr = go.AddComponent<MeshRenderer>();
		Material[] mats = from.TryGetComponent<MeshRenderer>(out var r) ? r.sharedMaterials : new Material[1] { wallMat };
		mr.sharedMaterials = mats;
		mr.shadowCastingMode = ShadowCastingMode.Off;
		GillaWoundBend bend = go.AddComponent<GillaWoundBend>();
		if (from.TryGetComponent<GillaWoundBend>(out var fromBend) && fromBend.other != null)
		{
			bend.other = fromBend.other;
			bend.bind = fromBend.bind;
		}
		bend.Bend();
		if (bend.other != null)
		{
			bend.Freeze();
		}
		if (mf.sharedMesh == past)
		{
			bend.Keep(past);
		}
		else
		{
			UnityEngine.Object.Destroy(past);
		}
		go.transform.SetParent(piece.transform, true);
		if (torn != null)
		{
			mr.sharedMaterials = torn.Own(mr.sharedMaterials);
		}
	}

	// The triangles of a wall mesh on the kept side of a plane (any corner past it), within a box if given.
	private static Mesh CarvePast(Mesh mesh, GillaRip.Along along, int keep, Bounds? within = null)
	{
		if (!mesh.isReadable)
		{
			return null;
		}
		Vector3[] v = mesh.vertices;
		int[] t = mesh.triangles;
		List<int> list = new List<int>(t.Length);
		for (int i = 0; i + 2 < t.Length; i += 3)
		{
			Vector3 a = v[t[i]];
			Vector3 b = v[t[i + 1]];
			Vector3 c = v[t[i + 2]];
			if (along.In(a).x * keep >= 0f && along.In(b).x * keep >= 0f && along.In(c).x * keep >= 0f)
			{
				continue;
			}
			if (within.HasValue && !within.Value.Contains((a + b + c) / 3f))
			{
				continue;
			}
			list.Add(t[i]);
			list.Add(t[i + 1]);
			list.Add(t[i + 2]);
		}
		if (list.Count == 0)
		{
			return null;
		}
		Mesh m = UnityEngine.Object.Instantiate(mesh);
		m.name = mesh.name + "_Past";
		m.SetTriangles(list, 0);
		m.SetUVs(5, new List<Vector3>(v));
		m.RecalculateBounds();
		return m;
	}

	// A sawn-off piece keeps a still copy of the carve field, so its cut stays drawn after the body's field moves on.
	private void CarveSnapshot(GameObject piece, TornPiece torn)
	{
		CarveField f = carve;
		if (f == null || f.d == null || f.tex == null || piece == null || torn == null)
		{
			return;
		}
		byte[] data;
		Vector3Int dims;
		Vector3 min;
		if (f.builtD != null && f.builtN.x * f.builtN.y * f.builtN.z == f.builtD.Length)
		{
			data = f.builtD;
			dims = f.builtN;
			min = f.builtMin;
		}
		else
		{
			data = f.d;
			dims = f.n;
			min = f.Min;
		}
		Texture3D tex = new Texture3D(dims.x, dims.y, dims.z, TextureFormat.R8, false);
		tex.name = "GoreCarve_Piece";
		tex.wrapMode = TextureWrapMode.Clamp;
		tex.filterMode = FilterMode.Bilinear;
		tex.anisoLevel = 0;
		tex.SetPixelData(data, 0);
		tex.Apply(false, true);
		piece.AddComponent<GillaCarveSnapshot>().tex = tex;
		foreach (Renderer r in piece.GetComponentsInChildren<Renderer>(true))
		{
			bool chunks;
			if (r.name == "SawnFlesh" || r.name == "SawnFleshBefore")
			{
				chunks = true;
			}
			else if (r.gameObject == piece)
			{
				chunks = false;
			}
			else
			{
				continue;
			}
			foreach (Material m in r.sharedMaterials)
			{
				if (m == null || !m.HasProperty(CarveFieldId))
				{
					continue;
				}
				m.SetTexture(CarveFieldId, tex);
				m.SetVector(CarveMinId, new Vector4(min.x, min.y, min.z, f.cell));
				m.SetVector(CarveSizeId, new Vector4(1f / (f.cell * dims.x), 1f / (f.cell * dims.y), 1f / (f.cell * dims.z), f.radius));
				if (chunks)
				{
					m.SetFloat(CarveOnId, 1f);
				}
			}
		}
	}

	private void DropCarveWall(GameObject go, Mesh mesh)
	{
		int at = go != null ? pieces.FindIndex(x => x.go == go) : -1;
		if (at >= 0)
		{
			pieces.RemoveAt(at);
		}
		if (go != null)
		{
			go.transform.SetParent(null, true);
			go.SetActive(false);
			UnityEngine.Object.Destroy(go);
		}
		if (mesh != null)
		{
			wallMeshes.Remove(mesh);
			UnityEngine.Object.Destroy(mesh);
		}
	}

	// A part is torn off: its walls go with the piece; the other parts' walls that hung under the torn root stay on the body.
	private void CarveOff(GoreSection section, Transform piece, Transform root)
	{
		CarveField f = carve;
		if (f == null)
		{
			return;
		}
		TornArm arm = piece != null ? piece.GetComponent<TornArm>() : null;
		TornPiece torn = piece != null ? piece.GetComponent<TornPiece>() : null;
		if (torn == null && arm != null)
		{
			torn = arm.Piece;
		}
		for (int i = f.walls.Count - 1; i >= 0; i--)
		{
			GameObject go = f.walls[i].go;
			Mesh mesh = f.walls[i].mesh;
			GoreSection sec = f.walls[i].section;
			if (sec == section)
			{
				f.walls.RemoveAt(i);
				int at = pieces.FindIndex(x => x.go == go);
				if (at >= 0)
				{
					pieces.RemoveAt(at);
				}
				wallMeshes.Remove(mesh);
				if (go == null || piece == null)
				{
					if (go != null)
					{
						go.transform.SetParent(null, true);
						go.SetActive(false);
						UnityEngine.Object.Destroy(go);
					}
					if (mesh != null)
					{
						UnityEngine.Object.Destroy(mesh);
					}
					continue;
				}
				if (go.transform.IsChildOf(transform))
				{
					GillaWoundBend.Settle(go.transform, arm != null ? root : null);
					if (arm != null)
					{
						arm.TakeGore(go.transform, go.transform.parent);
					}
					else
					{
						go.transform.SetParent(piece, true);
					}
				}
				if (!go.TryGetComponent<GillaWoundBend>(out var bend))
				{
					bend = go.AddComponent<GillaWoundBend>();
				}
				if (arm == null && bend.other != null)
				{
					bend.Freeze();
				}
				MeshFilter mf = go.GetComponent<MeshFilter>();
				if (mesh != null)
				{
					if (mf != null && mf.sharedMesh == mesh)
					{
						bend.Keep(mesh);
					}
					else
					{
						UnityEngine.Object.Destroy(mesh);
					}
				}
				if (torn != null)
				{
					foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
					{
						r.sharedMaterials = torn.Own(r.sharedMaterials);
					}
				}
			}
			else
			{
				if (go == null || root == null)
				{
					continue;
				}
				if (go.transform.IsChildOf(root))
				{
					go.transform.SetParent(root.parent, true);
				}
				if (go.TryGetComponent<GillaWoundBend>(out var b) && b.other != null && b.other.IsChildOf(root))
				{
					b.Freeze();
				}
			}
		}
	}

	// Opens the carve field round the whole body: its grid is as big as the body's box and seven cells more each way;
	// its window (at, n) starts empty and grows where the tool goes (CarveCover).
	private void CarveBegin(float radius, float taper, Vector3 way, Vector3 entry)
	{
		bool any = false;
		Bounds body = default(Bounds);
		foreach (var w in whole)
		{
			if (w.mesh == null)
			{
				continue;
			}
			Bounds b = Box(w.mesh);
			if (!any)
			{
				body = b;
				any = true;
			}
			else
			{
				body.Encapsulate(b);
			}
		}
		if (!any)
		{
			return;
		}
		float cell = Mathf.Clamp(radius / 3f, 0.002f, 0.03f);
		CarveField f = new CarveField();
		f.cell = cell;
		f.radius = radius;
		f.taper = taper;
		float m = way.magnitude;
		f.axis = m > 1E-05f ? way / m : Vector3.zero;
		float margin = cell * 7f;
		f.origin = body.min - Vector3.one * margin;
		Vector3 size = body.size;
		f.most = new Vector3Int(
			Mathf.CeilToInt((size.x + 2f * margin * Vector3.one.x) / cell) + 1,
			Mathf.CeilToInt((size.y + 2f * margin * Vector3.one.y) / cell) + 1,
			Mathf.CeilToInt((size.z + 2f * margin * Vector3.one.z) / cell) + 1);
		// its lumps are shifted by where it was first cut, so no two bodies' walls look the same
		int a = Mathf.RoundToInt(entry.x * 5000f);
		int b2 = Mathf.RoundToInt(entry.y * 5000f);
		int c = Mathf.RoundToInt(entry.z * 5000f);
		System.Random rng = new System.Random(a * 73 + b2 * 179 + c * 283);
		float sx = (float)rng.NextDouble();
		float sy = (float)rng.NextDouble();
		f.shift = new Vector2(sx, sy);
		carve = f;
	}

	// Notes the parts the carve has been in (no more than 1024, none twice in a row close together).
	private void Been(Vector3 tip, GoreSection section)
	{
		CarveField f = carve;
		List<(Vector3 tip, GoreSection section)> been = f.been;
		if (been.Count >= 1)
		{
			var last = been[been.Count - 1];
			if (last.section == section && (double)(last.tip - tip).sqrMagnitude < (double)(f.radius * f.radius) * 0.25)
			{
				return;
			}
		}
		if (been.Count > 1023)
		{
			return;
		}
		been.Add((tip, section));
	}

	// The field's cells over a box (lo..hi, body space), in its window; the window grows (six cells of slack, at most
	// 96 cells a side) to take in the box. False if none of the box is in the field.
	private bool CarveCover(Vector3 lo, Vector3 hi, out Vector3Int a, out Vector3Int b)
	{
		CarveField f = carve;
		a = new Vector3Int(
			(int)Mathf.Floor((lo.x - f.origin.x) / f.cell - 0.5f),
			(int)Mathf.Floor((lo.y - f.origin.y) / f.cell - 0.5f),
			(int)Mathf.Floor((lo.z - f.origin.z) / f.cell - 0.5f));
		b = new Vector3Int(
			(int)Mathf.Ceil((hi.x - f.origin.x) / f.cell - 0.5f),
			(int)Mathf.Ceil((hi.y - f.origin.y) / f.cell - 0.5f),
			(int)Mathf.Ceil((hi.z - f.origin.z) / f.cell - 0.5f));
		a = Vector3Int.Max(a, Vector3Int.zero);
		b = Vector3Int.Min(b, f.most - Vector3Int.one);
		if (a.x > b.x || a.y > b.y || a.z > b.z)
		{
			return false;
		}
		Vector3Int end = f.at + f.n - Vector3Int.one;
		if (f.d != null && a.x >= f.at.x && a.y >= f.at.y && a.z >= f.at.z && b.x <= end.x && b.y <= end.y && b.z <= end.z)
		{
			a -= f.at;
			b -= f.at;
			return true;
		}
		// grow the window
		Vector3Int nlo = a - new Vector3Int(6, 6, 6);
		Vector3Int nhi = b + new Vector3Int(6, 6, 6);
		if (f.d != null)
		{
			for (int c = 0; c < 3; c++)
			{
				nlo[c] = a[c] < f.at[c] ? Mathf.Min(f.at[c], nlo[c]) : f.at[c];
				nhi[c] = b[c] > end[c] ? Mathf.Max(end[c], nhi[c]) : end[c];
			}
		}
		nlo = Vector3Int.Max(nlo, Vector3Int.zero);
		nhi = Vector3Int.Min(nhi, f.most - Vector3Int.one);
		for (int c = 0; c < 3; c++)
		{
			if (nhi[c] - nlo[c] + 1 >= 97)
			{
				if (b[c] < nhi[c] - 6)
				{
					nhi[c] = nlo[c] + 95;
				}
				else
				{
					nlo[c] = nhi[c] - 95;
				}
				a[c] = Mathf.Max(a[c], nlo[c]);
				b[c] = Mathf.Min(b[c], nhi[c]);
			}
		}
		Vector3Int nn = nhi - nlo + Vector3Int.one;
		byte[] nd = new byte[nn.x * nn.y * nn.z];
		for (int i = 0; i < nd.Length; i++)
		{
			nd[i] = byte.MaxValue;
		}
		if (f.d != null)
		{
			int x0 = Mathf.Max(nlo.x, f.at.x);
			int y0 = Mathf.Max(nlo.y, f.at.y);
			int z0 = Mathf.Max(nlo.z, f.at.z);
			int x1 = Mathf.Min(nhi.x, end.x);
			int y1 = Mathf.Min(nhi.y, end.y);
			int z1 = Mathf.Min(nhi.z, end.z);
			if (x1 >= x0)
			{
				for (int z = z0; z <= z1; z++)
				{
					for (int y = y0; y <= y1; y++)
					{
						int from = ((z - f.at.z) * f.n.y + (y - f.at.y)) * f.n.x + (x0 - f.at.x);
						int to = ((z - nlo.z) * nn.y + (y - nlo.y)) * nn.x + (x0 - nlo.x);
						Buffer.BlockCopy(f.d, from, nd, to, x1 - x0 + 1);
					}
				}
			}
		}
		f.d = nd;
		f.at = nlo;
		f.n = nn;
		f.dirty = true;
		f.boxed = true;
		f.version++;
		if (a.x > b.x || a.y > b.y || a.z > b.z)
		{
			return false;
		}
		a -= f.at;
		b -= f.at;
		return true;
	}

	// Paints one pose of the tool into the field: a tapered shaft from the tip back along the tool, rounded at the tip,
	// with a swelling round where it went in, the walls roughened by the lumps. The field keeps the nearest of all.
	private void CarvePaint(Vector3 tip, Vector3 back, float radius, float taper)
	{
		CarveField f = carve;
		Vector3 dv = back - tip;
		float len = dv.magnitude;
		if (len < 1E-06f)
		{
			return;
		}
		float inLen = len + radius * -1.6f; // how far in the tip went past the entry
		float inside = Mathf.Max(inLen, 0f);
		float sa = Mathf.Min(inside / 0.15f, 1f);
		float sb = Mathf.Min(inside / 0.12f, 1f);
		float bulb = (sa * sa * (3f - 2f * sa) * 0.35f + 1f) * radius; // the shaft's widest
		float lip = (sb * sb * (3f - 2f * sb) * 0.45f + 1.1f) * radius; // the swelling at the entry, across
		float pad = Mathf.Max(bulb, lip) + radius * 0.6f + f.cell * 5f;
		Vector3 lo = Vector3.Min(tip, back) - Vector3.one * pad;
		Vector3 hi = Vector3.Max(tip, back) + Vector3.one * pad;
		if (!CarveCover(lo, hi, out var a, out var b))
		{
			return;
		}
		Vector3 min = f.Min;
		byte[] d = f.d;
		int nx = f.n.x;
		int ny = f.n.y;
		byte[] lumps = CarveLumps();
		if (a.z > b.z)
		{
			return;
		}
		float cell = f.cell;
		float slopeK = 1f / Mathf.Sqrt(taper * taper + 1f);
		float lipK = 1f / (lip * lip);
		float lipK2 = lipK * lipK;
		float half = radius * 0.5f;
		float halfK = 1f / (half * half);
		float halfK2 = halfK * halfK;
		Vector3 u = dv / len;
		float tGrown = bulb / taper;
		float tipR = radius * 0.12f;
		float tipShare = tipR / Mathf.Max(bulb, 1E-06f);
		float scale = 16f / cell;
		Vector3 rel = new Vector3(min.x + cell * 0.5f - tip.x, min.y + cell * 0.5f - tip.y, min.z + cell * 0.5f - tip.z);
		Vector3 e = u * inLen; // the entry, from the tip
		float lumpAmp = radius * 0.6f * 0.003921569f;
		float blockR = pad + cell * 2f * 1.7321f;
		float blockR2 = blockR * blockR;
		int ox = (int)(f.shift.x * 32f) + f.at.x;
		int oy = (int)(f.shift.y * 32f) + f.at.y;
		int oz = (int)((f.shift.x + f.shift.y) * 16f) + f.at.z;
		bool changed = false;
		for (int z0 = a.z; z0 <= b.z; z0 += 4)
		{
			int z1 = Mathf.Min(z0 + 3, b.z);
			float bz = rel.z + cell * (z0 + 1.5f);
			for (int y0 = a.y; y0 <= b.y; y0 += 4)
			{
				int y1 = Mathf.Min(y0 + 3, b.y);
				float by = rel.y + cell * (y0 + 1.5f);
				for (int x0 = a.x; x0 <= b.x; x0 += 4)
				{
					// a 4x4x4 block wholly away from the shaft is skipped
					float bx = rel.x + cell * (x0 + 1.5f);
					float bt = Mathf.Clamp(u.x * bx + u.y * by + u.z * bz, 0f, len);
					float qx = bx - u.x * bt;
					float qy = by - u.y * bt;
					float qz = bz - u.z * bt;
					if (qx * qx + qy * qy + qz * qz > blockR2)
					{
						continue;
					}
					int x1 = Mathf.Min(x0 + 3, b.x);
					for (int z = z0; z <= z1; z++)
					{
						float pz = rel.z + cell * z;
						float ez = pz - e.z;
						int lz = ((z + oz) & 31) << 10;
						for (int y = y0; y <= y1; y++)
						{
							float py = rel.y + cell * y;
							float ey = py - e.y;
							int lzy = lz | (((y + oy) & 31) << 5);
							int at = (z * ny + y) * nx + x0;
							for (int x = x0; x <= x1; x++, at++)
							{
								float px = rel.x + cell * x;
								float s = u.x * px + u.y * py + u.z * pz;
								float dist;
								if (s > 0f)
								{
									float t = s < len ? s : len;
									float cx = px - u.x * t;
									float cy = py - u.y * t;
									float cz = pz - u.z * t;
									float off = Mathf.Sqrt(cx * cx + cy * cy + cz * cz);
									float grow = Mathf.Min(t * taper, bulb);
									float r = tipR + grow;
									float k = t < tGrown ? slopeK : 1f;
									dist = k * (tipShare * grow - r + off);
									if (s > len && s - len > dist)
									{
										dist = s - len;
									}
								}
								else
								{
									dist = Mathf.Sqrt(px * px + py * py + pz * pz) - tipR;
								}
								// the swelling round the entry: an ellipsoid, wide across the tool and short along it
								float ex = px - e.x;
								float along = u.x * ex + u.y * ey + u.z * ez;
								float along2 = along * along;
								float across2 = ex * ex + ey * ey + ez * ez - along2;
								if (across2 < 0f)
								{
									across2 = 0f;
								}
								float g = Mathf.Sqrt(lipK2 * across2 + halfK2 * along2);
								float ell = -half;
								if (g > 1E-12f)
								{
									float q = Mathf.Sqrt(lipK * across2 + halfK * along2);
									ell = q * (q - 1f) / g;
								}
								if (ell < dist)
								{
									dist = ell;
								}
								int lump = lumps[lzy | ((x + ox) & 31)];
								int v = (int)(scale * (dist - lumpAmp * lump) + 128.5f);
								if (v < 0)
								{
									v = 0;
								}
								if (v < d[at])
								{
									d[at] = (byte)v;
									changed = true;
								}
							}
						}
					}
				}
			}
		}
		if (changed)
		{
			f.dirty = true;
			f.version++;
		}
	}

	private static float Smooth01(float x)
	{
		if (x < 0f)
		{
			return 0f;
		}
		if (x > 1f)
		{
			return 1f;
		}
		return x * x * (3f - 2f * x);
	}

	// The lumps the carve's walls are roughened with: a 32x32x32 tiling noise (three octaves), as bytes, made once.
	private static byte[] CarveLumps()
	{
		if (carveLumps != null)
		{
			return carveLumps;
		}
		System.Random rng = new System.Random(20261209);
		float[] Lattice(int every)
		{
			int m = 32 / every;
			float[] v = new float[m * m * m];
			for (int i = 0; i < v.Length; i++)
			{
				v[i] = (float)rng.NextDouble();
			}
			return v;
		}
		static float At(float[] v, int every, int i, int j, int k)
		{
			int m = 32 / every;
			float V(int x, int y, int z)
			{
				return v[(z * m + y) * m + x];
			}
			int x0 = i / every;
			int y0 = j / every;
			int z0 = k / every;
			int x1 = (x0 + 1) % m;
			int y1 = (y0 + 1) % m;
			int z1 = (z0 + 1) % m;
			float fx = Smooth01((float)(i - x0 * every) / every);
			float fy = Smooth01((float)(j - y0 * every) / every);
			float fz = Smooth01((float)(k - z0 * every) / every);
			float c00 = Mathf.Lerp(V(x0, y0, z0), V(x1, y0, z0), fx);
			float c10 = Mathf.Lerp(V(x0, y1, z0), V(x1, y1, z0), fx);
			float c01 = Mathf.Lerp(V(x0, y0, z1), V(x1, y0, z1), fx);
			float c11 = Mathf.Lerp(V(x0, y1, z1), V(x1, y1, z1), fx);
			float c0 = Mathf.Lerp(c00, c10, fy);
			float c1 = Mathf.Lerp(c01, c11, fy);
			return Mathf.Lerp(c0, c1, fz);
		}
		float[] big = Lattice(8);
		float[] mid = Lattice(4);
		float[] small = Lattice(2);
		float[] all = new float[32768];
		for (int k = 0; k < 32; k++)
		{
			for (int j = 0; j < 32; j++)
			{
				for (int i = 0; i < 32; i++)
				{
					all[(k << 10) | (j << 5) | i] = At(big, 8, i, j, k) + At(mid, 4, i, j, k) * 0.7f + At(small, 2, i, j, k) * 0.5f;
				}
			}
		}
		// stretched so the middle 90% spans 0..1, then squared
		float[] sorted = (float[])all.Clone();
		Array.Sort(sorted);
		int cut = sorted.Length / 20;
		float lo = sorted[cut];
		float hi = sorted[sorted.Length - 1 - cut];
		float range = Mathf.Max(hi - lo, 1E-05f);
		byte[] lumps = new byte[all.Length];
		for (int i = 0; i < all.Length; i++)
		{
			float t = Mathf.Clamp01((all[i] - lo) / range);
			lumps[i] = (byte)Math.Round(t * (t * 255f));
		}
		carveLumps = lumps;
		return lumps;
	}

	// How many paints it takes to sweep from one pose of the tool to another without gaps (1..64).
	private int CarveStepsBetween(Vector3 fromTip, Vector3 fromBack, Vector3 toTip, Vector3 toBack, float radius, float taper)
	{
		float move = Mathf.Max((toTip - fromTip).magnitude, (toBack - fromBack).magnitude);
		float reach = radius * 1.6f;
		float inFrom = (fromBack - fromTip).magnitude - reach;
		float inTo = (toBack - toTip).magnitude - reach;
		float w = Mathf.Min(inFrom, inTo) * taper;
		if (w > radius)
		{
			w = radius;
		}
		w = Mathf.Max(w, carve.cell * 0.6f);
		int steps = Mathf.CeilToInt(move / (w * 0.45f));
		if (steps >= 64)
		{
			steps = 64;
		}
		return steps > 1 ? steps : 1;
	}

	private void CarveSweep(Vector3 fromTip, Vector3 fromBack, Vector3 toTip, Vector3 toBack, float radius, float taper, GoreSection section)
	{
		int steps = CarveStepsBetween(fromTip, fromBack, toTip, toBack, radius, taper);
		for (int i = 1; i <= steps; i++)
		{
			float t = Mathf.Clamp01((float)i / steps);
			CarvePaint(fromTip + (toTip - fromTip) * t, fromBack + (toBack - fromBack) * t, radius, taper);
		}
		Been(toTip, section);
	}

	// Paints an easing pass's steps up to upTo (0..1) of the way.
	private void CarveEaseOn(CarvePass p, float upTo)
	{
		int to = Mathf.CeilToInt(p.steps * upTo);
		to = Mathf.Min(to, p.steps);
		if (to < 0)
		{
			to = 0;
		}
		for (int i = p.done + 1; i <= to; i++)
		{
			float t = Mathf.Clamp01((float)i / p.steps);
			CarvePaint(Vector3.Lerp(p.fromTip, p.tip, t), Vector3.Lerp(p.fromBack, p.back, t), p.radius, p.taper);
		}
		if (to > p.done)
		{
			p.done = to;
		}
		if (p.done >= p.steps)
		{
			p.easing = false;
			Been(p.tip, p.section);
		}
	}

	// Each frame: eases the passes on, sends the field to the GPU, and builds the walls off the main thread.
	private void CarvePump()
	{
		CarveField f = carve;
		foreach (CarvePass p in carvePasses)
		{
			if (p.easing)
			{
				CarveEaseOn(p, Mathf.Clamp01((Time.time - p.from) / 0.15f));
			}
		}
		if (f == null) // RECOVERY: unsure — the build doesn't test this (its callers do); kept so it can't throw
		{
			return;
		}
		if (f.d == null)
		{
			return;
		}
		if (f.dirty && (f.boxed || Time.time - f.uploadedAt >= 0.04f))
		{
			CarveUpload();
		}
		if (f.making != null)
		{
			if (!f.making.IsCompleted)
			{
				return;
			}
			CarveIn c = f.makingFrom;
			var task = f.making;
			f.making = null;
			f.makingFrom = null;
			if (task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
			{
				PutCarve(c, task.Result);
				return;
			}
			f.builtVersion = c.version;
			Exception ex = task.Exception;
			string why = ex != null ? ex.GetBaseException()?.Message : null;
			Debug.LogWarning(string.Concat("[GillaWounds] ", name, "'s carving's walls failed: ", why));
			return;
		}
		if (f.nubsAt != f.version)
		{
			f.nubsAt = f.version;
			CarveNubs();
			CarveEyes();
		}
		if (f.version == f.builtVersion)
		{
			return;
		}
		if (Time.time - f.builtAt < 0.1f)
		{
			return;
		}
		f.builtAt = Time.time;
		if (!CarveSkinShown())
		{
			return;
		}
		CarveIn made = PrepCarve();
		if (made == null)
		{
			f.builtVersion = f.version;
			return;
		}
		f.makingFrom = made;
		f.making = GillaThreads.Run(() => CarveWalls(made));
	}

	private void CarveUpload()
	{
		CarveField f = carve;
		bool fresh = false;
		if (f.tex == null || f.tex.width != f.n.x || f.tex.height != f.n.y || f.tex.depth != f.n.z)
		{
			if (f.tex != null)
			{
				UnityEngine.Object.Destroy(f.tex);
			}
			Texture3D tex = new Texture3D(f.n.x, f.n.y, f.n.z, TextureFormat.R8, false);
			tex.name = "GoreCarve";
			tex.wrapMode = TextureWrapMode.Clamp;
			tex.filterMode = FilterMode.Bilinear;
			tex.anisoLevel = 0;
			f.tex = tex;
			fresh = true;
		}
		f.tex.SetPixelData(f.d, 0);
		f.tex.Apply(false, false);
		f.dirty = false;
		f.uploadedAt = Time.time;
		if (fresh || f.boxed)
		{
			CarveUniforms();
		}
		f.boxed = false;
	}

	// Tells the skin's materials, and the fills (the flesh and bones inside), where the field is.
	private void CarveUniforms()
	{
		CarveField f = carve;
		foreach (Material m in skinMats)
		{
			CarveTell(m, f, false);
		}
		foreach (Material m in CarveFills())
		{
			CarveTell(m, f, true);
		}
	}

	private static void CarveTell(Material m, CarveField f, bool fill)
	{
		if (m == null)
		{
			return;
		}
		if (f == null || f.tex == null)
		{
			m.SetVector(CarveSizeId, Vector4.zero);
			if (fill && m.HasProperty(CarveOnId))
			{
				m.SetFloat(CarveOnId, 0f);
			}
			return;
		}
		Vector3 min = f.Min;
		m.SetTexture(CarveFieldId, f.tex);
		m.SetVector(CarveMinId, new Vector4(min.x, min.y, min.z, f.cell));
		m.SetVector(CarveSizeId, new Vector4(1f / (f.cell * f.n.x), 1f / (f.cell * f.n.y), 1f / (f.cell * f.n.z), f.radius));
		if (fill && m.HasProperty(CarveOnId))
		{
			m.SetFloat(CarveOnId, 1f);
		}
	}

	// The materials the carve also cuts: the sawn flesh's, the carve's own pieces', and the inside (bone and gut) gore's.
	private IEnumerable<Material> CarveFills()
	{
		foreach (var s in sawnFlesh)
		{
			if (s.go == null || !s.go.TryGetComponent<Renderer>(out var r))
			{
				continue;
			}
			Material[] mats = r.sharedMaterials;
			for (int i = 0; i < mats.Length; i++)
			{
				yield return mats[i];
			}
		}
		Renderer[] all = GetComponentsInChildren<Renderer>(true);
		for (int j = 0; j < all.Length; j++)
		{
			Renderer r = all[j];
			bool take = r.name == "SawnFlesh" || r.name == "SawnFleshBefore" || r.name == "GoreBone_Inside";
			if (!take && r.name.StartsWith("GoreBone_") && r.name != "GoreBone_Carve"
				&& r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "Gilla/GoreInside")
			{
				take = true;
			}
			if (!take)
			{
				continue;
			}
			Material[] mats = r.sharedMaterials;
			for (int i = 0; i < mats.Length; i++)
			{
				yield return mats[i];
			}
		}
	}

	internal void CarveRetell()
	{
		if (carve != null && carve.tex != null)
		{
			CarveUniforms();
		}
	}

	// The part a wall point most likely belongs to: the nearest place the carve has been on a part allowed walls,
	// else the nearest place at all.
	private static GoreSection WalledNear(CarveIn c, Vector3 p)
	{
		List<(Vector3 tip, GoreSection section)> been = c.been;
		GoreSection first = been.Count >= 1 ? been[0].section : GoreSection.Torso;
		GoreSection allowed = first;
		GoreSection nearest = first;
		float allowedD = float.MaxValue;
		float nearestD = float.MaxValue;
		foreach (var b in been)
		{
			float d = (b.tip - p).sqrMagnitude;
			if (d < nearestD)
			{
				nearestD = d;
				nearest = b.section;
			}
			if ((byte)b.section > 5)
			{
				continue;
			}
			if (c.allowed[(int)b.section] && d < allowedD)
			{
				allowedD = d;
				allowed = b.section;
			}
		}
		return allowedD < float.MaxValue ? allowed : nearest;
	}
}
