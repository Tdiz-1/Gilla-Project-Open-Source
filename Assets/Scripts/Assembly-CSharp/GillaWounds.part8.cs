// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// This file: the crater wall mesh (Crater / PutCrater), which bones a wound bends with, knocked-out eyes,
// opening a body for wounds (the wounded material copies), the neck/arm "caps" material, and the bone/gut
// pieces shown inside a wound.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaWounds
{
	// The crater wall: a 27 x 57 ring sphere (26 rings, 56 steps round, seam repeated), pushed out by random
	// spikes near the mouth, stretched along the wound, plus up to 9 lumps of flesh in it. Runs off the main
	// thread (OnItsWay), so it only reads the CraterIn.
	private static CraterOut Crater(CraterIn c)
	{
		Vector3 middle = c.middle;
		Vector3 axis = c.axis;
		Vector3 side = c.side;
		Vector3 openingAt = c.openingAt;
		Vector3 side2 = c.side2;
		float radius = c.radius;
		float length = c.length;
		float shape = c.shape;
		float thin = c.thin;

		System.Random rng = new System.Random(
			Mathf.RoundToInt(middle.x * 5000f) * 73 +
			Mathf.RoundToInt(middle.y * 5000f) * 179 +
			Mathf.RoundToInt(middle.z * 5000f) * 283);
		Func<Vector3, float> inSkin = UnderSkinAlong(c.skin, openingAt, axis, side, side2, radius, c.pocket);
		Vector4 cut = c.cut;
		Func<Vector3, float> depthOf;
		if ((cut - Vector4.zero).sqrMagnitude < 1e-10f)
		{
			depthOf = inSkin;
		}
		else
		{
			// past the cut plane (a sawn-off limb) there's no flesh
			depthOf = p =>
			{
				if (p.x * cut.x + p.y * cut.y + p.z * cut.z > cut.w)
				{
					return -1f;
				}
				return inSkin(p);
			};
		}

		float turnPhoto = R() * Mathf.PI;
		turnPhoto += turnPhoto;
		Vector2 shiftPhoto;
		shiftPhoto.x = R();
		shiftPhoto.y = R();

		List<Vector3> verts = new List<Vector3>();
		List<Vector2> skinDepth = new List<Vector2>();
		List<Vector2> uv = new List<Vector2>();
		List<int> faces = new List<int>();

		var spikes = new (Vector3 way, float wide, float tall)[44];
		for (int i = 0; i < spikes.Length; i++)
		{
			float down = Mathf.Clamp01(R()) * 1.5f - 0.5f;
			float round = R() * Mathf.PI;
			round += round;
			Vector3 dir = Way(down, round).normalized;
			float wide = Mathf.Clamp01(R());
			float tall = Mathf.Clamp01(R());
			spikes[i] = (dir, wide * 0.12f + 0.04f, tall * 0.08f + 0.02f);
		}

		for (int ring = 0; ring <= 26; ring++)
		{
			float h = Mathf.Cos(ring * Mathf.PI / 26f);
			float s = Mathf.Clamp01((h - 0.12f) / 0.4f);
			float fall = s * (s * 3f) - s * (s * (s + s));
			fall = fall + (1f - fall) * 0f;
			for (int j = 0; j <= 56; j++)
			{
				Vector3 way = Way(h, j * 6.2831855f / 56f);
				Vector3 n = way.normalized;
				float r = 1.02f;
				// a squashed (thin) wound gets no spikes
				if (fall > 0f && !(thin > 1f))
				{
					for (int k = 0; k < spikes.Length; k++)
					{
						float d = (Vector3.Dot(n, spikes[k].way) - 1f) / spikes[k].wide;
						if (d > -7f)
						{
							r += Mathf.Exp(d) * (fall * spikes[k].tall);
						}
					}
				}
				float along = Vector3.Dot(way, axis) * (length - 1f);
				Vector3 p = middle + (way + axis * along) * (r * radius);
				verts.Add(p);
				skinDepth.Add(new Vector2(Down(p), depthOf(p)));
				uv.Add(shiftPhoto);
			}
		}

		int row = 0;
		for (int ring = 0; ring < 26; ring++)
		{
			for (int j = 0; j < 56; j++)
			{
				int i0 = row + j;
				int i2 = i0 + 57;
				// only the quads where some corner is still in (or near) the flesh
				if (skinDepth[i0].y >= -0.1f || skinDepth[i0 + 1].y >= -0.1f || skinDepth[i2].y >= -0.1f || !(skinDepth[row + j + 58].y < -0.1f))
				{
					faces.Add(i0);
					faces.Add(row + j + 1);
					faces.Add(i2);
					faces.Add(row + j + 1);
					faces.Add(row + j + 58);
					faces.Add(i2);
				}
			}
			row += 57;
		}

		Vector3[] lump = c.lump;
		if (lump != null && !(thin > 1f))
		{
			int[] tris = c.lumpTris;
			for (int i = 0; i < 9; i++)
			{
				float ang = (i * 2.4f + R()) % 6.2831855f;
				float t = Mathf.Clamp01((R() + i) / 9f);
				Vector3 way = Way(t * 0.75f + 0.05f, ang);
				float along = Vector3.Dot(way, axis) * (length - 1f);
				Vector3 at = middle + (way + axis * along) * (radius * 1.02f);
				if (depthOf(at) < 0.04f)
				{
					continue;
				}
				float size = radius * (Mathf.Clamp01(R()) * 0.33f + 0.22f);
				float rx = R();
				float ry = R();
				float rz = R();
				Quaternion turn = Quaternion.Euler(rx * 360f, ry * 360f, rz * 360f);
				int baseIndex = verts.Count;
				for (int k = 0; k < lump.Length; k++)
				{
					Vector3 p = at + turn * (lump[k] * size);
					verts.Add(p);
					skinDepth.Add(new Vector2(Down(p), depthOf(p)));
					uv.Add(Photo(p));
				}
				for (int k = 0; k < tris.Length; k++)
				{
					faces.Add(tris[k] + baseIndex);
				}
			}
		}

		List<Vector4> opening = new List<Vector4>(verts.Count);
		List<Vector3> wayOut = new List<Vector3>(verts.Count);
		for (int i = 0; i < verts.Count; i++)
		{
			opening.Add(new Vector4(openingAt.x, openingAt.y, openingAt.z, radius));
			wayOut.Add(-axis);
		}

		CraterOut o = new CraterOut();
		o.verts = verts;
		o.wayOut = wayOut;
		o.uv = uv;
		o.skinDepth = skinDepth;
		o.opening = opening;
		o.faces = faces;
		o.bends = c.places != null ? Bends(c.places, verts) : null;
		return o;

		float R()
		{
			return (float)rng.NextDouble();
		}

		float Wobble(float round)
		{
			return WobbleOf(round, shape);
		}

		// a point on the unit crater: "down" along the axis (1 = the mouth), "round" about it; the side2 way is
		// squashed by thin
		Vector3 Way(float down, float round)
		{
			float across = Mathf.Sqrt(Mathf.Max(0f, 1f - down * down));
			float sin = Mathf.Sin(round);
			float cos = Mathf.Cos(round);
			Vector3 sideways = side * cos + side2 * (sin / thin);
			return sideways * (across * Wobble(round)) + axis * down;
		}

		Vector2 Photo(Vector3 p)
		{
			float a = (p.x + p.y * 0.7f) * 5f;
			float b = (p.z + p.y * -0.5f) * 5f;
			float sin = Mathf.Sin(turnPhoto);
			float cos = Mathf.Cos(turnPhoto);
			return new Vector2(shiftPhoto.x + (a * cos - b * sin), shiftPhoto.y + (a * sin + b * cos));
		}

		float Down(Vector3 p)
		{
			return Mathf.Clamp01((Vector3.Dot(p - middle, axis) + radius * 0.12f * length) / (radius * 1.12f * length));
		}
	}

	// Main thread: makes the crater wall's mesh and object on the wound's bone (slot c.w).
	private bool PutCrater(CraterIn c, CraterOut o)
	{
		GillaGoreAssets a = Assets;
		if (a == null)
		{
			return false;
		}
		if (c.bone == null)
		{
			return false;
		}
		int w = c.w;
		Mesh mesh = new Mesh();
		mesh.name = "Gore_Wall";
		mesh.SetVertices(o.verts);
		mesh.SetUVs(0, o.uv);
		mesh.SetUVs(1, o.opening);
		mesh.SetUVs(2, o.skinDepth);
		mesh.SetUVs(3, o.wayOut);
		List<Vector2> bends = o.bends;
		if (bends == null)
		{
			bends = new List<Vector2>(new Vector2[o.verts.Count]);
		}
		mesh.SetUVs(4, bends);
		mesh.SetTriangles(o.faces, 0);
		mesh.RecalculateNormals();
		Vector3[] normals = mesh.normals;
		// the seam: first and last of each ring share a normal
		for (int i0 = 0; i0 <= 1482; i0 += 57)
		{
			Vector3 sum = normals[i0] + normals[i0 + 56];
			Vector3 n = sum.magnitude > 1e-5f ? sum / sum.magnitude : Vector3.zero;
			normals[i0 + 56] = n;
			normals[i0] = n;
		}
		// the two poles: one normal each
		int[] poles = new int[2];
		poles[1] = 26;
		for (int p = 0; p < poles.Length; p++)
		{
			int start = poles[p] * 57;
			if (normals.Length - start <= 56)
			{
				continue;
			}
			Vector3 sum = Vector3.zero;
			for (int k = 0; k < 57; k++)
			{
				sum += normals[start + k];
			}
			Vector3 n = sum.magnitude > 1e-5f ? sum / sum.magnitude : Vector3.zero;
			for (int k = 0; k < 57; k++)
			{
				normals[start + k] = n;
			}
		}
		mesh.normals = normals;
		mesh.RecalculateBounds();
		Mesh shown = ShortOfCut(c.section, mesh);
		wallMeshes.Add(shown);
		if (walls[w] != null)
		{
			if (pieces.Exists(x => x.go == walls[w]))
			{
				walls[w].transform.SetParent(null, true);
				walls[w].SetActive(false);
				UnityEngine.Object.Destroy(walls[w]);
			}
		}
		if (wallMat == null)
		{
			Material m = new Material(a.lump);
			m.name = a.lump.name + "_Here";
			wallMat = m;
		}
		GameObject go = new GameObject("GoreBone_Wall");
		Component layerFrom = (skins.Length != 0 && skins[0] != null) ? (Component)skins[0] : this;
		go.layer = layerFrom.gameObject.layer;
		go.transform.SetParent(c.bone, false);
		go.transform.SetLocalPositionAndRotation(new Vector3(c.bind.m03, c.bind.m13, c.bind.m23), c.bind.rotation);
		go.transform.localScale = c.bind.lossyScale;
		MeshFilter filter = go.AddComponent<MeshFilter>();
		filter.sharedMesh = shown;
		MeshRenderer renderer = go.AddComponent<MeshRenderer>();
		renderer.sharedMaterial = wallMat;
		renderer.shadowCastingMode = ShadowCastingMode.Off;
		if (c.other != null)
		{
			GillaWoundBend bend = go.AddComponent<GillaWoundBend>();
			bend.other = c.other;
			bend.bind = c.otherBind;
			bend.Bend();
		}
		pieces.Add((go, c.section));
		walls[w] = go;
		return true;
	}

	// Which two bones the skin near "at" (within reach) is weighted to. The strongest becomes bone/bind; the second
	// (if it has at least 4% of the weight) is returned, with places sampling how far each point goes with it.
	private Transform BendsWith(GoreSection section, Vector3 at, float reach, ref Transform bone, ref Matrix4x4 bind, out Matrix4x4 otherBind, out List<(Vector3 at, float share)> places)
	{
		otherBind = default(Matrix4x4);
		places = null;
		Dictionary<Transform, float> says = new Dictionary<Transform, float>();
		List<(Vector3 at, BoneWeight w, Transform[] by)> found = new List<(Vector3 at, BoneWeight w, Transform[] by)>();
		float reach2 = reach * reach;
		foreach (var (skin, mesh, mats) in whole)
		{
			if (TornSkin(skin))
			{
				continue;
			}
			Vector3[] verts = Vertices(mesh);
			if (!boneWeights.TryGetValue(mesh, out BoneWeight[] weights))
			{
				weights = mesh.boneWeights;
				boneWeights[mesh] = weights;
			}
			if (weights == null || verts == null || weights.Length != verts.Length)
			{
				continue;
			}
			Transform[] by = skin.bones;
			int[] pts = SkinPoints(mesh, mats);
			if (pts == null)
			{
				continue;
			}
			for (int k = 0; k < pts.Length; k++)
			{
				int i = pts[k];
				if (i >= verts.Length)
				{
					continue;
				}
				if ((verts[i] - at).sqrMagnitude > reach2)
				{
					continue;
				}
				if (fitted != null)
				{
					byte[] sectionOf = fitted.sectionOf;
					if (sectionOf == null || i >= sectionOf.Length || sectionOf[i] != (byte)section)
					{
						continue;
					}
				}
				BoneWeight bw = weights[i];
				found.Add((verts[i], bw, by));
				Say(by, bw.boneIndex0, bw.weight0);
				Say(by, bw.boneIndex1, bw.weight1);
				Say(by, bw.boneIndex2, bw.weight2);
				Say(by, bw.boneIndex3, bw.weight3);
			}
		}

		float total = 0f;
		Transform best = null;
		Transform other = null;
		float bestW = 0f;
		float otherW = 0f;
		foreach (KeyValuePair<Transform, float> kv in says)
		{
			total += kv.Value;
			if (kv.Value > bestW)
			{
				other = best;
				otherW = bestW;
				best = kv.Key;
				bestW = kv.Value;
			}
			else if (kv.Value > otherW)
			{
				other = kv.Key;
				otherW = kv.Value;
			}
		}

		if (best != null && bones.TryGetValue(best.name, out var entry))
		{
			bone = entry.bone;
			bind = entry.bind;
		}
		if (other == null || otherW < total * 0.04f)
		{
			return null;
		}
		if (!bones.TryGetValue(other.name, out var entry2))
		{
			return null;
		}
		otherBind = entry2.bind;
		places = new List<(Vector3 at, float share)>(128);
		int step = Mathf.Max(1, found.Count / 128);
		for (int i = 0; i < found.Count; i += step)
		{
			var f = found[i];
			float toOther = Of(other, f.w, f.by);
			float toBest = Of(best, f.w, f.by);
			float sum = toOther + toBest;
			if (sum > 0f)
			{
				places.Add((f.at, toOther / sum));
			}
		}
		return other;

		void Say(Transform[] by, int b, float much)
		{
			if (much <= 0f || by == null || b >= by.Length || by[b] == null)
			{
				return;
			}
			says.TryGetValue(by[b], out float had);
			says[by[b]] = had + much;
		}

		static float Of(Transform t, BoneWeight w, Transform[] by)
		{
			float much = 0f;
			if (by == null)
			{
				return much;
			}
			if (w.boneIndex0 < by.Length && by[w.boneIndex0] == t) much += w.weight0;
			if (w.boneIndex1 < by.Length && by[w.boneIndex1] == t) much += w.weight1;
			if (w.boneIndex2 < by.Length && by[w.boneIndex2] == t) much += w.weight2;
			if (w.boneIndex3 < by.Length && by[w.boneIndex3] == t) much += w.weight3;
			return much;
		}
	}

	// Per wall vertex: how far it goes with the other bone, by inverse-distance^4 weighting of the sampled places.
	private static List<Vector2> Bends(List<(Vector3 at, float share)> places, List<Vector3> verts)
	{
		List<Vector2> result = new List<Vector2>(verts.Count);
		foreach (Vector3 v in verts)
		{
			float sum = 0f;
			float total = 0f;
			foreach (var p in places)
			{
				float d = (p.at - v).sqrMagnitude + 1e-07f;
				float w = 1f / (d * d);
				total += w;
				sum += p.share * w;
			}
			float share = sum / total;
			if (total <= 0f)
			{
				share = 0f;
			}
			result.Add(new Vector2(share, 0f));
		}
		return result;
	}

	// A head wound that reaches an eye: the eye is scaled to nothing (kept in eyesOut, to put back).
	private void KnockOutEyes(GoreSection section, int wound)
	{
		if (section != GoreSection.Head)
		{
			return;
		}
		string[] names = new string[2] { "eye_L", "eye_R" };
		for (int i = 0; i < names.Length; i++)
		{
			if (!bones.TryGetValue(names[i], out var entry))
			{
				continue;
			}
			if (entry.bone == null)
			{
				continue;
			}
			bool already = false;
			foreach (var e in eyesOut)
			{
				already |= e.eye == entry.bone;
			}
			if (already)
			{
				continue;
			}
			Vector3 p = entry.bind.inverse.MultiplyPoint3x4(Vector3.zero);
			if (OutOf(p, wound) > 1.25f)
			{
				continue;
			}
			ApeFace face = entry.bone.GetComponentInParent<ApeFace>();
			Vector3 scale = face != null ? face.Unswelled(entry.bone) : entry.bone.localScale;
			eyesOut.Add((entry.bone, scale));
			entry.bone.localScale = Vector3.zero;
		}
	}

	// First wound on this body: every skin gets the wounded copies of its materials (the caps material is kept as
	// it is but told the wounds too), and a mesh that carries its rest pose in uv3/uv2 (Carrying).
	private void Open()
	{
		if (hurt)
		{
			return;
		}
		hurt = true;
		GillaGoreAssets a = Assets;
		if (skins == null)
		{
			return;
		}
		for (int s = 0; s < skins.Length; s++)
		{
			SkinnedMeshRenderer skin = skins[s];
			if (skin == null)
			{
				continue;
			}
			if (skin.sharedMesh == null)
			{
				continue;
			}
			Material[] mats = skin.sharedMaterials;
			whole.Add((skin, skin.sharedMesh, mats));
			Material[] now = new Material[mats.Length];
			for (int i = 0; i < mats.Length; i++)
			{
				now[i] = mats[i];
				if (a == null || a.wound == null)
				{
					continue;
				}
				if (mats[i] == null)
				{
					continue;
				}
				if (IsCaps(mats[i]))
				{
					if (!skinMats.Contains(mats[i]))
					{
						skinMats.Add(mats[i]);
					}
					continue;
				}
				if (!wounded.TryGetValue(mats[i], out Material copy))
				{
					Material key = mats[i];
					copy = fitted != null ? MonsterCopy(key) : WoundedCopy(key);
					wounded[key] = copy;
					skinMats.Add(copy);
				}
				now[i] = copy;
			}
			skin.sharedMaterials = now;
			Bounds bounds = skin.localBounds;
			skin.sharedMesh = Carrying(skin.sharedMesh);
			if (fitted != null)
			{
				skin.localBounds = bounds;
			}
		}
	}

	// A monster's wounded material: the monster's own wound shader, with the look of the material it replaces.
	private Material MonsterCopy(Material from)
	{
		Material m = new Material(fitted.wound);
		m.name = from.name + "_Wounded";
		m.mainTexture = from.mainTexture;
		m.mainTextureScale = from.mainTextureScale;
		m.mainTextureOffset = from.mainTextureOffset;
		if (from.HasProperty("_BaseColor"))
		{
			m.SetColor("_BaseColor", from.GetColor("_BaseColor"));
		}
		if (from.HasProperty("_Smoothness"))
		{
			m.SetFloat("_Smoothness", from.GetFloat("_Smoothness"));
		}
		if (from.HasProperty("_Metallic"))
		{
			m.SetFloat("_Metallic", from.GetFloat("_Metallic"));
		}
		m.SetFloat("_SmoothFromAlpha", from.IsKeywordEnabled("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A") ? 1f : 0f);
		if (from.IsKeywordEnabled("_NORMALMAP") && from.HasProperty("_BumpMap") && from.GetTexture("_BumpMap") != null)
		{
			m.SetTexture("_BumpMap", from.GetTexture("_BumpMap"));
			m.SetFloat("_BumpScale", from.GetFloat("_BumpScale"));
			m.SetFloat("_UseBump", 1f);
		}
		if (from.IsKeywordEnabled("_EMISSION") && from.HasProperty("_EmissionColor"))
		{
			if (from.GetTexture("_EmissionMap") != null)
			{
				m.SetTexture("_EmissionMap", from.GetTexture("_EmissionMap"));
			}
			m.SetColor("_EmissionColor", from.GetColor("_EmissionColor"));
		}
		for (int i = 0; i < armOff.Length; i++)
		{
			if (armOff[i])
			{
				m.SetFloat(i == 2 ? OffLId : OffRId, 1f);
			}
		}
		return m;
	}

	// The material a wounded copy was made from (or m itself).
	public Material Unwounded(Material m)
	{
		foreach (KeyValuePair<Material, Material> kv in wounded)
		{
			if (kv.Value == m)
			{
				return kv.Key;
			}
		}
		return m;
	}

	// An ape's wounded material: a copy of the gore assets' wound material with the ape's fur look.
	internal static Material WoundedCopy(Material from)
	{
		Material m = new Material(Assets.wound);
		m.name = from.name + "_Wounded";
		m.mainTexture = from.mainTexture;
		if (from.HasProperty("_BaseColor"))
		{
			m.SetColor("_BaseColor", from.GetColor("_BaseColor"));
		}
		if (from.HasProperty("_Smoothness"))
		{
			m.SetFloat("_Smoothness", from.GetFloat("_Smoothness"));
		}
		m.SetFloat("_EdgeWidth", from.HasProperty("_EdgeWidth") ? from.GetFloat("_EdgeWidth") : 0.001f);
		if (from.HasProperty("_OutlineColor"))
		{
			m.SetColor("_OutlineColor", from.GetColor("_OutlineColor"));
		}
		if (from.HasProperty("_RimSide"))
		{
			m.SetVector("_RimSide", from.GetVector("_RimSide"));
		}
		if (from.HasProperty("_RimReach"))
		{
			m.SetFloat("_RimReach", from.GetFloat("_RimReach"));
		}
		return m;
	}

	// A copy of a skin mesh that carries its own rest positions (uv3) and normals (uv2), so the wound shader can
	// place wounds in body space. One copy per mesh, shared.
	private static Mesh Carrying(Mesh m)
	{
		if (m == null)
		{
			return m;
		}
		if (carriedCopies.Contains(m))
		{
			return m;
		}
		if (carrying.TryGetValue(m, out Mesh made) && made != null)
		{
			return made;
		}
		// an unreadable mesh can still be copied if its vertices were handed over earlier (Know)
		if (!m.isReadable && !vertices.ContainsKey(m))
		{
			return m;
		}
		made = UnityEngine.Object.Instantiate(m);
		made.name = m.name;
		made.SetUVs(3, Vertices(m));
		made.SetUVs(2, Normals(m));
		carrying[m] = made;
		carriedCopies.Add(made);
		return made;
	}

	// The mesh, made to carry its rest pose if it doesn't yet (see Carrying).
	internal static Mesh SaysWhere(Mesh m)
	{
		if (m == null)
		{
			return m;
		}
		if (m.HasVertexAttribute(VertexAttribute.TexCoord3))
		{
			return m;
		}
		if (!m.isReadable && !vertices.ContainsKey(m))
		{
			return m;
		}
		return Carrying(m);
	}

	// The caps material closes the neck / arm sockets of a torn-off part.
	internal static bool IsCaps(Material m)
	{
		return m != null && m.HasProperty(CapJointsId) && m.GetFloat(CapJointsId) > 0.5f;
	}

	internal static void CapsOpen(Material caps, int open)
	{
		if (caps == null || !caps.HasProperty(CapsOpenId))
		{
			return;
		}
		if (caps.GetFloat(CapsOpenId) == open)
		{
			return;
		}
		caps.SetFloat(CapsOpenId, open);
	}

	internal static Material CapCopy(Material flesh, SkinnedMeshRenderer skin)
	{
		GillaGoreAssets a = Assets;
		if (flesh == null || skin == null || a == null || a.wound == null)
		{
			return null; // RECOVERY: unsure — the value returned on this early-out is unresolved in the ISIL
		}
		Material m = WoundedCopy(flesh);
		m.name = flesh.name + "_Caps";
		m.SetFloat(CapJointsId, 1f);
		m.SetFloat(CapsOpenId, 0f);
		CapJoints(skin, out Vector3 neck, out Vector3 left, out Vector3 right);
		m.SetVector(CapNeckId, neck);
		m.SetVector(CapLId, left);
		m.SetVector(CapRId, right);
		return m;
	}

	// Where the neck and the two shoulder joints are, in the skin's mesh space (far away if not found).
	private static void CapJoints(SkinnedMeshRenderer skin, out Vector3 neck, out Vector3 left, out Vector3 right)
	{
		Vector3 far = Vector3.one * 10000f;
		right = far;
		left = far;
		neck = far;
		Mesh mesh = skin.sharedMesh;
		if (mesh == null)
		{
			return;
		}
		Matrix4x4[] binds = mesh.bindposes;
		Transform[] by = skin.bones;
		if (binds == null || by == null || by.Length < 1)
		{
			return;
		}
		for (int i = 0; i < by.Length && i < binds.Length; i++)
		{
			if (by[i] == null)
			{
				continue;
			}
			Vector3 at = binds[i].inverse.MultiplyPoint3x4(Vector3.zero);
			string name = by[i].name;
			// The neck cap's joint is the "head" bone.
			if (name == "head")
			{
				neck = at;
			}
			else if (name == "upperarm_L")
			{
				left = at;
			}
			else if (name == "upperarm_R")
			{
				right = at;
			}
		}
	}

	// The points of the caps submesh (the last one, when its material name contains "Flesh").
	private static int[] CapPoints(Mesh mesh, Material[] mats)
	{
		if (mesh == null)
		{
			return null;
		}
		int sub = mesh.subMeshCount - 1;
		if (mats == null || sub < 1)
		{
			return null;
		}
		if (sub >= mats.Length)
		{
			return null;
		}
		if (mats[sub] == null)
		{
			return null;
		}
		string name = mats[sub].name;
		if (name == null || !name.Contains("Flesh"))
		{
			return null;
		}
		return new HashSet<int>(mesh.GetTriangles(sub)).ToArray();
	}

	// Cap points moved from "were" to "now" are pulled back toward where they were by as much as keeps them on
	// their nearest joint's side.
	private static void KeepToJoints(SkinnedMeshRenderer skin, int[] caps, Vector3[] were, Vector3[] now)
	{
		CapJoints(skin, out Vector3 neck, out Vector3 left, out Vector3 right);
		if (caps == null || caps.Length < 1)
		{
			return;
		}
		Vector3[] joints = new Vector3[3] { neck, left, right };
		for (int i = 0; i < caps.Length; i++)
		{
			if (i >= were.Length || caps[i] >= now.Length)
			{
				break;
			}
			Vector3 a = were[i];
			Vector3 b = now[caps[i]];
			if ((a - b).sqrMagnitude < 1e-10f)
			{
				continue;
			}
			float d0 = (a - neck).sqrMagnitude;
			float d1 = (a - left).sqrMagnitude;
			float d2 = (a - right).sqrMagnitude;
			Vector3 own;
			if (d0 <= d1 && d0 <= d2)
			{
				own = neck;
			}
			else if (d1 <= d2)
			{
				own = left;
			}
			else
			{
				own = right;
			}
			float[] stays = new float[3];
			for (int k = 0; k < 3; k++)
			{
				stays[k] = StaysNear(a, b, own, joints[k]);
			}
			float t = stays[0];
			for (int k = 1; k < stays.Length; k++)
			{
				if (stays[k] < t)
				{
					t = stays[k];
				}
			}
			if (t >= 1f)
			{
				continue;
			}
			now[caps[i]] = a + (b - a) * Mathf.Clamp01(t);
		}
	}

	// How far along a -> b a point can go and still be nearer its own joint than the other one (1 = all the way).
	private static float StaysNear(Vector3 a, Vector3 b, Vector3 own, Vector3 other)
	{
		if ((own - other).sqrMagnitude < 1e-10f)
		{
			return 1f;
		}
		float atB = (b - other).sqrMagnitude - (b - own).sqrMagnitude;
		if (atB > 1e-5f)
		{
			return 1f;
		}
		float atA = (a - other).sqrMagnitude - (a - own).sqrMagnitude;
		float t = atA / Mathf.Max(atA - atB, 1e-9f) * 0.95f;
		if (t < 0f)
		{
			return 0f;
		}
		if (t > 1f)
		{
			return 1f;
		}
		return t;
	}

	// A caps material put on this (opened) body: it's told the wounds, kerfs and carve like the skins are.
	internal void TakeCaps(Material caps)
	{
		if (!hurt)
		{
			return;
		}
		if (caps == null)
		{
			return;
		}
		if (skinMats.Contains(caps))
		{
			return;
		}
		skinMats.Add(caps);
		Uniforms();
		KerfUniforms();
		CarveUniforms();
		for (int i = 0; i < armOff.Length; i++)
		{
			if (armOff[i])
			{
				caps.SetFloat(i == 2 ? OffLId : OffRId, 1f);
			}
		}
	}

	internal bool IsHurt => hurt;

	// Copies the wounds, kerfs and carve field from the skin material that shares the caps' shader onto the caps.
	internal static void WoundsFrom(Material caps, Material[] mats)
	{
		if (mats == null || !IsCaps(caps) || mats.Length < 1)
		{
			return;
		}
		Material from = null;
		for (int i = 0; i < mats.Length; i++)
		{
			Material m = mats[i];
			if (m == null || m == caps || IsCaps(m))
			{
				continue;
			}
			if (m.shader != caps.shader)
			{
				continue;
			}
			from = m;
			break;
		}
		if (from == null)
		{
			return;
		}
		for (int w = 0; w < 6; w++)
		{
			caps.SetVector(WoundIds[w], from.GetVector(WoundIds[w]));
			caps.SetVector(AxisIds[w], from.GetVector(AxisIds[w]));
			caps.SetVector(SideIds[w], from.GetVector(SideIds[w]));
			for (int k = 0; k < 3; k++)
			{
				caps.SetVector(SpotIds[w * 3 + k], from.GetVector(SpotIds[w * 3 + k]));
			}
		}
		for (int k = 0; k < 2; k++)
		{
			caps.SetVector(KerfCIds[k], from.GetVector(KerfCIds[k]));
			caps.SetVector(KerfNIds[k], from.GetVector(KerfNIds[k]));
			caps.SetVector(KerfDIds[k], from.GetVector(KerfDIds[k]));
		}
		caps.SetTexture(CarveFieldId, from.GetTexture(CarveFieldId));
		caps.SetVector(CarveMinId, from.GetVector(CarveMinId));
		caps.SetVector(CarveSizeId, from.GetVector(CarveSizeId));
	}

	// Clears every wound, kerf, rip and arm-off from a material.
	private static void Unwound(Material m)
	{
		if (m == null)
		{
			return;
		}
		for (int w = 0; w < 6; w++)
		{
			m.SetVector(WoundIds[w], Vector4.zero);
			m.SetVector(AxisIds[w], new Vector4(0f, 0f, 1f, 1f));
			m.SetVector(SideIds[w], new Vector4(1f, 0f, 0f, 0f));
			for (int k = 0; k < 3; k++)
			{
				m.SetVector(SpotIds[w * 3 + k], Vector4.zero);
			}
		}
		for (int k = 0; k < 2; k++)
		{
			m.SetVector(KerfCIds[k], Vector4.zero);
			m.SetVector(KerfNIds[k], new Vector4(1f, 0f, 0f, 0f));
			m.SetVector(KerfDIds[k], new Vector4(0f, 0f, 1f, 0f));
		}
		// RECOVERY: unsure — the ISIL loses these vector constants (axis/side/kerf defaults are the ones the
		// rest of the code uses for "no wound"); zero carve size = no carve
		m.SetVector(CarveSizeId, Vector4.zero);
		m.SetFloat(RipOnId, 0f);
		m.SetFloat(OffLId, 0f);
		m.SetFloat(OffRId, 0f);
	}

	// The bone and gut meshes inside a section, shown (hidden until a wound breaks into them) on their bones.
	private void ShowInside(GoreSection section)
	{
		GillaGoreAssets a = Assets;
		if (a == null || a.pieces == null)
		{
			return;
		}
		if (showing[(int)section])
		{
			return;
		}
		showing[(int)section] = true;
		Component layerFrom = (skins != null && skins.Length != 0 && skins[0] != null) ? (Component)skins[0] : this;
		int layer = layerFrom.gameObject.layer;
		bool armGone = fitted != null && armOff[(int)section];
		GillaGoreAssets.Piece[] list = fitted != null ? fitted.pieces : a.pieces;
		if (list == null || list.Length < 1)
		{
			return;
		}
		for (int i = 0; i < list.Length; i++)
		{
			GillaGoreAssets.Piece p = list[i];
			if (p == null)
			{
				continue;
			}
			if (p.section != section)
			{
				continue;
			}
			if (p.mesh == null)
			{
				continue;
			}
			if (!bones.TryGetValue(p.bone, out var entry))
			{
				continue;
			}
			// with the forearm sawn off, its pieces aren't shown
			if (armGone && p.bone != null && p.bone.StartsWith("lowerarm"))
			{
				continue;
			}
			bool isBone = p.material == a.bone;
			GameObject go = new GameObject("GoreBone_" + p.mesh.name);
			go.layer = layer;
			if (isBone)
			{
				if (boneMat == null)
				{
					Material mat = new Material(a.bone);
					mat.name = a.bone.name + "_Here";
					boneMat = mat;
				}
			}
			else if (gutMat == null)
			{
				Material mat = new Material(p.material);
				mat.name = p.material.name + "_Here";
				gutMat = mat;
			}
			go.transform.SetParent(entry.bone, false);
			go.transform.SetLocalPositionAndRotation(new Vector3(entry.bind.m03, entry.bind.m13, entry.bind.m23), entry.bind.rotation);
			go.transform.localScale = entry.bind.lossyScale;
			MeshFilter filter = go.AddComponent<MeshFilter>();
			filter.sharedMesh = p.mesh;
			MeshRenderer renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = isBone ? boneMat : gutMat;
			renderer.enabled = false;
			Broken b = new Broken();
			b.filter = filter;
			b.whole = p.mesh;
			b.gone = p.gone;
			b.thick = isBone ? 0.0045f : 0f;
			b.section = section;
			if (armGone)
			{
				b.cut = cuts[(int)section];
			}
			breakable.Add(b);
			renderer.shadowCastingMode = ShadowCastingMode.Off;
			pieces.Add((go, section));
		}
	}
}
