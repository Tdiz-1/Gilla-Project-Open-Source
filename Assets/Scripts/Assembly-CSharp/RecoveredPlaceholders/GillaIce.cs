// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (Cpp2IL ISIL + ARM64 of libil2cpp.so, build 515899). Logic follows the shipped code; guesses are marked "RECOVERY: unsure".
using System.Collections.Generic;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

[ExecuteAlways]
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class GillaIce : MonoBehaviour
{
	private struct Cell
	{
		public Vector2 a;

		public Vector2 b;

		public Vector2 c;

		public Vector2 d;

		public Vector2 mid;

		public float reach;

		public float brokenAt;

		public byte kind;
	}

	private class Shard
	{
		public Transform t;

		public Mesh mesh;

		public Vector3 vel;

		public Vector3 tilt;

		public float born;

		public float phase;

		public float y;
	}

	public Vector2 size = new Vector2(8f, 8f);

	public float cell = 1.6f;

	[Range(0f, 0.45f)]
	public float jitter = 0.3f;

	public float above = 0.05f;

	public float below = 0.05f;

	public int seed = 1;

	public Vector4[] gaps = new Vector4[0];

	[Range(0f, 1f)]
	public float floes = 0.35f;

	public float tile = 2.4f;

	public float landBreak = 6f;

	public float hitBreak = 2.4f;

	public float thrownBreak = 6.5f;

	public float toolBreak = 3f;

	public float struckBreak = 6f;

	public float hole = 1.2f;

	public float refreeze = 60f;

	public float stroke = 2.2f;

	public float brake = 0.6f;

	public float most = 5.5f;

	public float singHit = 2.4f;

	public AudioClip[] breakSounds;

	public AudioClip[] crackSounds;

	public AudioClip[] singSounds;

	private static readonly List<GillaIce> all;

	private static int seenFrame;

	private static int glideFrame;

	private static int glideWas;

	private static Vector3 headNow;

	private static Vector3 headPrev;

	private static Vector3 footNow;

	private static Vector3 footPrev;

	private static readonly Vector3[] handNow;

	private static readonly Vector3[] handPrev;

	private static readonly Vector3[] handVel;

	private static readonly Vector3[] relWas;

	private static readonly Vector3[] pushing;

	private static Rigidbody body;

	private static float tappedAt;

	private static float sangAt;

	private static float lowVy;

	private static float lowVyAt;

	private Cell[] cells;

	private Color[] lit;

	private int nx;

	private int nz;

	private int broken;

	private Mesh drawn;

	private Mesh solid;

	private float nextFreeze;

	private readonly List<Shard> shards = new List<Shard>();

	static GillaIce()
	{
		all = new List<GillaIce>();
		seenFrame = -10;
		glideFrame = -10;
		glideWas = -10;
		handNow = new Vector3[2];
		handPrev = new Vector3[2];
		handVel = new Vector3[2];
		relWas = new Vector3[2];
		pushing = new Vector3[2];
		tappedAt = 0f;
		sangAt = 0f;
		lowVyAt = -10f;
	}

	public static IReadOnlyList<GillaIce> All => all;

	public float Top => transform.position.y + above;

	public float Bottom => transform.position.y - below;

	public int Broken => broken;

	public int Cells => cells != null ? cells.Length : 0;

	private void OnEnable()
	{
		if (!all.Contains(this))
		{
			all.Add(this);
		}
		Make();
		Light();
		Shape();
	}

	private void Start()
	{
		if (Application.isPlaying)
		{
			Light();
			Shape();
		}
	}

	private void OnDisable()
	{
		all.Remove(this);
		ClearShards();
	}

	private void OnDestroy()
	{
		ClearShards();
		Gone(drawn);
		Gone(solid);
	}

	private static void Gone(Object o)
	{
		if (o == null) return;
		if (Application.isPlaying)
		{
			Object.Destroy(o);
		}
		else
		{
			Object.DestroyImmediate(o);
		}
	}

	public void Rebuild()
	{
		Make();
		Light();
		Shape();
	}

	// Bakes the cave light probes into a (nx+1) x (nz+1) grid of colours, read back per vertex by LitAt.
	private void Light()
	{
		if (nx < 1 || nz < 1) return;
		lit = new Color[(nx + 1) * (nz + 1)];
		Vector3[] up = new Vector3[] { Vector3.up };
		Color[] got = new Color[1];
		float dx = size.x / nx;
		float dz = size.y / nz;
		for (int i = 0; i <= nx; i++)
		{
			for (int j = 0; j <= nz; j++)
			{
				Vector3 world = transform.TransformPoint(new Vector3(dx * i - size.x * 0.5f, above + 0.4f, dz * j - size.y * 0.5f));
				SphericalHarmonicsL2 sh;
				LightProbes.GetInterpolatedProbe(world, null, out sh);
				sh.Evaluate(up, got);
				Color c = got[0];
				lit[i * (nz + 1) + j] = new Color(Mathf.Max(c.r, 0f), Mathf.Max(c.g, 0f), Mathf.Max(c.b, 0f), 1f);
			}
		}
	}

	private Color LitAt(Vector3 p)
	{
		if (lit == null || lit.Length != (nx + 1) * (nz + 1)) return default;
		float fx = Mathf.Clamp((p.x + size.x * 0.5f) / (size.x / nx), 0f, nx);
		float fz = Mathf.Clamp((p.z + size.y * 0.5f) / (size.y / nz), 0f, nz);
		int i = Mathf.Min((int)fx, nx - 1);
		int j = Mathf.Min((int)fz, nz - 1);
		float tx = Mathf.Clamp01(fx - i);
		float tz = Mathf.Clamp01(fz - j);
		Color c00 = lit[i * (nz + 1) + j];
		Color c10 = lit[(i + 1) * (nz + 1) + j];
		Color c01 = lit[i * (nz + 1) + j + 1];
		Color c11 = lit[(i + 1) * (nz + 1) + j + 1];
		return Color.Lerp(Color.Lerp(c00, c10, tx), Color.Lerp(c01, c11, tx), tz);
	}

	// Jittered grid of quads; cells inside a gap are open water (kind 1), near the gap's rim some become floes (kind 2).
	private void Make()
	{
		System.Random rng = new System.Random(seed);
		nx = Mathf.Max(1, Mathf.RoundToInt(size.x / Mathf.Max(cell, 0.3f)));
		nz = Mathf.Max(1, Mathf.RoundToInt(size.y / Mathf.Max(cell, 0.3f)));
		float dx = size.x / nx;
		float dz = size.y / nz;
		Vector2[,] g = new Vector2[nx + 1, nz + 1];
		for (int i = 0; i <= nx; i++)
		{
			for (int j = 0; j <= nz; j++)
			{
				float x = dx * i - size.x * 0.5f;
				double r1 = rng.NextDouble();
				double r2 = rng.NextDouble();
				if (i > 0 && i < nx)
				{
					x += dx * (jitter * (float)(r1 * 2.0 - 1.0));
				}
				float z = dz * j - size.y * 0.5f;
				if (j > 0 && j < nz)
				{
					z += dz * (jitter * (float)(r2 * 2.0 - 1.0));
				}
				g[i, j] = new Vector2(x, z);
			}
		}
		cells = new Cell[nx * nz];
		broken = 0;
		for (int i = 0; i < nx; i++)
		{
			for (int j = 0; j < nz; j++)
			{
				Vector2 a = g[i, j];
				Vector2 b = g[i + 1, j];
				Vector2 c = g[i + 1, j + 1];
				Vector2 d = g[i, j + 1];
				// RECOVERY: unsure — the mid multiplier is a vector constant that was not decoded; 0.25 (corner average) assumed.
				Vector2 mid = (a + b + c + d) * 0.25f;
				float reach = Mathf.Max(Mathf.Max(Vector2.Distance(mid, a), Vector2.Distance(mid, b)), Mathf.Max(Vector2.Distance(mid, c), Vector2.Distance(mid, d)));
				double r3 = rng.NextDouble();
				double r4 = rng.NextDouble();
				byte kind = 0;
				if (gaps != null)
				{
					for (int q = 0; q < gaps.Length; q++)
					{
						Vector4 gap = gaps[q];
						float dist = (mid - new Vector2(gap.x, gap.y)).magnitude;
						float limit = gap.z + gap.w * (float)(r4 * 2.0 - 1.0);
						if (dist < limit)
						{
							kind = (byte)((dist > limit - 2.4f && floes > (float)r3) ? 2 : 1);
							break;
						}
					}
				}
				cells[i * nz + j] = new Cell
				{
					a = a,
					b = b,
					c = c,
					d = d,
					mid = mid,
					reach = reach,
					brokenAt = -1f,
					kind = kind
				};
			}
		}
	}

	private bool Intact(int k)
	{
		return cells != null && k >= 0 && k < cells.Length && cells[k].kind == 0 && cells[k].brokenAt < 0f;
	}

	private int Neighbour(int k, int e)
	{
		int i = k / nz;
		int j = k % nz;
		switch (e)
		{
			case 0: j--; break;
			case 1: i++; break;
			case 2: j++; break;
			case 3: i--; break;
		}
		if (i < 0 || i >= nx || j < 0 || j >= nz) return -1;
		return i * nz + j;
	}

	// Builds the drawn mesh (ice + floes, with baked colours and UVs) and the collider mesh (intact ice only).
	private void Shape()
	{
		if (cells == null) return;
		List<Vector3> v = new List<Vector3>();
		List<Vector3> n = new List<Vector3>();
		List<Vector2> uv = new List<Vector2>();
		List<Color> col = new List<Color>();
		List<int> t = new List<int>();
		List<Vector3> sv = new List<Vector3>();
		List<Vector3> sn = new List<Vector3>();
		List<int> st = new List<int>();
		Vector3 pos = transform.position;
		Vector2 o = new Vector2(pos.x, pos.z);
		Vector2[] p = new Vector2[4];
		for (int k = 0; k < cells.Length; k++)
		{
			Cell c = cells[k];
			if (c.kind == 1) continue;
			if (c.kind == 0 && c.brokenAt >= 0f) continue;
			p[0] = c.a;
			p[1] = c.b;
			p[2] = c.c;
			p[3] = c.d;
			if (c.kind == 2)
			{
				Floe(p, c.mid, k);
				Slab(v, n, uv, col, t, p, c.mid, k, true, above * 0.4f, o);
			}
			else
			{
				Slab(v, n, uv, col, t, p, c.mid, k, false, above, o);
				Slab(sv, sn, null, null, st, p, c.mid, k, false, above, o);
			}
		}
		if (drawn == null)
		{
			drawn = new Mesh { name = name + " Ice", hideFlags = (HideFlags)61 };
		}
		if (solid == null)
		{
			solid = new Mesh { name = name + " Ice Solid", hideFlags = (HideFlags)61 };
		}
		Fill(drawn, v, n, uv, col, t);
		Fill(solid, sv, sn, null, null, st);
		GetComponent<MeshFilter>().sharedMesh = drawn;
		MeshCollider mc = GetComponent<MeshCollider>();
		mc.sharedMesh = null;
		if (st.Count >= 1)
		{
			mc.sharedMesh = solid;
		}
	}

	private static void Fill(Mesh m, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> col, List<int> t)
	{
		m.Clear();
		m.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
		m.SetVertices(v);
		m.SetNormals(n);
		if (uv != null)
		{
			m.SetUVs(0, uv);
		}
		if (col != null)
		{
			m.SetColors(col);
		}
		m.SetTriangles(t, 0);
		m.RecalculateBounds();
	}

	private void Floe(Vector2[] p, Vector2 mid, int k)
	{
		System.Random rng = new System.Random(seed * 7919 + k);
		double r1 = rng.NextDouble();
		double r2 = rng.NextDouble();
		float ang = ((float)r2 * 2f - 1f) * 20f * Mathf.Deg2Rad;
		float scale = (float)r1 * 0.2f + 0.58f;
		float cos = Mathf.Cos(ang);
		float sin = Mathf.Sin(ang);
		for (int i = 0; i < p.Length; i++)
		{
			Vector2 d = (p[i] - mid) * scale;
			p[i] = mid + new Vector2(cos * d.x - sin * d.y, cos * d.y + sin * d.x);
		}
	}

	private void Slab(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> col, List<int> t, Vector2[] p, Vector2 mid, int k, bool everySide, float top, Vector2 o)
	{
		Vector3 p0 = new Vector3(p[0].x, top, p[0].y);
		Vector3 p1 = new Vector3(p[1].x, top, p[1].y);
		Vector3 p2 = new Vector3(p[2].x, top, p[2].y);
		Vector3 p3 = new Vector3(p[3].x, top, p[3].y);
		Quad(v, n, uv, col, t, p0, p1, p2, p3, Vector3.up, o, Vector3.zero);
		Vector3 drop = Vector3.up * (-below - top);
		Quad(v, n, uv, col, t, p0 + drop, p1 + drop, p2 + drop, p3 + drop, Vector3.down, o, Vector3.zero);
		for (int e = 0; e < 4; e++)
		{
			if (!everySide && Intact(Neighbour(k, e))) continue;
			Vector2 a = p[e];
			Vector2 b = p[(e + 1) & 3];
			float dx = b.x - a.x;
			float dy = b.y - a.y;
			float len = Mathf.Sqrt(dx * dx + dy * dy);
			Vector3 face = len > 1e-5f ? new Vector3(dy / len, 0f, -dx / len) : Vector3.zero;
			Vector2 half = (a + b) * 0.5f - mid;
			if (half.x * face.x + half.y * face.z < 0f)
			{
				face = -face;
			}
			Vector3 a3 = new Vector3(a.x, top, a.y);
			Vector3 b3 = new Vector3(b.x, top, b.y);
			Quad(v, n, uv, col, t, a3, b3, b3 + drop, a3 + drop, face, o, Vector3.zero);
		}
	}

	private void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> col, List<int> t, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 face, Vector2 o, Vector3 shift)
	{
		int b = v.Count;
		v.Add(p0);
		v.Add(p1);
		v.Add(p2);
		v.Add(p3);
		n.Add(face);
		n.Add(face);
		n.Add(face);
		n.Add(face);
		if (col != null)
		{
			float shade = face.y > 0.5f ? 1f : (face.y < -0.5f ? 0.55f : 0.8f);
			col.Add(LitAt(p0 + shift) * shade);
			col.Add(LitAt(p1 + shift) * shade);
			col.Add(LitAt(p2 + shift) * shade);
			col.Add(LitAt(p3 + shift) * shade);
		}
		if (uv != null)
		{
			bool flat = Mathf.Abs(face.y) > 0.5f;
			uv.Add(UV(p0, flat, face, o));
			uv.Add(UV(p1, flat, face, o));
			uv.Add(UV(p2, flat, face, o));
			uv.Add(UV(p3, flat, face, o));
		}
		Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
		if (Vector3.Dot(cross, face) < 0f)
		{
			t.Add(b);
			t.Add(b + 2);
			t.Add(b + 1);
			t.Add(b);
			t.Add(b + 3);
			t.Add(b + 2);
		}
		else
		{
			t.Add(b);
			t.Add(b + 1);
			t.Add(b + 2);
			t.Add(b);
			t.Add(b + 2);
			t.Add(b + 3);
		}
	}

	private Vector2 UV(Vector3 p, bool flat, Vector3 face, Vector2 o)
	{
		if (flat)
		{
			return new Vector2((p.x + o.x) / tile, (p.z + o.y) / tile);
		}
		float u = Mathf.Abs(face.x) > Mathf.Abs(face.z) ? p.z + o.y : p.x + o.x;
		return new Vector2(u / tile, p.y / tile);
	}

	private int CellAt(Vector3 world)
	{
		if (cells == null) return -1;
		Vector3 pos = transform.position;
		float lx = world.x - pos.x;
		float lz = world.z - pos.z;
		if (Mathf.Abs(lx) > size.x * 0.5f || Mathf.Abs(lz) > size.y * 0.5f) return -1;
		int i = Mathf.Clamp(Mathf.FloorToInt((lx + size.x * 0.5f) / (size.x / nx)), 0, nx - 1);
		int j = Mathf.Clamp(Mathf.FloorToInt((lz + size.y * 0.5f) / (size.y / nz)), 0, nz - 1);
		Vector2 at = new Vector2(lx, lz);
		for (int di = -1; di <= 1; di++)
		{
			for (int dj = -1; dj <= 1; dj++)
			{
				int a = i + di;
				int b = j + dj;
				if (a < 0 || a >= nx || b < 0 || b >= nz) continue;
				int idx = a * nz + b;
				if (In(cells[idx], at)) return idx;
			}
		}
		return i * nz + j;
	}

	private static bool In(Cell c, Vector2 p)
	{
		return Tri(c.a, c.b, c.c, p) || Tri(c.a, c.c, c.d, p);
	}

	private static bool Tri(Vector2 a, Vector2 b, Vector2 c, Vector2 p)
	{
		float d1 = Cross(a, b, p);
		float d2 = Cross(b, c, p);
		float d3 = Cross(c, a, p);
		return Mathf.Min(d1, Mathf.Min(d2, d3)) >= 0f || Mathf.Max(d1, Mathf.Max(d2, d3)) <= 0f;
	}

	private static float Cross(Vector2 a, Vector2 b, Vector2 p)
	{
		return (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
	}

	public bool SolidAt(Vector3 world)
	{
		return Intact(CellAt(world));
	}

	public static GillaIce On(Vector3 world, float under, float over)
	{
		for (int i = 0; i < all.Count; i++)
		{
			GillaIce ice = all[i];
			if (ice == null || !ice.isActiveAndEnabled) continue;
			float top = ice.Top;
			if (world.y >= top - under && world.y <= top + over && ice.SolidAt(world))
			{
				return ice;
			}
		}
		return null;
	}

	private bool Near(Vector3 p, float margin)
	{
		Vector3 pos = transform.position;
		return Mathf.Abs(p.x - pos.x) < size.x * 0.5f + margin && Mathf.Abs(p.z - pos.z) < size.y * 0.5f + margin && Mathf.Abs(p.y - pos.y) < margin + 4f;
	}

	// Samples the local player's head, feet and hands once per frame (shared by every ice sheet).
	private static bool See(out Player gt)
	{
		gt = Player.Instance;
		if (gt == null || gt.headCollider == null || gt.bodyCollider == null) return false;
		if (seenFrame == Time.frameCount) return true;
		int was = seenFrame;
		int now = Time.frameCount;
		seenFrame = Time.frameCount;
		if (body == null)
		{
			body = gt.GetComponent<Rigidbody>();
		}
		float dt = Time.deltaTime;
		Vector3 head = gt.headCollider.transform.position;
		CapsuleCollider bc = gt.bodyCollider;
		Transform bt = bc.transform;
		Vector3 foot = bt.TransformPoint(bc.center) - bt.up * (bc.height * 0.5f * bt.lossyScale.y);
		bool consecutive = was == now - 1;
		if (consecutive)
		{
			headPrev = headNow;
			footPrev = footNow;
		}
		else
		{
			headPrev = head;
			footPrev = foot;
		}
		headNow = head;
		footNow = foot;
		dt = Mathf.Max(dt, 0.0001f);
		for (int i = 0; i < 2; i++)
		{
			Vector3 h = gt.HandNow(i == 1);
			handPrev[i] = consecutive ? handNow[i] : h;
			handNow[i] = h;
			handVel[i] = (handNow[i] - handPrev[i]) / dt;
		}
		if (body != null)
		{
			float vy = body.linearVelocity.y;
			if (vy < lowVy || Time.time - lowVyAt > 0.25f)
			{
				lowVy = vy;
				lowVyAt = Time.time;
			}
		}
		return true;
	}

	private void Update()
	{
		if (!Application.isPlaying || cells == null) return;
		Drift();
		Refreeze();
		if (!See(out Player gt)) return;
		if (KillCam.Local != null && KillCam.Local.Busy) return;
		if (!Near(headNow, 6f)) return;
		Vector3 vel = body != null ? body.linearVelocity : Vector3.zero;
		float top = Top;
		float bottom = Bottom;
		float fall = Mathf.Min(vel.y, lowVy);
		// Landing on the ice hard enough: a hand, the head or the feet came down through the top this frame.
		if (fall < -landBreak)
		{
			for (int i = 0; i < 4; i++)
			{
				Vector3 now;
				Vector3 prev;
				if (i < 2)
				{
					now = handNow[i];
					prev = handPrev[i];
				}
				else if (i == 2)
				{
					now = headNow;
					prev = headPrev;
				}
				else
				{
					now = footNow;
					prev = footPrev;
				}
				if (prev.y >= top - 0.03f && now.y <= top + 0.12f && now.y >= bottom - 1.5f && SolidAt(now))
				{
					float r = Mathf.Min(hole + (-fall - landBreak) * 0.08f, 3f);
					ByYou(new Vector3(now.x, top, now.z), r, new Vector3(vel.x, fall, vel.z));
					lowVy = 0f;
					Buzz(XRNode.LeftHand, 0.9f, 0.2f);
					Buzz(XRNode.RightHand, 0.9f, 0.2f);
					return;
				}
			}
		}
		// Slapping the top: the ice sings.
		for (int i = 0; i < 2; i++)
		{
			if (handVel[i].y <= -singHit && handPrev[i].y >= top - 0.02f && handNow[i].y <= top + 0.04f && handNow[i].y >= top - 0.5f && SolidAt(handNow[i]))
			{
				Sing(new Vector3(handNow[i].x, top, handNow[i].z), -handVel[i].y);
				break;
			}
		}
		// Punching up from below.
		for (int i = 0; i < 2; i++)
		{
			if (handVel[i].y >= hitBreak + 0.6f && handPrev[i].y <= bottom - 0.01f && handNow[i].y >= bottom - 0.2f && handNow[i].y <= top + 0.3f && SolidAt(handNow[i]))
			{
				ByYou(new Vector3(handNow[i].x, bottom, handNow[i].z), hole * 0.8f, handVel[i] * 0.5f);
				Buzz(i == 0 ? XRNode.LeftHand : XRNode.RightHand, 0.9f, 0.15f);
				return;
			}
		}
		// Swimming up into it head first.
		if (vel.y > hitBreak && headNow.y < bottom && headNow.y > bottom - 0.4f && SolidAt(headNow))
		{
			ByYou(new Vector3(headNow.x, bottom, headNow.z), hole, vel);
			Buzz(XRNode.LeftHand, 0.6f, 0.15f);
			Buzz(XRNode.RightHand, 0.6f, 0.15f);
		}
	}

	private void LateUpdate()
	{
		if (!Application.isPlaying || cells == null) return;
		Player gt = Player.Instance;
		if (gt == null) return;
		if (gt.headCollider == null) return;
		if (Near(gt.headCollider.transform.position, 4f))
		{
			Glide(gt);
		}
	}

	public static Vector3 Slid(Vector3 flat, Vector3 push, float stroke, float brake, float dt)
	{
		float keep = Mathf.Exp(-brake * (1f - Mathf.Min(push.magnitude, 1f)) * dt);
		return flat * keep + push * (stroke * dt);
	}

	// Skating: hands touching the ice push the body the other way; the slide slowly brakes.
	private static void Glide(Player gt)
	{
		if (glideFrame == Time.frameCount) return;
		int was = glideWas;
		int now = Time.frameCount;
		glideFrame = Time.frameCount;
		glideWas = Time.frameCount;
		float dt = Time.deltaTime;
		if (dt <= 0f) return;
		if (body == null)
		{
			body = gt.GetComponent<Rigidbody>();
		}
		Vector3 pos = gt.transform.position;
		GillaIce best = null;
		int count = 0;
		for (int i = 0; i < 2; i++)
		{
			Vector3 rel = gt.HandNow(i == 1) - pos;
			float px;
			float pz;
			if (was == now - 1)
			{
				Vector3 v = (rel - relWas[i]) / dt;
				if (v.sqrMagnitude > 36f)
				{
					float m = v.magnitude;
					v = v / m * 6f;
				}
				px = v.x;
				pz = v.z;
			}
			else
			{
				px = Vector3.zero.x;
				pz = Vector3.zero.z;
			}
			relWas[i] = rel;
			pushing[i] = Vector3.zero;
			if (gt.IsHandTouching(i == 0))
			{
				Vector3 at = HandAt(gt, i == 1);
				GillaIce ice = On(at, 0.12f, 0.3f);
				if (ice != null)
				{
					best = ice;
					pushing[i] = new Vector3(px, 0f, pz);
					count++;
				}
			}
		}
		if (best == null) return;
		if (body == null) return;
		if (body.isKinematic) return;
		if (gt.disableMovement) return;
		Vector3 vel = body.linearVelocity;
		Vector3 flat = new Vector3(vel.x, 0f, vel.z);
		float speed = flat.magnitude;
		Vector3 push = -(pushing[0] + pushing[1]) / count;
		Vector3 slid = Slid(flat, push, best.stroke, best.brake * count * 0.5f, dt);
		float cap = Mathf.Max(speed, best.most);
		if (slid.magnitude > cap)
		{
			slid = slid.normalized * cap;
		}
		body.linearVelocity = new Vector3(slid.x, vel.y, slid.z);
	}

	private void Sing(Vector3 at, float speed)
	{
		if (Time.time - sangAt < 1.2f) return;
		sangAt = Time.time;
		Sfx.Play(singSounds, at, Mathf.Clamp(speed / 6f, 0.35f, 1f), 0.94f, 1.06f);
	}

	// Thrown items (held by nobody, owned by you) break or tap the ice.
	private void OnCollisionEnter(Collision c)
	{
		if (!Application.isPlaying) return;
		if (c.rigidbody == null) return;
		if (c.contactCount == 0) return;
		GillaItem item = c.rigidbody.GetComponent<GillaItem>();
		if (item == null) return;
		if (!item.Mine) return;
		if (item.Hand >= 0) return;
		float speed = c.relativeVelocity.magnitude;
		Vector3 p = c.GetContact(0).point;
		if (speed >= thrownBreak && SolidAt(p))
		{
			ByYou(p, hole * 0.75f, c.relativeVelocity * -0.3f);
		}
		else if (speed > 1.5f)
		{
			Tap(p, speed);
		}
	}

	// Called by held items (pickaxes and other gear) when they hit a collider.
	public static void Struck(Collider on, Vector3 at, float speed, GillaItem item)
	{
		if (on == null || !Application.isPlaying) return;
		GillaIce ice = on.GetComponent<GillaIce>();
		if (ice == null || !ice.isActiveAndEnabled) return;
		if (!ice.SolidAt(at)) return;
		float size;
		float needs;
		// RECOVERY: unsure — the first tool type is unnamed in the dump (its slot sits between GillaIce and GillaPickaxe); GillaMinePick assumed.
		if (item != null && (item.GetComponent<GillaMinePick>() != null || item.GetComponent<GillaPickaxe>() != null))
		{
			size = 0.9f;
			needs = ice.toolBreak;
		}
		else
		{
			size = 0.7f;
			needs = ice.struckBreak;
		}
		if (needs > speed)
		{
			if (speed > 1.2f)
			{
				ice.Tap(at, speed);
			}
			return;
		}
		ice.ByYou(at, size * ice.hole, Vector3.down * speed * 0.3f);
		if (item != null && item.Hand >= 0)
		{
			Buzz(item.Hand != 0 ? XRNode.RightHand : XRNode.LeftHand, 1f, 0.15f);
		}
	}

	private void Tap(Vector3 at, float speed)
	{
		if (Time.time - tappedAt < 0.15f) return;
		tappedAt = Time.time;
		Sfx.Play(crackSounds, at, Mathf.Clamp(speed * 0.125f, 0.15f, 0.7f), 0.9f, 1.15f);
	}

	private void ByYou(Vector3 at, float radius, Vector3 push)
	{
		if (!BreakAt(at, radius, push)) return;
		NetworkApe local = NetworkApe.Local;
		if (local == null) return;
		if (local.Object == null) return;
		if (!local.Object.Runner) return;
		if (!local.Object.Runner.Exists(local.Object)) return;
		SendBreakIce(local, at, radius, push);
	}

	public static void BrokenByOther(Vector3 at, float radius, Vector3 push)
	{
		BreakAt(at, Mathf.Clamp(radius, 0.1f, 3f), push);
	}

	public static bool BreakAt(Vector3 at, float radius, Vector3 push)
	{
		GillaIce first = null;
		for (int i = 0; i < all.Count; i++)
		{
			GillaIce ice = all[i];
			if (ice != null && ice.isActiveAndEnabled && ice.Crack(at, radius, push))
			{
				if (first == null)
				{
					first = ice;
				}
			}
		}
		if (first == null) return false;
		Sfx.Play(first.breakSounds, at, 1f, 0.7f, 0.85f);
		Sfx.Play(first.crackSounds, at, 0.6f, 0.75f, 0.9f);
		Sfx.Play(first.singSounds, at, 0.9f, 0.9f, 1f);
		return true;
	}

	private bool Crack(Vector3 at, float radius, Vector3 push)
	{
		if (cells == null) return false;
		Vector3 pos = transform.position;
		if (Mathf.Abs(at.y - pos.y) > 4f) return false;
		float lx = at.x - pos.x;
		if (Mathf.Abs(lx) > size.x * 0.5f + radius + cell) return false;
		float lz = at.z - pos.z;
		if (Mathf.Abs(lz) > size.y * 0.5f + radius + cell) return false;
		int k = CellAt(at);
		Vector2 from = new Vector2(lx, lz);
		bool any = false;
		for (int i = 0; i < cells.Length; i++)
		{
			if (cells[i].kind != 0 || cells[i].brokenAt >= 0f) continue;
			if (i != k)
			{
				Vector2 d = cells[i].mid - from;
				if (Mathf.Sqrt(d.x * d.x + d.y * d.y) > radius) continue;
			}
			cells[i].brokenAt = Time.time;
			broken++;
			Shards(i, from, push);
			any = true;
		}
		if (!any) return false;
		Shape();
		return true;
	}

	private void Shards(int k, Vector2 from, Vector3 push)
	{
		Cell c = cells[k];
		Piece(c.a, c.b, c.c, from, push);
		Piece(c.a, c.c, c.d, from, push);
	}

	// One floating triangle of broken ice, drifting away from where it broke.
	private void Piece(Vector2 a, Vector2 b, Vector2 c, Vector2 from, Vector3 push)
	{
		if (shards.Count > 27) return;
		if (!Application.isPlaying) return;
		float s = Random.Range(0.62f, 0.85f);
		Vector2 ctr = (a + b + c) / 3f;
		Vector2[] p = new Vector2[3];
		p[0] = (a - ctr) * s;
		p[1] = (b - ctr) * s;
		p[2] = (c - ctr) * s;
		List<Vector3> v = new List<Vector3>();
		List<Vector3> n = new List<Vector3>();
		List<Vector2> uv = new List<Vector2>();
		List<Color> col = new List<Color>();
		List<int> t = new List<int>();
		Vector3 pos = transform.position;
		Vector2 o = new Vector2(ctr.x + pos.x, ctr.y + pos.z);
		Vector3 shift = new Vector3(ctr.x, 0f, ctr.y);
		Vector3 t0 = new Vector3(p[0].x, above, p[0].y);
		Vector3 t1 = new Vector3(p[1].x, above, p[1].y);
		Vector3 t2 = new Vector3(p[2].x, above, p[2].y);
		Quad(v, n, uv, col, t, t0, t1, t2, t2, Vector3.up, o, shift);
		Vector3 drop = Vector3.up * (-below - above);
		Quad(v, n, uv, col, t, t0 + drop, t1 + drop, t2 + drop, t2 + drop, Vector3.down, o, shift);
		for (int e = 0; e < 3; e++)
		{
			Vector2 ea = p[e];
			Vector2 eb = p[e == 2 ? 0 : e + 1];
			float dx = eb.x - ea.x;
			float dy = eb.y - ea.y;
			float len = Mathf.Sqrt(dx * dx + dy * dy);
			Vector3 face = len > 1e-5f ? new Vector3(dy / len, 0f, -dx / len) : Vector3.zero;
			Vector2 half = (ea + eb) * 0.5f;
			if (half.x * face.x + half.y * face.z < 0f)
			{
				face = -face;
			}
			Vector3 a3 = new Vector3(ea.x, above, ea.y);
			Vector3 b3 = new Vector3(eb.x, above, eb.y);
			Quad(v, n, uv, col, t, a3, b3, b3 + drop, a3 + drop, face, o, shift);
		}
		Mesh mesh = new Mesh();
		mesh.name = "Ice Shard";
		Fill(mesh, v, n, uv, col, t);
		GameObject go = new GameObject("Ice Shard");
		go.transform.SetParent(transform, false);
		go.transform.localPosition = new Vector3(ctr.x, 0f, ctr.y);
		go.AddComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer r = go.AddComponent<MeshRenderer>();
		r.sharedMaterial = GetComponent<MeshRenderer>().sharedMaterial;
		r.shadowCastingMode = ShadowCastingMode.Off;
		Vector2 away2 = ctr - from;
		Vector3 away = away2.sqrMagnitude > 0.0001f ? new Vector3(away2.x, 0f, away2.y).normalized : Random.insideUnitSphere;
		Shard shard = new Shard();
		shard.t = go.transform;
		shard.mesh = mesh;
		float fling = Random.Range(0.3f, 0.9f);
		Vector3 shove = new Vector3(push.x * 0.15f, 0f, push.z * 0.15f);
		if (shove.sqrMagnitude > 1.44f)
		{
			shove = shove / shove.magnitude * 1.2f;
		}
		shard.vel = new Vector3(away.x * fling + shove.x, 0f, away.z * fling + shove.z);
		shard.tilt = new Vector3(Random.Range(-14f, 14f), Random.Range(-40f, 40f), Random.Range(-14f, 14f));
		shard.born = Time.time;
		shard.phase = Random.Range(0f, 6.3f);
		float dip = push.y * 0.02f;
		shard.y = dip > 0f ? 0f : dip;
		shards.Add(shard);
	}

	// Shards bob, spin, slow down and sink, then are removed after 4.5 s.
	private void Drift()
	{
		if (shards == null || shards.Count == 0) return;
		float dt = Time.deltaTime;
		if (shards.Count < 1) return;
		float keep = Mathf.Exp(dt * -1.4f);
		float settle = Mathf.Clamp01(1f - Mathf.Exp(dt * -3f));
		for (int i = shards.Count - 1; i >= 0; i--)
		{
			Shard s = shards[i];
			float age = Time.time - s.born;
			if (age > 4.5f || s.t == null)
			{
				if (s.t != null)
				{
					Object.Destroy(s.t.gameObject);
				}
				if (s.mesh != null)
				{
					Object.Destroy(s.mesh);
				}
				shards.RemoveAt(i);
				continue;
			}
			s.vel *= keep;
			Vector3 lp = s.t.localPosition;
			float f = Mathf.Clamp01(age / 4.5f);
			s.y += (0f - s.y) * settle;
			float bob = Mathf.Sin(age * 3.2f + s.phase) * 0.025f * (1f - f);
			float sink = age > 2.4f ? (age - 2.4f) * 0.3f : 0f;
			s.t.localPosition = new Vector3(lp.x + dt * s.vel.x, s.y + bob + -0.02f - sink, lp.z + dt * s.vel.z);
			float rock = Mathf.Sin(age * 2.1f + s.phase);
			float roll = Mathf.Cos(age * 1.7f + s.phase);
			// RECOVERY: unsure — one SIMD lane (the y spin, tilt.y * min(age, 1.5)) came from an undecoded instruction.
			s.t.localRotation = Quaternion.Euler(s.tilt.x * rock * (1f - f), s.tilt.y * Mathf.Min(age, 1.5f), s.tilt.z * roll * (1f - f));
		}
	}

	private void ClearShards()
	{
		if (shards == null) return;
		foreach (Shard s in shards)
		{
			if (s.t != null)
			{
				Gone(s.t.gameObject);
			}
			Gone(s.mesh);
		}
		shards.Clear();
	}

	// Every 0.5 s, cells broken longer than `refreeze` seconds freeze over again, unless someone is in the hole.
	private void Refreeze()
	{
		if (broken == 0) return;
		if (Time.time < nextFreeze) return;
		nextFreeze = Time.time + 0.5f;
		if (cells == null) return;
		bool any = false;
		Vector3 at = Vector3.zero;
		for (int i = 0; i < cells.Length; i++)
		{
			if (cells[i].kind != 0) continue;
			float since = cells[i].brokenAt;
			if (since < 0f) continue;
			if (Time.time - since < refreeze) continue;
			Vector3 pos = transform.position;
			Vector3 w = new Vector3(cells[i].mid.x + pos.x, pos.y + 0f, cells[i].mid.y + pos.z);
			if (Someone(w, cells[i].reach + 0.8f)) continue;
			cells[i].brokenAt = -1f;
			broken--;
			any = true;
			at = w;
		}
		if (!any) return;
		Shape();
		Sfx.Play(crackSounds, at, 0.25f, 1.2f, 1.4f);
	}

	private bool Someone(Vector3 at, float reach)
	{
		float lo = Bottom - 3f;
		float hi = Top + 1.6f;
		bool Close(Vector3 p)
		{
			if (!(p.y > lo) || !(p.y < hi)) return false;
			float dx = p.x - at.x;
			float dz = p.z - at.z;
			return dx * dx + dz * dz < reach * reach;
		}
		if (seenFrame >= Time.frameCount - 2)
		{
			if (Close(headNow) || Close(footNow) || Close(handNow[0]) || Close(handNow[1])) return true;
		}
		foreach (NetworkApe ape in NetworkApe.All)
		{
			if (ape == null || ape == NetworkApe.Local) continue;
			if (ape.head == null || !ape.isActiveAndEnabled) continue;
			if (Close(ape.head.position)) return true;
		}
		return false;
	}

	private static void Buzz(XRNode node, float strength, float seconds)
	{
		InputDevice device = InputDevices.GetDeviceAtXRNode(node);
		if (device.isValid)
		{
			device.SendHapticImpulse(0u, strength, seconds);
		}
	}

	// Player.HandAt(bool): the last resolved hand position.
	private static Vector3 HandAt(Player gt, bool right)
	{
		return gt.HandAt(right);
	}

	// The build calls NetworkApe.RPC_BreakIce(at, radius, push) on your own ape: the others' copies of this ice break too.
	private static void SendBreakIce(NetworkApe local, Vector3 at, float radius, Vector3 push)
	{
		local.RPC_BreakIce(at, radius, push);
	}
}
