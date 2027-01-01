// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP), not the original source.
// The first-person body without its head, with each hole left where the head was closed over: the
// vertices are welded by position, the edges on one triangle only are the holes' rims, and each closed
// rim is fanned shut from its first point. With a lid UV given, the lid gets its own copies of the rim
// points (so it can sit on its own spot of the texture).
using System.Collections.Generic;
using UnityEngine;

public static partial class HeadHider
{
	// The build's <>c__DisplayClass1_0 (what the Lid local function closes over).
	private struct LidScope
	{
		public Vector2? lidAt;
		public Dictionary<int, int> own;
		public Vector3[] verts;
	}

	// The build's <>c__DisplayClass2_0 (what AddCopies' With local function closes over).
	private struct CopyScope
	{
		public int had;
		public Dictionary<int, int> copies;
	}

	public static Mesh BuildCapped(Mesh src, Transform[] bones, string[] cut, float threshold, Vector2? lidAt = null)
	{
		LidScope scope = default(LidScope);
		scope.lidAt = lidAt;
		Mesh mesh = BuildHeadless(src, bones, cut, threshold);
		scope.verts = src.vertices;

		// weld: every vertex to the first one at its spot (to a tenth of a millimetre)
		int[] weld = new int[scope.verts.Length];
		Dictionary<Vector3Int, int> cells = new Dictionary<Vector3Int, int>();
		for (int i = 0; i < scope.verts.Length; i++)
		{
			Vector3 p = scope.verts[i];
			Vector3Int cell = new Vector3Int(Mathf.RoundToInt(p.x * 10000f), Mathf.RoundToInt(p.y * 10000f), Mathf.RoundToInt(p.z * 10000f));
			int first;
			if (!cells.TryGetValue(cell, out first))
			{
				first = i;
				cells[cell] = i;
			}
			weld[i] = first;
		}

		scope.own = new Dictionary<int, int>();
		List<List<int>> lists = new List<List<int>>();
		int loops = 0;
		for (int sub = 0; sub < mesh.subMeshCount; sub++)
		{
			int[] tris = mesh.GetTriangles(sub);
			List<int> list = new List<int>(tris);
			// how many triangles each (welded) edge is on
			Dictionary<long, int> edges = new Dictionary<long, int>();
			for (int t = 0; t < list.Count; t += 3)
			{
				for (int k = 0; k < 3; k++)
				{
					int a = weld[list[t + k]];
					int b = weld[list[k == 2 ? t : t + k + 1]];
					long key = Key(a, b);
					int n;
					edges.TryGetValue(key, out n);
					edges[key] = n + 1;
				}
			}
			// the rims: edges on one triangle only, gone round the other way (so the lid faces out)
			Dictionary<int, int> next = new Dictionary<int, int>();
			Dictionary<int, int> orig = new Dictionary<int, int>();
			for (int t = 0; t < list.Count; t += 3)
			{
				for (int k = 0; k < 3; k++)
				{
					int i0 = list[t + k];
					int i1 = list[k == 2 ? t : t + k + 1];
					if (edges[Key(weld[i0], weld[i1])] != 1)
					{
						continue;
					}
					next[weld[i1]] = weld[i0];
					orig[weld[i0]] = i0;
					orig[weld[i1]] = i1;
				}
			}
			HashSet<int> seen = new HashSet<int>();
			foreach (int start in new List<int>(next.Keys))
			{
				if (seen.Contains(start))
				{
					continue;
				}
				List<int> loop = new List<int>();
				int at = start;
				while (!seen.Contains(at) && next.ContainsKey(at) && loop.Count < 4096)
				{
					seen.Add(at);
					loop.Add(at);
					at = next[at];
				}
				if (at != start || loop.Count < 3)
				{
					continue;
				}
				// fan the hole shut from its first point
				for (int j = 1; j + 1 < loop.Count; j++)
				{
					list.Add(Lid(orig[loop[0]], ref scope));
					list.Add(Lid(orig[loop[j]], ref scope));
					list.Add(Lid(orig[loop[j + 1]], ref scope));
				}
				loops++;
			}
			lists.Add(list);
		}

		if (scope.own.Count > 0)
		{
			AddCopies(mesh, scope.own, lidAt.Value);
		}
		for (int i = 0; i < lists.Count; i++)
		{
			mesh.SetTriangles(lists[i], i);
		}
		Debug.Log(string.Format("[HeadHider] {0}: {1} open loops closed where its head was", src.name, loops)
			+ (scope.own.Count > 0 ? string.Format(", {0} points of the lid's own", scope.own.Count) : ""));
		return mesh;
	}

	// A lid point: the rim vertex itself, or (with a lid UV) its own copy, numbered after the mesh's vertices.
	private static int Lid(int v, ref LidScope scope)
	{
		if (!scope.lidAt.HasValue)
		{
			return v;
		}
		int copy;
		if (!scope.own.TryGetValue(v, out copy))
		{
			copy = scope.verts.Length + scope.own.Count;
			scope.own[v] = copy;
		}
		return copy;
	}

	// An edge's key, the same either way round.
	private static long Key(int a, int b)
	{
		return a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
	}

	// Appends the copies (vertex -> its copy's index) to every vertex channel and blend shape, the copies' UV set to uv.
	private static void AddCopies(Mesh mesh, Dictionary<int, int> copies, Vector2 uv)
	{
		CopyScope scope = default(CopyScope);
		scope.copies = copies;
		scope.had = mesh.vertexCount;
		Vector3[] verts = With(mesh.vertices, ref scope);
		Vector3[] normals = With(mesh.normals, ref scope);
		Vector4[] tangents = With(mesh.tangents, ref scope);
		Vector2[] uvs = With(mesh.uv, ref scope);
		BoneWeight[] weights = With(mesh.boneWeights, ref scope);
		if (uvs != null)
		{
			foreach (KeyValuePair<int, int> c in copies)
			{
				if (c.Value < uvs.Length)
				{
					uvs[c.Value] = uv;
				}
			}
		}
		List<(string, float, Vector3[], Vector3[], Vector3[])> shapes = new List<(string, float, Vector3[], Vector3[], Vector3[])>();
		for (int s = 0; s < mesh.blendShapeCount; s++)
		{
			for (int f = 0; f < mesh.GetBlendShapeFrameCount(s); f++)
			{
				Vector3[] dv = new Vector3[scope.had];
				Vector3[] dn = new Vector3[scope.had];
				Vector3[] dt = new Vector3[scope.had];
				mesh.GetBlendShapeFrameVertices(s, f, dv, dn, dt);
				string name = mesh.GetBlendShapeName(s);
				float weight = mesh.GetBlendShapeFrameWeight(s, f);
				shapes.Add((name, weight, With(dv, ref scope), With(dn, ref scope), With(dt, ref scope)));
			}
		}
		mesh.ClearBlendShapes();
		mesh.vertices = verts;
		mesh.normals = normals;
		mesh.tangents = tangents;
		mesh.uv = uvs;
		mesh.boneWeights = weights;
		foreach ((string, float, Vector3[], Vector3[], Vector3[]) shape in shapes)
		{
			mesh.AddBlendShapeFrame(shape.Item1, shape.Item2, shape.Item3, shape.Item4, shape.Item5);
		}
	}

	// A vertex channel lengthened by the copies, each a copy of its source vertex (left as it is if it isn't per vertex).
	private static T[] With<T>(T[] was, ref CopyScope scope)
	{
		if (was == null || was.Length != scope.had)
		{
			return was;
		}
		T[] now = new T[scope.had + scope.copies.Count];
		was.CopyTo(now, 0);
		foreach (KeyValuePair<int, int> c in scope.copies)
		{
			now[c.Value] = was[c.Key];
		}
		return now;
	}
}
