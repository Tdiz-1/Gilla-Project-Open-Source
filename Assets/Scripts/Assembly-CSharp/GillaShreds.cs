// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Cuts a skinned (or plain) mesh's skin into a few dozen pieces once, off the main thread, and keeps the
// result per mesh: each piece is a patch of the skin with a "meat" cap closing it from inside, all of them
// laid out in one mesh (whole) whose submeshes are the skin's materials plus one for the meat. A Skin is one
// renderer using such a layout: Open swaps its mesh for its own copy, Take hides a piece of it (it's torn
// off), Loose makes a separate mesh of one piece where it is now, and Let moves the weights of the bones a
// rigidbody owns onto bones that stay, so what's left hangs right once that part is gone.
public static class GillaShreds
{
	private sealed class Torn
	{
		public readonly List<Vector3> at;

		public readonly List<Vector3> face;

		public readonly List<Vector2> photo;

		public readonly List<int> from;

		public readonly List<(int sub, int[] tris)> skin;

		public int[] meat;

		public Torn()
		{
			at = new List<Vector3>();
			face = new List<Vector3>();
			photo = new List<Vector2>();
			from = new List<int>();
			skin = new List<(int sub, int[] tris)>();
		}
	}

	// The skin's triangles in 5 cm cells: how far a point is out of (or into) the skin, and the skin
	// vertex it's nearest.
	private sealed class Fur
	{
		private readonly Vector3[] at;

		private readonly Vector3[] outward;

		private readonly int[] of;

		private readonly Dictionary<Vector3Int, List<int>> cells = new Dictionary<Vector3Int, List<int>>();

		private static Vector3Int Cell(Vector3 p)
		{
			return Vector3Int.FloorToInt(p / 0.05f);
		}

		public Fur(Vector3[] all, Vector3[] faces, List<(int a, int b, int c, int sub)> skin)
		{
			at = new Vector3[skin.Count * 3];
			of = new int[skin.Count * 3];
			outward = new Vector3[skin.Count];
			for (int i = 0; i < skin.Count; i++)
			{
				(int a, int b, int c, int sub) f = skin[i];
				of[i * 3] = f.a;
				at[i * 3] = all[f.a];
				of[i * 3 + 1] = f.b;
				at[i * 3 + 1] = all[f.b];
				of[i * 3 + 2] = f.c;
				at[i * 3 + 2] = all[f.c];
				Vector3 A = all[f.a];
				Vector3 B = all[f.b];
				Vector3 C = all[f.c];
				Vector3 n = Vector3.Cross(B - A, C - A);
				float mag = n.magnitude;
				outward[i] = mag > 1e-05f ? n / mag : Vector3.zero;
				if (Vector3.Dot(outward[i], A + B + C) < 0f)
				{
					outward[i] = -outward[i];
				}
				Vector3Int lo = Cell(Vector3.Min(Vector3.Min(A, B), C) + Vector3.one * -0.025f);
				Vector3Int hi = Cell(Vector3.Max(Vector3.Max(A, B), C) + Vector3.one * 0.025f);
				for (int x = lo.x; x <= hi.x; x++)
				{
					for (int y = lo.y; y <= hi.y; y++)
					{
						for (int z = lo.z; z <= hi.z; z++)
						{
							Vector3Int key = new Vector3Int(x, y, z);
							if (!cells.TryGetValue(key, out List<int> list))
							{
								list = new List<int>();
								cells[key] = list;
							}
							list.Add(i);
						}
					}
				}
			}
		}

		// How far p is out past the nearest bit of skin within 2.5 cm (along that bit's outward), or -2.5 cm
		// if there's none that near.
		public float Over(Vector3 p, out Vector3 way)
		{
			way = Vector3.zero;
			if (!cells.TryGetValue(Cell(p), out List<int> list))
			{
				return -0.025f;
			}
			float best = 0.025f;
			float deep = -0.025f;
			foreach (int i in list)
			{
				Vector3 q = Nearest(p, at[i * 3], at[i * 3 + 1], at[i * 3 + 2]);
				float d = (q - p).magnitude;
				if (d < best)
				{
					way = outward[i];
					deep = Vector3.Dot(p - q, way);
					best = d;
				}
			}
			return deep;
		}

		public int Under(Vector3 p)
		{
			float best = float.MaxValue;
			int which = 0;
			for (int i = 0; i < at.Length; i++)
			{
				float d = (at[i] - p).sqrMagnitude;
				if (d < best)
				{
					best = d;
					which = i;
				}
			}
			return of[which];
		}
	}

	public sealed class Piece
	{
		public Vector3 middle;

		public int bone;

		public Vector3[] at;

		public Vector3[] faces;

		public Vector3[] feel;

		public Vector2[] photo;

		public int[] from;

		public int[] meat;

		public List<(int sub, int[] tris)> skin;

		public Piece()
		{
			skin = new List<(int sub, int[] tris)>();
		}
	}

	public sealed class Layout
	{
		public Piece[] pieces;

		public Mesh whole;

		public int subs;

		public int users;

		public float asked;

		public BoneWeight[] weights;

		public Matrix4x4[] binds;

		public int[] start;

		public int[] count;

		public int[] first;

		internal Source source;

		internal Task<Piece[]> coming;

		// Whether the pieces are worked out and the whole mesh made (making it, the first time it's asked
		// once they're worked out).
		public bool Ready
		{
			get
			{
				if (whole != null)
				{
					return true;
				}
				if (coming == null || !coming.IsCompleted)
				{
					return false;
				}
				if (coming.IsFaulted)
				{
					Debug.LogError("[GillaShreds] a skin couldn't be split: " + coming.Exception?.ToString());
					pieces = new Piece[0];
				}
				else
				{
					pieces = coming.Result;
				}
				coming = null;
				Put(this);
				return true;
			}
		}
	}

	internal sealed class Source
	{
		public string name;

		public Vector3[] at;

		public Vector3[] faces;

		public Vector4[] tangents;

		public Color32[] colours;

		public Vector2[] photo;

		public readonly List<Vector4>[] more;

		public int[][] tris;

		public bool[] skin;

		public BoneWeight[] weights;

		public Matrix4x4[] binds;

		public Bounds bounds;

		public float scale;

		public Source()
		{
			more = new List<Vector4>[8];
		}
	}

	public sealed class Skin
	{
		public int slot;

		public int left;

		public Renderer renderer;

		public Layout layout;

		public bool[] gone;

		public float[] chewed;

		public Mesh mine;

		public Material[] outside;

		private Transform[] bones;

		private BoneWeight[] ownWeights;

		private Vector3[] ownAt;

		private Vector3[] ownFaces;

		private static readonly int[] nothing = new int[0x6000];

		public bool On => mine != null;

		public bool Ready => layout != null && layout.Ready;

		public bool Built => layout != null && layout.whole != null;

		public Skin(int slot, Renderer r, Material flesh)
		{
			this.slot = slot;
			renderer = r;
			outside = r.sharedMaterials;
			Mesh mesh = MeshOf(r);
			layout = Of(mesh, outside, ScaleOf(r, mesh), flesh);
			if (layout != null)
			{
				layout.users++;
			}
			if (r is SkinnedMeshRenderer smr)
			{
				bones = smr.bones;
			}
		}

		public void Begin()
		{
			if (gone != null)
			{
				return;
			}
			left = layout.pieces.Length;
			gone = new bool[left];
			chewed = new float[left];
		}

		// Puts this renderer on its own copy of the whole mesh (skin materials, then flesh for the meat).
		public void Open(Material flesh, GameObject keeper)
		{
			if (On)
			{
				return;
			}
			Begin();
			mine = Object.Instantiate(layout.whole);
			Material[] mats = new Material[layout.subs + 1];
			for (int k = 0; k < layout.subs; k++)
			{
				Material m = flesh;
				if (k < outside.Length && outside[k] != null)
				{
					m = outside[k];
				}
				mats[k] = m;
			}
			mats[layout.subs] = flesh;
			if (renderer is SkinnedMeshRenderer smr)
			{
				mine.name = layout.whole.name;
				Bounds b = smr.localBounds;
				smr.sharedMesh = mine;
				smr.sharedMaterials = mats;
				smr.localBounds = b;
				if (!keeper.TryGetComponent(out GillaOwnMeshes own))
				{
					own = keeper.AddComponent<GillaOwnMeshes>();
				}
				own.meshes.Add(mine);
				return;
			}
			MeshFilter mf = renderer.GetComponent<MeshFilter>();
			Mesh old = mf.sharedMesh;
			mine.name = "Corpse_Shreds";
			mf.sharedMesh = mine;
			renderer.sharedMaterials = mats;
			if (old != null && (old.name.StartsWith("Corpse_") || old.name.StartsWith("Torn_")))
			{
				Kill(old);
			}
		}

		public void Done()
		{
			if (layout != null)
			{
				layout.users--;
			}
			layout = null;
		}

		public Transform BoneOf(int piece)
		{
			Piece p = layout.pieces[piece];
			if (bones != null && p.bone >= 0 && p.bone < bones.Length && bones[p.bone] != null)
			{
				return bones[p.bone];
			}
			return renderer != null ? renderer.transform : null;
		}

		// Where a piece's bind space is in the world now.
		public Matrix4x4 Frame(int piece)
		{
			Piece p = layout.pieces[piece];
			if (bones != null && p.bone >= 0 && p.bone < bones.Length && p.bone < layout.binds.Length && bones[p.bone] != null)
			{
				return bones[p.bone].localToWorldMatrix * layout.binds[p.bone];
			}
			return renderer.transform.localToWorldMatrix;
		}

		// Which bones are rb's (it's their nearest rigidbody up), or null if none are.
		private bool[] Below(Rigidbody rb)
		{
			if (bones == null || rb == null)
			{
				return null;
			}
			if (layout == null || layout.weights == null || layout.weights.Length == 0)
			{
				return null;
			}
			bool[] dead = null;
			for (int i = 0; i < bones.Length; i++)
			{
				if (bones[i] != null && bones[i].GetComponentInParent<Rigidbody>() == rb)
				{
					if (dead == null)
					{
						dead = new bool[bones.Length];
					}
					dead[i] = true;
				}
			}
			return dead;
		}

		// Whether any of the skin is weighted to rb's bones.
		public bool Leans(Rigidbody rb)
		{
			bool[] dead = Below(rb);
			if (dead == null)
			{
				return false;
			}
			BoneWeight[] weights = layout.weights;
			for (int i = 0; i < weights.Length; i++)
			{
				BoneWeight w = weights[i];
				if (w.weight0 > 0f && Lost(dead, w.boneIndex0))
				{
					return true;
				}
				if (w.weight1 > 0f && Lost(dead, w.boneIndex1))
				{
					return true;
				}
				if (w.weight2 > 0f && Lost(dead, w.boneIndex2))
				{
					return true;
				}
				if (w.weight3 > 0f && Lost(dead, w.boneIndex3))
				{
					return true;
				}
			}
			return false;
		}

		// Moves what rb's bones held onto bones that stay, piece by piece (those not torn off yet).
		public void Let(Rigidbody rb)
		{
			if (!On)
			{
				return;
			}
			if (layout.weights == null)
			{
				return;
			}
			bool[] dead = Below(rb);
			if (dead == null)
			{
				return;
			}
			if (ownWeights == null)
			{
				ownWeights = mine.boneWeights;
				ownAt = mine.vertices;
				ownFaces = mine.normals;
				if (ownFaces.Length != ownAt.Length)
				{
					ownFaces = null;
				}
			}
			if (ownWeights.Length != ownAt.Length)
			{
				return;
			}
			Matrix4x4[] poses = Poses(bones, layout.binds);
			int most = 4;
			if (renderer is SkinnedMeshRenderer smr)
			{
				most = Reach(smr);
			}
			bool moved = false;
			for (int i = 0; i < layout.pieces.Length; i++)
			{
				if (gone[i])
				{
					continue;
				}
				Piece p = layout.pieces[i];
				moved |= Shift(poses, dead, ownAt, ownFaces, ownWeights, layout.first[i], p.at.Length, p.bone, most);
			}
			if (!moved)
			{
				return;
			}
			mine.SetVertices(ownAt, 0, ownAt.Length, (MeshUpdateFlags)9);
			if (ownFaces != null)
			{
				mine.SetNormals(ownFaces, 0, ownFaces.Length, (MeshUpdateFlags)9);
			}
			mine.boneWeights = ownWeights;
		}

		// Hides a piece: its triangles in every submesh are zeroed in this renderer's copy.
		public void Take(int piece)
		{
			if (gone[piece])
			{
				return;
			}
			gone[piece] = true;
			left--;
			int n = checked(layout.subs + 1);
			int at = n * piece;
			for (int k = 0; k < n; k++)
			{
				int many = layout.count[at + k];
				if (many < 1)
				{
					continue;
				}
				int s = layout.start[at + k];
				do
				{
					int c = Math.Min(many, nothing.Length);
					mine.SetIndexBufferData(nothing, 0, s, c, (MeshUpdateFlags)9);
					many -= c;
					s += c;
				}
				while (many > 0);
			}
		}

		// A mesh of one piece where it is in the world now, around its middle (centre); looks is each of its
		// submeshes' skin material (-1 for the meat).
		public Mesh Loose(int piece, out Vector3 centre, out int[] looks)
		{
			Piece p = layout.pieces[piece];
			int n = p.at.Length;
			Vector3[] at = new Vector3[n];
			Vector3[] faces = new Vector3[n];
			if (bones != null && layout.weights.Length != 0)
			{
				Dictionary<int, Matrix4x4> cache = new Dictionary<int, Matrix4x4>();
				int o = ownWeights != null ? layout.first[piece] : 0;
				for (int i = 0; i < n; i++)
				{
					BoneWeight w = ownWeights != null ? ownWeights[o + i] : layout.weights[p.from[i]];
					Vector3 v = ownAt != null ? ownAt[o + i] : p.at[i];
					Vector3 nm = ownFaces != null ? ownFaces[o + i] : p.faces[i];
					Vector3 sumP = Vector3.zero;
					Vector3 sumN = Vector3.zero;
					float total = 0f;
					Add(w.boneIndex0, w.weight0);
					Add(w.boneIndex1, w.weight1);
					Add(w.boneIndex2, w.weight2);
					Add(w.boneIndex3, w.weight3);
					at[i] = total > 0f ? sumP / total : Frame(piece).MultiplyPoint3x4(v);
					faces[i] = sumN.sqrMagnitude > 1e-12f ? sumN.normalized : Vector3.up;

					void Add(int b, float k)
					{
						if (k <= 0f)
						{
							return;
						}
						Matrix4x4 m = Bone(b);
						sumP += m.MultiplyPoint3x4(v) * k;
						sumN += m.MultiplyVector(nm) * k;
						total += k;
					}
				}

				Matrix4x4 Bone(int b)
				{
					if (cache.TryGetValue(b, out Matrix4x4 m))
					{
						return m;
					}
					if (b < bones.Length && bones[b] != null)
					{
						m = bones[b].localToWorldMatrix * layout.binds[b];
					}
					else
					{
						m = renderer.transform.localToWorldMatrix;
					}
					cache[b] = m;
					return m;
				}
			}
			else
			{
				Matrix4x4 m = renderer.transform.localToWorldMatrix;
				for (int i = 0; i < n; i++)
				{
					at[i] = m.MultiplyPoint3x4(p.at[i]);
					faces[i] = m.MultiplyVector(p.faces[i]).normalized;
				}
			}
			Vector3 lo = Vector3.one * float.MaxValue;
			Vector3 hi = Vector3.one * -float.MaxValue;
			for (int i = 0; i < at.Length; i++)
			{
				lo = Vector3.Min(lo, at[i]);
				hi = Vector3.Max(hi, at[i]);
			}
			centre = (lo + hi) * 0.5f;
			for (int i = 0; i < n; i++)
			{
				at[i] -= centre;
			}
			Mesh mesh = new Mesh();
			mesh.name = "Shred";
			mesh.SetVertices(at);
			mesh.SetNormals(faces);
			mesh.SetUVs(0, p.photo);
			mesh.subMeshCount = p.skin.Count + 1;
			looks = new int[p.skin.Count + 1];
			for (int k = 0; k < p.skin.Count; k++)
			{
				mesh.SetTriangles(p.skin[k].tris, k, false);
				looks[k] = p.skin[k].sub;
			}
			mesh.SetTriangles(p.meat, p.skin.Count, false);
			looks[p.skin.Count] = -1;
			mesh.bounds = new Bounds(Vector3.zero, hi - lo);
			return mesh;
		}
	}

	private static readonly Dictionary<string, Layout> kept = new Dictionary<string, Layout>();

	private static readonly List<Vector3> points = new List<Vector3>();

	// One chunk of the skin as a piece: its skin as it is, then a meat cap closing it, made from the chunk's
	// inside faces split down to ~5 cm, eased smooth, roughened a little, and pressed in under the skin.
	private static Torn Tear(GillaShatter.Chunk c, Fur fur)
	{
		Torn t = new Torn();
		Dictionary<int, int> seen = new Dictionary<int, int>();
		Dictionary<Vector3Int, int> spots = new Dictionary<Vector3Int, int>();
		List<Vector3> at = new List<Vector3>();
		List<int> from = new List<int>();
		List<bool> edge = new List<bool>();
		foreach ((int sub, int[] tris) in c.subs)
		{
			int[] mine = new int[tris.Length];
			for (int k = 0; k < tris.Length; k++)
			{
				int v = tris[k];
				if (!seen.TryGetValue(v, out int r))
				{
					r = t.at.Count;
					seen.Add(v, r);
					t.at.Add(c.verts[v]);
					t.face.Add(c.norms[v]);
					t.photo.Add(c.uvs[v]);
					t.from.Add(c.from[v]);
					Vector3Int spot = Spot(c.verts[v]);
					if (!spots.ContainsKey(spot))
					{
						spots.Add(spot, at.Count);
						at.Add(c.verts[v]);
						from.Add(c.from[v]);
						edge.Add(true);
					}
				}
				mine[k] = r;
			}
			t.skin.Add((sub, mine));
		}

		int start = at.Count;
		Dictionary<int, int> map = new Dictionary<int, int>();
		List<int> list = new List<int>();
		for (int i = 0; i + 2 < c.meat.Length; i += 3)
		{
			Add(list, Point(c.meat[i]), Point(c.meat[i + 1]), Point(c.meat[i + 2]));
		}

		// up to four passes halving every edge longer than 5 cm that isn't on the skin
		Dictionary<long, int> halves;
		int pass = 0;
		while (true)
		{
			halves = new Dictionary<long, int>();
			List<int> next = new List<int>();
			for (int i = 0; i < list.Count; i += 3)
			{
				int a = list[i];
				int b = list[i + 1];
				int d = list[i + 2];
				int ab = Half(a, b);
				int bd = Half(b, d);
				int da = Half(d, a);
				int cut = (ab >= 0 ? 1 : 0) + (bd >= 0 ? 1 : 0) + (da >= 0 ? 1 : 0);
				if (cut == 0)
				{
					Add(next, a, b, d);
				}
				else if (cut == 3)
				{
					Add(next, a, ab, da);
					Add(next, ab, b, bd);
					Add(next, da, bd, d);
					Add(next, ab, bd, da);
				}
				else
				{
					// turn it round till the one cut edge is ab (or the one whole edge is da)
					while (cut == 1 ? ab < 0 : da >= 0)
					{
						int ta = a;
						a = b;
						b = d;
						d = ta;
						int tab = ab;
						ab = bd;
						bd = da;
						da = tab;
					}
					if (cut == 1)
					{
						Add(next, a, ab, d);
						Add(next, ab, b, d);
					}
					else
					{
						Add(next, ab, b, bd);
						Add(next, a, ab, bd);
						Add(next, a, bd, d);
					}
				}
			}
			list = next;
			if (halves.Count == 0)
			{
				break;
			}
			if (++pass == 4)
			{
				break;
			}
		}

		// inside points within 3 cm of one another are one
		int[] same = new int[at.Count];
		List<int> roots = new List<int>();
		for (int i = 0; i < at.Count; i++)
		{
			same[i] = i;
			if (edge[i])
			{
				continue;
			}
			foreach (int j in roots)
			{
				if ((at[j] - at[i]).sqrMagnitude < 0.0009f)
				{
					same[i] = j;
					break;
				}
			}
			if (same[i] == i)
			{
				roots.Add(i);
			}
		}
		List<int> final = new List<int>();
		for (int i = 0; i < list.Count; i += 3)
		{
			Add(final, same[list[i]], same[list[i + 1]], same[list[i + 2]]);
		}

		// ease the inside smooth (six times), keeping it near where it was
		int n = at.Count;
		Vector3[] sum = new Vector3[n];
		int[] near = new int[n];
		Vector3[] home = at.ToArray();
		for (int round = 0; round < 6; round++)
		{
			Array.Clear(sum, 0, n);
			Array.Clear(near, 0, n);
			for (int i = 0; i < final.Count; i += 3)
			{
				for (int e = 0; e < 3; e++)
				{
					int a = final[i + e];
					int b = final[i + (e == 2 ? 0 : e + 1)];
					sum[a] += at[b];
					sum[b] += at[a];
					near[a]++;
					near[b]++;
				}
			}
			for (int v = 0; v < n; v++)
			{
				if (edge[v] || near[v] < 1)
				{
					continue;
				}
				Vector3 p = at[v];
				Vector3 q = p + (sum[v] / near[v] - p) * 0.55f;
				q += (home[v] - q) * 0.12f;
				at[v] = q;
			}
		}

		// roughen it a little (less near the skin's edge), then press any of it that's out past the skin in
		Vector3[] nrm = Faces(at, final);
		for (int v = 0; v < n; v++)
		{
			if (edge[v])
			{
				continue;
			}
			Vector3 w = (at[v] + c.centre) * 100f;
			float s1 = Mathf.Sin(w.x * 1.1f + w.y * 0.5f);
			float s2 = Mathf.Sin(w.y * 1.3f + w.z * -0.6f);
			float s3 = Mathf.Sin(w.x * 0.7f + w.z * 1.2f);
			float s4 = Mathf.Sin(w.x * 2.3f + w.z * -1.9f + w.y * 2.1f);
			float closest = float.MaxValue;
			for (int j = 0; j < start; j++)
			{
				closest = Mathf.Min(closest, (at[j] - at[v]).sqrMagnitude);
			}
			float rim = Mathf.Sqrt(closest);
			float bump = Mathf.Min(((s1 + s2 + s3 + s4 * 0.7f) * 0.27f + 0.4f) * 0.009f, rim * 0.25f);
			at[v] = at[v] + nrm[v] * bump;
			float push = Mathf.Min(rim * 0.7f, 0.012f) + fur.Over(at[v] + c.centre, out Vector3 way);
			if (push > 0f)
			{
				at[v] = at[v] - way * push;
			}
		}

		home = at.ToArray();
		for (int round = 0; round < 6; round++)
		{
			bool any = false;
			for (int i = 0; i < final.Count; i += 3)
			{
				any |= Sink(final[i], final[i + 1], final[i + 2]);
				for (int e = 0; e < 3; e++)
				{
					int a = final[i + e];
					int b = final[i + (e == 2 ? 0 : e + 1)];
					if (a < b)
					{
						any |= Sink(a, b, -1);
					}
				}
			}
			if (!any)
			{
				break;
			}
		}

		for (int v = 0; v < n; v++)
		{
			if (edge[v] || near[v] < 1)
			{
				continue;
			}
			from[v] = fur.Under(at[v] + c.centre);
		}

		// the meat's own corners, one per side it faces most (so its photo is a flat 5x one that way)
		Vector3[] lit = Faces(at, final);
		int[] meat = new int[final.Count];
		Dictionary<(int, int), int> made = new Dictionary<(int, int), int>();
		for (int i = 0; i < final.Count; i += 3)
		{
			Vector3 p0 = at[final[i]];
			Vector3 e1 = at[final[i + 1]] - p0;
			Vector3 e2 = at[final[i + 2]] - p0;
			Vector3 f = Vector3.Cross(e1, e2);
			float fx = Mathf.Abs(f.x);
			float fy = Mathf.Abs(f.y);
			float fz = Mathf.Abs(f.z);
			int side = fx > fy && fx > fz ? 0 : (fy > fz ? 1 : 2);
			for (int e = 0; e < 3; e++)
			{
				int v = final[i + e];
				if (!made.TryGetValue((v, side), out int r))
				{
					r = t.at.Count;
					made.Add((v, side), r);
					Vector3 p = at[v];
					t.at.Add(p);
					t.face.Add(lit[v]);
					Vector2 uv = side == 0 ? new Vector2(p.z, p.y) : (side == 1 ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y));
					t.photo.Add(uv * 5f);
					t.from.Add(from[v]);
				}
				meat[i + e] = r;
			}
		}
		t.meat = meat;
		return t;

		static Vector3Int Spot(Vector3 v)
		{
			return Vector3Int.RoundToInt(v * 4000f);
		}

		int Point(int v)
		{
			if (map.TryGetValue(v, out int r))
			{
				return r;
			}
			if (spots.TryGetValue(Spot(c.verts[v]), out r))
			{
				map.Add(v, r);
				return r;
			}
			for (int j = start; j < at.Count; j++)
			{
				if ((at[j] - c.verts[v]).sqrMagnitude < 0.000256f)
				{
					map.Add(v, j);
					return j;
				}
			}
			at.Add(c.verts[v]);
			from.Add(c.from[v]);
			edge.Add(false);
			r = at.Count - 1;
			map.Add(v, r);
			return r;
		}

		static void Add(List<int> to, int a, int b, int d)
		{
			if (d == a || a == b || b == d)
			{
				return;
			}
			to.Add(a);
			to.Add(b);
			to.Add(d);
		}

		void Down(int i, Vector3 by)
		{
			if (edge[i])
			{
				return;
			}
			Vector3 off = at[i] - by - home[i];
			float sq = off.sqrMagnitude;
			if (sq > 0.0004f)
			{
				off = off / Mathf.Sqrt(sq) * 0.02f;
			}
			at[i] = home[i] + off;
		}

		bool Sink(int a, int b, int d)
		{
			bool fa = edge[a];
			bool fb = edge[b];
			int free;
			Vector3 mid;
			if (d >= 0)
			{
				free = (fb ? 0 : 1) + (fa ? 0 : 1) + (edge[d] ? 0 : 1);
				if (free == 0)
				{
					return false;
				}
				mid = (at[a] + at[b] + at[d]) / 3f;
			}
			else
			{
				free = (fb ? 0 : 1) + (fa ? 0 : 1);
				if (free == 0)
				{
					return false;
				}
				mid = (at[a] + at[b]) * 0.5f;
			}
			float deep = fur.Over(mid + c.centre, out Vector3 way) + 0.0025f;
			if (deep <= 0f)
			{
				return false;
			}
			float push = Mathf.Min((d >= 0 ? 3f : 2f) * (deep + 0.0025f) / free, 0.01f);
			Vector3 by = way * push;
			Down(a, by);
			Down(b, by);
			if (d >= 0)
			{
				Down(d, by);
			}
			return true;
		}

		int Half(int a, int b)
		{
			if (edge[a] && edge[b])
			{
				return -1;
			}
			if ((at[a] - at[b]).sqrMagnitude < 0.0025f)
			{
				return -1;
			}
			long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
			if (halves.TryGetValue(key, out int r))
			{
				return r;
			}
			r = at.Count;
			halves.Add(key, r);
			at.Add((at[a] + at[b]) * 0.5f);
			from.Add(from[a]);
			edge.Add(false);
			return r;
		}
	}

	// The point of triangle abc nearest p (Ericson, Real-Time Collision Detection 5.1.5).
	private static Vector3 Nearest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
	{
		Vector3 ab = b - a;
		Vector3 ac = c - a;
		Vector3 ap = p - a;
		float d1 = Vector3.Dot(ab, ap);
		float d2 = Vector3.Dot(ac, ap);
		if (d1 <= 0f && d2 <= 0f)
		{
			return a;
		}
		Vector3 bp = p - b;
		float d3 = Vector3.Dot(ab, bp);
		float d4 = Vector3.Dot(ac, bp);
		if (d3 >= 0f && d4 <= d3)
		{
			return b;
		}
		float vc = d1 * d4 - d3 * d2;
		if (vc <= 0f && d1 >= 0f && d3 <= 0f)
		{
			return a + ab * (d1 / (d1 - d3));
		}
		Vector3 cp = p - c;
		float d5 = Vector3.Dot(ab, cp);
		float d6 = Vector3.Dot(ac, cp);
		if (d6 >= 0f && d5 <= d6)
		{
			return c;
		}
		float vb = d5 * d2 - d1 * d6;
		if (vb <= 0f && d2 >= 0f && d6 <= 0f)
		{
			return a + ac * (d2 / (d2 - d6));
		}
		float va = d3 * d6 - d5 * d4;
		if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
		{
			return b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
		}
		float denom = 1f / (va + vb + vc);
		float v = vb * denom;
		float w = vc * denom;
		return a + ab * v + ac * w;
	}

	private static Vector3[] Faces(List<Vector3> at, List<int> tris)
	{
		Vector3[] n = new Vector3[at.Count];
		for (int i = 0; i + 2 < tris.Count; i += 3)
		{
			int t0 = tris[i];
			int t1 = tris[i + 1];
			int t2 = tris[i + 2];
			Vector3 f = Vector3.Cross(at[t1] - at[t0], at[t2] - at[t0]);
			n[t0] += f;
			n[t1] += f;
			n[t2] += f;
		}
		for (int i = 0; i < n.Length; i++)
		{
			n[i] = n[i].sqrMagnitude > 1e-18f ? n[i].normalized : Vector3.up;
		}
		return n;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Fresh()
	{
		Clear();
	}

	public static void Clear()
	{
		foreach (Layout l in kept.Values)
		{
			if (l != null && l.whole != null)
			{
				Kill(l.whole);
			}
		}
		kept.Clear();
	}

	public static void Kill(Object o)
	{
		if (o == null)
		{
			return;
		}
		if (Application.isPlaying)
		{
			Object.Destroy(o);
		}
		else
		{
			Object.DestroyImmediate(o);
		}
	}

	// Whether a material is skin (not the flesh, and not eyes, flesh or bone).
	private static bool Furry(Material m, Material flesh)
	{
		if (m == null)
		{
			return true;
		}
		if (m == flesh)
		{
			return false;
		}
		string name = m.name;
		return !name.Contains("Eye") && !name.Contains("Flesh") && !name.Contains("Bone");
	}

	// The layout for a mesh at a scale (one per mesh shape, kept; worked out on a thread the first time).
	public static Layout Of(Mesh mesh, Material[] looks, float scale, Material flesh)
	{
		Source s;
		if (mesh == null || !mesh.isReadable || mesh.vertexCount == 0)
		{
			return null;
		}
		Bounds b = mesh.bounds;
		mesh.GetVertices(points);
		int h = 17;
		unchecked
		{
			foreach (Vector3 p in points)
			{
				h = h * 31 + Mathf.RoundToInt(p.x * 5000f) + Mathf.RoundToInt(p.y * 5000f) * 7 + Mathf.RoundToInt(p.z * 5000f) * 13;
			}
		}
		// the build's own literals: "|" between the parts, "F4" and "F2" for the numbers
		const string sep = "|";
		string key = string.Concat(new string[]
		{
			mesh.name, sep, h.ToString(), sep, mesh.vertexCount.ToString(), sep, mesh.subMeshCount.ToString(), sep,
			b.center.ToString("F4"), b.size.ToString("F4"), sep, scale.ToString("F2")
		});
		if (kept.TryGetValue(key, out Layout l) && (l.coming != null || l.whole != null))
		{
			l.asked = Time.realtimeSinceStartup;
			return l;
		}
		Trim();
		s = new Source();
		s.name = mesh.name;
		s.at = mesh.vertices;
		s.faces = mesh.normals;
		s.photo = mesh.uv;
		s.bounds = b;
		s.scale = scale;
		s.tris = new int[mesh.subMeshCount][];
		s.skin = new bool[mesh.subMeshCount];
		s.weights = mesh.bindposeCount > 0 ? mesh.boneWeights : new BoneWeight[0];
		s.binds = mesh.bindposes;
		if (mesh.HasVertexAttribute(VertexAttribute.Tangent))
		{
			s.tangents = mesh.tangents;
		}
		if (mesh.HasVertexAttribute(VertexAttribute.Color))
		{
			s.colours = mesh.colors32;
		}
		for (int c = 1; c < 8; c++)
		{
			if (mesh.HasVertexAttribute(VertexAttribute.TexCoord0 + c))
			{
				s.more[c] = new List<Vector4>();
				mesh.GetUVs(c, s.more[c]);
			}
		}
		for (int i = 0; i < s.tris.Length; i++)
		{
			s.tris[i] = mesh.GetTriangles(i);
			s.skin[i] = Furry(i < looks.Length ? looks[i] : null, flesh);
			if (i >= looks.Length)
			{
				s.skin[i] = false;
			}
		}
		if (s.faces.Length != s.at.Length)
		{
			s.faces = new Vector3[s.at.Length];
		}
		if (s.photo.Length != s.at.Length)
		{
			s.photo = new Vector2[s.at.Length];
		}
		l = new Layout
		{
			source = s,
			weights = s.weights,
			subs = s.tris.Length,
			binds = s.binds,
			asked = Time.realtimeSinceStartup
		};
		l.coming = Application.isPlaying ? GillaThreads.Run(() => Split(s)) : Task.FromResult(Split(s));
		kept[key] = l;
		return l;
	}

	public static void Warm(Renderer r, Material flesh)
	{
		Mesh mesh = MeshOf(r);
		if (mesh != null)
		{
			Of(mesh, r.sharedMaterials, ScaleOf(r, mesh), flesh);
		}
	}

	// Makes the whole mesh of one layout whose pieces are worked out (one a call).
	public static void Build()
	{
		foreach (Layout l in kept.Values)
		{
			if (l.whole == null && l.coming != null && l.coming.IsCompleted)
			{
				_ = l.Ready;
				break;
			}
		}
	}

	// Keeps no more than 11 layouts, dropping the longest unasked one nothing uses.
	private static void Trim()
	{
		while (kept.Count > 11)
		{
			string oldest = null;
			float when = float.MaxValue;
			foreach (KeyValuePair<string, Layout> kv in kept)
			{
				if (kv.Value.users > 0 || kv.Value.coming != null)
				{
					continue;
				}
				if (kv.Value.asked < when)
				{
					when = kv.Value.asked;
					oldest = kv.Key;
				}
			}
			if (oldest == null)
			{
				return;
			}
			Kill(kept[oldest].whole);
			kept.Remove(oldest);
		}
	}

	private static Piece[] Split(Source s)
	{
		Vector3[] all = new Vector3[s.at.Length];
		for (int i = 0; i < all.Length; i++)
		{
			all[i] = s.at[i] * s.scale;
		}
		List<(int a, int b, int c, int sub)> skin = new List<(int a, int b, int c, int sub)>();
		List<(int a, int b, int c, int sub)> rest = new List<(int a, int b, int c, int sub)>();
		float area = 0f;
		for (int sub = 0; sub < s.tris.Length; sub++)
		{
			int[] t = s.tris[sub];
			for (int i = 2; i < t.Length; i += 3)
			{
				int a = t[i - 2];
				int b = t[i - 1];
				int c = t[i];
				float half = Vector3.Cross(all[b] - all[a], all[c] - all[a]).magnitude * 0.5f;
				if (half <= 0f)
				{
					continue;
				}
				if (s.skin[sub])
				{
					skin.Add((a, b, c, sub));
					area += half;
				}
				else
				{
					rest.Add((a, b, c, sub));
				}
			}
		}
		int many = Mathf.Clamp(Mathf.RoundToInt(area / 0.055f), 1, 31);
		List<GillaShatter.Chunk> chunks = skin.Count > 0 ? GillaShatter.Pieces(all, s.faces, s.photo, skin, many, 0.97f, 4177) : new List<GillaShatter.Chunk>();
		if (chunks.Count > 64)
		{
			chunks.RemoveRange(64, chunks.Count - 64);
		}

		// skin faces no chunk took, and the faces that aren't skin, go to the chunk they're nearest
		HashSet<(int, int, int)> have = new HashSet<(int, int, int)>();
		foreach (GillaShatter.Chunk c in chunks)
		{
			foreach ((int sub, int[] tris) in c.subs)
			{
				for (int i = 2; i < tris.Length; i += 3)
				{
					have.Add(Key(c.from[tris[i - 2]], c.from[tris[i - 1]], c.from[tris[i]]));
				}
			}
		}
		foreach ((int a, int b, int c, int sub) f in skin)
		{
			if (!have.Contains(Key(f.a, f.b, f.c)))
			{
				rest.Add(f);
			}
		}
		int n = Math.Max(chunks.Count, 1);
		List<(int a, int b, int c, int sub)>[] extra = new List<(int a, int b, int c, int sub)>[n];
		for (int i = 0; i < n; i++)
		{
			extra[i] = new List<(int a, int b, int c, int sub)>();
		}
		foreach ((int a, int b, int c, int sub) f in rest)
		{
			Vector3 mid = (all[f.a] + all[f.b] + all[f.c]) / 3f;
			int best = 0;
			float bestD = float.MaxValue;
			for (int i = 0; i < chunks.Count; i++)
			{
				GillaShatter.Chunk c = chunks[i];
				Vector3 local = mid - c.centre;
				for (int k = 0; k < c.verts.Length; k += 5)
				{
					float d = (c.verts[k] - local).sqrMagnitude;
					if (d < bestD)
					{
						bestD = d;
						best = i;
					}
				}
			}
			extra[best].Add(f);
		}

		Fur fur = new Fur(all, s.faces, skin);
		Piece[] pieces = new Piece[n];
		for (int i = 0; i < n; i++)
		{
			GillaShatter.Chunk c = i < chunks.Count ? chunks[i] : null;
			Piece p = new Piece();
			List<Vector3> at = new List<Vector3>();
			List<Vector3> faces = new List<Vector3>();
			List<Vector2> photo = new List<Vector2>();
			List<int> from = new List<int>();
			if (c != null)
			{
				Torn t = Tear(c, fur);
				foreach (Vector3 v in t.at)
				{
					at.Add((v + c.centre) / s.scale);
				}
				faces.AddRange(t.face);
				photo.AddRange(t.photo);
				from.AddRange(t.from);
				p.meat = t.meat;
				p.skin.AddRange(t.skin);
			}
			else
			{
				p.meat = new int[0];
			}
			if (extra[i].Count > 0)
			{
				Dictionary<int, int> map = new Dictionary<int, int>();
				Dictionary<int, List<int>> bySub = new Dictionary<int, List<int>>();
				foreach ((int a, int b, int c, int sub) f in extra[i])
				{
					if (!bySub.TryGetValue(f.sub, out List<int> list))
					{
						list = new List<int>();
						bySub.Add(f.sub, list);
					}
					list.Add(Corner(f.a));
					list.Add(Corner(f.b));
					list.Add(Corner(f.c));
				}
				foreach (KeyValuePair<int, List<int>> kv in bySub)
				{
					int idx = p.skin.FindIndex(x => x.sub == kv.Key);
					if (idx >= 0)
					{
						kv.Value.InsertRange(0, p.skin[idx].tris);
						p.skin[idx] = (kv.Key, kv.Value.ToArray());
					}
					else
					{
						p.skin.Add((kv.Key, kv.Value.ToArray()));
					}
				}

				int Corner(int v)
				{
					if (map.TryGetValue(v, out int r))
					{
						return r;
					}
					r = at.Count;
					map.Add(v, r);
					at.Add(s.at[v]);
					faces.Add(s.faces[v]);
					photo.Add(s.photo[v]);
					from.Add(v);
					return r;
				}
			}
			p.skin.Sort((x, y) => x.sub.CompareTo(y.sub));
			p.at = at.ToArray();
			p.faces = faces.ToArray();
			p.photo = photo.ToArray();
			p.from = from.ToArray();
			Vector3 middle = Vector3.zero;
			foreach (Vector3 v in p.at)
			{
				middle += v;
			}
			p.middle = middle / Math.Max(p.at.Length, 1);
			p.feel = Spread(p);
			p.bone = Mostly(p, s.weights);
			pieces[i] = p;
		}
		return pieces;
	}

	private static (int, int, int) Key(int a, int b, int c)
	{
		int lo = Math.Min(a, Math.Min(b, c));
		int hi = Math.Max(a, Math.Max(b, c));
		return (lo, a + b + c - lo - hi, hi);
	}

	// A few of a piece's points spread over it (the farthest from its middle, then each farthest from those
	// so far, six in all), then its middle.
	private static Vector3[] Spread(Piece p)
	{
		if (p.at.Length == 0)
		{
			return new Vector3[1];
		}
		Vector3 far = p.at[0];
		float farD = (far - p.middle).sqrMagnitude;
		foreach (Vector3 v in p.at)
		{
			float d = (v - p.middle).sqrMagnitude;
			if (d > farD)
			{
				farD = d;
				far = v;
			}
		}
		List<Vector3> list = new List<Vector3> { far };
		while (list.Count <= 5 && list.Count < p.at.Length)
		{
			Vector3 pick = Vector3.zero;
			float best = 0f;
			foreach (Vector3 v in p.at)
			{
				float near = float.MaxValue;
				foreach (Vector3 q in list)
				{
					near = Mathf.Min(near, (v - q).sqrMagnitude);
				}
				if (near > best)
				{
					best = near;
					pick = v;
				}
			}
			if (best <= 0f)
			{
				break;
			}
			list.Add(pick);
		}
		list.Add(p.middle);
		return list.ToArray();
	}

	// The bone most of a piece is weighted to (by its first two weights), or -1 if the mesh has none.
	private static int Mostly(Piece p, BoneWeight[] weights)
	{
		if (weights.Length == 0)
		{
			return -1;
		}
		Dictionary<int, float> sum = new Dictionary<int, float>();
		foreach (int i in p.from)
		{
			BoneWeight w = weights[i];
			sum.TryGetValue(w.boneIndex0, out float a);
			sum[w.boneIndex0] = a + w.weight0;
			sum.TryGetValue(w.boneIndex1, out float b);
			sum[w.boneIndex1] = b + w.weight1;
		}
		int most = -1;
		float best = 0f;
		foreach (KeyValuePair<int, float> kv in sum)
		{
			if (kv.Value > best || (kv.Value == best && kv.Key < most))
			{
				best = kv.Value;
				most = kv.Key;
			}
		}
		return most;
	}

	// The whole mesh: every piece's vertices one after another, and per submesh every piece's triangles one
	// after another (start/count say where each piece's are, first where its vertices start).
	private static void Put(Layout l)
	{
		Source s = l.source;
		l.source = null;
		int verts = 0;
		int idx = 0;
		foreach (Piece p in l.pieces)
		{
			verts += p.at.Length;
			idx += p.meat.Length;
			foreach ((int sub, int[] tris) in p.skin)
			{
				idx += tris.Length;
			}
		}
		Vector3[] at = new Vector3[verts];
		Vector3[] faces = new Vector3[verts];
		Vector2[] photo = new Vector2[verts];
		int[] from = new int[verts];
		int[] first = new int[l.pieces.Length];
		int o = 0;
		for (int i = 0; i < l.pieces.Length; i++)
		{
			Piece p = l.pieces[i];
			first[i] = o;
			p.at.CopyTo(at, o);
			p.faces.CopyTo(faces, o);
			p.photo.CopyTo(photo, o);
			p.from.CopyTo(from, o);
			o += p.at.Length;
		}
		l.first = first;
		Mesh mesh = new Mesh
		{
			name = s.name,
			hideFlags = HideFlags.DontUnloadUnusedAsset
		};
		mesh.SetVertices(at);
		mesh.SetNormals(faces);
		mesh.SetUVs(0, photo);
		if (s.tangents != null && s.tangents.Length == s.at.Length)
		{
			mesh.SetTangents(Pick(s.tangents, from));
		}
		if (s.colours != null && s.colours.Length == s.at.Length)
		{
			mesh.SetColors(Pick(s.colours, from));
		}
		for (int c = 1; c < 8; c++)
		{
			if (s.more[c] != null && s.more[c].Count == s.at.Length)
			{
				List<Vector4> list = new List<Vector4>(verts);
				for (int k = 0; k < verts; k++)
				{
					list.Add(s.more[c][from[k]]);
				}
				mesh.SetUVs(c, list);
			}
			else if (c == 3)
			{
				mesh.SetUVs(3, Pick(s.at, from));
			}
			else if (c == 2)
			{
				mesh.SetUVs(2, Pick(s.faces, from));
			}
		}
		if (s.weights != null && s.weights.Length == s.at.Length && s.binds != null && s.binds.Length > 0)
		{
			mesh.boneWeights = Pick(s.weights, from);
			mesh.bindposes = s.binds;
		}
		int n = l.pieces.Length;
		int subs = l.subs + 1;
		l.start = new int[subs * n];
		l.count = new int[subs * n];
		int[] all = new int[idx];
		SubMeshDescriptor[] d = new SubMeshDescriptor[subs];
		int w = 0;
		for (int k = 0; k <= l.subs; k++)
		{
			int begin = w;
			for (int i = 0; i < n; i++)
			{
				Piece p = l.pieces[i];
				int[] tris = null;
				if (k == l.subs)
				{
					tris = p.meat;
				}
				else
				{
					foreach ((int sub, int[] t) in p.skin)
					{
						if (sub == k)
						{
							tris = t;
						}
					}
				}
				l.start[subs * i + k] = w;
				l.count[subs * i + k] = tris != null ? tris.Length : 0;
				if (tris == null)
				{
					continue;
				}
				foreach (int tri in tris)
				{
					all[w++] = tri + first[i];
				}
			}
			d[k] = new SubMeshDescriptor(begin, w - begin)
			{
				bounds = s.bounds,
				firstVertex = 0,
				vertexCount = verts
			};
		}
		mesh.SetIndexBufferParams(idx, IndexFormat.UInt32);
		mesh.SetIndexBufferData(all, 0, 0, idx, (MeshUpdateFlags)9);
		mesh.subMeshCount = subs;
		for (int k = 0; k < subs; k++)
		{
			mesh.SetSubMesh(k, d[k], (MeshUpdateFlags)9);
		}
		mesh.bounds = s.bounds;
		l.whole = mesh;
	}

	private static T[] Pick<T>(T[] all, int[] from)
	{
		T[] r = new T[from.Length];
		for (int i = 0; i < from.Length; i++)
		{
			r[i] = all[from[i]];
		}
		return r;
	}

	internal static bool Lost(bool[] dead, int b)
	{
		return b >= 0 && b < dead.Length && dead[b];
	}

	internal static Matrix4x4[] Poses(Transform[] bones, Matrix4x4[] binds)
	{
		Matrix4x4[] r = new Matrix4x4[bones.Length];
		for (int i = 0; i < bones.Length; i++)
		{
			r[i] = bones[i] != null && i < binds.Length ? bones[i].localToWorldMatrix * binds[i] : Matrix4x4.identity;
		}
		return r;
	}

	// How many bones a vertex may follow on this renderer.
	internal static int Reach(SkinnedMeshRenderer r)
	{
		int q = (int)r.quality;
		if (q == 1 || q == 2 || q == 4)
		{
			return q;
		}
		int w = (int)QualitySettings.skinWeights;
		return w == 1 ? 1 : (w == 2 ? 2 : 4);
	}

	// A vertex's skinning matrix from its strongest `most` bones.
	private static Matrix4x4 Mix(Matrix4x4[] poses, int[] bone, float[] share, int most)
	{
		Matrix4x4 m = Matrix4x4.zero;
		float total = 0f;
		for (int k = 0; k < 4; k++)
		{
			float w = share[k];
			if (w <= 0f)
			{
				continue;
			}
			int b = bone[k];
			if (b < 0 || b >= poses.Length)
			{
				continue;
			}
			int rank = 0;
			for (int j = 0; j < 4; j++)
			{
				if (share[j] > w || (j < k && share[j] == w))
				{
					rank++;
				}
			}
			if (rank >= most)
			{
				continue;
			}
			for (int e = 0; e < 16; e++)
			{
				m[e] += w * poses[b][e];
			}
			total += w;
		}
		if (total <= 0f)
		{
			return Matrix4x4.identity;
		}
		for (int e = 0; e < 16; e++)
		{
			m[e] /= total;
		}
		return m;
	}

	// Moves the weight a range of vertices had on dead bones onto their strongest bone that stays (or spare),
	// keeping each where it is now. Whether any moved.
	internal static bool Shift(Matrix4x4[] poses, bool[] dead, Vector3[] at, Vector3[] faces, BoneWeight[] weights, int from, int count, int spare, int most)
	{
		int[] bone = new int[4];
		float[] share = new float[4];
		bool moved = false;
		for (int v = from; v < from + count && v < weights.Length; v++)
		{
			BoneWeight bw = weights[v];
			bone[0] = bw.boneIndex0;
			bone[1] = bw.boneIndex1;
			bone[2] = bw.boneIndex2;
			bone[3] = bw.boneIndex3;
			share[0] = bw.weight0;
			share[1] = bw.weight1;
			share[2] = bw.weight2;
			share[3] = bw.weight3;
			float gone = 0f;
			float best = 0f;
			int keep = -1;
			for (int k = 0; k < 4; k++)
			{
				if (share[k] <= 0f)
				{
					continue;
				}
				if (Lost(dead, bone[k]))
				{
					gone += share[k];
				}
				else if (share[k] > best)
				{
					best = share[k];
					keep = k;
				}
			}
			if (gone <= 0f)
			{
				continue;
			}
			if (keep < 0 && (spare < 0 || spare >= poses.Length || (spare < dead.Length && dead[spare])))
			{
				continue;
			}
			Matrix4x4 before = Mix(poses, bone, share, most);
			Vector3 n = faces != null ? before.MultiplyVector(faces[v]) : Vector3.zero;
			Vector3 world = before.MultiplyPoint3x4(at[v]);
			for (int k = 0; k < 4; k++)
			{
				if (share[k] > 0f && Lost(dead, bone[k]))
				{
					share[k] = 0f;
				}
			}
			if (keep >= 0)
			{
				share[keep] += gone;
			}
			else
			{
				bone[0] = spare;
				share[0] = 1f;
			}
			float sum = share[0] + share[1] + share[2] + share[3];
			for (int k = 0; k < 4; k++)
			{
				share[k] /= sum;
				if (share[k] <= 0f)
				{
					bone[k] = bone[0];
				}
			}
			for (int k = 1; k < 4; k++)
			{
				for (int j = k; j > 0 && share[j] > share[j - 1]; j--)
				{
					float ts = share[j];
					share[j] = share[j - 1];
					share[j - 1] = ts;
					int tb = bone[j];
					bone[j] = bone[j - 1];
					bone[j - 1] = tb;
				}
			}
			Matrix4x4 after = Mix(poses, bone, share, most);
			Matrix4x4 inv = after.inverse;
			at[v] = inv.MultiplyPoint3x4(world);
			if (faces != null && n.sqrMagnitude > 1e-12f)
			{
				faces[v] = inv.MultiplyVector(n).normalized;
			}
			weights[v] = new BoneWeight
			{
				boneIndex0 = bone[0],
				boneIndex1 = bone[1],
				boneIndex2 = bone[2],
				boneIndex3 = bone[3],
				weight0 = share[0],
				weight1 = share[1],
				weight2 = share[2],
				weight3 = share[3]
			};
			moved = true;
		}
		return moved;
	}

	public static Mesh MeshOf(Renderer r)
	{
		if (r is SkinnedMeshRenderer smr)
		{
			return smr.sharedMesh;
		}
		if (r.TryGetComponent(out MeshFilter f))
		{
			return f.sharedMesh;
		}
		return null;
	}

	// The scale a renderer's mesh is drawn at (its spine's or upper arms' bind scale, else its transform's),
	// to a tenth.
	private static float ScaleOf(Renderer r, Mesh mesh)
	{
		if (r is SkinnedMeshRenderer smr && mesh != null && mesh.bindposeCount > 0)
		{
			Transform[] bones = smr.bones;
			Matrix4x4[] binds = mesh.bindposes;
			float most = 0f;
			for (int i = 0; i < bones.Length && i < binds.Length; i++)
			{
				Transform bone = bones[i];
				if (bone == null)
				{
					continue;
				}
				string name = bone.name;
				if (name == "spine" || name.StartsWith("upperarm"))
				{
					Vector3 sc = (bone.localToWorldMatrix * binds[i]).lossyScale;
					most = Mathf.Max(most, Mathf.Min(Mathf.Abs(sc.x), Mathf.Min(Mathf.Abs(sc.y), Mathf.Abs(sc.z))));
				}
			}
			if (most > 0.01f)
			{
				return Mathf.Round(most * 10f) / 10f;
			}
		}
		Vector3 ls = r.transform.lossyScale;
		return Mathf.Max(Mathf.Round(Mathf.Max(Mathf.Abs(ls.x), Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z))) * 10f) / 10f, 0.01f);
	}
}
