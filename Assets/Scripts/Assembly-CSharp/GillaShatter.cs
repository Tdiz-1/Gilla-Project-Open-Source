// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's GillaShatter, rebuilt from the decompiled build (its ISIL, method by method): a part
// blown to bits (a blast, a crush) breaks into shards of itself, not into lumps. Its skin is baked where it
// is (Read, on the main thread), cut into `many` pieces along jagged seams (Split: a seeded, wobbly Voronoi
// of its triangles, every piece one connected patch), and each piece is made a solid shard: its patch of
// skin outside, the same patch pushed in towards the part's middle (`inward`) as its raw inside, and walls
// of meat round its open edges (the flesh material). The cutting runs on a worker thread (the baked part is
// drawn whole till then: DrawWhole); the shards are made when it's done (Pump, each frame: ShatterPump),
// thrown away from `from` with `push`, tumbling, and thud (thuds) as they land and go after a while
// (TornPiece). Seeded, so every headset throws the same.
//   outside: the materials the skin draws with (by submesh; only skin ones are shattered: IsSkin);
//   notWith: colliders the shards don't hit (their body's, yours) when they're near;
//   blood:   the blood (particles) that sprays from them;
//   patchAt, patchRadius: only the skin within that of there breaks (a radius of 0 or less: all of it);
//   fur:     called with each shard material made (the crush paints its wounds on them);
//   wasAt, wasFacing: the part's rest pose (its body-space points and normals), carried onto the shards.
// A shard set keeps its own copies of what it's drawn with (GillaShardSet), the fur too (an ape's fur
// texture goes when the ape does), till the last shard of the set is gone.
// Pieces cuts a mesh's skin the same way for GillaShreds. Practice makes a part's shards at once, still,
// under a transform (the warm-up draws them once so the first real shatter doesn't hitch).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

public static class GillaShatter
{
	// A shatter on its way: the part as read, then the cutting, then what it's made with.
	private sealed class Job
	{
		public Vector3[] P;

		public Vector3[] N;

		public Vector3[] body;

		public Vector3[] bodyFaces;

		public Vector2[] uv;

		public List<(int a, int b, int c, int sub)> all;

		public Vector3 from;

		public Vector3 push;

		public Vector3 patchAt;

		public float patchRadius;

		public float inward;

		public Vector3? middle;

		public int many;

		public int seed;

		public string name;

		public Material[] outside;

		public Material flesh;

		public AudioClip[] thuds;

		public List<Collider> notWith;

		public Task<List<Chunk>> made;

		public GillaShardSet set;

		public Material[] mine;

		public GameObject whole;

		public Mesh shape;
	}

	// One cut piece: its mesh (round its centre), how it's thrown, and where its points came from.
	internal sealed class Chunk
	{
		public Vector3 centre;

		public Vector3 velocity;

		public Vector3 spin;

		public Vector3 low;

		public Vector3 high;

		public int[] from;

		public Vector3[] verts;

		public Vector3[] norms;

		public Vector3[] body;

		public Vector3[] bodyFaces;

		public Vector2[] uvs;

		public List<(int sub, int[] tris)> subs;

		public int[] meat;

		public float size;

		public float life;
	}

	// What a cut works in (kept between cuts, one per thread at a time).
	private sealed class Scratch
	{
		public int[] weld = new int[0];

		public int[] of = new int[0];

		public int[] parent = new int[0];

		public Vector3[] faces = new Vector3[0];

		public Vector3[] backs = new Vector3[0];

		public Vector3[] slabs = new Vector3[0];

		public bool[] backDone = new bool[0];

		public bool[] slabDone = new bool[0];

		public float[] near = new float[0];

		public readonly Dictionary<Vector3Int, int> keys = new Dictionary<Vector3Int, int>();

		public readonly List<(int a, int b, int c, int sub)> tris = new List<(int a, int b, int c, int sub)>();

		public readonly List<Vector3> mids = new List<Vector3>();

		public readonly List<Vector3> seeds = new List<Vector3>();

		public readonly Dictionary<long, int> byEdge = new Dictionary<long, int>();

		public readonly Dictionary<long, int> used = new Dictionary<long, int>();

		public readonly Dictionary<int, List<int>> groups = new Dictionary<int, List<int>>();

		public readonly Stack<List<int>> spare = new Stack<List<int>>();

		public readonly List<List<int>> pieces = new List<List<int>>();

		public readonly List<Vector3> verts = new List<Vector3>();

		public readonly List<Vector3> norms = new List<Vector3>();

		public readonly List<Vector2> uvs = new List<Vector2>();

		public readonly List<int> meat = new List<int>();

		public readonly List<int> froms = new List<int>();

		public readonly Dictionary<int, int> outer = new Dictionary<int, int>();

		public readonly Dictionary<int, int> inner = new Dictionary<int, int>();

		public readonly List<(int sub, List<int> tris)> bySub = new List<(int sub, List<int> tris)>();

		// Ready for n points and t triangles.
		public void Ready(int n, int t)
		{
			if (weld.Length < n)
			{
				weld = new int[n];
				faces = new Vector3[n];
				backs = new Vector3[n];
				slabs = new Vector3[n];
				backDone = new bool[n];
				slabDone = new bool[n];
			}
			else
			{
				Array.Clear(faces, 0, n);
				Array.Clear(backDone, 0, n);
				Array.Clear(slabDone, 0, n);
			}
			if (of.Length < t)
			{
				of = new int[t];
				parent = new int[t];
				near = new float[t];
			}
			keys.Clear();
			tris.Clear();
			mids.Clear();
			seeds.Clear();
			byEdge.Clear();
			foreach (List<int> l in groups.Values)
			{
				Give(l);
			}
			groups.Clear();
			pieces.Clear();
		}

		public List<int> Take()
		{
			if (spare.Count > 0)
			{
				return spare.Pop();
			}
			return new List<int>();
		}

		public void Give(List<int> l)
		{
			l.Clear();
			spare.Push(l);
		}
	}

	private static readonly List<GameObject> about = new List<GameObject>();

	private static float lastSpray = -10f;

	private static readonly List<Job> coming = new List<Job>();

	private static readonly ProfilerMarker ShatterMark = new ProfilerMarker("Gilla.Shatter");

	private static readonly ProfilerMarker MakeMark = new ProfilerMarker("Gilla.Shatter.Make");

	public static double BakeMs;

	public static double SplitMs;

	public static double BuildMs;

	public static double SprayMs;

	public static int IgnoredPairs;

	private static Mesh bakeInto;

	private static readonly Stack<Mesh> bakes = new Stack<Mesh>();

	private static readonly List<Vector3> readAt = new List<Vector3>();

	private static readonly List<Vector3> readFaces = new List<Vector3>();

	private static readonly List<Vector3> readBody = new List<Vector3>();

	private static readonly List<Vector3> readBodyFaces = new List<Vector3>();

	private static readonly List<Vector2> readPhoto = new List<Vector2>();

	private static readonly List<int> readCorners = new List<int>();

	private static readonly Dictionary<int, Stack<Vector3[]>> v3Spare = new Dictionary<int, Stack<Vector3[]>>();

	private static readonly Dictionary<int, Stack<Vector2[]>> v2Spare = new Dictionary<int, Stack<Vector2[]>>();

	private static readonly Stack<List<(int a, int b, int c, int sub)>> allSpare = new Stack<List<(int a, int b, int c, int sub)>>();

	private static MaterialPropertyBlock looks;

	private static int mirrorOnly = -1;

	// A fur texture shards are drawn with: their own copy, and how many sets draw with it.
	private static readonly Dictionary<Texture2D, (Texture2D copy, int sets)> furs = new Dictionary<Texture2D, (Texture2D copy, int sets)>();

	private static readonly ConcurrentBag<Scratch> scratches = new ConcurrentBag<Scratch>();

	// The shards lying about now (oldest first).
	public static IReadOnlyList<GameObject> About => about;

	// How many shards the last shatter made.
	public static int LastMade { get; private set; }

	// A shatter's still being cut.
	public static bool Pending => coming.Count > 0;

	// The parts still being cut, drawn whole meanwhile.
	public static IEnumerable<GameObject> Waiting
	{
		get
		{
			foreach (Job job in coming)
			{
				if (job != null && job.whole != null)
				{
					yield return job.whole;
				}
			}
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Fresh()
	{
		about.Clear();
		coming.Clear();
		furs.Clear();
		LastMade = 0;
		lastSpray = -10f;
	}

	// A shard's gone (GillaShard).
	internal static void Forget(GameObject chunk)
	{
		about.Remove(chunk);
	}

	public static void Part(SkinnedMeshRenderer skin, Material[] outside, Vector3 from, Vector3 push, int many, float inward, int seed, AudioClip[] thuds, List<Collider> notWith, Material blood, Vector3 patchAt = default, float patchRadius = 0f, Action<Material> fur = null, List<Vector3> wasAt = null, List<Vector3> wasFacing = null)
	{
		using (ShatterMark.Auto())
		{
			if (Application.isPlaying)
			{
				GillaWounds.HeavyFrame = Time.frameCount;
			}
			Stopwatch sw = Stopwatch.StartNew();
			Job job = Read(skin, outside, from, push, many, inward, seed, thuds, notWith, patchAt, patchRadius);
			if (job == null)
			{
				return;
			}
			job.set = new GameObject("Shattered_" + job.name).AddComponent<GillaShardSet>();
			job.mine = Copies(job, job.set);
			if (fur != null)
			{
				for (int i = 0; i < job.mine.Length; i++)
				{
					if (job.mine[i] != null)
					{
						fur(job.mine[i]);
					}
				}
			}
			if (wasAt != null && job.body != null && wasAt.Count == job.P.Length && wasFacing.Count == job.P.Length)
			{
				wasAt.CopyTo(job.body);
				wasFacing.CopyTo(job.bodyFaces);
				bakeInto.SetUVs(3, wasAt);
				bakeInto.SetUVs(2, wasFacing);
			}
			BakeMs += sw.Elapsed.TotalMilliseconds;
			sw.Restart();
			GillaGoreAssets gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
			float t = Time.unscaledTime;
			float k = t - lastSpray < 0.6f ? 0.55f : 1f;
			lastSpray = t;
			Vector3 dir = push.sqrMagnitude > 1e-6f ? push.normalized : Vector3.up;
			if (blood != null)
			{
				Blood.Burst(from, (dir + Vector3.up * 0.3f).normalized, blood, (patchRadius > 0f ? 1.1f : 1.4f) * k);
			}
			if (gore != null && gore.chunk != null)
			{
				if (gore.chunkMaterial != null)
				{
					GillaWounds.Chunks(from, dir, gore.chunk, gore.chunkMaterial, (int)Math.Round(34f * k), 0.012f, 0.05f, 1.9f, 80f);
				}
				if (gore.chipMaterial != null)
				{
					GillaWounds.Chunks(from, dir, gore.chunk, gore.chipMaterial, (int)Math.Round(16f * k), 0.006f, 0.022f, 2.3f, 85f);
				}
			}
			GillaSplatter.Around(from, (0.2f * k + 0.8f) * (patchRadius > 0f ? 1.4f : 1.7f), null);
			SprayMs += sw.Elapsed.TotalMilliseconds;
			if (job.P.Length == 0 || job.all.Count == 0)
			{
				GiveBack(job);
				UnityEngine.Object.Destroy(job.set.gameObject);
				return;
			}
			GillaSplatter.CarryOver(skin, job.mine[0], job.set.gameObject);
			SqueezeEdgeToo(skin, job.mine[0]);
			if (Application.isPlaying)
			{
				try
				{
					job.made = GillaThreads.Run(() => Split(job));
					coming.Add(job);
					ShatterPump.Ensure();
					DrawWhole(job, skin);
					return;
				}
				catch (Exception e)
				{
					Debug.LogWarning("[GillaShatter] no thread for a burst, so it's worked out here: " + e.Message);
				}
			}
			Make(job, Split(job));
		}
	}

	// RECOVERY: kept for project callers (not in build) — the project's Dismemberment.Shards and
	// GillaCorpse.Hook pass a Collider[] and no fur/wasAt/wasFacing; this hands them on to the build's Part.
	public static void Part(SkinnedMeshRenderer skin, Material[] outside, Vector3 from, Vector3 push, int many, float inward, int seed, AudioClip[] thuds, Collider[] notWith, Material blood, Vector3 patchAt, float patchRadius)
	{
		Part(skin, outside, from, push, many, inward, seed, thuds, notWith != null ? new List<Collider>(notWith) : null, blood, patchAt, patchRadius);
	}

	// Stand-in: the build calls GillaSqueeze.EdgeToo(skin, fur) here (a squeezed part's edge carried onto the
	// shards' fur); the project has no GillaSqueeze class, so nothing is carried.
	private static void SqueezeEdgeToo(SkinnedMeshRenderer skin, Material fur)
	{
	}

	// The part baked where it is, in the world, and its skin triangles. Null when it can't be shattered.
	private static Job Read(SkinnedMeshRenderer skin, Material[] outside, Vector3 from, Vector3 push, int many, float inward, int seed, AudioClip[] thuds, List<Collider> notWith, Vector3 patchAt, float patchRadius)
	{
		if (skin == null || skin.sharedMesh == null)
		{
			return null;
		}
		if (outside == null || many < 1)
		{
			return null;
		}
		GillaGoreAssets gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
		Material flesh = gore != null && gore.chunkMaterial != null ? gore.chunkMaterial : Dismemberment.Flesh;
		if (flesh == null)
		{
			return null;
		}
		while (bakeInto == null && bakes.Count > 0)
		{
			bakeInto = bakes.Pop();
		}
		if (bakeInto == null)
		{
			bakeInto = new Mesh
			{
				name = "GillaShatterBake",
				hideFlags = HideFlags.DontUnloadUnusedAsset
			};
		}
		skin.BakeMesh(bakeInto, false);
		Matrix4x4 m = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
		bakeInto.GetVertices(readAt);
		bakeInto.GetNormals(readFaces);
		bakeInto.GetUVs(0, readPhoto);
		bakeInto.GetUVs(2, readBodyFaces);
		bakeInto.GetUVs(3, readBody);
		int n = readAt.Count;
		Vector3[] P = Rent(v3Spare, n);
		Vector3[] N = Rent(v3Spare, n);
		Vector2[] uv = Rent(v2Spare, n);
		bool hasBody = n > 0 && readBody.Count == n && readBodyFaces.Count == n;
		Vector3[] body = hasBody ? Rent(v3Spare, n) : null;
		Vector3[] bodyFaces = hasBody ? Rent(v3Spare, n) : null;
		for (int i = 0; i < n; i++)
		{
			P[i] = m.MultiplyPoint3x4(readAt[i]);
			N[i] = i < readFaces.Count && readFaces[i].sqrMagnitude > 1e-12f ? m.MultiplyVector(readFaces[i]).normalized : Vector3.up;
			uv[i] = i < readPhoto.Count ? readPhoto[i] : Vector2.zero;
		}
		if (hasBody)
		{
			readBody.CopyTo(body);
			readBodyFaces.CopyTo(bodyFaces);
		}
		List<(int a, int b, int c, int sub)> all;
		lock (allSpare)
		{
			all = allSpare.Count > 0 ? allSpare.Pop() : new List<(int a, int b, int c, int sub)>();
		}
		Job job = new Job
		{
			P = P,
			N = N,
			body = body,
			bodyFaces = bodyFaces,
			uv = uv,
			all = all,
			from = from,
			push = push,
			patchAt = patchAt,
			patchRadius = patchRadius,
			inward = inward,
			many = many,
			seed = seed,
			name = skin.name,
			outside = outside,
			flesh = flesh,
			thuds = thuds,
			notWith = notWith
		};
		for (int sub = 0; sub < bakeInto.subMeshCount && sub < outside.Length; sub++)
		{
			if (!IsSkin(outside[sub]))
			{
				continue;
			}
			bakeInto.GetTriangles(readCorners, sub);
			for (int k = 2; k < readCorners.Count; k += 3)
			{
				all.Add((readCorners[k - 2], readCorners[k - 1], readCorners[k], sub));
			}
		}
		return job;
	}

	// A material that's skin (not an eye, not the meat, not bone).
	private static bool IsSkin(Material m)
	{
		if (m == null)
		{
			return false;
		}
		string name = m.name;
		if (name.Contains("Eye") || name.Contains("Flesh"))
		{
			return false;
		}
		return !name.Contains("Bone");
	}

	private static T[] Rent<T>(Dictionary<int, Stack<T[]>> spare, int n)
	{
		lock (spare)
		{
			if (spare.TryGetValue(n, out Stack<T[]> s) && s.Count > 0)
			{
				return s.Pop();
			}
		}
		return new T[n];
	}

	private static void Keep<T>(Dictionary<int, Stack<T[]>> spare, T[] a)
	{
		if (a == null)
		{
			return;
		}
		lock (spare)
		{
			if (!spare.TryGetValue(a.Length, out Stack<T[]> s))
			{
				s = new Stack<T[]>();
				spare[a.Length] = s;
			}
			if (s.Count <= 7)
			{
				s.Push(a);
			}
		}
	}

	// A job's arrays back to be used again.
	private static void GiveBack(Job job)
	{
		if (job == null)
		{
			return;
		}
		Keep(v3Spare, job.P);
		Keep(v3Spare, job.N);
		Keep(v3Spare, job.body);
		Keep(v3Spare, job.bodyFaces);
		Keep(v2Spare, job.uv);
		job.P = null;
		job.N = null;
		job.body = null;
		job.bodyFaces = null;
		job.uv = null;
		if (job.all != null)
		{
			job.all.Clear();
			lock (allSpare)
			{
				if (allSpare.Count <= 7)
				{
					allSpare.Push(job.all);
				}
			}
			job.all = null;
		}
	}

	// The part drawn whole, as baked, while it's cut (the skin's hidden by then).
	private static void DrawWhole(Job job, SkinnedMeshRenderer skin)
	{
		if (job.patchRadius > 0f)
		{
			KeepPatch(job, skin);
		}
		job.shape = bakeInto;
		bakeInto = null;
		job.shape.RecalculateBounds();
		if (mirrorOnly < 0)
		{
			mirrorOnly = LayerMask.NameToLayer("MirrorOnly");
		}
		int layer = skin.gameObject.layer == mirrorOnly ? 2 : skin.gameObject.layer;
		GameObject go = new GameObject("Bursting_" + job.name)
		{
			layer = layer
		};
		job.whole = go;
		go.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
		go.AddComponent<MeshFilter>().sharedMesh = job.shape;
		MeshRenderer mr = go.AddComponent<MeshRenderer>();
		Material[] mats = job.mine;
		int n = skin.sharedMaterials.Length;
		if (n < mats.Length)
		{
			Array.Resize(ref mats, n);
		}
		mr.sharedMaterials = mats;
		mr.shadowCastingMode = ShadowCastingMode.Off;
		mr.forceRenderingOff = skin.forceRenderingOff;
		if (skin.HasPropertyBlock())
		{
			if (looks == null)
			{
				looks = new MaterialPropertyBlock();
			}
			skin.GetPropertyBlock(looks);
			if (!looks.isEmpty)
			{
				mr.SetPropertyBlock(looks);
			}
			for (int i = 1; i < n; i++)
			{
				skin.GetPropertyBlock(looks, i);
				if (!looks.isEmpty)
				{
					mr.SetPropertyBlock(looks, i);
				}
			}
		}
	}

	// Only the skin within patchRadius of patchAt is drawn (the rest is still on the body).
	private static void KeepPatch(Job job, SkinnedMeshRenderer skin)
	{
		Vector3 local = Quaternion.Inverse(skin.transform.rotation) * (job.patchAt - skin.transform.position);
		float r2 = job.patchRadius * job.patchRadius;
		for (int sub = 0; sub < bakeInto.subMeshCount; sub++)
		{
			bakeInto.GetTriangles(readCorners, sub);
			int w = 0;
			if (sub < job.outside.Length && IsSkin(job.outside[sub]))
			{
				for (int k = 2; k < readCorners.Count; k += 3)
				{
					int a = readCorners[k - 2];
					int b = readCorners[k - 1];
					int c = readCorners[k];
					Vector3 mid = (readAt[a] + readAt[b] + readAt[c]) / 3f;
					if ((mid - local).sqrMagnitude <= r2)
					{
						readCorners[w] = a;
						readCorners[w + 1] = b;
						readCorners[w + 2] = c;
						w += 3;
					}
				}
			}
			readCorners.RemoveRange(w, readCorners.Count - w);
			bakeInto.SetTriangles(readCorners, sub, false);
		}
	}

	private static void HideWhole(Job job)
	{
		if (job.whole != null)
		{
			job.whole.SetActive(false);
			UnityEngine.Object.Destroy(job.whole);
		}
		if (job.shape != null)
		{
			if (bakes.Count > 3)
			{
				UnityEngine.Object.Destroy(job.shape);
			}
			else
			{
				bakes.Push(job.shape);
			}
		}
		job.whole = null;
		job.shape = null;
	}

	// A part's first two shards made at once, still, under `under` (drawn once so the first shatter doesn't hitch).
	public static List<Renderer> Practice(SkinnedMeshRenderer skin, Material[] outside, Transform under)
	{
		List<Renderer> made = new List<Renderer>();
		Vector3 at = skin != null ? skin.bounds.center + Vector3.forward * skin.bounds.extents.z : Vector3.zero;
		Job job = Read(skin, outside, at, Vector3.forward, 2, 0.5f, 1, null, null, Vector3.zero, 0f);
		if (job == null)
		{
			return made;
		}
		if (job.all.Count == 0)
		{
			GiveBack(job);
			return made;
		}
		List<Chunk> chunks = Split(job);
		if (chunks.Count == 0)
		{
			return made;
		}
		GillaShardSet set = new GameObject("PracticeShards").AddComponent<GillaShardSet>();
		set.transform.SetParent(under, false);
		Material[] mine = Copies(job, set);
		for (int i = 0; i < chunks.Count && i < 2; i++)
		{
			Chunk c = chunks[i];
			GameObject go = new GameObject("PracticeShard_" + job.name)
			{
				layer = under.gameObject.layer
			};
			go.transform.SetParent(under, false);
			go.transform.SetPositionAndRotation(c.centre, Quaternion.identity);
			Mesh mesh = MeshOf(job, c);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer mr = go.AddComponent<MeshRenderer>();
			mr.sharedMaterials = MaterialsOf(job, c, mine);
			mr.shadowCastingMode = ShadowCastingMode.Off;
			GillaShard shard = go.AddComponent<GillaShard>();
			shard.mesh = mesh;
			shard.set = set;
			set.alive++;
			made.Add(mr);
		}
		return made;
	}

	private static Material[] Copies(Job job, GillaShardSet set)
	{
		return OwnLook(job.outside, set);
	}

	// Copies of the materials, the set's own (its fur its own too).
	internal static Material[] OwnLook(Material[] outside, GillaShardSet set)
	{
		Material[] mine = new Material[outside.Length];
		for (int i = 0; i < outside.Length; i++)
		{
			if (outside[i] == null)
			{
				continue;
			}
			mine[i] = new Material(outside[i])
			{
				name = outside[i].name + "_Shard"
			};
			GillaWounds.Shut(mine[i], set.gameObject);
			if (mine[i].mainTexture is Texture2D t && t.name.StartsWith("Gilla_Fur_"))
			{
				mine[i].mainTexture = Own(t, set);
			}
			set.own.Add(mine[i]);
		}
		return mine;
	}

	// The shards' own copy of a fur texture (a mip smaller), shared by every set drawing with it.
	private static Texture Own(Texture2D fur, GillaShardSet set)
	{
		if (furs.TryGetValue(fur, out (Texture2D copy, int sets) had) && had.copy != null)
		{
			furs[fur] = (had.copy, had.sets + 1);
			set.furs.Add(fur);
			return had.copy;
		}
		if (SystemInfo.copyTextureSupport == CopyTextureSupport.None)
		{
			return fur;
		}
		int skip = fur.mipmapCount > 1 ? 1 : 0;
		int w = Mathf.Max(1, fur.width >> skip);
		int h = Mathf.Max(1, fur.height >> skip);
		Texture2D copy = new Texture2D(w, h, fur.format, fur.mipmapCount - skip, false)
		{
			name = fur.name + "_Chunks",
			filterMode = fur.filterMode,
			wrapMode = fur.wrapMode
		};
		for (int m = 0; m < copy.mipmapCount; m++)
		{
			Graphics.CopyTexture(fur, 0, skip + m, copy, 0, m);
		}
		furs[fur] = (copy, 1);
		set.furs.Add(fur);
		return copy;
	}

	// A set's done with a fur texture (GillaShardSet): its copy goes with the last set using it.
	internal static void Release(Texture2D fur)
	{
		if (!furs.TryGetValue(fur, out (Texture2D copy, int sets) had))
		{
			return;
		}
		if (had.sets < 2)
		{
			if (had.copy != null)
			{
				UnityEngine.Object.Destroy(had.copy);
			}
			furs.Remove(fur);
		}
		else
		{
			furs[fur] = (had.copy, had.sets - 1);
		}
	}

	private static Mesh MeshOf(Job job, Chunk c)
	{
		Mesh m = new Mesh
		{
			name = "Shard_" + job.name
		};
		m.SetVertices(c.verts);
		m.SetNormals(c.norms);
		m.SetUVs(0, c.uvs);
		if (c.body != null)
		{
			m.SetUVs(2, c.bodyFaces);
			m.SetUVs(3, c.body);
		}
		m.subMeshCount = c.subs.Count + 1;
		for (int i = 0; i < c.subs.Count; i++)
		{
			m.SetTriangles(c.subs[i].tris, i, false);
		}
		m.SetTriangles(c.meat, c.subs.Count, false);
		m.bounds = new Bounds((c.low + c.high) * 0.5f, c.high - c.low);
		return m;
	}

	private static Material[] MaterialsOf(Job job, Chunk c, Material[] mine)
	{
		Material[] mats = new Material[c.subs.Count + 1];
		for (int i = 0; i < c.subs.Count; i++)
		{
			mats[i] = mine[c.subs[i].sub];
		}
		mats[c.subs.Count] = job.flesh;
		return mats;
	}

	// Each frame (ShatterPump): one cut that's done made into shards (none on a frame that's heavy already).
	internal static void Pump()
	{
		if (GillaWounds.HeavyFrame == Time.frameCount)
		{
			return;
		}
		int made = 0;
		for (int i = 0; i < coming.Count && made < 1; i++)
		{
			Job job = coming[i];
			if (!job.made.IsCompleted)
			{
				continue;
			}
			coming.RemoveAt(i);
			HideWhole(job);
			i--;
			if (job.made.IsFaulted)
			{
				Debug.LogError("[GillaShatter] a burst's chunks couldn't be worked out: " + job.made.Exception);
				if (job.set != null)
				{
					UnityEngine.Object.Destroy(job.set.gameObject);
				}
				continue;
			}
			GillaWounds.HeavyFrame = Time.frameCount;
			Make(job, job.made.Result);
			made++;
		}
	}

	private static List<Chunk> Split(Job job)
	{
		Stopwatch sw = Stopwatch.StartNew();
		if (!scratches.TryTake(out Scratch s))
		{
			s = new Scratch();
		}
		try
		{
			return Split(job, s);
		}
		finally
		{
			scratches.Add(s);
			GiveBack(job);
			lock (coming)
			{
				SplitMs += sw.Elapsed.TotalMilliseconds;
			}
		}
	}

	// A mesh's skin (its triangles: corners and submesh) cut into pieces as a shatter cuts (GillaShreds),
	// round its middle (the area-weighted centre of the skin).
	internal static List<Chunk> Pieces(Vector3[] at, Vector3[] faces, Vector2[] photo, List<(int a, int b, int c, int sub)> skin, int many, float inward, int seed)
	{
		Vector3 sum = Vector3.zero;
		float total = 0f;
		foreach ((int a, int b, int c, int sub) t in skin)
		{
			Vector3 pa = at[t.a];
			Vector3 pb = at[t.b];
			Vector3 pc = at[t.c];
			float w = Vector3.Cross(pb - pa, pc - pa).magnitude;
			sum += (pa + pb + pc) * (w / 3f);
			total += w;
		}
		Vector3 mean = total > 0f ? sum / total : Vector3.zero;
		if (!scratches.TryTake(out Scratch s))
		{
			s = new Scratch();
		}
		Job job = new Job
		{
			P = at,
			N = faces,
			uv = photo,
			all = skin,
			from = mean,
			middle = mean,
			inward = inward,
			many = many,
			seed = seed
		};
		try
		{
			return Split(job, s);
		}
		finally
		{
			scratches.Add(s);
		}
	}

	// The cut itself (any thread): the skin's triangles (welded, facing out, within the patch) shared out to
	// `many` seeds by a wobbly distance, each share split into its connected patches, the biggest kept, and
	// each made a closed piece (its skin, the skin pushed in, and walls between them on its open edges).
	private static List<Chunk> Split(Job job, Scratch s)
	{
		Vector3[] P = job.P;
		Vector3[] N = job.N;
		Vector2[] uv0 = job.uv;
		int n = P.Length;
		List<Chunk> chunks = new List<Chunk>();
		if (n == 0)
		{
			return chunks;
		}
		s.Ready(n, job.all.Count);
		Vector3 mean = Vector3.zero;
		for (int i = 0; i < n; i++)
		{
			mean += P[i];
		}
		mean /= n;
		if (job.middle.HasValue)
		{
			mean = job.middle.Value;
		}
		Vector3 axis = Along(P, mean);
		float lo = float.MaxValue;
		float hi = float.MinValue;
		float r = 0f;
		for (int i = 0; i < n; i++)
		{
			Vector3 d = P[i] - mean;
			float t = Vector3.Dot(d, axis);
			lo = Mathf.Min(lo, t);
			hi = Mathf.Max(hi, t);
			r = Mathf.Max(r, (d - axis * t).magnitude);
		}
		float keep = 0.85f * Mathf.Clamp01(((hi - lo) / Mathf.Max(2f * r, 1e-4f) - 1.3f) / 1.5f);
		float inward = job.inward;
		int[] weld = s.weld;
		for (int i = 0; i < n; i++)
		{
			Vector3Int key = new Vector3Int(Mathf.RoundToInt(P[i].x * 20000f), Mathf.RoundToInt(P[i].y * 20000f), Mathf.RoundToInt(P[i].z * 20000f));
			if (!s.keys.TryGetValue(key, out int w))
			{
				w = i;
				s.keys[key] = i;
			}
			weld[i] = w;
		}
		Vector3[] faces = s.faces;
		for (int i = 0; i < n; i++)
		{
			faces[weld[i]] += N[i];
		}
		Vector3[] backs = s.backs;
		bool[] backDone = s.backDone;
		Vector3[] slabs = s.slabs;
		bool[] slabDone = s.slabDone;
		List<(int a, int b, int c, int sub)> all = job.all;
		// which way the skin's wound (its triangles against its normals), from a sample
		float orient = 0f;
		for (int i = 0; i < all.Count; i += Mathf.Max(1, all.Count / 64))
		{
			(int a, int b, int c, int _) = all[i];
			orient += Vector3.Dot(Vector3.Cross(P[b] - P[a], P[c] - P[a]), N[a] + N[b] + N[c]);
		}
		List<(int a, int b, int c, int sub)> tris = s.tris;
		List<Vector3> mids = s.mids;
		float patch2 = job.patchRadius * job.patchRadius;
		foreach ((int a, int b, int c, int sub) t in all)
		{
			if (weld[t.a] == weld[t.b] || weld[t.b] == weld[t.c] || weld[t.c] == weld[t.a])
			{
				continue;
			}
			Vector3 mid = (P[t.a] + P[t.b] + P[t.c]) / 3f;
			if (job.patchRadius > 0f && (mid - job.patchAt).sqrMagnitude > patch2)
			{
				continue;
			}
			Vector3 cr = Vector3.Cross(P[t.b] - P[t.a], P[t.c] - P[t.a]);
			Vector3 ns = N[t.a] + N[t.b] + N[t.c];
			float dot = Vector3.Dot(cr, ns);
			if (orient < 0f)
			{
				dot = -dot;
			}
			if (dot < 0f && dot * dot > cr.sqrMagnitude * ns.sqrMagnitude * 0.01f)
			{
				continue;
			}
			tris.Add(t);
			mids.Add(mid);
		}
		if (tris.Count <= 3)
		{
			return chunks;
		}
		int pieces = Mathf.Clamp(job.many, 1, Mathf.Max(1, tris.Count / 8));
		System.Random rng = new System.Random(job.seed);
		// the seeds: the first nearest the blow, then each well away from those before (at random among the far)
		List<Vector3> seeds = s.seeds;
		int best = 0;
		float bestD = float.MaxValue;
		for (int i = 0; i < mids.Count; i++)
		{
			float d = (mids[i] - job.from).sqrMagnitude;
			if (d < bestD)
			{
				bestD = d;
				best = i;
			}
		}
		seeds.Add(mids[best]);
		float[] near = s.near;
		for (int i = 0; i < mids.Count; i++)
		{
			near[i] = (mids[best] - mids[i]).sqrMagnitude;
		}
		while (seeds.Count < pieces && mids.Count > 0)
		{
			float far = 0f;
			for (int i = 0; i < mids.Count; i++)
			{
				far = Mathf.Max(far, near[i]);
			}
			if (far <= 1e-8f)
			{
				break;
			}
			float th = far * 0.6f;
			int k = 0;
			int ch = -1;
			for (int i = 0; i < mids.Count; i++)
			{
				if (near[i] >= th)
				{
					k++;
					if (rng.Next(k) == 0)
					{
						ch = i;
					}
				}
			}
			if (ch < 0)
			{
				break;
			}
			seeds.Add(mids[ch]);
			for (int i = 0; i < mids.Count; i++)
			{
				near[i] = Mathf.Min(near[i], (mids[i] - mids[ch]).sqrMagnitude);
			}
		}
		Vector3[] phase = new Vector3[seeds.Count];
		for (int i = 0; i < phase.Length; i++)
		{
			phase[i] = new Vector3((float)rng.NextDouble() * 6.2832f, (float)rng.NextDouble() * 6.2832f, (float)rng.NextDouble() * 6.2832f);
		}
		// each triangle to the seed it's nearest, by a distance that wobbles (so the seams are jagged)
		int[] of = s.of;
		for (int t = 0; t < tris.Count; t++)
		{
			Vector3 m = mids[t];
			float score = float.MaxValue;
			for (int k = 0; k < seeds.Count; k++)
			{
				Vector3 ph = phase[k];
				float wob = 1f + 0.22f * (Mathf.Sin(m.x * 31f + ph.x) + Mathf.Sin(m.y * 29f + ph.y) + Mathf.Sin(m.z * 37f + ph.z)) / 3f
					+ 0.1f * (Mathf.Sin(m.x * 83f + ph.y) + Mathf.Sin(m.y * 79f + ph.z) + Mathf.Sin(m.z * 89f + ph.x)) / 3f;
				float d = (m - seeds[k]).magnitude * wob;
				if (d < score)
				{
					score = d;
					of[t] = k;
				}
			}
		}
		if (job.middle.HasValue)
		{
			// slivers (thin triangles) go with the piece across their longest edge, unless a long side agrees already
			Dictionary<long, (int, int)> beside = new Dictionary<long, (int, int)>();
			for (int t = 0; t < tris.Count; t++)
			{
				(int a, int b, int c, int _) = tris[t];
				Beside(Edge(a, b), t);
				Beside(Edge(b, c), t);
				Beside(Edge(c, a), t);
			}
			int pass = 0;
			bool changed;
			do
			{
				changed = false;
				for (int t = 0; t < tris.Count; t++)
				{
					(int a, int b, int c, int _) = tris[t];
					float lab = (P[a] - P[b]).magnitude;
					float lbc = (P[b] - P[c]).magnitude;
					float lca = (P[c] - P[a]).magnitude;
					float area = Vector3.Cross(P[b] - P[a], P[c] - P[a]).magnitude;
					if (area / Mathf.Max(lab, Mathf.Max(lbc, lca)) > 0.008f)
					{
						continue;
					}
					int o1;
					int o2;
					if (lbc > lab && lbc >= lca)
					{
						o1 = Other(b, c, t);
						o2 = lca > lab ? Other(c, a, t) : Other(a, b, t);
					}
					else if (lca > lab)
					{
						o1 = Other(c, a, t);
						o2 = lab > lbc ? Other(a, b, t) : Other(b, c, t);
					}
					else
					{
						o1 = Other(a, b, t);
						o2 = lbc > lca ? Other(b, c, t) : Other(c, a, t);
					}
					if (o1 >= 0 && o1 != of[t] && o2 != of[t])
					{
						of[t] = o1;
						changed = true;
					}
				}
			}
			while (pass++ <= 4 && changed);

			void Beside(long e, int t)
			{
				beside[e] = beside.TryGetValue(e, out (int, int) v) ? (v.Item1, t) : (t, -1);
			}

			// the piece across edge (u, v) from triangle t, or -1
			int Other(int u, int v, int t)
			{
				(int x, int y) = beside[Edge(u, v)];
				int w = x == t ? y : x;
				return w < 0 ? -1 : of[w];
			}
		}
		// each seed's share split into its connected patches (triangles joined across shared edges)
		int[] parent = s.parent;
		for (int i = 0; i < tris.Count; i++)
		{
			parent[i] = i;
		}
		Dictionary<long, int> byEdge = s.byEdge;
		for (int t = 0; t < tris.Count; t++)
		{
			(int a, int b, int c, int _) = tris[t];
			Join(Edge(a, b), t);
			Join(Edge(b, c), t);
			Join(Edge(c, a), t);
		}
		Dictionary<int, List<int>> groups = s.groups;
		for (int t = 0; t < tris.Count; t++)
		{
			int root = Root(t);
			if (!groups.TryGetValue(root, out List<int> l))
			{
				l = s.Take();
				groups[root] = l;
			}
			l.Add(t);
		}
		List<List<int>> kept = s.pieces;
		foreach (List<int> l in groups.Values)
		{
			if (l.Count >= 4)
			{
				kept.Add(l);
			}
		}
		kept.Sort((x, y) => y.Count.CompareTo(x.Count));
		if (kept.Count > pieces * 2)
		{
			kept.RemoveRange(pieces * 2, kept.Count - pieces * 2);
		}
		List<Vector3> verts = s.verts;
		List<Vector3> norms = s.norms;
		List<Vector2> uvs = s.uvs;
		List<int> meat = s.meat;
		List<int> froms = s.froms;
		Dictionary<int, int> outer = s.outer;
		Dictionary<int, int> inner = s.inner;
		Dictionary<long, int> used = s.used;
		List<(int sub, List<int> tris)> bySub = s.bySub;
		foreach (List<int> piece in kept)
		{
			for (int attempt = 0; attempt < 2; attempt++)
			{
				// the second go makes the inside a thin slab under the skin (the first came out inside out)
				bool thin = attempt == 1;
				verts.Clear();
				norms.Clear();
				uvs.Clear();
				froms.Clear();
				meat.Clear();
				outer.Clear();
				inner.Clear();
				used.Clear();
				foreach ((int sub, List<int> tris) e in bySub)
				{
					s.Give(e.tris);
				}
				bySub.Clear();
				foreach (int t in piece)
				{
					(int a, int b, int c, int _) = tris[t];
					Count(Edge(a, b));
					Count(Edge(b, c));
					Count(Edge(c, a));
				}
				foreach (int t in piece)
				{
					(int a, int b, int c, int sub) = tris[t];
					List<int> l = SubFor(sub);
					l.Add(Outer(a));
					l.Add(Outer(b));
					l.Add(Outer(c));
					meat.Add(Inner(a, thin));
					meat.Add(Inner(c, thin));
					meat.Add(Inner(b, thin));
					Side(a, b, thin);
					Side(b, c, thin);
					Side(c, a, thin);
				}
				if (orient < 0f)
				{
					foreach ((int sub, List<int> tris) e in bySub)
					{
						List<int> l = e.tris;
						if (l.Count < 3)
						{
							continue;
						}
						for (int k = 2; k < l.Count; k += 3)
						{
							int x = l[k];
							int y = l[k - 1];
							l[k - 1] = x;
							l[k] = y;
						}
					}
					for (int k = 1; k + 1 < meat.Count; k += 3)
					{
						int x = meat[k + 1];
						int y = meat[k];
						meat[k] = x;
						meat[k + 1] = y;
					}
				}
				if (!thin && Volume(verts, bySub, meat) <= 0f)
				{
					continue;
				}
				// the piece: round its centre, thrown away from the blow
				Vector3 sum = Vector3.zero;
				foreach (int i in outer.Keys)
				{
					sum += P[i];
				}
				Vector3 centre = sum / Mathf.Max(1, outer.Count);
				Vector3 low = Vector3.one * float.MaxValue;
				Vector3 high = Vector3.one * -float.MaxValue;
				for (int i = 0; i < verts.Count; i++)
				{
					Vector3 v = verts[i] - centre;
					verts[i] = v;
					low = Vector3.Min(low, v);
					high = Vector3.Max(high, v);
				}
				Vector3 away = centre - job.from;
				Vector3 dir;
				if (away.sqrMagnitude > 1e-6f)
				{
					dir = away.normalized;
				}
				else if (job.push.sqrMagnitude > 1e-6f)
				{
					dir = job.push.normalized;
				}
				else
				{
					dir = Vector3.up;
				}
				Chunk chunk = new Chunk
				{
					centre = centre,
					low = low,
					high = high,
					verts = verts.ToArray(),
					norms = norms.ToArray(),
					uvs = uvs.ToArray(),
					meat = meat.ToArray(),
					from = froms.ToArray(),
					body = OfSources(job.body, froms),
					bodyFaces = OfSources(job.bodyFaces, froms),
					subs = new List<(int sub, int[] tris)>(bySub.Count)
				};
				chunk.size = (high.x - low.x) * (high.y - low.y) * (high.z - low.z);
				Vector3 push = job.push;
				float r1 = Mathf.Clamp01(R());
				float r2 = Mathf.Clamp01(R());
				float r3 = Mathf.Clamp01(R());
				float j1 = R();
				float j2 = R();
				float j3 = R();
				chunk.velocity = push * (0.55f + 0.45f * r1) + dir * (3.2f * (0.6f + 0.7f * r2)) + Vector3.up * (0.4f + 1.2f * r3)
					+ new Vector3(j1 - 0.5f, j2 - 0.5f, j3 - 0.5f) * 1.2f;
				chunk.life = (0.85f + Mathf.Clamp01(R()) * 0.3f) * 30f;
				float s1 = R();
				float s2 = R();
				float s3 = R();
				float spin = 5f + Mathf.Clamp01(R()) * 9f;
				chunk.spin = new Vector3((s1 - 0.5f) * 2f, (s2 - 0.5f) * 2f, (s3 - 0.5f) * 2f) * spin;
				bySub.Sort((x, y) => x.sub.CompareTo(y.sub));
				foreach ((int sub, List<int> tris) e in bySub)
				{
					chunk.subs.Add((e.sub, e.tris.ToArray()));
				}
				chunks.Add(chunk);
				break;
			}
		}
		foreach ((int sub, List<int> tris) e in bySub)
		{
			s.Give(e.tris);
		}
		bySub.Clear();
		return chunks;

		// a point's spot pushed in: towards the part's core (its middle line), or a thin slab under the skin
		Vector3 In(int i, bool slab)
		{
			int w = weld[i];
			Vector3 p = P[w];
			Vector3 f = faces[w];
			Vector3 fn = f.sqrMagnitude > 1e-12f ? f.normalized : Vector3.zero;
			if (slab)
			{
				if (!slabDone[w])
				{
					if (fn == Vector3.zero)
					{
						fn = Vector3.up;
					}
					slabs[w] = p - fn * 0.015f;
					slabDone[w] = true;
				}
				return slabs[w];
			}
			if (!backDone[w])
			{
				float t = Mathf.Clamp(Vector3.Dot(p - mean, axis), lo * keep, hi * keep);
				Vector3 toward = mean + axis * t - p;
				float dist = toward.magnitude;
				if (dist > 1e-5f)
				{
					Vector3 to = toward / dist;
					if (fn == Vector3.zero || Vector3.Dot(fn, to) <= -0.35f)
					{
						backs[w] = p + to * Mathf.Max(dist * inward, 0.015f);
						backDone[w] = true;
						return backs[w];
					}
				}
				backs[w] = p - fn * Mathf.Clamp(dist * inward, 0.015f, 0.0225f);
				backDone[w] = true;
			}
			return backs[w];
		}

		// an edge's key (its welded ends, either way round)
		long Edge(int a, int b)
		{
			int x = weld[a];
			int y = weld[b];
			return (long)Mathf.Min(x, y) * n + Mathf.Max(x, y);
		}

		float R()
		{
			return (float)rng.NextDouble();
		}

		int Root(int x)
		{
			while (parent[x] != x)
			{
				parent[x] = parent[parent[x]];
				x = parent[x];
			}
			return x;
		}

		// triangles of the same seed sharing an edge are one patch
		void Join(long e, int t)
		{
			if (byEdge.TryGetValue(e, out int o))
			{
				if (of[o] == of[t])
				{
					parent[Root(o)] = Root(t);
				}
			}
			else
			{
				byEdge[e] = t;
			}
		}

		// a skin point of the piece (its outside)
		int Outer(int i)
		{
			if (!outer.TryGetValue(i, out int k))
			{
				k = verts.Count;
				outer[i] = k;
				verts.Add(P[i]);
				norms.Add(N[i]);
				uvs.Add(uv0 != null && i < uv0.Length ? uv0[i] : Vector2.zero);
				froms.Add(i);
			}
			return k;
		}

		// a point of the piece's inside (the skin pushed in), facing in, its meat mapped by where it is
		int Inner(int i, bool slab)
		{
			if (!inner.TryGetValue(i, out int k))
			{
				k = verts.Count;
				inner[i] = k;
				Vector3 q = In(i, slab);
				verts.Add(q);
				norms.Add(-N[i]);
				uvs.Add(Meat(q));
				froms.Add(i);
			}
			return k;
		}

		void Count(long e)
		{
			used[e] = used.TryGetValue(e, out int v) ? v + 1 : 1;
		}

		// an open edge of the piece (only one of its triangles has it): a wall of meat from the skin to the inside
		void Side(int u, int v, bool slab)
		{
			if (used[Edge(u, v)] != 1)
			{
				return;
			}
			Vector3 pu = P[u];
			Vector3 pv = P[v];
			Vector3 iu = In(u, slab);
			Vector3 iv = In(v, slab);
			Vector3 nn = Vector3.Cross(pu - pv, iu - pv) + Vector3.Cross(iu - pv, iv - pv);
			Vector3 normal = nn.sqrMagnitude > 1e-14f ? nn.normalized : Vector3.up;
			Vector3 run = pu - pv;
			Vector3 along = run.sqrMagnitude > 1e-12f ? run.normalized : Vector3.right;
			Vector3 down = Vector3.Cross(normal, along);
			int start = verts.Count;
			Corner(pv, v, normal, along, down);
			Corner(pu, u, normal, along, down);
			Corner(iu, u, normal, along, down);
			Corner(iv, v, normal, along, down);
			meat.Add(start);
			meat.Add(start + 1);
			meat.Add(start + 2);
			meat.Add(start);
			meat.Add(start + 2);
			meat.Add(start + 3);
		}

		void Corner(Vector3 q, int from, Vector3 normal, Vector3 along, Vector3 down)
		{
			verts.Add(q);
			froms.Add(from);
			norms.Add(normal);
			uvs.Add(new Vector2(Vector3.Dot(q, along), Vector3.Dot(q, down)) * 6f);
		}

		// the triangles of a submesh in the piece
		List<int> SubFor(int sub)
		{
			foreach ((int sub, List<int> tris) e in bySub)
			{
				if (e.sub == sub)
				{
					return e.tris;
				}
			}
			List<int> l = s.Take();
			bySub.Add((sub, l));
			return l;
		}
	}

	// The meat's texture spot for a point.
	private static Vector2 Meat(Vector3 q)
	{
		return new Vector2((q.x + q.z * 0.6f) * 6f, (q.y + q.z * -0.4f) * 6f);
	}

	private static Vector3[] OfSources(Vector3[] of, List<int> froms)
	{
		if (of == null)
		{
			return null;
		}
		Vector3[] r = new Vector3[froms.Count];
		for (int i = 0; i < r.Length; i++)
		{
			r[i] = of[froms[i]];
		}
		return r;
	}

	// The volume a closed set of triangles holds (below 0: it's inside out).
	private static float Volume(List<Vector3> at, List<(int sub, List<int> tris)> subs, List<int> rest)
	{
		if (at.Count == 0)
		{
			return 0f;
		}
		float sum = 0f;
		Vector3 o = at[0];
		foreach ((int sub, List<int> tris) e in subs)
		{
			Add(e.tris);
		}
		Add(rest);
		return sum / 6f;

		void Add(List<int> t)
		{
			for (int k = 2; k < t.Count; k += 3)
			{
				Vector3 a = at[t[k - 2]] - o;
				Vector3 b = at[t[k - 1]] - o;
				Vector3 c = at[t[k]] - o;
				sum += Vector3.Dot(a, Vector3.Cross(b, c));
			}
		}
	}

	// The shards made: thrown, tumbling, not hitting each other or what's near them (notWith).
	private static void Make(Job job, List<Chunk> chunks)
	{
		using (MakeMark.Auto())
		{
			Stopwatch sw = Stopwatch.StartNew();
			IgnoredPairs = 0;
			GillaShardSet set = job.set != null ? job.set : new GameObject("Shattered_" + job.name).AddComponent<GillaShardSet>();
			Material[] mine = job.mine ?? Copies(job, set);
			if (chunks == null || chunks.Count == 0)
			{
				UnityEngine.Object.Destroy(set.gameObject);
				return;
			}
			List<Collider> near = new List<Collider>();
			if (job.notWith != null)
			{
				foreach (Collider col in job.notWith)
				{
					if (col != null && col.enabled && !col.isTrigger && col.gameObject.activeInHierarchy && (col.bounds.ClosestPoint(job.from) - job.from).sqrMagnitude < 9f)
					{
						near.Add(col);
					}
				}
			}
			List<(GameObject go, BoxCollider box, TornPiece torn, float size, Bounds bounds)> made = new List<(GameObject go, BoxCollider box, TornPiece torn, float size, Bounds bounds)>();
			foreach (Chunk c in chunks)
			{
				Mesh mesh = MeshOf(job, c);
				GameObject go = new GameObject("Shard_" + job.name);
				go.layer = 2;
				go.transform.SetPositionAndRotation(c.centre, Quaternion.identity);
				go.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer mr = go.AddComponent<MeshRenderer>();
				mr.sharedMaterials = MaterialsOf(job, c, mine);
				mr.shadowCastingMode = ShadowCastingMode.Off;
				BoxCollider box = go.AddComponent<BoxCollider>();
				box.center = (c.low + c.high) * 0.5f;
				box.size = Vector3.Max((c.high - c.low) * 0.8f, Vector3.one * 0.012f);
				Rigidbody rb = go.AddComponent<Rigidbody>();
				rb.mass = Mathf.Clamp(c.size * 700f, 0.12f, 1.6f);
				rb.interpolation = RigidbodyInterpolation.Interpolate;
				rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
				rb.angularDamping = 0.2f;
				rb.linearVelocity = c.velocity;
				rb.angularVelocity = c.spin;
				foreach (Collider col in near)
				{
					Physics.IgnoreCollision(box, col);
				}
				Bounds bounds = new Bounds(c.centre + box.center, box.size);
				int pairs = made.Count + near.Count;
				foreach ((GameObject go, BoxCollider box, TornPiece torn, float size, Bounds bounds) other in made)
				{
					Physics.IgnoreCollision(box, other.box);
				}
				IgnoredPairs += pairs;
				TornPiece torn = go.AddComponent<TornPiece>();
				torn.dropSounds = job.thuds;
				torn.life = c.life;
				GillaShard shard = go.AddComponent<GillaShard>();
				shard.mesh = mesh;
				shard.thrown = c.velocity;
				shard.madeFrame = Time.frameCount;
				shard.set = set;
				set.alive++;
				made.Add((go, box, torn, c.size, bounds));
				about.Add(go);
			}
			// the biggest piece bleeds
			made.Sort((x, y) => y.size.CompareTo(x.size));
			for (int i = 0; i < made.Count && i < 1; i++)
			{
				made[i].torn.BleedsFrom(made[i].go.transform.position);
			}
			while (about.Count > 90)
			{
				GameObject old = about[0];
				about.RemoveAt(0);
				if (old != null)
				{
					UnityEngine.Object.Destroy(old);
				}
			}
			LastMade = made.Count;
			BuildMs += sw.Elapsed.TotalMilliseconds;
		}
	}

	// The part's long way (the main axis of its points about mean, by power iteration).
	private static Vector3 Along(Vector3[] at, Vector3 mean)
	{
		float xx = 0f;
		float xy = 0f;
		float xz = 0f;
		float yy = 0f;
		float yz = 0f;
		float zz = 0f;
		for (int i = 0; i < at.Length; i++)
		{
			Vector3 d = at[i] - mean;
			xx += d.x * d.x;
			xy += d.x * d.y;
			xz += d.x * d.z;
			yy += d.y * d.y;
			yz += d.y * d.z;
			zz += d.z * d.z;
		}
		Vector3 v = new Vector3(0.7f, 1f, 0.4f).normalized;
		for (int k = 0; k < 16; k++)
		{
			Vector3 w = new Vector3(xx * v.x + xy * v.y + xz * v.z, xy * v.x + yy * v.y + yz * v.z, xz * v.x + yz * v.y + zz * v.z);
			if (w.sqrMagnitude < 1e-20f)
			{
				return Vector3.up;
			}
			v = w.normalized;
		}
		return v;
	}
}
