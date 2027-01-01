// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// This file: the crush (hammer) gore. Crush, the chest caving in (ChestOpen, ShapeFor, CrushShape), the skin that
// splits out of it (SkinOut), heads and arms bursting (BurstApart, Afterwards), the holes that move with the cave-in
// (Hole, HolesIn, MoveHoles), the bones inside squashing (SquashInside, Squash, PutSquashed), the crushed meshes
// (OwnCrushed, Forget, ForgetCrushed, IsCrushed, CrushedToo), Blowout, Shut, and the stumps (Stump, HasStumps, TakeStumps).
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;

public partial class GillaWounds
{
	// The shape a crush pushes in: a round dent along way, from point, down to floor.
	public struct CrushShape
	{
		public bool ok;

		public Vector3 point;

		public Vector3 way;

		public float radius;

		public float tmin;

		public float floor;

		public Vector3 Landed => ok ? point + way * floor : point;

		public Vector3 Move(Vector3 p)
		{
			if (!ok)
			{
				return p;
			}
			Vector3 d = p - point;
			float t = Vector3.Dot(d, way);
			Vector3 perp = d - way * t;
			float r = perp.magnitude;
			if (r >= radius || t >= floor)
			{
				return p;
			}
			float s = Mathf.Clamp01((radius - r) / (radius * 0.4f));
			float smooth = s * s * (3f - 2f * s);
			float q = Mathf.Clamp01((floor - t) * smooth / Mathf.Max(floor - tmin, 1e-5f));
			float newT = t + (floor - t) * smooth;
			return point + way * newT + perp * (1f + 0.12f * smooth * q);
		}

		public bool Touches(Vector3 p)
		{
			if (!ok)
			{
				return false;
			}
			Vector3 d = p - point;
			float t = Vector3.Dot(d, way);
			if (t >= floor + 0.003f)
			{
				return false;
			}
			float reach = radius + 0.003f;
			return (d - way * t).sqrMagnitude < reach * reach;
		}

		public bool Near(Bounds box)
		{
			if (!ok)
			{
				return false;
			}
			Vector3 d = box.center - point;
			float t = Vector3.Dot(d, way);
			float ext = box.extents.magnitude;
			if (t - ext >= floor + 0.003f)
			{
				return false;
			}
			return (d - way * t).magnitude - ext < radius + 0.003f;
		}

		public Vector3 Facing(Vector3 p, Vector3 n)
		{
			if (!ok)
			{
				return n;
			}
			// RECOVERY: unsure — the normal is carried through the dent's Jacobian (finite differences, 0.002 each way);
			// the cofactor form below is my reading of the ARM.
			const float e = 0.002f;
			Vector3 dx = (Move(p + Vector3.right * e) - Move(p - Vector3.right * e)) / 0.004f;
			Vector3 dy = (Move(p + Vector3.up * e) - Move(p - Vector3.up * e)) / 0.004f;
			Vector3 dz = (Move(p + Vector3.forward * e) - Move(p - Vector3.forward * e)) / 0.004f;
			Vector3 m = Vector3.Cross(dy, dz) * n.x + Vector3.Cross(dz, dx) * n.y + Vector3.Cross(dx, dy) * n.z;
			return m.sqrMagnitude > 1e-12f ? m.normalized : n;
		}
	}

	// A crush step a later frame does.
	private static void CrushLater(Action step)
	{
		Later(delegate
		{
			using (CrushStepMark.Auto())
			{
				step();
			}
		});
	}

	public static bool IsCrushed(Mesh m)
	{
		return m != null && crushedMeshes.Contains(m);
	}

	public static void CrushedToo(Mesh m)
	{
		if (m == null)
		{
			return;
		}
		if (crushedMeshes.Count >= 65)
		{
			crushedMeshes.RemoveWhere((Mesh x) => x == null);
		}
		crushedMeshes.Add(m);
	}

	public int CrushedParts => crushedSkins.Count;

	// A piece's material: the holes stay shut and it keeps its own copy of the carve field.
	public static void Shut(Material m, GameObject keeper)
	{
		if (m == null || !m.HasProperty(HolesShutId))
		{
			return;
		}
		m.SetFloat(HolesShutId, 1f);
		m.SetFloat(RipOnId, 0f);
		if (m.GetVector(CarveSizeId).w <= 0f)
		{
			return;
		}
		if (!keeper.TryGetComponent<GillaCarveSnapshot>(out GillaCarveSnapshot snap))
		{
			Texture3D tex = m.GetTexture(CarveFieldId) as Texture3D;
			if (tex == null || !tex.isReadable)
			{
				m.SetVector(CarveSizeId, Vector4.zero);
				return;
			}
			Texture3D own = new Texture3D(tex.width, tex.height, tex.depth, tex.format, false);
			own.name = "GoreCarve_Chunks";
			own.wrapMode = tex.wrapMode;
			own.filterMode = tex.filterMode;
			own.anisoLevel = 0;
			own.SetPixelData(tex.GetPixelData<byte>(0), 0);
			own.Apply(false, true);
			snap = keeper.AddComponent<GillaCarveSnapshot>();
			snap.tex = own;
		}
		m.SetTexture(CarveFieldId, snap.tex);
	}

	public static CrushShape ShapeFor(Vector3[] at, Vector3 point, Vector3 way)
	{
		way = way.normalized;
		bool ok = false;
		float tmin = 0f;
		float floor = 0f;
		if (at != null && at.Length != 0 && way.sqrMagnitude >= 0.5f)
		{
			float lo = float.MaxValue;
			float hi = -float.MaxValue;
			for (int i = 0; i < at.Length; i++)
			{
				Vector3 d = at[i] - point;
				float t = Vector3.Dot(way, d);
				if ((d - way * t).sqrMagnitude <= 0.01f)
				{
					if (t < lo)
					{
						lo = t;
					}
					if (t > hi)
					{
						hi = t;
					}
				}
			}
			if (hi > lo)
			{
				ok = true;
				tmin = lo;
				floor = lo + (hi - lo) * 0.55f;
			}
		}
		CrushShape shape = default(CrushShape);
		shape.ok = ok;
		shape.point = point;
		shape.way = way;
		shape.radius = 0.1f;
		shape.tmin = tmin;
		shape.floor = floor;
		return shape;
	}

	// A heavy blow (point, way: on the body). The chest caves in; a head or an arm bursts. Gives where it landed.
	public Vector3 Crush(GoreSection section, Vector3 point, Vector3 way)
	{
		using (CrushMark.Auto())
		{
			Find();
			if (fitted == null || skins == null || skins.Length == 0 || way.sqrMagnitude < 1e-8f || Gone(section))
			{
				return point;
			}
			Finish();
			Open();
			(Transform bone, Matrix4x4 bind) = BoneOf(section, point);
			if (bone == null)
			{
				return point;
			}
			Vector3 at = bone.TransformPoint(bind.MultiplyPoint3x4(point));
			Vector3 swing = bone.TransformDirection(bind.MultiplyVector(way)).normalized;
			int seed = CrushSeed(point, section);
			Blow blow = new Blow();
			int seedAfter = section == GoreSection.Torso ? seed : seed + 3;
			if (copy != null ? copy.spawnPieces : corpse != null)
			{
				blow.opens = delegate
				{
					if (Here())
					{
						Vector3 facing = ChestFacing(way, out bool found);
						if (found)
						{
							// RECOVERY: unsure — the point given is read as ChestFacing's answer
							ChestOpen(blow, facing, way);
						}
					}
				};
			}
			if (section == GoreSection.Torso)
			{
				ChestOpen(blow, point, way);
			}
			else
			{
				BurstApart(section, at, swing, seed);
				CrushLater(delegate
				{
					using (CrushStepMark.Auto())
					{
						SkinOut(blow, swing, seedAfter, at);
					}
				});
			}
			Afterwards(blow, swing, seedAfter, at);
			if (section == GoreSection.Torso && blow.ok)
			{
				return blow.landed;
			}
			return point;
		}
	}

	// A piece's materials get the wounds the body had when it was hit.
	private static void WoundsBefore(Material m, Blow blow)
	{
		if (blow.wounds == null || !m.HasProperty(HolesShutId))
		{
			return;
		}
		for (int i = 0; i < 6; i++)
		{
			TellWound(m, i, blow.on[i], blow.wounds[i], blow.axes[i], blow.sides[i]);
		}
	}

	private bool Here()
	{
		return this != null && (copy != null || corpse != null);
	}

	// Where the chest hole is in the world now.
	private Vector3 HoleNow(Blow blow, Vector3 at)
	{
		if (!blow.ok)
		{
			return at;
		}
		(Transform bone, Matrix4x4 bind) = BoneOf(GoreSection.Torso, blow.landed);
		if (bone == null)
		{
			return at;
		}
		return bone.TransformPoint(bind.MultiplyPoint3x4(blow.landed));
	}

	// The chest skin splits out where it caved in.
	private void SkinOut(Blow blow, Vector3 swing, int seed, Vector3 at)
	{
		if (!Here() || !blow.ok || blow.chest == null || !blow.chest.enabled)
		{
			return;
		}
		(Transform bone, Matrix4x4 bind) = BoneOf(GoreSection.Torso, blow.landed);
		Vector3 hole = HoleNow(blow, at);
		Vector3 into = blow.into;
		Vector3 side = Vector3.Cross(into, Mathf.Abs(into.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
		float patch = bone != null ? bone.TransformVector(bind.MultiplyVector(side * blow.radius)).magnitude : 0.12f;
		using (CrushPatchMark.Auto())
		{
			GillaShatter.Part(blow.chest, blow.chest.sharedMaterials, hole, swing * 4.5f, 6, 0.32f, seed, Thuds, NotWith(), BloodOf, hole, patch * 0.95f, delegate(Material m)
			{
				WoundsBefore(m, blow);
			}, blow.at, blow.faces);
		}
	}

	// The head and the arms burst a little after.
	private void Afterwards(Blow blow, Vector3 swing, int seed, Vector3 at)
	{
		GoreSection[] others = new GoreSection[3]
		{
			GoreSection.Head,
			GoreSection.ArmL,
			GoreSection.ArmR
		};
		foreach (GoreSection other in others)
		{
			if (Gone(other))
			{
				continue;
			}
			CrushLater(delegate
			{
				if (!Here() || Gone(other))
				{
					return;
				}
				Vector3 hole = HoleNow(blow, at);
				List<(GoreSection section, Vector3 a, Vector3 b, float radius)> list = new List<(GoreSection section, Vector3 a, Vector3 b, float radius)>();
				Shapes(list);
				Vector3 target = hole + Vector3.up * 0.3f;
				foreach (var s in list)
				{
					if (s.section == other)
					{
						target = (s.a + s.b) * 0.5f;
						break;
					}
				}
				Vector3 dir = target - hole;
				dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.up;
				dir = (dir + swing).normalized;
				BurstApart(other, target, dir, seed + 7 * (int)other + 1);
			});
		}
	}

	// The chest's skin point the chest opens from (way: the blow's way).
	private Vector3 ChestFacing(Vector3 way, out bool found)
	{
		found = false;
		List<(GoreSection section, Vector3 a, Vector3 b, float radius)> list = new List<(GoreSection section, Vector3 a, Vector3 b, float radius)>();
		Shapes(list);
		foreach (var s in list)
		{
			if (s.section != GoreSection.Torso)
			{
				continue;
			}
			if (!bones.ContainsKey("spine"))
			{
				continue;
			}
			Vector3 mid = OnBody("spine", (s.a + s.b) * 0.5f);
			found = true;
			return NearestSkin(GoreSection.Torso, mid - way.normalized * 0.3f);
		}
		return Vector3.zero;
	}

	// The chest caves in at point (on the body).
	private void ChestOpen(Blow blow, Vector3 point, Vector3 way)
	{
		Vector3 inward = Inward(GoreSection.Torso, point);
		Vector3 into = inward.sqrMagnitude > 0.5f ? inward.normalized : way.normalized;
		string name = PartName(GoreSection.Torso);
		List<int> through = new List<int>();
		blow.on = (bool[])drawnOn.Clone();
		blow.wounds = (Vector4[])drawn.Clone();
		blow.axes = (Vector4[])drawnAxes.Clone();
		blow.sides = (Vector4[])drawnSides.Clone();
		SkinnedMeshRenderer chest = null;
		CrushShape shape = default(CrushShape);
		List<int> holes = null;
		using (CrushChestMark.Auto())
		{
			for (int i = 0; i < whole.Count; i++)
			{
				(SkinnedMeshRenderer skin, Mesh mesh, Material[] mats) = whole[i];
				if (skin == null || skin.sharedMesh == null || !skin.name.EndsWith(name))
				{
					continue;
				}
				if (chest == null)
				{
					chest = skin;
				}
				if (IsCrushed(skin.sharedMesh))
				{
					continue;
				}
				Vector3[] at = skin.sharedMesh.vertices;
				if (!shape.ok)
				{
					shape = ShapeFor(at, point, into);
					if (!shape.ok)
					{
						continue;
					}
				}
				if (holes == null)
				{
					holes = HolesIn(GoreSection.Torso, through);
				}
				if (skin == chest && blow.opens != null)
				{
					blow.at = new List<Vector3>(skin.sharedMesh.vertexCount);
					skin.sharedMesh.GetUVs(3, blow.at);
					blow.faces = new List<Vector3>(skin.sharedMesh.vertexCount);
					skin.sharedMesh.GetUVs(2, blow.faces);
				}
				int[] caps = CapPoints(skin.sharedMesh, mats);
				Vector3[] were = caps != null ? Array.ConvertAll(caps, (int k) => at[k]) : null;
				Mesh own = OwnCrushed(skin, mesh);
				Vector3[] n = own.normals;
				bool same = n.Length == at.Length;
				for (int j = 0; j < at.Length; j++)
				{
					if (!shape.Touches(at[j]))
					{
						continue;
					}
					if (same)
					{
						n[j] = shape.Facing(at[j], n[j]);
					}
					at[j] = shape.Move(at[j]);
				}
				own.vertices = at;
				if (same)
				{
					own.normals = n;
				}
				else
				{
					own.RecalculateNormals();
					n = own.normals;
				}
				if (caps != null)
				{
					KeepToJoints(skin, caps, were, at);
				}
				own.SetUVs(3, at);
				own.SetUVs(2, n);
				own.RecalculateBounds();
				Forget(own);
				whole[i] = (skin, own, mats);
			}
		}
		if (shape.ok)
		{
			if (holes != null)
			{
				using (CrushHolesMark.Auto())
				{
					MoveHoles(holes, through, GoreSection.Torso, shape);
				}
			}
			using (CrushInsideMark.Auto())
			{
				using (CrushShowMark.Auto())
				{
					ShowInside(GoreSection.Torso);
				}
				using (CrushSquashMark.Auto())
				{
					SquashInside(GoreSection.Torso, shape);
				}
			}
			Uniforms();
			point = shape.Landed;
		}
		float radius = RadiusOf(GoreSection.Torso) * 2.2f;
		blow.chest = chest;
		blow.ok = true;
		blow.landed = point;
		blow.into = into;
		blow.radius = radius;
		using (CrushHoleMark.Auto())
		{
			Hole(GoreSection.Torso, point, into, radius, blow.opens);
		}
	}

	private static int CrushSeed(Vector3 p, GoreSection s)
	{
		return (int)s * 101 + Mathf.RoundToInt(p.x * 9973f) * 7 + Mathf.RoundToInt(p.y * 9967f) * 13 + Mathf.RoundToInt(p.z * 9949f) * 19;
	}

	// A head or an arm bursts into pieces (at, swing: in the world).
	private void BurstApart(GoreSection section, Vector3 at, Vector3 swing, int seed)
	{
		ApePart part = section == GoreSection.Head ? ApePart.Head : (section == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR);
		Vector3 push = swing * 4.5f;
		if (copy != null)
		{
			copy.Shatter(part, at, push, seed);
		}
		else if (corpse != null)
		{
			corpse.Shatter(part, at, push, seed);
		}
	}

	private AudioClip[] Thuds
	{
		get
		{
			if (copy != null)
			{
				return copy.dropSounds;
			}
			if (corpse != null)
			{
				return corpse.DropSounds;
			}
			return null;
		}
	}

	private Material BloodOf
	{
		get
		{
			if (copy != null)
			{
				return copy.bloodMaterial;
			}
			if (corpse != null)
			{
				return corpse.BloodMaterial;
			}
			return null;
		}
	}

	// The colliders the pieces must not hit: the body's own and the local player's.
	private List<Collider> NotWith()
	{
		List<Collider> list = new List<Collider>();
		if (copy != null)
		{
			Rigidbody body = copy.GetComponentInParent<Rigidbody>();
			if (body != null)
			{
				list.AddRange(body.GetComponentsInChildren<Collider>(true));
			}
		}
		if (corpse != null)
		{
			list.AddRange(corpse.GetComponentsInChildren<Collider>(true));
		}
		GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
		if (player != null)
		{
			list.AddRange(player.GetComponentsInChildren<Collider>(true));
		}
		return list;
	}

	// A hole where the blow split the skin (way: the way in), made as a wound is; then runs once it is in.
	private void Hole(GoreSection section, Vector3 at, Vector3 way, float radius, Action then)
	{
		float depth;
		using (CrushOutMark.Auto())
		{
			depth = ToOutside(at + way * 0.002f, way);
		}
		float reach = depth * 0.55f;
		if (KillCam.Local == null)
		{
			Add(section, at, radius, way, reach);
			Burst(section, at);
			then?.Invoke();
			return;
		}
		Had(section, at);
		float r = radius;
		int slot = Land(section, at, ref r, way, reach);
		if (slot < 0)
		{
			if (then != null)
			{
				CrushLater(then);
			}
			return;
		}
		foreach (Soon s in soons)
		{
			if (s.at == slot)
			{
				s.gone = true;
			}
		}
		Soon soon = new Soon();
		soon.at = slot;
		soon.section = section;
		soon.burst = true;
		soon.then = then;
		soon.point = at;
		OnItsWay(soon, r);
	}

	// The wounds on a section (through: those that go right through it).
	private List<int> HolesIn(GoreSection section, List<int> through)
	{
		List<int> found = new List<int>();
		string name = PartName(section);
		for (int i = 0; i < count; i++)
		{
			Vector4 w = wounds[i];
			if (w.w <= 0.001f)
			{
				continue;
			}
			Vector4 a = axes[i];
			Vector3 p = (Vector3)w - (Vector3)a * (w.w * a.w * 0.12f);
			bool on = false;
			float best = float.MaxValue;
			foreach ((SkinnedMeshRenderer skin, Mesh mesh, Material[] mats) in whole)
			{
				if (skin == null || mesh == null)
				{
					continue;
				}
				Vector3[] vs = Vertices(mesh);
				int[] points = SkinPoints(mesh, mats);
				for (int j = 0; j < points.Length; j++)
				{
					float d = (vs[points[j]] - p).sqrMagnitude;
					if (d < best)
					{
						best = d;
						on = skin.name.EndsWith(name);
					}
				}
			}
			if (!on)
			{
				continue;
			}
			found.Add(i);
			if (ToOutside(p + (Vector3)a * 0.002f, a) < w.w * a.w * 1.12f)
			{
				through.Add(i);
			}
		}
		return found;
	}

	// The wounds go in with the cave-in.
	private void MoveHoles(List<int> holes, List<int> through, GoreSection section, CrushShape shape)
	{
		foreach (int i in holes)
		{
			Vector4 a = axes[i];
			Vector4 w = wounds[i];
			float aw = a.w;
			Vector3 off = (Vector3)a * (w.w * aw * 0.12f);
			Vector3 moved = shape.Move((Vector3)w - off);
			if (!through.Contains(i))
			{
				float depth = ToOutside(moved + (Vector3)a * 0.002f, a);
				aw = Mathf.Max(0.6f, Mathf.Min(aw, depth * 0.55f / (w.w * 1.12f)));
				off = (Vector3)a * (w.w * aw * 0.12f);
			}
			wounds[i] = new Vector4(moved.x + off.x, moved.y + off.y, moved.z + off.z, w.w);
			axes[i].w = aw;
			if (KillCam.Local == null)
			{
				if (w.w > 0.001f)
				{
					Wall(i, section);
				}
				Draw(i, wounds[i], axes[i], sides[i]);
				continue;
			}
			foreach (Soon s in soons)
			{
				if (s.at == i)
				{
					s.gone = true;
				}
			}
			Soon soon = new Soon();
			soon.at = i;
			soon.section = section;
			soon.burst = false;
			soon.point = moved;
			OnItsWay(soon, w.w);
		}
	}

	// The broken bones inside the dent squash with it.
	private void SquashInside(GoreSection section, CrushShape shape)
	{
		foreach (Broken b in breakable)
		{
			if (b.section != section || b.filter == null || b.whole == null || !b.whole.isReadable || crushedInside.Contains(b.whole) || !shape.Near(b.whole.bounds))
			{
				continue;
			}
			BoneShape known;
			lock (boneShapes)
			{
				boneShapes.TryGetValue(b.whole, out known);
			}
			Vector3[] at = known != null ? known.at : b.whole.vertices;
			Vector3[] faces = known != null ? known.faces : b.whole.normals;
			int[] corners = known != null ? known.corners : b.whole.triangles;
			if (KillCam.Local == null)
			{
				PutSquashed(b, Squash(at, faces, corners, known, shape));
				continue;
			}
			if (squashing == null)
			{
				squashing = new List<(Broken b, Task<Squashed> made)>();
			}
			squashing.Add((b, GillaThreads.Run(() => Squash(at, faces, corners, known, shape))));
		}
		if (squashing != null && squashing.Count > 0 && !busy.Contains(this))
		{
			busy.Add(this);
		}
	}

	// A bone mesh squashed by the dent (off the main thread; null when the dent misses it).
	private static Squashed Squash(Vector3[] at, Vector3[] faces, int[] corners, BoneShape known, CrushShape shape)
	{
		int first = -1;
		for (int i = 0; i < at.Length && first < 0; i++)
		{
			if (shape.Touches(at[i]))
			{
				first = i;
			}
		}
		if (first < 0)
		{
			return null;
		}
		Vector3[] moved = new Vector3[at.Length];
		Vector3[] turned = faces != null && faces.Length == at.Length ? new Vector3[at.Length] : null;
		Vector3 min = Vector3.one * float.MaxValue;
		Vector3 max = Vector3.one * -float.MaxValue;
		for (int j = 0; j < at.Length; j++)
		{
			Vector3 p = at[j];
			bool touched = j >= first && shape.Touches(p);
			Vector3 q = touched ? shape.Move(p) : p;
			moved[j] = q;
			if (turned != null)
			{
				turned[j] = touched ? shape.Facing(p, faces[j]) : faces[j];
			}
			min = Vector3.Min(min, q);
			max = Vector3.Max(max, q);
		}
		Vector3 half = (max - min) * 0.5f;
		Bounds box = default(Bounds);
		box.center = min + half;
		box.extents = half;
		BoneShape made;
		if (known != null)
		{
			made = new BoneShape();
			made.at = moved;
			made.faces = turned ?? known.faces;
			made.corners = known.corners;
			made.across = known.across;
			made.point = known.point;
			made.points = known.points;
			made.bounds = box;
			made.middles = new Vector3[known.middles.Length];
			for (int t = 0; t < made.middles.Length; t++)
			{
				made.middles[t] = (moved[made.corners[t * 3]] + moved[made.corners[t * 3 + 1]] + moved[made.corners[t * 3 + 2]]) / 3f;
			}
		}
		else
		{
			made = ShapeFrom(moved, turned ?? faces, corners, box);
		}
		Squashed s = new Squashed();
		s.at = moved;
		s.faces = turned;
		s.box = box;
		s.shape = made;
		return s;
	}

	// A squashed bone goes in (and breaks again from it).
	private void PutSquashed(Broken b, Squashed s)
	{
		if (s == null || b == null || b.filter == null || b.whole == null)
		{
			return;
		}
		Mesh m = UnityEngine.Object.Instantiate(b.whole);
		m.name = b.whole.name;
		m.vertices = s.at;
		if (s.faces != null)
		{
			m.normals = s.faces;
		}
		else
		{
			m.RecalculateNormals();
		}
		m.bounds = s.box;
		lock (boneShapes)
		{
			boneShapes[m] = s.shape;
		}
		crushedInside.Add(m);
		b.whole = m;
		if (b.left == null)
		{
			return;
		}
		if (KillCam.Local == null)
		{
			Break(b);
		}
		else if (!toBreak.Contains(b))
		{
			toBreak.Add(b);
		}
	}

	// The skin's own copy of its mesh to crush (was: the mesh it had before).
	private Mesh OwnCrushed(SkinnedMeshRenderer s, Mesh was)
	{
		Mesh m = UnityEngine.Object.Instantiate(s.sharedMesh);
		m.name = s.sharedMesh.name;
		crushedSkins.Add((s, m, was));
		CrushedToo(m);
		s.sharedMesh = m;
		return m;
	}

	// What is kept about a mesh goes (it changed).
	private static void Forget(Mesh m)
	{
		vertices.Remove(m);
		normals.Remove(m);
		lock (boneShapes)
		{
			boneShapes.Remove(m);
		}
		skinPoints.Remove(m);
		skinTriangles.Remove(m);
		boneWeights.Remove(m);
		boxes.Remove(m);
		bindsOf.Remove(m);
		carrying.Remove(m);
	}

	// The crushed meshes go, and the skins get theirs back.
	private void ForgetCrushed()
	{
		foreach ((SkinnedMeshRenderer skin, Mesh mesh, Mesh was) in crushedSkins)
		{
			if (mesh == null)
			{
				continue;
			}
			crushedMeshes.Remove(mesh);
			Forget(mesh);
			if (skin != null && skin.sharedMesh == mesh && was != null)
			{
				skin.sharedMesh = was;
			}
			UnityEngine.Object.Destroy(mesh);
		}
		crushedSkins.Clear();
		foreach (Mesh m in crushedInside)
		{
			if (m != null)
			{
				Forget(m);
				UnityEngine.Object.Destroy(m);
			}
		}
		crushedInside.Clear();
	}

	// Gore blown out of something (at, way: in the world).
	public static void Blowout(Vector3 at, Vector3 way, float much = 1f)
	{
		GillaGoreAssets a = Assets;
		if (a == null)
		{
			return;
		}
		if (much <= 0f || a.chunk == null)
		{
			return;
		}
		float sum = at.x + at.y + at.z;
		if (float.IsNaN(sum) || float.IsInfinity(sum))
		{
			return;
		}
		Vector3 w = way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.up;
		Vector3 up = (Vector3.up + w * 0.4f).normalized;
		Vector3 back = (Vector3.up * 0.7f - w).normalized;
		Chunks(at, w, a.chunk, a.chunkMaterial, Of(34), 0.01f, 0.04f, 1.7f, 62f);
		Chunks(at, up, a.chunk, a.chunkMaterial, Of(26), 0.008f, 0.032f, 1.35f, 80f);
		Chunks(at, back, a.chunk, a.chunkMaterial, Of(12), 0.008f, 0.026f, 1.05f, 75f);
		if (a.chipMaterial != null)
		{
			Chunks(at, w, a.chunk, a.chipMaterial, Of(18), 0.004f, 0.015f, 1.9f, 72f);
		}
		if (a.spray != null)
		{
			Blood.Burst(at, w, a.spray, much * 0.9f + 0.4f);
			Blood.Burst(at, up, a.spray, much * 0.7f);
		}
		int Of(int n)
		{
			return Mathf.Max(1, Mathf.RoundToInt((float)n * much));
		}
	}

	// A piece's caps open where it came off.
	private static void PieceCapsOpen(Material[] mats, ApePart part)
	{
		if (mats == null || mats.Length < 1)
		{
			return;
		}
		for (int i = 0; i < mats.Length; i++)
		{
			Material m = mats[i];
			if (IsCaps(m))
			{
				CapsOpen(m, Mathf.RoundToInt(m.GetFloat(CapsOpenId)) | Dismemberment.CapBit(part));
			}
		}
	}

	internal bool Stump(ApePart part)
	{
		return part != ApePart.Head && sawnAt[(int)part] != null && sawnAt[(int)part].Count > 0;
	}

	internal bool HasStumps => (sawnAt[1] != null && sawnAt[1].Count > 0) || (sawnAt[2] != null && sawnAt[2].Count > 0);

	internal void TakeStumps(GillaWounds from)
	{
		if (from == null)
		{
			return;
		}
		for (int i = 0; i < sawnAt.Length; i++)
		{
			sawnAt[i].Clear();
			sawnAt[i].AddRange(from.sawnAt[i]);
		}
	}

}
