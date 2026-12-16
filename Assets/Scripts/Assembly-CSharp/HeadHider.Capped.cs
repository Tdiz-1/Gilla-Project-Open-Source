// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's later HeadHider (rebuilt from its metadata): the first-person body without its
// head, the hole left at the neck capped over (each hole's rim fanned in to its middle), so looking
// down you don't see into the body. The cap's skinned as the rim's least cut vertex is.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class HeadHider
{
	public static Mesh BuildCapped(Mesh src, Transform[] bones, string[] cut, float threshold)
	{
		if (src == null || bones == null)
		{
			return src;
		}
		if (cut == null)
		{
			cut = HeadBones;
		}
		bool[] isCut = new bool[bones.Length];
		for (int i = 0; i < bones.Length; i++)
		{
			isCut[i] = bones[i] != null && Array.IndexOf(cut, bones[i].name) >= 0;
		}
		BoneWeight[] weights = src.boneWeights;
		Vector3[] verts = src.vertices;
		if (weights == null || weights.Length != verts.Length)
		{
			return BuildHeadless(src, bones, cut, threshold);
		}
		float[] headWeight = new float[weights.Length];
		for (int i = 0; i < weights.Length; i++)
		{
			BoneWeight w = weights[i];
			float w0 = IsCut(isCut, w.boneIndex0) ? w.weight0 : 0f;
			float w1 = IsCut(isCut, w.boneIndex1) ? w.weight1 : 0f;
			float w2 = IsCut(isCut, w.boneIndex2) ? w.weight2 : 0f;
			float w3 = IsCut(isCut, w.boneIndex3) ? w.weight3 : 0f;
			headWeight[i] = w0 + w1 + w2 + w3;
		}

		int subs = src.subMeshCount;
		List<int>[] kept = new List<int>[subs];
		// the kept triangles' edges (a, b) as they go round; the edges of the triangles taken away
		Dictionary<long, int> keptEdges = new Dictionary<long, int>();
		Dictionary<long, int> edgeSub = new Dictionary<long, int>();
		HashSet<long> goneEdges = new HashSet<long>();
		for (int sub = 0; sub < subs; sub++)
		{
			int[] tris = src.GetTriangles(sub);
			kept[sub] = new List<int>(tris.Length);
			for (int t = 0; t + 2 < tris.Length; t += 3)
			{
				int a = tris[t];
				int b = tris[t + 1];
				int c = tris[t + 2];
				if (headWeight[a] < threshold && headWeight[b] < threshold && headWeight[c] < threshold)
				{
					kept[sub].Add(a);
					kept[sub].Add(b);
					kept[sub].Add(c);
					AddEdge(keptEdges, edgeSub, a, b, sub);
					AddEdge(keptEdges, edgeSub, b, c, sub);
					AddEdge(keptEdges, edgeSub, c, a, sub);
				}
				else
				{
					goneEdges.Add(Key(Mathf.Min(a, b), Mathf.Max(a, b)));
					goneEdges.Add(Key(Mathf.Min(b, c), Mathf.Max(b, c)));
					goneEdges.Add(Key(Mathf.Min(c, a), Mathf.Max(c, a)));
				}
			}
		}

		// the rim: kept edges on one kept triangle only, the other side of them taken away
		Dictionary<int, int> next = new Dictionary<int, int>();
		Dictionary<int, int> nextSub = new Dictionary<int, int>();
		foreach (KeyValuePair<long, int> e in keptEdges)
		{
			int a = (int)(e.Key >> 32);
			int b = (int)(e.Key & 0xFFFFFFFFL);
			if (keptEdges.ContainsKey(Key(b, a)))
			{
				continue;   // between two kept triangles: inside
			}
			if (!goneEdges.Contains(Key(Mathf.Min(a, b), Mathf.Max(a, b))))
			{
				continue;   // the mesh's own edge (a cuff): not the cut
			}
			if (!next.ContainsKey(a))
			{
				next[a] = b;
				nextSub[a] = edgeSub[e.Key];
			}
		}
		if (next.Count == 0)
		{
			return BuildHeadless(src, bones, cut, threshold);
		}

		List<Vector3> vList = new List<Vector3>(verts);
		List<Vector3> nList = new List<Vector3>();
		src.GetNormals(nList);
		List<Vector4> tList = new List<Vector4>();
		src.GetTangents(tList);
		List<Vector2> uvList = new List<Vector2>();
		src.GetUVs(0, uvList);
		List<Color> cList = new List<Color>();
		src.GetColors(cList);
		List<BoneWeight> wList = new List<BoneWeight>(weights);
		int before = vList.Count;
		bool hasN = nList.Count == before;
		bool hasT = tList.Count == before;
		bool hasUv = uvList.Count == before;
		bool hasC = cList.Count == before;

		HashSet<int> done = new HashSet<int>();
		List<int> loop = new List<int>();
		foreach (int start in new List<int>(next.Keys))
		{
			if (done.Contains(start))
			{
				continue;
			}
			loop.Clear();
			int at = start;
			int sub = nextSub[start];
			while (!done.Contains(at) && next.ContainsKey(at) && loop.Count < 4096)
			{
				done.Add(at);
				loop.Add(at);
				at = next[at];
			}
			if (at != start || loop.Count < 3)
			{
				continue;   // not a closed rim
			}
			Vector3 mid = Vector3.zero;
			Vector2 uvMid = Vector2.zero;
			Color cMid = Color.clear;
			for (int i = 0; i < loop.Count; i++)
			{
				mid += verts[loop[i]];
				if (hasUv) uvMid += uvList[loop[i]];
				if (hasC) cMid += cList[loop[i]];
			}
			mid /= loop.Count;
			uvMid /= loop.Count;
			cMid /= loop.Count;
			// the cap goes round against the rim's kept triangles (b, a, middle): it faces out of the hole
			Vector3 faces = Vector3.zero;
			for (int i = 0; i < loop.Count; i++)
			{
				Vector3 a = verts[loop[i]];
				Vector3 b = verts[loop[(i + 1) % loop.Count]];
				faces += Vector3.Cross(b - mid, a - mid);
			}
			faces = faces.sqrMagnitude > 1e-12f ? faces.normalized : Vector3.up;
			int centre = vList.Count;
			vList.Add(mid);
			if (hasN) nList.Add(faces);
			if (hasT) tList.Add(new Vector4(1f, 0f, 0f, 1f));
			if (hasUv) uvList.Add(uvMid);
			if (hasC) cList.Add(cMid);
			wList.Add(LeastCut(weights, headWeight, loop));
			for (int i = 0; i < loop.Count; i++)
			{
				int a = loop[i];
				int b = loop[(i + 1) % loop.Count];
				kept[sub].Add(b);
				kept[sub].Add(a);
				kept[sub].Add(centre);
			}
		}

		Mesh mesh = UnityEngine.Object.Instantiate<Mesh>(src);
		mesh.name = src.name + "_FirstPerson";
		int added = vList.Count - before;
		if (added > 0)
		{
			List<Shape> shapes = Shapes(src, added);
			List<Vector4>[] more = new List<Vector4>[8];
			for (int ch = 1; ch < 8; ch++)
			{
				List<Vector4> uv = new List<Vector4>();
				src.GetUVs(ch, uv);
				if (uv.Count == before)
				{
					for (int i = 0; i < added; i++)
					{
						uv.Add(Vector4.zero);
					}
					more[ch] = uv;
				}
			}
			mesh.ClearBlendShapes();
			for (int sub = 0; sub < subs; sub++)
			{
				mesh.SetTriangles(new int[0], sub);
			}
			if (vList.Count > 65535)
			{
				mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
			}
			mesh.SetVertices(vList);
			if (hasN) mesh.SetNormals(nList);
			if (hasT) mesh.SetTangents(tList);
			if (hasUv) mesh.SetUVs(0, uvList);
			if (hasC) mesh.SetColors(cList);
			for (int ch = 1; ch < 8; ch++)
			{
				if (more[ch] != null)
				{
					mesh.SetUVs(ch, more[ch]);
				}
			}
			mesh.boneWeights = wList.ToArray();
			mesh.bindposes = src.bindposes;
			for (int s = 0; s < shapes.Count; s++)
			{
				Shape shape = shapes[s];
				for (int f = 0; f < shape.weights.Count; f++)
				{
					mesh.AddBlendShapeFrame(shape.name, shape.weights[f], shape.dv[f], shape.dn[f], shape.dt[f]);
				}
			}
		}
		for (int sub = 0; sub < subs; sub++)
		{
			mesh.SetTriangles(kept[sub], sub);
		}
		mesh.RecalculateBounds();
		return mesh;
	}

	private sealed class Shape
	{
		public string name;
		public readonly List<float> weights = new List<float>();
		public readonly List<Vector3[]> dv = new List<Vector3[]>();
		public readonly List<Vector3[]> dn = new List<Vector3[]>();
		public readonly List<Vector3[]> dt = new List<Vector3[]>();
	}

	private static bool IsCut(bool[] isCut, int bone)
	{
		return bone >= 0 && bone < isCut.Length && isCut[bone];
	}

	private static void AddEdge(Dictionary<long, int> edges, Dictionary<long, int> subs, int a, int b, int sub)
	{
		long k = Key(a, b);
		int n;
		edges.TryGetValue(k, out n);
		edges[k] = n + 1;
		if (!subs.ContainsKey(k))
		{
			subs[k] = sub;
		}
	}

	// The rim's skinning at its least cut vertex (the neck's, not the head's).
	private static BoneWeight LeastCut(BoneWeight[] weights, float[] headWeight, List<int> loop)
	{
		int best = loop[0];
		for (int i = 1; i < loop.Count; i++)
		{
			if (headWeight[loop[i]] < headWeight[best])
			{
				best = loop[i];
			}
		}
		return weights[best];
	}

	// The source's blend shapes, each frame's deltas lengthened by `added` vertices that don't move.
	private static List<Shape> Shapes(Mesh src, int added)
	{
		List<Shape> all = new List<Shape>();
		int n = src.vertexCount;
		for (int s = 0; s < src.blendShapeCount; s++)
		{
			Shape shape = new Shape();
			shape.name = src.GetBlendShapeName(s);
			for (int f = 0; f < src.GetBlendShapeFrameCount(s); f++)
			{
				Vector3[] dv = new Vector3[n];
				Vector3[] dn = new Vector3[n];
				Vector3[] dt = new Vector3[n];
				src.GetBlendShapeFrameVertices(s, f, dv, dn, dt);
				Array.Resize(ref dv, n + added);
				Array.Resize(ref dn, n + added);
				Array.Resize(ref dt, n + added);
				shape.weights.Add(src.GetBlendShapeFrameWeight(s, f));
				shape.dv.Add(dv);
				shape.dn.Add(dn);
				shape.dt.Add(dt);
			}
			all.Add(shape);
		}
		return all;
	}

	// An edge's key (from a to b).
	private static long Key(int a, int b)
	{
		return ((long)a << 32) | (uint)b;
	}
}
