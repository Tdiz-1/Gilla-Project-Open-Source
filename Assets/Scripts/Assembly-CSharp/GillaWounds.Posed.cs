// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.
// Rebuilt from the decompiled build (ISIL).
using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using Object = UnityEngine.Object;

public partial class GillaWounds
{
	// ---- stab blood -----------------------------------------------------------------------------

	public void StabBlood(GoreSection section, Vector3 point, Vector3 way, bool comesOut)
	{
		using (BurstMark.Auto())
		{
			Find();
			if (copy != null)
			{
				if (!copy.spawnPieces)
				{
					return;
				}
			}
			else if (fitted == null && corpse == null)
			{
				return;
			}
			if (Gone(section))
			{
				return;
			}
			(Transform bone, Matrix4x4 bind) = BoneOf(section, point);
			if (bone == null)
			{
				return;
			}
			if (section == GoreSection.Head)
			{
				// Build reads GorillaLocomotion.Player's static _instance directly (the Instance getter, inlined).
				GorillaLocomotion.Player me = GorillaLocomotion.Player.Instance;
				if (me != null && transform.IsChildOf(me.transform))
				{
					return;
				}
			}
			Material mat;
			if (Assets != null && Assets.spray != null)
			{
				mat = Assets.spray;
			}
			else if (copy != null)
			{
				mat = copy.bloodMaterial;
			}
			else
			{
				mat = null;
			}
			if (mat == null)
			{
				return;
			}
			Vector3 from = bone.TransformPoint(bind.MultiplyPoint3x4(point));
			Vector3 dir = way.sqrMagnitude > 1e-6f ? way.normalized : Inward(section, point);
			Vector3 deeper = bone.TransformPoint(bind.MultiplyPoint3x4(point + dir * 0.02f));
			Vector3 back = from - deeper;
			Vector3 spray = back.sqrMagnitude > 1e-10f ? back.normalized : Vector3.up;
			Transform t = new GameObject("WoundBlood").transform;
			t.SetParent(bone, true);
			t.position = from;
			if (comesOut)
			{
				Blood.Spray(t, spray, mat, 1.3f, 40, 4, 0.75f);
			}
			else
			{
				spray = (spray + Vector3.down * 0.35f).normalized;
				Blood.Spray(t, spray, mat, 0.9f, 16, 3, 0.55f);
			}
			Object.Destroy(t.gameObject, 5f);
		}
	}

	// ---- small state ----------------------------------------------------------------------------

	private static bool AddedEnough => addFrame == Time.frameCount && addFor.Elapsed.TotalMilliseconds > 2.0;

	private static GillaGoreAssets Assets
	{
		get
		{
			if (assets != null)
			{
				return assets;
			}
			// The build calls GillaContent's generic loader with "GillaGore" (named dump labels the shared generic slot oddly).
			assets = GillaContent.Load<GillaGoreAssets>("GillaGore");
			return assets;
		}
	}

	public bool Has(GoreSection section, Vector3 point)
	{
		foreach (Vector4 h in had)
		{
			if ((int)h.w == (int)section && Mathf.Abs(h.x - point.x) < 0.002f && Mathf.Abs(h.y - point.y) < 0.002f && Mathf.Abs(h.z - point.z) < 0.002f)
			{
				return true;
			}
		}
		return false;
	}

	public int Count => count;

	private void Had(GoreSection section, Vector3 point)
	{
		if (!Has(section, point))
		{
			had.Add(new Vector4(point.x, point.y, point.z, (float)section));
		}
	}

	public bool WoundNow(int pick, out Vector3 at)
	{
		at = Vector3.zero;
		int n = had.Count;
		if (n < 1)
		{
			return false;
		}
		for (int k = 0; k < n; k++)
		{
			int i = ((pick + k) % n + n) % n;
			Vector4 h = had[i];
			GoreSection s = (GoreSection)(int)h.w;
			if (Gone(s))
			{
				continue;
			}
			at = WorldOn(s, new Vector3(h.x, h.y, h.z));
			return true;
		}
		return false;
	}

	public int EyesOut => eyesOut.Count;

	private bool Headless => copy != null && copy.parts != null && Array.Exists(copy.parts, p => p.id == ApePart.Head && p.renderer == null);

	// ---- attaching ------------------------------------------------------------------------------

	public static GillaWounds On(Dismemberment copy)
	{
		if (copy == null)
		{
			return null;
		}
		GillaWounds w = copy.GetComponent<GillaWounds>();
		if (w == null)
		{
			w = copy.gameObject.AddComponent<GillaWounds>();
		}
		return w;
	}

	public static GillaWounds On(GameObject monster, MonsterGore gore, SkinnedMeshRenderer skin, Mesh imported)
	{
		GillaWounds w = monster.GetComponent<GillaWounds>();
		if (w == null)
		{
			w = monster.AddComponent<GillaWounds>();
		}
		w.fitted = gore;
		w.fittedMesh = imported;
		w.skins = new SkinnedMeshRenderer[] { skin };
		if (gore != null && gore.mesh != null)
		{
			Matrix4x4[] binds = gore.mesh.bindposes;
			Transform[] bs = skin.bones;
			for (int i = 0; i < bs.Length; i++)
			{
				if (i >= binds.Length)
				{
					return w;
				}
				if (bs[i] != null)
				{
					w.bones[bs[i].name] = (bs[i], binds[i] * Matrix4x4.Scale(Vector3.one / gore.units));
				}
			}
		}
		return w;
	}

	public static GillaWounds OnBody(GillaCorpse body, Vector4[] holes, Vector4[] ways, Vector4[] holeSides, int many)
	{
		GillaWounds w = body.gameObject.AddComponent<GillaWounds>();
		w.corpse = body;
		w.Find();
		int n = holes != null ? Mathf.Min(many, 6) : 0;
		for (int i = 0; i < n; i++)
		{
			w.wounds[i] = holes[i];
			w.axes[i] = ways[i];
			w.sides[i] = holeSides[i];
			w.Draw(i, holes[i], ways[i], holeSides[i]);
		}
		w.count = n;
		w.next = n % 6;
		GillaGoreAssets a = Assets;
		if (a != null && a.wound != null)
		{
			SkinnedMeshRenderer[] ss = w.skins;
			for (int i = 0; i < ss.Length; i++)
			{
				Material[] mats = ss[i].sharedMaterials;
				for (int j = 0; j < mats.Length; j++)
				{
					Material m = mats[j];
					if (m != null && m.shader == a.wound.shader && !w.skinMats.Contains(m))
					{
						w.skinMats.Add(m);
						if (!IsCaps(m))
						{
							w.hurt = true;
						}
					}
				}
			}
		}
		if (w.hurt)
		{
			SkinnedMeshRenderer[] ss = w.skins;
			for (int i = 0; i < ss.Length; i++)
			{
				SkinnedMeshRenderer s = ss[i];
				w.whole.Add((s, s.sharedMesh, s.sharedMaterials));
			}
		}
		for (int i = 0; i < w.showing.Length; i++)
		{
			w.showing[i] = true;
		}
		if (n >= 1)
		{
			w.Uniforms();
		}
		return w;
	}

	internal static bool Knows(Mesh imported)
	{
		return carrying.TryGetValue(imported, out Mesh carried) && carried != null;
	}

	internal static void Know(Mesh imported, Mesh carried, Vector3[] at, Vector3[] faces, BoneWeight[] weights, int[] points, int[] tris, Bounds box)
	{
		vertices[imported] = at;
		normals[imported] = faces;
		boneWeights[imported] = weights;
		skinPoints[imported] = points;
		skinTriangles[imported] = tris;
		boxes[imported] = box;
		carrying[imported] = carried;
		if (carried != null)
		{
			carriedCopies.Add(carried);
		}
	}

	private static Bounds Box(Mesh m)
	{
		if (!boxes.TryGetValue(m, out Bounds b))
		{
			b = m.bounds;
		}
		return b;
	}

	private static bool IsLimb(GoreSection s)
	{
		return (int)s > 1;
	}

	// ---- skins ----------------------------------------------------------------------------------

	private void Find()
	{
		if (copy != null || fitted != null || (corpse != null && skins != null))
		{
			KeepSkins();
			return;
		}
		copy = GetComponent<Dismemberment>();
		if (copy != null)
		{
			copy.PartsReset += Clear;
			copy.PartTorn += PartTorn;
		}
		ListSkins();
	}

	private void KeepSkins()
	{
		if (fitted != null)
		{
			return;
		}
		if (skins == null)
		{
			return;
		}
		bool lost = false;
		for (int i = 0; i < skins.Length; i++)
		{
			if (skins[i] == null)
			{
				lost = true;
				break;
			}
		}
		if (!lost)
		{
			return;
		}
		whole.RemoveAll(x => x.skin == null);
		if (!hurt && copy != null)
		{
			ListSkins();
		}
		else
		{
			skins = Array.FindAll(skins, s => s != null);
		}
	}

	private void ListSkins()
	{
		List<SkinnedMeshRenderer> list = new List<SkinnedMeshRenderer>();
		SkinnedMeshRenderer[] all = GetComponentsInChildren<SkinnedMeshRenderer>(true);
		foreach (SkinnedMeshRenderer s in all)
		{
			if (s.name == "SonarGhost" || s.name == "SuitTrim")
			{
				continue;
			}
			if (s.sharedMesh == null)
			{
				continue;
			}
			if (s.GetComponentInParent<CosmeticToy>() != null)
			{
				continue;
			}
			list.Add(s);
			Matrix4x4[] bindposes = s.sharedMesh.bindposes;
			Transform[] bs = s.bones;
			for (int i = 0; i < bs.Length; i++)
			{
				if (i >= bindposes.Length)
				{
					break;
				}
				Transform bone = bs[i];
				if (bone != null && !bones.ContainsKey(bone.name))
				{
					bones[bone.name] = (bone, bindposes[i]);
				}
			}
		}
		skins = list.ToArray();
	}

	private void OnDestroy()
	{
		if (copy != null)
		{
			copy.PartsReset -= Clear;
			copy.PartTorn -= PartTorn;
		}
		Clear();
	}

	// ---- tearing / sawing parts off -------------------------------------------------------------

	private void PartTorn(ApePart part, GameObject piece)
	{
		Find();
		GoreSection section = part == ApePart.ArmL ? GoreSection.ArmL : (part != ApePart.Head ? GoreSection.ArmR : GoreSection.Head);
		Transform parent = PartRoot(part);
		bool sawn = false;
		GillaRip.Along along = default;
		Dismemberment.Part p = copy != null ? copy.Find(part) : null;
		if (p != null && p.sawn && p.renderer != null)
		{
			sawn = true;
			along = GillaRip.Along.Across(new Vector3(p.sawPlane.x, p.sawPlane.y, p.sawPlane.z), p.sawPlane.w);
		}
		if (piece != null)
		{
			CarveOff(section, piece.transform, parent);
		}
		for (int i = pieces.Count - 1; i >= 0; i--)
		{
			GameObject go = pieces[i].go;
			if (go == null)
			{
				pieces.RemoveAt(i);
				continue;
			}
			if (pieces[i].section == section)
			{
				if (sawn)
				{
					CutThrough(part, along, go, piece);
				}
				else
				{
					Off(go, piece);
					pieces.RemoveAt(i);
				}
			}
			else if (parent != null)
			{
				if (go.transform.IsChildOf(parent))
				{
					go.transform.SetParent(parent.parent, true);
				}
				if (go.TryGetComponent<GillaWoundBend>(out GillaWoundBend bend) && bend.other != null && bend.other.IsChildOf(parent))
				{
					bend.other = null;
					bend.Bend();
				}
			}
		}
		if (parent != null)
		{
			Transform[] under = parent.GetComponentsInChildren<Transform>(true);
			foreach (Transform t in under)
			{
				if (t == null || t.name != "WoundBlood")
				{
					continue;
				}
				if (!sawn || PastCut(part, along, t))
				{
					Off(t.gameObject, piece);
				}
			}
		}
	}

	// Whether `thing` (something hung on the part) lies past the saw cut, on the side that went with the piece.
	internal bool PastCut(ApePart part, GillaRip.Along along, Transform thing)
	{
		Find();
		int keep = KeptSide(part, along, out float start);
		if (keep == 0)
		{
			return false;
		}
		if (thing == null || thing.parent == null)
		{
			return false;
		}
		if (!bones.TryGetValue(thing.parent.name, out (Transform bone, Matrix4x4 bind) on))
		{
			return false;
		}
		if (on.bone == null)
		{
			return false;
		}
		float least = float.MaxValue;
		float most = -float.MaxValue;
		Matrix4x4 unbind = on.bind.inverse;

		void At(Vector3 world)
		{
			float x = along.In(unbind.MultiplyPoint3x4(on.bone.InverseTransformPoint(world))).x * keep;
			least = Mathf.Min(least, x);
			most = Mathf.Max(most, x);
		}

		void In(Transform of, Bounds b)
		{
			for (int c = 0; c < 8; c++)
			{
				Vector3 e = b.extents;
				Vector3 corner = b.center + new Vector3((c & 1) != 0 ? e.x : -e.x, (c & 2) != 0 ? e.y : -e.y, (c & 4) != 0 ? e.z : -e.z);
				At(of.TransformPoint(corner));
			}
		}

		Renderer[] rs = thing.GetComponentsInChildren<Renderer>(true);
		foreach (Renderer r in rs)
		{
			string name = r.name;
			if (name == "SonarGhost" || name.StartsWith("Glow_") || name.StartsWith("Horizon_"))
			{
				continue;
			}
			if (r is MeshRenderer)
			{
				if (r.TryGetComponent<MeshFilter>(out MeshFilter mf) && mf.sharedMesh != null)
				{
					In(r.transform, mf.sharedMesh.bounds);
				}
			}
			else if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null)
			{
				In(sk.rootBone != null ? sk.rootBone : sk.transform, sk.localBounds);
			}
		}
		if (!(most >= least))
		{
			At(thing.position);
		}
		// RECOVERY: unsure — compare reconstructed from registers as least + min(most, max(start, least)) < 0.
		return least + Mathf.Min(most, Mathf.Max(start, least)) < 0f;
	}

	private int KeptSide(ApePart part, GillaRip.Along along, out float start)
	{
		start = 0f;
		string name;
		if (part == ApePart.ArmL)
		{
			name = "upperarm_L";
		}
		else if (part == ApePart.ArmR)
		{
			name = "upperarm_R";
		}
		else
		{
			name = bones.ContainsKey("neck") ? "neck" : "head";
		}
		if (!bones.TryGetValue(name, out (Transform bone, Matrix4x4 bind) b))
		{
			return 0;
		}
		float x = along.In(b.bind.inverse.MultiplyPoint3x4(Vector3.zero)).x;
		start = Mathf.Abs(x);
		return x < 0f ? -1 : 1;
	}

	private bool CutAcross(GoreSection section, out GillaRip.Along along, out int keep)
	{
		along = default;
		keep = 0;
		if (!GillaSaw.PartOf(section, out ApePart part))
		{
			return false;
		}
		Vector4 plane;
		if (copy != null)
		{
			Dismemberment.Part p = copy.Find(part);
			if (p == null || !p.sawn)
			{
				return false;
			}
			plane = p.sawPlane;
		}
		else if (corpse != null)
		{
			plane = corpse.CutAcross(part);
		}
		else
		{
			return false;
		}
		if (plane == Vector4.zero)
		{
			return false;
		}
		along = GillaRip.Along.Across(new Vector3(plane.x, plane.y, plane.z), plane.w);
		keep = KeptSide(part, along, out _);
		return keep != 0;
	}

	internal void CutThrough(ApePart part, GillaRip.Along along, GameObject go, GameObject piece)
	{
		Find();
		int keep = KeptSide(part, along, out _);
		if (keep == 0)
		{
			return;
		}
		if (!go.TryGetComponent<MeshFilter>(out MeshFilter filter))
		{
			return;
		}
		Mesh mesh = filter.sharedMesh;
		if (mesh == null || !mesh.isReadable)
		{
			return;
		}
		if (go.TryGetComponent<Renderer>(out Renderer r) && !r.enabled)
		{
			return;
		}
		Bounds b = mesh.bounds;
		float mid = along.In(b.center).x * keep;
		Vector3 ext = b.extents;
		float reach = Mathf.Abs(along.n.x) * ext.x + Mathf.Abs(along.n.y) * ext.y + Mathf.Abs(along.n.z) * ext.z;
		if (mid - reach > 0.018f)
		{
			return;
		}
		if (mid + reach < -0.018f)
		{
			breakable.RemoveAll(x => x.filter == filter);
			if (piece != null && wallMeshes.Remove(mesh))
			{
				if (!go.TryGetComponent<GillaWoundBend>(out GillaWoundBend bend))
				{
					bend = go.AddComponent<GillaWoundBend>();
				}
				bend.Keep(mesh);
			}
			GoneWith(go, piece);
			return;
		}
		if (piece != null)
		{
			Mesh past = GillaRip.Trim(mesh, -keep, 9, along);
			if (past != null)
			{
				GameObject c = Object.Instantiate(go, go.transform.parent);
				c.name = go.name;
				c.GetComponent<MeshFilter>().sharedMesh = past;
				GillaWoundBend cb = c.GetComponent<GillaWoundBend>();
				if (cb == null)
				{
					cb = c.AddComponent<GillaWoundBend>();
				}
				cb.Keep(past);
				Off(c, piece);
			}
		}
		Mesh kept = GillaRip.Trim(mesh, keep, 9, along);
		if (kept != null)
		{
			kept.name = mesh.name;
			filter.sharedMesh = kept;
			wallMeshes.Add(kept);
		}
	}

	private Mesh ShortOfCut(GoreSection section, Mesh built)
	{
		if (!CutAcross(section, out GillaRip.Along along, out int keep))
		{
			return built;
		}
		Mesh t = GillaRip.Trim(built, keep, 9, along);
		if (t == null)
		{
			built.Clear();
			return built;
		}
		t.name = built.name;
		Object.Destroy(built);
		return t;
	}

	internal void GoneWith(GameObject go, GameObject piece)
	{
		pieces.RemoveAll(x => x.go == go);
		Off(go, piece);
	}

	private static void Off(GameObject go, GameObject piece)
	{
		if (piece != null)
		{
			if (piece.TryGetComponent<TornArm>(out TornArm arm))
			{
				arm.TakeGore(go.transform, go.transform.parent);
			}
			else
			{
				GillaWoundBend.Settle(go.transform, null);
				go.transform.SetParent(piece.transform, true);
			}
			if (piece.TryGetComponent<TornPiece>(out TornPiece torn))
			{
				Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
				foreach (Renderer r in rs)
				{
					if (r is SkinnedMeshRenderer || r is MeshRenderer)
					{
						r.sharedMaterials = torn.Own(r.sharedMaterials);
					}
				}
			}
			return;
		}
		go.transform.SetParent(null, true);
		go.SetActive(false);
		Object.Destroy(go);
	}

	internal void PartOff(ApePart part, Transform piece)
	{
		Find();
		Transform root = PartRoot(part);
		GoreSection section = part == ApePart.ArmL ? GoreSection.ArmL : (part != ApePart.Head ? GoreSection.ArmR : GoreSection.Head);
		CarveOff(section, piece, root);
	}

	private Transform PartRoot(ApePart part)
	{
		string name = part == ApePart.Head ? "head" : (part == ApePart.ArmL ? "upperarm_L" : "upperarm_R");
		if (bones.TryGetValue(name, out (Transform bone, Matrix4x4 bind) b))
		{
			return b.bone;
		}
		return null;
	}

	// RECOVERY: internal (private in the build) — GillaDoor.Cut and MonsterPickThrow call it.
	internal bool Gone(GoreSection s)
	{
		if (fitted != null)
		{
			return armOff[(int)s];
		}
		switch (s)
		{
			case GoreSection.Head:
				return Off(ApePart.Head);
			case GoreSection.Torso:
				return false;
			case GoreSection.ArmL:
				return Off(ApePart.ArmL);
			default:
				return Off(ApePart.ArmR);
		}
	}

	private bool Off(ApePart p)
	{
		if (corpse != null)
		{
			return corpse.IsOff(GillaCorpse.Part(p));
		}
		if (copy != null)
		{
			return copy.IsTorn(p);
		}
		return false;
	}

	private bool SawnOff(ApePart p)
	{
		if (corpse != null)
		{
			return corpse.IsSawn(GillaCorpse.Part(p));
		}
		return false;
	}

	private bool TornSkin(SkinnedMeshRenderer skin)
	{
		// RECOVERY: unsure — null guard on copy/parts added (build loops copy.parts directly).
		if (copy == null || copy.parts == null)
		{
			return false;
		}
		Dismemberment.Part[] ps = copy.parts;
		for (int i = 0; i < ps.Length; i++)
		{
			if (ps[i].renderer == skin)
			{
				return ps[i].torn;
			}
		}
		return false;
	}

	private void LateUpdate()
	{
		for (int i = 0; i < eyesOut.Count; i++)
		{
			Transform eye = eyesOut[i].eye;
			if (eye != null)
			{
				eye.localScale = Vector3.zero;
			}
		}
		if (kerfsOn > 0 || sawnFlesh.Count > 0)
		{
			KerfPump();
		}
		if (carve != null)
		{
			CarvePump();
		}
	}

	// ---- body space <-> world -------------------------------------------------------------------

	public Vector3 World(string bone, Vector3 body)
	{
		(Transform bone, Matrix4x4 bind) b = bones[bone];
		return b.bone.TransformPoint(b.bind.MultiplyPoint3x4(body));
	}

	public Vector3 OnBody(string bone, Vector3 world)
	{
		(Transform bone, Matrix4x4 bind) b = bones[bone];
		return b.bind.inverse.MultiplyPoint3x4(b.bone.InverseTransformPoint(world));
	}

	public Transform BoneAt(GoreSection section, Vector3 point, out Vector3 local)
	{
		Find();
		(Transform, Matrix4x4) b = BoneOf(section, point);
		local = b.Item2.MultiplyPoint3x4(point);
		return b.Item1;
	}

	private static float ToSegment(Vector3 at, Vector3 a, Vector3 b, out Vector3 nearest)
	{
		Vector3 ab = b - a;
		float len = ab.sqrMagnitude;
		float t = 0f;
		if (len > 1e-8f)
		{
			float f = Vector3.Dot(at - a, ab) / len;
			t = f < 0f ? 0f : (f > 1f ? 1f : f);
		}
		nearest = a + ab * t;
		return Mathf.Sqrt((at - nearest).sqrMagnitude);
	}

	public bool Hit(Vector3 at, float reach, Vector3 speed, out GoreSection section, out Vector3 point)
	{
		point = Vector3.zero;
		if (!Shape(at, reach, out section, out string on, out Vector3 surface, out Vector3 normal, out float best, null))
		{
			return false;
		}
		if (Vector3.Dot(surface - at, speed) < 0f && best > 0f)
		{
			return false;
		}
		(Transform bone, Matrix4x4 bind) b = bones[on];
		point = NearestSkin(section, b.bind.inverse.MultiplyPoint3x4(b.bone.InverseTransformPoint(surface)));
		return true;
	}

	public bool ShapeOff(Vector3 at, float reach, out GoreSection section, out float off)
	{
		return Shape(at, reach, out section, out string on, out _, out _, out off, null);
	}

	public bool Surface(Vector3 at, float reach, out GoreSection section, out Vector3 world, out Vector3 body, out Vector3 normal, out float inside)
	{
		body = Vector3.zero;
		inside = 0f;
		near.Clear();
		if (!Shape(at, reach + 0.12f, out section, out string on, out world, out normal, out float best, near))
		{
			return false;
		}
		float bestFar = float.MaxValue;
		bool drawn = false;
		float dist = 0f;
		Vector3 bodyAt = Vector3.zero;
		for (int i = 0; i < near.Count; i++)
		{
			GoreSection s = near[i].section;
			string bone = near[i].bone;
			bool seen = false;
			for (int j = 0; j < i; j++)
			{
				if (near[j].section == s)
				{
					seen = true;
					break;
				}
			}
			if (seen)
			{
				continue;
			}
			if (DrawnSkin(s, at, out Vector3 surf, out Vector3 n, out float d, out float far, out Vector3 onBody))
			{
				drawn = true;
				if (far < bestFar)
				{
					bestFar = far;
					section = s;
					world = surf;
					normal = n;
					dist = d;
					on = bone;
					bodyAt = onBody;
				}
			}
		}
		float o = drawn ? dist : best;
		if (o >= reach)
		{
			return false;
		}
		inside = -o;
		if (!drawn)
		{
			bodyAt = OnBody(on, world);
		}
		body = bodyAt;
		return true;
	}

	// The section's skin where it's drawn this frame: the nearest skin point to `at`, its skinned normal,
	// how far `at` is out along it (d), how far from the point (far), and the surface back in body space.
	private bool DrawnSkin(GoreSection section, Vector3 at, out Vector3 surface, out Vector3 normal, out float d, out float far, out Vector3 onBody)
	{
		surface = at;
		normal = Vector3.up;
		d = 0f;
		far = float.MaxValue;
		onBody = Vector3.zero;
		if (fitted != null)
		{
			return false;
		}
		if (skins == null)
		{
			return false;
		}
		string part = PartName(section);
		SkinnedMeshRenderer skin = null;
		for (int i = 0; i < skins.Length; i++)
		{
			SkinnedMeshRenderer s = skins[i];
			if (s != null && s.sharedMesh != null && s.name.StartsWith("Gilla_") && s.name.EndsWith(part) && s.enabled && s.gameObject.activeInHierarchy && !TornSkin(s))
			{
				skin = s;
				break;
			}
		}
		if (skin == null)
		{
			return false;
		}
		Mesh mesh = skin.sharedMesh;
		if (!boneWeights.TryGetValue(mesh, out BoneWeight[] weights))
		{
			weights = mesh.boneWeights;
			boneWeights[mesh] = weights;
		}
		int[] points = SkinPoints(mesh, skin.sharedMaterials);
		Posed p = PoseOf(skin, mesh, weights, points);
		Matrix4x4[] posing = p.posing;
		float best = float.MaxValue;
		int bi = -1;
		for (int k = 0; k < points.Length; k++)
		{
			int v = points[k];
			float dd = (p.at[v] - at).sqrMagnitude;
			if (dd < best)
			{
				best = dd;
				bi = v;
			}
		}
		if (bi < 0)
		{
			return false;
		}
		far = Mathf.Sqrt(best);
		Vector3 s0 = p.at[bi];
		BoneWeight w = weights[bi];
		Vector3 rest = Normals(mesh)[bi];
		Vector3 n = posing[w.boneIndex0].MultiplyVector(rest) * w.weight0;
		if (w.weight1 > 0f)
		{
			n += posing[w.boneIndex1].MultiplyVector(rest) * w.weight1;
		}
		if (w.weight2 > 0f)
		{
			n += posing[w.boneIndex2].MultiplyVector(rest) * w.weight2;
		}
		if (w.weight3 > 0f)
		{
			n += posing[w.boneIndex3].MultiplyVector(rest) * w.weight3;
		}
		if (n.sqrMagnitude < 1e-12f)
		{
			return false;
		}
		normal = n.normalized;
		d = Vector3.Dot(at - s0, normal);
		surface = at - normal * d;
		float top = w.weight0;
		int main = w.boneIndex0;
		if (w.weight1 > top)
		{
			top = w.weight1;
			main = w.boneIndex1;
		}
		if (w.weight2 > top)
		{
			top = w.weight2;
			main = w.boneIndex2;
		}
		if (w.weight3 > top)
		{
			main = w.boneIndex3;
		}
		Vector3 restAt = Vertices(mesh)[bi];
		onBody = restAt + posing[main].inverse.MultiplyVector(surface - s0);
		return true;
	}

	// The skin's points (by vertex index) skinned as the bones are this frame (once a frame a skin).
	private static Posed PoseOf(SkinnedMeshRenderer skin, Mesh mesh, BoneWeight[] weights, int[] points)
	{
		if (!posedSkins.TryGetValue(skin, out Posed p))
		{
			if (posedSkins.Count > 128)
			{
				List<SkinnedMeshRenderer> keys = new List<SkinnedMeshRenderer>(posedSkins.Keys);
				foreach (SkinnedMeshRenderer k in keys)
				{
					if (k == null)
					{
						posedSkins.Remove(k);
					}
				}
			}
			p = new Posed();
			posedSkins[skin] = p;
		}
		if (p.frame == Time.frameCount && p.at != null && p.at.Length == mesh.vertexCount)
		{
			return p;
		}
		p.frame = Time.frameCount;
		Transform[] bs = skin.bones;
		if (!bindsOf.TryGetValue(mesh, out Matrix4x4[] binds))
		{
			binds = mesh.bindposes;
			bindsOf[mesh] = binds;
		}
		if (p.posing == null || p.posing.Length < bs.Length)
		{
			p.posing = new Matrix4x4[bs.Length];
		}
		if (p.at == null || p.at.Length != mesh.vertexCount)
		{
			p.at = new Vector3[mesh.vertexCount];
		}
		Matrix4x4[] posing = p.posing;
		for (int i = 0; i < bs.Length; i++)
		{
			posing[i] = bs[i] != null && i < binds.Length ? bs[i].localToWorldMatrix * binds[i] : Matrix4x4.identity;
		}
		Vector3[] rest = Vertices(mesh);
		for (int k = 0; k < points.Length; k++)
		{
			int v = points[k];
			BoneWeight w = weights[v];
			Vector3 r = rest[v];
			Vector3 at = posing[w.boneIndex0].MultiplyPoint3x4(r) * w.weight0;
			if (w.weight1 > 0f)
			{
				at += posing[w.boneIndex1].MultiplyPoint3x4(r) * w.weight1;
			}
			if (w.weight2 > 0f)
			{
				at += posing[w.boneIndex2].MultiplyPoint3x4(r) * w.weight2;
			}
			if (w.weight3 > 0f)
			{
				at += posing[w.boneIndex3].MultiplyPoint3x4(r) * w.weight3;
			}
			p.at[v] = at;
		}
		return p;
	}

	public static void ForgetPoses()
	{
		foreach (Posed p in posedSkins.Values)
		{
			p.frame = -1;
		}
	}

	public Vector3 WorldOn(GoreSection section, Vector3 point)
	{
		Transform bone = BoneAt(section, point, out Vector3 local);
		return bone != null ? bone.TransformPoint(local) : point;
	}

	// ---- stand-ins for members other classes don't have yet -------------------------------------

}
