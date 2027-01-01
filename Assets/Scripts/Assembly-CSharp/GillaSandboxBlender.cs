// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (Cpp2IL ISIL and ARM64 of the shipped IL2CPP binary); names and signatures are the build export's.
// The sandbox room's blender (machine 11): a jar (a body of revolution, Low.x wide at Low.y up to High.x wide
// at High.y, in this object's space) with blades at the bottom. Its button spins the blades up (Spin Up s,
// eased), it blends flat out (Blends s) and spins down (Spin Down s), then drains (Drains s). From half way
// through spinning up until the blend's over, every 0.12 s it grinds what's in the jar: a dummy's crushed (as
// by a dynamite blast, thrown up), you're crushed (killed), props are smashed, and a body or each part of one
// (torn off) is chopped: its meshes are cut into chunks (their triangles sorted into a grid of cells, each
// cell a chunk mesh with the flesh inside), the part's recycled, and the chunks whirl round the jar in the
// juice, shrinking away. The juice (a scaled object) rises with what's been blended and swirls; it drains
// at the end.
using System.Collections.Generic;
using UnityEngine;

public class GillaSandboxBlender : GillaSandboxMachine
{
	private class Chunk
	{
		public Transform t;

		public Mesh mesh;

		public Vector3 from;

		public Vector3 axis;

		public float radius;

		public float angle;

		public float height;

		public float phase;

		public float spin;

		public float roll;

		public float born;

		public float life;
	}

	// The triangles of one grid cell: a chunk's mesh (its submeshes by material).
	private class Cell
	{
		public readonly List<Vector3> v = new List<Vector3>();

		public readonly List<Vector3> n = new List<Vector3>();

		public readonly List<Vector2> uv = new List<Vector2>();

		public readonly Dictionary<Material, List<int>> tri = new Dictionary<Material, List<int>>();

		public int tris;

		public Vector3 sum;

		// A triangle in `look`, and (with `inside`) its back in the flesh, facing in.
		public void Add(Material look, Material inside, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc)
		{
			Put(look, a, b, c, na, nb, nc, ua, ub, uc);
			if (inside != null)
			{
				Put(inside, a, c, b, -na, -nc, -nb, ua, uc, ub);
			}
			tris++;
			sum += a + b + c;
		}

		private void Put(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc)
		{
			List<int> list;
			if (!tri.TryGetValue(m, out list))
			{
				list = new List<int>();
				tri.Add(m, list);
			}
			int at = v.Count;
			v.Add(a);
			v.Add(b);
			v.Add(c);
			n.Add(na);
			n.Add(nb);
			n.Add(nc);
			uv.Add(ua);
			uv.Add(ub);
			uv.Add(uc);
			list.Add(at);
			list.Add(at + 1);
			list.Add(at + 2);
		}
	}

	// A triangle of a mesh being chopped, in the world.
	private struct Face
	{
		public Material look;

		public Vector3 a;

		public Vector3 b;

		public Vector3 c;

		public Vector3 na;

		public Vector3 nb;

		public Vector3 nc;

		public Vector3 mid;

		public Vector2 ua;

		public Vector2 ub;

		public Vector2 uc;
	}

	public Transform blades;

	public Transform juice;

	public Vector3 bladeAxis = Vector3.up;

	public Vector3 juiceUp = Vector3.up;

	public Renderer juiceLook;

	public Vector2 low = new Vector2(0.9f, 1.75f);     // the jar's half-width (x) at its bottom (y, up from this object)

	public Vector2 high = new Vector2(1.25f, 5f);      // ...and at its top

	public AudioClip motorLoop;

	public AudioClip[] startSounds = new AudioClip[0];

	public AudioClip[] stopSounds = new AudioClip[0];

	public AudioClip[] chopSounds = new AudioClip[0];

	public AudioClip[] squishSounds = new AudioClip[0];

	public AudioClip[] drainSounds = new AudioClip[0];

	public float spinUp = 0.9f;

	public float blends = 5.5f;

	public float spinDown = 1.3f;

	public float drains = 3.2f;

	public float fastest = 1440f;      // the blades flat out (deg/s)

	public int mostChunks = 40;

	private readonly List<Face> cutting = new List<Face>();

	private readonly List<Chunk> chunks = new List<Chunk>();

	private readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();

	private readonly List<Renderer> taking = new List<Renderer>();

	private MaterialPropertyBlock block;

	private Quaternion bladeRest;

	private bool rested;

	private bool stopped;

	private bool draining;

	private float turn;

	private float level;

	private float wantLevel;

	private float swirl;

	private float lookAt;

	private AudioSource hum;

	private Mesh baking;

	public override byte Code => 11;

	private float EndBlend => spinUp + blends;

	private float EndSpin => spinUp + blends + spinDown;

	// The middle of the blades (or the jar's bottom).
	private Vector3 Hub
	{
		get
		{
			if (blades != null) return blades.position;
			return transform.position + Vector3.up * low.y;
		}
	}

	private void Awake()
	{
		Rest();
	}

	// How the blades sit at rest (once).
	private void Rest()
	{
		if (rested) return;
		if (blades == null) return;
		bladeRest = blades.localRotation;
		rested = true;
	}

	protected override void Begin()
	{
		Rest();
		level = 0f;
		wantLevel = 0f;
		stopped = false;
		draining = false;
		lookAt = 0f;
		Sfx.Play(startSounds, Hub, 1f, 1.5f, 1.6f);
		if (hum != null) return;
		hum = Loop(motorLoop, blades != null ? blades : transform, 3f, 30f);
	}

	protected override bool Run(float dt)
	{
		float t = T;
		// how fast the blades go (0..1): eased up, flat out, eased down, stopped
		float k;
		if (t < spinUp)
		{
			k = Ease(t / spinUp);
		}
		else if (t < spinUp + blends)
		{
			k = 1f;
		}
		else if (t < spinUp + blends + spinDown)
		{
			k = 1f - Ease((t - (spinUp + blends)) / spinDown);
		}
		else
		{
			k = 0f;
		}
		turn = Mathf.Repeat(turn + k * fastest * dt, 360f);
		if (rested)
		{
			blades.localRotation = bladeRest * Quaternion.AngleAxis(turn, bladeAxis);
		}
		Hum(hum, k * 0.85f, k * 0.55f + 1.25f);
		if (t >= spinUp + blends && !stopped)
		{
			stopped = true;
			Sfx.Play(stopSounds, Hub, 0.9f, 1.4f, 1.5f);
		}
		// grinding what's in it, every 0.12 s
		if (t > spinUp * 0.5f && t < spinUp + blends && t >= lookAt)
		{
			lookAt = t + 0.12f;
			Grind();
		}
		// the juice: rising to what's been blended, draining at the end
		if (t < spinUp + blends + spinDown)
		{
			level = Mathf.MoveTowards(level, wantLevel, dt * 0.22f);
		}
		else
		{
			if (!draining && level > 0.01f)
			{
				draining = true;
				Sfx.Play(drainSounds, Hub, 0.8f, 0.7f, 0.8f);
			}
			level = Mathf.MoveTowards(level, 0f, dt / drains);
		}
		swirl += (k * 0.9f + 0.1f) * dt * 0.6f;
		Whirl(dt, k);
		Fill();
		return t < spinUp + blends + spinDown + drains;
	}

	protected override void Park()
	{
		Rest();
		if (rested)
		{
			blades.localRotation = bladeRest;
		}
		turn = 0f;
		foreach (Chunk ch in chunks)
		{
			Drop(ch);
		}
		chunks.Clear();
		foreach (Material m in copies.Values)
		{
			if (m != null) Kill(m);
		}
		copies.Clear();
		if (baking != null) Kill(baking);
		baking = null;
		level = 0f;
		wantLevel = 0f;
		Fill();
	}

	// The juice: as high as the level (its scale along JuiceUp), shown while there's any, its texture swirling.
	private void Fill()
	{
		if (juice == null) return;
		float lv = level;
		if (juiceLook != null && (lv > 0.004f) != juiceLook.enabled)
		{
			juiceLook.enabled = lv > 0.004f;
		}
		juice.localScale = Vector3.one - juiceUp * (1f - Mathf.Max(lv, 0.001f));
		if (lv <= 0.004f) return;
		if (juiceLook == null) return;
		if (block == null) block = new MaterialPropertyBlock();
		juiceLook.GetPropertyBlock(block);
		Vector4 st = new Vector4(2f, 1f, swirl, swirl * 0.12f);
		block.SetVector("_BaseMap_ST", st);
		// RECOVERY: unsure — the second property's name is an unresolved string literal; "_MainTex_ST" is the only other *_ST in the build.
		block.SetVector("_MainTex_ST", st);
		juiceLook.SetPropertyBlock(block);
	}

	private Vector3 Local(Vector3 p)
	{
		return transform.InverseTransformPoint(p);
	}

	// The jar's half-width at height y (in its space).
	private float HalfAt(float y)
	{
		float k = Mathf.Clamp01((y - low.y) / (high.y - low.y));
		return low.x + (high.x - low.x) * k;
	}

	// Whether p (r thick) is in the jar: between its bottom and top (and 0.1 m over), inside its rounded-square
	// cross-section (|x|^4.5 + |z|^4.5 < 1 of the half-width there, less r).
	private bool Inside(Vector3 p, float r)
	{
		Vector3 l = Local(p);
		if (l.y < low.y) return false;
		if (l.y > high.y + 0.1f) return false;
		float half = HalfAt(l.y) - r;
		if (half <= 0f) return false;
		return Mathf.Pow(Mathf.Abs(l.x) / half, 4.5f) + Mathf.Pow(Mathf.Abs(l.z) / half, 4.5f) < 1f;
	}

	// What's in the jar: dummies crushed, you crushed, bodies and their parts chopped, props smashed.
	private void Grind()
	{
		GillaDummy[] dummies = GillaDummy.All.ToArray();
		for (int i = 0; i < dummies.Length; i++)
		{
			GillaDummy d = dummies[i];
			if (d == null) continue;
			if (!d.Alive) continue;
			if (d.tearing == null) continue;
			if (!Inside(d.Middle, 0.05f)) continue;
			if (!Again(d, 2f)) continue;
			Sfx.Play(chopSounds, d.Middle, 1f, 0.85f, 1f);
			if (!d.Mine) continue;
			Vector3 mid = d.Middle;
			NetworkApe.Crushed(mid, Vector3.up);
			Vector3 at = d.Middle + Random.onUnitSphere * 0.3f;
			GillaBlast.CrushDummy(d, at, Vector3.up * 1.5f + Random.insideUnitSphere);
		}

		HitYou(Inside, Vector3.up * 20f, kc =>
		{
			Vector3 middle = YourMiddle(kc);
			NetworkApe.Crushed(middle, Vector3.up);
			GillaBlast.CrushYou(middle + Random.onUnitSphere * 0.3f, Vector3.up * 1.5f);
		}, 3f);

		GillaCorpse[] corpses = GillaCorpse.All.ToArray();
		for (int i = 0; i < corpses.Length; i++)
		{
			GillaCorpse c = corpses[i];
			if (c == null) continue;
			for (int p = 0; p < 4; p++)
			{
				Transform t = Piece(c, p);
				if (t == null) continue;
				if (c.InHand(p)) continue;
				if (c.Recycling(p)) continue;
				Vector3 mid;
				if (!Gather(c, p, t, out mid)) continue;
				if (!Inside(mid, 0f)) continue;
				Chop(c, p, mid);
			}
		}

		ThrowProps(Inside, p => Vector3.up * 2f, true, 3f);
	}

	// A body's piece: the body itself (0), or a part torn off it (one that isn't the body's own transform).
	private static Transform Piece(GillaCorpse c, int p)
	{
		if (!c.Has(p)) return null;
		if (p == 0) return c.PartTransform(0);
		Transform t = c.Thing(p);
		return t == c.transform ? null : t;
	}

	// Whether r is on one of the body's torn-off parts.
	private static bool Off(GillaCorpse c, Transform r)
	{
		for (int i = 1; i < 4; i++)
		{
			Transform piece = Piece(c, i);
			if (piece != null && r.IsChildOf(piece)) return true;
		}
		return false;
	}

	// The shown meshes of a piece (the body's without its torn-off parts) into Taking, and their middle.
	private bool Gather(GillaCorpse c, int p, Transform t, out Vector3 mid)
	{
		taking.Clear();
		Renderer[] rs = t.GetComponentsInChildren<Renderer>();
		for (int i = 0; i < rs.Length; i++)
		{
			Renderer r = rs[i];
			if (!r.enabled) continue;
			if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
			if (p == 0 && Off(c, r.transform)) continue;
			taking.Add(r);
		}
		mid = t.position;
		if (taking.Count == 0) return false;
		Bounds b = taking[0].bounds;
		foreach (Renderer r in taking)
		{
			b.Encapsulate(r.bounds);
		}
		mid = b.center;
		return true;
	}

	// A piece chopped up: its meshes cut into chunks (if there's room for more), the piece recycled, the juice
	// rising (more for a body than a part), a squish and blood.
	private void Chop(GillaCorpse c, int p, Vector3 mid)
	{
		Dictionary<Vector3Int, Cell> cells = new Dictionary<Vector3Int, Cell>();
		if (chunks.Count < mostChunks)
		{
			cutting.Clear();
			foreach (Renderer r in taking)
			{
				Cut(r);
			}
			Sort(cells);
		}
		c.Recycled(p);
		wantLevel = Mathf.Min(wantLevel + (p == 0 ? 0.3f : 0.12f) + (wantLevel > 0f ? 0f : 0.12f), 0.85f);
		foreach (Cell ce in cells.Values)
		{
			if (ce.tris < 6) continue;
			if (chunks.Count >= mostChunks) continue;
			Spawn(ce);
		}
		Sfx.Play(chopSounds, mid, 1f, 0.85f, 1f);
		Sfx.Play(squishSounds, mid, 0.8f, 0.8f, 0.95f);
		// RECOVERY: the build passes no material (null) here, as read; this project's Blood.Burst may draw nothing without one.
		Blood.Burst(mid, Vector3.up, null, 0.7f);
		Rumble(mid, 0.7f, 0.15f);
	}

	// A material's copy for the chunks (one each, destroyed when parked).
	private Material Copy(Material m)
	{
		if (m == null) return null;
		Material copy;
		if (copies.TryGetValue(m, out copy)) return copy;
		copy = new Material(m);
		copies.Add(m, copy);
		return copy;
	}

	// The cut triangles into a grid of cells (about 5.2 across the lot, 0.15 m at least), by their middles.
	private void Sort(Dictionary<Vector3Int, Cell> cells)
	{
		if (cutting.Count == 0) return;
		Bounds b = new Bounds(cutting[0].mid, Vector3.zero);
		foreach (Face f in cutting)
		{
			b.Encapsulate(f.mid);
		}
		float size = Mathf.Max(b.size.magnitude / 5.2f, 0.15f);
		Material flesh = Dismemberment.Flesh;
		Vector3 min = b.min;
		foreach (Face f in cutting)
		{
			Vector3Int key = Vector3Int.FloorToInt((f.mid - min) / size);
			Cell ce;
			if (!cells.TryGetValue(key, out ce))
			{
				ce = new Cell();
				cells.Add(key, ce);
			}
			ce.Add(f.look, flesh, f.a, f.b, f.c, f.na, f.nb, f.nc, f.ua, f.ub, f.uc);
		}
		cutting.Clear();
	}

	// A mesh's triangles (a skinned one's as posed now) into Cutting, in the world, in copies of its materials.
	private void Cut(Renderer r)
	{
		Mesh mesh;
		Matrix4x4 m;
		SkinnedMeshRenderer skinned = r as SkinnedMeshRenderer;
		if (skinned != null)
		{
			if (baking == null)
			{
				baking = new Mesh();
				// RECOVERY: unsure — the name is an unresolved string literal; "BlenderBake" is the build's string that fits.
				baking.name = "BlenderBake";
			}
			baking.Clear();
			skinned.BakeMesh(baking, true);
			mesh = baking;
			m = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
		}
		else
		{
			MeshFilter mf = r.GetComponent<MeshFilter>();
			if (mf == null) return;
			if (mf.sharedMesh == null) return;
			if (!mf.sharedMesh.isReadable) return;
			mesh = mf.sharedMesh;
			m = r.transform.localToWorldMatrix;
		}
		Vector3[] verts = mesh.vertices;
		Vector3[] normals = mesh.normals;
		Vector2[] uvs = mesh.uv;
		int vCount = verts.Length;
		int nCount = normals.Length;
		int uvCount = uvs.Length;
		Material[] mats = r.sharedMaterials;
		for (int s = 0; s < mesh.subMeshCount; s++)
		{
			if (s >= mats.Length) break;
			Material look = Copy(mats[s]);
			if (look == null) continue;
			int[] tris = mesh.GetTriangles(s);
			for (int i = 2; i < tris.Length; i += 3)
			{
				int ia = tris[i - 2];
				int ib = tris[i - 1];
				int ic = tris[i];
				Face face = default;
				face.look = look;
				face.a = m.MultiplyPoint3x4(verts[ia]);
				face.b = m.MultiplyPoint3x4(verts[ib]);
				face.c = m.MultiplyPoint3x4(verts[ic]);
				if (nCount == vCount)
				{
					face.na = m.MultiplyVector(normals[ia]).normalized;
					face.nb = m.MultiplyVector(normals[ib]).normalized;
					face.nc = m.MultiplyVector(normals[ic]).normalized;
				}
				else
				{
					face.na = Vector3.up;
					face.nb = Vector3.up;
					face.nc = Vector3.up;
				}
				if (uvCount == vCount)
				{
					face.ua = uvs[ia];
					face.ub = uvs[ib];
					face.uc = uvs[ic];
				}
				else
				{
					face.ua = Vector2.zero;
					face.ub = Vector2.zero;
					face.uc = Vector2.zero;
				}
				face.mid = (face.a + face.b + face.c) / 3f;
				cutting.Add(face);
			}
		}
	}

	// A cell made a chunk: its own mesh about its middle, thrown into the whirl.
	private void Spawn(Cell ce)
	{
		Vector3 center = ce.sum / (ce.tris * 3f);
		for (int i = 0; i < ce.v.Count; i++)
		{
			ce.v[i] = ce.v[i] - center;
		}
		Mesh mesh = new Mesh();
		// RECOVERY: unsure — the name is an unresolved string literal; "BlenderChunk" is the build's string that fits.
		mesh.name = "BlenderChunk";
		if (ce.v.Count >= 65001)
		{
			mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
		}
		mesh.SetVertices(ce.v);
		mesh.SetNormals(ce.n);
		mesh.SetUVs(0, ce.uv);
		mesh.subMeshCount = ce.tri.Count;
		Material[] looks = new Material[ce.tri.Count];
		int s = 0;
		foreach (KeyValuePair<Material, List<int>> kv in ce.tri)
		{
			mesh.SetTriangles(kv.Value, s);
			looks[s] = kv.Key;
			s++;
		}
		mesh.RecalculateBounds();
		GameObject go = new GameObject("BlenderChunk");
		go.transform.position = center;
		go.AddComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer mr = go.AddComponent<MeshRenderer>();
		mr.sharedMaterials = looks;
		mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
		Vector3 local = Local(center);
		Chunk ch = new Chunk();
		ch.t = go.transform;
		ch.mesh = mesh;
		ch.from = local;
		ch.axis = Random.onUnitSphere;
		ch.radius = Random.Range(0.25f, 0.85f);
		ch.angle = Mathf.Atan2(local.z, local.x);
		ch.height = Random.value;
		ch.phase = Random.value * Mathf.PI * 2f;
		ch.spin = Random.Range(3.2f, 5.2f);
		ch.roll = Random.Range(200f, 520f);
		ch.born = T;
		ch.life = Mathf.Max(spinUp + blends + spinDown * 0.6f - T, 1.4f);
		chunks.Add(ch);
	}

	// The chunks whirl round the jar (faster the faster the blades), bobbing in the juice, drawn in from where
	// they were cut over their first 0.35 s, closing in and shrinking away over their last 35% of life.
	private void Whirl(float dt, float k)
	{
		float spinK = k * 0.75f + 0.25f;
		float rollK = k * 0.7f + 0.3f;
		float span = high.y - low.y;
		for (int i = chunks.Count - 1; i >= 0; i--)
		{
			Chunk ch = chunks[i];
			float age = T - ch.born;
			float u = age / ch.life;
			if (ch.t == null || u >= 1f)
			{
				Drop(ch);
				chunks.RemoveAt(i);
				continue;
			}
			ch.angle += spinK * ch.spin * dt;
			float lv = Mathf.Max(level, 0.2f);
			float bob = Mathf.Sin(age * 2.4f + ch.phase);
			// RECOVERY: unsure — read as low.y + 0.3 + span * ((lv * 0.5 + 0.12) * height + 0.05), bobbing 0.16 m.
			float y = bob * 0.16f + (low.y + 0.3f + span * ((lv * 0.5f + 0.12f) * ch.height + 0.05f));
			float r = Mathf.Max(HalfAt(y) - 0.32f, 0.05f);
			float e = Mathf.Clamp01(age / 0.35f);
			float rad = (1f - u * 0.35f) * (ch.radius * r);
			float w = Mathf.Min(e * e, 1f);
			Vector3 to = new Vector3(Mathf.Cos(ch.angle) * rad, y, Mathf.Sin(ch.angle) * rad);
			Vector3 p = ch.from + (to - ch.from) * w;
			ch.t.position = transform.TransformPoint(p);
			ch.t.rotation = Quaternion.AngleAxis(rollK * (ch.roll * dt), ch.axis) * ch.t.rotation;
			float shrink = Mathf.Max(1f - Ease(Mathf.Clamp01((u - 0.35f) / 0.65f)), 0.001f);
			ch.t.localScale = Vector3.one * shrink;
		}
	}

	private static void Drop(Chunk ch)
	{
		if (ch.mesh != null) Kill(ch.mesh);
		if (ch.t != null) Kill(ch.t.gameObject);
	}

	// The build's GillaShreds.Kill (Destroy while playing, DestroyImmediate in the editor).
	private static void Kill(Object o)
	{
		GillaShreds.Kill(o);
	}
}
